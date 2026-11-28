// Model dışa aktarımı: baskın tahtasının bütün kendi modellerimiz → GLB (1 birim = 1 kare). Tahta karelerinde kullanılan fabrikaların aynısı.
import * as THREE from 'three';
import { GLTFExporter } from 'three/addons/exporters/GLTFExporter.js';
import { condenser, civilServer, fuseBoard, trench, letterPawn, dogPawn, robotPiece, loadFont } from './bmodels.js';
import { dronePiece, mortarPiece, liftPiece, copyCabinet, valve, supplyCrate, antennaMast, fieldRelay, palletStack, carriedLoad } from './smodels.js';
import { OBST, DOORS } from './senv.js';
import { KIT, RULE } from './sk.js';
import { SIG } from './sig.js';
import './sk2.js'; // Ek 1 devamı: VERITY, WAYPOINT, HALCYON, PARAGON, MARS kitleri, kural nesneleri, imza makineleri
import { CELIK } from './th_celik.js';
import { salter, fontsTR } from './salter.js'; // son şalter (Ek 1 görevi): gövde + takılıp çıkarılan parçalar, hepsi aynı kök koordinatında

await Promise.all(['700 40px "Courier Prime"', '400 40px "Courier Prime"', '800 78px "Big Shoulders Stencil Display"', '600 40px "IBM Plex Mono"', '700 40px "Libre Franklin"', '400 40px "Kalam"'].map((f) => document.fonts.load(f, 'İŞĞÜÖÇışğüöç').catch(() => null)));
await fontsTR();
const font = await loadFont();
const pm = () => CELIK.pawn({});
const S = (text, bg = '#1d2022', fg = '#e9e4d6') => ({ text, bg, fg });
const GIRIS = { w: 1.6, h: 1.3, open: 0.75, lamp: 0xffb347, sign: S('GİRİŞ') };
const GECIT = { w: 1.6, h: 1.3, open: 0.75, lamp: 0x46ff8c, sign: S('GEÇİT', '#1f6b3c', '#f2f6ef') };
const CIKIS = { w: 1.6, h: 1.3, open: 0.75, lamp: 0x46ff8c, sign: S('ÇIKIŞ', '#1f6b3c', '#f2f6ef') };

const L = [
  ['ortak', 'sogutma_unitesi', 'Soğutma ünitesi (fanlı kondenser)', () => condenser()],
  ['ortak', 'sivil_sunucu', 'Sivil sunucu (VERITY ve varsayılan)', () => civilServer()],
  ['ortak', 'pano_sigorta', 'PANO · ayaklı sigorta panosu', () => fuseBoard()],
  ['ortak', 'anten', 'ANTEN · üç ayaklı direk', () => antennaMast()],
  ['ortak', 'vana', 'VANA · yer flanşlı ana vana', () => valve()],
  ['ortak', 'saha_rolesi', 'Saha rölesi (savunma, 2×2 kare)', () => fieldRelay()],
  ['ortak', 'kopya_dolabi', 'Kopya dolabı', () => copyCabinet()],
  ['ortak', 'ikmal_kasasi_kapali', 'İkmal kasası · kapalı', () => supplyCrate({ open: false })],
  ['ortak', 'ikmal_kasasi_acik', 'İkmal kasası · açık', () => supplyCrate({ open: true })],
  ['ortak', 'yuk', 'Taşınan yük (taşın yanında)', () => carriedLoad()],
  ['ortak', 'koli_paleti', 'Koli paleti (VERITY paleti)', () => palletStack(1, 1)],
  ['ortak', 'kanal_3kare', 'Kablo kanalı · 3 kare (varsayılan)', () => trench(3)],
  ['ortak', 'tas_T', 'Uzman taşı T', () => letterPawn('T', font, pm())],
  ['ortak', 'tas_E', 'Uzman taşı E', () => letterPawn('E', font, pm())],
  ['ortak', 'tas_A', 'Uzman taşı A', () => letterPawn('A', font, pm())],
  ['ortak', 'kopek', 'Köpek taşı', () => dogPawn(pm())],
  ['makine', 'bakim_robotu', 'BAKIM ROBOTU', () => robotPiece()],
  ['makine', 'dron', 'DRON', () => dronePiece({})],
  ['makine', 'havan', 'HAVAN', () => mortarPiece({})],
  ['makine', 'tasiyici', 'TAŞIYICI', () => liftPiece({})],
  ['makine', 'alev_robotu', 'Alev robotu · HEADWATER imzası', () => SIG.flamer({})],
  ['makine', 'patlayan_robot', 'Patlayan robot · EMBER imzası', () => SIG.bomber({})],
  ['makine', 'kalkan_dronu', 'Kalkan dronu · SOLACE imzası', () => SIG.shieldDrone({})],
  ['makine', 'cogaltici', 'Çoğaltıcı · EDDY imzası', () => SIG.copier({})],
  ['makine', 'cogaltici_kopyasi', 'Çoğaltıcının kopyası (güvenlik dronu yerine geçen kopya gövdesi)', () => SIG.copier({ copy: true })],
  ['makine', 'kilitleyici', 'Kilitleyici · QUORUM imzası', () => SIG.locker2({})],
  ['makine', 'kiragi_dronu', 'Kırağı dronu · BOREALIS imzası', () => SIG.frostDrone({})],
  ['makine', 'kizgin_robot', 'Oluğa itilmiş, kızaran bakım robotu (CAIRN anı)', () => SIG.hotRobot({})],
  ['VERITY', 'blok', 'Duvar · iki katlı veri bloğu (kiralık kasa + delikli dolap)', () => OBST.VERITY.locker({})],
  ['VERITY', 'kopru', 'Köprü · bitişik iki blok arası (x yönü; z için 90° döndür)', () => OBST.VERITY.bridge('x')],
  ['VERITY', 'ayrik_blok', 'Ayrık blok · tek duran çelik kasa', () => OBST.VERITY.locker({ detached: true })],
  ['VERITY', 'kapi_giris', 'Kepenk · GİRİŞ (krom kafes ızgara)', () => DOORS.VERITY(GIRIS)],
  ['VERITY', 'kapi_gecit', 'Kepenk · GEÇİT', () => DOORS.VERITY(GECIT)],
  ['VERITY', 'kapi_cikis', 'Kepenk · ÇIKIŞ (dönüş)', () => DOORS.VERITY(CIKIS)],
  ['HEADWATER', 'istif_2kare', 'İki karelik kereste istifi (palet yerine)', () => OBST.HEADWATER.pallet(2, 1)],
];
const KN = { wall: 'duvar', wall2: 'duvar2', wall3: 'duvar3', bridge: 'kopru', door: 'kapi_giris', channel: 'kanal_3kare', rubble: 'gedik_molozu' };
KN.channelLive = 'kanal_elektrikli_3kare';
// Mars kanat kitleri (Ek 3): MARS_R ve MARS_C yalnız farklı parçalarını MARS klasörüne verir (reaktor_*, cekirdek_*)
const WING = { MARS_R: ['reaktor', ['wall', 'channel']], MARS_C: ['cekirdek', ['wall', 'channel']] };
for (const [place, kit] of Object.entries(KIT)) for (const [k, f] of Object.entries(kit)) {
  if (place === 'VERITY' && k !== 'rubble') continue;
  const isCh = k === 'channel' || k === 'channelLive'; const mk = () => (isCh ? f(3) : k === 'door' ? f({ w: 0.9, h: 1.2, open: 0.55, lamp: 0xffb347, sign: S('GİRİŞ') }) : f({ u: 1, v: 2 }));
  if (WING[place]) { const [pre, keys] = WING[place]; if (keys.includes(k)) L.push(['MARS', `${pre}_${KN[k] || k}`, `MARS kiti · ${pre} kanadı · ${KN[k] || k}`, mk]); continue; }
  L.push([place, KN[k] || k, `${place} kiti · ${KN[k] || k}`, mk]); }
L.push(
  ['salter', 'son_salter', 'Son şalter · gövde (düğümler: kapak, kol, lamba/lamba_cam, plaka); 1 birim = 1 m, kök arka plaka arka yüz merkezi', () => salter({})],
  ['salter', 'son_salter_bant', 'Son şalter · KİLİTLİ bandı (takılı; gövdeyle aynı kök)', () => salter({ parca: 'bant' })],
  ['salter', 'son_salter_bant_dusmus', 'Son şalter · düşmüş bant (sağdan sarkar)', () => salter({ parca: 'bant_dusmus' })],
  ['salter', 'son_salter_muhur', 'Son şalter · kurşun mühür (sağlam)', () => salter({ parca: 'muhur' })],
  ['salter', 'son_salter_muhur_kesik', 'Son şalter · kesik mühür', () => salter({ parca: 'muhur_kesik' })],
  ['salter', 'son_salter_tabela', 'SON ŞALTER tabelası (boş; üç satır metin oyunda)', () => salter({ parca: 'tabela' })],
  ['kural', 'konteyner', 'TESSEL · taşınan konteyner (vinç kancasında)', () => RULE.cargo({})],
  ['kural', 'vinc_ayagi', 'TESSEL · portal vinç ayağı / ray', () => RULE.craneLeg({})],
  ['kural', 'kereste_yigini', 'HEADWATER · yanıcı tomruk yığını', () => RULE.logs({ u: 1, v: 6 })],
  ['kural', 'kereste_yigini_yaniyor', 'HEADWATER · yanan yığın (YANIYOR)', () => RULE.logs({ u: 1, v: 6, burn: true })],
  ['kural', 'kul_izi', 'HEADWATER · yanıp boşalan karenin kül izi', () => RULE.ash({})],
  ['kural', 'dokum_olugu_4kare', 'CAIRN · döküm oluğu (4 kare)', () => RULE.trough({ len: 4 })],
  ['kural', 'varil', 'EMBER · patlayan varil', () => RULE.barrel({})],
  ['kural', 'varil_fitilli', 'EMBER · darbe almış varil (PATLAR)', () => RULE.barrel({ fuse: true })],
  ['kural', 'asansor_kabini', 'SOLACE · asansör kabini ve durak', () => RULE.shaft({})],
  ['kural', 'su_havuzu_2x3', 'QUORUM · su basmış bölme (2×3 kare)', () => RULE.pool({ w: 2, d: 3 })],
  ['kural', 'yuruyen_yol_4kare', 'EDDY · yürüyen yol (4 kare, doğuya akar)', () => RULE.walkway({ len: 4, flow: 1 })],
  ['kural', 'yuruyen_yol_4kare_durmus', 'EDDY · savunmada durmuş yürüyen yol', () => RULE.walkway({ len: 4, flow: 0 })],
  ['EDDY', 'gedik_molozu', 'EDDY kiti · gedik molozu (dağılmış bavullar)', () => RULE.rubble({})],
  ['EDDY', 'sivil_sunucu', 'EDDY kiti · sivil sunucu (bilgi kiosku)', () => RULE.civilT({})],
  ['EDDY', 'kopya_kabini', 'EDDY kiti · kopya dolabı (tarayıcı kabin)', () => RULE.copyT({})],
  ['kural', 'co2_memesi', 'VERITY · CO₂ memesi (tavandan iner; kare boş kalır)', () => RULE.nozzle({ id: 'A' })],
  ['kural', 'bulut_arti', 'VERITY · söndürme bulutu (artı alanı, dolu)', () => RULE.cloud({})],
  ['kural', 'bulut_dagilan', 'VERITY · söndürme bulutu (dağılırken, ince)', () => RULE.cloud({ thin: true })],
  ['kural', 'robot_kol', 'PARAGON · robot kol (doğuya bakar; yön 90° adımla)', () => RULE.robotArm({ dir: 0 })],
  ['kural', 'hurda', 'PARAGON · kolun düşürdüğü makineden kalan hurda', () => RULE.scrap({})],
  ['kural', 'cekirdek_2x2', 'MARS · son YZ çekirdeği (2×2 kare)', () => RULE.core({})],
  ['MARS', 'kapi_gecit_kapali', 'MARS kiti · hava kilidi kapalı (GEÇİT, amber basınç lambası)', () => KIT.MARS.door({ ...GECIT, w: 0.9, h: 1.2, open: 0 })],
  ['makine', 'zirhli_dron', 'Zırhlı dron · VERITY imzası', () => SIG.armorDrone({})],
  ['makine', 'tampon', 'Tampon · WAYPOINT imzası', () => SIG.buffer({})],
  ['makine', 'capa_robotu', 'Çapa robotu · HALCYON imzası (SABİT)', () => SIG.anchorBot({})],
  ['makine', 'montajci', 'Montajcı · PARAGON imzası', () => SIG.assembler({})],
  ['makine', 'itki_dronu', 'İtki dronu · LODESTAR imzası (Ek 3; kısa harf İ)', () => SIG.itkiDrone({})],
  ['makine', 'muhurleyici', 'Mühürleyici · TESSEL imzası (Ek 3)', () => SIG.sealer({})],
  ['kural', 'kalas', 'Kalas · Mühürleyicinin kurduğu kırılabilir engel', () => RULE.kalas({})],
  ['kural', 'konteyner_inmis', 'TESSEL · inmiş konteyner (duvar gibi geçilmez; halatlar kısa)', () => RULE.cargo({ hang: 0, top: 1.3 })],
  ['kural', 'cekirdek_2x2_hasarli', 'MARS · çekirdek hasarlı (ışık yarıda, çatlak, süzülen parçalar)', () => RULE.core({ state: 'hit' })],
  ['kural', 'cekirdek_2x2_dustu', 'MARS · çekirdek düştü (ışık sönük, kırık kubbe, bükük kafes)', () => RULE.core({ state: 'down' })],
);

const ex = new GLTFExporter();
const b64 = (buf) => { const u = new Uint8Array(buf); let s = ''; for (let i = 0; i < u.length; i += 0x8000) s += String.fromCharCode.apply(null, u.subarray(i, i + 0x8000)); return btoa(s); };
const out = [];
for (const [grp, name, label, mk] of L) {
  try {
    const g = await mk(); const sc = new THREE.Scene(); g.name = name; sc.add(g); g.updateMatrixWorld(true);
    let tris = 0, meshes = 0, emis = false; const mats = new Set();
    g.traverse((o) => { if (o.isMesh) { meshes++; const gg = o.geometry; tris += gg.index ? gg.index.count / 3 : gg.attributes.position.count / 3; (Array.isArray(o.material) ? o.material : [o.material]).forEach((m) => { mats.add(m.uuid); if (m.emissive && m.emissive.getHex() && (m.emissiveIntensity ?? 1) > 0) emis = true; }); } });
    const bb = new THREE.Box3().setFromObject(g); const sz = bb.getSize(new THREE.Vector3());
    const buf = await ex.parseAsync(sc, { binary: true, onlyVisible: true, maxTextureSize: 512 });
    out.push({ grp, name, label, tris: Math.round(tris), meshes, mats: mats.size, emission: emis, size: [+sz.x.toFixed(3), +sz.y.toFixed(3), +sz.z.toFixed(3)], min: [+bb.min.x.toFixed(3), +bb.min.y.toFixed(3), +bb.min.z.toFixed(3)], bytes: buf.byteLength, data: b64(buf) });
  } catch (e) { out.push({ grp, name, label, err: String((e && e.stack) || e) }); }
}
window.__out = out; window.__done = true;
