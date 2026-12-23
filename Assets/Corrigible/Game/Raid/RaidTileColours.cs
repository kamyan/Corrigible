using System;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Duvar karosunun kare başına rengi (Ek5-I3, Ek5-S175 (b)). Tasarım konteynerin ve bavulun rengini karenin kendisinden seçer
    /// (<c>kaynak/three/sk.js</c> <c>tWall</c> ve <c>aWall</c>); buradaki üreteç aynı tohumu ve aynı çağrı sırasını
    /// (<c>kaynak/three/rtex.js</c> <c>rng</c>, xorshift32) koşturur, yalnız renk dizinini saklar.
    /// Sunumdur: girdisi yalnız (x, y); <c>S.Rng</c>, saat ve durum okumaz, durum tutmaz. Bu yüzden aynı kare her kuruluşta, kayıttan
    /// devamda ve yıkılıp yeniden giydirildiğinde aynı renktedir.
    /// </summary>
    public static class RaidTileColours
    {
        /// <summary>Üretecin çağrı sırası: hangi parça, renkten önce ve sonra kaç sayı tüketir.</summary>
        public enum Form
        {
            /// <summary>Renk seçimi yok (kitin tek modeli).</summary>
            None,
            /// <summary>TESSEL'in konteyner istifi: parça başına renk, sahiplik kodu, x, z, dönüş.</summary>
            Containers,
            /// <summary>EDDY'nin bavul arabası: parça başına derinlik, boy, renk, kulp, etiket sınaması (tutarsa iki sayı daha), x, dönüş.</summary>
            Bags,
        }

        /// <summary>İstifin katı ve katın parçası (iki tasarımda da 2 × 3); dizin = kat × 3 + sıra, sıra kuzeyden güneye.</summary>
        public const int Tiers = 2, PerTier = 3, Items = Tiers * PerTier;

        const uint SeedFactor = 2654435761u;
        const double LabelChance = 0.55;

        /// <summary>Karenin altı parçasının renk dizini (alt kat 0–2, üst kat 3–5); <see cref="Form.None"/> ya da boş liste null.</summary>
        /// <param name="x">Sütun (Core'un x'i; A 0 … H 7).</param>
        /// <param name="y">Satır (Core'un y'si; 8 numaralı satır 0).</param>
        /// <param name="lower">Alt katın renk sayısı.</param>
        /// <param name="upper">Üst katın renk sayısı (listenin ilk <paramref name="upper"/> rengi).</param>
        public static int[] Pick(Form form, int seedX, int seedY, int seedBase, int lower, int upper, int x, int y)
        {
            if (form == Form.None || lower <= 0 || upper <= 0) return null;
            uint s = unchecked((uint)(x * seedX + y * seedY + seedBase) * SeedFactor);
            if (s == 0) s = 1;
            double Next()
            {
                s ^= s << 13; s ^= s >> 17; s ^= s << 5;
                return s / 4294967296.0;
            }
            void Skip(int n) { for (int i = 0; i < n; i++) Next(); }

            var colours = new int[Items];
            for (int i = 0; i < Items; i++)
            {
                if (form == Form.Bags) Skip(2);
                colours[i] = (int)(Next() * (i < PerTier ? lower : upper));
                if (form == Form.Containers) { Skip(4); continue; }
                Skip(1);
                if (Next() < LabelChance) Skip(2);
                Skip(2);
            }
            return colours;
        }
    }

    /// <summary>
    /// Kitin kare başına renk bloğu (Ek5-I3): üretecin katsayıları, renk başına malzemeler ve düz duvar ağının hangi alt ağının hangi parça
    /// olduğu. Yalnız <see cref="RaidRoomKit.wallModel"/>'e uygulanır; boş blok (<see cref="RaidTileColours.Form.None"/>) kitin tek
    /// rengidir. Yalnız renk değişir (Ek5-V410): parçanın yeri, boyu ve etiketi modelinkidir.
    /// </summary>
    [Serializable]
    public sealed class RaidTilePalette
    {
        [Serializable]
        public sealed class Colour
        {
            [Tooltip("Rengin malzemeleri, parçanın alt ağları sırasıyla (konteyner: uç, çatı, yan; bavul: gövde).")]
            public Material[] materials = Array.Empty<Material>();
        }

        [Serializable]
        public sealed class Item
        {
            [Tooltip("Modelin kendi rengi: seçim bu renge denk gelirse modelin kendi malzemeleri kalır.")]
            public int modelColour;
            [Tooltip("Parçanın düz duvar ağındaki alt ağları, Colour.materials sırasıyla.")]
            public int[] subMeshes = Array.Empty<int>();
        }

        [Tooltip("Üretecin çağrı sırası; None ise kitin tek rengi.")]
        public RaidTileColours.Form form;
        [Tooltip("Tohum = x × seedX + y × seedY + seedBase (sk.js tWall ve aWall).")]
        public int seedX, seedY, seedBase;
        [Tooltip("Üst katın renk sayısı (listenin ilk kaçı); alt kat bütün listeden seçer.")]
        public int upperColours;
        public Colour[] colours = Array.Empty<Colour>();
        [Tooltip("Altı parça: alt kat 0–2, üst kat 3–5, sıra kuzeyden güneye.")]
        public Item[] items = Array.Empty<Item>();

        public bool Empty => form == RaidTileColours.Form.None || colours == null || colours.Length == 0 || items == null || items.Length != RaidTileColours.Items;

        /// <summary>Karenin renk dizinleri; boş blokta null.</summary>
        public int[] Pick(int x, int y) => Empty ? null : RaidTileColours.Pick(form, seedX, seedY, seedBase, colours.Length, upperColours, x, y);

        /// <summary>
        /// Duvar hasarı (SonSalter_DuvarHasari §2): hasarlı ya da yıkık modelin yuvaları (<see cref="RaidModelMesh.paletteSlots"/>, parça × 4 + bölüm)
        /// sağlam duvarın bu karedeki renkleriyle. Seçim parçanın kendi rengine denk gelirse sağlam modelin o parçadaki malzemesi
        /// (<paramref name="intact"/>[<see cref="Item.subMeshes"/>]), değilse rengin malzemesi; böylece üç hâlde renk aynı kalır. −1 yuva modelin kendi
        /// malzemesi. Boş blokta modelin kendi dizisi; verilen diziler değişmez.
        /// </summary>
        public Material[] DressSlots(Material[] model, int[] slots, Material[] intact, int x, int y)
        {
            var picked = Pick(x, y);
            if (picked == null || model == null || slots == null) return model;
            var dressed = (Material[])model.Clone();
            for (int s = 0; s < slots.Length && s < dressed.Length; s++)
            {
                if (slots[s] < 0) continue;
                int i = slots[s] / 4, p = slots[s] % 4;
                if (i >= items.Length) continue;
                var subs = items[i].subMeshes;
                Material paint = null;
                if (picked[i] == items[i].modelColour) { if (intact != null && p < subs.Length && subs[p] >= 0 && subs[p] < intact.Length) paint = intact[subs[p]]; }
                else if (picked[i] < colours.Length && p < colours[picked[i]].materials.Length) paint = colours[picked[i]].materials[p];
                if (paint != null) dressed[s] = paint;
            }
            return dressed;
        }

        /// <summary>Modelin malzemelerinin karenin renkleriyle kopyası; boş blokta modelin kendi dizisi. Verilen dizi değişmez.</summary>
        public Material[] Dress(Material[] model, int x, int y)
        {
            var picked = Pick(x, y);
            if (picked == null || model == null) return model;
            var dressed = (Material[])model.Clone();
            for (int i = 0; i < items.Length; i++)
            {
                if (picked[i] == items[i].modelColour) continue;
                var paint = colours[picked[i]].materials;
                var subs = items[i].subMeshes;
                for (int p = 0; p < subs.Length && p < paint.Length; p++)
                    if (paint[p] != null && subs[p] >= 0 && subs[p] < dressed.Length) dressed[subs[p]] = paint[p];
            }
            return dressed;
        }
    }
}
