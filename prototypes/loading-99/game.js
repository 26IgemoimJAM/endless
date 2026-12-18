// PROTOTYPE - NOT FOR PRODUCTION
// Fixed-step, deterministic and self-contained; the visual state maps to a Unity camera + sprites.
'use strict';
(() => {
  const W=1280,H=720,STEP=1/60;
  const BAR={x:200,y:510,w:880,h:18};
  const ROOM={x:100,y:190,w:1080,h:350};
  const C={bg:'#17191c',track:'#2b2e32',fill:'#d9e2de',line:'#666d70',text:'#dfe5e2',muted:'#a6afad',rope:'#b9c5bf'};
  const params=new URLSearchParams(location.search);
  const tune=new Proxy({}, {get:(_,key)=>CONFIG[key].value});
  const canvas=document.getElementById('game'),ctx=canvas.getContext('2d');
  const view3D=window.createLoadingView3D(ctx);
  const minigames=window.createLoadingMinigames(ctx,tune);
  const desktop=window.createLoadingDesktop(ctx);
  let deskPointer={x:640,y:261},deskFocused=false;
  const deviceCanvas=document.createElement('canvas');deviceCanvas.width=1280;deviceCanvas.height=720;
  const devicePainter=window.createLoadingMinigames(deviceCanvas.getContext('2d'),tune);
  const devicePreviews=[0,1,2].map(kind=>{
    const canvas=document.createElement('canvas');canvas.width=1280;canvas.height=720;
    window.createLoadingMinigames(canvas.getContext('2d'),tune).drawSurface(minigames.create(kind));return canvas;
  });
  let deviceProjection=null;
  const startScreen=document.getElementById('start-screen'),pauseScreen=document.getElementById('pause-screen');
  const status=document.getElementById('accessible-status');
  const clock=window.GAME_CLOCK||{now:()=>performance.now()/1000};
  const reducedMotion=matchMedia('(prefers-reduced-motion: reduce)').matches;
  const down=new Set(),hit=new Set(),events=[];
  let scene='title',state,last=clock.now(),acc=0,muted=false,audio=null;
  let stageMenuOpen=false,activePreset=null;
  const STAGES=[
    {key:'title',name:'처음 · 컴퓨터 START'},{key:'loading',name:'0~70% · 책상 로딩'},
    {key:'story',name:'70% · 이야기'},{key:'reveal',name:'70% · 졸라맨 발견'},
    {key:'2d',name:'1단계 · 2D / 99%',layer:1},{key:'3d',name:'2단계 · 3D / 99.9%',layer:2},
    {key:'route',name:'3단계 · 바깥 길',layer:3},{key:'cable',name:'ERROR 01 · 전선',layer:3,mini:0},
    {key:'pressure',name:'ERROR 02 · 압력',layer:3,mini:1},{key:'sync',name:'ERROR 03 · 동기화',layer:3,mini:2},
    {key:'next',name:'다음 맵 · 미션 정리 확인',layer:4}
  ];

  function reset(){
    state={t:0,phase:'loading',progress:0,zoom:0,work:0,effort:0,walk:0,gained:'',
      layer:0,runX:ROOM.w*.12,jumpY:0,vy:0,checkpoint:ROOM.w*.12,
      gapTime:0,transition:null,hits:0,flash:0,stun:0,roomAge:0,jumped:false,view3D:false,orbit:0,
      barX:ROOM.w*.12-tune.tetherLength,barVelocity:0,charge:0,charging:false,burst:0,burstPower:0,tension:0,bracing:false,heaved:false,
      miniDone:[false,false,false],mini:null,focusTime:0,gateTransit:null,fx:null,storyTime:0,deskTime:0,desktopActive:false,
      travelStarted:false,travelBlend:0};
  }
  function stageStart(layer){return layer>=tune.terrainLayer?ROOM.w*tune.outsideStart+tune.tetherLength:ROOM.w*.12;}
  function start(ignorePreview=false){
    reset();down.clear();hit.clear();scene='play';
    // Optional local review link; the ordinary URL always starts with the full 2D introduction.
    const stage=ignorePreview?0:Number(params.get('stage'));
    state.desktopActive=stage!==2&&stage!==3;
    if(stage===2||stage===3){
      state.layer=stage;state.phase='run';state.view3D=true;state.orbit=1;
      state.progress=.99;state.zoom=1;
      state.runX=stageStart(stage);state.barX=state.runX-tune.tetherLength;state.checkpoint=state.runX;
    }
    const previewMini=ignorePreview?0:Number(params.get('mini'));
    if(!ignorePreview&&params.get('reveal')==='1'&&!stage){state.phase='story';state.progress=tune.revealAt;}
    if(previewMini>=1&&previewMini<=3&&stage===3){
      for(let i=0;i<previewMini-1;i++)state.miniDone[i]=true;
      state.barX=miniStops()[previewMini-1]*ROOM.w;state.runX=state.barX+tune.tetherLength;
      beginMini(previewMini-1);
    }
    events.push({type:'start'});
  }
  function setPause(){if(scene==='play'){scene='pause';down.clear();state.charge=0;state.charging=false;if(state.mini)minigames.pointer(state.mini,'cancel',0,0);}else if(scene==='pause')scene='play';}
  function revealDuration(){return reducedMotion?tune.reducedZoomSeconds:tune.zoomSeconds+(state.desktopActive?tune.desktopEnterSeconds:0);}
  function beginDeskStart(){
    if(scene!=='title'||stageMenuOpen)return;
    const fromMenu=activePreset!==null;initSound();start(fromMenu);
    if(fromMenu||(!params.has('stage')&&!params.has('reveal'))){state.phase='desk-click';events.push({type:'desktop-mouse-click'});tone(320,140,.055,'triangle',.06);}
    draw();canvas.focus({preventScroll:true});
  }
  function currentStageIndex(){
    const key=scene==='title'?'title':state.mini?['cable','pressure','sync'][state.mini.kind]:state.layer>=4?'next':state.layer===3?'route':state.layer===2?'3d':state.layer===1?'2d':state.phase==='story'?'story':['zoom','pull'].includes(state.phase)?'reveal':'loading';
    return STAGES.findIndex(s=>s.key===key);
  }
  function toggleStageMenu(open=!stageMenuOpen){
    stageMenuOpen=open;down.clear();hit.clear();state.charge=0;state.charging=false;
    if(state.mini)minigames.pointer(state.mini,'cancel',0,0);
    syncSound();draw();
  }
  function jumpStage(key){
    const preset=STAGES.find(s=>s.key===key);if(!preset)return false;
    reset();down.clear();hit.clear();stageMenuOpen=false;activePreset=key;scene=key==='title'?'title':'play';
    if(['title','loading','story'].includes(key))state.desktopActive=true;
    if(key==='story'){state.phase='story';state.progress=tune.revealAt;}
    if(key==='reveal'){state.phase='pull';state.progress=tune.revealAt;state.zoom=1;}
    if(preset.layer){
      state.layer=preset.layer;state.phase='run';state.progress=.99;state.zoom=1;state.view3D=preset.layer>=2;state.orbit=state.view3D?1:0;
      state.runX=stageStart(preset.layer);state.barX=state.runX-tune.tetherLength;state.checkpoint=state.runX;
      if(preset.layer>=4)state.miniDone.fill(true);
    }
    if(preset.mini!==undefined){
      for(let i=0;i<preset.mini;i++)state.miniDone[i]=true;
      state.barX=miniStops()[preset.mini]*ROOM.w;state.runX=state.barX+tune.tetherLength;state.checkpoint=state.runX;beginMini(preset.mini);
    }
    events.push({type:'prototype-jump',key});syncSound();draw();canvas.focus({preventScroll:true});return true;
  }
  function restartCurrent(){activePreset?jumpStage(activePreset):start();}
  function remainingLog(){return Math.log10((1-tune.revealAt)*100)-state.work*tune.progressRate;}
  function progressText(){
    if(state.phase==='gap-zoom')return state.layer?`99.${'9'.repeat(Math.min(8,state.layer))}${state.layer>8?'…':''}%`:'99%';
    if(state.layer){
      const current=terrainActive()?state.barX+tune.tetherLength:state.runX;
      const begin=stageStart(state.layer),p=Math.max(0,Math.min(1,(current-begin)/(ROOM.w*.94-begin)));
      const prefix='9'.repeat(Math.min(7,state.layer-1));
      return `99.${prefix}${Math.min(8,Math.floor(p*9))}${state.layer>8?'…':''}%`;
    }
    if(['desk-click','loading','story','zoom'].includes(state.phase))return `${Math.floor(state.progress*100+1e-7)}%`;
    const log=remainingLog();
    if(log>=0)return `${Math.min(99,Math.floor(100-Math.pow(10,log)+1e-7))}%`;
    // Build decimal digits directly: even an arbitrarily long session never rounds to 100%.
    const nines=Math.floor(-log),digit=Math.min(9,Math.max(0,Math.floor((1-Math.pow(10,log+nines))*10+1e-7)));
    if(nines>7)return '99.9999999…%';
    return `99.${'9'.repeat(nines)}${digit===0&&nines>0?'':digit}%`;
  }
  function update(){
    if(hit.has('F2')){toggleStageMenu();return;}
    if(stageMenuOpen){if(hit.has('Escape'))toggleStageMenu(false);return;}
    if(hit.has('KeyM')){toggleMute();}
    if(hit.has('KeyR')){if(scene!=='title')restartCurrent();return;}
    if(hit.has('KeyP')||hit.has('Escape')){setPause();return;}
    if(scene==='title'){if(hit.has('Enter')||hit.has('Space'))beginDeskStart();return;}
    if(scene==='pause'){if(hit.has('Enter')||hit.has('Space'))scene='play';return;}
    if(scene==='figures')return;
    state.t+=STEP;
    if(state.phase==='desk-click'){
      state.deskTime+=STEP;
      if(state.deskTime>=tune.desktopClickHold){state.phase='loading';events.push({type:'desktop-loading-started'});}
      return;
    }
    if(state.fx){state.fx.age+=STEP;if(state.fx.age>=state.fx.duration)state.fx=null;}
    if(['error-stop','focus-in','mini','gate-open','gate-pass'].includes(state.phase)){updateMini();syncSound();return;}
    state.flash=Math.max(0,state.flash-STEP);state.stun=Math.max(0,state.stun-STEP);
    const pulling=down.has('ArrowRight')||down.has('KeyD');
    state.effort+=(Number(pulling)-state.effort)*Math.min(1,STEP*tune.effortResponse);
    if(state.phase==='gap-zoom'){
      state.gapTime+=STEP;
      const duration=reducedMotion?tune.reducedZoomSeconds:tune.gapZoomSeconds;
      if(state.gapTime>=tune.gapPause+duration){
        state.layer=state.transition.next;state.phase='run';state.runX=stageStart(state.layer);
        state.checkpoint=state.runX;state.jumpY=0;state.vy=0;state.roomAge=0;state.transition=null;
        state.barX=state.runX-tune.tetherLength;state.barVelocity=0;state.charge=0;state.charging=false;state.burst=0;state.tension=0;
        events.push({type:'layer',layer:state.layer});tone(170,82,.3,'sine',.08);
      }
      syncSound();return;
    }
    if(state.phase==='run'){
      if(terrainActive()){
        if(!state.travelStarted&&pulling){state.travelStarted=true;events.push({type:'travel-first-person'});}
        if(state.travelStarted&&state.travelBlend<1){
          state.travelBlend=Math.min(1,state.travelBlend+STEP/(reducedMotion?tune.reducedZoomSeconds:tune.travelEnterSeconds));syncSound();return;
        }
      }
      if(!state.view3D&&state.layer>=tune.viewStartLayer&&state.runX>=ROOM.w*tune.viewStartAt){
        state.view3D=true;state.orbit=0;state.jumpY=0;state.vy=0;events.push({type:'perspective',layer:state.layer});tone(95,210,.7,'sine',.08);
      }
      if(state.view3D&&state.orbit<1){state.orbit=Math.min(1,state.orbit+STEP/(reducedMotion?tune.reducedZoomSeconds:tune.orbitSeconds));syncSound();return;}
      updateRoom(pulling);syncSound();return;
    }
    if(state.phase==='loading'){
      if(pulling){state.progress=Math.min(tune.revealAt,state.progress+tune.revealAt*STEP/tune.firstPullSeconds);state.walk+=STEP;}
      if(state.progress>=tune.revealAt-1e-9){
        state.progress=tune.revealAt;state.phase='story';state.storyTime=0;state.zoom=0;
        events.push({type:'story',at:tune.revealAt*100});
      }
    }else if(state.phase==='story'){
      state.storyTime+=STEP;
      if(state.storyTime>=tune.storyLineSeconds*2){state.phase='zoom';events.push({type:'reveal',at:70});tone(210,60,.6,'sine',.08);}
    }else if(state.phase==='zoom'){
      state.zoom=Math.min(1,state.zoom+STEP/revealDuration());
      if(state.zoom>=1){state.phase='pull';state.desktopActive=false;state.gained='로딩 바를 당기던 작은 사람을 발견';events.push({type:'discovery'});events.push({type:'desktop-screen-entered'});}
    }else if(pulling){
      state.work+=STEP;state.walk+=STEP;
      state.progress=Math.min(1-Number.EPSILON,1-Math.pow(10,remainingLog())/100);
      if(state.progress>=.99){state.progress=.99;beginGap();}
    }
    footstep();syncSound();
  }
  function layout(layer){
    if(layer===tune.terrainLayer)return [];
    if(layer>tune.terrainLayer){return (layer%2?[[.87,'press']]:[[.895,'block']]).map(([x,type],i)=>({x:x*ROOM.w,type,i}));}
    const sets=[[[.31,'block'],[.53,'press'],[.75,'block']],[[.27,'block'],[.43,'block'],[.68,'press']],[[.29,'press'],[.51,'block'],[.75,'press']]];
    return sets[(layer-1)%sets.length].map(([x,type],i)=>({x:x*ROOM.w,type,i}));
  }
  function pressHeight(obstacle,layer=state.layer){
    const p=((state.t/tune.pressPeriod+obstacle.i*.21+layer*.13)%1+1)%1;
    const open=tune.pressOpenFraction,edge=.075;
    let closure=0;
    if(p>open&&p<open+edge)closure=(p-open)/edge;
    else if(p>=open+edge&&p<1-edge)closure=1;
    else if(p>=1-edge)closure=(1-p)/edge;
    return 75+(ROOM.h-103)*Math.max(0,closure);
  }
  function updateRoom(pulling){
    state.roomAge+=STEP;
    const left=down.has('ArrowLeft')||down.has('KeyA');
    if((hit.has('Space')||hit.has('ArrowUp')||hit.has('KeyW'))&&state.jumpY===0&&state.stun<=0){
      state.vy=-tune.jumpVelocity;state.jumped=true;tone(120,290,.12,'sine',.06);
    }
    const direction=Number(pulling)-Number(left),previousX=state.runX;
    if(state.stun<=0){
      if(terrainActive())updateHauling(pulling,left);
      else {state.runX=Math.max(ROOM.w*.12,Math.min(ROOM.w*.94,state.runX+direction*tune.runSpeed*STEP));if(direction)state.walk+=STEP;}
    }
    const airborne=state.jumpY<0||state.vy<0;
    if(airborne){
      state.vy+=tune.gravity*STEP;state.jumpY=Math.min(0,state.jumpY+state.vy*STEP);
      if(state.jumpY===0){state.vy=0;tone(57,33,.075,'triangle',.09);}
    }
    const floor=ROOM.h-10,feet=floor+state.jumpY,head=feet-tune.bodyHeight;
    for(const obstacle of layout(state.layer)){
      const width=obstacle.type==='block'?tune.blockWidth:tune.pressWidth;
      const touches=state.runX+tune.bodyHalfWidth>obstacle.x-width/2&&state.runX-tune.bodyHalfWidth<obstacle.x+width/2;
      const slopeOffset=terrainActive()?view3D.height(state.runX)-view3D.height(obstacle.x):0;
      const blocked=obstacle.type==='block'?feet-slopeOffset>floor-(tune.blockHeight+(state.layer%3===2?8:0)):head-slopeOffset<pressHeight(obstacle);
      if(touches&&blocked){
        state.runX=state.checkpoint;state.jumpY=0;state.vy=0;state.stun=tune.hitStun;state.flash=tune.hitFlash;state.hits++;
        state.barX=state.runX-tune.tetherLength;state.barVelocity=0;state.charge=0;state.burst=0;state.charging=false;
        events.push({type:'hit',obstacle:obstacle.type,layer:state.layer});tone(92,28,.2,'triangle',.16);break;
      }
      const safeX=obstacle.x+width/2+tune.bodyHalfWidth+30;
      if(state.runX>safeX&&safeX>state.checkpoint)state.checkpoint=safeX;
    }
    if(previousX!==state.runX&&state.jumpY===0)footstep();
    if(terrainActive()&&state.layer===tune.terrainLayer){
      for(let i=0;i<3;i++)if(!state.miniDone[i]&&state.barX>=miniStops()[i]*ROOM.w){
        state.barX=miniStops()[i]*ROOM.w;state.runX=state.barX+tune.tetherLength;beginMini(i);return;
      }
    }
    if((terrainActive()?state.barX+tune.tetherLength:state.runX)>=ROOM.w*.94-.05)beginGap();
  }
  function miniStops(){return [tune.miniCableAt,tune.miniPressureAt,tune.miniSyncAt];}
  function smooth(p){p=Math.max(0,Math.min(1,p));return p*p*p*(p*(p*6-15)+10);}
  function gateOpening(){return state.phase==='gate-pass'?1:state.phase==='gate-open'?Math.max(0,Math.min(1,(state.focusTime-tune.gateLatchSeconds)/tune.gateOpenSeconds)):0;}
  function gatePassProgress(){return state.phase==='gate-pass'?Math.min(1,state.focusTime/tune.gatePassSeconds):0;}
  function beginMini(kind){
    state.phase='error-stop';state.focusTime=0;state.mini=minigames.create(kind);
    state.barVelocity=0;state.charge=0;state.charging=false;state.jumpY=0;state.vy=0;
    state.fx={kind:'error',age:0,duration:tune.errorEffectSeconds,at:state.barX};
    down.clear();hit.clear();events.push({type:'loading-error',kind});tone(130,42,.4,'triangle',.08);
  }
  function updateMini(){
    if(state.phase==='error-stop'){
      state.effort*=Math.exp(-STEP*5);state.focusTime+=STEP;
      if(state.focusTime>=tune.errorStopSeconds){state.phase='focus-in';state.focusTime=0;events.push({type:'first-person-enter',kind:state.mini.kind});}
    }else if(state.phase==='focus-in'){
      state.effort*=Math.exp(-STEP*5);
      state.focusTime+=STEP;
      if(state.focusTime>=(reducedMotion?tune.reducedZoomSeconds:tune.firstPersonSeconds)){
        state.phase='mini';state.focusTime=0;down.clear();hit.clear();
      }
    }else if(state.phase==='mini'){
      minigames.update(state.mini,STEP,{down,hit});
      if(state.mini.solved&&!state.mini.clearAnnounced){
        state.mini.clearAnnounced=true;
        state.fx={kind:'clear',age:0,duration:tune.repairEffectSeconds,at:state.barX};
        tone(240,680,.35,'sine',.12);tone(520,1040,.25,'triangle',.045);events.push({type:'minigame-solved',kind:state.mini.kind});
      }
      if(state.mini.solved&&state.mini.success>=tune.miniSuccessSeconds){
        state.phase='gate-open';state.focusTime=0;state.gateTransit={at:state.barX,barStart:state.barX,walkStart:state.walk};
        down.clear();hit.clear();events.push({type:'gate-opening',kind:state.mini.kind});
      }
    }else if(state.phase==='gate-open'){
      state.focusTime+=STEP;
      if(state.focusTime>=tune.gateLatchSeconds+tune.gateOpenSeconds){
        state.phase='gate-pass';state.focusTime=0;state.bracing=true;events.push({type:'gate-pass-start',kind:state.mini.kind});
      }
    }else if(state.phase==='gate-pass'){
      state.focusTime+=STEP;
      const move=smooth((state.focusTime-tune.gatePullAnticipation)/(tune.gatePassSeconds-tune.gatePullAnticipation));
      state.barX=state.gateTransit.barStart+tune.gatePassDistance*move;state.runX=state.barX+tune.tetherLength;
      state.walk=state.gateTransit.walkStart+(state.barX-state.gateTransit.barStart)/tune.gateWalkDistance;
      state.effort+=((state.focusTime<tune.gatePullAnticipation?.65:1)-state.effort)*Math.min(1,STEP*9);
      state.bracing=state.focusTime<tune.gatePullAnticipation;state.tension=state.effort*.85;
      footstep();
      if(state.focusTime>=tune.gatePassSeconds){
        state.barX=state.gateTransit.barStart+tune.gatePassDistance;state.runX=state.barX+tune.tetherLength;
        state.miniDone[state.mini.kind]=true;state.mini=null;state.phase='run';state.focusTime=0;state.gateTransit=null;
        state.bracing=false;state.barVelocity=0;state.burst=0;state.tension=0;state.checkpoint=state.runX;down.clear();hit.clear();
        events.push({type:'gate-crossed',barX:state.barX});
        events.push({type:'first-person-return'});
        events.push({type:'gate-cleared'});
      }
    }
  }
  function terrainActive(){return state.view3D&&state.layer>=tune.terrainLayer;}
  function updateHauling(pulling,left){
    const startX=stageStart(state.layer),endX=ROOM.w*.94;
    const charging=down.has('KeyE')&&state.jumpY===0;
    state.bracing=left;
    if(charging){state.charge=Math.min(1,state.charge+STEP/tune.chargeSeconds);state.charging=true;}
    else if(state.charging){
      if(state.charge>.15){state.burst=tune.heaveSeconds;state.burstPower=state.charge;state.heaved=true;events.push({type:'heave',power:state.charge});tone(65,170,.22,'triangle',.12);}
      state.charge=0;state.charging=false;
    }
    state.burst=Math.max(0,state.burst-STEP);
    const kick=state.burst>0?state.burstPower*Math.min(1,state.burst/.12):0;
    let next=state.runX+((Number(pulling)-Number(left)*.32)*tune.runSpeed*(charging?.25:1)+kick*40)*STEP;
    next=Math.max(startX,Math.min(endX,next));
    const stretch=Math.max(0,next-state.barX-tune.tetherLength);
    state.tension=Math.min(1,stretch/tune.ropeStretch);
    const grade=view3D.grade(state.barX+8);
    const drive=stretch*tune.ropeSpring+kick*tune.heaveForce-grade*tune.hillGravity;
    const friction=tune.barFriction+Math.max(0,grade)*tune.hillFriction+(left?tune.braceForce:0);
    let acceleration;
    if(Math.abs(state.barVelocity)<4&&Math.abs(drive)<=friction){state.barVelocity=0;acceleration=0;}
    else acceleration=drive-Math.sign(state.barVelocity||drive)*friction-state.barVelocity*tune.barDamping;
    state.barVelocity=Math.max(-55,Math.min(tune.downhillSpeed,state.barVelocity+acceleration*STEP));
    state.barX=Math.max(startX-tune.tetherLength,Math.min(endX-tune.tetherLength,state.barX+state.barVelocity*STEP));
    if((state.barX<=startX-tune.tetherLength&&state.barVelocity<0)||(state.barX>=endX-tune.tetherLength&&state.barVelocity>0))state.barVelocity=0;
    const minGap=43;
    next=Math.min(next,state.barX+tune.tetherLength+tune.ropeStretch);
    next=Math.max(next,state.barX+minGap,startX);
    const moved=Math.abs(next-state.runX);
    state.runX=Math.min(endX,next);state.walk+=moved/tune.runSpeed;
    state.effort=Math.max(state.effort,state.charge,left?.8:state.tension*.95);
  }
  function beginGap(){
    let source,hero;
    if(state.layer===0){
      const cam=camera(),edge=front();
      source={x:edge*cam.scale+cam.tx,y:BAR.y*cam.scale+cam.ty,w:(BAR.x+BAR.w-edge)*cam.scale,h:BAR.h*cam.scale};
      hero={x:(edge+tune.personLead)*cam.scale+cam.tx,y:(BAR.y+BAR.h-.3)*cam.scale+cam.ty,scale:tune.personScale*cam.scale};
    }else{
      const edge=ROOM.x+state.runX-tune.tetherLength;
      source={x:edge,y:ROOM.y,w:ROOM.x+ROOM.w-edge,h:ROOM.h};
      hero={x:ROOM.x+state.runX,y:ROOM.y+ROOM.h-10,scale:tune.roomPersonScale};
    }
    state.transition={source,hero,next:state.layer+1,oldX:state.runX,oldBarX:terrainActive()?state.barX:state.runX-tune.tetherLength};
    state.phase='gap-zoom';state.gapTime=0;state.jumpY=0;state.vy=0;
    events.push({type:'gap',next:state.layer+1});tone(90,42,.5,'sine',.1);
  }
  function initSound(){
    if(audio){if(audio.ac.state==='suspended')audio.ac.resume().catch(()=>{});return;}
    try{
      const ac=window.GAME_AUDIO||new (window.AudioContext||window.webkitAudioContext)();
      const out=ac.createGain();out.gain.value=tune.masterVolume;out.connect(ac.destination);
      const rope=ac.createOscillator(),gain=ac.createGain();rope.type='sine';rope.frequency.value=61;gain.gain.value=0;rope.connect(gain).connect(out);rope.start();
      audio={ac,out,rope,gain,beat:-1};
    }catch(_){/* Audio is optional; the game stays playable without it. */}
  }
  function tone(from,to,seconds,type='sine',volume=.1){
    if(!audio||muted||scene!=='play')return;
    const {ac,out}=audio,o=ac.createOscillator(),g=ac.createGain(),t=ac.currentTime;
    o.type=type;o.frequency.setValueAtTime(from,t);o.frequency.exponentialRampToValueAtTime(Math.max(1,to),t+seconds);
    g.gain.setValueAtTime(volume,t);g.gain.exponentialRampToValueAtTime(.001,t+seconds);
    o.connect(g).connect(out);o.start(t);o.stop(t+seconds);o.onended=()=>{o.disconnect();g.disconnect();};
  }
  function syncSound(){
    if(!audio)return;const t=audio.ac.currentTime;
    const audible=scene==='play'&&!stageMenuOpen&&['run','pull','gate-pass'].includes(state.phase);
    audio.out.gain.setTargetAtTime(muted?0:tune.masterVolume,t,.08);
    audio.gain.gain.setTargetAtTime(audible?(state.effort*.045+state.charge*.02):0,t,.06);
    audio.rope.frequency.setTargetAtTime(55+state.effort*19+state.charge*65+Math.sin(state.t*5)*2,t,.12);
  }
  function footstep(){
    if(!audio||['desk-click','loading','story','zoom','gap-zoom'].includes(state.phase)||state.effort<.3||state.jumpY<0)return;
    const beat=Math.floor(state.walk*tune.stepFrequency/Math.PI);
    if(beat!==audio.beat){audio.beat=beat;tone(72,35,.065,'triangle',.08);}
  }
  function toggleMute(){muted=!muted;document.getElementById('mute').setAttribute('aria-label',muted?'소리 켜기':'소리 끄기');document.getElementById('mute-slash').toggleAttribute('hidden',!muted);syncSound();}
  function rect(x,y,w,h,color){ctx.fillStyle=color;ctx.fillRect(x,y,w,h);}
  function line(x1,y1,x2,y2,color,width=1){ctx.beginPath();ctx.moveTo(x1,y1);ctx.lineTo(x2,y2);ctx.strokeStyle=color;ctx.lineWidth=width;ctx.stroke();}
  function text(value,x,y,size=18,color=C.text,align='left'){
    ctx.fillStyle=color;ctx.font=`${size}px 'Malgun Gothic','Segoe UI',sans-serif`;
    ctx.textAlign=align;ctx.textBaseline='middle';ctx.fillText(value,x,y);
  }
  function path(points,color,width){
    ctx.beginPath();points.forEach((p,i)=>i?ctx.lineTo(p[0],p[1]):ctx.moveTo(p[0],p[1]));ctx.strokeStyle=color;ctx.lineWidth=width;ctx.lineCap='round';ctx.lineJoin='round';ctx.stroke();
  }
  function personRig(effort=state.effort,walking=true){
    const wave=walking?Math.sin(state.walk*tune.stepFrequency):0;
    const stride=wave*tune.strainStride*effort,breath=Math.sin(state.t*2)*tune.idleBreath*(1-effort);
    const heave=(.5+.5*Math.sin(state.walk*tune.stepFrequency*.5))*tune.strainDip*effort+state.charge*5;
    const hip=[8*effort,-18+breath+heave*.4],shoulder=[tune.strainLean*effort,-37+breath+heave];
    const footA=[-19+stride,-Math.max(0,wave)*2*effort],footB=[24-stride,-Math.max(0,-wave)*2*effort];
    const head=[shoulder[0]+4*effort,shoulder[1]-12];
    const limbs=[
      {points:[hip,[-6+stride*.45,-7],footA],side:-5},
      {points:[footA,[footA[0]-7,footA[1]]],side:-5},
      {points:[hip,[19-stride*.4,-7],footB],side:5},
      {points:[footB,[footB[0]+7,footB[1]]],side:5},
      {points:[hip,shoulder]},
      {points:[shoulder,[-4+heave*.3,-34],[-23,-29]],side:4},
      {points:[[shoulder[0]-2,shoulder[1]+4],[-9,-25],[-22,-27]],side:-3,color:'#b8c6bf'},
    ];
    const sweat=[];
    if(effort>.8){for(let i=0;i<2;i++){const age=(state.t*.8+i*.45)%1;if(age<.6)sweat.push([head[0]+13+age*5+i*3,head[1]-6+age*10]);}}
    return {limbs,head,sweat};
  }
  function person(x,y,scale,effort=state.effort,walking=true){
    ctx.save();ctx.translate(x,y);ctx.scale(scale,scale);
    const rig=personRig(effort,walking);
    for(const limb of rig.limbs)path(limb.points,limb.color||C.text,2.8);
    ctx.beginPath();ctx.arc(rig.head[0],rig.head[1],8,0,Math.PI*2);ctx.fillStyle=C.text;ctx.fill();
    ctx.beginPath();ctx.arc(rig.head[0]+4,rig.head[1]-1,1.1,0,Math.PI*2);ctx.fillStyle=C.bg;ctx.fill();
    rect(-24,-30.4,3.4,4,'#edf3ef');
    for(const drop of rig.sweat)line(drop[0],drop[1],drop[0]+1,drop[1]+3,'#abc3be',.8);
    ctx.restore();
  }
  function front(){return BAR.x+BAR.w*state.progress;}
  function camera(){
    const p=['desk-click','loading','story'].includes(state.phase)?0:state.phase==='zoom'?(state.desktopActive?Math.max(0,Math.min(1,(state.zoom-.15)/.85)):state.zoom):1;
    const e=p<.5?4*p*p*p:1-Math.pow(-2*p+2,3)/2;
    const scale=Math.exp(Math.log(tune.zoomScale)*e);
    const fx=front()+tune.personLead,fy=BAR.y+BAR.h/2;
    const tx=fx+(W*.57-fx)*e-fx*scale,ty=fy+(H*.53-fy)*e-fy*scale;
    return {scale,tx,ty,e};
  }
  function loadingWorld(cam,showPerson=true){
    const edge=front(),left=BAR.x+(edge-W-BAR.x)*cam.e;
    const end=BAR.x+BAR.w;
    rect(left,BAR.y,end-left,BAR.h,C.track);
    rect(left,BAR.y,Math.max(0,edge-left),BAR.h,C.fill);
    // The whole loading bar is a container: the person stands IN its unfilled region.
    const borderWidth=.7/Math.max(1,Math.sqrt(cam.scale));
    line(left,BAR.y,end,BAR.y,'#666f70',borderWidth);
    line(left,BAR.y+BAR.h,end,BAR.y+BAR.h,'#666f70',borderWidth);
    // A tiny person is already there before the camera zooms; no figure is swapped in.
    const px=edge+tune.personLead,py=BAR.y+BAR.h-.3;
    if(showPerson){
      ctx.beginPath();ctx.moveTo(edge,py-2.9);
      ctx.quadraticCurveTo(edge+1.2,py-(state.effort>.2?2.8:1.4),px-23*tune.personScale,py-29*tune.personScale);
      ctx.strokeStyle=C.rope;ctx.lineWidth=.18;ctx.stroke();
      line(edge,py-3.7,edge,py-1.8,'#eef3ef',.2);
      person(px,py,tune.personScale,state.effort,state.phase!=='zoom');
    }
    line(end,BAR.y,end,BAR.y+BAR.h,'#929b96',borderWidth);
    if(cam.e>.3){
      const first=Math.floor((edge-80)/5)*5;
      for(let i=0;i<40;i++){
        const x=first+i*5;
        line(x,BAR.y+BAR.h*.91,x,BAR.y+BAR.h*.98,x<edge?'#a5b7ad':'#42484a',.06);
      }
    }
  }
  function obstacleArt(obstacle,layer){
    const x=obstacle.x,floor=ROOM.h-10;
    if(obstacle.type==='block'){
      const w=tune.blockWidth,h=tune.blockHeight+(layer%3===2?8:0);
      ctx.fillStyle='#89938f';ctx.beginPath();ctx.moveTo(x-w/2,floor);ctx.lineTo(x-w/2,floor-h+10);ctx.lineTo(x-w/2+9,floor-h);ctx.lineTo(x+w/2-7,floor-h);ctx.lineTo(x+w/2,floor-h+8);ctx.lineTo(x+w/2,floor);ctx.closePath();ctx.fill();
      path([[x-w/2+9,floor-h],[x+w/2-7,floor-h],[x+w/2,floor-h+8]],'#f1cda6',2);
      path([[x-4,floor-h+8],[x+3,floor-h+18],[x-5,floor-h+28]],'#444c49',1.7);
      line(x-w/2-5,floor,x+w/2+5,floor,'#c3cec7',2);
    }else{
      const w=tune.pressWidth,h=pressHeight(obstacle,layer),closed=h>ROOM.h-130;
      rect(x-w*.23,0,w*.46,Math.max(0,h-23),'#5b6561');
      for(let y=12;y<h-24;y+=17)line(x-w*.23,y,x+w*.23,y,'#313936',2);
      rect(x-w/2,h-25,w,25,'#7f8a84');
      for(let i=0;i<4;i++){const a=x-w/2+i*w/4;ctx.beginPath();ctx.moveTo(a,h);ctx.lineTo(a+w/8,h+6);ctx.lineTo(a+w/4,h);ctx.closePath();ctx.fillStyle='#aab4ae';ctx.fill();}
      rect(x-w/2+4,h-22,5,14,closed?'#e2ad7f':'#a7cfb4');
      line(x-w/2-10,1,x+w/2+10,1,'#a4afa8',3);
      // A faint sweep shows the press's full path without adding explanatory UI.
      ctx.setLineDash([3,9]);line(x,Math.min(h+14,floor),x,floor,'#a59b8130',1);ctx.setLineDash([]);
    }
  }
  function drawRoom(box,layer,x=state.runX,jump=state.jumpY,showPerson=true){
    ctx.save();ctx.translate(box.x,box.y);ctx.scale(box.w/ROOM.w,box.h/ROOM.h);
    const floor=ROOM.h-10,edge=x-tune.tetherLength;
    const shade=ctx.createLinearGradient(0,0,0,ROOM.h);shade.addColorStop(0,'#202529');shade.addColorStop(.65,'#2b3033');shade.addColorStop(1,'#313835');
    rect(0,0,ROOM.w,ROOM.h,shade);
    const light=ctx.createRadialGradient(x,floor-60,5,x,floor-60,360);light.addColorStop(0,'#a9bebc0a');light.addColorStop(1,'#a9bebc00');rect(0,0,ROOM.w,ROOM.h,light);
    rect(0,0,Math.max(0,edge),ROOM.h,C.fill);
    for(let a=0;a<ROOM.w;a+=50){
      line(a,ROOM.h-7,a,ROOM.h,a<edge?'#9baea2':'#57665d',1);
      line(a,0,a,5,a<edge?'#9baea2':'#43504b',1);
    }
    layout(layer).forEach(obstacle=>obstacleArt(obstacle,layer));
    line(0,0,ROOM.w,0,'#83948a',2);line(0,ROOM.h,ROOM.w,ROOM.h,'#83948a',2);line(ROOM.w,0,ROOM.w,ROOM.h,'#a2b4aa',2);
    if(showPerson){
      const foot=floor+jump,scale=tune.roomPersonScale;
      ctx.globalAlpha=Math.max(.05,.17+jump/1100);ctx.beginPath();ctx.ellipse(x,floor+2,24,4,0,0,Math.PI*2);ctx.fillStyle='#000';ctx.fill();ctx.globalAlpha=1;
      ctx.beginPath();ctx.moveTo(edge,floor-29*scale);ctx.quadraticCurveTo(edge+18,foot-29*scale+10*(1-state.effort),x-23*scale,foot-29*scale);ctx.strokeStyle=C.rope;ctx.lineWidth=1.6;ctx.stroke();
      line(edge,floor-29*scale-12,edge,floor-29*scale+12,'#f1f6f1',3);
      if(state.flash<=0||Math.floor(state.flash*16)%2===0)person(x,foot,scale,state.effort,jump===0);
    }
    ctx.restore();
  }
  function gapFrame(){
    if(state.view3D){gapFrame3D();return;}
    const tr=state.transition,duration=reducedMotion?tune.reducedZoomSeconds:tune.gapZoomSeconds;
    const p=Math.max(0,Math.min(1,(state.gapTime-tune.gapPause)/duration));
    const e=p<.5?4*p*p*p:1-Math.pow(-2*p+2,3)/2;
    if(state.layer===0){const cam=camera();ctx.save();ctx.transform(cam.scale,0,0,cam.scale,cam.tx,cam.ty);loadingWorld(cam,false);ctx.restore();}
    else drawRoom(ROOM,state.layer,tr.oldX,0,false);
    // The exact residual rectangle opens out into the next room, while the SAME person and rope stay connected.
    const box={x:tr.source.x+(ROOM.x-tr.source.x)*e,y:tr.source.y+(ROOM.y-tr.source.y)*e,w:tr.source.w+(ROOM.w-tr.source.w)*e,h:tr.source.h+(ROOM.h-tr.source.h)*e};
    drawRoom(box,tr.next,ROOM.w*.12,0,false);
    const hx=tr.hero.x+(ROOM.x+ROOM.w*.12-tr.hero.x)*e,hy=tr.hero.y+(ROOM.y+ROOM.h-10-tr.hero.y)*e;
    const scale=tr.hero.scale+(tune.roomPersonScale-tr.hero.scale)*e;
    const anchorX=box.x+(ROOM.w*.12-tune.tetherLength)/ROOM.w*box.w;
    const anchorY=box.y+(ROOM.h-10-29*tune.roomPersonScale)/ROOM.h*box.h;
    ctx.beginPath();ctx.moveTo(anchorX,anchorY);ctx.lineTo(hx-23*scale,hy-29*scale);ctx.strokeStyle=C.rope;ctx.lineWidth=1.8;ctx.stroke();
    person(hx,hy,scale,state.effort,false);
    line(box.x+box.w,box.y,box.x+box.w,box.y+box.h,'#d7e8dc',2);
    if(p===0){ctx.globalAlpha=.12;line(box.x,box.y,box.x,box.y+box.h,'#e8f2ed',3);ctx.globalAlpha=1;}
  }
  function render3D(layer=state.layer,x=state.runX,jump=state.jumpY,options={}){
    const p=options.orbit??state.orbit,e=p*p*(3-2*p);
    const terrain=layer>=tune.terrainLayer?1:0;
    const effort=Math.max(state.effort,state.charge,state.bracing?.8:0);
    return view3D.render({layer,x,jump,rig:personRig(effort,jump===0&&!state.charging&&!state.bracing),personScale:tune.roomPersonScale,
      effort:state.effort,tether:tune.tetherLength,width:tune.channelWidth,
      fillX:terrain&&layer===state.layer?state.barX:x-tune.tetherLength,
      charge:terrain?state.charge:0,tension:terrain?state.tension:0,terrain,
      outside:terrain,ribbonWidth:tune.openRibbonWidth,ribbonThickness:tune.openRibbonThickness,
      obstacles:layout(layer),pressHeight,blockHeight:tune.blockHeight,blockWidth:tune.blockWidth,pressWidth:tune.pressWidth,
      stations:layer===tune.terrainLayer?miniStops().flatMap((at,i)=>state.miniDone[i]?[]:[{x:at*ROOM.w,kind:i,
        open:state.mini?.kind===i?gateOpening():0,
        fade:state.mini?.kind===i&&state.phase==='gate-pass'?smooth((gatePassProgress()-.9)/.1):0,
        texture:state.mini?.kind===i?deviceCanvas:devicePreviews[i]}]):[],
      deviceWidth:tune.deviceWidth,firstPersonFocal:tune.firstPersonFocal,firstPersonEyeBack:tune.firstPersonEyeBack,
      gateLead:tune.gateLead,fx:state.fx,reducedMotion,
      travel:terrain?smooth(state.travelBlend):0,travelLookAhead:tune.travelLookAhead,
      heroAlpha:terrain?1-smooth(state.travelBlend):1,
      yaw:(tune.orbitYaw+(tune.outsideYaw-tune.orbitYaw)*terrain)*e,pitch:(tune.orbitPitch+(tune.outsidePitch-tune.orbitPitch)*terrain)*e,
      distance:tune.cameraFocal+(tune.cameraDistance+terrain*140-tune.cameraFocal)*e,focal:tune.cameraFocal,
      targetY:137+(65+terrain*55-137)*e,projectionBlend:e,channelHeight:340+(108-340)*e,
      alpha:options.alpha??1,blink:state.flash>0&&Math.floor(state.flash*16)%2!==0,...options});
  }
  function gapFrame3D(){
    const duration=reducedMotion?tune.reducedZoomSeconds:tune.gapZoomSeconds;
    const p=Math.max(0,Math.min(1,(state.gapTime-tune.gapPause)/duration));
    const a=Math.min(1,p*2),b=Math.max(0,(p-.5)*2),close=a*a*(3-2*a),open=b*b*(3-2*b);
    const oldHill=state.layer>=tune.terrainLayer?1:0,newHill=state.transition.next>=tune.terrainLayer?1:0;
    if(state.travelStarted&&oldHill&&newHill){
      // Keep the hands and eye-height view through the nested-map reveal too.
      render3D(state.layer,state.transition.oldX,0,{travel:1,terrain:1,outside:1,fillX:state.transition.oldBarX});
      if(p>.25)render3D(state.transition.next,stageStart(state.transition.next),0,{travel:1,terrain:1,outside:1,
        fillX:stageStart(state.transition.next)-tune.tetherLength,alpha:smooth((p-.25)/.65)});
      return;
    }
    // Match the person's projection at the join; keep the bar and rope visible, without a black cut.
    if(p<=.53)render3D(state.layer,state.transition.oldX,0,{
      orbit:1,terrain:oldHill,outside:oldHill,fillX:state.transition.oldBarX,
      distance:tune.cameraDistance+oldHill*140+(850-tune.cameraDistance-oldHill*140)*close,
      targetX:540+(state.transition.oldX-540)*close});
    const nextStart=stageStart(state.transition.next);
    if(p>=.47)render3D(state.transition.next,nextStart,0,{
      orbit:1,terrain:newHill*open,outside:newHill*open,fillX:nextStart-tune.tetherLength,
      distance:850+(tune.cameraDistance+newHill*140-850)*open,
      targetX:nextStart+(540-nextStart)*open,
      yaw:tune.orbitYaw+(tune.outsideYaw-tune.orbitYaw)*newHill*open,
      pitch:tune.orbitPitch+(tune.outsidePitch-tune.orbitPitch)*newHill*open,
      charge:0,tension:0,alpha:Math.max(0,Math.min(1,(p-.47)/.06))});
  }
  function drawFirstPerson(){
    let amount=state.phase==='error-stop'?0:1;
    if(state.phase==='focus-in')amount=Math.min(1,state.focusTime/(reducedMotion?tune.reducedZoomSeconds:tune.firstPersonSeconds));
    if(state.phase==='gate-open')amount=1-.55*smooth(state.focusTime/(tune.gateLatchSeconds+tune.gateOpenSeconds));
    if(state.phase==='gate-pass')amount=.45*(1-smooth(gatePassProgress()));
    const e=['gate-open','gate-pass'].includes(state.phase)?amount:smooth(amount);
    const framing=state.phase==='gate-open'?smooth(state.focusTime/(tune.gateLatchSeconds+tune.gateOpenSeconds)):state.phase==='gate-pass'?1-smooth(gatePassProgress()):0;
    devicePainter.drawSurface(state.mini,state.t);
    // One camera, one world-space device. No screen-space panel grows over the scene.
    deviceProjection=render3D(state.layer,state.runX,0,{focus:e,activeKind:state.mini.kind,
      targetX:540+(state.barX+8-540)*framing,targetY:120-65*framing,
      distance:tune.cameraDistance+140+(tune.gateFollowDistance-tune.cameraDistance-140)*framing,
      heroAlpha:1-Math.max(0,Math.min(1,(e-.72)/.23)),handTarget:minigames.handTarget(state.mini)});
    text(progressText(),60,650-590*e,30,C.text);
    if(state.phase==='error-stop')text(`ERROR 0${state.mini.kind+1} · ${minigames.faults[state.mini.kind]}`,W/2,607,24,'#ffad91','center');
  }
  function drawFigures(){
    text('로딩 바를 당기는 사람',W/2,190,22,C.text,'center');
    rect(200,260,880,280,C.track);rect(200,260,440,280,C.fill);
    line(200,260,1080,260,C.line);line(200,540,1080,540,C.line);
    line(640,480,696,480,C.rope,2);person(735,530,1.7,1,false);
  }
  function drawStory(){
    const page=Math.min(1,Math.floor(state.storyTime/tune.storyLineSeconds));
    const t=state.storyTime-page*tune.storyLineSeconds;
    const alpha=Math.max(0,Math.min(1,t/.45,(tune.storyLineSeconds-t)/.45));
    const lines=page===0?['그냥 로딩을 기다리면','되는 줄 알았죠?']:['사실은, 이 로딩을 움직이는','중요한 친구가 있습니다.'];
    ctx.save();ctx.globalAlpha=alpha;
    text(lines[0],W/2,267,54,C.text,'center');text(lines[1],W/2,344,54,page===1?'#bde8c7':C.text,'center');ctx.restore();
  }
  function drawLoadingView(){
    rect(0,0,W,H,C.bg);const cam=camera();
    ctx.save();ctx.transform(cam.scale,0,0,cam.scale,cam.tx,cam.ty);loadingWorld(cam);ctx.restore();
    if(['desk-click','loading','story'].includes(state.phase)){
      const legible=state.desktopActive?1.75:1;
      text(progressText(),BAR.x,BAR.y-38,25*legible,C.text);text('100%',BAR.x+BAR.w,BAR.y-38,18*legible,C.muted,'right');
      if(state.phase==='story')drawStory();
      else text('오른쪽 방향키를 눌러주시면 로딩에 힘이 됩니다.',W/2,BAR.y+65,18*legible,C.muted,'center');
    }else{
      ctx.save();ctx.globalAlpha=Math.min(1,Math.max(0,(cam.e-.35)/.65));text(progressText(),60,650,30,C.text);
      const end=(BAR.x+BAR.w)*cam.scale+cam.tx,tx=Math.min(W-80,end);
      text('100%',tx,BAR.y*cam.scale+cam.ty-26,20,C.muted,'right');ctx.restore();
    }
  }
  let lastStatus='';
  function syncUI(){
    document.body.dataset.scene=scene;document.body.dataset.phase=state.phase;
    document.body.dataset.terrain=terrainActive()?'true':'false';
    document.body.dataset.firstPerson=['error-stop','focus-in','mini','gate-open','gate-pass'].includes(state.phase)?'true':'false';
    startScreen.hidden=scene!=='title';pauseScreen.hidden=scene!=='pause';
    document.getElementById('stage-menu').hidden=!stageMenuOpen;
    document.getElementById('stage-toggle').setAttribute('aria-expanded',String(stageMenuOpen));
    const stageIndex=currentStageIndex();document.getElementById('stage-current').textContent=`현재: ${STAGES[stageIndex].name}`;
    document.getElementById('stage-prev').disabled=stageIndex===0;document.getElementById('stage-next').disabled=stageIndex===STAGES.length-1;
    for(let i=0;i<STAGES.length;i++)document.getElementById('jump-'+STAGES[i].key).setAttribute('aria-current',String(i===stageIndex));
    document.body.dataset.desktop=scene!=='pause'&&(scene==='title'||state.desktopActive)?'true':'false';
    canvas.style.cursor=scene!=='pause'&&(scene==='title'||state.desktopActive)?'none':'';
    const description=scene==='title'?'컴퓨터 앞에 앉은 사람의 시점. 모니터 속 START를 누르세요.':scene==='pause'?'일시정지.':state.phase==='desk-click'?'마우스로 START를 눌렀습니다. 컴퓨터 앞 시점에서 오른쪽 키로 로딩을 진행하세요.':state.phase==='story'?'70%. 그냥 로딩을 기다리면 되는 줄 알았죠? 사실은, 이 로딩을 움직이는 중요한 친구가 있습니다.':state.mini?`${progressText()} ${minigames.titles[state.mini.kind]}. ${state.mini.solved?'길이 열리고 있습니다':minigames.hints[state.mini.kind]}`:`${progressText()} ${state.phase==='loading'?'오른쪽 방향키를 눌러주시면 로딩에 힘이 됩니다.':state.phase==='gap-zoom'?'남은 틈이 확대되고 있습니다.':terrainActive()?'오른쪽 키를 누르면 졸라맨의 1인칭 시점으로 당깁니다. E는 힘 모으기, 왼쪽은 버티기.':state.view3D?'3D 시점. 줄로 바를 당기며 방향키 이동, SPACE 점프.':state.phase==='run'?'방향키로 이동, SPACE로 점프. 압축 장치는 멈춰서 타이밍을 보세요.':'작은 사람이 로딩 바를 당기고 있습니다.'}`;
    if(description!==lastStatus){status.textContent=description;lastStatus=description;}
  }
  function draw(){
    ctx.setTransform(canvas.width/W,0,0,canvas.height/H,0,0);rect(0,0,W,H,C.bg);
    if(scene==='title'||state.desktopActive){
      desktop.draw({pointer:deskPointer,focused:deskFocused,started:scene!=='title',zoom:state.phase==='zoom'?Math.min(1,state.zoom/.42):0,
        clickTime:state.phase==='desk-click'?state.deskTime:-1,cursor:scene!=='pause'&&state.phase!=='story'&&state.phase!=='zoom',reduced:reducedMotion},drawLoadingView);
      syncUI();return;
    }
    if(scene==='figures'){drawFigures();syncUI();return;}
    if(state.mini){drawFirstPerson();syncUI();if(scene!=='play')syncSound();return;}
    const cam=camera();
    if(state.phase==='gap-zoom')gapFrame();
    else if(state.phase==='run'){
      ctx.save();if(state.flash>0&&!reducedMotion)ctx.translate(Math.sin(state.t*79)*tune.impactShake*state.flash,Math.cos(state.t*57)*tune.impactShake*state.flash*.5);
      if(state.view3D){
        const e=state.orbit*state.orbit*(3-2*state.orbit);
        if(e<1){ctx.globalAlpha=1-e;drawRoom(ROOM,state.layer);ctx.globalAlpha=1;}
        render3D(state.layer,state.runX,state.jumpY,{alpha:e});
      }else drawRoom(ROOM,state.layer);
      ctx.restore();
      if(state.flash>0&&!state.view3D){ctx.globalAlpha=state.flash*.25;ctx.strokeStyle='#eac5a1';ctx.lineWidth=2;ctx.strokeRect(ROOM.x,ROOM.y,ROOM.w,ROOM.h);ctx.globalAlpha=1;}
    }else{drawLoadingView();syncUI();return;}
    {
      const a=state.phase==='run'||state.phase==='gap-zoom'?1:Math.min(1,Math.max(0,(cam.e-.35)/.65));
      ctx.globalAlpha=a;
      text(progressText(),60,650,30,C.text);
      if(state.phase==='run'&&!state.view3D)text('100%',ROOM.x+ROOM.w,ROOM.y-27,20,C.muted,'right');
      else if(state.phase!=='gap-zoom'&&state.phase!=='run'){
        const end=(BAR.x+BAR.w)*cam.scale+cam.tx,tx=Math.min(W-80,end);
        text('100%',tx,BAR.y*cam.scale+cam.ty-26,20,C.muted,'right');
        if(end>W-60){line(tx+12,219,tx+32,219,C.muted);line(tx+26,214,tx+32,219,C.muted);line(tx+26,224,tx+32,219,C.muted);}
      }
      if(state.phase==='run'&&(!state.jumped||state.roomAge<tune.hintSeconds)&&state.layer===1)text('SPACE 점프   ·   ← → 이동',W/2,617,16,C.muted,'center');
      if(state.phase==='run'&&terrainActive()&&(!state.heaved||state.roomAge<tune.hintSeconds))text(state.travelStarted?'→ 줄 당기기   ·   E 모았다 놓기   ·   ← 버티기':'→ 누르면 졸라맨의 1인칭으로 진행',W/2,617,16,C.muted,'center');
      ctx.globalAlpha=1;
    }
    syncUI();if(scene!=='play')syncSound();
  }
  function fit(){
    const ratio=Math.min(innerWidth/W,innerHeight/H),dpr=Math.min(devicePixelRatio||1,2);
    canvas.style.width=`${W*ratio}px`;canvas.style.height=`${H*ratio}px`;
    canvas.width=Math.round(W*ratio*dpr);canvas.height=Math.round(H*ratio*dpr);draw();
    const bounds=canvas.getBoundingClientRect(),r=desktop.buttonRect,button=document.getElementById('start');
    button.style.left=`${bounds.left+r.x/W*bounds.width}px`;button.style.top=`${bounds.top+r.y/H*bounds.height}px`;
    button.style.width=`${r.w/W*bounds.width}px`;button.style.height=`${r.h/H*bounds.height}px`;
  }
  const keyCodes=new Set(['ArrowRight','ArrowLeft','ArrowUp','KeyA','KeyW','KeyD','KeyE','KeyP','KeyR','KeyM','F2','Digit1','Digit2','Digit3','Enter','Space','Escape']);
  addEventListener('keydown',e=>{
    if(!keyCodes.has(e.code)||e.ctrlKey||e.metaKey||e.altKey)return;
    if(e.code.startsWith('Arrow')||e.code==='Space')e.preventDefault();
    if(e.target.tagName==='BUTTON'&&(e.code==='Enter'||e.code==='Space'))return;
    initSound();if(!e.repeat){down.add(e.code);hit.add(e.code);}
  });
  addEventListener('keyup',e=>down.delete(e.code));
  function miniPointer(type,event){
    if(stageMenuOpen)return;
    const rect=canvas.getBoundingClientRect(),x=(event.clientX-rect.left)/rect.width*W,y=(event.clientY-rect.top)/rect.height*H;
    if(scene==='title'){
      deskPointer=desktop.clampPointer({x,y});if(type==='down'&&desktop.hitButton(deskPointer)){event.preventDefault();beginDeskStart();}return;
    }
    if(scene!=='play'||state.phase!=='mini')return;
    if(type==='down'){initSound();canvas.focus({preventScroll:true});canvas.setPointerCapture(event.pointerId);event.preventDefault();}
    const local=deviceProjection?.stationHit(x,y);
    if(type==='cancel'||type==='up')minigames.pointer(state.mini,type,local?.x??-1000,local?.y??-1000);
    else if(local&&(type==='move'||(local.x>=0&&local.x<=1280&&local.y>=0&&local.y<=720)))
      minigames.pointer(state.mini,type,Math.max(-100,Math.min(1380,local.x)),Math.max(-100,Math.min(820,local.y)));
  }
  canvas.addEventListener('pointerdown',e=>miniPointer('down',e));canvas.addEventListener('pointermove',e=>miniPointer('move',e));
  canvas.addEventListener('pointerup',e=>miniPointer('up',e));canvas.addEventListener('pointercancel',e=>miniPointer('cancel',e));
  addEventListener('pointermove',e=>{
    if(e.target?.closest?.('.prototype-tools'))return;
    if(scene==='pause')return;
    if(scene!=='title'&&!state.desktopActive)return;
    const r=canvas.getBoundingClientRect();deskPointer=desktop.clampPointer({x:(e.clientX-r.left)/r.width*W,y:(e.clientY-r.top)/r.height*H});draw();
  });
  function blurPause(){down.clear();hit.clear();state.charge=0;state.charging=false;if(state.mini)minigames.pointer(state.mini,'cancel',0,0);if(scene==='play'){scene='pause';draw();}}
  addEventListener('blur',blurPause);document.addEventListener('visibilitychange',()=>{if(document.hidden)blurPause();});
  document.getElementById('start').addEventListener('click',beginDeskStart);
  document.getElementById('start').addEventListener('focus',()=>{deskFocused=true;draw();});
  document.getElementById('start').addEventListener('blur',()=>{deskFocused=false;draw();});
  document.getElementById('stage-toggle').addEventListener('click',()=>toggleStageMenu());
  document.getElementById('stage-close').addEventListener('click',()=>toggleStageMenu(false));
  for(const preset of STAGES)document.getElementById('jump-'+preset.key).addEventListener('click',()=>jumpStage(preset.key));
  document.getElementById('stage-prev').addEventListener('click',()=>jumpStage(STAGES[Math.max(0,currentStageIndex()-1)].key));
  document.getElementById('stage-next').addEventListener('click',()=>jumpStage(STAGES[Math.min(STAGES.length-1,currentStageIndex()+1)].key));
  document.getElementById('resume').addEventListener('click',()=>{scene='play';draw();canvas.focus({preventScroll:true});});
  document.getElementById('pause').addEventListener('click',()=>{setPause();draw();});
  document.getElementById('restart').addEventListener('click',()=>{restartCurrent();draw();canvas.focus({preventScroll:true});});
  document.getElementById('mute').addEventListener('click',()=>{initSound();toggleMute();draw();});
  const jumpButton=document.getElementById('touch-jump');
  jumpButton.addEventListener('pointerdown',e=>{e.preventDefault();initSound();hit.add('Space');});
  const heaveButton=document.getElementById('touch-heave');
  const releaseHeave=()=>{down.delete('KeyE');heaveButton.classList.remove('active');};
  heaveButton.addEventListener('pointerdown',e=>{e.preventDefault();initSound();heaveButton.setPointerCapture(e.pointerId);down.add('KeyE');heaveButton.classList.add('active');});
  heaveButton.addEventListener('pointerup',releaseHeave);heaveButton.addEventListener('pointercancel',releaseHeave);heaveButton.addEventListener('lostpointercapture',releaseHeave);
  const touch=document.getElementById('touch-pull');
  function releaseTouch(){down.delete('ArrowRight');touch.classList.remove('active');}
  touch.addEventListener('pointerdown',e=>{e.preventDefault();touch.setPointerCapture(e.pointerId);down.add('ArrowRight');touch.classList.add('active');});
  touch.addEventListener('pointerup',releaseTouch);touch.addEventListener('pointercancel',releaseTouch);touch.addEventListener('lostpointercapture',releaseTouch);
  function step(){update();hit.clear();}
  window.game={get scene(){return scene;},get state(){return state;},get events(){return events;},
    jumpStage,toggleStageMenu,get stageMenuOpen(){return stageMenuOpen;},get stages(){return STAGES.map(s=>({key:s.key,name:s.name}));},
    press(code){hit.add(code);},hold(code,on){on?down.add(code):down.delete(code);},
    step(n=1,render=true){for(let i=0;i<n;i++)step();if(render)draw();}};
  function tick(){const now=clock.now();acc+=Math.max(0,Math.min(.25,now-last));last=now;while(acc>=STEP){step();acc-=STEP;}draw();}
  function frame(){tick();requestAnimationFrame(frame);}
  reset();scene=['title','play','figures'].includes(params.get('scene'))?params.get('scene'):'title';
  if(scene==='play'&&(params.has('stage')||params.has('reveal')))start();
  fit();
  addEventListener('resize',fit);
  if(params.get('manual')!=='1'){requestAnimationFrame(frame);setInterval(()=>{if(!document.hidden&&clock.now()-last>.1)tick();},50);}
})();
