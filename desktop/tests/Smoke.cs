// Integration harness for the packaged application. Pass EXE, output directory and test endpoint.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
class Smoke {
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window,uint command);
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window,uint msg,IntPtr w,IntPtr l);
 static async Task AcceptPicker(Form owner,string click){
   await Eval(click);var watch=Stopwatch.StartNew();
   while(watch.ElapsedMilliseconds<5000){
     IntPtr dialog=GetWindow(owner.Handle,6); // GW_ENABLEDPOPUP for this test window
     if(dialog!=IntPtr.Zero && dialog!=owner.Handle){
       PostMessage(dialog,0x0111,new IntPtr(1),IntPtr.Zero);return;
     }
     await Task.Delay(100);
   }
   throw new Exception("Native picker did not appear");
 }
 static object core; static string output;
 static async Task CheckFlash(string com){
   await Wait("!$('#firmware').disabled && $('#firmware').textContent.includes('烧录')",3000);
   await Eval("$('#firmware').click()");
   Form dlg=null;
   for(int i=0;i<50 && dlg==null;i++){await Task.Delay(100);dlg=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.GetType().Name=="FirmwareDialog");}
   if(dlg==null)throw new Exception("Firmware dialog missing");
   try{
     var flags=BindingFlags.NonPublic|BindingFlags.Instance;
     var t=dlg.GetType();
     var logBox=(TextBox)t.GetField("log",flags).GetValue(dlg);
     var write=(Button)t.GetField("write",flags).GetValue(dlg);
     var folder=(Button)t.GetField("folder",flags).GetValue(dlg);
     if(!dlg.Text.Contains(com)||!write.Enabled||!logBox.Text.Contains("0x00020000")||!logBox.Text.Contains("esp32s3"))throw new Exception(logBox.Text);
     var picker=new Timer{Interval=150};int attempts=0;
     picker.Tick+=(s,e)=>{IntPtr h=GetWindow(dlg.Handle,6);if(h!=IntPtr.Zero && h!=dlg.Handle){picker.Stop();PostMessage(h,0x0111,new IntPtr(1),IntPtr.Zero);}else if(++attempts>40){picker.Stop();SendKeys.Send("{ESC}");}};
     picker.Start();folder.PerformClick();picker.Dispose();
     if(!write.Enabled||!logBox.Text.Contains("espectre-native.bin"))throw new Exception("Folder selection failed");
     t.GetMethod("SelectFolder",flags).Invoke(dlg,new object[]{output});
     if(write.Enabled||!logBox.Text.Contains("flasher_args.json"))throw new Exception("Invalid folder accepted");
   }finally{dlg.Close();}
   await Eval("$('#port').value='manual';$('#port').onchange()");await Wait("$('#firmware').disabled",2000);
   await Eval("$('#port').value='"+com+"';$('#port').onchange()");
   log.WriteLine("PASS: selected COM firmware entry, native folder picker, four images, invalid folder rejection, manual IP guard.");
 }
 static async Task CheckTimeWindows(bool replay){
   string result=await Eval(@"(()=>{
     const before=JSON.stringify(trendAxes),original=history.slice();
     function check(group,canvas,idx){
       const buttons=$(group).children,ctx=$(canvas).getContext('2d'),right=$(canvas).getBoundingClientRect().width-6;
       for(const [i,secs] of [10,30,60].entries()){
         let left=null;const points=[];
         const move=ctx.moveTo,line=ctx.lineTo,fill=ctx.fillText;
         const track=fn=>function(x,y){if(ctx.strokeStyle==='#00796e')points.push(x);return fn.call(ctx,x,y)};
         ctx.moveTo=track(move);ctx.lineTo=track(line);
         ctx.fillText=function(s,x,y){if(s==='−'+secs+' s')left=x;return fill.call(ctx,s,x,y)};
         try{buttons[i].click()}finally{ctx.moveTo=move;ctx.lineTo=line;ctx.fillText=fill}
         const end=offline?replayMs:history.at(-1).t;
         const times=history.filter(e=>e.t>=end-secs*1000&&e.t<=end&&Number.isFinite(series[idx].read(e))).map(e=>e.t);
         if(left===null||times.length!==points.length||!times.length||!points.every((x,k)=>Math.abs(x-(right-(end-times[k])*(right-left)/(secs*1000)))<0.01))return false;
         if(buttons[i].getAttribute('aria-pressed')!=='true')return false;
       }
       return true;
     }
     if(!check('#sharedWindow','#trendCanvas',selectedTrend))return 'shared plot';
     $('#sharedWindow').children[0].click();
     for(let p=0;p<5;p++){
       showPage(p);if(!check('#pageWindow','#pageTrendCanvas',pageAxis()))return 'page plot '+p;
       $('#pageWindow').children[p%3].click();
     }
     for(let p=0;p<5;p++){showPage(p);if($('#pageWindow').children[p%3].getAttribute('aria-pressed')!=='true')return 'lost page window'}
     return sharedSeconds===10&&JSON.stringify(trendAxes)===before&&history.length===original.length&&history.every((r,i)=>r===original[i]);
   })()");
   if(result!="true")throw new Exception("Time window plot mismatch: "+result);
   log.WriteLine("PASS: shared and all five page windows, exact drawn sample positions for 10/30/60 s, independent selection, retained history and Y axes ("+(replay?"replay":"live")+").");
 }
 static async Task CheckPageTrends(bool replay){
   for(int p=0;p<5;p++){
     await Eval("showPage("+p+")");
     for(int i=0;i<3;i++){
       await Eval("$('#metrics').children["+i+"].click()");
       await Wait("$('#pageTrend').selectedIndex==="+i+" && $('#metrics').children.length===3 && document.querySelectorAll('#metrics [aria-pressed=true]').length===1 && document.querySelectorAll('.pageHistory canvas').length===1 && !$('#metrics canvas') && [...document.querySelectorAll('#metrics b')].every(n=>n.textContent!=='—') && $('#pageTrendCanvas').getAttribute('aria-label').startsWith(pick(views[page][4]["+i+"]))",3000);
       if(replay)await Wait("series[pageAxis()].read(history.at(-1))===replayRow.pages[page]["+i+"]",2000);
     }
   }
   await Eval("showPage(0);$('#pageTrend').selectedIndex=1;$('#pageTrend').onchange();$('#pageAxisOpen').click();$('#axisMin').value='12';$('#axisMax').value='11';$('#axisApply').click()");
   await Wait("$('#axisEditor').open && $('#axisError').textContent.length>0",2000);
   await Eval("$('#axisMax').value='112';$('#axisApply').click();$('#pageZoomIn').click()");
   await Wait("!$('#axisEditor').open && Math.abs(trendAxes[pageAxis()][1]-trendAxes[pageAxis()][0]-50)<1e-8",2000);
   await Eval("$('#pageZoomOut').click();window.pageLimits=trendAxes[pageAxis()].join(',');showPage(2);$('#metrics').children[0].click();showPage(0)");
   await Wait("pageSelection[0]===1 && trendAxes[pageAxis()].join(',')===pageLimits && JSON.stringify(trendAxes.slice(0,14))===window.sharedLimits",2000);
   log.WriteLine("PASS: 15 selectable metrics, independent Y ranges, one page curve, three readouts, and per-page selection ("+(replay?"replay":"live")+").");
 }
 static StreamWriter log;
 static async Task CheckWifi(string com){
   await Wait("!$('#wifi').disabled && $('#wifi').textContent.includes('配网')",3000);
   await Eval("$('#wifi').click()");
   Form dlg=null;
   for(int i=0;i<50 && dlg==null;i++){await Task.Delay(100);dlg=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.GetType().Name=="WifiDialog");}
   if(dlg==null)throw new Exception("Wi-Fi dialog missing");
   try{
     var f=BindingFlags.NonPublic|BindingFlags.Instance;var t=dlg.GetType();
     if(!dlg.Text.Contains(com)||!((TextBox)t.GetField("password",f).GetValue(dlg)).UseSystemPasswordChar)throw new Exception("Wrong target or password visibility");
     ((Button)t.GetField("connect",f).GetValue(dlg)).PerformClick();
     if(!((Label)t.GetField("status",f).GetValue(dlg)).Text.Contains("32"))throw new Exception("Missing SSID accepted");
   }finally{dlg.Close();}
   string dest=Path.GetFullPath(output).Replace("\\","\\\\").Replace("'","\\'");
   await Eval("$('#saveDir').value='"+dest+"'");
   // Inject only the post-confirmation UI event. Use the real board for discovery and recording.
   core.GetType().GetMethod("PostWebMessageAsString").Invoke(core,new object[]{"provisioned|"+com+"||record"});
   await Wait("state==='live' && recState==='recording' && $('#wifi').disabled && history.length>=2",16000);
   await Eval("$('#record').click()");await Wait("recState==='idle' && recordPath.length>0",5000);
   log.WriteLine("PASS: selected-port Wi-Fi dialog, masked password, missing SSID rejection, simulated confirmation to live COM capture and recording.");
 }
 static async Task<string> Eval(string js) {
   return await (Task<string>)core.GetType().GetMethod("ExecuteScriptAsync").Invoke(core,new object[]{js});
 }
 static async Task Wait(string js,int ms) {
   var clock=Stopwatch.StartNew();
   while(clock.ElapsedMilliseconds<ms){if(await Eval(js)=="true")return;await Task.Delay(150);}
   throw new Exception("Timed out: "+js+"; screen: "+await Eval("document.body.innerText.slice(0,900)"));
 }
 static async Task Snapshot(string name) {
    var m=core.GetType().GetMethod("CapturePreviewAsync");
    using(var f=File.Create(Path.Combine(output,name+".png")))
       await (Task)m.Invoke(core,new object[]{Enum.Parse(m.GetParameters()[0].ParameterType,"Png"),f});
 }
 [STAThread] static int Main(string[] args){
   output=args[1];Directory.CreateDirectory(output);
   log=File.CreateText(Path.Combine(output,"test.log"));log.AutoFlush=true;
   var exe=Assembly.LoadFrom(args[0]);var timer=new Timer{Interval=200};int result=1;bool busy=false;
   Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
   timer.Tick+=async delegate{
     if(busy || Application.OpenForms.Count==0)return;
     var form=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.GetType().Name=="CaptureWindow");
     if(form==null || form.Controls.Count==0)return;
     var v=form.Controls[0];core=v.GetType().GetProperty("CoreWebView2").GetValue(v,null);
     if(core==null)return;busy=true;timer.Stop();
     string prev=null;
     try {
       await Wait("typeof showPage==='function' && document.querySelectorAll('[role=tab]').length===5",10000);
       prev=await Eval("lang");
       await Eval("document.getElementById('zh').click()");
       await Wait("document.querySelector('#desk').innerText==='实时信道观测'",3000);
       await Wait("portListReady",3000);
       if(args[2].StartsWith("COM")) {
         await Eval("document.querySelector('#refresh').click()");
         await Wait("portNames.includes('"+args[2]+"')",3000);
         await Eval("document.querySelector('#port').value='"+args[2]+"';document.querySelector('#port').onchange()");
       } else {
         await Eval("document.querySelector('#port').value='manual';document.querySelector('#port').onchange();document.querySelector('#address').value='"+args[2]+"'");
       }
       if(args.Length>3 && args[3]=="flash")await CheckFlash(args[2]);
       if(args.Length>3 && args[3]=="wifi")await CheckWifi(args[2]);
       else await Eval("document.querySelector('#toggle').click()");
       await Wait("state==='live' && history.length>=3 && values8.length===8",16000);
       log.WriteLine("Selection "+await Eval("document.querySelector('#port').value+' ' +resolved"));
       log.WriteLine("Live diagnostics "+await Eval("document.querySelector('#diag').innerText"));
       log.WriteLine("RF and production feature values "+await Eval("JSON.stringify(history.at(-1).data)"));
       for(int i=0;i<5;i++){
         await Eval("document.querySelector('#tab"+i+"').click()");
         await Wait("page==="+i+" && viewMetrics(page).length===3 && viewMetrics(page).every(Number.isFinite)",3000);
         log.WriteLine("Page "+i+" "+await Eval("document.querySelector('#metrics').innerText"));
         await Task.Delay(160);
         await Snapshot("view-"+i);
       }
       await Wait("document.querySelectorAll('#trendGrid .reading').length===14 && document.querySelectorAll('.history canvas').length===1 && [...document.querySelectorAll('#trendGrid .reading')].every(n=>n.textContent!=='—')",3000);
       await Eval("window.initialAxes=JSON.stringify(trendAxes)");
       for(int i=0;i<14;i++){
         await Eval("$('#trendGrid').children["+i+"].click()");
         await Wait("selectedTrend==="+i+" && $('#trend').selectedIndex==="+i+" && document.querySelectorAll('#trendGrid [aria-pressed=true]').length===1",2000);
       }
       await Eval("$('#trend').selectedIndex=3;$('#trend').onchange();$('#axisOpen').click();$('#axisMin').value='9';$('#axisMax').value='8';$('#axisApply').click()");
       await Wait("$('#axisEditor').open && $('#axisError').textContent.length>0",2000);
       await Eval("$('#axisMax').value='11';$('#axisApply').click()");
       await Wait("!$('#axisEditor').open && trendAxes[3].join(',')==='9,11'",2000);
       await Eval("$('#zoomIn').click()");
       await Wait("Math.abs(trendAxes[3][1]-trendAxes[3][0]-1)<1e-8",2000);
       await Eval("$('#zoomOut').click();window.chosenAxis=trendAxes[3].join(',');window.tickCount=history.at(-1).t");
       await Wait("history.at(-1).t>tickCount && chosenAxis===trendAxes[3].join(',') && trendAxes[2].join(',')===JSON.parse(initialAxes)[2].join(',')",3000);
       await Eval("$('#trendGrid').children[6].click();$('#trendGrid').children[3].click()");
       await Wait("chosenAxis===trendAxes[3].join(',')",2000);
       await Snapshot("shared-trends");
       await Eval("window.sharedLimits=JSON.stringify(trendAxes.slice(0,14));restoreAxes(sharedLimits)");
       await Wait("trendAxes.length===29 && JSON.stringify(trendAxes.slice(0,14))===sharedLimits",2000);
       await CheckPageTrends(false);
       await CheckTimeWindows(false);
       await Eval("showPage(4);$('#metrics').scrollIntoView({block:'start'})");await Snapshot("page-trends");
       await Eval("document.querySelector('#en').click()");
       await Wait("document.querySelector('#desk').innerText==='Live channel monitor' && page===4 && state==='live'",3000);
       await Snapshot("english");
       if(args.Length>3 && args[3]=="archive"){
         string dest=Path.GetFullPath(output).Replace("\\","\\\\").Replace("'","\\'");
         await Eval("$('#saveDir').value='"+dest+"';setFields({device:'ESP32-S3 QA',room:'房间 A',person:'测试员'})");
         await AcceptPicker(form,"$('#chooseDir').click()");
         await Eval("$('#record').click()");
         await Wait("recState==='recording'",6000);
         await Wait("lastKey>=60000",68000);
         await Eval("$('#record').click();window.rowCheck=r=>JSON.stringify([r.data,r.pages,r.diag]);window.expectedLast=rowCheck(history.at(-1));window.expectedPlot=JSON.stringify(rawCsi.latestProfile);window.midRow=history.filter(r=>r.t-recOrigin>4000)[0];window.expectedMid=rowCheck(midRow);window.midTime=Math.round(midRow.t-recOrigin)+50");
         await Wait("recState==='idle' && recordPath.length>0",5000);
         await AcceptPicker(form,"$('#openRec').click()");
         await Wait("offline && !reading && replayInfo.complete && replayInfo.duration>=30000",10000);
         await Wait("$('#roomInfo').value==='房间 A' && $('#personInfo').value==='测试员' && !!replayRow",3000);
         await Eval("jumpTo(replayInfo.duration)");await Wait("!reading && replayMs===replayInfo.duration",6000);
         await CheckTimeWindows(true);
         await Wait("rowCheck(replayRow)===expectedLast && JSON.stringify(rawCsi.latestProfile)===expectedPlot",3000);
         await Wait("trendAxes[3].join(',')===chosenAxis && [...document.querySelectorAll('#trendGrid .reading')].every((n,i)=>n.textContent===trendNumber(replayRow.data[i],i))",3000);
         await Eval("jumpTo(midTime)");await Wait("!reading && rowCheck(replayRow)===expectedMid",6000);
         await Eval("jumpTo(1800)");await Wait("!reading && replayMs===1800",3000);
         await Eval("$('#playPause').click()");await Wait("playing && replayMs>=2150",4000);
         await Eval("$('#playPause').click()");await Wait("!playing",2000);
         await Wait("trendAxes[15].join(',')===pageLimits",2000);
         await CheckPageTrends(true);
         await Eval("$('#pageAxisOpen').click();$('#axisDefault').click()");
         await Wait("trendAxes[pageAxis()].join(',')===defaultAxes[pageAxis()].join(',')",2000);
         await Snapshot("replay");log.WriteLine("Archive "+await Eval("recordPath"));
         await Eval("exitReplay()");await Wait("!offline && state==='idle'",3000);
         await Eval("$('#record').click()");await Wait("state==='live' && recState==='recording' && history.length>1",14000);
         await Eval("$('#toggle').click()");await Wait("recState==='idle' && state==='stopped'",6000);
         log.WriteLine("PASS: real CSI recording, 30 s checkpoint, offline seeks, exact last plot and all page metrics, metadata, play and pause, record from idle, save on stream stop.");
         await Eval("$('#toggle').click()");await Wait("state==='live'",9000);
       }
       await Eval("document.querySelector('#toggle').click()");await Wait("state==='stopped'",8000);
       await Eval("document.querySelector('#toggle').click()");await Wait("state==='live' && history.length>0",10000);
       await Eval("document.querySelector('#toggle').click()");await Wait("state==='stopped'",6000);
       log.WriteLine("PASS: five charts, language switch, 14 trends, stop and reconnect.");result=0;
     }catch(Exception e){log.WriteLine(e);}
     await Eval("if(window.initialAxes){restoreAxes(initialAxes);post('axes|'+initialAxes)}");
     if(prev!=null)await Eval("document.getElementById("+prev+").click()");form.Close();
   };
   Application.Idle+=delegate{if(!busy && !timer.Enabled)timer.Start();};try{exe.EntryPoint.Invoke(null,null);}catch(Exception ex){log.WriteLine(ex);}
   log.Close();return result;
 }
}
