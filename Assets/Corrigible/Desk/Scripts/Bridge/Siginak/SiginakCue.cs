using System;
using System.Collections.Generic;
using Corrigible.Core;
using Corrigible.Game;
using Corrigible.Game.Audio;
using Corrigible.Game.Raid;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Odanın tek işareti (ilk saatler planı, aşama 1; Docs/ILK-SAATLER-PLANI.md): sıradaki işin nesnesi yavaşça yanıp söner, 20 saniye hareketsizlikte
    /// kımıldar ve kendi sesi çıkar, 45 saniyede teleks tek cümle basar. İşi <see cref="DeskJobFinder"/> bulur, zamanı <see cref="CueClock"/> tutar;
    /// burası yalnız nesneleri yakar. Aynı anda bir nesne yanar; kapının, EVRAK'ın ya da kuşatmanın kendi lambası yanıyorsa hiçbiri.
    /// <para>
    /// Yalnız sunumdur: komut göndermez, kayda yazmaz, hiçbir şeyi kilitlemez. Işık alan yüzeylerde (şalter, fiş, tuşlar) tek ortak ışık
    /// (<see cref="lamp"/>) işin çapasına taşınır; panonun kâğıtlarında bir çerçeve yanar; harita ve ekran kâğıtları ışıksız çizildiği için kendi dolgularını yakar
    /// (<see cref="SiginakMap.ShowCue"/>), SIĞINAK ve MASA tuşları kendi mücevherini.
    /// </para>
    /// <para>
    /// Aşama 4: panonun dersleri (zırh, Gözetim, Gelişim) tek gezen çerçeveyle gösterilir (<see cref="boardFrame"/>, <see cref="BoardCue"/>); boş zırh
    /// yuvası birkaç saniye sonra yerini tarif defterine, tarif konunca malzemeye bırakır. Kapıda sıra çekmece → karar → koldur: çekmecenin kendi
    /// ışığı yanarken ikinci ışık yanmaz; çekmece kendi kımıldar (<see cref="PassDrawer"/>), kolu burası kımıldatır; eldeki kâğıtta satırlar, seçimden sonra KARAR kutusu çerçevelenir. İzi olan kişinin
    /// bir kerelik haberi <see cref="DeskNews"/>'tadır; göstergeler ilk değerini alınca kendi örtüsünü indirir (<see cref="SiginakGauges"/>), o sırada burası susar.
    /// </para>
    /// </summary>
    public sealed class SiginakCue : MonoBehaviour
    {
        [Serializable] public struct Anchor
        {
            public CueSpot spot;
            public Transform point;
            [Tooltip("Ortak ışığın şiddetine çarpan (yüzeyin koyuluğuna göre).")] public float scale;
            [Tooltip("20 saniyede titreyen parça (panodaki işler; öbürleri kendi canlandırmasıyla kımıldar).")] public Transform shake;
            [Tooltip("Işık yerine yanan çerçeve (panonun aydınlık kâğıtlarında ışık seçilmiyor).")] public CueGlow glow;
        }

        [SerializeField] GameController game;
        [SerializeField] LiberationDeskView surface;
        [SerializeField] SiginakCameraRig rig;
        [SerializeField] SiginakMap map;
        [SerializeField] StationKeyRail rail;
        [SerializeField] ShiftSwitch shiftSwitch;
        [SerializeField] ShiftReceiptPaper receipt;
        [SerializeField] EvrakTray tray;
        [SerializeField] TelexFeed telex;
        [SerializeField] PlanningBoardPresenter board;
        [SerializeField] SiginakDesk desk;
        [SerializeField] SiginakShelterEvent shelterEvent;
        [SerializeField] SiginakServerReward serverReward;
        [Tooltip("Panoda gezen çerçeve (aşama 4).")]
        [SerializeField] CueFrame boardFrame;
        [Tooltip("Ortak ışık: dinlenirken kapalı, işaret sırasında sıradaki işin çapasında.")]
        [SerializeField] Light lamp;
        [Tooltip("Şalterin kapağı ve kolu: siyah kapakta ortak ışık seçilmez, çevresinde kontur (SonSalter_IlkSaatler PROMPT §3).")]
        [SerializeField] CueOutline outline;
        [SerializeField] Renderer cover, lever;
        [SerializeField] Anchor[] anchors = Array.Empty<Anchor>();

        readonly CueClock clock = new CueClock();
        readonly DeskNews news = new DeskNews();
        /// <summary>Bu vardiya satırı basılıp yanıtsız kalan dersler: sıra asıl işe döner.</summary>
        readonly HashSet<DeskJob> passed = new HashSet<DeskJob>();
        int passedDay = -1;
        /// <summary>Boş yuvanın ve haberin yandığı süre (s).</summary>
        float needShown, newsShown;
        BoardCue.Target target;
        Simulation seenSim;
        int seenCommands = -1;
        bool seenRaid;
        DeskJob job;
        string topic;
        int topicCode, topicDay = -1;
        // Panoda titreyen parça: başkası yerini yazarsa (levhanın üzerine gelme kayması) o yer esas alınır
        Transform shaken;
        Vector3 shakeRest, shakeWritten;
        float shakeAt;

        /// <summary>Sıradaki iş (son hesap) ve işaretin nesnesi; <see cref="CueSpot.None"/> ise yanan bir şey yok.</summary>
        public DeskJob Job => job;
        public CueSpot Spot { get; private set; }
        public CueClock Clock => clock;
        public DeskNews News => news;
        /// <summary>KAPI tuşu çağırıyor: adaylar, okunmamış belge ya da gönderilmemiş karar.</summary>
        bool DoorCalls => rail != null && rail.Count > StationKeyRail.Door && rail[StationKeyRail.Door].Attention;
        /// <summary>Odanın kendi lambalarından biri çağırıyor (kapı, EVRAK, kuşatma): yeni işaret çıkmaz.</summary>
        public bool OtherLamp => DoorCalls || tray != null && tray.AttentionLit || Sim?.SiegeSector != null;
        Simulation Sim => game != null ? game.Sim : null;

        bool Away => surface == null || surface.RaidReportPending || RaidLauncher.IsRaidLoaded || rig == null || map != null && map.RevealPending;
        bool Blocked => surface.InputBlocked || rig.InputSuspended || rig.Locked || board != null && board.Reading && !RecipeOpen;

        RecipeBookView Book => board != null && board.Board3D != null ? board.Board3D.Book : null;
        /// <summary>Zırh dersinde defter tarifin sayfasında açık: kâğıt okunurken susan işaret burada tarifi gösterir.</summary>
        bool RecipeOpen => job == DeskJob.Armor && rig.Current == SiginakPose.Shelf && Book != null && Book.State == BookState.Open && BoardCue.ArmorRecipe(Book) is >= 0 and var at &&
            Book.Spread == at / 2;

        void OnEnable()
        {
            if (game != null) { game.GameLoaded += Forget; game.NewGameStarted += Forget; }
        }

        void OnDisable()
        {
            if (game != null) { game.GameLoaded -= Forget; game.NewGameStarted -= Forget; }
            Show(CueSpot.None, 0);
            EndShake();
        }

        void Forget()
        {
            clock.Reset();
            news.Reset();
            passed.Clear();
            needShown = newsShown = 0;
            seenCommands = -1;
        }

        void Update()
        {
            Find();
            Advance(Time.unscaledDeltaTime, Touched());
        }

        /// <summary>İş yalnız durum değişince aranır (her komut kayda yazılır; baskının başı ve sonu da).</summary>
        void Find()
        {
            var sim = Sim;
            int commands = sim?.Record != null ? sim.Record.commands.Count : 0;
            bool raid = sim?.S.Raid != null;
            if (sim == seenSim && commands == seenCommands && raid == seenRaid) return;
            seenSim = sim; seenCommands = commands; seenRaid = raid;
            if (sim != null && sim.S.Day != passedDay) { passedDay = sim.S.Day; passed.Clear(); }
            news.Observe(sim);
            job = DeskJobFinder.Find(sim, passed);
        }

        /// <summary>Tık, tuş ya da tekerlek (fareyi gezdirmek sayılmaz).</summary>
        static bool Touched()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            return kb != null && Down(kb.anyKey) || mouse != null &&
                (Down(mouse.leftButton) || Down(mouse.rightButton) || Down(mouse.middleButton) || mouse.scroll.ReadValue().y != 0);
        }

        /// <summary>Basılı ya da bu karede basılıp bırakılmış (kısa dokunuşta ikisi aynı kareye düşer).</summary>
        static bool Down(ButtonControl b) => b.isPressed || b.wasPressedThisFrame;

        /// <summary>İşin adı (satır iş başına bir kez basılır). Kapının üç çağrısı eksi sayılardır.</summary>
        string Topic(int day, int code)
        {
            if (topic == null || topicDay != day || topicCode != code) { topicDay = day; topicCode = code; topic = day + ":" + code; }
            return topic;
        }

        /// <summary>O andaki çağrı: nesne, adı, telaşsızlığı ve 45 saniyenin satırı. <c>Blocked</c>: işaret yok.</summary>
        struct Call
        {
            public bool Blocked, Quiet;
            public CueSpot Spot;
            public int Code;
            public string Line;
        }

        const int HandCode = -1, SendCode = -2, PaperCode = -3, ApplicantCode = -4, SlipCode = -5;
        static readonly Call Silent = new Call { Blocked = true };

        /// <summary>Sıra: eldeki kâğıt ya da fiş → kapı → (kuşatma susturur) → sıradaki iş.</summary>
        Call Choose(float dt)
        {
            if (Sim == null || Away || desk != null && desk.GaugeOpening) return Silent; // göstergenin kâğıdı açıkken tek işaret odur
            if (Hand(out var paper))
                return new Call { Spot = paper.Data.Selected != null ? CueSpot.PaperConfirm : CueSpot.PaperRows, Code = HandCode, Quiet = DeskJobFinder.KnowsPapers(Sim) };
            // Fiş elde: yeri EVRAK. Masa o sırada kilitlidir, satırı yok (fişin kendisi söylüyor)
            if (ShiftReceiptMachine.HoldsSlip(receipt) && !surface.BlockedExceptShift)
                return new Call { Spot = CueSpot.Evrak, Code = SlipCode, Quiet = DeskJobFinder.Known(Sim, DeskJob.Receipt) };
            if (Blocked) return Silent;
            var pose = rig.Current;
            if (DoorCalls) return Door(pose);
            if (OtherLamp || job == DeskJob.None || job == DeskJob.Event || job == DeskJob.Reward) return Silent; // kâğıdı daha yolda
            var spot = DeskJobFinder.Spot(job, pose, shiftSwitch != null && shiftSwitch.Current == ShiftSwitch.State.CoverOpen, map != null ? map.CueSpotOf(job) : CueSpot.None);
            if (pose == SiginakPose.Shelf) spot = OnBoard(spot, dt); else needShown = 0;
            // Panoda oyuncu plan yapıyordur: dönüş levhası ancak uzun durunca yanar
            return new Call { Spot = spot, Code = (int)job, Quiet = spot == CueSpot.BackPlate || DeskJobFinder.Known(Sim, job), Line = DeskJobFinder.Line(job) };
        }

        /// <summary>Elde duran (hareket etmeyen, damgalanmayan) olay ya da ödül kâğıdı.</summary>
        bool Hand(out ShelterEventPaperView paper)
        {
            paper = shelterEvent != null && shelterEvent.isActiveAndEnabled && !surface.BlockedExceptEvent ? shelterEvent.View : null;
            if (!Held(paper)) paper = serverReward != null && serverReward.isActiveAndEnabled && !surface.BlockedExceptReward ? serverReward.View : null;
            return Held(paper);
        }

        static bool Held(ShelterEventPaperView v) => v != null && v.State == ShelterEventPaperView.Where.Hand && !v.Moving && v.Data != null;

        /// <summary>
        /// KAPI tuşu yanıyor. Masadan tuşun kendisi, kapıda (karar tabladayken okuma pozunda da) çekmece ya da kol; öbür bakışlarda yalnız satır (tuşun lambası zaten yanıyor).
        /// Adayların tezgâhı kendi ışıklarıyla çağırır.
        /// </summary>
        Call Door(SiginakPose pose)
        {
            bool send = desk != null && desk.PaperToSend, paper = desk != null && desk.PaperAtDoor;
            // Fiş basılınca kapı bu vardiya kapanır: lambası yansa da oyuncu adaylara değil, sıradaki işe (fişe) çağrılır. İkinci ışık yok, yalnız satır
            if (!paper && Sim.Board is { Printed: true })
                return job == DeskJob.None ? Silent : new Call { Code = (int)job, Line = DeskJobFinder.Line(job), Quiet = DeskJobFinder.Known(Sim, job) };
            var call = new Call
            {
                Code = send ? SendCode : paper ? PaperCode : ApplicantCode, Line = DeskJobFinder.DoorLine(send, paper),
                Quiet = paper ? DeskJobFinder.KnowsPapers(Sim) : DeskJobFinder.KnowsApplicants(Sim),
            };
            if (pose == SiginakPose.Desk) call.Spot = CueSpot.DoorKey;
            else if (send && pose is SiginakPose.Door or SiginakPose.DocRead) call.Spot = CueSpot.DrawerSwitch;
            else if (paper && pose == SiginakPose.Door) call.Spot = CueSpot.Drawer;
            else if (pose != SiginakPose.Map && pose != SiginakPose.Shelf) return Silent;
            return call;
        }

        /// <summary>
        /// Panodaki nesne: önce boş yuva (ihtiyaç), <c>deskCue.needS</c> sonra kancadaki defter, açılınca tarif; yarım emirde depodaki malzeme. O an
        /// çizilmeyen nesne yerine formun ya da kadronun kendi çerçevesi.
        /// </summary>
        CueSpot OnBoard(CueSpot spot, float dt)
        {
            if (spot != CueSpot.ArmorSlot) needShown = 0;
            else if (RecipeOpen) spot = CueSpot.Recipe;
            else if ((needShown += dt) > SiginakTheme.Active.NumberOf("deskCue.needS", 4) && BoardCue.ArmorRecipe(Book) is >= 0 and var at)
            {
                spot = CueSpot.Book;
                // Defter kapalıyken sayfası seçilir: açılınca zırh tarifi karşıda
                if (Book.State == BookState.Closed && Book.Spread != at / 2) Book.SetSpread(at / 2);
            }
            if (spot == CueSpot.Order && BoardCue.MissingMaterial(Sim) != null) spot = CueSpot.Material;
            if (!BoardCue.Moves(spot)) return spot;
            if (BoardCue.Find(spot, Sim, board != null ? board.Board3D : null, out target)) return spot;
            return spot == CueSpot.Material ? CueSpot.Order : CueSpot.None;
        }

        /// <summary>İşareti <paramref name="dt"/> saniye ilerletir (<c>Update</c> gerçek zamanla; testler doğrudan). Uzun kare duruş sayılmaz.</summary>
        internal void Advance(float dt, bool touched)
        {
            Find();
            var sim = Sim;
            var theme = SiginakTheme.Active;
            dt = Mathf.Min(dt, 0.1f);
            var call = theme == null ? Silent : Choose(dt);
            if (!call.Blocked && call.Code > 0 && !OtherLamp && Tell(theme, dt))
            {
                needShown = 0; // boş yuvanın süresi haberden sonra başlar
                return;
            }
            clock.Step(new CueClock.Frame
            {
                Spot = (int)call.Spot, Blocked = call.Blocked, Active = touched, Dt = dt, Topic = call.Blocked ? null : Topic(sim.S.Day, call.Code), Quiet = call.Quiet,
            }, CueClock.Timing.From(theme));
            Show(call.Spot, clock.Level);
            if (clock.Nudge) NudgeSpot(clock.FirstNudge);
            if (!clock.Line) return;
            if (call.Line != null && telex != null) telex.Post(surface.Shift, Loc.T("BEKLEYEN İŞ"), call.Line, TelexKind.Info);
            // Ders ısrar etmez: satırı da yanıtsız kaldıysa bu vardiya sıra asıl işe döner
            if (call.Code > 0 && DeskJobFinder.Lesson(job)) { passed.Add(job); seenCommands = -1; }
        }

        /// <summary>Panonun bir kerelik haberi: bakışa gelince <c>deskCue.newsS</c> boyunca o yanar, sonra iş işareti sürer.</summary>
        bool Tell(SiginakTheme theme, float dt)
        {
            var spot = news.Spot(rig.Current);
            if (spot == CueSpot.TracedPerson && !BoardCue.Find(spot, Sim, board != null ? board.Board3D : null, out target)) spot = CueSpot.None;
            if (spot == CueSpot.None || newsSpot != spot) newsShown = 0;
            newsSpot = spot;
            if (spot == CueSpot.None) return false;
            if (rig.InTransition)
            {
                // Kamera daha yolda: ışık da ses de varınca (sesin yanı o andaki görüntüden)
                clock.Step(new CueClock.Frame { Blocked = true }, default);
                Show(CueSpot.None, 0);
                return true;
            }
            if (newsShown <= 0) CueSound.Play(spot, theme, PanOf(spot)); // iş değil haber: ışıkla birlikte bir kez
            newsShown += dt;
            float seconds = Mathf.Max(0.1f, theme.NumberOf("deskCue.newsS", 5));
            if (newsShown >= seconds) { news.Seen(spot); newsShown = 0; return false; }
            clock.Step(new CueClock.Frame { Blocked = true }, default);
            float ends = Mathf.Clamp01(Mathf.Min(newsShown, seconds - newsShown) / Mathf.Max(0.01f, theme.NumberOf("deskCue.fadeS", 0.5f)));
            Show(spot, ends * Mathf.Lerp(theme.NumberOf("deskCue.low", 0.25f), 1, 0.5f - 0.5f * Mathf.Cos(newsShown * 2 * Mathf.PI)));
            return true;
        }

        CueSpot newsSpot;

        /// <summary>Yalnız <paramref name="spot"/> yanar; öbür kanalların hepsi söner.</summary>
        void Show(CueSpot spot, float level)
        {
            Spot = level > 0 ? spot : CueSpot.None;
            if (shaken != null && Spot == CueSpot.None) EndShake();
            if (map != null) map.ShowCue(spot, level);
            if (rail != null && rail.Count > StationKeyRail.Desk)
            {
                rail[StationKeyRail.Shelter].SetCue(spot == CueSpot.ShelterKey ? level : 0);
                rail[StationKeyRail.Desk].SetCue(spot == CueSpot.DeskKey ? level : 0);
            }
            foreach (var a in anchors) if (a.glow != null) a.glow.SetLevel(a.spot == spot ? level : 0);
            if (boardFrame != null)
            {
                bool moves = level > 0 && BoardCue.Moves(spot);
                if (moves) boardFrame.Place(target.Centre, target.Rotation, target.SizeMm, target.Fill, target.FramePx, 1000 * MetresPerPx(target.Centre), target.Order, spot is CueSpot.Material or CueSpot.DevelopSlot);
                boardFrame.SetLevel(moves ? level : 0);
            }
            ShowPaper(shelterEvent != null ? shelterEvent.View : null, spot, level);
            ShowPaper(serverReward != null ? serverReward.View : null, spot, level);
            ShowOutline(spot == CueSpot.Cover ? cover : spot == CueSpot.Lever ? lever : null, level);
            if (lamp == null) return;
            int at = level > 0 ? AnchorOf(spot) : -1;
            // Kendi çerçevesi olan parça ile kendi lambası zaten yanan nesne (çekmece, kol: ölçek 0) ortak ışığı istemez
            if (at >= 0 && (anchors[at].glow != null || anchors[at].scale <= 0)) at = -1;
            if (at >= 0)
            {
                var t = SiginakTheme.Active;
                lamp.transform.position = anchors[at].point.position;
                lamp.color = t.ColorOf("deskCue.color");
                lamp.range = t.NumberOf("deskCue.lightRange", 0.8f);
                lamp.intensity = level * t.NumberOf("deskCue.lightIntensity", 0.35f) * anchors[at].scale;
            }
            if (lamp.enabled != at >= 0) lamp.enabled = at >= 0;
        }

        readonly List<CueOutline.Root> outlined = new List<CueOutline.Root>(1);

        void ShowOutline(Renderer part, float level)
        {
            if (outline == null) return;
            outlined.Clear();
            var t = SiginakTheme.Active;
            if (part == null || level <= 0 || t == null) { outline.Show(outlined, default, default, 0, 0); return; }
            outlined.Add(new CueOutline.Root(part, t.NumberOf("deskCue.coverBlend", 0.3f)));
            outline.Show(outlined, t.ColorOf("deskCue.worldColor") * t.NumberOf("deskCue.worldGain", 1), t.ColorOf("deskCue.color"), t.NumberOf("deskCue.coverOutlinePx", 3) * MetresPerPx(part.bounds.center), level);
        }

        /// <summary>O uzaklıkta bir ekran pikselinin (1080p) dünyadaki boyu.</summary>
        float MetresPerPx(Vector3 at)
        {
            var view = rig != null ? rig.View : null;
            return view == null ? 0.001f : 2 * Vector3.Dot(at - view.transform.position, view.transform.forward) * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad / 2) / 1080;
        }

        static void ShowPaper(ShelterEventPaperView paper, CueSpot spot, float level)
        {
            if (paper == null || paper.Face == null) return;
            bool on = (spot == CueSpot.PaperRows || spot == CueSpot.PaperConfirm) && Held(paper);
            paper.Face.ShowCue(on ? level : 0, spot == CueSpot.PaperConfirm);
        }

        int AnchorOf(CueSpot spot)
        {
            for (int i = 0; i < anchors.Length; i++) if (anchors[i].spot == spot && anchors[i].point != null) return i;
            return -1;
        }

        void Shake(CueSpot spot)
        {
            EndShake();
            int at = AnchorOf(spot);
            var part = BoardCue.Moves(spot) ? target.Shake : at < 0 ? null : anchors[at].shake;
            if (part == null) { if (BoardCue.Moves(spot) && boardFrame != null) boardFrame.Nudge(); return; }
            shaken = part;
            shakeRest = shakeWritten = shaken.localPosition;
            shakeAt = Time.unscaledTime;
        }

        void EndShake()
        {
            if (shaken != null && shaken.localPosition == shakeWritten) shaken.localPosition = shakeRest;
            shaken = null;
        }

        void LateUpdate()
        {
            if (shaken == null) return;
            if (shaken.localPosition != shakeWritten) shakeRest = shaken.localPosition;
            float w = CueShake.Wave(Time.unscaledTime - shakeAt, out bool done);
            if (done) { EndShake(); return; }
            var up = shaken.parent != null ? shaken.parent.InverseTransformVector(Vector3.up) : Vector3.up;
            shaken.localPosition = shakeRest + up * (w * SiginakTheme.Active.NumberOf("deskCue.boardMm", 3) / 1000f);
            shakeWritten = shaken.localPosition;
        }

        /// <summary>Nesne kımıldar; duruşun ilk kımıldayışında kendi sesi de çıkar (<see cref="CueSound"/>).</summary>
        void NudgeSpot(bool sound)
        {
            var spot = Spot != CueSpot.None ? Spot : (CueSpot)clock.Spot;
            switch (spot)
            {
                case CueSpot.Drawer: return; // PassDrawer tablayı kendi sesiyle kımıldatır
                case CueSpot.Region:
                case CueSpot.Candidates:
                case CueSpot.SlipAction:
                case CueSpot.SquadAction:
                case CueSpot.FrontAction: map.NudgeCue(spot); break;
                case CueSpot.ShelterKey: rail[StationKeyRail.Shelter].Bounce(); break;
                case CueSpot.DeskKey: rail[StationKeyRail.Desk].Bounce(); break;
                case CueSpot.DoorKey: rail[StationKeyRail.Door].Bounce(); rail[StationKeyRail.Door].Nudge(); break;
                case CueSpot.Cover: shiftSwitch.Rattle(); break;
                case CueSpot.Receipt: receipt.Rattle(); break;
                case CueSpot.Order:
                case CueSpot.Crew:
                case CueSpot.ArmorSlot:
                case CueSpot.Material:
                case CueSpot.Plate:
                case CueSpot.WatchPocket:
                case CueSpot.DevelopSlot:
                case CueSpot.BackPlate:
                case CueSpot.Book:
                case CueSpot.DrawerSwitch: Shake(spot); break;
                case CueSpot.Recipe: boardFrame.Nudge(); break;
            }
            if (sound) CueSound.Play(spot, SiginakTheme.Active, PanOf(spot));
        }

        /// <summary>Sesin yanı: çapası ya da panoda yeri olan nesnede ekrandaki yatay yeri; haritada ve eldeki kâğıtta ortası.</summary>
        float PanOf(CueSpot spot)
        {
            int at = AnchorOf(spot);
            return at >= 0 ? Sfx.PanOf(rig.View, anchors[at].point.position) : BoardCue.Moves(spot) ? Sfx.PanOf(rig.View, target.Centre) : 0;
        }
    }
}
