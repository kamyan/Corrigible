// Makine ve tahta nesneleri için ortak, pişirilmiş malzeme seti (yüz başına UV 0..1): boyalı metal + kenar aşınması + alt kir + çizik,
// büyük yüzlerde panel derzi ve köşe perçinleri. Renkler S9 makine paletinin aynısı (gövde #5B5E62, yan #46494D, gölge #34373A, ayrıntı #9A1E14).
import * as THREE from 'three';
const M = (o) => new THREE.MeshStandardMaterial({ envMapIntensity: 0.35, ...o });
import { paintedPanel, cnv, tex, rng, vnoise, fbm } from './rtex.js';
const C = {}; const once = (k, f) => (C[k] ||= f());
// GLB'de dokular JPEG olarak gömülsün (opak dokular; dosya boyu)
const jpg = (...ts) => { for (const t of ts) if (t) t.userData.mimeType = 'image/jpeg'; };
const hexA = (h, a) => { const n = parseInt(h.slice(1), 16); return `rgba(${(n >> 16) & 255},${(n >> 8) & 255},${n & 255},${a})`; };
// panel derzi (gölge + ışık çizgisi), köşe perçinleri; ins = kenardan içeri oran
function seams(x, W, H, o) { const ins = (o.ins ?? 0.08) * Math.min(W, H), lw = Math.max(2, W / 180);
  x.save(); x.strokeStyle = 'rgba(0,0,0,0.55)'; x.lineWidth = lw; x.strokeRect(ins, ins, W - 2 * ins, H - 2 * ins); x.strokeStyle = 'rgba(255,255,255,0.13)'; x.lineWidth = lw * 0.7; x.strokeRect(ins + lw, ins + lw, W - 2 * ins - lw * 2, H - 2 * ins - lw * 2); x.restore();
  if (o.mid) { x.save(); x.strokeStyle = 'rgba(0,0,0,0.5)'; x.lineWidth = lw; x.beginPath(); x.moveTo(ins, H * 0.5); x.lineTo(W - ins, H * 0.5); x.stroke(); x.strokeStyle = 'rgba(255,255,255,0.12)'; x.lineWidth = lw * 0.6; x.beginPath(); x.moveTo(ins, H * 0.5 + lw); x.lineTo(W - ins, H * 0.5 + lw); x.stroke(); x.restore(); }
  if (o.rivets !== false) { const r = Math.max(3, W / 90), p = ins * 0.5; for (const [cx, cy] of [[p, p], [W - p, p], [p, H - p], [W - p, H - p]]) { x.save(); const g = x.createRadialGradient(cx - r * 0.35, cy - r * 0.35, r * 0.1, cx, cy, r); g.addColorStop(0, 'rgba(235,235,230,0.85)'); g.addColorStop(0.55, 'rgba(120,122,122,0.9)'); g.addColorStop(1, 'rgba(20,20,20,0.9)'); x.fillStyle = g; x.beginPath(); x.arc(cx, cy, r, 0, 7); x.fill(); x.restore(); } } }
function pm(key, color, o = {}) { return once(key, () => { const t = paintedPanel({ w: o.res || 512, h: o.res || 512, color, seed: o.seed || 7, wear: o.wear ?? 0.6, grime: o.grime ?? 0.5, rough: o.rough ?? 0.5, metal: o.metal ?? 0.35, edge: o.edge ?? 0.03, chip: o.chip || null, draw: (o.seams || o.draw) ? (x, W, H) => { if (o.seams) seams(x, W, H, o); if (o.draw) o.draw(x, W, H); } : null });
  jpg(t.map, t.roughnessMap, t.metalnessMap, t.normalMap);
  const m = M({ map: t.map, roughnessMap: t.roughnessMap, metalnessMap: t.metalnessMap, normalMap: t.normalMap, normalScale: new THREE.Vector2(0.6, 0.6), roughness: 1, metalness: 1, ...(o.mat || {}) }); m.name = key; return m; }); }
// lastik: sırtlı (paletler ve tekerlekler); rep = boyuna tekrar
function treadTex() { return once('treadTex', () => { const c = cnv(128, 256), x = c.getContext('2d'); x.fillStyle = '#1a1b1c'; x.fillRect(0, 0, 128, 256); const r = rng(3); for (let i = 0; i < 600; i++) { x.fillStyle = `rgba(${r() < 0.5 ? '255,255,255' : '0,0,0'},${0.03 + r() * 0.04})`; x.fillRect(r() * 128, r() * 256, 2, 2); }
  for (let y = 0; y < 256; y += 32) { x.fillStyle = '#0d0e0f'; x.fillRect(0, y, 128, 10); x.fillStyle = 'rgba(255,255,255,0.08)'; x.fillRect(0, y + 10, 128, 2); x.fillStyle = 'rgba(160,160,150,0.18)'; x.fillRect(0, y + 14, 128, 3); } return c; }); }
export function tread(rep = [1, 4]) { const key = 'tread' + rep.join('x'); return once(key, () => { const c = treadTex(); const t = tex(c); t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(...rep); const b = tex(c, { srgb: false }); b.wrapS = b.wrapT = THREE.RepeatWrapping; b.repeat.set(...rep); jpg(t, b); return M({ map: t, bumpMap: b, bumpScale: 1.2, roughness: 0.85, metalness: 0.05 }); }); }
// havalandırma ızgarası (yatay lameller)
export function vent(col = '#2a2c2e') { return once('vent' + col, () => { const c = cnv(256, 256), x = c.getContext('2d'); x.fillStyle = col; x.fillRect(0, 0, 256, 256); for (let y = 12; y < 248; y += 24) { x.fillStyle = 'rgba(0,0,0,0.75)'; x.fillRect(14, y, 228, 12); x.fillStyle = 'rgba(255,255,255,0.14)'; x.fillRect(14, y + 12, 228, 3); } x.strokeStyle = 'rgba(0,0,0,0.6)'; x.lineWidth = 6; x.strokeRect(6, 6, 244, 244);
  const vt = tex(c); jpg(vt); return M({ map: vt, roughness: 0.6, metalness: 0.45 }); }); }
// S9 makine malzemeleri: dark = uyuyan/koyu çeşit
export function MMAT(dark = false) { return once('MMAT' + dark, () => ({
  body: pm('body' + dark, dark ? '#4b4e52' : '#5b5e62', { seams: true, wear: 0.32, grime: 0.5, edge: 0.022, seed: 11 }),
  bodyP: pm('bodyP' + dark, dark ? '#4b4e52' : '#5b5e62', { wear: 0.3, grime: 0.4, edge: 0.022, seed: 12 }),
  side: pm('side' + dark, dark ? '#3c3e42' : '#46494d', { seams: true, ins: 0.11, mid: false, wear: 0.3, grime: 0.45, edge: 0.022, seed: 13 }),
  sideP: pm('sideP' + dark, dark ? '#3c3e42' : '#46494d', { wear: 0.28, grime: 0.35, edge: 0.022, seed: 14 }),
  shadow: pm('shadow', '#34373a', { wear: 0.25, grime: 0.25, metal: 0.55, rough: 0.45, edge: 0.02, seed: 15 }),
  detail: pm('detail' + dark, dark ? '#5a2a24' : '#9a1e14', { wear: 0.3, grime: 0.3, metal: 0.2, chip: '#3a2724', edge: 0.022, seed: 16 }),
  rubber: M({ color: 0x18191a, roughness: 0.85 }),
  tread: tread([1, 3]),
  chrome: M({ color: 0xc9cdcf, metalness: 0.92, roughness: 0.24 }),
  steel: M({ color: 0x8b9193, metalness: 0.8, roughness: 0.34 }),
  glass: M({ color: 0x0b0c0d, roughness: 0.08, metalness: 0.3 }),
  eye: M({ color: 0x3a0806, emissive: dark ? 0x5a1410 : 0xff2a18, emissiveIntensity: dark ? 0.6 : 4.0, roughness: 0.2 }),
  vent: vent(),
})); }
// tahta nesneleri için boyalı yüzey (renk, derz isteğe bağlı)
export function painted(key, color, o = {}) { return pm('obj_' + key, color, { seed: o.seed || 21, wear: o.wear ?? 0.45, grime: o.grime ?? 0.45, rough: o.rough ?? 0.55, metal: o.metal ?? 0.25, chip: o.chip, seams: o.seams, ins: o.ins, mid: o.mid, rivets: o.rivets, draw: o.draw, res: o.res, mat: o.mat }); }
