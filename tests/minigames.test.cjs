const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');

// Run the same input handlers and physics without a browser or an audio clock.
function setup(mode){
  const env=vm.createContext({window:{},mode,fx:{fill:0},elapsed:0,rate:1.5,
    clamp:(v,a=0,b=1)=>Math.max(a,Math.min(v,b)),burst(){},done:false,
    finish(){env.done=true}});
  const run=src=>vm.runInContext(src,env);
  for(const name of ['plumbing-config.js','plumbing.js','minigames.js']){
    run(fs.readFileSync(path.join(__dirname,'..',name),'utf8'));
  }
  run('Math.random=()=>.5');
  const game=run('extraStages.find(s=>s.mode===mode).create()');
  function advance(seconds){
    for(let i=0;i<Math.round(120*seconds)&&!env.done;i++){
      env.elapsed+=1/120;
      game.update(1/120);
    }
  }
  return {env,game,advance,run};
}

test('hammer accepts either cue and a miss preserves completed hits',()=>{
  const {env,game,advance}=setup('hammer');
  // First hit uses the slider before the shrinking ring reaches the band.
  advance(.35/(.88*Math.sqrt(env.rate)));
  game.down();
  assert.equal(env.fx.fill,.225);
  advance(.17);
  game.key('Space');
  assert.equal(env.fx.fill,.225);
  for(let count=1;count<4;count++){
    advance(43/(64+count*9)/Math.sqrt(env.rate));
    game.key('Enter');
  }
  assert.ok(env.done);
});

test('a fall preserves the first stroke so another stroke can complete the route',()=>{
  const {env,game,advance}=setup('path');
  game.down(-250,-36);
  game.move(-155,48);
  game.key('Space');
  advance(3);
  assert.equal(env.fx.fill,0);
  assert.ok(!env.done);
  game.down(-155,48);
  game.move(160,48);
  game.move(245,-36);
  game.key('Enter');
  advance(4);
  assert.ok(env.done);
});

test('balance needs traction and can be cleared by correcting the tilt',()=>{
  const {env,game,advance,run}=setup('balance');
  advance(.25);
  assert.equal(env.fx.fill,.9*.08);
  run("held.add('Space')");
  let previous=game.tilt();
  for(let i=0;i<1200&&!env.done;i++){
    const angle=game.tilt();
    const correction=angle*3+(angle-previous)*120;
    run("held.delete('ArrowLeft');held.delete('ArrowRight')");
    if(correction>.04)run("held.add('ArrowLeft')");
    if(correction<-.04)run("held.add('ArrowRight')");
    previous=angle;
    advance(1/120);
  }
  assert.ok(env.done);
});

test('pipe clicks reach all four valves and wait for the outlet to fill',()=>{
  const {env,game,advance}=setup('pipes');
  for(const [x,y] of [[-104,0],[0,-104],[104,0],[208,104]]){
    game.down(x,y);
    advance(1.1);
  }
  assert.ok(!env.done);
  advance(4);
  assert.ok(env.done);
});

test('tow takes damage at centre and can recover by dragging away',()=>{
  const {env,advance,run}=setup('tow');
  run("held.add('Space')");
  advance(4);
  assert.ok(env.fx.fill<.9*(.08+.095*4-.09));
  run("held.clear();contact={x:0,y:-110}");
  advance(11);
  assert.ok(env.done);
});
