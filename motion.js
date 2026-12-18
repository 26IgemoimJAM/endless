'use strict';

// The figure uses a 100-unit standing height. The origin is between its feet.
// Hand and foot targets stay in this space even when the torso leans or dips.
const paper='#eaffef';
const mixAt=(a,b,t)=>a+(b-a)*t;
const easeOut=t=>1-(1-clamp(t))**3;
const clockBeat=()=>((time-epoch)*bpm/60);
const beatKick=()=>Math.pow(.5+.5*Math.cos(clockBeat()*tau),4);
let heroSpot=null;

function pictogram(x,y,height,pose={}){
  const {dir=1,color=paper,run=0,phase=0,jump=0,lean=0,crouch=0,arms,outline=0}=pose;
  const stride=Math.cos(phase), lift=Math.sin(phase);
  const bob=run*(3*lift*lift-2)+crouch;
  const hip=[0,-45+bob], shoulder=[lean+run*10,-67+bob];
  const head=[shoulder[0]+lean*.34+run*5,-90+bob];
  const legs=[],hands=[];
  for(const side of [-1,1]){
    const reach=stride*side, forward=(reach+1)/2;
    const swing=Math.max(0,-side*lift);
    const kneeX=mixAt(9*side+crouch*.72,-3+forward*16+18*swing,run);
    const kneeY=mixAt(-24+crouch*.55,-22-6*forward-12*swing,run);
    const footX=mixAt(side*16,reach*25-10*swing,run);
    const footY=-5-run*(Math.max(0,-reach)*15+14*swing+jump*5);
    legs.push([hip,[kneeX,kneeY],[footX,footY]]);
    if(arms){
      const arm=arms[(side+1)/2];
      hands.push([shoulder,arm.slice(0,2),arm.slice(2)]);
    }else{
      // The arms trail the opposite stride. Keep the bent elbow visible
      // behind the torso when the feet pass each other.
      const swingArm=side*Math.cos(phase-.33), passing=1-Math.abs(swingArm);
      hands.push([shoulder,
        [shoulder[0]+mixAt(side*17,-swingArm*23-11*passing,run),shoulder[1]+mixAt(8,9-9*swingArm+7*passing,run)],
        [shoulder[0]+mixAt(side*22,2-swingArm*36+15*passing,run),shoulder[1]+mixAt(26,18-9*passing,run)]]);
    }
  }
  c.save();c.translate(x,y);c.scale(dir*height/100,height/100);
  c.lineJoin='round';c.lineCap='round';
  function paint(ink,extra){
    function stroke(points,width){
      c.beginPath();
      for(const [px,py] of points)c.lineTo(px,py);
      c.lineWidth=width+extra;c.strokeStyle=ink;c.stroke();
    }
    for(const leg of legs){
      stroke(leg,12);
      const [px,py]=leg[2];
      rect(px-5-extra/2,py-5-extra/2,18+extra,10+extra,[4,9,1,3],ink);
    }
    stroke([hip,shoulder],22);
    for(const arm of hands)stroke(arm,9.6);
    circle(head[0],head[1],9.4+extra/2,ink);
  }
  if(outline)paint('#001208',outline);
  paint(color,0);
  c.restore();
}

// Remember the last rendered pose in stage coordinates, including board scaling
// and seesaw rotation. The next bridge takes off from that exact location.
function hero(x,y,height,pose={}){
  if(bridge&&(mode==='change'&&bridge.at>=.32||mode==='opening'&&bridge.at<3.05))return;
  const matrix=c.getTransform();
  if(matrix&&(!bridge||bridge.at<=.2)){
    const k=scale*Math.min(devicePixelRatio,2);
    heroSpot={x:(matrix.a*x+matrix.c*(y-height/2)+matrix.e-canvas.width/2)/k,
      y:(matrix.b*x+matrix.d*(y-height/2)+matrix.f-canvas.height/2)/k,
      h:height*Math.hypot(matrix.a,matrix.b)/k};
    if(bridge)bridge.from=heroSpot;
  }
  c.save();
  if(bridge)c.globalAlpha*=mode==='change'?clamp((.32-bridge.at)/.12):clamp((bridge.at-3.05)/.28);
  pictogram(x,y,height,pose);
  c.restore();
}

// Graphic accents shared by the targets, impact frames and moving platforms.
function chevrons(x,y,angle,size,color,count=3){
  c.save();c.translate(x,y);c.rotate(angle);
  c.lineCap='square';c.lineJoin='miter';
  const alpha=c.globalAlpha;
  for(let i=0;i<count;i++){
    const wave=.5+.5*Math.cos(clockBeat()*tau-i*1.25);
    c.globalAlpha=alpha*(.24+.76*wave);
    c.beginPath();c.moveTo(0,-size);c.lineTo(size,0);c.lineTo(0,size);
    c.lineWidth=size*.42;c.strokeStyle=color;c.stroke();
    c.translate(size*1.65,0);
  }
  c.restore();
}
function brackets(x,y,width,height,color,arm=10){
  for(const dx of [-1,1])for(const dy of [-1,1]){
    const a=x+dx*width/2,b=y+dy*height/2;
    c.beginPath();c.moveTo(a-dx*arm,b);c.lineTo(a,b);c.lineTo(a,b-dy*arm);
    c.strokeStyle=color;c.lineWidth=3;c.stroke();
  }
}
function flashLines(x,y,t,r,color){
  if(t<=0||t>=1)return;
  c.save();c.translate(x,y);c.globalAlpha*=1-t*t;
  for(let i=0;i<12;i++){
    c.rotate(tau/12);
    const tip=r*(i%2?.8:1.15);
    line(0,tip*easeOut(t*.75),0,tip*easeOut(t+.2),color,i%2?2:4);
  }
  c.restore();
}
function streaks(x,y,w,height,color,t){
  c.save();
  for(let j=0;j<7;j++){
    const p=(j*.39+t*(1+(j%3)*.21))%1;
    const a=x-w*p,b=y+height*((j*3%7)/6-.5);
    c.save();c.globalAlpha*=.72*Math.sin(p*Math.PI);
    line(a,b,a-w*.24,b,color,j%2?1:2.5);
    c.restore();
  }
  c.restore();
}
