using System.Collections.Generic;
using System.Linq;
using System.Text;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Revizyon 3 · Aşama 3 kartlı panonun anlık görüntüsü (PLAN §4, §5.1): gerçek bir kartlı simülasyondan başlık, kilit nedeni,
    /// şerit önceliği, cepler ve deste, hammadde, kit yığınları, fişler, eşya sırası, ölüm günlüğü, dosya ve konular. Görüntü kurmak
    /// RNG çekmez, komut yazmaz, Core durumunu değiştirmez.
    /// <para>
    /// Aşama 5 · R18 (PLAN W4, [B]): defter sayfaları Core tariflerinden (TR/EN, denge), iş emri formunun durumları (E14), formun
    /// tahmini = gerçek kapanış (E13), ayrılan girdilerden fişler, yeni ürün (E20) ve sunum durumunun eşitlenmesi (E19),
    /// <see cref="ProductionForecast"/> = devir fişinin üretimi.
    /// </para>
    /// </summary>
    public sealed class Rev3BoardSnapshotTests
    {
        const string Minus = "−";

        [SetUp]
        public void Turkish() => Loc.SetLanguage(Loc.Turkish);

        [TearDown]
        public void RestoreTurkish() => Loc.SetLanguage(Loc.Turkish);

        static Simulation Ready(uint seed = 79) => Simulation.NewGame(seed, new Balance
        { shelterEventsEnabled = false,
            planningBoardEnabled = true, liberationAlarmPerShift = 0, admissionKnockMin = 100, admissionKnockMax = 100,
        });

        /// <summary>
        /// Sunucunun ilk açılıştaki <c>RetireJobs</c>'u: otomatik üretim ve emekli görevin (contact) BOŞTA'ya alınması.
        /// Açılışta kimse "watch"ta değildir.
        /// </summary>
        static Simulation Retired(uint seed = 79)
        {
            var sim = Ready(seed);
            Assert.IsTrue(sim.EnableAutomaticProduction().Ok);
            foreach (var p in sim.Board.People.Where(p => p.Alive && (p.Job == "watch" || p.Job == "contact")).ToArray())
                Assert.IsTrue(sim.AssignResident(p.Id, "rest").Ok);
            return sim;
        }

        static BoardSnapshot Build(Simulation sim, BoardUiState ui = null, bool english = false, bool inputBlocked = false, bool storyHold = false) =>
            PlanningBoardSnapshotBuilder.Build(sim, ui ?? new BoardUiState(), english, inputBlocked, storyHold);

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

        /// <summary>Kadronun ilk kişisi giriş odasında düşer ve ekipçe çıkarılır (yatıyor), üçüncüsü kaçışta geride kalır (ölür); baskın
        /// oda zinciriyle kazanılır (tek kip).</summary>
        static Simulation RaidWithLoss(out string lost, out string rescued)
        {
            var sim = Ready();
            var squad = sim.PlanningSquad();
            rescued = squad[0].PersonId;
            lost = squad[2].PersonId;
            Assert.IsTrue(sim.StartLiberationRaid("weu_1").Ok);
            FacilityDeskKit.ResolveRaid(sim, true, FacilityDeskKit.Rescued, FacilityDeskKit.Returns, FacilityDeskKit.LeftBehind);
            Assert.IsFalse(sim.Board.Person(lost).Alive);
            Assert.Greater(sim.Board.Person(rescued).Down, 0);
            return sim;
        }

        static string Fingerprint(Simulation sim)
        {
            var b = sim.Board;
            var sb = new StringBuilder();
            sb.Append(sim.S.Rng.State).Append('|').Append(sim.Record.commands.Count).Append('|').Append(sim.S.Day).Append('|')
              .Append(sim.Shelter.Supplies.ToString("R")).Append('|').Append(b.Printed).Append('|');
            foreach (var p in b.People)
                sb.Append(p.Id).Append(p.Job).Append(p.Hp).Append(p.Down).Append(p.Restricted).Append(p.Move).Append(p.MaxHp).Append(p.Growth).Append(p.HpGains)
                  .Append(string.Join(",", p.Experience.Select(x => x.Subject + x.Points))).Append(';');
            foreach (var e in b.Equipment) sb.Append(e.Id).Append(e.OwnerId).Append(e.Charges).Append(';');
            foreach (var m in b.Materials) sb.Append(m.Kind).Append(m.Quantity).Append(';');
            foreach (var m in b.ProductionInputs) sb.Append(m.Kind).Append(m.Quantity).Append(';');
            foreach (var o in b.Orders)
                sb.Append(o.Id).Append(o.RecipeId).Append(o.Remaining).Append(o.Started)
                  .Append(string.Join(",", o.Reserves.Select(r => r.Kind + r.Quantity))).Append(';');
            sb.Append(string.Join(",", b.LastCompleted)).Append('|').Append(b.NextEquipmentId).Append(b.NextOrderId).Append('|');
            var a = sim.Admission;
            sb.Append(a.Group.Count).Append('|').Append(a.Passed.Count).Append('|');
            foreach (var f in a.Files) sb.Append(f.PersonId).Append(f.Departed).Append(f.RestrictedUntil).Append(f.ClueCount).Append(';');
            return sb.ToString();
        }

        // ---------------------------------------------------------------- başlık ve düzenlenebilirlik

        [Test]
        public void Header_AtV001_AfterRetire_ReadsDesignValue()
        {
            var s = Build(Retired());
            // Tasarım değeri 2,1 idi (tüketim 0,35); aşama 8 dengesiyle (2026-11-15) 8 × 0,40 − 0,7 = 2,5
            Assert.AreEqual("V.001 · erzak 24 (" + Minus + "2,5) · 8/10 kişi", s.Header);
            Assert.AreEqual("PLAN AÇIK · 8/10 kişi", s.EntryLine);
            Assert.AreEqual("1 eşya → 1 metal", s.HurdaPlateLine);
            Assert.AreEqual(s.HurdaPlateLine, s.HurdaLine);
        }

        [Test]
        public void Header_English_UsesDecimalPointAndTheEnglishSentence()
        {
            var sim = Retired();
            Loc.SetLanguage(Loc.English, new Dictionary<string, string>
            {
                { "V.{0:000} · erzak {1} ({2}) · {3}/{4} kişi", "S.{0:000} · rations {1} ({2}) · {3}/{4} people" },
            });
            var s = Build(sim, english: true);
            Assert.IsTrue(s.English);
            Assert.AreEqual("S.001 · rations 24 (" + Minus + "2.5) · 8/10 people", s.Header);
        }

        /// <summary>Pano kilitlenmez: yalnız baskın sürerken düzenlenemez; baskın bitince ve fiş basılınca kartlar ve tarifler yine tutulur, giriş
        /// satırı hep "PLAN AÇIK".</summary>
        [Test]
        public void Plan_StaysOpen_AfterTheRaidAndAfterTheSlip()
        {
            void Open(BoardSnapshot s, bool editable, string when)
            {
                Assert.AreEqual((editable, editable, editable), (s.Editable, s.RecipesDraggable, s.Order.CardDraggable), when);
                StringAssert.StartsWith("PLAN AÇIK · ", s.EntryLine, when);
            }
            var sim = ArmorOrder();
            Open(Build(sim), true, "plan");
            Assert.IsTrue(sim.StartLiberationRaid("weu_1").Ok);
            Open(Build(sim), false, "baskın sürerken");
            FacilityDeskKit.WinRaid(sim);
            Assert.IsNull(sim.S.Raid);
            Open(Build(sim), true, "baskından sonra");
            Assert.IsTrue(sim.PrintShift().Ok, sim.BoardPlanCheck());
            Open(Build(sim), true, "fişten sonra");
        }

        [Test]
        public void Editable_FollowsInputBlockAndStoryHold_NotThePrintedSlip()
        {
            var sim = Retired();
            Assert.IsTrue(Build(sim).Editable);
            Assert.IsFalse(Build(sim, inputBlocked: true).Editable);
            Assert.IsFalse(Build(sim, storyHold: true).Editable);
            Assert.IsTrue(sim.PrintShift().Ok);
            Assert.IsTrue(Build(sim).Editable, "basılı fiş panoyu kilitlemez");
            var empty = PlanningBoardSnapshotBuilder.Build(null, null, false, false, false);
            Assert.IsFalse(empty.Editable);
            Assert.AreEqual(4, empty.Materials.Count(m => m != null));
            Assert.AreEqual(4, empty.Kits.Count(k => k != null && k.Count == 0), "dört yığın");
        }

        [Test]
        public void Build_DrawsNoRandomness_RecordsNothing_ChangesNothing()
        {
            var sim = Retired();
            Assert.IsTrue(sim.StageProductionMaterial("metal", 1).Ok);
            Assert.IsTrue(sim.DevelopResident(At(sim, 7).Id, "can").Ok);
            string before = Fingerprint(sim);
            uint rng = sim.S.Rng.State;
            int commands = sim.Record.commands.Count;
            var ui = new BoardUiState { SelectedId = At(sim, 0).Id, TrainingTopic = "cook" };
            var first = Build(sim, ui);
            Build(sim, ui, inputBlocked: true, storyHold: true);
            Build(sim, new BoardUiState { SelectedId = sim.Board.Equipment[0].Id });
            Loc.SetLanguage(Loc.English, new Dictionary<string, string>());
            Build(sim, ui, english: true);
            Loc.SetLanguage(Loc.Turkish);
            var again = Build(sim, ui);
            Assert.AreEqual(rng, sim.S.Rng.State);
            Assert.AreEqual(commands, sim.Record.commands.Count);
            Assert.AreEqual(before, Fingerprint(sim));
            Assert.AreEqual(first.Header, again.Header);
            CollectionAssert.AreEqual(first.People.Select(p => p.Strip), again.People.Select(p => p.Strip));
        }

        // ---------------------------------------------------------------- cepler ve deste

        [Test]
        public void Pockets_AndDeck_EligibleFirstThenTheRest_InPeopleOrder()
        {
            var sim = Retired();
            var s = Build(sim);
            Assert.AreEqual(At(sim, 0).Id, s.PocketOccupant["tek"]);
            Assert.AreEqual(At(sim, 1).Id, s.PocketOccupant["emp"]);
            Assert.AreEqual(At(sim, 2).Id, s.PocketOccupant["ana"]);
            Assert.AreEqual(At(sim, 3).Id, s.PocketOccupant["craft"]);
            Assert.AreEqual(At(sim, 4).Id, s.PocketOccupant["cook"]);
            Assert.IsFalse(s.PocketOccupant.ContainsKey("train"));
            CollectionAssert.AreEqual(new[] { At(sim, 5).Id, At(sim, 6).Id, At(sim, 7).Id }, s.DeckOrder);
            Assert.AreEqual("rest", s.Person(At(sim, 5).Id).JobId, "Kurucu 6–8 BOŞTA destesinde başlar.");

            // Kısıtlı kişi üst karttan iner (K4-A: üst kart Boşta'nın ilk uygun kişisi)
            Restrict(sim, At(sim, 5).Id);
            CollectionAssert.AreEqual(new[] { At(sim, 6).Id, At(sim, 7).Id, At(sim, 5).Id }, Build(sim).DeckOrder);
        }

        /// <summary>
        /// Tesis aşama 5 · GÖZETİM (tek kip: cep hep açık): açılışta cep boş; görevli atanınca cep dolar, kartın görevi watch, şeridi
        /// dinleme puanı.
        /// </summary>
        [Test]
        public void WatchPocket_FillsWithTheWatcher()
        {
            var on = Retired();
            var idle = At(on, 5);
            Assert.IsFalse(Build(on).PocketOccupant.ContainsKey("watch"), "açılışta GÖZETİM boş");
            Assert.IsTrue(on.AssignResident(idle.Id, "watch").Ok);
            var s = Build(on);
            Assert.IsTrue(s.WatchOpen);
            Assert.AreEqual(idle.Id, s.PocketOccupant["watch"]);
            CollectionAssert.DoesNotContain(s.DeckOrder, idle.Id);
            Assert.AreEqual("watch", s.Person(idle.Id).JobId);
            Assert.AreEqual("Dinleme · PAFTA 1", s.Person(idle.Id).Strip, "her vardiya bir pafta (bedel 1)");
            Assert.AreEqual(StripTone.Blue, s.Person(idle.Id).StripTone, "Rev6 3.23: gözetimin şerit bandı mavi");
            Assert.AreEqual("her vardiya bir pafta · sıradaki: PAFTA 1", s.Person(idle.Id).HoverLine);
        }

        [Test]
        public void Deck_PutsTheBedriddenLast_DeadHaveNoPlace()
        {
            var sim = RaidWithLoss(out string lost, out string rescued);
            var s = Build(sim);
            // Kurucu 6–8 destede, sırayla; yatan en altta
            CollectionAssert.AreEqual(new[] { At(sim, 5).Id, At(sim, 6).Id, At(sim, 7).Id, rescued }, s.DeckOrder);
            Assert.IsFalse(s.DeckOrder.Contains(lost));
            Assert.IsFalse(s.PocketOccupant.ContainsValue(lost));
            Assert.IsFalse(s.PocketOccupant.ContainsKey("tek"));
            Assert.IsFalse(s.PocketOccupant.ContainsKey("ana"));
            Assert.AreEqual(lost, s.People.Last().Id, "Ölüler listenin sonunda (havuz önce canlılara).");
            Assert.AreEqual(sim.Board.People.Count(p => p.Alive), s.People.Count(p => !p.Lost));
        }

        // ---------------------------------------------------------------- kişi kartı

        [Test]
        public void Strip_LostAndBedRest_FromARealRaid()
        {
            var sim = RaidWithLoss(out string lost, out string rescued);
            var s = Build(sim);
            var dead = s.Person(lost);
            Assert.IsTrue(dead.Lost);
            Assert.AreEqual("Kayıp · V.001", dead.Strip);
            Assert.AreEqual(StripTone.Ink, dead.StripTone);
            Assert.IsFalse(dead.Injured || dead.Bedridden || dead.Restricted || dead.Isolated);

            var bed = s.Person(rescued);
            Assert.AreEqual("Yatıyor · " + sim.Board.Person(rescued).Down + " v.", bed.Strip);
            Assert.AreEqual(StripTone.Bed, bed.StripTone, "Rev6 3.23: yatışın şerit bandı kahve (yatış yaralılıktan önce gelir)");
            Assert.IsTrue(bed.Bedridden);
            Assert.IsTrue(bed.Injured);
            Assert.IsTrue(bed.Hurt);
            Assert.AreEqual("rest", bed.JobId);
        }

        [Test]
        public void Strip_RestrictedDevelopRestAndDuty_FirstMatchWins()
        {
            var sim = Retired();
            var restricted = At(sim, 5);
            var trainee = At(sim, 6);
            var hurt = At(sim, 7);
            Restrict(sim, restricted.Id);
            Assert.IsTrue(sim.DevelopResident(trainee.Id, "can").Ok);
            var s = Build(sim);
            Assert.AreEqual("Kısıtlı · 3 v.", s.Person(restricted.Id).Strip);
            Assert.AreEqual(StripTone.Ink, s.Person(restricted.Id).StripTone, "Rev6 3.23: kırmızı yok (S22); kısıtı damga taşır");
            Assert.IsTrue(s.Person(restricted.Id).Restricted);
            // KARAKTER GELİŞTİRME (kayıt 24, Rev6 A3 · K4): yuva cep; yuvadaki kişi cebinde ve "Gelişimde" şeridiyle (Ek 4 · E3 11.10)
            Assert.AreEqual("Gelişimde", s.Person(trainee.Id).Strip);
            Assert.AreEqual(PlanningBoardData.DevelopHp, s.Person(trainee.Id).JobId);
            Assert.AreEqual("Boşta", s.Person(hurt.Id).Strip);
            Assert.AreEqual(StripTone.Mute, s.Person(hurt.Id).StripTone);
            // Ek 4 · E3 11.4 (tasarım C-kisi, K4), kayıt 28: kadro cebinin kart şeridi "Saha · KADRO"; üzerine gelme satırı görev adı
            Assert.AreEqual("Saha · KADRO", s.Person(At(sim, 0).Id).Strip);
            Assert.AreEqual("Saha · KADRO", s.Person(At(sim, 1).Id).Strip);
            Assert.AreEqual("Baskın kadrosu", s.Person(At(sim, 0).Id).HoverLine, "üzerine gelme satırı görev adını korur");
            Assert.AreEqual("Baskın kadrosu", s.Person(At(sim, 1).Id).HoverLine);
            Assert.AreEqual(StripTone.Ink, s.Person(At(sim, 0).Id).StripTone);

            hurt.Hp = hurt.MaxHp - 1;   // test düzeni: yaralı dinlenen
            var injured = Build(sim).Person(hurt.Id);
            // Rev6 3.23 · S16: yaralının amber şeridi kapanış canını yazar; yeri üzerine gelme satırının başında
            Assert.AreEqual("kapanışta +1 can", injured.Strip);
            Assert.AreEqual(StripTone.Hurt, injured.StripTone);
            Assert.IsTrue(injured.Injured);
            Assert.AreEqual(hurt.Hp + "/" + hurt.MaxHp, injured.StatValues[0]);
            Assert.AreEqual(hurt.Name, injured.HoverTitle);
            Assert.AreEqual("Boşta · kapanışta +1 can", injured.HoverLine);
        }

        [Test]
        public void PersonCard_MasteryLettersTiers_AndFieldPocketShowsRaidValues()
        {
            var sim = Retired();
            var tek = At(sim, 0);
            tek.Experience.Single(e => e.Subject == PlanningBoardData.FieldSubject).Points = sim.B.boardExperiencedAt;   // test düzeni: kademe 2
            var s = Build(sim, new BoardUiState { SelectedId = tek.Id });
            var card = s.Person(tek.Id);
            // Kayıt 28: üç ustalık satırı (SAHA, ÜRETİM, MUTFAK); kartın dizisi yedi yerli, kalanı boş
            CollectionAssert.AreEqual(new[] { "S", "Ü", "M" }, card.MasteryLetters.Take(PlanningBoardData.Subjects.Length));
            Assert.AreEqual(2, card.MasteryTiers[0]);
            Assert.IsTrue(card.MasteryTiers.Skip(1).All(t => t == 0));
            CollectionAssert.AreEqual(new[] { "CAN", "HAR", "GÜÇ" }, card.StatLabels);
            var slot = sim.PlanningSquad().Single(x => x.PersonId == tek.Id);
            Assert.AreEqual(System.Math.Min(sim.B.boardMaxFieldMove, tek.Move + sim.B.boardFieldSkillMoveBonus), slot.Move);
            Assert.AreEqual(DeskFormat.Int(slot.Move), card.StatValues[1], "Saha cebinde baskının gerçek HAR değeri.");
            Assert.AreEqual(DeskFormat.Int(slot.Power), card.StatValues[2]);
            Assert.AreEqual(tek.Name, card.Name);
            Assert.AreEqual(Loc.T(tek.Profession), card.Job);
            Assert.AreEqual("tek", card.JobId);
            Assert.IsTrue(card.Selected);
            Assert.IsFalse(s.People.Where(p => p.Id != tek.Id).Any(p => p.Selected));
            Assert.AreEqual(tek.Id, s.SelectedId);

            var cook = At(sim, 4);
            Assert.AreEqual(DeskFormat.Int(cook.Move), s.Person(cook.Id).StatValues[1], "Saha dışı cepte temel değer.");
        }

        [Test]
        public void PortraitKey_FoldsToAsciiLowerCase_AndDropsTheNumericSuffix()
        {
            Assert.AreEqual("ipek", PlanningBoardSnapshotBuilder.PortraitKeyOf("İpek"));
            Assert.AreEqual("suna", PlanningBoardSnapshotBuilder.PortraitKeyOf("Suna 12"));
            Assert.AreEqual("yalcin", PlanningBoardSnapshotBuilder.PortraitKeyOf("Yalcin 25"));
            Assert.AreEqual("sule", PlanningBoardSnapshotBuilder.PortraitKeyOf("Şule"));
            Assert.AreEqual("ozgur", PlanningBoardSnapshotBuilder.PortraitKeyOf("Özgür"));
            Assert.AreEqual("", PlanningBoardSnapshotBuilder.PortraitKeyOf(null));
            var sim = Retired();
            var s = Build(sim);
            Assert.IsTrue(s.People.All(p => p.PortraitKey == PlanningBoardSnapshotBuilder.PortraitKeyOf(p.Name)));
        }

        // ---------------------------------------------------------------- depo

        [Test]
        public void Materials_FreeHeldAndStockAboveTwenty()
        {
            var sim = Retired();
            sim.AddBoardMaterial("metal", 22);   // test düzeni: 25 metal
            Assert.IsTrue(sim.StageProductionMaterial("metal", 2).Ok);
            var s = Build(sim);
            var metal = s.Materials[0];
            Assert.AreEqual("metal", metal.Kind);
            Assert.AreEqual("METAL", metal.Name);
            Assert.AreEqual(25, metal.Stock);
            Assert.AreEqual(23, metal.Free);
            Assert.AreEqual(2, metal.Held);
            Assert.AreEqual("serbest 23 · stok 25 · ayrı 2", metal.HoverLine, "stok ve ayrılan yalnız üstüne gelince (Ek5-F8)");
            Assert.AreEqual(sim.BoardMaterialFree("metal"), metal.Free);
            CollectionAssert.AreEqual(new[] { "metal", "devre", "kumas", "kimyasal" }, s.Materials.Select(m => m.Kind));
            CollectionAssert.AreEqual(new[] { "METAL", "DEVRE", "KUMAŞ", "KİMYASAL" }, s.Materials.Select(m => m.Name));
            Assert.AreEqual(0, s.Materials[1].Held);
            Assert.AreEqual(s.Materials[1].Stock, s.Materials[1].Free);
        }

        [Test]
        public void Chips_OnePerStagedUnit_CapEight_EveryStagedKindShows()
        {
            var sim = Retired();
            sim.AddBoardMaterial("metal", 10);   // test düzeni
            Assert.IsTrue(sim.StageProductionMaterial("metal", 6).Ok);
            Assert.IsTrue(sim.StageProductionMaterial("devre", 2).Ok);
            Assert.IsTrue(sim.StageProductionMaterial("kumas", 2).Ok);
            var s = Build(sim);
            CollectionAssert.AreEqual(new[]
            {
                "chip:metal:0", "chip:metal:1", "chip:metal:2", "chip:metal:3", "chip:devre:0", "chip:devre:1", "chip:kumas:0", "chip:kumas:1",
            }, s.Chips.Select(c => c.Id));
            Assert.AreEqual("METAL", s.Chips[0].Name);
            Assert.AreEqual(3, s.Chips[3].Index);
            Assert.AreEqual(6, s.Materials[0].Held, "Tam sayı stok kartında.");

            Assert.IsTrue(sim.StageProductionMaterial("metal", 1).Ok);
            CollectionAssert.AreEqual(new[] { "chip:metal:0", "chip:devre:0", "chip:devre:1", "chip:kumas:0", "chip:kumas:1" },
                Build(sim).Chips.Select(c => c.Id));
        }

        [Test]
        public void KitStacks_CountTextAndNewestOnTop()
        {
            var sim = Retired();
            var kit = sim.AddBoardEquipment("kit_emp");   // test düzeni: depoda bir EMP kiti
            var s = Build(sim);
            CollectionAssert.AreEqual(new[] { "kit_tek", "kit_emp", "kit_ana", "armor" }, s.Kits.Where(k => k != null).Select(k => k.Kind));
            Assert.AreEqual(0, s.Kits[0].Count);
            Assert.AreEqual("×0", s.Kits[0].CountText);
            Assert.IsEmpty(s.Kits[0].TopIds);
            Assert.AreEqual(1, s.Kits[1].Count, "kişinin üstündeki kit yığında sayılmaz");
            CollectionAssert.AreEqual(new[] { kit.Id }, s.Kits[1].TopIds);

            var worn = sim.Board.Equipment.First(e => e.Kind == "armor" && e.OwnerId != null);
            Assert.IsTrue(sim.EquipResident(worn.Id, null).Ok);
            var added = Enumerable.Range(0, 3).Select(_ => sim.AddBoardEquipment("armor").Id).ToArray();   // test düzeni
            var armor = Build(sim).Kits[3];
            Assert.AreEqual(4, armor.Count);
            Assert.AreEqual("×4", armor.CountText);
            CollectionAssert.AreEqual(added, armor.TopIds, "En çok üç kart, alttan üste; en yeni üstte.");
        }

        [Test]
        public void Items_BehindAPerson_AreCompactedKitArmorAid()
        {
            var sim = Retired();
            var owner = At(sim, 0);
            var wire = sim.AddBoardEquipment(FacilityGear.Wire);   // test düzeni: depodaki yardımcı eşya
            Assert.IsTrue(sim.EquipResident(wire.Id, owner.Id).Ok);
            var s = Build(sim);
            CollectionAssert.AreEqual(new[] { ItemSlotKind.Kit, ItemSlotKind.Armor, ItemSlotKind.Aid },
                s.Items.Where(i => i.OwnerId == owner.Id).Select(i => i.Slot));
            var card = s.Item(wire.Id);
            Assert.AreEqual("Örme seti", card.Name);
            Assert.AreEqual("baskında 2 hak · tel ya da kalas", card.UseLine);
            Assert.AreEqual(owner.Name + " · " + card.UseLine, card.HoverLine);
            Assert.AreEqual("baskın yeteneği: Sabotaj", s.Items.Single(i => i.Kind == "kit_tek").UseLine);

            var armor = sim.Board.Equipment.Single(e => e.Kind == "armor" && e.OwnerId == owner.Id);
            Assert.IsTrue(sim.EquipResident(armor.Id, null).Ok);
            var after = Build(sim);
            CollectionAssert.AreEqual(new[] { ItemSlotKind.Kit, ItemSlotKind.Aid }, after.Items.Where(i => i.OwnerId == owner.Id).Select(i => i.Slot));
            Assert.IsNull(after.Item(armor.Id).OwnerId);
            Assert.AreEqual("DEPO · ilk hasarı karşılar, kırılır", after.Item(armor.Id).HoverLine);
            Assert.AreEqual(sim.Board.Equipment.Count, after.Items.Count);
        }

        // ---------------------------------------------------------------- kayıplar

        [Test]
        public void DeathLog_GivesTheRaidDay_NullWithoutAnEntry()
        {
            var sim = RaidWithLoss(out string lost, out string rescued);
            Assert.AreEqual(sim.S.Day, BoardDeathLog.DeathDay(sim, lost));
            Assert.IsNull(BoardDeathLog.DeathDay(sim, rescued), "Kurtarılan kişi ölmedi.");
            Assert.IsNull(BoardDeathLog.DeathDay(sim, "yok-1"));
            Assert.IsNull(BoardDeathLog.DeathDay(null, lost));

            var s = Build(sim);
            Assert.AreEqual(1, s.Lost.Count);
            Assert.AreEqual(lost, s.Lost[0].Id);
            Assert.AreEqual(sim.Board.Person(lost).Name, s.Lost[0].Name);
            Assert.AreEqual("Kayıp · V.001", s.Lost[0].Line);
            Assert.IsEmpty(Build(Retired()).Lost, "çekilen kişi kayıp değildir");
        }

        // ---------------------------------------------------------------- konular ve dosya


        [Test]
        public void Folder_SelectedPerson_Pages_LegacyTabsClosed()
        {
            var sim = Retired();
            var p = At(sim, 7);
            var s = Build(sim, new BoardUiState { SelectedId = p.Id });
            Assert.AreEqual(DeskText.Upper(p.Name, DeskLang.Tr), s.FolderCoverLine);
            var f = s.Folder;
            Assert.IsNotNull(f);
            Assert.AreEqual(p.Id, f.PersonId);
            Assert.AreEqual(p.Name, f.Name);
            Assert.IsTrue(f.Left.Any(l => l.Label == "MESLEK" && l.Value == Loc.T(p.Profession)));
            Assert.AreEqual(3 + 1, f.Left.SkipWhile(l => l.Label != "USTALIK").TakeWhile(l => l.Label != "TEÇHİZAT").Count(), "USTALIK başlığı + üç konu (kayıt 28)");
            Assert.AreEqual(3, PlanningBoardData.Subjects.Length, "kayıt 28: üç ustalık konusu");
            Assert.AreEqual("sakin-8", p.Id, "kurucu fikstürü");
            Assert.AreEqual("KALICI KİŞİ DOSYASI", f.RightHeader, "sağ sayfanın üst satırı (ikinci tur kararı)");
            Assert.IsFalse(f.Right.Any(l => l.Label == "KALICI KİŞİ DOSYASI"), "başlık satırlar arasında tekrarlanmaz");
            Assert.IsFalse(f.DossierRight.Any(l => l.Label == "KALICI KİŞİ DOSYASI"));
            Assert.IsTrue(f.Right.Any(l => l.Section && l.Label == "KAYIT"));
            Assert.AreEqual("evet", f.Right.Single(l => l.Label == "KURUCU").Value);
            Assert.IsFalse(f.Right.Any(l => l.Label == "BELGE NO" || l.Label == "DIŞ KAYIT" || l.Label == "İNCELEME"), "eski belge ve inceleme satırları yok");
            Assert.IsFalse(f.Right.Any(l => l.Value != null && l.Value.StartsWith("KARAR")), "kurucuda karar satırı yok");
            // Eski sekmeler (İNCELE, ERİŞİM, TAHLİYE) ve künye aşama 7'de söküldü: kısıt ve yollama yalnız olay kararıyla
            Assert.IsNull(typeof(FolderData).GetField("LegacyActions"));
            Assert.IsNull(typeof(FolderData).GetField("AdmissionHeader"));

            var none = Build(sim, new BoardUiState { SelectedId = "yok-1" });
            Assert.IsNull(none.Folder);
            Assert.IsNull(none.SelectedId);
            Assert.AreEqual("— kart seç —", none.FolderCoverLine);
        }

        [Test]
        public void Words_AreInTheCurrentLanguage()
        {
            var s = Build(Retired());
            Assert.AreEqual("YARALI", s.Words.Injured);
            Assert.AreEqual("KİT", s.Words.Kit);
            Loc.SetLanguage(Loc.English, new Dictionary<string, string> { { "YARALI", "INJURED" }, { "KİT", "KIT" } });
            var en = Build(Retired(), english: true);
            Assert.AreEqual("INJURED", en.Words.Injured);
            Assert.AreEqual("KIT", en.Words.Kit);
        }

        // ================================================================ Aşama 5 · R18 (PLAN W4, [B])

        static void Close(Simulation sim)
        {
            var printed = sim.PrintShift();
            Assert.IsTrue(printed.Ok, printed.Msg);
            var filed = sim.FileShift(sim.Board.ReceiptId);
            Assert.IsTrue(filed.Ok, filed.Msg);
        }

        static void Ok(ActResult r) => Assert.IsTrue(r.Ok, r.Msg);

        /// <summary>Zırh plakası emri, girdileri tam ayrılmış (V.001: metal 3 → 2 ayrı, kumaş 2 → 1 ayrı).</summary>
        static Simulation ArmorOrder(Simulation sim = null)
        {
            sim = sim ?? Retired();
            Ok(sim.QueueProduction("armor"));
            Ok(sim.ReserveProductionMaterial("metal", sim.B.boardArmorMetal));
            Ok(sim.ReserveProductionMaterial("kumas", sim.B.boardArmorCloth));
            return sim;
        }

        /// <summary>EMP kiti emri (iki vardiya), girdileri tam ayrılmış.</summary>
        static Simulation EmpOrder(Simulation sim = null)
        {
            sim = sim ?? Retired();
            sim.B.boardKitTurns = 2;   // test düzeni: oyunda kit tek vardiyadır
            Ok(sim.QueueProduction("kit_emp"));
            Ok(sim.ReserveProductionMaterial("metal", sim.B.boardKitMetal));
            Ok(sim.ReserveProductionMaterial("devre", sim.B.boardKitCircuits));
            return sim;
        }

        static void FillStore(Simulation sim)
        {
            while (sim.Board.Equipment.Count < sim.B.boardEquipmentCapacity) Assert.IsNotNull(sim.AddBoardEquipment("armor"));   // test düzeni
        }

        /// <summary>
        /// KOS aşama 2 (A1 bulgusu D1): kişiye bağlı teçhizat depo tavanına sayılmaz. Tahmin Core'un <c>BoardDepotCount</c>'unu okur: bağlı
        /// eşyayla toplam sayı tavana varsa da üretim durmaz; bağlı olmayan eşya tavanı doldurunca "eşya deposu dolu".
        /// </summary>
        [Test]
        public void Forecast_BoundGear_DoesNotFillTheStore()
        {
            var sim = Retired();
            Ok(sim.QueueProduction("armor"));
            Ok(sim.ReserveProductionMaterial("metal", 2));
            Ok(sim.ReserveProductionMaterial("kumas", 1));
            int capacity = sim.B.boardEquipmentCapacity;
            while (sim.BoardDepotCount < capacity - 1) Assert.IsNotNull(sim.AddBoardEquipment("armor"));   // test düzeni
            string owner = At(sim, 6).Id;
            Assert.IsNotNull(sim.AddBoardEquipment("armor", owner, true), "bağlı eşya tavana bakmadan eklenir");
            Assert.IsNotNull(sim.AddBoardEquipment("kit_tek", owner, true));
            Assert.GreaterOrEqual(sim.Board.Equipment.Count, capacity, "kurulum: toplam eşya tavanda ya da üstünde");
            Assert.AreEqual(capacity - 1, sim.BoardDepotCount, "depoda bir boş yer");
            var open = ProductionForecast.Of(sim);
            Assert.AreEqual(ProductionStop.None, open.Stop, "bağlı eşya depoyu doldurmaz");
            Assert.IsTrue(open.Works);
            Assert.IsNull(open.StopReason);
            Assert.IsNull(sim.BoardPlanCheck(), "Core da fişi engellemez");

            Assert.IsNotNull(sim.AddBoardEquipment("armor"));
            Assert.AreEqual(capacity, sim.BoardDepotCount);
            var full = ProductionForecast.Of(sim);
            Assert.AreEqual(ProductionStop.StoreFull, full.Stop);
            Assert.AreEqual("eşya deposu dolu", full.StopReason);
            Assert.IsFalse(full.Works);

            // Tahmin = Core: dolu depoda Core da fişi bastırmaz; yer açılınca emir kapanışta biter
            var order = sim.Board.Orders.First();
            Assert.IsNotNull(sim.BoardPlanCheck(), "Core: depo doluyken plan basılmaz");
            sim.Board.Equipment.Remove(sim.Board.Equipment.Last(e => !e.Bound && e.OwnerId == null));   // test düzeni
            Assert.AreEqual(ProductionStop.None, ProductionForecast.Of(sim).Stop);
            Assert.IsNull(sim.BoardPlanCheck());
            Close(sim);
            Assert.IsNull(sim.Board.Order(order.Id), "yer açılınca emir bitti (bağlı eşya hâlâ kişide)");
            Assert.AreEqual(2, sim.Board.Equipment.Count(e => e.Bound && e.OwnerId == owner));
        }

        /// <summary>
        /// Kit kilidi (KOS aşama 1): aç kapanış eksik bir rol kitinin üretimini durdurmaz; tahmin de öyle der ve kapanışla birebir tutar.
        /// Kilit kapalıyken ya da kit eksik değilken açlık durdurur. Durma nedeninin sırası Core'unki: depo, sonra açlık.
        /// </summary>
        [Test]
        public void Forecast_Starving_MissingKitOrderStillWorks()
        {
            Simulation KitOrder(bool missing)
            {
                var s = Retired();
                if (missing) s.Board.Equipment.RemoveAll(e => e.Kind == "kit_emp");   // test düzeni
                Assert.AreEqual(missing, s.BoardKitMissing("kit_emp"), "kurulum");
                Ok(s.QueueProduction("kit_emp"));
                foreach (var input in s.BoardRecipes.First(r => r.Id == "kit_emp").Inputs)
                {
                    s.AddBoardMaterial(input.Kind, input.Quantity);   // test düzeni
                    Ok(s.ReserveProductionMaterial(input.Kind, input.Quantity));
                }
                s.Shelter.Supplies = 0;   // test düzeni
                return s;
            }

            var sim = KitOrder(true);
            Assert.IsTrue(sim.B.boardStarvingKitProduction, "kurulum: kit kilidi açık");
            Assert.IsTrue(ProductionForecast.Starving(sim));
            int remaining = sim.Board.Orders.First().Remaining;
            string orderId = sim.Board.Orders.First().Id;
            var o = ProductionForecast.Of(sim);
            Assert.AreEqual(ProductionStop.None, o.Stop, "aç ama eksik kit: durmaz");
            Assert.IsNull(o.StopReason);
            Assert.IsTrue(o.Works);
            Assert.Greater(o.After, o.Done);

            // Sıra: dolu depo açlıktan önce
            var stored = new List<BoardEquipment>();
            while (sim.BoardDepotCount < sim.B.boardEquipmentCapacity) stored.Add(sim.AddBoardEquipment("armor"));   // test düzeni
            Assert.AreEqual(ProductionStop.StoreFull, ProductionForecast.Of(sim).Stop, "dolu depo eksik kiti de durdurur");
            foreach (var e in stored) sim.Board.Equipment.Remove(e);

            // Tesis K19: Core eksik rol kitini emirden önce yapar (açlıkta kilit açıkken); emir bu kapanış ilerlemez
            Assert.IsTrue(o.KitFirst, "tahmin: bu kapanış eksik kit");
            Assert.AreEqual("kit_emp", o.Output);
            Assert.AreEqual("kit_emp", o.WaitingRecipeId);
            Close(sim);
            Assert.IsTrue(sim.Shelter.Starving, "Core da açlık saydı");
            Assert.IsFalse(sim.BoardKitMissing("kit_emp"), "Core eksik kiti yaptı");
            Assert.AreEqual(remaining, sim.Board.Order(orderId).Remaining, "emir beklemede: ilerlemedi");

            // Kit eksik değil: açlık durdurur
            var owned = KitOrder(false);
            Assert.AreEqual(ProductionStop.Starvation, ProductionForecast.Of(owned).Stop);
            CloseAndCompareForecast(owned, "aç + eldeki kit");

            // Kilit kapalı: eksik kit de durur
            var off = KitOrder(true);
            off.B.boardStarvingKitProduction = false;
            Assert.AreEqual(ProductionStop.Starvation, ProductionForecast.Of(off).Stop);
            CloseAndCompareForecast(off, "aç + kilit kapalı");
        }

        // ---------------------------------------------------------------- E7 · defter sayfaları

        [Test]
        public void Recipes_FollowCore_TrEn()
        {
            var sim = Retired();
            var core = sim.BoardRecipes;
            // Tesis tek kip: dört temel tarifin ardından yedi kapalı tesis sayfası (FacilityGearBoardTests); bu test temel dördü okur
            var s = Build(sim);
            Assert.AreEqual(4 + FacilityGear.Kinds.Length, s.Recipes.Count);
            Assert.AreEqual("yardımcı yuvası", s.Recipes[4].SlotWord, "ilk tesis sayfası");
            s.Recipes.RemoveRange(4, s.Recipes.Count - 4);
            CollectionAssert.AreEqual(new[] { "armor", "kit_tek", "kit_emp", "kit_ana" }, s.Recipes.Select(r => r.Id));
            CollectionAssert.AreEqual(core.Take(4).Select(r => r.Id), s.Recipes.Select(r => r.Id), "Sayfa i = BoardRecipes[i].");
            CollectionAssert.AreEqual(Enumerable.Range(0, 4), s.Recipes.Select(r => r.Index));
            CollectionAssert.AreEqual(new[] { "ZIRH PLAKASI", "LEVYE", "EMP KİTİ", "KANCA" },
                s.Recipes.Select(r => r.Title), "Başlık TR büyük harfle (İ).");
            CollectionAssert.AreEqual(new[] { "TARİF 01", "TARİF 02", "TARİF 03", "TARİF 04" }, s.Recipes.Select(r => r.Number));
            CollectionAssert.AreEqual(new[] { "zırh yuvası", "kit yuvası", "kit yuvası", "kit yuvası" }, s.Recipes.Select(r => r.SlotWord));
            Assert.IsTrue(s.Recipes.All(r => r.OutLine == "1 ×"));
            CollectionAssert.AreEqual(new[] { "1 vardiya", "1 vardiya", "1 vardiya", "1 vardiya" }, s.Recipes.Select(r => r.TurnsLine));
            CollectionAssert.AreEqual(core.Select(r => r.Turns), s.Recipes.Select(r => r.Turns));
            CollectionAssert.AreEqual(new[] { "s. 1", "s. 2", "s. 3", "s. 4" }, s.Recipes.Select(r => r.PageLabel));
            // Altı açılım: dört temel tarif ve yedi kapalı tesis sayfası (11 sayfa)
            CollectionAssert.AreEqual(new[] { "AÇILIM 1/6", "AÇILIM 1/6", "AÇILIM 2/6", "AÇILIM 2/6" }, s.Recipes.Select(r => r.SpreadLabel));
            // El notu yalnız iki vardiyalık işte (deneyimli üretici tek kapanışta bitirir); temel tariflerin hepsi tek vardiya
            CollectionAssert.AreEqual(new[] { "", "", "", "" }, s.Recipes.Select(r => r.Note));
            var twoShift = Retired();
            twoShift.B.boardKitTurns = 2;   // test düzeni: iki vardiyalık kit
            var two = Build(twoShift).Recipes.Take(4).ToList();
            CollectionAssert.AreEqual(new[] { "1 vardiya", "2 vardiya", "2 vardiya", "2 vardiya" }, two.Select(r => r.TurnsLine));
            const string quick = "→ deneyimli üretici: tek kapanış";
            CollectionAssert.AreEqual(new[] { "", quick, quick, quick }, two.Select(r => r.Note));
            var armor = s.Recipes[0];
            Assert.AreEqual("Zırh plakası", armor.Name);
            CollectionAssert.AreEqual(new[] { "metal", "kumas" }, armor.Inputs.Select(i => i.Kind));
            CollectionAssert.AreEqual(new[] { "Metal", "Kumaş" }, armor.Inputs.Select(i => i.Name));
            CollectionAssert.AreEqual(new[] { 2, 1 }, armor.Inputs.Select(i => i.Quantity));
            CollectionAssert.AreEqual(new[] { "× 2", "× 1" }, armor.Inputs.Select(i => i.BookQty));
            CollectionAssert.AreEqual(new[] { "×2", "×1" }, armor.Inputs.Select(i => i.CardQty));
            for (int i = 0; i < 4; i++)
                CollectionAssert.AreEqual(core[i].Inputs.Select(m => m.Kind + m.Quantity), s.Recipes[i].Inputs.Select(m => m.Kind + m.Quantity), core[i].Id);

            // Sabit sözcükler ve kapalı defterin üzerine gelme satırları
            Assert.AreEqual("KYGA · TARİF DEFTERİ", s.Book.Header);
            Assert.AreEqual("ÇIKTI", s.Book.Output);
            Assert.AreEqual("GİRDİ", s.Book.Input);
            Assert.AreEqual("SÜRE", s.Book.Time);
            Assert.AreEqual("sonraki ►", s.Book.Next);
            Assert.AreEqual("◄ önceki", s.Book.Prev);
            Assert.AreEqual("İŞ EMRİ", s.Book.Tab);
            Assert.AreEqual("TARİF DEFTERİ", s.BookTitle);
            Assert.AreEqual(Loc.F("{0} tarif · {1} kapalı", 4, FacilityGear.Kinds.Length), s.BookLine);

            // Denge değişince sayfa değişir (PROMPT §7: kartlar veriden çizilir)
            var heavy = Simulation.NewGame(79, new Balance
            { shelterEventsEnabled = false,
                planningBoardEnabled = true, liberationAlarmPerShift = 0, admissionKnockMin = 100, admissionKnockMax = 100,
                boardArmorMetal = 3, boardKitTurns = 3, boardCraftExtraProgress = 1,
            });
            var h = Build(heavy);
            Assert.AreEqual("× 3", h.Recipes[0].Inputs[0].BookQty);
            Assert.AreEqual("3 vardiya", h.Recipes[1].TurnsLine);
            Assert.AreEqual("", h.Recipes[1].Note, "Üç vardiyalık işi deneyimli üretici de tek kapanışta bitiremez: not çizilmez.");

            // EN
            Loc.SetLanguage(Loc.English, new Dictionary<string, string>
            {
                { "Zırh plakası", "Armour plate" }, { "Levye", "Crowbar" }, { "Kumaş", "Cloth" },
                { "TARİF {0:00}", "RECIPE {0:00}" }, { "KYGA · TARİF DEFTERİ", "KYGA · RECIPE BOOK" }, { "ÇIKTI", "OUTPUT" }, { "GİRDİ", "INPUT" },
                { "SÜRE", "DURATION" }, { "1 vardiya", "1 shift" }, { "{0} vardiya", "{0} shifts" }, { "zırh yuvası", "armour slot" },
                { "kit yuvası", "kit slot" }, { "s. {0}", "p. {0}" }, { "AÇILIM {0}/{1}", "SPREAD {0}/{1}" }, { "sonraki ►", "next ►" },
                { "◄ önceki", "◄ previous" }, { "İŞ EMRİ", "WORK ORDER" }, { "TARİF DEFTERİ", "RECIPE BOOK" }, { "{0} tarif", "{0} recipes" }, { "{0} tarif · {1} kapalı", "{0} recipes · {1} locked" },
                { "→ deneyimli üretici: tek kapanış", "→ experienced maker: one closing" },
            });
            var en = Build(sim, english: true);
            Assert.AreEqual("ARMOUR PLATE", en.Recipes[0].Title);
            Assert.AreEqual("Armour plate", en.Recipes[0].Name);
            Assert.AreEqual("CROWBAR", en.Recipes[1].Title);
            Assert.AreEqual("RECIPE 01", en.Recipes[0].Number);
            Assert.AreEqual("armour slot", en.Recipes[0].SlotWord);
            Assert.AreEqual("1 shift", en.Recipes[0].TurnsLine);
            var enTwo = Build(twoShift, english: true);
            Assert.AreEqual("2 shifts", enTwo.Recipes[1].TurnsLine);
            Assert.AreEqual("→ experienced maker: one closing", enTwo.Recipes[1].Note);
            Assert.AreEqual("Cloth", en.Recipes[0].Inputs[1].Name);
            Assert.AreEqual("p. 3", en.Recipes[2].PageLabel);
            Assert.AreEqual("SPREAD 2/6", en.Recipes[2].SpreadLabel);
            Assert.AreEqual("KYGA · RECIPE BOOK", en.Book.Header);
            Assert.AreEqual("next ►", en.Book.Next);
            Assert.AreEqual("RECIPE BOOK", en.BookTitle);
            Assert.AreEqual("4 recipes · " + FacilityGear.Kinds.Length + " locked", en.BookLine);
        }

        // ---------------------------------------------------------------- E14 · iş emri formu

        [Test]
        public void Order_B_States()
        {
            var sim = Retired();
            string maker = At(sim, 3).Name;
            Assert.AreEqual("craft", At(sim, 3).Job);

            // boş
            var empty = Build(sim).Order;
            Assert.AreEqual(OrderState.Empty, empty.State);
            Assert.IsNull(empty.Card);
            Assert.IsNull(empty.OrderId);
            Assert.AreEqual("", empty.Status);
            Assert.AreEqual("", empty.Stamp);
            Assert.AreEqual("tarifi defterden, hammaddeyi depodan sürükle", empty.DropHint, "Rev6 A3 · K4: düzenlenebilir boş formda el yazısı ipucu.");
            Assert.IsFalse(empty.CardDraggable);
            Assert.IsTrue(Build(sim).RecipesDraggable, "Plan açık: tarif defterden sürüklenebilir.");

            // tarif (ayrılan 0)
            Ok(sim.QueueProduction("armor"));
            string orderId = sim.Board.Orders.Single().Id;
            var recipe = Build(sim).Order;
            Assert.AreEqual(OrderState.Recipe, recipe.State);
            Assert.AreEqual(orderId, recipe.OrderId);
            Assert.AreEqual("armor", recipe.RecipeId);
            Assert.AreEqual("eksik: 2 metal + 1 kumaş", recipe.Status);
            Assert.AreEqual("", recipe.Stamp);
            const string dropHint = "tarifi defterden, hammaddeyi depodan sürükle";   // Rev6 A3 · K4
            Assert.AreEqual(dropHint, recipe.DropHint, "Tarifi konmuş taslak hammadde bekler.");
            Assert.AreEqual("", Build(sim, storyHold: true).Order.DropHint, "Düzenlenemeyen planda ipucu yok.");
            Assert.IsNotNull(recipe.Card);
            Assert.AreEqual(orderId, recipe.Card.Id, "Formdaki kartın kimliği iş emri.");
            Assert.AreEqual("armor", recipe.Card.RecipeId);
            Assert.AreEqual("Zırh plakası", recipe.Card.Name);
            Assert.AreEqual("armor", recipe.Card.IconKey);
            Assert.AreEqual("1 vardiya", recipe.Card.TurnsLine);
            Assert.AreEqual("→ 1 ürün", recipe.Card.OutLine);
            Assert.AreEqual("GİRDİ", recipe.Card.NeedsLabel);
            CollectionAssert.AreEqual(new[] { "×2", "×1" }, recipe.Card.Inputs.Select(i => i.CardQty));
            Assert.AreEqual(-1, recipe.Card.Done, "Tek vardiyalık tarifte ilerleme kutusu yok (D7).");
            Assert.IsTrue(recipe.CardDraggable);
            Assert.IsFalse(recipe.Started);
            Assert.AreEqual(1, recipe.Turns);
            Assert.AreEqual(0, recipe.Done);

            // eksik: yalnız metal ayrıldı; Core'un plan denetimi aynı eksiği söyler (şalter kilidi, Aşama 4 D1-A)
            Ok(sim.ReserveProductionMaterial("metal", 2));
            var missing = Build(sim).Order;
            Assert.AreEqual(OrderState.Missing, missing.State);
            Assert.AreEqual("eksik: 1 kumaş", missing.Status);
            Assert.AreEqual(dropHint, missing.DropHint, "Eksik taslak hammadde bekler.");
            Assert.AreEqual("Zırh plakası: Kumaş adedi 1 olmalı.", sim.BoardPlanCheck());
            // Eksik emirde DURDU yok (girdiler hazır değil): üretici yokken de
            Ok(sim.AssignResident(At(sim, 3).Id, "rest"));
            Assert.AreEqual(OrderState.Missing, Build(sim).Order.State);
            Assert.AreEqual("", Build(sim).Order.Stamp);
            Ok(sim.AssignResident(At(sim, 3).Id, "craft"));

            // tam
            Ok(sim.ReserveProductionMaterial("kumas", 1));
            var full = Build(sim).Order;
            Assert.AreEqual(OrderState.Full, full.State);
            Assert.AreEqual("zırh plakası · girdiler ayrıldı · üretici: " + maker, full.Status);
            Assert.AreEqual("", full.DropHint, "Tam emirde ayıracak girdi kalmadı.");
            Assert.AreEqual("HAZIR", full.Stamp, "Ek5-F6: hazır emrin damgası");
            Assert.AreEqual("", full.StopReason);
            Assert.IsNull(sim.BoardPlanCheck());

            // tek emir kuralı (SPB:262)
            var second = sim.QueueProduction("kit_emp");
            Assert.IsFalse(second.Ok);
            Assert.AreEqual("Önce mevcut üretim emrini tamamla veya iptal et.", second.Msg);
            Assert.AreEqual(OrderState.Full, Build(sim).Order.State);

            // durdu: üç neden (Core'un AdvanceBoardProduction koşulları), damga + neden sözcüğü
            Ok(sim.AssignResident(At(sim, 3).Id, "rest"));
            var noMaker = Build(sim).Order;
            Assert.AreEqual(OrderState.Stopped, noMaker.State);
            Assert.AreEqual("DURDU", noMaker.Stamp);
            Assert.AreEqual("üretici yok", noMaker.StopReason);
            Assert.AreEqual("zırh plakası · üretici yok", noMaker.Status);
            Assert.IsNotNull(noMaker.Card, "Durmuş emrin kartı TARİF kutusunda kalır.");
            Ok(sim.AssignResident(At(sim, 3).Id, "craft"));

            double supplies = sim.Shelter.Supplies;
            sim.Shelter.Supplies = 0;   // test düzeni: kapanış erzağı 0'a iner
            var hungry = Build(sim).Order;
            Assert.AreEqual(OrderState.Stopped, hungry.State);
            Assert.AreEqual("açlık", hungry.StopReason);
            Assert.AreEqual("DURDU", hungry.Stamp);
            sim.Shelter.Supplies = supplies;
            Assert.AreEqual(OrderState.Full, Build(sim).Order.State);

            // EN: damga ve satırlar
            Loc.SetLanguage(Loc.English, new Dictionary<string, string>
            {
                { "Zırh plakası", "Armour plate" }, { "Kumaş", "Cloth" }, { "DURDU", "STOPPED" }, { "üretici yok", "no maker" },
                { "{0} · girdiler ayrıldı · üretici: {1}", "{0} · inputs held · maker: {1}" }, { "HAZIR", "READY" },
                { "eksik: {0}", "missing: {0}" },
            });
            var enFull = Build(sim, english: true).Order;
            Assert.AreEqual("armour plate · inputs held · maker: " + maker, enFull.Status);
            Assert.AreEqual("READY", enFull.Stamp);
            Ok(sim.AssignResident(At(sim, 3).Id, "rest"));
            var enStop = Build(sim, english: true).Order;
            Assert.AreEqual("STOPPED", enStop.Stamp);
            Assert.AreEqual("no maker", enStop.StopReason);
            Assert.AreEqual("armour plate · no maker", enStop.Status);
            Ok(sim.CancelProduction(orderId));
            Ok(sim.QueueProduction("armor"));
            Assert.AreEqual("missing: 2 metal + 1 cloth", Build(sim, english: true).Order.Status);
            Loc.SetLanguage(Loc.Turkish);

            // tamamlandı: kapanışta emir silinir, form boşalır
            Ok(sim.AssignResident(At(sim, 3).Id, "craft"));
            Ok(sim.ReserveProductionMaterial("metal", 2));
            Ok(sim.ReserveProductionMaterial("kumas", 1));
            Close(sim);
            var done = Build(sim).Order;
            Assert.AreEqual(OrderState.Empty, done.State);
            Assert.IsNull(done.Card);
            CollectionAssert.AreEqual(new[] { "armor" }, sim.Board.LastCompleted);

            // basılı fiş: kart ve tarifler yine tutulur
            var printed = ArmorOrder();
            Ok(printed.PrintShift());
            var open = Build(printed);
            Assert.IsTrue(open.RecipesDraggable);
            Assert.IsTrue(open.Order.CardDraggable);
            Assert.AreEqual(OrderState.Full, open.Order.State);
        }

        [Test]
        public void Order_B_StartedTwoShiftOrder_ProgressBoxesAndPaidInputs()
        {
            var sim = EmpOrder();
            string maker = At(sim, 3).Name;
            var before = Build(sim).Order;
            Assert.AreEqual(OrderState.Full, before.State);
            Assert.AreEqual(2, before.Turns);
            Assert.AreEqual(0, before.Done);
            Assert.AreEqual(0, before.Card.Done, "İki vardiyalık tarifte iki boş kutu (D7).");
            Assert.AreEqual(2, before.Card.Turns);
            Assert.AreEqual("2 vardiya", before.Card.TurnsLine);
            Assert.AreEqual("EMP kiti · girdiler ayrıldı · üretici: " + maker, before.Status, "Kısaltmayla başlayan ad küçültülmez.");
            Assert.AreEqual(1, Build(sim).Materials[0].Held);

            Close(sim);
            var order = sim.Board.Orders.Single();
            Assert.IsTrue(order.Started);
            Assert.AreEqual(1, order.Remaining, "Craft kademe 1 (2 → 3 puan): iki vardiyalık iş iki kapanış sürer.");
            var s = Build(sim);
            var started = s.Order;
            Assert.AreEqual(OrderState.Started, started.State);
            Assert.AreEqual("", started.DropHint, "Başlamış emir taslak değil.");
            Assert.IsTrue(started.Started);
            Assert.AreEqual(1, started.Done, "Done = Turns − Remaining.");
            Assert.AreEqual(1, started.Card.Done, "İlk kutu dolu.");
            Assert.AreEqual("EMP kiti · girdiler ödendi · 1/2 · üretici: " + maker, started.Status);
            CollectionAssert.IsEmpty(s.Chips, "Başlamış emirde girdi ödendi: fiş çizilmez (D7).");
            Assert.AreEqual(0, s.Materials[0].Held, "Ödenen girdi artık ayrı sayılmaz.");
            Assert.AreEqual(0, s.Materials[1].Held);

            // başlamış ama durmuş: damga
            Ok(sim.AssignResident(At(sim, 3).Id, "rest"));
            var stopped = Build(sim).Order;
            Assert.AreEqual(OrderState.Stopped, stopped.State);
            Assert.AreEqual("DURDU", stopped.Stamp);
            Assert.AreEqual(1, stopped.Card.Done);
            Ok(sim.AssignResident(At(sim, 3).Id, "craft"));

            Close(sim);
            Assert.AreEqual(OrderState.Empty, Build(sim).Order.State);
            CollectionAssert.AreEqual(new[] { "kit_emp" }, sim.Board.LastCompleted);
        }

        [Test]
        public void Order_B_DepotFull_LocksAndStops()
        {
            var sim = ArmorOrder();
            FillStore(sim);
            Assert.AreEqual(sim.B.boardEquipmentCapacity, sim.Board.Equipment.Count);
            var order = Build(sim).Order;
            Assert.AreEqual(OrderState.Stopped, order.State);
            Assert.AreEqual("DURDU", order.Stamp);
            Assert.AreEqual("eşya deposu dolu", order.StopReason);
            Assert.AreEqual("zırh plakası · eşya deposu dolu", order.Status);
            Assert.AreEqual("Teçhizat deposu dolu. Üretimden önce yer aç.", sim.BoardPlanCheck(), "Emir varken depo dolu: şalter kilitli (SPB:322–323).");
            Assert.IsFalse(sim.PrintShift().Ok);

            // hurda yer açar: emir yeniden tam
            Ok(sim.ScrapEquipment(sim.Board.Equipment.Last(e => string.IsNullOrEmpty(e.OwnerId)).Id));
            Assert.AreEqual(OrderState.Full, Build(sim).Order.State);
            Assert.IsNull(sim.BoardPlanCheck());

            // emir yokken depo dolu: kilit yok, form boş
            var idle = Retired();
            FillStore(idle);
            Assert.AreEqual(OrderState.Empty, Build(idle).Order.State);
            Assert.IsNull(idle.BoardPlanCheck());
        }

        // ---------------------------------------------------------------- E13 · tahmin = kapanış

        /// <summary>Formu ve tahmini kurar, vardiyayı kapatır, gerçek kapanışla karşılaştırır.</summary>
        static ProductionOutlook CloseAndCompareForecast(Simulation sim, string label)
        {
            var o = ProductionForecast.Of(sim);
            var form = Build(sim).Order;
            var order = sim.Board.Orders.FirstOrDefault();
            string orderId = order?.Id;
            int remaining = order?.Remaining ?? 0;
            bool wasStarted = order?.Started ?? false;
            var stock = BoardLayout.MaterialKinds.ToDictionary(k => k, k => sim.Board.Material(k)?.Quantity ?? 0);
            var recipe = o.IsNone ? null : sim.BoardRecipes.First(r => r.Id == o.RecipeId);
            bool readyForm = form.State == OrderState.Full || form.State == OrderState.Started || form.State == OrderState.Stopped;
            Assert.AreEqual(order != null && readyForm && o.Stop != ProductionStop.None, form.State == OrderState.Stopped, label + ": DURDU = hazır emir + durma nedeni");
            Close(sim);
            var completed = sim.Board.LastCompleted;
            if (o.Completes)
            {
                CollectionAssert.AreEqual(new[] { o.Output }, completed, label + ": ürün çıktı");
                if (orderId != null) Assert.IsNull(sim.Board.Order(orderId), label + ": biten emir kalkar");
            }
            else if (o.Works)
            {
                CollectionAssert.IsEmpty(completed, label + ": sürüyor");
                var now = sim.Board.Order(orderId);
                Assert.IsTrue(now.Started, label);
                Assert.AreEqual(o.After, o.Turns - now.Remaining, label + ": ilerleme");
            }
            else
            {
                CollectionAssert.IsEmpty(completed, label + ": çıktı yok");
                if (orderId != null)
                {
                    Assert.AreEqual(remaining, sim.Board.Order(orderId).Remaining, label + ": emir ilerlemedi");
                    Assert.AreEqual(wasStarted, sim.Board.Order(orderId).Started, label + ": ödeme yok");
                }
            }
            // Girdiler yalnız çalışan ve başlamamış işte (ya da otomatik yolda) bir kez düşer
            bool pays = o.Works && !wasStarted;
            foreach (string kind in BoardLayout.MaterialKinds)
            {
                int spent = pays ? recipe.Inputs.Where(i => i.Kind == kind).Sum(i => i.Quantity) : 0;
                Assert.AreEqual(stock[kind] - spent, sim.Board.Material(kind)?.Quantity ?? 0, label + ": " + kind + " stoğu");
            }
            return o;
        }

        [Test]
        public void Order_PredictionMatchesClose()
        {
            // tam zırh emri: kapanışta biter
            var sim = ArmorOrder();
            var armor = CloseAndCompareForecast(sim, "zırh");
            Assert.IsTrue(armor.Works && armor.Completes && armor.FromOrder);
            Assert.AreEqual("armor", armor.Output);

            // EMP kiti: 0/2 → 1/2 → 2/2
            EmpOrder(sim);
            var first = CloseAndCompareForecast(sim, "EMP 1/2");
            Assert.IsTrue(first.Works);
            Assert.IsFalse(first.Completes);
            Assert.AreEqual(1, first.After);
            var second = CloseAndCompareForecast(sim, "EMP 2/2");
            Assert.IsTrue(second.Completes);
            Assert.IsTrue(second.Started);

            // üretici yok: ödeme yok, ilerleme yok
            var idle = ArmorOrder();
            Ok(idle.AssignResident(At(idle, 3).Id, "rest"));
            var noMaker = CloseAndCompareForecast(idle, "üreticisiz");
            Assert.AreEqual(ProductionStop.NoMaker, noMaker.Stop);
            Assert.IsFalse(noMaker.Works);

            // açlık: kapanış erzağı 0 (Core: before + food < 0)
            var hungry = ArmorOrder();
            hungry.Shelter.Supplies = 0;   // test düzeni
            var starving = CloseAndCompareForecast(hungry, "açlık");
            Assert.AreEqual(ProductionStop.Starvation, starving.Stop);
            Assert.IsTrue(hungry.Shelter.Starving, "Core da açlık saydı.");

            // başlamış EMP, ikinci kapanışta üretici yok: ilerlemez, girdiler geri gelmez
            var paused = EmpOrder();
            CloseAndCompareForecast(paused, "EMP başladı");
            Ok(paused.AssignResident(At(paused, 3).Id, "rest"));
            var pausedOutlook = CloseAndCompareForecast(paused, "başlamış · üreticisiz");
            Assert.IsTrue(pausedOutlook.Started);
            Assert.IsFalse(pausedOutlook.Works);

            // deneyimli üretici (kademe 2): EMP tek kapanışta biter
            var fast = Retired();
            At(fast, 3).Experience.Single(e => e.Subject == "craft").Points = fast.B.boardExperiencedAt;   // test düzeni
            EmpOrder(fast);
            var quick = CloseAndCompareForecast(fast, "deneyimli");
            Assert.IsTrue(quick.Completes);
            Assert.AreEqual(2, quick.After);

            // eski konmuş fişler, emir yok: otomatik yol tek kapanışta
            var legacy = Retired();
            Ok(legacy.StageProductionMaterial("metal", 2));
            Ok(legacy.StageProductionMaterial("kumas", 1));
            var auto = CloseAndCompareForecast(legacy, "otomatik");
            Assert.IsFalse(auto.FromOrder);
            Assert.IsTrue(auto.Completes);
        }

        [Test]
        public void Forecast_SameAsSlipFacts()
        {
            void Same(Simulation sim, string label)
            {
                var o = ProductionForecast.Of(sim);
                var p = HandoverSlipFactsBuilder.Build(sim).production;
                if (o.IsNone)
                {
                    Assert.AreEqual(SlipProductionKind.None, p.kind, label);
                    return;
                }
                Assert.AreEqual(o.Works ? SlipProductionKind.Progress : SlipProductionKind.NoOutput, p.kind, label + ": tür");
                Assert.AreEqual(o.Output, p.itemType, label + ": eşya");
                Assert.AreEqual(o.Turns, p.turns, label + ": süre");
                Assert.AreEqual(o.Done, p.done, label + ": biten");
                Assert.AreEqual(o.After, p.after, label + ": sonra");
                Assert.AreEqual(o.Maker, p.maker, label + ": üretici");
            }

            var sim = Retired();
            Same(sim, "V.001 boş");
            Assert.IsTrue(ProductionForecast.Of(sim).IsNone);
            Assert.IsTrue(ProductionForecast.Of(null).IsNone);

            Ok(sim.QueueProduction("armor"));
            Same(sim, "tarif");
            var draft = ProductionForecast.Of(sim);
            Assert.IsFalse(draft.Ready);
            Assert.IsFalse(draft.Works, "Girdisiz emir üretmez.");
            Assert.AreEqual(ProductionStop.None, draft.Stop);
            Assert.IsNull(draft.StopReason);
            Ok(sim.ReserveProductionMaterial("metal", 2));
            Same(sim, "eksik");
            Ok(sim.ReserveProductionMaterial("kumas", 1));
            Same(sim, "tam");
            var full = ProductionForecast.Of(sim);
            Assert.IsTrue(full.Ready && full.Works && full.Completes && full.FromOrder && !full.Started);
            Assert.AreEqual(At(sim, 3).Name, full.Maker);
            Assert.AreEqual(1, full.Turns);
            Assert.AreEqual(0, full.Done);
            Assert.AreEqual(1, full.After);

            Ok(sim.AssignResident(At(sim, 3).Id, "rest"));
            Same(sim, "üreticisiz");
            var none = ProductionForecast.Of(sim);
            Assert.AreEqual(ProductionStop.NoMaker, none.Stop);
            Assert.AreEqual("üretici yok", none.StopReason);
            Assert.IsNull(none.Maker);
            Ok(sim.AssignResident(At(sim, 3).Id, "craft"));

            double supplies = sim.Shelter.Supplies;
            sim.Shelter.Supplies = 0;   // test düzeni
            Same(sim, "açlık");
            Assert.AreEqual(ProductionStop.Starvation, ProductionForecast.Of(sim).Stop);
            Assert.AreEqual("açlık", ProductionForecast.Of(sim).StopReason);
            sim.Shelter.Supplies = supplies;
            Assert.AreEqual(ProductionStop.None, ProductionForecast.Of(sim).Stop);
            FillStore(sim);
            Same(sim, "depo dolu");
            Assert.AreEqual(ProductionStop.StoreFull, ProductionForecast.Of(sim).Stop);
            Assert.AreEqual("eşya deposu dolu", ProductionForecast.Of(sim).StopReason);

            var emp = EmpOrder();
            Close(emp);
            Same(emp, "EMP başladı");
            var started = ProductionForecast.Of(emp);
            Assert.IsTrue(started.Started && started.Ready);
            Assert.AreEqual(1, started.Done);
            Assert.AreEqual(2, started.After);

            var legacy = Retired();
            Ok(legacy.StageProductionMaterial("metal", 1));
            Ok(legacy.StageProductionMaterial("devre", 1));
            Same(legacy, "otomatik");
            var auto = ProductionForecast.Of(legacy);
            Assert.IsFalse(auto.FromOrder);
            Assert.AreEqual("kit_tek", auto.RecipeId, "Otomatik yol: liste sırası (kitler eksik değil).");
            Assert.AreEqual(1, auto.Turns);
            Ok(legacy.AssignResident(At(legacy, 3).Id, "rest"));
            Same(legacy, "otomatik · üreticisiz");
        }

        // ---------------------------------------------------------------- fişler (B: ayrılan girdiler)

        [Test]
        public void Chips_FromReserves_CapEight()
        {
            // B: başlamamış emrin ayrılanı, tür başına bir fiş her birime
            var sim = ArmorOrder();
            var s = Build(sim);
            CollectionAssert.AreEqual(new[] { "chip:metal:0", "chip:metal:1", "chip:kumas:0" }, s.Chips.Select(c => c.Id));
            Assert.AreEqual("KUMAŞ", s.Chips[2].Name);
            Assert.AreEqual(2, s.Materials[0].Held);
            Assert.AreEqual(1, s.Materials[2].Held);
            Ok(sim.ReserveProductionMaterial("metal", 1));
            CollectionAssert.AreEqual(new[] { "chip:metal:0", "chip:kumas:0" }, Build(sim).Chips.Select(c => c.Id));

            // eski (A dönemi) konmuş fişler + ayrılan: tavan 8, türler sırayla paylaşır (§1.8, D2 öncesi)
            var mixed = Retired();
            mixed.AddBoardMaterial("metal", 10);   // test düzeni: 13 metal
            Ok(mixed.StageProductionMaterial("metal", 6));
            Ok(mixed.StageProductionMaterial("devre", 2));
            ArmorOrder(mixed);
            Assert.AreEqual(8, BoardDropRules.ChipCount(mixed.Board, "metal"));
            var capped = Build(mixed);
            CollectionAssert.AreEqual(new[]
            {
                "chip:metal:0", "chip:metal:1", "chip:metal:2", "chip:metal:3", "chip:metal:4", "chip:devre:0", "chip:devre:1", "chip:kumas:0",
            }, capped.Chips.Select(c => c.Id));
            Assert.AreEqual(8, capped.Materials[0].Held, "Tam sayı stok kartında.");
        }

        // ---------------------------------------------------------------- E20 · yeni ürün

        [Test]
        public void NewItem_FromLastCompleted_NewestStored()
        {
            var sim = Retired();
            Assert.IsNull(Build(sim).NewItem, "V.001: son kapanış yok.");
            ArmorOrder(sim);
            Close(sim);
            var s = Build(sim);
            Assert.IsNotNull(s.NewItem);
            Assert.AreEqual("esya-" + (sim.Board.NextEquipmentId - 1), s.NewItem.ItemId);
            Assert.AreEqual("armor", s.NewItem.Kind);
            Assert.AreEqual(System.Array.IndexOf(BoardLayout.KitKinds, "armor"), s.NewItem.Stack);
            Assert.AreEqual(3, s.NewItem.Stack);
            Assert.AreEqual(sim.S.Day, s.NewItem.Day);
            Assert.IsNull(sim.Board.EquipmentItem(s.NewItem.ItemId).OwnerId);
            Assert.AreEqual(1, s.Kits[3].Count, "Yığın sayısı değişmez kuralla.");

            // bir sonraki kapanışta ürün yok: YENİ yok
            Close(sim);
            CollectionAssert.IsEmpty(sim.Board.LastCompleted);
            Assert.IsNull(Build(sim).NewItem);

            // uç durum: ürün çıktı ama depoda yok (B §5): yeni ürün yok
            sim.Board.LastCompleted.Add("kit_emp");   // test düzeni
            sim.Board.Equipment.RemoveAll(e => e.Kind == "kit_emp" && e.OwnerId == null);
            Assert.IsNull(Build(sim).NewItem);
            Assert.IsNull(PlanningBoardSnapshotBuilder.NewestStoredProduct(sim.Board));
        }

        [Test]
        public void NewItem_NumericSuffix_FixedForTheDay()
        {
            var sim = Retired();
            // test düzeni: esya-6, 7, 8, 9 depoda (kayıt 24'te başlangıç bakım kiti yok; ürünün soneki iki basamaklı kalsın diye dört eşya)
            string lastStored = null;
            for (int i = 0; i < 4; i++) lastStored = sim.AddBoardEquipment("armor").Id;
            Assert.AreEqual("esya-9", lastStored, "kurgu: depodaki son eşya esya-9");
            ArmorOrder(sim);
            Close(sim);
            Assert.AreEqual("esya-10", PlanningBoardSnapshotBuilder.NewestStoredProduct(sim.Board), "Sayısal sonek: esya-10 > esya-9.");
            Assert.Greater(string.CompareOrdinal("esya-9", "esya-10"), 0, "Dizgi sırası yanlış olurdu.");
            Assert.AreEqual(10, PlanningBoardSnapshotBuilder.EquipmentNumber("esya-10"));
            Assert.AreEqual(-1, PlanningBoardSnapshotBuilder.EquipmentNumber("esya-x"));

            var ui = new BoardUiState();
            Assert.IsTrue(PlanningBoardSnapshotBuilder.SyncUi(sim, ui), "Yeni günün ürünü sabitlenir.");
            Assert.AreEqual(sim.S.Day, ui.NewItem.Day);
            Assert.AreEqual("esya-10", ui.NewItem.Id);
            Assert.IsFalse(ui.NewItem.Slid);
            Assert.IsFalse(ui.NewItem.Touched);
            Assert.IsFalse(PlanningBoardSnapshotBuilder.SyncUi(sim, ui), "Aynı gün ikinci eşitleme bir şey değiştirmez.");

            // aynı gün depoya giren aynı türden eşya etiketi çalmaz
            string later = sim.AddBoardEquipment("armor").Id;   // test düzeni: esya-11
            Assert.AreEqual("esya-10", Build(sim, ui).NewItem.ItemId);
            Assert.AreEqual(later, Build(sim, new BoardUiState()).NewItem.ItemId, "Sabitlenmemiş durum aynı kuralı yeniden uygular.");
            Assert.IsFalse(PlanningBoardSnapshotBuilder.SyncUi(sim, ui));
            Assert.AreEqual("esya-10", ui.NewItem.Id);

            // kayış oynadı: etiket kalır; dokunuldu: etiket düşer
            ui.NewItem.Slid = true;
            Assert.AreEqual("esya-10", Build(sim, ui).NewItem.ItemId);
            ui.NewItem.Touched = true;
            Assert.IsNull(Build(sim, ui).NewItem);
            ui.NewItem.Touched = false;

            // eşya depodan çıktı (kişiye verildi): yeni ürün yok
            Ok(sim.EquipResident("esya-10", At(sim, 5).Id));
            Assert.IsNull(Build(sim, ui).NewItem);

            // ertesi gün ürün yok: durum düşer
            Close(sim);
            Assert.IsTrue(PlanningBoardSnapshotBuilder.SyncUi(sim, ui));
            Assert.IsNull(ui.NewItem);
            Assert.IsFalse(PlanningBoardSnapshotBuilder.SyncUi(sim, ui));
        }

        // ---------------------------------------------------------------- E19 · sunum durumunun eşitlenmesi

        [Test]
        public void Chips_LeftoverAfterClose_KeepPoses()
        {
            // eski konmuş fişler: metal 2 + kumaş 1 + devre 1 → otomatik zırh; devre artar ve yerinde kalır
            var sim = Retired();
            Ok(sim.StageProductionMaterial("metal", 2));
            Ok(sim.StageProductionMaterial("kumas", 1));
            Ok(sim.StageProductionMaterial("devre", 1));
            var ui = new BoardUiState();
            ui.SetChipPose(BoardUiState.ChipId("metal", 0), new Vector3(612, 318, -4));
            ui.SetChipPose(BoardUiState.ChipId("metal", 1), new Vector3(640, 322, 3));
            ui.SetChipPose(BoardUiState.ChipId("kumas", 0), new Vector3(668, 330, 7));
            ui.SetChipPose(BoardUiState.ChipId("devre", 0), new Vector3(742.5f, 326.25f, -9));
            Assert.IsFalse(PlanningBoardSnapshotBuilder.SyncUi(sim, ui), "Çizilen her fişin yeri kalır.");
            Assert.AreEqual(4, ui.ChipPoses.Count);
            Close(sim);
            CollectionAssert.AreEqual(new[] { "armor" }, sim.Board.LastCompleted);
            Assert.IsTrue(PlanningBoardSnapshotBuilder.SyncUi(sim, ui));
            Assert.AreEqual(new Vector3(742.5f, 326.25f, -9), ui.ChipPose("chip:devre:0"), "Artan fiş yerinde kalır.");
            Assert.IsNull(ui.ChipPose("chip:metal:0"));
            Assert.IsNull(ui.ChipPose("chip:metal:1"));
            Assert.IsNull(ui.ChipPose("chip:kumas:0"));
            CollectionAssert.AreEqual(new[] { "chip:devre:0" }, Build(sim, ui).Chips.Select(c => c.Id));

            // [B] emir: fişlerin yerleri emir bitince silinir
            var order = ArmorOrder();
            var ou = new BoardUiState();
            ou.SetChipPose(BoardUiState.ChipId("metal", 0), new Vector3(612, 318, 2));
            ou.SetChipPose(BoardUiState.ChipId("kumas", 0), new Vector3(668, 330, -3));
            ou.SetChipPose(BoardUiState.ChipId("devre", 7), new Vector3(1, 2, 3));   // artık olmayan fiş
            Assert.IsTrue(PlanningBoardSnapshotBuilder.SyncUi(order, ou));
            Assert.IsNull(ou.ChipPose("chip:devre:7"));
            Assert.AreEqual(2, ou.ChipPoses.Count, "Ayrılan girdilerin fiş yerleri kalır.");
            Close(order);
            Assert.IsTrue(PlanningBoardSnapshotBuilder.SyncUi(order, ou));
            Assert.IsEmpty(ou.ChipPoses, "Harcanan girdilerin fiş yerleri silinir.");
            Assert.IsNotNull(ou.NewItem, "Kapanışın ürünü sabitlendi.");
        }

        // ---------------------------------------------------------------- saflık (genişletilmiş)

        [Test]
        public void Builder_IsPure()
        {
            var sim = EmpOrder();
            Close(sim);   // başlamış EMP emri, yeni gün
            Ok(sim.StageProductionMaterial("kumas", 1));
            var ui = new BoardUiState { SelectedId = At(sim, 0).Id, TrainingTopic = "cook", BookSpread = 2 };
            ui.SetChipPose(BoardUiState.ChipId("kumas", 0), new Vector3(668, 330, 4));
            ui.SetChipPose(BoardUiState.ChipId("metal", 5), new Vector3(612, 318, 0));   // çizilmeyen fiş: kurucu silmez
            ui.NewItem = new NewItemState { Day = sim.S.Day, Id = "esya-404", Slid = true };
            string before = Fingerprint(sim);
            uint rng = sim.S.Rng.State;
            int commands = sim.Record.commands.Count;
            string uiBefore = UiDump(ui);

            var first = Build(sim, ui);
            Build(sim, ui, inputBlocked: true, storyHold: true);
            Build(sim, new BoardUiState());
            ProductionForecast.Of(sim);
            PlanningBoardSnapshotBuilder.NewItemOf(sim, ui);
            Loc.SetLanguage(Loc.English, new Dictionary<string, string>());
            Build(sim, ui, english: true);
            Loc.SetLanguage(Loc.Turkish);
            var again = Build(sim, ui);

            Assert.AreEqual(rng, sim.S.Rng.State);
            Assert.AreEqual(commands, sim.Record.commands.Count);
            Assert.AreEqual(before, Fingerprint(sim));
            Assert.AreEqual(uiBefore, UiDump(ui), "Kurucu sunum durumunu da değiştirmez (eşitleme SyncUi'nin işi).");
            Assert.AreEqual(first.Order.Status, again.Order.Status);
            Assert.AreEqual(first.Order.State, again.Order.State);
            CollectionAssert.AreEqual(first.Recipes.Select(r => r.Title), again.Recipes.Select(r => r.Title));
            CollectionAssert.AreEqual(first.Chips.Select(c => c.Id), again.Chips.Select(c => c.Id));
            Assert.IsNull(first.NewItem, "Sabitlenmiş kimlik depoda yoksa yeni ürün yok.");
        }

        static string UiDump(BoardUiState ui)
        {
            var sb = new StringBuilder();
            sb.Append(ui.SelectedId).Append('|').Append(ui.TrainingTopic).Append('|').Append(ui.BookSpread).Append('|');
            foreach (var kv in ui.ChipPoses.OrderBy(k => k.Key, System.StringComparer.Ordinal)) sb.Append(kv.Key).Append(kv.Value).Append(';');
            var n = ui.NewItem;
            sb.Append(n == null ? "-" : n.Day + n.Id + n.Slid + n.Touched);
            return sb.ToString();
        }

        // ================================================================ kişi dosyasındaki iz (yeni zincir; aşama 7'de yeniden yazıldı)

        /// <summary>
        /// Olaylar açık, sızmacı olasılığı 1, insan izi yok, iz gecikmesi 1, her kapanışta grup: ilk grup geri çevrilir, ikinci grubun ilk
        /// adayı (sızmacı) alınır, ÜRETİM'e konur, kapı kapatılır ve iki kapanış geçer (iz ve ikinci iz; açılan her olayda ilk açık seçenek, izde "yoksay").
        /// </summary>
        static Simulation AdmittedInfiltrator(out string id)
        {
            var sim = Simulation.NewGame(79, new Balance
            {
                planningBoardEnabled = true, liberationAlarmPerShift = 0, admissionKnockMin = 1, admissionKnockMax = 1, candidateEmergencyBelow = 0,
                candidateTier0Robot = 1, candidateTier1Robot = 1, candidateTier2Robot = 1, humanTraceChance = 0, humanSecondTraceChance = 0,
                traceDelayMin = 1, traceDelayMax = 1, secondTraceGapMin = 1, secondTraceGapMax = 1,
            });
            Ok(sim.EnableAutomaticProduction());
            foreach (var p in sim.Board.People.Where(p => p.Alive && (p.Job == "watch" || p.Job == "contact")).ToArray())
                Ok(sim.AssignResident(p.Id, "rest"));
            for (int i = 0; i < 8 && sim.Admission.Group.Count == 0; i++) Close(sim);
            Ok(sim.PassCandidates());
            for (int i = 0; i < 8 && sim.Admission.Group.Count == 0; i++) { DecideAny(sim); Close(sim); }
            id = sim.Admission.Group[0].Resident.Id;
            Ok(sim.ChooseCandidate(id));
            Ok(sim.AssignResident(id, "craft"));
            sim.Admission.NextArrivalShift = 100000;   // test düzeni: kapı kapalı
            for (int i = 0; i < 2; i++)
            {
                DecideAny(sim);
                if (sim.Admission.Group.Count > 0) Ok(sim.PassCandidates());
                Close(sim);
            }
            DecideAny(sim);
            return sim;
        }

        static void DecideAny(Simulation sim)
        {
            if (sim.PendingShelterEvent == null) return;
            var open = sim.ShelterEventOptions().Where(o => o.Open).ToList();
            var pick = open.FirstOrDefault(o => o.Id == "yoksay") ?? open.First();
            Ok(sim.DecideShelterEvent(pick.Id));
        }

        static FolderData FolderOf(Simulation sim, string id, bool english = false) =>
            Build(sim, new BoardUiState { SelectedId = id }, english).Folder;

        static IEnumerable<string> FolderTexts(FolderData f)
        {
            yield return f.Name;
            yield return f.TagText;
            yield return f.Stamp;
            foreach (var l in f.Left.Concat(f.Right).Concat(f.DossierRight).Concat(f.PaperRows)) { yield return l.Label; yield return l.Value; }
        }

        static IEnumerable<string> CardTexts(PersonCardData c)
        {
            yield return c.Name; yield return c.Job; yield return c.Strip; yield return c.HoverTitle; yield return c.HoverLine; yield return c.HoverSkills;
            foreach (var t in c.StatLabels.Concat(c.StatValues)) yield return t;
        }

        static bool SaysRobot(string t) => t != null && t.IndexOf("robot", System.StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>Kişi dosyası ve kartlar hiçbir dilde "robot" demez; sızmacının dosyasında izler ve KARAR satırı görünür (TR ve EN).</summary>
        [Test]
        public void Folder_NeverSaysRobot_TrEn()
        {
            var sim = AdmittedInfiltrator(out string id);
            var file = sim.Admission.File(id);
            Assert.GreaterOrEqual(file.ClueCount, 1, "test düzeni: sızmacının izi dosyada");
            foreach (bool english in new[] { false, true })
            {
                if (english) Rev3AdmissionEnglish.Use(); else Loc.SetLanguage(Loc.Turkish);
                foreach (var p in sim.Board.People.Where(x => x.Alive))
                {
                    var f = FolderOf(sim, p.Id, english);
                    foreach (var t in FolderTexts(f)) Assert.IsFalse(SaysRobot(t), p.Name + ": " + t);
                    var s = Build(sim, new BoardUiState { SelectedId = p.Id }, english);
                    foreach (var t in CardTexts(s.Person(p.Id))) Assert.IsFalse(SaysRobot(t), p.Name + ": " + t);
                }
                var mine = FolderOf(sim, id, english);
                Assert.IsTrue(mine.Right.Any(l => l.Section && l.Label == (english ? Loc.T("İZLER") : "İZLER")), "izler bölümü");
                Assert.AreEqual(1, mine.Right.Count(l => l.Value != null && l.Value.StartsWith(english ? "DECISION" : "KARAR")), "karar satırı");
            }
            Loc.SetLanguage(Loc.Turkish);
        }

        static string Shift(int day, bool english) => (english ? "S." : "V.") + (day + 1).ToString("000");

        /// <summary>
        /// Ek 4 · E4 adım 8 (S85, §15 cevap 9): dosya kâğıdının ve okuma pozunun sağ sayfası (<c>DossierRight</c>) tasarımın düzeninde,
        /// etiketsiz cümle satırları: KAYIT → geliş/kabul → (kurucu olmayanda) kademe → (kefilliyse) kefil → (kısıtlıysa) erişim ve kısıt bitişi → (kurucu
        /// olmayanda) KARAR → İZLER (her zaman). Kademe satırı yalnız kurucu olmayanda ve <c>Tier ≥ 0</c> iken; üç kademe TR ve EN.
        /// <c>f.Right</c> aynı kalır (eski testler onu okur).
        /// </summary>
        [Test]
        public void DossierRight_DesignOrder_TrEn()
        {
            var founderSim = Retired();
            var founder = At(founderSim, 7);
            var founderFile = founderSim.Admission.File(founder.Id);
            Assert.IsTrue(founderFile.Founder && founderFile.Tier < 0, "kurucu fikstürü (Tier −1)");
            var sim = AdmittedInfiltrator(out string id);
            var file = sim.Admission.File(id);
            Assert.IsFalse(file.Founder, "kapıdan alınan");
            Assert.GreaterOrEqual(file.ClueCount, 1, "test düzeni: dosyada bulgu");
            // Kademe adı tasarımdaki gibi büyük harf ("Kademe: KEFİLLİ"; adım 8 düzeltmesi, DeskText.Upper: Türkçede i → İ)
            string[] tierTr = { "KEFİLLİ", "KAYITSIZ", "ŞÜPHELİ" }, tierEn = { "VOUCHED", "UNREGISTERED", "SUSPECT" };
            foreach (bool english in new[] { false, true })
            {
                if (english) Rev3AdmissionEnglish.Use(); else Loc.SetLanguage(Loc.Turkish);
                string tierWord = english ? "Tier: " : "Kademe: ";

                // Kurucu: KAYIT, tek geliş satırı, kademe ve KARAR yok, İZLER + "bulgu yok" (soluk)
                var f = FolderOf(founderSim, founder.Id, english);
                var rows = f.DossierRight;
                Assert.IsTrue(rows[0].Section && rows[0].Label == (english ? "RECORD" : "KAYIT"), "ilk satır KAYIT bölümü");
                Assert.IsNull(rows[1].Label, "cümle satırı etiketsiz");
                Assert.AreEqual(english ? "Arrived " + Shift(founderFile.ArrivalShift, true) + " · founder"
                    : "Geliş " + Shift(founderFile.ArrivalShift, false) + " · kurucu", rows[1].Value);
                Assert.IsFalse(rows.Any(l => l.Value != null && l.Value.StartsWith(tierWord)), "kurucuda kademe satırı yok");
                Assert.IsFalse(rows.Any(l => l.Section && l.Label == (english ? "DECISION" : "KARAR")), "kurucuda KARAR yok");
                int traces = rows.FindIndex(l => l.Section && l.Label == (english ? "TRACES" : "İZLER"));
                Assert.AreEqual(2, traces, "İZLER her zaman, kayıttan hemen sonra");
                Assert.AreEqual(english ? "no findings" : "bulgu yok", rows[traces + 1].Value);
                Assert.AreEqual(StripTone.Mute, rows[traces + 1].Tone);
                Assert.IsFalse(rows.Any(l => l.Label != null && !l.Section), "etiketli satır yok (tasarımın cümle satırları)");
                Assert.IsTrue(f.Right.Any(l => l.Label == (english ? Loc.T("KURUCU") : "KURUCU")), "f.Right aynı kalır");

                // Kurucu olmayan: geliş/kabul → kademe (üç kademe) → KARAR → İZLER + bağımsız bulgu + izler
                for (int tier = 0; tier < 3; tier++)
                {
                    file.Tier = tier;
                    rows = FolderOf(sim, id, english).DossierRight;
                    Assert.IsTrue(rows[0].Section, "ilk satır KAYIT bölümü");
                    Assert.AreEqual(english
                        ? "Arrived " + Shift(file.ArrivalShift, true) + " · admitted " + Shift(file.AcceptedShift, true)
                        : "Geliş " + Shift(file.ArrivalShift, false) + " · kabul " + Shift(file.AcceptedShift, false), rows[1].Value);
                    Assert.IsNull(rows[2].Label);
                    Assert.AreEqual(tierWord + (english ? tierEn[tier] : tierTr[tier]), rows[2].Value, "kademe satırı geliş/kabulden sonra");
                    Assert.AreEqual(1, rows.Count(l => l.Value != null && l.Value.StartsWith(tierWord)), "tek kademe satırı");
                    int decision = rows.FindIndex(l => l.Section && l.Label == (english ? "DECISION" : "KARAR"));
                    Assert.Greater(decision, 2, "KARAR kayıttan sonra");
                    Assert.AreEqual(Shift(file.AcceptedShift, english) + " · " + (english ? "admitted · full access" : "kabul · tam erişim"),
                        rows[decision + 1].Value);
                    int t = rows.FindIndex(l => l.Section && l.Label == (english ? "TRACES" : "İZLER"));
                    Assert.AreEqual(decision + 2, t, "İZLER karardan sonra");
                    Assert.AreEqual((english ? "Independent findings: " : "Bağımsız bulgu: ") + DeskFormat.Int(file.ClueCount), rows[t + 1].Value);
                    Assert.IsTrue(rows.Skip(t + 2).TakeWhile(l => !l.Section).All(l => l.Tone == StripTone.Red), "izler kırmızı");
                }
                // Tier < 0: kademe satırı yok
                file.Tier = -1;
                Assert.IsFalse(FolderOf(sim, id, english).DossierRight.Any(l => l.Value != null && l.Value.StartsWith(tierWord)), "Tier < 0: satır yok");
                file.Tier = 0;

                // Kısıtlı kurucu (yukarıdaki kurucudan başka biri): erişim ve kısıt bitişi geliş satırından sonra, kırmızı
                var r = founderSim.Board.People.First(x => x.Alive && x.Id != founder.Id);
                if (!english) Restrict(founderSim, r.Id);
                var rr = FolderOf(founderSim, r.Id, english).DossierRight;
                Assert.AreEqual(english ? "Access: RESTRICTED" : "Erişim: KISITLI", rr[2].Value);
                Assert.AreEqual((english ? "Restriction ends " : "Kısıt bitişi ") + Shift(founderSim.Admission.File(r.Id).RestrictedUntil, english), rr[3].Value);
                Assert.IsTrue(rr[2].Tone == StripTone.Red && rr[3].Tone == StripTone.Red);
            }
            Loc.SetLanguage(Loc.Turkish);
        }

        [Test]
        public void Folder_FileTag_Restricted()
        {
            // Kurucular: etiket yok
            var sim = Retired();
            foreach (var p in sim.Board.People) Assert.IsNull(FolderOf(sim, p.Id).TagText, p.Name);

            // Kısıtlı: "KISITLI · n V" (kalan vardiya; plan eki D16), süre dolunca "KISITLI"
            var r = sim.Board.People.First(x => x.Alive && x.Job == "cook");
            Restrict(sim, r.Id);
            Assert.AreEqual("KISITLI · 3 V", FolderOf(sim, r.Id).TagText);
            Close(sim);
            Assert.AreEqual("KISITLI · 2 V", FolderOf(sim, r.Id).TagText);
            Close(sim);
            Close(sim);
            Assert.AreEqual(sim.S.Day, sim.Admission.File(r.Id).RestrictedUntil);
            Assert.AreEqual("KISITLI", FolderOf(sim, r.Id).TagText, "süresi doldu: karar bekler");
            Rev3AdmissionEnglish.Use();
            Assert.AreEqual("RESTRICTED", FolderOf(sim, r.Id, true).TagText);
            Loc.SetLanguage(Loc.Turkish);
        }

    }
}
