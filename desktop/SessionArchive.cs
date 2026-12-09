using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// Append-only session format v1. The journal indexes the original HTTP frames and displayed samples.
internal sealed class SessionArchive : IDisposable {
    internal sealed class Command {
        public string op {get;set;} public string path {get;set;} public string payload {get;set;}
        public string device {get;set;} public string room {get;set;} public string person {get;set;}
        public string port {get;set;} public string endpoint {get;set;} public string header {get;set;}
        public string csv {get;set;} public long t {get;set;} public int epoch {get;set;}
    }
    readonly JavaScriptSerializer json=new JavaScriptSerializer {MaxJsonLength=32*1024*1024};
    readonly Action<string> post; readonly Form owner;
    BinaryWriter journal; FileStream raw; StreamWriter csv;
    BinaryReader reader; FileStream source;
    readonly List<KeyValuePair<long,long>> keys=new List<KeyValuePair<long,long>>();
    string recordingDir; long last, duration;
    const int Limit=24*1024*1024;
    public bool Recording { get { return journal!=null; } }
    public SessionArchive(Form form,Action<string> send){owner=form;post=send;}
    void Send(object value){post("archive|"+json.Serialize(value));}
    void CloseWriter(){
        try { if(csv!=null)csv.Dispose(); }
        finally { csv=null; try { if(raw!=null)raw.Dispose(); } finally {raw=null;try{if(journal!=null)journal.Dispose();}finally{journal=null;}} }
    }
    void CloseReader(){if(reader!=null)reader.Dispose();reader=null;if(source!=null)source.Dispose();source=null;keys.Clear();}
    public void Dispose(){try{CloseWriter();}finally{CloseReader();}}
    public void Handle(string message,string language){
        Command c=null;
        try {
            c=json.Deserialize<Command>(message);
            switch(c.op){
            case "folder":
                RunPicker("folder", delegate {
                    using(var d=new FolderBrowserDialog()){
                        d.Description=language=="en"?"Choose a parent folder for recordings":"选择录制保存目录";
                        if(Directory.Exists(c.path))d.SelectedPath=c.path;
                        Send(new {op="folder",path=d.ShowDialog(owner)==DialogResult.OK?d.SelectedPath:""});
                    }
                });
                break;
            case "begin":
                if(Recording || reader!=null)throw new InvalidOperationException("Session already active.");
                if(!Directory.Exists(c.path))throw new DirectoryNotFoundException(c.path);
                recordingDir=Path.Combine(Path.GetFullPath(c.path),"CSI-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8));
                Directory.CreateDirectory(recordingDir);
                var meta=new {format="ESPectre-CSI",version=1,startedUtc=DateTime.UtcNow.ToString("o"),device=c.device,room=c.room,person=c.person,port=c.port,endpoint=c.endpoint};
                File.WriteAllText(Path.Combine(recordingDir,"session.csi.json"),json.Serialize(meta),new UTF8Encoding(false));
                raw=new FileStream(Path.Combine(recordingDir,"frames.espr"),FileMode.CreateNew,FileAccess.Write,FileShare.Read);
                csv=new StreamWriter(Path.Combine(recordingDir,"metrics.csv"),false,new UTF8Encoding(true));csv.WriteLine(c.header);csv.Flush();
                journal=new BinaryWriter(new FileStream(Path.Combine(recordingDir,"timeline.bin"),FileMode.CreateNew,FileAccess.Write,FileShare.Read));
                last=0;Send(new {op="begun",path=recordingDir});break;
            case "F":case "K":case "M":
                if(Recording)Write(c);break;
            case "end":
                if(Recording){WriteEvent((byte)'E',c.t,new byte[0]);CloseWriter();Send(new {op="saved",path=recordingDir});}break;
            case "open":
                if(Recording)throw new InvalidOperationException("Recording is active.");
                string file=c.path;
                if(string.IsNullOrWhiteSpace(file)){
                    RunPicker("open", delegate {
                        using(var d=new OpenFileDialog()){
                            d.Filter="CSI session (session.csi.json)|session.csi.json";
                            d.FileName="session.csi.json";
                            if(Directory.Exists(recordingDir))d.InitialDirectory=recordingDir;
                            if(d.ShowDialog(owner)==DialogResult.OK)Open(d.FileName);
                            else Send(new {op="cancelOpen"});
                        }
                    });
                    break;
                }
                Open(file);break;
            case "close":CloseReader();break;
            case "seek":case "read":
                if(reader==null)return;
                if(c.op=="seek"){
                    var key=keys.FindLast(x=>x.Key<=c.t);reader.BaseStream.Position=key.Value;
                }
                Read(c.t,c.epoch,c.op=="seek");break;
            }
        } catch(Exception ex) {
            if(c!=null && (c.op=="begin"||c.op=="F"||c.op=="K"||c.op=="M"||c.op=="end")){
                try{CloseWriter();}catch(IOException){}
            } else if(c!=null && (c.op=="open"||c.op=="read"||c.op=="seek"))CloseReader();
            Send(new {op="error",action=c==null?"":c.op,detail=ex.Message});
        }
    }
    // Modal dialogs run after WebView2 has returned from WebMessageReceived.
    void RunPicker(string action,Action show){
        owner.BeginInvoke((Action)delegate {
            try{show();}
            catch(Exception ex){
                if(action=="open")CloseReader();
                Send(new {op="error",action=action,detail=ex.Message});
            }
        });
    }
    static byte[] Zip(byte[] input) {
        using(var result=new MemoryStream()){using(var zip=new GZipStream(result,CompressionLevel.Fastest,true))zip.Write(input,0,input.Length);return result.ToArray();}
    }
    static string Unzip(byte[] bytes) {
        using(var result=new MemoryStream())using(var zip=new GZipStream(new MemoryStream(bytes),CompressionMode.Decompress)){
            var buffer=new byte[8192];int n;while((n=zip.Read(buffer,0,buffer.Length))>0){if(result.Length+n>Limit)throw new InvalidDataException("Checkpoint exceeds limit.");result.Write(buffer,0,n);}
            return Encoding.UTF8.GetString(result.ToArray());
        }
    }
    void Write(Command c){
        byte[] bytes;
        if(c.op=="F"){
            var frames=Convert.FromBase64String(c.payload);
            long offset=raw.Position;raw.Write(frames,0,frames.Length);
            using(var mem=new MemoryStream())using(var w=new BinaryWriter(mem)){w.Write(offset);w.Write(frames.Length);bytes=mem.ToArray();}
        }else{
            bytes=Encoding.UTF8.GetBytes(c.payload);
            if(bytes.Length>Limit)throw new InvalidDataException("Session event exceeds limit.");
            if(c.op=="K")bytes=Zip(bytes);
        }
        WriteEvent((byte)c.op[0],c.t,bytes);
        if(c.op=="M"){csv.WriteLine(c.csv);raw.Flush();csv.Flush();journal.Flush();}
    }
    void WriteEvent(byte tag,long t,byte[] data){
        last=Math.Max(last,t);journal.Write(tag);journal.Write(last);journal.Write(data.Length);journal.Write(data);
    }
    void Open(string file){
        CloseReader(); if(Directory.Exists(file))file=Path.Combine(file,"session.csi.json");
        var dir=Path.GetDirectoryName(Path.GetFullPath(file));
        if(new FileInfo(file).Length>65536)throw new InvalidDataException("Invalid session metadata.");
        var meta=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(file));
        if(!meta.ContainsKey("format")||!Equals(meta["format"],"ESPectre-CSI")||Convert.ToInt32(meta["version"])!=1)throw new InvalidDataException("Unsupported session format.");
        reader=new BinaryReader(File.OpenRead(Path.Combine(dir,"timeline.bin")));
        source=File.OpenRead(Path.Combine(dir,"frames.espr"));duration=0;bool complete=false;
        var s=reader.BaseStream;
        while(s.Position<s.Length){
            long pos=s.Position;if(s.Length-pos<13)throw new InvalidDataException("Incomplete event header.");
            char kind=(char)reader.ReadByte();long t=reader.ReadInt64();int size=reader.ReadInt32();
            if("KFME".IndexOf(kind)<0||t<duration||size<0||size>Limit||size>s.Length-s.Position)throw new InvalidDataException("Invalid timeline.");
            if(kind=='K')keys.Add(new KeyValuePair<long,long>(t,pos));
            if(kind=='F'){
                if(size!=12)throw new InvalidDataException("Invalid frame index.");
                long start=reader.ReadInt64();int len=reader.ReadInt32();
                if(start<0||len<=0||len>Limit||start>source.Length-len)throw new InvalidDataException("Missing raw CSI frames.");
            }else s.Position+=size;
            duration=t;complete=kind=='E';
        }
        if(keys.Count==0 || keys[0].Value!=0)throw new InvalidDataException("No initial visualization checkpoint.");
        s.Position=0;Send(new {op="opened",path=dir,meta=meta,duration=duration,complete=complete});
    }
    void Read(long until,int epoch,bool reset){
        var events=new List<object>();var s=reader.BaseStream;int budget=0;
        while(s.Position<s.Length){
            long pos=s.Position;char k=(char)reader.ReadByte();long t=reader.ReadInt64();int n=reader.ReadInt32();
            if(t>until || budget>512000){s.Position=pos;break;}
            string payload=null;
            if(k=='F'){
                source.Position=reader.ReadInt64();int length=reader.ReadInt32();byte[] bytes=new byte[length];int used=0;
                while(used<length){int count=source.Read(bytes,used,length-used);if(count<=0)throw new EndOfStreamException();used+=count;}
                payload=Convert.ToBase64String(bytes);
            }else if(k=='M')payload=Encoding.UTF8.GetString(reader.ReadBytes(n));
            else if(k=='K' && reset && events.Count==0)payload=Unzip(reader.ReadBytes(n));
            else s.Position+=n;
            if(payload!=null){events.Add(new {k=k.ToString(),t=t,p=payload});budget+=payload.Length;}
        }
        bool more=false;
        if(s.Position<s.Length){long pos=s.Position;reader.ReadByte();more=reader.ReadInt64()<=until;s.Position=pos;}
        Send(new {op="batch",epoch=epoch,events=events,more=more});
    }
}
