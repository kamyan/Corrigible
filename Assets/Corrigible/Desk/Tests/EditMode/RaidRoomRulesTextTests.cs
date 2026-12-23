using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-I6a · KURALLAR kartının BU ODADA sayfasının metinleri (<see cref="RaidRoomRulesText"/>; Ek5-S117 (b), Ek5-S118 (a)): yazılan her cümle o tahtada doğru
    /// olmalı. Cümlenin dediği, gerçek oda planından kurulan tahtada (<see cref="Board"/>) ölçülür ya da oynanır. Sahnesiz.
    /// </summary>
    public sealed class RaidRoomRulesTextTests
    {
        public static readonly string[] Duties = { "sunucu", "ikmal", "savunma" };
        public static IEnumerable<string> Places => GameData.Regions.Select(r => r.Id).Append(GameData.MarsId);

        /// <summary>Emrin kurduğu gibi bir tahta (Core <c>Simulation.OrderRaid</c>): bölgenin özelliği, kademenin ekleri, imza makinesi, tesisin şartı. Tohum 79.</summary>
        /// <param name="plain">Bölge özelliği olmadan (karşılaştırma için).</param>
        /// <param name="device">Yalnız bu donanımı taşıyan kanat; yoksa null döner.</param>
        /// <param name="mark">Önceki baskınların izi (<see cref="FacilityMarks"/>): bu türün plandaki ilk <paramref name="marks"/> karesi kırık.</param>
        /// <param name="trait">Bölgeninki yerine bu özellik (yalnız sayılara işleyenler; yapı planda durur).</param>
        public static Baskin.BState Board(string region, string duty, int tier, bool plain = false, string device = null, string mark = null, int marks = 1, string trait = null)
        {
            var sim = FacilityDeskKit.New(); var plan = FacilityMaps.For(79); var def = GameData.Region(region); bool defense = duty == "savunma";
            var room = plan.Region(region).Where(r => r.Index == FacilityMaps.AttackIndex && (device == null || r.Device == device)).OrderBy(r => r.Wing)
                .FirstOrDefault(r => duty == "ikmal" ? r.Mission == "loot" : duty != "sunucu" || r.Mission == "server");
            if (room == null) return null;
            var p = new RaidParams
            {
                Seed = 4242, Region = region, SectorId = room.SectorId, MissionKind = room.Mission, RaidNumber = tier, Tier = tier, MapSeed = 79, Tactics = 1, CivilianHp = sim.B.liberationCivilianHp,
                IsCore = duty == "sunucu" && region == GameData.MarsId, Signature = sim.RegionSignature(region), Event = FacilityMaps.EventFor(def, FacilityRules.All), Rooms = new List<string> { room.Id },
                Traits = new List<string>(plain ? new string[0] : new[] { trait ?? def.Trait }), Mode = defense ? Simulation.DefenseMode : null,
            };
            if (tier >= 3) p.Traits.Add("kopya"); if (tier >= 4) p.Traits.Add("guclu");
            if (mark != null)
            {
                var cells = room.PlanCells(tier, true); var all = Enumerable.Range(0, Baskin.N * Baskin.N).Select(k => (X: k % Baskin.N, Y: k / Baskin.N)).Where(t => Marked(cells[t.Y, t.X], mark)).ToList();
                Assert.GreaterOrEqual(all.Count, marks, room.Id + " " + mark); p.Marks = all.Take(marks).Select(t => new FacilityMark { Room = room.Id, Kind = mark, X = t.X, Y = t.Y }).ToList();
            }
            return RaidChain.Open(sim.B, plan, p, new List<RoomReport>());
        }

        /// <summary>İzin kaldırdığı parça bu karede duruyor (<see cref="FacilityMarks.Apply"/>).</summary>
        static bool Marked(Baskin.Cell c, string kind) => kind == FacilityMarks.Wall ? c.T == "wall" && !c.Shutter && !c.Crate : c.O != null && (kind == FacilityMarks.Device ? Baskin.IsDevice(c.O.K) : c.O.K == kind);
        static int Standing(Baskin.BState B, string kind) => B.Cells.Cast<Baskin.Cell>().Count(c => Marked(c, kind));

        static RaidRoomRuleGroup Group(Baskin.BState B, string head, Baskin.BState shown = null) => RaidRoomRulesText.Groups(B, shown ?? B).SingleOrDefault(g => g.Head == head);
        static string[] Say(Baskin.BState B, string head, Baskin.BState shown = null) => Group(B, head, shown)?.Rows.Select(r => r.Text).ToArray() ?? new string[0];
        static int Machines(Baskin.BState B) => Baskin.Alive(B, 'e').Count(u => !Baskin.IsTurncoat(u));
        /// <summary>Üç telsiz istasyonunun ortak canı.</summary>
        static int StationHp(Baskin.BState B) { var all = Baskin.Stations(B); Assert.AreEqual(3, all.Count, "üç istasyon"); return all.Select(s => s.O.Max).Distinct().Single(); }
        static Baskin.Obj Target(Baskin.BState B) => Baskin.TargetsLeft(B).Single().O;
        static Baskin.Unit Foe(string type, int id) => new Baskin.Unit { Id = id, Type = type, Side = 'e', X = 0, Y = 0, Hp = 2, Max = 2 };

        const string Intent = "Önce niyeti oku", Preview = "Yürümeden önce", Falls = "Canı biten", Loss = "Tur sınırı yok", Wake = "Uyanma karesinin", Device = "Levye taşıyan kişi yol", Event = "Olayın işaretli";

        DeskLang lang;
        [SetUp] public void Turkish() { lang = DeskLoc.Instance.Lang; DeskLoc.Instance.SetLanguage(DeskLang.Tr); }
        [TearDown] public void Back() { if (root != null) Object.DestroyImmediate(root); root = null; DeskLoc.Instance.SetLanguage(lang); }

        // ---------- MAKİNELER ----------
        /// <summary>Her makine türünün iki dilde cümlesi var; tür başına bir satır, <see cref="Baskin.UnitTypes"/> sırasıyla.</summary>
        [Test]
        public void EveryMachineType_HasOneLine_InTheTablesOrder()
        {
            var B = Board("weu", "sunucu", 1); var types = Baskin.UnitTypes.Where(t => t.Value.Side == 'e').Select(t => t.Key).ToArray(); Assert.AreEqual(15, types.Length);
            B.Units.RemoveAll(u => u.Side == 'e'); int id = 900; foreach (var type in types.Reverse().Concat(types)) B.Units.Add(Foe(type, id++));
            foreach (var l in new[] { DeskLang.Tr, DeskLang.En })
            {
                DeskLoc.Instance.SetLanguage(l); var said = Say(B, Loc.T("MAKİNELER")); Assert.AreEqual(types.Length, said.Length);
                for (int i = 0; i < types.Length; i++) { var t = Baskin.UnitTypes[types[i]]; Assert.IsNotEmpty(t.Desc, types[i]); Assert.AreEqual(t.Name + " · " + t.Desc, said[i]); }
            }
        }

        /// <summary>Yalnız şimdi tahtada duran makineler: dönmüş uzman, tutsak, düşen, kabindeki, uyanacak ve dalgayla gelecek makine yazılmaz. Boş tahtada bölüm yok.</summary>
        [Test]
        public void OnlyMachinesStandingOnTheBoard_AreListed()
        {
            var B = Board("jk", "sunucu", 1); string head = "MAKİNELER"; B.Units.RemoveAll(u => u.Side == 'e'); Assert.IsNotEmpty(B.Spawns, "uyanacak makine var"); Assert.IsNull(Group(B, head), "başlığı da yok");
            var turned = Foe("tek", 901); turned.Slot = 0; Assert.IsTrue(Baskin.IsTurncoat(turned)); var captive = Foe("havan", 902); captive.Side = 'p'; captive.Class = Baskin.ClassCaptive; Assert.IsTrue(Baskin.IsCaptive(captive));
            var dead = Foe("kilit", 903); dead.Dead = true; var cabin = Foe("alev", 904); cabin.Cab = true; B.Units.AddRange(new[] { turned, captive, dead, cabin }); Assert.IsNull(Group(B, head));
            B.Units.Add(Foe("muhur", 905)); B.Units.Add(Foe("muhur", 906)); Assert.AreEqual(1, Say(B, head).Length); StringAssert.StartsWith("Mühürleyici · ", Say(B, head)[0]);

            foreach (var place in Places)
            {
                var D = Board(place, "savunma", 2); Assert.IsNotEmpty(Baskin.DefenseIncoming(D), "gelecek dalgalar var"); Assert.IsNull(Group(D, head), place + ": barikat turunda makine yok, gelecekler söylenmez");
            }
        }

        // ---------- BÖLGE ----------
        /// <summary>Saldırıda bölgenin ve kademenin sayıları tahtanın kendisinde: makine, uyanma, can, istasyonların canı, zırh, görünmeyen uyanma, yürüyüş.</summary>
        [Test]
        public void Region_SaysWhatTheAttackBoardDoes()
        {
            string[] tiers = { "makineler alışılmış düzende", "başta bir makine fazla", "iki makine fazla, turda iki uyanma", "üç makine fazla, turda iki uyanma, canları +1" };
            foreach (var place in Places) foreach (var duty in new[] { "sunucu", "ikmal" }) for (int tier = 1; tier <= 4; tier++)
            {
                var B = Board(place, duty, tier); string at = place + " " + duty + " " + tier; if (B == null) { Assert.AreEqual(GameData.MarsId, place, at); continue; }
                var plain = Board(place, duty, tier, plain: true); var easy = Board(place, duty, 1, plain: true); string trait = GameData.Region(place).Trait; var rows = Group(B, "BÖLGE").Rows;
                Assert.AreEqual(2, rows.Length, at); Assert.AreEqual((RaidRoomRuleIcon.Region, RaidRoomRuleIcon.Threat), (rows[0].Icon, rows[1].Icon)); Assert.AreEqual(Baskin.RegionTraits[trait].Name + ": " + Baskin.RegionTraits[trait].Desc, rows[0].Text);
                Assert.AreEqual($"Tehdit {tier}: {tiers[tier - 1]}.", rows[1].Text, at);
                Assert.AreEqual(Machines(easy) + tier - 1, Machines(plain), at + ": kademenin makineleri"); Assert.AreEqual(tier >= 3 ? 2 : 1, B.SpawnPerTurn, at); Assert.AreEqual(tier >= 4 ? 1 : 0, B.EnemyHp, at);
                Assert.AreEqual(trait == "takviye" ? 1 : 0, Machines(B) - Machines(plain), at); Assert.AreEqual(trait == "kisa" ? -1 : 0, StationHp(B) - StationHp(plain), at); Assert.AreEqual(trait == "zirhli" ? 1 : 0, Target(B).Max - Target(plain).Max, at);
                Assert.AreEqual(trait == "guvenli" || Machines(B) == 7, B.Spawns.Count == 0, at + ": tahtada en çok yedi makine (Baskin.MaxEnemies)"); Assert.AreEqual(trait == "sis", B.Fog, at); Assert.AreEqual(trait == "devriye" ? 1 : 0, B.EnemyMove, at);
                // Duvar, kanal, soğutma, sivil ve kopya dolabı ekleyen özellikler oda planında: FacilityMapsTests.RegionTraits_LiveInThePlan
            }
        }

        /// <summary>Savunmada başlangıç makinesi, uyanma ve hedef dolap yok: onları söyleyen özellikler yazılmaz (Ek5-V419); Eski direkler istasyonların canıdır, orada da yazılır. Tehdidin sayısı Core'un dalgasından.</summary>
        [Test]
        public void Region_InDefence_SaysOnlyWhatHolds_AndCountsTheWaves()
        {
            var silent = new HashSet<string>();
            foreach (var place in Places) for (int tier = 1; tier <= 4; tier++)
            {
                var B = Board(place, "savunma", tier); var plain = Board(place, "savunma", tier, plain: true); string at = place + " " + tier, trait = GameData.Region(place).Trait; var rows = Group(B, "BÖLGE").Rows; var waves = Baskin.DefenseWaves(B);
                Assert.IsNotEmpty(waves, at); Assert.AreEqual(1, waves.Select(w => w.Count).Distinct().Count(), at + ": dalgalar eşit"); Assert.AreEqual($"Tehdit {tier}: her dalgada {waves[0].Count} makine.", rows.Last().Text, at); Assert.AreEqual(RaidRoomRuleIcon.Threat, rows.Last().Icon);
                Assert.AreEqual(waves[0].Count, Baskin.DefenseIncoming(B).Count(i => i.Wave == 1), at + ": gelen makine");
                Assert.AreEqual((0, 0, 0), (B.SpawnPerTurn, B.Spawns.Count, Machines(B)), at); Assert.AreEqual(trait == "kisa" ? -1 : 0, StationHp(B) - StationHp(plain), at); Assert.IsEmpty(Baskin.TargetsLeft(B), at);
                if (rows.Length == 1) { silent.Add(trait); continue; }
                Assert.AreEqual(2, rows.Length, at); StringAssert.StartsWith(Baskin.RegionTraits[trait].Name + ": ", rows[0].Text); if (trait == "devriye") Assert.AreEqual(1, B.EnemyMove);
            }
            CollectionAssert.AreEquivalent(new[] { "guvenli", "takviye", "zirhli", "fabrika", "sis" }, silent);
            DeskLoc.Instance.SetLanguage(DeskLang.En); Assert.AreEqual("Threat 2: 3 machines in every wave.", Say(Board("weu", "savunma", 2), "REGION").Single());
        }

        /// <summary>Çağrı anteni önceki bir baskında kırıldıysa oda eksik makineyle kurulur: başlangıçtaki makineleri sayan cümleler yazılmaz. Bölgesiz örnek tahtada bölüm yok.</summary>
        [Test]
        public void BrokenAntenna_SilencesTheMachineCount()
        {
            int tried = 0;
            foreach (var place in Places) for (int tier = 1; tier <= 2; tier++)
            {
                var whole = Board(place, null, tier, device: "anten"); if (whole == null) continue;
                var B = Board(place, null, tier, device: "anten", mark: FacilityMarks.Device); tried++; string at = place + " " + tier; Assert.AreEqual(Machines(whole) - 1, Machines(B), at); string trait = GameData.Region(place).Trait;
                Assert.AreEqual(2, Say(whole, "BÖLGE").Length, at); var said = Say(B, "BÖLGE"); Assert.AreEqual(trait == "takviye" ? 0 : 1, said.Length, at); Assert.IsFalse(said.Any(s => s.Contains("Tehdit")), at);
            }
            Assert.Greater(tried, 3); Assert.IsNull(Group(Baskin.Create(new RaidParams { Seed = 5 }), "BÖLGE"));
        }

        /// <summary>Önceki baskınların izi özelliğin eklediğini geri aldıysa cümlesi yazılmaz (saldırı, ikmal, savunma): kopya dolabı ve soğutma ünitesinde ilk iz, "fazladan
        /// duvar"da üçüncü. Yazıldığında tahtada gerçekten fazlası var: özelliği yapı olmayan bölgenin odasına ya da odanın serpiştirme öncesi taslağına göre. Tehdidin cümlesi kalır.</summary>
        [Test]
        public void PastRaidsMarks_SilenceTheTraitTheyUndid()
        {
            var draft = typeof(FacilityRoom).GetField("DraftRows", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (var (place, kind, extra, enough) in new[] { ("sea", FacilityMarks.Spawner, 1, 1), ("ru", FacilityMarks.Cool, 2, 1), ("eeu", FacilityMarks.Wall, 1, 3) }) foreach (var duty in Duties) for (int marks = 0; marks <= 3; marks++)
            {
                var B = Board(place, duty, 1, mark: kind, marks: marks); string at = place + " " + duty + " " + marks + " iz", trait = GameData.Region(place).Trait; Assert.AreEqual(Standing(Board(place, duty, 1), kind) - marks, Standing(B, kind), at + ": iz uygulandı");
                int usual = kind == FacilityMarks.Wall ? ((string[])draft.GetValue(B.Room)).Sum(r => r.Count(c => c == '#')) : Standing(Board("weu", duty, 1), kind);
                int here = kind == FacilityMarks.Wall ? B.Cells.Cast<Baskin.Cell>().Count(c => c.T == "wall") : Standing(B, kind); var said = Say(B, "BÖLGE"); // taslağın '#'i kepengin ve sandığın karesini de sayar
                bool told = said.Any(s => s.StartsWith(Baskin.RegionTraits[trait].Name + ": "));
                Assert.AreEqual(marks < enough && !(duty == "savunma" && trait == "fabrika"), told, at); if (told) Assert.GreaterOrEqual(here, usual + extra, at + ": cümlenin dediği tahtada"); StringAssert.StartsWith("Tehdit 1: ", said.Last(), at);
            }
        }

        /// <summary>Plandaki bütün kopya dolapları önceki baskınlarda kırıldıysa makine uyanmaz: "turda iki uyanma" diyen tehdit cümlesi yazılmaz; uyanmadan söz etmeyen kademede kalır.</summary>
        [Test]
        public void NoCabinetLeft_SilencesTheWakingThreat()
        {
            foreach (var place in new[] { "oc", "sea" }) for (int tier = 1; tier <= 4; tier++)
            {
                int all = Standing(Board(place, "sunucu", tier), FacilityMarks.Spawner); Assert.Greater(all, 1);
                foreach (int marks in new[] { all - 1, all })
                {
                    var B = Board(place, "sunucu", tier, mark: FacilityMarks.Spawner, marks: marks); bool told = Say(B, "BÖLGE").Any(s => s.StartsWith("Tehdit ")); string at = place + " " + tier + " " + marks + " iz"; Assert.AreEqual(tier < 3 || marks < all, told, at);
                    B.Units.RemoveAll(u => u.Side == 'e'); B.Spawns.Clear(); B.Ev = null; Assert.IsTrue(Baskin.EndTurn(B)); Assert.AreEqual(marks < all, B.Spawns.Count > 0, at + ": tahtada yer varken uyanma yeri");
                }
            }
        }

        /// <summary>Soğutma vanası önceki bir baskında kırıldıysa sunucu görevinde hedef dolap eksik canla kurulur: "bir canı fazla" yazılmaz. İkmalde vana cana dokunmaz, cümle kalır.</summary>
        [Test]
        public void BrokenValve_SilencesTheArmouredCabinet()
        {
            foreach (var duty in new[] { "sunucu", "ikmal" })
            {
                int usual = Target(Board("ru", duty, 1, plain: true, device: "vana")).Max;
                foreach (var mark in new[] { null, FacilityMarks.Device })
                {
                    var B = Board("ru", duty, 1, device: "vana", mark: mark, trait: "zirhli"); bool told = Say(B, "BÖLGE").Any(s => s.StartsWith("Zırhlı dolap: ")); string at = duty + " " + mark;
                    Assert.AreEqual(mark == null || duty == "ikmal", told, at); Assert.AreEqual(told, Target(B).Max == usual + 1, at);
                }
            }
        }

        // ---------- AKLINDA TUT ----------
        /// <summary>Dört ders her zaman yazılır (sonuncusu kaybetme kuralı); uyanmanınki ve donanımınki saldırıda; sıra plandaki gibi.</summary>
        [Test]
        public void Lessons_FollowTheBoard()
        {
            foreach (var place in Places) foreach (var duty in Duties)
            {
                var B = Board(place, duty, 2); if (B == null) continue; string at = place + " " + duty; var said = Say(B, "AKLINDA TUT"); bool attack = duty != "savunma";
                StringAssert.StartsWith(Intent, said[0]); StringAssert.StartsWith(Preview, said[1]); StringAssert.StartsWith(Falls, said[2]); StringAssert.StartsWith(Loss, said[3]);
                foreach (var lesson in new[] { Wake, Device }) Assert.AreEqual(attack, said.Any(s => s.StartsWith(lesson)), at + ": " + lesson); if (!attack) Assert.AreEqual(4, said.Length, at);
                var order = new[] { Intent, Preview, Falls, Loss, Wake, Device, Event }; CollectionAssert.IsOrdered(said.Select(s => System.Array.FindIndex(order, s.StartsWith)).ToArray(), at); Assert.IsTrue(Group(B, "AKLINDA TUT").Rows.All(r => r.Icon == RaidRoomRuleIcon.Lesson));
            }
        }

        /// <summary>Uyanma dersi: işaretli uyanma karesi ya da ayakta kopya dolabı varken. Dolapların hepsi (bu baskında ya da önceki baskınlarda) kırıldıysa makine uyanmaz, ders yazılmaz.</summary>
        [Test]
        public void WakeLesson_NeedsACabinetOrAMarkedTile()
        {
            bool Told(Baskin.BState b) => Say(b, "AKLINDA TUT").Any(s => s.StartsWith(Wake));
            foreach (var place in new[] { "oc", "sea" })
            {
                var B = Board(place, "sunucu", 3); Assert.IsNotEmpty(B.Spawns, place); Assert.IsTrue(Told(B), place); int all = Standing(B, FacilityMarks.Spawner);
                foreach (var c in B.Cells) if (c.O?.K == "spawner") c.O = null;
                Assert.IsTrue(Told(B), place + ": işaretli kare duruyor, makine bu tur uyanacak"); B.Units.RemoveAll(u => u.Side == 'e'); B.Ev = null; Assert.IsTrue(Baskin.EndTurn(B)); Assert.AreEqual((true, 2), (Machines(B) > 0, B.SpawnPerTurn), place + ": işaretliler uyandı"); Assert.IsEmpty(B.Spawns, place); Assert.IsFalse(Told(B), place + ": dolap kalmadı");
                Assert.IsTrue(Told(Board(place, "sunucu", 3, mark: FacilityMarks.Spawner, marks: all - 1)), place); Assert.IsFalse(Told(Board(place, "sunucu", 3, mark: FacilityMarks.Spawner, marks: all)), place + ": önceki baskınlarda");
            }
        }

        /// <summary>Kaybetme dersi Core'un dediği (kayıt 27): kırk sakin tur baskını bitirmez; bütün uzmanlar düşünce ya da son istasyon yıkılınca kaybedilir. Kaçışta da yazılır,
        /// donanımınki yazılmaz.</summary>
        [Test]
        public void LossLesson_IsWhatCoreDoes()
        {
            foreach (var (place, duty) in new[] { ("weu", "sunucu"), ("weu", "ikmal"), ("weu", "savunma"), (GameData.MarsId, "sunucu") })
            {
                string at = place + " " + duty; Baskin.BState Quiet() { var b = Board(place, duty, 2); FacilityDeskKit.Calm(b); b.Ev = null; return b; }
                string said = Say(Quiet(), "AKLINDA TUT").Single(s => s.StartsWith(Loss)); StringAssert.Contains("Üç telsiz istasyonu", said); StringAssert.Contains("bütün uzmanlar", said);
                var B = Quiet(); if (duty != "savunma") { for (int t = 0; t < 40; t++) { FacilityDeskKit.Calm(B); Assert.IsTrue(Baskin.EndTurn(B), at); } Assert.AreEqual(("player", 41), (B.Phase, B.Turn), at + ": tur sınırı yok"); }

                var fallen = Quiet(); foreach (var u in fallen.Units.Where(Baskin.IsSpecialist)) { u.Hp = 0; u.Dead = true; }
                Assert.IsTrue(Baskin.EndTurn(fallen)); Assert.AreEqual("lost", fallen.Phase, at); StringAssert.Contains("Ekibin tamamı", fallen.OutcomeReason, at);

                // Son istasyonun yanındaki makine vurur; öbür ikisi kaldırılmış
                var cut = Quiet(); var all = Baskin.Stations(cut); Assert.AreEqual(3, all.Count, at); bool struck = false;
                foreach (var (x, y, o) in all)
                {
                    for (int d = 0; d < 4 && !struck; d++)
                    {
                        int fx = x - Baskin.Dirs[d][0], fy = y - Baskin.Dirs[d][1];
                        if (fx < 0 || fy < 0 || fx >= Baskin.N || fy >= Baskin.N || Baskin.CellAt(cut, fx, fy).T != "floor" || Baskin.CellAt(cut, fx, fy).O != null || Baskin.UnitAt(cut, fx, fy) != null) continue;
                        foreach (var other in all.Where(s => s.O != o)) Baskin.CellAt(cut, other.X, other.Y).O = null; o.Hp = 1; struck = true;
                        var robot = FacilityGearTestKit.AddMachine(cut, "bakim", fx, fy); robot.Order = 1; robot.Intent = new Baskin.Intent { Kind = "melee", Dir = d, Range = 1 };
                    }
                    if (struck) break;
                }
                Assert.IsTrue(struck, at + ": istasyonun yanında boş kare"); Assert.IsTrue(Baskin.EndTurn(cut)); Assert.AreEqual("lost", cut.Phase, at); StringAssert.Contains("istasyon", cut.OutcomeReason, at);
            }
            var gone = Board("weu", "ikmal", 2); FacilityDeskKit.StartEscape(gone); var later = Say(gone, "AKLINDA TUT");
            Assert.IsTrue(later.Any(s => s.StartsWith(Loss)), "kaçışta da"); Assert.IsFalse(later.Any(s => s.StartsWith(Device)), "kaçışta donanım dersi yok"); Assert.IsTrue(later.Any(s => s.StartsWith(Wake)), "kaçışta da uyanır");
        }

        /// <summary>Donanım dersi: ayakta donanım ve ayakta Levye taşıyan (kayıt 28; bu tahtanın kadrosuz örnek kadrosunda eski "tek" türü) varken;
        /// onun yanındaki donanım gerçekten sabotaj hedefidir.</summary>
        [Test]
        public void DeviceLesson_NeedsADeviceAndTheTechnician()
        {
            bool Told(Baskin.BState b) => Say(b, "AKLINDA TUT").Any(s => s.StartsWith(Device)); int tried = 0;
            foreach (var place in Places)
            {
                var B = Board(place, "ikmal", 1) ?? Board(place, "sunucu", 1); var d = B.Room.DeviceAt.Value; Assert.IsTrue(Told(B), place); var tek = B.Units.Single(u => u.Type == "tek" && Baskin.IsSpecialist(u));
                foreach (var (x, y) in new[] { (d.X + 1, d.Y), (d.X - 1, d.Y), (d.X, d.Y + 1), (d.X, d.Y - 1) })
                    if (x >= 0 && y >= 0 && x < Baskin.N && y < Baskin.N && Baskin.CellAt(B, x, y).T == "floor" && Baskin.CellAt(B, x, y).O == null && Baskin.UnitAt(B, x, y) == null) { tek.X = x; tek.Y = y; Assert.IsTrue(Baskin.Targets(B, tek).Any(t => t.X == d.X && t.Y == d.Y), place); tried++; break; }
                var kept = Baskin.CellAt(B, d.X, d.Y).O; Baskin.CellAt(B, d.X, d.Y).O = null; Assert.IsFalse(Told(B), place + ": kırık"); Baskin.CellAt(B, d.X, d.Y).O = kept; tek.Dead = true; Assert.IsFalse(Told(B), place + ": Levye taşıyan düştü");
            }
            Assert.Greater(tried, 5);
        }

        /// <summary>Olay dersi yalnız turun sonunda bir şey yapan olaylarda: <c>Baskin.EventEnd</c>'de adımı olmayanlarda (bant, su, soğuk koridor, Katar) yazılmaz. Savunmada olay yok.</summary>
        [Test]
        public void EventLesson_OnlyWhereTheTurnsEndActs()
        {
            string source = File.ReadAllText("Assets/Corrigible/Core/Baskin.Events.cs"); int from = source.IndexOf("static void EventEnd(BState B)"), to = source.IndexOf("B.Ev.Hurt.Clear();", from); Assert.IsTrue(from > 0 && to > from);
            var acts = new HashSet<string>(Regex.Matches(source.Substring(from, to - from), "case \"(\\w+)\"").Select(m => m.Groups[1].Value)); var quiet = new List<string>();
            foreach (var place in Places) foreach (var duty in Duties)
            {
                var B = Board(place, duty, 3); if (B == null) continue; bool told = Say(B, "AKLINDA TUT").Any(s => s.StartsWith(Event));
                if (duty == "savunma") { Assert.IsNull(B.Ev, place); Assert.IsFalse(told, place); continue; }
                Assert.AreEqual(acts.Contains(B.Ev.Id), told, place + " " + B.Ev.Id); if (!told && !quiet.Contains(B.Ev.Id)) quiet.Add(B.Ev.Id);
                B.Ev = null; Assert.IsFalse(Say(B, "AKLINDA TUT").Any(s => s.StartsWith(Event)), place + ": olaysız");
            }
            CollectionAssert.AreEquivalent(new[] { "yuruyenyol", "bolme", "koridor", "katar" }, quiet);
            foreach (var id in Baskin.RegionEvents.Keys) { var B = Board("weu", "sunucu", 1); B.Ev.Id = id; Assert.AreEqual(acts.Contains(id), Say(B, "AKLINDA TUT").Any(s => s.StartsWith(Event)), id); }
        }

        // ---------- Veri kaynağı ----------
        GameObject root;
        static void Set(RaidDataSource s, string field, object value) => typeof(RaidDataSource).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(s, value);
        /// <summary>Kaynağın görünümü yeniden yazması (tahta çizilmeden; açık KURALLAR sayfası yeni durumdan kurulur).</summary>
        static void Republish(RaidDataSource s) => typeof(RaidDataSource).GetMethod("Publish", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(bool) }, null).Invoke(s, new object[] { false });

        LiveRaidDataSource Open(out Simulation sim)
        {
            root = new GameObject("Baskın sunumu"); root.SetActive(false); var s = root.AddComponent<LiveRaidDataSource>(); sim = FacilityDeskKit.New(); FacilityDeskKit.StartFirst(sim); s.OpenFacilityForValidation(sim); return s;
        }

        /// <summary>Kart ilk sayfayla açılır, o baskında son sayfayı hatırlar, yeni tahtada ilk sayfaya döner (Ek5-V417). Sayfa yalnız kart açıkken çevrilir; kayda yazılmaz.</summary>
        [Test]
        public void ThePage_IsRememberedForThisRaidOnly()
        {
            var s = Open(out var sim); int commands = sim.Record.commands.Count; s.TurnRules(true); Assert.IsFalse(s.Current.RulesRoom, "kart kapalı"); Assert.IsEmpty(s.Current.RoomRules);
            s.Panel("rules"); Assert.IsTrue(s.Current.RulesOpen); Assert.IsFalse(s.Current.RulesRoom, "kapalıyken çevrilmedi"); Assert.IsNotEmpty(s.Current.RoomRules);
            s.TurnRules(true); Assert.IsTrue(s.Current.RulesRoom); s.TurnRules(true); Assert.IsTrue(s.Current.RulesRoom, "baştan sona dolanmaz"); s.Panel("rules"); Assert.IsFalse(s.Current.RulesOpen); s.Panel("rules"); Assert.IsTrue(s.Current.RulesRoom, "hatırlanır");
            s.Cancel(); Assert.IsFalse(s.Current.RulesOpen, "Esc kapatır"); s.Panel("log"); s.TurnRules(false); s.Panel("rules"); Assert.IsTrue(s.Current.RulesRoom, "telsiz açıkken çevrilmez"); s.TurnRules(false); Assert.IsFalse(s.Current.RulesRoom); s.TurnRules(true);
            Assert.AreEqual(commands, sim.Record.commands.Count, "kayda yazılmaz"); s.OpenFacilityForValidation(sim); s.Panel("rules"); Assert.IsFalse(s.Current.RulesRoom, "yeni tahta");
        }

        /// <summary>Makine evresinde makineler ekrandaki tahtadan okunur.</summary>
        [Test]
        public void DuringTheMachinesPhase_TheShownBoardIsRead()
        {
            var s = Open(out _); s.Panel("rules"); s.TurnRules(true); string[] Told(string head) => s.Current.RoomRules.SingleOrDefault(g => g.Head == head)?.Rows.Select(r => r.Text).ToArray() ?? new string[0];
            var before = Told("MAKİNELER"); Assert.IsNotEmpty(before); Set(s, "machineBefore", s.State.Clone()); Set(s, "executing", true);
            s.State.Units.Add(Foe("itki", 950)); s.State.Escape = true; Republish(s); CollectionAssert.AreEqual(before, Told("MAKİNELER"), "henüz görünmeyen makine söylenmez"); Assert.IsTrue(Told("AKLINDA TUT").Any(l => l.StartsWith(Device)), "kaçış da görünmedi");
            Set(s, "executing", false); Republish(s); Assert.AreEqual(before.Length + 1, Told("MAKİNELER").Length); Assert.IsFalse(Told("AKLINDA TUT").Any(l => l.StartsWith(Device)), "kaçış görününce ders kalkar");
        }
    }
}
