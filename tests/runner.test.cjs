const test=require('node:test'),assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');

function setup(){
  let clears=0;
  const env=vm.createContext({window:{},fx:{},contact:null,
    clamp:(x,a=0,b=1)=>Math.max(a,Math.min(x,b)),finish(){clears++}});
  for(const name of ['motion.js','minigames.js','runner-config.js','runner.js']){
    vm.runInContext(fs.readFileSync(path.join(__dirname,'..',name),'utf8'),env);
  }
  const game=vm.runInContext('runnerGame()',env);
  return {game,s:game.state,cfg:env.window.RUNNER_CONFIG,clears:()=>clears,
    hold:k=>vm.runInContext('held',env).add(k)};
}
test('12 waves contain 18 obstacles, each with a free lane',()=>{
  const {cfg,s}=setup();
  assert.equal(s.obstacles.length,18);
  assert.equal(cfg.waves.length,12);
  assert.ok(cfg.waves.every(w=>new Set(w.map(o=>o.lane)).size<3));
});
test('jump, duck and lane change each clear their matching obstacle',()=>{
  for(const kind of ['low','high','pillar']){
    const {game,s,hold}=setup();
    s.obstacles[0].kind=kind;
    game.update(.96);
    if(kind==='low')game.key('Space');
    if(kind==='high')hold('KeyS');
    if(kind==='pillar')game.key('ArrowRight');
    game.update(.5);
    assert.ok(s.obstacles[0].passed);
    assert.equal(s.immune,0);
    assert.ok(s.dist>1000);
  }
});
test('knockback retires the obstacle and a lap can finish only once',()=>{
  const {game,s,clears}=setup();
  game.update(1.32);
  assert.ok(s.obstacles[0].passed&&s.speed<0&&s.dist<400);
  game.update(2);
  assert.equal(s.immune,0);
  assert.ok(s.dist>1000);
  game.update(60);
  game.update(1);
  assert.equal(clears(),1);
});
