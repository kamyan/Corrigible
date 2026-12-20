using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Hammadde kartının yüzü (Ek 5 · Ek5-F8, kaynak/three/k4v8.js): krem kâğıtta yalnız ad ve depoda kalan (serbest) sayı; sayı sıfırsa turuncu. Serbest =
    /// stok − üretime konan − iş emrine ayrılan (<c>Simulation.BoardMaterialFree</c>); stok ve ayrılan, kartın üstüne gelme satırındadır. Yazılar 3B
    /// TMP, yerleri prefab'da (token <c>board.k4v8.type.depotName</c>, <c>depotNumber</c>); kart panoda taşındığı için kâğıt <see cref="BoardPaper"/>,
    /// yazılar <see cref="BoardInk"/> izleme kipinde.
    /// </summary>
    public sealed class MaterialCardFace : CardFace
    {
        [SerializeField] TMP_Text nameText, freeText;

        bool bound;
        string cachedName;
        int cachedFree;

        public override BoardCardKind Kind => BoardCardKind.Material;
        public override TMP_Text NameText => null;
        public TMP_Text MaterialName => nameText;
        public TMP_Text FreeText => freeText;

        public override IEnumerable<TMP_Text> ValueTexts
        {
            get
            {
                if (nameText != null) yield return nameText;
                if (freeText != null) yield return freeText;
            }
        }

        public override IEnumerable<(TMP_Text text, string reason)> SmallTexts { get { yield break; } }

        public override IEnumerable<(TMP_Text text, float maxWidthMm)> SingleLineFields
        {
            get
            {
                float width = BoardLayout.MaterialSizeMm.x;
                if (nameText != null) yield return (nameText, width - Pad("depotName.left", 10) - Pad("depotName.right", 10));
                if (freeText != null) yield return (freeText, width - Pad("depotName.left", 10) - Pad("depotNumber.right", 12));
            }
        }

        static float Pad(string key, float px) => BoardViewUtil.Num("board.k4v8.type." + key, px) / BoardLayout.PxPerMm;

        public override void Invalidate() => bound = false;

        /// <summary>Kartı bağlar; aynıysa hiçbir şey yazmaz. Değiştiyse true.</summary>
        public bool Bind(MaterialCardData d)
        {
            if (d == null || bound && cachedName == d.Name && cachedFree == d.Free) return false;
            bound = true;
            cachedName = d.Name;
            cachedFree = d.Free;
            CountBind();
            SetText(nameText, d.Name);
            SetText(freeText, Mathf.Max(0, d.Free).ToString(CultureInfo.InvariantCulture));
            SetColor(freeText, d.Free > 0 ? BoardViewUtil.Col("board.k4v8.colors.ink", new Color32(0x2B, 0x27, 0x22, 0xFF))
                : BoardViewUtil.Col("board.k4v8.colors.missing", new Color32(0xC8, 0x57, 0x2B, 0xFF)));
            return true;
        }
    }
}
