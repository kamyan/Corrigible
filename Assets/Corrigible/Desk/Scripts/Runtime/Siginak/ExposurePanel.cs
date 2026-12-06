using System;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Arka duvarda YZ ALARMI panosunun yanındaki İFŞA kutusu (KOS aşama 6; Docs/KABUL-OLAYLAR-VE-SONLAR-TASARIMI.md §7; Ek 4 · E2 2e,
    /// K29–K32): odaya eklenen tek kalıcı gösterge. Altı hücre ifşayı eşiğe kadar gösterir (sayaç tavansızdır; hücreler eşikte kırpılır,
    /// gerçek değeri üzerine gelme satırı yazar); alarm ara bedelinin başladığı hücreden sonrası kırmızı ışımalı. Her hücre iki parça (K30):
    /// yuvarlak mercek (<see cref="cells"/>; malzemesi doluluğa göre) ve önünde kare amber kapak (<see cref="caps"/>): hücre sönükken kapak
    /// görünür, yanınca kalkar. Kutunun tepesindeki KONUM lambası (kubbe, K32) eşikte yanar, "konum çözüldü" vardiyasında yanıp söner. Yeni
    /// dolan hücreler soldan sağa <c>exposure.stepS</c> arayla yanar ve her biri <see cref="Stepped"/> çıkarır (runtime ses çalamaz; köprü
    /// çalar). Değeri bağlayıcı (SiginakDesk) yazar; simülasyonu görmez. Sağ üstte sayı penceresi (<see cref="ShowCount"/>, "e/eşik"),
    /// altta koyu yuva: iki kırmızı ışıklı satır (Rev6 Aşama 3 · S72), metinleri bağlayıcı yazar (<see cref="ShowWindow"/>).
    /// <para>
    /// Ek 4 · E3 3b (Ek4-S41, geliştirici Q14): yanık hücre kutunun kendi ışımalı merceği (<c>e3_ifsa_mercek</c>; YZ ALARMI'nın ortak
    /// malzemesi değişmez). Alarm bölgesindeki (<c>highFrom</c>'dan sonraki) hücre boşken kapağının önünde kesik kırmızı kenar görünür
    /// (<see cref="alarmRims"/>; PostWorld'de ışıksız, tasarım karelerinden bilerek sapar); hücre dolunca kalkar, eşikten öncekilerde hiç
    /// yanmaz. Bayrak <see cref="alarmRimsEnabled"/> sahnede, değeri <c>exposure.cellLens.alarmRims.enabled</c>'dan (kapalıysa hiçbiri yanmaz).
    /// Kenar hücrenin gerçek doluluğunu izler: dikkat flaşının sönük anında kapak görünse de dolu hücrenin kenarı yanmaz.
    /// </para>
    /// </summary>
    public sealed class ExposurePanel : MonoBehaviour
    {
        [Tooltip("Hücrelerin mercekleri, soldan sağa (altı hücre).")]
        [SerializeField] Renderer[] cells = Array.Empty<Renderer>();
        [SerializeField] Material cellEmpty, cellEmptyHigh, cellLow, cellHigh;
        [Tooltip("Ek 4 · E2 2e (K30): hücrelerin kare amber kapakları, cells ile aynı sırada. Hücre sönükken kapak görünür, yanınca kalkar.")]
        [SerializeField] Renderer[] caps = Array.Empty<Renderer>();
        [Tooltip("Ek 4 · E3 3b (Q14): hücre başına kesik kırmızı kenar (kapağın önünde, kenarını çevreler; PostWorld), cells ile aynı sırada. " +
                 "Alarm bölgesindeki hücre boşken yanar.")]
        [SerializeField] Renderer[] alarmRims = Array.Empty<Renderer>();
        [Tooltip("Ek 4 · E3 3b: kesik kenarlar açık mı (exposure.cellLens.alarmRims.enabled; geliştirici kararı Q14: açık).")]
        [SerializeField] bool alarmRimsEnabled = true;
        [Tooltip("KONUM lambası: kutunun tepesindeki kubbe (eşikte yanar, son vardiyada yanıp söner).")]
        [SerializeField] Renderer beacon;
        [SerializeField] Material lampOn, lampOff;
        [Tooltip("Lambanın ışığı (yalnız uyarıda; şiddet exposure.glowIntensity).")]
        [SerializeField] Light glow;
        [Tooltip("Üzerine gelince açıklama (tıklanmaz); satırı bağlayıcı yazar.")]
        [SerializeField] DeskTarget target;
        [Tooltip("Rev6 Aşama 3 · S72: koyu pencerenin kırmızı ışıklı iki satırı (üst durum, alt değer); metni bağlayıcı yazar.")]
        [SerializeField] TMP_Text windowTop, windowBottom;
        [Tooltip("Ek 4 · E2 2e (K29): sağ üstteki sayı penceresi (e/eşik); metni bağlayıcı yazar, renk sahnede.")]
        [SerializeField] TMP_Text count;
        [Tooltip("Ek 4 · E2 2B düzeltmesi: başlık plakasının yazısı (DeskLocText \"İFŞA\"). Harf aralığı dile göre (ApplyLanguage).")]
        [SerializeField] TMP_Text title;

        int lit, shown, goal, highFrom = int.MaxValue, level, flashes;
        float nextStepAt = -1, flashAt = -1;
        bool beaconOn;

        /// <summary>Şu an yanan hücre sayısı (canlandırma sürerken artar).</summary>
        public int LitCount => shown;
        /// <summary>Hedef hücre sayısı (canlandırma bitince <see cref="LitCount"/>).</summary>
        public int GoalCount => goal;
        /// <summary>KONUM lambası: 0 sönük, 1 yanık (eşikte), 2 yanıp söner (konum çözüldü).</summary>
        public int BeaconLevel => level;
        /// <summary>Hücre sayısı.</summary>
        public int CellCount => cells.Length;
        /// <summary>Dikkat flaşı sürüyor (testler).</summary>
        public bool Flashing => flashAt >= 0;
        /// <summary>Hücre canlandırması sürüyor.</summary>
        public bool Animating => shown != goal;
        public DeskTarget Target => target;

        /// <summary>Yeni bir hücre yandı (sıra: 0 tabanlı hücre numarası); köprü sesi çalar.</summary>
        public event Action<int> Stepped;

        static SiginakTheme T => SiginakTheme.Active;
        static float Num(string key, float fallback) => T != null ? T.NumberOf(key, fallback) : fallback;

        /// <summary>
        /// İfşanın hücre karşılığı: eşik hücre sayısına eşitse doğrudan (eşikte kırpılır); değilse orantılı, yukarı yuvarlanır
        /// (eşikte hep bütün hücreler dolu, 0'da hiçbiri).
        /// </summary>
        public static int CellsFor(int exposure, int threshold, int cells)
        {
            if (cells <= 0 || threshold <= 0 || exposure <= 0) return 0;
            if (exposure >= threshold) return cells;
            if (threshold == cells) return exposure;
            return Math.Min(cells, (int)Math.Ceiling(exposure * (double)cells / threshold));
        }

        /// <summary>KONUM lambasının seviyesi: "konum çözüldü" uyarısı sürerken (kararla varılan eşikte iki uyarı vardiyasının ikisinde de) 2, eşikte ama uyarı kurulmamışken 1, değilse 0.</summary>
        public static int BeaconFor(int exposure, int threshold, bool pending) => pending ? 2 : threshold > 0 && exposure >= threshold ? 1 : 0;

        /// <param name="exposure">Gerçek ifşa (tavansız).</param>
        /// <param name="threshold">Eşik (<c>exposureThreshold</c>).</param>
        /// <param name="alarmAt">Ara bedelin başladığı değer (<c>exposureAlarmAt</c>); bu ve üstü kırmızı.</param>
        /// <param name="pending">"Konum çözüldü" vardiyası (<c>FallPending</c>).</param>
        /// <param name="animate">Yeni hücreler sırayla yanar; değilse anında.</param>
        /// <param name="hint">Üzerine gelince çıkan satır.</param>
        public void Show(int exposure, int threshold, int alarmAt, bool pending, bool animate, string hint)
        {
            if (target != null) target.LineOverride = hint;
            int n = cells.Length;
            goal = CellsFor(exposure, threshold, n);
            // Kırmızı başlangıcı hücre cinsinden (eşik ≠ hücre sayısıysa orantılı)
            highFrom = alarmAt <= 0 ? int.MaxValue : Math.Max(1, CellsFor(alarmAt, threshold, n));
            level = BeaconFor(exposure, threshold, pending);
            if (!animate || !Application.isPlaying || goal < shown) { shown = goal; nextStepAt = -1; }
            else if (goal > shown && nextStepAt < 0) nextStepAt = Time.unscaledTime;
            Paint();
            Light(level > 0);
        }

        /// <summary>Pencere yazısının yedek rengi (<c>exposure.window.ink</c> ile aynı; token yoksa).</summary>
        static readonly Color WindowInkFallback = new Color32(0xFF, 0x3A, 0x22, 0xFF);

        /// <summary>
        /// Pencerenin iki satırı (S72); boş satır gizlenmez, boş kalır. Renk <c>exposure.window.ink</c> (kırmızı ışıklı gösterge;
        /// fontun ışıksız malzemesi, oda ışığından bağımsız).
        /// </summary>
        public void ShowWindow(string top, string bottom)
        {
            var ink = T != null && T.TryGet("exposure.window.ink", out Color c) ? c : WindowInkFallback;
            WriteLine(windowTop, top, ink);
            WriteLine(windowBottom, bottom, ink);
        }

        static void WriteLine(TMP_Text t, string s, Color ink)
        {
            if (t == null) return;
            s = s ?? string.Empty;
            if (t.text != s) t.text = s;
            if (t.color != ink) t.color = ink;
        }

        public TMP_Text WindowTop => windowTop;
        public TMP_Text WindowBottom => windowBottom;
        public TMP_Text Count => count;
        public TMP_Text Title => title;
        /// <summary>Hücre kapağı (yoksa null).</summary>
        public Renderer Cap(int i) => i >= 0 && i < caps.Length ? caps[i] : null;
        /// <summary>Hücrenin kesik kenarı (Ek 4 · E3 3b; yoksa null).</summary>
        public Renderer AlarmRim(int i) => i >= 0 && i < alarmRims.Length ? alarmRims[i] : null;
        /// <summary>Kesik kenar sayısı.</summary>
        public int AlarmRimCount => alarmRims.Length;
        /// <summary>Kesik kenarlar açık mı (sahnedeki bayrak; testler kapatıp dener, sonra <see cref="Show"/> yeniden boyar).</summary>
        public bool AlarmRimsEnabled { get => alarmRimsEnabled; set { alarmRimsEnabled = value; Paint(); } }

        /// <summary>Sayı penceresinin metni (K29; "e/eşik"); null boştur. Renk sahnede (pencere mürekkebi kırmızı değil, krem).</summary>
        public void ShowCount(string s)
        {
            if (count == null) return;
            s = s ?? string.Empty;
            if (count.text != s) count.text = s;
        }

        void OnEnable()
        {
            DeskLoc.Instance.Changed += ApplyLanguage;
            ApplyLanguage();
        }

        void OnDisable() => DeskLoc.Instance.Changed -= ApplyLanguage;

        void ApplyLanguage()
        {
            if (Application.isPlaying) ApplyLanguage(DeskLoc.Instance.Lang == DeskLang.En);
        }

        /// <summary>
        /// Başlığın harf aralığını dile göre kurar (yazıyı DeskLocText çevirir): <c>layout3d.exposureBoard.inner.titlePlate.cs</c> (TR) ve
        /// <c>.csEn</c> (EN). Tasarımda "EXPOSURE" plakaya iki yanda ≈ 5 px payla, "İFŞA"dan sık aralıkla basılı. Oyunda açılışta ve dil
        /// değişince çalışır; testler editörde de çağırır (kayıtlı hâl Türkçedir).
        /// </summary>
        public void ApplyLanguage(bool english)
        {
            if (title == null) return;
            float cs = Num(english ? "layout3d.exposureBoard.inner.titlePlate.csEn" : "layout3d.exposureBoard.inner.titlePlate.cs", title.characterSpacing);
            if (!Mathf.Approximately(title.characterSpacing, cs)) title.characterSpacing = cs;
        }

        /// <summary>Yeni dolan hücrelere dikkat: KONUM lambası ve dolu hücreler <paramref name="times"/> kez söner-yanar (0,15 / 0,15 s).</summary>
        public void Flash(int times = 3)
        {
            flashes = Mathf.Max(1, times);
            flashAt = Time.unscaledTime;
        }

        void Paint(bool dark = false)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                bool high = i + 1 >= highFrom;
                bool on = i < shown && !dark;
                if (cells[i] != null)
                    cells[i].sharedMaterial = on ? (high ? cellHigh : cellLow) : (i == cells.Length - 1 || high ? cellEmptyHigh : cellEmpty);
                // Kapak sönük hücrenin önünde; yanınca kalkar (K30)
                var cap = Cap(i);
                if (cap != null && cap.enabled == on) cap.enabled = !on;
                // Kesik kenar (Ek 4 · E3 3b, Q14): alarm bölgesinde ve gerçekten boşken (flaşın sönük anı sayılmaz)
                var rim = AlarmRim(i);
                bool rimOn = alarmRimsEnabled && high && i >= shown;
                if (rim != null && rim.enabled != rimOn) rim.enabled = rimOn;
            }
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (nextStepAt >= 0 && now >= nextStepAt)
            {
                if (shown < goal)
                {
                    shown++;
                    Paint();
                    Stepped?.Invoke(shown - 1);
                }
                nextStepAt = shown < goal ? now + Num("exposure.stepS", 0.12f) : -1;
            }
            if (flashAt >= 0)
            {
                float flashS = Num("exposure.flashS", 0.15f);
                float e = now - flashAt;
                if (e < flashes * flashS * 2)
                {
                    bool on = e % (flashS * 2) < flashS;
                    Paint(!on);
                    Light(on && level > 0);
                    return;
                }
                flashAt = -1;
                Paint();
                Light(level > 0);
            }
            if (level == 2)
            {
                float blink = Num("exposure.blinkS", 0.5f);
                Light(Mathf.Repeat(now, blink * 2) < blink);
            }
        }

        void Light(bool on)
        {
            if (beacon != null && (beaconOn != on || beacon.sharedMaterial != (on ? lampOn : lampOff)))
                beacon.sharedMaterial = on ? lampOn : lampOff;
            beaconOn = on;
            if (glow != null)
            {
                glow.enabled = on;
                glow.intensity = Num("exposure.glowIntensity", 1.8f);
            }
        }
    }
}
