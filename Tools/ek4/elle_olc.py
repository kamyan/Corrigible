#!/usr/bin/env python3
"""Ek 4 · E3 adım 0c: elle kutulu yazı parçalarının ölçümü (k6_k8r analizinin py/elle_olc.py'si; *_elle.json kalıbı).

OCR'ın birleştirdiği karma satırlar (ör. K23 kadro satırı: ad CP 700 + rol LF 400; K6 uyarısı: önek + metin) parça parça ölçülür.
Kâğıt kanonik dikdörtgenle düzeltilir (açı sıfırlanır; Tools/ek4/yazi_olc.py'nin yöntemi), her parçanın kutusu kâğıdın kendi
pikselindedir. Mürekkep ve font uydurması aracın kendi işlevleriyle (yazi_olc.ink_of, yazi_olc.fit); araç kopyasına dokunulmaz.

Kullanım (proje kökünden):
  Tools/ek4-python -I Tools/ek4/elle_olc.py <kare.png> <kagitlar.json> <is.json> [<cikti.json>] [--kagit <ad>]
  kagitlar.json: [{"ad", "merkez": [x, y], "boyut": [w, h], "aciDerece"}] (verilmezse ilk kâğıt)
  is.json: [[metin, [x0, y0, x1, y1]], ...] (kâğıt pikseli; ink_of kutuyu 3 px genişletir, komşu mürekkepten ≥ 4 px uzak tutun)
Çıktı: yazi_olc satır biçimi (metin, murekkepKutu, renk, buyukHarfPx, font, harfAraligiPx, solX, taban, eslesme, adaylar).
"""
import sys, os, json, argparse
import cv2

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import yazi_olc as Y  # noqa: E402


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('kare'); ap.add_argument('kagitlar'); ap.add_argument('isler'); ap.add_argument('cikti', nargs='?')
    ap.add_argument('--kagit')
    a = ap.parse_args()
    with open(a.kagitlar, encoding='utf-8') as f:
        ks = json.load(f)
    K = next(k for k in ks if k['ad'] == a.kagit) if a.kagit else ks[0]
    with open(a.isler, encoding='utf-8') as f:
        jobs = json.load(f)
    rgb = cv2.cvtColor(cv2.imread(a.kare), cv2.COLOR_BGR2RGB)
    cx, cy = K['merkez']; w, h = K['boyut']; ang = K['aciDerece']
    M = cv2.getRotationMatrix2D((cx, cy), ang, 1.0); M[0, 2] += w / 2 - cx; M[1, 2] += h / 2 - cy
    crop = cv2.warpAffine(rgb, M, (int(round(w)), int(round(h))), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE)
    out = []
    for text, box in jobs:
        ink = Y.ink_of(crop, box)
        if not ink:
            print(text, 'mürekkep yok'); continue
        ft = Y.fit(text, ink, Y.PACKAGE_FONTS)
        r = {'metin': text, 'murekkepKutu': ink['kutu'], 'renk': ink['renk'], 'buyukHarfPx': ink['kutu'][3] - ink['kutu'][1] + 1}
        if ft:
            r.update(ft)
            print('| %s | %.1f | %.1f | %s %d | %.2f | %.1f | %s | kutu %s | %.3f |' % (
                text, r['solX'], r['taban'], r['font']['aile'], r['font']['agirlik'], r['font']['px'], r['harfAraligiPx'], r['renk'],
                r['murekkepKutu'], r['eslesme']))
        out.append(r)
    if a.cikti:
        with open(a.cikti, 'w', encoding='utf-8') as f:
            json.dump(out, f, ensure_ascii=False, indent=1)


if __name__ == '__main__':
    main()
