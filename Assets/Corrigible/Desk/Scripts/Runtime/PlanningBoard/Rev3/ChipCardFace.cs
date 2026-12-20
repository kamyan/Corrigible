using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Bir birimlik hammadde fişinin yüzü: İŞ EMRİ'nin dolu yuva kâğıdı (<see cref="OrderSlotPaper"/>; Ek5-F6). Adı anlık görüntüden büyük harfle ve
    /// çevrilmiş gelir; boyunu ve puntosunu form verir (<see cref="Fit"/>). Mıknatısı yoktur.
    /// </summary>
    public sealed class ChipCardFace : CardFace
    {
        [SerializeField] OrderSlotPaper paper;

        bool bound;
        string cachedName;

        public override BoardCardKind Kind => BoardCardKind.Chip;
        public override TMP_Text NameText => null;
        public TMP_Text ChipName => paper != null ? paper.NameText : null;
        public OrderSlotPaper Paper => paper;

        public override IEnumerable<TMP_Text> ValueTexts { get { if (ChipName != null) yield return ChipName; } }
        public override IEnumerable<(TMP_Text text, string reason)> SmallTexts { get { yield break; } }
        public override IEnumerable<(TMP_Text text, float maxWidthMm)> SingleLineFields { get { yield break; } }

        public override void Invalidate() => bound = false;

        /// <summary>Fişi bağlar; aynıysa hiçbir şey yazmaz. Değiştiyse true.</summary>
        public bool Bind(ChipData d)
        {
            if (d == null || bound && cachedName == d.Name) return false;
            bound = true;
            cachedName = d.Name;
            CountBind();
            SetText(ChipName, d.Name);
            return true;
        }

        /// <summary>Kâğıdı <paramref name="used"/> girdili formun yuvasına göre boylar; <paramref name="em"/> formun ortak puntosu (px).</summary>
        public void Fit(int used, float em)
        {
            if (paper != null) paper.Fit(used, em);
        }
    }
}
