'use strict';
const $=s=>document.querySelector(s), ids=Object.keys(RAW_CSI_VISUALIZATIONS);
let lang='zh',page=0,state='idle',session=0,reason='',radio=null,noiseSum=0,noiseN=0;
let lastWidth=0,samples=[],values8=[],lastFeatureAt=0,history=[],firstFrame=false;
const post=msg=>chrome.webview.postMessage(msg), tr=(zh,en)=>lang==='zh'?zh:en;
const pick=(arr,offset=0)=>arr[offset+(lang==='zh'?0:1)];
const num=(x,p=2)=>Number.isFinite(x)?Number(x).toLocaleString(lang==='zh'?'zh-CN':'en-US',{maximumFractionDigits:p}):'—';
const plotLabels={'LOW':'低频','MID':'中频','HIGH':'高频','PAST':'过去','RECENT TIME →':'近期时间 →','NOW':'现在','Amplitude':'幅度','Subcarrier':'子载波','Packets':'数据包','— CURRENT':'— 当前','┄ BASELINE':'┄ 基线','5× DEVIATION':'5× 偏差','SUBCARRIER →':'子载波 →','1 SECOND WINDOW':'1 秒窗口','5× TRAIL SPREAD':'5× 轨迹离散度','RELATIVE I':'相对 I','RELATIVE Q':'相对 Q','CFO/STO-REDUCED PHASE · NOT POSITION':'校正频偏与定时偏差的相对相位','Start the stream to reveal the channel.':'启动采集后显示信道数据','Waiting for CSI subcarriers…':'等待有效子载波…'};
function plotText(ctx,text,x,y){
 if(lang==='zh')text=plotLabels[text]||String(text).replace(/ SUBCARRIER AMPLITUDES| SUBCARRIERS/,' 个子载波');
 ctx.fillText(text,x,y);
}
function setText(sel,value){$(sel).textContent=value}
function make(tag,cls,text){const e=document.createElement(tag);if(cls)e.className=cls;if(text!=null)e.textContent=text;return e}
function sendLang(v){lang=v;post('lang|'+v);localize()}
let portNames=[],rememberedPort='',resolved='',portListReady=false;
function portMenu(){
 const el=$('#port'),prior=el.value;
 el.replaceChildren(...portNames.map(n=>{const o=make('option',null,n);o.value=n;return o}));
 if(!portNames.length){const o=make('option',null,tr('未发现串口','No serial ports'));o.value='';el.append(o)}
 const manual=make('option',null,tr('手动 IP','Manual IP'));manual.value='manual';el.append(manual);
 el.value=prior==='manual'||portNames.includes(prior)?prior:portNames.includes(rememberedPort)?rememberedPort:(portNames[0]||'');
 if(prior!==el.value)resolved='';
}
function localize(){
 document.documentElement.lang=lang==='zh'?'zh-CN':'en';
 for(const s of ['zh','en'])$('#'+s).setAttribute('aria-pressed',s===lang);
 setText('#desk',tr('实时信道观测','Live channel monitor'));setText('#portLabel',tr('设备串口','Device port'));setText('#refresh',tr('刷新','Refresh'));$('#address').setAttribute('aria-label',tr('设备 IP','Device IP'));portMenu();
 setText('#trendTitle',tr('公共测量趋势','Shared measurement history'));
 setText('#wifi',tr('Wi-Fi 配网…','Wi-Fi setup…'));
 setText('#firmware',tr('烧录固件…','Flash firmware…'));
 buildTrendCards();
 if(!$('#diag').children.length)for(const d of diagDefs){
   const e=make('div');e.append(make('span','label'),make('strong','number js-raw-'+d[3],'—'),make('span','unit',d[2]));$('#diag').append(e)
 }
 diagDefs.forEach((d,i)=>$('#diag').children[i].firstChild.textContent=pick(d));
 $('#tabs').replaceChildren(...views.map((d,i)=>{
   const b=make('button',null,pick(d));b.id='tab'+i;b.setAttribute('role','tab');b.setAttribute('aria-controls','detail');
   b.onclick=()=>showPage(i);b.onkeydown=e=>{if(['ArrowRight','ArrowLeft','Home','End'].includes(e.key)){
     e.preventDefault();const n=e.key==='Home'?0:e.key==='End'?4:(i+(e.key==='ArrowRight'?1:4))%5;showPage(n);$('#tab'+n).focus()}};
   return b;
 }));
 $('#tabs').setAttribute('aria-label',tr('可视化分页','Visualization pages'));
 archiveLabels();updateState();showPage(page);drawTrend();
}
function showPage(i){
 page=i;rawCsi.visualization=ids[i];const v=views[i];
 [...$('#tabs').children].forEach((b,j)=>{b.setAttribute('aria-selected',j===i);b.tabIndex=j===i?0:-1});
 $('#detail').setAttribute('aria-labelledby','tab'+i);$('.js-raw-visualization').setAttribute('aria-label',pick(v));
 setText('#title',pick(v));setText('#desc',pick(v,2));
 $('#metrics').replaceChildren(...v[4].map((d,j)=>{
   const e=make('button','metric trendCard');e.type='button';e.onclick=()=>selectPageMetric(j);
   e.append(make('span','label',pick(d)),make('b',null,'—'),make('small',null,pick(d,3)));return e
 }));
 const select=$('#pageTrend');
 select.replaceChildren(...v[4].map(d=>make('option',null,pick(d))));
 select.setAttribute('aria-label',tr('选择分页指标曲线','Select a page metric curve'));select.onchange=()=>selectPageMetric(select.selectedIndex);
 buildWindowSelector('#pageWindow',pageSeconds[page],n=>{pageSeconds[page]=n;drawPageTrend()});
 selectPageMetric(pageSelection[i]);updateMetrics();rawCsiScheduleRender();
}
function selectPageMetric(i){
 pageSelection[page]=i;$('#pageTrend').selectedIndex=i;
 [...$('#metrics').children].forEach((e,j)=>e.setAttribute('aria-pressed',i===j));
 drawPageTrend();
}
function updateMetrics(){
 const vals=(offline?replayRow:history.at(-1))?.pages?.[page]||[],defs=views[page][4];
 [...$('#metrics').children].forEach((e,i)=>{let unit=defs[i][2];if(unit==='counts')unit=tr('计数','counts');
   e.querySelector('b').textContent=num(vals[i],page===2||page===4?3:2)+(Number.isFinite(vals[i])?' '+unit:'')});
 drawPageTrend();
}
function reasonText(){
 const busy=tr('设备正被其他采集窗口占用。请先停止该窗口，再重试。','Device busy. Stop the other capture and retry.');
 if(reason.startsWith('http '))return (['http 409','http 429','http 503'].includes(reason)?busy:tr('设备拒绝请求','Device refused request'))+' ('+reason.toUpperCase()+')';
 return ({noPort:tr('串口已移除，请刷新','Port removed. Refresh the list.'),busyPort:tr('串口被占用，请关闭串口监视器','Port busy. Close the serial monitor.'),portIO:tr('无法读取串口，请检查 USB 连接','Serial I/O failed. Check the USB connection.'),noReply:tr('未收到有效的 Improv 回复，请检查端口和固件','No valid Improv reply. Check the port and firmware.'),wifi:tr('板子尚未连上 Wi-Fi，请先配网','Board is offline. Configure Wi-Fi first.'),badPortAddress:tr('板子返回的局域网地址无效','Board returned an invalid LAN address.'),address:tr('请输入局域网 IPv4 地址，可带端口','Enter a LAN IPv4 address, optionally with a port'),timeout:tr('设备超时，请检查 IP 和 Wi-Fi','Timed out. Check the IP and Wi-Fi.'),network:tr('连接失败，请检查 IP 和 Wi-Fi','Connection failed. Check the IP and Wi-Fi.'),protocol:tr('CSI 记录格式不受支持','Unsupported CSI stream format'),eof:tr('设备已结束数据流','Device ended the stream'),closed:tr('数据流已断开','Stream disconnected')})[reason]||'';
}
function updateState(){
 const active=['connecting','live','stopping'].includes(state);
 const manual=$('#port').value==='manual';
 $('#port').disabled=active||offline;$('#refresh').disabled=active||offline;$('#address').disabled=active;
 $('#address').hidden=!manual;$('#endpoint').hidden=manual||!resolved;setText('#endpoint',resolved);
 $('#toggle').disabled=offline||state==='stopping'||(!active && (!portListReady||!$('#port').value));
 setText('#toggle',active?tr('停止预览','Stop stream'):tr('实时预览','Live preview'));
 const text=state==='error'?reasonText():({idle:tr('待连接','Ready'),connecting:!manual&&!resolved?tr('正在读取板子地址…','Reading board address…'):tr('正在等待 CSI 包…','Waiting for CSI frames…'),live:tr('实时接收','Receiving live CSI'),stopping:tr('正在停止…','Stopping…'),stopped:tr('已停止 · 保留最后读数','Stopped · last readings retained')})[state];
 setText('#state',offline?tr('离线回放','Offline replay'):text);$('.state').className='state '+(state==='live'?'live':state==='error'?'warn':'');
 const widths=['—','20 MHz','40 MHz','80 MHz','160 MHz','80+80 MHz'];
 const phys=['—','Legacy','HT','VHT','HE-SU','HE-MU','HE-ERSU','HE-TB'];
 setText('#radio',radio?tr('信道 ','Channel ')+radio[0]+'  ·  '+(phys[radio[1]]||'—')+'  /  '+(widths[radio[2]]||'—')+'  ·  '+radio[3]+tr(' 个频点',' bins'):'');archiveLabels();
}
function clearCapture(){
 clearInterval(rawCsi.metricsTimer);rawCsi.parser=new ESPectreRawCsiParser();
 rawCsiResetVisualization();rawCsiStartMetrics();
 // The desktop uses the same one-second window for the seven counters and RF traces.
 clearInterval(rawCsi.metricsTimer);rawCsi.metricsTimer=setInterval(tick,1000);
 radio=null;lastWidth=0;firstFrame=false;samples=[];values8=[];lastFeatureAt=0;noiseSum=0;noiseN=0;history=[];
 updateMetrics();drawTrend();
}
function measureRecord(view,record){
 const width=view.getUint16(10,true);
 radio=[view.getUint8(42),view.getUint8(61),view.getUint8(63),width];
 if(offline)return;
 const nf=view.getInt8(44);if(nf<0){noiseN++;noiseSum+=nf}
 // The feature core accepts complete single-link HT20 records.
 if(record.length===192 && width===64 && view.getUint8(63)===1 && [1,2].includes(view.getUint8(62)))samples.push(record.slice());
 else {samples=[];values8=[];lastFeatureAt=0;post('samples|'+session+'|')}
 if(samples.length>=64)flushSamples();
 if(!firstFrame){firstFrame=true;state='live';updateState()}
}
function flushSamples(){
 if(!samples.length)return;
 const buf=new Uint8Array(192*samples.length);samples.forEach((r,i)=>buf.set(r,i*192));samples=[];
 let s='';for(let i=0;i<buf.length;i+=8192)s+=String.fromCharCode(...buf.subarray(i,i+8192));
 post('samples|'+session+'|'+btoa(s));
}
function tick(){
 const r=rawCsi,now=performance.now(),rate=r.metricsReceived*1000/Math.max(1,now-r.metricsWindowStartedAt);
 const data=[r.metricsRssiSamples?r.metricsRssiSum/r.metricsRssiSamples:null,noiseN?noiseSum/noiseN:null,
 r.metricsSnrSamples?r.metricsSnrSum/r.metricsSnrSamples:null,r.metricsCaptureIntervalSamples?r.metricsCaptureIntervalMsSum/r.metricsCaptureIntervalSamples:null,
 rate,r.metricsReceived?viewMetrics(0)[0]:null,...(r.metricsReceived && now-lastFeatureAt<1500?values8:[])];
 const hasFrames=r.metricsReceived>0;const pages=views.map((v,i)=>hasFrames?viewMetrics(i):[]);
 history.push({t:now,data,pages});while(history.length && now-history[0].t>60000)history.shift();
 noiseSum=0;noiseN=0;rawCsiFlushMetrics();saveMetricSample(history.at(-1));updateState();drawTrend();updateMetrics();
}
function resize(){
 const c=$('.js-raw-visualization'),w=Math.max(200,Math.round(c.parentElement.clientWidth));
 const top=c.parentElement.getBoundingClientRect().top+scrollY;
 const h=Math.max(196,Math.min(460,Math.floor(innerHeight-top-30)));
 const dpr=window.devicePixelRatio||1;c.width=Math.round(w*dpr);c.height=Math.round(h*dpr);c.style.height=h+'px';c.getContext('2d').setTransform(c.width/w,0,0,c.height/h,0,0);
 rawCsiScheduleRender();drawTrend();drawPageTrend();
}
let stopRequested=false,decodeError=false;
chrome.webview.addEventListener('message',e=>{
 if(e.data.startsWith('axes|')){restoreAxes(e.data.slice(5));return}
 if(e.data.startsWith('archive|')){archiveReply(JSON.parse(e.data.slice(8)));return}
 if(e.data==='closing'){finishRecording();post('closeApproved');return}
 const [type,a,b,action]=e.data.split('|');
 if(type==='provisioned'){
  if(!portNames.includes(a))return;
  $('#port').value=a;resolved=b||'';$('#address').value=resolved;state='idle';reason='';updateState();
  if(action==='record')$('#record').click();else if(action==='preview')$('#toggle').click();return;
 }
 if(type==='settings') { lang=a;$('#address').value=b;localize();resize();return }
 if(type==='ports'){rememberedPort=a;portNames=b?b.split(','):[];portListReady=true;portMenu();updateState();return}
 if(type==='resolved'){resolved=a;$('#address').value=a;updateState();return}
 if(type==='starting'){session=Number(a);clearCapture();state='connecting';updateState();return}
 if(type==='end'){streamEnded();clearInterval(rawCsi.metricsTimer);flushSamples();updateMetrics();reason=decodeError?'protocol':a;
    state=decodeError?'error':stopRequested||a==='stopped'?'stopped':'error';updateState();return}
 if(Number(a)!==session||stopRequested||decodeError)return;
 if(type==='features'){values8=b?b.split(',').map(Number):[];lastFeatureAt=performance.now();return}
 if(type==='data'){
   try {
    const buf=Uint8Array.from(atob(b),c=>c.charCodeAt(0));
    const parsed=rawCsi.parser.append(buf);
    if(parsed.length && recState==='armed')beginRecording();
    for(const f of parsed){
      const n=f.record.length;if(lastWidth && lastWidth!==n){rawCsiResetVisualization();samples=[];values8=[];post('samples|'+session+'|')}lastWidth=n;
      rawCsi.metricsFresh=f.freshRecordTotal;rawCsi.metricsDropped=f.rawDropTotal;rawCsi.metricsBackpressure=f.sendBackpressureTotal;
      rawCsiConsumeRecord(f.record,f.streamSequence);rawCsi.metricsReceived++;
    }
    saveFrames(parsed);
   }catch(err){decodeError=true;post('stop')}
 }
});
$('#toggle').onclick=()=>{
 if(state==='connecting'||state==='live'){stopRequested=true;state='stopping';post('stop')}
 else{stopRequested=false;decodeError=false;state='connecting';resolved='';post($('#port').value==='manual'?'start|'+$('#address').value:'serial|'+$('#port').value)}
 updateState();
};
$('#wifi').onclick=()=>post('wifi|'+$('#port').value);
$('#firmware').onclick=()=>post('firmware|'+$('#port').value);
$('#refresh').onclick=()=>post('ports');
$('#port').onchange=()=>{resolved='';if(state==='error'||state==='stopped')state='idle';updateState()};
$('#address').onkeydown=e=>{if(e.key==='Enter')$('#toggle').click()};
$('#zh').onclick=()=>sendLang('zh');$('#en').onclick=()=>sendLang('en');
new ResizeObserver(resize).observe($('.raw-csi-visualization-stage').parentElement);
setInterval(()=>{if(state==='live')flushSamples()},200);
initArchive();localize();resize();post('ready');
