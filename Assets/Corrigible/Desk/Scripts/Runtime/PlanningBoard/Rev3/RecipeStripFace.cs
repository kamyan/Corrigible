using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Tarif kartının formdaki yüzü, emrin çıktısı (<c>RecipeCard.prefab</c>'ın <c>Form yüzü</c> çocuğu): 220 × 70 px krem kâğıt, solda yeşil sırt, ortada
    /// tarifin adı (Ek5-F6; kaynak/three/k4v8.js, token <c>board.k4v8.px.order</c>, <c>type.orderRecipe</c>). Sığmayan ad iki satıra sarar, punto küçülmez;
    /// vardiya ve girdiler üstüne gelince okunur. <see cref="BoardCardView.SetFormMode"/> kart formdayken açar; defterden alınan kopya kart boyunda kalır.
    /// Metin çevrilmiş gelir; yüz <c>Loc</c> çağırmaz.
    /// </summary>
    public sealed class RecipeStripFace : MonoBehaviour
    {
        [SerializeField] TMP_Text nameText;

        const string Type = "board.k4v8.type.orderRecipe.";
        string cachedName;

        public TMP_Text NameText => nameText;
        /// <summary>Ad iki satırda.</summary>
        public bool Wraps { get; private set; }

        /// <summary>Adın en çok eni (px): sırtın sağındaki paydan sağ paya dek.</summary>
        public static float NameMaxPx => BoardLayout.RecipeStripSizeMm.x * BoardLayout.PxPerMm - N("left", 26) - N("right", 10);

        static float N(string key, float fallback) => BoardViewUtil.Num(Type + key, fallback);

        /// <summary>Adı yazar; aynıysa hiçbir şey yapmaz.</summary>
        public void Bind(string name)
        {
            if (nameText == null || cachedName == name) return;
            cachedName = name;
            float m = PersonCardLayout.Metre, em = N("em", 22), line = N("line", 25);
            nameText.textWrappingMode = TextWrappingModes.NoWrap;
            nameText.lineSpacing = 0;
            Wraps = CardFace.WriteAndMeasure(nameText, name) > NameMaxPx * m;
            if (Wraps)
            {
                var face = nameText.font.faceInfo;
                nameText.textWrappingMode = TextWrappingModes.Normal;
                nameText.lineSpacing = (line / em - face.lineHeight / face.pointSize) * 100f;
            }
            var half = BoardLayout.RecipeStripSizeMm / 2000f;
            var r = nameText.rectTransform;
            r.sizeDelta = new Vector2(NameMaxPx, 2 * em + (Wraps ? 2 * line : 0)) * m;
            r.anchoredPosition3D = new Vector3(N("left", 26) * m - half.x, half.y - (N("baseline", 43) - (Wraps ? line / 2 : 0)) * m, r.localPosition.z);
        }
    }
}
