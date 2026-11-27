// Minimal binary FBX reader (v7.x). Usage: node fbx.js <file> -> prints structure summary
const fs = require('fs'), zlib = require('zlib');
function parse(file) {
  const b = fs.readFileSync(file);
  const ver = b.readUInt32LE(23);
  const big = ver >= 7500;
  let pos = 27;
  function readNode() {
    let end, np, pl;
    if (big) { end = Number(b.readBigUInt64LE(pos)); np = Number(b.readBigUInt64LE(pos + 8)); pl = Number(b.readBigUInt64LE(pos + 16)); pos += 24; }
    else { end = b.readUInt32LE(pos); np = b.readUInt32LE(pos + 4); pl = b.readUInt32LE(pos + 8); pos += 12; }
    const nl = b.readUInt8(pos); pos += 1;
    if (end === 0) return null;
    const name = b.toString('latin1', pos, pos + nl); pos += nl;
    const props = [];
    for (let i = 0; i < np; i++) props.push(readProp());
    const children = [];
    while (pos < end) { const c = readNode(); if (c) children.push(c); }
    pos = end;
    return { name, props, children };
  }
  function readArr(elem, fn) {
    const n = b.readUInt32LE(pos), enc = b.readUInt32LE(pos + 4), cl = b.readUInt32LE(pos + 8); pos += 12;
    let d = b.subarray(pos, pos + cl); pos += cl;
    if (enc === 1) d = zlib.inflateSync(d);
    const out = new Array(n);
    for (let i = 0; i < n; i++) out[i] = fn(d, i * elem);
    return out;
  }
  function readProp() {
    const t = String.fromCharCode(b[pos]); pos += 1;
    switch (t) {
      case 'Y': { const v = b.readInt16LE(pos); pos += 2; return v; }
      case 'C': { const v = b[pos]; pos += 1; return v; }
      case 'I': { const v = b.readInt32LE(pos); pos += 4; return v; }
      case 'F': { const v = b.readFloatLE(pos); pos += 4; return v; }
      case 'D': { const v = b.readDoubleLE(pos); pos += 8; return v; }
      case 'L': { const v = b.readBigInt64LE(pos); pos += 8; return v.toString(); }
      case 'f': return readArr(4, (d, o) => d.readFloatLE(o));
      case 'd': return readArr(8, (d, o) => d.readDoubleLE(o));
      case 'l': return readArr(8, (d, o) => d.readBigInt64LE(o).toString());
      case 'i': return readArr(4, (d, o) => d.readInt32LE(o));
      case 'b': return readArr(1, (d, o) => d[o]);
      case 'S': { const n = b.readUInt32LE(pos); pos += 4; const v = b.toString('utf8', pos, pos + n); pos += n; return v; }
      case 'R': { const n = b.readUInt32LE(pos); pos += 4; const v = b.subarray(pos, pos + n); pos += n; return v; }
      default: throw new Error('unknown prop type ' + t + ' at ' + pos);
    }
  }
  const root = [];
  while (pos < b.length - 200) { const n = readNode(); if (!n) break; root.push(n); }
  return { ver, root };
}
module.exports = { parse };
if (require.main === module) {
  const { ver, root } = parse(process.argv[2]);
  console.log('version', ver, root.map(n => n.name).join(','));
  const find = (arr, name) => arr.filter(n => n.name === name);
  const gs = find(root, 'GlobalSettings')[0];
  if (gs) for (const p of find(gs.children, 'Properties70')[0].children) console.log('  GS', p.props[0], p.props.slice(4).join(' '));
  const objs = find(root, 'Objects')[0];
  for (const o of objs.children) {
    if (o.name === 'Model') {
      const p70 = find(o.children, 'Properties70')[0];
      const tr = {};
      if (p70) for (const p of p70.children) if (/Lcl|PreRotation|PostRotation|Geometric|RotationOrder|RotationPivot|ScalingPivot|RotationOffset/.test(p.props[0])) tr[p.props[0]] = p.props.slice(4).map(v => +(+v).toFixed(4));
      console.log('Model', o.props[0], JSON.stringify(o.props[1].replace(/\u0000\u0001/g, '::')), o.props[2], JSON.stringify(tr));
    } else if (o.name === 'Geometry') {
      const v = find(o.children, 'Vertices')[0].props[0];
      const idx = find(o.children, 'PolygonVertexIndex')[0].props[0];
      let mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9];
      for (let i = 0; i < v.length; i += 3) for (let k = 0; k < 3; k++) { mn[k] = Math.min(mn[k], v[i + k]); mx[k] = Math.max(mx[k], v[i + k]); }
      console.log('Geometry', o.props[0], JSON.stringify(o.props[1].replace(/\u0000\u0001/g, '::')), 'verts', v.length / 3, 'idx', idx.length, 'min', mn.map(x => x.toFixed(3)), 'max', mx.map(x => x.toFixed(3)));
    } else if (o.name === 'Material') console.log('Material', o.props[0], JSON.stringify(o.props[1].replace(/\u0000\u0001/g, '::')));
  }
  const con = find(root, 'Connections')[0];
  for (const c of con.children) console.log('C', c.props.join(' '));
}
