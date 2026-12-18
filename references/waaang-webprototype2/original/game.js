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
let audio,muted=false,beat=0,nextBeat=0;
let round=0,bpm=96,rate=1;
let time=0,mode='load',stage=0,elapsed=0,limit=0;
const hints=['90%에서 클릭','초록색 밧줄을 잡고 오른쪽으로 당기세요','점선에 정렬되면 클릭','누른 전구와 양옆이 반전됩니다. 모두 켜세요'];
const initial={fill:0,depth:0,open:0,vertical:0,detail:0,separation:0,dive:0,loss:0,impact:0};
const fx={...initial};
let destination=1;
const kicks=Array.from({length:7},()=>({v:0}));
function state(name){
  mode=name;
  canvas.style.cursor='default';
  canvas.dataset.state=name;
}
function note(freq,len=.12,volume=.06,end=freq,delay=0,type='sine'){
  if(!audio||muted)return;
  const t=audio.currentTime+delay,o=audio.createOscillator(),g=audio.createGain();
  o.type=type;o.frequency.setValueAtTime(freq,t);o.frequency.exponentialRampToValueAtTime(end,t+len);
  g.gain.setValueAtTime(0,t);g.gain.linearRampToValueAtTime(volume,t+.006);
  g.gain.exponentialRampToValueAtTime(.0001,t+len);
  o.connect(g).connect(audio.destination);o.start(t);o.stop(t+len+.01);
}
function music(){
  if(time<nextBeat)return;
  nextBeat=time+30/bpm;
  if(beat%2===0)note(154,.23,.1,43);
  note([220,330,440,330,261.63,392,523.25,392][beat++%8],.21,.035,undefined,0,'triangle');
}


function start(){
  gsap.killTweensOf([fx,...kicks]);
  Object.assign(fx,initial);
  kicks.forEach(k=>k.v=0);
  stage=round=beat=nextBeat=elapsed=limit=time=0;
  bpm=96;rate=1;drag=null;hover=-1;sparks=[];
  canvas.dataset.round=0;
  canvas.dataset.bpm=bpm;
  canvas.setAttribute('aria-label',hints[0]);
  state('load');
  gsap.to(fx,{fill:.9,duration:2.4,ease:'power1.inOut',onComplete:()=>state('ready')});
}
function enter(){
  state('enter');note(85,.75,.18,644);
  diveInto(1,gsap.timeline().to(fx,{depth:1,duration:.5,ease:'power2.out'}));
}

// Only the visible interval changes. The right cap always marks the same endpoint.
function diveInto(n,tl){
  destination=n;
  tl.call(()=>note(120,.95/rate,.11,1240))
    .to(fx,{dive:1,duration:1.42/rate,ease:'power2.inOut'})
    .call(()=>{
      Object.assign(fx,{vertical:n===2?1:0,open:1,depth:0,dive:0,fill:n===1?.16:0});
      begin(n);
    });
}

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
  c.save();
  c.translate(0,43*u*v);
  c.rotate(-Math.PI/2*v-d*.18);
  c.transform(1+.12*d,0,.24*d,1+.08*d,0,0);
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

  // As the camera follows the filled edge, minor divisions become major ones.
  if(opened>0){
    c.save();
    c.globalAlpha*=opened;
    const base=-top+5;
    const spacing=inside*(1+9*p)/10;
    function divisions(step,alpha,size){
      if(alpha<=0)return;
      c.save();c.globalAlpha*=alpha;
      for(let x=end-inset;x>=left;x-=step)
        line(x,base,x,base+size,green,1.8);
      c.restore();
    }
    divisions(spacing,1-p,12);
    divisions(spacing/10,p,12);
    if(p>0){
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
  if(count<3)return count+1;
  return 1+(current+(Math.random()<.5?0:1))%3;
}
function begin(n){
  stage=n;state('opening');elapsed=0;
  bpm=96+20*Math.log2(round+1);
  rate=bpm/96;
  canvas.dataset.round=round+1;
  canvas.dataset.bpm=bpm.toFixed(2);
  limit=[0,6,0,17][n]/Math.sqrt(rate);
  drag=null;pull=.16;placed=0;phase=0;fall=0;block=-2;aligned=false;
  bulbs=Array(7).fill(1);
  // Construct every puzzle by applying reversible moves to the solved row.
  const switches=round<3?[0,2,3,6]:[0,1,2,3,4,5,6].filter(()=>Math.random()<.55);
  if(switches.length<3)switches.splice(0,switches.length,1,3,5);
  switches.forEach(toggle);
  canvas.setAttribute('aria-label',hints[n]);
  fx.separation=0;
  gsap.killTweensOf(cord);
  Object.assign(cord,{stretch:0,y:0});
  gsap.to(fx,{detail:1,duration:.52/rate,ease:'power2.out',
    onComplete:()=>state(['','pull','drop','lights'][n])});
}
function finish(){
  state('change');drag=null;
  const next=nextStage(stage,++round);
  [440,660,880,1320].forEach((f,i)=>note(f,.36,.06,f,i*.08/rate));
  const tl=gsap.timeline();
  if(stage===1){
    burst(edge(),0,22);
    note(1850,.11,.17,66,0,'triangle');
    note(175,.19,.14,38);
    // Separate the cord at its root. Keep the entire flight in view before zooming.
    const flight=Math.max(.67,.88/rate);
    tl.to(fx,{separation:1,duration:flight,ease:'none'})
      .to(fx,{fill:.85,duration:.09,ease:'power3.out'},0)
      .to(fx,{fill:.9,duration:.46,ease:'elastic.out(1,.5)'},.09)
      .to(fx,{detail:0,duration:.22,ease:'power2.in'},flight-.15);
  }else{
    tl.to(fx,{detail:0,duration:.42/rate,ease:'power2.inOut',
      onStart:()=>{fx.fill=.9}},.38/rate);
  }
  diveInto(next,tl);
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
    const t=i/36;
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
    for(const [a,b] of p.cells)tile(x+a*40,y+b*40,'active');
  }
  c.restore();
}
function toggle(i){
  for(let k=Math.max(0,i-1);k<=Math.min(6,i+1);k++)bulbs[k]^=1;
}
function lamps(){
  bulbs.forEach((on,i)=>{
    const x=-342+i*102;
    c.save();c.translate(x,0);
    rect(-49,-37,98,74,4,on?green:'#062815');
    const selected=i===hover;
    if(selected)rect(-46,-34,92,68,4,on?'black':green,4);
    const lift=clamp(fx.detail*1.6-i*.1);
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
  if(stage&&!['lost','over','retry'].includes(mode))music();
  if(['pull','lights','drop','fall'].includes(mode)){
    elapsed+=dt;
    if(limit&&elapsed>=limit)return fail();
  }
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
  track();
  c.globalAlpha*=fx.detail;
  if(fx.detail>0){
    if(stage===1)rope();
    if(stage===2)board();
    if(stage===3)lamps();
    if(limit){
      const left=clamp(1-elapsed/limit);
      const y=stage===1?-102:108;
      line(-150,y,150,y,'#09371d',4);
      line(-150,y,-150+300*left,y,green,4);
    }
  }
  c.restore();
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
    if(!audio&&window.AudioContext)audio=new AudioContext();
    audio?.resume();enter();
  }else if(mode==='pull'){
    if(!nearCord(x,y))return;
    gsap.killTweensOf(cord);
    drag={id:e.pointerId,x,y,pull,stretch:cord.stretch,offset:cord.y};
    canvas.setPointerCapture(e.pointerId);
    canvas.style.cursor='grabbing';
    note(270);
  }else if(mode==='drop')drop();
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
  if(e.repeat||e.target.tagName==='BUTTON')return;
  if(e.code==='KeyM'){muted=!muted;note(660)}
  if(e.code==='Space'||e.code==='Enter'){
    if(mode==='ready')canvas.onpointerdown({isPrimary:true,button:0});
    else if(mode==='drop')drop();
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
  time+=dt;update(dt);draw(dt);
});


