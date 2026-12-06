using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Ek 4 · E3 11.8 (K4-S7, k4b.js İŞ EMRİ): tarif kartının formdaki yüzü, 284 × 49 mm şerit (<c>RecipeCard.prefab</c>'ın <c>Form yüzü</c>
    /// çocuğu; mesh <c>e3_k4_tarif_serit</c>: krem kâğıt, solda yeşil bant, sağ üstte raptiye). Adı CP 700 (sığmazsa kısa adı), altında soluk
    /// satır (vardiya ve girdiler). <see cref="BoardCardView.SetFormMode"/> kart formdayken açar; defterden alınan kopya kart boyunda kalır.
    /// Metinler çevrilmiş gelir; yüz <c>Loc</c> çağırmaz.
    /// </summary>
    public sealed class RecipeStripFace : MonoBehaviour
    {
        [SerializeField] TMP_Text nameText, subText;
        [Tooltip("Adın en çok genişliği (m, 3B TMP; token board.k4.order.strip.name.maxMm): aşan tam adda kısa ad yazılır.")]
        [SerializeField] float nameMaxWidth = 0.240f;
        [Tooltip("Alt satırın en çok genişliği (m); aşarsa en çok minScale'e dek küçülür (kart yazısı: taşma kipi Overflow, otomatik punto yok).")]
        [SerializeField] float subMaxWidth = 0.255f;
        [SerializeField] float minScale = 0.8f;

        string cachedName, cachedShort, cachedSub;
        float subBaseSize = -1f;

        public TMP_Text NameText => nameText;
        public TMP_Text SubText => subText;

        /// <summary>Şeridi bağlar; aynıysa hiçbir şey yazmaz.</summary>
        public void Bind(string name, string shortName, string sub)
        {
            if (cachedName == name && cachedShort == shortName && cachedSub == sub) return;
            cachedName = name; cachedShort = shortName; cachedSub = sub;
            if (nameText != null)
            {
                string shown = name ?? "";
                if (!string.IsNullOrEmpty(shortName) && !string.IsNullOrEmpty(name)
                    && nameText.GetPreferredValues(name, float.PositiveInfinity, float.PositiveInfinity).x > nameMaxWidth + 1e-4f)
                    shown = shortName;
                nameText.text = shown;
            }
            if (subText != null)
            {
                // Uzun alt satır (üç girdi ve erzak) kutuya sığana dek küçülür, en çok minScale (ikincil yazı: "K4 yakın"da ≥ 14 px)
                if (subBaseSize < 0f) subBaseSize = subText.fontSize;
                if (subText.fontSize != subBaseSize) subText.fontSize = subBaseSize;
                float size = subBaseSize;
                if (!string.IsNullOrEmpty(sub))
                {
                    float w = subText.GetPreferredValues(sub, float.PositiveInfinity, float.PositiveInfinity).x;
                    if (w > subMaxWidth) size = Mathf.Max(subBaseSize * minScale, subBaseSize * subMaxWidth / w * 0.995f);
                }
                if (subText.fontSize != size) subText.fontSize = size;
                subText.text = sub ?? "";
            }
        }
    }
}
