using UnityEngine;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Rev6 K8D (Aşama 3 · 3.18): kapıdan gelen belge (olay tutanağı, sunucu ödülü) ele alınınca kamera çekmeceye bakan okuma pozuna
    /// (<see cref="SiginakPose.DocRead"/>) geçer, kâğıt ekranın solunda durur (<c>shelterEvent.hand.k8d.centre</c>,
    /// <c>shelterEvent.hand.k8d.heightFraction</c> ve Ek 4 · E3 9b'nin <c>shelterEvent.hand.k8d.rollDeg</c>'i,
    /// <see cref="ShelterEventPaperView.SetHandLayout"/>); kâğıt elden çıkınca (bırakma,
    /// gizlenme) kamera geldiği poza döner. Karara bağlanan kâğıt tablaya inerken kamera K8D'de, kolun yanında kalır; kol inip belge
    /// gidince döner (25 Aralık 2026). Oyuncu bu sırada Esc, sağ tık ya da başka istasyonla ayrılırsa bırakır. Yalnız K8 ailesinden girilir (EVRAK tepsisinden alınan kâğıt o anki kamerada
    /// okunur); poz sahnede yoksa hiçbir şey yapmaz (eski davranış: el pozu o anki kameradan). İki belge köprüsü
    /// (<see cref="SiginakShelterEvent"/>, <see cref="SiginakServerReward"/>) birer örnek tutar; MonoBehaviour değildir, komut yazmaz.
    /// </summary>
    public sealed class DocReadFocus
    {
        SiginakPose back = SiginakPose.Door;

        /// <summary>Kamera bu örneğin isteğiyle K8D'de (ya da oraya gidiyor).</summary>
        public bool Active { get; private set; }

        /// <summary>Kâğıt ele geldi: K8 ailesindeyse ve DocRead yuvası varsa kâğıdı sola alır, kamerayı K8D'ye götürür.</summary>
        public void Enter(SiginakCameraRig rig, ShelterEventPaperView view)
        {
            if (Active || rig == null || view == null) return;
            if (!SiginakAdmission.InFamily(rig.Current) || !rig.TryGetPose(SiginakPose.DocRead, out _)) return;
            back = rig.Current == SiginakPose.DocRead ? SiginakPose.Door : rig.Current;
            view.SetHandLayout(Centre, Fraction, Roll);
            rig.Focus(SiginakPose.DocRead);
            Active = true;
        }

        /// <summary>
        /// Her kare: kâğıt artık elde değilse (ToHand, Hand ve Stamping dışı) çıkar. Karara bağlanıp tablaya giden kâğıtta
        /// (<see cref="ShelterEventPaperView.InOutbox"/>) yalnız el yerleşimi sıfırlanır; oyuncu pozdan ayrılana dek kamera kalır.
        /// </summary>
        public void Sync(SiginakCameraRig rig, ShelterEventPaperView view)
        {
            if (!Active || view != null && view.InHand) return;
            if (view != null && view.InOutbox && rig != null && rig.Current == SiginakPose.DocRead) { view.ResetHandLayout(); return; }
            Leave(rig, view, false);
        }

        /// <summary>Okumadan çıkar: el yerleşimi varsayılana döner, kamera hâlâ K8D'deyse geldiği poza (<paramref name="instant"/>: hemen).</summary>
        public void Leave(SiginakCameraRig rig, ShelterEventPaperView view, bool instant)
        {
            if (!Active) return;
            Active = false;
            if (view != null) view.ResetHandLayout();
            if (rig != null && rig.Current == SiginakPose.DocRead)
            {
                if (instant) rig.Snap(back);
                else rig.Focus(back);
            }
        }

        /// <summary>Kâğıdın K8D'deki merkezi (görüntü kesri, x sağa, y yukarı).</summary>
        public static Vector2 Centre
        {
            get
            {
                var t = SiginakTheme.Active;
                return t != null && t.TryNumber("shelterEvent.hand.k8d.centre[0]", out _) ? t.Vector2Of("shelterEvent.hand.k8d.centre") : new Vector2(0.30f, 0.63f);
            }
        }

        /// <summary>Kâğıdın K8D'deki yüksekliği (ekran kesri); <see cref="ShelterEventPaperFace.PxPerMm"/> aynı tokenı okur.</summary>
        public static float Fraction => SiginakTheme.Active != null ? SiginakTheme.Active.NumberOf("shelterEvent.hand.k8d.heightFraction", 0.62f) : 0.62f;

        /// <summary>Ek 4 · E3 9b (K34): kâğıdın K8D'deki eğimi (derece; + saat yönünün tersi). Yoksa genel el eğimi (−1,5).</summary>
        public static float Roll => SiginakTheme.Active != null ? SiginakTheme.Active.NumberOf("shelterEvent.hand.k8d.rollDeg", -1.5f) : -1.5f;
    }
}
