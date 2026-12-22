using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;
using static Corrigible.Tests.FacilityKit;

namespace Corrigible.Tests
{
    /// <summary>
    /// Tesis aşama 8, parça C (Docs/TESIS-BASKINLARI-TASARIMI.md §5.5; uygulama tasarımı §5.8–5.9, K14–K16, K30, K33): köpek. Odaya
    /// sahibiyle girer (kadro dizinleri kaymaz), yürür ve bir komut verir (havla, getir), uzmanın hamlelerini veremez, kapıya
    /// girmez ama ekiple geçer, tesisin girişinde tahliye olur, yükü taşır, düşerse tahtadan çekilir (gövde değildir) ve baskından sonra
    /// dinlenir. Her komutun önizlemesi uygulamayla aynı, geri alma tam durumu getirir. Ek 5 (Ek5-A3b): emrin tek odası saldırı odasıdır;
    /// odalar arası taşıma ve GEÇ yok: köpek kapıya girmez, kaçışta kapıya basınca tahliye olur, son
    /// uzman çıkınca baskın biter.
    /// </summary>
    public class FacilityDogTests
    {
        static Balance B0 => Bal(events: false);

        static int LootWing => Wings.FindIndex(w => w[0].Mission == "loot");
        static int ServerWing => Wings.FindIndex(w => w[0].Mission != "loot");

        /// <summary>Kanadın olaysız baskın değerleri; <paramref name="owner"/>'ın yardımcı yuvasında köpek.</summary>
        static RaidParams P(int wing = 0, int seed = 41, int owner = 0, List<string> perks = null)
        {
            var p = WithGear(Params(Wings[wing], seed, 1, false), owner, FacilityGear.Dog);
            if (perks != null) p.Perks = perks;
            return p;
        }

        static Baskin.Unit DogOf(Baskin.BState B) => B.Units.FirstOrDefault(Baskin.IsDog);

        static Baskin.Pt Pt(int x, int y) => new Baskin.Pt(x, y);

        /// <summary>Ek5-A3b: odayı geri çekilerek bitirir ve raporunu dosyalar (tek odada GEÇ yok).</summary>
        static RoomReport EndRoom(RaidParams p, List<RoomReport> reps, Baskin.BState B)
        {
            Assert.IsTrue(Baskin.Retreat(B), "geri çekilme: " + B.Room?.Id);
            return File(p, reps, B);
        }

        /// <summary>Köpekli G (düz zemin): uzmanlar alt sırada, köpek (3, 3).</summary>
        static (Baskin.BState B, Baskin.Unit Dog) FlatDog(int wing = 0)
        {
            var B = Open(P(wing), new List<RoomReport>(), B0);
            Flat(B, Pt(0, 7), Pt(1, 7), Pt(2, 7));
            var d = DogOf(B);
            Place(d, Pt(3, 3));
            return (B, d);
        }

        // ---------- Giriş ----------
        [Test]
        public void Dog_EntersWithOwner_SlotMinusOne_IndicesUnchanged()
        {
            var plain = Open(Params(Wings[0], 41, 1, false), new List<RoomReport>(), B0);
            Assert.IsFalse(plain.Units.Any(Baskin.IsDog), "köpeksiz kadroda köpek yok");
            for (int owner = 0; owner < 3; owner++)
            {
                var B = Open(P(owner: owner), new List<RoomReport>(), B0);
                var dogs = B.Units.Where(Baskin.IsDog).ToList();
                Assert.AreEqual(1, dogs.Count);
                var d = dogs[0];
                Assert.AreEqual(owner, d.Owner);
                Assert.AreEqual(-1, d.Slot, "köpek kadro dizinlerini kaydırmaz");
                Assert.AreEqual('p', d.Side);
                Assert.IsFalse(Baskin.IsSpecialist(d));
                Assert.AreEqual(B0.facilityDogHp, d.Hp);
                Assert.AreEqual(B0.facilityDogHp, d.Max);
                Assert.AreEqual(B0.facilityDogMove, d.MoveRange);
                Assert.AreSame(d, Baskin.UnitAt(B, d.X, d.Y), "köpek kendi karesinde");
                Assert.Greater(B.Units.IndexOf(d), B.Units.FindLastIndex(Baskin.IsSpecialist), "birim sırası: kadrodan sonra");
                CollectionAssert.AreEqual(new[] { 0, 1, 2 }, Standing(B).Select(u => u.Slot));
                CollectionAssert.AreEqual(Standing(plain).Select(u => (u.X, u.Y)), Standing(B).Select(u => (u.X, u.Y)), "uzmanların kareleri aynı");
                Assert.AreEqual(FacilityGear.Dog, BySlot(B, owner).Gear);
                Assert.AreEqual(-1, BySlot(B, owner).GearLeft);
            }
        }

        [Test]
        public void Dog_Fur_PlusOne()
        {
            var B = Open(P(perks: new List<string> { FacilityGear.Fur }), new List<RoomReport>(), B0);
            Assert.AreEqual(B0.facilityDogHp + B0.facilityFurHp, DogOf(B).Hp);
            Assert.AreEqual(B0.facilityDogHp + B0.facilityFurHp, DogOf(B).Max);
        }

        // ---------- Hamle ----------
        [Test]
        public void Dog_MovesFive_OneCommand_NoSpecialistActions()
        {
            var (B, d) = FlatDog();
            var reach = Baskin.Reachable(B, d);
            Assert.IsTrue(Has(reach, Pt(7, 2)), "beş adım (Manhattan 5) yürür");
            Assert.IsFalse(Has(reach, Pt(7, 1)), "altıncı adım yok");
            var tek = BySlot(B, 0);
            foreach (var k in Baskin.ActionKinds.Concat(Baskin.GearActionKinds).Append(Baskin.ActCommand))
                Assert.IsFalse(Baskin.CanAction(B, d, k), "köpek veremez: " + k);
            foreach (var k in new[] { Baskin.ActBark, Baskin.ActFetch, Baskin.ActCommand })
                Assert.IsFalse(Baskin.CanAction(B, tek, k), "uzman veremez: " + k);
            Assert.IsEmpty(Baskin.Targets(B, d), "köpeğin yeteneği yok (DoAct)");
            Assert.IsTrue(Baskin.DoMove(B, d.Id, 5, 4));
            Assert.IsTrue(Baskin.CanAction(B, d, Baskin.ActBark), "yürüdükten sonra komut");
            ActPreviewed(B, d, Baskin.ActBark, Pt(5, 4));
            Assert.IsFalse(Baskin.CanMove(B, d), "komuttan sonra yürüyüş yok");
            Assert.IsFalse(Baskin.CanAction(B, d, Baskin.ActBark), "turda bir komut");
        }

        [Test]
        public void Dog_Bark_MachinesInRangeTargetDog_ClearedAfterPlan_Undo()
        {
            var (B, d) = FlatDog();
            var near = AddMachine(B, "dron", Pt(3, 0));
            var far = AddMachine(B, "dron", Pt(7, 3));
            int down = DirOf(new[] { 0, 1 });
            Assert.IsFalse(Baskin.TestTeamLike(B, near, d));
            Assert.AreEqual(3, Baskin.TestScore(B, near, "shoot", down), 1e-9, "havlamayan köpek düşük puan");
            AssertUndoRestores(B, s => Baskin.DoAction(s, d.Id, Baskin.ActBark, 3, 3), "havla");
            d = Fresh(B, d);
            near = Fresh(B, near);
            far = Fresh(B, far);
            Assert.IsFalse(d.Bark, "geri alma havlamayı siler");
            ActPreviewed(B, d, Baskin.ActBark, Pt(3, 3));
            Assert.IsTrue(d.Bark);
            Assert.IsTrue(B.FxList.Any(f => f.K == "bark" && f.Unit == d.Id));
            Assert.IsTrue(Baskin.TestTeamLike(B, near, d), "erimdeki makine ekip gibi");
            Assert.IsFalse(Baskin.TestTeamLike(B, far, d), "erim dışı (Manhattan 4) değil");
            Assert.AreEqual(10, Baskin.TestScore(B, near, "shoot", down), 1e-9, "havlayan köpek ekip gibi puanlanır");
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.IsFalse(B.Units.Any(u => u.Bark), "havlama yalnız o planı etkiler");
        }

        // ---------- Yük ----------
        [Test]
        public void Dog_Fetch_TakesCargo_NotByWalking_Undo()
        {
            var (B, d) = FlatDog(LootWing);
            B.CargoX = 4; B.CargoY = 3;
            Assert.IsTrue(Baskin.DoMove(B, d.Id, 4, 3));
            Assert.AreEqual(0, B.Carrier, "köpek yürüyerek yük almaz");
            Assert.AreEqual(4, B.CargoX);
            CollectionAssert.AreEqual(new[] { (4, 3) }, Baskin.ActionTargets(B, d, Baskin.ActFetch).Select(t => (t.X, t.Y)));
            AssertUndoRestores(B, s => Baskin.DoAction(s, d.Id, Baskin.ActFetch, 4, 3), "getir");
            ActPreviewed(B, d, Baskin.ActFetch, Pt(4, 3));
            d = Fresh(B, d);
            Assert.AreEqual(d.Id, B.Carrier);
            Assert.AreEqual(-1, B.CargoX);

            var (C, e) = FlatDog(LootWing);
            C.CargoX = 3; C.CargoY = 4;
            Assert.IsTrue(Has(Baskin.ActionTargets(C, e, Baskin.ActFetch), Pt(3, 4)), "dik komşudaki yük");
            C.CargoX = 3; C.CargoY = 5;
            Assert.IsEmpty(Baskin.ActionTargets(C, e, Baskin.ActFetch), "iki kare öte değil");
        }

        [Test]
        public void Throw_ToDog_DogDownDropsCargo()
        {
            var (B, d) = FlatDog(LootWing);
            var tek = BySlot(B, 0);
            Place(tek, Pt(1, 3));
            B.Carrier = tek.Id;
            Assert.IsTrue(Has(Baskin.ActionTargets(B, tek, Baskin.ActThrow), Pt(3, 3)), "köpek fırlatmanın alıcısı");
            ActPreviewed(B, tek, Baskin.ActThrow, Pt(3, 3));
            Assert.AreEqual(d.Id, B.Carrier);
            Baskin.TestHurt(B, d, 99);
            Assert.AreEqual(0, B.Carrier, "taşıyan köpek düşünce yük düşer");
            Assert.AreEqual((3, 3), (B.CargoX, B.CargoY));
        }

        /// <summary>Kapı karelerindeki ayaktaki uzmanları kapıdan uzak (Manhattan ≥ 3) boş karelere alır (Ek5-A3b: kadronun ilk ikisi kapıda
        /// başlar; köpeğin kapıya basabilmesi için).</summary>
        static void OffDoor(Baskin.BState B)
        {
            var spots = Enumerable.Range(0, Baskin.N * Baskin.N).Select(i => new Baskin.Pt(i % Baskin.N, i / Baskin.N))
                .Where(t => FreeAt(B, t.X, t.Y) && Baskin.CellAt(B, t.X, t.Y).Door == 0 && Baskin.CellAt(B, t.X, t.Y).Vent == 0
                    && B.Room.West.All(w => System.Math.Abs(w.X - t.X) + System.Math.Abs(w.Y - t.Y) >= 3))
                .ToList();
            int k = 0;
            foreach (var u in Standing(B).Where(u => B.Room.West.Any(w => w.X == u.X && w.Y == u.Y)))
                Place(u, spots[k++]);
        }

        /// <summary>22 Aralık 2026: yükü taşıyan köpek kapıda durur; uzman tahtadayken bekler, son uzman Çık deyince kapıdaki köpek de onunla
        /// çıkar ve baskın kazanılır (köpek tek başına tahtada kalıp yükü kaybettirmez).</summary>
        [Test]
        public void Dog_AtTheDoor_LeavesWithTheLastSpecialist()
        {
            var p = P(LootWing);
            var reps = new List<RoomReport>();
            var G = Open(p, reps, B0);
            Calm(G);
            OffDoor(G);
            StartEscape(G);
            var dog = DogOf(G);
            G.Carrier = dog.Id;
            var w = G.Room.West.First(t => Baskin.UnitAt(G, t.X, t.Y) == null && FreeNeighbor(G, t) != null);
            Place(dog, FreeNeighbor(G, w).Value);
            Assert.IsTrue(Baskin.DoMove(G, dog.Id, w.X, w.Y));
            Assert.IsFalse(dog.Out, "köpek kapıda durur");
            var team = Standing(G);
            foreach (var u in team.Take(team.Count - 1)) ToGate(G, u);
            Assert.IsFalse(dog.Out, "uzman tahtadayken köpek kapıda bekler");
            ToGate(G, team.Last());
            Assert.IsTrue(dog.Out, "son uzmanla kapıdaki köpek de çıkar");
            Assert.AreEqual("won", G.Phase);
        }

        /// <summary>Yükü taşıyan köpek (rapor Cargo = sahibin sırası, CargoDog; K33): tesisin girişinde (kaçışta kapıya basınca) tahliye
        /// olursa yük çıkar, tahtada kalırsa yük kaybedilir ama köpek yaşar. Ek5-A3b: tek oda (sürüm 15'te köpek yükü odalar arasında
        /// taşırdı; dönüş yok).</summary>
        [Test]
        public void Dog_CarriesCargo_ExitWins_LeftLoses()
        {
            foreach (bool exit in new[] { true, false })
            {
                var p = P(LootWing);
                var reps = new List<RoomReport>();
                var G = Open(p, reps, B0);
                Calm(G);
                OffDoor(G);
                StartEscape(G);
                var dog = DogOf(G);
                G.Carrier = dog.Id;
                Assert.IsTrue(Baskin.IsFinalExit(G));
                if (exit)
                {
                    var w = G.Room.West.First(t => Baskin.UnitAt(G, t.X, t.Y) == null && FreeNeighbor(G, t) != null);
                    Place(dog, FreeNeighbor(G, w).Value);
                    Assert.IsTrue(Baskin.DoMove(G, dog.Id, w.X, w.Y));
                    // 22 Aralık 2026: köpek de kapıda durur; kartın Çık satırıyla çıkar
                    Assert.IsFalse(dog.Out, "köpek kapıda durur");
                    Assert.IsTrue(Baskin.CanEnterGate(G, dog));
                    Assert.IsTrue(Baskin.EnterGate(G, dog.Id));
                    Assert.IsTrue(dog.Out, "köpek tesisin girişinde tahliye olur");
                    Assert.AreEqual("player", G.Phase, "köpek uzman değil: baskın sürer");
                }
                ToGate(G);
                Assert.AreEqual(exit ? "won" : "lost", G.Phase);
                if (!exit) StringAssert.Contains("Köpek", G.OutcomeReason);
                var rg = File(p, reps, G);
                Assert.IsTrue(rg.Last);
                Assert.AreEqual(exit, rg.Success);
                Assert.AreEqual(exit ? 0 : -2, rg.Cargo, "Cargo sahibin kadro sırası (K33)");
                Assert.AreEqual(exit, rg.CargoDog);
                var u = rg.Units.Single(x => x.Class == Baskin.ClassDog);
                Assert.AreEqual("a", u.State, "köpek yaşar");
            }
        }

        // ---------- Eski kayıt alanı (Sniff) ----------
        /// <summary>Ek5-Y7b (Ek5-S196 a): köpeğin üçüncü hamlesi (sıradaki odanın planı) kalktı; oda raporunun Sniff alanı kayıt biçimi için durur.
        /// Sunucu ve ikmal kanadında köpekle oynanan odanın raporu 0 yazar ve alan dizgiden okunur.</summary>
        [Test]
        public void Dog_TwoCommands_ReportSniffFieldStaysZero()
        {
            CollectionAssert.AreEqual(new[] { Baskin.ActBark, Baskin.ActFetch, Baskin.ActCommand }, Baskin.UnitActionKinds, "köpeğin iki komutu, tutsağın bir");
            foreach (int wing in new[] { ServerWing, LootWing })
            {
                var p = P(wing);
                var reps = new List<RoomReport>();
                var B = Open(p, reps, B0);
                Flat(B, Pt(0, 7), Pt(1, 7), Pt(2, 7));
                var d = DogOf(B);
                Place(d, Pt(3, 3));
                ActPreviewed(B, d, Baskin.ActBark, Pt(3, 3));
                var r = EndRoom(p, reps, B);
                Assert.AreEqual(0, r.Sniff, B.Room.Id);
                Assert.AreEqual(0, RoomReport.Decode(r.Encode()).Sniff, B.Room.Id);
            }
        }

        /// <summary>Ek5-Y7b: KOKLA'lı eski kayıt yüklenir. raid_room komutunun dizgisi elle eski biçime çevrilir (20. alan Sniff 4, köpek satırı
        /// dolu) ve oyun kayıttan yeniden oynatılır: komut reddedilmez, rapor dizgisi aynen geri yazılır, sayı başka oda öğretmez ve oyunun
        /// kalanı Sniff'siz kayıtla aynıdır. Eski adı <c>Dog_Sniff_OnAdvance_TapeOnly_SameAfterReplay</c>.</summary>
        [Test]
        public void OldRecord_SniffField_Loads_TeachesNothing()
        {
            var sim = Sim();
            var room = sim.S.Raid.Params.Rooms.Single();
            Assert.IsFalse(sim.FacilityKnown(room), "saldırı odası bilinmiyor");
            int before = sim.Facility.Known.Count;
            var report = Rep(FacilityMaps.AttackIndex, squad: RaidChain.SquadCount(sim.S.Raid.Params));
            report.Last = true;
            Assert.IsTrue(sim.AdvanceRaidRoom(report).Ok);
            sim.Record.day = sim.S.Day;
            var command = sim.Record.commands.Last();
            Assert.AreEqual("raid_room", command.kind);
            string plain = command.a;
            Assert.AreEqual(15, plain.Split('|').Length, "kuyruksuz dizgi");
            string old = plain + "|-1||0|kopek:kopek:0:a:2:0:3:3:-1:0|4";
            var known = new List<string>();
            foreach (var a in new[] { plain, old })
            {
                command.a = a;
                var back = Replay.Restore(sim.Record);
                Assert.AreEqual(0, back.ReplayFailures, a);
                Assert.AreEqual(a == old ? 4 : 0, back.S.Raid.Reports.Single().Sniff, a);
                Assert.AreEqual(a, back.S.Raid.Reports.Single().Encode(), "rapor aynen geri yazılır");
                Assert.AreEqual(a, back.Record.commands.Last().a, "kayıt aynen geri yazılır");
                Assert.IsTrue(back.FacilityKnown(room), "teyp");
                Assert.AreEqual(before + 1, back.Facility.Known.Count, "başka oda öğrenilmez");
                known.Add(string.Join(",", back.Facility.Known) + "#" + back.S.Rng.State);
            }
            command.a = plain;
            Assert.AreEqual(known[0], known[1], "Sniff'li ve Sniff'siz kayıt aynı oyun");
        }

        // ---------- Düşme, sahip, geçiş ----------
        /// <summary>Düşen köpek tahtadan çekilir (gövde değildir), raporda "d" (baskının sonu; Ek5-A3b: tek oda, sonraki odaya taşıma yok);
        /// kadro etkilenmez.</summary>
        [Test]
        public void Dog_Down_RemovedNotBody_InReportAsDown()
        {
            var p = P(ServerWing);
            var reps = new List<RoomReport>();
            var B = Open(p, reps, B0);
            Calm(B);
            var d = DogOf(B);
            Baskin.TestHurt(B, d, 99);
            Assert.IsTrue(d.Dead);
            Assert.IsFalse(Baskin.IsBody(d), "köpek gövde değildir");
            Assert.IsFalse(Baskin.LyingBody(d));
            Assert.IsNull(Baskin.UnitAt(B, d.X, d.Y), "tahtadan çekilir");
            Assert.IsTrue(B.FxList.Any(f => f.K == "dog-down" && f.Unit == d.Id));
            Assert.AreEqual("player", B.Phase);
            StartEscape(B);
            ToGate(B);
            Assert.AreEqual("won", B.Phase);
            var r = File(p, reps, B);
            Assert.IsTrue(r.Last);
            var u = r.Units.Single();
            Assert.AreEqual((Baskin.ClassDog, "d", 0), (u.Class, u.State, u.Owner));
            Assert.IsTrue(r.Team.All(m => m.State == "a"), "kadro etkilenmez");
        }

        /// <summary>Sahibi düşen köpek oynar; kapıya girmez (kaçıştan önce kapı düz zemin, EnterGate yok); köpek nerede olursa olsun son
        /// uzman çıkınca baskın biter, köpek canıyla raporda. Ek5-A3b: tek oda (sürüm 15'te GEÇ köpekten bağımsız verilir, köpek ekiple
        /// sonraki odaya geçerdi).</summary>
        [Test]
        public void Dog_OwnerDown_DogPlays_NotAtGate_EndsWithLastSpecialist()
        {
            var p = P(ServerWing);
            var reps = new List<RoomReport>();
            var B = Open(p, reps, B0);
            Flat(B, Pt(0, 7), Pt(1, 7), Pt(2, 7));
            var d = DogOf(B);
            Down(B, BySlot(B, 0));
            Assert.IsTrue(Baskin.CanMove(B, d), "sahibi düşen köpek oynar");
            var door = B.Room.West[0];
            Place(d, FreeNeighbor(B, door).Value);
            Assert.IsTrue(Baskin.DoMove(B, d.Id, door.X, door.Y));
            Assert.IsFalse(d.Out, "köpek kapıya girmez");
            Assert.IsFalse(d.Out, "kaçıştan önce kapı çıkış değil");
            Assert.IsTrue(Baskin.OnBoard(d));
            Assert.IsFalse(Baskin.EnterGate(B, d.Id));
            Baskin.TestHurt(B, d, 1);
            int hp = d.Hp;
            Place(d, FreeNeighbor(B, door).Value);
            StartEscape(B);
            ToGate(B);
            Assert.AreEqual("won", B.Phase, "köpek uzman değil: son uzman çıkınca biter");
            Assert.IsTrue(Baskin.OnBoard(d), "köpek tahtada kaldı");
            var r = File(p, reps, B);
            var ru = r.Units.Single();
            Assert.AreEqual(("a", hp, 0), (ru.State, ru.Hp, ru.Owner), "köpek yaşar, canı raporda");
        }

        // ---------- Dönüş: dinlenme ----------
        [Test]
        public void Dog_Down_RestsAfterRaid_StandingDoesNot()
        {
            foreach (bool down in new[] { true, false })
            {
                string owner = null, dogId = null;
                var sim = Sim(before: s =>
                {
                    owner = s.PlanningSquad()[0].PersonId;
                    dogId = s.AddBoardEquipment(FacilityGear.Dog, owner).Id;
                });
                Assert.AreEqual(FacilityGear.Dog, sim.S.Raid.Params.Squad[0].Gear);
                int n = RaidChain.SquadCount(sim.S.Raid.Params);
                var last = Rep(3, squad: n);
                last.Last = true;
                last.Success = true;
                if (sim.S.Raid.Params.MissionKind == "loot") last.Cargo = 1;
                last.Units.Add(new RoomUnit { Class = Baskin.ClassDog, Type = "kopek", Owner = 0, State = down ? "d" : "a", Hp = down ? 0 : 2 });
                Assert.IsTrue(sim.AdvanceRaidRoom(last).Ok);
                var res = sim.ResolveRaid(null);
                Assert.IsTrue(res.Ok, res.Msg);
                var dog = sim.Board.EquipmentItem(dogId);
                Assert.AreEqual(owner, dog.OwnerId, "köpek sahibinde kalır");
                Assert.AreEqual(down ? sim.B.facilityDogRestTurns : 0, dog.Rest);
                Assert.AreEqual(down, sim.S.RaidLog.Last().LiberationReward.Squad[0].DogDown);
                if (down) Assert.IsNull(sim.PlanningSquad()[0].Gear, "dinlenen köpek sonraki baskına gitmez");
            }
        }
    }
}
