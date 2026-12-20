#!/bin/zsh
# Ek 4 kare karşılaştırması (PROMPT_rev6_ek4 §3.2, §3.5).
# Kullanım: Tools/ek4_karsilastir.sh <aşama> [kart ...]
#   <aşama>: rapor klasörü (E0, E1 …). Kart verilmezse unity/ klasöründeki bütün kareler.
#   Kareler: Docs/UI_Rev6/uygulama_ek4/unity/<kart>.png ("Corrigible/Rev6/Kareleri çek (Ek 4)" yazar). Başka klasör (taban, tur):
#   EK4_KARELER=<klasör> (Ek 4 · E3 adım 0a; mutlak ya da proje köküne göre). <aşama> alt klasörlü olabilir (E3/taban).
#   Raporlar: Docs/UI_Rev6/uygulama_ek4/raporlar/<aşama>/<kart>_rapor.md, <kart>_yanyana.jpg ve OZET.md.
#   Hedefi olmayan kare (M3-1…4: M3 bir dizi panosu) karşılaştırılmaz.
#   Çıkış kodu: bütün kartlar geçtiyse 0, en az biri kaldıysa ya da araç hata verdiyse 1, özet yazılamadıysa 2.
set -u
ROOT="${0:A:h:h}"
DOCS="${ROOT:h}/Docs"  # Docs projenin yanında (../Docs), git deposunun dışında
EK4="$DOCS/UI_Rev6/uygulama_ek4"
PKG="$EK4/SonSalter_Rev6_Ek4"
STAGE="${1:?aşama gerekli (E0, E1 …)}"; shift
OUT="$EK4/raporlar/$STAGE"
mkdir -p "$OUT"
FRAMES="${EK4_KARELER:-$EK4/unity}"
[[ "$FRAMES" = /* ]] || FRAMES="$ROOT/$FRAMES"
if (( $# > 0 )); then cards=("$@"); else cards=(${(f)"$(ls "$FRAMES" 2>/dev/null | sed -n 's/\.png$//p' | sort)"}); fi
pass=0; fail=0; skip=0; done_cards=()
for c in $cards; do
  img="$FRAMES/$c.png"
  if [[ ! -f "$img" ]]; then echo "$c: kare yok"; skip=$((skip+1)); continue; fi
  if [[ ! -f "$PKG/hedef/$c.png" || ! -f "$PKG/capalar/$c.json" ]]; then echo "$c: hedef yok"; skip=$((skip+1)); continue; fi
  # Önceki koşunun raporu kalmasın: araç çökerse eski sonuç bu koşununki sanılmaz
  rm -f "$OUT/${c}_rapor.md" "$OUT/${c}_yanyana.jpg"
  done_cards+=("$c")
  if "$ROOT/Tools/ek4-python" -I "$PKG/araclar/rev6_karsilastir.py" "$c" "$img" --paket "$PKG" --cikti "$OUT" >/dev/null 2>"$OUT/$c.err"; then
    echo "$c: GEÇTİ"; pass=$((pass+1))
  else
    if [[ ! -s "$OUT/${c}_rapor.md" ]]; then echo "$c: HATA $(head -1 "$OUT/$c.err")"; else echo "$c: KALDI"; fi
    fail=$((fail+1))
  fi
  [[ -s "$OUT/$c.err" ]] || rm -f "$OUT/$c.err"
done
"$ROOT/Tools/ek4-python" -I - "$OUT" "$FRAMES" "$STAGE" "$PKG" <<'PY' || { echo "özet yazılamadı"; exit 2; }
import sys, os, re, math, glob, datetime
out, frames, stage, pkg = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4]
rows = []
for f in sorted(glob.glob(os.path.join(out, '*_rapor.md'))):
    card = os.path.basename(f)[:-len('_rapor.md')]
    # Yalnız hedefi olan kartların raporları (aşamanın kendi raporu <aşama>_rapor.md özete girmez)
    if not (os.path.exists(os.path.join(pkg, 'hedef', card + '.png')) and os.path.exists(os.path.join(pkg, 'capalar', card + '.json'))): continue
    t = open(f, encoding='utf-8').read()
    if not re.search(r'Sonuç: \*\*', t): continue
    res = re.search(r'Sonuç: \*\*(\w+)\*\*', t)
    anchors = re.findall(r'^\| \d+ \| [^|]* \| [-\d]+, [-\d]+ \| ([-+\d]+), ([-+\d]+) \| ([\d.]+) \| (\S+) \|', t, re.M)
    colors = re.findall(r'^\| [^|]* \| \d+, \d+, \d+, \d+ \| ([\d.]+) \| (\S+) \|', t, re.M)
    ap = sum(1 for a in anchors if a[3] == 'geçti')
    dev = sum(math.hypot(int(a[0]), int(a[1])) for a in anchors) / len(anchors) if anchors else float('nan')
    cp = sum(1 for c in colors if c[1] == 'geçti')
    mx = max((float(c[0]) for c in colors), default=float('nan'))
    img = os.path.join(frames, card + '.png')
    when = datetime.datetime.fromtimestamp(os.path.getmtime(img)).strftime('%Y-%m-%d %H:%M') if os.path.exists(img) else '-'
    rows.append((card, when, ap, len(anchors), dev, cp, len(colors), mx, res.group(1) if res else '?'))
with open(os.path.join(out, 'OZET.md'), 'w', encoding='utf-8') as o:
    o.write(f'# Ek 4 · {stage} · kare karşılaştırması özeti\n\n')
    o.write('Ölçüt (§3.2): çapa |dx|, |dy| ≤ 6 px ve skor ≥ 0,55; renk bölgesi ΔE00 ≤ 5. Ortalama sapma = çapa sapmalarının (dx, dy) uzunluk ortalaması.\n\n')
    o.write('| Kart | Kare | Çapa geçti / toplam | Ortalama sapma (px) | Renk geçti / toplam | En büyük ΔE00 | Sonuç |\n|---|---|---|---|---|---|---|\n')
    for r in rows:
        o.write(f'| {r[0]} | {r[1]} | {r[2]} / {r[3]} | {r[4]:.1f} | {r[5]} / {r[6]} | {r[7]:.1f} | {r[8]} |\n'.replace('.', ','))
print(f'özet: {os.path.join(out, "OZET.md")} ({len(rows)} kart)')
PY
echo "geçti=$pass kaldı=$fail atlandı=$skip"
(( fail == 0 ))
