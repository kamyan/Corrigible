#!/usr/bin/env python3
"""Ek 4 · E2 · K1 izdüşümü ve yerleşim uydurmaları (E2 plan §0.3, §0e; analist betiklerinin birleşimi).

K1 kamerası (PROMPT_rev6_ek4 §5.1, plan §0.3): C = (0; 1,52; −0,15), dönüş 0, f = 1000 px, ana nokta (960, 190), 1920 × 1080.
  d = z + 0,15 · u = 960 + 1000·x / d · v = 190 + 1000·(1,52 − y) / d
SiginakRoom, Shell ve Desk dünya kökünde (birim dönüşüm); Freed board kökü (0; 0; −0,0014); CRT desk (1,5; 0; 1,72), Y 35°.

Kullanım (proje kökünden; girdiler argüman, sabit yol yok):
  Tools/ek4-python -I Tools/ek4/k1_yerlesim.py izdusum X,Y,Z [X,Y,Z ...]
      Dünya noktalarının K1 pikseli (u, v) ve derinliği d.
  Tools/ek4-python -I Tools/ek4/k1_yerlesim.py geri U,V (--z Z | --y Y) [U,V ...]
      Piksel → düşey düzlem z = Z ya da yatay düzlem y = Y üstündeki dünya noktası; ayrıca 1 px'in o düzlemde kaç mm olduğu.
  Tools/ek4-python -I Tools/ek4/k1_yerlesim.py geri --tablo
      Analizin (yerlesim §5.1) tasarım kutularının geri izdüşüm tablosu (geriizdusum.py).
  Tools/ek4-python -I Tools/ek4/k1_yerlesim.py raf [--girdi raf.json]
      Sayaç rafı uydurması (rafcoz.py): altı plaka merkezi ve rafın iki ön-alt köşesi (dünya, bugünkü sahne) → tasarım pikselleri.
      Düzgün ölçek s ve öteleme t: serbest, masaya oturan (ty = 0,76·(1 − s)) ve s = 1. Sonra plaka düzlemi (hesap.py):
      plakaların dünya yeri, bank yereli, 1 px = mm.
  Tools/ek4-python -I Tools/ek4/k1_yerlesim.py ray [--girdi ray.json]
      Anahtar rayı uydurması (raycoz.py): üç tuş kapağının görünür merkezi → tasarım pikselleri; ray kökü etrafında ölçek + öteleme.
  Tools/ek4-python -I Tools/ek4/k1_yerlesim.py teleks [--girdi teleks.json]
      Teleks daktilosu uydurması (dakcoz.py): bugünkü karedeki üç özellik (y düzlemleriyle geri izdüşülür) → tasarım pikselleri;
      kök etrafında ölçek, öteleme ve yaw. Sonra fişin (Physical receipt) yeni dünya yeri (hesap.py).
  Tools/ek4-python -I Tools/ek4/k1_yerlesim.py pano-kose --kutu MINX,MINY,MINZ:MAXX,MAXY,MAXZ [--kutu ...]
                                                     [--kok X,Y,Z] [--yaw DERECE] [--sinir -8] [--json kutular.json]
      Sekiz köşe denetimi: her kutunun (kök yereli; kök ve yaw verilmezse dünya) sekiz köşesi K1'e izdüşülür; en sağ u, en alt v ve
      bütün köşelerin u < sınır (K1 kadrajının solunda) olup olmadığı. --json: [{"ad": …, "min": [x,y,z], "max": [x,y,z]}, …].
  Tools/ek4-python -I Tools/ek4/k1_yerlesim.py pano-kose --tara --kutu … [--yawlar 270,300,312.14] [--xmin -2.215] [--zmax 2.28]
      t5.py taraması: kök (x, z) ızgarasında kutuların hepsi u < sınır, dünya x ≥ xmin, z ≤ zmax olan, her yaw için en büyük z'li kök.
  Tools/ek4-python -I Tools/ek4/k1_yerlesim.py hesap
      hesap.py'nin öbür satırları: KURTARILAN BÖLGELER yuvaları, İFŞA iç yerleşimi, duvar şablonu, afiş.

Sayılar analizin (1 Aralık 2026, E2 plan araclar/) girdileri; --girdi ile JSON'dan değiştirilir (anahtarlar betikteki sözlüklerle aynı).
Çıktı metin; belirlenimci. numpy, scipy.
"""
import sys, json, math, argparse
import numpy as np

C = np.array([0.0, 1.52, -0.15])
F, CX, CY, W, H = 1000.0, 960.0, 190.0, 1920, 1080


def proj(P):
    """Dünya noktaları (N × 3) → (N × 2) piksel."""
    P = np.atleast_2d(np.asarray(P, float))
    d = P - C
    return np.stack([CX + F * d[:, 0] / d[:, 2], CY - F * d[:, 1] / d[:, 2]], 1)


def depth(P):
    return np.atleast_2d(np.asarray(P, float))[:, 2] - C[2]


def on_z(u, v, z):
    """Piksel → düşey düzlem z."""
    d = z - C[2]
    return np.array([(u - CX) / F * d, C[1] - (v - CY) / F * d, z])


def on_y(u, v, y):
    """Piksel → yatay düzlem y."""
    t = (C[1] - y) / ((v - CY) / F)
    return np.array([(u - CX) / F * t, y, C[2] + t])


def Ry(deg):
    a = math.radians(deg)
    c, s = math.cos(a), math.sin(a)
    return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])


def vec(text):
    return np.array([float(x) for x in text.split(',')])


def r(x, n=4):
    return np.round(np.asarray(x, float), n).tolist()


def load(defaults, path):
    if not path:
        return defaults
    with open(path, encoding='utf-8') as f:
        d = json.load(f)
    out = dict(defaults)
    out.update(d)
    return out


# ------------------------------------------------------------------ izdusum / geri

def cmd_izdusum(a):
    for p in a.noktalar:
        P = vec(p)
        uv = proj(P)[0]
        print(f'({P[0]:.4f}; {P[1]:.4f}; {P[2]:.4f}) → u {uv[0]:.1f} v {uv[1]:.1f} · d {depth(P)[0]:.4f} m · 1 px = {depth(P)[0]:.4f} mm '
              f'{"(kadrajda)" if 0 <= uv[0] < W and 0 <= uv[1] < H else "(kadraj dışı)"}')


GERI_TABLO = [
    ("Duvar şablonu", "z", 2.298, (178, 472, 50, 82), (-1.554, 1.824, 2.298), (720, 78)),
    ("Kurtarılan bölgeler", "z", 2.27, (42, 578, 138, 470), (-1.573, 1.244, 2.27), (1297, 803)),
    ("Doktrin afişi", "z", 2.296, (838, 1030, 3, 262), (-0.064, 1.661, 2.296), (470, 634)),
    ("YZ ALARMI", "z", 2.25, (625, 915, 278, 476), (-0.456, 1.071, 2.25), (696, 475)),
    ("İFŞA kutusu", "z", 2.25, (977, 1228, 276, 477), (0.342, 1.072, 2.25), (602, 482)),
    ("İFŞA tepe lambası", "z", 2.20, (1085, 1115, 240, 275), (0.329, 1.361, 2.20), (70, 82)),
    ("Son şalter kutusu", "z", 2.20, (1425, 1640, 197, 420), (1.345, 1.242, 2.20), (505, 524)),
    ("Son şalter levhası", "z", 2.29, (1408, 1601, 47, 143), (1.329, 1.752, 2.29), (471, 234)),
    ("CRT ekranı (kesik)", "z", 1.90, (1690, 1920, 380, 560), (1.732, 0.946, 1.90), (472, 369)),
    ("Masa lambası tabanı", "y", 0.86, (1295, 1430, 455, 500), (0.857, 0.86, 1.979), (287, None)),
    ("Sayaç rafı", "y", 0.76, (498, 1440, 515, 668), (0.014, 0.76, 1.44), (1498, None)),
    ("Harita", "y", 0.761, (470, 1440, 677, 865), (-0.006, 0.761, 0.974), (1090, None)),
    ("Anahtar rayı", "y", 0.76, (450, 1385, 875, 1000), (-0.04, 0.76, 0.788), (877, None)),
    ("Teleks daktilosu (kesik)", "y", 0.76, (0, 470, 600, 1000), (-0.68, 0.76, 0.788), (441, None)),
    ("EVRAK tepsisi", "y", 0.76, (1365, 1655, 640, 775), (0.715, 0.76, 1.149), (377, None)),
    ("Vardiya şalteri (kesik)", "y", 0.76, (1608, 1900, 880, 945), (0.678, 0.76, 0.704), (249, None)),
]


def cmd_geri(a):
    if a.tablo:
        print("| Nesne | düzlem | geri izdüşüm | tablo (PROMPT §5.1) | fark (cm) | ölçü (mm) bu / tablo |")
        print("|---|---|---|---|---|---|")
        for name, pl, val, (x0, x1, y0, y1), tab, (tw, th) in GERI_TABLO:
            if pl == "z":
                c = on_z((x0 + x1) / 2, (y0 + y1) / 2, val)
                d = val - C[2]
                sz = f"{(x1 - x0) / F * d * 1000:.0f} × {(y1 - y0) / F * d * 1000:.0f} / {tw} × {th}"
            else:
                c = on_y((x0 + x1) / 2, y1, val)
                t = (C[1] - val) / ((y1 - CY) / F)
                sz = f"{(x1 - x0) / F * t * 1000:.0f} / {tw}"
            diff = np.linalg.norm(c - np.array(tab)) * 100
            print(f"| {name} | {pl}={val} | ({c[0]:.3f}; {c[1]:.3f}; {c[2]:.3f}) | ({tab[0]}; {tab[1]}; {tab[2]}) | {diff:.1f} | {sz} |")
        print("vardiya şalteri v=1080 (tablonun kare altı) ile:", r(on_y((1608 + 1900) / 2, 1080, 0.76), 3),
              "· v=945 (plaka alt kenarı) ile:", r(on_y((1608 + 1900) / 2, 945, 0.76), 3))
        return
    if (a.z is None) == (a.y is None):
        sys.exit("geri: --z ya da --y (biri) gerekli")
    for p in a.pikseller:
        u, v = vec(p)
        if a.z is not None:
            w = on_z(u, v, a.z)
            mm = (a.z - C[2])
        else:
            w = on_y(u, v, a.y)
            mm = (w[2] - C[2])
        print(f'({u:.1f}, {v:.1f}) → ({w[0]:.4f}; {w[1]:.4f}; {w[2]:.4f}) · 1 px ≈ {mm:.4f} mm')


# ------------------------------------------------------------------ uydurmalar

def _lsq(fun, x0):
    from scipy.optimize import least_squares
    return least_squares(fun, x0)


RAF = {
    # Bugünkü sahne: altı plakanın merkezi (dünya) ve rafın iki ön-alt köşesi; tasarımdaki pikselleri
    "plakalar_x": [-0.6431959, -0.38591757, -0.12863919, 0.12863919, 0.38591757, 0.6431959],
    "plaka_y": 0.95158875, "plaka_z": 1.7598753,
    "plaka_px": [[590.5, 543], [738.5, 543], [885.5, 543], [1036, 543], [1182, 543], [1331, 543]],
    "koseler": [[-0.8, 0.76, 1.671], [0.8, 0.76, 1.671]], "kose_px": [[498, 668], [1440, 668]],
    "masa_y": 0.76,
    # Plaka düzlemi (hesap.py): seçilen uydurma ve plaka genişlikleri (px)
    "secilen_s": 0.935, "secilen_t": [0.0045, 0.049, -0.1415], "plaka_genislik_px": [137, 146, 142],
}


def cmd_raf(a):
    g = load(RAF, a.girdi)
    plates = np.array([[x, g["plaka_y"], g["plaka_z"]] for x in g["plakalar_x"]])
    P = np.vstack([plates, np.array(g["koseler"])])
    Q = np.vstack([np.array(g["plaka_px"]), np.array(g["kose_px"])])
    y0 = g["masa_y"]
    print("bugün izdüşüm plakalar:", np.round(proj(plates), 1).tolist())
    print("bugün izdüşüm köşeler:", np.round(proj(np.array(g["koseler"])), 1).tolist())

    def res(p, fixy=False):
        s, tx, ty, tz = p
        if fixy:
            ty = y0 * (1 - s)
        return (proj(s * P + np.array([tx, ty, tz])) - Q).ravel()

    for fixy in (False, True):
        sol = _lsq(lambda p: res(p, fixy), [1, 0, 0, -0.2])
        s, tx, ty, tz = sol.x
        if fixy:
            ty = y0 * (1 - s)
        e = res(sol.x, fixy).reshape(-1, 2)
        print(("masaya oturur (ty = %.2f·(1 − s))" % y0 if fixy else "serbest"),
              "s=%.4f t=(%.4f, %.4f, %.4f)" % (s, tx, ty, tz), "artık px en çok %.1f rms %.1f" % (np.abs(e).max(), np.sqrt((e ** 2).mean())))
        print("   artıklar:", np.round(e, 1).tolist())
        print("   raf ön-alt kenarı →", r(s * np.array([0, y0, g["koseler"][0][2]]) + [tx, ty, tz]))
    sol = _lsq(lambda p: res([1, p[0], 0, p[1]]), [0, -0.2])
    e = res([1, sol.x[0], 0, sol.x[1]]).reshape(-1, 2)
    print("s=1, ty=0: t=(%.4f, 0, %.4f) artık en çok %.1f" % (sol.x[0], sol.x[1], np.abs(e).max()), np.round(e, 1).tolist())

    s, t = g["secilen_s"], np.array(g["secilen_t"])
    zp = g["plaka_z"] * s + t[2]
    d = zp - C[2]
    print(f"== Plaka düzlemi (s={s}, t={r(t)}): z {zp:.4f}, derinlik {d:.4f} m → 1 px = {d:.4f} mm; tuval ölçeği (bank yereli) = {d / F / s:.6f}")
    for (u, v) in g["plaka_px"]:
        x = (u - CX) / F * d
        y = C[1] - (v - CY) / F * d
        print(f"  u {u} dünya ({x:.4f}; {y:.4f}; {zp:.4f}) bank yereli ({(x - t[0]) / s:.4f}; {(y - t[1]) / s:.4f})")
    for w in g["plaka_genislik_px"]:
        print(f"  plaka {w} px = {w * d:.1f} mm")
    for px in (26, 40, 16):
        print(f"  {px} px = {px * d:.1f} mm")


RAY = {
    # Üç tuş kapağının görünür merkezi (soket + (0; 0,022; −0,01)), tasarım pikselleri, ray kökü
    "tuslar": [[-0.441, 0.815, 0.871], [-0.141, 0.815, 0.871], [0.159, 0.815, 0.871]],
    "tus_px": [[507, 955], [818, 950], [1125, 948]],
    "kok": [-0.04, 0.76, 0.9042],
}


def cmd_ray(a):
    g = load(RAY, a.girdi)
    keys, Q, O = np.array(g["tuslar"]), np.array(g["tus_px"], float), np.array(g["kok"])
    print("bugün tuş merkezleri px:", np.round(proj(keys), 1).tolist())

    def res(p):
        s, tx, tz = p
        return (proj(O + s * (keys - O) + np.array([tx, 0.0, tz])) - Q).ravel()

    sol = _lsq(res, [1, 0, -0.05])
    s, tx, tz = sol.x
    print("ölçek s=%.3f, öteleme (%.4f, 0, %.4f) → kök (%.4f, %.2f, %.4f); artık %s" % (s, tx, tz, O[0] + tx, O[1], O[2] + tz, np.round(res(sol.x).reshape(-1, 2), 1).tolist()))
    sol = _lsq(lambda p: res([1, p[0], p[1]]), [0, -0.05])
    print("s=1: öteleme (%.4f, 0, %.4f) → kök (%.4f, %.2f, %.4f); artık %s" % (sol.x[0], sol.x[1], O[0] + sol.x[0], O[1], O[2] + sol.x[1], np.round(res([1, *sol.x]).reshape(-1, 2), 1).tolist()))

    def res2(p):
        return (proj(keys + np.array(p)) - Q).ravel()

    sol = _lsq(res2, [0, 0, -0.05])
    print("s=1, y serbest: öteleme %s artık %s" % (r(sol.x), np.round(res2(sol.x).reshape(-1, 2), 1).tolist()))


TELEKS = {
    # Bugünkü karedeki üç özellik (u, v, düzlem y): sol / sağ kırmızı tuş, gövdenin sağ-ön alt köşesi; tasarım pikselleri
    "bugun": {"L": [150, 850, 0.885], "R": [490, 795, 0.885], "K": [565, 955, 0.76]},
    "tasarim": {"L": [45, 830], "R": [415, 795], "K": [465, 995]},
    "kok": [-0.765, 0.76, 1.21], "kok_yaw": 348.0,
    # Fiş (Physical receipt) dünya yeri bugün; yeni kök ve yaw farkı (hesap.py)
    "fis": [-0.8124, 0.966, 1.2406], "yeni_kok": [-0.809, 0.76, 1.258], "yeni_yaw_fark": 8.7, "olcekler": [1.0, 1.108],
}


def cmd_teleks(a):
    g = load(TELEKS, a.girdi)
    P = np.array([on_y(*g["bugun"][k]) for k in "LRK"])
    Q = np.array([g["tasarim"][k] for k in "LRK"], float)
    O = np.array(g["kok"])

    def model(p):
        s, dx, dz, dyaw = p
        return O + (Ry(dyaw) @ (s * (P - O)).T).T + np.array([dx, 0, dz])

    res = lambda p: (proj(model(p)) - Q).ravel()
    sol = _lsq(res, [1, 0, 0, 0])
    s, dx, dz, dyaw = sol.x
    print("serbest: s=%.3f Δ=(%.3f, 0, %.3f) Δyaw=%.1f° artık %s" % (s, dx, dz, dyaw, np.round(res(sol.x).reshape(-1, 2), 1).tolist()))
    print("  → kök (%.3f, %.2f, %.3f), yaw %.1f°, ölçek %.3f" % (O[0] + dx, O[1], O[2] + dz, (g["kok_yaw"] + dyaw) % 360, s))
    sol = _lsq(lambda p: res([1, *p]), [0, 0, 0])
    dx, dz, dyaw = sol.x
    print("s=1: Δ=(%.3f, 0, %.3f) Δyaw=%.1f° artık %s" % (dx, dz, dyaw, np.round(res([1, *sol.x]).reshape(-1, 2), 1).tolist()))
    print("  → kök (%.3f, %.2f, %.3f), yaw %.1f°" % (O[0] + dx, O[1], O[2] + dz, (g["kok_yaw"] + dyaw) % 360))
    rel = np.array(g["fis"]) - O
    On = np.array(g["yeni_kok"])
    for sc in g["olcekler"]:
        pn = On + Ry(g["yeni_yaw_fark"]) @ (rel * sc)
        print("  fiş (katı: yaw +%.1f, öteleme) ölçek %s → %s" % (g["yeni_yaw_fark"], sc, r(pn)))


# ------------------------------------------------------------------ sekiz köşe

def corners(mn, mx):
    return np.array([[x, y, z] for x in (mn[0], mx[0]) for y in (mn[1], mx[1]) for z in (mn[2], mx[2])])


def boxes_of(a):
    out = []
    for i, k in enumerate(a.kutu or []):
        lo, hi = k.split(':')
        out.append((f"kutu {i + 1}", vec(lo), vec(hi)))
    if a.json:
        with open(a.json, encoding='utf-8') as f:
            for i, b in enumerate(json.load(f)):
                out.append((b.get("ad", f"json {i + 1}"), np.array(b["min"], float), np.array(b["max"], float)))
    if not out:
        sys.exit("pano-kose: en az bir --kutu ya da --json gerekli")
    return out


def world(Pl, root, yaw):
    return (Ry(yaw) @ Pl.T).T + root


def cmd_pano_kose(a):
    boxes = boxes_of(a)
    if a.tara:
        allc = np.vstack([corners(mn, mx) for _, mn, mx in boxes])
        print(f"tarama: u < {a.sinir} px, dünya x ≥ {a.xmin}, z ≤ {a.zmax}; kök y {a.kok_y}")
        for yaw in [float(x) for x in a.yawlar.split(',')]:
            best = None
            for px in np.arange(a.xaralik[0], a.xaralik[1] + 1e-9, 0.01):
                for pz in np.arange(a.zaralik[0], a.zaralik[1] + 1e-9, 0.01):
                    Q = world(allc, np.array([px, a.kok_y, pz]), yaw)
                    d = Q - C
                    if (d[:, 2] <= 0.05).any():
                        continue
                    um = proj(Q)[:, 0].max()
                    if um < a.sinir and Q[:, 0].min() >= a.xmin and Q[:, 2].max() <= a.zmax:
                        if best is None or pz > best[1]:
                            best = (round(px, 2), round(pz, 2), Q[:, 0].min(), Q[:, 0].max(), Q[:, 2].min(), Q[:, 2].max(), um)
            if best is None:
                print(f"  yaw {yaw}: uygun kök yok")
            else:
                print(f"  yaw {yaw}: kök (x {best[0]}; z {best[1]}) · x {best[2]:.3f}…{best[3]:.3f} · z {best[4]:.3f}…{best[5]:.3f} · K1 en sağ u {best[6]:.0f}")
        return
    root = vec(a.kok) if a.kok else None
    yaw = a.yaw or 0.0
    ok_all = True
    for name, mn, mx in boxes:
        P = corners(mn, mx)
        Q = world(P, root, yaw) if root is not None else P
        d = Q - C
        behind = int((d[:, 2] <= 0.05).sum())
        uv = proj(Q)
        inside = (uv[:, 0] >= 0) & (uv[:, 0] < W) & (uv[:, 1] >= 0) & (uv[:, 1] < H) & (d[:, 2] > 0.05)
        ok = behind == 0 and (uv[:, 0] < a.sinir).all()
        ok_all &= ok
        print(f"{name}: dünya x {Q[:, 0].min():.3f}…{Q[:, 0].max():.3f} y {Q[:, 1].min():.3f}…{Q[:, 1].max():.3f} z {Q[:, 2].min():.3f}…{Q[:, 2].max():.3f} · "
              f"u {uv[:, 0].min():.0f}…{uv[:, 0].max():.0f} v {uv[:, 1].min():.0f}…{uv[:, 1].max():.0f} · kadrajda köşe {int(inside.sum())}/8"
              f"{' · kameranın arkasında ' + str(behind) if behind else ''} · {'GEÇTİ' if ok else 'KALDI'} (u < {a.sinir})")
    print("sonuç:", "bütün köşeler K1 kadrajının solunda" if ok_all else "en az bir köşe sınırı aşıyor")
    sys.exit(0 if ok_all else 1)


# ------------------------------------------------------------------ hesap

def cmd_hesap(a):
    print("== Kurtarılan bölgeler (kök Δ = (−0,963; −0,125; 0) sonrası yerel)")
    root = np.array([-0.963, -0.125, -0.0014])
    for row in [232, 317.5, 400.5]:
        for col in [125, 247, 371, 493]:
            w = on_z(col, row, 2.27)
            slot = w - np.array([0, 0.0435, 0])
            print("  kart merkez", r(w[:2]), "yuva (alt-orta) dünya", r(slot[:2]), "kök-yerel", r((slot - root)[:2]))
    for nm, (x0, x1, y0, y1) in {"başlık şeridi": (66, 448, 163, 192), "01/12 kutusu": (458, 552, 160, 198)}.items():
        p, q = on_z(x0, y0, 2.27), on_z(x1, y1, 2.27)
        c = (p + q) / 2
        print(" ", nm, "merkez", r(c[:2]), "ölçü", r([q[0] - p[0], p[1] - q[1]]), "kök-yerel", r((c - root)[:2]))
    print("== İFŞA iç yerleşimi (Body (0,342; 1,054; 2,30))")
    body = np.array([0.342, 1.054, 2.30])
    for i, u in enumerate([1003, 1043, 1082, 1121, 1160, 1199]):
        w = on_z(u, 373, 2.25)
        print("  lamba", i, r(w[:2]), "Body-yerel", r((w - body)[:2]))
    for nm, (x0, x1, y0, y1) in {"İFŞA başlık plakası": (995, 1110, 288, 316), "n/6 penceresi": (1145, 1213, 286, 316),
                                  "uzun pencere": (1000, 1205, 420, 455), "sağ yuva": (1213, 1240, 425, 450)}.items():
        p, q = on_z(x0, y0, 2.25), on_z(x1, y1, 2.25)
        c = (p + q) / 2
        print(" ", nm, "merkez", r(c[:2]), "ölçü", r([q[0] - p[0], p[1] - q[1]]), "Body-yerel", r((c - body)[:2]))
    print("== Duvar şablonu: yazı merkezi (−1,554; 1,824) → kök y", round(1.824 - 0.08, 4))
    print("== Afiş: ölçek", round(0.470 / 0.4782, 4), round(0.634 / 0.5914, 4), "kök y", round(1.661 - (0.586 - 0.0054) / 2 * 0.634 / 0.5914, 4))


def main(argv=None):
    ap = argparse.ArgumentParser(description="K1 izdüşümü ve yerleşim uydurmaları (Ek 4 · E2)")
    sub = ap.add_subparsers(dest="komut", required=True)
    p = sub.add_parser("izdusum"); p.add_argument("noktalar", nargs="+", help="X,Y,Z"); p.set_defaults(f=cmd_izdusum)
    p = sub.add_parser("geri"); p.add_argument("pikseller", nargs="*", help="U,V"); p.add_argument("--z", type=float); p.add_argument("--y", type=float)
    p.add_argument("--tablo", action="store_true"); p.set_defaults(f=cmd_geri)
    for name, fn in (("raf", cmd_raf), ("ray", cmd_ray), ("teleks", cmd_teleks)):
        p = sub.add_parser(name); p.add_argument("--girdi", help="girdileri değiştiren JSON"); p.set_defaults(f=fn)
    p = sub.add_parser("pano-kose")
    p.add_argument("--kutu", action="append", help="MINX,MINY,MINZ:MAXX,MAXY,MAXZ (kök yereli; --kok yoksa dünya)")
    p.add_argument("--json"); p.add_argument("--kok", help="X,Y,Z"); p.add_argument("--yaw", type=float)
    p.add_argument("--sinir", type=float, default=-8.0, help="köşelerin u'su bundan küçük olmalı (px)")
    p.add_argument("--tara", action="store_true"); p.add_argument("--yawlar", default="270,280,290,300,312.14")
    p.add_argument("--xmin", type=float, default=-2.215); p.add_argument("--zmax", type=float, default=2.28)
    p.add_argument("--kok-y", type=float, default=0.0)
    p.add_argument("--xaralik", type=float, nargs=2, default=[-2.25, -1.5]); p.add_argument("--zaralik", type=float, nargs=2, default=[0.2, 2.2])
    p.set_defaults(f=cmd_pano_kose)
    p = sub.add_parser("hesap"); p.set_defaults(f=cmd_hesap)
    a = ap.parse_args(argv)
    a.f(a)


if __name__ == "__main__":
    main()
