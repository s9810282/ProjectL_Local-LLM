'use strict';
// Lobby backdrop renderer: draws the world AROUND the lobby room (other rooms + desert) through the lobby camera.
// usage: node bg.js [--draft] out.png
const cam = require('./cam.js');
const { writePng } = require('./png.js');
const args = process.argv.slice(2);
const DRAFT = args.includes('--draft');
const OUTFILE = args.find(a => a.endsWith('.png')) || 'bg.png';
const LW = 2560, LH = 1080;                    // logical frame; centre 1920 px = the 16:9 game view
const OUT = DRAFT ? 1 : 1.5, SS = DRAFT ? 1 : 2, K = OUT * SS;
const W = Math.round(LW * K), H = Math.round(LH * K);
const MW = Math.round(LW * OUT), MH = Math.round(LH * OUT);   // mask buffers (shadow / AO)
const Y0 = -0.68;                               // ground level around the lobby (= lobby plinth bottom)
const LX0 = -10.12, LX1 = 10.30, LZ0 = -11.57, LZ1 = 11.35;   // lobby plinth footprint
const VWALL = -18.4;                            // vault far wall (inner face)

// ---------- small math
const norm = v => { const l = Math.hypot(v[0], v[1], v[2]) || 1; return [v[0] / l, v[1] / l, v[2] / l]; };
const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const clamp = (x, a, b) => x < a ? a : x > b ? b : x;
const lerp = (a, b, t) => a + (b - a) * t;
const smooth = (e0, e1, x) => { const t = clamp((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t); };
const mixc = (a, b, t) => [lerp(a[0], b[0], t), lerp(a[1], b[1], t), lerp(a[2], b[2], t)];
const mulc = (a, s) => [a[0] * s, a[1] * s, a[2] * s];
function hash2(ix, iy) { let h = Math.imul(ix | 0, 374761393) + Math.imul(iy | 0, 668265263) | 0; h = Math.imul(h ^ (h >>> 13), 1274126177); return ((h ^ (h >>> 16)) >>> 0) / 4294967296; }
function vnoise(x, y) {
  const ix = Math.floor(x), iy = Math.floor(y), fx = x - ix, fy = y - iy, u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy);
  const a = hash2(ix, iy), b = hash2(ix + 1, iy), c = hash2(ix, iy + 1), d = hash2(ix + 1, iy + 1);
  return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
}
function fbm(x, y, o) { let s = 0, a = 0.5, f = 1, n = 0; for (let i = 0; i < o; i++) { s += a * vnoise(x * f, y * f); n += a; f *= 2.03; a *= 0.5; } return s / n; }

const SUN = norm([-0.42, 0.86, -0.30]);        // direction towards the sun (comes from -x,-z: screen left)
const LIN = norm([0.20, 0.88, -0.42]);         // stylised indoor key light

// ---------- scene (triangles)
const tris = [];
function addConvex(pts, faces, col, opt = {}) {
  const c = [0, 0, 0]; for (const p of pts) { c[0] += p[0]; c[1] += p[1]; c[2] += p[2]; } c[0] /= pts.length; c[1] /= pts.length; c[2] /= pts.length;
  for (const f of faces) {
    const idx = f.idx || f, fcol = f.col || col;
    let n = norm(cross(sub(pts[idx[1]], pts[idx[0]]), sub(pts[idx[2]], pts[idx[0]])));
    const fc = [0, 0, 0]; for (const i of idx) { fc[0] += pts[i][0]; fc[1] += pts[i][1]; fc[2] += pts[i][2]; } fc[0] /= idx.length; fc[1] /= idx.length; fc[2] /= idx.length;
    if (dot(n, sub(fc, c)) < 0) n = [-n[0], -n[1], -n[2]];
    for (let k = 1; k + 1 < idx.length; k++) tris.push({ a: pts[idx[0]], b: pts[idx[k]], c: pts[idx[k + 1]], n, col: fcol, zone: opt.zone || 'in', emis: !!opt.emis, noShadow: !!opt.noShadow, noAO: !!opt.noAO, noDraw: !!opt.noDraw, tex: f.tex || opt.tex || null, base: opt.base === undefined ? Y0 : opt.base });
  }
}
// axis-aligned box (optionally rotated about Y around its centre). opt.top / opt.sideX / opt.sideZ override face colours
function box(x0, y0, z0, x1, y1, z1, col, opt = {}) {
  const cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, r = opt.rot || 0, cs = Math.cos(r), sn = Math.sin(r);
  const P = (x, y, z) => { const dx = x - cx, dz = z - cz; return [cx + dx * cs + dz * sn, y, cz - dx * sn + dz * cs]; };
  const pts = [P(x0, y0, z0), P(x1, y0, z0), P(x1, y0, z1), P(x0, y0, z1), P(x0, y1, z0), P(x1, y1, z0), P(x1, y1, z1), P(x0, y1, z1)];
  const faces = [{ idx: [4, 5, 6, 7], col: opt.top || col, tex: opt.topTex }, { idx: [1, 2, 6, 5], col: opt.sideX || col, tex: opt.sideXTex }, { idx: [0, 1, 5, 4], col: opt.sideZ || col, tex: opt.sideZTex }, { idx: [3, 0, 4, 7], col }, { idx: [2, 3, 7, 6], col }];
  addConvex(pts, faces, col, opt);
}
// n-gon frustum (rb at bottom, rt at top), optional elliptical scale
function prism(cx, yb, cz, rb, rt, h, n, col, opt = {}) {
  const pts = [], a0 = opt.rot || 0, sx = opt.sx || 1, sz = opt.sz || 1;
  for (let i = 0; i < n; i++) { const a = a0 + i / n * Math.PI * 2; pts.push([cx + Math.cos(a) * rb * sx, yb, cz + Math.sin(a) * rb * sz]); }
  for (let i = 0; i < n; i++) { const a = a0 + i / n * Math.PI * 2; pts.push([cx + Math.cos(a) * rt * sx, yb + h, cz + Math.sin(a) * rt * sz]); }
  const faces = []; for (let i = 0; i < n; i++) faces.push([i, (i + 1) % n, n + (i + 1) % n, n + i]);
  const top = []; for (let i = 0; i < n; i++) top.push(n + i); faces.push({ idx: top, col: opt.top || col });
  addConvex(pts, faces, col, opt);
}
const ICO = (() => { const t = (1 + Math.sqrt(5)) / 2; const v = [[-1, t, 0], [1, t, 0], [-1, -t, 0], [1, -t, 0], [0, -1, t], [0, 1, t], [0, -1, -t], [0, 1, -t], [t, 0, -1], [t, 0, 1], [-t, 0, -1], [-t, 0, 1]].map(norm); const f = [[0, 11, 5], [0, 5, 1], [0, 1, 7], [0, 7, 10], [0, 10, 11], [1, 5, 9], [5, 11, 4], [11, 10, 2], [10, 7, 6], [7, 1, 8], [3, 9, 4], [3, 4, 2], [3, 2, 6], [3, 6, 8], [3, 8, 9], [4, 9, 5], [2, 4, 11], [6, 2, 10], [8, 6, 7], [9, 8, 1]]; return { v, f }; })();
// low-poly blob (rock / bush): jittered icosahedron, flattened at the ground
function blob(cx, cy, cz, rx, ry, rz, seed, col, opt = {}) {
  const jit = opt.jit === undefined ? 0.28 : opt.jit, r = opt.rot || 0, cs = Math.cos(r), sn = Math.sin(r);
  const pts = ICO.v.map((v, i) => { const k = 1 - jit + 2 * jit * hash2(seed * 31 + i, seed * 17 + 3); const x = v[0] * rx * k, y = v[1] * ry * k, z = v[2] * rz * k; return [cx + x * cs + z * sn, Math.max(opt.floor === undefined ? Y0 : opt.floor, cy + y), cz - x * sn + z * cs]; });
  addConvex(pts, ICO.f, col, opt);
}

// ---------- palette
const C = {
  wood: [0.50, 0.33, 0.22], woodDark: [0.34, 0.22, 0.15], woodLight: [0.66, 0.47, 0.31], woodRed: [0.56, 0.31, 0.21],
  iron: [0.23, 0.22, 0.24], steel: [0.52, 0.52, 0.55], gold: [0.90, 0.70, 0.28], cream: [0.88, 0.82, 0.70], white: [0.93, 0.91, 0.86],
  red: [0.60, 0.25, 0.20], teal: [0.25, 0.44, 0.45], navy: [0.20, 0.27, 0.40], green: [0.33, 0.46, 0.27],
  rock: [0.64, 0.51, 0.41], rockRed: [0.66, 0.47, 0.37], cactus: [0.42, 0.50, 0.31], bush: [0.72, 0.60, 0.36], sack: [0.76, 0.66, 0.48],
  sky: [0.84, 0.93, 0.98],
};
const tint = (c, s, d = 0) => [clamp(c[0] * s + d, 0, 1), clamp(c[1] * s + d, 0, 1), clamp(c[2] * s + d, 0, 1)];

// ---------- prop builders
function crate(x, z, s, opt = {}) {
  const y = opt.y === undefined ? Y0 : opt.y, c = opt.col || C.woodLight, o = { ...opt, base: y };
  box(x - s / 2, y, z - s / 2, x + s / 2, y + s, z + s / 2, c, { ...o, top: tint(c, 1.06) });
  const e = s * 0.09, d = 0.03; const fr = tint(c, 0.74);
  for (const [a, b] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) box(x + a * (s / 2 - e / 2) - e / 2 - (a > 0 ? -d : d) * 0, y, z + b * (s / 2 - e / 2) - e / 2, x + a * (s / 2 - e / 2) + e / 2, y + s + d, z + b * (s / 2 - e / 2) + e / 2, fr, { ...o, noAO: true });
  // rim boards on the two camera-facing sides (drawn as thin slabs)
  box(x + s / 2, y + s * 0.42, z - s / 2, x + s / 2 + d, y + s * 0.58, z + s / 2, fr, { ...o, noAO: true, noShadow: true });
  box(x - s / 2, y + s * 0.42, z - s / 2 - d, x + s / 2, y + s * 0.58, z - s / 2, fr, { ...o, noAO: true, noShadow: true });
}
function barrel(x, z, r, h, opt = {}) {
  const y = opt.y === undefined ? Y0 : opt.y, c = opt.col || C.wood, o = { ...opt, base: y, rot: 0.2 };
  prism(x, y, z, r * 0.86, r, h * 0.5, 10, c, { ...o, top: c });
  prism(x, y + h * 0.5, z, r, r * 0.86, h * 0.5, 10, c, { ...o, top: tint(c, 1.12) });
  for (const t of [0.16, 0.5, 0.84]) { const rr = r * (0.86 + 0.14 * (1 - Math.abs(t - 0.5) * 2)) + 0.02; prism(x, y + h * t - 0.045, z, rr, rr, 0.09, 10, C.iron, { ...o, noAO: true, noShadow: true, top: C.iron }); }
}
function cactus(x, z, h, opt = {}) {
  const o = { zone: 'out', ...opt }, c = C.cactus, r = 0.34 * (h / 3.4 + 0.25);
  prism(x, Y0, z, r, r * 0.95, h * 0.88, 7, c, { ...o, rot: 0.3 }); prism(x, Y0 + h * 0.88, z, r * 0.95, r * 0.5, h * 0.12, 7, c, { ...o, rot: 0.3, top: tint(c, 1.08) });
  const arm = (dir, y, len, up) => { const ax = x + dir[0] * (r + len), az = z + dir[1] * (r + len), ar = r * 0.62;
    box(Math.min(x, ax) - (dir[0] ? 0 : ar), Y0 + y - ar, Math.min(z, az) - (dir[1] ? 0 : ar), Math.max(x, ax) + (dir[0] ? 0 : ar), Y0 + y + ar, Math.max(z, az) + (dir[1] ? 0 : ar), c, { ...o, noAO: true });
    prism(ax, Y0 + y - ar, az, ar, ar * 0.9, up, 6, c, { ...o, noAO: true }); prism(ax, Y0 + y - ar + up, az, ar * 0.9, ar * 0.45, ar * 0.6, 6, c, { ...o, noAO: true, top: tint(c, 1.08) }); };
  if (h > 2.2) { arm([1, 0], h * 0.42, 0.42, h * 0.36); arm([0, -1], h * 0.56, 0.36, h * 0.26); }
  else if (h > 1.5) arm([0, -1], h * 0.45, 0.3, h * 0.3);
}
function rocks(x, z, s, seed, opt = {}) {
  const o = { zone: 'out', ...opt };
  blob(x, Y0 + s * 0.42, z, s * 1.05, s * 0.72, s * 0.85, seed, C.rock, { ...o, rot: seed });
  blob(x + s * 1.0, Y0 + s * 0.22, z - s * 0.55, s * 0.55, s * 0.4, s * 0.5, seed + 5, C.rockRed, { ...o, rot: seed * 2 });
  blob(x - s * 0.75, Y0 + s * 0.16, z - s * 0.75, s * 0.4, s * 0.3, s * 0.36, seed + 9, tint(C.rock, 0.92), { ...o, rot: seed * 3 });
}
function bush(x, z, s, seed, opt = {}) { const o = { zone: 'out', ...opt, jit: 0.34 }; blob(x, Y0 + s * 0.5, z, s, s * 0.72, s, seed, C.bush, o); blob(x + s * 0.6, Y0 + s * 0.3, z + s * 0.4, s * 0.55, s * 0.45, s * 0.55, seed + 3, tint(C.bush, 0.9, 0.02), o); }
function fencePost(x, z, h, opt = {}) { box(x - 0.14, Y0, z - 0.14, x + 0.14, Y0 + h, z + 0.14, C.woodDark, { zone: 'out', ...opt, top: tint(C.wood, 1.1) }); }

// ---------- world content
const lights = [];   // daylight shafts: windows in the far wall plane x = xw (sun comes from -x)
const lanterns = []; // warm lamps on the wall posts: [x, y, z]
// light level of the hall floor: brighter near the lobby and under lanterns, darker towards the far corners
function hallLight(x, z) {
  const dx = Math.max(LX0 - x, 0, x - LX1), dz = Math.max(LZ0 - z, 0, z - LZ1), d = Math.hypot(dx, dz);
  let l = 0.60 + 0.42 * Math.exp(-d / 8.5);
  for (const p of lanterns) { const r2 = (x - p[0] - 1.2) * (x - p[0] - 1.2) + (z - p[2]) * (z - p[2]); l += 0.34 * Math.exp(-r2 / 9.5); }
  return l;
}
function buildScene() {
  // ===== lobby proxies (never drawn: only cast the contact shade / sun shadow of the real 3D room)
  box(LX0, Y0, LZ0, LX1, -0.1, LZ1, C.wood, { noDraw: true, zone: 'out', noShadow: true });
  box(LX0 + 0.3, Y0, LZ1 - 1.45, LX1 - 0.3, 5.4, LZ1 - 0.9, C.wood, { noDraw: true, zone: 'out', noAO: true });   // +z wall (gate wall)

  // ===== far wall of the hall (post-and-beam, windows, lanterns) beyond the lobby's -x wall
  const wallC = [0.35, 0.215, 0.165], beamC = [0.25, 0.16, 0.125], stoneC = [0.60, 0.53, 0.45];
  const plankTexZ = (c, x, y, z) => { const u = z / 0.62, f = u - Math.floor(u), id = hash2(Math.floor(u), 7); const k = (f < 0.06 ? 0.74 : 1) * (0.93 + 0.14 * id); return [c[0] * k, c[1] * k, c[2] * k]; };
  box(VWALL - 0.6, Y0, LZ0 - 14, VWALL, 4.9, LZ1 + 0.6, wallC, { sideXTex: plankTexZ, top: beamC });
  box(VWALL - 0.7, 4.3, LZ0 - 14, VWALL + 0.12, 4.95, LZ1 + 0.6, beamC, { noAO: true });                 // top beam
  box(VWALL, Y0, LZ0 - 14, VWALL + 0.1, Y0 + 0.4, LZ1 + 0.6, beamC, { noAO: true });                     // baseboard
  box(VWALL, 1.95, LZ0 - 14, VWALL + 0.07, 2.2, LZ1 + 0.6, beamC, { noAO: true, noShadow: true });       // mid rail
  for (const zp of [-10.2, -4.5, 1.3, 6.9]) {                                                             // posts on stone bases + lanterns
    box(VWALL, Y0, zp - 0.28, VWALL + 0.36, 4.3, zp + 0.28, beamC, { noAO: true });
    box(VWALL, Y0, zp - 0.4, VWALL + 0.5, Y0 + 0.75, zp + 0.4, stoneC, { top: tint(stoneC, 1.08) });
    const lx = VWALL + 0.62, ly = 2.75;
    box(VWALL + 0.36, ly + 0.55, zp - 0.05, lx + 0.1, ly + 0.63, zp + 0.05, C.iron, { noAO: true, noShadow: true });
    box(lx - 0.16, ly, zp - 0.16, lx + 0.16, ly + 0.46, zp + 0.16, [1.0, 0.74, 0.38], { emis: true, noAO: true, noShadow: true });
    box(lx - 0.2, ly + 0.46, zp - 0.2, lx + 0.2, ly + 0.55, zp + 0.2, C.iron, { noAO: true, noShadow: true }); box(lx - 0.2, ly - 0.07, zp - 0.2, lx + 0.2, ly, zp + 0.2, C.iron, { noAO: true, noShadow: true });
    lanterns.push([lx, ly + 0.23, zp]);
  }
  for (const zc of [-7.4, -1.6, 4.1, 9.4]) {                                                              // windows (daylight)
    const z0 = zc - 1.15, z1 = zc + 1.15, y0 = 1.1, y1 = 3.9, xf = VWALL + 0.02;
    box(xf, y0, z0, xf + 0.02, y1, z1, [0.93, 0.92, 0.84], { emis: true, noAO: true, noShadow: true });
    for (const [a, b, c2, d] of [[y0 - 0.14, y0, z0 - 0.14, z1 + 0.14], [y1, y1 + 0.14, z0 - 0.14, z1 + 0.14], [y0, y1, z0 - 0.14, z0], [y0, y1, z1, z1 + 0.14], [y0, y1, zc - 0.05, zc + 0.05], [(y0 + y1) / 2 - 0.05, (y0 + y1) / 2 + 0.05, z0, z1]]) box(xf, a, c2, xf + 0.12, b, d, beamC, { noAO: true, noShadow: true });
    lights.push({ xw: VWALL, y0, y1, z0, z1 });
  }
  // a few timber props in the visible strip (same wood family as the lobby)
  crate(-15.35, -3.0, 1.1, { col: [0.50, 0.36, 0.25] }); crate(-15.5, -4.25, 0.9, { col: [0.45, 0.32, 0.22] }); crate(-15.4, -3.05, 0.66, { y: Y0 + 1.1, col: [0.53, 0.39, 0.27] });
  barrel(-16.6, -4.0, 0.56, 1.3, { col: [0.42, 0.28, 0.2] });
  barrel(-15.5, 6.6, 0.58, 1.35, { col: [0.42, 0.28, 0.2] }); crate(-15.35, 7.95, 1.0, { col: [0.48, 0.35, 0.24] });
  { // desk with a map against the far wall (mostly behind the portrait UI)
    const x0 = VWALL + 0.15, x1 = VWALL + 1.5, z0 = 2.3, z1 = 5.3; box(x0, Y0 + 1.05, z0, x1, Y0 + 1.22, z1, [0.46, 0.31, 0.22], { noAO: true });
    for (const [px, pz] of [[x0 + 0.05, z0 + 0.05], [x1 - 0.25, z0 + 0.05], [x0 + 0.05, z1 - 0.25], [x1 - 0.25, z1 - 0.25]]) box(px, Y0, pz, px + 0.2, Y0 + 1.05, pz + 0.2, beamC, {});
    box(x0 + 0.25, Y0 + 1.22, z0 + 0.5, x1 - 0.2, Y0 + 1.24, z1 - 0.6, [0.80, 0.72, 0.58], { noAO: true, noShadow: true });
  }
  // lower-left corner: barrels + crate, like a store corner
  barrel(-5.45, -13.35, 0.6, 1.4, { col: [0.42, 0.28, 0.2] }); crate(-3.75, -13.25, 1.0, { col: [0.50, 0.36, 0.25] }); barrel(-6.9, -14.9, 0.55, 1.3, { col: [0.38, 0.26, 0.19] });

  // ===== sunlit yard outside the gate wall
  const o = { zone: 'out' };
  for (let x = -9.0, i = 0; x < 6.0; x += 0.52, i++) box(x, Y0, LZ1, x + 0.49, -0.34, LZ1 + 2.3, tint([0.58, 0.41, 0.28], 0.93 + 0.14 * hash2(i, 5)), { ...o, base: Y0 - 2 });   // porch deck
  box(-9.0, Y0, LZ1 + 2.3, 6.0, -0.5, LZ1 + 2.75, [0.50, 0.35, 0.24], { ...o, base: Y0 - 2 });   // step
  // hitching rail + barrel + crate
  fencePost(-1.7, 17.25, 1.45); fencePost(0.9, 17.25, 1.45); box(-1.8, Y0 + 1.1, 17.17, 1.0, Y0 + 1.28, 17.33, C.wood, { ...o, noAO: true });
  barrel(1.95, 17.15, 0.55, 1.3, { ...o, col: [0.45, 0.3, 0.21] }); crate(-5.0, 17.3, 0.95, { ...o, col: [0.52, 0.38, 0.26] });
  cactus(-3.2, 17.3, 2.0); cactus(-0.9, 20.4, 3.0); cactus(6.4, 18.2, 3.4); cactus(9.3, 21.3, 2.4); cactus(-11.5, 17.5, 3.0);
  rocks(-6.2, 19.2, 0.6, 8); rocks(1.6, 20.9, 0.55, 13); rocks(7.9, 16.6, 0.8, 21); rocks(-9.5, 21.5, 0.9, 33);
  for (const [gx, gz, gs, sd] of [[0.6, 18.4, 0.3, 5], [-4.2, 18.6, 0.34, 9], [-2.2, 21.4, 0.32, 15], [3.0, 16.9, 0.3, 19], [-7.4, 17.4, 0.36, 25], [5.0, 20.5, 0.34, 29], [-0.3, 16.8, 0.26, 31]]) bush(gx, gz, gs, sd);
  // the hall's outer wall continues past the lobby corner (only on ultra-wide screens)
  box(LX1, Y0, LZ1 - 0.6, 30, 4.9, LZ1, wallC, { top: beamC, sideZTex: (c, x) => { const u = x / 0.62, f = u - Math.floor(u), id = hash2(Math.floor(u), 11); const k = (f < 0.06 ? 0.74 : 1) * (0.93 + 0.14 * id); return [c[0] * k, c[1] * k, c[2] * k]; } });
  box(LX1, 4.3, LZ1 - 0.7, 30, 4.95, LZ1 + 0.1, beamC, { noAO: true });
}

// ---------- ground materials (write into gcol)
const gcol = [0, 0, 0];
function planks(u, v, w, len, base, seed, grain) {
  const row = Math.floor(u / w), off = hash2(row, seed) * len, sv = (v + off) / len, seg = Math.floor(sv);
  const fu = u / w - row, fv = sv - seg, id = hash2(row * 7 + seed, seg * 13 + 5);
  const du = Math.min(fu, 1 - fu) * w, dv = Math.min(fv, 1 - fv) * len;
  let s = 0.88 + 0.22 * id + grain * (fbm(u * 5.5 + seed, v * 0.6, 2) - 0.5);
  const seam = 1 - 0.3 * (1 - smooth(0.012, 0.045, du)) - 0.22 * (1 - smooth(0.012, 0.04, dv));
  s *= seam; const warm = (id - 0.5) * 0.05;
  gcol[0] = base[0] * s + warm; gcol[1] = base[1] * s; gcol[2] = base[2] * s - warm * 0.6;
}
function panel(u, v, w, len, base, seed) {
  const row = Math.floor(u / w), off = hash2(row, seed) * len, sv = (v + off) / len, seg = Math.floor(sv);
  const fu = (u / w - row) * w, fv = (sv - seg) * len, id = hash2(row * 7 + seed, seg * 13 + 5);
  const du = Math.min(fu, w - fu), dv = Math.min(fv, len - fv);
  let s = 0.84 + 0.30 * id;
  if (du < 0.022 || dv < 0.022) s *= 0.58;                                   // seam
  else if (fu < 0.055) s *= 1.09;                                            // bevel highlight on one edge
  else {
    for (let i = 0; i < 3; i++) {                                            // thin grain lines, broken along the board
      const g = (0.12 + 0.76 * hash2(row * 5 + i, seg * 3 + seed)) * w;
      if (Math.abs(fu - g) < 0.007 && hash2(Math.floor(v * 0.55 + i * 7.3), row + i) > 0.35) { s *= 0.90; break; }
    }
    if (dv > 0.13 && dv < 0.21 && (Math.abs(fu - w * 0.27) < 0.038 || Math.abs(fu - w * 0.73) < 0.038)) { const c = Math.abs(dv - 0.17); if (c < 0.038) s *= 0.55; }   // nails
  }
  const warm = (id - 0.5) * 0.045;
  gcol[0] = base[0] * s + warm; gcol[1] = base[1] * s; gcol[2] = base[2] * s - warm * 0.6;
}
function tiles(x, z, t, a, b) {
  const ix = Math.floor(x / t), iz = Math.floor(z / t), fx = x / t - ix, fz = z / t - iz, par = (ix + iz) & 1, id = hash2(ix, iz + 99);
  const c = par ? a : b, d = Math.min(fx, 1 - fx, fz, 1 - fz) * t, s = (0.93 + 0.12 * id) * (0.72 + 0.28 * smooth(0.015, 0.06, d)) * (0.97 + 0.06 * fbm(x * 2.2, z * 2.2, 2));
  gcol[0] = c[0] * s; gcol[1] = c[1] * s; gcol[2] = c[2] * s;
}
function distSeg(px, pz, ax, az, bx, bz) { const vx = bx - ax, vz = bz - az, t = clamp(((px - ax) * vx + (pz - az) * vz) / (vx * vx + vz * vz), 0, 1); return Math.hypot(px - ax - vx * t, pz - az - vz * t); }
const ROAD = [[-2.6, 13.4], [-2.75, 16.5], [-2.8, 19.5], [-3.6, 23.5], [-5.2, 30]];
function sand(x, z) {
  const n1 = fbm(x * 0.105 + 7.3, z * 0.105 - 2.1, 4), n2 = fbm(x * 0.6 + 3, z * 0.6, 3), n3 = vnoise(x * 6.7, z * 6.7);
  const t = clamp((n1 - 0.3) / 0.42, 0, 1);
  let r = lerp(0.815, 0.905, t), g = lerp(0.675, 0.775, t), b = lerp(0.47, 0.575, t);
  const v = 0.935 + 0.09 * n2 + 0.03 * (n3 - 0.5); r *= v; g *= v; b *= v;
  const rp = Math.sin((x * 0.58 + z * 0.81) * 9.5 + fbm(x * 0.3, z * 0.3, 2) * 9), rm = smooth(0.35, 0.95, rp) * smooth(0.40, 0.66, fbm(x * 0.09 + 31, z * 0.09 + 5, 2));
  r -= 0.026 * rm; g -= 0.03 * rm; b -= 0.032 * rm;
  // packed-dirt road from the gate + wheel ruts
  let d = 1e9; for (let i = 0; i + 1 < ROAD.length; i++) d = Math.min(d, distSeg(x, z, ROAD[i][0], ROAD[i][1], ROAD[i + 1][0], ROAD[i + 1][1]));
  d += (fbm(x * 0.7, z * 0.7, 2) - 0.5) * 0.5;
  const road = 1 - smooth(0.85, 1.45, d);
  if (road > 0) { const k = 0.93 + 0.1 * fbm(x * 1.4, z * 1.4, 2); r = lerp(r, 0.765 * k, road * 0.85); g = lerp(g, 0.615 * k, road * 0.85); b = lerp(b, 0.445 * k, road * 0.85);
    const rut = (1 - smooth(0.05, 0.13, Math.abs(d - 0.5))) * smooth(0.35, 0.6, vnoise(x * 0.9, z * 0.9 + 4)); r -= 0.07 * rut; g -= 0.07 * rut; b -= 0.06 * rut; }
  // pebbles
  const cs = 1.15, ix = Math.floor(x / cs), iz = Math.floor(z / cs), h = hash2(ix + 5, iz - 3);
  if (h < 0.6) { const px = (ix + 0.2 + 0.6 * hash2(ix + 91, iz)) * cs, pz = (iz + 0.2 + 0.6 * hash2(ix, iz + 57)) * cs, rad = 0.035 + 0.075 * hash2(ix + 13, iz + 29);
    const dd = Math.hypot(x - px, z - pz); if (dd < rad) { const k = 0.72 + 0.2 * (1 - dd / rad); r *= k; g *= k * 0.98; b *= k * 0.96; } else if (Math.hypot(x - px - rad * 0.8, z - pz - rad * 0.5) < rad) { r *= 0.86; g *= 0.86; b *= 0.9; } }
  gcol[0] = r; gcol[1] = g; gcol[2] = b;
}
// sunlight through a (virtual) window in the wall plane x = xw; returns 0..1
function windowLight(x, z) {
  let m = 0;
  for (const Lt of lights) {
    if (x <= Lt.xw) continue; const t = (Lt.xw - x) / SUN[0]; if (t <= 0) continue;
    const y = Y0 + t * SUN[1], zz = z + t * SUN[2], s = Lt.soft || 0.09;
    const a = smooth(Lt.y0 - s, Lt.y0 + s, y) * (1 - smooth(Lt.y1 - s, Lt.y1 + s, y)) * smooth(Lt.z0 - s, Lt.z0 + s, zz) * (1 - smooth(Lt.z1 - s, Lt.z1 + s, zz));
    if (a <= 0) continue;
    const my = Math.abs(y - (Lt.y0 + Lt.y1) / 2), mz = Math.abs(zz - (Lt.z0 + Lt.z1) / 2);
    const bars = smooth(0.03, 0.09, my) * smooth(0.03, 0.09, mz);
    m = Math.max(m, a * bars);
  }
  return m;
}
// returns zone: 1 yard (sun-lit), 2 hall
function ground(x, z) {
  if (z > LZ1 || x < VWALL - 0.6) { sand(x, z); return 1; }
  const row = Math.floor((x + 40) / 0.66), off = hash2(row, 3) * 6.5, sv = (z + 40 + off) / 6.5, seg = Math.floor(sv);
  const fu = (x + 40) / 0.66 - row, fv = sv - seg, id = hash2(row * 7 + 3, seg * 13 + 5);
  const du = Math.min(fu, 1 - fu) * 0.66, dv = Math.min(fv, 1 - fv) * 6.5;
  let k = (0.90 + 0.20 * id) * (du < 0.02 || dv < 0.02 ? 0.70 : 1);
  if (du >= 0.02 && fu < 0.075) k *= 1.05;
  const wl = windowLight(x, z), l = hallLight(x, z) * (0.96 + 0.08 * fbm(x * 0.18 + 11, z * 0.18, 2));
  const warm = (id - 0.5) * 0.03;
  gcol[0] = (0.355 * k + warm) * l * (1 + 0.62 * wl); gcol[1] = 0.238 * k * l * (1 + 0.70 * wl); gcol[2] = (0.168 * k - warm * 0.5) * l * (1 + 0.66 * wl);
  return 2;
}

// ---------- render
const toPx = p => { const s = cam.project(p, LW, LH); return [s[0] * K, s[1] * K, s[2]]; };
function raster(pa, pb, pc, w, h, fn) {
  const minx = Math.max(0, Math.floor(Math.min(pa[0], pb[0], pc[0]))), maxx = Math.min(w - 1, Math.ceil(Math.max(pa[0], pb[0], pc[0])));
  const miny = Math.max(0, Math.floor(Math.min(pa[1], pb[1], pc[1]))), maxy = Math.min(h - 1, Math.ceil(Math.max(pa[1], pb[1], pc[1])));
  if (minx > maxx || miny > maxy) return;
  const den = (pb[1] - pc[1]) * (pa[0] - pc[0]) + (pc[0] - pb[0]) * (pa[1] - pc[1]); if (Math.abs(den) < 1e-9) return;
  const a0 = (pb[1] - pc[1]) / den, b0 = (pc[0] - pb[0]) / den, a1 = (pc[1] - pa[1]) / den, b1 = (pa[0] - pc[0]) / den;
  for (let y = miny; y <= maxy; y++) { const dy = y + 0.5 - pc[1]; for (let x = minx; x <= maxx; x++) { const dx = x + 0.5 - pc[0]; const w0 = a0 * dx + b0 * dy, w1 = a1 * dx + b1 * dy, w2 = 1 - w0 - w1; if (w0 < -1e-6 || w1 < -1e-6 || w2 < -1e-6) continue; fn(y * w + x, w0, w1, w2); } }
}
function blur(src, w, h, r) {   // two box passes each way (≈ tent filter); src Float32Array
  const tmp = new Float32Array(w * h);
  for (let pass = 0; pass < 2; pass++) {
    for (let y = 0; y < h; y++) { let s = 0; const o = y * w; for (let x = -r; x <= r; x++) s += src[o + clamp(x, 0, w - 1)]; for (let x = 0; x < w; x++) { tmp[o + x] = s / (2 * r + 1); s += src[o + Math.min(w - 1, x + r + 1)] - src[o + Math.max(0, x - r)]; } }
    for (let x = 0; x < w; x++) { let s = 0; for (let y = -r; y <= r; y++) s += tmp[clamp(y, 0, h - 1) * w + x]; for (let y = 0; y < h; y++) { src[y * w + x] = s / (2 * r + 1); s += tmp[Math.min(h - 1, y + r + 1) * w + x] - tmp[Math.max(0, y - r) * w + x]; } }
  }
}

function main() {
  const t0 = Date.now();
  buildScene();
  const KM = OUT, toM = p => { const s = cam.project(p, LW, LH); return [s[0] * KM, s[1] * KM, s[2]]; };
  // sun shadows (outdoor casters) + contact shade (all footprints)
  const sh = new Float32Array(MW * MH), ao = new Float32Array(MW * MH);
  for (const t of tris) {
    if (!t.noShadow && t.zone === 'out') { const pr = p => toM([p[0] - SUN[0] * (p[1] - Y0) / SUN[1], Y0, p[2] - SUN[2] * (p[1] - Y0) / SUN[1]]); raster(pr(t.a), pr(t.b), pr(t.c), MW, MH, k => { sh[k] = 1; }); }
    if (!t.noAO) { const pr = p => toM([p[0], Y0, p[2]]); raster(pr(t.a), pr(t.b), pr(t.c), MW, MH, k => { ao[k] = 1; }); }
  }
  blur(sh, MW, MH, Math.max(1, Math.round(1.6 * KM)));
  const ao2 = Float32Array.from(ao); blur(ao, MW, MH, Math.round(9 * KM)); blur(ao2, MW, MH, Math.round(26 * KM));
  console.log('masks', Date.now() - t0, 'ms');

  const col = new Float32Array(W * H * 3);
  // ground: world (x,z) is affine in pixel coords
  const g00 = cam.unprojectGround(0.5 / K, 0.5 / K, Y0, LW, LH), g10 = cam.unprojectGround(1.5 / K, 0.5 / K, Y0, LW, LH), g01 = cam.unprojectGround(0.5 / K, 1.5 / K, Y0, LW, LH);
  const dxx = g10[0] - g00[0], dzx = g10[1] - g00[1], dxy = g01[0] - g00[0], dzy = g01[1] - g00[1];
  for (let iy = 0; iy < H; iy++) {
    const my = Math.min(MH - 1, Math.floor(iy / SS));
    for (let ix = 0; ix < W; ix++) {
      const x = g00[0] + ix * dxx + iy * dxy, z = g00[1] + ix * dzx + iy * dzy, zone = ground(x, z), k = (iy * W + ix) * 3, mk = my * MW + Math.min(MW - 1, Math.floor(ix / SS));
      let r = gcol[0], g = gcol[1], b = gcol[2];
      const a = clamp(ao[mk] * 0.75 + ao2[mk] * 0.55, 0, 1);
      if (zone === 1) { const s = sh[mk]; r *= 1 - 0.40 * s; g *= 1 - 0.37 * s; b *= 1 - 0.26 * s; const a1 = a * 0.22 * (1 - s); r *= 1 - a1; g *= 1 - a1; b *= 1 - a1 * 0.8; }
      else { const a1 = a * 0.62; r *= 1 - a1; g *= 1 - a1; b *= 1 - a1 * 0.92; }
      col[k] = r; col[k + 1] = g; col[k + 2] = b;
    }
  }
  console.log('ground', Date.now() - t0, 'ms');

  // props (z-buffered, flat shaded)
  const zb = new Float32Array(W * H).fill(1e9);
  for (const t of tris) {
    if (t.noDraw || dot(t.n, cam.F) > -1e-4) continue;
    const pa = toPx(t.a), pb = toPx(t.b), pc = toPx(t.c);
    let sr, sg, sb;
    if (t.emis) { sr = sg = sb = 1; }
    else if (t.zone === 'out') { const d = Math.max(0, dot(t.n, SUN)), v = 0.60 + 0.07 * t.n[1] + 0.52 * d, cool = d > 0 ? 0 : 1; sr = v * (1 - 0.06 * cool); sg = v * (1 - 0.03 * cool); sb = v * (1 + 0.07 * cool); }
    else { const d = Math.max(0, dot(t.n, LIN)), hl = clamp(hallLight((t.a[0] + t.b[0] + t.c[0]) / 3, (t.a[2] + t.b[2] + t.c[2]) / 3), 0.55, 1.25), v = (0.56 + 0.44 * d) * hl; sr = v; sg = v * 0.985; sb = v * 0.96; }
    const c = t.col, tex = t.tex, ya = t.a[1], yb = t.b[1], yc = t.c[1], base = t.base, grad = !t.emis;
    raster(pa, pb, pc, W, H, (k, w0, w1, w2) => {
      const z = w0 * pa[2] + w1 * pb[2] + w2 * pc[2]; if (z >= zb[k]) return; zb[k] = z;
      let r = c[0], g = c[1], b = c[2];
      if (tex) { const q = tex(c, w0 * t.a[0] + w1 * t.b[0] + w2 * t.c[0], w0 * ya + w1 * yb + w2 * yc, w0 * t.a[2] + w1 * t.b[2] + w2 * t.c[2]); r = q[0]; g = q[1]; b = q[2]; }
      let s = 1; if (grad) { const y = w0 * ya + w1 * yb + w2 * yc; s = 0.80 + 0.20 * smooth(0, 0.7, y - base); }
      const j = k * 3; col[j] = r * sr * s; col[j + 1] = g * sg * s; col[j + 2] = b * sb * s;
    });
  }
  console.log('props', tris.length, 'tris', Date.now() - t0, 'ms');

  // warm glow around the wall lanterns, then a soft vignette towards the frame corners
  for (const p of lanterns) { const c0 = toPx(p), rad = 95 * K, r2max = rad * rad;
    for (let y = Math.max(0, Math.floor(c0[1] - rad)); y < Math.min(H, c0[1] + rad); y++) for (let x = Math.max(0, Math.floor(c0[0] - rad)); x < Math.min(W, c0[0] + rad); x++) { const d2 = (x - c0[0]) * (x - c0[0]) + (y - c0[1]) * (y - c0[1]); if (d2 > r2max) continue; const g = Math.exp(-d2 / (r2max * 0.16)) * 0.20, k = (y * W + x) * 3; col[k] += g; col[k + 1] += g * 0.62; col[k + 2] += g * 0.25; } }
  for (let y = 0; y < H; y++) { const vy = (y / H - 0.5) * 2; for (let x = 0; x < W; x++) { const vx = (x / W - 0.5) * 2 * (LW / 1920), v = 1 - 0.16 * smooth(0.75, 1.5, Math.hypot(vx, vy)), k = (y * W + x) * 3; col[k] *= v; col[k + 1] *= v; col[k + 2] *= v; } }
  // resolve (box downsample), tiny grain, write
  const OW = MW, OH = MH, out = new Uint8Array(OW * OH * 4), inv = 1 / (SS * SS);
  for (let y = 0; y < OH; y++) for (let x = 0; x < OW; x++) {
    let r = 0, g = 0, b = 0; for (let sy = 0; sy < SS; sy++) for (let sx = 0; sx < SS; sx++) { const k = ((y * SS + sy) * W + x * SS + sx) * 3; r += col[k]; g += col[k + 1]; b += col[k + 2]; }
    const n = (hash2(x, y) - 0.5) * 0.012, o = (y * OW + x) * 4;
    out[o] = clamp(Math.round((r * inv + n) * 255), 0, 255); out[o + 1] = clamp(Math.round((g * inv + n) * 255), 0, 255); out[o + 2] = clamp(Math.round((b * inv + n) * 255), 0, 255); out[o + 3] = 255;
  }
  writePng(OUTFILE, OW, OH, out);
  console.log('wrote', OUTFILE, OW + 'x' + OH, Date.now() - t0, 'ms');
}
main();
