// BASKIN ORTAMLARI · makineler aynı, tesis değişir: 3 tesis × (engel, palet, kepenk), her kare aynı izometrik kamerayla tek tek işlenir.
import * as THREE from 'three';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js';
import { GTAOPass } from 'three/addons/postprocessing/GTAOPass.js';
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js';
import { OutputPass } from 'three/addons/postprocessing/OutputPass.js';
import { OBST, DOORS } from './senv.js';
import { locker, shutter } from './bmodels.js';
import { palletStack } from './smodels.js';
import { M, put } from './rmodels.js';
import { finish } from './rtex.js';
const q = new URLSearchParams(location.search); const FAST = !!q.get('fast'); const SS = FAST ? 1 : 2; const W = 1920, H = 1080;
await Promise.all(['500 20px "IBM Plex Mono"', '700 20px "IBM Plex Mono"', '400 20px "Libre Franklin"', '600 20px "Libre Franklin"', '800 60px "Big Shoulders Stencil Display"'].map((f) => document.fonts.load(f)));
const TW = 486, TH = 262, X0 = 400, Y0 = 150, GX = 14, GY = 26;
const renderer = new THREE.WebGLRenderer({ antialias: false, preserveDrawingBuffer: true }); renderer.setPixelRatio(SS); renderer.setSize(TW, TH, false);
renderer.toneMapping = THREE.ACESFilmicToneMapping; renderer.shadowMap.enabled = true; renderer.shadowMap.type = THREE.PCFSoftShadowMap; renderer.outputColorSpace = THREE.SRGBColorSpace;
const env = new THREE.PMREMGenerator(renderer).fromScene(new RoomEnvironment(renderer), 0.04).texture;
const FACS = [['VERITY', 'Banka veri merkezi', 'iki katlı veri bloğu · koli paleti · kafes ızgara kepenk'], ['HEADWATER', 'Kereste fabrikası (Ek 1 kiti)', 'kereste istifi · tomruk yığını · sürgü kapı'], ['WAYPOINT', 'Lojistik deposu (öneri)', 'kafesli araba · streçli palet · rampa kapısı']];
const COLS = [['locker', 'ENGEL (dolap yerine)'], ['pallet', 'PALET'], ['door', 'KEPENK']];
const CAP = { VERITY: ['kiralık kasa + delikli dolap, köprüyle', 'koli paleti (ortak)', 'krom kafes ızgara, kart okuyucu'], HEADWATER: ['branda örtülü, bantlı kereste istifi', 'kereste istifi (2 kare)', 'ahşap sürgü kapı'], WAYPOINT: ['tekerlekli tel kafes, içinde koliler', 'streç filmli koli paleti', 'seksiyonel kapı, kauçuk tampon'] };
const sheet = document.createElement('canvas'); sheet.width = W; sheet.height = H; const x = sheet.getContext('2d'); x.fillStyle = '#17191b'; x.fillRect(0, 0, W, H);
const az = THREE.MathUtils.degToRad(32), el = THREE.MathUtils.degToRad(35.3); const dir = new THREE.Vector3(Math.cos(el) * Math.sin(az), Math.sin(el), Math.cos(el) * Math.cos(az));
const sign = { text: 'GEÇİT', bg: '#1f6b3c', fg: '#f2f6ef' };
for (const [ri, [fac]] of FACS.entries()) for (const [ci, [kind]] of COLS.entries()) {
  const scene = new THREE.Scene(); scene.background = new THREE.Color(0x1b1e20); scene.environment = env;
  put(scene, new THREE.PlaneGeometry(8, 8), M({ color: 0xb4b9b6, metalness: 0.3, roughness: 0.44, envMapIntensity: 0.45 }), [0, 0, 0], [-Math.PI / 2, 0, 0], null, { cast: false });
  for (let k = -2; k <= 2; k++) { put(scene, new THREE.BoxGeometry(5, 0.002, 0.012), M({ color: 0x5d6468 }), [0, 0.001, k - 0.5], [0, 0, 0], null, { cast: false }); put(scene, new THREE.BoxGeometry(0.012, 0.002, 5), M({ color: 0x5d6468 }), [k - 0.5, 0.001, 0], [0, 0, 0], null, { cast: false }); }
  let m; const O = OBST[fac] || {};
  if (kind === 'locker') { m = new THREE.Group(); for (const dx of [-0.5, 0.5]) { const o = O.locker ? O.locker({ u: dx > 0 ? 3 : 1, v: 2 }) : locker({ color: 0x7d8992 }); o.position.x = dx; m.add(o); } if (O.bridge) m.add(O.bridge('x')); }
  else if (kind === 'pallet') m = O.pallet ? O.pallet(2, 1, palletStack) : palletStack(2, 1);
  else { m = (DOORS[fac] || shutter)({ w: 1.6, h: 1.3, open: 0.62, lamp: 0x46ff8c, sign }); }
  m.rotation.y = -0.35; scene.add(m);
  scene.add(new THREE.HemisphereLight(0xe8eef3, 0x2b2724, 0.55)); const k = new THREE.DirectionalLight(0xfff3e2, 2.4); k.position.set(-2.2, 6, -1.0); k.castShadow = true; k.shadow.mapSize.set(2048, 2048); Object.assign(k.shadow.camera, { left: -3, right: 3, top: 3, bottom: -3, near: 0.5, far: 14 }); k.shadow.camera.updateProjectionMatrix(); k.shadow.bias = -0.0003; k.shadow.normalBias = 0.02; scene.add(k);
  const f = new THREE.DirectionalLight(0xdfe7ee, 0.7); f.position.copy(dir).multiplyScalar(6); scene.add(f);
  const hgt = kind === 'door' ? 2.35 : 1.85, cam = new THREE.OrthographicCamera((-hgt * TW) / TH / 2, (hgt * TW) / TH / 2, hgt / 2, -hgt / 2, 0.1, 40); const tgt = new THREE.Vector3(0, kind === 'door' ? 0.82 : 0.5, 0); cam.position.copy(tgt).addScaledVector(dir, 12); cam.lookAt(tgt);
  const comp = new EffectComposer(renderer); comp.addPass(new RenderPass(scene, cam)); if (!FAST) { const gt = new GTAOPass(scene, cam, TW * SS, TH * SS); gt.blendIntensity = 0.85; comp.addPass(gt); }
  comp.addPass(new UnrealBloomPass(new THREE.Vector2(TW * SS, TH * SS), 0.16, 0.4, 1.0)); comp.addPass(new OutputPass()); comp.render();
  const tx = X0 + ci * (TW + GX), ty = Y0 + ri * (TH + GY); x.drawImage(renderer.domElement, tx, ty, TW, TH);
  const g = x.createLinearGradient(0, ty + TH - 44, 0, ty + TH); g.addColorStop(0, 'rgba(15,17,18,0)'); g.addColorStop(1, 'rgba(15,17,18,0.86)'); x.fillStyle = g; x.fillRect(tx, ty + TH - 44, TW, 44);
  x.font = '400 15px "Libre Franklin"'; x.fillStyle = '#D5DBDD'; x.fillText(CAP[fac][ci], tx + 12, ty + TH - 12); x.strokeStyle = '#3d4549'; x.lineWidth = 1.5; x.strokeRect(tx + 0.75, ty + 0.75, TW - 1.5, TH - 1.5); comp.dispose(); }
const T = (s, X, Y, o = {}) => { x.save(); x.font = `${o.w || 400} ${o.px || 18}px "${o.f || 'Libre Franklin'}"`; x.fillStyle = o.c || '#E9EDEB'; x.textAlign = o.a || 'left'; x.letterSpacing = (o.ls || 0) + 'px'; x.fillText(s, X, Y); x.restore(); };
T('BASKIN ORTAMLARI · MAKİNELER AYNI, TESİS DEĞİŞİR', 40, 62, { f: 'IBM Plex Mono', w: 700, px: 32, ls: 1.5 });
T('Kural aynı: engel kare kaplar ve geçilmez, kepenk aynı yerde açılır. Değişen görünüm: dolap ve paletlerin yerine tesisin kendi eşyası, kepenk tesisin kapısı. Kenarda duvar yok.', 40, 98, { px: 19, c: '#AEB8BC' });
COLS.forEach(([, name], ci) => T(name, X0 + ci * (TW + GX) + 2, Y0 - 14, { f: 'IBM Plex Mono', w: 700, px: 18, ls: 1.5, c: '#AEB8BC' }));
FACS.forEach(([fac, name, parts], ri) => { const ty = Y0 + ri * (TH + GY); x.fillStyle = '#6b7378'; x.fillRect(40, ty + 4, 5, TH - 8); T(fac, 60, ty + 34, { f: 'IBM Plex Mono', w: 700, px: 28, c: '#EF4B3C', ls: 1 }); T(name, 60, ty + 64, { px: 19, w: 600 });
  const words = parts.split(' · '); let yy = ty + 100; for (const w of words) { T(w, 60, yy, { px: 17, c: '#AEB8BC' }); yy += 24; } T(ri === 0 ? 'R01–R09' : ri === 1 ? 'R10' : 'henüz ekranda yok', 60, yy + 12, { px: 16, c: '#8A959A' }); });
document.body.appendChild(finish(sheet, W, H, { vig: 0.25, grain: 0.02, seed: 7 })); window.__done = true;
