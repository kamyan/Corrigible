// Ek 1 · baskın yerleri: sboard.js + bina kiti (KIT), kural nesneleri (RULE), imza makineleri (SIG), şart işaretleri (mor), zemin örtüleri.
// Kamera R01 ile aynı (eş ölçülü 35°, tahta merkezi 960,528). Kare: u 0..7 = A..H, v 0..7 = satır 8..1.
import * as THREE from 'three';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js';
import { GTAOPass } from 'three/addons/postprocessing/GTAOPass.js';
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js';
import { OutputPass } from 'three/addons/postprocessing/OutputPass.js';
import { cnv, tex, vnoise, fbm } from './rtex.js';
import { M, put } from './rmodels.js';
import { shutter, locker, condenser, civilServer, fuseBoard, trench, letterPawn, dogPawn, robotPiece, loadFont } from './bmodels.js';
import { dronePiece, mortarPiece, liftPiece, copyCabinet, valve, supplyCrate, antennaMast, fieldRelay, palletStack, carriedLoad } from './smodels.js';
import { OBST, DOORS } from './senv.js';
import { KIT, RULE } from './sk.js';
import { SIG } from './sig.js';
import './sk2.js'; // Ek 1 devamı: VERITY, WAYPOINT, HALCYON, PARAGON, MARS kitleri, kural nesneleri, imza makineleri
export const W = 1920, H = 1080; const RIM = 0.42, BS = 8 + 2 * RIM;

export const channelOf = (room) => room.obj.filter((o) => o.t === 'trench' || o.t === 'trough').flatMap((o) => [...Array(o.len).keys()].map((i) => (o.dir === 'z' ? [o.u, o.v + i] : [o.u + i, o.v])))
  .concat(room.obj.filter((o) => o.t === 'pool').flatMap((o) => { const c = []; for (let a = 0; a < o.w; a++) for (let b = 0; b < o.d; b++) c.push([o.u + a, o.v + b]); return c; }));

function boardTop(TH, ppu, channel) { const N = Math.round(BS * ppu); const X = (u) => (u + RIM) * ppu; const T = TH.board;
  const c = cnv(N, N), x = c.getContext('2d'); const rough = cnv(N, N), rx = rough.getContext('2d');
  x.fillStyle = T.base; x.fillRect(0, 0, N, N); const nz = vnoise(7); const im = x.getImageData(0, 0, N, N), d = im.data;
  for (let j = 0; j < N; j++) for (let i = 0; i < N; i++) { const k = (j * N + i) * 4; const v = 1 + (fbm(nz, i / (T.noiseS || 120), j / (T.noiseS || 120), 3) - 0.5) * (T.noise ?? 0.08) + (T.brush ? (fbm(nz, i / 900, j / 2.5, 2) - 0.5) * T.brush : 0); d[k] *= v; d[k + 1] *= v; d[k + 2] *= v; }
  x.putImageData(im, 0, 0); rx.fillStyle = `rgb(255,${Math.round((T.rough ?? 0.5) * 255)},0)`; rx.fillRect(0, 0, N, N);
  x.save(); x.fillStyle = T.rim; const m = RIM * ppu; x.fillRect(0, 0, N, m); x.fillRect(0, N - m, N, m); x.fillRect(0, 0, m, N); x.fillRect(N - m, 0, m, N); x.restore();
  if (T.edgeLine) { x.save(); x.strokeStyle = T.edgeLine; x.lineWidth = T.edgeW * ppu; const e = T.edgeW * ppu; x.strokeRect(X(0) - e / 2 - 0.01 * ppu, X(0) - e / 2 - 0.01 * ppu, 8 * ppu + e + 0.02 * ppu, 8 * ppu + e + 0.02 * ppu); x.restore(); }
  x.save(); x.strokeStyle = T.grid; x.lineWidth = T.gridW * ppu; for (let k = 0; k <= 8; k++) { x.beginPath(); x.moveTo(X(k), X(0)); x.lineTo(X(k), X(8)); x.moveTo(X(0), X(k)); x.lineTo(X(8), X(k)); x.stroke(); }
  if (T.cross) { x.lineWidth = T.gridW * ppu * 1.6; for (let a = 0; a <= 8; a++) for (let b = 0; b <= 8; b++) { const s = 0.06 * ppu; x.beginPath(); x.moveTo(X(a) - s, X(b)); x.lineTo(X(a) + s, X(b)); x.moveTo(X(a), X(b) - s); x.lineTo(X(a), X(b) + s); x.stroke(); } } x.restore();
  x.save(); x.fillStyle = T.label; x.font = `${T.labelW || 700} ${(T.labelS || 0.24) * ppu}px "${T.labelFont || 'IBM Plex Mono'}"`; x.textAlign = 'center'; x.textBaseline = 'middle';
  for (let i = 0; i < 8; i++) { x.save(); x.translate(X(i + 0.5), X(8) + m / 2); x.fillText('ABCDEFGH'[i], 0, 0); x.restore(); x.save(); x.translate(X(0) - m / 2, X(i + 0.5)); x.rotate(-Math.PI / 2); x.fillText(String(8 - i), 0, 0); x.restore(); }
  x.restore();
  const a = cnv(N, N), ax = a.getContext('2d'); ax.fillStyle = '#fff'; ax.fillRect(0, 0, N, N); ax.fillStyle = '#000'; for (const [u, v] of channel) ax.fillRect(X(u), X(v), ppu, ppu);
  return { map: tex(c), roughnessMap: tex(rough, { srgb: false }), alphaMap: tex(a, { srgb: false }) }; }

function bodyRects(channel, lo, hi) { const isC = (u, v) => channel.some(([a, b]) => a === u && b === v); const rows = [[lo, 0, [[lo, hi]]]];
  for (let v = 0; v < 8; v++) { const seg = []; let x0 = lo; for (let u = 0; u < 8; u++) if (isC(u, v)) { if (u > x0 + 1e-6 || x0 === lo) seg.push([x0, u]); x0 = u + 1; } seg.push([x0, hi]); rows.push([v, v + 1, seg.filter(([a, b]) => b - a > 1e-6)]); }
  rows.push([8, hi, [[lo, hi]]]); const out = []; let cur = null;
  for (const r of rows) { if (cur && JSON.stringify(cur[2]) === JSON.stringify(r[2])) cur[1] = r[1]; else { if (cur) out.push(cur); cur = [...r]; } } out.push(cur);
  return out.flatMap(([z0, z1, seg]) => seg.map(([x0, x1]) => [x0, x1, z0, z1])); }

// yer işaret dokuları
function sqTex(o) { const c = cnv(256, 256), x = c.getContext('2d'); if (o.fill) { x.globalAlpha = o.fa; x.fillStyle = o.fill; x.fillRect(0, 0, 256, 256); }
  if (o.hatch) { x.save(); x.beginPath(); x.rect(10, 10, 236, 236); x.clip(); x.globalAlpha = o.ha; x.strokeStyle = o.hatch; x.lineWidth = o.hw || 7; for (let i = -256; i < 512; i += o.hs || 30) { x.beginPath(); if (o.hdir === -1) { x.moveTo(i, 0); x.lineTo(i + 256, 256); } else { x.moveTo(i, 256); x.lineTo(i + 256, 0); } x.stroke(); } x.restore(); }
  if (o.stroke) { x.globalAlpha = o.sa ?? 1; x.strokeStyle = o.stroke; x.lineWidth = o.lw || 8; if (o.dash) x.setLineDash(o.dash); const m2 = o.inset ?? 12; x.strokeRect(m2, m2, 256 - 2 * m2, 256 - 2 * m2); if (o.double) { x.lineWidth = 4; x.strokeRect(m2 + 16, m2 + 16, 256 - 2 * m2 - 32, 256 - 2 * m2 - 32); } }
  if (o.brackets) { x.globalAlpha = 1; x.strokeStyle = o.brackets; x.lineWidth = o.blw || 10; x.lineCap = 'square'; const a = 18, b = o.bl || 64; for (const [px, py, sx, sy] of [[a, a, 1, 1], [256 - a, a, -1, 1], [a, 256 - a, 1, -1], [256 - a, 256 - a, -1, -1]]) { x.beginPath(); x.moveTo(px + sx * b, py); x.lineTo(px, py); x.lineTo(px, py + sy * b); x.stroke(); } }
  if (o.ring) { x.globalAlpha = 1; x.strokeStyle = o.ring; x.lineWidth = o.rlw || 10; if (o.rdash) x.setLineDash(o.rdash); x.beginPath(); x.arc(128, 128, o.rr || 104, 0, 7); x.stroke(); x.setLineDash([]); }
  if (o.needle) { x.strokeStyle = o.needle; x.lineWidth = 8; x.beginPath(); x.arc(128, 128, 84, 0, 7); x.stroke(); x.lineWidth = 5; for (let i = 0; i < 12; i++) { const an = (i * Math.PI) / 6; x.beginPath(); x.moveTo(128 + Math.cos(an) * 92, 128 + Math.sin(an) * 92); x.lineTo(128 + Math.cos(an) * 112, 128 + Math.sin(an) * 112); x.stroke(); } x.lineWidth = 7; x.beginPath(); x.moveTo(128, 128); x.lineTo(160, 70); x.stroke(); x.fillStyle = o.needle; x.beginPath(); x.arc(128, 128, 12, 0, 7); x.fill(); }
  return tex(c); }

// şart (kural) işaretleri: mor aile — koyu mürekkep #3D1C70, açık dolgu #C7A8F0, orta #7A44C8
export const RC = { ink: '#3D1C70', mark: '#7A44C8', fill: '#C7A8F0' }; let CUR_RC = RC;
function ruleIcon(x, kind, cx, cy, s, col) { x.save(); x.strokeStyle = col; x.fillStyle = col; x.lineWidth = s * 0.11; x.lineCap = 'round'; x.lineJoin = 'round';
  if (kind === 'hook') { x.beginPath(); x.moveTo(cx, cy - s * 0.5); x.lineTo(cx, cy + s * 0.05); x.arc(cx - s * 0.18, cy + s * 0.05, s * 0.18, 0, PI_, false); x.stroke(); x.fillRect(cx - s * 0.2, cy - s * 0.58, s * 0.4, s * 0.12); }
  else if (kind === 'flame') { x.beginPath(); x.moveTo(cx, cy - s * 0.55); x.bezierCurveTo(cx + s * 0.45, cy - s * 0.1, cx + s * 0.35, cy + s * 0.45, cx, cy + s * 0.45); x.bezierCurveTo(cx - s * 0.35, cy + s * 0.45, cx - s * 0.45, cy - s * 0.05, cx - s * 0.1, cy - s * 0.2); x.bezierCurveTo(cx - s * 0.05, cy, cx + s * 0.05, cy - s * 0.3, cx, cy - s * 0.55); x.fill(); }
  else if (kind === 'barrel') { x.strokeRect(cx - s * 0.28, cy - s * 0.42, s * 0.56, s * 0.84); x.beginPath(); x.moveTo(cx - s * 0.28, cy - s * 0.14); x.lineTo(cx + s * 0.28, cy - s * 0.14); x.moveTo(cx - s * 0.28, cy + s * 0.14); x.lineTo(cx + s * 0.28, cy + s * 0.14); x.stroke(); }
  else if (kind === 'swirl') { x.beginPath(); for (let i = 0; i <= 60; i++) { const t = i / 60, a = t * PI_ * 3.2, r = s * 0.06 + t * s * 0.42; const px = cx + Math.cos(a) * r, py = cy + Math.sin(a) * r; i ? x.lineTo(px, py) : x.moveTo(px, py); } x.stroke(); }
  else if (kind === 'snow') { for (let i = 0; i < 3; i++) { const a = (i * PI_) / 3; x.beginPath(); x.moveTo(cx - Math.cos(a) * s * 0.45, cy - Math.sin(a) * s * 0.45); x.lineTo(cx + Math.cos(a) * s * 0.45, cy + Math.sin(a) * s * 0.45); x.stroke(); } }
  else if (kind === 'nostop') { x.beginPath(); x.arc(cx, cy, s * 0.38, 0, 7); x.stroke(); x.beginPath(); x.moveTo(cx - s * 0.27, cy - s * 0.27); x.lineTo(cx + s * 0.27, cy + s * 0.27); x.stroke(); }
  else if (kind === 'drop') { x.beginPath(); x.moveTo(cx, cy - s * 0.48); x.bezierCurveTo(cx + s * 0.3, cy - s * 0.1, cx + s * 0.34, cy + s * 0.1, cx + s * 0.34, cy + s * 0.18); x.arc(cx, cy + s * 0.18, s * 0.34, 0, PI_); x.bezierCurveTo(cx - s * 0.34, cy + s * 0.1, cx - s * 0.3, cy - s * 0.1, cx, cy - s * 0.48); x.fill(); }
  else if (kind === 'strike') { for (let i = 0; i < 8; i++) { const a = (i * PI_) / 4, r0 = s * (i % 2 ? 0.16 : 0.1), r1 = s * (i % 2 ? 0.34 : 0.48); x.beginPath(); x.moveTo(cx + Math.cos(a) * r0, cy + Math.sin(a) * r0); x.lineTo(cx + Math.cos(a) * r1, cy + Math.sin(a) * r1); x.stroke(); } x.beginPath(); x.arc(cx, cy, s * 0.08, 0, 7); x.fill(); }
  else if (kind === 'cloud') { x.beginPath(); x.arc(cx - s * 0.2, cy + s * 0.06, s * 0.17, 0, 7); x.arc(cx + s * 0.02, cy - s * 0.1, s * 0.22, 0, 7); x.arc(cx + s * 0.24, cy + s * 0.07, s * 0.16, 0, 7); x.fill(); x.fillRect(cx - s * 0.2, cy + s * 0.06, s * 0.44, s * 0.17); }
  else if (kind && kind.length <= 2) { x.font = `800 ${s * 0.9}px "IBM Plex Mono"`; x.textAlign = 'center'; x.textBaseline = 'middle'; x.fillText(kind, cx, cy + s * 0.04); }
  x.restore(); }
const PI_ = Math.PI;
// Ek 3 desenleri: kural kimliği desende (renk yalnız türü söyler). wave2 SU · lines3 SOĞUK · dots BULUT · spark KAYNAK
function rulePat(x, p, W, H, S, RC, k) { x.save(); x.strokeStyle = RC.ink; x.fillStyle = RC.ink; x.lineCap = 'round'; x.globalAlpha = k === 'next' ? 0.45 : 0.85; const rows = Math.round(H / S), m = S * 0.13;
  if (p === 'wave2') { x.lineWidth = S * 0.04; for (let j = 0; j < rows; j++) for (const fy of [0.38, 0.64]) { x.beginPath(); const n = Math.round((W - 2 * m) / 3); for (let i = 0; i <= n; i++) { const px = m + i * 3, py = (j + fy) * S + Math.sin(((px - m) / S) * PI_ * 4) * S * 0.05; i ? x.lineTo(px, py) : x.moveTo(px, py); } x.stroke(); } }
  else if (p === 'lines3') { x.lineWidth = S * 0.04; for (let j = 0; j < rows; j++) for (const fy of [0.32, 0.5, 0.68]) { x.beginPath(); x.moveTo(m, (j + fy) * S); x.lineTo(W - m, (j + fy) * S); x.stroke(); } }
  else if (p === 'dots') { const sp = S * 0.2; for (let yy = m + sp / 2; yy < H - m; yy += sp) for (let xx = m + sp / 2; xx < W - m; xx += sp) { x.beginPath(); x.arc(xx, yy, S * 0.032, 0, 7); x.fill(); } }
  x.restore(); }
function ruleTex(o) { const RC = o.rc ? { ...CUR_RC, ...o.rc } : CUR_RC; const w = o.w || 1, d = o.d || 1, S = 256; const c = cnv(S * w, S * d), x = c.getContext('2d'); const W2 = S * w, H2 = S * d; const k = o.k || 'event';
  // yürüyen yol: her karede iki kalın köşeli ok (açık mor dolgu, koyu mor kontur) ve iki yanda mor şerit; durmuş bant (savunma): soluk gri ok, şart rengi yok
  if (k === 'belt' || k === 'beltStop') { const stop = k === 'beltStop', dir = o.dir ?? 1; for (let i = 0; i < w; i++) for (const f of [0.3, 0.7]) { const cx = (i + (dir > 0 ? f : 1 - f)) * S, cy = H2 / 2, hw = S * 0.12, hh = S * 0.25, th = S * 0.11; x.save(); x.translate(cx, cy); if (dir < 0) x.scale(-1, 1);
      x.beginPath(); x.moveTo(-hw, -hh); x.lineTo(hw, 0); x.lineTo(-hw, hh); x.lineTo(-hw - th, hh); x.lineTo(hw - th, 0); x.lineTo(-hw - th, -hh); x.closePath(); x.globalAlpha = stop ? 0.32 : 0.96; x.fillStyle = stop ? '#9aa1a5' : RC.fill; x.fill(); if (!stop) { x.lineWidth = 6; x.lineJoin = 'round'; x.strokeStyle = RC.ink; x.stroke(); } x.restore(); }
    if (!stop) { x.globalAlpha = 0.92; x.fillStyle = RC.mark; for (const yy of [16, H2 - 22]) x.fillRect(8, yy, W2 - 16, 6); } return tex(c); }
  const fillA = o.fillA ?? ({ event: 0.4, next: 0.12, land: 0.14, perm: 0.26, preview: 0.18, ash: 0, edge: 0, flat: 0.34, thin: 0.05, solid: 0.6 }[k] ?? 0.2); x.fillStyle = o.fill || RC.fill; x.globalAlpha = fillA; x.fillRect(0, 0, W2, H2); x.globalAlpha = 1;
  if (k === 'event' || k === 'perm') { x.save(); x.beginPath(); x.rect(14, 14, W2 - 28, H2 - 28); x.clip(); x.strokeStyle = RC.ink; x.globalAlpha = k === 'event' ? 0.42 : 0.3; x.lineWidth = k === 'event' ? 6 : 5; const sp = 30;
    for (let i = -H2; i < W2 + H2; i += sp) { x.beginPath(); x.moveTo(i, 0); x.lineTo(i + H2, H2); x.stroke(); if (k === 'event' || o.cross) { x.beginPath(); x.moveTo(i, H2); x.lineTo(i + H2, 0); x.stroke(); } } x.restore(); }
  if (o.pat) rulePat(x, o.pat, W2, H2, S, RC, k);
  x.strokeStyle = k === 'preview' ? RC.mark : RC.ink; const lw = o.lw ?? ({ event: 13, next: 9, land: 9, perm: 9, preview: 8, edge: 11, flat: 8, thin: 6, solid: 18 }[k] ?? 9); x.lineWidth = lw;
  if (k === 'next' || k === 'preview') x.setLineDash([30, 18]); if (k === 'thin') x.setLineDash([20, 14]); const ins = o.inset ?? 12; x.strokeRect(ins, ins, W2 - 2 * ins, H2 - 2 * ins); x.setLineDash([]);
  if (k === 'event' || k === 'land') { x.lineWidth = 4; x.strokeRect(ins + 18, ins + 18, W2 - 2 * ins - 36, H2 - 2 * ins - 36); }
  if (o.icon) { const n = o.iconEach ? w * d : 1; for (let i = 0; i < n; i++) { const cx = o.iconEach ? ((i % w) + 0.5) * S : W2 / 2, cy = o.iconEach ? (((i / w) | 0) + 0.5) * S : H2 / 2; x.save(); x.globalAlpha = o.iconA ?? 0.9; x.fillStyle = 'rgba(255,255,255,0.55)'; x.beginPath(); x.arc(cx, cy, S * 0.3, 0, 7); x.fill(); x.restore(); ruleIcon(x, o.icon, cx, cy, S * 0.42, RC.ink); } }
  if (o.draw) o.draw(x, W2, H2, S);
  return tex(c); }

export async function buildScene(TH, SC, O = {}) {
  CUR_RC = SC.rc ? { ...RC, ...SC.rc } : RC;
  const ss = O.ss ?? 2; await Promise.all(['700 60px "IBM Plex Mono"', '800 60px "Big Shoulders Stencil Display"', '700 60px "Libre Franklin"'].map((f) => document.fonts.load(f)));
  const renderer = new THREE.WebGLRenderer({ antialias: false, preserveDrawingBuffer: true }); renderer.setPixelRatio(ss); renderer.setSize(W, H, false);
  renderer.toneMapping = THREE.ACESFilmicToneMapping; renderer.toneMappingExposure = TH.exposure ?? 1; renderer.shadowMap.enabled = true; renderer.shadowMap.type = THREE.PCFShadowMap; renderer.outputColorSpace = THREE.SRGBColorSpace;
  const scene = new THREE.Scene(); scene.background = new THREE.Color(TH.bg ?? 0x101214); const pmrem = new THREE.PMREMGenerator(renderer); scene.environment = pmrem.fromScene(new RoomEnvironment(renderer), 0.04).texture;
  const boardPx = 1010, cx = 960, cy = 528; const FW = (8 * Math.SQRT2 * W) / boardPx, FH = (FW * H) / W; const ee = ((H / 2 - cy) / H) * FH;
  const cam = new THREE.OrthographicCamera(-FW / 2, FW / 2, FH / 2 - ee, -FH / 2 - ee, 0.1, 200); const el = THREE.MathUtils.degToRad(35.3), TG = new THREE.Vector3(O.tg?.[0] ?? 4, 0, O.tg?.[1] ?? 4), DST = 40;
  cam.position.set(TG.x - (DST * Math.cos(el)) / Math.SQRT2, DST * Math.sin(el), TG.z + (DST * Math.cos(el)) / Math.SQRT2); cam.lookAt(TG); if (SC.roll) cam.rotateZ(SC.roll); cam.zoom = O.zoom || 1; cam.updateMatrixWorld(); cam.updateProjectionMatrix();
  const P = (x, y, z) => { const v = new THREE.Vector3(x, y, z).project(cam); return [((v.x + 1) / 2) * W, ((1 - v.y) / 2) * H]; };
  if (TH.table) TH.table(scene, { THREE, M, put });
  const font = await loadFont(); const HL = TH.hl; const ppu = O.fast ? 150 : (TH.board.ppu ?? 300); const TT = TH.board.thick ?? 0.34; const lo = -RIM, hi = 8 + RIM;
  const sqT = {}; const T = (k, o) => (sqT[k] ||= sqTex(o));
  for (const B of SC.boards) { const [ox, oz] = B.off || [0, 0]; const G = new THREE.Group(); G.position.set(ox, 0, oz); scene.add(G); const room = B.room; const ch = channelOf(room);
    const side = TH.board.sideMat(); for (const [x0, x1, z0, z1] of bodyRects(ch, lo, hi)) put(G, new THREE.BoxGeometry(x1 - x0, TT, z1 - z0), side, [(x0 + x1) / 2, -TT / 2 - 0.003, (z0 + z1) / 2], [0, 0, 0], null, { cast: true });
    const top = boardTop(TH, ppu, ch); const topMat = M({ map: top.map, roughnessMap: top.roughnessMap, alphaMap: top.alphaMap, alphaTest: 0.5, roughness: 1, metalness: TH.board.metal ?? 0, envMapIntensity: TH.board.env ?? 0.3 });
    put(G, new THREE.PlaneGeometry(BS, BS), topMat, [4, 0, 4], [-Math.PI / 2, 0, 0], null, { cast: false });
    if (TH.board.bolts) for (const [bx, bz] of [[lo + 0.2, lo + 0.2], [hi - 0.2, lo + 0.2], [lo + 0.2, hi - 0.2], [hi - 0.2, hi - 0.2]]) put(G, new THREE.CylinderGeometry(0.075, 0.075, 0.03, 6), M({ color: 0x9aa1a5, metalness: 0.9, roughness: 0.3 }), [bx, 0.015, bz]);
    // tesis ortamı: engeller (dolap, palet) ve kepenkler YZ'nin tesisine göre; makineler her YZ'de aynı, kenarda duvar yok
    const FACI = SC.ai || 'VERITY', OB = OBST[FACI] || {};
    // oda nesneleri
    for (const o of room.obj) { let m = null; const c = [o.u + 0.5, 0, o.v + 0.5];
      const KF = KIT[o.fac || FACI] || {};
      if (o.t === 'rubble' && KF.rubble) { m = KF.rubble(o); m.position.set(...c); m.rotation.y = o.r ?? 0; G.add(m); continue; }
      if (o.t === 'trough') { m = RULE.trough(o); if (o.dir === 'z') { m.rotation.y = Math.PI / 2; m.position.set(o.u + 0.5, 0, o.v + o.len / 2); } else m.position.set(o.u + o.len / 2, 0, o.v + 0.5); G.add(m); continue; }
      if (o.t === 'pool') { m = RULE.pool(o); m.position.set(o.u + o.w / 2, 0, o.v + o.d / 2); G.add(m); continue; }
      if (RULE[o.t]) { m = RULE[o.t](o); if (o.free) { m.position.set(o.x, o.y ?? 0, o.z); m.rotation.y = o.r ?? 0; G.add(m); continue; } m.rotation.y = o.r ?? 0; }
      else if (/^(wall\d?|bridge)$/.test(o.t)) { m = (KF[o.t] || KF.wall)(o); m.rotation.y = o.r ?? 0; if (o.free) { m.position.set(o.x, 0, o.z); G.add(m); continue; } }
      else if (o.t === 'locker') { m = OB.locker ? OB.locker() : locker({ color: TH.lockerColor }); m.rotation.y = o.r ?? 0; }
      else if (o.t === 'trench') { const CK = KF[o.kit || 'channel']; m = CK ? CK(o.len) : trench(o.len); if (o.dir === 'z') { m.rotation.y = Math.PI / 2; m.position.set(o.u + 0.5, 0, o.v + o.len / 2); } else m.position.set(o.u + o.len / 2, 0, o.v + 0.5); G.add(m); continue; }
      else if (o.t === 'cond') m = condenser(); else if (o.t === 'civil') m = civilServer(); else if (o.t === 'pano') m = fuseBoard(); else if (o.t === 'copy') { m = copyCabinet(); m.rotation.y = o.r ?? 0; }
      else if (o.t === 'valve') { m = valve(); m.rotation.y = o.r ?? 0; } else if (o.t === 'crate') { m = supplyCrate({ open: o.open }); m.rotation.y = o.r ?? 0; } else if (o.t === 'antenna') m = antennaMast();
      else if (o.t === 'relay') { m = fieldRelay(); m.position.set(o.u + 1, 0, o.v + 1); G.add(m); continue; }
      else if (o.t === 'pallet') { m = OB.pallet ? OB.pallet(o.w || 1, o.d || 1, palletStack) : palletStack(o.w || 1, o.d || 1); m.position.set(o.u + (o.w || 1) / 2, 0, o.v + (o.d || 1) / 2); G.add(m); continue; }
      else if (o.t === 'door') { m = (KF.door || DOORS[o.fac || FACI] || shutter)({ w: o.w ?? 0.76, h: o.h ?? 1.06, open: o.open ?? 0.56, lamp: o.lamp ?? 0xffb347, sign: o.sign }); m.position.set(o.x, 0, o.z); m.rotation.y = o.r ?? -Math.PI / 2; G.add(m); continue; }
      if (m) { m.position.set(...c); if (o.s) m.scale.multiplyScalar(o.s); G.add(m); } }
    // ekip ve makineler
    for (const t of B.team || []) { const mats = TH.pawn(t); const p = t.dog ? dogPawn(mats) : letterPawn(t.k, font, mats); p.position.set(t.u + 0.5, 0, t.v + 0.5); G.add(p);
      if (t.load) { const l = carriedLoad(); l.position.set(t.u + 0.5 + 0.2, 0.09, t.v + 0.5 + 0.23); l.rotation.y = -Math.PI / 4; G.add(l); } }
    for (const m of B.mach || []) { const p = (SIG[m.t] || { robot: robotPiece, drone: dronePiece, mortar: mortarPiece, lift: liftPiece }[m.t])({ dim: m.dim, ...m }); p.position.set(m.u + 0.5 + (m.du || 0), m.y || 0, m.v + 0.5 + (m.dv || 0)); p.rotation.y = m.r ?? Math.atan2(-0.55, -1); G.add(p); }
    // zemin örtüleri (vinç gölgesi, sığ su …): {x, z, w, d, draw(ctx, W, H, ppu), y, op}
    for (const f of B.floor || []) { const pp = f.ppu || 160; const c = cnv(Math.round(f.w * pp), Math.round(f.d * pp)); f.draw(c.getContext('2d'), c.width, c.height, pp); const mat = new THREE.MeshBasicMaterial({ map: tex(c), transparent: true, depthWrite: false, toneMapped: false, opacity: f.op ?? 1 });
      if (f.lit) { const m2 = M({ map: tex(c), transparent: true, depthWrite: false, roughness: f.rough ?? 0.2, metalness: f.metal ?? 0.1, opacity: f.op ?? 1 }); const mm = put(G, new THREE.PlaneGeometry(f.w, f.d), m2, [f.x + f.w / 2, f.y ?? 0.004, f.z + f.d / 2], [-Math.PI / 2, 0, 0], null, { cast: false }); mm.renderOrder = f.ro ?? 1; }
      else { const mm = put(G, new THREE.PlaneGeometry(f.w, f.d), mat, [f.x + f.w / 2, f.y ?? 0.004, f.z + f.d / 2], [-Math.PI / 2, 0, 0], null, { cast: false, recv: false }); mm.renderOrder = f.ro ?? 1; } }
    // yer işaretleri
    const hl = B.hl || {}; const deco = (u, v, t, y = 0.005, s = 0.985, ro = 2) => { const m = put(G, new THREE.PlaneGeometry(s, s), new THREE.MeshBasicMaterial({ map: t, transparent: true, depthWrite: false, toneMapped: false }), [u + 0.5, y, v + 0.5], [-Math.PI / 2, 0, 0], null, { cast: false, recv: false }); m.renderOrder = ro; return m; };
    for (const [u, v] of hl.walk || []) if (!(hl.hover && u === hl.hover[0] && v === hl.hover[1])) deco(u, v, T('walk', HL.walk));
    if (hl.hover) deco(hl.hover[0], hl.hover[1], T('hover', HL.hover), 0.006);
    for (const [u, v] of hl.gate || []) deco(u, v, T('gate', HL.gate));
    for (const [u, v] of hl.exit || []) deco(u, v, T('exit', { fill: '#22a05a', fa: 0.12, stroke: '#1e8a4c', lw: 9, dash: [24, 14] }));
    for (const [u, v] of hl.target || []) deco(u, v, T('target', HL.target), 0.006);
    for (const [u, v] of hl.incoming || []) deco(u, v, T('inc', { fill: '#d33a2c', fa: 0.08, stroke: '#c42f22', lw: 8, dash: [22, 14] }), 0.006);
    for (const [u, v] of hl.brackets || []) deco(u, v, T('br', { brackets: '#21b866', blw: 10, bl: 60 }), 0.007);
    if (hl.bracketHot) deco(hl.bracketHot[0], hl.bracketHot[1], T('brh', { fill: '#21b866', fa: 0.26, brackets: '#1fd17a', blw: 16, bl: 78 }), 0.007);
    if (hl.guide) deco(hl.guide[0], hl.guide[1], T('guide', { fill: '#f5d646', fa: 0.16, stroke: '#f5d646', lw: 14, inset: 8 }), 0.008, 1.02);
    for (const [u, v] of hl.rings || []) deco(u, v, T('ring', { ring: '#e0372a', rlw: 9 }), 0.0065, 1.04);
    // hayalet uyanma işareti (kopya niyeti): kahverengi kesik halka + saydam dron
    for (const [u, v] of hl.ghost || []) { deco(u, v, T('ghost', { fill: '#854005', fa: 0.1, ring: '#854005', rlw: 9, rdash: [20, 13], rr: 100 }), 0.0068, 1.0, 3); const gd = dronePiece({}); gd.traverse((m) => { if (m.isMesh) { m.material = new THREE.MeshBasicMaterial({ color: 0xe0b183, transparent: true, opacity: 0.5, depthWrite: false, toneMapped: false }); m.castShadow = false; m.renderOrder = 5; } }); gd.position.set(u + 0.5, 0, v + 0.5); gd.rotation.y = -0.6; G.add(gd); }
    if (hl.needle) deco(hl.needle[0], hl.needle[1], T('needle', { needle: '#d0362a' }), 0.006, 0.9);
    for (const r of hl.rule || []) { const t = ruleTex(r); const w = r.w || 1, d = r.d || 1; const m = put(G, new THREE.PlaneGeometry(w * 0.985, d * 0.985), new THREE.MeshBasicMaterial({ map: t, transparent: true, depthWrite: false, toneMapped: false }), [r.u + w / 2, r.y ?? 0.0055, r.v + d / 2], [-Math.PI / 2, 0, 0], null, { cast: false, recv: false }); m.renderOrder = r.ro ?? 2; }
    if (hl.sel) { const c = cnv(256, 256), x = c.getContext('2d'); x.strokeStyle = HL.sel; x.lineWidth = 16; x.beginPath(); x.arc(128, 128, 112, 0, 7); x.stroke(); x.globalAlpha = 0.25; x.fillStyle = HL.sel; x.fill(); deco(hl.sel[0], hl.sel[1], tex(c), 0.007, 0.96, 3); }
    if (hl.path) { const pm = new THREE.MeshBasicMaterial({ color: hl.pathColor ?? HL.path, transparent: true, depthWrite: false, toneMapped: false }), pmF = new THREE.MeshBasicMaterial({ color: 0x9cc2ff, transparent: true, depthWrite: false, toneMapped: false }); const pts = hl.path.map(([u, v]) => [u + 0.5, v + 0.5]);
      const seg = (a, b, s0, s1, thin) => { const dx = b[0] - a[0], dz = b[1] - a[1], L = Math.hypot(dx, dz); const ux = dx / L, uz = dz / L; const dl = thin ? 0.07 : 0.16, st = thin ? 0.15 : 0.26, wd = thin ? 0.034 : 0.075; let t = s0; while (t < L - s1) { const t1 = Math.min(t + dl, L - s1); const m = put(G, new THREE.PlaneGeometry(t1 - t, wd), thin ? pmF : pm, [a[0] + (ux * (t + t1)) / 2, 0.012, a[1] + (uz * (t + t1)) / 2], [-Math.PI / 2, 0, -Math.atan2(dz, dx)], null, { cast: false, recv: false }); m.renderOrder = 4; t += st; } };
      for (let i = 0; i < pts.length - 1; i++) seg(pts[i], pts[i + 1], i === 0 ? 0.42 : 0.1, i === pts.length - 2 ? 0.38 : 0.1, (hl.pathFree || []).includes(i));
      for (let i = 1; i < pts.length - 1; i++) put(G, new THREE.CircleGeometry(0.07, 24), pm, [pts[i][0], 0.013, pts[i][1]], [-Math.PI / 2, 0, 0], null, { cast: false, recv: false }).renderOrder = 4;
      const [ex2, ez2] = pts[pts.length - 1], [px2, pz2] = pts[pts.length - 2]; const an = Math.atan2(ez2 - pz2, ex2 - px2); const sh = new THREE.Shape(); sh.moveTo(0.2, 0); sh.lineTo(-0.1, 0.15); sh.lineTo(-0.1, -0.15); sh.closePath();
      put(G, new THREE.ShapeGeometry(sh), pm, [ex2 - Math.cos(an) * 0.3, 0.013, ez2 - Math.sin(an) * 0.3], [-Math.PI / 2, 0, -an], null, { cast: false, recv: false }).renderOrder = 4; } }
  TH.lights(scene, { THREE, M, put });
  for (const l of SC.light2 ? [].concat(SC.light2) : []) { const L2 = l.point ? new THREE.PointLight(l.c, l.i, l.dist ?? 0, l.decay ?? 1.4) : new THREE.DirectionalLight(l.c, l.i); L2.position.set(...l.pos); if (!l.point) { L2.target.position.set(...(l.tg || [4, 0, 4])); scene.add(L2.target); } scene.add(L2); }
  if (O.wide) scene.traverse((o) => { if (o.isDirectionalLight && o.castShadow) { Object.assign(o.shadow.camera, { left: -15, right: 15, top: 15, bottom: -15, far: 46 }); o.shadow.camera.updateProjectionMatrix(); } });
  const composer = new EffectComposer(renderer); composer.addPass(new RenderPass(scene, cam));
  if (!O.fast) { const gt = new GTAOPass(scene, cam, W * ss, H * ss, undefined, { radius: 0.3, distanceExponent: 1.4, thickness: 2, scale: 1, samples: 16, distanceFallOff: 1, screenSpaceRadius: false }); gt.blendIntensity = TH.ao ?? 0.85; composer.addPass(gt); }
  composer.addPass(new UnrealBloomPass(new THREE.Vector2(W * ss, H * ss), TH.bloom?.[0] ?? 0.22, TH.bloom?.[1] ?? 0.45, TH.bloom?.[2] ?? 1.0)); composer.addPass(new OutputPass());
  composer.render(); return { canvas: renderer.domElement, P }; }
