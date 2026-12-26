using System;
using Corrigible.Core;
using Corrigible.Game;
using Corrigible.Game.Audio;
using UnityEngine;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Kapının yanındaki çift taraflı belge çekmecesinin köprüsü (Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md §A). Dışarıdan gelen
    /// iki belge (olay tutanağı <see cref="SiginakShelterEvent"/>, sunucu ödülü <see cref="SiginakServerReward"/>) çekmecenin tablasına
    /// konur; bu bileşen çekmeceyi, ışığını ve kolunu onların durumuna göre sürer:
    /// <list type="bullet">
    /// <item>Gelen belge tablada (<see cref="ShelterEventPaperView.AtDoor"/>): camı amber, nabızla yanar. Çekmecenin önüne (ya da
    /// kola) tık çekmeceyi açar ya da kapar; açıkken tabladaki belgeye tık onu ele getirir (<see cref="ShelterEventPaperView.DoorOpen"/>).
    /// Esc ile bırakılan belge tablaya döner.</item>
    /// <item>Karar verilen belge tabladadır (<see cref="ShelterEventPaperView.InOutbox"/>): kolun okları yeşil akar. Kola ya da çekmecenin önüne tık
    /// çekmeceyi kapatır, kol iner ve belge duvarın öbür yanına geçer (<see cref="ShelterEventPaperView.Send"/>). Karar komutu KARAR'da
    /// verilmiştir; kol yalnız sunumdur (kayda girmez, Core'a dokunmaz).</item>
    /// <item>Yeni belge yalnız çekmece kapalıyken ve tablada giden belge yokken gelir (<see cref="ReadyForDelivery"/>): açık ve boşta
    /// duran çekmece dışarıdan çekilip kapanır. Vardiya dosyalanırken gönderilmemiş belge kendiliğinden gider.</item>
    /// <item>Kayıttan devamda ve yeni oyunda çekmece kapalıdır; gönderilmemiş belge kaydedilmez (karar zaten kayıtta).</item>
    /// </list>
    /// Rev6 Aşama 3 (3.15): çekmece beş durumla çizilir (<see cref="StateOf"/> → <see cref="PassDrawer.SetState"/>): boş, belge var,
    /// açık (belge eldeyken de), karar hazır, gönderiliyor.
    /// </summary>
    [DefaultExecutionOrder(-5)]
    public sealed class SiginakPassDrawer : MonoBehaviour
    {
        [SerializeField] GameController game;
        [SerializeField] PassDrawer drawer;
        [SerializeField] SiginakShelterEvent shelterEvent;
        [SerializeField] SiginakServerReward serverReward;
        [Tooltip("Vardiya dosyalanırken gönderilmemiş belge kendiliğinden gider (ShiftFiling).")]
        [SerializeField] SiginakDesk desk;
        [SerializeField] HoverTag hoverTag;

        /// <summary>Etiketler (kaynak metinler; DeskTarget gösterirken çevirir, satırlar burada çevrilir).</summary>
        static readonly string DrawerTitle = Loc.N("BELGE ÇEKMECESİ"),
            DrawerIncomingTitle = Loc.N("ÇEKMECE · BELGE VAR"),
            DrawerOutgoingTitle = Loc.N("ÇEKMECE · KARAR HAZIR"),
            DrawerIdleLine = Loc.N("Duvarı geçen çekmece: dışarıdan gelen belgeler buraya konur."),
            DrawerIncomingLine = Loc.N("Dışarıdan bir belge geldi: çekmeceyi aç, belgeyi al."),
            DrawerOpenLine = Loc.N("Belgeye tıkla ya da çekmeceyi kapat."),
            DrawerOutgoingLine = Loc.N("Karar çekmecede. Kolu indir, dışarıya gitsin."),
            SwitchTitle = Loc.N("KOL · DIŞARIYA BİLDİR"),
            SwitchReadyLine = Loc.N("İndirince çekmece kapanır, belge duvarın öbür yanına geçer."),
            SwitchOpenLine = Loc.N("İndirince çekmece kapanır."),
            SwitchClosedLine = Loc.N("Kaldırınca çekmece açılır.");

        GameRecord shownOf;
        bool sending;

        Simulation Sim => game != null ? game.Sim : null;
        ShelterEventPaperView EventView => shelterEvent != null && shelterEvent.isActiveAndEnabled ? shelterEvent.View : null;
        ShelterEventPaperView RewardView => serverReward != null && serverReward.isActiveAndEnabled ? serverReward.View : null;

        public PassDrawer Drawer => drawer;
        /// <summary>Tablada okunmayı bekleyen belge var (ya da oraya iniyor).</summary>
        public bool Incoming => Waiting(EventView) || Waiting(RewardView);
        /// <summary>Tablada karara bağlanmış, kolu bekleyen belge var (ya da oraya iniyor).</summary>
        public bool Outgoing => Out(EventView) || Out(RewardView);
        /// <summary>Kol indi, çekmece kapanıyor: kapanınca belge gider.</summary>
        public bool Sending => sending;
        /// <summary>Çekmece kapalı, duruyor ve tablada giden belge yok: yeni belge konabilir.</summary>
        public bool ReadyForDelivery => drawer == null || !sending && !Outgoing && drawer.FullyClosed;
        /// <summary>Belge gönderildi (kolla, çekmecenin önüyle ya da dosyalanırken kendiliğinden; testler).</summary>
        public event Action Sent;

        static bool Waiting(ShelterEventPaperView v) => v != null && v.Data != null && v.AtDoor;
        static bool Out(ShelterEventPaperView v) => v != null && v.InOutbox;

        void OnEnable()
        {
            if (drawer != null)
            {
                drawer.DrawerClicked += ClickDrawer;
                drawer.SwitchClicked += ClickSwitch;
                drawer.Sound += Play;
                if (hoverTag != null)
                {
                    if (drawer.DrawerTarget != null && drawer.DrawerTarget.Tag == null) drawer.DrawerTarget.Tag = hoverTag;
                    if (drawer.BoxTarget != null && drawer.BoxTarget.Tag == null) drawer.BoxTarget.Tag = hoverTag;
                    if (drawer.SwitchTarget != null && drawer.SwitchTarget.Tag == null) drawer.SwitchTarget.Tag = hoverTag;
                }
            }
            // Oda baskından dönüp yeniden açılınca aynı kaydın sunumu sürer; başka kayıtta çekmece kapalı açılır
            if (Sim == null || !ReferenceEquals(Sim.Record, shownOf)) ResetDrawer();
        }

        void OnDisable()
        {
            if (drawer == null) return;
            drawer.DrawerClicked -= ClickDrawer;
            drawer.SwitchClicked -= ClickSwitch;
            drawer.Sound -= Play;
        }

        /// <summary>Kayıttan devam ve yeni oyun: çekmece animasyonsuz kapalı, kol aşağıda.</summary>
        public void ResetDrawer()
        {
            shownOf = Sim?.Record;
            sending = false;
            if (drawer != null) drawer.SetOpenNow(false);
        }

        /// <summary>
        /// Yeni belgenin gelişi (köprülerin Flush'ı sorar): çekmece hazırsa true. Açık ve boşta duran çekmece dışarıdan çekilip kapanır
        /// (kapanınca sonraki sorgu true döner); tablada giden belge varken ya da gönderilirken false.
        /// </summary>
        public bool RequestDelivery()
        {
            if (drawer == null) return true;
            // Fiş dosyalanırken kapı vurmaz; kapanışın açtığı olay sırada bekleyen ödülün önüne geçer
            if (desk != null && desk.ShiftFiling) return false;
            if (ReadyForDelivery) return true;
            if (!sending && !Outgoing && drawer.IsOpen && !InHand() && !PaperMoving) drawer.Close();
            return false;
        }

        bool PaperMoving => EventView != null && EventView.Moving || RewardView != null && RewardView.Moving;

        bool InHand() => EventView != null && EventView.InHand || RewardView != null && RewardView.InHand;

        /// <summary>Çekmecenin önüne (ya da kutusuna) tık.</summary>
        public void ClickDrawer() => Toggle(false);

        /// <summary>Kola tık: çekmeceye bağlı olduğu için aynı hareket, yalnız kapanışın sesi başka.</summary>
        public void ClickSwitch() => Toggle(true);

        /// <summary>
        /// Kapalı çekmece açılır, açık çekmece kapanır; tablada karara bağlanmış ve yerine oturmuş belge varsa kapanınca gider.
        /// Gönderilirken ve tabladaki kâğıt hareket ederken bir şey olmaz (kâğıdın hedefi tablanın o anki dünya pozudur).
        /// </summary>
        void Toggle(bool byLever)
        {
            if (drawer == null || sending || drawer.Pulling || PaperMoving) return;
            if (!drawer.IsOpen) { drawer.Open(); return; }
            sending = Settled(EventView) || Settled(RewardView);
            drawer.Close(byLever, sending);
        }

        static bool Settled(ShelterEventPaperView v) => v != null && v.State == ShelterEventPaperView.Where.Outbox;

        /// <summary>Tabladaki karara bağlı belgeler hemen gider (çekmece kapanınca; dosyalanırken kendiliğinden). Gittiyse true.</summary>
        public bool SendNow()
        {
            bool any = false;
            if (EventView != null && EventView.Send()) any = true;
            if (RewardView != null && RewardView.Send()) any = true;
            sending = false;
            if (any) { Sfx.Play(Cue.PaperSlide, .7f); Sent?.Invoke(); }
            return any;
        }

        void Update()
        {
            if (drawer == null) return;
            if (Sim != null && !ReferenceEquals(Sim.Record, shownOf)) ResetDrawer();
            // Kol indi: çekmece kapanınca belge duvarın öbür yanına geçer
            if (sending && drawer.FullyClosed) SendNow();
            // Vardiya dosyalanırken gönderilmemiş belge kendiliğinden gider (yeni olayın tutanağı ancak bundan sonra gelir)
            if (!sending && desk != null && desk.ShiftFiling && (Settled(EventView) || Settled(RewardView)))
            {
                SendNow();
                if (drawer.IsOpen) drawer.SetOpenNow(false);
            }
        }

        void LateUpdate()
        {
            if (drawer == null) return;
            bool open = drawer.FullyOpen;
            if (EventView != null) EventView.DoorOpen = open;
            if (RewardView != null) RewardView.DoorOpen = open;
            bool outgoing = Outgoing, incoming = Incoming;
            drawer.SetState(StateOf(sending || drawer.Pulling, outgoing, incoming || drawer.IsOpen && InHand(), drawer.IsOpen));
            drawer.CanNudge = desk != null && desk.AtDoorIdle;
            string title = outgoing ? DrawerOutgoingTitle : incoming ? DrawerIncomingTitle : DrawerTitle;
            string line = Loc.T(outgoing ? DrawerOutgoingLine : incoming ? drawer.IsOpen ? DrawerOpenLine : DrawerIncomingLine : DrawerIdleLine);
            Label(drawer.DrawerTarget, title, line);
            Label(drawer.BoxTarget, title, line);
            Label(drawer.SwitchTarget, SwitchTitle, Loc.T(outgoing ? SwitchReadyLine : drawer.IsOpen ? SwitchOpenLine : SwitchClosedLine));
        }

        static void Label(DeskTarget target, string title, string line)
        {
            if (target == null) return;
            target.TitleOverride = title;
            target.LineOverride = line;
        }

        /// <summary>
        /// Beş durum (Rev6 TABLOLAR Durum-oda): gönderiliyor (çekmece kapanıyor) &gt; karar hazır &gt; belge var (kapalı: nabız / açık:
        /// sabit) &gt; boş.
        /// </summary>
        public static DocDrawerState StateOf(bool sendingNow, bool outgoing, bool incoming, bool open) =>
            sendingNow ? DocDrawerState.Sending
            : outgoing ? DocDrawerState.DecisionReady
            : incoming ? (open ? DocDrawerState.Open : DocDrawerState.DocWaiting)
            : DocDrawerState.Empty;

        void Play(PassDrawerSound sound)
        {
            // Bekleyen belgenin kımıldayışı işaret sesidir: kısık (deskCue.sound.drawer)
            if (sound == PassDrawerSound.Nudge) CueSound.Play(CueSpot.Drawer, SiginakTheme.Active, desk != null ? desk.PanOf(drawer.transform.position) : 0);
            else Sfx.Play(CueOf(sound));
        }

        /// <summary>Çekmecenin ses olayı → var olan cue (yeni klip yok).</summary>
        public static Cue CueOf(PassDrawerSound sound) => sound switch
        {
            PassDrawerSound.Open => Cue.AdmissionDrawer,
            PassDrawerSound.Close => Cue.AdmissionDrawer,
            PassDrawerSound.Switch => Cue.SwitchClack,
            PassDrawerSound.Nudge => Cue.AdmissionDrawer,
            _ => throw new ArgumentOutOfRangeException(nameof(sound), sound, null),
        };
    }
}
