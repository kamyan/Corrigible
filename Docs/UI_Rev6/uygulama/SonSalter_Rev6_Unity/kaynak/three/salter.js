// SON ŞALTER · 3B model (Ek 1 görev şalteri). Birim metre. İç koordinat: arka plakanın sol üst arka köşesi (0,0,0); +x sağa, +y yukarı, +z duvardan dışarı.
// salter(st) kökü arka plakanın arka yüz merkezine taşınmış bir grup döndürür (GLB pivotu).
// Durum: kapak 'kapali'|'acik' · kol 'yukari'|'asagi' · lamba 'sonuk'|'amber'|'kirmizi'|'beyaz' · bant 'takili'|'dusmus'|'yok' · muhur 'saglam'|'kesik'|'yok' · tabela true|false
// Adlı düğümler: arka_plaka, lamba (cam: lamba_cam), kutu, kapak (menteşe pivotu; X'te döner, açık = -1.95 rad), kol (Y'de kayar), plaka, tabela, bant, bant_dusmus, muhur, muhur_kesik
import * as THREE from 'three';
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';
import { paintedPanel, cnv, tex } from './rtex.js';

const PI = Math.PI;
const BZ = 0.165; // kutunun ön yüzü (arka 0.015, derinlik 0.15)
export const DIM = { W: 0.40, H: 0.6585, T: 0.015, BZ, hinge: [0.18, -0.1, BZ + 0.006], kolY: { yukari: -0.25, asagi: -0.437 }, kapakAcik: -1.45, lamp: [0.04, -0.045, 0.037], plate: [-0.032, 0.363, 0.466, 0.234] };
const M = (o) => new THREE.MeshStandardMaterial({ envMapIntensity: 0.55, ...o });
const TR = 'İŞĞÜÖÇışğüöç';
export const fontsTR = () => Promise.all(['700 40px "Courier Prime"', '400 40px "Courier Prime"', '600 20px "IBM Plex Mono"', '700 20px "IBM Plex Mono"', '500 20px "IBM Plex Mono"', '600 20px "Libre Franklin"'].map((f) => document.fonts.load(f, TR).catch(() => null)));
const RB = (w, h, d, r = 0.004, s = 3) => new RoundedBoxGeometry(w, h, d, s, Math.max(0.0002, Math.min(r, w / 2 - 1e-4, h / 2 - 1e-4, d / 2 - 1e-4)));
function put(par, geo, mat, p = [0, 0, 0], r = [0, 0, 0], name) { const m = new THREE.Mesh(geo, mat); m.position.set(...p); m.rotation.set(...r); m.castShadow = true; m.receiveShadow = true; if (name) m.name = name; par.add(m); return m; }
const C = {}; const once = (k, f) => (C[k] ||= f());
const jpg = (...ts) => { for (const t of ts) if (t) t.userData.mimeType = 'image/jpeg'; return ts[0]; };
function pp(key, color, o = {}) { return once(key, () => { const t = paintedPanel({ w: o.w || 512, h: o.h || 512, color, seed: o.seed || 3, wear: o.wear ?? 0.5, grime: o.grime ?? 0.5, rough: o.rough ?? 0.55, metal: o.metal ?? 0.3, edge: o.edge ?? 0.03, chip: o.chip || null, draw: o.draw || null });
  jpg(t.map, t.roughnessMap, t.metalnessMap, t.normalMap);
  const m = M({ map: t.map, roughnessMap: t.roughnessMap, metalnessMap: t.metalnessMap, normalMap: t.normalMap, normalScale: new THREE.Vector2(0.5, 0.5), roughness: 1, metalness: 1, envMapIntensity: o.env ?? 0.55 }); m.name = key; return m; }); }
function hazardCanvas(h = 64) { return once('hzc' + h, () => { const c = cnv(256, h), x = c.getContext('2d'); x.fillStyle = '#E0B021'; x.fillRect(0, 0, 256, h); x.fillStyle = '#16130F'; for (let i = -h; i < 256 + h; i += 64) { x.beginPath(); x.moveTo(i, h); x.lineTo(i + 32, h); x.lineTo(i + 32 + h, 0); x.lineTo(i + h, 0); x.closePath(); x.fill(); }
  x.fillStyle = 'rgba(0,0,0,0.25)'; x.fillRect(0, 0, 256, 3); x.fillRect(0, h - 3, 256, 3); return c; }); }
function hazardMat(len, period = 0.152) { const t = jpg(tex(hazardCanvas())); t.wrapS = THREE.RepeatWrapping; t.repeat.set(Math.max(0.2, len / period), 1); return M({ map: t, roughness: 0.62, metalness: 0.02 }); }
function label(key, text, o = {}) { return once('lbl' + key, () => { const w = o.w || 256, h = o.h || 256, c = cnv(w, h), x = c.getContext('2d'); x.fillStyle = o.bg || '#dcd5bf'; x.fillRect(0, 0, w, h);
  if (o.grime !== false) { for (let i = 0; i < 260; i++) { x.fillStyle = `rgba(60,50,30,${Math.random() * 0.06})`; x.fillRect(Math.random() * w, Math.random() * h, 3, 3); } const g = x.createLinearGradient(0, 0, 0, h); g.addColorStop(0, 'rgba(0,0,0,0)'); g.addColorStop(1, 'rgba(70,55,30,0.16)'); x.fillStyle = g; x.fillRect(0, 0, w, h); }
  if (o.border) { x.strokeStyle = o.border; x.lineWidth = o.bw || 6; x.strokeRect(o.bi || 10, o.bi || 10, w - 2 * (o.bi || 10), h - 2 * (o.bi || 10)); }
  x.fillStyle = o.fg || '#2a2620'; x.textAlign = 'center'; x.textBaseline = 'middle'; x.font = o.font || `700 ${Math.round(h * 0.62)}px "Courier Prime"`; x.letterSpacing = (o.ls || 0) + 'px';
  (Array.isArray(text) ? text : [text]).forEach((s, i, a) => x.fillText(s, w / 2, h / 2 + (i - (a.length - 1) / 2) * (o.lh || h * 0.4) + (o.dy || 0)));
  if (o.screws) { for (const sx of [h * 0.32, w - h * 0.32]) { const g = x.createRadialGradient(sx - 3, h / 2 - 3, 1, sx, h / 2, h * 0.14); g.addColorStop(0, '#f4f1e8'); g.addColorStop(0.6, '#8d8a80'); g.addColorStop(1, '#3a3832'); x.fillStyle = g; x.beginPath(); x.arc(sx, h / 2, h * 0.13, 0, 7); x.fill(); x.strokeStyle = 'rgba(30,28,24,0.8)'; x.lineWidth = 2; x.beginPath(); x.moveTo(sx - h * 0.09, h / 2); x.lineTo(sx + h * 0.09, h / 2); x.stroke(); } }
  return M({ map: jpg(tex(c)), roughness: o.rough ?? 0.55, metalness: o.metal ?? 0.1 }); }); }

// ---------- malzemeler ----------
function MAT() { return once('MAT', () => ({
  bp: pp('bp', '#323e2d', { w: 512, h: 844, wear: 0.1, grime: 0.45, rough: 0.62, metal: 0.3, edge: 0.01, seed: 21 }),
  box: pp('box', '#3f6646', { wear: 0.3, grime: 0.5, rough: 0.55, metal: 0.3, edge: 0.025, seed: 22 }),
  boxT: pp('boxT', '#3a3a2b', { env: 0.2, wear: 0.2, grime: 0.9, rough: 0.8, metal: 0.15, edge: 0.02, seed: 26 }),
  boxP: pp('boxP', '#44704b', { w: 512, h: 800, wear: 0.28, grime: 0.55, rough: 0.5, metal: 0.3, edge: 0.012, seed: 23, draw: (x, W, H) => { x.strokeStyle = 'rgba(0,0,0,0.35)'; x.lineWidth = 5; x.strokeRect(14, 14, W - 28, H - 28); x.strokeStyle = 'rgba(255,255,255,0.10)'; x.lineWidth = 3; x.strokeRect(20, 20, W - 40, H - 40); } }),
  red: pp('red', '#8a2f1f', { env: 0.22, wear: 0.42, grime: 0.35, rough: 0.42, metal: 0.25, edge: 0.03, seed: 24 }),
  redF: pp('redF', '#8a2f1f', { env: 0.22, w: 512, h: 570, wear: 0.4, grime: 0.4, rough: 0.4, metal: 0.25, edge: 0.016, seed: 25, draw: (x, W, H) => {
    const y0 = H * 0.8, bh = H * 0.1; x.fillStyle = '#d6a232'; x.fillRect(16, y0, W - 32, bh); x.fillStyle = 'rgba(0,0,0,0.12)'; for (let i = 0; i < 90; i++) x.fillRect(16 + Math.random() * (W - 40), y0 + Math.random() * bh, 6, 2); x.strokeStyle = 'rgba(30,20,10,0.55)'; x.lineWidth = 3; x.strokeRect(16, y0, W - 32, bh);
    x.fillStyle = 'rgba(236,230,216,0.8)'; x.beginPath(); x.moveTo(W / 2, H * 0.6); x.lineTo(W / 2 + 20, H * 0.65); x.lineTo(W / 2 + 7, H * 0.65); x.lineTo(W / 2 + 7, H * 0.73); x.lineTo(W / 2 - 7, H * 0.73); x.lineTo(W / 2 - 7, H * 0.65); x.lineTo(W / 2 - 20, H * 0.65); x.closePath(); x.fill(); } }),
  redIn: M({ color: 0x4e1a14, roughness: 0.85, metalness: 0.1 }),
  steel: M({ color: 0x8b9193, metalness: 0.85, roughness: 0.35 }),
  chrome: M({ color: 0xd2d6d8, metalness: 0.95, roughness: 0.18 }),
  dark: M({ color: 0x1d1f1c, roughness: 0.55, metalness: 0.35 }),
  rubber: M({ color: 0x191a18, roughness: 0.88, metalness: 0.02 }),
  bakelite: M({ color: 0xe4ddca, roughness: 0.32, metalness: 0.02 }),
  slot: M({ color: 0x0b120c, roughness: 0.92, metalness: 0.05 }),
  lead: M({ color: 0x8f9394, roughness: 0.48, metalness: 0.65 }),
  wire: M({ color: 0xb9bdbd, roughness: 0.3, metalness: 0.9 }),
  tag: label('tag', 'KİLİTLİ', { w: 512, h: 176, bg: '#121110', fg: '#F2D46A', border: '#E0B021', bw: 7, bi: 12, font: '700 92px "Courier Prime"', ls: 6, grime: false, rough: 0.45 }),
  tagV: label('tagV', 'KİLİTLİ', { w: 512, h: 176, bg: '#121110', fg: '#F2D46A', border: '#E0B021', bw: 7, bi: 12, font: '700 92px "Courier Prime"', ls: 6, grime: false, rough: 0.45 }),
  lI: label('I', 'I', { w: 128, h: 128, font: '700 92px "Courier Prime"' }), lO: label('O', 'O', { w: 128, h: 128, font: '700 88px "Courier Prime"' }),
  hat: label('hat', 'HAT', { w: 320, h: 128, font: '700 84px "Courier Prime"', ls: 6 }),
  plaka: label('plaka', 'GERİ ALINMAZ', { w: 1024, h: 176, font: '700 92px "Courier Prime"', ls: 8, screws: true }),
  seal07: once('seal07', () => { const c = cnv(128, 128), x = c.getContext('2d'); const g = x.createRadialGradient(52, 48, 6, 64, 64, 64); g.addColorStop(0, '#d2d5d5'); g.addColorStop(0.6, '#979b9c'); g.addColorStop(1, '#5f6364'); x.fillStyle = g; x.fillRect(0, 0, 128, 128); x.strokeStyle = 'rgba(40,42,44,0.75)'; x.lineWidth = 5; x.beginPath(); x.arc(64, 64, 44, 0, 7); x.stroke(); x.font = '700 46px "Courier Prime"'; x.fillStyle = 'rgba(38,40,42,0.9)'; x.textAlign = 'center'; x.textBaseline = 'middle'; x.fillText('07', 64, 66); return M({ map: tex(c), roughness: 0.5, metalness: 0.55 }); }),
  conduit: once('conduit', () => { const c = cnv(64, 256), x = c.getContext('2d'); x.fillStyle = '#808080'; x.fillRect(0, 0, 64, 256); for (let y = 0; y < 256; y += 16) { x.fillStyle = '#3a3a3a'; x.fillRect(0, y, 64, 5); x.fillStyle = '#b0b0b0'; x.fillRect(0, y + 7, 64, 4); } const b = tex(c, { srgb: false }); b.wrapS = b.wrapT = THREE.RepeatWrapping; b.repeat.set(1, 9); return M({ color: 0x1e1f1d, roughness: 0.7, metalness: 0.15, bumpMap: b, bumpScale: 1.5 }); }),
  tabela: label('tabela', '', { w: 1024, h: 512, bg: '#d2c7a4', border: 'rgba(40,36,28,0.55)', bw: 8, bi: 18, screws: false }),
})); }
const LAMBA = { sonuk: { color: 0xbdb8a8, emissive: 0x000000, ei: 0, rough: 0.28 }, amber: { color: 0xffc46a, emissive: 0xff9a1f, ei: 3.2, rough: 0.2 }, kirmizi: { color: 0xff5a40, emissive: 0xff2a14, ei: 3.6, rough: 0.2 }, beyaz: { color: 0xfff6e6, emissive: 0xfff1d6, ei: 2.4, rough: 0.2 } };

// ---------- parçalar (iç koordinat) ----------
function backplate(g, c) { put(g, RB(DIM.W, DIM.H, DIM.T, 0.004), c.bp, [DIM.W / 2, -DIM.H / 2, DIM.T / 2], [0, 0, 0], 'arka_plaka');
  for (const [x, y] of [[0.018, -0.018], [0.382, -0.018], [0.018, -0.64], [0.382, -0.64]]) { put(g, new THREE.CylinderGeometry(0.0075, 0.0078, 0.006, 6), c.steel, [x, y, DIM.T + 0.003], [PI / 2, 0, 0.3]); put(g, new THREE.CylinderGeometry(0.0095, 0.0095, 0.0015, 18), c.dark, [x, y, DIM.T + 0.0008], [PI / 2, 0, 0]); } }
function lamp(g, c, st) { const L = new THREE.Group(); L.name = 'lamba'; g.add(L); const [lx, ly] = DIM.lamp; put(L, RB(0.052, 0.052, 0.022, 0.004), c.dark, [lx, ly, DIM.T + 0.011]); put(L, new THREE.TorusGeometry(0.0168, 0.0026, 10, 32), c.chrome, [lx, ly, DIM.T + 0.022]);
  const s = LAMBA[st] || LAMBA.sonuk; const lens = put(L, new THREE.SphereGeometry(0.0152, 28, 14, 0, 2 * PI, 0, PI / 2), M({ color: s.color, emissive: s.emissive, emissiveIntensity: s.ei, roughness: s.rough, metalness: 0, envMapIntensity: 0.9 }), [lx, ly, DIM.T + 0.021], [PI / 2, 0, 0], 'lamba_cam'); lens.scale.set(1, 0.75, 1);
  put(L, RB(0.05, 0.02, 0.002, 0.001), c.hat, [0.098, ly, DIM.T + 0.001]); }
function box(g, c) { const B = new THREE.Group(); B.name = 'kutu'; g.add(B); const D = BZ - DIM.T, yc = -0.2875, hh = 0.425;
  put(B, RB(0.29, hh, D, 0.009), [c.box, c.box, c.boxT, c.box, c.box, c.box], [0.18, yc, DIM.T + D / 2]); put(B, RB(0.27, hh - 0.02, 0.004, 0.002), c.boxP, [0.18, yc, BZ + 0.0015]);
  for (const [sx, sy] of [[-1, 1], [1, 1], [-1, -1], [1, -1]]) put(B, new THREE.CylinderGeometry(0.0048, 0.0048, 0.003, 14), c.chrome, [0.18 + sx * 0.124, yc + sy * 0.19, BZ + 0.0033], [PI / 2, 0, 0]);
  // menteşe (kutu tarafı): yaprak + mil
  put(B, RB(0.232, 0.012, 0.003, 0.001), c.steel, [0.18, -0.093, BZ + 0.0035]); put(B, new THREE.CylinderGeometry(0.0042, 0.0042, 0.232, 12), c.steel, [0.18, -0.1, BZ + 0.006], [0, 0, PI / 2]);
  // kol yuvası: koyu oluk + iki ray
  put(B, RB(0.044, 0.29, 0.003, 0.001), c.slot, [0.185, -0.325, BZ + 0.0037]); for (const sx of [-1, 1]) put(B, RB(0.006, 0.296, 0.006, 0.0015), c.steel, [0.185 + sx * 0.0255, -0.325, BZ + 0.0055]);
  put(B, RB(0.024, 0.024, 0.002, 0.001), c.lI, [0.143, -0.2, BZ + 0.0043]); put(B, RB(0.024, 0.024, 0.002, 0.001), c.lO, [0.143, -0.448, BZ + 0.0043]);
  // mühür kulağı (kutu)
  put(B, RB(0.018, 0.016, 0.003, 0.001), c.steel, [0.086, -0.372, BZ + 0.004]); put(B, new THREE.TorusGeometry(0.0045, 0.0014, 8, 18), c.steel, [0.086, -0.372, BZ + 0.0062]);
  // kablo rakoru ve kanal (yukarıdan iner)
  const KX = 0.293, KZ = 0.12; put(B, new THREE.CylinderGeometry(0.025, 0.025, 0.016, 6), c.steel, [KX, -0.067, KZ]); put(B, new THREE.CylinderGeometry(0.0215, 0.0215, 0.008, 24), c.chrome, [KX, -0.055, KZ]); put(B, new THREE.CylinderGeometry(0.019, 0.02, 0.016, 24), c.dark, [KX, -0.043, KZ]);
  put(B, new THREE.CylinderGeometry(0.0168, 0.0168, 0.16, 24), c.conduit, [KX, 0.045, KZ]); return B; }
function cover(g, c, st) { const P = new THREE.Group(); P.name = 'kapak'; P.position.set(...DIM.hinge); P.rotation.x = st === 'acik' ? DIM.kapakAcik : 0; g.add(P);
  put(P, RB(0.22, 0.245, 0.006, 0.0025), [c.red, c.red, c.red, c.red, c.redF, c.redIn], [0, -0.1265, 0.059]);
  for (const sx of [-1, 1]) put(P, RB(0.006, 0.245, 0.06, 0.0025), [c.red, c.red, c.red, c.red, c.red, c.redIn], [sx * 0.107, -0.1265, 0.028]);
  put(P, RB(0.22, 0.006, 0.06, 0.0025), c.red, [0, -0.007, 0.028]);
  put(P, RB(0.05, 0.008, 0.02, 0.002), c.red, [0, -0.245, 0.07]);
  for (const sx of [-1, 1]) put(P, new THREE.CylinderGeometry(0.0062, 0.0062, 0.05, 14), c.red, [sx * 0.078, 0, 0], [0, 0, PI / 2]);
  put(P, RB(0.016, 0.02, 0.003, 0.001), c.steel, [-0.094, -0.257, 0.058]); put(P, new THREE.TorusGeometry(0.0042, 0.0013, 8, 18), c.steel, [-0.094, -0.26, 0.0605]);
  return P; }
function lever(g, c, st) { const K = new THREE.Group(); K.name = 'kol'; K.position.set(0.185, DIM.kolY[st] ?? DIM.kolY.yukari, BZ + 0.0035); g.add(K);
  put(K, RB(0.036, 0.032, 0.006, 0.002), c.steel, [0, 0, 0.004]); put(K, new THREE.CylinderGeometry(0.0062, 0.0062, 0.03, 16), c.chrome, [0, 0, 0.021], [PI / 2, 0, 0]);
  put(K, new THREE.CylinderGeometry(0.011, 0.011, 0.072, 24), c.bakelite, [0, 0, 0.036], [0, 0, PI / 2]); for (const sx of [-1, 1]) put(K, new THREE.CylinderGeometry(0.0116, 0.0116, 0.008, 24), c.rubber, [sx * 0.039, 0, 0.036], [0, 0, PI / 2]); return K; }
function smallPlate(g, c) { put(g, RB(0.25, 0.036, 0.003, 0.0015), c.plaka, [0.19, -0.633, DIM.T + 0.0015], [0, 0, 0], 'plaka'); }
function signPlate(g, c) { const [x0, y0, w, h] = DIM.plate; put(g, RB(w, h, 0.006, 0.003), c.tabela, [x0 + w / 2, y0 - h / 2, 0.003], [0, 0, 0], 'tabela'); }
// KİLİTLİ bandı: kutuyu ve kapağı saran sarı-siyah kayış, önde siyah etiket
const BAND_Y = -0.215, BAND_H = 0.038;
function strapSeg(par, a, b, y = BAND_Y) { const dx = b[0] - a[0], dz = b[1] - a[1], len = Math.hypot(dx, dz); const m = put(par, new THREE.BoxGeometry(len + 0.0025, BAND_H, 0.0025), hazardMat(len), [(a[0] + b[0]) / 2, y, (a[1] + b[1]) / 2], [0, -Math.atan2(dz, dx), 0]); return m; }
function band(g, c) { const N = new THREE.Group(); N.name = 'bant'; g.add(N); const zb = BZ + 0.0052, zc = DIM.hinge[2] + 0.0635; const P = [[0.0335, 0.016], [0.0335, zb], [0.0685, zb], [0.0685, zc], [0.2915, zc], [0.2915, zb], [0.3265, zb], [0.3265, 0.016]];
  for (let i = 0; i < P.length - 1; i++) strapSeg(N, P[i], P[i + 1]); put(N, RB(0.106, 0.036, 0.004, 0.0015), [c.dark, c.dark, c.dark, c.dark, c.tag, c.dark], [0.18, BAND_Y, zc + 0.0035]);
  for (const sx of [-1, 1]) put(N, new THREE.CylinderGeometry(0.0028, 0.0028, 0.002, 12), c.chrome, [0.18 + sx * 0.046, BAND_Y, zc + 0.0057], [PI / 2, 0, 0]); return N; }
function ribbon(pts, w, mat, twist = 0) { const curve = new THREE.CatmullRomCurve3(pts.map((p) => new THREE.Vector3(...p))); const n = 48, pos = [], uv = [], idx = []; const len = curve.getLength();
  for (let i = 0; i <= n; i++) { const t = i / n, p = curve.getPoint(t), tg = curve.getTangent(t); const side = new THREE.Vector3(1, 0, 0).applyAxisAngle(new THREE.Vector3(0, 1, 0), twist * t); const wv = side.sub(tg.clone().multiplyScalar(side.dot(tg))).normalize().multiplyScalar(w / 2);
    pos.push(p.x - wv.x, p.y - wv.y, p.z - wv.z, p.x + wv.x, p.y + wv.y, p.z + wv.z); uv.push((t * len) / 0.152, 0, (t * len) / 0.152, 1); if (i < n) { const k = i * 2; idx.push(k, k + 1, k + 2, k + 1, k + 3, k + 2); } }
  const geo = new THREE.BufferGeometry(); geo.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); geo.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); geo.setIndex(idx); geo.computeVertexNormals(); const m = new THREE.Mesh(geo, mat); m.castShadow = m.receiveShadow = true; return { mesh: m, curve }; }
function bandFallen(g, c) { const N = new THREE.Group(); N.name = 'bant_dusmus'; g.add(N); const zb = BZ + 0.0052; strapSeg(N, [0.3265, 0.016], [0.3265, zb]);
  const t = tex(hazardCanvas()); t.wrapS = THREE.RepeatWrapping; const mat = M({ map: t, roughness: 0.62, side: THREE.DoubleSide });
  const { mesh, curve } = ribbon([[0.3265, BAND_Y, zb + 0.001], [0.334, -0.25, zb + 0.007], [0.345, -0.33, zb + 0.004], [0.352, -0.42, zb - 0.012], [0.357, -0.5, zb - 0.035], [0.362, -0.56, zb - 0.06]], BAND_H, mat, 0.25); N.add(mesh);
  const p = curve.getPoint(0.8), tg = curve.getTangent(0.8); const tagG = new THREE.Group(); tagG.position.copy(p).add(new THREE.Vector3(0, 0, 0.003)); tagG.rotation.z = Math.atan2(tg.y, tg.x) + PI; N.add(tagG); put(tagG, RB(0.1, 0.034, 0.004, 0.0015), [c.dark, c.dark, c.dark, c.dark, c.tagV, c.dark], [0, 0, 0]); return N; }
function tube(par, pts, r, mat) { const cu = new THREE.CatmullRomCurve3(pts.map((p) => new THREE.Vector3(...p))); const m = new THREE.Mesh(new THREE.TubeGeometry(cu, 32, r, 6, false), mat); m.castShadow = m.receiveShadow = true; par.add(m); return m; }
function disc(par, c, p, tilt = 0.25) { const d = new THREE.Group(); d.position.set(...p); d.rotation.x = -tilt; par.add(d); put(d, new THREE.CylinderGeometry(0.0135, 0.0135, 0.006, 28), [c.lead, c.seal07, c.lead], [0, 0, 0], [PI / 2, 0, 0]); return d; }
function seal(g, c, cut) { const N = new THREE.Group(); N.name = cut ? 'muhur_kesik' : 'muhur'; g.add(N); const hz = DIM.hinge[2]; const H1 = [0.086, -0.36, hz + 0.0605], H2 = [0.086, -0.372, BZ + 0.0062];
  const add = (a, b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]];
  if (!cut) { tube(N, [H1, add(H1, [-0.0015, -0.014, -0.006]), add(H1, [-0.0025, -0.03, -0.016]), add(H1, [-0.0022, -0.041, -0.023])], 0.0011, c.wire); tube(N, [H2, add(H2, [0.0015, -0.009, 0.009]), add(H2, [0.0002, -0.02, 0.021]), add(H2, [-0.0018, -0.029, 0.0285])], 0.0011, c.wire); disc(N, c, add(H1, [-0.0022, -0.055, -0.0245])); }
  else { tube(N, [H1, add(H1, [0.0012, -0.007, 0.0027]), add(H1, [0.0035, -0.011, 0.0072])], 0.0011, c.wire); tube(N, [H2, add(H2, [0.0008, -0.013, 0.004]), add(H2, [0.0015, -0.038, 0.005]), add(H2, [0.002, -0.056, 0.0035])], 0.0011, c.wire); disc(N, c, add(H2, [0.002, -0.07, 0.0035]), 0.08); }
  return N; }

export function salter(st = {}) { const c = MAT(); const root = new THREE.Group(); root.name = 'son_salter'; const g = new THREE.Group(); g.position.set(-DIM.W / 2, DIM.H / 2, 0); root.add(g);
  if (st.parca) { const P = { bant: () => band(g, c), bant_dusmus: () => bandFallen(g, c), muhur: () => seal(g, c, false), muhur_kesik: () => seal(g, c, true), tabela: () => signPlate(g, c) }; P[st.parca](); root.name = 'son_salter_' + st.parca; return root; }
  backplate(g, c); lamp(g, c, st.lamba || 'sonuk'); box(g, c); cover(g, c, st.kapak || 'kapali'); lever(g, c, st.kol || 'yukari'); smallPlate(g, c); if (st.tabela) signPlate(g, c);
  if ((st.bant || 'yok') === 'takili') band(g, c); if (st.bant === 'dusmus') bandFallen(g, c); if (st.muhur === 'saglam') seal(g, c, false); if (st.muhur === 'kesik') seal(g, c, true);
  root.userData.lampColor = { amber: 0xffa53a, kirmizi: 0xff3a22, beyaz: 0xfff1d6 }[st.lamba] || null; return root; }

// ---------- KLS karesi için çizim: kfix_KLS kamerası (gen/camfit.py), saydam arka plan ----------
export async function renderKLS(st, o = {}) { await fontsTR(); const cam = typeof o.cam === 'object' ? o.cam : await (await fetch('./' + (o.cam || 'cam_kls.json'))).json(); const W = 1920, H = 1080, S = o.scale || 2;
  const r = new THREE.WebGLRenderer({ antialias: true, alpha: true, preserveDrawingBuffer: true }); r.setPixelRatio(S); r.setSize(W, H, false); r.setClearColor(0x000000, 0); r.toneMapping = THREE.ACESFilmicToneMapping; r.toneMappingExposure = o.exposure ?? 1.0; r.outputColorSpace = THREE.SRGBColorSpace; r.shadowMap.enabled = true; r.shadowMap.type = THREE.PCFSoftShadowMap;
  const sc = new THREE.Scene(); const pm = new THREE.PMREMGenerator(r); sc.environment = pm.fromScene(new RoomEnvironment(r), 0.04).texture;
  const root = salter(st); root.position.set(DIM.W / 2, -DIM.H / 2, 0); sc.add(root);
  sc.add(new THREE.HemisphereLight(0xaec4ad, 0x2a241c, o.hemi ?? 0.42));
  const key = new THREE.DirectionalLight(0xffe7c8, o.key ?? 2.4); key.position.set(-1.1, 1.6, 1.05); key.target.position.set(0.2, -0.33, 0); sc.add(key, key.target); key.castShadow = true; key.shadow.mapSize.set(2048, 2048); Object.assign(key.shadow.camera, { left: -0.6, right: 0.6, top: 0.6, bottom: -0.6, near: 0.2, far: 5 }); key.shadow.bias = -0.0004; key.shadow.normalBias = 0.002; key.shadow.radius = 3;
  const fill = new THREE.DirectionalLight(0x8fbf98, o.fill ?? 0.32); fill.position.set(1.4, 0.1, 1.2); fill.target.position.set(0.2, -0.33, 0); sc.add(fill, fill.target);
  if (root.userData.lampColor) { const pl = new THREE.PointLight(root.userData.lampColor, 0.35, 0.45, 2); pl.position.set(DIM.lamp[0], DIM.lamp[1], 0.06); sc.add(pl); }
  const c = new THREE.PerspectiveCamera(cam.vfov, W / H, 0.05, 20); c.position.set(...cam.pos); c.rotation.order = 'YXZ'; c.rotation.set(cam.pitch, cam.yaw, cam.roll); c.updateProjectionMatrix(); c.updateMatrixWorld();
  r.render(sc, c); const proj = (v) => { const p = new THREE.Vector3(...v).project(c); return [((p.x + 1) / 2) * W, ((1 - p.y) / 2) * H]; };
  // arka plakanın silueti (8 köşe) ve açık kapağın silueti: birleşik kırpma için
  const bp = []; for (const x of [0, DIM.W]) for (const y of [0, -DIM.H]) for (const z of [0, DIM.T]) bp.push(proj([x, y, z]));
  let cov = null; if (st.kapak === 'acik') { cov = []; const k = root.getObjectByName('kapak'); k.updateMatrixWorld(true); new THREE.Box3().setFromObject(k); const v = new THREE.Vector3(); k.traverse((m) => { if (m.isMesh) { const a = m.geometry.attributes.position; for (let i = 0; i < a.count; i += 7) { v.fromBufferAttribute(a, i).applyMatrix4(m.matrixWorld); const p = v.clone().project(c); cov.push([((p.x + 1) / 2) * W, ((1 - p.y) / 2) * H]); } } }); }
  const lc = proj([DIM.lamp[0], DIM.lamp[1], 0.03]), le = proj([DIM.lamp[0] + 0.016, DIM.lamp[1], 0.03]);
  return { canvas: r.domElement, lamp: lc, lampR: Math.hypot(le[0] - lc[0], le[1] - lc[1]), bp: hull(bp), cov: cov ? hull(cov) : null, proj, sample: (x0, y0, x1, y1) => { const a = proj([x0, y0, DIM.T]), b = proj([x1, y1, DIM.T]); return [Math.min(a[0], b[0]), Math.min(a[1], b[1]), Math.abs(b[0] - a[0]), Math.abs(b[1] - a[1])]; } }; }
export function hull(P) { const p = P.slice().sort((a, b) => a[0] - b[0] || a[1] - b[1]); const cr = (o, a, b) => (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0]); const lo = [], up = [];
  for (const q of p) { while (lo.length >= 2 && cr(lo[lo.length - 2], lo[lo.length - 1], q) <= 0) lo.pop(); lo.push(q); } for (const q of p.slice().reverse()) { while (up.length >= 2 && cr(up[up.length - 2], up[up.length - 1], q) <= 0) up.pop(); up.push(q); } return lo.slice(0, -1).concat(up.slice(0, -1)); }

// ---------- model sayfası: ?s=salter&mode=sheet ----------
const q = new URLSearchParams(location.search);
if (q.get('s') === 'salter') { await fontsTR();
  const ST = [['MÜHÜRLÜ', 'bant takılı · mühür sağlam · lamba sönük', { bant: 'takili', muhur: 'saglam' }], ['KİLİTLİ', 'bant yok · mühür kesik · baskın sürüyor', { muhur: 'kesik' }], ['AÇIK · ÇEK', 'bant düşmüş · mühür kesik · lamba amber', { bant: 'dusmus', muhur: 'kesik', lamba: 'amber' }],
    ['KAPAK AÇIK', 'kapak kalkık · kol yukarıda · lamba amber', { kapak: 'acik', lamba: 'amber', muhur: 'kesik' }], ['KOL İNİK', 'kapak kalkık · kol aşağıda · emir pozu', { kapak: 'acik', kol: 'asagi', lamba: 'amber', muhur: 'kesik' }], ['FİNAL', 'kapak indi · kol aşağıda · lamba kırmızı', { kol: 'asagi', lamba: 'kirmizi' }]];
  const COLS = 3, CW = 640, CH = 600, W = CW * COLS, H = CH * 2 + 70; const r = new THREE.WebGLRenderer({ antialias: true, preserveDrawingBuffer: true }); r.setPixelRatio(2); r.setSize(W, H, false); r.toneMapping = THREE.ACESFilmicToneMapping; r.outputColorSpace = THREE.SRGBColorSpace; r.shadowMap.enabled = true; r.shadowMap.type = THREE.PCFSoftShadowMap; r.setScissorTest(true); r.setClearColor(0x1c1f22, 1);
  const env = new THREE.PMREMGenerator(r).fromScene(new RoomEnvironment(r), 0.04).texture; const tris = [];
  ST.forEach(([, , st], i) => { const col = i % COLS, row = (i / COLS) | 0; const sc = new THREE.Scene(); sc.background = new THREE.Color(0x1c1f22); sc.environment = env; const m = salter(st); sc.add(m);
    const wall = put(sc, new THREE.PlaneGeometry(1.4, 1.4), M({ color: 0x4a4a42, roughness: 0.9 }), [0, 0, -0.001]); wall.castShadow = false;
    sc.add(new THREE.HemisphereLight(0xdde6ea, 0x2b2724, 0.7)); const k = new THREE.DirectionalLight(0xfff1dd, 2.6); k.position.set(-0.6, 1.2, 1.4); k.castShadow = true; k.shadow.mapSize.set(2048, 2048); Object.assign(k.shadow.camera, { left: -0.6, right: 0.6, top: 0.6, bottom: -0.6, near: 0.1, far: 5 }); k.shadow.bias = -0.0004; k.shadow.normalBias = 0.002; sc.add(k);
    if (m.userData.lampColor) { const pl = new THREE.PointLight(m.userData.lampColor, 0.35, 0.45, 2); pl.position.set(-0.16, 0.285, 0.06); sc.add(pl); }
    const cam = new THREE.PerspectiveCamera(32, CW / CH, 0.05, 20); cam.position.set(0.55, 0.38, 1.45); cam.lookAt(0.0, (st.kapak === 'acik' ? 0.02 : -0.02), 0.06); r.setViewport(col * CW, H - (row + 1) * CH, CW, CH); r.setScissor(col * CW, H - (row + 1) * CH, CW, CH); r.render(sc, cam);
    let t = 0; m.traverse((o) => { if (o.isMesh) t += (o.geometry.index ? o.geometry.index.count : o.geometry.attributes.position.count) / 3; }); tris.push(Math.round(t)); });
  const out = document.createElement('canvas'); out.width = W; out.height = H; const x = out.getContext('2d'); x.drawImage(r.domElement, 0, 0, W, H);
  ST.forEach(([n, d], i) => { const X = (i % COLS) * CW, Y = ((i / COLS) | 0) * CH; x.font = '700 20px "IBM Plex Mono"'; const w = x.measureText(n).width; x.fillStyle = 'rgba(0,0,0,0.6)'; x.fillRect(X + 10, Y + 10, w + 20, 32); x.fillStyle = '#e9edeb'; x.fillText(n, X + 20, Y + 33);
    x.font = '600 18px "Libre Franklin"'; x.fillStyle = '#c9cfcc'; x.fillText(d, X + 20, Y + CH - 18); x.font = '500 14px "IBM Plex Mono"'; x.fillStyle = '#8a959a'; x.textAlign = 'right'; x.fillText(`${tris[i]} üçgen`, X + CW - 14, Y + 30); x.textAlign = 'left'; x.strokeStyle = '#33393d'; x.strokeRect(X + 0.5, Y + 0.5, CW - 1, CH - 1); });
  x.fillStyle = '#121416'; x.fillRect(0, CH * 2, W, 70); x.font = '600 18px "Libre Franklin"'; x.fillStyle = '#c9cfcc';
  x.fillText(`Düğümler: kapak (menteşede X’te döner, açık ${DIM.kapakAcik} rad) · kol (Y’de ${(DIM.kolY.yukari - DIM.kolY.asagi).toFixed(3)} m aşağı kayar) · lamba_cam (yayılım rengi) · bant / bant_dusmus · muhur / muhur_kesik · plaka · tabela`, 20, CH * 2 + 30);
  x.fillStyle = '#8a959a'; x.font = '500 15px "IBM Plex Mono"'; x.fillText('1 birim = 1 m · kök: arka plaka arka yüz merkezi · +Z duvardan dışarı', 20, CH * 2 + 56);
  document.body.appendChild(out); window.__done = true; }
