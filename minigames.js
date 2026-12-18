'use strict';

// Each factory owns one round. The host controls the clock, bar and transitions.
const held=new Set();
let contact=null;
const controlCodes=new Set(['Space','Enter','ArrowLeft','ArrowRight','ArrowUp','ArrowDown',
  'KeyA','KeyD','KeyW','KeyS','KeyR','KeyE']);
function clearControls(){held.clear();contact=null}
const downKey=(...codes)=>codes.some(k=>held.has(k));
const accept=k=>k==='Space'||k==='Enter';
const horizontal=()=>Number(downKey('KeyD','ArrowRight'))-Number(downKey('KeyA','ArrowLeft'));
const vertical=()=>Number(downKey('KeyS','ArrowDown'))-Number(downKey('KeyW','ArrowUp'));
const coral='#ff806c', dark='#062815';
const gaugeX=p=>-395+711*p;

function caption(text,y,color=mint,size=23,x=0){
  c.save();c.fillStyle=color;c.textAlign='center';c.textBaseline='middle';
  c.font='bold '+size+'px "Malgun Gothic", sans-serif';
  c.fillText(text,x,y,910);
  c.restore();
}
function ring(x,y,r,color,width=2){
  c.beginPath();c.arc(x,y,r,0,tau);c.strokeStyle=color;c.lineWidth=width;c.stroke();
}
const hammerShaft={x:38,y:-17,length:432,width:124,inset:5,blocks:4,
  start:.065,end:.9,heroX:-105,heroHeight:84,impact:.24,flow:.37,swing:.78,
  patrolPeriod:3.45,patrolMargin:37,hitWindow:25};
const hammerInside=hammerShaft.length-2*hammerShaft.inset;
const hammerCell=hammerInside*(hammerShaft.end-hammerShaft.start)/hammerShaft.blocks;
const hammerScale=()=>portrait?Math.min(1.68,w/scale/540,(h/scale-60)/546):1;
const hammerRow=i=>hammerShaft.y-hammerInside/2+hammerInside*hammerShaft.start+hammerCell*(i+.5);
const hammerPatrolTop=hammerRow(0)-hammerShaft.patrolMargin;
const hammerPatrolBottom=hammerRow(hammerShaft.blocks-1)+hammerShaft.patrolMargin;
// The lift eases into each turnaround and keeps the same cycle at any frame rate.
const hammerPatrolY=t=>mixAt(hammerPatrolTop,hammerPatrolBottom,.5-.5*Math.cos(t*tau/hammerShaft.patrolPeriod));
const hammerAnchor=()=>[hammerShaft.heroX,hammerPatrolTop+3,hammerShaft.heroHeight].map(v=>v*hammerScale());

// Pose values are grip x/y, handle angle, torso lean, dip, then both elbow x/y pairs.
const hammerReady=[-39,-72,-1.05,-3,2,-34,-52,-9,-52];
const hammerFollow=[51,-68,-.62,15,1,27,-56,37,-69];
const hammerPoses=[
  [0,hammerReady],
  [.105,[-48,-76,-1.13,-13,5,-38,-56,-17,-50]],
  [.172,[-13,-52,.13,-5,6,-28,-52,3,-50]],
  [hammerShaft.impact,[42,-53,.02,16,6,21,-47,30,-59]],
  [.39,hammerFollow],
  [.47,hammerFollow],
  [.71,hammerReady]
];
function hammerSwingPose(age){
  for(let i=1;i<hammerPoses.length;i++){
    const [end,to]=hammerPoses[i];
    if(age>end)continue;
    const [start,from]=hammerPoses[i-1],t=(age-start)/(end-start);
    const eased=end===hammerShaft.impact?t**1.35:t*t*(3-2*t);
    return from.map((v,k)=>mixAt(v,to[k],eased));
  }
  return hammerReady;
}
function drawHammerTool(x,y,angle){
  c.save();c.translate(x,y);c.rotate(angle);
  rect(-25,-4,80,8,3,'#738c83');
  rect(-22,-3,75,2,1,'#daebe1');
  rect(-24,-5,37,10,3,'#405b51');
  for(let i=-18;i<13;i+=6)line(i,-3,i-2,3,'#769083',1.5);
  c.translate(54,0);
  // Chamfered steel head with a separate facing edge and a lit rear bevel.
  c.beginPath();c.moveTo(-11,-25);c.lineTo(9,-25);c.lineTo(15,-19);
  c.lineTo(15,19);c.lineTo(9,25);c.lineTo(-11,25);c.lineTo(-16,17);
  c.lineTo(-12,10);c.lineTo(-12,-10);c.lineTo(-16,-17);c.closePath();
  c.fillStyle='#8da69a';c.fill();c.strokeStyle='#263b33';c.lineWidth=2.5;c.stroke();
  c.beginPath();c.moveTo(-11,-23);c.lineTo(7,-23);c.lineTo(9,-16);
  c.lineTo(-13,-16);c.closePath();c.fillStyle='#dce9df';c.fill();
  c.beginPath();c.moveTo(8,-23);c.lineTo(13,-18);c.lineTo(13,18);
  c.lineTo(8,23);c.lineTo(5,16);c.lineTo(5,-16);c.closePath();
  c.fillStyle='#526f62';c.fill();
  rect(-9,-12,10,24,3,'#a7bfb2');
  c.restore();
}
function drawHammerTrail(age){
  const strength=clamp((age-.14)/.075)*(1-clamp((age-.27)/.16));
  if(!strength)return;
  c.save();c.globalAlpha*=strength;
  c.beginPath();c.rect(-57,-87,174*clamp((age-.13)/.12),77);c.clip();
  c.beginPath();c.moveTo(-52,-65);c.bezierCurveTo(-64,-22,49,-19,108,-62);
  c.bezierCurveTo(50,-34,-53,-35,-52,-65);c.closePath();
  c.fillStyle='#77efa258';c.fill();
  c.beginPath();c.moveTo(-49,-57);c.bezierCurveTo(-49,-32,53,-28,108,-62);
  c.lineWidth=1.7;c.strokeStyle='#c1ffd4b0';c.stroke();
  c.restore();
}
function drawHammerFinalImpact(x,y,t){
  if(t<0||t>=1)return;
  const spread=easeOut(t),flash=1-clamp(t/.43);
  c.save();c.translate(x,y);
  if(flash){
    const glow=c.createRadialGradient(0,0,4,0,0,156);
    glow.addColorStop(0,'#ffffff');glow.addColorStop(.18,'#9dffb9b0');glow.addColorStop(1,'#40ff7000');
    c.globalAlpha*=.8*flash;
    c.fillStyle=glow;c.fillRect(-156,-156,312,312);
    c.beginPath();
    for(let i=0;i<20;i++){
      const a=i*tau/20,r=i%2?13:(i%4?56:83)*(1+.38*spread);
      c.lineTo(r*Math.cos(a),r*Math.sin(a));
    }
    c.closePath();c.fillStyle=paper;c.fill();
  }
  c.restore();
  ripple(x,y,.1+.9*t,116);
  ripple(x,y,clamp((t-.1)/.9),171);
}

function hammerGame(){
  const {x,width,inset,blocks,start,end,heroX,heroHeight,impact,flow,swing,hitWindow}=hammerShaft;
  const blockWidth=width-2*inset-4, blockHeight=hammerCell-9;
  let cleared=0,age=swing,travel=0,aligned=false;
  const fill=n=>n===blocks?end:start+(end-start)*n/blocks;
  const inReach=()=>Math.abs(hammerPatrolY(travel)-hammerRow(cleared))<=hitWindow;
  function strike(){
    if(age<swing||cleared===blocks)return;
    aligned=inReach();
    age=0;
  }
  function obstacle(px,py,active,ready=false){
    c.save();c.translate(px,py);
    rect(-blockWidth/2,-blockHeight/2,blockWidth,blockHeight,7,active?'#492328':'#28191c');
    rect(-blockWidth/2,-blockHeight/2,blockWidth,blockHeight,7,ready?mint:active?coral:'#6f3f42',ready?3.5:active?2.5:1.5);
    for(const side of [-1,1]){
      const edge=side*(blockWidth/2-12);
      for(const y of [-blockHeight/2+12,blockHeight/2-12])circle(edge,y,2.8,active?'#ff9c85':'#7f4b4a');
    }
    const seam=active?'#cf7465':'#6f3f42';
    line(-14,-17,-5,-3,seam,2);line(-5,-3,6,-9,seam,2);line(6,-9,16,12,seam,2);
    c.restore();
  }
  return {
    cursor:'pointer',down:strike,key(k){if(accept(k))strike()},
    update(dt){
      if(age>=swing){travel+=dt;return}
      const lastAge=age;
      age=Math.min(swing,age+dt);
      if(lastAge<impact&&age>=impact){
        if(aligned){
          const z=hammerScale(),final=cleared===blocks-1;
          burst((x-width/2)*z,hammerPatrolY(travel)*z,final?62:16);
          note(final?92:174+cleared*30,final?.32:.18,final?.18:.12,43,0,'triangle');
          if(final)note(698,.23,.075,1046,.02,'sine');
        }else note(124,.12,.07,76,0,'triangle');
      }
      if(aligned){
        const fall=clamp((age-impact)/flow);
        const nextFill=fill(cleared+1);
        fx.fill=fall===1?nextFill:mixAt(fill(cleared),nextFill,fall*fall*(3-2*fall));
        fx.impact=4*fall*(1-fall);
      }
      if(age===swing){
        if(aligned)cleared++;
        if(cleared===blocks)finish();
        else travel+=Math.max(0,dt-(swing-lastAge));
      }
    },
    draw(){
      const z=hammerScale(), swinging=age<swing;
      const hit=swinging&&aligned&&age>=impact;
      const miss=swinging&&!aligned&&age>=impact;
      const ready=mode==='hammer'&&!swinging&&cleared<blocks&&inReach();
      const row=Math.min(cleared,blocks-1), y=hammerRow(row);
      const flying=hit?clamp((age-impact)/.38):0;
      const final=hit&&row===blocks-1;
      const level=hammerPatrolY(travel), feet=level+45;
      const railX=heroX-32;
      c.save();c.scale(z,z);
      for(let i=cleared+Number(hit);i<blocks;i++)obstacle(x,hammerRow(i),i===cleared,ready&&i===cleared);
      if(hit&&flying<1){
        c.save();c.globalAlpha*=1-flying**2;
        const offset=(final?262:218)*easeOut(flying);
        const drop=22*flying*flying;
        for(const dy of [-19,0,19]){
          const back=x+offset-blockWidth/2;
          line(back-(final?93:64)*(1-flying),y+dy,back-8,y+dy+drop,final?mint:'#a7574b',final?3:2);
        }
        c.translate(x+offset,y+drop);
        c.rotate(flying*(final?.7:.45));
        obstacle(0,0,true);
        c.restore();
        if(!final)flashLines(x-width/2,level,flying,48,coral);
      }

      line(railX,hammerPatrolTop+45,railX,hammerPatrolBottom+45,'#185134',2);
      line(railX-6,hammerPatrolTop+45,railX-6,hammerPatrolBottom+45,'#10321f',2);
      rect(heroX-42,feet-1,85,5,2,ready?green:'#258851');
      if(cleared<blocks&&!hit){
        const wall=x-width/2;
        const cue=ready?mint:'#9d6657';
        line(wall-3,y-hitWindow,wall-3,y+hitWindow,cue,ready?4:2);
        if(ready)line(wall-25,level,wall-8,level,mint,2.5);
      }
      if(miss&&age<impact+.31){
        c.save();c.globalAlpha*=1-clamp((age-impact-.12)/.19);
        caption('빗나감',level-54,coral,20,heroX-42);c.restore();
      }
      const [gripX,gripY,angle,lean,crouch,backX,backY,frontX,frontY]=hammerSwingPose(age);
      const dx=Math.cos(angle), dy=Math.sin(angle);
      if(!bridge||mode==='change'&&bridge.at<.32||mode==='opening'&&bridge.at>=3.24){
        c.save();c.translate(heroX,feet);c.scale(heroHeight/100,heroHeight/100);
        drawHammerTrail(age);
        drawHammerTool(gripX,gripY,angle);
        c.restore();
      }
      // Both hand targets follow the handle as it sweeps across the waist.
      hero(heroX,feet,heroHeight,{lean,crouch,stance:13,outline:3,
        stretch:-.012*crouch,bounce:.25,
        arms:[[backX,backY,gripX-8*dx,gripY-8*dy],[frontX,frontY,gripX+6*dx,gripY+6*dy]]});
      if(final)drawHammerFinalImpact(x-width/2,level,(age-impact)/.48);
      c.restore();
      if(mode==='hammer')caption('발판이 빛날 때 클릭 / SPACE',225*z,mint,22*z);
    }
  };
}

// Platforms are line segments in the same coordinates used for drawing.
// Sweep the foot across them in short steps so narrow strokes cannot be skipped.
function pathGame(){
  const floor=-42, ink=960, strokes=[];
  let remaining=ink, running=false, pen=null, x,y,vy,ground,warning=0,landed=-1;
  const drones=[[-130,2.1,0],[0,2.5,2],[130,2.2,4.1]];
  const droneY=([,speed,offset])=>-91+57*Math.sin(elapsed*speed+offset);
  function reset(){
    running=false;pen=null;x=-328;y=floor;vy=0;ground=true;landed=-1;
    fx.fill=0;
  }
  reset();
  function erase(){
    strokes.length=0;remaining=ink;warning=0;reset();
  }
  function go(){
    if(!running){running=true;pen=null;warning=0}
    else if(ground){vy=-370;ground=false}
  }
  function extend(px,py){
    if(!pen||!remaining||running)return;
    px=clamp(px,-370,350);py=clamp(py,-185,94);
    const dx=px-pen.x,dy=py-pen.y,len=Math.hypot(dx,dy);
    if(len<2)return;
    const use=Math.min(remaining,len);
    const end={x:pen.x+dx*use/len,y:pen.y+dy*use/len};
    strokes.push([pen,end]);pen=end;remaining-=use;
  }
  function step(dt){
    x=Math.min(316,x+174*dt);vy+=1050*dt;
    let foot=y+vy*dt,top=Infinity;
    function surface(h){
      if(vy>=0&&h>=y-12&&h<=foot+5)top=Math.min(top,h);
    }
    if(x<=-244||x>=239)surface(floor);
    for(const [a,b] of strokes){
      if(x<Math.min(a.x,b.x)-5||x>Math.max(a.x,b.x)+5)continue;
      const t=a.x===b.x?0:clamp((x-a.x)/(b.x-a.x));
      surface(a.y+(b.y-a.y)*t-6);
    }
    if(!ground&&Number.isFinite(top)&&vy>100)landed=elapsed;
    ground=Number.isFinite(top);
    if(ground){y=top;vy=0}else y=foot;
    fx.fill=.9*clamp((x+328)/644);
    if(y>153||drones.some(d=>Math.hypot(x-d[0],clamp(droneY(d),y-34,y-10)-droneY(d))<22)){
      burst(x,y-14,12);reset();warning=.75;
    }else if(x>=316&&ground){
      running=false;finish();
    }
  }
  return {
    cursor:'crosshair',
    down(px,py){
      if(running)return go();
      pen=null;
      if(py>=171&&py<=251){
        if(px>=-221&&px<=-9)erase();
        if(px>=9&&px<=221)go();
      }else if(Math.abs(px)<370&&py>=-185&&py<=94)pen={x:px,y:py};
    },
    move:extend,
    key(k){
      if(k==='KeyR'&&!running)erase();
      if(accept(k)||(running&&(k==='ArrowUp'||k==='KeyW')))go();
    },
    update(dt){
      warning=Math.max(0,warning-dt);
      while(running&&dt>0){
        const stepTime=Math.min(dt,1/120);step(stepTime);dt-=stepTime;
      }
    },
    draw(){
      rect(-244,-46,483,110,0,'black');
      line(-244,floor,-244,42,green,3);line(239,floor,239,42,green,3);
      for(let k=0;k<4;k++){
        const a=-228+k*131;
        line(a,47,a+93,47,'#0a3e21',2);
      }
      line(316,floor,316,-110,green,3);
      for(let i=0;i<12;i++){
        const y=-110+Math.sin(time*6-i*.46)*i*.42;
        rect(316+i*3.5,y,3.9,23,0,green);
      }
      chevrons(265,0,0,9,mint,3);
      c.save();c.lineCap='round';
      for(const [a,b] of strokes)line(a.x,a.y,b.x,b.y,'#167043',15);
      for(const [a,b] of strokes)line(a.x,a.y,b.x,b.y,mint,9);
      c.restore();
      for(const drone of drones){
        const dx=drone[0],dy=droneY(drone);
        c.save();c.setLineDash([2,9]);line(dx,-158,dx,-24,'#7f3a34',1.4);c.restore();
        for(const side of [-1,1]){
          line(dx+side*12,dy,dx+side*21,dy-9,coral,3);
          const wing=10*Math.cos(time*42);
          line(dx+side*21-wing,dy-11,dx+side*21+wing,dy-11,coral,3);
        }
        rect(dx-15,dy-9,30,19,8,coral);circle(dx,dy,5,'black');
      }
      if(running)streaks(x-12,y-21,47,29,green,time*4);
      hero(x,y-1,46,{color:warning?coral:paper,run:running?1:0,lean:running?1:5,
        stretch:ground?.37*rebound((elapsed-landed)*2.6):.42*clamp(Math.abs(vy)/370)-.13,
        phase:ground?x/8:vy*.002,jump:ground?0:1,outline:4});
      if(mode==='change')return;
      if(running){
        caption('클릭 또는 SPACE로 점프',208);
        return;
      }
      caption(warning?'다시 그리거나 같은 길로 재도전':'두 발판 사이에 드래그해서 길 그리기',-245,warning?coral:mint);
      rect(-193,127,386,8,4,dark);
      rect(-193,127,386*remaining/ink,8,4,mint);
      for(let j=1;j<16;j++)line(-193+j*386/16,126,-193+j*386/16,136,'black',2);
      caption('잉크',131,mint,19,-238);
      for(const i of [-1,1]){
        rect(i*115-106,171,212,80,13,i===1?green:dark);
        caption(i===1?'출발  ▸':'지우기  R',211,i===1?'black':mint,25,i*115);
      }
    }
  };
}

function balanceGame(){
  let angle=0,velocity=0,liquid=.08,spill=0,pulling=false;
  return {
    tilt:()=>angle,
    update(dt){
      pulling=downKey('Space','KeyW','ArrowUp')||!!contact;
      const steer=contact?clamp(contact.x/260,-1,1):horizontal();
      const wave=Math.sin(elapsed*1.95)*.58+(liquid-.5)*.42;
      velocity+=(angle*2.05+wave*.52+(pulling?.16:0)+steer*2.55)*dt;
      velocity*=Math.pow(.22,dt);
      angle+=velocity*dt;
      spill=Math.max(0,spill-dt);
      if(Math.abs(angle)>.38){
        velocity=-Math.sign(angle)*.5;angle=Math.sign(angle)*.14;
        liquid=Math.max(.05,liquid-.2);spill=.42;
      }else if(pulling)liquid=clamp(liquid+dt*.145*clamp(1-Math.abs(angle)/.38,.35,1));
      fx.fill=.9*liquid;
      if(liquid>=1)finish();
    },
    draw(){
      const color=spill||Math.abs(angle)>.27?coral:mint;
      c.save();c.setLineDash([6,8]);line(-420,0,420,0,'#28844c',2);c.restore();
      c.beginPath();c.moveTo(0,42);c.lineTo(-39,98);c.lineTo(39,98);
      c.closePath();c.fillStyle=color;c.fill();
      for(let k=0;k<3;k++)line(-15+k*6,90-7*k,15-k*6,90-7*k,'black',3);
      c.save();c.rotate(angle*fx.detail);
      const edge=gaugeX(liquid);
      line(edge,-42,edge,42,'black',4);
      rect(edge-4,-40,8,80,3,color);
      const correction=clamp(angle*2.6+velocity*.32,-1,1);
      const swing=21*correction+4*Math.sin(time*7);
      hero(edge,-44,76,{color:spill?coral:paper,run:pulling?.86:0,phase:edge*.11,
        lean:-15*correction,crouch:4+5*Math.abs(correction),
        stretch:.35*rebound(1-spill/.42)-.08*Math.abs(correction),
        arms:[[-26,-64+swing*.55,-48,-63+swing],[26,-64-swing*.55,48,-63-swing]]});
      if(pulling)streaks(edge-24,-63,62,31,green,time*2.7);
      if(edge<238)chevrons(edge+24,0,0,9,green);
      flashLines(edge,-42,1-spill/.42,76,coral);
      c.restore();
      line(-192,-212,192,-212,'#226b41',4);
      for(let i=-12;i<=12;i++)line(i*16,-204,i*16,-204+(i%3?5:11),'#2a774b',2);
      for(const i of [-1,1]){
        line(i*192,-226,i*192,-198,coral,4);
        arrowIcon(i<0?0:3,i*242,-212,16,mint);
      }
      rect(-34,-221,68,18,5,'#198749');
      const indicator=angle/.38*192;
      rect(indicator-4,-235,8,44,3,color);
      brackets(indicator,-212,27,48,color,6);
      caption(spill?'−20%':pulling?'←  수평 유지  →':'SPACE를 누른 채 ← → 로 균형 잡기',202,color);
      if(!pulling&&!spill)caption('또는 화면을 누른 채 좌우로 이동',238,'#67c78c',19);
    }
  };
}

function pipeGame(){
  const api=window.PipePuzzle, cfg=window.PLUMBING_CONFIG;
  const model=api.create(cfg), size=cfg.cell;
  const left=-size*cfg.cols/2, top=-size*cfg.rows/2;
  // A full outlet ends at the shared 90% mark, leaving the last 10% empty.
  const outlet=-left, outletWidth=gaugeX(1)-outlet;
  return {
    cursor:'pointer',
    down(x,y){api.requestTurn(model,Math.floor((y-top)/size),Math.floor((x-left)/size))},
    key(k){
      if((k==='KeyE'||accept(k))&&model.nearby){
        api.requestTurn(model,model.nearby.r,model.nearby.c);
      }
    },
    update(dt){
      api.update(model,dt,{dx:horizontal(),dy:vertical()});
      fx.fill=.9*model.progress;
      if(model.done)finish();
    },
    draw(){
      // The pipe inlet and outlet share the bar's horizontal centre line.
      rect(left-2,top-2,-2*left+4,-2*top+4,8,'black');
      rect(-395,-37,395+left,74,0,green);
      rect(outlet,-37,outletWidth,74,0,'black');
      chevrons(-356,0,0,13,'black');
      chevrons(outlet+8,0,0,9,green);
      rect(outlet,-37,outletWidth*model.destinationFill,74,0,green);
      for(let r=0;r<cfg.rows;r++)for(let col=0;col<cfg.cols;col++){
        const t=model.tiles[r][col], x=left+(col+.5)*size, y=top+(r+.5)*size;
        const near=model.nearby?.r===r&&model.nearby.c===col;
        const focus=model.target?.r===r&&model.target.c===col;
        rect(x-50,y-50,100,100,9,near?'#0c3921':'#04190e');
        if(near||focus)brackets(x,y,95,95,focus?mint:green,16);
        c.save();c.translate(x,y);c.rotate(t.visRot);
        c.lineJoin='round';
        const tube=(width,color)=>{
          c.strokeStyle=color;c.lineWidth=width;c.beginPath();
          c.moveTo(t.t==='I'?-size/2:0,t.t==='I'?0:-size/2);
          c.lineTo(0,0);c.lineTo(size/2,0);c.stroke();
        };
        tube(32,'#399260');tube(26,'black');
        if(t.fill>0){
          tube(22*t.fill,green);
          c.setLineDash([4,12]);c.lineDashOffset=-time*46;
          tube(4*t.fill,mint);c.setLineDash([]);
        }
        circle(0,0,16,'black');ring(0,0,15,t.fill?mint:'#56aa76',3);
        line(-7,0,7,0,t.fill?green:mint,4);
        c.restore();
      }
      const px=left+model.player.x,py=top+model.player.y;
      const turn=model.work?1-model.work.left/cfg.turnSeconds:0;
      const angle=turn*Math.PI/2;
      const arms=model.work?[[23,-78,44+Math.sin(angle)*25,-65-Math.cos(angle)*25],
        [20,-41,44-Math.sin(angle)*25,-65+Math.cos(angle)*25]]:null;
      if(model.target){
        const target=api.valvePoint(model,model.target.r,model.target.c);
        c.save();c.setLineDash([4,8]);c.lineDashOffset=-time*44;
        line(px,py,left+target.x,top+target.y,paper,2);c.restore();
      }
      flashLines(px,py-34,turn,46,mint);
      hero(px-23,py,52,{run:model.moving?1:0,phase:time*19,dir:model.work?1:model.facing,
        lean:model.work?12:3,arms,outline:7,stretch:model.work?.29*rebound(turn):model.moving?.11:0});
      caption('배관을 클릭해 왼쪽에서 오른쪽까지 연결',-227);
      caption('방향키로 이동   ·   E 또는 SPACE로 회전',224);
    }
  };
}

function towGame(){
  let p=.08,y=0,invincible=0,next=.85,laserTime=2.6;
  let hazards=[],lasers=[];
  const playerX=()=>gaugeX(p)+36;
  function hit(){
    if(invincible>0)return;
    burst(playerX(),y,16);
    invincible=1.15;
    p=Math.max(.05,p-.1);
  }
  return {
    update(dt){
      const dy=contact?(contact.y-y)*Math.min(1,dt*12):vertical()*276*dt;
      y=clamp(y+dy,-116,116);
      if(contact||downKey('KeyD','ArrowRight','Space'))p=clamp(p+dt*.095);
      invincible=Math.max(0,invincible-dt);
      next-=dt;laserTime-=dt;
      if(next<=0){
        next=.72+Math.random()*.55;
        hazards.push({x:462,y:Math.random()*224-112,saw:Math.random()<.5,v:240+Math.random()*130});
      }
      if(laserTime<=0){
        laserTime=2.9+Math.random()*1.1;
        lasers.push({y:Math.random()*212-106,warn:.95});
      }
      for(const h of hazards){
        h.x-=dt*h.v;
        if(Math.abs(h.x-playerX())<(h.saw?30:38)&&Math.abs(h.y-y)<32)hit();
      }
      for(const l of lasers){
        l.warn-=dt;
        if(l.warn<=0&&l.warn>-.32&&Math.abs(l.y-y)<20)hit();
      }
      hazards=hazards.filter(h=>h.x>-449);
      lasers=lasers.filter(l=>l.warn>-.32);
      fx.fill=p*.9;
      if(p>=1)finish();
    },
    draw(){
      const edge=gaugeX(p), px=playerX();
      rect(-412,-152,824,304,26,'black');
      rect(-412,-152,824,304,26,green,3);
      rect(-405,-145,edge+405,290,[21,0,0,21],'#0a4324');
      rect(edge-6,-145,6,290,3,green);
      c.save();c.setLineDash([5,8]);line(316,-145,316,145,mint,2);c.restore();
      c.save();c.beginPath();c.roundRect(-410,-150,820,300,24);c.clip();
      for(let i=0;i<20;i++){
        const x=414-(time*(68+i%4*38)+i*137)%890;
        const yy=-138+i*73%277;
        line(x,yy,x+12+i%5*7,yy,x<edge?'#11603b':'#0b301b',i%3?1.5:3);
      }
      for(const h of hazards){
        for(let k=-1;k<2;k++)line(h.x+27,h.y+8*k,h.x+52+15*Math.cos(time*9+k),h.y+8*k,'#81342d',2);
        c.save();c.translate(h.x,h.y);
        if(h.saw){
          c.rotate(time*5);
          for(let j=0;j<10;j++){
            c.rotate(tau/10);rect(-3,-23,8,14,1,coral);
          }
          ring(0,0,12,coral,9);
          line(-4,0,4,0,coral,3);
        }else{
          rect(-25,-16,50,32,4,coral);
          line(-7,-7,7,7,'black',4);line(-7,7,7,-7,'black',4);
        }
        c.restore();
      }
      for(const l of lasers){
        if(l.warn>0){
          rect(-410,l.y-11,820,22,0,'#ff806c18');
          c.save();c.setLineDash([10,9]);
          line(-410,l.y,410,l.y,coral,2);c.restore();
          caption('!',l.y,coral,32,387);
          line(410-820*(1-l.warn/.95),l.y-7,410,l.y-7,coral,2);
        }else{
          line(-410,l.y,410,l.y,coral,14);
          line(-410,l.y,410,l.y,'white',4);
        }
      }
      c.restore();
      const pulling=!!contact||downKey('KeyD','ArrowRight','Space');
      line(edge,y,px-9,y,green,4);
      if(invincible>0)brackets(px,y,48,58+4*Math.sin(time*20),coral,7);
      if(pulling)streaks(edge-4,y,68,30,mint,time*3);
      hero(px,y+26,52,{color:invincible>.85?coral:paper,outline:5,lean:pulling?9:2,
        run:pulling?1:0,phase:px*.16,stretch:.38*rebound((1.15-invincible)*2),
        arms:[[-9,-55,-23,-50],[26,-52,40,-57-13*Math.sin(px*.16)]]});
      caption('↑ ↓ 회피   ·   SPACE를 길게 눌러 당기기',-225);
      caption(invincible>.85?'−10%':'또는 누른 채 위아래로 이동',215,invincible>.85?coral:mint);
    }
  };
}

const extraStages=[
  {mode:'hammer',name:'망치로 블록 치기',limit:18,fill:hammerShaft.start,anchor:hammerAnchor,
    create:hammerGame,hint:'자동으로 오르내립니다. 발판이 초록색으로 빛날 때 클릭하거나 스페이스를 누르세요'},
  {mode:'path',name:'길 그리기',limit:0,anchor:[-328,-66,46],create:pathGame,hint:'길을 그리고 스페이스로 출발과 점프. R로 지우기'},
  {mode:'balance',name:'시소 균형 잡기',limit:24,anchor:[-338,-81,76],fill:.072,create:balanceGame,hint:'좌우 균형을 잡으며 스페이스로 견인'},
  {mode:'pipes',name:'배관 연결',limit:0,anchor:[-231,8,52],create:pipeGame,hint:'배관을 클릭하거나 방향키로 이동해 E로 회전'},
  {mode:'tow',name:'극한 견인',limit:36,anchor:[-302,0,52],fill:.072,create:towGame,hint:'상하로 피하며 스페이스를 누르거나 드래그로 견인'}
];
