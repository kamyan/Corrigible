#!/bin/zsh
# Ek 4 · E3 adım 0c: kâğıt kartlarının yazı kabulü (plan §0.3). Araç kopyasına (Tools/ek4/yazi_olc.py) dokunulmaz.
# Kullanım: Tools/ek4/kagit_karsilastir.sh <aşama> <kart ...>
#   Kartlar: K23, K23-EN, K6, K8R, OP, FIN, K8A-oku.
#   Kareler: $EK4_KARELER/<kart>.png (varsayılan Docs/UI_Rev6/uygulama_ek4/unity/).
#   Unity kâğıtları: $EK4_KAGITLAR/<kart>.json ya da kare klasöründeki <kart>_kagitlar.json (kare zinciri yazar, E3 0a).
#     FIN: parçalı ölçüm (kanonik FIN_parcali.json'un ekran kutuları; ızgara ve damga dışarıda); kâğıt farkı son_rapor'la raporlanır.
#   Hedef: raporlar/E3/yazi/hedef_<kart>_kabul.json (Tools/ek4/kurator.py); kanonik dikdörtgenler raporlar/E3/yazi/kagitlar/.
#   Çıktı: raporlar/<aşama>/<kart>_yazi.md ve <kart>_yazi_unity.json.
# Çıkış kodu: bütün kartlar geçtiyse 0, değilse 1.
set -u
ROOT="${0:A:h:h:h}"
DOCS="${ROOT:h}/Docs"  # Docs projenin yanında (../Docs), git deposunun dışında
EK4="$DOCS/UI_Rev6/uygulama_ek4"
YAZI="$EK4/raporlar/E3/yazi"
STAGE="${1:?aşama gerekli (E3, E3/taban …)}"; shift
OUT="$EK4/raporlar/$STAGE"
FRAMES="${EK4_KARELER:-$EK4/unity}"; [[ "$FRAMES" = /* ]] || FRAMES="$ROOT/$FRAMES"
RECTS="${EK4_KAGITLAR:-}"; [[ -z "$RECTS" || "$RECTS" = /* ]] || RECTS="$ROOT/$RECTS"
mkdir -p "$OUT"
fail=0
for c in "$@"; do
  img="$FRAMES/$c.png"
  [[ -f "$img" ]] || { echo "$c: kare yok ($img)"; fail=1; continue; }
  if [[ -n "$RECTS" ]]; then rects="$RECTS/$c.json"; else rects="$FRAMES/${c}_kagitlar.json"; fi
  [[ -f "$rects" ]] || { echo "$c: Unity kâğıt dikdörtgeni yok ($rects)"; fail=1; continue; }
  kabul="$YAZI/hedef_${c}_kabul.json"
  [[ -f "$kabul" ]] || { echo "$c: kabul hedefi yok ($kabul; Tools/ek4/kurator.py)"; fail=1; continue; }
  canon="$YAZI/kagitlar/$c.json"; measure="$rects"; report_rects=()
  if [[ "$c" == FIN ]]; then measure="$YAZI/kagitlar/FIN_parcali.json"; report_rects=(--kagit-raporu "$rects"); fi
  "$ROOT/Tools/ek4-python" -I "$ROOT/Tools/ek4/kagit_karsilastir.py" "$img" "$measure" "$kabul" --olcum "$OUT/${c}_yazi_unity.json" \
      --rapor "$OUT/${c}_yazi.md" --kanonik "$canon" --kart "$c" $report_rects 2>"$OUT/$c.yazi.err" || fail=1
  [[ -s "$OUT/$c.yazi.err" ]] || rm -f "$OUT/$c.yazi.err"
done
exit $fail
