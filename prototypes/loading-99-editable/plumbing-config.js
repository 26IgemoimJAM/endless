// PROTOTYPE - NOT FOR PRODUCTION
/** Stage seven: walk to four valves and restore a continuous water route. */
window.PLUMBING_CONFIG = Object.freeze({
  cols: 5, rows: 3, cell: 104,
  entryRow: 1, exitRow: 1,
  walkSpeed: 235, walkMargin: 18, walkMinY: 36, valveFootOffset: 34,
  interactionRadius: 46,
  turnSeconds: 0.30,
  tileFillSeconds: 0.20,
  drainSeconds: 0.22,
  outputSeconds: 0.65,
  completeHoldSeconds: 0.65,
  simulationStep: 1 / 120,
  transitionSeconds: 1.65,
  layout: [ ['L','L','L','I','L'], ['I','L','L','L','L'], ['L','I','I','L','L'] ],
  decoyRotations: [ [1,0,0,1,2], [0,0,0,0,0], [0,0,1,0,0] ],
  route: [[1,0],[1,1],[0,1],[0,2],[1,2],[1,3],[2,3],[2,4],[1,4]],
  scramble: [[1,1],[0,2],[1,3],[2,4]]
});
