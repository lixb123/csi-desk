using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

public static class DesktopApp {
    internal static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ESPectre","CSI Desktop");
    internal static byte[] Resource(string name) {
        using(var input=typeof(DesktopApp).Assembly.GetManifestResourceStream(name))
        using(var ms=new MemoryStream()) { input.CopyTo(ms); return ms.ToArray(); }
    }
    [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr LoadLibrary(string path);
    [DllImport("user32")] static extern bool SetProcessDPIAware();
    static void Prepare() {
        Directory.CreateDirectory(Home);
        var libraries=new System.Collections.Generic.Dictionary<string,Assembly>();
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender,ResolveEventArgs args) {
            string name=new AssemblyName(args.Name).Name;
            if(name=="Microsoft.Web.WebView2.Core" || name=="Microsoft.Web.WebView2.WinForms")
                lock(libraries) {
                    Assembly library;
                    if(!libraries.TryGetValue(name,out library)) libraries[name]=library=Assembly.Load(Resource(name+".dll"));
                    return library;
                }
            return null;
        };
        foreach(string name in new[]{"WebView2Loader.dll","features.dll"}) {
            string path=Extract(name);
            if(LoadLibrary(path)==IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
            if(name=="WebView2Loader.dll") LoaderDirectory=Path.GetDirectoryName(path);
        }
    }
    internal static string Extract(string name) {
        var bytes=Resource(name);
        string digest;
        using(var hash=SHA256.Create()) digest=BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","");
        string folder=Path.Combine(Home,"lib",digest);
        Directory.CreateDirectory(folder);
        string path=Path.Combine(folder,name);
        if(!File.Exists(path)) {
            string tmp=path+"."+Guid.NewGuid().ToString("N");
            File.WriteAllBytes(tmp,bytes);
            try { File.Move(tmp,path); } catch(IOException) { if(!File.Exists(path)) throw; }
            finally { if(File.Exists(tmp)) File.Delete(tmp); }
        }
        using(var hash=SHA256.Create())
        using(var file=File.OpenRead(path))
            if(BitConverter.ToString(hash.ComputeHash(file)).Replace("-","")!=digest)
                throw new IOException("Local component integrity error: "+name);
        return path;
    }
    internal static string LoaderDirectory;
    [STAThread] public static void Main() {
        try {
            SetProcessDPIAware();
            Prepare();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Run();
        } catch(Exception e) { MessageBox.Show(e.Message,"ESPectre CSI",MessageBoxButtons.OK,MessageBoxIcon.Error); }
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Run() {
        CoreWebView2Environment.SetLoaderDllFolderPath(LoaderDirectory);
        Application.Run(new CaptureWindow());
    }
}
public class CaptureWindow : Form {
    internal readonly WebView2 View=new WebView2();
    HttpWebRequest active;
    int generation;
    bool closing;
    readonly SessionArchive archive;
    bool closeApproved,deviceDialogOpen;
    string address="", language="zh",preferredPort="";
    CancellationTokenSource resolving;
    readonly string axesFile=Path.Combine(DesktopApp.Home,"trend-axes.json");
    readonly string pref=Path.Combine(DesktopApp.Home,"preferences.txt");
    [DllImport("features.dll",CallingConvention=CallingConvention.Cdecl)] static extern void reset_features();
    [DllImport("features.dll",CallingConvention=CallingConvention.Cdecl)] static extern int feature_batch(byte[] buffer,int length,[Out] float[] output);
    public CaptureWindow() {
        archive=new SessionArchive(this,Post);
        Text="ESPectre · CSI"; Width=1312; Height=950; MinimumSize=new System.Drawing.Size(860,650);
        StartPosition=FormStartPosition.CenterScreen;
        try { var lines=File.ReadAllLines(pref);
            if(lines.Length>0)language=lines[0]=="en"?"en":"zh";
            if(lines.Length>1 && Endpoint(lines[1])!=null)address=lines[1];
            if(lines.Length>2)preferredPort=lines[2];
        } catch(IOException) {}
        View.Dock=DockStyle.Fill; Controls.Add(View);
        Shown+=async delegate {
            try {
                var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(DesktopApp.Home,"WebView2"));
                await View.EnsureCoreWebView2Async(env);
                using(var graphics=CreateGraphics())
                    View.ZoomFactor=Math.Min(1.0,Math.Max(0.75,120.0/graphics.DpiX));
                View.CoreWebView2.Settings.AreDevToolsEnabled=false;
                View.CoreWebView2.Settings.AreDefaultContextMenusEnabled=false;
                View.CoreWebView2.Settings.AreBrowserAcceleratorKeysEnabled=false;
                View.CoreWebView2.NewWindowRequested+=(s,e)=>e.Handled=true;
                View.CoreWebView2.NavigationStarting+=(s,e)=>{ if(e.Uri!="about:blank" && !e.Uri.StartsWith("data:text/html",StringComparison.OrdinalIgnoreCase)) e.Cancel=true; };
                View.CoreWebView2.WebMessageReceived+=(s,e)=>OnMessage(e.TryGetWebMessageAsString());
                View.NavigateToString(Encoding.UTF8.GetString(DesktopApp.Resource("desktop.html")));
            } catch(Exception ex) {
                MessageBox.Show("请检查 Microsoft Edge WebView2 Runtime。安装说明见发布包 README。 / Check the WebView2 Runtime (see README).\n"+ex.Message,Text);
                Close();
            }
        };
        FormClosing+=(sender,e)=>{ if(archive.Recording && !closeApproved){e.Cancel=true;Post("closing");return;} closing=true; archive.Dispose(); if(resolving!=null)resolving.Cancel(); if(active!=null) active.Abort(); };
    }
    void Save() {
        try { File.WriteAllLines(pref,new[]{language,address,preferredPort}); } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }
    internal static Uri Endpoint(string value) {
        Uri u;
        if(!Uri.TryCreate("http://"+value,UriKind.Absolute,out u) || u.AbsolutePath!="/" ||
            u.Query!="" || u.Fragment!="" || u.UserInfo!="" || u.Port<1) return null;
        IPAddress ip;
        if(!IPAddress.TryParse(u.Host,out ip) || ip.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork) return null;
        var b=ip.GetAddressBytes();
        if(!(b[0]==10 || (b[0]==192 && b[1]==168) || (b[0]==172 && b[1]>=16 && b[1]<=31) || b[0]==127 || (b[0]==169 && b[1]==254))) return null;
        return new UriBuilder("http",ip.ToString(),value.Contains(":")?u.Port:62587,"/espectre/v1/csi").Uri;
    }
    void Post(string message) { if(!closing) View.CoreWebView2.PostWebMessageAsString(message); }
    async void OnMessage(string msg) {
        bool flash=msg.StartsWith("firmware|",StringComparison.Ordinal);
        if(flash || msg.StartsWith("wifi|",StringComparison.Ordinal)){
            string port=msg.Substring(msg.IndexOf('|')+1);
            if(deviceDialogOpen || closing || active!=null || resolving!=null || archive.Recording || !SerialDiscovery.Ports().Contains(port))return;
            deviceDialogOpen=true;
            BeginInvoke((Action)delegate{
                string next=null,target=null;
                try{
                    bool configure=!flash;
                    if(flash)using(var dialog=new FirmwareDialog(port,language))configure=dialog.ShowDialog(this)==DialogResult.OK;
                    if(configure)using(var wifi=new WifiDialog(port,language)){
                        wifi.ShowDialog(this);
                        if(wifi.Connected){next=wifi.NextAction;target=wifi.Address;preferredPort=port;address=target??"";Save();}
                    }
                }finally{
                    deviceDialogOpen=false;Post("ports|"+preferredPort+"|"+string.Join(",",SerialDiscovery.Ports()));
                    if(next!=null)Post("provisioned|"+port+"|"+target+"|"+next);
                }
            });
            return;
        }
        if(deviceDialogOpen)return;
        if(msg=="closeApproved"){closeApproved=true;Close();return;}
        if(msg.StartsWith("archive|")){archive.Handle(msg.Substring(8),language);return;}
        if(msg.StartsWith("axes|",StringComparison.Ordinal)){
            if(msg.Length<=4096)try{File.WriteAllText(axesFile,msg.Substring(5));}catch(IOException){}catch(UnauthorizedAccessException){}
            return;
        }
        if(msg=="ready"){
            Post("settings|"+language+"|"+address);
            try{if(File.Exists(axesFile) && new FileInfo(axesFile).Length<=4096)Post("axes|"+File.ReadAllText(axesFile));}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        if(msg=="ready" || msg=="ports") { Post("ports|"+preferredPort+"|"+string.Join(",",SerialDiscovery.Ports())); return; }
        if(msg=="lang|zh" || msg=="lang|en") { language=msg.Substring(5); Save(); return; }
        if(msg=="stop") { if(resolving!=null)resolving.Cancel(); if(active!=null) active.Abort(); return; }
        if(msg.StartsWith("samples|")) {
            var parts=msg.Split('|');
            if(parts.Length!=3 || parts[1]!=generation.ToString() || active==null) return;
            var samples=Convert.FromBase64String(parts[2]); var values=new float[8];
            if(samples.Length==0) { reset_features(); Post("features|"+generation+"|"); return; }
            int valid=feature_batch(samples,samples.Length,values);
            Post("features|"+generation+"|"+(valid==0?"":string.Join(",",values.Select(v=>v.ToString("R",CultureInfo.InvariantCulture)))));
            return;
        }
        bool serial=msg.StartsWith("serial|");
        if((!serial && !msg.StartsWith("start|")) || active!=null || resolving!=null) return;
        var input=msg.Substring(serial?7:6).Trim();
        if(serial) {
            string selected=input;
            if(!SerialDiscovery.Ports().Contains(selected)){ Post("end|noPort");return; }
            using(var probe=new CancellationTokenSource()) {
                resolving=probe;
                try {
                    input=await Task.Run(()=>SerialDiscovery.Resolve(selected,probe.Token));
                    probe.Token.ThrowIfCancellationRequested();
                } catch(OperationCanceledException){Post("end|stopped");return;}
                  catch(UnauthorizedAccessException){Post("end|busyPort");return;}
                  catch(InvalidDataException ex){Post("end|"+ex.Message);return;}
                  catch(IOException){Post("end|portIO");return;}
                  catch(InvalidOperationException){Post("end|portIO");return;}
                  catch(TimeoutException){Post("end|noReply");return;}
                finally { resolving=null; }
            }
            if(closing)return;
            if(Endpoint(input)==null){Post("end|badPortAddress");return;}
            preferredPort=selected; Post("resolved|"+input);
        }
        Uri endpoint=Endpoint(input);
        if(endpoint==null) { Post("end|address"); return; }
        address=input; Save(); generation++; reset_features();
        var request=(HttpWebRequest)WebRequest.Create(endpoint);
        request.Proxy=null; request.AllowAutoRedirect=false; request.Accept="application/octet-stream";
        request.Headers["Origin"]="http://localhost"; active=request; bool timedOut=false;
        var activity=Stopwatch.StartNew();
        var watchdog=new System.Windows.Forms.Timer {Interval=500};
        watchdog.Tick+=delegate { if(activity.ElapsedMilliseconds>8000) { timedOut=true; request.Abort(); } };
        watchdog.Start();
        string result="eof";
        Post("starting|"+generation);
        try {
            using(var response=(HttpWebResponse)await request.GetResponseAsync())
            using(var stream=response.GetResponseStream())
            using(var batch=new MemoryStream()) {
                if(!response.ContentType.StartsWith("application/octet-stream",StringComparison.OrdinalIgnoreCase)) { result="protocol"; return; }
                byte[] buffer=new byte[8192]; var cadence=Stopwatch.StartNew();
                while(!closing) {
                    int read=await stream.ReadAsync(buffer,0,buffer.Length);
                    if(read==0) break;
                    activity.Restart(); batch.Write(buffer,0,read);
                    if(cadence.ElapsedMilliseconds>=30 || batch.Length>=16384) {
                        Post("data|"+generation+"|"+Convert.ToBase64String(batch.GetBuffer(),0,(int)batch.Length));
                        batch.SetLength(0); cadence.Restart();
                    }
                }
            }
        } catch(WebException e) {
            var response=e.Response as HttpWebResponse;
            result=timedOut?"timeout":e.Status==WebExceptionStatus.RequestCanceled?"stopped":
                response==null?"network":"http "+(int)response.StatusCode;
            if(response!=null)response.Dispose();
        } catch(IOException) { result=timedOut?"timeout":"closed"; }
          catch(ObjectDisposedException) { result="closed"; }
        finally {
            watchdog.Stop(); watchdog.Dispose(); active=null;
            Post("end|"+result);
        }
    }
}
