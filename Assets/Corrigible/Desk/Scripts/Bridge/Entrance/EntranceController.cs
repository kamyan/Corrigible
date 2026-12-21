using System;
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using Corrigible.Core;
using Corrigible.Game;
using Corrigible.Game.Audio;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Menü sahnesi (Giris; Rev6 Aşama 2 · M0–M3): Sığınak 07'nin kapısız sahanlığı. Tek beton duvarda soldan sağa kart rafı
    /// (V.014), puantaj saati, boş kart rafı (V.001), AYARLAR dolabı ve ÇIKIŞ ana şalter kutusu; altlarında dört emaye levha
    /// (DEVAM, YENİ HAREKÂT, AYARLAR, ÇIKIŞ). Oyun karanlıktan açılır, iki kafesli lamba yanar. Kayıt özeti arka planda çıkar
    /// (kaydı bir kez oynatır) ve rafın kartına yazılır; kayıt yoksa DEVAM rafının kepengi iner.
    /// <para>
    /// Karta ya da saate tık kayıttan devam, boş deste yeni harekâttır (kayıt varsa iki tık: ilk tıkta İPTAL EDİLİR fişi sarkar).
    /// Giriş dizisi (M3; Ek 4 E1 adım 7, tokens › motion.entrance.m3): kart saate basılır, zil çalar; kart M2'de basıldıysa kamera
    /// damgada M0'a döner (K36), M0'da basıldıysa kıpırdamaz; lambalar önce sağ, sonra sol söner (camları ışıktan yavaş), ardından uzak
    /// dolgu (ortam ışığı ve yansıma onlarla birlikte söner, başlık lekesi yandıkça bir tabanın altına inmez); başlık lekesi önce
    /// titleHalfLevel'e çıkar, en son söner; ekran #050505'e kararır, ortasında "SON ŞALTER" hayaleti belirir (K37); DeskGame (yüklemesi
    /// tıkla başladı) niyetle (<see cref="GameLaunch"/>) ve damga anıyla açılır, örtü ve hayalet geçişte kalır (<see cref="EntranceVeil"/>),
    /// K1 masa lambası damgadan deskLampAtS sonra yanınca kalkar (Ek 4 · E1 8d).
    /// </para>
    /// <para>
    /// ÇIKIŞ iki adımdır (MS): ilk tıkta sarı kilit dili kalkar ve kamera kutuya yaklaşır; ikinci tıkta kol iner, lambalar
    /// söner, oyun kapanır. Başka yere sol tık, sağ tık ya da Esc dili indirir. Esc ve sağ tık bir seviye geri: dolap → kıskaç
    /// → kilit dili → yakın poz → M0; oyundan çıkarmaz. Ayarlar dolabı odadakiyle aynıdır.
    /// </para>
    /// </summary>
    public sealed class EntranceController : MonoBehaviour
    {
        enum Phase
        {
            Intro,
            Idle,
            Entering,
            Leaving
        }

        enum Where
        {
            Overview,
            Clock,
            Switch,
            Cabinet
        }

        [SerializeField] EntranceCamera cam;

        [Tooltip("M0 sahanlık, M2 puantaj, MS ÇIKIŞ ve M1 ayarlar pozları (çapa, dikey FOV, lens kaydırması; tokens › cameras.M*).")]
        [SerializeField] MenuPose overview, clockPose, switchPose, cabinetPose;

        [SerializeField] EntranceInstruments instruments;
        [SerializeField] SettingsCabinet cabinet;
        [Tooltip("Dolap seslerinin pan noktası: dolabın görünen merkezi (Ek 4: dolap kökü Menu wall'un orijininde durur). Boşsa dolap kökü.")]
        [SerializeField] Transform cabinetSoundAt;
        [SerializeField] BridgeSettings settings;
        [SerializeField] TimeClock clock;
        [SerializeField] ShiftSwitch mainSwitch;

        [Header("Levhalar")]
        [SerializeField] DeskTarget plateContinue;
        [SerializeField] DeskTarget plateNew, plateSettings, plateExit;

        [Header("Işık (sahne şiddeti taban alınır)")]
        [Tooltip("Sağ kafesli lamba (spot + yakın dolgu).")]
        [SerializeField] Light[] rightLamp = Array.Empty<Light>();
        [SerializeField] Light[] leftLamp = Array.Empty<Light>();
        [Tooltip("Başlık lekesi: M3'te önce yarıya iner (titleHalfLevel), en son söner.")]
        [SerializeField] Light[] titleLights = Array.Empty<Light>();
        [Tooltip("Uzak dolgu: M3'te sol lambadan sonra söner (fillAtS); ortam ışığı sağ, sol ve dolgunun en yükseğiyle söner.")]
        [SerializeField] Light[] fillLights = Array.Empty<Light>();
        [Tooltip("Dolap açıkken (M1) gölgesi kapanan ışıklar: gölge bütçesi en çok 4 (Ek 4 · K23). Kabin lambası beşinci gölgeli ışık olur; " +
                 "kapak kapanmaya başlayınca gölgeleri geri gelir.")]
        [SerializeField] Light[] shadowOffInCabinet = Array.Empty<Light>();

        [Tooltip("Tam ekran siyah örtü (Overlay; rengi motion.entrance.m3.fadeHex).")] [SerializeField]
        Image fade;

        [Tooltip("Örtünün çocuğu \"SON ŞALTER\" hayaleti: M3'te kararmayla birlikte 0 → ghostAlpha (K37).")] [SerializeField]
        TMP_Text ghostTitle;

        Phase phase = Phase.Intro;
        Where where = Where.Overview;
        float[] rightBase, leftBase, titleBase, fillBase;
        // Ortam ışığı ve yansıma (RenderSettings) lambalarla söner; taban ilk yazmadan önce alınır, sahne kapanınca geri yazılır
        SphericalHarmonicsL2 ambientBase;
        float reflBase;
        bool ambientStored;
        LightShadows[] cabinetShadowBase;
        Task<SavedSummary?> summary;
        bool summaryShown;
        SavedSummary? saved;
        AsyncOperation loading;
        float stampedAt = -1;

        public bool Ready => phase == Phase.Idle;
        public bool Entering => phase == Phase.Entering;

        static SiginakTheme T => SiginakTheme.Active;
        static float N(string key, float fallback) => T != null ? T.NumberOf(key, fallback) : fallback;

        static readonly string ExitTitle = Loc.N("ÇIKIŞ"),
            ExitIdle = Loc.N("ana şalteri indir"),
            ExitArmed = Loc.N("kol serbest: aşağı çek"),
            ExitCancel = Loc.N("vazgeç: başka yere bas");

        void Awake()
        {
            GameLaunch.Pending = GameLaunch.Mode.None;
            GameLaunch.StampedAt = null;
            GameLaunch.Guided = true;
            rightBase = rightLamp.Select(l => l != null ? l.intensity : 0).ToArray();
            leftBase = leftLamp.Select(l => l != null ? l.intensity : 0).ToArray();
            titleBase = titleLights.Select(l => l != null ? l.intensity : 0).ToArray();
            fillBase = fillLights.Select(l => l != null ? l.intensity : 0).ToArray();
            cabinetShadowBase = shadowOffInCabinet.Select(l => l != null ? l.shadows : LightShadows.None).ToArray();
            StoreAmbient();
            if (fade != null && T != null && T.TryGet("motion.entrance.m3.fadeHex", out var fc)) fade.color = new Color(fc.r, fc.g, fc.b, fade.color.a);
            SetGhost(0);
            SetLamps(0);
            SetFade(1);
        }

        void OnDestroy() => RestoreAmbient();

        void OnEnable()
        {
            // Kayıt özeti gelmeden hiçbir şey tıklanmaz: boş deste kayıt varken onaysız yeni harekât başlatmasın
            DeskTarget.Blocked = () => phase != Phase.Idle || !summaryShown || cabinet.IsOpen;
            cabinet.OpenRequested += OpenCabinet;
            cabinet.Closing += CabinetClosing;
            cabinet.Sound += CabinetSound;
            clock.ClockClicked += Continue;
            clock.ContinueChosen += Continue;
            clock.NewChosen += NewCampaign;
            clock.ChoiceOpened += ChoiceOpened;
            clock.ArmChanged += Armed;
            clock.Stamped += Stamped;
            mainSwitch.Armed += SwitchArmed;
            mainSwitch.Cancelled += SwitchCancelled;
            mainSwitch.Thrown += PowerDown;
            if (plateContinue) plateContinue.Clicked += ShowClock;
            if (plateNew) plateNew.Clicked += ShowClock;
            if (plateSettings) plateSettings.Clicked += OpenCabinet;
            if (plateExit) plateExit.Clicked += PressSwitch;
            DeskLoc.Instance.Changed += Relabel;
        }

        void OnDisable()
        {
            RestoreAmbient();
            Cursor.visible = true;
            if (DeskTarget.Blocked != null) DeskTarget.Blocked = null;
            cabinet.OpenRequested -= OpenCabinet;
            cabinet.Closing -= CabinetClosing;
            cabinet.Sound -= CabinetSound;
            clock.ClockClicked -= Continue;
            clock.ContinueChosen -= Continue;
            clock.NewChosen -= NewCampaign;
            clock.ChoiceOpened -= ChoiceOpened;
            clock.ArmChanged -= Armed;
            clock.Stamped -= Stamped;
            mainSwitch.Armed -= SwitchArmed;
            mainSwitch.Cancelled -= SwitchCancelled;
            mainSwitch.Thrown -= PowerDown;
            if (plateContinue) plateContinue.Clicked -= ShowClock;
            if (plateNew) plateNew.Clicked -= ShowClock;
            if (plateSettings) plateSettings.Clicked -= OpenCabinet;
            if (plateExit) plateExit.Clicked -= PressSwitch;
            DeskLoc.Instance.Changed -= Relabel;
        }

        void Start()
        {
            cabinet.Init(settings);
            cam.Go(overview, 0);
            clock.HideCard(false);   // kepenk özet gelince (kayıt yoksa) iner
            if (plateContinue) plateContinue.Interactable = false;
            ExitLabel();
            // Kayıt özeti: Core saf C#, kayıt arka iş parçacığında bir kez oynatılır; kart özet hazır olunca belirir
            var record = SaveStore.Load();
            summary = record == null ? Task.FromResult<SavedSummary?>(null) : Task.Run(() => BriefingBuilder.Summarize(record));
            StartCoroutine(Intro());
        }

        IEnumerator Intro()
        {
            float s = N("motion.entrance.introS", 0.6f);
            for (float t = 0; t < s; t += Time.unscaledDeltaTime)
            {
                float k = t / s;
                SetFade(1 - k);
                // Akkor lamba: iki kısa kırpışmayla yanar
                SetLamps(k < 0.3f ? 0 : k < 0.4f ? 0.6f : k < 0.5f ? 0.1f : k);
                yield return null;
            }

            SetFade(0);
            SetLamps(1);
            phase = Phase.Idle;
        }

        void Update()
        {
            if (!summaryShown && summary != null && summary.IsCompleted)
            {
                summaryShown = true;
                var s = summary.Status == TaskStatus.RanToCompletion ? summary.Result : null;
                // Delikler biten vardiyalar (kartın vardiyası sıradaki); girişten sonra (Entering/Leaving) kart değişmez
                saved = s;
                if (phase == Phase.Intro || phase == Phase.Idle)
                {
                    if (s is SavedSummary v) clock.ShowCard(v.Shift - 1, v.Free, v.Regions);
                    else clock.HideCard();
                    if (plateContinue) plateContinue.Interactable = s != null;
                }
            }

            if (phase != Phase.Idle) return;
            var mouse = Mouse.current;
            // Başka yere sol tık: kalkık dil iner, kurulu kıskaç kapanır
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !cabinet.IsOpen)
            {
                if (mainSwitch.Current == ShiftSwitch.State.CoverOpen && !Hovered(mainSwitch.Target) && !Hovered(plateExit)) mainSwitch.Cancel();
                if ((clock.Armed || clock.Choosing) && !clock.PointerOnClock) clock.Disarm();
            }

            var kb = Keyboard.current;
            bool back = (kb != null && kb.escapeKey.wasPressedThisFrame) || (mouse != null && mouse.rightButton.wasReleasedThisFrame);
            if (back) Back();
        }

        static bool Hovered(DeskTarget t) => t != null && t.IsHovered;

        /// <summary>Esc ve sağ tık: bir seviye geri (dolap → kıskaç → kilit dili → yakın poz → M0).</summary>
        void Back()
        {
            if (cabinet.IsOpen) cabinet.Close();
            else if (clock.Armed || clock.Choosing) clock.Disarm();
            else if (mainSwitch.Cancel())
            {
            }
            else if (where != Where.Overview) GoOverview();
        }

        void GoOverview()
        {
            where = Where.Overview;
            cam.Go(overview);
        }

        void Relabel()
        {
            if (saved is SavedSummary v) clock.ShowCard(v.Shift - 1, v.Free, v.Regions);
            ExitLabel();
        }

        // ---------- Dolap ----------

        void OpenCabinet()
        {
            if (phase != Phase.Idle || cabinet.IsOpen) return;
            clock.Disarm();
            mainSwitch.Cancel();
            where = Where.Cabinet;
            CabinetShadows(false);
            if (cabinetPose.Valid) cam.Go(cabinetPose);
            // Yedek yol (poz çapası yoksa dolabın kendi çapası): Rev6Son yine M1'e geçsin diye pozun adı taşınır (isik_post §2.9)
            else cam.Go(new MenuPose(cabinet.CameraAnchor, cabinet.CameraFieldOfView, 0, cabinetPose.sonPose));
            cabinet.Open(cam.Remaining);
        }

        void CabinetClosing()
        {
            CabinetShadows(true);
            GoOverview();
        }

        /// <summary>K23: dolap açıkken <see cref="shadowOffInCabinet"/> gölgesiz; kapanırken sahnedeki gölge türü geri gelir.</summary>
        void CabinetShadows(bool on)
        {
            for (int i = 0; i < shadowOffInCabinet.Length; i++)
                if (shadowOffInCabinet[i] != null) shadowOffInCabinet[i].shadows = on ? cabinetShadowBase[i] : LightShadows.None;
        }

        void CabinetSound(SettingsCabinet.Noise n)
        {
            float pan = Sfx.PanOf(cam.View, (cabinetSoundAt != null ? cabinetSoundAt : cabinet.transform).position);
            switch (n)
            {
                case SettingsCabinet.Noise.Open: Sfx.Play(Cue.CabinetOpen, 1, pan); break;
                case SettingsCabinet.Noise.Close: Sfx.Play(Cue.CabinetClose, 1, pan); break;
                case SettingsCabinet.Noise.Detent: Sfx.Play(Cue.FaderDetent, 1, pan); break;
                case SettingsCabinet.Noise.DetentSoft: Sfx.Play(Cue.FaderDetent, 0.45f, pan, 1.15f); break;
                case SettingsCabinet.Noise.Switch: Sfx.Play(Cue.SwitchClack, 1, pan); break;
                case SettingsCabinet.Noise.Selector: Sfx.Play(Cue.SelectorClunk, 1, pan); break;
            }
        }

        // ---------- Puantaj saati ----------

        void ShowClock()
        {
            if (phase != Phase.Idle) return;
            mainSwitch.Cancel();
            where = Where.Clock;
            cam.Go(clockPose);
        }

        void Armed(bool on) => Sfx.Play(Cue.SwitchClack, on ? 0.6f : 0.4f, Sfx.PanOf(cam.View, clock.transform.position), on ? 1.2f : 1.4f);

        void Continue()
        {
            clock.Disarm();
            Enter(GameLaunch.Mode.Continue);
        }

        /// <summary>Ö-K4: seçilen fiş harekâtın rehberli olup olmadığını taşır (<see cref="GameLaunch.Guided"/>; kayda denge değeriyle yazılır).</summary>
        void NewCampaign()
        {
            if (phase != Phase.Idle) return;
            GameLaunch.Guided = clock.ChosenGuided;
            Enter(GameLaunch.Mode.NewCampaign);
        }

        /// <summary>Öğretici fişleri M0'dan küçük okunur: kamera saate gelir, kâğıt sesi çalar.</summary>
        void ChoiceOpened()
        {
            Sfx.Play(Cue.PaperSlide, 0.7f, Sfx.PanOf(cam.View, clock.transform.position));
            if (where != Where.Clock) ShowClock();
        }

        void Enter(GameLaunch.Mode mode)
        {
            if (phase != Phase.Idle) return;
            phase = Phase.Entering;
            Cursor.visible = false;
            mainSwitch.Cancel();
            GameLaunch.Pending = mode;
            // Yükleme tıkla başlar; sahne kararınca etkinleşir
            if (Application.CanStreamedLevelBeLoaded(GameLaunch.DeskScene))
            {
                loading = SceneManager.LoadSceneAsync(GameLaunch.DeskScene);
                loading.allowSceneActivation = false;
            }

            stampedAt = -1;
            clock.Punch(mode == GameLaunch.Mode.NewCampaign, null);
            StartCoroutine(EntrySequence());
        }

        void Stamped()
        {
            stampedAt = Time.unscaledTime;
            GameLaunch.StampedAt = stampedAt;
            Sfx.Play(Cue.TimeClockPunch, 1, Sfx.PanOf(cam.View, clock.transform.position));
            // K36 (tasarım, §4.6): kart M2'de basıldıysa kamera damgada M0'a döner (Rev6Son pozun adıyla M0'a karışır);
            // M0'da basıldıysa kamera yerinde kalır
            if (phase == Phase.Entering && where == Where.Clock)
            {
                where = Where.Overview;
                cam.Go(overview, N("motion.entrance.m3.cameraS", 0.4f));
            }
        }

        /// <summary>
        /// M3 (tokens › motion.entrance.m3, t = 0 damga anı; isik_post §3.3): zil; sağ lamba, sol lamba, uzak dolgu sırayla kırpışarak
        /// söner (lamba camları kendi lambalarının anından glassOffAtS'e dek düz çizgiyle), ortam ışığı ve yansıma üçünün en yükseğiyle söner
        /// (başlık lekesi yandıkça ambientFloor × seviyesinin altına inmez); ÇIKIŞ'ın gösterge lambaları lambalarla söner, dolabınkiler
        /// başlık lekesi yandıkça cabinetIndicatorFloor'da kalır; başlık lekesi sol lambadan titleHalfAtS'e dek yarıya iner, titleAtS'te
        /// titleOffS içinde söner; örtü fadeAtS'te blackS içinde kapanır, hayalet başlık aynı aralıkta belirir; siyahta blackHoldS
        /// beklenir, örtü hayaletle birlikte <see cref="EntranceVeil"/>'e geçer ve DeskGame etkinleşir (örtü masa lambası yanınca kalkar).
        /// Kamera <see cref="Stamped"/>'de (K36).
        /// </summary>
        IEnumerator EntrySequence()
        {
            while (stampedAt < 0) yield return null;
            const string m3 = "motion.entrance.m3.";
            float bell = N(m3 + "bellAtS", 0.05f), right = N(m3 + "rightLampAtS", 0.1f), left = N(m3 + "leftLampAtS", 0.3f), fill = N(m3 + "fillAtS", 0.4f);
            float half = N(m3 + "titleHalfAtS", 0.6f), halfLevel = N(m3 + "titleHalfLevel", 0.5f), title = N(m3 + "titleAtS", 0.75f), titleOff = N(m3 + "titleOffS", 0.2f);
            float fadeAt = N(m3 + "fadeAtS", 0.6f), black = N(m3 + "blackS", 0.35f), off = N(m3 + "lampOffS", 0.08f), ghost = N(m3 + "ghostAlpha", 0.07f);
            float glassOff = N(m3 + "glassOffAtS", 0.75f), ambientFloor = N(m3 + "ambientFloor", 0), cabinetFloor = N(m3 + "cabinetIndicatorFloor", 0);
            float end = Mathf.Max(fadeAt + black, title + titleOff, Mathf.Max(right, left, fill) + off, glassOff);
            bool rang = false;
            while (true)
            {
                float t = Time.unscaledTime - stampedAt;
                if (!rang && t >= bell) { rang = true; Sfx.Play(Cue.ClockBell, 1, Sfx.PanOf(cam.View, clock.transform.position)); }
                float r = Dying(right, t, off), l = Dying(left, t, off), f = Dying(fill, t, off);
                float h = TitleLevel(t, left, half, halfLevel, title, titleOff);
                SetGroup(rightLamp, rightBase, null, r);
                SetGroup(leftLamp, leftBase, null, l);
                // Cam ışığından yavaş söner (8d tur 18; tasarımın 2. paneli 0,6 s'de camları yarı yanık gösterir)
                if (instruments)
                {
                    instruments.SetLamp(true, Mathf.Max(r, Afterglow(right, t, glassOff)));
                    instruments.SetLamp(false, Mathf.Max(l, Afterglow(left, t, glassOff)));
                }
                SetGroup(fillLights, fillBase, null, f);
                SetGroup(titleLights, titleBase, null, h);
                // Gösterge lambaları (8d tur 26, 29): ÇIKIŞ'ınkiler lambalarla, sağ ve solun en yükseğiyle söner (tasarımın 2. panelinde
                // sönüğe yakın); dolabınkiler başlık lekesi yandıkça cabinetIndicatorFloor'un altına inmez, başlıkla söner (panelde dolap
                // yüzüyle aynı oranda kararmış ama yanık)
                if (instruments) instruments.SetIndicators(Mathf.Max(r, l), Mathf.Max(Mathf.Max(r, l), cabinetFloor * Mathf.Min(1, h)));
                // Ortamın tabanı (8d tur 20): başlık lekesi yandıkça ortam ışığı ve yansıma ambientFloor × seviyesinin altına inmez
                SetAmbient(Mathf.Max(Mathf.Max(r, l, f), ambientFloor * h));
                float k = Mathf.Clamp01((t - fadeAt) / Mathf.Max(0.01f, black));
                SetFade(k);
                SetGhost(ghost * k);
                if (t >= end) break;
                yield return null;
            }

            yield return new WaitForSecondsRealtime(N("motion.entrance.blackHoldS", 0.05f));
            if (loading != null)
            {
                while (loading.progress < 0.89f) yield return null;
                // Örtü ve hayalet sahne geçişinde kalır, DeskGame masa lambasını yakınca kalkar (8d tur 25; tasarım: hayalet 1,2 s'ye dek)
                EntranceVeil.HandOver(fade);
                loading.allowSceneActivation = true;
            }
        }

        /// <summary>Sönen lambanın seviyesi: <paramref name="startsAt"/>'ten önce 1, sonra <paramref name="seconds"/> içinde kırpışarak 0.</summary>
        static float Dying(float startsAt, float now, float seconds)
        {
            if (now < startsAt) return 1;
            float k = (now - startsAt) / Mathf.Max(0.01f, seconds);
            if (k >= 1) return 0;
            return (1 - k) * ((int)(k * 5) % 2 == 1 ? 0.25f : 1);
        }

        /// <summary>
        /// Lamba camının artçı parlaması (8d tur 18): lambanın sönmeye başladığı <paramref name="startsAt"/>'ten <paramref name="offAt"/>'e
        /// dek düz çizgiyle 1 → 0, kırpışmasız. Işık (spot ve dolgu) <see cref="Dying"/> ile söner; cam ikisinin büyüğüyle parlar, yani
        /// ışıktan sonra söner. Önce sönen sağ lambanın camı 0,6 s'de soldakinden sönük (tasarımın 2. paneli).
        /// </summary>
        static float Afterglow(float startsAt, float now, float offAt)
        {
            if (now < startsAt) return 1;
            return Mathf.Clamp01(1 - (now - startsAt) / Mathf.Max(0.01f, offAt - startsAt));
        }

        /// <summary>
        /// Başlık lekesinin seviyesi (iki aşama): <paramref name="from"/>'a dek 1, oradan <paramref name="halfAt"/>'e düz çizgiyle
        /// <paramref name="half"/>'a, <paramref name="offAt"/>'te <paramref name="offS"/> içinde düz çizgiyle 0'a.
        /// </summary>
        static float TitleLevel(float t, float from, float halfAt, float half, float offAt, float offS)
        {
            if (t >= offAt) return Mathf.Lerp(half, 0, (t - offAt) / Mathf.Max(0.01f, offS));
            if (t >= halfAt) return half;
            if (t <= from) return 1;
            return Mathf.Lerp(1, half, (t - from) / Mathf.Max(0.01f, halfAt - from));
        }

        // ---------- ÇIKIŞ (ana şalter) ----------

        void PressSwitch()
        {
            if (phase != Phase.Idle) return;
            mainSwitch.Press();
        }

        void SwitchArmed()
        {
            clock.Disarm();
            Sfx.Play(Cue.SwitchClack, .6f, Sfx.PanOf(cam.View, mainSwitch.transform.position), 1.2f);
            where = Where.Switch;
            if (switchPose.Valid) cam.Go(switchPose, .45f);
            ExitLabel();
        }

        void SwitchCancelled()
        {
            ExitLabel();
            if (where == Where.Switch) GoOverview();
        }

        void ExitLabel()
        {
            var t = mainSwitch != null ? mainSwitch.Target : null;
            bool armed = mainSwitch != null && mainSwitch.Current == ShiftSwitch.State.CoverOpen;
            foreach (var target in new[] { t, plateExit })
            {
                if (target == null) continue;
                target.DisplayTitleOverride = Loc.T(ExitTitle);
                target.LineOverride = Loc.T(armed ? ExitArmed : ExitIdle);
                target.Line2Override = armed ? Loc.T(ExitCancel) : null;
            }
        }

        void PowerDown()
        {
            if (phase == Phase.Entering || phase == Phase.Leaving) return;
            phase = Phase.Leaving;
            if (cabinet.IsOpen) cabinet.Close();
            clock.Disarm();
            StartCoroutine(PowerDownRoutine());
        }

        IEnumerator PowerDownRoutine()
        {
            Sfx.Play(Cue.PowerDown, 1, Sfx.PanOf(cam.View, mainSwitch.transform.position));
            float lever = N("menu.rev6.exitMS.leverS", 0.35f);
            yield return new WaitForSecondsRealtime(lever);
            float s = N("motion.entrance.powerDownS", 0.6f);
            for (float t = 0; t < s; t += Time.unscaledDeltaTime)
            {
                float k = t / s;
                SetLamps((1 - k) * ((int)(k * 7) % 2 == 1 ? 0.2f : 1));
                yield return null;
            }

            SetLamps(0);
            yield return Fade(0, 1, 0.35f);
            yield return new WaitForSecondsRealtime(0.4f);
#if UNITY_EDITOR
            EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------- Yardımcılar ----------

        IEnumerator Fade(float from, float to, float seconds)
        {
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                SetFade(Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }

            SetFade(to);
        }

        void SetFade(float a)
        {
            if (fade == null) return;
            var c = fade.color;
            c.a = a;
            fade.color = c;
            bool show = a > 0.001f;
            if (fade.gameObject.activeSelf != show) fade.gameObject.SetActive(show);
        }

        void SetGhost(float a)
        {
            if (ghostTitle != null) ghostTitle.alpha = a;
        }

        /// <summary>Bütün lambalar ve ortam ışığı birlikte (karanlıktan açılış ve ÇIKIŞ).</summary>
        void SetLamps(float level)
        {
            SetGroup(rightLamp, rightBase, true, level);
            SetGroup(leftLamp, leftBase, false, level);
            SetGroup(fillLights, fillBase, null, level);
            SetGroup(titleLights, titleBase, null, level);
            if (instruments) instruments.SetExitIndicators(level);
            SetAmbient(level);
        }

        /// <summary>
        /// RenderSettings bu sahnenin mi: yalnız etkin sahnenin ortamı yazılır. DeskGame etkinleşince (sahne değişimi) menü ona
        /// dokunmaz; ek olarak yüklenmiş menü (test) etkin sahnenin ortamını değiştirmez.
        /// </summary>
        bool OwnsRenderSettings => SceneManager.GetActiveScene() == gameObject.scene;

        void StoreAmbient()
        {
            if (ambientStored || !OwnsRenderSettings) return;
            ambientBase = RenderSettings.ambientProbe;
            reflBase = RenderSettings.reflectionIntensity;
            ambientStored = true;
        }

        /// <summary>Ortam sondası ve yansıma çarpanı sahnedeki değerin <paramref name="level"/> katı (M3, açılış, ÇIKIŞ).</summary>
        void SetAmbient(float level)
        {
            StoreAmbient();
            if (!ambientStored || !OwnsRenderSettings) return;
            level = Mathf.Clamp01(level);
            RenderSettings.ambientProbe = ambientBase * level;
            RenderSettings.reflectionIntensity = reflBase * level;
        }

        /// <summary>Sahnenin ortamını geri yazar (kapanış ya da Play'den çıkış): çalışma anı değeri kayda ve DeskGame'e sızmaz.</summary>
        void RestoreAmbient()
        {
            if (!ambientStored || !OwnsRenderSettings) return;
            RenderSettings.ambientProbe = ambientBase;
            RenderSettings.reflectionIntensity = reflBase;
        }

        /// <summary>Bir ışık grubunu sahne şiddetinin <paramref name="level"/> katına getirir; <paramref name="glassRight"/> lamba camı.</summary>
        void SetGroup(Light[] lights, float[] bases, bool? glassRight, float level)
        {
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null) continue;
                lights[i].intensity = bases[i] * level;
                lights[i].enabled = level > 0.001f;
            }

            if (glassRight.HasValue && instruments) instruments.SetLamp(glassRight.Value, level);
        }
    }
}
