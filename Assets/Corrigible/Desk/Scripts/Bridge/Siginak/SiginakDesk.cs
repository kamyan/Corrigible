using System.Linq;
using Corrigible.Core;
using Corrigible.Game;
using Corrigible.Game.Audio;
using Corrigible.Game.Raid;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Sığınak masasının oyun bağlantısı (Docs/UI_Siginak Aşama 4): sayaç rafı, anahtar rayı, vardiya şalteri, teleks,
    /// kenar satırı, ATLA plakası, odadaki tıklanır nesneler ve umut işaretleri. Simülasyonu yalnız okur; komutlar
    /// <see cref="LiberationDeskView"/>'in yöntemlerinden geçer. Yalnız yeni görünümde etkindir (sığınak kökünün altında).
    /// Enter: açık harita fişinin eylemi, fiş yoksa şalter (iki adım). Esc: fiş / figür taşıma, açık kapak, yoksa ayarlar.
    /// Sürüklemesiz sağ tık (kameranın <see cref="SiginakCameraRig.BackClicked"/>'i): K4'te panonun geri adımı.
    /// Kol inince vardiya dizisi ve rapor <see cref="SiginakShift"/>'tedir (Aşama 8); o sürerken masa kilitlidir.
    /// <para>
    /// Kartlı oyunda (Revizyon 3 · R19) şalterin kilidi, ön kontrolü ve K6'daki Esc / sağ tık <see cref="SiginakShiftClose"/>'a
    /// gider: K6'da kapak açıksa kapanır, değilse masaya (K1) dönülür; fiş eldeyken tuşları kapanış kendisi okur. K6'da kenar
    /// satırı gizlidir; dosyalama karanlığında sayaçlar eski değerde bekler, sonra 0,4 s'de döner.
    /// </para>
    /// <para>
    /// Revizyon 3 · Aşama 6 (R9/R17): kartlı oyunda KAPI tuşu <see cref="SiginakAdmission.Enter"/>'a gider (K8); K8 ailesinde (K8, K8A,
    /// K8R) sürüklemesiz sağ tık <see cref="SiginakAdmission.HandleBack"/>'tir, kenar satırı gizlidir ve Enter şaltere gitmez.
    /// Esc kabule yalnız <c>LiberationDeskView.Escape</c>'ten girer (burada ikinci kez çağrılmaz).
    /// </para>
    /// </summary>
    public sealed class SiginakDesk : MonoBehaviour
    {
        [SerializeField] GameController game;
        [SerializeField] LiberationDeskView surface;
        [SerializeField] SiginakCameraRig rig;
        [SerializeField] SiginakSettings settings;
        [SerializeField] Camera view;
        [Header("Masa")]
        [SerializeField] CounterBank counters;
        [Tooltip("Arka duvardaki YZ ALARMI panosu (sayaç + kırmızı ışık).")]
        [SerializeField] AlarmPanel alarm;
        [Tooltip("KOS aşama 6; Ek 4 · E2 2e: YZ ALARMI'nın sağındaki İFŞA kutusu (odadaki tek yeni kalıcı gösterge).")]
        [SerializeField] ExposurePanel exposure;
        [SerializeField] StationKeyRail rail;
        [SerializeField] ShiftSwitch shiftSwitch;
        [SerializeField] TelexFeed telex;
        [SerializeField] HopeMarks hope;
        [Tooltip("Mantar panodaki KURTARILAN BÖLGELER (Revizyon 2): özgür bölge kartları ve sıradaki hedef.")]
        [SerializeField] FreedRegionsBoard freedBoard;
        [Tooltip("Arka duvardaki tebeşir vardiya çentiği (Revizyon 2).")]
        [SerializeField] ChalkTally tally;
        [Tooltip("Vardiyaya bağlı harekât izleri (Revizyon 2).")]
        [SerializeField] CampaignWear wear;
        [SerializeField] DeskTarget shelfTarget, trayTarget, telexTarget;
        [Header("Ekran")]
        [SerializeField] SettingsPlaque plaque;
        [Tooltip("Harita fişleri: Enter ve Esc önce onlara gider.")]
        [SerializeField] SiginakMap map;
        [Tooltip("Vardiya dizisi, rapor ve EVRAK tepsisi (Aşama 8).")]
        [SerializeField] SiginakShift shift;
        [Tooltip("Operasyon raporu: sayaçlar rapor inene kadar baskından önceki değerde bekler.")]
        [SerializeField] SiginakOperation operation;
        [Tooltip("Açılış ve emir belgesi (Aşama 9).")]
        [SerializeField] SiginakBriefing briefing;
        [Tooltip("Sığınağın kapısı: 4 · KAPI tuşu bekleyen ziyaretçinin kâğıdını açar (Revizyon 2).")]
        [SerializeField] SiginakDoor door;
        [SerializeField] PlanningBoardPresenter planningBoard;
        [Tooltip("Kartlı oyunun vardiya kapanışı (Revizyon 3 · R19): şalter kilidi, ön kontrol, K6'nın Esc / sağ tık sırası.")]
        [SerializeField] SiginakShiftClose shiftClose;
        [Tooltip("Kartlı oyunun kapısı ve kabul istasyonu (Revizyon 3 · Aşama 6): KAPI tuşu, K8 ailesinin sağ tıkı, görülen durum.")]
        [SerializeField] SiginakAdmission admission;
        [Tooltip("Sığınak olaylarının tutanağı (KOS aşama 4): EVRAK'a tık önce tepsideki tutanağı ele alır.")]
        [SerializeField] SiginakShelterEvent shelterEvent;
        [Tooltip("Tesis aşama 9: sunucu ödülünün kâğıdı; tepside beklerken (olay tutanağı yoksa) EVRAK tıkı onu ele getirir.")]
        [SerializeField] SiginakServerReward serverReward;

        [Tooltip("YZ ALARMI ile İFŞA'nın örtüsü ve bir kerelik açılışı (SonSalter_IlkSaatler PROMPT §8).")]
        [SerializeField] SiginakGauges gauges;

        /// <summary>KAPI tuşunun etiketi (kaynak metinler; gösterirken çevrilir).</summary>
        static readonly string DoorWaitingTitle = Loc.N("KAPI · ZİYARETÇİ VAR"),
            DoorWaitingLine = Loc.N("Kapıya dön. Ziyaretçi vardiya bitene kadar bekler."),
            DoorRaidLine = Loc.N("Baskın sürüyor: kapıya gidilemez."),
            DoorIdleLine = Loc.N("Kapıda kimse yok. Biri çalınca lamba yanıp söner.");
        /// <summary>Kartlı oyunda KAPI tuşunun etiketi (Aşama 6; "ziyaretçi" yerine kabul başvurusu).</summary>
        /// <summary>Belge çekmecesinde belge bekliyor ya da karar kolu bekliyor (aday yokken; Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md §A).</summary>
        static readonly string DoorPaperTitle = Loc.N("KAPI · BELGE VAR"), DoorPaperLine = Loc.N("Kapıya bir belge bırakıldı: kapının yanındaki çekmeceden al."),
            DoorSendLine = Loc.N("Karar çekmecede. Kolu indir, dışarıya gitsin.");
        static readonly string DoorApplicantTitle = Loc.N("KAPI · ADAY VAR"),
            DoorApplicantLine = Loc.N("Kapıda aday var: tezgâha bak."),
            DoorEmptyLine = Loc.N("Kapıda kimse yok.");

        bool countersShown;
        // İFŞA şeridi: son gösterilen değer, KONUM kuruluşu ve tutanak kapanınca bekleyen dikkat flaşı (KOS aşama 6)
        int shownExposure = -1;
        bool shownPending, flashPending;

        Simulation Sim => game != null ? game.Sim : null;
        bool Locked => surface == null || surface.InputBlocked;
        /// <summary>Kamera kapıda duruyor ve oda boşta: bekleyen belge çekmeceyi kımıldatabilir.</summary>
        public bool AtDoorIdle => rig != null && rig.Current == SiginakPose.Door && !rig.InTransition && !Locked;
        /// <summary>Dünya noktasındaki sesin yanı (ekrandaki yatay yeri).</summary>
        public float PanOf(Vector3 world) => rig != null ? Sfx.PanOf(rig.View, world) : 0;
        /// <summary>Vardiya dizisi oynuyor ya da rapor açık (LiberationDeskView.InputBlocked bunu da sayar).</summary>
        public bool ShiftBusy => shift != null && shift.Busy;
        /// <summary>Kartlı kapanışın dosyalaması sürüyor (kabulün "TALİMAT n" teleksi "VARDİYA DEVREDİLDİ"den sonra basılsın).</summary>
        public bool ShiftFiling => shiftClose != null && shiftClose.Filing;
        /// <summary>Kabul bağlı ve kartlı oyun: KAPI ve K8 ailesi <see cref="SiginakAdmission"/>'da.</summary>
        bool AdmissionActive => admission != null && Sim?.Board != null;

        public void Configure(GameController controller, LiberationDeskView desk, SiginakCameraRig cameraRig, SiginakSettings settingsAsset, Camera camera,
            CounterBank bank, StationKeyRail keys, ShiftSwitch lever, TelexFeed feed, HopeMarks marks, FreedRegionsBoard freed,
            DeskTarget shelf, DeskTarget tray, DeskTarget telexPaper, SettingsPlaque settingsPlaque,
            SiginakMap liberationMap, SiginakShift shiftSequence, SiginakBriefing orderPaper)
        {
            map = liberationMap; shift = shiftSequence; briefing = orderPaper;
            game = controller; surface = desk; rig = cameraRig; settings = settingsAsset; view = camera;
            counters = bank; rail = keys; shiftSwitch = lever; telex = feed; hope = marks; freedBoard = freed;
            shelfTarget = shelf; trayTarget = tray; telexTarget = telexPaper; plaque = settingsPlaque;
        }

        void OnEnable()
        {
            DeskTarget.Blocked = () => Locked;
            if (game != null) { game.Changed += Refresh; game.GameLoaded += Loaded; game.NewGameStarted += NewGame; }
            DeskLoc.Instance.Changed += Relabel;
            rail.Pressed += Station;
            if (map != null) map.PlanSeen += SaveNotes;
            plaque.SkipClicked += Skip;
            rig.PoseChanged += PoseChanged;
            rig.BackClicked += Back;
            if (exposure != null) exposure.Stepped += ExposureStepped;
            shiftSwitch.Armed += PreCheck;
            telex.Posted += Store;
            shelfTarget.Clicked += ShowShelter;
            trayTarget.Clicked += OpenTray;
            Restore();
            LoadGauges();
            Refresh();
        }

        void OnDisable()
        {
            if (game != null) { game.Changed -= Refresh; game.GameLoaded -= Loaded; game.NewGameStarted -= NewGame; }
            DeskLoc.Instance.Changed -= Relabel;
            rail.Pressed -= Station;
            if (map != null) map.PlanSeen -= SaveNotes;
            plaque.SkipClicked -= Skip;
            rig.PoseChanged -= PoseChanged;
            rig.BackClicked -= Back;
            if (exposure != null) exposure.Stepped -= ExposureStepped;
            shiftSwitch.Armed -= PreCheck;
            telex.Posted -= Store;
            shelfTarget.Clicked -= ShowShelter;
            trayTarget.Clicked -= OpenTray;
            if (DeskTarget.Blocked != null) DeskTarget.Blocked = null;
        }

        void ShowShelter() => surface.ShowShelter();

        void Skip()
        {
            shift?.Skip();
            briefing?.Skip();
        }

        /// <summary>EVRAK tepsisi: son raporlar (K6); dosyalanmış rapor yoksa kılavuz (brifing Aşama 9'da tepsiye girer).</summary>
        void OpenTray()
        {
            if (Locked) return;
            // KOS aşama 4: tepside olay tutanağı varsa EVRAK tıkı onu ele alır (arşiv fişi ve emir belgesi sonra)
            if (shelterEvent != null && shelterEvent.isActiveAndEnabled && shelterEvent.TakeFromTray()) return;
            // Tesis aşama 9 (K27): tutanak yoksa tepsideki sunucu ödülü kâğıdı
            if (serverReward != null && serverReward.isActiveAndEnabled && serverReward.TakeFromTray()) return;
            if (shift == null || !shift.OpenTray()) surface.OpenGuide();
        }

        /// <summary>
        /// Esc: kartlı oyunda K6'da vardiya kapanışı (açık kapak, yoksa masaya); öteki pozlarda harita fişi / figür taşıma, açık
        /// şalter kapağı. Bir şey yaptıysa true (ayarlar açılmaz).
        /// </summary>
        public bool HandleEscape() => ShiftCloseActive && rig != null && rig.Current == SiginakPose.ShiftClose && shiftClose.HandleEscape() ||
            map != null && map.isActiveAndEnabled && map.HandleEscape() || shiftSwitch != null && shiftSwitch.Cancel();

        /// <summary>Kartlı oyun ve kapanış bağlı: şalterin kilidi, ön kontrolü ve K6 girdisi <see cref="SiginakShiftClose"/>'ta.</summary>
        bool ShiftCloseActive => shiftClose != null && Sim?.Board != null;

        /// <summary>
        /// Sürüklemesiz sağ tık (Karar K7), <see cref="SiginakCameraRig.BackClicked"/>: K4'te panonun geri adımı (tutulan kart
        /// geri döner, açık dosya ya da defter kapanır, yoksa masaya dönülür; <see cref="PlanningBoardPresenter.HandleBack"/>).
        /// K6'da (kartlı oyun) açık kapak kapanır, değilse masaya dönülür (<see cref="SiginakShiftClose.HandleBack"/>; fiş eldeyken
        /// kamera askıda, tık buraya gelmez). K8 ailesinde (kartlı oyun) bir seviye geri: damga → K8R → K8A → K8 → K1
        /// (<see cref="SiginakAdmission.HandleBack"/>; dizi sürerken masa kilitli, sağ tıkı kabul kendisi okur).
        /// </summary>
        void Back(SiginakPose pose)
        {
            if (pose == SiginakPose.ShiftClose && ShiftCloseActive) { shiftClose.HandleBack(); return; }
            if (Locked) return;
            if (SiginakAdmission.InFamily(pose) && AdmissionActive) { admission.HandleBack(); return; }
            if (pose == SiginakPose.Shelf && Sim?.Board != null && planningBoard != null) planningBoard.HandleBack();
        }

        void Station(int index)
        {
            if (Locked) return;
            switch (index)
            {
                case StationKeyRail.Shelter: surface.ShowShelter(); break;
                case StationKeyRail.Door:
                    if (AdmissionActive) admission.Enter();
                    else if (Sim?.Board != null && planningBoard != null) planningBoard.ShowAdmissions();
                    else door?.Visit();
                    break;
                case StationKeyRail.Desk: rig.ResetView(); break;
            }
        }

        void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            DevFreeRegionsKey();
#endif
            ReadKeys();
            ExposureFlash();

            bool locked = Locked;
            int active = StationOf(rig.Current);
            rail.SetActive(active, locked);
            DoorKey();
            // Dizi boyunca sağ üstte ATLA (kenar satırı açık olsa da); başka zaman plaka yok (ayarlar odadaki dolapta)
            bool playing = shift != null && shift.Playing || briefing != null && briefing.OpeningPlaying;
            plaque.SetSkip(playing);
            var sim = Sim;
            if (ShiftCloseActive) shiftClose.UpdateLock();
            else if (sim != null)
            {
                // Eski yol: aynı nedenler ve satırlar; R19 kipindeki oda şalterinin plakası için kısa neden de geçer (W1 isteği)
                bool raid = sim.S.Raid != null || RaidLauncher.IsRaidLoaded, reportOpen = shift != null && shift.ReportOpen;
                var (plate, line) = SiginakShiftClose.LockReason(raid, sim.S.Ending != null, false, reportOpen, false, null);
                shiftSwitch.SetDisabled(plate != null, line, plate);
            }
        }

        /// <summary>Anahtar rayında yanık istasyon: K8 ailesi KAPI tuşudur (Aşama 6); dizi, CRT ve ayarlar hiçbiri.</summary>
        public static int StationOf(SiginakPose pose) => pose switch
        {
            SiginakPose.Shelf => StationKeyRail.Shelter,
            SiginakPose.Desk => StationKeyRail.Desk,
            SiginakPose.Door => StationKeyRail.Door,
            SiginakPose.Admission => StationKeyRail.Door,
            SiginakPose.AdmissionRead => StationKeyRail.Door,
            SiginakPose.DocRead => StationKeyRail.Door,
            SiginakPose.LastSwitch => StationKeyRail.Desk,
            _ => -1,
        };

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Deneme kısayolu (22 Aralık 2026; yalnız editörde ve geliştirme sürümünde): Ctrl+Shift+O, bkz. <see cref="DevFreeRegions"/>.</summary>
        void DevFreeRegionsKey()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.oKey.wasPressedThisFrame || !kb.ctrlKey.isPressed || !kb.shiftKey.isPressed || TextFieldSelected()) return;
            DevFreeRegions();
        }

        /// <summary>
        /// Deneme kısayolu: on iki bölgeyi özgür sayar (<see cref="Simulation.DevFreeAllRegions"/>; kayda girer, kayıttan devamda da özgür),
        /// son şalterin mührü kırılır. Haritanın "BÖLGE ÖZGÜR" dizisi oynamaz (baskın yok; kamera yerinde kalır). Sonuç ya da
        /// reddin nedeni teleksin son şalter satırında. Masa meşgulken (kâğıt, olay, ödül, dizi) bir şey yapmaz.
        /// </summary>
        internal ActResult DevFreeRegions()
        {
            var sim = Sim;
            if (game == null || sim == null || telex == null || surface == null) return ActResult.Fail("oyun yok");
            if (Locked)
            {
                const string busy = "masa meşgul, önce açık kâğıdı ya da diziyi kapat";
                Debug.Log("Deneme kısayolu (Ctrl+Shift+O): " + busy);
                return ActResult.Fail(busy);
            }
            var r = sim.AllRegionsFree && sim.S.Ending == null && !sim.MarsOpen
                ? ActResult.Success(Loc.T("On iki bölge özgür: son şalterin mührü kırıldı."))
                : game.ExecuteBoardCommand(s => s.DevFreeAllRegions());
            if (r.Ok && map != null) map.SkipReveal();
            Debug.Log("Deneme kısayolu (Ctrl+Shift+O): " + r.Msg);
            telex.Post(surface.Shift, r.Ok ? LastSwitchViewBuilder.SwitchName : Loc.T("YAPILAMADI"), r.Msg, r.Ok ? TelexKind.Done : TelexKind.Alarm, tag: TelexTag.Harekat);
            return r;
        }
#endif

        void ReadKeys()
        {
            var kb = Keyboard.current;
            if (kb == null || Locked || TextFieldSelected()) return;
            if (Sim?.Board != null && planningBoard != null && planningBoard.IsOpen) return;
            // Kabul tezgâhında Enter şaltere gitmez (eski kabul penceresi açıkken de yutuluyordu)
            if (AdmissionActive && admission.Active) return;
            // Enter: açık kâğıttaki asıl eylem; kâğıt yoksa şalter (iki adım)
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                if (map == null || !map.isActiveAndEnabled || !map.HandleEnter()) shiftSwitch.Press();
        }

        static bool TextFieldSelected()
        {
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            return selected && (selected.GetComponentInParent<TMP_InputField>() || selected.GetComponentInParent<InputField>());
        }

        // ---------- Vardiya şalteri ----------

        /// <summary>Kapak kalkınca ön kontrol: boşta kişi, görevlisi olup duran oda, verilmemiş baskın emri (K6 notu). Pencere açılmaz.</summary>
        void PreCheck()
        {
            var sim = Sim;
            if (sim?.Shelter == null) return;
            if (sim.Board != null)
            {
                if (shiftClose != null) { shiftClose.PreCheck(); return; }
                rig.Focus(SiginakPose.Shift);
                telex.Post(surface.Shift, Loc.T("ÖN KONTROL"), sim.BoardPlanCheck() ?? Loc.T("Plan hazır. Devir fişini çıkar."), TelexKind.Info, tag: TelexTag.Devir);
                return;
            }
            var notes = new System.Collections.Generic.List<string>();
            int idle = ShelterLogic.AvailableWorkers(sim.Shelter);
            if (idle > 0) notes.Add(Loc.F("boşta {0} kişi", idle));
            foreach (var room in sim.Shelter.Rooms)
                if (room.Workers > 0 && ShelterViewBuilder.Condition(sim, room) == RoomCondition.Stopped)
                    notes.Add(Loc.F("{0} durdu", ShelterLogic.RoomName(room.Id)));
            if (sim.DoorVisitor != null) notes.Add(Loc.T("kapıda biri bekliyor: açılmadı sayılır"));
            var next = sim.NextLiberationSector(sim.S.Liberation.CurrentRegion);
            if (next != null && sim.LiberationRaidCheck(next.Id) == null) notes.Add(Loc.F("baskın emri verilmedi: {0}", next.Name));
            // Tesis aşama 11 (§8.5): karar vardiyasında karar verilmediyse kanat kapanışta bırakılır
            if (FacilityDefenseText.PreCheck(sim) is string siege) notes.Add(siege);
            telex.Post(surface.Shift, Loc.T("ÖN KONTROL"),
                notes.Count == 0 ? Loc.T("eksik yok · kolu indirmek için yeniden bas") : string.Join(" · ", notes), TelexKind.Info, tag: TelexTag.Devir);
        }

        // ---------- Durum ----------

        void NewGame() { telex.Clear(); countersShown = false; shownExposure = -1; LoadGauges(); Refresh(); }

        void Loaded() { Restore(); countersShown = false; shownExposure = -1; LoadGauges(); Refresh(); }

        /// <summary>Göstergelerin örtüsü, sayaçlar yazılmadan önce: açık olan kayıttan canlandırmasız gelir.</summary>
        void LoadGauges() { flashPending = false; if (gauges != null) gauges.Load(Sim); }

        /// <summary>Alarmın değeri örtünün altında bekliyor: telsiz ekranı ve rapor onu söylemez.</summary>
        public bool AlarmCovered => gauges != null && gauges.Held(Gauge.Alarm);
        /// <summary>Bir göstergenin örtüsü iniyor ya da bilgi kâğıdı açık: başka işaret yanmaz.</summary>
        public bool GaugeOpening => gauges != null && gauges.Opening;
        public SiginakGauges Gauges => gauges;

        void Restore() => telex.Restore(SiginakDeskStore.LoadTelex(Sim?.Record));

        void Store(TelexLine _) => SaveNotes();

        /// <summary>Teleks satırları, EVRAK raporları ve devir fişi arşivi yan dosyaya (kayda girmez).</summary>
        public void SaveNotes()
        {
            var sim = Sim;
            // Henüz oynanmamış oyun (gün 0, komut yok) eski kaydın notlarının üstüne yazmasın (GameController.Save ile aynı kural)
            if (sim?.Record == null || sim.S.Day == 0 && sim.Record.commands.Count == 0) return;
            SiginakDeskStore.Save(sim.Record, telex.Lines, shift != null ? shift.Tray.Reports : null, SavedPose(rig.Current).ToString(),
                shiftClose != null ? shiftClose.ArchiveFor(sim.Record) : null, gauges != null ? gauges.StoredFor(sim.Record) : ((int, int)?)null,
                map != null ? map.PlansSeenFor(sim.Record) : null);
        }

        /// <summary>
        /// KAYITTAN DEVAM'ın döneceği poz: istasyonlar; dizi, vardiya şalteri (K6, K6a), CRT bakışı ve kapının K8 ailesi (K8, K8A,
        /// K8R) masaya sayılır.
        /// </summary>
        public static SiginakPose SavedPose(SiginakPose pose) => pose == SiginakPose.Map || pose == SiginakPose.Shelf ? pose : SiginakPose.Desk;

        void PoseChanged(SiginakPose pose)
        {
            SaveNotes();
            // Kapıdan masaya dönülünce ziyaretçi hâlâ bekliyorsa fiş bir kez sallanır
            if (pose == SiginakPose.Desk && rail.Count > StationKeyRail.Door && rail[StationKeyRail.Door].Attention) rail[StationKeyRail.Door].Nudge();
        }

        /// <summary>
        /// KAPI: biri beklerken lamba yanıp söner (1 Hz), etiket bekleyeni söyler; baskında nedenini yazar. Kartlı oyunda kapıdaki
        /// kabul başvurusu (Aşama 6), eski yolda ziyaretçi.
        /// </summary>
        /// <summary>
        /// Kapının yanındaki belge çekmecesinde okunmamış bir belge ya da şalteri bekleyen bir karar var (olay tutanağı ya da sunucu ödülü;
        /// Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md §A): KAPI tuşu, kapı lambası ve kapı hedefinin satırı bunu söyler.
        /// </summary>
        public bool PaperAtDoor => PaperToSend || shelterEvent != null && shelterEvent.isActiveAndEnabled && shelterEvent.AtDoor
            || serverReward != null && serverReward.isActiveAndEnabled && serverReward.AtDoor;
        /// <summary>Karara bağlanan belge çekmecede şalteri bekliyor.</summary>
        public bool PaperToSend => shelterEvent != null && shelterEvent.isActiveAndEnabled && shelterEvent.InOutbox
            || serverReward != null && serverReward.isActiveAndEnabled && serverReward.InOutbox;

        void DoorKey()
        {
            if (rail.Count <= StationKeyRail.Door) return;
            var key = rail[StationKeyRail.Door];
            var sim = Sim;
            bool raid = sim != null && (sim.S.Raid != null || RaidLauncher.IsRaidLoaded);
            bool board = sim?.Board != null;
            bool waiting = sim != null && sim.S.Ending == null && (board ? AdmissionSnapshotBuilder.GroupWaiting(sim) : sim.DoorVisitor != null);
            bool paper = board && !waiting && sim.S.Ending == null && PaperAtDoor;
            // Göstergenin kâğıdı açıkken ekranda tek işaret olur: lamba kâğıt kapanınca yanar
            key.SetAttention((waiting || paper) && !raid && !GaugeOpening);
            key.Target.TitleOverride = waiting ? board ? DoorApplicantTitle : DoorWaitingTitle : paper ? DoorPaperTitle : null;
            key.Target.LineOverride = Loc.T(raid ? DoorRaidLine : waiting ? board ? DoorApplicantLine : DoorWaitingLine : paper ? PaperToSend ? DoorSendLine : DoorPaperLine
                : board ? DoorEmptyLine : DoorIdleLine);
        }

        void Relabel() => Refresh();

        void Refresh()
        {
            var sim = Sim;
            if (sim == null) return;
            var shelter = sim.Shelter;
            var lib = sim.S.Liberation;
            int free = lib.Regions.Count(r => r.Completed), regions = lib.Regions.Count;
            // Vardiya dizisinde sayaçlar 0,40'a kadar eski değerde bekler (SiginakShift sırayla döndürür)
            // Baskından dönüşte de rapor inene kadar (SiginakOperation); kartlı oyunda dosyalama karanlığı açılana kadar (SiginakShiftClose)
            if ((shift == null || !shift.HoldCounters) && (shiftClose == null || !shiftClose.HoldCounters) &&
                (operation == null || !operation.HoldCounters)) ShowCounters(countersShown);
            // Rev6 S26: üst kenar satırı kalktı; değerler yalnız K1'deki sayaç rafında, satırlar alt teleks şeridinde
            hope.Show(free, settings == null || settings.hopeMarks);
            FreedList(sim);
            if (tally != null) tally.Show(surface.Shift);
            if (wear != null) wear.Show(surface.Shift, settings == null || settings.campaignWear);
        }

        /// <summary>Karşı saldırı: duvardaki alarm lambası üç kez yanar (vardiya dizisinde, rapordan önce).</summary>
        public void FlashAlarm() { if (alarm != null && !AlarmCovered) alarm.Flash(3); }

        /// <summary>
        /// Sayaç rafı ve alarm panosu simülasyonun değerleriyle; vardiya dizisi sırayla döndürür, rafın fişlerini kendisi
        /// iğneler (alarm panosu kendi fişini asar). <paramref name="roll"/> &gt; 0: rafın bütün modüllerinin çark süresi (kartlı
        /// kapanış 0,4 s; VARDİYA için <paramref name="shiftRoll"/> önceliklidir).
        /// </summary>
        public void ShowCounters(bool animate, float stagger = 0, float shiftRoll = -1, bool slips = true, float roll = -1)
        {
            var sim = Sim;
            if (sim == null) return;
            var shelter = sim.Shelter;
            var lib = sim.S.Liberation;
            // Sayaç rayı (22 Aralık 2026): FON sayacı kalktı (fon 23 Aralık 2026'da oyundan da kalktı)
            counters.Show(surface.Shift, shelter.Supplies, ShelterLogic.SuppliesCapacity(shelter, sim.B), shelter.Materials,
                lib.Regions.Count(r => r.Completed), lib.Regions.Count, sim.S.Trust, sim.TrustMax, animate, stagger, shiftRoll, slips, roll);
            ShowAlarm(sim, animate, stagger * 5);
            if (alarm != null) alarm.SetRadioActive(ShelterLogic.RadioWorkers(shelter) > 0);
            ShowExposure(sim, animate);
            CounterTag(sim);
            countersShown = true;
        }

        /// <summary>Örtü inene dek alarm eski hâlinde (00) bekler.</summary>
        void ShowAlarm(Simulation sim, bool animate, float delay = 0, float roll = -1)
        {
            if (alarm != null) alarm.Show(AlarmCovered ? 0 : sim.S.Alarm, sim.B.liberationAlarmThreshold, animate, delay, GaugeNote.Text(sim, Gauge.Alarm), roll);
        }

        /// <summary>Örtüsü inen gösterge gerçek değerine geçer; açılışın kendisi yeterince dikkat çeker, ayrıca yanıp sönmez.</summary>
        public void ShowGauge(Gauge g, bool animate)
        {
            var sim = Sim;
            if (sim == null || !countersShown) return;
            if (g == Gauge.Alarm) { ShowAlarm(sim, animate, 0, SiginakGauges.RollSeconds); return; }
            ShowExposure(sim, animate);
            flashPending = false;
        }

        /// <summary>
        /// İFŞA şeridi (KOS aşama 6): alarm panosuyla aynı yoldan ve aynı tutmayla (kapanış karanlığında eski değer). Yeni hücreler
        /// sırayla yanar (her biri <see cref="Cue.ExposureStep"/>); olay tutanağı tepsiye ya da dosyaya gidince şerit üç kez yanıp söner
        /// (kâğıttaki "İfşa +n" duvarda karşılık bulur). İniş (sorgu) SwitchClack, KONUM ÇÖZÜLDÜ kuruluşu AlarmHum. Ek 4 · E2 2e: kutunun sayı
        /// penceresi (<see cref="ShelterEventSnapshotBuilder.ExposureCount"/>) de buradan yazılır; alt yuva aynı kaldı (S-E2-2).
        /// </summary>
        void ShowExposure(Simulation sim, bool animate)
        {
            if (exposure == null) return;
            bool on = ShelterEventSnapshotBuilder.ExposureVisible(sim);
            if (exposure.gameObject.activeSelf != on) exposure.gameObject.SetActive(on);
            if (!on) { shownExposure = -1; return; }
            bool covered = gauges != null && gauges.Held(Gauge.Exposure);
            int e = covered ? 0 : sim.Shelter.Exposure;
            bool pending = !covered && sim.Shelter.FallPending && sim.LocationCompromised;
            exposure.Show(e, sim.B.exposureThreshold, sim.B.exposureAlarmAt, pending, animate && shownExposure >= 0,
                ShelterEventSnapshotBuilder.ExposureHint(sim));
            var (top, bottom) = covered ? (string.Empty, Loc.F("İFŞA {0}/{1}", 0, sim.B.exposureThreshold)) : ShelterEventSnapshotBuilder.ExposureWindow(sim);
            exposure.ShowWindow(top, bottom);
            exposure.ShowCount(covered ? Loc.F("{0}/{1}", 0, sim.B.exposureThreshold) : ShelterEventSnapshotBuilder.ExposureCount(sim));
            if (shownExposure >= 0 && countersShown)
            {
                if (e > shownExposure) flashPending = true;
                else if (e < shownExposure) Sfx.Play(Cue.SwitchClack, 0.5f);
                if (pending && !shownPending) Sfx.Play(Cue.AlarmHum);
            }
            shownExposure = e;
            shownPending = pending;
        }

        void ExposureStepped(int _) => Sfx.Play(Cue.ExposureStep);

        /// <summary>
        /// Bekleyen dikkat flaşı: tutanak elden çıkınca (tepsi ya da dosya), kapanış karanlığı bitince ve kamera kapının K8 ailesinden
        /// çıkınca (tutanak kapıda okunur; şerit arka duvarda, kapıdan görünmez).
        /// </summary>
        void ExposureFlash()
        {
            if (!flashPending || exposure == null || !exposure.isActiveAndEnabled) return;
            if (shelterEvent != null && shelterEvent.isActiveAndEnabled && shelterEvent.Busy) return;
            if (shiftClose != null && shiftClose.HoldCounters || exposure.Animating) return;
            if (rig != null && SiginakAdmission.InFamily(rig.Current)) return;
            flashPending = false;
            exposure.Flash(SiginakTheme.Active != null ? Mathf.RoundToInt(SiginakTheme.Active.NumberOf("exposure.flashTimes", 3)) : 3);
        }

        /// <summary>İFŞA şeridi (testler).</summary>
        public ExposurePanel Exposure => exposure;

        /// <summary>
        /// ERZAK sayacının fark fişinde dinlenme etiketi (KOS aşama 4; yeni kalıcı gösterge yok): aç vardiya ("AÇ 2", uyarı rengi),
        /// yarım tayın ("YARIM TAYIN 3 V") ya da karartma; yoksa kalkar. Sayaçlar eski değerde tutulurken çağrılmaz (ShowCounters).
        /// </summary>
        void CounterTag(Simulation sim)
        {
            string tag = ShelterEventSnapshotBuilder.CounterTag(sim, out bool hungry);
            // Mürekkep yalnız temadan (kural 7); tema yoksa etiket yazılmaz
            var theme = SiginakTheme.Active;
            if (theme == null) { counters.SetRest(CounterBank.Slot.Supplies, null, default); return; }
            counters.SetRest(CounterBank.Slot.Supplies, tag, theme.ColorOf(hungry ? "shelterEvent.counterTag.hungry" : "shelterEvent.counterTag.other"));
        }

        /// <summary>
        /// Mantar panodaki KURTARILAN BÖLGELER (Ek 4 · E2 2c, K25): on iki yuvada simülasyonun bölge sırasıyla bütün bölgeler; özgür
        /// olanın büyük kartı damgalı (son sunucu sektörünün vardiyası). Yeni kart vardiya dizisi dışında da düşer.
        /// </summary>
        void FreedList(Simulation sim)
        {
            if (freedBoard == null) return;
            freedBoard.Show(FreedBoardData(sim), countersShown);
        }

        /// <summary>
        /// Panonun yuvaları (yalnız okur): <c>Liberation.Regions</c> sırasıyla bölgenin görünen adı (büyük harf), özgür olup olmadığı ve
        /// özgürleştiği vardiya (sektörlerin en geç ele geçirildiği gün + 1). Komut, kayıt ve simülasyon değişmez.
        /// </summary>
        public static System.Collections.Generic.List<FreedRegionsBoard.RegionCardData> FreedBoardData(Simulation sim) =>
            sim.S.Liberation.Regions.Select(r => new FreedRegionsBoard.RegionCardData(DeskText.Upper(sim.RegionName(r.Id)), r.Completed,
                r.Completed && r.Sectors.Count > 0 ? r.Sectors.Max(s => s.CapturedDay) + 1 : 0)).ToList();
    }
}
