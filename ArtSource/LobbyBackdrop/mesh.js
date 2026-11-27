const { parse } = require('./fbx.js');
function loadRoom() {
  const { root } = parse(require('path').resolve(__dirname, '../../Assets/ProjectL/Resources/Map/Lobby.fbx'));
  const geo = root.find(n => n.name === 'Objects').children.find(n => n.name === 'Geometry');
  const V = geo.children.find(n => n.name === 'Vertices').props[0];
  const I = geo.children.find(n => n.name === 'PolygonVertexIndex').props[0];
  const S = 0.015; const verts = [];
  for (let i = 0; i < V.length; i += 3) verts.push([-V[i] * S, V[i + 1] * S, V[i + 2] * S]);
  const polys = []; let poly = [];
  for (const raw of I) { if (raw < 0) { poly.push(~raw); polys.push(poly); poly = []; } else poly.push(raw); }
  const tris = []; for (const p of polys) for (let k = 1; k + 1 < p.length; k++) tris.push([p[0], p[k], p[k + 1]]);
  return { verts, polys, tris };
}
module.exports = { loadRoom };
if (require.main === module) {
  const { verts, polys } = loadRoom();
  const out = [];
  for (const p of polys) {
    const a = verts[p[0]], b = verts[p[1]], c = verts[p[2]];
    const e1 = [b[0] - a[0], b[1] - a[1], b[2] - a[2]], e2 = [c[0] - a[0], c[1] - a[1], c[2] - a[2]];
    const n = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]]; const l = Math.hypot(...n) || 1;
    let mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9]; for (const i of p) for (let k = 0; k < 3; k++) { mn[k] = Math.min(mn[k], verts[i][k]); mx[k] = Math.max(mx[k], verts[i][k]); }
    out.push({ n: n.map(x => x / l), mn, mx, size: [mx[0] - mn[0], mx[1] - mn[1], mx[2] - mn[2]] });
  }
  const f = v => v.map(x => x.toFixed(2)).join(',');
  console.log('== big horizontal faces (area>20)');
  for (const o of out) if (Math.abs(o.n[1]) > 0.9 && o.size[0] * o.size[2] > 20) console.log(' ny', o.n[1].toFixed(1), 'y', o.mn[1].toFixed(2), 'x', o.mn[0].toFixed(2), o.mx[0].toFixed(2), 'z', o.mn[2].toFixed(2), o.mx[2].toFixed(2));
  console.log('== big vertical faces (len>6, height>1.5)');
  for (const o of out) if (Math.abs(o.n[1]) < 0.1 && Math.max(o.size[0], o.size[2]) > 6 && o.size[1] > 1.5) console.log(' n', f(o.n), 'min', f(o.mn), 'max', f(o.mx));
  // +z wall occupancy: which x are covered by geometry at heights 1..3.5 near z>9.8
  const occ = (pred) => { const cells = new Array(84).fill(0); for (const o of out) if (pred(o)) for (let x = Math.floor((o.mn[0] + 10.5) * 4); x <= Math.floor((o.mx[0] + 10.5) * 4); x++) if (x >= 0 && x < 84) cells[x] = 1; return cells.map(c => c ? '#' : '.').join(''); };
  console.log('+z wall x-occupancy y in [1.6,3.2] (x from -10.5, 0.25 step):\n' + occ(o => o.mn[2] > 9.8 && o.mx[1] > 1.6 && o.mn[1] < 3.2 && o.size[0] < 6));
  console.log('+z wall, thin tall faces spanning: ');
  for (const o of out) if (o.mn[2] > 9.8 && Math.abs(o.n[2]) > 0.9 && o.size[0] > 1.2 && o.size[1] > 1.2) console.log('  x', o.mn[0].toFixed(2), o.mx[0].toFixed(2), 'y', o.mn[1].toFixed(2), o.mx[1].toFixed(2), 'z', o.mn[2].toFixed(2));
  console.log('-x wall faces:');
  for (const o of out) if (o.mx[0] < -8.8 && Math.abs(o.n[0]) > 0.9 && o.size[2] > 1.2 && o.size[1] > 1.2) console.log('  z', o.mn[2].toFixed(2), o.mx[2].toFixed(2), 'y', o.mn[1].toFixed(2), o.mx[1].toFixed(2), 'x', o.mn[0].toFixed(2));
  console.log('front fences (z<-10.5 or x>9.3), tall faces:');
  for (const o of out) if ((o.mx[2] < -10.3 || o.mn[0] > 9.2) && Math.abs(o.n[1]) < 0.1 && Math.max(o.size[0], o.size[2]) > 3) console.log('  min', f(o.mn), 'max', f(o.mx), 'n', f(o.n));
}
