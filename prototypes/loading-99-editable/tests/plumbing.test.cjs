// PROTOTYPE - NOT FOR PRODUCTION
const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const root=path.resolve(__dirname,'..');
function setup(){
 const context=vm.createContext({window:{},Math});
 for(const name of ['plumbing-config.js','plumbing.js'])vm.runInContext(fs.readFileSync(path.join(root,name),'utf8'),context);
 const api=context.window.PipePuzzle,cfg=context.window.PLUMBING_CONFIG;
 return {api,cfg,m:api.create(cfg),context};
}
function advance(api,m,seconds,fps=120,input={}){for(let i=0;i<Math.round(seconds*fps);i++)api.update(m,1/fps,input);}
function connectAll(api,m){
 for(const row of m.tiles)for(const tile of row){tile.rot=tile.solutionRot;tile.visRot=tile.rot*Math.PI/2;tile.turnT=0;}
 api.rebuild(m);
}

test('the fixed pipe layout starts unsolved and has a valid complete route',()=>{
 const {api,m,cfg}=setup();
 assert.equal(m.tiles.length,3);assert.equal(m.tiles[0].length,5);
 assert.equal(m.solved,false);assert.equal(m.destinationFill,0);
 assert.equal(m.pathConnected,false);
 connectAll(api,m);
 assert.equal(m.pathConnected,true);
 assert.equal(m.order.length,cfg.route.length);
});

test('clicking a distant pipe walks the character there before turning it',()=>{
 const {api,m,cfg}=setup();
 const tile=m.tiles[0][2],rot=tile.rot,start={...m.player};
 assert.equal(api.requestTurn(m,0,2),true);
 api.update(m,1/60,{});
 assert.equal(tile.rot,rot);
 assert.ok(Math.hypot(m.player.x-start.x,m.player.y-start.y)<=cfg.walkSpeed/60+1e-9);
 advance(api,m,2);
 assert.equal(tile.rot,rot+1);
 const point=api.valvePoint(m,0,2);
 assert.ok(Math.hypot(m.player.x-point.x,m.player.y-point.y)<1e-8);
 assert.equal(m.turns,1);
});

test('keyboard walking moves the character and remote interaction does not rotate pipes',()=>{
 const {api,m,cfg}=setup();
 m.player.x=cfg.walkMargin;m.player.y=cfg.walkMinY;
 const rotations=JSON.stringify(m.tiles.map(row=>row.map(t=>t.rot)));
 api.update(m,1/60,{interact:true});
 assert.equal(JSON.stringify(m.tiles.map(row=>row.map(t=>t.rot))),rotations);
 const x=m.player.x;
 api.update(m,0.25,{dx:1,dy:0});
 assert.ok(Math.abs(m.player.x-x-cfg.walkSpeed*0.25)<1e-9);
});

test('water fills consecutive reciprocal connections instead of instantly powering the exit',()=>{
 const {api,m}=setup();connectAll(api,m);
 api.update(m,1/120,{});
 assert.ok(m.tiles[1][0].fill>0);
 assert.equal(m.tiles[1][4].fill,0);assert.equal(m.destinationFill,0);assert.equal(m.solved,false);
 advance(api,m,4);
 assert.equal(m.destinationFill,1);assert.equal(m.solved,true);assert.equal(m.done,true);
});

test('breaking the inlet drains downstream water and never completes a disconnected exit',()=>{
 const {api,m}=setup();connectAll(api,m);advance(api,m,1.2);
 assert.ok(m.tiles[0][1].fill>0);
 m.tiles[1][0].rot=1;api.rebuild(m);advance(api,m,1);
 assert.equal(m.pathConnected,false);
 assert.equal(m.tiles[0][1].fill,0);assert.equal(m.destinationFill,0);assert.equal(m.solved,false);
});

test('the four wrong valves can be solved by physically walking and turning each once',()=>{
 const {api,m,cfg}=setup();
 for(const [r,c] of cfg.scramble){api.requestTurn(m,r,c);advance(api,m,2);}
 advance(api,m,4);
 assert.equal(m.turns,4);assert.equal(m.destinationFill,1);assert.equal(m.done,true);
});

test('water simulation and completion use the same timing at 30 and 120 FPS',()=>{
 const results=[];
 for(const fps of [30,120]){
  const {api,m}=setup();connectAll(api,m);advance(api,m,1,fps);
  results.push(m.tiles.flat().map(t=>t.fill));
 }
 results[0].forEach((v,i)=>assert.ok(Math.abs(v-results[1][i])<1e-9));
});

test('stage seven waits for water at the destination then transitions once to eight',()=>{
 const {context}=setup();
 const html=fs.readFileSync(path.join(root,'99_singularity_loading (3).html'),'utf8');
 const marker=html.indexOf('    // STAGE 7 ');
 const a=html.indexOf('    const PIPE_BASE',marker),end=html.indexOf('    // STAGE 8 ',a);
 const code=html.slice(a,html.lastIndexOf('    // =========================================================================',end));
 vm.runInContext(`const LW=1280,LH=720;
 const clamp=(v,a,b)=>Math.max(a,Math.min(b,v));
 let state='',globalPct=0,stateTime=0,transitions=0,transition;
 const keys={},justPressed={},pointer={justDown:false};
 const SFX={pipeClick(){},lock(){}};const syncUI=()=>{};function initStage8(){}
 function startTrans(type,duration,next,options){state='TRANS';transitions++;transition={type,duration,next,options};}
 ${code}
 initStage7();
 for(const row of s7.tiles)for(const t of row){t.rot=t.solutionRot;t.visRot=t.rot*Math.PI/2;t.turnT=0;}
 computeS7Flow();updateStage7(1/120);
 `,context);
 assert.equal(vm.runInContext('state',context),'S7');
 assert.equal(vm.runInContext('s7.solved',context),false);
 vm.runInContext('for(let i=0;i<600;i++)updateStage7(1/120)',context);
 assert.equal(vm.runInContext('state',context),'TRANS');
 assert.equal(vm.runInContext('transitions',context),1);
 assert.equal(vm.runInContext('transition.options.toStage',context),8);
 assert.equal(vm.runInContext('globalPct',context),99.83);
});
