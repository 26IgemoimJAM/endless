// PROTOTYPE - NOT FOR PRODUCTION
const test=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');

function setup(){
  let clears=0;
  const keys=new Set();
  const env=vm.createContext({window:{},canvas:{},document:{pointerLockElement:null},fx:{fill:0},
    clamp:(n,a=0,b=1)=>Math.max(a,Math.min(b,n)),
    downKey:(...codes)=>codes.some(code=>keys.has(code)),
    contact:null,note(){},burst(){},finish(){clears++},w:1280,h:720,scale:720/620});
  const run=code=>vm.runInContext(code,env);
  for(const name of ['motion.js','course.js','transition.js','maze-config.js','maze.js','maze-view.js'])
    run(fs.readFileSync(path.join(__dirname,'..',name),'utf8'));
  const game=run('mazeGame()'),cfg=env.window.MAZE_CONFIG;
  function tick(seconds,...directions){
    keys.clear();
    const codes={up:'KeyW',down:'KeyS',left:'KeyA',right:'KeyD'};
    directions.forEach(key=>keys.add(codes[key]||key));
    for(let left=seconds;left>1e-9;left-=1/120)game.update(Math.min(left,1/120));
  }
  return {env,game,cfg,run,tick,clears:()=>clears};
}

function routes(cfg){
  const {layout,entrance,exitRow}=cfg;
  const at=(x,z)=>x+z*layout[0].length;
  const neighbors=(x,z)=>[[x+1,z,'right'],[x-1,z,'left'],[x,z+1,'up'],[x,z-1,'down']]
    .filter(([X,Z])=>layout[Z]?.[X]==='.');
  const queue=[[entrance,0,[]]],seen=new Set([at(entrance,0)]);
  for(const [x,z,path] of queue)for(const [X,Z,key] of neighbors(x,z)){
    if(seen.has(at(X,Z)))continue;
    seen.add(at(X,Z));queue.push([X,Z,[...path,key]]);
  }
  return {cells:queue.length,
    deadEnds:queue.filter(([x,z])=>z>0&&x<layout[0].length-1&&neighbors(x,z).length===1).length,
    exitPath:queue.find(([x,z])=>z===exitRow&&x===layout[0].length-1)?.[2]};
}

test('only visited floor lights up, and the color stays after backtracking',()=>{
  const {game,cfg,run,tick}=setup();
  const {state}=game;
  tick(1,'right');
  assert.ok(state.player.x<2-cfg.radius+.01);
  assert.equal(state.player.z,.5);
  tick(1/cfg.speed,'up');
  tick(2/cfg.speed,'right');
  const painted=(x,z)=>state.painted.has(run(`mazeCell(${x},${z})`));
  assert.ok(painted(1,0)&&painted(2,1)&&painted(3,1));
  assert.ok(!painted(2,0)&&!painted(3,2));
  tick(1/cfg.speed,'left');
  assert.ok(painted(3,1));
});

test('the harder maze has a reachable exit and several blocked branches',()=>{
  const {cfg}=setup();
  const openCells=cfg.layout.join('').split('.').length-1;
  const {cells,deadEnds,exitPath}=routes(cfg);
  assert.equal(cells,openCells);
  assert.ok(exitPath.length>=30);
  assert.ok(deadEnds>=5);
});

test('escaping animates the new fill before completing, and exploring leaves the bar unchanged',()=>{
  const {env,game,cfg,tick,clears}=setup();
  for(const key of routes(cfg).exitPath)tick(1/cfg.speed,key);
  assert.ok(game.state.player.x<cfg.layout[0].length);
  assert.equal(clears(),0);
  assert.equal(env.fx.fill,0);
  tick(1/cfg.speed,'right');
  assert.ok(game.state.player.x>=cfg.layout[0].length);
  assert.ok(env.fx.fill>0&&env.fx.fill<.9);
  assert.equal(clears(),0);
  tick(2);
  assert.equal(clears(),1);
  assert.equal(env.fx.fill,.9);
});

test('the flat view places the maze entirely inside the unfilled part of the bar',()=>{
  const {run}=setup();
  for(const [width,height] of [[1280,720],[390,844]]){
    const [left,door,fillLeft,fillRight]=run(`
      w=${width};h=${height};scale=Math.min(w/1000,h/620);
      const camera${width}=mazeCamera(0);
      [camera${width}.project([0,0,0])[0],camera${width}.project([mazeExit.x,0,mazeExit.z])[0],
        flatBar.edge,flatBar.cap-flatBar.inset]`);
    assert.ok(Math.abs(left-fillLeft)<1e-8);
    assert.ok(Math.abs(door-fillRight)<1e-8);
  }
});

test('a drag moves the player while releasing lets the character stand still',()=>{
  const {env,game,tick}=setup();
  env.contact={x:-100,y:0};game.down(-100,0,'touch');
  env.contact.y=-120;
  tick(.2);
  assert.ok(game.state.player.z>.5);
  const z=game.state.player.z;
  game.up();env.contact=null;
  tick(.2);
  assert.equal(game.state.player.z,z);
});

test('turning right changes forward movement to the new heading',()=>{
  const {game,cfg,tick}=setup();
  tick(1/cfg.speed,'KeyW');
  tick(Math.PI/2/cfg.turnSpeed,'ArrowRight');
  assert.ok(Math.abs(game.state.yaw-Math.PI/2)<1e-6);
  assert.ok(Math.abs(game.state.player.z-1.5)<1e-6);
  tick(.5/cfg.speed,'KeyW');
  assert.ok(Math.abs(game.state.player.x-2)<1e-6);
  assert.ok(Math.abs(game.state.player.z-1.5)<1e-6);
});

test('the right side of a touch screen turns the view without walking',()=>{
  const {env,game,tick}=setup();
  env.contact={x:90,y:0};game.down(90,0,'touch');
  game.move(150,20);
  tick(.2);
  assert.ok(game.state.yaw>0);
  assert.equal(game.state.player.x,1.5);
  assert.equal(game.state.player.z,.5);
});

test('mouse movement turns the view without a click or drag',()=>{
  const {env,game,tick}=setup();
  assert.equal(env.contact,null);
  game.look(110,-25);
  tick(.1);
  assert.ok(game.state.yaw>0);
  assert.ok(game.state.look>0);
  assert.equal(game.state.player.x,1.5);
  assert.equal(game.state.player.z,.5);
});

test('first-person rays see the nearest wall down the entrance and to its side',()=>{
  const {run}=setup();
  const front=run('castMazeWall(1.5,.5,0,1)'),right=run('castMazeWall(1.5,.5,1,0)');
  assert.equal(front.depth,1.5);
  assert.equal(front.side,false);
  assert.equal(right.depth,.5);
  assert.equal(right.side,true);
});
