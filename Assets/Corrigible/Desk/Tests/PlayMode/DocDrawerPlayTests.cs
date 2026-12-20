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
    /// Rev6 Aşama 3 · k8-mekan (3.15): belge çekmecesinin beş durumu (TABLOLAR Durum-oda) gerçek tıklarla, Play'de. Konvoy tutanağı kayıttan
    /// devamda çekmecede: belge var (amber yanıp söner, nokta ışığı da) → çekmecenin önüne gerçek ışınla tık: açık (amber sabit, tabla
    /// <c>admission.docDrawer.trayOutM</c> kadar çıkar) → kâğıt alınır, karar Enter'la: karar hazır (yeşil yanıp söner) → şaltere gerçek ışınla
    /// tık: aynı karede gönderiliyor (lamba ve ışığı söner, kol aşağı iner) → kâğıt gider, çekmece kapanır: boş. K8'de ön dudak ve şalter
    /// çarpıştırıcılarına giden ışın ilk vuruşta kendisini bulur (DocDrawer6 gövdesi tıkı yutmaz). Çekmece ve şalter komut yazmaz.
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
            Assert.IsNotNull(drawer.LampLight, "lambanın nokta ışığı bağlı");

            // 1 · belge var: amber yanıp söner (ışık da)
            Assert.AreEqual(DocDrawerState.DocWaiting, drawer.State, "kayıttan devam: belge var");
            Assert.AreEqual(PassDrawer.Lamp.Amber, drawer.LampState);
            Assert.IsTrue(drawer.Blinking, "kapalı çekmecede yanıp söner");
            Assert.IsFalse(drawer.IsOpen);
            yield return BoardPlayKit.WaitFor(() => drawer.LampLight.enabled, PassDrawer.BlinkS * 2f, "lamba ışığı yanmadı");
            yield return BoardPlayKit.WaitFor(() => !drawer.LampLight.enabled, PassDrawer.BlinkS * 2f, "lamba ışığı yanıp sönmüyor");

            // 2 · K8: gerçek ışın hedeflere düşer; ön dudağa tık → açık (amber sabit, tabla tam çıkar)
            yield return ToDoor("K8");
            var mark = ShiftPlayKit.Mark();
            HitOn(drawer.SwitchTarget, "K8 · şalter");
            K.ClickHit(HitOn(drawer.DrawerTarget, "K8 · çekmecenin önü"));
            yield return BoardPlayKit.WaitFor(() => drawer.FullyOpen, PassDrawer.TrayOutS + 2f, "çekmece açılmadı");
            yield return BoardPlayKit.Frames(1);
            Assert.AreEqual(DocDrawerState.Open, drawer.State, "açık");
            Assert.AreEqual(PassDrawer.Lamp.Amber, drawer.LampState);
            Assert.IsFalse(drawer.Blinking, "açıkken amber sabit");
            Assert.IsTrue(drawer.LampLight.enabled, "sabit lambanın ışığı yanık");
            Assert.AreEqual(drawer.Drawer.RangeTo, drawer.Drawer.Value, 1e-3f, "tabla tam açık");
            Assert.AreEqual(-SiginakTheme.Active.NumberOf("admission.docDrawer.trayOutM", 0.2f), drawer.Drawer.Value, 1e-3f, "tabla tam açık (yerel trayOutM; E4 S74: × 0,93 kökte dünyada 200 mm)");
            ShiftPlayKit.AssertUnchanged(mark, "çekmeceyi açmak");

            // 3 · kâğıt alınır, karar Enter'la: karar hazır (yeşil yanıp söner)
            yield return ShiftPlayKit.TakeFromDoor(View, "çekmeceden al");
            yield return BoardPlayKit.PressKey(Key.Digit1 + RowIndex("reddet"));
            yield return BoardPlayKit.PressKey(Key.Enter);
            yield return BoardPlayKit.WaitFor(() => View.State == ShelterEventPaperView.Where.Outbox && !Flow.Busy, 4, "karar çekmeceye konmadı (" + View.State + ")");
            yield return BoardPlayKit.Frames(1);
            Assert.AreEqual(DocDrawerState.DecisionReady, drawer.State, "karar hazır");
            Assert.AreEqual(PassDrawer.Lamp.Green, drawer.LampState);
            Assert.IsTrue(drawer.Blinking, "karar hazırken yeşil yanıp söner");
            int commands = Sim.Record.commands.Count;

            // 4 · şaltere tık: aynı karede gönderiliyor (lamba ve ışığı söner), kol iner
            yield return ToDoor("karar sonrası K8");
            float rest = drawer.Lever.Value;
            K.ClickHit(HitOn(drawer.SwitchTarget, "K8 · şalter (karar hazır)"));
            yield return BoardPlayKit.Frames(1);
            Assert.AreEqual(DocDrawerState.Sending, drawer.State, "şalter çekildi: gönderiliyor");
            Assert.AreEqual(PassDrawer.Lamp.Off, drawer.LampState, "gönderilirken lamba söner");
            Assert.IsFalse(drawer.Blinking);
            Assert.IsFalse(drawer.LampLight.enabled, "gönderilirken ışık söner");
            yield return BoardPlayKit.WaitFor(() => drawer.Lever.Value < rest - 1f, PassDrawer.LeverS + 1f, "kol inmedi (" + drawer.Lever.Value + ")");

            // 5 · kâğıt gider, çekmece kapanır: boş
            yield return BoardPlayKit.WaitFor(() => View.State == ShelterEventPaperView.Where.Hidden, 4, "şalterden sonra kâğıt gitmedi (" + View.State + ")");
            yield return BoardPlayKit.WaitFor(() => drawer.FullyClosed && !drawer.Pulling, PassDrawer.TrayInS + 2f, "çekmece kapanmadı");
            yield return BoardPlayKit.Frames(1);
            Assert.AreEqual(DocDrawerState.Empty, drawer.State, "boş");
            Assert.AreEqual(PassDrawer.Lamp.Off, drawer.LampState);
            Assert.IsFalse(drawer.LampLight.enabled);
            Assert.AreEqual(commands, Sim.Record.commands.Count, "şalter komut yazmaz");
            Assert.IsFalse(K.Admission.DeliveryWaiting, "kapıda belge kalmadı");
        }
    }
}
