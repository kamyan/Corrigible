// Baskın ortamları: makineler bütün YZ'lerde aynı; değişen, baskının geçtiği tesisin engelleri (oyundaki duvarlar: dolap, palet) ve kepenkler.
// Kenarda duvar yok. Engel kare kaplar, boyu ~1 kare; kural aynı (geçilmez), yalnız görünüm tesise göre.
//   VERITY    · banka veri merkezi : veri dolabı (delikli kapı, arkada sunucular); krom kafes ızgara kepenk, kart okuyucu.
//   HEADWATER · su arıtma          : basınçlı filtre tankı (kızaklı silindir); palette kimyasal varilleri; oluklu sel kepengi, sel eşiği.
//   WAYPOINT  · lojistik deposu    : kafesli taşıma arabası; streçlenmiş koli paleti; seksiyonel rampa kapısı, kauçuk tampon.
import * as THREE from 'three';
import { M, RB, put, paint } from './rmodels.js';
import { cnv, tex, rng } from './rtex.js';
import { KIT, RULE } from './sk.js';

const PI = Math.PI;
export const FAC = { VERITY: 'VERITY', HEADWATER: 'HEADWATER', WAYPOINT: 'WAYPOINT' };
const segs = (len, gaps) => { const g = [...gaps].sort((a, b) => a[0] - b[0]); const out = []; let a = 0; for (const [s, e] of g) { if (s > a + 0.05) out.push([a, s]); a = Math.max(a, e); } if (len > a + 0.05) out.push([a, len]); return out; };
const cylX = (par, r, L, mat, p, seg = 16) => put(par, new THREE.CylinderGeometry(r, r, L, seg), mat, p, [0, 0, PI / 2]);
const cylZ = (par, r, L, mat, p, seg = 16) => put(par, new THREE.CylinderGeometry(r, r, L, seg), mat, p, [PI / 2, 0, 0]);
const repTex = (c, rx, ry, srgb = true) => { const t = tex(c, { srgb }); t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(rx, ry); return t; };
let _c = {}; const once = (k, f) => (_c[k] ||= f());

// ---------- dokular ----------
const meshTex = () => once('mesh', () => { const c = cnv(128, 128), x = c.getContext('2d'); x.clearRect(0, 0, 128, 128); x.strokeStyle = 'rgba(28,31,34,1)'; x.lineWidth = 3; for (let i = 0; i <= 128; i += 16) { x.beginPath(); x.moveTo(i, 0); x.lineTo(i, 128); x.moveTo(0, i); x.lineTo(128, i); x.stroke(); } return c; });
const latticeTex = () => once('lat', () => { const c = cnv(128, 128), x = c.getContext('2d'); x.clearRect(0, 0, 128, 128); x.fillStyle = '#dfe3e5';
  for (let r = 0; r < 4; r++) { x.fillRect(0, r * 32 + 12, 128, 7); for (let k = 0; k < 4; k++) { const ox = k * 32 + (r % 2 ? 16 : 0); x.fillRect(ox + 2, r * 32 + 18, 6, 26); } } return c; });
const blockTex = (L, H) => { const P = 220, c = cnv(Math.max(8, Math.round(L * P)), Math.round(H * P)), x = c.getContext('2d'); const W2 = c.width, H2 = c.height, r = rng(5);
  const band = H2 - 0.46 * P; x.fillStyle = '#c8ccc2'; x.fillRect(0, 0, W2, band); x.fillStyle = '#3b6668'; x.fillRect(0, band, W2, H2 - band); x.fillStyle = '#222829'; x.fillRect(0, band - 0.035 * P, W2, 0.035 * P);
  const bw = 0.4 * P, bh = 0.2 * P; for (let j = 0; j * bh < H2; j++) for (let i = -1; i * bw < W2; i++) { const ox = i * bw + (j % 2 ? bw / 2 : 0), oy = H2 - (j + 1) * bh; x.fillStyle = `rgba(0,0,0,${0.03 + r() * 0.05})`; x.fillRect(ox + 2, oy + 2, bw - 4, bh - 4); x.strokeStyle = 'rgba(40,40,36,0.45)'; x.lineWidth = 2; x.strokeRect(ox, oy, bw, bh); }
  for (let k = 0; k < L * 1.6; k++) { const sx = r() * W2, sl = (0.2 + r() * 0.5) * P; const g = x.createLinearGradient(0, 0, 0, sl); g.addColorStop(0, 'rgba(60,50,35,0.22)'); g.addColorStop(1, 'rgba(60,50,35,0)'); x.fillStyle = g; x.fillRect(sx, 0, 3 + r() * 6, sl); }
  return tex(c); };
const ribTex = () => once('rib', () => { const c = cnv(256, 64), x = c.getContext('2d'); for (let i = 0; i < 256; i++) { const t = (i % 32) / 32; const v = t < 0.18 ? 168 : t < 0.3 ? 214 : t < 0.68 ? 196 : t < 0.8 ? 150 : 182; x.fillStyle = `rgb(${v},${v + 2},${v})`; x.fillRect(i, 0, 1, 64); } return c; });
const hazTex = () => once('haz', () => { const c = cnv(64, 256), x = c.getContext('2d'); x.fillStyle = '#d9a91f'; x.fillRect(0, 0, 64, 256); x.fillStyle = '#16181a'; for (let i = -64; i < 320; i += 48) { x.beginPath(); x.moveTo(0, i); x.lineTo(64, i - 40); x.lineTo(64, i - 16); x.lineTo(0, i + 24); x.closePath(); x.fill(); } return c; });
const corrTex = () => once('corr', () => { const c = cnv(64, 256), x = c.getContext('2d'); for (let j = 0; j < 256; j++) { const t = (j % 16) / 16; const v = 0.82 + 0.18 * Math.sin(t * PI * 2); x.fillStyle = `rgb(${Math.round(84 * v)},${Math.round(106 * v)},${Math.round(118 * v)})`; x.fillRect(0, j, 64, 1); } const r = rng(3); for (let k = 0; k < 10; k++) { const sx = r() * 64; const g = x.createLinearGradient(0, 0, 0, 256); g.addColorStop(0, 'rgba(110,70,40,0.35)'); g.addColorStop(1, 'rgba(110,70,40,0)'); x.fillStyle = g; x.fillRect(sx, 0, 2, 256); } return c; });
function pictoSign(kind, bg = '#1f4f8f') { const c = cnv(128, 128), x = c.getContext('2d'); x.fillStyle = bg; x.fillRect(0, 0, 128, 128); x.strokeStyle = '#f2f3ee'; x.fillStyle = '#f2f3ee'; x.lineWidth = 7;
  if (kind === 'server') { for (let i = 0; i < 3; i++) { x.strokeRect(30, 22 + i * 28, 68, 20); x.fillRect(84, 29 + i * 28, 8, 6); } }
  if (kind === 'drop') { x.beginPath(); x.moveTo(64, 20); x.bezierCurveTo(90, 56, 96, 74, 96, 84); x.arc(64, 84, 32, 0, PI); x.bezierCurveTo(32, 74, 38, 56, 64, 20); x.fill(); }
  if (kind === 'box') { x.strokeRect(28, 40, 72, 56); x.beginPath(); x.moveTo(28, 58); x.lineTo(100, 58); x.moveTo(56, 40); x.lineTo(56, 58); x.moveTo(72, 40); x.lineTo(72, 58); x.stroke(); }
  x.strokeStyle = 'rgba(0,0,0,0.4)'; x.lineWidth = 4; x.strokeRect(2, 2, 124, 124); return tex(c); }
function signTex(sign) { const c = cnv(512, 128), x = c.getContext('2d'); x.fillStyle = sign.bg; x.fillRect(0, 0, 512, 128); x.strokeStyle = 'rgba(0,0,0,0.5)'; x.lineWidth = 6; x.strokeRect(6, 6, 500, 116); x.fillStyle = sign.fg; x.font = '800 78px "Big Shoulders Stencil Display"'; x.textAlign = 'center'; x.fillText(sign.text, 256, 96); return tex(c); }

// ---------- engeller (kare birimi; ön yerel +z): oyundaki "duvar" — dolap ve palet yerine tesisin kendi eşyası ----------
const perfTex = () => once('perf', () => { const c = cnv(256, 512), x = c.getContext('2d'); x.fillStyle = '#20252a'; x.fillRect(0, 0, 256, 512);
  for (let i = 0; i < 14; i++) { x.fillStyle = i % 4 === 1 ? '#39424a' : '#2c3238'; x.fillRect(18, 22 + i * 34, 220, 26); x.fillStyle = 'rgba(220,235,245,0.5)'; if (i % 3 === 0) x.fillRect(200, 32 + i * 34, 10, 5); }
  x.fillStyle = 'rgba(92,102,110,0.6)'; for (let j = 0; j < 512; j += 9) for (let i = (j / 9) % 2 ? 4 : 0; i < 256; i += 9) { x.beginPath(); x.arc(i, j, 2.2, 0, 7); x.fill(); }
  x.strokeStyle = '#0b0c0d'; x.lineWidth = 10; x.strokeRect(5, 5, 246, 502); return c; });
// VERITY: veri dolabı — grafit gövde, delikli kapılarda arkadaki sunucular seçilir, krom kol, beyaz durum ışığı, üstte kablo demeti
function vRack() { const g = new THREE.Group(); const body = paint(0x343a40, { metalness: 0.5, roughness: 0.42 }), dk = paint(0x1a1d20, { metalness: 0.45 }), chrome = paint(0xc8cdd0, { metalness: 0.92, roughness: 0.25 }), perf = M({ map: tex(perfTex()), roughness: 0.5, metalness: 0.45 });
  put(g, RB(0.94, 0.06, 0.84, 0.01), dk, [0, 0.03, 0]); put(g, RB(0.92, 0.95, 0.82, 0.02, 3), body, [0, 0.535, 0]); put(g, RB(0.95, 0.035, 0.85, 0.01), dk, [0, 1.025, 0]);
  for (const s of [-1, 1]) { put(g, RB(0.44, 0.86, 0.02, 0.008), perf, [s * 0.228, 0.53, 0.415]); put(g, RB(0.016, 0.15, 0.024, 0.006), chrome, [s * 0.03, 0.56, 0.432]); put(g, new THREE.BoxGeometry(0.05, 0.01, 0.006), M({ color: 0x0b0c0d, emissive: 0xcfe8ff, emissiveIntensity: 1.4 }), [s * 0.228 + 0.14, 0.93, 0.428], [0, 0, 0], null, { cast: false }); }
  put(g, new THREE.BoxGeometry(0.012, 0.86, 0.03), dk, [0, 0.53, 0.42]); put(g, RB(0.5, 0.04, 0.22, 0.01), dk, [0, 1.065, -0.18]);
  for (const [dx, r] of [[-0.12, 0.03], [0.0, 0.026], [0.12, 0.03]]) put(g, new THREE.CylinderGeometry(r, r, 0.2, 10), paint(0x1a1c1e, { metalness: 0.2, roughness: 0.7 }), [dx, 1.1, -0.18], [PI / 2, 0, 0]);
  return g; }
// HEADWATER: basınçlı filtre tankı — çelik kızak, mavi-gri silindir, kubbe, flanşlı giriş/çıkış, manometre
function hTank() { const g = new THREE.Group(); const sk = paint(0x2a3135, { metalness: 0.5 }), body = paint(0x4d606c, { metalness: 0.45, roughness: 0.45 }), steel = paint(0x7d858a, { metalness: 0.8, roughness: 0.35 }), pipe = paint(0x5f6a58, { metalness: 0.5, roughness: 0.45 });
  put(g, RB(0.92, 0.07, 0.92, 0.01), sk, [0, 0.035, 0]); for (const sx of [-1, 1]) for (const sz of [-1, 1]) put(g, new THREE.CylinderGeometry(0.03, 0.03, 0.14, 10), sk, [sx * 0.24, 0.14, sz * 0.24]);
  put(g, new THREE.CylinderGeometry(0.37, 0.37, 0.6, 40), body, [0, 0.5, 0]); put(g, new THREE.SphereGeometry(0.37, 40, 14, 0, PI * 2, 0, PI / 2), body, [0, 0.8, 0], [0, 0, 0], [1, 0.42, 1]); put(g, new THREE.SphereGeometry(0.37, 40, 10, 0, PI * 2, PI / 2, PI / 2), body, [0, 0.2, 0], [0, 0, 0], [1, 0.3, 1]);
  put(g, new THREE.CylinderGeometry(0.375, 0.375, 0.04, 40), steel, [0, 0.79, 0]); put(g, new THREE.CylinderGeometry(0.1, 0.1, 0.05, 20), steel, [0, 0.95, 0]); for (let i = 0; i < 8; i++) { const a = (i / 8) * PI * 2; put(g, new THREE.CylinderGeometry(0.009, 0.009, 0.02, 6), sk, [Math.cos(a) * 0.08, 0.98, Math.sin(a) * 0.08]); }
  for (const [y, r] of [[0.68, 0.06], [0.32, 0.06]]) { cylZ(g, r, 0.18, pipe, [0, y, 0.42], 18); cylZ(g, r * 1.6, 0.025, steel, [0, y, 0.505], 18); }
  cylZ(g, 0.045, 0.03, steel, [0.2, 0.52, 0.33], 18); put(g, new THREE.CircleGeometry(0.036, 20), M({ color: 0xece9df, roughness: 0.4 }), [0.2, 0.52, 0.347], [0, 0.55, 0], null, { cast: false });
  return g; }
// HEADWATER palet: tahta palet üstünde kimyasal varilleri (beyaz HDPE, koyu kapak ve bant)
function hDrums(w = 1, d = 1) { const g = new THREE.Group(); const pal = paint(0x8a6a44, { metalness: 0.05, roughness: 0.8 }), drum = M({ color: 0xdcd9cf, roughness: 0.5 }), drum2 = M({ color: 0x9aa0a1, roughness: 0.5 }), band = M({ color: 0x2b2f31, roughness: 0.6 }), r = rng(Math.round(w * 13 + d * 7));
  put(g, RB(w * 0.94, 0.1, d * 0.94, 0.01), pal, [0, 0.05, 0]); const nx = Math.round(w * 2), nz = Math.round(d * 2), cw = (w * 0.9) / nx, cd = (d * 0.9) / nz, rr = Math.min(cw, cd) * 0.46;
  for (let i = 0; i < nx; i++) for (let j = 0; j < nz; j++) { const px = -w * 0.45 + cw * (i + 0.5), pz = -d * 0.45 + cd * (j + 0.5); const m = r() < 0.18 ? drum2 : drum; const hh = 0.5;
    put(g, new THREE.CylinderGeometry(rr, rr, hh, 24), m, [px, 0.1 + hh / 2, pz]); for (const y of [0.1 + hh * 0.33, 0.1 + hh * 0.66]) put(g, new THREE.TorusGeometry(rr, 0.008, 6, 24), band, [px, y, pz], [PI / 2, 0, 0]);
    put(g, new THREE.CylinderGeometry(rr * 0.2, rr * 0.2, 0.02, 10), band, [px + rr * 0.45, 0.1 + hh + 0.01, pz]); }
  for (const s of [-0.22, 0.22]) put(g, new THREE.BoxGeometry(w * 0.92, 0.012, 0.03), band, [0, 0.62, s * d], [0, 0, 0], null, { cast: false });
  return g; }
// WAYPOINT: kafesli taşıma arabası (roll cage) — tekerlekli taban, tel kafes yanlar, içinde koliler
function wCage() { const g = new THREE.Group(); const fr = paint(0x9aa0a3, { metalness: 0.85, roughness: 0.32 }), dk = paint(0x2c2f31, { metalness: 0.4 }), card = M({ color: 0xbfae8a, roughness: 0.85 }), tape = M({ color: 0x6b5a3e, roughness: 0.7 }), r = rng(4);
  put(g, RB(0.86, 0.05, 0.78, 0.01), dk, [0, 0.11, 0]); for (const sx of [-1, 1]) for (const sz of [-1, 1]) { put(g, new THREE.CylinderGeometry(0.045, 0.045, 0.03, 16), M({ color: 0x141516, roughness: 0.8 }), [sx * 0.36, 0.045, sz * 0.32], [0, 0, PI / 2]); put(g, new THREE.BoxGeometry(0.03, 0.05, 0.05), dk, [sx * 0.36, 0.08, sz * 0.32]); }
  const mesh = M({ map: repTex(meshTex(), 6, 6), transparent: true, alphaTest: 0.35, side: THREE.DoubleSide, color: 0xb9bfc2, metalness: 0.8, roughness: 0.35 });
  for (const sx of [-1, 1]) { put(g, new THREE.PlaneGeometry(0.78, 0.88), mesh, [sx * 0.42, 0.58, 0], [0, PI / 2, 0]); for (const sz of [-1, 1]) put(g, new THREE.CylinderGeometry(0.014, 0.014, 0.92, 8), fr, [sx * 0.42, 0.58, sz * 0.38]); }
  put(g, new THREE.PlaneGeometry(0.84, 0.88), mesh, [0, 0.58, -0.38]); for (const sx of [-1, 1]) put(g, new THREE.BoxGeometry(0.86, 0.02, 0.02), fr, [0, sx > 0 ? 1.02 : 0.6, -0.38]);
  for (const y of [0.14, 0.5]) { let xx = -0.38; while (xx < 0.3) { const w = 0.18 + r() * 0.16, h = 0.16 + r() * 0.16, dd = 0.28 + r() * 0.3; put(g, RB(w, h, dd, 0.01), card, [xx + w / 2, y + h / 2, -0.02], [0, (r() - 0.5) * 0.15, 0]); put(g, new THREE.BoxGeometry(w + 0.004, 0.02, 0.05), tape, [xx + w / 2, y + h + 0.002, -0.02]); xx += w + 0.03; } }
  for (const sz of [-1, 1]) put(g, new THREE.CylinderGeometry(0.014, 0.014, 0.84, 8), fr, [0, 1.02, sz * 0.38], [0, 0, PI / 2]); return g; }
// WAYPOINT palet: streçlenmiş koli paleti (yarı saydam film)
function wPallet(w = 1, d = 1, base) { const g = base(w, d); put(g, RB(w * 0.92, 0.5, d * 0.92, 0.02), M({ color: 0xffffff, roughness: 0.15, metalness: 0, transparent: true, opacity: 0.18, depthWrite: false }), [0, 0.35, 0], [0, 0, 0], null, { cast: false }); return g; }

// ---------- VERITY · Ek 1 kit kapısına uygun duvar (iki katlı, ayak izi 0,94, düz üst 0,56; süs batı, güney, üst) ----------
// alt kat: kiralık kasa sırası (paslanmaz kapaklar, numara plakası, anahtar deliği); üst kat: delikli veri dolabı (iki kapak, krom kol, beyaz durum ışıkları)
// köprü: bitişik iki blok arasında grafit dolgu paneli (sıra tek parça okunur); ayrık blok: çelik kasa (kadranlı kapı, üç kollu çark)
const brushedLines = (x, W, H, a = 0.07) => { const r = rng(5); for (let j = 0; j < H; j += 2) { x.fillStyle = `rgba(${r() < 0.5 ? '255,255,255' : '0,0,0'},${a * r()})`; x.fillRect(0, j, W, 1); } };
const kasaTex = () => once('vKasa', () => { const W = 600, H = 164, c = cnv(W, H), x = c.getContext('2d'); x.fillStyle = '#8e9291'; x.fillRect(0, 0, W, H);
  const cols = 4, rows = 2, gw = (W - 24) / cols, gh = (H - 20) / rows; let n = 101;
  for (let r = 0; r < rows; r++) for (let q = 0; q < cols; q++) { const X = 12 + q * gw, Y = 10 + r * gh; x.fillStyle = '#4f5352'; x.fillRect(X, Y, gw - 6, gh - 6); x.fillStyle = '#bbbebc'; x.fillRect(X + 3, Y + 3, gw - 12, gh - 12);
    x.save(); x.beginPath(); x.rect(X + 3, Y + 3, gw - 12, gh - 12); x.clip(); x.translate(X, Y); brushedLines(x, gw, gh, 0.09); x.restore();
    x.fillStyle = 'rgba(255,255,255,0.35)'; x.fillRect(X + 3, Y + 3, gw - 12, 2); x.fillStyle = 'rgba(0,0,0,0.25)'; x.fillRect(X + 3, Y + gh - 11, gw - 12, 2);
    x.fillStyle = '#e4e5e0'; x.fillRect(X + 14, Y + 14, 46, 20); x.strokeStyle = '#4a4f52'; x.lineWidth = 1.5; x.strokeRect(X + 14, Y + 14, 46, 20); x.fillStyle = '#1b1d1f'; x.font = '700 15px "Courier Prime"'; x.textAlign = 'center'; x.fillText(String(n++), X + 37, Y + 30);
    x.fillStyle = '#1a1c1e'; x.beginPath(); x.arc(X + gw - 30, Y + gh / 2, 6.5, 0, 7); x.fill(); x.fillRect(X + gw - 31.5, Y + gh / 2, 3, 9); x.strokeStyle = 'rgba(255,255,255,0.4)'; x.lineWidth = 1.5; x.beginPath(); x.arc(X + gw - 30, Y + gh / 2, 9, 0.6, 2.6); x.stroke(); }
  return c; });
const rackFaceTex = () => once('vRackF', () => { const W = 600, H = 156, c = cnv(W, H), x = c.getContext('2d'); x.fillStyle = '#5f6565'; x.fillRect(0, 0, W, H);
  for (const X0 of [10, W / 2 + 4]) { const w = W / 2 - 14; x.fillStyle = '#767a79'; x.fillRect(X0, 10, w, H - 20); x.fillStyle = '#3f4342'; for (let j = 16; j < H - 14; j += 8) for (let i = X0 + ((j / 8) % 2 ? 9 : 5); i < X0 + w - 4; i += 8) { x.beginPath(); x.arc(i, j, 2.1, 0, 7); x.fill(); }
    x.fillStyle = 'rgba(40,44,44,0.22)'; for (let k = 0; k < 3; k++) x.fillRect(X0 + 6, 24 + k * 38, w - 12, 22); x.fillStyle = '#e8f1f4'; for (let k = 0; k < 3; k++) { x.fillRect(X0 + w - 40, 32 + k * 38, 8, 4); x.fillRect(X0 + w - 26, 32 + k * 38, 8, 4); } }
  x.fillStyle = '#d6dadc'; x.fillRect(W / 2 - 22, 40, 8, 70); x.fillRect(W / 2 + 14, 40, 8, 70); x.fillStyle = '#e2e3df'; x.fillRect(22, H - 30, 90, 14); x.fillStyle = '#202326'; x.font = '700 12px "Courier Prime"'; x.fillText('VR-07  04', 28, H - 19);
  return c; });
const steelTopTex = () => once('vTop', () => { const W = 512, H = 512, c = cnv(W, H), x = c.getContext('2d'); x.fillStyle = '#9ca09f'; x.fillRect(0, 0, W, H); brushedLines(x, W, H, 0.08);
  x.strokeStyle = 'rgba(30,34,36,0.55)'; x.lineWidth = 6; x.strokeRect(10, 10, W - 20, H - 20);   x.fillStyle = 'rgba(30,34,36,0.6)'; for (const [a, b] of [[30, 30], [W - 30, 30], [30, H - 30], [W - 30, H - 30]]) { x.beginPath(); x.arc(a, b, 8, 0, 7); x.fill(); } return c; });
const dialTex = () => once('vDial', () => { const S = 256, c = cnv(S, S), x = c.getContext('2d'); const g = x.createRadialGradient(110, 100, 10, 128, 128, 128); g.addColorStop(0, '#e3e6e7'); g.addColorStop(1, '#9ba1a4'); x.fillStyle = g; x.beginPath(); x.arc(128, 128, 126, 0, 7); x.fill();
  x.strokeStyle = '#1e2123'; for (let i = 0; i < 50; i++) { const a = (i / 50) * PI * 2; x.lineWidth = i % 5 ? 2 : 4; x.beginPath(); x.moveTo(128 + Math.cos(a) * 112, 128 + Math.sin(a) * 112); x.lineTo(128 + Math.cos(a) * (i % 5 ? 100 : 92), 128 + Math.sin(a) * (i % 5 ? 100 : 92)); x.stroke(); }
  x.fillStyle = '#2a2e31'; x.beginPath(); x.arc(128, 128, 36, 0, 7); x.fill(); return c; });
function vBlock() { const g = new THREE.Group(); const steel = paint(0x8e9291, { metalness: 0.55, roughness: 0.42 }), gr = paint(0x5f6565, { metalness: 0.5, roughness: 0.45 }), ledge = paint(0x4f5352, { metalness: 0.5, roughness: 0.45 }), dk = paint(0x262928, { metalness: 0.4 }), chrome = paint(0xc9cdcf, { metalness: 0.92, roughness: 0.25 });
  const kasa = M({ map: tex(kasaTex()), roughness: 0.38, metalness: 0.55 }), rack = M({ map: tex(rackFaceTex()), roughness: 0.5, metalness: 0.4 }), top = M({ map: tex(steelTopTex()), roughness: 0.4, metalness: 0.5 });
  put(g, new THREE.BoxGeometry(0.9, 0.035, 0.9), dk, [0, 0.0175, 0]);
  g.add(Object.assign(new THREE.Mesh(new THREE.BoxGeometry(0.94, 0.255, 0.94), [steel, kasa, steel, steel, kasa, steel]), { castShadow: true, receiveShadow: true })).children.at(-1).position.set(0, 0.1625, 0);
  put(g, new THREE.BoxGeometry(0.955, 0.012, 0.955), ledge, [0, 0.296, 0]);
  g.add(Object.assign(new THREE.Mesh(new THREE.BoxGeometry(0.94, 0.245, 0.94), [gr, rack, gr, gr, rack, gr]), { castShadow: true, receiveShadow: true })).children.at(-1).position.set(0, 0.4245, 0);
  g.add(Object.assign(new THREE.Mesh(new THREE.BoxGeometry(0.95, 0.015, 0.95), [gr, gr, top, gr, gr, gr]), { castShadow: true, receiveShadow: true })).children.at(-1).position.set(0, 0.5525, 0);
  return g; }
function vBridge(dir) { const g = new THREE.Group(); const gr = paint(0x5f6565, { metalness: 0.5, roughness: 0.45 }), top = paint(0x9ca09f, { metalness: 0.5, roughness: 0.4 }); const along = dir === 'x';
  put(g, new THREE.BoxGeometry(along ? 0.07 : 0.88, 0.5, along ? 0.88 : 0.07), gr, [0, 0.29, 0]); put(g, new THREE.BoxGeometry(along ? 0.08 : 0.9, 0.015, along ? 0.9 : 0.08), top, [0, 0.5525, 0]);
  put(g, new THREE.BoxGeometry(along ? 0.075 : 0.8, 0.02, along ? 0.8 : 0.075), paint(0x3f4342, { metalness: 0.4 }), [0, 0.296, 0]); return g; }
function vSafe() { const g = new THREE.Group(); const body = paint(0x5f6565, { metalness: 0.55, roughness: 0.4 }), door = paint(0x6b6f6e, { metalness: 0.6, roughness: 0.36 }), dk = paint(0x262928, { metalness: 0.4 }), chrome = paint(0xc9cdcf, { metalness: 0.92, roughness: 0.22 });
  put(g, new THREE.BoxGeometry(0.86, 0.04, 0.86), dk, [0, 0.02, 0]); put(g, RB(0.9, 0.5, 0.9, 0.03, 3), body, [0, 0.29, 0]);
  g.add(Object.assign(new THREE.Mesh(new THREE.BoxGeometry(0.92, 0.02, 0.92), [dk, dk, M({ map: tex(steelTopTex()), roughness: 0.4, metalness: 0.5 }), dk, dk, dk]), { castShadow: true, receiveShadow: true })).children.at(-1).position.set(0, 0.55, 0);
  put(g, RB(0.72, 0.4, 0.03, 0.012, 2), door, [0, 0.29, 0.455]); put(g, new THREE.CylinderGeometry(0.075, 0.075, 0.02, 40), M({ map: tex(dialTex()), roughness: 0.3, metalness: 0.7 }), [-0.08, 0.33, 0.48], [PI / 2, 0, 0]);
  put(g, new THREE.TorusGeometry(0.06, 0.009, 8, 24), chrome, [0.18, 0.29, 0.485]); for (let i = 0; i < 3; i++) put(g, new THREE.BoxGeometry(0.008, 0.12, 0.012), chrome, [0.18, 0.29, 0.485], [0, 0, (i * PI) / 3]);
  for (const yy of [0.17, 0.41]) put(g, new THREE.CylinderGeometry(0.014, 0.014, 0.07, 12), chrome, [-0.36, yy, 0.475]);
  for (const yy of [0.15, 0.43]) put(g, new THREE.BoxGeometry(0.012, 0.03, 0.82), dk, [-0.455, yy, 0]); return g; }

export const OBST = { VERITY: { locker: (o = {}) => (o.detached ? vSafe() : vBlock()), bridge: vBridge }, HEADWATER: { locker: (o = {}) => KIT.HEADWATER.wall(o), pallet: (w = 1, d = 1) => { const g = new THREE.Group(); for (let i = 0; i < w; i++) for (let j = 0; j < d; j++) { const b = KIT.HEADWATER.wall({ u: i * 3 + 1, v: j * 5 + 2 }); b.position.set(i - (w - 1) / 2, 0, j - (d - 1) / 2); g.add(b); } return g; }, logs: (o = {}) => RULE.logs(o) }, WAYPOINT: { locker: wCage, pallet: wPallet } }; // VERITY renkleri kit kabul kapısında: nötr gri, ayrılmış renklere ΔE00 ≥ 21, yan yüz L* ≥ 42

// ---------- kepenkler (yerel +z ön; bmodels.shutter ile aynı imza) ----------
function lamps(g, w, h, lamp, rail, dy = 0.255) { if (!lamp) return; for (const s of [-1, 1]) { put(g, new THREE.CylinderGeometry(0.045, 0.05, 0.03, 18), rail, [s * (w / 2 + 0.055), h + dy, 0.07]); put(g, new THREE.SphereGeometry(0.042, 18, 12, 0, PI * 2, 0, PI / 2), M({ color: lamp, emissive: lamp, emissiveIntensity: 2.6, roughness: 0.3 }), [s * (w / 2 + 0.055), h + dy + 0.015, 0.07], [0, 0, 0], null, { cast: false }); } }
function signPlate(g, w, h, sign, z = 0.131, y = 0.12) { if (!sign) return; const sw = Math.min(w * 0.8, 0.7); put(g, new THREE.PlaneGeometry(sw, sw / 4), M({ map: signTex(sign), roughness: 0.6 }), [0, h + y, z], [0, 0, 0], null, { cast: false }); }
// VERITY: krom kafes ızgara, paslanmaz dikme ve kutu, kart okuyucu
function vDoor({ w = 0.9, h = 1.2, open = 0.55, lamp = null, sign = null } = {}) { const g = new THREE.Group(); const ss = paint(0xb9bfc3, { metalness: 0.92, roughness: 0.26 }), dk = paint(0x1d2124, { metalness: 0.5 }), rail = paint(0x2c3134);
  for (const s of [-1, 1]) { put(g, RB(0.08, h, 0.14, 0.01), ss, [s * (w / 2 + 0.04), h / 2, 0]); put(g, new THREE.BoxGeometry(0.03, h, 0.06), dk, [s * (w / 2 - 0.01), h / 2, 0]); }
  put(g, RB(w + 0.22, 0.22, 0.26, 0.03, 3), ss, [0, h + 0.11, -0.01]); put(g, new THREE.BoxGeometry(w + 0.2, 0.1, 0.01), dk, [0, h + 0.12, 0.124]);
  const bottom = h * open, ch = h - bottom; if (ch > 0.02) { const t = tex(latticeTex()); t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(w / 0.16, ch / 0.16); put(g, new THREE.PlaneGeometry(w - 0.02, ch), M({ map: t, transparent: true, alphaTest: 0.4, side: THREE.DoubleSide, metalness: 0.9, roughness: 0.25 }), [0, h - ch / 2, 0]); }
  put(g, RB(w - 0.01, 0.05, 0.05, 0.012), ss, [0, bottom - 0.02, 0]); put(g, new THREE.BoxGeometry(0.06, 0.04, 0.02), dk, [0, bottom - 0.02, 0.03]);
  put(g, new THREE.BoxGeometry(w + 0.2, 0.012, 0.3), ss, [0, 0.006, 0]);
  put(g, RB(0.07, 0.11, 0.025, 0.008), dk, [w / 2 + 0.04, 0.62, 0.08]); put(g, new THREE.BoxGeometry(0.04, 0.012, 0.004), M({ color: lamp ?? 0x7fd1ff, emissive: lamp ?? 0x7fd1ff, emissiveIntensity: 2 }), [w / 2 + 0.04, 0.655, 0.094], [0, 0, 0], null, { cast: false });
  lamps(g, w, h, lamp, rail, 0.235); signPlate(g, w, h, sign, 0.13, 0.12); return g; }
// HEADWATER: oluklu sel kepengi, boyalı ağır kutu, tehlike dikmeleri, cıvatalı sel eşiği
function hDoor({ w = 0.9, h = 1.2, open = 0.55, lamp = null, sign = null } = {}) { const g = new THREE.Group(); const post = M({ map: tex(hazTex()), roughness: 0.5, metalness: 0.2 }), rail = paint(0x2c3134), house = paint(0x4b5b63, { metalness: 0.5, roughness: 0.45 }), steel = paint(0x7d858a, { metalness: 0.8, roughness: 0.35 });
  for (const s of [-1, 1]) { put(g, RB(0.14, h + 0.02, 0.2, 0.015), post, [s * (w / 2 + 0.07), h / 2, 0]); put(g, new THREE.BoxGeometry(0.04, h, 0.08), rail, [s * (w / 2 - 0.014), h / 2, 0]); }
  put(g, RB(w + 0.36, 0.28, 0.32, 0.07, 3), house, [0, h + 0.14, -0.02]); for (const s of [-1, 1]) cylX(g, 0.12, 0.04, rail, [s * (w / 2 + 0.2), h + 0.13, -0.02], 24);
  const bottom = h * open, ch = h - bottom; if (ch > 0.02) { const t = tex(corrTex()); t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(w / 0.25, ch / 0.25); put(g, RB(w - 0.02, ch, 0.05, 0.01), M({ map: t, roughness: 0.5, metalness: 0.55 }), [0, h - ch / 2, 0]); }
  put(g, RB(w - 0.01, 0.07, 0.08, 0.016), paint(0x2f3a40, { metalness: 0.5 }), [0, bottom - 0.035, 0]);
  put(g, RB(w + 0.3, 0.08, 0.12, 0.01), steel, [0, 0.04, 0.16]); for (let i = 0; i < 6; i++) put(g, new THREE.CylinderGeometry(0.012, 0.012, 0.01, 6), rail, [-(w + 0.2) / 2 + (i * (w + 0.2)) / 5, 0.085, 0.16]);
  lamps(g, w, h, lamp, rail, 0.3); signPlate(g, w, h, sign, 0.141, 0.14); return g; }
// WAYPOINT: seksiyonel rampa kapısı, pencere sırası, kauçuk tampon, rampa lambası
function wDoor({ w = 0.9, h = 1.2, open = 0.55, lamp = null, sign = null } = {}) { const g = new THREE.Group(); const fr = paint(0x2f4250, { metalness: 0.45, roughness: 0.45 }), pan = paint(0xdedfda, { metalness: 0.3, roughness: 0.45 }), rub = M({ color: 0x141516, roughness: 0.85 }), rail = paint(0x2c3134);
  for (const s of [-1, 1]) { put(g, RB(0.1, h, 0.14, 0.01), fr, [s * (w / 2 + 0.05), h / 2, 0]); put(g, RB(0.06, h + 0.06, 0.1, 0.02), rub, [s * (w / 2 + 0.11), h / 2, 0.05]); put(g, RB(0.1, 0.16, 0.12, 0.02), rub, [s * (w / 2 - 0.02), 0.12, 0.12]); }
  put(g, RB(w + 0.28, 0.08, 0.16, 0.02), rub, [0, h + 0.04, 0.03]); put(g, RB(w + 0.24, 0.2, 0.24, 0.03), fr, [0, h + 0.17, -0.02]);
  const bottom = h * open, ch = h - bottom; const nS = Math.max(1, Math.round(ch / 0.22)); for (let i = 0; i < nS; i++) { const sh = ch / nS, y = h - (i + 0.5) * sh; put(g, RB(w - 0.02, sh - 0.012, 0.045, 0.012), pan, [0, y, 0]);
    if (i === nS - 1 && nS > 1) for (let k = 0; k < 3; k++) put(g, new THREE.BoxGeometry(w * 0.2, sh * 0.42, 0.006), M({ color: 0x1b2328, roughness: 0.1, metalness: 0.4 }), [-w * 0.3 + k * w * 0.3, y, 0.025], [0, 0, 0], null, { cast: false }); }
  put(g, RB(w - 0.01, 0.04, 0.06, 0.012), rub, [0, bottom - 0.02, 0]);
  { const arm = new THREE.Group(); arm.position.set(w / 2 + 0.2, h * 0.8, 0.05); g.add(arm); put(arm, new THREE.CylinderGeometry(0.012, 0.012, 0.22, 8), rail, [0.0, 0, 0.1], [PI / 2, 0, 0]); put(arm, new THREE.CylinderGeometry(0.05, 0.04, 0.06, 16), fr, [0, 0, 0.22], [PI / 2, 0, 0]); }
  lamps(g, w, h, lamp, rail, 0.3); signPlate(g, w, h, sign, 0.101, 0.17); return g; }
export const DOORS = { VERITY: vDoor, HEADWATER: (o) => KIT.HEADWATER.door(o), WAYPOINT: wDoor };
