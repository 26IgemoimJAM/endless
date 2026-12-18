// PROTOTYPE - NOT FOR PRODUCTION
// Perspective projection of a folded 3D channel. No libraries, downloads or WebGL required.
'use strict';
window.createLoadingView3D = function(ctx){
  const controls=[[0,0],[.2,0],[.34,150],[.48,150],[.63,-90],[.77,-90],[.89,0],[1,0]];
  const hills=[[0,0],[.2,0],[.3,-85],[.4,-85],[.48,55],[.56,55],[.67,-95],[.77,-95],[.86,35],[.93,35],[1,0]];
  // An unfolded path distance, not world X: vertical folds consume progress too.
  // The strip's width stays along Z on both horizontal ledges and vertical faces.
  const folds=[[0,0],[180,0],[180,-140],[250,-140],[250,-35],[370,-35],[370,-210],[590,-210],[590,-100],[650,-100],[650,15],[720,15],[720,-125],[880,-125]];
  const foldDistance=[0];
  for(let i=1;i<folds.length;i++)foldDistance.push(foldDistance[i-1]+Math.hypot(folds[i][0]-folds[i-1][0],folds[i][1]-folds[i-1][1]));
  const foldLength=foldDistance[foldDistance.length-1];
  function foldPoint(s){
    const d=Math.max(0,Math.min(1080,s))/1080*foldLength;
    for(let i=1;i<folds.length;i++)if(d<=foldDistance[i]){
      const t=(d-foldDistance[i-1])/(foldDistance[i]-foldDistance[i-1]);
      return [mix(folds[i-1][0],folds[i][0],t),mix(folds[i-1][1],folds[i][1],t),0];
    }
    return [880,-125,0];
  }
  let queue=[],view,terrain=0,wallHeight=108,outside=0,ribbonThickness=8;
  const mix=(a,b,t)=>a+(b-a)*t;
  const add=(a,b)=>a.map((n,i)=>n+b[i]),sub=(a,b)=>a.map((n,i)=>n-b[i]);
  const mul=(a,n)=>a.map(v=>v*n),dot=(a,b)=>a.reduce((n,v,i)=>n+v*b[i],0);
  const cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
  const norm=a=>mul(a,1/(Math.hypot(...a)||1)),lerp=(a,b,t)=>a.map((n,i)=>mix(n,b[i],t));
  function tint(a,b,t){
    const rgb=color=>[1,3,5].map(i=>parseInt(color.slice(i,i+2),16));
    const ca=rgb(a),cb=rgb(b);return '#'+ca.map((v,i)=>Math.round(mix(v,cb[i],t)).toString(16).padStart(2,'0')).join('');
  }
  function height(s){
    return foldPoint(s)[1];
  }
  function center(s){
    const t=Math.max(0,Math.min(1,s/1080));
    for(let i=1;i<controls.length;i++)if(t<=controls[i][0]){
      const a=controls[i-1],b=controls[i],u=(t-a[0])/(b[0]-a[0]),fold=foldPoint(s);
      return [mix(s,fold[0],outside),fold[1]*terrain,mix(mix(a[1],b[1],u),0,outside)];
    }
    return [s,0,0];
  }
  function point(s,y=0,lateral=0){
    const p=center(s),a=center(s-1),b=center(s+1),dx=b[0]-a[0],dz=b[2]-a[2],len=Math.hypot(dx,dz)||1;
    if(outside>.98)return [p[0],p[1]+y,p[2]+lateral];
    return [p[0]-dz/len*lateral,p[1]+y,p[2]+dx/len*lateral];
  }
  function project(p){
    const relative=sub(p,view.eye),x=dot(relative,view.right),y=dot(relative,view.up),depth=dot(relative,view.forward);
    const k=view.focal/Math.max(8,depth);
    return {x:640+x*k,y:393-y*k,depth,k};
  }
  function clip(points,closed){
    const result=[],depth=p=>dot(sub(p,view.eye),view.forward)-8;
    if(closed){
      for(let i=0;i<points.length;i++){
        const a=points[(i+points.length-1)%points.length],b=points[i],da=depth(a),db=depth(b);
        if((da>=0)!==(db>=0))result.push(lerp(a,b,da/(da-db)));
        if(db>=0)result.push(b);
      }
    }else{
      for(let i=1;i<points.length;i++){
        const a=points[i-1],b=points[i],da=depth(a),db=depth(b);
        if(da<0&&db<0)continue;
        const cut=lerp(a,b,da/(da-db));
        result.push(da>=0?a:cut,db>=0?b:cut);
      }
    }
    return result;
  }
  function face(points,color,stroke=null,alpha=1){
    const p=clip(points,true).map(project);if(p.length<3)return;
    queue.push({kind:'face',p,color,stroke,alpha,z:p.reduce((a,b)=>a+b.depth,0)/p.length});
  }
  function stroke(points,color,width=1.5,alpha=1){
    for(let i=1;i<points.length;i++){
      const p=clip([points[i-1],points[i]],false).map(project);if(p.length<2)continue;
      queue.push({kind:'line',p,color,width,alpha,z:p.reduce((a,b)=>a+b.depth,0)/p.length-.25});
    }
  }
  function sphere(p,r,color){const q=project(p);if(q.depth<=8)return;queue.push({kind:'head',p:q,r:r*q.k,color,z:q.depth-.8});}
  function deviceFrame(s,width=168,lead=25){
    // A solid gate crosses the actual ribbon; its two leaves carry the repair mechanism.
    const p=point(s+8,0,0),w=width,h=w*720/1280;
    const tilt=.33,u=[0,0,w],v=[-h*Math.sin(tilt),-h*Math.cos(tilt),0];
    const origin=sub(add(p,[lead,48,0]),mul(add(u,v),.5));
    return {origin,u,v,at:(x,y)=>add(origin,add(mul(u,x/1280),mul(v,y/720)))};
  }
  function textureTriangle(texture,src,dst){
    const [a,b,c]=src,[p,q,r]=dst,den=(b.x-a.x)*(c.y-a.y)-(c.x-a.x)*(b.y-a.y);
    if(Math.abs(den)<.001)return;
    const ax=((q.x-p.x)*(c.y-a.y)-(r.x-p.x)*(b.y-a.y))/den;
    const bx=((r.x-p.x)*(b.x-a.x)-(q.x-p.x)*(c.x-a.x))/den;
    const ay=((q.y-p.y)*(c.y-a.y)-(r.y-p.y)*(b.y-a.y))/den;
    const by=((r.y-p.y)*(b.x-a.x)-(q.y-p.y)*(c.x-a.x))/den;
    const center={x:(p.x+q.x+r.x)/3,y:(p.y+q.y+r.y)/3};
    const expanded=[p,q,r].map(v=>{const d=Math.hypot(v.x-center.x,v.y-center.y)||1;return {x:v.x+(v.x-center.x)/d*.65,y:v.y+(v.y-center.y)/d*.65};});
    ctx.save();ctx.beginPath();ctx.moveTo(expanded[0].x,expanded[0].y);ctx.lineTo(expanded[1].x,expanded[1].y);ctx.lineTo(expanded[2].x,expanded[2].y);ctx.closePath();ctx.clip();
    ctx.transform(ax,ay,bx,by,p.x-ax*a.x-bx*a.y,p.y-ay*a.x-by*a.y);ctx.drawImage(texture,0,0);ctx.restore();
  }
  function paintDevice(q){
    const nx=q.near?6:2,ny=q.near?8:2;
    for(let y=0;y<ny;y++)for(let x=0;x<nx;x++){
      const lo=q.lo??0,span=(q.hi??1280)-lo;
      const source=[[lo+x/nx*span,y/ny*720],[lo+(x+1)/nx*span,y/ny*720],[lo+(x+1)/nx*span,(y+1)/ny*720],[lo+x/nx*span,(y+1)/ny*720]].map(([x,y])=>({x,y}));
      const dest=source.map(p=>project(q.frame.at(p.x,p.y)));
      if(dest.some(p=>p.depth<=8))continue;
      textureTriangle(q.texture,[source[0],source[1],source[2]],[dest[0],dest[1],dest[2]]);
      textureTriangle(q.texture,[source[0],source[2],source[3]],[dest[0],dest[2],dest[3]]);
    }
  }
  function solid(c,size){
    const [x,y,z]=c,[w,h,d]=size.map(n=>n/2),a=[x-w,y-h,z-d],b=[x+w,y-h,z-d],c1=[x+w,y-h,z+d],d1=[x-w,y-h,z+d];
    const top=p=>add(p,[0,h*2,0]);
    face([a,b,top(b),top(a)],'#283b32');face([b,c1,top(c1),top(b)],'#43594a');face([c1,d1,top(d1),top(c1)],'#526652');
    face([d1,a,top(a),top(d1)],'#354c3b');face([top(a),top(b),top(c1),top(d1)],'#7e947a');
  }
  function device(station,args){
    if(station.done||station.fade>=1)return;
    const first=queue.length,f=deviceFrame(station.x,args.deviceWidth,args.gateLead),base=point(station.x+8,0,0),w=args.deviceWidth??168;
    const raw=station.open||0,open=raw*raw*(3-2*raw),gateX=base[0]+(args.gateLead??25);
    for(const side of [-1,1])solid([gateX,51,side*(w/2+6)].map((v,i)=>i===1?v+base[1]:v),[14,104,12]);
    solid([gateX,base[1]+106,0],[16,12,w+24]);solid([gateX,base[1]+1,0],[18,4,w+24]);
    stroke([[gateX-9,base[1]+4,-w/2],[gateX-9,base[1]+4,w/2]],open?'#9ae99e':'#ff9b7d',4);
    for(const side of [-1,1]){
      const progress=Math.max(0,Math.min(1,(raw-(side>0?.08:0))/(side>0?.92:1))),leafOpen=progress*progress*(3-2*progress);
      const shift=[0,0,side*w*.65*leafOpen],leaf={...f,at:(x,y)=>add(f.at(x,y),shift)};
      const lo=side<0?0:640,hi=lo+640,a=leaf.at(lo,0),b=leaf.at(hi,0),c=leaf.at(hi,720),d=leaf.at(lo,720),rear=p=>add(p,[12,0,0]);
      face([a,b,rear(b),rear(a)],'#9a735d');face([a,d,rear(d),rear(a)],'#775849');face([b,c,rear(c),rear(b)],'#583e34');face([rear(a),rear(b),rear(c),rear(d)],'#372d27');
      const p=[a,b,c,d].map(project);
      if(p.some(v=>v.depth>8))queue.push({kind:'texture',frame:leaf,texture:station.texture,lo,hi,near:station.kind===args.activeKind,p,z:p.reduce((n,v)=>n+v.depth,0)/4-.1});
    }
    const fade=1-(station.fade||0);
    for(let i=first;i<queue.length;i++)queue[i].alpha=(queue[i].alpha??1)*fade;
  }
  function block(s,bottom,w,h,depth,colors=['#b8c3bd','#8e9c94','#64746b']){
    const a=point(s-w/2,bottom,-depth/2),b=point(s+w/2,bottom,-depth/2),c=point(s+w/2,bottom,depth/2),d=point(s-w/2,bottom,depth/2);
    const top=p=>[p[0],p[1]+h,p[2]],at=top(a),bt=top(b),ct=top(c),dt=top(d);
    face([a,b,bt,at],colors[2]);face([b,c,ct,bt],colors[1]);face([c,d,dt,ct],colors[1]);face([d,a,at,dt],colors[2]);face([at,bt,ct,dt],colors[0],'#d7e1d222');
  }
  function channel(edge,width){
    const shell=1-outside,top=(wallHeight-3)*shell,depth=mix(16,ribbonThickness,outside);
    const cuts=(outside>.98?[...foldDistance.map(d=>d/foldLength*1080),Math.max(0,Math.min(1080,edge))]:
      [...Array.from({length:37},(_,i)=>i*30),...foldDistance.map(d=>d/foldLength*1080),...controls.map(p=>p[0]*1080),Math.max(0,Math.min(1080,edge))]).sort((a,b)=>a-b);
    for(let i=1;i<cuts.length;i++){
      const a=cuts[i-1],b=cuts[i];if(b-a<.01)continue;
      const filled=b<=edge+.01;
      const af=point(a,0,-width/2),bf=point(b,0,-width/2),an=point(a,0,width/2),bn=point(b,0,width/2);
      const surface=filled?tint('#ccd9d0','#20b447',outside):tint('#303c38','#e5e8df',outside);
      const side=filled?tint('#23312b','#426f4d',outside):tint('#23312b','#a4b3a6',outside);
      face([af,bf,bn,an],surface,outside>.98?null:'#61736a');
      face([an,bn,point(b,-depth,width/2),point(a,-depth,width/2)],side);
      face([af,bf,point(b,-depth,-width/2),point(a,-depth,-width/2)],side);
      // Stage 2 keeps its enclosure. Stage 3 opens into a thin, exposed ribbon under the feet.
      if(shell>.002){
        face([af,bf,point(b,wallHeight*shell,-width/2),point(a,wallHeight*shell,-width/2)],'#2b3732',null,.48*shell);
        stroke([point(a,wallHeight*shell,-width/2),point(b,wallHeight*shell,-width/2)],'#819c8b',1,.55*shell);
        stroke([point(a,wallHeight*shell,width/2),point(b,wallHeight*shell,width/2)],'#6b8374',.8,.18*shell);
        if(i%3===0){stroke([an,point(a,wallHeight*shell,width/2)],'#7f9988',.8,.14*shell);stroke([af,an],'#90a697',.7,.35*shell);}
      }
      stroke([an,bn],outside>.98?(filled?'#145e2b':'#6b7c70'):'#acbfb0',outside>.98?1:1.3,.8);
      if(outside>.98)stroke([af,bf],filled?'#145e2b':'#6b7c70',1,.8);
      if(filled&&top>.1){
        face([point(a,top,-width/2+2),point(b,top,-width/2+2),point(b,top,width/2-2),point(a,top,width/2-2)],tint('#d9e5dc','#7fc487',outside),'#ecf5ed33');
        face([an,bn,point(b,top,width/2-2),point(a,top,width/2-2)],tint('#a9c0af','#426f4d',outside));
        face([af,bf,point(b,top,-width/2+2),point(a,top,-width/2+2)],tint('#a0b5a5','#426f4d',outside));
      }
    }
    if(top>.1)face([point(edge,0,-width/2+2),point(edge,0,width/2-2),point(edge,top,width/2-2),point(edge,top,-width/2+2)],tint('#bccfc0','#659d70',outside),'#ecf7ed55');
    if(shell>.002)stroke([point(1080,0,-width/2),point(1080,0,width/2),point(1080,wallHeight*shell,width/2),point(1080,wallHeight*shell,-width/2),point(1080,0,-width/2)],'#b2c6b6',1.3,.75*shell);
    face([point(1080,0,-width/2),point(1080,0,width/2),point(1080,-depth,width/2),point(1080,-depth,-width/2)],'#a4b4a6');
    const label=project(point(1080,mix(155,70,outside),0));queue.push({kind:'text',p:label,text:'100%',z:label.depth,color:'#bdcbbf'});
  }
  function obstacle(item,args){
    const s=item.x;
    if(item.type==='block'){
      const h=args.blockHeight+(args.layer%3===2?8:0);
      face([point(s-22,1,-28),point(s+45,1,-12),point(s+47,1,52),point(s-19,1,40)],'#060b08',null,.35);
      block(s,0,args.blockWidth,h,70,['#bdbaa6','#898e7e','#616c5f']);
      stroke([point(s-args.blockWidth/2,h+.5,35),point(s+args.blockWidth/2,h+.5,35)],'#e4c898',2);
    }else{
      const h=args.pressHeight(item,args.layer),bottom=340-h;
      stroke([point(s,340,-55),point(s,340,55)],'#718578',7);
      stroke([point(s,340,0),point(s,bottom+22,0)],'#a2b6a6',5);
      for(let y=bottom+45;y<340;y+=20)stroke([point(s-7,y,-3),point(s+7,y,3)],'#45584a',2);
      block(s,bottom,args.pressWidth,22,90,['#a2b3a0','#6f8370','#526953']);
      stroke([point(s-args.pressWidth/2+5,bottom+5,46),point(s-args.pressWidth/2+5,bottom+17,46)],h>220?'#e6b180':'#b4e1b9',3);
      for(let j=-1;j<=1;j++)face([point(s-12,bottom,30*j-9),point(s+12,bottom,30*j-9),point(s,bottom-8,30*j+9)],'#b1c6af');
    }
  }
  function human(args){
    const edge=args.fillX??args.x-args.tether;
    const s=outside>.98?edge+8:args.x,scale=args.personScale,jump=args.jump,rig=args.rig;
    // On the exposed ribbon, keep the body rigid and align only its feet to the slope.
    // Sampling the ribbon independently for every joint made a nearby rise bury the legs.
    const base=point(s,0,0),ahead=point(s+1,0,0),behind=point(s-1,0,0);
    const length=Math.hypot(ahead[0]-behind[0],ahead[1]-behind[1])||1;
    const tangent=[(ahead[0]-behind[0])/length,(ahead[1]-behind[1])/length];
    const at=(p,side=0)=>{
      if(outside<.98)return point(s+p[0]*scale,-p[1]*scale-jump,side);
      const along=p[0]*scale,lateral=side;
      // Follow the folded surface: on vertical stretches the same pose becomes a climbing pull.
      const up=-p[1]*scale-jump;
      return [base[0]+tangent[0]*along-tangent[1]*up,
        base[1]+tangent[1]*along+tangent[0]*up+1,base[2]+lateral];
    };
    const foot=point(s,1,0),shadow=[];
    for(let i=0;i<16;i++){const a=i/16*Math.PI*2;shadow.push(point(s+Math.cos(a)*24,1,Math.sin(a)*12));}
    face(shadow,'#020704',null,.35);
    if(args.blink)return;
    const firstPart=queue.length;
    for(const limb of rig.limbs)stroke(limb.points.map(p=>at(p,limb.side||0)),limb.color||'#e7ece4',3.2*scale);
    const head=at(rig.head,0);sphere(head,8*scale,'#e4eee2');sphere([head[0]+4*scale,head[1]+1*scale,head[2]+4*scale],1*scale,'#273b2a');
    const naturalHand=at([-23,-29],4),hand=args.firstPerson?lerp(naturalHand,args.firstPerson.grip,args.firstPerson.handBlend):naturalHand;
    const grip=mix(29*scale,5,outside),anchor=point(Math.max(0,edge-15*outside),grip,0);
    const taut=Math.max(args.effort,args.tension||0),middle=[(anchor[0]+hand[0])/2,Math.min(anchor[1],hand[1])-8*(1-taut),(anchor[2]+hand[2])/2];
    const ropePart=queue.length;
    stroke([anchor,middle,hand],args.charge>.15?'#efc98d':'#d5d7bb',1.8+(args.charge||0));
    stroke([point(edge,Math.max(0,grip-mix(11,4,outside))),point(edge,grip+mix(11,6,outside))],'#f3f3dc',mix(3,2.2,outside));
    for(let i=ropePart;i<queue.length;i++)queue[i].tether=true;
    if(args.charge>.02){const p=project(hand);queue.push({kind:'charge',p,value:args.charge,z:-1e5});}
    for(const drop of rig.sweat)stroke([at(drop),at([drop[0]+1,drop[1]+3])],'#adc7bf',1.2);
    for(let i=firstPart;i<queue.length;i++)queue[i].hero=true;
    // The ribbon is a floor, never a wall in front of the outside character.
    if(outside>.98)for(let i=firstPart;i<queue.length;i++)queue[i].z-=1e5;
  }
  function contains(p,polygon){
    let inside=false;
    for(let i=0,j=polygon.length-1;i<polygon.length;j=i++){
      const a=polygon[i],b=polygon[j];
      if((a.y>p.y)!==(b.y>p.y)&&p.x<(b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x)inside=!inside;
    }
    return inside;
  }
  function firstPersonHands(args){
    const amount=Math.max(0,Math.min(1,(Math.max(args.focus||0,args.travel||0)-.55)/.4));if(!amount)return;
    const first=queue.length,{eye,grip,frame}=args.firstPerson,repair=args.firstPerson.repair??1;
    const hand=args.handTarget||{x:950,y:560},devicePalm=add(frame.at(hand.x+15,hand.y+28),[-5+3*(hand.press||0),0,0]);
    const palm=args.firstPerson.rightGrip?lerp(args.firstPerson.rightGrip,devicePalm,repair):devicePalm;
    const along=args.firstPerson.along||[1,0,0],up=args.firstPerson.up||[0,1,0];
    const offset=(x,y,z)=>add([0,0,x],add(mul(up,y),mul(along,-z)));
    function arm(root,elbow,p,side){
      const k=Math.min(12,project(p).k);
      stroke([root,elbow,p],'#2e4335',Math.max(4,2.5*k));
      stroke([elbow,p],'#d2dfc6',Math.max(3,1.65*k));
      sphere(p,1.9,'#e0e9d3');
      for(let i=0;i<3;i++){
        const a=add(p,offset((i-1)*1.1,1,-.5)),b=add(a,offset(side*.4,side<0?-1.8:2.3,-1.6));
        stroke([a,b,add(b,offset(0,-1,-1))],'#d7e2cc',Math.max(2,.6*k));
      }
      stroke([add(p,offset(-2.3,0,1)),add(p,offset(-3.6,1,-1))],'#d7e2cc',Math.max(2,.8*k));
    }
    arm(add(eye,offset(-25,-60,10)),add(eye,offset(-39,-49,-10)),grip,-1);
    arm(add(eye,offset(27,-60,10)),add(eye,offset(35,-42,-18)),palm,1);
    if(args.firstPerson.rightGrip&&repair<1)stroke([grip,palm],'#d5d7bb',1.8*(1-repair));
    for(let i=first;i<queue.length;i++){queue[i].alpha=amount;queue[i].z-=2e5;}
  }
  function drawImpact(args){
    const fx=args.fx;if(!fx)return;
    const p=project(deviceFrame(fx.at,args.deviceWidth,args.gateLead).at(640,360));if(p.depth<8)return;
    const t=Math.min(1,fx.age/fx.duration),clear=fx.kind==='clear',quiet=args.reducedMotion,fade=1-t;
    const color=clear?'#afffb5':'#ff9b79',scale=Math.min(8,p.k),radius=(clear?54:34)*scale*(quiet?.75:.3+t*1.5);
    ctx.save();ctx.strokeStyle=color;ctx.fillStyle=color;ctx.globalAlpha=(quiet?.35:.85)*fade;
    ctx.lineWidth=(clear?4:2)*fade+1;ctx.beginPath();ctx.arc(p.x,p.y,radius,0,Math.PI*2);ctx.stroke();
    if(clear){ctx.globalAlpha*=.5;ctx.beginPath();ctx.arc(p.x,p.y,radius*.72,0,Math.PI*2);ctx.stroke();ctx.globalAlpha*=2;}
    const count=clear?26:12;
    for(let i=0;i<count;i++){
      const a=i*2.399963,spread=(quiet?24:12+t*(clear?110:65))*scale*(.6+(i%4)*.16),x=p.x+Math.cos(a)*spread,y=p.y+Math.sin(a)*spread;
      const size=(clear?4:3)*Math.sqrt(scale)*fade;
      ctx.save();ctx.translate(x,y);ctx.rotate(a+t*2);ctx.fillRect(-size,-size,size*2,size*2);ctx.restore();
    }
    if(clear&&t<.45){ctx.lineWidth=5;ctx.beginPath();ctx.moveTo(p.x-16,p.y);ctx.lineTo(p.x-3,p.y+14);ctx.lineTo(p.x+24,p.y-20);ctx.stroke();}
    if(!clear&&!quiet){ctx.globalAlpha=.18*fade;ctx.lineWidth=5;ctx.strokeRect(3,3,1274,714);}
    ctx.restore();
  }
  function render(args){
    queue=[];terrain=args.terrain??0;wallHeight=args.channelHeight??108;outside=args.outside??0;ribbonThickness=args.ribbonThickness??8;
    const targetX=args.targetX??540,target=center(targetX);target[1]+=args.targetY??65;
    target[2]*=args.projectionBlend??1;
    const sy=Math.sin(args.yaw),cy=Math.cos(args.yaw),sp=Math.sin(args.pitch),cp=Math.cos(args.pitch),focus=args.focus||0;
    let eye=add(target,mul([cp*sy,sp,cp*cy],args.distance)),look=target,upReference=[0,1,0],travelPose=null;
    const travel=args.travel||0;
    if(travel>0){
      const s=args.fillX+8,base=point(s),along=norm(sub(center(s+32),center(s-18))),up=norm([-along[1],along[0],0]);
      const at=add(add(base,mul(up,65)),mul(along,-(args.firstPersonEyeBack??108))),aim=add(base,mul(along,args.travelLookAhead??80));
      eye=lerp(eye,at,travel);look=lerp(look,aim,travel);upReference=norm(lerp(upReference,up,travel));
      travelPose={eye:at,grip:add(add(at,mul(along,50)),add(mul(up,-34),[0,0,-30])),
        rightGrip:add(add(at,mul(along,50)),add(mul(up,-34),[0,0,30])),along,up,
        frame:deviceFrame(args.fillX,args.deviceWidth,args.gateLead),handBlend:travel,repair:0};
      args.firstPerson=travelPose;
    }
    if(focus>0){
      const edge=args.fillX,base=point(edge+8,0,0),head=args.rig.head,scale=args.personScale;
      const eyeAt=add(base,[head[0]*scale*(1-focus)-(args.firstPersonEyeBack??108),-head[1]*scale+1,0]);
      const f=deviceFrame(edge,args.deviceWidth,args.gateLead),aim=add(base,[args.gateLead??25,25,0]);
      const bend=add(eyeAt,[-180,130,260]);
      eye=travel>0?lerp(eye,eyeAt,focus):add(add(mul(eye,(1-focus)*(1-focus)),mul(bend,2*(1-focus)*focus)),mul(eyeAt,focus*focus));look=lerp(look,aim,focus);
      const deviceGrip=add(eyeAt,[50,-34,-30]);
      args.firstPerson={grip:travelPose?lerp(travelPose.grip,deviceGrip,focus):deviceGrip,eye:travelPose?lerp(travelPose.eye,eyeAt,focus):eyeAt,frame:f,
        handBlend:Math.max(travel,Math.max(0,Math.min(1,(focus-.55)/.45))),repair:travelPose?focus:1,
        rightGrip:travelPose?.rightGrip,along:travelPose?norm(lerp(travelPose.along,[1,0,0],focus)):[1,0,0],up:travelPose?norm(lerp(travelPose.up,[0,1,0],focus)):[0,1,0]};
      upReference=norm(lerp(upReference,[0,1,0],focus));
    }
    const forward=norm(sub(look,eye)),right=norm(cross(forward,upReference)),up=cross(right,forward);
    view={eye,forward,right,up,focal:mix(args.focal,args.firstPersonFocal??580,Math.max(focus,travel))};
    ctx.save();ctx.globalAlpha=args.alpha??1;
    const glow=ctx.createRadialGradient(660,320,40,660,400,750);glow.addColorStop(0,'#243b2e');glow.addColorStop(1,'#121a15');ctx.fillStyle=glow;ctx.fillRect(0,0,1280,720);
    // The floor projection and converging channel edges provide depth without interface panels.
    const ground=-29-terrain*250;
    for(let z=-450;z<=600;z+=150)stroke([[-180,ground,z],[1300,ground,z]],'#6f917d',.6,.09*(1-outside));
    for(let x=-100;x<=1300;x+=150)stroke([[x,ground,-450],[x,ground,600]],'#6f917d',.6,.09*(1-outside));
    channel(Math.max(0,args.fillX??args.x-args.tether),mix(args.width,args.ribbonWidth??64,outside));
    args.obstacles.forEach(item=>obstacle(item,args));
    for(const station of args.stations||[])device(station,args);
    human(args);
    if(args.firstPerson)firstPersonHands(args);
    // Keep the pulling pose and rope readable when a folded, filled section passes in front.
    const torso=project(point(args.x,40-args.jump,0));
    const fillColors=new Set(['#d9e5dc','#a9c0af','#a0b5a5','#bccfc0']);
    if(queue.some(q=>q.kind==='face'&&fillColors.has(q.color)&&q.z<torso.depth&&contains(torso,q.p))){
      queue.push(...queue.filter(q=>q.hero).map(q=>({...q,alpha:.7,z:-1e6})));
    }
    queue.sort((a,b)=>b.z-a.z);
    for(const q of queue){
      ctx.save();ctx.globalAlpha*=(q.alpha??1)*(q.hero&&!q.tether?(args.heroAlpha??1)*(1-travel):1);
      if(q.kind==='texture')paintDevice(q);
      else if(q.kind==='face'||q.kind==='line'){
        ctx.beginPath();q.p.forEach((p,i)=>i?ctx.lineTo(p.x,p.y):ctx.moveTo(p.x,p.y));
        if(q.kind==='face'){ctx.closePath();ctx.fillStyle=q.color;ctx.fill();if(q.stroke){ctx.strokeStyle=q.stroke;ctx.lineWidth=.7;ctx.stroke();}}
        else {ctx.strokeStyle=q.color;ctx.lineWidth=q.width;ctx.lineCap='round';ctx.lineJoin='round';ctx.stroke();}
      }else if(q.kind==='head'){
        let color=q.color;
        if(q.r>3){const g=ctx.createRadialGradient(q.p.x-q.r*.3,q.p.y-q.r*.4,1,q.p.x,q.p.y,q.r);g.addColorStop(0,'#f7fbef');g.addColorStop(1,q.color);color=g;}
        ctx.beginPath();ctx.arc(q.p.x,q.p.y,Math.max(.1,q.r),0,Math.PI*2);ctx.fillStyle=color;ctx.fill();
      }else if(q.kind==='charge'){
        ctx.beginPath();ctx.arc(q.p.x,q.p.y,17,-Math.PI/2,-Math.PI/2+q.value*Math.PI*2);ctx.strokeStyle='#efc98d';ctx.lineWidth=2.5;ctx.stroke();
      }else if(q.p.depth>8){ctx.fillStyle=q.color;ctx.font='18px Consolas, monospace';ctx.textAlign='center';ctx.fillText(q.text,q.p.x,q.p.y);}
      ctx.restore();
    }
    ctx.restore();
    drawImpact(args);
    const f=deviceFrame(args.fillX??args.x-args.tether,args.deviceWidth,args.gateLead),v={...view};
    return {cameraEye:[...view.eye],cameraForward:[...view.forward],stationPoint:(x,y)=>project(f.at(x,y)),tether:project(point(Math.max(0,(args.fillX??0)-15),5,0)),stationHit(x,y){
      const ray=add(v.forward,add(mul(v.right,(x-640)/v.focal),mul(v.up,(393-y)/v.focal)));
      const n=cross(f.u,f.v),den=dot(n,ray);if(Math.abs(den)<1e-6)return null;
      const t=dot(n,sub(f.origin,v.eye))/den;if(t<=0)return null;
      const p=sub(add(v.eye,mul(ray,t)),f.origin);
      return {x:dot(p,f.u)/dot(f.u,f.u)*1280,y:dot(p,f.v)/dot(f.v,f.v)*720};
    }};
  }
  return {render,height,positionAt:foldPoint,grade:s=>(height(s+1)-height(s-1))/2};
};
