#!/usr/bin/env python3
"""Ek5-A0 · çapa ve bölge sayımı (plan E5_Ek5_plan §2 Ek5-A0, § Denetim düzeltmeleri bulgu 3).

Kullanım (proje kökünden):
  Tools/ek4-python -I -B Tools/ek5/capa_say.py [--cikti <dosya>] [--plan <plan.md>] [--paket <paket kökü>]
  Varsayılanlar: paket Docs/UI_Rev6/uygulama_ek5/SonSalter_Rev6_Ek5, plan Docs/UI_Rev6/uygulama_ek5/raporlar/plan/E5_Ek5_plan.md,
  çıktı Docs/UI_Rev6/uygulama_ek5/raporlar/A/capa_bolge_sayim.txt.

Okunan: paketin capalar/*.json'u; kart başına "capalar" ve "bolgeler" sayısı, her bölgenin "ad" ve "xywh"'si, "veri" (maske)
dikdörtgenleri. Karşılaştırıcı (rev6_karsilastir.py) maskeli pikseli 16'dan az kalan bölgeyi ölçmez; "ölçülebilir" sütunu bunu sayar.
Karşılaştırma: planın §4 tablosu ("Kart başına beklenen son hâl"), Ev sütunu "ek5" olan satırlar. Çapa sütununun paydası ("≥ 9/10",
"9/10 (…)") ve Renk sütununun paydası ("5/5") kart başına beklenen sayıdır; kart hücresi virgülle bölünür, ayraç içi atılır.
Çıkış kodu: fark yoksa 0, en az bir kartta fark (ya da tabloda olup pakette olmayan kart) varsa 1.
Belirlenimci; rastgelelik yok.
"""
import sys, os, re, json, glob, argparse

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
BASE = os.path.dirname(ROOT)  # Docs projenin yanında (../Docs), git deposunun dışında
EK5 = os.path.join(BASE, 'Docs', 'UI_Rev6', 'uygulama_ek5')
W, H = 1920, 1080


def plan_table(path):
    """§4 tablosunun ek5 satırları → {kart: (çapa paydası, bölge paydası, ham satır)}."""
    text = open(path, encoding='utf-8').read()
    m = re.search(r'^## 4\. Kart başına beklenen son hâl$(.*?)^## 5\.', text, re.M | re.S)
    if not m:
        sys.exit('plan: §4 tablosu bulunamadı')
    out = {}
    for line in m.group(1).splitlines():
        cells = [c.strip() for c in line.strip().strip('|').split('|')]
        if len(cells) < 4 or cells[1] != 'ek5':
            continue
        a = re.search(r'(\d+)\s*/\s*(\d+)', cells[2])
        c = re.search(r'(\d+)\s*/\s*(\d+)', cells[3])
        names = re.sub(r'\([^)]*\)', '', cells[0])
        for n in names.split(','):
            n = n.strip()
            if n:
                out[n] = (int(a.group(2)) if a else None, int(c.group(2)) if c else None, line.strip())
    return out


def measurable(regions, data):
    """Karşılaştırıcının kuralıyla ölçülebilir bölge sayısı: maskeli olmayan piksel ≥ 16."""
    try:
        import numpy as np
    except ImportError:
        return None
    mask = np.ones((H, W), np.uint8)
    for v in data:
        x, y, w, h = [int(round(t)) for t in v['xywh']]
        mask[max(0, y):y + h, max(0, x):x + w] = 0
    n = 0
    for b in regions:
        x, y, w, h = [int(round(t)) for t in b['xywh']]
        if (mask[y:y + h, x:x + w] > 0).sum() >= 16:
            n += 1
    return n


def main():
    ap = argparse.ArgumentParser(description='Ek 5 çapa ve bölge sayımı')
    ap.add_argument('--paket', default=os.path.join(EK5, 'SonSalter_Rev6_Ek5'))
    ap.add_argument('--plan', default=os.path.join(EK5, 'raporlar', 'plan', 'E5_Ek5_plan.md'))
    ap.add_argument('--cikti', default=os.path.join(EK5, 'raporlar', 'A', 'capa_bolge_sayim.txt'))
    a = ap.parse_args()
    files = sorted(glob.glob(os.path.join(a.paket, 'capalar', '*.json')))
    expected = plan_table(a.plan)
    L = ['# Ek5-A0 · çapa ve bölge sayımı', '',
         'Kaynak: %s/capalar/*.json (%d kart). Karşılaştırma: %s §4 (ek5 satırları, %d kart adı).'
         % (os.path.relpath(a.paket, ROOT), len(files), os.path.relpath(a.plan, ROOT), len(expected)), '',
         'kart     çapa  bölge  ölçülebilir  veri  §4 çapa  §4 bölge  sonuç']
    detail, diffs, seen = [], [], set()
    for f in files:
        card = os.path.basename(f)[:-5]
        seen.add(card)
        d = json.load(open(f, encoding='utf-8'))
        caps, regs, data = d.get('capalar', []), d.get('bolgeler', []), d.get('veri', [])
        meas = measurable(regs, data)
        ea, eb, _ = expected.get(card, (None, None, None))
        res = []
        if card not in expected:
            res.append('§4\'te yok')
        else:
            if ea is not None and ea != len(caps):
                res.append('çapa %d ≠ %d' % (len(caps), ea))
            if eb is not None and eb != len(regs):
                res.append('bölge %d ≠ %d' % (len(regs), eb))
            if meas is not None and eb is not None and meas != eb:
                res.append('ölçülebilir %d ≠ %d' % (meas, eb))
        if res and card in expected:
            diffs.append(card)
        L.append('%-8s %4d  %5d  %11s  %4d  %7s  %8s  %s' % (card, len(caps), len(regs), '-' if meas is None else meas, len(data),
                                                           '-' if ea is None else ea, '-' if eb is None else eb, '; '.join(res) or 'aynı'))
        detail.append('%s (hedef %s)' % (card, d.get('hedef', card + '.png')))
        for i, b in enumerate(regs, 1):
            detail.append('  bölge %d · %s · xywh %s' % (i, b.get('ad', ''), ', '.join(str(v) for v in b['xywh'])))
    missing = sorted(set(expected) - seen)
    for m in missing:
        diffs.append(m)
        L.append('%-8s pakette çapa dosyası yok (§4: %s)' % (m, expected[m][2][:60]))
    from collections import Counter
    counts = Counter()
    for f in files:
        d = json.load(open(f, encoding='utf-8'))
        counts[(len(d.get('capalar', [])), len(d.get('bolgeler', [])))] += 1
    L += ['', 'Dağılım (çapa, bölge) → kart: ' + ', '.join('%s → %d' % (k, v) for k, v in sorted(counts.items())),
          'Fark: %s' % (', '.join(diffs) if diffs else 'yok (§4 ile sayım aynı)'), '', '## Bölgeler (ad, xywh)', ''] + detail
    os.makedirs(os.path.dirname(a.cikti), exist_ok=True)
    open(a.cikti, 'w', encoding='utf-8').write('\n'.join(L) + '\n')
    print('\n'.join(L[:len(files) + len(missing) + 8]))
    sys.exit(1 if diffs else 0)


if __name__ == '__main__':
    main()
