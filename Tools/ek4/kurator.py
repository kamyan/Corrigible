#!/usr/bin/env python3
"""Ek 4 · E3 adım 0c: yazı kabulünün küratörü (hedef ölçümü → kabul hedefi).

Hedef ölçümü (Tools/ek4/yazi_olc.py'nin kanonik kâğıt dikdörtgeniyle çıktısı, raporlar/E3/yazi/hedef_<kart>.json) ile küratör dosyası
(raporlar/E3/yazi/kurator/<kart>.json) birleşir; çıktı hedef_<kart>_kabul.json. Araç kopyasına (yazi_olc.py) dokunulmaz.

Küratör dosyası:
  {"kart": "K6", "olcum": "hedef_K6.json", "elle": "elle/hedef_K6_elle.json" (isteğe bağlı, küratör klasörüne göre),
   "satirlar": [...] (isteğe bağlı: ölçüm yerine doğrudan kabul satırları; K8A-oku'nun kfix hedefi),
   "kurallar": [{"kagit": "devir_fisi", "metin": "T-07 + 08:10", "basla": false, "islem": "disla" | "sinif" | "konum" | "parcali",
                 "aile": ..., "agirlik": ..., "px": ..., "ls": ..., "parcalar": ["V.014", "V.015"], "neden": "..."}]}
  Eşleme: kâğıt adı (verilmezse hepsi) ve normalleştirilmiş metin (yazi_olc._norm; "basla": true ise önek). Bir kural eşleşen bütün
  satırlara uygulanır; hiç satırla eşleşmeyen kural uyarı verir (ölçüm değiştiyse küratör de değişmeli).
  disla    satır kabulden çıkar (oyunda olmayan örnek içerik, OCR gürültüsü, döndürülmüş damga; PROMPT §0.2, K70).
  sinif    güvenilmez (eşleşme < 0,85) ya da yanlış okunmuş satırın stili kart tablosundan / kfix'ten / komşu güvenilir satırdan
           kurulur; kabul yalnız stil sınıfıyla (aile, ağırlık, punto ±1; konum sonuca girmez).
  konum    karma satır (ör. ad CP 700 + rol LF 400 tek satırda): yalnız konum (sol x, taban ±2).
  parcali  satır elle kutulu parçalarla değiştirilir (elle dosyasındaki aynı metinli satırlar; analistlerin *_elle.json kalıbı,
           aynı kâğıt dikdörtgeninde); parçalar tam kabulle.
Kural dışı satırlar: eşleşme ≥ 0,85 tam kabul (x, taban ±2; punto, harf aralığı ±0,5; aile; ağırlık, Libre Franklin'de ±1 kademe
K69), < 0,85 stil sınıfı (yazi_olc'un kuralı). Her satıra "kabul" ve küratör nedeni yazılır.

Kullanım (proje kökünden):
  Tools/ek4-python -I Tools/ek4/kurator.py <kurator.json> [--cikti <hedef_kart_kabul.json>]
Belirlenimci; çıkış kodu: eşleşmeyen kural varsa 2, değilse 0.
"""
import sys, os, json, argparse, copy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from yazi_olc import _norm  # noqa: E402  (aynı klasördeki düzeltilmiş araç; değiştirilmez)


def load(p):
    with open(p, encoding='utf-8') as f:
        return json.load(f)


def matches(rule, paper, line):
    if rule.get('kagit') and rule['kagit'] != paper:
        return False
    a, b = _norm(line.get('metin', '')), _norm(rule['metin'])
    return a.startswith(b) if rule.get('basla') else a == b


def apply(cur_path, out_path=None):
    base = os.path.dirname(os.path.abspath(cur_path))
    cur = load(cur_path)
    yazi = os.path.dirname(base)
    if cur.get('satirlar') is not None:
        res = {'kare': cur.get('kare', ''), 'kaynak': cur.get('kaynak', 'kurator'), 'kagitlar': cur['satirlar']}
        for k in res['kagitlar']:
            for r in k['satirlar']:
                r.setdefault('kabul', 'tam'); r.setdefault('eslesme', 1.0)
        unused = []
    else:
        res = copy.deepcopy(load(os.path.join(yazi, cur['olcum'])))
        elle = load(os.path.join(base, cur['elle'])) if cur.get('elle') else []
        used = [0] * len(cur.get('kurallar', []))
        for k in res['kagitlar']:
            out = []
            for r in k['satirlar']:
                rule_i = next((i for i, q in enumerate(cur.get('kurallar', [])) if matches(q, k['ad'], r)), None)
                if rule_i is None:
                    if 'font' in r:
                        r['kabul'] = 'tam' if r.get('eslesme', 0) >= 0.85 else 'sinif'
                        out.append(r)
                    continue
                used[rule_i] += 1
                q = cur['kurallar'][rule_i]
                op = q['islem']
                if op == 'disla':
                    continue
                if op == 'sinif':
                    r['font'] = {'aile': q['aile'], 'agirlik': q['agirlik'], 'px': q['px']}
                    if 'ls' in q:
                        r['harfAraligiPx'] = q['ls']
                    r['kabul'] = 'sinif'; r['kurator'] = q.get('neden', '')
                    out.append(r)
                elif op == 'konum':
                    r.setdefault('font', {'aile': '-', 'agirlik': 0, 'px': 0})
                    r['kabul'] = 'konum'; r['kurator'] = q.get('neden', '')
                    out.append(r)
                elif op == 'parcali':
                    for name in q['parcalar']:
                        part = next((e for e in elle if _norm(e['metin']) == _norm(name)), None)
                        if part is None:
                            print('UYARI: elle parça yok:', name, file=sys.stderr); continue
                        p = copy.deepcopy(part); p['kabul'] = 'tam'; p['kurator'] = q.get('neden', '') + ' (elle parça)'
                        out.append(p)
                else:
                    raise SystemExit('bilinmeyen işlem: ' + op)
            k['satirlar'] = sorted(out, key=lambda r: (r.get('taban', 0), r.get('solX', 0)))
        unused = [cur['kurallar'][i] for i, n in enumerate(used) if n == 0]
        res['kurator'] = os.path.relpath(cur_path, yazi)
    out_path = out_path or os.path.join(yazi, 'hedef_%s_kabul.json' % cur['kart'])
    with open(out_path, 'w', encoding='utf-8') as f:
        json.dump(res, f, ensure_ascii=False, indent=1)
    n = {c: sum(1 for k in res['kagitlar'] for r in k['satirlar'] if r.get('kabul') == c) for c in ('tam', 'sinif', 'konum')}
    print('%s: tam %d · sinif %d · konum %d → %s' % (cur['kart'], n['tam'], n['sinif'], n['konum'], os.path.relpath(out_path)))
    for q in unused:
        print('UYARI: eşleşmeyen kural:', q.get('kagit', '*'), q['metin'], file=sys.stderr)
    return 2 if unused else 0


if __name__ == '__main__':
    ap = argparse.ArgumentParser()
    ap.add_argument('kurator')
    ap.add_argument('--cikti')
    a = ap.parse_args()
    sys.exit(apply(a.kurator, a.cikti))
