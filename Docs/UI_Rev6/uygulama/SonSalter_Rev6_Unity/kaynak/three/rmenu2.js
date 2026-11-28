// M0 sahanlık + M1 ayarlar dolabı (view=set) — tek sahne. Zil/interkom kaldırıldı; doğal objektif (≈43 mm, göz hizası,
// dikeyler dik), eskime: pas akıntısı, su izi, nem bandı, is, el kiri, hafif eğik montaj; mercek: hafif fıçı bozulması + renk saçılması.
import * as THREE from 'three';
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js';
import { GTAOPass } from 'three/addons/postprocessing/GTAOPass.js';
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js';
import { OutputPass } from 'three/addons/postprocessing/OutputPass.js';
import { concrete, paintedPanel, cnv, tex, finish, rng, vnoise, fbm } from './rtex.js';

const q = new URLSearchParams(location.search); const LG = q.get('lang') || 'tr'; const SS = +(q.get('ss') || 2); const FAST = !!q.get('fast'); const VIEW = q.get('view') || 'menu';
const EXPO = +(q.get('exp') || 1.0); const HOVER = q.get('hover') || ''; const STATE = q.get('state') || '';
const W = 1920, H = 1080;
await Promise.all(['800 100px "Big Shoulders Stencil Display"', '700 100px "Courier Prime"', '400 100px "Courier Prime"', '600 100px "Libre Franklin"', '700 100px "Libre Franklin"', '400 100px "Libre Franklin"'].map((f) => document.fonts.load(f)));
const TX = {
  tr: { title: 'SON ŞALTER', sub: 'SIĞINAK 07 · KYGA SİVİL SAVUNMA', clock: 'PUANTAJ', plates: [['DEVAM', 'kartını saate bas'], ['YENİ HAREKÂT', 'boş kartı saate bas'], ['AYARLAR', 'ses · dil'], ['ÇIKIŞ', 'ana şalteri indir']], card1: ['V.014', 'özgür 1/12'], card2: ['V.001', ''], caution: 'DİKKAT', ch: ['GENEL', 'MÜZİK', 'ORTAM', 'EFEKT'], off: 'KAPALI', on: 'AÇIK', ses: 'SES', only: 'YALNIZ OYUNDA', doorTag: 'SES · DİL', card: { t: 'AYAR KARTI', l: ['Sürgüler: kanal sesi (0–10)', 'SES: bütün kanallar açık / kapalı', 'DİL: Türkçe · English', 'Dönmek için kapağı kapat.'] } },
  en: { title: 'CORRIGIBLE', sub: 'SHELTER 07 · KYGA CIVIL DEFENCE', clock: 'TIME CLOCK', plates: [['CONTINUE', 'punch your card'], ['NEW CAMPAIGN', 'punch a blank card'], ['SETTINGS', 'sound · language'], ['EXIT', 'pull the main switch']], card1: ['S.014', 'free 1/12'], card2: ['S.001', ''], caution: 'CAUTION', ch: ['MASTER', 'MUSIC', 'AMBIENCE', 'EFFECTS'], off: 'OFF', on: 'ON', ses: 'SOUND', only: 'IN-GAME ONLY', doorTag: 'SOUND · LANGUAGE', card: { t: 'SETTINGS CARD', l: ['Sliders: channel volume (0–10)', 'SOUND: all channels on / off', 'LANGUAGE: Türkçe · English', 'Close the door to go back.'] } } }[LG];

// ---------- yerleşim (m) ----------
const CY = 1.83, HV = 2.08;
const X = { rackL: -1.02, clock: -0.59, rackR: -0.16, ayar: 0.37, cikis: 0.93, lampL: -0.59, lampR: 0.62 }; const RUNY = 2.12, PZ = 0.017;
const PL = { y: 0.952, h: 0.15, w: 0.52, xs: [-0.88, -0.34, 0.35, 0.89] };

// ---------- işleyici, sahne, kamera ----------
const renderer = new THREE.WebGLRenderer({ antialias: false, preserveDrawingBuffer: true }); renderer.setPixelRatio(SS); renderer.setSize(W, H, false);
renderer.toneMapping = THREE.ACESFilmicToneMapping; renderer.toneMappingExposure = EXPO; renderer.shadowMap.enabled = true; renderer.shadowMap.type = THREE.PCFShadowMap; renderer.outputColorSpace = THREE.SRGBColorSpace;
const scene = new THREE.Scene(); scene.background = new THREE.Color(0x050505);
const pmrem = new THREE.PMREMGenerator(renderer); scene.environment = pmrem.fromScene(new RoomEnvironment(renderer), 0.04).texture;
let cam;
if (VIEW === 'set') { cam = new THREE.PerspectiveCamera(+(q.get('fov') || 22.5), W / H, 0.05, 20); cam.position.set(X.ayar + +(q.get('cx') || -0.14), +(q.get('cy') || 1.545), +(q.get('cz') || 2.4)); cam.lookAt(X.ayar + +(q.get('tx') || -0.17), +(q.get('ty') || 1.525), 0.1); } // levhalar ve lamba gövdesi kadraj dışında
else if (VIEW === 'clock' || VIEW === 'exit') { const c = VIEW === 'clock' ? { x: X.clock - 0.05, y: 1.4, h: 1.12, D: 2.05 } : { x: X.cikis - 0.06, y: 1.42, h: 1.12, D: 2.05 }; const fov = 2 * THREE.MathUtils.radToDeg(Math.atan(c.h / 2 / c.D)); cam = new THREE.PerspectiveCamera(fov, W / H, 0.05, 20); cam.position.set(c.x, c.y, c.D); cam.lookAt(c.x, c.y, 0); }
else { // doğal objektif: göz hizasından düz bakış, kaydırmalı çerçeve (dikeyler paralel kalır)
  const D = +(q.get('d') || 3.7), EY = +(q.get('ey') || 1.64); const tT = (CY + HV / 2 - EY) / D, tB = (CY - HV / 2 - EY) / D; const tF = Math.max(tT, -tB); const fullH = Math.round(H * (2 * tF) / (tT - tB));
  cam = new THREE.PerspectiveCamera(2 * THREE.MathUtils.radToDeg(Math.atan(tF)), W / fullH, 0.1, 20); cam.position.set(0, EY, D); cam.lookAt(0, EY, 0); cam.setViewOffset(W, fullH, 0, tT >= -tB ? 0 : fullH - H, W, H); }

// ---------- malzemeler ve yardımcılar ----------
const M = (o) => new THREE.MeshStandardMaterial({ envMapIntensity: 0.28, ...o });
const MT = {
  chrome: M({ color: 0xd2d5d6, metalness: 1, roughness: 0.2, envMapIntensity: 0.85 }), nickel: M({ color: 0xc9c8c2, metalness: 1, roughness: 0.3, envMapIntensity: 0.8 }),
  galv: M({ color: 0x9ea2a0, metalness: 0.7, roughness: 0.46, envMapIntensity: 0.45 }), black: M({ color: 0x141414, roughness: 0.42 }), rubber: M({ color: 0x0f0f0f, roughness: 0.66, envMapIntensity: 0.35 }),
  cast: M({ color: 0x55595a, metalness: 0.4, roughness: 0.62 }), castL: M({ color: 0x7a7f7e, metalness: 0.4, roughness: 0.58 }), cream: M({ color: 0xcfc5aa, roughness: 0.55 }),
  green: M({ color: 0x323e38, metalness: 0.25, roughness: 0.44 }), greenD: M({ color: 0x1e2622, metalness: 0.3, roughness: 0.5 }), greyA: M({ color: 0x9fa4a2, metalness: 0.25, roughness: 0.5 }), greyC: M({ color: 0x8c9392, metalness: 0.25, roughness: 0.5 }),
  red: M({ color: 0x9c1c16, roughness: 0.38 }), yellow: M({ color: 0xd2a118, roughness: 0.45 }), white: M({ color: 0xe8e6df, roughness: 0.4 }), plateBack: M({ color: 0x4f4c45, metalness: 0.6, roughness: 0.5 }) };
const add = (par, geo, mat, p = [0, 0, 0], r = [0, 0, 0], s = null, shadow = true) => { const m = new THREE.Mesh(geo, mat); m.position.set(...p); m.rotation.set(...r); if (s) m.scale.set(...s); m.castShadow = shadow; m.receiveShadow = true; par.add(m); return m; };
const RB = (w, h, d, r = 0.01, seg = 3) => new RoundedBoxGeometry(w, h, d, seg, r);
const CYL = (r1, r2, h, s = 24) => new THREE.CylinderGeometry(r1, r2, h, s);
const ZF = [Math.PI / 2, 0, 0]; // silindiri +z'ye çevir
const front = (par, w, h, set, z, p = [0, 0]) => add(par, new THREE.PlaneGeometry(w, h), M({ map: set.map, roughnessMap: set.roughnessMap, metalnessMap: set.metalnessMap, normalMap: set.normalMap, roughness: 1, metalness: 1 }), [p[0], p[1], z], [0, 0, 0], null, false);
const screw = (par, x, y, z, r = 0.0055, mat = MT.nickel) => { add(par, new THREE.SphereGeometry(r, 14, 6, 0, Math.PI * 2, 0, Math.PI / 2), mat, [x, y, z], ZF, [1, 0.45, 1], false); add(par, new THREE.BoxGeometry(r * 1.7, r * 0.28, r * 0.5), MT.black, [x, y, z + r * 0.42], [0, 0, 0.7 + x * 37], null, false); };
const glandAt = (x, y, z, axis = 'y', s = 1) => { const g = new THREE.Group(); g.position.set(x, y, z); if (axis === 'x') g.rotation.z = Math.PI / 2; if (axis === 'z') g.rotation.x = Math.PI / 2; scene.add(g);
  add(g, CYL(0.0185 * s, 0.0185 * s, 0.02, 20), MT.cast, [0, 0.01 * s, 0]); add(g, CYL(0.024 * s, 0.024 * s, 0.009, 6), MT.castL, [0, 0.0045, 0]); add(g, CYL(0.0152 * s, 0.0152 * s, 0.012, 16), MT.galv, [0, 0.024 * s, 0]); return g; };
// boru (köşeleri yuvarlatılmış çoklu çizgi)
function pipe(pts, r = 0.0125, mat = MT.pipe, bend = 0.045) {
  const P = pts.map((p) => new THREE.Vector3(...p)); const path = new THREE.CurvePath(); let cur = P[0].clone();
  for (let i = 1; i < P.length; i++) { const a = P[i - 1], b = P[i]; if (i < P.length - 1) { const c = P[i + 1]; const di = b.clone().sub(a).normalize(), dout = c.clone().sub(b).normalize(); const p1 = b.clone().addScaledVector(di, -bend), p2 = b.clone().addScaledVector(dout, bend);
      path.add(new THREE.LineCurve3(cur, p1)); path.add(new THREE.QuadraticBezierCurve3(p1, b.clone(), p2)); cur = p2; } else path.add(new THREE.LineCurve3(cur, b.clone())); }
  const m = add(scene, new THREE.TubeGeometry(path, Math.max(24, Math.round(path.getLength() * 160)), r, 14, false), mat); return m; }
const saddle = (x, y, axis = 'y', r = 0.0125, mat = MT.galv) => { const g = new THREE.Group(); g.position.set(x, y, 0); if (axis === 'x') g.rotation.z = Math.PI / 2; scene.add(g);
  add(g, new THREE.BoxGeometry(r * 2 + 0.013, 0.014, 0.006), mat, [0, 0, 0.003]); add(g, new THREE.BoxGeometry(r * 2 + 0.006, 0.014, r * 2 + 0.006), mat, [0, 0, PZ], [0, 0, 0], [1, 1, 1]);
  for (const s of [-1, 1]) screw(g, s * (r + 0.012), 0, 0.006, 0.0042); };
const coupling = (x, y, axis = 'y', r = 0.0125) => { const m = add(scene, CYL(r * 1.32, r * 1.32, 0.036, 20), MT.galv, [x, y, PZ]); if (axis === 'x') m.rotation.z = Math.PI / 2; };
// boru yüzeyi: galvaniz üstünde koyu kir lekeleri ve beyaz pas
function grungeTex(seed, w = 512, h = 64) { const c = cnv(w, h), x = c.getContext('2d'); const n = vnoise(seed), n2 = vnoise(seed + 9); const im = x.createImageData(w, h), d = im.data;
  for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) { const k = (j * w + i) * 4; const a = fbm(n, i / 60, j / 20, 4), b = n2(i / 3, j / 3), s = fbm(n2, i / 50 + 5, j / 22, 3), wr = fbm(n, i / 40 + 30, j / 16, 3);
    let v = 0.93 + 0.14 * (a - 0.5) + 0.04 * (b - 0.5); const dk = Math.min(1, Math.max(0, (s - 0.58) / 0.25)); v *= 1 - 0.2 * dk; const wh = Math.min(1, Math.max(0, (wr - 0.66) / 0.12)) * 0.25;
    d[k] = Math.min(255, v * 255 * (1 + 0.07 * dk) + 50 * wh); d[k + 1] = Math.min(255, v * 248 + 50 * wh); d[k + 2] = Math.min(255, v * 238 * (1 - 0.1 * dk) + 48 * wh); d[k + 3] = 255; }
  x.putImageData(im, 0, 0); const t = tex(c); t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(3, 1); return t; }
MT.pipe = M({ color: 0xa9adab, map: grungeTex(5), metalness: 0.62, roughness: 0.52, envMapIntensity: 0.42 });
// tuval yardımcıları: pas akıntısı ve el kiri
function rust(x, px, py, len, wd, a = 0.3, seed = 1) { const r = rng(seed); x.save(); for (let i = 0; i < 4; i++) { const ox = (r() - 0.5) * wd * 0.7, L = len * (0.4 + r() * 0.6), ww = wd * (0.3 + r() * 0.5), dx = (r() - 0.5) * ww * 0.6; const al = a * (0.5 + r() * 0.5);
    const g = x.createLinearGradient(0, py, 0, py + L); g.addColorStop(0, `rgba(96,62,40,${al})`); g.addColorStop(0.3, `rgba(90,62,44,${al * 0.6})`); g.addColorStop(1, 'rgba(84,62,48,0)');
    x.fillStyle = g; x.beginPath(); x.moveTo(px + ox - ww / 2, py); x.lineTo(px + ox + ww / 2, py); x.lineTo(px + ox + dx + ww * 0.2, py + L); x.lineTo(px + ox + dx - ww * 0.2, py + L); x.closePath(); x.fill(); } x.restore(); }
function smudge(x, px, py, rx, ry, a = 0.14, col = '28,24,20') { x.save(); x.translate(px, py); x.scale(1, ry / rx); const g = x.createRadialGradient(0, 0, 0, 0, 0, rx); g.addColorStop(0, `rgba(${col},${a})`); g.addColorStop(1, `rgba(${col},0)`); x.fillStyle = g; x.beginPath(); x.arc(0, 0, rx, 0, 7); x.fill(); x.restore(); }

// ---------- doku çizicileri ----------
const PPMT = 2000; // ayrıntı dokuları px/m
function txt(x, s, X2, Y2, font, col, o = {}) { x.save(); x.font = font; x.fillStyle = col; x.textAlign = o.a || 'center'; x.textBaseline = o.bl || 'alphabetic'; x.letterSpacing = (o.ls || 0) + 'px'; x.globalAlpha = o.al ?? 1; x.fillText(s, X2, Y2); x.restore(); }
function plateSet(main, sub, seed) {
  const w = Math.round(0.514 * PPMT), h = Math.round(0.144 * PPMT);
  return paintedPanel({ w, h, color: '#e2d8bd', seed, wear: 0.3, grime: 0.45, rough: 0.38, metal: 0.05, edge: 0.012, chip: '#3b3934', draw: (x) => {
    x.save(); x.strokeStyle = 'rgba(50,46,38,0.85)'; x.lineWidth = 4; x.strokeRect(22, 22, w - 44, h - 44); x.restore();
    let fs = 112; x.font = `700 ${fs}px "Courier Prime"`; x.letterSpacing = '7px'; const mw = x.measureText(main).width; if (mw > w - 120) { fs = Math.max(96, fs * (w - 120) / mw); }
    txt(x, main, w / 2, 116, `700 ${fs}px "Courier Prime"`, '#25221d', { ls: 7 }); let f2 = 98; x.letterSpacing = '0px'; x.font = `600 ${f2}px "Libre Franklin"`; const sw = x.measureText(sub).width; if (sw > w - 110) f2 = f2 * (w - 110) / sw;
    txt(x, sub, w / 2, 238, `600 ${f2}px "Libre Franklin"`, '#38332b');
    for (const [sx, sy] of [[40, 40], [w - 40, 40], [40, h - 40], [w - 40, h - 40]]) { smudge(x, sx, sy + 5, 30, 30, 0.26, '120,64,30'); x.fillStyle = 'rgba(20,18,15,0.6)'; x.beginPath(); x.arc(sx, sy, 15, 0, 7); x.fill(); }
    x.save(); x.filter = 'blur(1px)'; rust(x, 40, 52, 46 + seed % 3 * 14, 9, 0.24, seed); rust(x, w - 40, 52, 30 + seed % 2 * 20, 8, 0.2, seed + 5); x.restore(); smudge(x, w * 0.5, h * 0.95, w * 0.45, 34, 0.1); } });
}
function cardTex(code, sub, n) { const w = 330, h = 580; const c = cnv(w, h), x = c.getContext('2d'); const r = rng(n * 7 + 3); const nz = vnoise(n + 5);
  const im = x.createImageData(w, h), d = im.data; for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) { const k = (j * w + i) * 4; const v = 0.94 + 0.05 * (fbm(nz, i / 60, j / 60, 3) - 0.5) - 0.06 * Math.max(0, 1 - Math.min(i, j, w - i, h - j) / 30); d[k] = 236 * v; d[k + 1] = 228 * v; d[k + 2] = 205 * v; d[k + 3] = 255; } x.putImageData(im, 0, 0);
  txt(x, code, 22, 70, '700 62px "Courier Prime"', '#22201c', { a: 'left' }); if (sub) txt(x, sub, 22, 116, '600 38px "Libre Franklin"', '#3c3830', { a: 'left' });
  x.strokeStyle = 'rgba(60,70,110,0.45)'; x.lineWidth = 2; for (let i = 0; i < 9; i++) { const y = 150 + i * 44; x.beginPath(); x.moveTo(18, y); x.lineTo(w - 18, y); x.stroke(); } x.beginPath(); x.moveTo(110, 140); x.lineTo(110, 150 + 8 * 44); x.stroke();
  if (n === 1) for (let i = 0; i < 5; i++) { txt(x, ['08:02', '08:11', '17:46', '08:05', '17:58'][i], 126, 182 + i * 44, '400 30px "Courier Prime"', 'rgba(52,58,104,0.85)', { a: 'left' }); txt(x, ['11', '11', '11', '12', '12'][i], 30, 182 + i * 44, '400 30px "Courier Prime"', 'rgba(52,58,104,0.85)', { a: 'left' }); }
  return tex(c); }
function dialTex() { const S = 1024, c = cnv(S, S), x = c.getContext('2d'); const R = S / 2; const g = x.createRadialGradient(R, R, R * 0.1, R, R, R); g.addColorStop(0, '#ece6d3'); g.addColorStop(0.82, '#e3dbc4'); g.addColorStop(1, '#c9bea2'); x.fillStyle = g; x.fillRect(0, 0, S, S);
  x.save(); x.translate(R, R); for (let i = 0; i < 60; i++) { x.save(); x.rotate((i / 60) * Math.PI * 2); x.fillStyle = '#1c1a17'; if (i % 5 === 0) x.fillRect(-7, -R * 0.94, 14, R * 0.12); else x.fillRect(-2.5, -R * 0.94, 5, R * 0.05); x.restore(); }
  x.font = '600 86px "Libre Franklin"'; x.textAlign = 'center'; x.textBaseline = 'middle'; x.fillStyle = '#1c1a17'; for (let i = 1; i <= 12; i++) { const a = (i / 12) * Math.PI * 2; x.fillText(String(i), Math.sin(a) * R * 0.66, -Math.cos(a) * R * 0.66 + 4); }
  txt(x, 'KYGA', 0, -R * 0.28, '700 44px "Courier Prime"', '#3a352c', { ls: 8, bl: 'middle' }); x.restore();
  x.save(); x.globalCompositeOperation = 'screen'; const hg = x.createRadialGradient(R * 0.66, R * 0.4, 8, R * 0.66, R * 0.4, R * 0.7); hg.addColorStop(0, 'rgba(255,255,255,0.22)'); hg.addColorStop(1, 'rgba(255,255,255,0)'); x.fillStyle = hg; x.fillRect(0, 0, S, S); x.restore();
  x.save(); x.globalCompositeOperation = 'multiply'; const vg = x.createRadialGradient(R, R, R * 0.7, R, R, R); vg.addColorStop(0, 'rgba(255,255,255,1)'); vg.addColorStop(1, 'rgba(150,140,120,1)'); x.fillStyle = vg; x.fillRect(0, 0, S, S); x.restore(); return tex(c); }
function meterTex(label, frac) { const S = 256, c = cnv(S, S), x = c.getContext('2d'); x.fillStyle = '#e4ddc8'; x.fillRect(0, 0, S, S); const cx = 128, cy = 178, R = 118;
  x.strokeStyle = '#1c1a17'; x.lineWidth = 4; x.beginPath(); x.arc(cx, cy, R * 0.86, -Math.PI * 0.78, -Math.PI * 0.22); x.stroke();
  for (let i = 0; i <= 10; i++) { const a = -Math.PI * 0.78 + (i / 10) * Math.PI * 0.56; const l = i % 5 === 0 ? 20 : 11; x.lineWidth = i % 5 === 0 ? 4 : 2.5; x.beginPath(); x.moveTo(cx + Math.cos(a) * R * 0.86, cy + Math.sin(a) * R * 0.86); x.lineTo(cx + Math.cos(a) * (R * 0.86 + l), cy + Math.sin(a) * (R * 0.86 + l)); x.stroke(); }
  txt(x, label, cx, 226, '700 40px "Libre Franklin"', '#1c1a17'); const a = -Math.PI * 0.78 + frac * Math.PI * 0.56; x.strokeStyle = '#111'; x.lineWidth = 4; x.beginPath(); x.moveTo(cx, cy); x.lineTo(cx + Math.cos(a) * R * 0.98, cy + Math.sin(a) * R * 0.98); x.stroke();
  x.fillStyle = '#111'; x.beginPath(); x.arc(cx, cy, 11, 0, 7); x.fill(); const vg = x.createLinearGradient(0, 0, 0, S); vg.addColorStop(0, 'rgba(255,255,255,0.18)'); vg.addColorStop(0.5, 'rgba(255,255,255,0)'); x.fillStyle = vg; x.fillRect(0, 0, S, S); return tex(c); }
function smallPlate(s, w, h, bg = '#d9cfb3', fg = '#25221d', fs = 52) { const c = cnv(Math.round(w * PPMT), Math.round(h * PPMT)), x = c.getContext('2d'); x.fillStyle = bg; x.fillRect(0, 0, c.width, c.height); x.strokeStyle = 'rgba(40,36,30,0.7)'; x.lineWidth = 3; x.strokeRect(8, 8, c.width - 16, c.height - 16);
  let f = fs; x.font = `700 ${f}px "Courier Prime"`; x.letterSpacing = '5px'; const mw = x.measureText(s).width; if (mw > c.width - 96) f *= (c.width - 96) / mw; txt(x, s, c.width / 2, c.height / 2 + f * 0.34, `700 ${f}px "Courier Prime"`, fg, { ls: 5 });
  for (const sx of [22, c.width - 22]) { x.fillStyle = '#6d6858'; x.beginPath(); x.arc(sx, c.height / 2, 7, 0, 7); x.fill(); } return tex(c); }
function hazard(x, cx, cy, s) { x.save(); x.translate(cx, cy); x.lineJoin = 'round'; x.fillStyle = '#d9a91f'; x.strokeStyle = '#151310'; x.lineWidth = s * 0.07; x.beginPath(); x.moveTo(0, -s * 0.55); x.lineTo(s * 0.52, s * 0.36); x.lineTo(-s * 0.52, s * 0.36); x.closePath(); x.fill(); x.stroke();
  x.fillStyle = '#151310'; x.beginPath(); [[0.06, -0.3], [-0.12, 0.06], [-0.01, 0.06], [-0.07, 0.28], [0.13, -0.05], [0.02, -0.05], [0.09, -0.3]].forEach(([a, b], i) => (i ? x.lineTo(a * s, b * s) : x.moveTo(a * s, b * s))); x.closePath(); x.fill(); x.restore(); }

function engr(s, w, h) { const c = cnv(Math.round(w * PPMT * 1.5), Math.round(h * PPMT * 1.5)), x = c.getContext('2d'); x.fillStyle = '#1e2020'; x.fillRect(0, 0, c.width, c.height); x.strokeStyle = 'rgba(255,255,255,0.16)'; x.lineWidth = 4; x.strokeRect(7, 7, c.width - 14, c.height - 14);
  let f = c.height * 0.56; x.font = `700 ${f}px "Courier Prime"`; x.letterSpacing = '5px'; const mw = x.measureText(s).width; if (mw > c.width - 46) f *= (c.width - 46) / mw; txt(x, s, c.width / 2, c.height / 2 + f * 0.35, `700 ${f}px "Courier Prime"`, '#efeee9', { ls: 5 }); return tex(c); }
const OPEN = THREE.MathUtils.degToRad(+(q.get('open') || 118));
function knobPlate(kind, labels) { const S = 512, c = cnv(S, S), x = c.getContext('2d'); x.fillStyle = '#1c1e1e'; x.fillRect(0, 0, S, S); x.strokeStyle = 'rgba(255,255,255,0.14)'; x.lineWidth = 5; x.strokeRect(12, 12, S - 24, S - 24);
  for (const [sx, sy] of [[34, 34], [S - 34, 34], [34, S - 34], [S - 34, S - 34]]) { x.fillStyle = '#7c807f'; x.beginPath(); x.arc(sx, sy, 11, 0, 7); x.fill(); }
  const cx = S / 2, cy = S / 2 + 26, R = 150;
  if (kind === 'scale') for (let i = 0; i <= 10; i++) { const p = (-135 + i * 27) * Math.PI / 180; const dx = Math.sin(p), dy = -Math.cos(p); const L = i % 5 === 0 ? 40 : 22; x.strokeStyle = '#ecebe6'; x.lineWidth = i % 5 === 0 ? 9 : 5; x.beginPath(); x.moveTo(cx + dx * R, cy + dy * R); x.lineTo(cx + dx * (R + L), cy + dy * (R + L)); x.stroke();
    if (i % 5 === 0) txt(x, String(i), cx + dx * (R + 82), cy + dy * (R + 82) + 22, '700 62px "Libre Franklin"', '#ecebe6'); }
  else labels.forEach(([s, deg]) => { const p = deg * Math.PI / 180; const dx = Math.sin(p), dy = -Math.cos(p); x.strokeStyle = '#ecebe6'; x.lineWidth = 9; x.beginPath(); x.moveTo(cx + dx * R, cy + dy * R); x.lineTo(cx + dx * (R + 40), cy + dy * (R + 40)); x.stroke();
    let f = 70; x.font = `700 ${f}px "Libre Franklin"`; const mw = x.measureText(s).width; if (mw > 236) f *= 236 / mw; txt(x, s, deg < 0 ? 130 : 382, 94, `700 ${f}px "Libre Franklin"`, '#ecebe6'); });
  return tex(c); }
// çubuk sürgü: siyah kazınmış ölçek levhası (0–10), nikel kenarlı yarık, siyah başlık + beyaz çizgi (dıştaki düğmenin dili)
function faderPlate(T) { const PXM = 4000, w = 0.074, h = T + 0.04; const c = cnv(Math.round(w * PXM), Math.round(h * PXM)), x = c.getContext('2d'); const W2 = c.width, H2 = c.height;
  x.fillStyle = '#1c1e1e'; x.fillRect(0, 0, W2, H2); x.strokeStyle = 'rgba(255,255,255,0.14)'; x.lineWidth = 6; x.strokeRect(14, 14, W2 - 28, H2 - 28);
  for (const [sx, sy] of [[34, 34], [W2 - 34, 34], [34, H2 - 34], [W2 - 34, H2 - 34]]) { x.fillStyle = '#7c807f'; x.beginPath(); x.arc(sx, sy, 12, 0, 7); x.fill(); }
  const sx0 = (w / 2 + 0.011) * PXM, yv = (v) => (0.02 + (1 - v / 10) * T) * PXM;
  for (let i = 0; i <= 10; i++) { const L = i % 5 === 0 ? 46 : 26; x.strokeStyle = '#ecebe6'; x.lineWidth = i % 5 === 0 ? 7 : 4; x.beginPath(); x.moveTo(sx0 - 40 - L, yv(i)); x.lineTo(sx0 - 40, yv(i)); x.stroke();
    if (i % 5 === 0) txt(x, String(i), sx0 - 40 - L - 12, yv(i) + 20, '700 58px "Libre Franklin"', '#ecebe6', { a: 'right' }); }
  return tex(c); }
const fader = (par, x0, y0, z, f, T) => { const w = 0.074, h = T + 0.04; add(par, RB(w, h, 0.003, 0.002, 2), MT.black, [x0, y0, z + 0.0015]); add(par, new THREE.PlaneGeometry(w - 0.002, h - 0.002), M({ map: faderPlate(T), roughness: 0.45 }), [x0, y0, z + 0.0031], [0, 0, 0], null, false);
  const sx = x0 + 0.011; add(par, new THREE.BoxGeometry(0.0075, T + 0.012, 0.0012), M({ color: 0x050505, roughness: 0.9 }), [sx, y0, z + 0.0036], [0, 0, 0], null, false);
  for (const s of [-1, 1]) add(par, new THREE.BoxGeometry(0.0022, T + 0.016, 0.0016), MT.nickel, [sx + s * 0.0052, y0, z + 0.0038], [0, 0, 0], null, false);
  const yk = y0 - h / 2 + 0.02 + f * T; add(par, new THREE.BoxGeometry(0.004, 0.008, 0.012), MT.black, [sx, yk, z + 0.009]); add(par, RB(0.034, 0.024, 0.018, 0.004, 2), MT.black, [sx, yk, z + 0.019]);
  for (const dy of [-0.0068, 0.0068]) add(par, new THREE.BoxGeometry(0.03, 0.0016, 0.0014), M({ color: 0x2c2c2c, roughness: 0.5 }), [sx, yk + dy, z + 0.0284], [0, 0, 0], null, false);
  add(par, new THREE.BoxGeometry(0.031, 0.0028, 0.0012), MT.white, [sx, yk, z + 0.0285], [0, 0, 0], null, false); return new THREE.Vector3(sx, yk, z + 0.028); };
const FADERS = [];
function cardTexS() { const w = 960, h = 640; const c = cnv(w, h), x = c.getContext('2d'); const nz = vnoise(77); const im = x.createImageData(w, h), d = im.data;
  for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) { const k = (j * w + i) * 4; const v = 0.95 + 0.05 * (fbm(nz, i / 70, j / 70, 3) - 0.5) - 0.05 * Math.max(0, 1 - Math.min(i, j, w - i, h - j) / 40); d[k] = 238 * v; d[k + 1] = 231 * v; d[k + 2] = 210 * v; d[k + 3] = 255; } x.putImageData(im, 0, 0);
  x.strokeStyle = 'rgba(40,36,30,0.75)'; x.lineWidth = 4; x.strokeRect(26, 26, w - 52, h - 52); txt(x, TX.card.t, 60, 112, '700 64px "Courier Prime"', '#22201c', { a: 'left', ls: 6 }); x.fillStyle = '#22201c'; x.fillRect(60, 136, w - 120, 4);
  TX.card.l.forEach((s, i) => txt(x, s, 60, 222 + i * 92, '600 54px "Libre Franklin"', '#2c2924', { a: 'left' })); return tex(c); }
function slotTex() { const c = cnv(1024, 96), x = c.getContext('2d'); x.fillStyle = '#9c9f9d'; x.fillRect(0, 0, 1024, 96); x.fillStyle = '#3c3f3e'; for (let i = 0; i < 40; i++) x.fillRect(14 + i * 25.4, 20, 11, 56); return tex(c); }
function spangle() { const S = 1024, c = cnv(S, S), x = c.getContext('2d'); const r = rng(9); x.fillStyle = '#b9bdbb'; x.fillRect(0, 0, S, S); for (let i = 0; i < 900; i++) { const v = 170 + Math.floor(r() * 40); x.fillStyle = `rgb(${v},${v + 3},${v + 2})`; x.beginPath(); const cx = r() * S, cy = r() * S, rr = 10 + r() * 34; for (let k = 0; k < 6; k++) { const a = k * Math.PI / 3 + r() * 0.5; x.lineTo(cx + Math.cos(a) * rr * (0.6 + r() * 0.6), cy + Math.sin(a) * rr * (0.6 + r() * 0.6)); } x.closePath(); x.fill(); }
  const t = tex(c); t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(1.5, 2); return t; }
const knob = (par, x0, y0, z, ang, k = 0.9) => { add(par, CYL(0.04 * k, 0.04 * k, 0.006, 32), MT.black, [x0, y0, z + 0.003], ZF); add(par, CYL(0.026 * k, 0.029 * k, 0.022 * k, 32), MT.black, [x0, y0, z + 0.006 + 0.011 * k], ZF);
  add(par, new THREE.BoxGeometry(0.014 * k, 0.064 * k, 0.014 * k), MT.black, [x0, y0, z + 0.006 + 0.029 * k], [0, 0, ang]); add(par, new THREE.BoxGeometry(0.0034 * k, 0.026 * k, 0.002), MT.white, [x0 - Math.sin(ang) * 0.0138 * k, y0 + Math.cos(ang) * 0.0138 * k, z + 0.006 + 0.0365 * k], [0, 0, ang], null, false); };
const meter = (par, x0, y0, z, lb, f, k = 1, flip = false) => { add(par, RB(0.104 * k, 0.104 * k, 0.02, 0.006, 2), MT.black, [x0, y0, z + (flip ? -0.009 : 0.009)]); if (flip) return; add(par, new THREE.PlaneGeometry(0.084 * k, 0.084 * k), M({ map: meterTex(lb, f), roughness: 0.55 }), [x0, y0, z + 0.0192], [0, 0, 0], null, false);
  add(par, new THREE.PlaneGeometry(0.086 * k, 0.086 * k), M({ color: 0xffffff, roughness: 0.05, transparent: true, opacity: 0.07, envMapIntensity: 1.5, depthWrite: false }), [x0, y0, z + 0.0196], [0, 0, 0], null, false); };
const label = (par, s, x0, y0, z, w = 0.1, h = 0.03) => { add(par, RB(w, h, 0.003, 0.002, 2), MT.black, [x0, y0, z + 0.0015]); add(par, new THREE.PlaneGeometry(w - 0.002, h - 0.002), M({ map: engr(s, w, h), roughness: 0.45 }), [x0, y0, z + 0.0031], [0, 0, 0], null, false); };
function wire(par, pts, r, mat) { const P = pts.map((p) => new THREE.Vector3(...p)); add(par, new THREE.TubeGeometry(new THREE.CatmullRomCurve3(P), 48, r, 8, false), mat); }
const WR = [M({ color: 0x151515, roughness: 0.6 }), M({ color: 0x5a3a22, roughness: 0.6 }), M({ color: 0x2b4f8f, roughness: 0.55 }), M({ color: 0x8a8c86, roughness: 0.6 })];
// ---------- duvar (beton, kalıp derzleri, başlık boyası, kir) ----------
const WALL = { w: 4.6, h: 2.6, cx: 0, cy: CY }; const PPM = FAST ? 380 : 700; const wx0 = WALL.cx - WALL.w / 2, wyT = WALL.cy + WALL.h / 2;
const DEV = [[X.rackL, 1.39, 0.22, 0.42], [X.rackR, 1.39, 0.22, 0.42], [X.clock, 1.475, 0.53, 0.72], [X.ayar, 1.49, 0.54, 0.74], [X.cikis, 1.5, 0.42, 0.52], [0, RUNY, 0.16, 0.16], [X.lampL, RUNY, 0.34, 0.15], [X.lampR, RUNY, 0.34, 0.15]];
const LR = X.lampR - 0.175, LL = X.lampL + 0.175, TE = X.ayar - 0.12, CD = X.clock - 0.212; // boru uçları: sağ/sol lamba, AYARLAR tee'si, saat inişi
const ND = vnoise(61); const damp = (mx) => 0.86 + 0.16 * (fbm(ND, mx * 2.2, 0.5, 4) - 0.5); // yükselen nem çizgisi
const RUST = [[0.14, RUNY - 0.01], [0.19, RUNY - 0.01], [-0.275, RUNY - 0.01], [-0.225, RUNY - 0.01], [CD - 0.025, 1.963], [CD + 0.025, 1.963],
  ...[X.lampL, X.lampR].flatMap((lx) => [[lx - 0.152, RUNY - 0.006], [lx + 0.152, RUNY - 0.006]]), [-0.058, RUNY - 0.082], [0.058, RUNY - 0.082],
  ...[X.cikis - 0.035, X.cikis + 0.045].flatMap((cx) => [2.02, 2.38, 2.74].flatMap((yy) => [[cx - 0.026, yy - 0.006], [cx + 0.026, yy - 0.006]])),
  ...PL.xs.flatMap((px) => [[px - PL.w / 2 + 0.02, PL.y - PL.h / 2], [px + PL.w / 2 - 0.02, PL.y - PL.h / 2]]),
  [X.rackL - 0.09, 1.17], [X.rackL + 0.09, 1.17], [X.rackR - 0.09, 1.17], [X.rackR + 0.09, 1.17], [X.clock - 0.2, 1.137], [X.clock + 0.21, 1.137], [X.ayar - 0.22, 1.118], [X.ayar + 0.12, 1.118], [X.cikis - 0.16, 1.238], [X.cikis + 0.1, 1.238]];
const wallSet = concrete({ w: Math.round(WALL.w * PPM), h: Math.round(WALL.h * PPM), ppm: PPM, x0: wx0, yTop: wyT, seed: 17, base: '#8b8881', panel: [1.2, 2.4], panelOff: [0.6, 0.5], nStrength: 3.4, paintWear: (mx, my) => (my < 2.36 ? 0.25 : 0.7),
  ties: [-2.1, -1.5, -0.9, -0.3, 0.3, 0.9, 1.5, 2.1].flatMap((x) => [[x, 2.845], [x, 0.835]]),
  paint: (x, PX, PY) => { x.fillStyle = '#211f1c'; let fs = 200; x.font = `800 ${fs}px "Big Shoulders Stencil Display"`; const capR = x.measureText('SONALTER').actualBoundingBoxAscent / fs; fs = (0.205 * PPM) / capR;
    x.font = `800 ${fs}px "Big Shoulders Stencil Display"`; x.letterSpacing = fs * 0.035 + 'px'; x.textAlign = 'center'; x.fillText(TX.title, PX(0), PY(2.44));
    { x.save(); x.filter = `blur(${0.005 * PPM}px)`; x.globalAlpha = 0.26; x.fillText(TX.title, PX(0), PY(2.44)); x.restore(); // sprey taşması
      const y0 = Math.round(PY(2.446)), x0 = Math.round(PX(-1.3)), row = x.getImageData(x0, y0, Math.round(2.6 * PPM), 1).data; const xs = []; for (let i = 0; i < row.length / 4; i += 3) if (row[i * 4 + 3] > 220) xs.push(x0 + i);
      const r = rng(13); x.save(); x.fillStyle = '#211f1c'; for (let k = 0; k < 9 && xs.length; k++) { const dx = xs[Math.floor(r() * xs.length)], L = (0.008 + Math.pow(r(), 2) * 0.05) * PPM, wd = (0.0022 + r() * 0.0022) * PPM; x.beginPath(); x.moveTo(dx - wd / 2, y0); x.lineTo(dx + wd / 2, y0); x.lineTo(dx + wd * 0.3, y0 + L); x.arc(dx, y0 + L, wd * 0.42, 0, Math.PI); x.lineTo(dx - wd * 0.3, y0 + L); x.closePath(); x.fill(); } x.restore(); }
    let f2 = 100; x.font = `700 ${f2}px "Courier Prime"`; const c2 = x.measureText('SHELTER').actualBoundingBoxAscent / f2; f2 = (0.033 * PPM) / c2; x.font = `700 ${f2}px "Courier Prime"`; x.letterSpacing = f2 * 0.15 + 'px'; x.fillText(TX.sub, PX(0), PY(2.294));
    x.letterSpacing = '0px'; x.textAlign = 'left';
    { const r = rng(91); x.save(); x.filter = `blur(${0.0016 * PPM}px)`; RUST.forEach(([mx, my], i) => rust(x, PX(mx), PY(my), (0.06 + r() * 0.24) * PPM, (0.01 + r() * 0.012) * PPM, 0.16 + r() * 0.16, 300 + i)); x.restore(); } // pas akıntıları
    x.save(); x.filter = `blur(${0.002 * PPM}px)`; for (const [mx, my, rw, rh, s] of [[-1.56, 1.72, 0.13, 0.08, 3], [1.52, 1.08, 0.1, 0.07, 5]]) { const r = rng(s); x.fillStyle = 'rgba(150,146,137,0.2)'; x.beginPath(); for (let k = 0; k < 14; k++) { const a = (k / 14) * Math.PI * 2; const rr = 0.75 + r() * 0.35; x.lineTo(PX(mx + Math.cos(a) * rw / 2 * rr), PY(my + Math.sin(a) * rh / 2 * rr)); } x.closePath(); x.fill(); } x.restore(); // eski dübel yamaları
    { const n = vnoise(57); x.save(); x.filter = `blur(${0.006 * PPM}px)`; for (let mx = wx0; mx < wx0 + WALL.w; mx += 0.01) { const a = Math.min(0.42, 0.08 + 0.9 * Math.max(0, fbm(n, mx * 6, 1.3, 3) - 0.47)); x.fillStyle = `rgba(212,208,196,${a})`; x.fillRect(PX(mx), PY(damp(mx) + 0.006), 0.012 * PPM, 0.034 * PPM); } x.restore(); } }, // kireçlenme
  dirt: (x, PX, PY) => { x.save(); x.filter = `blur(${0.016 * PPM}px)`; x.fillStyle = 'rgba(0,0,0,0.5)'; for (const [cx, cy, w, h] of DEV) x.fillRect(PX(cx - w / 2 - 0.006), PY(cy + h / 2 + 0.006), (w + 0.012) * PPM, (h + 0.012) * PPM);
    for (const px of PL.xs) x.fillRect(PX(px - PL.w / 2), PY(PL.y + PL.h / 2), PL.w * PPM, PL.h * PPM); x.restore();
    for (const [cx, cy, w, h] of DEV.slice(0, 5)) { const g = x.createLinearGradient(0, PY(cy - h / 2), 0, PY(cy - h / 2 - 0.3)); g.addColorStop(0, 'rgba(0,0,0,0.2)'); g.addColorStop(1, 'rgba(0,0,0,0)'); x.save(); x.filter = `blur(${0.025 * PPM}px)`; x.fillStyle = g; x.fillRect(PX(cx - w * 0.4), PY(cy - h / 2), w * 0.8 * PPM, 0.3 * PPM); x.restore(); }
    x.save(); x.filter = `blur(${0.008 * PPM}px)`; x.strokeStyle = 'rgba(0,0,0,0.35)'; x.lineWidth = 0.03 * PPM; x.beginPath(); x.moveTo(PX(LL), PY(RUNY)); x.lineTo(PX(LR), PY(RUNY)); x.moveTo(PX(TE), PY(RUNY)); x.lineTo(PX(TE), PY(1.86));
      x.moveTo(PX(X.lampL - 0.18), PY(RUNY)); x.lineTo(PX(CD), PY(RUNY)); x.lineTo(PX(CD), PY(1.84)); for (const cxx of [X.cikis - 0.035, X.cikis + 0.045]) { x.moveTo(PX(cxx), PY(3.2)); x.lineTo(PX(cxx), PY(1.76)); } x.stroke(); x.restore();
    { const r = rng(23); for (let i = -3; i <= 3; i++) for (let j = -1; j <= 1; j++) { x.fillStyle = `rgba(0,0,0,${(r() * 0.07).toFixed(3)})`; x.fillRect(PX(0.6 + i * 1.2 - 1.2), PY(0.5 + j * 2.4 + 2.4), 1.2 * PPM, 2.4 * PPM); } } // kalıp panelleri arası ton farkı
    { const g = x.createLinearGradient(0, 0, 0, PY(2.8)); g.addColorStop(0, 'rgba(0,0,0,0.34)'); g.addColorStop(1, 'rgba(0,0,0,0)'); x.fillStyle = g; x.fillRect(0, 0, WALL.w * PPM, PY(2.8)); } // tavan kiri
    { const r = rng(37); x.save(); x.filter = `blur(${0.003 * PPM}px)`; for (let i = 0; i < 95; i++) { const sx = wx0 + r() * WALL.w, seam = r() < 0.4; const mx = seam ? 0.6 + Math.round((sx - 0.6) / 1.2) * 1.2 + (r() - 0.5) * 0.08 : sx; const y0s = r() < 0.6 ? 2.9 + (r() - 0.5) * 0.02 : wyT; const L = 0.12 + Math.pow(r(), 1.8) * 1.4, wd = 0.006 + r() * 0.03, a = 0.06 + r() * 0.17;
        const g = x.createLinearGradient(0, PY(y0s), 0, PY(y0s - L)); g.addColorStop(0, `rgba(0,0,0,${a})`); g.addColorStop(0.6, `rgba(0,0,0,${a * 0.6})`); g.addColorStop(1, 'rgba(0,0,0,0)'); x.fillStyle = g; x.beginPath(); x.moveTo(PX(mx - wd / 2), PY(y0s)); x.lineTo(PX(mx + wd / 2), PY(y0s)); x.lineTo(PX(mx + wd * 0.2 + (r() - 0.5) * 0.01), PY(y0s - L)); x.lineTo(PX(mx - wd * 0.2 + (r() - 0.5) * 0.01), PY(y0s - L)); x.closePath(); x.fill(); } x.restore(); } // derzden su izleri
    for (const lx of [X.lampL, X.lampR]) { x.save(); x.translate(PX(lx), PY(RUNY + 0.2)); x.scale(1, 1.5); const g = x.createRadialGradient(0, 0, 0, 0, 0, 0.26 * PPM); g.addColorStop(0, 'rgba(0,0,0,0.26)'); g.addColorStop(1, 'rgba(0,0,0,0)'); x.fillStyle = g; x.beginPath(); x.arc(0, 0, 0.26 * PPM, 0, 7); x.fill(); x.restore(); } // lamba isi
    { x.save(); x.filter = `blur(${0.004 * PPM}px)`; x.fillStyle = 'rgba(0,0,0,0.2)'; x.beginPath(); x.moveTo(0, PY(0.4)); for (let mx = wx0; mx <= wx0 + WALL.w + 0.02; mx += 0.02) x.lineTo(PX(mx), PY(damp(mx))); x.lineTo(PX(wx0 + WALL.w + 0.02), PY(0.4)); x.closePath(); x.fill();
      x.strokeStyle = 'rgba(0,0,0,0.24)'; x.lineWidth = 0.008 * PPM; x.beginPath(); for (let mx = wx0; mx <= wx0 + WALL.w + 0.02; mx += 0.02) x.lineTo(PX(mx), PY(damp(mx))); x.stroke(); x.restore(); } } }); // yükselen nem
const wall = add(scene, new THREE.PlaneGeometry(WALL.w, WALL.h), M({ map: wallSet.map, roughnessMap: wallSet.roughnessMap, normalMap: wallSet.normalMap, roughness: 1, metalness: 0, envMapIntensity: 0.12 }), [WALL.cx, WALL.cy, 0], [0, 0, 0], null, false);

// ---------- PUANTAJ saati ----------
{ const g = new THREE.Group(); g.position.x = X.clock; g.rotation.z = 0.0035; scene.add(g); const bw = 0.5, bh = 0.6, bd = 0.22, y0 = 1.16, yc = y0 + bh / 2;
  add(g, RB(bw, bh, bd, 0.022, 4), MT.green, [0, yc, bd / 2]);
  front(g, bw - 0.044, bh - 0.044, paintedPanel({ w: 912, h: 1112, color: '#35413b', seed: 21, wear: 0.35, grime: 0.5, chip: '#6c716d', rough: 0.42, metal: 0.25, edge: 0.02, draw: (x, w, h) => { x.save(); x.globalAlpha = 0.5; x.strokeStyle = '#1a201d'; x.lineWidth = 10; x.beginPath(); x.arc(w / 2, (0.278 - 0.09) * 2000, 0.168 * 2000, 0, 7); x.stroke(); x.restore();
    x.save(); x.filter = 'blur(1.5px)'; rust(x, 26, 28, 90, 10, 0.3, 40); rust(x, 886, 28, 120, 10, 0.32, 41); x.restore(); smudge(x, w / 2, 826, 300, 70, 0.16); smudge(x, w / 2 + 150, 880, 120, 60, 0.1); smudge(x, w / 2, h - 40, 420, 60, 0.12); } }), bd + 0.0006, [0, yc]);
  add(g, RB(0.53, 0.046, 0.236, 0.008, 2), MT.greenD, [0, y0 - 0.022, 0.118]);
  add(g, RB(0.47, 0.076, 0.14, 0.014, 3), MT.cream, [0, y0 + bh + 0.034, 0.07]);
  add(g, CYL(0.021, 0.023, 0.012, 24), MT.chrome, [0, y0 + bh + 0.078, 0.08]); add(g, CYL(0.0075, 0.0075, 0.1, 12), MT.chrome, [0, y0 + bh + 0.13, 0.08]); add(g, new THREE.SphereGeometry(0.021, 24, 16), MT.black, [0, y0 + bh + 0.19, 0.08]);
  const dyc = y0 + 0.39; add(g, new THREE.CircleGeometry(0.152, 96), M({ map: dialTex(), roughness: 0.6 }), [0, dyc, bd + 0.004], [0, 0, 0], null, false);
  add(g, new THREE.TorusGeometry(0.159, 0.012, 20, 96), MT.chrome, [0, dyc, bd + 0.007]); add(g, new THREE.TorusGeometry(0.149, 0.004, 10, 96), MT.black, [0, dyc, bd + 0.005], [0, 0, 0], null, false);
  const hand = (a, len, wd, z) => { const m = add(g, new THREE.BoxGeometry(wd, len, 0.003), MT.black, [Math.sin(a) * (len / 2 - 0.018), dyc + Math.cos(a) * (len / 2 - 0.018), z], [0, 0, -a]); m.castShadow = true; };
  hand(((8 + 20 / 60) / 12) * Math.PI * 2, 0.105, 0.011, bd + 0.0065); hand((20 / 60) * Math.PI * 2, 0.15, 0.0075, bd + 0.0085); add(g, CYL(0.008, 0.008, 0.006, 16), MT.black, [0, dyc, bd + 0.009], ZF);
  { const R = 0.42, th = Math.asin(0.152 / R); const gl = add(g, new THREE.SphereGeometry(R, 64, 12, 0, Math.PI * 2, 0, th), M({ color: 0xffffff, roughness: 0.04, metalness: 0, transparent: true, opacity: 0.1, envMapIntensity: 1.6, depthWrite: false }), [0, dyc, bd + 0.006 - R * Math.cos(th)], ZF, null, false); gl.receiveShadow = false; }
  // kart yuvası + tarih pencereleri
  const sy = y0 + 0.165; add(g, RB(0.27, 0.058, 0.016, 0.006, 2), MT.chrome, [0, sy, bd + 0.003]); add(g, new THREE.BoxGeometry(0.25, 0.044, 0.006), MT.black, [0, sy, bd + 0.0085], [0, 0, 0], null, false); add(g, new THREE.BoxGeometry(0.21, 0.006, 0.002), M({ color: 0x050505, roughness: 0.9 }), [0, sy + 0.012, bd + 0.0118], [0, 0, 0], null, false);
  { const c = cnv(420, 60), x = c.getContext('2d'); x.fillStyle = '#121212'; x.fillRect(0, 0, 420, 60); ['26', '08', '20'].forEach((s, i) => { x.fillStyle = '#d8d0b8'; x.fillRect(48 + i * 120, 8, 84, 44); txt(x, s, 90 + i * 120, 44, '700 38px "Courier Prime"', '#1a1814'); });
    add(g, new THREE.PlaneGeometry(0.21, 0.03), M({ map: tex(c), roughness: 0.5 }), [0, sy - 0.006, bd + 0.0116], [0, 0, 0], null, false); }
  add(g, new THREE.BoxGeometry(0.215, 0.048, 0.004), MT.chrome, [0, y0 + 0.085, bd + 0.002]); add(g, new THREE.PlaneGeometry(0.205, 0.04), M({ map: smallPlate(TX.clock, 0.205, 0.04), roughness: 0.5 }), [0, y0 + 0.085, bd + 0.0042], [0, 0, 0], null, false);
  for (const [sx, sy2] of [[-0.215, 0.27], [0.215, 0.27], [-0.215, -0.27], [0.215, -0.27]]) screw(g, sx, yc + sy2, bd + 0.001, 0.0048);
}
// ---------- kart rafları ----------
function rack(xc, card, n) { const g = new THREE.Group(); g.position.x = xc; g.rotation.z = n === 1 ? 0.006 : -0.004; scene.add(g); const yb = 1.18, bh = 0.42;
  add(g, RB(0.22, bh, 0.008, 0.004, 2), MT.galv, [0, yb + bh / 2, 0.004]); front(g, 0.212, bh - 0.008, paintedPanel({ w: 424, h: 824, color: '#8e928d', seed: 31 + n, wear: 0.35, grime: 0.7, rough: 0.42, metal: 0.55 }), 0.0082, [0, yb + bh / 2]);
  add(g, RB(0.2, 0.024, 0.032, 0.006, 2), MT.galv, [0, yb + bh - 0.032, 0.024]); for (const s of [-1, 1]) screw(g, s * 0.085, yb + bh - 0.032, 0.041, 0.0042);
  const up = HOVER === 'devam' && n === 1 ? 1 : 0; add(g, new THREE.PlaneGeometry(0.165, 0.29), M({ map: cardTex(card[0], card[1], n), roughness: 0.85 }), [0, yb + 0.035 + 0.145 + up * 0.045, 0.03 + up * 0.008], [0, 0, 0.012 * (n === 1 ? 1 : -1) - up * 0.035]);
  const pk = new THREE.Group(); pk.position.set(0, yb, 0); scene.add(pk); pk.position.x = xc; pk.rotation.z = g.rotation.z;
  add(pk, RB(0.204, 0.13, 0.006, 0.003, 2), MT.galv, [0, 0.065, 0.062], [-0.1, 0, 0]); front(pk, 0.198, 0.124, paintedPanel({ w: 396, h: 248, color: '#8a8e89', seed: 41 + n, wear: 0.5, grime: 1, rough: 0.42, metal: 0.55 }), 0.0655, [0, 0.065]).rotation.x = -0.1;
  for (const s of [-1, 1]) add(pk, new THREE.BoxGeometry(0.005, 0.13, 0.06), MT.galv, [s * 0.1, 0.065, 0.034]); add(pk, new THREE.BoxGeometry(0.204, 0.005, 0.064), MT.galv, [0, 0.0025, 0.034]);
  for (const s of [-1, 1]) screw(g, s * 0.09, yb + 0.15, 0.009, 0.0042); }
rack(X.rackL, TX.card1, 1); rack(X.rackR, TX.card2, 2);
// ---------- gösterge lambası ----------
const lampMat = { g: M({ color: 0x1f6a2e, emissive: 0x2cff5a, emissiveIntensity: 1.6, roughness: 0.25 }), r: M({ color: 0x6a1a14, emissive: 0xff3a22, emissiveIntensity: 1.4, roughness: 0.25 }), y: M({ color: 0x6a5414, emissive: 0xffc23a, emissiveIntensity: 1.4, roughness: 0.25 }) };
const ind = (par, x, y, z, k) => { add(par, CYL(0.021, 0.023, 0.012, 24), MT.chrome, [x, y, z + 0.006], ZF); add(par, new THREE.SphereGeometry(0.0155, 24, 12, 0, Math.PI * 2, 0, Math.PI / 2), lampMat[k], [x, y, z + 0.011], ZF, null, false); };
// ---------- AYARLAR dolabı: view=set → açık (M1), aksi hâlde kapalı (M0) ----------
if (VIEW === 'set') { const g = new THREE.Group(); g.position.x = X.ayar; scene.add(g); const w = 0.54, h = 0.74, d = 0.22, y0 = 1.12, yc = y0 + h / 2, t = 0.016;
  // kabuk: dışı ve içi aynı gri boya (menüdeki dolap gövdesi)
  const shell = (geo, p) => add(g, geo, MT.greyA, p);
  shell(RB(w, h, 0.012, 0.004, 2), [0, yc, 0.006]); for (const s of [-1, 1]) { shell(RB(t, h, d, 0.005, 2), [s * (w / 2 - t / 2), yc, d / 2]); shell(RB(w, t, d, 0.005, 2), [0, yc + s * (h / 2 - t / 2), d / 2]); }
  { const set = paintedPanel({ w: 1024, h: 1400, color: '#a2a7a5', seed: 83, wear: 0.45, grime: 1.2, rough: 0.5, metal: 0.25, edge: 0 }); add(g, new THREE.PlaneGeometry(w - 2 * t, h - 2 * t), M({ map: set.map, roughnessMap: set.roughnessMap, metalnessMap: set.metalnessMap, normalMap: set.normalMap, roughness: 1, metalness: 1 }), [0, yc, 0.0125], [0, 0, 0], null, false); }
  for (const s of [-1, 1]) { add(g, new THREE.BoxGeometry(0.008, h - 2 * t, 0.006), MT.rubber, [s * (w / 2 - t - 0.004), yc, d - 0.004]); add(g, new THREE.BoxGeometry(w - 2 * t, 0.008, 0.006), MT.rubber, [0, yc + s * (h / 2 - t - 0.004), d - 0.004]); }
  // montaj plakası (galvaniz) + kablo kanalı + iç lamba
  const pz = 0.03; const mpW = w - 2 * t - 0.03, mpH = h - 2 * t - 0.03; add(g, RB(mpW, mpH, 0.004, 0.002, 2), M({ map: spangle(), color: 0xffffff, metalness: 0.7, roughness: 0.4, envMapIntensity: 0.5 }), [0, yc, pz - 0.002]);
  for (const [sx, sy] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) screw(g, sx * (mpW / 2 - 0.016), yc + sy * (mpH / 2 - 0.016), pz, 0.005);
  { const dw = mpW - 0.05; add(g, RB(dw, 0.04, 0.042, 0.004, 2), M({ color: 0x9a9d9b, roughness: 0.62 }), [0, yc + 0.282, pz + 0.021]); add(g, new THREE.PlaneGeometry(dw - 0.004, 0.032), M({ map: slotTex(), roughness: 0.6 }), [0, yc + 0.282, pz + 0.0425], [0, 0, 0], null, false); }
  add(g, RB(0.28, 0.012, 0.018, 0.004, 2), M({ color: 0x2a2a2a, emissive: 0xfff1d8, emissiveIntensity: 0.85, roughness: 0.4 }), [0, yc + h / 2 - t - 0.012, 0.16]);
  // üst sıra: dört kanal göstergesi + lamba; orta: dört çubuk sürgü (0–10) + etiket
  const xs = [-0.168, -0.056, 0.056, 0.168]; const vol = [8, 5, 7, 9];
  const FT = 0.13, FY = yc + 0.002;
  xs.forEach((mx, i) => { meter(g, mx, yc + 0.196, pz, 'dB', vol[i] / 10, 0.92); ind(g, mx, yc + 0.12, pz, 'g'); FADERS.push(fader(g, mx, FY, pz, vol[i] / 10, FT).add(g.position)); label(g, TX.ch[i], mx, yc - 0.104, pz, 0.1, 0.03);
    wire(g, [[mx - 0.02, yc + 0.247, pz + 0.012], [mx - 0.02, yc + 0.256, pz + 0.016], [mx - 0.022, yc + 0.262, pz + 0.02]], 0.003, WR[i % 4]); wire(g, [[mx + 0.02, yc + 0.247, pz + 0.012], [mx + 0.021, yc + 0.256, pz + 0.016], [mx + 0.024, yc + 0.262, pz + 0.02]], 0.003, WR[(i + 2) % 4]); });
  // alt sıra: SES (kapalı/açık), DİL · LANGUAGE (Türkçe/English), YALNIZ OYUNDA (kör kapak)
  const by = yc - 0.198; const bx = [-0.165, 0.008, 0.168]; const KP = 0.104, ko = 0.0053;
  add(g, new THREE.PlaneGeometry(KP, KP), M({ map: knobPlate('two', [[TX.off, -45], [TX.on, 45]]), roughness: 0.45 }), [bx[0], by, pz + 0.0015], [0, 0, 0], null, false); knob(g, bx[0], by - ko, pz + 0.002, -45 * Math.PI / 180, 0.9); ind(g, -0.087, by - 0.004, pz, 'g');
  add(g, new THREE.PlaneGeometry(KP, KP), M({ map: knobPlate('two', [['TÜRKÇE', -45], ['ENGLISH', 45]]), roughness: 0.45 }), [bx[1], by, pz + 0.0015], [0, 0, 0], null, false); knob(g, bx[1], by - ko, pz + 0.002, (LG === 'en' ? -45 : 45) * Math.PI / 180, 0.9);
  add(g, RB(0.096, 0.096, 0.006, 0.004, 2), MT.greyA, [bx[2], by, pz + 0.003]); for (const [sx, sy] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) screw(g, bx[2] + sx * 0.035, by + sy * 0.035, pz + 0.006, 0.0042);
  label(g, TX.ses, bx[0], by - 0.088, pz, 0.11, 0.032); label(g, 'DİL · LANGUAGE', bx[1], by - 0.088, pz, 0.15, 0.032); label(g, TX.only, bx[2], by - 0.088, pz, 0.14, 0.032);
  for (const [sx, i] of [[-0.12, 0], [0.0, 1], [0.12, 2]]) { const gl = glandAt(X.ayar + sx, y0 + 0.006, d * 0.5, 'y'); gl.rotation.x = Math.PI; }
  // kapak: menüdeki kapağın aynısı (dış yüz) + iç yüzde lamba/gösterge/şalter arkaları ve AYAR KARTI cebi
  const hg = new THREE.Group(); hg.position.set(-w / 2, 0, d + 0.002); hg.rotation.y = -OPEN; g.add(hg); const DT = 0.02;
  add(hg, RB(w, h, DT, 0.012, 3), MT.greyA, [w / 2, yc, -DT / 2]);
  const pw = w - 0.028, ph = h - 0.028; const P2 = (mx, my) => [(mx + pw / 2) * 2000, (ph / 2 - my) * 2000];
  front(hg, pw, ph, paintedPanel({ w: Math.round(pw * 2000), h: Math.round(ph * 2000), color: '#a2a7a5', seed: 51, wear: 1, grime: 1.1, rough: 0.5, metal: 0.25, edge: 0.016, draw: (x, W2, H2) => {
    x.save(); x.strokeStyle = 'rgba(25,27,27,0.85)'; x.lineWidth = 5; x.strokeRect(22, 22, W2 - 44, H2 - 44); x.restore(); hazard(x, ...P2(0, -0.25), 0.13 * 2000); txt(x, '4', ...P2(0, -0.118), '600 66px "Libre Franklin"', '#1d1f1f'); } }), 0.0006, [w / 2, yc]);
  for (const [i, k] of [[-1, 'g'], [0, 'r'], [1, 'y']]) ind(hg, w / 2 + i * 0.12, yc + 0.3, 0, k); [['V', 0.62], ['A', 0.34], ['Hz', 0.5]].forEach(([lb, f], i) => meter(hg, w / 2 + (i - 1) * 0.13, yc + 0.165, 0, lb, f)); knob(hg, w / 2, yc - 0.03, 0, -0.785, 1); label(hg, TX.doorTag, w / 2, yc + 0.072, 0, 0.17, 0.032);
  add(hg, CYL(0.0135, 0.0135, 0.014, 24), MT.chrome, [w / 2 + 0.205, yc - 0.06, 0.007], ZF); add(hg, new THREE.BoxGeometry(0.0034, 0.012, 0.003), MT.black, [w / 2 + 0.205, yc - 0.06, 0.0145], [0, 0, 0], null, false); add(hg, RB(0.03, 0.05, 0.014, 0.003, 2), MT.cast, [w / 2 + 0.205, yc - 0.06, -DT - 0.007]); add(hg, new THREE.BoxGeometry(0.06, 0.014, 0.005), MT.galv, [w / 2 + 0.215, yc - 0.06, -DT - 0.016]);
  { const set = paintedPanel({ w: Math.round(pw * 1400), h: Math.round(ph * 1400), color: '#a5aaa8', seed: 53, wear: 0.4, grime: 0.7, rough: 0.5, metal: 0.25, edge: 0.0, draw: (x, W2, H2) => { x.save(); x.strokeStyle = 'rgba(25,27,27,0.5)'; x.lineWidth = 4; x.strokeRect(30, 30, W2 - 60, H2 - 60); x.restore(); } });
    const m = add(hg, new THREE.PlaneGeometry(pw, ph), M({ map: set.map, roughnessMap: set.roughnessMap, metalnessMap: set.metalnessMap, normalMap: set.normalMap, roughness: 1, metalness: 1 }), [w / 2, yc, -DT - 0.0006], [0, Math.PI, 0], null, false); }
  const iz = -DT; for (const i of [-1, 0, 1]) { add(hg, CYL(0.017, 0.017, 0.034, 20), MT.black, [w / 2 + i * 0.12, yc + 0.3, iz - 0.017], ZF); add(hg, CYL(0.006, 0.006, 0.012, 10), MT.nickel, [w / 2 + i * 0.12, yc + 0.3, iz - 0.04], ZF); }
  [-0.13, 0, 0.13].forEach((mx) => { add(hg, CYL(0.027, 0.027, 0.03, 28), M({ color: 0x1c1c1c, roughness: 0.5, metalness: 0.3 }), [w / 2 + mx, yc + 0.165, iz - 0.018], ZF); for (const s of [-1, 1]) add(hg, CYL(0.005, 0.005, 0.016, 10), MT.nickel, [w / 2 + mx + s * 0.014, yc + 0.165, iz - 0.042], ZF); });
  add(hg, RB(0.058, 0.058, 0.044, 0.004, 2), MT.black, [w / 2, yc - 0.03, iz - 0.022]);
  [[-0.12, yc + 0.3], [0, yc + 0.3], [0.12, yc + 0.3], [-0.13, yc + 0.165], [0, yc + 0.165], [0.13, yc + 0.165], [0, yc - 0.03]].forEach(([mx, my], i) => wire(hg, [[w / 2 + mx, my, iz - 0.03], [w / 2 + mx - 0.02, my + 0.01, iz - 0.045], [0.07, yc + 0.08 - i * 0.012, iz - 0.04], [0.03, yc + 0.02 - i * 0.01, iz - 0.02]], 0.0028, WR[i % 4]));
  { const px = w / 2, py = yc - 0.215; add(hg, RB(0.34, 0.22, 0.01, 0.006, 2), M({ color: 0x3a3d3c, roughness: 0.6 }), [px, py, iz - 0.005]); add(hg, RB(0.34, 0.05, 0.026, 0.006, 2), M({ color: 0x4a4e4d, roughness: 0.55 }), [px, py - 0.088, iz - 0.016]);
    add(hg, new THREE.PlaneGeometry(0.31, 0.207), M({ map: cardTexS(), roughness: 0.85 }), [px, py + 0.032, iz - 0.0125], [0, Math.PI, 0], null, false); }
  for (const s of [-1, 1]) add(g, CYL(0.0085, 0.0085, 0.075, 16), MT.galv, [-w / 2 - 0.006, yc + s * 0.26, d - 0.004]);
  // iç ışık (kabin lambası)
  { const s = new THREE.SpotLight(0xfff1dc, +(q.get('ii') || 0.42), 0, 1.2, 0.9, 2); s.position.set(X.ayar, yc + 0.33, 0.16); s.target.position.set(X.ayar, yc - 0.25, 0.02); scene.add(s, s.target); s.castShadow = true; s.shadow.mapSize.set(1024, 1024); s.shadow.camera.near = 0.02; s.shadow.camera.far = 1.2; s.shadow.bias = -0.0002; s.shadow.radius = 3; }
}
else { const g = new THREE.Group(); g.position.x = X.ayar; g.rotation.z = -0.002; scene.add(g); const w = 0.54, h = 0.74, d = 0.22, y0 = 1.12, yc = y0 + h / 2;
  add(g, RB(w, h, d, 0.014, 3), MT.greyA, [0, yc, d / 2]);
  const pw = w - 0.028, ph = h - 0.028; const P2 = (mx, my) => [(mx + pw / 2) * 2000, (ph / 2 - my) * 2000];
  front(g, pw, ph, paintedPanel({ w: Math.round(pw * 2000), h: Math.round(ph * 2000), color: '#a2a7a5', seed: 51, wear: 1, grime: 1.1, rough: 0.5, metal: 0.25, edge: 0.016, draw: (x, W2, H2) => {
    x.save(); x.strokeStyle = 'rgba(25,27,27,0.85)'; x.lineWidth = 5; x.strokeRect(22, 22, W2 - 44, H2 - 44); x.strokeStyle = 'rgba(255,255,255,0.18)'; x.lineWidth = 2; x.strokeRect(27, 27, W2 - 54, H2 - 54); x.restore();
    hazard(x, ...P2(0, -0.25), 0.13 * 2000); txt(x, '4', ...P2(0, -0.118), '600 66px "Libre Franklin"', '#1d1f1f');
    for (const [i, s] of ['0', '1', '2', '3', '4'].entries()) { const a = -Math.PI * 0.75 + i * Math.PI * 0.375; const [cx, cy] = P2(0, -0.03); txt(x, s, cx + Math.cos(a) * 92, cy + Math.sin(a) * 92 + 12, '600 32px "Libre Franklin"', '#2a2c2c'); }
    smudge(x, ...P2(0, -0.03), 120, 120, 0.16); smudge(x, ...P2(0.205, -0.06), 70, 110, 0.2); smudge(x, ...P2(0.22, 0.02), 40, 260, 0.12); x.save(); x.filter = 'blur(1.5px)'; rust(x, ...P2(-0.2, -0.33), 60, 9, 0.22, 7); rust(x, ...P2(0.15, -0.33), 50, 8, 0.2, 8); x.restore(); } }), d + 0.0006, [0, yc]);
  for (const [i, k] of [[-1, 'g'], [0, 'r'], [1, 'y']]) ind(g, i * 0.12, yc + 0.3, d, k);
  [['V', 0.62], ['A', 0.34], ['Hz', 0.5]].forEach(([lb, f], i) => { const mx = (i - 1) * 0.13, my = yc + 0.165; add(g, RB(0.104, 0.104, 0.02, 0.006, 2), MT.black, [mx, my, d + 0.009]); add(g, new THREE.PlaneGeometry(0.084, 0.084), M({ map: meterTex(lb, f), roughness: 0.55 }), [mx, my, d + 0.0192], [0, 0, 0], null, false);
    add(g, new THREE.PlaneGeometry(0.086, 0.086), M({ color: 0xffffff, roughness: 0.05, transparent: true, opacity: 0.07, envMapIntensity: 1.5, depthWrite: false }), [mx, my, d + 0.0196], [0, 0, 0], null, false); });
  add(g, CYL(0.04, 0.04, 0.006, 32), MT.black, [0, yc - 0.03, d + 0.003], ZF); add(g, CYL(0.026, 0.029, 0.022, 32), MT.black, [0, yc - 0.03, d + 0.017], ZF); add(g, new THREE.BoxGeometry(0.014, 0.064, 0.014), MT.black, [0, yc - 0.03, d + 0.034], [0, 0, -0.785]); add(g, new THREE.BoxGeometry(0.003, 0.026, 0.002), MT.white, [0.0098, yc - 0.03 + 0.0098, d + 0.0415], [0, 0, -0.785], null, false);
  add(g, CYL(0.0135, 0.0135, 0.014, 24), MT.chrome, [0.205, yc - 0.06, d + 0.007], ZF); add(g, new THREE.BoxGeometry(0.0034, 0.012, 0.003), MT.black, [0.205, yc - 0.06, d + 0.0145], [0, 0, 0], null, false);
  add(g, RB(0.17, 0.032, 0.003, 0.002, 2), MT.black, [0, yc + 0.072, d + 0.0015]); add(g, new THREE.PlaneGeometry(0.168, 0.03), M({ map: engr(TX.doorTag, 0.17, 0.032), roughness: 0.45 }), [0, yc + 0.072, d + 0.0031], [0, 0, 0], null, false);
  for (const s of [-1, 1]) add(g, CYL(0.0085, 0.0085, 0.075, 16), MT.galv, [-w / 2 - 0.003, yc + s * 0.26, d - 0.012]);
}
// ---------- ÇIKIŞ (ana şalter) ----------
{ const g = new THREE.Group(); g.position.x = X.cikis; g.rotation.z = 0.003; scene.add(g); const w = 0.42, h = 0.52, d = 0.2, y0 = 1.24, yc = y0 + h / 2;
  add(g, RB(w, h, d, 0.014, 3), MT.greyC, [0, yc, d / 2]);
  const pw = w - 0.028, ph = h - 0.028; const P2 = (mx, my) => [(mx + pw / 2) * 2000, (ph / 2 - my) * 2000];
  front(g, pw, ph, paintedPanel({ w: Math.round(pw * 2000), h: Math.round(ph * 2000), color: '#8d9493', seed: 61, wear: 1, grime: 1.1, rough: 0.5, metal: 0.25, edge: 0.016, draw: (x, W2, H2) => {
    x.save(); x.strokeStyle = 'rgba(25,27,27,0.85)'; x.lineWidth = 5; x.strokeRect(22, 22, W2 - 44, H2 - 44); x.restore();
    const [sx, sy] = P2(0.05, -0.1); x.save(); x.fillStyle = '#d6a51c'; x.fillRect(sx - 105, sy - 40, 210, 80); x.strokeStyle = '#151310'; x.lineWidth = 5; x.strokeRect(sx - 98, sy - 33, 196, 66); x.restore();
    let f = 40; x.font = `700 ${f}px "Libre Franklin"`; x.letterSpacing = '3px'; const mw = x.measureText(TX.caution).width; if (mw > 170) f *= 170 / mw; txt(x, TX.caution, sx, sy + f * 0.36, `700 ${f}px "Libre Franklin"`, '#151310', { ls: 3 });
    smudge(x, ...P2(0.19, 0.04), 60, 220, 0.2); smudge(x, ...P2(0.05, -0.18), 110, 100, 0.14); smudge(x, ...P2(-0.14, -0.065), 60, 60, 0.12); x.save(); x.filter = 'blur(1.5px)'; rust(x, ...P2(-0.16, -0.235), 40, 8, 0.24, 9); x.restore(); } }), d + 0.0006, [0, yc]);
  for (const [i, k] of [[-1, 'g'], [0, 'r'], [1, 'y']]) ind(g, i * 0.1, yc + 0.17, d, k);
  for (const s of [-1, 1]) { add(g, CYL(0.024, 0.024, 0.01, 24), MT.chrome, [s * 0.085, yc + 0.045, d + 0.005], ZF); add(g, CYL(0.017, 0.017, 0.016, 24), MT.white, [s * 0.085, yc + 0.045, d + 0.014], ZF); }
  add(g, CYL(0.017, 0.017, 0.016, 24), MT.chrome, [-0.14, yc - 0.065, d + 0.008], ZF); add(g, new THREE.BoxGeometry(0.004, 0.016, 0.004), MT.black, [-0.14, yc - 0.065, d + 0.017], [0, 0, 0.6], null, false);
  add(g, CYL(0.033, 0.033, 0.01, 28), MT.yellow, [0.05, yc - 0.18, d + 0.005], ZF); add(g, CYL(0.012, 0.012, 0.016, 16), MT.black, [0.05, yc - 0.18, d + 0.016], ZF); add(g, new THREE.SphereGeometry(0.028, 28, 14, 0, Math.PI * 2, 0, Math.PI / 2), MT.red, [0.05, yc - 0.18, d + 0.022], ZF, [1, 0.6, 1]);
  // kol (sağ yan yüz)
  const hub = new THREE.Group(); hub.position.set(w / 2 + 0.014, yc + 0.04, d * 0.55); g.add(hub); add(hub, CYL(0.034, 0.034, 0.028, 28), MT.cast, [0, 0, 0], [0, 0, Math.PI / 2]); add(hub, CYL(0.012, 0.012, 0.034, 16), MT.chrome, [0.004, 0, 0], [0, 0, Math.PI / 2]);
  const arm = new THREE.Group(); arm.rotation.set(0.32, 0, -0.22); hub.add(arm); add(arm, RB(0.02, 0.25, 0.024, 0.006, 2), MT.cast, [0.012, 0.12, 0]); add(arm, CYL(0.019, 0.019, 0.085, 24), MT.red, [0.012, 0.27, 0]); add(arm, new THREE.SphereGeometry(0.019, 20, 10, 0, Math.PI * 2, 0, Math.PI / 2), MT.red, [0.012, 0.312, 0]);
  { const tg = new THREE.Group(); tg.position.set(w / 2 + 0.03, yc + 0.125, d * 0.55); g.add(tg); tg.rotation.z = STATE === 'lift' ? 1.2 : 0; add(tg, RB(0.016, 0.1, 0.038, 0.004, 2), MT.yellow, [0.002, -0.05, 0]); add(tg, CYL(0.01, 0.01, 0.046, 14), MT.cast, [0, 0, 0], [Math.PI / 2, 0, 0]); }
  for (const sx of [-0.035, 0.045]) glandAt(X.cikis + sx, y0 + h, PZ + 0.003);
}
// ---------- buat (orta eksen; zil/interkom kaldırıldı) ----------
{ add(scene, RB(0.16, 0.16, 0.07, 0.012, 3), MT.castL, [0, RUNY, 0.035]); add(scene, RB(0.146, 0.146, 0.008, 0.008, 2), MT.castL, [0, RUNY, 0.072]); for (const [sx, sy] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) screw(scene, sx * 0.058, RUNY + sy * 0.058, 0.0765, 0.005); }
// ---------- duvar lambaları (kafesli) ----------
function stadium(w, h) { const r = h / 2, s = new THREE.Shape(); s.moveTo(-w / 2 + r, -r); s.lineTo(w / 2 - r, -r); s.absarc(w / 2 - r, 0, r, -Math.PI / 2, Math.PI / 2, false); s.lineTo(-w / 2 + r, r); s.absarc(-w / 2 + r, 0, r, Math.PI / 2, Math.PI * 1.5, false); return s; }
function glowTex() { const w = 256, h = 256, c = cnv(w, h), x = c.getContext('2d'); const im = x.createImageData(w, h), d = im.data; const n = vnoise(19);
  for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) { const u = i / w, v = j / h; const along = Math.exp(-Math.pow((v - 0.5) / 0.2, 2)), face = 0.6 + 0.4 * Math.cos(u * Math.PI * 2), fr = 0.92 + 0.08 * n(i / 5, j / 5); const L = Math.min(1, (0.26 + 0.74 * along) * (0.5 + 0.5 * face) * fr); const k = (j * w + i) * 4; d[k] = 255 * L; d[k + 1] = 222 * L; d[k + 2] = 170 * L; d[k + 3] = 255; }
  x.putImageData(im, 0, 0); return tex(c); }
const glassMat = M({ color: 0xf6ecd8, emissive: 0xffffff, emissiveMap: glowTex(), emissiveIntensity: +(q.get('ge') || 4.4), roughness: 0.35 });
function lamp(xc) { const g = new THREE.Group(); g.position.set(xc, RUNY, 0); scene.add(g);
  add(g, new THREE.ExtrudeGeometry(stadium(0.34, 0.15), { depth: 0.028, bevelEnabled: true, bevelThickness: 0.01, bevelSize: 0.01, bevelSegments: 4, curveSegments: 32 }), MT.cast, [0, 0, 0.01]);
  const gl = add(g, new THREE.CapsuleGeometry(0.046, 0.19, 10, 32), glassMat, [0, 0, 0.05], [0, 0, Math.PI / 2], [1, 1, 0.72], false); gl.castShadow = false;
  const rim = new THREE.CurvePath(); { const s = stadium(0.3, 0.12); const pts = s.getSpacedPoints(120).map((p) => new THREE.Vector3(p.x, p.y, 0.052)); add(g, new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pts, true), 240, 0.006, 8, true), MT.cast); }
  for (const bx of [-0.09, -0.03, 0.03, 0.09]) { const pts = []; for (let i = 0; i <= 24; i++) { const a = -Math.PI / 2 + (i / 24) * Math.PI; pts.push(new THREE.Vector3(bx, Math.sin(a) * 0.061, 0.05 + Math.cos(a) * 0.046)); } add(g, new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pts), 48, 0.0042, 8, false), MT.cast); }
  { const pts = []; for (let i = 0; i <= 48; i++) { const t = i / 48; const xx = -0.15 + t * 0.3; pts.push(new THREE.Vector3(xx, 0, 0.05 + 0.046 * Math.sqrt(Math.max(0, 1 - Math.pow(Math.max(0, Math.abs(xx) - 0.095) / 0.061, 2))) + 0.004)); } add(g, new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pts), 96, 0.0042, 8, false), MT.cast); }
  for (const s of [-1, 1]) screw(g, s * 0.152, 0, 0.049, 0.005); }
lamp(X.lampL); lamp(X.lampR);
// ---------- borular ve kablolar ----------
// yatay hat: sağ lamba ← tee(AYARLAR) ← buat → sol lamba → saat
pipe([[LR, RUNY, PZ], [0.08, RUNY, PZ]]); pipe([[-0.08, RUNY, PZ], [LL, RUNY, PZ]]);
pipe([[X.lampL - 0.185, RUNY, PZ], [CD, RUNY, PZ], [CD, 1.84, PZ]], 0.0125, MT.pipe, 0.024);
pipe([[TE, RUNY, PZ], [TE, 1.88, PZ]]); add(scene, new THREE.BoxGeometry(0.048, 0.048, 0.036), MT.castL, [TE, RUNY, PZ]); for (const s of [-1, 1]) add(scene, CYL(0.016, 0.016, 0.02, 16), MT.castL, [TE + s * 0.032, RUNY, PZ], [0, 0, Math.PI / 2]); add(scene, CYL(0.016, 0.016, 0.02, 16), MT.castL, [TE, RUNY - 0.032, PZ]);
glandAt(0.08, RUNY, PZ, 'x', 0.95).rotation.z = -Math.PI / 2; glandAt(-0.08, RUNY, PZ, 'x', 0.95);
glandAt(LR - 0.005, RUNY, PZ, 'x', 0.9); glandAt(LL + 0.005, RUNY, PZ, 'x', 0.9).rotation.z = -Math.PI / 2; glandAt(X.lampL - 0.18, RUNY, PZ, 'x', 0.9);
glandAt(TE, 1.86, PZ + 0.012, 'y'); glandAt(CD, 1.832, PZ + 0.012, 'y');
for (const xx of [0.165, -0.25]) saddle(xx, RUNY, 'x'); saddle(CD, 1.97, 'y'); coupling(-0.34, RUNY, 'x');
// ÇIKIŞ ↔ AYARLAR geçiş borusu (yan yüzler arası)
{ const a = X.ayar + 0.27, b = X.cikis - 0.21; add(scene, CYL(0.0125, 0.0125, b - a + 0.005, 16), MT.pipe, [(a + b) / 2, 1.585, 0.1], [0, 0, Math.PI / 2]); for (const xx of [a + 0.008, b - 0.008]) add(scene, CYL(0.02, 0.02, 0.012, 6), MT.castL, [xx, 1.585, 0.1], [0, 0, Math.PI / 2]); }
// tavandan besleme: iki zırhlı kablo → ÇIKIŞ üstü (kelepçeler arasında hafif sarkma)
for (const [ci, cx] of [X.cikis - 0.035, X.cikis + 0.045].entries()) { const z0 = PZ + 0.003, s = ci ? -1 : 1; const pts = [[cx, 3.3, z0], [cx + 0.001 * s, 2.92, z0 + 0.007], [cx, 2.74, z0], [cx - 0.0012 * s, 2.56, z0 + 0.006], [cx, 2.38, z0], [cx + 0.0015 * s, 2.2, z0 + 0.005], [cx, 2.02, z0], [cx, 1.9, z0 + 0.002], [cx, 1.785, z0]].map((p) => new THREE.Vector3(...p));
  add(scene, new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pts, false, 'centripetal'), 320, 0.0135, 12, false), MT.rubber);
  for (const yy of [2.02, 2.38, 2.74]) { add(scene, new THREE.BoxGeometry(0.044, 0.016, 0.006), MT.castL, [cx, yy, 0.003]); add(scene, new THREE.BoxGeometry(0.034, 0.016, 0.035), MT.castL, [cx, yy, PZ + 0.003]); screw(scene, cx - 0.026, yy, 0.006, 0.0038); screw(scene, cx + 0.026, yy, 0.006, 0.0038); } }

// ---------- levhalar ----------
PL.xs.forEach((px, i) => { const g = new THREE.Group(); g.position.set(px, PL.y, 0); g.rotation.z = [0.004, -0.003, 0.0025, -0.005][i]; scene.add(g); add(g, RB(PL.w, PL.h, 0.006, 0.003, 2), MT.plateBack, [0, 0, 0.003]); front(g, PL.w - 0.006, PL.h - 0.006, plateSet(TX.plates[i][0], TX.plates[i][1], 71 + i), 0.0062, [0, 0]);
  for (const [sx, sy] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) screw(g, sx * (PL.w / 2 - 0.02), sy * (PL.h / 2 - 0.02), 0.0064, 0.0062); });

// ---------- ışıklar ----------
const spot = (col, I, pos, tgt, ang, pen, sh = 2048, near = 0.03, far = 4, rad = 3) => { const s = new THREE.SpotLight(col, I, 0, ang, pen, 2); s.position.set(...pos); s.target.position.set(...tgt); scene.add(s, s.target);
  if (sh) { s.castShadow = true; s.shadow.mapSize.set(sh, sh); s.shadow.camera.near = near; s.shadow.camera.far = far; s.shadow.bias = -0.00015; s.shadow.normalBias = 0.003; s.shadow.radius = rad; } return s; };
const LI = +(q.get('li') || 7), FI = +(q.get('fi') || 8.5), TI = +(q.get('ti') || 9); // lambalar ana ışık, dolgu zayıf
for (const lx of [X.lampL, X.lampR]) { spot(0xffd0a0, LI * (lx === X.lampL ? 1.1 : 0.92), [lx, RUNY - 0.04, 0.11], [lx, 0.8, 0.46], 1.15, 0.72, FAST ? 1024 : 2048, 0.02, 3.5, 2.5); const p = new THREE.PointLight(0xffd0a0, 0.22, 0.75, 2); p.position.set(lx, RUNY + 0.02, 0.13); scene.add(p); }
spot(0xe4ebf2, TI, [0, 3.75, 1.75], [0, 2.25, 0], 0.37, 0.95, FAST ? 512 : 1024, 0.5, 6, 3);
spot(0xc3cfdd, FI, [0.7, 3.5, 5.8], [0, 1.45, 0], 0.42, 0.95, FAST ? 1024 : 2048, 2, 10, 5);
scene.add(new THREE.HemisphereLight(0x7a8796, 0x1a1714, 0.05));

// ---------- son işlem ----------
const composer = new EffectComposer(renderer); composer.addPass(new RenderPass(scene, cam));
if (!FAST) { const gt = new GTAOPass(scene, cam, W * SS, H * SS, undefined, { radius: 0.08, distanceExponent: 1.3, thickness: 1.5, scale: 1.0, samples: 16, distanceFallOff: 1.0, screenSpaceRadius: false }); gt.blendIntensity = 0.9; composer.addPass(gt); }
composer.addPass(new UnrealBloomPass(new THREE.Vector2(W * SS, H * SS), 0.22, 0.4, 0.95)); composer.addPass(new OutputPass());
composer.render();
// mercek: hafif fıçı bozulması, kenarlarda renk saçılması, siyahlarda hafif kalkma
function lens(src, W, H, { k = 0.018, ca = 0.0004, lift = 5 } = {}) { const a = cnv(W, H), ax = a.getContext('2d'); ax.imageSmoothingQuality = 'high'; ax.drawImage(src, 0, 0, W, H); const sd = ax.getImageData(0, 0, W, H).data;
  const o = cnv(W, H), ox = o.getContext('2d'); const oi = ox.createImageData(W, H), od = oi.data; const cx = W / 2, cy = H / 2, R2 = cx * cx + cy * cy, sc = 1 / (1 + k), W4 = W * 4;
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) { const dx = x + 0.5 - cx, dy = y + 0.5 - cy, r2 = (dx * dx + dy * dy) / R2, f = sc * (1 + k * r2), k4 = (y * W + x) * 4;
    for (let ch = 0; ch < 3; ch++) { const fc = f * (1 + (ch - 1) * ca * r2 * 4); let sx = cx + dx * fc - 0.5, sy = cy + dy * fc - 0.5; sx = sx < 0 ? 0 : sx > W - 1.001 ? W - 1.001 : sx; sy = sy < 0 ? 0 : sy > H - 1.001 ? H - 1.001 : sy;
      const x0 = sx | 0, y0 = sy | 0, fx = sx - x0, fy = sy - y0, i0 = (y0 * W + x0) * 4 + ch; const v = (sd[i0] * (1 - fx) + sd[i0 + 4] * fx) * (1 - fy) + (sd[i0 + W4] * (1 - fx) + sd[i0 + W4 + 4] * fx) * fy; od[k4 + ch] = lift + v * (255 - lift) / 255; } od[k4 + 3] = 255; }
  ox.putImageData(oi, 0, 0);
  { const b = cnv(W, H), bx = b.getContext('2d'); bx.filter = 'blur(1.3px)'; bx.drawImage(o, 0, 0); const m = cnv(W, H), mx = m.getContext('2d'); const g = mx.createRadialGradient(W / 2, H / 2, H * 0.42, W / 2, H / 2, H * 1.05); g.addColorStop(0, 'rgba(0,0,0,0)'); g.addColorStop(1, 'rgba(0,0,0,0.8)'); mx.fillStyle = g; mx.fillRect(0, 0, W, H);
    mx.globalCompositeOperation = 'source-in'; mx.drawImage(b, 0, 0); ox.drawImage(m, 0, 0); } // kenarlarda hafif yumuşama
  return o; }
const LK = +(q.get('lk') ?? 0.018); const out = finish(lens(renderer.domElement, W, H, { k: LK, ca: +(q.get('ca') ?? 0.0004) }), W, H, { vig: VIEW === 'set' ? 0.56 : VIEW === 'menu' ? 0.46 : 0.5, grain: 0.055, seed: 4 });
if (HOVER) { const ox = out.getContext('2d'); const P = (a, b, c) => { const v = new THREE.Vector3(a, b, c).project(cam); return [((v.x + 1) / 2) * W, ((1 - v.y) / 2) * H]; };
  const HT = { tr: { devam: ['DEVAM · V.014', 'tıkla: kart saate basılır'], exit: ['ÇIKIŞ', 'kol serbest: aşağı çek', 'vazgeç: başka yere bas'] }, en: { devam: ['CONTINUE · S.014', 'click: the card is punched'], exit: ['EXIT', 'lever free: pull down', 'cancel: click elsewhere'] } }[LG][HOVER];
  const [ax, ay] = HOVER === 'devam' ? P(X.rackL - 0.083, 1.18 + 0.035 + 0.27 + 0.045, 0.04) : P(X.cikis + 0.21 + 0.075, 1.5 + 0.27, 0.12);
  ox.font = '700 24px "Courier Prime"'; let tw = ox.measureText(HT[0]).width; ox.font = '600 19px "Libre Franklin"'; for (const l of HT.slice(1)) tw = Math.max(tw, ox.measureText(l).width); const pw = tw + 36, ph = 30 + HT.length * 28;
  const left = HOVER === 'devam'; const tx0 = left ? ax - pw - 26 : ax + 26, ty0 = ay - 18;
  ox.save(); ox.shadowColor = 'rgba(0,0,0,0.55)'; ox.shadowBlur = 18; ox.shadowOffsetY = 6; ox.fillStyle = '#ECE3CB'; ox.fillRect(tx0, ty0, pw, ph); ox.restore();
  ox.save(); ox.fillStyle = '#ECE3CB'; ox.beginPath(); if (left) { ox.moveTo(tx0 + pw, ty0 + 16); ox.lineTo(ax - 6, ay); ox.lineTo(tx0 + pw, ty0 + 38); } else { ox.moveTo(tx0, ty0 + 16); ox.lineTo(ax + 6, ay); ox.lineTo(tx0, ty0 + 38); } ox.fill(); ox.restore();
  ox.strokeStyle = 'rgba(40,36,30,0.85)'; ox.lineWidth = 2; ox.strokeRect(tx0 + 5, ty0 + 5, pw - 10, ph - 10);
  ox.fillStyle = '#22201c'; ox.font = '700 24px "Courier Prime"'; ox.textBaseline = 'alphabetic'; ox.fillText(HT[0], tx0 + 18, ty0 + 36);
  HT.slice(1).forEach((l, i) => { ox.fillStyle = i ? '#5a5348' : '#38332b'; ox.font = `600 ${i ? 18 : 19}px "Libre Franklin"`; ox.fillText(l, tx0 + 18, ty0 + 64 + i * 26); }); }
document.body.appendChild(out); window.__done = true;
