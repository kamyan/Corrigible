using System;
using System.Collections;
using System.Collections.Generic;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using K = Corrigible.Desk.Tests.AdmissionPlayKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Belge çekmecesinin beş durumu gerçek tıklarla, Play'de (Docs/UI_Rev6/SonSalter_BelgeCekmecesi). Konvoy tutanağı kayıttan devamda
    /// çekmecede: belge var (cam amber, nabızla) → çekmecenin önüne gerçek ışınla tık: açık (tabla <c>admission.docDrawer.trayOutM</c> kadar
    /// çıkar, kol ve kapak her karede tablayla) → kâğıt alınır, karar Enter'la: karar hazır, kamera kolun yanında kalır → kola gerçek ışınla
    /// tık: gönderiliyor → kâğıt gider, çekmece kapanır, kamera K8'e döner: boş. Çekmece ve kol komut yazmaz.
    /// Fikstür yardımcıları <c>ShelterEventPlayTests</c>'ten kopyadır (o sınıfta özel).
    /// </summary>
    public sealed class DocDrawerPlayTests
    {
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            yield return ShiftPlayKit.End();
        }

        static Simulation Sim => K.Sim;
        static SiginakShelterEvent Flow => BoardPlayKit.Find<SiginakShelterEvent>();
        static ShelterEventPaperView View => Flow != null ? Flow.View : null;

        // ---------------------------------------------------------------- fikstür (ShelterEventPlayTests kopyası)

        static void Limit(Balance b, string kind, int max)
        {
            var names = new Dictionary<string, string>
            {
                { "buyuk_hirsizlik", "BigTheft" }, { "kacak", "Deserter" }, { "erzak_azaliyor", "LowRation" }, { "hirsizlik", "Theft" },
                { "agir_yarali", "Wounded" }, { "kavga", "Feud" }, { "anma", "Memorial" }, { "karartma", "Blackout" },
                { "takas", "Trade" }, { "cagri", "Call" }, { "konvoy", "Convoy" },
            };
            var field = typeof(Balance).GetField("event" + names[kind] + "Max");
            Assert.IsNotNull(field, "Balance.event" + names[kind] + "Max");
            field.SetValue(b, max);
        }

        /// <summary>Yalnız konvoy (öteki olaylar susturulur, alarm artmaz); güven eşiği 0.</summary>
        static void ConvoyOnly(Balance b)
        {
            b.shelterEventsEnabled = true;
            b.liberationAlarmPerShift = 0;
            b.desertStreak = 0;
            foreach (string kind in ShelterEventData.Ordinary) Limit(b, kind, 0);
            Limit(b, "konvoy", 9);
            b.convoyTrustAt = 0;
            b.convoyAlarm = 0;
        }

        /// <summary>Konvoy açık fikstür: aralık dolana dek kapanış.</summary>
        static Simulation ConvoyOpen()
        {
            var sim = K.FixtureGame(BoardPlayKit.DefaultSeed, ConvoyOnly);
            for (int guard = 0; sim.PendingShelterEvent == null && guard < 8; guard++) K.FixtureClose(sim);
            Assert.AreEqual("konvoy", sim.PendingShelterEvent?.Kind, "fikstür: konvoy açıldı (gün " + sim.S.Day + ")");
            return sim;
        }

        static int RowIndex(string id)
        {
            int i = Flow.Last.Rows.FindIndex(r => r.Id == id);
            Assert.GreaterOrEqual(i, 0, "satır yok: " + id);
            return i;
        }

        /// <summary>Hedefin çarpıştırıcısının ortasına giden ilk ışın hedefin kendisine düşer (gövde, lamba ya da kol yutmaz).</summary>
        static UnityEngine.EventSystems.RaycastResult HitOn(Component target, string what)
        {
            var col = target.GetComponent<Collider>();
            Assert.IsNotNull(col, what + ": çarpıştırıcı");
            var screen = BoardPlayKit.ScreenPoint(col.bounds.center);
            var hit = BoardPlayKit.FirstHit(screen);
            Assert.IsTrue(hit.gameObject == col.gameObject, what + ": ilk ışın hedefe düşmeli (" + BoardPlayKit.DescribeHits(screen) + ")");
            return hit;
        }

        static IEnumerator ToDoor(string what)
        {
            yield return BoardPlayKit.WaitFor(() => !BoardPlayKit.Rig.InTransition, 4, what + ": kamera geçişi bitmedi");
            if (BoardPlayKit.Rig.Current != SiginakPose.Door)
            {
                K.Admission.Enter();
                yield return ShiftPlayKit.WaitForPose(SiginakPose.Door, 8);
            }
            yield return BoardPlayKit.Frames(2);
        }

        // ---------------------------------------------------------------- beş durum

        [UnityTest]
        public IEnumerator FiveStates_FollowTheRealClicks()
        {
            yield return K.Begin();
            yield return K.ContinueFrom(ConvoyOpen());
            yield return ShiftPlayKit.WaitDoor(View, "kayıttan devam");
            yield return BoardPlayKit.Frames(1);
            var drawer = ShiftPlayKit.Drawer;
            Assert.IsNotNull(drawer, "belge çekmecesi (PassDrawer)");
            // Kol ve kapak her karede tablanın yolunda (yarıda kesilen açılışta da)
            void Linked(string when)
            {
                float k = drawer.Travel;
                Assert.AreEqual(Mathf.Lerp(PassDrawer.LeverDownDeg, PassDrawer.LeverUpDeg, k), drawer.Lever.Value, 0.05f, when + ": kol, yol " + k);
                Assert.AreEqual(PassDrawer.FlapOpenDeg * Mathf.Clamp01(k / PassDrawer.FlapAt), Mathf.DeltaAngle(0, drawer.Wired.flap.localEulerAngles.x), 0.05f, when + ": kapak, yol " + k);
            }
            IEnumerator Until(Func<bool> done, float seconds, string when)
            {
                float end = Time.unscaledTime + seconds;
                while (!done())
                {
                    Assert.Less(Time.unscaledTime, end, when);
                    yield return new WaitForEndOfFrame();
                    Linked(when);
                }
            }

            // 1 · belge var: cam amber, nabızla
            Assert.AreEqual(DocDrawerState.DocWaiting, drawer.State, "kayıttan devam: belge var");
            Assert.IsFalse(drawer.IsOpen);
            Linked("kayıttan devam");
            yield return BoardPlayKit.WaitFor(() => drawer.GlassLevel > 0.9f, 3f, "cam parlamadı");
            yield return BoardPlayKit.WaitFor(() => drawer.GlassLevel < 0.4f, 3f, "cam kısılmadı (nabız)");
            Assert.IsTrue(drawer.Wired.front.enabled, "öndeki ışık nabızla");

            // 2 · K8: gerçek ışın hedeflere düşer; öne tık → açık. Yarıda kapatılıp yeniden açılan çekmecede de parçalar birlikte
            yield return ToDoor("K8");
            var mark = ShiftPlayKit.Mark();
            HitOn(drawer.SwitchTarget, "K8 · kol");
            K.ClickHit(HitOn(drawer.DrawerTarget, "K8 · çekmecenin önü"));
            yield return Until(() => drawer.Travel > 0.3f, 2, "açılıyor");
            BoardPlayKit.Find<SiginakPassDrawer>().ClickSwitch();
            Assert.IsFalse(drawer.IsOpen, "yarıda kapandı");
            yield return Until(() => drawer.FullyClosed, 3, "kapanıyor");
            K.ClickHit(HitOn(drawer.SwitchTarget, "K8 · kol, kapalı"));
            yield return Until(() => drawer.FullyOpen, PassDrawer.TrayOutS + 2f, "kolla açılıyor");
            yield return BoardPlayKit.Frames(1);
            Assert.AreEqual(DocDrawerState.Open, drawer.State, "açık");
            Assert.AreEqual(0, drawer.GlassLevel, "katlanan camın ışığı söndü");
            Assert.AreEqual(-SiginakTheme.Active.NumberOf("admission.docDrawer.trayOutM", 0.24f), drawer.Drawer.Value, 1e-3f, "tabla tam açık (yerel trayOutM)");
            ShiftPlayKit.AssertUnchanged(mark, "çekmeceyi açmak");

            // 3 · kâğıt alınır, karar Enter'la: karar hazır; kamera kolun yanında (K8D) kalır
            yield return ShiftPlayKit.TakeFromDoor(View, "çekmeceden al");
            Assert.AreEqual(SiginakPose.DocRead, BoardPlayKit.Rig.Current);
            Assert.AreEqual(DocDrawerState.Open, drawer.State, "belge eldeyken de içerisi amber");
            yield return BoardPlayKit.PressKey(Key.Digit1 + RowIndex("reddet"));
            yield return BoardPlayKit.PressKey(Key.Enter);
            yield return BoardPlayKit.WaitFor(() => View.State == ShelterEventPaperView.Where.Outbox && !Flow.Busy, 4, "karar çekmeceye konmadı (" + View.State + ")");
            yield return BoardPlayKit.Frames(1);
            Assert.AreEqual(DocDrawerState.DecisionReady, drawer.State, "karar hazır");
            Assert.Greater(drawer.ArrowLevel, 0, "oklar akar");
            Assert.IsTrue(drawer.Wired.leverLight.enabled, "kolun ışığı oklarla");
            yield return BoardPlayKit.WaitFor(() => !BoardPlayKit.Rig.InTransition, 3, "kamera durmadı");
            Assert.AreEqual(SiginakPose.DocRead, BoardPlayKit.Rig.Current, "kamera kolun yanında kalır");
            int commands = Sim.Record.commands.Count;

            // 4 · kola tık (K8D'de): gönderiliyor, oklar arrows.fadeS'te söner, kol tablayla iner
            K.ClickHit(HitOn(drawer.SwitchTarget, "K8D · kol (karar hazır)"));
            yield return BoardPlayKit.Frames(1);
            Assert.AreEqual(DocDrawerState.Sending, drawer.State, "kol indi: gönderiliyor");
            Assert.IsTrue(drawer.Pulling);

            // 5 · çekmece kapanır, kâğıt gider: boş; kamera kapıya döner
            yield return Until(() => drawer.FullyClosed, PassDrawer.TrayInS + 2f, "gönderiliyor");
            yield return BoardPlayKit.WaitFor(() => View.State == ShelterEventPaperView.Where.Hidden, 4, "koldan sonra kâğıt gitmedi (" + View.State + ")");
            yield return BoardPlayKit.Frames(2);
            Assert.AreEqual(DocDrawerState.Empty, drawer.State, "boş");
            Assert.IsFalse(drawer.Wired.front.enabled || drawer.Wired.leverLight.enabled || drawer.Wired.inside.enabled, "ışıklar söndü");
            yield return ShiftPlayKit.WaitForPose(SiginakPose.Door, 4);
            Assert.AreEqual(commands, Sim.Record.commands.Count, "kol komut yazmaz");
            Assert.IsFalse(K.Admission.DeliveryWaiting, "kapıda belge kalmadı");
        }
    }
}
