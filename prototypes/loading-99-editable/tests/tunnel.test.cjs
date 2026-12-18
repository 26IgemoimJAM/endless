// PROTOTYPE - NOT FOR PRODUCTION
const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const root=path.resolve(__dirname,'..');
const html=fs.readFileSync(path.join(root,'99_singularity_loading (3).html'),'utf8');
const a=html.indexOf('    const s3 ='),b=html.indexOf('    function drawStage3(',a);
const code=html.slice(a,b);
function game(){
 const context=vm.createContext({window:{},Math:Object.create(Math)});context.Math.random=()=>0.4;
 const config=path.join(root,'tunnel-config.js');
 if(fs.existsSync(config))vm.runInContext(fs.readFileSync(config,'utf8'),context);
 vm.runInContext(`
 const clamp=(v,a,b)=>Math.max(a,Math.min(b,v)),lerp=(a,b,t)=>a+(b-a)*t;
 const normAngle=v=>Math.atan2(Math.sin(v),Math.cos(v));
 let state='',stateTime=0,globalPct=0,failCount=0,transitions=0,transition;
 const keys={},justPressed={},pointer={down:false,justDown:false,justUp:false,x:640};
 const SFX={hit(){},tone(){},lock(){},step(){}};const syncUI=()=>{};
 const s6Run={knockbackT:0,spawnT:0,hauling:false,prog:0,obs:[]};
 function initStage4(){};function startTrans(type,duration,next,options){state='TRANS';transitions++;transition={type,duration,next,options};}
 ${code}
 initStage3();
 function tick(dt){stateTime+=dt;updateStage3(dt);for(const key in justPressed)justPressed[key]=false;pointer.justDown=pointer.justUp=false;}
 `,context);
 return source=>vm.runInContext(source,context);
}

test('forward motion and progress happen without any input at a moderate capped speed',()=>{
 const run=game();run('s3.obstacles=[];s3.orbs=[];for(let i=0;i<120;i++)tick(1/60)');
 assert.ok(run('s3.prog')>0.1);
 assert.ok(run('s3.dist')>1000);
 assert.ok(run('s3.speed')>=500&&run('s3.speed')<=720);
});

test('holding either direction completes repeated revolutions without stopping at a wall',()=>{
 for(const [key,sign] of [['ArrowRight',1],['KeyA',-1]]){
  const run=game();run(`s3.obstacles=[];s3.orbs=[];keys.${key}=true;for(let i=0;i<480;i++)tick(1/60)`);
  assert.ok(run('s3.angle')*sign>Math.PI*4);
  const before=run('s3.angle');run('for(let i=0;i<60;i++)tick(1/60)');
  assert.ok((run('s3.angle')-before)*sign>1);
 }
});

test('holding a drag to one side steers continuously beyond a complete circle',()=>{
 const run=game();run(`s3.obstacles=[];s3.orbs=[];pointer.down=pointer.justDown=true;pointer.x=500;tick(1/60);
 pointer.x=750;for(let i=0;i<360;i++)tick(1/60);`);
 assert.ok(run('s3.angle')>Math.PI*2);
 run('pointer.down=false;pointer.justUp=true;tick(1/60)');
 const before=run('s3.angle');run('for(let i=0;i<120;i++)tick(1/60)');
 assert.ok(run('s3.angle')>=before);
 assert.ok(Math.abs(run('s3.angVel'))<0.001);
});

test('stage three never mutates runner obstacle state',()=>{
 const run=game();const before=run('JSON.stringify(s6Run)');
 run('for(let i=0;i<180;i++)tick(1/60)');
 assert.equal(run('JSON.stringify(s6Run)'),before);
});

test('collision uses circular angular distance across multiple turns and keeps moving forward',()=>{
 const run=game();
 run(`s3.angle=Math.PI*8;s3.orbs=[];
 s3.obstacles=[{id:99,courseZ:30,baseAng:0,ang:0,z:170,rotSpd:0,span:0.65,low:false,label:'ERR_404'}];tick(1/60);`);
 assert.equal(run('failCount'),1);
 assert.ok(run('s3.speed')>0);
 assert.equal(run('s3.obstacles.length'),0);
 const distance=run('s3.dist');run('tick(1/60)');assert.ok(run('s3.dist')>distance);
});

test('jump remains available and the automatic course transitions exactly once to stage four',()=>{
 const run=game();run('s3.obstacles=[];s3.orbs=[];justPressed.Space=true;tick(1/60)');
 assert.ok(run('s3.jumpH')>0);
 run(`for(let i=0;i<1800&&state==='S3';i++)tick(1/60)`);
 assert.equal(run('state'),'TRANS');assert.equal(run('transitions'),1);
 assert.equal(run('transition.options.fromStage'),3);assert.equal(run('transition.options.toStage'),4);
 run('tick(1)');assert.equal(run('transitions'),1);
});

test('speed and rotation remain consistent at 30 and 120 FPS',()=>{
 const values=[];
 for(const fps of [30,120]){
  const run=game();run('s3.obstacles=[];s3.orbs=[];keys.KeyD=true');
  run(`for(let i=0;i<${fps*3};i++)tick(${1/fps})`);
  values.push([run('s3.dist'),run('s3.angle')]);
 }
 assert.ok(Math.abs(values[0][0]-values[1][0])<1e-6);
 assert.ok(Math.abs(values[0][1]-values[1][1])<1e-6);
});
