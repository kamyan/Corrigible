#!/usr/bin/env python3
"""Ek5-D2a, D2b, E5a, E6a, E7, E12c · tahta etiketlerinin, seçili kişi ve inceleme kartlarının, Geri al'ın, KURALLAR lejantının dokuları (PROMPT_rev6_ek5.md §3.6, §3.7; tasarımın sr7.js, sa8.js, ui7.js ve
th_celik.js çizimi).

Kullanım (proje kökünden):
  Tools/ek4-python -I -B Tools/ek5/etiket_doku.py [--cikti <klasör>] [--sina]
  Varsayılan çıktı: Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/UI. --sina dosya yazmaz, var olanlarla karşılaştırır (fark varsa çıkış 1).

Okur: raid_tokens.json › labels.ek5, rules.label (▲) ve rules.damage (kural hasarının parıltısı; Ek5-G6 düzeltmesi), hud.ek5.card.icons, hud.ek5.inspect.icons, hud.ek5.undo.icon ve hud.ek5.rules.legend.marks. Dokular textureScale (2) kat çözünürlükte, beyaz + alfa; renk RaidLabelStyle'dan. Sprite PPU'su
100 × textureScale olduğundan 1 doku px'i 1 / textureScale tuval px'idir. Kenar yumuşatma 10 × 10 alt örnekle.

Gölge ve parıltı: tuvalin shadowBlur B'si σ = B / 2 Gauss'tur. Tuval sRGB'de, Unity'nin arayüzü doğrusal uzayda karıştırır: istenen alfa
a' = 1 − (1 − α · g)^k (g kenar profili, α token alfası, k linearK). Renk alfasını RaidLabelStyle.Linear 1 − (1 − α)^k yapar; doku kalan
payı taşır: t = (1 − (1 − α · g)^k) / (1 − (1 − α)^k). Yaralı can karesinin %35 kırmızı içi de kutunun zemini üstünde doğrusal karşılığına
çevrilir (en büyük fark kırmızı kanalda; a' ondan çözülür).

Kartların ve Geri al'ın simgeleri (card_icons, inspect_icons, undo_icon; ortak linear_mask): 1080p'de bir ekran pikseli 2 × 2 doku px'inin ortalamasıdır; ortalama kaplaması c olan blok, doğrusal uzayda
tasarımın sRGB karışımını verecek c'ye ölçeklenir (zemin linearGround, mürekkep linearInk).

KURALLAR lejantının işaretleri (legend_marks) renkli dokudur: tahtadaki işaretin 36 × 26'lık kare üstünde küçüğü, ve niyet oklarının küçükleri. Onarımınkine tahtanın anahtar rozeti okunur (marks.arrow.repair.badge).

Her doku için dilim kenarı (doku px'i; .meta'daki spriteBorder) basılır. Belirlenimci; rastgelelik yok.
"""
import sys, os, io, json, math, argparse
import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TOKENS = os.path.join(ROOT, 'Assets/Corrigible/Desk/Data/Sade/raid_tokens.json')
OUT = os.path.join(ROOT, 'Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/UI')
SS = 10


def grid(w, h, scale):
    """Tuval px'i cinsinden alt örnek merkezleri (y aşağı)."""
    n = scale * SS
    xs = (np.arange(round(w * n)) + 0.5) / n
    ys = (np.arange(round(h * n)) + 0.5) / n
    return np.meshgrid(xs, ys)


def down(mask):
    h, w = mask.shape
    return mask.reshape(h // SS, SS, w // SS, SS).mean(axis=(1, 3))


def rr(x, y, x0, y0, x1, y1, r):
    """Yuvarlak köşeli dikdörtgenin işaretli uzaklığı (içeri −)."""
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    qx = np.abs(x - cx) - (x1 - x0) / 2 + r
    qy = np.abs(y - cy) - (y1 - y0) / 2 + r
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r


def icons(scale, n):
    """Makine ve bina simgeleri (sr7.js / sa8.js ICO, th_celik.js wrench): n × n tuval px'i, ortası 0; y aşağı. Anahtarın ağzı tasarımda
    destination-out ile silinir; burada saydam kalır (etiketin zemini görünür)."""
    x, y = grid(n, n, scale)
    x, y = x - n / 2, y - n / 2

    def rect(x0, y0, w, h, X=x, Y=y):
        return (X >= x0) & (X <= x0 + w) & (Y >= y0) & (Y <= y0 + h)

    def disc(cx, cy, r):
        return np.hypot(x - cx, y - cy) <= r

    def ring(cx, cy, r, lw):
        return np.abs(np.hypot(x - cx, y - cy) - r) <= lw / 2

    def seg(x0, y0, x1, y1, lw, cap='butt'):
        dx, dy = x1 - x0, y1 - y0
        L = math.hypot(dx, dy)
        u = ((x - x0) * dx + (y - y0) * dy) / L
        side = np.abs((y - y0) * dx - (x - x0) * dy) / L <= lw / 2
        if cap == 'butt':
            return side & (u >= 0) & (u <= L)
        return (side & (u >= 0) & (u <= L)) | disc(x0, y0, lw / 2) | disc(x1, y1, lw / 2)

    def frame(x0, y0, w, h, lw):
        k = lw / 2
        return rect(x0 - k, y0 - k, w + lw, h + lw) & ~((x > x0 + k) & (x < x0 + w - k) & (y > y0 + k) & (y < y0 + h - k))

    def turned(a, ty=0.0):
        """translate(0, ty); rotate(a) içindeki yerel eksenler."""
        c, s = math.cos(a), math.sin(a)
        return x * c + (y - ty) * s, -x * s + (y - ty) * c

    def poly(pts):
        """Kapalı çokgen, nonzero dolgu."""
        wind = np.zeros(x.shape, int)
        for (x0, y0), (x1, y1) in zip(pts, pts[1:] + pts[:1]):
            if y0 == y1:
                continue
            up = y1 > y0
            hit = ((y >= y0) & (y < y1)) if up else ((y >= y1) & (y < y0))
            wind += np.where(hit & (x0 + (y - y0) / (y1 - y0) * (x1 - x0) > x), 1 if up else -1, 0)
        return wind != 0

    def curve(*p):
        """Bezier (2 ya da 3. derece) örnekleri; son nokta hariç."""
        out = []
        for i in range(64):
            q, t = list(p), i / 64
            while len(q) > 1:
                q = [((1 - t) * a[0] + t * b[0], (1 - t) * a[1] + t * b[1]) for a, b in zip(q, q[1:])]
            out.append(q[0])
        return out

    def drone(dy=0.0):
        m = seg(-4, -4 + dy, 4, 4 + dy, 2.2) | seg(4, -4 + dy, -4, 4 + dy, 2.2)
        for sx in (-1, 1):
            for sy in (-1, 1):
                m = m | ring(sx * 5.5, sy * 5.5 + dy, 3.4, 2.2)
        return m

    wx, wy = turned(-0.8)
    mx, my = turned(0.75, -1)
    gear = disc(0, 0, 6.8)
    for i in range(8):
        gx, gy = turned(i * math.pi / 4)
        gear = gear | rect(-2, -10, 4, 5, gx, gy)
    ay = y - 1
    arc = (np.abs(np.hypot(x, ay) - 8) <= 1.2) & (ay >= np.abs(x))
    tip = 8 * math.sqrt(0.5)
    frost = np.zeros(x.shape, bool)
    for i in range(3):
        c, s = 9 * math.cos(i * math.pi / 3), 9 * math.sin(i * math.pi / 3)
        frost = frost | seg(-c, -s, c, s, 2.2, 'round')
    return {
        'wrench': (rect(-2.2, -2, 4.4, 12, wx, wy) | (np.hypot(wx, wy + 4) <= 6)) & ~rect(-2, -12, 4, 8, wx, wy),
        'drone': drone(),
        'mortar': rect(-3, -10, 6, 14, mx, my) | rect(-4.5, -11, 9, 3, mx, my) | rect(-8, 6, 16, 3),
        'armor': drone(-3) | rect(-9, 6, 18, 4),
        'shield': poly([(-8, -9), (8, -9)] + curve((8, 0), (8, 7), (0, 10)) + curve((0, 10), (-8, 7), (-8, 0)) + [(-8, 0)]),
        'lock': (ring(0, -3, 5, 2.4) & (y <= -3)) | rect(-7.5, -3, 15, 11),
        'copy': frame(-9, -9, 12, 12, 2.2) | rect(-3, -3, 12, 12),
        'bomb': disc(0, 2, 7.5) | rect(2, -9, 3, 5),
        'flame': poly(curve((0, -10), (9, -2), (7, 9), (0, 9)) + curve((0, 9), (-7, 9), (-9, -1), (-2, -4)) + curve((-2, -4), (-1, 0), (1, -6), (0, -10))),
        'seal': rect(-3, -9, 6, 8) | rect(-8, -2, 16, 5) | rect(-9, 5, 18, 3),
        'buffer': rect(-9, -1.5, 18, 3) | disc(-6, 0, 4.6) | disc(6, 0, 4.6) | rect(-10, -9, 2.5, 18) | rect(7.5, -9, 2.5, 18),
        'gear': gear & ~disc(0, 0, 2.6),
        'frost': frost,
        'anchor': ring(0, -8, 2.6, 2.4) | seg(0, -5.5, 0, 9, 2.4, 'round') | seg(-5, -3, 5, -3, 2.4, 'round') | arc | disc(tip, 1 + tip, 1.2) | disc(-tip, 1 + tip, 1.2),
        'crate': frame(-9, -6, 18, 12, 1.8) | seg(-9, -1, 9, -1, 1.8) | seg(-3, -6, -3, 6, 1.8) | seg(3, -6, 3, 6, 1.8),
        'civil': ring(0, 0, 8, 2.4) | seg(-5, 0, 5, 0, 2.4, 'round') | seg(0, -5, 0, 5, 2.4, 'round'),
    }


def phi(v):
    return 0.5 * (1 + np.vectorize(math.erf)(v / math.sqrt(2)))


def bake(g, alpha, k):
    return (1 - (1 - alpha * g) ** k) / (1 - (1 - alpha) ** k)


def lin(v):
    v /= 255
    return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4


def rgb(h):
    return [int(h[i:i + 2], 16) for i in (1, 3, 5)]


def build():
    root = json.load(open(TOKENS, encoding='utf-8'))
    e = root['labels']['ek5']
    S, M, t, o, d = e['textureScale'], e['edgeMarginPx'], e['tag'], e['order'], e['damage']
    out = {}

    def put(key, alpha, border=0):
        name = os.path.basename(e['unity']['sprites'][key])
        out[name] = (np.clip(np.rint(alpha * 255), 0, 255).astype(np.uint8), border)

    # Etiket: dolgu ve iki kenar. Dilim kenarı köşeyi (ve çizgiyi) içine alır, ortada 2 tuval px'i düz alan
    r, ins = t['radiusPx'], t['edgePathInsetPx']
    b = r + 1
    x, y = grid(2 * b + 2, 2 * b + 2, S)
    put('fill', down((rr(x, y, 0, 0, 2 * b + 2, 2 * b + 2, r) <= 0).astype(float)), b * S)
    b = M + r + 3
    n = 2 * b + 2
    x, y = grid(n, n, S)
    path = rr(x, y, M + ins, M + ins, n - M - ins, n - M - ins, r)
    for key, w in (('edge', t['edge'][0]), ('edgeSelected', t['edgeSel'][0])):
        put(key, down((np.abs(path) <= w / 2).astype(float)), b * S)

    # Gölgeler: etiketin (yuvarlak köşe) ve keskin kutunun; kutu kenarı dokunun shadowMarginPx içinde
    def shadow(margin, sigma, radius, alpha, k):
        b = margin + math.ceil(3 * sigma) + 1
        n = 2 * b + 2
        c = (np.arange(n * S) + 0.5) / S
        edge = phi((c - margin) / sigma) * phi((n - margin - c) / sigma)
        g = np.outer(edge, edge)
        if radius > 0:
            # Köşe yuvarlağı: aynı Gauss'u ayrık çekirdekle (ayrılamaz)
            x, y = grid(n, n, S)
            m = down((rr(x, y, margin, margin, n - margin, n - margin, radius) <= 0).astype(float))
            half = math.ceil(4 * sigma * S)
            ker = np.exp(-0.5 * (np.arange(-half, half + 1) / (sigma * S)) ** 2)
            ker /= ker.sum()
            for ax in (0, 1):
                m = np.apply_along_axis(lambda v: np.convolve(np.pad(v, half), ker, 'valid'), ax, m)
            g = m
        return bake(g, alpha, k), b * S

    sig, sa, sk = t['shadowBlurPx'] / 2, t['shadow']['alpha'], t['shadowLinearK']
    put('shadow', *shadow(t['shadowMarginPx'], sig, r, sa, sk))
    put('orderShadow', *shadow(o['shadowMarginPx'], sig, 0, sa, sk))

    # Parıltılar: kutunun gerçek boyunda, dilimsiz
    def glow(w, h, margin, sigma, alpha, k):
        def prof(size):
            c = (np.arange((size + 2 * margin) * S) + 0.5) / S
            return phi((c - margin) / sigma) * phi((size + margin - c) / sigma)
        return bake(np.outer(prof(h), prof(w)), alpha, k)

    put('orderGlow', glow(o['boxPx'], o['boxPx'], o['glowMarginPx'], o['glowBlurPx'] / 2, o['glow']['alpha'], o['glowLinearK']))
    put('damageGlow', glow(*d['boxPx'], d['glowMarginPx'], d['glowBlurPx'] / 2, d['glow']['alpha'], d['glowLinearK']))

    # Ek5-G6 düzeltmesi · kural hasarı kutusunun parıltısı (sa8.js:62 rdmg: shadowBlur rules.damage.glowBlurPx, kutu yazı + padPx × heightPx).
    # Boy sabit (heightPx), en yazıyla değişir: dikeyde kutunun gerçek profili, yatayda dilim (kenar payı + içe 3σ + 1; ortada 2 px düz).
    # Kenar payı makinenin kutusununki (damage.glowMarginPx; RaidScreenLabel aynı payla gerer). Alfa şeridin sh'si (üç ailede aynı olmalı);
    # açık, orta (Ek5-G7, Ek5-S152 (a)) ve çok koyu zemin için ayrı doku, üs rules.damage.glowLinearK.light / mid / dark (renk alfasını
    # RaidLabelStyle.Linear verir)
    rd = root['rules']['damage']
    sh = {f['sh']['alpha'] for k, f in root['rules']['family'].items() if not k.startswith('_')}
    if len(sh) != 1:
        raise SystemExit('rules.family.*.sh alfaları farklı: ' + str(sorted(sh)))
    ra, rs, rm, rh = sh.pop(), rd['glowBlurPx'] / 2, d['glowMarginPx'], rd['heightPx']
    rb = rm + math.ceil(3 * rs) + 1
    rn = 2 * rb + 2
    cx = (np.arange(rn * S) + 0.5) / S
    cy = (np.arange((rh + 2 * rm) * S) + 0.5) / S
    rg = np.outer(phi((cy - rm) / rs) * phi((rh + rm - cy) / rs), phi((np.minimum(cx, rn - cx) - rm) / rs))
    for key, k in (('ruleGlowLight', rd['glowLinearK']['light']), ('ruleGlowMid', rd['glowLinearK']['mid']), ('ruleGlowDark', rd['glowLinearK']['dark'])):
        put(key, bake(rg, ra, k), (rb * S, 0, rb * S, 0))

    # Ek5-G6 düzeltmesi · kural etiketinin ▲'i (sa8.js:36 ICO.rule): iconPx'lik karenin ortasında (∓h, +h), (0, −h) dolu üçgen
    ri, rhalf = root['rules']['label']['iconPx'], root['rules']['label']['iconHalfPx']
    x, y = grid(ri, ri, S)
    dy = y - ri / 2 + rhalf
    put('rule', down(((dy >= 0) & (dy <= 2 * rhalf) & (np.abs(x - ri / 2) <= dy / 2)).astype(float)))

    # Keskin köşeli çerçeveler
    def frame(inset, w, margin):
        b = margin + math.ceil(inset + w / 2)
        n = 2 * b + 2
        x, y = grid(n, n, S)
        dist = np.minimum(np.minimum(x, n - x), np.minimum(y, n - y)) - margin - inset
        return down((np.abs(dist) <= w / 2).astype(float)), b * S

    put('orderFrame', *frame(o['framePathInsetPx'], o['frame'][0], M))
    put('damageEdge', *frame(d['edgePathInsetPx'], d['edge'][0], M))
    pw = t['pipFrameStrokePx']
    f, fb = frame(pw / 2, pw, 0)
    put('frame', f, fb)
    bg, ai, a = rgb(t['fill'])[0], rgb(t['ai'])[0], t['woundFillAlpha']
    wa = (lin(bg + (ai - bg) * a) - lin(bg)) / (lin(ai) - lin(bg))
    put('wound', np.maximum(f, wa), fb)

    # Zırh kalkanı (sr7.js tag › armor): üstü düz, alt kenarı iki ikinci derece eğri
    w, h = t['armorPx']
    x, y = grid(w, h, S)
    y7 = y - 7  # çizimin Y'si: tepe −7, alt uç +10
    u = np.linspace(0, 1, 400)
    qx = (1 - u) ** 2 * w + 2 * u * (1 - u) * w + u ** 2 * w / 2
    qy = (1 - u) ** 2 * 1 + 2 * u * (1 - u) * 8 + u ** 2 * 10
    dx = np.abs(x - w / 2) + w / 2
    put('shield', down((y7 <= np.interp(dx, qx[::-1], qy[::-1])).astype(float)))

    # Yük çantası (ICO.brief): kulp strokeRect(−3, −7, 6, 3) 1,6 px; gövde fillRect(−7, −4, 14, 10)
    n = t['loadPx']
    x, y = grid(n, n, S)
    x, y = x - n / 2, y - n / 2
    k = np.maximum(np.abs(x) - 3, np.abs(y + 5.5) - 1.5)
    handle = np.abs(k) <= 0.8
    put('brief', down((handle | ((np.abs(x) <= 7) & (y >= -4) & (y <= 6))).astype(float)))

    # Makine simgeleri (unity.glyphs) ve bina simgeleri (sandık, sivil sunucu)
    drawn = icons(S, t['iconPx'])
    for key, path in list(e['unity']['glyphs'].items()) + [(k, e['unity']['sprites'][k]) for k in ('crate', 'civil')]:
        out[os.path.basename(path)] = (np.clip(np.rint(down(drawn[key].astype(float)) * 255), 0, 255).astype(np.uint8), 0)
    card_icons(out)
    inspect_icons(out)
    undo_icon(out)
    legend_marks(out)
    return out


def linear_mask(mask, scale, ink, ground):
    """Doku alfası (0–255): bir ekran pikseli (scale × scale doku px'i) doğrusal uzayda tasarımın sRGB karışımını verir."""
    a = down(mask.astype(float))
    h, w = a.shape
    c = a.reshape(h // scale, scale, w // scale, scale).mean(axis=(1, 3))
    lum = lambda v: 0.2126 * lin(v[0]) + 0.7152 * lin(v[1]) + 0.0722 * lin(v[2])
    g, i = np.array(rgb(ground), float), np.array(rgb(ink), float)
    want = np.array([[(lum(g + (i - g) * v) - lum(g)) / (lum(i) - lum(g)) for v in row] for row in c])
    a = a * np.kron(np.divide(want, c, out=np.ones_like(c), where=c > 0), np.ones((scale, scale)))
    return np.clip(np.rint(a * 255), 0, 255).astype(np.uint8)


def inspect_icons(out):
    """İnceleme kartı (ui7.js): başlığın anahtarı (U.wrench) ve sivil sunucusu (civ, r 9), can karelerinin arasındaki ok (k.line + k.arrowHead),
    yazı satırındaki →."""
    e = json.load(open(TOKENS, encoding='utf-8'))['hud']['ek5']['inspect']['icons']
    S = e['textureScale']

    def seg(x, y, x0, y0, x1, y1, lw):
        """Yuvarlak uçlu çizgi."""
        dx, dy = x1 - x0, y1 - y0
        u = np.clip(((x - x0) * dx + (y - y0) * dy) / (dx * dx + dy * dy), 0, 1)
        return np.hypot(x - x0 - u * dx, y - y0 - u * dy) <= lw / 2

    n = e['civil']['sizePx'][0]
    x, y = grid(n, n, S)
    x, y = x - n / 2, y - n / 2
    r, lw = 9, 2.5
    civil = (np.abs(np.hypot(x, y) - r) <= lw / 2) | seg(x, y, -0.6 * r, 0, 0.6 * r, 0, lw) | seg(x, y, 0, -0.6 * r, 0, 0.6 * r, lw)
    # Ok: çizgi +6 … +22, uç +26, kanatlar 8 px ve ±0,42 rad; kutu +atPx[0]'dan
    x, y = grid(*e['arrow']['sizePx'], S)
    x, y = x + e['arrow']['atPx'][0], y + e['arrow']['atPx'][1] + 6
    back, half = 8 * math.cos(0.42), 8 * math.sin(0.42)
    arrow = seg(x, y, 6, 0, 22, 0, 2) | ((x >= 26 - back) & (x <= 26) & (np.abs(y) <= (26 - x) * half / back))
    # Satırdaki → (tasarımda tarayıcının yedek yazı tipinden): yeri ve kenarları E2 karesinin ilk satırından ölçüldü (kutu 14 × 8, 0 sol üst)
    x, y = grid(*e['rowArrow']['sizePx'], S)
    y = np.abs(y - 4.1)
    shaft, half = (x >= 1.36) & (x <= 10.4) & (y <= 0.44), 2.64
    k = y / half
    row = shaft | ((y <= half) & (x >= 10.19 + (8.69 - 10.19) * k) & (x <= 12.35 + (8.69 - 12.35) * k))
    for key, mask in (('wrench', icons(S, e['wrench']['sizePx'][0])['wrench']), ('civil', civil), ('arrow', arrow), ('rowArrow', row)):
        out[os.path.basename(e['unity'][key])] = (linear_mask(mask, S, e[key]['linearInk'], e[key]['linearGround']), 0)


def undo_icon(out):
    """Geri al'ın oku (ui7.js; kutunun içinde: çizgi (4, 5)–(20, 5), yay ortası (20, 12), ok ucu (2, 5)): 2,5 px çizgi (uçları yuvarlak), sağda yarım daire
    r 7 (uçları dik), ok ucu 9 px ve ±0,42 rad."""
    e = json.load(open(TOKENS, encoding='utf-8'))['hud']['ek5']['undo']['icon']
    x, y = grid(*e['sizePx'], e['textureScale'])
    y = y - 5
    back, half = 9 * math.cos(0.42), 9 * math.sin(0.42)
    line = np.hypot(x - np.clip(x, 4, 20), y) <= 1.25
    arc = (np.abs(np.hypot(x - 20, y - 7) - 7) <= 1.25) & (x >= 20)
    head = (x >= 2) & (x <= 2 + back) & (np.abs(y) <= (x - 2) * half / back)
    out[os.path.basename(e['unity'])] = (linear_mask(line | arc | head, e['textureScale'], e['linearInk'], e['linearGround']), 0)


def card_icons(out):
    """Seçili kişi kartı (ui7.js): satırların ↗ ⚡ ▣ simgeleri, yükün sandığı, zırh kalkanı. ↗ ⚡ ▣ tasarımda tarayıcının yedek yazı tipinden
    gelir; yerleri ve kenarları R02'nin kaplamasından ölçüldü (kutu: satır simgesinin 20 × 20'si, 0 sol üst, y aşağı)."""
    card = json.load(open(TOKENS, encoding='utf-8'))['hud']['ek5']['card']
    e = card['icons']
    S = e['textureScale']

    def box(x, y, x0, y0, x1, y1):
        return (x >= x0) & (x <= x1) & (y >= y0) & (y <= y1)

    def inside(x, y, pts):
        """Çokgen, çift-tek kuralı."""
        hit = np.zeros(x.shape, bool)
        for (x0, y0), (x1, y1) in zip(pts, pts[1:] + pts[:1]):
            if y0 != y1:
                hit ^= ((y >= min(y0, y1)) & (y < max(y0, y1))) & (x < x0 + (y - y0) / (y1 - y0) * (x1 - x0))
        return hit

    def near(x, y, line):
        """Kırık çizgiye uzaklık."""
        d = np.full(x.shape, 1e9)
        for (x0, y0), (x1, y1) in zip(line, line[1:]):
            dx, dy = x1 - x0, y1 - y0
            u = np.clip(((x - x0) * dx + (y - y0) * dy) / (dx * dx + dy * dy), 0, 1)
            d = np.minimum(d, np.hypot(x - x0 - u * dx, y - y0 - u * dy))
        return d

    def put(key, mask, ink, rgb_=None):
        a = linear_mask(mask, S, ink, e['linearGround'])
        if rgb_ is not None:
            a = np.dstack([np.clip(np.rint(rgb_), 0, 255).astype(np.uint8), a])
        out[os.path.basename(e['unity'][key])] = (a, 0)

    # ↗: üst ve sağ çubuk, 45° gövde
    x, y = grid(*card['row']['icon']['sizePx'], S)
    along, across = (x - y) / math.sqrt(2), (x + y - 19.86) / math.sqrt(2)
    put('move', box(x, y, 7, 5.47, 14.36, 7.27) | box(x, y, 12.52, 5.47, 14.36, 12.77) | ((np.abs(across) <= 0.99) & (along >= -5.42) & (along <= 3.8)), e['linearInk'])
    # ▣: çerçeve ve dolu iç kare
    put('gear', (box(x, y, 4.06, 4, 16.1, 16.27) & ~box(x, y, 5.5, 5.53, 14.56, 14.5)) | box(x, y, 6.06, 6, 14, 14), e['linearInk'])
    # ⚡: sol kenarlar açık, sağ kenarlar koyu sarı
    tip, left, notch, foot, right, bay = (15.58, -0.13), (3.12, 10.11), (9.15, 10.18), (4.46, 18.29), (16.93, 7.57), (11.09, 7.38)
    bolt = e['bolt']
    color = np.empty(x.shape + (3,))
    color[:] = rgb(bolt['fill'])
    for edge, key in (([tip, bay], 'dark'), ([right, foot], 'dark'), ([tip, left], 'light'), ([notch, foot], 'light')):
        k = np.clip(1 - near(x, y, edge) / bolt['edgePx'], 0, 1)[..., None]
        color = color * (1 - k) + np.array(rgb(bolt[key])) * k
    put('ability', inside(x, y, [tip, left, notch, foot, right, bay]), bolt['fill'], np.dstack([down(color[..., i]) for i in range(3)]))

    # Sandık (brief, s = 15): kulp strokeRect 1,8 px, gövde fillRect
    s, d = 15, 1.8 / 2
    x, y = grid(*card['load']['iconPx'], S)
    x, y = x - 2, y - 4
    hx, hy, hw, hh = s * 0.32, 0, s * 0.36, s * 0.2
    handle = box(x, y, hx - d, hy - d, hx + hw + d, hy + hh + d) & ~box(x, y, hx + d, hy + d, hx + hw - d, hy + hh - d)
    put('brief', handle | box(x, y, 0, s * 0.2, s, s * 0.82), e['brief']['linearInk'])

    # Zırh kalkanı (shield, s = 14): alt kenarı iki ikinci derece eğri
    s = 14
    x, y = grid(*card['pips']['shield']['sizePx'], S)
    x, y = x - 2, y - 2
    u = np.linspace(0, 1, 400)
    qx, qy = (1 - u) ** 2 * s + 2 * u * (1 - u) * s + u ** 2 * s / 2, (1 - u) ** 2 * s * 0.55 + 2 * u * (1 - u) * s * 1.05 + u ** 2 * s * 1.2
    dx = np.abs(x - s / 2) + s / 2
    put('shield', (y >= 0) & (dx <= s) & (y <= np.interp(dx, qx[::-1], qy[::-1])), e['linearInk'])


def legend_marks(out):
    """KURALLAR lejantı (Ek5-E12c): tahtadaki işaretlerin küçüğü. Kare işaretleri zemin baklavasının üstünde; u ve v karenin iki ekseni (ekranda ↘ ve ↙),
    kenar payları ekran px'i. Oklar RaidIntentLayer'ın oku (intents.ek5 × arrow.scale); onarımınki 3B okun kesik çizgisi ve rozeti."""
    t = json.load(open(TOKENS, encoding='utf-8'))
    m, intents, box = t['hud']['ek5']['rules']['legend']['marks'], t['intents']['ek5'], t['labels']['ek5']
    S = m['textureScale']
    ground = np.array(rgb(m['linearGround']), float)

    def put(key, w, h, layers):
        """layers: (maske, renk ya da renkli resim, alfa), alttan üste; sRGB'de karışır, örtme kenarı zeminin üstünde doğrusal karşılığına çevrilir."""
        shape = (round(h * S * SS), round(w * S * SS))
        color, cover = np.zeros(shape + (3,)), np.zeros(shape)
        for mask, ink, alpha in layers:
            a = mask * alpha
            total = a + cover * (1 - a)
            color = np.where(total[..., None] > 0, ((ink if isinstance(ink, np.ndarray) else np.array(rgb(ink), float)) * a[..., None] + color * (cover * (1 - a))[..., None]) / np.where(total > 0, total, 1)[..., None], color)
            cover = total
        a = down(cover)
        c = np.dstack([down(color[..., i] * cover) for i in range(3)]) / np.where(a > 0, a, 1)[..., None]
        lum = lambda v: 0.2126 * lin(v[0]) + 0.7152 * lin(v[1]) + 0.0722 * lin(v[2])
        for i, j in zip(*np.nonzero((a > 0) & (a < 1))):
            span = lum(c[i, j]) - lum(ground)
            if abs(span) > 1e-4:
                a[i, j] = min(1, max(0, (lum(ground + (c[i, j] - ground) * a[i, j]) - lum(ground)) / span))
        out[os.path.basename(m['unity'][key])] = (np.clip(np.rint(np.dstack([c, a * 255])), 0, 255).astype(np.uint8), 0)

    w, h = m['tile']['sizePx']
    x, y = grid(w, h, S)
    x, y = x - w / 2, y - h / 2
    u, v = x / (w / 2) + y / (h / 2), y / (h / 2) - x / (w / 2)
    side = w * h / 2 / math.hypot(w, h)
    tile = (np.abs(u) <= 1) & (np.abs(v) <= 1)
    inset = np.minimum(1 - np.abs(u), 1 - np.abs(v)) * side
    floor = (tile, m['tile']['floor'], 1)

    def band(e):
        return tile & (inset >= e[0]) & (inset <= e[0] + e[1])

    def tone(c):
        return c['hex'], c['alpha']

    def square(key, edge):
        e = m[key]
        layers = [floor]
        inside = tile & (inset >= e['edgePx'][0])
        if 'fill' in e:
            layers.append((inside, *tone(e['fill'])))
        if 'hatch' in e:
            step, width = e['hatchPx']
            layers.append((tile & (inset >= sum(e['edgePx'])) & (np.abs((x + step / 2) % step - step / 2) <= width / 2), *tone(e['hatch'])))
        put(key, w, h, layers + [(edge, *tone(e['edge']))])

    along = np.where(np.abs(u) > np.abs(v), v, u)
    square('move', band(m['move']['edgePx']))
    square('hit', band(m['hit']['edgePx']))
    arm = 1 - 2 * m['target']['arm']
    square('target', band(m['target']['edgePx']) & (np.abs(along) >= arm))
    n = m['arrival']['dashes']
    square('arrival', band(m['arrival']['edgePx']) & (((along + 1) / 2 * (n - 0.5)) % 1 <= 0.5))

    # Uyanma: halka, kesik iç daire, sekiz ışın ve iğne (marks.wake'in oranları; birim = karenin kenarı)
    k, e = t['marks']['wake'], m['wake']
    r, angle = np.hypot(u, v) / 2, np.arctan2(v, u)
    half = e['ringPx'] / 2 / (2 * side)
    ring = np.abs(r - k['ringRadiusUnits']) <= half
    inner = (np.abs(r - k['innerDashedRadius']) <= half * 0.8) & ((angle / (2 * math.pi) * 8) % 1 <= 0.5)
    turn = (angle + math.pi / 8) % (math.pi / 4) - math.pi / 8
    rays = (r >= k['rays']['fromUnits']) & (r <= k['rays']['toUnits']) & (np.abs(turn) * r <= half)
    needle = (np.abs(x) <= 0.5) & (y >= -5) & (y <= 0)
    put('wake', w, h, [floor, (ring | inner | rays, e['ring'], 1), (needle, e['needle'], 1), (np.hypot(x, y + 5.5) <= 1.8, e['dot'], 1)])

    # Kanal: sarı siyah kenar, dibinde iki kablo ve boru (v boyunca uzanır)
    e = m['channel']
    edge = tile & (inset <= e['edgePx'])
    ticks = edge & ((along * side) % 1.6 <= 0.45)
    pit = tile & ~edge

    def line(at, width):
        return pit & (np.abs(u - at) * side <= width / 2)
    put('channel', w, h, [(tile, e['floor'], 1), (line(0.02, 2.2), e['pipe'], 1), (line(-0.4, 1.4) | line(0.44, 1.4), e['cable'], 1), (edge, e['edge'], 1), (ticks, e['tick'], 1)])

    # Sıra kutusu: keskin köşeli, çerçevesi kutunun kenarında
    w, h = m['order']['sizePx']
    f = m['order']['framePx']
    x, y = grid(w, h, S)
    out_, in_ = np.ones(x.shape, bool), (x > f) & (x < w - f) & (y > f) & (y < h - f)
    put('order', w, h, [(out_, box['order']['frame'][1], 1), (in_, box['tag']['fill'], 1)])

    # Oklar soldan sağa
    e = m['arrow']
    w, h = e['sizePx']
    k = e['scale']
    x, y = grid(w, h, S)
    y = y - h / 2
    a = intents['headAngleRad']

    def head(tip, size):
        back = size * math.cos(a)
        return (x <= tip) & (x >= tip - back) & (np.abs(y) <= (tip - x) * math.tan(a))

    def stroke(x0, x1, width):
        return np.hypot(x - np.clip(x, x0, x1), y) <= width / 2
    for key in ('attack', 'shield'):
        i = intents[key]
        tip, size = w - 1, i['headPx'] * k
        end = tip - i['headLeadPx'] * k
        start = i['under'][0] * k / 2 + 1
        put(key, w, h, [(stroke(start, end, i['under'][0] * k), i['under'][1], i['underAlpha']), (stroke(start, end, i['line'][0] * k) | head(tip, size), i['line'][1], 1)])
    i = intents['copy']
    tip = w - 1
    outer, inner = i['dotOuterPx'] * k, i['dotInnerPx'] * k
    end = tip - i['headLeadPx'][0] * k
    dots = np.arange(outer + 1, end, i['dotStepPx'] * k)
    near = np.min([np.hypot(x - c, y) for c in dots], axis=0)
    put('copy', w, h, [(near <= outer, i['under'], 1), (near <= inner, i['color'], 1), (head(tip, i['headPx'][0] * k), i['under'], 1),
                       (head(tip - (i['headLeadPx'][0] - i['headLeadPx'][1]) * k, i['headPx'][1] * k), i['color'], 1)])
    # Onarım: kesik çizgi, uç ve ortada anahtar rozeti (tahtadaki rozetin kendisi)
    i = e['repair']
    on, off = i['dashPx']
    tip = w - 1
    dash = (x >= 1) & (x <= tip - i['headPx'] * 0.8) & (np.abs(y) <= i['linePx'] / 2) & ((x - 1) % (on + off) <= on)
    side = round(i['badgePx'] * S * SS)
    badge = np.asarray(Image.open(i['badge']).convert('RGBA').resize((side, side), Image.LANCZOS), float)
    at = ((h - i['badgePx']) / 2, i['badgeXPx'] - i['badgePx'] / 2)
    top, left = (round(v * S * SS) for v in at)
    ink, cover = np.zeros(x.shape + (3,)), np.zeros(x.shape)
    ink[top:top + side, left:left + side] = badge[..., :3]
    cover[top:top + side, left:left + side] = badge[..., 3] / 255
    put('repair', w, h, [(dash | head(tip, i['headPx']), i['color'], 1), (cover, ink, 1)])

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--cikti', default=OUT)
    ap.add_argument('--sina', action='store_true')
    a = ap.parse_args()
    bad = 0
    for name, (alpha, border) in build().items():
        h, w = alpha.shape[:2]
        im = np.full((h, w, 4), 255, np.uint8)
        im[..., 3 if alpha.ndim == 2 else slice(None)] = alpha
        path = os.path.join(a.cikti, name)
        same = os.path.exists(path) and np.array_equal(np.asarray(Image.open(path).convert('RGBA')), im)
        if not a.sina and not same:
            os.makedirs(a.cikti, exist_ok=True)
            buf = io.BytesIO()
            Image.fromarray(im).save(buf, 'PNG', optimize=True)
            open(path, 'wb').write(buf.getvalue())
        bad += a.sina and not same
        print(f'{name} {w}x{h} dilim {border} {"aynı" if same else "FARKLI" if a.sina else "yazıldı"}')
    sys.exit(1 if bad else 0)


if __name__ == '__main__':
    main()
