#!/usr/bin/env python3
"""Tur kutularındaki kural simgeleri (SonSalter_BaskinYenileme PROMPT §5; geliştirme aracı, oyuna girmez).

Paketin simge takımında kuralların işareti yok; bu betik aynı biçimde (128 px, beyaz, yuvarlak uçlu 10 px çizgi, yarı saydam ikinci renk) çizer:
alev, varil, kıvılcım, fırtına, kabin, yalpa, kar tanesi. Renk malzemeden. Çıktı: Desk/Art/Rev6/BaskinYenileme/SimgeKural/kural_<ad>.png.

Kullanım (proje kökünden): Tools/ek4-python -I -B Tools/ek5/kural_simge.py
"""
import math
import os

from PIL import Image, ImageDraw

OUT = 'Assets/Corrigible/Desk/Art/Rev6/BaskinYenileme/SimgeKural'
SIZE, SCALE, WIDE = 128, 8, 10


class Pen:
    def __init__(self):
        self.im = Image.new('L', (SIZE * SCALE, SIZE * SCALE), 0)
        self.d = ImageDraw.Draw(self.im)

    def line(self, pts, ink=255, wide=WIDE):
        p = [(x * SCALE, y * SCALE) for x, y in pts]
        self.d.line(p, fill=ink, width=round(wide * SCALE), joint='curve')
        r = wide * SCALE / 2
        for x, y in p:
            self.d.ellipse((x - r, y - r, x + r, y + r), fill=ink)

    def fill(self, pts, ink=255):
        self.d.polygon([(x * SCALE, y * SCALE) for x, y in pts], fill=ink)

    def save(self, name):
        a = self.im.resize((SIZE, SIZE), Image.LANCZOS)
        out = Image.new('RGBA', (SIZE, SIZE), (255, 255, 255, 0))
        out.putalpha(a)
        os.makedirs(OUT, exist_ok=True)
        out.save(os.path.join(OUT, 'kural_' + name + '.png'))


def curve(*p, steps=40):
    """Bezier örnekleri, iki uç dâhil."""
    out = []
    for i in range(steps + 1):
        q, t = list(p), i / steps
        while len(q) > 1:
            q = [((1 - t) * a[0] + t * b[0], (1 - t) * a[1] + t * b[1]) for a, b in zip(q, q[1:])]
        out.append(q[0])
    return out


def flame():
    p = Pen()
    p.line(curve((66, 14), (70, 38), (102, 50), (100, 82)) + curve((100, 82), (99, 104), (82, 115), (64, 115))
           + curve((64, 115), (44, 115), (28, 102), (28, 80)) + curve((28, 80), (28, 64), (38, 56), (42, 44))
           + curve((42, 44), (48, 50), (52, 54), (54, 60)) + curve((54, 60), (62, 48), (68, 34), (66, 14)))
    p.fill(curve((64, 74), (76, 84), (82, 92), (76, 104)) + curve((76, 104), (68, 110), (58, 110), (52, 102)) + curve((52, 102), (48, 92), (58, 86), (64, 74)), 110)
    p.save('flame')


def barrel():
    p = Pen()
    top = [(64 + 34 * math.cos(a), 28 + 11 * math.sin(a)) for a in (i * math.pi / 32 for i in range(65))]
    p.line(top)
    p.line([(30, 28), (30, 100)] + [(64 - 34 * math.cos(a), 100 + 12 * math.sin(a)) for a in (i * math.pi / 32 for i in range(33))] + [(98, 28)])
    p.line([(64 - 34 * math.cos(a), 63 + 11 * math.sin(a)) for a in (i * math.pi / 32 for i in range(33))], 150)
    p.save('barrel')


def spark():
    p = Pen()
    for i in range(8):
        a = i * math.pi / 4
        near, far = (20, 52) if i % 2 == 0 else (24, 42)
        c, s = math.cos(a), math.sin(a)
        p.line([(64 + near * c, 64 + near * s), (64 + far * c, 64 + far * s)], 255 if i % 2 == 0 else 150)
    p.fill([(64 + 10 * math.cos(i * math.pi / 16), 64 + 10 * math.sin(i * math.pi / 16)) for i in range(32)])
    p.save('spark')


def storm():
    p = Pen()

    def gust(y, x0, x1, r, up, ink=255):
        s = -1 if up else 1
        p.line([(x0, y), (x1, y)] + [(x1 + r * math.sin(a), y + s * (r - r * math.cos(a))) for a in (i * math.pi * 1.25 / 30 for i in range(31))], ink)
    gust(50, 14, 78, 17, True)
    gust(70, 26, 96, 16, False)
    p.line([(14, 90), (62, 90)], 150)
    p.save('storm')


def cabin():
    p = Pen()
    p.line([(18, 14), (110, 14)], 150)
    p.line([(64, 14), (64, 36)])
    p.line([(26, 36), (102, 36), (102, 112), (26, 112), (26, 36)])
    p.line([(64, 52), (64, 98)], 150)
    p.save('cabin')


def tilt():
    p = Pen()
    a = math.radians(-14)

    def r(x, y):
        return 64 + x * math.cos(a) - y * math.sin(a), 62 + x * math.sin(a) + y * math.cos(a)
    p.line([r(-48, 0), r(48, 0)])
    p.fill([(64, 74), (42, 108), (86, 108)])
    p.line([(64, 76), (44, 108), (84, 108), (64, 76)])
    p.line([r(-20, -20), r(20, -20)], 150)
    p.line([r(6, -34), r(20, -20), r(6, -6)][:3], 150)
    p.save('tilt')


def snow():
    p = Pen()
    for i in range(3):
        a = i * math.pi / 3 + math.pi / 2
        c, s = math.cos(a), math.sin(a)
        p.line([(64 - 50 * c, 64 - 50 * s), (64 + 50 * c, 64 + 50 * s)], wide=9)
        for e in (1, -1):
            x, y = 64 + e * 30 * c, 64 + e * 30 * s
            for b in (a - .8, a + .8):
                p.line([(x, y), (x + e * 17 * math.cos(b), y + e * 17 * math.sin(b))], wide=8)
    p.save('snow')


if __name__ == '__main__':
    for f in (flame, barrel, spark, storm, cabin, tilt, snow):
        f()
    print('7 simge:', OUT)
