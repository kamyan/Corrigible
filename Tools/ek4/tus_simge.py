#!/usr/bin/env python3
"""Ek 4 · E2 · 3b (K35): MASA tuşunun simgesi (masa lambası silüeti) vektörden çizilir.

Kaynak `Art/Siginak/Textures/tx_key_desk.png`: 128 × 128 RGBA, renk beyaz, şekil yalnız alfada (saydam zemin). `Rev3TextureBaker.KeyIconTile`
#1E1B16 mürekkebi bu alfayla #E9DDBE karonun üstüne karıştırır (`BakeKeyIcon("desk")`); opak ya da krem zeminli kaynak bütün karoyu
koyu çıkarırdı. Öbür tuş simgeleri `SiginakTextureBaker.KeyIcons`'tan gelir; MASA oradan yazılmaz (`HandDrawnKeyIcons`).

Şekil `hedef/K1.png`'deki MASA karosundan ölçüldü (karo köşeleri TL (1106,5; 920), TR (1142; 920), BL (1111,5; 956,5), BR (1146,5; 956,5);
satır satır sol ve sağ kenar arasında doğrusal u, v = (y − 920) / 36,5; KAPI karosunda kapı çerçevesi aynı eşlemeyle dokunun çerçevesine
±0,03 oturuyor, yani karo = doku). Koordinatlar dokunun birimi (u sağa, v aşağı, 0…1):
  · abajur: yarım disk, merkez (0,43; 0,425), yarıçap (0,227; 0,235), düz alt kenar v 0,425 (tasarım satır 927–935, x 1116–1131)
  · kol: abajurun sağ altından (0,56; 0,41) eğrilip (0,70; 0,58)'e iner, sonra düz (0,70; 0,76)'ya; kalınlık 0,062 (≈ 2 px)
  · ayak: kolun dibinde u 0,60–0,80, v 0,745–0,80 (satır 947–948, x 1131–1139)
  · taban: yuvarlak uçlu çizgi u 0,07–0,94, v 0,816 ± 0,035 (satır 948–951, x 1113–1143)

Kullanım (proje kökünden; girdiler argüman):
  Tools/ek4-python -I Tools/ek4/tus_simge.py ciz <cikti.png> [--boy 128] [--ornek 8]
      Simgeyi çizer (beyaz, alfa = kapsama; --ornek × süper örnekleme, kutu süzgeciyle küçültülür) ve alfa kapsamasını yazar.
  Tools/ek4-python -I Tools/ek4/tus_simge.py onizle <simge.png> <hedef.png> <cikti.png>
      Karonun pişmiş hâli (#E9DDBE zemin, #1E1B16 mürekkep) ile tasarımın MASA karosu yan yana, × 8.
Çıktı belirlenimci. numpy, Pillow.
"""
import sys, argparse
import numpy as np
from PIL import Image

SHAPE = {
    "dome": {"c": (0.43, 0.425), "r": (0.227, 0.235)},
    "arm": {"p": [(0.56, 0.41), (0.665, 0.44), (0.70, 0.50), (0.70, 0.58)], "down_to": 0.76, "w": 0.062},
    "foot": {"u": (0.60, 0.80), "v": (0.745, 0.80), "r": 0.02},
    "base": {"u": (0.07, 0.94), "v": 0.816, "h": 0.07},
}


def bezier(p, n=64):
    p = np.asarray(p, float)
    t = np.linspace(0, 1, n)[:, None]
    u = 1 - t
    return u ** 3 * p[0] + 3 * u * u * t * p[1] + 3 * u * t * t * p[2] + t ** 3 * p[3]


def seg_dist(px, py, a, b):
    """Noktaların (px, py) a–b doğru parçasına uzaklığı."""
    ax, ay = a
    bx, by = b
    dx, dy = bx - ax, by - ay
    l2 = max(dx * dx + dy * dy, 1e-12)
    t = np.clip(((px - ax) * dx + (py - ay) * dy) / l2, 0, 1)
    return np.hypot(px - (ax + t * dx), py - (ay + t * dy))


def draw(size=128, ss=8):
    n = size * ss
    c = (np.arange(n) + 0.5) / n
    u, v = np.meshgrid(c, c)
    m = np.zeros((n, n), bool)
    d = SHAPE["dome"]
    cu, cv = d["c"]
    ru, rv = d["r"]
    m |= (((u - cu) / ru) ** 2 + ((v - cv) / rv) ** 2 <= 1) & (v <= cv)
    a = SHAPE["arm"]
    pts = list(map(tuple, bezier(a["p"]))) + [(a["p"][-1][0], a["down_to"])]
    dist = np.full((n, n), np.inf)
    for p, q in zip(pts[:-1], pts[1:]):
        dist = np.minimum(dist, seg_dist(u, v, p, q))
    m |= dist <= a["w"] / 2
    f = SHAPE["foot"]
    (u0, u1), (v0, v1), r = f["u"], f["v"], f["r"]
    inner = (u >= u0 + r) & (u <= u1 - r) & (v >= v0) & (v <= v1)
    inner |= (u >= u0) & (u <= u1) & (v >= v0 + r) & (v <= v1)
    for cx in (u0 + r, u1 - r):
        inner |= np.hypot(u - cx, v - (v0 + r)) <= r
    m |= inner
    b = SHAPE["base"]
    m |= seg_dist(u, v, (b["u"][0] + b["h"] / 2, b["v"]), (b["u"][1] - b["h"] / 2, b["v"])) <= b["h"] / 2
    alpha = m.reshape(size, ss, size, ss).mean((1, 3))
    rgba = np.zeros((size, size, 4), np.uint8)
    rgba[..., :3] = 255
    rgba[..., 3] = np.round(alpha * 255).astype(np.uint8)
    return rgba, float(alpha.mean())


def cmd_ciz(a):
    rgba, cover = draw(a.boy, a.ornek)
    Image.fromarray(rgba, "RGBA").save(a.cikti)
    print(f"{a.cikti}: {a.boy} × {a.boy}, beyaz, alfa kapsaması %{cover * 100:.1f}")


def cmd_onizle(a):
    src = np.asarray(Image.open(a.simge).convert("RGBA")).astype(float) / 255
    al = src[..., 3:4]
    tile = np.array([0xE9, 0xDD, 0xBE]) / 255 * (1 - al) + np.array([0x1E, 0x1B, 0x16]) / 255 * al
    t = Image.fromarray(np.round(tile * 255).astype(np.uint8), "RGB").resize((37 * 8, 37 * 8), Image.LANCZOS)
    h = Image.open(a.hedef).convert("RGB").crop((1104, 917, 1150, 960)).resize((46 * 8, 43 * 8), Image.NEAREST)
    out = Image.new("RGB", (t.width + h.width + 16, max(t.height, h.height)), (255, 0, 255))
    out.paste(h, (0, 0))
    out.paste(t, (h.width + 16, 0))
    out.save(a.cikti)
    print(a.cikti)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="komut", required=True)
    p = sub.add_parser("ciz"); p.add_argument("cikti"); p.add_argument("--boy", type=int, default=128); p.add_argument("--ornek", type=int, default=8)
    p.set_defaults(f=cmd_ciz)
    p = sub.add_parser("onizle"); p.add_argument("simge"); p.add_argument("hedef"); p.add_argument("cikti"); p.set_defaults(f=cmd_onizle)
    a = ap.parse_args()
    a.f(a)


if __name__ == "__main__":
    main()
