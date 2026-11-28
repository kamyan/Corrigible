// Son şalter · yeni görev (Ek 1): mühürlü → açık (12/12) → emir kâğıdı → final sürerken; K1'de damgadan sonraki an; Mars son raporu.
// Unity sahnesi bende yok: kfix_* karelerinin üstüne boyama. ?f=KLSM | KLSA | KLSR | KLSE | KLSF | K1B | FINM
const q = new URLSearchParams(location.search); const F = q.get('f');
const SRC = F === 'K1B' || F === 'K1T' ? '../pub/kfix_K1.jpg' : /^FIN/.test(F) ? '../pub/kfix_FIN.jpg' : F === 'K23M' ? '../pub/kfix_K23_clean.jpg' : '../pub/kfix_KLS.jpg';
await Promise.all(['700 19px "Courier Prime"', '400 19px "Courier Prime"', '400 20px "Libre Franklin"', '600 20px "Libre Franklin"', '700 20px "Libre Franklin"', '400 20px "Kalam"', '400 20px "VT323"', '700 20px "IBM Plex Mono"'].map((f) => document.fonts.load(f, 'İŞĞÜÖÇışğüöç')));
const img = await new Promise((res) => { const i = new Image(); i.onload = () => res(i); i.src = SRC; });
const W = 1920, H = 1080, cv = document.createElement('canvas'); cv.width = W; cv.height = H; const x = cv.getContext('2d', { willReadFrequently: true }); x.drawImage(img, 0, 0, W, H);
const PI = Math.PI;
const med = (X, Y, w, h) => { const d = x.getImageData(X, Y, w, h).data; const a = [[], [], []]; for (let i = 0; i < d.length; i += 4) { a[0].push(d[i]); a[1].push(d[i + 1]); a[2].push(d[i + 2]); } return a.map((v) => v.sort((p, q2) => p - q2)[v.length >> 1]); };
const rgb = (a, f = 1) => `rgb(${a.map((v) => Math.round(Math.min(255, v * f))).join(',')})`;
const mix = (hex, f) => { const n = parseInt(hex.slice(1), 16); return `rgb(${Math.round(((n >> 16) & 255) * f)},${Math.round(((n >> 8) & 255) * f)},${Math.round((n & 255) * f)})`; };
const T = (s, X, Y, o = {}) => { x.save(); x.font = `${o.it ? 'italic ' : ''}${o.w || 400} ${o.px || 18}px "${o.f || 'Libre Franklin'}"`; x.fillStyle = o.c || '#2b2722'; x.textAlign = o.a || 'left'; x.letterSpacing = (o.ls || 0) + 'px'; if (o.sh) { x.shadowColor = o.sh; x.shadowBlur = o.shb ?? 10; } if (o.al !== undefined) x.globalAlpha = o.al; x.fillText(s, X, Y); const w = x.measureText(s).width; x.restore(); return w; };
const meas = (s, o) => { x.save(); x.font = `${o.w || 400} ${o.px || 18}px "${o.f || 'Libre Franklin'}"`; x.letterSpacing = (o.ls || 0) + 'px'; const w = x.measureText(s).width; x.restore(); return w; };
const glow = (X, Y, r, col, a = 0.55) => { x.save(); x.globalCompositeOperation = 'screen'; const g = x.createRadialGradient(X, Y, 0, X, Y, r); g.addColorStop(0, col.replace('A', a)); g.addColorStop(0.35, col.replace('A', a * 0.45)); g.addColorStop(1, col.replace('A', 0)); x.fillStyle = g; x.fillRect(X - r, Y - r, 2 * r, 2 * r); x.restore(); };
const noise = (X, Y, w, h, amt = 10, seed = 3) => { const d = x.getImageData(X, Y, w, h); let s = seed; const rn = () => ((s = (s * 9301 + 49297) % 233280) / 233280); for (let i = 0; i < d.data.length; i += 4) { const n = (rn() - 0.5) * amt; d.data[i] += n; d.data[i + 1] += n; d.data[i + 2] += n; } x.putImageData(d, X, Y); };
const hz = (w, h, s = 22) => { const c = document.createElement('canvas'); c.width = w; c.height = h; const g = c.getContext('2d'); g.fillStyle = '#E0B021'; g.fillRect(0, 0, w, h); g.fillStyle = '#16130F'; for (let i = -h; i < w + h; i += s * 2) { g.beginPath(); g.moveTo(i, h); g.lineTo(i + s, h); g.lineTo(i + s + h, 0); g.lineTo(i + h, 0); g.closePath(); g.fill(); } return c; };

// ---------- alt teleks şeridi (kfix.js ile aynı ölçü: 960 × 44, 19 px) ----------
function telex(a, tag, s, tagCol = '#2b2722', sCol = '#2b2722') { const bg = med(1360, 1032, 60, 20); const f = (0.299 * bg[0] + 0.587 * bg[1] + 0.114 * bg[2]) / 228; const X0 = 480, Y0 = 1021, SW = 960, SH = 44;
  x.fillStyle = `rgb(${bg.join(',')})`; x.fillRect(X0 + 30, Y0 + 3, SW - 60, SH - 6); let cx = X0 + 40; const by = Y0 + 29; x.save(); x.textBaseline = 'alphabetic'; x.letterSpacing = '0.5px';
  x.font = '700 19px "Courier Prime"'; x.fillStyle = mix('#6e665a', f); x.fillText(a, cx, by); cx += x.measureText(a).width + 22;
  if (tag) { x.fillStyle = mix(tagCol, f); x.fillText(tag, cx, by); cx += x.measureText(tag).width + 16; } x.font = sCol !== '#2b2722' ? '700 19px "Courier Prime"' : '400 19px "Courier Prime"'; x.fillStyle = mix(sCol, f); x.fillText(s, cx, by); x.restore(); }

// =====================================================================================================
// 3B şalter (salter.js): kfix_KLS kamerasıyla saydam çizilir, arka plakanın silueti (+ açık kapak) içinde eski şalterin yerine konur
// =====================================================================================================
import { renderKLS } from './salter.js';
const GAINS = { 'cam_kls.json': [1.07, 0.981, 0.889], 'cam_k1.json': [0.77, 0.704, 0.611] }; let SW = null; // SW: { L (katman), lamp [x,y], lampR, lamba }
async function sw3(st, o = {}) { const camF = o.cam || 'cam_kls.json'; const R = await renderKLS(st, { cam: camF }); const L = document.createElement('canvas'); L.width = W; L.height = H; const lx = L.getContext('2d', { willReadFrequently: true }); lx.imageSmoothingQuality = 'high'; lx.drawImage(R.canvas, 0, 0, W, H);
  // masa pozu: eski kutunun ve kapağın arka plakadan taşan sağ kenarını yandaki duvarla ört
  if (o.inpaint) { const [X, Y, w, h] = o.inpaint; x.drawImage(cv, X + w, Y, w, h, X, Y, w, h); }
  // renk eşleme: arka plakanın boş kalan bölgeleri (lamba ile kanal arası, sağ üst şerit) — özgün kare / çizim, kanal başına çarpan
  const regs = [R.sample(0.135, -0.014, 0.245, -0.058)].concat(o.regs === 'A' ? [] : [R.sample(0.352, -0.09, 0.39, -0.19)]);
  const acc = (ctx, own) => { const v = [[], [], []]; for (const [X, Y, w, h] of regs) { const d = ctx.getImageData(Math.round(X), Math.round(Y), Math.max(1, Math.round(w)), Math.max(1, Math.round(h))).data; for (let i = 0; i < d.length; i += 4) { if (own && d[i + 3] < 250) continue; v[0].push(d[i]); v[1].push(d[i + 1]); v[2].push(d[i + 2]); } } return v.map((a) => a.sort((p, q2) => p - q2)[a.length >> 1]); };
  let gain = q.get('kalib') ? null : GAINS[camF]; if (!gain) { const oo = acc(x, false), m = acc(lx, true); gain = oo.map((v, i) => Math.max(0.5, Math.min(1.9, (v + 3) / (m[i] + 3)))); console.warn('[sw3] gain', camF, JSON.stringify(gain.map((v) => +v.toFixed(3))), 'orig', JSON.stringify(oo), 'mine', JSON.stringify(m)); }
  const im = lx.getImageData(0, 0, W, H), d = im.data; let sd = 7; const rn = () => ((sd = (sd * 9301 + 49297) % 233280) / 233280);
  for (let i = 0; i < d.length; i += 4) { if (!d[i + 3]) continue; const n = (rn() - 0.5) * 7; d[i] = d[i] * gain[0] + n; d[i + 1] = d[i + 1] * gain[1] + n; d[i + 2] = d[i + 2] * gain[2] + n; } lx.putImageData(im, 0, 0);
  const poly = (P) => { x.moveTo(P[0][0], P[0][1]); for (const p of P.slice(1)) x.lineTo(p[0], p[1]); x.closePath(); };
  x.save(); x.beginPath(); poly(R.bp); if (R.cov) poly(R.cov); x.clip('nonzero'); x.filter = `blur(${o.blur ?? 0.4}px)`; x.drawImage(L, 0, 0); x.restore();
  SW = { L, lamp: R.lamp, lampR: R.lampR, lamba: st.lamba || 'sonuk' }; lampGlow(); return R; }
function lampGlow(a = 0.55) { const [cx, cy] = SW.lamp, rr = Math.max(60, SW.lampR * 8); if (SW.lamba === 'amber') glow(cx, cy, rr, 'rgba(255,179,71,A)', a); if (SW.lamba === 'kirmizi') glow(cx, cy, rr, 'rgba(255,58,34,A)', a); }
// karartmadan sonra lambayı yeniden yak
function relight() { if (!SW) return; const [cx, cy] = SW.lamp; x.save(); x.beginPath(); x.arc(cx, cy, SW.lampR * 1.45, 0, 7); x.clip(); x.drawImage(SW.L, 0, 0); x.restore(); lampGlow(0.6); }


// =====================================================================================================
// KLS pozu: plaka, kapak, kol, lamba, İFŞA şeridi, ÖZGÜR BÖLGE sayacı
// =====================================================================================================
function plateKLS(l2, l3, o = {}) { x.save(); x.beginPath(); x.moveTo(752, 36); x.lineTo(1153, 35); x.lineTo(1150, 242); x.lineTo(757, 240); x.closePath(); x.clip();
  const g = x.createLinearGradient(752, 36, 1150, 242); g.addColorStop(0, 'rgb(188,177,143)'); g.addColorStop(0.45, 'rgb(207,195,159)'); g.addColorStop(1, 'rgb(211,199,162)'); x.fillStyle = g; x.fillRect(740, 30, 420, 220); x.restore(); noise(752, 36, 400, 206, 7, 11);
  T('SON ŞALTER', 951, 86, { f: 'Courier Prime', w: 700, px: 50, c: '#2a2620', a: 'center', ls: 4 }); T(l2, 951, 140, { f: 'Courier Prime', w: 700, px: o.l2px || 40, c: o.l2c || '#2a2620', a: 'center', ls: 2 });
  l3.forEach((s, i) => T(s, 951, (l3.length > 1 ? 188 : 200) + i * 34, { f: 'Libre Franklin', w: 600, px: 28, c: '#4a4438', a: 'center' })); }
// KİLİTLİ bandı: kapağın önünden geçen sarı-siyah kayış, ortada siyah etiket
function band() { const p = hz(260, 46, 20); x.save(); x.translate(908, 578); x.rotate(-0.035); x.shadowColor = 'rgba(0,0,0,0.55)'; x.shadowBlur = 10; x.shadowOffsetY = 5; x.drawImage(p, -128, -23); x.shadowColor = 'transparent';
  x.fillStyle = 'rgba(0,0,0,0.18)'; x.fillRect(-128, 14, 256, 9); x.fillStyle = '#121110'; x.fillRect(-62, -19, 124, 38); x.strokeStyle = '#E0B021'; x.lineWidth = 2; x.strokeRect(-58, -15, 116, 30);
  x.font = '700 22px "Courier Prime"'; x.letterSpacing = '2px'; x.fillStyle = '#F2D46A'; x.textAlign = 'center'; x.fillText('KİLİTLİ', 0, 8); x.restore(); }
// kurşun mühür: tel kapağın sol alt köşesinden panele, altında asılı disk
function seal(cut = false) { x.save(); x.strokeStyle = '#b9bcbc'; x.lineWidth = 2; x.lineCap = 'round'; x.beginPath(); x.moveTo(826, 678); x.bezierCurveTo(818, 700, 828, 716, 842, 722); if (!cut) { x.moveTo(842, 722); x.bezierCurveTo(856, 716, 862, 700, 850, 684); } x.stroke();
  if (cut) { x.beginPath(); x.moveTo(850, 684); x.lineTo(858, 700); x.stroke(); }
  const cx = cut ? 846 : 842, cy = cut ? 792 : 738; if (cut) { x.beginPath(); x.moveTo(842, 722); x.bezierCurveTo(836, 750, 850, 770, cx, cy - 13); x.stroke(); }
  x.shadowColor = 'rgba(0,0,0,0.6)'; x.shadowBlur = 6; x.shadowOffsetY = 3; const g = x.createRadialGradient(cx - 4, cy - 5, 2, cx, cy, 15); g.addColorStop(0, '#cfd2d2'); g.addColorStop(0.6, '#8d9192'); g.addColorStop(1, '#5d6162'); x.fillStyle = g; x.beginPath(); x.arc(cx, cy, 14, 0, 7); x.fill(); x.shadowColor = 'transparent';
  x.strokeStyle = 'rgba(40,42,44,0.7)'; x.lineWidth = 1.5; x.beginPath(); x.arc(cx, cy, 9, 0, 7); x.stroke(); x.font = '700 10px "Courier Prime"'; x.fillStyle = 'rgba(40,42,44,0.85)'; x.textAlign = 'center'; x.fillText('07', cx, cy + 4); x.restore(); }
// düşmüş bant: sağ uçtan sarkan kayış
function bandFallen() { const p = hz(300, 40, 18); x.save(); x.translate(1012, 560); x.rotate(1.92); x.shadowColor = 'rgba(0,0,0,0.55)'; x.shadowBlur = 10; x.shadowOffsetY = 5; x.drawImage(p, 0, -20); x.restore();
  x.save(); x.translate(1012, 560); x.rotate(1.92); x.fillStyle = '#121110'; x.fillRect(120, -17, 104, 34); x.font = '700 19px "Courier Prime"'; x.letterSpacing = '2px'; x.fillStyle = '#F2D46A'; x.textAlign = 'center'; x.fillText('KİLİTLİ', 172, 7); x.restore();
  x.save(); x.fillStyle = '#2a2a28'; x.fillRect(1006, 548, 16, 22); x.restore(); }
// lamba (807,408): off | amber | red
function lampKLS(st) { const cx = 807, cy = 408; x.save(); const col = st === 'amber' ? ['#fff1c8', '#ffb347', '#a35a10'] : st === 'red' ? ['#ffd0c4', '#ff3a22', '#8a1408'] : ['#9a9a92', '#6a6a64', '#3a3a36'];
  const g = x.createRadialGradient(cx - 4, cy - 5, 1, cx, cy, 16); g.addColorStop(0, col[0]); g.addColorStop(0.55, col[1]); g.addColorStop(1, col[2]); x.fillStyle = g; x.beginPath(); x.arc(cx, cy, 15, 0, 7); x.fill(); x.restore();
  if (st === 'amber') glow(cx, cy, 120, 'rgba(255,179,71,A)', 0.6); if (st === 'red') glow(cx, cy, 120, 'rgba(255,58,34,A)', 0.6); }
// kol inik: yukarıdaki tutamak silinir, kol yuvanın dibine iner
function leverDownKLS() { const pc = med(860, 700, 12, 10), sc = med(912, 740, 20, 30); x.save(); x.fillStyle = rgb(pc); x.fillRect(872, 686, 60, 13); x.fillStyle = rgb(sc); x.fillRect(905, 699, 37, 10); x.restore();
  x.save(); const g = x.createLinearGradient(910, 0, 938, 0); g.addColorStop(0, '#4a4f50'); g.addColorStop(0.5, '#9aa0a0'); g.addColorStop(1, '#3a3e3f'); x.fillStyle = g; x.fillRect(913, 700, 22, 74);
  x.shadowColor = 'rgba(0,0,0,0.6)'; x.shadowBlur = 8; x.shadowOffsetY = 4; const g2 = x.createLinearGradient(0, 768, 0, 792); g2.addColorStop(0, '#e6e4dc'); g2.addColorStop(1, '#9d9b94'); x.fillStyle = g2; x.fillRect(872, 768, 104, 22); x.shadowColor = 'transparent';
  x.fillStyle = '#2a2622'; x.fillRect(872, 788, 104, 3); x.restore(); }
// kapak kalkık (emir pozu): kapak menteşeden yukarı devrilmiş, altında kol yuvası
function coverUpKLS() { const pc = med(1030, 560, 14, 60); x.save(); x.fillStyle = rgb(pc, 0.92); x.fillRect(800, 502, 220, 186); const g = x.createLinearGradient(0, 502, 0, 690); g.addColorStop(0, 'rgba(0,0,0,0.35)'); g.addColorStop(1, 'rgba(0,0,0,0.05)'); x.fillStyle = g; x.fillRect(800, 502, 220, 186);
  x.fillStyle = '#1d2a1f'; x.fillRect(902, 520, 42, 270); x.fillStyle = '#4c6a50'; x.fillRect(896, 520, 6, 270); x.fillRect(944, 520, 6, 270); x.fillStyle = '#d8d4c6'; x.fillRect(800, 556, 18, 22); x.font = '700 16px "Courier Prime"'; x.fillStyle = '#2a2620'; x.textAlign = 'center'; x.fillText('I', 809, 573);
  x.beginPath(); x.moveTo(806, 488); x.lineTo(1014, 488); x.lineTo(1030, 418); x.lineTo(792, 418); x.closePath(); const g3 = x.createLinearGradient(0, 418, 0, 488); g3.addColorStop(0, '#4a110c'); g3.addColorStop(1, '#6e1a12'); x.fillStyle = g3; x.fill();
  x.strokeStyle = '#a3241b'; x.lineWidth = 6; x.beginPath(); x.moveTo(792, 418); x.lineTo(1030, 418); x.stroke(); x.strokeStyle = '#151312'; x.lineWidth = 3; x.strokeRect(826, 432, 168, 44); x.fillStyle = '#2a2a28'; x.fillRect(846, 486, 128, 8); x.restore(); }
// ÖZGÜR BÖLGE sayacı (sol alt): iki hane
function counterKLS(d0, d1) { const cells = [[146, 1016, 29, 64], [177, 1016, 31, 64]]; [d0, d1].forEach((d, i) => { const [X, Y, w, h] = cells[i]; x.save(); x.translate(X, Y); x.transform(1, 0.03, -0.12, 1, 0, 0);
    const g = x.createLinearGradient(0, 0, 0, h); g.addColorStop(0, '#5f5047'); g.addColorStop(0.5, '#54463e'); g.addColorStop(1, '#4b3e37'); x.fillStyle = g; x.fillRect(2, 2, w - 3, h - 2); x.fillStyle = 'rgba(0,0,0,0.35)'; x.fillRect(2, 33, w - 3, 2);
    x.font = '700 50px "Libre Franklin"'; x.fillStyle = '#cbc7bf'; x.textAlign = 'center'; x.fillText(d, w / 2 + 1, 54); x.restore(); }); }
// İFŞA şeridi (sol): n yanık lamba, sayaç penceresi, yuvada geri sayım
function ifsaKLS(n, slot) { const L = [[52, 635], [112, 637], [167, 641], [227, 646], [287, 651], [349, 657]]; const pc = med(140, 600, 10, 10);
  for (let i = 2; i < n; i++) { const [cx, cy] = L[i]; x.save(); x.fillStyle = rgb(pc); x.fillRect(cx - 27, cy - 26, 54, 50); x.fillStyle = 'rgba(0,0,0,0.5)'; x.beginPath(); x.arc(cx, cy + 2, 24, 0, 7); x.fill();
    const g = x.createRadialGradient(cx - 6, cy - 7, 2, cx, cy, 22); g.addColorStop(0, '#ffb3a6'); g.addColorStop(0.5, '#ff2a14'); g.addColorStop(1, '#8a1008'); x.fillStyle = g; x.beginPath(); x.arc(cx, cy, 20, 0, 7); x.fill();
    x.fillStyle = '#6b4a2a'; x.beginPath(); x.moveTo(cx - 34, cy - 30); x.lineTo(cx + 18, cy - 22); x.lineTo(cx + 20, cy - 15); x.lineTo(cx - 32, cy - 22); x.closePath(); x.fill(); x.restore(); glow(cx, cy, 60, 'rgba(255,42,20,A)', 0.45); }
  x.save(); x.fillStyle = '#1b1a18'; x.fillRect(240, 527, 100, 40); x.restore(); T(`${n}/6`, 290, 559, { f: 'Courier Prime', w: 700, px: 32, c: '#ece6d6', a: 'center', ls: 1 });
  if (slot) { x.save(); x.fillStyle = '#120b09'; x.beginPath(); x.moveTo(84, 708); x.lineTo(380, 716); x.lineTo(378, 778); x.lineTo(82, 770); x.closePath(); x.fill(); x.restore();
    T(slot[0], 100, 736, { f: 'VT323', px: 26, c: '#ff6a4a', sh: 'rgba(255,60,30,0.9)', shb: 8, ls: 1 }); T(slot[1], 100, 766, { f: 'VT323', px: 34, c: '#ff4a2a', sh: 'rgba(255,60,30,0.95)', shb: 10, ls: 1 }); } }

// =====================================================================================================
// K1 pozu (masa): plaka, şalter, mantar pano, sayaçlar, İFŞA, CRT, yörünge çizelgesi
// =====================================================================================================
function plateK1(l2, l3) { x.save(); x.beginPath(); x.rect(1418, 52, 176, 88); x.clip(); const g = x.createLinearGradient(0, 52, 0, 140); g.addColorStop(0, 'rgb(205,197,170)'); g.addColorStop(1, 'rgb(214,206,178)'); x.fillStyle = g; x.fillRect(1416, 50, 180, 92); x.restore(); noise(1418, 52, 176, 88, 6, 5);
  T('SON ŞALTER', 1506, 74, { f: 'Courier Prime', w: 700, px: 20, c: '#2a2620', a: 'center', ls: 2 }); T(l2, 1506, 98, { f: 'Courier Prime', w: 700, px: 15, c: '#2a2620', a: 'center', ls: 0.5 }); l3.forEach((s, i) => T(s, 1506, 120 + i * 17, { f: 'Libre Franklin', w: 600, px: 15, c: '#4a4438', a: 'center' })); }
function smallPlateK1(a, b) { x.save(); x.fillStyle = 'rgb(206,198,172)'; x.fillRect(1442, 425, 136, 34); x.restore(); T(a, 1510, 439, { f: 'Courier Prime', w: 700, px: 14, c: '#2a2620', a: 'center', ls: 1 }); T(b, 1510, 455, { f: 'Courier Prime', w: 700, px: 14, c: '#2a2620', a: 'center', ls: 1 }); }
function leverDownK1() { const pc = med(1508, 340, 10, 12); x.save(); x.fillStyle = rgb(pc); x.fillRect(1522, 318, 36, 9); x.fillStyle = '#7d8382'; x.fillRect(1534, 326, 11, 36); x.shadowColor = 'rgba(0,0,0,0.6)'; x.shadowBlur = 5; x.shadowOffsetY = 2; x.fillStyle = '#dad7ce'; x.fillRect(1517, 358, 46, 11); x.restore(); }
function lampK1(col) { const cx = 1447, cy = 212; x.save(); const g = x.createRadialGradient(cx - 2, cy - 3, 1, cx, cy, 9); g.addColorStop(0, '#ffd0c4'); g.addColorStop(0.5, col); g.addColorStop(1, '#6a0e06'); x.fillStyle = g; x.beginPath(); x.arc(cx, cy, 8.5, 0, 7); x.fill(); x.restore(); glow(cx, cy, 70, 'rgba(255,58,34,A)', 0.55); }
function corkK1() { x.save(); x.fillStyle = '#1b1a18'; x.fillRect(462, 163, 86, 31); x.restore(); T('12', 488, 192, { f: 'Courier Prime', w: 700, px: 30, c: '#ece6d6', a: 'center' }); T('/12', 530, 190, { f: 'Courier Prime', w: 700, px: 16, c: '#ece6d6', a: 'center' });
  const cards = [[180, 233], [425, 233], [548, 233], [180, 316], [303, 316], [425, 316], [548, 316], [180, 400], [303, 400], [425, 400], [548, 400]];
  for (const [r, cy] of cards) { const cx = r - 20; x.save(); x.translate(cx, cy); x.rotate(-0.18); x.strokeStyle = 'rgba(38,64,122,0.85)'; x.lineWidth = 2.2; x.beginPath(); x.arc(0, 0, 13, 0, 7); x.stroke(); x.lineWidth = 2.6; x.beginPath(); x.moveTo(-6, 0); x.lineTo(-1, 5); x.lineTo(7, -5); x.stroke(); x.restore(); } }
function digitsK1(cells, ds) { cells.forEach(([X, Y, w, h], i) => { x.save(); const g = x.createLinearGradient(0, Y, 0, Y + h); g.addColorStop(0, '#a49a8a'); g.addColorStop(0.5, '#8c8273'); g.addColorStop(1, '#6f665a'); x.fillStyle = g; x.fillRect(X, Y, w, h); x.fillStyle = 'rgba(0,0,0,0.35)'; x.fillRect(X, Y + h / 2, w, 1.5);
  x.font = '700 27px "Libre Franklin"'; x.fillStyle = '#f2eee4'; x.textAlign = 'center'; x.shadowColor = 'rgba(0,0,0,0.5)'; x.shadowBlur = 3; x.fillText(ds[i], X + w / 2, Y + h - 5); x.restore(); }); }
function ifsaK1(n, slot) { const L = [1005, 1043, 1083, 1122, 1161, 1200]; const pc = med(1100, 395, 8, 8); for (let i = 2; i < n; i++) { const cx = L[i], cy = 372; x.save(); x.fillStyle = rgb(pc); x.fillRect(cx - 15, cy - 15, 30, 28);
    const g = x.createRadialGradient(cx - 3, cy - 4, 1, cx, cy, 13); g.addColorStop(0, '#ffb3a6'); g.addColorStop(0.5, '#ff2a14'); g.addColorStop(1, '#8a1008'); x.fillStyle = g; x.beginPath(); x.arc(cx, cy, 12, 0, 7); x.fill(); x.fillStyle = '#5a3a20'; x.fillRect(cx - 13, cy - 20, 26, 4); x.restore(); glow(cx, cy, 40, 'rgba(255,42,20,A)', 0.4); }
  x.save(); x.fillStyle = '#1b1a18'; x.fillRect(1148, 291, 70, 24); x.restore(); T(`${n}/6`, 1183, 310, { f: 'Courier Prime', w: 700, px: 20, c: '#ece6d6', a: 'center' });
  if (slot) { x.save(); x.fillStyle = '#120b09'; x.fillRect(1003, 422, 199, 31); x.restore(); T(slot, 1102, 444, { f: 'VT323', px: 22, c: '#ff5a3a', sh: 'rgba(255,60,30,0.9)', shb: 7, a: 'center', ls: 1 }); } }
function crtK1(lines) { x.save(); x.beginPath(); x.moveTo(1712, 396); x.lineTo(1920, 408); x.lineTo(1920, 584); x.lineTo(1709, 566); x.closePath(); x.clip();
  x.fillStyle = '#06140c'; x.fillRect(1700, 390, 220, 200); let s = 17; const rn = () => ((s = (s * 9301 + 49297) % 233280) / 233280);
  for (let i = 0; i < 2600; i++) { const a = rn(); x.fillStyle = `rgba(${120 + a * 80},${200 + a * 55},${150 + a * 60},${0.05 + rn() * 0.22})`; x.fillRect(1700 + rn() * 220, 390 + rn() * 200, 1 + rn() * 3, 1); }
  for (const [y0, hh] of [[452, 6], [520, 3], [548, 9]]) { x.fillStyle = 'rgba(160,255,190,0.08)'; x.fillRect(1700, y0, 220, hh); }
  x.translate(1730, 430); x.rotate(0.055); lines.forEach(([t, px, c, y0, sh]) => T(t, 0, y0 - 430, { f: 'Courier Prime', w: 700, px, c, sh: sh || 'rgba(120,255,170,0.75)', shb: 8, ls: 1 }));
  x.restore(); glow(1815, 480, 220, 'rgba(90,255,150,A)', 0.16); }
function orbitChart() { const X = 1334, Y = 676, w = 214, h = 150; x.save(); x.translate(X + w / 2, Y + h / 2); x.rotate(-0.045); x.translate(-w / 2, -h / 2);
  x.shadowColor = 'rgba(0,0,0,0.55)'; x.shadowBlur = 12; x.shadowOffsetY = 5; x.fillStyle = '#e7e0cb'; x.fillRect(0, 0, w, h); x.shadowColor = 'transparent'; x.strokeStyle = 'rgba(60,54,44,0.4)'; x.lineWidth = 1; x.strokeRect(6, 6, w - 12, h - 12);
  x.fillStyle = 'rgba(38,64,122,0.08)'; for (let i = 10; i < w - 10; i += 12) x.fillRect(i, 8, 1, h - 16);
  const mx = 62, my = 96; x.save(); x.beginPath(); x.arc(mx, my, 26, 0, 7); x.clip(); x.fillStyle = '#d9cdb3'; x.fillRect(mx - 30, my - 30, 60, 60); x.strokeStyle = 'rgba(60,54,44,0.55)'; x.lineWidth = 1; for (let i = -40; i < 40; i += 5) { x.beginPath(); x.moveTo(mx + i, my - 30); x.lineTo(mx + i + 30, my + 30); x.stroke(); } x.restore();
  x.strokeStyle = '#2b2722'; x.lineWidth = 1.6; x.beginPath(); x.arc(mx, my, 26, 0, 7); x.stroke(); x.setLineDash([5, 4]); x.beginPath(); x.ellipse(mx, my, 50, 34, -0.2, 0, 7); x.stroke(); x.setLineDash([]);
  const ph = [mx - 44, my - 20]; x.fillStyle = '#2b2722'; x.beginPath(); x.arc(ph[0], ph[1], 5, 0, 7); x.fill(); x.strokeStyle = '#26407a'; x.lineWidth = 2; x.strokeRect(ph[0] + 7, ph[1] - 7, 10, 10);
  T('MARS', 18, 28, { f: 'Courier Prime', w: 700, px: 18, c: '#2b2722', ls: 2 }); T('Phobos · istasyon', 98, 28, { f: 'Kalam', px: 15, c: '#26407a' }); T('3 kanat', 128, 72, { f: 'Courier Prime', w: 700, px: 15, c: '#2b2722' });
  ['1', '2', '3'].forEach((n, i) => { const bx = 128 + i * 26, by = 84; x.strokeStyle = '#2b2722'; x.lineWidth = 1.5; x.strokeRect(bx, by, 20, 20); T(n, bx + 10, by + 15, { f: 'Courier Prime', w: 700, px: 15, c: '#2b2722', a: 'center' }); }); T('ışık 14 dk', 128, 132, { f: 'Kalam', px: 15, c: '#5a5348' });
  x.restore(); x.save(); x.shadowColor = 'rgba(0,0,0,0.6)'; x.shadowBlur = 5; x.shadowOffsetY = 3; x.fillStyle = '#b8241a'; x.beginPath(); x.arc(X + w / 2 + 2, Y + 10, 6, 0, 7); x.fill(); x.restore(); }
function darken(a) { x.save(); x.fillStyle = `rgba(6,7,9,${a})`; x.fillRect(0, 0, W, 1021); x.restore(); const v = x.createRadialGradient(W / 2, H / 2, 300, W / 2, H / 2, 1150); v.addColorStop(0, 'rgba(0,0,0,0)'); v.addColorStop(1, 'rgba(0,0,0,0.45)'); x.fillStyle = v; x.fillRect(0, 0, W, 1021); }

// =====================================================================================================
// emir kâğıdı: BAĞLANTI EMRİ (öneri)
// =====================================================================================================
function order() { x.fillStyle = 'rgba(8,8,6,0.6)'; x.fillRect(0, 0, W, 1021); relight();
  const CX = 96, CY = 96, CW = 660, CH = 820; x.save(); x.translate(CX + CW / 2, CY + CH / 2); x.rotate(-0.012); x.translate(-CW / 2, -CH / 2);
  x.shadowColor = 'rgba(0,0,0,0.6)'; x.shadowBlur = 30; x.shadowOffsetY = 12; x.fillStyle = '#eee6d0'; x.fillRect(0, 0, CW, CH); x.shadowColor = 'transparent'; x.strokeStyle = 'rgba(70,62,48,0.35)'; x.lineWidth = 1; x.strokeRect(14, 14, CW - 28, CH - 28);
  T('KYGA · EMİR', 34, 50, { f: 'Courier Prime', w: 700, px: 15, c: '#6e665a', ls: 2 }); T('V.046 · son şalter', CW - 34, 50, { f: 'Courier Prime', w: 700, px: 15, c: '#6e665a', a: 'right', ls: 1 }); x.fillStyle = '#2b2722'; x.fillRect(34, 62, CW - 68, 2);
  T('BAĞLANTI EMRİ', 34, 122, { f: 'Courier Prime', w: 700, px: 44, c: '#22201c', ls: 3 }); T('Son şalter hattı açar. Hat açılınca son YZ uyanır.', 34, 164, { px: 21, w: 600, c: '#3a352c' });
  const row = (lab, val, y, o = {}) => { T(lab, 34, y, { f: 'Courier Prime', w: 700, px: 15, c: '#6e665a', ls: 2 }); const lines = Array.isArray(val) ? val : [val]; lines.forEach((v, i) => T(v, 196, y + i * 27, { px: 20, w: o.b && i === 0 ? 700 : 500, c: o.c || '#2b2722' })); x.fillStyle = 'rgba(70,62,48,0.25)'; x.fillRect(34, y + 14 + (lines.length - 1) * 27, CW - 68, 1); return y + 50 + (lines.length - 1) * 27; };
  let y = 222; y = row('GERİ ALINMAZ', ['Hat bir kez açılır, bir daha kapanmaz.', 'Şalter inik kalır.'], y, { b: true });
  y = row('İÇERİDE', ['9 kişi · 2 yaralı', 'Agnes, Walter, Quinn ve 6 kişi'], y); y = row('KURTARILAN', ['12/12 bölge özgür', '36/36 sektör geri alındı'], y);
  y = row('SAAT', ['Final sürerken İFŞA her vardiya +1', '“AĞA BAĞLANMA” çiğnenir'], y); y = row('BASKIN', ['Üç kanat, sırayla · savunma yok', 'Telsiz ve ozalit paftayla, her zamanki gibi'], y);
  T('Hat onu uyandırır, bizi oraya taşımaz:', 34, y + 12, { f: 'Kalam', px: 21, c: '#26407a' }); T('ekip ikmal kapsülüyle çıkar, emir yine telsizden gider.', 34, y + 40, { f: 'Kalam', px: 21, c: '#26407a' });
  x.save(); x.setLineDash([8, 6]); x.strokeStyle = 'rgba(60,54,44,0.55)'; x.lineWidth = 2; x.strokeRect(CW - 250, CH - 128, 214, 92); x.restore(); T('DAMGA YERİ', CW - 143, CH - 76, { f: 'Courier Prime', w: 700, px: 15, c: 'rgba(110,102,90,0.8)', a: 'center', ls: 2 });
  T('nöbetçi: ____________', 34, CH - 60, { f: 'Courier Prime', w: 400, px: 17, c: '#5a5348' });
  x.restore();
  const stamp = (X, Y, label, sub, col, ink) => { x.save(); x.shadowColor = 'rgba(0,0,0,0.5)'; x.shadowBlur = 14; x.shadowOffsetY = 6; x.fillStyle = col; x.fillRect(X, Y, 320, 96); x.restore(); x.strokeStyle = 'rgba(255,255,255,0.35)'; x.lineWidth = 2; x.strokeRect(X + 6, Y + 6, 308, 84);
    T(label, X + 160, Y + 50, { f: 'Courier Prime', w: 700, px: 32, c: ink, a: 'center', ls: 3 }); T(sub, X + 160, Y + 77, { px: 17, w: 600, c: ink, a: 'center' }); };
  stamp(1240, 300, 'DAMGALA', 'emre bas · hat açılır', '#2b2722', '#EDE6D6'); T('sağ tık / ESC: kâğıdı bırak', 1400, 440, { px: 18, c: '#CFC4AC', a: 'center' }); T('kol inik kalır; damgasız emir gitmez', 1400, 470, { px: 18, c: '#CFC4AC', a: 'center' }); }


// =====================================================================================================
// EK 3 · son hâl: plaka iki satır (SON ŞALTER + oyundaki durum satırı), üzerine gelme etiketi, BAĞLANTI EMRİ (Ek 3 metni), damga anı
// =====================================================================================================
const wrapT = (s, maxW, o) => { const out = []; let cur = ''; for (const w of s.split(' ')) { const t = cur ? cur + ' ' + w : w; if (meas(t, o) > maxW && cur) { out.push(cur); cur = w; } else cur = t; } if (cur) out.push(cur); return out; };
function plate2(l2, o = {}) { x.save(); x.beginPath(); x.moveTo(752, 36); x.lineTo(1153, 35); x.lineTo(1150, 242); x.lineTo(757, 240); x.closePath(); x.clip();
  const g = x.createLinearGradient(752, 36, 1150, 242); g.addColorStop(0, 'rgb(188,177,143)'); g.addColorStop(0.45, 'rgb(207,195,159)'); g.addColorStop(1, 'rgb(211,199,162)'); x.fillStyle = g; x.fillRect(740, 30, 420, 220); x.restore(); noise(752, 36, 400, 206, 7, 11);
  T('SON ŞALTER', 951, 112, { f: 'Courier Prime', w: 700, px: 52, c: '#2a2620', a: 'center', ls: 4 }); x.fillStyle = 'rgba(42,38,32,0.35)'; x.fillRect(800, 138, 302, 2);
  let px = 40; const fo = { f: 'Courier Prime', w: 700, ls: 1 }; while (px > 26 && meas(l2, { ...fo, px }) > 366) px -= 1;
  T(l2, 951, 194, { ...fo, px, c: o.red ? '#9a1e14' : '#2a2620', a: 'center' });
  if (o.lock) { const lx = 1112, ly = 70; x.save(); x.strokeStyle = '#4a4438'; x.lineWidth = 3; x.beginPath(); x.arc(lx, ly - 6, 7, Math.PI, 0); x.stroke(); x.fillStyle = '#4a4438'; x.fillRect(lx - 10, ly - 6, 20, 15); x.restore(); } }
// üzerine gelme etiketi: plakanın solunda boş duvarda kâğıt etiket (cihaz örtmez); şaltere bakan çentik
function hoverTag(s, o = {}) { const X = o.x ?? 414, Y = o.y ?? 96, Wd = o.w ?? 318, fo = { f: 'Libre Franklin', w: 600, px: 21 }; const L = wrapT(s, Wd - 40, fo); const Hh = 30 + L.length * 28;
  x.save(); x.translate(X, Y); x.rotate(o.rot ?? -0.014); x.shadowColor = 'rgba(0,0,0,0.55)'; x.shadowBlur = 14; x.shadowOffsetY = 5; x.fillStyle = '#ebe3cc'; x.beginPath(); x.moveTo(0, 0); x.lineTo(Wd, 0); x.lineTo(Wd, Hh * 0.38); x.lineTo(Wd + 16, Hh * 0.5); x.lineTo(Wd, Hh * 0.62); x.lineTo(Wd, Hh); x.lineTo(0, Hh); x.closePath(); x.fill(); x.shadowColor = 'transparent';
  x.fillStyle = 'rgba(214,196,140,0.75)'; x.fillRect(Wd / 2 - 40, -9, 80, 20); x.strokeStyle = 'rgba(70,62,48,0.3)'; x.lineWidth = 1; x.strokeRect(8, 8, Wd - 16, Hh - 16);
  L.forEach((t, i) => T(t, 20, 38 + i * 28, { ...fo, c: '#2b2722' })); x.restore(); }
function cursorAt(cx, cy) { x.save(); x.translate(cx, cy); x.shadowColor = 'rgba(0,0,0,0.6)'; x.shadowBlur = 6; x.shadowOffsetY = 2; x.beginPath(); x.moveTo(0, 0); x.lineTo(0, 30); x.lineTo(8, 23); x.lineTo(14, 36); x.lineTo(19, 34); x.lineTo(13, 21); x.lineTo(23, 21); x.closePath(); x.fillStyle = '#f4f0e6'; x.fill(); x.shadowColor = 'transparent'; x.strokeStyle = '#1b1a18'; x.lineWidth = 2; x.stroke(); x.restore(); }
// tık yalnız titretir: kutunun iki yanında kısa titreme çizgileri
function shake(xl, xr, yc) { x.save(); x.strokeStyle = 'rgba(236,230,214,0.85)'; x.lineWidth = 3; x.lineCap = 'round'; for (const [sx, X0] of [[-1, xl], [1, xr]]) for (let i = 0; i < 3; i++) { const r = 16 + i * 11; x.beginPath(); x.arc(X0, yc, r, sx < 0 ? Math.PI - 0.5 : -0.5, sx < 0 ? Math.PI + 0.5 : 0.5); x.stroke(); } x.restore(); }
// BAĞLANTI EMRİ: emir belgesinin düzeni (manila dosyasız), Ek 3 metni; stamped = BAĞLANDI damgası
const ICERIDE = 'Agnes, Walter, Quinn, Ida, Owen, Bram, Mara, Teo, Lena';
function orderPaper(stamped = false) { x.fillStyle = 'rgba(8,8,6,0.6)'; x.fillRect(0, 0, W, 1021); relight();
  const CX = 96, CY = 80, CW = 680, CH = 800; x.save(); x.translate(CX + CW / 2, CY + CH / 2); x.rotate(-0.012); x.translate(-CW / 2, -CH / 2);
  x.shadowColor = 'rgba(0,0,0,0.6)'; x.shadowBlur = 30; x.shadowOffsetY = 12; x.fillStyle = '#eee6d0'; x.fillRect(0, 0, CW, CH); x.shadowColor = 'transparent'; x.strokeStyle = 'rgba(70,62,48,0.35)'; x.lineWidth = 1; x.strokeRect(14, 14, CW - 28, CH - 28);
  T('KYGA · SIĞINAK 07', 34, 50, { f: 'Courier Prime', w: 700, px: 15, c: '#6e665a', ls: 2 }); T('EMİR NO. V.046-S', CW - 34, 50, { f: 'Courier Prime', w: 700, px: 15, c: '#6e665a', a: 'right', ls: 1 }); x.fillStyle = '#2b2722'; x.fillRect(34, 62, CW - 68, 2);
  T('BAĞLANTI EMRİ', 34, 124, { f: 'Courier Prime', w: 700, px: 46, c: '#22201c', ls: 3 });
  // SON damgası (künyede)
  x.save(); x.translate(CW - 112, 104); x.rotate(-0.09); x.globalAlpha = 0.82; x.strokeStyle = '#2b2722'; x.lineWidth = 4; x.strokeRect(-52, -28, 104, 56); x.lineWidth = 1.5; x.strokeRect(-46, -22, 92, 44); x.restore(); T('SON', CW - 112, 117, { f: 'Courier Prime', w: 700, px: 32, c: 'rgba(43,39,34,0.85)', a: 'center', ls: 4 });
  const row = (lab, val, y) => { T(lab, 34, y, { f: 'Courier Prime', w: 700, px: 15, c: '#6e665a', ls: 2 }); T(val, 130, y, { px: 20, w: 600, c: '#2b2722' }); x.fillStyle = 'rgba(70,62,48,0.25)'; x.fillRect(34, y + 12, CW - 68, 1); };
  row('KİME', 'Sığınak 07 kadrosu', 172); row('KONU', 'Son şalter · kesilen son hattın açılması', 210);
  const par = (s, y, o = {}) => { const fo = { px: 20, w: o.w || 500 }; const L = wrapT(s, CW - 68, fo); L.forEach((t, i) => T(t, 34, y + i * 28, { ...fo, c: o.c || '#2b2722' })); return y + L.length * 28 + 16; };
  let y = 262; y = par('Kurtarılan: 12 bölge, 36 sektör. Şalter, YZ’lerin kesilen son hattını yeniden açar; hattın öbür ucundaki son YZ uyanır.', y);
  y = par(`İçeridekiler (9): ${ICERIDE}.`, y); y = par('Hat açıkken sığınak ağa bağlı kalır: her vardiya İFŞA 1 artar. Baskın yine telsiz ve ozalit paftayla oynanır.', y);
  y = par('Damgalamadan vazgeç: Esc ya da sağ tık.', y, { c: '#5a5348' });
  T('Bu karar geri alınmaz.', 34, y + 14, { px: 24, w: 700, c: '#22201c' });
  T('SIĞINAK 07 · KOMUTA', 34, CH - 92, { f: 'Courier Prime', w: 700, px: 17, c: '#2b2722', ls: 1 }); T('Vardiya 046 · analog hat', 34, CH - 66, { f: 'Courier Prime', w: 400, px: 17, c: '#4a4438' });
  const BX = CW - 262, BY = CH - 150; x.save(); x.setLineDash([8, 6]); x.strokeStyle = 'rgba(60,54,44,0.55)'; x.lineWidth = 2; x.strokeRect(BX, BY, 228, 104); x.restore();
  if (!stamped) T('DAMGA YERİ', BX + 114, BY + 58, { f: 'Courier Prime', w: 700, px: 15, c: 'rgba(110,102,90,0.8)', a: 'center', ls: 2 });
  else { x.save(); x.translate(BX + 112, BY + 52); x.rotate(-0.07); x.globalAlpha = 0.86; x.strokeStyle = '#1f2a44'; x.lineWidth = 5; x.strokeRect(-122, -40, 244, 80); x.lineWidth = 2; x.strokeRect(-114, -32, 228, 64); x.restore();
    T('BAĞLANDI', BX + 112, BY + 66, { f: 'Courier Prime', w: 700, px: 36, c: 'rgba(31,42,68,0.88)', a: 'center', ls: 4 }); noise(CX + BX - 20, CY + BY - 10, 270, 130, 18, 9); }
  x.restore();
  if (!stamped) { const X = 1180, Y = 300; x.save(); x.shadowColor = 'rgba(0,0,0,0.5)'; x.shadowBlur = 14; x.shadowOffsetY = 6; x.fillStyle = '#2b2722'; x.fillRect(X, Y, 320, 96); x.restore(); x.strokeStyle = 'rgba(255,255,255,0.35)'; x.lineWidth = 2; x.strokeRect(X + 6, Y + 6, 308, 84);
    T('DAMGALA', X + 160, Y + 60, { f: 'Courier Prime', w: 700, px: 34, c: '#EDE6D6', a: 'center', ls: 3 });
    // yalnız fare: küçük fare simgesi (Enter ipucu yok)
    const mx = X + 286, my = Y + 30; x.save(); x.strokeStyle = '#EDE6D6'; x.lineWidth = 2; x.beginPath(); x.roundRect(mx - 9, my - 13, 18, 26, 9); x.stroke(); x.beginPath(); x.moveTo(mx, my - 13); x.lineTo(mx, my - 3); x.stroke(); x.fillStyle = '#EDE6D6'; x.fillRect(mx - 8, my - 12, 8, 9); x.restore();
    cursorAt(X + 230, Y + 70); } }
// damga anı: ışıklar bir an söner (lamba ve teleks dışında karanlık)
function lightsOut(a = 0.86) { x.save(); x.fillStyle = `rgba(3,3,4,${a})`; x.fillRect(0, 0, W, 1021); x.restore(); relight(); }
// raptiyeli yörünge çizelgesi (Ek 3: Mars yörüngesi · Yörünge istasyonu; kanat kutuları ilerlemeyi gösterir)
function orbitChart2(X, Y, sc = 1, done = 0) { const w = 214, h = 150; x.save(); x.translate(X + (w * sc) / 2, Y + (h * sc) / 2); x.rotate(-0.045); x.scale(sc, sc); x.translate(-w / 2, -h / 2);
  x.shadowColor = 'rgba(0,0,0,0.55)'; x.shadowBlur = 12; x.shadowOffsetY = 5; x.fillStyle = '#e7e0cb'; x.fillRect(0, 0, w, h); x.shadowColor = 'transparent'; x.strokeStyle = 'rgba(60,54,44,0.4)'; x.lineWidth = 1; x.strokeRect(6, 6, w - 12, h - 12);
  x.fillStyle = 'rgba(38,64,122,0.08)'; for (let i = 10; i < w - 10; i += 12) x.fillRect(i, 8, 1, h - 16);
  const mx = 58, my = 92; x.save(); x.beginPath(); x.arc(mx, my, 24, 0, 7); x.clip(); x.fillStyle = '#d9cdb3'; x.fillRect(mx - 30, my - 30, 60, 60); x.strokeStyle = 'rgba(60,54,44,0.55)'; x.lineWidth = 1; for (let i = -40; i < 40; i += 5) { x.beginPath(); x.moveTo(mx + i, my - 30); x.lineTo(mx + i + 30, my + 30); x.stroke(); } x.restore();
  x.strokeStyle = '#2b2722'; x.lineWidth = 1.6; x.beginPath(); x.arc(mx, my, 24, 0, 7); x.stroke(); x.setLineDash([5, 4]); x.beginPath(); x.ellipse(mx, my, 46, 31, -0.2, 0, 7); x.stroke(); x.setLineDash([]);
  const ph = [mx - 40, my - 18]; x.fillStyle = '#2b2722'; x.beginPath(); x.arc(ph[0], ph[1], 4.5, 0, 7); x.fill(); x.strokeStyle = '#26407a'; x.lineWidth = 2; x.strokeRect(ph[0] + 6, ph[1] - 7, 10, 10);
  T('MARS YÖRÜNGESİ', 16, 28, { f: 'Courier Prime', w: 700, px: 15, c: '#2b2722', ls: 1 }); T('Phobos · Yörünge istasyonu', 16, 48, { f: 'Kalam', px: 14, c: '#26407a' });
  T('KANAT', 116, 82, { f: 'Courier Prime', w: 700, px: 14, c: '#2b2722', ls: 1 });
  ['1', '2', '3'].forEach((n, i) => { const bx = 116 + i * 28, by = 92; x.strokeStyle = '#2b2722'; x.lineWidth = 1.5; x.strokeRect(bx, by, 22, 22); if (i < done) { x.fillStyle = '#2b4f8e'; x.fillRect(bx + 3, by + 3, 16, 16); T('✓', bx + 11, by + 17, { f: 'Libre Franklin', w: 700, px: 15, c: '#eef2f8', a: 'center' }); } else T(n, bx + 11, by + 17, { f: 'Courier Prime', w: 700, px: 15, c: '#2b2722', a: 'center' }); });
  T(`sıradaki: ${['Yaşam halkası', 'Reaktör modülü', 'Çekirdek modülü'][Math.min(done, 2)]}`, 16, 141, { f: 'Kalam', px: 14, c: '#5a5348' });
  x.restore(); x.save(); x.shadowColor = 'rgba(0,0,0,0.6)'; x.shadowBlur = 5; x.shadowOffsetY = 3; x.fillStyle = '#b8241a'; x.beginPath(); x.arc(X + (w * sc) / 2 + 2, Y + 10 * sc, 6 * sc, 0, 7); x.fill(); x.restore(); }
// =====================================================================================================
// FINM: Mars son raporu (KAZANILDI damgası ve üç ton aynen; başlık Mars'a göre)
// =====================================================================================================
function finMars(tone = 'bedelli') { const fill = (X, Y, w, h) => { const pc = med(X - 26, Y + 3, 22, h - 6); x.save(); x.fillStyle = rgb(pc); x.fillRect(X, Y, w, h); x.restore(); noise(X, Y, w, h, 3, X); };
  fill(735, 116, 560, 108); T('Hat kesildi. Mars susuyor.', 743, 152, { f: 'Courier Prime', w: 700, px: 33, c: '#22201c', ls: 1 }); T('AĞA BAĞLANMA · ANALOG KAL', 743, 184, { f: 'Courier Prime', w: 700, px: 19, c: '#2b2722', ls: 3 });
  const TL = { temiz: 'TEMİZ ZAFER · 12/12 bölge · Mars 3/3 · Silme', bedelli: 'BEDELLİ ZAFER · 12/12 bölge · Mars 3/3 · 3 kayıp · Silme', golgeli: 'GÖLGELİ ZAFER · Çekirdek düştü. İçeride Quinn hâlâ dinliyordu.' };
  T(TL[tone], 743, 212, { px: 17, w: 500, c: tone === 'golgeli' ? '#5a2a24' : '#3a352c', it: tone === 'golgeli' });
  fill(1350, 74, 195, 22); T('SIĞINAK 07 · V.051', 1540, 91, { f: 'Courier Prime', w: 700, px: 13, c: '#5a5348', a: 'right', ls: 2 });
  // Mars kutusu ve kırılma anları (lejantın altında)
  const X = 1212, Y = 372; fill(X - 4, Y - 14, 372, 168); T('FİNAL · MARS', X, Y + 6, { f: 'Courier Prime', w: 700, px: 15, c: '#2b2722', ls: 2 });
  [['KANAT 1', 'V.047'], ['KANAT 2', 'V.049'], ['KANAT 3', 'V.051']].forEach(([k, v], i) => { const yy = Y + 30 + i * 22; x.fillStyle = '#2b4f8e'; x.fillRect(X, yy - 13, 15, 15); T(`${k} · ${v} ✓`, X + 24, yy, { px: 16, w: 600, c: '#2b2722' }); });
  T('KIRILMA ANLARI', X, Y + 106, { f: 'Courier Prime', w: 700, px: 14, c: '#6e665a', ls: 2 }); T('Son şalter çekildi · LODESTAR uyandı', X, Y + 127, { px: 15, w: 500, c: '#2b2722' }); T('LODESTAR’ın çekirdeği düştü · Mars susuyor', X, Y + 147, { px: 15, w: 600, c: '#2b2722' });
  // istatistik; SİCİL: İfşa (şalter çekilirken)
  fill(900, 558, 44, 24); T('51', 939, 578, { f: 'Courier Prime', w: 700, px: 16, c: '#2b2722', a: 'right' }); fill(830, 598, 114, 24); T('34 · 30 ✓', 939, 618, { f: 'Courier Prime', w: 700, px: 16, c: '#2b2722', a: 'right' });
  fill(978, 642, 230, 26); T('İfşa (şalter çekilirken)', 980, 661, { px: 18, w: 400, c: '#2b2722' }); fill(1490, 640, 52, 24); T('3/6', 1538, 660, { f: 'Courier Prime', w: 700, px: 16, c: '#2b2722', a: 'right' });
  telex('051/00', 'HAREKÂT', 'SON RAPOR masada · hat kesildi'); }


// =====================================================================================================
// K23M · Mars görev fişi: harita kâğıdının köşesinde raptiyeli yörünge çizelgesi; fiş oradan açılır (kırmızı ip), paftalar Mars kanadını gösterir
// =====================================================================================================
function eraseLine(x0, y0, x1, y1, half = 4, off = 9) { const X = Math.floor(Math.min(x0, x1)) - 20, Y = Math.floor(Math.min(y0, y1)) - 20, Wd = Math.ceil(Math.abs(x1 - x0)) + 40, Hd = Math.ceil(Math.abs(y1 - y0)) + 40; const im = x.getImageData(X, Y, Wd, Hd), d = im.data, src = new Uint8ClampedArray(d);
  const L = Math.hypot(x1 - x0, y1 - y0), ux = (x1 - x0) / L, uy = (y1 - y0) / L, nx = -uy, ny = ux; const at = (px, py) => { const i = ((Math.round(py) - Y) * Wd + (Math.round(px) - X)) * 4; return i; };
  for (let t = 0; t <= L; t += 0.5) { const cx = x0 + ux * t, cy = y0 + uy * t; for (let k2 = -half; k2 <= half; k2 += 0.5) { const px = cx + nx * k2, py = cy + ny * k2; const a = at(cx + nx * (k2 + off), cy + ny * (k2 + off)), b = at(cx + nx * (k2 - off), cy + ny * (k2 - off)), o = at(px, py); if (o < 0 || o >= d.length || a < 0 || b < 0 || a >= d.length || b >= d.length) continue; for (let c = 0; c < 3; c++) d[o + c] = (src[a + c] + src[b + c]) / 2; } }
  x.putImageData(im, X, Y); }
function paperFill(X, Y, w, h, sx, sy) { const pc = sx !== undefined ? med(sx, sy, 16, 10) : (() => { const a = [med(X, Y - 6, w, 4), med(X, Y + h + 2, w, 4), med(X - 6, Y, 4, h)]; return [0, 1, 2].map((i) => a.map((v) => v[i]).sort((p, q2) => p - q2)[1]); })(); x.save(); x.fillStyle = rgb(pc); x.fillRect(X, Y, w, h); x.restore(); noise(X, Y, w, h, 4, X + Y); }
function slipRow(lab, text, y, o = {}) { T(lab, 82, y, { f: 'Courier Prime', w: 700, px: 15, c: o.labC || '#3a352c', ls: 1.5 }); const L = wrapT(text, 410, { px: 18, w: 500 }); L.forEach((t, i) => T(t, 208, y + i * 23, { px: 18, w: 500, c: '#2b2722' })); x.fillStyle = 'rgba(70,62,48,0.22)'; x.fillRect(82, y + 12 + (L.length - 1) * 23, 540, 1); return y + 40 + (L.length - 1) * 23; }
function paftaPlan(G, cells, o = {}) { const [gx, gy, gw, gh] = G; const cs = gw / 8; const ink = '#2b4f8e';
  const pc = med(gx + 4, gy + gh + 30, 20, 8); x.save(); x.fillStyle = rgb(pc); x.fillRect(gx + 2, gy + 2, gw - 4, gh - 4); x.restore(); noise(gx + 2, gy + 2, gw - 4, gh - 4, 3, gx);
  x.save(); x.strokeStyle = 'rgba(43,79,142,0.28)'; x.lineWidth = 1; for (let i = 1; i < 8; i++) { x.beginPath(); x.moveTo(gx + i * cs, gy); x.lineTo(gx + i * cs, gy + gh); x.stroke(); x.beginPath(); x.moveTo(gx, gy + i * cs); x.lineTo(gx + gw, gy + i * cs); x.stroke(); } x.restore();
  const cell = (c, r) => [gx + c * cs, gy + r * cs]; // c 0..7 = A..H, r 0..7 = satır 8..1
  for (const [kind, c, r, t] of cells) { const [X, Y] = cell(c, r); x.save();
    if (kind === 'wall') { x.fillStyle = ink; x.fillRect(X + 2, Y + 2, cs - 4, cs - 4); }
    else if (kind === 'hatch') { x.strokeStyle = ink; x.lineWidth = 1.6; x.strokeRect(X + 2.5, Y + 2.5, cs - 5, cs - 5); x.beginPath(); for (let i = -cs; i < cs; i += 6) { x.moveTo(X + 3 + Math.max(0, i), Y + 3 + Math.max(0, -i)); x.lineTo(X + cs - 3 + Math.min(0, i), Y + cs - 3 + Math.min(0, -i)); } x.stroke(); }
    else if (kind === 'box') { x.fillStyle = 'rgba(255,255,255,0.6)'; x.fillRect(X + 3, Y + 3, cs - 6, cs - 6); x.strokeStyle = ink; x.lineWidth = 2; x.strokeRect(X + 3, Y + 3, cs - 6, cs - 6); x.restore(); T(t, X + cs / 2, Y + cs * 0.7, { f: 'Courier Prime', w: 700, px: 14, c: ink, a: 'center' }); continue; }
    else if (kind === 'siper') { x.strokeStyle = ink; x.lineWidth = 1.8; x.strokeRect(X + 3, Y + 3, cs - 6, cs - 6); x.fillStyle = ink; x.beginPath(); x.arc(X + cs / 2, Y + cs * 0.68, cs * 0.3, Math.PI, 0); x.closePath(); x.fill(); }
    else if (kind === 'lock') { x.strokeStyle = ink; x.lineWidth = 2; x.strokeRect(X + 3, Y + 3, cs - 6, cs - 6); x.beginPath(); x.arc(X + cs / 2, Y + cs / 2, cs * 0.26, 0, 7); x.stroke(); x.beginPath(); x.moveTo(X + cs / 2 - cs * 0.26, Y + cs / 2); x.lineTo(X + cs / 2 + cs * 0.26, Y + cs / 2); x.stroke(); }
    else if (kind === 'dash') { x.strokeStyle = ink; x.lineWidth = 2; x.setLineDash([5, 4]); x.strokeRect(X + 3, Y + 3, cs * (t || 1) - 6, cs - 6); }
    x.restore(); } }
function legend(X, Y, title, lines, note, noteC = '#26407a') { paperFill(X - 6, Y - 22, 150, 210); const tl = wrapT(title, 120, { f: 'Courier Prime', w: 700, px: 15 }); tl.forEach((t, i) => T(t, X, Y + i * 20, { f: 'Courier Prime', w: 700, px: 15, c: '#2b4f8e' }));
  let yy = Y + tl.length * 20 + 14; for (const l of lines) { const [ic, t] = Array.isArray(l) ? l : [null, l]; let tx0 = X; if (ic) { const ix = X + 7, iy = yy - 5; x.save(); x.strokeStyle = '#2b4f8e'; x.fillStyle = '#2b4f8e'; x.lineWidth = 1.6;
      if (ic === 'siper') { x.strokeRect(ix - 7, iy - 7, 14, 14); x.beginPath(); x.arc(ix, iy + 3, 5, Math.PI, 0); x.closePath(); x.fill(); } else if (ic === 'lock') { x.beginPath(); x.arc(ix, iy, 6.5, 0, 7); x.stroke(); x.beginPath(); x.moveTo(ix - 6.5, iy); x.lineTo(ix + 6.5, iy); x.stroke(); } x.restore(); tx0 = X + 20; }
    T(t, tx0, yy, { f: 'Courier Prime', w: 400, px: 15, c: '#2b4f8e' }); yy += 21; } if (note) { yy += 8; for (const t of wrapT(note, 120, { f: 'Kalam', px: 16 })) { T(t, X, yy, { f: 'Kalam', px: 16, c: noteC }); yy += 20; } } }
function k23Mars() {
  // eski seçim: kırmızı ip ve HEADWATER raptiyesi silinir
  // fiş: başlık, kanat kutuları, sürüm
  paperFill(80, 122, 445, 90); T('LODESTAR', 84, 158, { f: 'Courier Prime', w: 700, px: 36, c: '#22201c', ls: 1 }); T('Yörünge istasyonu · kanat 01', 84, 196, { px: 20, w: 600, c: '#3a352c' });
  paperFill(522, 156, 108, 58); ['01', '02', '03'].forEach((n, i) => { const bx = 530 + i * 33, by = 160; x.save(); x.strokeStyle = '#2b2722'; x.lineWidth = 1.6; if (i === 0) { x.fillStyle = '#22201c'; x.fillRect(bx, by, 22, 22); x.fillStyle = '#efe8d6'; x.beginPath(); x.moveTo(bx + 8, by + 6); x.lineTo(bx + 16, by + 11); x.lineTo(bx + 8, by + 16); x.closePath(); x.fill(); } else x.strokeRect(bx + 0.5, by + 0.5, 21, 21); x.restore(); T(n, bx + 11, by + 38, { f: 'Courier Prime', w: 700, px: 12, c: '#3a352c', a: 'center' }); });
  paperFill(534, 86, 94, 22); T('V.047', 626, 103, { f: 'Courier Prime', w: 700, px: 14, c: '#6e665a', a: 'right', ls: 1 });
  // SAHA satırları
  paperFill(80, 226, 550, 270); T('SAHA', 82, 240, { f: 'Courier Prime', w: 700, px: 13, c: '#6e665a', ls: 2 });
  let y = 268; y = slipRow('GÖREV', 'İkmal sandığını yağmala; ekibi kilide ulaştır. Ağırlık yok: itilen süzülür; fırtınada siperde dur.', y);
  y = slipRow('OLAY', 'Ağırlıksızlık ve fırtına: itilen birim çarpana dek süzülür; güneş fırtınası 3., 6. ve 9. turun sonunda.', y);
  y = slipRow('İMZA', 'İtki dronu: hattındaki ilk birimi bir kare iter; ağırlıksızlıkta kendisi de geri teper.', y);
  y = slipRow('TEHDİT', '3/3 · takviye: başta bir robot fazla', y, { labC: '#9a1e14' }); y = slipRow('KAZANIM', 'İkmal sandığı · sunucu ödülü yok', y);
  // analist notu
  paperFill(96, 806, 520, 52); T('Fırtına üçüncü turun sonunda. Giriş siperi iki adım', 98, 826, { f: 'Kalam', px: 18, c: '#26407a', it: false }); T('ötede; Walter oraya geçsin. — Quinn', 98, 850, { f: 'Kalam', px: 18, c: '#26407a' });
  // harita köşesinde yörünge çizelgesi ve ip
  orbitChart2(1560, 112, 1.5, 0); x.save(); x.strokeStyle = 'rgba(176,32,24,0.92)'; x.lineWidth = 2.6; x.shadowColor = 'rgba(0,0,0,0.4)'; x.shadowBlur = 3; x.shadowOffsetY = 2; x.beginPath(); x.moveTo(618, 86); x.quadraticCurveTo(1100, 150, 1724, 127); x.stroke(); x.restore();
  // paftalar: 1/3 giriş (Kenetlenme kilidi), 2/3 ara oda (Halka koridoru; siperler)
  paperFill(896, 640, 58, 58); x.save(); x.strokeStyle = '#2b4f8e'; x.lineWidth = 3; x.beginPath(); x.moveTo(890, 660); x.lineTo(941, 660); x.lineTo(941, 700); x.stroke(); x.restore();
  paftaPlan([729, 661, 211, 206], [['wall', 2, 3], ['wall', 3, 3], ['wall', 4, 3], ['hatch', 1, 5], ['hatch', 2, 5], ['wall', 6, 4], ['wall', 6, 5], ['box', 5, 1, 'K'], ['lock', 7, 1], ['dash', 3, 7, 2]]);
  legend(962, 668, 'Kenetlenme kilidi', ['K kumanya', ['lock', 'hava kilidi']], 'giriş: kural yok');
  paftaPlan([1133, 690, 212, 207], [['wall', 1, 2], ['wall', 2, 2], ['siper', 1, 5], ['siper', 2, 5], ['wall', 4, 4], ['wall', 4, 5], ['hatch', 3, 1], ['siper', 6, 2], ['siper', 6, 3], ['wall', 6, 5], ['dash', 3, 0, 2], ['lock', 7, 6]]);
  legend(1365, 698, 'Halka koridoru', [['siper', 'siper'], ['lock', 'hava kilidi']], 'fırtına 3. tur sonu · siperde dur');
  T('YÖRÜNGE HATTI · KANAT 1/3', 1150, 1060, { f: 'Courier Prime', w: 700, px: 1, c: 'rgba(0,0,0,0)' });
  telex('047/00', 'FİNAL', 'YÖRÜNGE HATTI · KANAT 1/3 · görev fişi açık', '#7a1a12'); }
// =====================================================================================================
const KAP = {
  // harekât boyunca mühürlü (tık titretir, teleks nedeni basar)
  KLSM: async () => { await sw3({ bant: 'takili', muhur: 'saglam' }); plate2('mühürlü · 7/12 bölge'); counterKLS('0', '7'); shake(770, 1140, 600); hoverTag('Şalter mühürlü: on iki bölge özgür olunca açılır (7/12).'); cursorAt(930, 590); telex('026/02', 'ŞALTER', 'Şalter mühürlü: on iki bölge özgür olunca açılır (7/12).', '#8a4a12'); },
  // öbür kilitler: bugünkü gibi (örnek: baskın sürüyor)
  KLSL: async () => { await sw3({ bant: 'takili', muhur: 'saglam' }); plate2('baskın sürüyor'); counterKLS('0', '9'); telex('031/04', 'BASKIN', 'VERITY 02 sürüyor · masa bekliyor', '#26407a'); },
  // 12/12, bekleyen karar
  KLSP: async () => { await sw3({ bant: 'takili', muhur: 'saglam' }); plate2('mühürlü'); counterKLS('1', '2'); hoverTag('Önce karşı saldırıya karar ver: savun ya da bırak.'); cursorAt(930, 590); telex('045/03', 'ŞALTER', 'Önce karşı saldırıya karar ver: savun ya da bırak.', '#8a4a12'); },
  // 12/12 anı: mühür kırılır, bant düşer, lamba yanar
  KLSX: async () => { const R = await sw3({ bant: 'dusmus', muhur: 'kesik', lamba: 'amber' }); plate2('açık · çek', { red: true }); counterKLS('1', '2'); glow(SW.lamp[0], SW.lamp[1], 260, 'rgba(255,179,71,A)', 0.35);
    const sp = R.proj([0.086, -0.37, 0.235]); x.save(); x.strokeStyle = 'rgba(255,236,190,0.9)'; x.lineWidth = 3; x.lineCap = 'round'; for (let i = 0; i < 7; i++) { const an = -2.6 + i * 0.55; x.beginPath(); x.moveTo(sp[0] + Math.cos(an) * 14, sp[1] + Math.sin(an) * 14); x.lineTo(sp[0] + Math.cos(an) * 30, sp[1] + Math.sin(an) * 30); x.stroke(); } x.restore();
    telex('045/04', 'MÜHÜR KIRILDI', 'On iki bölge özgür: son şalterin mührü kırıldı.', '#8a4a12'); },
  KLSA: async () => { await sw3({ bant: 'dusmus', muhur: 'kesik', lamba: 'amber' }); plate2('açık · çek', { red: true }); counterKLS('1', '2'); hoverTag('Mühür kırıldı: şalter kesilen son hattı açar. Bu karar geri alınmaz.'); cursorAt(930, 590); telex('045/05', 'EKİP', 'Ekip toparlandı · son şalter açık', '#26407a'); },
  KLSC: async () => { await sw3({ kapak: 'acik', lamba: 'amber', muhur: 'kesik' }); plate2('BAĞLANTI · kolu indir'); counterKLS('1', '2'); telex('046/01', '', 'çekilirse son hat açılır: her vardiya İFŞA 1 artar. Geri alınmaz.'); },
  KLSE: async () => { await sw3({ kapak: 'acik', kol: 'asagi', lamba: 'amber', muhur: 'kesik' }); plate2('BAĞLANTI · damgala'); counterKLS('1', '2'); orderPaper(false); telex('046/01', 'EMİR', 'BAĞLANTI EMRİ masada · damga bekliyor', '#8a4a12'); },
  // damga anı: BAĞLANDI, ışıklar bir an söner, teleks LODESTAR'ın satırını alarm olarak basar
  KLSD: async () => { await sw3({ kapak: 'acik', kol: 'asagi', lamba: 'kirmizi', muhur: 'kesik' }); plate2('BAĞLANTI · damgala'); counterKLS('1', '2'); orderPaper(true); lightsOut(0.8); telex('046/02', '', 'Hat açık. On ikisini susturdunuz; ben sizi buradan da duyuyorum.', '#2b2722', '#a3241b'); },
  KLSR: async () => { await sw3({ bant: 'takili', muhur: 'saglam' }); plate2('mühürlü · 11/12 bölge'); counterKLS('1', '1'); hoverTag('Şalter mühürlü: on iki bölge özgür olunca açılır (11/12).'); cursorAt(930, 590); telex('044/03', 'İŞGAL', 'EDDY yeniden işgal · son şalter mühürlü (11/12)', '#7a1a12'); },
  // final sürerken: kol inik, lamba kırmızı; İFŞA geri sayım gibi okunur
  KLSF: async () => { await sw3({ kol: 'asagi', lamba: 'kirmizi' }); plate2('kanat 2/3 · İFŞA 4/6', { lock: true }); counterKLS('1', '2'); ifsaKLS(4, ['AÇIK HAT · FİNAL', 'İFŞA 4/6']); hoverTag('Hat açık: her vardiya İFŞA 1 artar. Mars’ta 2 kanat kaldı.'); cursorAt(930, 590); telex('049/00', 'FİNAL', 'Hat açık: her vardiya İFŞA 1 artar. Mars’ta 2 kanat kaldı.', '#7a1a12'); },
  KLSK: async () => { await sw3({ kol: 'asagi', lamba: 'kirmizi' }); plate2('kanat 3/3 · İFŞA 6/6', { lock: true }); counterKLS('1', '2'); ifsaKLS(6, ['KONUM ÇÖZÜLDÜ', '2 VARDİYA KALDI']); telex('051/00', 'KONUM ÇÖZÜLDÜ', 'son baskın ya da sorgu', '#7a1a12'); },
  K1B: async () => { await sw3({ kol: 'asagi', lamba: 'kirmizi' }, { cam: 'cam_k1.json', regs: 'A', inpaint: [1588, 200, 30, 252], blur: 0.3 }); darken(0.5); relight(); plateK1('kanat 1/3 · İFŞA 3/6', []); corkK1(); digitsK1([[1155, 573, 21, 29], [1179, 573, 21, 29]], ['1', '2']); digitsK1([[540, 573, 21, 29], [563, 573, 21, 29], [586, 573, 21, 29]], ['0', '4', '6']);
    ifsaK1(3, 'İFŞA 3/6'); orbitChart2(1334, 676, 1, 0);
    crtK1([['YÖRÜNGE HATTI', 19, '#9dffc0', 446], ['KANAT 1/3', 27, '#e8fff0', 492, 'rgba(160,255,200,0.95)'], ['· · · parazit · · ·', 15, '#6fd39a', 540]]);
    telex('046/02', '', 'Hat açık. On ikisini susturdunuz; ben sizi buradan da duyuyorum.', '#2b2722', '#a3241b'); },
  K1T: async () => { await sw3({}, { cam: 'cam_k1.json', regs: 'A', inpaint: [1588, 200, 30, 252], blur: 0.3 }); },
  K23M: () => k23Mars(),
  FINM: () => finMars('bedelli'), FINT: () => finMars('temiz'), FING: () => finMars('golgeli') };
await KAP[F](); document.body.appendChild(cv); window.__done = true;
