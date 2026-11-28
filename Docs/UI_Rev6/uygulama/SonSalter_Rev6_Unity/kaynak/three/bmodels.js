// Mevcut baskın (R01/R02) için iyileştirilmiş tahta modelleri. Ölçü kare cinsinden (1 kare = 1), zemin y = 0.
// Her model ne olduğunu tek bakışta söylemeli: kepenk = kasa + rulo kutusu + lamel perde + alt kol;
// geçit = iki kare genişliğinde açık kepenk + yeşil lamba; duvar = çelik dolap sırası; sivil = beyaz sunucu + ⊕;
// soğutma = fanlı kondenser; pano = ayaklı sigorta panosu + şimşek; kanal = açık kablo kanalı + tehlike şeridi.
import * as THREE from 'three';
import { painted } from './mmat.js';
import { FontLoader } from 'three/addons/loaders/FontLoader.js';
import { TextGeometry } from 'three/addons/geometries/TextGeometry.js';
import { M, RB, put, paint, maint, dog } from './rmodels.js';
import { cnv, tex, rng, vnoise, fbm } from './rtex.js';

const dark = () => paint(0x23272a, { metalness: 0.4 });
export function hazardTex(rep = 8) { const c = cnv(64, 512), x = c.getContext('2d'); x.fillStyle = '#E0B021'; x.fillRect(0, 0, 64, 512); x.fillStyle = '#16130F'; for (let i = -2; i < 22; i++) { x.beginPath(); x.moveTo(0, i * 48); x.lineTo(64, i * 48 - 40); x.lineTo(64, i * 48 - 16); x.lineTo(0, i * 48 + 24); x.closePath(); x.fill(); } const t = tex(c); return t; }
function hazardBand(w, h) { const c = cnv(512, 64), x = c.getContext('2d'); x.fillStyle = '#E0B021'; x.fillRect(0, 0, 512, 64); x.fillStyle = '#16130F'; for (let i = -2; i < 24; i++) { x.beginPath(); x.moveTo(i * 40, 64); x.lineTo(i * 40 + 18, 64); x.lineTo(i * 40 + 42, 0); x.lineTo(i * 40 + 24, 0); x.closePath(); x.fill(); } return tex(c); }

// ---------- kepenk (yerel: perde x-y düzleminde, ön yüz +z) ----------
export function shutter({ w = 0.9, h = 1.2, open = 0.55, lamp = null, curtain = 0x9fa6a8, sign = null } = {}) {
  const g = new THREE.Group(); const post = M({ map: hazardTex(), roughness: 0.5, metalness: 0.2 }), rail = paint(0x2c3134), slat = paint(curtain, { metalness: 0.6, roughness: 0.4 }), slatD = paint(new THREE.Color(curtain).multiplyScalar(0.72).getHex(), { metalness: 0.6, roughness: 0.45 }), housing = paint(0x6f777b, { metalness: 0.6 });
  for (const s of [-1, 1]) { put(g, RB(0.11, h, 0.16, 0.012), post, [s * (w / 2 + 0.055), h / 2, 0]); put(g, new THREE.BoxGeometry(0.035, h, 0.07), rail, [s * (w / 2 - 0.012), h / 2, 0]); }
  put(g, RB(w + 0.3, 0.24, 0.28, 0.06, 3), housing, [0, h + 0.12, -0.01]); for (const s of [-1, 1]) put(g, new THREE.CylinderGeometry(0.11, 0.11, 0.03, 28), rail, [s * (w / 2 + 0.16), h + 0.11, -0.01], [0, 0, Math.PI / 2]);
  put(g, new THREE.BoxGeometry(w + 0.28, 0.025, 0.02), rail, [0, h + 0.005, 0.13]);
  const bottom = h * open; const n = Math.max(4, Math.round((h - bottom) / 0.07)); const sh = (h - bottom) / n;
  for (let i = 0; i < n; i++) { const y = h - (i + 0.5) * sh; put(g, RB(w - 0.02, sh - 0.012, 0.04, 0.016, 2), i % 2 ? slat : slatD, [0, y, 0]); }
  put(g, RB(w - 0.01, 0.065, 0.07, 0.016), paint(0x3a4044, { metalness: 0.5 }), [0, bottom - 0.032, 0]); put(g, new THREE.BoxGeometry(w - 0.02, 0.015, 0.075), M({ color: 0x111111, roughness: 0.8 }), [0, bottom - 0.07, 0]);
  { const hd = new THREE.Mesh(new THREE.TorusGeometry(0.06, 0.012, 8, 18, Math.PI), paint(0xc9cdcf, { metalness: 0.9, roughness: 0.25 })); hd.position.set(0, bottom - 0.045, 0.05); hd.rotation.set(Math.PI / 2, 0, Math.PI); hd.castShadow = true; g.add(hd); }
  put(g, new THREE.BoxGeometry(w + 0.24, 0.02, 0.34), paint(0x5b6164, { metalness: 0.7, roughness: 0.4 }), [0, 0.01, 0]);
  if (lamp) for (const s of [-1, 1]) { put(g, new THREE.CylinderGeometry(0.045, 0.05, 0.03, 18), rail, [s * (w / 2 + 0.055), h + 0.255, 0.07]); put(g, new THREE.SphereGeometry(0.042, 18, 12, 0, Math.PI * 2, 0, Math.PI / 2), M({ color: lamp, emissive: lamp, emissiveIntensity: 2.6, roughness: 0.3 }), [s * (w / 2 + 0.055), h + 0.27, 0.07], [0, 0, 0], null, { cast: false }); }
  if (sign) { const c = cnv(512, 128), x = c.getContext('2d'); x.fillStyle = sign.bg; x.fillRect(0, 0, 512, 128); x.strokeStyle = 'rgba(0,0,0,0.5)'; x.lineWidth = 6; x.strokeRect(6, 6, 500, 116); x.fillStyle = sign.fg; x.font = '800 78px "Big Shoulders Stencil Display"'; x.textAlign = 'center'; x.fillText(sign.text, 256, 96);
    put(g, new THREE.PlaneGeometry(Math.min(w * 0.8, 0.7), Math.min(w * 0.8, 0.7) / 4), M({ map: tex(c), roughness: 0.6 }), [0, h + 0.12, 0.131], [0, 0, 0], null, { cast: false }); }
  return g; }

// ---------- çelik dolap (duvar engeli), kapılar yerel +z ----------
let _vent = null; function ventTex() { if (_vent) return _vent; const c = cnv(256, 512), x = c.getContext('2d'); x.fillStyle = '#7c8890'; x.fillRect(0, 0, 256, 512); x.fillStyle = '#20272b'; for (let i = 0; i < 6; i++) x.fillRect(46, 36 + i * 22, 164, 9); x.fillStyle = '#d9dcd6'; x.fillRect(70, 200, 116, 54); x.strokeStyle = '#3a4146'; x.lineWidth = 4; x.strokeRect(70, 200, 116, 54); x.fillStyle = '#2c3237'; x.font = '700 30px "Libre Franklin"'; x.textAlign = 'center'; x.fillText('DEPO', 128, 238); for (let i = 0; i < 6; i++) x.fillRect(46, 420 + i * 12, 164, 5); _vent = tex(c); return _vent; }
export function locker({ color = 0x7c8890 } = {}) { const g = new THREE.Group(); const body = paint(color, { metalness: 0.45, roughness: 0.5 }), door = M({ map: ventTex(), color: 0xffffff, roughness: 0.5, metalness: 0.35 }), d = dark();
  put(g, RB(0.94, 0.06, 0.82, 0.01), d, [0, 0.03, 0]); put(g, RB(0.94, 0.94, 0.86, 0.025, 3), body, [0, 0.53, 0]); put(g, RB(0.96, 0.04, 0.88, 0.01), body, [0, 1.0, 0]);
  for (const s of [-1, 1]) { put(g, RB(0.44, 0.84, 0.02, 0.01), door, [s * 0.228, 0.52, 0.435]); put(g, RB(0.022, 0.16, 0.03, 0.008), paint(0xc4c9cb, { metalness: 0.9, roughness: 0.25 }), [s * 0.035, 0.56, 0.455]); }
  put(g, new THREE.BoxGeometry(0.008, 0.84, 0.03), d, [0, 0.52, 0.44]);
  return g; }

// ---------- kondenser (soğutma) ----------
export function condenser() { const g = new THREE.Group(); const body = painted('cond', '#c8c4b8', { seams: true, ins: 0.05, wear: 0.3, grime: 0.45, metal: 0.3, rough: 0.5 }), d = dark(), gr = paint(0x5d6265, { metalness: 0.6 });
  put(g, RB(0.9, 0.07, 0.9, 0.01), d, [0, 0.035, 0]); put(g, RB(0.86, 0.5, 0.86, 0.03, 3), body, [0, 0.32, 0]);
  for (let i = 0; i < 7; i++) { put(g, new THREE.BoxGeometry(0.7, 0.022, 0.03), gr, [0, 0.15 + i * 0.05, 0.43], [0.45, 0, 0]); put(g, new THREE.BoxGeometry(0.03, 0.022, 0.7), gr, [-0.43, 0.15 + i * 0.05, 0], [0, 0, -0.45]); }
  put(g, new THREE.CylinderGeometry(0.36, 0.36, 0.08, 48, 1, true), d, [0, 0.61, 0]); put(g, new THREE.CylinderGeometry(0.355, 0.355, 0.01, 48), M({ color: 0x0c0d0e, roughness: 0.9 }), [0, 0.58, 0]);
  for (let i = 0; i < 4; i++) put(g, RB(0.32, 0.01, 0.1, 0.004), gr, [Math.cos(i * 1.571 + 0.3) * 0.15, 0.6, Math.sin(i * 1.571 + 0.3) * 0.15], [0.35, -(i * 1.571 + 0.3), 0]);
  put(g, new THREE.CylinderGeometry(0.06, 0.06, 0.03, 20), d, [0, 0.61, 0]); for (const r of [0.14, 0.25, 0.35]) put(g, new THREE.TorusGeometry(r, 0.007, 6, 56), gr, [0, 0.655, 0], [Math.PI / 2, 0, 0]); for (let i = 0; i < 6; i++) put(g, new THREE.BoxGeometry(0.7, 0.008, 0.012), gr, [0, 0.655, 0], [0, i * Math.PI / 6, 0]);
  { const c = cnv(256, 160), x = c.getContext('2d'); x.fillStyle = '#e8e6df'; x.fillRect(0, 0, 256, 160); x.fillStyle = '#1d5c9a'; x.fillRect(0, 0, 256, 44); x.fillStyle = '#fff'; x.font = '700 30px "Libre Franklin"'; x.fillText('SOĞUTMA', 14, 32);
    x.strokeStyle = '#1d5c9a'; x.lineWidth = 7; x.lineCap = 'round'; const cx = 64, cy = 104; for (let i = 0; i < 3; i++) { const a = i * Math.PI / 3; x.beginPath(); x.moveTo(cx - Math.cos(a) * 38, cy - Math.sin(a) * 38); x.lineTo(cx + Math.cos(a) * 38, cy + Math.sin(a) * 38); x.stroke(); }
    x.fillStyle = '#222'; x.font = '600 24px "Libre Franklin"'; x.fillText('CH-1 · 18 kW', 116, 112); put(g, new THREE.PlaneGeometry(0.32, 0.2), M({ map: tex(c), roughness: 0.6 }), [0.2, 0.42, 0.432], [0, 0, 0], null, { cast: false }); }
  for (const sx of [0.22, 0.32]) put(g, new THREE.CylinderGeometry(0.035, 0.035, 0.28, 14), M({ color: 0x151515, roughness: 0.7 }), [sx, 0.14, -0.46]);
  return g; }

// ---------- sivil sunucu ----------
export function civilServer() { const g = new THREE.Group(); const body = painted('civil', '#e3e6e8', { seams: true, ins: 0.05, wear: 0.25, grime: 0.35, metal: 0.25, rough: 0.45 }), blue = paint(0x2a66b0, { metalness: 0.2 }), d = dark();
  put(g, RB(0.66, 0.06, 0.72, 0.01), d, [0, 0.03, 0]); put(g, RB(0.64, 0.9, 0.7, 0.025, 3), body, [0, 0.51, 0]); put(g, RB(0.66, 0.08, 0.72, 0.02), blue, [0, 0.92, 0]);
  const led = (() => { const c = cnv(256, 384), x = c.getContext('2d'); x.fillStyle = '#121820'; x.fillRect(0, 0, 256, 384); const r = rng(5); for (let j = 0; j < 9; j++) { x.fillStyle = '#28323c'; x.fillRect(16, 16 + j * 40, 224, 30); for (let i = 0; i < 7; i++) { if (r() < 0.3) continue; x.fillStyle = r() < 0.7 ? '#5fb8ff' : '#7dff9c'; x.fillRect(26 + i * 12, 26 + j * 40, 6, 6); } } return c; })();
  const lt = tex(led); for (const [rot, pos] of [[0, [0, 0.5, 0.352]], [-Math.PI / 2, [-0.322, 0.5, 0]]]) put(g, new THREE.PlaneGeometry(0.5, 0.72), M({ map: lt, emissiveMap: lt, emissive: 0xffffff, emissiveIntensity: 1.1, roughness: 0.15, metalness: 0.2 }), pos, [0, rot, 0], null, { cast: false });
  { const c = cnv(256, 256), x = c.getContext('2d'); x.fillStyle = '#2a66b0'; x.fillRect(0, 0, 256, 256); x.fillStyle = '#f4f6f8'; x.beginPath(); x.arc(128, 128, 92, 0, 7); x.fill(); x.fillStyle = '#2a66b0'; x.beginPath(); x.arc(128, 128, 76, 0, 7); x.fill(); x.fillStyle = '#f4f6f8'; x.fillRect(116, 66, 24, 124); x.fillRect(66, 116, 124, 24);
    put(g, new THREE.PlaneGeometry(0.5, 0.5), M({ map: tex(c), roughness: 0.5 }), [0, 0.962, 0], [-Math.PI / 2, 0, Math.PI / 4], null, { cast: false }); }
  return g; }

// ---------- sigorta panosu ----------
export function fuseBoard() { const g = new THREE.Group(); const body = painted('fuse', '#8f9594', { seams: true, ins: 0.05, wear: 0.35, grime: 0.45, metal: 0.35, rough: 0.5 }), d = dark();
  for (const [sx, sz] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) put(g, new THREE.BoxGeometry(0.04, 0.16, 0.04), d, [sx * 0.26, 0.08, sz * 0.13]);
  put(g, RB(0.62, 0.74, 0.38, 0.025, 3), body, [0, 0.53, 0]);
  const face = (() => { const c = cnv(512, 600), x = c.getContext('2d'); x.fillStyle = '#8f9594'; x.fillRect(0, 0, 512, 600); x.fillStyle = '#E0B021'; x.fillRect(0, 0, 512, 54);
    x.fillStyle = '#16130F'; for (let i = -2; i < 16; i++) { x.beginPath(); x.moveTo(i * 44, 54); x.lineTo(i * 44 + 20, 54); x.lineTo(i * 44 + 46, 0); x.lineTo(i * 44 + 26, 0); x.closePath(); x.fill(); }
    x.save(); x.translate(256, 330); x.fillStyle = '#E2B021'; x.strokeStyle = '#16130F'; x.lineWidth = 14; x.lineJoin = 'round'; x.beginPath(); x.moveTo(0, -170); x.lineTo(170, 120); x.lineTo(-170, 120); x.closePath(); x.fill(); x.stroke();
    x.fillStyle = '#16130F'; x.beginPath(); [[22, -95], [-42, 18], [-6, 18], [-24, 92], [44, -18], [8, -18], [34, -95]].forEach(([a, b], i) => (i ? x.lineTo(a, b) : x.moveTo(a, b))); x.closePath(); x.fill(); x.restore();
    x.strokeStyle = 'rgba(20,22,22,0.7)'; x.lineWidth = 5; x.strokeRect(14, 66, 484, 520); return tex(c); })();
  for (const [rot, pos] of [[0, [0, 0.53, 0.192]], [-Math.PI / 2, [-0.312, 0.53, 0]]]) put(g, new THREE.PlaneGeometry(rot ? 0.34 : 0.58, 0.7), M({ map: face, roughness: 0.5, metalness: 0.3 }), pos, [0, rot, 0], null, { cast: false });
  { const hub = new THREE.Group(); hub.position.set(0.32, 0.62, 0.02); g.add(hub); put(hub, new THREE.CylinderGeometry(0.05, 0.05, 0.03, 24), d, [0.0, 0, 0], [0, 0, Math.PI / 2]); const arm = new THREE.Group(); arm.rotation.set(0.5, 0, -0.15); hub.add(arm); put(arm, RB(0.025, 0.24, 0.03, 0.008), d, [0.015, 0.11, 0]); put(arm, new THREE.CylinderGeometry(0.022, 0.022, 0.09, 16), M({ color: 0xd6a51c, roughness: 0.4 }), [0.015, 0.25, 0]); }
  { const pts = [[-0.18, 0.16, -0.08], [-0.2, 0.08, -0.12], [-0.26, 0.02, -0.2]].map((p) => new THREE.Vector3(...p)); put(g, new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pts), 16, 0.03, 10), M({ color: 0x151515, roughness: 0.6 })); }
  return g; }

// ---------- açık kablo kanalı (yerel: x boyunca len, z 1 kare; kesik zeminin içine oturur) ----------
export function trench(len = 3, depth = 0.26) { const g = new THREE.Group(); const wall = M({ color: 0x5a5e5f, roughness: 0.85 }), bot = M({ color: 0x2b2e2f, roughness: 0.9 }), tray = paint(0x8a9093, { metalness: 0.7 });
  put(g, new THREE.BoxGeometry(len, 0.02, 0.9), bot, [0, -depth, 0], [0, 0, 0], null, { cast: false });
  for (const s of [-1, 1]) put(g, new THREE.BoxGeometry(len, depth, 0.05), wall, [0, -depth / 2, s * 0.475]); for (const s of [-1, 1]) put(g, new THREE.BoxGeometry(0.05, depth, 0.9), wall, [s * (len / 2 - 0.025), -depth / 2, 0]);
  for (const z of [-0.2, 0.18]) { put(g, new THREE.BoxGeometry(len - 0.1, 0.012, 0.26), tray, [0, -depth + 0.09, z]); for (const s of [-1, 1]) put(g, new THREE.BoxGeometry(len - 0.1, 0.04, 0.01), tray, [0, -depth + 0.11, z + s * 0.13]); }
  const cabCol = [0xd2691e, 0x1b1b1b, 0x8c9296, 0xd2691e, 0x1b1b1b]; for (let i = 0; i < 5; i++) { const z = -0.29 + i * 0.045 + (i > 2 ? 0.3 : 0), y = -depth + 0.13 + (i % 2) * 0.03; const pts = []; for (let k = 0; k <= 12; k++) { const xx = -len / 2 + 0.05 + (k / 12) * (len - 0.1); pts.push(new THREE.Vector3(xx, y + Math.sin(k * 1.3 + i) * 0.012, z + Math.cos(k * 0.9 + i) * 0.01)); }
    put(g, new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pts), 48, 0.022, 8), M({ color: cabCol[i], roughness: 0.5 })); }
  const hz = M({ map: hazardBand(), roughness: 0.6 }); hz.map.wrapS = THREE.RepeatWrapping; hz.map.repeat.set(len * 3, 1);
  for (const s of [-1, 1]) put(g, new THREE.BoxGeometry(len + 0.12, 0.006, 0.07), hz, [0, 0.004, s * 0.535], [0, 0, 0], null, { cast: false });
  const hz2 = M({ map: hazardBand(), roughness: 0.6 }); for (const s of [-1, 1]) put(g, new THREE.BoxGeometry(0.07, 0.006, 1.0), hz2, [s * (len / 2 + 0.035), 0.004, 0], [0, 0, 0], null, { cast: false });
  { const grate = paint(0x6f7579, { metalness: 0.8 }); const gg = new THREE.Group(); gg.position.set(len / 2 - 0.5, 0.02, 0.0); gg.rotation.set(0, 0.08, 0); g.add(gg); for (let i = 0; i < 9; i++) put(gg, new THREE.BoxGeometry(0.02, 0.025, 0.86), grate, [-0.4 + i * 0.1, 0, 0]); for (const z of [-0.4, 0, 0.4]) put(gg, new THREE.BoxGeometry(0.84, 0.02, 0.02), grate, [0, 0.005, z]); }
  return g; }

// ---------- harf piyonu + köpek ----------
const _fonts = {}; export async function loadFont(p = 'helvetiker_bold.typeface.json') { if (!_fonts[p]) _fonts[p] = await new Promise((res) => new FontLoader().load('./node_modules/three/examples/fonts/' + p, res)); return _fonts[p]; }
export function letterPawn(ch, font, mats, o = {}) { const g = new THREE.Group();
  put(g, new THREE.CylinderGeometry(0.33, 0.36, 0.09, 48), mats.base, [0, 0.045, 0]); if (mats.ring) { const r = put(g, new THREE.TorusGeometry(0.335, 0.02, 10, 64), mats.ring, [0, 0.09, 0], [Math.PI / 2, 0, 0], null, { cast: false }); }
  const geo = new TextGeometry(ch, { font, size: o.size || 0.56, height: 0.15, depth: 0.15, curveSegments: 8, bevelEnabled: true, bevelThickness: 0.018, bevelSize: 0.014, bevelSegments: 3 });
  geo.computeBoundingBox(); const bb = geo.boundingBox; geo.translate(-(bb.min.x + bb.max.x) / 2, -bb.min.y, -(bb.min.z + bb.max.z) / 2);
  const m = new THREE.Mesh(geo, [mats.front, mats.side]); m.position.y = 0.09; m.rotation.y = -Math.PI / 4; m.castShadow = m.receiveShadow = true; g.add(m); return g; }
export function dogPawn(mats) { const g = new THREE.Group(); put(g, new THREE.CylinderGeometry(0.33, 0.36, 0.09, 48), mats.base, [0, 0.045, 0]); if (mats.ring) put(g, new THREE.TorusGeometry(0.335, 0.02, 10, 64), mats.ring, [0, 0.09, 0], [Math.PI / 2, 0, 0], null, { cast: false });
  const d = dog(); d.scale.multiplyScalar(0.62 * (mats.dogScale || 1)); d.position.y = 0.09; d.rotation.y = -Math.PI / 4 + Math.PI / 2; if (mats.dogMat) d.traverse((o) => { if (o.isMesh) o.material = mats.dogMat; }); g.add(d); return g; }
// ---------- bakım robotu (S9 renkleri) + kırmızı taban ----------
export function robotPiece() { const g = new THREE.Group(); put(g, new THREE.CylinderGeometry(0.37, 0.4, 0.06, 48), paint(0x4a1712, { metalness: 0.3 }), [0, 0.03, 0]); put(g, new THREE.TorusGeometry(0.375, 0.02, 10, 64), M({ color: 0x6a120c, emissive: 0xff2a18, emissiveIntensity: 1.4 }), [0, 0.06, 0], [Math.PI / 2, 0, 0], null, { cast: false });
  const r = maint(); r.scale.multiplyScalar(0.84); r.position.y = 0.06; g.add(r); return g; }
