using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;
using static Corrigible.Tests.FacilityKit;

namespace Corrigible.Tests
{
    /// <summary>
    /// Tesis aşama 12, simülasyon (Docs/TESIS-BASKINLARI-TASARIMI.md §10.1, §10.2; aşama 12 tasarımı §6, §8.4): na ve oc emrinin şartı
    /// (Katar, Yalpa) ve okuyucuları (<see cref="Simulation.RegionEvent"/>, <see cref="Simulation.RegionNote"/>), kenardan düşen kadro
    /// üyesinin dönüşü (ölmez, <see cref="Balance.facilityFallInjuryTurns"/> vardiya yatar; Revir, beceri ve deneyim yok), "ekip düştü"
    /// baskını, oda raporunun Katar alanlarının yapısal denetimi (<see cref="Simulation.AdvanceRaidRoomCheck"/>) ve yeni adlar. Harekât
    /// yalnız komutlarla kurulur (<see cref="FacilityKit.SimAt"/>); Katar baskını betikli sürücüyle (<see cref="KatarRaid"/>) oynanır.
    /// </summary>
    public class FacilityConditionCampaignTests
    {
        static RoomReport Copy(RoomReport r) => RoomReport.Decode(r.Encode());
        static Baskin.Pt Pt(int x, int y) => new Baskin.Pt(x, y);

        /// <summary>Kadro sırasıyla uzmanların kareleri: EMP uzmanı (3,3), Analist (3,0) açık kenarda, öbürü (5,5).</summary>
        static Baskin.Pt[] FallSpots(Baskin.BState B) =>
            B.Units.Where(Baskin.IsSpecialist).OrderBy(u => u.Slot).Select(u => u.Type == "emp" ? Pt(3, 3) : u.Type == "ana" ? Pt(3, 0) : Pt(5, 5)).ToArray();

        static Baskin.Unit OfType(Baskin.BState B, string type) => B.Units.First(u => Baskin.IsSpecialist(u) && u.Type == type);

        static void Advance(Simulation sim, Baskin.BState B, string at)
        {
            var ok = sim.AdvanceRaidRoom(sim.RaidRoomReport(B));
            Assert.IsTrue(ok.Ok, at + ": " + ok.Msg);
        }

        /// <summary>
        /// Süren na baskınını (Katar) yalnız komut ve tahta kurulumuyla oynar. Ek5-A2: emrin tek odası saldırı odasıdır (Katar vagonu);
        /// <paramref name="beforeRoom"/> oda açılmadan çağrılır. Düz zeminde EMP uzmanı Analist'i açık kenardan düşürür ("k").
        /// <paramref name="teamDown"/>: öbür iki uzman da yere düşer, baskın odada biter. Değilse oda betikli oynanır (kaçış,
        /// <see cref="FacilityKit.PlayRoom"/>). Tek rapor dosyalanınca <paramref name="beforeResult"/> çağrılır; sonuç raporlardan yazılır
        /// (<see cref="Simulation.ResolveRaid"/>). Kadro (emir kopyası) döner. Sürüm 15'in takip ve AYIR yolu (dönüş odası) Ek 5'te yoktur.
        /// </summary>
        internal static List<SquadSlot> KatarRaid(Simulation sim, bool teamDown = false, Action<Simulation> beforeRoom = null, Action<Simulation> beforeResult = null)
        {
            Assert.AreEqual("katar", sim.S.Raid.Params.Event, "na emri Katar taşır");
            var squad = sim.S.Raid.Params.Squad.ToList();
            Assert.AreEqual(new RoomStep(FacilityMaps.AttackIndex), sim.RaidRoom.Value);
            beforeRoom?.Invoke(sim);
            // Saldırı odası (Katar vagonu): Analist kenardan düşer
            var H = sim.OpenRaidRoom();
            Assert.AreEqual(FacilityMaps.AttackIndex, H.Room.Index);
            Assert.AreEqual("katar", H.Ev?.Id, "saldırı odası Katar vagonu");
            Flat(H, FallSpots(H));
            var ana = OfType(H, "ana");
            Assert.IsTrue(Baskin.IsOpenEdge(H, ana.X, ana.Y));
            Assert.IsTrue(Baskin.DoAct(H, OfType(H, "emp").Id, 3, 1), "EMP");
            Assert.IsTrue(ana.Overboard && ana.Dead, "Analist vagondan düştü");
            if (teamDown)
            {
                Down(H, OfType(H, "tek"));
                Down(H, OfType(H, "emp"));
                Assert.IsTrue(Baskin.EndTurn(H));
                Assert.AreEqual("lost", H.Phase);
                Advance(sim, H, "ekip düştü");
            }
            else
            {
                PlayRoom(H, 0);
                Advance(sim, H, "saldırı odası");
            }
            Assert.IsTrue(sim.RaidRoomsClosed, "tek rapor son rapordur");
            beforeResult?.Invoke(sim);
            var res = sim.ResolveRaid(sim.FacilityRaidResult());
            Assert.IsTrue(res.Ok, res.Msg);
            return squad;
        }

        /// <summary>Bölgenin sıradaki sektörüne kadro ve emir (Assert).</summary>
        internal static void Order(Simulation sim)
        {
            ShelterEventKit.FillSquad(sim);
            var started = sim.StartLiberationRaid(sim.NextLiberationSector(sim.S.Liberation.CurrentRegion).Id);
            Assert.IsTrue(started.Ok, started.Msg);
        }

        // ---------- 1. Emir ve okuyucular ----------
        [Test]
        public void Orders_CarryConditions_AndReaders()
        {
            var na = SimAt(79, "na");
            Assert.AreEqual("katar", na.RegionEvent("na"));
            Assert.AreEqual("yalpa", na.RegionEvent("oc"));
            Assert.AreEqual("asansor", GameData.Region("na").Event, "bölgenin bugünkü olayı değişmez");
            Assert.AreEqual(GameData.Region("na").FacilityNote, na.RegionNote("na"));
            Assert.AreEqual(GameData.Region("oc").FacilityNote, na.RegionNote("oc"));
            Assert.AreEqual(GameData.Region("weu").Event, na.RegionEvent("weu"), "öbür bölgelerde şart bugünkü olay");
            Assert.AreEqual(GameData.Region("weu").BuildingNote, na.RegionNote("weu"));
            Assert.IsNull(GameData.Region("weu").FacilityNote);
            Assert.IsNull(na.RegionEvent("xx"));
            Assert.IsNull(na.RegionNote("xx"));
            Order(na);
            Assert.AreEqual("katar", na.S.Raid.Params.Event);
            Assert.AreEqual(na.RegionEvent("na"), na.S.Raid.Params.Event, "okuyucu emirle aynı kural");
            Assert.AreEqual("katar", na.OpenRaidRoom().Params.Event);

            var oc = SimAt(79, "oc");
            Order(oc);
            Assert.AreEqual("yalpa", oc.S.Raid.Params.Event);
            Assert.AreEqual(oc.RegionEvent("oc"), oc.S.Raid.Params.Event);
            Assert.AreEqual(1, oc.S.Raid.Params.Rooms.Count, "Ek5-A2: kanadın tek odası");

            // Alt bayraklar kapalı: tesis aşama 11'in olayları
            var sub = Bal();
            sub.facilityKatar = false;
            sub.facilityYalpa = false;
            var subSim = Simulation.NewGame(79, sub);
            Assert.AreEqual("asansor", subSim.RegionEvent("na"));
            Assert.AreEqual("yag", subSim.RegionEvent("oc"));
            Assert.AreEqual(GameData.Region("na").BuildingNote, subSim.RegionNote("na"));
            // Bölge olayları kapalı: olay yok, statik not
            var calm = Simulation.NewGame(79, Bal(events: false));
            Assert.IsNull(calm.RegionEvent("na"));
            Assert.AreEqual(GameData.Region("na").BuildingNote, calm.RegionNote("na"));
        }

        // ---------- 1b. Odanın tur bütçesi okuyucusu (aşama 12 kapanışı) ----------
        /// <summary>
        /// <see cref="Simulation.FacilityRoomTurns"/> (bina planının yatış takvimi bunu okur) = emrin o odada açtığı ilk ziyaret tahtasının
        /// MaxTurns'ü: na (hedefte "kisa") ve oc, kanadın tek odası (Ek5-A2; hedef tipi); Eşik kazanımı saldırı odasına işler (Ek5-S57);
        /// denge değişince ikisi birlikte değişir. Sunum kuralı kopyalamaz; Core'un kuralı değişirse bu test kırılır.
        /// </summary>
        [Test]
        public void FacilityRoomTurns_EqualsTheOpenedBoard()
        {
            foreach (var (region, tune, threshold) in new (string, Action<Balance>, bool)[]
                     {
                         ("na", null, false), ("oc", null, false), ("na", b => { b.facilityTargetTurns = 6; b.facilityMiddleTurns = 4; }, false),
                         ("na", null, true), ("oc", null, true),
                     })
            {
                var sim = SimAt(79, region, tune);
                if (threshold) sim.Facility.Perks.Add(FacilityGear.Threshold);
                Order(sim);
                var p = sim.S.Raid.Params;
                var rooms = p.Rooms.Select(id => sim.FacilityPlan.Rooms.First(r => r.Id == id)).ToList();
                CollectionAssert.AreEqual(new[] { RoomType.Target }, rooms.Select(r => r.Type).ToArray());
                var turns = rooms.Select(r => Baskin.CreateRoom(p, r, RaidChain.Setup(sim.B, r, p)).MaxTurns).ToArray();
                CollectionAssert.AreEqual(turns, rooms.Select(sim.FacilityRoomTurns).ToArray(), region + (threshold ? " Eşik" : ""));
                Assert.AreEqual(turns[0], sim.OpenRaidRoom().MaxTurns, "gerçek emrin ilk tahtası");
                int target = sim.B.facilityTargetTurns - (region == "na" ? 1 : 0) + (threshold ? sim.B.facilityThresholdTurns : 0);
                CollectionAssert.AreEqual(new[] { target }, turns, "na hedefi kısa nöbet; Eşik saldırı odasına");
            }
            Assert.AreEqual(0, SimAt(79, "na").FacilityRoomTurns(null));
        }

        // ---------- 2. Kenardan düşen yaşar ve yatar ----------
        [Test]
        public void Overboard_Survives_LaidUpFlat_NoInfirmaryNoSkillNoExperience()
        {
            // Revir ve beceri indirimi bu dengede her düşenin yatışını kısaltırdı: kenardan düşene işlemez
            var sim = SimAt(79, "na", b =>
            {
                b.boardFieldSkillRecoveryTier = 0;
                b.boardFieldSkillRecoveryBonus = 2;
                b.facilityInfirmaryShifts = 2;
            });
            sim.Facility.Perks.Add(FacilityGear.Infirmary);
            Order(sim);
            Assert.IsTrue(sim.S.Raid.Params.Perks.Contains(FacilityGear.Infirmary));
            var slots = sim.S.Raid.Params.Squad;
            int a = slots.FindIndex(s => s.Type == "ana");
            var person = sim.Board.People.First(p => p.Id == slots[a].PersonId);
            int xp = person.Skill("ana");
            var gear = sim.Board.Equipment.Where(e => e.OwnerId == person.Id).Select(e => e.Id).OrderBy(x => x).ToList();
            var others = slots.Where((s, i) => i != a).Select(s => sim.Board.People.First(p => p.Id == s.PersonId)).ToList();

            var squad = KatarRaid(sim);
            var log = sim.S.RaidLog.Last();
            var rooms = log.Rooms.Select(RoomReport.Decode).ToList();
            Assert.AreEqual("k", rooms.Last().Team[a].State, "rapor kenardan düşeni taşır");
            Assert.AreEqual(1, rooms.Count, "Ek5-A2: tek oda raporu (takip ve AYIR yok)");
            var res = RaidResult.Decode(sim.Record.commands.Last(c => c.kind == "raidres").a);
            CollectionAssert.AreEqual(new[] { a }, res.Overboard);

            Assert.IsTrue(person.Alive, "kenardan düşen ölmez");
            Assert.AreEqual(0, person.Hp);
            Assert.AreEqual(sim.B.facilityFallInjuryTurns, person.Down, "düz yatış: Revir ve beceri işlemez");
            Assert.AreEqual(5, person.Down);
            Assert.AreEqual("rest", person.Job);
            Assert.AreEqual(xp, person.Skill("ana"), "deneyim yok");
            CollectionAssert.AreEqual(gear, sim.Board.Equipment.Where(e => e.OwnerId == person.Id).Select(e => e.Id).OrderBy(x => x).ToList(), "eşyası sahibinde");
            var o = log.LiberationReward.Squad[a];
            Assert.IsTrue(o.Overboard && o.Down && !o.Dead);
            Assert.IsFalse(log.LiberationReward.Squad.Where((x, i) => i != a).Any(x => x.Overboard));
            StringAssert.Contains(Loc.F("{0} vagondan düştü; {1} vardiya yatış gerekiyor.", person.Name, 5), sim.Board.RaidSummary);
            Assert.IsTrue(others.All(p => p.Alive && p.Down == 0), "ayakta dönenler");
            Assert.AreEqual(3, squad.Count);

            // En az 1 vardiya
            var zero = SimAt(79, "na", b => b.facilityFallInjuryTurns = 0);
            Order(zero);
            int z = zero.S.Raid.Params.Squad.FindIndex(s => s.Type == "ana");
            var zp = zero.Board.People.First(p => p.Id == zero.S.Raid.Params.Squad[z].PersonId);
            KatarRaid(zero);
            Assert.IsTrue(zp.Alive);
            Assert.AreEqual(1, zp.Down);
        }

        // ---------- 3. Ekip düştü ----------
        [Test]
        public void TeamDown_OverboardLives_LyingDie()
        {
            var sim = SimAt(79, "na");
            Order(sim);
            var squad = KatarRaid(sim, teamDown: true);
            var log = sim.S.RaidLog.Last();
            Assert.IsFalse(log.Success);
            var last = RoomReport.Decode(log.Rooms.Last());
            for (int i = 0; i < squad.Count; i++)
            {
                var p = sim.Board.People.First(x => x.Id == squad[i].PersonId);
                if (squad[i].Type == "ana")
                {
                    Assert.AreEqual("k", last.Team[i].State);
                    Assert.IsTrue(p.Alive, "kenardan düşen yaşar");
                    Assert.AreEqual(sim.B.facilityFallInjuryTurns, p.Down);
                    Assert.IsTrue(log.LiberationReward.Squad[i].Overboard);
                }
                else
                {
                    Assert.AreEqual("d", last.Team[i].State);
                    Assert.IsFalse(p.Alive, "yerde yatan çıkarılmadı: ölür");
                    Assert.IsTrue(log.LiberationReward.Squad[i].Dead);
                    Assert.IsFalse(log.LiberationReward.Squad[i].Overboard);
                }
            }
        }

        // ---------- 4. Rapor denetimi ----------
        /// <summary>
        /// Oda raporunda kenardan düşenin ("k") yapısal denetimi, tek odalı emirde (Ek5-A2; rapor kapı kuralından bağımsız, geri
        /// çekilmeyle): Katar vagonunda (saldırı odası) kabul; düştüğü oda Katar değilse ret. Katar dışı tesiste (weu) reddedilir. Takip ve
        /// AYIR alanlarının denetimi alanlarla birlikte kalktı (Ek5-Y5a).
        /// </summary>
        [Test]
        public void AdvanceRaidRoomCheck_KatarFields()
        {
            var sim = SimAt(79, "na");
            Order(sim);
            void Refused(RoomReport r, string why)
            {
                int n = sim.Record.commands.Count, reps = sim.S.Raid.Reports.Count;
                Assert.AreEqual(Loc.T(why), sim.AdvanceRaidRoomCheck(r), why);
                Assert.IsFalse(sim.AdvanceRaidRoom(r).Ok);
                Assert.AreEqual(n, sim.Record.commands.Count, why + ": kayda girmez");
                Assert.AreEqual(reps, sim.S.Raid.Reports.Count);
            }
            const string Edge = "Kenardan düşme yalnız Katar vagonunda olur.";
            // Saldırı odası (Katar): Analist kenardan düşer, ekip geri çekilir
            var H = sim.OpenRaidRoom();
            Assert.AreEqual("katar", H.Ev?.Id);
            Flat(H, FallSpots(H));
            Assert.IsTrue(Baskin.DoAct(H, OfType(H, "emp").Id, 3, 1));
            Assert.IsTrue(Baskin.Retreat(H));
            var h = sim.RaidRoomReport(H);
            Assert.IsTrue(h.Last);
            Assert.AreEqual("lost", h.End);
            Assert.IsTrue(h.Team.Any(m => m.State == "k"));
            var h5 = Copy(h); h5.Team.First(m => m.State == "k").Fell = 1; Refused(h5, Edge);
            Assert.IsNull(sim.AdvanceRaidRoomCheck(h));
            Assert.IsTrue(sim.AdvanceRaidRoom(h).Ok, "Katar odasında \"k\" geçerli");

            // Katar dışı tesis (weu): saldırı odasının raporunda kenardan düşen reddedilir
            var weu = Sim();
            var WH = weu.OpenRaidRoom();
            Assert.AreEqual(FacilityMaps.AttackIndex, WH.Room.Index);
            Assert.IsTrue(Baskin.Retreat(WH));
            var wh = weu.RaidRoomReport(WH);
            var w3 = Copy(wh); w3.Team[0] = new RoomMember { State = "k", Fell = FacilityMaps.AttackIndex, X = 3, Y = 0 };
            Assert.AreEqual(Loc.T(Edge), weu.AdvanceRaidRoomCheck(w3));
            Assert.IsNull(weu.AdvanceRaidRoomCheck(wh));
        }

        // ---------- 5. Adlar ----------
        [Test]
        public void Names_TrainAndRig()
        {
            var na = GameData.Region("na");
            Assert.AreEqual("Sevkiyat katarı", na.Building);
            CollectionAssert.AreEqual(new[] { "Yük vagonları", "Ayıklama vagonu", "Sunucu vagonu" }, new[] { na.Sector(0), na.Sector(1), na.Sector(2) });
            // Rev6 (S55): binanın notu şimdiki şartı anlatır; tesis notu aynı metin. Ek5-Y7a (Ek5-S197 a): baskın tek vagonda geçer, makinelerin
            // geçtiği sonraki vagonun sözü nottan ve Katar'ın cümlesinden kalktı
            Assert.AreEqual(na.FacilityNote, na.BuildingNote);
            StringAssert.Contains("kuzey ve güney kenarı açık", na.FacilityNote);
            StringAssert.EndsWith("dışarı itilen düşer.", na.FacilityNote);
            StringAssert.DoesNotContain("sonraki vagon", na.FacilityNote);
            StringAssert.DoesNotContain("atlar", na.FacilityNote);
            var oc = GameData.Region("oc");
            Assert.AreEqual("Yüzer maden platformu", oc.Building);
            CollectionAssert.AreEqual(new[] { "Kumanya güvertesi", "Bant galerisi", "Makine dairesi" }, new[] { oc.Sector(0), oc.Sector(1), oc.Sector(2) });
            Assert.AreEqual(oc.FacilityNote, oc.BuildingNote);
            StringAssert.Contains("batıya, doğuya, batıya", oc.FacilityNote);
            // §B.9: cn (robot kol) ve sea (yürüyen yol) de tesis notu taşır
            CollectionAssert.AreEquivalent(new[] { "na", "sa", "eeu", "ru", "me", "af", "in", "cn", "jk", "sea", "oc" }, GameData.Regions.Where(r => r.FacilityNote != null).Select(r => r.Id).ToArray(), "tesis notu yalnız yeni şartlı bölgelerde");
        }
    }
}
