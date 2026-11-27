// Lobby camera = LobbyCamera in Assets/Scenes/Lobby.unity (orthographic). Keep these three values equal to the scene.
const q = { x: 0.32175013, y: -0.35177895, z: 0.13019414, w: 0.8693549 };   // m_LocalRotation
const P = [15.345977, 22.217253, -15.415882];                                 // m_LocalPosition
const ORTHO = 7.9192;                                                         // m_Lens.OrthographicSize
const PPU = 540 / ORTHO;                                                      // logical px per world unit at 1080p
function rot(v) {
  const { x, y, z, w } = q; const [vx, vy, vz] = v;
  const tx = 2 * (y * vz - z * vy), ty = 2 * (z * vx - x * vz), tz = 2 * (x * vy - y * vx);
  return [vx + w * tx + (y * tz - z * ty), vy + w * ty + (z * tx - x * tz), vz + w * tz + (x * ty - y * tx)];
}
const R = rot([1, 0, 0]), U = rot([0, 1, 0]), F = rot([0, 0, 1]);
// project to "logical" pixels of a frame W x 1080 whose centre column is W/2 (16:9 game view = centre 1920)
function project(p, W = 1920, H = 1080) {
  const d0 = p[0] - P[0], d1 = p[1] - P[1], d2 = p[2] - P[2];
  return [W / 2 + PPU * (d0 * R[0] + d1 * R[1] + d2 * R[2]), H / 2 - PPU * (d0 * U[0] + d1 * U[1] + d2 * U[2]), d0 * F[0] + d1 * F[1] + d2 * F[2]];
}
// inverse: logical pixel -> world point on plane y = y0
function unprojectGround(sx, sy, y0, W = 1920, H = 1080) {
  const a = (sx - W / 2) / PPU, b = (H / 2 - sy) / PPU, dy = y0 - P[1];
  const ra = a - R[1] * dy, rb = b - U[1] * dy, det = R[0] * U[2] - R[2] * U[0];
  const dx = (ra * U[2] - R[2] * rb) / det, dz = (R[0] * rb - ra * U[0]) / det;
  return [P[0] + dx, P[2] + dz];
}
module.exports = { project, unprojectGround, R, U, F, P, PPU, ORTHO };
