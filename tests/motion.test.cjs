const test=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');

function scene(width,height){
  const noop=()=>{};
  const stack=[];
  let m;
  // Track the canvas matrix so scaled boards and rotated characters are
  // checked at their actual on-screen positions, in the host's stage units.
  const ctx=new Proxy({
    createRadialGradient:()=>({addColorStop:noop}),
    createLinearGradient:()=>({addColorStop:noop}),measureText:t=>({width:60*t.length}),
    globalAlpha:1,
    save(){stack.push([m,this.globalAlpha])},restore(){[m,this.globalAlpha]=stack.pop()},
    setTransform(a,b,c,d,e,f){m={a,b,c,d,e,f}},
    getTransform(){return m},
    transform(a,b,c,d,e,f){
      this.setTransform(m.a*a+m.c*b,m.b*a+m.d*b,m.a*c+m.c*d,m.b*c+m.d*d,
        m.a*e+m.c*f+m.e,m.b*e+m.d*f+m.f);
    },
    translate(x,y){this.transform(1,0,0,1,x,y)},
    scale(x,y){this.transform(x,0,0,y,0,0)},
    rotate(a){this.transform(Math.cos(a),Math.sin(a),-Math.sin(a),Math.cos(a),0,0)}
  },{get:(o,k)=>o[k]??noop});
  const canvas={clientWidth:width,clientHeight:height,getContext:()=>ctx,setAttribute:noop,style:{},dataset:{}};
  const env=vm.createContext({
    window:{addEventListener:noop},document:{querySelector:()=>canvas,addEventListener:noop},
    devicePixelRatio:2,gsap:{killTweensOf:noop,to:noop,ticker:{add:noop}}
  });
  const run=src=>vm.runInContext(src,env);
  for(const file of ['plumbing-config.js','plumbing.js','motion.js','minigames.js','stage-order.js','course.js','transition.js','runner-config.js','runner.js',
    'tower-config.js','tower.js','maze-config.js','maze.js','maze-view.js','game.js']){
    run(fs.readFileSync(path.join(__dirname,'..',file),'utf8'));
  }
  return {run,stack,ctx};
}

for(const [width,height] of [[1280,720],[390,844]]){
  test(`turned bar meets the runner floor without a gap at ${width}x${height}`,()=>{
    const {ctx,run,stack}=scene(width,height);
    const points=[];
    ctx.roundRect=(x,y,w,h)=>{
      const m=ctx.getTransform();
      points.push([m.a*(x+w)+m.c*y+m.e,m.b*(x+w)+m.d*y+m.f]);
    };
    run(`destination='runner';
      bridge={at:enterStyles.stand.at,...planTransition(stages.tow,runnerStage)};
      Object.assign(fx,{open:1,fill:.9,dive:.3});
      track()`);
    const [edgeX,edgeY]=points.at(-1);
    const m=ctx.getTransform();
    let path=[],floor;
    ctx.beginPath=()=>{path=[]};
    ctx.lineTo=(x,y)=>path.push([x,y]);
    ctx.fill=()=>{if(ctx.fillStyle==='#40ff70'&&path.length===27)floor=path};
    run("bridge.course.render(courseView('enter',0,bridge.at))");
    assert.ok(Math.abs(m.a*floor[0][0]+m.e-edgeX)<.01);
    assert.ok(Math.abs(m.d*floor[0][1]+m.f-edgeY)<.01);
    for(const open of [.25,.5,.75,1]){
      floor=null;
      run("bridge.course.render({...courseView('enter',0,3),open:"+open+'})');
      assert.ok(m.d*floor.at(-1)[1]+m.f>=height*2);
    }
    assert.equal(stack.length,0);
    assert.equal(run('bridge.course.state.dist'),0);
  });
}

test('squash and stretch keep both grips and planted feet fixed',()=>{
  const {ctx,run}=scene(1280,720);
  function sample(stretch){
    let head,toe;
    const soles=[],grips=[];
    ctx.ellipse=(x,y,rx,ry)=>{head={top:y-ry,width:2*rx}};
    ctx.quadraticCurveTo=(a,b,x,y)=>{toe=y};
    ctx.stroke=()=>{
      if(toe!==undefined){soles.push(toe+ctx.lineWidth/2);toe=undefined}
    };
    ctx.bezierCurveTo=(a,b,c,d,x,y)=>grips.push([x,y]);
    run('pictogram(0,0,100,{stretch:'+stretch+',arms:[[-26,-80,-19,-116],[27,-86,19,-116]]})');
    assert.ok(grips.some(([x,y])=>x===-19&&y===-116));
    assert.ok(grips.some(([x,y])=>x===19&&y===-116));
    assert.deepEqual(soles,[0,0]);
    return head;
  }
  const low=sample(-.4),high=sample(.35);
  assert.ok(low.width>high.width);
  assert.ok(low.top-high.top>45);
});

test('the completed pipe outlet stops at 90% of the loading bar',()=>{
  const {run,ctx}=scene(1280,720);
  run("prepare('pipes');fx.detail=1;playStage()");
  const cfg=run('window.PLUMBING_CONFIG'),game=run('mini');
  for(const [r,col] of cfg.scramble){
    game.down((col-2)*cfg.cell,(r-1)*cfg.cell);
    for(let i=0;i<36;i++)game.update(1/60);
  }
  for(let i=0;i<240&&run('fx.fill')<.9;i++)game.update(1/60);
  assert.equal(run('fx.fill'),.9);
  const outlet=cfg.cols*cfg.cell/2,green=run('green');
  let x,width,waterEnd;
  ctx.roundRect=(left,top,w)=>{x=left;width=w};
  ctx.fill=()=>{if(x===outlet&&ctx.fillStyle===green)waterEnd=x+width};
  game.draw();
  assert.equal(waterEnd,-395+790*.9);
});

for(const [w,h] of [[1280,720],[390,844]]){
  test('bridge lands on each game character at '+w+'x'+h,()=>{
    const {run,stack}=scene(w,h);
    for(const i of run('stageIds()')){
      if(i==='runner'||i==='maze')continue;
      run('destination="'+i+'";prepare(destination);fx.detail=1;playStage()');
      const spot=run('draw(0);heroSpot');
      const [x,y,height]=run('landing()');
      assert.ok(spot,'missing hero in '+i);
      assert.ok(Math.hypot(spot.x-x,spot.y-y)<4,'position in '+i+' '+JSON.stringify(spot));
      assert.ok(Math.abs(height-spot.h)<1,'height in '+i);
      assert.equal(stack.length,0);
    }
  });
}

test('entering the maze does not draw the overhead character before first-person play',()=>{
  const {run,stack}=scene(1280,720);
  const spot=run(`destination='maze';prepare(destination);
    mini.render(courseView('enter',.97,landAt,{hero:1,hint:.6}));
    heroSpot`);
  assert.equal(spot,null);
  assert.equal(stack.length,0);
});

test('the maze clock starts at play and freezes when the player crosses the exit',()=>{
  const {run}=scene(1280,720);
  assert.equal(run("destination='maze';prepare(destination);update(1);elapsed"),0);
  assert.ok(run('playStage();limit')>0);
  run(`elapsed=limit-.08;mini.state.player.x=mazeExit.x+.22;
    mini.state.player.z=mazeExit.z;held.add('KeyD');update(.03)`);
  assert.ok(run('mini.state.arrived')>0);
  const reachedAt=run('elapsed');
  assert.equal(run('update(.25);elapsed'),reachedAt);
  assert.equal(run('mode'),'maze');
  assert.ok(run('mini.state.fill')>0);
});

test('the maze enters the usual game-over state when time runs out before escaping',()=>{
  const {run}=scene(1280,720);
  run("prepare('maze');playStage();elapsed=limit-.02;update(.03)");
  assert.equal(run('mode'),'lost');
});

for(const dodge of [true,false]){
  test('runner obstacle fades after '+(dodge?'a dodge':'knockback'),()=>{
    const {run,ctx}=scene(1280,720);
    run('prepare("runner");fx.detail=1;playStage();mini.state.obstacles.length=1');
    if(dodge)run('mini.key("ArrowRight")');
    const ob=run('mini.state.obstacles[0]');
    for(let i=0;i<240&&!ob.passed;i++)run('mini.update(1/120)');
    assert.ok(ob.passed&&Math.abs(ob.exitZ)<50);
    assert.equal(run('mini.state.speed<0'),!dodge);
    function opacity(){
      let alpha=0;
      ctx.fill=()=>{if(ctx.fillStyle==='#401714')alpha=ctx.globalAlpha};
      run('draw(0)');
      return alpha;
    }
    assert.equal(opacity(),1);
    run('mini.update(window.RUNNER_CONFIG.obstacleFadeSeconds/2)');
    assert.ok(Math.abs(opacity()-.5)<.001);
    run('mini.update(window.RUNNER_CONFIG.obstacleFadeSeconds/2+.01)');
    assert.equal(opacity(),0);
  });
}

test('the arrow game leads to the hammer and nine flat games lead to an endless loop of 3D games',()=>{
  const {run,stack}=scene(1280,720);
  const seen=[run('firstStage()')];
  while(seen.length<14)seen.push(run('nextStage("'+seen.at(-1)+'")'));
  assert.deepEqual(seen,['pull','drop','lights','arrows','hammer','path','balance','pipes','tow',
    'runner','tower','maze','runner','tower']);
  run('prepare("runner");fx.detail=1;playStage();draw(0)');
  assert.equal(run('mode'),'runner');
  assert.equal(stack.length,0);
});
test('games can be reordered by id alone, and a 3D game may lead back to a flat one',()=>{
  const {run,stack}=scene(1280,720);
  run("stageOrder.once=['hammer','tower','pull'];stageOrder.loop=['runner']");
  assert.deepEqual([...run('stageIds()')],['hammer','tower','pull','runner']);
  assert.deepEqual(['hammer','tower','pull','runner'].map(id=>run('nextStage("'+id+'")')),
    ['tower','pull','runner','runner']);
  for(const [from,to] of [['hammer','tower'],['tower','pull'],['pull','runner'],['runner','runner'],['runner','tower']]){
    run(`stage=destination='${from}';prepare(stage);fx.detail=1;playStage();draw(0);destination='${to}';state('change');
      bridge={at:0,beat:1,remaining:1,completed:1,from:heroSpot||{x:0,y:0,h:70},
        ...planTransition(stages[stage],stages[destination])}`);
    for(const at of [0,.2,.5,.99,1.5,2.4,2.6,2.9])run('bridge.at='+at+';draw(0)');
    run('prepare(destination,bridge.course);bridge.at=3.5;draw(0);bridge=null');
    assert.equal(run('stage'),to);
    assert.equal(stack.length,0);
  }
});
test('3D games only name shared transition styles',()=>{
  const {run}=scene(1280,720);
  for(const id of run('Object.keys(stages)').filter(id=>run('is3D(stages["'+id+'"])'))){
    const t=run('stages["'+id+'"].transition');
    assert.ok(run('enterStyles')[t.enter]&&run('exitStyles')[t.exit]);
    if(t.again)assert.ok(run('enterStyles')[t.again]);
  }
  assert.equal(run('planTransition(stages.runner,stages.runner).stands'),false);
  assert.equal(run('planTransition(stages.tower,stages.runner).timing.beats'),8);
  assert.equal(run('planTransition(stages.tower,stages.maze).stands'),false);
  assert.equal(run('planTransition(stages.tower,stages.maze).timing.beats'),11);
  assert.equal(run('planTransition(stages.maze,stages.runner).gapReward'),.9);
  assert.equal(run('planTransition(stages.pull,stages.drop).timing.beats'),4);
});
for(const [w,h] of [[1280,720],[390,844]]){
  test('the round bar draws its wall and green fill through the whole turn at '+w+'x'+h,()=>{
    const {run,ctx,stack}=scene(w,h);
    let path=[],fills=[];
    ctx.beginPath=()=>{path=[]};
    ctx.lineTo=(x,y)=>{assert.ok(Number.isFinite(x)&&Number.isFinite(y));path.push([x,y])};
    ctx.fill=()=>fills.push([ctx.fillStyle,path]);
    run("prepare('tower');fx.detail=1;playStage()");
    for(const phase of ['enter','play','exit'])for(const progress of phase==='play'?[1]:[0,.3,.6,.9,1]){
      fills=[];
      run(`mini.render(courseView('${phase}',${progress},3.5))`);
      const body=fills.find(([color,p])=>color==='#40ff70'&&p.length===35)?.[1];
      assert.ok(body,'no fill in '+phase+' '+progress);
      // The fill spans a real width and continues past the edge of the screen.
      assert.ok(Math.hypot(body[0][0]-body.at(-1)[0],body[0][1]-body.at(-1)[1])>50);
    }
    assert.equal(stack.length,0);
  });
}
