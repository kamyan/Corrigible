// K4 · Vardiya planı (revir çizelgesi kaldırıldı, üretim sola büyüdü): KARAKTER GELİŞTİRME bölümü (HAREKET +1 / CAN +1), BOŞTA güncellemesi,
// İŞ EMRİ'nde tarif ve hammaddenin elle sürüklenip bırakıldığını gösteren yeni düzen. Kaynak: K4_tr render'ı.
const W = 1920, H = 1080; const q = new URLSearchParams(location.search); const LG = q.get('lang') || 'tr'; const T = (tr, en) => (LG === 'en' ? en : tr);
await Promise.all(['700 20px "Courier Prime"', '400 20px "Courier Prime"', '400 20px "Libre Franklin"', '600 20px "Libre Franklin"', '700 20px "Libre Franklin"', '400 20px "Kalam"', '800 20px "Big Shoulders Stencil Display"'].map((f) => document.fonts.load(f)));
const img = await new Promise((res) => { const i = new Image(); i.onload = () => res(i); i.src = '../src/K4_tr.jpg'; });
const cv = document.createElement('canvas'); cv.width = W; cv.height = H; const x = cv.getContext('2d'); x.drawImage(img, 0, 0);
const INK = '#2B2722', MUTE = '#6E655A', ORG = '#C8572B', GRN = '#3F8A4E', NOTE = '#8A5E2E';
const txt = (c, s, X, Y, o = {}) => { c.save(); c.font = `${o.w || 400} ${o.px || 16}px "${o.f || 'Libre Franklin'}"`; c.fillStyle = o.c || INK; c.textAlign = o.a || 'left'; c.letterSpacing = (o.ls || 0) + 'px'; c.globalAlpha = o.al ?? 1; c.fillText(s, X, Y); const w = c.measureText(s).width; c.restore(); return w; };
const dashRect = (c, X, Y, w, h, col, lw = 2, d = [7, 5]) => { c.save(); c.strokeStyle = col; c.lineWidth = lw; c.setLineDash(d); c.strokeRect(X, Y, w, h); c.restore(); };
const paper = (c, X, Y, w, h, col = '#F3EDDC', o = {}) => { c.save(); if (o.shadow !== false) { c.shadowColor = 'rgba(20,10,0,0.45)'; c.shadowBlur = o.sb ?? 10; c.shadowOffsetX = 3; c.shadowOffsetY = 5; } c.fillStyle = col; c.fillRect(X, Y, w, h); c.restore();
  c.save(); const g = c.createLinearGradient(X, Y, X, Y + h); g.addColorStop(0, 'rgba(255,255,255,0.10)'); g.addColorStop(1, 'rgba(90,60,20,0.10)'); c.fillStyle = g; c.fillRect(X, Y, w, h); c.restore(); };
const pin = (c, X, Y, r = 5) => { c.save(); c.shadowColor = 'rgba(0,0,0,0.5)'; c.shadowBlur = 3; c.shadowOffsetY = 2; const g = c.createRadialGradient(X - r * 0.35, Y - r * 0.35, 1, X, Y, r); g.addColorStop(0, '#8A8A86'); g.addColorStop(1, '#262522'); c.fillStyle = g; c.beginPath(); c.arc(X, Y, r, 0, 7); c.fill(); c.restore(); };
const grain = (c, X, Y, w, h, amt = 10) => { const im = c.getImageData(X, Y, w, h); for (let i = 0; i < im.data.length; i += 4) { const n = (Math.random() - 0.5) * amt; im.data[i] += n; im.data[i + 1] += n; im.data[i + 2] += n; } c.putImageData(im, X, Y); };
// ============ 1 · BOŞTA: Margot gelişime gitti, destede 1 kişi ============
x.fillStyle = 'rgb(247,244,235)'; x.fillRect(858, 141, 200, 23); txt(x, T('BOŞTA — 1 kişi', 'IDLE — 1 person'), 860, 159, { f: 'Courier Prime', w: 700, px: 17, ls: 2.2, c: '#3A3631' });
{ const g = x.createLinearGradient(0, 174, 0, 330); g.addColorStop(0, 'rgb(246,237,210)'); g.addColorStop(1, 'rgb(240,224,184)'); x.fillStyle = g; x.fillRect(855, 174, 108, 156); grain(x, 855, 174, 108, 156, 6);
  dashRect(x, 862, 182, 92, 140, '#B79C6E', 2, [6, 5]); txt(x, 'Margot', 908, 236, { f: 'Kalam', px: 17, c: NOTE, a: 'center' }); txt(x, '↓', 908, 262, { f: 'Kalam', px: 20, c: NOTE, a: 'center' }); txt(x, T('gelişimde', 'training'), 908, 290, { f: 'Kalam', px: 16, c: NOTE, a: 'center' }); }
{ const s = x.getImageData(982, 276, 16, 40); for (const dx of [0, 16, 32]) x.putImageData(s, 998 + dx, 276); txt(x, '1', 1013, 312, { f: 'Big Shoulders Stencil Display', w: 800, px: 40, c: '#F4F0E6', a: 'center' }); }
// ============ 2 · ÜRETİM · İŞ EMRİ — revir çizelgesi kalktı, panel sola büyüdü (640–1344) ============
{ const P = document.createElement('canvas'); P.width = W; P.height = H; const p = P.getContext('2d');
  const X0 = 641, Y0 = 361, PW = 703, PH = 232;
  paper(p, X0, Y0, PW, PH, 'rgb(243,238,224)', { sb: 12 }); grain(p, X0, Y0, PW, PH, 5);
  { const g = p.createLinearGradient(0, Y0, 0, Y0 + PH); g.addColorStop(0, 'rgba(255,255,255,0.05)'); g.addColorStop(1, 'rgba(120,90,40,0.08)'); p.fillStyle = g; p.fillRect(X0, Y0, PW, PH); }
  pin(p, X0 + 13, Y0 + 9, 5); pin(p, X0 + PW - 13, Y0 + 9, 5);
  txt(p, T('ÜRETİM · İŞ EMRİ', 'PRODUCTION · WORK ORDER'), X0 + 18, Y0 + 31, { f: 'Courier Prime', w: 700, px: 19, ls: 2.6, c: '#33302B' }); txt(p, 'No 014', X0 + PW - 20, Y0 + 31, { f: 'Courier Prime', w: 700, px: 15, ls: 1.5, c: '#4A4540', a: 'right' });
  p.fillStyle = '#3B3630'; p.fillRect(X0 + 18, Y0 + 41, PW - 36, 2.2);
  // tarif satırı
  txt(p, T('TARİF', 'RECIPE'), X0 + 18, Y0 + 83, { f: 'Courier Prime', w: 700, px: 17, ls: 1.5 });
  { p.save(); p.translate(X0 + 96, Y0 + 50); p.rotate(-0.014); paper(p, 0, 0, 322, 56, '#F8F3E6', { sb: 6 }); p.fillStyle = '#2F4A36'; p.fillRect(0, 0, 10, 56); txt(p, T('Bakım kiti', 'Repair kit'), 22, 26, { f: 'Courier Prime', w: 700, px: 20 }); txt(p, T('defter · sayfa 1 · METAL, METAL, DEVRE', 'book · page 1 · METAL, METAL, CIRCUIT'), 22, 46, { px: 14, c: MUTE }); pin(p, 308, 9, 4.5); p.restore(); }
  txt(p, T('← defterden', '← from book'), X0 + 434, Y0 + 85, { f: 'Kalam', px: 17, c: NOTE });
  { const lab = T('EKSİK', 'MISSING'); p.font = "700 19px 'Courier Prime'"; const bw = Math.max(116, p.measureText(lab).width + 3 * (lab.length - 1) + 30); p.save(); p.translate(X0 + PW - 22 - bw / 2, Y0 + 78); p.rotate(-0.05); p.strokeStyle = ORG; p.lineWidth = 2.4; p.setLineDash([6, 4]); p.strokeRect(-bw / 2, -19, bw, 36); p.setLineDash([]); txt(p, lab, 0, 7, { f: 'Courier Prime', w: 700, px: 19, ls: 3, c: ORG, a: 'center' }); p.restore(); }
  // hammadde yuvaları + çıktı
  const sY = Y0 + 118, sH = 70, sW = 116; const sx = [X0 + 18, X0 + 148, X0 + 278];
  const mat = (X, Y, label, o = {}) => { p.save(); p.translate(X + sW / 2, Y + sH / 2); p.rotate(o.rot || 0); paper(p, -sW / 2 + 4, -sH / 2 + 4, sW - 8, sH - 8, '#F7F2E4', { sb: o.sb ?? 6 }); txt(p, label, 0, 4, { f: 'Courier Prime', w: 700, px: 17, a: 'center', ls: 1 }); txt(p, T('depodan', 'from store'), 0, 24, { px: 14, c: MUTE, a: 'center' }); p.restore(); };
  dashRect(p, sx[0], sY, sW, sH, '#B9AE98', 1.6, [4, 4]); mat(sx[0], sY, 'METAL', { rot: 0.015 });
  p.fillStyle = 'rgba(63,138,78,0.10)'; p.fillRect(sx[1], sY, sW, sH); dashRect(p, sx[1], sY, sW, sH, GRN, 2.4, [7, 4]);
  dashRect(p, sx[2], sY, sW, sH, ORG, 2.2, [7, 4]); txt(p, T('DEVRE', 'CIRCUIT'), sx[2] + sW / 2, sY + 31, { f: 'Courier Prime', w: 700, px: 17, c: ORG, a: 'center' }); txt(p, T('depoda 0', 'store: 0'), sx[2] + sW / 2, sY + 53, { px: 14, c: ORG, a: 'center' });
  { const ax = X0 + 412; p.save(); p.strokeStyle = INK; p.lineWidth = 2.6; p.beginPath(); p.moveTo(ax, sY + sH / 2); p.lineTo(ax + 34, sY + sH / 2); p.stroke(); p.fillStyle = INK; p.beginPath(); p.moveTo(ax + 32, sY + sH / 2 - 8); p.lineTo(ax + 46, sY + sH / 2); p.lineTo(ax + 32, sY + sH / 2 + 8); p.closePath(); p.fill(); p.restore();
    const ox = X0 + 470, ow = PW - 470 - 18; dashRect(p, ox, sY, ow, sH, '#B9AE98', 1.6, [5, 4]); txt(p, T('Bakım kiti', 'Repair kit'), ox + ow / 2, sY + 31, { px: 19, a: 'center' }); txt(p, T('2/3 hazır · DEVRE bekliyor', '2/3 ready · needs CIRCUIT'), ox + ow / 2, sY + 54, { px: 14, c: MUTE, a: 'center' }); }
  txt(p, T('tarifi defterden, hammaddeyi depodan sürükle', 'drag the recipe from the book, materials from the store'), X0 + PW - 20, Y0 + 206, { f: 'Kalam', px: 16, c: NOTE, a: 'right' });
  p.fillStyle = 'rgba(60,40,20,0.22)'; p.fillRect(X0 + 18, Y0 + 212, PW - 36, 1.4);
  txt(p, T('ÜRETİM EKİBİ: Nell', 'PRODUCTION CREW: Nell'), X0 + 18, Y0 + 227, { px: 15 }); txt(p, T('KAPANIŞTA: 1 ürün → DEPO', 'AT CLOSE: 1 item → STORE'), X0 + PW - 20, Y0 + 227, { f: 'Courier Prime', w: 700, px: 15, ls: 0.5, a: 'right' });
  // sürüklenen METAL: depodan gelen iz, yuvanın üstünde süzülen kart, el
  p.save(); p.strokeStyle = 'rgba(70,130,84,0.62)'; p.lineWidth = 2.4; p.setLineDash([8, 7]); p.beginPath(); p.moveTo(544, 636); p.bezierCurveTo(700, 628, sx[1] + 62, 640, sx[1] + 62, sY + sH - 6); p.stroke(); p.restore();
  mat(sx[1] - 4, sY - 6, 'METAL', { rot: -0.06, sb: 18 });
  // sahne ışığına uydur
  { const bl = document.createElement('canvas'); bl.width = W; bl.height = H; const b = bl.getContext('2d'); b.filter = 'blur(60px)'; b.drawImage(img, 0, 0); b.filter = 'none';
    const RX = 600, RY = 330, RW = 790, RH = 300; const ref = b.getImageData(RX, RY, RW, RH).data; const im = p.getImageData(RX, RY, RW, RH); const d = im.data;
    for (let i = 0; i < d.length; i += 4) { if (!d[i + 3]) continue; const lum = 0.3 * ref[i] + 0.59 * ref[i + 1] + 0.11 * ref[i + 2]; const Lm = Math.min(1, Math.max(0.78, 0.5 + (lum / 150) * 0.5)); d[i] *= Lm; d[i + 1] *= Lm * 0.985; d[i + 2] *= Lm * 0.95; }
    p.putImageData(im, RX, RY); }
  x.drawImage(P, 0, 0); }
// depo METAL kartı: 'ayrılan 2' vurgusu
{ x.save(); x.strokeStyle = 'rgba(70,130,84,0.85)'; x.lineWidth = 2.4; x.setLineDash([6, 4]); x.strokeRect(434, 638, 110, 78); x.restore(); }
// ============ 3 · KARAKTER GELİŞTİRME (alt mantar alan) ============
const LY = document.createElement('canvas'); LY.width = W; LY.height = H; const l = LY.getContext('2d');
// şerit başlık
{ paper(l, 432, 750, 708, 27, 'rgb(240,230,204)', { sb: 6 }); txt(l, T('KARAKTER GELİŞTİRME', 'CHARACTER DEVELOPMENT'), 442, 770, { f: 'Courier Prime', w: 700, px: 17, ls: 2.4, c: '#33302B' }); pin(l, 1128, 763, 5);
  txt(l, T('kişiyi sürükle · 3 kapanış sonra kalıcı +1', 'drag a person · permanent +1 after 3 closes'), 1112, 769, { px: 14, c: MUTE, a: 'right' }); }
const slotPanel = (X, title, sub) => { paper(l, X, 790, 340, 198, 'rgb(244,236,214)', { sb: 10 }); pin(l, X + 170, 798, 5); txt(l, title, X + 16, 824, { f: 'Courier Prime', w: 700, px: 21, ls: 1 }); txt(l, sub, X + 324, 823, { px: 14, c: MUTE, a: 'right' }); l.fillStyle = 'rgba(60,40,20,0.25)'; l.fillRect(X + 16, 832, 308, 1.5); };
const track = (X, Y, n) => { txt(l, T('VARDİYA', 'SHIFTS'), X, Y + 16, { w: 600, px: 14, c: MUTE, ls: 1 }); for (let i = 0; i < 3; i++) { const bx = X + 76 + i * 30; if (i < n) { l.fillStyle = '#3B3630'; l.fillRect(bx, Y, 22, 22); txt(l, '✓', bx + 11, Y + 17, { px: 15, w: 700, c: '#F3EDDC', a: 'center' }); } else { l.strokeStyle = '#5A5248'; l.lineWidth = 2; l.strokeRect(bx + 1, Y + 1, 20, 20); } } };
slotPanel(432, T('HAREKET +1', 'MOVEMENT +1'), T('HAR', 'MOV'));
{ const cx = 450, cy = 842; l.save(); l.shadowColor = 'rgba(20,10,0,0.5)'; l.shadowBlur = 8; l.shadowOffsetX = 2; l.shadowOffsetY = 4; l.translate(cx + 50, cy + 70); l.rotate(-0.025); l.drawImage(img, 858, 178, 100, 148, -50, -74, 100, 148); l.restore();
  l.save(); l.translate(cx + 50, cy + 70); l.rotate(-0.025); l.fillStyle = '#2E2A25'; l.fillRect(-50, 59, 100, 15); txt(l, T('Gelişimde', 'Training'), 0, 71, { px: 13, w: 700, c: '#F1ECE0', a: 'center' }); l.restore(); pin(l, cx + 50, cy + 2, 4.5);
  txt(l, T('Margot · Öğretmen', 'Margot · Teacher'), 568, 860, { w: 600, px: 16 }); txt(l, T('HAR 2', 'MOV 2'), 568, 896, { f: 'Courier Prime', w: 700, px: 24 }); txt(l, '→ 3', 652, 896, { f: 'Courier Prime', w: 700, px: 24, c: GRN });
  track(568, 914, 1); txt(l, T('2 kapanış kaldı', '2 closes left'), 568, 958, { px: 15, c: INK }); txt(l, T('bu vardiya çalışmaz', 'off work this shift'), 568, 980, { f: 'Kalam', px: 15, c: NOTE }); }
slotPanel(800, T('CAN +1', 'HP +1'), T('en çok CAN', 'max HP'));
{ const cx = 818, cy = 842; l.save(); l.strokeStyle = '#9C8B70'; l.lineWidth = 2; l.setLineDash([7, 5]); l.strokeRect(cx, cy, 100, 140); l.restore(); txt(l, T('kişi', 'drop a'), cx + 50, cy + 62, { f: 'Kalam', px: 18, c: NOTE, a: 'center' }); txt(l, T('sürükle', 'person'), cx + 50, cy + 86, { f: 'Kalam', px: 18, c: NOTE, a: 'center' });
  txt(l, T('kimse yok', 'nobody'), 936, 860, { w: 600, px: 16, c: MUTE }); txt(l, T('CAN tavanı', 'max HP'), 936, 896, { f: 'Courier Prime', w: 700, px: 22, c: '#8D8478' }); txt(l, '+1', 1092, 896, { f: 'Courier Prime', w: 700, px: 24, c: '#8FB596' });
  track(936, 914, 0); txt(l, T('3 kapanış', '3 closes'), 936, 958, { px: 15, c: INK }); txt(l, T('bırakınca sayaç başlar', 'counter starts on drop'), 936, 980, { f: 'Kalam', px: 15, c: NOTE }); }
// sahne ışığına uydur: alt bölgedeki mantar parlaklığından ışık haritası
{ const X0 = 420, Y0 = 740, w = 740, h = 260; const bl = document.createElement('canvas'); bl.width = W; bl.height = H; const b = bl.getContext('2d'); b.filter = 'blur(40px)'; b.drawImage(img, 0, 0); b.filter = 'none';
  const ref = b.getImageData(X0, Y0, w, h).data; const im = l.getImageData(X0, Y0, w, h); const d = im.data;
  for (let i = 0; i < d.length; i += 4) { if (!d[i + 3]) continue; const lum = 0.3 * ref[i] + 0.59 * ref[i + 1] + 0.11 * ref[i + 2]; const L = Math.min(1, Math.max(0.6, 0.42 + (lum / 128) * 0.58)); d[i] *= L; d[i + 1] *= L * 0.98; d[i + 2] *= L * 0.94; }
  l.putImageData(im, X0, Y0); }
x.drawImage(LY, 0, 0);
document.body.appendChild(cv); window.__done = true;
