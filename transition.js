'use strict';

/* Transitions between the loading bar and the 3D games.

   A 3D stage only names the styles it wants:
     transition:{
       enter:'stand',   coming from another game
       again:'unfold',  repeating the same game (defaults to enter)
       exit:'fold',
       enterBeats:2, enterUntil:3,   extra beats, spread over bridge time 2..until
       exitBeats:0                   extra beats, spread over bridge time 0..1
     }
   A bridge runs from 0 to 4: fold 0..1, fly 1..2, unfold 2..3 and land by 4. */
const enterStyles={
  // The bar turns upright, then the course takes over from exactly that bar.
  stand:{at:2.54,solid:true},
  // The flat bar fades while the course opens from the same strip.
  unfold:{at:2.35,solid:false},
  // The course owns the horizontal bar and raises the camera over its front wall.
  reveal:{at:2.59,camera:true}
};
const exitStyles={
  // The course closes into a flat strip and the bar fades in.
  fold:{solid:false},
  // Keep the maze's bar visible while its camera returns to the front.
  align:{solid:true,camera:true},
  // The course itself turns and lies down as the bar.
  lie:{solid:true}
};
const landAt=3.24;
// Where track() leaves the standing bar: cap, green edge and half its width.
const standingBar={top:-240,front:145,half:42};
// Where track() draws the flat bar at 90%: cap, green edge and half its height.
const flatBar={cap:400,edge:316,half:42,inset:5};

// Map a clock in beats to bridge time, stretching only the turns.
function bridgeTiming(exit=0,enter=0,until=3){
  const span=until-2;
  return {beats:4+exit+enter,at(clock){
    if(clock<1+exit)return clock/(1+exit);
    const p=clock-2-exit;
    if(p<0)return clock-exit;
    return p<span+enter?2+p*span/(span+enter):clock-exit-enter;
  }};
}
// Everything a bridge needs to know about the games on either side.
function planTransition(from,to){
  const out=is3D(from)?from.transition:null,into=is3D(to)?to.transition:null;
  const style=into&&(from===to&&into.again||into.enter);
  const enter=into?enterStyles[style]:null;
  const course=into?to.create():null;
  course?.enter?.(style);
  return {enter,exit:out?exitStyles[out.exit]:null,course,
    gapReward:out?.gapReward??0,
    stands:!!enter?.solid,
    timing:bridgeTiming(out?.exitBeats,enter?.solid||enter?.camera?into.enterBeats:0,into?.enterUntil)};
}

/* Every render gets the same view:
     phase     'enter', 'play' or 'exit'
     progress  0 is the bar and 1 the open course, linear in time
     open      the same, eased
     bridged   false while playing or opening from the menu
     hero,hint opacity of the character and the controls
     lead      seconds left before play starts */
function courseView(phase,progress,t,extra){
  return {phase,progress,open:smooth(progress),bridged:false,
    hero:smooth((t-landAt)/.16),hint:smooth(t-3),lead:0,...extra};
}
// Playing, or opening from the menu while detail runs 0..1.
function stageView(detail){
  const t=4*detail;
  return courseView(detail<1?'enter':'play',clamp(t/landAt),t);
}
// The course visible at this point of a bridge, or null while only the bar is.
function bridgeView(b,changing,from,to,current){
  const t=b.at;
  if(b.exit&&changing&&t<1){
    const progress=b.exit.solid?1-t:clamp((1-t)/.68);
    return {course:current,stage:from,solid:b.exit.solid,
      view:courseView('exit',progress,t<.32?4:0,{bridged:true,hint:1})};
  }
  if(!b.course||t<b.enter.at)return null;
  const progress=clamp((t-b.enter.at)/(landAt-b.enter.at));
  return {course:b.course,stage:to,solid:b.enter.solid||b.enter.camera,
    view:courseView('enter',progress,t,{bridged:true,lead:b.remaining})};
}

/* Courses on a floor: the bar outline for a point at projected depth k. k maps near to
   the bottom edge and far to the cap; front is the edge of the green part. */
function barFloor(style,x,half,k,{near,far,front}){
  if(style!=='stand'){
    // Interpolate in projected depth so lane markings stay on the road.
    const depth=(k-far)/(near-far);
    return [x*flatBar.cap/half,2*flatBar.half*depth-flatBar.half];
  }
  const {top,front:edge}=standingBar;
  const y=k<=front?mixAt(top,edge,(k-far)/(front-far))
    :mixAt(edge,h/scale/2+130,(k-front)/(near-front));
  return [x*standingBar.half/half,y];
}

/* Courses around the bar: a cylinder {radius,top,goal} standing on the y axis, with y up
   from the green part. Seen flat, a cylinder is exactly the rectangle of the bar. The
   camera starts there, turns to look.yaw, and on the way out turns a quarter more and
   lies down with the goal on the 90% mark. look={yaw,eye,eyeY,zoom} is used in play. */
const barLens=760,barBottom=-4000;
// A point at this angle faces the camera when yaw is the same.
const barPoint=(angle,r,y)=>[r*Math.sin(angle),y,-r*Math.cos(angle)];
function barCamera(bar,view,look){
  const R=bar.radius;
  const leaving=view.phase==='exit',enter=view.progress,exit=1-enter;
  const zoom=leaving?1-smooth((exit-.12)/.6):smooth((enter-.25)/.75);
  const solid=leaving?1-smooth((exit-.4)/.35):smooth(enter/.35);
  const yaw=leaving?look.yaw+Math.PI/2*smooth(exit/.72):look.yaw*smooth((enter-.1)/.75);
  const roll=leaving?Math.PI/2*smooth((exit-.45)/.55):0;
  const along=leaving?(flatBar.cap-flatBar.edge)/(bar.top-bar.goal)
    :(standingBar.front-standingBar.top)/bar.top;
  const sx=mixAt((leaving?flatBar:standingBar).half/R,look.zoom,zoom);
  const sy=mixAt(along,look.zoom,zoom);
  const eye=mixAt(leaving?bar.goal-flatBar.edge/along:0,look.eye,zoom);
  const eyeY=mixAt(leaving?0:standingBar.front,look.eyeY,zoom);
  const cy=Math.cos(yaw),sn=Math.sin(yaw),cr=Math.cos(roll),sr=Math.sin(roll);
  return {yaw,solid,zoom,sx,
    // Half the angle of the wall in sight: a right angle when flat, less up close.
    limb:r=>Math.acos(r*solid/(barLens+R*solid)),
    project([x,y,z]){
      const k=barLens/(barLens+solid*(R-x*sn+z*cy));
      const px=(x*cy+z*sn)*sx*k,py=eyeY+(eye-y)*sy*k;
      return [px*cr-py*sr,px*sr+py*cr,k*look.zoom];
    }};
}
// Part of a level circle, from and to measured from the direction of the camera.
function barArc(camera,r,y,from,to,count=32){
  return Array.from({length:count+1},(_,i)=>
    camera.project(barPoint(camera.yaw+mixAt(from,to,i/(count||1)),r,y)));
}
function strokePath(points,color,width){
  c.beginPath();
  for(const [x,y] of points)c.lineTo(x,y);
  c.strokeStyle=color;c.lineWidth=width;c.stroke();
}
// The visible half of the wall below a height, with light falling from the left.
function drawBarBody(camera,r,y,color,shade){
  const edge=camera.limb(r),rim=barArc(camera,r,y,-edge,edge);
  const body=[...barArc(camera,r,barBottom,-edge,-edge,0),...rim,...barArc(camera,r,barBottom,edge,edge,0)];
  face(body,color);
  if(!shade||!camera.solid)return rim;
  const [x,top]=rim[0],[X,Top]=rim[rim.length-1];
  const tone=c.createLinearGradient(x,top,X,Top);
  for(let i=0;i<=12;i++){
    const angle=Math.asin(i/6-1);
    tone.addColorStop(i/12,'rgb(0 22 11 / '+shade*camera.solid*(1-Math.cos(angle+.45))+')');
  }
  face(body,tone);
  return rim;
}
function drawBarWalls(bar,camera){
  const {radius:R,top}=bar,{solid}=camera;
  face(barArc(camera,R,top,0,tau,48),'black');
  drawBarBody(camera,R,top,'black',0);
  if(!solid)return;
  c.save();c.globalAlpha*=solid;
  drawBarBody(camera,R,top,'#07301a',.62);
  // Level rings and ribs on the far wall show through the open front.
  const edge=camera.limb(R);
  for(let i=1;i<10;i++)strokePath(barArc(camera,R,top*i/10,edge,tau-edge),'#0f4628',1.5);
  for(let i=0;i<12;i++){
    const angle=i*tau/12;
    if(Math.cos(angle-camera.yaw)>Math.cos(edge))continue;
    strokePath([camera.project(barPoint(angle,R,barBottom)),camera.project(barPoint(angle,R,top))],'#0f4628',1.5);
  }
  c.restore();
}
// The filled part starts as the floor and reaches the goal by the time the bar leaves.
function drawBarFill(bar,camera,view,filled=0){
  const {solid,sx}=camera;
  const level=view.phase==='exit'?mixAt(filled,bar.goal,smooth((1-view.progress)/.45)):filled;
  const r=bar.radius-mixAt(5/sx,5,solid);
  const rim=drawBarBody(camera,r,level,green,.5);
  if(!solid)return;
  c.save();c.globalAlpha*=solid;
  const surface=barArc(camera,r,level,0,tau,48);
  // Seen from above the circle runs the other way round than from below.
  if(facing(surface)<0)face(surface,mint);
  strokePath(rim,paper,2);
  c.restore();
}
// The near edges become the frame of the loading bar.
function drawBarFrame(bar,camera){
  const {radius:R,top}=bar,edge=camera.limb(R);
  for(const angle of [-edge,edge])
    strokePath([...barArc(camera,R,barBottom,angle,angle,0),...barArc(camera,R,top,angle,angle,0)],green,3);
  strokePath(barArc(camera,R,top,0,tau,48),green,3);
}
