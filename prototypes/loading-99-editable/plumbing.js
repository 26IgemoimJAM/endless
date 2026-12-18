// PROTOTYPE - NOT FOR PRODUCTION
/** Pure movement, pipe connections and fixed-step water simulation for stage seven. */
window.PipePuzzle = (() => {
  const baseMasks = { I: 10, L: 3, T: 11, X: 15 };
  const dirs = [ [-1,0,1,4], [0,1,2,8], [1,0,4,1], [0,-1,8,2] ];
  const clamp = (v,a,b) => Math.max(a,Math.min(b,v));
  /** Rotate a four-port mask clockwise in quarter turns. */
  function rotateMask(mask,rot) {
    let m=mask;
    for(let i=0;i<(rot&3);i++)m=((m<<1)&15)|((m&8)?1:0);
    return m;
  }
  const bitTo = (a,b) => b[0]<a[0]?1:b[1]>a[1]?2:b[0]>a[0]?4:8;
  /** Floor position from which the character can physically operate a valve. */
  function valvePoint(m,r,c) {
    return {x:(c+0.5)*m.cfg.cell,y:(r+0.5)*m.cfg.cell+m.cfg.valveFootOffset};
  }
  /** Create a deterministic, solvable board with four one-turn repairs. */
  function create(cfg) {
    const m={cfg,tiles:cfg.layout.map((row,r)=>row.map((t,c)=>{
      const rot=cfg.decoyRotations[r][c];
      return {t,rot,solutionRot:rot,visRot:rot*Math.PI/2,fromAngle:0,turnT:0,
        fill:0,reachable:false,depth:Infinity,parent:null};
    })),player:{x:0,y:0},target:null,nearby:null,work:null,moving:false,facing:1,
      turns:0,order:[],pathConnected:false,destinationFill:0,solved:false,done:false,
      completeT:0,accumulator:0,progress:0,dirty:true};
    cfg.route.forEach(([r,c],index)=>{
      const a=[r,c],previous=index?cfg.route[index-1]:[r,-1];
      const next=index<cfg.route.length-1?cfg.route[index+1]:[r,cfg.cols];
      const mask=bitTo(a,previous)|bitTo(a,next),tile=m.tiles[r][c];
      for(let rot=0;rot<4;rot++)if(rotateMask(baseMasks[tile.t],rot)===mask){tile.solutionRot=rot;break;}
      tile.rot=tile.solutionRot+(cfg.scramble.some(([rr,cc])=>rr===r&&cc===c)?3:0);
      tile.visRot=tile.rot*Math.PI/2;
    });
    Object.assign(m.player,valvePoint(m,cfg.entryRow,0));
    rebuild(m);
    m.nearby=nearest(m);
    return m;
  }
  /** Rebuild reciprocal source connectivity; a geometrical route alone is not completion. */
  function rebuild(m) {
    for(const row of m.tiles)for(const t of row){t.reachable=false;t.depth=Infinity;t.parent=null;}
    m.order=[];
    const first=m.tiles[m.cfg.entryRow][0];
    if(first.turnT<=0&&(rotateMask(baseMasks[first.t],first.rot)&8)){
      first.reachable=true;first.depth=0;m.order.push([m.cfg.entryRow,0]);
    }
    for(let i=0;i<m.order.length;i++){
      const [r,c]=m.order[i],tile=m.tiles[r][c],mask=rotateMask(baseMasks[tile.t],tile.rot);
      for(const [dr,dc,bit,opposite] of dirs){
        const nr=r+dr,nc=c+dc;
        if(nr<0||nr>=m.cfg.rows||nc<0||nc>=m.cfg.cols)continue;
        const next=m.tiles[nr][nc];
        if(next.reachable||next.turnT>0||!(mask&bit)||!(rotateMask(baseMasks[next.t],next.rot)&opposite))continue;
        next.reachable=true;next.depth=tile.depth+1;next.parent=[r,c];m.order.push([nr,nc]);
      }
    }
    const end=m.tiles[m.cfg.exitRow][m.cfg.cols-1];
    m.pathConnected=end.reachable&&!!(rotateMask(baseMasks[end.t],end.rot)&2);
    m.dirty=false;
  }
  /** Find a valve within interaction distance of the character, never across the board. */
  function nearest(m) {
    let best=null,distance=m.cfg.interactionRadius;
    for(let r=0;r<m.cfg.rows;r++)for(let c=0;c<m.cfg.cols;c++){
      const p=valvePoint(m,r,c),d=Math.hypot(m.player.x-p.x,m.player.y-p.y);
      if(d<=distance){distance=d;best={r,c};}
    }
    return best;
  }
  /** Queue a walk-and-turn action; clicking a distant pipe cannot turn it immediately. */
  function requestTurn(m,r,c) {
    if(m.solved||r<0||r>=m.cfg.rows||c<0||c>=m.cfg.cols||m.tiles[r][c].turnT>0)return false;
    m.target={r,c};
    return true;
  }
  function turn(m,r,c) {
    const tile=m.tiles[r][c],point=valvePoint(m,r,c);
    if(m.solved||tile.turnT>0||Math.hypot(m.player.x-point.x,m.player.y-point.y)>0.5)return;
    tile.fromAngle=tile.visRot;tile.rot++;tile.turnT=m.cfg.turnSeconds;tile.fill=0;
    m.work={r,c,left:m.cfg.turnSeconds};m.turns++;m.dirty=true;
  }
  function fluidStep(m,h) {
    const previous=m.tiles.map(row=>row.map(t=>t.fill));
    for(let r=0;r<m.cfg.rows;r++)for(let c=0;c<m.cfg.cols;c++){
      const tile=m.tiles[r][c];
      const supplied=tile.reachable&&(tile.parent===null||previous[tile.parent[0]][tile.parent[1]]>=1);
      tile.fill=supplied?Math.min(1,tile.fill+h/m.cfg.tileFillSeconds):Math.max(0,tile.fill-h/m.cfg.drainSeconds);
    }
    const end=m.tiles[m.cfg.exitRow][m.cfg.cols-1];
    if(m.pathConnected&&end.fill>=1)m.destinationFill=Math.min(1,m.destinationFill+h/m.cfg.outputSeconds);
    else m.destinationFill=Math.max(0,m.destinationFill-h/m.cfg.drainSeconds);
    if(m.destinationFill>=1){
      if(!m.solved){m.solved=true;m.completeT=0;}
      else m.completeT+=h;
      if(m.completeT+1e-9>=m.cfg.completeHoldSeconds)m.done=true;
    }
  }
  /** Advance walking, one local valve action and water; dx/dy are held movement axes. */
  function update(m,dt,input={}) {
    if(m.done)return;
    for(const row of m.tiles)for(const tile of row)if(tile.turnT>0){
      tile.turnT=Math.max(0,tile.turnT-dt);
      const t=1-tile.turnT/m.cfg.turnSeconds,e=t*t*(3-2*t);
      tile.visRot=tile.fromAngle+(tile.rot*Math.PI/2-tile.fromAngle)*e;
      if(tile.turnT===0)m.dirty=true;
    }
    if(m.work){m.work.left=Math.max(0,m.work.left-dt);if(!m.work.left)m.work=null;}
    m.moving=false;
    if(!m.solved){
      let dx=input.dx||0,dy=input.dy||0;
      const magnitude=Math.hypot(dx,dy);
      if(magnitude){
        m.target=null;m.work=null;dx/=magnitude;dy/=magnitude;
        const x=m.player.x,y=m.player.y;
        m.player.x=clamp(x+dx*m.cfg.walkSpeed*dt,m.cfg.walkMargin,m.cfg.cols*m.cfg.cell-m.cfg.walkMargin);
        m.player.y=clamp(y+dy*m.cfg.walkSpeed*dt,m.cfg.walkMinY,m.cfg.rows*m.cfg.cell-8);
        m.moving=Math.hypot(m.player.x-x,m.player.y-y)>0.01;
        if(dx)m.facing=Math.sign(dx);
      }
      m.nearby=nearest(m);
      if(input.interact&&m.nearby)requestTurn(m,m.nearby.r,m.nearby.c);
      if(m.target){
        const {r,c}=m.target,p=valvePoint(m,r,c);
        const ax=p.x-m.player.x,ay=p.y-m.player.y,d=Math.hypot(ax,ay),step=m.cfg.walkSpeed*dt;
        if(d<=step+1e-9){Object.assign(m.player,p);m.target=null;turn(m,r,c);}
        else if(d>0){m.player.x+=ax/d*step;m.player.y+=ay/d*step;m.moving=step>0;if(ax)m.facing=Math.sign(ax);}
      }
    }
    if(m.dirty)rebuild(m);
    m.accumulator+=dt;
    while(m.accumulator+1e-9>=m.cfg.simulationStep){
      fluidStep(m,m.cfg.simulationStep);m.accumulator-=m.cfg.simulationStep;
      if(m.done){m.accumulator=0;break;}
    }
    const water=m.tiles.flat().reduce((sum,t)=>sum+t.fill,0);
    m.progress=m.solved?1:Math.min(0.9,water/m.cfg.route.length*0.9)+m.destinationFill*0.1;
    m.nearby=nearest(m);
  }
  return {baseMasks,rotateMask,create,valvePoint,rebuild,nearest,requestTurn,update};
})();
