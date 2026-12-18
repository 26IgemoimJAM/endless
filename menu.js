'use strict';

// Use the same stage IDs and names for the selector and the live game.
const gameMenu=$('#game-menu'),menuToggle=$('#menu-toggle');
const panel=$('#stage-panel'),shade=$('#menu-shade'),stageList=$('#stage-list');
const icons={
  pull:'M3 5v14M3 12c4-10 8 10 12 0h6m-4-4 4 4-4 4',
  drop:'M3 12h6v6H3zM9 12h6v6H9zM15 12h6v6h-6zM9 6h6v6H9z',
  lights:'M9 17c0-3-4-4-4-8a7 7 0 0 1 14 0c0 4-4 5-4 8zM10 21h4M12 17v-6m-2-2 2 2 2-2',
  arrows:'M2 12h20M12 2v20M5 9l-3 3 3 3M19 9l3 3-3 3M9 5l3-3 3 3M9 19l3 3 3-3',
  timing:'M3 9h18v6H3zM12 3v18M9 5l3-3 3 3M9 19l3 3 3-3',
  hammer:'M3 19 13 9l2 2L5 21zM9 5l4-3 9 9-3 4z',
  path:'M2 18h3c4 0 3-8 7-8s3 8 7 8h3M17 12V3l5 2-5 2',
  balance:'M2 14l20-6M7 21l5-8 5 8zM4 8a2 2 0 1 1 4 0 2 2 0 1 1-4 0',
  pipes:'M3 6h10a5 5 0 0 1 5 5v10M3 12h9v9M3 4v10M10 21h10',
  tow:'M2 12h6l4-8 4 16 3-8h3M19 9l3 3-3 3',
  runner:'M3 21 8 3h8l5 18M12 4v3m0 4v3m0 4v3',
  tower:'M8 22V2h8v20M3 20h5M16 15h5M3 10h5M16 5h5'
};
const ids=stageIds();
const choices=ids.map(id=>{
  const game=stages[id];
  const button=document.createElement('button');
  button.type='button';
  button.innerHTML='<svg viewBox="0 0 24 24" aria-hidden="true"><path d="'+icons[id]+'"/></svg>';
  button.append(game.name);
  button.onclick=()=>{
    setMenu(false);
    selectStage(id);
  };
  stageList.append(button);
  return button;
});

function setMenu(open){
  menuOpen=open;
  panel.hidden=shade.hidden=!open;
  menuToggle.setAttribute('aria-expanded',String(open));
  syncPause();
  if(open){
    choices.forEach((button,i)=>{
      if(ids[i]===stage)button.setAttribute('aria-current','true');
      else button.removeAttribute('aria-current');
    });
    panel.scrollTop=0;
    (choices[ids.indexOf(stage)]||choices[0]).focus();
  }else if(gameMenu.contains(document.activeElement)){
    document.activeElement.blur();
  }
}
menuToggle.onclick=()=>setMenu(!menuOpen);
shade.onclick=()=>setMenu(false);
gameMenu.addEventListener('keydown',e=>{
  if(!menuOpen)return;
  const i=choices.indexOf(e.target);
  const count=choices.length;
  switch(e.key){
    case 'Escape':setMenu(false);break;
    case 'ArrowDown':choices[(i+1)%count].focus();break;
    case 'ArrowUp':choices[i<=0?count-1:i-1].focus();break;
    case 'Home':choices[0].focus();break;
    case 'End':choices[count-1].focus();break;
    default:return;
  }
  e.preventDefault();
  e.stopPropagation();
});
