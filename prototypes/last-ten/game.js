// PROTOTYPE - NOT FOR PRODUCTION
'use strict';
// Round boundaries are represented by a count of nines, never a floating-point 100.
let scene, state, best = 0, preview, camera;
const mouse = { x:-1, y:-1 };
const near = (x,y,r) => Math.hypot(mouse.x-x,mouse.y-y) <= r;
const inside = (x,y,w,h) => mouse.x>=x && mouse.x<=x+w && mouse.y>=y && mouse.y<=y+h;
const clamp = x => Math.min(1,Math.max(0,x));
const smooth = x => x*x*(3-2*x);
// The same right cap stays in frame. Each new view divides its remaining length by ten.
const cap=1180, seam=360, barY=360, barHeight=360;
const endX=cap-(cap-seam)/10, brick=(endX-seam)/6;
const atTip=()=>inside(endX-43,barY-barHeight/2,cap-endX+56,barHeight);
const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
try { best=Number(localStorage.getItem('last-ten.best')) || 0; } catch {}
function percent(depth,part=0) {
  if(depth>10) return '99.9…  (9 × '+(depth+1)+')%';
  const tail='9'.repeat(depth)+(part>0?Math.floor(Math.min(89,part*90)).toString().padStart(2,'0'):'');
  const digits=('9'+tail).padEnd(2,'0');
  return digits.slice(0,2)+(digits.length>2?'.'+digits.slice(2):'')+'%';
}
function reset() {
  seed = Number(params.get('seed')) || CONFIG.seed;
  preview=null;
  state = {t:0, score:0, kind:-1, phase:'load', progress:0, pointer:mouse, drag:null, gained:'', fx:[]};
}
function shuffle(list){
  for(let i=list.length-1;i>0;i--){
    const j=Math.floor(rng()*(i+1));
    [list[i],list[j]]=[list[j],list[i]];
  }
  return list;
}
// Each axle separation equals the two pitch radii. The motor and output never move.
function gearLine(score) {
  const sizes=score===2?[80,48,64]:shuffle([48,64,80]);
  let x=492, previous=0;
  return [64,...sizes,64].map((r,i)=>{
    if(i) x+=previous+r;
    previous=r;
    return {x,y:278,r,live:i===0,filled:i===0||i===4};
  });
}
function planRound(last) {
  const s={score:last.score,kind:last.kind,pointer:mouse,gained:''};
  const k=s.score<3?s.score:(s.kind+1+Math.floor(rng()*2))%3;
  const speed=Math.min(tune.maxSpeed,1+Math.max(0,s.score-2)*tune.ramp);
  Object.assign(s,{t:0,kind:k,speed,phase:'work',drag:null,fx:[],progress:0,
    left:[tune.siteTime,tune.tugTime,tune.millTime][k]/speed,
    hover:0, flash:0, success:false, pulls:0, lastSweep:-1, rotation:0});
  s.limit=s.left;
  s.shown=0;
  s.rows=[0,1,2].map(i=>({x:seam+brick/2,y:240+120*i,worker:-1,count:0,elapsed:0}));
  s.workers=[0,1,2].map(i=>({x:94+i*103,y:360,placed:false}));
  s.gears=gearLine(s.score);
  s.parts=shuffle([48,64,80]).map((r,i)=>({x:517+225*i,y:451,r,placed:false}));
  return s;
}
function beginRound(){
  state=preview||planRound(state);
  preview=null;
  scene='play';
}
function burst(x,y) {
  if(reduced)return;
  for(let i=0;i<6;i++)state.fx.push({x,y,angle:Math.PI*i/3,life:.25});
}
function complete() {
  const s=state;
  s.phase='edge'; s.progress=1; s.score++; s.age=0; s.hover=0;
  s.drag=null;
  if(s.score>best) {
    best=s.score;
    try { localStorage.setItem('last-ten.best',String(best)); } catch {}
  }
  preview=planRound(s);
  burst(endX,barY);
  tone(660,.27,'sine');tone(990,.45,'sine');
}
function zoom() {
  camera=scene==='title'?null:state;
  beginRound();
  state.phase='zoom'; state.age=0;
  tone(330,.32,'sine');
}
function sweepIndex(){return state.t*state.speed/tune.sweep;}
function needle() {return 1-Math.abs(sweepIndex()%2-1);}
function onBeat(){return Math.abs(needle()-.5)<=tune.goodZone/2;}
function pull() {
  const s=state, beat=Math.floor(sweepIndex());
  if(beat===s.lastSweep)return;
  s.lastSweep=beat; s.flash=.33; s.success=onBeat();
  if(s.success) {
    s.pulls++;
    s.progress=s.pulls/tune.pulls;
    burst(750,257);tone(300+80*s.pulls,.22,'triangle');
    if(s.pulls>=tune.pulls) complete();
  } else tone(115,.16,'triangle');
}
function itemAt(){
  const s=state;
  if(s.kind===0) return s.workers.find(w=>!w.placed && inside(w.x-51,w.y-74,102,137));
  if(s.kind===2) return s.parts.find(g=>!g.placed && near(g.x,g.y,g.r+16));
}
function target() {
  return state.kind===0?state.rows.find(a=>a.worker<0 && inside(seam-15,a.y-60,cap-seam+15,120)):
    state.gears.find(g=>!g.filled && near(g.x,g.y,tune.snapRadius));
}
function drop() {
  const s=state, obj=s.drag, dest=target();
  s.drag=null;
  if(!dest || (s.kind===2 && dest.r!==obj.r)){
    tone(124,.15,'triangle');s.flash=.42;return;
  }
  obj.placed=true;
  if(s.kind===0) {
    dest.worker=s.workers.indexOf(obj);
    dest.elapsed=0;
  } else {
    dest.filled=true;
    dest.placedAt=s.t;
    for(let i=1;i<s.gears.length;i++) s.gears[i].live=s.gears[i].filled && s.gears[i-1].live;
    s.progress=s.parts.filter(g=>g.placed).length/3;
  }
  burst(dest.x,dest.y);tone(460,.16,'triangle');
  if(s.kind===2 && s.gears[4].live) complete();
}
function update(dt) {
  const s=state;
  if(scene==='pause'||scene==='over')return;
  if(s.phase==='zoom'){
    s.age+=dt;
    if(s.age>=tune.zoom){s.phase='work';camera=null;}
    return;
  }
  s.t+=dt;
  if(scene==='title' && s.t>=tune.loading && !preview)preview=planRound(s);
  if(scene!=='play')return;
  s.rotation+=dt*s.speed;
  s.shown=reduced?s.progress:s.shown+(s.progress-s.shown)*(1-Math.exp(-dt*19));
  s.flash=Math.max(0,s.flash-dt);
  s.fx=s.fx.filter(p=>{
    p.life-=dt;return p.life>0;
  });
  if(s.phase==='edge') {
    s.age+=dt;
    s.hover=atTip()&&s.age>.55?s.hover+dt:0;
    if(s.hover>=tune.dwell)zoom();
    return;
  }
  if(s.kind===0){
    for(const a of s.rows){
      if(a.worker<0||a.count===6)continue;
      a.elapsed+=dt*s.speed;
      if(a.elapsed>=tune.brickTime){
        a.elapsed-=tune.brickTime;
        a.count++;
        burst(seam+brick*a.count,a.y);
        tone(155+15*a.count,.09,'triangle',.2);
      }
    }
    s.progress=s.rows.reduce((sum,row)=>sum+row.count,0)/18;
    if(s.progress===1){complete();return;}
    // Do not penalize the player for waiting on the final brick animation.
    if(s.workers.every(w=>w.placed))return;
  }
  s.left=Math.max(0,s.left-dt);
  if(s.left===0){
    s.drag=null;scene='over';s.gained=percent(s.score,s.progress);
    tone(93,.63,'triangle');
  }
}
function locate(e) {
  const b=canvas.getBoundingClientRect();
  mouse.x=(e.clientX-b.left)*W/b.width;mouse.y=(e.clientY-b.top)*H/b.height;
}
function pause(){
  state.drag=null;scene='pause';
}
canvas.addEventListener('pointermove',locate);
canvas.addEventListener('pointerleave',()=>{mouse.x=mouse.y=-1;});
canvas.addEventListener('pointerdown',e=>{
  if(e.button!==0||!e.isPrimary)return;
  locate(e);
  if(window.AudioContext||window.webkitAudioContext||window.GAME_AUDIO)startAudio();
  const s=state;
  if(s.phase==='zoom')return;
  if(scene==='title'){
    if(inside(238,302,804,145)){
      if(s.t<tune.loading)s.t=tune.loading;
      else zoom();
    }
    return;
  }
  if(scene==='over'||scene==='pause'){
    if(near(640,457,59)){
      if(scene==='over'){const savedSeed=seed;reset();seed=savedSeed;scene='title';state.t=tune.loading;zoom();}
      else scene='play';
    }
    return;
  }
  if(scene!=='play')return;
  if(near(1141,57,29)){setMuted(!muted);return;}
  if(near(1210,57,29)){pause();return;}
  if(s.phase==='edge'){
    if(atTip()&&s.age>.38)zoom();
    return;
  }
  if(s.kind===1){pull();return;}
  const item=itemAt();
  if(s.drag && !item){drop();return;}
  if(item){
    if(canvas.hasPointerCapture(e.pointerId)||e.isTrusted)canvas.setPointerCapture(e.pointerId);
    s.drag=s.drag===item?null:item;
    s.flash=0;
    tone(300,.085,'triangle');
  }
});
canvas.addEventListener('pointerup',e=>{
  if(e.isPrimary && state.drag){
    locate(e);
    // A short click picks up the piece for players who can't hold during a drag.
    if(itemAt()!==state.drag)drop();
  }
});
canvas.addEventListener('pointercancel',()=>{state.drag=null;});
addEventListener('blur',()=>{if(scene==='play' && state.phase==='work')pause();});
function render() {
  clear(BLACK);
  if(scene==='figures'){figures();return;}
  if(scene==='pause'||scene==='over'){overlay();return;}
  drawBar(state);
}
