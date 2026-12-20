#!/usr/bin/env python3
"""Ek 4 · E2 · M3-4 radyal örtüsü: türetilmiş hedef ve bant oranları (E2 plan §0e, §8a; analistin py/m3panel.py'si).

Tasarımın M3 dizi panosunun 4. paneli (hedef/M3.png, 1000, 564, 860 × 484) = K1 × (1 − α(r)) (sRGB): m3.js:29'un radyal siyahı.
  α(r): merkez (0,6 W; 0,5 H), r0 = 60 panel px (tam karede 134 px), r1 = 0,68 W (tam karede 1306 px); s = (r − r0)/(r1 − r0) ∈ [0, 1];
        duraklar 0 → 0 · 0,55 → 0,35 · 1 → 0,82 (doğrusal parçalı).
Bantlar s: 0–0,1 · 0,1–0,3 · 0,3–0,55 · 0,55–0,75 · 0,75–1; analizin ölçtüğü panel oranları 0,965 / 0,867 / 0,739 / 0,566 / 0,396.

Kullanım (proje kökünden; girdiler argüman, varsayılanlar paketin yolları):
  Tools/ek4-python -I Tools/ek4/m3_maske.py panel [--paket <klasör>]
      Paketteki panel 4'ün hedef/K1.png'ye oranı bant bant, model (1 − α) ile; model ↔ panel ortalama ΔE76 ve p95.
  Tools/ek4-python -I Tools/ek4/m3_maske.py hedef --cikti <png> [--k1 <png>]
      Tam çözünürlükte türetilmiş hedef: K1 (varsayılan paketin hedef/K1.png'si) × (1 − α(r)), sRGB'de; ayrıca problar.
  Tools/ek4-python -I Tools/ek4/m3_maske.py oran <m3.png> <k1.png> [--tolerans 0.05] [--disla x,y,w,h ...] [--plaka-satiri y0,y1]
      İki tam kare (ör. Unity M3-4 ve Unity K1) arasındaki parlaklık oranı (RGB ortalaması) bant bant, ortanca; model (1 − α) ile fark.
      Dışarıda kalan: teleks şeridi (y ≥ 1010; tasarımda m3.js:29 radyal siyahı HUD'lu düz K1 resminin bütününe çizer, şerit de kararır
      ama panelin alt yazı bandının altında kalıp seçilmez; oyunda şerit örtünün üstünde, kararmaz: E2 adım 5 D1, 8a varsayılanı),
      sayaç plakası satırları (y screenY − 12 … screenY + 32; screenY tokendan, space.counterPlate.k1.screenY: E2'de 530 → 518–562,
      Ek 4 · E3 1d'den beri 485,98 → 474–518; --plaka-satiri y0,y1 ile verilebilir), K1'i koyu pikseller (≤ 40). --disla (yinelenebilir,
      1920 × 1080 px): iki karenin verisi farklı olan kutular (8a: Unity K1'de daktilodaki sunumlu fiş 50, 515, 370, 225; gerçek kısa
      dönüşte 13. günde basılı fiş yok).
      Çıkış kodu: her bant ± toleransta ise 0, değilse 1.
  Ortak seçenekler: --merkez 0.6,0.5 --r0 134 --r1 1306 --duraklar 0:0,0.55:0.35,1:0.82 (token motion.entrance.m3.radial, E2 8a).
Çıktı metin; belirlenimci. numpy, OpenCV.
"""
import os, sys, argparse, json
import numpy as np
import cv2

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
BASE = os.path.dirname(ROOT)  # Docs projenin yanında (../Docs), git deposunun dışında
PKG = os.path.join(BASE, 'Docs', 'UI_Rev6', 'uygulama_ek4', 'SonSalter_Rev6_Ek4')
W, H = 1920, 1080
PANEL = (1000, 564, 860, 484)
BANDS = [(0, 0.1), (0.1, 0.3), (0.3, 0.55), (0.55, 0.75), (0.75, 1.01)]
MEASURED = [0.965, 0.867, 0.739, 0.566, 0.396]


TOKENS = os.path.join(ROOT, 'Assets', 'Corrigible', 'Desk', 'Data', 'Siginak', 'tokens_siginak.json')


def plate_rows(text=None):
    """Dışlanan sayaç plakası satırları (K1 px, 1080 yüksekliğinde): verilen 'y0,y1' ya da tokendaki screenY − 12 … + 32
    (Ek 4 · E3 1d düzeltmesi; E2'de sabit 518–562 = 530 − 12 … 530 + 32)."""
    if text:
        y0, y1 = [float(v) for v in text.split(',')]
        return y0, y1, 'verilen'
    try:
        with open(TOKENS, encoding='utf-8') as f:
            y = float(json.load(f)['space']['counterPlate']['k1']['screenY'])
        return y - 12, y + 32, 'token screenY %g' % y
    except (OSError, KeyError, ValueError, TypeError):
        return 518.0, 562.0, 'token okunamadı; E2 değeri'


def rgb(path):
    im = cv2.imread(path, cv2.IMREAD_COLOR)
    if im is None:
        sys.exit("okunamadı: " + path)
    return cv2.cvtColor(im, cv2.COLOR_BGR2RGB)


def stops_of(text):
    return [tuple(float(v) for v in p.split(':')) for p in text.split(',')]


def alpha_map(w, h, center, r0, r1, stops):
    yy, xx = np.mgrid[0:h, 0:w]
    r = np.hypot(xx - w * center[0], yy - h * center[1])
    s = np.clip((r - r0) / (r1 - r0), 0, 1)
    xs, ys = [p[0] for p in stops], [p[1] for p in stops]
    return s, np.interp(s, xs, ys)


def srgb_to_lab(a):
    c = a.astype(np.float64) / 255.0
    lin = np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
    M = np.array([[0.4124564, 0.3575761, 0.1804375], [0.2126729, 0.7151522, 0.0721750], [0.0193339, 0.1191920, 0.9503041]])
    xyz = lin @ M.T / np.array([0.95047, 1.0, 1.08883])
    f = np.where(xyz > (6 / 29) ** 3, np.cbrt(xyz), xyz / (3 * (6 / 29) ** 2) + 4 / 29)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)


def params(a, w, h):
    """Tam kare parametrelerini verilen boya ölçekler (r0 ve r1 genişliğe göre)."""
    k = w / W
    return a.merkez, a.r0 * k, a.r1 * k, stops_of(a.duraklar)


def cmd_panel(a):
    pkg = a.paket or PKG
    m3 = rgb(os.path.join(pkg, 'hedef', 'M3.png')).astype(np.float64)
    k1 = rgb(os.path.join(pkg, 'hedef', 'K1.png'))
    x, y, pw, ph = PANEL
    pan = m3[y:y + ph, x:x + pw]
    base = cv2.resize(k1, (pw, ph), interpolation=cv2.INTER_AREA).astype(np.float64)
    center, r0, r1, stops = params(a, pw, ph)
    s, al = alpha_map(pw, ph, center, r0, r1, stops)
    yy = np.mgrid[0:ph, 0:pw][0]
    Yb, Yp = base.mean(2), pan.mean(2)
    m = (yy < ph - 90) & (Yb > 40) & ~((yy > 232) & (yy < 252))
    ratio, pred = Yp[m] / Yb[m], 1 - al[m]
    print('panel 4 / hedef K1 (panel ölçeği %d × %d): oran/model ortancası %.3f, ortalama mutlak sapma %.3f' % (pw, ph, np.median(ratio / pred), np.mean(np.abs(ratio - pred))))
    print('| s bandı | ölçülen oran | model (1 − α) | piksel |\n|---|---|---|---|')
    for lo, hi in BANDS:
        mm = (s[m] >= lo) & (s[m] < hi)
        if mm.sum():
            print('| %.2f–%.2f | %.3f | %.3f | %d |' % (lo, min(hi, 1), np.median(ratio[mm]), np.median(pred[mm]), mm.sum()))
    Lp, Lb = srgb_to_lab(pan.astype(np.uint8)), srgb_to_lab(base.astype(np.uint8))
    band = yy < ph - 86
    print('panel 4 ortalama Lab (bant hariç): %.1f %.1f %.1f · hedef K1 (aynı ölçek): %.1f %.1f %.1f' % (*Lp[band].mean(0), *Lb[band].mean(0)))
    predim = (base * (1 - al)[..., None]).clip(0, 255).astype(np.uint8)
    d = np.sqrt(((srgb_to_lab(predim) - Lp) ** 2).sum(-1))[band]
    print('model (hedef K1 × (1 − α)) ↔ panel 4: ortalama ΔE76 %.2f, p95 %.2f' % (d.mean(), np.percentile(d, 95)))


PROBES = [(1152, 540), (960, 540), (1300, 250), (960, 120), (560, 330), (1760, 330), (160, 540), (160, 120), (0, 0)]


def cmd_hedef(a):
    k1 = rgb(a.k1 or os.path.join(PKG, 'hedef', 'K1.png'))
    h, w = k1.shape[:2]
    center, r0, r1, stops = params(a, w, h)
    s, al = alpha_map(w, h, center, r0, r1, stops)
    out = (k1.astype(np.float64) * (1 - al)[..., None]).round().clip(0, 255).astype(np.uint8)
    os.makedirs(os.path.dirname(os.path.abspath(a.cikti)), exist_ok=True)
    cv2.imwrite(a.cikti, cv2.cvtColor(out, cv2.COLOR_RGB2BGR))
    print(f'türetilmiş hedef: {a.cikti} ({w} × {h}; merkez ({w * center[0]:.0f}, {h * center[1]:.0f}), r {r0:.0f} → {r1:.0f} px)')
    print('| nokta | α | sRGB çarpanı | doğrusal ≈ |\n|---|---|---|---|')
    for (X, Y) in PROBES:
        aa = al[min(Y, h - 1), min(X, w - 1)]
        print(f'| ({X}, {Y}) | {aa:.2f} | {1 - aa:.2f} | {(1 - aa) ** 2.2:.3f} |')


def cmd_oran(a):
    m3, k1 = rgb(a.m3).astype(np.float64), rgb(a.k1).astype(np.float64)
    if m3.shape != k1.shape:
        sys.exit("boylar farklı")
    h, w = k1.shape[:2]
    center, r0, r1, stops = params(a, w, h)
    s, al = alpha_map(w, h, center, r0, r1, stops)
    yy = np.mgrid[0:h, 0:w][0]
    Ym, Yk = m3.mean(2), k1.mean(2)
    k = h / H
    py0, py1, pfrom = plate_rows(a.plaka_satiri)
    m = (yy < 1010 * k) & (Yk > 40) & ~((yy >= py0 * k) & (yy <= py1 * k))
    xx = np.mgrid[0:h, 0:w][1]
    for box in a.disla:
        x0, y0, bw, bh = [float(v) * k for v in box.split(',')]
        m &= ~((xx >= x0) & (xx < x0 + bw) & (yy >= y0) & (yy < y0 + bh))
    ratio, pred = Ym[m] / Yk[m], 1 - al[m]
    ok = True
    print(f'{os.path.basename(a.m3)} / {os.path.basename(a.k1)} parlaklık oranı (RGB ortalaması; tolerans ± {a.tolerans})'
          + f' · plaka satırları y {py0:.1f}–{py1:.1f} ({pfrom})'
          + (' · dışlanan kutular: ' + ' ; '.join(a.disla) if a.disla else ''))
    print('| s bandı | ölçülen oran | model (1 − α) | fark | paneldeki oran | piksel | sonuç |\n|---|---|---|---|---|---|---|')
    for (lo, hi), meas in zip(BANDS, MEASURED):
        mm = (s[m] >= lo) & (s[m] < hi)
        if not mm.sum():
            continue
        q, p = np.median(ratio[mm]), np.median(pred[mm])
        good = abs(q - p) <= a.tolerans
        ok &= good
        print('| %.2f–%.2f | %.3f | %.3f | %+.3f | %.3f | %d | %s |' % (lo, min(hi, 1), q, p, q - p, meas, mm.sum(), 'geçti' if good else 'KALDI'))
    print('sonuç:', 'bütün bantlar toleransta' if ok else 'en az bir bant toleransın dışında')
    sys.exit(0 if ok else 1)


def main(argv=None):
    ap = argparse.ArgumentParser(description="M3-4 radyal örtüsü (Ek 4 · E2)")
    ap.add_argument('--merkez', type=lambda t: [float(v) for v in t.split(',')], default=[0.6, 0.5])
    ap.add_argument('--r0', type=float, default=134.0); ap.add_argument('--r1', type=float, default=1306.0)
    ap.add_argument('--duraklar', default='0:0,0.55:0.35,1:0.82')
    sub = ap.add_subparsers(dest='komut', required=True)
    p = sub.add_parser('panel'); p.add_argument('--paket'); p.set_defaults(f=cmd_panel)
    p = sub.add_parser('hedef'); p.add_argument('--cikti', required=True); p.add_argument('--k1'); p.set_defaults(f=cmd_hedef)
    p = sub.add_parser('oran'); p.add_argument('m3'); p.add_argument('k1'); p.add_argument('--tolerans', type=float, default=0.05)
    p.add_argument('--disla', action='append', default=[]); p.add_argument('--plaka-satiri', dest='plaka_satiri')
    p.set_defaults(f=cmd_oran)
    a = ap.parse_args(argv)
    a.f(a)


if __name__ == '__main__':
    main()
