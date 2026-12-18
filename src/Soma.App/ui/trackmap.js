// Shared by the Track and Debrief maps (12-18, his: turn numbers off the track, no background): where a turn's number
// goes, beside the track on the outside of the bend.
"use strict";
window.turnLabelAt = (points, share, dist) => {
  const n = points.length, i = Math.round((((share % 1) + 1) % 1) * n) % n;
  const a = points[(i - 2 + n) % n], b = points[i], c = points[(i + 2) % n];
  const tx = c[0] - a[0], ty = c[1] - a[1], len = Math.hypot(tx, ty) || 1;
  // The bend turns towards the side of the cross product's sign; the label goes the other way, outside it.
  const cross = (b[0] - a[0]) * (c[1] - b[1]) - (b[1] - a[1]) * (c[0] - b[0]), side = cross > 0 ? -1 : 1;
  return [b[0] + side * (-ty / len) * dist, b[1] + side * (tx / len) * dist];
};
