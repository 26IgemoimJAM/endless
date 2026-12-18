'use strict';
const $ = s => document.querySelector(s);
const canvas = $('canvas'), c = canvas.getContext('2d');
const green='#40ff70', mint='#a1ffc0', tau=2*Math.PI;
const clamp=(x,a=0,b=1)=>Math.max(a,Math.min(x,b));
let w,h,scale,unit,portrait;
function resize(){
  const ratio=Math.min(devicePixelRatio,2);
  w=canvas.clientWidth; h=canvas.clientHeight;
  canvas.width=w*ratio; canvas.height=h*ratio;
  scale=Math.min(w/1000,h/620);
  portrait=w/h<1.12;
  unit=portrait?Math.min(w/600,h/740):Math.min(w/1000,h/680);
  c.setTransform(scale*ratio,0,0,scale*ratio,canvas.width/2,canvas.height/2);
}
window.addEventListener('resize',resize);
resize();

function rect(x,y,width,height,r,color,stroke=0){
  c.beginPath(); c.roundRect(x,y,width,height,r);
  if(stroke){c.lineWidth=stroke;c.strokeStyle=color;c.stroke()}
  else{c.fillStyle=color;c.fill()}
}
function circle(x,y,r,color){
  c.fillStyle=color;c.beginPath();c.arc(x,y,r,0,tau);c.fill();
}
function line(x,y,X,Y,color,width=1){
  c.beginPath();c.moveTo(x,y);c.lineTo(X,Y);c.strokeStyle=color;c.lineWidth=width;c.stroke();
}
let sparks=[];
function burst(x,y,n=32){
  for(let i=0;i<n;i++){
    const a=Math.random()*tau,v=40+Math.random()*360;
    sparks.push({x,y,vx:Math.cos(a)*v,vy:Math.sin(a)*v,life:.3+Math.random()*.52});
  }
}
let audio,output,muted=false;
let epoch=0,step=0,bridge=null;
let round=0,bpm=96,rate=1;
let time=0,mode='load',stage=0,elapsed=0,limit=0;
const stages=[
  {mode:'ready',hint:'90%에서 클릭'},
  {mode:'pull',limit:6,hint:'초록색 밧줄을 잡고 오른쪽으로 당기세요'},
  {mode:'drop',limit:0,hint:'점선에 정렬되면 클릭'},
  {mode:'lights',limit:17,hint:'누른 전구와 양옆이 반전됩니다. 모두 켜세요'},
  {mode:'arrows',limit:10,hint:'왼쪽부터 순서대로 방향키나 화면 아래 화살표를 누르세요'},
  {mode:'timing',limit:16,hint:'움직이는 칸이 점선과 겹치면 클릭하거나 스페이스를 누르세요'}
];
const initial={fill:0,depth:0,open:0,vertical:0,detail:0,separation:0,dive:0,loss:0,impact:0};
const fx={...initial};
let destination=1;
const cells=7;
const kicks=Array.from({length:cells},()=>({v:0}));
function state(name){
  mode=name;
  canvas.style.cursor='default';
  canvas.dataset.state=name;
}
function note(freq,len=.12,volume=.06,end=freq,delay=0,type='sine'){
  // Mute at the output so a note queued before unmuting still lands on time.
  if(!audio)return;
  const t=audio.currentTime+delay,o=audio.createOscillator(),g=audio.createGain();
  o.type=type;o.frequency.setValueAtTime(freq,t);o.frequency.exponentialRampToValueAtTime(end,t+len);
  g.gain.setValueAtTime(0,t);g.gain.linearRampToValueAtTime(volume,t+.006);
  g.gain.exponentialRampToValueAtTime(.0001,t+len);
  o.connect(g).connect(output);o.start(t);o.stop(t+len+.01);
}

// The sound and the playhead share an epoch. Schedule eighth notes a little
// ahead, without accumulating the time spent waiting for the next frame.
let lastAudioTime=null;
function advanceClock(dt){
  // Keep playing in silence if the browser won't start the audio context.
  const now=audio?.state==='running'?audio.currentTime:null;
  time+=now!==null && lastAudioTime!==null ? now-lastAudioTime : dt;
  lastAudioTime=now;
}
const melody=[220,330,440,330,261.63,392,523.25,392];
const flourish=[440,660,880,659.25,523.25,659.25,880,1320];
function music(){
  const now=time, half=30/bpm;
  for(;epoch+step*half<=now+.06;step++){
    const delay=epoch+step*half-now;
    if(delay<-.04)continue;
    const i=bridge ? step-bridge.first : -1;
    if(i>=8)break;
    const wait=Math.max(0,delay);
    if((i<0?step:i)%2===0)note(154,.23,.1,43,wait);
    const pitch=i<0 ? melody[step%8] : flourish[i];
    note(pitch,i<0 ? .21 : half*1.6,i<0 ? .035 : .055,pitch,wait,'triangle');
    if(i===2)note(110,half*2,.08,880,wait);
    if(i===4)note(880,half*2,.065,165,wait);
    if(i===6)note(220,half*2,.08,220,wait);
  }
}


function start(){
  gsap.killTweensOf([fx,...kicks]);
  Object.assign(fx,initial);
  kicks.forEach(k=>k.v=0);
  stage=round=step=elapsed=limit=time=0;
  bpm=96;rate=1;drag=null;hover=-1;sparks=[];
  canvas.dataset.round=0;
  canvas.dataset.bpm=bpm;
  canvas.setAttribute('aria-label',stages[0].hint);
  state('load');
  gsap.to(fx,{fill:.9,duration:2.4,ease:'power1.inOut',onComplete:()=>state('ready')});
}
function enter(){
  state('enter');note(85,.75,.18,644);
  destination=1;
  gsap.timeline().to(fx,{depth:1,duration:.5,ease:'power2.out'})
    .call(()=>note(120,.95,.11,1240))
    .to(fx,{dive:1,duration:1.42,ease:'power2.inOut'})
    .call(()=>{
      prepare(1);
      epoch=time+.025;
      gsap.to(fx,{detail:1,duration:.52,ease:'power2.out',onComplete:playStage});
    });
}

// On the middle beat the bar folds down to a line. Its end and the
// subdivisions stay attached while it turns into the next playing field.
function track(){
  const p=fx.dive, u=unit/scale;
  const mix=(a,b)=>a+(b-a)*p;
  const v=mix(fx.vertical,destination===2?1:0);
  const opened=mix(fx.open,1);
  const d=fx.depth*(1-p);
  const length=(642+158*opened)*(1-v)+410*u*v;
  const height=(48+36*opened)*(1-v)+170*u*v;
  const radius=(4+38*opened)*(1-v)+12*u*v;
  const inset=7-2*opened;
  const inside=length-2*inset;
  const end=length/2, top=-height/2;
  const remaining=mix(1-fx.fill,destination===1?.84:1);
  const boundary=end-inset-inside*remaining;

  // Extend the already loaded portion out of view instead of drawing another bar.
  const reach=Math.hypot(w,h)/scale+length;
  const shown=length+Math.min(reach,fx.open*reach+inside*9*p);
  const left=end-shown;
  const fold=bridge?Math.sin(Math.PI*clamp((bridge.at-1)/2)):0;
  c.save();
  c.translate(0,43*u*v);
  c.rotate(-Math.PI/2*v-d*.18);
  c.transform(1+.12*d,0,.24*d,1+.08*d,0,0);
  c.save();
  c.scale(1,1-.98*fold);
  if(d>0){
    for(let i=Math.ceil(36*d);i>0;i--)
      rect(left+i*.58,top+i,shown,height,radius,'#00873a');
  }
  rect(left,top,shown,height,radius,'black');
  rect(left,top,shown,height,radius,green,3);
  const fillWidth=boundary-left-inset;
  if(fillWidth>0){
    const r=Math.max(0,radius-inset);
    rect(left+inset,top+inset,fillWidth,height-2*inset,[r,0,0,r],green);
  }

  c.restore();
  if(fold>.7){
    c.save();c.globalAlpha*=(fold-.7)/.3;
    line(left,0,end,0,mint,1.6);
    c.restore();
  }
  // As the camera follows the filled edge, minor divisions become major ones.
  if(opened>0){
    c.save();
    c.globalAlpha*=opened;
    const base=-top*(1-.98*fold)+5;
    const spacing=inside*(1+9*p)/10;
    function divisions(step,alpha,size){
      if(alpha<=0)return;
      c.save();c.globalAlpha*=alpha;
      for(let x=end-inset;x>=left;x-=step)
        line(x,base,x,base+size*(1+fold*Math.sin(x*.05+7*p)),green,1.8);
      c.restore();
    }
    divisions(spacing,1-p,12);
    divisions(spacing/10,p,12);
    if(p>0&&!bridge){
      const wave=Math.sin(Math.PI*p);
      c.globalAlpha*=wave;
      for(let i=0;i<14;i++){
        const x=end-((p*1.3+i*.317)%1)*length;
        const y=(i%2?1:-1)*(height/2+32+(i*17)%52);
        line(x,y,x-(22+i*5)*wave,y,green,2);
      }
    }
    c.restore();
  }
  c.restore();
}
// The dot leaves the old 90% mark, strikes the centre at t=2,
// then lands at the actual origin of the next piece, filament or cord.
function flightPoint(t){
  const u=unit/scale;
  const a=clamp(t-1), b=clamp(t-2);
  if(t<2){
    if(stage===2){
      const arc=4*a*(1-a);
      return [190*arc,-117*u*(1-a)-230*arc*(1-a)];
    }
    return [316*(1-a),-670*a*(1-a)];
  }
  if(destination===2)return [-100*u*b-132*Math.sin(Math.PI*b),-195*u*b*(2-b)];
  if(destination===3)return [-36*b-124*Math.sin(Math.PI*b),-103*b-320*b*(1-b)];
  if(destination===4)return [cellX(0)*b,-620*b*(1-b)];
  if(destination===5)return [cellX(0)*b,-travel*b*(2-b)];
  return [(-395+790*.16)*b,-520*b*(1-b)];
}
// The bar shows the magnified last slice. The type shows total progress.
// Build decimal places as glyphs so a long run never rounds up to 100%.
const progressDigits=[0,5,8,9];
function progressType(t,n){
  const enter=1-(1-clamp(t/.65))**3;
  const leave=clamp((t-2.85)/.75)**2;
  if(!enter||leave===1)return;
  const roll=clamp((t-.75)/1.25);
  const spin=roll*roll*(3-2*roll);
  const phase=(n-1)%3, places=Math.floor((n-1)/3);
  const from=progressDigits[phase], to=progressDigits[phase+1];
  const value=from+(to-from)*spin;
  const prefix=places===0?'9':places<=6?'99.'+'9'.repeat(places-1):'99.999…99';
  const addDigit=places>0&&phase===0;
  const addPoint=addDigit&&places===1;
  const reveal=addDigit?1-(1-clamp((t-.6)/.65))**3:1;
  const pulse=1-clamp(Math.abs(t-2)/.38);

  c.save();
  c.font='900 100px "Arial Black","Segoe UI",sans-serif';
  c.textBaseline='alphabetic';
  const digit=c.measureText('9').width;
  const fixed=c.measureText(addPoint?'99':prefix).width;
  const slot=c.measureText(prefix).width;
  const width=fixed+(slot+digit-fixed)*reveal+56;
  // Slide into the clear space beside a vertical board, staying upright.
  const vertical=fx.vertical+(Number(destination===2)-fx.vertical)*fx.dive;
  const above=h/scale>1200;
  const shift=vertical**3,side=above?0:shift;
  const boardEdge=115*unit/scale;
  const available=850+(465-boardEdge-850)*side;
  const size=Math.min(3.38,available/width);
  const x=side*(boardEdge+465)/2;
  const lift=above?shift*(240*unit/scale+35*size-132):0;
  const y=-132+96*(1-enter)-lift-85*leave;
  c.translate(x,y);
  c.scale(size,size);
  c.translate(-width/2,35);
  c.globalAlpha=enter*(1-leave);
  const ink=c.createLinearGradient(0,-72,0,3);
  ink.addColorStop(0,'#1c9252');
  ink.addColorStop(1,'#0b4728');
  c.fillStyle=ink;c.strokeStyle='#44fc8390';c.lineWidth=.45;
  function glyph(text,left,base=0){
    c.fillText(text,left,base);
    c.strokeText(text,left,base);
  }
  glyph(addPoint?'99':prefix,0);
  c.save();
  c.globalAlpha*=reveal;
  c.translate(fixed,0);
  c.scale(reveal,1);
  c.translate(-fixed,0);
  if(addPoint)glyph('.',fixed);
  // Only the changing column rolls upward, like a mechanical counter.
  c.beginPath();c.rect(slot-1,-76,digit+2,80);c.clip();
  const current=Math.floor(value), offset=(value-current)*80;
  glyph(current,slot,-offset);
  if(current<to)glyph(current+1,slot,80-offset);
  if(pulse>0&&current>=to-1){
    c.globalAlpha*=pulse;
    c.fillStyle=green;
    c.fillText(to,slot,current===to?-offset:80-offset);
  }
  c.restore();
  c.translate(width-50,-39);c.scale(.48,.48);
  c.fillStyle='#41c976';
  glyph('%',0);
  c.restore();
}
function orbit(t){
  const strength=Math.sin(Math.PI*clamp((t-1)/2));
  if(strength<=0)return;
  const radius=74+115*strength;
  c.save();
  c.globalAlpha=strength;
  c.rotate((t-2)*1.9);
  for(let i=0;i<3;i++){
    c.beginPath();
    c.arc(0,0,radius+i*15,i*2.1,i*2.1+1.68*strength);
    c.lineWidth=i===1?3:1;
    c.strokeStyle=i===1?green:'#62cb9980';
    c.stroke();
  }
  for(let i=0;i<48;i++){
    c.rotate(tau/48);
    const r=radius+46,major=i%6===0;
    if(major)line(r,0,r+18*strength,0,mint,2);
    else circle(r,0,1.5,'#86ffb9aa');
  }
  c.restore();
}
function drawBridge(){
  const t=bridge.at;
  if(t<.38||t>=3.45)return;
  const [x,y]=flightPoint(t);
  const show=clamp((t-.38)/.62)*clamp((3.45-t)/.45);
  c.save();
  c.globalAlpha=show;
  // Sample the same path at earlier beats, independent of frame rate.
  const tail=Math.min(.52,Math.max(0,t-1),Math.max(0,3.45-t));
  for(let j=0;j<3&&tail>0;j++){
    c.beginPath();
    for(let i=0;i<=32;i++){
      const s=i/32, [px,py]=flightPoint(t-s*tail);
      const spread=(j-1)*24*Math.sin(s*Math.PI)*tail;
      c.lineTo(px+spread,py+spread);
    }
    c.lineWidth=j===1?6:1.5;
    c.strokeStyle=['#52fdd4','#40ff70',mint][j];
    c.stroke();
  }
  for(let i=1;i<=5&&tail>0;i++){
    const [px,py]=flightPoint(t-tail*i/5);
    circle(px,py,9-i*1.4,mint);
  }
  const hit=clamp(t-2);
  ripple(0,0,hit,200);
  ripple(0,0,clamp((hit-.12)*1.35),100);
  ripple(x,y,clamp((t-3)*2.3),90);
  const beat=1-clamp(Math.abs(t-Math.round(t))*4);
  const glow=c.createRadialGradient(x,y,0,x,y,75+40*beat);
  glow.addColorStop(0,'#a1ffc0b0');glow.addColorStop(1,'#40ff7000');
  circle(x,y,116,glow);
  c.translate(x,y);
  c.scale(show,show);
  const r=13+8*beat;
  circle(0,0,r+3,'black');
  circle(0,0,r,'#edfff4');
  c.restore();
}

// All three stages occupy the same 800-unit track.
let pull,drag,bulbs,placed,block,fall,aligned,phase;
const pieces=[];
for(let k=0;k<4;k++){
  const y=8-2*k;
  if(k%2){
    for(const x of [2,0])pieces.push({x,y,cells:[[0,0],[1,0],[0,-1],[1,-1]]});
  }else{
    pieces.push({x:0,y,cells:[[0,0],[1,0],[2,0],[0,-1]]},
                {x:1,y,cells:[[0,-1],[1,-1],[2,-1],[2,0]]});
  }
}
pieces.push({x:0,y:0,cells:[[0,0],[1,0],[2,0],[3,0]]});

function nextStage(current,count){
  const total=stages.length-1;
  if(count<total)return count+1;
  return 1+(current+Math.floor(Math.random()*(total-1)))%total;
}
function prepare(n){
  stage=n;state('opening');elapsed=0;
  Object.assign(fx,{vertical:n===2?1:0,open:1,depth:0,dive:0,fill:n===1?.16:0,
    separation:0,detail:0,impact:0});
  drag=null;pull=.16;placed=0;phase=0;fall=0;block=-2;aligned=false;
  if(n===4||n===5)prepareRow(n);
  if(n===3){
    bulbs=Array(cells).fill(1);
    // Construct every puzzle by applying reversible moves to the solved row.
    const switches=round<3?[0,2,3,6]:[0,1,2,3,4,5,6].filter(()=>Math.random()<.55);
    if(switches.length<3)switches.splice(0,switches.length,1,3,5);
    switches.forEach(toggle);
  }
  gsap.killTweensOf([cord,...kicks]);
  kicks.forEach(k=>k.v=0);
  Object.assign(cord,{stretch:0,y:0});
}
function playStage(){
  bpm=96+20*Math.log2(round+1);
  rate=bpm/96;
  canvas.dataset.round=round+1;
  canvas.dataset.bpm=bpm.toFixed(2);
  const game=stages[stage];
  limit=game.limit/Math.sqrt(rate);
  canvas.setAttribute('aria-label',game.hint);
  state(game.mode);
}
function finish(){
  state('change');drag=null;
  destination=nextStage(stage,++round);
  const beat=60/bpm;
  const first=Math.max(step,Math.ceil((time-epoch)*2/beat));
  const start=epoch+first*beat/2;
  const tl=gsap.timeline({paused:true});
  bridge={tl,start,first,beat,at:0,pressed:time,completed:round};
  // Immediate tactile feedback, then one bar in beat units: fold, fly, land.
  note(440,.18,.06,660);
  if(stage===1){
    burst(edge(),0,22);
    note(1850,.11,.17,66,0,'triangle');
    note(175,.19,.14,38);
    tl.to(fx,{fill:.85,duration:.14,ease:'power3.out'},0)
      .to(fx,{fill:.9,duration:.72,ease:'elastic.out(1,.5)'});
  }else{
    tl.to(fx,{fill:.9,duration:.76,ease:'power2.inOut'},.12);
  }
  const foldAt=stage===1 ? .72 : .26;
  tl.to(fx,{detail:0,duration:1-foldAt,ease:'power2.in'},foldAt)
    .to(fx,{dive:1,duration:2,ease:'power2.inOut'},1);
}
function advanceBridge(){
  const b=bridge;
  b.at=clamp((time-b.start)/b.beat,0,4);
  if(mode==='change'){
    if(stage===1)fx.separation=clamp((time-b.pressed)/(b.start+b.beat-b.pressed));
    b.tl.time(b.at);
    if(b.at>=3){
      b.tl.kill();
      prepare(destination);
    }
  }
  if(b.at>=3)fx.detail=1-(4-b.at)**3;
  if(b.at>=4){
    epoch=b.start+4*b.beat;step=0;bridge=null;
    playStage();
  }
}
function fail(){
  state('lost');drag=null;
  note(247,.64,.13,42,0,'triangle');
  canvas.setAttribute('aria-label','게임 오버. 클릭해서 처음부터 시작');
  gsap.to(fx,{loss:1,duration:.48,ease:'power2.out',onComplete:()=>state('over')});
}
function retry(){
  state('retry');
  gsap.to(fx,{loss:0,detail:0,fill:0,open:0,vertical:0,duration:.45,ease:'power2.inOut',onComplete:start});
}
function retryIcon(){
  c.save();c.globalAlpha=fx.loss;
  c.rotate((1-fx.loss)*Math.PI);
  c.strokeStyle=green;c.lineWidth=7;
  c.beginPath();c.arc(0,0,38,-Math.PI*.25,Math.PI*1.48);c.stroke();
  c.beginPath();c.moveTo(-10,-54);c.lineTo(15,-38);c.lineTo(-10,-22);c.fillStyle=green;c.fill();
  c.restore();
}
let hover=-1;
function ripple(x,y,t,r){
  if(t<=0||t>=1)return;
  c.save();
  c.globalAlpha*=1-t;
  c.strokeStyle=green;c.lineWidth=1+4*(1-t);
  c.beginPath();c.arc(x,y,r*(.28+t),0,tau);c.stroke();
  c.restore();
}
// The rope starts at the leading edge of the inset, 790-unit fill.
const cord={stretch:0,y:0};
const edge=()=>790*pull-395;
const slack=122, takeUp=20;
function cordPoint(t){
  const bend=1-cord.stretch;
  const wave=-Math.sin(t*tau)*(16+2*Math.sin(time*5))
    +t*4*Math.sin(time*4-3*t);
  return [edge()+t*(slack+takeUp*cord.stretch),cord.y*t+wave*bend];
}
function nearCord(x,y){
  const pad=Math.max(18,14/scale);
  for(let i=0;i<=18;i++){
    const [a,b]=cordPoint(i/18);
    if(Math.hypot(a-x,b-y)<pad)return true;
  }
  return false;
}
function rope(){
  c.save();
  const snap=fx.separation;
  if(!snap){
    c.setLineDash([5,5]);
    line(316,-64,316,-28,green,2);line(316,28,316,64,green,2);
    c.setLineDash([]);
  }else{
    ripple(edge(),0,clamp(snap*3),92);
    const kick=1-(1-snap)**8;
    c.translate(edge()+71+44*kick+20*snap,cord.y/2-620*snap+900*snap*snap);
    c.rotate(1.15*kick+4.8*snap);
    c.translate(-edge()-71,-cord.y/2);
  }
  c.lineCap='round';c.lineJoin='round';
  c.beginPath();
  for(let i=0;i<=36;i++){
    const t=i/36*(bridge&&mode==='opening'?fx.detail:1);
    const [x,y]=cordPoint(t);
    const curl=1-Math.exp(-15*snap);
    c.lineTo(x+curl*(.5-t)*24,y+curl*18*Math.sin(t*tau-snap*11));
  }
  c.strokeStyle=green;
  c.lineWidth=14-4*cord.stretch;
  c.stroke();
  c.restore();
}
function tile(x,y,style){
  if(style==='ghost'){
    c.setLineDash([5,4]);rect(x+2,y+2,36,36,5,mint,2);c.setLineDash([]);return;
  }
  rect(x+1,y+1,38,38,5,style==='active'&&!aligned?mint:green);
}
function board(){
  c.save();c.scale(unit/scale,unit/scale);
  c.translate(-80,-157);
  for(let i=0;i<40;i++){
    const s=38*clamp(fx.detail*2-1+i/39);
    rect(i%4*40+20-s/2,Math.floor(i/4)*40+20-s/2,s,s,5,'#062815');
  }
  for(let i=0;i<=Math.min(placed,8);i++){
    const p=pieces[i];
    for(const [x,y] of p.cells)tile((p.x+x)*40,(p.y+y+1)*40,i===placed?'ghost':'set');
  }
  if(placed<9){
    const p=pieces[placed];
    const x=block*40, y=-58-36*(1-fx.detail)+(58+(p.y+1)*40)*fall;
    if(aligned&&!fall){
      for(const [a,b] of p.cells)rect(x+a*40,0,40,(p.y+b+1)*40,0,'#7eff9c14');
    }
    if(fall>0){
      c.save();
      for(let j=1;j<=4;j++){
        c.globalAlpha=.38/j;
        for(const [a,b] of p.cells)tile(x+a*40,y+b*40-j*38*fall,'active');
      }
      c.restore();
    }
    if(bridge&&mode==='opening'){
      // The landing dot splits directly into the four cells of the first L.
      const s=fx.detail;
      for(const [a,b] of p.cells){
        const size=28+10*s;
        rect(-20+(a-1)*40*s-size/2,-38+b*40*s-size/2,size,size,14-9*s,mint);
      }
    }else{
      for(const [a,b] of p.cells)tile(x+a*40,y+b*40,'active');
    }
  }
  c.restore();
}
function toggle(i){
  for(let k=Math.max(0,i-1);k<=Math.min(6,i+1);k++)bulbs[k]^=1;
}
function lamps(){
  bulbs.forEach((on,i)=>{
    const x=-342+i*102;
    const landing=bridge&&mode==='opening', folding=bridge&&mode==='change';
    const s=fx.detail;
    c.save();
    if(landing){
      c.translate(-36+(x+36)*s,-103*(1-s));
      c.scale(s,s);
    }else if(folding){
      c.translate(316+(x-316)*s,-(70+i*9)*Math.sin(s*Math.PI));
      c.scale(s,s);
    }else c.translate(x,0);
    rect(-49,-37,98,74,4,on?green:'#062815');
    const selected=mode==='lights'&&i===hover;
    if(selected)rect(-46,-34,92,68,4,on?'black':green,4);
    const lift=bridge?1:clamp(fx.detail*1.6-i*.1);
    const kick=kicks[i].v;
    ripple(0,-103,1-kick,65);
    c.translate(0,-37);
    c.scale(lift*(1-.14*kick),lift*(1+.22*kick));
    c.translate(0,37);
    line(0,-37,0,-66,green,4);
    circle(0,-103,selected?36:31,on?green:'black');
    c.strokeStyle=green;c.lineWidth=3;c.stroke();
    for(let j=0;j<3;j++)rect(-13,-73+j*6,26,4,2,green);
    for(const a of [-1,1])line(a*5,-71,a*11,-105,on?'black':green,3);
    line(-11,-105,11,-105,on?'black':green,2);
    if(on)for(let j=-2;j<=2;j++){
      const a=j*.68;
      line(41*Math.sin(a),-103-41*Math.cos(a),50*Math.sin(a),-103-50*Math.cos(a),green,3);
    }
    c.restore();
  });
}
// Seven equal slots fill the first 90% of the visible interval.
const pitch=790*.9/cells, travel=178;
const cellX=i=>-395+(i+.5)*pitch;
const arrowCodes=['ArrowLeft','ArrowUp','ArrowDown','ArrowRight'];
const keyX=i=>(i-1.5)*128;
const keyY=204;
const row={};
function prepareRow(n){
  Object.assign(row,{keys:[],lastKey:-1,pressed:-1,miss:-1,y:-travel,start:0,spawn:-1});
  if(n!==4)return;
  // Include each direction at least once, with a fresh order every time.
  row.keys=[0,1,2,3];
  while(row.keys.length<cells)row.keys.push(Math.floor(Math.random()*4));
  for(let i=cells-1;i>0;i--){
    const j=Math.floor(Math.random()*(i+1));
    [row.keys[i],row.keys[j]]=[row.keys[j],row.keys[i]];
  }
}
function keyAt(x,y){
  if(Math.abs(y-keyY)>56)return -1;
  return arrowCodes.findIndex((_,i)=>Math.abs(x-keyX(i))<=58);
}
function missCell(){
  row.miss=time;
  note(150,.15,.065,67,0,'triangle');
}
function fillCell(){
  const i=placed++;
  row.miss=-1;
  burst(cellX(i),0,12);
  note(330*2**(i/7),.24,.085);
  gsap.fromTo(kicks[i],{v:1},{v:0,duration:.35/rate,ease:'power2.out'});
  if(placed===cells)finish();
}
function pressArrow(i){
  row.lastKey=i;row.pressed=time;
  if(i!==row.keys[placed])return missCell();
  fillCell();
}
function inTarget(){
  return Math.abs(row.y)<=38;
}
function cellHeight(beat){
  return (placed%2?1:-1)*travel*Math.cos((beat-row.start)*Math.PI/4);
}
function lockCell(){
  if(time-row.miss<.23)return;
  if(!inTarget())return missCell();
  // Cross the centre on even beats, including after a missed pass.
  row.start=2*Math.round((time-epoch)*bpm/120);
  state('snap');
  gsap.to(row,{y:0,duration:.15/rate,ease:'power3.out',onComplete(){
    state('timing');
    fillCell();
    row.y=placed%2?travel:-travel;
    row.spawn=time;
  }});
}
function arrowIcon(i,x,y,size,color){
  c.save();
  c.translate(x,y);
  c.rotate([Math.PI,-Math.PI/2,Math.PI/2,0][i]);
  c.lineCap='round';c.lineJoin='round';
  c.strokeStyle=color;c.lineWidth=size*.31;
  c.beginPath();
  c.moveTo(-size,0);c.lineTo(size,0);
  c.moveTo(.15*size,-.85*size);c.lineTo(size,0);c.lineTo(.15*size,.85*size);
  c.stroke();c.restore();
}
function drawKeys(){
  arrowCodes.forEach((_,i)=>{
    const down=i===row.lastKey&&time-row.pressed<.14;
    const x=keyX(i), y=keyY+(down?6:0);
    const color=down&&row.miss===row.pressed?'#ff806c':green;
    rect(x-56,keyY-50,112,108,15,'#106635');
    rect(x-56,y-50,112,100,15,down?color:'#041d0e');
    rect(x-56,y-50,112,100,15,color,2.5);
    arrowIcon(i,x,y,23,down?'black':mint);
  });
}
function movingCell(x,miss){
  const y=row.y,ok=inTarget();
  const tint=miss?'#ff806c':ok?green:mint;
  c.save();
  c.translate(x,0);
  c.setLineDash([4,8]);
  for(const side of [-1,1])line(0,side*48,0,side*(travel+38),'#267749',2);
  c.setLineDash([7,5]);
  rect(-47,-34,94,68,6,tint,2.5);
  c.setLineDash([]);
  for(const side of [-1,1]){
    line(side*44,-45,side*59,-45,tint,3);
    line(side*44,45,side*59,45,tint,3);
  }
  if(mode==='timing'){
    const beat=(time-epoch)*bpm/60;
    for(let j=3;j>0;j--){
      if(beat-row.start>j*.12){
        const past=cellHeight(beat-j*.12);
        rect(-47,past-35,94,70,6,'#40ff7038',2);
      }
    }
  }
  c.translate(0,y);
  const pop=1-(1-clamp((time-row.spawn)*rate/.22))**3;
  c.scale(pop,pop);
  rect(-49,-37,98,74,6,tint);
  // A pointer travels with the tile. The whole canvas accepts the click.
  c.beginPath();
  c.moveTo(-12,-19);c.lineTo(19,3);c.lineTo(5,5);
  c.lineTo(12,18);c.lineTo(4,22);c.lineTo(-3,9);c.lineTo(-12,19);
  c.closePath();c.fillStyle='black';c.fill();
  c.restore();
}
function drawRow(){
  const arrows=stage===4, s=fx.detail;
  const miss=time-row.miss<.2;
  const pulse=(1+Math.cos((time-epoch)*bpm/60*tau))/2;
  c.save();
  if(mode==='opening'){
    c.translate(cellX(0)*(1-s),arrows?0:-travel*(1-s));
    c.scale(s,s);
  }
  for(let i=0;i<cells;i++){
    const done=i<placed, active=i===placed;
    const x=cellX(i), hit=kicks[i].v;
    c.save();c.translate(x,0);
    if(active&&miss)c.translate(6*Math.sin((time-row.miss)*90),0);
    if(done){
      ripple(0,0,1-hit,74);
      c.scale(1+.09*hit,1+.18*hit);
    }
    const color=active&&miss?'#ff806c':mint;
    rect(-49,-37,98,74,5,done?green:active?'#124728':'#062815');
    if(arrows){
      if(active){
        rect(-47,-35,94,70,5,color,3);
        const tip=-60+6*pulse;
        c.beginPath();c.moveTo(-11,tip-12);c.lineTo(11,tip-12);c.lineTo(0,tip);
        c.fillStyle=color;c.fill();
      }
      arrowIcon(row.keys[i],0,0,active?20:17,done?'black':active?color:'#59bb78');
    }
    c.restore();
  }
  if(arrows&&placed<cells)drawKeys();
  if(!arrows&&placed<cells)movingCell(cellX(placed),miss);
  c.restore();
}
function drop(){
  const piece=pieces[placed];
  const ok=aligned;
  state('fall');
  if(ok)block=piece.x;
  note(490,.16,.06,120);
  gsap.to({v:0},{v:1,duration:.3/rate,ease:'power2.in',onUpdate(){fall=this.targets()[0].v},
    onComplete(){
      if(!ok)return fail();
      note(150+placed*40,.24,.13,70);
      gsap.fromTo(fx,{impact:1},{impact:0,duration:.34/rate,ease:'elastic.out(1,.45)'});
      burst((piece.x*40-28)*unit/scale,((piece.y+1)*40-157)*unit/scale);
      placed++;phase=0;fall=0;aligned=false;block=-2;
      if(placed===9)finish();else state('drop');
    }});
}
function update(dt){
  if(bridge){
    advanceBridge();
    music();
    return;
  }
  if(stage&&!['lost','over','retry'].includes(mode))music();
  if((stage&&mode===stages[stage].mode)||mode==='fall'){
    elapsed+=dt;
    if(limit&&elapsed>=limit)return fail();
  }
  if(mode==='timing')row.y=cellHeight((time-epoch)*bpm/60);
  if(mode==='drop'){
    phase+=dt*rate*.84*(2.3+.09*placed);
    const target=pieces[placed].x;
    const pos=1-3*Math.cos(phase);
    aligned=Math.abs(pos-target)<.84;
    block=aligned?target:pos;
  }
}

function draw(dt){
  const W=w/scale,H=h/scale;
  c.fillStyle='black';c.fillRect(-W/2,-H/2,W,H);
  c.save();
  c.globalAlpha=1-fx.loss*.88;
  if(stage===2)c.translate(0,9*fx.impact*unit/scale);
  if(bridge){
    progressType(bridge.at,bridge.completed);
    orbit(bridge.at);
  }
  track();
  c.globalAlpha*=fx.detail;
  if(fx.detail>0){
    if(stage===1)rope();
    if(stage===2)board();
    if(stage===3)lamps();
    if(stage===4||stage===5)drawRow();
    if(limit&&!bridge){
      const left=clamp(1-elapsed/limit);
      const y=stage===1?-102:stage===5?264:108;
      line(-150,y,150,y,'#09371d',4);
      line(-150,y,-150+300*left,y,green,4);
    }
  }
  c.restore();
  if(bridge)drawBridge();
  if(fx.loss)retryIcon();
  sparks=sparks.filter(p=>p.life>0);
  for(const p of sparks){
    p.life-=dt;p.vy+=dt*260;p.x+=dt*p.vx;p.y+=dt*p.vy;
    c.globalAlpha=clamp(p.life*2);line(p.x,p.y,p.x-p.vx*.03,p.y-p.vy*.03,mint,2);
  }
  c.globalAlpha=1;
}
function lampIndex(x){
  const i=Math.round((x+342)/102);
  return i>=0&&i<7?i:-1;
}
function point(e){return [(e.clientX-w/2)/scale,(e.clientY-h/2)/scale]}
canvas.onpointerdown=e=>{
  if(!e.isPrimary||e.button!==0)return;
  const [x,y]=point(e);
  if(mode==='over')return retry();
  if(mode==='ready'){
    if(!audio&&window.AudioContext){
      audio=new AudioContext();
      output=audio.createGain();output.gain.value=muted?0:1;
      output.connect(audio.destination);
    }
    audio?.resume();enter();
  }else if(mode==='pull'){
    if(!nearCord(x,y))return;
    gsap.killTweensOf(cord);
    drag={id:e.pointerId,x,y,pull,stretch:cord.stretch,offset:cord.y};
    canvas.setPointerCapture(e.pointerId);
    canvas.style.cursor='grabbing';
    note(270);
  }else if(mode==='drop')drop();
  else if(mode==='timing')lockCell();
  else if(mode==='arrows'){
    const i=keyAt(x,y);
    if(i!==-1)pressArrow(i);
  }
  else if(mode==='lights'){
    const i=lampIndex(x);
    if(i===-1)return;
    toggle(i);burst(i*102-342,-103,13);note(330*2**(i/7),.3,.09);
    for(let j=Math.max(0,i-1);j<=Math.min(6,i+1);j++){
      gsap.killTweensOf(kicks[j]);
      gsap.fromTo(kicks[j],{v:1},{v:0,duration:.48/rate,ease:'power2.out',
        delay:Math.abs(j-i)*.08/rate,immediateRender:false});
    }
    if(bulbs.every(Boolean))finish();
  }
};
function move(e){
  const [x,y]=point(e);
  hover=lampIndex(x);
  if(mode==='arrows')canvas.style.cursor=keyAt(x,y)!==-1?'pointer':'default';
  if(mode!=='pull')return;
  if(!drag){
    canvas.style.cursor=nearCord(x,y)?'grab':'default';
    return;
  }
  if(drag.id!==e.pointerId)return;
  const before=pull;
  const dx=x-drag.x;
  const free=takeUp*(1-drag.stretch);
  cord.stretch=clamp(drag.stretch+dx/takeUp);
  cord.y=clamp(y-drag.y+drag.offset,-23,23);
  // Only the displacement after the slack is gone can move the fill.
  pull=clamp(drag.pull+Math.max(0,dx-free)/790,drag.pull,.9);
  fx.fill=pull;
  if(Math.floor(before*24)!==Math.floor(pull*24))note(140+pull*500,.08);
  if(pull>=.9)finish();
}
canvas.onpointermove=move;
canvas.onpointerup=e=>{move(e);release(e)};
function release(e){
  if(drag?.id!==e.pointerId)return;
  drag=null;
  canvas.style.cursor='default';
  gsap.to(cord,{stretch:0,y:0,duration:.46,ease:'elastic.out(1,.5)'});
}
canvas.onpointercancel=canvas.onlostpointercapture=release;
window.addEventListener('keydown',e=>{
  if(e.repeat||e.target.tagName==='BUTTON'||document.hidden)return;
  if(mode==='arrows'){
    const i=arrowCodes.indexOf(e.code);
    if(i!==-1){
      e.preventDefault();
      pressArrow(i);
      return;
    }
  }
  if(e.code==='KeyM'){
    muted=!muted;
    if(output)output.gain.setTargetAtTime(muted?0:1,audio.currentTime,.004);
    if(!muted)note(660);
  }
  if(e.code==='Space'||e.code==='Enter'){
    if(mode==='ready')canvas.onpointerdown({isPrimary:true,button:0});
    else if(mode==='drop')drop();
    else if(mode==='timing')lockCell();
    else if(mode==='over')retry();
  }
});
document.addEventListener('visibilitychange',()=>{
  if(document.hidden){gsap.globalTimeline.pause();audio?.suspend()}
  else{gsap.globalTimeline.resume();audio?.resume()}
});
start();
gsap.ticker.add((_,ms)=>{
  if(document.hidden)return;
  const dt=ms/1000;
  advanceClock(dt);update(dt);draw(dt);
});


