// PROTOTYPE - NOT FOR PRODUCTION
// Seated first-person opening: only the viewer's hands, desk and monitor are visible.
'use strict';
window.createLoadingDesktop=function(ctx){
  const screen={x:280,y:74,w:720,h:405},button={x:500,y:288,w:280,h:90};
  const buttonRect={x:screen.x+button.x*screen.w/1280,y:screen.y+button.y*screen.h/720,w:button.w*screen.w/1280,h:button.h*screen.h/720};
  const hit=(p,r)=>p.x>=r.x&&p.x<=r.x+r.w&&p.y>=r.y&&p.y<=r.y+r.h;
  const clampPointer=p=>({x:Math.max(screen.x+3,Math.min(screen.x+screen.w-15,p.x)),y:Math.max(screen.y+3,Math.min(screen.y+screen.h-21,p.y))});
  function poly(p,fill,stroke=null,width=1){ctx.beginPath();p.forEach((v,i)=>i?ctx.lineTo(...v):ctx.moveTo(...v));ctx.closePath();ctx.fillStyle=fill;ctx.fill();if(stroke){ctx.strokeStyle=stroke;ctx.lineWidth=width;ctx.stroke();}}
  function line(p,color,width=2){ctx.beginPath();p.forEach((v,i)=>i?ctx.lineTo(...v):ctx.moveTo(...v));ctx.strokeStyle=color;ctx.lineWidth=width;ctx.lineCap='round';ctx.lineJoin='round';ctx.stroke();}
  function rect(x,y,w,h,color,r=0){ctx.fillStyle=color;ctx.beginPath();ctx.roundRect(x,y,w,h,r);ctx.fill();}
  function oval(x,y,rx,ry,color){ctx.beginPath();ctx.ellipse(x,y,rx,ry,0,0,Math.PI*2);ctx.fillStyle=color;ctx.fill();}
  function label(s,x,y,size,color){ctx.font=`${size}px 'Malgun Gothic','Segoe UI',sans-serif`;ctx.fillStyle=color;ctx.textAlign='center';ctx.textBaseline='middle';ctx.fillText(s,x,y);}
  function room(){
    const wall=ctx.createLinearGradient(0,0,1280,490);wall.addColorStop(0,'#dde4d9');wall.addColorStop(1,'#c7cdbf');ctx.fillStyle=wall;ctx.fillRect(0,0,1280,720);
    rect(0,0,206,435,'#385b60');
    for(let x=10;x<205;x+=28){rect(x,0,13,435,'#294b52');line([[x+15,0],[x+18,425]],'#527578',3);}
    rect(208,0,50,420,'#eff4e9');rect(225,0,8,420,'#c3d0c6');
    // A quiet room suggests a real desk without putting another person on screen.
    rect(1055,180,225,271,'#e2e4d5');rect(1070,201,210,13,'#f3f1e1');rect(1070,315,210,13,'#f3f1e1');
    for(let i=0;i<5;i++)rect(1091+i*23,239-i%2*16,16,73+i%2*16,['#a8b39a','#c0b293','#647b70'][i%3]);
    oval(1196,173,32,9,'#bbc5b2');rect(1176,131,38,44,'#e6dfc7',5);oval(1195,132,19,5,'#f8f0da');
    line([[1215,141],[1226,141],[1226,158],[1215,158]],'#e6dfc7',5);
    rect(74,316,80,114,'#adac8b',5);
    for(let i=0;i<7;i++){const x=89+i*8;line([[114,325],[x,255+i%3*12]],'#708565',4);oval(x,263+i%3*12,13,25,['#859876','#6e8765','#9bab86'][i%3]);}
    const wood=ctx.createLinearGradient(0,435,0,720);wood.addColorStop(0,'#c7ac7d');wood.addColorStop(1,'#a9855d');ctx.fillStyle=wood;ctx.fillRect(0,435,1280,285);
    line([[0,436],[1280,436]],'#e4d2a7',4);
    for(let i=0;i<13;i++){ctx.globalAlpha=.13;line([[0,457+i*23],[1280,452+i*24]],i%2?'#765336':'#f4dbab',i%3?1:3);}ctx.globalAlpha=1;
    poly([[38,491],[219,478],[264,506],[75,524]],'#546f70');poly([[42,483],[219,470],[258,496],[77,514]],'#eeead8','#b4ac90');
    line([[58,487],[217,477]],'#cac2a9');line([[60,492],[220,482]],'#cac2a9');
    poly([[83,541],[175,534],[204,564],[109,575]],'#202e2e','#5f7270',2);poly([[95,543],[170,538],[190,560],[115,568]],'#435955');
  }
  function monitor(){
    oval(640,537,177,17,'#856e4f');
    poly([[605,466],[675,466],[682,531],[598,531]],'#4d5a54','#737d6b',2);
    poly([[551,525],[729,525],[754,544],[529,544]],'#697367','#a3aa92',2);
    rect(265,58,750,439,'#303c36',8);rect(271,63,738,429,'#48574b',5);
    rect(screen.x,screen.y,screen.w,screen.h,'#17191c',1);
    rect(583,484,114,2,'#889380',1);oval(993,486,2,2,'#b5e2ad');
  }
  function keyboard(){
    poly([[386,555],[861,555],[910,662],[341,662]],'#6f6b55');
    poly([[392,549],[854,549],[900,652],[349,652]],'#1f2c2b','#57635a',2);
    for(let row=0;row<5;row++){
      const p=row/4,left=400-p*34,right=844+p*35,y=557+row*17,gap=(right-left)/14;
      for(let col=0;col<14;col++){
        if(row===4&&col>=4&&col<=8){if(col===4)poly([[left+col*gap,y],[left+(col+5)*gap-3,y],[left+(col+5)*gap,y+12],[left+col*gap-2,y+12]],'#4d5d55');continue;}
        poly([[left+col*gap,y],[left+(col+1)*gap-4,y],[left+(col+1)*gap-2,y+12],[left+col*gap-2,y+12]],row===2&&col<4?'#6d7e6e':'#3e4f48','#7d8875',.6);
      }
    }
    label('A',441,599,9,'#c9cfba');label('S',475,599,9,'#c9cfba');label('D',510,599,9,'#c9cfba');
  }
  function hands(pointer,click){
    const dx=Math.max(-1,Math.min(1,(pointer.x-640)/450))*11,dy=Math.max(-1,Math.min(1,(pointer.y-280)/260))*5;
    rect(948,545,263,150,'#6d7a6c',20);rect(955,551,249,135,'#778574',16);
    ctx.save();ctx.translate(dx,dy);
    line([[1038,576],[1036,550],[1020,542]],'#475a4d',2);
    oval(1044,602,43,51,'#485b4d');oval(1044,592,37,43,'#b3b7a3');line([[1044,553],[1044,583]],'#687c67',2);rect(1041,564,6,17,'#586e59',3);
    // Forearms enter from the bottom edges: the camera is the seated person.
    poly([[1280,720],[1180,624],[1108,597],[1083,614],[1098,653],[1162,720]],'#d5d8ca','#a4ac98',2);
    poly([[1162,720],[1098,653],[1083,614],[1065,601],[1035,606],[1025,637],[1060,663],[1134,720]],'#c69570','#997456',2);
    poly([[1025,637],[1011,622],[1007,599],[1013,578],[1026,565+click*3],[1043,564+click*3],[1053,575],[1072,580],[1090,599],[1083,624],[1061,638]],'#d8ac83','#a47e5c',2);
    line([[1028,574+click*3],[1043,573+click*3],[1051,588]],'#ad805d',2);line([[1054,579],[1066,582],[1074,595]],'#ad805d',1.5);
    poly([[1134,671],[1162,648],[1182,666],[1150,694]],'#eef0e4','#b0b6a3');
    ctx.restore();
    poly([[0,720],[185,653],[312,610],[333,633],[294,676],[184,720]],'#d8dcd0','#a8b29f',2);
    poly([[184,720],[294,676],[333,633],[369,607],[400,613],[391,639],[344,670],[252,720]],'#c89974','#9c7655',2);
    poly([[333,633],[330,617],[341,599],[363,589],[383,577],[398,575],[407,586],[423,583],[438,592],[444,607],[430,620],[406,627],[390,641],[365,648]],'#dcb38b','#a47e5c',2);
    line([[366,600],[385,591],[399,594]],'#ae825d',1.7);line([[389,609],[409,600],[425,603]],'#ae825d',1.7);
    poly([[277,654],[304,634],[325,649],[294,672]],'#f1f1e3','#aeb7a4');
  }
  function draw({pointer,focused=false,started=false,zoom=0,clickTime=-1,cursor=true,reduced=false},drawLoading){
    pointer=clampPointer(pointer);
    const p=Math.max(0,Math.min(1,zoom));
    const e=p*p*p*(p*(p*6-15)+10),scale=1+(1280/screen.w-1)*e;
    const cx=screen.x+screen.w/2,cy=screen.y+screen.h/2;
    ctx.save();ctx.translate(cx+(640-cx)*e,cy+(360-cy)*e);ctx.scale(scale,scale);ctx.translate(-cx,-cy);
    room();monitor();
    ctx.save();ctx.beginPath();ctx.rect(screen.x,screen.y,screen.w,screen.h);ctx.clip();
    ctx.translate(screen.x,screen.y);ctx.scale(screen.w/1280,screen.h/720);
    if(started)drawLoading();
    else{
      rect(0,0,1280,720,'#17191c');
      const hover=hit(pointer,buttonRect)||focused;
      rect(button.x,button.y,button.w,button.h,hover?'#31453b':'#232c28',4);
      ctx.strokeStyle=hover?'#d5ead7':'#819486';ctx.lineWidth=2;ctx.strokeRect(button.x,button.y,button.w,button.h);
      label('START',640,333,36,'#edf4e7');
    }
    if(cursor&&zoom===0){
      const x=(pointer.x-screen.x)*1280/screen.w,y=(pointer.y-screen.y)*720/screen.h;
      poly([[x,y],[x,y+27],[x+7,y+20],[x+13,y+32],[x+18,y+29],[x+12,y+18],[x+23,y+18]],'#f1f5ea','#2d4635',2);
    }
    ctx.restore();keyboard();
    hands(pointer,clickTime>=0&&!reduced?Math.sin(Math.min(1,clickTime/.22)*Math.PI):0);
    ctx.restore();
  }
  return {draw,buttonRect,clampPointer,hitButton:p=>hit(p,buttonRect),onScreen:p=>hit(p,screen)};
};
