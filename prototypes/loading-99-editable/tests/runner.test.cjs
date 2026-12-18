// PROTOTYPE - NOT FOR PRODUCTION
// Run: node --test prototypes/loading-99-editable/tests/runner.test.cjs
const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const root=path.resolve(__dirname,'..');
const html=fs.readFileSync(path.join(root,'99_singularity_loading (3).html'),'utf8');
const start=html.indexOf('    const s6Run =');
const end=html.indexOf('    function drawStage6(',start);
const code=html.slice(start,end);
function game(){
 const context=vm.createContext({window:{addEventListener(){}},Math:Object.create(Math)});
 context.Math.random=()=>0.1;
 const config=path.join(root,'runner-config.js');
 if(fs.existsSync(config))vm.runInContext(fs.readFileSync(config,'utf8'),context);
 vm.runInContext(`
 const clamp=(v,a,b)=>Math.max(a,Math.min(b,v)),lerp=(a,b,t)=>a+(b-a)*t;
 let state='',stateTime=0,globalPct=0,failCount=0,transitions=0,steps=0;
 const keys={},justPressed={},pointer={down:false};
 const SFX={step(){steps++;},hit(){},tone(){},lock(){}};
 const syncUI=()=>{};function initStage7(){}
 function startTrans(){state='TRANS';transitions++;}
 ${code}
 initStage6();
 function tick(dt){stateTime+=dt;updateStage6(dt);for(const key in justPressed)justPressed[key]=false;}
 `,context);
 return source=>vm.runInContext(source,context);
}

test('holding either crouch key for ten seconds stays down and releasing stands up',()=>{
 for(const key of ['ArrowDown','KeyS']){
  const run=game();
  run(`s6Run.obs=[];keys.${key}=justPressed.${key}=true;for(let i=0;i<1200;i++)tick(1/120);`);
  assert.equal(run('s6Run.crouching ?? (s6Run.slideT>0)'),true);
  assert.equal(run('steps'),1);
  run(`keys.${key}=false;tick(1/60);`);
  assert.equal(run('s6Run.crouching ?? (s6Run.slideT>0)'),false);
 }
});

test('a long-held crouch still clears an overhead obstacle',()=>{
 const run=game();
 run(`s6Run.obs=[];keys.ArrowDown=justPressed.ArrowDown=true;for(let i=0;i<240;i++)tick(1/60);
   s6Run.obs=[{id:'high',lane:0,baseLane:0,kind:'high',courseZ:s6Run.dist+120,z:340,moveAmp:0}];
   keys.ArrowUp=true;for(let i=0;i<90;i++)tick(1/60);`);
 assert.equal(run('failCount'),0);
 assert.equal(run('s6Run.obs.some(ob=>ob.id==="high")'),false);
});

test('the stage starts with exactly eighteen fixed uniquely identified obstacles',()=>{
 const run=game();
 assert.equal(run('s6Run.obs.length'),18);
 assert.equal(run('new Set(s6Run.obs.map(ob=>ob.id)).size'),18);
 assert.equal(run('s6Run.obs.every(ob=>ob.z===window.RUNNER_CONFIG.playerZ+ob.courseZ)'),true);
 assert.equal(run(`s6Run.obs.every((a,i)=>s6Run.obs.every((b,j)=>i===j||a.courseZ!==b.courseZ||a.lane!==b.lane))`),true);
 const positions=run('JSON.stringify(s6Run.obs.map(({id,lane,kind,courseZ})=>({id,lane,kind,courseZ})))');
 run('initStage6()');
 assert.equal(run('JSON.stringify(s6Run.obs.map(({id,lane,kind,courseZ})=>({id,lane,kind,courseZ})))'),positions);
});

test('automatic running without input only consumes the fixed obstacle budget',()=>{
 const run=game();const ids=JSON.parse(run('JSON.stringify(s6Run.obs.map(ob=>ob.id))'));
 assert.equal(ids.length,18);
 let previous=ids.length;
 for(let i=0;i<3600;i++){
  run('tick(0.05)');const left=JSON.parse(run('JSON.stringify(s6Run.obs.map(ob=>ob.id))'));
  assert.ok(left.length<=previous);assert.ok(left.every(id=>ids.includes(id)));previous=left.length;
 }
 assert.equal(run('state'),'TRANS');assert.equal(run('transitions'),1);
 assert.equal(run('s6Run.obs.length'),0);
});

test('forward motion starts without holding a key or mouse and resumes after release',()=>{
 const run=game();run('s6Run.obs=[];for(let i=0;i<60;i++)tick(1/60)');
 assert.ok(run('s6Run.dist')>700);assert.equal(run('s6Run.hauling'),true);
 assert.ok(run('s6Run.speed')>=700&&run('s6Run.speed')<=900);
 const distance=run('s6Run.dist');
 run('keys.ArrowUp=true;tick(1/60);keys.ArrowUp=false;pointer.down=false;for(let i=0;i<60;i++)tick(1/60)');
 assert.ok(run('s6Run.dist')>distance+700);
});

test('repeated collisions cannot spawn waves or shift obstacle spacing and the course ends',()=>{
 const run=game();
 const ids=JSON.parse(run('JSON.stringify(s6Run.obs.map(ob=>ob.id))'));
 assert.equal(ids.length,18);
 run('keys.ArrowUp=true');
 for(let i=0;i<3600&&run('state')==='S6';i++){
  run('tick(1/60)');
  const remaining=JSON.parse(run('JSON.stringify(s6Run.obs)'));
  assert.ok(remaining.length<=18);
  assert.ok(remaining.every(ob=>ids.includes(ob.id)));
  assert.equal(run('s6Run.obs.every(ob=>Math.abs(ob.z-(window.RUNNER_CONFIG.playerZ+ob.courseZ-s6Run.dist))<1e-8)'),true);
 }
 assert.ok(run('failCount')>0);
 assert.equal(run('state'),'TRANS');
 assert.equal(run('transitions'),1);
});

test('one collision is consumed once and all other obstacles share the same course offset',()=>{
 const run=game();
 run(`s6Run.dist=80;s6Run.prog=80/window.RUNNER_CONFIG.courseLength;s6Run.speed=780;keys.ArrowUp=true;
 s6Run.obs=[{id:'hit',lane:0,kind:'pillar',courseZ:120,z:260},
 {id:'later',lane:0,kind:'high',courseZ:1020,z:1160}];tick(0.05);`);
 assert.equal(run('failCount'),1);
 assert.equal(run('s6Run.obs.some(ob=>ob.id==="hit")'),false);
 assert.equal(run('s6Run.obs[0].z'),run('window.RUNNER_CONFIG.playerZ+1020-s6Run.dist'));
 run('keys.ArrowUp=false;for(let i=0;i<30;i++)tick(1/60)');
 assert.equal(run('failCount'),1);
 assert.equal(run('s6Run.obs.length'),1);
});

test('jump still clears a low barrier and crouch starts again after landing',()=>{
 const run=game();
 run(`s6Run.obs=[{id:'low',lane:0,kind:'low',courseZ:180,z:400}];
 keys.ArrowUp=true;justPressed.Space=true;tick(1/60);
 keys.ArrowDown=true;for(let i=0;i<90;i++)tick(1/60);`);
 assert.equal(run('failCount'),0);
 assert.equal(run('s6Run.obs.length'),0);
 assert.equal(run('s6Run.crouching'),true);
});
