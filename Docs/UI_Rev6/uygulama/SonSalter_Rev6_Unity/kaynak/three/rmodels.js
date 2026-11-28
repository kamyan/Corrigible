// Gerçekçi baskın modelleri (metre ölçüsünde kurulur, sahnede 1 kare = 1,2 m → ölçek 1/1,2).
// Yerel eksen: ön = +z, yukarı = +y, zemin y = 0. İnsanlar eklem konumlarıyla pozlanır.
import * as THREE from 'three';
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js';
import { cnv, tex, vnoise, fbm, rng } from './rtex.js';
import { MMAT, tread } from './mmat.js';

export const U = 1 / 1.2; // metre → kare
export const M = (o) => new THREE.MeshStandardMaterial({ envMapIntensity: 0.35, ...o });
export const RB = (w, h, d, r = 0.01, s = 2) => new RoundedBoxGeometry(w, h, d, s, Math.min(r, w / 2, h / 2, d / 2));
const V = (a) => new THREE.Vector3(...a);
const Y = new THREE.Vector3(0, 1, 0);
export function put(par, geo, mat, p = [0, 0, 0], r = [0, 0, 0], s = null, o = {}) { const m = new THREE.Mesh(geo, mat); m.position.set(...p); m.rotation.set(...r); if (s) m.scale.set(...s); m.castShadow = o.cast ?? true; m.receiveShadow = o.recv ?? true; if (o.tag) m.userData.tag = o.tag; par.add(m); return m; }
// iki nokta arasında konik uzuv + eklem küreleri
function limb(par, a, b, ra, rb, mat, o = {}) { const A = V(a), B = V(b); const d = B.clone().sub(A); const L = d.length(); const m = new THREE.Mesh(new THREE.CylinderGeometry(rb, ra, L, 16, 1), mat); m.position.copy(A).add(B).multiplyScalar(0.5); m.quaternion.setFromUnitVectors(Y, d.normalize());
  if (o.sx) m.scale.set(o.sx, 1, o.sz || 1); m.castShadow = m.receiveShadow = true; par.add(m); if (!o.noJoint) { put(par, new THREE.SphereGeometry(ra, 16, 12), mat, a); put(par, new THREE.SphereGeometry(rb, 16, 12), mat, b); } return m; }
function boxAlong(par, a, b, w, d, mat, ext = 0, r = 0.02) { const A = V(a), B = V(b); const dv = B.clone().sub(A); const L = dv.length(); const m = new THREE.Mesh(RB(w, L + ext, d, r), mat); m.position.copy(A).add(B).multiplyScalar(0.5); m.quaternion.setFromUnitVectors(Y, dv.normalize()); m.castShadow = m.receiveShadow = true; par.add(m); return m; }

// ---------- dokular ----------
let _fab = null; function fabric() { if (_fab) return _fab; const S = 256, c = cnv(S, S), x = c.getContext('2d'); const im = x.createImageData(S, S), d = im.data; const n = vnoise(77);
  for (let j = 0; j < S; j++) for (let i = 0; i < S; i++) { const k = (j * S + i) * 4; const w = ((i + j) % 4 < 2 ? 1 : 0) * 0.5 + ((i - j + 512) % 4 < 2 ? 1 : 0) * 0.5; const v = 128 + (w - 0.5) * 40 + (fbm(n, i / 20, j / 20, 3) - 0.5) * 60; d[k] = d[k + 1] = d[k + 2] = v; d[k + 3] = 255; }
  x.putImageData(im, 0, 0); const t = tex(c, { srgb: false, repeat: true }); t.repeat.set(6, 6); _fab = t; return t; }
let _grain = null; function grainRough() { if (_grain) return _grain; const S = 256, c = cnv(S, S), x = c.getContext('2d'); const im = x.createImageData(S, S), d = im.data; const n = vnoise(91);
  for (let j = 0; j < S; j++) for (let i = 0; i < S; i++) { const k = (j * S + i) * 4; const v = 150 + (fbm(n, i / 18, j / 18, 4) - 0.5) * 140; d[k] = 255; d[k + 1] = v; d[k + 2] = 255; d[k + 3] = 255; } x.putImageData(im, 0, 0); const t = tex(c, { srgb: false, repeat: true }); t.repeat.set(3, 3); _grain = t; return t; }
export const cloth = (c, o = {}) => M({ color: c, roughness: 0.92, roughnessMap: grainRough(), bumpMap: fabric(), bumpScale: 0.6, ...o });
export const paint = (c, o = {}) => M({ color: c, roughness: 0.55, metalness: 0.35, roughnessMap: grainRough(), ...o });

// ---------- insan ----------
export const POSE = {
  stand: { pel: [0, 0.95, 0], ch: [0, 1.27, 0], nk: [0, 1.5, 0.01], hd: [0, 1.62, 0.02], sh: [[-0.175, 1.43, 0], [0.175, 1.43, 0]], el: [[-0.24, 1.15, -0.01], [0.24, 1.15, -0.01]], wr: [[-0.25, 0.9, 0.04], [0.25, 0.9, 0.04]], hip: [[-0.095, 0.93, 0], [0.095, 0.93, 0]], kn: [[-0.11, 0.5, 0.03], [0.11, 0.5, 0.03]], an: [[-0.12, 0.09, -0.02], [0.12, 0.09, -0.02]] },
  walk: { pel: [0, 0.94, 0], ch: [0, 1.26, 0.04], nk: [0, 1.49, 0.07], hd: [0, 1.61, 0.09], sh: [[-0.175, 1.42, 0.03], [0.175, 1.42, 0.03]], el: [[-0.23, 1.16, 0.13], [0.25, 1.15, -0.08]], wr: [[-0.21, 0.94, 0.25], [0.27, 0.9, -0.1]], hip: [[-0.095, 0.92, 0], [0.095, 0.92, 0]], kn: [[-0.105, 0.53, 0.17], [0.105, 0.5, -0.08]], an: [[-0.11, 0.1, 0.25], [0.11, 0.16, -0.27]] },
  aim: { pel: [0, 0.94, 0], ch: [0, 1.26, 0.02], nk: [0, 1.49, 0.05], hd: [0, 1.61, 0.07], sh: [[-0.175, 1.42, 0.01], [0.175, 1.42, 0.01]], el: [[-0.2, 1.22, 0.2], [0.22, 1.24, 0.2]], wr: [[-0.06, 1.29, 0.39], [0.08, 1.3, 0.41]], hip: [[-0.1, 0.92, 0], [0.1, 0.92, 0]], kn: [[-0.13, 0.5, 0.1], [0.12, 0.5, -0.05]], an: [[-0.15, 0.09, 0.12], [0.14, 0.09, -0.15]] },
  kneel: { pel: [0, 0.56, -0.05], ch: [0, 0.87, 0.03], nk: [0, 1.09, 0.07], hd: [0, 1.19, 0.11], sh: [[-0.175, 1.02, 0.03], [0.175, 1.02, 0.03]], el: [[-0.21, 0.8, 0.13], [0.21, 0.8, 0.13]], wr: [[-0.1, 0.78, 0.33], [0.1, 0.78, 0.33]], hip: [[-0.095, 0.54, -0.03], [0.095, 0.54, -0.03]], kn: [[-0.11, 0.49, 0.38], [0.12, 0.08, 0.05]], an: [[-0.12, 0.09, 0.4], [0.12, 0.1, -0.38]] } };
export function human(o = {}) {
  const P = POSE[o.pose || 'stand']; const g = new THREE.Group(); const b = new THREE.Group(); g.add(b);
  const suit = o.ghost ? o.ghost : cloth(o.suit ?? 0x3b4757), vest = o.ghost ? o.ghost : cloth(o.vest ?? 0x3a3f35, { roughness: 0.85 }), acc = o.ghost ? o.ghost : M({ color: o.acc ?? 0x9fe8b8, roughness: 0.3, emissive: o.acc ?? 0x33c98a, emissiveIntensity: o.accGlow ?? 0.12 });
  const skin = o.ghost ? o.ghost : M({ color: 0xb08a72, roughness: 0.6 }), glove = o.ghost ? o.ghost : M({ color: 0x1b1c1d, roughness: 0.7 }), boot = o.ghost ? o.ghost : M({ color: 0x2a231c, roughness: 0.65 }), helm = o.ghost ? o.ghost : M({ color: o.helm ?? 0x2a9a69, roughness: 0.32, metalness: 0.05 }), dark = o.ghost ? o.ghost : M({ color: 0x202325, roughness: 0.6 });
  const pel = P.pel, ch = P.ch;
  // gövde: döndürme yüzeyi (kalça–bel–göğüs–omuz), üstünde yelek ve yansıtıcı şeritler
  { const A = V(pel), Nk = V(P.nk); const dv = Nk.clone().sub(A).normalize(); const L = Nk.distanceTo(A) + 0.09; const q = new THREE.Quaternion().setFromUnitVectors(Y, dv); const base = A.clone().addScaledVector(dv, -0.09);
    const prof = [[0, 0.125], [0.06, 0.15], [0.16, 0.152], [0.3, 0.14], [0.4, 0.137], [0.55, 0.152], [0.7, 0.165], [0.82, 0.163], [0.9, 0.145], [0.95, 0.11], [0.985, 0.075], [1, 0.055]];
    const lathe = (t0, t1, k, add2, mat, seg = 28) => { const pts = []; for (let i = 0; i <= 24; i++) { const t = t0 + (t1 - t0) * (i / 24); let j = 0; while (j < prof.length - 2 && prof[j + 1][0] < t) j++; const [ta, ra] = prof[j], [tb, rb] = prof[j + 1]; const r = ra + (rb - ra) * ((t - ta) / (tb - ta)); pts.push(new THREE.Vector2(r * k + add2, t * L)); }
      const m = new THREE.Mesh(new THREE.LatheGeometry(pts, seg), mat); m.position.copy(base); m.quaternion.copy(q); m.scale.set(1.13, 1, 0.74); m.castShadow = m.receiveShadow = true; b.add(m); return m; };
    lathe(0, 1, 1, 0, suit); lathe(0.38, 0.86, 1.06, 0.006, vest); for (const t of [0.5, 0.68]) lathe(t, t + 0.045, 1.075, 0.008, acc); lathe(0.15, 0.21, 1.04, 0.006, dark);
    for (const sx of [-0.085, 0.085]) { const pk = new THREE.Mesh(RB(0.08, 0.09, 0.04, 0.012), vest); pk.position.copy(base).add(new THREE.Vector3(sx, 0.56 * L, 0.125).applyQuaternion(q)); pk.quaternion.copy(q); pk.castShadow = true; b.add(pk); }
    if (o.role !== 'E') { const pack = new THREE.Mesh(RB(0.24, 0.26, 0.1, 0.03), vest); pack.position.copy(base).add(new THREE.Vector3(0, 0.62 * L, -0.15).applyQuaternion(q)); pack.quaternion.copy(q); pack.castShadow = true; b.add(pack); } }
  limb(b, [P.nk[0], P.nk[1] - 0.06, P.nk[2]], [P.nk[0], P.nk[1] + 0.05, P.nk[2]], 0.055, 0.05, skin, { noJoint: true });
  put(b, new THREE.SphereGeometry(0.104, 24, 18), skin, P.hd, [0, 0, 0], [0.9, 1.1, 1.0]);
  if (!o.ghost) { const eye = M({ color: 0x1a1412, roughness: 0.3 }); for (const sx of [-0.034, 0.034]) put(b, new THREE.SphereGeometry(0.012, 10, 8), eye, [P.hd[0] + sx, P.hd[1] + 0.012, P.hd[2] + 0.088], [0, 0, 0], null, { cast: false }); put(b, RB(0.022, 0.035, 0.03, 0.008), skin, [P.hd[0], P.hd[1] - 0.012, P.hd[2] + 0.098], [0, 0, 0], null, { cast: false }); for (const sx of [-1, 1]) put(b, new THREE.SphereGeometry(0.022, 10, 8), skin, [P.hd[0] + sx * 0.094, P.hd[1], P.hd[2]], [0, 0, 0], [0.5, 1, 1]); }
  { const hh = new THREE.Group(); hh.position.set(P.hd[0], P.hd[1] + 0.022, P.hd[2] - 0.008); const look = V(P.hd).sub(V(P.nk)).normalize(); hh.quaternion.setFromUnitVectors(Y, look); b.add(hh);
    put(hh, new THREE.SphereGeometry(0.126, 28, 16, 0, Math.PI * 2, 0, 1.45), helm, [0, 0, 0]); put(hh, new THREE.CylinderGeometry(0.133, 0.138, 0.016, 28), helm, [0, 0.014, 0.006]);
    put(hh, new THREE.CylinderGeometry(0.016, 0.019, 0.026, 14), dark, [0, 0.06, 0.112], [Math.PI / 2 - 0.45, 0, 0]); put(hh, new THREE.CircleGeometry(0.013, 14), o.ghost ? o.ghost : M({ color: 0x9aa0a4, emissive: 0xe8f2ff, emissiveIntensity: o.lamp ? 3 : 0.05 }), [0, 0.066, 0.124], [-0.45, 0, 0], null, { cast: false }); }
  // kollar
  for (let i = 0; i < 2; i++) { put(b, new THREE.SphereGeometry(0.054, 18, 14), suit, P.sh[i]); limb(b, P.sh[i], P.el[i], 0.055, 0.046, suit); limb(b, P.el[i], P.wr[i], 0.046, 0.036, suit);
    const wd = V(P.wr[i]).sub(V(P.el[i])).normalize(); const hp = V(P.wr[i]).addScaledVector(wd, 0.06); const hnd = put(b, RB(0.07, 0.1, 0.045, 0.02), glove, hp.toArray()); hnd.quaternion.setFromUnitVectors(Y, wd); }
  // bacaklar
  for (let i = 0; i < 2; i++) { limb(b, P.hip[i], P.kn[i], 0.082, 0.062, suit); limb(b, P.kn[i], P.an[i], 0.058, 0.045, suit);
    const kd = V(P.an[i]).sub(V(P.kn[i])).normalize(); const kp = V(P.kn[i]).add(new THREE.Vector3(0, 0, 0.055)); const pad = put(b, RB(0.085, 0.09, 0.04, 0.018), dark, kp.toArray()); pad.quaternion.setFromUnitVectors(Y, kd);
    const an = V(P.an[i]); const bt = put(b, RB(0.12, 0.11, 0.28, 0.035), boot, [an.x, Math.max(0.055, an.y - 0.035), an.z + 0.06]); if (an.y > 0.12) bt.rotation.x = 0.5; if (o.pose === 'kneel' && i === 1) { bt.rotation.x = -1.35; bt.position.set(an.x, 0.07, an.z - 0.02); } }
  // rol donanımı
  const gear = o.ghost ? o.ghost : M({ color: 0x55606a, roughness: 0.5, metalness: 0.4 });
  if (o.role === 'T') { const w = V(P.wr[1]); put(b, RB(0.36, 0.17, 0.15, 0.02), gear, [w.x + 0.02, w.y - 0.18, w.z], [0, 0, 0]); put(b, RB(0.2, 0.03, 0.03, 0.01), dark, [w.x + 0.02, w.y - 0.075, w.z]);
    for (const sx of [-0.15, 0.15]) put(b, RB(0.08, 0.12, 0.07, 0.015), vest, [sx, pel[1] - 0.06, pel[2] + 0.1]); }
  if (o.role === 'E') { const C = V(ch); put(b, RB(0.34, 0.44, 0.2, 0.04), gear, [C.x, C.y + 0.0, C.z - 0.24]); put(b, new THREE.CylinderGeometry(0.07, 0.07, 0.26, 20), dark, [C.x, C.y + 0.28, C.z - 0.24], [0, 0, Math.PI / 2]);
    for (let k = 0; k < 4; k++) put(b, new THREE.TorusGeometry(0.075, 0.008, 6, 20), acc, [C.x - 0.09 + k * 0.06, C.y + 0.28, C.z - 0.24], [0, Math.PI / 2, 0], null, { cast: false });
    put(b, new THREE.CylinderGeometry(0.006, 0.006, 0.45, 6), dark, [C.x + 0.12, C.y + 0.45, C.z - 0.3]);
    const w0 = V(P.wr[0]), w1 = V(P.wr[1]); const mid = w0.clone().add(w1).multiplyScalar(0.5); const em = new THREE.Group(); em.position.copy(mid); em.lookAt(mid.clone().add(new THREE.Vector3(0, 0.35, 1))); b.add(em);
    put(em, new THREE.CylinderGeometry(0.035, 0.04, 0.34, 16), gear, [0, 0, 0.08], [Math.PI / 2, 0, 0]); put(em, new THREE.CylinderGeometry(0.13, 0.05, 0.08, 24, 1, true), M({ color: 0x8a949c, metalness: 0.7, roughness: 0.35, side: THREE.DoubleSide }), [0, 0, 0.27], [-Math.PI / 2, 0, 0]);
    put(em, new THREE.CircleGeometry(0.045, 20), acc, [0, 0, 0.235], [0, 0, 0], null, { cast: false }); }
  if (o.role === 'A') { const w0 = V(P.wr[0]), w1 = V(P.wr[1]); const mid = w0.clone().add(w1).multiplyScalar(0.5); const tb = new THREE.Group(); tb.position.copy(mid).add(new THREE.Vector3(0, 0.03, 0.06)); tb.rotation.x = -0.9; b.add(tb);
    put(tb, RB(0.3, 0.21, 0.025, 0.012), dark, [0, 0, 0]); put(tb, new THREE.PlaneGeometry(0.26, 0.17), o.ghost ? o.ghost : M({ color: 0x0a1410, emissive: 0x39d391, emissiveIntensity: 0.9, roughness: 0.3 }), [0, 0, 0.0135], [0, 0, 0], null, { cast: false });
    const C = V(ch); put(b, RB(0.08, 0.16, 0.05, 0.015), dark, [C.x - 0.17, C.y + 0.08, C.z + 0.09]); put(b, new THREE.CylinderGeometry(0.005, 0.005, 0.3, 6), dark, [C.x - 0.17, C.y + 0.3, C.z + 0.09]); }
  if (o.ghost) g.traverse((m) => { if (m.isMesh) { m.castShadow = false; m.receiveShadow = false; m.renderOrder = 5; } });
  g.scale.setScalar(U); return g;
}
// ---------- köpek ----------
export function dog(o = {}) { const g = new THREE.Group(); const fur = M({ color: 0x9c7446, roughness: 0.85, bumpMap: fabric(), bumpScale: 0.4 }), furD = M({ color: 0x3a2c1e, roughness: 0.85 }), harness = M({ color: 0x2b2f31, roughness: 0.7 }), acc = M({ color: 0x33c98a, roughness: 0.35, emissive: 0x33c98a, emissiveIntensity: 0.25 });
  limb(g, [0, 0.52, -0.26], [0, 0.55, 0.22], 0.13, 0.15, fur, { sx: 0.85, sz: 1 }); // gövde
  limb(g, [0, 0.58, 0.24], [0, 0.72, 0.38], 0.085, 0.07, fur); // boyun
  put(g, new THREE.SphereGeometry(0.1, 22, 16), fur, [0, 0.76, 0.41], [0, 0, 0], [0.85, 0.85, 1]); limb(g, [0, 0.74, 0.47], [0, 0.71, 0.6], 0.05, 0.032, furD); put(g, new THREE.SphereGeometry(0.02, 10, 8), M({ color: 0x0c0c0c, roughness: 0.3 }), [0, 0.715, 0.615]);
  for (const sx of [-1, 1]) { const e = put(g, new THREE.ConeGeometry(0.04, 0.11, 10), furD, [sx * 0.055, 0.86, 0.38], [0.15, 0, sx * -0.25]); }
  for (const [sx, sz] of [[-1, 1], [1, 1], [-1, -1], [1, -1]]) { const top = [sx * 0.075, 0.48, sz > 0 ? 0.18 : -0.22], kn = [sx * 0.08, 0.26, sz > 0 ? 0.2 : -0.28], ft = [sx * 0.08, 0.04, sz > 0 ? 0.21 : -0.24]; limb(g, top, kn, 0.05, 0.035, fur); limb(g, kn, ft, 0.033, 0.028, furD); put(g, new THREE.SphereGeometry(0.035, 12, 8), furD, [ft[0], 0.03, ft[2] + 0.02], [0, 0, 0], [1, 0.6, 1.3]); }
  const tail = new THREE.CatmullRomCurve3([V([0, 0.55, -0.36]), V([0, 0.5, -0.5]), V([0, 0.38, -0.58])]); put(g, new THREE.TubeGeometry(tail, 12, 0.025, 8), fur, [0, 0, 0]);
  put(g, RB(0.3, 0.14, 0.34, 0.05), harness, [0, 0.62, -0.02]); put(g, new THREE.BoxGeometry(0.305, 0.03, 0.2), acc, [0, 0.64, -0.02]); put(g, RB(0.24, 0.06, 0.05, 0.02), harness, [0, 0.55, 0.22], [0.5, 0, 0]);
  g.scale.setScalar(U); return g; }

// ---------- makineler (S9 renkleri: gövde #5B5E62, yan #46494D, gölge #34373A, ayrıntı #9A1E14, göz kırmızı) ----------
// Sürüm 2: pişirilmiş boyalı metal (mmat.js): panel derzi, perçin, kenar aşınması, alt kir; sırtlı paletler, jantlı tekerler, hidrolik pistonlar.
const MC = (sleep) => MMAT(!!sleep);
// palet: sırtlı kuşak (yan yüzde döndürülmüş doku), dört yol tekeri (göbekli), çamurluk
function tracks(g, c, w, len, h = 0.2, y = 0.11) { const sideT = trackSide(len), topT = tread([1, Math.round(len * 6)]);
  for (const sx of [-1, 1]) { const b = new THREE.Mesh(RB(0.12, h, len, 0.07, 3), [sideT, sideT, topT, topT, c.rubber, c.rubber]); b.position.set(sx * w, y, 0); b.castShadow = b.receiveShadow = true; g.add(b);
    for (let i = 0; i < 4; i++) { const z = -len / 2 + 0.1 + i * ((len - 0.2) / 3); put(g, new THREE.CylinderGeometry(0.062, 0.062, 0.128, 20), c.shadow, [sx * (w + 0.003), y, z], [0, 0, Math.PI / 2]); put(g, new THREE.CylinderGeometry(0.036, 0.036, 0.132, 14), c.steel, [sx * (w + 0.004), y, z], [0, 0, Math.PI / 2]); put(g, new THREE.CylinderGeometry(0.012, 0.012, 0.136, 8), c.shadow, [sx * (w + 0.005), y, z], [0, 0, Math.PI / 2]); }
    put(g, RB(0.15, 0.025, len * 0.96, 0.008), c.sideP, [sx * w, y + h / 2 + 0.018, 0]); } }
const _ts = {}; function trackSide(len) { const k = Math.round(len * 10); if (_ts[k]) return _ts[k]; const m = tread([1, Math.round(len * 6)]).clone(); m.map = m.map.clone(); m.map.center.set(0.5, 0.5); m.map.rotation = Math.PI / 2; m.map.repeat.set(Math.round(len * 6), 1); m.map.needsUpdate = true; m.bumpMap = m.map; return (_ts[k] = m); }
const cylAx = (par, r, L, mat, p, ax = 'x', seg = 18) => put(par, new THREE.CylinderGeometry(r, r, L, seg), mat, p, ax === 'x' ? [0, 0, Math.PI / 2] : ax === 'z' ? [Math.PI / 2, 0, 0] : [0, 0, 0]);
// tekerlek: lastik + jant + göbek (x ekseninde)
function wheel(par, c, p, r = 0.09, w = 0.08) { cylAx(par, r, w, c.rubber, p, 'x', 24); cylAx(par, r * 0.96, w * 0.6, c.tread, p, 'x', 24); const sx = Math.sign(p[0]) || 1; cylAx(par, r * 0.6, w + 0.006, c.steel, p, 'x', 18); for (let i = 0; i < 5; i++) { const a = (i / 5) * Math.PI * 2; put(par, new THREE.CylinderGeometry(0.008, 0.008, w + 0.012, 6), c.shadow, [p[0], p[1] + Math.cos(a) * r * 0.38, p[2] + Math.sin(a) * r * 0.38], [0, 0, Math.PI / 2]); } cylAx(par, r * 0.2, w + 0.016, c.shadow, p, 'x', 12); }
// hidrolik piston (iki nokta arası: gövde + krom mil)
function piston(par, c, a, b, r = 0.018) { const A = V(a), B = V(b); const mid = A.clone().lerp(B, 0.55); limb(par, a, mid.toArray(), r * 1.3, r * 1.3, c.shadow, { noJoint: true }); limb(par, mid.toArray(), b, r * 0.7, r * 0.7, c.chrome, { noJoint: true }); }
export function drone(o = {}) { const g = new THREE.Group(); const c = MC(); const h = new THREE.Group(); h.position.y = o.hover ?? 1.62; h.scale.setScalar(o.size ?? 1.55); g.add(h);
  put(h, RB(0.34, 0.13, 0.44, 0.045, 3), c.body, [0, 0, 0]); put(h, RB(0.22, 0.06, 0.28, 0.025, 3), c.side, [0, 0.085, -0.02]); put(h, RB(0.36, 0.02, 0.07, 0.008), c.detail, [0, 0.03, 0.15]); put(h, RB(0.12, 0.012, 0.18, 0.005), c.vent, [0, 0.116, -0.04]);
  for (const [sx, sz] of [[1, 1], [1, -1], [-1, 1], [-1, -1]]) { const hub = [sx * 0.33, 0.02, sz * 0.33]; boxAlong(h, [sx * 0.1, 0.0, sz * 0.1], hub, 0.045, 0.035, c.shadow, 0, 0.01); put(h, RB(0.05, 0.012, 0.045, 0.004), c.detail, [sx * 0.2, 0.026, sz * 0.2], [0, Math.atan2(sx, sz), 0]);
    put(h, new THREE.CylinderGeometry(0.042, 0.048, 0.07, 18), c.sideP, [hub[0], 0.04, hub[2]]); put(h, new THREE.CylinderGeometry(0.03, 0.03, 0.012, 14), c.steel, [hub[0], 0.081, hub[2]]);
    put(h, new THREE.TorusGeometry(0.205, 0.012, 6, 44), c.shadow, [hub[0], 0.07, hub[2]], [Math.PI / 2, 0, 0]); for (const a of [0.6, 0.6 + Math.PI]) boxAlong(h, [hub[0], 0.068, hub[2]], [hub[0] + Math.cos(a) * 0.2, 0.068, hub[2] + Math.sin(a) * 0.2], 0.012, 0.008, c.shadow, 0, 0.003);
    put(h, new THREE.CylinderGeometry(0.19, 0.19, 0.004, 40), M({ color: 0x9aa3ab, transparent: true, opacity: 0.2, roughness: 0.4, depthWrite: false }), [hub[0], 0.085, hub[2]], [0, 0, 0], null, { cast: false });
    for (const a of [0.3, 0.3 + Math.PI]) put(h, RB(0.36, 0.006, 0.03, 0.003), c.rubber, [hub[0], 0.084, hub[2]], [0, a + sx * sz, 0]); }
  for (const sx of [-1, 1]) { for (const sz of [-1, 1]) limb(h, [sx * 0.09, -0.05, sz * 0.12], [sx * 0.12, -0.19, sz * 0.13], 0.011, 0.011, c.shadow, { noJoint: true }); limb(h, [sx * 0.12, -0.195, 0.19], [sx * 0.12, -0.195, -0.19], 0.014, 0.014, c.steel, { noJoint: true }); }
  put(h, new THREE.SphereGeometry(0.078, 24, 18), c.shadow, [0, -0.1, 0.13]); put(h, new THREE.CylinderGeometry(0.034, 0.034, 0.03, 20), c.glass, [0, -0.1, 0.2], [Math.PI / 2, 0, 0]); put(h, new THREE.TorusGeometry(0.034, 0.006, 8, 20), c.steel, [0, -0.1, 0.214]); put(h, new THREE.SphereGeometry(0.022, 16, 12), c.eye, [0, -0.1, 0.207], [0, 0, 0], null, { cast: false, tag: 'eye' });
  put(h, new THREE.CylinderGeometry(0.016, 0.016, 0.2, 10), c.shadow, [0.08, -0.13, 0.21], [Math.PI / 2, 0, 0]); put(h, new THREE.CylinderGeometry(0.022, 0.022, 0.05, 10), c.detail, [0.08, -0.13, 0.12], [Math.PI / 2, 0, 0]); put(h, new THREE.CylinderGeometry(0.02, 0.016, 0.03, 10), c.steel, [0.08, -0.13, 0.32], [Math.PI / 2, 0, 0]);
  g.userData.eye = [0, h.position.y - 0.1 * h.scale.y, 0.21 * h.scale.z]; g.scale.setScalar(U); return g; }
export function locker(o = {}) { const g = new THREE.Group(); const c = MC(); tracks(g, c, 0.3, 0.74);
  put(g, RB(0.48, 0.18, 0.64, 0.04), c.body, [0, 0.21, 0]); put(g, RB(0.5, 0.02, 0.66, 0.01), c.shadow, [0, 0.125, 0]); put(g, RB(0.34, 0.17, 0.36, 0.04), c.side, [0, 0.38, -0.08]); put(g, RB(0.2, 0.08, 0.01, 0.01), c.glass, [0, 0.4, 0.102]);
  put(g, RB(0.5, 0.03, 0.06, 0.01), c.detail, [0, 0.3, 0.3]); put(g, RB(0.3, 0.06, 0.12, 0.015), c.shadow, [0, 0.33, -0.3]); put(g, RB(0.32, 0.012, 0.1, 0.005), c.vent, [0, 0.364, -0.3]);
  const arm = new THREE.Group(); arm.position.set(0, 0.47, 0.02); g.add(arm); put(arm, new THREE.CylinderGeometry(0.08, 0.09, 0.06, 24), c.shadow, [0, 0, 0]); put(arm, new THREE.CylinderGeometry(0.06, 0.06, 0.02, 20), c.steel, [0, 0.035, 0]);
  boxAlong(arm, [0, 0.03, 0], [0, 0.26, 0.18], 0.075, 0.075, c.body, 0.06); boxAlong(arm, [0, 0.26, 0.18], [0, 0.16, 0.48], 0.065, 0.065, c.bodyP, 0.05); piston(arm, c, [0, 0.05, 0.08], [0, 0.22, 0.26], 0.016); piston(arm, c, [0, 0.29, 0.24], [0, 0.2, 0.42], 0.013);
  put(arm, new THREE.SphereGeometry(0.048, 16, 12), c.shadow, [0, 0.26, 0.18]); put(arm, RB(0.13, 0.085, 0.085, 0.02), c.side, [0, 0.15, 0.52]);
  for (const sx of [-1, 1]) { put(arm, RB(0.026, 0.13, 0.032, 0.008), c.shadow, [sx * 0.05, 0.09, 0.57], [0.3, 0, 0]); put(arm, RB(0.03, 0.03, 0.04, 0.008), c.detail, [sx * 0.05, 0.03, 0.6], [0.3, 0, 0]); }
  put(arm, RB(0.06, 0.07, 0.05, 0.01), c.detail, [0, 0.14, 0.6]);
  put(g, RB(0.16, 0.08, 0.1, 0.02), c.shadow, [0, 0.5, -0.2]); put(g, RB(0.11, 0.022, 0.012, 0.004), c.eye, [0, 0.505, -0.144], [0, 0, 0], null, { cast: false, tag: 'eye' }); put(g, new THREE.CylinderGeometry(0.005, 0.005, 0.32, 6), c.steel, [-0.14, 0.62, -0.22]); put(g, new THREE.SphereGeometry(0.012, 8, 6), c.eye, [-0.14, 0.785, -0.22], [0, 0, 0], null, { cast: false });
  g.userData.eye = [0, 0.5, -0.14]; g.scale.setScalar(U); return g; }
export function maint(o = {}) { const g = new THREE.Group(); const c = MC();
  put(g, RB(0.5, 0.14, 0.56, 0.04), c.shadow, [0, 0.15, 0]); for (const [sx, sz] of [[-1, 1], [1, 1], [-1, -1], [1, -1]]) { wheel(g, c, [sx * 0.25, 0.09, sz * 0.19]); put(g, RB(0.1, 0.022, 0.2, 0.008), c.sideP, [sx * 0.25, 0.196, sz * 0.19]); }
  put(g, RB(0.44, 0.56, 0.4, 0.05, 3), c.body, [0, 0.52, -0.02]); put(g, new THREE.PlaneGeometry(0.26, 0.15), c.vent, [0, 0.42, 0.181]); put(g, RB(0.3, 0.025, 0.02, 0.006), c.shadow, [0, 0.62, 0.18]);
  put(g, RB(0.012, 0.22, 0.22, 0.004), c.sideP, [-0.222, 0.5, -0.02]); put(g, RB(0.012, 0.02, 0.09, 0.004), c.chrome, [-0.23, 0.5, 0.0]);
  put(g, RB(0.452, 0.034, 0.412, 0.01), c.detail, [0, 0.795, -0.02]); put(g, RB(0.3, 0.3, 0.1, 0.03), c.shadow, [0, 0.55, -0.27]); for (const s of [-1, 1]) limb(g, [s * 0.08, 0.72, -0.27], [s * 0.1, 0.76, -0.2], 0.014, 0.014, c.rubber, { noJoint: true });
  put(g, new THREE.CylinderGeometry(0.06, 0.07, 0.05, 20), c.shadow, [0, 0.83, 0]); put(g, RB(0.3, 0.16, 0.25, 0.05, 3), c.side, [0, 0.92, 0.0]); put(g, RB(0.25, 0.055, 0.02, 0.01), c.glass, [0, 0.925, 0.124]); put(g, RB(0.2, 0.024, 0.008, 0.005), c.eye, [0, 0.925, 0.135], [0, 0, 0], null, { cast: false, tag: 'eye' });
  for (const s of [-1, 1]) cylAx(g, 0.035, 0.03, c.shadow, [s * 0.16, 0.93, 0.0], 'x', 16);
  put(g, new THREE.CylinderGeometry(0.018, 0.022, 0.03, 10), c.shadow, [0.09, 1.015, -0.06]); put(g, new THREE.CylinderGeometry(0.008, 0.008, 0.32, 8), c.steel, [0.09, 1.18, -0.06]); put(g, new THREE.SphereGeometry(0.022, 12, 10), c.eye, [0.09, 1.35, -0.06], [0, 0, 0], null, { cast: false, tag: 'eye' });
  const sh = [0.25, 0.66, 0.05], el = [0.3, 0.52, 0.3], wr = [0.24, 0.66, 0.5]; put(g, new THREE.SphereGeometry(0.066, 16, 12), c.shadow, sh); boxAlong(g, sh, el, 0.075, 0.075, c.side, 0.05); piston(g, c, [0.3, 0.7, 0.06], [0.33, 0.56, 0.24], 0.014);
  put(g, new THREE.SphereGeometry(0.05, 14, 10), c.shadow, el); boxAlong(g, el, wr, 0.06, 0.06, c.side, 0.04); put(g, new THREE.CylinderGeometry(0.03, 0.03, 0.04, 12), c.steel, wr);
  const tool = new THREE.Group(); tool.position.set(...wr); tool.rotation.set(-0.9, 0.2, 0); g.add(tool); put(tool, RB(0.03, 0.12, 0.022, 0.008), c.detail, [0, 0.07, 0]); put(tool, new THREE.TorusGeometry(0.045, 0.017, 8, 18, Math.PI * 1.35), c.detail, [0, 0.16, 0], [0, 0, -Math.PI * 0.18]);
  g.userData.eye = [0, 0.925 * 1.15, 0.135 * 1.15]; g.scale.setScalar(U * 1.15); return g; }
export function mortar(o = {}) { const g = new THREE.Group(); const c = MC(true); tracks(g, c, 0.34, 0.78, 0.18, 0.1);
  put(g, RB(0.56, 0.14, 0.66, 0.04), c.body, [0, 0.21, 0]); put(g, RB(0.58, 0.02, 0.68, 0.008), c.shadow, [0, 0.135, 0]); put(g, new THREE.CylinderGeometry(0.21, 0.23, 0.08, 28), c.shadow, [0, 0.32, -0.04]); put(g, new THREE.CylinderGeometry(0.17, 0.17, 0.012, 28), c.steel, [0, 0.365, -0.04]);
  put(g, RB(0.18, 0.1, 0.14, 0.02), c.side, [-0.17, 0.33, -0.22]); for (const s of [-1, 1]) put(g, RB(0.012, 0.02, 0.07, 0.004), c.steel, [-0.17 + s * 0.095, 0.34, -0.22]);
  const tb = new THREE.Group(); tb.position.set(0, 0.38, -0.04); tb.rotation.x = -1.05; g.add(tb); put(tb, new THREE.CylinderGeometry(0.075, 0.085, 0.72, 24), c.side, [0, 0.33, 0]); for (const y of [0.2, 0.42]) put(tb, new THREE.CylinderGeometry(0.09, 0.09, 0.03, 24), c.shadow, [0, y, 0]);
  put(tb, new THREE.CylinderGeometry(0.095, 0.095, 0.06, 24), c.detail, [0, 0.66, 0]); put(tb, new THREE.CylinderGeometry(0.06, 0.06, 0.02, 20), M({ color: 0x0b0b0b, roughness: 0.9 }), [0, 0.695, 0]); put(tb, new THREE.CylinderGeometry(0.11, 0.11, 0.1, 24), c.shadow, [0, 0.02, 0]);
  for (const s of [-1, 1]) piston(tb, c, [s * 0.07, 0.06, -0.06], [s * 0.07, 0.36, -0.08], 0.016);
  put(g, RB(0.15, 0.08, 0.09, 0.02), c.shadow, [0.17, 0.34, 0.24]); put(g, RB(0.11, 0.035, 0.012, 0.006), c.glass, [0.17, 0.345, 0.287]); put(g, RB(0.09, 0.02, 0.01, 0.004), c.eye, [0.17, 0.345, 0.293], [0, 0, 0], null, { cast: false, tag: 'eye' });
  g.userData.eye = [0.17, 0.35, 0.29]; g.scale.setScalar(U); return g; }
export const MACH = { drone, locker, maint, mortar };
export const faceTo = (dx, dz) => Math.atan2(dx, dz);

// ---------- dekor ----------
// IBC tank (1×1 kare engeli)
export function ibc(o = {}) { const g = new THREE.Group(); const tank = M({ color: 0xe9e6db, roughness: 0.42, metalness: 0 }), cage = M({ color: 0xa4a9a8, metalness: 0.75, roughness: 0.38 }), pal = M({ color: 0x232527, roughness: 0.7 });
  put(g, RB(0.95, 0.13, 0.95, 0.02), pal, [0, 0.065, 0]); for (const sx of [-1, 0, 1]) for (const sz of [-1, 1]) put(g, RB(0.1, 0.06, 0.1, 0.01), pal, [sx * 0.4, 0.03, sz * 0.4]);
  put(g, RB(0.88, 0.86, 0.88, 0.07, 3), tank, [0, 0.58, 0]);
  { const lv = o.level ?? 0.55; put(g, new THREE.BoxGeometry(0.883, 0.86 * lv, 0.883), M({ color: 0xbfb9a4, roughness: 0.5, transparent: true, opacity: 0.35, depthWrite: false }), [0, 0.15 + 0.43 * lv, 0], [0, 0, 0], null, { cast: false }); }
  put(g, new THREE.CylinderGeometry(0.08, 0.08, 0.04, 24), pal, [0, 1.03, 0]);
  const r = 0.012; for (const sx of [-1, 1]) for (const sz of [-1, 1]) put(g, new THREE.CylinderGeometry(r, r, 0.92, 8), cage, [sx * 0.455, 0.58, sz * 0.455]);
  for (const yy of [0.2, 0.5, 0.8, 1.02]) for (const [axis, s] of [['x', -1], ['x', 1], ['z', -1], ['z', 1]]) { const m = put(g, new THREE.CylinderGeometry(r, r, 0.92, 8), cage, axis === 'x' ? [0, yy, s * 0.455] : [s * 0.455, yy, 0], axis === 'x' ? [0, 0, Math.PI / 2] : [Math.PI / 2, 0, 0]); }
  for (const t of [-0.3, -0.1, 0.1, 0.3]) for (const [axis, s] of [['x', -1], ['x', 1], ['z', -1], ['z', 1]]) put(g, new THREE.CylinderGeometry(r * 0.8, r * 0.8, 0.86, 6), cage, axis === 'x' ? [t, 0.6, s * 0.455] : [s * 0.455, 0.6, t]);
  put(g, new THREE.CylinderGeometry(0.035, 0.035, 0.08, 14), pal, [0, 0.22, 0.47], [Math.PI / 2, 0, 0]);
  { const c = cnv(256, 160), x = c.getContext('2d'); x.fillStyle = '#f2efe6'; x.fillRect(0, 0, 256, 160); x.fillStyle = '#1e5e9a'; x.fillRect(0, 0, 256, 34); x.fillStyle = '#fff'; x.font = '700 24px "Libre Franklin"'; x.fillText(o.label || 'NaOCl 12%', 12, 25); x.fillStyle = '#222'; x.font = '600 18px "Libre Franklin"'; x.fillText('UN 1791 · 1000 L', 12, 64); x.fillText('HEADWATER', 12, 92);
    x.fillStyle = '#e2b021'; x.beginPath(); x.moveTo(200, 60); x.lineTo(240, 100); x.lineTo(200, 140); x.lineTo(160, 100); x.closePath(); x.fill(); put(g, new THREE.PlaneGeometry(0.28, 0.175), M({ map: tex(c), roughness: 0.6 }), [0.1, 0.72, 0.441], [0, 0, 0], null, { cast: false }); }
  g.scale.setScalar(o.s ?? 1); return g; }
// sandık yığını (palet + sandıklar)
let _wood = null; function woodTex() { if (_wood) return _wood; const S = 512, c = cnv(S, S), x = c.getContext('2d'); const n = vnoise(5); const im = x.createImageData(S, S), d = im.data;
  for (let j = 0; j < S; j++) for (let i = 0; i < S; i++) { const k = (j * S + i) * 4; const pl = Math.floor(j / 102); const gr = fbm(n, i / 90 + pl * 7, j / 7, 3); const v = 0.78 + 0.22 * gr; const gap = j % 102 < 4 ? 0.45 : 1; d[k] = 176 * v * gap; d[k + 1] = 138 * v * gap; d[k + 2] = 92 * v * gap; d[k + 3] = 255; }
  x.putImageData(im, 0, 0); x.fillStyle = 'rgba(30,24,18,0.75)'; for (let pl = 0; pl < 5; pl++) for (const xx of [24, S - 24]) { x.beginPath(); x.arc(xx, pl * 102 + 51, 5, 0, 7); x.fill(); }
  x.fillStyle = 'rgba(25,22,18,0.8)'; x.font = '700 54px "Big Shoulders Stencil Display"'; x.textAlign = 'center'; x.fillText('KYGA · YEDEK', S / 2, 300); _wood = tex(c); return _wood; }
export function crates(o = {}) { const g = new THREE.Group(); const wood = M({ map: woodTex(), roughness: 0.8 }), pal = M({ color: 0x7a6248, roughness: 0.85 }), strap = M({ color: 0x1d1f20, roughness: 0.5 });
  put(g, RB(0.96, 0.12, 0.96, 0.01), pal, [0, 0.06, 0]);
  const stack = o.stack || [[0, 0.12, 0, 0.9, 0.5, 0.9, 0], [-0.02, 0.62, 0.02, 0.82, 0.42, 0.86, 0.04]];
  for (const [x0, y0, z0, w, h, d, ry] of stack) { put(g, RB(w, h, d, 0.012), wood, [x0, y0 + h / 2, z0], [0, ry, 0]); for (const sx of [-0.25, 0.25]) put(g, new THREE.BoxGeometry(0.035, h + 0.004, d + 0.004), strap, [x0 + sx * w, y0 + h / 2, z0], [0, ry, 0]); }
  return g; }
