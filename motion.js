'use strict';

// The figure uses a 100-unit standing height. The origin is between its feet.
// Hand and foot targets stay in this space even when the torso leans or dips.
const paper='#eaffef';
const mixAt=(a,b,t)=>a+(b-a)*t;
const easeOut=t=>1-(1-clamp(t))**3;
const clockBeat=()=>((time-epoch)*bpm/60);
const beatKick=()=>Math.pow(.5+.5*Math.cos(clockBeat()*tau),4);
let heroSpot=null;

// A negative stretch compresses the body. The first rebound is strong, then
// each oscillation decays to rest. Sampling by time also freezes it on pause.
function rebound(t){
  return t<0||t>=1?0:-Math.cos(t*3.5*Math.PI)*(1-t)**2.6;
}
function leapShape(t){
  const p=clamp(t);
  return .36*Math.sin(3*Math.PI*p)-.18*Math.cos(tau*p);
}

function bridgeStretch(t){
  if(t<.32)return -.4*easeOut(t/.32);
  if(t<2)return leapShape((t-.32)/1.68)+.23*rebound((t-.32)/.58);
  if(t<3)return leapShape(t-2)+.27*rebound((t-2)/.64);
  return .41*rebound(t-3);
}

function pictogram(x,y,height,pose={}){
  const {dir=1,color=paper,run=0,phase=0,jump=0,lean=0,crouch=0,stance=0,arms,outline=0}=pose;
  const stride=Math.cos(phase),lift=Math.sin(phase);
  const stretch=clamp(pose.stretch??0,-.42,.4);
  // Widen the silhouette as the spine shortens. Only the body deforms;
  // world-space grip points and the foot that carries the weight stay put.
  const wide=(1+stretch)**-.74,limbScale=Math.sqrt(wide);
  const dip=crouch+run*(3*lift*lift-2);
  const hip=[-lean*.06,-45*(1+stretch*.82)+dip*.7];
  const shoulder=[lean+run*10,-67*(1+stretch)+dip];
  const headX=shoulder[0]+lean*.34+run*5;
  const legs=[],hands=[];
  for(const side of [-1,1]){
    const reach=stride*side,forward=(reach+1)/2;
    const swing=Math.max(0,-side*lift);
    const kneeX=mixAt((10+stance*.52)*side+crouch*.65,-4+forward*18+19*swing,run)+side*(wide-1)*13;
    const kneeY=mixAt(-23+crouch*.48,-22-6*forward-12*swing,run)-14*stretch;
    const footX=mixAt(side*(16+stance),reach*25-10*swing,run);
    const footY=-6*limbScale-run*(Math.max(0,-reach)*15+14*swing+jump*5);
    legs.push([hip,[kneeX,kneeY],[footX,footY]]);
    if(arms){
      const [ex,ey,hx,hy]=arms[(side+1)/2];
      const overhead=clamp((shoulder[1]-hy-16)/22);
      hands.push([shoulder,[ex*wide+side*overhead*7,ey-28*stretch],[hx,hy]]);
    }else{
      const swingArm=side*Math.cos(phase-.33),passing=1-Math.abs(swingArm);
      const elbow=[shoulder[0]+wide*mixAt(side*18,-swingArm*24-11*passing,run),
        shoulder[1]+mixAt(8,9-9*swingArm+7*passing,run)];
      const hand=[shoulder[0]+wide*mixAt(side*24,2-swingArm*36+15*passing,run),
        shoulder[1]+mixAt(27,18-9*passing,run)+stretch*18];
      hands.push([shoulder,elbow,hand]);
    }
  }

  c.save();c.translate(x,y);c.scale(dir*height/100,height/100);
  c.lineJoin='round';c.lineCap='round';
  function paint(ink,extra){
    c.strokeStyle=c.fillStyle=ink;
    // A single smooth curve passes close to the bend instead of drawing
    // two rigid segments. The ankle rolls directly into the rounded toe.
    function limb([start,bend,end],width,leg=false){
      const [sx,sy]=start,[bx,by]=bend,[ex,ey]=end;
      c.beginPath();c.moveTo(sx,sy);
      c.bezierCurveTo(mixAt(sx,bx,.8),mixAt(sy,by,.8),bx,by,
        leg?mixAt(bx,ex,.82):ex,leg?mixAt(by,ey,.82):ey);
      if(leg)c.quadraticCurveTo(ex,ey,ex+7,ey);
      c.lineWidth=width*limbScale+extra;
      c.stroke();
    }
    for(const leg of legs)limb(leg,12,true);
    for(const arm of hands)limb(arm,9.8);
    const [sx,sy]=shoulder,[hx,hy]=hip;
    const radius=11*wide+extra/2,base=radius*.93;
    c.beginPath();c.moveTo(sx-radius,sy);
    c.bezierCurveTo(sx-radius,sy-14,sx+radius,sy-14,sx+radius,sy);
    c.bezierCurveTo(sx+radius,sy+8,hx+base,hy-8,hx+base,hy);
    c.bezierCurveTo(hx+base,hy+13,hx-base,hy+13,hx-base,hy);
    c.bezierCurveTo(hx-base,hy-8,sx-radius,sy+8,sx-radius,sy);
    c.fill();
    const ry=9.6*(1+stretch*.42);
    c.beginPath();
    c.ellipse(headX,sy-13-ry,9.6*wide**.46+extra/2,ry+extra/2,0,0,tau);
    c.fill();
  }
  if(outline)paint('#001208',outline);
  paint(color,0);
  c.restore();
}

// Remember the last rendered pose in stage coordinates, including board scaling
// and seesaw rotation. The next bridge takes off from that exact location.
function hero(x,y,height,pose={}){
  if(bridge&&(mode==='change'&&bridge.at>=.32||mode==='opening'&&bridge.at<3.24))return;
  const matrix=c.getTransform();
  if(matrix&&(!bridge||bridge.at<=.32)){
    const k=scale*Math.min(devicePixelRatio,2);
    heroSpot={x:(matrix.a*x+matrix.c*(y-height/2)+matrix.e-canvas.width/2)/k,
      y:(matrix.b*x+matrix.d*(y-height/2)+matrix.f-canvas.height/2)/k,
      h:height*Math.hypot(matrix.a,matrix.b)/k};
    if(bridge)bridge.from=heroSpot;
  }
  const pulse=.065-.16*beatKick()+.035*Math.sin(clockBeat()*tau);
  const entry=mode==='opening' ? .31*rebound(fx.detail*.55) : .31*rebound(elapsed*3+.55);
  const stretch=bridge?bridgeStretch(bridge.at):
    (pose.stretch??0)+(pulse+entry)*(pose.bounce??1);
  c.save();
  if(bridge&&mode==='opening')c.globalAlpha*=clamp((bridge.at-3.24)/.16);
  pictogram(x,y,height,{...pose,stretch});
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
