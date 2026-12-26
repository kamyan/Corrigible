using System.Collections;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using K = Corrigible.Desk.Tests.AdmissionPlayKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// KOS aşama 6 (sunum · sonlar) ve Mars finali (Docs/MARS-FINALI-TASARIMI.md §2) gerçek DeskGame'de, Play'de: İFŞA şeridi durumu
    /// izler, son şalter on iki bölge özgür olana kadar mühürlü ("mühürlü · n/12 bölge"; tık yalnız titretir, komut yok), iki adım (kapak,
    /// kol) BAĞLANTI EMRİ kâğıdını açar, Esc ya da sağ tık vazgeçer (komut yok), DAMGALA'ya gerçek ışınla tık <c>last_switch</c>'i yazar ve
    /// oyunu bitirmeden Mars finalini açar (teleks LODESTAR'ın satırını basar, son raporu açılmaz). Kayıtlar test klasöründe
    /// (<see cref="BoardPlayKit"/>); on iki bölgenin özgürlüğü hata ayıklama kurulumudur (sektörler doğrudan alınmış sayılır, komut değil).
    /// </summary>
    public sealed class KosEndingsPlayTests
    {
        [UnityTearDown]
        public IEnumerator TearDown() { yield return ShiftPlayKit.End(); }

        static Simulation Sim => K.Sim;
        static SiginakLastSwitch Bridge => BoardPlayKit.Find<SiginakLastSwitch>();
        static ExposurePanel Exposure => BoardPlayKit.Desk != null ? BoardPlayKit.Desk.Exposure : null;

        static void RequireWired()
        {
            var bridge = Bridge;
            Assert.IsNotNull(bridge, "SiginakLastSwitch sahnede (SiginakRoom/Last switch controller)");
            Assert.IsNotNull(bridge.Switch, "son şalter");
            Assert.IsNotNull(bridge.Plate, "gerekçe plakası");
            Assert.IsNotNull(bridge.Order, "emir kâğıdı");
            Assert.AreSame(bridge, ShiftPlayKit.Get<SiginakLastSwitch>(BoardPlayKit.Surface, "lastSwitch"), "LiberationDeskView.lastSwitch");
            Assert.IsNotNull(Exposure, "SiginakDesk.exposure");
        }

        /// <summary>
        /// DeskGame, on iki bölge özgür (hata ayıklama kurulumu: bütün sektörler alınmış sayılır, komut ve çekim yok); şalterin mührü
        /// kırık, kamera K1'de.
        /// </summary>
        static IEnumerator AllRegionsFree()
        {
            yield return K.Begin();
            RequireWired();
            foreach (var r in Sim.S.Liberation.Regions) foreach (var s in r.Sectors) s.Captured = true;
            ShiftPlayKit.RaiseChanged();
            yield return BoardPlayKit.Frames(3);
            // Bölgeler bir anda özgür sayıldığı için harita "BÖLGE ÖZGÜR" gösterisini sıraya koyar ve kamerayı haritaya çeker
            // (oyunda bölgeler tek tek özgürleşir): gösteri oynayınca kamera masaya döner, şalterin pozu ezilmez
            var map = BoardPlayKit.Find<SiginakMap>();
            if (map != null) yield return BoardPlayKit.WaitFor(() => !map.RevealPending, 3, "kurulum: harita gösterisi oynar");
            yield return BoardPlayKit.Frames(2);
            ShiftPlayKit.Rig.Focus(SiginakPose.Desk);
            yield return ShiftPlayKit.WaitForPose(SiginakPose.Desk);
            Assert.IsTrue(Sim.AllRegionsFree, "kurulum: on iki bölge özgür");
            Assert.IsFalse(Sim.MarsOpen, "kurulum: final henüz açık değil");
            Assert.IsNull(Sim.LastSwitchCheck(), "kurulum: Core şalteri açık sayar");
        }

        static IEnumerator Pull()
        {
            var sw = Bridge.Switch;
            BoardPlayKit.Click(sw.Target.gameObject);
            yield return BoardPlayKit.Frames(2);
            Assert.AreEqual(ShiftPhase.CoverUp, sw.Phase, "1. tık kapağı kaldırır");
            yield return BoardPlayKit.Frames(1);
            Assert.AreEqual(Loc.T("BAĞLANTI · kolu indir"), Bridge.Plate.Text, "kapak kalkıkken plakada kolun adımı");
            yield return ShiftPlayKit.WaitForPose(SiginakPose.LastSwitch);
            BoardPlayKit.Click(sw.Target.gameObject);
            yield return BoardPlayKit.WaitFor(() => Bridge.OrderOpen, 3, "emir kâğıdı açılır");
            yield return BoardPlayKit.WaitFor(() => !Bridge.Order.Animating, 3, "kâğıt dinlenir");
        }

        [UnityTest]
        public IEnumerator Exposure_PanelFollowsState_AndBeaconBlinksOnWarning()
        {
            yield return K.Begin();
            RequireWired();
            Assert.IsTrue(Exposure.gameObject.activeInHierarchy, "olaylar açıkken şerit görünür");
            BoardPlayKit.Find<SiginakGauges>().OpenNow(); // ilk değerin açılışı GaugeCoverPlayTests'te
            int steps = 0;
            System.Action<int> onStep = _ => steps++;
            Exposure.Stepped += onStep;
            try
            {
                Sim.Shelter.Exposure = 2;   // hata ayıklama kurulumu (komut değil)
                ShiftPlayKit.RaiseChanged();
                yield return BoardPlayKit.WaitFor(() => Exposure.LitCount == 2, 2, "iki hücre sırayla yanar");
                Assert.AreEqual(2, steps, "her hücre bir kez Stepped (ses)");
                Assert.AreEqual(0, Exposure.BeaconLevel);
                Assert.AreEqual(GaugeNote.Text(Sim, Gauge.Exposure), Exposure.Target.Line, "olağanda bilgi kâğıdının metni");
                Assert.AreEqual(string.Empty, Exposure.WindowTop.text, "pencerenin üst satırı harekâtta boş (S72)");
                Assert.AreEqual(Loc.F("İFŞA {0}/{1}", 2, Sim.B.exposureThreshold), Exposure.WindowBottom.text, "pencerenin alt satırı değer");
                // Ek 4 · E2 2e: sayı penceresi köprüden (K29); yanık hücrelerin kapağı kalkar, sönüklerinki görünür (K30)
                Assert.AreEqual(ShelterEventSnapshotBuilder.ExposureCount(Sim), Exposure.Count.text, "sayı penceresi");
                yield return BoardPlayKit.WaitFor(() => !Exposure.Flashing, 3, "dikkat flaşı biter (karanlık yarıda kapaklar geri gelir)");
                for (int i = 0; i < Exposure.CellCount; i++)
                    if (Exposure.Cap(i) != null) Assert.AreEqual(i >= 2, Exposure.Cap(i).enabled, "hücre " + (i + 1) + " kapağı");

                Sim.Shelter.Exposure = Sim.B.exposureThreshold;
                Sim.Shelter.FallPending = true;
                ShiftPlayKit.RaiseChanged();
                yield return BoardPlayKit.WaitFor(() => Exposure.LitCount == Exposure.CellCount, 3, "eşikte bütün hücreler");
                Assert.AreEqual(2, Exposure.BeaconLevel, "KONUM ÇÖZÜLDÜ: lamba yanıp söner");
                yield return BoardPlayKit.Frames(3);
                // Son şalter kaçış değil: metin onu seçenek olarak önermez
                Assert.AreEqual(Loc.T("KONUM ÇÖZÜLDÜ · bu vardiya son vardiya: son baskın ya da sorgu."), Exposure.Target.Line);
                Assert.AreEqual(ShelterEventSnapshotBuilder.ExposureWindow(Sim), (Exposure.WindowTop.text, Exposure.WindowBottom.text), "pencere köprüden (KONUM ÇÖZÜLDÜ önce)");
                Assert.AreEqual(Loc.T("KONUM ÇÖZÜLDÜ"), Exposure.WindowTop.text);
                Assert.AreEqual(ShelterEventSnapshotBuilder.ExposureCount(Sim), Exposure.Count.text, "sayı penceresi eşikte");
            }
            finally { Exposure.Stepped -= onStep; }
        }

        [UnityTest]
        public IEnumerator LastSwitch_LockedUntilAllRegionsFree_DeniedWithoutCommand()
        {
            yield return K.Begin();
            RequireWired();
            yield return BoardPlayKit.Frames(2);
            var sw = Bridge.Switch;
            var lib = Sim.S.Liberation;
            Assert.IsFalse(Sim.AllRegionsFree, "açılışta bölgeler özgür değil");
            Assert.AreEqual(ShiftPhase.Locked, sw.Phase, "on iki bölge özgür olmadan mühürlü");
            Assert.AreEqual(Loc.F("mühürlü · {0}/{1} bölge", lib.Regions.Count(r => r.Completed), lib.Regions.Count), Bridge.Plate.Text);
            Assert.AreEqual(Loc.F("Şalter mühürlü: on iki bölge özgür olunca açılır ({0}/{1}).", lib.Regions.Count(r => r.Completed), lib.Regions.Count),
                Sim.LastSwitchCheck(), "Core'un gerekçesi bölge sayısı");
            Assert.AreEqual(Sim.LastSwitchCheck(), Bridge.Plate.Line, "üzerine gelme satırı Core gerekçesi");
            Assert.AreEqual(LastSwitchViewBuilder.SwitchName, Bridge.Plate.Line1.text, "plakanın adı köprüden");
            var mark = ShiftPlayKit.Mark();
            bool denied = false;
            System.Action onDeny = () => denied = true;
            var telexLines = new System.Collections.Generic.List<string>();
            System.Action<string, string> onTelex = (status, message) => telexLines.Add(status + " · " + message);
            sw.Denied += onDeny;
            Bridge.TelexLine += onTelex;
            try
            {
                BoardPlayKit.Click(sw.Target.gameObject);
                yield return BoardPlayKit.Frames(3);
                BoardPlayKit.Click(sw.Target.gameObject);
                yield return BoardPlayKit.Frames(3);
            }
            finally { sw.Denied -= onDeny; Bridge.TelexLine -= onTelex; }
            Assert.IsTrue(denied, "kilitliyken tık titretir");
            CollectionAssert.AreEqual(new[] { LastSwitchViewBuilder.SwitchName + " · " + Sim.LastSwitchCheck() }, telexLines,
                "titremenin yanında teleks nedeni bir kez söyler (art arda tık yinelemez)");
            Assert.AreEqual(ShiftPhase.Locked, sw.Phase);
            ShiftPlayKit.AssertUnchanged(mark, "mühürlü şalter komut yazmaz");
        }

        [UnityTest]
        public IEnumerator LastSwitch_TwoSteps_EscapeCancels_NoCommand()
        {
            yield return AllRegionsFree();
            Assert.AreEqual(ShiftPhase.Ready, Bridge.Switch.Phase, "on iki bölge özgürken hazır: " + Bridge.Switch.LockPlate);
            Assert.AreEqual(Loc.T("açık · çek"), Bridge.Plate.Text);
            Assert.AreEqual(LastSwitchViewBuilder.Variant(Sim).line, Bridge.Plate.Line, "üzerine gelme satırı açık şalterin satırı");
            var mark = ShiftPlayKit.Mark();
            yield return Pull();
            Assert.AreEqual(Loc.T("BAĞLANTI EMRİ"), ShiftPlayKit.Get<TMPro.TMP_Text>(Bridge.Order, "title").text);
            Assert.IsTrue(BoardPlayKit.Surface.InputBlocked, "emir açıkken masa kilitli");
            BoardPlayKit.Surface.Escape();
            yield return BoardPlayKit.Frames(2);
            Assert.IsFalse(Bridge.OrderOpen, "Esc kâğıdı kaldırır");
            Assert.IsFalse(Bridge.Order.gameObject.activeSelf);
            yield return BoardPlayKit.WaitFor(() => Bridge.Switch.Phase == ShiftPhase.Ready, 2, "kol kalkar, kapak kapanır");
            ShiftPlayKit.AssertUnchanged(mark, "damgasız vazgeçiş komut yazmaz");
            Assert.IsNull(Sim.S.Ending);
            Assert.IsFalse(Sim.MarsOpen, "vazgeçiş finali açmaz");
        }

        /// <summary>Sürüklemesiz sağ tık (kameranın <c>BackClicked</c> olayı; köprü ona abone) emir kâğıdını kaldırır, komut yazmaz.</summary>
        [UnityTest]
        public IEnumerator LastSwitch_RightClickBack_CancelsOrder_NoCommand()
        {
            yield return AllRegionsFree();
            var mark = ShiftPlayKit.Mark();
            yield return Pull();
            StringAssert.Contains(Loc.T("Damgalamadan vazgeç: Esc ya da sağ tık."), string.Join("\n", LastSwitchViewBuilder.Order(Sim).Paragraphs), "görünür vazgeçiş satırı");
            var field = typeof(SiginakCameraRig).GetField("BackClicked", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(field, "SiginakCameraRig.BackClicked olayının alanı");
            (field.GetValue(BoardPlayKit.Rig) as System.Action<SiginakPose>)?.Invoke(BoardPlayKit.Rig.Current);
            yield return BoardPlayKit.Frames(2);
            Assert.IsFalse(Bridge.OrderOpen, "sağ tık kâğıdı kaldırır");
            yield return BoardPlayKit.WaitFor(() => Bridge.Switch.Phase == ShiftPhase.Ready, 2, "kol kalkar, kapak kapanır");
            ShiftPlayKit.AssertUnchanged(mark, "sağ tıkla vazgeçiş komut yazmaz");
            Assert.IsNull(Sim.S.Ending);
            Assert.IsFalse(Sim.MarsOpen, "vazgeçiş finali açmaz");
        }

        /// <summary>
        /// Gerçek karar zinciri: iz tutanağında "görmezden gel" satırı şeridin önizlemesini taşır ("İfşa 0/6 → 1/6."), karar komutu
        /// (<c>event_decide:yoksay</c>) ifşayı artırır, yeni hücre sırayla yanar (<see cref="ExposurePanel.Stepped"/>) ve tutanak elden
        /// çıkınca şerit dikkat flaşı yapar. Olayın açılışı hata ayıklama kurulumudur; karar komuttur.
        /// </summary>
        [UnityTest]
        public IEnumerator Exposure_RealDecision_PreviewOnPaper_StepsThenFlash()
        {
            yield return K.Begin();
            RequireWired();
            yield return BoardPlayKit.Frames(3);
            BoardPlayKit.Find<SiginakGauges>().OpenNow(); // şerit açıkken: ilk değerin açılışında flaş oynamaz
            var person = Sim.Board.People.First(p => p.Alive);
            Sim.ShelterEvents.Pending = new ShelterEventInstance { Kind = "iz", OpenedShift = Sim.S.Day, PersonId = person.Id, Area = "uretim" };
            ShiftPlayKit.RaiseChanged();
            yield return BoardPlayKit.Frames(3);
            var paper = ShelterEventSnapshotBuilder.Build(Sim, new ShelterEventUi());
            var ignore = paper.Rows.Single(r => r.Id == "yoksay");
            StringAssert.Contains(Loc.F("İfşa {0} → {1}.", Loc.F("{0}/{1}", 0, Sim.B.exposureThreshold), Loc.F("{0}/{1}", Sim.B.exposureIgnoredTrace, Sim.B.exposureThreshold)),
                ignore.Cost, "kâğıttaki bedel şeridin değeriyle");
            int steps = 0;
            System.Action<int> onStep = _ => steps++;
            Exposure.Stepped += onStep;
            try
            {
                int before = Sim.Record.commands.Count;
                var r = BoardPlayKit.Game.ExecuteBoardCommand(s => s.DecideShelterEvent("yoksay"));
                Assert.IsTrue(r.Ok, r.Msg);
                Assert.AreEqual(1, Sim.Record.commands.Count - before, "tek komut");
                Assert.AreEqual(Sim.B.exposureIgnoredTrace, Sim.Shelter.Exposure);
                yield return BoardPlayKit.WaitFor(() => Exposure.LitCount == Sim.B.exposureIgnoredTrace, 3, "yeni hücre yanar");
                Assert.AreEqual(Sim.B.exposureIgnoredTrace, steps, "her yeni hücre bir Stepped (ExposureStep sesi)");
                yield return BoardPlayKit.WaitFor(() => Exposure.Flashing, 6, "tutanak elden çıkınca dikkat flaşı");
            }
            finally { Exposure.Stepped -= onStep; }
        }

        /// <summary>
        /// Mars finali: DAMGALA'ya gerçek ışınla tık <c>last_switch</c>'i tam bir kez yazar; oyun bitmez (son raporu açılmaz), final açılır
        /// (harekât bölgesi Mars), teleks LODESTAR'ın satırını basar, kol kalkar ve şalter final plakasıyla kilitlenir.
        /// </summary>
        [UnityTest]
        public IEnumerator LastSwitch_StampClick_OpensMarsFinal_GameGoesOn()
        {
            yield return AllRegionsFree();
            int before = Sim.Record.commands.Count;
            yield return Pull();
            Assert.AreEqual(Loc.T("BAĞLANTI EMRİ"), ShiftPlayKit.Get<TMPro.TMP_Text>(Bridge.Order, "title").text);
            var button = ShiftPlayKit.Get<Button>(Bridge.Order, "action");
            var rt = (RectTransform)button.transform;
            var screen = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
            var hit = BoardPlayKit.FirstHit(screen);
            Assert.IsTrue(hit.gameObject != null && hit.gameObject.transform.IsChildOf(button.transform) || hit.gameObject == button.gameObject,
                "DAMGALA ışınla ulaşılır: " + BoardPlayKit.DescribeHits(screen));
            var telexLines = new System.Collections.Generic.List<(string status, string message)>();
            System.Action<string, string> onTelex = (status, message) => telexLines.Add((status, message));
            Bridge.TelexLine += onTelex;
            try
            {
                BoardPlayKit.ClickHit(hit);
                yield return BoardPlayKit.WaitFor(() => Sim.MarsOpen, 3, "damga komutu işler, final açılır");
                yield return BoardPlayKit.WaitFor(() => !Bridge.OrderOpen, 2, "kâğıt kalkar");
                yield return BoardPlayKit.Frames(2);
            }
            finally { Bridge.TelexLine -= onTelex; }
            var added = Sim.Record.commands.Skip(before).ToList();
            Assert.AreEqual(1, added.Count(c => c.kind == "last_switch"), "last_switch tam bir kez");
            Assert.IsNull(Sim.S.Ending, "son şalter oyunu bitirmez");
            Assert.AreEqual(Sim.S.Day, Sim.Shelter.SwitchShift, "çekildiği gün yazılır");
            Assert.AreEqual(GameData.MarsId, Sim.S.Liberation.CurrentRegion, "harekât bölgesi Mars");
            Assert.AreEqual(0, Sim.MarsWingsTaken, "kanatların hiçbiri alınmadı");
            Assert.IsTrue(telexLines.Contains((MarsText.TelexStatus, MarsText.WakeLine)),
                "teleks son YZ'nin satırını basar: " + string.Join(" | ", telexLines.Select(t => t.status + " · " + t.message)));
            Assert.AreEqual("LODESTAR", MarsText.TelexStatus, "son YZ'nin adı");
            Assert.IsFalse(Bridge.OrderOpen, "kâğıt kapalı");
            // Ek 4 · E4 4b (Ek4-S12): finalde kol inik kalır, kapak kapanır, şalter kilitli; lamba kırmızı, bant ve mühür yok, asma kilit
            yield return BoardPlayKit.WaitFor(() => Bridge.Switch.Phase == ShiftPhase.Locked && !Bridge.Switch.Moving, 3, "kapak kapanır, final sürerken şalter kilitli");
            Assert.IsTrue(Bridge.Switch.FinalPose, "final duruşu");
            Assert.AreEqual(1f, Bridge.Switch.LeverTravel, 1e-3f, "kol inik kalır (Ek4-S12)");
            Assert.AreEqual(0f, Bridge.Switch.CoverGoalDeg, 1e-3f, "kapak kapalı");
            Assert.IsNotNull(Bridge.Look, "SiginakLastSwitch.look");
            Assert.AreEqual(LastSwitchLook.Lamp.Red, Bridge.Look.Current.Lamp, "lamba kırmızı");
            Assert.AreEqual(LastSwitchLook.Band.None, Bridge.Look.Current.Band, "bant yok");
            Assert.AreEqual(LastSwitchLook.Seal.None, Bridge.Look.Current.Seal, "mühür yok");
            Assert.AreEqual(LastSwitchViewBuilder.FinalPlate(Sim), Bridge.Plate.Text, "plakada kanat ve İFŞA");
            Assert.AreEqual(LastSwitchViewBuilder.FinalLine(Sim), Bridge.Plate.Line, "üzerine gelme satırı finalin bedeli");
            Assert.AreEqual(Loc.T("Son şalter çekildi: final sürüyor."), Sim.LastSwitchCheck());
            yield return BoardPlayKit.WaitSeconds(1f);
            Assert.IsTrue(FinalReportView.Instance == null || !FinalReportView.Instance.IsOpen, "son raporu açılmaz");
            Assert.IsNull(Sim.S.Ending, "oyun sürüyor");
        }
    }
}
