// PROTOTYPE - NOT FOR PRODUCTION
'use strict';
const INK='#16282c', PAPER='#f7f8f2', GREEN='#36d77b', DARK='#08734e', GOLD='#ffbd26', WHITE='#fff', CORAL='#f5684d';
const TAU=Math.PI*2;
function box(x,y,w,h,c,r=0,edge=null,lw=2){
  ctx.beginPath();ctx.roundRect(x,y,w,h,r);
  if(c){ctx.fillStyle=c;ctx.fill();}
  if(edge){ctx.strokeStyle=edge;ctx.lineWidth=lw;ctx.stroke();}
}
function disc(x,y,r,c,edge,lw=2){
  ctx.beginPath();ctx.arc(x,y,r,0,TAU);
  if(c){ctx.fillStyle=c;ctx.fill();}
  if(edge){ctx.strokeStyle=edge;ctx.lineWidth=lw;ctx.stroke();}
}
function path(points,c,w=2,fill=false){
  ctx.beginPath();ctx.moveTo(points[0],points[1]);
  for(let i=2;i<points.length;i+=2)ctx.lineTo(points[i],points[i+1]);
  ctx.strokeStyle=ctx.fillStyle=c;ctx.lineWidth=w;
  ctx.lineCap='round';ctx.lineJoin='round';
  if(fill)ctx.fill();else ctx.stroke();
}
function label(str,x,y,size,c=INK,align='center',weight=800,mono=false) {
  ctx.fillStyle=c;ctx.textAlign=align;ctx.textBaseline='middle';
  ctx.font=weight+' '+size+'px '+(mono?'Consolas, monospace':FONT);
  ctx.fillText(str,x,y);
}
function chevron(x,y,c=INK,r=7){path([x-r/2,y-r,x+r/2,y,x-r/2,y+r],c,3);}
function dashed(cb){
  ctx.save();ctx.setLineDash([8,7]);cb();ctx.restore();
}
function loading(){
  clear(PAPER);
  const t=state.t, f=clamp(t/tune.loading), ready=f===1, pct=Math.floor(90*(1-(1-f)**1.45));
  const x=250+780*pct/100, jump=ready?Math.max(0,Math.cos((t-tune.loading)*5))**8:0;
  box(246,338,788,44,'#e3e8e1',10,INK,3);
  box(251,343,Math.max(2,x-251+jump*4),34,GREEN,6);
  label('Loading'+'.'.repeat(1+Math.floor(t*2)%3),248,304,26,INK,'left',700,true);
  label(pct+'%',1032,304,28,INK,'right',800,true);
  if(ready&&t>tune.loading+1.6){
    ctx.save();ctx.globalAlpha=clamp(t-tune.loading-1.6);
    label('멈춘 부분을 클릭하세요',640,424,19,'#476056','center',600);
    ctx.restore();
  }
}
function hud(){
  const s=state, k=s.kind, edge=s.phase==='edge';
  const active=s.score+(edge?0:1);
  box(45,33,66,48,INK,13);
  label(String(active).padStart(2,'0'),78,58,25,WHITE,'center',700,true);
  label(labels[k],128,56,27,INK,'left');
  const pct=percent(s.score,edge?0:s.progress);
  label(pct,640,57,pct.length>9?30:42,INK,'center',900,true);
  const low=s.left<3 && !edge;
  disc(973,57,14,null,low?'#bf372d':INK,3);
  path([973,48,973,57,980,61],low?'#bf372d':INK,2.7);
  box(968,36,10,4,INK,1);
  label(s.left.toFixed(1)+'s',999,59,25,low?'#bf372d':INK,'left',700,true);
  for(const x of [1141,1210])disc(x,57,24,near(x,57,25)?'#d7e4db':WHITE,INK);
  path([1129,53,1135,53,1142,47,1142,67,1135,61,1129,61],INK,1,true);
  if(muted){
    path([1147,53,1155,61],INK,2.6);path([1147,61,1155,53],INK,2.6);
  }else{
    for(let r of [8,13]){ctx.beginPath();ctx.arc(1141,57,r,-.73,.73);ctx.lineWidth=2.2;ctx.stroke();}
  }
  for(let x of [1203,1213])box(x,48,5,18,INK,1);
  box(46,102,1188,6,'#dbe1da',3);
  box(46,102,1188*s.left/s.limit,6,low?CORAL:INK,3);
  const message=edge?'멈춘 끝으로 마우스를 옮기세요':s.flash>0&&!s.success&&k!==1?
    (k===0?'빈 점선 칸에 놓으세요':'기어 크기를 확인하세요'):tasks[k];
  label(message,640,157,32,edge?DARK:INK);
  // The bottom track is a magnified tenth. The last unfilled strip is the next world.
  box(91,612,1098,54,INK,13);
  box(98,619,1084,40,'#e0e8df',8);
  const width=972*s.progress;
  if(width>0)box(100,621,width,36,GREEN,6);
  for(let i=1;i<10;i++)path([100+108*i,624,100+108*i,654],'#17352c28',2);
  if(edge){
    const radius=29+3*Math.sin(s.t*7);
    disc(endX,barY,radius,INK,WHITE,3);
    chevron(endX-4,barY,WHITE,9);chevron(endX+5,barY,WHITE,9);
    ctx.beginPath();ctx.arc(endX,barY,33,-Math.PI/2,-Math.PI/2+TAU*s.hover/tune.dwell);
    ctx.strokeStyle=GREEN;ctx.lineWidth=5;ctx.stroke();
  }
  label('확대 구간',98,689,16,'#425950','left');
  label('최고 기록  '+best+'단계',1182,689,16,'#425950','right');
}
function overlay(){
  const over=scene==='over';
  clear('#102725b5');
  box(371,196,538,352,INK,28);
  box(371,187,538,352,PAPER,28,INK,4);
  label(over?'작업 시간 초과':'일시 정지',640,248,26);
  label(over?state.gained:labels[state.kind],640,316,42,DARK,'center',900,over);
  label('완료  '+state.score+'단계     /     최고  '+best+'단계',640,382,22);
  box(495,422,290,70,inside(495,422,290,70)?'#70eea7':GREEN,16,INK,3);
  label(over?'다시 도전':'계속하기',640,457,24);
}
function person(x,y,scale,role,action=0,id=0){
  ctx.save();ctx.translate(x,y);ctx.scale(scale,scale);
  const worker=role==='worker', tug=role==='tug', mech=role==='mechanic';
  const lean=tug?18*action:worker?6*action:0;
  const hip=worker?0:lean*.42, bend=tug?action*6:worker?action*4:0;
  // Shoes, articulated legs, torso, arms, then the headwear silhouette.
  path([hip,-35+bend,-10,-21,-16,0,-10,0],INK,10);
  path([hip,-35+bend,14,-19,20,0,26,0],INK,10);
  ctx.translate(0,bend);
  path([hip,-33,lean,-60],INK,23);
  if(worker){
    path([lean-8,-64,hip-6,-42,hip+8,-42,lean+8,-64],GOLD,5);
    path([lean-9,-53,lean+8,-53],PAPER,3);
    path([lean+6,-56,19,-42,32,-48-action*12],INK,8);
    path([lean-7,-55,0,-40,17,-39-action*11],INK,8);
    box(12,-57-action*11,28,15,GREEN,2,INK,2);
  }else if(tug){
    path([lean-5,-56,-20,-61,-35,-48-bend],INK,9);
    path([lean+7,-55,0,-34,-18,-48-bend],INK,8);
    path([lean-8,-62,lean+9,-62],id===0?GOLD:WHITE,5);
  }else{
    box(-14,-65,29,31,'#387682',6,INK,3);
    path([-6,-64,-6,-48,6,-48,6,-64],GOLD,4);
    path([-12,-56,-22,-47,-19,-33],INK,8);
    path([12,-55,24,-44,29,-54],INK,8);
    path([26,-41,35,-76],INK,5);
    path([29,-81,29,-73,38,-70,43,-77],INK,5);
  }
  ctx.translate(lean,-87);
  disc(0,5,15,INK);
  if(tug){
    path([8,4,32,-3,24,5,37,10,15,10],id===0?GOLD:CORAL,1,true);
    box(-16,-1,33,6,id===0?GOLD:CORAL,2);
    disc(-8,8,2,WHITE);
  }else if(mech){
    box(-17,-8,33,10,'#387682',3,INK);
    box(0,-2,25,5,INK,2);
    box(-3,4,19,8,'#91e4dd',3,INK);
  }else{
    disc(0,0,16,GOLD,INK);
    box(-19,0,42,6,GOLD,3,INK);
    box(-3,-17,6,14,'#ffdf72',2);
    disc(8,10,2,WHITE);
  }
  ctx.restore();
}
function cloud(x,y,s){
  ctx.save();ctx.translate(x,y);ctx.scale(s,s);
  disc(-22,0,17,WHITE);disc(0,-8,23,WHITE);disc(25,2,15,WHITE);
  box(-39,0,80,17,WHITE,8);ctx.restore();
}
function figures(){
  clear(PAPER);
  ['worker','tug','mechanic'].forEach((role,i)=>{
    person(270+i*370,430,2.1,role,.85);
    label(['벽돌공','줄다리기 선수','정비사'][i],270+i*370,491,25);
  });
}
function crane(x,y,s){
  ctx.save();ctx.translate(x,y);ctx.scale(s,s);
  const steel='#c49136';
  box(0,0,24,395,'#ffd364',0,steel,3);
  for(let i=0;i<11;i++)path([1,36*i,23,18+36*i,1,36+36*i],steel,2);
  path([-64,0,11,-60,181,0,11,-39,11,0],steel,3);
  box(-80,-4,314,16,'#ffd364',1,steel,2);
  for(let i=0;i<14;i++)path([-79+22*i,10,-68+22*i,-3,-57+22*i,10],steel,2);
  box(-77,13,43,22,'#9baca5',3,INK,1.5);
  box(22,13,33,31,GOLD,2,INK,2);
  box(30,17,21,17,INK,1);
  path([186,12,186,95,194,95,194,12],INK,2);
  box(180,90,20,16,GOLD,4,INK,2);
  path([190,106,190,117,198,120,201,114],INK,3);
  ctx.restore();
}
function cone(x,y){
  path([x-15,y,x-4,y-40,x+4,y-40,x+15,y],CORAL,2,true);
  path([x-10,y-16,x+10,y-16,x+7,y-25,x-7,y-25],WHITE,1,true);
  box(x-21,y-4,42,7,INK,2);
}
function construction(){
  const s=state;
  cloud(295,245,1);cloud(1050,220,1.2);
  for(let i=0;i<20;i++){
    const x=i*69-22,y=318+(i*97)%143;
    box(x,y,80,568-y,'#dfe8e1');
    for(let j=0;j<3;j++)for(let k=0;k<4;k++)box(x+9+18*j,y+12+22*k,10,13,'#f2f6ef');
  }
  crane(110,235,.81);
  box(0,554,1280,38,'#d6dbce');box(0,554,1280,4,INK);
  for(let i=0;i<17;i++)box(11+78*i,574,39,3,'#b2bbaa',1);
  for(let i=0;i<4;i++){
    let x=392+i*246;
    box(x,232,11,323,'#718584',2,INK);
    box(x-5,545,22,10,INK,2);
    if(i<3)for(let j=0;j<3;j++){
      let y=252+j*95;
      path([x+10,y,x+246,y+93,x+246,y,x+10,y+93],'#acbbb3',5);
    }
  }
  for(let i=0;i<4;i++){
    const y=243+95*i;
    box(378,y,775,12,INK,3);
    box(381,y+2,768,5,'#b6c3b8',2);
  }
  for(const a of s.rows){
    const spot=s.drag&&a===target();
    if(a.worker<0){
      box(407,a.y-42,719,83,'#eff3eddd',4);
      dashed(()=>box(420,a.y-37,104,74,spot?'#b9f6cf':'#fff7d7',9,spot?DARK:INK,3));
      path([460,a.y,484,a.y],INK,4);path([472,a.y-12,472,a.y+12],INK,4);
      for(let j=0;j<6;j++){
        dashed(()=>box(540+96*j,a.y-31,89,62,spot?'#ccefd6':null,6,'#91a99b',2));
        if(j===2)chevron(579+96*j,a.y,'#799887',10);
      }
    }else{
      for(let j=0;j<a.count;j++){
        let x=540+j*96;
        box(x,a.y-35,91,71,GREEN,5,INK,2.5);
        box(x+3,a.y+23,85,10,'#18b466',2);
        path([x+9,a.y-25,x+81,a.y-25],'#85f09c',4);
      }
      person(472,a.y+39,.76,'worker',a.count===6?0:Math.sin(a.elapsed*12));
    }
  }
  box(68,412,310,143,'#fff3c7',15,INK,3);
  box(70,527,306,26,GOLD,8);
  for(let i=0;i<12;i++)path([80+25*i,550,94+25*i,530],INK,8);
  for(const [i,w] of s.workers.entries()){
    if(w.placed||s.drag===w)continue;
    const hover=w===itemAt();
    box(w.x-27,514,54,5,'#d6b96f',3);
    person(w.x-7,508,hover?.93:.84,'worker',.4+.35*Math.sin(s.t*4+i));
    const y=393+5*Math.sin(s.t*4+i);
    path([w.x-10,y,w.x+10,y,w.x,y+10],INK,1,true);
  }
  cone(40,556);cone(1257,556);
  for(let i=0;i<3;i++)box(1158+i*5,534-i*21,66,20,GREEN,3,INK,2);
}
function stadium(){
  const s=state;
  const flags=[GREEN,GOLD,CORAL,'#6f94ef'];
  cloud(254,277,1.4);cloud(968,312,.94);
  for(const side of [0,1]){
    ctx.save();
    if(side){ctx.translate(W,0);ctx.scale(-1,1);}
    path([0,166,168,213,335,228],INK,2);
    for(let j=0;j<7;j++){
      let x=8+j*47,y=x<168?166+x*.28:213+(x-168)*.09;
      path([x,y,x+35,y+5,x+11,y+37],flags[j%4],1,true);
    }
    for(let i=0;i<6;i++)disc(i*69,388+Math.sin(i*3.7)*18,68,'#b7d7b7');
    ctx.restore();
  }
  box(0,373,W,61,'#c8d6d2');
  for(let j=0;j<2;j++)for(let i=0;i<48;i++){
    const x=i*28+j*12,y=368+j*32+3*Math.sin(s.t*4+i*20);
    disc(x,y,8,'#657a77');box(x-11,y+9,22,14,[WHITE,'#8ca9c0','#fbb789','#719e8c'][i%4],6);
  }
  box(0,423,W,18,WHITE);box(0,441,W,150,'#e99b73');
  for(let j=0;j<3;j++)box(0,458+j*58,W,4,'#ffdec8');
  const win=s.phase==='edge', good=onBeat()&&!win;
  const lean=win?1:(good?.6:.13)+(s.success?s.flash*1.8:0);
  const move=s.progress*197, front=202+move;
  // The tape and its knot are attached to the green block.
  box(-10,462,front+8,85,GREEN,6,INK,4);
  for(let j=0;j<3;j++)chevron(front-38-18*j,503,DARK,13);
  box(front-8,487,38,31,GOLD,8,INK,3);
  for(let j=0;j<4;j++)person(481+move+151*j+lean*8,558,1.14,'tug',lean,j);
  box(front+9,496,759,12,INK,5);
  for(let j=0;j<74;j++)path([front+13+j*10,505,front+17+j*10,499],'#f9d692',4);
  for(let i=0;i<4;i++){
    const grip=481+move+151*i+lean*8;
    for(const dx of [-40,-21])box(grip+dx-5,495,11,15,INK,5);
  }
  path([front+100,501,front+86,537,front+100,530,front+109,543,front+117,501],CORAL,1,true);
  const left=376,w=528;
  box(left-6,218,w+12,48,INK,17);
  box(left,224,w,36,PAPER,11);
  box(640-w*tune.goodZone/2,224,w*tune.goodZone,36,good?'#65f992':GREEN,2);
  const pos=left+w*(win?.5:needle());
  box(pos-9,209,18,66,INK,7,WHITE,2);
  for(let j=0;j<tune.pulls;j++){
    const x=640+36*(j-(tune.pulls-1)/2);
    disc(x,303,10,j<s.pulls?GREEN:WHITE,INK,2.5);
  }
  if(!win){
    const status=s.flash>0?(s.success?'영차!':'다음 박자에!'):Math.floor(sweepIndex())===s.lastSweep?'준비':good?'지금!':'';
    if(status){
      box(535,324,210,49,INK,24);
      label(status,640,348,24,WHITE);
    }
  }
}
function cogPath(r,angle){
  const n=r/4, q=TAU/n;
  ctx.beginPath();
  for(let i=0;i<n;i++){
    for(const [u,h] of [[-.5,-6],[-.29,-6],[-.16,6],[.16,6],[.29,-6],[.5,-6]]){
      const a=angle+(i+u)*q;
      ctx.lineTo((r+h)*Math.cos(a),(r+h)*Math.sin(a));
    }
  }
  ctx.closePath();
}
function gear(x,y,r,angle,color){
  ctx.save();ctx.translate(x,y);
  cogPath(r,angle);ctx.fillStyle=color;ctx.fill();ctx.strokeStyle=INK;ctx.lineWidth=2.6;ctx.stroke();
  disc(0,0,r*.7,null,INK,2);
  for(let j=0;j<6;j++){
    const a=angle+j*TAU/6;
    disc(r*.49*Math.cos(a),r*.49*Math.sin(a),r*.115,INK);
  }
  disc(0,0,13,PAPER,INK,2);disc(0,0,6,INK);
  ctx.restore();
}
function factory(){
  const s=state;
  for(let i=0;i<15;i++)box(i*96-30,222,3,320,'#d9e4df');
  for(let side of [0,1]){
    ctx.save();
    if(side){ctx.translate(W,0);ctx.scale(-1,1);}
    for(let j=0;j<3;j++){
      const y=265+j*32;
      path([0,y,129-j*28,y,129-j*28,543],'#9bb3b4',21);
      path([0,y-4,125-j*28,y-4,125-j*28,543],'#c0d0cf',5);
    }
    box(176,215,125,182,'#aec9c7',15,INK,3);
    disc(237,273,37,PAPER,INK,3);
    for(let j=0;j<9;j++){
      const a=Math.PI*(1+j/8);
      path([237+29*Math.cos(a),273+29*Math.sin(a),237+24*Math.cos(a),273+24*Math.sin(a)],INK,2);
    }
    const active=!side||s.gears[4].live;
    path([237,273,active?253:218,active?254:266],CORAL,4);disc(237,273,5,INK);
    for(let j=0;j<3;j++)box(198,325+j*18,80,7,INK,3);
    box(211,195,52,20,active?GREEN:CORAL,6,INK,3);
    ctx.restore();
  }
  box(301,197,678,214,'#dae6e5',20,INK,3);
  for(let x of [319,961])for(let y of [216,392])disc(x,y,5,'#758e93',INK);
  box(45,555,1190,32,INK,16);
  for(let i=0;i<36;i++){
    const x=65+i*32;
    disc(x,571,11,'#859ca1');disc(x,571,5,INK);
  }
  person(225,548,1.15,'mechanic');
  for(let j=0;j<3;j++){
    const x=1064+45*j;
    box(x,503,40,50,GREEN,4,INK);box(x+16,503,9,20,'#a0f5b6');
  }
  for(const [i,g] of s.gears.entries()){
    if(g.filled){
      // Even tooth counts and a half-tooth offset keep adjacent profiles interlocked.
      const angle=(i%2?Math.PI*4:0)/g.r+(g.live?s.rotation*54*(i%2?-1:1)/g.r:0);
      gear(g.x,g.y,g.r,angle,g.live?GREEN:GOLD);
    }else{
      ctx.save();ctx.translate(g.x,g.y);
      const match=s.drag?.r===g.r;
      dashed(()=>{
        cogPath(g.r,0);ctx.strokeStyle=match?DARK:'#51676d';ctx.lineWidth=2.5;
        ctx.fillStyle=match?'#bcf8ce':PAPER;ctx.fill();ctx.stroke();
      });
      disc(0,0,12,INK);disc(0,0,5,WHITE);
      ctx.restore();
    }
  }
  for(const p of s.parts){
    if(p.placed||s.drag===p)continue;
    gear(p.x,p.y-(itemAt()===p?9:0),p.r,0,GOLD);
  }
}

