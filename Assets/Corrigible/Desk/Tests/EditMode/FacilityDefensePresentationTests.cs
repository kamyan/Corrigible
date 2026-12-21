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
    /// <c>LiveRaidDataSource.OpenFacilityForValidation</c> ile açılır. Şeridin dalga işaretleri (Core <c>DefenseWaves</c>), antet, amaç, barikat turu, dalga satırı, gözcü,
    /// geri çekilme metni, sonuç kartı (KANAT TUTULDU, İSTASYONLAR YIKILDI), telsiz istasyonlarının paneli ve hover'ı; izli saldırı tahtasında kırık donanım
    /// satırı ve iz hover'ı. Sayılar Core okuyucularından (P3'ün olası ayarı testleri bozmasın).
    /// <para>Ek 5 (Ek5-A7a, Ek5-S8 a): savunma tek oda (dizin 3, hedef odası); kapı karesi, İÇERİ ÇEKİL, onayı, oda terki ve terk gecikmesi yok. 20 Aralık 2026:
    /// tur sınırı ve saha rölesi yok; savunma dalgalar bitip makine kalmayınca kazanılır, üç istasyon da yıkılınca kaybedilir. Test adları tarihî.</para>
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
            Assert.AreEqual(B.Turn + Baskin.TurnsAhead + 1, Vm.TurnEvents.Length);
            for (int t = 1; t < Vm.TurnEvents.Length; t++)
            {
                bool wave = waves.Any(w => w.Arrive == t);
                Assert.AreEqual(wave ? FacilityDefenseRaidText.WaveGlyph : null, Vm.TurnEvents[t], "tur " + t);
            }
        }

        [Test]
        public void EntryRoom_WaveMarks_Heading_Goal_Barricade_Spotter()
        {
            OpenDefense();
            Assert.AreEqual(1, Vm.Turn);
            AssertWaveMarks();
            var waves = Baskin.DefenseWaves(B);
            Assert.AreEqual(sim.B.facilityDefenseWaves, waves.Count, "ilk odada bütün dalgalar");
            CollectionAssert.AreEqual(new[] { 2, 5, 8 }, waves.Select(w => w.Arrive).ToArray(), "dalgalar 2/5/8 (varsayılan denge)");
            Assert.AreEqual("D", Vm.TurnEvents[2]);
            Assert.IsTrue(Vm.BlueprintDefense && Vm.Defense, "konum verisi savunma");
            // Ek 5: savunmanın tek odası hedef odası; konum verisi tek pafta (Ek5-S54: pafta 1'in yerinde)
            Assert.AreEqual(1, Vm.BlueprintSheet);
            Assert.AreEqual(B.Room.Wing, Vm.BlueprintWing, "konum verisi: kanadın numarası");
            Assert.AreEqual(DeskText.Upper(B.Room.Name), Vm.Place, "konum verisi: oda");
            Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index);
            Assert.AreEqual(RoomType.Target, B.Room.Type);
            Assert.AreEqual("Amaç: 3 dalgayı durdur · istasyonları koru", Vm.Goal);
            // Barikat turu: makine yok; olay şeridinin tek haberi, tehdit değil
            Assert.IsTrue(Baskin.BarricadeTurn(B));
            Assert.IsFalse(B.Units.Any(u => u.Side == 'e' && !u.Dead), "barikat turunda makine yok");
            Assert.AreEqual("SAVUNMA · BARİKAT · makine yok", Vm.Events.Single().Text);
            Assert.IsTrue(Vm.Events[0].Calm);
            // Hedef verisi: yalnız dalga satırı (Core'un sayısıyla); istasyonlar kendi panelinde, geçit ve donanım satırı yok (savunmada etkisi yok)
            var w1 = waves.First();
            Assert.AreEqual(Loc.F("DALGA {0}/{1} · {2} makine · {3}. tur", 1, waves.Count, w1.Count, w1.Arrive), Vm.Targets.Single().Name);
            Assert.AreEqual(sim.DefenseWaveSize(B.Params.Tier), w1.Count, "dalga büyüklüğü Core'dan");
            Assert.AreEqual(0, Vm.Targets[0].Max, "dalga satırı can taşımaz");
            // Gözcü
            var log = Vm.Log.Select(l => l.Text).ToList();
            CollectionAssert.Contains(log, Loc.F("Gözcü · barikat turu · dalga {0}: {1}. tur, {2} makine, giriş kapısı", 1, w1.Arrive, w1.Count));
            // Düğme ve onay metinleri (dengeden). Ek 5 (Ek5-S8 a): İÇERİ ÇEKİL yok
            Assert.AreEqual(0, Baskin.GateTiles(B).Count, "savunmada kapı karesi yok");
            Assert.AreEqual(Loc.F("Savunma kaybedilir: kanat düşer, güven −{0}. Yerde yatanlar ölür.", FallTrust), Vm.RetreatBody);
            Assert.AreEqual(3, Vm.RulesDefense.Split('\n').Length, "kurallar kartında üç satırlık savunma bölümü (içeri çekilme satırı yok)");
            StringAssert.Contains("Dalgalar biter, makine kalmazsa kanat tutulur.", Vm.RulesDefense);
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
            Assert.AreEqual(Loc.F("Amaç: {0} dalgayı durdur · istasyonları koru", 3), Vm.Goal);
            StringAssert.DoesNotContain("Amaç", Vm.Goal, "çevrilmiş");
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
            AssertWaveMarks();
            Assert.AreEqual(2, System.Array.IndexOf(Vm.TurnEvents, "D"), "dalga gecikmesi yok");
            Assert.AreEqual(Loc.F("Savunma kaybedilir: kanat düşer, güven −{0}. Yerde yatanlar ölür.", FallTrust), Vm.RetreatBody);
            Assert.IsFalse(Vm.Log.Any(l => l.Text.StartsWith("Oda terk edildi")), "oda terki satırı yok");
        }

        /// <summary>Telsiz istasyonları: panelin verisi (üç istasyon, canı Core'dan), karenin kartı, gözcü satırı ve kurallar kartındaki kaybetme kuralı.</summary>
        [Test]
        public void Stations_PanelData_Hover_Spotter()
        {
            // Ek 5: savunmanın tek odası hedef odasıdır (içeri çekilmeden)
            OpenDefense();
            Assert.AreEqual(RoomType.Target, B.Room.Type);
            Assert.AreEqual(0, Baskin.GateTiles(B).Count, "hedef odasında geçit yok");
            var stations = Baskin.Stations(B);
            Assert.AreEqual(3, stations.Count);
            int hp = sim.DefenseStationHpFor(B.Params.Perks);
            CollectionAssert.AreEqual(stations.Select(s => (hp, hp, FacilityRaidText.Cell(FacilityMaps.AttackIndex, s.X, s.Y), false)), Vm.Stations.Select(s => (s.Hp, s.Max, s.Cell, s.Broken)), "canı Core'dan");
            Assert.IsFalse(Vm.Targets.Any(t => t.Thumb == "thumb_relay"), "hedef verisinde istasyon satırı yok");
            foreach (var s in stations)
            {
                var card = Card(source, new Vector2Int(s.X, s.Y));
                Assert.AreEqual(("Telsiz istasyonu", "thumb_relay", RaidInspectTone.Station, hp, hp), (card.Title, card.Thumb, card.Tone, card.Hp, card.Max));
                Assert.IsTrue(card.Rows.Any(r => r.Text == Loc.F("yıkılırsa GÜVEN −{0}", sim.StationTrustCost(B.Params))), Rows(card));
                Assert.IsTrue(card.Rows.Any(r => r.Text == "üçü de yıkılırsa baskın kaybedilir"), Rows(card));
            }
            StringAssert.Contains("Savunma · istasyonlar: üçü de yıkılırsa", Vm.RulesDefense);
            string spotter = Vm.Log.Select(l => l.Text).Single(l => l.StartsWith("Gözcü · telsiz istasyonları: "));
            foreach (var s in stations) StringAssert.Contains(FacilityRaidText.Cell(FacilityMaps.AttackIndex, s.X, s.Y), spotter);
            Assert.AreEqual(Loc.F("Savunma kaybedilir: kanat düşer, güven −{0}. Yerde yatanlar ölür.", FallTrust), Vm.RetreatBody);
        }

        /// <summary>Herkes oynadıysa EMRİ İLET hiçbir turda sormaz: son tur ve onayı yok (20 Aralık 2026).</summary>
        [Test]
        public void EndTurn_NeverAsksAboutTheClock()
        {
            OpenDefense();
            FacilityDeskKit.Calm(B);
            B.Turn = 30;
            foreach (var u in B.Units) u.Moved = u.Acted = true;
            Republish(source);
            source.EndTurn();
            Assert.IsFalse(Vm.EndConfirm, "sormadan biter");
            Assert.AreNotEqual("player", B.Phase);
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
            // Ek 5 (Ek5-S8 a): üç satır (terk edilen oda satırı yok). Tur satırı yok (Ek5-V232)
            Assert.AreEqual(RaidResultText.Head(Vm.BlueprintShift), Vm.ResultHead);
            Assert.AreEqual(3, Vm.ResultRows.Length, "kartta üç satır");
            Assert.AreEqual(("DALGA", "3/3"), (Vm.ResultRows[0].Label, Vm.ResultRows[0].Value));
            Assert.AreEqual(("İSTASYON", "3/3 ayakta"), (Vm.ResultRows[1].Label, Vm.ResultRows[1].Value));
            Assert.AreEqual(("EKİP", "3/3 ayakta"), (Vm.ResultRows[2].Label, Vm.ResultRows[2].Value));
            Assert.IsFalse(Vm.ResultRows.Any(r => r.Label == "Terk edilen oda"));
            CollectionAssert.Contains(Vm.Log.Select(l => l.Text).ToList(), Loc.F("Savunma bitti: kanat tutuldu · {0} tur", sim.S.Raid.Reports.Last().Turns));
            DeskLoc.Instance.SetLanguage(DeskLang.En);
            Republish(source);
            Assert.AreEqual("WING HELD", Vm.ResultTitle);
            Assert.AreEqual((Loc.T("DALGA"), "3/3"), (Vm.ResultRows[0].Label, Vm.ResultRows[0].Value));
        }

        /// <summary>Üçüncü istasyonu da makine yıkar: savunma o an kaybedilir, kartın damgası İSTASYONLAR YIKILDI.</summary>
        [Test]
        public void ResultCard_AllStationsDown()
        {
            OpenDefense();
            FacilityDeskKit.Calm(B);
            var stations = Baskin.Stations(B);
            foreach (var s in stations.Take(2)) Baskin.CellAt(B, s.X, s.Y).O = null;   // kurulum: ikisi yıkılmış, sonuncunun bir canı kalmış
            var last = stations[2];
            last.O.Hp = 1;
            var spot = FreeNeighbor(B, new Baskin.Pt(last.X, last.Y), true);
            var robot = FacilityGearTestKit.AddMachine(B, "bakim", spot.X, spot.Y);
            robot.Order = 1;
            robot.Intent = new Baskin.Intent { Kind = "melee", Dir = System.Array.FindIndex(Baskin.Dirs, d => spot.X + d[0] == last.X && spot.Y + d[1] == last.Y) };
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual("lost", B.Phase, "istasyonların hepsi yıkıldı: savunma kaybedildi");
            Invoke(source, "CheckRoomEnd");
            Assert.IsTrue(sim.RaidRoomsClosed);
            Assert.IsTrue(Vm.Finished);
            Assert.IsFalse(Vm.Success);
            Assert.AreEqual("İSTASYONLAR YIKILDI", Vm.ResultTitle);
            Assert.AreEqual(RaidResultText.Head(Vm.BlueprintShift), Vm.ResultHead);
            CollectionAssert.AreEqual(new[] { ("DALGA", "0/3"), ("İSTASYON", "0/3 ayakta"), ("EKİP", "3/3 ayakta") }, Vm.ResultRows.Select(r => (r.Label, r.Value)));
            Assert.AreEqual(3, Vm.Stations.Length, "panel yıkılanları da gösterir");
            Assert.IsTrue(Vm.Stations.All(s => s.Broken && s.Max > 0));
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
