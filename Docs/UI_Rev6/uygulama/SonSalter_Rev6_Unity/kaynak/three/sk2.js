// Ek 1 · kalan dört yer (VERITY, WAYPOINT, HALCYON, PARAGON) ve Mars finali: bina kitleri, kural nesneleri, imza makineleri.
// Kare birimi, zemin y = 0; kameranın gördüğü yüzler batı (−x) ve güney (+z). Duvar bloğu iki katlı, ayak izi 0,94, düz üst 0,56.
// Bu modül KIT, RULE ve SIG nesnelerine ekleme yapar (sboard2.js bunu yan etki için içe alır).
import * as THREE from 'three';
import { M, RB, put, paint, maint, drone } from './rmodels.js';
import { cnv, tex, rng } from './rtex.js';
import { KIT, RULE, signTex, rod } from './sk.js';
import { SIG } from './sig.js';
import { OBST, DOORS } from './senv.js';
import { MMAT } from './mmat.js';

const PI = Math.PI;
const _c = {}; const once = (k, f) => (_c[k] ||= f());
const flat = (c, o = {}) => M({ color: c, roughness: 0.5, metalness: 0.3, ...o });
const cylX = (par, r, L, mat, p, seg = 16) => put(par, new THREE.CylinderGeometry(r, r, L, seg), mat, p, [0, 0, PI / 2]);
const cylZ = (par, r, L, mat, p, seg = 16) => put(par, new THREE.CylinderGeometry(r, r, L, seg), mat, p, [PI / 2, 0, 0]);
const ctex = (key, w, h, draw, o = {}) => once(key, () => { const c = cnv(w, h); draw(c.getContext('2d'), w, h); const t = tex(c, { srgb: o.srgb ?? true }); if (o.rep) { t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(...o.rep); } return t; });
const boxM = (w, h, d, mats, p) => { const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), mats); m.position.set(...p); m.castShadow = m.receiveShadow = true; return m; };
// kapı lambaları ve levha (sk.js'deki dille aynı)
function lamps(g, w, h, lamp, dy = 0.26) { if (!lamp) return; const rail = paint(0x2c3134); for (const s of [-1, 1]) { put(g, new THREE.CylinderGeometry(0.045, 0.05, 0.03, 18), rail, [s * (w / 2 + 0.055), h + dy, 0.07]); put(g, new THREE.SphereGeometry(0.042, 18, 12, 0, PI * 2, 0, PI / 2), M({ color: lamp, emissive: lamp, emissiveIntensity: 2.6, roughness: 0.3 }), [s * (w / 2 + 0.055), h + dy + 0.015, 0.07], [0, 0, 0], null, { cast: false }); } }
function signPlate(g, w, h, sign, z = 0.13, y = 0.12) { if (!sign) return; const sw = Math.min(w * 0.8, 0.7); put(g, new THREE.PlaneGeometry(sw, sw / 4), M({ map: signTex(sign.text, sign.bg, sign.fg), roughness: 0.6 }), [0, h + y, z], [0, 0, 0], null, { cast: false }); }
// gömülü kanal kabuğu (yerel x boyunca len kare)
function shell(len, depth, wallC, botC) { const g = new THREE.Group(); const wall = M({ color: wallC, roughness: 0.85 }), bot = M({ color: botC, roughness: 0.9 });
  put(g, new THREE.BoxGeometry(len, 0.02, 0.9), bot, [0, -depth, 0], [0, 0, 0], null, { cast: false }); for (const s of [-1, 1]) put(g, new THREE.BoxGeometry(len, depth, 0.05), wall, [0, -depth / 2, s * 0.475]); for (const s of [-1, 1]) put(g, new THREE.BoxGeometry(0.05, depth, 0.9), wall, [s * (len / 2 - 0.025), -depth / 2, 0]); return g; }
// imza makinesi ailesi (sig.js ile aynı): kırmızı halkalı taban, grafit gövde, kırmızı göz
const MC = () => MMAT(); // pişirilmiş boyalı metal (mmat.js)
function base(g, r = 0.37, dim = false) { put(g, new THREE.CylinderGeometry(r, r + 0.03, 0.06, 48), paint(0x4a1712, { metalness: 0.3 }), [0, 0.03, 0]); put(g, new THREE.TorusGeometry(r + 0.005, 0.02, 10, 64), dim ? M({ color: 0x4a1410, roughness: 0.6 }) : M({ color: 0x6a120c, emissive: 0xff2a18, emissiveIntensity: 1.6, roughness: 0.4 }), [0, 0.06, 0], [PI / 2, 0, 0], null, { cast: false }); }
function wheels(g, c, w = 0.24, z = 0.19) { for (const [sx, sz] of [[-1, 1], [1, 1], [-1, -1], [1, -1]]) { const p = [sx * w, 0.135, sz * z]; put(g, new THREE.CylinderGeometry(0.075, 0.075, 0.07, 22), c.rubber, p, [0, 0, PI / 2]); put(g, new THREE.CylinderGeometry(0.072, 0.072, 0.045, 22), c.tread, p, [0, 0, PI / 2]); put(g, new THREE.CylinderGeometry(0.045, 0.045, 0.076, 16), c.steel, p, [0, 0, PI / 2]); put(g, new THREE.CylinderGeometry(0.015, 0.015, 0.082, 10), c.shadow, p, [0, 0, PI / 2]); } }
function tracks(g, c, w = 0.27, len = 0.6) { for (const sx of [-1, 1]) { put(g, RB(0.11, 0.17, len, 0.06, 3), c.tread, [sx * w, 0.15, 0]); for (const z of [-len / 2 + 0.08, 0, len / 2 - 0.08]) { cylX(g, 0.048, 0.118, c.shadow, [sx * w, 0.13, z], 16); cylX(g, 0.028, 0.122, c.steel, [sx * w, 0.13, z], 12); } put(g, RB(0.13, 0.02, len * 0.94, 0.006), c.sideP, [sx * w, 0.245, 0]); } }
function eyeHead(g, c, y, z = 0.112, w = 0.26) { put(g, RB(w, 0.13, 0.22, 0.03), c.side, [0, y, 0]); put(g, RB(w * 0.7, 0.025, 0.01, 0.005), c.eye, [0, y + 0.01, z], [0, 0, 0], null, { cast: false }); }
const dronePole = (g) => put(g, new THREE.CylinderGeometry(0.022, 0.03, 0.44, 12), paint(0x34373a, { metalness: 0.6 }), [0, 0.28, 0]);

// =====================================================================================================
// VERITY · BANKA VERİ MERKEZİ — kit: iki katlı veri bloğu (senv.js); kural: CO₂ memesi ve söndürme bulutu; imza: zırhlı dron
// =====================================================================================================
KIT.VERITY = { wall: () => OBST.VERITY.locker({}), wall2: () => OBST.VERITY.locker({ detached: true }), bridge: (o = {}) => OBST.VERITY.bridge(o.dir || 'x'), door: (o) => DOORS.VERITY(o) };
// CO₂ memesi (tavandan iner): kare boş kalır, birim altında durabilir. Tavan borusu kuzeyden gelir, dikey iniş, dört yöne bakan huni memeli dağıtıcı başlık,
// borunun üstünde CO₂ levhası; yerde ince halka (memenin karesi). o.id: 'A' | 'B' levhada
function nozzle(o = {}) { const g = new THREE.Group(); const st = flat(0x9aa0a3, { metalness: 0.8, roughness: 0.3 }), dk = flat(0x2a2e31, { metalness: 0.5 }), red = flat(0x7d8285, { metalness: 0.6 });
  const top = 1.92, hy = 1.16; put(g, new THREE.CylinderGeometry(0.032, 0.032, top - hy, 14), st, [0, (top + hy) / 2, 0]); cylZ(g, 0.032, 0.9, st, [0, top, -0.45], 14); put(g, new THREE.SphereGeometry(0.04, 12, 8), st, [0, top, 0]);
  for (const z of [-0.3, -0.75]) put(g, RB(0.1, 0.05, 0.05, 0.01), dk, [0, top + 0.05, z]); put(g, new THREE.CylinderGeometry(0.05, 0.05, 0.05, 14), dk, [0, hy + 0.32, 0]);
  put(g, new THREE.CylinderGeometry(0.07, 0.06, 0.08, 18), red, [0, hy + 0.02, 0]);
  for (const [dx, dz] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) { put(g, new THREE.CylinderGeometry(0.018, 0.018, 0.18, 10), st, [dx * 0.09, hy, dz * 0.09], dx ? [0, 0, PI / 2] : [PI / 2, 0, 0]);
    const cone = put(g, new THREE.CylinderGeometry(0.06, 0.022, 0.09, 16, 1, true), flat(0x3a3f42, { metalness: 0.6, side: THREE.DoubleSide }), [dx * 0.2, hy - 0.025, dz * 0.2]); cone.rotation.set(dz * 0.6, 0, -dx * 0.6); }
  { const c = cnv(192, 112), x = c.getContext('2d'); x.fillStyle = '#e9e6dc'; x.fillRect(0, 0, 192, 112); x.strokeStyle = '#1b1d1e'; x.lineWidth = 6; x.strokeRect(5, 5, 182, 102); x.fillStyle = '#1b1d1e'; x.font = '800 46px "IBM Plex Mono"'; x.textAlign = 'center'; x.fillText('CO₂', 96, 54); x.font = '700 34px "IBM Plex Mono"'; x.fillText(o.id ? 'MEME ' + o.id : 'MEME', 96, 94);
    const tg = new THREE.Group(); tg.position.set(0, hy + 0.5, 0); tg.rotation.y = -PI / 4; g.add(tg); put(tg, RB(0.25, 0.15, 0.012, 0.004), dk, [0, 0, 0.035]); put(tg, new THREE.PlaneGeometry(0.235, 0.137), M({ map: tex(c), roughness: 0.6 }), [0, 0, 0.042], [0, 0, 0], null, { cast: false }); rod(tg, [0, 0.075, 0.035], [0, 0.075, 0], 0.006, dk); }
  put(g, new THREE.TorusGeometry(0.3, 0.012, 6, 40), flat(0x7d8285, { metalness: 0.4 }), [0, 0.008, 0], [PI / 2, 0, 0], null, { cast: false });
  return g; }
// söndürme bulutu: artı alanını dolduran beyaz bulut (o.cells: [du,dv] komşuları; o.thin: dağılırken)
function cloud(o = {}) { const g = new THREE.Group(); const cells = o.cells || [[0, 0], [1, 0], [-1, 0], [0, 1], [0, -1]]; const r = rng(o.seed || 7);
  const mat = M({ color: 0xe9eff3, roughness: 1, metalness: 0, transparent: true, opacity: o.thin ? 0.22 : 0.4, depthWrite: false, envMapIntensity: 0.7 });
  for (const [du, dv] of cells) for (let i = 0; i < 10; i++) { const s = 0.19 + r() * 0.15; const m = put(g, new THREE.SphereGeometry(s, 14, 10), mat, [du + (r() - 0.5) * 0.66, 0.08 + r() * 0.26, dv + (r() - 0.5) * 0.66], [0, 0, 0], [1, 0.62, 1], { cast: false, recv: false }); m.renderOrder = 5; }
  return g; }
RULE.nozzle = nozzle; RULE.cloud = cloud;
// ZIRHLI DRON (VERITY imzası): dronun gövdesi eğik zırh plakalarıyla kaplı, altında zırhlı göz kafesi
function armorDrone(o = {}) { const g = new THREE.Group(); base(g, 0.34, o.dim); dronePole(g); const d = drone({ hover: 0.74, size: 0.98 }); g.add(d); const c = MC();
  const hy = 0.74 * (1 / 1.2); // drone() içindeki ölçek U
  // kabuk: perçinli üst plaka ve sırt, iki yanda eğik etek plakaları, burunda eğik zırh; kırmızı şerit
  put(g, RB(0.31, 0.05, 0.4, 0.02), c.body, [0, hy + 0.09, -0.01]); put(g, RB(0.15, 0.035, 0.34, 0.012), c.side, [0, hy + 0.125, -0.02]); put(g, RB(0.312, 0.012, 0.05, 0.004), c.detail, [0, hy + 0.117, 0.13]);
  for (const s of [-1, 1]) { const p = put(g, RB(0.045, 0.15, 0.39, 0.012), c.side, [s * 0.172, hy + 0.025, -0.01]); p.rotation.z = s * 0.34; for (const z of [-0.14, -0.05, 0.05, 0.14]) put(g, new THREE.SphereGeometry(0.0095, 8, 6), c.steel, [s * 0.196, hy + 0.068, z]); }
  const n = put(g, RB(0.27, 0.12, 0.05, 0.015), c.side, [0, hy + 0.0, 0.2]); n.rotation.x = 0.5; put(g, RB(0.2, 0.02, 0.052, 0.005), c.shadow, [0, hy + 0.04, 0.215], [0.5, 0, 0]);
  for (const s of [-1, 1]) put(g, RB(0.04, 0.04, 0.12, 0.01), c.shadow, [s * 0.09, hy - 0.06, 0.16]);
  return g; }
SIG.armorDrone = armorDrone;

// =====================================================================================================
// WAYPOINT · SEVKİYAT KATARI — duvar: paletli, streç filmli koli istifi; çeşit: kafes palet; kanal: kılavuz raylar; kapı: vagon kapısı
// =====================================================================================================
const boxTex = () => ctex('wpBox', 256, 256, (x, W, H) => { x.fillStyle = '#96958d'; x.fillRect(0, 0, W, H); const r = rng(5); for (let i = 0; i < 700; i++) { x.fillStyle = `rgba(${r() < 0.5 ? '255,250,235' : '60,45,30'},${0.04 + r() * 0.05})`; x.fillRect(r() * W, r() * H, 2 + r() * 6, 1 + r() * 2); }
  x.strokeStyle = 'rgba(40,30,20,0.55)'; x.lineWidth = 3; for (const yy of [0, H / 2]) x.strokeRect(2, yy + 2, W - 4, H / 2 - 4); x.fillStyle = 'rgba(205,208,200,0.85)'; x.fillRect(0, H / 4 - 6, W, 12); x.fillRect(0, (3 * H) / 4 - 6, W, 12);
  for (const [lx, ly] of [[30, 30], [150, 160]]) { x.fillStyle = '#ecebe4'; x.fillRect(lx, ly, 70, 44); x.fillStyle = '#2b2b2b'; for (let k = 0; k < 4; k++) x.fillRect(lx + 6, ly + 8 + k * 9, 40 + (k % 2) * 14, 4); } });
const filmTex = () => ctex('wpFilm', 256, 256, (x, W, H) => { x.clearRect(0, 0, W, H); x.fillStyle = 'rgba(235,240,242,0.16)'; x.fillRect(0, 0, W, H); x.strokeStyle = 'rgba(255,255,255,0.38)'; x.lineWidth = 2; const r = rng(9); for (let i = 0; i < 26; i++) { const y = r() * H; x.beginPath(); x.moveTo(0, y); x.bezierCurveTo(W * 0.3, y + (r() - 0.5) * 30, W * 0.7, y + (r() - 0.5) * 30, W, y + (r() - 0.5) * 20); x.stroke(); } });
function wPallet(g, w = 0.94) { const wood = paint(0x77716a, { metalness: 0.02, roughness: 0.85 }), dk = paint(0x4a4640, { metalness: 0.02, roughness: 0.9 }); for (const s of [-1, 0, 1]) put(g, new THREE.BoxGeometry(w, 0.05, 0.11), dk, [0, 0.025, s * (w / 2 - 0.06)]); put(g, new THREE.BoxGeometry(w, 0.025, w), wood, [0, 0.0625, 0]); for (let i = 0; i < 7; i++) put(g, new THREE.BoxGeometry(w, 0.006, 0.09), wood, [0, 0.078, -w / 2 + 0.07 + i * (w - 0.14) / 6]); }
function wWall(o = {}) { const g = new THREE.Group(); wPallet(g); const box = M({ map: boxTex(), roughness: 0.85 }), top = flat(0xaeb0ab, { roughness: 0.55, metalness: 0.05 }), film = M({ map: filmTex(), transparent: true, roughness: 0.12, metalness: 0, depthWrite: false });
  const bx = (w, h, d, p) => g.add(boxM(w, h, d, [box, box, top, top, box, box], p));
  for (const [sx, sz] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) bx(0.44, 0.22, 0.44, [sx * 0.225, 0.19, sz * 0.225]); for (const [sx, sz] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) bx(0.43, 0.23, 0.43, [sx * 0.222, 0.415, sz * 0.222]);
  put(g, new THREE.BoxGeometry(0.92, 0.012, 0.92), top, [0, 0.554, 0]); const nofilm = new THREE.MeshBasicMaterial({ visible: false }); const f = new THREE.Mesh(new THREE.BoxGeometry(0.935, 0.47, 0.935), [film, film, nofilm, nofilm, film, film]); f.position.set(0, 0.315, 0); f.renderOrder = 3; g.add(f);
  for (const y of [0.2, 0.42]) put(g, new THREE.BoxGeometry(0.945, 0.025, 0.945), M({ color: 0xe6e9ea, transparent: true, opacity: 0.45, roughness: 0.2, depthWrite: false }), [0, y, 0], [0, 0, 0], null, { cast: false });
  return g; }
function wCage(o = {}) { const g = new THREE.Group(); const st = flat(0x7f8586, { metalness: 0.7, roughness: 0.4 }), sack = M({ color: 0xbdb7a6, roughness: 0.95 }), lid = flat(0x9fa3a1, { metalness: 0.5 });
  put(g, RB(0.9, 0.06, 0.9, 0.01), st, [0, 0.07, 0]); for (const [sx, sz] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) put(g, new THREE.BoxGeometry(0.04, 0.5, 0.04), st, [sx * 0.43, 0.32, sz * 0.43]);
  const mesh = ctex('wpMesh', 128, 128, (x, W, H) => { x.clearRect(0, 0, W, H); x.strokeStyle = 'rgba(150,158,162,0.95)'; x.lineWidth = 3; for (let i = 0; i <= W; i += 16) { x.beginPath(); x.moveTo(i, 0); x.lineTo(i, H); x.stroke(); x.beginPath(); x.moveTo(0, i); x.lineTo(W, i); x.stroke(); } }, { rep: [3, 2] });
  const mm = M({ map: mesh, transparent: true, alphaTest: 0.3, metalness: 0.6, roughness: 0.4, side: THREE.DoubleSide });
  for (const [px, pz, ry] of [[-0.43, 0, PI / 2], [0.43, 0, PI / 2], [0, 0.43, 0], [0, -0.43, 0]]) put(g, new THREE.PlaneGeometry(0.86, 0.46), mm, [px, 0.32, pz], [0, ry, 0], null, { cast: false });
  for (let i = 0; i < 4; i++) put(g, new THREE.SphereGeometry(0.21, 14, 10), sack, [(i % 2 - 0.5) * 0.4, 0.26, ((i >> 1) - 0.5) * 0.4], [0, 0, 0], [1, 0.75, 1]);
  put(g, RB(0.92, 0.03, 0.92, 0.01), lid, [0, 0.545, 0]); return g; }
function wChannel(len) { const g = shell(len, 0.24, 0x3a3d3d, 0x222424); const rail = flat(0x9aa0a2, { metalness: 0.85, roughness: 0.3 }), sl = paint(0x3d3a33, { metalness: 0.05, roughness: 0.9 });
  for (let i = 0; i < Math.round(len * 3); i++) put(g, new THREE.BoxGeometry(0.1, 0.04, 0.7), sl, [-len / 2 + 0.17 + i * (len - 0.34) / Math.max(1, Math.round(len * 3) - 1), -0.21, 0]);
  for (const s of [-1, 1]) { put(g, new THREE.BoxGeometry(len - 0.06, 0.05, 0.035), rail, [0, -0.17, s * 0.22]); put(g, new THREE.BoxGeometry(len - 0.06, 0.012, 0.07), rail, [0, -0.19, s * 0.22]); } return g; }
// vagon geçiş kapısı: oluklu sac sürgü kapı, kauçuk körük çerçevesi, küçük pencere
function wGangway({ w = 0.9, h = 1.2, open = 0.55, lamp = null, sign = null } = {}) { const g = new THREE.Group(); const fr = flat(0x3f4446, { metalness: 0.5 }), rub = M({ color: 0x1b1c1d, roughness: 0.9 });
  const corr = ctex('wpCorr', 128, 128, (x, W, H) => { for (let i = 0; i < W; i++) { const t = (i % 16) / 16; const v = t < 0.5 ? 150 + t * 60 : 210 - (t - 0.5) * 100; x.fillStyle = `rgb(${v * 0.62 | 0},${v * 0.66 | 0},${v * 0.66 | 0})`; x.fillRect(i, 0, 1, H); } x.fillStyle = 'rgba(60,40,25,0.25)'; x.fillRect(0, H - 18, W, 18); }, { rep: [2, 1] });
  for (const s of [-1, 1]) put(g, new THREE.BoxGeometry(0.08, h + 0.08, 0.14), fr, [s * (w / 2 + 0.04), (h + 0.08) / 2, 0]); put(g, new THREE.BoxGeometry(w + 0.16, 0.09, 0.14), fr, [0, h + 0.08, 0]);
  for (let i = 0; i < 4; i++) for (const s of [-1, 1]) put(g, new THREE.BoxGeometry(0.03, h, 0.05), rub, [s * (w / 2 + 0.1 + i * 0.022), h / 2, -0.04 - i * 0.02]);
  const dh = h * (1 - open * 0.92); const door = put(g, new THREE.BoxGeometry(w * 0.98, dh, 0.03), M({ map: corr, metalness: 0.6, roughness: 0.45 }), [0, h - dh / 2, 0.05]);
  if (dh > 0.3) { put(g, new THREE.PlaneGeometry(0.2, 0.14), M({ color: 0x1d2a2e, roughness: 0.1, metalness: 0.4 }), [0, h - 0.15, 0.067], [0, 0, 0], null, { cast: false }); }
  put(g, new THREE.BoxGeometry(w, 0.02, 0.2), flat(0x6b6f70, { metalness: 0.6 }), [0, 0.01, 0.02]); lamps(g, w, h, lamp); signPlate(g, w, h, sign); return g; }
KIT.WAYPOINT = { wall: wWall, wall2: wCage, bridge: (o = {}) => { const g = new THREE.Group(); const f = KIT.EDDY.bridge(o); if (o.dir === 'z') f.rotation.y = PI / 2; g.add(f); return g; }, door: wGangway, channel: wChannel };
// TAMPON (WAYPOINT imzası): paletli ağır gövde, önde iki yaylı tampon başlığı ve kiriş; iter
function buffer(o = {}) { const g = new THREE.Group(); base(g, 0.4, o.dim); const r = new THREE.Group(); r.position.y = 0.06; g.add(r); const c = MC(); tracks(r, c, 0.25, 0.62);
  put(r, RB(0.46, 0.24, 0.56, 0.04), c.body, [0, 0.34, -0.02]); put(r, RB(0.5, 0.06, 0.12, 0.02), c.detail, [0, 0.36, 0.28]); const ch = flat(0xb7bdc0, { metalness: 0.85, roughness: 0.3 });
  for (const s of [-1, 1]) { cylZ(r, 0.035, 0.18, c.shadow, [s * 0.15, 0.36, 0.38], 14); for (let i = 0; i < 4; i++) put(r, new THREE.TorusGeometry(0.042, 0.009, 6, 16), ch, [s * 0.15, 0.36, 0.33 + i * 0.03]); cylZ(r, 0.1, 0.035, c.shadow, [s * 0.15, 0.36, 0.48], 26); cylZ(r, 0.085, 0.01, ch, [s * 0.15, 0.36, 0.5], 26); }
  put(r, RB(0.34, 0.2, 0.3, 0.03), c.side, [0, 0.56, -0.1]); eyeHead(r, c, 0.71, 0.112, 0.24); g.scale.setScalar(0.92); return g; }
SIG.buffer = buffer;

// =====================================================================================================
// HALCYON · YÜZER MADEN PLATFORMU — duvar: baklava sac kızak üstünde yedek parça kasaları; çeşit: kablo makarası; kanal: ızgara altında deniz
// =====================================================================================================
const diamondTex = () => ctex('hDiamond', 256, 256, (x, W, H) => { x.fillStyle = '#969c9b'; x.fillRect(0, 0, W, H); for (let j = 0; j < 16; j++) for (let i = 0; i < 16; i++) { const cx = i * 16 + (j % 2) * 8 + 4, cy = j * 16 + 6; x.save(); x.translate(cx, cy); x.rotate((j % 2 ? -1 : 1) * 0.7); x.fillStyle = 'rgba(255,255,255,0.22)'; x.fillRect(-5, -1.5, 10, 3); x.fillStyle = 'rgba(0,0,0,0.25)'; x.fillRect(-5, 1.5, 10, 1.5); x.restore(); } const r = rng(3); for (let i = 0; i < 60; i++) { x.fillStyle = `rgba(110,70,40,${0.05 + r() * 0.08})`; x.fillRect(r() * W, r() * H, 8 + r() * 30, 4 + r() * 10); } }, { rep: [1, 1] });
const crateTex = (key, col) => ctex(key, 128, 128, (x, W, H) => { x.fillStyle = col; x.fillRect(0, 0, W, H); x.strokeStyle = 'rgba(0,0,0,0.45)'; x.lineWidth = 6; x.strokeRect(3, 3, W - 6, H - 6); x.lineWidth = 3; x.beginPath(); x.moveTo(0, H / 2); x.lineTo(W, H / 2); x.stroke(); x.fillStyle = 'rgba(235,232,220,0.9)'; x.fillRect(16, 16, 46, 14); x.fillStyle = 'rgba(30,30,30,0.85)'; for (let k = 0; k < 3; k++) x.fillRect(20, 19 + k * 4, 30, 2); });
function hSkid(g, w = 0.94) { const fr = flat(0x41464a, { metalness: 0.6 }), dp = M({ map: diamondTex(), metalness: 0.75, roughness: 0.4 }); for (const s of [-1, 1]) put(g, new THREE.BoxGeometry(w, 0.07, 0.07), fr, [0, 0.035, s * (w / 2 - 0.04)]); put(g, new THREE.BoxGeometry(w, 0.02, w), dp, [0, 0.08, 0]); for (const [sx, sz] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) put(g, new THREE.CylinderGeometry(0.02, 0.02, 0.03, 6), flat(0xb5b9bb, { metalness: 0.9 }), [sx * 0.42, 0.095, sz * 0.42]); }
function hWall(o = {}) { const g = new THREE.Group(); hSkid(g); const cA = M({ map: crateTex('hcA', '#5f6a5b'), roughness: 0.6, metalness: 0.3 }), cB = M({ map: crateTex('hcB', '#6e6a5f'), roughness: 0.6, metalness: 0.3 }), top = M({ map: diamondTex(), metalness: 0.75, roughness: 0.42 });
  g.add(boxM(0.9, 0.22, 0.42, [cA, cA, top, top, cA, cA], [0, 0.2, -0.235])); g.add(boxM(0.42, 0.22, 0.44, [cB, cB, top, top, cB, cB], [-0.235, 0.2, 0.22])); g.add(boxM(0.42, 0.22, 0.44, [cA, cA, top, top, cA, cA], [0.235, 0.2, 0.22]));
  put(g, new THREE.BoxGeometry(0.9, 0.24, 0.9), M({ color: 0x646a69, metalness: 0.55, roughness: 0.45 }), [0, 0.43, 0]); put(g, new THREE.BoxGeometry(0.93, 0.018, 0.93), top, [0, 0.551, 0]);
  const strap = flat(0x8a8f86, { metalness: 0.1, roughness: 0.7 }); for (const s of [-0.25, 0.25]) { put(g, new THREE.BoxGeometry(0.02, 0.5, 0.935), strap, [s, 0.31, 0]); put(g, new THREE.BoxGeometry(0.935, 0.5, 0.02), strap, [0, 0.31, s]); }
  return g; }
function hReel(o = {}) { const g = new THREE.Group(); hSkid(g); const fl = flat(0x667070, { metalness: 0.5 }), cab = M({ color: 0x6b706e, roughness: 0.7 }); for (const s of [-1, 1]) { const d = put(g, new THREE.CylinderGeometry(0.4, 0.4, 0.05, 32), fl, [0, 0.5, s * 0.36], [PI / 2, 0, 0]); }
  put(g, new THREE.CylinderGeometry(0.33, 0.33, 0.66, 32), cab, [0, 0.5, 0], [PI / 2, 0, 0]); for (let i = 0; i < 6; i++) put(g, new THREE.TorusGeometry(0.335, 0.012, 6, 32), M({ color: 0x575c5a, roughness: 0.6 }), [0, 0.5, -0.27 + i * 0.11]);
  put(g, RB(0.2, 0.42, 0.06, 0.01), flat(0x41464a, { metalness: 0.6 }), [0, 0.3, 0.42]); put(g, RB(0.2, 0.42, 0.06, 0.01), flat(0x41464a, { metalness: 0.6 }), [0, 0.3, -0.42]); return g; }
function hChannel(len) { const g = shell(len, 0.3, 0x343a39, 0x0f2427); const sea = ctex('hSea', 256, 128, (x, W, H) => { x.fillStyle = '#16343a'; x.fillRect(0, 0, W, H); const r = rng(4); x.strokeStyle = 'rgba(200,230,228,0.35)'; x.lineWidth = 2; for (let i = 0; i < 40; i++) { const cx = r() * W, cy = r() * H; x.beginPath(); x.ellipse(cx, cy, 6 + r() * 20, 3 + r() * 5, 0, 0, PI * (1 + r())); x.stroke(); } }, { rep: [len, 1] });
  put(g, new THREE.PlaneGeometry(len - 0.1, 0.84), M({ map: sea, roughness: 0.1, metalness: 0.3 }), [0, -0.2, 0], [-PI / 2, 0, 0], null, { cast: false });
  const grate = ctex('hGrate', 128, 128, (x, W, H) => { x.clearRect(0, 0, W, H); x.fillStyle = 'rgba(120,128,128,1)'; for (let i = 0; i < W; i += 12) x.fillRect(i, 0, 4, H); for (let j = 0; j < H; j += 32) x.fillRect(0, j, W, 3); }, { rep: [len * 2, 2] });
  put(g, new THREE.PlaneGeometry(len - 0.06, 0.88), M({ map: grate, transparent: true, alphaTest: 0.4, metalness: 0.7, roughness: 0.4, side: THREE.DoubleSide }), [0, -0.02, 0], [-PI / 2, 0, 0], null, { cast: false }); return g; }
// hava geçirmez güverte kapısı: dikdörtgen çelik kapı, altı mandal, yuvarlak lomboz
function hDoor({ w = 0.9, h = 1.2, open = 0.55, lamp = null, sign = null } = {}) { const g = new THREE.Group(); const fr = flat(0x50585a, { metalness: 0.6 }), dr = flat(0x6b7475, { metalness: 0.55, roughness: 0.4 }), dk = flat(0x22282a, { metalness: 0.5 });
  for (const s of [-1, 1]) put(g, new THREE.BoxGeometry(0.1, h + 0.1, 0.16), fr, [s * (w / 2 + 0.05), (h + 0.1) / 2, 0]); put(g, new THREE.BoxGeometry(w + 0.2, 0.1, 0.16), fr, [0, h + 0.05, 0]);
  const pv = new THREE.Group(); pv.position.set(-w / 2, 0, 0.09); pv.rotation.y = -open * 1.6; g.add(pv); put(pv, RB(w, h * 0.96, 0.05, 0.03), dr, [w / 2, h * 0.49, 0]);
  for (const [px, py] of [[0.06, 0.2], [0.06, h * 0.5], [0.06, h * 0.82], [w - 0.06, 0.2], [w - 0.06, h * 0.5], [w - 0.06, h * 0.82]]) put(pv, RB(0.07, 0.025, 0.04, 0.008), dk, [px, py, 0.035]);
  cylZ(pv, 0.085, 0.03, dk, [w / 2, h * 0.68, 0.03], 24); cylZ(pv, 0.065, 0.032, M({ color: 0x17262a, roughness: 0.08, metalness: 0.5 }), [w / 2, h * 0.68, 0.032], 24);
  put(g, new THREE.BoxGeometry(w + 0.1, 0.03, 0.22), dk, [0, 0.015, 0]); lamps(g, w, h, lamp); signPlate(g, w, h, sign, 0.13, 0.14); return g; }
KIT.HALCYON = { wall: hWall, wall2: hReel, door: hDoor, channel: hChannel };
// ÇAPA ROBOTU (HALCYON imzası): güverteye kelepçeli, sırtında çapa ve zincir; kaymaz
function anchorBot(o = {}) { const g = new THREE.Group(); base(g, 0.4, o.dim); const r = new THREE.Group(); r.position.y = 0.06; g.add(r); const c = MC(); const ch = flat(0x2a2c2e, { metalness: 0.85, roughness: 0.35 });
  for (const [sx, sz] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) { put(r, RB(0.12, 0.1, 0.12, 0.02), c.shadow, [sx * 0.24, 0.07, sz * 0.24]); put(r, new THREE.CylinderGeometry(0.03, 0.03, 0.14, 10), c.side, [sx * 0.2, 0.15, sz * 0.2]); }
  put(r, RB(0.44, 0.3, 0.44, 0.05), c.body, [0, 0.33, 0]); put(r, RB(0.46, 0.03, 0.46, 0.01), c.detail, [0, 0.49, 0]); eyeHead(r, c, 0.58);
  const an = new THREE.Group(); an.position.set(0, 0.62, -0.2); an.rotation.x = -0.35; r.add(an); put(an, new THREE.CylinderGeometry(0.025, 0.025, 0.5, 10), ch, [0, 0.12, 0]); put(an, new THREE.TorusGeometry(0.05, 0.015, 8, 16), ch, [0, 0.38, 0]);
  put(an, new THREE.TorusGeometry(0.2, 0.025, 8, 24, PI), ch, [0, -0.08, 0], [PI, 0, 0]); for (const s of [-1, 1]) put(an, new THREE.ConeGeometry(0.05, 0.1, 4), ch, [s * 0.2, -0.05, 0], [0, 0, s * 0.6]); put(an, RB(0.28, 0.04, 0.04, 0.01), ch, [0, 0.27, 0]);
  for (let i = 0; i < 6; i++) put(r, new THREE.TorusGeometry(0.03, 0.01, 6, 12), ch, [0.12 + i * 0.03, 0.08, -0.28 - i * 0.015], [i % 2 ? PI / 2 : 0, 0, 0]); g.scale.setScalar(0.92); return g; }
SIG.anchorBot = anchorBot;

// =====================================================================================================
// PARAGON · OTOMOBİL FABRİKASI — duvar: tel kafes parça kasaları (jant, kapı); çeşit: kızak üstünde ham kaporta; kanal: kablo zinciri; kapı: hızlı sarmal kapı
// kural: zemine cıvatalı kaynak kolu (o.dir: 0 doğu, 1 güney, 2 batı, 3 kuzey); imza: montajcı; hurda
// =====================================================================================================
function pStillage(g, y0, hgt, fill) { const st = flat(0x6f7774, { metalness: 0.7, roughness: 0.4 }); for (const [sx, sz] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) put(g, new THREE.BoxGeometry(0.045, hgt, 0.045), st, [sx * 0.445, y0 + hgt / 2, sz * 0.445]);
  put(g, new THREE.BoxGeometry(0.93, 0.035, 0.93), st, [0, y0 + 0.018, 0]); const mesh = ctex('pMesh', 128, 128, (x, W, H) => { x.clearRect(0, 0, W, H); x.strokeStyle = 'rgba(140,148,146,0.95)'; x.lineWidth = 3; for (let i = 0; i <= W; i += 21) { x.beginPath(); x.moveTo(i, 0); x.lineTo(i, H); x.stroke(); } for (let j = 0; j <= H; j += 21) { x.beginPath(); x.moveTo(0, j); x.lineTo(W, j); x.stroke(); } }, { rep: [2, 1] });
  const mm = M({ map: mesh, transparent: true, alphaTest: 0.3, metalness: 0.6, roughness: 0.45, side: THREE.DoubleSide }); for (const [px, pz, ry] of [[-0.445, 0, PI / 2], [0, 0.445, 0]]) put(g, new THREE.PlaneGeometry(0.89, hgt - 0.04), mm, [px, y0 + hgt / 2 + 0.02, pz], [0, ry, 0], null, { cast: false });
  for (const [px, pz, ry] of [[0.445, 0, PI / 2], [0, -0.445, 0]]) put(g, new THREE.PlaneGeometry(0.89, hgt - 0.04), flat(0x4b524f, { metalness: 0.5 }), [px, y0 + hgt / 2 + 0.02, pz], [0, ry, 0], null, { cast: false }); fill(g, y0); }
function pWall(o = {}) { const g = new THREE.Group(); const tire = M({ color: 0x1b1c1d, roughness: 0.85 }), rim = flat(0xb7b7b8, { metalness: 0.85, roughness: 0.3 }), panel = flat(0xa9ada9, { metalness: 0.35, roughness: 0.45 }), top = flat(0x979d9a, { metalness: 0.55, roughness: 0.4 });
  pStillage(g, 0.0, 0.27, (gg, y0) => { for (const [px, pz] of [[-0.22, -0.22], [0.22, -0.22], [-0.22, 0.22], [0.22, 0.22]]) for (let k = 0; k < 3; k++) { put(gg, new THREE.CylinderGeometry(0.19, 0.19, 0.055, 22), rim, [px, y0 + 0.065 + k * 0.065, pz]); put(gg, new THREE.CylinderGeometry(0.06, 0.06, 0.058, 12), tire, [px, y0 + 0.065 + k * 0.065, pz]); } });
  pStillage(g, 0.27, 0.27, (gg, y0) => { for (let i = 0; i < 5; i++) put(gg, RB(0.8, 0.22, 0.03, 0.02), panel, [0, y0 + 0.13, -0.32 + i * 0.16], [0, 0, 0]); });
  put(g, new THREE.BoxGeometry(0.94, 0.016, 0.94), top, [0, 0.552, 0]); return g; }
function pBody(o = {}) { const g = new THREE.Group(); const skid = flat(0x3a3f42, { metalness: 0.6 }), biw = flat(0xa9ada8, { metalness: 0.45, roughness: 0.4 }), dk = flat(0x2a2d2f, { metalness: 0.4 });
  for (const s of [-1, 1]) put(g, new THREE.BoxGeometry(0.94, 0.06, 0.07), skid, [0, 0.03, s * 0.3]); for (const x0 of [-0.3, 0.3]) put(g, new THREE.BoxGeometry(0.07, 0.12, 0.66), skid, [x0, 0.09, 0]);
  put(g, RB(0.92, 0.18, 0.62, 0.05, 3), biw, [0, 0.24, 0]); put(g, RB(0.52, 0.2, 0.58, 0.06, 3), biw, [-0.04, 0.42, 0]); for (const s of [-1, 1]) { put(g, new THREE.PlaneGeometry(0.16, 0.13), dk, [-0.12 + 0.0, 0.43, s * 0.291], [0, s < 0 ? PI : 0, 0], null, { cast: false }); put(g, new THREE.PlaneGeometry(0.16, 0.13), dk, [0.08, 0.43, s * 0.291], [0, s < 0 ? PI : 0, 0], null, { cast: false }); }
  for (const [px, pz] of [[-0.3, 0.31], [0.3, 0.31], [-0.3, -0.31], [0.3, -0.31]]) put(g, new THREE.CylinderGeometry(0.1, 0.1, 0.02, 20), dk, [px, 0.2, pz], [PI / 2, 0, 0]); return g; }
function pChannel(len) { const g = shell(len, 0.24, 0x35393a, 0x202223); const link = M({ color: 0x1c1d1f, roughness: 0.6 }), cab = [0x6d7a80, 0x8a8f91, 0x3c4042].map((c) => M({ color: c, roughness: 0.6 }));
  for (let i = 0; i < Math.round(len * 8); i++) put(g, RB(0.1, 0.07, 0.2, 0.015), link, [-len / 2 + 0.07 + i * 0.125, -0.12, 0.05]);
  [0.17, 0.21, 0.25].forEach((zz, k) => put(g, new THREE.CylinderGeometry(0.012, 0.012, len - 0.1, 8), cab[k], [0, -0.07, zz - 0.21 + 0.05], [0, 0, PI / 2])); return g; }
function pDoor({ w = 0.9, h = 1.2, open = 0.55, lamp = null, sign = null } = {}) { const g = new THREE.Group(); const hzT = ctex('pHz', 64, 256, (x, W, H) => { x.fillStyle = '#C9A227'; x.fillRect(0, 0, W, H); x.fillStyle = '#16130F'; for (let i = -2; i < 14; i++) { x.beginPath(); x.moveTo(0, i * 24); x.lineTo(W, i * 24 + 30); x.lineTo(W, i * 24 + 42); x.lineTo(0, i * 24 + 12); x.closePath(); x.fill(); } }, { rep: [1, 2] });
  const post = M({ map: hzT, roughness: 0.6 }); for (const s of [-1, 1]) put(g, new THREE.BoxGeometry(0.09, h + 0.12, 0.12), post, [s * (w / 2 + 0.045), (h + 0.12) / 2, 0]); put(g, RB(w + 0.2, 0.16, 0.2, 0.03), flat(0x3d4244, { metalness: 0.5 }), [0, h + 0.1, -0.01]);
  const dh = h * (1 - open * 0.92); put(g, new THREE.BoxGeometry(w, dh, 0.02), M({ color: 0x40464a, roughness: 0.55, metalness: 0.1 }), [0, h - dh / 2, 0.02]); for (let i = 0; i < Math.floor(dh / 0.12); i++) put(g, new THREE.BoxGeometry(w, 0.012, 0.025), M({ color: 0x2a2e31, roughness: 0.6 }), [0, h - 0.06 - i * 0.12, 0.03]);
  if (dh > 0.2) put(g, new THREE.PlaneGeometry(w * 0.7, 0.08), M({ color: 0x9fb0b6, roughness: 0.1, transparent: true, opacity: 0.6 }), [0, h - dh * 0.4, 0.032], [0, 0, 0], null, { cast: false });
  put(g, new THREE.BoxGeometry(w + 0.1, 0.02, 0.18), flat(0x585d5f, { metalness: 0.6 }), [0, 0.01, 0.02]); lamps(g, w, h, lamp, 0.3); signPlate(g, w, h, sign, 0.13, 0.22); return g; }
KIT.PARAGON = { wall: pWall, wall2: pBody, door: pDoor, channel: pChannel };
// kaynak kolu: cıvatalı kaide (sarı-siyah halka), döner gövde, iki kol, bilek ve kaynak tabancası; tabanca önündeki karenin üstünde
function robotArm(o = {}) { const g = new THREE.Group(); const bodyM = flat(0xd6d9d5, { metalness: 0.25, roughness: 0.4 }), joint = flat(0x2a2d30, { metalness: 0.6, roughness: 0.4 }), st = flat(0x8b9193, { metalness: 0.8, roughness: 0.3 });
  const hzT = ctex('pHzRing', 512, 64, (x, W, H) => { x.fillStyle = '#C9A227'; x.fillRect(0, 0, W, H); x.fillStyle = '#16130F'; for (let i = -2; i < 26; i++) { x.beginPath(); x.moveTo(i * 22, H); x.lineTo(i * 22 + 11, H); x.lineTo(i * 22 + 31, 0); x.lineTo(i * 22 + 20, 0); x.closePath(); x.fill(); } });
  put(g, new THREE.CylinderGeometry(0.4, 0.42, 0.04, 40), joint, [0, 0.02, 0]); put(g, new THREE.CylinderGeometry(0.405, 0.405, 0.035, 40, 1, true), M({ map: hzT, roughness: 0.6, side: THREE.DoubleSide }), [0, 0.03, 0]);
  for (let i = 0; i < 8; i++) { const a = (i / 8) * PI * 2; put(g, new THREE.CylinderGeometry(0.018, 0.018, 0.03, 6), st, [Math.cos(a) * 0.33, 0.055, Math.sin(a) * 0.33]); }
  const yaw = new THREE.Group(); yaw.position.y = 0.04; yaw.rotation.y = -(o.dir || 0) * (PI / 2); yaw.scale.setScalar(o.s ?? 1.3); g.add(yaw); // 0: +x (doğu)
  put(yaw, new THREE.CylinderGeometry(0.2, 0.24, 0.22, 28), bodyM, [0, 0.11, 0]); put(yaw, RB(0.3, 0.2, 0.28, 0.05), bodyM, [0.02, 0.3, 0]); cylZ(yaw, 0.09, 0.32, joint, [0.05, 0.36, 0], 24);
  const sh = new THREE.Group(); sh.position.set(0.05, 0.36, 0); sh.rotation.z = -0.2; yaw.add(sh); put(sh, RB(0.13, 0.62, 0.15, 0.05), bodyM, [0, 0.3, 0]); cylZ(sh, 0.075, 0.24, joint, [0, 0.6, 0], 22);
  const el = new THREE.Group(); el.position.set(0, 0.6, 0); el.rotation.z = -1.75; sh.add(el); put(el, RB(0.1, 0.56, 0.11, 0.04), bodyM, [0, 0.28, 0]); cylZ(el, 0.05, 0.16, joint, [0, 0.56, 0], 18);
  const wr = new THREE.Group(); wr.position.set(0, 0.56, 0); wr.rotation.z = -0.85; el.add(wr); put(wr, new THREE.CylinderGeometry(0.035, 0.045, 0.14, 14), joint, [0, 0.07, 0]); put(wr, RB(0.08, 0.12, 0.1, 0.02), st, [0, 0.17, 0]);
  put(wr, new THREE.CylinderGeometry(0.014, 0.02, 0.16, 10), st, [0.04, 0.28, 0], [0, 0, -0.5]); put(wr, new THREE.SphereGeometry(0.016, 8, 6), flat(0xd8b46a, { metalness: 0.8 }), [0.08, 0.35, 0]);
  { const c = cnv(64, 64), x = c.getContext('2d'); x.fillStyle = '#C9A227'; x.fillRect(0, 0, 64, 64); x.fillStyle = '#16130F'; x.beginPath(); x.moveTo(32, 8); x.lineTo(58, 54); x.lineTo(6, 54); x.closePath(); x.fill(); x.fillStyle = '#C9A227'; x.fillRect(29, 24, 6, 18); x.fillRect(29, 45, 6, 5);
    put(yaw, new THREE.PlaneGeometry(0.11, 0.11), M({ map: tex(c), roughness: 0.6 }), [0.02, 0.3, 0.141], [0, 0, 0], null, { cast: false }); }
  return g; }
// hurda: devrilen makineden kalan yığın (tekerlek, plaka, kopuk kablo, sönük göz)
function scrap(o = {}) { const g = new THREE.Group(); const c = MC(); const dead = M({ color: 0x3a1210, roughness: 0.5 }), r = rng(o.seed || 11);
  for (let i = 0; i < 7; i++) put(g, RB(0.12 + r() * 0.18, 0.03 + r() * 0.03, 0.1 + r() * 0.16, 0.01), [c.body, c.side, c.shadow][i % 3], [(r() - 0.5) * 0.5, 0.03 + r() * 0.06, (r() - 0.5) * 0.5], [r() * 0.5, r() * PI, r() * 0.5]);
  for (let i = 0; i < 2; i++) put(g, new THREE.CylinderGeometry(0.075, 0.075, 0.07, 18), c.rubber, [(r() - 0.5) * 0.4, 0.05, (r() - 0.5) * 0.4], [PI / 2 + r(), r(), 0]);
  put(g, RB(0.2, 0.11, 0.16, 0.03), c.side, [0.05, 0.08, 0.1], [0.3, 0.6, 0.2]); put(g, RB(0.12, 0.02, 0.01, 0.005), dead, [0.06, 0.1, 0.18], [0.3, 0.6, 0.2], null, { cast: false });
  for (let i = 0; i < 3; i++) rod(g, [(r() - 0.5) * 0.3, 0.05, (r() - 0.5) * 0.3], [(r() - 0.5) * 0.5, 0.12 + r() * 0.1, (r() - 0.5) * 0.5], 0.008, M({ color: [0x6d7a80, 0x8a8f91, 0x3c4042][i], roughness: 0.6 }));
  return g; }
RULE.robotArm = robotArm; RULE.scrap = scrap;
// MONTAJCI (PARAGON imzası): iki kaynak kollu gövde, sırtında parça hunisi; hurdadan dron kurar
function assembler(o = {}) { const g = new THREE.Group(); base(g, 0.38, o.dim); const r = new THREE.Group(); r.position.y = 0.06; g.add(r); const c = MC(); wheels(r, c);
  put(r, RB(0.46, 0.13, 0.5, 0.03), c.shadow, [0, 0.18, 0]); put(r, RB(0.4, 0.36, 0.36, 0.04, 3), c.body, [0, 0.43, -0.02]); put(r, new THREE.PlaneGeometry(0.22, 0.09), c.vent, [0, 0.36, 0.161]); put(r, RB(0.4, 0.025, 0.36, 0.01), c.detail, [0, 0.62, -0.02]); eyeHead(r, c, 0.71);
  // parça hunisi (içinde hurda) ve iki kaynak kolu (omuz, piston, ön kol, tabanca)
  const hop = new THREE.Group(); hop.position.set(0, 0.74, -0.2); r.add(hop); put(hop, new THREE.CylinderGeometry(0.17, 0.09, 0.2, 4, 1, true), M({ ...c.side, side: THREE.DoubleSide }), [0, 0, 0], [0, PI / 4, 0]); put(hop, new THREE.CylinderGeometry(0.175, 0.175, 0.02, 4, 1, true), c.steel, [0, 0.1, 0], [0, PI / 4, 0]);
  for (const [px, pz, ry] of [[-0.04, 0.02, 0.4], [0.05, -0.03, 1.1], [0.0, 0.05, 2.2]]) put(hop, RB(0.09, 0.03, 0.06, 0.01), [c.bodyP, c.sideP, c.detail][Math.round(ry) % 3], [px, 0.07, pz], [0.3, ry, 0.2]);
  for (const s of [-1, 1]) { const a = new THREE.Group(); a.position.set(s * 0.24, 0.5, 0.06); a.rotation.set(-0.55, 0, s * 0.22); r.add(a); put(a, new THREE.SphereGeometry(0.05, 14, 10), c.shadow, [0, 0, 0]);
    put(a, RB(0.055, 0.055, 0.24, 0.012), c.side, [0, 0, 0.12]); put(a, new THREE.CylinderGeometry(0.01, 0.01, 0.2, 8), c.chrome, [s * 0.035, 0.03, 0.11], [PI / 2, 0, 0]); put(a, new THREE.SphereGeometry(0.035, 12, 8), c.shadow, [0, 0, 0.25]);
    const f = new THREE.Group(); f.position.set(0, 0, 0.25); f.rotation.x = 0.7; a.add(f); put(f, RB(0.04, 0.04, 0.16, 0.01), c.sideP, [0, 0, 0.08]); put(f, new THREE.CylinderGeometry(0.012, 0.02, 0.09, 10), c.steel, [0, -0.01, 0.2], [PI / 2, 0, 0]); put(f, new THREE.CylinderGeometry(0.016, 0.012, 0.025, 10), c.detail, [0, -0.01, 0.255], [PI / 2, 0, 0]); }
  g.scale.setScalar(0.92); return g; }
SIG.assembler = assembler;

// =====================================================================================================
// MARS · YÖRÜNGE İSTASYONU (öneri) — duvar: kayışlı sert kasalar + ağ altında kargo torbaları; çeşit: modül paneli (kapitone yalıtım, tutunma rayı);
// köprü: kargo ağı; kanal: esnek hava kanalı ve kablo demeti; kapı: hava kilidi (dairesel kapak, basınç lambası); çekirdek (2×2); süzülen moloz
// =====================================================================================================
const bagTex = () => ctex('mBag', 256, 128, (x, W, H) => { x.fillStyle = '#c9c4b4'; x.fillRect(0, 0, W, H); x.strokeStyle = 'rgba(90,86,74,0.5)'; x.lineWidth = 2; for (let i = 0; i < W; i += 24) { x.beginPath(); x.moveTo(i, 0); x.lineTo(i, H); x.stroke(); } x.fillStyle = 'rgba(40,40,40,0.75)'; x.fillRect(18, 20, 60, 10); x.fillRect(18, 36, 40, 6); x.fillStyle = 'rgba(230,228,220,0.9)'; x.fillRect(150, 16, 80, 40); x.fillStyle = 'rgba(40,40,40,0.8)'; x.font = '700 22px "IBM Plex Mono"'; x.fillText('CTB-4', 156, 44); });
const quiltTex = () => ctex('mQuilt', 256, 256, (x, W, H) => { x.fillStyle = '#d6d6cf'; x.fillRect(0, 0, W, H); for (let j = 0; j < 4; j++) for (let i = 0; i < 4; i++) { const g2 = x.createRadialGradient(i * 64 + 32, j * 64 + 32, 4, i * 64 + 32, j * 64 + 32, 40); g2.addColorStop(0, 'rgba(255,255,255,0.25)'); g2.addColorStop(1, 'rgba(0,0,0,0.12)'); x.fillStyle = g2; x.fillRect(i * 64, j * 64, 64, 64); } x.strokeStyle = 'rgba(90,90,84,0.6)'; x.lineWidth = 2; for (let i = 0; i <= 4; i++) { x.beginPath(); x.moveTo(i * 64, 0); x.lineTo(i * 64, H); x.stroke(); x.beginPath(); x.moveTo(0, i * 64); x.lineTo(W, i * 64); x.stroke(); } });
function strapBox(g, w, h, d, p, col = 0xa9aca8) { const b = put(g, RB(w, h, d, 0.02), flat(col, { metalness: 0.15, roughness: 0.5 }), p); const s = M({ color: 0x3d4245, roughness: 0.8 }); put(g, new THREE.BoxGeometry(w + 0.012, 0.025, d + 0.012), s, [p[0], p[1], p[2]]); put(g, new THREE.BoxGeometry(0.025, h + 0.012, d + 0.012), s, [p[0], p[1], p[2]]); put(g, RB(0.05, 0.035, 0.02, 0.006), flat(0x9aa1a5, { metalness: 0.85 }), [p[0], p[1], p[2] + d / 2 + 0.008]); return b; }
function mWall(o = {}) { const g = new THREE.Group(); const rail = flat(0x7c8386, { metalness: 0.8, roughness: 0.3 });
  put(g, RB(0.94, 0.03, 0.94, 0.01), flat(0x3b4043, { metalness: 0.5 }), [0, 0.015, 0]); strapBox(g, 0.44, 0.24, 0.9, [-0.23, 0.155, 0], 0xb4b6b1); strapBox(g, 0.44, 0.24, 0.9, [0.23, 0.155, 0], 0x9fa3a0);
  const bag = M({ map: bagTex(), roughness: 0.95 }); for (const [px, pz] of [[-0.23, -0.22], [0.23, -0.22], [-0.23, 0.23], [0.23, 0.23]]) put(g, RB(0.43, 0.24, 0.42, 0.06, 3), bag, [px, 0.405, pz]);
  put(g, new THREE.BoxGeometry(0.93, 0.02, 0.93), flat(0xabada7, { metalness: 0.05, roughness: 0.85 }), [0, 0.548, 0]);
  const net = ctex('mNet', 128, 128, (x, W, H) => { x.clearRect(0, 0, W, H); x.strokeStyle = 'rgba(40,44,46,0.95)'; x.lineWidth = 3; for (let i = -W; i < 2 * W; i += 22) { x.beginPath(); x.moveTo(i, 0); x.lineTo(i + W, H); x.stroke(); x.beginPath(); x.moveTo(i + W, 0); x.lineTo(i, H); x.stroke(); } }, { rep: [2, 1] });
  const nm = M({ map: net, transparent: true, alphaTest: 0.35, roughness: 0.8, side: THREE.DoubleSide }); for (const [px, pz, ry] of [[-0.471, 0, PI / 2], [0, 0.471, 0]]) put(g, new THREE.PlaneGeometry(0.92, 0.26), nm, [px, 0.41, pz], [0, ry, 0], null, { cast: false }); put(g, new THREE.PlaneGeometry(0.92, 0.92), nm, [0, 0.56, 0], [-PI / 2, 0, 0], null, { cast: false });
  for (const s of [-1, 1]) rod(g, [-0.47, 0.06, s * 0.47], [0.47, 0.06, s * 0.47], 0.012, rail); return g; }
function mPanel(o = {}) { const g = new THREE.Group(); const q = M({ map: quiltTex(), roughness: 0.9 }), fr = flat(0x8a8f8f, { metalness: 0.6 }), top = flat(0xa6a9a4, { metalness: 0.35, roughness: 0.6 }), rail = flat(0x5b6163, { metalness: 0.7 });
  g.add(boxM(0.92, 0.53, 0.92, [q, q, top, top, q, q], [0, 0.28, 0])); put(g, new THREE.BoxGeometry(0.94, 0.02, 0.94), fr, [0, 0.55, 0]); put(g, new THREE.BoxGeometry(0.94, 0.025, 0.94), fr, [0, 0.015, 0]);
  for (const [px, pz, ry] of [[-0.47, 0, PI / 2], [0, 0.47, 0]]) { const rg = new THREE.Group(); rg.position.set(px, 0, pz); rg.rotation.y = ry; g.add(rg); rod(rg, [-0.32, 0.38, 0.03], [0.32, 0.38, 0.03], 0.013, rail); for (const sx of [-0.32, 0.32]) rod(rg, [sx, 0.38, 0.03], [sx, 0.38, 0.0], 0.011, rail);
    put(rg, RB(0.18, 0.12, 0.012, 0.01), flat(0x6f7476, { metalness: 0.4 }), [0.18, 0.18, 0.01]); put(rg, new THREE.PlaneGeometry(0.06, 0.03), M({ color: 0x1d2224, roughness: 0.3 }), [0.18, 0.21, 0.017], [0, 0, 0], null, { cast: false }); } return g; }
function mCase(o = {}) { const g = new THREE.Group(); put(g, RB(0.94, 0.03, 0.94, 0.01), flat(0x3b4043, { metalness: 0.5 }), [0, 0.015, 0]); strapBox(g, 0.9, 0.52, 0.9, [0, 0.29, 0], 0xa9aba6); return g; }
function mBridge(o = {}) { const g = new THREE.Group(); const along = (o.dir || 'x') === 'x'; const net = M({ color: 0x2e3234, roughness: 0.8, transparent: true, opacity: 0.85 }); const w = 0.12;
  for (let i = 0; i < 5; i++) put(g, new THREE.BoxGeometry(along ? w : 0.86, 0.012, along ? 0.86 : w), net, [0, 0.12 + i * 0.1, 0]); for (const s of [-0.3, 0, 0.3]) put(g, new THREE.BoxGeometry(along ? w : 0.012, 0.46, along ? 0.012 : w), net, [along ? 0 : s, 0.33, along ? s : 0]); return g; }
function mChannel(len) { const g = shell(len, 0.24, 0x363a3b, 0x1f2224); const duct = ctex('mDuct', 128, 64, (x, W, H) => { x.fillStyle = '#b9bcbd'; x.fillRect(0, 0, W, H); for (let i = 0; i < W; i += 8) { x.fillStyle = 'rgba(0,0,0,0.25)'; x.fillRect(i, 0, 2, H); x.fillStyle = 'rgba(255,255,255,0.35)'; x.fillRect(i + 2, 0, 1, H); } }, { rep: [len * 4, 1] });
  put(g, new THREE.CylinderGeometry(0.12, 0.12, len - 0.08, 18, 1, true), M({ map: duct, metalness: 0.7, roughness: 0.35 }), [0, -0.12, -0.14], [0, 0, PI / 2]); for (const [zz, c] of [[0.14, 0x1d1e1f], [0.2, 0x5d6466], [0.26, 0x2f3335]]) put(g, new THREE.CylinderGeometry(0.02, 0.02, len - 0.08, 8), M({ color: c, roughness: 0.6 }), [0, -0.19, zz], [0, 0, PI / 2]); return g; }
// hava kilidi: kare çerçevede dairesel kapak, el çarkı, basınç lambası; o.open → kapak yana açılmış
function mAirlock({ w = 0.9, h = 1.2, open = 0.55, lamp = null, sign = null } = {}) { const g = new THREE.Group(); const fr = flat(0x8c9192, { metalness: 0.6, roughness: 0.4 }), dk = flat(0x2c3133, { metalness: 0.5 }), hatch = flat(0xb9bcb8, { metalness: 0.45, roughness: 0.45 });
  const R = Math.min(w, h) * 0.42, cy = h * 0.5; const ring = new THREE.Shape(); ring.moveTo(-w / 2 - 0.08, 0); ring.lineTo(w / 2 + 0.08, 0); ring.lineTo(w / 2 + 0.08, h + 0.08); ring.lineTo(-w / 2 - 0.08, h + 0.08); ring.closePath(); const hole = new THREE.Path(); hole.absarc(0, cy, R, 0, PI * 2, true); ring.holes.push(hole);
  put(g, new THREE.ExtrudeGeometry(ring, { depth: 0.14, bevelEnabled: false, curveSegments: 40 }), fr, [0, 0, -0.07]); put(g, new THREE.TorusGeometry(R, 0.03, 10, 48), dk, [0, cy, 0.075]);
  for (let i = 0; i < 12; i++) { const a = (i / 12) * PI * 2; put(g, new THREE.SphereGeometry(0.014, 8, 6), flat(0xc9cdcf, { metalness: 0.9 }), [Math.cos(a) * (R + 0.06), cy + Math.sin(a) * (R + 0.06), 0.075]); }
  const pv = new THREE.Group(); pv.position.set(-R, cy, 0.1); pv.rotation.y = -open * 1.7; g.add(pv); put(pv, new THREE.CylinderGeometry(R - 0.01, R - 0.01, 0.06, 40), hatch, [R, 0, 0.03], [PI / 2, 0, 0]);
  put(pv, new THREE.TorusGeometry(R * 0.42, 0.018, 8, 28), dk, [R, 0, 0.07]); for (let i = 0; i < 3; i++) { const a = (i / 3) * PI * 2; rod(pv, [R, 0, 0.07], [R + Math.cos(a) * R * 0.42, Math.sin(a) * R * 0.42, 0.07], 0.012, dk); } cylZ(pv, 0.07, 0.012, M({ color: 0x1e2a30, roughness: 0.08, metalness: 0.5 }), [R, R * 0.55, 0.062], 20);
  put(g, RB(0.1, 0.1, 0.05, 0.01), dk, [w / 2 + 0.02, h + 0.0, 0.08]); const lc = open > 0.3 ? 0x46ff8c : 0xffb347; put(g, new THREE.SphereGeometry(0.035, 16, 10, 0, PI * 2, 0, PI / 2), M({ color: lc, emissive: lc, emissiveIntensity: 2.4, roughness: 0.3 }), [w / 2 + 0.02, h + 0.05, 0.08], [0, 0, 0], null, { cast: false });
  put(g, new THREE.BoxGeometry(w + 0.16, 0.02, 0.26), dk, [0, 0.01, 0]); lamps(g, w, h, lamp, 0.22); signPlate(g, w, h, sign, 0.13, 0.2); return g; }
// çekirdek (2×2): son YZ'nin çekirdeği — kafes çerçevede yüksek silindir, soğutma kanatçıkları, kırmızı yıldız mercek halkası, yere kablolar
function core(o = {}) { const g = new THREE.Group(); const stt = o.state || 'ok', hit = stt === 'hit', down = stt === 'down'; // Ek 3: çekirdeğin hâlleri sağlam · hasarlı · düştü
  const st = flat(0x8b9193, { metalness: 0.8, roughness: 0.3 }), dk = flat(0x24282b, { metalness: 0.6, roughness: 0.4 });
  const red = down ? M({ color: 0x2a1c1a, roughness: 0.6, metalness: 0.3 }) : M({ color: 0x5a0a06, emissive: 0xff2a18, emissiveIntensity: o.dim ? 0.6 : hit ? 1.4 : 3.2, roughness: 0.25 });
  put(g, new THREE.CylinderGeometry(0.92, 0.96, 0.08, 48), dk, [0, 0.04, 0]); put(g, new THREE.TorusGeometry(0.9, 0.03, 10, 64), down ? flat(0x2a1c1a) : M({ color: 0x6a120c, emissive: 0xff2a18, emissiveIntensity: hit ? 0.6 : 1.4, roughness: 0.4 }), [0, 0.085, 0], [PI / 2, 0, 0], null, { cast: false });
  put(g, new THREE.CylinderGeometry(0.42, 0.48, 1.5, 40), dk, [0, 0.83, 0]);
  for (let i = 0; i < 16; i++) { const a = (i / 16) * PI * 2; const bent = (down && i >= 3 && i <= 6) || (hit && i === 4); const fin = put(g, RB(0.05, 1.3, 0.16, 0.01), st, [Math.cos(a) * 0.5, 0.82, Math.sin(a) * 0.5], [0, -a, 0]); if (bent) { fin.rotation.z = down ? 0.45 : 0.25; fin.position.y = down ? 0.7 : 0.8; } }
  for (const y of [0.35, 1.25]) put(g, new THREE.TorusGeometry(0.58, 0.035, 10, 48), st, [0, y, 0], [PI / 2, 0, 0]);
  const lens = new THREE.Group(); lens.position.y = 0.82; g.add(lens); const skip = down ? [0, 2, 3, 5, 6] : hit ? [1, 5] : [];
  for (let i = 0; i < 8; i++) { if (skip.includes(i)) continue; const a = (i / 8) * PI * 2; const L = i % 2 ? 0.2 : 0.32; const m = put(lens, new THREE.ConeGeometry(0.05, L, 4), red, [Math.cos(a) * (0.62 + L / 2), 0, Math.sin(a) * (0.62 + L / 2)], [0, 0, 0], null, { cast: false }); m.rotation.z = -PI / 2; m.rotation.y = -a; if (down) m.rotation.x = 0.5; }
  put(lens, new THREE.TorusGeometry(0.62, 0.04, 10, down ? 30 : 48, down ? PI * 1.3 : PI * 2), red, [0, 0, 0], [PI / 2, 0, 0], null, { cast: false });
  const dome = put(g, new THREE.SphereGeometry(0.3, 28, 18, 0, down ? PI * 1.2 : PI * 2, 0, PI / 2), down ? M({ color: 0x1e1716, roughness: 0.5 }) : M({ color: 0x3a0806, emissive: 0xff2a18, emissiveIntensity: o.dim ? 0.4 : hit ? 0.8 : 1.8, roughness: 0.2 }), [0, 1.58, 0]);
  if (down) { dome.rotation.z = 0.5; dome.position.set(0.12, 1.5, 0.05); }
  if (hit || down) { const crack = M({ color: 0x0e0d0d, roughness: 0.9 }); put(g, RB(0.03, 0.5, 0.012, 0.004), crack, [0.0, 1.0, 0.43], [0, 0, 0.35]); put(g, RB(0.025, 0.32, 0.012, 0.004), crack, [-0.1, 0.7, 0.44], [0, 0, -0.5]);
    const fl = floaters({ n: down ? 12 : 6, seed: down ? 91 : 57, w: 2.0, d: 2.0, h: down ? 1.4 : 1.0 }); g.add(fl); }
  for (const [sx, sz] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) { const bend = down && sx === 1 && sz === 1; rod(g, [sx * 0.88, 0.08, sz * 0.88], bend ? [sx * 0.7, 1.55, sz * 0.95] : [sx * 0.88, 1.75, sz * 0.88], 0.03, st); if (!bend) rod(g, [sx * 0.88, 1.75, sz * 0.88], [0, 1.75, 0], 0.025, st); }
  for (let i = 0; i < 6; i++) { const a = (i / 6) * PI * 2 + 0.3; const p0 = [Math.cos(a) * 0.45, 0.25, Math.sin(a) * 0.45], p1 = [Math.cos(a) * 0.85, 0.06, Math.sin(a) * 0.85]; if (down && i === 2) continue; rod(g, p0, p1, 0.022, M({ color: 0x18191a, roughness: 0.7 })); }
  return g; }
// süzülen moloz: havada asılı panel parçaları, vida, kablo (o.n adet); ağırlıksızlık havası
function floaters(o = {}) { const g = new THREE.Group(); const r = rng(o.seed || 21); const mats = [flat(0xb9bcb8, { metalness: 0.4 }), flat(0x6f7476, { metalness: 0.6 }), M({ map: bagTex(), roughness: 0.95 })];
  for (let i = 0; i < (o.n || 5); i++) { const s = 0.06 + r() * 0.1; put(g, RB(s * 1.6, s * 0.4, s, 0.01), mats[i % 3], [(r() - 0.5) * (o.w || 0.8), 0.35 + r() * (o.h || 0.6), (r() - 0.5) * (o.d || 0.8)], [r() * PI, r() * PI, r() * PI]); } return g; }
KIT.MARS = { wall: mWall, wall2: mPanel, wall3: mCase, bridge: mBridge, door: mAirlock, channel: mChannel };
RULE.core = core; RULE.floaters = floaters;
// MIKNATIS DRONU (ESKİ, kullanılmaz: Ek 3'te LODESTAR'ın imzası İtki dronu, aşağıda): dronun altında bakır bobinli büyük elektromıknatıs diski; birimi kendine çeker
function magnetDrone(o = {}) { const g = new THREE.Group(); base(g, 0.34, o.dim); dronePole(g); const d = drone({ hover: 0.74, size: 0.98 }); g.add(d); const hy = 0.74 / 1.2;
  const dk = flat(0x2a2e31, { metalness: 0.7, roughness: 0.35 }), cu = flat(0x9a6a3a, { metalness: 0.85, roughness: 0.35 }); put(g, new THREE.CylinderGeometry(0.2, 0.22, 0.06, 32), dk, [0, hy - 0.2, 0.02]);
  for (let i = 0; i < 3; i++) put(g, new THREE.TorusGeometry(0.17 - i * 0.035, 0.014, 6, 28), cu, [0, hy - 0.235, 0.02], [PI / 2, 0, 0]); for (const s of [-1, 1]) rod(g, [s * 0.1, hy - 0.06, 0.02], [s * 0.15, hy - 0.18, 0.02], 0.012, dk); return g; }
SIG.magnetDrone = magnetDrone;
// İTKİ DRONU (LODESTAR'ın imzası, Ek 3): pervanesiz, itki memeleriyle havada durur. Önde geniş itki ağzı (basınç dalgası), arkada ana meme,
// altta üç dikey meme, yanlarda yön memeleri. Kırağı dronu (dört pervane, buz hortumu) ve zırhlı drondan (pervane + kabuk) siluetle ayrılır.
function itkiDrone(o = {}) { const g = new THREE.Group(); base(g, 0.34, o.dim); dronePole(g); const c = MC(); const B = new THREE.Group(); B.position.y = 0.68; g.add(B);
  const oct = (rt, rb, h) => new THREE.CylinderGeometry(rt, rb, h, 8); put(B, oct(0.19, 0.23, 0.2), c.body, [0, 0, 0], [0, PI / 8, 0]); put(B, oct(0.15, 0.19, 0.07), c.side, [0, 0.135, 0], [0, PI / 8, 0]);
  put(B, RB(0.05, 0.012, 0.3, 0.004), c.detail, [0.1, 0.172, -0.02]); put(B, RB(0.05, 0.012, 0.3, 0.004), c.detail, [-0.1, 0.172, -0.02]); put(B, oct(0.235, 0.235, 0.03), c.shadow, [0, -0.1, 0], [0, PI / 8, 0]);
  const open = (rt, rb, h, m) => new THREE.Mesh(new THREE.CylinderGeometry(rt, rb, h, 28, 1, true), m);
  const inner = M({ color: 0x141617, roughness: 0.6, metalness: 0.4, side: THREE.DoubleSide }), bell = M({ color: 0x5d6164, roughness: 0.38, metalness: 0.8, side: THREE.DoubleSide });
  // ön itki ağzı: öne açılan çan, içte üç halka ve kırmızı odak
  const F = new THREE.Group(); F.position.set(0, -0.005, 0.2); B.add(F); const m1 = open(0.2, 0.12, 0.16, bell); m1.rotation.x = PI / 2; m1.position.z = 0.06; m1.castShadow = true; F.add(m1);
  for (const [r, z] of [[0.15, 0.1], [0.11, 0.06], [0.075, 0.025]]) put(F, new THREE.TorusGeometry(r, 0.008, 6, 28), inner, [0, 0, z]); put(F, new THREE.CircleGeometry(0.11, 24), inner, [0, 0, 0.0]);
  put(F, new THREE.TorusGeometry(0.04, 0.01, 8, 20), c.eye, [0, 0, 0.012]); put(F, new THREE.TorusGeometry(0.2, 0.012, 8, 32), c.steel, [0, 0, 0.14]);
  // göz: ağzın üstünde kırmızı yarık
  put(B, RB(0.12, 0.022, 0.012, 0.004), c.eye, [0, 0.085, 0.2]);
  // arka ana meme ve iç koyu
  const R = new THREE.Group(); R.position.set(0, -0.01, -0.21); B.add(R); const m2 = open(0.075, 0.13, 0.18, bell); m2.rotation.x = PI / 2; m2.position.z = -0.08; m2.castShadow = true; R.add(m2); put(R, new THREE.CircleGeometry(0.07, 20), inner, [0, 0, -0.01], [0, PI, 0]);
  put(R, new THREE.TorusGeometry(0.13, 0.01, 8, 28), c.steel, [0, 0, -0.17]);
  // alt dikey memeler (havada durma) ve yan yön memeleri
  for (const [px, pz] of [[0.13, 0.08], [-0.13, 0.08], [0, -0.14]]) { const n = open(0.03, 0.05, 0.08, bell); n.position.set(px, -0.15, pz); n.castShadow = true; B.add(n); put(B, new THREE.CircleGeometry(0.028, 14), inner, [px, -0.11, pz], [PI / 2, 0, 0]); }
  for (const s of [-1, 1]) { const n = open(0.02, 0.035, 0.06, bell); n.rotation.z = (s * PI) / 2; n.position.set(s * 0.26, 0.02, -0.04); B.add(n); put(B, RB(0.05, 0.05, 0.08, 0.01), c.side, [s * 0.215, 0.02, -0.04]); }
  return g; }
SIG.itkiDrone = itkiDrone;
// Reaktör modülü kanadı: duvar = soğutucu tankları (dört dikey tank, kayış, üstte ızgara); kanal = bakır soğutucu boruları
function rTank(o = {}) { const g = new THREE.Group(); put(g, RB(0.94, 0.03, 0.94, 0.01), flat(0x3b4043, { metalness: 0.5 }), [0, 0.015, 0]); const tk = flat(0xb3b6b0, { metalness: 0.35, roughness: 0.5 }), dk = flat(0x2c3133, { metalness: 0.5 }), cu = flat(0x8d6a4a, { metalness: 0.8, roughness: 0.35 });
  for (const [px, pz] of [[-0.23, -0.23], [0.23, -0.23], [-0.23, 0.23], [0.23, 0.23]]) { put(g, new THREE.CylinderGeometry(0.2, 0.2, 0.5, 28), tk, [px, 0.28, pz]); for (const y of [0.14, 0.42]) put(g, new THREE.CylinderGeometry(0.205, 0.205, 0.03, 28), dk, [px, y, pz]); }
  rod(g, [-0.47, 0.32, 0.0], [0.47, 0.32, 0.0], 0.03, cu); rod(g, [0.0, 0.2, -0.47], [0.0, 0.2, 0.47], 0.03, cu);
  const grate = ctex('rGrate', 128, 128, (x, W, H) => { x.fillStyle = '#9fa3a0'; x.fillRect(0, 0, W, H); x.fillStyle = 'rgba(30,32,34,0.85)'; for (let i = 6; i < W; i += 12) for (let j = 6; j < H; j += 12) x.fillRect(i, j, 7, 7); });
  put(g, new THREE.BoxGeometry(0.93, 0.02, 0.93), M({ map: grate, roughness: 0.6, metalness: 0.5 }), [0, 0.548, 0]); return g; }
function rChannel(len) { const g = shell(len, 0.24, 0x363a3b, 0x1f2224); const cu = flat(0x9a7252, { metalness: 0.85, roughness: 0.3 }); for (const [zz, r] of [[-0.12, 0.05], [0.02, 0.05], [0.16, 0.035]]) put(g, new THREE.CylinderGeometry(r, r, len - 0.08, 16), cu, [0, -0.13, zz], [0, 0, PI / 2]);
  for (let i = 0.3; i < len - 0.2; i += 0.6) put(g, RB(0.05, 0.16, 0.4, 0.01), flat(0x2c3133, { metalness: 0.5 }), [-len / 2 + i, -0.13, 0.02]); return g; }
KIT.MARS_R = { ...KIT.MARS, wall: rTank, channel: rChannel };


// =====================================================================================================
// gedik molozu (her kit için): alçak, dağınık, kare içinde; yürünür (kapak değil). Renkler kitin kendi renkleri.
// =====================================================================================================
const tilt = (r) => [(r() - 0.5) * 0.5, r() * PI * 2, (r() - 0.5) * 0.5];
KIT.VERITY.rubble = (o = {}) => { const g = new THREE.Group(); const r = rng(o.seed || 31); const gr = paint(0x5f6565, { metalness: 0.5, roughness: 0.45 }), st = paint(0x8e9291, { metalness: 0.55, roughness: 0.42 }), dk = paint(0x262928, { metalness: 0.4 });
  for (let i = 0; i < 3; i++) put(g, RB(0.34 + r() * 0.2, 0.03, 0.22 + r() * 0.1, 0.01), [gr, st, gr][i], [(r() - 0.5) * 0.45, 0.03 + i * 0.03, (r() - 0.5) * 0.45], tilt(r));
  put(g, RB(0.2, 0.09, 0.16, 0.02), dk, [0.15, 0.05, -0.12], [0, 0.6, 0]); for (let i = 0; i < 3; i++) rod(g, [(r() - 0.5) * 0.4, 0.02, (r() - 0.5) * 0.4], [(r() - 0.5) * 0.5, 0.08, (r() - 0.5) * 0.5], 0.01, M({ color: [0x2a2c2e, 0x6d7a80, 0x8a8f91][i], roughness: 0.6 })); return g; };
KIT.WAYPOINT.rubble = (o = {}) => { const g = new THREE.Group(); const r = rng(o.seed || 32); const box = M({ map: boxTex(), roughness: 0.85 }), top = flat(0xaeb0ab, { roughness: 0.55, metalness: 0.05 });
  for (const [px, pz, s] of [[-0.18, 0.12, 0.3], [0.16, -0.1, 0.26], [0.2, 0.22, 0.2]]) { const m = boxM(s, s * 0.75, s, [box, box, top, top, box, box], [px, s * 0.37, pz]); m.rotation.set((r() - 0.5) * 0.6, r() * PI, (r() - 0.5) * 0.4); g.add(m); }
  put(g, new THREE.PlaneGeometry(0.5, 0.3), M({ map: filmTex(), transparent: true, roughness: 0.12, side: THREE.DoubleSide, depthWrite: false }), [-0.05, 0.05, -0.15], [-PI / 2 + 0.3, 0, 0.5], null, { cast: false }); return g; };
KIT.HALCYON.rubble = (o = {}) => { const g = new THREE.Group(); const r = rng(o.seed || 33); const dp = M({ map: diamondTex(), metalness: 0.75, roughness: 0.4 }), cA = M({ map: crateTex('hcA', '#5f6a5b'), roughness: 0.6, metalness: 0.3 }), pipe = flat(0x8a8f86, { metalness: 0.6 });
  put(g, RB(0.5, 0.02, 0.36, 0.005), dp, [-0.1, 0.06, 0.05], [0.25, 0.5, 0.1]); const c = boxM(0.3, 0.2, 0.26, [cA, cA, cA, cA, cA, cA], [0.18, 0.11, -0.12]); c.rotation.set(0.2, 0.7, 0.35); g.add(c);
  cylX(g, 0.035, 0.6, pipe, [0.0, 0.04, 0.24], 12).rotation.y = 0.4; for (let i = 0; i < 4; i++) put(g, RB(0.06, 0.02, 0.05, 0.005), flat(0x41464a, { metalness: 0.6 }), [(r() - 0.5) * 0.6, 0.012, (r() - 0.5) * 0.6], tilt(r)); return g; };
KIT.PARAGON.rubble = (o = {}) => { const g = new THREE.Group(); const r = rng(o.seed || 34); const rim = flat(0xb7b7b8, { metalness: 0.85, roughness: 0.3 }), hub = M({ color: 0x1b1c1d, roughness: 0.85 }), panel = flat(0xa9ada9, { metalness: 0.35, roughness: 0.45 }), st = flat(0x6f7774, { metalness: 0.7 });
  for (const [px, pz] of [[-0.2, 0.15], [0.12, 0.22]]) { put(g, new THREE.CylinderGeometry(0.19, 0.19, 0.055, 22), rim, [px, 0.05, pz], [0.35, 0, 0.2]); put(g, new THREE.CylinderGeometry(0.06, 0.06, 0.058, 12), hub, [px, 0.05, pz], [0.35, 0, 0.2]); }
  put(g, RB(0.5, 0.02, 0.24, 0.01), panel, [0.1, 0.07, -0.15], [0.3, -0.4, 0.15]); for (let i = 0; i < 3; i++) rod(g, [(r() - 0.5) * 0.5, 0.02, (r() - 0.5) * 0.5], [(r() - 0.5) * 0.6, 0.1 + r() * 0.1, (r() - 0.5) * 0.6], 0.012, st); return g; };
KIT.MARS_R.rubble = (o = {}) => KIT.MARS.rubble(o);
KIT.MARS.rubble = (o = {}) => { const g = floaters({ n: 6, seed: o.seed || 35, h: 0.5 }); const bag = M({ map: bagTex(), roughness: 0.95 }); put(g, RB(0.36, 0.16, 0.3, 0.05, 3), bag, [0.05, 0.42, 0.0], [0.4, 0.8, 0.3]); return g; };

// Ek 3 · TESSEL imzası Mühürleyici: paletli gövde; sırtta kayışlı kalas şarjörü (dört kalas); önde çivi presi kolu (sarı-siyah bant, kırmızı pres başı); göz başlığı
function sealer(o = {}) { const g = new THREE.Group(); base(g, 0.4, o.dim); const r = new THREE.Group(); r.position.y = 0.06; g.add(r); const c = MC(); tracks(r, c, 0.25, 0.6);
  const wood = flat(0x9b7b52, { metalness: 0, roughness: 0.85 }), wEnd = flat(0x6e5536, { metalness: 0, roughness: 0.9 });
  put(r, RB(0.42, 0.14, 0.56, 0.03), c.shadow, [0, 0.26, 0]); put(r, RB(0.36, 0.24, 0.3, 0.04, 3), c.body, [0, 0.45, 0.1]); put(r, new THREE.PlaneGeometry(0.2, 0.08), c.vent, [0, 0.4, 0.252]); eyeHead(r, c, 0.63, 0.112, 0.24);
  const mag = new THREE.Group(); mag.position.set(0, 0.5, -0.17); mag.rotation.x = 0.32; r.add(mag);
  for (const sx of [-1, 1]) put(mag, RB(0.025, 0.2, 0.2, 0.008), c.side, [sx * 0.27, 0.08, 0]);
  for (let i = 0; i < 4; i++) { put(mag, RB(0.52, 0.032, 0.11, 0.006), wood, [0, 0.0 + i * 0.038, 0], [0, (i % 2 ? 0.02 : -0.02), 0]); for (const sx of [-1, 1]) put(mag, new THREE.PlaneGeometry(0.11, 0.03), wEnd, [sx * 0.261, i * 0.038, 0], [0, sx * PI / 2, 0], null, { cast: false }); }
  for (const sx of [-1, 1]) put(mag, RB(0.03, 0.18, 0.13, 0.005), c.detail, [sx * 0.15, 0.06, 0]);
  const arm = new THREE.Group(); arm.position.set(0.13, 0.46, 0.22); arm.rotation.x = 0.35; r.add(arm); put(arm, new THREE.SphereGeometry(0.05, 14, 10), c.shadow, [0, 0, 0]); put(arm, RB(0.07, 0.07, 0.26, 0.015), c.side, [0, 0, 0.13]);
  put(arm, RB(0.075, 0.03, 0.12, 0.005), M({ map: hzBand(), roughness: 0.6 }), [0, 0.05, 0.12]);
  const hd = new THREE.Group(); hd.position.set(0, -0.02, 0.27); hd.rotation.x = 0.55; arm.add(hd); put(hd, RB(0.13, 0.11, 0.1, 0.02), c.detail, [0, 0, 0]); put(hd, new THREE.CylinderGeometry(0.012, 0.004, 0.07, 8), c.steel, [0, -0.08, 0.01]);
  g.scale.setScalar(0.92); return g; }
const hzBand = () => ctex('sealHz', 128, 32, (x, W, H) => { x.fillStyle = '#C9A227'; x.fillRect(0, 0, W, H); x.fillStyle = '#16130F'; for (let i = -2; i < 12; i++) { x.beginPath(); x.moveTo(i * 16, H); x.lineTo(i * 16 + 8, H); x.lineTo(i * 16 + 8 + H, 0); x.lineTo(i * 16 + H, 0); x.closePath(); x.fill(); } });
SIG.sealer = sealer;

// Ek 3 · Çekirdek modülü kiti (MARS_C): duvar veri sütunu (kapitone çerçevede sürücü yuvaları, amber/yeşil durum ışıkları, yan yüzde kablo demeti, kayış); kanal kablo tüneli (kalın demetler, kelepçe)
const bayTex = () => ctex('cBay', 256, 128, (x, W, H) => { x.fillStyle = '#2b3033'; x.fillRect(0, 0, W, H); for (let r = 0; r < 4; r++) for (let c = 0; c < 6; c++) { const bx = 8 + c * 41, by = 8 + r * 29, n = r * 6 + c; x.fillStyle = '#3d4447'; x.fillRect(bx, by, 36, 24); x.fillStyle = '#1a1d1f'; x.fillRect(bx + 3, by + 15, 30, 4); x.fillStyle = n % 5 === 0 ? '#e0a83a' : n % 3 === 0 ? '#3dd68c' : '#4a5357'; x.fillRect(bx + 4, by + 4, 5, 5); } });
const bayGlow = () => ctex('cBayG', 256, 128, (x, W, H) => { x.fillStyle = '#000'; x.fillRect(0, 0, W, H); for (let r = 0; r < 4; r++) for (let c = 0; c < 6; c++) { const bx = 8 + c * 41, by = 8 + r * 29, n = r * 6 + c; if (n % 5 === 0) { x.fillStyle = '#e0a83a'; x.fillRect(bx + 4, by + 4, 5, 5); } else if (n % 3 === 0) { x.fillStyle = '#3dd68c'; x.fillRect(bx + 4, by + 4, 5, 5); } } });
function cColumn(o = {}) { const g = new THREE.Group(); const q = M({ map: quiltTex(), roughness: 0.9 }), bay = M({ map: bayTex(), roughness: 0.5, metalness: 0.35 }) /* kit parçasında emission yok: durum ışıkları dokuda */, cab = M({ color: 0x15171a, roughness: 0.7 }), band = flat(0x9aa0a2, { metalness: 0.6 });
  put(g, RB(0.94, 0.03, 0.94, 0.01), flat(0x3b4043, { metalness: 0.5 }), [0, 0.015, 0]); put(g, RB(0.9, 0.5, 0.9, 0.02), q, [0, 0.28, 0]);
  put(g, new THREE.PlaneGeometry(0.8, 0.4), bay, [-0.452, 0.28, 0], [0, -PI / 2, 0], null, { cast: false }); put(g, new THREE.PlaneGeometry(0.8, 0.4), bay, [0, 0.28, 0.452], [0, 0, 0], null, { cast: false });
  const grate = ctex('cGrate', 128, 128, (x, W, H) => { x.fillStyle = '#a2a6a2'; x.fillRect(0, 0, W, H); x.fillStyle = 'rgba(30,32,34,0.8)'; for (let i = 5; i < W; i += 10) x.fillRect(i, 4, 4, H - 8); });
  put(g, new THREE.BoxGeometry(0.94, 0.016, 0.94), M({ map: grate, roughness: 0.6, metalness: 0.45 }), [0, 0.548, 0]);
  for (const sz of [-0.3, 0.3]) put(g, RB(0.96, 0.02, 0.06, 0.006), band, [0, 0.555, sz]);
  for (const [k, x0] of [[0, 0.18], [1, 0.27], [2, 0.36]]) { const c = new THREE.CatmullRomCurve3([new THREE.Vector3(x0, 0.545, 0.2), new THREE.Vector3(x0 + 0.02, 0.5, 0.47), new THREE.Vector3(x0 - 0.04, 0.3, 0.49), new THREE.Vector3(x0 + 0.03, 0.06, 0.5)]); put(g, new THREE.TubeGeometry(c, 20, 0.018 + k * 0.004, 6), cab, [0, 0, 0]); }
  return g; }
function cCable(len) { const g = shell(len, 0.24, 0x363a3b, 0x1f2224); const cols = [0x15171a, 0x24272a, 0x15171a, 0x3a3d40, 0x1b1d20]; const tag = [0xe0a83a, 0x9aa0a2, 0x3dd68c];
  [[-0.18, 0.05], [-0.07, 0.06], [0.05, 0.05], [0.15, 0.045], [0.24, 0.035]].forEach(([zz, r], k) => { put(g, new THREE.CylinderGeometry(r, r, len - 0.08, 12), M({ color: cols[k], roughness: 0.7 }), [0, -0.17 + (k % 2) * 0.03, zz], [0, 0, PI / 2]);
    for (let i = 0.4; i < len - 0.3; i += 0.9) put(g, new THREE.CylinderGeometry(r + 0.006, r + 0.006, 0.04, 12), flat(tag[k % 3], { metalness: 0.2 }), [-len / 2 + i + k * 0.1, -0.17 + (k % 2) * 0.03, zz], [0, 0, PI / 2]); });
  for (let i = 0.3; i < len - 0.2; i += 0.6) put(g, RB(0.05, 0.12, 0.6, 0.01), flat(0x2c3133, { metalness: 0.5 }), [-len / 2 + i, -0.1, 0.03]); return g; }
KIT.MARS_C = { ...KIT.MARS, wall: cColumn, channel: cCable };

