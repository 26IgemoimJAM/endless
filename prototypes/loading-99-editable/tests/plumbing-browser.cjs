// PROTOTYPE - NOT FOR PRODUCTION
// Run with playwright-core installed or available through NODE_PATH.
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path');
const {pathToFileURL}=require('node:url');
const {chromium}=require('playwright-core');
async function main(){
 const evidence=path.resolve(__dirname,'../../../production/qa/evidence/plumbing-workshop');
 fs.mkdirSync(evidence,{recursive:true});
 const browser=await chromium.launch({executablePath:process.env.TETRIS_BROWSER||'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true});
 const errors=[];
 try{
  const page=await browser.newPage({viewport:{width:1280,height:720}});
  page.on('pageerror',error=>errors.push(String(error)));
  const shot=name=>page.screenshot({path:path.join(evidence,name)});
  const url=pathToFileURL(path.resolve(__dirname,'../99_singularity_loading (3).html')).href+'#pipes';
  await page.goto(url,{waitUntil:'load'});
  assert.equal(await page.evaluate(()=>state),'S7');
  await page.waitForTimeout(650);await shot('01-workshop-source.png');
  const x=await page.evaluate(()=>s7.player.x);
  await page.keyboard.down('KeyD');
  await page.waitForFunction(()=>s7.player.x>=120,null,{timeout:1500});
  await page.keyboard.up('KeyD');
  assert.ok(await page.evaluate(()=>s7.player.x)>x+20);
  const before=await page.evaluate(()=>s7.turns);
  await page.keyboard.press('KeyE');
  await page.waitForFunction(n=>s7.turns===n+1,before,{timeout:2500});
  await shot('02-worker-turning-valve.png');
  await page.waitForTimeout(500);

  // A remote click sets a walking target. It must not instantly rotate that pipe.
  const rot=await page.evaluate(()=>s7.tiles[0][2].rot);
  await page.mouse.click(640,256);
  assert.equal(await page.evaluate(()=>s7.tiles[0][2].rot),rot);
  await page.waitForTimeout(240);await shot('03-walking-to-pipe.png');
  await page.waitForFunction(n=>s7.tiles[0][2].rot===n+1,rot,{timeout:2500});
  await page.waitForTimeout(450);await shot('04-water-around-bends.png');
  for(const [r,c] of [[1,3],[2,4]]){
    const previous=await page.evaluate(()=>s7.turns);
    await page.mouse.click(380+(c+0.5)*104,204+(r+0.5)*104);
    await page.waitForFunction(n=>s7.turns===n+1,previous,{timeout:2500});
    await page.waitForTimeout(340);
  }
  assert.equal(await page.evaluate(()=>s7.turns),4);
  await page.waitForFunction(()=>s7.pathConnected&&!s7.solved,null,{timeout:2000});
  await shot('05-water-filling-last-pipes.png');
  await page.waitForFunction(()=>s7.solved&&state==='S7',null,{timeout:5000});
  assert.equal(await page.evaluate(()=>s7.destinationFill),1);
  await shot('06-destination-reached.png');
  await page.waitForFunction(()=>state==='S8',null,{timeout:4000});
  await page.waitForTimeout(450);await shot('07-next-stage.png');
  await page.setViewportSize({width:960,height:540});
  await page.evaluate(()=>initStage7());await page.waitForTimeout(600);
  await shot('08-workshop-960x540.png');
  assert.deepEqual(errors,[]);
  fs.writeFileSync(path.join(evidence,'browser-result.json'),JSON.stringify({result:'PASS',errors,
    checks:['direct #pipes entry','WASD walking','local E valve action','distant click walks before rotating',
    'four physical repairs','progressive water along reciprocal pipe bends','destination filled before completion',
    'transition to stage eight','1280x720 and 960x540'],},null,2)+'\n');
  console.log('PASS: physical walking, E and click-to-walk valve repairs, flowing water, destination completion, S8 transition, two sizes; no page errors.');
 }finally{await browser.close();}
}
main().catch(error=>{console.error(error);process.exitCode=1;});
