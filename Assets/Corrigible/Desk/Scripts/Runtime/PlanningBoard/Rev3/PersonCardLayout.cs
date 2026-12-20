using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Kişi fişinin (Ek 5 · Ek5-F3, PROMPT_rev6_ek5.md §2.4: 200 × 116 px) yüz geometrisi ve renkleri. Ölçüler tasarım pikseli, fişin sol üst
    /// köşesinden, y aşağı (token <c>board.k4v8.slip</c>, <c>type</c>, <c>colors</c>); <see cref="Local"/> kartın yereline çevirir. Buradaki sayılar
    /// yalnız tema anahtarı yokken kullanılan token değerleridir. Saf hesap: sahneye dokunmaz.
    /// </summary>
    public static class PersonCardLayout
    {
        const string Node = "board.k4v8.", Slip = Node + "slip.";

        static float N(string key, float fallback) => BoardViewUtil.Num(key, fallback);
        static Vector2 V(string key, float x, float y) => new Vector2(N(key + "[0]", x), N(key + "[1]", y));
        static Rect R(string key, float x, float y, float w, float h) => new Rect(V(key, x, y), new Vector2(N(key + "[2]", w), N(key + "[3]", h)));
        static Color Hex(int rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);

        // ---------------------------------------------------------------- birim

        /// <summary>Bir tasarım pikseli, kartın yerelinde (metre).</summary>
        public static float Metre => 0.001f / BoardLayout.PxPerMm;

        /// <summary>Fişteki nokta (px) → kartın yereli (metre; kök fişin ortası). <paramref name="frontMm"/> kâğıdın önüne.</summary>
        public static Vector3 Local(Vector2 px, float frontMm)
        {
            var half = SizePx * 0.5f;
            return new Vector3((px.x - half.x) * Metre, (half.y - px.y) * Metre, -frontMm * 0.001f);
        }

        /// <summary>3B TMP puntosu: em (px) → <c>fontSize</c>.</summary>
        public static float FontSize(float emPx) => emPx / BoardLayout.PxPerMm / 100f;

        // ---------------------------------------------------------------- fiş

        public const int Stats = 3;

        public static Vector2 SizePx => V(Slip + "size", 200, 116);
        public static Vector2 NamePx => V(Slip + "name", 82, 38);
        public static Rect IsNewPx => R(Slip + "isNew", 12, 82, 56, 18);

        /// <summary>Adın en çok eni: rol diski varken diske, yokken çizginin sonuna dek.</summary>
        public static float NameMaxPx(bool role) => role ? N(Slip + "nameMax.withRole", 79) : N(Slip + "nameMax.alone", 106);
        /// <summary>Sığmayan adın inebileceği en küçük punto; ondan sonra ad kısalır.</summary>
        public static float NameMinEmPx => N(Slip + "nameMax.minEm", 14);

        static readonly float[] StatTr = { 82, 134, 168 }, StatEn = { 82, 118, 152 }, StatValueEn = { 82, 125.5f, 164 };

        /// <summary>Değer sütununun sol kenarı: CAN / HAR / GÜÇ; İngilizcede (HP / MOVE / POWER) kendi hücreleri (Ek5-S49 a).</summary>
        public static float StatX(int i, bool english) => english ? N(Slip + "statXEn[" + i + "]", StatEn[i]) : N(Slip + "statX[" + i + "]", StatTr[i]);
        /// <summary>Değerin sol kenarı: Türkçede etiketininki (tasarım). İngilizcede MOVE ve POWER uzun, hücreler dar: tek haneli değer etiketin
        /// altında ortalanır, yoksa "2/2" ile "4" birleşik okunur.</summary>
        public static float StatValueX(int i, bool english) => english ? N(Slip + "statValueXEn[" + i + "]", StatValueEn[i]) : StatX(i, false);
        public static float StatValueY => N(Slip + "statValueY", 98);
        /// <summary>Değer sütununun eni: bir sonraki sütuna, sonuncuda fişin sağ kenarına dek.</summary>
        public static float StatWidthPx(int i, bool english) => (i + 1 < Stats ? StatX(i + 1, english) : SizePx.x) - StatX(i, english);

        // ---------------------------------------------------------------- yazı (em, aralık px)

        public static float NameEm => N(Node + "type.slipName.em", 23);
        public static float StatLabelEm => N(Node + "type.slipStatLabel.em", 13);
        public static float StatLabelSpacing(bool english) => english ? N(Slip + "statSpacingEn", -0.6f) : N(Node + "type.slipStatLabel.spacing", 0);
        public static float StampEm => N(Node + "type.slipStamp.em", 13);
        public static float StampMinEm => N(Node + "type.slipStamp.minEm", 9);
        public static float StampWordMaxPx => N(Slip + "stamps.bed.maxWord", 66);

        // ---------------------------------------------------------------- renkler

        public static Color Ink => BoardViewUtil.Col(Node + "colors.ink", Hex(0x2B2722));
        public static Color MuteInk => BoardViewUtil.Col(Node + "colors.mute", Hex(0x6E655A));
        /// <summary>Yaralının CAN değeri.</summary>
        public static Color HurtInk => BoardViewUtil.Col(Node + "colors.missing", Hex(0xC8572B));
        public static Color RoleInk => BoardViewUtil.Col(Node + "colors.roleInk", Color.white);
        public static Color NewInk => BoardViewUtil.Col(Node + "colors.isNewInk", Color.white);
        public static Color BedInk => BoardViewUtil.Col(Slip + "stamps.bed.ink", Hex(0x8A4A12));
        public static Color RestrictedInk => BoardViewUtil.Col(Slip + "stamps.restricted.ink", Hex(0x5B5446));
        public static Color IsolatedInk => BoardViewUtil.Col(Slip + "stamps.isolated.ink", Hex(0x2B2722));
        public static Color LostInk => BoardViewUtil.Col(Slip + "stamps.lost.ink", Hex(0xF2E9CC));
        /// <summary>Ölenin portresinin çarpanı.</summary>
        public static Color LostPortraitTint => new Color(N(Slip + "stamps.lost.portraitTint[0]", 0.601f), N(Slip + "stamps.lost.portraitTint[1]", 0.588f),
            N(Slip + "stamps.lost.portraitTint[2]", 0.566f), 1f);
    }
}
