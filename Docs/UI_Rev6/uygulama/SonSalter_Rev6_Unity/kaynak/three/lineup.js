// Model dizisi: her model kendi hücresinde, tahtayla aynı eş ölçülü açıdan, ÇELİK ışığıyla. ?set=mach|pawn|obj|kit  &cols=4&cell=480x360
import * as THREE from 'three';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';
import { M, put } from './rmodels.js';
import { condenser, civilServer, fuseBoard, trench, letterPawn, dogPawn, robotPiece, loadFont, shutter } from './bmodels.js';
import { dronePiece, mortarPiece, liftPiece, copyCabinet, valve, supplyCrate, antennaMast, fieldRelay, palletStack, carriedLoad } from './smodels.js';
import { KIT, RULE } from './sk.js';
import { SIG } from './sig.js';
import './sk2.js';
import { CELIK } from './th_celik.js';
const q = new URLSearchParams(location.search); const SET = q.get('set') || 'mach'; const COLS = +q.get('cols') || 4; const [CW, CH] = (q.get('cell') || '480x360').split('x').map(Number);
await Promise.all(['700 20px "IBM Plex Mono"', '600 20px "Libre Franklin"', '800 60px "Big Shoulders Stencil Display"'].map((f) => document.fonts.load(f)));
const font = await loadFont(); const pm = () => CELIK.pawn({});
const S = (text, bg = '#1d2022', fg = '#e9e4d6') => ({ text, bg, fg });
const SETS = {
  mach: [['BAKIM ROBOTU', () => robotPiece()], ['DRON', () => dronePiece({})], ['HAVAN', () => mortarPiece({})], ['TAŞIYICI', () => liftPiece({})],
    ['ALEV ROBOTU', () => SIG.flamer({})], ['PATLAYAN ROBOT', () => SIG.bomber({})], ['KALKAN DRONU', () => SIG.shieldDrone({})], ['ÇOĞALTICI', () => SIG.copier({})],
    ['KİLİTLEYİCİ', () => SIG.locker2({})], ['KIRAĞI DRONU', () => SIG.frostDrone({})], ['ZIRHLI DRON', () => SIG.armorDrone({})], ['TAMPON', () => SIG.buffer({})],
    ['ÇAPA ROBOTU', () => SIG.anchorBot({})], ['MONTAJCI', () => SIG.assembler({})], ['MIKNATIS DRONU', () => SIG.magnetDrone({})], ['KIZGIN ROBOT', () => SIG.hotRobot({})]],
  ek3: [['İTKİ DRONU', () => SIG.itkiDrone({})], ['KONTEYNER · İNMİŞ', () => RULE.cargo({ hang: 0, top: 1.25 })], ['KONTEYNER · ASKIDA', () => RULE.cargo({ hang: 0.42, top: 1.6 })], ['KERESTE YIĞINI', () => RULE.logs({ u: 2, v: 5 })], ['KERESTE · YANAR 1', () => RULE.logs({ u: 4, v: 3, burn: true })]],
  tk: [['MÜHÜRLEYİCİ', () => SIG.sealer({})], ['KALAS', () => RULE.kalas({})], ['SOĞUTMALI KONTEYNER', () => KIT.TESSEL.wall2({})], ['EZİK SAC · GEDİK', () => KIT.TESSEL.rubble({})]],
  aicore: [['ÇEKİRDEK · SAĞLAM', () => RULE.core({})], ['ÇEKİRDEK · HASARLI', () => RULE.core({ state: 'hit' })], ['ÇEKİRDEK · DÜŞTÜ', () => RULE.core({ state: 'down' })]],
  mars: [['YAŞAM · VERİ SÜTUNU', () => KIT.MARS_C.wall({})], ['REAKTÖR · SOĞUTUCU TANKI', () => KIT.MARS_R.wall({})], ['ÇEKİRDEK · KABLO TÜNELİ', () => KIT.MARS_C.channel(1)]],
  ek3d: [['DRON', () => dronePiece({})], ['KIRAĞI DRONU', () => SIG.frostDrone({})], ['ZIRHLI DRON', () => SIG.armorDrone({})], ['İTKİ DRONU', () => SIG.itkiDrone({})]],
  core: [['BAKIM ROBOTU', () => robotPiece()], ['DRON', () => dronePiece({})], ['HAVAN', () => mortarPiece({})], ['TAŞIYICI', () => liftPiece({})]],
  pawn: [['T', () => letterPawn('T', font, pm())], ['E', () => letterPawn('E', font, pm())], ['A', () => letterPawn('A', font, pm())], ['KÖPEK', () => dogPawn(pm())]],
  obj: [['SOĞUTMA ÜNİTESİ', () => condenser()], ['SİVİL SUNUCU', () => civilServer()], ['PANO', () => fuseBoard()], ['KOPYA DOLABI', () => copyCabinet()], ['VANA', () => valve()], ['İKMAL KASASI', () => supplyCrate({})], ['İKMAL · AÇIK', () => supplyCrate({ open: true })], ['ANTEN', () => antennaMast()],
    ['SAHA RÖLESİ', () => fieldRelay()], ['KOLİ PALETİ', () => palletStack(1, 1)], ['YÜK', () => carriedLoad()], ['KEPENK', () => shutter({ w: 0.9, h: 1.2, open: 0.55, lamp: 0xffb347, sign: S('GİRİŞ') })]],
};
const PICK = q.get('pick'); const L = PICK ? PICK.split(',').map((i) => SETS[SET][+i]) : SETS[SET]; const ROWS = Math.ceil(L.length / COLS); const W = CW * COLS, H = CH * ROWS;
const renderer = new THREE.WebGLRenderer({ antialias: true, preserveDrawingBuffer: true }); renderer.setPixelRatio(2); renderer.setSize(W, H, false); renderer.toneMapping = THREE.ACESFilmicToneMapping; renderer.outputColorSpace = THREE.SRGBColorSpace; renderer.shadowMap.enabled = true; renderer.shadowMap.type = THREE.PCFSoftShadowMap; renderer.setScissorTest(true);
const pmrem = new THREE.PMREMGenerator(renderer); const env = pmrem.fromScene(new RoomEnvironment(renderer), 0.04).texture;
const labels = [];
for (let i = 0; i < L.length; i++) { const [name, mk] = L[i]; const col = i % COLS, row = (i / COLS) | 0;
  const sc = new THREE.Scene(); sc.background = new THREE.Color(0x1c1f22); sc.environment = env;
  put(sc, new THREE.BoxGeometry(1.0, 0.04, 1.0), M({ color: 0xc2c6c2, roughness: 0.45, metalness: 0.3 }), [0, -0.02, 0], [0, 0, 0], null, { cast: false });
  sc.add(new THREE.HemisphereLight(0xe8eef3, 0x2b2724, 0.5)); const k = new THREE.DirectionalLight(0xfff3e2, 2.3); k.position.set(-3, 12, -1.5); k.castShadow = true; k.shadow.mapSize.set(2048, 2048); Object.assign(k.shadow.camera, { left: -2, right: 2, top: 2, bottom: -2, near: 1, far: 30 }); k.shadow.bias = -0.0003; sc.add(k);
  const sp = new THREE.SpotLight(0xfff6ea, 420, 0, 0.5, 1, 2); sp.position.set(0, 16, 0); sc.add(sp);
  const m = mk(); m.rotation.y = q.get('ry') ? +q.get('ry') : Math.atan2(-0.55, -1); sc.add(m);
  const bb = new THREE.Box3().setFromObject(m); const ctr = bb.getCenter(new THREE.Vector3()); const sz = bb.getSize(new THREE.Vector3()); const R = Math.max(sz.x, sz.y, sz.z, 0.9) * 0.82;
  const asp = CW / CH; const cam = new THREE.OrthographicCamera(-R * asp, R * asp, R, -R, 0.1, 100); const el = THREE.MathUtils.degToRad(35.3), D = 30;
  cam.position.set(ctr.x - (D * Math.cos(el)) / Math.SQRT2, ctr.y + D * Math.sin(el), ctr.z + (D * Math.cos(el)) / Math.SQRT2); cam.lookAt(ctr); cam.updateProjectionMatrix();
  const X = col * CW, Y = (ROWS - 1 - row) * CH; renderer.setViewport(X, Y, CW, CH); renderer.setScissor(X, Y, CW, CH); renderer.render(sc, cam);
  let tris = 0; m.traverse((o) => { if (o.isMesh) { const g = o.geometry; tris += g.index ? g.index.count / 3 : g.attributes.position.count / 3; } });
  labels.push([name, col * CW, row * CH, Math.round(tris)]); }
const out = document.createElement('canvas'); out.width = W; out.height = H; const x = out.getContext('2d'); x.drawImage(renderer.domElement, 0, 0, W, H);
x.font = '700 18px "IBM Plex Mono"'; for (const [n, X, Y, t] of labels) { x.fillStyle = 'rgba(0,0,0,0.55)'; x.fillRect(X + 8, Y + 8, x.measureText(n).width + 16, 28); x.fillStyle = '#e9edeb'; x.fillText(n, X + 16, Y + 28); x.fillStyle = '#8a959a'; x.font = '500 14px "IBM Plex Mono"'; x.fillText(`${t} üçgen`, X + 16, Y + CH - 12); x.font = '700 18px "IBM Plex Mono"'; x.strokeStyle = '#33393d'; x.strokeRect(X + 0.5, Y + 0.5, CW - 1, CH - 1); }
document.body.appendChild(out); window.__done = true;
