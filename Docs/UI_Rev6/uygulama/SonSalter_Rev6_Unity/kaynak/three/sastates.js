// Ek 1 · An kareleri (A1–A8): yerin kuralının en okunur anı. Kare: u 0..7 = A..H, v 0..7 = satır 8..1.
import { L, reach } from './sstates.js';
const PI = Math.PI, sq = (u, v) => 'ABCDEFGH'[u] + (8 - v);
// Ek 3 · şart renk ailesi önerisi: renk kuralın türünü, desen ve glif kimliğini taşır. A HAREKET (mor, Ek 1/2 ailesi), B ISI (gülkurusu), C ORTAM (camgöbeği).
// ink/mark/fill: tahta işareti · stroke/bg/text/lab/solid/sh: tahta çipleri · uiText/uiMark/uiBg: şart kartı ve tur şeridi
export const LANE = {
  A: { id: 'hareket', ink: '#3D1C70', mark: '#7A44C8', fill: '#C7A8F0', stroke: '#A57CEB', bg: '#2A1F3A', text: '#E4D4FF', lab: '#D9C4FA', solid: '#7A44C8', sh: 'rgba(122,68,200,0.6)', uiText: '#C9AAF2', uiMark: '#9B6BE6', uiBg: 'rgba(155,107,230,0.16)' },
  B: { id: 'isi', ink: '#7B2458', mark: '#CB57B5', fill: '#F9BCEA', stroke: '#E07CC8', bg: '#3A1730', text: '#FBD5F0', lab: '#F6C6EA', solid: '#A63C93', sh: 'rgba(203,87,181,0.6)', uiText: '#F4B6E4', uiMark: '#D86BC2', uiBg: 'rgba(203,87,181,0.16)' },
  C: { id: 'ortam', ink: '#0B4F57', mark: '#13909A', fill: '#A9DCE3', stroke: '#3FB6C0', bg: '#0F2E33', text: '#CFF3F7', lab: '#BDEBF0', solid: '#0E7882', sh: 'rgba(19,144,154,0.6)', uiText: '#9EDDE4', uiMark: '#3FB6C0', uiBg: 'rgba(19,144,154,0.18)' },
};
const sign = (text, bg = '#1d2022', fg = '#e9e4d6') => ({ text, bg, fg });
const GATE = (x, z, r, open = 0.8) => ({ t: 'door', x, z, r, w: 1.6, h: 1.3, open, lamp: 0x46ff8c, sign: sign('GEÇİT', '#1f6b3c', '#f2f6ef') });
const ENTRY = (x, z, r, open = 0.75) => ({ t: 'door', x, z, r, w: 1.6, h: 1.3, open, lamp: 0xffb347, sign: sign('GİRİŞ') });
const wl = (u, v, o = {}) => ({ t: 'wall', u, v, ...o });
// ekip
const AG = { k: 'T', n: 'Agnes', role: 'Teknisyen', hp: [2, 2], armor: true, mov: 4, pow: 1, kit: 'Teknisyen kiti · Zırh plakası' };
const WA = { k: 'E', n: 'Walter', role: 'EMP uzmanı', hp: [4, 4], armor: true, mov: 2, pow: 1, kit: 'EMP kiti · Zırh plakası' };
const QU = { k: 'A', n: 'Quinn', role: 'Analist', hp: [4, 4], mov: 2, pow: 1, kit: 'Analist kiti' };
const at = (p, u, v, o = {}) => ({ ...p, u, v, ...o });
const team3 = (o = [{}, {}, {}]) => [AG, WA, QU].map((p, i) => ({ ...p, ...o[i] }));
const MF = (o) => ({ chip: { kind: 'ok', t: 'SIRA SENDE' }, foot: { trust: 10, civ: 2 }, hw: null, ...o });
const LOC = (fac, ai, wing, pafta, room, boxes) => ({ head: `Kanat ${wing} · Pafta ${pafta}/3`, facility: fac, room, ai, boxes });
const BX = (here) => [['01', here === 1 ? 'BURADA' : 'GEÇİLDİ', here === 1 ? 'here' : 'passed'], ['02', here === 2 ? 'BURADA' : here > 2 ? 'GEÇİLDİ' : 'KAYITLI', here === 2 ? 'here' : here > 2 ? 'passed' : 'logged'], ['03', here === 3 ? 'BURADA' : 'PLAN YOK', here === 3 ? 'here' : 'none']];

// ---------------- A1 · TESSEL · Konteyner limanı · İSTİF ----------------
const A1room = { obj: [{ t: 'trench', u: 1, v: 0, len: 6 }, { t: 'craneLeg', free: true, x: 5.5, z: 0.5, beam: 8.6, trolley: 3.0 }, wl(0, 0), wl(7, 0), wl(0, 5), wl(0, 6), wl(4, 6), wl(5, 6), wl(7, 5), wl(7, 6), wl(3, 1), { t: 'cargo', free: true, x: 5.5, z: 3.5, hang: 1.22, top: 4.02 },
  ENTRY(-0.4, 3.0, undefined), GATE(8.4, 3.5, undefined)] };
const A1team = [at(AG, 2, 4), at(WA, 5, 3, { tagD: [-48, 30] }), at(QU, 3, 5)];
const A1mach = [{ t: 'robot', u: 6, v: 4, hp: [2, 2], flag: { n: 2 }, intent: [{ to: [5, 4], kind: 'move' }], r: -PI / 2 - 0.3 }, { t: 'drone', u: 2, v: 1, hp: [2, 2], flag: { n: 1 }, intent: [{ to: [2, 4], kind: 'attack', curve: 0.5 }], r: PI * 0.8 }];
const craneShadow = { x: 4.7, z: -0.42, w: 0.6, d: 8.84, ppu: 120, ro: 1, draw: (x, W, H, pp) => { const g = x.createLinearGradient(0, 0, W, 0); g.addColorStop(0, 'rgba(18,20,24,0)'); g.addColorStop(0.15, 'rgba(18,20,24,0.27)'); g.addColorStop(0.85, 'rgba(18,20,24,0.27)'); g.addColorStop(1, 'rgba(18,20,24,0)'); x.fillStyle = g; x.fillRect(0, 0, W, H);
  x.fillStyle = 'rgba(18,20,24,0.34)'; x.fillRect(0.0 * pp, 0.42 * pp + 2.75 * pp, W, 0.5 * pp); x.strokeStyle = 'rgba(18,20,24,0.28)'; x.lineWidth = 3; for (const xx of [0.14 * pp, W - 0.14 * pp]) { x.beginPath(); x.moveTo(xx, 0); x.lineTo(xx, H); x.stroke(); } } };
const dropShadow = { x: 5.0, z: 3.0, w: 1, d: 1, ppu: 200, ro: 3, draw: (x, W, H) => { const g = x.createRadialGradient(W / 2, H / 2, 10, W / 2, H / 2, W * 0.62); g.addColorStop(0, 'rgba(15,12,22,0.42)'); g.addColorStop(0.7, 'rgba(15,12,22,0.25)'); g.addColorStop(1, 'rgba(15,12,22,0)'); x.fillStyle = g; x.fillRect(0, 0, W, H); } };
export const STATES = {
  A1: { ai: 'TESSEL', rc: LANE.A, boards: [{ room: A1room, team: A1team, mach: A1mach, floor: [craneShadow, dropShadow],
      hl: { gate: [[7, 3], [7, 4]], rule: [{ u: 2, v: 3, k: 'land', icon: 'hook' }, { u: 5, v: 3, k: 'event', icon: 'hook', ro: 2 }, { u: 6, v: 3, k: 'preview' }] } }],
    push: [{ from: [5, 3], to: [6, 3] }],
    rlabels: [{ at: [5.5, 2.95, 3.5], text: 'VİNÇ 1', solid: true, icon: true, d: [0, -26] }],
    rdmg: [{ at: [5.5, 0.4, 3.5], text: '−1', d: [-58, -6] }],
    labels: [{ at: [8.2, 1.0, 3.5], text: 'GEÇİT', kind: 'gate', d: [44, 8] }, { at: [-0.4, 1.6, 3.0], text: 'GİRİŞ', d: [-6, -20] }],
    ui: { mission: MF({ turn: 4, turns: 6, events: [2, 4, 6], room: 'Ara oda · Vinç altı', obj: 'İleri geçit · 2-H5/H4', objSub: 'ekibi geçide götür, sonra GEÇ' }), radio: 2,
      loc: LOC('KONTEYNER LİMANI', 'TESSEL', '02', 2, 'Vinç altı · ara oda', BX(2)),
      rule: { name: 'İSTİF', text: 'Vinç çift turların sonunda işaretli konteyneri öbür işaretli yere taşır. İniş yerindeki birim 1 hasar alır ve konteynerin gidiş yönünde bir kare itilir.', scope: 'ara oda · hedef', status: { now: true, t: 'VİNÇ 1', sub: 'konteyner 2-F5’e iner' } },
      guide: { step: 'İlk kez', title: 'VİNÇ KARELERİ', text: 'Çift çerçeveli iki kare vincin iniş yerleri. Çift turların sonunda konteyner öbürüne iner: altındaki 1 hasar alır ve gidiş yönünde bir kare itilir. İniş karesine nesne koyarsan vinç bekler.', actions: [['ANLADIM', 'left']] },
      team: team3([{}, { hp: [4, 4] }, {}]) } },
};

// ---------------- ortak parçalar (A2–A8) ----------------
const SOUTH_ENTRY = (open = 0.75) => ({ t: 'door', x: 4.0, z: 8.4, r: 0, w: 1.6, h: 1.3, open, lamp: 0xffb347, sign: sign('GİRİŞ') });
const ENTRY_LBL = { at: [4.0, 1.5, 8.4], text: 'GİRİŞ', d: [26, -6] };
const crateAt = (u, v, r = PI / 2) => ({ t: 'crate', u, v, r });
const HEDEF = (fac, ai, wing, room, o) => ({ loc: LOC(fac, ai, '02', 3, `${wing} · hedef`, BX(3)), mission: MF({ turns: 10, room: `Hedef · ${wing}`, objSub: 'kasayı aç, yükü al, aynı yoldan dön', ...o }) });
const iceFloor = (cells) => cells.map(([u, v]) => ({ x: u, z: v, w: 1, d: 1, ppu: 220, ro: 2, draw: (x, W, H) => { x.fillStyle = 'rgba(232,246,252,0.66)'; x.fillRect(0, 0, W, H);
  x.save(); x.beginPath(); x.rect(18, 18, W - 36, H - 36); x.clip(); x.strokeStyle = 'rgba(110,165,198,0.95)'; x.lineWidth = 4; const sp = 28; for (let i = -H; i < W + H; i += sp) { x.beginPath(); x.moveTo(i, 0); x.lineTo(i + H, H); x.stroke(); x.beginPath(); x.moveTo(i, H); x.lineTo(i + H, 0); x.stroke(); } x.restore();
  x.strokeStyle = '#d33a2c'; x.lineWidth = 7; x.setLineDash([22, 14]); x.strokeRect(9, 9, W - 18, H - 18); } }));

// ---------------- A2 · HEADWATER · Kereste fabrikası · YANGIN ----------------
const A2room = { obj: [{ t: 'trench', u: 2, v: 0, len: 4 }, wl(0, 0), wl(1, 0), wl(6, 0), wl(7, 0), wl(7, 1), wl(0, 4), wl(0, 5), wl(7, 6), wl(6, 7), wl(7, 7), crateAt(1, 2),
  { t: 'logs', u: 4, v: 3, burn: true }, { t: 'logs', u: 2, v: 5 }, { t: 'logs', u: 5, v: 6 }, { t: 'ash', u: 6, v: 4 }, SOUTH_ENTRY()] };
const A2team = [at(AG, 2, 6), at(WA, 2, 2), at(QU, 4, 4, { tagD: [-56, 30] })];
const A2mach = [{ t: 'flamer', u: 4, v: 1, hp: [3, 3], flag: { n: 1 }, intent: [{ to: [4, 4], kind: 'attack', curve: 0.25 }], r: 0 }, { t: 'robot', u: 6, v: 2, hp: [2, 2], flag: { n: 2 }, intent: [{ to: [5, 2], kind: 'move' }], r: -PI / 2 - 0.3 }];
// ---------------- A3 · CAIRN · Bakır izabe tesisi · DÖKÜM OLUĞU ----------------
const A3room = { obj: [{ t: 'trough', u: 1, v: 3, len: 6 }, { t: 'trough', u: 6, v: 5, len: 3, dir: 'z' }, wl(0, 0), wl(1, 0), wl(7, 0), wl(7, 1), { t: 'wall2', u: 2, v: 1 }, { t: 'wall2', u: 0, v: 6 }, wl(0, 7), crateAt(6, 1), SOUTH_ENTRY()] };
const A3team = [at(AG, 5, 4), at(WA, 3, 4, { sel: true }), at(QU, 1, 5)];
const A3mach = [{ t: 'mortar', u: 6, v: 2, hp: [3, 3], flag: { n: 1 }, flagD: [16, 0], intent: [{ to: [5, 4], kind: 'attack', curve: 1.1 }], r: PI * 1.05 }, { t: 'hotRobot', u: 3, v: 3, sink: 0.1, hp: [2, 2], flag: { n: 2 }, tagD: [-74, 4], flagD: [26, -4], r: -PI / 2 + 0.3 }];
// ---------------- A4 · EMBER · Akaryakıt deposu · VARİL ----------------
const A4room = { obj: [{ t: 'trench', u: 1, v: 0, len: 4 }, wl(0, 0), wl(6, 0), wl(7, 0), { t: 'wall2', u: 0, v: 4 }, { t: 'wall2', u: 0, v: 5 }, { t: 'wall2', u: 7, v: 5 }, wl(7, 6), crateAt(2, 1),
  { t: 'barrel', u: 6, v: 4, fuse: true }, { t: 'barrel', u: 1, v: 4 }, SOUTH_ENTRY()] };
const A4team = [at(AG, 2, 6, { sel: true }), at(WA, 1, 2), at(QU, 3, 4)];
const A4mach = [{ t: 'robot', u: 6, v: 3, hp: [2, 2], flag: { n: 1 }, tagD: [-60, 30], intent: [{ to: [3, 4], kind: 'attack', curve: 0.3 }], r: PI * 0.8 }, { t: 'drone', u: 4, v: 1, hp: [2, 2], flag: { n: 2 }, intent: [{ to: [1, 2], kind: 'attack', curve: 0.35 }], r: PI * 0.75 }, { t: 'bomber', u: 6, v: 5, hp: [1, 1], flag: { n: 3 }, r: PI * 1.1 }];
// ---------------- A5 · SOLACE · Gökdelen · ASANSÖR ----------------
const A5room = { obj: [{ t: 'shaft', u: 2, v: 0, stop: 'A', cabin: true }, { t: 'shaft', u: 7, v: 5, stop: 'B', r: -PI / 2 }, wl(0, 2), wl(0, 3), wl(5, 0), wl(6, 0), { t: 'wall2', u: 4, v: 5 }, { t: 'wall2', u: 3, v: 5 }, wl(7, 1), crateAt(6, 6), { ...SOUTH_ENTRY(), t: 'door' }] };
const A5team = [at(WA, 1, 1, { tagD: [-52, 26] }), at(AG, 4, 3), at(QU, 1, 6)];
const A5mach = [{ t: 'shieldDrone', u: 2, v: 0, dv: 0.02, hp: [2, 2], flag: { n: 2 }, flagD: [-40, -6], tagD: [62, -10], intent: [{ to: [4, 1], kind: 'shield', curve: 0.5 }], r: PI * 0.25 }, { t: 'robot', u: 4, v: 1, hp: [2, 2], flag: { n: 1 }, intent: [{ to: [4, 2], kind: 'attack' }], r: PI * 0.1 }, { t: 'robot', u: 6, v: 3, hp: [2, 2], flag: { n: 3 }, intent: [{ to: [5, 3], kind: 'move' }], r: -PI / 2 }];
// ---------------- A6 · EDDY · Sel basmış çarşı · GİRDAP ----------------
const A6room = { obj: [wl(0, 0), wl(1, 0), wl(7, 0), wl(7, 1), { t: 'wall2', u: 0, v: 3, sign: 'TAMİR' }, { t: 'wall2', u: 3, v: 6, sign: 'SERVİS' }, { t: 'wall2', u: 6, v: 6, sign: 'PARÇA' }, wl(0, 6), crateAt(6, 0), { t: 'manhole', u: 4, v: 4 }, SOUTH_ENTRY()] };
const A6team = [at(AG, 2, 2), at(WA, 7, 4), at(QU, 1, 5)];
const A6mach = [{ t: 'copier', u: 3, v: 4, hp: [2, 2], flag: { n: 1 }, r: PI * 0.5 }, { t: 'copier', copy: true, u: 4, v: 5, hp: [1, 1], label: 'KOPYA', r: PI }, { t: 'robot', u: 4, v: 1, hp: [2, 2], flag: { n: 2 }, intent: [{ to: [2, 2], kind: 'attack', curve: 0.3 }], r: PI * 0.8 }];
// ---------------- A7 · QUORUM · Denizaltı · SU BASMIŞ BÖLME ----------------
const A7room = { obj: [wl(0, 0), wl(1, 0), wl(2, 0), wl(3, 0), wl(5, 0), wl(6, 0), wl(7, 0), { t: 'wall2', u: 1, v: 1 }, { t: 'wall2', u: 2, v: 1 }, { t: 'wall2', u: 5, v: 1 }, { t: 'wall2', u: 6, v: 1 },
  { t: 'wall2', u: 1, v: 6 }, { t: 'wall2', u: 2, v: 6 }, { t: 'wall2', u: 5, v: 6 }, { t: 'wall2', u: 6, v: 6 }, wl(0, 7), wl(7, 7), { t: 'pool', u: 2, v: 3, w: 2, d: 2 }, { t: 'pool', u: 5, v: 2, w: 2, d: 3 }, crateAt(7, 3), { t: 'door', x: -0.4, z: 4.0, w: 1.4, h: 1.3, open: 0.8, lamp: 0xffb347, sign: sign('GİRİŞ') }] };
const A7team = [at(WA, 3, 3, { tagD: [-50, 34] }), at(AG, 3, 5), at(QU, 1, 3)];
const A7mach = [{ t: 'locker2', u: 4, v: 3, hp: [3, 3], flag: { n: 1 }, tagD: [56, 10], intent: [{ to: [3, 3], kind: 'attack', curve: 0.4 }], r: PI * 1.25 }, { t: 'robot', u: 6, v: 5, hp: [2, 2], flag: { n: 2 }, intent: [{ to: [4, 5], kind: 'move' }], r: -PI / 2 }];
// ---------------- A8 · BOREALIS · Kutup veri merkezi · SOĞUK KORİDOR ----------------
const A8room = { obj: [...[1, 2, 3, 4, 5, 6].map((u) => ({ t: 'wall2', u, v: 3 })), ...[1, 2, 3, 4, 5, 6].map((u) => ({ t: 'wall2', u, v: 5, back: true })), { t: 'trench', u: 1, v: 0, len: 4 }, wl(7, 0), wl(0, 6), wl(0, 7), crateAt(6, 1), SOUTH_ENTRY()] };
const A8team = [at(QU, 3, 4, { tagD: [-52, 30] }), at(WA, 6, 2), at(AG, 1, 6)];
const A8mach = [{ t: 'frostDrone', u: 2, v: 1, hp: [2, 2], flag: { n: 2 }, intent: [{ to: [1, 1], kind: 'move' }], r: PI * 0.7 }, { t: 'robot', u: 6, v: 4, hp: [2, 2], flag: { n: 1 }, intent: [{ to: [3, 4], kind: 'attack', curve: 0.35 }], r: -PI / 2 }];

Object.assign(STATES, {
  A2: { ai: 'HEADWATER', rc: LANE.B, boards: [{ room: A2room, team: A2team, mach: A2mach, hl: { target: [[4, 4]], rule: [{ u: 4, v: 3, k: 'event', icon: 'flame' }, { u: 2, v: 5, k: 'thin' }, { u: 5, v: 6, k: 'thin' }] } }],
    rlabels: [{ at: [4.5, 1.75, 3.5], text: 'YANAR 1', solid: true, icon: true, d: [0, -18] }, { at: [6.5, 0.05, 4.5], text: 'KÜL', d: [0, -26], dashed: true }, { at: [2.5, 0.9, 5.5], text: 'KERESTE', d: [0, -22], dashed: true }],
    labels: [{ at: [1.5, 0.8, 2.5], text: 'İKMAL KASASI', kind: 'crate', d: [-56, -24] }, ENTRY_LBL],
    ui: { ...HEDEF('KERESTE FABRİKASI', 'HEADWATER', 'Hızar holü', null, { turn: 5, events: [5], obj: 'İkmal kasası · 3-B6' }), radio: 2,
      rule: { name: 'YANGIN', text: 'Atış, alev ya da patlama değen kereste yığını bir tur sonra yanar ve yok olur.', scope: 'ara oda · hedef', status: { now: true, t: 'YANAR 1', sub: '3-E5 yığını yanar' } },
      inspect: { y: 520, title: '3-E5 · KERESTE YIĞINI', lines: [{ chip: [['YANAR 1', 'rule']], t: 'bu tur sonunda yok olur' }, { t: 'Arkasındaki Quinn açıkta kalır.', px: 17 }, { t: 'Sabotaj, dinamit ve EMP tutuşturmaz.', c: 'ink2' }], hint: 'siper iki taraf için de geçici' },
      team: team3() } },
  A3: { ai: 'CAIRN', rc: LANE.B, boards: [{ room: A3room, team: A3team, mach: A3mach, hl: { target: [[5, 4]], rule: [{ u: 1, v: 3, w: 6, d: 1, k: 'solid' }, { u: 6, v: 5, w: 1, d: 3, k: 'solid' }] } }],
    rlabels: [{ at: [1.0, 0.05, 3.5], text: 'DÖKÜM · GEÇİLİR, DURULMAZ', d: [-40, 40] }],
    rdmg: [{ at: [3.5, 0.95, 3.5], text: '−1 · TUR SONU', d: [-104, -16], lead: true }],
    labels: [{ at: [6.5, 0.8, 1.5], text: 'İKMAL KASASI', kind: 'crate', d: [0, -22] }, ENTRY_LBL],
    ui: { ...HEDEF('BAKIR İZABE TESİSİ', 'CAIRN', 'Döküm holü', null, { turn: 3, obj: 'İkmal kasası · 3-G7' }), radio: 1,
      rule: { name: 'DÖKÜM OLUĞU', text: 'Tur sonunda erimiş metal oluğunda duran her birim 1 hasar alır. Oluk geçilir, üstünde durulmaz.', scope: 'ara oda · hedef', status: { now: false, t: 'HEP AÇIK', sub: 'takvimi yok' } },
      inspect: { y: 'auto', title: '3-D5 · DÖKÜM OLUĞU', lines: [{ chip: [['−1 · TUR SONU', 'rule']], t: 'durursa' }, { t: 'Bakım robotu olukta: kızardı.', px: 17 }, { t: 'Yürüyüş üstünden geçer, durulmaz.', c: 'ink2' }], hint: 'havan 1 kare yürür: oluk ona hendek' },
      team: team3([{}, { sel: true }, {}]) } },
  A4: { ai: 'EMBER', rc: LANE.B, boards: [{ room: A4room, team: A4team, mach: A4mach, hl: { rule: [{ u: 6, v: 4, k: 'event', icon: 'barrel' }, { u: 5, v: 4, k: 'event' }, { u: 7, v: 4, k: 'event' }, { u: 6, v: 3, k: 'event' }, { u: 6, v: 5, k: 'event' }] } }],
    rlabels: [{ at: [6.5, 1.35, 4.5], text: 'VARİL 1', solid: true, icon: true, d: [0, -22] }, { at: [1.5, 1.0, 4.5], text: 'VARİL', d: [0, -20], dashed: true }, { at: [5.5, 0.02, 4.5], text: 'DÖRT YAN · −1', d: [34, 96], lead: true }],
    labels: [{ at: [2.5, 0.8, 1.5], text: 'İKMAL KASASI', kind: 'crate', d: [-10, -22] }, ENTRY_LBL],
    ui: { ...HEDEF('AKARYAKIT DEPOSU', 'EMBER', 'Varil ambarı', null, { turn: 6, events: [6], obj: 'İkmal kasası · 3-C7' }), radio: 2,
      rule: { name: 'VARİL', text: 'Darbe alan varil bir tur sonra patlar; dört yanındaki herkes 1 hasar alır.', scope: 'ara oda · hedef', status: { now: true, t: 'VARİL 1', sub: '3-G4 varili patlar' } },
      inspect: { y: 520, title: '3-G4 · VARİL', lines: [{ chip: [['VARİL 1', 'rule'], ['DÖRT YAN', 'rule']] }, { t: 'Dört yanındaki herkes 1 hasar alır.', px: 17 }, { t: 'Patlayan robot da patlarsa: iki patlama.', c: 'ink2' }], hint: 'tek, kırmızı bantlı ve tıpalı varil' },
      team: team3([{ sel: true, usedMove: true, usedAbil: true }, {}, {}]) } },
  A5: { ai: 'SOLACE', rc: LANE.A, boards: [{ room: A5room, team: A5team, mach: A5mach, hl: { rule: [{ u: 2, v: 0, k: 'event', icon: 'A', y: 0.008 }, { u: 7, v: 5, k: 'preview', icon: 'B' }] } }],
    arc: [{ from: [2, 0, 2.45], to: [7, 5, 2.45], bulge: 46 }],
    rlabels: [{ at: [5.0, 2.45, 3.0], text: 'KABİN 1 · A → B', solid: true, icon: true, d: [0, -23] }, { at: [7.0, 1.9, 5.5], text: 'B DURAĞI', d: [30, -6] }, { at: [3.4, 0.6, 0.7], text: 'KOPAR', d: [24, -50] }],
    labels: [{ at: [6.5, 0.8, 6.5], text: 'İKMAL KASASI', kind: 'crate', d: [0, -22] }, { at: [4.0, 1.5, 8.4], text: 'GİRİŞ', d: [26, -6] }],
    ui: { ...HEDEF('GÖKDELEN', 'SOLACE', 'Asansör holü', null, { turn: 4, events: [2, 4, 6, 8], obj: 'İkmal kasası · 3-G2' }), radio: 3,
      rule: { name: 'ASANSÖR', text: 'Kabin çift turlarda içindekini öbür durağa taşır; iniş durağı doluysa bekler.', scope: 'ara oda · hedef', status: { now: true, t: 'KABİN 1', sub: 'kabin A’dan B’ye' } },
      inspect: { y: 520, icon: null, titleC: 'ai', title: 'KALKAN DRONU · 3-C8', lines: [{ chip: [['KABİN 1', 'rule']], t: 'tur sonunda' }, { t: 'Bakım robotuna zırh veremez.', px: 17 }, { t: 'Turunu durakta bitiren makine de gider.', c: 'ink2' }], hint: 'kalkan niyeti kahverengi' },
      team: team3([{}, { usedMove: true, usedAbil: true }, {}]) } },
  A6: { ai: 'EDDY', boards: [{ room: A6room, team: A6team, mach: A6mach, floor: [waterFloorS()], hl: { rule: [{ u: 4, v: 4, k: 'event', icon: 'swirl', y: 0.02 }, { u: 3, v: 4, k: 'event', y: 0.02 }, { u: 5, v: 4, k: 'event', y: 0.02 }, { u: 4, v: 3, k: 'event', y: 0.02 }, { u: 4, v: 5, k: 'event', y: 0.02 }] } }],
    suck: [{ at: [4, 4] }],
    rlabels: [{ at: [4.5, 2.0, 4.5], text: 'GİRDAP · BU TUR SONU', solid: true, icon: true, d: [0, -12] }, { at: [4.5, 2.0, 4.5], text: 'ÇOĞALTICI ↔ KOPYA · ÇARPIŞIR', d: [0, 26] }],
    labels: [{ at: [6.5, 0.8, 0.5], text: 'İKMAL KASASI', kind: 'crate', d: [0, -22] }, ENTRY_LBL],
    ui: { ...HEDEF('SEL BASMIŞ ÇARŞI', 'EDDY', 'Kapalı pasaj', null, { turn: 3, events: [3, 6, 9], obj: 'İkmal kasası · 3-G8' }), radio: 1,
      rule: { name: 'GİRDAP', text: 'Rögar 3., 6. ve 9. tur sonunda açılır ve dört yanındakileri içine çeker.', scope: 'ara oda · hedef', status: { now: true, t: 'BU TUR SONU', sub: 'rögar 3-E4 açılır' } },
      inspect: { y: 520, title: '3-E4 · RÖGAR', lines: [{ chip: [['ÇEKER', 'rule'], ['ÇARPIŞIR', 'rule']] }, { t: 'Çoğaltıcı ve kopyası aynı emmede.', px: 17 }, { t: 'Sığ su yalnız zemin; kuralı yok.', c: 'ink2' }], hint: 'emme turu 3 · 6 · 9' },
      team: team3() } },
  A7: { ai: 'QUORUM', rc: LANE.C, boards: [{ room: A7room, team: A7team, mach: A7mach, hl: { rule: [{ u: 2, v: 3, w: 2, d: 2, k: 'flat', pat: 'wave2', y: 0.012 }, { u: 5, v: 2, w: 2, d: 3, k: 'flat', pat: 'wave2', y: 0.012 }] } }],
    rlabels: [{ at: [3.5, 1.15, 3.5], text: 'EYLEM YOK', solid: true, d: [-8, -22] }],
    labels: [{ at: [3.5, 1.15, 3.5], text: 'KİLİTLİ', kind: 'ai', d: [0, -60] }, { at: [7.5, 0.8, 3.5], text: 'İKMAL KASASI', kind: 'crate', d: [10, -22] }, { at: [-0.4, 1.5, 4.0], text: 'GİRİŞ', d: [-8, -20] }],
    ui: { ...HEDEF('DENİZALTI', 'QUORUM', 'Akü dairesi', null, { turn: 5, obj: 'İkmal kasası · 3-H5' }), radio: 3,
      rule: { name: 'SU BASMIŞ BÖLME', text: 'Su basmış karede duran birim eylem yapamaz, yalnız yürür. Islanan alet ve robot kısa devre yapar.', scope: 'ara oda · hedef', status: { now: false, t: 'HEP AÇIK', sub: 'kuru yol hep var' } },
      inspect: { y: 'auto', title: 'WALTER · 3-D5', lines: [{ chip: [['EYLEM YOK', 'rule'], ['KİLİTLİ', 'ai']] }, { t: 'Suda: yetenek ve iş yok, yalnız yürür.', px: 17 }, { t: 'Kilitliyken bu tur yürüyemez de.', c: 'ink2' }], hint: 'kuru yol mavi: 4. sıradan geç' },
      team: team3([{}, { hp: [4, 4], stamp: 'KİLİTLİ' }, {}]) } },
  A8: { ai: 'BOREALIS', rc: LANE.C, boards: [{ room: A8room, team: A8team, mach: A8mach, floor: iceFloor([[2, 4], [3, 4], [4, 4]]), hl: { rule: [{ u: 1, v: 4, w: 6, d: 1, k: 'flat', pat: 'lines3' }] } }],
    rlabels: [{ at: [6.6, 0.05, 4.5], text: 'SOĞUK KORİDOR', d: [70, 20] }],
    rdmg: [{ at: [3.5, 0.9, 4.5], text: 'DARBE +1', d: [-96, -6] }],
    labels: [{ at: [2.5, 0.05, 4.5], text: 'BUZ · 2 TUR', kind: 'ai', d: [-70, 30] }, { at: [6.5, 0.8, 1.5], text: 'İKMAL KASASI', kind: 'crate', d: [0, -22] }, ENTRY_LBL],
    ui: { ...HEDEF('KUTUP VERİ MERKEZİ', 'BOREALIS', 'Soğuk koridor', null, { turn: 6, obj: 'İkmal kasası · 3-G7' }), radio: 2,
      rule: { name: 'SOĞUK KORİDOR', text: 'Soğuk koridorda duran birim aldığı darbeden 1 fazla hasar alır (evre başına bir kez).', scope: 'ara oda · hedef', status: { now: false, t: 'HEP AÇIK', sub: 'takvimi yok' } },
      inspect: { y: 'auto', title: 'QUINN · 3-D4', lines: [{ chip: [['DARBE +1', 'rule'], ['BUZ · 2 TUR', 'ai']] }, { t: 'Robotun 1’lik atışı ona 2 vurur.', px: 17 }, { t: 'Buz yürüyüşünü koridorda bitirdi.', c: 'ink2' }], hint: 'kırağı dronu ateş etmez, buz atar' },
      team: team3() } },
});
function waterFloorS() { return { x: -0.42, z: -0.42, w: 8.84, d: 8.84, ppu: 70, lit: true, rough: 0.06, metal: 0.25, ro: 1, y: 0.014, draw: (x, W, H) => { x.fillStyle = 'rgba(58,112,118,0.38)'; x.fillRect(0, 0, W, H); let t = 7; const rn = () => ((t = (t * 9301 + 49297) % 233280) / 233280); x.strokeStyle = 'rgba(225,245,240,0.3)'; x.lineWidth = 2;
  for (let i = 0; i < 160; i++) { const cx = rn() * W, cy = rn() * H, rr = 8 + rn() * 26; x.beginPath(); x.ellipse(cx, cy, rr, rr * 0.55, 0, 0, Math.PI * (1 + rn())); x.stroke(); } } }; }

// =====================================================================================================
// Ek 2 · EDDY · HAVALİMANI TERMİNALİ · YÜRÜYEN YOL — E1 ara oda, E2 hedef oda, E3 kaçış, EK kit sayfası
// Yürüyüş: bant karesinden okun yönündeki bir sonraki bant karesine adım 0, öteki her adım 1 (binmek, yandan binmek, ters yön). Son adımla binen bandın kalanını bedava geçer (öneri).
// =====================================================================================================
const keyUV = (u, v) => u + ',' + v;
function walkArea(start, budget, belts, blockedList) { const blocked = new Set(blockedList.map(([u, v]) => keyUV(u, v))); const beltAt = new Map(); for (const b of belts) for (let i = 0; i < b.len; i++) beltAt.set(keyUV(b.u + i, b.v), b);
  const dist = new Map([[keyUV(...start), 0]]); const q = [[0, start]];
  while (q.length) { q.sort((a, b) => a[0] - b[0]); const [d, [u, v]] = q.shift(); if (d > (dist.get(keyUV(u, v)) ?? 1e9)) continue;
    for (const [du, dv] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) { const nu = u + du, nv = v + dv; if (nu < 0 || nu > 7 || nv < 0 || nv > 7) continue; const k2 = keyUV(nu, nv); if (blocked.has(k2)) continue;
      const b1 = beltAt.get(keyUV(u, v)), b2 = beltAt.get(k2); const free = b1 && b1 === b2 && dv === 0 && du === b1.flow; const nd = d + (free ? 0 : 1); if (nd > budget) continue; if (nd < (dist.get(k2) ?? 1e9)) { dist.set(k2, nd); q.push([nd, [nu, nv]]); } } }
  return [...dist.keys()].filter((k2) => k2 !== keyUV(...start)).map((k2) => k2.split(',').map(Number)); }
const solidOf = (room) => room.obj.filter((o) => !o.free && o.u !== undefined && o.t !== 'walkway' && o.t !== 'trench').map((o) => [o.u, o.v]);
const beltsOf = (room) => room.obj.filter((o) => o.t === 'walkway').map((o) => ({ u: o.u, v: o.v, len: o.len, flow: o.flow }));
const beltMarks = (room, stop) => room.obj.filter((o) => o.t === 'walkway').map((o) => ({ u: o.u, v: o.v, w: o.len, d: 1, k: stop ? 'beltStop' : 'belt', dir: o.flow, y: 0.0058 }));
const LOC_E = (pafta, room) => LOC('HAVALİMANI TERMİNALİ', 'EDDY', '02', pafta, `Kapı iskelesi · ${room}`, BX(pafta));
const RULE_E = (sub) => ({ name: 'YÜRÜYEN YOL', text: 'Yürüyen yolda okun yönüne atılan adım sayılmaz.', scope: 'ara oda · hedef', schema: 'belt', status: { now: false, t: 'HEP AÇIK', sub } });
const TEAM_E = (o = [{}, {}, {}]) => team3([{ mov: 3, ...o[0] }, { mov: 3, ...o[1] }, { mov: 4, ...o[2] }]);
const DOOR_W = (x, z, kind) => kind === 'gate' ? GATE(x, z, undefined) : ENTRY(x, z, undefined);

// ---------------- E1 · ara oda: Agnes seçili, yürüyüş alanı bant boyunca uzar, fare bandın ötesinde (2-G5) ----------------
const E1room = { obj: [{ t: 'walkway', u: 2, v: 4, len: 4, flow: 1 },
  wl(1, 0), wl(2, 0), { t: 'bridge', free: true, x: 2.0, z: 0.5 }, { t: 'wall2', u: 4, v: 0 }, { t: 'wall2', u: 5, v: 0 }, { t: 'wall3', u: 7, v: 0 }, { t: 'wall3', u: 4, v: 2 }, { t: 'civilT', u: 6, v: 1 },
  wl(0, 7), wl(1, 7), { t: 'bridge', free: true, x: 1.0, z: 7.5 }, { t: 'wall2', u: 4, v: 7 }, { t: 'wall2', u: 5, v: 7 }, { t: 'wall3', u: 3, v: 6 }, wl(7, 7), wl(7, 6),
  DOOR_W(-0.4, 4.0), DOOR_W(8.4, 4.0, 'gate')] };
const E1team = [at(AG, 1, 4, { sel: true }), at(WA, 0, 3), at(QU, 1, 5)];
const E1mach = [{ t: 'robot', u: 6, v: 2, hp: [2, 2], flag: { n: 1 }, intent: [{ to: [5, 2], kind: 'move' }], r: PI * 0.9 }, { t: 'drone', u: 5, v: 6, hp: [2, 2], flag: { n: 2 }, intent: [{ to: [4, 6], kind: 'move' }], r: PI * 0.8 }];
const E1walk = walkArea([1, 4], 3, beltsOf(E1room), [...solidOf(E1room), [0, 3], [1, 5], [6, 2], [5, 6]]);
// ---------------- E2/E3 · hedef oda: iki zıt bant (3. sıra doğuya, hedefe; 4. sıra batıya, çıkışa), uzak yarıda üç kopya dolabı ----------------
const E2room = (open) => ({ obj: [{ t: 'walkway', u: 2, v: 3, len: 4, flow: 1 }, { t: 'walkway', u: 2, v: 4, len: 4, flow: -1 },
  wl(1, 0), wl(2, 0), { t: 'bridge', free: true, x: 2.0, z: 0.5 }, { t: 'wall2', u: 3, v: 0 }, { t: 'wall3', u: 5, v: 0 }, { t: 'civilT', u: 3, v: 1 },
  { t: 'copyT', u: 7, v: 1, r: -PI / 2 }, { t: 'copyT', u: 7, v: 6, r: -PI / 2 }, { t: 'copyT', u: 4, v: 7, r: PI },
  { t: 'wall3', u: 2, v: 1 }, wl(0, 7), wl(1, 7), { t: 'bridge', free: true, x: 1.0, z: 7.5 }, { t: 'wall2', u: 6, v: 7 }, wl(7, 7), { ...crateAt(7, 3), open }, DOOR_W(-0.4, 4.0)] });
const E2r = E2room(false), E3r = E2room(true);
const E3walk = walkArea([6, 3], 4, beltsOf(E3r), [...solidOf(E3r), [0, 3], [1, 6], [7, 4], [5, 6]]);
// kit sayfası
const EKroom = { obj: [wl(1, 1), { t: 'bridge', free: true, x: 2.0, z: 1.5 }, wl(2, 1), { t: 'wall2', u: 3, v: 1 }, { t: 'wall3', u: 5, v: 1 }, { t: 'civilT', u: 6, v: 1 },
  { t: 'trench', u: 5, v: 6, len: 3 }, { t: 'rubble', u: 5, v: 3 }, { t: 'copyT', u: 6, v: 3, r: 0 },
  { t: 'walkway', u: 1, v: 4, len: 4, flow: 1 }, { t: 'walkway', u: 1, v: 5, len: 3, flow: -1 }, { t: 'walkway', u: 1, v: 6, len: 3, flow: 1 }, { ...ENTRY(4.5, -0.4, PI), sign: sign('GİRİŞ') }] };

Object.assign(STATES, {
  E1: { ai: 'EDDY', boards: [{ room: E1room, team: E1team, mach: E1mach, hl: { walk: E1walk, hover: [6, 3], sel: [1, 4], path: [[1, 4], [2, 4], [5, 4], [6, 4], [6, 3]], pathFree: [1], gate: [[7, 3], [7, 4]], rule: beltMarks(E1room) } }],
    labels: [{ at: [8.2, 1.0, 4.0], text: 'GEÇİT', kind: 'gate', d: [40, 8] }, { at: [-0.4, 1.6, 4.0], text: 'GİRİŞ', d: [-6, -20] }],
    rlabels: [{ at: [4.0, 0.02, 4.0], text: 'OK YÖNÜ · +3 BEDAVA', d: [-6, -40] }], cursor: [6, 3],
    ui: { mission: MF({ turn: 2, turns: 6, room: 'Ara oda · Kapı iskelesi', obj: 'İleri geçit · 2-H5/H4', objSub: 'ekibi geçide götür, sonra GEÇ' }), radio: 1, loc: LOC_E(2, 'ara oda'), rule: RULE_E('takvimi yok'),
      inspect: { y: 'auto', title: 'AGNES · TEKNİSYEN', lines: [{ t: 'Hareket 3 kare', tail: [['+3 BANT', 'rule']] }, { t: 'İkmal alma · bitişik kare', px: 16 }, { t: 'Zırh plakası · ilk hasarı karşılar', c: 'ink2' }], hint: 'fare 2-G5: 1 + 3 bant + 2 = 3 adım' },
      team: TEAM_E([{ sel: true }, {}, {}]) } },
  E2: { ai: 'EDDY', boards: [{ room: E2r, team: [at(WA, 1, 2), at(AG, 1, 6), at(QU, 0, 4)],
      mach: [{ t: 'copier', u: 2, v: 4, hp: [3, 3], flag: { n: 1 }, intent: [{ to: [1, 4], kind: 'copy' }], r: PI * 0.5 }, { t: 'robot', u: 6, v: 4, hp: [2, 2], flag: { n: 2 }, intent: [{ to: [3, 4], kind: 'move' }], r: -PI / 2 }, { t: 'drone', u: 6, v: 2, hp: [2, 2], flag: { n: 3 }, intent: [{ to: [5, 2], kind: 'move' }], r: PI * 0.8 }],
      hl: { rule: beltMarks(E2r), rings: [[6, 1], [6, 6], [4, 6]], ghost: [[1, 4]], target: [[7, 3]] } }],
    labels: [{ at: [1.5, 1.3, 4.5], text: 'KOPYA UYANIR · TUR SONU', kind: 'copy', d: [40, -30] }, { at: [7.5, 0.8, 3.5], text: 'İKMAL KASASI', kind: 'crate', d: [0, -24] }, { at: [-0.4, 1.6, 4.0], text: 'GİRİŞ', d: [-6, -20] }],
    rlabels: [{ at: [5.6, 0.02, 3.0], text: 'HEDEFE', d: [-60, -26] }, { at: [6.0, 0.02, 4.5], text: 'ÇIKIŞA', d: [52, 22] }],
    ui: { mission: MF({ turn: 4, turns: 10, room: 'Hedef · Kapı iskelesi', obj: 'İkmal kasası · 3-H5', objSub: 'kasayı aç, yükü al, aynı yoldan dön' }), radio: 2, loc: LOC_E(3, 'hedef'), rule: RULE_E('takvimi yok'),
      inspect: { y: 'auto', titleC: 'ai', title: 'ÇOĞALTICI · 3-C4', lines: [{ chip: [['KOPYA → 3-B4', 'copy']], t: 'tur sonunda' }, { t: 'Bandı bedava geçti: 1 adımda 4 kare.', px: 16 }, { t: 'Kareyi tutan 1 hasar alır, kopya doğmaz.', c: 'ink2' }], hint: 'kopya niyeti kahverengi ve noktalı' },
      team: TEAM_E() } },
  E3: { ai: 'EDDY', boards: [{ room: E3r, team: [at(QU, 6, 3, { sel: true, load: true }), at(WA, 0, 3), at(AG, 1, 6)],
      mach: [{ t: 'robot', u: 7, v: 4, hp: [2, 2], flag: { n: 1 }, intent: [{ to: [2, 3.7], via: [[6, 3.7]], kind: 'move' }], r: -PI / 2 }, { t: 'copier', u: 5, v: 6, hp: [3, 3], flag: { n: 2 }, flagD: [34, 8], intent: [{ to: [3, 4.3], via: [[5, 5], [5, 4.3]], kind: 'move' }], r: PI }],
      hl: { walk: E3walk, hover: [0, 4], sel: [6, 3], path: [[6, 3], [6, 4], [5, 4], [2, 4], [0, 4]], pathFree: [2], rule: beltMarks(E3r), rings: [[6, 1], [6, 6], [4, 6]], exit: [[0, 3], [0, 4]] } }],
    labels: [{ at: [7.5, 0.8, 3.5], text: 'İKMAL KASASI · BOŞ', kind: 'crate', d: [-60, -24] }, { at: [-0.4, 1.6, 4.0], text: 'ÇIKIŞ', kind: 'gate', d: [-6, -20] }],
    rlabels: [{ at: [3.5, 0.02, 5.0], text: 'ÇIKIŞA · +3 BEDAVA', d: [-20, 26] }], cursor: [0, 4],
    ui: { mission: MF({ turn: 8, turns: 10, room: 'Hedef · Kapı iskelesi', obj: 'Dönüş · giriş 3-A5/A4', objSub: 'yükü kapıya götür, aynı yoldan dön' }), radio: 2, loc: LOC_E(3, 'hedef'), rule: RULE_E('takvimi yok'),
      inspect: { y: 'auto', title: 'QUINN · ANALİST', lines: [{ t: 'Hareket 4 kare', tail: [['+3 BANT', 'rule']] }, { chip: [['YÜK', 'walk']], t: 'kasadan alındı' }, { t: 'Arkadaki iki makine de bu bandı kullanır.', c: 'ink2' }], hint: 'fare 3-A4: 2 + 3 bant + 2 = 4 adım' },
      team: TEAM_E([{}, {}, { sel: true, load: true }]) } },
  EK: { ai: 'EDDY', boards: [{ room: EKroom, team: [], mach: [], hl: { rule: [{ u: 1, v: 4, w: 4, d: 1, k: 'belt', dir: 1, y: 0.0058 }, { u: 1, v: 5, w: 3, d: 1, k: 'belt', dir: -1, y: 0.0058 }, { u: 1, v: 6, w: 3, d: 1, k: 'beltStop', dir: 1, y: 0.0058 }], rings: [[6, 4]] } }],
    labels: [{ at: [1.5, 0.6, 1.5], text: 'DÜZ · BAVUL İSTİFİ', d: [-70, -40] }, { at: [2.0, 0.6, 1.5], text: 'KÖPRÜ', d: [30, -76] }, { at: [3.5, 0.6, 1.5], text: 'BRANDALI ARABA', d: [40, -46] }, { at: [5.5, 0.6, 1.5], text: 'AYRIK BLOK · KAFES', d: [0, -40] }, { at: [6.5, 0.95, 1.5], text: 'SİVİL SUNUCU', d: [60, -40] },
      { at: [6.5, 0.0, 7.0], text: 'KANAL · KABLO DEMETİ', d: [20, 40] }, { at: [5.5, 0.3, 3.5], text: 'GEDİK', d: [-20, -46] }, { at: [6.5, 0.85, 3.5], text: 'KOPYA DOLABI', d: [70, -36] },
      { at: [4.5, 1.5, -0.4], text: 'GİRİŞ · KAYAR CAM', d: [60, -10] }, { at: [1.5, 0.2, 4.5], text: 'BAŞ', d: [-46, -30] }, { at: [3.0, 0.2, 4.5], text: 'GÖVDE', d: [0, -50] }, { at: [4.5, 0.2, 4.5], text: 'SON', d: [44, -30] },
      { at: [3.5, 0.2, 5.5], text: 'BATIYA AKAN', d: [70, 18] }, { at: [3.5, 0.2, 6.5], text: 'DURMUŞ · SAVUNMA', d: [90, 18] }],
    kit: true },
});

const EHhl = { walk: E1walk, hover: [3, 4], sel: [1, 4], path: [[1, 4], [2, 4], [3, 4]], pathFree: [1], gate: [[7, 3], [7, 4]], rule: beltMarks(E1room) };
STATES.EH = { ai: 'EDDY', boards: [{ room: E1room, team: E1team, mach: E1mach, hl: EHhl }], cursor: [3, 4],
  ui: { ...STATES.E1.ui, hoverCard: { sqAt: [3, 4], sq: '2-D4', title: 'YÜRÜYEN YOL', text: 'Yürüyen yol: ok yönünde adım sayılmaz', sub: 'binmek 1 adım · ters yön normal bedel' }, rule: RULE_E('takvimi yok'),
    inspect: { y: 'auto', title: 'AGNES · TEKNİSYEN', lines: [{ t: 'Hareket 3 kare', tail: [['+3 BANT', 'rule']] }, { t: 'İkmal alma · bitişik kare', px: 16 }, { t: 'Zırh plakası · ilk hasarı karşılar', c: 'ink2' }], hint: 'fare 2-D4: 1 + 1 bant = 1 adım' } } };
STATES.EHen = { ai: 'EDDY', lang: 'en', boards: [{ room: E1room, team: E1team, mach: E1mach, hl: EHhl }], cursor: [3, 4],
  ui: { ...STATES.E1.ui, hoverCard: { sqAt: [3, 4], sq: '2-D4', title: 'MOVING WALKWAY', text: 'Moving walkway: steps with the arrow are free', sub: 'boarding 1 step · against the arrow normal' },
    rule: { name: 'MOVING WALKWAY', text: "Steps taken in the arrow's direction are free.", scope: 'mid room · target', schema: 'belt', status: { now: false, t: 'ALWAYS ON', sub: 'no schedule' } },
    inspect: { y: 'auto', title: 'AGNES · TECHNICIAN', lines: [{ t: 'Move 3 squares', tail: [['+3 BELT', 'rule']] }, { t: 'Supply pickup · adjacent square', px: 16 }, { t: 'Armour plate · absorbs the first hit', c: 'ink2' }], hint: 'mouse 2-D4: 1 + 1 belt = 1 step' } } };

export { PI, sq, sign, GATE, ENTRY, wl, AG, WA, QU, at, team3, MF, LOC, BX, SOUTH_ENTRY, ENTRY_LBL, crateAt, HEDEF };
