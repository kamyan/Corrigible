#!/bin/zsh
# Ek 5 kare karşılaştırması (PROMPT_rev6_ek5 §5; plan E5_Ek5_plan §0.2 (d), §0.3). Tools/ek4_karsilastir.sh'in Ek 5 sarmalayıcısı
# (Ek5-A0): karşılaştırıcı aynı (Ek 4 paketinin araclar/rev6_karsilastir.py'si), hedef ve çapalar Ek 5 paketinden, raporlar
# uygulama_ek5/raporlar altına. Ek 4 aracından farkı: özet negatif skorlu çapayı da okur (Ek 4'ün regex'i düşürüyordu, adim_B1 notu)
# ve Python -I -B ile koşar.
# Kullanım: Tools/ek5_karsilastir.sh <aşama> [kart ...]
#   <aşama>: rapor klasörü, alt klasörlü olabilir (A/Ek5-A9a/tur1, B/Ek5-B7 …). Kart verilmezse kare klasöründeki bütün kareler.
#   Kareler: Docs/UI_Rev6/uygulama_ek5/unity/<kart>.png. Ara tur için EK5_KARELER=<klasör> (mutlak ya da proje köküne göre;
#   ör. Temp/ek5/<adım>/<tur>). Son kare klasörü yalnız planın "son kare" dediği adımlarda yazılır.
#   Raporlar: Docs/UI_Rev6/uygulama_ek5/raporlar/<aşama>/<kart>_rapor.md, <kart>_yanyana.jpg ve OZET.md.
#   Ek 5 paketinde hedefi ya da çapası olmayan kare (Ek 4 kartları, E-bant, Baskin-ortamlari) karşılaştırılmaz: Ek 4 aracıyla ölçülür.
#   Çıkış kodu: bütün kartlar geçtiyse 0, en az biri kaldıysa ya da araç hata verdiyse 1, özet yazılamadıysa 2.
set -u
ROOT="${0:A:h:h}"
DOCS="${ROOT:h}/Docs"  # Docs projenin yanında (../Docs), git deposunun dışında
EK5="$DOCS/UI_Rev6/uygulama_ek5"
PKG="$EK5/SonSalter_Rev6_Ek5"
TOOL="$DOCS/UI_Rev6/uygulama_ek4/SonSalter_Rev6_Ek4/araclar/rev6_karsilastir.py"
PY="$ROOT/Tools/ek4-python"
STAGE="${1:?aşama gerekli (A/Ek5-A9a, B/Ek5-B7 …)}"; shift
OUT="$EK5/raporlar/$STAGE"
mkdir -p "$OUT"
FRAMES="${EK5_KARELER:-$EK5/unity}"
[[ "$FRAMES" = /* ]] || FRAMES="$ROOT/$FRAMES"
if (( $# > 0 )); then cards=("$@"); else cards=(${(f)"$(ls "$FRAMES" 2>/dev/null | sed -n 's/\.png$//p' | sort)"}); fi
pass=0; fail=0; skip=0
for c in $cards; do
  img="$FRAMES/$c.png"
  if [[ ! -f "$img" ]]; then echo "$c: kare yok"; skip=$((skip+1)); continue; fi
  if [[ ! -f "$PKG/capalar/$c.json" ]]; then echo "$c: Ek 5 çapası yok"; skip=$((skip+1)); continue; fi
  if [[ ! -f "$PKG/hedef/$("$PY" -I -B -c 'import json,sys; print(json.load(open(sys.argv[1], encoding="utf-8")).get("hedef", sys.argv[2] + ".png"))' "$PKG/capalar/$c.json" "$c")" ]]; then
    echo "$c: Ek 5 hedefi yok"; skip=$((skip+1)); continue
  fi
  # Önceki koşunun raporu kalmasın: araç çökerse eski sonuç bu koşununki sanılmaz
  rm -f "$OUT/${c}_rapor.md" "$OUT/${c}_yanyana.jpg"
  if "$PY" -I -B "$TOOL" "$c" "$img" --paket "$PKG" --cikti "$OUT" >/dev/null 2>"$OUT/$c.err"; then
    echo "$c: GEÇTİ"; pass=$((pass+1))
  else
    if [[ ! -s "$OUT/${c}_rapor.md" ]]; then echo "$c: HATA $(head -1 "$OUT/$c.err")"; else echo "$c: KALDI"; fi
    fail=$((fail+1))
  fi
  [[ -s "$OUT/$c.err" ]] || rm -f "$OUT/$c.err"
done
"$PY" -I -B - "$OUT" "$FRAMES" "$STAGE" "$PKG" <<'PY' || { echo "özet yazılamadı"; exit 2; }
import sys, os, re, math, glob, json, datetime
out, frames, stage, pkg = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4]
rows = []
for f in sorted(glob.glob(os.path.join(out, '*_rapor.md'))):
    card = os.path.basename(f)[:-len('_rapor.md')]
    spec_path = os.path.join(pkg, 'capalar', card + '.json')
    # Yalnız Ek 5 çapası olan kartların raporları (aşamanın kendi raporu özete girmez)
    if not os.path.exists(spec_path): continue
    t = open(f, encoding='utf-8').read()
    res = re.search(r'Sonuç: \*\*(\w+)\*\*', t)
    if not res: continue
    # Skor negatif olabilir (TM_CCOEFF_NORMED −1…1); sapma "—" ise yama okunamadı (geçmez, uzunluğa girmez)
    anchors = re.findall(r'^\| \d+ \| [^|]* \| -?\d+, -?\d+ \| (—|[-+]\d+, [-+]\d+) \| (-?[\d.]+) \| (\S+) \|', t, re.M)
    colors = re.findall(r'^\| [^|]* \| -?\d+, -?\d+, \d+, \d+ \| ([\d.]+) \| (\S+) \|', t, re.M)
    spec = json.load(open(spec_path, encoding='utf-8'))
    n_a, n_c = len(spec.get('capalar', [])), len(spec.get('bolgeler', []))
    ap = sum(1 for a in anchors if a[2] == 'geçti')
    devs = [math.hypot(*[int(v) for v in a[0].split(', ')]) for a in anchors if a[0] != '—']
    dev = sum(devs) / len(devs) if devs else float('nan')
    cp = sum(1 for c in colors if c[1] == 'geçti')
    mx = max((float(c[0]) for c in colors), default=float('nan'))
    img = os.path.join(frames, card + '.png')
    when = datetime.datetime.fromtimestamp(os.path.getmtime(img)).strftime('%Y-%m-%d %H:%M') if os.path.exists(img) else '-'
    # Okunan satır sayısı çapa dosyasındakinden azsa uyarı (özetin eksik okumasını gizlemesin)
    note = '' if (len(anchors) == n_a and len(colors) <= n_c) else ' (okunan %d/%d çapa, %d/%d bölge)' % (len(anchors), n_a, len(colors), n_c)
    rows.append((card, when, ap, n_a, dev, cp, len(colors), mx, res.group(1) + note))
with open(os.path.join(out, 'OZET.md'), 'w', encoding='utf-8') as o:
    o.write(f'# Ek 5 · {stage} · kare karşılaştırması özeti\n\n')
    o.write('Ölçüt (Ek 5 §5, plan §0.3): çapa |dx|, |dy| ≤ 6 px ve skor ≥ 0,55; renk bölgesi ΔE00 ≤ 5; veri bölgeleri maskeli. '
            'Ortalama sapma = okunan çapa sapmalarının (dx, dy) uzunluk ortalaması. Renk toplamı: maskeyle ölçülebilen bölge sayısı.\n\n')
    o.write('| Kart | Kare | Çapa geçti / toplam | Ortalama sapma (px) | Renk geçti / toplam | En büyük ΔE00 | Sonuç |\n|---|---|---|---|---|---|---|\n')
    for r in rows:
        o.write((f'| {r[0]} | {r[1]} | {r[2]} / {r[3]} | {r[4]:.1f} | {r[5]} / {r[6]} | {r[7]:.1f} | {r[8]} |\n').replace('.', ','))
print(f'özet: {os.path.join(out, "OZET.md")} ({len(rows)} kart)')
PY
echo "geçti=$pass kaldı=$fail atlandı=$skip"
(( fail == 0 ))
