using Corrigible.Game.Audio;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Harekât sonu raporunun oda bağlantısı (Revizyon 2 · S8): rapor açılınca kamera harita pozuna geçer (0,6 s) ve kilitlenir,
    /// damgada ses çalar (kazanınca uzun zil, kaybedince boğuk “tak”); rapor kapanınca (yeniden başla) kilit kalkar. MENÜYE DÖN
    /// (Rev6 S34) dolabın menüye dönüş yolunu kullanır (<see cref="SiginakCabinet.ReturnToMenu"/>: kayıt, karartma, menü sahnesi; kilit
    /// açılmaz, sahne yükleniyor). İçeriği <see cref="DeskPresenter"/> bağlar (<see cref="FinalReportBuilder"/>).
    /// </summary>
    public sealed class SiginakFinal : MonoBehaviour
    {
        [SerializeField] FinalReportView report;
        [SerializeField] SiginakCameraRig rig;
        [Tooltip("S34: son raporun MENÜYE DÖN'ü dolabın menüye dönüş yolunu kullanır (karartma, sahne).")]
        [SerializeField] SiginakCabinet cabinet;
        [SerializeField, Min(0.01f)] float cameraSeconds = 0.6f;

        void OnEnable()
        {
            report.Opened += Opened;
            report.Closed += Closed;
            report.Stamped += Stamped;
            report.MenuClicked += Menu;
        }

        void OnDisable()
        {
            report.Opened -= Opened;
            report.Closed -= Closed;
            report.Stamped -= Stamped;
            report.MenuClicked -= Menu;
        }

        void Menu() { if (cabinet != null) cabinet.ReturnToMenu(); }

        void Opened()
        {
            rig.Locked = true;
            rig.Focus(SiginakPose.Map, cameraSeconds);
        }

        void Closed() => rig.Locked = false;

        /// <summary>Damga sesi: kazanınca uzun zil, kayıpta boğuk "tak" (KOS aşama 6).</summary>
        static void Stamped(FinalOutcome outcome)
        {
            if (outcome == FinalOutcome.Won) Sfx.Play(Cue.FinalBell, 0.9f);
            else Sfx.Play(Cue.StampHeavy, 0.9f);
        }

        /// <summary>Tab ya da ←/→: alt yarıda HAREKÂT ↔ SİCİL (KOS aşama 6).</summary>
        void Update()
        {
            if (report == null || !report.IsOpen || !report.HasRecord) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.tabKey.wasPressedThisFrame) report.TogglePage();
            else if (kb.leftArrowKey.wasPressedThisFrame) report.ShowPage(0);
            else if (kb.rightArrowKey.wasPressedThisFrame) report.ShowPage(1);
        }
    }
}
