using System;
using Corrigible.Core;
using Corrigible.Game;
using Corrigible.Game.Audio;
using Corrigible.Game.Raid;
using UnityEngine;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Son şalterin oda bağlantısı (KOS aşama 6; Docs/KABUL-OLAYLAR-VE-SONLAR-TASARIMI.md §4, §7). Arka duvardaki kapaklı şalter
    /// (<see cref="ShiftSwitch"/>, R19 kipi, <c>lastSwitch</c> açıları) iki adımla çekilir: 1. tık kapağı kaldırır (kamera KLS pozuna
    /// geçer, teleks hattın bedelini söyler), 2. tık kolu indirir; kilit yeniden sınanır ve BAĞLANTI EMRİ kâğıdı masaya düşer.
    /// Onay kâğıttaki DAMGALA düğmesine fare tıkıdır (Enter bağlı değil: geri alınmaz karar); damga inince komut
    /// <c>GameController.ExecuteBoardCommand(s =&gt; s.PullLastSwitch())</c> ile gider, başarılıysa ışıklar bir an söner ve teleks
    /// Mars'tan son YZ'nin satırını basar (Mars finali, Docs/MARS-FINALI-TASARIMI.md §2).
    /// Damgadan önce Esc ya da sürüklemesiz sağ tık vazgeçer: kâğıt kalkar, kol yukarı, kapak kapanır, komut yazılmaz.
    /// <para>
    /// Kilit (<see cref="LastSwitchViewBuilder.Lock"/>): harekât bitti, baskın, final sürüyor, rehber sürüyor, belge açık, masa meşgul,
    /// Core'un gerekçesi (on iki bölge özgür değil). Kilitliyken KİLİTLİ bandı görünür, lamba söner, tık yalnız titretir. Simülasyonu yalnız okur; tek komutu
    /// <c>last_switch</c>. Kâğıdın ve kolun durumu kayda girmez (kayıttan devamda kol yukarıda, kâğıt kapalı).
    /// </para>
    /// <para>
    /// Ek 4 · E4 4b: bant, mühür, lamba ve asma kilit <see cref="LastSwitchLook"/>'tadır; köprü her karede <c>MarsOpen</c>,
    /// <c>AllRegionsFree</c>, bekleyen kararı (<see cref="LastSwitchViewBuilder.DecisionPending"/>), şalterin evresini ve damgayı verir.
    /// Finalde kol inik kalır (<see cref="ShiftSwitch.SetFinal"/>; Ek4-S12); kayıttan yüklenince duruş sim'den türer.
    /// </para>
    /// </summary>
    public sealed class SiginakLastSwitch : MonoBehaviour
    {
        [SerializeField] GameController game;
        [SerializeField] LiberationDeskView surface;
        [SerializeField] SiginakCameraRig rig;
        [SerializeField] ShiftSwitch lastSwitch;
        [SerializeField] LastSwitchPlate plate;
        [Tooltip("Ek 4 · E4 4b: bant, mühür, lamba camı ve asma kilit (Ek 3 modeli).")]
        [SerializeField] LastSwitchLook look;
        [Tooltip("BAĞLANTI EMRİ: emir belgesinin dosyasız kopyası (SiginakHud/Withdrawal order).")]
        [SerializeField] BriefingView order;
        [SerializeField] TelexFeed telex;
        [Header("Kilit kaynakları")]
        [SerializeField] SiginakTutorial tutorial;
        [SerializeField] SiginakShiftClose shiftClose;
        [SerializeField] SiginakShelterEvent shelterEvent;
        [SerializeField] SiginakAdmission admission;
        [SerializeField] SiginakBriefing briefing;

        enum Step { Idle, Pending, Open, Stamping }
        Step step;
        float orderAt, deniedUntil;
        string lastDenied;

        Simulation Sim => game != null ? game.Sim : null;

        /// <summary>Kol inik (emir bekleniyor), kâğıt açık ya da damga basılıyor: masa kilitli (LiberationDeskView.InputBlocked).</summary>
        public bool Busy => step != Step.Idle;
        /// <summary>Emir kâğıdı açık (damgadan önce).</summary>
        public bool OrderOpen => step == Step.Open || step == Step.Stamping;
        public ShiftSwitch Switch => lastSwitch;
        public LastSwitchPlate Plate => plate;
        public LastSwitchLook Look => look;
        public BriefingView Order => order;
        /// <summary>Son kilidin kısa nedeni (yoksa null; testler).</summary>
        public string LockPlate { get; private set; }
        /// <summary>Teleks satırı basıldı (durum, ileti; testler).</summary>
        public event Action<string, string> TelexLine;
        /// <summary>Komut sonucu (testler).</summary>
        public event Action<ActResult> Pulled;

        static float DeniedRepeatS => SiginakTheme.Active != null ? SiginakTheme.Active.NumberOf("motion.lastSwitch.deniedRepeatS", 3f) : 3f;
        static float OrderDelayS => SiginakTheme.Active != null ? SiginakTheme.Active.NumberOf("motion.lastSwitch.orderDelayS", 0.4f) : 0.4f;

        void OnEnable()
        {
            if (lastSwitch != null)
            {
                lastSwitch.Armed += Armed;
                lastSwitch.Thrown += Thrown;
                lastSwitch.Cancelled += CoverClosed;
                lastSwitch.Denied += Denied;
                lastSwitch.Sound += Play;
            }
            if (order != null) order.ActionClicked += StampClicked;
            if (rig != null) rig.BackClicked += Back;
            if (game != null) { game.NewGameStarted += Reset; game.GameLoaded += Reset; }
            DeskLoc.Instance.Changed += Relabel;
        }

        void OnDisable()
        {
            if (lastSwitch != null)
            {
                lastSwitch.Armed -= Armed;
                lastSwitch.Thrown -= Thrown;
                lastSwitch.Cancelled -= CoverClosed;
                lastSwitch.Denied -= Denied;
                lastSwitch.Sound -= Play;
            }
            if (order != null) order.ActionClicked -= StampClicked;
            if (rig != null) rig.BackClicked -= Back;
            if (game != null) { game.NewGameStarted -= Reset; game.GameLoaded -= Reset; }
            DeskLoc.Instance.Changed -= Relabel;
        }

        /// <summary>Kilidin anlık girdileri (sunumun durumu).</summary>
        LastSwitchViewBuilder.LockInputs Inputs() => new LastSwitchViewBuilder.LockInputs
        {
            RaidLoaded = RaidLauncher.IsRaidLoaded,
            Tutorial = tutorial != null && tutorial.isActiveAndEnabled && tutorial.Active,
            Story = game != null && game.StoryHold || briefing != null && briefing.Busy,
            DeskBusy = shiftClose != null && shiftClose.Busy || shelterEvent != null && shelterEvent.isActiveAndEnabled && shelterEvent.Busy ||
                admission != null && admission.isActiveAndEnabled && admission.Busy ||
                FinalReportView.Instance != null && FinalReportView.Instance.IsOpen ||
                SettingsCabinet.Instance != null && SettingsCabinet.Instance.IsOpen,
        };

        void Update()
        {
            var sim = Sim;
            if (lastSwitch == null) return;
            if (sim?.Board == null)
            {
                // Eski oda yolunda son şalter yok
                lastSwitch.SetDisabled(true, Loc.T("Bu kayıtta son şalter yok."), Loc.T("mühürlü"));
                ShowPlate(sim);
                ShowLook(sim);
                return;
            }
            if (step == Step.Idle)
            {
                var (lockPlate, lockLine) = LastSwitchViewBuilder.Lock(sim, Inputs());
                LockPlate = lockPlate;
                lastSwitch.SetDisabled(lockPlate != null, lockLine, lockPlate);
            }
            if (step == Step.Pending && Time.unscaledTime >= orderAt) OpenOrder();
            ShowPlate(sim);
            ShowLook(sim);
        }

        /// <summary>
        /// Ek 4 · E4 4b: final duruşu (kol inik) ve görünüş (bant, mühür, lamba, asma kilit). Yalnız okur; final dışına çıkış ve kayıttan
        /// yükleme anında oturur (çekimden sonraki geçişi <see cref="Stamped"/> canlandırır).
        /// </summary>
        void ShowLook(Simulation sim)
        {
            lastSwitch.SetFinal(LastSwitchViewBuilder.HasSwitch(sim) && sim.MarsOpen, true);
            if (look == null) return;
            look.Show(LastSwitchViewBuilder.LookInputs(sim, lastSwitch.Phase, step == Step.Stamping));
        }

        void ShowPlate(Simulation sim)
        {
            if (plate == null) return;
            var (vPlate, vLine, alarm) = sim?.Board != null ? LastSwitchViewBuilder.Variant(sim) : (null, null, false);
            plate.Show(lastSwitch.Phase, lastSwitch.LockPlate, lastSwitch.LockLine, vPlate, vLine, alarm);
        }

        // ------------------------------------------------------------------ şalter

        void Armed()
        {
            var sim = Sim;
            if (sim == null) return;
            if (rig != null) rig.Focus(SiginakPose.LastSwitch);
            Post(LastSwitchViewBuilder.SwitchName, LastSwitchViewBuilder.FinalExposureRises(sim)
                ? Loc.F("çekilirse son hat açılır: her vardiya İFŞA {0} artar. Geri alınmaz.", sim.B.finalExposurePerShift)
                : Loc.T("çekilirse son hat açılır. Geri alınmaz."), TelexKind.Info);
        }

        /// <summary>Mühürlüyken tık: titremenin yanında teleks nedeni söyler ("SON ŞALTER · Şalter mühürlü: on iki bölge özgür olunca açılır (7/12).").</summary>
        void Denied()
        {
            string why = lastSwitch != null ? lastSwitch.LockLine : null;
            if (string.IsNullOrEmpty(why)) return;
            // Art arda tıklar teleksi doldurmasın: aynı neden kısa süre içinde bir kez
            if (why == lastDenied && Time.unscaledTime < deniedUntil) return;
            lastDenied = why;
            deniedUntil = Time.unscaledTime + DeniedRepeatS;
            Post(LastSwitchViewBuilder.SwitchName, why, TelexKind.Info);
        }

        void CoverClosed()
        {
            if (step == Step.Idle && rig != null && rig.Current == SiginakPose.LastSwitch) rig.Focus(SiginakPose.Desk);
        }

        void Thrown()
        {
            var sim = Sim;
            string why = sim == null ? Loc.T("Harekât bitti.") : LastSwitchViewBuilder.Lock(sim, Inputs()).line;
            if (why != null)
            {
                lastSwitch.RejectThrow();
                Post(Loc.T("YAPILAMADI"), why, TelexKind.Alarm);
                return;
            }
            lastSwitch.SetAwaitingReceipt(true);
            step = Step.Pending;
            orderAt = Time.unscaledTime + OrderDelayS;
        }

        void OpenOrder()
        {
            var sim = Sim;
            if (sim == null || order == null) { Cancel(); return; }
            if (rig != null) rig.Focus(SiginakPose.Desk);
            order.Show(LastSwitchViewBuilder.Order(sim), true);
            step = Step.Open;
            Sfx.Play(Cue.PaperSlide);
        }

        void StampClicked()
        {
            if (step != Step.Open) return;
            step = Step.Stamping;
            Sfx.Play(Cue.StampHeavy);
            order.StampReceived(Stamped);
        }

        void Stamped()
        {
            var r = game != null ? game.ExecuteBoardCommand(s => s.PullLastSwitch()) : ActResult.Fail(Loc.T("Harekât bitti."));
            Pulled?.Invoke(r);
            if (r.Ok)
            {
                Sfx.Play(Cue.PowerDown);
                if (order != null) order.Hide();
                step = Step.Idle;
                // Ek 4 · E4 4b: final duruşu kalkıştan önce; kol inik kalır, kapak kapanır (Ek4-S12)
                if (lastSwitch != null && Sim?.MarsOpen == true) lastSwitch.SetFinal(true, false);
                if (lastSwitch != null) lastSwitch.SetAwaitingReceipt(false);
                // Mars finali: hattın öbür ucundan son YZ'nin satırı
                Post(MarsText.TelexStatus, MarsText.WakeLine, TelexKind.Alarm, ai: true);
                return;
            }
            Post(Loc.T("YAPILAMADI"), r.Msg, TelexKind.Alarm);
            Cancel(false);
        }

        // ------------------------------------------------------------------ vazgeç

        /// <summary>Esc: kâğıt açıksa ya da kol inikse vazgeç, kapak açıksa kapat. Bir şey yaptıysa true.</summary>
        public bool HandleEscape()
        {
            if (step == Step.Stamping) return true;
            if (step != Step.Idle) { Cancel(); return true; }
            if (lastSwitch != null && lastSwitch.Phase == ShiftPhase.CoverUp && lastSwitch.Cancel()) return true;
            return false;
        }

        void Back(SiginakPose pose)
        {
            if (step == Step.Stamping) return;
            if (step != Step.Idle) { Cancel(); return; }
            if (pose == SiginakPose.LastSwitch)
            {
                if (lastSwitch != null && lastSwitch.Phase == ShiftPhase.CoverUp) lastSwitch.Cancel();
                else if (rig != null) rig.Focus(SiginakPose.Desk);
            }
        }

        /// <summary>Damgadan önce vazgeçiş: kâğıt kalkar, kol yukarı, kapak kapanır; komut yazılmaz.</summary>
        public void Cancel() => Cancel(true);

        void Cancel(bool notify)
        {
            bool wasOpen = OrderOpen;
            step = Step.Idle;
            if (order != null && order.gameObject.activeSelf) { order.Hide(); if (wasOpen) Sfx.Play(Cue.PaperSlide); }
            if (lastSwitch != null) lastSwitch.SetAwaitingReceipt(false);
            if (rig != null && rig.Current == SiginakPose.LastSwitch) rig.Focus(SiginakPose.Desk);
            if (notify) Post(LastSwitchViewBuilder.SwitchName, Loc.T("emir damgalanmadı; şalter geri kaldırıldı."), TelexKind.Info);
        }

        void Reset()
        {
            step = Step.Idle;
            if (order != null) order.Hide();
            if (lastSwitch != null) lastSwitch.SetAwaitingReceipt(false, true);
        }

        void Relabel()
        {
            var sim = Sim;
            if (OrderOpen && sim != null && sim.S.Ending == null && order != null) order.Bind(LastSwitchViewBuilder.Order(sim));
        }

        /// <summary>
        /// Teleks satırı; şeridin tür etiketi HAREKÂT (Rev6 S27). <paramref name="ai"/>: YZ'nin satırı (Mars finalinde LODESTAR), kırmızı.
        /// </summary>
        void Post(string status, string message, TelexKind kind, TelexTag tag = TelexTag.Harekat, bool ai = false)
        {
            if (telex != null && surface != null) telex.Post(surface.Shift, status, message, kind, tag: tag, ai: ai);
            TelexLine?.Invoke(status, message);
        }

        void Play(ShiftSound sound) => Sfx.Play(SiginakShiftClose.CueOf(sound));
    }
}
