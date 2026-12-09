'use strict';
// Keep the existing fourteen shared preference slots first when adding page measurements.
const series=[
 ...trends.map((def,i)=>({def,read:row=>row?.data?.[i]})),
 ...views.flatMap((v,p)=>v[4].map((def,i)=>({def,read:row=>row?.pages?.[p]?.[i]})))
];
const defaultAxes=[[-100,0],[-110,-70],[0,100],[0,25],[0,200],[0,100],[0,0.2],[-1,1],[0,1],[0,3],[0,1],[0,0.05],[0,0.01],[0,1],
 [0,100],[0,180],[0,100],         // Subcarrier amplitudes
 [0,180],[0,50],[0,50],           // CSI amplitude surface
 [0,1],[0,2],[0,100],             // Profile deviation
 [-100,100],[-100,100],[0,100],   // I/Q constellation
 [0,1],[0,1],[0,180]              // Relative phase
];
let trendAxes=defaultAxes.map(range=>range.slice()),selectedTrend=0;
const pageSelection=views.map(()=>0);
const timeChoices=[10,30,60];
let sharedSeconds=60;
const pageSeconds=views.map(()=>60);
function buildWindowSelector(container,seconds,onChange){
 const group=$(container);
 group.setAttribute('aria-label',tr('横轴时间范围','Time window'));
 group.replaceChildren(...timeChoices.map(n=>{
  const label=tr('最近 '+n+' 秒','Last '+n+' seconds');
  const button=make('button',null,n+tr(' 秒',' s'));button.type='button';button.title=label;
  button.setAttribute('aria-label',label);button.setAttribute('aria-pressed',n===seconds);
  button.onclick=()=>{
   for(const item of group.children)item.setAttribute('aria-pressed',item===button);
   onChange(n);
  };
  return button;
 }));
}
function pageAxis(){return trends.length+page*3+pageSelection[page]}
function validAxis(lo,hi){
 return Number.isFinite(lo)&&Number.isFinite(hi)&&hi>lo&&Number.isFinite(hi-lo);
}
function restoreAxes(json){
 try{
  const ranges=JSON.parse(json);
  if(Array.isArray(ranges)&&[trends.length,series.length].includes(ranges.length)&&ranges.every(r=>Array.isArray(r)&&r.length===2&&validAxis(...r))){
   trendAxes=ranges.concat(defaultAxes.slice(ranges.length).map(r=>r.slice()));drawTrend();drawPageTrend();
  }
 }catch(_){}
}
function setAxis(index,lo,hi){
 if(!validAxis(lo,hi))return false;
 trendAxes[index]=[lo,hi];post('axes|'+JSON.stringify(trendAxes));
 if(index<trends.length)drawTrend();else drawPageTrend();return true;
}
function zoomAxis(index,factor){
 const [lo,hi]=trendAxes[index],half=(hi-lo)*factor/2;
 const current=series[index].read(offline?replayRow:history.at(-1));
 const center=factor<1&&Number.isFinite(current)?current:lo+(hi-lo)/2;
 setAxis(index,center-half,center+half);
}
function selectTrend(i){
 selectedTrend=i;$('#trend').selectedIndex=i;
 [...$('#trendGrid').children].forEach((el,j)=>el.setAttribute('aria-pressed',i===j));
 const d=trends[i];
 const description=pick(d,3)+(i>=6?tr('  ·  1 秒窗口，至少 70% 有效槽。','  ·  1 s window, ≥70% valid slots.'):'');
 setText('#trendNote',description);
 drawTrend();
}
function buildTrendCards(){
 const grid=$('#trendGrid'),select=$('#trend');
 grid.replaceChildren(...trends.map((d,i)=>{
  const card=make('button','trendCard');card.type='button';card.title=pick(d,3);card.onclick=()=>selectTrend(i);
  card.append(make('span','label',pick(d)),make('span','reading','—'),make('span','unit',d[2]==='counts'?tr('计数','counts'):d[2]));
  return card;
 }));
 select.replaceChildren(...trends.map(d=>make('option',null,pick(d))));
 select.setAttribute('aria-label',tr('选择时间曲线','Select a time series'));select.onchange=()=>selectTrend(select.selectedIndex);
 buildWindowSelector('#sharedWindow',sharedSeconds,n=>{sharedSeconds=n;drawTrend()});
 bindAxisControls('#zoomIn','#zoomOut','#axisOpen',()=>selectedTrend);
 bindAxisControls('#pageZoomIn','#pageZoomOut','#pageAxisOpen',pageAxis);
 setText('#axisMinLabel',tr('下限','Minimum'));setText('#axisMaxLabel',tr('上限','Maximum'));
 setText('#axisCancel',tr('取消','Cancel'));setText('#axisApply',tr('应用','Apply'));setText('#axisDefault',tr('恢复默认','Reset to default'));
 const dialog=$('#axisEditor');
 $('#axisCancel').onclick=()=>dialog.close();
 $('#axisDefault').onclick=()=>{setAxis(editingAxis,...defaultAxes[editingAxis]);dialog.close()};
 $('#axisForm').onsubmit=e=>{
  e.preventDefault();
  if(setAxis(editingAxis,$('#axisMin').valueAsNumber,$('#axisMax').valueAsNumber))dialog.close();
  else setText('#axisError',tr('请填写有效范围，上限须大于下限。','Enter a valid range with the maximum above the minimum.'));
 };
 selectTrend(selectedTrend);
}
let editingAxis=0;
function bindAxisControls(plus,minus,edit,currentIndex){
 for(const [id,label,factor] of [[plus,tr('放大 Y 轴，以当前读数为中心','Zoom Y axis in around the current reading'),0.5],[minus,tr('缩小 Y 轴','Zoom Y axis out'),2]]){
  const btn=$(id);btn.title=label;btn.setAttribute('aria-label',label);btn.onclick=()=>zoomAxis(currentIndex(),factor);
 }
 setText(edit,tr('Y 轴范围…','Y range…'));
 $(edit).onclick=()=>{
  editingAxis=currentIndex();setText('#axisTitle',pick(series[editingAxis].def)+' · '+tr('Y 轴范围','Y range'));
  const [lo,hi]=trendAxes[editingAxis];$('#axisMin').value=lo;$('#axisMax').value=hi;setText('#axisError','');$('#axisEditor').showModal();
 };
}
function trendNumber(v,i){
 if(!Number.isFinite(v))return '—';
 if(v!==0 && Math.abs(v)<0.0001)return v.toExponential(2);
 return num(v,i<5?2:i===5?3:5);
}
function axisNumber(v){
 if(v===0)return '0';
 return Math.abs(v)<0.001||Math.abs(v)>=100000?v.toExponential(2):String(+v.toPrecision(6));
}
function drawTrend(){
 const last=history.at(-1),idx=selectedTrend;
 const cards=$('#trendGrid').children;
 for(let i=0;i<cards.length;i++){
  const text=trendNumber(last?.data[i],i),reading=cards[i].querySelector('.reading');
  if(reading.textContent!==text)reading.textContent=text;
 }
 drawSeries(idx,$('#trendCanvas'),'#rangeFlag',sharedSeconds);
}
function drawPageTrend(){drawSeries(pageAxis(),$('#pageTrendCanvas'),'#pageRangeFlag',pageSeconds[page])}
function drawSeries(idx,c,flag,seconds){
 const spanMs=seconds*1000;
 const label=pick(series[idx].def)+tr('，最近 '+seconds+' 秒',' over the last '+seconds+' seconds');
 if(c.getAttribute('aria-label')!==label)c.setAttribute('aria-label',label);
 const [lo,hi]=trendAxes[idx],read=series[idx].read,rect=c.getBoundingClientRect(),w=rect.width,h=rect.height;
 if(w<30||h<20)return;
 const scale=window.devicePixelRatio||1,cw=Math.round(w*scale),ch=Math.round(h*scale);
 if(c.width!==cw)c.width=cw;if(c.height!==ch)c.height=ch;
 const ctx=c.getContext('2d');ctx.setTransform(cw/w,0,0,ch/h,0,0);ctx.clearRect(0,0,w,h);
 const labels=[hi,lo+(hi-lo)/2,lo].map(axisNumber);
 ctx.font='11px Consolas, monospace';
 const left=Math.ceil(Math.max(...labels.map(s=>ctx.measureText(s).width)))+7,right=w-6,top=8,bottom=h-19;
 ctx.fillStyle='#536872';ctx.strokeStyle='#dce6e5';ctx.lineWidth=1;
 labels.forEach((s,j)=>{const y=top+(bottom-top)*j/2;ctx.fillText(s,1,y+3);ctx.beginPath();ctx.moveTo(left,y);ctx.lineTo(right,y);ctx.stroke()});
 ctx.fillText('−'+seconds+' s',left,h-3);ctx.fillText('0 s',right-20,h-3);
 const last=history.at(-1),end=offline?replayMs:last?.t,latest=read(offline?replayRow:last);
 setText(flag,latest>hi&&Number.isFinite(latest)?tr('↑ 当前值超出上限','↑ Above range'):latest<lo&&Number.isFinite(latest)?tr('↓ 当前值低于下限','↓ Below range'):'');
 ctx.save();ctx.beginPath();ctx.rect(left,top-2,right-left,bottom-top+4);ctx.clip();
 ctx.strokeStyle=ctx.fillStyle='#00796e';ctx.lineWidth=2;ctx.beginPath();let previous=false,point=null;
 for(const entry of history){
  const t=entry.t,v=read(entry);if(t<end-spanMs||t>end||!Number.isFinite(v)){previous=false;continue}
  const x=right-(end-t)*(right-left)/spanMs,y=bottom-(v-lo)/(hi-lo)*(bottom-top);
  if(!Number.isFinite(y)){previous=false;continue}
  if(previous)ctx.lineTo(x,y);else ctx.moveTo(x,y);previous=true;point=[x,y];
 }
 ctx.stroke();if(point){ctx.beginPath();ctx.arc(point[0],point[1],2.5,0,Math.PI*2);ctx.fill()}
 else ctx.fillText(tr('等待有效数据','Waiting for valid samples'),left+8,(top+bottom)/2-5);
 ctx.restore();
}
