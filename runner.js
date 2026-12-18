'use strict';

const runnerStage={
  mode:'runner',name:'자동 러너',limit:0,anchor:[0,87,114],create:runnerGame,
  hint:'좌우로 차선 변경, 스페이스로 점프, 아래 방향키로 숙이기. 터치 시 좌우로 밀거나 탭, 아래로 밀고 유지'
};

function runnerGame(){
  const cfg=window.RUNNER_CONFIG;
  const obstacles=cfg.waves.flatMap((wave,i)=>wave.map(o=>({
    ...o,z:cfg.firstObstacle+i*cfg.waveSpacing,passed:false
  })));
  const state={dist:0,lane:0,x:0,height:0,vy:0,speed:cfg.initialSpeed,
    duck:false,fold:0,immune:0,knock:0,shake:0,obstacles,done:false};
  let swipe=null;
  function jump(){
    if(!state.height&&!downKey('ArrowDown','KeyS')&&!swipe?.duck)state.vy=cfg.jumpSpeed;
  }
  function key(code){
    if(['ArrowLeft','KeyA'].includes(code))state.lane=Math.max(-1,state.lane-1);
    if(['ArrowRight','KeyD'].includes(code))state.lane=Math.min(1,state.lane+1);
    if(accept(code)||code==='ArrowUp'||code==='KeyW')jump();
  }
  function step(dt){
    const s=state;
    s.immune=Math.max(0,s.immune-dt);
    s.shake=Math.max(0,s.shake-dt);
    s.knock=Math.max(0,s.knock-dt);
    s.x=mixAt(s.x,s.lane,Math.min(1,cfg.laneResponse*dt));
    if(s.vy||s.height){
      s.height+=s.vy*dt-.5*cfg.gravity*dt*dt;
      s.vy-=cfg.gravity*dt;
      if(s.height<=0)s.height=s.vy=0;
    }
    s.duck=!!(downKey('ArrowDown','KeyS')||swipe?.duck)&&s.height<=cfg.crouchMaxJump;
    s.fold=mixAt(s.fold,Number(s.duck),Math.min(1,dt*30));
    const target=s.knock?cfg.knockbackTarget:cfg.cruiseSpeed+cfg.progressSpeed*s.dist/cfg.courseLength;
    s.speed=mixAt(s.speed,target,Math.min(1,dt*(s.knock?cfg.knockbackAcceleration:cfg.acceleration)));
    s.dist=clamp(s.dist+s.speed*dt,0,cfg.courseLength);
    for(const ob of obstacles){
      if(ob.passed||s.speed<0||s.dist<ob.z-cfg.hitFront)continue;
      if(s.dist>ob.z+cfg.hitBack){ob.passed=true;continue}
      if(Math.abs(ob.lane-s.x)>=cfg.laneTolerance)continue;
      ob.passed=true;
      if(s.immune||(ob.kind==='low'&&s.height>cfg.jumpClearance)||(ob.kind==='high'&&s.duck))continue;
      s.shake=cfg.shakeSeconds;s.immune=cfg.invulnerableSeconds;
      s.knock=cfg.knockbackSeconds;s.speed=cfg.knockbackSpeed;
      s.dist=Math.max(0,s.dist-cfg.courseLength*cfg.hitPenaltyRatio);
      // Retire the entire wave, including an adjacent obstacle after recoil.
      for(const other of obstacles)if(other.z===ob.z)other.passed=true;
      break;
    }
    fx.fill=.9*s.dist/cfg.courseLength;
    if(s.dist>=cfg.courseLength){s.done=true;finish()}
  }
  return {
    state,key,
    down(x,y){swipe={x,y}},
    move(x,y){
      if(!swipe||swipe.used)return;
      const dx=x-swipe.x,dy=y-swipe.y;
      if(Math.max(Math.abs(dx),Math.abs(dy))<32)return;
      swipe.used=true;
      if(Math.abs(dx)>Math.abs(dy))key(dx<0?'ArrowLeft':'ArrowRight');
      else if(dy>0)swipe.duck=true;
      else jump();
    },
    up(tap){if(tap&&swipe&&!swipe.used)jump();swipe=null},
    update(dt){
      if(!contact)swipe=null;
      while(dt>0&&!state.done){
        const h=Math.min(dt,1/120);step(h);dt-=h;
      }
    },
    render(t,transition){drawCourse(state,t,transition,cfg)}
  };
}

// Project world coordinates from a camera above and behind the runner.
function drawCourse(s,t,transition,cfg){
  const smooth=v=>clamp(v)**2*(3-2*clamp(v));
  const {open=smooth((t-1)/1.88),hideHero=false,lead=0}=transition||{};
  // Move the camera up to the start line at gameplay speed, without consuming distance.
  const travel=s.dist-lead*s.speed,lane=s.x;
  const W=w/scale,H=h/scale;
  const focal=490,cam=340,horizon=-114;
  const roadHalf=174,spacing=116;
  const camX=lane*36;
  const near=-cam+Math.min(158,179*focal/(H/2+130)),far=3900;
  const nearK=focal/(cam+near),farK=focal/(cam+far);
  function project(x,y,z){
    const k=focal/(cam+z);
    const px=(x-camX)*k,py=horizon+(179-y)*k;
    if(open===1)return [px,py];
    // Map the near and far edges to the bottom and top of the loading bar.
    // Interpolate in projected depth so lane markings stay on the road.
    const depth=(k-farK)/(nearK-farK);
    return [mixAt(x*400/roadHalf,px,open),mixAt(84*depth-42,py,open)];
  }
  function ground(x,z){
    return project(x,0,z);
  }
  function face(points,color,edge,width=1){
    c.beginPath();
    for(const p of points)c.lineTo(...p);
    c.closePath();c.fillStyle=color;c.fill();
    if(edge){c.lineWidth=width;c.strokeStyle=edge;c.stroke()}
  }
  const strip=(x,X,z,Z,color)=>face([ground(x,z),ground(X,z),ground(X,Z),ground(x,Z)],color);
  const stroke=(a,b,color,size)=>line(...a,...b,color,size);
  const pulse=beatKick();
  c.save();
  if(s.shake)c.translate(Math.sin(time*92)*s.shake*23,Math.cos(time*65)*s.shake*14);
  c.save();c.globalAlpha*=open;
  const sky=c.createRadialGradient(0,horizon,0,0,horizon,460);
  sky.addColorStop(0,'#0c5633');sky.addColorStop(.52,'#032014');sky.addColorStop(1,'#000');
  rect(-W/2,-H/2,W,H,0,sky);
  // Concentric vanishing-point gates and passing light strips.
  for(let i=0;i<42;i++){
    const z=3400-((i*809+travel+3400)%3400),side=i%2?1:-1;
    const x=side*(300+i*67%540),y=230-(i*43%430);
    stroke(project(x,y,z),project(x,y,z+180),i%4?'#145c3a':'#36a760',1.5);
  }
  for(let i=6;i>=0;i--){
    const z=i*400+400-((travel+1600)%400);
    const k=focal/(cam+z);
    const gate=[[ -250,0],[-250,242],[-164,326],[164,326],[250,242],[250,0]];
    const pts=gate.map(([x,y])=>project(x,y,z));
    for(let j=1;j<pts.length;j++)stroke(pts[j-1],pts[j],'#115234',Math.max(1,k*3));
    for(const d of [-1,1]){
      stroke(project(d*250,230,z),project(d*250,145,z),green,4*k);
      stroke(project(d*248,244,z),project(d*166,324,z),mint,k*(2+pulse*2));
    }
  }
  c.restore();
  c.save();c.globalAlpha*=smooth(open/.22);
  strip(-roadHalf,roadHalf,near,far,'#03170e');
  if(open<1){
    c.save();c.globalAlpha*=1-open;
    for(const z of [near,far])stroke(ground(-roadHalf,z),ground(roadHalf,z),green,3);
    c.restore();
  }
  c.save();c.globalAlpha*=open;
  strip(lane*spacing-57,lane*spacing+57,near,far,'#07311c');
  for(let i=0;i<41;i++){
    const z=near+i*100+100-((travel+1600)%100);
    stroke(ground(-174,z),ground(174,z),'#125533',1);
    for(const d of [-1,1]){
      strip(d*57,d*59,z,z+51,'#80f8ab');
      strip(d*182,d*198,z,z+55,i%2?'#146d40':'#3eff80');
    }
  }
  c.restore();
  for(const d of [-1,1])stroke(ground(d*174,near),ground(d*174,far),green,3);
  c.restore();
  const goal=cfg.courseLength-s.dist;
  if(goal<2200&&goal>near){
    c.save();c.globalAlpha*=clamp((2200-goal)/500)*open;
    for(let col=0;col<18;col++)for(let row=0;row<3;row++){
      const x=-171+col*19,z=goal+row*19;
      strip(x,x+19,z,z+19,(row+col)%2?paper:'#0c5a31');
    }
    for(const d of [-1,1]){
      stroke(project(174*d,0,goal),project(174*d,265,goal),mint,8);
      stroke(project(187*d,0,goal),project(187*d,265,goal),green,3);
    }
    stroke(project(-174,265,goal),project(174,265,goal),green,9);
    c.restore();
  }
  c.save();c.globalAlpha*=smooth((open-.44)/.56);
  for(let i=s.obstacles.length-1;i>=0;i--){
    const o=s.obstacles[i],z=o.z-travel;
    if(o.passed||z>2850||z< -50)continue;
    const x=o.lane*spacing,low=o.kind==='low',high=o.kind==='high';
    const bottom=high?47:0,top=low?39:high?100:152;
    const left=x-50,right=x+50;
    const front=[project(left,bottom,z),project(right,bottom,z),project(right,top,z),project(left,top,z)];
    const k=focal/(cam+z);
    c.save();c.globalAlpha*=clamp((2850-z)/600);
    strip(left,right,z,z+65,'#64271f');
    if(high)for(const a of [left,right])stroke(project(a,0,z),project(a,bottom,z),coral,k*2);
    const side=x>camX?left:right;
    face([project(side,bottom,z),project(side,top,z),project(side,top,z+62),project(side,bottom,z+62)],'#742f2a',coral);
    face([front[2],front[3],project(left,top,z+62),project(right,top,z+62)],'#ffb298',coral);
    face(front,'#401714',coral,Math.max(1,k*2.6));
    c.translate(...project(x,(top+bottom)/2,z));c.scale(k,k);
    if(low||high){
      for(const a of [-30,0,30])arrowIcon(low?1:2,a,0,10,coral);
    }else{
      for(let j=-3;j<=3;j++)line(-42,j*17+10,42,j*17-10,'#81372b',7);
      line(-16,-16,16,16,paper,6);line(-16,16,16,-16,paper,6);
    }
    c.restore();
  }
  c.restore();
  if(t>3.24&&!hideHero){
    c.save();
    c.globalAlpha*=smooth((t-3.24)/.16);
    const x=lane*spacing;
    // Start the shared leap in the actual finishing lane, even mid-jump.
    const [cx,feet]=project(x,s.height,0);
    const height=114-50*s.fold;
    heroSpot={x:cx,y:feet-height/2,h:height};
    if(s.done&&bridge)bridge.from=heroSpot;
    c.beginPath();c.ellipse(...project(x,0,0),42,10,0,0,tau);c.fillStyle='#001109';c.fill();
    const phase=travel*.023,fold=s.fold;
    const point=(dx,y,z)=>project(x+dx,y+s.height,z);
    const ink=s.shake?coral:paper;
    const lean=(s.lane-s.x)*12;
    const hip=point(0,35-17*fold,0),neck=point(lean,55-27*fold,7+12*fold);
    c.lineCap='round';
    for(const d of [-1,1]){
      const a=Math.sin(phase)*d;
      const foot=point(d*10,5+Math.max(0,-a)*15+s.height*.1,a*19);
      const hand=point(lean+d*21,38-18*fold+a*9,-a*22);
      c.strokeStyle=d<0?mint:ink;
      c.lineWidth=13;c.beginPath();c.moveTo(...hip);
      c.quadraticCurveTo(...point(d*13,20-7*fold,17+a*9),...foot);c.stroke();
      c.lineWidth=11;c.beginPath();c.moveTo(...neck);
      c.quadraticCurveTo(...point(lean+d*26,49-24*fold,a*9),...hand);c.stroke();
    }
    stroke(hip,neck,ink,26+fold*6);
    circle(...point(lean,73-36*fold+2*Math.cos(phase*2),9+14*fold),12,ink);
    if(s.immune)brackets(...neck,84,135,mint);
    c.restore();
  }
  c.restore();
  if(t>=3){
    c.save();c.globalAlpha*=smooth(t-3)*open;
    const progress=s.dist/cfg.courseLength;
    rect(-215,-262,430,22,11,'black');rect(-215,-262,430,22,11,green,2);
    rect(-211,-258,422*.9*progress,14,7,green);
    line(169,-265,169,-237,mint,2);
    rect(-232,243,464,44,22,'#000d');
    caption(window.navigator?.maxTouchPoints?'좌우 밀기  ·  탭으로 점프  ·  아래로 밀어 숙이기':'← →  차선 변경     SPACE  점프     ↓  숙이기',265,paper,19);
    c.restore();
  }
}
