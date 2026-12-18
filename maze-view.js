// PROTOTYPE - NOT FOR PRODUCTION
'use strict';

const mazeEyeNear=.055,mazeEyeFar=15;
const mazeEyeFloor=[];
for(let z=-mazeCfg.apron;z<mazeRows;z++)for(let x=0;x<mazeCols+mazeCfg.apron;x++){
  if(mazeWalkable(x,z))mazeEyeFloor.push([x,z]);
}

/** Return the first wall along a camera ray. The distance is measured in camera depth. */
function castMazeWall(x,z,dx,dz){
  const stepX=Math.sign(dx),stepZ=Math.sign(dz);
  const deltaX=dx?Math.abs(1/dx):Infinity,deltaZ=dz?Math.abs(1/dz):Infinity;
  let col=Math.floor(x),row=Math.floor(z);
  let crossX=dx?(dx<0?x-col:col+1-x)*deltaX:Infinity;
  let crossZ=dz?(dz<0?z-row:row+1-z)*deltaZ:Infinity;
  while(Math.min(crossX,crossZ)<=mazeEyeFar){
    const side=crossX<crossZ,depth=side?crossX:crossZ;
    if(side){col+=stepX;crossX+=deltaX}else{row+=stepZ;crossZ+=deltaZ}
    if(mazeWalkable(col,row))continue;
    const along=side?z+dz*depth:x+dx*depth;
    return {depth,side,seam:along-Math.floor(along)};
  }
  return null;
}

function mazeFloorCamera(p,sin,cos,focal,horizon,eye){
  return function projectFloor(points){
    // Clip against the near plane before projecting a tile that passes under the player.
    const vertices=points.map(([x,z])=>[(x-p.x)*cos-(z-p.z)*sin,(x-p.x)*sin+(z-p.z)*cos]);
    const clipped=[];
    for(let i=0;i<vertices.length;i++){
      const a=vertices[i],b=vertices[(i+1)%vertices.length];
      const aVisible=a[1]>=mazeEyeNear,bVisible=b[1]>=mazeEyeNear;
      if(aVisible)clipped.push(a);
      if(aVisible!==bVisible)clipped.push([mixAt(a[0],b[0],(mazeEyeNear-a[1])/(b[1]-a[1])),mazeEyeNear]);
    }
    return clipped.map(([x,depth])=>[x*focal/depth,horizon+eye*focal/depth]);
  };
}

function drawMazeEyes(s){
  const p=s.player,W=w/scale,H=h/scale;
  const sin=Math.sin(s.yaw),cos=Math.cos(s.yaw);
  const focal=clamp(W*.71,H*.3,H*.69);
  const stride=Math.sin(s.walk*.53)*s.moving;
  const eye=mazeCfg.eyeHeight+stride*.018,horizon=H*(s.look-.16)+stride*3;
  const sky=c.createLinearGradient(0,-H/2,0,H/2);
  sky.addColorStop(0,'#020806');sky.addColorStop(.49,'#112c1e');sky.addColorStop(1,'#061910');
  c.fillStyle=sky;c.fillRect(-W/2,-H/2,W,H);

  const projectFloor=mazeFloorCamera(p,sin,cos,focal,horizon,eye);
  for(const [x,z] of mazeEyeFloor){
    const points=projectFloor([[x+.012,z+.012],[x+.988,z+.012],[x+.988,z+.988],[x+.012,z+.988]]);
    if(points.length<3)continue;
    const ink=(x+z)%2?'#0c3622':'#10412a';
    face(points,ink);
    const painted=s.painted.get(mazeCell(x,z));
    if(painted===undefined)continue;
    const age=smooth((s.clock-painted)/mazeCfg.paintSeconds);
    const range=Math.hypot(x+.5-p.x,z+.5-p.z);
    c.save();c.globalAlpha*=age*Math.max(.51,1-range*.075);
    face(points,green);
    c.restore();
  }
  const gate=mazeExit;
  const pad=projectFloor([[gate.x-.16,gate.z-.47],[gate.x+.16,gate.z-.47],
    [gate.x+.16,gate.z+.47],[gate.x-.16,gate.z+.47]]);
  if(pad.length>=3)face(pad,'#65e6a0');

  const rays=Math.min(460,Math.ceil(w/2)),step=W/rays;
  const edge=i=>Math.round(i*canvas.width/rays)*W/canvas.width-W/2;
  const wallHeight=mazeCfg.corridorHeight;
  const shadeAt=depth=>.28+.72/(1+depth*.33);
  for(let i=0;i<rays;i++){
    const x=edge(i),width=edge(i+1)-x,u=((i+.5)*step-W/2)/focal;
    const dx=sin+cos*u,dz=cos-sin*u;
    const hit=castMazeWall(p.x,p.z,dx,dz);
    if(hit){
      const depth=Math.max(mazeEyeNear,hit.depth),y=horizon+eye*focal/depth;
      const size=wallHeight*focal/depth,top=y-size;
      const shade=shadeAt(depth)*(hit.side?.72:1);
      const seam=hit.seam<.015||hit.seam>.985;
      c.fillStyle=seam?'#0a2117':`rgb(${18*shade} ${85*shade} ${54*shade})`;
      c.fillRect(x,top,width,size);
      c.fillStyle=`rgb(${51*shade} ${197*shade} ${110*shade})`;
      c.fillRect(x,top,width,Math.max(1,2/depth));
      c.fillRect(x,y-1,width,1.5);
      c.fillStyle=`rgb(${19*shade} ${114*shade} ${67*shade})`;
      c.fillRect(x,top+size*.43,width,Math.max(1,1.7/depth));
    }
    const depth=dx?(gate.x-p.x)/dx:0;
    if(depth<=mazeEyeNear||depth>=Math.min(hit?.depth??mazeEyeFar,mazeEyeFar))continue;
    const z=Math.abs(p.z+dz*depth-gate.z);
    if(z>.49)continue;
    const y=horizon+eye*focal/depth,size=wallHeight*.96*focal/depth,top=y-size;
    c.fillStyle=z>.44?paper:green;
    c.fillRect(x,top,width,z>.36?size:size*.12);
    if(z<=.36){
      c.fillStyle='#40ff7015';
      c.fillRect(x,top+size*.12,width,size*.88);
    }
  }

  const vignette=c.createRadialGradient(0,-H*.06,Math.min(W,H)*.22,0,0,Math.hypot(W,H)*.57);
  vignette.addColorStop(0,'#0000');vignette.addColorStop(1,'#0009');
  c.fillStyle=vignette;c.fillRect(-W/2,-H/2,W,H);
}

function drawMazeControls(s){
  const touch=window.navigator?.maxTouchPoints>0;
  const y=(h/2-38)/scale,height=37/scale;
  const width=Math.min(w-24,touch?314:335)/scale;
  rect(-width/2,y-height/2,width,height,13/scale,'#02150ee8');
  caption(s.arrived?'미로 탈출':touch?'왼쪽 드래그 이동 · 오른쪽 드래그 시점':
    'WASD 이동 · 마우스 시점 · 클릭으로 커서 고정',y,mint,14/scale);
  if(touch&&s.grip?.type==='move'&&contact){
    const {x,y}=s.grip,r=mazeCfg.dragRadius;
    const dx=contact.x-x,dy=contact.y-y,f=Math.min(1,r/Math.max(1,Math.hypot(dx,dy)));
    circle(x,y,r,'#0a3827ba');
    circle(x+dx*f,y+dy*f,r*.29,mint);
  }
}
