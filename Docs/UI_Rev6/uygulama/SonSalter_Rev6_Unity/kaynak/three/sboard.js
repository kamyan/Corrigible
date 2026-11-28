// Baskın ekranları · durum odaklı tahta: bir ya da iki pafta (kaydırmalı), oda nesneleri, ekip, makineler, yer işaretleri.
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
export const W = 1920, H = 1080; const RIM = 0.42, BS = 8 + 2 * RIM;

export const channelOf = (room) => room.obj.filter((o) => o.t === 'trench').flatMap((o) => [...Array(o.len).keys()].map((i) => (o.dir === 'z' ? [o.u, o.v + i] : [o.u + i, o.v])));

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
  if (o.ring) { x.globalAlpha = 1; x.strokeStyle = o.ring; x.lineWidth = o.rlw || 10; x.beginPath(); x.arc(128, 128, 104, 0, 7); x.stroke(); }
  if (o.needle) { x.strokeStyle = o.needle; x.lineWidth = 8; x.beginPath(); x.arc(128, 128, 84, 0, 7); x.stroke(); x.lineWidth = 5; for (let i = 0; i < 12; i++) { const an = (i * Math.PI) / 6; x.beginPath(); x.moveTo(128 + Math.cos(an) * 92, 128 + Math.sin(an) * 92); x.lineTo(128 + Math.cos(an) * 112, 128 + Math.sin(an) * 112); x.stroke(); } x.lineWidth = 7; x.beginPath(); x.moveTo(128, 128); x.lineTo(160, 70); x.stroke(); x.fillStyle = o.needle; x.beginPath(); x.arc(128, 128, 12, 0, 7); x.fill(); }
  return tex(c); }

export async function buildScene(TH, SC, O = {}) {
  const ss = O.ss ?? 2; await Promise.all(['700 60px "IBM Plex Mono"', '800 60px "Big Shoulders Stencil Display"', '700 60px "Libre Franklin"'].map((f) => document.fonts.load(f)));
  const renderer = new THREE.WebGLRenderer({ antialias: false, preserveDrawingBuffer: true }); renderer.setPixelRatio(ss); renderer.setSize(W, H, false);
  renderer.toneMapping = THREE.ACESFilmicToneMapping; renderer.toneMappingExposure = TH.exposure ?? 1; renderer.shadowMap.enabled = true; renderer.shadowMap.type = THREE.PCFShadowMap; renderer.outputColorSpace = THREE.SRGBColorSpace;
  const scene = new THREE.Scene(); scene.background = new THREE.Color(TH.bg ?? 0x101214); const pmrem = new THREE.PMREMGenerator(renderer); scene.environment = pmrem.fromScene(new RoomEnvironment(renderer), 0.04).texture;
  const boardPx = 1010, cx = 960, cy = 528; const FW = (8 * Math.SQRT2 * W) / boardPx, FH = (FW * H) / W; const ee = ((H / 2 - cy) / H) * FH;
  const cam = new THREE.OrthographicCamera(-FW / 2, FW / 2, FH / 2 - ee, -FH / 2 - ee, 0.1, 200); const el = THREE.MathUtils.degToRad(35.3), TG = new THREE.Vector3(4, 0, 4), DST = 40;
  cam.position.set(TG.x - (DST * Math.cos(el)) / Math.SQRT2, DST * Math.sin(el), TG.z + (DST * Math.cos(el)) / Math.SQRT2); cam.lookAt(TG); cam.updateMatrixWorld(); cam.updateProjectionMatrix();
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
    const LKS = new Set(room.obj.filter((o) => o.t === 'locker').map((o) => o.u + ',' + o.v)); const hasLK = (u, v) => LKS.has(u + ',' + v);
    // oda nesneleri
    for (const o of room.obj) { let m = null; const c = [o.u + 0.5, 0, o.v + 0.5];
      if (o.t === 'locker') { if (OB.locker) { m = OB.locker({ detached: !(hasLK(o.u + 1, o.v) || hasLK(o.u - 1, o.v) || hasLK(o.u, o.v + 1) || hasLK(o.u, o.v - 1)) }); m.rotation.y = OB.bridge ? 0 : (o.r ?? 0); } else { m = locker({ color: TH.lockerColor }); m.rotation.y = o.r ?? 0; } }
      else if (o.t === 'trench') { m = trench(o.len); if (o.dir === 'z') { m.rotation.y = Math.PI / 2; m.position.set(o.u + 0.5, 0, o.v + o.len / 2); } else m.position.set(o.u + o.len / 2, 0, o.v + 0.5); G.add(m); continue; }
      else if (o.t === 'cond') m = condenser(); else if (o.t === 'civil') m = civilServer(); else if (o.t === 'pano') m = fuseBoard(); else if (o.t === 'copy') { m = copyCabinet(); m.rotation.y = o.r ?? 0; }
      else if (o.t === 'logs' && OB.logs) { m = OB.logs({ u: o.u, v: o.v }); m.rotation.y = o.r ?? 0; } else if (o.t === 'valve') { m = valve(); m.rotation.y = o.r ?? 0; } else if (o.t === 'crate') { m = supplyCrate({ open: o.open }); m.rotation.y = o.r ?? 0; } else if (o.t === 'antenna') m = antennaMast();
      else if (o.t === 'relay') { m = fieldRelay(); m.position.set(o.u + 1, 0, o.v + 1); G.add(m); continue; }
      else if (o.t === 'pallet') { m = OB.pallet ? OB.pallet(o.w || 1, o.d || 1, palletStack) : palletStack(o.w || 1, o.d || 1); m.position.set(o.u + (o.w || 1) / 2, 0, o.v + (o.d || 1) / 2); G.add(m); continue; }
      else if (o.t === 'door') { m = (DOORS[FACI] || shutter)({ w: o.w ?? 0.76, h: o.h ?? 1.06, open: o.open ?? 0.56, lamp: o.lamp ?? 0xffb347, sign: o.sign }); m.position.set(o.x, 0, o.z); m.rotation.y = o.r ?? -Math.PI / 2; G.add(m); continue; }
      if (m) { m.position.set(...c); if (o.s) m.scale.multiplyScalar(o.s); G.add(m); } }
    if (OB.bridge) for (const k of LKS) { const [u, v] = k.split(',').map(Number); if (hasLK(u + 1, v)) { const b = OB.bridge('x'); b.position.set(u + 1, 0, v + 0.5); G.add(b); } if (hasLK(u, v + 1)) { const b = OB.bridge('z'); b.position.set(u + 0.5, 0, v + 1); G.add(b); } }
    // ekip ve makineler
    for (const t of B.team || []) { const mats = TH.pawn(t); const p = t.dog ? dogPawn(mats) : letterPawn(t.k, font, mats); p.position.set(t.u + 0.5, 0, t.v + 0.5); G.add(p);
      if (t.load) { const l = carriedLoad(); l.position.set(t.u + 0.5 + 0.2, 0.09, t.v + 0.5 + 0.23); l.rotation.y = -Math.PI / 4; G.add(l); } }
    for (const m of B.mach || []) { const p = ({ robot: robotPiece, drone: dronePiece, mortar: mortarPiece, lift: liftPiece }[m.t])({ dim: m.dim }); p.position.set(m.u + 0.5, 0, m.v + 0.5); p.rotation.y = m.r ?? Math.atan2(-0.55, -1); G.add(p); }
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
    if (hl.needle) deco(hl.needle[0], hl.needle[1], T('needle', { needle: '#d0362a' }), 0.006, 0.9);
    if (hl.sel) { const c = cnv(256, 256), x = c.getContext('2d'); x.strokeStyle = HL.sel; x.lineWidth = 16; x.beginPath(); x.arc(128, 128, 112, 0, 7); x.stroke(); x.globalAlpha = 0.25; x.fillStyle = HL.sel; x.fill(); deco(hl.sel[0], hl.sel[1], tex(c), 0.007, 0.96, 3); }
    if (hl.path) { const pm = new THREE.MeshBasicMaterial({ color: hl.pathColor ?? HL.path, transparent: true, depthWrite: false, toneMapped: false }); const pts = hl.path.map(([u, v]) => [u + 0.5, v + 0.5]);
      const seg = (a, b, s0, s1) => { const dx = b[0] - a[0], dz = b[1] - a[1], L = Math.hypot(dx, dz); const ux = dx / L, uz = dz / L; let t = s0; while (t < L - s1) { const t1 = Math.min(t + 0.16, L - s1); const m = put(G, new THREE.PlaneGeometry(t1 - t, 0.075), pm, [a[0] + (ux * (t + t1)) / 2, 0.012, a[1] + (uz * (t + t1)) / 2], [-Math.PI / 2, 0, -Math.atan2(dz, dx)], null, { cast: false, recv: false }); m.renderOrder = 4; t += 0.26; } };
      for (let i = 0; i < pts.length - 1; i++) seg(pts[i], pts[i + 1], i === 0 ? 0.42 : 0.1, i === pts.length - 2 ? 0.38 : 0.1);
      for (let i = 1; i < pts.length - 1; i++) put(G, new THREE.CircleGeometry(0.07, 24), pm, [pts[i][0], 0.013, pts[i][1]], [-Math.PI / 2, 0, 0], null, { cast: false, recv: false }).renderOrder = 4;
      const [ex2, ez2] = pts[pts.length - 1], [px2, pz2] = pts[pts.length - 2]; const an = Math.atan2(ez2 - pz2, ex2 - px2); const sh = new THREE.Shape(); sh.moveTo(0.2, 0); sh.lineTo(-0.1, 0.15); sh.lineTo(-0.1, -0.15); sh.closePath();
      put(G, new THREE.ShapeGeometry(sh), pm, [ex2 - Math.cos(an) * 0.3, 0.013, ez2 - Math.sin(an) * 0.3], [-Math.PI / 2, 0, -an], null, { cast: false, recv: false }).renderOrder = 4; } }
  TH.lights(scene, { THREE, M, put });
  if (O.wide) scene.traverse((o) => { if (o.isDirectionalLight && o.castShadow) { Object.assign(o.shadow.camera, { left: -15, right: 15, top: 15, bottom: -15, far: 46 }); o.shadow.camera.updateProjectionMatrix(); } });
  const composer = new EffectComposer(renderer); composer.addPass(new RenderPass(scene, cam));
  if (!O.fast) { const gt = new GTAOPass(scene, cam, W * ss, H * ss, undefined, { radius: 0.3, distanceExponent: 1.4, thickness: 2, scale: 1, samples: 16, distanceFallOff: 1, screenSpaceRadius: false }); gt.blendIntensity = TH.ao ?? 0.85; composer.addPass(gt); }
  composer.addPass(new UnrealBloomPass(new THREE.Vector2(W * ss, H * ss), TH.bloom?.[0] ?? 0.22, TH.bloom?.[1] ?? 0.45, TH.bloom?.[2] ?? 1.0)); composer.addPass(new OutputPass());
  composer.render(); return { canvas: renderer.domElement, P }; }
