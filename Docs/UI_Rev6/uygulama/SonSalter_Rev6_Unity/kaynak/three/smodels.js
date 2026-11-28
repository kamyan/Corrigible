// Baskın · ek modeller (çelik tahta için, kare birimi): dron, havan, taşıyıcı makine, kopya dolabı, vana, ikmal kasası,
// anten direği, saha rölesi, palet yığını, taşınan yük.
import * as THREE from 'three';
import { painted } from './mmat.js';
import { M, RB, put, paint, drone, mortar, locker as lockerMachine } from './rmodels.js';
import { cnv, tex } from './rtex.js';

const red = () => paint(0x4a1712, { metalness: 0.3 });
const glow = () => M({ color: 0x6a120c, emissive: 0xff2a18, emissiveIntensity: 1.4 });
function base(g, r = 0.37, dim = false) { put(g, new THREE.CylinderGeometry(r, r + 0.03, 0.06, 48), red(), [0, 0.03, 0]); put(g, new THREE.TorusGeometry(r + 0.005, 0.02, 10, 64), dim ? M({ color: 0x4a1410, roughness: 0.6 }) : glow(), [0, 0.06, 0], [Math.PI / 2, 0, 0], null, { cast: false }); }
function rod(g, a, b, r, mat) { const A = new THREE.Vector3(...a), B = new THREE.Vector3(...b); const L = A.distanceTo(B); const m = put(g, new THREE.CylinderGeometry(r, r, L, 10), mat, [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2]); m.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), B.clone().sub(A).normalize()); return m; }

export function dronePiece(o = {}) { const g = new THREE.Group(); base(g, 0.34, o.dim); put(g, new THREE.CylinderGeometry(0.022, 0.03, 0.44, 12), paint(0x34373a, { metalness: 0.6 }), [0, 0.28, 0]);
  const d = drone({ hover: 0.74, size: 0.98 }); g.add(d); return g; }
export function mortarPiece(o = {}) { const g = new THREE.Group(); base(g, 0.38, o.dim); const m = mortar(); m.scale.multiplyScalar(0.86); m.position.y = 0.06; g.add(m); return g; }
export function liftPiece(o = {}) { const g = new THREE.Group(); base(g, 0.38, o.dim); const m = lockerMachine(); m.scale.multiplyScalar(0.92); m.position.y = 0.06; g.add(m); return g; }

// kopya dolabı: kırmızı çelik dolap makine, üstte beyaz kopya simgesi (uyurken sönük göz)
export function copyCabinet() { const g = new THREE.Group(); const body = painted('copy', '#8a1c15', { seams: true, ins: 0.06, wear: 0.35, grime: 0.4, chip: '#3a2724', metal: 0.35, rough: 0.48 }), dk = paint(0x2e0b09, { metalness: 0.4 });
  put(g, RB(0.9, 0.06, 0.9, 0.01), dk, [0, 0.03, 0]); put(g, RB(0.84, 0.84, 0.84, 0.035), body, [0, 0.48, 0]);
  for (const s of [-1, 1]) put(g, RB(0.86, 0.035, 0.86, 0.01), dk, [0, 0.48 + s * 0.3, 0]);
  const c = cnv(256, 256), x = c.getContext('2d'); x.fillStyle = '#8a1c15'; x.fillRect(0, 0, 256, 256); x.strokeStyle = '#f3efe6'; x.lineWidth = 16; x.strokeRect(62, 62, 96, 96); x.fillStyle = '#f3efe6'; x.fillRect(98, 98, 96, 96); x.strokeStyle = '#8a1c15'; x.lineWidth = 8; x.strokeRect(98, 98, 96, 96);
  put(g, new THREE.PlaneGeometry(0.7, 0.7), M({ map: tex(c), roughness: 0.5 }), [0, 0.902, 0], [-Math.PI / 2, 0, 0], null, { cast: false });
  put(g, RB(0.46, 0.2, 0.02, 0.01), dk, [0, 0.62, 0.425]); put(g, RB(0.2, 0.03, 0.01, 0.004), M({ color: 0x3a0806, emissive: 0x7a1a12, emissiveIntensity: 0.8 }), [0, 0.62, 0.437], [0, 0, 0], null, { cast: false });
  return g; }

export function valve() { const g = new THREE.Group(); const pipe = painted('valvePipe', '#3d4a3a', { wear: 0.4, grime: 0.5, metal: 0.5, rough: 0.5 }), st = paint(0x7d858a, { metalness: 0.8, roughness: 0.35 }), wh = paint(0xd9a520, { metalness: 0.4, roughness: 0.4 });
  put(g, new THREE.CylinderGeometry(0.2, 0.22, 0.06, 28), st, [0, 0.03, 0]); put(g, new THREE.CylinderGeometry(0.11, 0.11, 0.6, 24), pipe, [0, 0.36, 0]);
  put(g, RB(0.32, 0.24, 0.32, 0.04), pipe, [0, 0.72, 0]); for (const y of [0.58, 0.86]) put(g, new THREE.CylinderGeometry(0.16, 0.16, 0.04, 24), st, [0, y, 0]);
  put(g, new THREE.CylinderGeometry(0.09, 0.09, 0.46, 20), pipe, [0.36, 0.72, 0], [0, 0, Math.PI / 2]); put(g, new THREE.CylinderGeometry(0.14, 0.14, 0.05, 20), st, [0.6, 0.72, 0], [0, 0, Math.PI / 2]);
  put(g, new THREE.CylinderGeometry(0.025, 0.025, 0.24, 10), st, [0, 0.98, 0]); put(g, new THREE.TorusGeometry(0.22, 0.028, 10, 44), wh, [0, 1.1, 0], [Math.PI / 2, 0, 0]);
  for (let i = 0; i < 3; i++) put(g, new THREE.BoxGeometry(0.44, 0.022, 0.03), wh, [0, 1.1, 0], [0, (i * Math.PI) / 3, 0]);
  put(g, new THREE.CylinderGeometry(0.05, 0.05, 0.05, 16), wh, [0, 1.1, 0]); return g; }

function stencil(text, w = 256, h = 96, bg = '#4d5a2e', fg = '#e9e4d0') { const c = cnv(w, h), x = c.getContext('2d'); x.fillStyle = bg; x.fillRect(0, 0, w, h); x.fillStyle = fg; x.font = '800 54px "Big Shoulders Stencil Display"'; x.textAlign = 'center'; x.textBaseline = 'middle'; x.fillText(text, w / 2, h / 2 + 2); return tex(c); }
export function supplyCrate({ open = false } = {}) { const g = new THREE.Group(); const ol = painted('crate', '#4d5a2e', { seams: true, ins: 0.05, rivets: true, wear: 0.5, grime: 0.5, metal: 0.15, rough: 0.6 }), dk = painted('crateDk', '#2b3219', { wear: 0.4, grime: 0.4, metal: 0.2 }), st = paint(0x8a8f86, { metalness: 0.8, roughness: 0.35 });
  put(g, RB(0.82, 0.46, 0.64, 0.03), ol, [0, 0.25, 0]); put(g, RB(0.86, 0.05, 0.68, 0.01), dk, [0, 0.025, 0]);
  for (const sx of [-1, 1]) { put(g, RB(0.05, 0.42, 0.68, 0.012), dk, [sx * 0.3, 0.25, 0]); put(g, RB(0.04, 0.05, 0.16, 0.01), st, [sx * 0.425, 0.36, 0]); }
  put(g, new THREE.PlaneGeometry(0.4, 0.15), M({ map: stencil('İKMAL'), roughness: 0.6 }), [0, 0.28, 0.321], [0, 0, 0], null, { cast: false });
  if (!open) { put(g, RB(0.86, 0.08, 0.68, 0.03), ol, [0, 0.52, 0]); for (const sx of [-1, 1]) put(g, RB(0.06, 0.05, 0.06, 0.01), st, [sx * 0.2, 0.5, 0.345]); }
  else { put(g, RB(0.86, 0.06, 0.68, 0.03), ol, [0, 0.43, -0.52], [-1.15, 0, 0]); put(g, RB(0.74, 0.02, 0.56, 0.01), dk, [0, 0.47, 0]);
    put(g, RB(0.26, 0.12, 0.2, 0.02), paint(0x9c7a45, { metalness: 0.1 }), [-0.18, 0.54, 0.05]); put(g, new THREE.CylinderGeometry(0.07, 0.07, 0.26, 16), st, [0.16, 0.55, 0.02], [Math.PI / 2, 0, 0]); put(g, RB(0.16, 0.1, 0.14, 0.02), paint(0x2a66b0, { metalness: 0.2 }), [0.02, 0.53, -0.16]); }
  return g; }

export function antennaMast() { const g = new THREE.Group(); const st = paint(0x3a3f43, { metalness: 0.75, roughness: 0.35 }), lt = paint(0x8a9296, { metalness: 0.85, roughness: 0.3 });
  for (let i = 0; i < 3; i++) { const a = (i * 2 * Math.PI) / 3 + 0.4; rod(g, [Math.cos(a) * 0.36, 0, Math.sin(a) * 0.36], [0, 0.62, 0], 0.018, st); }
  put(g, new THREE.CylinderGeometry(0.022, 0.032, 1.5, 12), st, [0, 0.75, 0]); for (const [y, w, r] of [[1.32, 0.5, 0], [1.18, 0.38, Math.PI / 2], [1.04, 0.28, 0]]) put(g, new THREE.BoxGeometry(w, 0.018, 0.018), lt, [0, y, 0], [0, r, 0]);
  put(g, new THREE.SphereGeometry(0.035, 14, 10), M({ color: 0x3a0806, emissive: 0xff8a2a, emissiveIntensity: 2.2 }), [0, 1.52, 0], [0, 0, 0], null, { cast: false });
  put(g, new THREE.CylinderGeometry(0.13, 0.13, 0.11, 22), paint(0xa8321e, { metalness: 0.2 }), [0.3, 0.13, 0.22], [Math.PI / 2, 0, 0.4]); put(g, new THREE.CylinderGeometry(0.06, 0.06, 0.13, 16), st, [0.3, 0.13, 0.22], [Math.PI / 2, 0, 0.4]);
  return g; }

// saha rölesi: 2×2 kare, zeytin yeşili sandık, iki anten, amber lamba, telsiz paneli
export function fieldRelay() { const g = new THREE.Group(); const ol = painted('relay', '#4b5a2c', { seams: true, ins: 0.05, wear: 0.45, grime: 0.5, metal: 0.2, rough: 0.55 }), dk = painted('relayDk', '#20261a', { wear: 0.35, metal: 0.3 }), st = paint(0x7d858a, { metalness: 0.8, roughness: 0.35 });
  put(g, RB(1.72, 0.12, 1.6, 0.02), paint(0x6a5236, { metalness: 0.05, roughness: 0.8 }), [0, 0.06, 0]); put(g, RB(1.5, 0.64, 1.3, 0.05), ol, [0, 0.44, 0]);
  for (const sx of [-1, 1]) put(g, RB(0.06, 0.6, 1.34, 0.015), dk, [sx * 0.62, 0.44, 0]);
  put(g, RB(0.74, 0.3, 0.03, 0.01), dk, [0.12, 0.48, 0.66]); for (let i = 0; i < 3; i++) put(g, new THREE.CylinderGeometry(0.035, 0.035, 0.03, 16), st, [-0.08 + i * 0.16, 0.5, 0.685], [Math.PI / 2, 0, 0]);
  put(g, new THREE.BoxGeometry(0.24, 0.16, 0.006), M({ color: 0xece7da, roughness: 0.8 }), [-0.42, 0.5, 0.655]);
  put(g, new THREE.CylinderGeometry(0.012, 0.02, 1.5, 8), st, [-0.5, 1.5, -0.42]); put(g, new THREE.CylinderGeometry(0.012, 0.02, 1.2, 8), st, [0.52, 1.35, -0.48]);
  put(g, new THREE.CylinderGeometry(0.07, 0.07, 0.13, 18), M({ color: 0x6a4210, emissive: 0xffb02e, emissiveIntensity: 2.4 }), [0.55, 0.83, 0.38]);
  return g; }

export function palletStack(w = 1, d = 1) { const g = new THREE.Group(); const pal = paint(0x8a6a44, { metalness: 0.05, roughness: 0.8 }), box = M({ color: 0xbfae8a, roughness: 0.85 }), band = M({ color: 0x2b2f31, roughness: 0.6 });
  put(g, RB(w * 0.94, 0.1, d * 0.94, 0.01), pal, [0, 0.05, 0]); const nx = Math.max(1, Math.round(w * 2)), nz = Math.max(1, Math.round(d * 2)), bw = (w * 0.9) / nx, bd = (d * 0.9) / nz;
  for (let i = 0; i < nx; i++) for (let j = 0; j < nz; j++) for (let l = 0; l < 2; l++) put(g, RB(bw * 0.95, 0.24, bd * 0.95, 0.015), box, [-w * 0.45 + bw * (i + 0.5), 0.22 + l * 0.245, -d * 0.45 + bd * (j + 0.5)]);
  for (const s of [-0.22, 0.22]) put(g, new THREE.BoxGeometry(w * 0.92, 0.012, 0.03), band, [0, 0.59, s * d]); return g; }

// taşınan yük: piyonun yanında küçük ikmal sandığı
export function carriedLoad() { const g = new THREE.Group(); put(g, RB(0.24, 0.16, 0.18, 0.02), painted('crate', '#4d5a2e', { seams: true, ins: 0.05, rivets: true, wear: 0.5, grime: 0.5, metal: 0.15, rough: 0.6 }), [0, 0.08, 0]); put(g, RB(0.25, 0.02, 0.19, 0.005), painted('crateDk', '#2b3219', { wear: 0.4, grime: 0.4, metal: 0.2 }), [0, 0.16, 0]); put(g, RB(0.1, 0.012, 0.02, 0.004), paint(0x8a8f86, { metalness: 0.8 }), [0, 0.175, 0]); return g; }
