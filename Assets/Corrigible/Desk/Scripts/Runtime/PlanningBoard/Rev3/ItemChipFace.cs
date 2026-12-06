using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Ek 4 · E3 11.5 (K4-S3, tasarım K4): eşya kartının cepteki yüzü, kişi kartının sağındaki 72 × 26,5 mm çip (<c>ItemCard.prefab</c>'ın
    /// <c>Cep yüzü</c> çocuğu; mesh <c>e3_k4_cip</c>: 0 zemin, 1 yuva sekmesi, 2 pirinç raptiye). Sol sekme yuvanın rengi (kit, zırh, yardımcı;
    /// <see cref="tabMaterials"/>) ve harfi (sözcüğün ilk harfi: KİT → K, ZIRH → Z, YARDIMCI → Y; EN KIT, ARMOUR, AID), sağda eşyanın adı (iki
    /// satıra sarar; sığmazsa <see cref="minScale"/>'e kadar küçülür). <see cref="BoardCardView"/> sahipliğe göre açar; veri anlık görüntüden
    /// gelir (çevrilmiş), yüz <c>Loc</c> çağırmaz.
    /// </summary>
    public sealed class ItemChipFace : MonoBehaviour
    {
        [Tooltip("Çipin mesh'i (alt mesh 1: sekme).")]
        [SerializeField] MeshRenderer chip;
        [SerializeField] int tabSlot = 1;
        [Tooltip("Sekme malzemesi, ItemSlotKind sırasıyla: kit, zırh, yardımcı (materials.room.e3.k4SekmeK/Z/Y).")]
        [SerializeField] Material[] tabMaterials = new Material[3];
        [SerializeField] TMP_Text letter, nameText;
        [Tooltip("Adın kutusu (m; 3B TextMeshPro, kart yereli): genişlik ve iki satırın yüksekliği.")]
        [SerializeField] float nameMaxWidth = 0.052f, nameMaxHeight = 0.025f;
        [Tooltip("Ad sığmazsa prefab puntosunun en çok bu oranına kadar küçülür (em 14,1 → 12,4 mm: K4'te 14 px).")]
        [SerializeField] float minScale = 0.88f;

        string cachedName, cachedLetter;
        int cachedSlot = -1;
        float nameBaseSize = -1f;

        public TMP_Text Letter => letter;
        public TMP_Text NameText => nameText;
        public MeshRenderer Chip => chip;

        /// <summary>Çipi bağlar; aynıysa hiçbir şey yazmaz.</summary>
        public void Bind(ItemCardData d, BoardWords words)
        {
            if (d == null) return;
            int slot = (int)d.Slot;
            string word = slot == 0 ? words?.Kit : slot == 1 ? words?.Armor : words?.Aid;
            string l = string.IsNullOrEmpty(word) ? "" : word.Substring(0, 1);
            if (cachedName == d.Name && cachedSlot == slot && cachedLetter == l) return;
            cachedName = d.Name; cachedSlot = slot; cachedLetter = l;
            if (letter != null) letter.text = l;
            FitName(d.Name ?? "");
            if (chip != null && tabMaterials != null && slot >= 0 && slot < tabMaterials.Length && tabMaterials[slot] != null)
            {
                var mats = chip.sharedMaterials;
                if (tabSlot >= 0 && tabSlot < mats.Length && mats[tabSlot] != tabMaterials[slot])
                {
                    mats[tabSlot] = tabMaterials[slot];
                    chip.sharedMaterials = mats;
                }
            }
        }

        /// <summary>Ad kutuya sığmazsa (en uzun sözcük satıra, sarılmış adın mürekkep yüksekliği çipe) en çok <see cref="minScale"/>'e kadar
        /// küçülür; sığanda prefab puntosu.</summary>
        void FitName(string name)
        {
            if (nameText == null) return;
            if (nameBaseSize < 0f) nameBaseSize = nameText.fontSize;
            if (nameText.fontSize != nameBaseSize) nameText.fontSize = nameBaseSize;
            nameText.text = name;
            if (string.IsNullOrEmpty(name)) return;
            float size = nameBaseSize;
            var words = name.Split(' ');
            for (int i = 0; i < 30; i++)
            {
                // En uzun sözcük satıra sığmalı (sığmazsa TMP sözcüğü böler: "Teknisye/n") ve sarılmış ad iki satırı aşmamalı
                float longest = 0f;
                foreach (var w in words) if (w.Length > 0) longest = Mathf.Max(longest, nameText.GetPreferredValues(w, float.PositiveInfinity, float.PositiveInfinity).x);
                // Yükseklik mürekkepten (çizilmiş satırlar): TMP'nin tercih edilen yüksekliği LF'nin geniş satır payını sayar, iki satırı
                // gereksizce tek satıra küçültüyordu
                nameText.ForceMeshUpdate();
                float inkH = nameText.GetRenderedValues(false).y;
                if (inkH <= nameMaxHeight + 1e-5f && longest <= nameMaxWidth + 1e-5f) break;
                if (size <= nameBaseSize * minScale + 1e-6f) break;
                size = Mathf.Max(nameBaseSize * minScale, size * 0.97f);
                nameText.fontSize = size;
            }
        }
    }
}
