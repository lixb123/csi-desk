'use strict';
// Each metric is [Chinese label, English label, unit, Chinese definition, English definition].
const views = [
 ['子载波幅度','Subcarrier amplitudes','各条曲线对应一个子载波；幅度单位为原始 I/Q 计数。','Each trace follows one tone in raw I/Q counts.',[
 ['平均幅度','Mean amplitude','counts','最新包有效频点的幅度均值','Mean magnitude across active tones in the latest packet'],
 ['峰值幅度','Peak amplitude','counts','最新包内的最大幅度','Largest active-tone magnitude in the latest packet'],
 ['频域变异系数','Spectral CV','%','各频点幅度标准差 / 均值','Across-tone standard deviation / mean magnitude']]],
 ['CSI 幅度曲面','CSI amplitude surface','近 96 包的频域幅度沿时间展开。','Frequency profiles across the latest 96 packets.',[
 ['曲面高度差','Surface range','counts','窗口内最大幅度减最小幅度','Maximum minus minimum magnitude over the surface'],
 ['时间变化均方根','Temporal RMS change','counts','同一频点相邻包幅度差的均方根','RMS magnitude increment between consecutive packets at each tone'],
 ['频域粗糙度','Frequency roughness','counts','同一包内相邻有效频点差的均方根','RMS magnitude difference across physically adjacent active bins']]],
 ['信道轮廓偏差','Channel profile deviation','相对近期基线的变化；图上放大 5 倍，数值保留原尺度。','Departure from a recent baseline. Plot gain ×5; metrics use unamplified values.',[
 ['均方根偏差','RMS deviation','ln','平滑归一化轮廓比值的对数均方根','RMS log ratio of stabilized normalized profiles'],
 ['最大绝对偏差','Peak absolute deviation','ln','各有效频点中最大的绝对对数偏差','Largest absolute log ratio across active tones'],
 ['超阈值频点占比','Tones above threshold','%','绝对对数偏差超过 0.10 的频点比例','Share of active tones with absolute log ratio above 0.10']]],
 ['I/Q 星座','I/Q constellation','最近 1 秒的可视化采样点。','Displayed complex samples over the latest second.',[
 ['I 中心','I centroid','counts','窗口内有效点实部的均值','Mean real component of displayed active-tone samples'],
 ['Q 中心','Q centroid','counts','窗口内有效点虚部的均值','Mean imaginary component of displayed active-tone samples'],
 ['点云离散半径','RMS scatter radius','counts','复数点到窗口质心的均方根距离','RMS distance from the complex centroid']]],
 ['相对相位轨迹','Relative phase trails','去除公共旋转及线性相位斜坡；轨迹离散度在图上放大 5 倍。','Common rotation and linear ramp removed; trail dispersion shown at ×5.',[
 ['圆周集中度','Circular concentration','R','每个频点时间方向的平均单位向量长度，再跨频点取均值','Mean per-tone resultant length across the displayed history'],
 ['圆周离散度','Circular dispersion','1−R','1 减去集中度，越大表示相位越分散','One minus concentration; larger values indicate greater angular spread'],
 ['相邻帧相位变化','Mean phase step','°','各频点相邻有效帧的最短转角绝对值均值','Mean absolute wrapped phase step across consecutive valid frames']]]
];
const diagDefs=[
 ['包速率','Packets/s','pkt/s','pps'],['新包累计','Fresh','pkt','fresh'],['丢包累计','Dropped','pkt','dropped'],
 ['背压累计','Backpressure','','backpressure'],['采样间隔','Interval','ms','capture-interval'],['接收强度','RSSI','dBm','rssi'],['信噪比','SNR','dB','snr']
];
const trends=[
 ['接收信号强度','RSSI','dBm','接收机上报值，1 秒均值。','Receiver reading, averaged over one second.'],
 ['噪声底','Noise floor','dBm','接收机上报的有效负值，1 秒均值。','Mean of valid negative noise-floor readings over one second.'],
 ['信噪比','Signal-to-noise ratio','dB','对有噪声底的每包计算 RSSI − 噪声底，再取均值。','Mean per-packet RSSI minus noise floor for valid pairs.'],
 ['采样间隔','Capture interval','ms','相邻设备时间戳之差的 1 秒均值。','Mean positive increment in device capture time over one second.'],
 ['接收包速率','Received packet rate','pkt/s','电脑实收包数 / 实际经过时间。','Received packets divided by elapsed host time.'],
 ['平均 CSI 幅度','Mean CSI magnitude','counts','每秒取最新包；原始复数幅度按有效子载波求均值。','Latest packet per second; mean raw complex magnitude across active tones.'],
 ['聚合扰动相对四分位距','Aggregated turbulence IQR / mean','','邻近 5 个频点聚合后，扰动序列四分位距 / 均值绝对值。','Relative interquartile range of the five-tone aggregated turbulence series.'],
 ['扰动一阶自相关','Turbulence autocorrelation','','扰动序列滞后 1 个采样槽的相关性。','Lag-one autocorrelation of spatial turbulence.'],
 ['扰动中位数穿越率','Turbulence crossing rate','','相邻有效槽跨越窗口中位数的比例。','Share of adjacent valid pairs crossing the window median.'],
 ['轮廓位移滞后比','L1 displacement lag ratio','','归一化轮廓滞后 10 槽与相邻槽的平均位移之比。','Mean normalized-profile displacement at lag ten relative to lag one.'],
 ['子带运动能量分布','Subband energy spread','','8 个子带相邻时刻变化能量的参与率。','Participation ratio of adjacent-step motion energy across eight subbands.'],
 ['相干创新能量','Coherent innovation energy','','8 个子带按 80 ms 分箱，比较恒速预测残差的低阶与高阶 DCT 能量。','Low- versus high-order DCT energy in constant-velocity residuals of 80 ms subband profiles.'],
 ['超额轨迹长度','Excess path','','比较两步轨迹长度与弦长，扣除高阶 DCT 路径超额。','Two-step path length above its chord, corrected for high-order DCT excess.'],
 ['子带秩序滞后差','Subband Kendall lag excess','','用 Kendall 秩距离比较不同滞后下的子带排序变化。','Change in subband ordering across lags using Kendall rank distance.']
];
function mean(a){return a.length?a.reduce((s,v)=>s+v,0)/a.length:null}
function viewMetrics(page) {
 const frames=rawCsi.amplitudePackets, a=frames.at(-1);
 if(!a)return [];
 const tones=rawCsiVisibleSubcarriers(a), mags=tones.map(k=>a[k]);
 if(!mags.length)return [];
 if(page===0){
   const m=mean(mags); return [m,Math.max(...mags),m?100*Math.sqrt(mean(mags.map(x=>(x-m)**2)))/m:null];
 }
 if(page===1){
   let lo=Infinity,hi=-Infinity,t=0,f=0,nt=0,nf=0;
   for(let i=0;i<frames.length;i++)for(let j=0;j<tones.length;j++){
     const k=tones[j],v=frames[i][k]; lo=Math.min(lo,v);hi=Math.max(hi,v);
     if(i>0){t+=(v-frames[i-1][k])**2;nt++}
     if(j>0 && tones[j-1]===k-1){f+=(v-frames[i][k-1])**2;nf++}
   }return [hi-lo,nt?Math.sqrt(t/nt):null,nf?Math.sqrt(f/nf):null];
 }
 if(page===2){
   const d=tones.map(k=>Math.abs(rawCsi.latestDelta[k]));
   return [Math.sqrt(mean(d.map(x=>x*x))),Math.max(...d),100*d.filter(x=>x>0.1).length/d.length];
 }
 if(page===3){
   let x=0,y=0,power=0,n=0;
   for(const frame of rawCsi.iqHistory)for(const k of tones){
     const i=frame[k*2],q=frame[k*2+1]; x+=i;y+=q;power+=i*i+q*q;n++;
   }
   return n?[x/n,y/n,Math.sqrt(Math.max(0,power/n-(x/n)**2-(y/n)**2))]:[];
 }
 const history=rawCsi.phaseHistory;
 if(history.length<2)return [];
 const concentrations=[],steps=[];
 for(let k=0;k<RAW_CSI_SELECTED_SUBCARRIERS.length;k++){
   let cx=0,cy=0,n=0,prev=null;
   for(const frame of history){
     const x=frame[2*k],y=frame[2*k+1],r=Math.hypot(x,y);
     if(r<1e-6){prev=null;continue}
     cx+=x/r;cy+=y/r;n++;const rad=Math.atan2(y,x);
     if(prev!==null){const d=rad-prev;steps.push(Math.abs(Math.atan2(Math.sin(d),Math.cos(d)))*180/Math.PI)}
     prev=rad;
   }if(n>=2)concentrations.push(Math.min(1,Math.hypot(cx,cy)/n));
 }
 const R=mean(concentrations);return [R,R==null?null:1-R,mean(steps)];
}
