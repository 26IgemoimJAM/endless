'use strict';

// The only place that decides the running order. Games are named by their id, so
// entries can be moved, removed or repeated between the lists without other edits.
const stageOrder={
  // Played once from the first loading bar. Keep at least one flat game at the front.
  once:['pull','drop','lights','arrows','timing','hammer','path','balance','pipes','tow'],
  // Repeated forever afterwards.
  loop:['runner','tower']
};
const firstStage=()=>stageOrder.once[0];
// The menu shows each game once, in the order it is first played.
const stageIds=()=>[...new Set([...stageOrder.once,...stageOrder.loop])];
function nextStage(id){
  const {once,loop}=stageOrder;
  const i=once.indexOf(id);
  if(i!==-1)return once[i+1]??loop[0];
  return loop[(loop.indexOf(id)+1)%loop.length];
}
