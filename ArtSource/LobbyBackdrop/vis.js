// Which ground (y0) world coords are visible (not covered by the room) in each screen corner, 16:9 frame
const { loadRoom } = require('./mesh.js'); const cam = require('./cam.js');
const W = 1920, H = 1080, y0 = -0.68; const { verts, tris } = loadRoom();
const m = new Uint8Array(W * H); const pv = verts.map(v => cam.project(v, W, H));
for (const t of tris) { const pa = pv[t[0]], pb = pv[t[1]], pc = pv[t[2]];
  const minx = Math.max(0, Math.floor(Math.min(pa[0], pb[0], pc[0]))), maxx = Math.min(W - 1, Math.ceil(Math.max(pa[0], pb[0], pc[0])));
  const miny = Math.max(0, Math.floor(Math.min(pa[1], pb[1], pc[1]))), maxy = Math.min(H - 1, Math.ceil(Math.max(pa[1], pb[1], pc[1])));
  const den = (pb[1] - pc[1]) * (pa[0] - pc[0]) + (pc[0] - pb[0]) * (pa[1] - pc[1]); if (Math.abs(den) < 1e-9) continue;
  for (let y = miny; y <= maxy; y++) for (let x = minx; x <= maxx; x++) { const w0 = ((pb[1] - pc[1]) * (x + .5 - pc[0]) + (pc[0] - pb[0]) * (y + .5 - pc[1])) / den, w1 = ((pc[1] - pa[1]) * (x + .5 - pc[0]) + (pa[0] - pc[0]) * (y + .5 - pc[1])) / den; if (w0 < 0 || w1 < 0 || 1 - w0 - w1 < 0) continue; m[y * W + x] = 1; } }
const regs = { TL: [0, 960, 0, 540], TR: [960, 1920, 0, 540], BL: [0, 960, 540, 1080], BR: [960, 1920, 540, 1080] };
for (const [name, [xa, xb, ya, yb]] of Object.entries(regs)) {
  let n = 0, mn = [1e9, 1e9], mx = [-1e9, -1e9];
  for (let y = ya; y < yb; y++) for (let x = xa; x < xb; x++) if (!m[y * W + x]) { n++; const g = cam.unprojectGround(x + .5, y + .5, y0); mn[0] = Math.min(mn[0], g[0]); mn[1] = Math.min(mn[1], g[1]); mx[0] = Math.max(mx[0], g[0]); mx[1] = Math.max(mx[1], g[1]); }
  console.log(name, 'visible px', n, 'x', mn[0].toFixed(1), mx[0].toFixed(1), 'z', mn[1].toFixed(1), mx[1].toFixed(1));
}
const pts = { 'TL corner(0,0)': [0, 0], 'TL(0,250)': [0, 250], 'TL(0,430)': [0, 430], 'TL(300,0)': [300, 0], 'TL(300,200)': [300, 200], 'TL(600,0)': [600, 0], 'TL(150,150)': [150, 150],
  'TR(1300,0)': [1300, 0], 'TR(1500,0)': [1500, 0], 'TR(1700,0)': [1700, 0], 'TR corner(1920,0)': [1920, 0], 'TR(1920,150)': [1920, 150], 'TR(1920,330)': [1920, 330], 'TR(1750,150)': [1750, 150], 'TR(1600,80)': [1600, 80],
  'BR(1920,760)': [1920, 760], 'BR(1920,900)': [1920, 900], 'BR corner': [1920, 1080], 'BR(1700,1080)': [1700, 1080], 'BR(1450,1080)': [1450, 1080], 'BR(1750,950)': [1750, 950],
  'BL(0,900)': [0, 900], 'BL corner': [0, 1080], 'BL(300,1080)': [300, 1080], 'BL(100,1020)': [100, 1020] };
for (const [k, [x, y]] of Object.entries(pts)) { const g = cam.unprojectGround(x, y, y0); console.log(' ', k.padEnd(20), '-> x', g[0].toFixed(2).padStart(7), ' z', g[1].toFixed(2).padStart(7), m[Math.min(H - 1, y) * W + Math.min(W - 1, x)] ? '(room)' : ''); }
// gate opening: find visible px inside region x 1250..1560, y 60..330 that are surrounded (below wall top). print bbox of visible pixels with room pixels above them
let gb = [1e9, 1e9, -1e9, -1e9], gw = [1e9, 1e9, -1e9, -1e9];
for (let y = 60; y < 400; y++) for (let x = 1200; x < 1600; x++) if (!m[y * W + x]) { let above = false; for (let yy = y - 1; yy >= 0; yy--) if (m[yy * W + x]) { above = true; break; } if (above) { gb = [Math.min(gb[0], x), Math.min(gb[1], y), Math.max(gb[2], x), Math.max(gb[3], y)]; const g = cam.unprojectGround(x + .5, y + .5, y0); gw = [Math.min(gw[0], g[0]), Math.min(gw[1], g[1]), Math.max(gw[2], g[0]), Math.max(gw[3], g[1])]; } }
console.log('gate peek screen bbox', gb, 'ground x', gw[0].toFixed(1), gw[2].toFixed(1), 'z', gw[1].toFixed(1), gw[3].toFixed(1));
// 21:9 extents
for (const [k, [x, y]] of Object.entries({ 'wide TL(-320,0)': [-320, 0], 'wide BL(-320,1080)': [-320, 1080], 'wide TR(2240,0)': [2240, 0], 'wide BR(2240,1080)': [2240, 1080], 'wide L(-320,540)': [-320, 540], 'wide R(2240,540)': [2240, 540] })) { const g = cam.unprojectGround(x, y, y0); console.log(' ', k.padEnd(20), '-> x', g[0].toFixed(2), ' z', g[1].toFixed(2)); }
