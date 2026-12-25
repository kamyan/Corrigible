using System;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Açılış (K7 notu › açılış akışı): siyah ekran, jeneratör marşı (0,8 s), tavan ampulü üç kırpışmayla yanar (0,6 s);
    /// ışık gelince sayaçlar ve teleks (“001/00 KYGA-07 HAT AÇIK”), ardından emir belgesi düşer. Siyah, HUD canvas'ının en
    /// altındaki tam ekran görüntüdür (ATLA plakası ve teleks şeridi üstünde kalır). Adımları bağlayıcıya <see cref="Cue"/>
    /// olarak bildirir; <see cref="Skip"/> (Boşluk) kalanları “atlandı” diye bildirir ve ışığı son hâline koyar. Menüden kayıttan
    /// devamda kısa dönüş oynar (siyah → ampul, jeneratörsüz); menüye dönüşte <see cref="FadeOut"/> odayı karartır.
    /// Menüden gelen kısa dönüşte (<c>deskAt</c> &gt; 0; M3) siyahın hemen üstünde radyal örtü de durur (Ek 4 · E2 8a, K5, K6):
    /// oda K1'e varana dek tam, sonra <c>motion.entrance.m3.radialFadeS</c> içinde söner (<see cref="radialShade"/>).
    /// <para>
    /// Masa lambası (<see cref="deskLamp"/>, Ek 4 · E3 3a; sahnede <c>SiginakRoom/Desk lamp light</c>): açılış ve menüye dönüş karartması
    /// lambanın ışığını yalnız kendi sürdükleri sürece yazar. Taban şiddet (<c>deskIntensity</c>) <see cref="Play"/> ve <see cref="FadeOut"/>
    /// başında ışığın o anki değerinden alınır (o anda poz tarifinin yazdığı değer; K4'ten menüye dönüşte 3,5, K1'de 5,03): eskiden
    /// <c>Awake</c>'te sahneden alınırdı, karartma başka pozdan başlayınca ilk karede sahne değerine sıçrardı. Açılış bitince (ya da
    /// <see cref="Stop"/>) son değer yazılır ve lamba bırakılır; sonra lambaya yalnız <see cref="PoseLighting"/> ve <see cref="ShiftSequence"/>
    /// yazar (üçü zaman içinde çakışmaz: açılışta kamera kilitli, vardiya dizisi açılıştan sonra).
    /// </para>
    /// </summary>
    public sealed class OpeningSequence : MonoBehaviour
    {
        public enum Cue { Lights, Document, End }

        [SerializeField] Image black;
        [SerializeField] BulbFlicker bulb;
        [Tooltip("Masa lambasının ışığı (Ek 4 · E3 3a: SiginakRoom/Desk lamp light). Yeni harekâtta ampulden motion.opening.deskLampDelayS " +
                 "sonra, menüden dönüşte (M3) ampulden önce 0,1 s'de yanar; menüye dönüşte odayla söner.")]
        [SerializeField] Light deskLamp;
        [Tooltip("M3 radyal örtüsü (Ek 4 · E2 8a): SiginakHud'da siyahın hemen üstünde, teleks şeridinin ve ATLA plakasının altında; renk " +
                 "sahnede (siyah), doku çalışma anında motion.entrance.m3.radial'dan üretilir; tıklamayı tutmaz.")]
        [SerializeField] Image radialShade;
        // Lambanın taban şiddeti: sürüş (açılış ya da karartma) başında ışığın o anki değeri; deskHeld iken lambayı bu bileşen yazar
        float deskIntensity;
        bool deskHeld;

        Action<Cue, bool> handler;
        float startedAt;
        int next;
        bool playing;

        public bool Playing => playing;
        /// <summary>Masa lambasını şu an bu bileşen mi sürüyor (açılış ya da menüye dönüş karartması; testler).</summary>
        public bool DrivesDeskLamp => deskHeld;

        public void Configure(Image blackout, BulbFlicker bulbFlicker, Image radial = null, Light lamp = null)
        {
            black = blackout; bulb = bulbFlicker; radialShade = radial;
            if (lamp != null) deskLamp = lamp;
        }

        /// <summary>Lambayı sürmeye başlar: tabanı ışığın o anki değerinden alır (zaten sürüyorsa eski taban kalır).</summary>
        void HoldDeskLamp()
        {
            if (deskLamp == null || deskHeld) return;
            deskIntensity = deskLamp.intensity;
            deskHeld = true;
        }

        static SiginakTheme T => SiginakTheme.Active;
        bool brief;
        // Kısa dönüş (menüden kayıttan devam): jeneratör yok, ampul motion.opening.returnS'de düz çizgiyle yanar, belge yok
        float GeneratorS => T.Number("motion.opening.generatorS", 0.8f);
        float LightsAt => brief ? deskAt + T.NumberOf("motion.opening.returnS", 0.6f) : T.Number("motion.generatorBackS", 1.4f);
        // Rev6 M3: kayıttan devamda masa lambası önce yanar (menüde damgadan deskLampAtS sonra), ampul ondan returnS sonra
        float deskAt;
        float DocumentAt => brief ? LightsAt : T.Number("motion.opening.documentAtS", 1.5f);
        float EndAt => brief ? LightsAt + 0.05f : DocumentAt + T.Number("motion.briefDropS", 0.35f) + T.Number("motion.briefLiftS", 0.25f);

        float At(int i) => i == 0 ? LightsAt : i == 1 ? DocumentAt : EndAt;

        /// <summary>
        /// Oturma (menüden girişte donma düzeltmesi, 23 Aralık 2026): sahne yeni yüklenince ilk kareler uzun sürer (etkinleşme, kayıttan devamın
        /// yeniden oynatması, ilk çizim; editörde 0,2–0,8 sn). Saat o karenin başında başlarsa siyah takılarak açılır, kısa dönüşün rampası tek karede
        /// atlanır. <c>settle</c> ile saat kareler düzene girince başlar; o ana dek ışık sönük, siyah ve radyal örtü tam. En az
        /// <see cref="SettleMinFrames"/> kare ve son <see cref="SettleSmoothFrames"/> kare <see cref="SettleFrameS"/>'den kısa; en çok
        /// <see cref="SettleMaxS"/>. Kareler ve süre Play'in karesinden sonra sayılır: o karenin süresi (unscaledDeltaTime) bir önceki
        /// karenindir (menünün yükleme karesi).
        /// </summary>
        public const int SettleMinFrames = 6, SettleSmoothFrames = 4;
        public const float SettleFrameS = 1f / 30, SettleMaxS = 1.5f;

        public static bool SettleDone(int frames, int smoothFrames, float held) =>
            held >= SettleMaxS || frames >= SettleMinFrames && smoothFrames >= SettleSmoothFrames;

        bool settling;
        int settleFrames, settleSmooth, settlePlayFrame;
        float settleFrom;
        Action started;

        /// <summary>Açılış oturmayı bekliyor: saat başlamadı (<see cref="SettleDone"/>).</summary>
        public bool Settling => settling;

        /// <param name="shortReturn">Kayıttan devam: siyahtan ampul kısa sürede yanar; Document adımı yine bildirilir.</param>
        /// <param name="deskLampAt">Kısa dönüşte masa lambasının yanma anı (s, saatin başından); ampul ondan
        /// <c>motion.opening.returnS</c> sonra yanar. 0: lamba ampulle birlikte (menüsüz açılış). &gt; 0 (menüden): radyal örtü de oynar.</param>
        /// <param name="settle">Sahne yeni yüklendi: saat kareler oturunca başlar (<see cref="Settling"/>).</param>
        /// <param name="onStarted">Saat başlayınca bir kez (oturma yoksa hemen; oturma sürerken açılış durur ya da atlanırsa o anda).</param>
        public void Play(Action<Cue, bool> onCue, bool shortReturn = false, float deskLampAt = 0, bool settle = false, Action onStarted = null)
        {
            deskAt = shortReturn ? Mathf.Max(0, deskLampAt) : 0;
            if (playing) Finish(true);
            // Menüye dönüş karartması yarıda kesildiyse lamba onun tabanıyla kalır (deskHeld); yoksa taban ışığın şimdiki değeri
            fading = false;
            HoldDeskLamp();
            brief = shortReturn;
            handler = onCue;
            startedAt = Time.unscaledTime;
            next = 0;
            playing = true;
            settling = settle;
            settleFrames = settleSmooth = 0;
            settlePlayFrame = Time.frameCount;
            settleFrom = Time.unscaledTime;
            started = onStarted;
            if (black != null) black.gameObject.SetActive(true);
            if (brief && deskAt > 0) ShowRadial(); else HideRadial();
            Lights(0);
            if (!settling) StartClock();
        }

        /// <summary>Saat şimdi başlar; bekleyen başlangıç bildirimi bir kez çağrılır.</summary>
        void StartClock()
        {
            settling = false;
            startedAt = Time.unscaledTime;
            var s = started;
            started = null;
            s?.Invoke();
        }

        public void Skip()
        {
            if (playing) Finish(true);
        }

        /// <summary>Bildirmeden durur (yeni oyun / kayıttan devam), ışık gelir; radyal örtü kalkar.</summary>
        public void Stop()
        {
            if (settling) StartClock();
            playing = false;
            handler = null;
            HideRadial();
            Lights(float.MaxValue);
            ReleaseDeskLamp();
        }

        /// <summary>Lambayı bırakır (son değeri yazıldıktan sonra); karartma sürüyorsa bırakmaz.</summary>
        void ReleaseDeskLamp()
        {
            if (!fading) deskHeld = false;
        }

        bool fading;
        float fadeFrom, fadeSeconds;
        Action fadeDone;

        /// <summary>
        /// Oda kararır (menüye dönüş): siyah örtü <paramref name="seconds"/> saniyede kapanır, ampul söner, sonra
        /// <paramref name="done"/>.
        /// </summary>
        public void FadeOut(float seconds, Action done)
        {
            if (playing) Stop();
            HideRadial();
            // Taban lambanın şu anki değeri (Ek 4 · E3 3a): K4'ten dönüşte tarifin 3,5'i, ilk karede sahnenin 5,03'üne sıçramaz
            HoldDeskLamp();
            fading = true;
            fadeFrom = Time.unscaledTime;
            fadeSeconds = Mathf.Max(0.01f, seconds);
            fadeDone = done;
        }

        void Update()
        {
            if (fading)
            {
                float k = Mathf.Clamp01((Time.unscaledTime - fadeFrom) / fadeSeconds);
                SetLevel(1 - k, 1 - k);
                if (k >= 1) { fading = false; var d = fadeDone; fadeDone = null; d?.Invoke(); }
                return;
            }
            if (!playing)
            {
                // Radyal örtünün sönüşü açılıştan bağımsız: EndAt'ten sonra da sürer (Briefing.Busy uzamaz)
                StepRadial(true);
                return;
            }
            if (settling)
            {
                // Play'in karesi sayılmaz: süresi önceki karenin
                if (Time.frameCount != settlePlayFrame)
                {
                    float dt = Time.unscaledDeltaTime;
                    settleFrames++;
                    settleSmooth = dt <= SettleFrameS ? settleSmooth + 1 : 0;
                }
                if (!SettleDone(settleFrames, settleSmooth, Time.unscaledTime - settleFrom))
                {
                    Lights(0);
                    return;
                }
                StartClock();
            }
            float t = Time.unscaledTime - startedAt;
            Lights(t);
            // Bitiş ipucu Update'ten çıkar: örtü ondan önce bu karenin hâline geçer
            StepRadial(t >= LightsAt);
            while (playing && next < 3 && t >= At(next))
            {
                var cue = (Cue)next++;
                if (cue == Cue.End) { Finish(false); return; }
                handler?.Invoke(cue, false);
            }
        }

        void OnDisable()
        {
            if (playing) Stop();
            HideRadial();
        }

        void OnDestroy()
        {
            if (radialSprite != null) Destroy(radialSprite);
            if (radialTex != null) Destroy(radialTex);
        }

        void Finish(bool skipped)
        {
            if (settling) StartClock();
            while (next < 2) handler?.Invoke((Cue)next++, skipped);
            next = 3;
            playing = false;
            // Atlanınca ışık son hâline geçer, örtü de (yok); kendiliğinden bitişte sönüş K1 anından sürer
            if (skipped) HideRadial();
            else if (radialOn && radialFrom < 0) radialFrom = Time.unscaledTime;
            Lights(float.MaxValue);
            ReleaseDeskLamp();
            var h = handler;
            handler = null;
            h?.Invoke(Cue.End, skipped);
        }

        /// <summary>
        /// 0 → jeneratör (karanlık) → ampul üç kırpışmayla yanar; siyah örtü ışığın tersi. Kısa dönüşte (menüden kayıttan devam;
        /// Ek 4 E1 adım 7, K37: "oda 0,6 sn'de K1 tarifine çıkar") ampul masa lambasıyla başlayıp returnS'de kırpışmasız, düz çizgiyle yanar.
        /// </summary>
        void Lights(float t)
        {
            float level;
            if (brief) level = Mathf.Clamp01((t - deskAt) / Mathf.Max(0.01f, LightsAt - deskAt));
            else if (t < GeneratorS) level = 0;
            else
            {
                float p = (t - GeneratorS) / Mathf.Max(0.01f, LightsAt - GeneratorS);
                level = p >= 1 ? 1 : Mathf.Lerp(0.55f, 1, p) * ((int)(p * 6) % 2 == 1 ? 0.15f : 1);
            }
            float desk = brief ? (deskAt > 0 ? Mathf.Clamp01((t - deskAt) / .1f) : level) : Mathf.Clamp01((t - LightsAt - T.NumberOf("motion.opening.deskLampDelayS", .15f)) / .1f);
            SetLevel(level, desk, brief && deskAt > 0);
        }

        void SetLevel(float level, float desk = 1, bool deskShows = false)
        {
            if (bulb != null) bulb.Scale = level;
            // Lamba yalnız açılış ya da karartma sürerken bu bileşenin (Ek 4 · E3 3a); sonra poz tarifinin ve vardiya dizisinin
            if (deskLamp && deskHeld) deskLamp.intensity = deskIntensity * desk;
            // Teleks şeridi oda ışığıyla kararır (Rev6 Aşama 3); modal karartmalar şeride değmez
            TelexStrip.RoomLight = Mathf.Max(level, deskShows ? desk : 0);
            if (black == null) return;
            var c = black.color;
            // Masa lambası ampulden önce yanarsa (M3) oda onun ışığında görünür: örtü ikisinin büyüğüyle açılır
            c.a = 1 - (deskShows ? Mathf.Max(level, desk) : level);
            black.color = c;
            bool show = c.a > 0.001f;
            if (black.gameObject.activeSelf != show) black.gameObject.SetActive(show);
        }

        // ---------- M3 radyal örtüsü (Ek 4 · E2 8a; K5, K6; S-E2-11) ----------
        //
        // Tasarımın M3 panosunun 4. paneli (m3.js:29, "1,8 s") K1 × (1 − α(r)): ekran uzayında radyal siyah. Işıkla üretilemez (üst orta
        // doğrusal × 0,65 isterken sol kenar × 0,18 istiyor), bu yüzden siyah örtünün radyal sürümü. Zaman çizelgesi kendinin, ampul
        // seviyesine bağlı değil: oynamaya başladığı andan (siyahın ve menü örtüsünün altında; siyah kalkınca görünür) odanın K1 tarifine
        // vardığı ilk kareye (deskAt + returnS; damgadan 1,8 s) dek tam, sonra radialFadeS içinde düz çizgiyle 0. Sönüşün başı o karenin
        // zamanı: DeskGame'in ilk karesi (yeniden oynatma) uzun sürüp rampa tek karede atlanınca da örtü oyuncuya önce tam görünür.
        // Açılış bitince (EndAt) sönüş sürer; Briefing.Busy uzamaz, örtü ışın almaz (raycastTarget kapalı).

        /// <summary>Doku ölçüsü ve <c>r0Px</c> / <c>r1Px</c>'in birimi: tokenların ekran pikseli (meta.units: 1920 × 1080, sol üst).</summary>
        const float RefW = 1920, RefH = 1080;
        const string RadialKey = "motion.entrance.m3.radial";

        Texture2D radialTex;
        Sprite radialSprite;
        bool radialOn;
        float radialFrom = -1;

        float RadialFadeS => T.NumberOf("motion.entrance.m3.radialFadeS", 0.6f);

        void ShowRadial()
        {
            if (radialShade == null) { radialOn = false; return; }
            if (radialSprite == null)
            {
                radialTex = BuildRadialTexture(T);
                if (radialTex == null) { radialOn = false; return; }
                radialSprite = Sprite.Create(radialTex, new Rect(0, 0, radialTex.width, radialTex.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
                radialSprite.name = radialTex.name;
                radialShade.sprite = radialSprite;
            }
            radialOn = true;
            radialFrom = -1;
            SetRadial(1);
        }

        void HideRadial()
        {
            radialOn = false;
            radialFrom = -1;
            if (radialShade != null && radialShade.gameObject.activeSelf) radialShade.gameObject.SetActive(false);
        }

        /// <param name="atK1">Oda bu karede K1 tarifinde (ampul 1): sönüş henüz başlamadıysa bu karenin zamanından başlar.</param>
        void StepRadial(bool atK1)
        {
            if (!radialOn) return;
            if (radialFrom < 0)
            {
                if (!atK1) { SetRadial(1); return; }
                radialFrom = Time.unscaledTime;
            }
            float k = (Time.unscaledTime - radialFrom) / Mathf.Max(0.01f, RadialFadeS);
            if (k >= 1) { HideRadial(); return; }
            SetRadial(1 - Mathf.Max(0, k));
        }

        void SetRadial(float level)
        {
            var c = radialShade.color;
            c.a = level;
            radialShade.color = c;
            bool show = level > 0.001f;
            if (radialShade.gameObject.activeSelf != show) radialShade.gameObject.SetActive(show);
        }

        /// <summary>
        /// <c>motion.entrance.m3.radial</c>'ın α(r)'sı (tasarımın tuvalindeki alfa, sRGB'de K1 × (1 − α)): s = (r − r0Px) / (r1Px − r0Px)
        /// [0, 1]'e kırpılır, duraklar arasında doğrusal; ilk duraktan önce ilkinin, sonuncudan sonra sonuncunun değeri. Durak yoksa NaN.
        /// </summary>
        public static float RadialAlphaAt(SiginakTheme theme, float rPx)
        {
            var (r0, r1, ss, aa) = RadialProfile(theme);
            return ss.Length == 0 ? float.NaN : RadialAlpha(Mathf.Clamp01((rPx - r0) / Mathf.Max(1e-3f, r1 - r0)), ss, aa);
        }

        static (float r0, float r1, float[] s, float[] a) RadialProfile(SiginakTheme theme)
        {
            int n = 0;
            while (theme.TryNumber(RadialKey + ".stops[" + n + "][0]", out _)) n++;
            var ss = new float[n];
            var aa = new float[n];
            for (int i = 0; i < n; i++)
            {
                ss[i] = theme.NumberOf(RadialKey + ".stops[" + i + "][0]", 0);
                aa[i] = theme.NumberOf(RadialKey + ".stops[" + i + "][1]", 0);
            }
            return (theme.NumberOf(RadialKey + ".r0Px", 134), theme.NumberOf(RadialKey + ".r1Px", 1306), ss, aa);
        }

        static float RadialAlpha(float s, float[] ss, float[] aa)
        {
            if (s <= ss[0]) return aa[0];
            for (int i = 1; i < ss.Length; i++)
                if (s <= ss[i]) return Mathf.Lerp(aa[i - 1], aa[i], (s - ss[i - 1]) / Mathf.Max(1e-6f, ss[i] - ss[i - 1]));
            return aa[aa.Length - 1];
        }

        /// <summary>
        /// Radyal örtünün dokusu (texPx, varsayılan 512 × 288; ekranın tamamına gerilir): texel merkezinin 1920 × 1080'deki uzaklığından α(r),
        /// alfa kanalına doğrusal karışımın karşılığı a = 1 − (1 − α)^linearK (Unity'nin arayüzü doğrusal uzayda karışır, tasarımın tuvali
        /// gamada çarpar). Saf 2,2 üssünde linearK 2,2 olurdu; sRGB'nin karanlık ucunda etkin üs küçülür, token M3-4'ün bant oranlarına
        /// uydurulmuş değeri tutar (Ek 4 · E2 8a). RGB beyaz (rengi Image verir). Token yoksa null.
        /// </summary>
        public static Texture2D BuildRadialTexture(SiginakTheme theme, bool keepReadable = false)
        {
            if (theme == null) return null;
            var (r0, r1, ss, aa) = RadialProfile(theme);
            if (ss.Length == 0) return null;
            int w = Mathf.Max(2, Mathf.RoundToInt(theme.NumberOf(RadialKey + ".texPx[0]", 512)));
            int h = Mathf.Max(2, Mathf.RoundToInt(theme.NumberOf(RadialKey + ".texPx[1]", 288)));
            float cx = theme.NumberOf(RadialKey + ".center[0]", .6f) * RefW, cy = theme.NumberOf(RadialKey + ".center[1]", .5f) * RefH;
            float k = theme.NumberOf(RadialKey + ".linearK", 2.2f);
            var px = new Color32[w * h];
            for (int j = 0; j < h; j++)
            {
                // Dokunun 0. satırı ekranın altı; tokenların y'si üstten
                float y = RefH - (j + .5f) / h * RefH;
                for (int i = 0; i < w; i++)
                {
                    float x = (i + .5f) / w * RefW;
                    float r = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    float alpha = Mathf.Clamp01(RadialAlpha(Mathf.Clamp01((r - r0) / Mathf.Max(1e-3f, r1 - r0)), ss, aa));
                    float a = 1 - Mathf.Pow(1 - alpha, k);
                    px[j * w + i] = new Color32(255, 255, 255, (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255), 0, 255));
                }
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, true)
            {
                name = "M3 radyal örtü", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
            };
            tex.SetPixels32(px);
            tex.Apply(false, !keepReadable);
            return tex;
        }
    }
}
