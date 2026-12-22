using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>Fişin altındaki bir kit kâğıdının yeri (<see cref="KitPaperLayout.Stack"/>).</summary>
    public struct KitRow
    {
        /// <summary>Kâğıdın ortası, fişin ortasından aşağı (px).</summary>
        public float CentrePx;
        public float HeightPx;
        /// <summary>Kâğıdın fişin kâğıdından önde durduğu pay (mm; sıkışık dizide alttakiler arkada, eksi).</summary>
        public float FrontMm;
    }

    /// <summary>
    /// Ek 5 · Ek5-F4 (PROMPT_rev6_ek5.md §2.2–§2.5; kaynak/three/k4v8.js slip(), slipEmpty()): kişinin eşyası, fişin altında adı yazılı kâğıtlar
    /// (200 × 26 px). Ölçüler tasarım pikseli (token <c>board.k4v8.kit</c>, <c>type.kitPaper</c>; yer <c>board.layoutMm.itemColumn</c>). Kadro cebinde her
    /// zaman üç yuva vardır, her biri herhangi bir eşya (kayıt 28); üçü de tam boydur (<c>place.field.lowRows</c>), dizi cebin altında biter. Başka yerde
    /// üç kâğıt 22 px olur (Ek5-S3), kâğıtlar altına sığdığı kadar dizilir:
    /// önce ara kapanır, sonra kâğıtlar alçalır, sonra dizi fişe yaklaşır, en son üst kâğıt alttakinin yazısız üst payına biner (Ek5-S127). Saf hesap.
    /// </summary>
    public static class KitPaperLayout
    {
        public const int MaxRows = 3;

        const string Node = "board.k4v8.", Kit = Node + "kit.", Type = Node + "type.kitPaper.";

        static float N(string key, float fallback) => BoardViewUtil.Num(key, fallback);

        public static Vector2 SizePx => new Vector2(N(Node + "px.kitPaper.tek0[2]", 200), N(Node + "px.kitPaper.tek0[3]", 26));
        /// <summary>Üç kâğıtlı dizide kâğıdın boyu (Ek5-S3).</summary>
        public static float LowHeightPx => N(Kit + "lowHeight", 22);
        /// <summary>Adı iki satıra saran kâğıdın boyu (PROMPT §2.5).</summary>
        public static float WrapHeightPx => N(Kit + "wrapHeight", 44);

        // ---------------------------------------------------------------- yazı

        public static float NameEm => N(Type + "em", 15);
        public static float NameLeftPx => N(Type + "left", 12);
        /// <summary>Adın en çok eni; daha uzunu iki satıra sarar.</summary>
        public static float NameMaxPx => SizePx.x - NameLeftPx - N(Type + "right", 12);
        /// <summary>Kâğıdın bu boyuna iki satır sığar mı.</summary>
        public static bool FitsTwoLines(float heightPx) => heightPx > N(Kit + "wrapMinHeight", 31) - 0.5f;
        /// <summary>Sarmış adın satır aralığı; sıkışmış kâğıtta boyla daralır.</summary>
        public static float LinePx(float heightPx) => Mathf.Min(1f, heightPx / WrapHeightPx) * N(Type + "line", 18);
        /// <summary>İlk satırın tabanı, kâğıdın üst kenarından: 26 px'te 18, öbür boylarda kâğıdın ortasından aynı uzaklıkta.</summary>
        public static float BaselinePx(float heightPx, bool wraps) =>
            heightPx / 2 + N(Type + "baseline", 18) - SizePx.y / 2 - (wraps ? LinePx(heightPx) / 2 : 0);

        // ---------------------------------------------------------------- dizi

        /// <summary>Görevin yeri (token <c>kit.place.*</c>): uzman cepleri "field", ÜRETİM ve MUTFAK "craft", BOŞTA'nın açık eli (görev yok) "deck".</summary>
        static string Place(string job) =>
            BoardLayout.IsFieldJob(job) ? "field" : job == "craft" || job == "cook" ? "craft" : job == BoardLayout.WatchJob ? "watch"
            : BoardLayout.IsDevelopJob(job) ? "develop" : "deck";

        /// <summary>Fişin altındaki yuva sayısı: kadro cebinde hep üç (kişi en çok üç eşya taşır), başka yerde eşya kadar.</summary>
        public static int RowCount(string job, int items) => BoardLayout.IsFieldJob(job) ? MaxRows : Mathf.Min(items, MaxRows);

        /// <summary>
        /// Dizinin satırlarını yazar (<paramref name="into"/> en az <see cref="MaxRows"/>). <paramref name="wraps"/>: n. biti adı iki satıra saran satır;
        /// iki satıra yer kalmayan dizide adlar tek satıra iner ve kısalır (üstüne gelince tam ad yazar).
        /// </summary>
        public static void Stack(string job, int rows, int wraps, KitRow[] into)
        {
            rows = Mathf.Clamp(rows, 0, MaxRows);
            if (rows == 0) return;
            var size = SizePx;
            string key = Kit + "place." + Place(job) + ".";
            float slip = PersonCardLayout.SizePx.y, low = LowHeightPx, ppm = BoardLayout.PxPerMm;
            float column = BoardLayout.ItemOffsetMm(0).y * ppm + slip / 2 - size.y / 2;
            float step = (BoardLayout.ItemOffsetMm(1).y - BoardLayout.ItemOffsetMm(0).y) * ppm;
            float min = N(key + "min", slip + 2), first = N(key + "first", column), limit = N(key + "limit", 184);
            float single = size.y, gap = step - size.y, tall = WrapHeightPx;
            if (rows >= N(key + "lowRows", MaxRows))
            {
                first = Mathf.Max(min, first + N(Kit + "lowShift", -2));
                tall -= single - low;
                single = low;
                gap = N(Kit + "lowGap", 1);
                limit = N(key + "lowLimit", limit);
            }
            int tallCount = 0;
            for (int i = 0; i < rows; i++) if ((wraps & (1 << i)) != 0) tallCount++;

            float total = single * (rows - tallCount) + tall * tallCount + gap * (rows - 1);
            float over = first + total - limit;
            float overlap = 0;
            if (over > 0)
            {
                Give(ref gap, 0, rows - 1, ref over);
                Give(ref single, low, rows - tallCount, ref over);
                Give(ref tall, N(Kit + "wrapMinHeight", 31), tallCount, ref over);
                Give(ref first, min, 1, ref over);
                if (over > 0 && tallCount > 0)
                {
                    Stack(job, rows, 0, into);
                    return;
                }
                if (over > 0 && rows > 1) overlap = over / (rows - 1);
            }
            // Ara yokken komşu kâğıtların kenarları (eğimle) birbirine değer: alttaki yığın adımı kadar arkada (Ek5-V248)
            float back = rows > 1 && gap < 0.5f ? N(Node + "liftMm.stackStep", 0.15f) : 0, front = N(key + "frontMm", 0), y = first;
            for (int i = 0; i < rows; i++)
            {
                float h = (wraps & (1 << i)) != 0 ? tall : single;
                into[i] = new KitRow { CentrePx = y + h / 2 - slip / 2, HeightPx = h, FrontMm = front - back * i };
                y += h + gap - overlap;
            }
        }

        /// <summary>Fazlayı <paramref name="count"/> tane değerden, en çok <paramref name="min"/>'e dek düşer.</summary>
        static void Give(ref float value, float min, int count, ref float over)
        {
            if (count == 0 || over <= 0 || value <= min) return;
            float give = Mathf.Min(value - min, over / count);
            value -= give;
            over -= give * count;
        }

        /// <summary>Kâğıdın açısı (Unity derecesi): yuvaya bağlı, satırda ve cepte dönüşümlü (token <c>board.k4v8.tiltDeg.kit</c>, saat yönü artı).</summary>
        public static float Angle(string job, int row)
        {
            float design = row % 2 == 0 ? N(Node + "tiltDeg.kit[0]", -0.172f) : N(Node + "tiltDeg.kit[1]", 0.229f);
            return Mathf.Max(0, BoardLayout.SlotIndexOfJob(job)) % 2 == 0 ? -design : design;
        }
    }
}
