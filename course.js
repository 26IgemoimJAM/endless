'use strict';

/* Shapes shared by the 3D games. A 3D stage is a normal stage with space:'3d' and a
   transition (see transition.js). Its create() returns
     update(dt), render(view), and optionally enter(style), down, move, up, key.
   Optional stage fields: backdrop paints the whole screen, selectSeconds is the
   opening time from the menu, timerY is the height of the time limit line. */

const is3D=game=>game?.space==='3d';
const smooth=v=>clamp(v)**2*(3-2*clamp(v));

function face(points,color,edge,width=1){
  c.beginPath();
  for(const p of points)c.lineTo(...p);
  c.closePath();
  if(color){c.fillStyle=color;c.fill()}
  if(edge){c.lineWidth=width;c.strokeStyle=edge;c.stroke()}
}
// Positive when the corners run clockwise on screen, so the face looks at us.
function facing(points){
  let area=0;
  points.forEach(([x,y],i)=>{
    const [X,Y]=points[(i+1)%points.length];
    area+=x*Y-X*y;
  });
  return area;
}
// The six faces of an axis-aligned box, each wound clockwise from outside.
function boxFaces(x,X,y,Y,z,Z){
  return [
    {side:'front',points:[[x,Y,z],[X,Y,z],[X,y,z],[x,y,z]]},
    {side:'back',points:[[X,Y,Z],[x,Y,Z],[x,y,Z],[X,y,Z]]},
    {side:'right',points:[[X,Y,z],[X,Y,Z],[X,y,Z],[X,y,z]]},
    {side:'left',points:[[x,Y,Z],[x,Y,z],[x,y,z],[x,y,Z]]},
    {side:'top',points:[[x,Y,Z],[X,Y,Z],[X,Y,z],[x,Y,z]]},
    {side:'bottom',points:[[x,y,z],[X,y,z],[X,y,Z],[x,y,Z]]}
  ];
}
