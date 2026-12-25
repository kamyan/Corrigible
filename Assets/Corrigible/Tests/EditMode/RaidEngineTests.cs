using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;

namespace Corrigible.Tests
{
    /// <summary>
    /// Taktik harita motoru (<see cref="Baskin"/>): rastgelelik, ikmal baskınının tam savaşı, önizleme ve geri alma. Beklenen
    /// durumlar gerileme testi olarak korunur; kayıt 27'de (telsiz istasyonları, tur sınırı yok, yeni hedef seçimi) yeniden kilitlendi.
    /// </summary>
    public sealed class RaidEngineTests
    {
        [Test]
        public void Rng_IsMulberry32()
        {
            var r = new Rng(42);
            Assert.AreEqual(0.601103751920164, r.Next(), 1e-15);
            Assert.AreEqual(0.448290558997542, r.Next(), 1e-15);
            Assert.AreEqual(0.852465793490410, r.Next(), 1e-15);
            Assert.AreEqual(0.669734041439369, r.Next(), 1e-15);
        }

        // Test botunun oynadığı iki ikmal baskını, hamle hamle (kayıt 27): kasa açılır, yük alınır, son uzman çıkışa varınca baskın kazanılır
        // 21 Aralık 2026 (itilen makine duvara vurur, Baskin.WallHits.cs): tohum 14'te itilen dron 3. turda (2,4)'ü çatlatır, 4. turda yıkar;
        // 5. turdan sonrası elle yeniden oynandı (Analist dronu kancayla düşürür, ekip 6. turda çıkar). Tohum 99'un savaşı aynı, yalnız
        // itilen dronun çatlattığı duvar imzaya eklendi (|W53:1). 23 Aralık 2026 (duvara çarpan robot duvara bir vuruş işletir,
        // Baskin.SlamWall): tohum 99'un savaşı yine aynı; (5,3) duvarı ikinci vuruşu da alıp yıkılır (|W53:1 yerine |r53). Tohum 14 değişmedi.
        // Kayıt 28 (21 Aralık 2026, Kanca hedefi kullananın yanına kadar çeker): tohum 14'ün 3. turdan sonrası yeniden arandı (ışın araması,
        // en erken 5. tur): EMP uzmanı iter, Analist dronu kancayla yanına çekip vurur, 4. turda kancayla kapı karesine atlayıp yükle çıkar,
        // EMP uzmanı 5. turda çıkar. 24 Aralık 2026 (hedefi hattan çekilen makine önündekine vurur): tohum 14 değişmedi; tohum 99'un savaşı
        // aynı turda kazanılır, hedefi kaçan bir atış (7,7)'deki kopya dolabını kırar (spawner77 imzadan çıktı), dron37 yerine dron52 uyanır.
        [TestCase(14,
            "m4.1.2 a4.2.2 m5.1.3 a5.6.3 m6.3.2 a6.1.2 e m5.0.3 a5.5.3 m6.5.4 a6.6.4 m4.0.2 e m5.0.5 a5.5.5 m6.3.3 a6.3.5 e a5.4.5 m6.3.2 a6.0.2 e m5.0.2",
            "won|t5|c4|rs1575801039|k6|dron12:2,bakim43:0x,dron37:0x,tek02:2o,emp02:3o,ana02:1o,dron74:0x,dron65:0x,dron34:2,bakim47:2|spawner70:2,civ15:1,spawner77:2|W24:1")]
        [TestCase(99,
            "m4.1.2 a4.2.2 a5.4.1 m6.3.2 a6.1.2 e m5.0.3 a5.5.3 m6.5.4 a6.6.4 m4.0.2 e m6.6.7 a6.1.7 a5.3.3 e m6.5.4 a6.6.4 m5.0.6 a5.5.6 e m6.4.2 a6.0.2 m5.0.5 a5.5.5 e m5.0.2",
            "won|t6|c4|rs1575801124|k6|dron43:0x,bakim65:0x,dron27:0x,tek02:2o,emp02:3o,ana02:1o,bakim64:0x,dron36:2,dron52:2|spawner70:2,civ15:1|r53")]
        public void LootRaid_SameMovesGiveSameBattle(int seed, string moves, string expected)
        {
            var state = Baskin.Create(new RaidParams { Seed = seed, MissionKind = "loot" });
            foreach (string move in moves.Split(' '))
            {
                if (move == "e") { Assert.IsTrue(Baskin.EndTurn(state), move); continue; }
                int[] p = move.Substring(1).Split('.').Select(int.Parse).ToArray();
                Assert.IsTrue(move[0] == 'm' ? Baskin.DoMove(state, p[0], p[1], p[2]) : Baskin.DoAct(state, p[0], p[1], p[2]), move);
            }
            Assert.AreEqual(expected, Baskin.Signature(state));
            Assert.IsTrue(Baskin.Result(state).Success);
            Assert.IsTrue(state.Units.Where(u => u.Side == 'p').All(u => u.Out), "bütün ekip çıktı");
            Assert.AreEqual(Loc.T("İkmal malzemeleri alındı. Ekip tahliye edildi."), Baskin.Result(state).Reason);
        }

        [Test]
        public void ServerHardness_RaisesNodeHpAndAddsMachines_ButNotCrateOrCore()
        {
            var plain = Baskin.Create(new RaidParams { Seed = 4242, Compute = 4 });
            var hard = Baskin.Create(new RaidParams { Seed = 4242, Compute = 4, TargetHpBonus = 2, ExtraMachines = 1 });
            var targets = Baskin.TargetsLeft(plain);
            Assert.AreEqual(targets.Sum(t => t.O.Max) + 2 * targets.Count, Baskin.TargetsLeft(hard).Sum(t => t.O.Max));
            Assert.AreEqual(Baskin.Alive(plain, 'e').Count + 1, Baskin.Alive(hard, 'e').Count);
            var crate = Baskin.Create(new RaidParams { Seed = 4242, Compute = 4, MissionKind = "loot" });
            var hardCrate = Baskin.Create(new RaidParams { Seed = 4242, Compute = 4, MissionKind = "loot", TargetHpBonus = 2 });
            Assert.AreEqual(Baskin.TargetsLeft(crate)[0].O.Max, Baskin.TargetsLeft(hardCrate)[0].O.Max, "ikmal kasası sertlikten etkilenmez");
            var core = Baskin.Create(new RaidParams { Seed = 4242, Compute = 4, IsCore = true });
            var hardCore = Baskin.Create(new RaidParams { Seed = 4242, Compute = 4, IsCore = true, TargetHpBonus = 2 });
            Assert.AreEqual(Baskin.TargetsLeft(core).Sum(t => t.O.Max), Baskin.TargetsLeft(hardCore).Sum(t => t.O.Max), "son çekirdek sertlikten etkilenmez");
        }

        [Test]
        public void Stations_TakeTheirHpFromParams()
        {
            int Civ(Baskin.BState b) => Enumerable.Range(0, Baskin.N * Baskin.N).Select(k => b.Cells[k / Baskin.N, k % Baskin.N].O)
                .Where(o => o?.K == "civ").Select(o => o.Max).DefaultIfEmpty(-1).Max();
            Assert.AreEqual(1, Civ(Baskin.Create(new RaidParams { Seed = 4242, Compute = 4 })), "parametre yoksa 1 can");
            Assert.AreEqual(2, Civ(Baskin.Create(new RaidParams { Seed = 4242, Compute = 4, CivilianHp = 2 })));
            Assert.AreEqual(1, Civ(Baskin.Create(new RaidParams { Seed = 4242, Compute = 4, CivilianHp = 2, Traits = new List<string> { "kisa" } })), "Eski direkler: bir az");
        }

        /// <summary>
        /// Kadro raporu (görev fişinde, emirden önce): yaralı asıl uzman, yatanın yerine yedek ve yedeksiz boş rol. Baskın
        /// kadroyu telsize yazmaz; rapor baskından önce onaylandı.
        /// </summary>
        [Test]
        public void SquadReport_NamesWhoIsHurtStandingInOrMissing_AndTheRaidStaysQuiet()
        {
            var healthy = Baskin.Create(new RaidParams { Seed = 7 });
            Assert.AreEqual(1, healthy.Log.Count, "sağlam kadro: yalnız açılış satırı");
            Assert.IsTrue(Baskin.SquadReport(healthy.Params).All(e => !e.Wounded && !e.Rookie && !e.Missing));

            var p = new RaidParams
            {
                Seed = 7, Roles = new List<string> { "tek", "emp", "ana" },
                Squad = new List<SquadSlot> { new SquadSlot { Type = "tek", Hp = 3, Armor = 1 }, new SquadSlot { Type = "ana", Hp = 1 } },
            };
            var report = Baskin.SquadReport(p);
            CollectionAssert.AreEqual(new[] { "tek", "emp", "ana" }, report.Select(e => e.Type).ToArray());
            Assert.IsFalse(report[0].Wounded); Assert.AreEqual(1, report[0].Armor);
            Assert.IsTrue(report[1].Missing);
            Assert.IsTrue(report[2].Wounded); Assert.AreEqual(1, report[2].Hp); Assert.AreEqual(2, report[2].Max);
            Assert.AreEqual(1, Baskin.Create(p).Log.Count, "yaralı ve eksik kadro da telsize yazılmaz");

            // Yedek uzmanın eksik canı yara değildir
            p.Squad[1] = new SquadSlot { Type = "ana", Hp = 1, Reserve = 0 };
            var rookie = Baskin.SquadReport(p)[2];
            Assert.IsTrue(rookie.Rookie); Assert.IsFalse(rookie.Wounded);
        }

        [Test]
        public void SameParams_GiveSameBoard()
        {
            var p = new RaidParams { Seed = 4242, Compute = 4, IsCore = true, Traits = new List<string> { "kopya" } };
            Assert.AreEqual(Baskin.Signature(Baskin.Create(p)), Baskin.Signature(Baskin.Create(p)));
        }

        [Test]
        public void CopyTrait_WakesTwoMachinesPerTurn()
        {
            Assert.AreEqual(1, Baskin.Create(new RaidParams { Seed = 5 }).SpawnPerTurn);
            Assert.AreEqual(2, Baskin.Create(new RaidParams { Seed = 5, Traits = new List<string> { "kopya" } }).SpawnPerTurn);
        }

        [Test]
        public void Undo_RestoresExactState()
        {
            var B = Baskin.Create(new RaidParams { Seed = 99, Compute = 4, IsCore = true });
            var u = B.Units.First(x => x.Type == "tek");
            string before = Baskin.Signature(B);
            var to = Baskin.Reachable(B, u)[0];
            Assert.IsTrue(Baskin.DoMove(B, u.Id, to.X, to.Y));
            Assert.AreNotEqual(before, Baskin.Signature(B));
            Assert.IsTrue(Baskin.Undo(B));
            Assert.AreEqual(before, Baskin.Signature(B));
        }

        [Test]
        public void LootPreview_CollectsCargoWithoutChangingLiveStateOrRng()
        {
            var state = OpenCargoFixture();
            var technician = state.Units.First(u => u.Type == "tek");
            technician.X = 2; technician.Y = 3;
            string before = Baskin.Signature(state);
            int rng = state.Rs;
            var preview = Baskin.Preview(state, technician.Id, 3, 3);
            Assert.IsFalse(preview.Won, "kasayı açmak kazandırmaz: bütün ekip girişten çıkmalı");
            Assert.IsTrue(preview.Escape, "kasayı açmak kaçışı başlatır");
            Assert.IsTrue(preview.Fx.Any(f => f.K == "loot"));
            Assert.AreEqual(before, Baskin.Signature(state));
            Assert.IsTrue(Baskin.DoAct(state, technician.Id, 3, 3));
            Assert.AreEqual("player", state.Phase);
            Assert.IsTrue(state.Escape);
            Assert.AreEqual(technician.Id, state.Carrier);
            // Kaçış başlarken giriş karelerinde duran EMP uzmanı ve Analist hemen tahliye edilir
            Assert.IsTrue(state.Units.Where(u => u.Side == 'p' && u.Type != "tek").All(u => u.Out));
            Assert.IsTrue(state.FxList.Count(f => f.K == "evac") == 2);
            Assert.AreEqual(rng, state.Rs);
            Assert.AreEqual(0, state.Collateral);
            Assert.IsNull(state.Cells[3, 3].O);
        }

        /// <summary>
        /// Sürüm 10: ikmal kasasını her uzman açar (yetenek hakkı harcar, şarj harcamaz): Madenci ve Sis uzmanı bitişik kasayı açar, taşıyıcı
        /// olur, kaçış başlar, kasa kırılmaz; önizleme canlı durumu ve RNG'yi değiştirmez. Köpek, tutsak ve aygıt açamaz (uzman değil).
        /// </summary>
        [Test]
        public void Cabinet_AnySpecialistOpens()
        {
            foreach (var type in new[] { "maden", "duman" })
            {
                var state = SpecialistFixture(out _, out var miner, out var smoke);
                var u = type == "maden" ? miner : smoke;
                u.X = 3; u.Y = 2;
                int charges = u.Charges;
                Assert.IsTrue(Baskin.Targets(state, u).Any(p => p.X == 3 && p.Y == 3), type + ": bitişik kasa hedef");
                string before = Baskin.Signature(state);
                int rng = state.Rs;
                var preview = Baskin.Preview(state, u.Id, 3, 3);
                Assert.IsTrue(preview.Escape && preview.Fx.Any(f => f.K == "loot"), type);
                Assert.AreEqual(u.Id, preview.Carrier);
                Assert.AreEqual(before, Baskin.Signature(state), "önizleme canlı durumu değiştirmez");
                Assert.IsTrue(Baskin.DoAct(state, u.Id, 3, 3), type);
                Assert.AreEqual(u.Id, state.Carrier, type + " taşıyıcı");
                Assert.IsTrue(state.Escape);
                Assert.IsNull(state.Cells[3, 3].O, "kasa açıldı");
                Assert.AreEqual(0, state.Collateral, "kasa kırılmadı");
                Assert.AreEqual(charges, u.Charges, "şarj harcanmaz");
                Assert.IsTrue(u.Acted, "yetenek hakkı harcanır");
                Assert.AreEqual(rng, state.Rs);
            }
            // Uzak kasa hedef değil
            var far = SpecialistFixture(out _, out var m2, out _);
            m2.X = 3; m2.Y = 1;
            Assert.IsFalse(Baskin.Targets(far, m2).Any(p => p.X == 3 && p.Y == 3), "iki kare öteki kasa hedef değil");
            // Sunucu görevinde (ikmal değil) kasa yoktur: dolap açılmaz
            var server = Baskin.Create(new RaidParams { Seed = 11, MissionKind = "server", Squad = new List<SquadSlot> { new SquadSlot { Type = "maden", Hp = 3 } } });
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) server.Cells[y, x] = new Baskin.Cell { T = "floor" };
            server.Cells[3, 3].O = new Baskin.Obj { K = "node", Hp = 4, Max = 4 };
            foreach (var e in server.Units.Where(v => v.Side == 'e')) e.Dead = true;
            var sm = server.Units.First(v => v.Type == "maden"); sm.X = 3; sm.Y = 2;
            Assert.IsFalse(Baskin.Targets(server, sm).Any(p => p.X == 3 && p.Y == 3), "sunucu dolabı dinamit hedefi değil");
        }

        [Test]
        public void Escape_EveryoneMustLeave_LastOneOutWins()
        {
            var state = OpenCargoFixture();
            state.Spawns.Clear();
            var technician = state.Units.First(u => u.Type == "tek");
            var emp = state.Units.First(u => u.Type == "emp");
            var analyst = state.Units.First(u => u.Type == "ana");
            technician.X = 2; technician.Y = 3;
            // Öteki uzmanlar giriş karelerinin yakınında, üstünde değil
            emp.X = 2; emp.Y = 1; analyst.X = 3; analyst.Y = 0;
            Assert.IsTrue(Baskin.Retreat(Baskin.Create(new RaidParams { Seed = 11, MissionKind = "loot" })), "kaçıştan önce geri çekilinir");
            Assert.IsTrue(Baskin.DoAct(state, technician.Id, 3, 3));
            Assert.IsFalse(Baskin.Retreat(state), "kaçışta geri çekilme yok");
            Assert.IsTrue(Baskin.EndTurn(state));
            Assert.IsTrue(Baskin.DoMove(state, technician.Id, 0, 2));
            Assert.IsTrue(technician.Out, "çıkışa varan Teknisyen tahliye edilir");
            Assert.AreEqual("player", state.Phase, "tahtada uzman kaldıkça baskın sürer");
            Assert.IsNull(Baskin.UnitAt(state, 0, 2), "tahliye edilen kareyi tutmaz");
            Assert.IsFalse(Baskin.CanMove(state, technician) || Baskin.CanAct(state, technician));
            // Geri alınan çıkış uzmanı tahtaya döndürür (geri alma birimleri kopyasıyla değiştirir)
            Assert.IsTrue(Baskin.Undo(state));
            technician = state.Units.First(u => u.Type == "tek");
            Assert.IsFalse(technician.Out);
            Assert.IsTrue(Baskin.DoMove(state, technician.Id, 0, 2));
            emp = state.Units.First(u => u.Type == "emp"); analyst = state.Units.First(u => u.Type == "ana");
            Assert.IsTrue(Baskin.DoMove(state, emp.Id, 0, 1));
            Assert.AreEqual("player", state.Phase);
            Assert.IsTrue(Baskin.DoMove(state, analyst.Id, 0, 0));
            Assert.AreEqual("won", state.Phase);
            var result = Baskin.Result(state);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(0, result.Down);
            Assert.AreEqual(0, result.Left.Count);
            Assert.AreEqual(Loc.T("İkmal malzemeleri alındı. Ekip tahliye edildi."), result.Reason);
        }

        [Test]
        public void ServerRaid_BrokenTargetStartsTheEscape_AndWinsWhenTheLastOneIsOut()
        {
            var state = Baskin.Create(new RaidParams { Seed = 11 });
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) state.Cells[y, x] = new Baskin.Cell { T = "floor" };
            state.Cells[3, 3].O = new Baskin.Obj { K = "node", Hp = 2, Max = 4 };
            foreach (var unit in state.Units.Where(u => u.Side == 'e')) unit.Dead = true;
            state.Spawns.Clear();
            Assert.AreEqual(3, state.Exits.Count, "sunucu görevinde de çıkışlar giriş kareleri");
            var technician = state.Units.First(u => u.Type == "tek");
            var analyst = state.Units.First(u => u.Type == "ana");
            technician.X = 2; technician.Y = 3; analyst.X = 4; analyst.Y = 4;
            var preview = Baskin.Preview(state, technician.Id, 3, 3);
            Assert.IsFalse(preview.Won, "son hedefi kırmak kazandırmaz: ekip çıkmalı");
            Assert.IsTrue(preview.Escape);
            Assert.IsTrue(Baskin.DoAct(state, technician.Id, 3, 3));
            Assert.AreEqual(0, Baskin.TargetsLeft(state).Count);
            Assert.AreEqual("player", state.Phase);
            Assert.IsTrue(state.Escape);
            Assert.IsTrue(state.Units.First(u => u.Type == "emp").Out, "girişte duran EMP uzmanı hemen çıkar");
            Assert.IsFalse(Baskin.Retreat(state));
            Assert.IsTrue(Baskin.EndTurn(state));
            Assert.IsTrue(Baskin.DoMove(state, technician.Id, 0, 2));
            // Tur sınırı yok (kayıt 27): analist içerideyken baskın sürer, çıkınca kazanılır
            for (int k = 0; k < 12; k++) Assert.IsTrue(Baskin.EndTurn(state), "tur " + state.Turn);
            Assert.AreEqual("player", state.Phase, "süre dolmaz");
            analyst.X = 1; analyst.Y = 2;
            Assert.IsTrue(Baskin.DoMove(state, analyst.Id, 0, 2));
            Assert.AreEqual("won", state.Phase, "son uzman da çıktı");
            var result = Baskin.Result(state);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(0, result.Left.Count);
            Assert.AreEqual(Loc.T("YZ düğümü kırıldı. Ekip tahliye edildi."), result.Reason);
        }

        [Test]
        public void Escape_FallenCarrier_LosesTheCargo()
        {
            // Taşıyıcı düşerse: EMP onu tahtanın kenarından dışarı iter (duvara çarpar). Malzeme gider; tahtada kalan EMP uzmanı
            // yine de çıkmalı, çıkınca baskın kaybedilmiş olarak biter.
            var state = OpenCargoFixture();
            state.Spawns.Clear();
            var technician = state.Units.First(u => u.Type == "tek");
            var emp = state.Units.First(u => u.Type == "emp");
            state.Carrier = technician.Id; state.Escape = true; state.Cells[3, 3].O = null;
            technician.X = 0; technician.Y = 5; technician.Hp = 1;
            emp.X = 5; emp.Y = 5;
            Assert.IsTrue(Baskin.DoAct(state, emp.Id, 1, 5));
            Assert.IsTrue(technician.Dead);
            Assert.AreEqual("player", state.Phase, "EMP uzmanı tahtada: baskın sürer");
            Assert.IsTrue(state.Log.Any(l => l.Text.StartsWith(Loc.T("Teknisyen düştü: ikmal malzemeleri kaybedildi."))));
            Assert.IsTrue(Baskin.EndTurn(state));
            Assert.AreEqual("player", state.Phase, "süre dolmaz");
            emp.X = 1; emp.Y = 2;
            Assert.IsTrue(Baskin.DoMove(state, emp.Id, 0, 2));
            Assert.AreEqual("lost", state.Phase);
            var result = Baskin.Result(state);
            Assert.AreEqual(Loc.T("Teknisyen düştü: ikmal malzemeleri kaybedildi."), result.Reason);
            Assert.AreEqual(1, result.Down, "yalnız düşen Teknisyen");
            Assert.AreEqual(0, result.Left.Count);
        }

        /// <summary>Kayıt 27: baskın yalnız istasyonlar ya da ekip düşünce kaybedilir; ikmal kasası darbeyle kırılmaz.</summary>
        [Test]
        public void Crate_IsArmored()
        {
            var state = OpenCargoFixture();
            var emp = state.Units.First(u => u.Type == "emp");
            emp.X = 5; emp.Y = 0;
            var drone = state.Units.First(u => u.Side == 'e');
            drone.Dead = false; drone.X = 4; drone.Y = 3; drone.Hp = 2;
            state.Cells[3, 3].O.Hp = 1;
            Assert.IsTrue(Baskin.DoAct(state, emp.Id, 5, 3));
            Assert.AreEqual("player", state.Phase, "kasaya itilen makine baskını kaybettirmez");
            Assert.AreEqual(1, state.Cells[3, 3].O.Hp);
        }

        // ---------- Hedef seçimi (kayıt 27): yalnız ekip ve telsiz istasyonu ----------
        static Baskin.Obj Station(int hp = 2) => new Baskin.Obj { K = Baskin.StationKind, Hp = hp, Max = hp };

        /// <summary>Ekip köşede duvar arkasında, dron (5, 5)'te; istenen istasyonlar konmuş.</summary>
        static Baskin.BState WalledTeam(int seed, bool smart, params (int X, int Y)[] stations)
        {
            var state = OpenCargoFixture(seed);
            state.Smart = smart;
            var team = state.Units.Where(u => u.Side == 'p').ToArray();
            int[][] spots = { new[] { 0, 0 }, new[] { 1, 0 }, new[] { 0, 1 } };
            for (int i = 0; i < team.Length; i++) { team[i].X = spots[i][0]; team[i].Y = spots[i][1]; }
            foreach (var (x, y) in new[] { (2, 0), (1, 1), (0, 2) }) state.Cells[y, x].T = "wall";
            foreach (var (x, y) in stations) state.Cells[y, x].O = Station();
            var drone = state.Units.First(u => u.Type == "dron");
            drone.Dead = false; drone.X = 5; drone.Y = 5; drone.Hp = 2; drone.Intent = null;
            state.Spawns.Clear();
            return state;
        }

        /// <summary>Ekibe ulaşamayan makine istasyona, ulaşabilen ekibe nişan alır; her akılda aynı.</summary>
        [Test]
        public void Machines_AimAtStations_WhenTheTeamIsOutOfReach([Values(false, true)] bool smart, [Range(1, 10)] int seed)
        {
            string Aim(Baskin.BState state)
            {
                Assert.IsTrue(Baskin.EndTurn(state));
                var i = Baskin.Intents(state).Single();
                return !i.HasTarget || i.TargetNone ? "-" : Baskin.UnitAt(state, i.TargetX, i.TargetY)?.Side == 'p' ? "ekip" : state.Cells[i.TargetY, i.TargetX].O?.K ?? "-";
            }
            Assert.AreEqual(Baskin.StationKind, Aim(WalledTeam(seed, smart, (5, 1), (7, 5), (5, 7))), "istasyon");
            var open = WalledTeam(seed, smart, (5, 1), (7, 5), (5, 7));
            var third = open.Units.Last(u => u.Side == 'p');
            third.X = 5; third.Y = 3;
            Assert.AreEqual("ekip", Aim(open), "uzman istasyondan önce gelir");
        }

        /// <summary>Hiçbir hedefe ulaşamayan makine duvara, boş kareye ya da nesneye nişan almaz: en yakın hedefe gidebildiği yere kadar
        /// yürür, orada bekler ve sonraki turlarda yerinden oynamaz.</summary>
        [Test]
        public void Machines_WithNoReachableTarget_WalkAsFarAsTheyCan_AndWait([Values(false, true)] bool smart)
        {
            var state = WalledTeam(7, smart);
            state.Cells[6, 6].O = new Baskin.Obj { K = "shelf", Hp = 2, Max = 2 };
            var drone = state.Units.First(u => u.Type == "dron" && !u.Dead);
            // Dronu hedeflerden ayıran duvar: x = 3 sütunu
            for (int y = 0; y < Baskin.N; y++) state.Cells[y, 3] = new Baskin.Cell { T = "wall" };
            for (int t = 0; t < 8; t++)
            {
                Assert.IsTrue(Baskin.EndTurn(state));
                Assert.IsNull(drone.Intent, "tur " + state.Turn + ": işe yaramayan niyet yok");
                Assert.AreEqual(0, drone.Order);
            }
            Assert.AreEqual("player", state.Phase);
            // Ekip sol üstte: duvarın dibinde ekibe kuş uçuşu en yakın kare
            Assert.AreEqual(4, drone.X);
            Assert.LessOrEqual(drone.Y, 1);
            var at = (drone.X, drone.Y);
            Assert.IsTrue(Baskin.EndTurn(state));
            Assert.AreEqual(at, (drone.X, drone.Y), "vardığı yerde bekler");
            Assert.AreEqual(2, state.Cells[6, 6].O.Hp, "rafa dokunulmaz");
        }

        /// <summary>Oyuncu hattan çekilir ve hatta başka hedef kalmazsa makine ateşini tutmaz (24 Aralık 2026): atış aynı yönde önündekine,
        /// burada soğutma ünitesine gider; ünite kırılır ve patlar.</summary>
        [Test]
        public void Machine_TargetLeftTheLine_HitsWhatIsAhead()
        {
            var state = OpenCargoFixture();
            var drone = state.Units.First(u => u.Type == "dron");
            drone.Dead = false; drone.X = 0; drone.Y = 3; drone.Hp = 2;
            drone.Intent = new Baskin.Intent { Kind = "shoot", Dir = 1 };
            var team = state.Units.Where(u => u.Side == 'p').ToArray();
            team[0].X = 2; team[0].Y = 3; team[1].X = 7; team[1].Y = 0; team[2].X = 7; team[2].Y = 7;
            state.Cells[3, 3].O = null;
            state.Cells[3, 5].O = new Baskin.Obj { K = "cool", Hp = 1, Max = 1 };
            state.Spawns.Clear();
            Assert.IsFalse(Baskin.Intents(state).Single().Held);
            Assert.IsFalse(Baskin.Intents(state).Single().Ahead, "hedef hatta");
            Assert.IsTrue(Baskin.DoMove(state, team[0].Id, 2, 4));
            var iv = Baskin.Intents(state).Single();
            Assert.IsFalse(iv.Held, "hedef kaçtı: ateş tutulmaz");
            Assert.IsTrue(iv.Ahead && !iv.Pushed && iv.HasTarget && !iv.TargetNone, "önündekine");
            Assert.AreEqual((5, 3), (iv.TargetX, iv.TargetY), "hattın durduğu ünite");
            Assert.IsTrue(Baskin.EndTurn(state));
            Assert.IsNull(state.Cells[3, 5].O, "soğutma ünitesi vuruldu ve kırıldı");
            Assert.IsTrue(state.FxList.Any(f => f.K == "break" && f.Obj == "cool" && f.X == 5 && f.Y == 3));
        }

        /// <summary>Hat tahtanın kenarında ya da menzilin sonunda boş biterse saldırı boşa gider (24 Aralık 2026; ateş tutulmaz): makine
        /// hattın son karesine saldırır, kimse vurulmaz. Çekecek birimi kalmayan da.</summary>
        [Test]
        public void Machine_TargetLeft_OpenLine_FiresIntoNothing([Values("shoot", "lock", "pull")] string kind)
        {
            var state = OpenCargoFixture();
            foreach (var c in state.Cells) c.O = null;
            state.Spawns.Clear();
            var drone = state.Units.First(u => u.Type == "dron");
            drone.Dead = false; drone.X = 0; drone.Y = 3; drone.Hp = 2;
            drone.Intent = new Baskin.Intent { Kind = kind, Dir = 1 };
            var team = state.Units.Where(u => u.Side == 'p').ToArray();
            team[0].X = 2; team[0].Y = 3; team[1].X = 7; team[1].Y = 0; team[2].X = 7; team[2].Y = 7;
            Assert.IsFalse(Baskin.Intents(state).Single().Held);
            Assert.IsTrue(Baskin.DoMove(state, team[0].Id, 2, 4));
            var iv = Baskin.Intents(state).Single();
            Assert.IsFalse(iv.Held, "hatta kimse yok ama ateş tutulmaz");
            Assert.IsTrue(iv.Ahead && iv.HasTarget && iv.TargetNone, "boş hat");
            Assert.AreEqual(kind == "lock" ? (4, 3) : kind == "pull" ? (4, 3) : (7, 3), (iv.TargetX, iv.TargetY), "hattın menzil içindeki son karesi");
            int hp = team[0].Hp;
            Assert.IsTrue(Baskin.EndTurn(state));
            Assert.IsTrue(state.FxList.Any(f => f.K == "attack" && f.Unit == drone.Id && f.X == iv.TargetX && f.Y == iv.TargetY), "boşa saldırı");
            Assert.AreEqual(hp, team[0].Hp, "kaçan vurulmadı");
        }

        /// <summary>24 Aralık 2026 (geliştiricinin sözü: "o hatta karşısına ne çıkarsa ona saldırmaya devam etsin, daha uzaktaysa da"): dronun
        /// hedefi hattan çekilince atış hattın sonuna dek gider, karşısına çıkan ilk birimi vurur; uzaktaki uzman da vurulur. Hatta birim
        /// kaldığı için bu olağan atıştır (kayıt 27'den beri de böyleydi); hatta birim kalmayınca önündekine gider (öbür testler).</summary>
        [Test]
        public void Drone_TargetLeft_ShotHitsTheFarUnitInTheLine()
        {
            var state = OpenCargoFixture();
            foreach (var c in state.Cells) c.O = null;
            state.Spawns.Clear();
            var drone = state.Units.First(u => u.Type == "dron");
            drone.Dead = false; drone.X = 0; drone.Y = 3; drone.Hp = 2;
            drone.Intent = new Baskin.Intent { Kind = "shoot", Dir = 1 };
            var team = state.Units.Where(u => u.Side == 'p').ToArray();
            team[0].X = 2; team[0].Y = 3; team[1].X = 7; team[1].Y = 3; team[2].X = 7; team[2].Y = 7;
            Assert.AreEqual((2, 3), (Baskin.Intents(state).Single().TargetX, Baskin.Intents(state).Single().TargetY), "önce yakındaki");
            Assert.IsTrue(Baskin.DoMove(state, team[0].Id, 2, 4));
            var iv = Baskin.Intents(state).Single();
            Assert.IsFalse(iv.Held);
            Assert.IsTrue(iv.HasTarget && !iv.TargetNone && !iv.Ahead, "hatta biri var: olağan atış");
            Assert.AreEqual((7, 3), (iv.TargetX, iv.TargetY), "hattın öbür ucundaki uzman");
            int near = team[0].Hp, far = team[1].Hp + team[1].Armor;
            Assert.IsTrue(Baskin.EndTurn(state));
            Assert.AreEqual(near, team[0].Hp, "kaçan vurulmadı");
            Assert.Less(team[1].Hp + team[1].Armor, far, "uzaktaki vuruldu");
        }

        /// <summary>Önünde tahtada kare olmayan saldırı (kıyıda dışarı bakan atış, kilit, yakın vuruş) ve çevresi boş Patlayan ateşini tutar.</summary>
        [Test]
        public void Machine_HoldsFire_WhenNothingIsInFront([Values("shoot", "lock", "melee", "blast")] string kind)
        {
            var state = OpenCargoFixture();
            foreach (var c in state.Cells) c.O = null;
            state.Spawns.Clear();
            var drone = state.Units.First(u => u.Type == "dron");
            drone.Dead = false; drone.X = 0; drone.Y = 3; drone.Hp = 2;
            drone.Intent = new Baskin.Intent { Kind = kind, Dir = 3 };
            var team = state.Units.Where(u => u.Side == 'p').ToArray();
            team[0].X = 2; team[0].Y = 3; team[1].X = 7; team[1].Y = 0; team[2].X = 7; team[2].Y = 7;
            var iv = Baskin.Intents(state).Single();
            Assert.IsTrue(iv.Held, "önünde kare yok ya da çevresi boş");
            Assert.IsFalse(iv.Ahead);
            Assert.IsTrue(Baskin.EndTurn(state));
            Assert.IsFalse(state.FxList.Any(f => f.K == "attack" && f.Unit == drone.Id), "saldırı yok");
            Assert.IsFalse(drone.Dead, "Patlayan patlamadı");
        }

        /// <summary>İstasyona işlemeyen makine (kilit) istasyona değil ekibe yürür; vuran makine yakındaki istasyona yürür.</summary>
        [Test]
        public void Machine_ApproachesOnlyWhatItCanHurt()
        {
            foreach (var (type, team) in new[] { ("kilit", true), ("bakim", false) })
            {
                var state = OpenCargoFixture();
                foreach (var c in state.Cells) c.O = null;
                state.Spawns.Clear(); state.SpawnPerTurn = 0;
                foreach (var (u, i) in state.Units.Where(u => u.Side == 'p').Select((u, i) => (u, i))) { u.X = 0; u.Y = i; }
                state.Cells[7, 5].O = Station(9);
                var e = state.Units.First(u => u.Type == "dron");
                e.Type = type; e.Dead = false; e.Hp = 2; e.X = 7; e.Y = 5; e.Intent = null;
                Assert.IsTrue(Baskin.EndTurn(state)); Assert.IsTrue(Baskin.EndTurn(state));
                // Ekibin en yakın karesi (0,2) on adım ötede; iki planda dört adım
                if (team) Assert.AreEqual(6, e.X + System.Math.Abs(e.Y - 2), type + " ekibe yürür");
                else { Assert.AreEqual(1, System.Math.Abs(e.X - 5) + System.Math.Abs(e.Y - 7), type + " istasyonun yanında"); Assert.AreEqual("melee", e.Intent?.Kind); }
            }
        }

        /// <summary>Hedefin bu yanı başka makineyle ya da suyla doluysa makine arkada bekleyip kalmaz: boş ve kuru yana dolaşır, vurur.</summary>
        [Test]
        public void Machine_WalksAroundToAFreeDrySide([Values("station", "team", "flood")] string target, [Values(false, true)] bool smart)
        {
            var state = OpenCargoFixture();
            state.Smart = smart;
            foreach (var c in state.Cells) c.O = null;
            state.Spawns.Clear(); state.SpawnPerTurn = 0;
            var team = state.Units.Where(u => u.Side == 'p').ToArray();
            foreach (var (u, i) in team.Select((u, i) => (u, i))) { u.X = i; u.Y = 7; u.Hp = u.Max = 60; }
            if (target == "team") { team[0].X = 5; team[0].Y = 0; team[1].Dead = team[2].Dead = true; team[1].Hp = team[2].Hp = 0; }
            else state.Cells[0, 5].O = Station(60);
            var foes = new List<Baskin.Unit> { state.Units.First(u => u.Type == "dron") };
            if (target == "flood")
            {
                state.Ev = new Baskin.EvState { Id = "bolme" };
                foreach (var (x, y) in new[] { (4, 0), (4, 1), (5, 1), (6, 1) }) state.Cells[y, x].Flood = true;
            }
            else
            {
                // İlk makine (4,0)'da hedefe yapışık; altı duvar, yeri sabit
                state.Cells[1, 4].T = "wall";
                foes.Add(new Baskin.Unit { Id = state.NextId++, Side = 'e', Max = 2 });
                state.Units.Add(foes[1]);
                (foes[1].X, foes[1].Y) = (4, 0);
            }
            (foes[0].X, foes[0].Y) = (3, 0);
            foreach (var e in foes) { e.Type = "bakim"; e.Dead = false; e.Hp = 2; e.Intent = null; }
            for (int t = 0; t < 5; t++) Assert.IsTrue(Baskin.EndTurn(state));
            foreach (var e in foes)
            {
                Assert.AreEqual(1, System.Math.Abs(e.X - 5) + e.Y, $"hedefin yanında: ({e.X},{e.Y})");
                Assert.IsFalse(Baskin.InFlood(state, e.X, e.Y), "suda değil");
                Assert.AreEqual("melee", e.Intent?.Kind);
            }
        }

        /// <summary>Yalnız uzmana işleyen makine (kilit) yanındaki susan köpeğin başında beklemez, uzmanlara yürür.</summary>
        [Test]
        public void LockMachine_DoesNotWaitBesideASilentDog()
        {
            var state = OpenCargoFixture();
            foreach (var c in state.Cells) c.O = null;
            state.Spawns.Clear(); state.SpawnPerTurn = 0;
            foreach (var (u, i) in state.Units.Where(u => u.Side == 'p').Select((u, i) => (u, i))) { u.X = 0; u.Y = i; }
            state.Units.Add(new Baskin.Unit { Id = state.NextId++, Type = "kopek", Side = 'p', Class = Baskin.ClassDog, X = 7, Y = 7, Hp = 2, Max = 2 });
            var e = state.Units.First(u => u.Type == "dron");
            e.Type = "kilit"; e.Dead = false; e.Hp = 2; e.X = 7; e.Y = 5; e.Intent = null;
            Assert.IsTrue(Baskin.EndTurn(state)); Assert.IsTrue(Baskin.EndTurn(state));
            Assert.AreEqual(6, e.X + System.Math.Abs(e.Y - 2), $"uzmanlara dört adım: ({e.X},{e.Y})");
        }

        /// <summary>Havan hedefin yanına sokulup işsiz kalmaz: tam üç kare uzaktaki atış yerine yürür ve atar.</summary>
        [Test]
        public void Mortar_WalksToItsFiringDistance([Values(false, true)] bool smart)
        {
            var state = OpenCargoFixture();
            state.Smart = smart;
            foreach (var c in state.Cells) c.O = null;
            state.Spawns.Clear(); state.SpawnPerTurn = 0;
            foreach (var (x, y) in new[] { (1, 0), (1, 1), (0, 2) }) state.Cells[y, x].T = "wall";
            foreach (var (u, i) in state.Units.Where(u => u.Side == 'p').Select((u, i) => (u, i))) { u.X = 0; u.Y = i == 2 ? 0 : i; if (i == 2) { u.Dead = true; u.Hp = 0; } }
            state.Cells[4, 4].O = Station(9);
            var e = state.Units.First(u => u.Type == "dron");
            e.Type = "havan"; e.Dead = false; e.Hp = 2; e.X = 6; e.Y = 6; e.Intent = null;
            for (int t = 0; t < 6 && state.Cells[4, 4].O.Hp == 9; t++) Assert.IsTrue(Baskin.EndTurn(state));
            Assert.Less(state.Cells[4, 4].O.Hp, 9, "havan istasyonu vurdu");
        }

        /// <summary>Bütün kanatlarda birkaç tur: her niyetin hedefi ekip ya da istasyondur (onarım, kalkan, çoğaltma, kurma ve mühür dışında).</summary>
        [Test]
        public void Machines_NeverAimAtWallsOrObjects([Values(0, 2)] int tactics, [Range(1, 12)] int seed)
        {
            var state = Baskin.Create(new RaidParams { Seed = seed, MissionKind = seed % 2 == 0 ? "loot" : "server", Compute = 6, Tactics = tactics, Tier = 3 });
            var support = new[] { "repair", "shield", "clone", "build", "seal" };
            int aims = 0;
            for (int t = 0; t < 6 && state.Phase == "player"; t++)
            {
                foreach (var i in Baskin.Intents(state).Where(i => i.HasTarget && !i.TargetNone && !support.Contains(i.Kind)))
                {
                    aims++;
                    if (i.Kind == "blast") continue;
                    var u = Baskin.UnitAt(state, i.TargetX, i.TargetY);
                    Assert.IsTrue(u != null ? u.Side == 'p' : state.Cells[i.TargetY, i.TargetX].O?.K == Baskin.StationKind, $"{i.Kind} t{state.Turn} {i.TargetX},{i.TargetY} {u?.Type} {state.Cells[i.TargetY, i.TargetX].T} {state.Cells[i.TargetY, i.TargetX].O?.K}");
                }
                Assert.IsTrue(Baskin.EndTurn(state));
            }
            Assert.Greater(aims, 0);
        }

        // ---------- Telsiz istasyonları ve baskının sonu ----------
        [Test]
        public void ThreeStations_EachLossCostsTrust_TheLastOneLosesTheRaid()
        {
            var state = OpenCargoFixture();
            state.Spawns.Clear();
            foreach (var (x, y) in new[] { (5, 0), (5, 2), (5, 4) }) state.Cells[y, x].O = Station(1);
            var drone = state.Units.First(u => u.Type == "dron");
            drone.Dead = false; drone.Hp = 2;
            var team = state.Units.Where(u => u.Side == 'p').ToArray();
            for (int i = 0; i < team.Length; i++) { team[i].X = i; team[i].Y = 7; }
            foreach (int y in new[] { 0, 2, 4 })
            {
                Assert.AreEqual("player", state.Phase);
                drone.X = 3; drone.Y = y; drone.Intent = new Baskin.Intent { Kind = "shoot", Dir = 1 };
                state.Cells[3, 3].O = null;
                Assert.IsTrue(Baskin.EndTurn(state));
                Assert.IsNull(state.Cells[y, 5].O, "istasyon " + y);
            }
            Assert.AreEqual(3, state.Collateral);
            Assert.IsEmpty(Baskin.Stations(state));
            Assert.AreEqual("lost", state.Phase);
            Assert.AreEqual(Loc.T("Telsiz istasyonlarının hepsi yıkıldı: bağlantı koptu."), Baskin.Result(state).Reason);
        }

        [Test]
        public void NoTurnLimit_RaidGoesOnUntilTheTeamFalls()
        {
            var state = OpenCargoFixture();
            state.Spawns.Clear();
            state.SpawnPerTurn = 0;
            for (int t = 0; t < 40; t++) Assert.IsTrue(Baskin.EndTurn(state));
            Assert.AreEqual("player", state.Phase, "kırk tur sonra da sürer");
            foreach (var u in state.Units.Where(u => u.Side == 'p')) { u.Dead = true; u.Hp = 0; }
            Assert.IsTrue(Baskin.EndTurn(state));
            Assert.AreEqual("lost", state.Phase);
            Assert.AreEqual(Loc.T("Ekibin tamamı yere düştü."), state.OutcomeReason);
        }

        /// <summary>Hedef kırılmış olsa da kaçışta ayakta çıkan kimse yoksa baskın kaybedilir.</summary>
        [Test]
        public void Escape_WholeTeamDown_LosesTheServerRaid()
        {
            var state = Baskin.Create(new RaidParams { Seed = 11 });
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) state.Cells[y, x] = new Baskin.Cell { T = "floor" };
            foreach (var unit in state.Units.Where(u => u.Side == 'e')) unit.Dead = true;
            state.Spawns.Clear(); state.SpawnPerTurn = 0;
            state.Escape = true;
            foreach (var u in state.Units.Where(u => u.Side == 'p')) { u.X = 5; u.Y = 5; u.Dead = true; u.Hp = 0; }
            Assert.IsTrue(Baskin.EndTurn(state));
            Assert.AreEqual("lost", state.Phase);
            Assert.AreEqual(Loc.T("Ekibin tamamı yere düştü."), state.OutcomeReason);
            Assert.IsFalse(Baskin.Result(state).Success);
        }

        [Test]
        public void DodgedShot_HitsTheStationBehind()
        {
            var state = OpenCargoFixture();
            var drone = state.Units.First(u => u.Type == "dron");
            drone.Dead = false; drone.X = 0; drone.Y = 3; drone.Hp = 2;
            drone.Intent = new Baskin.Intent { Kind = "shoot", Dir = 1 };
            var team = state.Units.Where(u => u.Side == 'p').ToArray();
            team[0].X = 2; team[0].Y = 3; team[1].X = 7; team[1].Y = 0; team[2].X = 7; team[2].Y = 7;
            state.Cells[3, 3].O = null;
            state.Cells[3, 5].O = new Baskin.Obj { K = "civ", Hp = 1, Max = 1 };
            state.Spawns.Clear();
            // Hedefteki birim kaçarsa atış hattındaki ilk hedef istasyondur
            Assert.IsTrue(Baskin.DoMove(state, team[0].Id, 2, 4));
            Assert.IsTrue(Baskin.EndTurn(state));
            Assert.AreEqual(1, state.Collateral);
            Assert.IsNull(state.Cells[3, 5].O);
        }

        [Test]
        public void Squad_BringsWoundsAndPlates_AndLeavesEmptyRolesOut()
        {
            var state = Baskin.Create(new RaidParams { Seed = 11, MissionKind = "loot", Squad = new List<SquadSlot>
            {
                new SquadSlot { Type = "tek", Hp = 1, Armor = 1 }, new SquadSlot { Type = "ana", Hp = 2, Reserve = 0 },
            } });
            var team = state.Units.Where(u => u.Side == 'p').ToArray();
            CollectionAssert.AreEqual(new[] { "tek", "ana" }, team.Select(u => u.Type).ToArray(), "yatan EMP uzmanı tahtada yok");
            Assert.AreEqual(1, team[0].Hp);
            Assert.AreEqual(3, team[0].Max, "yara canı düşürür, tavanı değil");
            Assert.AreEqual(1, team[0].Armor);
            var result = Baskin.Result(state);
            CollectionAssert.AreEqual(new[] { 1, 2 }, result.Hp);
            CollectionAssert.AreEqual(new[] { 1, 0 }, result.Armor);
        }

        [Test]
        public void Plate_TakesTheFirstHit_AndBreaks()
        {
            var state = OpenCargoFixture();
            var drone = state.Units.First(u => u.Type == "dron");
            drone.Dead = false; drone.X = 0; drone.Y = 3; drone.Hp = 2;
            drone.Intent = new Baskin.Intent { Kind = "shoot", Dir = 1 };
            var team = state.Units.Where(u => u.Side == 'p').ToArray();
            team[0].X = 2; team[0].Y = 3; team[0].Armor = 1; team[1].X = 7; team[1].Y = 0; team[2].X = 7; team[2].Y = 7;
            state.Spawns.Clear();
            int hp = team[0].Hp;
            Assert.IsTrue(Baskin.EndTurn(state));
            Assert.AreEqual(hp, team[0].Hp, "plaka atışı karşılar");
            Assert.AreEqual(0, team[0].Armor, "ve kırılır");
            Assert.IsTrue(state.FxList.Any(f => f.K == "plate" && f.Unit == team[0].Id));
            Assert.AreEqual(0, Baskin.Result(state).Armor[0]);
        }

        [Test]
        public void MissingMissionKind_IsServerRaid()
        {
            var unset = Baskin.Create(new RaidParams { Seed = 777, IsCore = true, MissionKind = null });
            var server = Baskin.Create(new RaidParams { Seed = 777, IsCore = true, MissionKind = "server" });
            Assert.AreEqual(Baskin.Signature(unset), Baskin.Signature(server));
            Assert.IsFalse(Baskin.IsLoot(server));
        }

        [Test]
        public void LootMission_HasSingleCargoEvenInCoreRegion()
        {
            var state = Baskin.Create(new RaidParams { Seed = 777, IsCore = true, MissionKind = "loot" });
            Assert.IsFalse(state.IsCore);
            Assert.AreEqual(1, Baskin.TargetsLeft(state).Count);
        }

        // ---------- Madenci ve Sis uzmanı ----------

        [Test]
        public void Dynamite_BreaksTheWall_DebrisHitsTheNextTile_AndUndoRestoresIt()
        {
            var state = SpecialistFixture(out _, out var miner, out _);
            miner.X = 2; miner.Y = 5;
            state.Cells[5, 3].T = "wall";
            var drone = Machine(state, "dron", 4, 5);
            string before = Baskin.Signature(state);
            Assert.IsTrue(Baskin.Targets(state, miner).Any(p => p.X == 3 && p.Y == 5));
            Assert.IsTrue(Baskin.DoAct(state, miner.Id, 3, 5));
            Assert.AreEqual("floor", state.Cells[5, 3].T, "duvar kalıcı olarak zemine döner");
            Assert.AreEqual(1, drone.Hp, "moloz bir kare öteye sıçrar");
            Assert.AreEqual(1, miner.Charges, "duvar yıkmak bir dinamit harcar");
            Assert.IsTrue(state.FxList.Any(f => f.K == "breach" && f.X == 3 && f.Y == 5));
            Assert.IsTrue(state.FxList.Any(f => f.K == "debris" && f.X == 4 && f.Y == 5));
            StringAssert.Contains("|r35", Baskin.Signature(state));
            Assert.IsTrue(Baskin.Undo(state));
            Assert.AreEqual("wall", state.Cells[5, 3].T, "geri alma duvarı geri getirir");
            Assert.AreEqual(2, state.Units.First(u => u.Type == "maden").Charges);
            Assert.AreEqual(before, Baskin.Signature(state));
        }

        [Test]
        public void Debris_SparesTheCrate_StopsAtWalls_AndSetsOffCoolingUnits()
        {
            // Kasanın önündeki duvar: moloz kasaya işlemez
            var state = SpecialistFixture(out _, out var miner, out _);
            miner.X = 3; miner.Y = 5;
            state.Cells[4, 3].T = "wall";
            Assert.IsTrue(Baskin.DoAct(state, miner.Id, 3, 4));
            Assert.AreEqual(4, state.Cells[3, 3].O.Hp, "ikmal kasası molozdan hasar almaz");
            Assert.AreEqual("player", state.Phase);

            // Arkadaki duvar: moloz durur, ikinci duvar yerinde
            state = SpecialistFixture(out _, out miner, out _);
            miner.X = 2; miner.Y = 5;
            state.Cells[5, 3].T = "wall"; state.Cells[5, 4].T = "wall";
            Assert.IsTrue(Baskin.DoAct(state, miner.Id, 3, 5));
            Assert.AreEqual("wall", state.Cells[5, 4].T);
            Assert.IsFalse(state.FxList.Any(f => f.K == "debris"));

            // Soğutma ünitesi: moloz onu patlatır, patlama yanındaki robotu vurur; önizleme zinciri gösterir
            state = SpecialistFixture(out _, out miner, out _);
            miner.X = 2; miner.Y = 5;
            state.Cells[5, 3].T = "wall";
            state.Cells[5, 4].O = new Baskin.Obj { K = "cool", Hp = 1, Max = 1 };
            var drone = Machine(state, "dron", 5, 5);
            var preview = Baskin.Preview(state, miner.Id, 3, 5);
            Assert.IsTrue(preview.Fx.Any(f => f.K == "break" && f.Obj == "cool"));
            Assert.IsTrue(preview.Fx.Any(f => f.K == "dmg" && f.Unit == drone.Id));
            Assert.IsTrue(Baskin.DoAct(state, miner.Id, 3, 5));
            Assert.IsNull(state.Cells[5, 4].O);
            Assert.AreEqual(1, drone.Hp);
        }

        [Test]
        public void Dynamite_TargetsWallsRobotsAndPlainObjects_NotCabinetsOrAllies()
        {
            var state = SpecialistFixture(out var tek, out var miner, out _);
            miner.X = 3; miner.Y = 2;
            tek.X = 4; tek.Y = 2;
            state.Cells[1, 3].T = "wall";
            state.Cells[2, 2].O = new Baskin.Obj { K = "civ", Hp = 1, Max = 1 };
            var targets = Baskin.Targets(state, miner).Select(p => (p.X, p.Y)).ToList();
            // Sürüm 10: bitişik ikmal kasası her uzmanın hedefidir ama dinamitle kırılmaz, açılır (Cabinet_AnySpecialistOpens)
            CollectionAssert.AreEquivalent(new[] { (3, 1), (2, 2), (3, 3) }, targets, "dost uzman (4,2) hedef değil; kasa (3,3) açılır");
            miner.Charges = 0;
            CollectionAssert.AreEquivalent(new[] { (2, 2), (3, 3) }, Baskin.Targets(state, miner).Select(p => (p.X, p.Y)).ToList(), "dinamit bitince duvar yıkılmaz");

            // Robota atılan dinamit 1 hasar verir, itmez ve hak harcamaz
            state = SpecialistFixture(out _, out miner, out _);
            miner.X = 2; miner.Y = 5;
            var drone = Machine(state, "dron", 3, 5);
            Assert.IsTrue(Baskin.DoAct(state, miner.Id, 3, 5));
            Assert.AreEqual(1, drone.Hp);
            Assert.AreEqual(3, drone.X);
            Assert.AreEqual(2, miner.Charges);
        }

        [Test]
        public void Smoke_CutsShotsAtTheSmokeAndBeyond_ButNotTheShooterInIt()
        {
            int ShotAt(int sx, int sy)
            {
                var state = SpecialistFixture(out var tek, out _, out var smoke);
                tek.X = 2; tek.Y = 3;
                smoke.X = sx; smoke.Y = 6;
                Machine(state, "dron", 0, 3, "shoot", 1);
                if (sy >= 0) Assert.IsTrue(Baskin.DoAct(state, smoke.Id, sx, sy));
                Assert.IsTrue(Baskin.EndTurn(state));
                Assert.IsFalse(Enumerable.Range(0, Baskin.N * Baskin.N).Any(k => state.Cells[k / Baskin.N, k % Baskin.N].Smoke), "sis evrenin sonunda dağılır");
                return tek.Hp;
            }
            Assert.AreEqual(2, ShotAt(5, -1), "sis yoksa atış Teknisyen'i vurur");
            Assert.AreEqual(3, ShotAt(1, 3), "aradaki sis atışı keser");
            Assert.AreEqual(3, ShotAt(2, 3), "uzmanın karesindeki sis de keser");
            Assert.AreEqual(2, ShotAt(0, 3), "sisin içindeki makine yine ateş eder");
        }

        [Test]
        public void Smoke_CutsLockMeleeAndMortarOnTheSmokedTile_NotBlasts()
        {
            Baskin.BState Run(string type, int mx, int my, string kind, int dir, int tx, int ty, int sx, int sy, out Baskin.Unit tek)
            {
                var state = SpecialistFixture(out tek, out _, out var smoke);
                tek.X = tx; tek.Y = ty;
                // Sis uzmanı aynı sütunda dört kare öteden atar
                smoke.X = sx; smoke.Y = sy + (sy >= 4 ? -4 : 4);
                Machine(state, type, mx, my, kind, dir);
                Assert.IsTrue(Baskin.DoAct(state, smoke.Id, sx, sy), type);
                Assert.IsTrue(Baskin.EndTurn(state));
                return state;
            }
            Run("kilit", 0, 1, "lock", 1, 3, 1, 2, 1, out var locked);
            Assert.IsFalse(locked.Locked, "kilit sise girince kaybolur");
            var melee = Run("bakim", 4, 4, "melee", 3, 3, 4, 3, 4, out var hit);
            Assert.AreEqual(3, hit.Hp, "bakım robotu sisli kareye vuramaz");
            Assert.IsTrue(melee.FxList.Any(f => f.K == "smoked" && f.X == 3 && f.Y == 4));
            Run("havan", 0, 6, "lob", 1, 3, 6, 1, 6, out var lobbed);
            Assert.AreEqual(2, lobbed.Hp, "havan engellerin üstünden atar: yoldaki sis onu durdurmaz");
            Run("havan", 0, 6, "lob", 1, 3, 6, 3, 6, out lobbed);
            Assert.AreEqual(3, lobbed.Hp, "havan sisli kareye düşerse boşa gider");
            Run("bomba", 5, 1, "blast", 0, 5, 2, 5, 2, out var blasted);
            Assert.AreEqual(2, blasted.Hp, "patlama nişan değildir: sis onu kesmez");
        }

        [Test]
        public void SmokePreview_ShowsTheCutIntent_WithoutChangingTheLiveState()
        {
            var state = SpecialistFixture(out var tek, out _, out var smoke);
            tek.X = 2; tek.Y = 3;
            smoke.X = 2; smoke.Y = 6;
            Machine(state, "dron", 0, 3, "shoot", 1);
            var live = Baskin.Intents(state).Single();
            Assert.IsFalse(live.Smoked);
            Assert.AreEqual(2, live.TargetX);
            var preview = Baskin.Preview(state, smoke.Id, 2, 3);
            var cut = preview.Intents.Single();
            Assert.IsTrue(cut.Smoked && cut.TargetNone);
            Assert.AreEqual((2, 3), (cut.TargetX, cut.TargetY));
            Assert.IsFalse(state.Cells[3, 2].Smoke, "önizleme canlı durumu değiştirmez");
            Assert.IsTrue(Baskin.DoAct(state, smoke.Id, 2, 3));
            Assert.AreEqual(2, smoke.Charges);
            Assert.IsTrue(Baskin.Intents(state).Single().Smoked);
            StringAssert.Contains("|s23", Baskin.Signature(state));
            smoke.Charges = 0; smoke.Acted = false;
            Assert.AreEqual(0, Baskin.Targets(state, smoke).Count, "bomba bitince sis atılmaz");
        }

        [Test]
        public void DefaultSquad_HasNoCharges_AndCampaignChargesComeFromParams()
        {
            var plain = Baskin.Create(new RaidParams { Seed = 11 });
            Assert.IsTrue(plain.Units.Where(u => u.Side == 'p').All(u => u.Charges == -1));
            var picked = Baskin.Create(new RaidParams { Seed = 11, DynamiteCharges = 1, SmokeCharges = 4, Squad = new List<SquadSlot>
            {
                new SquadSlot { Type = "tek", Hp = 3 }, new SquadSlot { Type = "maden", Hp = 3 }, new SquadSlot { Type = "duman", Hp = 2 },
            } });
            Assert.AreEqual(1, picked.Units.First(u => u.Type == "maden").Charges);
            Assert.AreEqual(4, picked.Units.First(u => u.Type == "duman").Charges);
            Assert.AreEqual(-1, picked.Units.First(u => u.Type == "tek").Charges);
        }

        /// <summary>Boş tahta (yalnız ikmal kasası), Teknisyen, Madenci ve Sis uzmanı köşelerde; makineler devre dışı.</summary>
        static Baskin.BState SpecialistFixture(out Baskin.Unit tek, out Baskin.Unit miner, out Baskin.Unit smoke)
        {
            var state = Baskin.Create(new RaidParams { Seed = 11, MissionKind = "loot", Squad = new List<SquadSlot>
            {
                new SquadSlot { Type = "tek", Hp = 3 }, new SquadSlot { Type = "maden", Hp = 3 }, new SquadSlot { Type = "duman", Hp = 2 },
            } });
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) state.Cells[y, x] = new Baskin.Cell { T = "floor" };
            state.Cells[3, 3].O = new Baskin.Obj { K = "node", Hp = 4, Max = 4 };
            foreach (var unit in state.Units.Where(u => u.Side == 'e')) unit.Dead = true;
            state.Spawns.Clear();
            tek = state.Units.First(u => u.Type == "tek"); tek.X = 7; tek.Y = 0;
            miner = state.Units.First(u => u.Type == "maden"); miner.X = 7; miner.Y = 7;
            smoke = state.Units.First(u => u.Type == "duman"); smoke.X = 6; smoke.Y = 7;
            return state;
        }

        /// <summary>Tahtaya niyetiyle bir makine koyar (sırası en sonda).</summary>
        static Baskin.Unit Machine(Baskin.BState state, string type, int x, int y, string kind = null, int dir = 0)
        {
            var t = Baskin.UnitTypes[type];
            var u = new Baskin.Unit
            {
                Id = state.NextId++, Type = type, Side = 'e', X = x, Y = y, Hp = t.Hp, Max = t.Hp, Armor = t.Armor,
                Order = 1 + state.Units.Count(v => v.Side == 'e' && !v.Dead), Intent = kind != null ? new Baskin.Intent { Kind = kind, Dir = dir } : null,
            };
            state.Units.Add(u);
            return u;
        }

        static Baskin.BState OpenCargoFixture(int seed = 11)
        {
            var state = Baskin.Create(new RaidParams { Seed = seed, MissionKind = "loot" });
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) state.Cells[y, x] = new Baskin.Cell { T = "floor" };
            state.Cells[3, 3].O = new Baskin.Obj { K = "node", Hp = 4, Max = 4 };
            foreach (var unit in state.Units.Where(u => u.Side == 'e')) unit.Dead = true;
            return state;
        }
    }
}
