// PROTOTYPE - NOT FOR PRODUCTION
/** Build a stair around the standing loading bar, then climb it to fill the bar. */
window.TOWER_CONFIG = Object.freeze({
  limit: 45,
  // Each section covers a quarter turn around the round bar.
  sections: 6, steps: 5,
  radius: 112, top: 660 / 0.9, goal: 660,
  stepDepth: 60, stepRise: 22, stepThick: 13,
  buildZoom: 1.3, turnResponse: 4.2,
  holdSeconds: 0.72, popDelay: 0.075, popSpeed: 4.5,
  cubeHalf: 21, grabRadius: 50, followResponse: 16, flySpeed: 3.8,
  snapDistance: 62, dropDistance: 130, wallMargin: 24, wallHeight: 95,
  // Cubes and red blocks circle the bar in opposite directions. Heights are above eye
  // level, clear of the open steps, so a cube always has to be pulled down into place.
  orbitSpeed: 0.7, orbitHurry: 2.4, orbitRadius: 285,
  cubeHeights: [70, 118, 90, 138, 78, 128],
  shields: [
    { height: 82, angle: 0.5, speed: -0.95 },
    { height: 122, angle: 3.4, speed: -0.72 }
  ],
  // Red blocks keep to a wider ring, so they always pass in front of the cubes.
  shieldRadius: 345, shieldAngle: 0.21, shieldDepth: 30, shieldHeight: 62,
  cursorSpeed: 560,
  // Steps per second. Every press adds climbPush and climbDrag wears it off again, so
  // quick tapping builds up speed. Holding only keeps the slow climbSpeed.
  climbPush: 3.4, climbDrag: 1.6, climbTop: 22, climbSpeed: 3.6, settleSpeed: 2,
  joinSeconds: 0.5, zoomOutSpeed: 0.95,
  playerHeight: 62
});
