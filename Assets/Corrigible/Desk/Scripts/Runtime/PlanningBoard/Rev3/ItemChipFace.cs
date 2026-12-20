using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Eşya kartının sahibindeki yüzü (<c>ItemCard.prefab</c>'ın <c>Cep yüzü</c> çocuğu): Ek 5 · Ek5-F4'ten beri kişi fişinin altında, yalnız adı yazılı kit
    /// kâğıdı (200 × 26 px; ölçüler <see cref="KitPaperLayout"/>). Kâğıt ışık haritalı (<see cref="BoardPaper"/>), yazı <see cref="BoardInk"/>'in izleme
    /// kipinde: kâğıt panoda taşınır. 176 px'e sığmayan ad iki satıra sarar, punto küçülmez. Boyu <see cref="BoardView3D"/> dizer
    /// (<see cref="SetHeight"/>). <see cref="BoardCardView"/> sahipliğe göre açar; veri anlık görüntüden gelir (çevrilmiş), yüz <c>Loc</c> çağırmaz.
    /// </summary>
    public sealed class ItemChipFace : MonoBehaviour
    {
        [SerializeField] TMP_Text nameText;
        [Tooltip("Birim kâğıt; ölçeği kâğıdın boyu.")]
        [SerializeField] Transform paper;
        [SerializeField] MeshFilter shadow;
        [Tooltip("Gölge mesh'leri kâğıdın boyuna göre: 26, 22 (üç kâğıt), 44 px (iki satır). En yakın boy seçilir.")]
        [SerializeField] Mesh[] shadows = new Mesh[0];

        string cachedName;
        float heightPx;
        bool wraps;

        public TMP_Text NameText => nameText;
        public Transform Paper => paper;
        public MeshFilter Shadow => shadow;
        /// <summary>Ad tek satıra sığmıyor: kâğıt iki satırlık boyu ister.</summary>
        public bool Wraps => wraps;
        public Vector2 SizePx => new Vector2(KitPaperLayout.SizePx.x, heightPx > 0 ? heightPx : KitPaperLayout.SizePx.y);

        /// <summary>Adı yazar; aynıysa hiçbir şey yapmaz.</summary>
        public void Bind(ItemCardData d)
        {
            if (d == null || nameText == null || cachedName == d.Name) return;
            cachedName = d.Name;
            nameText.text = d.Name ?? "";
            wraps = nameText.GetPreferredValues(nameText.text, float.PositiveInfinity, float.PositiveInfinity).x > KitPaperLayout.NameMaxPx * PersonCardLayout.Metre + 1e-5f;
            float h = SizePx.y;
            heightPx = 0;   // satır sayısı değişmiş olabilir: yazı yeniden yerleşir
            SetHeight(h);
        }

        /// <summary>Kâğıdın boyu (px): kâğıt, gölge ve yazının yeri.</summary>
        public void SetHeight(float px)
        {
            if (Mathf.Approximately(px, heightPx)) return;
            heightPx = px;
            float m = PersonCardLayout.Metre;
            var size = SizePx;
            if (paper != null) paper.localScale = new Vector3(size.x * m, size.y * m, 1);
            if (shadow != null && shadows.Length > 0)
            {
                int best = 0;
                for (int i = 1; i < shadows.Length; i++) if (Mathf.Abs(ShadowHeight(i) - px) < Mathf.Abs(ShadowHeight(best) - px)) best = i;
                if (shadow.sharedMesh != shadows[best]) shadow.sharedMesh = shadows[best];
            }
            if (nameText == null) return;
            bool two = wraps && KitPaperLayout.FitsTwoLines(px);
            nameText.textWrappingMode = two ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            nameText.overflowMode = TextOverflowModes.Ellipsis;
            var face = nameText.font.faceInfo;
            float line = KitPaperLayout.LinePx(px), em = KitPaperLayout.NameEm;
            nameText.lineSpacing = two ? (line / em - face.lineHeight / face.pointSize) * 100f : 0;
            var r = nameText.rectTransform;
            r.sizeDelta = new Vector2(KitPaperLayout.NameMaxPx, 2 * em + (two ? 2 * line : 0)) * m;
            r.anchoredPosition3D = new Vector3((KitPaperLayout.NameLeftPx - size.x / 2) * m, (size.y / 2 - KitPaperLayout.BaselinePx(px, two)) * m, r.localPosition.z);
        }

        /// <summary><see cref="shadows"/>'un sırası: tek satır, üç kâğıtlı dizi, iki satır.</summary>
        public static float ShadowHeight(int i) => i == 0 ? KitPaperLayout.SizePx.y : i == 1 ? KitPaperLayout.LowHeightPx : KitPaperLayout.WrapHeightPx;
    }
}
