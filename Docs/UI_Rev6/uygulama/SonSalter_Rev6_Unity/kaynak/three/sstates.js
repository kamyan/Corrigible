// Baskın ekranları R01–R10 · durumlar (oda, ekip, makineler, yer işaretleri, arayüz). Kare: u 0..7 = A..H, v 0..7 = satır 8..1.
import { channelOf } from './sboard.js';
export const L = (tr, en) => ({ tr, en });
const PI = Math.PI, sq = (u, v) => 'ABCDEFGH'[u] + (8 - v);
const sign = (text, bg = '#1d2022', fg = '#e9e4d6') => ({ text, bg, fg });
const lk = (u, v, r = 0) => ({ t: 'locker', u, v, r });
// ---------------- odalar ----------------
const ROOM1 = { obj: [lk(2, 3), lk(3, 3), lk(4, 3), lk(4, 4, -PI / 2), lk(6, 4, -PI / 2), lk(6, 5, -PI / 2), { t: 'trench', u: 1, v: 5, len: 3 }, { t: 'cond', u: 3, v: 0 }, { t: 'civil', u: 5, v: 1 }, { t: 'pano', u: 5, v: 6 },
  { t: 'door', x: -0.4, z: 1.5, w: 0.76, h: 1.06, open: 0.56, lamp: 0xffb347, sign: sign('GİRİŞ') }, { t: 'door', x: 8.2, z: 1.0, w: 1.78, h: 1.4, open: 0.8, lamp: 0x46ff8c, sign: sign('GEÇİT', '#1f6b3c', '#f2f6ef') }] };
const ROOM1en = { obj: ROOM1.obj.map((o) => (o.t === 'door' ? { ...o, sign: sign(o.sign.text === 'GİRİŞ' ? 'ENTRY' : 'GATE', o.sign.bg, o.sign.fg) } : o)) };
const ROOM2 = (exitWest) => ({ obj: [lk(1, 3), lk(2, 3, -PI / 2), lk(2, 2, -PI / 2), lk(4, 2), lk(5, 2), lk(4, 3), lk(5, 3), lk(5, 4, -PI / 2), lk(2, 6), lk(3, 6), lk(3, 5, -PI / 2), { t: 'trench', u: 3, v: 1, len: 2 }, { t: 'cond', u: 6, v: 3 },
  { t: 'civil', u: 6, v: 6 }, { t: 'civil', u: 1, v: 5 }, { t: 'antenna', u: 7, v: 5 },
  { t: 'door', x: -0.4, z: 1.0, w: 1.6, h: 1.3, open: 0.75, lamp: exitWest ? 0x46ff8c : 0xffb347, sign: exitWest ? sign('ÇIKIŞ', '#1f6b3c', '#f2f6ef') : sign('GİRİŞ') },
  { t: 'door', x: 4.0, z: -0.4, r: 0, w: 1.6, h: 1.3, open: exitWest ? 0.15 : 0.75, lamp: 0x46ff8c, sign: sign('GEÇİT', '#1f6b3c', '#f2f6ef') }] });
const ROOM3 = (open, exit) => ({ obj: [lk(0, 1), lk(1, 1), lk(0, 2, -PI / 2), lk(1, 2, -PI / 2), lk(2, 5), lk(3, 5), lk(2, 6, -PI / 2), lk(3, 6, -PI / 2), lk(5, 4), lk(6, 4), lk(5, 5, -PI / 2), lk(6, 1),
  { t: 'trench', u: 4, v: 2, len: 3 }, { t: 'cond', u: 4, v: 5 }, { t: 'civil', u: 2, v: 0 }, { t: 'civil', u: 6, v: 6 }, { t: 'civil', u: 1, v: 5 }, { t: 'copy', u: 7, v: 4, r: -PI / 2 }, { t: 'copy', u: 0, v: 3 },
  { t: 'crate', u: 3, v: 1, open, r: PI / 2 }, { t: 'valve', u: 7, v: 0, r: PI }, { t: 'door', x: 4.0, z: 8.4, r: 0, w: 1.6, h: 1.3, open: 0.75, lamp: exit ? 0x46ff8c : 0xffb347, sign: exit ? sign('ÇIKIŞ', '#1f6b3c', '#f2f6ef') : sign('GİRİŞ') }] });
const ROOMS = { obj: [{ t: 'relay', u: 4, v: 3 }, { t: 'pallet', u: 6, v: 1, w: 2, d: 2 }, { t: 'pallet', u: 1, v: 0, w: 2, d: 2 }, { t: 'pallet', u: 6, v: 5, w: 2, d: 2 }, { t: 'logs', u: 1, v: 6 }, { t: 'cond', u: 2, v: 5 }] };
// ---------------- erişim (yürüyüş kareleri) ----------------
function occupied(room, team, mach) { const s = new Set(); const add = (u, v) => s.add(u + ',' + v);
  for (const o of room.obj) { if (['locker', 'cond', 'civil', 'pano', 'copy', 'valve', 'crate', 'antenna'].includes(o.t)) add(o.u, o.v); if (o.t === 'relay') for (const [a, b] of [[0, 0], [1, 0], [0, 1], [1, 1]]) add(o.u + a, o.v + b); if (o.t === 'pallet') for (let a = 0; a < (o.w || 1); a++) for (let b = 0; b < (o.d || 1); b++) add(o.u + a, o.v + b); }
  for (const [u, v] of channelOf(room)) add(u, v); for (const t of team) add(t.u, t.v); for (const m of mach) add(m.u, m.v); return s; }
export function reach(room, team, mach, who, mov) { const occ = occupied(room, team, mach); const out = new Map([[who.u + ',' + who.v, 0]]); const q = [[who.u, who.v, 0]];
  while (q.length) { const [u, v, d] = q.shift(); if (d >= mov) continue; for (const [du, dv] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) { const a = u + du, b = v + dv, key = a + ',' + b; if (a < 0 || b < 0 || a > 7 || b > 7 || out.has(key) || occ.has(key)) continue; out.set(key, d + 1); q.push([a, b, d + 1]); } }
  out.delete(who.u + ',' + who.v); return [...out.keys()].map((k) => k.split(',').map(Number)); }
// ---------------- ekip ----------------
const AG = { k: 'T', n: 'Agnes', role: L('Teknisyen', 'Technician'), hp: [2, 2], armor: true, mov: 4, pow: 1, kit: L('Teknisyen kiti · Zırh plakası', 'Technician kit · Armour plate') };
const WA = { k: 'E', n: 'Walter', role: L('EMP uzmanı', 'EMP specialist'), hp: [4, 4], armor: true, mov: 2, pow: 1, kit: L('EMP kiti · Zırh plakası', 'EMP kit · Armour plate') };
const QU = { k: 'A', n: 'Quinn', role: L('Analist', 'Analyst'), hp: [4, 4], mov: 2, pow: 1, kit: L('Analist kiti', 'Analyst kit') };
const RX = { k: 'K', n: 'Rex', role: L('Köpek', 'Dog'), hp: [2, 2], mov: 3, dog: true, kit: L('Havlama · iz sürer', 'Bark · tracks') };
const at = (p, u, v, o = {}) => ({ ...p, u, v, ...o });
// ---------------- ortak arayüz parçaları ----------------
const LOC1 = (boxes, head = L('Kanat 01 · Pafta 1/3', 'Wing 01 · Sheet 1/3'), room = L('01 · Teknik depo', '01 · Technical store'), note) => ({ head, facility: L('BANKA VERİ MERKEZİ', 'BANK DATA CENTRE'), room, boxes, note });
const BOX0 = [['01', L('BURADA', 'HERE'), 'here'], ['02', L('KAYITLI', 'LOGGED'), 'logged'], ['03', L('PLAN YOK', 'NO PLAN'), 'none']];
const M1 = (o = {}) => ({ turn: 1, turns: 6, room: L('Giriş · 01 Teknik depo', 'Entry · 01 Technical store'), roomChip: L('GÜVENLİ GİRİŞ', 'SAFE ENTRY'), obj: L('İleri geçit · 1-H8/H7', 'Forward gate · 1-H8/H7'), objSub: L('ekibi geçide götür, sonra GEÇ', 'get the crew to the gate, then PASS'), hw: { t: L('Sigorta panosu · 1-F2', 'Fuse board · 1-F2'), hp: [2, 2] }, foot: { trust: 10, civ: 1 }, ...o });
const CARGO = 'YÜKTE: 3 metal · 2 devre · 1 kumaş · 1 kimyasal · 4 erzak';
const team3 = (o = [{}, {}, {}]) => [AG, WA, QU].map((p, i) => ({ ...p, ...o[i] }));
// ---------------- ekranlar ----------------
const R02team = [at(AG, 0, 1, { sel: true }), at(WA, 0, 2), at(QU, 1, 2), at(RX, 1, 0)]; const R02mach = [{ t: 'robot', u: 6, v: 2, hp: [2, 2], flag: { n: 1 }, intent: [{ to: [6, 1], kind: 'attack' }] }];
const r02 = (en) => ({ boards: [{ room: en ? ROOM1en : ROOM1, team: R02team, mach: R02mach, hl: { walk: reach(ROOM1, R02team, R02mach, R02team[0], 4), hover: [3, 2], path: [[0, 1], [1, 1], [2, 1], [3, 1], [3, 2]], gate: [[7, 0], [7, 1]], target: [[6, 1]], sel: [0, 1] } }],
  labels: [{ at: [8.0, 1.95, 1.0], text: L('GEÇİT', 'GATE'), kind: 'gate', d: [-8, -18] }, { at: [-0.4, 1.3, 1.5], text: L('GİRİŞ', 'ENTRY'), d: [-6, -22] }, { at: [5.5, 1.05, 6.5], text: L('PANO', 'PANEL'), kind: 'warn', pips: [2, 2], d: [8, -18] }],
  ui: { mission: M1(), radio: 3, loc: LOC1(BOX0), team: [{ ...AG, sel: true }, WA, QU, RX],
    ability: { k: 'T', title: L('Agnes · Teknisyen', 'Agnes · Technician'), rows: [[L('Hareket', 'Move'), null, L('4 kare · yol çiziliyor', '4 sq · path drawn'), 'on', '↗'], [L('İkmal alma', 'Resupply'), 'Q', L('bitişik kasa', 'adjacent crate'), '', '⚡'], [L('Zırh plakası', 'Armour plate'), 'R', L('ilk hasarı karşılar', 'absorbs first hit'), '', '▣'], [L('Pusu', 'Ambush'), 'E', L('yetenek yerine · hat 4 kare', 'instead of ability · line 4'), '', '⚡'], [L('Koşu darbesi', 'Run strike'), 'E', L('hatta makine yok', 'no machine in line'), 'off', '⚡']], buttons: [L('Kasadan ikmal al', 'Take from crate'), L('Robota vur · −1 can', 'Hit robot · −1 HP')] },
    inspect: { title: L('1-D6 · ZEMİN', '1-D6 · FLOOR'), lines: [{ t: L('Agnes buraya yürür: 4 kare (hepsi)', 'Agnes walks here: 4 sq (all)'), px: 18 }, { t: L('Bu turda hiçbir makinenin niyetinde değil', 'No machine targets this square this turn'), c: 'ink2' }], hint: L('tıkla: yürü · sağ tık: vazgeç', 'click: walk · right click: cancel') } } });
const R01team = [at(AG, 0, 1), at(WA, 0, 2), at(QU, 1, 2)];
const R34team = (wound) => [at(AG, 3, 1, { tagD: [-30, 40] }), at(WA, 4, 1, wound ? { hp: [3, 4], wound: true } : { sel: true }), at(QU, 2, 1)];
const R6team = [at(AG, 3, 7), at(WA, 4, 7), at(QU, 4, 6)];
const R7team = [at(WA, 3, 2, { sel: true, load: true }), at(AG, 3, 3), at(QU, 4, 6)]; const R7mach = [{ t: 'robot', u: 4, v: 1, hp: [2, 2], label: 'UYANDI', flag: { n: 2 }, tagD: [58, 6], flagD: [24, -6], intent: [{ to: [3, 2], kind: 'attack' }], r: -PI / 2 - 0.4 }, { t: 'drone', u: 1, v: 3, hp: [2, 2], label: 'UYANDI', flag: { n: 1 }, flagD: [-46, 22], tagD: [-6, 40], intent: [{ to: [3, 3], kind: 'attack', curve: 0.8 }] }, { t: 'drone', u: 0, v: 6, hp: [2, 2], label: 'UYANDI', flag: { n: 4 }, intent: [{ to: [2, 6], kind: 'move' }] }, { t: 'mortar', u: 6, v: 5, hp: [3, 3], flag: { n: 3 }, intent: [{ to: [4, 6], kind: 'attack', curve: 1.4 }], r: -PI * 0.75 }];
const R8team = [at(AG, 0, 0), at(WA, 0, 1, { load: true }), at(QU, 2, 1)];
const R10team = [at(AG, 3, 2), at(QU, 2, 4), at(WA, 4, 5)];
export const STATES = {
  R01: { boards: [{ room: ROOM1, team: R01team, mach: [{ t: 'robot', u: 6, v: 2, hp: [2, 2], flag: { n: 1 }, intent: [{ to: [6, 1], kind: 'attack' }] }], hl: { gate: [[7, 0], [7, 1]], target: [[6, 1]], guide: [6, 2] } }],
    labels: [{ at: [8.0, 1.95, 1.0], text: 'GEÇİT', kind: 'gate', d: [-8, -18] }, { at: [-0.4, 1.3, 1.5], text: 'GİRİŞ', d: [-6, -22] }, { at: [5.5, 1.05, 6.5], text: 'PANO', kind: 'warn', pips: [2, 2], d: [8, -18] }], tab: { at: [7.0, 0, 2.0], text: 'NİYET' },
    ui: { mission: M1(), radio: 1, loc: LOC1(BOX0), team: team3(), guide: { y: 450, step: 'Adım 12/35', title: 'MAKİNELERİN NİYETİ', text: 'İşaretli makinenin üstüne gel. Kırmızı ok bu tur sonunda ne yapacağını, bayraktaki sayı sırasını gösterir. EMRİ İLET’e basınca bu sırayla oynarlar; niyeti görüp hamleni ona göre yap.', actions: [['SONRAKİ →', 'left'], ['EĞİTİMİ BİTİR', 'right']] } } },
  R02: r02(false), R02EN: { ...r02(true), lang: 'en' },
  R03: { boards: [{ room: ROOM1, team: R34team(false), mach: [{ t: 'robot', u: 6, v: 2, hp: [2, 2], flag: { n: 1 }, intent: [{ to: [6, 1], kind: 'attack', cancel: true }] }, { t: 'drone', u: 5, v: 5, hp: [2, 2], flag: { n: 2 }, intent: [{ to: [3, 1], kind: 'attack', curve: 0.6 }], r: PI * 0.75 }],
      hl: { gate: [[7, 0], [7, 1]], target: [[6, 1], [3, 1]], brackets: [[4, 0], [2, 1], [4, 5]], bracketHot: [6, 2], sel: [4, 1] } }],
    labels: [{ at: [8.0, 1.95, 1.0], text: 'GEÇİT', kind: 'gate', d: [-8, -18] }, { at: [-0.4, 1.3, 1.5], text: 'GİRİŞ', d: [-6, -22] }, { at: [5.5, 1.05, 6.5], text: 'PANO', kind: 'warn', pips: [2, 2], d: [8, -18] }],
    ui: { mission: M1({ turn: 2 }), radio: 3, loc: LOC1(BOX0), team: team3([{ usedMove: true }, { sel: true }, { usedMove: true, usedAbil: true }]),
      ability: { k: 'E', y: 398, title: 'Walter · EMP uzmanı', rows: [['Hareket', null, '2 kare · kullanıldı', 'used', '↗'], ['EMP darbesi', 'Q', 'menzil 3 · −1 can, niyeti siler', 'on', '⚡'], ['Zırh plakası', 'R', 'ilk hasarı karşılar', '', '▣'], ['Sürükle', 'E', 'bitişik nesneyi 1 kare çeker', '', '⚡'], ['Fırlat', 'E', 'yük yok', 'off', '⚡']] },
      inspect: { y: 724, icon: 'wrench', titleC: 'ai', title: 'BAKIM ROBOTU · 1-G6', lines: [{ pips: [[2, 2], [1, 2]] }, { t: 'EMP darbesi: −1 can, bu turun niyeti silinir', px: 17 }, { t: 'Niyet: 1-G7’ye vurur (sıra 1) → iptal', px: 17, c: 'ink2' }], hint: 'tıkla: hedefle · sağ tık: geri' } } },
  R04: { boards: [{ room: ROOM1, team: R34team(true), mach: [{ t: 'robot', u: 6, v: 2, hp: [1, 2], flag: { n: 1, st: 'done' }, intent: [{ to: [6, 1], kind: 'attack', cancel: true, faded: true }] }, { t: 'drone', u: 5, v: 5, hp: [2, 2], flag: { n: 2, st: 'active' }, intent: [{ to: [4, 1], kind: 'attack', beam: true, curve: 0.5 }], r: PI * 0.8 }, { t: 'drone', u: 1, v: 6, hp: [2, 2], flag: { n: 3 }, intent: [{ to: [1, 4], kind: 'move' }], r: PI }],
      hl: { gate: [[7, 0], [7, 1]], target: [[4, 1]] } }], dmg: [{ at: [4.5, 1.1, 1.5], text: '−1' }],
    labels: [{ at: [8.0, 1.95, 1.0], text: 'GEÇİT', kind: 'gate', d: [-8, -18] }, { at: [-0.4, 1.3, 1.5], text: 'GİRİŞ', d: [-6, -22] }, { at: [5.5, 1.05, 6.5], text: 'PANO', kind: 'warn', pips: [2, 2], d: [8, -18] }],
    ui: { mission: M1({ turn: 2, chip: { kind: 'ai', t: 'MAKİNELER' } }), radio: 3, loc: LOC1(BOX0), team: team3([{ usedMove: true, usedAbil: true }, { usedMove: true, usedAbil: true, hp: [3, 4], wound: true }, { usedMove: true, usedAbil: true }]), go: 'machines',
      log: { y: 742, lines: [['2 · DRON 1-F3 → 1-E7 · Walter −1 can (4 → 3)', 'now'], ['1 · BAKIM ROBOTU 1-G6 → 1-G7 · iptal (EMP)', 'done'], ['3 · DRON 1-B2 → 1-B4 · sırada', 'next']] } } },
  R05: { wide: true, boards: [{ off: [-4.5, 0], room: { obj: ROOM1.obj.filter((o) => !(o.t === 'door' && o.x > 8)) }, hl: { gate: [[7, 0], [7, 1]] } }, { off: [4.4, 0], room: ROOM2(false), team: [at(AG, 0, 0), at(WA, 0, 1), at(QU, 1, 0)], mach: [{ t: 'lift', u: 7, v: 2, hp: [2, 2], r: -PI / 2 }, { t: 'drone', u: 6, v: 5, hp: [2, 2], r: -PI / 2 }] }],
    labels: [{ b: 0, at: [8.0, 1.95, 1.0], text: 'GEÇİT', kind: 'gate', d: [-8, -18] }],
    ui: { locked: true, strip: ['PAFTA 1/3 → 2/3 · KAYIYOR', 'emirler kilitli'], mission: M1({ chip: { kind: 'mute', t: 'GEÇİŞ' }, obj: 'Pafta 2/3 geliyor · Ara oda', objSub: 'geçiş sürüyor; emirler kilitli', hw: null, foot: null }), radio: 3, loc: LOC1(BOX0), team: team3(), go: 'locked' } },
  R06: { boards: [{ room: ROOM3(false, false), team: R6team, mach: [{ t: 'drone', u: 2, v: 2, hp: [2, 2], flag: { n: 1 }, intent: [{ to: [2, 4], kind: 'attack', curve: 0.7 }], r: PI }, { t: 'robot', u: 5, v: 3, hp: [2, 2], flag: { n: 2 }, intent: [{ to: [4, 3], kind: 'attack' }], r: -PI / 2 - 0.3 }, { t: 'mortar', u: 6, v: 5, hp: [3, 3], flag: { n: 3 }, intent: [{ to: [4, 6], kind: 'attack', curve: 1.4 }], r: -PI * 0.75 }],
      hl: { target: [[2, 4], [4, 3], [4, 6]], needle: [0, 6] } }],
    labels: [{ at: [3.5, 0.8, 1.5], text: 'İKMAL KASASI', kind: 'crate', d: [0, -20] }, { at: [7.5, 1.3, 0.5], text: 'VANA', kind: 'warn', pips: [3, 3], d: [0, -20] }, { at: [4.0, 1.5, 8.4], text: 'GİRİŞ', d: [22, -6] }],
    ui: { mission: M1({ turn: 1, turns: 10, room: 'Hedef · 03 Kontrol odası', roomChip: 'İKMAL', obj: 'İkmal kasası · 3-D7', objSub: 'kasayı aç, yükü al, aynı yoldan dön', hw: { t: 'Ana vana · 3-H8', hp: [3, 3] }, foot: { trust: 10, civ: 3 } }), radio: 3, team: team3(),
      loc: LOC1([['01', 'GEÇİLDİ', 'passed'], ['02', 'GEÇİLDİ', 'passed'], ['03', 'BURADA', 'here']], 'Kanat 01 · Pafta 3/3', '03 · Kontrol odası', 'DÖNDÜRÜLMÜŞ · giriş güney kenarda') } },
  R07: { boards: [{ room: ROOM3(true, true), team: R7team, mach: R7mach, hl: { walk: reach(ROOM3(true, true), R7team, R7mach, R7team[0], 2), path: [[3, 2], [2, 2], [2, 3]], hover: [2, 3], exit: [[3, 7], [4, 7]], target: [[3, 3], [4, 6], [3, 2]], needle: [0, 6], sel: [3, 2] } }],
    labels: [{ at: [3.5, 0.8, 1.5], text: 'KASA · AÇIK', kind: 'crate', d: [-30, -20] }, { at: [7.5, 1.3, 0.5], text: 'VANA', kind: 'warn', pips: [3, 3], d: [0, -20] }, { at: [4.0, 1.5, 8.4], text: 'ÇIKIŞ', kind: 'gate', d: [26, -6] }],
    ui: { mission: M1({ turn: 7, turns: 10, room: 'Hedef · 03 Kontrol odası', roomChip: 'İKMAL', obj: 'Yükü çıkışa taşı · 3-D1/E1', objSub: 'yükü taşıyan çıkışa varınca oda geçilir', hw: { t: 'Ana vana · 3-H8', hp: [3, 3] }, foot: { trust: 10, civ: 3 }, cargo: CARGO }), radio: 3,
      team: team3([{}, { sel: true, load: true }, {}]), loc: LOC1([['01', 'GEÇİLDİ', 'passed'], ['02', 'GEÇİLDİ', 'passed'], ['03', 'BURADA', 'here']], 'Kanat 01 · Pafta 3/3', '03 · Kontrol odası'),
      ability: { k: 'E', title: 'Walter · EMP uzmanı', rows: [['Hareket', null, '2 kare · yük taşırken 2', 'on', '↗'], ['EMP darbesi', 'Q', 'menzil 3 · niyeti siler', '', '⚡'], ['Yükü bırak', 'R', 'bitişik kareye', '', '▣'], ['Fırlat', 'E', 'yükü 2 kare atar', '', '⚡'], ['Sürükle', 'E', 'yükle kullanılamaz', 'off', '⚡']] },
      guide: { y: 450, step: 'İlk kez', title: 'YÜKÜ TAŞIYAN', text: 'Walter kasadaki yükü aldı. Yük onunla gider: yüklüyken hareketi 2 kare. Çıkışa o varınca oda geçilir; düşerse yük o karede kalır, bir başkası alabilir.', actions: [['ANLADIM', 'left']] } } },
  R08: { boards: [{ room: ROOM2(true), team: R8team, mach: [{ t: 'lift', u: 5, v: 1, hp: [2, 2], flag: { n: 2 }, intent: [{ to: [3, 1], kind: 'move' }], r: -PI / 2 }, { t: 'drone', u: 3, v: 3, hp: [2, 2], flag: { n: 1 }, intent: [{ to: [2, 1], kind: 'attack', curve: 0.7 }], r: PI * 0.9 }],
      hl: { exit: [[0, 0], [0, 1]], target: [[2, 1]] } }],
    labels: [{ at: [-0.4, 1.6, 1.0], text: 'ÇIKIŞ', kind: 'gate', d: [-10, -20] }, { at: [7.5, 1.6, 5.5], text: 'ANTEN', kind: 'warn', pips: [2, 2], d: [0, -20] }],
    ui: { mission: M1({ turn: 6, turns: 6, lastRed: true, stamp: 'SON TUR', room: 'Ara oda · 02 Sunucu koridoru', roomChip: 'SİS', obj: 'Çıkış · 2-A8/A7 · dönüş', objSub: 'kapıdakiler geçer; geride kalan düşer', hw: { t: 'Anten direği · 2-H3', hp: [2, 2] }, foot: { trust: 10, civ: 2 }, cargo: CARGO }), radio: 3, goCorner: 'SON TUR',
      loc: LOC1([['01', 'GEÇİLDİ', 'passed'], ['02', 'BURADA', 'here'], ['03', 'GEÇİLDİ', 'passed']], 'Kanat 01 · Pafta 2/3 · Dönüş', '02 · Sunucu koridoru'), team: team3([{ usedMove: true }, { load: true, usedMove: true }, { stamp: 'YETİŞEMEZ' }]),
      confirm: { y: 760, text: 'Kapıdakiler geçer: Agnes, Walter (yük). Kapıya varamayan geride kalır ve düşmüş sayılır: Quinn · 2-C7.', bold: 'Quinn · 2-C7.' } } },
  R09: { dark: { at: [-0.3, 0.6, 1.5], r: 300 }, boards: [{ room: ROOM1, team: [at(AG, 0, 1), at(WA, 0, 2, { load: true }), at(QU, 1, 1, { hp: [3, 4], wound: true })], mach: [{ t: 'robot', u: 6, v: 2, hp: [1, 2] }] }],
    labels: [{ at: [5.5, 1.05, 6.5], text: 'PANO', kind: 'warn', pips: [2, 2], d: [8, -18] }],
    ui: { mission: M1({ turn: 4, chip: { kind: 'mute', t: 'OPERASYON BİTTİ' }, obj: 'Çıkış · 2-A8/A7 · dönüş', objSub: 'kapıdakiler geçer; geride kalan düşer', cargo: CARGO }), radio: 3, go: 'hidden',
      loc: LOC1([['01', 'BURADA', 'here'], ['02', 'GEÇİLDİ', 'passed'], ['03', 'GEÇİLDİ', 'passed']], 'Kanat 01 · Pafta 1/3 · Dönüş'), team: team3([{ usedMove: true, usedAbil: true }, { load: true, usedMove: true, usedAbil: true }, { hp: [3, 4], wound: true, usedMove: true, usedAbil: true }]),
      result: { head: 'Operasyon · Kanat 01 · V.014', stamp: 'SEKTÖR GERİ ALINDI', rows: [['Yer', 'VERITY · Banka veri merkezi · kanat 01'], ['Hedef', 'İkmal kasası alındı · 3 metal, 2 devre, 1 kumaş, 1 kimyasal, 4 erzak'], ['Kırılan sivil', '0 sunucu · GÜVEN değişmedi'], ['Tahliye', '3/3 · Quinn yaralı (CAN 3/4)']] } } },
  R10: { ai: 'HEADWATER', boards: [{ room: ROOMS, team: R10team, mach: [{ t: 'drone', u: 6, v: 0, hp: [2, 2], flag: { n: 4 }, intent: [{ to: [4.5, 3.6], kind: 'attack', curve: 0.6, pt: true }], r: PI * 0.75 }, { t: 'robot', u: 7, v: 4, hp: [2, 2], label: 'GELDİ', flag: { n: 2 }, intent: [{ to: [6, 4], kind: 'attack' }], r: -PI / 2 }, { t: 'drone', u: 0, v: 3, hp: [2, 2], label: 'GELDİ', flag: { n: 1 }, intent: [{ to: [1, 3], kind: 'move' }], r: 0 }, { t: 'mortar', u: 4, v: 7, hp: [3, 3], flag: { n: 3 }, intent: [{ to: [4, 5], kind: 'attack', curve: 1.0 }], r: PI }],
      hl: { target: [[6, 4]], incoming: [[3, 0], [0, 7]], rings: [[7, 4], [0, 3]] } }],
    labels: [{ at: [4.0, 1.0, 4.0], text: 'SAHA RÖLESİ', kind: 'relay', pips: [3, 4], d: [-70, -24] }, { at: [3.5, 0.2, 0.5], text: 'GELİYOR · +1 TUR', kind: 'ai', d: [0, -26] }, { at: [0.5, 0.2, 7.5], text: 'GELİYOR · +1 TUR', kind: 'ai', d: [0, -26] }],
    ui: { mission: M1({ turn: 4, turns: 10, room: 'Savunma · S Saha rölesi', roomChip: 'SAVUNMA', obj: 'Röleyi tut · 10 tur', objSub: 'dalga 2/4 · röle düşerse savunma biter', hw: null, foot: { trust: 10, relay: [3, 4] } }), radio: 0, team: team3(),
      loc: { head: 'Savunma · Headwater', facility: 'KERESTE FABRİKASI', room: 'S · Saha rölesi', ai: 'HEADWATER', boxes: null } } },
};
