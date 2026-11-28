// Baskın ekranları · çelik arayüz (R01–R10): R02 yerleşimi (raid_tokens layout1080) ekran varyantlarıyla.
// Sol sütun 16..408, sağ sütun 1512/1528..1904, ekip kartları y 920. Metin TR; EN için L(tr,en).
export function drawUI(x, k, U, ui, LG = 'tr') {
  const T = (v) => (v && v.tr !== undefined ? v[LG] : v); const C = U.c; const rects = [];
  const tx = (s, X, Y, o = {}) => k.text(T(s), X, Y, { f: o.f || U.body, w: o.w || 600, px: o.px || 18, c: o.c || C.ink, a: o.a, ls: o.ls, al: o.al });
  const head = (s, X, Y, o = {}) => k.text(T(s).toLocaleUpperCase('tr'), X, Y, { f: o.f || U.head, w: o.w || U.headW || 600, px: o.px || 14, c: o.c || C.mute, ls: o.ls ?? U.headLs ?? 2, a: o.a });
  const panel = (X, Y, w, h, o = {}) => { U.panel(x, X, Y, w, h, o); rects.push([X, Y, w, h, o]); };
  const pips = (X, Y, h, col, o = {}) => { const s = o.s || 13, g = o.g || 4; for (let i = 0; i < h[1]; i++) { if (i < h[0]) k.fill(X + i * (s + g), Y, s, s, col); else if (o.wound && i === h[0]) { k.fill(X + i * (s + g), Y, s, s, 'rgba(239,75,60,0.35)'); k.rect(X + i * (s + g), Y, s, s, C.ai, 2); } else k.rect(X + i * (s + g), Y, s, s, o.empty || C.ai, 2); } return X + h[1] * (s + g); };
  const shield = (X, Y, col, s = 13) => { x.save(); x.fillStyle = col; x.beginPath(); x.moveTo(X, Y); x.lineTo(X + s, Y); x.lineTo(X + s, Y + s * 0.55); x.quadraticCurveTo(X + s, Y + s * 1.05, X + s / 2, Y + s * 1.2); x.quadraticCurveTo(X, Y + s * 1.05, X, Y + s * 0.55); x.closePath(); x.fill(); x.restore(); };
  const brief = (X, Y, col, s = 15) => { x.save(); x.strokeStyle = col; x.fillStyle = col; x.lineWidth = 1.8; x.strokeRect(X + s * 0.32, Y, s * 0.36, s * 0.2); x.fillRect(X, Y + s * 0.2, s, s * 0.62); x.restore(); };
  const keycap = (s, X, Y, o = {}) => { const w = Math.max(22, k.meas(s, { f: U.mono, px: 14, w: 700 }) + 12); U.key(x, X, Y, w, 22, o); k.text(s, X + w / 2, Y + 16, { f: U.mono, px: 14, w: 700, c: o.c || C.mute, a: 'center' }); return w; };
  const civ = (X, Y, r, col) => { k.circle(X, Y, r, col, 2.5); k.line([[X - r * 0.6, Y], [X + r * 0.6, Y]], col, 2.5); k.line([[X, Y - r * 0.6], [X, Y + r * 0.6]], col, 2.5); };
  const warn = (X, Y, s, col) => { x.save(); x.fillStyle = col; x.strokeStyle = '#16130F'; x.lineWidth = 1.5; x.beginPath(); x.moveTo(X + s / 2, Y); x.lineTo(X + s, Y + s * 0.9); x.lineTo(X, Y + s * 0.9); x.closePath(); x.fill(); x.stroke(); x.fillStyle = '#16130F'; x.fillRect(X + s / 2 - 1.2, Y + s * 0.3, 2.4, s * 0.32); x.fillRect(X + s / 2 - 1.2, Y + s * 0.7, 2.4, 2.4); x.restore(); };
  const lock = (X, Y, col, s = 14) => { x.save(); x.strokeStyle = col; x.fillStyle = col; x.lineWidth = 2; x.beginPath(); x.arc(X + s / 2, Y + s * 0.42, s * 0.3, Math.PI, 0); x.stroke(); x.fillRect(X + 1, Y + s * 0.42, s - 2, s * 0.58); x.restore(); };
  const relayIc = (X, Y, col) => { x.save(); x.fillStyle = col; x.fillRect(X, Y + 7, 18, 9); x.fillRect(X + 3, Y, 2, 8); x.fillRect(X + 12, Y + 2, 2, 6); x.restore(); };
  const strike = (X, Y, w, col) => k.line([[X, Y], [X + w, Y]], col, 1.8, { cap: 'butt' });
  const wrapTx = (s, X, Y, maxW, o = {}) => { const lines = k.wrap(T(s), maxW, { f: o.f || U.body, px: o.px || 18, w: o.w || 500 }); lines.forEach((ln, i) => tx(ln, X, Y + i * (o.lh || 24), o)); return lines.length; };
  // ---------- görev formu ----------
  let missionBottom = 320;
  { const m = ui.mission; const X = 16, Y = 16, w = 392; let cy = 236; const hasHw = !!m.hw, hasFoot = !!m.foot; let h = cy + (hasHw ? 30 : 0) + (hasFoot ? 38 : 4) + (m.cargo ? 52 : 0) + 10; if (!hasHw && !hasFoot) h = 232;
    panel(X, Y, w, h, { accent: U.accentTop }); missionBottom = Y + h;
    head(m.turnHead || { tr: 'Tur', en: 'Turn' }, X + 20, Y + 36);
    { const ch = m.chip || { kind: 'ok', t: { tr: 'SIRA SENDE', en: 'YOUR MOVE' } }; const t = T(ch.t); const cw = Math.max(152, k.meas(t, { f: U.mono, px: 15, w: 700, ls: 1.5 }) + 44); const cx = X + w - 18 - cw;
      const col = ch.kind === 'ai' ? C.ai : ch.kind === 'mute' ? C.ink2 : C.ok; U.chip(x, cx, Y + 18, cw, 30, ch.kind === 'ok' ? C.okBg : ch.kind === 'ai' ? 'rgba(239,75,60,0.12)' : 'rgba(255,255,255,0.05)', col);
      x.save(); x.fillStyle = col; if (ch.kind === 'ai') { x.translate(cx + 18, Y + 33); x.rotate(Math.PI / 4); x.fillRect(-5, -5, 10, 10); } else if (ch.kind === 'mute') x.fillRect(cx + 13, Y + 28, 10, 10); else { x.beginPath(); x.arc(cx + 18, Y + 33, 5, 0, 7); x.fill(); } x.restore();
      tx(t, cx + 32, Y + 39, { f: U.mono, w: 700, px: 15, c: col, ls: 1.5 }); }
    const N = m.turns, n = m.turn, big = N > 6; tx(`${n}/${N}`, X + 20, Y + 98, { f: U.big, w: 700, px: big ? 34 : 40, c: C.ink }); tx({ tr: 'SON 2 TUR', en: 'LAST 2 TURNS' }, X + w - 18, Y + 64, { f: U.mono, w: 700, px: 14, c: C.ai, ls: 1, a: 'right' });
    const cs = big ? 24 : 36, step = big ? 28 : 45, x0 = big ? X + 104 : X + 108;
    for (let i = 1; i <= N; i++) { const bx = x0 + (i - 1) * step, by = Y + 72 + (big ? 6 : 0); let st = i < n ? 'done' : i === n ? 'cur' : i > N - 2 ? 'last' : 'next'; if (i === n && m.lastRed) st = 'curLast';
      if (st === 'done') { x.save(); x.strokeStyle = C.off; x.lineWidth = 1.5; x.strokeRect(bx + 0.75, by + 0.75, cs - 1.5, cs - 1.5); x.restore(); } else if (st === 'curLast') { k.fill(bx, by, cs, cs, C.ai); } else U.cell(x, bx, by, cs, cs, st);
      tx(String(i), bx + cs / 2, by + cs / 2 + (big ? 5 : 7), { f: U.mono, w: 700, px: big ? 14 : 16, c: st === 'cur' ? C.curInk : st === 'curLast' ? '#fff' : st === 'done' ? C.off : st === 'last' ? C.ai : C.walk, a: 'center' }); }
    if (m.stamp) { x.save(); x.translate(X + 262, Y + 82); x.rotate(-0.1); x.strokeStyle = C.ai; x.lineWidth = 2.5; x.fillStyle = 'rgba(24,26,28,0.88)'; x.fillRect(-74, -19, 148, 38); x.strokeRect(-74, -19, 148, 38); x.lineWidth = 1.2; x.strokeRect(-69, -14, 138, 28); k.text(T(m.stamp), 0, 8, { f: U.mono, w: 700, px: 20, c: C.ai, a: 'center', ls: 2 }); x.restore(); }
    k.line([[X + 20, Y + 128], [X + w - 20, Y + 128]], C.rule, 1.5);
    { const t0 = T(m.roomChip || ''); const cw0 = m.roomChip ? k.meas(t0, { f: U.mono, px: 14, w: 700 }) + 24 : 0; const fits = k.meas(T(m.room).toLocaleUpperCase('tr'), { f: U.head, px: 14, w: U.headW || 600, ls: 1.5 }) + cw0 + 12 <= w - 38; head(m.room, X + 20, Y + 158, { px: 14, ls: fits ? 1.5 : 0.4 }); }
    if (m.roomChip) { const t = T(m.roomChip); const cw = k.meas(t, { f: U.mono, px: 14, w: 700 }) + 24; U.chip(x, X + w - 18 - cw, Y + 140, cw, 28, 'transparent', C.mute); tx(t, X + w - 18 - cw / 2, Y + 159, { f: U.mono, w: 700, px: 14, c: C.ink2, a: 'center' }); }
    k.line([[X + 22, Y + 192], [X + 44, Y + 192]], C.ink, 3); k.arrowHead(X + 48, Y + 192, 0, C.ink, 12); tx(m.obj, X + 62, Y + 199, { px: 21, w: 600 }); tx(m.objSub, X + 62, Y + 223, { px: 16, w: 500, c: C.ink2 });
    if (hasHw) { warn(X + 20, Y + cy - 2, 22, C.obj); tx(m.hw.t, X + 52, Y + cy + 19, { px: 19, w: 600 }); const pw = m.hw.hp[1] * 17; head({ tr: 'CAN', en: 'HP' }, X + w - 26 - pw - 8, Y + cy + 18, { px: 14, ls: 1, a: 'right' }); pips(X + w - 22 - pw, Y + cy + 7, m.hw.hp, C.ai); cy += 30; }
    if (hasFoot) { k.line([[X + 20, Y + cy], [X + w - 20, Y + cy]], C.rule, 1); const fy = Y + cy + 23; k.circle(X + 29, fy - 6, 8, C.ink2, 2); k.line([[X + 25, fy - 6], [X + 28, fy - 2], [X + 34, fy - 10]], C.ink2, 2);
      tx(`${T({ tr: 'GÜVEN', en: 'TRUST' })} ${m.foot.trust}`, X + 44, fy, { f: U.mono, w: 700, px: 15, c: C.ink });
      if (m.foot.relay) { relayIc(X + 168, fy - 15, C.ink2); tx({ tr: 'RÖLE', en: 'RELAY' }, X + 194, fy, { f: U.mono, w: 700, px: 15, c: C.ink2 }); pips(X + 250, fy - 12, m.foot.relay, C.ok, { empty: C.mute }); }
      else { civ(X + 168, fy - 6, 8, C.civ); tx(`${T({ tr: 'SİVİL SUNUCU', en: 'CIVIL SERVER' })} ${m.foot.civ}`, X + 184, fy, { f: U.mono, w: 700, px: 15, c: C.civ }); } cy += 38; }
    if (m.cargo) { const lines = k.wrap(T(m.cargo), w - 40, { f: U.mono, px: 14, w: 500 }); lines.forEach((ln, i) => { if (i === 0) { const hw = k.text('YÜKTE:', X + 20, Y + cy + 22, { f: U.mono, px: 14, w: 700, c: C.obj }); } tx(i === 0 ? ln.replace(/^YÜKTE:\s*/, '') : ln, X + 20 + (i === 0 ? 62 : 0), Y + cy + 22 + i * 20, { f: U.mono, px: 14, w: 500, c: C.ink2 }); }); } }
  // ---------- yetenek kartı ----------
  if (ui.ability) { const a = ui.ability; const X = 16, Y = a.y ?? Math.max(372, missionBottom + 32), w = 392; const nb = a.buttons ? 1 : 0; const h = 76 + a.rows.length * 56 + (nb ? 48 : 0) + 4; panel(X, Y, w, h, { sel: true });
    U.disc(x, X + 34, Y + 34, 18, a.k); tx(a.title, X + 62, Y + 34, { px: 20, w: 700 }); head({ tr: 'SEÇİLİ · 1-4 ile değiştir', en: 'SELECTED · 1-4 to switch' }, X + 62, Y + 56, { px: 14, ls: 1, f: U.mono });
    a.rows.forEach(([nm, key, inf, st, ic], i) => { const ry = Y + 76 + i * 56; U.row(x, X + 14, ry, w - 28, 48, st === 'used' ? '' : st); const col = st === 'off' || st === 'used' ? C.off : C.ink; const fw = st === 'on' ? 700 : 600;
      tx(ic || '⚡', X + 34, ry + 31, { px: 15, w: 700, c: st === 'on' ? C.ok : st === 'off' || st === 'used' ? C.off : C.ink2, a: 'center' }); const nmT = T(nm); tx(nmT, X + 52, ry + 31, { px: 19, w: fw, c: col }); const nw = k.meas(nmT, { f: U.body, px: 19, w: fw }); if (st === 'used') strike(X + 50, ry + 25, nw + 4, C.off);
      if (key) keycap(key, X + 52 + nw + 10, ry + 13, { c: st === 'off' ? C.off : C.mute });
      const lines = k.wrap(T(inf), 150, { f: U.body, px: 14, w: 500 }); lines.forEach((ln, j) => tx(ln, X + w - 26, ry + (lines.length > 1 ? 22 + j * 17 : 30), { px: 14, w: 500, c: st === 'off' || st === 'used' ? C.off : C.ink2, a: 'right' })); });
    if (a.buttons) a.buttons.forEach((s, i) => { const bx = X + 14 + i * 186, by = Y + 76 + a.rows.length * 56 + 4; U.row(x, bx, by, 178, 40, 'off'); tx(s, bx + 89, by + 26, { px: 15, w: 600, c: C.off, a: 'center' }); }); }
  // ---------- saha günlüğü ----------
  if (ui.log) { const X = 16, Y = ui.log.y ?? 760, w = 392; const L2 = []; for (const [s, st] of ui.log.lines) { const ls = k.wrap(T(s), w - 40, { f: U.mono, px: 15, w: st === 'now' ? 700 : 500 }); ls.forEach((ln, i) => L2.push([ln, st, i === 0])); } const h = 52 + L2.length * 22 + 8; panel(X, Y, w, h, {});
    head({ tr: 'Saha günlüğü', en: 'Field log' }, X + 18, Y + 30, { px: 14, f: U.mono }); keycap('L', X + w - 44, Y + 12);
    L2.forEach(([ln, st], i) => { const yy = Y + 58 + i * 22; const c = st === 'now' ? C.ink : st === 'done' ? C.off : C.ink2; const ww = tx(ln, X + 18, yy, { f: U.mono, w: st === 'now' ? 700 : 500, px: 15, c }); if (st === 'done') strike(X + 16, yy - 5, k.meas(ln, { f: U.mono, px: 15, w: 500 }) + 4, C.off); }); }
  // ---------- sağ üst düğmeler ----------
  { const lk = ui.locked; const btn = (X, Y, w, h, s, key, col, badge) => { panel(X, Y, w, h, { small: true }); let tx0 = X + 14; if (lk) { lock(X + 12, Y + 17, C.mute); tx0 = X + 32; } tx(s, tx0, Y + 32, { px: 15, w: 700, c: lk ? C.mute : col, f: U.btnFont }); if (key) keycap(key, X + w - 34, Y + 14);
      if (badge) { x.save(); x.fillStyle = C.ai; x.beginPath(); x.arc(X + w - 6, Y + 4, 11, 0, 7); x.fill(); x.restore(); tx(String(badge), X + w - 6, Y + 9, { px: 14, w: 700, c: '#fff', a: 'center' }); } };
    btn(1512, 16, 120, 50, { tr: 'TELSİZ', en: 'RADIO' }, 'L', C.ink, ui.radio); btn(1638, 16, 136, 50, { tr: 'KURALLAR', en: 'RULES' }, '?', C.ink); btn(1780, 16, 124, 50, { tr: 'GERİ ÇEKİL', en: 'RETREAT' }, null, C.ai); }
  // ---------- konum kartı ----------
  { const l = ui.loc; const X = 1528, Y = 76, w = 376; const nt = l.note ? 24 : 0; const h = l.boxes ? 250 + nt : 184; panel(X, Y, w, h, {});
    const hw0 = head(l.head, X + 18, Y + 30, { px: 14, f: U.mono }); if (hw0 < w - 110) head('1:50', X + w - 18, Y + 30, { px: 14, f: U.mono, a: 'right' }); k.line([[X + 18, Y + 42], [X + w - 18, Y + 42]], C.rule, 1);
    tx(l.facility, X + 18, Y + 74, { px: 22, w: 700, f: U.title }); tx(l.room, X + 18, Y + 102, { px: 18, w: 500, c: C.ink2 });
    tx(l.ai || 'VERITY', X + 18, Y + 132, { f: U.mono, w: 700, px: 17, c: C.ai, ls: 2 }); U.chip(x, X + w - 158, Y + 114, 140, 26, 'transparent', C.walk); tx({ tr: 'ASLI GİBİDİR', en: 'CERTIFIED COPY' }, X + w - 88, Y + 132, { f: U.mono, w: 700, px: 14, c: C.walk, a: 'center' });
    if (l.note) head(l.note, X + 18, Y + 158, { px: 14, f: U.mono, ls: 1, c: C.ink2 });
    if (l.boxes) l.boxes.forEach(([n, s, st], i) => { const bx = X + 18 + i * 116, by = Y + 148 + nt; U.cell(x, bx, by, 104, 36, st === 'passed' ? 'logged' : st); tx(n, bx + 52, by + 24, { f: U.mono, w: 700, px: 16, c: st === 'here' ? C.hereInk : st === 'passed' ? C.mute : C.walk, a: 'center' }); tx(s, bx + 52, by + 56, { f: U.mono, w: 700, px: 14, c: st === 'passed' ? C.mute : C.walk, a: 'center' }); });
    tx(`${T({ tr: 'Ölçek', en: 'Scale' })} 1:50 · V.014`, X + 18, Y + h - 16, { f: U.mono, w: 500, px: 14, c: C.mute }); }
  // ---------- inceleme kartı ----------
  if (ui.inspect) { const s = ui.inspect; const X = 1528, Y = s.y ?? 742, w = 376; let h = 54 + s.lines.length * 28 + 44; panel(X, Y, w, h, {});
    if (s.icon === 'wrench') { U.wrench(x, X + 26, Y + 26, C.ai); } tx(s.title, X + (s.icon ? 42 : 18), Y + 32, { f: U.mono, w: 700, px: 17, c: s.titleC === 'ai' ? C.ai : C.ink, ls: 1.5 });
    s.lines.forEach((ln, i) => { const yy = Y + 64 + i * 28; if (ln.pips) { head({ tr: 'CAN', en: 'HP' }, X + 18, yy, { px: 14, ls: 1 }); const e = pips(X + 60, yy - 12, ln.pips[0], C.ai); k.line([[e + 6, yy - 6], [e + 22, yy - 6]], C.ink2, 2); k.arrowHead(e + 26, yy - 6, 0, C.ink2, 8); pips(e + 34, yy - 12, ln.pips[1], C.ai); }
      else tx(ln.t, X + 18, yy, { px: ln.px || (i === 0 ? 18 : 16), w: 500, c: ln.c === 'ink2' ? C.ink2 : C.ink }); });
    const fy = Y + h - 40; k.line([[X + 18, fy], [X + w - 18, fy]], C.rule, 1); tx(s.hint, X + 18, fy + 24, { f: U.mono, w: 500, px: 14, c: C.mute }); }
  // ---------- rehber notu ----------
  if (ui.guide) { const g = ui.guide; const X = 1528, Y = g.y ?? 450, w = 376; const lines = k.wrap(T(g.text), w - 40, { f: U.body, px: 17, w: 500 }); const h = 96 + lines.length * 25 + 46; panel(X, Y, w, h, {});
    k.fill(X, Y + 8, 5, h - 16, '#F5D646'); head({ tr: 'Rehber', en: 'Guide' }, X + 20, Y + 30, { px: 14, f: U.mono }); head(g.step, X + w - 18, Y + 30, { px: 14, f: U.mono, c: '#F5D646', a: 'right' });
    tx(g.title, X + 20, Y + 62, { f: U.mono, w: 700, px: 18, c: C.ink, ls: 1.5 }); lines.forEach((ln, i) => tx(ln, X + 20, Y + 94 + i * 25, { px: 17, w: 500, c: C.ink2 }));
    const by = Y + h - 22; g.actions.forEach(([s, al], i) => { const t = T(s); const ww = k.meas(t, { f: U.body, px: 17, w: 700 }); const bx = al === 'right' ? X + w - 20 - ww : X + 20; tx(t, bx, by, { px: 17, w: 700, c: i === 0 ? '#F5D646' : C.ink2 }); k.line([[bx, by + 5], [bx + ww, by + 5]], i === 0 ? '#F5D646' : C.ink2, 1.5); }); }
  // ---------- son tur onayı ----------
  if (ui.confirm) { const c = ui.confirm; const X = 1528, Y = c.y ?? 770, w = 376; const parts = T(c.text); const lines = k.wrap(parts, w - 36, { f: U.body, px: 17, w: 500 }); const h = 56 + lines.length * 24 + 68; panel(X, Y, w, h, { sel: false });
    k.fill(X, Y + 8, 5, h - 16, C.ai); head({ tr: 'Son tur', en: 'Last turn' }, X + 20, Y + 30, { px: 15, f: U.mono, c: C.ai }); head({ tr: 'onay', en: 'confirm' }, X + w - 18, Y + 30, { px: 14, f: U.mono, a: 'right' });
    lines.forEach((ln, i) => { const yy = Y + 60 + i * 24; const bi = c.bold ? ln.indexOf(T(c.bold)) : -1; if (bi >= 0) { const pre = ln.slice(0, bi); const pw = tx(pre, X + 20, yy, { px: 17, w: 500, c: C.ink2 }); tx(T(c.bold) + ln.slice(bi + T(c.bold).length), X + 20 + pw, yy, { px: 17, w: 700, c: C.ink }); } else tx(ln, X + 20, yy, { px: 17, w: 500, c: C.ink2 }); });
    const by = Y + h - 58; U.go(x, X + 16, by, 168, 44); tx({ tr: 'EMRİ İLET', en: 'SEND ORDER' }, X + 100, by + 29, { px: 17, w: 700, c: C.goInk, a: 'center' });
    panel(X + 192, by, 168, 44, { small: true }); tx({ tr: 'Vazgeç', en: 'Cancel' }, X + 216, by + 29, { px: 17, w: 600 }); keycap('Esc', X + 300, by + 11); }
  // ---------- ekip kartları ----------
  ui.team.forEach((t, i) => { const X = 16 + i * 312, Y = 920, w = 300, h = 146; panel(X, Y, w, h, { sel: t.sel, card: true }); if (t.stamp) { x.save(); x.strokeStyle = C.ai; x.lineWidth = 2; x.strokeRect(X + 1, Y + 1, w - 2, h - 2); x.restore(); }
    U.disc(x, X + 34, Y + 36, 19, t.k); tx(t.n, X + 62, Y + 34, { px: 21, w: 700 }); let ry = Y + 55;
    if (t.load) { brief(X + 62, Y + 42, C.obj, 14); tx({ tr: 'YÜK', en: 'LOAD' }, X + 82, Y + 54, { f: U.mono, px: 14, w: 700, c: C.obj }); ry = Y + 74; tx(t.role, X + 120, Y + 54, { px: 15, w: 500, c: C.ink2 }); } else tx(t.role, X + 62, ry, { px: 15, w: 500, c: C.ink2 });
    keycap(String(i + 1), X + w - 38, Y + 14);
    head({ tr: 'CAN', en: 'HP' }, X + 18, Y + 86, { px: 14, ls: 1 }); let px = pips(X + 56, Y + 75, t.hp, C.hp, { wound: t.wound }); if (t.armor) shield(px + 4, Y + 74, C.ink2, 13);
    if (!t.dog) { tx(`${T({ tr: 'HAR', en: 'MOV' })} ${t.mov}`, X + 170, Y + 87, { f: U.mono, w: 700, px: 14, c: C.ink2 }); tx(`${T({ tr: 'GÜÇ', en: 'POW' })} ${t.pow}`, X + 234, Y + 87, { f: U.mono, w: 700, px: 14, c: C.ink2 }); }
    tx(t.kit, X + 18, Y + 114, { px: 15, w: 500, c: C.ink2 });
    if (!t.dog) [[{ tr: 'HAREKET', en: 'MOVE' }, t.usedMove], [{ tr: 'YETENEK', en: 'ABILITY' }, t.usedAbil]].forEach(([s0, used], j) => { const s = T(s0); const bw = k.meas(s, { f: U.mono, px: 14, w: 700 }) + 18; const bx = X + 18 + j * 102; U.chip(x, bx, Y + 122, bw, 22, 'transparent', used ? C.off : C.mute); tx(s, bx + bw / 2, Y + 138, { f: U.mono, w: 700, px: 14, c: used ? C.off : C.ink, a: 'center' }); if (used) strike(bx + 6, Y + 133, bw - 12, C.off); });
    if (t.stamp) { x.save(); x.translate(X + 218, Y + 12); x.rotate(-0.07); x.fillStyle = 'rgba(24,26,28,0.92)'; x.fillRect(-70, -16, 140, 32); x.strokeStyle = C.ai; x.lineWidth = 2; x.setLineDash([6, 4]); x.strokeRect(-70, -16, 140, 32); x.setLineDash([]); k.text(T(t.stamp), 0, 7, { f: U.mono, w: 700, px: 17, c: C.ai, a: 'center', ls: 2 }); x.restore(); } });
  // ---------- geri al + emri ilet ----------
  { const g = ui.go || 'go'; if (g !== 'hidden') { const dim = g !== 'go'; panel(1528, 980, 116, 88, { small: true }); const ic = dim ? C.off : C.ink; k.line([[1576, 1010], [1592, 1010]], ic, 2.5); x.save(); x.strokeStyle = ic; x.lineWidth = 2.5; x.beginPath(); x.arc(1592, 1017, 7, -Math.PI / 2, Math.PI / 2); x.stroke(); x.restore(); k.arrowHead(1574, 1010, Math.PI, ic, 9); tx({ tr: 'Geri al', en: 'Undo' }, 1586, 1050, { px: 17, w: 600, a: 'center', c: dim ? C.off : C.ink });
    if (g === 'go') { U.go(x, 1656, 980, 248, 88); const gt = T({ tr: 'EMRİ İLET', en: 'SEND ORDER' }); const gw = k.meas(gt, { f: U.goFont, px: 26, w: 700 }); const kw = k.meas('Enter', { f: U.mono, px: 14, w: 700 }) + 14; const tight = 1676 + gw + 12 > 1884 - kw; const ky = tight ? 990 : 1013, ty = tight ? 1048 : 1033;
      tx(gt, 1676, ty, { px: 26, w: 700, c: C.goInk, f: U.goFont }); x.save(); x.strokeStyle = C.goInk; x.globalAlpha = 0.75; x.lineWidth = 1.6; x.strokeRect(1884 - kw, ky, kw, 24); x.restore(); k.text('Enter', 1884 - kw / 2, ky + 17, { f: U.mono, px: 14, w: 700, c: C.goInk, a: 'center' });
      if (ui.goCorner) tx(ui.goCorner, 1884, 1001, { f: U.mono, w: 700, px: 14, c: '#7a1a12', a: 'right', ls: 1.5 }); }
    else if (g === 'machines') { panel(1656, 980, 248, 88, { small: true }); tx({ tr: 'MAKİNELER OYNUYOR', en: 'MACHINES ACTING' }, 1780, 1022, { px: 19, w: 700, c: C.mute, a: 'center' }); tx({ tr: 'Boşluk · hızlı yürüt', en: 'Space · fast forward' }, 1780, 1048, { f: U.mono, px: 14, w: 500, c: C.off, a: 'center' }); }
    else if (g === 'locked') { panel(1656, 980, 248, 88, { small: true }); lock(1676, 1013, C.mute, 18); tx({ tr: 'EMRİ İLET', en: 'SEND ORDER' }, 1702, 1033, { px: 24, w: 700, c: C.mute }); keycap('Enter', 1838, 1012); } } }
  // ---------- üst şerit (oda geçişi) ----------
  if (ui.strip) { const X = 700, Y = 16, w = 520, h = 48; panel(X, Y, w, h, { small: true }); lock(X + 20, Y + 16, C.ink2, 16); const tw = tx(ui.strip[0], X + 48, Y + 31, { f: U.mono, w: 700, px: 15, c: C.ink, ls: 1.5 }); tx(ui.strip[1], X + 48 + tw + 16, Y + 31, { px: 16, w: 500, c: C.ink2 }); }
  // ---------- sonuç kartı ----------
  if (ui.result) { const r = ui.result; const X = 1192, Y = 300, w = 520; let hh = 150; for (const [, val] of r.rows) hh += 18 + k.wrap(T(val), w - 210, { f: U.body, px: 18, w: 500 }).length * 24; const h = hh + 96; panel(X, Y, w, h, {}); head(r.head, X + 28, Y + 32, { px: 14, f: U.mono });
    x.save(); x.translate(X + w / 2, Y + 84); x.rotate(-0.035); x.strokeStyle = r.lost ? C.ai : '#5AA2F0'; x.lineWidth = 3; x.strokeRect(-222, -32, 444, 64); x.lineWidth = 1.5; x.strokeRect(-215, -25, 430, 50); k.text(T(r.stamp), 0, 12, { f: U.mono, w: 700, px: 32, c: r.lost ? C.ai : '#8CC2FF', a: 'center', ls: 3 }); x.restore();
    let yy = Y + 150; for (const [lab, val] of r.rows) { head(lab, X + 28, yy, { px: 14, f: U.mono, ls: 1 }); const n = wrapTx(val, X + 180, yy, w - 210, { px: 18, w: 500, lh: 24 }); yy += 18 + n * 24; }
    U.go(x, X + 26, Y + h - 84, w - 52, 60); tx({ tr: 'RAPORA GEÇ', en: 'TO REPORT' }, X + w / 2 - 30, Y + h - 46, { px: 22, w: 700, c: C.goInk, a: 'center' }); { const kw = k.meas('Enter', { f: U.mono, px: 14, w: 700 }) + 14; const kx = X + w / 2 + 66; x.save(); x.strokeStyle = C.goInk; x.globalAlpha = 0.75; x.lineWidth = 1.6; x.strokeRect(kx, Y + h - 66, kw, 24); x.restore(); k.text('Enter', kx + kw / 2, Y + h - 49, { f: U.mono, px: 14, w: 700, c: C.goInk, a: 'center' }); } }
  // ---------- kilitli HUD ----------
  if (ui.locked) for (const [X, Y, w, h, o] of rects) { if (ui.strip && X === 700 && Y === 16) continue; x.save(); x.fillStyle = 'rgba(22,24,26,0.42)'; x.fillRect(X, Y, w, h); x.restore(); }
}
