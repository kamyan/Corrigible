// Masa kareleri · üstüne boyama (Unity sahnesi bende yok): alt teleks şeridi 19 px (token type.edgeLine önerisi),
// K1 sayaç etiketleri büyür (16 px, 26 px yükseklik). ?f=K1 … FIN
const q = new URLSearchParams(location.search); const F = q.get('f');
const A = '../artifact-files/8016cdd0-3dd6-4138-b501-531bd137c3d1/';
const S = {
  K1: ['../pub/K1_tr_panel.jpg', '014/03', '', 'KYGA-07 · HAT AÇIK', 'tr'], K1R: ['../pub/K1_rehber_panel.jpg', '014/03', '', 'KYGA-07 · HAT AÇIK', 'tr'], K1EN: ['../pub/K1_en_panel.jpg', '014/03', '', 'KYGA-07 · LINE OPEN', 'en'],
  K23: [A + 'dfc2909761278939ac5010300b9eb90a.jpg', '014/03', '', 'KYGA-07 · HAT AÇIK'], K23EN: [A + '55c3905634a1e762ce539f6e338cff8c.jpg', '014/03', '', 'KYGA-07 · LINE OPEN'],
  K4: ['../pub/K4_uretim_buyuk.jpg', '014/03', '', 'KYGA-07 · HAT AÇIK'], K6: ['../pub/K6_panel.jpg', '014/05', 'DEVİR', "V.014 devir fişi basıldı · EVRAK'a bırak", null, '#2b2722'],
  K8: ['../pub/K8_amber_panel.jpg', '014/04', 'BELGE', 'olay tutanağı çekmecede', null, '#8a4a12'], K8Y: ['../pub/K8_yesil_panel.jpg', '014/04', 'KARAR', 'tablada · kolu çek, belge gider', null, '#2e6b35'],
  K8A: [A + '5ef15875f64064a0f934dda44a67cd03.jpg', '014/04', 'KAPI', '2 aday kapıda · Elsie, Tobias', null, '#8a4a12'], K8R: [A + 'c09eb730a312ed309bd1154c41728169.jpg', '014/04', 'OLAY', 'KONVOY tutanağı açık', null, '#8a4a12'],
  K9: ['../pub/K9_ayarlar_tr.jpg', '014/03', '', 'KYGA-07 · HAT AÇIK'], KLS: ['../live_k9/8326be8062859861379e06d43831c7b6.jpg', '014/03', '', 'KYGA-07 · HAT AÇIK'],
  K8AR: [A + '5ef15875f64064a0f934dda44a67cd03.jpg', '014/04', 'KAPI', 'Elsie okunuyor · KABUL ya da GERİ ÇEVİR', null, '#8a4a12'],
  OP: [A + '4485d3075a064bfb9f37bf89b87bcdd8.jpg', '014/06', 'RAPOR', 'HEADWATER 02 geri alındı', null, '#26407a'], FIN: [A + '8b52f9c28ae29757104c72de4d1dbdbf.jpg', '046/00', 'HAREKÂT', 'SON RAPOR masada', null, '#2b2722'] }[F];
await Promise.all(['700 19px "Courier Prime"', '400 19px "Courier Prime"', '700 16px "Courier Prime"', '400 20px "Libre Franklin"', '600 20px "Libre Franklin"', '700 20px "Libre Franklin"', '400 20px "Kalam"'].map((f) => document.fonts.load(f)));
const img = await new Promise((res) => { const i = new Image(); i.onload = () => res(i); i.src = S[0]; });
const W = 1920, H = 1080, cv = document.createElement('canvas'); cv.width = W; cv.height = H; const x = cv.getContext('2d', { willReadFrequently: true }); x.drawImage(img, 0, 0, W, H);
const med = (X, Y, w, h) => { const d = x.getImageData(X, Y, w, h).data; const a = [[], [], []]; for (let i = 0; i < d.length; i += 4) { a[0].push(d[i]); a[1].push(d[i + 1]); a[2].push(d[i + 2]); } return a.map((v) => v.sort((p, q) => p - q)[v.length >> 1]); };
const mix = (hex, f) => { const n = parseInt(hex.slice(1), 16); return `rgb(${Math.round(((n >> 16) & 255) * f)},${Math.round(((n >> 8) & 255) * f)},${Math.round((n & 255) * f)})`; };
// ---------- alt teleks şeridi (960 × 44, 19 px) ----------
{ const bg = med(1360, 1032, 60, 20); const f = (0.299 * bg[0] + 0.587 * bg[1] + 0.114 * bg[2]) / 228; const X0 = 480, Y0 = 1021, SW = 960, SH = 44;
  x.fillStyle = `rgb(${bg.join(',')})`; x.fillRect(X0, Y0, SW, SH); x.fillStyle = 'rgba(0,0,0,0.12)'; x.fillRect(X0, Y0 + SH - 2, SW, 2); x.fillStyle = 'rgba(255,255,255,0.18)'; x.fillRect(X0, Y0, SW, 1);
  x.fillStyle = mix('#a49a84', f); for (const px of [X0 + 14, X0 + SW - 14]) for (const py of [Y0 + 10, Y0 + 22, Y0 + 34]) { x.beginPath(); x.arc(px, py, 2.8, 0, 7); x.fill(); }
  let cx = X0 + 40; const by = Y0 + 29; x.textBaseline = 'alphabetic'; x.letterSpacing = '0.5px';
  x.font = '700 19px "Courier Prime"'; x.fillStyle = mix('#6e665a', f); x.fillText(S[1], cx, by); cx += x.measureText(S[1]).width + 22;
  if (S[2]) { x.fillStyle = mix(S[5] || '#2b2722', f); x.fillText(S[2], cx, by); cx += x.measureText(S[2]).width + 16; }
  x.font = (F === 'K9' ? '700' : '400') + ' 19px "Courier Prime"'; x.fillStyle = mix('#2b2722', f); x.fillText(S[3], cx, by); }
// ---------- K1: sayaç etiketleri (26 px yükseklik, 16 px yazı) ----------
if (S[4]) { const L = S[4] === 'en' ? ['SHIFT', 'FUNDS', 'RATIONS', 'RAW MATERIAL', 'FREE REGIONS', 'TRUST'] : ['VARDİYA', 'FON', 'ERZAK', 'HAMMADDE', 'ÖZGÜR BÖLGE', 'GÜVEN'];
  const P = [[522, 659], [670, 807], [817, 954], [963, 1109], [1111, 1253], [1260, 1402]];
  P.forEach(([a, b], i) => { const Y = 530, h = 26, w = b - a; const bg = med(a + 4, 538, Math.min(14, w - 8), 6); const f = (0.299 * bg[0] + 0.587 * bg[1] + 0.114 * bg[2]) / 222;
    x.save(); x.shadowColor = 'rgba(0,0,0,0.45)'; x.shadowBlur = 4; x.shadowOffsetY = 2; x.fillStyle = mix('#e7dec4', f); x.fillRect(a, Y, w, h); x.restore();
    x.strokeStyle = mix('#4a4436', f); x.lineWidth = 1.4; x.strokeRect(a + 2.5, Y + 2.5, w - 5, h - 5); x.fillStyle = mix('#7a715f', f); for (const sx of [a + 8, b - 8]) { x.beginPath(); x.arc(sx, Y + h / 2, 2.2, 0, 7); x.fill(); }
    let fs = 16; x.font = `700 ${fs}px "Courier Prime"`; x.letterSpacing = '0.5px'; const tw = x.measureText(L[i]).width; if (tw > w - 26) { fs = Math.max(13.5, (fs * (w - 26)) / tw); x.font = `700 ${fs}px "Courier Prime"`; }
    x.fillStyle = mix('#26221c', f); x.textAlign = 'center'; x.fillText(L[i], (a + b) / 2, Y + h / 2 + fs * 0.36); x.textAlign = 'left'; }); }

// ---------- K8A okuma pozu: aday kartı elde, büyük ve okunur (örnek içerik) ----------
if (F === 'K8AR') { x.fillStyle = 'rgba(8,8,6,0.58)'; x.fillRect(0, 0, W, 1021);
  const T = (s, X, Y, o = {}) => { x.save(); x.font = `${o.w || 400} ${o.px || 18}px "${o.f || 'Libre Franklin'}"`; x.fillStyle = o.c || '#2b2722'; x.textAlign = o.a || 'left'; x.letterSpacing = (o.ls || 0) + 'px'; x.fillText(s, X, Y); x.restore(); };
  const CX = 470, CY = 150, CW = 700, CH = 640; x.save(); x.translate(CX + CW / 2, CY + CH / 2); x.rotate(-0.012); x.translate(-CW / 2, -CH / 2);
  x.shadowColor = 'rgba(0,0,0,0.6)'; x.shadowBlur = 30; x.shadowOffsetY = 12; x.fillStyle = '#eee6d0'; x.fillRect(0, 0, CW, CH); x.shadowColor = 'transparent';
  x.strokeStyle = 'rgba(70,62,48,0.35)'; x.lineWidth = 1; x.strokeRect(14, 14, CW - 28, CH - 28);
  T('KYGA · ADAY KARTI', 34, 50, { f: 'Courier Prime', w: 700, px: 15, c: '#6e665a', ls: 2 }); T('V.014 · kapı', CW - 34, 50, { f: 'Courier Prime', w: 700, px: 15, c: '#6e665a', a: 'right', ls: 1 });
  x.fillStyle = '#2b2722'; x.fillRect(34, 62, CW - 68, 2);
  // portre (yer tutucu: sepya siluet)
  { const px = 34, py = 84, pw = 150, ph = 186; x.fillStyle = '#d8cdb2'; x.fillRect(px, py, pw, ph); const g = x.createLinearGradient(0, py, 0, py + ph); g.addColorStop(0, '#b9a98a'); g.addColorStop(1, '#8f7f63'); x.fillStyle = g; x.fillRect(px + 8, py + 8, pw - 16, ph - 16);
    x.fillStyle = '#5a4c38'; x.beginPath(); x.arc(px + pw / 2, py + 78, 34, 0, 7); x.fill(); x.beginPath(); x.ellipse(px + pw / 2, py + ph - 8, 58, 62, 0, Math.PI, 0); x.fill(); x.fillStyle = 'rgba(255,255,255,0.08)'; x.fillRect(px + 8, py + 8, pw - 16, 30);
    x.fillStyle = '#2b2722'; for (const [a, b] of [[px, py], [px + pw - 14, py], [px, py + ph - 14], [px + pw - 14, py + ph - 14]]) x.fillRect(a, b, 14, 14); }
  T('ELSIE', 210, 122, { f: 'Courier Prime', w: 700, px: 40, c: '#22201c', ls: 2 }); T('Eczacı', 212, 156, { px: 22, w: 600, c: '#3a352c' });
  T('CAN 2/2  ·  HAR 3  ·  GÜÇ 1', 212, 192, { f: 'Courier Prime', w: 700, px: 18, c: '#3a352c' });
  T('örnek içerik', 212, 226, { f: 'Kalam', px: 18, c: '#8a5e2e' });
  // KADEME
  T('KADEME', 34, 314, { f: 'Courier Prime', w: 700, px: 15, c: '#6e665a', ls: 2 }); ['Kefilli', 'Kayıtsız', 'Şüpheli'].forEach((k, i) => { const bx = 34 + i * 214, by = 326, bw = 200, bh = 50; const on = i === 1;
    x.strokeStyle = '#2b2722'; x.lineWidth = 2; x.strokeRect(bx, by, bw, bh); if (on) { x.fillStyle = 'rgba(38,64,122,0.16)'; x.fillRect(bx + 3, by + 3, bw - 6, bh - 6); x.save(); x.strokeStyle = '#26407a'; x.lineWidth = 4; x.beginPath(); x.moveTo(bx + 18, by + 26); x.lineTo(bx + 30, by + 38); x.lineTo(bx + 50, by + 14); x.stroke(); x.restore(); }
    T(k, bx + (on ? 64 : bw / 2), by + 33, { px: 20, w: on ? 700 : 500, c: on ? '#26407a' : '#5a5348', a: on ? 'left' : 'center' }); });
  const row = (lab, val, y, c) => { T(lab, 34, y, { f: 'Courier Prime', w: 700, px: 15, c: '#6e665a', ls: 2 }); T(val, 170, y, { px: 20, w: 500, c: c || '#2b2722' }); x.fillStyle = 'rgba(70,62,48,0.25)'; x.fillRect(34, y + 14, CW - 68, 1); };
  row('NEDEN', 'WAYPOINT hattından yürüyerek geldi; ilaç çantası var.', 430); row('GETİRİ', '+1 ilaç kiti · yatanların iyileşmesi +1', 484); row('BEDEL', 'erzak −0,5 / vardiya · 1 yatak', 538);
  T('Kefil yok: kapıdaki fişte de yazar. Karar damgayla verilir.', 34, 596, { px: 18, c: '#5a5348' });
  x.restore();
  // damgalar (sağda, tezgâhtaki iki yuva)
  const stamp = (X, Y, label, sub, col, ink) => { x.save(); x.shadowColor = 'rgba(0,0,0,0.5)'; x.shadowBlur = 14; x.shadowOffsetY = 6; x.fillStyle = col; x.fillRect(X, Y, 300, 92); x.restore(); x.strokeStyle = 'rgba(255,255,255,0.35)'; x.lineWidth = 2; x.strokeRect(X + 6, Y + 6, 288, 80);
    T(label, X + 150, Y + 48, { f: 'Courier Prime', w: 700, px: 30, c: ink, a: 'center', ls: 3 }); T(sub, X + 150, Y + 74, { px: 17, w: 600, c: ink, a: 'center' }); };
  stamp(1250, 300, 'KABUL', 'karta bas · BOŞTA destesine', '#2C4C8E', '#EEF1F6'); stamp(1250, 420, 'GERİ ÇEVİR', 'fişe bas · gönderilir', '#2b2722', '#EDE6D6');
  T('kapı fişi: YER VAR 8/10', 1400, 560, { f: 'Courier Prime', w: 700, px: 18, c: '#E9E0C6', a: 'center' }); T('sağ tık / ESC: kartı bırak', 1400, 592, { px: 17, c: '#CFC4AC', a: 'center' }); }
document.body.appendChild(cv); window.__done = true;
