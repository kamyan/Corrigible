// Gerçekçi işleme için yordamsal doku araçları: değer gürültüsü, fbm, yükseklikten normal,
// beton duvar/zemin, boyalı metal paneli, son işlem (ton, gren, vinyet).
import * as THREE from 'three';

export function rng(seed = 1) { let s = (seed * 2654435761) >>> 0 || 1; return () => { s ^= s << 13; s >>>= 0; s ^= s >>> 17; s ^= s << 5; s >>>= 0; return s / 4294967296; }; }
export function vnoise(seed = 1) {
  const r = rng(seed); const p = [...Array(256).keys()]; for (let i = 255; i > 0; i--) { const j = Math.floor(r() * (i + 1)); [p[i], p[j]] = [p[j], p[i]]; }
  const P = new Uint16Array(512); for (let i = 0; i < 512; i++) P[i] = p[i & 255]; const V = new Float32Array(256); for (let i = 0; i < 256; i++) V[i] = r();
  return (x, y) => { const xi = Math.floor(x), yi = Math.floor(y); const xf = x - xi, yf = y - yi; const X = xi & 255, Y = yi & 255; const u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf);
    const a = V[P[P[X] + Y]], b = V[P[P[X + 1] + Y]], c = V[P[P[X] + Y + 1]], d = V[P[P[X + 1] + Y + 1]]; return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v; };
}
export function fbm(n, x, y, oct = 5, lac = 2.03, g = 0.5) { let s = 0, a = 1, f = 1, nm = 0; for (let i = 0; i < oct; i++) { s += a * n(x * f + i * 17.3, y * f - i * 9.1); nm += a; a *= g; f *= lac; } return s / nm; }
export const clamp = (v, a = 0, b = 1) => (v < a ? a : v > b ? b : v);
export const sstep = (a, b, v) => { const t = clamp((v - a) / (b - a)); return t * t * (3 - 2 * t); };
export function cnv(w, h) { const c = document.createElement('canvas'); c.width = w; c.height = h; return c; }
export function tex(c, { srgb = true, repeat = false, aniso = 8 } = {}) { const t = new THREE.CanvasTexture(c); if (srgb) t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = aniso; if (repeat) { t.wrapS = t.wrapT = THREE.RepeatWrapping; } t.needsUpdate = true; return t; }
export const hex = (h) => { const n = parseInt(h.replace('#', ''), 16); return [(n >> 16) & 255, (n >> 8) & 255, n & 255]; };

// yükseklik (Float32, 0..1) → normal haritası tuvali (OpenGL, +Y yukarı)
export function normalCanvas(hgt, w, h, strength = 2) {
  const c = cnv(w, h); const x = c.getContext('2d'); const im = x.createImageData(w, h); const d = im.data;
  for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) {
    const L = hgt[j * w + Math.max(i - 1, 0)], R = hgt[j * w + Math.min(i + 1, w - 1)], U = hgt[Math.max(j - 1, 0) * w + i], D = hgt[Math.min(j + 1, h - 1) * w + i];
    let nx = (L - R) * strength, ny = (D - U) * strength, nz = 1; const l = Math.hypot(nx, ny, nz); nx /= l; ny /= l; nz /= l;
    const k = (j * w + i) * 4; d[k] = (nx * 0.5 + 0.5) * 255; d[k + 1] = (ny * 0.5 + 0.5) * 255; d[k + 2] = (nz * 0.5 + 0.5) * 255; d[k + 3] = 255; }
  x.putImageData(im, 0, 0); return c;
}
// tuval maskesi (alfa) → Float32 0..1
export function maskOf(c) { const d = c.getContext('2d').getImageData(0, 0, c.width, c.height).data; const m = new Float32Array(c.width * c.height); for (let i = 0; i < m.length; i++) m[i] = d[i * 4 + 3] / 255; return m; }

// Beton yüzey: kalıp paneli derzleri, bağlantı delikleri, gözenek, leke, kir akıntısı.
// o: { w, h (px), ppm (px/m), x0, yTop (m), seed, base:'#hex', panel:[pw,ph]|null, ties, joints:[{x|y, w}], paint(ctx) (alfa maskesi + renk), dirt(ctx) (siyah alfa: koyulaşma), floor }
export function concrete(o) {
  const { w, h, ppm } = o; const base = hex(o.base || '#7a7872'); const n1 = vnoise(o.seed || 3), n2 = vnoise((o.seed || 3) + 101), n3 = vnoise((o.seed || 3) + 202), n4 = vnoise((o.seed || 3) + 303), n5 = vnoise((o.seed || 3) + 404);
  const paintC = cnv(w, h), pc = paintC.getContext('2d'); if (o.paint) o.paint(pc, (mx) => (mx - o.x0) * ppm, (my) => (o.yTop - my) * ppm);
  const dirtC = cnv(w, h), dc = dirtC.getContext('2d'); if (o.dirt) o.dirt(dc, (mx) => (mx - o.x0) * ppm, (my) => (o.yTop - my) * ppm);
  const pd = pc.getImageData(0, 0, w, h).data, dd = dc.getImageData(0, 0, w, h).data;
  const hgt = new Float32Array(w * h); const col = cnv(w, h), cx = col.getContext('2d'); const ci = cx.createImageData(w, h), cd = ci.data;
  const orm = cnv(w, h), ox = orm.getContext('2d'); const oi = ox.createImageData(w, h), od = oi.data;
  const pw = o.panel ? o.panel[0] : 0, ph = o.panel ? o.panel[1] : 0;
  for (let j = 0; j < h; j++) { const my = o.yTop - j / ppm;
    for (let i = 0; i < w; i++) { const mx = o.x0 + i / ppm; const k = j * w + i;
      const lv = fbm(n1, mx * 0.55, my * 0.55, 4), mv = fbm(n2, mx * 4.2, my * 4.2, 4), fine = n3(mx * 160, my * 160), fine2 = n5(mx * 60, my * 60);
      const pn = n4(mx * 120, my * 120), pn2 = n4(mx * 38 + 50, my * 38 - 40); const pore = (pn < (o.pore ?? 0.04) ? ((o.pore ?? 0.04) - pn) / (o.pore ?? 0.04) : 0) + (pn2 < (o.pore2 ?? 0.02) ? ((o.pore2 ?? 0.02) - pn2) / (o.pore2 ?? 0.02) * 0.8 : 0);
      let hv = 0.55 + 0.22 * (mv - 0.5) + 0.06 * (fine - 0.5) + 0.05 * (fine2 - 0.5) - 0.55 * pore; let shade = 0.80 + 0.34 * (lv - 0.5) * 2 * 0.5 + 0.10 * (mv - 0.5) + 0.06 * (fine - 0.5) - 0.42 * pore;
      let rough = 0.86 + 0.08 * (fine2 - 0.5) + 0.1 * pore;
      // kir akıntısı (dikey) ve alt koyulaşma
      const streak = fbm(n5, mx * 9, my * 0.35, 3); shade *= 1 - 0.12 * sstep(0.55, 0.85, streak);
      if (o.floor) { shade *= 1 - 0.05 * sstep(0.4, 0.9, fbm(n2, mx * 1.3, my * 1.3, 3)); }
      // kalıp paneli derzi + bağlantı delikleri
      if (pw) { const fx = ((mx - (o.panelOff ? o.panelOff[0] : 0)) / pw), fy = ((my - (o.panelOff ? o.panelOff[1] : 0)) / ph); const dx = Math.abs(fx - Math.round(fx)) * pw, dy = Math.abs(fy - Math.round(fy)) * ph;
        const sw = 0.0035; const seam = Math.min(dx, dy); if (seam < sw) { const t = 1 - seam / sw; hv -= 0.22 * t; shade *= 1 - 0.22 * t; } else if (seam < sw * 2.6) { const t = 1 - (seam - sw) / (sw * 1.6); hv += 0.05 * t; shade *= 1 + 0.04 * t; }
        if (o.ties === true) { const tx = ((mx - (o.panelOff ? o.panelOff[0] : 0)) / (pw / 2)), ty = ((my - (o.panelOff ? o.panelOff[1] : 0) - ph / 2) / ph); const ex = (tx - Math.round(tx)) * (pw / 2), ey = (ty - Math.round(ty)) * ph; const r = Math.hypot(ex, ey);
          if (r < 0.0105) { const t = 1 - r / 0.0105; hv -= 0.55 * sstep(0, 0.5, t); shade *= 0.5 + 0.5 * (1 - sstep(0.15, 0.7, t)); rough = 0.95; } else if (r < 0.02) { const t = 1 - (r - 0.0105) / 0.0095; shade *= 1 + 0.06 * t; hv += 0.03 * t; } } }
      if (Array.isArray(o.ties)) for (const [tx, ty] of o.ties) { const r = Math.hypot(mx - tx, my - ty); if (r < 0.0105) { const t = 1 - r / 0.0105; hv -= 0.55 * sstep(0, 0.5, t); shade *= 0.5 + 0.5 * (1 - sstep(0.15, 0.7, t)); rough = 0.95; } else if (r < 0.021) { const t = 1 - (r - 0.0105) / 0.0105; shade *= 1 + 0.07 * t; hv += 0.03 * t; } }
      if (o.joints) for (const jn of o.joints) { const dist = jn.x !== undefined ? Math.abs(mx - jn.x) : Math.abs(my - jn.y); if (dist < jn.w) { const t = 1 - dist / jn.w; hv -= 0.5 * sstep(0, 0.6, t); shade *= 1 - 0.55 * sstep(0, 0.8, t); rough = 0.95; } else if (dist < jn.w * 2.2) { shade *= 1 - 0.08 * (1 - (dist - jn.w) / (jn.w * 1.2)); } }
      // koyulaşma (AO / kir)
      const da = dd[k * 4 + 3] / 255; shade *= 1 - 0.75 * da;
      let r = base[0] * shade, g = base[1] * shade, b = base[2] * shade;
      // boya (stencil vb.): renk + aşınma
      const pa = pd[k * 4 + 3] / 255; if (pa > 0) { const wear = (sstep(0.5, 0.72, fbm(n3, mx * 30, my * 30, 3)) * 0.7 + pore * 1.1) * (o.paintWear ? o.paintWear(mx, my) : 1); const a = clamp(pa * (1 - wear)) * (o.paintAlpha ?? 0.92);
        r = r + (pd[k * 4] - r) * a; g = g + (pd[k * 4 + 1] - g) * a; b = b + (pd[k * 4 + 2] - b) * a; rough = rough + (0.62 - rough) * a; hv += 0.02 * a; }
      cd[k * 4] = clamp(r, 0, 255); cd[k * 4 + 1] = clamp(g, 0, 255); cd[k * 4 + 2] = clamp(b, 0, 255); cd[k * 4 + 3] = 255;
      od[k * 4] = 255; od[k * 4 + 1] = clamp(rough) * 255; od[k * 4 + 2] = 0; od[k * 4 + 3] = 255; hgt[k] = hv; } }
  cx.putImageData(ci, 0, 0); ox.putImageData(oi, 0, 0);
  return { map: tex(col), roughnessMap: tex(orm, { srgb: false }), normalMap: tex(normalCanvas(hgt, w, h, o.nStrength ?? 3.2), { srgb: false }), colorCanvas: col };
}

// Boyalı metal ön panel: taban renk + benek + kenar aşınması + çizik + alt kir. draw(ctx, w, h) ayrıntıları üstüne çizer.
// Dönüş: map, roughnessMap (G), metalnessMap (B), normalMap (hafif).
export function paintedPanel({ w, h, color, seed = 5, wear = 1, grime = 1, rough = 0.5, metal = 0.35, draw = null, drawRM = null, edge = 0.018, chip = null }) {
  const n1 = vnoise(seed), n2 = vnoise(seed + 7), n3 = vnoise(seed + 13); const base = hex(color); const chipC = chip ? hex(chip) : null;
  const c = cnv(w, h), x = c.getContext('2d'); const im = x.createImageData(w, h), d = im.data; const o = cnv(w, h), ox = o.getContext('2d'); const oi = ox.createImageData(w, h), od = oi.data; const hgt = new Float32Array(w * h);
  const S = Math.max(w, h); const ew = edge * S;
  for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) { const k = j * w + i; const u = i / S, v = j / S;
    const mott = fbm(n1, u * 6, v * 6, 4), fine = n2(u * 220, v * 220); const eDist = Math.min(i, j, w - 1 - i, h - 1 - j);
    let shade = 0.94 + 0.10 * (mott - 0.5) + 0.03 * (fine - 0.5); let r0 = rough + 0.12 * (mott - 0.5), m0 = metal; let hv = 0.5 + 0.02 * (fine - 0.5);
    // kenar aşınması: boya kalkar, metal görünür
    const chipN = fbm(n3, u * 40, v * 40, 4); const edgeF = 1 - sstep(0, ew * 2.4, eDist); const chip = wear * sstep(0.52 - 0.3 * edgeF, 0.6 - 0.3 * edgeF, chipN) * (edgeF > 0.02 ? 1 : 0.15 * sstep(0.7, 0.8, chipN));
    // alt kir
    const gr = grime * sstep(0.55, 1, j / h) * 0.18 * fbm(n1, u * 12, v * 3, 3) + grime * 0.06 * sstep(0.62, 0.8, fbm(n2, u * 5, v * 18, 3));
    let rr = base[0] * shade, gg = base[1] * shade, bb = base[2] * shade; rr *= 1 - gr; gg *= 1 - gr; bb *= 1 - gr;
    if (chip > 0) { if (chipC) { rr += (chipC[0] - rr) * chip; gg += (chipC[1] - gg) * chip; bb += (chipC[2] - bb) * chip; r0 += (0.6 - r0) * chip; } else { const mt = 150 + 40 * fine; rr += (mt - rr) * chip; gg += (mt - gg) * chip; bb += (mt * 0.97 - bb) * chip; r0 += (0.35 - r0) * chip; m0 += (0.9 - m0) * chip; } hv -= 0.12 * chip; }
    d[k * 4] = clamp(rr, 0, 255); d[k * 4 + 1] = clamp(gg, 0, 255); d[k * 4 + 2] = clamp(bb, 0, 255); d[k * 4 + 3] = 255; od[k * 4] = 255; od[k * 4 + 1] = clamp(r0) * 255; od[k * 4 + 2] = clamp(m0) * 255; od[k * 4 + 3] = 255; hgt[k] = hv; }
  x.putImageData(im, 0, 0); ox.putImageData(oi, 0, 0);
  // çizikler
  { const r = rng(seed + 99); x.save(); for (let i = 0; i < 26 * wear; i++) { const x0 = r() * w, y0 = r() * h, an = (r() - 0.5) * 1.2 + (r() < 0.5 ? 0 : Math.PI / 2), L = (0.02 + r() * 0.08) * S; x.strokeStyle = `rgba(210,210,200,${0.10 + r() * 0.18})`; x.lineWidth = 0.6 + r() * 0.9; x.beginPath(); x.moveTo(x0, y0); x.lineTo(x0 + Math.cos(an) * L, y0 + Math.sin(an) * L); x.stroke(); } x.restore(); }
  if (draw) draw(x, w, h); if (drawRM) drawRM(ox, w, h);
  return { map: tex(c), roughnessMap: tex(o, { srgb: false }), metalnessMap: tex(o, { srgb: false }), normalMap: tex(normalCanvas(hgt, w, h, 1.2), { srgb: false }), canvas: c };
}

// Son işlem (2B): ince gren + vinyet + hafif renk eğrisi
export function finish(src, W, H, { vig = 0.42, grain = 0.05, seed = 9, warm = 0 } = {}) {
  const out = cnv(W, H), x = out.getContext('2d'); x.imageSmoothingEnabled = true; x.imageSmoothingQuality = 'high'; x.drawImage(src, 0, 0, W, H);
  if (vig > 0) { const g = x.createRadialGradient(W / 2, H * 0.48, H * 0.32, W / 2, H * 0.5, H * 1.02); g.addColorStop(0, 'rgba(0,0,0,0)'); g.addColorStop(1, `rgba(0,0,0,${vig})`); x.fillStyle = g; x.fillRect(0, 0, W, H); }
  if (warm) { x.save(); x.globalCompositeOperation = 'soft-light'; x.fillStyle = warm > 0 ? `rgba(255,190,120,${warm})` : `rgba(120,170,255,${-warm})`; x.fillRect(0, 0, W, H); x.restore(); }
  if (grain > 0) { const gc = cnv(W, H), gx = gc.getContext('2d'); const im = gx.createImageData(W, H), d = im.data; const r = rng(seed); for (let i = 0; i < d.length; i += 4) { const v = (r() - 0.5) * 255 * 2; d[i] = d[i + 1] = d[i + 2] = 128 + v * 0.5; d[i + 3] = 255; } gx.putImageData(im, 0, 0);
    x.save(); x.globalCompositeOperation = 'overlay'; x.globalAlpha = grain; x.drawImage(gc, 0, 0); x.restore(); }
  return out;
}
