using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static Corrigible.Desk.Tests.FacilityPlayKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Baskının tek işareti gerçek sahnede (ilk saatler planı, aşama 2): ilk kişi seçili gelir, her durumda tek yer yanar, işaret izlenince
    /// baskın yürür; oyunun ilk baskını üçer saniyelik tanıtımla açılır, her tür işaret 3 sn yanıp susar; 40 saniyede kımıldar, 90 saniyede ekip bir kez konuşur, fare gezerken saymaz; yıkılan istasyonda kalanlar birlikte yanar.
    /// Bekleyiş <c>RaidCue.Advance</c> ile hızlı geçirilir.
    /// </summary>
    public sealed class RaidCuePlayTests
    {
        static readonly MethodInfo Advance = typeof(RaidCue).GetMethod("Advance", BindingFlags.Instance | BindingFlags.NonPublic);
        static RaidCue cue;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            cue = null;
            yield return UnloadRaid();
            yield return BoardPlayKit.TearDown();
        }

        static IEnumerator Open()
        {
            yield return OpenRaid();
            cue = Object.FindFirstObjectByType<RaidCue>();
            Assert.IsNotNull(cue, "RaidCue sahnede yok");
            yield return BoardPlayKit.WaitFor(() => Live.Ready && Live.SelectedUnit != null, 40, "baskın hazır");
        }

        /// <summary>İşareti gerçek zamandan bağımsız ilerletir (Update de çalışır ama aynı karede dt'si yok).</summary>
        static void Step(float seconds, bool touched = false)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds * 10); i++) Advance.Invoke(cue, new object[] { 0.1f, touched });
        }

        /// <summary>Yanan yerler: satır, EMRİ İLET, tahta. Yerdeki arkadaşın karesi satırla birlikte yanar (aynı iş).</summary>
        static List<string> Lit()
        {
            var lit = new List<string>();
            var rows = Live.Hud.PersonCard.isActiveAndEnabled ? Live.Hud.PersonCard.Cues.Where(c => c.Level > 0 && c.isActiveAndEnabled).ToList() : new List<CueGlow>();
            if (rows.Count > 0) { Assert.AreEqual(1, rows.Count, "tek satır"); lit.Add("satır " + cue.Row); }
            if (Live.Hud.Command.EndCue.Level > 0 && Live.Hud.Command.EndCue.isActiveAndEnabled) lit.Add("EMRİ İLET");
            if (Board.CueTiles.Count > 0 && !(rows.Count > 0 && cue.Task.Job == RaidJob.Rescue)) lit.Add("tahta " + string.Join(" ", Board.CueTiles));
            return lit;
        }

        /// <summary>Tek yer yanar; türü 3 saniyesini doldurduysa (görülmüş işaret) uzun duruşta.</summary>
        static void OneCue(string when)
        {
            Step(1.2f);
            var lit = Lit();
            if (lit.Count == 0) { Step(40); lit = Lit(); }
            Assert.AreEqual(1, lit.Count, when + " (iş " + cue.Task.Job + "/" + cue.Task.Kind + "): " + string.Join(" + ", lit));
        }

        /// <summary>İlk baskının tanıtımını geçirir.</summary>
        static void SkipTour() { for (int i = 0; i < 200 && cue.Tour >= 0; i++) Step(0.1f); Assert.AreEqual(-1, cue.Tour, "tanıtım bitti"); }

        [UnityTest, Timeout(120000)]
        public IEnumerator Tour_ShowsTheCrewTheTargetAndTheStations_ThreeSecondsEach_ThenStaysQuiet()
        {
            yield return Open();
            var before = BoardPlayKit.Snapshot();
            var B = Live.State;
            var popup = Live.Hud.GuidePopup;
            Assert.IsNotNull(popup, "pencere HUD'a bağlı");
            Assert.IsTrue(Live.Touring);
            void Shows(int step, string title, IEnumerable<(int, int)> tiles)
            {
                Assert.AreEqual(step, cue.Tour);
                Assert.AreEqual(title, popup.Shown);
                CollectionAssert.AreEquivalent(tiles, Board.CueTiles, title);
                Assert.IsNull(cue.Row); Assert.IsFalse(cue.End);
            }
            Step(0.3f);
            Shows(0, "Ekibin", B.Units.Where(Baskin.IsSpecialist).Select(u => (u.X, u.Y)));
            Step(3);
            Shows(1, Baskin.IsLoot(B) ? "Hedef: kasayı al ve çık" : "Hedef: sunucuyu kır ve çık", Baskin.TargetsLeft(B).Select(t => (t.X, t.Y)));
            // Oyuncunun tıkı süreyi uzatmaz ve kesmez
            Step(1.5f, true); Assert.AreEqual(1, cue.Tour); Step(1.6f, true);
            Shows(2, "Telsiz istasyonları", Baskin.Stations(B).Select(s => (s.X, s.Y)));
            Step(3.2f);
            Assert.AreEqual(-1, cue.Tour); Assert.IsNull(popup.Shown);
            Assert.AreEqual(before, BoardPlayKit.Snapshot(), "tanıtım kayda ve RNG'ye dokunmaz");
            Calm(Live);
            Live.Select(Letter(Live.SelectedUnit));
            Step(20);
            Assert.AreEqual(RaidJob.Approach, cue.Task.Job);
            Assert.IsEmpty(Lit(), "tanıtımın gösterdiği hedef bir daha yanmaz");
            Step(25);
            Assert.AreEqual(1, Lit().Count, "uzun durunca yanar");
        }

        /// <summary>Aynı tür işaret toplam üç saniye yanar, sonra susar.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator SameKind_LightsForThreeSeconds_ThenOnlyWhenIdle()
        {
            yield return Open();
            SkipTour();
            Calm(Live);
            foreach (var u in Live.State.Units.Where(Baskin.IsSpecialist)) u.Moved = u.Acted = true;
            Live.ClearSelection();
            Step(1);
            CollectionAssert.AreEqual(new[] { "EMRİ İLET" }, Lit());
            Step(3);
            Assert.IsEmpty(Lit(), "üç saniye sonra susar");
            Step(38);
            CollectionAssert.AreEqual(new[] { "EMRİ İLET" }, Lit(), "uzun durunca");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Opening_SelectsTheFirst_AndTheCueLeadsThroughTheRaid()
        {
            yield return Open();
            var before = BoardPlayKit.Snapshot();
            Assert.IsNotEmpty(Live.Current.Moves, "yürüyebildiği kareler açık");
            SkipTour();
            OneCue("açılış");
            Assert.AreEqual(before, BoardPlayKit.Snapshot(), "işaret kayda ve RNG'ye dokunmaz");
            Calm(Live);
            Live.Select(Letter(Live.SelectedUnit));
            for (int step = 0; step < 60 && !Live.Current.Finished; step++)
            {
                yield return Settle(Live, "adım " + step);
                if (Live.Current.Finished) break;
                yield return BoardPlayKit.WaitFor(() => Live.Ready, 5, "hazır");
                OneCue("adım " + step + ", tur " + Live.State.Turn);
                var task = cue.Task;
                var B = Live.State;
                if (cue.End)
                {
                    int turn = B.Turn;
                    Live.EndTurn();
                    Assert.IsFalse(Live.Current.EndConfirm, "EMRİ İLET yanarken onay istenmez");
                    yield return BoardPlayKit.WaitFor(() => Live.State.Turn != turn || Live.Current.Finished, 20, "makine evresi");
                    continue;
                }
                var u = B.Units.Single(v => v.Id == task.Unit);
                if (Live.SelectedUnit != u)
                {
                    CollectionAssert.Contains(Board.CueTiles, (u.X, u.Y), "sıradaki kişi yanar");
                    Assert.AreEqual(CueSound.Figure, cue.Sound);
                    Live.Select(Letter(u));
                    continue;
                }
                if (cue.Row != null) Assert.AreEqual(CueSound.Row, cue.Sound);
                else if (task.Job == RaidJob.Approach && Board.CuePieces.Count > 0) Assert.AreEqual(CueSound.Thing, cue.Sound, "kasa ya da sunucu");
                if (Live.Armed)
                {
                    var (x, y) = Board.CueTiles[0];
                    Live.Use(new Vector2Int(x, y));
                    Assert.IsTrue(Live.State.Units.Single(v => v.Id == u.Id).Acted, "yanan kare geçerli hedef");
                }
                else if (task.Kind == RaidMoveInfoText.Exit) Live.EnterGate();
                else if (task.Kind != null) Live.ChooseAbility(System.Array.FindIndex(Live.Current.UnitRows, r => r.Move == task.Kind));
                else
                {
                    var to = Baskin.Reachable(B, u).OrderBy(p => task.Tiles.Min(t => Mathf.Abs(t.X - p.X) + Mathf.Abs(t.Y - p.Y))).First();
                    Live.Move(new Vector2Int(to.X, to.Y));
                }
            }
            Assert.IsTrue(Live.Current.Finished, "işareti izleyen baskını bitirir (makinesiz oda)");
            Assert.AreEqual("won", Live.State.Phase);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Idle_NudgesAtForty_SpeaksOnceAtNinety_MouseCounts()
        {
            yield return Open();
            SkipTour();
            Calm(Live);
            Live.Select(Letter(Live.SelectedUnit));
            Step(0.1f, true);
            int lines = Live.Current.Radio.Count;
            Step(80); Step(0.1f, true); Step(80);
            Assert.AreEqual(lines, Live.Current.Radio.Count, "fare kımıldayınca süre baştan");
            Step(12);
            Assert.AreEqual(lines + 1, Live.Current.Radio.Count, "90 saniyede bir satır");
            Assert.AreEqual(RadioVoice.Team, Live.Current.Radio.Last().Voice);
            Step(200);
            Assert.AreEqual(lines + 1, Live.Current.Radio.Count, "aynı iş için bir kez");
            Live.Cancel(); Live.Cancel();
            Assert.IsTrue(Live.Current.Paused);
            Step(1);
            Assert.IsEmpty(Lit(), "duraklatmada yanmaz");
            Live.Cancel();
        }

        /// <summary>Kaçışta yatan arkadaş yanar: sesi eşyanın değil kişinindir (yatan birim kare sorgusunda görünmez).</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Fallen_CallsWithAPersonsSound()
        {
            yield return Open();
            Calm(Live);
            Live.Select(Letter(Live.SelectedUnit));
            FacilityRewardPlayKit.StartEscape(Live.State);
            var body = Live.State.Units.Last(u => Baskin.IsSpecialist(u));
            body.Hp = 0; body.Dead = true;
            Live.ClearSelection();
            Step(1);
            Assert.AreEqual(RaidJob.Rescue, cue.Task.Job);
            CollectionAssert.Contains(Board.CueTiles, (body.X, body.Y), "yatan arkadaş yanar");
            Assert.AreEqual(CueSound.Figure, cue.Sound);
            // Üç saniye kuralının dışında: iş sürdükçe yanar
            Step(10);
            CollectionAssert.Contains(Board.CueTiles, (body.X, body.Y), "yatan arkadaş yanmayı sürdürür");
        }

        /// <summary>Tanıtım sürerken istasyon yıkılırsa çağrı öne geçer: pencere kapanır, çağrı bitince aynı adım sürer.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Tour_StationLost_ClosesThePopup_ThenGoesOn()
        {
            yield return Open();
            Calm(Live);
            var popup = Live.Hud.GuidePopup;
            Step(0.5f);
            Assert.AreEqual("Ekibin", popup.Shown);
            var lost = Baskin.Stations(Live.State)[0];
            Baskin.CellAt(Live.State, lost.X, lost.Y).O = null;
            Live.ClearHover();
            Live.ClearSelection();
            Step(0.3f);
            Assert.IsTrue(cue.Calling);
            Assert.IsNull(popup.Shown, "çağrı sürerken pencere kapalı");
            Assert.AreEqual(2, Board.CueTiles.Count, "kalan iki istasyon");
            Step(3.2f);
            Assert.IsFalse(cue.Calling);
            Assert.AreEqual(0, cue.Tour);
            Assert.AreEqual("Ekibin", popup.Shown, "kaldığı yerden");
            SkipTour();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator StationLost_TheOthersBlinkTogether_ThenTheCueReturns()
        {
            yield return Open();
            Calm(Live);
            Live.Select(Letter(Live.SelectedUnit));
            SkipTour();
            var stations = Baskin.Stations(Live.State);
            Assert.AreEqual(3, stations.Count);
            Baskin.CellAt(Live.State, stations[0].X, stations[0].Y).O = null;
            Live.ClearSelection();
            Step(0.3f);
            Assert.IsTrue(cue.Calling);
            CollectionAssert.AreEquivalent(stations.Skip(1).Select(s => (s.X, s.Y)), Board.CueTiles, "kalan ikisi");
            Assert.AreEqual(2, Board.CuePieces.Count);
            Assert.AreEqual(2, Board.CueOutline.Roots.Count, "ikisinin de konturu");
            Assert.IsTrue(Board.CueMarks.All(m => m.Look == RaidCueLook.Thing), "nesne: kontur ve hale");
            Step(4);
            Assert.IsFalse(cue.Calling);
            OneCue("çağrı bitti");
        }
    }
}
