using System.Collections.Generic;
using System.Linq;
using System.Text;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Revizyon 3 · Aşama 3 kartlı panonun bırakma kuralları (PLAN §4.7, §5.1): her hareket doğru türde ve doğru bağımsız
    /// değişkenlerle tek bir Core komutudur; takas tek komuttur; yanlış kart türü ve aynı yer komutsuzdur; baskın sürerken bırakma
    /// reddedilir ve hiçbir şey kayda girmez, baskından ve devir fişinden sonra plan yine açıktır; kısıtlı kişi için yalnız BOŞTA geçerlidir. <c>BoardDropRules.Valid</c>
    /// Core'un sonucunu önceden bilir ve gerekçesi Core'un iletisidir. Aşama 5 · [B]: stok kartı iş emrine <c>board_reserve</c>
    /// (ayrılan + 1), fiş depoya <c>board_reserve</c> (ayrılan − 1); eski konmuş fiş <c>board_stage</c> ile döner (tarif yolları
    /// <c>Rev3RecipeDragTests</c>'te).
    /// </summary>
    public sealed class Rev3BoardDropRulesTests
    {
        const string RaidMessage = "Baskın sürerken plan değiştirilemez.";
        static readonly string[] PocketJobs = { "tek", "emp", "ana", "craft", "cook" };
        /// <summary>KARAKTER GELİŞTİRME yuvaları (kayıt 24): cep görevleri ama komutları <c>board_develop</c>.</summary>
        static readonly string[] DevelopJobs = { PlanningBoardData.DevelopMove, PlanningBoardData.DevelopHp };

        [SetUp]
        public void Turkish() => Loc.SetLanguage(Loc.Turkish);

        [TearDown]
        public void RestoreTurkish() => Loc.SetLanguage(Loc.Turkish);

        // ---------------------------------------------------------------- kurulum (Rev3BoardSnapshotTests ile aynı)

        static Simulation Ready(uint seed = 79) => Simulation.NewGame(seed, new Balance
        { shelterEventsEnabled = false,
            planningBoardEnabled = true, liberationAlarmPerShift = 0, admissionKnockMin = 100, admissionKnockMax = 100,
        });

        /// <summary>
        /// Sunucunun ilk açılıştaki <c>RetireJobs</c>'u: otomatik üretim ve emekli görevlerin BOŞTA'ya alınması; depoda sahipsiz bir
        /// yardımcı eşya (test düzeni; kayıt 24'ten beri başlangıç kitinde sahipsiz eşya yok).
        /// </summary>
        static Simulation Retired(uint seed = 79)
        {
            var sim = Ready(seed);
            Assert.IsTrue(sim.EnableAutomaticProduction().Ok);
            foreach (var p in sim.Board.People.Where(p => p.Alive && (p.Job == "watch" || p.Job == "contact")).ToArray())
                Assert.IsTrue(sim.AssignResident(p.Id, "rest").Ok);
            Assert.IsNotNull(sim.AddBoardEquipment("emp_cell"));   // test düzeni: depodaki sahipsiz eşya
            return sim;
        }

        /// <summary>Karışık kadro: 5 kısıtlı, 6 yatıyor, 7 CAN gelişiminde, 0 EMP'de usta. Cepler 0–4'te (tek emp ana craft cook).</summary>
        static Simulation Mixed()
        {
            var sim = Retired();
            Restrict(sim, At(sim, 5).Id);
            Assert.IsTrue(sim.DevelopResident(At(sim, 7).Id, "can").Ok);
            At(sim, 6).Down = 2;                                    // test düzeni: yatan yaralı
            SetSkill(At(sim, 0), "emp", sim.B.boardExpertAt);       // test düzeni: konuda usta
            return sim;
        }

        static ResidentState At(Simulation sim, int index) => sim.Board.People[index];

        /// <summary>
        /// Test düzeni: olay kısıtının durumu (kısıtı yalnız olay kararı kurar; eski elle kısıt aşama 7'de silindi). Kişi Boşta'ya iner,
        /// bağlı olmayan eşyası depoya döner.
        /// </summary>
        static void Restrict(Simulation sim, string id)
        {
            var p = sim.Board.Person(id);
            p.Restricted = true;
            p.Job = "rest";
            sim.Admission.File(id).RestrictedUntil = sim.S.Day + 3;
            foreach (var e in sim.Board.Equipment.Where(e => e.OwnerId == id && !e.Bound)) e.OwnerId = null;
        }

        static void SetSkill(ResidentState p, string subject, int points)
        {
            var skill = p.Experience.FirstOrDefault(e => e.Subject == subject);
            if (skill == null) p.Experience.Add(new ResidentSkill { Subject = subject, Points = points });
            else skill.Points = points;
        }

        static BoardEquipment Item(Simulation sim, string kind, string ownerId) =>
            sim.Board.Equipment.First(e => e.Kind == kind && e.OwnerId == ownerId);

        /// <summary>Depodaki sahipsiz yardımcı eşya (<see cref="Retired"/>'ın EMP hücresi).</summary>
        static BoardEquipment Spare(Simulation sim) => Item(sim, "emp_cell", null);

        static int Metal(Simulation sim) => sim.Board.Material("metal")?.Quantity ?? 0;

        static BoardTarget Deck() => new BoardTarget(BoardTargetKind.Deck);

        /// <summary>Bırakmayı sunucunun yaptığı gibi yürütür; geçerli ve tek komut olmalı. Yazılan kaydı döner.</summary>
        static SavedCommand Drop(Simulation sim, BoardCardKind kind, string id, BoardTarget t, BoardUiState ui = null)
        {
            string label = kind + " " + id + " → " + t;
            Assert.IsTrue(BoardDropRules.Valid(kind, id, t, sim, ui), label + ": " + BoardDropRules.Reason(kind, id, t, sim, ui));
            Assert.IsFalse(BoardDropRules.IsLayoutOnly(kind, id, t, sim), label);
            var command = BoardDropRules.CommandFor(kind, id, t, sim, ui);
            Assert.IsNotNull(command, label);
            int before = sim.Record.commands.Count;
            uint rng = sim.S.Rng.State;
            var result = command(sim);
            Assert.IsTrue(result.Ok, label + ": " + result.Msg);
            Assert.AreEqual(before + 1, sim.Record.commands.Count, label + ": bir bırakma tek komuttur.");
            Assert.AreEqual(rng, sim.S.Rng.State, label + ": pano komutları RNG çekmez.");
            var c = sim.Record.commands[sim.Record.commands.Count - 1];
            Assert.AreEqual(sim.S.Day, c.day);
            return c;
        }

        static void AssertCommand(SavedCommand c, string kind, string a, string b)
        {
            Assert.AreEqual(kind, c.kind);
            Assert.AreEqual(a, c.a);
            Assert.AreEqual(b, c.b);
        }

        /// <summary>Komutsuz bırakma: komut yok, geçersiz (yerleşim dışı), ön koşul gerekçesi yok.</summary>
        static void AssertNoCommand(Simulation sim, BoardCardKind kind, string id, BoardTarget t, BoardUiState ui = null)
        {
            string label = kind + " " + id + " → " + t;
            Assert.IsNull(BoardDropRules.CommandFor(kind, id, t, sim, ui), label);
            Assert.IsFalse(BoardDropRules.Valid(kind, id, t, sim, ui), label);
            Assert.IsTrue(BoardDropRules.Plan(kind, id, t, sim, ui).IsNone, label);
            Assert.IsNull(BoardDropRules.Reason(kind, id, t, sim, ui), label);
        }

        /// <summary>Reddedilen bırakma: komut kurulur ama geçersizdir; çalıştırılırsa Core aynı iletiyle reddeder, kayıt ve durum değişmez.</summary>
        static void AssertRefused(Simulation sim, BoardCardKind kind, string id, BoardTarget t, string message, BoardUiState ui = null)
        {
            string label = kind + " " + id + " → " + t;
            Assert.IsFalse(BoardDropRules.Valid(kind, id, t, sim, ui), label);
            Assert.AreEqual(message, BoardDropRules.Reason(kind, id, t, sim, ui), label);
            var command = BoardDropRules.CommandFor(kind, id, t, sim, ui);
            Assert.IsNotNull(command, label);
            string before = State(sim);
            var result = command(sim);
            Assert.IsFalse(result.Ok, label);
            Assert.AreEqual(message, result.Msg, label);
            Assert.AreEqual(before, State(sim), label + ": reddedilen komut kayda girmez, durumu değiştirmez.");
        }

        static string State(Simulation sim)
        {
            var b = sim.Board;
            var sb = new StringBuilder();
            sb.Append(sim.S.Rng.State).Append('|').Append(sim.Record.commands.Count).Append('|').Append(b.Printed).Append('|');
            foreach (var p in b.People) sb.Append(p.Id).Append(p.Job).Append(p.Growth).Append(p.Restricted).Append(';');
            foreach (var e in b.Equipment) sb.Append(e.Id).Append(e.OwnerId).Append(';');
            foreach (var m in b.Materials) sb.Append(m.Kind).Append(m.Quantity).Append(';');
            foreach (var m in b.ProductionInputs) sb.Append(m.Kind).Append(m.Quantity).Append(';');
            foreach (var o in b.Orders)
            {
                sb.Append(o.Id).Append(o.RecipeId).Append(o.Remaining).Append(o.Started).Append(':');
                foreach (var r in o.Reserves) sb.Append(r.Kind).Append(r.Quantity).Append(',');
                sb.Append(';');
            }
            return sb.ToString();
        }

        // ---------------------------------------------------------------- kişi → cep / BOŞTA

        [Test]
        public void Person_ToAnEmptyPocketAndToBosta_IsOneAssign()
        {
            var sim = Retired();
            var cook = At(sim, 4);
            var idle = At(sim, 5);
            AssertCommand(Drop(sim, BoardCardKind.Person, cook.Id, BoardTarget.Bosta()), "board_assign", cook.Id, "rest");
            Assert.AreEqual("rest", cook.Job);
            AssertCommand(Drop(sim, BoardCardKind.Person, idle.Id, BoardTarget.Pocket("cook")), "board_assign", idle.Id, "cook");
            Assert.AreEqual("cook", idle.Job);
            Assert.AreEqual("rest", cook.Job, "Boş cebe bırakmada takas yok.");

            // Deste hedefi BOŞTA ile aynıdır; cep dikdörtgeni "rest" görevini de taşıyabilir
            AssertCommand(Drop(sim, BoardCardKind.Person, idle.Id, Deck()), "board_assign", idle.Id, "rest");
            AssertCommand(Drop(sim, BoardCardKind.Person, At(sim, 3).Id, BoardTarget.Pocket("rest")), "board_assign", At(sim, 3).Id, "rest");
        }

        [Test]
        public void Person_OnAnOccupiedPocket_SwapIsOneAssign_ItemsStayWithTheirOwners()
        {
            var sim = Retired();
            var tek = At(sim, 0);
            var idle = At(sim, 5);
            var kit = Item(sim, "kit_tek", tek.Id);
            AssertCommand(Drop(sim, BoardCardKind.Person, idle.Id, BoardTarget.Pocket("tek")), "board_assign", idle.Id, "tek");
            Assert.AreEqual("tek", idle.Job);
            Assert.AreEqual("rest", tek.Job, "Cepteki kişi gelenin eski yerine (BOŞTA) geçer.");
            Assert.AreEqual(tek.Id, kit.OwnerId, "Takasta eşyalar sahibinde kalır.");

            // İki cep arası takas: emp ↔ ana, yine tek komut
            var emp = At(sim, 1);
            var ana = At(sim, 2);
            AssertCommand(Drop(sim, BoardCardKind.Person, emp.Id, BoardTarget.Pocket("ana")), "board_assign", emp.Id, "ana");
            Assert.AreEqual("ana", emp.Job);
            Assert.AreEqual("emp", ana.Job);
        }

        [Test]
        public void Person_OnAnotherPersonCard_MeansThatPersonsPlace()
        {
            var sim = Retired();
            var craft = At(sim, 3);
            var cook = At(sim, 4);
            AssertCommand(Drop(sim, BoardCardKind.Person, craft.Id, BoardTarget.Person(cook.Id)), "board_assign", craft.Id, "cook");
            Assert.AreEqual("cook", craft.Job);
            Assert.AreEqual("craft", cook.Job);

            // Destedeki bir kartın üstü BOŞTA'dır: takas yok, yalnız gelen dinlenmeye geçer
            var idle = At(sim, 6);
            AssertCommand(Drop(sim, BoardCardKind.Person, cook.Id, BoardTarget.Person(idle.Id)), "board_assign", cook.Id, "rest");
            Assert.AreEqual("rest", idle.Job);
            Assert.AreEqual("rest", cook.Job);
        }

        // ---------------------------------------------------------------- KARAKTER GELİŞTİRME (kayıt 24)

        /// <summary>
        /// Eski EĞİTİM cebi ve konu satırları bırakma hedefi değildir. Gelişim yuvası (HAREKET +1 / CAN +1) bir cep: destedeki kart →
        /// tek <c>board_develop(kişi, yol)</c>; yuva tek kişilik (takas yok: "Yuva dolu."); yuvadaki kişinin üstü de yuvadır; yatan ve
        /// kısıtlı giremez; HAREKET tavanda ve CAN gelişimi bitmişken reddedilir; Core'a doğrudan atama gelişim yuvasını reddeder;
        /// gelişimdeki kişi başka bir dolu cebe takas edilemez, BOŞTA'ya <c>board_assign(kişi, rest)</c> ile döner.
        /// </summary>
        [Test]
        public void DevelopSlots_OneCommandEach_SingleOccupancyAndCaps()
        {
            var sim = Retired();
            var c = At(sim, 7);
            Assert.IsFalse(BoardLayout.PocketOpen("train", true), "EĞİTİM cebi kapalı");
            Assert.IsFalse(BoardDropRules.Valid(BoardCardKind.Person, c.Id, BoardTarget.Pocket("train"), sim), "cebe bırakılmaz");
            Assert.IsFalse(BoardDropRules.Valid(BoardCardKind.Person, c.Id, BoardTarget.Topic(2), sim), "konu satırı yok");

            c.Move = sim.B.boardMaxFieldMove - 1;   // test düzeni: HAREKET tavanın bir altında
            AssertCommand(Drop(sim, BoardCardKind.Person, c.Id, BoardTarget.Pocket(PlanningBoardData.DevelopMove)), "board_develop", c.Id, "har");
            Assert.AreEqual(PlanningBoardData.DevelopMove, c.Job);
            Assert.AreEqual(0, c.Growth);
            Assert.AreEqual(PlanningBoardData.DevelopMove, BoardDropRules.PlaceOf(sim.Board, c, BoardDropRules.WatchOpen(sim)));
            Assert.AreSame(c, BoardDropRules.Occupant(sim.Board, PlanningBoardData.DevelopMove));
            AssertNoCommand(sim, BoardCardKind.Person, c.Id, BoardTarget.Pocket(PlanningBoardData.DevelopMove));

            // Yuva tek kişilik: ikinci kişi ne yuvaya ne yuvadaki kişinin üstüne girer
            var other = At(sim, 6);
            AssertRefused(sim, BoardCardKind.Person, other.Id, BoardTarget.Pocket(PlanningBoardData.DevelopMove), "Yuva dolu.");
            AssertRefused(sim, BoardCardKind.Person, other.Id, BoardTarget.Person(c.Id), "Yuva dolu.");
            Assert.AreEqual("Gelişim yuvasına sürükle.", sim.AssignResidentCheck(other.Id, PlanningBoardData.DevelopHp), "doğrudan atama yok");

            // Gelişimdeki kişi dolu bir cebe takas edilemez; BOŞTA'ya döner
            AssertRefused(sim, BoardCardKind.Person, c.Id, BoardTarget.Pocket("tek"), "Gelişimdeki kişi takas edilemez; önce Boşta'ya al.");
            AssertCommand(Drop(sim, BoardCardKind.Person, c.Id, BoardTarget.Bosta()), "board_assign", c.Id, "rest");
            Assert.AreEqual("rest", c.Job);

            // Tavanlar: HAREKET tavanda ise HAREKET yuvası kapalı, CAN açık; CAN gelişimi bitince CAN yuvası kapalı
            c.Move = sim.B.boardMaxFieldMove;   // test düzeni
            AssertRefused(sim, BoardCardKind.Person, c.Id, BoardTarget.Pocket(PlanningBoardData.DevelopMove), "HAREKET en yüksek değerde.");
            Assert.IsTrue(BoardDropRules.Valid(BoardCardKind.Person, c.Id, BoardTarget.Pocket(PlanningBoardData.DevelopHp), sim));
            c.HpGains = sim.B.boardDevelopMaxHpGain;   // test düzeni
            AssertRefused(sim, BoardCardKind.Person, c.Id, BoardTarget.Pocket(PlanningBoardData.DevelopHp), "CAN gelişimi tamamlandı.");

            // Kısıtlı ve yatan kişi gelişime giremez (gerekçe Core'un)
            var r = At(sim, 5);
            Restrict(sim, r.Id);
            AssertRefused(sim, BoardCardKind.Person, r.Id, BoardTarget.Pocket(PlanningBoardData.DevelopHp), "Kısıtlı sakin bu göreve erişemez.");
            other.Down = 2;   // test düzeni: yatan yaralı
            AssertRefused(sim, BoardCardKind.Person, other.Id, BoardTarget.Pocket(PlanningBoardData.DevelopHp), "Yatan yaralı önce dinlenmeli.");
        }


        // ---------------------------------------------------------------- eşya

        [Test]
        public void Item_ToAPersonCard_IsOneEquip_SameSlotSwapIsOneCommand()
        {
            var sim = Retired();
            var tek = At(sim, 0);
            var emp = At(sim, 1);
            var ana = At(sim, 2);
            var spare = Spare(sim);
            AssertCommand(Drop(sim, BoardCardKind.Item, spare.Id, BoardTarget.Person(tek.Id)), "board_equip", spare.Id, tek.Id);
            Assert.AreEqual(tek.Id, spare.OwnerId);

            // Kayıt 28: kit satırı türe bağlı değil; başka bir kit takas yapmaz, kişi ikisini de taşır (en çok üç eşya)
            var kitTek = Item(sim, "kit_tek", tek.Id);
            var kitEmp = Item(sim, "kit_emp", emp.Id);
            AssertCommand(Drop(sim, BoardCardKind.Item, kitTek.Id, BoardTarget.Person(emp.Id)), "board_equip", kitTek.Id, emp.Id);
            Assert.AreEqual(emp.Id, kitTek.OwnerId);
            Assert.AreEqual(emp.Id, kitEmp.OwnerId);

            // Yardımcı ekipman tektir: eskisi yeni eşyanın önceki sahibine geçer (iki kişilik takas, tek komut)
            var wire = sim.AddBoardEquipment(FacilityGear.Wire, tek.Id);      // test düzeni
            var charge = sim.AddBoardEquipment(FacilityGear.Charge, ana.Id);  // test düzeni
            AssertCommand(Drop(sim, BoardCardKind.Item, wire.Id, BoardTarget.Person(ana.Id)), "board_equip", wire.Id, ana.Id);
            Assert.AreEqual(ana.Id, wire.OwnerId);
            Assert.AreEqual(tek.Id, charge.OwnerId);
        }

        [Test]
        public void Item_OnAPocket_GoesToItsOccupant_ToDepoAndHurda()
        {
            var sim = Retired();
            var tek = At(sim, 0);
            var ana = At(sim, 2);
            var cook = At(sim, 4);
            var spare = Spare(sim);
            AssertCommand(Drop(sim, BoardCardKind.Item, spare.Id, BoardTarget.Pocket("cook")), "board_equip", spare.Id, cook.Id);
            Assert.AreEqual(cook.Id, spare.OwnerId);

            var armor = Item(sim, "armor", tek.Id);
            AssertCommand(Drop(sim, BoardCardKind.Item, armor.Id, BoardTarget.Pocket("ana")), "board_equip", armor.Id, ana.Id);
            Assert.AreEqual(ana.Id, armor.OwnerId);

            // DEPO: sahibinden depoya (personId null kaydedilir)
            AssertCommand(Drop(sim, BoardCardKind.Item, armor.Id, BoardTarget.Store()), "board_equip", armor.Id, null);
            Assert.IsNull(armor.OwnerId);

            // HURDA: kişideki eşya da sökülür; +1 metal
            var kitAna = Item(sim, "kit_ana", ana.Id);
            int metal = Metal(sim);
            int count = sim.Board.Equipment.Count;
            AssertCommand(Drop(sim, BoardCardKind.Item, kitAna.Id, BoardTarget.Hurda()), "board_scrap", kitAna.Id, null);
            Assert.IsNull(sim.Board.EquipmentItem(kitAna.Id));
            Assert.AreEqual(count - 1, sim.Board.Equipment.Count);
            Assert.AreEqual(metal + sim.B.boardScrapMetal, Metal(sim));
        }

        // ---------------------------------------------------------------- hammadde ve fişler

        [Test]
        public void Material_ToOrder_IsAbsoluteReserve()
        {
            var sim = Retired();
            Assert.IsTrue(sim.QueueProduction("armor").Ok);
            int free = sim.BoardMaterialFree("metal");
            Assert.AreEqual(sim.B.boardStartMetal, free);
            AssertCommand(Drop(sim, BoardCardKind.Material, "metal", BoardTarget.Order()), "board_reserve", "metal", "1");
            AssertCommand(Drop(sim, BoardCardKind.Material, "metal", BoardTarget.Order()), "board_reserve", "metal", "2");
            AssertCommand(Drop(sim, BoardCardKind.Material, "kumas", BoardTarget.Order()), "board_reserve", "kumas", "1");
            Assert.AreEqual(2, BoardDropRules.Reserved(sim.Board, "metal"));
            Assert.AreEqual(2, BoardDropRules.ChipCount(sim.Board, "metal"));
            Assert.AreEqual(0, BoardDropRules.Staged(sim.Board, "metal"), "B'de konmuş fiş yazılmaz.");
            Assert.AreEqual(free - 2, sim.BoardMaterialFree("metal"));
            Assert.IsNull(sim.BoardPlanCheck(), "Tarifin girdileri tam: plan açık.");

            // Önizleme: başlık İŞ EMRİ ← tür, gövde serbest sayısı
            var p = BoardPreviewText.For(BoardCardKind.Material, "devre", BoardTarget.Order(), sim);
            Assert.AreEqual("İŞ EMRİ ← DEVRE", p.Title);
        }

        [Test]
        public void Chip_ToDepot_IsReserveMinusOne()
        {
            var sim = Retired();
            Assert.IsTrue(sim.QueueProduction("armor").Ok);
            Assert.IsTrue(sim.ReserveProductionMaterial("metal", 2).Ok);
            AssertCommand(Drop(sim, BoardCardKind.Chip, BoardUiState.ChipId("metal", 1), BoardTarget.Store()), "board_reserve", "metal", "1");
            Assert.AreEqual(1, BoardDropRules.Reserved(sim.Board, "metal"));
            AssertNoCommand(sim, BoardCardKind.Chip, BoardUiState.ChipId("metal", 1), BoardTarget.Store());
            var p = BoardPreviewText.For(BoardCardKind.Chip, BoardUiState.ChipId("metal", 0), BoardTarget.Store(), sim);
            Assert.AreEqual("DEPO ← METAL", p.Title);
            AssertCommand(Drop(sim, BoardCardKind.Chip, BoardUiState.ChipId("metal", 0), BoardTarget.Store()), "board_reserve", "metal", "0");
            Assert.AreEqual(0, BoardDropRules.ChipCount(sim.Board, "metal"));
            Assert.AreEqual(sim.B.boardStartMetal, sim.BoardMaterialFree("metal"));
        }

        [Test]
        public void LegacyStagedChip_ComesFirst_AndReturnsWithStage()
        {
            // Eski (A dönemi) kayıt: konmuş fiş + yeni emir; fiş sırası önce konmuşlar, sonra ayrılanlar
            var sim = Retired();
            Assert.IsTrue(sim.StageProductionMaterial("metal", 1).Ok);
            Assert.IsTrue(sim.QueueProduction("armor").Ok);
            Assert.IsTrue(sim.ReserveProductionMaterial("metal", 1).Ok);
            Assert.AreEqual(2, BoardDropRules.ChipCount(sim.Board, "metal"));
            AssertCommand(Drop(sim, BoardCardKind.Chip, BoardUiState.ChipId("metal", 0), BoardTarget.Store()), "board_stage", "metal", "0");
            Assert.AreEqual(1, BoardDropRules.ChipCount(sim.Board, "metal"));
            AssertCommand(Drop(sim, BoardCardKind.Chip, BoardUiState.ChipId("metal", 0), BoardTarget.Store()), "board_reserve", "metal", "0");
            Assert.AreEqual(0, BoardDropRules.ChipCount(sim.Board, "metal"));
        }

        [Test]
        public void Chip_MovedOnTheOrderSheet_IsLayoutOnly_NothingRecorded()
        {
            var sim = Retired();
            Assert.IsTrue(sim.QueueProduction("armor").Ok);
            Assert.IsTrue(sim.ReserveProductionMaterial("metal", 1).Ok);
            string chip = BoardUiState.ChipId("metal", 0);
            string before = State(sim);
            Assert.IsTrue(BoardDropRules.IsLayoutOnly(BoardCardKind.Chip, chip, BoardTarget.Order(), sim));
            Assert.IsTrue(BoardDropRules.Valid(BoardCardKind.Chip, chip, BoardTarget.Order(), sim));
            Assert.IsNull(BoardDropRules.CommandFor(BoardCardKind.Chip, chip, BoardTarget.Order(), sim));
            Assert.AreEqual(before, State(sim));
            Assert.IsFalse(BoardDropRules.IsLayoutOnly(BoardCardKind.Chip, BoardUiState.ChipId("metal", 1), BoardTarget.Order(), sim), "Fazladan fiş yok.");
            Assert.IsFalse(BoardDropRules.IsLayoutOnly(BoardCardKind.Material, "metal", BoardTarget.Order(), sim));

            // Eski konmuş fiş de kâğıt üstünde yer değiştirebilir
            var legacy = Retired();
            Assert.IsTrue(legacy.StageProductionMaterial("metal", 1).Ok);
            Assert.IsTrue(BoardDropRules.IsLayoutOnly(BoardCardKind.Chip, chip, BoardTarget.Order(), legacy));
        }

        [Test]
        public void NoOrder_MaterialRefused_CoreMessage()
        {
            var sim = Retired();
            Assert.Greater(sim.BoardMaterialFree("metal"), 0);
            AssertRefused(sim, BoardCardKind.Material, "metal", BoardTarget.Order(), "Girdisi ayrılabilen bir taslak iş yok.");
            Assert.IsNull(BoardDropRules.CanPick(BoardCardKind.Material, "metal", sim), "Serbest var: kart kalkar, bırakış reddedilir (yetersiz kaynak değil).");

            // Otomatik üretimsiz (eski) kayıtta da aynı yol
            var manual = Ready();
            Assert.IsFalse(manual.Board.AutomaticProduction);
            AssertRefused(manual, BoardCardKind.Material, "metal", BoardTarget.Order(), "Girdisi ayrılabilen bir taslak iş yok.");
        }

        [Test]
        public void Material_NotInRecipe_OrFull_Refused()
        {
            var sim = Retired();
            Assert.IsTrue(sim.QueueProduction("armor").Ok);
            AssertRefused(sim, BoardCardKind.Material, "devre", BoardTarget.Order(), "Bu tarif için uygun tür ve miktarı ayır.");
            AssertRefused(sim, BoardCardKind.Material, "kimyasal", BoardTarget.Order(), "Bu tarif için uygun tür ve miktarı ayır.");
            Assert.IsTrue(sim.ReserveProductionMaterial("kumas", sim.B.boardArmorCloth).Ok);
            AssertRefused(sim, BoardCardKind.Material, "kumas", BoardTarget.Order(), "Bu tarif için uygun tür ve miktarı ayır.");

            // Başlamış emir ayırma almaz; fiş de çizilmez (girdiler ödendi)
            var started = Ready();
            Assert.IsTrue(started.QueueProduction("emp_cell").Ok);
            Assert.IsTrue(started.ReserveProductionMaterial("metal", started.B.boardEmpMetal).Ok);
            Assert.IsTrue(started.ReserveProductionMaterial("devre", started.B.boardEmpCircuits).Ok);
            Assert.IsTrue(started.PrintShift().Ok, started.BoardPlanCheck());
            Assert.IsTrue(started.FileShift(started.Board.ReceiptId).Ok);
            Assert.IsTrue(started.Board.Orders[0].Started, "EMP hücresi iki vardiya sürer.");
            Assert.AreEqual(0, BoardDropRules.ChipCount(started.Board, "metal"));
            AssertRefused(started, BoardCardKind.Material, "metal", BoardTarget.Order(), "Girdisi ayrılabilen bir taslak iş yok.");
            AssertNoCommand(started, BoardCardKind.Chip, BoardUiState.ChipId("metal", 0), BoardTarget.Store());
        }

        [Test]
        public void Material_WithoutAFreeUnit_IsRefused_AndCannotBePicked()
        {
            // Zırh emri + kumaşın son serbest birimi ayrıldı (öbürü eski konmuş fiş): kumaşın serbesti 0
            var sim = Retired();
            Assert.IsTrue(sim.StageProductionMaterial("kumas", sim.BoardMaterialFree("kumas") - sim.B.boardArmorCloth).Ok);
            Assert.IsTrue(sim.QueueProduction("armor").Ok);
            Assert.IsTrue(sim.ReserveProductionMaterial("kumas", sim.B.boardArmorCloth).Ok);
            Assert.AreEqual(0, sim.BoardMaterialFree("kumas"));
            Assert.AreEqual("Serbest hammadde yetersiz.", BoardDropRules.CanPick(BoardCardKind.Material, "kumas", sim));

            // Tarifin istediği türde serbest 0 ve ihtiyaç dolmamış: Core "Serbest hammadde yetersiz." der
            var tight = Retired();
            Assert.IsTrue(tight.StageProductionMaterial("metal", tight.BoardMaterialFree("metal")).Ok);   // eski konmuş fiş serbesti yer
            Assert.IsTrue(tight.QueueProduction("armor").Ok);
            AssertRefused(tight, BoardCardKind.Material, "metal", BoardTarget.Order(), "Serbest hammadde yetersiz.");
        }

        // ---------------------------------------------------------------- komutsuz bırakmalar

        [Test]
        public void SameTarget_HasNoCommand()
        {
            var sim = Retired();
            Assert.IsTrue(sim.StageProductionMaterial("metal", 1).Ok);
            var tek = At(sim, 0);
            var idle = At(sim, 5);
            AssertNoCommand(sim, BoardCardKind.Person, tek.Id, BoardTarget.Pocket("tek"));
            AssertNoCommand(sim, BoardCardKind.Person, tek.Id, BoardTarget.Person(tek.Id));
            AssertNoCommand(sim, BoardCardKind.Person, idle.Id, BoardTarget.Bosta());
            AssertNoCommand(sim, BoardCardKind.Person, idle.Id, Deck());
            AssertNoCommand(sim, BoardCardKind.Person, idle.Id, BoardTarget.Person(At(sim, 6).Id));
            AssertNoCommand(sim, BoardCardKind.Item, Item(sim, "kit_tek", tek.Id).Id, BoardTarget.Person(tek.Id));
            AssertNoCommand(sim, BoardCardKind.Item, Item(sim, "kit_tek", tek.Id).Id, BoardTarget.Pocket("tek"));
            AssertNoCommand(sim, BoardCardKind.Item, Spare(sim).Id, BoardTarget.Store());
            AssertNoCommand(sim, BoardCardKind.Material, "metal", BoardTarget.Store());
        }

        [Test]
        public void WrongCardKindOrOutside_HasNoCommand()
        {
            var sim = Retired();
            Assert.IsTrue(sim.StageProductionMaterial("metal", 1).Ok);
            var tek = At(sim, 0);
            var spare = Spare(sim).Id;
            var outside = new[]
            {
                BoardTarget.None, new BoardTarget(BoardTargetKind.Empty), new BoardTarget(BoardTargetKind.Back),
                new BoardTarget(BoardTargetKind.Folder),
            };

            // Kişi: DEPO, HURDA, iş emri, pano dışı; geçersiz satır ve bilinmeyen kişi
            foreach (var t in new[] { BoardTarget.Store(), BoardTarget.Hurda(), BoardTarget.Order() }.Concat(outside))
                AssertNoCommand(sim, BoardCardKind.Person, tek.Id, t);
            AssertNoCommand(sim, BoardCardKind.Person, tek.Id, BoardTarget.Topic(-1));
            AssertNoCommand(sim, BoardCardKind.Person, tek.Id, BoardTarget.Topic(PlanningBoardData.Subjects.Length));
            AssertNoCommand(sim, BoardCardKind.Person, "yok-1", BoardTarget.Pocket("cook"));
            AssertNoCommand(sim, BoardCardKind.Person, null, BoardTarget.Pocket("cook"));

            // Eşya: kapalı EĞİTİM cebi, BOŞTA, deste, iş emri, konu, pano dışı; bilinmeyen eşya
            foreach (var t in new[] { BoardTarget.Pocket("train"), BoardTarget.Bosta(), Deck(), BoardTarget.Order(), BoardTarget.Topic(0) }.Concat(outside))
                AssertNoCommand(sim, BoardCardKind.Item, spare, t);
            AssertNoCommand(sim, BoardCardKind.Item, spare, BoardTarget.Person("yok-1"));
            AssertNoCommand(sim, BoardCardKind.Item, "esya-999", BoardTarget.Hurda());

            // Stok kartı yalnız iş emrine; fiş yalnız DEPO'ya (iş emri içinde yer değiştirme komutsuzdur)
            foreach (var t in new[] { BoardTarget.Hurda(), BoardTarget.Pocket("tek"), BoardTarget.Person(tek.Id), BoardTarget.Bosta() }.Concat(outside))
                AssertNoCommand(sim, BoardCardKind.Material, "metal", t);
            AssertNoCommand(sim, BoardCardKind.Material, "altin", BoardTarget.Order());
            string chip = BoardUiState.ChipId("metal", 0);
            foreach (var t in new[] { BoardTarget.Hurda(), BoardTarget.Pocket("tek"), BoardTarget.Person(tek.Id) }.Concat(outside))
                AssertNoCommand(sim, BoardCardKind.Chip, chip, t);
            AssertNoCommand(sim, BoardCardKind.Chip, "chip:metal", BoardTarget.Store());
            AssertNoCommand(sim, BoardCardKind.Chip, BoardUiState.ChipId("devre", 0), BoardTarget.Store());

            // [B] Tarif kopyası yalnız iş emrine (kuyruk; Rev3RecipeDragTests), defterine dönüşü ve başka hedefler komutsuz
            Assert.AreEqual(BoardDropAction.Queue, BoardDropRules.Plan(BoardCardKind.Recipe, "kit_tek", BoardTarget.Order(), sim).Action);
            foreach (var t in new[] { BoardTarget.Book(), BoardTarget.Store(), BoardTarget.Hurda(), BoardTarget.Pocket("tek"), BoardTarget.Bosta() }.Concat(outside))
                AssertNoCommand(sim, BoardCardKind.Recipe, "kit_tek", t);
            AssertNoCommand(sim, BoardCardKind.Recipe, "altin_kulce", BoardTarget.Order());

            // Panosuz kayıt
            Assert.IsNull(BoardDropRules.CommandFor(BoardCardKind.Person, tek.Id, BoardTarget.Pocket("cook"), null));
            Assert.IsFalse(BoardDropRules.Valid(BoardCardKind.Person, tek.Id, BoardTarget.Pocket("cook"), null));
            Assert.IsFalse(BoardDropRules.Valid(BoardCardKind.Chip, chip, BoardTarget.Order(), null));
        }

        // ---------------------------------------------------------------- fişten ve baskından sonra açık plan

        /// <summary>Fiş basılınca pano kilitlenmez: her hareket aynı tek komuttur, fişin metni plana uyar, kimliği aynı kalır ve vardiya o fişle
        /// kapanır.</summary>
        [Test]
        public void PrintedSlip_LeavesThePlanOpen_EveryGestureWorks_AndTheSlipStillFiles()
        {
            var sim = Retired();
            Assert.IsTrue(sim.QueueProduction("armor").Ok);
            Assert.IsTrue(sim.ReserveProductionMaterial("metal", 2).Ok);
            Assert.IsTrue(sim.ReserveProductionMaterial("kumas", 1).Ok);
            Assert.IsTrue(sim.DevelopResident(At(sim, 7).Id, "can").Ok);
            Assert.IsTrue(sim.PrintShift().Ok, sim.BoardPlanCheck());
            string slip = sim.Board.ReceiptId, text = sim.Board.ReceiptText;
            ResidentState tek = At(sim, 0), ana = At(sim, 2), idle = At(sim, 5), other = At(sim, 6);

            AssertCommand(Drop(sim, BoardCardKind.Person, idle.Id, BoardTarget.Pocket("tek")), "board_assign", idle.Id, "tek");
            Assert.AreEqual(("tek", "rest"), (idle.Job, tek.Job), "takas");
            Assert.AreNotEqual(text, sim.Board.ReceiptText, "fişin metni plana uyar");
            AssertCommand(Drop(sim, BoardCardKind.Person, other.Id, BoardTarget.Pocket(PlanningBoardData.DevelopMove)), "board_develop", other.Id, "har");
            AssertCommand(Drop(sim, BoardCardKind.Person, At(sim, 4).Id, BoardTarget.Bosta()), "board_assign", At(sim, 4).Id, "rest");
            var armor = Item(sim, "armor", tek.Id);
            AssertCommand(Drop(sim, BoardCardKind.Item, armor.Id, BoardTarget.Store()), "board_equip", armor.Id, null);
            var spare = Spare(sim);
            AssertCommand(Drop(sim, BoardCardKind.Item, spare.Id, BoardTarget.Person(idle.Id)), "board_equip", spare.Id, idle.Id);
            var kit = Item(sim, "kit_ana", ana.Id);
            AssertCommand(Drop(sim, BoardCardKind.Item, kit.Id, BoardTarget.Hurda()), "board_scrap", kit.Id, null);
            string chip = BoardUiState.ChipId("metal", 1);
            Assert.IsTrue(BoardDropRules.IsLayoutOnly(BoardCardKind.Chip, chip, BoardTarget.Order(), sim), "fiş kâğıt üstünde oynar");
            AssertCommand(Drop(sim, BoardCardKind.Chip, chip, BoardTarget.Store()), "board_reserve", "metal", "1");
            AssertCommand(Drop(sim, BoardCardKind.Material, "metal", BoardTarget.Order()), "board_reserve", "metal", "2");

            Assert.IsTrue(sim.Board.Printed, "fiş çıkış tepsisinde");
            Assert.AreEqual(slip, sim.Board.ReceiptId, "aynı fiş");
            Assert.AreEqual(sim.BoardReceiptPreview, sim.Board.ReceiptText, "fiş son planı yazar");
            int day = sim.S.Day;
            var filed = sim.FileShift(slip);
            Assert.IsTrue(filed.Ok, filed.Msg);
            Assert.AreEqual(day + 1, sim.S.Day);
        }

        /// <summary>Fişten sonra eksik bırakılan plan fişi durdurur (Core'un iletisiyle); tamamlanınca aynı fiş kapanır.</summary>
        [Test]
        public void PrintedSlip_IsCheckedAgain_WhenItIsFiled()
        {
            var sim = Retired();
            Assert.IsTrue(sim.PrintShift().Ok, sim.BoardPlanCheck());
            string slip = sim.Board.ReceiptId;
            AssertCommand(Drop(sim, BoardCardKind.Recipe, "armor", BoardTarget.Order()), "board_queue", "armor", null);
            string why = sim.BoardPlanCheck(), before = State(sim);
            Assert.IsNotNull(why, "girdisiz emir");
            var refused = sim.FileShift(slip);
            Assert.IsFalse(refused.Ok);
            Assert.AreEqual(why, refused.Msg);
            Assert.AreEqual(before, State(sim), "vardiya kapanmadı");
            string order = sim.Board.Orders[0].Id;
            AssertCommand(Drop(sim, BoardCardKind.Recipe, order, BoardTarget.Book()), "board_cancel", order, null);
            Assert.IsTrue(sim.FileShift(slip).Ok);
        }

        [Test]
        public void RaidOrdered_RefusesWhileTheRaidRuns_ThenThePlanIsOpenAgain()
        {
            var sim = Ready();
            var idle = At(sim, 7);
            Assert.IsTrue(sim.StartLiberationRaid("weu_1").Ok);
            AssertRefused(sim, BoardCardKind.Person, idle.Id, BoardTarget.Pocket("cook"), RaidMessage);
            AssertRefused(sim, BoardCardKind.Item, sim.Board.Equipment.First().Id, BoardTarget.Hurda(), RaidMessage);
            FacilityDeskKit.WinRaid(sim);
            Assert.IsNull(sim.S.Raid);
            AssertCommand(Drop(sim, BoardCardKind.Person, idle.Id, BoardTarget.Pocket("cook")), "board_assign", idle.Id, "cook");
            AssertCommand(Drop(sim, BoardCardKind.Recipe, "armor", BoardTarget.Order()), "board_queue", "armor", null);
        }

        // ---------------------------------------------------------------- GÖZETİM (tesis aşama 5)

        /// <summary>
        /// GÖZETİM bir cep (tek kip: hep açık): destedeki kart → tek <c>board_assign(kişi, watch)</c>; dolu cebe takas tek komut
        /// (eski görevli öbürünün yerine); GÖZETİM'deki kart BOŞTA'ya → <c>board_assign(kişi, rest)</c>; eşya GÖZETİM'deki kişiye
        /// (cep dikdörtgeni) <c>board_equip</c>. Hiçbiri RNG çekmez.
        /// </summary>
        [Test]
        public void WatchPocket_AssignsWatch_SwapsAndReturns()
        {
            var sim = Retired();
            Assert.IsTrue(BoardDropRules.WatchOpen(sim));
            var first = sim.Board.People.First(p => p.Alive && p.Job == "rest" && p.Down <= 0 && !p.Restricted);
            AssertCommand(Drop(sim, BoardCardKind.Person, first.Id, BoardTarget.Pocket("watch")), "board_assign", first.Id, "watch");
            Assert.AreEqual("watch", first.Job);
            Assert.AreEqual("watch", BoardDropRules.PlaceOf(sim.Board, first, true));
            Assert.AreSame(first, BoardDropRules.Occupant(sim.Board, "watch", true));
            AssertNoCommand(sim, BoardCardKind.Person, first.Id, BoardTarget.Pocket("watch"));

            // Takas: cepteki aşçı GÖZETİM'e → tek komut, eski görevli MUTFAK'a
            var cook = BoardDropRules.Occupant(sim.Board, "cook");
            AssertCommand(Drop(sim, BoardCardKind.Person, cook.Id, BoardTarget.Pocket("watch")), "board_assign", cook.Id, "watch");
            Assert.AreEqual("cook", first.Job, "takas: eski görevli öbürünün yerine");
            // Kişinin üstüne bırakma = o kişinin yeri
            AssertCommand(Drop(sim, BoardCardKind.Person, first.Id, BoardTarget.Person(cook.Id)), "board_assign", first.Id, "watch");
            Assert.AreEqual("cook", cook.Job);

            var spare = Spare(sim);
            AssertCommand(Drop(sim, BoardCardKind.Item, spare.Id, BoardTarget.Pocket("watch")), "board_equip", spare.Id, first.Id);
            AssertCommand(Drop(sim, BoardCardKind.Person, first.Id, BoardTarget.Bosta()), "board_assign", first.Id, "rest");
            Assert.IsNull(BoardDropRules.Occupant(sim.Board, "watch", true));
        }

        [Test]
        public void Valid_PredictsTheCoreResult_ForEveryPersonAndPlace_WithWatch()
        {
            var sim = MixedWatch();
            var ids = sim.Board.People.Select(p => p.Id).ToArray();
            var targets = new List<BoardTarget> { BoardTarget.Pocket("watch"), BoardTarget.Bosta() };
            targets.AddRange(PocketJobs.Concat(DevelopJobs).Select(job => BoardTarget.Pocket(job)));
            targets.AddRange(ids.Select(id => BoardTarget.Person(id)));
            var counts = Predict(ref sim, BoardCardKind.Person, ids, targets, MixedWatch);
            Assert.Greater(counts.accepted, 0);
            Assert.Greater(counts.refused, 0);
        }

        /// <summary><see cref="Mixed"/>; aşçı (4) GÖZETİM'de, MUTFAK boş.</summary>
        static Simulation MixedWatch()
        {
            var sim = Retired();
            Restrict(sim, At(sim, 5).Id);
            Assert.IsTrue(sim.DevelopResident(At(sim, 7).Id, "can").Ok);
            At(sim, 6).Down = 2;
            Assert.IsTrue(sim.AssignResident(At(sim, 4).Id, "watch").Ok);
            return sim;
        }

        // ---------------------------------------------------------------- kısıtlı ve yatan kişi

        /// <summary>Olay kısıtındaki kişi: hiçbir cep (gelişim yuvaları dahil) açık değil (gerekçe Core'un); BOŞTA zaten yeri
        /// (komutsuz).</summary>
        [Test]
        public void RestrictedPerson_OnlyBosta()
        {
            var sim = Retired();
            var r = At(sim, 5);
            Restrict(sim, r.Id);
            Assert.AreEqual("rest", r.Job);

            foreach (var job in PocketJobs)
            {
                string reason = BoardDropRules.Reason(BoardCardKind.Person, r.Id, BoardTarget.Pocket(job), sim);
                Assert.IsFalse(BoardDropRules.Valid(BoardCardKind.Person, r.Id, BoardTarget.Pocket(job), sim), job);
                Assert.AreEqual(sim.AssignResidentCheck(r.Id, job), reason, job);
                Assert.AreEqual("Kısıtlı sakin bu göreve erişemez.", reason, job);
            }
            foreach (var job in DevelopJobs)
                Assert.AreEqual("Kısıtlı sakin bu göreve erişemez.", BoardDropRules.Reason(BoardCardKind.Person, r.Id, BoardTarget.Pocket(job), sim), job);
            Assert.IsFalse(BoardDropRules.Valid(BoardCardKind.Person, r.Id, BoardTarget.Person(At(sim, 0).Id), sim));
            AssertNoCommand(sim, BoardCardKind.Person, r.Id, BoardTarget.Bosta());

            // Kısıtlı kişiye eşya verilmez
            AssertRefused(sim, BoardCardKind.Item, Spare(sim).Id, BoardTarget.Person(r.Id), "Bu sakin teçhizat kullanamıyor.");

            // Test düzeni: kısıtlı kişi bir ceptedir; geçerli hedef yalnız BOŞTA
            Assert.IsTrue(sim.AssignResident(At(sim, 4).Id, "rest").Ok);
            r.Job = "cook";
            var valid = PocketJobs.Select(job => BoardTarget.Pocket(job)).Concat(new[] { BoardTarget.Bosta(), Deck() })
                .Where(t => BoardDropRules.Valid(BoardCardKind.Person, r.Id, t, sim)).ToArray();
            CollectionAssert.AreEqual(new[] { BoardTarget.Bosta(), Deck() }, valid);
            AssertCommand(Drop(sim, BoardCardKind.Person, r.Id, BoardTarget.Bosta()), "board_assign", r.Id, "rest");
        }

        [Test]
        public void BedriddenPerson_OnlyBostaIsValid_ItemsMayStillGoToThem()
        {
            var sim = Retired();
            var bed = At(sim, 6);
            bed.Down = 2;   // test düzeni: yatan yaralı
            foreach (var job in PocketJobs)
                Assert.AreEqual("Yatan yaralı önce dinlenmeli.", BoardDropRules.Reason(BoardCardKind.Person, bed.Id, BoardTarget.Pocket(job), sim), job);
            Assert.IsFalse(BoardDropRules.Valid(BoardCardKind.Person, bed.Id, BoardTarget.Topic(0), sim));
            AssertNoCommand(sim, BoardCardKind.Person, bed.Id, BoardTarget.Bosta());

            // Cepteki biri yatan yarayla takas olmaz; destedeki kartın üstü BOŞTA olduğu için geçerlidir
            Assert.IsTrue(BoardDropRules.Valid(BoardCardKind.Person, At(sim, 0).Id, BoardTarget.Person(bed.Id), sim));
            var spare = Spare(sim);
            AssertCommand(Drop(sim, BoardCardKind.Item, spare.Id, BoardTarget.Person(bed.Id)), "board_equip", spare.Id, bed.Id);
        }

        // ---------------------------------------------------------------- Valid = Core'un sonucu

        [Test]
        public void Valid_PredictsTheCoreResult_ForEveryPersonAndPlace()
        {
            var sim = Mixed();
            var ids = sim.Board.People.Select(p => p.Id).ToArray();
            var targets = new List<BoardTarget>();
            targets.AddRange(PocketJobs.Concat(DevelopJobs).Select(job => BoardTarget.Pocket(job)));
            targets.Add(BoardTarget.Bosta());
            for (int row = 0; row < PlanningBoardData.Subjects.Length; row++) targets.Add(BoardTarget.Topic(row));
            targets.AddRange(ids.Select(id => BoardTarget.Person(id)));
            var counts = Predict(ref sim, BoardCardKind.Person, ids, targets, Mixed);
            Assert.Greater(counts.accepted, 0);
            Assert.Greater(counts.refused, 0);
        }

        [Test]
        public void Valid_PredictsTheCoreResult_ForEveryItemAndTarget()
        {
            var sim = Mixed();
            var ids = sim.Board.Equipment.Select(e => e.Id).ToArray();
            var targets = new List<BoardTarget> { BoardTarget.Store(), BoardTarget.Hurda() };
            targets.AddRange(PocketJobs.Select(job => BoardTarget.Pocket(job)));
            targets.AddRange(sim.Board.People.Select(p => BoardTarget.Person(p.Id)));
            var counts = Predict(ref sim, BoardCardKind.Item, ids, targets, Mixed);
            Assert.Greater(counts.accepted, 0);
            Assert.Greater(counts.refused, 0);
        }

        /// <summary>
        /// Her (kart, hedef) için: komut yoksa geçersiz; varsa çalıştırılır ve Core'un sonucu <c>Valid</c>'e, reddin iletisi
        /// <c>Reason</c>'a eşit olmalı. Başarılı komut tam bir kayıt satırı yazar; ardından simülasyon baştan kurulur.
        /// </summary>
        static (int accepted, int refused) Predict(ref Simulation sim, BoardCardKind kind, IEnumerable<string> ids, IEnumerable<BoardTarget> targets,
            System.Func<Simulation> fresh)
        {
            int accepted = 0, refused = 0;
            var all = targets.ToArray();
            foreach (var id in ids)
            foreach (var t in all)
            {
                string label = kind + " " + id + " → " + t;
                bool valid = BoardDropRules.Valid(kind, id, t, sim);
                var command = BoardDropRules.CommandFor(kind, id, t, sim);
                if (command == null)
                {
                    Assert.IsFalse(valid, label + ": komutsuz bırakma geçerli sayılmaz.");
                    continue;
                }
                string reason = BoardDropRules.Reason(kind, id, t, sim);
                int before = sim.Record.commands.Count;
                uint rng = sim.S.Rng.State;
                var result = command(sim);
                Assert.AreEqual(valid, result.Ok, label + ": " + result.Msg);
                Assert.AreEqual(rng, sim.S.Rng.State, label);
                if (result.Ok)
                {
                    Assert.IsNull(reason, label);
                    Assert.AreEqual(before + 1, sim.Record.commands.Count, label);
                    accepted++;
                    sim = fresh();
                }
                else
                {
                    Assert.AreEqual(reason, result.Msg, label);
                    Assert.AreEqual(before, sim.Record.commands.Count, label);
                    refused++;
                }
            }
            return (accepted, refused);
        }
    }
}
