using System;
using System.Collections;
using System.Collections.Generic;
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
    /// Odanın tek işareti gerçek sahnede (ilk saatler planı, aşama 1; bitiş ölçütü): ilk sekiz vardiyanın hiçbir boş anında birden fazla işaret
    /// yanmaz, 20 saniye sonra tam bir tane yanar. Bekleyiş <c>SiginakCue.Advance</c> ile hızlı geçirilir; komutlar oyunun kendi yolundan gider
    /// (<c>GameController.ExecuteBoardCommand</c>), baskınlar sahne yüklenmeden çözülür.
    /// </summary>
    public sealed class DeskCuePlayTests
    {
        static readonly MethodInfo Advance = typeof(SiginakCue).GetMethod("Advance", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly MethodInfo GaugeStep = typeof(SiginakGauges).GetMethod("Advance", BindingFlags.Instance | BindingFlags.NonPublic);
        static SiginakGauges Gauges => BoardPlayKit.Find<SiginakGauges>();
        static SiginakCue cue;
        static Simulation Sim => BoardPlayKit.Sim;
        static SiginakMap Map => BoardPlayKit.Find<SiginakMap>();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            cue = null;
            yield return ShiftPlayKit.End();
        }

        /// <summary>Şu an yanan işaretler (odanın kendi lambaları da sayılır; adaylar tek işarettir).</summary>
        static List<string> Lit()
        {
            var lit = new List<string>();
            var rail = BoardPlayKit.Find<StationKeyRail>();
            var map = Map;
            var regions = ShiftPlayKit.Get<LiberationMapLayer>(map, "layer").Regions.Where(m => m != null && m.CueLevel > 0).Select(m => m.RegionId).ToList();
            if (regions.Count > 0) lit.Add("harita " + string.Join(",", regions));
            // Yanan bölgenin konturu halesiyle amberdir, sönenin halesi kalmaz (SonSalter_IlkSaatler hedef v001/01)
            foreach (var m in ShiftPlayKit.Get<LiberationMapLayer>(map, "layer").Regions)
            {
                var edge = m != null ? ShiftPlayKit.Get<UILineGraphic>(m, "contour") : null;
                if (edge != null && edge.isActiveAndEnabled) Assert.AreEqual(m.CueLevel > 0, edge.HaloWidth > 0, m.RegionId + " konturun halesi");
            }
            foreach (var glow in Glows(map)) if (glow.Level > 0 && glow.isActiveAndEnabled) lit.Add("düğme " + glow.transform.parent.parent.name);
            // Tuşun lambası ile ortak ışık aynı nesneyi yakar
            if (rail[StationKeyRail.Shelter].CueLevel > 0) lit.Add("SIĞINAK");
            else if (rail[StationKeyRail.Desk].CueLevel > 0) lit.Add("MASA");
            else if (ShiftPlayKit.Get<Light>(cue, "lamp").enabled) lit.Add("ışık " + cue.Spot);
            foreach (var a in ShiftPlayKit.Get<SiginakCue.Anchor[]>(cue, "anchors")) if (a.glow != null && a.glow.Level > 0 && !(a.spot == CueSpot.Evrak && ShiftPlayKit.Tray.AttentionLit)) lit.Add("pano " + a.spot); // tepsinin lambası ile kenarı aynı nesne
            var frame = ShiftPlayKit.Get<CueFrame>(cue, "boardFrame");
            if (frame.Level > 0) lit.Add("pano " + cue.Spot);
            foreach (var paper in new[] { BoardPlayKit.Find<SiginakShelterEvent>().View, BoardPlayKit.Find<SiginakServerReward>().View })
                if (paper.Face.Cue.Level > 0) lit.Add("kâğıt " + cue.Spot);
            if (rail[StationKeyRail.Door].Attention) lit.Add("KAPI");
            if (ShiftPlayKit.Tray.AttentionLit) lit.Add("EVRAK");
            var outline = ShiftPlayKit.Get<Corrigible.Game.CueOutline>(cue, "outline");
            if (outline.Shown > 0 && outline.Alpha > 0) lit.Add("kontur " + cue.Spot);
            if (Gauges.Opening) lit.Add("gösterge");
            if (Sim.SiegeSector != null) lit.Add("kuşatma");
            return lit;
        }

        static IEnumerable<CueGlow> Glows(SiginakMap map) => new[]
        {
            ShiftPlayKit.Get<OperationSlip>(map, "slip").ActionCue, ShiftPlayKit.Get<SquadReportSlip>(map, "squadReport").ActionCue,
            ShiftPlayKit.Get<FrontSlip>(map, "frontSlip").ActionCue,
        };

        static void Step(float seconds)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds * 10); i++) Advance.Invoke(cue, new object[] { 0.1f, false });
        }

        /// <summary>Boş bir an: işaret en çok bir tane, 20 saniye sonra tam bir tane.</summary>
        static IEnumerator Idle(string when, DeskJob? job = null)
        {
            yield return BoardPlayKit.WaitFor(() => !BoardPlayKit.Surface.InputBlocked && !Map.RevealPending && !BoardPlayKit.Rig.InTransition, 20, "oda serbest: " + when);
            yield return BoardPlayKit.Frames(3);
            // Açılan gösterge kendi sırasını bitirir: başka işaret onu bekler
            for (int i = 0; i < 400 && Gauges.Opening; i++)
            {
                Advance.Invoke(cue, new object[] { 0.1f, false });
                Assert.LessOrEqual(Lit().Count, 1, when + " gösterge açılırken: " + string.Join(" + ", Lit()));
                GaugeStep.Invoke(Gauges, new object[] { 0.1f, false });
            }
            yield return BoardPlayKit.Frames(2);
            Advance.Invoke(cue, new object[] { 0f, true }); // duruş baştan
            if (job != null) Assert.AreEqual(job.Value, cue.Job, when);
            for (int s = 0; s < 19; s++)
            {
                Step(1);
                Assert.LessOrEqual(Lit().Count, 1, when + " " + s + ". saniye: " + string.Join(" + ", Lit()));
            }
            Step(2);
            var lit = Lit();
            Assert.AreEqual(1, lit.Count, when + ", 20 sn sonra (iş " + cue.Job + "): " + string.Join(" + ", lit));
        }

        /// <summary>İşaret neden susuyor (hata iletisi).</summary>
        static string Why()
        {
            var rig = BoardPlayKit.Rig;
            var s = BoardPlayKit.Surface;
            return "bakış " + rig.Current + ", iş " + cue.Job + ", saat " + cue.Clock.Spot + "/" + cue.Clock.Idle + "/" + cue.Clock.Level + ", girdi " + s.InputBlocked + ", rapor " + s.RaidReportPending +
                ", askı " + rig.InputSuspended + ", kilit " + rig.Locked + ", okuma " + BoardPlayKit.Presenter.Reading + ", harita " + Map.RevealPending + ", yanan " + string.Join(" + ", Lit());
        }

        static void Do(string what, Func<Simulation, ActResult> command)
        {
            var r = BoardPlayKit.Game.ExecuteBoardCommand(command);
            Assert.IsTrue(r.Ok, what + ": " + r.Msg);
        }

        static void WinNext() => Do("baskın", s =>
        {
            var r = s.StartLiberationRaid(s.NextLiberationSector(s.S.Liberation.CurrentRegion).Id);
            if (!r.Ok) return r;
            FacilityRewardPlayKit.WinRaid(s);
            BoardPlayKit.Surface.MarkRaidReportSeen();
            return ActResult.Success();
        });

        static IEnumerator Begin(bool events = false)
        {
            yield return BoardPlayKit.LoadDesk(tune: b => b.shelterEventsEnabled = events);
            cue = BoardPlayKit.Find<SiginakCue>();
            Assert.IsNotNull(cue, "SiginakCue sahnede yok");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator EightShifts_NeverMoreThanOneCue_ExactlyOneAfterTwentySeconds()
        {
            yield return Begin();
            int raids = 0, doors = 0, fronts = 0;
            for (int shift = 0; shift < 8; shift++)
            {
                string v = "vardiya " + (shift + 1);
                yield return Idle(v + " başı");
                if (cue.OtherLamp && Sim.Admission.Group.Count > 0)
                {
                    doors++;
                    Do("adaylar gider", s => s.PassCandidates());
                    yield return Idle(v + " kapıdan sonra");
                }
                if (cue.Job == DeskJob.Front || cue.Job == DeskJob.Watch && Sim.NextLiberationSector(Sim.S.Liberation.CurrentRegion) == null)
                {
                    fronts++; // Gözetim dersini yok sayan oyuncu yeni cepheyi yine seçer
                    Do("cephe", s => s.SelectLiberationRegion(s.LiberationFrontier.First()));
                    yield return Idle(v + " yeni cephe");
                }
                var next = Sim.NextLiberationSector(Sim.S.Liberation.CurrentRegion);
                if (next != null && Sim.LiberationRaidCheck(next.Id) == null)
                {
                    raids++;
                    WinNext();
                    if (!string.IsNullOrEmpty(Sim.Facility?.PendingReward))
                        Do("ödül", s => s.ChooseServerReward(s.Facility.PendingReward, FacilityGear.ChoiceRecipe));
                    yield return Idle(v + " baskından sonra");
                }
                // Dersler burada yapılmaz: işareti yok sayan oyuncu da vardiyayı kapatır
                Do("fiş", s => s.PrintShift());
                yield return Idle(v + " fiş basılı", DeskJob.Receipt);
                Do("dosya", s => s.FileShift(s.Board.ReceiptId));
            }
            Assert.Greater(raids, 2, "sekiz vardiyada baskın");
            Assert.Greater(fronts, 0, "sekiz vardiyada yeni cephe");
            Debug.Log("sekiz vardiya: baskın " + raids + ", kapı " + doors + ", cephe " + fronts);
        }

        /// <summary>Kımıldayan nesnenin kendi sesi çalar, duruşta bir kez.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Nudge_PlaysTheObjectsOwnSound_Once()
        {
            yield return Begin();
            yield return BoardPlayKit.WaitFor(() => !BoardPlayKit.Surface.InputBlocked && !Map.RevealPending && !BoardPlayKit.Rig.InTransition, 20, "oda serbest");
            WinNext();
            FileShift();
            WinNext();
            yield return Idle("V.002 masa", DeskJob.Armor);
            Assert.AreEqual(CueSpot.ShelterKey, cue.Spot);
            Advance.Invoke(cue, new object[] { 0f, true });
            var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<Corrigible.Game.Audio.SoundBank>("Assets/Corrigible/Settings/SoundBank.asset").Cue(Corrigible.Game.Audio.Cue.SwitchClack).clip;
            List<AudioSource> Playing() => UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(s => s.isPlaying && s.clip == clip).ToList();
            yield return BoardPlayKit.WaitFor(() => Playing().Count == 0, 5, "önceki ses bitti");
            Step(19);
            Assert.IsEmpty(Playing(), "20 saniyeden önce ses yok");
            Step(2);
            var heard = Playing();
            Assert.AreEqual(1, heard.Count);
            Assert.AreNotEqual(0, heard[0].panStereo, "ses tuşun yanından gelir");
            yield return BoardPlayKit.WaitFor(() => Playing().Count == 0, 5, "ses bitti");
            Step(23);
            Assert.IsEmpty(Playing(), "ikinci kımıldama sessiz");
        }

        static void FileShift()
        {
            Do("fiş", s => s.PrintShift());
            Do("dosya", s => s.FileShift(s.Board.ReceiptId));
        }

        static bool DoorCalls => BoardPlayKit.Find<StationKeyRail>()[StationKeyRail.Door].Attention;

        /// <summary>
        /// Oyuncu hep işaretin gösterdiğini yapar; olaylar ve dersler açık. Hiçbir anda iki işaret yanmaz, 20 saniye sonra hep bir tane yanar, oyun hiç
        /// tıkanmaz.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator EightShifts_FollowingTheCue_WithEventsAndLessons()
        {
            yield return Begin(true);
            var done = new Dictionary<DeskJob, int>();
            for (int step = 0; Sim.S.Day < 8 && step < 90; step++)
            {
                string at = "V." + (Sim.S.Day + 1).ToString("000") + " adım " + step;
                if (Sim.PendingShelterEvent != null || !string.IsNullOrEmpty(Sim.Facility?.PendingReward))
                    yield return BoardPlayKit.WaitFor(() => DoorCalls, 20, "kâğıt kapıya geldi: " + at);
                yield return Idle(at);
                if (cue.OtherLamp && Sim.Admission.Group.Count > 0)
                {
                    string id = Sim.Admission.Group[0].Resident.Id;
                    Do("aday", s => s.Board.People.Count(p => p.Alive) < s.B.boardResidentCapacity ? s.ChooseCandidate(id) : s.PassCandidates());
                    continue;
                }
                var job = cue.Job;
                done[job] = done.TryGetValue(job, out int n) ? n + 1 : 1;
                switch (job)
                {
                    case DeskJob.Event:
                        Assert.GreaterOrEqual(Sim.PendingShelterEvent.OpenedShift, 5, "ilk sığınak olayı V.006'dan önce gelmez");
                        Do("olay", s => s.DecideShelterEvent(s.ShelterEventOptions().First(o => s.ShelterEventDecisionCheck(o.Id) == null).Id)); break;
                    case DeskJob.Reward: Do("ödül", s => s.ChooseServerReward(s.Facility.PendingReward, FacilityGear.ChoiceRecipe)); break;
                    case DeskJob.Raid: WinNext(); break;
                    case DeskJob.Front: Do("cephe", s => s.SelectLiberationRegion(s.LiberationFrontier.First())); break;
                    case DeskJob.Equip: Do("zırhı tak", s => s.EquipResident(DeskJobFinder.FreeArmor(s).Id, DeskJobFinder.BareRaider(s).Id)); break;
                    case DeskJob.Armor: Do("zırh emri", s => s.QueueProduction("armor")); break;
                    case DeskJob.Order: Do("malzeme", s =>
                    {
                        string kind = BoardCue.MissingMaterial(s);
                        return s.ReserveProductionMaterial(kind, s.BoardRecipes.First(r => r.Id == s.Board.Orders[0].RecipeId).Inputs.First(i => i.Kind == kind).Quantity);
                    }); break;
                    case DeskJob.Watch: Do("gözetim", s => s.AssignResident(s.Board.People.First(p => p.Job == "rest" && s.AssignResidentCheck(p.Id, "watch") == null).Id, "watch")); break;
                    case DeskJob.Develop: Do("gelişim", s =>
                    {
                        string track = PlanningBoardData.DevelopTracks[DeskJobFinder.FreeTrack(s)];
                        return s.DevelopResident(s.Board.People.First(p => p.Job == "rest" && !s.Admission.File(p.Id).Founder && s.DevelopResidentCheck(p.Id, track) == null).Id, track);
                    }); break;
                    case DeskJob.Crew: Do("kadro", s =>
                    {
                        string free = PlanningBoardData.FieldJobs.First(j => !s.Board.People.Any(p => p.Alive && p.Job == j));
                        return s.AssignResident(s.Board.People.First(p => p.Job == "rest" && s.AssignResidentCheck(p.Id, free) == null).Id, free);
                    }); break;
                    case DeskJob.Shift: Do("fiş", s => s.PrintShift()); break;
                    case DeskJob.Receipt: Do("dosya", s => s.FileShift(s.Board.ReceiptId)); break;
                    default: Assert.Fail(at + ": beklenmeyen iş " + job + " (" + Sim.BoardPlanCheck() + ")"); break;
                }
            }
            string all = string.Join(", ", done.Select(p => p.Key + " " + p.Value));
            Debug.Log("işareti izleyen sekiz vardiya: " + all);
            Assert.AreEqual(8, Sim.S.Day, "sekiz vardiya bitti: " + all);
            foreach (var job in new[] { DeskJob.Event, DeskJob.Reward, DeskJob.Armor, DeskJob.Equip, DeskJob.Watch, DeskJob.Raid }) Assert.IsTrue(done.ContainsKey(job), job + " hiç sorulmadı: " + all);
        }

        /// <summary>V.002: boş yuva → kancadaki defter → açık sayfada tarif → depodaki malzemeler → masaya dönüş.</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator ArmorLesson_ShowsTheNeed_ThenTheBook_TheRecipe_AndTheMaterials()
        {
            yield return Begin();
            WinNext();
            FileShift();
            WinNext();
            yield return Idle("V.002 masa", DeskJob.Armor);
            Assert.AreEqual(CueSpot.ShelterKey, cue.Spot);
            BoardPlayKit.Book.SetSpread(1); // oyuncu defteri başka sayfada bırakmış
            BoardPlayKit.Rig.Focus(SiginakPose.Shelf);
            yield return BoardPlayKit.WaitFor(() => !BoardPlayKit.Rig.InTransition && !BoardPlayKit.Surface.InputBlocked, 10, "pano");
            yield return BoardPlayKit.Frames(2);
            Step(1);
            Assert.AreEqual(CueSpot.ArmorSlot, cue.Spot, "önce ihtiyaç: boş yuva");
            var frame = ShiftPlayKit.Get<CueFrame>(cue, "boardFrame");
            var bare = DeskJobFinder.BareRaider(Sim);
            Assert.Less(Vector3.Distance(frame.transform.position, BoardPlayKit.Board.CardFor(bare.Id).transform.position), 0.15f, "çerçeve zırhsız kişinin cebinde");
            yield return Idle("pano", DeskJob.Armor);
            Assert.AreEqual(CueSpot.Book, cue.Spot, "sonra araç: defter");
            Assert.AreEqual(0, BoardPlayKit.Book.Spread, "defter zırh sayfasında açılacak");
            BoardPlayKit.Book.Open();
            yield return BoardPlayKit.WaitFor(() => BoardPlayKit.Book.State == BookState.Open, 5, "defter açık");
            yield return BoardPlayKit.Frames(2);
            Step(2);
            Assert.AreEqual(CueSpot.Recipe, cue.Spot);
            Assert.AreEqual(1, Lit().Count, string.Join(" + ", Lit()));
            BoardPlayKit.Book.SetSpread(1);
            Step(25);
            Assert.AreEqual(CueSpot.None, cue.Spot, "başka sayfa okunurken işaret susar");
            BoardPlayKit.Book.Close();
            Do("zırh emri", s => s.QueueProduction("armor"));
            yield return BoardPlayKit.WaitFor(() => BoardPlayKit.Book.State == BookState.Closed, 5, "defter kapandı");
            foreach (string kind in new[] { "metal", "kumas" })
            {
                yield return Idle(kind, DeskJob.Order);
                Assert.AreEqual(CueSpot.Material, cue.Spot);
                Assert.Less(Vector3.Distance(frame.transform.position, BoardPlayKit.Board.CardFor(kind).transform.position), 0.03f, "çerçeve " + kind + " kartında");
                Do(kind, s => s.ReserveProductionMaterial(kind, kind == "metal" ? 2 : 1));
            }
            yield return Idle("emir tamam", DeskJob.Shift);
            Assert.AreEqual(CueSpot.BackPlate, cue.Spot);
        }

        /// <summary>Yanıtsız kalan ders o vardiya çekilir: 45 saniyenin satırından sonra şalter yanar.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator IgnoredLesson_StepsAside_AfterItsLine()
        {
            yield return Begin();
            WinNext();
            FileShift();
            WinNext();
            yield return Idle("V.002 masa", DeskJob.Armor);
            int before = ShiftPlayKit.Telex.Lines.Count;
            Step(26);
            Assert.AreEqual(before + 1, ShiftPlayKit.Telex.Lines.Count);
            Assert.AreEqual(DeskJobFinder.Line(DeskJob.Armor), ShiftPlayKit.Telex.Lines[before].message);
            yield return Idle("dersten sonra", DeskJob.Shift);
            Assert.AreEqual(CueSpot.Cover, cue.Spot);
        }

        /// <summary>
        /// Ödül okunmadan vardiya kapanır ve olay açılır: çekmecede tek kâğıt (olay) durur, tuş → çekmece → satır → KARAR → şalter sırayla çağırır;
        /// karar gidince ödül kapıya kendisi gelir.
        /// </summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator Door_OnePaperAtATime_EventFirst_ThenTheReward()
        {
            yield return Begin(true);
            var ev = BoardPlayKit.Find<SiginakShelterEvent>();
            var reward = BoardPlayKit.Find<SiginakServerReward>();
            void Decide() => Do("olay", s => s.DecideShelterEvent(s.ShelterEventOptions().First(o => s.ShelterEventDecisionCheck(o.Id) == null).Id));
            for (int guard = 0; string.IsNullOrEmpty(Sim.Facility.PendingReward) && guard < 12; guard++)
            {
                if (Sim.PendingShelterEvent != null) Decide();
                if (Sim.Admission.Group.Count > 0) Do("adaylar", s => s.PassCandidates());
                WinNext();
                if (string.IsNullOrEmpty(Sim.Facility.PendingReward)) FileShift();
            }
            if (Sim.PendingShelterEvent == null)
            {
                yield return BoardPlayKit.WaitFor(() => reward.View.State == ShelterEventPaperView.Where.Door, 20, "ödül çekmecede");
                Assert.AreEqual(DeskJob.Reward, cue.Job);
                BoardPlayKit.Rig.Focus(SiginakPose.Desk); // bölge bitince kamera haritaya geçmişti
                yield return Idle("ödül masadan");
                Assert.AreEqual(CueSpot.DoorKey, cue.Spot, Why());
            }
            for (int guard = 0; Sim.PendingShelterEvent == null && guard < 8; guard++) FileShift();
            Assert.IsNotNull(Sim.PendingShelterEvent, "kurulum: olay açıldı");
            if (Sim.Admission.Group.Count > 0) Do("adaylar", s => s.PassCandidates());
            yield return BoardPlayKit.WaitFor(() => ev.View.State == ShelterEventPaperView.Where.Door, 20, "olay çekmecede");
            Assert.AreEqual(ShelterEventPaperView.Where.Hidden, reward.View.State, "ödül dışarıda bekler");
            BoardPlayKit.Rig.Focus(SiginakPose.Desk);
            yield return Idle("olay masadan", DeskJob.Event);
            Assert.AreEqual(CueSpot.DoorKey, cue.Spot, Why());

            BoardPlayKit.Find<SiginakAdmission>().Enter();
            yield return BoardPlayKit.WaitFor(() => BoardPlayKit.Rig.Current == SiginakPose.Door && !BoardPlayKit.Rig.InTransition, 8, "kapı");
            yield return Idle("kapıda", DeskJob.Event);
            Assert.AreEqual(CueSpot.Drawer, cue.Spot);
            // Çekmeceyi işaret değil kendisi kımıldatır (PassDrawer.Nudge; PassDrawerTests): bekleyen belgenin camı yanar
            Assert.IsTrue(ShiftPlayKit.Drawer.CanNudge, "kapıda, boşta: çekmece kımıldayabilir");
            Assert.AreEqual(DocDrawerState.DocWaiting, ShiftPlayKit.Drawer.State);
            yield return ShiftPlayKit.TakeFromDoor(ev.View, "olay");
            Assert.IsTrue(ev.View.InHand);
            Step(2);
            Assert.AreEqual(CueSpot.PaperRows, cue.Spot);
            int row = Enumerable.Range(0, ev.Last.Rows.Count).First(i => ev.Last.Rows[i].Enabled);
            Assert.IsTrue(ev.Select(row));
            Step(2);
            Assert.AreEqual(CueSpot.PaperConfirm, cue.Spot);
            Assert.IsTrue(ev.Confirm());
            Step(2);
            Assert.AreEqual(0, ev.View.Face.Cue.Level, "karar verilince kâğıttaki işaret söner");
            yield return BoardPlayKit.WaitFor(() => ev.View.State == ShelterEventPaperView.Where.Outbox && !BoardPlayKit.Rig.InTransition, 8, "karar çekmecede");
            Assert.AreEqual(ShelterEventPaperView.Where.Hidden, reward.View.State);
            Assert.AreEqual(SiginakPose.DocRead, BoardPlayKit.Rig.Current, "karardan sonra kamera kolun yanında kalır");
            yield return Idle("kol");
            Assert.AreEqual(CueSpot.DrawerSwitch, cue.Spot);
            yield return ShiftPlayKit.SendFromDrawer(ev.View, "olay");
            Assert.IsNull(Sim.PendingShelterEvent, "kurulum: karar zincir olayı açmadı");
            yield return BoardPlayKit.WaitFor(() => reward.View.State == ShelterEventPaperView.Where.Door, 20, "ödül kapıya kendisi geldi");
            yield return Idle("ödül kapıda", DeskJob.Reward);
            Assert.AreEqual(CueSpot.Drawer, cue.Spot);
        }

        /// <summary>
        /// Ödül olayı beklerken karar gönderilmeden vardiya dosyalanır: fiş yoldayken kapı vurmaz; kapanış bitince ödül bir kez gelir.
        /// </summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator HeldReward_DoesNotKnock_WhileTheSlipIsBeingFiled()
        {
            yield return Begin(true);
            var ev = BoardPlayKit.Find<SiginakShelterEvent>();
            var reward = BoardPlayKit.Find<SiginakServerReward>();
            void Decide() => Do("olay", s => s.DecideShelterEvent(s.ShelterEventOptions().First(o => s.ShelterEventDecisionCheck(o.Id) == null).Id));
            for (int guard = 0; string.IsNullOrEmpty(Sim.Facility.PendingReward) && guard < 12; guard++)
            {
                if (Sim.PendingShelterEvent != null) Decide();
                if (Sim.Admission.Group.Count > 0) Do("adaylar", s => s.PassCandidates());
                WinNext();
                if (string.IsNullOrEmpty(Sim.Facility.PendingReward)) FileShift();
            }
            for (int guard = 0; Sim.PendingShelterEvent == null && guard < 8; guard++) FileShift();
            Assert.IsNotNull(Sim.PendingShelterEvent, "kurulum: olay açıldı");
            if (Sim.Admission.Group.Count > 0) Do("adaylar", s => s.PassCandidates());
            yield return BoardPlayKit.WaitFor(() => ev.View.State == ShelterEventPaperView.Where.Door, 20, "olay çekmecede");
            yield return ShiftPlayKit.TakeFromDoor(ev.View, "olay");
            Assert.IsTrue(ev.Select(Enumerable.Range(0, ev.Last.Rows.Count).First(i => ev.Last.Rows[i].Enabled)));
            Assert.IsTrue(ev.Confirm());
            yield return BoardPlayKit.WaitFor(() => ev.View.State == ShelterEventPaperView.Where.Outbox && !BoardPlayKit.Rig.InTransition, 8, "karar çekmecede");
            Assert.IsNull(Sim.PendingShelterEvent, "kurulum: karar zincir olayı açmadı");
            BoardPlayKit.Rig.Focus(SiginakPose.Desk);
            yield return BoardPlayKit.WaitFor(() => !BoardPlayKit.Rig.InTransition, 5, "masa");
            yield return ShiftPlayKit.PrintToTongue();
            yield return ShiftPlayKit.TakeToHand();
            bool early = false, filed = false;
            var filing = ShiftPlayKit.FileOnEvrak();
            var desk = BoardPlayKit.Desk;
            var watch = desk.StartCoroutine(Watch());
            IEnumerator Watch()
            {
                while (true)
                {
                    if (desk.ShiftFiling) { filed = true; early |= reward.View.State != ShelterEventPaperView.Where.Hidden; }
                    yield return null;
                }
            }
            yield return filing;
            yield return BoardPlayKit.WaitFor(() => !desk.ShiftFiling, 20, "dosyalama bitti");
            desk.StopCoroutine(watch);
            Assert.IsTrue(filed, "dosyalama izlendi");
            Assert.IsFalse(early, "fiş yoldayken ödül gelmez");
            if (Sim.PendingShelterEvent == null)
                yield return BoardPlayKit.WaitFor(() => reward.View.State == ShelterEventPaperView.Where.Door, 20, "ödül kapıya geldi");
        }

        /// <summary>Fiş basılınca kapı kapanır: lambası yanan kapıya çağrılmaz, satır fişi söyler.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator PrintedSlip_WithApplicantsWaiting_CallsForTheSlip_NotTheClosedDoor()
        {
            yield return Begin();
            for (int guard = 0; Sim.Admission.Group.Count == 0 && guard < 8; guard++) FileShift();
            Assert.Greater(Sim.Admission.Group.Count, 0, "kurulum: adaylar kapıda");
            yield return Idle("adaylar kapıda");
            Assert.AreEqual(CueSpot.DoorKey, cue.Spot, Why());
            Do("fiş", s => s.PrintShift());
            int before = ShiftPlayKit.Telex.Lines.Count;
            yield return Idle("fiş basılı", DeskJob.Receipt);
            Assert.AreEqual(CueSpot.None, cue.Spot, Why());
            Assert.AreEqual(DeskJobFinder.Line(DeskJob.Receipt), ShiftPlayKit.Telex.Lines[ShiftPlayKit.Telex.Lines.Count - 1].message);
            Assert.Greater(ShiftPlayKit.Telex.Lines.Count, before);
        }

        /// <summary>İlk iz: göstergenin örtüsü kendi sırasını oynar, kişinin haberi panoda; sonra sıradaki işin işareti döner.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator FirstTrace_OpensTheGauge_ThenThePerson_ThenTheJobReturns()
        {
            yield return Begin(true);
            yield return Idle("başta", DeskJob.Raid);
            var traced = Sim.Board.People.Last(p => p.Job == "rest");
            Sim.Admission.File(traced.Id).ClueCount = 1; // kurulum
            Sim.Shelter.Exposure = 1;
            Do("bir komut", s => s.QueueProduction("armor")); // iş ve haber yalnız komutla yeniden aranır
            Do("bir komut", s => s.CancelProduction(s.Board.Orders.Last().Id));
            yield return BoardPlayKit.WaitFor(() => Gauges.Opening, 5, "İFŞA açılıyor");
            Step(3);
            Assert.AreEqual(CueSpot.None, cue.Spot, "açılış sürerken iş işareti yok");
            yield return Idle("göstergeden sonra", DeskJob.Raid);
            Assert.AreEqual(CueSpot.Region, cue.Spot);
            BoardPlayKit.Rig.Focus(SiginakPose.Shelf);
            yield return BoardPlayKit.WaitFor(() => !BoardPlayKit.Rig.InTransition && !BoardPlayKit.Surface.InputBlocked, 10, "pano");
            yield return BoardPlayKit.Frames(2);
            Step(2);
            Assert.AreEqual(CueSpot.TracedPerson, cue.Spot);
            Step(5);
            yield return Idle("pano", DeskJob.Raid);
            Assert.AreEqual(CueSpot.BackPlate, cue.Spot);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator FirstShift_CueFollowsTheView_AndSpeaksOnceAt45()
        {
            yield return Begin();
            var telex = ShiftPlayKit.Telex;
            yield return Idle("masa", DeskJob.Raid);
            Assert.AreEqual(CueSpot.Region, cue.Spot);
            int before = telex.Lines.Count;
            Step(30);
            Assert.AreEqual(before + 1, telex.Lines.Count, "45 sn'de tek satır");
            Assert.AreEqual(DeskJobFinder.Line(DeskJob.Raid), telex.Lines[telex.Lines.Count - 1].message);

            BoardPlayKit.Rig.Focus(SiginakPose.Map);
            yield return BoardPlayKit.WaitFor(() => Map.SlipOpen && !BoardPlayKit.Rig.InTransition, 10, "görev fişi açık");
            yield return Idle("harita", DeskJob.Raid);
            Assert.AreEqual(CueSpot.SlipAction, cue.Spot);
            Step(60);
            Assert.AreEqual(before + 1, telex.Lines.Count, "satır yinelenmez");

            BoardPlayKit.Rig.Focus(SiginakPose.Shelf);
            yield return Idle("pano", DeskJob.Raid);
            Assert.AreEqual(CueSpot.BackPlate, cue.Spot);

            BoardPlayKit.Rig.Focus(SiginakPose.Desk);
            Do("yarım iş emri", s => s.QueueProduction("armor"));
            yield return Idle("yarım iş emri", DeskJob.Order);
            Assert.AreEqual(CueSpot.ShelterKey, cue.Spot);
            Do("iptal", s => s.CancelProduction(s.Board.Orders.Last().Id));
            WinNext();
            yield return Idle("baskından sonra", DeskJob.Shift);
            Assert.AreEqual(CueSpot.Cover, cue.Spot);
        }

        /// <summary>Duran oyuncuda nesnenin gerçekten kımıldadığı (ekrana çizilen değer) ve yerine oturduğu.</summary>
        static IEnumerator Moves(string what, Func<float> read)
        {
            yield return BoardPlayKit.WaitSeconds(0.9f); // süren kımıldama bitsin
            float rest = read(), most = 0;
            Advance.Invoke(cue, new object[] { 0f, true });
            for (int i = 0; i < 201; i++) Advance.Invoke(cue, new object[] { 0.1f, false });
            float until = Time.unscaledTime + 0.9f;
            while (Time.unscaledTime < until)
            {
                yield return new WaitForEndOfFrame();
                most = Mathf.Max(most, Mathf.Abs(read() - rest));
            }
            Assert.Greater(most, 1e-4f, what + " kımıldamalı");
            Assert.AreEqual(rest, read(), 1e-4f, what + " yerine oturmalı");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Nudge_ReallyMovesTheObject_FromEveryView()
        {
            yield return Begin();
            var map = Map;
            BoardPlayKit.Rig.Focus(SiginakPose.Map);
            yield return BoardPlayKit.WaitFor(() => Map.SlipOpen && !BoardPlayKit.Rig.InTransition, 10, "görev fişi açık");
            yield return Idle("harita", DeskJob.Raid);
            var slipFace = ShiftPlayKit.Get<RectTransform>(ShiftPlayKit.Get<OperationSlip>(map, "slip"), "actionFace");
            yield return Moves("görev fişinin düğmesi", () => slipFace.anchoredPosition.x);
            foreach (var glow in Glows(map)) Assert.IsNotNull(ShiftPlayKit.Get<RectTransform>(glow, "face"), "titreyen yüz bağlı: " + glow.transform.parent.parent.name);

            BoardPlayKit.Rig.Focus(SiginakPose.Shelf);
            yield return Idle("pano", DeskJob.Raid);
            var anchors = ShiftPlayKit.Get<SiginakCue.Anchor[]>(cue, "anchors");
            foreach (var spot in new[] { CueSpot.BackPlate, CueSpot.Order, CueSpot.Crew }) Assert.IsNotNull(anchors.First(a => a.spot == spot).shake, "panoda titreyen parça: " + spot);
            foreach (var spot in new[] { CueSpot.BackPlate, CueSpot.Order, CueSpot.Crew }) Assert.IsNotNull(anchors.First(a => a.spot == spot).glow, "panoda çerçeve: " + spot);
            var plate = anchors.First(a => a.spot == CueSpot.BackPlate).shake;
            yield return Moves("MASAYA DÖN levhası", () => plate.position.y);

            Do("yarım iş emri", s => s.QueueProduction("armor"));
            yield return Idle("yarım iş emri", DeskJob.Order);
            Assert.AreEqual(CueSpot.Material, cue.Spot, "eksik malzemenin kartı");
            var metal = BoardPlayKit.Board.CardFor("metal").transform;
            yield return Moves("malzeme kartı", () => metal.position.y);
            Do("iptal", s => s.CancelProduction(s.Board.Orders.Last().Id));
            BoardPlayKit.Book.Open();
            yield return BoardPlayKit.Frames(2);
            Step(25);
            Assert.AreEqual(CueSpot.None, cue.Spot, "defter açıkken işaret susar");
            BoardPlayKit.Book.Close();

            BoardPlayKit.Rig.Focus(SiginakPose.Desk);
            WinNext();
            BoardPlayKit.Rig.Focus(SiginakPose.Map);
            yield return Idle("baskından sonra harita", DeskJob.Shift);
            Assert.AreEqual(CueSpot.DeskKey, cue.Spot, "haritadan şalter görünmez: MASA tuşu çağırır");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Cue_IsPresentationOnly_AndLeavesTheRoomAsItWas()
        {
            yield return Begin();
            var before = BoardPlayKit.Snapshot();
            var sw = ShiftPlayKit.Switch;
            WinNext();
            before = BoardPlayKit.Snapshot();
            yield return Idle("baskından sonra", DeskJob.Shift);
            Step(30);
            yield return BoardPlayKit.WaitSeconds(1);
            Assert.AreEqual(ShiftSwitch.State.Idle, sw.Current, "tıkırdama kapağı açmaz");
            Assert.AreEqual(before, BoardPlayKit.Snapshot(), "işaret komut yazmaz, RNG çekmez");
            cue.enabled = false;
            Assert.IsEmpty(Lit(), "işaret kapanınca her şey söner");
            foreach (var glow in Glows(Map)) Assert.AreEqual(0, glow.Level);
        }
    }
}
