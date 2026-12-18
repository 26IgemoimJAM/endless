// PROTOTYPE - NOT FOR PRODUCTION
const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const root=path.resolve(__dirname,'..');
const html=fs.readFileSync(path.join(root,'99_singularity_loading (3).html'),'utf8');
const start=html.indexOf('    const ',html.indexOf('    // STAGE 5 '));
const end=html.indexOf('    // STAGE 6 ',start);
const code=html.slice(start,html.lastIndexOf('    // =========================================================================',end));
function createGame(){
 const context=vm.createContext({window:{},Math});
 vm.runInContext(fs.readFileSync(path.join(root,'tetris-config.js'),'utf8'),context);
 vm.runInContext(`
 const C={GREEN:'#00E676',MINT:'#69F0AE',WHITE:'#FFFFFF'};
 const clamp=(v,a,b)=>Math.max(a,Math.min(b,v));
 let state='',stateTime=0,globalPct=0,failCount=0,transitions=0;
 const keys={},justPressed={},pointer={justDown:false};
 const SFX={hit(){},lock(){},pipeClick(){},swoosh(){}};
 const syncUI=()=>{};let transition;
 function startTrans(type,duration,next,options){state='TRANS';transitions++;transition={type,duration,next,options};}
 function initStage6(){state='S6';}
 ${code}
 initStage5();`,context);
 return source=>vm.runInContext(source,context);
}
function goodThrow(run,input='justPressed.Space'){
 run(`s5Tet.phase=Math.acos((1-TET_PIECES[s5Tet.placed].x)/3);updateStage5(0);
 ${input}=true;updateStage5(0);${input}=false;`);
}
test('uses the reference nine-piece layout on the original four-column ten-row grid',()=>{
 const run=createGame();
 assert.equal(run('s5Tet.cols'),4);assert.equal(run('s5Tet.rows'),10);
 assert.equal(run('TET_PIECES.length'),9);assert.equal(run('s5Tet.mode'),'AIM');
 const cells=run('TET_PIECES.flatMap(p=>p.cells.map(([x,y])=>[p.x+x,p.y+y+1]))');
 assert.equal(new Set(cells.map(([x,y])=>`${x},${y}`)).size,36);
 assert.ok(cells.every(([x,y])=>x>=0&&x<4&&y>=0&&y<10));
});
test('an aligned press throws before landing and fills only after impact',()=>{
 const run=createGame();goodThrow(run);
 assert.equal(run('s5Tet.mode'),'THROW');assert.equal(run('s5Tet.placed'),0);
 assert.equal(run('s5Tet.fillRatio'),0);
 run('justPressed.Space=true;updateStage5(window.TETRIS_CONFIG.throwSeconds/2)');
 assert.equal(run('s5Tet.placed'),0);
 run('justPressed.Space=false;updateStage5(window.TETRIS_CONFIG.throwSeconds/2)');
 assert.equal(run('s5Tet.placed'),1);assert.equal(run('s5Tet.grid.flat().filter(Boolean).length'),4);
 assert.equal(run('s5Tet.fillRatio'),1/9);assert.equal(run('s5Tet.mode'),'AIM');
});
test('a mistimed throw misses and a fresh press restarts only this stage',()=>{
 const run=createGame();
 run('justPressed.Space=true;updateStage5(0);justPressed.Space=false;updateStage5(window.TETRIS_CONFIG.throwSeconds)');
 assert.equal(run('s5Tet.mode'),'MISS');assert.equal(run('failCount'),1);
 assert.equal(run('s5Tet.placed'),0);assert.equal(run('s5Tet.fillRatio'),0);
 run('justPressed.Enter=true;updateStage5(0)');
 assert.equal(run('state'),'S5');assert.equal(run('s5Tet.mode'),'AIM');
 assert.equal(run('s5Tet.clearT'),0);
 assert.equal(run('failCount'),1);
});
test('all nine pieces tile the whole gauge and immediately unlock the next stage',()=>{
 const run=createGame();
 for(let i=0;i<9;i++){goodThrow(run);run('updateStage5(window.TETRIS_CONFIG.throwSeconds)');}
 assert.equal(run('s5Tet.mode'),'COMPLETE');assert.equal(run('s5Tet.placed'),9);
 assert.equal(run('s5Tet.grid.flat().filter(Boolean).length'),36);
 assert.equal(run('s5Tet.grid.slice(1).every(row=>row.every(Boolean))'),true);
 assert.equal(run('s5Tet.fillRatio'),1);assert.equal(run('globalPct'),99.68);
 run('updateStage5(window.TETRIS_CONFIG.clearSeconds)');
 assert.equal(run('state'),'TRANS');assert.equal(run('transitions'),1);
 assert.equal(run('transition.type'),'S5_BAR_TURN');assert.equal(run('transition.options.fromStage'),5);assert.equal(run('transition.options.toStage'),6);
 run('updateStage5(10)');assert.equal(run('transitions'),1);
 run('transition.next()');assert.equal(run('state'),'S6');
});
test('click and enter throw while arrow keys cannot move or rotate the piece',()=>{
 for(const input of ['pointer.justDown','justPressed.Enter']){
 const run=createGame();
 run('keys.ArrowLeft=justPressed.ArrowLeft=justPressed.ArrowUp=true;updateStage5(0)');
 assert.equal(run('s5Tet.mode'),'AIM');goodThrow(run,input);
 assert.equal(run('s5Tet.mode'),'THROW');assert.equal(run('s5Tet.throwOK'),true);
 }
});
test('aim is frame independent and waiting cannot complete the gauge',()=>{
 const snapshots=[];
 for(const fps of [30,120]){
 const run=createGame();
 for(let i=0;i<fps;i++)run(`updateStage5(${1/fps})`);
 snapshots.push(run('s5Tet.block'));assert.equal(run('s5Tet.placed'),0);
 assert.equal(run('transitions'),0);goodThrow(run);
 run('updateStage5(window.TETRIS_CONFIG.throwSeconds);updateStage5(1)');
 assert.equal(run('s5Tet.fillRatio'),1/9);
 run('initStage5()');assert.equal(run('s5Tet.fillRatio'),0);
 }
 assert.ok(Math.abs(snapshots[0]-snapshots[1])<1e-10);
});
