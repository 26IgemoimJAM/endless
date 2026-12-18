// PROTOTYPE - NOT FOR PRODUCTION
// Question: 멈춘 끝을 확대할 때마다 다른 방식으로 바를 채우는 재미가 이어지는가?
// Date: 2026-12-18
// Every tuning value lives here, each with value, min, max and step. The game reads them live
// through tune.<name> (index.html); the tweak panel, an add-on, writes them back here.
window.CONFIG = {
  seed: 1,
  volume: { value: 0.35, min: 0, max: 1, step: 0.05 },
  // Relative size of the next scene before the tenfold zoom into the remaining gap.
  previewScale: { value: 0.2, min: 0.1, max: 1, step: 0.05 },
  // Seconds. First visits allow time for discovery, then repeat rounds speed up.
  loading: { value: 4, min: 1, max: 8, step: 0.25 },
  zoom: { value: 1, min: 0.3, max: 1.5, step: 0.05 },
  dwell: { value: 0.42, min: 0.2, max: 1, step: 0.02 },
  siteTime: { value: 18, min: 8, max: 30, step: 1 },
  tugTime: { value: 14, min: 8, max: 30, step: 1 },
  millTime: { value: 21, min: 8, max: 40, step: 1 },
  ramp: { value: 0.095, min: 0.01, max: 0.25, step: 0.005 },
  maxSpeed: { value: 2.35, min: 1, max: 3, step: 0.05 },
  brickTime: { value: 0.24, min: 0.1, max: 0.5, step: 0.01 },
  sweep: { value: 1.38, min: 1, max: 2, step: 0.01 },
  goodZone: { value: 0.32, min: 0.2, max: 0.5, step: 0.01 },
  pulls: { value: 4, min: 2, max: 6, step: 1 },
  snapRadius: { value: 64, min: 25, max: 82, step: 1 }
};
