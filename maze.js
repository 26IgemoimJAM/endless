// PROTOTYPE - NOT FOR PRODUCTION
'use strict';

const mazeCfg=window.MAZE_CONFIG;
const mazeRows=mazeCfg.layout.length,mazeCols=mazeCfg.layout[0].length;
const mazeStart={x:mazeCfg.entrance+.5,z:.5};
const mazeExit={x:mazeCols,z:mazeCfg.exitRow+.5};
const mazeGapLeft=flatBar.edge,mazeGapRight=flatBar.cap-flatBar.inset;
const mazeFlatScale=(mazeGapRight-mazeGapLeft)/mazeCols;
const mazeStage={
  id:'maze',name:'3D 미로 탈출',limit:mazeCfg.limit,space:'3d',
  transition:{enter:'reveal',enterBeats:5,enterUntil:3.65,exit:'align',exitBeats:2,gapReward:mazeCfg.gapReward},
  selectSeconds:2.9,
  anchor:[(mazeGapLeft+mazeGapRight)/2,0,55],create:mazeGame,
  hint:'1인칭 미로. WASD로 이동하고 마우스로 시점을 돌리세요. 터치는 왼쪽으로 이동, 오른쪽으로 시점을 돌립니다'
};

function mazeWalkable(x,z){
  if(z<0)return z>=-mazeCfg.apron&&x===mazeCfg.entrance;
  if(x>=mazeCols)return x<mazeCols+mazeCfg.apron&&z===mazeCfg.exitRow;
  if(z>=mazeRows)return false;
  return mazeCfg.layout[z][x]==='.';
}

const mazeCell=(x,z)=>z*(mazeCols+mazeCfg.apron)+x;

function mazeClear(x,z){
  const r=mazeCfg.radius;
  for(let row=Math.floor(z-r);row<=Math.floor(z+r);row++){
    for(let col=Math.floor(x-r);col<=Math.floor(x+r);col++){
      if(mazeWalkable(col,row))continue;
      const dx=x-clamp(x,col,col+1),dz=z-clamp(z,row,row+1);
      if(dx*dx+dz*dz<r*r)return false;
    }
  }
  return true;
}

function mazeCamera(open){
  const yaw=mazeCfg.yaw*open,pitch=mazeCfg.pitch*open;
  const sin=Math.sin(yaw),cos=Math.cos(yaw),rise=Math.sin(pitch),height=Math.cos(pitch);
  const width=w/scale,viewHeight=h/scale;
  const depthSpan=mazeRows+2*mazeCfg.apron;
  const fit=Math.min((width-(w<h?40:130))/(mazeCols+mazeCfg.apron*.64+depthSpan*.24),
    (viewHeight-134)/(depthSpan*.77+mazeCols*.18),77);
  const k=mixAt(mazeFlatScale,fit,open);
  const offsetX=mixAt((mazeGapLeft+mazeGapRight)/2,0,open);
  const offset=mixAt(mazeCfg.wallHeight*mazeFlatScale-flatBar.half,3,open);
  const frontOffset=mazeRows/2*rise*cos*(1-open)**2;
  return {
    cell:k,depth:(x,z)=>(z-mazeRows/2)*cos-(x-mazeCols/2)*sin,
    project([x,y,z]){
      const X=x-mazeCols/2,Z=z-mazeRows/2;
      return [offsetX+(X*cos+Z*sin)*k,offset-((Z*cos-X*sin)*rise+y*height+frontOffset)*k];
    }
  };
}
function mazeFigure(x,z){
  const camera=mazeCamera(1);
  const [px,py]=camera.project([x,0,z]);
  const height=mazeCfg.playerHeight*camera.cell;
  return [px,py-height/2,height];
}

function mazeGame(){
  const {speed,finishPause,paintSeconds,gapReward,fillSeconds,turnSpeed,lookSensitivity}=mazeCfg;
  const s={player:{...mazeStart},painted:new Map([[mazeCell(mazeCfg.entrance,0),-paintSeconds]]),
    grip:null,clock:0,walk:0,facing:1,moving:0,yaw:0,look:0,fill:0,arrived:0,done:false};
  function look(dx,dy){
    if(s.arrived||s.done||!Number.isFinite(dx)||!Number.isFinite(dy))return;
    s.yaw=(s.yaw+dx*lookSensitivity)%(Math.PI*2);
    s.look=clamp(s.look-dy*lookSensitivity*.32,-.23,.23);
  }
  function unlockCursor(){
    if(document.pointerLockElement===canvas)document.exitPointerLock();
  }
  function sway(dt){
    const turn=Number(downKey('ArrowRight'))-Number(downKey('ArrowLeft'));
    if(turn)s.yaw=(s.yaw+turn*turnSpeed*dt)%(Math.PI*2);
    let side=Number(downKey('KeyD'))-Number(downKey('KeyA'));
    let forward=Number(downKey('KeyW','ArrowUp'))-Number(downKey('KeyS','ArrowDown'));
    if(s.grip?.type==='move'&&contact){
      side=(contact.x-s.grip.x)/mazeCfg.dragRadius;
      forward=(s.grip.y-contact.y)/mazeCfg.dragRadius;
      if(Math.hypot(side,forward)<.11)side=forward=0;
    }
    const magnitude=Math.hypot(side,forward);
    if(!magnitude){s.moving=0;return}
    const sin=Math.sin(s.yaw),cos=Math.cos(s.yaw);
    const dx=cos*side+sin*forward,dz=cos*forward-sin*side;
    const move=speed*dt/Math.max(1,magnitude);
    const {x,z}=s.player;
    let X=x+dx*move,Z=z+dz*move;
    if(!mazeClear(X,Z)){
      if(!mazeClear(X,z))X=x;
      if(!mazeClear(X,Z))Z=z;
    }
    const traveled=Math.hypot(X-x,Z-z);
    s.moving=clamp(traveled/(speed*dt));
    if(!traveled)return;
    const screenX=(X-x)*Math.cos(mazeCfg.yaw)+(Z-z)*Math.sin(mazeCfg.yaw);
    s.facing=Math.sign(screenX)||s.facing;
    s.walk+=traveled*12;
    Object.assign(s.player,{x:X,z:Z});
    const cell=mazeCell(Math.floor(X),Math.floor(Z));
    if(!s.painted.has(cell))s.painted.set(cell,s.clock);
    if(X<mazeExit.x+.24)return;
    s.arrived=finishPause;s.moving=0;
    unlockCursor();
    burst(0,-h/scale*.16,26);
    note(392,.22,.09,587);note(587,.28,.08,784,.1);
  }
  return {
    state:s,look,pause:unlockCursor,timerDone:()=>s.arrived>0||s.done,drawEntryHero:drawMazeEntryHero,
    down(x,y,pointerType){
      if(pointerType==='mouse'){
        if(!s.arrived&&!s.done&&document.pointerLockElement!==canvas){
          canvas.requestPointerLock?.()?.catch(()=>{});
        }
        return;
      }
      s.grip={x,y,type:pointerType==='touch'&&x<0?'move':'look'};
    },
    move(x,y){
      const grip=s.grip;
      if(grip?.type!=='look')return;
      look(x-grip.x,y-grip.y);
      Object.assign(grip,{x,y});
    },
    up(){s.grip=null},
    update(dt){
      while(dt>0&&!s.done){
        const step=Math.min(dt,1/90);
        s.clock+=step;dt-=step;
        if(s.arrived>0){
          s.arrived=Math.max(0,s.arrived-step);
          s.fill=gapReward*smooth((finishPause-s.arrived)/fillSeconds);
          fx.fill=s.fill;
          if(!s.arrived){
            const [x,y,h]=mazeFigure(s.player.x,s.player.z);
            heroSpot={x,y,h};s.done=true;finish();
          }
        }else sway(step);
      }
    },
    render(view){renderMaze(view,s)}
  };
}

function drawMazeStrip(left,fill){
  const {cap,half,inset}=flatBar,edge=mixAt(mazeGapLeft,mazeGapRight,fill);
  rect(left,-half,cap-left,2*half,29,'#00130b');
  rect(left+inset,-half+inset,edge-left-inset,2*(half-inset),[22,3,3,22],green);
  rect(left,-half,cap-left,2*half,29,green,3);
}

function drawMazeGauge(fill,visibility,seconds=null){
  const width=Math.min(w*.42,285)/scale,height=18/scale,inset=3/scale;
  const x=-w/(2*scale)+18/scale,y=-h/(2*scale)+21/scale;
  const outerWidth=2*flatBar.cap-2*flatBar.inset;
  const filled=(mixAt(mazeGapLeft,mazeGapRight,fill)+flatBar.cap-flatBar.inset)/outerWidth;
  c.save();c.globalAlpha*=visibility;
  rect(x,y,width,height,height/2,'#05130b');
  rect(x+inset,y+inset,(width-2*inset)*filled,height-2*inset,3,green);
  rect(x,y,width,height,height/2,green,1.5/scale);
  if(seconds!==null){
    const badgeWidth=108/scale,badgeHeight=25/scale,top=y+height+7/scale;
    const ink=seconds<=mazeCfg.timeWarning?coral:mint;
    rect(x,top,badgeWidth,badgeHeight,8/scale,'#05130bee');
    caption('남은 시간 '+Math.ceil(seconds)+'초',top+badgeHeight/2,ink,14/scale,x+badgeWidth/2);
  }
  c.restore();
}

function mazeEntryZoom(progress){
  const {revealHold,revealEnd}=mazeCfg;
  return smooth((progress-revealHold)/(revealEnd-revealHold));
}

// The same figure leaves the previous course, runs along the bar and enters the gap.
function drawMazeEntryHero(transition){
  const {at,from,enter}=transition;
  const takeoff=.32,touchdown=2.08;
  if(at<takeoff)return;
  const span=landAt-enter.at,progress=(at-enter.at)/span;
  const inside=smooth((progress-mazeCfg.revealHold)/.23);
  const opacity=1-smooth((inside-.59)/.41);
  if(opacity<=0)return;
  const ground=-flatBar.half,standing=62;
  const landX=clamp(from.x-112,-290,78);
  const flight=clamp((at-takeoff)/(touchdown-takeoff));
  const runEnds=enter.at+span*mazeCfg.revealHold;
  const stride=clamp((at-touchdown)/(runEnds-touchdown));
  const gateX=(mazeGapLeft+mazeGapRight)/2;
  const runTo=mazeGapLeft-18;
  const x=at<touchdown?mixAt(from.x,landX,smooth(flight)):
    mixAt(mixAt(landX,runTo,stride),gateX,inside)*(1-mazeEntryZoom(progress));
  const landingY=ground-13;
  const feet=at<touchdown?mixAt(from.y+from.h/2,landingY,flight)-48*Math.sin(Math.PI*flight):
    mixAt(mixAt(landingY,ground,smooth(stride/.32)),flatBar.half-9,inside);
  const height=at<touchdown?mixAt(from.h,standing,flight):mixAt(standing,29,inside);
  c.save();c.globalAlpha*=opacity;
  pictogram(x,feet,height,{dir:at<touchdown?Math.sign(landX-from.x)||1:1,
    jump:Math.sin(Math.PI*flight),run:1,phase:at<touchdown?flight*2.2:2.2+stride*23+inside*5,
    lean:5,stretch:at<touchdown?.16*Math.sin(Math.PI*flight):.24*rebound((at-touchdown)/.24),
    color:paper,outline:4});
  c.restore();
}

// Project the original flat bar onto the slab's front face as the camera turns.
function drawMazeFront(project,top,bottom,open,fill){
  const {cap,half,edge}=flatBar;
  const [x,y]=project([0,top,0]),[X,Y]=project([mazeCols,top,0]),[u,v]=project([0,bottom,0]);
  const width=mazeGapRight-mazeGapLeft;
  const a=(X-x)/width,b=(Y-y)/width,d=(u-x)/(2*half),e=(v-y)/(2*half);
  c.save();c.globalAlpha*=1-smooth((open-.24)/.7);
  c.transform(a,b,d,e,x-a*edge+d*half,y-b*edge+e*half);
  drawMazeStrip(-cap,fill);
  c.restore();
}

function drawMazeEntry(view,s){
  const zoom=mazeEntryZoom(view.progress);
  const {cap,half,inset}=flatBar,W=w/scale,H=h/scale;
  const left=view.bridged?mixAt(-W,-cap,smooth(view.progress/.24)):-cap;
  if(zoom<1){
    c.save();
    c.globalAlpha*=1-smooth((zoom-.35)/.65);
    drawMazeStrip(left,s.fill);
    c.restore();
  }
  if(!zoom)return;
  // The gap is the window into the corridor. Its edges move out of frame as we enter.
  const x=mixAt(mazeGapLeft,-W/2-2,zoom),X=mixAt(mazeGapRight,W/2+2,zoom);
  const y=mixAt(-half+inset,-H/2-2,zoom),round=mixAt(28,2,zoom);
  c.save();
  c.beginPath();c.roundRect(x,y,X-x,-2*y,[2,round,round,2]);c.clip();
  c.translate((x+X)/2,0);
  const magnify=mixAt(1.17,1,zoom);
  c.scale(magnify,magnify);drawMazeEyes(s);
  c.restore();
  if(zoom<1){
    c.save();c.globalAlpha*=1-smooth((zoom-.48)/.52);
    rect(x,y,X-x,-2*y,[2,round,round,2],green,2);
    c.restore();
  }
  const showHud=smooth((zoom-.68)/.32);
  if(showHud)drawMazeGauge(s.fill,showHud);
}

function renderMaze(view,s){
  if(view.phase==='enter'){drawMazeEntry(view,s);return}
  const leaving=view.phase==='exit',flatTail=.17;
  const open=leaving?smooth((view.progress-flatTail)/(1-flatTail)):1;
  const eyes=leaving?smooth((view.progress-.72)/.28):1;
  if(eyes<1)drawMazeExit(view,s,open,flatTail);
  if(eyes>0){
    c.save();c.globalAlpha*=eyes;
    drawMazeEyes(s);
    if(!leaving)drawMazeControls(s);
    c.restore();
  }
  if(open>.62){
    const seconds=leaving?null:Math.max(0,limit-elapsed);
    drawMazeGauge(s.fill,smooth((open-.62)/.38),seconds);
  }
}

function drawMazeExit(view,s,open,flatTail){
  if(!open){
    const settle=smooth(view.progress/flatTail);
    const left=view.bridged?mixAt(-w/scale,-flatBar.cap,settle):-flatBar.cap;
    drawMazeStrip(left,s.fill);
    return;
  }
  const camera=mazeCamera(open),{project,depth,cell}=camera;
  const bodies=[];
  const floor=(x,z,X,Z,y=0)=>[[x,y,Z],[X,y,Z],[X,y,z],[x,y,z]].map(project);
  function box(x,X,y,Y,z,Z,palette,edge){
    for(const f of boxFaces(x,X,y,Y,z,Z)){
      const points=f.points.map(project);
      if(facing(points)>0)face(points,palette[f.side]||palette.side,edge,1);
    }
  }
  function body(x,z,draw){bodies.push({depth:depth(x,z),draw})}
  function floorTile(x,z,color){
    const points=floor(x+.017,z+.017,x+.983,z+.983,.008);
    const painted=s.painted.get(mazeCell(x,z));
    face(points,color);
    if(painted===undefined)return;
    const fill=smooth((s.clock-painted)/mazeCfg.paintSeconds);
    c.save();c.globalAlpha*=fill;
    face(points,green);
    line(...points[0],...points[1],'#a1ffc086',1.15);
    c.restore();
  }

  c.save();
  const slab={top:'#06170f',side:'#04140c',front:'#0f2d1c',right:'#103923'};
  const trim='#36a760';
  const barTop=mazeCfg.wallHeight*(1-smooth(open/.83));
  const base=barTop-mixAt(2*flatBar.half/cell,barTop+.26,smooth(open/.86));
  box(0,mazeCols,base,0,0,mazeRows,slab,trim);
  const entrance=mazeCfg.entrance,exitRow=mazeCfg.exitRow;
  box(entrance,entrance+1,-.23,0,-mazeCfg.apron,0,slab,trim);
  for(let z=-mazeCfg.apron;z<0;z++)floorTile(entrance,z,'#103923');
  box(mazeCols,mazeCols+mazeCfg.apron,-.23,0,exitRow,exitRow+1,slab,trim);
  for(let x=mazeCols;x<mazeCols+mazeCfg.apron;x++)floorTile(x,exitRow,'#103923');
  const wallTop=mazeCfg.wallHeight;
  const walls={top:'#176139',front:'#0a3521',left:'#092b1a',right:'#10482a',side:'#0b2f1d'};
  for(let z=0;z<mazeRows;z++)for(let x=0;x<mazeCols;x++){
    if(!mazeWalkable(x,z)){
      body(x+.5,z+.5,()=>{
        box(x,x+1,0,wallTop,z,z+1,walls,'#134c30');
        const corners=[[x,wallTop,z],[x+1,wallTop,z],[x+1,wallTop,z+1],[x,wallTop,z+1]];
        const outside=[z===0||mazeWalkable(x,z-1),x===mazeCols-1||mazeWalkable(x+1,z),
          z===mazeRows-1||mazeWalkable(x,z+1),x===0||mazeWalkable(x-1,z)];
        outside.forEach((visible,i)=>{
          if(visible)line(...project(corners[i]),...project(corners[(i+1)%4]),'#4cdd84',1.75);
        });
      });
    }else{
      floorTile(x,z,(x+z)%2?'#0b2d1d':'#0e3823');
    }
  }
  const {x:gateX,z:gateZ}=mazeExit;
  face(floor(gateX-.11,gateZ-.46,gateX+.12,gateZ+.46,.022),mint,'#34a96b');
  const near=smooth((2.5-Math.abs(s.player.x-gateX)-Math.abs(s.player.z-gateZ))/.9);
  const gatePalette={top:mint,side:'#217246',left:green};
  const gateHeight=mixAt(mazeCfg.wallHeight,1.08,smooth(open/.65));
  const postDepth=.09*smooth(open/.28);
  body(gateX,gateZ,()=>{
    for(const z of [gateZ-.48,gateZ+.34])box(gateX-postDepth,gateX+postDepth,0,gateHeight,z,z+.14,gatePalette,'#235b42');
    box(gateX-postDepth,gateX+postDepth,gateHeight*.84,gateHeight,gateZ-.48,gateZ+.48,gatePalette,'#235b42');
    if(near<1)box(gateX-.04,gateX+.04,gateHeight*.81*near,gateHeight*.81,gateZ-.34,gateZ+.34,
      {top:'#38aa63',side:'#164834',left:'#15432d'},'#43b772');
  });

  if(view.hero&&open>.28){
    const p=s.player,size=mazeCfg.playerHeight*cell;
    body(p.x,p.z,()=>{
      const [x,y]=project([p.x,0,p.z]);
      c.save();
      c.globalAlpha*=view.hero;
      c.beginPath();c.ellipse(x,y,size*.33,size*.12,0,0,Math.PI*2);
      c.fillStyle='#061e13b5';c.fill();
      hero(x,y,size,{dir:s.facing,run:s.moving,phase:s.walk,lean:3+7*s.moving,bounce:.3,outline:4});
      c.restore();
    });
  }
  bodies.sort((a,b)=>b.depth-a.depth).forEach(o=>o.draw());
  if(open<.94)drawMazeFront(project,barTop,base,open,s.fill);
  c.restore();
}
