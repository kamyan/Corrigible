using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Ek 4 · E3 11.9 (K4-S6, tasarım K4 "DEPO · KULLANILABİLİR KİTLER"): depodaki eşyanın kit kartı yüzü, 122 × 70 mm (<c>ItemCard.prefab</c>'ın
    /// <c>Depo yüzü</c> çocuğu; mesh <c>e3_k4_kit_kart</c>). Sol üstte eşyanın adı (CP 700; sığmazsa küçülür), sol altta yığının sayısı ("×n";
    /// <see cref="StoreView"/> yığının üst kartına yazar, alttakilerde boş). <see cref="BoardCardView"/> sahibi olmayan eşyada açar (sahibi olanda
    /// çip, <see cref="ItemChipFace"/>). Veri anlık görüntüden gelir (çevrilmiş); yüz <c>Loc</c> çağırmaz.
    /// </summary>
    public sealed class ItemDepotFace : MonoBehaviour
    {
        [SerializeField] TMP_Text nameText, countText;
        [Tooltip("Adın en çok genişliği (m, 3B TMP; token board.k4.depot.kit.name.maxMm); aşarsa en çok minScale'e dek küçülür.")]
        [SerializeField] float nameMaxWidth = 0.108f;
        [SerializeField] float minScale = 0.8f;

        string cachedName, cachedCount;
        float nameBaseSize = -1f;

        public TMP_Text NameText => nameText;
        public TMP_Text CountText => countText;

        /// <summary>Kartın adını bağlar; aynıysa yazmaz.</summary>
        public void Bind(ItemCardData d)
        {
            if (d == null || cachedName == d.Name) return;
            cachedName = d.Name;
            if (nameText == null) return;
            if (nameBaseSize < 0f) nameBaseSize = nameText.fontSize;
            float size = nameBaseSize;
            if (!string.IsNullOrEmpty(d.Name))
            {
                if (nameText.fontSize != nameBaseSize) nameText.fontSize = nameBaseSize;
                float w = nameText.GetPreferredValues(d.Name, float.PositiveInfinity, float.PositiveInfinity).x;
                if (w > nameMaxWidth) size = Mathf.Max(nameBaseSize * minScale, nameBaseSize * nameMaxWidth / w * 0.995f);
            }
            if (nameText.fontSize != size) nameText.fontSize = size;
            nameText.text = d.Name ?? "";
        }

        /// <summary>Yığının sayısı ("×n"); boş ya da null gizler.</summary>
        public void SetCount(string text)
        {
            if (cachedCount == text) return;
            cachedCount = text;
            if (countText != null) countText.text = text ?? "";
        }
    }
}
