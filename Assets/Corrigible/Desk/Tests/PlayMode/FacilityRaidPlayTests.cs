using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using K = Corrigible.Desk.Tests.FacilityPlayKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis baskını oyunda (aşama 3; Docs/TESIS-BASKINLARI-TASARIMI.md §3.3–3.6, §11.5): karargâhın ilk kanadı
    /// baştan sona (hedef, kaçışta kapıdan tahliye, sonuç kartı, operasyon raporu); baskın ortasında kaydet/çık ve devam (oda baştan);
    /// sonuç kartında çık ve devam (kart gösterilmez, sonuç yazılır); kaçıştan önce süre sonu. Ek 5 (Ek5-A7b): kanadın tek odası saldırı
    /// odasıdır (pafta çevirme, GEÇ ve dönüş odaları yok; kapıda Çık ile çıkar, Ek5-S7 c); süre kaçıştan önce dolarsa baskın onaysız kaybedilir
    /// (Ek5-V75). Tesis tek baskın kipidir; masa asset dengesiyle kurulur (söküm asset'in değişmediğini doğrular); kayıtlar test klasörüne gider.
    /// </summary>
    public sealed class FacilityRaidPlayTests
    {
        [UnityTearDown] public IEnumerator Teardown()
        {
            yield return K.UnloadRaid();
            yield return BoardPlayKit.TearDown();
        }

        /// <summary>Masayı kurar (asset dengesi), harekâtın ilk sektörüne baskın emri verir, tahtayı bekler.</summary>
        static IEnumerator Open()
        {
            yield return BoardPlayKit.LoadDesk();
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            var sim = BoardPlayKit.Sim;
            var next = sim.NextLiberationSector(sim.S.Liberation.CurrentRegion);
            Assert.IsNotNull(next, "alınacak sektör yok");
            var started = BoardPlayKit.Game.StartLiberationRaid(next.Id);
            Assert.IsTrue(started.Ok, started.Msg);
            Debug.Log("[FacilityRaidPlayTests] baskın " + next.Id);
            yield return K.Source();
            Assert.IsTrue(FacilityRaidSession.Applies(sim));
            Assert.IsNotNull(K.Live.State.Room, "tesis odası");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator HeadwaterOrder_ShowsFlameRobotOnTheTargetBoard()
        {
            yield return BoardPlayKit.LoadDesk(tune: FacilityRewardPlayKit.Tune);
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            var sim = BoardPlayKit.Sim;
            FacilityRegionPlayKit.Reach(sim, "sa");
            var slip = LiberationMapBuilder.Slip(sim, "sa");
            Assert.AreEqual("Alev robotu", slip.Fields.Single(f => f.Label == Loc.T("İMZA")).Value);
            var next = sim.NextLiberationSector("sa");
            Assert.IsTrue(BoardPlayKit.Game.StartLiberationRaid(next.Id).Ok);
            Assert.AreEqual("alev", sim.S.Raid.Params.Signature);
            yield return K.Source();
            var src = K.Live;
            // Ek 5: tek oda; hedef tahtası saldırı odasıdır (sürüm 15'te iki GEÇ'ten sonra)
            Assert.IsTrue(Baskin.IsAttackRoom(src.State), "saldırı odası");
            var unit = src.State.Units.First(u => u.Type == "alev" && Baskin.OnBoard(u));
            // Hedefi olmayan makine niyetsiz yaklaşır (kayıt 27); niyeti varsa alevdir
            foreach (var i in Baskin.Intents(src.State).Where(i => i.Unit == unit.Id)) Assert.AreEqual("flame", i.Kind);
            var piece = K.Board.UnitPiece(unit.Id);
            Assert.IsNotNull(piece);
            Assert.AreEqual("alev", piece.Kind);
            // Ek5-S68 (b), Ek5-C2: "Alev ağzı" yeniden modelde (Tools/ek4/baskin_glb.py memenin ucuna adlı boş düğüm ekler)
            Assert.IsTrue(piece.GetComponentsInChildren<Transform>(true).Any(part => part.name == "Alev ağzı"), "tahtadaki parça Alev robotunun modelini kullanır");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator SilentAgent_ChangesTeamAtTheConsole_AndIsReportedMissing()
        {
            yield return BoardPlayKit.LoadDesk(seed: 79, tune: b =>
            {
                FacilityRewardPlayKit.Tune(b);
                b.infiltratorFieldEnabled = true;
                b.liberationRegionEvents = false;
                b.admissionKnockMin = b.admissionKnockMax = 1;
                b.candidateTier0Robot = b.candidateTier1Robot = b.candidateTier2Robot = 1;
                b.traceDelayMin = b.traceDelayMax = 6;
                b.boardStartSupplies = b.boardSuppliesCapacity = 100;
            });
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            var sim = BoardPlayKit.Sim;
            string region = sim.S.Liberation.CurrentRegion;
            while (sim.NextLiberationSector(region).MissionKind != "server")
            {
                Assert.IsTrue(sim.StartLiberationRaid(sim.NextLiberationSector(region).Id).Ok);
                FacilityRewardPlayKit.WinRaid(sim);
                FacilityRewardPlayKit.Close(sim);
            }
            // İlk grup güvenceli. Sonraki grubun kimliği yalnız test dengesinden bilinir.
            for (int group = 0; group < 2; group++)
            {
                for (int shift = 0; sim.Admission.Group.Count == 0 && shift < 8; shift++) FacilityRewardPlayKit.Close(sim);
                Assert.IsNotEmpty(sim.Admission.Group);
                if (group == 0) Assert.IsTrue(sim.PassCandidates().Ok);
            }
            string id = sim.Admission.Group[0].Resident.Id;
            Assert.IsTrue(sim.ChooseCandidate(id).Ok);
            var person = sim.Board.Person(id);
            while (person.Down > 0) FacilityRewardPlayKit.Close(sim);
            var own = sim.Board.Equipment.FirstOrDefault(e => e.OwnerId == id && e.Kind.StartsWith("kit_"));
            string role = own == null ? "tek" : own.Kind.Substring(4);
            if (own == null) Assert.IsTrue(sim.EquipResident(sim.Board.Equipment.First(e => e.Kind == "kit_" + role && !e.Bound).Id, id).Ok);
            Assert.IsTrue(sim.AssignResident(id, role).Ok);
            Assert.IsTrue(BoardPlayKit.Game.StartLiberationRaid(sim.NextLiberationSector(region).Id).Ok);
            yield return K.Source();
            var src = K.Live;
            // Ek 5: konsol saldırı odasında (sürüm 15'te iki GEÇ'ten sonraki hedef odası)
            Assert.IsTrue(Baskin.IsAttackRoom(src.State), "saldırı odası");
            K.Calm(src);
            var specialist = src.State.Units.Single(u => u.PersonId == id);
            Assert.IsTrue(Baskin.IsSpecialist(specialist));
            yield return K.EndTurnConfirmed(src);
            Assert.IsTrue(Baskin.IsSpecialist(specialist));
            yield return K.EndTurnConfirmed(src);
            Assert.IsTrue(Baskin.IsTurncoat(specialist));
            Assert.IsTrue(src.Current.Team.Any(c => c.Name == person.Name && c.DownText == Loc.T("TARAF DEĞİŞTİRDİ")));
            Assert.IsTrue(src.Current.Log.Any(l => l.Text.Contains(person.Name) && l.Text.Contains("taraf değiştirdi")));
            src.Retreat();
            src.Retreat();
            yield return BoardPlayKit.WaitFor(() => src.Current.Finished, 5, "sonuç kartı");
            yield return BoardPlayKit.WaitSeconds(.8f);
            src.Continue();
            yield return BoardPlayKit.WaitFor(() => K.Live == null, 8, "masa dönüşü");
            Assert.IsFalse(person.Alive);
            Assert.IsTrue(OperationReportBuilder.Build(sim).Results.Any(row => row.Value == Loc.T("Sızmacı tesiste kaldı")));
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Marksman_IsEarnedInTheRaidReport_AndExtendsTheNextAmbush()
        {
            yield return BoardPlayKit.LoadDesk(tune: b =>
            {
                FacilityRewardPlayKit.Tune(b);
                b.facilityTitlesEnabled = true;
                b.facilityMarksmanAt = 1;
                b.liberationRegionEvents = false;
            });
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            var sim = BoardPlayKit.Sim;
            var first = sim.NextLiberationSector(sim.S.Liberation.CurrentRegion);
            Assert.IsTrue(BoardPlayKit.Game.StartLiberationRaid(first.Id).Ok);
            yield return K.Source();
            var src = K.Live;
            K.Calm(src); K.Floor(src);
            // Kayıt 28: roller yok; pusuyu 1. cepteki kişi kurar (seçim tuşu cep sırası '1'), unvan kişiye (PersonId) yazılır
            var ambusher = K.Team(src, "tek");
            string ambusherId = ambusher.PersonId;
            K.Put(ambusher, 1, 3);
            K.Put(K.Team(src, "emp"), 1, 4);
            K.Put(K.Team(src, "ana"), 1, 5);
            var machine = K.AddMachine(src, "dron", 4, 3);
            machine.Hp = 1;
            machine.Idle = true;
            src.Select(K.Letter(ambusher));
            Assert.AreEqual(K.Letter(ambusher), src.Selected, "1. cepteki kişi seçilemedi");
            yield return K.ArmByKey(src, Baskin.ActAmbush);
            K.ClickTile(2, 3);
            yield return K.EndTurnConfirmed(src);
            Assert.IsTrue(machine.Dead, "pusu isabeti");

            yield return K.PlayWing(src, new List<string>());
            yield return BoardPlayKit.WaitSeconds(.8f);
            src.Continue();
            yield return BoardPlayKit.WaitFor(() => K.Live == null, 8, "baskın kapanmadı");
            Assert.IsTrue(sim.S.RaidLog.Last().Success);
            var winner = sim.S.RaidLog.Last().LiberationReward.Squad.Single(s => s.PersonId == ambusherId);
            Assert.AreEqual(FacilityTitle.Marksman, winner.NewTitles);
            Assert.IsTrue(OperationReportBuilder.Build(sim).Results.Any(r => r.Value?.Contains("Yeni unvan · Nişancı") == true));

            FacilityRewardPlayKit.Close(sim);
            var second = sim.NextLiberationSector(sim.S.Liberation.CurrentRegion);
            Assert.IsTrue(BoardPlayKit.Game.StartLiberationRaid(second.Id).Ok);
            yield return K.Source();
            src = K.Live;
            K.Calm(src); K.Floor(src);
            var holder = K.Team(src, "tek");
            Assert.AreEqual(ambusherId, holder.PersonId, "unvanlı kişi ikinci baskında da 1. cepte");
            K.Put(holder, 1, 3);
            K.Put(K.Team(src, "emp"), 1, 4);
            K.Put(K.Team(src, "ana"), 1, 5);
            var farMachine = K.AddMachine(src, "dron", 7, 3);
            farMachine.Hp = 1;
            farMachine.Idle = true;
            src.Select(K.Letter(holder));
            yield return K.ArmByKey(src, Baskin.ActAmbush);
            K.ClickTile(2, 3);
            Assert.AreEqual(6, Baskin.AmbushLine(src.State, holder).Count);
            StringAssert.Contains("6 kare", FacilityMoveText.Detail(src.State, holder, Baskin.ActAmbush));
            yield return K.EndTurnConfirmed(src);
            Assert.IsTrue(farMachine.Dead, "unvanla altıncı kareye isabet");
        }

        static int LastIndexOf(Simulation sim, string kind) => sim.Record.commands.FindLastIndex(c => c.kind == kind);

        /// <summary>
        /// Karargâhın ilk kanadı baştan sona. Ek 5 (Ek5-A7b): tek pafta (saldırı odası, konum verisinin numarası 1; Ek5-S54), gözcünün
        /// başlığı odanın adı, sonuç kartında "TUR n", operasyon raporunun SÜRE'si tek odanın turları (Ek5-V40; sürüm 15'te üç pafta,
        /// dönüş ve odaların toplamı).
        /// </summary>
        [UnityTest]
        public IEnumerator Wing01_TheAttackRoomAndOut_ToTheOperationReport()
        {
            yield return Open();
            var src = K.Live; var sim = BoardPlayKit.Sim;
            int start = LastIndexOf(sim, "liberation_raid"), logs = sim.S.RaidLog.Count;
            Assert.GreaterOrEqual(start, 0, "baskın emri kayıtta");
            Assert.AreEqual(FacilityMaps.AttackIndex, src.State.Room.Index, "tek oda: saldırı odası");
            Assert.AreEqual(1, src.Current.BlueprintWing, "karargâhın ilk kanadı");
            Assert.AreEqual(1, src.Current.BlueprintSheet, "tek pafta, numarası 1");
            int handle = K.SceneHandle;

            var visits = new List<string>();
            yield return K.PlayWing(src, visits, s =>
            {
                string at = "pafta " + visits.Last();
                Assert.AreEqual(handle, K.SceneHandle, at + ": Baskin sahnesi yeniden yüklenmez");
                Assert.AreEqual(0, sim.S.Raid.Reports.Count, at + ": oda raporlanmadı");
                Assert.AreEqual("player", s.State.Phase, at);
                Assert.AreEqual(1, s.State.Turn, at + ": oda ilk turdan açılır");
                Assert.AreEqual(0, s.State.Hist.Count, at + ": geri alma geçmişi boş");
                Assert.AreEqual(1, s.Current.BlueprintSheet, at + ": konum verisinin paftası");
                Assert.AreEqual(1, s.Current.BlueprintWing, at);
                Assert.IsFalse(s.Current.Finished, at);
                string header = Loc.F("— {0} —", s.State.Room.Name);
                Assert.IsTrue(s.Current.Log.Any(l => l.Text == header), at + ": gözcü raporunun başlığı (" + header + ")");
            });
            Debug.Log("[FacilityRaidPlayTests] paftalar " + string.Join(" ", visits));

            CollectionAssert.AreEqual(new[] { FacilityMaps.AttackIndex.ToString() }, visits.ToArray(), "tek pafta");
            var reps = sim.S.Raid.Reports;
            Assert.AreEqual(1, reps.Count, "tek oda, tek rapor");
            Assert.IsTrue(sim.RaidRoomsClosed);
            CollectionAssert.AreEqual(new[] { "raid_room" }, sim.Record.commands.Skip(start + 1).Select(c => c.kind).ToArray(), "baskın emrinden sonra yalnız odanın raporu");
            Assert.AreEqual(logs, sim.S.RaidLog.Count, "sonuç (raidres) yalnız kartın ardından");
            Assert.AreEqual(Loc.T("SEKTÖR GERİ ALINDI"), src.Current.ResultTitle);
            Assert.AreEqual("BASKIN · V." + (sim.S.Day + 1).ToString("000"), src.Current.ResultHead, "sonuç kartında tur ve pafta yok (Ek5-V232)");

            int turns = reps[0].Turns, rooms = reps.Count;
            yield return BoardPlayKit.WaitSeconds(.8f);   // sonuç kartının girdi kilidi (ResultLockSeconds)
            yield return BoardPlayKit.PressKey(UnityEngine.InputSystem.Key.Enter);   // RAPORA GEÇ (Ek5-E12b): kartın düğmesinin tuşu
            yield return BoardPlayKit.WaitFor(() => !RaidLauncher.IsRaidLoaded, 8, "baskın sahnesi kapanmadı");
            Assert.IsNull(sim.S.Raid);
            // Sonuç oda raporunun hemen ardından (masaya dönüşte pano kendi komutlarını sonra yazabilir)
            Assert.AreEqual("raidres", sim.Record.commands[start + 1 + rooms].kind);
            Assert.AreEqual(logs + 1, sim.S.RaidLog.Count);
            Assert.IsTrue(sim.S.RaidLog.Last().Success, "sektör alındı");
            Assert.AreEqual(1, sim.S.RaidLog.Last().Rooms.Count, "telsiz defterinde odanın raporu");
            var report = OperationReportBuilder.Build(sim);
            Assert.IsNotNull(report, "operasyon raporu");
            Assert.AreEqual(Loc.F("{0} tur", turns), report.Duration, "SÜRE: tek odanın turları (Ek5-V40)");
        }

        /// <summary>
        /// Baskın ortasında kaydet/çık ve devam: oda baştan açılır (tahta hamlesi kayda girmez). Ek 5 (Ek5-A7b): tek oda; raporlu oda
        /// olmadığından "Kayıttan devam" satırı, önceki oda ve kapanış ayracı yok (Ek5-S84 (a); sürüm 15'te ikinci paftada kaydedilirdi).
        /// </summary>
        [UnityTest]
        public IEnumerator MidRaidSave_ContinuesAtTheStartOfTheRoom()
        {
            yield return Open();
            var src = K.Live; var sim = BoardPlayKit.Sim;
            Assert.AreEqual(FacilityMaps.AttackIndex, src.State.Room.Index, "saldırı odası");

            // Saldırı odasında bir yürüyüş: tahta hamlesi kayda girmez; devam odayı baştan açar
            int commands = sim.Record.commands.Count;
            var u = K.Standing(src.State).First();
            src.ClearHover();
            src.Select(K.Letter(u));
            Assert.AreEqual(K.Letter(u), src.Selected, "seçilemedi");
            Assert.IsTrue(src.Current.Moves.Any(p => !Baskin.IsGateTile(src.State, p.x, p.y)), "yürünecek kare yok");
            var dest = src.Current.Moves.First(p => !Baskin.IsGateTile(src.State, p.x, p.y));
            src.Move(dest);
            yield return K.Settle(src, "yürüyüş");
            Assert.IsTrue(u.Moved, "uzman yürüdü");
            Assert.AreEqual(commands, sim.Record.commands.Count, "tahta hamlesi kampanya kaydını değiştirmez");
            string expected = Baskin.Signature(sim.OpenRaidRoom());

            BoardPlayKit.Game.Save();
            yield return BoardPlayKit.ContinueDesk();
            yield return K.Source();
            src = K.Live; sim = BoardPlayKit.Sim;
            Assert.IsTrue(FacilityRaidSession.Applies(sim), "devam eden oyunda tesis baskını sürüyor");
            Assert.AreEqual(0, sim.S.Raid.Reports.Count, "oda raporlanmadı");
            Assert.AreEqual(FacilityMaps.AttackIndex, src.State.Room.Index, "içinde bulunulan oda");
            Assert.AreEqual(expected, Baskin.Signature(src.State), "oda baştan (yürüyüş yok)");
            // Ek5-S84 (a): satır yalnız raporlu devamda (FacilityRaidSession.Resumed); tek odada görünmez
            Assert.IsFalse(src.Current.Log.Any(l => l.Text == Loc.T("Kayıttan devam: baskın baştan açıldı.")), "Kayıttan devam satırı yok (Ek5-S84 a)");
            Assert.IsFalse(src.Current.Log.Any(l => l.Text.StartsWith("— Oda kapandı")), "önceki oda yok: kapanış ayracı yok");

            // Oda sona kadar oynanır
            var visits = new List<string>();
            yield return K.PlayWing(src, visits);
            Assert.AreEqual(FacilityMaps.AttackIndex.ToString(), visits[0]);
            Assert.AreEqual(Loc.T("SEKTÖR GERİ ALINDI"), src.Current.ResultTitle);
            Assert.AreEqual(visits.Count, sim.S.Raid.Reports.Count);
        }

        [UnityTest]
        public IEnumerator CloseAtResultCard_ResolvesWithoutReplaying()
        {
            yield return Open();
            var src = K.Live; var sim = BoardPlayKit.Sim;
            int logs = sim.S.RaidLog.Count;
            src.Retreat();
            Assert.IsTrue(src.Current.RetreatArmed, "geri çekilme onayı");
            src.Retreat();
            yield return BoardPlayKit.WaitFor(() => src.Current.Finished, 4, "sonuç kartı gelmedi");
            Assert.AreEqual(Loc.T("GERİ ÇEKİLDİ"), src.Current.ResultTitle);
            Assert.IsTrue(sim.RaidRoomsClosed, "son oda raporlandı");
            Assert.AreEqual(1, sim.S.Raid.Reports.Count);
            Assert.IsTrue(sim.S.Raid.Reports[0].Retreat && sim.S.Raid.Reports[0].Last);
            int raidRoom = LastIndexOf(sim, "raid_room");
            Assert.AreEqual(LastIndexOf(sim, "liberation_raid") + 1, raidRoom, "tek oda raporu, baskın emrinin ardından");
            Assert.AreEqual(raidRoom, sim.Record.commands.Count - 1, "kartta sonuç (raidres) yok");

            // Kartta çıkılır (raidres yok); devamda kart gösterilmez, sonuç yazılır, Baskin kendiliğinden kapanır
            BoardPlayKit.Game.Save();
            yield return BoardPlayKit.ContinueDesk();
            sim = BoardPlayKit.Sim;
            // IsRaidLoaded eşzamansız boşaltma başlar başlamaz false olur; sahnenin nesneleri boşaltma bitince gider
            yield return BoardPlayKit.WaitFor(() => BoardPlayKit.Sim.S.Raid == null && !RaidLauncher.IsRaidLoaded
                && Object.FindFirstObjectByType<LiveRaidDataSource>() == null, 10, "kapalı baskın sonuçlanmadı ya da Baskin kapanmadı");
            Assert.AreEqual("raidres", sim.Record.commands[raidRoom + 1].kind, "devamda sonuç yazıldı, oda yeniden oynanmadı");
            Assert.AreEqual(logs + 1, sim.S.RaidLog.Count);
            Assert.IsFalse(sim.S.RaidLog.Last().Success);
            Assert.AreEqual(1, sim.S.RaidLog.Last().Rooms.Count);
            Assert.IsNull(Object.FindFirstObjectByType<LiveRaidDataSource>(), "Baskin sahnesi kapandı");
        }

        /// <summary>Kurulum: iki istasyon yıkılmıştır, sonuncusunun 1 canı kalır ve yanındaki bakım robotu ona vurmaya hazırdır.</summary>
        static void LastStationUnderAttack(LiveRaidDataSource src)
        {
            var B = src.State;
            var stations = Baskin.Stations(B);
            Assert.AreEqual(3, stations.Count, "odada üç telsiz istasyonu");
            foreach (var s in stations.Skip(1)) Baskin.CellAt(B, s.X, s.Y).O = null;
            var last = stations[0];
            last.O.Hp = 1;
            var at = K.FreeNeighbor(B, new Baskin.Pt(last.X, last.Y), true);
            var e = K.AddMachine(src, "bakim", at.X, at.Y);
            e.Order = 1;
            e.Intent = new Baskin.Intent { Kind = "melee", Dir = System.Array.FindIndex(Baskin.Dirs, d => at.X + d[0] == last.X && at.Y + d[1] == last.Y) };
            src.ClearHover();
        }

        /// <summary>
        /// Baskının tur sınırı yoktur (kayıt 27): eski sınırın çok ötesinde oda sürer, son tur sorusu ve haberi yoktur. Üç telsiz istasyonunun
        /// sonuncusu da yıkılınca baskın kaybedilir: oda geri çekilme sayılmaz, sonuç kartı İSTASYONLAR YIKILDI.
        /// </summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator Attack_HasNoTurnLimit_AndIsLostWhenTheLastStationFalls()
        {
            yield return Open();
            var src = K.Live; var sim = BoardPlayKit.Sim;
            Assert.IsTrue(Baskin.IsAttackRoom(src.State), "tek oda: saldırı odası");
            for (int i = 0; i < 11; i++)
            {
                K.Calm(src);
                yield return K.Settle(src, "tur " + src.State.Turn);
                foreach (var u in src.State.Units.Where(u => u.Side == 'p')) u.Moved = u.Acted = true;
                src.EndTurn();
                Assert.IsFalse(src.Current.EndConfirm, "herkes oynadıysa tur sorulmaz, tur " + src.State.Turn);
                int turn = src.State.Turn;
                yield return K.Settle(src, "makine evresi");
                Assert.AreEqual("player", src.State.Phase, "oda sürer, tur " + turn);
                Assert.AreEqual(0, sim.S.Raid.Reports.Count);
            }
            Assert.AreEqual(12, src.State.Turn, "on ikinci tur");
            Assert.AreEqual(3, src.Current.Stations.Count(x => !x.Broken), "istasyon paneli: üçü de ayakta");

            K.Calm(src);
            LastStationUnderAttack(src);
            foreach (var u in src.State.Units.Where(u => u.Side == 'p')) u.Moved = u.Acted = true;
            src.EndTurn();
            yield return BoardPlayKit.WaitFor(() => src.Current.Finished, 15, "son istasyon yıkılınca sonuç kartı gelmedi");
            Assert.AreEqual(Loc.T("İSTASYONLAR YIKILDI"), src.Current.ResultTitle);
            var last = sim.S.Raid.Reports.Last();
            Assert.IsTrue(last.Last, "tek odanın raporu son rapor");
            Assert.IsFalse(last.Retreat, "istasyonların yıkılması geri çekilme değildir");
            Assert.IsFalse(src.Current.Success);
        }

        /// <summary>
        /// Ek5-Y7a (Ek5-S183 b): Sedye açıkken kaybedilen iki baskın. Kaçışta son telsiz istasyonu yıkılır (kayıt 27): 3. cep çıkmıştır,
        /// kasayı açan 1. cep (Levye) yükle tahtadadır, 2. cep yatar (kayıt 28: roller yok, cep sırası); yatanın parçası makine evresinin sonunda kalkar (Body 2), ayaktakininki yerinde kalır. Geri çekilme: kimse
        /// kapıdan çıkmadığı için Sedye işlemez, gövdenin parçası yerinde kalır (Body 0).
        /// </summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator Stretcher_LostRaid_StationsTakeTheBody_RetreatLeavesIt([Values(true, false)] bool stations)
        {
            yield return K.OpenRaid(FacilityGear.Stretcher);
            var src = K.Live; var board = K.Board;
            Assert.IsTrue(src.State.Moves.Stretcher && Baskin.IsLoot(src.State), "kurulum: Sedye, ikmal görevi");
            if (stations) yield return K.Escape(src); else K.Calm(src);
            yield return K.Settle(src, "kurulum");
            var emp = K.Team(src, "emp"); var tek = K.Team(src, "tek");
            K.MakeBody(src, emp);
            var lies = (emp.X, emp.Y);
            Assert.AreEqual(lies, board.PieceTile(emp.Id), "gövde karesinde yatar");
            if (stations)
            {
                yield return K.ToGate(src, K.Team(src, "ana"));
                Assert.AreEqual(tek.Id, src.State.Carrier, "yük kasayı açan 1. cepteki kişide");
                LastStationUnderAttack(src);
                src.EndTurn();
                if (src.Current.EndConfirm) src.EndTurn();
            }
            else { src.Retreat(); src.Retreat(); }
            yield return BoardPlayKit.WaitFor(() => src.Current.Finished, 15, "sonuç kartı gelmedi");
            yield return BoardPlayKit.Frames(2);

            Assert.IsFalse(src.Current.Success, "baskın kaybedildi");
            var report = BoardPlayKit.Sim.S.Raid.Reports.Last();
            Assert.AreEqual(!stations, report.Retreat);
            Assert.AreEqual(stations ? 2 : 0, report.Team[emp.Slot].Body, "Core'un raporu");
            if (stations)
            {
                Assert.IsNull(board.PieceTile(emp.Id), "sedyenin çıkardığı tahtada değil");
                Assert.AreEqual("a", report.Team[tek.Slot].State, "1. cepteki kişi ayakta döner");
                Assert.AreEqual((tek.X, tek.Y), board.PieceTile(tek.Id), "ayaktakinin parçası yerinde");
            }
            else Assert.AreEqual(lies, board.PieceTile(emp.Id), "geri çekilmede gövde yerinde kalır");
        }

        static T F<T>(Object o, string n) => (T)o.GetType().GetField(n, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(o);
        static Rect OnScreen(Component c) { var p = new Vector3[4]; ((RectTransform)c.transform).GetWorldCorners(p); return Rect.MinMaxRect(p[0].x, p[0].y, p[2].x, p[2].y); }

        /// <summary>
        /// Sonuç ekranı gerçek fare ve tuşlarla (Ek5-V228): karartma kararıp açılır; üst düğmeler (TELSİZ, KURALLAR, GERİ ÇEKİL, SIRA) ekranda kalır ama
        /// ışın almaz, tıklanınca bir şey olmaz; L, F1, Alt, Tab, 1, Q, Z ve Esc, tahtaya tık ve sağ sürükleme sonucu değiştirmez, komut ve RNG
        /// yazmaz; kartın düğmesine gerçek tık baskını kapatır, operasyon raporu iner ve Enter onu dosyalar. (Öğreticinin testinden rehber kısımları
        /// çıkarılarak taşındı, 22 Aralık 2026.)
        /// </summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator Result_WithARealMouse_ButtonsKeysAndBoardDoNothing_TheCardOpensTheReport()
        {
            yield return Open();
            var raid = K.Live;
            yield return K.Settle(raid, "sonuç");
            var dim = Object.FindFirstObjectByType<RaidOutcomeDim>();
            var canvas = dim.GetComponent<Canvas>();
            Assert.IsFalse(canvas.enabled, "baskın sürerken karartma yok");
            raid.Retreat(); raid.Retreat();
            yield return BoardPlayKit.WaitFor(() => raid.Current.Finished, 8, "geri çekilmenin sonucu");
            yield return BoardPlayKit.WaitSeconds(1f);
            var shade = F<RaidOutcomeShade>(dim, "shade");
            Assert.IsTrue(canvas.enabled, "sonuçta karartma");
            Assert.AreEqual((1f, 1f), (shade.Dark, shade.Opening), "kararma ve açılış bitti");

            var card = raid.Hud.ResultCard;
            var go = F<Button>(card, "go");
            Rect box = OnScreen(go), screen = new Rect(0, 0, Screen.width, Screen.height);
            Assert.IsTrue(screen.Contains(box.min) && screen.Contains(box.max), "kartın düğmesi ekranda: " + box);

            string Look()
            {
                var vm = raid.Current;
                return string.Join(" ", vm.OpenPanel ?? "-", vm.Paused, vm.RetreatArmed, vm.EndConfirm, vm.FieldLog != null, raid.Selected,
                    raid.State.Phase, raid.State.Log.Count, raid.LabelFocus.ShowAllOrders, raid.LabelFocus.HoverTile, raid.Board != null);
            }
            string before = Look();
            var record = BoardPlayKit.Snapshot();
            var top = F<RaidTopButtonsView>(raid.Hud, "topButtons");
            Assert.IsTrue(top.gameObject.activeInHierarchy, "üst düğmeler sonuçta da ekranda");
            foreach (var name in new[] { "log", "rules", "retreat", "orders" })
            {
                var button = F<Component>(top, name);
                Assert.IsTrue(button.gameObject.activeInHierarchy, name + " görünür");
                var at = OnScreen(button).center;
                Assert.IsFalse(BoardPlayKit.RaycastAll(at).Any(h => h.gameObject.transform.IsChildOf(top.transform)), name + ": imleç almaz");
                yield return BoardPlayKit.LeftClick(at);
                Assert.AreEqual(before, Look(), name + " tıklandı");
            }
            foreach (var key in new[] { Key.L, Key.F1, Key.LeftAlt, Key.Tab, Key.Digit1, Key.Q, Key.Z, Key.Escape })
            {
                yield return BoardPlayKit.PressKey(key);
                Assert.AreEqual(before, Look(), key + " basıldı");
            }
            var tile = (Vector2)raid.Board.Camera.WorldToScreenPoint(RaidBoard3D.W(4, 4));
            Assert.IsFalse(BoardPlayKit.RaycastAll(tile).Any(h => h.module is GraphicRaycaster), "tahtanın bu noktasında arayüz yok");
            yield return BoardPlayKit.LeftClick(tile);
            Assert.AreEqual(before, Look(), "tahta tıklandı");
            yield return BoardPlayKit.RightDrag(tile, Vector2.zero, 0);
            Assert.AreEqual(before, Look(), "sağ tık");
            Assert.AreEqual(record, BoardPlayKit.Snapshot(), "sonuç ekranında komut ve RNG yazılmaz");
            Assert.IsTrue(raid.Current.Finished && canvas.enabled, "sonuç ekranı sürer");

            yield return BoardPlayKit.LeftClick(OnScreen(go).center);
            yield return BoardPlayKit.WaitFor(() => Object.FindFirstObjectByType<LiveRaidDataSource>() == null, 10, "sonuç kartının düğmesi baskını kapatmadı");
            Assert.IsNull(Object.FindFirstObjectByType<RaidOutcomeDim>(), "karartma baskınla gider");
            var operation = BoardPlayKit.Find<SiginakOperation>();
            yield return BoardPlayKit.WaitFor(() => operation.ReportOpen, 8, "operasyon raporu inmedi");
            yield return BoardPlayKit.WaitSeconds(1.2f);
            yield return BoardPlayKit.PressKey(Key.Enter);
            yield return BoardPlayKit.WaitFor(() => !operation.ReportOpen, 4, "rapor dosyalanmadı");
        }
    }
}
