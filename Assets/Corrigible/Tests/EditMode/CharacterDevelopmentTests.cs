using System.Linq;
using Corrigible.Core;
using NUnit.Framework;

namespace Corrigible.Tests
{
    /// <summary>
    /// KARAKTER GELİŞTİRME (kayıt 24, Rev6 S25): HAREKET +1 ve CAN +1 yuvaları. Üç kapanışta kalıcı artış, ret koşulları, yuvadaki
    /// kişinin işe ve baskına girmemesi, sayacın sıfırlanması, çekimsizlik ve kayıttan devam.
    /// </summary>
    public class CharacterDevelopmentTests
    {
        static Simulation Ready(uint seed = 79) => Simulation.NewGame(seed, new Balance
        { shelterEventsEnabled = false,
            planningBoardEnabled = true, liberationAlarmPerShift = 0, admissionKnockMin = 100, admissionKnockMax = 100
        });

        static void Close(Simulation sim)
        {
            Assert.IsTrue(sim.PrintShift().Ok, sim.BoardPlanCheck());
            string receipt = sim.Board.ReceiptId;
            Assert.IsTrue(sim.FileShift(receipt).Ok);
        }

        /// <summary>Boşta'daki <paramref name="n"/>'inci kişi (tohum 79'da 6.–8. kurucular Boşta başlar).</summary>
        static ResidentState Idle(Simulation sim, int n = 0) => sim.Board.People.Where(p => p.Alive && p.Job == "rest").ElementAt(n);

        static GameRecord RoundTrip(Simulation sim)
        {
            sim.Record.day = sim.S.Day;
            return UnityEngine.JsonUtility.FromJson<GameRecord>(UnityEngine.JsonUtility.ToJson(sim.Record));
        }

        [Test]
        public void Move_ThreeClosesRaiseMoveByOne_ThenThePersonReturnsToIdle()
        {
            var sim = Ready();
            var person = Idle(sim);
            int move = person.Move, maxHp = person.MaxHp, shifts = sim.B.boardDevelopShifts;
            Assert.Less(move, sim.B.boardMaxFieldMove);
            var developed = sim.DevelopResident(person.Id, "har");
            Assert.IsTrue(developed.Ok, developed.Msg);
            Assert.AreEqual(PlanningBoardData.DevelopMove, person.Job);
            Assert.AreEqual(0, person.Growth);
            Assert.IsTrue(sim.PrintShift().Ok);
            StringAssert.Contains(Loc.F("{0}: gelişim {1} {2}/{3}", person.Name, Loc.T("HAREKET"), 1, shifts), sim.Board.ReceiptText);
            Assert.IsTrue(sim.FileShift(sim.Board.ReceiptId).Ok);
            for (int i = 1; i < shifts; i++)
            {
                Assert.AreEqual(i, person.Growth);
                Assert.AreEqual(move, person.Move, "sayaç dolmadan artış yok");
                Assert.AreEqual(PlanningBoardData.DevelopMove, person.Job);
                Close(sim);
            }
            Assert.AreEqual(System.Math.Min(sim.B.boardMaxFieldMove, move + sim.B.boardDevelopMove), person.Move);
            Assert.AreEqual(maxHp, person.MaxHp);
            Assert.AreEqual(0, person.HpGains);
            Assert.AreEqual(0, person.Growth);
            Assert.AreEqual("rest", person.Job, "gelişim bitince kişi Boşta'ya döner");
        }

        [Test]
        public void Hp_ThreeClosesRaiseMaxHpAndHp_AtMostTwice()
        {
            var sim = Ready();
            var person = Idle(sim);
            int move = person.Move, maxHp = person.MaxHp;
            Assert.AreEqual(maxHp, person.Hp);
            for (int gain = 1; gain <= sim.B.boardDevelopMaxHpGain; gain++)
            {
                var developed = sim.DevelopResident(person.Id, "can");
                Assert.IsTrue(developed.Ok, developed.Msg);
                for (int i = 0; i < sim.B.boardDevelopShifts; i++) Close(sim);
                Assert.AreEqual(maxHp + gain * sim.B.boardDevelopHp, person.MaxHp);
                Assert.AreEqual(person.MaxHp, person.Hp, "CAN gelişimi canı da doldurur");
                Assert.AreEqual(gain, person.HpGains);
                Assert.AreEqual(move, person.Move);
                Assert.AreEqual("rest", person.Job);
            }
            int commands = sim.Record.commands.Count;
            uint rng = sim.S.Rng.State;
            Assert.AreEqual(Loc.T("CAN gelişimi tamamlandı."), sim.DevelopResidentCheck(person.Id, "can"));
            Assert.IsFalse(sim.DevelopResident(person.Id, "can").Ok);
            Assert.AreEqual(commands, sim.Record.commands.Count);
            Assert.AreEqual(rng, sim.S.Rng.State);
            Assert.IsTrue(sim.DevelopResident(person.Id, "har").Ok, "HAREKET yolu ayrıdır");
        }

        [Test]
        public void Refusals_BedIsolationRestrictionCapsFullSlotAndDirectAssignment()
        {
            var sim = Ready();
            var a = Idle(sim, 0);
            var b = Idle(sim, 1);
            var c = Idle(sim, 2);
            int commands = sim.Record.commands.Count;
            uint rng = sim.S.Rng.State;

            Assert.AreEqual(Loc.T("Böyle bir gelişim yuvası yok."), sim.DevelopResidentCheck(c.Id, "xyz"));
            c.Down = 1;
            Assert.AreEqual(Loc.T("Yatan yaralı önce dinlenmeli."), sim.DevelopResidentCheck(c.Id, "har"));
            c.Down = 0;
            c.Isolated = true;
            Assert.AreEqual(Loc.T("Tecritteki sakin görev alamaz."), sim.DevelopResidentCheck(c.Id, "har"));
            c.Isolated = false;
            c.Restricted = true;
            Assert.AreEqual(Loc.T("Kısıtlı sakin bu göreve erişemez."), sim.DevelopResidentCheck(c.Id, "can"));
            c.Restricted = false;
            int move = c.Move;
            c.Move = sim.B.boardMaxFieldMove;
            Assert.AreEqual(Loc.T("HAREKET en yüksek değerde."), sim.DevelopResidentCheck(c.Id, "har"));
            Assert.IsNull(sim.DevelopResidentCheck(c.Id, "can"), "CAN yolu HAREKET tavanından bağımsız");
            c.Move = move;
            c.HpGains = sim.B.boardDevelopMaxHpGain;
            Assert.AreEqual(Loc.T("CAN gelişimi tamamlandı."), sim.DevelopResidentCheck(c.Id, "can"));
            c.HpGains = 0;

            // Gelişim yuvasına doğrudan atama (board_assign) yok; takas da kimseyi yuvaya sokamaz
            Assert.AreEqual(Loc.T("Gelişim yuvasına sürükle."), sim.AssignResident(c.Id, PlanningBoardData.DevelopMove).Msg);
            Assert.AreEqual(Loc.T("Gelişim yuvasına sürükle."), sim.AssignResident(c.Id, PlanningBoardData.DevelopHp).Msg);
            Assert.AreEqual("rest", c.Job);
            Assert.AreEqual(commands, sim.Record.commands.Count, "başarısız komut kayda düşmez");
            Assert.AreEqual(rng, sim.S.Rng.State);

            // Yuva tek kişilik
            Assert.IsTrue(sim.DevelopResident(a.Id, "can").Ok);
            Assert.AreEqual(Loc.T("Kişi zaten bu yuvada."), sim.DevelopResidentCheck(a.Id, "can"));
            Assert.AreEqual(Loc.T("Yuva dolu."), sim.DevelopResidentCheck(b.Id, "can"));
            Assert.IsTrue(sim.DevelopResident(b.Id, "har").Ok, "öbür yuva ayrı");
            Assert.AreEqual(Loc.T("Yuva dolu."), sim.DevelopResidentCheck(c.Id, "har"));

            // Gelişimdeki kişi takas edilemez; dolu göreve giden takasla yuvaya inmez
            var cook = sim.Board.People.Single(p => p.Job == "cook");
            Assert.AreEqual(Loc.T("Gelişimdeki kişi takas edilemez; önce Boşta'ya al."), sim.AssignResident(a.Id, "cook").Msg);
            Assert.AreEqual(Loc.T("Gelişim yuvasına sürükle."), sim.AssignResident(cook.Id, a.Job).Msg);
            Assert.AreEqual(PlanningBoardData.DevelopHp, a.Job);
            Assert.AreEqual("cook", cook.Job);

            // Basılı fiş yuvayı kapatmaz (pano kilitlenmez)
            Assert.IsTrue(sim.AssignResident(b.Id, "rest").Ok);
            Assert.IsTrue(sim.PrintShift().Ok);
            Assert.IsTrue(sim.DevelopResident(b.Id, "har").Ok);
        }

        [Test]
        public void DevelopingPerson_JoinsNoRaid()
        {
            var sim = Ready();
            var tek = sim.Board.People.Single(p => p.Job == "tek");
            Assert.IsTrue(sim.DevelopResident(tek.Id, "can").Ok);
            var squad = sim.PlanningSquad();
            Assert.IsFalse(squad.Any(s => s.PersonId == tek.Id), "gelişim saha işi değil");
            Assert.AreEqual(PlanningBoardData.FieldJobs.Length - 1, squad.Count);
            Assert.IsNotNull(sim.PlanningRaidCheck());
            Assert.IsFalse(sim.StartLiberationRaid("weu_1").Ok);
        }

        [Test]
        public void DevelopingProducer_DoesNotWork()
        {
            var sim = Ready();
            var producer = sim.Board.People.Single(p => p.Job == "craft");
            int craft = producer.Skill("craft"), metal = sim.Board.Material("metal").Quantity;
            Assert.IsTrue(sim.QueueProduction("emp_cell").Ok);
            foreach (var input in sim.BoardRecipes.Single(r => r.Id == "emp_cell").Inputs)
                Assert.IsTrue(sim.ReserveProductionMaterial(input.Kind, input.Quantity).Ok);
            Assert.IsTrue(sim.DevelopResident(producer.Id, "can").Ok);
            Close(sim);
            Assert.IsFalse(sim.Board.Orders.Single().Started, "yuvadaki üretici işi başlatmaz");
            Assert.AreEqual(metal, sim.Board.Material("metal").Quantity);
            Assert.AreEqual(craft, producer.Skill("craft"));
        }

        [Test]
        public void DevelopingCook_GivesNoSavingOrExperience()
        {
            var sim = Ready();
            var cook = sim.Board.People.Single(p => p.Job == "cook");
            double withCook = sim.BoardConsumption;
            int skill = cook.Skill("cook");
            Assert.IsTrue(sim.DevelopResident(cook.Id, "can").Ok);
            Assert.Greater(sim.BoardConsumption, withCook, "yuvadaki aşçı tasarruf sağlamaz");
            Close(sim);
            Assert.AreEqual(skill, cook.Skill("cook"));
        }

        [Test]
        public void DevelopingWatcher_LeavesTheWatch()
        {
            var sim = Ready();
            var watcher = Idle(sim);
            Assert.IsTrue(sim.AssignResident(watcher.Id, "watch").Ok);
            Assert.IsTrue(sim.DevelopResident(watcher.Id, "can").Ok, "kişi görevinden doğrudan yuvaya geçer");
            Assert.IsFalse(sim.Board.People.Any(p => p.Alive && p.Job == "watch"));
            int intel = sim.Facility?.Intel ?? 0;
            Close(sim);
            Assert.AreEqual(intel, sim.Facility?.Intel ?? 0, "Gözetimde kimse yokken puan birikmez");
        }

        [Test]
        public void DevelopingPerson_HealsLikeADutyWorker()
        {
            var sim = Ready();
            var person = Idle(sim);
            person.Hp = person.MaxHp - 2;
            int hp = person.Hp;
            Assert.IsTrue(sim.DevelopResident(person.Id, "har").Ok);
            Close(sim);
            Assert.AreEqual(System.Math.Min(person.MaxHp, hp + sim.B.boardDutyHeal), person.Hp);
            Assert.AreEqual(1, person.Growth);
        }

        [Test]
        public void Counter_ResetsWhenTakenToIdleByHand()
        {
            var sim = Ready();
            var person = Idle(sim);
            int move = person.Move;
            Assert.IsTrue(sim.DevelopResident(person.Id, "har").Ok);
            Close(sim);
            Assert.AreEqual(1, person.Growth);
            Assert.IsTrue(sim.AssignResident(person.Id, "rest").Ok);
            Assert.AreEqual(0, person.Growth, "elle Boşta'ya alınan kişinin sayacı sıfırlanır");
            Close(sim);
            Assert.AreEqual(0, person.Growth);
            Assert.IsTrue(sim.DevelopResident(person.Id, "har").Ok);
            for (int i = 0; i < sim.B.boardDevelopShifts - 1; i++) Close(sim);
            Assert.AreEqual(sim.B.boardDevelopShifts - 1, person.Growth, "eski kapanış sayılmaz");
            Assert.AreEqual(move, person.Move);
        }

        /// <summary>
        /// Olay kısıtı kişiyi hemen Boşta'ya indirir; sayaç kapanışta sıfırlanır. Olayın hedefi aynı tohumlu ikiz oyundan okunur
        /// (hırsızlığın hedef havuzu göreve bakmaz, gelişim çekim yapmaz).
        /// </summary>
        [Test]
        public void Counter_ResetsWhenAnEventRestrictsThePerson()
        {
            var probe = ShelterEventKit.New(ShelterEventKit.For("hirsizlik"));
            ShelterEventKit.Arrange(probe, "hirsizlik");
            string target = ShelterEventKit.CloseTo(probe, "hirsizlik").PersonId;

            var sim = ShelterEventKit.New(ShelterEventKit.For("hirsizlik"));
            var person = sim.Board.Person(target);
            int maxHp = person.MaxHp;
            var developed = sim.DevelopResident(target, "can");
            Assert.IsTrue(developed.Ok, developed.Msg);
            ShelterEventKit.Arrange(sim, "hirsizlik");
            var e = ShelterEventKit.CloseTo(sim, "hirsizlik");
            Assert.AreEqual(target, e.PersonId, "ikiz oyunla aynı hedef");
            Assert.AreEqual(1, person.Growth);
            Assert.AreEqual(PlanningBoardData.DevelopHp, person.Job);

            ShelterEventKit.Decide(sim, "kisitla");
            Assert.IsTrue(person.Restricted);
            Assert.AreEqual("rest", person.Job, "kısıt gelişimdeki kişiyi de Boşta'ya indirir");
            sim.Shelter.Supplies = 50;
            ShelterEventKit.Close(sim);
            Assert.AreEqual(0, person.Growth, "olayla Boşta'ya inen kişinin sayacı sıfırlanır");
            Assert.AreEqual(maxHp, person.MaxHp);
            Assert.AreEqual(0, person.HpGains);
            Assert.AreEqual(Loc.T("Kısıtlı sakin bu göreve erişemez."), sim.DevelopResidentCheck(target, "can"));
        }

        [Test]
        public void Development_DrawsNoRandomness()
        {
            var sim = Ready();
            var twin = Ready();
            var person = Idle(sim);
            uint rng = sim.S.Rng.State;
            Assert.IsTrue(sim.DevelopResident(person.Id, "har").Ok);
            Assert.AreEqual(rng, sim.S.Rng.State);
            for (int i = 0; i < sim.B.boardDevelopShifts; i++)
            {
                Close(sim);
                Close(twin);
                Assert.AreEqual(twin.S.Rng.State, sim.S.Rng.State, "kapanış " + i);
            }
            Assert.AreEqual(twin.Board.Person(person.Id).Move + sim.B.boardDevelopMove, person.Move);
        }

        [Test]
        public void Replay_RestoresGrowthMoveMaxHpAndGains_ThenContinuesIdentically()
        {
            var sim = Ready();
            var person = Idle(sim);
            Assert.IsTrue(sim.DevelopResident(person.Id, "can").Ok);
            for (int i = 0; i < sim.B.boardDevelopShifts; i++) Close(sim);
            Assert.AreEqual(1, person.HpGains);
            Assert.IsTrue(sim.DevelopResident(person.Id, "har").Ok);
            Close(sim);
            Assert.AreEqual(1, person.Growth);
            Assert.IsTrue(sim.Record.commands.Any(c => c.kind == "board_develop" && c.a == person.Id && c.b == "can"));
            Assert.IsTrue(sim.Record.commands.Any(c => c.kind == "board_develop" && c.a == person.Id && c.b == "har"));

            var restored = Replay.Restore(RoundTrip(sim));
            Assert.AreEqual(0, restored.ReplayFailures);
            void Same(string what)
            {
                var back = restored.Board.Person(person.Id);
                Assert.AreEqual(person.Job, back.Job, what);
                Assert.AreEqual(person.Growth, back.Growth, what);
                Assert.AreEqual(person.Move, back.Move, what);
                Assert.AreEqual(person.MaxHp, back.MaxHp, what);
                Assert.AreEqual(person.Hp, back.Hp, what);
                Assert.AreEqual(person.HpGains, back.HpGains, what);
                Assert.AreEqual(sim.S.Rng.State, restored.S.Rng.State, what);
                Assert.AreEqual(UnityEngine.JsonUtility.ToJson(sim.Board), UnityEngine.JsonUtility.ToJson(restored.Board), what);
            }
            Same("devam noktası");
            int move = person.Move;
            for (int i = 1; i < sim.B.boardDevelopShifts; i++)
            {
                Close(sim);
                Close(restored);
            }
            Assert.AreEqual(move + sim.B.boardDevelopMove, person.Move);
            Same("devamdan sonra");
        }
    }
}
