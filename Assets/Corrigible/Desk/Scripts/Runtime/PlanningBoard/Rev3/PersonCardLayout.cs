using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Rev6 3.23 · kişi kartı 84 × 128 mm (<c>kareler/bilesen/C-kisi.png</c>) yüz geometrisi ve renkleri. Bütün ölçüler yüz mm'si: sol üstten,
    /// y aşağı. Değerler temadan (<see cref="SiginakTheme"/>) okunur; buradaki sayılar yalnız tema anahtarı yokken kullanılan token
    /// değerleridir (<c>cards.person.*</c>, <c>cards.sizesMm.person</c>, <c>colors.stamp.*</c>). Kullananlar: tek seferlik kurulum script'i
    /// (prefab'a yazar), kart tabanı dokusu (<c>Rev3BoardTextureBaker.PersonBase</c>), <see cref="PersonCardFace"/> ve <see cref="CardStateOverlay"/>
    /// (renkler) ve testler. Saf hesap: sahneye dokunmaz.
    /// </summary>
    public static class PersonCardLayout
    {
        static float N(string key, float fallback) => BoardViewUtil.Num(key, fallback);
        static Vector2 V(string key, float x, float y) => new Vector2(N(key + "[0]", x), N(key + "[1]", y));
        static Color Hex(int rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);

        static float[] Arr(bool en, string field, float[] fallback)
        {
            var a = new float[fallback.Length];
            string key = "cards.person.statCellsMm." + (en ? "en" : "tr") + "." + field + "[";
            for (int i = 0; i < a.Length; i++) a[i] = N(key + i + "]", fallback[i]);
            return a;
        }

        // ---------------------------------------------------------------- kart ve portre

        /// <summary>Kartın boyu (k4-pano'nun <see cref="BoardLayout.PersonSizeMm"/>'i; token <c>cards.sizesMm.person</c>).</summary>
        public static Vector2 SizeMm => BoardLayout.PersonSizeMm;

        /// <summary>Ustalık satırı ve satırdaki pip sayısı (token <c>cards.person.masteryRows</c>; test eşitler).</summary>
        public const int Rows = 5, PipsPerRow = 3;

        /// <summary>Portrenin fotoğraf kâğıdı (dış kenar): (4; 38) 34 × 44.</summary>
        public static Rect PhotoMm => new Rect(N("cards.person.portraitAtMm[0]", 4), N("cards.person.portraitAtMm[1]", 38),
            N("cards.person.portraitMm[0]", 34), N("cards.person.portraitMm[1]", 44));

        /// <summary>Fotoğraf kâğıdının beyaz payı.</summary>
        public static float PhotoBorderMm => N("cards.person.photoBorderMm", 1.4f);

        /// <summary>Portre resmi: fotoğraf kâğıdının içi (31,2 × 41,2 @ 5,4; 39,4).</summary>
        public static Rect PortraitMm
        {
            get
            {
                var r = PhotoMm;
                float b = PhotoBorderMm;
                return new Rect(r.x + b, r.y + b, r.width - 2 * b, r.height - 2 * b);
            }
        }

        /// <summary>
        /// Kütüphane kırpmasının (228 × 250, <see cref="PortraitLibrary.CropScale"/>) içinde dar portre için yatay UV aralığı [u0, u1]:
        /// portre dörtgeninin ağı yalnız bu dilimi gösterir, yüz ezilmez.
        /// </summary>
        public static Vector2 PortraitU
        {
            get
            {
                var r = PortraitMm;
                float crop = PortraitLibrary.CropScale.x * 300f / (PortraitLibrary.CropScale.y * 340f);   // 0,912
                float f = Mathf.Clamp01(r.width / r.height / crop);                                       // 0,8303
                return new Vector2((1 - f) / 2, (1 + f) / 2);                                               // (0,0849; 0,9151)
            }
        }

        // ---------------------------------------------------------------- ustalık

        public static float PipMm => N("cards.person.masteryPipMm", 6.2f);
        public static float RowMm => N("cards.person.masteryRowMm", 10f);
        public static float MasteryTopMm => N("cards.person.masteryTopMm", 38f);
        public static float LetterXmm => N("cards.person.masteryLetterXmm", 44f);
        /// <summary>j. kare pipin merkezi x (58,2 / 66,6 / 75,0).</summary>
        public static float PipXmm(int j) => N("cards.person.masteryPipXmm[" + j + "]", 58.2f + 8.4f * j);
        /// <summary>i. satırın merkezi y (43 … 83).</summary>
        public static float RowCentreMm(int i) => MasteryTopMm + RowMm * (i + 0.5f);
        /// <summary>i. harfin taban çizgisi (CP 700 9,5 mm büyük harfin ortası satır merkezinde: + 2,8).</summary>
        public static float LetterBaselineMm(int i) => RowCentreMm(i) + 2.8f;

        // ---------------------------------------------------------------- değerler

        public static float StatLabelBaselineMm => N("cards.person.statsRowYmm", 97f);
        public static float StatValueBaselineMm => N("cards.person.statValueYmm", 110f);
        public static float[] StatCentres(bool en) => Arr(en, "centres", en ? new[] { 13.5f, 37f, 65.5f } : new[] { 18f, 46.5f, 70.5f });
        public static float[] StatWidths(bool en) => Arr(en, "widths", en ? new[] { 21f, 26f, 31f } : new[] { 30f, 27f, 21f });
        public static float[] Dividers(bool en) => Arr(en, "dividers", en ? new[] { 24f, 50f } : new[] { 33f, 60f });
        public static Vector2 DividerSizeMm => V("cards.person.statCellsMm.dividerSizeMm", 0.3f, 23f);
        public static float DividerTopMm => N("cards.person.statCellsMm.dividerTopMm", 89f);

        // ---------------------------------------------------------------- şerit

        /// <summary>Görev şeridinin bandı: (3; 114) 78 × 11.</summary>
        public static Rect StripBandMm
        {
            get
            {
                float inset = N("cards.person.stripInsetMm", 3f);
                return new Rect(inset, N("cards.person.stripYmm", 114f), SizeMm.x - 2 * inset, N("cards.person.stripMm", 11f));
            }
        }

        /// <summary>Şerit yazısının tasarım puntosu (LF 600).</summary>
        public static float StripEmMm => N("cards.person.stripEmMm", 9.4f);
        /// <summary>
        /// Banda sığmayan şeridin inebileceği en küçük oran: en uzun gerçek şeritler ("Isolated · awaiting decision" ≈ 119 mm,
        /// "Sonraki vardiya görev yok" ≈ 114 mm) bandın içinde kalsın (krem yazı bandın dışında kâğıtta kaybolur).
        /// </summary>
        public static float StripMinScale => N("cards.person.stripMinScale", 0.62f);
        /// <summary>Şerit yazısının taban çizgisi: bandın ortası + 3,5 (LF 600 büyük harf 0,72 em) = 123,0.</summary>
        public static float StripBaselineMm => StripBandMm.center.y + 3.5f;
        /// <summary>Şerit yazısının en geniş hâli: bant − 3 mm = 75.</summary>
        public static float StripMaxMm => StripBandMm.width - 3f;

        // ---------------------------------------------------------------- durum katmanları

        public static Vector2 BedBandAtMm => V("cards.person.bedBand.atMm", 28.5f, 58.5f);
        public static Vector2 BedBandSizeMm => V("cards.person.bedBand.sizeMm", 62f, 13f);
        public static float BedBandDeg => N("cards.person.bedBand.deg", 26f);
        public static float BedBandEmMm => N("cards.person.bedBand.emMm", 10f);
        public static Vector2 RestrictAtMm => V("cards.person.restrictStamp.atMm", 41.6f, 61f);
        public static Vector2 RestrictSizeMm => V("cards.person.restrictStamp.sizeMm", 60f, 15f);
        public static float RestrictDeg => N("cards.person.restrictStamp.deg", 6f);
        public static float RestrictEmMm => N("cards.person.restrictStamp.emMm", 10f);
        public static float RestrictWordMaxMm => N("cards.person.restrictStamp.maxWordMm", 52f);
        public static Vector2 NewTagAtMm => V("cards.person.newTag.atMm", 3.4f, 70.4f);
        public static Vector2 NewTagSizeMm => V("cards.person.newTag.sizeMm", 34.6f, 11.2f);
        public static float NewTagEmMm => N("cards.person.newTag.emMm", 8.6f);

        // ---------------------------------------------------------------- renkler (SiginakTheme, yoksa token değeri)

        /// <summary>Şerit bandının rengi: görev, yaralı, yatış, gözetim. Ink, Mute ve Red görev rengine düşer (S22).</summary>
        public static Color Band(StripTone tone)
        {
            switch (tone)
            {
                case StripTone.Hurt: return BoardViewUtil.Col("cards.person.stripColors.hurt", Hex(0x854005));
                case StripTone.Bed: return BoardViewUtil.Col("cards.person.stripColors.bed", Hex(0x5A3D08));
                case StripTone.Blue: return BoardViewUtil.Col("cards.person.stripColors.watch", Hex(0x2C4C8E));
                default: return BoardViewUtil.Col("cards.person.stripColors.task", Hex(0x2A2620));
            }
        }

        /// <summary>Bandın üstündeki yazı (her tonda krem).</summary>
        public static Color StripInk => BoardViewUtil.Col("cards.person.stripInk", Hex(0xF3EBD6));
        /// <summary>Yaralının CAN değeri (eski kırmızının yerine amber; yaralı bandıyla aynı ton).</summary>
        public static Color HurtInk => Band(StripTone.Hurt);
        /// <summary>YATIŞ bandının çerçevesi ve sözcüğü (amber uyarı).</summary>
        public static Color BedInk => BoardViewUtil.Col("stamp.injured", Hex(0x8A4A12));
        public static Color BedFill => BoardViewUtil.Col("cards.person.bedBand.fill", Hex(0xF2E8CC));
        /// <summary>KISITLI: gri kesik damga.</summary>
        public static Color RestrictedInk => BoardViewUtil.Col("stamp.closed", Hex(0x675F50));
        /// <summary>TECRİT: çift çizgili mürekkep damga.</summary>
        public static Color IsolatedInk => BoardViewUtil.Col("stamp.isolated", Hex(0x2B2722));
        public static Color NewFill => BoardViewUtil.Col("cards.person.newTag.fill", Hex(0x1A4789));
        public static Color NewInk => BoardViewUtil.Col("cards.person.newTag.ink", Hex(0xF3EBD6));
    }
}
