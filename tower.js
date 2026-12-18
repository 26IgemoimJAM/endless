// PROTOTYPE - NOT FOR PRODUCTION
'use strict';

// The character waits on a small lift that follows the camera while building.
const liftY=222;
const towerStage={
  id:'tower',name:'계단 탑 쌓기',limit:window.TOWER_CONFIG.limit,space:'3d',
  transition:{enter:'stand',exit:'lie',enterBeats:4,enterUntil:3.4,exitBeats:2},
  selectSeconds:1.5,timerY:280,anchor:[0,liftY-35,70],create:towerGame,
  hint:'탑을 도는 큐브를 잡아 점선 자리로 끌어 계단을 짓고, 완성되면 클릭이나 스페이스를 연타해 올라가세요'
};

// Section n faces the camera after n+1 quarter turns. Steps rise to the right.
const quarter=Math.PI/2;
const towerYaw=section=>quarter*(section+1);
// Step -1 is the platform at the foot of the stair. Fractions lie between two steps.
const stepAngle=(cfg,i)=>towerYaw(0)+((i+.5)/cfg.steps-.5)*quarter;
const stepCentre=(cfg,i)=>barPoint(stepAngle(cfg,i),cfg.radius+cfg.stepDepth/2,(i+1)*cfg.stepRise);
function sectionCentre(cfg,section){
  return barPoint(towerYaw(section),cfg.radius+cfg.stepDepth/2,(section+.5)*cfg.steps*cfg.stepRise);
}
// A slice of a ring around the bar, with each face clockwise from outside.
function ringFaces(mid,half,r,R,low,y){
  const turns=[-1,-1/3,1/3,1].map(t=>mid+half*t),back=[...turns].reverse();
  const at=(list,r,y)=>list.map(a=>barPoint(a,r,y));
  const a=turns[0],b=back[0];
  return [
    {side:'top',points:[...at(turns,r,y),...at(back,R,y)]},
    {side:'bottom',points:[...at(back,r,low),...at(turns,R,low)]},
    {side:'inner',points:[...at(back,r,y),...at(turns,r,low)]},
    {side:'outer',points:[...at(turns,R,y),...at(back,R,low)]},
    {side:'right',points:[barPoint(b,R,y),barPoint(b,r,y),barPoint(b,r,low),barPoint(b,R,low)]},
    {side:'left',points:[barPoint(a,r,y),barPoint(a,R,y),barPoint(a,R,low),barPoint(a,r,low)]}
  ];
}
function stepFaces(cfg,i,depth){
  const y=(i+1)*cfg.stepRise;
  return ringFaces(stepAngle(cfg,i),quarter/cfg.steps/2,cfg.radius,cfg.radius+depth,y-cfg.stepThick,y);
}
const shieldFaces=(cfg,s,o)=>ringFaces(o.angle,cfg.shieldAngle,cfg.shieldRadius-cfg.shieldDepth/2,
  cfg.shieldRadius+cfg.shieldDepth/2,s.eye+o.height-cfg.shieldHeight/2,s.eye+o.height+cfg.shieldHeight/2);
// Where something in orbit appears, and whether it is on our side of the bar.
function orbitSpot(cfg,s,camera,o){
  const r='id' in o?cfg.orbitRadius:cfg.shieldRadius;
  const [x,y,k]=camera.project(barPoint(o.angle,r,s.eye+o.height+(o.bob||0)));
  return {x,y,k,front:Math.cos(o.angle-camera.yaw)>0};
}

function towerGame(){
  const cfg=window.TOWER_CONFIG,total=cfg.sections*cfg.steps;
  const s={phase:'build',clock:0,built:0,since:Array(total).fill(Infinity),hold:0,
    yaw:towerYaw(0),eye:cfg.stepRise*cfg.steps/2+40,out:0,
    cursor:{x:0,y:-60,shown:false},grabbed:null,byKey:false,flying:null,throwT:0,
    misses:0,shake:0,climbed:0,speed:0,join:0,done:false,
    cubes:Array.from({length:cfg.sections},(_,i)=>({id:i,angle:i*tau/cfg.sections+.35,
      height:cfg.cubeHeights[i],ox:0,oy:0,spin:i*.9,tilt:i*.7})),
    shields:cfg.shields.map(o=>({...o})),hurry:1};
  function orbit(dt){
    const camera=towerCamera(cfg,s);
    // Come round faster while every cube that is left hides behind the bar.
    const waiting=s.cubes.length&&!s.grabbed&&!s.cubes.some(q=>orbitSpot(cfg,s,camera,q).front);
    s.hurry=mixAt(s.hurry,waiting?cfg.orbitHurry:1,Math.min(1,5*dt));
    for(const o of s.shields){
      o.angle+=o.speed*dt;
      Object.assign(o,orbitSpot(cfg,s,camera,o));
    }
    for(const cube of s.cubes){
      cube.spin+=1.9*dt;cube.tilt+=1.15*dt;
      if(cube===s.grabbed)continue;
      cube.angle+=cfg.orbitSpeed*s.hurry*dt;
      cube.bob=9*Math.sin(s.clock*1.7+cube.id*1.15);
      const ease=Math.exp(-7*dt);
      cube.ox*=ease;cube.oy*=ease;
      const spot=orbitSpot(cfg,s,camera,cube);
      Object.assign(cube,spot,{x:spot.x+cube.ox,y:spot.y+cube.oy});
    }
  }
  orbit(0);

  // A red block covers every cube it passes. Nothing behind the bar counts.
  function pick(x,y){
    const camera=towerCamera(cfg,s);
    for(const o of s.shields){
      if(!o.front)continue;
      const points=shieldFaces(cfg,s,o).flatMap(f=>f.points.map(camera.project));
      const xs=points.map(p=>p[0]),ys=points.map(p=>p[1]);
      if(x>Math.min(...xs)-4&&x<Math.max(...xs)+4&&y>Math.min(...ys)-4&&y<Math.max(...ys)+4)return {shield:o};
    }
    let best=null,distance=Math.max(cfg.grabRadius,26/scale);
    for(const cube of s.cubes){
      const d=Math.hypot(cube.x-x,cube.y-y);
      if(!cube.front||d>=distance)continue;
      best={cube};distance=d;
    }
    return best;
  }
  function grab(x,y){
    if(s.phase!=='build'||s.grabbed||s.flying||s.hold>0)return;
    s.throwT=1;
    const hit=pick(x,y);
    if(hit?.shield){
      s.misses++;s.shake=.28;
      burst(x,y,12);note(150,.2,.09,60,0,'triangle');
      return;
    }
    s.grabbed=hit?.cube||null;
    note(hit?270:190,.12,.06,hit?540:150);
  }
  function drop(near){
    const cube=s.grabbed;
    s.grabbed=null;s.byKey=false;
    if(!near){
      // Glide back to the orbit from wherever it was let go.
      const spot=orbitSpot(cfg,s,towerCamera(cfg,s),cube);
      cube.ox=cube.x-spot.x;cube.oy=cube.y-spot.y;
      return;
    }
    s.cubes.splice(s.cubes.indexOf(cube),1);
    s.flying={...cube,sx:cube.x,sy:cube.y,t:0};
  }
  function climb(){
    if(s.phase==='ready')s.phase='climb';
    if(s.phase!=='climb')return;
    s.speed=Math.min(cfg.climbTop,s.speed+cfg.climbPush);
    const pitch=2**(s.speed/cfg.climbTop);
    note(220*pitch,.1,.05,330*pitch);
  }
  function build(dt){
    const keyed=horizontal()||vertical();
    if(contact){s.cursor.x=contact.x;s.cursor.y=contact.y;s.cursor.shown=false}
    else if(keyed){
      s.cursor.shown=true;
      s.cursor.x=clamp(s.cursor.x+horizontal()*cfg.cursorSpeed*dt,-470,470);
      s.cursor.y=clamp(s.cursor.y+vertical()*cfg.cursorSpeed*dt,-270,210);
    }
    const slot=towerCamera(cfg,s).project(sectionCentre(cfg,Math.min(s.built,cfg.sections-1)));
    if(s.grabbed){
      const cube=s.grabbed,follow=Math.min(1,cfg.followResponse*dt);
      cube.x=mixAt(cube.x,s.cursor.x,follow);cube.y=mixAt(cube.y,s.cursor.y,follow);
      cube.k=mixAt(cube.k,cfg.buildZoom*1.1,follow);
      const away=Math.hypot(cube.x-slot[0],cube.y-slot[1]),dy=Math.abs(cube.y-slot[1]);
      const wall=cfg.radius*cfg.buildZoom+cfg.wallMargin;
      if(away<cfg.snapDistance||Math.abs(cube.x)<wall&&dy<cfg.wallHeight)drop(true);
      else if(!contact&&!s.byKey)drop(away<cfg.dropDistance||Math.abs(cube.x)<wall*1.2&&dy<cfg.dropDistance);
    }
    if(s.flying){
      const f=s.flying;
      f.t=Math.min(1,f.t+cfg.flySpeed*dt);
      const e=smooth(f.t);
      f.x=mixAt(f.sx,slot[0],e);f.y=mixAt(f.sy,slot[1],e)-34*Math.sin(Math.PI*e);
      if(f.t===1){
        for(let k=0;k<cfg.steps;k++)s.since[s.built*cfg.steps+k]=s.clock+k*cfg.popDelay;
        s.flying=null;s.built++;s.hold=cfg.holdSeconds;
        burst(slot[0],slot[1],22);note(330*2**(s.built/6),.26,.09);
      }
    }else if(s.hold>0){
      // Stay on the new steps for a moment, then turn to the next side.
      s.hold=Math.max(0,s.hold-dt);
      if(!s.hold){
        if(s.built===cfg.sections)s.phase='ready';
        note(196,.3,.05,392);
      }
    }
  }
  function ascend(dt){
    s.out=Math.min(1,s.out+cfg.zoomOutSpeed*dt);
    s.join=Math.min(1,s.join+dt/cfg.joinSeconds);
    if(s.join<1)return;
    s.speed*=Math.exp(-cfg.climbDrag*dt);
    if(contact||downKey('Space','Enter','ArrowUp','KeyW'))s.speed=Math.max(s.speed,cfg.climbSpeed);
    // Too slow for another step: finish the one in progress and stand on it.
    const settling=s.speed<cfg.settleSpeed,end=settling?Math.ceil(s.climbed):total;
    const before=Math.floor(s.climbed+.08);
    s.climbed=Math.min(end,s.climbed+Math.max(s.speed,cfg.settleSpeed)*Math.sqrt(rate)*dt);
    const now=Math.floor(s.climbed+.08);
    if(now>before)note(262*2**(now/cfg.steps/3),.12,.05);
    if(s.climbed>=total){s.done=true;finish()}
  }
  function step(dt){
    s.clock+=dt;
    s.shake=Math.max(0,s.shake-dt);
    s.throwT=Math.max(0,s.throwT-6*dt);
    orbit(dt);
    if(s.phase==='build')build(dt);
    if(s.phase==='climb')ascend(dt);
    // Building faces the open section. The climb follows the character, a full lap later.
    const building=s.phase==='build',level=building?s.built-(s.hold>0?1:0):0;
    const facing=building?towerYaw(level):stepAngle(cfg,s.climbed-1)+tau;
    // Turn faster with the character, so a sprint stays on our side of the bar.
    const turn=1-Math.exp(-(cfg.turnResponse+.7*s.speed)*dt);
    s.yaw=mixAt(s.yaw,facing,turn);
    s.eye=mixAt(s.eye,(level+.5)*cfg.steps*cfg.stepRise+40,turn);
    fx.fill=.9*(.4*s.built/cfg.sections+.6*s.climbed/total);
  }
  return {
    state:s,cursor:'grab',pick,
    down(x,y){
      s.cursor.x=x;s.cursor.y=y;s.cursor.shown=false;
      if(s.grabbed&&s.byKey){s.byKey=false;return}
      if(s.phase==='build')grab(x,y);else climb();
    },
    key(code){
      if(s.phase!=='build'){
        if(accept(code)||code==='ArrowUp'||code==='KeyW')climb();
      }else if(accept(code)){
        s.cursor.shown=true;
        // A second press lets go, wherever the cube is.
        if(s.byKey){s.byKey=false;return}
        grab(s.cursor.x,s.cursor.y);
        s.byKey=!!s.grabbed;
      }
    },
    update(dt){
      while(dt>0&&!s.done){const h=Math.min(dt,1/120);step(h);dt-=h}
    },
    render(view){drawTower(s,view,cfg)}
  };
}

function towerCamera(cfg,s,view={phase:'play',progress:1}){
  const out=smooth(s.out),fit=clamp((h/scale-120)/(cfg.top+70),.6,1.1);
  return barCamera(cfg,view,{yaw:s.yaw,eye:mixAt(s.eye,cfg.top/2,out),
    eyeY:mixAt(0,-28,out),zoom:mixAt(cfg.buildZoom,fit,out)});
}

// A spinning block in screen space, shaded like the steps.
function towerCube(x,y,half,spin,tilt,tone=''){
  const cy=Math.cos(spin),sy=Math.sin(spin),cx=Math.cos(tilt),sx=Math.sin(tilt);
  const faces=boxFaces(-half,half,-half,half,-half,half).map(f=>({...f,flat:f.points.map(([a,b,d])=>{
    const u=a*cy+d*sy,v=-a*sy+d*cy,p=b*cx-v*sx,q=b*sx+v*cx,k=320/(320+q);
    return [x+u*k,y-p*k];
  })}));
  for(const f of faces){
    if(facing(f.flat)<=0)continue;
    const end=f.side==='top'||f.side==='bottom';
    const side=f.side==='left'||f.side==='right';
    if(tone==='far')face(f.flat,end?'#146936':side?'#083e1e':'#0f5a2f','#237f44',1.5);
    else if(tone==='hot')face(f.flat,end?paper:mint,green,2);
    else face(f.flat,end?mint:side?'#1d9d4a':green,'#0a4324',2);
  }
}

function drawTower(s,view,cfg){
  const leaving=view.phase==='exit',playing=view.phase==='play';
  const camera=towerCamera(cfg,s,view);
  const {project}=camera,alpha=c.globalAlpha;
  // Steps fold back into the walls before the bar lies down.
  const open=leaving?1-smooth((1-view.progress)/.3):smooth((view.progress-.6)/.35);
  c.save();
  if(s.shake)c.translate(Math.sin(time*92)*s.shake*26,Math.cos(time*65)*s.shake*16);

  // Light strips slide past as the bar turns.
  c.save();c.globalAlpha=alpha*camera.zoom*.8;
  for(let i=0;i<30;i++){
    const depth=.5+i%3*.3;
    const x=((i*197-s.yaw*210*depth)%1200+1200)%1200-600;
    const y=((i*211+s.eye*depth)%760+760)%760-380;
    line(x,y,x,y+26+i%4*15,i%5?'#115234':'#36a760',i%3?1.5:3);
  }
  c.restore();

  const platforms=[];
  const limb=Math.cos(camera.limb(cfg.radius));
  for(let i=-1;i<s.since.length;i++){
    const grow=i<0?1:clamp((s.clock-s.since[i])*cfg.popSpeed);
    if(grow<=0||!open)continue;
    const used=i<0||s.climbed>=i+1-.08;
    // A little overshoot as each step slides out of the wall.
    const pop=open*(1-(1-grow)**3+.18*Math.sin(Math.PI*grow));
    platforms.push({k:project(stepCentre(cfg,i))[2],level:Math.abs((i+1)*cfg.stepRise-s.eye),
      ahead:Math.cos(stepAngle(cfg,i)-camera.yaw)>limb,draw(){
        const [top,outer,side,edge]=grow<1?[paper,mint,green,mint]
          :used?[mint,green,'#1d9d4a',paper]:[green,'#0f5a2f','#083e1e',mint];
        for(const f of stepFaces(cfg,i,cfg.stepDepth*pop)){
          const flat=f.points.map(project);
          if(facing(flat)>0)face(flat,f.side==='top'?top:f.side==='outer'?outer:side,edge,f.side==='top'?1:2);
        }
      }});
  }
  platforms.sort((a,b)=>a.k-b.k||b.level-a.level);
  const shown=playing?1:leaving?0:view.hero;
  function floating(front){
    if(s.phase!=='build'||!shown)return;
    c.save();c.globalAlpha=alpha*shown;
    const all=[...s.cubes.filter(q=>q!==s.grabbed),...s.shields]
      .map(o=>({o,spot:orbitSpot(cfg,s,camera,o)})).filter(q=>q.spot.front===front);
    // The outer ring is drawn last in front of the bar and first behind it.
    const ring=o=>Number('id' in o!==front);
    all.sort((a,b)=>ring(a.o)-ring(b.o)||a.spot.k-b.spot.k);
    for(const {o,spot} of all){
      if('id' in o){
        towerCube(spot.x+o.ox,spot.y+o.oy,cfg.cubeHalf*spot.k,o.spin,o.tilt,front?'':'far');
        continue;
      }
      for(const f of shieldFaces(cfg,s,o)){
        const flat=f.points.map(project);
        if(facing(flat)<=0)continue;
        const broad=f.side==='outer'||f.side==='inner';
        face(flat,front?broad?'#401714':f.side==='top'?'#ffb298':'#742f2a':broad?'#26100e':'#42201c',
          front?coral:'#81372b',front?2.6:1.5);
        if(!broad)continue;
        // Paint the cross on the curved face, so it turns with the block.
        const r=cfg.shieldRadius+(f.side==='outer'?1:-1)*cfg.shieldDepth/2;
        const mark=(a,b)=>project(barPoint(o.angle+a*cfg.shieldAngle,r,s.eye+o.height+b*cfg.shieldHeight)).slice(0,2);
        const ink=front?paper:'#81372b',thick=6*spot.k;
        line(...mark(-.25,-.24),...mark(.25,.24),ink,thick);
        line(...mark(-.25,.24),...mark(.25,-.24),ink,thick);
      }
    }
    c.restore();
  }
  // Orbit and stair both pass behind the bar and come round in front of it again.
  floating(false);
  for(const p of platforms)if(!p.ahead)p.draw();
  drawBarWalls(cfg,camera);
  // The bar fills up with every step that is climbed.
  const level=s.climbed*cfg.stepRise;
  drawBarFill(cfg,camera,view,level);
  drawBarFrame(cfg,camera);
  const edge=camera.limb(cfg.radius);
  c.save();c.globalAlpha=alpha*camera.solid;c.setLineDash([10,9]);
  strokePath(barArc(camera,cfg.radius,cfg.goal,-edge,edge),level>=cfg.goal?'#0a4324':mint,2.5);
  c.setLineDash([]);c.restore();

  if(s.phase==='build'&&s.built<cfg.sections&&!s.hold&&!s.flying&&open&&!leaving){
    // Outline the steps that the next cube turns into.
    c.save();c.setLineDash([6,5]);
    for(let k=0;k<cfg.steps;k++){
      const wave=.5+.5*Math.cos(clockBeat()*tau-k*.8);
      c.globalAlpha=alpha*open*(.45+.55*wave);
      for(const f of stepFaces(cfg,s.built*cfg.steps+k,cfg.stepDepth)){
        const flat=f.points.map(project);
        if((f.side==='top'||f.side==='outer')&&facing(flat)>0)face(flat,f.side==='top'?'#40ff7030':'#40ff7018',mint,2);
      }
    }
    c.restore();
  }
  for(const p of platforms)if(p.ahead)p.draw();
  floating(true);

  if(s.grabbed){
    c.save();c.globalAlpha=alpha*shown;
    const slot=project(sectionCentre(cfg,s.built));
    const near=Math.hypot(s.grabbed.x-slot[0],s.grabbed.y-slot[1])<cfg.dropDistance;
    c.save();c.setLineDash([8,6]);c.lineDashOffset=-time*48;
    line(s.grabbed.x,s.grabbed.y,slot[0],slot[1],near?paper:mint,2);c.restore();
    brackets(slot[0],slot[1],96+8*beatKick(),80+8*beatKick(),near?paper:green,16);
    c.restore();
  }

  // The same green rope as in the first game pulls the cubes in.
  const target=s.grabbed||s.flying;
  const handY=liftY-78;
  if(playing&&s.phase==='build'&&(target||s.throwT)){
    const end=target||s.cursor,sag=Math.sin(time*30)*(target?5:12);
    c.save();c.lineCap='round';c.globalAlpha=alpha*(target?1:s.throwT);
    c.beginPath();c.moveTo(0,handY);
    c.quadraticCurveTo(end.x*.35+sag,(handY+end.y)/2+26,end.x,end.y);
    c.strokeStyle='#021a10';c.lineWidth=11;c.stroke();
    c.strokeStyle=s.shake?coral:green;c.lineWidth=7;c.stroke();
    c.restore();
    if(target)towerCube(target.x,target.y,cfg.cubeHalf*target.k*(s.flying?1-.45*s.flying.t:1),target.spin,target.tilt,'hot');
  }
  if(playing&&s.phase==='build'&&s.cursor.shown&&!s.grabbed)
    brackets(s.cursor.x,s.cursor.y,62,62,paper,14);

  // Wait on the lift, hop over to the foot of the stair, then walk around the bar.
  const climbing=s.phase==='climb';
  const part=s.climbed%1,foot=project(stepCentre(cfg,s.climbed-1));
  const size=cfg.playerHeight*foot[2];
  let x=foot[0],feet=foot[1]-size*.3*Math.sin(Math.PI*part),tall=Math.max(size,40);
  const lift=climbing?1-smooth(s.join*1.4):1;
  if(lift&&!leaving){
    c.save();c.globalAlpha=alpha*lift*smooth((view.progress-.75)/.25);
    rect(-46,liftY,92,6,2,mint);
    for(const d of [-1,1])chevrons(d*62,liftY+3,d<0?Math.PI:0,5,green,2);
    c.restore();
  }
  const j=climbing?smooth(s.join):0;
  x*=j;feet=mixAt(liftY,feet,j)-90*Math.sin(Math.PI*j);tall=mixAt(70,tall,j);
  const reach=s.grabbed||s.flying||s.throwT>0;
  if(!leaving||view.hero){
    c.save();
    // During a bridge hero() itself fades in at the landing.
    if(!view.bridged)c.globalAlpha=alpha*view.hero;
    const sprint=climbing&&playing?clamp((s.speed-5)/6):0;
    if(sprint)streaks(x-tall*.25,feet-tall*.5,tall*1.5*sprint,tall*.7,mint,time*5);
    hero(x,feet,tall,{dir:target&&target.x<0?-1:1,outline:5,color:s.shake?coral:paper,
      run:climbing&&(part||j<1)?1:0,phase:s.climbed*Math.PI,jump:climbing&&j<1?1:0,
      lean:reach&&target?clamp(Math.abs(target.x)/40,0,9):9*sprint,bounce:climbing&&part?.2:.6,
      arms:reach?[[-13,-86,-5,-112],[15,-86,5,-114]]:null});
    c.restore();
  }

  if(s.phase==='ready'&&playing)chevrons(0,liftY-104-8*beatKick(),-quarter,11,mint,3);
  if(view.hint&&!leaving){
    c.save();c.globalAlpha=alpha*view.hint;
    rect(-262,236,524,56,20,'#000d');
    const touch=window.navigator?.maxTouchPoints;
    caption(s.phase==='build'?'큐브를 잡아 점선 자리로 끌기   '+s.built+' / '+cfg.sections
      :touch?'연타할수록 빨리 오르기':'클릭 또는 SPACE 연타할수록 빨리 오르기',258,paper,19);
    c.restore();
  }
  c.restore();
}
