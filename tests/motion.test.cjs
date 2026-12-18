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
  for(const file of ['plumbing-config.js','plumbing.js','motion.js','minigames.js','game.js']){
    run(fs.readFileSync(path.join(__dirname,'..',file),'utf8'));
  }
  return {run,stack};
}

for(const [w,h] of [[1280,720],[390,844]]){
  test('bridge lands on each game character at '+w+'x'+h,()=>{
    const {run,stack}=scene(w,h);
    for(let i=1;i<=run('stages.length-1');i++){
      const spot=run('destination='+i+';prepare(destination);fx.detail=1;playStage();draw(0);heroSpot');
      const [x,y,height]=run('landing()');
      assert.ok(spot,'missing hero in '+i);
      assert.ok(Math.hypot(spot.x-x,spot.y-y)<4,'position in '+i+' '+JSON.stringify(spot));
      assert.ok(Math.abs(height-spot.h)<1,'height in '+i);
      assert.equal(stack.length,0);
    }
  });
}
