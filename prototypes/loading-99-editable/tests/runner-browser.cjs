// PROTOTYPE - NOT FOR PRODUCTION
// Run with playwright-core installed or available through NODE_PATH.
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path');
const {pathToFileURL}=require('node:url');
const {chromium}=require('playwright-core');
async function main(){
 const evidence=path.resolve(__dirname,'../../../production/qa/evidence/runner-auto-18');
 fs.mkdirSync(evidence,{recursive:true});
 const browser=await chromium.launch({executablePath:process.env.TETRIS_BROWSER||'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true});
 const errors=[];
 try{
  const page=await browser.newPage({viewport:{width:1280,height:720}});
  page.on('pageerror',error=>errors.push(String(error)));
  const shot=name=>page.screenshot({path:path.join(evidence,name)});
  await page.goto(pathToFileURL(path.resolve(__dirname,'../99_singularity_loading (3).html')).href+'#runner',{waitUntil:'load'});
  assert.equal(await page.evaluate(()=>state),'S6');
  assert.equal(await page.evaluate(()=>s6Run.obs.length),18);
  await shot('01-fixed-course-standing.png');
  await page.keyboard.down('ArrowDown');await page.waitForTimeout(3100);
  assert.equal(await page.evaluate(()=>s6Run.crouching),true);
  assert.ok(await page.evaluate(()=>s6Run.dist)>500);
  assert.ok(await page.evaluate(()=>s6Run.obs.length)<=18);
  await shot('02-held-down-three-seconds.png');
  await page.keyboard.up('ArrowDown');await page.waitForTimeout(80);
  assert.equal(await page.evaluate(()=>s6Run.crouching),false);
  await shot('03-released-standing.png');
  await page.keyboard.down('KeyS');await page.waitForTimeout(1100);
  assert.equal(await page.evaluate(()=>s6Run.crouching),true);
  await page.keyboard.up('KeyS');await page.waitForTimeout(50);
  assert.equal(await page.evaluate(()=>s6Run.crouching),false);
  await page.keyboard.down('ArrowDown');
  await page.evaluate(()=>window.dispatchEvent(new Event('blur')));
  assert.equal(await page.evaluate(()=>s6Run.crouching||keys.ArrowDown),false);
  await page.keyboard.up('ArrowDown');

  // Use the real third course wave to observe crouching beneath a gantry.
  await page.evaluate(()=>{
    initStage6();
    const courseZ=window.RUNNER_CONFIG.firstObstacle+2*window.RUNNER_CONFIG.waveSpacing;
    s6Run.dist=courseZ-320;s6Run.prog=s6Run.dist/window.RUNNER_CONFIG.courseLength;s6Run.speed=760;
    s6Run.obs=s6Run.obs.filter(ob=>ob.courseZ>=courseZ);
  });
  const before=await page.evaluate(()=>failCount);
  await page.keyboard.down('ArrowDown');
  await page.waitForTimeout(90);await shot('04-crouching-under-gantry.png');
  await page.waitForFunction(()=>!s6Run.obs.some(ob=>ob.id==='2:0'),null,{timeout:2500});
  await page.keyboard.up('ArrowDown');
  assert.equal(await page.evaluate(()=>failCount),before);

  await page.evaluate(()=>{
    initStage6();window.runnerQA={maxCount:0,errors:[],initialIDs:s6Run.obs.map(ob=>ob.id)};
    function monitor(){
      if(state!=='S6')return;
      const qa=window.runnerQA;qa.maxCount=Math.max(qa.maxCount,s6Run.obs.length);
      for(const ob of s6Run.obs){
        if(!qa.initialIDs.includes(ob.id))qa.errors.push('new obstacle');
        if(Math.abs(ob.z-(window.RUNNER_CONFIG.playerZ+ob.courseZ-s6Run.dist))>1e-7)qa.errors.push('course spacing');
      }
      requestAnimationFrame(monitor);
    }
    requestAnimationFrame(monitor);
  });
  const hitsBefore=await page.evaluate(()=>failCount);

  await page.waitForFunction(n=>failCount>n,hitsBefore,{timeout:5000});
  assert.equal(await page.evaluate(()=>s6Run.obs.some(ob=>ob.id==='0:0')),false);
  await shot('05-hit-obstacle-consumed.png');
  await page.waitForFunction(()=>state==='TRANS',null,{timeout:40000});

  const qa=await page.evaluate(()=>window.runnerQA);
  assert.ok(qa.maxCount<=18);assert.deepEqual(qa.errors,[]);
  const courseHits=await page.evaluate(()=>failCount);
  assert.ok(courseHits>hitsBefore);
  await page.waitForFunction(()=>state==='S7',null,{timeout:4000});
  await page.waitForTimeout(450);await shot('06-next-stage.png');

  await page.setViewportSize({width:960,height:540});
  await page.locator('#dev-toggle').click();await page.locator('[data-jump="S6"]').click();
  await page.keyboard.down('ArrowDown');await page.waitForTimeout(700);
  await shot('07-crouched-960x540.png');await page.keyboard.up('ArrowDown');
  assert.deepEqual(errors,[]);
  fs.writeFileSync(path.join(evidence,'browser-result.json'),JSON.stringify({result:'PASS',errors,
    maxObstacles:qa.maxCount,collisionsDuringCourse:courseHits-hitsBefore,
    checks:['automatic run without forward input','18 fixed obstacles','hold ArrowDown 3.1s','release stands up','hold/release S','focus loss releases crouch',
    'crouch beneath course gantry','hit obstacle removed once','finite IDs and shared course coordinates every frame',
    'repeated collisions still allow stage completion','S7 transition','960x540 and 1280x720'],},null,2)+'\n');
  console.log('PASS: automatic run without forward input, held crouch, release, gantry clearance, fixed 18-obstacle course through repeated hits, spacing, S7 transition, two sizes; no page errors.');
 }finally{await browser.close();}
}
main().catch(error=>{console.error(error);process.exitCode=1;});
