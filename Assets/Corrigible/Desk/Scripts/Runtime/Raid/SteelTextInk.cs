using System;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Çelik HUD'daki bir yazının hangi malzemeyle çizileceğini belirleyen tek yer (Ek5-E2b, Ek5-S115 (a); raid_tokens <c>hud.ek5.text</c>).
    /// Fontların kendi malzemesi kâğıttaki koyu mürekkebe göre kalınlaştırılmıştır (<c>_WeightNormal</c>); koyu çelikteki açık ya da renkli yazı onunla
    /// tasarımdan kalın çıkar. Bu yüzden açık yazı fontun ince malzemesini, koyu yazı (sarı, yeşil ve açık zeminde) fontun kendi malzemesini alır.
    /// Karar yalnız yazının rengindendir: baskın HUD'unun yazısı rengini <see cref="RaidTheme.steelText"/>'in <see cref="Paint"/>'i ile alır. Tahta
    /// etiketi (<c>RaidScreenLabel</c>) bu derlemeyi görmez, açık yazısının malzemesi prefab'ında durur; testler aynı karar olduğunu denetler.
    /// Fontların kendi malzemesi değişmez: oda ve menü onları kullanır.
    /// Fontta olmayan harf (Libre Franklin'de →) yedek fonttan gelir ve onun kalınlığında kalır: TMP yedek malzemede <c>_WeightNormal</c>'i korur. Açık
    /// Libre Franklin yazısında ok bu yüzden kalın çizilir; ayrı simge ya da Plex Mono kullanılır.
    /// </summary>
    [CreateAssetMenu(menuName = "Corrigible/Steel Text Ink", fileName = "SteelTextInk")]
    public sealed class SteelTextInk : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public TMP_FontAsset font;
            [Tooltip("Fontun kendi malzemesinin kopyası, _WeightNormal'i hud.ek5.text.weightNormal'den; dokusu fontun atlası.")]
            public Material light;
        }

        [Tooltip("Bağıl parlaklığı (doğrusal) bundan büyük olan renk açık yazıdır (hud.ek5.text.lightFromLuminance).")]
        [SerializeField] float lightFromLuminance;
        [SerializeField] Entry[] fonts = Array.Empty<Entry>();

        /// <summary>Renk açık yazı mı: koyu mürekkepler (#14181A, #06271A) değil, çeliğin en koyu yazısı (#5D676C) evet.</summary>
        public bool IsLight(Color ink)
        {
            var c = ink.linear;
            return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b > lightFromLuminance;
        }

        /// <summary>Verilen fontla ve renkle yazılacak yazının malzemesi. Listede olmayan font kendi malzemesinde kalır.</summary>
        public Material For(TMP_FontAsset font, Color ink)
        {
            if (font == null) return null;
            if (IsLight(ink))
                for (int i = 0; i < fonts.Length; i++)
                    if (fonts[i].font == font && fonts[i].light != null) return fonts[i].light;
            return font.material;
        }

        /// <summary>Yazının rengini ve ona uyan malzemeyi verir. Fontu değişen yazı yeniden boyanır (TMP font değişince fontun malzemesine döner).</summary>
        public void Paint(TMP_Text text, Color ink)
        {
            text.color = ink;
            var m = For(text.font, ink);
            if (m != null && text.fontSharedMaterial != m) text.fontSharedMaterial = m;
        }
    }
}
