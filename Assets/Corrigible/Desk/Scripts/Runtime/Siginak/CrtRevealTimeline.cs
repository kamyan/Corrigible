using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskına geçişin zaman çizelgesi (fragman V4, 45,0–51,0 sn). Anlar saniye; 0, HAT AÇILIYOR katmanının işinin bittiği an.
    /// Rapor 0 → 3,17 · tarama 3,17 → 5,19 · büyüme 4,88 → 5,96 · renk 5,54 → 5,96 · HUD 5,96 → 6,26.
    /// Ölçüler 1920 × 1080 biriminde px, y aşağı doğru. Durum tutmaz: aynı an her zaman aynı kareyi verir.
    /// Bu anlar "çizelge saati"dir. Telsiz raporu satır sayısına göre uzar (her satırdan sonra <see cref="LinePause"/>, 23 Aralık 2026;
    /// 24 Aralık 2026'dan beri rapor sayfalı: robotlar, istasyonlar, görevin hedefi; sayfa değişince <see cref="PageGap"/>):
    /// geçişin gerçek saatini <see cref="CrtRevealSchedule"/> çevirir; raporun satırları, belirteçler ve sürekli oynayanlar (yuvarlanan bant,
    /// karıncalanma, ses dalgası) gerçek saatle çalışır.
    /// </summary>
    public static class CrtRevealTimeline
    {
        /// <summary>Raporun bittiği (parazitli kesme), tahtanın büyümeye başladığı, tahtanın yerine oturduğu, HUD'un açıldığı an.</summary>
        public const float ReportEnd = 3.167f, GrowStart = 4.875f, End = 5.958f, HudEnd = 6.258f;

        /// <summary>Atlanınca zaman <see cref="GrowStart"/>'a sıçrar ve bu hızla akar (1,08 sn yerine 0,36 sn).</summary>
        public const float SkipSpeed = 3f;

        /// <summary>İlk telsiz satırının başladığı an, yazma hızı (harf/sn) ve son harften sonra sesin sürdüğü süre.</summary>
        public const float FirstLine = 0.417f, CharsPerSecond = 28f, VoiceTail = 0.22f;

        /// <summary>
        /// Satır yazılıp bittikten sonra bir sonraki satıra (son satırdan sonra kesmeye; sayfanın son satırından sonra sayfanın silinmesine)
        /// dek bekleme (geliştirici: 23 Aralık 2026 akşamı 1,5 sn, 24 Aralık'ta 1 sn, 25 Aralık'ta 0,5 sn; fragmanda satırlar 0,8 sn arayla başlıyordu).
        /// </summary>
        public const float LinePause = 0.5f;

        /// <summary>
        /// Sayfa değişince (robot satırları silinip istasyon satırları, sonra onlar silinip hedefin satırı gelir; açılış satırı üstte kalır)
        /// silinen satırlar son <see cref="ClearFade"/>'de söner, yeni sayfanın ilk satırı <see cref="PageGap"/> sonra başlar.
        /// </summary>
        public const float PageGap = 0.25f, ClearFade = 0.12f;

        /// <summary>
        /// Rapor uzayınca çizelge bu anda bekler: ızgara, duvarlar, kapı ve eksenler çizilmiş, kesmeye hazırlık başlamamış. Bekleme bitince
        /// kesmeden önceki son 0,77 sn ve sonrası fragmandaki sürelerle oynar. Ekip, makineler, niyetleri, istasyonlar ve görevin hedefi
        /// (kasa, sunucu) gerçek saatle, satırları yazılınca belirir.
        /// </summary>
        public const float Hold = 2.4f;

        /// <summary>Satırın ilk makinesi satır yazılıp bittikten bu kadar sonra belirir; ardındakiler bu arayla (bir satırdakiler en geç
        /// <see cref="TokenSpan"/>'de). Son makine de sonraki satırdan önce belirir (<see cref="LinePause"/> 0,5 sn'ye indi, 25 Aralık 2026).</summary>
        public const float TokenLag = 0.12f, TokenStep = 0.1f, TokenSpan = 0.2f;

        /// <summary>Makinenin niyet çizgisi makine belirdikten <see cref="AimLag"/> sonra <see cref="AimTime"/>'da hedefine uzar.</summary>
        public const float AimLag = 0.25f, AimTime = 0.5f;

        public static float Smooth(float from, float to, float t)
        {
            float x = Mathf.Clamp01((t - from) / (to - from));
            return x * x * (3 - 2 * x);
        }

        // ---------- tahtanın yeri ----------

        /// <summary>0: ortada, tam boy · 1: sağda, 0,744 ölçekte. Perde inene kadar (0,26) eski ızgaranın üstünde bekler.</summary>
        public static float Slide(float t) => Smooth(0.12f, 0.8f, t) * (1 - Smooth(GrowStart, End, t));
        public static float Scale(float t) => 1 - 0.256f * Slide(t);
        public static Vector2 Center(float t) => new Vector2(960 + 322 * Slide(t), 540 + 8 * Slide(t));

        /// <summary>Baskın kamerasındaki pikselin geçişteki yeri. Gölgelendirici tersini kullanır (<c>_CrtBoard</c>).</summary>
        public static Vector2 Place(Vector2 raidPixel, float t) => Center(t) + (raidPixel - new Vector2(960, 540)) * Scale(t);

        /// <summary>HAT AÇILIYOR'un eski kameralı ızgarasından canlı kameranın ızgarasına geçiş (0 eski, 1 canlı).</summary>
        public static float GridSettle(float t) => Smooth(0.12f, 0.8f, t);

        // ---------- yazılar ----------

        /// <summary>Üst ve alt künyenin saydamlığı.</summary>
        public static float FrameText(float t) => 1 - Smooth(4.833f, 5.542f, t);

        /// <summary>Sol sütunun saydamlığı; kesmenin çevresinde bir anlığına kararır.</summary>
        public static float Column(float t)
        {
            float cut = (t - 3.208f) / 0.067f;
            return Smooth(0.28f, 0.56f, t) * (1 - Smooth(4.958f, 5.417f, t)) * (1 - 0.78f * Mathf.Exp(-cut * cut));
        }

        /// <summary><paramref name="start"/>'ta başlayan satırın görünen harf sayısı (<c>maxVisibleCharacters</c>); gerçek saat.</summary>
        public static int Typed(float start, int length, float t) => Mathf.Clamp(Mathf.FloorToInt((t - start) * CharsPerSecond + 1e-3f) + 1, 0, t < start ? 0 : length);

        /// <summary>Satırın yazılıp bittiği an, ilk harften sonra: son harfin göründüğü an.</summary>
        public static float Typing(int length) => Mathf.Max(0, length - 1) / CharsPerSecond;

        /// <summary>Satır okunurken sesin düzeyi 0–1 (dalga ve alıcı işareti bununla çalışır); gerçek saat.</summary>
        public static float Voice(float start, int length, float t)
        {
            float from = start - 0.06f, to = start + Mathf.Max(0, length) / CharsPerSecond + VoiceTail;
            return Smooth(from, from + 0.05f, t) * (1 - Smooth(to - 0.07f, to, t));
        }

        /// <summary>23 kutunun dolusu.</summary>
        public static int Boxes(float t) => t < ReportEnd ? 0 : Mathf.Clamp(Mathf.FloorToInt(Smooth(3.125f, 4.958f, t) * 23) + 1, 0, 23);

        // ---------- gölgelendirici ----------

        /// <summary>Tarama kenarının yeri (px). Kesmeden önce tarama yok.</summary>
        public static float ScanY(float t) => t < ReportEnd ? -1000 : -15 + 540 * (t - ReportEnd);

        /// <summary>Camın bombesi düzleşir (0 bombeli, 1 düz).</summary>
        public static float Flat(float t) => Smooth(5, End, t);

        /// <summary>Baskın karesindeki parazitin (<see cref="RaidCrtStatic"/>) görünürlüğü: renk gelmeden hemen önce açılır.</summary>
        public static float StaticIn(float t) => Mathf.Clamp01((t - 5.3f) / 0.15f);

        /// <summary>Gerçek rengin gelişi, yukarıdan aşağı. 1,16'da bütün ekran renkli.</summary>
        public static float Colour(float t) => Mathf.Clamp01((t - 5.475f) / (End - 5.475f)) * 1.16f;

        /// <summary>Renk gelirken tek, hafif parlama (0–1 sRGB'ye eklenir).</summary>
        public static float Flash(float t)
        {
            float x = (t - 5.75f) / 0.0625f;
            return t >= End ? 0 : 0.055f * Mathf.Exp(-x * x);
        }

        /// <summary>Yuvarlanan bandın yeri (px) ve tarama çizgilerinin evresi.</summary>
        public static float RollY(float t) => Mathf.Repeat(t * 319 + 60, 1340) - 120;
        public static float LinePhase(float t) => t * 4.8f;

        /// <summary>Satırların kaydığı parazit anları: açılış ve kesme. Büyüme ve renk temiz geçer.</summary>
        public static bool Glitch(float t) => t > 0.03f && t < 0.12f || t > 0.16f && t < 0.2f || t >= ReportEnd && t < 3.25f;

        /// <summary>Katman eski HAT AÇILIYOR katmanının üstüne iner (gölgelendiricide satıra göre 0,46 fark).</summary>
        public static float Veil(float t) => (t - 0.083f) * 5.52f;
    }
}
