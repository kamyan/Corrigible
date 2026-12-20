#!/usr/bin/env python3
"""Ek 4 · E3 adım 11.11b: K4 vardiya panosunun pano lambası (BoardLamp) için çerez ve K4 ışık ölçümü (plan §12 11.11b; k4.md §6).

Alt komutlar (proje kökünden; Python yalnız Tools/ek4-python -I):
  olc <kare.png> [--hedef H] [--cikti rapor.md]
      K4 ışık ölçütleri: mantar L* haritası (120 px hücre; maske hedefin mantar pikselleri: HSV ton 6–20, doyma > 95, 8 < L* < 62, k4.md §1),
      hedefe ± 3 L* tutan hücre sayısı; L* 50–55 bandında mantarın C*'ı (hedef 36,8 ± 2); çerçeve dışı ızgara noktaları (e3_prob'un 5 × 5'i,
      9 × 9 ortanca: N11/N21/N41/N51/N15/N25 ≤ 6, N35/N45/N55 ≤ 15); bütün kare ortalama L*, b* (teleks şeridi y ≥ 1015 dışında; hedef 47,7 / 15,2).
  cerez --taban <kare> --sonuk <kare> --geo <geo.json> --cikti <çerez.png> [--hedef H] [--hucre 40] [--sigma 70] [--boyut 256] [--siddet S]
      Ölçülerek kalibre edilen çerez (planın "hedef mantar L* haritası → doğrusal → lambanın düşüşüne bölünür"ünün ölçümlü biçimi): düz
      çerezli (beyaz) lamba ile çekilmiş kare (taban) ve lamba sönükken çekilmiş kare (sönük) aynı mantar piksellerinde ölçülür; hücre başına
      gereken lamba katkısı oranı r = (Y_hedef − Y_sönük) / (Y_taban − Y_sönük) (cos θ / r², spot düşüşü ve mantarın yansıtması ölçüde
      kendiliğinden içeride). Hücreler K4 kamerasının ışınıyla pano düzlemine (pano mm'si) taşınır; alan Gauss ağırlıklı ortalamayla
      (sigma mm) yumuşatılıp bütün panoya yayılır, çerçevenin dış kenarından dışarıda yumuşakça sıfıra iner. Çerez dokusunun her teksel'i
      lambanın ışık uzayında (u sağ +x, v yukarı +y; tan(koni/2) ölçekli) pano düzlemine izdüşürülür ve alanın değerini alır. Çıktı 256² gri RGB
      PNG (Unity'de sRGB kapalı, Clamp, mip yok); en büyük değer 1'e ölçeklenir ve gereken lamba şiddeti çarpanı (taban şiddeti × en büyük r)
      raporlanır; --siddet verilirse şiddet değişmez, çerez alan × taban şiddeti / şiddet olur (1'de kırpılır; E4 adım 8 düzeltmesi: mantar
      ince çerçeveyle yeniden kalibre edilirken poz tarifi ve tokenlar aynı kalsın). Belirlenimci. Uyarı: pano düzleminin önüne çıkan nesneler (HURDA kutusu ~15 cm) çerezin pano dışı (0) bölgesine düşebilir.
  kutu --cerez <var olan.png> --geo <geo.json> --kutu <kutu.json> --taban <kare> --sonuk <kare> --simdi <kare> --siddet S --cikti <çerez.png>
       [--kirp mm] [--kirp-alt mm] [--carpan k] [--tablo]
      (11c düzeltmesi) Var olan çerezin yalnız ışını HURDA kutusuna (gövde ve kapak ayrı kutular) çarpan tekselleri: ön ve sol yüz hedefin ön
      yüzünden ölçülen alanla (log r'ye 2. derece polinom), kapak üstü ortanca oranla; öbür teksel bayt bayt aynı (cmd_kutu'nun belgesi).
  kalem --cerez <var olan.png> --geo <geo.json> --kalem <kalem.json> --deger V --cikti <çerez.png> [--kirp mm] [--kirp-alt mm] [--kirp-ust mm]
       [--ust-kat k] [--kutu <kutu.json>]
      (E4 adım 8c) Var olan çerezin yalnız ışını HURDA'nın kalemliğine (board.k4.hurda.cup: dikey silindir, merkez, Ø, h) çarpan teksellerini
      max(eski, V) yapar (üst ağızda max(eski, V × k)); kutuya (--kutu: gövde ve kapak) önce çarpan teksel atlanır; öbür teksel bayt bayt aynı.
      --kirp silindirin yarıçapını, --kirp-alt altını, --kirp-ust üstünü içeri çeker (yumuşak gölge ve bilinear süzgeç kenar tekselinden duvara
      ışık sızdırmasın). V ölçülerek seçilir (gövde L* 20 ± 5).
geo.json (Unity'den, model yereli metre): {"camera": {"pos", "right", "up", "fwd", "fovV", "w", "h"}, "light": {"pos", "right", "up", "fwd",
"spotAngle", "intensity"}, "faceZ", "innerLeft", "innerTop", "frameMm": [x0, y0, x1, y1]}.
"""
import sys, os, json, argparse, math
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from fark_haritasi import srgb_to_lab  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HERE))
BASE = os.path.dirname(ROOT)  # Docs projenin yanında (../Docs), git deposunun dışında
HEDEF = os.path.join(BASE, 'Docs', 'UI_Rev6', 'uygulama_ek4', 'SonSalter_Rev6_Ek4', 'hedef', 'K4.png')
XS = [160, 560, 960, 1360, 1760]; YS = [120, 330, 540, 750, 960]
DARK6 = ['N11', 'N21', 'N41', 'N51', 'N15', 'N25']; DARK15 = ['N35', 'N45', 'N55']


def rgb(p): return np.asarray(Image.open(p).convert('RGB')).astype(np.float64)


def lab_of(img):
    return srgb_to_lab(img.reshape(-1, 3)).reshape(img.shape)


def hsv_of(img):
    """OpenCV ölçeğinde HSV (H 0–180, S 0–255): k4.md §1'in maskesi."""
    r, g, b = img[..., 0] / 255, img[..., 1] / 255, img[..., 2] / 255
    mx = np.max(img, -1) / 255; mn = np.min(img, -1) / 255; d = mx - mn
    h = np.zeros_like(mx)
    m = d > 1e-9
    rr = m & (mx == r); gg = m & (mx == g) & ~rr; bb = m & ~rr & ~gg
    h[rr] = (60 * ((g - b)[rr] / d[rr])) % 360
    h[gg] = 60 * ((b - r)[gg] / d[gg]) + 120
    h[bb] = 60 * ((r - g)[bb] / d[bb]) + 240
    s = np.where(mx > 0, d / np.maximum(mx, 1e-9), 0)
    return h / 2, s * 255


def cork_mask(img, lab):
    h, s = hsv_of(img)
    L = lab[..., 0]
    return (h >= 6) & (h <= 20) & (s > 95) & (L < 62) & (L > 8)


def Ylin(L):
    L = np.asarray(L, dtype=np.float64)
    return np.where(L > 8, ((L + 16) / 116) ** 3, L / 903.3)


def grid_cells(mask, vals, step, min_frac=0.15):
    out = {}
    H, W = mask.shape
    for y in range(step // 2, H, step):
        for x in range(step // 2, W, step):
            m = mask[max(0, y - step // 2):y + step // 2, max(0, x - step // 2):x + step // 2]
            if m.sum() < min_frac * m.size: continue
            out[(x, y)] = [float(np.median(v[max(0, y - step // 2):y + step // 2, max(0, x - step // 2):x + step // 2][m])) for v in vals]
    return out


def cmd_olc(a):
    T = rgb(a.hedef); U = rgb(a.kare)
    lt, lu = lab_of(T), lab_of(U)
    M = cork_mask(T, lt)
    cells = grid_cells(M, [lt[..., 0], lu[..., 0]], 120)
    ok = sum(1 for v in cells.values() if abs(v[1] - v[0]) <= 3)
    lines = ['# K4 ışık ölçümü · ' + os.path.basename(a.kare), '',
             '## Mantar L* haritası (120 px hücre; hedef / Unity / Δ)', '',
             'Hedefe ± 3 L* tutan hücre: **%d / %d**' % (ok, len(cells)), '']
    xs = sorted({k[0] for k in cells}); ys = sorted({k[1] for k in cells})
    lines.append('| y \\ x | ' + ' | '.join(str(x) for x in xs) + ' |')
    lines.append('|---' * (len(xs) + 1) + '|')
    for y in ys:
        row = []
        for x in xs:
            v = cells.get((x, y))
            row.append('.' if v is None else '%.0f/%.0f (%+.0f)' % (v[0], v[1], v[1] - v[0]))
        lines.append('| %d | ' % y + ' | '.join(row) + ' |')
    # C* bandı: hedefin mantar pikselleri; hedefte ve Unity'de L* 50–55
    Ct = np.hypot(lt[..., 1], lt[..., 2]); Cu = np.hypot(lu[..., 1], lu[..., 2])
    bt = M & (lt[..., 0] >= 50) & (lt[..., 0] <= 55); bu = M & (lu[..., 0] >= 50) & (lu[..., 0] <= 55)
    ct = float(Ct[bt].mean()) if bt.any() else float('nan'); cu = float(Cu[bu].mean()) if bu.any() else float('nan')
    lines += ['', '## C* (mantar, L* 50–55)', '', 'hedef %.1f (%d px) · Unity %.1f (%d px) · ölçüt 36,8 ± 2: **%s**' % (
        ct, int(bt.sum()), cu, int(bu.sum()), 'geçti' if abs(cu - 36.8) <= 2 else 'KALDI')]
    # Izgara
    lines += ['', '## Çerçeve dışı ızgara (9 × 9 ortanca L*)', '', '| N | x,y | hedef | Unity | sınır | sonuç |', '|---|---|---|---|---|---|']
    for name in DARK6 + DARK15:
        r, c = int(name[1]), int(name[2]); x, y = XS[c - 1], YS[r - 1]
        t = float(np.median(lt[y - 4:y + 5, x - 4:x + 5, 0])); u = float(np.median(lu[y - 4:y + 5, x - 4:x + 5, 0]))
        lim = 6 if name in DARK6 else 15
        lines.append('| %s | %d,%d | %.1f | %.1f | ≤ %d | %s |' % (name, x, y, t, u, lim, 'geçti' if u <= lim else 'KALDI'))
    # Bütün kare
    sel = np.ones(lt.shape[:2], bool); sel[1015:, :] = False
    mt = lt[sel].mean(0); mu = lu[sel].mean(0)
    ft = lt.reshape(-1, 3).mean(0); fu = lu.reshape(-1, 3).mean(0)
    lines += ['', '## Bütün kare', '',
              'teleks dışı (y < 1015): hedef L* %.1f b* %.1f · Unity L* %.1f b* %.1f' % (mt[0], mt[2], mu[0], mu[2]),
              'bütün kare: hedef L* %.1f b* %.1f · Unity L* %.1f b* %.1f · ölçüt (plan) 47,7 ± 1,5 / 15,2 ± 1,5: L* %s, b* %s' % (
                  ft[0], ft[2], fu[0], fu[2], 'geçti' if abs(fu[0] - 47.7) <= 1.5 else 'KALDI', 'geçti' if abs(fu[2] - 15.2) <= 1.5 else 'KALDI')]
    text = '\n'.join(lines) + '\n'
    if a.cikti:
        with open(a.cikti, 'w', encoding='utf-8') as f: f.write(text)
        with open(os.path.splitext(a.cikti)[0] + '.json', 'w', encoding='utf-8') as f:
            json.dump({'corkOk': ok, 'corkN': len(cells), 'cStar': cu, 'frameL': float(fu[0]), 'frameB': float(fu[2]),
                       'cells': {'%d,%d' % k: v for k, v in cells.items()}}, f, ensure_ascii=False, indent=1)
    print(text)


def v3(a): return np.array(a, dtype=np.float64)


def cmd_cerez(a):
    G = json.load(open(a.geo, encoding='utf-8'))
    T = rgb(a.hedef); Bf = rgb(a.taban); Of = rgb(a.sonuk)
    lt, lb, lo = lab_of(T), lab_of(Bf), lab_of(Of)
    M = cork_mask(T, lt)
    cells = grid_cells(M, [lt[..., 0], lb[..., 0], lo[..., 0]], a.hucre, 0.3)
    cam = G['camera']; W, H = cam['w'], cam['h']
    f = (H / 2) / math.tan(math.radians(cam['fovV']) / 2)
    cp, cr, cu, cf = v3(cam['pos']), v3(cam['right']), v3(cam['up']), v3(cam['fwd'])
    fz = G['faceZ']; il, it = G['innerLeft'], G['innerTop']

    def board_mm(px, py):
        d = cf + cr * ((px - W / 2) / f) + cu * ((H / 2 - py) / f)
        t = (fz - cp[2]) / d[2]
        p = cp + d * t
        return (p[0] - il) * 1000, (it - p[1]) * 1000

    x0, y0, x1, y1 = G['frameMm']
    papers = [tuple(r) for r in G.get('papersMm', [])]
    m = a.pay

    def on_paper(q):
        return any(r[0] - m <= q[0] <= r[2] + m and r[1] - m <= q[1] <= r[3] + m for r in papers)

    # Yineleme (--onceki-cerez): taban karesi o çerezle çekildiyse hücrenin oranı o çerezin hücredeki değeriyle çarpılır (lambanın katkısı
    # şiddet × çerez ile doğrusal; ton eşlemenin doğrusal olmayan payı her turda küçülür)
    L0 = G['light']; lp0, lr0, lu0, lf0 = v3(L0['pos']), v3(L0['right']), v3(L0['up']), v3(L0['fwd'])
    tn0 = math.tan(math.radians(L0['spotAngle']) / 2)
    old = np.asarray(Image.open(a.onceki_cerez).convert('L')).astype(np.float64)[::-1] / 255.0 if a.onceki_cerez else None

    def old_at(q):
        if old is None: return 1.0
        p3 = np.array([il + q[0] / 1000, it - q[1] / 1000, fz]) - lp0
        zl = p3 @ lf0
        if zl <= 0: return 0.0
        u = (p3 @ lr0) / zl / tn0 * 0.5 + 0.5; v = (p3 @ lu0) / zl / tn0 * 0.5 + 0.5
        n = old.shape[0]
        return float(old[min(n - 1, max(0, int(v * n))), min(n - 1, max(0, int(u * n)))])

    pts, vals = [], []
    skipped = 0
    for (x, y), (t, b, o) in cells.items():
        q = board_mm(x, y)
        # Kâğıt, bant, klasör, kutu ve defterin üstündeki hücreler (hedefte mantar renginde olsa da) ve teleks şeridi ölçülmez
        if y >= 1000 or on_paper(q): skipped += 1; continue
        yt, yb, yo = Ylin(t), Ylin(b), Ylin(o)
        # Lambanın katkısı ölçülemeyecek kadar küçükse (gölge, lambanın konisi dışı) hücre atlanır: oran gürültüye bölünürdü
        if yb - yo < max(a.esik, 0.25 * yb): continue
        pts.append(q); vals.append(max(0.0, (yt - yo) / (yb - yo)) * old_at(q))
    wts = [1.0] * len(vals)
    # İsteğe bağlı: kâğıtların üstündeki hücreler de (bütün pikseller; kâğıdın yansıtması tasarımınkine yakınsa oran doğrudur) --kagit-agirlik ile
    if a.kagit_agirlik > 0:
        allm = np.ones(M.shape, bool)
        allc = grid_cells(allm, [lt[..., 0], lb[..., 0], lo[..., 0]], a.hucre, 0.5)
        for (x, y), (t, b, o) in allc.items():
            q = board_mm(x, y)
            if y >= 1000 or not on_paper(q): continue
            if not (x0 <= q[0] <= x1 and y0 <= q[1] <= y1): continue
            yt, yb, yo = Ylin(t), Ylin(b), Ylin(o)
            if yb - yo < max(a.esik, 0.25 * yb): continue
            pts.append(q); vals.append(max(0.0, (yt - yo) / (yb - yo)) * old_at(q)); wts.append(a.kagit_agirlik)
    pts = np.array(pts); vals = np.array(vals); wts = np.array(wts)
    sig = a.sigma

    # Alan modeli: --model gauss (Gauss ağırlıklı ortalama, sigma mm) ya da poly<n> (log r'ye n. dereceden iki değişkenli polinom; seyrek
    # mantar hücrelerinin arasındaki kâğıtlarda yerel sapma üretmez). Değer [P2, P98] aralığına kırpılır (uçlarda taşmasın).
    lo_r, hi_r = np.percentile(vals, 2), np.percentile(vals, 98)
    if a.model.startswith('poly'):
        deg = int(a.model[4:] or 3)
        cx, cy, sc = 680.0, 450.0, 700.0
        terms = [(i, j) for i in range(deg + 1) for j in range(deg + 1 - i)]
        def design(q): return np.stack([((q[:, 0] - cx) / sc) ** i * ((q[:, 1] - cy) / sc) ** j for i, j in terms], -1)
        A = design(pts); yv = np.log(np.clip(vals, 1e-3, None))
        coef, *_ = np.linalg.lstsq(A, yv, rcond=None)
        resid = yv - A @ coef
        print(json.dumps({'model': a.model, 'residRms': float(np.sqrt((resid ** 2).mean()))}))
    def field(q):
        if a.model.startswith('poly'):
            v = np.clip(np.exp(design(q) @ coef), lo_r, hi_r)
        else:
            d2 = ((pts[None, :, :] - q[:, None, :]) ** 2).sum(-1)
            w = np.exp(-d2 / (2 * sig * sig)) * wts[None, :] + 1e-12
            v = (w * vals[None, :]).sum(1) / w.sum(1)
        # Çerçevenin dış kenarından dışarı yumuşak düşüş (soft mm)
        dx = np.maximum(np.maximum(x0 - q[:, 0], q[:, 0] - x1), 0); dy = np.maximum(np.maximum(y0 - q[:, 1], q[:, 1] - y1), 0)
        out = np.hypot(dx, dy)
        return v * np.clip(1 - out / a.yumusak, 0, 1)

    L = G['light']; lp, lr, lu_, lf = v3(L['pos']), v3(L['right']), v3(L['up']), v3(L['fwd'])
    tn = math.tan(math.radians(L['spotAngle']) / 2)
    N = a.boyut
    us = (np.arange(N) + 0.5) / N
    U_, V_ = np.meshgrid(us, us)   # V_ satır: aşağıdan yukarı (Unity dokusunun satır 0'ı alttadır)
    dirs = lf[None, None, :] + lr[None, None, :] * ((U_ - 0.5) * 2 * tn)[..., None] + lu_[None, None, :] * ((V_ - 0.5) * 2 * tn)[..., None]
    t = (fz - lp[2]) / dirs[..., 2]
    hit = lp[None, None, :] + dirs * t[..., None]
    q = np.stack([(hit[..., 0] - il) * 1000, (it - hit[..., 1]) * 1000], -1).reshape(-1, 2)
    fv = field(q).reshape(N, N)
    fv[t <= 0] = 0
    mx = float(fv.max())
    base = a.taban_siddet if a.taban_siddet is not None else float(L['intensity'])
    # --siddet (E4 adım 8 düzeltmesi): lamba şiddeti verilirse değişmez (poz tarifi ve tokenlar aynı kalır); çerez = alan × taban şiddeti /
    # şiddet, 1'de kırpılır (kırpılan teksel raporlanır). Verilmezse en büyük değer 1'e ölçeklenir ve gereken şiddet raporlanır.
    scale = base / a.siddet if a.siddet is not None else 1.0 / mx
    clipped = int((fv * scale > 1.0 + 0.5 / 255).sum())
    tex = np.clip(fv * scale, 0, 1)
    img = (np.round(tex * 255)).astype(np.uint8)[::-1]   # PNG satır 0 üstte
    Image.fromarray(np.stack([img] * 3, -1), 'RGB').save(a.cikti)
    rep = {'cells': len(vals), 'skipped': skipped, 'rMin': float(vals.min()), 'rMax': float(vals.max()), 'rP50': float(np.percentile(vals, 50)), 'rP95': float(np.percentile(vals, 95)), 'fieldMax': mx,
           'intensity': a.siddet if a.siddet is not None else base * mx, 'intensityNeeded': base * mx, 'clippedTexels': clipped,
           'sigmaMm': sig, 'soft': a.yumusak, 'size': N, 'kagitAgirlik': a.kagit_agirlik, 'model': a.model}
    with open(os.path.splitext(a.cikti)[0] + '.json', 'w', encoding='utf-8') as fo: json.dump(rep, fo, indent=1)
    print(json.dumps(rep))


def srgb_to_lin(c):
    c = c / 255.0
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def lin_to_srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055) * 255.0


def cmd_tahmin(a):
    """Çerezli lambanın karesini ölçüden öngörür (Unity'siz tur): lambanın katkısı şiddet × çerezle doğrusal. Her piksel K4 kamerasının ışınıyla
    pano düzlemine (pano önündeki nesneler için yaklaşık), oradan lambanın ışık uzayına taşınır; tahmin = sönük + (taban − sönük) × çerez ×
    (şiddet / taban şiddeti), doğrusal RGB'de."""
    G = json.load(open(a.geo, encoding='utf-8'))
    Bf = srgb_to_lin(rgb(a.taban)); Of = srgb_to_lin(rgb(a.sonuk))
    ck = np.asarray(Image.open(a.cerez).convert('L')).astype(np.float64)[::-1] / 255.0   # satır 0 alt (v = 0)
    cam = G['camera']; W, H = cam['w'], cam['h']
    f = (H / 2) / math.tan(math.radians(cam['fovV']) / 2)
    cp, cr, cu, cf = v3(cam['pos']), v3(cam['right']), v3(cam['up']), v3(cam['fwd'])
    fz = G['faceZ']
    ys, xs = np.mgrid[0:H, 0:W]
    d = cf[None, None, :] + cr[None, None, :] * ((xs - W / 2) / f)[..., None] + cu[None, None, :] * ((H / 2 - ys) / f)[..., None]
    t = (fz - cp[2]) / d[..., 2]
    p = cp[None, None, :] + d * t[..., None]
    L = G['light']; lp, lr, lu_, lf = v3(L['pos']), v3(L['right']), v3(L['up']), v3(L['fwd'])
    tn = math.tan(math.radians(L['spotAngle']) / 2)
    q = p - lp[None, None, :]
    zl = q @ lf; xl = q @ lr; yl = q @ lu_
    u = xl / zl / tn * 0.5 + 0.5; v = yl / zl / tn * 0.5 + 0.5
    N = ck.shape[0]
    iu = np.clip((u * N).astype(int), 0, N - 1); iv = np.clip((v * N).astype(int), 0, N - 1)
    c = ck[iv, iu]
    c[(zl <= 0) | (u < 0) | (u > 1) | (v < 0) | (v > 1)] = 0
    k = a.siddet / a.taban_siddet
    pred = Of + (Bf - Of) * (c * k)[..., None]
    Image.fromarray(np.round(lin_to_srgb(pred)).astype(np.uint8), 'RGB').save(a.cikti)
    print('tahmin', a.cikti)


def _cells_px(rect, excl, step):
    """Dikdörtgenin (x0, y0, x1, y1) step px'lik hücre merkezleri; excl dikdörtgenlerine düşenler atlanır."""
    x0, y0, x1, y1 = rect
    out = []
    for y in range(y0 + step // 2, y1, step):
        for x in range(x0 + step // 2, x1, step):
            if any(e[0] - step // 2 <= x <= e[2] + step // 2 and e[1] - step // 2 <= y <= e[3] + step // 2 for e in excl): continue
            out.append((x, y))
    return out


def cmd_kutu(a):
    """11c düzeltmesi (bulgu 1): çerezin pano dışına düşen bölgesi panodan ~15 cm öne çıkan HURDA kutusunun ön ve sol yüzünü karartıyordu
    (çerez pano düzlemine izdüşürülmüştü; kutunun alt yarısından geçen ışınlar çerçevenin altına düşer, değer 0). Bu alt komut var olan
    çerezin YALNIZ ışını kutuya çarpan teksellerini değiştirir (öbür teksel bayt bayt aynı; mantar kalibrasyonu bozulmaz; kutunun arkası
    zaten kutunun gölgesinde):
      ön yüz (ve sol yan yüz) → ön yüz düzleminde ölçülen alan: hücre başına r = (Y_hedef − k·Y_sönük) / (Y_taban − Y_sönük)
        (taban: düz çerezli şiddet T, sönük: lamba kapalı; k: bugünkü tarifin sönük katı, envFill farkı, kutunun bugün çerezi 0 olan
        hücrelerinden ölçülür), log r'ye ön yüz düzleminde (x, y) iki değişkenli 2. derece polinom; teksel = r × T / şiddet;
      kapak üstü → kapak üstü düzleminde (y = lid.y[1]) aynı yolla ölçülen oranların ortancası ("lidPx" hücreleri; kapak kamerada sıyırma
        açısıyla görünür, hücreler kapağın ön dudağını ve yarığı karıştırır: doğrusal uydurma kararsız) × --ust-kat.
    Kutu (model yereli m): --kutu JSON {"x": [x0, x1], "y": [y0, y1], "z": [zön, zarka], "lid": {"x", "y", "z"}, "frontPx": [..],
    "excludePx": [[..], ..], "lidPx": [..]}. Belirlenimci."""
    G = json.load(open(a.geo, encoding='utf-8'))
    B = json.load(open(a.kutu, encoding='utf-8'))
    T = rgb(a.hedef); Bf = rgb(a.taban); Of = rgb(a.sonuk); Nw = rgb(a.simdi)
    lt, lb, lo, ln = lab_of(T)[..., 0], lab_of(Bf)[..., 0], lab_of(Of)[..., 0], lab_of(Nw)[..., 0]
    cam = G['camera']; W, H = cam['w'], cam['h']
    f = (H / 2) / math.tan(math.radians(cam['fovV']) / 2)
    cp, cr, cu, cf = v3(cam['pos']), v3(cam['right']), v3(cam['up']), v3(cam['fwd'])
    L = G['light']; lp, lr, lu_, lf = v3(L['pos']), v3(L['right']), v3(L['up']), v3(L['fwd'])
    tn = math.tan(math.radians(L['spotAngle']) / 2)
    old = np.asarray(Image.open(a.cerez).convert('L')).astype(np.float64)[::-1] / 255.0   # satır 0 alt
    N = old.shape[0]
    zf = B['z'][0]

    def front_pt(px, py):
        d = cf + cr * ((px - W / 2) / f) + cu * ((H / 2 - py) / f)
        t = (zf - cp[2]) / d[2]
        return cp + d * t

    def old_at(p3):
        q = p3 - lp; zl = q @ lf
        if zl <= 0: return 0.0
        u = (q @ lr) / zl / tn * 0.5 + 0.5; v = (q @ lu_) / zl / tn * 0.5 + 0.5
        return float(old[min(N - 1, max(0, int(v * N))), min(N - 1, max(0, int(u * N)))])

    step = a.hucre
    cells = _cells_px(B['frontPx'], B.get('excludePx', []), step)
    hs = step // 2
    rows = []
    for (x, y) in cells:
        sl = np.s_[y - hs:y + hs, x - hs:x + hs]
        t_, b_, o_, n_ = (float(np.median(v[sl])) for v in (lt, lb, lo, ln))
        p3 = front_pt(x, y)
        rows.append((x, y, p3[0], p3[1], Ylin(t_), Ylin(b_), Ylin(o_), Ylin(n_), old_at(p3)))
    R = np.array(rows)
    dark = R[:, 8] <= 1e-3
    k = float(np.median(R[dark, 7] / np.maximum(R[dark, 6], 1e-6))) if dark.any() else 1.0
    if a.k is not None: k = a.k
    rr = np.clip((R[:, 4] - k * R[:, 6]) / np.maximum(R[:, 5] - R[:, 6], 1e-6), 1e-3, None)
    x0, x1 = B['x']; y0, y1 = B['y']
    cx, cy, sc = (x0 + x1) / 2, (y0 + y1) / 2, max(x1 - x0, y1 - y0) / 2
    terms = [(i, j) for i in range(3) for j in range(3 - i)]

    def design(xs, ys): return np.stack([((xs - cx) / sc) ** i * ((ys - cy) / sc) ** j for i, j in terms], -1)
    coef, *_ = np.linalg.lstsq(design(R[:, 2], R[:, 3]), np.log(rr), rcond=None)
    fit = np.exp(design(R[:, 2], R[:, 3]) @ coef)
    resid = np.log(rr) - np.log(fit)

    def field(xs, ys):
        xs = np.clip(xs, x0, x1); ys = np.clip(ys, y0, y1)
        return np.exp(design(xs, ys) @ coef) * a.carpan

    # Teksellerin ışınları ve kutu (gövde ∪ kapak) ile kesişim (levha yöntemi)
    us = (np.arange(N) + 0.5) / N
    U_, V_ = np.meshgrid(us, us)
    dirs = lf[None, None, :] + lr[None, None, :] * ((U_ - 0.5) * 2 * tn)[..., None] + lu_[None, None, :] * ((V_ - 0.5) * 2 * tn)[..., None]
    lid = B['lid']; pay = a.pay / 1000.0; kr = a.kirp / 1000.0; ka = (a.kirp if a.kirp_alt is None else a.kirp_alt) / 1000.0

    def slab(bmin, bmax):
        with np.errstate(divide='ignore', invalid='ignore'):
            t1 = (bmin[None, None, :] - lp[None, None, :]) / dirs; t2 = (bmax[None, None, :] - lp[None, None, :]) / dirs
        tmin = np.minimum(t1, t2); tmax = np.maximum(t1, t2)
        tnear = np.nanmax(tmin, -1); tfar = np.nanmin(tmax, -1)
        return (tnear <= tfar) & (tfar > 0), tnear, np.nanargmax(tmin, -1)

    # Gövde ve kapak ayrı kutular (kapağın taşması gövdenin altına ışın sızdırmasın). --kirp: ışığın kutuyu sıyırıp arkadaki çerez-0 bölgesine
    # (duvar, çerçeve altı) düştüğü kenarlarda (gövdenin sağı ve altı, kapağın sağı) kutu içeri çekilir: bilinear süzgeç yarım teksel taşır.
    hb, tb, fb = slab(np.array([x0, y0 + ka, zf]) - pay, np.array([x1 - kr, y1, B['z'][1]]) + pay)
    hl, tl, fl = slab(np.array([lid['x'][0], lid['y'][0], lid['z'][0]]) - pay, np.array([lid['x'][1] - kr, lid['y'][1], lid['z'][1]]) + pay)
    useL = hl & (~hb | (tl < tb))
    hit = hb | hl
    tnear = np.where(useL, tl, tb)
    face = np.where(useL, np.where(fl == 1, 1, 2), np.where(fb == 1, 1, fb))   # 0: x yüzü (sol), 1: y yüzü (üst), 2: z yüzü (ön)
    P = lp[None, None, :] + dirs * tnear[..., None]
    new = old.copy()
    fval = field(P[..., 0], P[..., 1]) * (a.taban_siddet / a.siddet)
    top = hit & (face == 1)
    side = hit & (face != 1)
    new[side] = fval[side]
    # Kapak üstü: kendi hücreleri (kamera ışını y = lid.y[1] düzlemine)
    yl = lid['y'][1]
    lrows = []
    for (x, y) in _cells_px(B['lidPx'], [], step):
        sl = np.s_[y - hs:y + hs, x - hs:x + hs]
        t_, b_, o_, n_ = (float(np.median(v[sl])) for v in (lt, lb, lo, ln))
        d = cf + cr * ((x - W / 2) / f) + cu * ((H / 2 - y) / f)
        p3 = cp + d * ((yl - cp[1]) / d[1])
        lrows.append((p3[0], p3[2], Ylin(t_), Ylin(b_), Ylin(o_)))
    LR = np.array(lrows)
    lr_ = np.clip((LR[:, 2] - k * LR[:, 4]) / np.maximum(LR[:, 3] - LR[:, 4], 1e-6), 1e-3, None)
    lmed = float(np.median(lr_))
    lcoef = [math.log(lmed)]
    lres = np.log(lr_) - lcoef[0]
    new[top] = lmed * a.carpan * a.ust_kat * (a.taban_siddet / a.siddet)
    clipped = int((new > 1).sum())
    new = np.clip(new, 0, 1)
    img = np.round(new * 255).astype(np.uint8)[::-1]
    Image.fromarray(np.stack([img] * 3, -1), 'RGB').save(a.cikti)
    changed = int((np.round(old * 255) != np.round(new * 255)).sum())
    rep = {'cells': len(rows), 'k': k, 'rMin': float(rr.min()), 'rMax': float(rr.max()), 'rP50': float(np.median(rr)), 'fitResidRms': float(np.sqrt((resid ** 2).mean())),
           'coef': [float(c) for c in coef], 'lidCells': len(lrows), 'lidR': [float(lr_.min()), float(np.median(lr_)), float(lr_.max())], 'lidCoef': [float(c) for c in lcoef],
           'lidResidRms': float(np.sqrt((lres ** 2).mean())), 'hitTexels': int(hit.sum()), 'frontSideTexels': int(side.sum()), 'topTexels': int(top.sum()),
           'changedTexels': changed, 'clippedTexels': clipped, 'carpan': a.carpan, 'pay': a.pay, 'kirp': a.kirp, 'kirpAlt': a.kirp_alt}
    with open(os.path.splitext(a.cikti)[0] + '.json', 'w', encoding='utf-8') as fo: json.dump(rep, fo, indent=1)
    if a.tablo:
        print('x px  y px  r  uydurma')
        for (row, r_, fv) in zip(rows, rr, fit): print('%4d %4d %6.3f %6.3f' % (row[0], row[1], r_, fv))
    print(json.dumps(rep))


def cmd_kalem(a):
    """E4 adım 8c (k4.md §2.3): kalemlik çerezin karanlık bölgesinde kalıyordu (lambanın kalemliğe çarpan ışınları pano düzlemine çerçevenin
    altında varır, çerez orada 0; gövde L* 6 ↔ hedef 24,7). Bu alt komut var olan çerezin YALNIZ ışını kalemliğin silindirine (yan yüz ya da üst
    ağız) çarpan tekselleri max(eski, V) yapar; ışını önce HURDA kutusuna (--kutu) çarpan teksel atlanır; öbür teksel bayt bayt aynı (mantar ve
    kutu kalibrasyonu bozulmaz). Silindir (model yereli m): --kalem JSON {"centre": [x, y, z], "diaMm": d, "heightMm": h} (Rev6MeshKit.Cylinder:
    merkez silindirin ortası, eksen y). Belirlenimci."""
    G = json.load(open(a.geo, encoding='utf-8'))
    C = json.load(open(a.kalem, encoding='utf-8'))
    L = G['light']; lp, lr, lu_, lf = v3(L['pos']), v3(L['right']), v3(L['up']), v3(L['fwd'])
    tn = math.tan(math.radians(L['spotAngle']) / 2)
    old = np.asarray(Image.open(a.cerez).convert('L')).astype(np.float64)[::-1] / 255.0   # satır 0 alt
    N = old.shape[0]
    us = (np.arange(N) + 0.5) / N
    U_, V_ = np.meshgrid(us, us)
    dirs = lf[None, None, :] + lr[None, None, :] * ((U_ - 0.5) * 2 * tn)[..., None] + lu_[None, None, :] * ((V_ - 0.5) * 2 * tn)[..., None]
    c = v3(C['centre']); r = C['diaMm'] / 2000.0 - a.kirp / 1000.0; h = C['heightMm'] / 1000.0
    ka = (a.kirp if a.kirp_alt is None else a.kirp_alt) / 1000.0; ku = (a.kirp if a.kirp_ust is None else a.kirp_ust) / 1000.0
    y0 = c[1] - h / 2 + ka; y1 = c[1] + h / 2 - ku
    dx, dy, dz = dirs[..., 0], dirs[..., 1], dirs[..., 2]
    ox, oy, oz = lp[0] - c[0], lp[1], lp[2] - c[2]
    A = dx * dx + dz * dz; Bq = 2 * (ox * dx + oz * dz); Cq = ox * ox + oz * oz - r * r
    disc = Bq * Bq - 4 * A * Cq
    with np.errstate(invalid='ignore', divide='ignore'):
        ts = (-Bq - np.sqrt(np.where(disc >= 0, disc, np.nan))) / (2 * A)
        ys = oy + ts * dy
        side = (disc >= 0) & (ts > 0) & (ys >= y0) & (ys <= y1)
        tt = (y1 - oy) / dy
        px = ox + tt * dx; pz = oz + tt * dz
        top = (tt > 0) & (px * px + pz * pz <= r * r) & ~side
    side = np.nan_to_num(side, nan=0).astype(bool); top = np.nan_to_num(top, nan=0).astype(bool)
    hit = side | top
    tc = np.where(side, ts, tt)
    blocked = np.zeros_like(hit)
    if a.kutu:
        B = json.load(open(a.kutu, encoding='utf-8'))

        def slab(bmin, bmax):
            with np.errstate(divide='ignore', invalid='ignore'):
                t1 = (bmin[None, None, :] - lp[None, None, :]) / dirs; t2 = (bmax[None, None, :] - lp[None, None, :]) / dirs
            tnear = np.nanmax(np.minimum(t1, t2), -1); tfar = np.nanmin(np.maximum(t1, t2), -1)
            return (tnear <= tfar) & (tfar > 0), tnear
        for bmin, bmax in ((np.array([B['x'][0], B['y'][0], B['z'][0]]), np.array([B['x'][1], B['y'][1], B['z'][1]])),
                           (np.array([B['lid']['x'][0], B['lid']['y'][0], B['lid']['z'][0]]), np.array([B['lid']['x'][1], B['lid']['y'][1], B['lid']['z'][1]]))):
            hb, tb = slab(bmin, bmax)
            blocked |= hit & hb & (tb < tc)
    use = hit & ~blocked
    new = old.copy()
    new[use & side] = np.maximum(old[use & side], a.deger)
    new[use & top] = np.maximum(old[use & top], min(1.0, a.deger * a.ust_kat))
    img = np.round(new * 255).astype(np.uint8)[::-1]
    Image.fromarray(np.stack([img] * 3, -1), 'RGB').save(a.cikti)
    o8 = np.round(old * 255); n8 = np.round(new * 255)
    changed = int((o8 != n8).sum())
    rows, cols = np.nonzero(use)
    rep = {'deger': a.deger, 'ustKat': a.ust_kat, 'kirp': a.kirp, 'kirpAlt': a.kirp_alt, 'kirpUst': a.kirp_ust, 'r': r, 'y': [y0, y1],
           'hitTexels': int(hit.sum()), 'sideTexels': int((use & side).sum()), 'topTexels': int((use & top).sum()), 'blockedByBox': int(blocked.sum()),
           'changedTexels': changed, 'oldMax': float(old[use].max()) if use.any() else 0.0, 'oldMean': float(old[use].mean()) if use.any() else 0.0,
           'texelRows': [int(rows.min()), int(rows.max())] if use.any() else [], 'texelCols': [int(cols.min()), int(cols.max())] if use.any() else []}
    with open(os.path.splitext(a.cikti)[0] + '.json', 'w', encoding='utf-8') as fo: json.dump(rep, fo, indent=1)
    print(json.dumps(rep))


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    s = p.add_subparsers(dest='cmd', required=True)
    o = s.add_parser('olc'); o.add_argument('kare'); o.add_argument('--hedef', default=HEDEF); o.add_argument('--cikti')
    c = s.add_parser('cerez')
    c.add_argument('--hedef', default=HEDEF); c.add_argument('--taban', required=True); c.add_argument('--sonuk', required=True)
    c.add_argument('--geo', required=True); c.add_argument('--cikti', required=True)
    c.add_argument('--hucre', type=int, default=40); c.add_argument('--sigma', type=float, default=70.0)
    c.add_argument('--yumusak', type=float, default=25.0); c.add_argument('--boyut', type=int, default=256)
    c.add_argument('--esik', type=float, default=0.01, help='lambanın en küçük doğrusal katkısı (Y_taban − Y_sönük)')
    c.add_argument('--model', default='gauss', help='gauss | poly<n> (log r polinomu)')
    c.add_argument('--pay', type=float, default=8.0, help='kâğıt dikdörtgenlerinin payı (mm)')
    c.add_argument('--taban-siddet', dest='taban_siddet', type=float, default=None, help='taban karesindeki lamba şiddeti (yoksa geo.json)')
    c.add_argument('--kagit-agirlik', dest='kagit_agirlik', type=float, default=0.0, help='kâğıt hücrelerinin ağırlığı (0 = yalnız mantar)')
    c.add_argument('--onceki-cerez', dest='onceki_cerez', default=None, help='taban karesinin çerezi (yineleme; şiddet --taban-siddet)')
    c.add_argument('--siddet', type=float, default=None, help="lambanın değişmeyecek şiddeti (çerez = alan × taban şiddeti / şiddet, 1'de kırpılır; yoksa en büyük değer 1)")
    t = s.add_parser('tahmin')
    t.add_argument('--taban', required=True); t.add_argument('--sonuk', required=True); t.add_argument('--geo', required=True)
    t.add_argument('--cerez', required=True); t.add_argument('--cikti', required=True)
    t.add_argument('--taban-siddet', dest='taban_siddet', type=float, required=True); t.add_argument('--siddet', type=float, required=True)
    k = s.add_parser('kutu')
    k.add_argument('--hedef', default=HEDEF); k.add_argument('--cerez', required=True); k.add_argument('--geo', required=True); k.add_argument('--kutu', required=True)
    k.add_argument('--taban', required=True); k.add_argument('--sonuk', required=True); k.add_argument('--simdi', required=True, help='bugünkü çerez ve tarifle K4 karesi (k katı için)')
    k.add_argument('--cikti', required=True); k.add_argument('--hucre', type=int, default=8)
    k.add_argument('--taban-siddet', dest='taban_siddet', type=float, default=3.0); k.add_argument('--siddet', type=float, required=True, help='bugünkü lamba şiddeti')
    k.add_argument('--k', type=float, default=None, help='sönük katı (yoksa ölçülür)'); k.add_argument('--carpan', type=float, default=1.0, help='alanın çarpanı (yineleme)')
    k.add_argument('--ust-kat', dest='ust_kat', type=float, default=1.0); k.add_argument('--pay', type=float, default=0.0, help='kutu sınırının payı (mm)')
    k.add_argument('--kirp', type=float, default=0.0, help='gövdenin ve kapağın sağ kenarı içeri (mm; ışığın gölge sınırından duvara sızmasını keser)')
    k.add_argument('--kirp-alt', dest='kirp_alt', type=float, default=None, help='gövdenin alt kenarı içeri (mm; yoksa --kirp)')
    k.add_argument('--tablo', action='store_true')
    m = s.add_parser('kalem')
    m.add_argument('--cerez', required=True); m.add_argument('--geo', required=True); m.add_argument('--kalem', required=True)
    m.add_argument('--deger', type=float, required=True, help='kalemliğin yan yüzüne düşen tekselin en az değeri (0–1)')
    m.add_argument('--ust-kat', dest='ust_kat', type=float, default=1.0, help='üst ağzın değeri = deger × k')
    m.add_argument('--kirp', type=float, default=0.0, help='silindirin yarıçapı içeri (mm)')
    m.add_argument('--kirp-alt', dest='kirp_alt', type=float, default=None, help='silindirin altı içeri (mm; yoksa --kirp)')
    m.add_argument('--kirp-ust', dest='kirp_ust', type=float, default=None, help='silindirin üstü içeri (mm; yoksa --kirp)')
    m.add_argument('--kutu', default=None, help='HURDA kutusu (kutu.json): ışını önce kutuya çarpan teksel atlanır')
    m.add_argument('--cikti', required=True)
    a = p.parse_args()
    {'olc': cmd_olc, 'cerez': cmd_cerez, 'tahmin': cmd_tahmin, 'kutu': cmd_kutu, 'kalem': cmd_kalem}[a.cmd](a)


if __name__ == '__main__':
    main()
