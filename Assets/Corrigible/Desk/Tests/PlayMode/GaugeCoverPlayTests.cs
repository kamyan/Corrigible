using System.Collections;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// YZ ALARMI ile İFŞA'nın ilk açılışı gerçek sahnede (SonSalter_IlkSaatler PROMPT §8). Saat <c>SiginakGauges.Advance</c> ile elden sürülür; bileşenin kendi
    /// <c>Update</c>'i kapalıdır.
    /// </summary>
    public sealed class GaugeCoverPlayTests
    {
        static readonly MethodInfo Step = typeof(SiginakGauges).GetMethod("Advance", BindingFlags.Instance | BindingFlags.NonPublic);
        static SiginakGauges gauges;
        static Simulation Sim => BoardPlayKit.Sim;
        static ExposurePanel Strip => BoardPlayKit.Find<ExposurePanel>();
        static AlarmPanel Alarm => BoardPlayKit.Find<AlarmPanel>();
        static HoverTag Tag => ShiftPlayKit.Get<HoverTag>(gauges, "tag");

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            gauges = null;
            yield return ShiftPlayKit.End();
        }

        static IEnumerator Begin()
        {
            yield return BoardPlayKit.LoadDesk(tune: b => b.shelterEventsEnabled = true);
            gauges = BoardPlayKit.Find<SiginakGauges>();
            yield return BoardPlayKit.WaitFor(() => !BoardPlayKit.Surface.InputBlocked && !BoardPlayKit.Rig.InTransition, 20, "oda serbest");
            gauges.enabled = false;
        }

        static void Go(float seconds, bool click = false)
        {
            for (float left = seconds; left > 1e-4f; left -= 0.05f) Step.Invoke(gauges, new object[] { Mathf.Min(left, 0.05f), false });
            if (click) Step.Invoke(gauges, new object[] { 0f, true });
        }

        static IEnumerator Pose(SiginakPose pose)
        {
            BoardPlayKit.Rig.Focus(pose);
            yield return BoardPlayKit.WaitFor(() => BoardPlayKit.Rig.Current == pose && !BoardPlayKit.Rig.InTransition && !BoardPlayKit.Surface.InputBlocked && !BoardPlayKit.Surface.MapRevealPending, 10, pose.ToString());
            yield return BoardPlayKit.Frames(2);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator BothAtOnce_AlarmFirst_TheValueWaitsUnderTheCloth_EachOpensOnce()
        {
            yield return Begin();
            var alarm = gauges.PartOf(Gauge.Alarm);
            var strip = gauges.PartOf(Gauge.Exposure);
            Assert.AreEqual((0, 0), (alarm.cover.Pose, strip.cover.Pose), "yeni harekâtta ikisi de örtülü");
            Assert.IsTrue(alarm.target.BlockedOverride() && strip.target.BlockedOverride(), "örtülüyken üzerine gelme etiketi yok");
            var mark = ShiftPlayKit.Mark();
            Sim.S.Alarm = 1; // kurulum
            Sim.Shelter.Exposure = 1;
            ShiftPlayKit.RaiseChanged();
            yield return BoardPlayKit.Frames(2);
            Assert.AreEqual(0, Strip.LitCount, "hücre örtünün altında bekler");
            Go(0.05f);
            Assert.IsTrue(gauges.Opening);
            Go(0.8f);
            Assert.AreEqual(0, alarm.cover.Pose, "önce yalnız ışık");
            Assert.IsTrue(gauges.Held(Gauge.Alarm));
            Go(0.3f);
            Assert.Greater(alarm.cover.Pose, 0, "kumaş iniyor");
            Go(0.45f);
            Assert.IsFalse(gauges.Held(Gauge.Alarm), "1,53 s: sayaç döner");
            Assert.AreEqual(-1, alarm.cover.Pose);
            Assert.IsFalse(gauges.NoteOpen);
            Go(0.5f);
            Assert.IsTrue(gauges.NoteOpen && Tag.Owner != null);
            Assert.AreEqual(GaugeNote.Text(Sim, Gauge.Alarm), Tag.Owner.Line);
            Assert.AreEqual((true, 0), (gauges.Held(Gauge.Exposure), strip.cover.Pose), "İFŞA sırasını bekler");
            yield return BoardPlayKit.Frames(3);
            Assert.IsFalse(BoardPlayKit.Surface.InputBlocked, "girdi kilitlenmez");
            Go(5);
            Assert.Greater(alarm.frame.Level, 0);
            Assert.GreaterOrEqual(alarm.frame.Level, 0.24f, "nabzın dibi");
            Go(7.2f);
            Assert.AreEqual(0, alarm.frame.Level);
            Go(1);
            Assert.IsTrue(gauges.Opening, "alarm kapanınca İFŞA açılır");
            Go(1.2f);
            Assert.AreEqual(GaugeNote.Text(Sim, Gauge.Exposure), Tag.Owner.Line);
            yield return BoardPlayKit.WaitFor(() => Strip.LitCount == 1, 2, "ilk hücre yandı");
            Go(3.5f, click: true);
            Assert.IsFalse(gauges.Opening, "ilk tık kâğıdı kaldırır");
            Assert.IsNull(Tag.Owner);
            yield return Pose(SiginakPose.Shelf);
            Go(1);
            yield return Pose(SiginakPose.Desk);
            Go(3);
            Assert.IsFalse(gauges.Opening, "ikisi de bir kez");
            ShiftPlayKit.AssertUnchanged(mark, "yalnız sunum");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator NoteSeenTooShort_ComesBackOnce_WithoutTheCloth()
        {
            yield return Begin();
            Sim.S.Alarm = 1; // kurulum
            ShiftPlayKit.RaiseChanged();
            yield return Pose(SiginakPose.Shelf);
            Go(1);
            Assert.IsFalse(gauges.Opening, "yalnız oda pozunda");
            Assert.IsTrue(gauges.Held(Gauge.Alarm));
            yield return Pose(SiginakPose.Desk);
            Go(3);
            Assert.IsTrue(gauges.NoteOpen);
            Go(0.5f, click: true);
            Assert.IsFalse(gauges.Opening);
            Go(2);
            Assert.IsFalse(gauges.Opening, "aynı bakışta geri gelmez");
            yield return Pose(SiginakPose.Shelf);
            Go(1);
            yield return Pose(SiginakPose.Desk);
            Go(0.1f);
            Assert.IsTrue(gauges.NoteOpen, "dönünce bir kez daha");
            Assert.AreEqual(-1, gauges.PartOf(Gauge.Alarm).cover.Pose);
            Go(0.5f, click: true);
            yield return Pose(SiginakPose.Shelf);
            Go(1);
            yield return Pose(SiginakPose.Desk);
            Go(2);
            Assert.IsFalse(gauges.Opening, "üçüncüsü yok");
        }

        /// <summary>Üç saniyeden uzun okunan kâğıt, tıkla değil odadan çıkarak kapansa da bir daha açılmaz.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator NoteReadLongEnough_ThenLeavingTheRoom_DoesNotReopenIt()
        {
            yield return Begin();
            Sim.S.Alarm = 1; // kurulum
            ShiftPlayKit.RaiseChanged();
            Go(6);
            Assert.IsTrue(gauges.NoteOpen);
            yield return Pose(SiginakPose.Shelf);
            Go(0.1f);
            Assert.IsFalse(gauges.Opening);
            Go(1);
            yield return Pose(SiginakPose.Desk);
            Go(2);
            Assert.IsFalse(gauges.Opening);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Resume_KeepsWhatWasOpened_WithoutAnimation()
        {
            yield return Begin();
            Assert.IsTrue(BoardPlayKit.Game.ExecuteBoardCommand(s => s.QueueProduction("armor")).Ok);
            Sim.S.Alarm = 1; // kurulum
            ShiftPlayKit.RaiseChanged();
            Go(15);
            Assert.IsTrue(gauges.IsOpen(Gauge.Alarm) && !gauges.IsOpen(Gauge.Exposure));
            BoardPlayKit.Desk.SaveNotes();
            Assert.AreEqual((1, 0), SiginakDeskStore.LoadGauges(Sim.Record));
            Sim.S.Alarm = 0; // düşmüş olsa da bir kez açılan örtülmez
            gauges.Load(Sim);
            Go(2);
            Assert.IsFalse(gauges.Opening);
            Assert.AreEqual((-1, 0), (gauges.PartOf(Gauge.Alarm).cover.Pose, gauges.PartOf(Gauge.Exposure).cover.Pose));
        }
    }
}
