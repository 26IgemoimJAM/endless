// PROTOTYPE - NOT FOR PRODUCTION
// Question: Can the last tenth of one bar contain a new working world?
// Date: 2026-12-18
'use strict';

const BLACK='#000000', GREEN='#42ff76', TAU=2*Math.PI;
const mix=(a,b,f)=>a+(b-a)*f;
const ease=(t,start,end)=>smooth(clamp((t-start)/(end-start)));
const beat=t=>.5-.5*Math.cos(TAU*t);
let reverseInk=false;
function paint(c){return reverseInk?(c===GREEN?BLACK:GREEN):c;}
function ink(c=GREEN,w=3) {
  ctx.fillStyle=ctx.strokeStyle=paint(c);
  ctx.lineCap=ctx.lineJoin='round';ctx.lineWidth=w;
}
function rect(x,y,w,h,c=GREEN,r=0,stroke=0) {
  if(w<=0||h<=0)return;
  ink(c,stroke||1);ctx.beginPath();ctx.roundRect(x,y,w,h,r);
  if(stroke)ctx.stroke();else ctx.fill();
}
function line(points,w=3,c=GREEN,solid=false) {
  ink(c,w);ctx.beginPath();ctx.moveTo(points[0],points[1]);
  for(let i=2;i<points.length;i+=2)ctx.lineTo(points[i],points[i+1]);
  if(solid)ctx.fill();else ctx.stroke();
}
function arc(x,y,r,w=3,c=GREEN,start=0,span=TAU){
  if(r<=0)return;
  ink(c,w||1);ctx.beginPath();ctx.arc(x,y,r,start,start+span);
  if(w)ctx.stroke();else ctx.fill();
}
function local(x,y,s,draw) {
  if(s<=0)return;
  ctx.save();ctx.translate(x,y);ctx.scale(s,s);draw();ctx.restore();
}
function dash(draw){
  ctx.save();ctx.setLineDash([8,9]);draw();ctx.restore();
}
// Only one bar is ever drawn. Project the miniature through the same camera before,
// during and after zooming. The old green/black boundary never resets to zero.
function drawBar(s){
  const zooming=s.phase==='zoom';
  const intro=scene==='title'||(zooming&&!camera);
  const outgoing=zooming?camera:intro?null:s;
  const incoming=zooming?s:preview;
  const t=zooming?clamp(s.age/tune.zoom):0;
  const f=reduced&&zooming?1:smooth(t);
  const right=intro?mix(1030,cap,f):cap;
  const startScale=intro?78/(cap-seam):.1;
  const scale=startScale**(1-f);
  const height=intro?mix(34,barHeight,f):barHeight;
  const top=barY-height/2;
  const load=intro&&!zooming?1-(1-clamp(s.t/tune.loading))**1.45:1;
  const arrival=outgoing?.phase==='edge'?ease(outgoing.age,0,.38):1;
  const site=outgoing?.kind===0;
  const progress=site?0:(outgoing?.shown||0);
  const frontier=intro?250+702*load:seam+(endX-seam)*progress;
  const focus=right-(cap-seam)*scale;
  const edge=zooming?focus:outgoing?.phase==='edge'?mix(frontier,endX,arrival):frontier;
  const left=intro?right-780*scale/startScale:-20;
  rect(left-6,top-6,right-left+12,height+12,GREEN,4,3);
  ctx.save();
  ctx.beginPath();ctx.rect(left,top,right-left,height);ctx.clip();
  rect(left,top,edge-left,height);
  if(outgoing){
    // Preserve the old artwork on the filled side as the camera moves past it.
    const mag=scale/startScale;
    const entry=outgoing.phase==='edge'?arrival:0;
    local(focus,barY,mag,()=>{
      ctx.translate(-endX,-barY);
      if(site)construction(outgoing,entry);
      else {
        ctx.save();
        const shift=160*entry;
        ctx.translate(-shift,0);
        actors(outgoing,(zooming?endX:edge)+shift);
        ctx.restore();
      }
    });
  }
  if(incoming){
    const reveal=zooming?1:intro?ease(s.t-tune.loading,0,.29):ease(s.age,.15,.41);
    // The tiny figures and the full-size world share a pivot on the moving seam.
    const mag=scale*reveal*tune.previewScale**(1-f);
    local(focus,barY,mag,()=>{
      ctx.translate(-seam,-barY);
      actors(incoming);
    });
  }
  ctx.restore();
  if(zooming){
    if(!intro)controls(outgoing,1-ease(t,0,.28));
    controls(s,ease(t,.73,1));
    return;
  }
  if(!intro){
    controls(s,1);
    effects(s);
  }
}
function actors(s,split=seam){
  if(s.kind===0)construction(s,0);
  else {
    // Clip the same geometry on both sides of the fill; swap foreground and background.
    for(const inverted of [false,true]){
      ctx.save();ctx.beginPath();
      ctx.rect(inverted?-W:split,0,inverted?split+W:2*W-split,H);ctx.clip();
      reverseInk=inverted;
      if(s.kind===1)stadium(s);
      else factory(s);
      ctx.restore();
    }
    reverseInk=false;
  }
}
function controls(s,enter){
  local(100,57,enter,()=>{
    const remaining=s.left/s.limit;
    arc(0,0,19,3);
    line([-5,-26,5,-26],4);
    if(remaining>0)arc(0,0,11,9,GREEN,-Math.PI/2,TAU*remaining);
    if(remaining<.24&&!reduced)arc(0,0,24+beat(s.t*2)*4,2);
  });
  local(1141,57,enter*(near(1141,57,29)?1.14:1),()=>{
    line([-16,-5,-9,-5,0,-13,0,13,-9,5,-16,5],1,GREEN,true);
    if(muted){
      line([7,-5,17,5]);line([7,5,17,-5]);
    }else for(const r of [8,15])arc(0,0,r,3,GREEN,-.78,1.56);
  });
  local(1210,57,enter*(near(1210,57,29)?1.14:1),()=>{
    rect(-9,-12,6,24);rect(3,-12,6,24);
  });
}
function effects(s){
  if(s.drag){
    ctx.save();ctx.globalCompositeOperation='difference';
    if(s.kind===0)worker(mouse.x,mouse.y+48,1.05,0);
    else gear(mouse.x,mouse.y,s.drag.r,0,true);
    ctx.restore();
  }
  for(const p of s.fx){
    const d=1-p.life/.25, x=Math.cos(p.angle),y=Math.sin(p.angle);
    const a=14+29*d, b=a+12*(1-d);
    line([p.x+x*a,p.y+y*a,p.x+x*b,p.y+y*b],3);
  }
}
function worker(x,y,size,bend,color=GREEN){
  local(x,y,size,()=>{
    const cut=color===GREEN?BLACK:GREEN;
    line([-15,0,-20,0,-6,-35,5,-35,18,0,24,0],11,color);
    ctx.translate(4*bend,4*bend);
    line([-2,-34,0,-60],24,color);
    line([-6,-55,5,-40,19,-44],10,cut);
    line([-7,-55,4,-39,22,-43],7,color);
    arc(0,-86,15,0,color);
    line([-17,-90,19,-90],4,cut);
    line([-18,-92,21,-92],4,color);
    rect(-4,-106,8,9,color,2);
    rect(13,-61,29,16,color);
  });
}
function construction(s,finished){
  const current=s.drag?target():null;
  for(const a of s.rows){
    if(a.worker<0){
      local(a.x,a.y,1,()=>{
        const hot=current===a;
        if(hot)rect(-49,-46,98,92);
        else dash(()=>rect(-49,-46,98,92,GREEN,4,3));
        line([-10,0,10,0],3,hot?BLACK:GREEN);
        line([0,-10,0,10],3,hot?BLACK:GREEN);
      });
      continue;
    }
    const phase=clamp(a.elapsed/tune.brickTime);
    const moving=a.count<6&&!reduced?ease(phase,.12,.99):0;
    const tip=seam+brick*(a.count+moving);
    // A course of bricks is the actual fill, with mortar joints closing on completion.
    rect(seam,a.y-60,tip-seam,120);
    const gap=5*(1-finished);
    for(let j=0;j<a.count;j++)rect(seam+j*brick,a.y-60,gap,120,BLACK);
    rect(seam,a.y-60,tip-seam,gap,BLACK);
    const shift=finished*106;
    worker(tip-64-shift,a.y+50,.92,a.count===6||reduced?0:beat(phase),BLACK);
  }
  for(const [i,w] of s.workers.entries()){
    if(w.placed||s.drag===w)continue;
    const hot=s===state&&s.phase==='work'&&itemAt()===w;
    worker(w.x-7,w.y+48,hot?1.05:.93,reduced?0:.58*beat(.82*s.t+.22*i),BLACK);
  }
}
function athlete(x,y,size,power,time){
  local(x,y,size,()=>{
    const hip=power*14;
    line([-36,0,-31,0,-16,-21,hip,-34,21,-23,33,0,40,0],10);
    const shoulder=hip+3+power*18;
    line([hip,-34,shoulder,-59+power*5],23);
    const head=shoulder+3;
    const headY=-84+power*7;
    arc(head,headY,14,0);
    const flap=4*Math.sin(time);
    line([head+11,headY,head+33,headY-7+flap,head+27,headY+flap,head+36,headY+6+flap],2,GREEN,true);
    line([head-14,headY-2,head+14,headY-2],4,BLACK);
    line([shoulder,-55+power*5,-14,-64,-42,-47],8);
    line([shoulder,-57+power*5,-3,-33,-22,-47],8);
  });
}
function stadium(s){
  const pulse=clamp(s.flash/.33), cycle=s.t*s.speed/tune.sweep;
  const n=1-Math.abs(cycle%2-1), good=Math.abs(n-.5)<=tune.goodZone/2;
  const windup=1-ease(Math.abs(n-.5),.04,.30);
  const lean=clamp(.53*windup+pulse*(s.success?.60:-.5)+.22*beat(cycle));
  const w=528;
  local(750,257,1,()=>{
    const radius=w*tune.goodZone/2;
    line([-w/2,0,w/2,0],3);
    rect(-radius,-23,2*radius,46,GREEN,1,3);
    if(good)rect(-radius+5,-18,2*radius-10,36);
    local((n-.5)*w,0,1+.24*pulse,()=>{
      rect(-8,-32,16,64,BLACK,6);rect(-5,-30,10,60,GREEN,5);
      rect(-5,-17,10,34,good?BLACK:GREEN);
    });
    for(let i=0;i<tune.pulls;i++)arc((i-(tune.pulls-1)/2)*31,65,7,i<s.pulls?0:2);
  });
  const shift=82*s.shown;
  const edge=seam+(endX-seam)*s.shown;
  for(let i=0;i<4;i++){
    athlete(481+shift+178*i,494,1.31,lean,reduced?0:s.t*9+i);
  }
  line([seam-35+shift,432,1081+shift,432],6);
  arc(edge,432,13,4);
  if(s.success&&pulse>0){
    for(let j=0;j<3;j++)rect(edge-66-pulse*32,410+18*j,40*pulse,3);
  }
}
function gear(x,y,r,angle,live){
  ctx.save();ctx.translate(x,y);ctx.rotate(angle);
  const count=r/4;
  ctx.beginPath();
  for(let j=0;j<count;j++){
    for(const [offset,h] of [[-.5,-6],[-.29,-6],[-.18,6],[.18,6],[.29,-6]]){
      const a=(j+offset)*TAU/count;
      ctx.lineTo((r+h)*Math.cos(a),(r+h)*Math.sin(a));
    }
  }
  ctx.closePath();
  ink(live?GREEN:BLACK);
  ctx.fill();ctx.strokeStyle=paint(GREEN);ctx.lineWidth=2.5;ctx.stroke();
  const cut=live?BLACK:GREEN;
  arc(0,0,r*.19,live?0:3,cut);
  for(let i=0;i<3;i++)arc(0,0,r*.55,r*.14,cut,TAU*i/3,1.16);
  ctx.restore();
}
function factory(s){
  for(const side of [-1,1]){
    local(748+side*256,278,1,()=>{
      ctx.scale(side,1);
      line([0,0,113,0,113,-36],4);
      arc(113,-48,11,(side<0||s.gears[4].live)?0:3);
    });
  }
  for(const [i,g] of s.gears.entries()){

    const pop=g.placedAt===undefined||reduced?0:Math.sin(Math.PI*clamp((s.t-g.placedAt)*5));
    local(g.x,g.y,1+.065*pop,()=>{
      if(g.filled){
        const phase=(i%2?Math.PI*4:0)/g.r;
        gear(0,0,g.r,phase+(g.live?s.rotation*54*(i%2?-1:1)/g.r:0),g.live);
      }else{
        const match=s.drag?.r===g.r;
        if(match)arc(0,0,g.r,5);
        else dash(()=>arc(0,0,g.r,2.5));
        arc(0,0,7,0);
        if(s.drag&&target()===g&&!match){
          line([-12,-12,12,12],4);line([-12,12,12,-12],4);
        }
      }
    });
  }
  for(const p of s.parts){
    if(p.placed||p===s.drag)continue;
    const active=s===state&&s.phase==='work'&&itemAt()===p;
    gear(p.x,p.y-(active?6:0),p.r,0,true);
  }
}
function scoreWidth(n){return Math.floor(n/5)*30+n%5*12;}
function tally(n,y){
  // Each stroke is a round. Compress groups of five to fit long chains.
  const count=Math.floor(n/5), tail=n%5;
  const width=scoreWidth(n);
  local(0,y,1,()=>{
    const factor=Math.min(1,450/Math.max(1,width));
    ctx.translate(466,0);ctx.scale(factor,1);
    for(let i=0;i<count;i++)rect(30*i,-14,23,28);
    for(let i=0;i<tail;i++)rect(30*count+12*i,-14,6,28);
    if(!n)line([0,0,21,0],3);
  });
}
function overlay(){
  const lost=scene==='over';
  if(lost){
    ctx.save();ctx.translate(203-Math.min(450,scoreWidth(best))*.5,0);
    local(408,239,1,()=>{
      line([-12,18,-12,-18,14,-18,10,-10,14,-2,-12,-2],4);
    });
    local(408,312,1,()=>{
      line([-11,-12,-21,-12,-18,-4,-10,0,10,0,18,-4,21,-12,11,-12],3);
      line([-13,-16,13,-16,8,2,0,8,-8,2],1,GREEN,true);
      line([0,5,0,16],4);line([-10,16,10,16],4);
    });
    tally(state.score,239);tally(best,312);ctx.restore();
  }else{
    rect(612,238,18,80);rect(650,238,18,80);
  }
  local(640,457,near(640,457,59)?1.1:1,()=>{
    arc(0,0,50,0);
    if(lost){
      arc(0,0,22,6,BLACK,-1.66,5.43);
      line([-11,-22,5,-34,5,-10],1,BLACK,true);
    }else line([-10,-21,21,0,-10,21],1,BLACK,true);
  });
}
function figures(){
  worker(276,435,1.65,0);
  athlete(640,435,1.65,.78,0);
  gear(1004,350,80,.1,true);
}

