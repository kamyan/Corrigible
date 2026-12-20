using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEngine;
using static Corrigible.Desk.Tests.FacilityMovesTestKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis aşama 11, parça P4b (aşama 11 tasarımı §8.7, §8.10): üç odalı savunmanın baskın sahnesindeki sunumu, sahnesiz (veri kaynağı,
    /// <see cref="FacilityMovesTestKit"/> kalıbı). Kuşatma Core'da kurulur ve savunma emri verilir (<see cref="FacilitySiegeDeskKit"/>), tahta
    /// <c>LiveRaidDataSource.OpenFacilityForValidation</c> ile açılır. On turluk şerit ve dalga işaretleri (Core <c>DefenseWaves</c>, terk
    /// gecikmesi dahil), antet, amaç, barikat turu, dalga satırı, gözcü, İÇERİ ÇEKİL ve onayı, hedef odada GEÇ yok, son turda geri çekilme
    /// onayı yok (savunmanın kendi onayı), geri çekilme metni, sonuç kartı (KANAT TUTULDU, RÖLE KIRILDI), saha rölesi satırı ve hover'ı;
    /// izli saldırı tahtasında kırık donanım satırı ve iz hover'ı. Sayılar Core okuyucularından (P3'ün olası ayarı testleri bozmasın).
    /// <para>Ek 5 (Ek5-A7a, Ek5-S8 a): savunma tek oda (dizin 3, hedef odası: saha rölesi burada); kapı karesi, İÇERİ ÇEKİL, onayı, oda
    /// terki ve terk gecikmesi yok; sonuç kartı üç satır, tur satırı "TUR n/10". Test adları tarihî (üç odalı akışın adları).</para>
    /// </summary>
    public class FacilityDefensePresentationTests
    {
        GameObject root;
        LiveRaidDataSource source;
        Simulation sim;
        DeskLang lang;

        void OpenDefense()
        {
            lang = DeskLoc.Instance.Lang;
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            root = new GameObject("Savunma sunumu");
            root.SetActive(false);
            source = root.AddComponent<LiveRaidDataSource>();
            sim = FacilitySiegeDeskKit.NewSieged().sim;
            FacilitySiegeDeskKit.Defend(sim);
            source.OpenFacilityForValidation(sim);
            Assert.IsTrue(Baskin.IsDefense(B), "savunma tahtası");
        }

        [TearDown]
        public void Close()
        {
            if (root != null) Object.DestroyImmediate(root);
            root = null;
            DeskLoc.Instance.SetLanguage(lang);
        }

        Baskin.BState B => source.State;
        RaidViewModel Vm => source.Current;
        int FallTrust => sim.B.liberationCounterattackTrust;

        static void Invoke(RaidDataSource s, string method) =>
            typeof(RaidDataSource).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(s, null);

        // Ek5-A7a: FallBack (herkes kapıya, İÇERİ ÇEKİL, sıradaki pafta) kalktı: savunma tek oda (Ek5-S8 a)

        /// <summary>Şeridin dalga işaretleri Core'un dalga takviminin geliş turları (bu oda).</summary>
        void AssertWaveMarks()
        {
            var waves = Baskin.DefenseWaves(B);
            Assert.AreEqual(B.MaxTurns + 1, Vm.TurnEvents.Length);
            for (int t = 1; t <= B.MaxTurns; t++)
            {
                bool wave = waves.Any(w => w.Arrive == t);
                Assert.AreEqual(wave ? FacilityDefenseRaidText.WaveGlyph : null, Vm.TurnEvents[t], "tur " + t);
            }
        }

        [Test]
        public void EntryRoom_TenTurns_WaveMarks_Heading_Goal_Barricade_Spotter()
        {
            OpenDefense();
            Assert.AreEqual(sim.B.facilityDefenseTurns, Vm.Turns, "tek sayaç: süre dengeden (10)");
            Assert.AreEqual(10, Vm.Turns);
            Assert.AreEqual(1, Vm.Turn);
            AssertWaveMarks();
            var waves = Baskin.DefenseWaves(B);
            Assert.AreEqual(sim.B.facilityDefenseWaves, waves.Count, "ilk odada bütün dalgalar");
            CollectionAssert.AreEqual(new[] { 2, 5, 8 }, waves.Select(w => w.Arrive).ToArray(), "dalgalar 2/5/8 (varsayılan denge)");
            Assert.AreEqual("D", Vm.TurnEvents[2]);
            Assert.IsTrue(Vm.BlueprintDefense && Vm.Defense, "konum verisi savunma");
            // Ek 5: savunmanın tek odası hedef odası (röle burada); konum verisi tek pafta (Ek5-S54: pafta 1'in yerinde)
            Assert.AreEqual(1, Vm.BlueprintSheet);
            Assert.AreEqual(B.Room.Wing, Vm.BlueprintWing, "konum verisi: kanadın numarası");
            Assert.AreEqual(DeskText.Upper(B.Room.Name), Vm.Place, "konum verisi: oda");
            Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index);
            Assert.AreEqual(RoomType.Target, B.Room.Type);
            Assert.AreEqual("Amaç: 10. tura dayan · röleyi koru", Vm.Goal);
            // Barikat turu: makine yok; olay şeridinin tek haberi, tehdit değil
            Assert.IsTrue(Baskin.BarricadeTurn(B));
            Assert.IsFalse(B.Units.Any(u => u.Side == 'e' && !u.Dead), "barikat turunda makine yok");
            Assert.AreEqual("SAVUNMA · BARİKAT · makine yok", Vm.Events.Single().Text);
            Assert.IsTrue(Vm.Events[0].Calm);
            // Görev çipi: saha rölesi ve dalga satırı (Core'un sayısıyla); geçit ve donanım satırı yok (savunmada etkisi yok)
            var w1 = waves.First();
            Assert.AreEqual(2, Vm.Targets.Length);
            Assert.AreEqual(Loc.T("Saha rölesi"), Vm.Targets[0].Name);
            Assert.AreEqual(Loc.F("DALGA {0}/{1} · {2} makine · {3}. tur", 1, waves.Count, w1.Count, w1.Arrive), Vm.Targets[1].Name);
            Assert.AreEqual(sim.DefenseWaveSize(B.Params.Tier), w1.Count, "dalga büyüklüğü Core'dan");
            Assert.AreEqual(0, Vm.Targets[1].Max, "dalga satırı can taşımaz");
            // Gözcü
            var log = Vm.Log.Select(l => l.Text).ToList();
            CollectionAssert.Contains(log, Loc.F("Gözcü · barikat turu · dalga {0}: {1}. tur, {2} makine, giriş kapısı", 1, w1.Arrive, w1.Count));
            // Düğme ve onay metinleri (dengeden). Ek 5 (Ek5-S8 a): İÇERİ ÇEKİL yok
            Assert.AreEqual(0, Baskin.GateTiles(B).Count, "savunmada kapı karesi yok");
            Assert.AreEqual(Loc.F("Savunma kaybedilir: kanat düşer, güven −{0}. Yerde yatanlar ölür.", FallTrust), Vm.RetreatBody);
            Assert.AreEqual(3, Vm.RulesDefense.Split('\n').Length, "kurallar kartında üç satırlık savunma bölümü (içeri çekilme satırı yok)");
            StringAssert.Contains("10. tur sonunda", Vm.RulesDefense);
            StringAssert.DoesNotContain("içeri", Vm.RulesDefense.ToLowerInvariant());
            // Hover: batı girişi (dalganın geliş turu)
            var west = B.Room.West[0];
            var card = Card(source, new Vector2Int(west.X, west.Y));
            if (Baskin.UnitAt(B, west.X, west.Y) == null)
            {
                Assert.AreEqual("Giriş kapısı", card.Title);
                Assert.IsTrue(card.Rows.Any(r => r.Text == Loc.F("Dalga buradan girer ({0}. tur)", w1.Arrive)), Rows(card));
            }

            DeskLoc.Instance.SetLanguage(DeskLang.En);
            Republish(source);
            Assert.AreEqual("Goal: hold to turn 10 · protect the relay", Vm.Goal);
            Assert.AreEqual("W", Vm.TurnEvents[2]);
            Assert.AreEqual("DEFENCE · BARRICADE · no machines", Vm.Events.Single().Text);
        }

        static string Rows(RaidInspectorModel card) => string.Join(" | ", card.Rows.Select(r => r.Text));

        /// <summary>Ek 5 (Ek5-A7a, Ek5-S8 a): savunma tek oda; içeri çekilme yoktur (ad tarihî). Yerde yatan biri varken de kapı karesi,
        /// İÇERİ ÇEKİL ve onayı yok; oda terki 0, dalga işaretleri kaymaz, geri çekilme metni yalnız kanadın düşüşünün güvenini söyler.</summary>
        [Test]
        public void FallBack_AsksFirst_WithTheCostAndTheBody_ThenNextSheetShiftsTheWaves()
        {
            OpenDefense();
            var lying = FacilityDeskKit.Standing(B).Last();
            MakeBody(lying);
            FacilityDeskKit.Calm(B);
            Republish(source);
            Assert.AreEqual(0, Baskin.GateTiles(B).Count, "kapı karesi yok");
            Assert.IsEmpty(Vm.LastTurnLines, "çekilmenin onayı yok");
            AssertWaveMarks();
            Assert.AreEqual(2, System.Array.IndexOf(Vm.TurnEvents, "D"), "dalga gecikmesi yok");
            Assert.AreEqual(Loc.F("Savunma kaybedilir: kanat düşer, güven −{0}. Yerde yatanlar ölür.", FallTrust), Vm.RetreatBody);
            Assert.IsFalse(Vm.Log.Any(l => l.Text.StartsWith("Oda terk edildi")), "oda terki satırı yok");
        }

        [Test]
        public void TargetRoom_NoFallBack_RelayRow_RelayHover()
        {
            // Ek 5: savunmanın tek odası hedef odasıdır (içeri çekilmeden)
            OpenDefense();
            Assert.AreEqual(RoomType.Target, B.Room.Type);
            Assert.AreEqual(0, Baskin.GateTiles(B).Count, "hedef odasında geçit yok");
            Assert.AreEqual("Amaç: 10. tura dayan · röleyi koru", Vm.Goal);
            var relay = FacilityDefenseRaidText.RelayAt(B).Value;
            var row = Vm.Targets[0];
            Assert.AreEqual("Saha rölesi", row.Name);
            Assert.AreEqual("thumb_relay", row.Thumb);
            Assert.AreEqual(Baskin.RelayHp(B), row.Hp);
            Assert.AreEqual(Baskin.RelayMax(B), row.Max);
            Assert.AreEqual(sim.DefenseRelayHpFor(B.Params.Perks), row.Max, "röle canı Core'dan");
            Assert.IsFalse(row.Armor);
            Assert.IsFalse(row.Broken);
            var card = Card(source, new Vector2Int(relay.X, relay.Y));
            Assert.AreEqual("Saha rölesi", card.Title);
            Assert.AreEqual("thumb_relay", card.Thumb); Assert.AreEqual(RaidInspectTone.Own, card.Tone, "röle ekibin"); Assert.AreEqual((row.Hp, row.Max), (card.Hp, card.Max));
            Assert.IsTrue(card.Rows.Any(r => r.Text == Loc.F("Saha rölesi · {0} can · kırılırsa kanat düşer", Baskin.RelayHp(B))), Rows(card));
            // Ek5-Y7a (Ek5-S197 a): tek oda; "hedef odasındayken" ve "hedef odasındaki" sözleri kalktı
            Assert.IsTrue(card.Rows.Any(r => r.Text == "Makineler röleyi de hedef alır"), Rows(card));
            StringAssert.Contains("Savunma · röle: saha rölesi kırılırsa kanat düşer.", Vm.RulesDefense);
            CollectionAssert.Contains(Vm.Log.Select(l => l.Text).ToList(), Loc.F("Gözcü · saha rölesi: {0} · {1} can", FacilityRaidText.Cell(FacilityMaps.AttackIndex, relay.X, relay.Y), Baskin.RelayHp(B)));
            Assert.AreEqual(Loc.F("Savunma kaybedilir: kanat düşer, güven −{0}. Yerde yatanlar ölür.", FallTrust), Vm.RetreatBody);
        }

        /// <summary>Ters sınama hedefi: <c>TimeoutEnd</c> savunmayı dışlamazsa son turda "Baskın kaybedilir." yazar.</summary>
        [Test]
        public void LastTurn_NoWithdrawalConfirm_DefenceEndsConfirm()
        {
            OpenDefense();
            FacilityDeskKit.Calm(B);
            B.Turn = B.MaxTurns;
            Republish(source);
            Assert.IsTrue(Vm.LastTurn);
            source.EndTurn();
            Assert.IsTrue(Vm.EndConfirm, "son tur onay sorar");
            Assert.AreEqual("SON TUR", RaidConfirmText.EndTitle(Vm));
            Assert.AreEqual("Ayakta biri kalırsa kanat tutulur.", Vm.LastTurnLines.Single().Text); Assert.IsNull(Vm.LastTurnLines[0].Strong, "baskın kaybedilmez");
            source.Cancel();
            // Ek 5 (Ek5-S8 a): savunmada kapı karesi ve İÇERİ ÇEKİL hiç yok (son turda da)
            Assert.AreEqual(0, Baskin.GateTiles(B).Count);
        }

        [Test]
        public void ResultCard_Held_RowsAndTurn()
        {
            OpenDefense();
            FacilityDeskKit.Calm(B);
            for (int t = 0; t < 40 && B.Phase == "player"; t++)
            {
                Assert.IsTrue(Baskin.EndTurn(B), "EndTurn t" + B.Turn);
                FacilityDeskKit.Calm(B);
            }
            Assert.AreEqual("won", B.Phase);
            Invoke(source, "CheckRoomEnd");
            Assert.IsTrue(sim.RaidRoomsClosed, "son oda dosyalandı");
            Assert.IsTrue(Vm.Finished);
            Assert.IsTrue(Vm.Success);
            Assert.AreEqual("KANAT TUTULDU", Vm.ResultTitle);
            // Ek 5 (Ek5-S8 a): üç satır (terk edilen oda satırı yok); röle bu odada, ulaşılmış sayılır. Tur satırı yok (Ek5-V232)
            Assert.AreEqual(RaidResultText.Head(Vm.BlueprintShift), Vm.ResultHead);
            Assert.AreEqual(3, Vm.ResultRows.Length, "kartta üç satır");
            int max = sim.DefenseRelayHpFor(B.Params.Perks);
            Assert.AreEqual(("HEDEF", "Saha rölesi " + Baskin.RelayHp(B) + "/" + max), (Vm.ResultRows[0].Label, Vm.ResultRows[0].Value));
            Assert.AreEqual(("SİVİL", "0 kırıldı"), (Vm.ResultRows[1].Label, Vm.ResultRows[1].Value));
            Assert.AreEqual(("EKİP", "3/3 ayakta"), (Vm.ResultRows[2].Label, Vm.ResultRows[2].Value));
            Assert.IsFalse(Vm.ResultRows.Any(r => r.Label == "Terk edilen oda"));
            CollectionAssert.Contains(Vm.Log.Select(l => l.Text).ToList(), Loc.F("Savunma bitti: kanat tutuldu · {0} tur", sim.S.Raid.Reports.Last().Turns));
            DeskLoc.Instance.SetLanguage(DeskLang.En);
            Republish(source);
            Assert.AreEqual("WING HELD", Vm.ResultTitle);
            Assert.AreEqual(("TARGET", "Field relay " + Baskin.RelayHp(B) + "/" + max), (Vm.ResultRows[0].Label, Vm.ResultRows[0].Value));
        }

        [Test]
        public void ResultCard_RelayBroken_AfterTwoFallBacks()
        {
            // Ek 5: röle savunmanın tek odasında (içeri çekilmeden; ad tarihî)
            OpenDefense();
            var relay = FacilityDefenseRaidText.RelayAt(B).Value;
            var tek = Team(B, "tek");
            for (int hit = 0; hit < 4 && B.Phase == "player"; hit++)
            {
                FacilityDeskKit.Calm(B);
                var spot = FreeNeighbor(B, relay, true);
                Put(tek, spot.X, spot.Y);
                source.Select('T');
                source.Arm();
                Assert.IsTrue(source.Armed, "sabotaj kurulamadı");
                source.Use(new Vector2Int(relay.X, relay.Y));
                if (B.Phase != "player") break;
                FacilityDeskKit.Calm(B);
                Assert.IsTrue(Baskin.EndTurn(B));
            }
            Assert.AreEqual("lost", B.Phase, "röle kırıldı: savunma kaybedildi");
            Assert.IsTrue(sim.RaidRoomsClosed);
            Assert.IsTrue(Vm.Finished);
            Assert.IsFalse(Vm.Success);
            Assert.AreEqual("RÖLE KIRILDI", Vm.ResultTitle);
            Assert.AreEqual(RaidResultText.Head(Vm.BlueprintShift), Vm.ResultHead);
            Assert.AreEqual(("HEDEF", "Saha rölesi kırıldı"), (Vm.ResultRows[0].Label, Vm.ResultRows[0].Value));
            Assert.AreEqual(3, Vm.ResultRows.Length);
            Assert.AreEqual("thumb_relay", Vm.Targets[0].Thumb);
            Assert.IsTrue(Vm.Targets[0].Broken);
            Assert.AreEqual("KIRILDI", Vm.Targets[0].Stamp);
            CollectionAssert.Contains(Vm.Log.Select(l => l.Text).ToList(), "Savunma bitti: kanat düştü");
        }

        [Test]
        public void AttackBoard_MarkedDevice_Broken_TraceHover_Spotter_NoDefenceFields()
        {
            lang = DeskLoc.Instance.Lang;
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            root = new GameObject("İzli saldırı");
            root.SetActive(false);
            source = root.AddComponent<LiveRaidDataSource>();
            sim = FacilityDeskKit.New();
            Assert.IsTrue(sim.MarksOn, "iz alt bayrağı varsayılan açık");
            var next = sim.NextLiberationSector(sim.S.Liberation.CurrentRegion);
            // Ek 5 (Ek5-S9 a): donanım kanadın tek odasında (saldırı odası)
            var room = sim.FacilityPlan.Wing(next.Id).Single();
            Assert.IsTrue(room.DeviceAt.HasValue, "saldırı odasında donanım");
            var d = room.DeviceAt.Value;
            sim.Facility.Marks.Add(new FacilityMark { Room = room.Id, Kind = FacilityMarks.Device, X = d.X, Y = d.Y, Day = 0 });
            // Bir yıkık duvar izi (kepenk ve sandık nişi değil)
            Baskin.Pt? wall = null;
            for (int y = 0; y < Baskin.N && wall == null; y++)
                for (int x = 0; x < Baskin.N && wall == null; x++)
                {
                    var c = room.PlanCells(1, false)[y, x];
                    if (c.T == "wall" && !c.Shutter && !c.Crate) wall = new Baskin.Pt(x, y);
                }
            sim.Facility.Marks.Add(new FacilityMark { Room = room.Id, Kind = FacilityMarks.Wall, X = wall.Value.X, Y = wall.Value.Y, Day = 0 });
            FacilityDeskKit.StartFirst(sim);
            source.OpenFacilityForValidation(sim);
            Assert.IsFalse(Baskin.IsDefense(B));
            Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index);
            Assert.IsNull(Baskin.CellAt(B, d.X, d.Y).O, "iz donanımı kırık getirdi");
            Assert.AreEqual("floor", Baskin.CellAt(B, wall.Value.X, wall.Value.Y).T, "yıkık duvar zemin");
            var device = Vm.Targets.Single(t => t.Name == Loc.T(Baskin.ObjNames[room.Device]));
            Assert.IsTrue(device.Broken);
            Assert.AreEqual(Loc.T("KIRILDI"), device.Stamp);
            CollectionAssert.Contains(Vm.Log.Select(l => l.Text).ToList(), Loc.F("Gözcü · önceki baskından: {0}", Loc.F("{0} {1}", 1, "kırık donanım") + ", " + Loc.F("{0} {1}", 1, "yıkık duvar")));
            FacilityDeskKit.Calm(B);
            var occupant = Baskin.UnitAt(B, wall.Value.X, wall.Value.Y);
            if (occupant != null) { var free = FreeNeighbor(B, wall.Value, true); Put(occupant, free.X, free.Y); }
            var card = Card(source, new Vector2Int(wall.Value.X, wall.Value.Y));
            Assert.IsTrue(card.Rows.Any(r => r.Text == "Önceki baskından: yıkık duvar"), Rows(card));
            // Saldırıda savunma alanları boş: bugünkü HUD
            Assert.IsFalse(Vm.Defense || Vm.BlueprintDefense);
            Assert.IsNull(Vm.RetreatBody);
            Assert.IsNull(Vm.RulesDefense);
            Assert.AreEqual(Loc.T("Amaç: kasadan ikmal al"), Vm.Goal, "saldırı odasının amacı (ilk kanat ikmal)");
            Assert.IsTrue(Vm.TurnEvents == null || Vm.TurnEvents.All(e => e != "D"), "saldırıda dalga işareti yok");
        }
    }
}
