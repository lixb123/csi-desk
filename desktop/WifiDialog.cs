using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class WifiDialog:Form {
    readonly bool english;
    readonly string port;
    readonly TextBox ssid=new TextBox{Dock=DockStyle.Fill},password=new TextBox{Dock=DockStyle.Fill,UseSystemPasswordChar=true};
    readonly Label status=new Label{AutoSize=true,MaximumSize=new Size(430,0),Margin=new Padding(3,10,3,10)};
    readonly Button connect=new Button{AutoSize=true},record=new Button{AutoSize=true},preview=new Button{AutoSize=true},done=new Button{AutoSize=true};
    CancellationTokenSource waiting;
    public bool Connected{get;private set;}
    public string Address{get;private set;}
    public string NextAction{get;private set;}
    string T(string zh,string en){return english?en:zh;}
    public WifiDialog(string name,string language){
        port=name;english=language=="en";NextAction="done";Text=T("Wi-Fi 配网","Wi-Fi setup")+" · "+port;
        StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=MinimizeBox=false;AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;
        var panel=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=1,Padding=new Padding(16),MinimumSize=new Size(460,0)};
        panel.Controls.Add(new Label{Text=T("2.4 GHz Wi-Fi 名称（SSID）","2.4 GHz Wi-Fi name (SSID)"),AutoSize=true});
        panel.Controls.Add(ssid);
        panel.Controls.Add(new Label{Text=T("Wi-Fi 密码（开放网络留空）","Wi-Fi password (leave blank for an open network)"),AutoSize=true,Margin=new Padding(3,9,3,2)});
        panel.Controls.Add(password);panel.Controls.Add(status);
        var actions=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};
        connect.Text=T("连接 Wi-Fi","Connect to Wi-Fi");record.Text=T("采集并录制","Record CSI");preview.Text=T("实时预览","Live preview");done.Text=T("关闭","Close");
        actions.Controls.AddRange(new Control[]{connect,record,preview,done});panel.Controls.Add(actions);Controls.Add(panel);
        status.Text=T("通过所选串口发送给板子。电脑与板子需能通过局域网互访。","Settings are sent over the selected USB port. The PC must be able to reach the board on the LAN.");
        record.Visible=preview.Visible=false;AcceptButton=connect;CancelButton=done;
        connect.Click+=async delegate{await Join();};
        record.Click+=delegate{NextAction="record";Close();};preview.Click+=delegate{NextAction="preview";Close();};
        done.Click+=delegate{Close();};
        FormClosing+=(s,e)=>{if(waiting!=null){e.Cancel=true;waiting.Cancel();}else password.Clear();};
    }
    string Failure(Exception e){
        switch(e.Message){
        case "ssid":return T("请输入 1–32 字节的 Wi-Fi 名称。","Enter a Wi-Fi name of 1–32 bytes.");
        case "password":return T("Wi-Fi 密码最多 63 字节。","The Wi-Fi password can contain up to 63 bytes.");
        case "improv3":return T("板子未能连接。请检查 2.4 GHz 网络名称、密码和信号。","The board could not join. Check the 2.4 GHz network name, password, and signal.");
        case "improv1":return T("固件拒绝了网络参数。请检查名称和密码。","The firmware rejected the Wi-Fi settings. Check the name and password.");
        case "improv4":return T("固件尚未授权配网。","The firmware has not authorized provisioning.");
        case "joinTimeout":return T("60 秒内未收到此次连接的确认。请检查网络或重试。","No confirmation for this connection within 60 seconds. Check the network or retry.");
        case "noReply":return T("板子未就绪。检查端口和 Improv 固件，待板子启动后重试。","The board did not respond. Check the port and Improv firmware, let the board boot, then retry.");
        }
        if(e is UnauthorizedAccessException)return T("串口被占用。关闭其他串口程序后重试。","Port access denied. Close other serial programs and retry.");
        if(e is InvalidDataException)return T("固件报告配网失败。","The firmware reported a provisioning error.");
        return T("串口通信失败。检查 USB 连接和所选端口。","Serial communication failed. Check the USB cable and selected port.");
    }
    async Task Join(){
        if(waiting!=null||Connected)return;
        byte[] frame;
        try{frame=SerialDiscovery.WifiRequest(ssid.Text,password.Text);}catch(InvalidDataException e){status.Text=Failure(e);return;}
        password.Clear();
        waiting=new CancellationTokenSource();var cancel=waiting.Token;
        connect.Enabled=ssid.Enabled=password.Enabled=false;done.Text=T("取消等待","Stop waiting");
        status.Text=T("正在检查串口与固件…","Checking the port and firmware…");
        try{
            Address=await Task.Run(()=>SerialDiscovery.Provision(port,frame,cancel,()=>BeginInvoke((Action)(()=>status.Text=T("等待 ESP32 连接 Wi-Fi…","Waiting for the ESP32 to join Wi-Fi…")))));
            if(!cancel.IsCancellationRequested){
                Connected=true;
                status.Text=Address!=null?T("已连接 · ","Connected · ")+Address:T("板子已确认连接。开始采集时将重新读取地址。","Connection confirmed. The address will be requested when capture starts.");
                connect.Visible=false;record.Visible=preview.Visible=true;AcceptButton=preview;
            }
        }catch(OperationCanceledException){}catch(Exception e){status.Text=Failure(e);}
        finally{
            Array.Clear(frame,0,frame.Length);waiting.Dispose();waiting=null;
            done.Text=T("完成","Done");if(!Connected)connect.Enabled=ssid.Enabled=password.Enabled=true;
            if(cancel.IsCancellationRequested)Close();
        }
    }
}
