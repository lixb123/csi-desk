using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// An ESP-IDF manifest supplies data only. Never forward a command line from the selected folder.
internal sealed class FlashPackage {
    internal sealed class Image {
        public long Offset, Length;
        public string Path, Name;
    }
    public string Folder, Chip;
    public readonly List<Image> Images=new List<Image>();
    readonly List<string> options=new List<string>();
    static InvalidDataException Invalid(string zh,string en){return new InvalidDataException(zh+" / "+en);}
    static Dictionary<string,object> Section(Dictionary<string,object> map,string key){
        object obj; if(!map.TryGetValue(key,out obj)||!(obj is Dictionary<string,object>))
            throw Invalid("固件清单缺少字段","Missing manifest section: "+key);
        return (Dictionary<string,object>)obj;
    }
    public static FlashPackage Load(string folder){
        string root=Path.GetFullPath(folder),manifest=Path.Combine(root,"flasher_args.json");
        if(!File.Exists(manifest)||new FileInfo(manifest).Length>262144)
            throw Invalid("请选择含 flasher_args.json 的构建目录","Select the build folder containing flasher_args.json");
        var json=new JavaScriptSerializer();
        var map=json.DeserializeObject(File.ReadAllText(manifest)) as Dictionary<string,object>;
        if(map==null)throw Invalid("固件清单无效","Invalid manifest");
        var extra=Section(map,"extra_esptool_args");
        object chip;
        if(!extra.TryGetValue("chip",out chip)||!(chip is string)||!Regex.IsMatch((string)chip,@"\Aesp32(?:c[2356]|c61|h2|p4|s[23])?\z"))
            throw Invalid("固件芯片型号缺失或不受支持","Missing or unsupported chip target");
        var p=new FlashPackage{Folder=root,Chip=(string)chip};
        foreach(var entry in map.Values.OfType<Dictionary<string,object>>()){
            object encrypted;
            if(entry.TryGetValue("encrypted",out encrypted)&&!string.Equals(Convert.ToString(encrypted),"false",StringComparison.OrdinalIgnoreCase))
                throw Invalid("此入口仅支持未加密镜像","Encrypted images require their own provisioning workflow");
        }
        object writeArgs;
        if(!map.TryGetValue("write_flash_args",out writeArgs)||!(writeArgs is object[]))
            throw Invalid("缺少烧录设置","Missing write_flash_args");
        var args=(object[])writeArgs;
        var allowed=new Dictionary<string,string>{{"--flash-mode","keep|qio|qout|dio|dout"},{"--flash-freq","keep|80m|60m|48m|40m|30m|26m|24m|20m|16m|15m|12m"},{"--flash-size","keep|detect|1MB|2MB|4MB|8MB|16MB|32MB|64MB|128MB"}};
        if(args.Length%2!=0)throw Invalid("烧录设置不完整","Incomplete flash settings");
        long limit=0x100000000L;
        for(int i=0;i<args.Length;i+=2){
            string key=Convert.ToString(args[i]).Replace('_','-'),v=Convert.ToString(args[i+1]),choices;
            if(!allowed.TryGetValue(key,out choices)||!choices.Split('|').Contains(v)||p.options.Contains(key))
                throw Invalid("不支持此烧录设置","Unsupported flash option: "+key);
            if(key=="--flash-size" && v.EndsWith("MB"))limit=long.Parse(v.Substring(0,v.Length-2))*1048576L;
            p.options.Add(key);p.options.Add(v);
        }
        string prefix=root.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        foreach(var pair in Section(map,"flash_files")){
            long offset;string name=pair.Value as string;
            if(!Regex.IsMatch(pair.Key,@"\A0[xX][0-9a-fA-F]{1,8}\z")||!long.TryParse(pair.Key.Substring(2),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out offset)
                    ||offset%4096!=0||string.IsNullOrWhiteSpace(name)||Path.IsPathRooted(name)||name.Contains(":")||!name.EndsWith(".bin",StringComparison.OrdinalIgnoreCase))
                throw Invalid("无效的镜像文件或扇区地址","Invalid image path or sector offset");
            var file=new FileInfo(Path.GetFullPath(Path.Combine(root,name)));
            if(!file.FullName.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)||!file.Exists||file.Length<=0||offset+file.Length>limit)
                throw Invalid("镜像缺失、越界或超出闪存容量","Missing or out-of-bounds image: "+name);
            for(FileSystemInfo item=file;item!=null&&!string.Equals(item.FullName,root,StringComparison.OrdinalIgnoreCase);item=item is FileInfo?((FileInfo)item).Directory:((DirectoryInfo)item).Parent)
                if((item.Attributes&FileAttributes.ReparsePoint)!=0)throw Invalid("不支持链接的镜像路径","Linked image paths are unsupported");
            p.Images.Add(new Image{Offset=offset,Length=file.Length,Name=name,Path=file.FullName});
        }
        p.Images.Sort((a,b)=>a.Offset.CompareTo(b.Offset));
        if(p.Images.Count==0)throw Invalid("没有可烧录的镜像","Empty image list");
        for(int i=1;i<p.Images.Count;i++)if(p.Images[i].Offset<p.Images[i-1].Offset+p.Images[i-1].Length)
            throw Invalid("镜像扇区重叠","Overlapping flash regions");
        return p;
    }
    public string Arguments(string port,bool verify){
        if(!Regex.IsMatch(port,@"\ACOM[0-9]+\z"))throw new ArgumentException("Invalid COM port");
        var a=new List<string>{"--chip",Chip,"--port",port,"--baud","460800",verify?"verify-flash":"write-flash"};
        a.AddRange(options);
        foreach(var img in Images){a.Add("0x"+img.Offset.ToString("X"));a.Add("\""+img.Path+"\"");}
        return string.Join(" ",a);
    }
}

internal sealed class FirmwareDialog:Form {
    readonly bool english;
    readonly string port;
    FlashPackage package;
    bool running;
    readonly Label path=new Label{AutoEllipsis=true,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
    readonly TextBox log=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,Dock=DockStyle.Fill};
    readonly Button folder=new Button{AutoSize=true},write=new Button{AutoSize=true},verify=new Button{AutoSize=true};
    string T(string zh,string en){return english?en:zh;}
    public FirmwareDialog(string com,string language){
        port=com;english=language=="en";Text=T("固件烧录","Firmware flashing")+" · "+port;
        Size=new Size(760,510);MinimumSize=new Size(570,400);StartPosition=FormStartPosition.CenterParent;
        var box=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(14),ColumnCount=1,RowCount=5};
        for(int i=0;i<5;i++)box.RowStyles.Add(new RowStyle(i==3?SizeType.Percent:SizeType.AutoSize,i==3?100:0));
        var choose=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};folder.Text=T("选择固件文件夹…","Choose firmware folder…");choose.Controls.Add(folder);
        box.Controls.Add(choose,0,0);path.Height=25;path.Text=T("选择含 flasher_args.json 的目录","Choose the folder containing flasher_args.json");box.Controls.Add(path,0,1);
        var info=new Label{AutoSize=true,Margin=new Padding(3,8,3,8),Text=T("烧录会覆盖下列地址。烧录或校验期间请保持 USB 连接。","Flashing overwrites the listed addresses. Keep USB connected during writing or verification.")};
        box.Controls.Add(info,0,2);box.Controls.Add(log,0,3);
        var buttons=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(0,7,0,0)};
        write.Text=T("烧录至 ","Flash to ")+port;verify.Text=T("校验板上固件","Verify installed firmware");
        buttons.Controls.Add(write);buttons.Controls.Add(verify);box.Controls.Add(buttons,0,4);Controls.Add(box);
        write.Enabled=verify.Enabled=false;
        string sample=Path.Combine(Path.GetDirectoryName(typeof(FirmwareDialog).Assembly.Location),"firmware","ESP32-S3");
        if(File.Exists(Path.Combine(sample,"flasher_args.json")))SelectFolder(sample);
        folder.Click+=delegate{using(var d=new FolderBrowserDialog()){
            d.ShowNewFolderButton=false;d.Description=T("选择含 flasher_args.json 的固件文件夹","Select a firmware folder containing flasher_args.json");
            if(package!=null)d.SelectedPath=package.Folder;if(d.ShowDialog(this)==DialogResult.OK)SelectFolder(d.SelectedPath);}};
        write.Click+=async delegate{
            if(package!=null && MessageBox.Show(this,T("覆盖所列闪存区域？","Overwrite the listed flash regions?")+"\n"+port+" · "+package.Chip+"\n"+package.Folder,
                Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes)await Run(false);
        };
        verify.Click+=async delegate{await Run(true);};
        FormClosing+=(s,e)=>{if(running)e.Cancel=true;};
    }
    void SelectFolder(string dir){
        package=null;path.Text=dir;
        try{
            package=FlashPackage.Load(dir);
            log.Text=port+" · "+package.Chip+Environment.NewLine+string.Join(Environment.NewLine,package.Images.Select(x=>"0x"+x.Offset.ToString("X8")+"    "+x.Length.ToString("N0")+" B    "+x.Name));
        }catch(Exception ex){log.Text=ex.Message;}
        write.Enabled=verify.Enabled=package!=null;
    }
    async Task Run(bool check){
        if(running||package==null)return;
        if(!SerialDiscovery.Ports().Contains(port)){Append(T("所选串口已断开","Selected port is disconnected"));return;}
        running=true;write.Enabled=verify.Enabled=folder.Enabled=false;
        bool configure=false;
        try{
            Append(check?T("正在校验…","Verifying…"):T("正在烧录…","Flashing…"));
            int code=await Task.Run(()=>Execute(check));
            configure=code==0 && !check;
            Append(code==0?(check?T("校验通过","Verification passed"):T("烧录完成，设备已请求复位","Flash complete; reset requested")):
                T("操作失败。请查看上方日志，检查型号、串口占用和下载模式。","Operation failed. Check the log, chip type, port availability and download mode."));
        }catch(Exception ex){Append(ex.Message);}
        finally{running=false;write.Enabled=verify.Enabled=folder.Enabled=true;}
        if(configure)DialogResult=DialogResult.OK;
    }
    void Append(string line){log.AppendText(Environment.NewLine+line);log.SelectionStart=log.TextLength;log.ScrollToCaret();}
    int Execute(bool check){
        var locks=new List<FileStream>();
        try{
            foreach(var img in package.Images){
                var stream=File.Open(img.Path,FileMode.Open,FileAccess.Read,FileShare.Read);locks.Add(stream);
                if(stream.Length!=img.Length)throw new IOException(T("镜像已变化，请重新选择目录","Image changed; select the folder again"));
            }
            string exe=DesktopApp.Extract("esptool.exe");
            var start=new ProcessStartInfo(exe,package.Arguments(port,check)){WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
            start.EnvironmentVariables["PYTHONIOENCODING"]="utf-8";start.EnvironmentVariables["NO_COLOR"]="1";
            using(var process=new Process{StartInfo=start}){
                DataReceivedEventHandler output=(s,e)=>{if(!string.IsNullOrWhiteSpace(e.Data))BeginInvoke((Action)(()=>Append(e.Data)));};
                process.OutputDataReceived+=output;process.ErrorDataReceived+=output;
                process.Start();process.BeginOutputReadLine();process.BeginErrorReadLine();process.WaitForExit();return process.ExitCode;
            }
        }finally{foreach(var stream in locks)stream.Dispose();}
    }
}
