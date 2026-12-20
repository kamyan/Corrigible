#!/usr/bin/env python3
"""Ek 4 · E3 adım 0c: ışık probları (oda_isik analizinin prob.py ve isik_olc.py'si, argümanlı; plan §0.3 "Işık probları", §0.5).

İki alt komut, hedef (paketin hedef/<kart>.png) ↔ Unity karesi (--kareler <klasör>/<kart>.png):
  prob <problar.json>   Eşleşmiş yüzey kutuları: {"<kart>": [["ad", [x, y, w, h] hedef, [x, y, w, h] Unity], ...]} (aynı yüzey iki karede
                        farklı yerde olabilir). Kutu başına ortanca renk, L*, b*, ΔL, Δb, Y oranı (hedef/Unity, doğrusal parlaklık) ve ΔE00.
  olc <kart ...>        Ortalama Lab (bütün kare; veri maskesi ve teleks şeridi y ≥ 1015 dışında), 5 × 5 ızgara (9 × 9 ortanca) ve paketin
                        renk bölgeleri (capalar/<kart>.json "bolgeler"); markdown ve JSON.
Tur kuralı (§0.5): (a) turun probları iyileşir, (b) kabul bölgeleri sınıf değiştirmez ve ≤ 0,5 ΔE00 kötüleşir, (c) maskeli L* hedeften
uzaklaşmaz; bu araç (a) ve (c)'nin sayılarını verir, (b) karşılaştırıcıdandır.

Kullanım (proje kökünden):
  Tools/ek4-python -I Tools/ek4/e3_prob.py prob <problar.json> --kareler <klasör> [--cikti <rapor.md>]
  Tools/ek4-python -I Tools/ek4/e3_prob.py olc <kart ...> --kareler <klasör> --cikti <klasör>
Belirlenimci.
"""
import sys, os, json, argparse
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from fark_haritasi import srgb_to_lab, load_rgb, de2000  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HERE))
BASE = os.path.dirname(ROOT)  # Docs projenin yanında (../Docs), git deposunun dışında
PKG = os.path.join(BASE, 'Docs', 'UI_Rev6', 'uygulama_ek4', 'SonSalter_Rev6_Ek4')
XS = [160, 560, 960, 1360, 1760]; YS = [120, 330, 540, 750, 960]


def hexs(c): return '#%02X%02X%02X' % tuple(int(round(v)) for v in c)


def Ylin(L): return ((L + 16) / 116) ** 3 if L > 8 else L / 903.3


def med(img, b):
    x, y, w, h = b
    return np.median(img[y:y + h, x:x + w].reshape(-1, 3), 0)


def cmd_prob(a):
    P = json.load(open(a.problar, encoding='utf-8'))
    L = []
    for c, probes in P.items():
        T = load_rgb(os.path.join(PKG, 'hedef', c + '.png')); U = load_rgb(os.path.join(a.kareler, c + '.png'))
        L += ['## ' + c, '', '| Prob | Hedef | Unity | ΔL* | Δb* | Y oranı H/U | ΔE00 |', '|---|---|---|---|---|---|---|']
        for ad, bt, bu in probes:
            t, u = med(T, bt), med(U, bu)
            lt, lu = srgb_to_lab(t[None])[0], srgb_to_lab(u[None])[0]
            L.append('| %s | %s %s L %.1f b %.1f | %s %s L %.1f b %.1f | %+.1f | %+.1f | %.2f | %.1f |' % (
                ad, bt, hexs(t), lt[0], lt[2], bu, hexs(u), lu[0], lu[2], lu[0] - lt[0], lu[2] - lt[2], Ylin(lt[0]) / max(1e-4, Ylin(lu[0])),
                float(de2000(lt[None], lu[None])[0])))
        L.append('')
    text = '\n'.join(L) + '\n'
    if a.cikti:
        with open(a.cikti, 'w', encoding='utf-8') as f: f.write(text)
    print(text)


def cmd_olc(a):
    os.makedirs(a.cikti, exist_ok=True)
    res, lines = {}, []
    for c in a.kartlar:
        T = load_rgb(os.path.join(PKG, 'hedef', c + '.png')); U = load_rgb(os.path.join(a.kareler, c + '.png'))
        LT, LU = srgb_to_lab(T), srgb_to_lab(U)
        cap = json.load(open(os.path.join(PKG, 'capalar', c + '.json'), encoding='utf-8'))
        m = np.ones(T.shape[:2], bool)
        for v in cap.get('veri', []):
            x, y, w, h = v['xywh']; m[int(y):int(y + h), int(x):int(x + w)] = False
        m[1015:, :] = False
        d = {'tumH': LT.reshape(-1, 3).mean(0).tolist(), 'tumU': LU.reshape(-1, 3).mean(0).tolist(), 'maskH': LT[m].mean(0).tolist(), 'maskU': LU[m].mean(0).tolist()}
        grid = []
        for j, y in enumerate(YS):
            for i, x in enumerate(XS):
                pt = np.median(T[y - 4:y + 5, x - 4:x + 5].reshape(-1, 3), 0); pu = np.median(U[y - 4:y + 5, x - 4:x + 5].reshape(-1, 3), 0)
                lt, lu = srgb_to_lab(pt[None])[0], srgb_to_lab(pu[None])[0]
                grid.append({'ad': 'N%d%d' % (j + 1, i + 1), 'x': x, 'y': y, 'H': hexs(pt), 'U': hexs(pu), 'dL': float(lu[0] - lt[0]),
                             'da': float(lu[1] - lt[1]), 'db': float(lu[2] - lt[2]), 'dE': float(de2000(lt[None], lu[None])[0])})
        d['izgara'] = grid
        regs = []
        for b in cap.get('bolgeler', []):
            x, y, w, h = b['xywh']
            lt = LT[y:y + h, x:x + w].reshape(-1, 3).mean(0); lu = LU[y:y + h, x:x + w].reshape(-1, 3).mean(0)
            regs.append({'xywh': [x, y, w, h], 'LH': lt.tolist(), 'LU': lu.tolist(), 'dE': float(de2000(lt[None], lu[None])[0])})
        d['bolge'] = regs
        res[c] = d
        f3 = lambda v: '%.1f · %.1f · %.1f' % tuple(v)
        lines += ['## ' + c, '', 'bütün kare  H %s | U %s | Δ %s' % (f3(d['tumH']), f3(d['tumU']), f3(np.array(d['tumU']) - np.array(d['tumH']))),
                  'maskeli     H %s | U %s | Δ %s' % (f3(d['maskH']), f3(d['maskU']), f3(np.array(d['maskU']) - np.array(d['maskH']))), '',
                  '| N | x,y | Hedef | Unity | ΔL* | Δa* | Δb* | ΔE00 |', '|---|---|---|---|---|---|---|---|']
        lines += ['| %s | %d,%d | %s | %s | %+.1f | %+.1f | %+.1f | %.1f |' % (g['ad'], g['x'], g['y'], g['H'], g['U'], g['dL'], g['da'], g['db'], g['dE']) for g in grid]
        lines += ['', 'bölgeler: ' + ' · '.join('%s ΔE00 %.1f' % (r['xywh'], r['dE']) for r in regs), '']
    json.dump(res, open(os.path.join(a.cikti, 'isik_olc.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    with open(os.path.join(a.cikti, 'isik_olc.md'), 'w', encoding='utf-8') as f: f.write('\n'.join(lines) + '\n')
    print('\n'.join(lines))


def main():
    ap = argparse.ArgumentParser(); sp = ap.add_subparsers(dest='komut', required=True)
    p1 = sp.add_parser('prob'); p1.add_argument('problar'); p1.add_argument('--kareler', required=True); p1.add_argument('--cikti')
    p2 = sp.add_parser('olc'); p2.add_argument('kartlar', nargs='+'); p2.add_argument('--kareler', required=True); p2.add_argument('--cikti', required=True)
    a = ap.parse_args()
    cmd_prob(a) if a.komut == 'prob' else cmd_olc(a)


if __name__ == '__main__':
    main()
