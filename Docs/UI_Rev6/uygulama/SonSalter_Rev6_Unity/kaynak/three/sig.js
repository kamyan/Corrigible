// Ek 1 · imza makineleri: genel makinelerle aynı aile (kırmızı halkalı taban, grafit gövde, kırmızı ayrıntı, kırmızı göz).
// Her biri bir tanınır ekle ayrılır: alev borusu + yakıt tüpleri + hortum, sırtta bağlı patlayıcı tüpler ve tetikleyici, kalkan halkası, kopya kafası, kelepçe çenesi, buz tankı.
import * as THREE from 'three';
import { M, RB, put, paint, maint, drone, mortar, locker as liftBody } from './rmodels.js';
import { flames, flameMap } from './sk.js';
import { MMAT } from './mmat.js';
const PI = Math.PI;
const C = (hot) => (hot ? { ...MMAT(), body: paint(0x7a4a34), side: paint(0x6a3a28) } : MMAT()); // pişirilmiş boyalı metal (mmat.js)
function base(g, r = 0.37, dim = false) { put(g, new THREE.CylinderGeometry(r, r + 0.03, 0.06, 48), paint(0x4a1712, { metalness: 0.3 }), [0, 0.03, 0]); put(g, new THREE.TorusGeometry(r + 0.005, 0.02, 10, 64), dim ? M({ color: 0x4a1410, roughness: 0.6 }) : M({ color: 0x6a120c, emissive: 0xff2a18, emissiveIntensity: 1.4 }), [0, 0.06, 0], [PI / 2, 0, 0], null, { cast: false }); }
function wheels(g, c, w = 0.24, z = 0.19) { for (const [sx, sz] of [[-1, 1], [1, 1], [-1, -1], [1, -1]]) { const p = [sx * w, 0.135, sz * z]; put(g, new THREE.CylinderGeometry(0.075, 0.075, 0.07, 22), c.rubber, p, [0, 0, PI / 2]); put(g, new THREE.CylinderGeometry(0.072, 0.072, 0.045, 22), c.tread, p, [0, 0, PI / 2]); put(g, new THREE.CylinderGeometry(0.045, 0.045, 0.076, 16), c.steel, p, [0, 0, PI / 2]); put(g, new THREE.CylinderGeometry(0.015, 0.015, 0.082, 10), c.shadow, p, [0, 0, PI / 2]); } }
const tube = (par, pts, r, mat, seg = 20) => put(par, new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pts.map((p) => new THREE.Vector3(...p))), seg, r, 8), mat);
// gövde: bakım robotunun alt yarısı (tekerlekli şasi + kutu gövde + baş), ölçek ~1
function torso(g, c, o = {}) { put(g, RB(0.46, 0.13, 0.5, 0.03), c.shadow, [0, 0.18, 0]); wheels(g, c); put(g, RB(0.4, 0.42, 0.36, 0.04, 3), c.body, [0, 0.46, -0.02]); put(g, new THREE.PlaneGeometry(0.22, 0.1), c.vent, [0, 0.36, 0.161]);
  for (let i = 0; i < 3; i++) put(g, RB(0.32, 0.01, 0.005, 0.003), c.shadow, [0, 0.34 + i * 0.1, 0.163]); put(g, RB(0.4, 0.025, 0.36, 0.01), c.detail, [0, 0.68, -0.02]);
  if (o.head !== false) { put(g, RB(0.26, 0.13, 0.22, 0.03), c.side, [0, 0.77, 0]); put(g, RB(0.18, 0.025, 0.01, 0.005), c.eye, [0, 0.78, 0.112], [0, 0, 0], null, { cast: false }); } }

// ALEV ROBOTU (HEADWATER): sırtta bantlı iki yakıt tüpü ve vanaları, tüpten kola hortum, sağ kolda alev borusu ve namlu kalkanı, ucunda küçük pilot alev; o.fire = alev püskürtüyor
function flamer(o = {}) { const g = new THREE.Group(); base(g, 0.38, o.dim); const r = new THREE.Group(); r.position.y = 0.06; g.add(r); const c = C(); torso(r, c);
  const tank = paint(0x7a1a12, { metalness: 0.3 }), band = paint(0x2a1210, { metalness: 0.4 }), hose = paint(0x1d1e20, { roughness: 0.8, metalness: 0.1 });
  for (const sx of [-0.1, 0.1]) { put(r, new THREE.CylinderGeometry(0.075, 0.075, 0.42, 18), tank, [sx, 0.5, -0.26]); put(r, new THREE.SphereGeometry(0.075, 14, 8, 0, PI * 2, 0, PI / 2), tank, [sx, 0.71, -0.26]); for (const y of [0.38, 0.6]) put(r, new THREE.CylinderGeometry(0.079, 0.079, 0.025, 18), band, [sx, y, -0.26]); put(r, new THREE.CylinderGeometry(0.018, 0.018, 0.06, 10), c.shadow, [sx, 0.81, -0.26]); }
  put(r, new THREE.TorusGeometry(0.12, 0.015, 6, 20, PI), c.shadow, [0, 0.62, -0.14], [0, 0, 0]);
  tube(r, [[0.1, 0.83, -0.26], [0.18, 0.9, -0.16], [0.3, 0.74, -0.02], [0.25, 0.56, 0.06]], 0.018, hose);
  const arm = new THREE.Group(); arm.position.set(0.24, 0.5, 0.06); arm.rotation.x = -0.15; r.add(arm); put(arm, new THREE.SphereGeometry(0.06, 14, 10), c.shadow, [0, 0, 0]); put(arm, new THREE.CylinderGeometry(0.035, 0.045, 0.46, 14), c.side, [0, 0, 0.25], [PI / 2, 0, 0]);
  put(arm, new THREE.CylinderGeometry(0.075, 0.045, 0.13, 18, 1, true), paint(0x2b2d2f, { metalness: 0.7, side: THREE.DoubleSide }), [0, 0, 0.52], [PI / 2, 0, 0]); put(arm, new THREE.CylinderGeometry(0.022, 0.022, 0.1, 10), c.detail, [0, 0, 0.5], [PI / 2, 0, 0]);
  const pf = new THREE.Mesh(new THREE.PlaneGeometry(0.07, 0.12), new THREE.MeshBasicMaterial({ map: flameMap(), transparent: true, depthWrite: false, toneMapped: false, side: THREE.DoubleSide })); pf.position.set(0, 0.04, 0.61); pf.rotation.set(0.15, -PI / 4, 0); pf.renderOrder = 6; arm.add(pf);
  if (o.fire) { const f = flames(0.5, 0.45, 7); f.rotation.x = PI / 2; f.position.set(0, -0.05, 0.9); f.scale.set(0.7, 1.6, 0.7); arm.add(f); }
  g.scale.setScalar(0.92); return g; }
// PATLAYAN ROBOT (EMBER): kısa gövde, sarı-siyah şerit, sırtta kayışla bağlı üç patlayıcı tüp, üstte tetik kutusu (kırmızı lamba, anten) ve kablolar
function bomber(o = {}) { const g = new THREE.Group(); base(g, 0.36, o.dim); const r = new THREE.Group(); r.position.y = 0.06; g.add(r); const c = C();
  put(r, RB(0.46, 0.13, 0.5, 0.03), c.shadow, [0, 0.18, 0]); wheels(r, c); put(r, RB(0.42, 0.18, 0.42, 0.04), c.body, [0, 0.33, 0]);
  const hz = (() => { const cv = document.createElement('canvas'); cv.width = 256; cv.height = 32; const x = cv.getContext('2d'); x.fillStyle = '#E0B021'; x.fillRect(0, 0, 256, 32); x.fillStyle = '#16130F'; for (let i = -2; i < 14; i++) { x.beginPath(); x.moveTo(i * 24, 32); x.lineTo(i * 24 + 11, 32); x.lineTo(i * 24 + 27, 0); x.lineTo(i * 24 + 16, 0); x.closePath(); x.fill(); } const t = new THREE.CanvasTexture(cv); t.colorSpace = THREE.SRGBColorSpace; return t; })();
  put(r, new THREE.CylinderGeometry(0.215, 0.215, 0.05, 24, 1, true), M({ map: hz, roughness: 0.5, side: THREE.DoubleSide }), [0, 0.4, 0]);
  const can = paint(0x4a2e26, { metalness: 0.35, roughness: 0.5 }), capM = paint(0x2a2b2d, { metalness: 0.6 });
  for (const [px, pz] of [[-0.1, -0.06], [0.1, -0.06], [0, 0.1]]) { put(r, new THREE.CylinderGeometry(0.095, 0.095, 0.34, 18), can, [px, 0.6, pz]); put(r, new THREE.SphereGeometry(0.095, 16, 8, 0, PI * 2, 0, PI / 2), can, [px, 0.77, pz]); put(r, new THREE.CylinderGeometry(0.1, 0.1, 0.03, 18), capM, [px, 0.445, pz]); }
  for (const y of [0.53, 0.69]) put(r, new THREE.TorusGeometry(0.205, 0.013, 6, 32), c.detail, [0, y, -0.005], [PI / 2, 0, 0]);
  put(r, RB(0.13, 0.07, 0.1, 0.012), c.shadow, [0, 0.87, 0.0]); put(r, new THREE.SphereGeometry(0.027, 12, 8), c.eye, [0.035, 0.915, 0.02], [0, 0, 0], null, { cast: false }); put(r, new THREE.CylinderGeometry(0.006, 0.006, 0.15, 6), c.shadow, [-0.04, 0.97, -0.01]);
  const wire = paint(0xc9a227, { roughness: 0.6 }); tube(r, [[-0.05, 0.86, 0.04], [-0.1, 0.82, 0.08], [-0.1, 0.74, 0.12]], 0.006, wire, 10); tube(r, [[0.05, 0.86, 0.04], [0.09, 0.8, 0.1], [0.06, 0.74, 0.17]], 0.006, c.detail, 10);
  put(r, RB(0.16, 0.025, 0.01, 0.005), c.eye, [0, 0.36, 0.215], [0, 0, 0], null, { cast: false }); return g; }
// KALKAN DRONU (SOLACE): dron + altında kalkan halkası (kahverengi niyetin sahibi), halkada üç yayıcı düğüm, yarı saydam kalkan diski
function shieldDrone(o = {}) { const g = new THREE.Group(); base(g, 0.34, o.dim); put(g, new THREE.CylinderGeometry(0.022, 0.03, 0.44, 12), paint(0x34373a, { metalness: 0.6 }), [0, 0.28, 0]); const d = drone({ hover: 0.74, size: 0.98 }); g.add(d);
  const br = paint(0x854005, { metalness: 0.4, roughness: 0.4 }); const ring = new THREE.Mesh(new THREE.TorusGeometry(0.3, 0.025, 10, 48), br); ring.position.set(0, 0.52, 0); ring.rotation.x = PI / 2; g.add(ring);
  const disc = new THREE.Mesh(new THREE.CircleGeometry(0.29, 40), M({ color: 0xd9a06a, transparent: true, opacity: 0.28, depthWrite: false, side: THREE.DoubleSide })); disc.position.set(0, 0.52, 0); disc.rotation.x = -PI / 2; g.add(disc);
  for (let i = 0; i < 3; i++) { const a = (i * 2 * PI) / 3; put(g, new THREE.CylinderGeometry(0.008, 0.008, 0.2, 6), paint(0x34373a), [Math.cos(a) * 0.18, 0.62, Math.sin(a) * 0.18], [Math.sin(a) * 0.9, 0, -Math.cos(a) * 0.9]); put(g, RB(0.07, 0.05, 0.07, 0.012), br, [Math.cos(a + 1.05) * 0.3, 0.52, Math.sin(a + 1.05) * 0.3]); } return g; }
// ÇOĞALTICI (EDDY): gövde üstünde kopya kafesi (iki kayık kutu), yanda kopya simgesi; o.copy = kopyası (açık gri, KOPYA bandı)
function copier(o = {}) { const g = new THREE.Group(); base(g, 0.37, o.dim); const r = new THREE.Group(); r.position.y = 0.06; g.add(r); const c = C(); if (o.copy) { c.body = paint(0x8d9196); c.side = paint(0x777b80); }
  torso(r, c, { head: false }); put(r, RB(0.3, 0.18, 0.28, 0.02), c.side, [-0.05, 0.8, -0.04]); put(r, RB(0.3, 0.18, 0.28, 0.02), o.copy ? M({ color: 0xcfd2d4, roughness: 0.5, transparent: true, opacity: 0.6 }) : c.detail, [0.07, 0.88, 0.06]);
  if (!o.copy) { put(r, RB(0.2, 0.022, 0.012, 0.004), c.shadow, [0.07, 0.93, 0.205]); put(r, RB(0.2, 0.012, 0.1, 0.004), c.steel, [0.07, 0.905, 0.25], [0.18, 0, 0]); put(r, new THREE.PlaneGeometry(0.16, 0.1), c.vent, [-0.201, 0.8, -0.04], [0, -PI / 2, 0]); for (const sx of [-0.06, 0.2]) put(r, new THREE.CylinderGeometry(0.012, 0.012, 0.29, 8), c.chrome, [sx, 0.975, 0.06], [PI / 2, 0, 0]); }
  put(r, RB(0.18, 0.025, 0.01, 0.005), c.eye, [0.07, 0.88, 0.205], [0, 0, 0], null, { cast: false });
  const cv = document.createElement('canvas'); cv.width = 128; cv.height = 128; const x = cv.getContext('2d'); x.fillStyle = o.copy ? '#d9dcde' : '#8a1c15'; x.fillRect(0, 0, 128, 128); x.strokeStyle = o.copy ? '#2b2e31' : '#f3efe6'; x.lineWidth = 9; x.strokeRect(24, 24, 52, 52); x.fillStyle = o.copy ? '#2b2e31' : '#f3efe6'; x.fillRect(48, 48, 52, 52); if (o.copy) { x.fillStyle = '#2b2e31'; x.font = '700 22px "IBM Plex Mono"'; x.textAlign = 'center'; x.fillText('KOPYA', 64, 122); }
  const t = new THREE.CanvasTexture(cv); t.colorSpace = THREE.SRGBColorSpace; put(r, new THREE.PlaneGeometry(0.26, 0.26), M({ map: t, roughness: 0.5 }), [0, 0.47, 0.165], [0, 0, 0], null, { cast: false }); put(r, new THREE.PlaneGeometry(0.26, 0.26), M({ map: t, roughness: 0.5 }), [-0.205, 0.47, -0.02], [0, -PI / 2, 0], null, { cast: false }); return g; }
// KİLİTLEYİCİ (QUORUM): taşıyıcı gövdesi, kolunun ucunda menteşeli, açık iki çeneli kelepçe (sarı astarlı)
function locker2(o = {}) { const g = new THREE.Group(); base(g, 0.38, o.dim); const m = liftBody(); m.scale.multiplyScalar(0.92); m.position.y = 0.06; g.add(m); const c = C();
  const cuff = new THREE.Group(); cuff.position.set(0, 0.62 * 0.92 * (1 / 1.2) + 0.06, 0.58 * 0.92 / 1.2 + 0.04); g.add(cuff); const yel = paint(0xc9a227);
  for (const a0 of [0.35, PI + 0.55]) { put(cuff, new THREE.TorusGeometry(0.13, 0.032, 10, 30, PI * 0.78), c.detail, [0, 0, 0], [0, 0, a0]); put(cuff, new THREE.TorusGeometry(0.13, 0.012, 6, 30, PI * 0.78), yel, [0, 0, 0.012], [0, 0, a0]); }
  put(cuff, RB(0.07, 0.07, 0.08, 0.012), c.shadow, [Math.cos(0.2) * 0.13, Math.sin(0.2) * 0.13, 0]); return g; }
// KIRAĞI DRONU (BOREALIS): dron + altında büyük beyaz buz tankı (mavi bantlar), aşağı bakan meme, tankın altında buz sarkıtları; ateş etmez
function frostDrone(o = {}) { const g = new THREE.Group(); base(g, 0.34, o.dim); put(g, new THREE.CylinderGeometry(0.022, 0.03, 0.44, 12), paint(0x34373a, { metalness: 0.6 }), [0, 0.28, 0]); const d = drone({ hover: 0.74, size: 0.98 }); g.add(d);
  const tank = paint(0xe6eef2, { metalness: 0.25, roughness: 0.3 }), blue = paint(0x5c8fb0, { metalness: 0.4 }), ice = M({ color: 0xdff3fb, roughness: 0.1, metalness: 0.1, transparent: true, opacity: 0.85 });
  put(g, new THREE.CylinderGeometry(0.12, 0.12, 0.24, 22), tank, [0, 0.5, -0.02], [PI / 2, 0, 0]); for (const s of [-1, 1]) put(g, new THREE.SphereGeometry(0.12, 18, 10, 0, PI * 2, 0, PI / 2), tank, [0, 0.5, -0.02 + s * 0.12], [s * PI / 2, 0, 0]);
  for (const z of [-0.1, 0.06]) put(g, new THREE.TorusGeometry(0.122, 0.013, 6, 22), blue, [0, 0.5, z]); put(g, new THREE.ConeGeometry(0.055, 0.12, 14), blue, [0, 0.35, 0.06], [PI, 0, 0]);
  for (const [px, pz, hh] of [[-0.06, -0.08, 0.07], [0.05, -0.12, 0.05], [0.07, -0.02, 0.06], [-0.04, 0.0, 0.045]]) put(g, new THREE.ConeGeometry(0.012, hh, 6), ice, [px, 0.385 - hh / 2, pz], [PI, 0, 0], null, { cast: false }); return g; }
// KIZARAN MAKİNE: oluğa itilmiş bakım robotu, alt yarısı kızgın
function hotRobot(o = {}) { const g = new THREE.Group(); base(g, 0.37, o.dim); const r = maint(); r.scale.multiplyScalar(0.84); r.position.y = 0.06 - (o.sink || 0); g.add(r);
  r.traverse((m) => { if (m.isMesh && m.position.y < 0.45) { m.material = m.material.clone(); m.material.color = new THREE.Color(0xd2581e); m.material.emissive = new THREE.Color(0x8a2a08); m.material.emissiveIntensity = 0.6; } }); return g; }
export const SIG = { flamer, bomber, shieldDrone, copier, locker2, frostDrone, hotRobot };
