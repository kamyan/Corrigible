#!/usr/bin/env python3
"""Ek5-B5, Ek5-I5a · menfez işaretinin dokusu (isaret_vent.png; Ek5-S72, Ek5-V91, Ek5-V413).

Kullanım (proje kökünden):
  Tools/ek4-python -I -B Tools/ek5/isaret_vent.py [--token <raid_tokens.json>] [--cikti <png>] [--sina]
  Varsayılan çıktı: Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/Textures/isaret_vent.png. --sina dosya yazmaz, var olanla
  karşılaştırır (fark varsa çıkış 1).

Okur: raid_tokens.json › marks.rev6.vent.texture. 256 × 256 saydam doku; tasarımın işaret dilinde (sqTex, board7.js:70–75):
kareyi dolduran dolgu, kenar çizgisi, içinde yatay ızgara çıtaları. Renk her pikselde aynı, biçim alfada; üst üste binenler
alfa karışımıyla toplanır. Belirlenimci; rastgelelik yok.
"""
import argparse, io, json, os, sys
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TOKENS = os.path.join(ROOT, 'Assets/Corrigible/Desk/Data/Sade/raid_tokens.json')
OUT = os.path.join(ROOT, 'Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/Textures/isaret_vent.png')
N = 256


def draw(t):
    """Doku (marks.rev6.vent.texture düğümünden)."""
    colour = tuple(int(t['color'][i:i + 2], 16) for i in (1, 3, 5))
    a = [[0.0] * N for _ in range(N)]

    def rect(x0, y0, x1, y1, alpha):
        for y in range(int(y0), int(y1)):
            for x in range(int(x0), int(x1)):
                a[y][x] = alpha + a[y][x] * (1 - alpha)

    rect(0, 0, N, N, t['fillAlpha'])
    m, h, s = t['insetPx'], t['lineWidthPx'] / 2, t['strokeAlpha']
    rect(m - h, m - h, N - m + h, m + h, s)
    rect(m - h, N - m - h, N - m + h, N - m + h, s)
    rect(m - h, m + h, m + h, N - m - h, s)
    rect(N - m - h, m + h, N - m + h, N - m - h, s)
    for i in range(t['slats']):
        cy = N / 2 + (i - (t['slats'] - 1) / 2) * t['slatStepPx']
        w = t['slatWidthPx'] / 2
        rect(t['slatInsetPx'], cy - w, N - t['slatInsetPx'], cy + w, t['slatAlpha'])
    im = Image.new('RGBA', (N, N))
    im.putdata([colour + (round(a[y][x] * 255),) for y in range(N) for x in range(N)])
    return im


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--token', default=TOKENS)
    ap.add_argument('--cikti', default=OUT)
    ap.add_argument('--sina', action='store_true')
    o = ap.parse_args()
    with open(o.token, encoding='utf-8') as f:
        im = draw(json.load(f)['marks']['rev6']['vent']['texture'])
    buf = io.BytesIO()
    im.save(buf, 'PNG', optimize=True)
    data = buf.getvalue()
    if not o.sina:
        with open(o.cikti, 'wb') as f:
            f.write(data)
        print(os.path.relpath(o.cikti, ROOT), im.size, len(data), 'bayt')
        return 0
    if not os.path.exists(o.cikti):
        print('YOK', o.cikti)
        return 1
    with open(o.cikti, 'rb') as f:
        if f.read() == data:
            print('bayt bayt aynı (%d bayt)' % len(data))
            return 0
    # Sıkıştırma Pillow sürümüne göre değişebilir: ölçüt pikseller
    old = Image.open(o.cikti).convert('RGBA')
    n = -1 if old.size != im.size else sum(p != q for p, q in zip(old.getdata(), im.getdata()))
    print('farklı boy' if n < 0 else 'piksel piksel aynı (bayt farklı)' if n == 0 else '%d piksel farklı' % n)
    return 0 if n == 0 else 1


if __name__ == '__main__':
    sys.exit(main())
