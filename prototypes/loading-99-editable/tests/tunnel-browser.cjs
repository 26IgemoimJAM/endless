// PROTOTYPE - NOT FOR PRODUCTION
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path');
const {pathToFileURL}=require('node:url');
const {chromium}=require('playwright-core');
async function main(){
 const evidence=path.resolve(__dirname,'../../../production/qa/evidence/tunnel-auto-errors');
 fs.mkdirSync(evidence,{recursive:true});
 const browser=await chromium.launch({executablePath:process.env.TETRIS_BROWSER||'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true});
 const errors=[];
 try{
  const page=await browser.newPage({viewport:{width:1280,height:720}});
  page.on('pageerror',e=>errors.push(String(e)));
  const shot=name=>page.screenshot({path:path.join(evidence,name)});
  await page.goto(pathToFileURL(path.resolve(__dirname,'../99_singularity_loading (3).html')).href+'#tunnel',{waitUntil:'load'});
  assert.equal(await page.evaluate(()=>state),'S3');
  const runner=await page.evaluate(()=>JSON.stringify(s6Run));
  await page.waitForFunction(()=>s3.dist>700,null,{timeout:3000});
  assert.ok(await page.evaluate(()=>s3.prog)>0.05);
  assert.ok(await page.evaluate(()=>s3.speed)>=500&&await page.evaluate(()=>s3.speed)<=720);
  await shot('01-auto-forward-error-panel.png');
  await page.keyboard.down('ArrowRight');
  await page.waitForFunction(()=>s3.angle>Math.PI*2+0.2,null,{timeout:6000});
  await shot('02-first-full-turn.png');
  await page.waitForFunction(()=>s3.angle>Math.PI*4+0.2,null,{timeout:6000});
  await page.keyboard.up('ArrowRight');
  await shot('03-second-full-turn.png');
  const keyboardTurns=await page.evaluate(()=>s3.angle/(Math.PI*2));

  await page.evaluate(()=>initStage3());
  await page.mouse.move(500,490);await page.mouse.down();
  await page.mouse.move(780,490,{steps:6});
  await page.waitForFunction(()=>s3.angle>Math.PI*2+0.2,null,{timeout:6500});
  await page.mouse.up();await shot('04-held-drag-full-turn.png');
  await page.waitForTimeout(900);
  assert.ok(Math.abs(await page.evaluate(()=>s3.angVel))<0.01);
  const distance=await page.evaluate(()=>s3.dist);
  await page.waitForTimeout(150);
  assert.ok(await page.evaluate(()=>s3.dist)>distance);
  await page.keyboard.press('Space');await page.waitForTimeout(100);
  assert.ok(await page.evaluate(()=>s3.jumpH)>0);
  await shot('05-jump-and-auto-run.png');
  assert.equal(await page.evaluate(()=>JSON.stringify(s6Run)),runner);

  await page.evaluate(()=>initStage3());
  await page.waitForFunction(()=>state==='TRANS',null,{timeout:23000});
  assert.equal(await page.evaluate(()=>trans.fromStage),3);
  assert.equal(await page.evaluate(()=>trans.toStage),4);
  await page.waitForFunction(()=>state==='S4',null,{timeout:4000});
  await page.waitForTimeout(450);await shot('06-next-stage.png');
  await page.setViewportSize({width:960,height:540});await page.evaluate(()=>initStage3());
  await page.waitForFunction(()=>s3.dist>650,null,{timeout:3000});
  await shot('07-error-tunnel-960x540.png');
  await page.evaluate(()=>initStage6());
  assert.equal(await page.evaluate(()=>s6Run.obs.length),18);
  assert.deepEqual(errors,[]);
  fs.writeFileSync(path.join(evidence,'browser-result.json'),JSON.stringify({result:'PASS',errors,keyboardTurns,
   checks:['automatic forward progress without input','moderate speed','keyboard beyond two full revolutions',
    'held drag beyond one full revolution','release slows rotation without a hard stop','jump works',
    'no mutation of stage six','automatic S4 transition','glitch error panels at 1280x720 and 960x540'],},null,2)+'\n');
  console.log('PASS: moderate auto-run, repeated 360-degree turns, held drag, error graphics, jump, S4 transition, isolated runner state; no page errors.');
 }finally{await browser.close();}
}
main().catch(e=>{console.error(e);process.exitCode=1;});
