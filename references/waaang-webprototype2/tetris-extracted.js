// REFERENCE ONLY - 원본에서 발췌, 현재 게임에 연결하지 않음.
// Source: https://github.com/26IgemoimJAM/endless/tree/waaang-webprototype2
// Commit: 6bd18c78f931e7df44f9750fc4b1c9d9a3276d8e
// 아래 코드는 발췌본이며 단독 실행용이 아니다. original/game.js의 공통 코드에 의존한다.
// 각 코드 본문은 원문을 그대로 유지했다. 의존성과 진입점은 README.md 참고.

// 블록 배치 데이터: 4열 × 10행에 놓는 고정된 9개 조각
// original/game.js:159-170
const pieces=[];
for(let k=0;k<4;k++){
  const y=8-2*k;
  if(k%2){
    for(const x of [2,0])pieces.push({x,y,cells:[[0,0],[1,0],[0,-1],[1,-1]]});
  }else{
    pieces.push({x:0,y,cells:[[0,0],[1,0],[2,0],[0,-1]]},
                {x:1,y,cells:[[0,-1],[1,-1],[2,-1],[2,0]]});
  }
}
pieces.push({x:0,y:0,cells:[[0,0],[1,0],[2,0],[3,0]]});

// 블록과 목표 점선 렌더링
// original/game.js:288-322
function tile(x,y,style){
  if(style==='ghost'){
    c.setLineDash([5,4]);rect(x+2,y+2,36,36,5,mint,2);c.setLineDash([]);return;
  }
  rect(x+1,y+1,38,38,5,style==='active'&&!aligned?mint:green);
}
function board(){
  c.save();c.scale(unit/scale,unit/scale);
  c.translate(-80,-157);
  for(let i=0;i<40;i++){
    const s=38*clamp(fx.detail*2-1+i/39);
    rect(i%4*40+20-s/2,Math.floor(i/4)*40+20-s/2,s,s,5,'#062815');
  }
  for(let i=0;i<=Math.min(placed,8);i++){
    const p=pieces[i];
    for(const [x,y] of p.cells)tile((p.x+x)*40,(p.y+y+1)*40,i===placed?'ghost':'set');
  }
  if(placed<9){
    const p=pieces[placed];
    const x=block*40, y=-58-36*(1-fx.detail)+(58+(p.y+1)*40)*fall;
    if(aligned&&!fall){
      for(const [a,b] of p.cells)rect(x+a*40,0,40,(p.y+b+1)*40,0,'#7eff9c14');
    }
    if(fall>0){
      c.save();
      for(let j=1;j<=4;j++){
        c.globalAlpha=.38/j;
        for(const [a,b] of p.cells)tile(x+a*40,y+b*40-j*38*fall,'active');
      }
      c.restore();
    }
    for(const [a,b] of p.cells)tile(x+a*40,y+b*40,'active');
  }
  c.restore();
}

// 드롭 애니메이션, 정렬 판정과 프레임 갱신
// original/game.js:352-382
function drop(){
  const piece=pieces[placed];
  const ok=aligned;
  state('fall');
  if(ok)block=piece.x;
  note(490,.16,.06,120);
  gsap.to({v:0},{v:1,duration:.3/rate,ease:'power2.in',onUpdate(){fall=this.targets()[0].v},
    onComplete(){
      if(!ok)return fail();
      note(150+placed*40,.24,.13,70);
      gsap.fromTo(fx,{impact:1},{impact:0,duration:.34/rate,ease:'elastic.out(1,.45)'});
      burst((piece.x*40-28)*unit/scale,((piece.y+1)*40-157)*unit/scale);
      placed++;phase=0;fall=0;aligned=false;block=-2;
      if(placed===9)finish();else state('drop');
    }});
}
function update(dt){
  if(stage&&!['lost','over','retry'].includes(mode))music();
  if(['pull','lights','drop','fall'].includes(mode)){
    elapsed+=dt;
    if(limit&&elapsed>=limit)return fail();
  }
  if(mode==='drop'){
    phase+=dt*rate*.84*(2.3+.09*placed);
    const target=pieces[placed].x;
    const pos=1-3*Math.cos(phase);
    aligned=Math.abs(pos-target)<.84;
    block=aligned?target:pos;
  }
}
