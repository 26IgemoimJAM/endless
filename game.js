'use strict';
const $ = s => document.querySelector(s);
const canvas = $('canvas'), c = canvas.getContext('2d');
const stageLabel=$('#stage-label');
let menuOpen=false,stageAnimation=null;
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
  if(menuOpen)draw(0);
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
let time=0,mode='load',stage='ready',elapsed=0,limit=0;
// The first five games keep their state in this file; setup() resets it.
const boardStages=[
  {id:'pull',name:'줄 당기기',limit:6,fill:.16,foldAt:.72,timerY:-102,anchor:[-132,0,72],
    draw:()=>rope(),hint:'초록색 밧줄을 잡고 오른쪽으로 당기세요'},
  {id:'drop',name:'블록 쌓기',limit:0,upright:true,draw:()=>board(),
    anchor(){const u=unit/scale;return [-216*u,-110*u,94*u]},hint:'점선에 정렬되면 클릭'},
  {id:'lights',name:'전구 켜기',limit:17,timerY:237,anchor:[-36,141,76],
    setup:()=>prepareLamps(),draw:()=>lamps(),hint:'누른 전구와 양옆이 반전됩니다. 모두 켜세요'},
  {id:'arrows',name:'화살표 따라 누르기',limit:10,anchor:()=>[cellX(0),-88,84],
    setup:()=>prepareRow(true),draw:()=>drawRow(),hint:'왼쪽부터 순서대로 방향키나 화면 아래 화살표를 누르세요'},
  {id:'timing',name:'타이밍 맞추기',limit:16,timerY:264,anchor:()=>[cellX(0),-travel,64],
    setup:()=>prepareRow(false),draw:()=>drawRow(),hint:'움직이는 칸이 점선과 겹치면 클릭하거나 스페이스를 누르세요'}
];
// Look games up by id. stage-order.js decides when each one is played.
const stages=Object.fromEntries([
  {id:'ready',name:'게임 선택',hint:'90%에서 클릭'},
  ...boardStages,...extraStages,runnerStage,towerStage
].map(game=>[game.id,game]));
for(const id of stageIds())if(!stages[id])throw new Error('Unknown game in stage-order.js: '+id);
let mini=null;
const playing=()=>stage!=='ready'&&mode===stage;
const miniActive=()=>mini&&playing();
const initial={fill:0,depth:0,open:0,vertical:0,detail:0,separation:0,dive:0,loss:0,impact:0};
const fx={...initial};
let destination=firstStage();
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
// Longer bridges repeat the rise in the middle and keep the same cadence.
const rise=[784,880,988,1174.66];
const phraseFor=beats=>beats===4?flourish:[...flourish.slice(0,6),
  ...Array.from({length:2*beats-8},(_,i)=>rise[i%4]),880,1320];
function music(){
  const now=time, half=30/bpm;
  for(;epoch+step*half<=now+.06;step++){
    const delay=epoch+step*half-now;
    if(delay<-.04)continue;
    const i=bridge ? step-bridge.first : -1;
    const phrase=bridge?.phrase||flourish;
    if(i>=phrase.length)break;
    const wait=Math.max(0,delay);
    if((i<0?step:i)%2===0)note(154,.23,.1,43,wait);
    const pitch=i<0 ? melody[step%8] : phrase[i];
    note(pitch,i<0 ? .21 : half*1.6,i<0 ? .035 : .055,pitch,wait,'triangle');
    if(i===2)note(110,half*2,.08,880,wait);
    if(i===4)note(880,half*2,.065,165,wait);
    if(i===phrase.length-2)note(220,half*2,.08,220,wait);
  }
}


function start(){
  gsap.killTweensOf([fx,...kicks]);
  Object.assign(fx,initial);
  kicks.forEach(k=>k.v=0);
  stage='ready';
  round=step=elapsed=limit=time=0;
  stageLabel.textContent=stages.ready.name;
  mini=null;
  bpm=96;rate=1;drag=null;hover=-1;sparks=[];
  canvas.dataset.round=0;
  canvas.dataset.bpm=bpm;
  canvas.setAttribute('aria-label',stages.ready.hint);
  state('load');
  gsap.to(fx,{fill:.9,duration:2.4,ease:'power1.inOut',onComplete:()=>state('ready')});
}
function enter(){
  state('enter');note(85,.75,.18,644);
  destination=firstStage();
  stageAnimation=gsap.timeline().to(fx,{depth:1,duration:.5,ease:'power2.out'})
    .call(()=>note(120,.95,.11,1240))
    .to(fx,{dive:1,duration:1.42,ease:'power2.inOut'})
    .call(()=>{
      prepare(destination);
      epoch=time+.025;
      gsap.to(fx,{detail:1,duration:.52,ease:'power2.out',onComplete:playStage});
    });
}

// Fixed phase offsets keep the speed lines continuous across frames and pauses.
function zoomTrails(x,reach,phase,power){
  c.save();
  c.translate(x,0);
  const alpha=c.globalAlpha*power;
  for(let i=0;i<56;i++){
    const angle=i*2.39996;
    const dx=Math.cos(angle),dy=Math.sin(angle);
    const t=(phase*1.65+i*.75488)%1;
    const r=76+(reach*.58)*t*t;
    const tail=r-(18+108*t*t)*(i%3===0?1:.48);
    c.globalAlpha=alpha*4*t*(1-t)*(i%3===0 ? .52 : .28);
    line(dx*tail,dy*tail,dx*r,dy*r,i%3===0?mint:green,1+t*2);
  }
  c.restore();
}

function track(){
  const turn=bridge?.stands?clamp((bridge.at-2)/(bridge.enter.at-2)):0;
  const roll=turn*turn*(3-2*turn);
  const p=fx.dive, u=unit/scale;
  const mix=(a,b)=>a+(b-a)*p;
  const v=mix(fx.vertical,stages[destination].upright?1:0);
  const opened=mix(fx.open,1);
  const d=fx.depth*(1-p);
  const length=(642+158*opened)*(1-v)+410*u*v;
  const height=(48+36*opened)*(1-v)+170*u*v;
  const radius=((4+38*opened)*(1-v)+12*u*v)*(1-roll);
  const inset=7-2*opened;
  const inside=length-2*inset;
  const end=length/2, top=-height/2;
  const remaining=mix(1-fx.fill,1-initialFill(destination));
  const boundary=end-inset-inside*remaining;

  // Extend the already loaded portion out of view instead of drawing another bar.
  const reach=Math.hypot(w,h)/scale+length;
  const shown=length+Math.min(reach,fx.open*reach+inside*9*p);
  const left=end-shown;
  const phase=bridge?clamp((bridge.at-1)/2):0;
  const emphasis=phase>0&&phase<1?Math.sin(Math.PI*phase)*(1-roll):0;
  const push=emphasis*emphasis;
  const thickness=1-.4*emphasis+.88*push;
  c.save();
  c.translate(0,43*u*v);
  c.rotate(-Math.PI/2*(v+roll)-d*.18);
  c.transform(1+.12*d,0,.24*d,1+.08*d,0,0);
  if(push||roll){
    // Follow the last division into the gap, keeping the rounded cap in shot.
    // At the handoff both the cap and the green edge match the road projection.
    const zoom=mixAt(1+.52*push*(1-p**4)**3,(standingBar.front-standingBar.top)/(end-boundary),roll);
    const pan=mixAt(end-length*.14*push*(1-p),-standingBar.top,roll)-end*zoom;
    zoomTrails((boundary*zoom+pan)*.7,reach-length,phase,push);
    c.translate(pan,0);
    c.scale(zoom,1);
    // Successive outlines move past the camera on the two middle beats.
    const outlineAlpha=c.globalAlpha;
    c.save();
    for(let i=0;i<3;i++){
      const t=clamp((phase-.13*i)/.72);
      if(!t||t===1)continue;
      const spread=12*t+164*t*t;
      c.globalAlpha=outlineAlpha*emphasis*(1-t)*.56;
      const half=height*thickness/2+spread;
      rect(left,-half,shown+spread,2*half,radius+spread,i===1?mint:green,1+2*t);
    }
    c.restore();
  }
  c.save();
  c.scale(1,thickness);
  if(d>0){
    for(let i=Math.ceil(36*d);i>0;i--)
      rect(left+i*.58,top+i,shown,height,radius,'#00873a');
  }
  rect(left,top,shown,height,radius,'black');
  if(emphasis){
    c.shadowColor=green;
    c.shadowBlur=10*emphasis*scale;
  }
  rect(left,top,shown,height,radius,green,3+emphasis);
  c.shadowBlur=0;
  const fillWidth=boundary-left-inset;
  if(fillWidth>0){
    const r=Math.max(0,radius-inset);
    rect(left+inset,top+inset,fillWidth,height-2*inset,[r,0,0,r],green);
    if(emphasis){
      c.globalAlpha*=emphasis;
      const shine=c.createLinearGradient(boundary-112,0,boundary,0);
      shine.addColorStop(0,'#a1ffc000');
      shine.addColorStop(1,paper);
      c.fillStyle=shine;
      c.fillRect(boundary-112,top+inset,112,height-2*inset);
      line(boundary,top+inset,boundary,-top-inset,mint,5);
    }
  }

  c.restore();
  // As the camera follows the filled edge, minor divisions become major ones.
  if(opened>0){
    c.save();
    c.globalAlpha*=opened*(1-roll);
    const base=-top*thickness+5;
    const spacing=inside*(1+9*p)/10;
    function divisions(step,alpha,size){
      if(alpha<=0)return;
      c.save();c.globalAlpha*=alpha;
      for(let x=end-inset;x>=left;x-=step)
        line(x,base,x,base+size*(1+emphasis*Math.sin(x*.05+7*p)),green,1.8);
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
// Both halves of the leap use the same four-beat clock as the bar.
function anchorOf(game){
  return typeof game.anchor==='function'?game.anchor():game.anchor;
}
const landing=()=>anchorOf(stages[destination]);
function flightPoint(t){
  const {x,y}=bridge.from;
  const a=clamp((t-.32)/1.68), b=clamp(t-2);
  if(t<2)return [x*(1-a),y*(1-a)+128*a-480*a*(1-a)];
  const [dx,dy]=landing();
  return [dx*b,128*(1-b)+dy*b-380*b*(1-b)];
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
  const vertical=fx.vertical+(Number(!!stages[destination].upright)-fx.vertical)*fx.dive;
  const above=h/scale>1200;
  const shift=vertical**3,side=above?0:shift;
  const boardEdge=115*unit/scale;
  const available=850+(465-boardEdge-850)*side;
  const size=Math.min(3.38,available/width);
  const x=side*(boardEdge+465)/2;
  const lift=above?shift*(240*unit/scale+35*size-132):0;
  const focus=Math.sin(Math.PI*clamp((t-1)/2))**2;
  const y=-132+96*(1-enter)-lift-85*leave-47*focus;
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
  if(t<.32||t>=3.4)return;
  // Land when the road reaches full depth, just before the runner takes over.
  const flightTime=u=>bridge.course&&u>2?2+(u-2)/(landAt-2):u;
  const [x,y]=flightPoint(flightTime(t)),[dx,,targetHeight]=landing();
  const tail=Math.min(.43,t-.32,3.4-t);
  const hit=clamp(t-2);
  ripple(0,128,hit,184);
  ripple(0,128,clamp((hit-.12)*1.35),110);
  flashLines(x,y,clamp((flightTime(t)-3)*2.8),92,mint);
  c.save();
  for(let i=4;i>=0;i--){
    const u=flightTime(t-tail*i/4),[px,py]=flightPoint(u);
    if(i&&tail<.05)continue;
    const dir=u<2?Math.sign(-bridge.from.x)||1:Math.sign(dx)||1;
    const size=mixAt(mixAt(bridge.from.h,134,easeOut((u-.32)/1.68)),targetHeight,clamp(u-2)**2);
    c.globalAlpha=clamp((3.4-t)/.16)*(i?.26/i:1);
    const leap=Math.sin(Math.PI*clamp((u-.32)/1.68))+Math.sin(Math.PI*clamp(u-2));
    // Keep the stride open in the air, even at the widest part of the squash.
    pictogram(px,py+size*.5,size,{dir,run:1,phase:.64*Math.sin((u-2)*5.5),jump:leap,
      stretch:bridgeStretch(u),color:i?green:paper,outline:i?0:4});
  }
  c.restore();
}

// All stages share a track. Each one starts inside the previous 10% gap.
const initialFill=id=>stages[id].fill||0;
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

function prepareLamps(){
  lampTarget=3;lampStart=-36;lampTime=-1;
  bulbs=Array(cells).fill(1);
  // Construct every puzzle by applying reversible moves to the solved row.
  const switches=round<3?[0,2,3,6]:[0,1,2,3,4,5,6].filter(()=>Math.random()<.55);
  if(switches.length<3)switches.splice(0,switches.length,1,3,5);
  switches.forEach(toggle);
}
function prepare(id,prepared){
  const game=stages[id];
  stage=id;state('opening');elapsed=0;
  heroSpot=null;
  stageLabel.textContent=game.name;
  clearControls();
  Object.assign(fx,{vertical:game.upright?1:0,open:1,depth:0,dive:0,fill:initialFill(id),
    separation:0,detail:0,impact:0});
  mini=prepared||game.create?.()||null;
  drag=null;pull=.16;placed=0;phase=0;fall=0;block=-2;aligned=false;
  game.setup?.();
  gsap.killTweensOf([cord,...kicks]);
  kicks.forEach(k=>k.v=0);
  Object.assign(cord,{stretch:0,y:0,gripTime:-1});
}
function playStage(){
  bpm=96+20*Math.log2(round+1);
  rate=bpm/96;
  canvas.dataset.round=round+1;
  canvas.dataset.bpm=bpm.toFixed(2);
  const game=stages[stage];
  limit=game.limit/Math.sqrt(rate);
  canvas.setAttribute('aria-label',game.hint);
  state(game.id);
  if(mini?.cursor)canvas.style.cursor=mini.cursor;
}
function selectStage(id){
  // A menu switch replaces the current attempt, even mid-drop or mid-transition.
  stageAnimation?.kill();
  bridge?.tl.kill();
  bridge=null;
  gsap.killTweensOf([fx,row]);
  Object.assign(fx,initial);
  destination=id;
  hover=-1;sparks=[];limit=0;
  prepare(id);
  enableAudio();
  gsap.to(fx,{detail:1,duration:stages[id].selectSeconds||.32,ease:'power2.out',onComplete(){
    epoch=time;step=0;
    playStage();
  }});
}
function finish(){
  state('change');drag=null;
  clearControls();
  round++;
  destination=nextStage(stage);
  const beat=60/bpm;
  const first=Math.max(step,Math.ceil((time-epoch)*2/beat));
  const start=epoch+first*beat/2;
  const tl=gsap.timeline({paused:true});
  // The plan creates the next course, so the leap can preview it without playing it.
  bridge={tl,start,first,beat,at:0,pressed:time,completed:round,from:heroSpot||{x:316,y:0,h:70},
    ...planTransition(stages[stage],stages[destination])};
  bridge.phrase=phraseFor(bridge.timing.beats);
  // Immediate tactile feedback, then one bar in beat units: fold, fly, land.
  note(440,.18,.06,660);
  if(stage==='pull'){
    burst(edge(),0,22);
    note(1850,.11,.17,66,0,'triangle');
    note(175,.19,.14,38);
    tl.to(fx,{fill:.85,duration:.14,ease:'power3.out'},0)
      .to(fx,{fill:.9,duration:.72,ease:'elastic.out(1,.5)'});
  }else{
    tl.to(fx,{fill:.9,duration:.76,ease:'power2.inOut'},.12);
  }
  const foldAt=stages[stage].foldAt??.26;
  tl.to(fx,{detail:0,duration:1-foldAt,ease:'power2.in'},foldAt)
    .to(fx,{dive:bridge.stands ? .3 : 1,duration:bridge.stands?1:2,ease:'power2.inOut'},1);
}
function advanceBridge(){
  const b=bridge;
  const {beats}=b.timing;
  const clock=clamp((time-b.start)/b.beat,0,beats);
  b.remaining=(beats-clock)*b.beat;
  b.at=b.timing.at(clock);
  if(mode==='change'){
    if(stage==='pull')fx.separation=clamp((time-b.pressed)/(b.start+b.beat-b.pressed));
    b.tl.time(b.at);
    if(b.at>=3){
      b.tl.kill();
      prepare(destination,b.course);
    }
  }
  if(b.at>=3)fx.detail=1-(4-b.at)**3;
  if(b.at>=4){
    epoch=b.start+beats*b.beat;step=0;bridge=null;
    playStage();
  }
}
function fail(){
  state('lost');drag=null;
  clearControls();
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
let hover=-1,lampTarget=3,lampStart=-36,lampTime=-1;
function ripple(x,y,t,r){
  if(t<=0||t>=1)return;
  c.save();
  c.globalAlpha*=1-t;
  c.strokeStyle=green;c.lineWidth=1+4*(1-t);
  c.beginPath();c.arc(x,y,r*(.28+t),0,tau);c.stroke();
  c.restore();
}
// The rope starts at the leading edge of the inset, 790-unit fill.
const cord={stretch:0,y:0,gripTime:-1};
const edge=()=>790*pull-395;
const slack=122, takeUp=20;
function cordPoint(t){
  const bend=1-cord.stretch;
  const wave=-Math.sin(t*tau)*(16+2*Math.sin(time*5))
    +t*4*Math.sin(time*4-3*t);
  return [edge()+t*(slack+takeUp*cord.stretch),cord.y*t+wave*bend];
}
function nearCord(x,y){
  if(Math.abs(x-(edge()+slack+takeUp*cord.stretch+14))<30&&Math.abs(y)<42)return true;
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
  const [handX,handY]=cordPoint(.96);
  const [farX,farY]=cordPoint(.83);
  const hx=handX+21,feet=36;
  const pullBack=cord.stretch;
  const stride=drag?Math.sin(pull*79):0;
  const bend=clamp((handY-1)/2,-6,12);
  const arms=[[10,-38+bend,(hx-handX)/.72,(handY-feet)/.72],
    [27,-58+bend,(hx-farX)/.72,(farY-feet)/.72]];
  if(!snap&&hx<227)chevrons(hx+43,0,0,10,green);
  hero(hx,feet,72,{dir:-1,lean:-4-pullBack*9,crouch:5+bend,
    stretch:-.14*pullBack+.24*rebound((time-cord.gripTime)*2.7),bounce:.69,
    run:Math.abs(stride)*.65,phase:pull*79,arms,outline:4});
}
function tile(x,y,style){
  if(style==='ghost'){
    c.setLineDash([5,4]);rect(x+2,y+2,36,36,5,mint,2);c.setLineDash([]);return;
  }
  rect(x+1,y+1,38,38,5,style==='active'&&!aligned?mint:green);
}
function blockHelper(){
  const next=pieces[placed+1];
  const t=Math.cbrt(fall), arc=4*t*(1-t);
  const dip=beatKick()*3+fx.impact*9,throwing=easeOut(t*3);
  // On the reverse L, the left hand supports the raised row.
  const high=next&&!next.cells.some(([a,b])=>a===0&&b===0)?22*(1-throwing):0;
  const arms=[[-26,-86+dip-high*.63,-19+throwing*43,-116+dip-high],
    [27,-86+dip,19+throwing*27,-116+dip+throwing*24]];
  const cx=-136;
  rect(cx-43,95,86,5,2,green);
  hero(cx,94,94,{arms:next?arms:null,lean:throwing*9,crouch:dip*.4,
    stretch:.23*Math.sin(t*Math.PI)-.19*fx.impact,bounce:.68});
  if(!next)return;
  const cols=1+Math.max(...next.cells.map(([a])=>a));
  const size=22+18*t;
  const x=mixAt(cx-cols*11,-80,t),y=mixAt(-15+dip,-18,t)-78*arc;
  c.save();c.translate(x+cols*size/2,y);c.rotate(-.23*arc);
  for(const [a,b] of next.cells){
    rect((a-cols/2)*size,b*size-size,size-1.7,size-1.7,4,t>.45?mint:green);
  }
  c.restore();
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
  blockHelper();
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
  const bounce=kicks[lampTarget].v;
  const lx=-342+lampTarget*102;
  const pos=lx+(lampStart-lx)*(1-easeOut((time-lampTime)*6));
  const up=11*bounce;
  line(lx,60,lx,85-up,green,3);rect(lx-12,83-up,24,6,3,mint);
  hero(pos,179-up,76,{stretch:.27*rebound((time-lampTime)*2.3),dir:lx>=lampStart?1:-1,
    run:clamp(Math.abs(pos-lx)/45),phase:time*18,
    arms:Math.abs(pos-lx)<20?[[-24,-81,-20,-106],[24,-87,11,-121]]:null});
}
// Seven equal slots fill the first 90% of the visible interval.
const pitch=790*.9/cells, travel=178;
const cellX=i=>-395+(i+.5)*pitch;
const arrowCodes=['ArrowLeft','ArrowUp','ArrowDown','ArrowRight'];
const keyX=i=>(i-1.5)*128;
const keyY=204;
const row={};
function prepareRow(withKeys){
  Object.assign(row,{keys:[],lastKey:-1,pressed:-1,miss:-1,y:-travel,start:0,spawn:-1,hop:-1,from:cellX(0)});
  if(!withKeys)return;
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
function arrowRunnerX(){
  return mixAt(row.from,cellX(Math.min(placed,cells-1)),easeOut((time-row.hop)*rate/.25));
}
function fillCell(){
  if(stage==='arrows')row.from=arrowRunnerX();
  const i=placed++;
  row.hop=time;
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
    const match=i===row.keys[placed],size=match?27+3*beatKick():22;
    rect(x-56,keyY-50,112,108,14,match?'#1d9d4a':'#154026');
    rect(x-56,y-50,112,100,14,down?color:match?'#083e1e':'#031009');
    rect(x-56,y-50,112,100,14,match||down?color:'#21643a',2);
    arrowIcon(i,x,y,size,down?'black':match?paper:'#7ac795');
  });
}
function movingCell(x,miss){
  const y=row.y,ok=inTarget();
  const tint=miss?'#ff806c':ok?green:mint;
  c.save();
  c.translate(x,0);
  const dist=Math.abs(y),heat=1-clamp(dist/100);
  for(const side of [-1,1]){
    for(let i=1;i<=9;i++){
      const yy=side*(48+18*i);
      const close=Math.max(0,1-Math.abs(yy-y)/52);
      for(const dx of [-1,1]){
        const a=dx*55;
        line(a,yy,a+dx*(5+close*11),yy,close>.4?mint:'#155432',2);
      }
    }
    chevrons(0,side*(100+6*beatKick()),-side*Math.PI/2,8,'#2e9350',2);
  }
  c.setLineDash([4,8]);
  for(const side of [-1,1])line(0,side*48,0,side*(travel+38),'#267749',2);
  c.setLineDash([7,5]);
  rect(-47,-34,94,68,6,tint,2.5);
  c.setLineDash([]);
  brackets(0,0,120+15*(1-heat),94+20*(1-heat),ok?paper:green,16);
  if(mode==='timing'){
    const beat=(time-epoch)*bpm/60;
    for(let j=3;j>0;j--){
      if(beat-row.start>j*.12){
        const past=cellHeight(beat-j*.12);
        rect(-47,past-35,94,70,6,'#40ff7038',2);
      }
    }
  }
  const hop=clamp((time-row.spawn)*rate/.31);
  c.save();c.translate(0,y);
  const pop=easeOut(hop*1.3);
  c.scale(pop,pop);
  rect(-49,-37,98,74,6,tint);
  for(const side of [-1,1])for(let j=-1;j<2;j++)
    rect(side*38-4,j*7,8,2,1,'#156437');
  c.restore();
  if(hop<1){
    // The rider leaves the locked tile and meets the next moving one.
    const x=-pitch*(1-hop),feet=32+y*hop-38*4*hop*(1-hop);
    streaks(x-14,feet-32,48,28,mint,time*4);
    hero(x,feet,64,{run:1,jump:1,phase:Math.PI*hop,stretch:leapShape(hop),outline:5});
  }else{
    const settle=rebound(((time-row.spawn)*rate-.31)/.31);
    hero(0,y+32,64,{color:'#00180b',stretch:Math.min(.04,.31*settle-.16*heat),bounce:.32,lean:-y/24,
      arms:[[-16,-49,-34,-65+y/12],[18,-52,34,-63+y/12]]});
  }
  c.restore();
}
function drawRow(){
  const arrows=stage==='arrows', s=fx.detail;
  const miss=time-row.miss<.2;
  const pulse=beatKick();
  c.save();
  if(mode==='opening'){
    c.translate(cellX(0)*(1-s),(arrows?-88:-travel)*(1-s));
    c.scale(s,s);
  }
  for(let i=0;i<cells;i++){
    const done=i<placed, active=i===placed;
    const x=cellX(i), hit=kicks[i].v;
    c.save();c.translate(x,0);
    if(active&&miss)c.translate(6*Math.sin((time-row.miss)*90),0);
    if(done){
      ripple(0,0,1-hit,74);
      flashLines(0,0,1-hit,78,mint);
      c.scale(1+.09*hit,1+.18*hit);
    }
    const color=active&&miss?'#ff806c':mint;
    rect(-49,-37,98,74,5,done?green:active?'#124728':'#062815');
    if(arrows){
      if(active){
        rect(-47,-35,94,70,5,color,3);
        brackets(0,0,105+pulse*5,89+pulse*5,color,12);
      }
      arrowIcon(row.keys[i],0,0,active?22+3*pulse:17,done?'black':active?paper:'#59bb78');
    }else if(done){
      c.lineCap='round';line(-13,0,-4,9,'black',5);line(-4,9,14,-10,'black',5);
    }
    c.restore();
  }
  if(arrows&&placed<cells){
    drawKeys();
    const age=(time-row.hop)*rate,t=clamp(age/.25);
    const x=arrowRunnerX(),hop=4*t*(1-t);
    const dir=row.keys[placed],a=[Math.PI,-Math.PI/2,Math.PI/2,0][dir];
    const feet=-46-37*hop;
    if(hop)streaks(x-18,feet-37,83,52,mint,time*3);
    const stretch=t<1?leapShape(t):.33*rebound((age-.25)/.36);
    hero(x,feet,84,{run:miss?0:1,phase:Math.PI*(1-t),lean:miss?-13:1,
      stretch:miss?-.3:stretch,bounce:.7,color:miss?coral:paper});
    c.save();c.translate(x,(dir===2?-231:-211)-6*pulse);c.rotate(a);
    const tone=miss?coral:green;
    if(dir!==2||hop<.25)chevrons(42,0,0,13,tone,2);
    arrowIcon(3,-4,0,30+pulse*2,tone);
    c.restore();
  }
  if(!arrows&&placed<cells){
    const tx=placed<4?186:-200;
    caption('점선에 맞춰 클릭',-134,mint,21,tx);
    for(const d of [-1,1])chevrons(tx+125*d,-134,d>0?Math.PI:0,7,green,2);
  }
  caption(String(Math.min(placed+1,cells)).padStart(2,'0'),0,mint,24,355);
  if(!arrows&&placed<cells)movingCell(cellX(placed),miss);
  if(placed===cells){
    if(arrows)hero(arrowRunnerX(),-46,84,{run:1});
    else hero(cellX(cells-1),32,64,{color:'black',crouch:10});
  }
  c.restore();
}
function drop(){
  const piece=pieces[placed];
  const ok=aligned;
  state('fall');
  if(ok)block=piece.x;
  note(490,.16,.06,120);
  stageAnimation=gsap.to({v:0},{v:1,duration:.3/rate,ease:'power2.in',onUpdate(){fall=this.targets()[0].v},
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
  if(stage!=='ready'&&!['lost','over','retry'].includes(mode))music();
  if(playing()||mode==='fall'){
    elapsed+=dt;
    if(limit&&elapsed>=limit)return fail();
  }
  if(miniActive())mini.update(dt);
  if(mode==='timing')row.y=cellHeight((time-epoch)*bpm/60);
  if(mode==='drop'){
    phase+=dt*rate*.84*(2.3+.09*placed);
    const target=pieces[placed].x;
    const pos=1-3*Math.cos(phase);
    aligned=Math.abs(pos-target)<.84;
    block=aligned?target:pos;
  }
}

function drawTimer(y){
  if(!limit||bridge)return;
  const left=clamp(1-elapsed/limit);
  line(-150,y,150,y,'#09371d',4);
  line(-150,y,-150+300*left,y,green,4);
}
function drawFlat(active){
  const shown=bridge&&bridgeView(bridge,mode==='change',active,stages[destination],mini);
  if(shown?.stage.backdrop)shown.course.render(shown.view);
  if(active.upright)c.translate(0,9*fx.impact*unit/scale);
  if(bridge){
    progressType(bridge.at,bridge.completed);
    orbit(bridge.at);
  }
  if(shown&&!shown.stage.backdrop)shown.course.render(shown.view);
  const covered=shown?shown.solid?1:shown.view.open:0;
  c.save();
  if(mini?.tilt)c.rotate(mini.tilt()*fx.detail);
  if(covered<.5){
    c.globalAlpha*=1-2*covered;
    track();
  }
  c.restore();
  c.globalAlpha*=fx.detail;
  if(is3D(active)||fx.detail<=0)return;
  active.draw?.();
  if(mini){
    c.save();
    if(bridge||mode==='opening'){
      const [x,y]=mode==='opening'?anchorOf(active):[316,0];
      const s=fx.detail;
      c.translate(x*(1-s),y*(1-s));
      c.scale(s,s);
    }
    mini.draw();
    c.restore();
  }
  drawTimer(active.timerY??276);
}

function draw(dt){
  const W=w/scale,H=h/scale;
  c.fillStyle='black';c.fillRect(-W/2,-H/2,W,H);
  c.save();
  c.globalAlpha=1-fx.loss*.88;
  const active=stages[stage];
  if(is3D(active)&&!bridge){
    // A lost course dissolves into the flat bar that restarts the game.
    const gone=mode==='retry'?1-fx.detail:0;
    const alpha=c.globalAlpha;
    c.globalAlpha=alpha*(1-gone);
    mini.render(stageView(gone?1:fx.detail));
    drawTimer(active.timerY);
    c.globalAlpha=alpha*gone;
    if(gone)track();
  }else drawFlat(active);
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
function enableAudio(){
  if(!audio&&window.AudioContext){
    audio=new AudioContext();
    output=audio.createGain();output.gain.value=muted?0:1;
    output.connect(audio.destination);
  }
  audio?.resume();
}
canvas.onpointerdown=e=>{
  if(!e.isPrimary||e.button!==0||document.hidden||menuOpen)return;
  const [x,y]=point(e);
  if(miniActive()){
    canvas.setPointerCapture(e.pointerId);
    contact={x,y,id:e.pointerId};
    mini.down?.(x,y);
    return;
  }
  if(mode==='over')return retry();
  if(mode==='ready'){
    enableAudio();enter();
  }else if(mode==='pull'){
    if(!nearCord(x,y))return;
    gsap.killTweensOf(cord);
    cord.gripTime=time;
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
    lampStart=-342+lampTarget*102;lampTarget=i;lampTime=time;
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
  if(menuOpen)return;
  const [x,y]=point(e);
  if(miniActive()&&contact?.id===e.pointerId){
    contact.x=x;contact.y=y;
    mini.move?.(x,y);
    return;
  }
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
  if(contact?.id===e.pointerId){
    if(miniActive())mini.up?.(e.type==='pointerup');
    contact=null;
  }
  if(drag?.id!==e.pointerId)return;
  drag=null;
  canvas.style.cursor='default';
  gsap.to(cord,{stretch:0,y:0,duration:.46,ease:'elastic.out(1,.5)'});
}
canvas.onpointercancel=canvas.onlostpointercapture=release;
window.addEventListener('keydown',e=>{
  if(menuOpen||e.ctrlKey||e.metaKey||e.altKey)return;
  if(miniActive()&&controlCodes.has(e.code)&&!document.hidden&&e.target.tagName!=='BUTTON'){
    e.preventDefault();
    if(!e.repeat){held.add(e.code);mini.key?.(e.code)}
    return;
  }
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
window.addEventListener('keyup',e=>held.delete(e.code));
window.addEventListener('blur',clearControls);
function syncPause(){
  clearControls();
  if(drag)release({pointerId:drag.id});
  lastAudioTime=null;
  if(document.hidden||menuOpen){gsap.globalTimeline.pause();audio?.suspend()}
  else{gsap.globalTimeline.resume();audio?.resume()}
}
document.addEventListener('visibilitychange',syncPause);
start();
gsap.ticker.add((_,ms)=>{
  if(document.hidden||menuOpen)return;
  const dt=ms/1000;
  advanceClock(dt);update(dt);draw(dt);
});


