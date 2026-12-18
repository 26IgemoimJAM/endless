// PROTOTYPE - NOT FOR PRODUCTION
/** The hidden maze's floor plan, camera and movement in cell units. */
window.MAZE_CONFIG=Object.freeze({
  layout:Object.freeze([
    '#.###########',
    '#...#.......#',
    '###.###.#.###',
    '#.#...#.#...#',
    '#.###.#####.#',
    '#.....#...#.#',
    '#.#####.#.#.#',
    '#...#.......#',
    '###.###.###.#',
    '#.......#....',
    '#############'
  ]),
  entrance:1,exitRow:9,apron:2,
  speed:3.85,radius:.21,paintSeconds:.18,
  gapReward:.9,fillSeconds:.86,finishPause:1.2,
  revealHold:.46,revealEnd:.96,
  wallHeight:.59,yaw:-.33,pitch:1.02,dragRadius:54,playerHeight:.74
});
