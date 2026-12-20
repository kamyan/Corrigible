#!/usr/bin/env python3
"""
Rev6 · Ek 5 · Adım Ek5-G2b · Kit kapılarının boyu (baskin_glb.py kullanır; Ek5-V1).

Rev6 paketi on bir kitin kapısını tasarım fonksiyonlarının varsayılan ölçüsüyle verdi (w 0,9 · h 1,2 · open 0,55); tasarımın tahtası aynı
fonksiyonları w 1,62 · h 1,3 · open 0,78 ile çağırır (b8/astates8.js DOOR). Ölçekleme doğru sonuç vermez: dikme, lamba ve levha kalınlıkları
sabittir. Bu yüzden on fonksiyon (kaynak/three/sk.js tDoor, hwDoor, cDoor, eDoor, revolve, qDoor, bDoor, aDoor; sk2.js wGangway, hDoor,
pDoor) ve kullandıkları three.js geometrileri buraya taşındı: aynı köşe, normal, UV ve sarım.

Kâhin: aynı kod varsayılan ölçüyle paketin GLB'sini düğüm düğüm geri vermek zorunda (konum, normal, UV, dizin, dönüş, malzeme; TOL). Tutmazsa
resize() hata döndürür, kapı yazılmaz. Yeni ölçüde malzemeler ve dokular GLB'ninkiler; değişen tek değer TESSEL telinin doku tekrarı
((w − 0,02) / 0,18; h / 0,18). PARAGON'un panjurunda bir çıta eksilir (kanat daha az iner): m6 kullanılmaz.
"""
import json, math, struct
import numpy as np

PI = math.pi
DEFAULT = dict(w=0.9, h=1.2, open=0.55)
TOL = 2e-6


# ------------------------------------------------------------------------------------------------ three.js geometrileri
def geo(p, n, uv, idx=None):
    return dict(p=np.array(p, np.float64).reshape(-1, 3), n=np.array(n, np.float64).reshape(-1, 3), uv=np.array(uv, np.float64).reshape(-1, 2),
                i=None if idx is None else np.array(idx, np.int64))


def grid_faces(first, gx, gy):
    out = []
    for iy in range(gy):
        for ix in range(gx):
            a = first + ix + (gx + 1) * iy; b = a + gx + 1; c = b + 1; d = a + 1
            out += [a, b, d, b, c, d]
    return out


def box(w, h, d, seg=1):
    P, N, U, I = [], [], [], []
    for u, v, k, ud, vd, sw, sh, sd in ((2, 1, 0, -1, -1, d, h, w), (2, 1, 0, 1, -1, d, h, -w), (0, 2, 1, 1, 1, w, d, h),
                                        (0, 2, 1, 1, -1, w, d, -h), (0, 1, 2, 1, -1, w, h, d), (0, 1, 2, -1, -1, w, h, -d)):
        first = len(P)
        for iy in range(seg + 1):
            for ix in range(seg + 1):
                q = [0.0] * 3; q[u] = (ix * sw / seg - sw / 2) * ud; q[v] = (iy * sh / seg - sh / 2) * vd; q[k] = sd / 2
                m = [0.0] * 3; m[k] = 1 if sd > 0 else -1
                P.append(q); N.append(m); U.append((ix / seg, 1 - iy / seg))
        I += grid_faces(first, seg, seg)
    return geo(P, N, U, I)


def rounded(w, h, d, r=0.01):
    """RoundedBoxGeometry (RB: iki bölme, yarıçap en kısa yarı kenarı geçmez); dizinsiz."""
    r = min(r, w / 2, h / 2, d / 2); seg = 5
    g = box(1, 1, 1, seg)
    # Birim kutunun köşesi Float32Array'den okunur: ±0,1'in kalanı orta şeridin UV'sinde yüzün hangi yarısında olunduğunu söyler
    p = g['p'][g['i']].astype(np.float32).astype(np.float64)
    core = np.array([w, h, d]) / 2 - r
    s = np.sign(p)
    n = p - s * 0.5 / seg
    n /= np.linalg.norm(n, axis=1, keepdims=True)
    arc = 2 * PI * r / 4
    uv = np.zeros((len(p), 2))

    def get(face, nn, axis, proj, side):
        t = nn.copy(); t[proj] = 0
        t /= np.linalg.norm(t)
        centre = max(side - 2 * r, 0)
        ratio = 0.5 * arc / (arc + centre)
        a = 1 - math.acos(max(-1.0, min(1.0, float(t @ face)))) / (PI / 4)
        if t[axis] > 0: return a * ratio
        return centre / (arc + centre) + ratio + ratio * (1 - a)

    X, Y, Z = 0, 1, 2
    dims = (w, h, d)
    table = [((1, 0, 0), (Z, Y, False), (Y, Z, True)), ((-1, 0, 0), (Z, Y, True), (Y, Z, True)), ((0, 1, 0), (X, Z, True), (Z, X, False)),
             ((0, -1, 0), (X, Z, True), (Z, X, True)), ((0, 0, 1), (X, Y, True), (Y, X, True)), ((0, 0, -1), (X, Y, False), (Y, X, True))]
    per = len(p) // 6
    for i in range(len(p)):
        face, a, b = table[i // per]
        f = np.array(face, np.float64)
        for k, (axis, proj, flip) in enumerate((a, b)):
            v = get(f, n[i], axis, proj, dims[axis])
            uv[i, k] = 1 - v if flip else v
    return dict(p=core * s + n * r, n=n, uv=uv, i=None)


def cylinder(rt, rb, h, seg, open_ended=False, start=0.0, length=2 * PI):
    P, N, U, I = [], [], [], []
    slope = (rb - rt) / h
    for y in range(2):
        r = y * (rb - rt) + rt
        for x in range(seg + 1):
            t = x / seg * length + start
            m = np.array([math.sin(t), slope, math.cos(t)]); m /= np.linalg.norm(m)
            P.append((r * math.sin(t), -y * h + h / 2, r * math.cos(t))); N.append(m); U.append((x / seg, 1 - y))
    for x in range(seg):
        a = x; b = x + seg + 1; c = b + 1; d = a + 1
        I += [a, b, d, b, c, d]
    if not open_ended:
        for s, r in ((1, rt), (-1, rb)):
            c0 = len(P)
            for x in range(seg): P.append((0, h / 2 * s, 0)); N.append((0, s, 0)); U.append((0.5, 0.5))
            c1 = len(P)
            for x in range(seg + 1):
                t = x / seg * length + start
                P.append((r * math.sin(t), h / 2 * s, r * math.cos(t))); N.append((0, s, 0)); U.append((math.cos(t) * 0.5 + 0.5, math.sin(t) * 0.5 * s + 0.5))
            for x in range(seg): I += [c1 + x, c1 + x + 1, c0 + x] if s > 0 else [c1 + x + 1, c1 + x, c0 + x]
    return geo(P, N, U, I)


def half_sphere(r, ws, hs):
    P, N, U, I = [], [], [], []
    for iy in range(hs + 1):
        v = iy / hs; off = 0.5 / ws if iy == 0 else 0
        for ix in range(ws + 1):
            u = ix / ws
            n = (-math.cos(u * 2 * PI) * math.sin(v * PI / 2), math.cos(v * PI / 2), math.sin(u * 2 * PI) * math.sin(v * PI / 2))
            P.append([r * c for c in n]); N.append(n); U.append((u + off, 1 - v))
    for iy in range(hs):
        for ix in range(ws):
            b = ix + (ws + 1) * iy; a = b + 1; c = b + ws + 1; d = c + 1
            if iy != 0: I += [a, b, d]
            I += [b, c, d]
    return geo(P, N, U, I)


def torus(R, t, rs, ts):
    P, N, U, I = [], [], [], []
    for j in range(rs + 1):
        for i in range(ts + 1):
            u = i / ts * 2 * PI; v = j / rs * 2 * PI
            P.append(((R + t * math.cos(v)) * math.cos(u), (R + t * math.cos(v)) * math.sin(u), t * math.sin(v)))
            N.append((math.cos(v) * math.cos(u), math.cos(v) * math.sin(u), math.sin(v))); U.append((i / ts, j / rs))
    for j in range(1, rs + 1):
        for i in range(1, ts + 1):
            a = (ts + 1) * j + i - 1; b = (ts + 1) * (j - 1) + i - 1; c = b + 1; d = a + 1
            I += [a, b, d, b, c, d]
    return geo(P, N, U, I)


def circle(r, seg):
    P, N, U, I = [(0, 0, 0)], [(0, 0, 1)], [(0.5, 0.5)], []
    for s in range(seg + 1):
        t = s / seg * 2 * PI
        P.append((r * math.cos(t), r * math.sin(t), 0)); N.append((0, 0, 1)); U.append(((math.cos(t) + 1) / 2, (math.sin(t) + 1) / 2))
    for i in range(1, seg + 1): I += [i, i + 1, 0]
    return geo(P, N, U, I)


def plane(w, h):
    P = [(-w / 2, h / 2, 0), (w / 2, h / 2, 0), (-w / 2, -h / 2, 0), (w / 2, -h / 2, 0)]
    return geo(P, [(0, 0, 1)] * 4, [(0, 1), (1, 1), (0, 0), (1, 0)], [0, 2, 1, 2, 3, 1])


# ------------------------------------------------------------------------------------------------ sahne
def euler(x, y, z):
    cx, sx, cy, sy, cz, sz = math.cos(x), math.sin(x), math.cos(y), math.sin(y), math.cos(z), math.sin(z)
    return np.array([[1, 0, 0], [0, cx, -sx], [0, sx, cx]]) @ np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]]) @ np.array([[cz, -sz, 0], [sz, cz, 0], [0, 0, 1]])


def matrix(p=(0, 0, 0), r=(0, 0, 0), s=(1, 1, 1), rot=None):
    M = np.eye(4); M[:3, :3] = (euler(*r) if rot is None else rot) * np.array(s, np.float64); M[:3, 3] = p
    return M


def from_up(d):
    """Quaternion.setFromUnitVectors((0, 1, 0), d)."""
    q = np.array([d[2], 0.0, -d[0], 1 + d[1]]); q /= np.linalg.norm(q)
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


class Group:
    """three Group: çocuklar sırayla (ağ ya da alt grup). Malzeme kimliği: kaynakta ayrı nesne olan her malzemeye ayrı ad."""
    def __init__(self, M=None): self.M = np.eye(4) if M is None else M; self.kids = []
    def put(self, g, mat, p=(0, 0, 0), r=(0, 0, 0), s=(1, 1, 1), rot=None): self.kids.append((g, mat, matrix(p, r, s, rot)))
    def group(self, p=(0, 0, 0), r=(0, 0, 0)): g = Group(matrix(p, r)); self.kids.append(g); return g


S2 = (-1, 1)


def lamps(g, w, h, dy=0.26):
    for s in S2:
        g.put(cylinder(0.045, 0.05, 0.03, 18), 'ray', (s * (w / 2 + 0.055), h + dy, 0.07))
        g.put(half_sphere(0.042, 18, 12), 'lamba%d' % s, (s * (w / 2 + 0.055), h + dy + 0.015, 0.07))


def sign(g, w, h, z=0.13, y=0.12):
    sw = min(w * 0.8, 0.7)
    g.put(plane(sw, sw / 4), 'levha', (0, h + y, z))


def tessel(w, h, open):
    g = Group()
    for s in S2:
        g.put(cylinder(0.045, 0.05, h + 0.2, 14), 'post', (s * (w / 2 + 0.06), (h + 0.2) / 2, 0))
        g.put(cylinder(0.06, 0.06, 0.05, 14), 'post', (s * (w / 2 + 0.06), h + 0.22, 0))
    g.put(box(w + 0.2, 0.03, 0.03), 'post', (0, h + 0.1, 0))
    leaf = g.group((w * open, 0, 0.05))
    leaf.put(plane(w - 0.04, h - 0.06), 'tel', (0, h / 2, 0))
    for s in S2: leaf.put(cylinder(0.018, 0.018, h - 0.04, 10), 'post', (s * (w / 2 - 0.02), h / 2, 0))
    for y in (0.04, h - 0.04): leaf.put(cylinder(0.018, 0.018, w - 0.02, 10), 'post', (0, y, 0), (0, 0, PI / 2))
    leaf.put(rounded(0.12, 0.08, 0.04, 0.01), 'yel', (-(w / 2 - 0.1), h * 0.5, 0.03))
    for s in S2: leaf.put(cylinder(0.035, 0.035, 0.03, 14), 'dark%d' % s, (s * (w / 2 - 0.08), 0.03, 0), (PI / 2, 0, 0))
    for i in range(3): g.put(box(w + 0.2, 0.008, 0.008), 'kablo%d' % i, (0, h + 0.17 + i * 0.04, -0.02 - i * 0.03))
    g.put(box(w + 0.3, 0.012, 0.3), 'esik', (0, 0.006, 0))
    lamps(g, w, h, 0.3); sign(g, w, h, 0.07, 0.34)
    return g


def headwater(w, h, open):
    g = Group()
    g.put(rounded(w + 0.5, 0.08, 0.1, 0.01), 'st', (0, h + 0.05, 0))
    for s in S2: g.put(rounded(0.1, h + 0.05, 0.14, 0.01), 'dikme%d' % s, (s * (w / 2 + 0.06), h / 2, -0.02))
    leaf = g.group((-w * open, 0, 0.08))
    for i in range(6): leaf.put(rounded(w / 6 - 0.008, h - 0.04, 0.04, 0.006), 'plank', (-w / 2 + (i + 0.5) * (w / 6), h / 2, 0))
    for y in (0.18, h - 0.18): leaf.put(box(w - 0.02, 0.06, 0.02), 'plank', (0, y, 0.03))
    a = np.array([-w / 2 + 0.05, 0.2, 0.035]); b = np.array([w / 2 - 0.05, h - 0.2, 0.035]); L = float(np.linalg.norm(b - a))
    leaf.put(cylinder(0.025, 0.025, L, 6), 'plank', (a + b) / 2, rot=from_up((b - a) / L))
    for s in S2: leaf.put(cylinder(0.035, 0.035, 0.03, 12), 'st', (s * (w / 2 - 0.1), h + 0.02, 0), (PI / 2, 0, 0))
    g.put(box(w + 0.6, 0.012, 0.3), 'esik', (0, 0.006, 0)); lamps(g, w, h); sign(g, w, h, 0.07, 0.24)
    return g


def corrugated(w, h, open):
    """CAIRN ve EMBER (eDoor = cDoor)."""
    g = Group()
    for s in S2: g.put(rounded(0.12, h + 0.1, 0.16, 0.01), 'dikme%d' % s, (s * (w / 2 + 0.07), (h + 0.1) / 2, 0))
    g.put(rounded(w + 0.4, 0.1, 0.12, 0.01), 'fr', (0, h + 0.06, 0))
    leaf = g.group((w * open, 0, 0.09))
    leaf.put(rounded(w, h - 0.02, 0.04, 0.01), 'corr', (0, h / 2, 0)); leaf.put(box(w, 0.05, 0.05), 'fr', (0, 0.03, 0))
    g.put(box(w + 0.5, 0.012, 0.3), 'esik', (0, 0.006, 0)); lamps(g, w, h); sign(g, w, h, 0.08, 0.24)
    return g


def revolve(w, h, open):
    """SOLACE'ın döner kapısı: yarıçap en çok 0,6; open kullanılmaz."""
    g = Group(); R = min(0.6, w * 0.5)
    for a in (0.7, 0.7 + PI): g.put(cylinder(R, R, h, 32, True, a, 1.7), 'cam', (0, h / 2, 0))
    g.put(cylinder(R + 0.04, R + 0.04, 0.12, 32), 'alu', (0, h + 0.06, 0)); g.put(cylinder(0.03, 0.03, h, 10), 'alu', (0, h / 2, 0))
    for i in range(4): g.put(box(R * 2 - 0.06, h - 0.1, 0.02), 'cam', (0, h / 2, 0), (0, i * PI / 4 + 0.3, 0))
    g.put(cylinder(R + 0.06, R + 0.06, 0.02, 32), 'esik', (0, 0.01, 0)); lamps(g, R * 2, h, 0.24); sign(g, R * 2, h, R + 0.06, 0.24)
    return g


def quorum(w, h, open):
    g = Group(); ow = min(w, 0.8); oh = h * 0.95; cy = oh / 2 + 0.08
    g.put(rounded(w + 0.5, h + 0.25, 0.1, 0.02), 'pl', (0, (h + 0.25) / 2, -0.06))
    g.put(torus(1, 0.06, 10, 40), 'rim', (0, cy, 0), s=(ow / 2, oh / 2, 1))
    g.put(circle(1, 40), 'delik', (0, cy, 0.002), s=(ow / 2 - 0.03, oh / 2 - 0.03, 1))
    for k in range(6):
        a = k / 6 * PI * 2 + PI / 6
        g.put(box(0.07, 0.03, 0.04), 'dk', (math.cos(a) * (ow / 2 + 0.07), cy + math.sin(a) * (oh / 2 + 0.07), 0.03), (0, 0, a))
    leaf = g.group((ow / 2 + 0.04, cy, 0.05), (0, 1.75 * open, 0))
    leaf.put(cylinder(1, 1, 0.07, 40), 'pl', (-ow / 2, 0, 0), (PI / 2, 0, 0), (ow / 2 - 0.01, 1, oh / 2 - 0.01))
    leaf.put(torus(1, 0.025, 8, 40), 'rim', (-ow / 2, 0, 0.04), s=(ow / 2 - 0.02, oh / 2 - 0.02, 1))
    leaf.put(torus(0.12, 0.018, 8, 22), 'wh', (-ow / 2, 0, 0.08))
    for i in range(3): leaf.put(box(0.012, 0.22, 0.014), 'wh', (-ow / 2, 0, 0.08), (0, 0, i * PI / 3))
    leaf.put(cylinder(0.025, 0.025, 0.06, 10), 'dk', (-ow / 2, 0, 0.05), (PI / 2, 0, 0))
    for d in (-0.25, 0.25): leaf.put(rounded(0.08, 0.07, 0.06, 0.01), 'dk', (-0.01, d * oh, 0))
    g.put(box(w + 0.5, 0.012, 0.3), 'esik', (0, 0.006, 0)); lamps(g, w, h, 0.3); sign(g, w, h, 0.0, 0.3)
    return g


def borealis(w, h, open):
    g = Group()
    g.put(rounded(w + 0.3, h + 0.2, 0.2, 0.02), 'pn', (0, (h + 0.2) / 2, -0.12)); g.put(box(w, h, 0.02), 'delik', (0, h / 2, -0.01))
    leaf = g.group((w / 2, 0, 0.05), (0, -1.2 * open, 0)); leaf.put(rounded(w, h, 0.16, 0.02), 'pn', (-w / 2, h / 2, 0))
    for y in (0.25, h - 0.25): leaf.put(rounded(0.28, 0.07, 0.04, 0.01), 'fr', (-0.12, y, 0.09))
    leaf.put(rounded(0.06, 0.3, 0.05, 0.01), 'dk', (-w + 0.12, h * 0.5, 0.1)); lamps(g, w, h, 0.3); sign(g, w, h, 0.0, 0.3)
    return g


def eddy(w, h, open):
    g = Group()
    for s in S2:
        g.put(rounded(0.08, h + 0.12, 0.12, 0.01), 'alu', (s * (w / 2 + 0.04), (h + 0.12) / 2, 0))
        g.put(box(0.3, h, 0.012), 'cam', (s * (w / 2 + 0.24), h / 2, -0.03))
        g.put(box(0.035, h + 0.12, 0.08), 'alu', (s * (w / 2 + 0.4), (h + 0.12) / 2, -0.03))
    g.put(rounded(w + 0.9, 0.16, 0.2, 0.01), 'alu', (0, h + 0.1, 0)); g.put(box(0.24, 0.03, 0.02), 'dk', (0, h + 0.06, 0.105))
    lw = w / 2
    for s in S2:
        leaf = g.group((s * (lw / 2 + open * lw * 0.9), 0, 0.03))
        leaf.put(box(lw - 0.02, h - 0.03, 0.012), 'cam', (0, h / 2, 0))
        for y in (0.02, h - 0.02): leaf.put(box(lw - 0.02, 0.035, 0.03), 'alu', (0, y, 0))
        leaf.put(box(0.03, h - 0.02, 0.03), 'alu', (-s * (lw / 2 - 0.015), h / 2, 0))
    g.put(box(w + 0.9, 0.01, 0.32), 'esik', (0, 0.005, 0)); lamps(g, w, h, 0.3); sign(g, w, h, 0.11, 0.34)
    return g


def waypoint(w, h, open):
    g = Group()
    for s in S2: g.put(box(0.08, h + 0.08, 0.14), 'fr', (s * (w / 2 + 0.04), (h + 0.08) / 2, 0))
    g.put(box(w + 0.16, 0.09, 0.14), 'fr', (0, h + 0.08, 0))
    for i in range(4):
        for s in S2: g.put(box(0.03, h, 0.05), 'rub', (s * (w / 2 + 0.1 + i * 0.022), h / 2, -0.04 - i * 0.02))
    dh = h * (1 - open * 0.92)
    g.put(box(w * 0.98, dh, 0.03), 'corr', (0, h - dh / 2, 0.05))
    if dh > 0.3: g.put(plane(0.2, 0.14), 'cam', (0, h - 0.15, 0.067))
    g.put(box(w, 0.02, 0.2), 'esik', (0, 0.01, 0.02)); lamps(g, w, h); sign(g, w, h)
    return g


def halcyon(w, h, open):
    g = Group()
    for s in S2: g.put(box(0.1, h + 0.1, 0.16), 'fr', (s * (w / 2 + 0.05), (h + 0.1) / 2, 0))
    g.put(box(w + 0.2, 0.1, 0.16), 'fr', (0, h + 0.05, 0))
    pv = g.group((-w / 2, 0, 0.09), (0, -open * 1.6, 0)); pv.put(rounded(w, h * 0.96, 0.05, 0.03), 'dr', (w / 2, h * 0.49, 0))
    for x, y in ((0.06, 0.2), (0.06, h * 0.5), (0.06, h * 0.82), (w - 0.06, 0.2), (w - 0.06, h * 0.5), (w - 0.06, h * 0.82)):
        pv.put(rounded(0.07, 0.025, 0.04, 0.008), 'dk', (x, y, 0.035))
    pv.put(cylinder(0.085, 0.085, 0.03, 24), 'dk', (w / 2, h * 0.68, 0.03), (PI / 2, 0, 0))
    pv.put(cylinder(0.065, 0.065, 0.032, 24), 'cam', (w / 2, h * 0.68, 0.032), (PI / 2, 0, 0))
    g.put(box(w + 0.1, 0.03, 0.22), 'dk', (0, 0.015, 0)); lamps(g, w, h); sign(g, w, h, 0.13, 0.14)
    return g


def paragon(w, h, open):
    g = Group()
    for s in S2: g.put(box(0.09, h + 0.12, 0.12), 'post', (s * (w / 2 + 0.045), (h + 0.12) / 2, 0))
    g.put(rounded(w + 0.2, 0.16, 0.2, 0.03), 'kutu', (0, h + 0.1, -0.01))
    dh = h * (1 - open * 0.92)
    g.put(box(w, dh, 0.02), 'kanat', (0, h - dh / 2, 0.02))
    for i in range(math.floor(dh / 0.12)): g.put(box(w, 0.012, 0.025), 'cita%d' % i, (0, h - 0.06 - i * 0.12, 0.03))
    if dh > 0.2: g.put(plane(w * 0.7, 0.08), 'pencere', (0, h - dh * 0.4, 0.032))
    g.put(box(w + 0.1, 0.02, 0.18), 'esik', (0, 0.01, 0.02)); lamps(g, w, h, 0.3); sign(g, w, h, 0.13, 0.22)
    return g


DOORS = {'TESSEL': tessel, 'HEADWATER': headwater, 'CAIRN': corrugated, 'EMBER': corrugated, 'SOLACE': revolve, 'QUORUM': quorum,
         'BOREALIS': borealis, 'EDDY': eddy, 'WAYPOINT': waypoint, 'HALCYON': halcyon, 'PARAGON': paragon}
# Doku tekrarı ölçüye bağlı malzeme: (malzeme adı, (w, h) → tekrar)
REPEAT = {'TESSEL': ('tel', lambda w, h: ((w - 0.02) / 0.18, h / 0.18))}


# ------------------------------------------------------------------------------------------------ GLB
def flatten(root):
    """GLTFExporter'ın düğüm sırası: çocuklar önce, grup sonra. (geometri, malzeme, matris) ya da (None, çocuk dizinleri, matris)."""
    out = []

    def walk(g):
        ids = []
        for k in g.kids:
            if isinstance(k, Group): ids.append(walk(k))
            else: out.append(k); ids.append(len(out) - 1)
        out.append((None, ids, g.M)); return len(out) - 1

    walk(root)
    return out


def accessor(js, bin_, i):
    a = js['accessors'][i]; bv = js['bufferViews'][a['bufferView']]
    dt = {5126: '<f4', 5123: '<u2', 5125: '<u4'}[a['componentType']]
    n = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}[a['type']]
    return np.frombuffer(bin_, dt, a['count'] * n, bv.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, n)


def node_matrix(n):
    return np.array(n['matrix'], np.float64).reshape(4, 4).T if 'matrix' in n else np.eye(4)


def check(js, bin_, nodes):
    """Varsayılan ölçüde üretilen düğümler GLB'ninkilerle aynı mı: hata listesi ve malzeme adı → dizin."""
    errors, mats, worst = [], {}, 0.0
    if len(js['nodes']) != len(nodes): return ['düğüm sayısı %d, GLB %d' % (len(nodes), len(js['nodes']))], mats, worst
    for i, ((g, m, M), n) in enumerate(zip(nodes, js['nodes'])):
        d = float(np.abs(node_matrix(n) - M).max()); worst = max(worst, d)
        if d > TOL: errors.append('Node-%d: dönüş farkı %g' % (i, d))
        if g is None:
            if n.get('children', []) != m: errors.append('Node-%d: çocuklar %s, GLB %s' % (i, m, n.get('children')))
            continue
        prims = js['meshes'][n['mesh']]['primitives']
        if len(prims) != 1: errors.append('Node-%d: %d primitif' % (i, len(prims))); continue
        p = prims[0]
        if mats.setdefault(m, p['material']) != p['material']: errors.append('Node-%d: malzeme %s iki dizinde' % (i, m))
        for name, want in (('POSITION', g['p']), ('NORMAL', g['n']), ('TEXCOORD_0', g['uv'])):
            have = accessor(js, bin_, p['attributes'][name]).astype(np.float64)
            if have.shape != want.shape: errors.append('Node-%d %s: %s, GLB %s' % (i, name, want.shape, have.shape)); continue
            d = float(np.abs(have - want).max()); worst = max(worst, d)
            if d > TOL: errors.append('Node-%d %s: fark %g' % (i, name, d))
        if ('indices' in p) != (g['i'] is not None): errors.append('Node-%d: dizin' % i)
        elif g['i'] is not None and not np.array_equal(accessor(js, bin_, p['indices']).ravel().astype(np.int64), g['i']): errors.append('Node-%d: dizinler farklı' % i)
    if len(set(mats.values())) != len(mats): errors.append('iki malzeme adı aynı dizinde: %s' % mats)
    return errors, mats, worst


def resize(grp, js, bin_, w, h, open):
    """Kapıyı yeni ölçüde kurar: (GLB baytları, hata listesi, rapor satırı). Malzemeler, dokular ve kök adı GLB'ninki."""
    build = DOORS[grp]
    errors, mats, worst = check(js, bin_, flatten(build(**DEFAULT)))
    if errors: return None, ['%s/kapi_giris: kâhin: %s' % (grp, e) for e in errors], ''
    js = json.loads(json.dumps(js))
    nodes = flatten(build(w, h, open))
    out = bytearray(); views, accs = [], []

    def view(data, target=None):
        while len(out) % 4: out.append(0)
        v = dict(buffer=0, byteOffset=len(out), byteLength=len(data))
        if target: v['target'] = target
        out.extend(data); views.append(v)
        return len(views) - 1

    for im in js.get('images', []):
        bv = js['bufferViews'][im['bufferView']]; o = bv.get('byteOffset', 0)
        im['bufferView'] = view(bin_[o:o + bv['byteLength']])
    new_nodes, meshes = [], []
    for g, m, M in nodes:
        n = {} if np.allclose(M, np.eye(4), atol=0) else dict(matrix=[float(v) for v in M.T.ravel()])
        if g is None:
            if m: n['children'] = m
        else:
            if m not in mats: return None, ['%s/kapi_giris: malzemesi GLB\'de olmayan parça: %s' % (grp, m)], ''
            attrs = {}
            for name, a, kind in (('POSITION', g['p'], 'VEC3'), ('NORMAL', g['n'], 'VEC3'), ('TEXCOORD_0', g['uv'], 'VEC2')):
                f = a.astype('<f4')
                accs.append(dict(bufferView=view(f.tobytes(), 34962), componentType=5126, count=len(f), max=[float(v) for v in f.max(0)],
                                 min=[float(v) for v in f.min(0)], type=kind))
                attrs[name] = len(accs) - 1
            prim = dict(attributes=attrs, material=mats[m])
            if g['i'] is not None:
                f = g['i'].astype('<u2')
                accs.append(dict(bufferView=view(f.tobytes(), 34963), componentType=5123, count=len(f), max=[int(f.max())], min=[int(f.min())], type='SCALAR'))
                prim['indices'] = len(accs) - 1
            meshes.append(dict(primitives=[prim])); n['mesh'] = len(meshes) - 1
        new_nodes.append(n)
    root = js['nodes'][js['scenes'][0]['nodes'][0]]
    if root is not js['nodes'][-1] or 'matrix' in root: return None, ['%s/kapi_giris: kök son düğüm değil' % grp], ''
    new_nodes[-1]['name'] = root['name']
    js['scenes'][0]['nodes'] = [len(new_nodes) - 1]
    changed = []
    if grp in REPEAT:
        name, repeat = REPEAT[grp]
        tt = js['materials'][mats[name]]['pbrMetallicRoughness']['baseColorTexture']['extensions']['KHR_texture_transform']
        if any(abs(a - b) > 1e-9 for a, b in zip(tt['scale'], repeat(DEFAULT['w'], DEFAULT['h']))): return None, ['%s/kapi_giris: doku tekrarı %s' % (grp, tt['scale'])], ''
        tt['scale'] = list(repeat(w, h)); changed.append('m%d tekrarı %.3f × %.3f' % (mats[name], *tt['scale']))
    idle = sorted(set(mats.values()) - {mats[m] for g, m, _ in nodes if g is not None})
    if idle: changed.append('kullanılmayan malzeme %s' % idle)
    while len(out) % 4: out.append(0)
    js.update(nodes=new_nodes, meshes=meshes, accessors=accs, bufferViews=views, buffers=[dict(byteLength=len(out))])
    chunk = json.dumps(js, ensure_ascii=False, separators=(',', ':')).encode('utf-8'); chunk += b' ' * (-len(chunk) % 4)
    raw = struct.pack('<IIIII', 0x46546C67, 2, 28 + len(chunk) + len(out), len(chunk), 0x4E4F534A) + chunk + struct.pack('<II', len(out), 0x004E4942) + bytes(out)
    return raw, [], '%s kâhin farkı %.1e%s' % (grp, worst, '; ' + ', '.join(changed) if changed else '')
