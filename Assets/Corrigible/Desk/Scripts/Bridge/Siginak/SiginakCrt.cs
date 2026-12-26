using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Game;
using Corrigible.Game.Audio;
using Corrigible.Game.Raid;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// CRT'nin oyun bağlantısı (Docs/UI_Siginak Aşama 7): masadaki ekranı (<see cref="CrtScreen"/>) durumla günceller ve
    /// <see cref="RaidLauncher"/>'ın geçiş kancası olarak tam ekran CRT dizisini (<see cref="CrtTransition"/>) oynatır.
    /// Sunum anahtarı yeni görünümde kancayı başlatıcıya yazar; eski görünümde kanca yoktur. Kanca çağrıları başlatıcının
    /// coroutine'inde koşar (bu nesne baskın sırasında gizli oda kökünde olsa da). Önündeki telsiz kayıt defterini de yazar
    /// (son dört kayıt, <see cref="RadioLogBuilder"/>). Baskın sahnesi HAT AÇILIYOR sürerken yüklenir; açılınca giriş geçişini
    /// (<see cref="SiginakCrtReveal"/>, Docs/UI_Rev6/SonSalter_BaskinGecisi) bu sınıf sürer: tahtayı bekler, veriyi kurar, zamanı, atlamayı, sesleri ve
    /// HUD'un belirişini yönetir.
    /// </summary>
    public sealed class SiginakCrt : MonoBehaviour, IRaidTransition
    {
        [SerializeField] GameController game;
        [SerializeField] CrtScreen screen;
        [SerializeField] CrtTransition overlay;
        [Tooltip("Baskına giriş geçişinin katmanı (oda kökünün dışında; baskın sırasında da görünür). Boşsa sahne eskisi gibi açılır.")]
        [SerializeField] SiginakCrtReveal reveal;
        [SerializeField] RadioLogBook logBook;
        [Tooltip("Baskına geçişte kamerayı CRT'ye götüren ve dönüşte geri getiren rig (geri çekil → dön → yaklaş).")]
        [SerializeField] SiginakCameraRig rig;
        [SerializeField] CrtInstruments instruments;
        [SerializeField] DeskTarget radioTarget, logTarget;
        [Tooltip("Alt ortadaki telsiz kutusu (RadioCaption.prefab, SiginakHud'da; SonSalter_TelsizKonusmalari §7): baskından dönüşün satırı.")]
        [SerializeField] RadioCaptionView caption;
        /// <summary>Dönüşün satırı kamera geri çekilmeye başladıktan bu kadar sonra (sn, dönüş gecikmesinin üstüne; paketin değeri).</summary>
        const float ReturnLineS = 0.45f;

        [Tooltip("YZ ALARMI örtülüyken ekran alarm satırını yazmaz.")]
        [SerializeField] SiginakGauges gauges;

        CrtState shown = (CrtState)(-1);
        // Dönüş başladıysa (sahne geçiş sürerken kapandı) giriş geçişi eski katmana dokunmaz: HAT KAPANDI onun üstünde oynuyor
        bool returning;
        Simulation Sim => game != null ? game.Sim : null;

        public void Configure(GameController controller, CrtScreen crtScreen, CrtTransition transition)
        {
            game = controller; screen = crtScreen; overlay = transition;
        }

        public void ConfigureReveal(SiginakCrtReveal layer) => reveal = layer;
        public SiginakCrtReveal RevealLayer => reveal;

        void OnEnable()
        {
            if (game != null) { game.Changed += Refresh; game.GameLoaded += Refresh; game.NewGameStarted += Refresh; }
            DeskLoc.Instance.Changed += Refresh;
            if (caption != null) caption.Spoken += CaptionSpoken;
            if (gauges != null) gauges.Changed += Refresh;
            Refresh();
        }

        public RadioCaptionView Caption => caption;
        public void ConfigureCaption(RadioCaptionView view) => caption = view;

        // Ekibin dönüş cevabı (cevapsız dönüşte ses yok). Hat açılırken ve kapanırkenki telsiz sesleri Cues'ta, bu onlara katılmaz
        static void CaptionSpoken(RadioLine line) { if (line.Voice == RadioVoice.Team && !line.Silent) Sfx.Play(Cue.TeamRadio, 0.5f); }

        void OnDisable()
        {
            if (game != null) { game.Changed -= Refresh; game.GameLoaded -= Refresh; game.NewGameStarted -= Refresh; }
            DeskLoc.Instance.Changed -= Refresh;
            if (caption != null) caption.Spoken -= CaptionSpoken;
            if (gauges != null) gauges.Changed -= Refresh;
        }

        // Durum yükleme anında da değişir (sahne açıldı / kapandı): her kare yalnız durumu karşılaştır
        void Update()
        {
            if (CrtViewBuilder.State(Sim, RaidLauncher.IsRaidLoaded) != shown) Refresh();
        }

        void Refresh()
        {
            var sim = Sim;
            if (sim == null) return;
            var d = CrtViewBuilder.Screen(sim, RaidLauncher.IsRaidLoaded, gauges != null && gauges.Held(Gauge.Alarm));
            shown = d.State;
            screen.Bind(d);
            if (logBook != null) logBook.Show(RadioLogBuilder.Entries(sim, RaidLauncher.IsRaidLoaded));
            if (instruments) instruments.Bind(d);
            if (radioTarget) radioTarget.LineOverride = d.Title;
            if (logTarget) logTarget.LineOverride = logBook != null ? logBook.LastLine : null;
        }

        // ---------- IRaidTransition (K5b) ----------

        public float ApproachSeconds => rig != null ? rig.DiveSeconds : SiginakTheme.Active.NumberOf("motion.crtTurnS", 0.5f);
        public void BeginApproach() { returning = false; overlay.BeginApproach(ApproachSeconds); if (instruments) instruments.BeginApproach(); }

        // Kamera önce geri çekilir, CRT'ye döner, ekrana yaklaşır; boşluk ya da tık dalışı ve diziyi birlikte atlar
        public IEnumerator Approach(Transform target, float fieldOfView)
        {
            if (rig == null) return null;
            rig.BeginDive(target, fieldOfView);
            return rig.RunDive(overlay.PollSkip);
        }

        // Dönüşte kamera tüp kapanırken monitörde bekler, sonra aynı yoldan geri çıkar; boşluk ya da tık yolu atlar
        public IEnumerator Depart(Transform from, float fieldOfView)
        {
            // Baskının dönüş satırı (RaidDataSource.CheckRoomEnd yazdı): kamera masaya geri çekilirken gelir, atlanırsa hemen
            var line = RadioHandoff.Line;
            RadioHandoff.Line = null;
            if (rig == null) { Say(line); yield break; }
            if (instruments) instruments.Power(false);
            float delay = SiginakTheme.Active.NumberOf("motion.crtReturnDelayS", 0.3f), waited = 0;
            rig.BeginReturn(from, fieldOfView, delay);
            bool Skip()
            {
                waited += Time.unscaledDeltaTime;
                if (line != null && waited >= delay + ReturnLineS) { Say(line); line = null; }
                return CrtTransition.SkipPressed();
            }
            yield return rig.RunDive(Skip);
            Say(line);
            if (instruments) instruments.Power(true);
        }
        void Say(RadioLine line) { if (line != null && caption != null) caption.Say(line); }

        // Hat açılırken telsiz frekansı arar (sahne bu sırada yüklenir); dönüşte hat kapanır
        public IEnumerator Run(AsyncOperation load) { Sfx.Play(Cue.RadioTune); if (instruments) instruments.CompleteApproach(); return overlay.Run(CrtViewBuilder.Transition(Sim), load); }
        public IEnumerator Return() { returning = true; reveal?.End(); Sfx.Play(Cue.RadioReport, 0.6f); return overlay.Return(CrtViewBuilder.Transition(Sim)); }

        // ---------- baskına giriş geçişi (SonSalter_BaskinGecisi) ----------

        /// <summary>Eski katmanın gizlendiği an (yeni katman onu 0,27 sn'de örter).</summary>
        const float OldLayerHideS = 0.35f, HandoffFadeS = 0.12f, SkipFadeS = 0.1f, BoardWaitS = 2f;

        /// <summary>
        /// Isınma (baskına geçişte donma düzeltmesi, 23 Aralık 2026): sahne etkinleştikten sonra geçiş, durgun HAT ekrandayken en az
        /// <see cref="WarmMinS"/> bekler; baskın kamerası dokuya iki kare çizmiş ve son <see cref="SmoothFrames"/> kare <see cref="SmoothFrameS"/>'den
        /// kısa sürmüş olmalı. Sahnenin Start'ı, boru hattının yenilenmesi, HUD'un, dokunun ve geçiş malzemesinin ilk çizimi böylece duran ekrana
        /// düşer. En çok <see cref="WarmMaxS"/>; atlanınca en az süre beklenmez.
        /// </summary>
        public const float WarmMinS = 0.6f, WarmMaxS = 2.15f, SmoothFrameS = 1f / 30;
        public const int SmoothFrames = 4, HudWarmFrames = 3;

        /// <summary>
        /// Devir beklemesi (donma düzeltmesi): kamera ekrana döndükten ~7 kare sonra ana iş parçacığı GPU'yu ~100 ms bekler (editörde, Metal;
        /// her koşuda aynı karede). Donmuş katman kameranın karesiyle aynı ve opak olduğundan o kare görünmez: katman en az
        /// <see cref="HandoffMinFrames"/> kare kalır, son <see cref="HandoffSmoothFrames"/> kare kısa sürünce ya da en çok
        /// <see cref="HandoffHoldMaxS"/> sonra söner, HUD belirir.
        /// </summary>
        public const float HandoffHoldMaxS = 0.35f;
        public const int HandoffSmoothFrames = 2, HandoffMinFrames = 12;

        public static bool HandoffDone(int frames, int smoothFrames, float held) =>
            held >= HandoffHoldMaxS || frames >= HandoffMinFrames && smoothFrames >= HandoffSmoothFrames;

        /// <summary>HUD'un ısınmadaki saydamlığı: çizilir ama 1'in altında tık almaz; durgun HAT onu örter.</summary>
        const float HudWarmAlpha = 0.99f;

        /// <summary>Isınma bitti mi: <paramref name="held"/> sahne açıldığından beri geçen gerçek süre, <paramref name="smoothFrames"/> art arda kısa kare.</summary>
        public static bool WarmDone(int raidFrames, int smoothFrames, float held, bool skipped) =>
            held >= WarmMaxS || raidFrames >= 2 && smoothFrames >= SmoothFrames && (skipped || held >= WarmMinS);

        /// <summary>Kesmeye hazırlıktan sonraki sesler (çizelge anı, ses, düzey).</summary>
        static readonly (float At, Cue Cue, float Volume)[] LaterCues =
        {
            (2.89f, Cue.SelectorClunk, 0.6f), (2.97f, Cue.SlipPrint, 0.35f), (3.95f, Cue.PawnPlace, 0.35f), (4.47f, Cue.BoardMagnet, 0.45f),
            (4.95f, Cue.RaidSpawn, 0.3f), (5.57f, Cue.PinDrop, 0.35f),
        };

        /// <summary>
        /// Geçişin sesleri (gerçek an, ses, düzey), ana göre sıralı. Her satırın başında önce Click, sonra telsiz: ilk satır ekibin sesi, son satır
        /// gönderme, aradakiler rapor (üç satırda fragmandaki sıra). Sayfa silinirken kısık bir Click. Sonrakiler çizelge anından
        /// (<see cref="CrtRevealSchedule.Real"/>).
        /// </summary>
        public static List<(float At, Cue Cue, float Volume)> Cues(CrtRevealSchedule at)
        {
            var list = new List<(float At, Cue Cue, float Volume)>();
            for (int i = 0; i < at.Count; i++)
            {
                var voice = i == 0 ? Cue.TeamRadio : i == at.Count - 1 ? Cue.RadioSend : Cue.RadioReport;
                list.Add((at.LineStart(i) - 0.1f, Cue.Click, 0.3f));
                list.Add((at.LineStart(i) - 0.06f, voice, 0.6f));
            }
            foreach (float clear in at.Clears) list.Add((clear - CrtRevealTimeline.ClearFade, Cue.Click, 0.2f));
            foreach (var c in LaterCues) list.Add((at.Real(c.At), c.Cue, c.Volume));
            return list.OrderBy(c => c.At).ToList();
        }

        static bool RaidSceneOpen => SceneManager.GetSceneByName(RaidLauncher.SceneName).isLoaded;

        /// <summary>
        /// Sahne açıldı (ya da baskın yüklenmeden iptal edildi): tahta 2 sn içinde gelirse giriş geçişi oynar; gelmezse eski katman 0,2 sn'de söner.
        /// Geçiş sırasında baskın kapanırsa hemen biter, dokular bırakılır.
        /// </summary>
        public IEnumerator Reveal()
        {
            // Dalışta ya da HAT AÇILIYOR'da atlandıysa geçiş de atlanmış başlar
            bool skippedEntry = overlay.PollSkip();
            LiveRaidDataSource source = null;
            float waited = 0;
            while (true)
            {
                source = LiveRaidDataSource.Open;
                if (reveal == null || Sim?.S.Raid == null || !RaidSceneOpen) { FadeOldLayer(); yield break; }
                if (source != null && source.State != null && source.Board != null && source.CameraFraming != null && source.CameraFraming.Camera != null) break;
                if (waited >= BoardWaitS) { FadeOldLayer(); yield break; }
                yield return null;
                waited += Time.unscaledDeltaTime;
            }

            var cam = source.CameraFraming.Camera;
            // Isınma: HAT durgunken baskın kamerası önce ekrana çizer, HUD bir kez çizilir (ilk çizimlerin bedeli devirde değil burada)
            float held = 0;
            for (int i = 0; i < HudWarmFrames; i++)
            {
                if (Aborted(source)) { Abort(); yield break; }
                if (overlay.PollSkip()) skippedEntry = true;
                RaidIntro.SetHud(overlay.Covers ? HudWarmAlpha : 0);
                yield return null;
                held += Time.unscaledDeltaTime;
            }
            RaidIntro.SetHud(0);
            var data = CrtRevealBuilder.Build(Sim, source.State, source.Board, cam);
            reveal.Begin(data, cam);
            // Satırların zamanı: rapor satır sayısına göre uzar, sonrası aynı sürelerle (çizelgenin anları bu geçişin gerçek anına çevrilir)
            var at = data.Schedule;
            var cues = Cues(at);
            // Baskın kamerası dokuya iki kare çizene ve kareler düzene girene dek eski katman (durgun) ekranda kalır
            for (int smooth = 0; ;)
            {
                if (Aborted(source)) { Abort(); yield break; }
                if (overlay.PollSkip()) skippedEntry = true;
                if (WarmDone(reveal.RaidFrames, smooth, held, skippedEntry)) break;
                yield return null;
                float dt = Time.unscaledDeltaTime;
                held += dt;
                smooth = dt <= SmoothFrameS ? smooth + 1 : 0;
            }

            float t = 0, speed = 1, real = 0, last = 0;
            // Katmanın belirmesi: atlanmış HAT'tan gelince 0'dan, perde eski katmanı örtmeden atlanınca o anki örtüden 0,1 sn'de 1'e
            float fadeAt = skippedEntry ? 0 : -1, fadeFrom = 0;
            int glitch = 0, cue = 0;
            bool skipped = skippedEntry, oldHidden = false;
            if (skippedEntry) { t = at.GrowStart; speed = CrtRevealTimeline.SkipSpeed; glitch = 2; }
            while (t < at.End)
            {
                if (Aborted(source)) { Abort(); yield break; }
                if (!skipped && CrtTransition.SkipPressed())
                {
                    // Rapor ya da taramada atlanınca tahta 0,36 sn'de yerine oturur; büyümede yalnız hızlanır
                    skipped = true;
                    speed = CrtRevealTimeline.SkipSpeed;
                    if (t < at.GrowStart)
                    {
                        // Perde satıra göre iner (gölgelendiricide satır başına 0,46): ortadaki satırın örtüsü
                        float cover = Mathf.Clamp01(CrtRevealTimeline.Veil(at.Canon(t)) + 0.23f);
                        if (cover < 1) { fadeAt = real; fadeFrom = cover; }
                        t = at.GrowStart;
                        glitch = 2;
                    }
                }
                reveal.Show(t, glitch > 0, fadeAt < 0 ? 1 : Mathf.Lerp(fadeFrom, 1, Mathf.Clamp01((real - fadeAt) / SkipFadeS)));
                last = t;
                if (glitch > 0) glitch--;
                cue = PlayCues(cues, cue, t, skipped);
                RaidIntro.SetHud(0);
                if (!oldHidden && real >= OldLayerHideS) { oldHidden = true; if (!returning) overlay.Hide(); }
                yield return null;
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                real += dt;
                t += dt * speed;
            }

            // Ekrandaki kare kameranınkiyle aynı: kamera ekrana döner, katman son dokusunu dondurup söner; HUD belirir
            reveal.Show(at.End, false, 1);
            PlayCues(cues, cue, at.End, skipped);
            reveal.Handoff();
            if (!oldHidden && !returning) overlay.Hide();
            // Kareler düzene girene dek donmuş katman opak kalır (zaman ilerlemez); HUD altında bir kez çizilir
            float hold = 0;
            for (int smooth = 0, frames = 0; ;)
            {
                if (Aborted(source)) { Abort(); yield break; }
                reveal.Fade(1, at.End);
                // Arka plandaki parazit donmuş karenin anında bekler: katman sönerken bant yerinden atlamaz
                RaidCrtStatic.Follow(last, 1);
                RaidIntro.SetHud(HudWarmAlpha);
                yield return null;
                float dt = Time.unscaledDeltaTime;
                hold += dt;
                frames++;
                smooth = dt <= SmoothFrameS ? smooth + 1 : 0;
                if (HandoffDone(frames, smooth, hold)) break;
            }
            float fade = 0;
            while (fade < HandoffFadeS || t < at.HudEnd)
            {
                if (Aborted(source)) { Abort(); yield break; }
                reveal.Fade(1 - fade / HandoffFadeS, t);
                RaidIntro.SetHud(CrtRevealTimeline.Smooth(at.End, at.HudEnd, t));
                yield return null;
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                fade += dt;
                t += dt * speed;
            }
            RaidIntro.SetHud(1);
            reveal.End();
        }

        /// <summary>Zamanı gelen sesler; atlandıysa yalnız PinDrop (geçen anlar sessizce atlanır).</summary>
        static int PlayCues(List<(float At, Cue Cue, float Volume)> cues, int next, float t, bool skipped)
        {
            while (next < cues.Count && cues[next].At <= t)
            {
                var c = cues[next++];
                if (!skipped || c.Cue == Cue.PinDrop) Sfx.Play(c.Cue, c.Volume);
            }
            return next;
        }

        bool Aborted(LiveRaidDataSource source) => returning || Sim?.S.Raid == null || !RaidSceneOpen || source == null || LiveRaidDataSource.Open != source;

        void Abort()
        {
            reveal.End();
            if (!returning) overlay.Hide();
        }

        void FadeOldLayer()
        {
            reveal?.End();
            if (!returning) overlay.SceneLoaded();
        }
    }
}
