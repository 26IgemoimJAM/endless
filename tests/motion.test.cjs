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
    createLinearGradient:()=>({addColorStop:noop}),
    save(){stack.push({...m})},restore(){m=stack.pop()},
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
  for(const file of ['plumbing-config.js','plumbing.js','motion.js','minigames.js','runner-config.js','runner.js','game.js']){
    run(fs.readFileSync(path.join(__dirname,'..',file),'utf8'));
  }
  return {run,stack,ctx};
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
  run("prepare(stages.findIndex(s=>s.mode==='pipes'));fx.detail=1;playStage()");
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
    for(let i=1;i<run('stages.indexOf(runnerStage)');i++){
      const spot=run('destination='+i+';prepare(destination);fx.detail=1;playStage();draw(0);heroSpot');
      const [x,y,height]=run('landing()');
      assert.ok(spot,'missing hero in '+i);
      assert.ok(Math.hypot(spot.x-x,spot.y-y)<4,'position in '+i+' '+JSON.stringify(spot));
      assert.ok(Math.abs(height-spot.h)<1,'height in '+i);
      assert.equal(stack.length,0);
    }
  });
}

test('the arrow game leads directly to the hammer and nine flat games lead to the runner',()=>{
  const {run,stack}=scene(1280,720);
  const runnerIndex=run('stages.indexOf(runnerStage)');
  assert.equal(runnerIndex,10);
  assert.equal(run("stages[nextStage(stages.findIndex(s=>s.mode==='arrows'))].mode"),'hammer');
  for(let i=1;i<=runnerIndex;i++)assert.equal(run('nextStage('+i+')'),Math.min(i+1,runnerIndex));
  run('prepare('+runnerIndex+');fx.detail=1;playStage();draw(0)');
  assert.equal(run('mode'),'runner');
  assert.equal(stack.length,0);
});
