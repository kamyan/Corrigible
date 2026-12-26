using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;
using static Corrigible.Tests.FacilityKit;

namespace Corrigible.Tests
{
    /// <summary>
    /// Tesis baskınının kaydı (aşama 2), JsonUtility'siz: oda raporunun kodlanması, raid_room komutunun denetimi, sonucun
    /// raporlardan yazılması, kayıt sırası, baskının ortasında kaydet-devam, tam harekâtın yeniden oynatılması, sürüm 19 ve tesis
    /// parmak izi. JSON gidiş-dönüşlü iki test <see cref="FacilityJsonTests"/>'te (yalnız Unity).
    /// </summary>
    public class FacilityRecordTests
    {
        static RoomReport Full() => new RoomReport
        {
            Room = 3, Return = false, Turns = 7, End = "won", Last = true, Success = true, Retreat = false, Cargo = -2, Collateral = 2,
            Civilians = 1,
            Team =
            {
                new RoomMember { State = "a", Hp = 3, Armor = 1, Charges = -1, Fell = 0, X = 5, Y = 2 },
                new RoomMember { State = "d", Hp = 0, Armor = 0, Charges = 1, Fell = 1, X = 4, Y = 4 },
                new RoomMember { State = "l", Hp = 0, Armor = 1, Charges = 0, Fell = 3, X = 0, Y = 7 },
            },
            Machines = { new RoomMachine { Type = "dron", X = 5, Y = 2, Hp = 2, Armor = 0 }, new RoomMachine { Type = "kalkan", X = 6, Y = 4, Hp = 1, Armor = 1 } },
            Objects = { new RoomObject { K = "civ", X = 1, Y = 3, Hp = 2, Max = 2 }, new RoomObject { K = "spawner", X = 6, Y = 6, Hp = 1, Max = 2 } },
            Rubble = { 19, 27 },
        };

        static string Fields(RoomReport r) =>
            $"{r.Room}|{r.Return}|{r.Turns}|{r.End}|{r.Last}|{r.Success}|{r.Retreat}|{r.Cargo}|{r.Collateral}|{r.Civilians}|"
            + string.Join(";", r.Team.Select(m => $"{m.State},{m.Hp},{m.Armor},{m.Charges},{m.Fell},{m.X},{m.Y}")) + "|"
            + string.Join(";", r.Machines.Select(m => $"{m.Type},{m.X},{m.Y},{m.Hp},{m.Armor}")) + "|"
            + string.Join(";", r.Objects.Select(o => $"{o.K},{o.X},{o.Y},{o.Hp},{o.Max}")) + "|" + string.Join(";", r.Rubble);

        // ---------- Rapor biçimi ----------
        [Test]
        public void Report_EncodeDecode_RoundTrip()
        {
            foreach (var r in new[] { Full(), new RoomReport(), new RoomReport { Room = 2, Return = true, End = "won", Cargo = 0 } })
            {
                string s = r.Encode();
                var d = RoomReport.Decode(s);
                Assert.AreEqual(s, d.Encode());
                Assert.AreEqual(Fields(r), Fields(d), s);
            }
            const string full = "3|0|7|won|1|1|0|-2|2|1||a:3:1:0:-1:0:5:2,d:0:0:0:1:1:4:4,l:0:1:0:0:3:0:7|dron:5:2:2:0,kalkan:6:4:1:1|civ:1:3:2:2,spawner:6:6:1:2|19,27";
            Assert.AreEqual(full, Full().Encode());
            // Kişinin 4. parçası boş: 0 yazılır, eski rapordaki sayı okunurken atlanır
            var old = RoomReport.Decode(full.Replace("a:3:1:0:-1:0:5:2", "a:3:1:2:-1:0:5:2"));
            Assert.AreEqual(Fields(Full()), Fields(old));
            Assert.AreEqual(full, old.Encode());
            Assert.AreEqual("0|0|0|lost|0|0|0|-1|0|0|||||", new RoomReport().Encode());
        }

        [Test]
        public void Report_Decode_ShortTail_Defaults()
        {
            var r = RoomReport.Decode("2|1|4|won|0|0|0|1|3|2|vana");
            Assert.AreEqual(2, r.Room); Assert.IsTrue(r.Return); Assert.AreEqual(4, r.Turns); Assert.AreEqual("won", r.End);
            Assert.AreEqual(1, r.Cargo); Assert.AreEqual(3, r.Collateral); Assert.AreEqual(2, r.Civilians);
            Assert.AreEqual("2|1|4|won|0|0|0|1|3|2|||||", r.Encode(), "11. alan (kaldırılan donanım) boş yazılır");
            Assert.AreEqual(0, r.Team.Count); Assert.AreEqual(0, r.Machines.Count); Assert.AreEqual(0, r.Objects.Count); Assert.AreEqual(0, r.Rubble.Count);
            var t = RoomReport.Decode("1|0|5");
            Assert.AreEqual("lost", t.End); Assert.AreEqual(-1, t.Cargo); Assert.IsFalse(t.Last);
            var m = RoomReport.Decode("1|0|5|won|0|0|0|-1|0|0||a:3:1:0:2:0").Team.Single();
            Assert.AreEqual("a", m.State); Assert.AreEqual(3, m.Hp); Assert.AreEqual(1, m.Armor); Assert.AreEqual(2, m.Charges);
            Assert.AreEqual(0, m.Fell); Assert.AreEqual(-1, m.X); Assert.AreEqual(-1, m.Y);
            Assert.IsNull(RoomReport.Decode(null));
            Assert.IsNull(RoomReport.Decode(""));
        }

        // ---------- raid_room ----------
        static RoomReport Copy(RoomReport r) => RoomReport.Decode(r.Encode());

        [Test]
        public void AdvanceRaidRoom_Checks()
        {
            var idle = ShelterEventKit.New(Bal());
            var none = idle.AdvanceRaidRoom(Rep(1));
            Assert.IsFalse(none.Ok);
            Assert.AreEqual(Loc.T("Süren baskın yok."), none.Msg);
            Assert.IsFalse(idle.Record.commands.Any(c => c.kind == "raid_room"));

            // Ek5-A2: emrin tek odası (saldırı odası); rapor kapı kuralından bağımsız, geri çekilmeyle biter ve son rapordur
            var sim = Sim();
            int n = sim.Record.commands.Count;
            var G = sim.OpenRaidRoom();
            Calm(G);
            Assert.IsTrue(Baskin.Retreat(G));
            var good = sim.RaidRoomReport(G);
            Assert.IsTrue(good.Last);
            void Refused(RoomReport r, string why)
            {
                var res = sim.AdvanceRaidRoom(r);
                Assert.IsFalse(res.Ok, why);
                Assert.AreEqual(Loc.T(why), res.Msg);
                Assert.AreEqual(n, sim.Record.commands.Count, why + ": kayda girmez");
                Assert.AreEqual(0, sim.S.Raid.Reports.Count, why);
            }
            Refused(null, "Oda raporu eksik.");
            var wrongRoom = Copy(good); wrongRoom.Room = 2; Refused(wrongRoom, "Rapor bu odanın değil.");
            var wrongWay = Copy(good); wrongWay.Return = true; Refused(wrongWay, "Rapor bu odanın değil.");
            var small = Copy(good); small.Team.RemoveAt(2); Refused(small, "Rapor kadroyla uyuşmuyor.");
            var odd = Copy(good); odd.End = "draw"; Refused(odd, "Raporun bitişi tanınmıyor.");
            var notLast = Copy(good); notLast.Last = false; Refused(notLast, "Raporun son oda bilgisi tutarsız.");
            // Ek5-Y5b: "pass" (odadan geçiş) artık bir bitiş değil
            var pass = Copy(good); pass.End = "pass"; Refused(pass, "Raporun bitişi tanınmıyor.");

            Assert.IsTrue(sim.AdvanceRaidRoom(good).Ok);
            Assert.AreEqual(n + 1, sim.Record.commands.Count);
            Assert.AreEqual("raid_room", sim.Record.commands.Last().kind);
            Assert.AreEqual(good.Encode(), sim.Record.commands.Last().a);
            Assert.AreNotSame(good, sim.S.Raid.Reports[0], "simülasyon kopyayı saklar");
            Assert.AreEqual(good.Encode(), sim.S.Raid.Reports[0].Encode());
            good.Turns = 99;
            Assert.AreNotEqual(99, sim.S.Raid.Reports[0].Turns);

            // Baskın tek raporla biter; sonra rapor reddedilir
            var end = Copy(sim.S.Raid.Reports[0]);
            Assert.IsTrue(sim.RaidRoomsClosed);
            Assert.IsNull(sim.RaidRoom);
            n = sim.Record.commands.Count;
            var after = sim.AdvanceRaidRoom(Copy(end));
            Assert.IsFalse(after.Ok);
            Assert.AreEqual(Loc.T("Baskının son odası raporlandı."), after.Msg);
            Assert.AreEqual(n, sim.Record.commands.Count);
            Assert.Throws<InvalidOperationException>(() => sim.OpenRaidRoom());
        }

        [Test]
        public void ResolveRaid_NeedsLastReport_UsesReports()
        {
            var sim = Sim();
            int n = sim.Record.commands.Count;
            var fake = new RaidResult { Success = true, Collateral = 9, Down = 0, Turns = 1, Hp = { 9, 9, 9 }, Armor = { 0, 0, 0 }, Reason = "sunum" };
            var early = sim.ResolveRaid(fake);
            Assert.IsFalse(early.Ok);
            Assert.AreEqual(Loc.T("Baskının son odası raporlanmadı."), early.Msg);
            Assert.AreEqual(n, sim.Record.commands.Count);
            Assert.IsNotNull(sim.S.Raid);
            for (int guard = 0; guard < 6 && !sim.RaidRoomsClosed; guard++)
            {
                var B = sim.OpenRaidRoom();
                PlayRoom(B);
                Assert.IsTrue(sim.AdvanceRaidRoom(sim.RaidRoomReport(B)).Ok);
            }
            Assert.IsTrue(sim.RaidRoomsClosed);
            var expected = sim.FacilityRaidResult();
            var rooms = sim.S.Raid.Reports.Select(r => r.Encode()).ToList();
            var res = sim.ResolveRaid(fake);
            Assert.IsTrue(res.Ok, res.Msg);
            Assert.AreEqual("raidres", sim.Record.commands.Last().kind);
            Assert.AreEqual(expected.Encode(), sim.Record.commands.Last().a, "kayda raporlardan toplanan sonuç yazılır");
            Assert.AreNotEqual(fake.Encode(), sim.Record.commands.Last().a);
            CollectionAssert.AreEqual(rooms, sim.S.RaidLog.Last().Rooms);
            Assert.AreEqual(expected.Success, sim.S.RaidLog.Last().Success);
            Assert.AreEqual(expected.Collateral, sim.S.RaidLog.Last().Collateral);
            Assert.IsNull(sim.S.Raid);
        }

        [Test]
        public void RaidRoom_RecordOrder()
        {
            foreach (uint seed in new uint[] { 79, 5, 17 })
            {
                var sim = Sim(seed);
                int start = sim.Record.commands.FindLastIndex(c => c.kind == "liberation_raid");
                var reps = PlayRaid(sim);
                var kinds = sim.Record.commands.Skip(start).Select(c => c.kind).ToList();
                Assert.AreEqual("liberation_raid", kinds[0]);
                Assert.AreEqual("raidres", kinds[kinds.Count - 1]);
                Assert.AreEqual(reps.Count, kinds.Count - 2);
                Assert.IsTrue(kinds.Skip(1).Take(reps.Count).All(k => k == "raid_room"), string.Join(",", kinds));
                Assert.IsTrue(reps.Count >= 1 && reps.Count <= 5);
                var lastRoom = sim.Record.commands[sim.Record.commands.Count - 2];
                Assert.IsTrue(RoomReport.Decode(lastRoom.a).Last, "raidres'ten önceki raid_room son oda");
                Assert.IsTrue(sim.Record.commands.Skip(start + 1).Take(reps.Count - 1).All(c => !RoomReport.Decode(c.a).Last));
            }
        }

        // ---------- Kaydet ve devam ----------
        static Simulation Restore(Simulation sim)
        {
            sim.Record.day = sim.S.Day;
            var r = Replay.Restore(sim.Record);
            Assert.AreEqual(0, r.ReplayFailures);
            return r;
        }

        static void SameRaid(Simulation sim, Simulation r, string at)
        {
            Assert.AreEqual(sim.S.Rng.State, r.S.Rng.State, at);
            CollectionAssert.AreEqual(sim.S.Raid.Reports.Select(x => x.Encode()).ToList(), r.S.Raid.Reports.Select(x => x.Encode()).ToList(), at);
            Assert.AreEqual(sim.RaidRoom, r.RaidRoom, at);
            Assert.AreEqual(Baskin.Signature(sim.OpenRaidRoom()), Baskin.Signature(r.OpenRaidRoom()), at);
        }

        [Test]
        public void MidRaid_Resume_SameBoard()
        {
            // Ek5-A2: emrin tek odası (saldırı odası). Odanın ortasında kaydet ve devam: tahta kayda girmez, aynı tahta açılır
            var sim = Sim();
            Assert.AreEqual(new RoomStep(FacilityMaps.AttackIndex), sim.RaidRoom.Value);
            SameRaid(sim, Restore(sim), "saldırı odası");
            var H = sim.OpenRaidRoom();
            Assert.IsTrue(Baskin.EndTurn(H));
            SameRaid(sim, Restore(sim), "saldırı odasının ortası");
            // Son oda raporlanıp sonuç yazılmadan çıkıldı: devamda tahta açılmaz, sonuç raporlardan
            PlayRoom(H, 0);
            Assert.IsTrue(sim.AdvanceRaidRoom(sim.RaidRoomReport(H)).Ok);
            Assert.IsTrue(sim.RaidRoomsClosed);
            var r = Restore(sim);
            Assert.IsTrue(r.RaidRoomsClosed);
            Assert.AreEqual(sim.FacilityRaidResult().Encode(), r.FacilityRaidResult().Encode());
            Assert.IsTrue(r.ResolveRaid(null).Ok, "tesiste verilen sonuç yok sayılır");
        }

        [Test]
        public void FullCampaign_Replay_SameState()
        {
            // En az iki baskınlı ilk kampanya (79'dan; sürüm 10'da 79'un ilk baskını Teknisyen'i kaybediyor ve yedek yok)
            Simulation sim = null;
            int raids = 0;
            for (uint seed = 79; seed < 99 && raids <= 1; seed++)
            {
                sim = ShelterEventKit.New(Bal(), seed);
                raids = 0;
                for (int shift = 0; shift < 8 && sim.S.Ending == null; shift++)
                {
                    if (TryStartRaid(sim)) { PlayRaid(sim); raids++; }
                    ShelterEventKit.Close(sim);
                }
            }
            Assert.Greater(raids, 1);
            Assert.IsTrue(sim.S.RaidLog.All(l => l.Rooms.Count >= 1 && l.Rooms.Count <= 5));
            Assert.IsTrue(sim.Record.commands.Any(c => c.kind == "raid_room"));
            var r = Restore(sim);
            Assert.AreEqual(State(sim), State(r));
            Assert.AreEqual(sim.S.Day, r.S.Day);
            Assert.AreEqual(sim.S.Trust, r.S.Trust);
            Assert.AreEqual(sim.S.Alarm, r.S.Alarm);
            Assert.AreEqual(sim.S.Rng.State, r.S.Rng.State);
            for (int i = 0; i < sim.S.RaidLog.Count; i++)
            {
                Assert.AreEqual(sim.S.RaidLog[i].Success, r.S.RaidLog[i].Success);
                CollectionAssert.AreEqual(sim.S.RaidLog[i].Rooms, r.S.RaidLog[i].Rooms);
            }
        }

        // ---------- Aşama 12: Katar ----------
        /// <summary>Komutlarla na'ya varılan harekâtta Katar baskını (kenardan düşen; Ek5-A2: tek oda, takip ve AYIR yok) ve sonraki vardiyalar; kayıttan yeniden
        /// oynatılan oyun aynı (raporlar, sonuç dizgisi, kişilerin yatışı).</summary>
        [Test]
        public void KatarCampaign_Replay_SameState()
        {
            var sim = SimAt(79, "na");
            FacilityConditionCampaignTests.Order(sim);
            FacilityConditionCampaignTests.KatarRaid(sim);
            var res = sim.Record.commands.Last(c => c.kind == "raidres").a;
            Assert.AreEqual(1, RaidResult.Decode(res).Overboard.Count, "raidres kenardan düşeni taşır");
            Assert.IsTrue(sim.Record.commands.Where(c => c.kind == "raid_room").Select(c => RoomReport.Decode(c.a)).Any(r => r.Team.Any(m => m.State == "k")));
            ShelterEventKit.Close(sim);
            for (int shift = 0; shift < 4 && sim.S.Ending == null; shift++)
            {
                if (TryStartRaid(sim)) PlayRaid(sim);
                ShelterEventKit.Close(sim);
            }
            var r = Restore(sim);
            Assert.AreEqual(State(sim), State(r));
            Assert.AreEqual(sim.S.Rng.State, r.S.Rng.State);
            for (int i = 0; i < sim.S.RaidLog.Count; i++)
                CollectionAssert.AreEqual(sim.S.RaidLog[i].Rooms, r.S.RaidLog[i].Rooms);
            CollectionAssert.AreEqual(sim.Record.commands.Select(c => c.kind + c.a + c.b).ToList(), r.Record.commands.Select(c => c.kind + c.a + c.b).ToList());
        }

        /// <summary>Katar vagonunun (Ek5-A2: saldırı odası; sürüm 15'te takipli dönüş odası) ortasında kaydet ve devam: aynı tahta ve aynı
        /// makineler; devam eden oyunda da baskın aynı biter.</summary>
        [Test]
        public void KatarRoom_Resume_SameBoard()
        {
            var sim = SimAt(79, "na");
            FacilityConditionCampaignTests.Order(sim);
            Simulation resumed = null;
            FacilityConditionCampaignTests.KatarRaid(sim, beforeRoom: s =>
            {
                Assert.AreEqual(new RoomStep(FacilityMaps.AttackIndex), s.RaidRoom.Value);
                // Odanın ortası: tahta açılıp hamle yapılır, sonra kaydedilir (tahta kayda girmez)
                var mid = s.OpenRaidRoom();
                Assert.IsTrue(Baskin.EndTurn(mid));
                resumed = Restore(s);
                SameRaid(s, resumed, "Katar vagonu");
                var a = s.OpenRaidRoom();
                var b = resumed.OpenRaidRoom();
                Assert.AreEqual("katar", a.Ev?.Id);
                var fa = a.Units.Where(u => u.Side == 'e' && !u.Dead).Select(u => $"{u.Type}:{u.X}:{u.Y}:{u.Hp}").ToList();
                CollectionAssert.AreEqual(fa, b.Units.Where(u => u.Side == 'e' && !u.Dead).Select(u => $"{u.Type}:{u.X}:{u.Y}:{u.Hp}").ToList());
            });
            Assert.IsNotNull(resumed);
            var again = Restore(sim);
            Assert.AreEqual(State(sim), State(again));
        }

        /// <summary>
        /// Ek5-A4 (kayıt 25): tesis baskınının kaydından devam. Tahta kayda girmez (baskın emri liberation_raid, oda bitince tek raid_room):
        /// saldırı odasının ortasında kaydedilen kayıt yeniden oynanınca oda baştan açılır ve tahta baskının ilk açılışındaki tahtayla
        /// aynıdır (imza eşit). Devam eden iki oyun aynı hamlelerle aynı biter; raid_room baskın başına bir kez. Kayıt kopyası elle
        /// kurulur (JsonUtility'siz; JSON yolu <see cref="FacilityJsonTests"/>'te).
        /// </summary>
        [Test]
        public void Record25_Resume_RoomOpensFromStart_SameBoard()
        {
            var sim = Sim();
            Assert.AreEqual(28, sim.Record.version);
            Assert.AreEqual(FacilityMaps.FingerprintFor(sim.B), sim.Record.facility);
            Assert.AreEqual("f18", sim.Record.facility);
            Assert.AreEqual("liberation_raid", sim.Record.commands.Last().kind);
            string fresh = Baskin.Signature(sim.OpenRaidRoom());
            // Odanın ortası: iki tur geçer, tahta ilerler ama kayda bir şey yazılmaz
            var H = sim.OpenRaidRoom();
            for (int i = 0; i < 2 && H.Phase == "player"; i++) Assert.IsTrue(Baskin.EndTurn(H));
            Assert.AreNotEqual(fresh, Baskin.Signature(H), "tahta ilerledi");
            Assert.AreEqual("liberation_raid", sim.Record.commands.Last().kind, "tahta hamleleri kayda yazılmaz");

            sim.Record.day = sim.S.Day;
            var rec = new GameRecord
            {
                version = sim.Record.version, seed = sim.Record.seed, balance = sim.Record.balance.Clone(), day = sim.Record.day,
                map = sim.Record.map, facility = sim.Record.facility,
                commands = sim.Record.commands.Select(c => new SavedCommand { day = c.day, kind = c.kind, a = c.a, b = c.b }).ToList(),
            };
            Assert.IsTrue(Replay.MapMatches(rec));
            var r = Replay.Restore(rec);
            Assert.AreEqual(0, r.ReplayFailures);
            Assert.AreEqual(28, r.Record.version);
            Assert.AreEqual(sim.S.Rng.State, r.S.Rng.State);
            Assert.AreEqual(0, r.S.Raid.Reports.Count);
            Assert.AreEqual(new RoomStep(FacilityMaps.AttackIndex), r.RaidRoom.Value, "devam saldırı odasından");
            var R = r.OpenRaidRoom();
            Assert.AreEqual(fresh, Baskin.Signature(R), "oda baştan açılır, tahta aynı");

            // Devam: iki oyunda baştan açılan tahta aynı hamlelerle oynanır
            var A = sim.OpenRaidRoom();
            Assert.AreEqual(fresh, Baskin.Signature(A));
            PlayRoom(A, 0);
            PlayRoom(R, 0);
            Assert.AreEqual(Baskin.Signature(A), Baskin.Signature(R));
            Assert.IsTrue(sim.AdvanceRaidRoom(sim.RaidRoomReport(A)).Ok);
            Assert.IsTrue(r.AdvanceRaidRoom(r.RaidRoomReport(R)).Ok);
            Assert.IsTrue(sim.RaidRoomsClosed, "tek oda: ilk raid_room son oda");
            Assert.IsTrue(r.RaidRoomsClosed);
            Assert.IsTrue(sim.ResolveRaid(sim.FacilityRaidResult()).Ok);
            Assert.IsTrue(r.ResolveRaid(r.FacilityRaidResult()).Ok);
            int start = sim.Record.commands.FindLastIndex(c => c.kind == "liberation_raid");
            CollectionAssert.AreEqual(new[] { "liberation_raid", "raid_room", "raidres" }, sim.Record.commands.Skip(start).Select(c => c.kind).ToArray());
            CollectionAssert.AreEqual(sim.Record.commands.Select(c => c.day + c.kind + c.a + c.b).ToList(), r.Record.commands.Select(c => c.day + c.kind + c.a + c.b).ToList());
            Assert.AreEqual(State(sim), State(r));
            Assert.AreEqual(State(sim), State(Restore(sim)));
        }

        // ---------- Sürüm ve parmak izi ----------
        /// <summary>Kayıt 28 (eski adı <c>Version_Is27</c>): roller kalktı, yetenekleri kişinin kitleri verir; tesis izi f16 kalır. Kayıt 26 (Ek5-Y2): Sedye çıkışta yatanları da çıkarır, yıkım önleminin 2. kademesi dört çift duvar; tesis izi f16 kalır (üretici
        /// değişmedi). Kayıt 25 (Ek5-A4; eski adları <c>Version_Is24</c>, <c>Version_Is25</c>): tesis baskını tek oda, savunma tek oda, f16. Kayıt 25 ve öncesi yüklenmez.</summary>
        [Test]
        public void Version_Is28()
        {
            Assert.AreEqual(28, GameRecord.CurrentVersion, "28: roller kalktı (yetenek kitten: Levye, EMP kiti, Kanca), üç eşya, SAHA ustalığı, kanca yanına kadar çeker, menfez herkese; 27: baskında tur sınırı yok, üç telsiz istasyonu, yeni hedef seçimi, en az hareket 3, pano kilidi kalktı; 26: Sedye çıkışta yatanları da çıkarır, yıkım 2. kademe dört çift duvar; 25: tesis baskını tek oda (Ek 5), raid_room saldırıda baskın başına bir kez, savunma tek oda (Ek5-S8 a), tesis izi f16; 24: bakım/ikmal/eğitim kalktı, karakter geliştirme; 23: Mars finali; 22: görevde iyileşme; 21: tek tahta kaldırıldı, tesis baskını tek kip; 20: g5 paket yerleşimi; 19: tesis oda zinciri (raid_room), tesis parmak izi");
            Assert.AreEqual(28, new GameRecord().version);
            Assert.AreEqual(28, Simulation.NewGame(79, new Balance()).Record.version);
        }

        /// <summary>Tek kip (kayıt 21): tesis izi hiç boş değil. Varsayılan denge (saha açık) f18, saha kapalıyken f8s18 (sürüm 18; önce
        /// f16 / f8s16, f15 / f8s15 …); boş izli kayıt (eski tek tahta kaydı) geçerli harita iziyle de yükleme süzgecinden geçmez.</summary>
        [Test]
        public void Fingerprint_NeverEmpty()
        {
            Assert.AreEqual("f18", FacilityMaps.FingerprintFor(new Balance()));
            Assert.AreEqual("f8s18", FacilityMaps.FingerprintFor(new Balance { infiltratorFieldEnabled = false }));
            var sim = Simulation.NewGame(79, new Balance());
            Assert.AreEqual("f18", sim.Record.facility);
            Assert.IsTrue(Replay.MapMatches(sim.Record));
            Assert.IsNotEmpty(sim.Record.map);
            sim.Record.facility = "";
            Assert.IsFalse(Replay.MapMatches(sim.Record), "izsiz kayıt geçerli haritayla da reddedilir");
            sim.Record.facility = null;
            Assert.IsFalse(Replay.MapMatches(sim.Record));
        }

        [Test]
        public void Facility_Fingerprint()
        {
            var on = Simulation.NewGame(79, Bal());
            Assert.AreEqual("f18", on.Record.facility);
            Assert.AreEqual("f18", on.Record.facility, "18: donanım ve büyük sandık kalktı; 17: menfez bir duvarın iki yanında; 16: kanat başına tek oda (Ek 5, kayıt 25); 15: istif; 14: kereste ve soğuk koridor; 13: döküm oluğu ve su basmış bölme; 12: kabin ve varil; 11: robot kol ve yürüyen yol (saha kapalıyken f8s11); 10: simetrik geçit, geçenlerle devam, kasayı her uzman açar (saha kapalıyken f8s10); 9: sahadaki sızmacı (saha kapalıyken f8); 6: aşama 12 (Katar ve Yalpa); 5: aşama 11 (kalıcı tahta, kuşatma ve savunma); 4: aşama 10 (önlem defteri); 3: aşama 8 (ekipman, sunucu ödülü, tesis kipinde üretim); 2: aşama 6 (büyük sandık nişi, düşen kişi ve ölüm kuralı)");
            Assert.AreEqual(on.Record.facility, on.FacilityFingerprint);
            Assert.IsTrue(Replay.MapMatches(on.Record));
            on.Record.facility = "f8";
            Assert.IsFalse(Replay.MapMatches(on.Record));
            Assert.Throws<InvalidOperationException>(() => Replay.Restore(on.Record));
            on.Record.facility = "";
            Assert.IsFalse(Replay.MapMatches(on.Record), "izsiz tesis kaydı süzgeçten geçmez");
            var r = Replay.Restore(on.Record);
            Assert.AreEqual("f18", on.Record.facility, "Restore boşu doldurur (koddan kurulan geçici kayıt)");
            Assert.AreEqual(0, r.ReplayFailures);
            on.Record.facility = null;
            Replay.Restore(on.Record);
            Assert.AreEqual("f18", on.Record.facility);
            on.Record.facility = "f16";
            Assert.IsFalse(Replay.MapMatches(on.Record), "üretici 16'nın tesis kaydı (f16; menfez uçları odanın iki ayrı yerinde) yüklenmez");
            Assert.Throws<InvalidOperationException>(() => Replay.Restore(on.Record));
            on.Record.facility = "f15";
            Assert.IsFalse(Replay.MapMatches(on.Record), "kayıt 24'ün tesis kaydı (f15; üç odalı kanat) yüklenmez");
            Assert.Throws<InvalidOperationException>(() => Replay.Restore(on.Record));
            on.Record.facility = "f1";
            Assert.IsFalse(Replay.MapMatches(on.Record), "aşama 2–5'in tesis kaydı (f1) yüklenmez");
            Assert.Throws<InvalidOperationException>(() => Replay.Restore(on.Record));
            on.Record.facility = "f5";
            Assert.IsFalse(Replay.MapMatches(on.Record), "aşama 11'in tesis kaydı (f5) yüklenmez");
            Assert.Throws<InvalidOperationException>(() => Replay.Restore(on.Record));
            on.Record.facility = "f4";
            Assert.IsFalse(Replay.MapMatches(on.Record), "aşama 10'un tesis kaydı (f4) yüklenmez");
            Assert.Throws<InvalidOperationException>(() => Replay.Restore(on.Record));
            on.Record.facility = "f2";
            Assert.IsFalse(Replay.MapMatches(on.Record), "aşama 6'nın tesis kaydı (f2) yüklenmez");
            Assert.Throws<InvalidOperationException>(() => Replay.Restore(on.Record));
            on.Record.facility = "f3";
            Assert.IsFalse(Replay.MapMatches(on.Record), "aşama 8–9'un tesis kaydı (f3) yüklenmez");
            Assert.Throws<InvalidOperationException>(() => Replay.Restore(on.Record));
            Assert.AreEqual("", FacilityMaps.FingerprintFor(null), "dengesiz çağrı (savunma amaçlı)");
        }

        [Test]
        public void RaidRoom_EmptyReport_Fails()
        {
            var on = Sim();
            on.Record.commands.Add(new SavedCommand { day = on.S.Day, kind = "raid_room", a = null });
            on.Record.day = on.S.Day;
            Assert.AreEqual(1, Replay.Restore(on.Record).ReplayFailures, "boş rapor sessiz geçmez");
        }
    }
}
