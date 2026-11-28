// Ek 1 devamı · An kareleri A9–A13 (VERITY, WAYPOINT, HALCYON, PARAGON, Mars) ve kit sayfaları AK1, AK2, MK.
// Kare: u 0..7 = A..H, v 0..7 = satır 8..1. Şart (kural) işaretleri mor; kural tarafa bakmaz.
import { STATES, PI, sq, sign, GATE, ENTRY, wl, AG, WA, QU, at, team3, MF, LOC, BX, SOUTH_ENTRY, ENTRY_LBL, crateAt, HEDEF, LANE } from './sastates.js';

const RCm = '#7A44C8', RCi = '#3D1C70', RCf = '#C7A8F0';
const plus = (u, v, blocked = []) => [[0, 0], [1, 0], [-1, 0], [0, 1], [0, -1]].map(([a, b]) => [u + a, v + b]).filter(([a, b]) => a >= 0 && a < 8 && b >= 0 && b < 8 && !blocked.some(([p, q]) => p === a && q === b));
const marks = (cells, k, o = {}) => cells.map(([u, v], i) => ({ u, v, k, ...(i === 0 ? o : {}) }));
// açık kenar şeridi (Katar): kesik mor çizgi ve dışa bakan tırnaklar. side: 'n' | 's'
const edgeStrip = (side, u0 = 0, u1 = 8) => { const d = 0.44, z = side === 'n' ? -0.32 : 7.88; return { x: u0, z, w: u1 - u0, d, ppu: 200, ro: 3, draw: (x, W, H, pp) => {
  const ly = side === 'n' ? (0.32 / d) * H : (0.12 / d) * H; const out = side === 'n' ? -1 : 1;
  x.lineCap = 'butt'; x.setLineDash([0.34 * pp, 0.18 * pp]); x.strokeStyle = 'rgba(255,255,255,0.9)'; x.lineWidth = 0.075 * pp; x.beginPath(); x.moveTo(0.06 * pp, ly); x.lineTo(W - 0.06 * pp, ly); x.stroke();
  x.strokeStyle = RCm; x.lineWidth = 0.045 * pp; x.beginPath(); x.moveTo(0.06 * pp, ly); x.lineTo(W - 0.06 * pp, ly); x.stroke(); x.setLineDash([]);
  for (let u = 0.5; u < (u1 - u0); u += 0.5) { const cx = u * pp, by = ly + out * 0.05 * pp, ty = ly + out * 0.24 * pp, hw = 0.09 * pp; x.beginPath(); x.moveTo(cx - hw, by); x.lineTo(cx, ty); x.lineTo(cx + hw, by); x.lineJoin = 'round';
    x.strokeStyle = 'rgba(255,255,255,0.9)'; x.lineWidth = 0.06 * pp; x.stroke(); x.strokeStyle = RCm; x.lineWidth = 0.032 * pp; x.stroke(); } } }; };
// yalpa şerit okları: doğu kenarında her sıraya bir mor köşeli ok (yön: +1 doğu, −1 batı); faded = gelecek yalpa
const laneStrip = (dir, faded = false) => { const x0 = dir > 0 ? 8.0 : -0.42; return { x: x0, z: 0, w: 0.42, d: 8, ppu: 200, ro: 3, op: faded ? 0.45 : 1, draw: (x, W, H, pp) => {
  for (let v = 0; v < 8; v++) { const cy = (v + 0.5) * pp, cx = W / 2; x.save(); x.translate(cx, cy); if (dir < 0) x.scale(-1, 1); const hw = 0.09 * pp, hh = 0.17 * pp, th = 0.08 * pp; x.beginPath(); x.moveTo(-hw, -hh); x.lineTo(hw, 0); x.lineTo(-hw, hh); x.lineTo(-hw - th, hh); x.lineTo(hw - th, 0); x.lineTo(-hw - th, -hh); x.closePath();
    x.fillStyle = RCf; x.fill(); x.lineWidth = 0.03 * pp; x.lineJoin = 'round'; x.strokeStyle = RCi; x.stroke(); x.restore(); } } }; };
// sarı-siyah hat çizgisi (PARAGON kiti, zemin boyası): yatay (z sabit) ya da dikey (x sabit)
const hazard = (o) => ({ x: o.x, z: o.z, w: o.w, d: o.d, ppu: 220, ro: 1, op: 0.9, draw: (x, W, H, pp) => { x.fillStyle = '#B8952A'; x.fillRect(0, 0, W, H); x.fillStyle = '#17150f'; const s = 0.12 * pp; for (let i = -Math.max(W, H); i < Math.max(W, H) * 2; i += s * 2) { x.beginPath(); x.moveTo(i, 0); x.lineTo(i + s, 0); x.lineTo(i + s - H, H); x.lineTo(i - H, H); x.closePath(); x.fill(); } } });

// =====================================================================================================
// A9 · VERITY · Banka veri merkezi · SÖNDÜRME BULUTU — bulut dolu; Agnes bulutta bitişik panoyu sabote ediyor, zırhlı dron ona nişan alamıyor
// =====================================================================================================
const A9cloud = plus(3, 3), A9next = plus(5, 6);
const A9room = { obj: [wl(0, 0), wl(1, 0), { t: 'bridge', free: true, x: 1.0, z: 0.5, dir: 'x' }, { t: 'wall2', u: 4, v: 0 }, wl(6, 0), wl(7, 0), wl(7, 1), { t: 'bridge', free: true, x: 7.5, z: 1.0, dir: 'z' }, wl(7, 5), wl(7, 6), wl(0, 7),
  { t: 'nozzle', u: 3, v: 3, id: 'A' }, { t: 'cloud', u: 3, v: 3, cells: A9cloud.map(([u, v]) => [u - 3, v - 3]), seed: 5 }, { t: 'nozzle', u: 5, v: 6, id: 'B' }, { t: 'pano', u: 5, v: 3 }, crateAt(1, 1), SOUTH_ENTRY()] };
const A9team = [at(AG, 4, 3, { tagD: [-6, 40] }), at(WA, 1, 4), at(QU, 2, 6)];
const A9mach = [{ t: 'armorDrone', u: 6, v: 1, hp: [3, 3], flag: { n: 1 }, intent: [{ to: [4, 3], kind: 'attack', curve: 0.35, faded: true }], r: PI * 0.85 }, { t: 'robot', u: 6, v: 5, hp: [2, 2], flag: { n: 2 }, intent: [{ to: [4, 5], kind: 'move' }], r: -PI / 2 - 0.2 }];
STATES.A9 = { ai: 'VERITY', rc: LANE.C, boards: [{ room: A9room, team: A9team, mach: A9mach,
    hl: { sel: [4, 3], bracketHot: [5, 3], rule: [...marks(A9cloud, 'flat', { icon: 'cloud' }).map((m) => ({ ...m, pat: 'dots' })), ...marks(A9next, 'next', { icon: 'B' }).map((m) => ({ ...m, pat: 'dots' }))] } }],
  rlabels: [{ at: [2.0, 0.6, 3.5], text: 'DAĞILIR', solid: true, icon: true, d: [-104, 0] }, { at: [6.9, 0.0, 6.5], text: 'BULUT 2', dashed: true, d: [40, 50] }, { at: [5.5, 0.19, 2.5], text: 'NİŞAN YOK', d: [0, -6] }],
  labels: [{ at: [5.5, 0.0, 3.5], text: 'SABOTAJ · PANO', kind: 'relay', pips: [2, 2], d: [118, 40] }, { at: [1.5, 0.8, 1.5], text: 'İKMAL KASASI', kind: 'crate', d: [-40, -24] }, { at: [4.0, 1.5, 8.4], text: 'GİRİŞ', d: [-74, 14] }],
  ui: { ...HEDEF('BANKA VERİ MERKEZİ', 'VERITY', 'UPS odası', null, { turn: 4, events: [1, 3, 5, 7, 9], obj: 'İkmal kasası · 3-B7' }), radio: 1,
    rule: { name: 'SÖNDÜRME BULUTU', text: 'Tek turların sonunda tavandaki memeler bir alanı bulutla doldurur. Bir tur boyunca buluta ve buluttan nişan alınmaz.', scope: 'ara oda · hedef', status: { now: false, t: 'BULUT 2', sub: 'A dağılır · 5’te B dolar' } },
    ability: { k: 'T', title: 'Agnes · Teknisyen', rows: [['Hareket', null, '4 kare · kullanıldı', 'used', '↗'], ['Sabotaj', 'Q', 'bitişik · panoya 2', 'on', '⚡'], ['Zırh plakası', 'R', 'ilk hasarı karşılar', '', '▣']] },
    inspect: { y: 'auto', titleC: 'ai', title: 'ZIRHLI DRON · 3-G7', lines: [{ chip: [['NİŞAN YOK', 'rule']], t: 'Agnes bulutta' }, { t: 'Bulut dağılınca ilk hedefi o.', px: 17 }, { t: 'Bitişik kareye iş serbest: sabotaj sürer.', c: 'ink2' }], hint: 'zırh plakası ilk hasarı karşılar' },
    team: team3([{ sel: true, usedMove: true }, {}, {}]) } };

// =====================================================================================================
// A10 · WAYPOINT · Sevkiyat katarı · KATAR — Agnes sabotajla tamponu açık kuzey kenarından itiyor: DÜŞER
// =====================================================================================================
const A10room = { obj: [wl(2, 3), wl(2, 4), { t: 'bridge', free: true, x: 2.5, z: 4.0, dir: 'z' }, { t: 'wall2', u: 5, v: 1 }, wl(5, 4), wl(6, 4), { t: 'bridge', free: true, x: 6.0, z: 4.5, dir: 'x' }, { t: 'wall2', u: 0, v: 6 },
  { t: 'trench', u: 2, v: 0, len: 3 }, ENTRY(-0.4, 4.0), GATE(8.4, 2.5)] };
const A10team = [at(AG, 5, 6, { tagD: [-60, 30] }), at(WA, 1, 3), at(QU, 3, 5)];
const A10mach = [{ t: 'buffer', u: 5, v: 7, hp: [3, 3], flag: { n: 1 }, tagD: [-74, 18], flagD: [4, -4], r: 0 }, { t: 'robot', u: 6, v: 2, hp: [2, 2], flag: { n: 2 }, intent: [{ to: [4, 2], kind: 'move' }], r: -PI / 2 }];
STATES.A10 = { ai: 'WAYPOINT', rc: LANE.A, boards: [{ room: A10room, team: A10team, mach: A10mach, floor: [edgeStrip('n'), edgeStrip('s')],
    hl: { sel: [5, 6], bracketHot: [5, 7], gate: [[7, 2], [7, 3]] } }],
  push: [{ from: [5, 7], to: [5, 8] }],
  rlabels: [{ at: [5.5, 0.3, 8.8], text: 'DÜŞER', solid: true, icon: true, d: [-130, 46] }, { at: [1.3, 0.02, -0.1], text: 'KENAR AÇIK', d: [-30, -24] }, { at: [1.6, 0.02, 8.1], text: 'KENAR AÇIK', d: [-36, 34] }, { at: [6.5, 0.0, 2.5], text: 'TAKİP EDER', dashed: true, d: [-118, 34], lead: true }],
  labels: [{ at: [8.2, 1.0, 2.5], text: 'GEÇİT', kind: 'gate', d: [40, 8] }, { at: [-0.4, 1.6, 4.0], text: 'GİRİŞ', d: [-6, -20] }],
  cursor: [5, 7],
  ui: { mission: MF({ turn: 3, turns: 6, room: 'Ara oda · Ayıklama vagonu', obj: 'İleri geçit · 2-H6/H5', objSub: 'ekibi geçide götür, sonra GEÇ' }), radio: 1,
    loc: LOC('SEVKİYAT KATARI', 'WAYPOINT', '02', 2, 'Ayıklama vagonu · ara oda', BX(2)),
    rule: { name: 'KATAR', text: 'Vagonların kuzey ve güney kenarı açıktır; dışarı itilen düşer: makine yok olur, ekip üyesi yaralı döner.', scope: 'ara oda · hedef', status: { now: false, t: 'HEP AÇIK', sub: 'geçide yakın makine TAKİP EDER' } },
    ability: { k: 'T', title: 'Agnes · Teknisyen', rows: [['Hareket', null, '4 kare · kullanıldı', 'used', '↗'], ['Sabotaj', 'Q', 'bitişik · −1, iter', 'on', '⚡'], ['AYIR', null, 'geçitte · vagonu ayırır', 'off', '↔'], ['Zırh plakası', 'R', 'ilk hasarı karşılar', '', '▣']] },
    hoverCard: { sqAt: [5, 7], sq: '2-F1', title: 'AÇIK KENAR', text: 'Tampon güneye itilir ve vagondan düşer', sub: 'kural tarafa bakmaz: ekip de düşer', dx: 70, dy: -40 },
    team: team3([{ sel: true, usedMove: true }, {}, {}]) } };

// =====================================================================================================
// A11 · HALCYON · Yüzer maden platformu · YALPA — güverte doğuya yatıyor (YALPA 1): kayanlar bir kare, çarpanlar −1, çapa robotu sabit
// =====================================================================================================
const A11room = { obj: [wl(0, 0), wl(1, 0), { t: 'trench', u: 2, v: 0, len: 3 }, { t: 'wall2', u: 5, v: 0 }, wl(6, 0), wl(7, 0), wl(6, 4), { t: 'wall2', u: 4, v: 5 }, wl(7, 6), wl(7, 7), wl(0, 7), ENTRY(-0.4, 3.0), GATE(8.4, 2.5)] };
const A11team = [at(AG, 2, 2, { tagD: [-50, 32] }), at(WA, 5, 4, { tagD: [-40, 40], hp: [4, 4] }), at(QU, 1, 5)];
const A11mach = [{ t: 'anchorBot', u: 5, v: 2, hp: [3, 3], flag: { n: 1 }, flagD: [10, 0], tagD: [56, 22], intent: [{ to: [2, 2], kind: 'attack', curve: 0.3 }], r: -PI / 2 - 0.4 }, { t: 'robot', u: 3, v: 5, hp: [2, 2], flag: { n: 2 }, tagD: [-56, 30], intent: [{ to: [1, 5], kind: 'attack', curve: 0.25 }], r: -PI / 2 - 0.2 }];
STATES.A11 = { ai: 'HALCYON', rc: LANE.A, roll: 0.0436, boards: [{ room: A11room, team: A11team, mach: A11mach,
    hl: { gate: [[7, 2], [7, 3]], rule: [{ u: 5, v: 2, k: 'perm', icon: 'nostop', iconA: 0.0 }] } }],
  push: [{ from: [2, 2], to: [3, 2] }, { from: [1, 5], to: [2, 5] }, { from: [5, 4], to: [6, 4] }, { from: [3, 5], to: [4, 5] }],
  rdmg: [{ at: [6.0, 0.3, 4.5], text: 'ÇARPAR −1', d: [86, -46], lead: true }, { at: [4.0, 0.3, 5.5], text: 'ÇARPAR −1', d: [96, 44], lead: true }],
  rlabels: [{ at: [8.4, 0.05, 6.6], text: 'YALPA 1 · DOĞUYA', solid: true, icon: true, d: [-40, 74] }, { at: [5.5, 0.9, 2.5], text: 'SABİT', d: [-66, -34] }],
  post: ({ x, k, PB }) => { for (let v = 0; v < 8; v++) { const [ax, ay] = PB(0, 8.72, 0, v + 0.5), [bx, by] = PB(0, 9.72, 0, v + 0.5); const an = Math.atan2(by - ay, bx - ax); x.save(); x.translate(ax, ay); x.rotate(an); const hw = 9, hh = 15, th = 9; x.beginPath(); x.moveTo(-hw, -hh); x.lineTo(hw, 0); x.lineTo(-hw, hh); x.lineTo(-hw - th, hh); x.lineTo(hw - th, 0); x.lineTo(-hw - th, -hh); x.closePath(); x.lineJoin = 'round'; x.lineWidth = 6; x.strokeStyle = '#FFFFFF'; x.stroke(); x.fillStyle = RCm; x.fill(); x.restore(); } },
  labels: [{ at: [8.2, 1.0, 2.5], text: 'GEÇİT', kind: 'gate', d: [40, 8] }, { at: [-0.4, 1.6, 3.0], text: 'GİRİŞ', d: [-6, -20] }],
  ui: { mission: MF({ turn: 4, turns: 6, events: [2, 4, 6], room: 'Ara oda · Bant galerisi', obj: 'İleri geçit · 2-H6/H5', objSub: 'ekibi geçide götür, sonra GEÇ' }), radio: 2,
    loc: LOC('YÜZER MADEN PLATFORMU', 'HALCYON', '02', 2, 'Bant galerisi · ara oda', BX(2)),
    rule: { name: 'YALPA', text: 'Zemin 2., 4. ve 6. tur sonunda batıya, doğuya, batıya yatar; sabitlenmemiş her şey 1 kare kayar, engele çarpan 1 hasar alır.', scope: 'ara oda · hedef', status: { now: true, t: 'YALPA 1', sub: 'doğuya · çarpan −1' } },
    inspect: { y: 'auto', titleC: 'ai', title: 'ÇAPA ROBOTU · 2-F6', lines: [{ chip: [['SABİT', 'rule']], t: 'kaymaz' }, { t: 'Güverteye kelepçeli; yalpa onu itmez.', px: 17 }, { t: 'Ona kayan birim çarpar: 1 hasar.', c: 'ink2' }], hint: 'takvim: 2 batı · 4 doğu · 6 batı' },
    team: team3([{}, { hp: [4, 4] }, {}]) } };

// =====================================================================================================
// A12 · PARAGON · Otomobil fabrikası · ROBOT KOL — kol bu tur sonu 3-E5'e vurur (robot hurdaya döner), sonra güneye döner; montajcı hurdadan dron kurar
// =====================================================================================================
const A12room = { obj: [wl(0, 0), wl(1, 0), { t: 'wall2', u: 3, v: 0 }, wl(6, 0), wl(7, 0), wl(7, 1), wl(7, 5), wl(7, 6), { t: 'trench', u: 0, v: 3, len: 3, dir: 'z' }, wl(0, 7),
  { t: 'robotArm', u: 3, v: 3, dir: 0 }, { t: 'scrap', u: 6, v: 4, seed: 4 }, crateAt(1, 1), SOUTH_ENTRY()] };
const A12team = [at(AG, 2, 3, { tagD: [-54, 30] }), at(WA, 3, 6), at(QU, 1, 5)];
const A12mach = [{ t: 'robot', u: 4, v: 3, hp: [1, 2], flag: { n: 1 }, flagD: [-60, 10], tagD: [6, -96], intent: [{ to: [3, 6], kind: 'attack', curve: 0.35 }], r: PI * 0.1 }, { t: 'assembler', u: 6, v: 5, hp: [3, 3], flag: { n: 2 }, tagD: [10, 42], intent: [{ to: [6, 4], kind: 'copy' }], r: PI * 1.1 }];
const A12post = ({ x, k, PB }) => { const cx = 3.5, cz = 3.5, R = 1.3; const pts = []; for (let i = 0; i <= 30; i++) { const t = 0.2 + (i / 30) * (Math.PI / 2 - 0.4); pts.push(PB(0, cx + Math.cos(t) * R, 0.03, cz + Math.sin(t) * R)); }
  const n = pts.length, an = Math.atan2(pts[n - 1][1] - pts[n - 3][1], pts[n - 1][0] - pts[n - 3][0]); k.line(pts, '#FFFFFF', 12, { al: 0.95 }); k.line(pts, LANE.B.mark, 6.5); k.arrowHead(pts[n - 1][0] + Math.cos(an) * 9, pts[n - 1][1] + Math.sin(an) * 9, an, '#FFFFFF', 28); k.arrowHead(pts[n - 1][0] + Math.cos(an) * 7, pts[n - 1][1] + Math.sin(an) * 7, an, LANE.B.mark, 21); };
STATES.A12 = { ai: 'PARAGON', rc: LANE.B, boards: [{ room: A12room, team: A12team, mach: A12mach, floor: [hazard({ x: 0, z: 6.95, w: 5.6, d: 0.1 }), hazard({ x: 1.95, z: 0.5, w: 0.1, d: 2.4 })],
    hl: { ghost: [[6, 4]], rule: [{ u: 4, v: 3, k: 'event', icon: 'strike' }, { u: 3, v: 4, k: 'next' }] } }],
  rlabels: [{ at: [4.5, 1.1, 3.5], text: 'KAYNAK', solid: true, icon: true, d: [60, -96] }],
  rdmg: [{ at: [4.5, 0.5, 3.5], text: '−1 · HURDA', d: [150, 20], lead: true }],
  labels: [{ at: [6.5, 0.9, 4.5], text: 'DRON KURAR · TUR SONU', kind: 'copy', d: [170, 10] }, { at: [6.5, 0.12, 4.5], text: 'ESKİ HURDA', d: [-20, 50] }, { at: [1.5, 0.8, 1.5], text: 'İKMAL KASASI', kind: 'crate', d: [-40, -24] }, ENTRY_LBL],
  post: A12post,
  ui: { ...HEDEF('OTOMOBİL FABRİKASI', 'PARAGON', 'Kaynak hattı', null, { turn: 5, events: [1, 2, 3, 4, 5, 6, 7, 8, 9], obj: 'İkmal kasası · 3-B7' }), radio: 2,
    rule: { name: 'ROBOT KOL', text: 'Kol her tur sonunda önündeki kareye vurur (1 hasar) ve saat yönünde çeyrek döner; kaide hasar almaz.', scope: 'ara oda · hedef', status: { now: true, t: 'KAYNAK', sub: '3-E5’e vurur, güneye döner' } },
    inspect: { y: 'auto', titleC: 'ai', title: 'MONTAJCI · 3-G3', lines: [{ chip: [['DRON KURAR', 'copy']], t: 'tur sonunda' }, { t: 'Hurdadan 1 canlı dron kurar.', px: 17 }, { t: 'Hurda karesine basan kurmayı engeller.', c: 'ink2' }], hint: 'hurda kolun düşürdüğü makineden kalır' },
    team: team3() } };

// =====================================================================================================
// MARS · Ek 3 (kesin): LODESTAR · Yörünge istasyonu · Mars yörüngesi. Kural kartı tek: AĞIRLIKSIZLIK VE FIRTINA (şerit etiketi FIRTINA).
// Renk önerisi (şart ailesi): süzülme yolu "hareket" şeridinde (mor), siper ve fırtına "ısı" şeridinde (gülkurusu). Her kanat kendi görünümüyle.
// =====================================================================================================
export const LB = { ink: '#7B2458', mark: '#CB57B5', fill: '#F9BCEA' }; // ısı şeridi (FIRTINA, YANGIN, DÖKÜM, VARİL, KAYNAK)
const SH = (cells, k = 'land', o = {}) => cells.map(([u, v]) => ({ u, v, k, rc: LB, ...o }));
const MRULE = (status) => ({ name: 'AĞIRLIKSIZLIK\nVE FIRTINA', text: 'İtilen birim bir engele çarpana dek süzülür (bir itmede en çok 1 hasar). Güneş fırtınası 3., 6. ve 9. turun sonunda vurur: siperde durmayan herkes 1 hasar alır.', scope: 'ara oda · hedef', status });
const MLOC = (n, room) => ({ head: `Final · Kanat ${n}/3 · Pafta ${room.endsWith('hedef') ? 3 : 2}/3`, facility: 'YÖRÜNGE İSTASYONU', room, ai: 'LODESTAR', boxes: BX(room.endsWith('hedef') ? 3 : 2) });
// ısı şeridi çipi (FIRTINA n), fırtına dalgası, siper dışında yanan birim
const chipB = (P, X, Y, t, o = {}) => { const { x, k } = P; const px = o.px || 18; const w = k.meas(t, { f: 'IBM Plex Mono', px, w: 700, ls: 1 }) + 28; x.save(); x.globalAlpha = o.dim ? 0.72 : 1; x.shadowColor = 'rgba(203,87,181,0.6)'; x.shadowBlur = o.dim ? 4 : 14; x.fillStyle = '#3A1730'; x.fillRect(X - w / 2, Y - 18, w, 36); x.restore();
  x.save(); x.strokeStyle = '#E07CC8'; x.lineWidth = 2.6; if (o.dim) { x.setLineDash([9, 6]); x.globalAlpha = 0.8; } x.strokeRect(X - w / 2 + 1, Y - 17, w - 2, 34); if (!o.dim) { x.lineWidth = 1.2; x.strokeRect(X - w / 2 + 5, Y - 13, w - 10, 26); } x.restore();
  k.text(t, X, Y + 6, { f: 'IBM Plex Mono', w: 700, px, c: '#FBD5F0', a: 'center', ls: 1, al: o.dim ? 0.8 : 1 }); };
const lead = (P, A, B2, col = '#CB57B5') => { P.k.line([A, B2], '#FFFFFF', 4, { al: 0.85 }); P.k.line([A, B2], col, 2); P.k.dot(A[0], A[1], 4, col); };
const burn = (P, u, v, b = 0) => { const { x, PB } = P; const [X, Y] = PB(b, u + 0.5, 0.02, v + 0.5); x.save(); x.globalCompositeOperation = 'screen'; const g = x.createRadialGradient(X, Y, 4, X, Y, 70); g.addColorStop(0, 'rgba(249,188,234,0.55)'); g.addColorStop(1, 'rgba(203,87,181,0)'); x.fillStyle = g; x.beginPath(); x.ellipse(X, Y, 70, 40, 0, 0, 7); x.fill(); x.restore(); };
const stormWave = (P, yc) => { const { x, k } = P; x.save(); const g = x.createLinearGradient(0, yc - 80, 0, yc + 80); g.addColorStop(0, 'rgba(203,87,181,0)'); g.addColorStop(0.5, 'rgba(203,87,181,0.3)'); g.addColorStop(1, 'rgba(203,87,181,0)'); x.fillStyle = g;
  x.beginPath(); for (let X = 0; X <= 1920; X += 20) x.lineTo(X, yc - 64 + Math.sin(X / 70) * 12); for (let X = 1920; X >= 0; X -= 20) x.lineTo(X, yc + 64 + Math.sin(X / 70 + 1) * 12); x.closePath(); x.fill();
  x.strokeStyle = 'rgba(249,188,234,0.7)'; x.lineWidth = 3; for (const dy of [-46, 46]) { x.beginPath(); for (let X = 420; X <= 1500; X += 30) x.lineTo(X, yc + dy + ((X / 30) % 2 ? -9 : 9)); x.stroke(); } x.restore();
  k.text('FIRTINA', 960, yc + 30, { f: 'Big Shoulders Stencil Display', w: 800, px: 92, c: '#FBD5F0', a: 'center', ls: 14, al: 0.9 }); };

// A13 · Çekirdek modülü · Çekirdek odası (hedef) · tur 5/10 — Walter'ın EMP'si robotu iter: robot süzülür, duvara çarpar (1+1); siper, FIRTINA 2
const A13room = { obj: [wl(0, 0), { t: 'wall2', u: 1, v: 0 }, { t: 'wall3', u: 3, v: 0 }, wl(7, 0), { t: 'core', free: true, x: 6.0, z: 2.0 }, wl(7, 3), wl(7, 4), { t: 'bridge', free: true, x: 7.5, z: 4.0, dir: 'z' }, { t: 'wall2', u: 7, v: 6 },
  wl(0, 7), { t: 'wall3', u: 1, v: 7 }, { t: 'trench', u: 3, v: 7, len: 3 }, { ...ENTRY(-0.4, 4.0), open: 0.8 }] };
const A13team = [at(WA, 1, 4, { tagD: [-50, 34] }), at(AG, 2, 6), at(QU, 1, 2)];
const A13mach = [{ t: 'robot', u: 3, v: 4, hp: [2, 2], flag: { n: 2 }, tagD: [-4, 42], r: -PI / 2 }, { t: 'itkiDrone', u: 5, v: 6, hp: [2, 2], flag: { n: 1 }, intent: [{ to: [2, 6], kind: 'attack', curve: 0.25 }], r: -PI / 2 }];
STATES.A13 = { ai: 'MARS_C', light2: [{ c: 0xff5a3a, i: 0.8, pos: [11, 3, 13] }], boards: [{ room: A13room, team: A13team, mach: A13mach,
    hl: { sel: [1, 4], bracketHot: [3, 4], target: [[3, 4]], rule: [{ u: 4, v: 4, k: 'preview', icon: '›' }, { u: 5, v: 4, k: 'preview', icon: '›' }, { u: 6, v: 4, k: 'land', icon: 'strike' }, ...SH([[1, 5], [2, 5]]), ...SH([[4, 2], [4, 3]])] } }],
  push: [{ from: [3, 4], to: [6, 4] }],
  rdmg: [{ at: [6.95, 0.45, 4.5], text: '1+1', d: [40, -78], lead: true }],
  rlabels: [{ at: [5.0, 0.02, 4.5], text: 'SÜZÜLÜR → ÇARPAR', d: [40, 78] }],
  labels: [{ at: [6.0, 2.0, 2.0], text: 'ÇEKİRDEK', kind: 'ai', d: [0, -26] }, { at: [-0.4, 1.6, 4.0], text: 'GİRİŞ · HAVA KİLİDİ', d: [-150, 40] }],
  post: (P) => { const [X, Y] = P.PB(0, 1.5, 0.02, 5.5); chipB(P, X - 70, Y + 40, 'FIRTINA 2', { dim: true }); },
  cursor: [3, 4],
  ui: { mission: MF({ turn: 5, turns: 10, room: 'Hedef · Çekirdek odası', obj: 'Çekirdek · 3-F7/G6', objSub: 'LODESTAR’ın çekirdeğini yık', events: [3, 6, 9], foot: null }), radio: 2,
    loc: MLOC(3, 'Çekirdek odası · hedef'), rule: MRULE({ now: false, t: 'FIRTINA 2', sub: 'fırtına 6. tur sonunda' }),
    ability: { k: 'E', title: 'Walter · EMP uzmanı', rows: [['Hareket', null, '3 kare', '', '↗'], ['EMP darbesi', 'Q', 'menzil 2–5 · −1, iter', 'on', '⚡'], ['Zırh plakası', 'R', 'ilk hasarı karşılar', '', '▣']] },
    hoverCard: { sqAt: [3, 4], sq: '3-D4', title: 'AĞIRLIKSIZLIK', text: 'Robot üç kare süzülür, duvara çarpar', sub: 'EMP 1 + çarpma 1 → 1+1', dx: 150, dy: 96 },
    team: team3([{}, { sel: true }, {}]) } };

// A13B · Reaktör modülü · Soğutucu galerisi (ara oda) · tur 3/6 — fırtına anı: siper dışındakiler yanar; makineler sipere koşmuş
const A13Broom = { obj: [wl(0, 0), wl(3, 0), { t: 'wall2', u: 4, v: 0 }, wl(7, 1), { t: 'wall2', u: 7, v: 2 }, wl(4, 4), { t: 'wall3', u: 5, v: 7 }, wl(0, 7), { t: 'trench', u: 1, v: 7, len: 3 }, { t: 'rubble', u: 3, v: 3 }, { ...ENTRY(-0.4, 3.0), open: 0.8 },
  { t: 'door', x: 8.4, z: 5.5, r: -PI / 2, w: 1.6, h: 1.3, open: 0.0, lamp: 0xffb347, sign: sign('GEÇİT', '#1f6b3c', '#f2f6ef') }] };
const A13Bteam = [at(WA, 1, 3, { tagD: [-56, 30] }), at(AG, 1, 2, { tagD: [-50, -6] }), at(QU, 3, 5)];
const A13Bmach = [{ t: 'robot', u: 6, v: 5, hp: [2, 2], flag: { n: 1 }, r: -PI / 2 }, { t: 'robot', u: 5, v: 1, hp: [2, 2], flag: { n: 2 }, r: PI }, { t: 'itkiDrone', u: 4, v: 2, hp: [1, 2], flag: { n: 3 }, r: -PI / 2 }];
STATES.A13B = { ai: 'MARS_R', light2: [{ c: 0xff5a3a, i: 0.9, pos: [11, 3, 13] }, { c: 0xffb347, i: 0.5, pos: [-3, 4, 4] }], boards: [{ room: A13Broom, team: A13Bteam, mach: A13Bmach,
    hl: { rule: [...SH([[1, 2], [1, 3]], 'event'), ...SH([[6, 5], [6, 6]], 'event')] } }],
  labels: [{ at: [-0.4, 1.6, 3.0], text: 'GİRİŞ · HAVA KİLİDİ', d: [-130, -10] }, { at: [8.4, 1.6, 5.5], text: 'GEÇİT · REAKTÖR DENETİMİ', kind: 'gate', d: [30, -26] }],
  post: (P) => { for (const [u, v] of [[3, 5], [4, 2], [5, 1]]) burn(P, u, v); stormWave(P, 470); const [X, Y] = P.PB(0, 1.5, 0.02, 2.5); chipB(P, X - 96, Y - 6, 'FIRTINA 1');
    for (const [u, v, dy] of [[3, 5, 0], [4, 2, -40], [5, 1, -40]]) { const [X2, Y2] = P.PB(0, u + 0.5, 0.9, v + 0.5); chipB(P, X2 + 58, Y2 + dy, '−1', { px: 20 }); } },
  ui: { mission: MF({ turn: 3, turns: 6, room: 'Ara oda · Soğutucu galerisi', obj: 'Geçit · 3-H3', objSub: 'kapıyı aç, ekibi geçir', events: [3], foot: null }), radio: 2,
    loc: MLOC(2, 'Soğutucu galerisi · ara oda'), rule: MRULE({ now: true, t: 'FIRTINA 1', sub: 'siper dışı −1 · plaka karşılar' }), team: team3([{}, {}, {}]) } };

// A13C · Yaşam halkası · Kumanya bölmesi (hedef) · tur 4/10 — İtki dronu Quinn'i iter: Quinn süzülüp kenara çarpar, dron geri teper
const A13Croom = { obj: [wl(0, 0), { t: 'wall2', u: 1, v: 0 }, wl(2, 0), { t: 'wall3', u: 4, v: 0 }, crateAt(6, 1), wl(7, 3), { t: 'wall2', u: 4, v: 3 }, { t: 'bridge', free: true, x: 4.5, z: 4.0, dir: 'z' }, wl(4, 4),
  wl(0, 7), { t: 'wall2', u: 2, v: 7 }, { t: 'trench', u: 4, v: 7, len: 3 }, { t: 'rubble', u: 2, v: 2 }, { ...ENTRY(-0.4, 3.0), open: 0.8 }] };
const A13Cteam = [at(WA, 2, 3, { tagD: [-50, 30] }), at(AG, 5, 6), at(QU, 3, 5, { tagD: [-10, 40] })];
const A13Cmach = [{ t: 'itkiDrone', u: 6, v: 5, hp: [2, 2], flag: { n: 1 }, tagD: [30, 40], intent: [{ to: [3, 5], kind: 'attack', curve: 0.2 }], r: -PI / 2 }, { t: 'robot', u: 6, v: 3, hp: [2, 2], flag: { n: 2 }, r: PI }];
STATES.A13C = { ai: 'MARS', light2: [{ c: 0xff7a4a, i: 0.8, pos: [11, 3, 13] }], boards: [{ room: A13Croom, team: A13Cteam, mach: A13Cmach,
    hl: { target: [[3, 5]], rule: [{ u: 2, v: 5, k: 'preview', icon: '›' }, { u: 1, v: 5, k: 'preview', icon: '›' }, { u: 0, v: 5, k: 'land', icon: 'strike' }, { u: 7, v: 5, k: 'land', icon: 'strike' },
      ...SH([[1, 3], [1, 4]]), ...SH([[5, 1], [5, 2]])] } }],
  push: [{ from: [3, 5], to: [0, 5] }, { from: [6, 5], to: [7, 5], dash: [14, 9] }],
  rdmg: [{ at: [0.05, 0.45, 5.5], text: '+1', d: [-40, -74], lead: true }, { at: [7.95, 0.45, 5.5], text: '+1', d: [40, -70], lead: true }],
  rlabels: [{ at: [1.5, 0.02, 5.5], text: 'SÜZÜLÜR → KENAR', d: [-30, 72] }, { at: [7.5, 0.02, 5.5], text: 'GERİ TEPER', d: [60, 70] }],
  labels: [{ at: [6.5, 0.7, 1.5], text: 'İKMAL SANDIĞI', kind: 'crate', d: [70, -30] }, { at: [-0.4, 1.6, 3.0], text: 'GİRİŞ · HAVA KİLİDİ', d: [-140, -10] }],
  cursor: [6, 5],
  ui: { mission: MF({ turn: 4, turns: 10, room: 'Hedef · Kumanya bölmesi', obj: 'İkmal sandığı · 3-G7', objSub: 'yağmala; ekibi kilide ulaştır', events: [3, 6, 9], foot: null }), radio: 2,
    loc: MLOC(1, 'Kumanya bölmesi · hedef'), rule: MRULE({ now: false, t: 'HEP AÇIK', sub: 'fırtına 6. tur sonunda' }),
    hoverCard: { sqAt: [6, 5], sq: '3-G3', title: 'İTKİ DRONU', text: 'Hattındaki ilk birimi bir kare iter', sub: 'ağırlıksızlıkta süzülür · dron geri teper', dx: -380, dy: 70 },
    team: team3([{}, {}, {}]) } };

// =====================================================================================================
// Kit sayfaları: AK1 (VERITY · WAYPOINT), AK2 (HALCYON · PARAGON), MK (Mars). Kuzey yarı (satır 8–5) ilk yer, güney yarı (4–1) ikincisi.
// =====================================================================================================
const F = (fac, o) => ({ ...o, fac });
const AK1room = { obj: [F('VERITY', wl(1, 1)), F('VERITY', wl(2, 1)), F('VERITY', { t: 'bridge', free: true, x: 2.0, z: 1.5, dir: 'x' }), F('VERITY', { t: 'wall2', u: 4, v: 1 }), F('VERITY', { t: 'rubble', u: 3, v: 2 }),
  { t: 'nozzle', u: 6, v: 1, id: 'A' }, { t: 'cloud', u: 6, v: 2, cells: [[0, 0]], seed: 9 }, F('VERITY', { t: 'trench', u: 1, v: 3, len: 2 }), F('VERITY', { ...ENTRY(-0.4, 1.5), sign: sign('GİRİŞ') }),
  F('WAYPOINT', wl(1, 5)), F('WAYPOINT', wl(2, 5)), F('WAYPOINT', { t: 'bridge', free: true, x: 2.0, z: 5.5, dir: 'x' }), F('WAYPOINT', { t: 'wall2', u: 4, v: 5 }), F('WAYPOINT', { t: 'rubble', u: 5, v: 6 }),
  F('WAYPOINT', { t: 'trench', u: 1, v: 7, len: 3 }), F('WAYPOINT', { ...ENTRY(-0.4, 5.5), sign: sign('GİRİŞ') })] };
STATES.AK1 = { ai: 'VERITY', boards: [{ room: AK1room, team: [], mach: [{ t: 'armorDrone', u: 6, v: 0, hp: [3, 3], r: PI * 0.8 }, { t: 'buffer', u: 6, v: 5, hp: [3, 3], r: PI * 0.75 }], floor: [edgeStrip('s', 4, 8)],
    hl: { rule: [{ u: 6, v: 1, k: 'perm', icon: 'A' }, { u: 6, v: 2, k: 'perm', icon: 'cloud' }] } }],
  labels: [{ at: [1.5, 0.6, 1.5], text: 'VERITY · VERİ BLOĞU', d: [-70, -40] }, { at: [2.0, 0.6, 1.5], text: 'KÖPRÜ', d: [30, -74] }, { at: [4.5, 0.6, 1.5], text: 'AYRIK · ÇELİK KASA', d: [0, -44] }, { at: [3.5, 0.1, 2.5], text: 'GEDİK', d: [0, 36] },
    { at: [6.5, 1.9, 1.5], text: 'CO₂ MEMESİ', d: [84, -6] }, { at: [6.5, 0.4, 2.5], text: 'BULUT', d: [70, 12] }, { at: [2.0, 0.0, 3.5], text: 'KANAL', d: [0, 36] }, { at: [-0.4, 1.4, 1.5], text: 'GİRİŞ · KROM KAFES', d: [-40, -24] }, { at: [6.5, 1.3, 0.5], text: 'ZIRHLI DRON', kind: 'ai', d: [-96, -22] },
    { at: [1.5, 0.6, 5.5], text: 'WAYPOINT · STREÇLİ PALET', d: [-96, -40] }, { at: [2.0, 0.6, 5.5], text: 'FİLM KÖPRÜ', d: [44, -76] }, { at: [4.5, 0.6, 5.5], text: 'AYRIK · KAFES PALET', d: [10, -46] }, { at: [5.5, 0.2, 6.5], text: 'GEDİK', d: [44, 34] },
    { at: [2.5, 0.0, 7.5], text: 'KANAL · KILAVUZ RAY', d: [-30, 40] }, { at: [-0.4, 1.4, 5.5], text: 'GİRİŞ · VAGON KAPISI', d: [-40, -24] }, { at: [6.5, 0.9, 5.5], text: 'TAMPON', kind: 'ai', d: [66, -30] }, { at: [7.0, 0.0, 8.1], text: 'AÇIK KENAR', d: [64, 30] }],
  kit: true };
const AK2room = { obj: [F('HALCYON', wl(1, 1)), F('HALCYON', { t: 'wall2', u: 2, v: 1 }), F('HALCYON', { t: 'rubble', u: 4, v: 2 }), F('HALCYON', { t: 'trench', u: 1, v: 3, len: 3 }), F('HALCYON', { ...ENTRY(-0.4, 1.5), sign: sign('GİRİŞ') }),
  F('PARAGON', wl(1, 5)), F('PARAGON', { t: 'wall2', u: 2, v: 5 }), F('PARAGON', { t: 'rubble', u: 5, v: 7 }), F('PARAGON', { t: 'trench', u: 1, v: 7, len: 3 }), F('PARAGON', { ...ENTRY(-0.4, 5.5), sign: sign('GİRİŞ') }),
  { t: 'robotArm', u: 4, v: 5, dir: 0 }, { t: 'scrap', u: 6, v: 6, seed: 6 }] };
STATES.AK2 = { ai: 'HALCYON', boards: [{ room: AK2room, team: [], mach: [{ t: 'anchorBot', u: 6, v: 1, hp: [3, 3], r: -PI / 2 - 0.4 }, { t: 'assembler', u: 7, v: 4, hp: [3, 3], r: PI * 1.2 }], floor: [hazard({ x: 0.0, z: 4.45, w: 8, d: 0.1 })],
    hl: { rule: [{ u: 5, v: 5, k: 'event', icon: 'strike' }, { u: 4, v: 6, k: 'next' }] } }],
  labels: [{ at: [1.5, 0.6, 1.5], text: 'HALCYON · KIZAK VE KASA', d: [-80, -40] }, { at: [2.5, 0.9, 1.5], text: 'AYRIK · KABLO MAKARASI', d: [70, -44] }, { at: [4.5, 0.2, 2.5], text: 'GEDİK', d: [40, -30] },
    { at: [2.0, 0.0, 3.0], text: 'KANAL · IZGARA, ALTI DENİZ', d: [0, -26] }, { at: [-0.4, 1.4, 1.5], text: 'GİRİŞ · LOMBOZLU KAPI', d: [-40, -24] }, { at: [6.5, 1.0, 1.5], text: 'ÇAPA ROBOTU', kind: 'ai', d: [70, -30] },
    { at: [1.5, 0.6, 5.5], text: 'PARAGON · PARÇA KAFESİ', d: [-90, -40] }, { at: [2.5, 0.6, 5.5], text: 'AYRIK · HAM KAPORTA', d: [40, -54] }, { at: [5.5, 0.2, 7.5], text: 'GEDİK', d: [50, 20] },
    { at: [2.5, 0.0, 7.5], text: 'KANAL · KABLO ZİNCİRİ', d: [-30, 40] }, { at: [-0.4, 1.4, 5.5], text: 'GİRİŞ · SARMAL KAPI', d: [-40, -24] }, { at: [4.5, 1.6, 5.5], text: 'ROBOT KOL', d: [76, -24] }, { at: [6.5, 0.2, 6.5], text: 'HURDA', d: [56, 10] },
    { at: [7.5, 1.0, 4.5], text: 'MONTAJCI', kind: 'ai', d: [50, -34] }, { at: [1.2, 0.0, 4.5], text: 'SARI-SİYAH HAT', d: [-70, 26] }],
  kit: true };
const MKroom = { obj: [F('MARS_R', wl(3, 6)), wl(1, 1), { t: 'bridge', free: true, x: 2.0, z: 1.5, dir: 'x' }, { t: 'wall2', u: 2, v: 1 }, { t: 'wall3', u: 4, v: 1 }, { t: 'core', free: true, x: 6.0, z: 2.0 }, { t: 'rubble', u: 3, v: 4 }, { t: 'trench', u: 1, v: 6, len: 3 },
  { ...ENTRY(-0.4, 3.5), sign: sign('GİRİŞ') }, { t: 'door', x: 8.4, z: 5.0, r: -PI / 2, w: 1.6, h: 1.3, open: 0.0, lamp: 0x46ff8c, sign: sign('GEÇİT', '#1f6b3c', '#f2f6ef') }] };
STATES.MK = { ai: 'MARS', light2: [{ c: 0xff7a4a, i: 0.75, pos: [11, 3, 13] }], boards: [{ room: MKroom, team: [], mach: [{ t: 'itkiDrone', u: 5, v: 5, hp: [2, 2], r: PI * 0.8 }], hl: { rule: [...SH([[5, 7], [6, 7]])] } }],
  labels: [{ at: [1.5, 0.6, 1.5], text: 'KARGO TORBASI · KAYIŞLI KASA', d: [-100, -46] }, { at: [2.0, 0.6, 1.5], text: 'AĞ KÖPRÜ', d: [-30, -112] }, { at: [2.5, 0.6, 1.5], text: 'MODÜL PANELİ', d: [96, -54] }, { at: [4.5, 0.6, 1.5], text: 'AYRIK · KAYIŞLI KASA', d: [50, -40] },
    { at: [6.0, 2.0, 2.0], text: 'ÇEKİRDEK · 2×2', kind: 'ai', d: [0, -30] }, { at: [3.5, 0.6, 4.5], text: 'GEDİK · SÜZÜLEN MOLOZ', d: [-10, -50] }, { at: [2.5, 0.0, 6.5], text: 'KANAL · HAVA KANALI', d: [-20, 40] },
    { at: [-0.4, 1.5, 3.5], text: 'GİRİŞ · HAVA KİLİDİ AÇIK', d: [-30, -24] }, { at: [8.4, 1.5, 5.0], text: 'GEÇİT · KAPALI, BASINÇ', kind: 'gate', d: [40, -20] }, { at: [5.5, 1.3, 5.5], text: 'İTKİ DRONU', kind: 'ai', d: [10, -40] }, { at: [6.0, 0.02, 7.5], text: 'SİPER · 2 KARE', d: [60, 40] }, { at: [3.5, 0.6, 6.5], text: 'REAKTÖR · SOĞUTUCU TANKI', d: [-40, -60] }],
  kit: true };
// =====================================================================================================
// TK · TESSEL kendi kiti (jk, Ek 3): konteyner istifi, soğutmalı konteyner, twistlok köprüsü, ezik sac gediği, vinç rayı, elektrikli kanal (bölge özelliği),
// liman kapısı; kural nesneleri: inmiş konteyner, boş iniş yeri (çift çerçeve), VİNÇ BEKLER; imza Mühürleyici ve kurduğu kalas
// =====================================================================================================
const TKroom = { obj: [wl(1, 1), wl(2, 1), { t: 'bridge', free: true, x: 2.0, z: 1.5, dir: 'x' }, { t: 'wall2', u: 4, v: 1 }, { t: 'rubble', u: 3, v: 2 },
  { t: 'trench', u: 1, v: 3, len: 3 }, { t: 'trench', u: 1, v: 5, len: 3, kit: 'channelLive' }, { ...ENTRY(-0.4, 1.5), sign: sign('GİRİŞ') },
  { t: 'cargo', free: true, x: 6.5, z: 1.5, hang: 0.0, top: 1.3 }, crateAt(6, 5), { t: 'kalas', u: 2, v: 7 }] };
STATES.TK = { ai: 'TESSEL', rc: LANE.A, boards: [{ room: TKroom, team: [], mach: [{ t: 'sealer', u: 3, v: 7, hp: [3, 3], r: -PI / 2 - 0.25 }],
    hl: { rule: [{ u: 6, v: 3, k: 'land', icon: 'hook' }, { u: 6, v: 5, k: 'land', icon: 'hook' }] } }],
  rlabels: [{ at: [6.5, 0.5, 5.5], text: 'VİNÇ BEKLER', dashed: true, icon: true, d: [96, 30] }],
  labels: [{ at: [1.5, 0.6, 1.5], text: 'İSTİF · İKİ KAT KONTEYNER', d: [-96, -46] }, { at: [2.0, 0.6, 1.5], text: 'TWİSTLOK KÖPRÜ', d: [40, -84] }, { at: [4.5, 0.6, 1.5], text: 'ÇEŞİT · SOĞUTMALI', d: [10, -50] },
    { at: [3.5, 0.1, 2.5], text: 'GEDİK · EZİK SAC', d: [60, 30] }, { at: [2.0, 0.0, 3.5], text: 'KANAL · VİNÇ RAYI', d: [-40, 38] }, { at: [2.0, 0.0, 5.5], text: 'ELEKTRİKLİ KANAL · BARA', d: [-120, 34] },
    { at: [-0.4, 1.4, 1.5], text: 'GİRİŞ · LİMAN KAPISI', d: [-40, -24] }, { at: [6.5, 0.7, 1.5], text: 'KONTEYNER · GEÇİLMEZ', d: [90, -40] }, { at: [6.5, 0.0, 3.5], text: 'İNİŞ YERİ · ÇİFT ÇERÇEVE', d: [110, 10] },
    { at: [3.5, 0.9, 7.5], text: 'MÜHÜRLEYİCİ', kind: 'ai', d: [80, -30] }, { at: [2.5, 0.5, 7.5], text: 'KALAS · KIRILIR', d: [-40, 64] }],
  kit: true };

// =====================================================================================================
// Ek 3 · Mars kanatlarının kitleri (etiketsiz, yan yana karşılaştırma): MKY Yaşam halkası (MARS), MKR Reaktör modülü (MARS_R), MKC Çekirdek modülü (MARS_C)
// =====================================================================================================
const WROOM = (withCore) => ({ obj: [wl(1, 1), { t: 'bridge', free: true, x: 2.0, z: 1.5, dir: 'x' }, wl(2, 1), { t: 'wall2', u: 4, v: 1 }, { t: 'wall3', u: 5, v: 1 }, wl(1, 2), { t: 'rubble', u: 3, v: 4 }, { t: 'trench', u: 1, v: 6, len: 3 },
  { ...ENTRY(-0.4, 3.5), sign: sign('GİRİŞ') }, { t: 'door', x: 8.4, z: 5.0, r: -PI / 2, w: 1.6, h: 1.3, open: 0.0, lamp: 0x46ff8c, sign: sign('GEÇİT', '#1f6b3c', '#f2f6ef') }, ...(withCore ? [{ t: 'core', free: true, x: 6.0, z: 4.0 }] : [{ t: 'crate', u: 6, v: 3, r: PI / 2 }])] });
for (const [id, ai, c, src] of [['MKY', 'MARS', false, 'A13C'], ['MKR', 'MARS_R', false, 'A13B'], ['MKC', 'MARS_C', true, 'A13']]) STATES[id] = { ai, light2: STATES[src].light2, boards: [{ room: WROOM(c), team: [], mach: [], hl: { rule: [...SH([[5, 7], [6, 7]])] } }], kit: true };

// =====================================================================================================
// A10B · WAYPOINT · dönüş: Teknisyen geçitte, yetenek kullanılmadı → AYIR açık; bağlantıya 2 kare yakın robot kesik çerçeve ve "TAKİP EDER"
// =====================================================================================================
const A10Bteam = [at(AG, 7, 2, { tagD: [-56, 30] }), at(WA, 7, 3, { tagD: [-40, 40] }), at(QU, 6, 1, { load: true, tagD: [-70, 20] })];
const A10Bmach = [{ t: 'robot', u: 5, v: 3, hp: [2, 2], flag: { n: 1 }, tagD: [-74, 30], r: -PI / 2 - 0.4 }, { t: 'buffer', u: 2, v: 6, hp: [3, 3], flag: { n: 2 }, r: 0.2 }];
STATES.A10B = { ai: 'WAYPOINT', rc: LANE.A, boards: [{ room: A10room, team: A10Bteam, mach: A10Bmach, floor: [edgeStrip('n'), edgeStrip('s')],
    hl: { sel: [7, 2], gate: [[7, 2], [7, 3]], rule: [{ u: 5, v: 3, k: 'next' }] } }],
  arc: [{ from: [5, 3, 0.9], to: [8, 3, 0.9], bulge: 60 }],
  rlabels: [{ at: [5.5, 0.9, 3.5], text: 'TAKİP EDER', dashed: true, icon: true, d: [-170, 70] }],
  labels: [{ at: [8.2, 1.0, 2.5], text: 'GEÇİT · BAĞLANTI', kind: 'gate', d: [44, -10] }, { at: [-0.4, 1.6, 4.0], text: 'GİRİŞ', d: [-6, -20] }],
  ui: { mission: MF({ turn: 5, turns: 6, room: 'Ara oda · Ayıklama vagonu', obj: 'Dönüş · geçit 2-H6/H5', objSub: 'yükü geri taşı: GEÇ ya da AYIR' }), radio: 1,
    loc: LOC('SEVKİYAT KATARI', 'WAYPOINT', '02', 2, 'Ayıklama vagonu · ara oda', BX(2)),
    rule: { name: 'KATAR', text: 'Vagonların kuzey ve güney kenarı açıktır; dışarı itilen düşer: makine yok olur, ekip üyesi yaralı döner.', scope: 'ara oda · hedef', status: { now: false, t: 'HEP AÇIK', sub: 'geçide yakın makine TAKİP EDER' } },
    ability: { k: 'T', title: 'Agnes · Teknisyen', rows: [['Hareket', null, '4 kare · kullanıldı', 'used', '↗'], ['Sabotaj', 'Q', 'bitişik · −1, iter', '', '⚡'], ['AYIR', null, 'geçitte · vagonu ayırır', 'on', '↔'], ['Zırh plakası', 'R', 'ilk hasarı karşılar', '', '▣']] },
    gateBar: { items: [['GEÇ', 'go'], ['AYIR', 'rule']], note: 'TAKİP EDER · 1 makine' },
    team: team3([{ sel: true, usedMove: true }, {}, { load: true }]) } };

for (const s of ['A13', 'A13B', 'A13C', 'MK']) if (STATES[s]?.ui) STATES[s].ui.rc = LANE.B;
