// PROTOTYPE - NOT FOR PRODUCTION
'use strict';

const mazeCfg=window.MAZE_CONFIG;
const mazeRows=mazeCfg.layout.length,mazeCols=mazeCfg.layout[0].length;
const mazeStart={x:mazeCfg.entrance+.5,z:.5};
const mazeExit={x:mazeCols,z:mazeCfg.exitRow+.5};
const mazeGapLeft=flatBar.edge,mazeGapRight=flatBar.cap-flatBar.inset;
const mazeFlatScale=(mazeGapRight-mazeGapLeft)/mazeCols;
const mazeStage={
  id:'maze',name:'3D 미로 탈출',limit:0,space:'3d',
  transition:{enter:'reveal',enterBeats:5,enterUntil:3.45,exit:'align',exitBeats:2,gapReward:mazeCfg.gapReward},
  selectSeconds:2.9,
  anchor:mazeAnchor,create:mazeGame,
  hint:'방향키, WASD 또는 드래그로 이동하세요. 지나온 길이 게이지 색으로 칠해집니다'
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
function mazeAnchor(){
  const camera=mazeCamera(1);
  const [x,y]=camera.project([mazeStart.x,0,mazeStart.z]);
  const height=mazeCfg.playerHeight*camera.cell;
  return [x,y-height/2,height];
}

function mazeGame(){
  const {speed,finishPause,paintSeconds,gapReward,fillSeconds}=mazeCfg;
  const s={player:{...mazeStart},painted:new Map([[mazeCell(mazeCfg.entrance,0),-paintSeconds]]),
    grip:null,clock:0,walk:0,facing:1,moving:0,fill:0,arrived:0,done:false};
  function sway(dt){
    let dx=horizontal(),dz=-vertical();
    if(s.grip&&contact){
      dx=(contact.x-s.grip.x)/mazeCfg.dragRadius;
      dz=(s.grip.y-contact.y)/mazeCfg.dragRadius;
      if(Math.hypot(dx,dz)<.11)dx=dz=0;
    }
    const magnitude=Math.hypot(dx,dz);
    if(!magnitude){s.moving=0;return}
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
    const [px,py]=mazeCamera(1).project([X,.22,Z]);
    burst(px,py,38);
    note(392,.22,.09,587);note(587,.28,.08,784,.1);
  }
  return {
    state:s,
    down(x,y){s.grip={x,y}},up(){s.grip=null},
    update(dt){
      while(dt>0&&!s.done){
        const step=Math.min(dt,1/90);
        s.clock+=step;dt-=step;
        if(s.arrived>0){
          s.arrived=Math.max(0,s.arrived-step);
          s.fill=gapReward*smooth((finishPause-s.arrived)/fillSeconds);
          fx.fill=s.fill;
          if(!s.arrived){s.done=true;finish()}
        }else sway(step);
      }
    },
    render(view){drawMaze(view,s)}
  };
}

function drawMazeStrip(left,fill){
  const {cap,half,inset}=flatBar,edge=mixAt(mazeGapLeft,mazeGapRight,fill);
  rect(left,-half,cap-left,2*half,29,'#00130b');
  rect(left+inset,-half+inset,edge-left-inset,2*(half-inset),[22,3,3,22],green);
  rect(left,-half,cap-left,2*half,29,green,3);
}

function drawMazeGauge(fill,visibility){
  const width=Math.min(w*.42,285)/scale,height=18/scale,inset=3/scale;
  const x=-w/(2*scale)+18/scale,y=-h/(2*scale)+21/scale;
  const outerWidth=2*flatBar.cap-2*flatBar.inset;
  const filled=(mixAt(mazeGapLeft,mazeGapRight,fill)+flatBar.cap-flatBar.inset)/outerWidth;
  c.save();c.globalAlpha*=visibility;
  rect(x,y,width,height,height/2,'#05130b');
  rect(x+inset,y+inset,(width-2*inset)*filled,height-2*inset,3,green);
  rect(x,y,width,height,height/2,green,1.5/scale);
  c.restore();
}

function mazeRevealAngle(progress){
  const {revealHold,revealEnd}=mazeCfg;
  return smooth((progress-revealHold)/(revealEnd-revealHold));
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

function drawMaze(view,s){
  const leaving=view.phase==='exit',flatTail=.17;
  const open=leaving?smooth((view.progress-flatTail)/(1-flatTail)):
    view.phase==='enter'?mazeRevealAngle(view.progress):view.open;
  const alpha=c.globalAlpha;
  if(!open){
    const settle=leaving?smooth(view.progress/flatTail):smooth(view.progress/.24);
    const left=view.bridged?mixAt(-w/scale,-flatBar.cap,settle):-flatBar.cap;
    drawMazeStrip(left,s.fill);
    return;
  }
  const camera=mazeCamera(open),{project,depth,cell}=camera;
  const bodies=[];
  const floor=(x,z,X,Z,y=0)=>[[x,y,Z],[X,y,Z],[X,y,z],[x,y,z]].map(project);
  const emerged=!leaving||view.hero;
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

  if(emerged&&open>.28){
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
  if(open>.62)drawMazeGauge(s.fill,smooth((open-.62)/.38));
  if(view.hint&&!leaving){
    c.save();c.globalAlpha=alpha*view.hint;
    const compact=w<h;
    const apronEnd=mazeCamera(1).project([mazeCfg.entrance,-.23,-mazeCfg.apron])[1];
    const y=compact?apronEnd+62:Math.min(282,h/scale/2-28);
    const pill=compact?60:42;
    rect(-240,y-pill/2,480,pill,15,'#061c12');
    const touch=window.navigator?.maxTouchPoints>0;
    caption(s.arrived||s.done?'미로 탈출':touch?'드래그로 이동':'방향키 / WASD로 이동',y,mint,compact?30:19);
    c.restore();
  }
}
