// Node-only regression checks for camera geometry and device input; no browser automation.
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm'),assert=require('node:assert/strict');
const root=path.resolve(__dirname,'..'),noop=()=>{};
function context(){
  return new Proxy({globalAlpha:1,createRadialGradient:()=>({addColorStop:noop}),createLinearGradient:()=>({addColorStop:noop})},{
    get:(target,key)=>key in target?target[key]:(...args)=>{for(const arg of args)if(typeof arg==='number')assert(Number.isFinite(arg),`${key}: nonfinite drawing coordinate`);}
  });
}
function surface(){return {width:1280,height:720,style:{},listeners:{},classList:{add:noop,remove:noop},
  getContext:()=>context(),getBoundingClientRect:()=>({left:0,top:0,width:1280,height:720}),
  addEventListener(name,fn){this.listeners[name]=fn;},focus:noop,setPointerCapture:noop,setAttribute:noop,toggleAttribute:noop};}
function setup(kind,search=`?stage=3&mini=${kind}&manual=1`){
  const elements={},document={body:{dataset:{}},hidden:false,addEventListener:noop,createElement:surface,
    getElementById:id=>elements[id]??(elements[id]=surface())};
  const box={console,document,URLSearchParams,location:{search},performance:{now:()=>0},
    innerWidth:1280,innerHeight:720,devicePixelRatio:1,matchMedia:()=>({matches:false}),addEventListener:noop};
  box.window=box;vm.createContext(box);
  for(const file of ['config.js','minigames.js','view3d.js','desktop.js'])vm.runInContext(fs.readFileSync(path.join(root,file),'utf8'),box);
  const factory=box.createLoadingView3D;
  box.createLoadingView3D=ctx=>{const view=factory(ctx),render=view.render;view.render=args=>{box.renderArgs=args;return box.projection=render(args);};return view;};
  vm.runInContext(fs.readFileSync(path.join(root,'game.js'),'utf8'),box);
  return {box,elements,game:box.game};
}
let geometryChecks=0;
{
  const {box}=setup(1),view=box.createLoadingView3D(context());
  for(const edge of [.33,.55,.78].map(n=>n*1080))for(const head of [[0,-49],[27,-43]]){
    const args={x:edge+72,fillX:edge,jump:0,tether:72,effort:0,rig:{head,limbs:[],sweat:[]},personScale:1.45,width:126,
      terrain:1,outside:1,ribbonWidth:64,obstacles:[],stations:[{x:edge,kind:0,texture:{}}],activeKind:0,
      yaw:.58,pitch:.6,distance:1720,focal:1460,targetY:120,deviceWidth:168,firstPersonFocal:580,firstPersonEyeBack:108,gateLead:25};
    const exterior=view.render(args).stationPoint(640,360);
    for(const focus of [0,.2,.5,.8,1]){
      const projection=view.render({...args,focus});
      for(const target of [[425,300],[860,484],[933,390],[922,540]]){
        const screen=projection.stationPoint(...target),local=projection.stationHit(screen.x,screen.y);
        assert(local&&Math.hypot(local.x-target[0],local.y-target[1])<1e-6,'perspective hit must match visible control');geometryChecks++;
        if(focus===1)assert(screen.x>0&&screen.x<1280&&screen.y>0&&screen.y<720,'operating control stays visible');
      }
      if(focus===0){const same=projection.stationPoint(640,360);assert(Math.hypot(same.x-exterior.x,same.y-exterior.y)<1e-8,'camera join must preserve exterior projection');}
      if(focus===1)assert(projection.tether.x>0&&projection.tether.x<1280&&projection.tether.y>0&&projection.tether.y<720,'rope attachment stays visible');
    }
  }
}
for(const kind of [1,2,3]){
  const {box,elements,game}=setup(kind);game.press('Enter');game.step();
  assert.equal(game.state.phase,'error-stop');assert(game.events.some(e=>e.type==='loading-error'));const start=game.state.runX,bar=game.state.barX;
  game.hold('ArrowRight',true);game.hold('Space',true);game.step(20);assert.equal(game.state.runX,start);
  assert.equal(game.state.phase,'error-stop');assert.equal(game.state.mini.pressure,.22,'error encounter must not accept repair input');
  game.press('KeyP');game.step();const time=game.state.focusTime,fxAge=game.state.fx.age;game.step(60);assert.equal(game.state.focusTime,time);assert.equal(game.state.fx.age,fxAge);
  game.press('KeyP');game.step();game.step(180);assert.equal(game.state.phase,'mini');
  if(kind===2){game.state.travelStarted=true;game.state.travelBlend=1;game.step(0);}
  const event=(type,x,y)=>elements.game.listeners[type]({clientX:x,clientY:y,pointerId:1,preventDefault:noop});
  const touch=(type,x,y)=>{const p=box.projection.stationPoint(x,y);event(type,p.x,p.y);};
  if(kind===1){
    for(const [source,target] of [[0,2],[1,0],[2,1]]){
      touch('pointerdown',425,300+source*92);touch('pointermove',860,300+target*92);touch('pointerup',860,300+target*92);game.step();
    }
  }else if(kind===2){
    event('pointerdown',50,50);assert.equal(game.state.mini.pointerHeld,false,'empty space must not operate pump');
    touch('pointerdown',933,390);assert.equal(game.state.mini.pointerHeld,true);
    event('pointercancel',50,50);assert.equal(game.state.mini.pointerHeld,false);
    game.hold('Space',true);game.step(220);assert.equal(game.state.mini.solved,false,'permanent pumping must not solve');game.hold('Space',false);
    for(let i=0;i<900&&!game.state.mini.solved;i++){game.hold('Space',game.state.mini.pressure<.65);game.step(1,false);}
  }else{
    event('pointerdown',50,50);assert(!game.state.mini.tap,'empty space must not activate button');
    for(const target of [-.5,2.2,.8]){game.state.mini.angle=target-box.CONFIG.syncSpeed.value/60;touch('pointerdown',922,540);game.step();}
  }
  assert(game.state.mini.solved,`device ${kind} solves through its controls`);
  assert.equal(game.state.fx.kind,'clear','every input method fires repair burst');
  for(let i=0;i<120&&game.state.phase==='mini';i++)game.step(1,false);
  assert.equal(game.state.phase,'gate-open');game.step(25);
  const opening=box.renderArgs.stations.find(s=>s.kind===kind-1);assert(opening.open>0&&opening.open<1,'gate leaves open before removing mission');
  assert.equal(game.state.barX,bar,'bar waits for an open passage');
  for(let i=0;i<100&&game.state.phase==='gate-open';i++)game.step(1,false);
  assert.equal(game.state.phase,'gate-pass');game.step(30);
  const heldGate=box.renderArgs.stations.find(s=>s.kind===kind-1);
  assert(heldGate&&heldGate.open===1&&heldGate.fade===0,'open gate remains while the friend starts hauling through it');
  assert.equal(heldGate.x,bar,'gate stays fixed while bar advances');assert(game.state.barX>bar);
  game.press('KeyP');game.step();const passTime=game.state.focusTime,passBar=game.state.barX;game.step(40);
  assert.equal(game.state.focusTime,passTime);assert.equal(game.state.barX,passBar,'pause freezes traversal');
  game.press('KeyP');game.step();game.step(120);
  const departing=box.renderArgs.stations.find(s=>s.kind===kind-1);assert(departing.fade>0);
  const geometry=box.createLoadingView3D(context()),gatePlane=geometry.positionAt(bar+8)[0]+box.CONFIG.gateLead.value;
  assert(geometry.positionAt(game.state.barX)[0]>gatePlane+4,'filled bar passes gate before it fades');
  assert.equal(geometry.positionAt(game.state.barX+8)[1],geometry.positionAt(bar+8)[1],'walkthrough finishes on same horizontal ledge');
  for(let i=0;i<240&&game.state.phase!=='run';i++)game.step(1,false);
  assert.equal(game.state.phase,'run');assert.equal(game.state.layer,3);
  assert.equal(game.state.runX,start+box.CONFIG.gatePassDistance.value);assert.equal(game.state.barX,bar+box.CONFIG.gatePassDistance.value);
  assert(game.events.some(e=>e.type==='gate-crossed'));assert.equal(game.state.runX-game.state.barX,72,'same bar remains tethered after crossing');
  assert(game.state.miniDone[kind-1]);assert.equal(game.state.mini,null);game.step(0);
  if(kind===2)assert.equal(box.renderArgs.travel,1,'repair and crossing keep the active first-person travel view');
  assert(!box.renderArgs.stations.some(s=>s.kind===kind-1),'cleared mission is removed immediately');
  game.state.miniDone.fill(true);game.state.barX=1080*.94-72;game.state.runX=1080*.94;game.step();
  assert.equal(game.state.phase,'gap-zoom');assert.equal(box.renderArgs.stations.length,0,'no solved gates in map transition');
  for(let i=0;i<300&&game.state.phase==='gap-zoom';i++)game.step(1,false);
  assert.equal(game.state.layer,4);game.state.miniDone.fill(false);game.step(0);
  assert.equal(box.renderArgs.stations.length,0,'next map never renders prior mission locations');
}
{
  const {game,elements}=setup(0,'?manual=1');elements.start.listeners.click();
  assert.equal(game.state.phase,'desk-click','semantic monitor button triggers same opening');
}
{
  const {game,box,elements}=setup(0,'?manual=1'),desktop=box.createLoadingDesktop(context()),r=desktop.buttonRect;
  assert.equal(game.scene,'title');assert.equal(parseFloat(elements.start.style.left),r.x);
  elements.game.listeners.pointerdown({clientX:20,clientY:20,preventDefault:noop});assert.equal(game.scene,'title','room click cannot start');
  elements.game.listeners.pointerdown({clientX:r.x+r.w/2,clientY:r.y+r.h/2,preventDefault:noop});
  assert.equal(game.state.phase,'desk-click');elements.start.listeners.click();
  assert.equal(game.events.filter(e=>e.type==='desktop-mouse-click').length,1,'single click only starts once');
  game.step(6);assert.equal(game.state.progress,0,'mouse press does not auto-load');
  game.press('KeyP');game.step();const deskTime=game.state.deskTime;game.step(40);assert.equal(game.state.deskTime,deskTime);
  game.press('KeyP');game.step();
  for(let i=0;i<120&&game.state.phase==='desk-click';i++)game.step(1,false);
  assert.equal(game.state.phase,'loading');assert.equal(game.state.progress,0);assert(game.state.desktopActive,'computer view remains after START');
  assert(!game.events.some(e=>e.type==='desktop-screen-entered'));
  for(const p of [{x:-500,y:-500},{x:9000,y:9000}])assert(desktop.onScreen(desktop.clampPointer(p)),'cursor cannot leave monitor');
}
{
  const {game,box}=setup(0,'?manual=1');game.press('Enter');game.step();assert.equal(game.state.phase,'desk-click','keyboard fallback follows same mouse-click opening');
  game.step(Math.ceil(box.CONFIG.desktopClickHold.value*60)+1);assert.equal(game.state.phase,'loading');
  assert(!game.events.some(e=>e.type==='story'),'START does not show story');game.hold('ArrowRight',true);
  for(let i=0;i<600&&game.state.phase==='loading';i++)game.step(1,false);
  assert.equal(game.state.phase,'story');assert.equal(game.state.progress,.7);assert.equal(game.state.zoom,0);assert(game.state.desktopActive,'story is shown before leaving desk');
  game.step(120,false);assert.equal(game.state.progress,.7);assert.equal(game.state.phase,'story');
  game.press('KeyP');game.step();const t=game.state.storyTime;game.step(60);assert.equal(game.state.storyTime,t);
  game.press('KeyP');game.step();
  for(let i=0;i<400&&game.state.phase==='story';i++)game.step(1,false);
  assert.equal(game.state.phase,'zoom');assert.equal(game.state.zoom,0,'zoom starts after both story pages');
  game.step(Math.ceil((box.CONFIG.zoomSeconds.value+box.CONFIG.desktopEnterSeconds.value)*60)+2);assert.equal(game.state.phase,'pull');
  assert.equal(game.state.desktopActive,false);assert(game.events.some(e=>e.type==='desktop-screen-entered'));
}
{
  const {game,box}=setup(0,'?stage=3&manual=1');game.press('Enter');game.step();
  const bar=game.state.barX;game.step(40);assert.equal(game.state.travelBlend,0,'outside composition remains until right input');
  game.hold('ArrowRight',true);game.step();assert(game.state.travelStarted);assert.equal(game.state.barX,bar,'camera enters before movement');
  game.press('KeyP');game.step();const blend=game.state.travelBlend;game.step(30);assert.equal(game.state.travelBlend,blend);
  game.press('KeyP');game.step();
  for(let i=0;i<150&&game.state.travelBlend<1;i++)game.step(1,false);
  assert.equal(game.state.travelBlend,1);game.hold('ArrowRight',true);
  for(let i=0;i<100&&game.state.phase==='run';i++)game.step(1,false);
  game.step(0);assert.equal(box.renderArgs.travel,1);assert(game.state.barX>bar,'first-person camera follows actual bar movement');
}
{
  const {game,elements}=setup(1,'?stage=3&mini=1&manual=1');
  assert.equal(game.jumpStage('missing'),false);assert.equal(game.scene,'title');
  for(const preset of game.stages){
    game.hold('ArrowRight',true);game.hold('Space',true);elements['jump-'+preset.key].listeners.click();
    assert.equal(game.stageMenuOpen,false);assert.equal(game.state.charge,0);assert.equal(game.state.travelBlend,0);
    if(preset.key==='title')assert.equal(game.scene,'title');
    else if(preset.key==='loading')assert(game.state.desktopActive&&game.state.phase==='loading');
    else if(preset.key==='story')assert(game.state.desktopActive&&game.state.progress===.7&&game.state.phase==='story');
    else if(preset.key==='reveal')assert.equal(game.state.phase,'pull');
    else if(['cable','pressure','sync'].includes(preset.key)){
      const n=['cable','pressure','sync'].indexOf(preset.key);assert.equal(game.state.mini.kind,n);assert.equal(game.state.phase,'error-stop');
      for(let i=0;i<n;i++)assert(game.state.miniDone[i]);
    }else assert.equal(game.state.phase,'run');
  }
  game.jumpStage('route');const bar=game.state.barX;game.step(30);assert.equal(game.state.barX,bar,'jump clears held movement');
  game.jumpStage('loading');game.hold('ArrowRight',true);game.step(10);
  game.press('F2');game.step();assert(game.stageMenuOpen);const t=game.state.t,p=game.state.progress;game.step(120);
  assert.equal(game.state.t,t);assert.equal(game.state.progress,p,'stage menu freezes simulation');
  game.press('Escape');game.step();assert(!game.stageMenuOpen);game.step(20);assert.equal(game.state.progress,p,'menu clears held input');
  elements['jump-pressure'].listeners.click();game.step(30);game.press('KeyR');game.step();assert.equal(game.state.mini.kind,1,'R restarts selected preset instead of URL');
  elements['jump-2d'].listeners.click();elements['stage-next'].listeners.click();assert.equal(game.state.layer,2);
  elements['stage-prev'].listeners.click();assert.equal(game.state.layer,1);
  game.jumpStage('title');elements.start.listeners.click();assert.equal(game.state.phase,'desk-click');assert.equal(game.state.layer,0,'menu title starts full intro despite review URL');
}
console.log(`PASS: all stage jumps, menu freeze/close, previous/next and restart; desk through 70%; ${geometryChecks} perspective hits; first-person travel and all gate crossings.`);
