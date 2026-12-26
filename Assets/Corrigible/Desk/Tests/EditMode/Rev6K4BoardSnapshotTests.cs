using System;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 Aşama 3 · K4 (3.24, S25): KARAKTER GELİŞTİRME yuvalarının ve iş emri girdi yuvalarının anlık görüntüsü gerçek kartlı simülasyondan.
    /// Gelişim yuvasındaki kişi cebinde (<c>PocketOccupant["gelisim_*"]</c>), şeridi "Gelişimde" (Ek 4 · E3 11.10; sayaç panelin kutularında); panel metinleri
    /// <see cref="DevelopmentSlotsBuilder"/>, yuvalar <see cref="WorkOrderSlotsBuilder"/> ile kurulur. Kurucular RNG çekmez, komut yazmaz.
    /// <para>Kurucular doğrudan çağrılır (PlanningBoardSnapshotBuilder.Build'in iki çağrısı k4-kart grubunun birleştirmesiyle gelir);
    /// <see cref="Build_IntegratesWorkOrderSlotsAndDevelopment"/> birleştirmeyi denetler.</para>
    /// </summary>
    public sealed class Rev6K4BoardSnapshotTests
    {
        [SetUp]
        public void Turkish() => Loc.SetLanguage(Loc.Turkish);

        [TearDown]
        public void RestoreTurkish() => Loc.SetLanguage(Loc.Turkish);

        static Simulation Ready(uint seed = 79) => Simulation.NewGame(seed, new Balance
        {
            shelterEventsEnabled = false,
            planningBoardEnabled = true, liberationAlarmPerShift = 0, admissionKnockMin = 100, admissionKnockMax = 100,
        });

        /// <summary>Sunucunun açılış düzeni (Rev3BoardSnapshotTests.Retired): otomatik üretim, emekli görevler BOŞTA'da.</summary>
        static Simulation Retired(uint seed = 79)
        {
            var sim = Ready(seed);
            Assert.IsTrue(sim.EnableAutomaticProduction().Ok);
            foreach (var p in sim.Board.People.Where(p => p.Alive && (p.Job == "watch" || p.Job == "contact")).ToArray())
                Assert.IsTrue(sim.AssignResident(p.Id, "rest").Ok);
            return sim;
        }

        static BoardSnapshot Snapshot(Simulation sim, bool editable = true)
        {
            var s = PlanningBoardSnapshotBuilder.Build(sim, new BoardUiState(), false, !editable, false);
            DevelopmentSlotsBuilder.Fill(s, sim, sim.Board);
            WorkOrderSlotsBuilder.Fill(s.Order, sim, sim.Board, s.Editable, DeskLang.Tr);
            return s;
        }

        static void Ok(ActResult r) => Assert.IsTrue(r.Ok, r.Msg);

        static void Close(Simulation sim)
        {
            Ok(sim.PrintShift());
            Ok(sim.FileShift(sim.Board.ReceiptId));
        }

        /// <summary>Gelişime girebilen (yatmayan, kısıtsız) ilk dinlenen kişi.</summary>
        static ResidentState Resting(Simulation sim, string track) =>
            sim.Board.People.First(p => p.Alive && p.Job == "rest" && sim.DevelopResidentCheck(p.Id, track) == null);

        // ================================================================ KARAKTER GELİŞTİRME

        [Test]
        public void DevelopingPerson_IsInDevelopPocket_StripGelisimde()
        {
            var sim = Retired();
            var p = Resting(sim, "can");
            Ok(sim.DevelopResident(p.Id, "can"));
            var s = Snapshot(sim);
            Assert.IsTrue(s.PocketOccupant.TryGetValue(PlanningBoardData.DevelopHp, out var id), "CAN yuvası cep");
            Assert.AreEqual(p.Id, id);
            CollectionAssert.DoesNotContain(s.DeckOrder, p.Id, "yuvadaki kişi BOŞTA destesinde değil");
            Assert.AreEqual("Gelişimde", s.Person(p.Id).Strip);
            Assert.AreEqual(PlanningBoardData.DevelopHp, s.Person(p.Id).JobId);
            var d = s.Development[1];
            Assert.IsNotNull(d);
            Assert.AreEqual(PlanningBoardData.DevelopHp, d.Job);
            Assert.AreEqual(p.Id, d.PersonId);
            Assert.AreEqual(0, d.Done);
            Assert.AreEqual(3, d.Need);
            Assert.AreEqual("CAN " + p.MaxHp, d.ValueFrom);
            Assert.AreEqual((p.MaxHp + 1).ToString(), d.ValueTo);
            Assert.AreEqual("bu vardiya çalışmaz", d.Note);
            Assert.IsNull(d.EmptyHint, "dolu yuvada 'kişi sürükle' yok");
            Assert.IsNull(s.Development[0].PersonId, "HAREKET yuvası boş");
        }

        [Test]
        public void DevelopmentSlots_EmptyAndFilledTexts()
        {
            var sim = Retired();
            var s = Snapshot(sim);
            var move = s.Development[0];
            Assert.AreEqual(PlanningBoardData.DevelopMove, move.Job);
            Assert.AreEqual("HAREKET +1", move.Title);
            Assert.IsNull(move.PersonId);
            Assert.IsNull(move.ValueFrom, "boş yuvada değer yok (Ek5-F9)");
            Assert.IsNull(move.ValueTo);
            Assert.IsNull(move.Note);
            Assert.AreEqual(3, move.Need);
            Assert.AreEqual("kişi sürükle", move.EmptyHint);
            Assert.AreEqual(0, move.Done);
            var hp = s.Development[1];
            Assert.AreEqual("CAN +1", hp.Title);
            Assert.IsNull(hp.ValueFrom);

            var p = Resting(sim, "har");
            Ok(sim.DevelopResident(p.Id, "har"));
            var filled = Snapshot(sim).Development[0];
            Assert.AreEqual("HAR " + p.Move, filled.ValueFrom);
            int want = Math.Min(Math.Max(p.Move, sim.B.boardMaxFieldMove), p.Move + sim.B.boardDevelopMove);
            Assert.AreEqual(want.ToString(), filled.ValueTo, "Core AdvanceDevelopment ile aynı formül (tavan boardMaxFieldMove)");
        }

        [Test]
        public void DevelopmentSlots_AfterOneClose_DoneIsOne()
        {
            var sim = Retired();
            var p = Resting(sim, "har");
            Ok(sim.DevelopResident(p.Id, "har"));
            Close(sim);
            Assert.AreEqual(PlanningBoardData.DevelopMove, sim.Board.Person(p.Id).Job, "bir kapanıştan sonra hâlâ yuvada");
            int commands = sim.Record.commands.Count;
            uint rng = sim.S.Rng.State;
            var s = Snapshot(sim);
            Assert.AreEqual(commands, sim.Record.commands.Count, "anlık görüntü komut yazmaz");
            Assert.AreEqual(rng, sim.S.Rng.State, "anlık görüntü RNG çekmez");
            var d = s.Development[0];
            Assert.AreEqual(p.Id, d.PersonId);
            Assert.AreEqual(1, d.Done, "bir kutu dolu");
            Assert.AreEqual("Gelişimde", s.Person(p.Id).Strip);
        }

        // ================================================================ iş emri yuvaları

        [Test]
        public void OrderSlots_FollowRecipeInputs()
        {
            var sim = Retired();
            Ok(sim.QueueProduction("armor"));                      // metal ×2 + kumaş ×1
            Ok(sim.ReserveProductionMaterial("metal", 1));
            sim.Board.Material("kumas").Quantity = 0;              // test düzeni: kumaş serbesti 0
            var s = Snapshot(sim);
            var o = s.Order;
            Assert.AreEqual(3, o.Slots.Count, "tarifin üç birimi: üç yuva");
            Assert.AreEqual(OrderSlotState.Filled, o.Slots[0].State);
            Assert.AreEqual(BoardUiState.ChipId("metal", 0), o.Slots[0].ChipId, "ayrılan metal fişi ilk yuvada");
            Assert.AreEqual("METAL", o.Slots[0].KindLabel);
            Assert.AreEqual(OrderSlotState.Empty, o.Slots[1].State, "ikinci metal depodan alınabilir");
            Assert.IsNull(o.Slots[1].ChipId);
            Assert.AreEqual(OrderSlotState.Missing, o.Slots[2].State, "kumaş depoda yok");
            Assert.AreEqual("KUMAŞ", o.Slots[2].KindLabel);
            Assert.AreEqual("EKSİK", o.Stamp);
            Assert.AreEqual("Zırh plakası", o.Card.Name);
            Assert.AreEqual("1/3 hazır · METAL + KUMAŞ bekliyor", o.OutputLine);
            // Eksiği olmayan emir: damga yok (hammadde depodan sürüklenir), hepsi ayrılınca HAZIR
            sim.Board.Material("kumas").Quantity = 3;
            Assert.AreEqual("", Snapshot(sim).Order.Stamp, "girdi depoda: damga yok");
            Ok(sim.ReserveProductionMaterial("metal", 2));
            Ok(sim.ReserveProductionMaterial("kumas", 1));
            foreach (var p in sim.Board.People.Where(p => p.Alive).Take(1)) Ok(sim.AssignResident(p.Id, "craft"));
            var full = Snapshot(sim).Order;
            Assert.AreEqual(OrderState.Full, full.State, full.Status);
            Assert.AreEqual("HAZIR", full.Stamp);
            Assert.AreEqual("3/3 hazır", full.OutputLine);
            s = Snapshot(sim);
            o = s.Order;
            // Fiş sayısı = dolu yuvalar (BoardDropRules.ChipCount sırası)
            Assert.AreEqual(o.Slots.Count(x => x.ChipId != null), s.Chips.Count, "her fişin bir yuvası var");
            foreach (var chip in s.Chips) Assert.IsTrue(o.Slots.Any(x => x.ChipId == chip.Id), chip.Id + " yuvada");
        }

        [Test]
        public void OrderSlots_StartedOrder_AllPaid_NoChips()
        {
            var sim = Retired();
            sim.B.boardKitTurns = 2;                               // test düzeni: iki vardiyalık iş
            Ok(sim.QueueProduction("kit_emp"));
            Ok(sim.ReserveProductionMaterial("metal", sim.B.boardKitMetal));
            Ok(sim.ReserveProductionMaterial("devre", sim.B.boardKitCircuits));
            Close(sim);
            var order = sim.Board.Orders.SingleOrDefault();
            Assert.IsNotNull(order, "EMP kiti iki vardiya sürer");
            Assert.IsTrue(order.Started, "emir başladı");
            var o = Snapshot(sim).Order;
            Assert.AreEqual(OrderState.Started, o.State);
            Assert.AreEqual(sim.B.boardKitMetal + sim.B.boardKitCircuits, o.Slots.Count);
            foreach (var slot in o.Slots)
            {
                Assert.AreEqual(OrderSlotState.Filled, slot.State);
                Assert.IsTrue(slot.Paid, "ödendi");
                Assert.IsNull(slot.ChipId, "başlamış emirde fiş yok");
            }
            Assert.AreEqual(o.Done + "/" + o.Turns, o.Stamp, "damga: biten / toplam vardiya");
            StringAssert.StartsWith("üretimde · ", o.OutputLine);
        }

        [Test]
        public void OrderSlots_CappedAtFour()
        {
            var probe = Retired();
            foreach (var recipe in probe.BoardRecipes.ToList())
            {
                var sim = Retired();
                var r = sim.QueueProduction(recipe.Id);
                if (!r.Ok) continue;   // tesis ödül tarifi bu düzende kuyruğa girmezse atlanır
                int total = recipe.Inputs.Sum(i => i.Quantity);
                var o = Snapshot(sim).Order;
                Assert.AreEqual(total, o.Slots.Count, recipe.Id + ": her birim bir yuva");
                Assert.IsTrue(o.Slots.All(x => !string.IsNullOrEmpty(x.KindLabel)), recipe.Id + ": tür adları");
            }
            foreach (var recipe in probe.BoardRecipes)
                Assert.LessOrEqual(recipe.Inputs.Sum(i => i.Quantity), BoardLayout.OrderSlotCount, recipe.Id + ": formda dört yuva var");
        }

        [Test]
        public void EmptyOrder_NoSlotsNoStamp()
        {
            var o = Snapshot(Retired()).Order;
            Assert.AreEqual(OrderState.Empty, o.State);
            Assert.IsEmpty(o.Slots);
            Assert.AreEqual("", o.Stamp);
            Assert.AreEqual("", o.OutputLine);
        }

        // ================================================================ PlanningBoardSnapshotBuilder birleştirmesi (k4-kart)

        /// <summary>
        /// <see cref="PlanningBoardSnapshotBuilder.Build"/> iki kurucuyu çağırır ve ipucu metni yenidir (k4-kart grubunun SB birleştirmesi):
        /// gelişim kâğıtları dolu, iş emri yuvaları açık, düzenlenebilir boş formda "tarifi defterden, hammaddeyi depodan sürükle".
        /// </summary>
        [Test]
        public void Build_IntegratesWorkOrderSlotsAndDevelopment()
        {
            var sim = Retired();
            var empty = PlanningBoardSnapshotBuilder.Build(sim, new BoardUiState(), false, false, false);
            Assert.IsNotNull(empty.Development[0], "Build gelişim yuvalarını doldurur (DevelopmentSlotsBuilder)");
            Assert.IsNotNull(empty.Development[1]);
            Assert.AreEqual("tarifi defterden, hammaddeyi depodan sürükle", empty.Order.DropHint, "Build iş emri yuvalarını kurar (WorkOrderSlotsBuilder)");
            Assert.AreEqual("tarifi defterden, hammaddeyi depodan sürükle", PlanningBoardSnapshotBuilder.OrderDropHint(OrderState.Empty, true));
            Assert.AreEqual("", PlanningBoardSnapshotBuilder.OrderDropHint(OrderState.Full, true));
            Assert.AreEqual("", PlanningBoardSnapshotBuilder.OrderDropHint(OrderState.Empty, false));
            Ok(sim.QueueProduction("armor"));
            var queued = PlanningBoardSnapshotBuilder.Build(sim, new BoardUiState(), false, false, false);
            Assert.AreEqual(3, queued.Order.Slots.Count, "zırh: üç yuva");
            Assert.AreEqual("Zırh plakası", queued.Order.Card.Name);
        }

        // ================================================================ KİŞİ DOSYASI'nın panodaki kâğıdı (Ek 5 · Ek5-F7)

        static void English() => Loc.SetLanguage(Loc.English,
            Loc.ParseTable(System.IO.File.ReadAllText("Assets/Corrigible/Resources/Localization/strings.txt"))[Loc.English]);

        /// <summary>Seçili kişinin kâğıdı, verilen dosya kopyası ve ustalıklarla (simülasyon değişmez). Yazım: "ETİKET=değer"; ustalıkta "ad n".</summary>
        static string[] Rows(ResidentAdmissionFile file, int[] tiers = null)
        {
            var sim = Retired();
            var s = PlanningBoardSnapshotBuilder.Build(sim, new BoardUiState { SelectedId = sim.Board.People[0].Id }, Loc.Lang == Loc.English, false, false);
            Array.Copy(tiers ?? new int[PlanningBoardData.Subjects.Length], s.Folder.Card.MasteryTiers, PlanningBoardData.Subjects.Length);
            PlanningBoardSnapshotBuilder.PaperDossier(s, file);
            return s.Folder.PaperRows.Select(r => r.Label + "=" + (r.Value ?? string.Join(" · ", s.Folder.Skills.Select(k => k.Name + " " + k.Tier)))).ToArray();
        }

        static ResidentAdmissionFile Door(int tier, string key, string arg = null) => new ResidentAdmissionFile
            { ArrivalShift = 5, AcceptedShift = 8, RestrictedUntil = -1, Tier = tier, SuspicionKey = key, SuspicionArg = arg };

        [Test]
        public void DossierRows_Kefil_NamesTheVoucher()
        {
            CollectionAssert.AreEqual(new[] { "KAYIT=V.006 · kefil: Robin", "KARAR=V.009 · kabul · tam erişim", "İZLER=bulgu yok" }, Rows(Door(0, "kefil", "Robin")));
            English();
            CollectionAssert.AreEqual(new[] { "RECORD=S.006 · vouched: Robin", "DECISION=S.009 · admitted · full access", "TRACES=no findings" }, Rows(Door(0, "kefil", "Robin")));
        }

        [Test]
        public void DossierRows_Founder_HasNoDecision()
        {
            var founder = new ResidentAdmissionFile { Founder = true, ArrivalShift = 0, AcceptedShift = 0, RestrictedUntil = -1, Tier = -1 };
            CollectionAssert.AreEqual(new[] { "KAYIT=V.001 · kurucu", "İZLER=bulgu yok", "USTALIK=Saha 1" }, Rows(founder, new[] { 1, 0, 0 }));
            English();
            CollectionAssert.AreEqual(new[] { "RECORD=S.001 · founder", "TRACES=no findings" }, Rows(founder));
        }

        [Test]
        public void DossierRows_Tier_WhenNobodyVouches()
        {
            foreach (var (tier, key, word) in new[] { (0, "kayit_tam", "Kefilli"), (1, "x", "Kayıtsız"), (2, "x", "Şüpheli") })
                Assert.AreEqual("KAYIT=V.006 · " + word, Rows(Door(tier, key))[0]);
            Assert.AreEqual("KAYIT=dosya bulunamadı", Rows(null).Single(), "dosyasız kişi");
        }

        [Test]
        public void DossierRows_Findings_CountOnOneLine()
        {
            var file = Door(1, "x");
            file.ClueCount = 2;
            file.TraceAreas = new System.Collections.Generic.List<string> { "uretim", "erzak" };
            file.RestrictedUntil = 12;
            CollectionAssert.AreEqual(new[] { "KAYIT", "KARAR", "İZLER" }, Rows(file).Select(r => r.Split('=')[0]), "kısıt ve iz ayrıntısı okuma pozunda");
            Assert.AreEqual("İZLER=Bağımsız bulgu: 2", Rows(file)[2]);
        }

        // ---------------------------------------------------------------- okuma pozundaki tam dosya: kefil (Ek5-S131 b)

        /// <summary>Tam dosyanın sağ sayfası, verilen dosya kopyasıyla; bölüm başlığı "[AD]".</summary>
        static string[] Reading(ResidentAdmissionFile file)
        {
            var sim = Retired();
            return PlanningBoardSnapshotBuilder.DossierRows(sim, sim.Board.People[0], file, Loc.Lang == Loc.English ? DeskLang.En : DeskLang.Tr)
                .Select(l => l.Section ? "[" + l.Label + "]" : l.Value).ToArray();
        }

        [Test]
        public void ReadingDossier_Vouched_NamesTheVoucherUnderTheTier()
        {
            CollectionAssert.AreEqual(new[] { "[KAYIT]", "Geliş V.006 · kabul V.009", "Kademe: KEFİLLİ", "Kefil: Robin", "[KARAR]", "V.009 · kabul · tam erişim", "[İZLER]", "bulgu yok" },
                Reading(Door(0, "kefil", "Robin")));
            English();
            CollectionAssert.AreEqual(new[] { "[RECORD]", "Arrived S.006 · admitted S.009", "Tier: VOUCHED", "Vouched by: Robin", "[DECISION]", "S.009 · admitted · full access", "[TRACES]", "no findings" },
                Reading(Door(0, "kefil", "Robin")));
        }

        /// <summary>Kefil satırı yalnız kâğıdın da kefili yazdığı dosyada: kefilli kademe adsız bir nedenle gelmişse, öbür kademelerde, adı boşsa ve kurucuda yok.</summary>
        [Test]
        public void ReadingDossier_NotVouchedOrFounder_NoVoucherRow_SameRuleAsThePaper()
        {
            var founder = new ResidentAdmissionFile { Founder = true, ArrivalShift = 0, AcceptedShift = 0, RestrictedUntil = -1, Tier = -1, SuspicionKey = "kefil", SuspicionArg = "Robin" };
            CollectionAssert.AreEqual(new[] { "[KAYIT]", "Geliş V.001 · kurucu", "[İZLER]", "bulgu yok" }, Reading(founder), "kurucu");
            foreach (var (file, named) in new[]
            {
                (Door(0, "kefil", "Robin"), true), (Door(0, "kayit_tam"), false), (Door(0, "sevk_tam"), false), (Door(1, "kayit_yok"), false), (Door(2, "gece_gecis"), false),
                (Door(0, "kefil"), false), (Door(0, "kefil", ""), false), (Door(0, "kayit_tam", "Robin"), false), (founder, false),
            })
            {
                string what = file.Founder ? "kurucu" : file.Tier + " " + file.SuspicionKey + " '" + file.SuspicionArg + "'";
                Assert.AreEqual(named ? 1 : 0, Reading(file).Count(t => t.StartsWith("Kefil: ")), what + " · okuma pozu");
                Assert.AreEqual(named, Rows(file)[0].Contains("kefil: "), what + " · kâğıt");
            }
        }

        /// <summary>Kapıdan gerçekten alınan kefilli kişi: dosyadaki ad, kapıdaki kâğıdın söylediği kurucudur.</summary>
        [Test]
        public void ReadingDossier_AdmittedCandidate_SameNameAsAtTheDoor()
        {
            int vouched = 0, others = 0;
            for (uint seed = 79; seed < 99 && (vouched == 0 || others == 0); seed++)
            {
                var sim = Simulation.NewGame(seed, new Balance { shelterEventsEnabled = false, planningBoardEnabled = true, liberationAlarmPerShift = 0, admissionKnockMin = 1, admissionKnockMax = 1 });
                Ok(sim.EnableAutomaticProduction());
                for (int i = 0; i < 8 && sim.Admission.Group.Count == 0; i++) Close(sim);
                foreach (var c in sim.Admission.Group.ToArray())
                {
                    var copy = Simulation.NewGame(seed, sim.B);
                    Ok(copy.EnableAutomaticProduction());
                    while (copy.Admission.Group.Count == 0) Close(copy);
                    Ok(copy.ChooseCandidate(c.Resident.Id));
                    var folder = PlanningBoardSnapshotBuilder.Build(copy, new BoardUiState { SelectedId = c.Resident.Id }, false, false, false).Folder;
                    var named = folder.DossierRight.Where(l => l.Value != null && l.Value.StartsWith("Kefil: ")).Select(l => l.Value).ToArray();
                    if (c.SuspicionKey != "kefil") { others++; CollectionAssert.IsEmpty(named, c.SuspicionKey); continue; }
                    vouched++;
                    string name = named.Single().Substring("Kefil: ".Length);
                    Assert.AreEqual(CandidateData.SuspicionLine("kefil", name), CandidateData.SuspicionLine(c.SuspicionKey, c.SuspicionArg), "kapıdaki kâğıdın adı");
                    Assert.IsTrue(copy.Admission.Files.Any(f => f.Founder && f.Resident.Name == name), name + " kurucu değil");
                    StringAssert.EndsWith("kefil: " + name, folder.PaperRows[0].Value, "panodaki kâğıtla aynı ad");
                }
            }
            Assert.Greater(vouched, 0, "kefilli aday çıkmadı"); Assert.Greater(others, 0, "kefilsiz aday çıkmadı");
        }

        /// <summary>USTALIK: yalnız sıfırdan büyükler, yükseği önce, eşitlikte konu sırası; hiç yoksa satır yok.</summary>
        [Test]
        public void DossierRows_Skills_OnlyEarned_HighestFirst()
        {
            string Last(params int[] tiers) => Rows(Door(0, "kefil", "Robin"), tiers).Last();
            Assert.AreEqual("İZLER=bulgu yok", Last(0, 0, 0), "ustalık yoksa satır yok");
            Assert.AreEqual("USTALIK=Üretim 2 · Saha 1", Last(1, 2, 0), "tasarımın satırı");
            Assert.AreEqual("USTALIK=Mutfak 3 · Saha 1 · Üretim 1", Last(1, 1, 3));
            English();
            Assert.AreEqual("MASTERY=Production 2 · Field 1", Last(1, 2, 0));
        }

        /// <summary>Damga: durum etiketi (TagText) önce; yoksa GÖZETİM'deki kişide cebin kutularının sayısı; ikisi de yoksa damga yok.</summary>
        [Test]
        public void Dossier_Stamp_TagThenWatch()
        {
            var sim = Retired();
            var p = sim.Board.People.First(x => x.Alive && x.Job == "rest");
            BoardSnapshot Now() => PlanningBoardSnapshotBuilder.Build(sim, new BoardUiState { SelectedId = p.Id }, Loc.Lang == Loc.English, false, false);
            Assert.IsNull(Now().Folder.Stamp, "BOŞTA, durumsuz: damga yok");
            Ok(sim.AssignResident(p.Id, BoardLayout.WatchJob));
            var s = Now();
            Assert.Greater(s.WatchTotal, 0);
            Assert.AreEqual($"GÖZETİM {s.WatchKnown}/{s.WatchTotal}", s.Folder.Stamp);
            s.Folder.TagText = "İZ 2";
            PlanningBoardSnapshotBuilder.PaperDossier(s, sim.Admission.File(p.Id));
            Assert.AreEqual("İZ 2", s.Folder.Stamp, "durum etiketi gözetimden önce");
            English();
            Assert.AreEqual($"WATCH {s.WatchKnown}/{s.WatchTotal}", Now().Folder.Stamp);
        }
    }
}
