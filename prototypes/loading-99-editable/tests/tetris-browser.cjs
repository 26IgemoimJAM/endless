// PROTOTYPE - NOT FOR PRODUCTION
// Run with playwright-core installed or available through NODE_PATH.
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path');
const {pathToFileURL}=require('node:url');
const {chromium}=require('playwright-core');
async function main(){
 const evidence=path.resolve(__dirname,'../../../production/qa/evidence/tetris-block-gauge');
 fs.mkdirSync(evidence,{recursive:true});
 const browser=await chromium.launch({executablePath:process.env.TETRIS_BROWSER||'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true});
 const errors=[];
 try{
  const page=await browser.newPage({viewport:{width:1280,height:720}});
  page.on('pageerror',error=>errors.push(String(error)));
  const shot=name=>page.screenshot({path:path.join(evidence,name)});
  const align=()=>page.waitForFunction(()=>{
    if(s5Tet.mode!=='AIM')return false;
    const cfg=window.TETRIS_CONFIG;
    const pos=cfg.aimCenter-cfg.aimSwing*Math.cos(s5Tet.phase);
    return Math.abs(pos-TET_PIECES[s5Tet.placed].x)<0.30;
  },null,{timeout:6000});
  const fire=async index=>{
    await align();
    if(index%3===0)await page.keyboard.press('Space');
    else if(index%3===1)await page.mouse.click(220,350);
    else await page.keyboard.press('Enter');
    await page.waitForFunction(()=>s5Tet.mode==='THROW',null,{timeout:2000});
    assert.equal(await page.evaluate(()=>s5Tet.throwOK),true);
  };
  const landed=i=>page.waitForFunction(n=>s5Tet.placed===n,i,{timeout:2500});
  await page.goto(pathToFileURL(path.resolve(__dirname,'../99_singularity_loading (3).html')).href,{waitUntil:'load'});
  await page.locator('#dev-toggle').click();await page.locator('[data-jump="S5"]').click();
  await page.waitForTimeout(100);await shot('01-holding-block.png');
  await page.evaluate(()=>initStage5());
  await page.keyboard.press('Space');
  await page.waitForFunction(()=>s5Tet.mode==='MISS',null,{timeout:2500});
  assert.equal(await page.evaluate(()=>failCount),1);
  await shot('02-missed-throw.png');
  await page.keyboard.press('Enter');
  await page.waitForFunction(()=>s5Tet.mode==='AIM');
  assert.equal(await page.evaluate(()=>s5Tet.placed),0);
  await align();await shot('03-on-target.png');
  for(let i=0;i<9;i++){
   await fire(i);
   if(i===0){await page.waitForTimeout(300);await shot('04-block-in-flight.png');}
   await landed(i+1);
   if(i===2){await page.waitForTimeout(100);await shot('05-three-blocks.png');}
  }
  assert.equal(await page.evaluate(()=>s5Tet.grid.flat().filter(Boolean).length),36);
  assert.equal(await page.evaluate(()=>s5Tet.grid.slice(1).every(row=>row.every(Boolean))),true);
  assert.equal(await page.evaluate(()=>s5Tet.fillRatio),1);
  assert.equal(await page.evaluate(()=>typeof drawS5WaterRoute),'undefined');
  await shot('06-gauge-full.png');
  await page.waitForFunction(()=>state==='TRANS'&&trans.type==='S5_BAR_TURN',null,{timeout:2000});
  await page.waitForFunction(()=>trans.t/trans.dur>0.32,null,{timeout:2000});
  await shot('09-gauge-turning.png');
  await page.waitForFunction(()=>trans.t/trans.dur>0.80,null,{timeout:2000});
  await shot('10-horizontal-gauge.png');
  await page.waitForFunction(()=>state==='S6',null,{timeout:5000});
  await page.waitForTimeout(500);await shot('07-next-stage.png');
  await page.locator('#dev-toggle').click();await page.locator('[data-jump="S4"]').click();
  await page.waitForTimeout(100);assert.equal(await page.evaluate(()=>state),'S4');
  await page.setViewportSize({width:960,height:540});await page.evaluate(()=>initStage5());
  for(let i=0;i<3;i++){await fire(i);await landed(i+1);}
  await page.waitForTimeout(150);
  await shot('08-throw-960x540.png');
  assert.deepEqual(errors,[]);
  fs.writeFileSync(path.join(evidence,'browser-result.json'),JSON.stringify({result:'PASS',errors,viewports:['1280x720','960x540'],checks:['automatic timing alignment','mistimed throw and stage retry','space/click/enter throw','character carry and airborne block','all nine pieces placed','blocks fill gauge without a tank','vertical gauge rotates to horizontal before S6','S4 still loads']},null,2)+'\n');
  console.log('PASS: timed throws with Space/click/Enter, miss and retry, nine-piece completion, full block gauge, horizontal turn, S6 transition, two sizes; no page errors.');
 }finally{await browser.close();}
}
main().catch(error=>{console.error(error);process.exitCode=1;});
