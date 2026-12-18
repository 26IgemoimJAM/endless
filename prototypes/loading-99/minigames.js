// PROTOTYPE - NOT FOR PRODUCTION
// Three first-person actions on the loading mechanism. Rendering and logic stay separate.
'use strict';
window.createLoadingMinigames=function(ctx,tune){
  const colors=['#edbf82','#88d0c1','#c7b0e3'],targets=[2,0,1];
  const titles=['전송선 복구','당김 장치 압력 복구','최종 동기화'];
  const faults=['전송선이 끊어졌습니다','압력이 부족합니다','신호가 어긋났습니다'];
  const hints=['같은 모양의 단자를 드래그로 연결 · 키보드: 1~3 선택, ← → 대상, Enter 연결',
    'SPACE를 누르면 압력 상승 · 놓으면 하강 · 초록 구간에서 유지',
    '바늘이 밝은 구간에 오면 SPACE · 세 번 동기화'];
  function create(kind){return {kind,t:0,solved:false,success:0,selected:0,target:0,links:[false,false,false],drag:-1,pointer:{x:700,y:510},
    pressure:.22,held:0,angle:-1.6,round:0,flash:0,warning:'',pointerHeld:false};}
  function connect(m,source,target){
    if(m.links[source])return;
    m.lastTarget=target;
    if(target===targets[source]){m.links[source]=true;m.flash=.15;m.warning='';m.selected=Math.max(0,m.links.indexOf(false));}
    else {m.flash=.45;m.warning='모양이 다른 단자입니다.';}
    if(m.links.every(Boolean))m.solved=true;
  }
  function update(m,dt,input){
    m.t+=dt;m.flash=Math.max(0,m.flash-dt);
    if(m.solved){m.success+=dt;return;}
    if(m.kind===0){
      for(let i=0;i<3;i++)if(input.hit.has('Digit'+(i+1)))m.selected=i;
      if(input.hit.has('ArrowLeft')||input.hit.has('KeyA'))m.target=(m.target+2)%3;
      if(input.hit.has('ArrowRight')||input.hit.has('KeyD'))m.target=(m.target+1)%3;
      if(input.hit.has('Enter')||input.hit.has('Space'))connect(m,m.selected,m.target);
    }else if(m.kind===1){
      const pumping=input.down.has('Space')||m.pointerHeld;m.pumping=pumping;
      m.pressure=Math.max(0,Math.min(1,m.pressure+(pumping?tune.pressurePump:-tune.pressureLeak)*dt));
      const good=m.pressure>=tune.pressureLow&&m.pressure<=tune.pressureHigh;
      m.held=Math.max(0,Math.min(tune.pressureHold,m.held+(good?dt:-dt*.35)));
      if(m.held>=tune.pressureHold)m.solved=true;
    }else{
      m.angle=(m.angle+dt*tune.syncSpeed)%(Math.PI*2);
      if(input.hit.has('Space')||input.hit.has('Enter')||m.tap){
        const target=syncTarget(m),delta=Math.atan2(Math.sin(m.angle-target),Math.cos(m.angle-target));
        if(Math.abs(delta)<=tune.syncWindow){m.round++;m.warning='';m.flash=.18;if(m.round>=3)m.solved=true;}
        else{m.warning='조금만 더 정확하게.';m.flash=.45;}
      }
      m.tap=false;
    }
  }
  function sourcePoint(i){return {x:425,y:300+i*92};}
  function targetPoint(i){return {x:860,y:300+i*92};}
  const near=(p,q,r)=>Math.hypot(p.x-q.x,p.y-q.y)<r;
  function pointer(m,event,x,y){
    m.pointer={x,y};
    if(event==='cancel'){m.drag=-1;m.pointerHeld=false;return;}
    if(m.solved)return;
    if(m.kind===0){
      if(event==='down'){
        for(let i=0;i<3;i++)if(near(m.pointer,sourcePoint(i),35)&&!m.links[i]){m.drag=i;m.selected=i;return;}
        for(let i=0;i<3;i++)if(near(m.pointer,targetPoint(i),40)){connect(m,m.selected,i);return;}
      }
      if(event==='up'&&m.drag>=0){for(let i=0;i<3;i++)if(near(m.pointer,targetPoint(i),42))connect(m,m.drag,i);m.drag=-1;}
    }else if(m.kind===1){
      if(event==='down'&&near(m.pointer,{x:933,y:390},85))m.pointerHeld=true;
      if(event==='up')m.pointerHeld=false;
    }else if(event==='down'&&near(m.pointer,{x:922,y:540},65))m.tap=true;
  }
  function syncTarget(m){return [-.5,2.2,.8][Math.min(2,m.round)];}
  function polygon(points,fill,stroke=null,width=1){ctx.beginPath();points.forEach((p,i)=>i?ctx.lineTo(...p):ctx.moveTo(...p));ctx.closePath();ctx.fillStyle=fill;ctx.fill();if(stroke){ctx.strokeStyle=stroke;ctx.lineWidth=width;ctx.stroke();}}
  function line(points,color,width=2){ctx.beginPath();points.forEach((p,i)=>i?ctx.lineTo(...p):ctx.moveTo(...p));ctx.strokeStyle=color;ctx.lineWidth=width;ctx.lineCap='round';ctx.lineJoin='round';ctx.stroke();}
  function circle(x,y,r,color,stroke=null,width=1){ctx.beginPath();ctx.arc(x,y,r,0,Math.PI*2);ctx.fillStyle=color;ctx.fill();if(stroke){ctx.strokeStyle=stroke;ctx.lineWidth=width;ctx.stroke();}}
  function text(s,x,y,size=17,color='#dce9e0',align='center'){ctx.fillStyle=color;ctx.font=`${size}px 'Malgun Gothic','Segoe UI',sans-serif`;ctx.textAlign=align;ctx.textBaseline='middle';ctx.fillText(s,x,y);}
  function cable(a,b,color,width=7){ctx.beginPath();ctx.moveTo(a.x,a.y);ctx.bezierCurveTo(a.x+140,a.y+70,b.x-140,b.y+70,b.x,b.y);ctx.strokeStyle='#090f0c';ctx.lineWidth=width+5;ctx.stroke();ctx.strokeStyle=color;ctx.lineWidth=width;ctx.stroke();}
  function symbol(kind,x,y,color){
    if(kind===0)circle(x,y,8,color);
    else if(kind===1)polygon([[x,y-10],[x+10,y],[x,y+10],[x-10,y]],color);
    else {ctx.fillStyle=color;ctx.fillRect(x-8,y-8,16,16);}
  }
  function drawCable(m){
    for(let i=0;i<3;i++){
      if(m.links[i])cable(sourcePoint(i),targetPoint(targets[i]),colors[i]);
      else if(m.drag===i)cable(sourcePoint(i),m.pointer,colors[i]);
      else cable({x:285,y:587+i*6},sourcePoint(i),colors[i],5);
    }
    for(let i=0;i<3;i++){
      const a=sourcePoint(i),b=targetPoint(i),rightKind=targets.indexOf(i);
      circle(a.x,a.y,27,'#233b2d',m.selected===i?'#d8d8ae':'#526e58',2);
      circle(b.x,b.y,27,'#13261b',m.target===i?'#e1d3a2':'#526e58',2);
      symbol(i,a.x,a.y,colors[i]);symbol(rightKind,b.x,b.y,colors[rightKind]);
      text(String(i+1),a.x-57,a.y,34,'#d6e5ce');
    }
  }
  function drawPressure(m){
    const x=625,y=423,r=135,start=-Math.PI*.83,span=Math.PI*1.66;
    circle(x,y,r+18,'#12251a','#526e59',5);circle(x,y,r,'#0a1710','#93ab92',2);
    ctx.beginPath();ctx.arc(x,y,r-17,start+tune.pressureLow*span,start+tune.pressureHigh*span);ctx.strokeStyle='#84c992';ctx.lineWidth=15;ctx.stroke();
    for(let i=0;i<=20;i++){const a=start+i/20*span;line([[x+Math.cos(a)*(r-6),y+Math.sin(a)*(r-6)],[x+Math.cos(a)*(r-(i%5?15:24)),y+Math.sin(a)*(r-(i%5?15:24))]],'#81997f',1.5);}
    const a=start+m.pressure*span;line([[x,y],[x+Math.cos(a)*(r-33),y+Math.sin(a)*(r-33)]],'#e8dbac',4);circle(x,y,9,'#d2bc8e');
    text(Math.round(m.pressure*100)+'%',x,y+54,38);text('압력',x,y+92,25,'#bdcdb4');
    ctx.beginPath();ctx.arc(x,y,r+27,-Math.PI/2,-Math.PI/2+m.held/tune.pressureHold*Math.PI*2);ctx.strokeStyle='#cde7a7';ctx.lineWidth=4;ctx.stroke();
    const pump=m.pumping?.7+.3*Math.sin(m.t*16):Math.sin(m.t*3)*.06;
    polygon([[908,350],[956,350],[973,566],[892,566]],'#304b38','#87a38a',2);
    line([[933,368],[933,505]],'#a1b69e',14);line([[898,368+pump*24],[968,368+pump*24]],'#dbd8ba',12);
    cable({x:920,y:570},{x:780,y:500},'#647f61',12);
  }
  function drawSync(m){
    const x=640,y=422,r=129,target=syncTarget(m);
    circle(x,y,r+17,'#1d3426','#6b8a70',4);circle(x,y,r,'#091710','#66866b',2);
    for(let i=0;i<40;i++){const a=i/40*Math.PI*2;line([[x+Math.cos(a)*(r-5),y+Math.sin(a)*(r-5)],[x+Math.cos(a)*(r-12),y+Math.sin(a)*(r-12)]],'#597560',1);}
    ctx.beginPath();ctx.arc(x,y,r-20,target-tune.syncWindow,target+tune.syncWindow);ctx.strokeStyle='#b7e7ac';ctx.lineWidth=16;ctx.stroke();
    line([[x,y],[x+Math.cos(m.angle)*(r-22),y+Math.sin(m.angle)*(r-22)]],'#f3daa1',4);circle(x,y,13,'#e2c28c');
    for(let i=0;i<3;i++)circle(x+(i-1)*35,585,8,i<m.round?'#a5e5a4':'#344c3b','#71876e');
    circle(922,540,28,m.flash>0?'#8c5f48':'#213e2b','#91a17b',3);circle(922,540,17,'#cabd8c');
  }
  // This paint is a material on the physical device, never a separate game screen.
  function drawSurface(m,clock=m.t){
    const signal=m.solved?'#a6ef9b':'#ffac91',pulse=.65+.35*Math.sin(clock*4);
    ctx.clearRect(0,0,1280,720);ctx.fillStyle='#101c16';ctx.fillRect(0,0,1280,720);
    ctx.fillStyle=m.solved?'#163827':'#40231f';ctx.fillRect(17,17,1246,167);
    ctx.strokeStyle=m.solved?'#77bc79':'#a6614c';ctx.lineWidth=14;ctx.strokeRect(9,9,1262,702);
    for(const [x,y] of [[35,35],[1245,35],[35,685],[1245,685]]){circle(x,y,8,'#81937a');line([[x-5,y],[x+5,y]],'#263b2c',2);}
    text(m.solved?'ERROR CLEARED':`ERROR 0${m.kind+1}`,640,73,72,signal);
    text(m.solved?'막혔던 길이 열립니다':faults[m.kind],640,143,48,m.solved?'#bceeb2':'#ffe0cc');
    const brief=['같은 모양의 전선을 연결하세요','초록 구간까지 압력을 복구하세요','밝은 구간에 맞춰 신호를 맞추세요'];
    text(m.solved?'복구 완료':brief[m.kind],640,220,44,'#edf0df');
    if(m.kind===0)drawCable(m);else if(m.kind===1)drawPressure(m);else drawSync(m);
    if(m.warning&&m.flash>0)text(m.warning,640,616,30,'#ffb19b');
    text(m.kind===0?'드래그 연결 · 1~3 / ← → / Enter':m.kind===1?'SPACE 또는 펌프를 눌렀다 놓기':'SPACE 또는 버튼 누르기',640,660,44,'#e3ead5');
    ctx.save();ctx.globalAlpha=m.solved?1:pulse;circle(1185,73,16,signal);ctx.restore();
  }
  function handTarget(m){
    if(m.kind===0)return m.drag>=0?m.pointer:m.flash>0?targetPoint(m.lastTarget??0):{x:1100,y:620};
    if(m.kind===1)return {x:933,y:368+(m.pumping?.7+.3*Math.sin(m.t*16):0)*24};
    return {x:922,y:540,press:m.flash>0?Math.min(1,m.flash*8):0};
  }
  return {create,update,pointer,drawSurface,handTarget,titles,faults,hints};
};
