const test=require('node:test'),assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');

function setup(width=1280,height=720){
  let clears=0;
  const env=vm.createContext({window:{},fx:{},contact:null,rate:1,tau:2*Math.PI,note(){},burst(){},
    w:width,h:height,scale:Math.min(width/1000,height/620),
    clamp:(x,a=0,b=1)=>Math.max(a,Math.min(x,b)),finish(){clears++}});
  for(const name of ['motion.js','minigames.js','course.js','transition.js','tower-config.js','tower.js']){
    vm.runInContext(fs.readFileSync(path.join(__dirname,'..',name),'utf8'),env);
  }
  const run=s=>vm.runInContext(s,env),game=run('towerGame()');
  const hold=p=>{env.point=p;run('contact=point')};
  return {env,run,game,s:game.state,cfg:env.window.TOWER_CONFIG,held:run('held'),hold,clears:()=>clears};
}
const free=(game,cube)=>game.pick(cube.x,cube.y)?.cube===cube;
// Grab a free cube and drag it to the bar at a human speed.
function play(fps,size){
  const g=setup(...size),{game,s,cfg,hold}=g;
  let seconds=0,point=null;
  const tick=()=>{game.update(1/fps);seconds+=1/fps};
  while(s.phase==='build'&&seconds<90){
    if(!s.grabbed){
      hold(null);
      const cube=s.cubes.find(q=>free(game,q));
      if(cube&&!s.flying&&!s.hold){point={x:cube.x,y:cube.y};hold(point);game.down(point.x,point.y)}
    }else{
      const d=Math.hypot(point.x,point.y-50),move=Math.min(d,700/fps);
      point.x-=point.x/d*move;point.y-=(point.y-50)/d*move;
    }
    tick();
  }
  hold(null);
  while(!s.done&&seconds<90){game.key('Space');for(let i=0;i<fps/4&&!s.done;i++)tick()}
  return {...g,seconds};
}
for(const fps of [30,120])for(const size of [[1280,720],[390,844]]){
  test(`the tower can be built and climbed in time at ${fps} FPS, ${size.join('x')}`,()=>{
    const {s,cfg,seconds,clears,env,game}=play(fps,size);
    assert.ok(s.done,'stopped in '+s.phase+' '+s.built);
    assert.equal(s.built,cfg.sections);
    // Round 100 shortens the limit by about 1.55.
    assert.ok(seconds<cfg.limit/1.55,'took '+seconds);
    assert.equal(env.fx.fill,.9);
    game.update(1);
    assert.equal(clears(),1);
  });
}
test('a red block stops the grab and an early drop sends the cube back',()=>{
  const {game,s,hold}=setup();
  const o=s.shields[0];
  for(let i=0;i<900&&!game.pick(o.x,o.y)?.shield;i++)game.update(1/60);
  game.down(o.x,o.y);
  assert.equal(s.misses,1);assert.equal(s.grabbed,null);
  let cube;
  for(let i=0;i<900&&!(cube=s.cubes.find(q=>free(game,q)));i++)game.update(1/60);
  hold({x:cube.x,y:cube.y});game.down(cube.x,cube.y);
  assert.equal(s.grabbed,cube);
  hold(null);game.update(1/60);
  assert.equal(s.grabbed,null);
  assert.equal(s.cubes.length,6);assert.equal(s.built,0);
});
test('the keyboard can aim, grab and place a cube',()=>{
  const {game,s,cfg,held}=setup();
  const steer=(x,y)=>{held.clear();
    if(Math.abs(x-s.cursor.x)>6)held.add(x>s.cursor.x?'ArrowRight':'ArrowLeft');
    if(Math.abs(y-s.cursor.y)>6)held.add(y>s.cursor.y?'ArrowDown':'ArrowUp')};
  for(let i=0;i<1200&&!s.built;i++){
    const cube=s.grabbed||s.cubes.find(q=>free(game,q))||s.cubes[0];
    if(s.byKey)steer(0,50);
    else if(!s.flying){
      steer(cube.x,cube.y);
      if(Math.hypot(cube.x-s.cursor.x,cube.y-s.cursor.y)<30&&free(game,cube))game.key('Space');
    }
    game.update(1/60);
  }
  assert.equal(s.built,1);
});
test('cubes and red blocks circle the bar and cannot be used from behind it',()=>{
  const {game,s}=setup();
  const cube=s.cubes[0],block=s.shields[0],a=cube.angle,b=block.angle;
  let front=0,back=0,left=0,right=0;
  for(let i=0;i<600;i++){
    game.update(1/60);
    cube.front?front++:back++;
    if(cube.x<-250)left++;
    if(cube.x>250)right++;
    if(!cube.front)assert.notEqual(game.pick(cube.x,cube.y)?.cube,cube);
    if(!block.front)assert.notEqual(game.pick(block.x,block.y)?.shield,block);
  }
  assert.ok(front>200&&back>200&&left>20&&right>20);
  assert.ok(cube.angle-a>2*Math.PI&&b-block.angle>2*Math.PI);
});
function climbTime(perSecond,fps=60){
  const {game,s,cfg,run}=setup();
  s.built=cfg.sections;s.since.fill(0);s.cubes.length=0;s.phase='ready';
  let t=0,next=0,side=0;
  while(!s.done&&t<60){
    if(t>=next){game.key('Space');next+=1/perSecond}
    game.update(1/fps);t+=1/fps;
    side=Math.max(side,Math.abs(s.yaw-run('stepAngle')(cfg,s.climbed-1)-2*Math.PI));
    if(s.join<1)side=0;
  }
  return {t,side};
}
test('tapping faster climbs faster, at any frame rate',()=>{
  const times=[2,4,6,9].map(n=>climbTime(n));
  for(let i=1;i<times.length;i++)assert.ok(times[i].t<times[i-1].t-.2,times.map(q=>q.t).join());
  // The character never runs round to the hidden side.
  for(const {side} of times)assert.ok(side<.8,'side '+side);
  assert.ok(Math.abs(climbTime(6,30).t-climbTime(6,120).t)<.15);
});
test('one press climbs a little and stops on a step, holding climbs slowly',()=>{
  const {game,s,cfg,held}=setup();
  s.built=cfg.sections;s.since.fill(0);s.cubes.length=0;s.phase='ready';
  game.key('Space');
  for(let i=0;i<240;i++)game.update(1/60);
  assert.ok(s.climbed>=1&&s.climbed<=3&&Number.isInteger(s.climbed),'stopped at '+s.climbed);
  const from=s.climbed;
  held.add('Space');
  for(let i=0;i<120;i++)game.update(1/60);
  assert.ok(Math.abs(s.climbed-from-2*cfg.climbSpeed)<.2);
});
test('a red block always covers the cube it passes',()=>{
  const {game,s}=setup();
  let passes=0;
  for(let i=0;i<3600;i++){
    game.update(1/60);
    for(const o of s.shields)for(const q of s.cubes){
      if(!o.front||!q.front||Math.hypot(o.x-q.x,o.y-q.y)>25)continue;
      passes++;
      assert.ok(o.k>q.k);
      assert.ok(game.pick(q.x,q.y).shield);
    }
  }
  assert.ok(passes>20);
});
test('clicking a cube in front of the bar is not enough, it has to be pulled down',()=>{
  const {game,s,hold}=setup();
  let cube;
  for(let i=0;i<1200&&!cube;i++){game.update(1/60);cube=s.cubes.find(q=>Math.abs(q.x)<60&&free(game,q))}
  assert.ok(cube);
  hold({x:cube.x,y:cube.y});game.down(cube.x,cube.y);game.update(.3);
  assert.equal(s.grabbed,cube);assert.equal(s.flying,null);
  hold({x:0,y:50});game.update(.6);
  assert.equal(s.built,1);
});
test('steps wind evenly around the bar up to the 90% mark',()=>{
  const {run,cfg}=setup();
  const at=i=>run('stepCentre(window.TOWER_CONFIG,'+i+')'),last=cfg.sections*cfg.steps-1;
  const [a,b]=[at(0),at(1)],stride=Math.hypot(b[0]-a[0],b[2]-a[2]);
  for(let i=-1;i<last;i++){
    const [x,y,z]=at(i),[X,Y,Z]=at(i+1);
    assert.ok(Math.abs(Math.hypot(X-x,Z-z)-stride)<1e-6);
    assert.ok(Math.abs(Y-y-cfg.stepRise)<1e-9);
    assert.ok(Math.abs(Math.hypot(x,z)-cfg.radius-cfg.stepDepth/2)<1e-6);
  }
  assert.equal(at(last)[1],cfg.goal);
  assert.ok(Math.abs(cfg.goal/cfg.top-.9)<1e-9);
  // The middle step of a section sits in front of the camera.
  assert.ok(Math.abs(run('stepAngle(window.TOWER_CONFIG,12)-towerYaw(2)'))<1e-9);
});
test('each visible step face is wound clockwise',()=>{
  const {run}=setup();
  const seen=run(`(()=>{const cfg=window.TOWER_CONFIG,cam=towerCamera(cfg,{yaw:towerYaw(0),eye:200,out:0});
    return stepFaces(cfg,2,cfg.stepDepth).filter(f=>facing(f.points.map(cam.project))>0).map(f=>f.side)})()`);
  assert.ok(seen.includes('top')&&seen.includes('outer')&&!seen.includes('bottom'));
});
for(const [w,h] of [[1280,720],[390,844]]){
  test(`the round bar meets track() before and after the tower at ${w}x${h}`,()=>{
    const {run}=setup(w,h);
    const arc=(phase,progress,y)=>run(`(()=>{const cfg=window.TOWER_CONFIG,
      cam=towerCamera(cfg,{yaw:5*Math.PI+.4,eye:95,out:1},{phase:'${phase}',progress:${progress}}),e=cam.limb(cfg.radius);
      return barArc(cam,cfg.radius,${y},-e,e)})()`);
    const spans=(points,[x,y],[X,Y])=>{
      for(const [p,q] of [[points[0],[x,y]],[points.at(-1),[X,Y]]])
        assert.ok(Math.hypot(p[0]-q[0],p[1]-q[1])<.01,p+' / '+q);
      // The rim is a straight line while the bar is flat.
      for(const p of points)assert.ok(Math.abs((X-x)*(p[1]-y)-(Y-y)*(p[0]-x))<1);
    };
    const top=660/.9;
    spans(arc('enter',0,0),[-42,145],[42,145]);
    spans(arc('enter',0,top),[-42,-240],[42,-240]);
    spans(arc('exit',0,660),[316,-42],[316,42]);
    spans(arc('exit',0,top),[400,-42],[400,42]);
    const a=arc('exit',1-1e-6,300),b=arc('play',1,300);
    a.forEach((p,i)=>assert.ok(Math.hypot(p[0]-b[i][0],p[1]-b[i][1])<.01));
  });
}
test('extra beats stretch only the turns and every bridge ends at four',()=>{
  const {run}=setup();
  for(const args of ['0,0','0,2,3','0,4,3.4','2,2,3','2,4,3.4']){
    const t=run('bridgeTiming('+args+')');
    let last=0;
    for(let b=0;b<=t.beats;b+=.01){const at=t.at(b);assert.ok(at>=last&&at-last<.0101);last=at}
    assert.ok(Math.abs(t.at(t.beats)-4)<1e-9);
  }
});
