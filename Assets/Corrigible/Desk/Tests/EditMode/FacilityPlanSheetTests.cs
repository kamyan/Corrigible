using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis aşama 5 (Docs/TESIS-BASKINLARI-TASARIMI.md §7.1): görev fişinin yanındaki bina planının paftaları. Kurucu yalnız tesis
    /// odasının planını okur (robot, niyet, uyanma yok; baskın tohumundan bağımsız; RNG çekmez), bilinen oda çizilir, bilinmeyende
    /// PLAN YOK; simülasyon ya da bölge yokken veri yok. Sahne: SiginakHud'da kadro raporunun altında, fişe bağlı.
    /// Rev6 3.11 (K23, S31): pafta 380 × 340 (215 px çizim), bilinen paftada A–H / 1–8 kenar adları (baskın tahtasıyla aynı), lejant
    /// (planın karelerinden, öncelik sırasıyla, en çok <see cref="FacilityPlanBuilder.LegendMax"/>) ve kutulu durum satırı; bilinmeyende
    /// dönük PLAN YOK damgası ve "dinleme bekleniyor". Bütün pafta yazıları ≥ 14 px ve antet sütununa en çok iki satırla sığar.
    /// Ek 5 (Ek5-A7b, Ek5-S54): kanadın tek odası saldırı odasıdır; kanat başına tek pafta (numara 1, başlık "PAFTA · HEDEF"),
    /// sahnenin üç yaprağından ilki dolar. Savunma tek oda (Ek5-S8 a): terk notu yok.
    /// </summary>
    public class FacilityPlanSheetTests
    {
        static readonly string[] Forbidden = { "machine", "robot", "intent", "spawn", "wake", "enemy", "unit", "foe", "seed" };

        [TearDown]
        public void RestoreTurkish() => Loc.SetLanguage(Loc.Turkish);

        static string Region(Simulation sim) => sim.S.Liberation.CurrentRegion;

        [Test]
        public void NoSimOrRegion_NoPlanData()
        {
            Assert.IsNull(FacilityPlanBuilder.Build(FacilityDeskKit.New(), null));
            Assert.IsNull(FacilityPlanBuilder.Build(null, "weu"));
        }

        [Test]
        public void NothingKnown_OneSheetWithPlanYok()
        {
            var sim = FacilityDeskKit.New();
            Assert.AreEqual(0, sim.Facility.Known.Count, "harekât başında bilinen oda yok");
            var d = FacilityPlanBuilder.Build(sim, Region(sim));
            Assert.IsNotNull(d);
            var next = sim.NextLiberationSector(Region(sim));
            Assert.AreEqual(next.Id, d.SectorId);
            Assert.AreEqual(next.Index + 1, d.Wing);
            Assert.IsTrue(d.Front);
            // Ek 5 (Ek5-S54): kanadın tek odası saldırı odası; tek pafta
            var room = sim.FacilityPlan.Room(next.Id, FacilityMaps.AttackIndex);
            Assert.IsNotNull(room, "saldırı odası");
            Assert.AreEqual(1, d.Sheets.Count, "kanat başına tek pafta");
            var s = d.Sheets[0];
            Assert.AreEqual(room.Id, s.RoomId);
            Assert.AreEqual(1, s.Index, "tek paftanın numarası 1");
            Assert.IsFalse(s.Known);
            Assert.AreEqual("PLAN YOK", s.Stamp);
            Assert.AreEqual(Loc.F("PAFTA · {0}", FacilityPlanBuilder.TypeWord), s.Title);
            Assert.AreEqual("PAFTA · HEDEF", s.Title, "başlıkta pafta sayısı yok (\"PAFTA 1/1\" değil)");
            Assert.AreEqual("PAFTA · PLAN YOK", s.HoverTitle);
            Assert.IsEmpty(s.Tiles, "bilinmeyen odada çizim yok");
            Assert.IsEmpty(s.Marks);
            Assert.IsNull(s.Caption, "oda adı bilinmez (türünü ele verir)");
            Assert.IsNull(s.Note);
            // Rev6 3.11 (S31): bilinmeyen paftada lejant yok, durum "dinleme bekleniyor"
            Assert.IsEmpty(s.Legend, "bilinmeyen paftada lejant yok");
            Assert.AreEqual(Loc.T("dinleme bekleniyor"), s.Status);
            StringAssert.DoesNotContain(room.Name, s.HoverTitle + s.HoverLine);
            // Ek 5 (Ek5-A7b düzeltme): evrak sıradaki kanadın tek odasını açar (Core LearnFacilityPapers); satırda "giriş planı" yok
            StringAssert.Contains("sıradaki kanadın planı evraktan çıkar", s.HoverLine);
            StringAssert.DoesNotContain("giriş planı", s.HoverLine);
        }

        [Test]
        public void TapeKnowsTheAttackRoom_TheSheetIsDrawn()
        {
            // Bölge olayları kapalı: pafta odanın satır dökümüyle bire bir karşılaştırılır (sürüm 15'te şartsız giriş odasıyla yapılırdı)
            var bal = FacilityDeskKit.Bal();
            bal.liberationRegionEvents = false;
            var sim = Simulation.NewGame(79, bal);
            string sector = FacilityDeskKit.StartFirst(sim);
            var B = sim.OpenRaidRoom();
            FacilityDeskKit.PlayRoom(B);
            Assert.IsTrue(sim.AdvanceRaidRoom(sim.RaidRoomReport(B)).Ok);
            var room = sim.FacilityPlan.Room(sector, FacilityMaps.AttackIndex);
            Assert.IsTrue(sim.FacilityKnown(room.Id), "teyp: girilen oda bilinir");

            var d = FacilityPlanBuilder.Build(sim, Region(sim));
            Assert.AreEqual(sector, d.SectorId, "baskın sürerken de aynı kanat");
            CollectionAssert.AreEqual(new[] { true }, d.Sheets.Select(s => s.Known), "tek pafta, çizili");
            var first = d.Sheets[0];
            Assert.IsNull(first.Stamp);
            Assert.AreEqual(64, first.Tiles.Count);
            Assert.AreEqual(room.Name, first.Caption);
            Assert.IsFalse(first.NoteIsEvent, "bölge olayları kapalı: şart yok");
            Assert.IsNull(first.Note, "şartsız odada antet notu yok (donanım kalktı)");
            Assert.AreEqual("PAFTA · " + DeskText.Upper(room.Name), first.HoverTitle);
            // Rev6 3.11 (S31): bilinen paftada durum "plan biliniyor"; lejant en çok LegendMax satır
            Assert.AreEqual(Loc.T("plan biliniyor"), first.Status);
            Assert.LessOrEqual(first.Legend.Count, FacilityPlanBuilder.LegendMax);
            bool anyMark = first.Tiles.Any(t => t.Item == PlanItem.Target || t.Item == PlanItem.Copy || t.Item == PlanItem.Cooler || t.Item == PlanItem.Civilian
                || t.Ground == PlanGround.Cable || t.Ground == PlanGround.Shutter || t.Vent != 0);
            Assert.AreEqual(anyMark, first.Legend.Count > 0, "lejant planda işaret varsa dolu");

            // Planın kendisi: kareler satır dökümüyle bire bir (tahtayla aynı yön: y = 0 kuzey)
            foreach (var t in first.Tiles)
            {
                char ch = room.Rows[t.Y][t.X];
                Assert.AreEqual(ch == '#' ? PlanGround.Wall : ch == '~' ? PlanGround.Cable : ch == '=' ? PlanGround.Shutter : PlanGround.Floor, t.Ground, $"{ch} @ {t.X},{t.Y}");
                Assert.AreEqual(ch == 'E' ? 1 : 0, t.Door, $"{ch} @ {t.X},{t.Y}");
                Assert.AreEqual(ch == 'o', t.Vent != 0, $"{ch} @ {t.X},{t.Y}");
                var expected = ch switch
                {
                    'C' => PlanItem.Target,
                    'S' => PlanItem.Civilian, 'K' => PlanItem.Cooler, 'U' => PlanItem.Copy, _ => PlanItem.None,
                };
                Assert.AreEqual(expected, t.Item, $"{ch} @ {t.X},{t.Y}");
            }
            Assert.IsTrue(first.Tiles.Any(t => t.Door == 1), "giriş kapısı");
            Assert.IsFalse(first.Tiles.Any(t => t.Door > 1), "odanın tek kapısı var");
            Assert.IsTrue(first.Tiles.Any(t => t.Item == PlanItem.Target), "saldırı odasında hedef");
            StringAssert.DoesNotContain(Loc.T("İleri geçit"), first.HoverLine);
        }

        [Test]
        public void Data_HasNoRobotFields_AndIgnoresTheRaidSeed()
        {
            // Model sınıflarında robot, niyet, uyanma ya da tohum alanı yok
            foreach (var type in new[] { typeof(FacilityPlanData), typeof(FacilityPlanSheetData), typeof(PlanTile), typeof(PlanMark), typeof(PlanLegendEntry) })
                foreach (var f in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    foreach (var word in Forbidden)
                        Assert.IsFalse(f.Name.ToLowerInvariant().Contains(word), type.Name + "." + f.Name);
            // Tesis aşama 11: önceki baskından kalan engel (tel, kalas) ve hurda planın nesnesidir (kalıcı tahta)
            CollectionAssert.AreEquivalent(new[] { "None", "Target", "Copy", "Cooler", "Civilian", "Debris", "Tank", "Arm", "Barrier", "Scrap" },
                System.Enum.GetNames(typeof(PlanItem)), "planın nesneleri sabit nesneler ve izlerin engelleridir");

            var a = FacilityDeskKit.New();
            var b = FacilityDeskKit.New();
            b.S.Rng.Next(); b.S.Rng.Next(); b.S.Rng.Next();
            foreach (var sim in new[] { a, b })
            {
                var next = sim.NextLiberationSector(Region(sim));
                foreach (var room in sim.FacilityPlan.Wing(next.Id)) sim.Facility.Known.Add(room.Id);
            }
            string before = Dump(FacilityPlanBuilder.Build(a, Region(a)));
            FacilityDeskKit.StartFirst(a);
            FacilityDeskKit.StartFirst(b);
            Assert.AreNotEqual(a.S.Raid.Params.Seed, b.S.Raid.Params.Seed, "iki ayrı baskın tohumu");
            string da = Dump(FacilityPlanBuilder.Build(a, Region(a))), db = Dump(FacilityPlanBuilder.Build(b, Region(b)));
            Assert.AreEqual(da, db, "plan baskın tohumundan bağımsız");
            Assert.AreEqual(before, da, "baskın emri planı değiştirmez");
            StringAssert.DoesNotContain("PLAN YOK", da);
        }

        /// <summary>
        /// Tesis aşama 10 (K41): yapısal önlemler kırmızı kalemle. Çift cidar ve koku yayıcı işaretleri planın kaplamasıyla birebir
        /// (<c>Simulation.FacilityPlanCells</c> = emirdeki tahta); kademe 0'da hiçbiri; Ek 5 (Ek5-S56): tek oda (saldırı odası) kademe 1'den
        /// çift cidar alır (sürüm 15'te hedef odası yalnız 2. kademede); yayıcı kademe kadar. Çizimin Counter katmanı yalnız işaret varken
        /// dolu; hover kırmızı kalemi söyler; bilinmeyen paftada yok.
        /// </summary>
        [Test]
        public void Counters_RedPen_FollowTheLevel_MatchThePlanCells()
        {
            foreach (int level in new[] { 0, 1, 2 })
            {
                var sim = FacilityDeskKit.New();
                sim.Facility.Counter.Clear();
                sim.Facility.Counter.AddRange(new[] { 0, level, 0, 0, level, 0 });
                var next = sim.NextLiberationSector(Region(sim));
                var room = sim.FacilityPlan.Room(next.Id, FacilityMaps.AttackIndex);
                var d = FacilityPlanBuilder.Build(sim, Region(sim));
                Assert.AreEqual(1, d.Sheets.Count);
                Assert.IsFalse(d.Sheets[0].Known);
                Assert.IsEmpty(d.Sheets[0].Counters, "bilinmeyen paftada kalem yok");
                sim.Facility.Known.Add(room.Id);
                var s = FacilityPlanBuilder.Build(sim, Region(sim)).Sheets[0];
                var cells = sim.FacilityPlanCells(room);
                var walls = new List<(int, int)>();
                var emitters = new List<(int, int)>();
                for (int y = 0; y < Baskin.N; y++)
                    for (int x = 0; x < Baskin.N; x++)
                    {
                        if (cells[y, x].T == "wall" && cells[y, x].Double) walls.Add((x, y));
                        if (cells[y, x].O?.K == "yayici") emitters.Add((x, y));
                    }
                CollectionAssert.AreEquivalent(walls, s.Counters.Where(m => m.Kind == "cidar").Select(m => (m.X, m.Y)), room.Id + " çift cidar");
                CollectionAssert.AreEquivalent(emitters, s.Counters.Where(m => m.Kind == "yayici").Select(m => (m.X, m.Y)), room.Id + " yayıcı");
                Assert.AreEqual(level, emitters.Count, room.Id + ": yayıcı kademe kadar");
                Assert.AreEqual(level >= 1, walls.Count > 0, room.Id + ": saldırı odasında çift cidar kademe 1'den (Ek5-S56)");
                Assert.IsFalse(s.Tiles.Any(t => t.Item != PlanItem.None && emitters.Contains((t.X, t.Y))), "yayıcı nesne katmanında değil");
                var sketch = FacilityPlanSketch.Draw(s, 22);
                Assert.AreEqual(s.Counters.Count > 0, sketch.Counter.Count > 0, "Counter katmanı yalnız kalem varken");
                Assert.AreEqual(walls.Count > 0, s.HoverLine.Contains("Önlem (kırmızı kalem): Çift cidar"), s.HoverLine);
                Assert.AreEqual(emitters.Count > 0, s.HoverLine.Contains("Önlem (kırmızı kalem): Koku yayıcı"), s.HoverLine);
            }
            // Bilinmeyen pafta: çerçeve, kalem yok
            var unknown = FacilityPlanSketch.Draw(new FacilityPlanSheetData { Index = 1, Known = false, Stamp = "PLAN YOK" }, 22);
            Assert.IsEmpty(unknown.Counter);
            // Alt bayrak kapalı: kaplama ve kalem yok
            var bal = FacilityDeskKit.Bal();
            bal.facilityCountermeasures = false;
            var off = Simulation.NewGame(79, bal);
            off.Facility.Counter.AddRange(new[] { 0, 2, 0, 0, 2, 0 });
            var w = off.FacilityPlan.Wing(off.NextLiberationSector(Region(off)).Id);
            foreach (var r in w) off.Facility.Known.Add(r.Id);
            Assert.IsTrue(FacilityPlanBuilder.Build(off, Region(off)).Sheets.All(x => x.Counters.Count == 0), "alt bayrak kapalı");
        }

        /// <summary>
        /// Tesis aşama 11 (§8.4, K39-6): kuşatma kipinde pafta savunulan (alınmış) kanadındır; izler planın kareleriyle birebir
        /// (<c>Simulation.FacilityPlanCells</c> izleri uygular): yıkık duvar karesi zemin ve mürekkep katmanında moloz taraması, tel plan
        /// nesnesi (Barrier); hover "İz: …" ve YZ onarımı. Ek 5 (Ek5-S8 a): savunma tek oda, oda terk edilmez: terk notu yazılmaz, savunmadan
        /// sonra pafta yine planın kareleriyle (raporla güncellenen izlerle) birebir. İz alt bayrağı kapalıyken iz yok.
        /// </summary>
        [Test]
        public void Traces_MatchThePlanCells_DefendedWing_NoAbandonNote()
        {
            var (sim, sector) = FacilitySiegeDeskKit.NewSieged();
            var room = sim.FacilityPlan.Room(sector.Id, FacilityMaps.AttackIndex);
            Assert.IsNotNull(room, "saldırı odası");
            // Kurulum (kayda girmez): saldırı odasına bir yıkık duvar ve bir tel izi
            var cells = sim.FacilityPlanCells(room);
            (int x, int y) wall = (-1, -1);
            for (int y = 0; y < Baskin.N && wall.x < 0; y++)
                for (int x = 1; x < Baskin.N - 1 && wall.x < 0; x++)
                    if (cells[y, x].T == "wall" && !cells[y, x].Shutter) wall = (x, y);
            Assert.GreaterOrEqual(wall.x, 0, "duvar karesi");
            sim.Facility.Marks.Add(new FacilityMark { Room = room.Id, Kind = FacilityMarks.Wall, X = wall.x, Y = wall.y, Day = sim.S.Day });
            FacilityMark wire = null;
            for (int y = 0; y < Baskin.N && wire == null; y++)
                for (int x = 0; x < Baskin.N && wire == null; x++)
                {
                    if (cells[y, x].T != "floor" || cells[y, x].O != null || cells[y, x].Door != 0 || cells[y, x].Vent != 0) continue;
                    var m = new FacilityMark { Room = room.Id, Kind = FacilityMarks.Wire, X = x, Y = y, Hp = 2, Max = 3, Day = sim.S.Day };
                    sim.Facility.Marks.Add(m);
                    if (sim.FacilityPlanCells(room)[y, x].O?.K == FacilityMarks.Wire) wire = m;
                    else sim.Facility.Marks.Remove(m);
                }
            Assert.IsNotNull(wire, "tel izi uygulanabilir bir kare");
            sim.Facility.Repairs.Add(new FacilityMark { Room = room.Id, Kind = FacilityMarks.Wall, X = 0, Y = 0, Day = sim.S.Day - 1 });

            var d = FacilityPlanBuilder.Build(sim, sector.Region);
            Assert.AreEqual(sector.Id, d.SectorId, "kuşatma kipinde savunulan kanadın paftası");
            Assert.IsTrue(d.Front);
            Assert.AreEqual(1, d.Sheets.Count, "tek pafta");
            var s = d.Sheets[0];
            Assert.IsTrue(s.Known, room.Id + ": oynanan oda bilinir");
            TracesMatch(sim, room, s);
            Assert.IsFalse(s.HoverLine.Contains(FacilityDefenseText.PlanAbandonNote), room.Id + ": terk notu yok (Ek5-S8 a)");
            StringAssert.Contains(Loc.F("İz: {0}", Loc.F("{0} {1}", 1, Loc.T("yıkık duvar"))), s.HoverLine);
            StringAssert.Contains(Loc.F("{0} {1} ({2} can)", 1, Loc.T("tel"), 2), s.HoverLine);
            StringAssert.Contains(Loc.F("YZ onardı · V.{0:000}", sim.S.Day), s.HoverLine);

            // Savunma tutulur (tek oda, terk yok); savunulan kanadın paftası (sektör yüklemesi) yine planın kareleriyle birebir
            FacilitySiegeDeskKit.Defend(sim);
            FacilitySiegeDeskKit.PlayDefense(sim);
            Assert.IsTrue(sim.S.RaidLog.Last().Success, "savunma tutuldu");
            Assert.IsTrue(sim.FacilityMarksOf(room.Id).Any(m => m.Kind == FacilityMarks.Wall && m.X == wall.x && m.Y == wall.y),
                "oda terk edilmez: yıkık duvar izi kalır");
            var after = FacilityPlanBuilder.Build(sim, sector.Region, sector.Id);
            Assert.AreEqual(sector.Id, after.SectorId);
            Assert.AreEqual(1, after.Sheets.Count);
            TracesMatch(sim, room, after.Sheets[0]);
            Assert.IsFalse(after.Sheets[0].HoverLine.Contains(FacilityDefenseText.PlanAbandonNote), after.Sheets[0].HoverLine);

            // Alt bayrak kapalı: aynı iz kurulumu planda görünmez
            var (off, offSector) = FacilitySiegeDeskKit.NewSieged(tune: b => b.facilityMarks = false);
            var offRoom = off.FacilityPlan.Room(offSector.Id, FacilityMaps.AttackIndex);
            off.Facility.Marks.Add(new FacilityMark { Room = offRoom.Id, Kind = FacilityMarks.Wall, X = wall.x, Y = wall.y });
            Assert.IsTrue(FacilityPlanBuilder.Build(off, offSector.Region).Sheets.All(x => x.Traces.Count == 0), "iz alt bayrağı kapalı");
        }

        /// <summary>Paftanın izleri odanın planına uygulanmış izlerle birebir (tür, kare, can; yıkık duvar zemin, tel engel); mürekkep izi.</summary>
        static void TracesMatch(Simulation sim, FacilityRoom room, FacilityPlanSheetData s)
        {
            var plan = sim.FacilityPlanCells(room);
            foreach (var m in sim.FacilityMarksOf(room.Id))
            {
                var t = s.Traces.SingleOrDefault(x => x.Kind == m.Kind && x.X == m.X && x.Y == m.Y);
                Assert.IsNotNull(t, room.Id + " " + m.Kind);
                var tile = s.Tiles.Single(x => x.X == m.X && x.Y == m.Y);
                if (m.Kind == FacilityMarks.Wall) Assert.AreEqual(PlanGround.Floor, tile.Ground, "yıkık duvar planda zemin");
                if (m.Kind == FacilityMarks.Wire) { Assert.AreEqual(PlanItem.Barrier, tile.Item); Assert.AreEqual(m.Hp, t.Hp); }
                Assert.AreEqual(plan[m.Y, m.X].T, tile.Ground == PlanGround.Floor ? "floor" : plan[m.Y, m.X].T);
            }
            Assert.AreEqual(sim.FacilityMarksOf(room.Id).Count, s.Traces.Count, room.Id + ": izler = uygulanan izler");
            var sketch = FacilityPlanSketch.Draw(s, 22);
            Assert.AreEqual(s.Traces.Any(m => !FacilityMarks.IsObjectKind(m.Kind)), sketch.Traces.Count > 0, room.Id + ": mürekkep izi");
        }

        [Test]
        public void Builder_IsAPureRead()
        {
            var sim = FacilityDeskKit.New();
            var next = sim.NextLiberationSector(Region(sim));
            sim.Facility.Known.Add(sim.FacilityPlan.Room(next.Id, FacilityMaps.AttackIndex).Id);
            uint rng = sim.S.Rng.State;
            int commands = sim.Record.commands.Count;
            string lib = JsonUtility.ToJson(sim.S.Liberation);
            foreach (var r in sim.S.Liberation.Regions) FacilityPlanBuilder.Build(sim, r.Id);
            Assert.AreEqual(rng, sim.S.Rng.State, "RNG çekilmez");
            Assert.AreEqual(commands, sim.Record.commands.Count, "komut yazılmaz");
            Assert.AreEqual(lib, JsonUtility.ToJson(sim.S.Liberation), "durum yazılmaz");
        }

        [Test]
        public void Events_PartsFollowTheTier_AndTurnOffWithRegionEvents()
        {
            foreach (bool events in new[] { true, false })
            {
                var bal = FacilityDeskKit.Bal();
                bal.liberationRegionEvents = events;
                var sim = Simulation.NewGame(79, bal);
                var next = sim.NextLiberationSector(Region(sim));
                var wing = sim.FacilityPlan.Wing(next.Id);
                foreach (var room in wing) sim.Facility.Known.Add(room.Id);
                var d = FacilityPlanBuilder.Build(sim, Region(sim));
                Assert.AreEqual(1, d.Sheets.Count, "tek pafta (Ek5-S54)");
                for (int i = 0; i < d.Sheets.Count; i++)
                {
                    var room = sim.FacilityPlan.Room(d.Sheets[i].RoomId);
                    var s = d.Sheets[i];
                    bool on = events && room.Event != null;
                    Assert.AreEqual(on ? room.PartsAt(sim.Tier).Count() : 0, s.Marks.Count, room.Id);
                    Assert.AreEqual(on, s.NoteIsEvent, room.Id);
                    if (on) Assert.AreEqual(Loc.T(Baskin.RegionEvents[room.Event].Name), s.Note, room.Id);
                    var cells = sim.FacilityPlanCells(room);
                    foreach (var t in s.Tiles)
                        Assert.AreEqual(cells[t.Y, t.X].T == "wall", t.Ground == PlanGround.Wall || t.Ground == PlanGround.Shutter, room.Id + " duvar " + t.X + "," + t.Y);
                }
                Assert.IsTrue(wing.Any(r => r.Event != null), "karargâhın kanadında şartlı oda var (Ek 5: saldırı odası)");
            }
        }

        [Test]
        public void InfoSlipRegion_ShowsItsNextWingOnlyWhenARoomIsKnown()
        {
            var sim = FacilityDeskKit.New();
            string other = sim.S.Liberation.Regions.Select(r => r.Id).First(id => id != Region(sim));
            Assert.IsNull(FacilityPlanBuilder.Build(sim, other), "cephe dışında hiçbir odası bilinmeyen kanat: boş pafta haritayı örtmez");
            sim.Facility.Known.Add(sim.FacilityPlan.Room(sim.NextLiberationSector(other).Id, FacilityMaps.AttackIndex).Id);
            var d = FacilityPlanBuilder.Build(sim, other);
            Assert.IsNotNull(d);
            Assert.IsFalse(d.Front, "cephe dışı: bilgi fişi");
            Assert.AreEqual(sim.NextLiberationSector(other).Id, d.SectorId);
            CollectionAssert.AreEqual(new[] { true }, d.Sheets.Select(s => s.Known), "tek pafta (saldırı odası) bilinir");
        }

        [Test]
        public void Sketch_UnknownIsAFrame_KnownDrawsTheLayers()
        {
            var unknown = FacilityPlanSketch.Draw(new FacilityPlanSheetData { Index = 1, Known = false, Stamp = "PLAN YOK" }, 22);
            Assert.AreEqual(1, unknown.Lines.Count, "yalnız dış çerçeve");
            Assert.AreEqual(5, unknown.Lines[0].Count);
            Assert.IsEmpty(unknown.Grid); Assert.IsEmpty(unknown.Walls); Assert.IsEmpty(unknown.Links); Assert.IsEmpty(unknown.Areas); Assert.IsEmpty(unknown.Parts);

            var bal = FacilityDeskKit.Bal();
            var sim = Simulation.NewGame(79, bal);
            var sheets = new List<FacilityPlanSheetData>();
            foreach (var r in sim.S.Liberation.Regions)
                for (int w = 0; w < 3; w++)
                {
                    var wing = sim.FacilityPlan.Wing(r.Sectors[w].Id);
                    foreach (var room in wing) if (!sim.Facility.Known.Contains(room.Id)) sim.Facility.Known.Add(room.Id);
                }
            foreach (var r in sim.S.Liberation.Regions) sheets.AddRange(FacilityPlanBuilder.Build(sim, r.Id).Sheets);
            Assert.AreEqual(sim.S.Liberation.Regions.Count, sheets.Count, "her bölgenin sıradaki kanadı, tek pafta (Ek5-S54)");
            foreach (var s in sheets)
            {
                var k = FacilityPlanSketch.Draw(s, 22);
                Assert.AreEqual(14, k.Grid.Count, "7 + 7 iç ızgara çizgisi");
                int wallTiles = s.Tiles.Count(t => t.Ground == PlanGround.Wall);
                // Ek 4 · E3 4e (kls.js paftaPlan "wall"): duvar karesi başına bir parça, iki ucu 2 px içeride (dolu kare; kalınlığı kare − 4)
                Assert.AreEqual(wallTiles, k.Walls.Count, s.RoomId + ": duvar karesi başına bir parça");
                Assert.AreEqual(wallTiles * (22f - 2 * FacilityPlanSketch.WallInset), k.Walls.Sum(p => p[1].x - p[0].x), 0.01f, s.RoomId + ": duvar kareleri 2 px içeride");
                Assert.AreEqual(s.Tiles.Count(t => t.Vent != 0) / 2, k.Links.Count, "menfez çifti bir bağ");
                foreach (var path in k.Grid.Concat(k.Walls).Concat(k.Lines).Concat(k.Areas).Concat(k.Parts).SelectMany(p => p))
                {
                    Assert.GreaterOrEqual(path.x, -0.01f); Assert.LessOrEqual(path.x, 176.01f);
                    Assert.GreaterOrEqual(path.y, -0.01f); Assert.LessOrEqual(path.y, 176.01f);
                }
                if (s.Marks.Count > 0) Assert.IsTrue(k.Parts.Count + k.Areas.Count > 0, s.RoomId + ": şart çizildi");
                // Kapının kenarı: giriş bir kenarda (sürüm 10: oda döndürülebilir); odanın tek kapısı var
                var entry = s.Tiles.Where(t => t.Door == 1).ToList();
                int ee = k.EdgeOf(1);
                Assert.IsTrue(ee >= 0 && entry.All(t => ee == 0 ? t.Y == 0 : ee == 1 ? t.X == 7 : ee == 2 ? t.Y == 7 : t.X == 0), s.RoomId + ": giriş kenarı " + ee);
                Assert.IsFalse(s.Tiles.Any(t => t.Door > 1), s.RoomId + ": odanın tek kapısı var");
            }
        }

        /// <summary>
        /// Rev6 3.11 (S31): lejant planın karelerinden, öncelik sırasıyla (hedef, şartlı odada donanım, kopya, soğutma, sivil, kablo,
        /// kepenk, menfez), en çok <see cref="FacilityPlanBuilder.LegendMax"/>. Her satırın işareti planda var; şartsız odada donanım
        /// antette (Note) olduğu için lejantta yok; sözcükler iki dilde çevrili (EN'de Türkçe harf yok).
        /// </summary>
        [Test]
        public void Legend_FollowsThePlanTiles_InPriorityOrder_AtMostFour()
        {
            var table = Loc.ParseTable(File.ReadAllText("Assets/Corrigible/Resources/Localization/strings.txt"));
            try
            {
                foreach (var lang in Loc.Languages)
                {
                    Loc.SetLanguage(lang, lang == Loc.Turkish ? null : table[lang]);
                    var sim = Simulation.NewGame(79, FacilityDeskKit.Bal());
                    foreach (var r in sim.S.Liberation.Regions)
                        for (int w = 0; w < r.Sectors.Count; w++)
                            foreach (var room in sim.FacilityPlan.Wing(r.Sectors[w].Id))
                                if (!sim.Facility.Known.Contains(room.Id)) sim.Facility.Known.Add(room.Id);
                    int sheets = 0;
                    foreach (var r in sim.S.Liberation.Regions)
                        foreach (var s in FacilityPlanBuilder.Build(sim, r.Id).Sheets)
                        {
                            sheets++;
                            var room = sim.FacilityPlan.Rooms.First(x => x.Id == s.RoomId);
                            // Beklenen: aynı öncelik sırası, karelerden
                            var expected = new List<(PlanItem item, PlanGround ground, bool vent, string word)>();
                            if (s.Tiles.Any(t => t.Item == PlanItem.Target))
                                expected.Add((PlanItem.Target, PlanGround.Floor, false, room.Mission == "loot" ? Loc.T("İkmal kasası") : Loc.T("Hedef dolap")));
                            if (s.Tiles.Any(t => t.Item == PlanItem.Copy)) expected.Add((PlanItem.Copy, PlanGround.Floor, false, Loc.T("Kopya dolabı")));
                            if (s.Tiles.Any(t => t.Item == PlanItem.Cooler)) expected.Add((PlanItem.Cooler, PlanGround.Floor, false, Loc.T("Soğutma ünitesi")));
                            if (s.Tiles.Any(t => t.Item == PlanItem.Civilian)) expected.Add((PlanItem.Civilian, PlanGround.Floor, false, Loc.T("Telsiz istasyonu")));
                            if (s.Tiles.Any(t => t.Ground == PlanGround.Cable)) expected.Add((PlanItem.None, PlanGround.Cable, false, Loc.T("Kablo kanalı")));
                            if (s.Tiles.Any(t => t.Ground == PlanGround.Shutter)) expected.Add((PlanItem.None, PlanGround.Shutter, false, Loc.T("Ağır kepenk")));
                            if (s.Tiles.Any(t => t.Vent != 0)) expected.Add((PlanItem.None, PlanGround.Floor, true, Loc.T("Menfez")));
                            var want = expected.Take(FacilityPlanBuilder.LegendMax).ToList();
                            CollectionAssert.AreEqual(want.Select(e => e.ToString()), s.Legend.Select(e => (e.Item, e.Ground, e.Vent, e.Word).ToString()), lang + " " + s.RoomId);
                            Assert.LessOrEqual(s.Legend.Count, FacilityPlanBuilder.LegendMax, s.RoomId);
                            foreach (var e in s.Legend)
                            {
                                Assert.IsFalse(string.IsNullOrEmpty(e.Word), s.RoomId);
                                if (lang != Loc.Turkish) Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(e.Word, "[ğüşıöçĞÜŞİÖÇ]"), lang + ": " + e.Word);
                            }
                            Assert.AreEqual(Loc.T("plan biliniyor"), s.Status, s.RoomId);
                        }
                    Assert.AreEqual(sim.S.Liberation.Regions.Count, sheets, "bölge başına tek pafta (Ek5-S54)");
                }
            }
            finally { Loc.SetLanguage(Loc.Turkish); }
        }

        /// <summary>Rev6 3.11: paftanın kenar adları baskın tahtasının kare adlarıyla aynı (sütun A–H, satır 8 üstte).</summary>
        [Test]
        public void EdgeNames_MatchTheRaidBoard()
        {
            for (int x = 0; x < FacilityPlanSketch.N; x++)
                for (int y = 0; y < FacilityPlanSketch.N; y++)
                    Assert.AreEqual(Corrigible.Game.Raid.RaidBoard3D.CellName(x, y), FacilityPlanSketch.ColumnName(x) + FacilityPlanSketch.RowName(y), x + "," + y);
            Assert.AreEqual("8", FacilityPlanSketch.RowName(0), "kuzey (y = 0) en üstte, 8");
            Assert.AreEqual("A", FacilityPlanSketch.ColumnName(0));
            Assert.AreEqual("H", FacilityPlanSketch.ColumnName(7));
        }

        /// <summary>Rev6 3.11 (S31): lejantın her türü için örnek işaret çizilir ve size × size karenin içinde kalır.</summary>
        [Test]
        public void Sample_DrawsEveryLegendKind()
        {
            var kinds = new[] { PlanItem.Target, PlanItem.Copy, PlanItem.Cooler, PlanItem.Civilian }
                .Select(i => new PlanLegendEntry { Item = i, Word = i.ToString() }).ToList();
            kinds.Add(new PlanLegendEntry { Ground = PlanGround.Cable, Word = "kablo" });
            kinds.Add(new PlanLegendEntry { Ground = PlanGround.Shutter, Word = "kepenk" });
            kinds.Add(new PlanLegendEntry { Vent = true, Word = "menfez" });
            const float size = 16;
            foreach (var e in kinds)
            {
                var paths = FacilityPlanSketch.Sample(e, size);
                Assert.IsNotEmpty(paths, e.Word);
                foreach (var p in paths.SelectMany(x => x))
                {
                    Assert.That(p.x, Is.InRange(-0.01f, size + 0.01f), e.Word);
                    Assert.That(p.y, Is.InRange(-0.01f, size + 0.01f), e.Word);
                }
            }
            Assert.IsEmpty(FacilityPlanSketch.Sample(null, size));
        }

        /// <summary>Çizimin <paramref name="layer"/> katmanında y = <paramref name="y"/> üzerinde yatan yatay parçaların toplam boyu.</summary>
        static float EdgeLength(List<List<Vector2>> layer, float y)
        {
            float sum = 0;
            foreach (var path in layer)
                for (int i = 1; i < path.Count; i++)
                    if (Mathf.Abs(path[i - 1].y - y) < 0.01f && Mathf.Abs(path[i].y - y) < 0.01f) sum += Mathf.Abs(path[i].x - path[i - 1].x);
            return sum;
        }

        /// <summary>Kenar satırındaki geçit kareleri o kenarda açılıyorsa sayısı (çerçevenin boşluğu).</summary>
        static int DoorGaps(FacilityPlanSheetData s, FacilityPlanSketch k, int edge, int row) =>
            s.Tiles.Count(t => t.Y == row && t.Door != 0 && k.EdgeOf(t.Door) == edge);

        /// <summary>
        /// Tesis aşama 12 (§11.1, §11.6): Katar'ın paftasında kuzey ve güney dış çerçevesi yok (Core Baskin.OpenEdgeRows); yerine şart
        /// mürekkebiyle (Parts) her duvarsız kenar karesinde iki kesik parça ve bir tırnak. Ek 5 (Ek5-A7b): tek pafta saldırı vagonudur;
        /// kapısı doğu kenarında (H5/H4), çerçeveli kenarda; giriş vagonu yok. Not "Katar", hover açık kenar satırı; Yalpa paftasında hover
        /// yatışın düzeni (tur sınırı yok, kayıt 27). Alt bayrak kapalıyken açık kenar yok.
        /// </summary>
        [Test]
        public void Katar_OpenEdgesDrawnDashed_DoorOnTheEast_YalpaHoverHasTheCalendar()
        {
            const float cell = 22f, w = cell * 8;
            var sim = FacilityDeskKit.New();
            foreach (var region in new[] { "na", "oc" })
                foreach (var room in sim.FacilityPlan.Wing(sim.NextLiberationSector(region).Id)) sim.Facility.Known.Add(room.Id);

            var na = FacilityPlanBuilder.Build(sim, "na");
            Assert.IsNotNull(na);
            Assert.AreEqual(1, na.Sheets.Count, "tek pafta");
            foreach (var s in na.Sheets)
            {
                var k = FacilityPlanSketch.Draw(s, cell);
                var room = sim.FacilityPlan.Room(s.RoomId);
                Assert.AreEqual(FacilityMaps.AttackIndex, room.Index, s.RoomId);
                Assert.AreEqual("katar", room.Event, s.RoomId);
                CollectionAssert.AreEqual(new[] { 0, 7 }, s.OpenEdges, s.RoomId);
                CollectionAssert.AreEqual(Baskin.OpenEdgeRows(room), s.OpenEdges, s.RoomId);
                Assert.IsTrue(k.IsOpenEdge(0) && k.IsOpenEdge(2) && !k.IsOpenEdge(1) && !k.IsOpenEdge(3), s.RoomId);
                Assert.AreEqual(0f, EdgeLength(k.Lines, 0), 0.01f, s.RoomId + ": kuzey çerçevesi yok");
                Assert.AreEqual(0f, EdgeLength(k.Lines, w), 0.01f, s.RoomId + ": güney çerçevesi yok");
                foreach (var (row, y) in new[] { (0, 0f), (7, w) })
                {
                    int open = s.Tiles.Count(t => t.Y == row && t.Ground != PlanGround.Wall);
                    Assert.Greater(open, 0, s.RoomId);
                    Assert.AreEqual(open * cell * 0.68f, EdgeLength(k.Parts, y), 0.05f, s.RoomId + ": duvarsız her kenar karesinde iki kesik parça");
                    // Tırnak: kenara bakan ok başı, çizim alanının içinde
                    int ticks = k.Parts.Count(p => p.Count == 3 && Mathf.Abs(p[1].y - (row == 0 ? cell * 0.07f : w - cell * 0.07f)) < 0.01f);
                    Assert.AreEqual(open, ticks, s.RoomId + ": tırnaklar");
                }
                // Ek 5: Katar'ın saldırı vagonunda kapı doğu kenarında (H5/H4), açık kenarda değil; başka kapı yok
                Assert.AreEqual(1, k.EdgeOf(1), s.RoomId + ": kapı doğuda");
                Assert.IsTrue(s.Tiles.Where(t => t.Door == 1).All(t => t.X == 7 && (t.Y == 3 || t.Y == 4)), s.RoomId + ": kapı H5/H4");
                Assert.IsFalse(s.Tiles.Any(t => t.Door > 1), s.RoomId + ": başka kapı yok");
                Assert.AreEqual(Loc.T(Baskin.RegionEvents["katar"].Name), s.Note);
                Assert.IsTrue(s.NoteIsEvent);
                StringAssert.Contains(FacilityConditionText.PlanOpenEdge(sim.B), s.HoverLine, s.RoomId);
                StringAssert.Contains("ekip üyesi 5 vardiya yatar", s.HoverLine);
                foreach (var pt in k.Parts.SelectMany(p => p))
                {
                    Assert.GreaterOrEqual(pt.y, -0.01f); Assert.LessOrEqual(pt.y, w + 0.01f);
                }
            }

            var oc = FacilityPlanBuilder.Build(sim, "oc");
            Assert.IsNotNull(oc);
            Assert.AreEqual(1, oc.Sheets.Count, "tek pafta");
            Assert.IsEmpty(oc.Sheets.SelectMany(s => s.OpenEdges), "Yalpa'da açık kenar yok");
            Assert.AreEqual("Yalpa", oc.Sheets[0].Note);
            // Tur sınırı yok (kayıt 27): yatış turlarla sayılmaz, düzeni yazılır
            StringAssert.Contains(FacilityConditionText.PlanTilt, oc.Sheets[0].HoverLine);
            foreach (var s in oc.Sheets)
            {
                var k = FacilityPlanSketch.Draw(s, cell);
                Assert.AreEqual((8 - DoorGaps(s, k, 0, 0)) * cell, EdgeLength(k.Lines, 0), 0.01f, s.RoomId + ": kuzey çerçevesi tam");
            }

            // Alt bayrak kapalı: na'nın odası bugünkü olayla, çerçeve tam
            var bal = FacilityDeskKit.Bal();
            bal.facilityKatar = false;
            var sub = Simulation.NewGame(79, bal);
            foreach (var room in sub.FacilityPlan.Wing(sub.NextLiberationSector("na").Id)) sub.Facility.Known.Add(room.Id);
            foreach (var s in FacilityPlanBuilder.Build(sub, "na").Sheets)
            {
                Assert.IsEmpty(s.OpenEdges, s.RoomId);
                var k = FacilityPlanSketch.Draw(s, cell);
                Assert.AreEqual((8 - DoorGaps(s, k, 0, 0)) * cell, EdgeLength(k.Lines, 0), 0.01f, s.RoomId);
                StringAssert.DoesNotContain(FacilityConditionText.PlanOpenEdge(sub.B), s.HoverLine, s.RoomId);
            }
        }

        /// <summary>
        /// Rev6 3.11: paftanın yazıları iki dilde yerine sığar. Başlık ölçeğin (1:50) solunda 8 px payla; oda adı, lejant sözcükleri ve
        /// antet notu (şart ya da donanım) antet sütununda en çok iki satır; antetin en kötü yüksekliği (oda adı + dört lejant satırı +
        /// not) sütuna sığar; durum kutusu paftanın içinde; PLAN YOK damgası (planStamp, 28 px) çizim alanında. Bütün yazılar ≥ 14 px.
        /// Ölçüm, rol tokenı varsa onunla (kod ApplyType ile uygular), yoksa sahnedeki değerle.
        /// </summary>
        [Test]
        public void TitlesAndCaptions_FitTheSheet_InBothLanguages()
        {
            var scene = EditorSceneManager.OpenScene(DeskSpriteManifest.Root + "/Scenes/DeskGame.unity", OpenSceneMode.Additive);
            var probe = new GameObject("Ölçü", typeof(RectTransform));
            try
            {
                var plans = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<FacilityPlanSheets>(true)).Single();
                var sheet = (FacilityPlanSheet)new SerializedObject(plans).FindProperty("sheets").GetArrayElementAtIndex(0).objectReferenceValue;
                var so = new SerializedObject(sheet);
                TMP_Text Ref(string f) => (TMP_Text)so.FindProperty(f).objectReferenceValue;
                var title = Ref("title");
                var caption = Ref("caption");
                var note = Ref("note");
                var stampWord = Ref("stampWord");
                var scale = Ref("scale");
                var status = Ref("status");
                var legend = so.FindProperty("legend");
                Assert.AreEqual(FacilityPlanBuilder.LegendMax, legend.arraySize);
                var word = (TMP_Text)legend.GetArrayElementAtIndex(0).FindPropertyRelative("word").objectReferenceValue;
                var glyph = (UILineGraphic)legend.GetArrayElementAtIndex(0).FindPropertyRelative("glyph").objectReferenceValue;
                var drawing = (RectTransform)so.FindProperty("drawing").objectReferenceValue;
                var antet = (RectTransform)caption.transform.parent;
                Assert.AreSame(antet, note.transform.parent, "oda adı ve not aynı antet sütununda");
                var legendRoot = (RectTransform)word.transform.parent.parent;
                float antetSpacing = antet.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().spacing;
                float legendSpacing = legendRoot.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().spacing;
                float rowSpacing = word.transform.parent.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().spacing;
                float glyphW = glyph.GetComponent<UnityEngine.UI.LayoutElement>().preferredWidth;
                float sheetW = sheet.Rect.rect.width, antetW = antet.rect.width, wordW = antetW - glyphW - rowSpacing;
                var theme = SiginakTheme.Active;
                var text = probe.AddComponent<TextMeshProUGUI>();
                // Rol tokenı varsa onunla (kodun ApplyType'ı), yoksa sahnedeki yazı tipi, boyut ve harf aralığı
                void Like(TMP_Text like, string role, bool wrap)
                {
                    text.font = like.font; text.fontSize = like.fontSize; text.characterSpacing = like.characterSpacing;
                    if (role != null) theme.ApplyType(text, role);
                    text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
                }
                float Width(TMP_Text like, string role, string s) { Like(like, role, false); return text.GetPreferredValues(s).x; }
                float Height(TMP_Text like, string role, string s, float w) { Like(like, role, true); return text.GetPreferredValues(s, w, 0).y; }
                float OneLine(TMP_Text like, string role, float w) => Height(like, role, "Ag", w);

                var table = Loc.ParseTable(File.ReadAllText("Assets/Corrigible/Resources/Localization/strings.txt"));
                var sim = FacilityDeskKit.New();
                var rooms = sim.FacilityPlan.Rooms;
                var bad = new List<string>();
                // Başlık ölçeğin solunda 8 px payla biter
                float titleRoom = sheetW + scale.rectTransform.anchoredPosition.x - scale.rectTransform.rect.width - 8 - title.rectTransform.anchoredPosition.x;
                foreach (var lang in Loc.Languages)
                {
                    Loc.SetLanguage(lang, lang == Loc.Turkish ? null : table[lang]);
                    // Ek 5 (Ek5-S54): başlık "PAFTA · {tür}" (yeni anahtar)
                    string head = Loc.F("PAFTA · {0}", FacilityPlanBuilder.TypeWord);
                    float headW = Width(title, null, head);
                    if (headW > title.rectTransform.rect.width + 0.5f || headW > titleRoom + 0.5f) bad.Add(lang + " başlık: " + head + " (" + headW + ")");
                    if (Width(scale, "planScale", Loc.T("1:50")) > scale.rectTransform.rect.width + 0.5f) bad.Add(lang + " ölçek");

                    float capMax = 0, noteMax = 0, wordMax = 0;
                    float capOne = OneLine(caption, null, antetW), noteOne = OneLine(note, null, antetW), wordOne = OneLine(word, "planLegend", wordW);
                    foreach (var s in rooms.Select(r => r.Name).Distinct())
                    {
                        float h = Height(caption, null, s, antetW);
                        capMax = Mathf.Max(capMax, h);
                        if (h > capOne * 2.5f) bad.Add(lang + " oda adı ikiden çok satır: " + s);
                    }
                    var notes = Baskin.RegionEvents.Values.Select(e => Loc.T(e.Name)).Distinct().ToList();
                    foreach (var s in notes)
                    {
                        float h = Height(note, null, s, antetW);
                        noteMax = Mathf.Max(noteMax, h);
                        if (h > noteOne * 2.5f) bad.Add(lang + " not ikiden çok satır: " + s);
                    }
                    var words = new[] { "İkmal kasası", "Hedef dolap", "Kopya dolabı", "Soğutma ünitesi", "Telsiz istasyonu", "Kablo kanalı", "Ağır kepenk", "Menfez" }
                        .Select(k => Loc.T(k)).Distinct().ToList();
                    foreach (var s in words)
                    {
                        float h = Height(word, "planLegend", s, wordW);
                        wordMax = Mathf.Max(wordMax, h);
                        if (h > wordOne * 2.5f) bad.Add(lang + " lejant ikiden çok satır: " + s);
                    }
                    // En kötü antet: oda adı + dört lejant satırı + not (her biri en uzunuyla)
                    int n = FacilityPlanBuilder.LegendMax;
                    float worst = capMax + antetSpacing + (n * Mathf.Max(glyphW, wordMax) + (n - 1) * legendSpacing) + antetSpacing + noteMax;
                    if (worst > antet.rect.height + 0.5f) bad.Add(lang + " antet yüksekliği " + worst + " > " + antet.rect.height);
                    foreach (var s in new[] { Loc.T("plan biliniyor"), Loc.T("dinleme bekleniyor") })
                        if (Width(status, "planStatus", s) + 16 > sheetW - 20) bad.Add(lang + " durum: " + s);
                    if (Width(stampWord, "planStamp", Loc.T("PLAN YOK")) + 16 > drawing.rect.width) bad.Add(lang + " damga");
                }
                Assert.IsEmpty(bad, string.Join("\n", bad));
                foreach (var (t, role) in new[] { (title, (string)null), (caption, null), (note, null), (scale, "planScale"), (status, "planStatus"), (word, "planLegend"), (stampWord, "planStamp") })
                {
                    Like(t, role, false);
                    Assert.GreaterOrEqual(text.fontSize, 14f, t.name);
                }
                Assert.GreaterOrEqual(text.fontSize, 26f, "PLAN YOK damgası karedeki gibi büyük (≈ 26–28 px)");
            }
            finally
            {
                Loc.SetLanguage(Loc.Turkish);
                Object.DestroyImmediate(probe);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>
        /// Sahne: SiginakHud'da kadro raporunun altında (fiş ve rapor üstte kalır), fişe, kadro raporuna ve SiginakMap'e bağlı, kapalı.
        /// Rev6 3.11: pafta space.planSheet.size (380 × 340), çizim space.planSheet.drawing (215), sahnede dönük değil (dönüşü kod verir);
        /// 8 + 8 kenar adı, LegendMax lejant satırı, ölçek, başlık çizgisi ve durum kutusu bağlı; kâğıtların sprite'ları yumuşak kenarlı.
        /// </summary>
        [Test]
        public void DeskGameScene_PlansSitInTheBottomCorner()
        {
            var scene = EditorSceneManager.OpenScene(DeskSpriteManifest.Root + "/Scenes/DeskGame.unity", OpenSceneMode.Additive);
            try
            {
                var map = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SiginakMap>(true)).Single();
                var ms = new SerializedObject(map);
                var plans = (FacilityPlanSheets)ms.FindProperty("plans").objectReferenceValue;
                var slip = (OperationSlip)ms.FindProperty("slip").objectReferenceValue;
                var report = (SquadReportSlip)ms.FindProperty("squadReport").objectReferenceValue;
                Assert.IsNotNull(plans, "SiginakMap.plans bağlı");
                Assert.AreEqual(1, scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<FacilityPlanSheets>(true)).Count());
                var so = new SerializedObject(plans);
                Assert.AreSame(slip, so.FindProperty("slip").objectReferenceValue, "paftaların yaslandığı fiş");
                Assert.AreSame(report, so.FindProperty("report").objectReferenceValue, "kadro raporu (açıkken paftalar yanından başlar)");
                AllReferencesSet(so);
                var sheets = so.FindProperty("sheets");
                Assert.AreEqual(3, sheets.arraySize);
                var hud = slip.transform.parent;
                var tag = hud.GetComponent<HoverTag>();
                var theme = SiginakTheme.Active;
                var size = new Vector2(theme.NumberOf("space.planSheet.size[0]", 380), theme.NumberOf("space.planSheet.size[1]", 340));
                float drawingSize = theme.NumberOf("space.planSheet.drawing", 215);
                for (int i = 0; i < 3; i++)
                {
                    var sheet = (FacilityPlanSheet)sheets.GetArrayElementAtIndex(i).objectReferenceValue;
                    Assert.IsNotNull(sheet, "pafta " + i);
                    var sso = new SerializedObject(sheet);
                    AllReferencesSet(sso);
                    Assert.AreEqual(size.x, sheet.Rect.sizeDelta.x, 0.5f, sheet.name + ": token = sahne (genişlik)");
                    Assert.AreEqual(size.y, sheet.Rect.sizeDelta.y, 0.5f, sheet.name + ": token = sahne (yükseklik)");
                    Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, sheet.Rect.localRotation), 0.01f, sheet.name + ": sahnede dönük değil (dönüşü kod verir)");
                    var drawing = (RectTransform)sso.FindProperty("drawing").objectReferenceValue;
                    Assert.AreEqual(drawingSize, drawing.rect.width, 0.5f, sheet.name + ": çizim");
                    Assert.AreEqual(drawingSize, drawing.rect.height, 0.5f, sheet.name + ": çizim kare");
                    foreach (var f in new[] { "columnNames", "rowNames" })
                    {
                        var arr = sso.FindProperty(f);
                        Assert.AreEqual(FacilityPlanSketch.N, arr.arraySize, sheet.name + "." + f);
                        for (int k = 0; k < arr.arraySize; k++) Assert.IsNotNull(arr.GetArrayElementAtIndex(k).objectReferenceValue, sheet.name + "." + f + k);
                    }
                    var legend = sso.FindProperty("legend");
                    Assert.AreEqual(FacilityPlanBuilder.LegendMax, legend.arraySize, sheet.name + ": lejant havuzu");
                    for (int k = 0; k < legend.arraySize; k++)
                        foreach (var f in new[] { "root", "glyph", "word" })
                            Assert.IsNotNull(legend.GetArrayElementAtIndex(k).FindPropertyRelative(f).objectReferenceValue, sheet.name + ".legend" + k + "." + f);
                    var hover = (UiHoverTarget)sso.FindProperty("hover").objectReferenceValue;
                    Assert.AreSame(tag, new SerializedObject(hover).FindProperty("hoverTag").objectReferenceValue, "ortak üzerine gelme etiketi");
                    Assert.IsTrue(((UnityEngine.UI.Image)sso.FindProperty("fill").objectReferenceValue).raycastTarget, "kâğıt ışın hedefi (üzerine gelme)");
                    foreach (var f in new[] { "frameSolid", "frameDashed" })
                        StringAssert.EndsWith(SiginakSpriteManifest.SoftSuffix, ((Sprite)sso.FindProperty(f).objectReferenceValue).name, f);
                    // Paftalar Play'de hafif dönük: kâğıt sprite'ları yumuşak kenarlı (SiginakSoftEdgeTests'in kuralı)
                    foreach (var img in sheet.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                    {
                        if (img.sprite != null) StringAssert.EndsWith(SiginakSpriteManifest.SoftSuffix, img.sprite.name, sheet.name + "/" + img.name);
                        if (img != (UnityEngine.UI.Image)sso.FindProperty("fill").objectReferenceValue) Assert.IsFalse(img.raycastTarget, sheet.name + "/" + img.name + " ışın hedefi değil");
                    }
                    foreach (var line in sheet.GetComponentsInChildren<UILineGraphic>(true)) Assert.IsFalse(line.raycastTarget, sheet.name + "/" + line.name);
                    foreach (var tmp in sheet.GetComponentsInChildren<TMP_Text>(true))
                    {
                        Assert.GreaterOrEqual(tmp.fontSize, 14f, tmp.name);
                        Assert.IsFalse(tmp.raycastTarget, tmp.name);
                    }
                }
                Assert.IsFalse(plans.gameObject.activeSelf, "fiş açılana kadar kapalı");
                Assert.AreSame(hud, plans.transform.parent);
                Assert.IsNotNull(plans.GetComponent<Canvas>());
                Assert.IsNotNull(plans.GetComponent<UnityEngine.UI.GraphicRaycaster>());
                Assert.Less(plans.transform.GetSiblingIndex(), report.transform.GetSiblingIndex(), "kadro raporu ve fiş paftaların üstünde");
                Assert.AreEqual(slip.transform.GetSiblingIndex() - 1, report.transform.GetSiblingIndex(), "R6 sırası korunur");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>SonSalter_IlkSaatler PROMPT §6: çizim soldan sağa belirir; ızgara baştan, antet en son; bitince hiçbir kesme kalmaz.</summary>
        [Test]
        public void Reveal_ClipsTheDrawing_FromLeftToRight_ThenLeavesNothingBehind()
        {
            var scene = EditorSceneManager.OpenScene(DeskSpriteManifest.Root + "/Scenes/DeskGame.unity", OpenSceneMode.Additive);
            try
            {
                var sheet = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<FacilityPlanSheets>(true)).Single().Sheet(0);
                var so = new SerializedObject(sheet);
                T Ref<T>(string f) where T : Object => (T)so.FindProperty(f).objectReferenceValue;
                var sim = FacilityDeskKit.New();
                foreach (var room in sim.FacilityPlan.Wing(sim.NextLiberationSector(Region(sim)).Id)) sim.Facility.Known.Add(room.Id);
                sheet.Render(FacilityPlanBuilder.Build(sim, Region(sim)).Sheets[0]);
                var walls = Ref<UILineGraphic>("walls").canvasRenderer;
                var grid = Ref<UILineGraphic>("grid").canvasRenderer;
                var letter = ((TMP_Text)so.FindProperty("letters").GetArrayElementAtIndex(0).objectReferenceValue).canvasRenderer;
                var column = ((TMP_Text)so.FindProperty("columnNames").GetArrayElementAtIndex(7).objectReferenceValue).canvasRenderer;
                var legend = Ref<CanvasGroup>("legendGroup");
                var edge = Ref<PlanRevealEdge>("revealEdge");
                Assert.IsFalse(edge.gameObject.activeSelf);
                Assert.AreEqual(1.1f, FacilityPlanSheet.RevealSeconds, 1e-4f, "0,9 s çizim + 0,2 s antet");
                float last = float.NegativeInfinity;
                foreach (float t in new[] { 0f, 0.45f, 0.89f })
                {
                    sheet.SetReveal(t);
                    Assert.IsTrue(walls.hasRectClipping && letter.hasRectClipping && column.hasRectClipping, "çizim ve sütun harfleri kesilir: " + t);
                    Assert.IsFalse(grid.hasRectClipping, "ızgara baştan görünür");
                    Assert.AreEqual(0, legend.alpha, "antet bekler");
                    Assert.IsTrue(edge.gameObject.activeSelf);
                    Assert.Greater(edge.rectTransform.position.x, last, "kenar sağa ilerler");
                    last = edge.rectTransform.position.x;
                }
                sheet.SetReveal(1f);
                Assert.IsFalse(walls.hasRectClipping || edge.gameObject.activeSelf, "çizim tamam");
                Assert.AreEqual(0.5f, legend.alpha, 1e-3f);
                sheet.SetReveal(0.3f);
                sheet.SetReveal(-1);
                Assert.IsFalse(walls.hasRectClipping || letter.hasRectClipping || edge.gameObject.activeSelf);
                Assert.AreEqual(1, legend.alpha);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>
        /// Rev6 3.11: çizim (sahne açık). Bilinen paftada kenar adları açık (A çizimin ilk karesinin ortasında, 8 en üstte), lejant
        /// satırları veri kadar, durum kutusu ve ölçek; damga kapalı. Bilinmeyende kenar adları ve lejant kapalı, damga açık,
        /// space.planSheet.stampDeg kadar dönük ve planStamp boyunda (28 px); durum "dinleme bekleniyor".
        /// </summary>
        [Test]
        public void Render_KnownShowsEdgesLegendStatus_UnknownShowsStamp()
        {
            var scene = EditorSceneManager.OpenScene(DeskSpriteManifest.Root + "/Scenes/DeskGame.unity", OpenSceneMode.Additive);
            try
            {
                var plans = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<FacilityPlanSheets>(true)).Single();
                var sheet = plans.Sheet(0);
                var so = new SerializedObject(sheet);
                var theme = SiginakTheme.Active;
                TMP_Text[] Texts(string f)
                {
                    var p = so.FindProperty(f);
                    return Enumerable.Range(0, p.arraySize).Select(i => (TMP_Text)p.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                }
                var cols = Texts("columnNames");
                var rows = Texts("rowNames");
                var legend = so.FindProperty("legend");
                GameObject LegendRoot(int i) => (GameObject)legend.GetArrayElementAtIndex(i).FindPropertyRelative("root").objectReferenceValue;
                TMP_Text LegendWord(int i) => (TMP_Text)legend.GetArrayElementAtIndex(i).FindPropertyRelative("word").objectReferenceValue;
                var drawing = (RectTransform)so.FindProperty("drawing").objectReferenceValue;
                var statusBox = (RectTransform)so.FindProperty("statusBox").objectReferenceValue;
                var status = (TMP_Text)so.FindProperty("status").objectReferenceValue;
                var scale = (TMP_Text)so.FindProperty("scale").objectReferenceValue;
                var stamp = (RectTransform)so.FindProperty("stamp").objectReferenceValue;
                var stampWord = (TMP_Text)so.FindProperty("stampWord").objectReferenceValue;

                var sim = FacilityDeskKit.New();
                var next = sim.NextLiberationSector(Region(sim));
                foreach (var room in sim.FacilityPlan.Wing(next.Id)) sim.Facility.Known.Add(room.Id);
                var known = FacilityPlanBuilder.Build(sim, Region(sim)).Sheets.First(s => s.Legend.Count > 0);
                sheet.Render(known);
                float c = drawing.rect.width / FacilityPlanSketch.N;
                Assert.AreEqual(FacilityPlanSketch.N, cols.Length);
                Assert.AreEqual(FacilityPlanSketch.N, rows.Length);
                Assert.IsTrue(cols.Concat(rows).All(l => l.gameObject.activeSelf), "bilinen paftada kenar adları açık");
                Assert.AreEqual("A", cols[0].text);
                Assert.AreEqual("H", cols[7].text);
                Assert.AreEqual(drawing.anchoredPosition.x + 0.5f * c, cols[0].rectTransform.anchoredPosition.x, 0.01f, "A ilk karenin ortasında");
                Assert.Less(cols[0].rectTransform.anchoredPosition.y, drawing.anchoredPosition.y - drawing.rect.height, "sütun adları çizimin altında");
                Assert.AreEqual("8", rows[0].text);
                Assert.AreEqual("1", rows[7].text);
                Assert.Greater(rows[0].rectTransform.anchoredPosition.y, rows[7].rectTransform.anchoredPosition.y, "8 en üstte");
                Assert.Less(rows[0].rectTransform.anchoredPosition.x, drawing.anchoredPosition.x, "satır adları çizimin solunda");
                for (int i = 0; i < legend.arraySize; i++)
                {
                    Assert.AreEqual(i < known.Legend.Count, LegendRoot(i).activeSelf, "lejant satırı " + i);
                    if (i < known.Legend.Count) Assert.AreEqual(known.Legend[i].Word, LegendWord(i).text);
                }
                // Ek 4 · E3 4e (tasarım K23): bilinen paftada durum satırı yazılmaz (plan çizimde); harfli kutuların harfleri havuzda
                Assert.IsFalse(statusBox.gameObject.activeSelf, "bilinen paftada durum satırı yok");
                Assert.IsFalse(stamp.gameObject.activeSelf, "bilinen paftada damga yok");
                var letters = Texts("letters");
                var sketch = FacilityPlanSketch.Draw(known, c);
                Assert.AreEqual(sketch.Letters.Count, letters.Count(l => l.gameObject.activeSelf), "harf havuzu çizimdeki harfli kutular kadar");
                for (int i = 0; i < sketch.Letters.Count && i < letters.Length; i++) Assert.AreEqual(sketch.Letters[i].letter, letters[i].text);
                Assert.IsFalse(((UnityEngine.UI.Image)so.FindProperty("unknownFrame").objectReferenceValue).gameObject.activeSelf, "bilinen paftada iç çerçeve yok");
                Assert.AreEqual(Loc.T("1:50"), scale.text);
                Assert.GreaterOrEqual(status.fontSize, 14f);

                var unknown = FacilityPlanBuilder.Build(FacilityDeskKit.New(), Region(sim)).Sheets[0];
                Assert.IsFalse(unknown.Known);
                sheet.Render(unknown);
                Assert.IsTrue(cols.Concat(rows).All(l => !l.gameObject.activeSelf), "bilinmeyen paftada kenar adı yok");
                for (int i = 0; i < legend.arraySize; i++) Assert.IsFalse(LegendRoot(i).activeSelf, "bilinmeyende lejant yok " + i);
                Assert.IsTrue(stamp.gameObject.activeSelf);
                Assert.AreEqual(Loc.T("PLAN YOK"), stampWord.text);
                Assert.AreEqual(theme.NumberOf("space.planSheet.stampDeg", 8), Mathf.DeltaAngle(0, stamp.localEulerAngles.z), 0.01f, "damga dönük");
                Assert.AreEqual(theme.TryType("planStamp", out var st) ? st.size : 28f, stampWord.fontSize, 0.01f, "planStamp boyu");
                // Ek 4 · E3 4e: PLAN YOK 30 px, iç çerçevenin ortasında, en çok stampMaxPx (TR iki satır)
                Assert.AreEqual(30f, stampWord.fontSize, 0.01f, "PLAN YOK 30 px");
                var frame = (UnityEngine.UI.Image)so.FindProperty("unknownFrame").objectReferenceValue;
                Assert.IsTrue(frame.gameObject.activeSelf, "bilinmeyen paftada iç çerçeve");
                Assert.LessOrEqual(stamp.rect.width, theme.NumberOf("space.planSheet.stampMaxPx", 187) + 0.5f, "damga kutusu en çok stampMaxPx");
                var fc = sheet.Rect.InverseTransformPoint(frame.rectTransform.TransformPoint(frame.rectTransform.rect.center));
                var sc = sheet.Rect.InverseTransformPoint(stamp.TransformPoint(stamp.rect.center));
                Assert.Less(Vector2.Distance(fc, sc), 0.5f, "damga iç çerçevenin ortasında");
                Assert.IsTrue(statusBox.gameObject.activeSelf);
                Assert.AreEqual(Loc.T("dinleme bekleniyor"), status.text);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        static void AllReferencesSet(SerializedObject so)
        {
            var it = so.GetIterator();
            it.NextVisible(true);
            while (it.NextVisible(false))
                if (it.propertyType == SerializedPropertyType.ObjectReference) Assert.IsNotNull(it.objectReferenceValue, so.targetObject.name + "." + it.name);
        }

        static string Dump(FacilityPlanData d)
        {
            var sb = new StringBuilder();
            sb.Append(d.RegionId).Append('|').Append(d.SectorId).Append('|').Append(d.Wing).Append('|').Append(d.Front).Append('\n');
            foreach (var s in d.Sheets)
            {
                sb.Append(s.RoomId).Append(s.Index).Append(s.Known).Append(s.Title).Append(s.Caption).Append(s.Note).Append(s.NoteIsEvent)
                    .Append(s.Stamp).Append(s.HoverTitle).Append(s.HoverLine).Append('\n');
                foreach (var t in s.Tiles) sb.Append(t.X).Append(',').Append(t.Y).Append(t.Ground).Append(t.Phase).Append(t.Door).Append(t.Vent).Append(t.Item).Append(';');
                sb.Append('\n');
                foreach (var m in s.Marks) sb.Append(m.Kind).Append(m.X).Append(m.Y).Append(m.ToX).Append(m.ToY).Append(m.Dir).Append(';');
                sb.Append('\n');
                // Rev6 3.11 (S31): lejant ve durum da tohumdan bağımsız
                sb.Append(s.Status).Append('|');
                foreach (var e in s.Legend) sb.Append(e.Item).Append(e.Ground).Append(e.Vent).Append(e.Word).Append(';');
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
