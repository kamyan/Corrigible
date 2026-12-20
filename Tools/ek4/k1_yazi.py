#!/usr/bin/env python3
"""Ek 4 · E2 · K1 yazı ölçümü (E2 plan §0e, §6a; analistin _yazi/lines.py ve seg.py birleşimi).

Bir görüntünün bir bölgesindeki yazının satırlarını ve sözcük/öbek kesimlerini bulur: satırın üst ve alt kenarı (büyük harfli satırda alt
kenar = taban, yükseklik = büyük harf yüksekliği), sol ve sağ mürekkep x'i, mürekkep renginin ortancası. §2.7 denetimi (tasarım ↔ Unity
yazı boyu, taban ve sol hiza) için.

Kullanım (proje kökünden; girdiler argüman):
  Tools/ek4-python -I Tools/ek4/k1_yazi.py satir <png> X0,Y0,X1,Y1 [--esik L] [--acik] [--min-satir 2]
      Satır profili: kutudaki her satır (üst, alt, yükseklik, sol, sağ, renk, piksel). Eşik verilmezse zemin ortancası ∓ 60 (L = RGB ortalaması).
      --acik: koyu zeminde açık yazı.
  Tools/ek4-python -I Tools/ek4/k1_yazi.py bolut <png> X0,Y0,X1,Y1 --esik L [--bosluk 8] [--acik]
      Sütun kesimi: aralarında --bosluk px'ten geniş boşluk olan mürekkep öbekleri (sözcük ya da harf grubu): x0, x1, genişlik, üst, alt, renk.
  Tools/ek4-python -I Tools/ek4/k1_yazi.py iki <unity.png> <hedef.png> X0,Y0,X1,Y1 [--esik L] [--acik] [--hedef-kutu X0,Y0,X1,Y1]
      Aynı kutunun satırları iki görüntüde yan yana ve farkları (taban, büyük harf yüksekliği, sol x; Unity − tasarım).
      --hedef-kutu: tasarımda kutu başka yerdeyse.
Çıktı metin; belirlenimci. numpy, Pillow.
"""
import sys, argparse
import numpy as np
from PIL import Image


def load(src):
    return np.asarray(Image.open(src).convert('RGB')).astype(int)


def box_of(text):
    v = tuple(int(float(x)) for x in text.split(','))
    if len(v) != 4:
        sys.exit("kutu X0,Y0,X1,Y1 olmalı: " + text)
    return v


def lines(a, box, thr=None, dark=True, minrow=2):
    """Satırlar (lines.py): mürekkep maskesinin satır toplamı minrow'u aşan ardışık satırlar."""
    x0, y0, x1, y1 = box
    r = a[y0:y1, x0:x1]
    L = r.mean(2)
    bg = float(np.median(L))
    if thr is None:
        thr = bg - 60 if dark else bg + 60
    m = (L < thr) if dark else (L > thr)
    rows = m.sum(1)
    out, s = [], None
    for i, v in enumerate(list(rows) + [0]):
        if v >= minrow and s is None:
            s = i
        if v < minrow and s is not None:
            seg = m[s:i]
            xs = np.where(seg.any(0))[0]
            px = r[s:i][seg]
            col = np.median(px, 0).astype(int) if len(px) else None
            out.append(dict(ust=y0 + s, alt=y0 + i - 1, h=i - s, sol=x0 + int(xs.min()), sag=x0 + int(xs.max()),
                            renk='#%02X%02X%02X' % tuple(col) if col is not None else None, n=int(seg.sum())))
            s = None
    return bg, thr, out


def segments(a, box, thr, gap=8, dark=True):
    """Sütun öbekleri (seg.py)."""
    x0, y0, x1, y1 = box
    r = a[y0:y1, x0:x1]
    L = r.mean(2)
    m = (L < thr) if dark else (L > thr)
    cols = m.any(0)
    groups, s, last = [], None, -99
    for i, c in enumerate(list(cols) + [False]):
        if c:
            if s is None:
                s = i
            last = i
        elif s is not None and i - last > gap:
            groups.append((s, last))
            s = None
    if s is not None:
        groups.append((s, last))
    out = []
    for gs, ge in groups:
        sub = m[:, gs:ge + 1]
        ys = np.where(sub.any(1))[0]
        px = r[:, gs:ge + 1][sub]
        col = np.median(px, 0).astype(int)
        out.append(dict(x0=x0 + gs, x1=x0 + ge, w=ge - gs + 1, ust=y0 + int(ys.min()), alt=y0 + int(ys.max()), renk='#%02X%02X%02X' % tuple(col)))
    return out


def fmt_line(o):
    return f"üst {o['ust']} · alt (taban) {o['alt']} · yükseklik {o['h']} · sol {o['sol']} · sağ {o['sag']} · genişlik {o['sag'] - o['sol'] + 1} · renk {o['renk']} · {o['n']} px"


def cmd_satir(a):
    bg, thr, out = lines(load(a.png), box_of(a.kutu), a.esik, not a.acik, a.min_satir)
    print(f"zemin L {bg:.1f} · eşik {thr:.1f} · {len(out)} satır")
    for i, o in enumerate(out, 1):
        print(f"  {i}. {fmt_line(o)}")


def cmd_bolut(a):
    out = segments(load(a.png), box_of(a.kutu), a.esik, a.bosluk, not a.acik)
    print(f"{len(out)} öbek")
    for i, o in enumerate(out, 1):
        print(f"  {i}. x {o['x0']}…{o['x1']} (genişlik {o['w']}) · y {o['ust']}…{o['alt']} · renk {o['renk']}")


def cmd_iki(a):
    box = box_of(a.kutu)
    hbox = box_of(a.hedef_kutu) if a.hedef_kutu else box
    bu, tu, ou = lines(load(a.unity), box, a.esik, not a.acik, a.min_satir)
    bh, th, oh = lines(load(a.hedef), hbox, a.esik, not a.acik, a.min_satir)
    print(f"Unity: zemin L {bu:.1f}, eşik {tu:.1f}, {len(ou)} satır · tasarım: zemin L {bh:.1f}, eşik {th:.1f}, {len(oh)} satır")
    print("| # | Unity taban / yükseklik / sol / genişlik | tasarım | Δ taban | Δ yükseklik | Δ sol | Δ genişlik |")
    print("|---|---|---|---|---|---|---|")
    for i in range(max(len(ou), len(oh))):
        u = ou[i] if i < len(ou) else None
        h = oh[i] if i < len(oh) else None
        cu = f"{u['alt']} / {u['h']} / {u['sol']} / {u['sag'] - u['sol'] + 1}" if u else "-"
        ch = f"{h['alt']} / {h['h']} / {h['sol']} / {h['sag'] - h['sol'] + 1}" if h else "-"
        if u and h:
            d = (u['alt'] - h['alt'], u['h'] - h['h'], u['sol'] - h['sol'], (u['sag'] - u['sol']) - (h['sag'] - h['sol']))
            print(f"| {i + 1} | {cu} | {ch} | {d[0]:+d} | {d[1]:+d} | {d[2]:+d} | {d[3]:+d} |")
        else:
            print(f"| {i + 1} | {cu} | {ch} | | | | |")


def main(argv=None):
    ap = argparse.ArgumentParser(description="K1 yazı ölçümü (Ek 4 · E2)")
    sub = ap.add_subparsers(dest="komut", required=True)
    p = sub.add_parser("satir"); p.add_argument("png"); p.add_argument("kutu")
    p.add_argument("--esik", type=float); p.add_argument("--acik", action="store_true"); p.add_argument("--min-satir", type=int, default=2)
    p.set_defaults(f=cmd_satir)
    p = sub.add_parser("bolut"); p.add_argument("png"); p.add_argument("kutu"); p.add_argument("--esik", type=float, required=True)
    p.add_argument("--bosluk", type=int, default=8); p.add_argument("--acik", action="store_true"); p.set_defaults(f=cmd_bolut)
    p = sub.add_parser("iki"); p.add_argument("unity"); p.add_argument("hedef"); p.add_argument("kutu")
    p.add_argument("--hedef-kutu"); p.add_argument("--esik", type=float); p.add_argument("--acik", action="store_true")
    p.add_argument("--min-satir", type=int, default=2); p.set_defaults(f=cmd_iki)
    a = ap.parse_args(argv)
    a.f(a)


if __name__ == "__main__":
    main()
