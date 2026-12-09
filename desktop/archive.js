'use strict';
let recState='idle',recOrigin=0,lastKey=0,recordPath='',pendingFolder=false,pendingOpen=null,archiveMessage=['',''];
let offline=false,replayInfo=null,replayRow=null,replayMs=0,replayTarget=0,replayEpoch=0,reading=false,playing=false,playOrigin=0;
let liveMetadata=null;
const plotKeys='amplitudePackets amplitudePacketSequences amplitudePacketSequence amplitudeFrames profiles deltas timestampsUs phaseHistory iqHistory iqTimestampsUs baseline latestProfile latestDelta amplitudeMaximum lastCaptureTicksUs lastVisualTicksUs'.split(' ');
const commonColumns='rssi_dbm noise_floor_dbm snr_db interval_ms packets_per_s mean_csi_amplitude turb_iqr_over_mean_aggr turb_autocorr turb_zcr l1_delta_lag_ratio chan_shape_spread_subband chan_shape_coherent_innovation_energy chan_shape_excess_path chan_shape_subband_kendall_lag_excess'.split(' ');
const pageColumns='mean_amplitude peak_amplitude spectral_cv_pct surface_range temporal_rms_change frequency_roughness rms_deviation peak_absolute_deviation above_threshold_pct i_centroid q_centroid scatter_radius circular_concentration circular_dispersion adjacent_phase_change'.split(' ');
const metricHeader=['elapsed_ms','diag_packets_per_s','diag_fresh','diag_dropped','diag_backpressure','diag_interval_ms','diag_rssi_dbm','diag_snr_db',...commonColumns,...pageColumns].join(',');
function archiveSend(op,fields={}){post('archive|'+JSON.stringify({op,...fields}))}
function asBase64(bytes){let s='';for(let i=0;i<bytes.length;i+=8192)s+=String.fromCharCode(...bytes.subarray(i,i+8192));return btoa(s)}
function fromBase64(s){return Uint8Array.from(atob(s),c=>c.charCodeAt(0))}
function recording(){return recState==='starting'||recState==='recording'}
function elapsed(){return Math.max(0,Math.round(performance.now()-recOrigin))}
function infoFields(){return {device:$('#devInfo').value,room:$('#roomInfo').value,person:$('#personInfo').value}}
function setFields(m){$('#devInfo').value=m.device||'';$('#roomInfo').value=m.room||'';$('#personInfo').value=m.person||''}
function archiveLabels(){
 const active=recState!=='idle';
 setText('#devLabel',tr('设备信息','Device'));setText('#roomLabel',tr('房间信息','Room'));setText('#personLabel',tr('人员信息','Participant'));
 setText('#record',recState==='armed'?tr('取消等待','Cancel pending recording'):recState==='finishing'?tr('正在保存…','Saving…'):recording()?tr('结束并保存','Finish recording'):tr('采集并录制','Record CSI'));
 setText('#openRec',tr('打开采集记录','Open recording'));setText('#exitReplay',tr('退出回放','Exit replay'));setText('#chooseDir',tr('选择目录','Browse'));
 setText('#destLabel',tr('保存位置','Save location'));setText('#playPause',playing?tr('暂停','Pause'):tr('播放','Play'));
 $('#seek').setAttribute('aria-label',tr('回放位置','Replay position'));$('#saveDir').placeholder=tr('选择录制文件夹','Choose a recording folder');
 for(const s of ['#devInfo','#roomInfo','#personInfo','#saveDir','#chooseDir'])$(s).disabled=active||offline;
 $('#wifi').disabled=$('#firmware').disabled=active||offline||['live','connecting','stopping'].includes(state)||!portNames.includes($('#port').value);
 $('#firmware').title=tr('选择设备串口，停止实时预览和录制后烧录','Select a COM port and stop the stream and recording before flashing');
 $('#openRec').disabled=active;$('#record').disabled=offline||recState==='finishing'||(!active && (state==='stopping'||(!['live','connecting'].includes(state)&&!$('#port').value)));
 $('#playbar').hidden=$('#exitReplay').hidden=!offline;
 setText('#archiveStatus',pick(archiveMessage));
}
function archiveStatus(zh,en){archiveMessage=[zh,en];archiveLabels()}
function saveCheckpoint(t){
 const plot=Object.fromEntries(plotKeys.map(k=>[k,rawCsi[k]]));
 const rows=history.map(e=>({...e,t:Math.round(e.t-recOrigin)}));
 const payload=JSON.stringify({plot,rows,radio,lastWidth},(_,v)=>v instanceof Float32Array?{f32:asBase64(new Uint8Array(v.buffer,v.byteOffset,v.byteLength))}:v);
 archiveSend('K',{t,payload});lastKey=t;
}
function beginRecording(){
 recOrigin=performance.now();recState='starting';recordPath='';
 archiveSend('begin',{path:$('#saveDir').value.trim(),...infoFields(),port:$('#port').value,endpoint:resolved||$('#address').value,header:metricHeader});
 saveCheckpoint(0);
 const last=history.at(-1);if(last?.diag)writeRow(last,0);
 archiveStatus('正在创建采集文件…','Creating recording…');
}
function requestRecord(){
 if(recording()){finishRecording();return}
 if(recState==='armed'){recState='idle';archiveStatus('已取消等待录制','Pending recording cancelled');return}
 if(recState!=='idle'||offline)return;
 if(!$('#saveDir').value.trim()){pendingFolder=true;archiveSend('folder');return}
 if(state==='live'){beginRecording();return}
 recState='armed';archiveStatus('等待设备连接，随后开始录制','Waiting for the device to start recording');
 if(state!=='connecting')$('#toggle').click();
}
function saveFrames(frames){
 if(!recording()||!frames.length)return;
 const bytes=new Uint8Array(frames.reduce((n,f)=>n+60+f.record.length,0));let at=0;
 for(const {record:r} of frames){const wire=new Uint8Array(r.buffer,r.byteOffset-60,r.byteLength+60);bytes.set(wire,at);at+=wire.length}
 archiveSend('F',{t:elapsed(),payload:asBase64(bytes)});
}
function writeRow(row,t){
 const value={data:row.data,pages:row.pages,diag:row.diag,radio};
 archiveSend('M',{t,payload:JSON.stringify(value),csv:[t,...row.diag,...row.data,...row.pages.flat()].join(',')});
}
function saveMetricSample(row){
 row.data=Array.from({length:14},(_,i)=>Number.isFinite(row.data[i])?row.data[i]:null);
 row.pages=row.pages.map(a=>Array.from({length:3},(_,i)=>Number.isFinite(a[i])?a[i]:null));
 const r=rawCsi,d=row.data;
 row.diag=[d[4],String(r.metricsFresh),String(r.metricsDropped),String(r.metricsBackpressure),d[3],d[0],d[2]];
 if(!recording())return;
 const t=elapsed();writeRow(row,t);if(t-lastKey>=30000)saveCheckpoint(t);
}
function finishRecording(){
 if(recState==='armed'){recState='idle';archiveStatus('尚未收到采集数据','No capture data received');return}
 if(!recording())return;
 if(rawCsi.metricsReceived)tick();
 recState='finishing';archiveSend('end',{t:elapsed()});archiveLabels();
}
function openSession(path=''){
 if(recState!=='idle')return;
 if(['live','connecting','stopping'].includes(state)&&!offline){pendingOpen={path};if(state!=='stopping')$('#toggle').click();return}
 playing=false;archiveLabels();archiveSend('open',{path});
}
function streamEnded(){
 finishRecording();
 if(pendingOpen){const p=pendingOpen;pendingOpen=null;queueMicrotask(()=>openSession(p.path))}
}
function displayTime(ms){
 const s=Math.floor(ms/1000);return Math.floor(s/60)+':'+String(s%60).padStart(2,'0')+'.'+String(ms%1000).padStart(3,'0');
}
function renderReplay(){
 const ds=replayRow?.diag||[];
 diagDefs.forEach((def,i)=>{const v=ds[i];setText('.js-raw-'+def[3],v==null?'—':i>=1&&i<=3?BigInt(v).toLocaleString():i===0?num(Math.round(v),0):v.toFixed(1))});
 $('#seek').value=replayMs;setText('#position',displayTime(replayMs)+' / '+displayTime(replayInfo.duration));
 updateState();updateMetrics();drawTrend();rawCsiScheduleRender();
}
function jumpTo(t){
 if(!offline)return;
 replayTarget=Math.max(0,Math.min(replayInfo.duration,Math.round(Number(t)||0)));replayEpoch++;
 reading=true;playOrigin=performance.now()-replayTarget;archiveSend('seek',{t:replayTarget,epoch:replayEpoch});
}
function applyFrameBatch(payload){
 const b=fromBase64(payload),v=new DataView(b.buffer);let i=0;
 while(i<b.length){
  if(b.length-i<60||v.getUint32(i,true)!==0x52505345||v.getUint16(i+6,true)!==60)throw Error('Invalid CSI frame prefix');
  const n=v.getUint16(i+32,true),j=i+60;
  if(n<64||j+n>b.length||v.getUint16(j,true)!==0x4353||v.getUint8(j+2)!==8||64+2*v.getUint16(j+10,true)!==n)throw Error('Invalid CSI V8 data');
  if(lastWidth && lastWidth!==n)rawCsiResetVisualization();
  lastWidth=n;rawCsiConsumeRecord(b.subarray(j,j+n),v.getBigUint64(i+24,true));i=j+n;
 }
}
function applyReplayEvent(e){
 if(e.k==='F'){applyFrameBatch(e.p);return}
 if(e.k==='K'){
  const k=JSON.parse(e.p,(_,v)=>v&&typeof v.f32==='string'?new Float32Array(fromBase64(v.f32).buffer):v);
  rawCsiResetVisualization();for(const key of plotKeys)rawCsi[key]=k.plot[key];
  history=k.rows;replayRow=history.at(-1)||null;radio=k.radio;lastWidth=k.lastWidth;
 }else if(e.k==='M'){
  replayRow=JSON.parse(e.p);replayRow.t=e.t;radio=replayRow.radio;
  if(history.at(-1)?.t===e.t)history.pop();history.push(replayRow);
  while(history.length && e.t-history[0].t>60000)history.shift();
 }
}
function exitReplay(){
 archiveSend('close');offline=false;playing=false;reading=false;replayEpoch++;replayInfo=null;replayRow=null;
 if(liveMetadata){setFields(liveMetadata);liveMetadata=null}
 clearCapture();clearInterval(rawCsi.metricsTimer);state='idle';archiveStatus('','');updateState();
}
function archiveReply(a){
 switch(a.op){
 case 'folder':if(a.path)$('#saveDir').value=a.path;if(pendingFolder){pendingFolder=false;if(a.path)requestRecord()}break;
 case 'begun':recordPath=a.path;if(recState==='starting')recState='recording';archiveStatus('正在录制 · '+a.path,'Recording · '+a.path);break;
 case 'saved':recState='idle';recordPath=a.path;archiveStatus('已保存 · '+a.path,'Saved · '+a.path);break;
 case 'opened':
  if(!offline)liveMetadata=infoFields();
  offline=true;playing=false;state='stopped';replayInfo=a;replayRow=null;replayMs=0;
  clearCapture();clearInterval(rawCsi.metricsTimer);setFields(a.meta);$('#seek').max=a.duration;
  archiveStatus((a.complete?'回放 · ':'未正常结束的录制 · ')+a.path,(a.complete?'Replay · ':'Incomplete recording · ')+a.path);
  renderReplay();jumpTo(0);break;
 case 'batch':
  if(!offline||a.epoch!==replayEpoch)return;
  try{for(const e of a.events)applyReplayEvent(e);
   if(a.more){archiveSend('read',{t:replayTarget,epoch:replayEpoch});return}
   reading=false;replayMs=replayTarget;
   if(replayMs>=replayInfo.duration)playing=false;
   renderReplay();archiveLabels();
  }catch(err){exitReplay();archiveStatus('读取录像失败 · '+err.message,'Replay failed · '+err.message)}
  break;
 case 'error':
  if(offline && ['open','seek','read'].includes(a.action))exitReplay();
  recState='idle';archiveStatus('采集文件错误 · '+a.detail,'Recording file error · '+a.detail);break;
 }
}
function initArchive(){
 $('#record').onclick=requestRecord;$('#openRec').onclick=()=>openSession();$('#exitReplay').onclick=exitReplay;
 $('#chooseDir').onclick=()=>archiveSend('folder',{path:$('#saveDir').value.trim()});
 $('#seek').oninput=e=>jumpTo(e.target.value);
 $('#playPause').onclick=()=>{
  if(playing){playing=false}else{if(replayMs>=replayInfo.duration)jumpTo(0);playing=true;playOrigin=performance.now()-(reading?replayTarget:replayMs)}
  archiveLabels();
 };
 setInterval(()=>{if(!offline||!playing||reading)return;
  replayTarget=Math.min(replayInfo.duration,Math.round(performance.now()-playOrigin));reading=true;
  archiveSend('read',{t:replayTarget,epoch:replayEpoch});
 },60);
}
