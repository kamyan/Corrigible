#!/usr/bin/env python3
"""Ek 4 · E3 adım 0c: kâğıt kenarı uydurması (k6_k8r analizinin py/kenar2.py'si, argümanlı; plan §0.3 "Kâğıt kenarı").

Dört kenar, beklenen kenara dik parlaklık profillerinde %50 geçişiyle alt pikselde ölçülür (kenar başına 100+ nokta), aykırılar
(> 1,5 px) atılıp doğru uydurulur; köşeler kenarların kesişimi. Açı tuval yönünde (y aşağı, + saat yönü; yazi_olc'un aciDerece'si,
Unity'nin +z dönüşünün eksisi).

Kullanım (proje kökünden):
  Tools/ek4-python -I Tools/ek4/kagit_kenar.py <kare.png> --sol <x> --sag <x> --ust <y> --alt <y> [--aci <derece, tuval>] [--y0 <y>] [--x0 <x>]
      [--hedef <kagitlar.json> --ad <kâğıt>] [--json <çıktı.json>]
  --sol/--sag: kenarların --y0 satırındaki yaklaşık x'i; --ust/--alt: --x0 sütunundaki yaklaşık y'si (varsayılan y0, x0 kâğıdın ortası).
  --aci: beklenen açı (arama yönü; ölçülen sonuç bundan bağımsız). --hedef: kanonik dikdörtgenle karşılaştırma; kabul dört kenar ±1 px
  (kenar orta noktalarının dik uzaklığı), açı ±0,1°.
Çıkış kodu: --hedef verildiyse kabul tuttuysa 0, değilse 1; verilmediyse 0 (uydurma başarısızsa 2).
"""
import sys, json, argparse, math
import numpy as np
import cv2


def crossing(profile, idx0):
    pv, bv = np.median(profile[:4]), np.median(profile[-4:])
    half = (pv + bv) / 2
    for i in range(len(profile) - 1):
        a, b = profile[i], profile[i + 1]
        if (a - half) * (b - half) <= 0 and a != b:
            return idx0 + i + (half - a) / (b - a)
    return None


def fitline(pts):
    a = np.array([q for q in pts if q[1] is not None], float)
    if len(a) < 3:
        return None
    k, c = np.polyfit(a[:, 0], a[:, 1], 1)
    m = np.abs(a[:, 1] - (k * a[:, 0] + c)) < 1.5
    k, c = np.polyfit(a[m, 0], a[m, 1], 1)
    return float(k), float(c), int(m.sum()), len(a)


def measure(Y, L0, R0, T0, B0, y0, x0, deg):
    t = math.tan(math.radians(-deg))   # arama: tuval açısı → saat yönü tersi + (analizin işareti)
    res = {}
    span_y = int(min(300, (B0 - T0) / 2 - 10)); span_x = int(min(240, (R0 - L0) / 2 - 10))
    for name, X0, side in (('sol', L0, -1), ('sag', R0, 1)):
        pts = []
        for y in range(int(y0) - span_y, int(y0) + span_y + 1, 6):
            xe = X0 + (y - y0) * t; a = int(xe - 10)
            if a < 0 or a + 21 > Y.shape[1] or y < 0 or y >= Y.shape[0]:
                continue
            prof = Y[y, a:a + 21]
            v = crossing(prof[::-1], 0) if side == -1 else crossing(prof, a)
            if side == -1 and v is not None:
                v = a + 20 - v
            pts.append((y, v))
        res[name] = fitline(pts)
    for name, Ty, side in (('ust', T0, -1), ('alt', B0, 1)):
        pts = []
        for x in range(int(x0) - span_x, int(x0) + span_x + 1, 4):
            ye = Ty - (x - x0) * t; a = int(ye - 10)
            if a < 0 or a + 21 > Y.shape[0] or x < 0 or x >= Y.shape[1]:
                continue
            prof = Y[a:a + 21, x]
            v = crossing(prof[::-1], 0) if side == -1 else crossing(prof, a)
            if side == -1 and v is not None:
                v = a + 20 - v
            pts.append((x, v))
        res[name] = fitline(pts)
    return res


def corners(res):
    kL, cL = res['sol'][:2]; kR, cR = res['sag'][:2]; kT, cT = res['ust'][:2]; kB, cB = res['alt'][:2]

    def inter(kv, cv, kh, ch):
        y = (kh * cv + ch) / (1 - kh * kv); return kv * y + cv, y
    return inter(kL, cL, kT, cT), inter(kR, cR, kT, cT), inter(kL, cL, kB, cB), inter(kR, cR, kB, cB)


def rect_corners(r):
    cx, cy = r['merkez']; w, h = r['boyut']; a = math.radians(r.get('aciDerece', 0))
    ca, sa = math.cos(a), math.sin(a)
    def P(x, y): return (cx + x * ca - y * sa, cy + x * sa + y * ca)
    return P(-w / 2, -h / 2), P(w / 2, -h / 2), P(-w / 2, h / 2), P(w / 2, h / 2)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('kare')
    for k in ('sol', 'sag', 'ust', 'alt'):
        ap.add_argument('--' + k, type=float, required=True)
    ap.add_argument('--aci', type=float, default=0.0); ap.add_argument('--y0', type=float); ap.add_argument('--x0', type=float)
    ap.add_argument('--hedef'); ap.add_argument('--ad'); ap.add_argument('--json')
    a = ap.parse_args()
    im = cv2.imread(a.kare)[:, :, ::-1].astype(float)
    Y = 0.299 * im[..., 0] + 0.587 * im[..., 1] + 0.114 * im[..., 2]
    y0 = a.y0 if a.y0 is not None else (a.ust + a.alt) / 2; x0 = a.x0 if a.x0 is not None else (a.sol + a.sag) / 2
    res = measure(Y, a.sol, a.sag, a.ust, a.alt, y0, x0, a.aci)
    if any(v is None for v in res.values()):
        print(json.dumps({k: v for k, v in res.items()})); sys.exit(2)
    TL, TR, BL, BR = corners(res)
    w = math.hypot(TR[0] - TL[0], TR[1] - TL[1]); h = math.hypot(BL[0] - TL[0], BL[1] - TL[1])
    cx = (TL[0] + TR[0] + BL[0] + BR[0]) / 4; cy = (TL[1] + TR[1] + BL[1] + BR[1]) / 4
    ang = math.degrees(math.atan2(TR[1] - TL[1], TR[0] - TL[0]))
    out = {'kare': a.kare, 'kenarlar': {k: [round(v[0], 5), round(v[1], 2), v[2], v[3]] for k, v in res.items()},
           'koseler': {'TL': [round(v, 1) for v in TL], 'TR': [round(v, 1) for v in TR], 'BL': [round(v, 1) for v in BL], 'BR': [round(v, 1) for v in BR]},
           'merkez': [round(cx, 1), round(cy, 1)], 'boyut': [round(w, 1), round(h, 1)], 'aciDerece': round(ang, 2)}
    print('köşeler TL %s TR %s BL %s BR %s' % (out['koseler']['TL'], out['koseler']['TR'], out['koseler']['BL'], out['koseler']['BR']))
    print('merkez %s · boyut %s · açı %.2f° (tuval)' % (out['merkez'], out['boyut'], ang))
    code = 0
    if a.hedef:
        rects = json.load(open(a.hedef, encoding='utf-8'))
        r = next((x for x in rects if a.ad is None or x['ad'] == a.ad), None)
        if r is None:
            sys.exit('hedefte kâğıt yok: %s' % a.ad)
        hTL, hTR, hBL, hBR = rect_corners(r)
        def mid(p, q): return ((p[0] + q[0]) / 2, (p[1] + q[1]) / 2)
        def dist_to_line(p, q1, q2):
            dx, dy = q2[0] - q1[0], q2[1] - q1[1]; return ((p[0] - q1[0]) * dy - (p[1] - q1[1]) * dx) / math.hypot(dx, dy)
        sides = {'üst': (mid(TL, TR), hTL, hTR), 'alt': (mid(BL, BR), hBL, hBR), 'sol': (mid(TL, BL), hTL, hBL), 'sağ': (mid(TR, BR), hTR, hBR)}
        d = {k: round(abs(dist_to_line(*v)), 2) for k, v in sides.items()}
        da = round(ang - r.get('aciDerece', 0), 2)
        ok = all(v <= 1.0 for v in d.values()) and abs(da) <= 0.1
        out['hedef'] = {'ad': r['ad'], 'kenarFarki': d, 'aciFarki': da, 'sonuc': 'GEÇTİ' if ok else 'KALDI'}
        print('hedef %s: kenar farkı %s px · açı %+.2f° · %s' % (r['ad'], d, da, 'GEÇTİ' if ok else 'KALDI'))
        code = 0 if ok else 1
    if a.json:
        with open(a.json, 'w', encoding='utf-8') as f: json.dump(out, f, ensure_ascii=False, indent=1)
    sys.exit(code)


if __name__ == '__main__':
    main()
