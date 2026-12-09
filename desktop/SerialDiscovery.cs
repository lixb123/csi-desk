using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading;

internal static class SerialDiscovery {
    static readonly byte[] Header=Encoding.ASCII.GetBytes("IMPROV");
    static readonly byte[] StateRequest=BuildRequest();

    static byte[] BuildRequest() {
        // Improv v1 RPC GET_CURRENT_STATE, with no arguments.
        var bytes=new byte[]{73,77,80,82,79,86,1,3,2,2,0,0,10};
        bytes[11]=(byte)(bytes.Take(11).Sum(b=>(int)b)&255);
        return bytes;
    }
    public static string[] Ports() {
        return SerialPort.GetPortNames().Where(p=>System.Text.RegularExpressions.Regex.IsMatch(p,@"^COM[0-9]+$"))
            .Distinct().OrderBy(p=>p.Length).ThenBy(p=>p,StringComparer.Ordinal).ToArray();
    }
    // Called on a worker thread. Only query the one port selected by the user.
    public static string Resolve(string name,CancellationToken cancel) {
        using(var port=Open(name)) {
            var pending=new List<byte>(); var block=new byte[512];
            var clock=Stopwatch.StartNew(); long next=0; int state=-1;
            while(clock.ElapsedMilliseconds<7000) {
                cancel.ThrowIfCancellationRequested();
                if(clock.ElapsedMilliseconds>=next){port.Write(StateRequest,0,StateRequest.Length);next=clock.ElapsedMilliseconds+900;}
                int count;
                try { count=port.Read(block,0,block.Length); } catch(TimeoutException){continue;}
                for(int i=0;i<count;i++)pending.Add(block[i]);
                foreach(var frame in Frames(pending)){
                    if(frame.State>=0)state=frame.State;
                    if(frame.Command==2 && frame.Target!=null)return frame.Target;
                }
            }
            throw new InvalidDataException(state==1 || state==2 || state==3?"wifi":"noReply");
        }
    }
    static SerialPort Open(string name){
        var port=new SerialPort(name,115200,Parity.None,8,StopBits.One){DtrEnable=false,RtsEnable=false,ReadTimeout=120,WriteTimeout=1000};
        try{port.Open();return port;}catch{port.Dispose();throw;}
    }
    internal sealed class Frame {
        public int Type,State=-1,Command=-1,Error;
        public string Target;
    }
    internal static IEnumerable<Frame> Frames(List<byte> pending) {
        while(pending.Count>=Header.Length) {
            int first=pending.IndexOf(Header[0]);
            if(first<0){pending.Clear();break;}
            if(first>0)pending.RemoveRange(0,first);
            if(pending.Count<Header.Length)break;
            if(!pending.Take(6).SequenceEqual(Header)){pending.RemoveAt(0);continue;}
            if(pending.Count<9)break;
            if(pending[6]!=1){pending.RemoveAt(0);continue;}
            int len=pending[8],end=9+len;
            if(pending.Count<=end)break;
            if((pending.Take(end).Sum(b=>(int)b)&255)!=pending[end]){pending.RemoveAt(0);continue;}
            int type=pending[7];byte[] data=pending.GetRange(9,len).ToArray();pending.RemoveRange(0,end+1);
            Frame f=new Frame{Type=type};
            if(type==1 && len==1)f.State=data[0];
            if(type==2 && len==1)f.Error=data[0];
            if(type==4 && len>=2){
                int n=data[1];
                if(n!=len-2 && !(n==len-3 && data[len-1]==0))continue;
                if(n==0 || data[2]+1==n){
                    f.Command=data[0];
                    if(n>0)f.Target=Target(Encoding.UTF8.GetString(data,3,data[2]));
                }
            }
            yield return f;
        }
    }
    static string Target(string text){
        Uri url;
        if(!Uri.TryCreate(text,UriKind.Absolute,out url)||(url.Scheme!="http"&&url.Scheme!="https"))return null;
        var targets=url.Query.TrimStart('?').Split('&').Where(x=>x.StartsWith("target=",StringComparison.Ordinal)).ToArray();
        return targets.Length==0?url.Authority:targets.Length==1?Uri.UnescapeDataString(targets[0].Substring(7)):null;
    }
    public static byte[] WifiRequest(string ssid,string password){
        int ns=Encoding.UTF8.GetByteCount(ssid),np=Encoding.UTF8.GetByteCount(password);
        if(ns<1||ns>32||ssid.IndexOf('\0')>=0)throw new InvalidDataException("ssid");
        if(np>63||password.IndexOf('\0')>=0)throw new InvalidDataException("password");
        var bytes=new byte[15+ns+np];Header.CopyTo(bytes,0);bytes[6]=1;bytes[7]=3;
        bytes[8]=(byte)(4+ns+np);bytes[9]=1;bytes[10]=(byte)(2+ns+np);bytes[11]=(byte)ns;
        Encoding.UTF8.GetBytes(ssid,0,ssid.Length,bytes,12);bytes[12+ns]=(byte)np;
        Encoding.UTF8.GetBytes(password,0,password.Length,bytes,13+ns);
        bytes[bytes.Length-2]=(byte)(bytes.Take(bytes.Length-2).Sum(x=>(int)x)&255);
        bytes[bytes.Length-1]=10;return bytes;
    }
    internal sealed class JoinResult {
        public bool Joining,Confirmed;
        public string Address;
        public void Apply(Frame f){
            if(f.Error!=0)throw new InvalidDataException("improv"+f.Error);
            if(f.State==3)Joining=true;
            if(f.State==4 && Joining)Confirmed=true;
            if(f.Command==1)Confirmed=true;
            if(Confirmed && (f.Command==1||f.Command==2) && f.Target!=null && CaptureWindow.Endpoint(f.Target)!=null)Address=f.Target;
        }
    }
    public static string Provision(string name,byte[] request,CancellationToken cancel,Action joining){
        using(var port=Open(name)){
            var clock=Stopwatch.StartNew();
            return Exchange(request,cancel,joining,bytes=>port.Write(bytes,0,bytes.Length),
                buffer=>port.Read(buffer,0,buffer.Length),port.DiscardInBuffer,()=>clock.ElapsedMilliseconds);
        }
    }
    internal static string Exchange(byte[] request,CancellationToken cancel,Action joining,Action<byte[]> write,Func<byte[],int> read,Action discard,Func<long> now){
        var pending=new List<byte>();var block=new byte[512];
        bool sent=false;var result=new JoinResult();long poll=0,until=15000;
        while(now()<until){
            cancel.ThrowIfCancellationRequested();
            if(now()>=poll && (!sent||result.Joining||result.Confirmed)){
                write(StateRequest);poll=now()+(sent?1500:800);
            }
            int count;
            try{count=read(block);}catch(TimeoutException){continue;}
            catch(IOException){if(result.Confirmed)return result.Address;throw;}
            for(int i=0;i<count;i++)pending.Add(block[i]);
            bool ready=false;
            foreach(var f in Frames(pending)){
                if(!sent){
                    if(f.State==1)throw new InvalidDataException("improv4");
                    if(f.State==2||f.State==4)ready=true;
                }else{
                    bool wasConfirmed=result.Confirmed;result.Apply(f);
                    if(!wasConfirmed && result.Confirmed){until=now()+3500;poll=0;}
                }
            }
            if(ready && !sent){
                cancel.ThrowIfCancellationRequested();pending.Clear();discard();
                write(request);sent=true;joining();
                until=now()+60000;poll=now()+2000;
            }
            if(result.Address!=null)return result.Address;
        }
        if(result.Confirmed)return null;
        throw new InvalidDataException(sent?"joinTimeout":"noReply");
    }
}
