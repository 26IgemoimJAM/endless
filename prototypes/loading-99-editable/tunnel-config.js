// PROTOTYPE - NOT FOR PRODUCTION
/** Moderate automatic pace, continuous circular steering and a finite set of data errors. */
window.TUNNEL_CONFIG = Object.freeze({
  cruiseSpeed: 640,
  boostSpeed: 45,
  courseLength: 9600,
  speedResponse: 6,
  turnSpeed: 1.8,
  turnResponse: 8,
  dragDistance: 165,
  jumpSpeed: 500,
  gravity: 1350,
  playerZ: 140,
  hitWindow: 38,
  hitSpeed: 320,
  hitSlowSeconds: 0.32,
  hitShakeSeconds: 0.22,
  invulnerableSeconds: 1.0,
  angularPadding: 0.12,
  lowClearance: 36,
  highClearance: 88,
  boostSeconds: 0.45,
  orbRadius: 0.34,
  firstError: 1200,
  errorSpacing: 860,
  transitionSeconds: 1.65,
  errors: [
    { angle: 0.00, span: 0.68, turn: 0, low: false, label: 'ERR_404' },
    { angle: 1.70, span: 0.62, turn: 0, low: true, label: 'BAD_DATA' },
    { angle: -1.80, span: 0.76, turn: 0.20, low: false, label: 'CRC_FAIL' },
    { angle: 3.00, span: 0.66, turn: 0, low: false, label: '0xDEAD' },
    { angle: -0.70, span: 0.62, turn: 0, low: true, label: 'BAD_FRAME' },
    { angle: 0.90, span: 0.78, turn: -0.18, low: false, label: 'ERR_503' },
    { angle: -2.80, span: 0.64, turn: 0, low: false, label: 'DESYNC' },
    { angle: 2.40, span: 0.62, turn: 0, low: true, label: 'MEM_ERR' },
    { angle: -1.10, span: 0.72, turn: 0.16, low: false, label: 'CRC_FAIL' },
    { angle: 0.35, span: 0.68, turn: 0, low: false, label: 'ERR_404' }
  ],
  orbs: [
    { distance: 1800, angle: -1.0 }, { distance: 3500, angle: 0.7 },
    { distance: 5200, angle: 2.4 }, { distance: 6900, angle: -2.0 },
    { distance: 8600, angle: 1.3 }
  ]
});
