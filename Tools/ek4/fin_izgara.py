#!/usr/bin/env python3
"""Ek 4 · E3 adım 0c: FIN işgal ızgarasının ölçeri (plan §0.3; op_fin §3.2; §18 P5; K60).

Izgara kâğıdın kendi koordinatında tanımlıdır ve kâğıdın dönüşüyle ekrana iner (yalnız sol üst ötelemesiyle değil): kâğıt merkezi
(960; 437,5), 1242 × 784, aciDerece +0,20° (tuval yönü, + saat yönü; kanonik raporlar/E3/yazi/kagitlar/FIN.json). Kâğıt-yerel nokta
(x, y) → ekran = merkez + R(θ)·((x, y) − boyut/2). İlk hücrenin sol üstü yerel (161,0; 217,0) → ekran ≈ (500,6; 260,9); satır sağa
doğru 0,2° iner (100 px'te ≈ 0,35 px). 12 satır, satır adımı 20, hücre 12 × 14; n sütunda adım 15 (n ≤ 46, sola dayalı) ya da 690/n
(n > 46; hücre genişliği adım − 3). Renkler: özgür #3C5E8E, işgal zemini #FFE5DA + tarama #926963.

Ölçüm (hedef ve Unity karesi aynı yolla):
  1. Her hücrenin içi (kenarlardan 2 px içeride) örneklenir: ortanca Lab; sınıf özgür (ΔE00'ye #3C5E8E yakın) / işgal (zemin pikselleri,
     taramadan arındırılmış: en açık %60'ın ortancası #FFE5DA'ya yakın) / yok (kâğıt ya da başka şey).
  2. Kenarlar: özgür hücrelerde (koyu mavi ↔ açık zemin; güçlü geçiş) dört kenar, beklenen kenara dik profilde ±4 px içinde %50 geçişiyle
     alt piksel ölçülür; beklenenle fark (px) satır ve sütun başına toplanır.
  3. Kabul (plan §0.3): hücre kenarları ±1 px, hücre rengi ΔE00 ≤ 5 (özgür hücrelerin ortancası #3C5E8E'ye; işgal zemininin ortancası
     #FFE5DA'ya). Kenarlar --hedef verilince hedef karede aynı yolla ölçülen kenarlara göre (iki karede de özgür hücreler; %50 geçişi
     kenar yumuşamasından bağımsız aynı tanım), verilmezse yalnız bilgi (adlandırılmış geometriye göre sapma). Bulunan hücre yoksa KALDI.
     Hedefin kendi ölçümü (6b'nin tabanı): adlandırılmış geometriye göre üst kenar −1,0, alt 0,0, sağ +0,5 px (hücre yüksekliği görüntüde
     ≈ 15, genişliği ≈ 13 px: tasarımın kenar yumuşaması ya da 1 px kenarı); kabul bu yüzden hedefin kendi kenarlarıyla.
Kullanım (proje kökünden):
  Tools/ek4-python -I Tools/ek4/fin_izgara.py <kare.png> [--n 46] [--merkez 960,437.5] [--boyut 1242,784] [--aci 0.20]
      [--hedef <hedef.png>] [--cikti <rapor.md>] [--json <ölçüm.json>]
  --hedef: aynı ölçüm tasarım karesinde de yapılır; kenar kabulü hedefin kenarlarına göre, hücre sınıfları karşılaştırılır (veri farkı bilgi).
Çıkış kodu: kabul tuttuysa 0, değilse 1. Belirlenimci.
"""
import sys, os, json, argparse, math
import numpy as np
import cv2

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from fark_haritasi import srgb_to_lab, de2000  # noqa: E402

FREE, OCC, HATCH = (0x3C, 0x5E, 0x8E), (0xFF, 0xE5, 0xDA), (0x92, 0x69, 0x63)
ROWS, ROW_STEP, CELL_H, X0, Y0, MAX_W = 12, 20.0, 14.0, 161.0, 217.0, 690.0


def lab(c):
    return srgb_to_lab(np.array([c], np.float64).reshape(1, 3))[0]


class Paper:
    def __init__(self, centre, size, angle):
        self.c = np.array(centre, float); self.s = np.array(size, float)
        t = math.radians(angle); self.R = np.array([[math.cos(t), -math.sin(t)], [math.sin(t), math.cos(t)]])

    def screen(self, x, y):
        return self.c + self.R @ (np.array([x, y], float) - self.s / 2)


def geometry(n):
    step = 15.0 if n <= 46 else MAX_W / n
    w = 12.0 if n <= 46 else step - 3
    return step, w


def sample(img, paper, x, y, w, h, shrink=2.0):
    """Hücre içindeki pikseller (kâğıt-yerel dikdörtgen, kenarlardan shrink içeride), ekrandan çift doğrusal örnekle."""
    xs = np.arange(x + shrink, x + w - shrink + 1e-6, 0.5); ys = np.arange(y + shrink, y + h - shrink + 1e-6, 0.5)
    pts = np.array([paper.screen(a, b) for b in ys for a in xs], np.float32)
    mx = pts[:, 0].reshape(len(ys), len(xs)); my = pts[:, 1].reshape(len(ys), len(xs))
    out = cv2.remap(img.astype(np.float32), mx, my, cv2.INTER_LINEAR)
    return out.reshape(-1, 3)


def edge(img_y, paper, a, b, normal, around=4.0):
    """(a, b) kâğıt-yerel kenar noktası; normal ('x' ya da 'y') yönünde ±around profil; %50 geçişinin beklenenden farkı (px) ya da None."""
    off = np.arange(-around, around + 0.01, 0.25)
    pts = [paper.screen(a + o, b) if normal == 'x' else paper.screen(a, b + o) for o in off]
    vals = np.array([cv2.getRectSubPix(img_y, (1, 1), (float(p[0]), float(p[1])))[0, 0] for p in pts], float)
    lo, hi = vals.min(), vals.max()
    if hi - lo < 25:
        return None
    half = (lo + hi) / 2
    found = []
    for i in range(len(vals) - 1):
        if (vals[i] - half) * (vals[i + 1] - half) <= 0 and vals[i] != vals[i + 1]:
            found.append(float(off[i] + (half - vals[i]) / (vals[i + 1] - vals[i]) * (off[i + 1] - off[i])))
    # Bitişik hücrenin kenarı da profile girebilir (sütun arası 3 px): beklenene en yakın geçiş
    return min(found, key=abs) if found else None


def measure(path, n, paper):
    img = cv2.cvtColor(cv2.imread(path), cv2.COLOR_BGR2RGB)
    img_y = cv2.cvtColor(img, cv2.COLOR_RGB2GRAY).astype(np.float32)
    step, w = geometry(n)
    lf, lo = lab(FREE), lab(OCC)
    cells, edges = [], []
    for r in range(ROWS):
        y = Y0 + ROW_STEP * r
        for k in range(n):
            x = X0 + step * k
            px = sample(img, paper, x, y, w, CELL_H)
            L = srgb_to_lab(px.reshape(-1, 1, 3)).reshape(-1, 3)
            med = np.median(L, 0)
            d_free = float(de2000(med[None], lf[None])[0])
            light = L[L[:, 0] >= np.percentile(L[:, 0], 40)]
            bg = np.median(light, 0)
            d_occ = float(de2000(bg[None], lo[None])[0])
            cls = 'ozgur' if d_free <= 12 else 'isgal' if d_occ <= 12 else 'yok'
            cells.append({'satir': r, 'sutun': k, 'sinif': cls, 'dE_ozgur': round(d_free, 2), 'dE_isgal': round(d_occ, 2)})
            if cls == 'ozgur':
                e = {'satir': r, 'sutun': k,
                     'sol': edge(img_y, paper, x, y + CELL_H / 2, 'x'), 'sag': edge(img_y, paper, x + w, y + CELL_H / 2, 'x'),
                     'ust': edge(img_y, paper, x + w / 2, y, 'y'), 'alt': edge(img_y, paper, x + w / 2, y + CELL_H, 'y')}
                edges.append(e)
    return cells, edges, (step, w)


def summary(cells, edges, ref_edges=None):
    free = [c for c in cells if c['sinif'] == 'ozgur']; occ = [c for c in cells if c['sinif'] == 'isgal']
    offs = [abs(e[k]) for e in edges for k in ('sol', 'sag', 'ust', 'alt') if e[k] is not None]
    s = {'hucre': len(cells), 'ozgur': len(free), 'isgal': len(occ), 'yok': len(cells) - len(free) - len(occ),
         'dE_ozgur_ortanca': round(float(np.median([c['dE_ozgur'] for c in free])), 2) if free else None,
         'dE_isgal_ortanca': round(float(np.median([c['dE_isgal'] for c in occ])), 2) if occ else None,
         'kenar_olcum': len(offs), 'adlandirilmisa_ortalama': round(float(np.mean(offs)), 2) if offs else None,
         'adlandirilmisa_en_cok': round(float(np.max(offs)), 2) if offs else None}
    if ref_edges is not None:
        ref = {(e['satir'], e['sutun']): e for e in ref_edges}
        d = [abs(e[k] - ref[(e['satir'], e['sutun'])][k]) for e in edges if (e['satir'], e['sutun']) in ref
             for k in ('sol', 'sag', 'ust', 'alt') if e[k] is not None and ref[(e['satir'], e['sutun'])][k] is not None]
        s['hedefe_kenar'] = len(d)
        s['hedefe_ortalama'] = round(float(np.mean(d)), 2) if d else None
        s['hedefe_en_cok'] = round(float(np.max(d)), 2) if d else None
        edge_ok = bool(d) and s['hedefe_en_cok'] <= 1.0
    else:
        edge_ok = bool(offs)
    ok = bool(free) and edge_ok and s['dE_ozgur_ortanca'] <= 5 and (not occ or s['dE_isgal_ortanca'] <= 5)
    s['sonuc'] = 'GEÇTİ' if ok else 'KALDI'
    return s, ok


def grid_text(cells, n):
    rows = []
    for r in range(ROWS):
        rows.append(''.join({'ozgur': '█', 'isgal': '░', 'yok': '·'}[c['sinif']] for c in cells if c['satir'] == r))
    return rows


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('kare'); ap.add_argument('--n', type=int, default=46)
    ap.add_argument('--merkez', default='960,437.5'); ap.add_argument('--boyut', default='1242,784'); ap.add_argument('--aci', type=float, default=0.20)
    ap.add_argument('--hedef'); ap.add_argument('--cikti'); ap.add_argument('--json')
    a = ap.parse_args()
    paper = Paper([float(v) for v in a.merkez.split(',')], [float(v) for v in a.boyut.split(',')], a.aci)
    ref = measure(a.hedef, a.n, paper) if a.hedef else None
    cells, edges, (step, w) = measure(a.kare, a.n, paper)
    s, ok = summary(cells, edges, ref[1] if ref else None)
    first = paper.screen(X0, Y0)
    L = ['# FIN işgal ızgarası ölçümü', '', 'Kare: `%s` · n %d · adım %.3f · hücre %.1f × %.1f · ilk hücre sol üstü ekranda (%.1f; %.1f)' % (
        os.path.relpath(a.kare), a.n, step, w, CELL_H, first[0], first[1]), '',
        'Ölçüt: özgür hücrelerin dört kenarı hedefin aynı yolla ölçülen kenarlarına ±1 px; özgür hücre ortancası #3C5E8E ve işgal zemini '
        '#FFE5DA ΔE00 ≤ 5. Adlandırılmış geometriye sapma bilgidir.', '',
        '| Hücre | Özgür | İşgal | Yok | ΔE00 özgür | ΔE00 işgal zemini | Kenar ölçümü | Adlandırılmışa ort. / en çok (px) | Hedefe kenar: ölçüm · ort. / en çok (px) | Sonuç |',
        '|---|---|---|---|---|---|---|---|---|---|',
        '| %d | %d | %d | %d | %s | %s | %d | %s / %s | %s | **%s** |' % (
            s['hucre'], s['ozgur'], s['isgal'], s['yok'], s['dE_ozgur_ortanca'], s['dE_isgal_ortanca'], s['kenar_olcum'],
            s['adlandirilmisa_ortalama'], s['adlandirilmisa_en_cok'],
            ('%d · %s / %s' % (s['hedefe_kenar'], s['hedefe_ortalama'], s['hedefe_en_cok'])) if ref else '—', s['sonuc']), '']
    sides = {k: [e[k] for e in edges if e[k] is not None] for k in ('sol', 'sag', 'ust', 'alt')}
    L.append('Kenarların adlandırılmış geometriye ortalama sapması: ' + ' · '.join('%s %s' % (k, ('%+.2f' % np.mean(v)) if v else '—') for k, v in sides.items()))
    L += ['', '## Hücre sınıfları (█ özgür · ░ işgal · · yok)', '', '```'] + grid_text(cells, a.n) + ['```']
    out = {'kare': a.kare, 'n': a.n, 'adim': step, 'hucre': [w, CELL_H], 'ozet': s, 'hucreler': cells, 'kenarlar': edges}
    if ref:
        same = sum(1 for x, y in zip(cells, ref[0]) if x['sinif'] == y['sinif'])
        L += ['', '## Hedef: `%s`' % os.path.relpath(a.hedef), '', 'aynı sınıflı hücre %d/%d (veri farkı bilgi)' % (same, len(cells)), '', '```'] + grid_text(ref[0], a.n) + ['```']
        out['hedef'] = {'kare': a.hedef, 'ayni': same}
    text = '\n'.join(L) + '\n'
    if a.cikti:
        with open(a.cikti, 'w', encoding='utf-8') as f: f.write(text)
    if a.json:
        with open(a.json, 'w', encoding='utf-8') as f: json.dump(out, f, ensure_ascii=False, indent=1)
    print(text)
    sys.exit(0 if ok else 1)


if __name__ == '__main__':
    main()
