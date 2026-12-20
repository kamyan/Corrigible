#!/usr/bin/env python3
"""Ek 4 · E3 adım 0c: kâğıt kartlarının yazı kabulü (PROMPT §3.3; plan §0.3).

Unity karesi kendi kâğıt dikdörtgenleriyle ölçülür (Tools/ek4/yazi_olc.py measure; kare zincirinin <kart>_kagitlar.json'u) ve
küratörlü hedefle (raporlar/E3/yazi/hedef_<kart>_kabul.json, Tools/ek4/kurator.py) karşılaştırılır. Araç kopyasına dokunulmaz:
ölçüm ondan çağrılır, karşılaştırma burada genişletilir.

Eşleme yazi_olc.compare'inki (aynı adlı kâğıt; yoksa hepsi): aynı metin → benzer metin (≥ 0,85) → aynı yer (taban ±16, x ±48).
Kabul, hedef satırının "kabul" sınıfına göre:
  tam    |Δx| ≤ 2, |Δtaban| ≤ 2, |Δpunto| ≤ 0,5, |Δharf aralığı| ≤ 0,5, aynı aile; aynı ağırlık, Libre Franklin'de ±1 kademe (K69).
  sinif  aynı aile, ağırlık (LF ±1 kademe), |Δpunto| ≤ 1; konum sonuca girmez.
  konum  |Δx| ≤ 2, |Δtaban| ≤ 2.
Eşleşmeyen hedef satırı KALDI; hiç satır yoksa KALDI. Bilgi sütunları (kabul değil): büyük harf yüksekliği farkı yalnız inişsiz büyük
harfli satırlarda (yazi_olc'un docstring'indeki "±1" compare()'da yok), kâğıdın dikdörtgen farkı ve işaret denetimi (Unity'nin
aciDerece'si = −eulerAngles.z; kanonik dikdörtgenle aynı işaret beklenir).

Kullanım:
  Tools/ek4-python -I Tools/ek4/kagit_karsilastir.py <kare.png> <unity_kagitlar.json> <hedef_kabul.json> --olcum <unity.json>
      --rapor <rapor.md> [--kanonik <kanonik_kagitlar.json>] [--kart <ad>] [--dil tur+eng]
Çıkış kodu: bütün satırlar geçtiyse 0, değilse 1.
"""
import sys, os, json, argparse, math

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from yazi_olc import measure, _norm, _sim  # noqa: E402

DESC = set('gjpqyçşğÇŞ,;')


def load(p):
    with open(p, encoding='utf-8') as f:
        return json.load(f)


def weight_ok(a, b):
    if a['aile'] != b['aile']:
        return False
    if a['aile'] == 'Libre Franklin':
        return abs(int(a['agirlik']) - int(b['agirlik'])) <= 100
    return int(a['agirlik']) == int(b['agirlik'])


def caps_line(t):
    letters = [c for c in t if c.isalpha()]
    return bool(letters) and all(c.isupper() for c in letters) and not any(c in DESC for c in t)


def compare(target, unity):
    rows, ok_all, compared = [], True, 0
    for pa in target['kagitlar']:
        pbs = [pb for pb in unity['kagitlar'] if pb.get('ad') == pa.get('ad')] or unity['kagitlar']
        cands = [rb for pb in pbs for rb in pb['satirlar'] if 'font' in rb]
        lines = [ra for ra in pa['satirlar'] if 'font' in ra]
        used, pairs = set(), {}

        def dist(ra, rb): return abs(rb['taban'] - ra['taban']) + 0.25 * abs(rb['solX'] - ra['solX'])
        for stage in ('aynı metin', 'benzer metin', 'aynı yer'):
            for i, ra in enumerate(lines):
                if i in pairs:
                    continue
                pool = [(j, rb) for j, rb in enumerate(cands) if j not in used]
                if stage == 'aynı metin':
                    pool = [(j, rb) for j, rb in pool if _norm(rb['metin']) == _norm(ra['metin'])]
                elif stage == 'benzer metin':
                    pool = [(j, rb) for j, rb in pool if _sim(ra['metin'], rb['metin']) >= 0.85]
                else:
                    pool = [(j, rb) for j, rb in pool if abs(rb['taban'] - ra['taban']) <= 16 and abs(rb['solX'] - ra['solX']) <= 48]
                if not pool:
                    continue
                j, rb = min(pool, key=lambda p: dist(ra, p[1]))
                used.add(j); pairs[i] = (rb, stage)
        for i, ra in enumerate(lines):
            cls = ra.get('kabul') or ('tam' if ra.get('eslesme', 1) >= 0.85 else 'sinif')
            fa = ra['font']
            if i not in pairs:
                ok_all = False
                rows.append((pa.get('ad', ''), ra['metin'][:42], cls, '—', '%s %s %.1f' % (fa['aile'][:12], fa['agirlik'], fa['px']), '—', '', '', '', '', '', 'KALDI (eşleşmedi)'))
                continue
            rb, stage = pairs[i]
            compared += 1
            fb = rb['font']
            dx, dy = rb['solX'] - ra['solX'], rb['taban'] - ra['taban']
            ds, dl = fb['px'] - fa['px'], rb.get('harfAraligiPx', 0) - ra.get('harfAraligiPx', 0)
            if cls == 'konum':
                ok = abs(dx) <= 2 and abs(dy) <= 2
            elif cls == 'sinif':
                ok = weight_ok(fa, fb) and abs(ds) <= 1.0
            else:
                ok = abs(dx) <= 2 and abs(dy) <= 2 and abs(ds) <= 0.5 and abs(dl) <= 0.5 and weight_ok(fa, fb)
            ok_all &= ok
            caps = ''
            if caps_line(ra['metin']) and 'buyukHarfPx' in ra and 'buyukHarfPx' in rb:
                caps = '%+d' % (rb['buyukHarfPx'] - ra['buyukHarfPx'])
            rows.append((pa.get('ad', ''), ra['metin'][:42], cls, stage, '%s %s %.1f' % (fa['aile'][:12], fa['agirlik'], fa['px']),
                         '%s %s %.1f' % (fb['aile'][:12], fb['agirlik'], fb['px']), '%+.1f' % dx, '%+.1f' % dy, '%+.1f' % ds, '%+.1f' % dl, caps,
                         'geçti' if ok else 'KALDI'))
    if compared == 0:
        ok_all = False
    return ok_all, rows, compared


def paper_rows(unity_rects, canon_rects):
    out = []
    canon = {c['ad']: c for c in canon_rects or []}
    for u in unity_rects:
        c = canon.get(u['ad'])
        if c is None:
            out.append('| %s | %s · %s · %.2f° | — | — | — |' % (u['ad'], u['merkez'], u['boyut'], u.get('aciDerece', 0)))
            continue
        dc = math.hypot(u['merkez'][0] - c['merkez'][0], u['merkez'][1] - c['merkez'][1])
        dw, dh = u['boyut'][0] - c['boyut'][0], u['boyut'][1] - c['boyut'][1]
        da = u.get('aciDerece', 0) - c.get('aciDerece', 0)
        su, sc = u.get('aciDerece', 0), c.get('aciDerece', 0)
        sign = 'aynı' if (su == 0 and sc == 0) or su * sc > 0 else 'FARKLI'
        out.append('| %s | (%.1f; %.1f) %.1f × %.1f · %.2f° | (%.1f; %.1f) %.1f × %.1f · %.2f° | merkez %.1f px · boyut %+.1f / %+.1f · açı %+.2f° | %s |' % (
            u['ad'], u['merkez'][0], u['merkez'][1], u['boyut'][0], u['boyut'][1], su, c['merkez'][0], c['merkez'][1], c['boyut'][0], c['boyut'][1], sc,
            dc, dw, dh, da, sign))
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('kare'); ap.add_argument('kagitlar'); ap.add_argument('kabul')
    ap.add_argument('--olcum', required=True); ap.add_argument('--rapor', required=True)
    ap.add_argument('--kanonik'); ap.add_argument('--kart', default=''); ap.add_argument('--dil', default='tur+eng')
    ap.add_argument('--kagit-raporu', help='kâğıt farkı tablosu için Unity dikdörtgenleri (verilmezse kagitlar)')
    a = ap.parse_args()
    rects = load(a.kagitlar)
    measure(a.kare, a.olcum, rects, a.dil)
    target, unity = load(a.kabul), load(a.olcum)
    ok, rows, compared = compare(target, unity)
    canon = load(a.kanonik) if a.kanonik else None
    L = ['# %s · yazı karşılaştırması (kâğıt kabulü, E3 0c)' % a.kart, '',
         'Kare: `%s` · Unity kâğıtları: `%s` · hedef: `%s`' % (os.path.relpath(a.kare), os.path.relpath(a.kagitlar), os.path.relpath(a.kabul)), '',
         'Ölçüt (PROMPT §3.3, plan §0.3): tam = x ve taban ±2 px, punto ±0,5, harf aralığı ±0,5, aynı aile ve ağırlık (Libre Franklin ±1 kademe, K69);'
         ' sınıf = aile, ağırlık, punto ±1; konum = x ve taban ±2. "Büyük harf" bilgi sütunudur (inişsiz büyük harfli satırda mürekkep yüksekliği farkı).', '']
    if canon:
        L += ['## Kâğıtlar (Unity ↔ kanonik)', '', '| Kâğıt | Unity | Kanonik (tasarım) | Fark | İşaret |', '|---|---|---|---|---|']
        L += paper_rows(load(a.kagit_raporu) if a.kagit_raporu else rects, canon)
        L.append('')
    n = {c: [0, 0] for c in ('tam', 'sinif', 'konum')}
    for r in rows:
        n[r[2]][0] += 1
        n[r[2]][1] += r[-1] == 'geçti'
    total = sum(v[0] for v in n.values()); passed = sum(v[1] for v in n.values())
    L += ['## Özet', '', 'Satır: %d · geçti %d (tam %d/%d · sınıf %d/%d · konum %d/%d) · sonuç **%s**' % (
        total, passed, n['tam'][1], n['tam'][0], n['sinif'][1], n['sinif'][0], n['konum'][1], n['konum'][0], 'GEÇTİ' if ok else 'KALDI'), '']
    L += ['## Satırlar', '', '| Kâğıt | Metin (hedef) | Kabul | Eşleme | Hedef font | Unity font | Δx | Δtaban | Δpunto | Δharf ar. | Büyük harf | Durum |',
          '|---|---|---|---|---|---|---|---|---|---|---|---|']
    L += ['| ' + ' | '.join(str(c).replace('|', '¦') for c in r) + ' |' for r in rows]
    if compared == 0:
        L += ['', 'Hiç satır karşılaştırılmadı: KALDI.']
    with open(a.rapor, 'w', encoding='utf-8') as f:
        f.write('\n'.join(L) + '\n')
    print('%s: %d/%d satır geçti (tam %d/%d, sınıf %d/%d, konum %d/%d) · %s' % (a.kart, passed, total, n['tam'][1], n['tam'][0], n['sinif'][1], n['sinif'][0],
                                                                                 n['konum'][1], n['konum'][0], 'GEÇTİ' if ok else 'KALDI'))
    sys.exit(0 if ok else 1)


if __name__ == '__main__':
    main()
