// PROTOTYPE - NOT FOR PRODUCTION
'use strict';
// Round boundaries are represented by a count of nines, never a floating-point 100.
let scene, state, best = 0, transition;
const mouse = { x:-1, y:-1 };
const near = (x,y,r) => Math.hypot(mouse.x-x,mouse.y-y) <= r;
const inside = (x,y,w,h) => mouse.x>=x && mouse.x<=x+w && mouse.y>=y && mouse.y<=y+h;
const clamp = x => Math.min(1,Math.max(0,x));
const smooth = x => x*x*(3-2*x);
const labels = ['공사장','운동회','자동화 공장'];
const tasks = ['인부를 점선 칸으로 옮기세요','초록 구간에서 클릭해 당기세요','크기에 맞춰 기어를 끌어 놓으세요'];
const endX = 1072, barY = 637;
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
function gearLine() {
  const sizes=state.score===2?[80,48,64]:shuffle([48,64,80]);
  let x=384, previous=0;
  return [64,...sizes,64].map((r,i)=>{
    if(i) x+=previous+r;
    previous=r;
    return {x,y:306,r,live:i===0,filled:i===0||i===4};
  });
}
function beginRound() {
  const s=state;
  const k=s.score<3?s.score:(s.kind+1+Math.floor(rng()*2))%3;
  const speed=Math.min(tune.maxSpeed,1+Math.max(0,s.score-2)*tune.ramp);
  Object.assign(s,{t:0,kind:k,speed,phase:'work',drag:null,fx:[],progress:0,
    left:[tune.siteTime,tune.tugTime,tune.millTime][k]/speed,
    hover:0, flash:0, success:false, pulls:0, lastSweep:-1, rotation:0});
  s.limit=s.left;
  s.rows=[0,1,2].map(i=>({x:472,y:301+95*i,worker:-1,count:0,elapsed:0}));
  s.workers=[0,1,2].map(i=>({x:132+i*103,y:490,placed:false}));
  s.gears=gearLine();
  s.parts=shuffle([48,64,80]).map((r,i)=>({x:431+209*i,y:497,r,placed:false}));
  scene='play';
}
function burst(x,y,color) {
  for(let i=0;i<(reduced?2:10);i++){
    const angle=i*2.4;
    state.fx.push({x,y,vx:Math.cos(angle)*95,vy:Math.sin(angle)*80-60,life:0.42,color});
  }
}
function complete() {
  const s=state;
  s.phase='edge'; s.progress=1; s.score++; s.age=0; s.hover=0;
  s.drag=null;
  if(s.score>best) {
    best=s.score;
    try { localStorage.setItem('last-ten.best',String(best)); } catch {}
  }
  burst(endX,barY,GREEN);
  tone(660,.27,'sine');tone(990,.45,'sine');
}
function zoom() {
  // Freeze the outgoing world and unfold the next one inside the stalled tip.
  const frame=document.createElement('canvas');
  frame.width=canvas.width; frame.height=canvas.height;
  frame.getContext('2d').drawImage(canvas,0,0);
  const intro=scene==='title';
  transition={frame,x:intro?952:endX,y:intro?360:barY};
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
    burst(640,242,GREEN);tone(300+80*s.pulls,.22,'triangle');
    if(s.pulls>=tune.pulls) complete();
  } else tone(115,.16,'triangle');
}
function itemAt(){
  const s=state;
  if(s.kind===0) return s.workers.find(w=>!w.placed && inside(w.x-51,w.y-74,102,137));
  if(s.kind===2) return s.parts.find(g=>!g.placed && near(g.x,g.y,g.r+16));
}
function target() {
  return state.kind===0?state.rows.find(a=>a.worker<0 && inside(402,a.y-47,704,94)):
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
    for(let i=1;i<s.gears.length;i++) s.gears[i].live=s.gears[i].filled && s.gears[i-1].live;
    s.progress=s.parts.filter(g=>g.placed).length/3;
  }
  burst(dest.x,dest.y,GOLD);tone(460,.16,'triangle');
  if(s.kind===2 && s.gears[4].live) complete();
}
function update(dt) {
  const s=state;
  if(scene==='pause'||scene==='over')return;
  if(s.phase==='zoom'){
    s.age+=dt;
    if(s.age>=tune.zoom){s.phase='work';transition=null;}
    return;
  }
  s.t+=dt;
  if(scene!=='play')return;
  s.rotation+=dt*s.speed;
  s.flash=Math.max(0,s.flash-dt);
  s.fx=s.fx.filter(p=>{
    p.x+=p.vx*dt;p.y+=p.vy*dt;p.vy+=340*dt;p.life-=dt;return p.life>0;
  });
  if(s.phase==='edge') {
    s.age+=dt;
    s.hover=near(endX,barY,77)&&s.age>.42?s.hover+dt:0;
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
        burst(494+96*a.count,a.y,GREEN);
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
    if(inside(238,302,804,136)){
      if(s.t<tune.loading)s.t=tune.loading;
      else zoom();
    }
    return;
  }
  if(scene==='over'||scene==='pause'){
    if(inside(495,422,290,70)){
      if(scene==='over'){const savedSeed=seed;reset();seed=savedSeed;beginRound();}
      else scene='play';
    }
    return;
  }
  if(scene!=='play')return;
  if(near(1141,57,29)){setMuted(!muted);return;}
  if(near(1210,57,29)){pause();return;}
  if(s.phase==='edge'){
    if(near(endX,barY,90))zoom();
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
function cursor() {
  if(state.phase==='zoom')return 'default';
  if(scene==='title')return inside(238,302,804,136)?'pointer':'default';
  if(scene!=='play')return inside(495,422,290,70)?'pointer':'default';
  if(state.drag)return 'grabbing';
  if(near(1141,57,29)||near(1210,57,29))return 'pointer';
  if(state.phase==='edge')return near(endX,barY,90)?'zoom-in':'default';
  return state.kind===1?'pointer':itemAt()?'grab':'default';
}
function render() {
  canvas.style.cursor=cursor();
  const s=state, intro=scene==='title';
  if(scene==='figures'){figures();return;}
  ctx.save();
  if(s.phase==='zoom'){
    const f=smooth(clamp(s.age/tune.zoom));
    const {frame,x,y}=transition;
    const scale=reduced?1:Math.pow(12,f);
    const cx=reduced?x:x+(640-x)*f,cy=reduced?y:y+(360-y)*f;
    clear(PAPER);
    ctx.drawImage(frame,cx-x*scale,cy-y*scale,W*scale,H*scale);
    const reveal=smooth(clamp((f-.18)/.82));
    if(reduced)ctx.globalAlpha=reveal;
    else {
      ctx.translate(cx,cy);
      ctx.beginPath();ctx.arc(0,0,760*reveal,0,TAU);ctx.clip();
      const shrink=.32+.68*reveal;
      ctx.scale(shrink,shrink);ctx.translate(-640,-360);
    }
  }
  if(intro) loading();
  else {
    clear(PAPER);
    [construction,stadium,factory][s.kind]();
    hud();
    for(const p of s.fx)box(p.x,p.y,5,5,p.color,1);
    if(s.drag){
      if(s.kind===0) person(mouse.x,mouse.y+44,1.03,'worker',.8);
      else gear(mouse.x,mouse.y,s.drag.r,0,GOLD);
    }
    if(scene==='pause'||scene==='over')overlay();
  }
  ctx.restore();
}
