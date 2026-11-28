// Baskın ekranları · çelik (R01–R10): ?r=R01 … R10, R02EN. Tahta (3B) + tahta üstü etiketler + çelik arayüz.
import { buildScene, W, H } from './sboard.js';
import { drawUI } from './sui.js';
import { kit } from './hud.js';
import { finish, cnv } from './rtex.js';
import { CELIK } from './th_celik.js';
import { STATES } from './sstates.js';
const q = new URLSearchParams(location.search); const RK = q.get('r') || 'R02'; const FAST = !!q.get('fast'); const SC = STATES[RK]; const LG = SC.lang || 'tr';
await Promise.all(['400 20px "Libre Franklin"', '500 20px "Libre Franklin"', '600 20px "Libre Franklin"', '700 20px "Libre Franklin"', '500 20px "IBM Plex Mono"', '700 20px "IBM Plex Mono"', '800 20px "Big Shoulders Stencil Display"'].map((f) => document.fonts.load(f)));
const TH = CELIK, U = TH.U, C = U.c; const T = (v) => (v && v.tr !== undefined ? v[LG] : v);
const { canvas: g3, P } = await buildScene(TH, SC, { ss: FAST ? 1 : 2, fast: FAST, wide: SC.wide });
const cv = document.createElement('canvas'); cv.width = W; cv.height = H; const x = cv.getContext('2d'); const k = kit(x);
x.drawImage(finish(g3, W, H, { vig: 0.42, grain: 0.03, seed: 5 }), 0, 0);
const PB = (b, u, y, v) => { const o = SC.boards[b].off || [0, 0]; return P(u + o[0], y, v + o[1]); };
// ---------- karartma + spot (sonuç kartı) ----------
if (SC.dark) { const [sx, sy] = PB(0, ...SC.dark.at); const d = cnv(W, H), dx = d.getContext('2d'); dx.fillStyle = 'rgba(5,7,9,0.7)'; dx.fillRect(0, 0, W, H); dx.globalCompositeOperation = 'destination-out'; const g = dx.createRadialGradient(sx, sy, 0, sx, sy, SC.dark.r); g.addColorStop(0, 'rgba(0,0,0,1)'); g.addColorStop(0.55, 'rgba(0,0,0,0.85)'); g.addColorStop(1, 'rgba(0,0,0,0)'); dx.fillStyle = g; dx.fillRect(0, 0, W, H); x.drawImage(d, 0, 0);
  x.save(); x.globalCompositeOperation = 'screen'; const g2 = x.createRadialGradient(sx, sy, 0, sx, sy, SC.dark.r * 0.8); g2.addColorStop(0, 'rgba(255,236,200,0.16)'); g2.addColorStop(1, 'rgba(255,236,200,0)'); x.fillStyle = g2; x.fillRect(0, 0, W, H); x.restore(); }
// ---------- ikonlar ----------
const ICO = { wrench: (cx, cy, c) => U.wrench(x, cx, cy, c),
  drone: (cx, cy, c) => { x.save(); x.strokeStyle = c; x.fillStyle = c; x.lineWidth = 2.2; for (const [sx, sy] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) { x.beginPath(); x.arc(cx + sx * 5.5, cy + sy * 5.5, 3.4, 0, 7); x.stroke(); } x.beginPath(); x.moveTo(cx - 4, cy - 4); x.lineTo(cx + 4, cy + 4); x.moveTo(cx + 4, cy - 4); x.lineTo(cx - 4, cy + 4); x.stroke(); x.restore(); },
  mortar: (cx, cy, c) => { x.save(); x.fillStyle = c; x.translate(cx, cy - 1); x.rotate(0.75); x.fillRect(-3, -10, 6, 14); x.fillRect(-4.5, -11, 9, 3); x.restore(); x.save(); x.fillStyle = c; x.fillRect(cx - 8, cy + 6, 16, 3); x.restore(); },
  lift: (cx, cy, c) => { x.save(); x.fillStyle = c; x.fillRect(cx - 7, cy - 8, 3, 16); x.fillRect(cx + 4, cy - 8, 3, 16); x.fillRect(cx - 7, cy - 4, 14, 2.5); x.fillRect(cx - 7, cy + 2, 14, 2.5); x.restore(); },
  crate: (cx, cy, c) => { x.save(); x.strokeStyle = c; x.lineWidth = 1.8; x.strokeRect(cx - 9, cy - 6, 18, 12); x.beginPath(); x.moveTo(cx - 9, cy - 1); x.lineTo(cx + 9, cy - 1); x.moveTo(cx - 3, cy - 6); x.lineTo(cx - 3, cy + 6); x.moveTo(cx + 3, cy - 6); x.lineTo(cx + 3, cy + 6); x.stroke(); x.restore(); },
  relay: (cx, cy, c) => { x.save(); x.fillStyle = c; x.fillRect(cx - 9, cy - 1, 18, 9); x.fillRect(cx - 6, cy - 9, 2, 9); x.fillRect(cx + 3, cy - 7, 2, 7); x.restore(); },
  warn: (cx, cy) => { x.save(); x.fillStyle = C.obj; x.strokeStyle = '#16130F'; x.lineWidth = 1.5; x.beginPath(); x.moveTo(cx, cy - 9); x.lineTo(cx + 10, cy + 8); x.lineTo(cx - 10, cy + 8); x.closePath(); x.fill(); x.stroke(); x.fillStyle = '#16130F'; x.fillRect(cx - 1.2, cy - 3, 2.4, 6); x.fillRect(cx - 1.2, cy + 4.5, 2.4, 2.2); x.restore(); },
  brief: (cx, cy, c) => { x.save(); x.strokeStyle = c; x.fillStyle = c; x.lineWidth = 1.6; x.strokeRect(cx - 3, cy - 7, 6, 3); x.fillRect(cx - 7, cy - 4, 14, 10); x.restore(); } };
// ---------- etiket, bayrak, niyet okları ----------
const tag = (X, Y, lead, hp, o = {}) => { const s = 12, g = 3; const lw = o.icon || lead ? 22 : 0; const w = 12 + lw + hp[1] * (s + g) + (o.armor ? 20 : 0) + (o.load ? 22 : 0) + 6; const h = 30; U.tag(x, X - w / 2, Y - h / 2, w, h, o);
  let cx = X - w / 2 + 10; if (o.icon) { ICO[o.icon](cx + 8, Y, C.ai); cx += lw; } else if (lead) { k.text(lead, cx + 7, Y + 6, { f: U.mono, w: 700, px: 16, c: C.tagInk, a: 'center' }); cx += lw; }
  for (let i = 0; i < hp[1]; i++) { if (i < hp[0]) k.fill(cx + i * (s + g), Y - s / 2, s, s, o.pip || C.hp); else { if (o.wound && i === hp[0]) k.fill(cx + i * (s + g), Y - s / 2, s, s, 'rgba(239,75,60,0.35)'); k.rect(cx + i * (s + g), Y - s / 2, s, s, C.ai, 2); } } cx += hp[1] * (s + g) + 4;
  if (o.armor) { x.save(); x.fillStyle = C.tagInk2; x.beginPath(); x.moveTo(cx, Y - 6); x.lineTo(cx + 12, Y - 6); x.lineTo(cx + 12, Y + 1); x.quadraticCurveTo(cx + 12, Y + 7, cx + 6, Y + 9); x.quadraticCurveTo(cx, Y + 7, cx, Y + 1); x.closePath(); x.fill(); x.restore(); cx += 20; }
  if (o.load) ICO.brief(cx + 8, Y, C.obj); };
const label = (X, Y, s, o = {}) => { const px = 15; const t = T(s); const ic = o.kind === 'warn' || o.kind === 'crate' || o.kind === 'relay'; const pw = o.pips ? o.pips[1] * 15 + 8 : 0; const w = k.meas(t, { f: U.mono, px, w: 700, ls: 1 }) + 22 + (ic ? 26 : 0) + pw; const X0 = X - w / 2;
  const col = o.kind === 'gate' ? C.gateInk : o.kind === 'ai' ? C.ai : o.kind === 'relay' ? C.ink : o.kind ? C.tagInk : C.tagInk2; U.tag(x, X0, Y - 15, w, 30, { stroke: o.kind === 'gate' ? C.gate : o.kind === 'ai' ? C.ai : undefined });
  let tx0 = X0 + 11; if (ic) { ICO[o.kind](X0 + 20, Y, o.kind === 'crate' ? C.ink2 : o.kind === 'relay' ? C.ok : null); tx0 += 26; } k.text(t, tx0, Y + 5, { f: U.mono, w: 700, px, c: col, ls: 1 });
  if (o.pips) { const px0 = tx0 + k.meas(t, { f: U.mono, px, w: 700, ls: 1 }) + 8; for (let i = 0; i < o.pips[1]; i++) { if (i < o.pips[0]) k.fill(px0 + i * 15, Y - 6, 12, 12, o.kind === 'relay' ? C.ok : C.ai); else k.rect(px0 + i * 15, Y - 6, 12, 12, C.mute, 2); } } return w; };
const flag = (X, Y, n, st, lab) => { x.save(); x.globalAlpha = st === 'done' ? 0.5 : 1; x.strokeStyle = '#c9cfd2'; x.lineWidth = 2.4; x.beginPath(); x.moveTo(X + 14, Y - 4); x.lineTo(X + 14, Y - 64); x.stroke(); x.restore();
  x.save(); x.globalAlpha = st === 'done' ? 0.55 : 1; x.shadowColor = st === 'active' ? 'rgba(239,75,60,0.7)' : 'rgba(0,0,0,0.5)'; x.shadowBlur = st === 'active' ? 16 : 8; x.fillStyle = st === 'active' ? C.ai : '#1f2326'; x.fillRect(X + 15, Y - 68, 30, 30); x.restore();
  x.save(); x.globalAlpha = st === 'done' ? 0.55 : 1; if (st !== 'active') { x.strokeStyle = st === 'done' ? C.mute : C.ai; x.lineWidth = 2; x.strokeRect(X + 16, Y - 67, 28, 28); } x.restore();
  k.text(String(n), X + 30, Y - 46, { f: 'IBM Plex Mono', w: 700, px: 19, c: st === 'active' ? '#fff' : st === 'done' ? C.mute : C.ai, a: 'center', al: st === 'done' ? 0.7 : 1 }); if (st === 'done') k.line([[X + 19, Y - 52], [X + 41, Y - 52]], C.mute, 2);
  if (lab) { const w = k.meas(lab, { f: U.mono, px: 15, w: 700, ls: 1 }) + 20; U.tag(x, X + 10 - w, Y - 68, w, 30, { stroke: C.ai }); k.text(lab, X + 10 - w / 2, Y - 48, { f: U.mono, w: 700, px: 15, c: C.ai, a: 'center', ls: 1 }); } };
const bez = (a, b, h) => { const m = [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2 - h * 70]; const pts = []; for (let i = 0; i <= 24; i++) { const t = i / 24; pts.push([(1 - t) * (1 - t) * a[0] + 2 * (1 - t) * t * m[0] + t * t * b[0], (1 - t) * (1 - t) * a[1] + 2 * (1 - t) * t * m[1] + t * t * b[1]]); } return pts; };
function intent(b, m, it) { const a = PB(b, m.u + 0.5, it.kind === 'move' ? 0.08 : 0.32, m.v + 0.5); const e = it.pt ? PB(b, it.to[0], 0.3, it.to[1]) : PB(b, it.to[0] + 0.5, 0.06, it.to[1] + 0.5);
  let pts = it.curve ? bez(a, e, it.curve) : [a, e]; const an0 = Math.atan2(pts[1][1] - pts[0][1], pts[1][0] - pts[0][0]); const cut = (p, d) => { let L = 0; const out = [p[0]]; for (let i = 1; i < p.length; i++) out.push(p[i]); return out; };
  // baştan 24 px, sondan 10 px kısalt
  const trim = (p, s0, s1) => { const len = (q) => Math.hypot(q[1][0] - q[0][0], q[1][1] - q[0][1]); let r = [...p]; let d = s0; while (r.length > 2 && len(r) < d) { d -= len(r); r.shift(); } { const [p0, p1] = r; const L = len(r); r[0] = [p0[0] + ((p1[0] - p0[0]) * d) / L, p0[1] + ((p1[1] - p0[1]) * d) / L]; }
    r.reverse(); d = s1; while (r.length > 2 && len(r) < d) { d -= len(r); r.shift(); } { const [p0, p1] = r; const L = len(r); r[0] = [p0[0] + ((p1[0] - p0[0]) * d) / L, p0[1] + ((p1[1] - p0[1]) * d) / L]; } return r.reverse(); };
  pts = trim(pts, it.kind === 'move' ? 22 : 26, 12); const n = pts.length; const an = Math.atan2(pts[n - 1][1] - pts[n - 2][1], pts[n - 1][0] - pts[n - 2][0]); const al = it.faded ? 0.38 : 1;
  if (it.beam) k.line(pts, 'rgba(245,214,70,0.55)', 18, { sh: 'rgba(245,214,70,0.8)', shb: 14 });
  if (it.kind === 'move') { k.line(pts, 'rgba(0,0,0,0.45)', 6, { dash: [12, 9], al }); k.line(pts, '#E09A4A', 3.5, { dash: [12, 9], al }); k.arrowHead(pts[n - 1][0] + Math.cos(an) * 6, pts[n - 1][1] + Math.sin(an) * 6, an, '#E09A4A', 15, { al }); }
  else { k.line(pts, '#FFFFFF', 10, { al: al * 0.95 }); k.line(pts, C.ai, 5.5, { al }); k.arrowHead(pts[n - 1][0] + Math.cos(an) * 10, pts[n - 1][1] + Math.sin(an) * 10, an, C.ai, 20, { al }); }
  if (it.cancel) { const mp = pts[Math.floor(n / 2)]; const s = 12; k.line([[mp[0] - s, mp[1] - s], [mp[0] + s, mp[1] + s]], '#6FA6FF', 3.5, { dash: [5, 3] }); k.line([[mp[0] + s, mp[1] - s], [mp[0] - s, mp[1] + s]], '#6FA6FF', 3.5, { dash: [5, 3] }); } }
SC.boards.forEach((B, b) => { for (const m of B.mach || []) for (const it of m.intent || []) intent(b, m, it); });
// rehber sekmesi
if (SC.tab) { const [X, Y] = PB(0, ...SC.tab.at); const w = k.meas(SC.tab.text, { f: U.mono, px: 15, w: 700, ls: 1.5 }) + 22; x.save(); x.shadowColor = 'rgba(0,0,0,0.5)'; x.shadowBlur = 8; x.fillStyle = '#F5D646'; x.fillRect(X + 4, Y - 34, w, 30); x.restore(); k.text(SC.tab.text, X + 4 + w / 2, Y - 13, { f: U.mono, w: 700, px: 15, c: '#14181A', a: 'center', ls: 1.5 }); }
// kişi ve makine etiketleri, bayraklar
SC.boards.forEach((B, b) => {
  for (const t of B.team || []) { if (t.dog) { const [X, Y] = PB(b, t.u + 0.5, 0.66, t.v + 0.5); tag(X + 4, Y - 16, t.k, t.hp, { armor: t.armor, sel: t.sel }); continue; } const [X, Y] = PB(b, t.u + 0.5, 0, t.v + 0.5); const d = t.tagD || [-2, 36]; tag(X + d[0], Y + d[1], t.k, t.hp, { armor: t.armor, sel: t.sel, load: t.load, wound: t.wound }); }
  for (const m of B.mach || []) { const [X, Y] = PB(b, m.u + 0.5, 0, m.v + 0.5); const d = m.tagD || [2, 38]; tag(X + d[0], Y + d[1], null, m.hp, { icon: { robot: 'wrench', drone: 'drone', mortar: 'mortar', lift: 'lift' }[m.t], pip: C.ai });
    if (m.flag) { const [fx, fy] = PB(b, m.u + 0.5, m.t === 'drone' ? 1.25 : 1.0, m.v + 0.5); const fd = m.flagD || [0, 0]; flag(fx + fd[0], fy + fd[1], m.flag.n, m.flag.st, m.label); } else if (m.label) { const [fx, fy] = PB(b, m.u + 0.5, 1.0, m.v + 0.5); label(fx, fy - 40, m.label, { kind: 'ai' }); } } });
for (const l of SC.labels || []) { const [X, Y] = PB(l.b || 0, ...l.at); const d = l.d || [0, 0]; label(X + d[0], Y + d[1], l.text, { kind: l.kind, pips: l.pips }); }
for (const dm of SC.dmg || []) { const [X, Y] = PB(0, ...dm.at); const w = 46; x.save(); x.shadowColor = 'rgba(239,75,60,0.6)'; x.shadowBlur = 12; x.fillStyle = '#1f2326'; x.fillRect(X - w / 2, Y - 34, w, 32); x.restore(); x.save(); x.strokeStyle = C.ai; x.lineWidth = 2.4; x.strokeRect(X - w / 2 + 1, Y - 33, w - 2, 30); x.restore(); k.text(dm.text, X, Y - 10, { f: 'IBM Plex Mono', w: 700, px: 21, c: C.ai, a: 'center' }); }
drawUI(x, k, U, SC.ui, LG);
document.body.appendChild(cv); window.__done = true;
