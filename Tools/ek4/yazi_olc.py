#!/usr/bin/env python3
"""
DÜZELTİLMİŞ KOPYA (Tools/ek4/yazi_olc.py, Ek4-S14, 30 Kasım 2026): paketteki araçtan farkları
  1) satır 133: NCC kaydırması toplanır (paket çıkarıyordu; sol x ve taban 2 px kayıyordu);
  2) --karsilastir: satırlar kâğıt içinde tam/benzer metin ya da aynı yerle eşlenir, eşleşmeyen hedef satırı KALDI, hiç satır yoksa KALDI;
  3) fontlar paketin fontlar/ klasöründen;
  4) IBM Plex Mono 600 adayı (Ek5-E1a): pakette yok, projenin kendi TTF'sinden (Ek5-E1b; dosya yoksa aday atlanır).
Rev6 · Ek 4 · yazı ölçer.

Bir karedeki kâğıtları ve yazı satırlarını ölçer; tasarım karesinde "olmalı" değerini, Unity karesinde "bugün"
değerini verir. İki çıktı satır satır karşılaştırılarak yazı kabul ölçütü (konum ±2 px, punto ±0,5 px, büyük harf
yüksekliği ±1 px, aynı font/ağırlık) denetlenir.

Kullanım:
  python3 yazi_olc.py <kare.png> <cikti.json> [--kagitlar kagit.json] [--dil tur+eng] [--fontlar ../fontlar]
  python3 yazi_olc.py --karsilastir <hedef.json> <unity.json> [--rapor rapor.md]

Yöntem:
  1. Kâğıt: açık, az doygun bölgeler (ya da --kagitlar ile verilen dikdörtgenler); en küçük dönen dikdörtgen → açı.
     Kâğıt düzeltilir (açı sıfırlanır), ölçüm kâğıdın kendi pikselinde yapılır.
  2. Satır: tesseract (tur+eng, psm 3) sözcük kutuları; büyük boşlukta (≥ 2,2 × harf genişliği) parçaya bölünür.
  3. Mürekkep: parça kutusunda Otsu; arka plandan uzak sınıf mürekkeptir; mürekkep kutusu ve rengi (en koyu %35'in ortancası).
  4. Font: her aday (Courier Prime 400/700, Libre Franklin 400–800, Kalam 400/700, IBM Plex Mono 400/500/600/700,
     Big Shoulders Stencil 800) için punto = mürekkep yüksekliğinden; harf aralığı = genişlik farkı / (n − 1);
     aday yazı 4× örneklenip çizilir, ölçülen mürekkeple NCC; en iyi aday ve punto ±0,5 px ince ayar.
  5. Taban çizgisi ve sol x: aday fontun o metindeki çıkıntılarından geri hesaplanır.
"""
import sys, os, json, math, argparse, re
import numpy as np, cv2
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
# Düzeltilmiş kopya Tools/ek4/ altında: fontlar paketin kendi klasöründen
PACKAGE_FONTS = os.path.join(HERE, '..', '..', '..', 'Docs', 'UI_Rev6', 'uygulama_ek4', 'SonSalter_Rev6_Ek4', 'fontlar')
PROJECT_FONTS = os.path.join(HERE, '..', '..', 'Assets', 'Corrigible', 'Desk', 'Fonts')
FONTS = [('Courier Prime', 400, 'CourierPrime_400Regular.ttf'), ('Courier Prime', 700, 'CourierPrime_700Bold.ttf'),
         ('Libre Franklin', 400, 'LibreFranklin_400Regular.ttf'), ('Libre Franklin', 500, 'LibreFranklin_500Medium.ttf'), ('Libre Franklin', 600, 'LibreFranklin_600SemiBold.ttf'),
         ('Libre Franklin', 700, 'LibreFranklin_700Bold.ttf'), ('Libre Franklin', 800, 'LibreFranklin_800ExtraBold.ttf'),
         ('Kalam', 400, 'Kalam_400Regular.ttf'), ('Kalam', 700, 'Kalam_700Bold.ttf'),
         ('IBM Plex Mono', 400, 'IBMPlexMono_400Regular.ttf'), ('IBM Plex Mono', 500, 'IBMPlexMono_500Medium.ttf'),
         # tam yol: os.path.join(fontdir, …) onu olduğu gibi bırakır
         ('IBM Plex Mono', 600, os.path.abspath(os.path.join(PROJECT_FONTS, 'IBMPlexMono-SemiBold.ttf'))), ('IBM Plex Mono', 700, 'IBMPlexMono_700Bold.ttf'),
         ('Big Shoulders Stencil Display', 800, 'BigShouldersStencilDisplay_800ExtraBold.ttf')]
FONTS = [f for f in FONTS if not os.path.isabs(f[2]) or os.path.exists(f[2])]
_FC = {}
def font(path, px):
    k = (path, round(px * 4))
    if k not in _FC: _FC[k] = ImageFont.truetype(path, max(4, int(round(px * 4))), layout_engine=ImageFont.Layout.RAQM)
    return _FC[k]

def render(text, path, px, ls, off=(0.0, 0.0)):
    """4× örneklemeli çizim (çeyrek piksel kaydırmalı); döner: (yoğunluk 0..1 1×, ox, oy) — ox/oy: 1× görüntüde (taban sol) noktasının konumu."""
    f = font(path, px); s = 4; l, t, r, b = f.getbbox(text, anchor='ls')
    adv = None if abs(ls) < 0.05 else [f.getlength(ch) for ch in text]
    tw = (r - l) if adv is None else sum(adv) + ls * s * (len(text) - 1) + abs(l)
    W = int(tw + 48); H = int(b - t + 48)
    W += (-W) % 4; H += (-H) % 4
    im = Image.new('L', (W, H), 0); d = ImageDraw.Draw(im); bx = 20 + int(round(off[0] * s)); by = 20 - t + int(round(off[1] * s))
    if adv is None: d.text((bx - l, by), text, fill=255, font=f, anchor='ls'); ox = bx - l
    else:
        x = bx - l; ox = x
        for ch, a in zip(text, adv): d.text((x, by), ch, fill=255, font=f, anchor='ls'); x += a + ls * s
    a = np.array(im, np.float32) / 255.0
    m = a.reshape(H // s, s, W // s, s).mean((1, 3))
    return m, ox / s, by / s

def crop_ink(m, thr=0.08):
    ys, xs = np.where(m > thr)
    if not len(xs): return None, 0, 0
    return m[ys.min():ys.max() + 1, xs.min():xs.max() + 1], xs.min(), ys.min()

def ncc_shift(a, b, sh=2):
    """a: aday (kırpılmış), b: ölçülen (kırpılmış). Aynı tuvale yerleştirip ±sh px kaydırmayla en iyi NCC."""
    if a is None or b is None: return -1, (0, 0)
    H = max(a.shape[0], b.shape[0]) + 2 * sh; W = max(a.shape[1], b.shape[1]) + 2 * sh
    B = np.zeros((H, W), np.float32); B[sh:sh + b.shape[0], sh:sh + b.shape[1]] = b
    best = (-1, (0, 0))
    for dy in range(-sh, sh + 1):
        for dx in range(-sh, sh + 1):
            A = np.zeros((H, W), np.float32); y0, x0 = sh + dy, sh + dx
            if y0 < 0 or x0 < 0 or y0 + a.shape[0] > H or x0 + a.shape[1] > W: continue
            A[y0:y0 + a.shape[0], x0:x0 + a.shape[1]] = a
            u = A - A.mean(); v = B - B.mean(); d = math.sqrt((u * u).sum() * (v * v).sum())
            c = float((u * v).sum() / d) if d > 0 else -1
            if c > best[0]: best = (c, (dx, dy))
    return best

def hexs(c): return '#%02X%02X%02X' % tuple(int(v) for v in c)

def ink_of(rgb, box):
    x0, y0, x1, y1 = box; H, W = rgb.shape[:2]; x0, y0, x1, y1 = max(0, x0 - 3), max(0, y0 - 3), min(W, x1 + 3), min(H, y1 + 3)
    c = rgb[y0:y1, x0:x1].astype(np.float32)
    if c.size == 0 or min(c.shape[:2]) < 3: return None
    g = cv2.cvtColor(c.astype(np.uint8), cv2.COLOR_RGB2GRAY)
    border = np.concatenate([g[0], g[-1], g[:, 0], g[:, -1]]); bg = float(np.median(border))
    t, _ = cv2.threshold(g, 0, 255, cv2.THRESH_BINARY + cv2.THRESH_OTSU)
    dark = bg > t
    m = (g < t) if dark else (g > t)
    n, lab, st, _ = cv2.connectedComponentsWithStats(m.astype(np.uint8), 8)
    keep = np.zeros_like(m)
    for i in range(1, n):
        if st[i, cv2.CC_STAT_AREA] >= 2: keep |= lab == i
    ys, xs = np.where(keep)
    if not len(xs): return None
    px = c[keep]; lum = px.mean(1); k = max(1, int(len(px) * 0.35)); idx = np.argsort(lum)[:k] if dark else np.argsort(-lum)[:k]
    col = np.median(px[idx], 0); inkL = float(np.median(cv2.cvtColor(px[idx][None].astype(np.uint8), cv2.COLOR_RGB2GRAY)))
    inten = np.clip((bg - g) / max(1.0, bg - inkL), 0, 1) if dark else np.clip((g - bg) / max(1.0, inkL - bg), 0, 1)
    inten[~cv2.dilate(keep.astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool)] = 0
    ix0, ix1, iy0, iy1 = xs.min(), xs.max(), ys.min(), ys.max()
    sub = inten[max(0, iy0 - 1):iy1 + 2, max(0, ix0 - 1):ix1 + 2]
    # alt piksel yükseklik: satır yoğunluk profili (en dolu satıra göre) toplamı
    prof = sub.max(1); hsub = float(prof.sum() / max(1e-6, prof.max()))
    return {'kutu': [int(x0 + ix0), int(y0 + iy0), int(x0 + ix1), int(y0 + iy1)], 'maske': sub, 'ox': int(x0 + max(0, ix0 - 1)), 'oy': int(y0 + max(0, iy0 - 1)), 'hAlt': hsub,
            'renk': hexs(col), 'zemin': hexs(np.median(c.reshape(-1, 3), 0)), 'koyuMurekkep': bool(dark)}

SIZES = [12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 26, 28, 30, 32, 34, 36, 38, 40, 44, 48, 52, 56, 60, 64, 72]
def fit(text, ink, fontdir):
    meas, mx0, my0 = crop_ink(ink['maske'])
    if meas is None: return None
    ih = ink['hAlt']; iw = meas.shape[1]; n = len(text); res = []
    for fam, wt, fn in FONTS:
        p = os.path.join(fontdir, fn); m0, _, _ = render(text, p, 100, 0); c0, _, _ = crop_ink(m0, 0.3)
        if c0 is None: continue
        prof = m0.max(1); h100 = float(prof.sum() / max(1e-6, prof.max())); s_est = ih * 100 / max(1e-6, h100)
        ss = sorted(set([round(s_est * 4) / 4] + [z for z in SIZES if abs(z - s_est) <= max(1.2, s_est * 0.08)]))
        for s in ss:
            mm, _, _ = render(text, p, s, 0); cc, _, _ = crop_ink(mm)
            if cc is None: continue
            ls = (iw - cc.shape[1]) / (n - 1) if n > 1 else 0.0
            if ls < -1.0 or ls > 8: continue
            for l2 in sorted(set([round(ls * 2) / 2, math.floor(ls * 2) / 2, math.ceil(ls * 2) / 2])):
                r, bx, by = render(text, p, s, l2); cr, cx0, cy0 = crop_ink(r); sc, sh = ncc_shift(cr, meas, 1)
                res.append((sc, fam, wt, p, s, l2, (bx, by, cx0, cy0, sh, 0, 0)))
    if not res: return None
    res.sort(key=lambda z: -z[0]); top = []
    for z in res[:5]:  # ince geçiş: çeyrek piksel kaydırma yalnız en iyi beş adayda
        sc0, fam, wt, p, s, l2, _ = z; best = (-1, None)
        for ox in (0, 0.25, 0.5, 0.75):
            for oy in (0, 0.25, 0.5, 0.75):
                r, bx, by = render(text, p, s, l2, (ox, oy)); cr, cx0, cy0 = crop_ink(r); sc, sh = ncc_shift(cr, meas, 1)
                if sc > best[0]: best = (sc, (bx, by, cx0, cy0, sh, ox, oy))
        top.append((best[0], fam, wt, p, s, l2, best[1]))
    top.sort(key=lambda z: -z[0]); res = top + res[5:]; sc, fam, wt, p, s, ls, (bx, by, cx0, cy0, sh, ox, oy) = res[0]
    # taban sol noktası (kare pikselinde): ölçülen kırpığın sol üstü = ink['ox'] + mx0
    X = ink['ox'] + mx0 + sh[0] + (bx - cx0); Y = ink['oy'] + my0 + sh[1] + (by - cy0)  # düzeltme: işaret (Ek4-S14)
    return {'font': {'aile': fam, 'agirlik': wt, 'px': round(s, 2)}, 'harfAraligiPx': ls, 'solX': round(X, 1), 'taban': round(Y, 1), 'eslesme': round(sc, 3),
            'adaylar': [{'aile': z[1], 'agirlik': z[2], 'px': z[4], 'ls': z[5], 'ncc': round(z[0], 3)} for z in res[:4]]}

def papers(rgb, given=None):
    if given: return given
    hsv = cv2.cvtColor(rgb, cv2.COLOR_RGB2HSV); m = ((hsv[..., 2] > 150) & (hsv[..., 1] < 90)).astype(np.uint8) * 255
    m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8)); m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    n, lab, st, _ = cv2.connectedComponentsWithStats(m, 8); out = []
    for i in range(1, n):
        if st[i, cv2.CC_STAT_AREA] < 30000: continue
        ys, xs = np.where(lab == i); pts = np.stack([xs, ys], 1).astype(np.float32); (cx, cy), (w, h), a = cv2.minAreaRect(pts)
        if w < h and abs(a) > 45: w, h, a = h, w, a - 90
        if a > 45: a -= 90
        if a < -45: a += 90
        fill = st[i, cv2.CC_STAT_AREA] / max(1, w * h)
        out.append({'ad': 'kagit%d' % len(out), 'merkez': [round(cx, 1), round(cy, 1)], 'boyut': [round(w, 1), round(h, 1)], 'aciDerece': round(a, 2), 'doluluk': round(fill, 3), 'kutu': [int(xs.min()), int(ys.min()), int(xs.max() - xs.min() + 1), int(ys.max() - ys.min() + 1)]})
    return out

def ocr_lines(rgb, lang):
    import pytesseract
    big = cv2.resize(rgb, None, fx=2, fy=2, interpolation=cv2.INTER_CUBIC)
    d = pytesseract.image_to_data(Image.fromarray(big), lang=lang, config='--psm 3', output_type=pytesseract.Output.DICT)
    L = {}
    for i in range(len(d['text'])):
        t = d['text'][i].strip(); conf = float(d['conf'][i])
        if not t or conf < 30: continue
        k = (d['block_num'][i], d['par_num'][i], d['line_num'][i])
        L.setdefault(k, []).append({'t': t, 'x0': d['left'][i] / 2, 'y0': d['top'][i] / 2, 'x1': (d['left'][i] + d['width'][i]) / 2, 'y1': (d['top'][i] + d['height'][i]) / 2, 'c': conf})
    segs = []
    for k, ws in L.items():
        ws.sort(key=lambda w: w['x0']); cw = np.median([(w['x1'] - w['x0']) / max(1, len(w['t'])) for w in ws]); cur = [ws[0]]
        for w in ws[1:]:
            if w['x0'] - cur[-1]['x1'] > 2.2 * cw + 6: segs.append(cur); cur = [w]
            else: cur.append(w)
        segs.append(cur)
    return [{'metin': ' '.join(w['t'] for w in s), 'kutu': [int(min(w['x0'] for w in s)), int(min(w['y0'] for w in s)), int(math.ceil(max(w['x1'] for w in s))), int(math.ceil(max(w['y1'] for w in s)))],
             'guven': round(float(np.mean([w['c'] for w in s])), 1)} for s in segs]

def measure(path, out, kagit=None, lang='tur+eng', fontdir=None):
    fontdir = fontdir or PACKAGE_FONTS
    rgb = cv2.cvtColor(cv2.imread(path), cv2.COLOR_BGR2RGB); res = {'kare': os.path.basename(path), 'kagitlar': []}
    P = papers(rgb, kagit)
    for p in P:
        cx, cy = p['merkez']; w, h = p['boyut']; a = p.get('aciDerece', 0)
        M = cv2.getRotationMatrix2D((cx, cy), a, 1.0); M[0, 2] += w / 2 - cx; M[1, 2] += h / 2 - cy
        crop = cv2.warpAffine(rgb, M, (int(round(w)), int(round(h))), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE)
        rec = dict(p, satirlar=[]); rec['zeminRenk'] = hexs(np.median(crop.reshape(-1, 3), 0))
        for ln in ocr_lines(crop, lang):
            if len(ln['metin']) < 1: continue
            ink = ink_of(crop, ln['kutu'])
            if not ink: continue
            r = {'metin': ln['metin'], 'ocrGuven': ln['guven'], 'murekkepKutu': ink['kutu'], 'renk': ink['renk'], 'koyuMurekkep': ink['koyuMurekkep']}
            ft = fit(ln['metin'], ink, fontdir)
            if ft: r.update(ft)
            r['buyukHarfPx'] = ink['kutu'][3] - ink['kutu'][1] + 1
            rec['satirlar'].append(r)
        rec['satirlar'].sort(key=lambda r: (r['murekkepKutu'][1], r['murekkepKutu'][0]))
        res['kagitlar'].append(rec)
    json.dump(res, open(out, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    return res

def _norm(t):
    return ' '.join(t.replace('İ', 'i').replace('I', 'ı').lower().split())

def _sim(a, b):
    import difflib
    return difflib.SequenceMatcher(None, _norm(a), _norm(b)).ratio()

def compare(a, b, rapor=None):
    """Düzeltilmiş karşılaştırma (Ek4-S14). Satırlar yalnız aynı adlı kâğıt içinde eşlenir (ad yoksa bütün kâğıtlar):
    1) normalleştirilmiş metni aynı olan satırlardan tabana en yakını; 2) kalan hedef satırı için metin benzerliği ≥ 0,85 olan en yakını;
    3) yoksa aynı yerdeki satır (taban ±16 px, sol x ±48 px; veri satırı: metin farklı, stil ve konum karşılaştırılır). Her Unity satırı bir kez
    kullanılır. Eşleşmeyen hedef satırı KALDI'dır. Hedef ölçümünün eşleşmesi < 0,85 olan satırlar güvenilmez sayılır: yalnız stil sınıfı
    (aile, ağırlık, punto ±1) karşılaştırılır, konum sonuca girmez. Hiç satır karşılaştırılmadıysa sonuç KALDI."""
    A = json.load(open(a, encoding='utf-8')); B = json.load(open(b, encoding='utf-8'))
    L = ['# Yazı karşılaştırması (düzeltilmiş araç)', '', '| Kâğıt | Metin (hedef) | Eşleme | Hedef font | Unity font | Δx | Δtaban | Δpunto | Δharf aralığı | Durum |', '|---|---|---|---|---|---|---|---|---|---|']
    ok_all = True; compared = 0
    for pa in A['kagitlar']:
        pbs = [pb for pb in B['kagitlar'] if pb.get('ad') == pa.get('ad')] or B['kagitlar']
        cands = [rb for pb in pbs for rb in pb['satirlar'] if 'font' in rb]
        used = set()
        lines = [ra for ra in pa['satirlar'] if 'font' in ra]
        pairs = {}
        def dist(ra, rb): return abs(rb['taban'] - ra['taban']) + 0.25 * abs(rb['solX'] - ra['solX'])
        for stage in ('aynı metin', 'benzer metin', 'aynı yer'):
            for i, ra in enumerate(lines):
                if i in pairs: continue
                pool = [(j, rb) for j, rb in enumerate(cands) if j not in used]
                if stage == 'aynı metin': pool = [(j, rb) for j, rb in pool if _norm(rb['metin']) == _norm(ra['metin'])]
                elif stage == 'benzer metin': pool = [(j, rb) for j, rb in pool if _sim(ra['metin'], rb['metin']) >= 0.85]
                else: pool = [(j, rb) for j, rb in pool if abs(rb['taban'] - ra['taban']) <= 16 and abs(rb['solX'] - ra['solX']) <= 48]
                if not pool: continue
                j, rb = min(pool, key=lambda p: dist(ra, p[1]))
                used.add(j); pairs[i] = (rb, stage)
        for i, ra in enumerate(lines):
            if i not in pairs:
                ok_all = False
                L.append('| %s | %s | — | %s %d %.1f | — | — | — | — | — | KALDI (eşleşmedi) |' % (pa.get('ad', ''), ra['metin'][:40], ra['font']['aile'], ra['font']['agirlik'], ra['font']['px'])); continue
            rb, stage = pairs[i]; compared += 1
            dx = rb['solX'] - ra['solX']; dy = rb['taban'] - ra['taban']; ds = rb['font']['px'] - ra['font']['px']; dl = rb['harfAraligiPx'] - ra['harfAraligiPx']
            same = rb['font']['aile'] == ra['font']['aile'] and rb['font']['agirlik'] == ra['font']['agirlik']
            if ra.get('eslesme', 1) < 0.85:
                ok = same and abs(ds) <= 1.0; note = 'güvenilmez: stil sınıfı'
            else:
                ok = abs(dx) <= 2 and abs(dy) <= 2 and abs(ds) <= 0.5 and abs(dl) <= 0.5 and same; note = stage
            ok_all &= ok
            L.append('| %s | %s | %s | %s %d %.1f | %s %d %.1f | %+.1f | %+.1f | %+.1f | %+.1f | %s |' % (pa.get('ad', ''), ra['metin'][:40], note, ra['font']['aile'], ra['font']['agirlik'], ra['font']['px'], rb['font']['aile'], rb['font']['agirlik'], rb['font']['px'], dx, dy, ds, dl, 'geçti' if ok else 'KALDI'))
    if compared == 0: ok_all = False; L.append(''); L.append('Hiç satır karşılaştırılmadı: KALDI.')
    s = '\n'.join(L) + '\n'
    if rapor: open(rapor, 'w', encoding='utf-8').write(s)
    print(s); return ok_all

if __name__ == '__main__':
    ap = argparse.ArgumentParser(); ap.add_argument('kare', nargs='?'); ap.add_argument('cikti', nargs='?'); ap.add_argument('--kagitlar'); ap.add_argument('--dil', default='tur+eng'); ap.add_argument('--fontlar')
    ap.add_argument('--karsilastir', nargs=2); ap.add_argument('--rapor'); a = ap.parse_args()
    if a.karsilastir: sys.exit(0 if compare(*a.karsilastir, a.rapor) else 1)
    K = json.load(open(a.kagitlar, encoding='utf-8')) if a.kagitlar else None
    r = measure(a.kare, a.cikti, K, a.dil, a.fontlar)
    for p in r['kagitlar']: print(p['ad'], p.get('kutu') or (p.get('merkez'), p.get('boyut')), p.get('aciDerece'), len(p['satirlar']), 'satır')
