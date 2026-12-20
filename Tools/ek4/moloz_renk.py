#!/usr/bin/env python3
"""
Rev6 · Ek 5 · Adım Ek5-G5 · Kendi molozu olmayan altı tesisin gedik molozu (baskin_glb.py kullanır; Ek5-S143 (a)).

Tasarımın tahtası (kaynak/three/b8/aboard8.js :116–119) kitin kendi `rubble`'ı yoksa RULE.rubble'ı (sk.js aRubble: EDDY'nin dağılmış bavulları)
o tesisin recolor8.js kuralıyla boyar: HEADWATER, CAIRN, EMBER, SOLACE, QUORUM, BOREALIS. Rev6 paketindeki EDDY/gedik_molozu RULE.rubble'ın
ham (boyasız) GLB'si; Ek 5 paketindeki EDDY'ninki aynı modelin EDDY kuralıyla boyanmışı (exp8.js). Bu modül recolor8.js'i çevirir: texAvg
(tuvalin 8 × 8 küçültmesi: hücre merkezinde iki doğrusal örnek, alfası < 128 olan atlanır; Ek5-V122), fp, toward, kural tablosu (R + ANY),
bavul ailesi (SUIT_T), _maxL ve genel emniyet (guard).

Kâhin: aynı kod EDDY kuralıyla Rev6'nın ham GLB'sinden Ek 5'in GLB'sini vermek zorunda (malzeme başına karar aynı, taban rengi sRGB'de ≤ TOL).
Tutmazsa recolor_glb() hata döndürür, GLB yazılmaz. Tesisin kararı EDDY'ninkiyle aynı olan malzeme Ek 5 GLB'sindeki değeri bayt aynı alır
(bavullar, açık bavul kabuğu, değişmeyenler); farklı olan (EMBER'in _maxL'i) formülün değeri. Geometri, düğümler ve dokular Ek 5'in GLB'si.
"""
import json, math, struct
import numpy as np

# recolor8.js R (tesis başına: parmak izi → hedef ortalama renk) ve ANY (tesisten bağımsız)
R = {
    'TESSEL': {'_maxL': 0.46, '#909294': '#676b6f', '#b6b3aa': '#5f666c', '#acaaa2': '#5a6066', '#aaa9a4': '#6a6862', '#93948f': '#5c6064'},
    'HEADWATER': {'#b58a55': '#8c6a45', '#cfa978': '#a27f55', '#8b9487': '#5f625d', '#a58259': '#8f6f4c'},
    'CAIRN': {'#74777a': '#5f5a53', '#8a877f': '#605b54', '#948d85': '#6b645b'},
    'EMBER': {'_maxL': 0.46, '#9a9fa1': '#62686b'},
    'VERITY': {'#969a99': '#676c6e', '#878b8a': '#6d7173', '#9c9f9e': '#7a7d7e', '#8e9291': '#666a6b'},
    'SOLACE': {'#cdc7bb': '#4f463d', '#bdbeba': '#5f6c77', '#afaaa0': '#6b5a48', '#dbd9d3': '#55585b', '#b1aca3': '#6d6a65', '#bdb4a4': '#6b5640'},
    'EDDY': {'#718184': '#4e5c63', '#9ba1a1': '#5a6063', '#8e9394': '#5d6265', '#dfe6e8': ['#9fb0bb'], '#e3e6e8': '#5d6f82'},
    'QUORUM': {'#8a9592': '#5b6266', '#8f9a98': '#646b6e', '#9a8a5a': '#7d6d42', '#ad946e': '#7f6c50'},
    'BOREALIS': {'#cbcfce': '#5a6878', '#a1a7a9': '#626a70', '#787d7e': '#454b51', '#858c8f': '#5a6064'},
    'WAYPOINT': {'#96958d': '#86694a', '#aeb0ab': '#7f6649', '#fcfefe': ['#8c979e', 0.35], '#e6e9ea': ['#7d878d', 0.7], '#ffffff': '#5f666b',
                 '#bdb7a6': '#7a6648', '#9fa3a1': '#5f6466', '#dfe6e8': ['#9fb0bb']},
    'HALCYON': {'#959a99': '#646a6b', '#8a8f86': '#62666a'},
    'PARAGON': {'#8c9493': '#61686b', '#b7b7b8': '#6c7276', '#a9ada8': '#55595d', '#979d9a': '#65696a'},
}
ANY = {'#979285': '#6f6a5e', '#bfae8a': '#86704f', '#9a9488': '#6e675c'}
SUIT_T = ['#4f5b66', '#6a5442', '#5d5a44', '#3e4246', '#504a44', '#7a6348']
# sk.js SUIT_ANY (SUIT_LIGHT + koyular), sonra aRubble'ın iki bavulu: suitIx bu sırayla
SUIT_KEYS = [0x909797, 0x96958d, 0xa4a398, 0x969c94, 0x9c9b93, 0x9fa3a2, 0x748183, 0x5f6e66, 0x7f8d90, 0x85807b, 0x6e7466, 0x8e979b, 0x6f7f86]
MAXL, TO, GUARD_SIZE, SUIT_MIN_L, OPAQUE_MIN = 0.66, 0.45, 0.25, 0.42, 0.9
# Kâhinin toleransı (sRGB, 0–1): tuvalin küçültmesi ile iki doğrusal örnek arasındaki fark payı
TOL = 1.5 / 255
FACILITIES = ('HEADWATER', 'CAIRN', 'EMBER', 'SOLACE', 'QUORUM', 'BOREALIS')


def lin2srgb(c):
    return 12.92 * c if c < 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055


def srgb2lin(c):
    return c * 0.0773993808 if c < 0.04045 else (c * 0.9478672986 + 0.0521327014) ** 2.4


def js_round(x):
    return math.floor(x + 0.5)


def hexs(a):
    return '#' + ''.join('%02x' % js_round(min(1.0, max(0.0, v)) * 255) for v in a)


def from_hex(h):
    return [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]


def lum(a):
    return 0.2126 * a[0] + 0.7152 * a[1] + 0.0722 * a[2]


def tex_avg(img):
    """recolor8.js texAvg: tuvale 8 × 8 çizim (iki doğrusal örnek, hücre merkezi), alfası < 128 olan atlanır; sRGB 0–1."""
    a = img.astype(np.float64)
    h, w = a.shape[:2]
    acc, n = np.zeros(3), 0
    for j in range(8):
        for i in range(8):
            sx, sy = (i + 0.5) * w / 8 - 0.5, (j + 0.5) * h / 8 - 0.5
            x0, y0 = math.floor(sx), math.floor(sy)
            fx, fy = sx - x0, sy - y0

            def at(x, y): return a[min(max(y, 0), h - 1), min(max(x, 0), w - 1)]
            s = (at(x0, y0) * (1 - fx) + at(x0 + 1, y0) * fx) * (1 - fy) + (at(x0, y0 + 1) * (1 - fx) + at(x0 + 1, y0 + 1) * fx) * fy
            if s[3] < 128: continue
            acc += s[:3]; n += 1
    return list(acc / n / 255) if n else [1.0, 1.0, 1.0]


def suit_index(img):
    """sk.js suitTex(col) dokusu mu (128 × 64; şerit 16 px'te bir: 0–2 × 0,86, 3–4 × 1,08): rengin SUIT_KEYS sırası, değilse None."""
    if img.shape[0] != 64 or img.shape[1] != 128: return None
    col = tuple(int(v) for v in img[32, 8, :3])
    c = (col[0] << 16) | (col[1] << 8) | col[2]
    if c not in SUIT_KEYS: return None
    for x, v in ((16, 0.86), (19, 1.08), (24, 1.0)):
        want = tuple(min(255, int(ch * v)) for ch in col)
        if tuple(int(t) for t in img[32, x, :3]) != want: return None
    return SUIT_KEYS.index(c)


class Mat:
    """three malzemesinin recolor8.js'in okuduğu alanları (glTF'ten)."""
    def __init__(self, m, images, textures):
        pbr = m.get('pbrMetallicRoughness', {})
        bcf = pbr.get('baseColorFactor', [1, 1, 1, 1])
        self.srgb = [lin2srgb(c) for c in bcf[:3]]
        self.opacity = bcf[3]
        self.transparent = m.get('alphaMode') == 'BLEND'
        self.metal = pbr.get('metallicFactor', 1.0)
        self.glow = any(v > 0 for v in m.get('emissiveFactor', [0, 0, 0]))
        ti = pbr.get('baseColorTexture')
        self.img = images[textures[ti['index']]['source']] if ti else None
        self.avg = tex_avg(self.img) if self.img is not None else [1.0, 1.0, 1.0]

    def albedo(self):
        return [c * t for c, t in zip(self.srgb, self.avg)]

    def toward(self, target, opacity=None):
        """Yeni taban rengi (sRGB) = hedef / doku ortalaması (≤ 1); opaklık çarpanı varsa alfa da."""
        g = from_hex(target)
        k = [min(1.0, gc / max(0.02, t)) for gc, t in zip(g, self.avg)]
        return ('toward', target, tuple(k), self.opacity * opacity if opacity is not None else self.opacity)


def mesh_sizes(js):
    """Malzeme → onu kullanan ağların (düğüm) en büyük boyutları: geometri sınır kutusu × düğümün kendi ölçeği (three o.scale)."""
    out = {}
    for n in js['nodes']:
        if 'mesh' not in n: continue
        s = n.get('scale', [1, 1, 1])
        lo, hi = np.full(3, np.inf), np.full(3, -np.inf)
        prims = js['meshes'][n['mesh']]['primitives']
        for p in prims:
            a = js['accessors'][p['attributes']['POSITION']]
            lo = np.minimum(lo, a['min']); hi = np.maximum(hi, a['max'])
        size = max((hi - lo) * np.abs(s))
        for p in prims: out.setdefault(p.get('material', -1), []).append(size)
    return out


def recolor(fac, js, images):
    """recolor8.js recolor(fac, …) glTF malzemelerine: malzeme dizini → karar (None: dokunulmaz; ('toward', hedef, k sRGB, alfa))
    ve kararın yolu ('bavul', 'kural', '_maxL', 'emniyet')."""
    rules = dict(ANY); rules.update(R.get(fac, {}))
    mats = [Mat(m, images, js.get('textures', [])) for m in js['materials']]
    out, why, done = {}, {}, set()
    for i, m in enumerate(mats):
        out[i] = None
        if m.glow: continue
        if m.img is not None:
            k = suit_index(m.img)
            if k is not None:
                if lum(m.albedo()) < SUIT_MIN_L: continue
                out[i], why[i] = m.toward(SUIT_T[k % len(SUIT_T)]), 'bavul'; done.add(i); continue
        r = rules.get(hexs(m.albedo()))
        if r is None:
            mx = rules.get('_maxL')
            if not mx or (m.transparent and m.opacity < OPAQUE_MIN): continue
            a = m.albedo(); L = lum(a)
            if L <= mx or max(a) - min(a) > 0.15: continue
            out[i], why[i] = m.toward(hexs([v * (mx - 0.04) / L for v in a])), '_maxL'; done.add(i); continue
        out[i], why[i] = (m.toward(r[0], r[1] if len(r) > 1 else None) if isinstance(r, list) else m.toward(r)), 'kural'; done.add(i)
    # Genel emniyet: ağ başına (malzeme paylaşılıyorsa ağlar ayrı karar verebilir: o zaman hata)
    sizes = mesh_sizes(js)
    for i, m in enumerate(mats):
        if i in done or m.glow or (m.transparent and m.opacity < OPAQUE_MIN) or m.metal >= 0.9: continue
        a = m.albedo(); L = lum(a)
        hits = [sz >= GUARD_SIZE and L > MAXL for sz in sizes.get(i, [])]
        if any(hits) and not all(hits): raise ValueError('%s: m%d emniyeti ağdan ağa ayrışıyor (malzeme bölünmeli)' % (fac, i))
        if hits and all(hits): out[i], why[i] = m.toward(hexs([v * TO / L for v in a])), 'emniyet'
    return out, why


def glb_parts(raw):
    clen = struct.unpack_from('<I', raw, 12)[0]
    js = json.loads(raw[20:20 + clen].decode('utf-8'))
    return js, raw[20 + clen:]


def images_of(js, bin_chunk):
    from PIL import Image
    import io
    blen = struct.unpack_from('<I', bin_chunk, 0)[0]
    data = bin_chunk[8:8 + blen]
    out = []
    for im in js.get('images', []):
        bv = js['bufferViews'][im['bufferView']]
        o = bv.get('byteOffset', 0)
        out.append(np.asarray(Image.open(io.BytesIO(data[o:o + bv['byteLength']])).convert('RGBA')))
    return out


def recolor_glb(fac, raw_rev6, raw_ek5):
    """(GLB baytları, sorunlar, günlük satırı). raw_rev6: RULE.rubble'ın ham GLB'si (Rev6 EDDY), raw_ek5: EDDY kuralıyla boyanmışı (Ek 5)."""
    problems = []
    js6, rest6 = glb_parts(raw_rev6)
    js5, rest5 = glb_parts(raw_ek5)
    if rest6 != rest5: problems.append('Rev6 ve Ek 5 EDDY molozunun ikili bölümü farklı (geometri aynı olmalı)')
    if [m.get('pbrMetallicRoughness', {}).get('baseColorTexture') for m in js6['materials']] != \
            [m.get('pbrMetallicRoughness', {}).get('baseColorTexture') for m in js5['materials']]: problems.append('malzeme düzeni farklı')
    images = images_of(js6, rest6)
    eddy, eddy_why = recolor('EDDY', js6, images)
    # Kâhin: EDDY kuralı Ek 5'in GLB'sini vermeli
    worst = 0.0
    for i, m5 in enumerate(js5['materials']):
        b5 = m5.get('pbrMetallicRoughness', {}).get('baseColorFactor', [1, 1, 1, 1])
        b6 = js6['materials'][i].get('pbrMetallicRoughness', {}).get('baseColorFactor', [1, 1, 1, 1])
        got = [srgb2lin(c) for c in eddy[i][2]] + [eddy[i][3]] if eddy[i] else b6
        d = max(abs(lin2srgb(x) - lin2srgb(y)) for x, y in zip(got[:3], b5[:3]))
        worst = max(worst, d)
        if d > TOL or abs(got[3] - b5[3]) > 1e-6: problems.append('kâhin: EDDY m%d %s ↔ Ek 5 %s' % (i, hexs([lin2srgb(c) for c in got[:3]]), hexs([lin2srgb(c) for c in b5[:3]])))
    mine, why = recolor(fac, js6, images)
    js = json.loads(json.dumps(js5))
    own = []
    for i in range(len(js['materials'])):
        if mine[i] == eddy[i]: continue
        pbr = js['materials'][i].setdefault('pbrMetallicRoughness', {})
        src = mine[i] if mine[i] else None
        if src is None: pbr['baseColorFactor'] = js6['materials'][i].get('pbrMetallicRoughness', {}).get('baseColorFactor', [1, 1, 1, 1])
        else: pbr['baseColorFactor'] = [srgb2lin(c) for c in src[2]] + [src[3]]
        own.append('m%d %s → %s (%s)' % (i, hexs(Mat(js6['materials'][i], images, js6.get('textures', [])).albedo()), src[1] if src else 'ham', why.get(i, '-')))
    chunk = json.dumps(js, ensure_ascii=False, separators=(',', ':')).encode('utf-8')
    chunk += b' ' * (-len(chunk) % 4)
    raw = struct.pack('<IIIII', 0x46546C67, 2, 20 + len(chunk) + len(rest5), len(chunk), 0x4E4F534A) + chunk + rest5
    line = '%s: RULE.rubble, recolor8 %s kuralı; EDDY\'den ayrılan malzeme %d%s (kâhin en büyük fark %.2f/255)' % (
        fac, fac, len(own), ': ' + '; '.join(own) if own else '', worst * 255)
    return raw, problems, line
