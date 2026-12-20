using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;
using static Corrigible.Tests.FacilityKit;

namespace Corrigible.Tests
{
    /// <summary>
    /// Tesis baskınının oda zinciri, Ek 5'in tek odasıyla (Ek5-A2): emrin tek odası (saldırı odası, dizin 3) ve zincirin tek adımı,
    /// açılışın oda tahtasıyla ve Ek5-A1'in kit açılışıyla eşdeğerliği (saldırı ve savunma), oda tohumları, tek odalı savunmanın
    /// kurulumu, kadronun ve makinelerin başlangıç kareleri, raporun düşeni ve hakları kaydı, kaçışın sonu (sunucu kazanır, ikmal yük
    /// ister), süre sonları ve geri çekilme, hazırlık etkilerinin tahtaya uygulanışı (pano, anten, vana), vana kuralı (yalnız
    /// Teknisyen'in sabotajı kapatır), donanımın kırılışı ve makinelerin donanıma bakışı, sonucun tek rapordan türeyişi
    /// ve simülasyon tarafı (emir, RNG, taşınmayan düşenin ölümü, kit
    /// kaderleri). Düşen kişi, sürükleme ve ölüm kuralının ayrıntısı <see cref="FacilityFallenTests"/>'te.
    /// Sürüm 15'in üç odalı zinciri (geçit ve GEÇ, dönüş odası, temiz oda, tesisin girişi, giriş ve ara odanın süre sonu, takipli
    /// geçiş, savunmanın üç odası) Ek 5'te yoktur; kapı ve bitiş kuralı Ek5-A3a'nın, donanımın aynı oda kuralı Ek5-A3c'nin testlerindedir.
    /// Motor testleri aksi yazılmadıkça olaysız kurulur ve makineleri kapatır (<see cref="FacilityKit.Calm"/>).
    /// </summary>
    public class FacilityChainTests
    {
        static Balance B0 => Bal(events: false);

        /// <summary>Kanadın tek odasının (saldırı odası) zincirle açılan tahtası; olaysız varsayılan.</summary>
        static (RaidParams P, List<RoomReport> Reps, Baskin.BState B) Attack(IReadOnlyList<FacilityRoom> wing, int seed = 11, int tier = 1, bool events = false)
        {
            var p = Params(wing, seed, tier, events);
            var reps = new List<RoomReport>();
            return (p, reps, Open(p, reps, Bal(events)));
        }

        /// <summary>
        /// Odayı kaçışla bitirir (kapı kuralından bağımsız): kaçış başlamadıysa başlatılır (<see cref="StartEscape"/>), makineler kalkar,
        /// ayaktakiler kapıdan çıkar, oda biter. Rapor dosyalanır.
        /// </summary>
        static RoomReport Finish(RaidParams p, List<RoomReport> reps, Baskin.BState B)
        {
            if (!B.Escape) StartEscape(B);
            Calm(B);
            ToGate(B);
            Assert.AreNotEqual("player", B.Phase, "ekip çıkınca oda biter: " + B.Room?.Id);
            return File(p, reps, B);
        }

        static bool In(int x, int y) => x >= 0 && y >= 0 && x < Baskin.N && y < Baskin.N;
        static bool Same(Baskin.Pt a, Baskin.Pt b) => a.X == b.X && a.Y == b.Y;
        static bool Free(Baskin.BState B, int x, int y) =>
            In(x, y) && Baskin.CellAt(B, x, y).T != "wall" && Baskin.CellAt(B, x, y).O == null && Baskin.UnitAt(B, x, y) == null;
        static List<Baskin.Unit> Foes(Baskin.BState B) => B.Units.Where(u => u.Side == 'e' && !u.Dead).ToList();

        /// <summary>Testin kendi BFS'i: duvar ve nesne geçilmez, birimler sayılmaz; kaynak geçilmez olsa da başlar.</summary>
        static int[,] Walk(Baskin.BState B, IEnumerable<Baskin.Pt> from, bool sourceAlways = false)
        {
            var d = new int[Baskin.N, Baskin.N];
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) d[y, x] = -1;
            var q = new Queue<Baskin.Pt>();
            foreach (var f in from)
                if (sourceAlways || Baskin.CellAt(B, f.X, f.Y).T != "wall" && Baskin.CellAt(B, f.X, f.Y).O == null) { d[f.Y, f.X] = 0; q.Enqueue(f); }
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                foreach (var dd in Baskin.Dirs)
                {
                    int x = p.X + dd[0], y = p.Y + dd[1];
                    if (!In(x, y) || d[y, x] >= 0 || Baskin.CellAt(B, x, y).T == "wall" || Baskin.CellAt(B, x, y).O != null) continue;
                    d[y, x] = d[p.Y, p.X] + 1;
                    q.Enqueue(new Baskin.Pt(x, y));
                }
            }
            return d;
        }

        // ---------- Tek oda ve tek adım ----------
        /// <summary>
        /// Ek5-A2: emirde kanadın tek odası (saldırı odası, dizin 3); zincirin tek adımı onun gidişidir (saldırı ve savunma), bir rapor
        /// gelince baskın biter: her bitiş (geçiş, kazanç, kayıp) son rapordur, sonraki oda açılmaz. Sürüm 15'in üç odalı emri tesis
        /// baskını değildir.
        /// </summary>
        [Test]
        public void Chain_SingleRoom_OneStep_AttackAndDefense()
        {
            foreach (var wing in Wings)
                foreach (bool defense in new[] { false, true })
                {
                    Assert.AreEqual(1, wing.Count, wing[0].Id + ": kanadın tek odası");
                    var p = Params(wing, 21, 1, false);
                    if (defense) p.Mode = "defense";
                    string at = wing[0].Id + (defense ? " savunma" : " saldırı");
                    Assert.IsTrue(RaidChain.IsFacility(p), at);
                    Assert.AreEqual(FacilityMaps.AttackIndex, RaidChain.AttackRoom(p), at);
                    Assert.AreEqual(wing[0].Id, RaidChain.RoomIdAt(p, FacilityMaps.AttackIndex), at);
                    Assert.IsNull(RaidChain.RoomIdAt(p, 1), at + ": giriş odası emirde yok");
                    Assert.IsNull(RaidChain.RoomIdAt(p, 2), at + ": ara oda emirde yok");
                    var none = new List<RoomReport>();
                    Assert.AreEqual(new RoomStep(FacilityMaps.AttackIndex), RaidChain.Next(p, none).Value, at);
                    foreach (var end in new[] { "won", "lost" })
                    {
                        var r = Rep(FacilityMaps.AttackIndex, end: end, squad: RaidChain.SquadCount(p));
                        Assert.IsTrue(RaidChain.EndsHere(p, none, r), at + ": " + end + " son rapor");
                        var one = new List<RoomReport> { r };
                        Assert.IsNull(RaidChain.Next(p, one), at + ": " + end + " sonrası yok");
                        Assert.Throws<InvalidOperationException>(() => RaidChain.Open(B0, Plan79, p, one), at + ": " + end);
                    }
                }
            var old = Params(Wings[0], 21);
            old.Rooms = Enumerable.Range(1, 3).Select(i => FacilityMaps.RoomId(old.SectorId, i)).ToList();
            Assert.IsFalse(RaidChain.IsFacility(old), "sürüm 15'in üç odalı emri");
            Assert.Throws<InvalidOperationException>(() => RaidChain.Open(B0, Plan79, old, new List<RoomReport>()));
            Assert.IsFalse(RaidChain.IsFacility(new RaidParams()), "odasız emir");
            Assert.IsFalse(RaidChain.IsFacility(null));
        }

        [Test]
        public void Open_FirstRoom_IsCreateRoomOfAttackRoom([Values(1, 3)] int tier)
        {
            int n = 0;
            foreach (var wing in Wings)
            {
                var room = wing[0];
                Assert.AreEqual(FacilityMaps.AttackIndex, room.Index, room.Id);
                Assert.AreEqual(RoomType.Target, room.Type, room.Id);
                var p = Params(wing, 500 + n++, tier);
                var b = Bal();
                var B = RaidChain.Open(b, Plan79, p, new List<RoomReport>());
                var C = Baskin.CreateRoom(p, room, FacilityMaps.Setup(b, room, RaidChain.RoomSeed(p.Seed, FacilityMaps.AttackIndex)));
                Assert.AreEqual(Baskin.Signature(C), Baskin.Signature(B), room.Id);
                Assert.AreSame(room, B.Room, room.Id);
                var team = B.Units.Where(u => u.Side == 'p').OrderBy(u => u.Id).ToList();
                CollectionAssert.AreEqual(Enumerable.Range(0, team.Count).ToList(), team.Select(u => u.Slot).ToList(), room.Id + ": kadro sırası");
                Assert.IsTrue(B.Units.Where(u => u.Side == 'e').All(u => u.Slot == -1), room.Id + ": makinede Slot −1");
                Assert.AreEqual(room.West.Count, B.Exits.Count, room.Id);
                for (int i = 0; i < B.Exits.Count; i++) Assert.IsTrue(Same(room.West[i], B.Exits[i]), room.Id + ": çıkışlar batı girişi");
            }
        }

        /// <summary>
        /// Ek5-A1 devri (Düzeltmeler 2, madde 3): tek odalı emirde raporsuz <see cref="RaidChain.Open"/>'ın tahtası Ek5-A1'in geçici kit
        /// dalının açtığı tahtanın (<see cref="OpenAttack"/>) aynısıdır: imza ve bütün alanların yansımalı dökümü, saldırıda ve savunmada.
        /// </summary>
        [Test]
        public void Open_SingleRoom_EqualsKitAttackOpening()
        {
            int n = 0;
            foreach (var wing in Wings)
                foreach (bool defense in new[] { false, true })
                    foreach (int tier in new[] { 1, 3 })
                    {
                        var p = Params(wing, 700 + n++, tier);
                        if (defense) p.Mode = "defense";
                        var b = Bal();
                        var chain = RaidChain.Open(b, Plan79, p, new List<RoomReport>());
                        var kit = OpenAttack(p, b);
                        string at = $"{wing[0].Id} {(defense ? "savunma" : "saldırı")} k{tier}";
                        Assert.AreEqual(defense, Baskin.IsDefense(chain), at);
                        Assert.AreEqual(Baskin.Signature(kit), Baskin.Signature(chain), at);
                        Assert.AreEqual(FullDump(kit), FullDump(chain), at);
                    }
        }

        [Test]
        public void RoomSeeds_AreMixes()
        {
            foreach (int seed in new[] { 0, 1, 12345, -77, int.MaxValue })
            {
                var all = new List<int>();
                foreach (int room in new[] { 1, 2, 3 })
                {
                    int s = RaidChain.RoomSeed(seed, room);
                    Assert.AreEqual(unchecked((int)Rng.Mix((uint)seed, (uint)(room * 2))), s, $"{seed} {room}");
                    all.Add(s);
                }
                CollectionAssert.AllItemsAreUnique(all, seed.ToString());
            }
        }

        /// <summary>
        /// Ek5-S8 (a): savunma da tek oda. Kurulum: başlangıç turu 1, taşınan ve terk yok, süre savunmanın süresi, dalga
        /// takviminin dalgalarının hepsi bu odaya. Tahta savunma tahtasıdır ve emrin odasıdır. Tahtanın kendi
        /// kuralları (röle, ekip, dalganın geldiği kare) Ek5-A3b'de.
        /// </summary>
        [Test]
        public void Defense_SingleRoom_TurnOne_AllWavesHere()
        {
            foreach (var wing in Wings)
                foreach (int tier in new[] { 1, 3 })
                {
                    var p = Params(wing, 31, tier, false);
                    p.Mode = "defense";
                    var b = Bal(false);
                    string at = wing[0].Id + " k" + tier;
                    var s = RaidChain.Setup(b, wing[0], p, Plan79);
                    Assert.IsTrue(s.Defense, at);
                    Assert.AreEqual(RaidChain.DefenseTurns(b), s.Turns, at);
                    Assert.AreEqual(RaidChain.DefenseRelayHp(b, p.Perks), s.RelayHp, at);
                    var all = RaidChain.DefenseSchedule(b, p.Tier);
                    Assert.AreEqual(RaidChain.DefenseWaveCount(b), all.Count, at);
                    CollectionAssert.AreEqual(all.Select(w => $"{w.N}:{w.Depart}:{w.Arrive}:{w.Count}").ToList(),
                        s.Waves.Select(w => $"{w.N}:{w.Depart}:{w.Arrive}:{w.Count}").ToList(), at + ": dalgaların hepsi tek odaya");
                    var B = RaidChain.Open(b, Plan79, p, new List<RoomReport>());
                    Assert.IsTrue(Baskin.IsDefense(B), at);
                    Assert.AreSame(wing[0], B.Room, at);
                    Assert.AreEqual(1, B.Turn, at);
                }
        }

        // ---------- Başlangıç kareleri ve rapor ----------
        /// <summary>Kadro saldırı odasının batı girişinde (sürüm 16: kapı D8/E8, Katar'da H5/H4) başlar, üçüncü kişi girişe yürüme uzaklığı en
        /// küçük boş zemine (geçit, menfez, parça ve döküm oluğu karesi değil).</summary>
        [Test]
        public void AttackRoom_SquadOnWestThenNearest()
        {
            foreach (var wing in Wings)
            {
                var p = Params(wing, 41, 1, true);
                var B = Open(p, new List<RoomReport>());
                var room = B.Room;
                var team = Standing(B);
                Assert.AreEqual(3, team.Count, room.Id);
                Assert.IsTrue(Same(room.West[0], new Baskin.Pt(team[0].X, team[0].Y)), room.Id);
                Assert.IsTrue(Same(room.West[1], new Baskin.Pt(team[1].X, team[1].Y)), room.Id);
                var s = Walk(B, room.West);
                var parts = room.Event != null ? new HashSet<int>(room.PartTiles(3)) : new HashSet<int>();
                (int x, int y)? best = null;
                for (int y = 0; y < Baskin.N; y++)
                    for (int x = 0; x < Baskin.N; x++)
                    {
                        var c = B.Cells[y, x];
                        if (c.T != "floor" || c.O != null || c.Door != 0 || c.Vent != 0 || c.Melt || parts.Contains(y * Baskin.N + x) || s[y, x] < 0) continue;
                        if (room.West.Take(2).Any(w => w.X == x && w.Y == y)) continue;
                        if (best == null || s[y, x] < s[best.Value.y, best.Value.x]) best = (x, y);
                    }
                Assert.AreEqual(best, (team[2].X, team[2].Y), room.Id + ": üçüncü kişi");
            }
        }

        [Test]
        public void Machines_DoNotStartOnSquadTiles([Range(1, 20)] int seed)
        {
            foreach (var wing in Wings)
            {
                var p = Params(wing, seed * 7919, seed % 2 == 0 ? 3 : 1, true);
                var room = wing[0];
                var B = Open(p, new List<RoomReport>());
                var squad = B.Units.Where(u => u.Side == 'p').ToList();
                Assert.AreEqual(RaidChain.SquadCount(p), squad.Count(Baskin.IsSpecialist), room.Id);
                foreach (var e in B.Units.Where(u => u.Side == 'e'))
                {
                    Assert.IsFalse(squad.Any(u => u.X == e.X && u.Y == e.Y), $"{room.Id}: makine kadro karesinde");
                    Assert.IsFalse(room.West.Any(t => t.X == e.X && t.Y == e.Y), $"{room.Id}: makine batı girişinde");
                }
            }
        }

        /// <summary>Tek rapor kadroyu tahtadan yazar: can, plaka, EMP hakkı ve dinamit hakkı; düşen kişinin durumu, düştüğü oda (saldırı odasının
        /// dizini) ve karesi.</summary>
        [Test]
        public void Report_RecordsTheFallen_AndCharges()
        {
            var wing = Wings[4];
            var p = Params(wing, 31, 1, false);
            p.Squad = new List<SquadSlot>
            {
                new SquadSlot { Type = "tek", Hp = 3, Armor = 1 },
                new SquadSlot { Type = "emp", Hp = 4, EmpBoosts = 2, EmpBoostDamage = 1 },
                new SquadSlot { Type = "maden", Hp = 3 },
                new SquadSlot { Type = "ana", Hp = 3 },
            };
            p.DynamiteCharges = 2;
            var reps = new List<RoomReport>();
            var B = Open(p, reps, B0);
            Calm(B);
            var tek = BySlot(B, 0); var emp = BySlot(B, 1); var maden = BySlot(B, 2); var ana = BySlot(B, 3);
            Assert.AreEqual(2, emp.EmpBoosts);
            Assert.AreEqual(2, maden.Charges);
            tek.Hp = 1; tek.Armor = 0;
            emp.EmpBoosts = 1;
            maden.Charges = 1;
            ana.Dead = true; ana.Hp = 0;
            int ax = ana.X, ay = ana.Y;
            var r = Finish(p, reps, B);
            Assert.IsTrue(r.Last, "tek rapor son rapordur");
            Assert.AreEqual(FacilityMaps.AttackIndex, r.Room);
            Assert.IsFalse(r.Return);
            Assert.AreEqual("d", r.Team[3].State);
            Assert.AreEqual(FacilityMaps.AttackIndex, r.Team[3].Fell, "düştüğü oda saldırı odasının dizini");
            Assert.AreEqual(ax, r.Team[3].X);
            Assert.AreEqual(ay, r.Team[3].Y);
            Assert.AreEqual(0, r.Team[3].Hp);
            Assert.AreEqual(1, r.Team[0].Hp);
            Assert.AreEqual(0, r.Team[0].Armor);
            Assert.AreEqual(1, r.Team[1].Emp);
            Assert.AreEqual(1, r.Team[2].Charges);
            Assert.IsTrue(r.Team.Take(3).All(m => m.State == "a"));
            Assert.IsNull(RaidChain.Next(p, reps));
        }

        // ---------- Kaçışın sonu ----------
        /// <summary>Kaçışın sonu (kapı kuralından bağımsız): sunucu görevi kazanır (yük yok), ikmal yük ister (taşıyıcı düşerse yük kaybolur);
        /// rapor son rapordur, sonuç rapordan.</summary>
        [Test]
        public void Escape_ServerWins_LootNeedsCargo()
        {
            foreach (var sector in new[] { "na_3", "sa_3", "na_1", "sa_1" })
                foreach (bool lose in new[] { false, true })
                {
                    var wing = Wing(sector);
                    var p = Params(wing, 71, 1, false);
                    bool loot = p.MissionKind == "loot";
                    if (lose && !loot) continue;
                    var reps = new List<RoomReport>();
                    var H = Open(p, reps, B0);
                    StartEscape(H); Calm(H);
                    if (lose) { var c = H.Units.First(u => u.Id == H.Carrier); c.Dead = true; c.Hp = 0; }
                    var h = Finish(p, reps, H);
                    Assert.IsTrue(h.Last, sector);
                    Assert.IsNull(RaidChain.Next(p, reps));
                    if (!loot) { Assert.IsTrue(h.Success, sector); Assert.AreEqual(-1, h.Cargo); }
                    else if (!lose) { Assert.AreEqual(0, h.Cargo); Assert.IsTrue(h.Success, sector + ": yük çıktı"); }
                    else { Assert.AreEqual(-2, h.Cargo); Assert.IsFalse(h.Success, sector + ": yük kayboldu"); }
                    Assert.AreEqual(h.Success, RaidChain.Result(p, reps).Success);
                }
        }

        // ---------- Süre ve geri çekilme ----------
        static void RunOut(Baskin.BState B)
        {
            for (int guard = 0; guard < 20 && B.Phase == "player"; guard++) Assert.IsTrue(Baskin.EndTurn(B));
        }

        [Test]
        public void Timeout_Target_AsToday()
        {
            var today = new[]
            {
                Loc.T("Süre doldu: YZ ikmal deposunu kilitledi."), Loc.T("Süre doldu: YZ çekirdeğini binadan taşıdı."),
                Loc.T("Süre doldu: YZ sunucularını yedekledi ve binayı kilitledi."),
            };
            foreach (var wing in Wings.Take(6))
            {
                var (p, reps, H) = Attack(wing, 93);
                Calm(H);
                RunOut(H);
                Assert.AreEqual("lost", H.Phase, wing[0].Id);
                Assert.IsFalse(H.Retreated);
                CollectionAssert.Contains(today, H.OutcomeReason);
                var r = File(p, reps, H);
                Assert.IsTrue(r.Last);
                Assert.IsFalse(r.Retreat);
                Assert.IsFalse(r.Success);
                Assert.AreEqual(H.MaxTurns, r.Turns);
            }
        }

        [Test]
        public void Timeout_Escape_NobodyAtGate_Ends()
        {
            foreach (var sector in new[] { "na_3", "weu_3", "na_1", "weu_1" })
            {
                var wing = Wing(sector);
                var (p, reps, H) = Attack(wing, 97);
                StartEscape(H); Calm(H);
                RunOut(H);
                bool loot = p.MissionKind == "loot";
                Assert.AreEqual(loot ? "lost" : "won", H.Phase, sector);
                var r = File(p, reps, H);
                Assert.IsTrue(r.Last);
                Assert.IsTrue(r.Team.All(m => m.State == "l"), sector);
                var res = RaidChain.Result(p, reps);
                Assert.AreEqual(!loot, res.Success);
                CollectionAssert.AreEqual(new[] { 0, 1, 2 }, res.Left, sector + ": Left dolu");
                Assert.AreEqual(3, res.Down);
            }
        }

        /// <summary>Geri çekilme yalnız kaçıştan önce: saldırı odasında geri çekilen ekip baskını kaybeder (son rapor, Retreat); kaçış
        /// başladıktan sonra geri çekilme yoktur.</summary>
        [Test]
        public void Retreat_BeforeEscapeOnly()
        {
            foreach (var wing in Wings.Take(9))
            {
                var (p, reps, B) = Attack(wing, 99);
                Assert.IsTrue(Baskin.Retreat(B), wing[0].Id);
                var r = File(p, reps, B);
                Assert.IsTrue(r.Retreat);
                Assert.IsTrue(r.Last);
                Assert.AreEqual("lost", r.End);
                Assert.IsTrue(RaidChain.Result(p, reps).Retreat);
                var (_, _, E) = Attack(wing, 99);
                StartEscape(E);
                Assert.IsFalse(Baskin.Retreat(E), wing[0].Id + ": kaçışta geri çekilme yok");
                Assert.AreEqual("player", E.Phase);
            }
        }

        // ---------- Hazırlık ----------
        // Ek 5: tek odada önceki oda raporu yoktur; kırık donanım emrin izlerinden gelir (Ek5-Y7b: Setup'ın rapor argümanı kalktı). İz başka bir
        // odanındır: hazırlık donanımın türünden kurulur, sınanan odanın tahtası izsiz kalır. Aynı odada kırılan donanımın sonraki turdan etkisi (Ek5-S9 a) Ek5-A3c'nin testlerinde.
        static RaidParams NoSafe(RaidParams p) { p.Traits.Remove("guvenli"); return p; }

        static RoomSetup SetupBroken(RaidParams p, FacilityRoom room, string device)
        {
            var other = Plan79.Rooms.First(r => r.Device == device && r.Id != room.Id);
            var kept = p.Marks;
            p.Marks = new List<FacilityMark> { new FacilityMark { Room = other.Id, Kind = FacilityMarks.Device, X = other.DeviceAt.Value.X, Y = other.DeviceAt.Value.Y, Day = 1 } };
            var s = RaidChain.Setup(B0, room, p, Plan79);
            p.Marks = kept;
            Assert.IsNull(s.Marks, "başka odanın izi bu tahtaya girmez");
            return s;
        }

        static Baskin.BState Prepared(RaidParams p, FacilityRoom room, string device) => Baskin.RoomBoard(p, room, SetupBroken(p, room, device));

        [Test]
        public void Prep_Panel_QuietTurns()
        {
            int tested = 0;
            foreach (var wing in Wings)
            {
                var room = wing[0];
                var p = NoSafe(Params(wing, 101, 1, false));
                var H = Prepared(p, room, "pano");
                Assert.AreEqual(B0.facilityPanelQuietTurns, H.QuietTurns, room.Id);
                Assert.AreEqual(0, H.Spawns.Count, room.Id + ": tur 1");
                bool spawner = Enumerable.Range(0, 64).Any(k => Baskin.CellAt(H, k % 8, k / 8).O?.K == "spawner");
                if (!spawner) continue;
                int spt = H.SpawnPerTurn;
                Calm(H);
                H.SpawnPerTurn = spt;
                Assert.IsTrue(Baskin.EndTurn(H));
                Assert.AreEqual(2, H.Turn);
                Assert.AreEqual(0, H.Spawns.Count, room.Id + ": tur 2");
                Assert.IsTrue(Baskin.EndTurn(H));
                Assert.AreEqual(3, H.Turn);
                Assert.Greater(H.Spawns.Count, 0, room.Id + ": tur 3");
                var sound = Open(p, new List<RoomReport>(), B0);
                Assert.AreEqual(0, sound.QuietTurns);
                Assert.Greater(sound.Spawns.Count, 0, room.Id + ": pano sağlamken tur 1");
                tested++;
            }
            Assert.Greater(tested, 10);
        }

        [Test]
        public void Prep_Antenna_OneMachineLess([Values(1, 3)] int tier)
        {
            int tested = 0;
            foreach (var wing in Wings)
            {
                var p = Params(wing, 103, tier, false);
                if (tier == 1 && p.Traits.Contains("takviye")) continue;
                var room = wing[0];
                var S = Baskin.RoomBoard(p, room, RaidChain.Setup(B0, room, p));
                var K = Prepared(p, room, "anten");
                Assert.AreEqual(B0.facilityAntennaMachines, SetupBroken(p, room, "anten").MachinesLess);
                int Count(Baskin.BState B) => B.Units.Count(u => u.Side == 'e');
                (int Start, int Extra) Split(Baskin.BState B)
                {
                    int first = B.Units.Where(u => u.Side == 'p').Min(u => u.Id);
                    return (B.Units.Count(u => u.Side == 'e' && u.Id < first), B.Units.Count(u => u.Side == 'e' && u.Id > first));
                }
                Assert.AreEqual(Count(S) - 1, Count(K), room.Id);
                var (s0, s1) = Split(S); var (k0, k1) = Split(K);
                if (tier == 3) { Assert.AreEqual(s0, k0, room.Id + ": başlangıç aynı"); Assert.AreEqual(s1 - 1, k1, room.Id + ": ekten"); }
                else { Assert.AreEqual(s0 - 1, k0, room.Id + ": başlangıç dronundan"); Assert.AreEqual(0, k1); }
                Assert.IsTrue(K.Units.Any(u => u.Side == 'e' && u.Type == "bakim"), room.Id + ": bakım robotu kalır");
                Assert.IsTrue(K.Log.Any(l => l.Text == Loc.F("Çağrı anteni kırık: {0} makine eksik geldi.", 1)));
                tested++;
            }
            Assert.Greater(tested, 8);
        }

        [Test]
        public void Prep_Valve_Server_TargetHpLess()
        {
            int tested = 0;
            foreach (var wing in Wings)
                foreach (bool core in new[] { false, true })
                {
                    var p = Params(wing, 107, 1, false);
                    p.MissionKind = "server";
                    p.IsCore = core;
                    p.TargetHpBonus = 1;
                    var room = wing[0];
                    var S = Baskin.RoomBoard(p, room, RaidChain.Setup(B0, room, p));
                    var setup = SetupBroken(p, room, "vana");
                    Assert.AreEqual(B0.facilityValveTargetHp, setup.TargetHpLess);
                    Assert.AreEqual(0, setup.StillTurns);
                    var K = Baskin.RoomBoard(p, room, setup);
                    Assert.AreEqual(Baskin.TargetsLeft(S).Count, Baskin.TargetsLeft(K).Count);
                    for (int i = 0; i < Baskin.TargetsLeft(S).Count; i++)
                    {
                        int hs = Baskin.TargetsLeft(S)[i].O.Hp, hk = Baskin.TargetsLeft(K)[i].O.Hp;
                        Assert.AreEqual(Math.Max(1, hs - 2), hk, room.Id);
                        Assert.AreEqual(core ? "core" : "node", Baskin.TargetsLeft(K)[i].O.K);
                        Assert.AreEqual(hk, Baskin.TargetsLeft(K)[i].O.Max);
                    }
                    tested++;
                }
            Assert.Greater(tested, 10);
        }

        [Test]
        public void Prep_Valve_Loot_MachinesStillFirstTurn()
        {
            int tested = 0, moved = 0;
            foreach (var wing in Wings.Where(w => w[0].Mission == "loot"))
            {
                var p = Params(wing, 109, 1, false);
                var room = wing[0];
                var setup = SetupBroken(p, room, "vana");
                Assert.AreEqual(B0.facilityValveStillTurns, setup.StillTurns);
                Assert.AreEqual(0, setup.TargetHpLess);
                string Spots(Baskin.BState B) => string.Join(",", B.Units.Where(u => u.Side == 'e' && !u.Dead).Select(u => $"{u.Type}{u.X}{u.Y}"));
                var start = Baskin.RoomBoard(p, room, setup);
                var H = Baskin.RoomBoard(p, room, SetupBroken(p, room, "vana"));
                Assert.AreEqual(Spots(start), Spots(H), room.Id + ": aynı kurulum aynı tahta");
                Assert.AreEqual(1, H.StillTurns);
                string before = Spots(H);
                Assert.IsTrue(Baskin.EndTurn(H));
                if (H.Phase == "player" && Spots(H) != before) moved++;
                tested++;
            }
            Assert.Greater(tested, 8);
            Assert.Greater(moved, 0, "tur 2 planında makineler yürür");
        }

        // ---------- Donanım ----------
        /// <summary>Hedef kareye EMP atışı (uzaklık 2..5, düz hat) için boş kare; yoksa null.</summary>
        static Baskin.Pt? EmpSpot(Baskin.BState B, Baskin.Pt target, Baskin.Unit skip = null)
        {
            foreach (var d in Baskin.Dirs)
                for (int k = 2; k <= 5; k++)
                {
                    int x = target.X + d[0] * k, y = target.Y + d[1] * k;
                    if (In(x, y) && Baskin.CellAt(B, x, y).T != "wall" && Baskin.CellAt(B, x, y).O == null
                        && (Baskin.UnitAt(B, x, y) == null || Baskin.UnitAt(B, x, y) == skip)) return new Baskin.Pt(x, y);
                }
            return null;
        }

        static void Ready(Baskin.Unit u) { u.Moved = false; u.Acted = false; }

        /// <summary>
        /// Soğutma vanası yalnız Teknisyen'in sabotajıyla kapanır: EMP atışı ve EMP'nin ittiği birimin çarpması vanayı kapatmaz (zırh
        /// efekti, "Soğutma vanasını yalnız Teknisyen kapatabilir." satırı); sabotaj kapatır ve rapor vanayı yazar. Sürüm 15'te ara odanın
        /// (A) vanasıyla sınanıyordu. Ek5-S69: vana Ek5-A1c'den beri saldırı odasına gelir (hedefin donanımı pano / anten / vana, her
        /// biri 1/3); plan 79'un 36 kanadından 14'ü vanalı. Eşikler (sınanan > 10, çarpma > 3) sürüm 15'teki gibi.
        /// </summary>
        [Test]
        public void Valve_OnlyTechnicianSabotage()
        {
            int tested = 0, pushed = 0;
            string immune = Loc.T("Soğutma vanasını yalnız Teknisyen kapatabilir.");
            // Ek5-A5: saldırı odasında kırılma satırı S9 (a)'nın davranışını söyler (eski "etkisi hedef odasında görülecek" tabloda kalır)
            string off = Loc.F("{0} devre dışı: etkisi sonraki turdan başlar.", Loc.T(Baskin.ObjNames["vana"]));
            foreach (var wing in Wings.Where(w => w[0].Device == "vana"))
            {
                var (p, reps, A) = Attack(wing, 111);
                Calm(A);
                var v = A.Room.DeviceAt.Value;
                Assert.AreEqual("vana", Baskin.CellAt(A, v.X, v.Y).O.K);
                Assert.AreEqual(1, Baskin.CellAt(A, v.X, v.Y).O.Hp);
                var emp = A.Units.First(u => u.Side == 'p' && u.Type == "emp");
                var spot = EmpSpot(A, v, emp);
                if (spot == null) continue;
                emp.X = spot.Value.X; emp.Y = spot.Value.Y;
                Assert.IsTrue(Baskin.DoAct(A, emp.Id, v.X, v.Y), wing[0].Id);
                Assert.AreEqual(1, Baskin.CellAt(A, v.X, v.Y).O?.Hp, wing[0].Id + ": EMP vanayı kapatmaz");
                Assert.IsTrue(A.FxList.Any(f => f.K == "armor" && f.X == v.X && f.Y == v.Y));
                Assert.IsTrue(A.Log.Any(l => l.Text == immune), wing[0].Id + ": satır 6");
                Assert.IsTrue(Baskin.Undo(A));
                // Çarpma: EMP'nin ittiği birim vanaya çarpar
                emp = A.Units.First(u => u.Side == 'p' && u.Type == "emp");
                var ana = A.Units.First(u => u.Side == 'p' && u.Type == "ana");
                int ox = ana.X, oy = ana.Y;
                foreach (var d in Baskin.Dirs)
                {
                    int bx = v.X - d[0], by = v.Y - d[1], tx = v.X - 2 * d[0], ty = v.Y - 2 * d[1];
                    if (!Free(A, bx, by) && !(ana.X == bx && ana.Y == by) || !In(tx, ty) || Baskin.UnitAt(A, tx, ty) != null && Baskin.UnitAt(A, tx, ty) != ana) continue;
                    ana.X = bx; ana.Y = by; ana.Hp = 3;
                    var es = EmpSpot(A, new Baskin.Pt(tx, ty), emp);
                    if (es == null || es.Value.X == bx && es.Value.Y == by) { ana.X = ox; ana.Y = oy; continue; }
                    emp.X = es.Value.X; emp.Y = es.Value.Y; Ready(emp);
                    Assert.IsTrue(Baskin.DoAct(A, emp.Id, tx, ty));
                    Assert.IsTrue(A.FxList.Any(f => f.K == "push" && f.Unit == ana.Id), wing[0].Id);
                    Assert.AreEqual(1, Baskin.CellAt(A, v.X, v.Y).O?.Hp, wing[0].Id + ": çarpma vanayı kapatmaz");
                    Assert.IsTrue(A.Log.Any(l => l.Text == immune));
                    pushed++;
                    break;
                }
                // Sabotaj: kapatır
                var (p2, reps2, A2) = Attack(wing, 111);
                Calm(A2);
                var tek = A2.Units.First(u => u.Side == 'p' && u.Type == "tek");
                var near = FreeNeighbor(A2, v, gateToo: true);
                Assert.IsNotNull(near, wing[0].Id);
                tek.X = near.Value.X; tek.Y = near.Value.Y;
                Assert.IsTrue(Baskin.DoAct(A2, tek.Id, v.X, v.Y), wing[0].Id);
                Assert.IsNull(Baskin.CellAt(A2, v.X, v.Y).O, wing[0].Id + ": sabotaj kapatır");
                Assert.IsTrue(A2.Log.Any(l => l.Text == off));
                Assert.AreEqual("vana", Finish(p2, reps2, A2).Device);
                tested++;
            }
            Assert.Greater(tested, 10, "vanalı saldırı odası (Ek5-S69, Ek5-A1c)");
            Assert.Greater(pushed, 3);
        }

        /// <summary>Saldırı odasının donanımı (pano ya da anten; Ek5-S9 a) her hasarla kırılır: iki EMP ya da Teknisyen'in tek sabotajı;
        /// rapor kırılan donanımı yazar. Vanalı odalar süzülür (Ek5-S69 ile saldırı odasına gelen vananın canı 1 ve kuralı ayrı:
        /// <see cref="Valve_OnlyTechnicianSabotage"/>); ilk 12 vanasız kanat sınanır (sürüm 15'te giriş odası hiç vanalı değildi).</summary>
        [Test]
        public void PanelAndAntenna_BreakByAnyDamage()
        {
            int tested = 0;
            foreach (var wing in Wings.Where(w => w[0].Device != "vana").Take(12))
            {
                var (p, reps, G) = Attack(wing);
                Calm(G);
                Assert.IsNotNull(G.Room.DeviceAt, wing[0].Id + ": saldırı odasında donanım");
                var d = G.Room.DeviceAt.Value;
                string k = G.Room.Device;
                Assert.AreEqual(2, Baskin.CellAt(G, d.X, d.Y).O.Hp, wing[0].Id);
                var emp = G.Units.First(u => u.Side == 'p' && u.Type == "emp");
                var spot = EmpSpot(G, d, emp);
                if (spot == null) continue;
                emp.X = spot.Value.X; emp.Y = spot.Value.Y;
                Assert.IsTrue(Baskin.DoAct(G, emp.Id, d.X, d.Y));
                Assert.AreEqual(1, Baskin.CellAt(G, d.X, d.Y).O?.Hp, wing[0].Id + ": bir EMP");
                Ready(emp);
                Assert.IsTrue(Baskin.DoAct(G, emp.Id, d.X, d.Y));
                Assert.IsNull(Baskin.CellAt(G, d.X, d.Y).O, wing[0].Id + ": iki EMP kırar");
                Assert.IsTrue(G.Log.Any(l => l.Text == Loc.F("{0} devre dışı: etkisi sonraki turdan başlar.", Loc.T(Baskin.ObjNames[k]))), "Ek5-A5 kırılma satırı");
                Assert.IsTrue(Baskin.Undo(G));
                Assert.IsTrue(Baskin.Undo(G));
                Assert.AreEqual(2, Baskin.CellAt(G, d.X, d.Y).O.Hp);
                var tek = G.Units.First(u => u.Side == 'p' && u.Type == "tek");
                var near = FreeNeighbor(G, d, gateToo: true);
                Assert.IsNotNull(near);
                tek.X = near.Value.X; tek.Y = near.Value.Y;
                Assert.IsTrue(Baskin.DoAct(G, tek.Id, d.X, d.Y));
                Assert.IsNull(Baskin.CellAt(G, d.X, d.Y).O, wing[0].Id + ": tek sabotaj kırar");
                Assert.AreEqual(k, Finish(p, reps, G).Device);
                tested++;
            }
            Assert.Greater(tested, 6);
        }

        [Test]
        public void Machines_DoNotAimAtDevices()
        {
            int tested = 0;
            foreach (var wing in Wings)
            {
                var (_, _, G) = Attack(wing);
                Calm(G, keep: 1);
                var dron = Foes(G).Single();
                Assert.AreEqual("dron", dron.Type);
                var dev = G.Room.DeviceAt.Value;
                G.Smart = false;
                G.StillTurns = 99;
                // Dronun dört atışından yalnız biri bir şeye (donanıma) değer; öbürleri duvar ya da boş
                (int X, int Y, int Dir)? found = null;
                for (int y = 0; y < Baskin.N && found == null; y++)
                    for (int x = 0; x < Baskin.N && found == null; x++)
                    {
                        if (!Free(G, x, y) && !(dron.X == x && dron.Y == y)) continue;
                        int devDir = -1; bool ok = true;
                        for (int dir = 0; dir < 4 && ok; dir++)
                        {
                            int cx = x, cy = y;
                            while (true)
                            {
                                cx += Baskin.Dirs[dir][0]; cy += Baskin.Dirs[dir][1];
                                if (!In(cx, cy) || Baskin.CellAt(G, cx, cy).T == "wall") break;
                                var u = Baskin.UnitAt(G, cx, cy);
                                if (u != null && u != dron) { ok = false; break; }
                                var o = Baskin.CellAt(G, cx, cy).O;
                                if (o == null) continue;
                                if (cx == dev.X && cy == dev.Y && devDir < 0) devDir = dir; else ok = false;
                                break;
                            }
                        }
                        if (ok && devDir >= 0) found = (x, y, devDir);
                    }
                if (found == null) continue;
                dron.X = found.Value.X; dron.Y = found.Value.Y; dron.Intent = null;
                Assert.IsTrue(Baskin.EndTurn(G), wing[0].Id);
                Assert.AreEqual(found.Value.X, dron.X);
                Assert.IsNotNull(dron.Intent);
                Assert.AreNotEqual(found.Value.Dir, dron.Intent.Dir, wing[0].Id + ": dron donanıma nişan almaz");
                tested++;
            }
            Assert.Greater(tested, 5);
        }

        // ---------- Sonuç ----------
        /// <summary>Sonuç tek rapordan: tur, kırılan ve ayaktaki sivil, can, plaka, geride kalan ve düşen; son rapor değilse hata. Savunmada
        /// süre raporun turu, kazanınca odada yatan çıkarılır, kaybedince kimse.</summary>
        [Test]
        public void Result_FromTheSingleReport()
        {
            var p = Params(Wings[0], 1, 1, false);
            var h = Rep(FacilityMaps.AttackIndex, end: "won"); h.Turns = 9; h.Collateral = 2; h.Civilians = 3; h.Last = true; h.Success = true;
            h.Team[0] = new RoomMember { State = "a", Hp = 2, Armor = 1 };
            h.Team[1] = new RoomMember { State = "d", Hp = 0, Armor = 0, Fell = FacilityMaps.AttackIndex };
            h.Team[2] = new RoomMember { State = "l", Hp = 0, Armor = 1, Fell = FacilityMaps.AttackIndex };
            var reps = new List<RoomReport> { h };
            Assert.IsTrue(RaidChain.EndsHere(p, new List<RoomReport>(), h));
            var res = RaidChain.Result(p, reps);
            Assert.AreEqual(9, res.Turns);
            Assert.AreEqual(2, res.Collateral);
            Assert.AreEqual(3, res.CiviliansLeft);
            CollectionAssert.AreEqual(new[] { 2, 0, 0 }, res.Hp);
            CollectionAssert.AreEqual(new[] { 1, 0, 1 }, res.Armor);
            CollectionAssert.AreEqual(new[] { 2 }, res.Left);
            Assert.AreEqual(2, res.Down);
            CollectionAssert.IsEmpty(res.Extracted, "saldırıda yerde yatan çıkarılmaz");
            Assert.IsTrue(res.Success);
            Assert.IsFalse(res.Retreat);
            Assert.AreEqual("", res.Reason);
            h.Last = false;
            Assert.Throws<InvalidOperationException>(() => RaidChain.Result(p, reps));

            var d = Params(Wings[0], 1, 1, false);
            d.Mode = "defense";
            var dr = Rep(FacilityMaps.AttackIndex, end: "won"); dr.Turns = 10; dr.Last = true; dr.Success = true;
            dr.Team[1] = new RoomMember { State = "d", Hp = 0, Fell = FacilityMaps.AttackIndex };
            var dres = RaidChain.Result(d, new List<RoomReport> { dr });
            Assert.AreEqual(10, dres.Turns, "savunmanın süresi raporun turu");
            CollectionAssert.AreEqual(new[] { 1 }, dres.Extracted, "kazanılan savunmada odada yatan çıkarılır");
            dr.Success = false; dr.End = "lost";
            CollectionAssert.IsEmpty(RaidChain.Result(d, new List<RoomReport> { dr }).Extracted, "kaybedilen savunmada kimse");
        }

        // ---------- Simülasyon ----------
        /// <summary>Baskın emri kanadın tek odasını (saldırı odası) yazar; zincir o odanın gidişinden, raporsuz başlar.</summary>
        [Test]
        public void StartRaid_SetsRooms()
        {
            var sim = Sim();
            var raid = sim.S.Raid;
            string sector = raid.Params.SectorId;
            CollectionAssert.AreEqual(new[] { FacilityMaps.RoomId(sector, FacilityMaps.AttackIndex) }, raid.Params.Rooms);
            Assert.AreEqual(0, raid.Reports.Count);
            Assert.AreEqual(new RoomStep(FacilityMaps.AttackIndex), sim.RaidRoom.Value);
            Assert.IsFalse(sim.RaidRoomsClosed);
            var B = sim.OpenRaidRoom();
            Assert.AreEqual(raid.Params.Rooms[0], B.Room.Id);
        }

        /// <summary>
        /// Tek kip (kayıt 21): ResolveRaid elle verilen sonucu yok sayar. Son oda raporlanmadan reddedilir (kayda girmez); kapanınca
        /// sonuç oda raporlarından türetilir ve kayda o yazılır: verilenin başarısı, Hp ve Down alanları girmez.
        /// </summary>
        [Test]
        public void ResolveRaid_IgnoresGivenResult_UntilLastRoom()
        {
            var sim = Sim();
            int n = sim.Record.commands.Count;
            var given = new RaidResult { Success = true, Down = 2, Hp = { 0, 0, 9 }, Armor = { 0, 0, 0 }, Reason = "elle" };
            var early = sim.ResolveRaid(given);
            Assert.IsFalse(early.Ok);
            Assert.AreEqual(Loc.T("Baskının son odası raporlanmadı."), early.Msg);
            Assert.AreEqual(n, sim.Record.commands.Count, "reddedilen sonuç kayda girmez");
            Assert.IsNotNull(sim.S.Raid);
            var G = sim.OpenRaidRoom();
            Calm(G);
            Assert.IsTrue(Baskin.Retreat(G));
            Assert.IsTrue(sim.AdvanceRaidRoom(sim.RaidRoomReport(G)).Ok);
            Assert.IsTrue(sim.RaidRoomsClosed);
            string derived = sim.FacilityRaidResult().Encode();
            var res = sim.ResolveRaid(given);
            Assert.IsTrue(res.Ok, res.Msg);
            var log = sim.S.RaidLog.Last();
            Assert.IsFalse(log.Success, "türetilmiş sonuç: saldırı odasında geri çekilme");
            Assert.AreEqual(0, log.Down);
            Assert.IsTrue(log.LiberationReward.Squad.All(o => !o.Dead && !o.Down && o.HpAfter == o.HpBefore), "verilen canlar yok sayılır");
            var cmd = sim.Record.commands.Last();
            Assert.AreEqual("raidres", cmd.kind);
            Assert.AreEqual(derived, cmd.a, "kayda türetilmiş sonuç girer");
            Assert.AreNotEqual(given.Encode(), cmd.a);
        }

        /// <summary>
        /// Simülasyonun oda raporu denetimi tek odaya göre: rapor saldırı odasının dizinini taşır (emirdeki sıra değil), başka oda ya da
        /// dönüş reddedilir; tek rapor son rapordur, ikinci rapor reddedilir. Teyp saldırı odasını öğretir.
        /// </summary>
        [Test]
        public void AdvanceRaidRoom_ChecksTheSingleRoom()
        {
            var sim = Sim();
            var p = sim.S.Raid.Params;
            int squad = RaidChain.SquadCount(p);
            Assert.AreEqual(Loc.T("Rapor bu odanın değil."), sim.AdvanceRaidRoomCheck(Rep(1, squad: squad)));
            Assert.AreEqual(Loc.T("Rapor bu odanın değil."), sim.AdvanceRaidRoomCheck(Rep(FacilityMaps.AttackIndex, ret: true, squad: squad)));
            var notLast = Rep(FacilityMaps.AttackIndex, end: "lost", squad: squad);
            Assert.AreEqual(Loc.T("Raporun son oda bilgisi tutarsız."), sim.AdvanceRaidRoomCheck(notLast));
            var r = Rep(FacilityMaps.AttackIndex, end: "lost", squad: squad);
            r.Last = true; r.Retreat = true;
            Assert.IsFalse(sim.FacilityKnown(p.Rooms[0]));
            var ok = sim.AdvanceRaidRoom(r);
            Assert.IsTrue(ok.Ok, ok.Msg);
            Assert.IsTrue(sim.FacilityKnown(p.Rooms[0]), "teyp saldırı odasını öğretir");
            Assert.IsTrue(sim.RaidRoomsClosed);
            Assert.IsNull(sim.RaidRoom);
            Assert.AreEqual(Loc.T("Baskının son odası raporlandı."), sim.AdvanceRaidRoomCheck(r));
        }

        /// <summary>
        /// Test yardımcısının kendi testi (<see cref="FacilityKit.ResolveRaid(Simulation, bool, int[])"/>; olay ve son testleri ona
        /// dayanır): her kader bileşimi baskın günlüğünde ve kadronun dönüşünde beklenen dala gider. 0 döner, 1 düşer ve ölür, 2 geride
        /// kalır ve ölür, 3 düşer ve çıkarılır (yatar); başarısızlık saldırı odasında geri çekilmedir. Ek5-A3c: kader 3'ün tek odalı
        /// karşılığı sürüklemedir (hedef odasında düşer, kaçışta ayaktaki bir uzman onu kapıdan sürükleyerek çıkarır; Body 2).
        /// </summary>
        [TestCase(true, new[] { 0, 0, 0 })]
        [TestCase(true, new[] { 1, 0, 0 })]
        [TestCase(true, new[] { 0, 2, 0 })]
        [TestCase(true, new[] { 3, 0, 0 })]
        [TestCase(true, new[] { 3, 1, 0 })]
        [TestCase(true, new[] { 2, 3, 0 })]
        [TestCase(false, new[] { 0, 0, 0 })]
        [TestCase(false, new[] { 1, 0, 0 })]
        [TestCase(false, new[] { 1, 1, 1 })]
        public void Kit_ResolveRaid_FollowsTheFates(bool success, int[] fates)
        {
            var sim = Sim();
            var squad = sim.S.Raid.Params.Squad;
            ShelterEventKit.ResolveRaid(sim, success, fates);
            Assert.IsNull(sim.S.Raid);
            var log = sim.S.RaidLog.Last();
            Assert.AreEqual(success, log.Success);
            Assert.AreEqual(fates.Count(f => f != 0), log.Down, "düşen sayısı");
            Assert.AreEqual(success, sim.LiberationSector(log.SectorId).Captured);
            var res = RaidResult.Decode(sim.Record.commands.Last().a);
            Assert.AreEqual(!success, res.Retreat, "başarısızlık geri çekilmedir");
            var outcome = log.LiberationReward.Squad;
            Assert.AreEqual(squad.Count, outcome.Count);
            for (int i = 0; i < squad.Count; i++)
            {
                var o = outcome[i];
                var person = sim.Board.Person(squad[i].PersonId);
                string at = "kadro " + i + " kader " + fates[i];
                Assert.AreEqual(fates[i] == 1 || fates[i] == 2, o.Dead, at + ": ölü");
                Assert.AreEqual(fates[i] == 1 || fates[i] == 2, !person.Alive, at + ": kişi");
                Assert.AreEqual(fates[i] == 2, o.Left, at + ": geride kaldı");
                Assert.AreEqual(fates[i] != 0, o.Down, at + ": düştü");
                Assert.AreEqual(fates[i] == 3, res.Extracted.Contains(i), at + ": çıkarıldı");
                if (fates[i] == 3) Assert.GreaterOrEqual(person.Down, 1, at + ": yatar");
                if (fates[i] == 0) Assert.AreEqual(squad[i].Hp, o.HpAfter, at + ": can");
            }
        }

        [Test]
        public void Chain_DrawsNoMainRng()
        {
            foreach (uint seed in new uint[] { 79, 3, 11 })
            {
                var sim = Sim(seed);
                uint rng = sim.S.Rng.State;
                var reps = PlayRaid(sim);
                Assert.AreEqual(1, reps.Count, seed + ": tek rapor");
                Assert.AreEqual(rng, sim.S.Rng.State, seed.ToString());
                Assert.IsNull(sim.S.Raid);
            }
        }

        /// <summary>Aşama 6 ölüm kuralı (aşama 2'nin ara kuralı "biri ayakta döndüyse düşen kurtarılır" kalktı): taşınmayan düşen ölür,
        /// ayakta dönen yaşar; bütün ekip düşerse hepsi ölür. Ek 5: saldırı odasında.</summary>
        [Test]
        public void FellOff_NotCarried_Dies()
        {
            foreach (bool survivor in new[] { true, false })
            {
                var sim = Sim();
                var squad = sim.S.Raid.Params.Squad;
                var A = sim.OpenRaidRoom();
                Calm(A);
                var fallen = BySlot(A, 1);
                fallen.Dead = true; fallen.Hp = 0;
                if (survivor) Assert.IsTrue(Baskin.Retreat(A));
                else
                {
                    foreach (var u in Standing(A)) { u.Dead = true; u.Hp = 0; }
                    Assert.IsTrue(Baskin.EndTurn(A));
                    Assert.AreEqual("lost", A.Phase);
                    Assert.AreEqual(Loc.T("Ekibin tamamı yere düştü."), A.OutcomeReason);
                }
                var r = sim.RaidRoomReport(A);
                Assert.IsTrue(r.Last);
                Assert.IsTrue(sim.AdvanceRaidRoom(r).Ok);
                Assert.IsTrue(sim.ResolveRaid(sim.FacilityRaidResult()).Ok);
                var person = sim.Board.Person(squad[1].PersonId);
                Assert.IsFalse(person.Alive, "taşınmayan düşen ölür");
                if (survivor)
                {
                    Assert.IsTrue(sim.Board.Person(squad[0].PersonId).Alive, "ayakta dönen yaşar");
                    Assert.AreEqual(0, sim.Board.Person(squad[0].PersonId).Down);
                }
                else
                {
                    Assert.IsTrue(squad.All(s => !sim.Board.Person(s.PersonId).Alive), "kimse ayakta dönmedi: düşenler ölür");
                }
            }
        }
    }
}
