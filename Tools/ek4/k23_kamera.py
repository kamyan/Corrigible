#!/usr/bin/env python3
"""Ek 4 · E3 adım 0c (4b için): K23 harita pozunun kamera çözücü girdisini hazırlar (k23 analizi §8.2; paketin araclar/kamera_coz.py'si).

Dünya noktaları (Unity) ↔ tasarım karesinin pikselleri. Varsayılan nokta listesi analizin hızlı çözümündeki (E2 yerleşimi; 1d'den sonra
rafın ve plakaların yeri değiştiği için Unity'den yeniden okunmalı): üç anahtar başlığının üst merkezi ↔ (245 / 730 / 1220; 1078), harita
kâğıdının iki yan kenarı (yalnız x) ↔ x 22 / 1900, raf ayağı ↔ y 95 (düşük ağırlık; kamera_coz ağırlık bilmez, isteğe bağlı).
--nokta "ad;x,y,z;u,v" ile eklenir ya da --noktalar <json> ile (kamera_coz biçimindeki "noktalar") verilir.

Kullanım (proje kökünden):
  Tools/ek4-python -I Tools/ek4/k23_kamera.py --cikti <giris.json> [--pos 0,1.65,1.09] [--hedef 0,0.76,1.116] [--fov 42] [--fov-coz]
      [--raf] [--nokta "ad;x,y,z;u,v" ...] [--noktalar <json>]
  Tools/ek4-python -I ../Docs/UI_Rev6/uygulama_ek4/SonSalter_Rev6_Ek4/araclar/kamera_coz.py <giris.json>
Başlangıç Euler'i pos → hedef yönünden (Unity: X eğim, Y sapma). Belirlenimci.
"""
import sys, json, argparse, math

DEFAULT = [
    ('SIĞINAK başlığı üst orta', (-0.4235, 0.81, 0.7936), (245, 1078)),
    ('KAPI başlığı üst orta', (-0.134, 0.81, 0.7936), (730, 1078)),
    ('MASA başlığı üst orta', (0.1555, 0.81, 0.7936), (1220, 1078)),
]
PAPER_EDGES = [('harita kâğıdı sol kenar (x)', (-0.6, 0.7612, 1.3175), (22, 540)), ('harita kâğıdı sağ kenar (x)', (0.6, 0.7612, 1.3175), (1900, 540))]
RACK = ('raf ayağı', (0.0, 0.76, 1.44), (960, 95))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--cikti', required=True); ap.add_argument('--pos', default='0,1.65,1.09'); ap.add_argument('--hedef', default='0,0.76,1.116')
    ap.add_argument('--fov', type=float, default=42); ap.add_argument('--fov-coz', action='store_true'); ap.add_argument('--raf', action='store_true')
    ap.add_argument('--nokta', action='append', default=[]); ap.add_argument('--noktalar')
    a = ap.parse_args()
    pos = [float(v) for v in a.pos.split(',')]; tgt = [float(v) for v in a.hedef.split(',')]
    d = [tgt[i] - pos[i] for i in range(3)]; n = math.sqrt(sum(v * v for v in d)); d = [v / n for v in d]
    pitch = math.degrees(math.asin(-d[1])); yaw = math.degrees(math.atan2(d[0], d[2]))
    pts = [{'ad': ad, 'dunya': list(w), 'px': list(px)} for ad, w, px in DEFAULT + PAPER_EDGES + ([RACK] if a.raf else [])]
    if a.noktalar:
        pts = json.load(open(a.noktalar, encoding='utf-8')).get('noktalar', pts)
    for s in a.nokta:
        ad, w, px = s.split(';')
        pts.append({'ad': ad, 'dunya': [float(v) for v in w.split(',')], 'px': [float(v) for v in px.split(',')]})
    J = {'fovV': a.fov, 'lensShift': [0, 0], 'W': 1920, 'H': 1080, 'baslangic': {'pos': pos, 'euler': [pitch, yaw, 0]}, 'fovCoz': a.fov_coz, 'noktalar': pts}
    with open(a.cikti, 'w', encoding='utf-8') as f: json.dump(J, f, ensure_ascii=False, indent=1)
    print('%d nokta · başlangıç euler (%.2f; %.2f; 0) · %s' % (len(pts), pitch, yaw, a.cikti))
    if len(pts) < 6:
        print('UYARI: kamera_coz en az 6 nokta ister (--nokta ile Unity\'den okunan noktaları ekle)', file=sys.stderr)


if __name__ == '__main__':
    main()
