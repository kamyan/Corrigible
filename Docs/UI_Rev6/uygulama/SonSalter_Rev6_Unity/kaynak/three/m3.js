// M3 · Menüden masaya geçiş (kapı yok): kart saate → sahanlık ışıkları söner → kararma → masa lambası (K1).
const W = 1920, H = 1080; const q = new URLSearchParams(location.search); const LG = q.get('lang') || 'tr'; const T = (tr, en) => (LG === 'en' ? en : tr);
await Promise.all(['600 20px "IBM Plex Mono"', '400 20px "IBM Plex Mono"', '700 20px "Courier Prime"', '400 20px "Kalam"', '800 40px "Big Shoulders Stencil Display"'].map((f) => document.fonts.load(f)));
const load = (s) => new Promise((res) => { const i = new Image(); i.onload = () => res(i); i.src = s; });
const [m0, m2, k1] = await Promise.all([load(LG === 'en' ? '../pub/M0_rev_en.jpg' : '../pub/M0_rev_tr.jpg'), load('../st/m2_plain.jpg'), load('../pub/K1_tr_panel.jpg')]);
const cv = document.createElement('canvas'); cv.width = W; cv.height = H; const x = cv.getContext('2d'); x.fillStyle = '#0E0D0B'; x.fillRect(0, 0, W, H);
const txt = (s, X, Y, o = {}) => { x.save(); x.font = `${o.w || 400} ${o.px || 18}px "${o.f || 'IBM Plex Mono'}"`; x.fillStyle = o.c || '#EDE6D6'; x.textAlign = o.a || 'left'; x.letterSpacing = (o.ls || 0) + 'px'; x.globalAlpha = o.al ?? 1; x.fillText(s, X, Y); x.restore(); };
txt(T('MENÜ → MASA · KAPI YERİNE GEÇİŞ', 'MENU → DESK · TRANSITION WITHOUT THE DOOR'), 60, 38, { w: 600, px: 18, ls: 3, c: '#C9A86A' });
txt(T('toplam ≈ 2 sn · tek tık, kesme yok', 'about 2 s · one click, no cut'), 1860, 38, { px: 16, c: '#8C8475', a: 'right' });
const PW = 860, PH = 484; const pos = [[60, 56], [1000, 56], [60, 564], [1000, 564]];
const panel = (i, draw, num, title, time, note) => { const [X, Y] = pos[i]; x.save(); x.beginPath(); x.rect(X, Y, PW, PH); x.clip(); draw(X, Y); x.restore();
  const g = x.createLinearGradient(0, Y + PH - 86, 0, Y + PH); g.addColorStop(0, 'rgba(10,9,7,0)'); g.addColorStop(1, 'rgba(10,9,7,0.92)'); x.fillStyle = g; x.fillRect(X, Y + PH - 86, PW, 86);
  x.strokeStyle = '#3A352C'; x.lineWidth = 2; x.strokeRect(X + 1, Y + 1, PW - 2, PH - 2);
  x.fillStyle = '#C9A86A'; x.fillRect(X + 18, Y + PH - 50, 34, 34); txt(String(num), X + 35, Y + PH - 25, { f: 'Courier Prime', w: 700, px: 24, c: '#141210', a: 'center' });
  txt(title, X + 66, Y + PH - 26, { f: 'Courier Prime', w: 700, px: 22, c: '#F1EADB', ls: 1 }); txt(time, X + PW - 18, Y + PH - 26, { w: 600, px: 17, c: '#C9A86A', a: 'right' });
  if (note) txt(note, X + 66, Y + PH - 58, { f: 'Kalam', px: 18, c: '#E2C58E' }); };
// 1 · kart saate
panel(0, (X, Y) => { x.drawImage(m2, X, Y, PW, PH); x.save(); x.strokeStyle = '#E2C58E'; x.lineWidth = 3; x.setLineDash([9, 7]); x.beginPath(); x.moveTo(X + 262, Y + 170); x.quadraticCurveTo(X + 300, Y + 60, X + 430, Y + 250); x.stroke(); x.setLineDash([]); x.fillStyle = '#E2C58E'; x.beginPath(); x.moveTo(X + 438, Y + 264); x.lineTo(X + 418, Y + 248); x.lineTo(X + 436, Y + 240); x.fill(); x.restore(); },
  1, T('KART SAATE BASILIR', 'CARD IS PUNCHED'), '0,0 s', T('zımba sesi · ibre bir dakika atlar', 'punch sound · the hand jumps a minute'));
// 2 · ışıklar söner (başlık lekesi en son)
panel(1, (X, Y) => { x.drawImage(m0, X, Y, PW, PH); const o = document.createElement('canvas'); o.width = PW; o.height = PH; const c = o.getContext('2d'); c.fillStyle = 'rgba(3,3,4,0.84)'; c.fillRect(0, 0, PW, PH);
  c.globalCompositeOperation = 'destination-out'; const cx = PW * 0.5, cy = 70; const g = c.createRadialGradient(cx, cy, 20, cx, cy * 1.6, 230); g.addColorStop(0, 'rgba(0,0,0,0.92)'); g.addColorStop(0.5, 'rgba(0,0,0,0.55)'); g.addColorStop(1, 'rgba(0,0,0,0)'); c.fillStyle = g; c.fillRect(0, 0, PW, PH); x.drawImage(o, X, Y); },
  2, T('ZİL ÇALAR, IŞIKLAR SÖNER', 'BELL RINGS, LIGHTS GO OUT'), '0,6 s', T('önce sağ, sonra sol lamba · başlık lekesi en son', 'right lamp, then left · title spot last'));
// 3 · kararma
panel(2, (X, Y) => { x.fillStyle = '#050505'; x.fillRect(X, Y, PW, PH); const im = x.getImageData(X, Y, PW, PH); for (let i = 0; i < im.data.length; i += 4) { const n = Math.random() * 16; im.data[i] += n; im.data[i + 1] += n; im.data[i + 2] += n; } x.putImageData(im, X, Y);
  txt(T('SON ŞALTER', 'CORRIGIBLE'), X + PW / 2, Y + PH / 2 - 10, { f: 'Big Shoulders Stencil Display', w: 800, px: 64, c: '#EDE6D6', a: 'center', al: 0.07, ls: 2 }); txt('· · ·', X + PW / 2, Y + PH / 2 + 50, { w: 600, px: 22, c: '#8C8475', a: 'center', al: 0.6 }); },
  3, T('KARARMA', 'BLACKOUT'), '1,2 s', T('jeneratör uğultusu · tek nefeslik sessizlik', 'generator hum · one breath of silence'));
// 4 · masa lambası
panel(3, (X, Y) => { x.drawImage(k1, X, Y, PW, PH); const lx = X + PW * 0.6, ly = Y + PH * 0.5; const g = x.createRadialGradient(lx, ly, 60, lx, ly, PW * 0.68); g.addColorStop(0, 'rgba(0,0,0,0)'); g.addColorStop(0.55, 'rgba(0,0,0,0.35)'); g.addColorStop(1, 'rgba(0,0,0,0.82)'); x.fillStyle = g; x.fillRect(X, Y, PW, PH); },
  4, T('MASA LAMBASI YANAR → K1', 'DESK LAMP ON → K1'), '1,8 s', T('vardiya burada başlar', 'the shift starts here'));
for (const [X, Y] of [[60 + PW, 56 + PH / 2], [60 + PW, 564 + PH / 2]]) { x.fillStyle = '#C9A86A'; x.beginPath(); x.moveTo(X + 30, Y - 12); x.lineTo(X + 54, Y); x.lineTo(X + 30, Y + 12); x.fill(); x.fillRect(X + 14, Y - 2, 18, 4); }
{ const X = 1000 + PW / 2, Y = 56 + PH; x.strokeStyle = '#C9A86A'; x.lineWidth = 3; x.beginPath(); x.moveTo(X, Y + 4); x.lineTo(X, Y + 12); x.lineTo(60 + PW / 2, Y + 12); x.lineTo(60 + PW / 2, Y + 20); x.stroke(); }
document.body.appendChild(cv); window.__done = true;
