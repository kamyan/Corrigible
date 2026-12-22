using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;
using static Corrigible.Tests.FacilityKit;

namespace Corrigible.Tests
{
    /// <summary>
    /// Tesis aşama 12, Katar (na, "katar"; Docs/TESIS-BASKINLARI-TASARIMI.md §10.1): kimlik ve plan (doğu geçidi), açık kenardan düşme
    /// (makine yok olur, ekip üyesi "k": ölmez, yatar; taşıyıcının yükü son karede; köpek, tutsak, aygıt), cıvata, geri alma ve önizleme,
    /// rapor ve sonuç dizgileri, savunmada kenar kapalı. Tahta ve zincir düzeyi (plan 79, na_1 kanadı).
    /// <para>Ek5-A3c (sürüm 16, tek oda; Ek5-S5, Ek5-S7 c): Katar kanadının tek odası saldırı odasıdır (Katar şartlı, kapısı doğu sütununda
    /// H5/H4). Giriş vagonu, sonraki vagon, GEÇ ve dönüş yoktur: kaçış tesisin girişidir, makineler takip etmez,
    /// AYIR yalnız kartta kalır (tahtada yolu Ek5-Y5a'da silindi). Zincir testleri buna göre yeniden yazıldı (eski adları belgelerinde).</para>
    /// </summary>
    public class FacilityTrainTests
    {
        static readonly Balance B0 = Bal();
        static IReadOnlyList<FacilityRoom> NaWing(int w = 1) => Wing("na_" + w);
        static RaidParams P(int w = 1, int seed = 11) => Params(NaWing(w), seed);
        static Baskin.Pt Pt(int x, int y) => new Baskin.Pt(x, y);
        static readonly int[] North = Baskin.Dirs[0], East = Baskin.Dirs[1], South = Baskin.Dirs[2], West = Baskin.Dirs[3];

        /// <summary>Saldırı odası (Katar) gidiş tahtası (Ek5-A3c: tek oda, raporsuz; sürüm 15'te elle G raporundan sonraki A); düz zemin,
        /// makinesiz; uzmanlar verilen karelerde.</summary>
        static Baskin.BState Wagon(RaidParams p, List<RoomReport> reps, params Baskin.Pt[] spots)
        {
            var B = Open(p, reps);
            Assert.AreEqual(RaidChain.AttackRoom(p), B.Room.Index);
            Assert.AreEqual("katar", B.Ev?.Id, "saldırı odası Katar odası");
            Flat(B, spots);
            return B;
        }

        static Baskin.BState Wagon(params Baskin.Pt[] spots) => Wagon(P(), new List<RoomReport>(), spots);

        static Baskin.Fx FxOf(Baskin.BState B, string k, int unit) => B.FxList.FirstOrDefault(f => f.K == k && f.Unit == unit);

        /// <summary>Saldırı odası (Katar) kaçışta (Ek5-A3c: tek oda, tesisin girişi; sürüm 15'te elle G ve A raporundan sonraki H): düz zemin;
        /// uzmanlar verilen karelerde.</summary>
        static Baskin.BState EscapeWagon(RaidParams p, List<RoomReport> reps, params Baskin.Pt[] spots)
        {
            var B = Wagon(p, reps, spots);
            StartEscape(B);
            Assert.IsTrue(Baskin.IsFinalExit(B));
            return B;
        }

        /// <summary>Kopya önizlemesi (<see cref="Baskin.Preview"/>) uygulamayla aynı: efektler, yer değişimleri ve imza.</summary>
        static void ActPreviewedAbility(Baskin.BState B, Baskin.Unit u, Baskin.Pt at)
        {
            string dump = FullDump(B);
            var pv = Baskin.Preview(B, u.Id, at.X, at.Y);
            Assert.AreEqual(dump, FullDump(B), "önizleme durumu değiştirdi");
            var before = B.Units.ToDictionary(v => v.Id, v => (v.X, v.Y));
            Assert.IsTrue(Baskin.DoAct(B, u.Id, at.X, at.Y));
            CollectionAssert.AreEqual(pv.Fx.Select(f => f.K + f.X + f.Y + f.Unit + f.Obj + f.Dx + f.Dy), B.FxList.Select(f => f.K + f.X + f.Y + f.Unit + f.Obj + f.Dx + f.Dy), "önizleme efektleri");
            var moved = B.Units.Where(v => before.ContainsKey(v.Id) && before[v.Id] != (v.X, v.Y)).Select(v => v.Id).OrderBy(i => i);
            CollectionAssert.AreEqual(moved, pv.Moves.Select(m => m.Unit).OrderBy(i => i));
        }

        // ---------- 1. Kimlik ----------
        [Test]
        public void Katar_Identity()
        {
            foreach (var r in Plan79.Region("na"))
                Assert.AreEqual("katar", r.Event, r.Id);
            FacilityMaps.ClearCache();
            foreach (var r in FacilityMaps.For(79, new FacilityRules(false, true, true, true)).Region("na"))
                Assert.AreEqual("asansor", r.Event, "alt bayrak kapalı " + r.Id);
            FacilityMaps.ClearCache();
            var def = GameData.Region("na");
            Assert.AreEqual("katar", FacilityMaps.EventFor(def, new FacilityRules(true, false, true, true)));
            Assert.AreEqual("asansor", FacilityMaps.EventFor(def, new FacilityRules(false, true, true, true)));
            // Ek5-A3c (tek oda): kanadın tek odası saldırı odasıdır (na_1.3); giriş vagonu yok (sürüm 15'te na_1.1 şartsızdı)
            Assert.AreEqual(new[] { 0, Baskin.N - 1 }, Baskin.OpenEdgeRows(Plan79.Room("na_1.3")));
            Assert.IsNull(Plan79.Room("na_1.1"), "giriş vagonu yok");
            Assert.IsNull(Plan79.Room("na_1.2"), "ara vagon yok");
            Assert.IsEmpty(Baskin.OpenEdgeRows(Plan79.Room("weu_1.3")));
            // Tesis emri Katar'ı (varsayılan denge de), alt bayrak kapalıyken asansörü taşır
            Assert.AreEqual("katar", NaOrder(new Balance { shelterEventsEnabled = false, startFon = 100 }).Event);
            Assert.AreEqual("katar", NaOrder(Bal()).Event);
            var off = Bal();
            off.facilityKatar = false;
            Assert.AreEqual("asansor", NaOrder(off).Event);
        }

        /// <summary>weu (karargâh) tamamlanmış sayılır, na seçilir (komut), na_1 baskın emri verilir; emrin parametreleri.</summary>
        static RaidParams NaOrder(Balance b)
        {
            var sim = ShelterEventKit.New(b, 79);
            foreach (var s in sim.LiberationRegion("weu").Sectors) s.Captured = true;
            var sel = sim.SelectLiberationRegion("na");
            Assert.IsTrue(sel.Ok, sel.Msg);
            ShelterEventKit.FillSquad(sim);
            var r = sim.StartLiberationRaid("na_1");
            Assert.IsTrue(r.Ok, r.Msg);
            return sim.S.Raid.Params;
        }

        // ---------- 2. Doğu kapısı ----------
        /// <summary>Katar tesisinde saldırı odasının kapısı (batı girişi, kaçışta tesisin girişi) doğu sütununda, köşede değil (H5/H4); öbür
        /// bölgelerde doğu sütununda değil (D8/E8, döndürülmüş oda). Ek5-A3c (tek oda; Ek5-A1a'nın kapısı): eski
        /// adı <c>Katar_ForwardGate_EastColumn</c> (sürüm 15: G ve A'nın ileri geçidi doğudaydı, Yalpa odaları döndürülmezdi).</summary>
        [Test]
        public void Katar_Door_EastColumn()
        {
            for (uint seed = 1; seed <= 30; seed++)
                foreach (var r in new FacilityPlan(seed).Region("na"))
                    Assert.IsTrue(r.West.Count == 2 && r.West.All(f => f.X == Baskin.N - 1 && f.Y > 0 && f.Y < Baskin.N - 1), seed + " " + r.Id);
            for (uint seed = 1; seed <= 10; seed++)
                foreach (var region in new[] { "sa", "oc" })
                    foreach (var r in new FacilityPlan(seed).Region(region))
                        Assert.IsTrue(r.West.Count == 2 && r.West.All(f => f.X != Baskin.N - 1), seed + " " + r.Id);
        }

        // ---------- 3. Makine düşer ----------
        [Test]
        public void Katar_PushOffNorthSouth_MachineGone()
        {
            // EMP: hedefin kuzeyindeki makine kuzey kenarından düşer
            var reps = new List<RoomReport>();
            var p = P();
            var B = Wagon(p, reps, Pt(1, 6), Pt(3, 3), Pt(6, 6));
            var emp = BySlot(B, 1);
            var m = AddMachine(B, "dron", Pt(3, 0));
            Assert.IsTrue(Baskin.DoAct(B, emp.Id, 3, 1));
            Assert.IsTrue(m.Dead);
            Assert.AreEqual(0, m.Hp);
            var fall = FxOf(B, "fall", m.Id);
            Assert.IsNotNull(fall);
            Assert.AreEqual((3, 0, 0, -1), (fall.X, fall.Y, fall.Dx, fall.Dy));
            Assert.IsNull(FxOf(B, "push", m.Id), "düşen itme için push yazılmaz");
            Assert.IsNull(FxOf(B, "die", m.Id));
            Assert.IsNull(Baskin.CellAt(B, 3, 0).O, "hurda yok");
            Assert.IsTrue(B.Log.Any(l => l.Text == Loc.F("{0} kenardan düştü.", Baskin.UnitTypes["dron"].Name)));
            // Ek5-A3c (tek oda): ekip kaçışta kapıdan çıkar (sürüm 15'te A geçilirdi)
            StartEscape(B);
            ToGate(B);
            var r = File(p, reps, B);
            Assert.IsEmpty(r.Machines, "düşen makine raporda yok");

            // Sabotaj: Teknisyen güneydeki makineyi güney kenarından iter
            B = Wagon(Pt(4, 6), Pt(1, 1), Pt(6, 1));
            var tek = BySlot(B, 0);
            m = AddMachine(B, "dron", Pt(4, 7));
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 4, 7));
            Assert.IsTrue(m.Dead);
            Assert.AreEqual((4, 7, 0, 1), (FxOf(B, "fall", m.Id).X, FxOf(B, "fall", m.Id).Y, FxOf(B, "fall", m.Id).Dx, FxOf(B, "fall", m.Id).Dy));

            // Koşu darbesi: birinci itme kenara, ikincisi düşürür (bir push, bir fall)
            B = Wagon(Pt(1, 6), Pt(2, 6), Pt(6, 6));
            var ana = BySlot(B, 2);
            m = AddMachine(B, "dron", Pt(6, 1));
            Assert.IsTrue(Baskin.ActionTargets(B, ana, Baskin.ActRush).Any(t => t.X == 6 && t.Y == 1));
            Assert.IsTrue(Baskin.DoAction(B, ana.Id, Baskin.ActRush, 6, 1));
            Assert.IsTrue(m.Dead);
            Assert.AreEqual(1, B.FxList.Count(f => f.K == "push" && f.Unit == m.Id));
            Assert.AreEqual(1, B.FxList.Count(f => f.K == "fall" && f.Unit == m.Id));
            // Birinci itme düşürürse ikinci itme yapılmaz
            B = Wagon(Pt(1, 6), Pt(2, 6), Pt(6, 5));
            ana = BySlot(B, 2);
            m = AddMachine(B, "dron", Pt(6, 0));
            Assert.IsTrue(Baskin.DoAction(B, ana.Id, Baskin.ActRush, 6, 0));
            Assert.IsTrue(m.Dead);
            Assert.AreEqual(0, B.FxList.Count(f => f.K == "push" && f.Unit == m.Id));
            Assert.AreEqual(1, B.FxList.Count(f => f.K == "fall" && f.Unit == m.Id));

            // Doğu ve batı kenarı duvar: 1 hasar, yerinde kalır
            B = Wagon(Pt(1, 6), Pt(6, 5), Pt(1, 1));
            emp = BySlot(B, 1);
            m = AddMachine(B, "dron", Pt(7, 3));
            Assert.IsTrue(Baskin.DoAct(B, emp.Id, 6, 3), "EMP doğu");
            Assert.IsFalse(m.Dead);
            Assert.AreEqual((7, 3, 2), (m.X, m.Y, m.Hp));
            Assert.IsNull(FxOf(B, "fall", m.Id));

            // Katar şartı olmayan emirde kenar yok: kuzeye itme 1 hasar (Ek5-A3c: giriş vagonu yok; sürüm 15'te G şartsızdı)
            var G = Open(Params(NaWing(), 11, 1, false), new List<RoomReport>());
            Assert.AreEqual(RaidChain.AttackRoom(G.Params), G.Room.Index);
            Assert.IsNull(G.Ev);
            Flat(G, Pt(1, 6), Pt(3, 3), Pt(6, 6));
            m = AddMachine(G, "dron", Pt(3, 0));
            Assert.IsTrue(Baskin.DoAct(G, BySlot(G, 1).Id, 3, 1));
            Assert.IsFalse(m.Dead);
            Assert.AreEqual((3, 0, 2), (m.X, m.Y, m.Hp));
            Assert.IsFalse(Baskin.IsOpenEdge(G, 3, 0));
        }

        // ---------- 4. Ekip üyesi kenardan düşer ----------
        [Test]
        public void Katar_Specialist_Overboard_NotBodyNotStanding()
        {
            var reps = new List<RoomReport>();
            var p = P();
            var B = Wagon(p, reps, Pt(4, 1), Pt(3, 3), Pt(3, 0));
            var tek = BySlot(B, 0);
            var emp = BySlot(B, 1);
            var ana = BySlot(B, 2);
            Assert.IsTrue(Baskin.IsOpenEdge(B, 3, 0));
            Assert.IsTrue(Baskin.DoAct(B, emp.Id, 3, 1));
            Assert.IsTrue(ana.Dead && ana.Overboard && !ana.Out && ana.Hp == 0);
            Assert.AreEqual((3, 0), (ana.X, ana.Y), "son kare");
            Assert.IsFalse(Baskin.IsBody(ana));
            Assert.IsFalse(Baskin.LyingBody(ana));
            Assert.IsFalse(Baskin.OnBoard(ana));
            Assert.IsEmpty(Baskin.DragBodies(B, tek), "sürüklenemez");
            Assert.IsTrue(B.Log.Any(l => l.Text == Loc.F("{0} vagondan düştü.", Baskin.UnitTypes["ana"].Name)));
            StringAssert.Contains("K", Baskin.Signature(B).Split('|')[4 + (B.Carrier != 0 ? 1 : 0)]);
            // Kaçış onu beklemez; son nefes almaz. Ek5-A3c (tek oda, Ek5-S7 c): ayaktakiler kapıdan çıkar, baskın biter (sürüm 15'te A geçilir,
            // rapor onu H'ye taşır, H'nin yürüyerek çıkışı onu çıkarmazdı)
            StartEscape(B);
            ToGate(B);
            Assert.AreEqual("won", B.Phase);
            Assert.IsFalse(ana.Breath);
            var r3 = File(p, reps, B);
            var k = r3.Team[2];
            Assert.AreEqual(("k", 0, B.Room.Index, 3, 0, 0), (k.State, k.Hp, k.Fell, k.X, k.Y, k.Body));
            Assert.IsTrue(r3.Last, "tek oda: yürüyerek çıkış");
            Assert.AreEqual(0, r3.Team[2].Body, "yürüyerek çıkış onu çıkarmaz");
            var res = RaidChain.Result(p, reps);
            CollectionAssert.AreEqual(new[] { 2 }, res.Overboard);
            CollectionAssert.DoesNotContain(res.Extracted, 2);
            Assert.IsFalse(RaidChain.IsExtracted(p, r3, r3.Team[2]));
            Assert.AreEqual(1, res.Down);
            Assert.AreEqual(0, res.Hp[2]);
        }

        // ---------- 5. Ayaktaki son uzman ----------
        [Test]
        public void Katar_LastStandingFalls_TeamDown()
        {
            var reps = new List<RoomReport>();
            var p = P();
            var B = Wagon(p, reps, Pt(5, 5), Pt(3, 3), Pt(3, 0));
            Down(B, BySlot(B, 0));
            Assert.IsTrue(Baskin.DoAct(B, BySlot(B, 1).Id, 3, 1));
            Assert.IsTrue(BySlot(B, 2).Overboard);
            Assert.AreEqual("player", B.Phase, "EMP uzmanı ayakta");
            Down(B, BySlot(B, 1));
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual("lost", B.Phase);
            Assert.AreEqual(Loc.T("Ekibin tamamı yere düştü."), B.OutcomeReason);
            var r = File(p, reps, B);
            CollectionAssert.AreEqual(new[] { "d", "d", "k" }, r.Team.Select(m => m.State).ToArray());
            var res = RaidChain.Result(p, reps);
            CollectionAssert.AreEqual(new[] { 2 }, res.Overboard);
            CollectionAssert.IsEmpty(res.Extracted, "yerde yatanlar çıkarılmadı");

            // Kaçışta tesisin girişinden son çıkış: kenardan düşen çıkan sayılmaz (sunucu kanadı, na_3). Ek5-A3c (tek oda): kenardan düşme
            // saldırı odasında, kaçış o odanın doğudaki kapısından (sürüm 15'te elle raporlarla G'nin dönüş tahtası)
            var p3 = P(3);
            var G = Wagon(p3, new List<RoomReport>(), Pt(4, 1), Pt(3, 3), Pt(3, 0));
            Assert.IsTrue(Baskin.DoAct(G, BySlot(G, 1).Id, 3, 1));
            Assert.IsTrue(BySlot(G, 2).Overboard);
            StartEscape(G);
            Assert.IsTrue(Baskin.IsFinalExit(G));
            var team = Standing(G);
            Assert.AreEqual(2, team.Count, "kenardan düşen tahtada değil");
            foreach (var u in team)
            {
                var w = G.Room.West.First(t => Baskin.UnitAt(G, t.X, t.Y) == null);
                Place(u, Pt(w.X - 1, w.Y));
                u.Moved = u.Acted = false;   // EMP itti: tahliye yürüyüşü için yeniden oynayabilir (kurulum)
                Assert.IsTrue(Baskin.DoMove(G, u.Id, w.X, w.Y), "tahliye");
                Assert.IsTrue(Baskin.EnterGate(G, u.Id), "22 Aralık 2026: kapıda Çık");
            }
            Assert.AreEqual("won", G.Phase);
            Assert.AreEqual(Loc.F("YZ düğümü kırıldı. Ekipten {0}/{1} uzman çıktı.", 2, 3), G.OutcomeReason);
        }

        // ---------- 6. Taşıyıcı, gövde ve yerdeki yük ----------
        [Test]
        public void Katar_CarrierFalls_CargoOnEdgeSquare()
        {
            // Uzman taşıyıcı (ikmal kanadı na_1, kaçışta A)
            var B = Wagon(Pt(3, 0), Pt(3, 3), Pt(6, 6));
            StartEscape(B);
            var tek = BySlot(B, 0);
            Assert.AreEqual(tek.Id, B.Carrier);
            Assert.IsTrue(Baskin.DoAct(B, BySlot(B, 1).Id, 3, 1));
            Assert.IsTrue(tek.Overboard);
            Assert.AreEqual((0, 3, 0), (B.Carrier, B.CargoX, B.CargoY), "yük son karede");
            Assert.IsNotNull(FxOf(B, "cargo-drop", tek.Id));
            // Köpek taşıyıcı (K33): yük son karede, köpek düşer
            B = Wagon(Pt(1, 1), Pt(5, 3), Pt(6, 1));
            StartEscape(B);
            var dog = AddDog(B, 0, Pt(5, 7));
            B.Carrier = dog.Id;
            Assert.IsTrue(Baskin.DoAct(B, BySlot(B, 1).Id, 5, 6));
            Assert.IsTrue(dog.Dead);
            Assert.IsNotNull(FxOf(B, "fall", dog.Id));
            Assert.AreEqual((0, 5, 7), (B.Carrier, B.CargoX, B.CargoY));
        }

        [Test]
        public void Katar_BodyAndFloorCargo_NotPushedOff()
        {
            var B = Wagon(Pt(3, 0), Pt(3, 3), Pt(6, 6));
            StartEscape(B);
            var tek = BySlot(B, 0);
            Down(B, tek);
            Assert.AreEqual((3, 0), (B.CargoX, B.CargoY), "taşıyıcı düştü, yük yerde");
            Assert.IsTrue(Baskin.LyingBody(tek));
            Assert.IsTrue(Baskin.DoAct(B, BySlot(B, 1).Id, 3, 1));
            Assert.IsTrue(Baskin.LyingBody(tek), "gövde itilmez");
            Assert.IsFalse(tek.Overboard);
            Assert.AreEqual((3, 0), (tek.X, tek.Y));
            Assert.AreEqual((3, 0), (B.CargoX, B.CargoY), "yerdeki yük itilmez");
            Assert.IsFalse(B.FxList.Any(f => f.K == "fall"));
        }

        // ---------- 7. Cıvata ----------
        [Test]
        public void Katar_BoltedMachine_DoesNotFall()
        {
            var p = P();
            p.Counters = new List<int> { 1, 0, 0, 0, 0, 0 };
            var B = Wagon(p, new List<RoomReport>(), Pt(1, 6), Pt(3, 3), Pt(6, 6));
            var m = AddMachine(B, "havan", Pt(3, 0));
            Assert.IsTrue(Baskin.Bolted(B, m));
            Assert.IsTrue(Baskin.DoAct(B, BySlot(B, 1).Id, 3, 1));
            Assert.IsFalse(m.Dead);
            Assert.AreEqual((3, 0), (m.X, m.Y));
            Assert.IsNotNull(FxOf(B, "bolted", m.Id));
            Assert.IsNull(FxOf(B, "fall", m.Id));
        }

        // ---------- 8. Köpek, tutsak, aygıt ----------
        [Test]
        public void Katar_Dog_Captive_Gadget_Fall()
        {
            var reps = new List<RoomReport>();
            var p = WithGear(P(), 0, FacilityGear.Dog);
            var B = Wagon(p, reps, Pt(1, 1), Pt(3, 3), Pt(6, 6));
            var dog = B.Units.FirstOrDefault(Baskin.IsDog) ?? AddDog(B, 0, Pt(3, 0));
            Place(dog, Pt(3, 0));
            Assert.IsTrue(Baskin.DoAct(B, BySlot(B, 1).Id, 3, 1));
            Assert.IsTrue(dog.Dead);
            Assert.IsNotNull(FxOf(B, "fall", dog.Id));
            // Ek5-A3c (tek oda): ekip kaçışta kapıdan çıkar (sürüm 15'te A geçilirdi)
            StartEscape(B);
            ToGate(B);
            var r = File(p, reps, B);
            Assert.AreEqual("d", r.Units.Single(u => u.Class == Baskin.ClassDog).State, "köpek düştü (baskından sonra dinlenir)");

            // Tutsak ve aygıt yok olur, hurda bırakmaz
            B = Wagon(Pt(1, 1), Pt(5, 3), Pt(6, 6));
            var cap = Captive(AddMachine(B, "bakim", Pt(5, 0)));
            Assert.IsTrue(Baskin.DoAct(B, BySlot(B, 1).Id, 5, 1));
            Assert.IsTrue(cap.Dead);
            Assert.IsNotNull(FxOf(B, "fall", cap.Id));
            var tek = BySlot(B, 0);
            var g = AddGadget(B, "taret", Pt(1, 0), South);
            Assert.IsTrue(Baskin.DoAct(B, tek.Id, 1, 0), "sabotaj aygıtı iter");
            Assert.IsTrue(g.Dead);
            Assert.IsNotNull(FxOf(B, "fall", g.Id));
            Assert.IsNull(Baskin.CellAt(B, 1, 0).O, "aygıt hurda bırakmaz");
        }

        // ---------- 9. Geri alma ve önizleme ----------
        [Test]
        public void Katar_EveryFall_UndoAndPreviewEqualApply()
        {
            // EMP makineyi ve ekip üyesini düşürür
            var B = Wagon(Pt(1, 6), Pt(3, 3), Pt(3, 7));
            AddMachine(B, "dron", Pt(3, 0));
            AssertUndoRestores(B, b => Baskin.DoAct(b, BySlot(b, 1).Id, 3, 1), "EMP makine");
            AssertUndoRestores(B, b => Baskin.DoAct(b, BySlot(b, 1).Id, 3, 6), "EMP ekip");
            ActPreviewedAbility(B, BySlot(B, 1), Pt(3, 1));
            Assert.IsTrue(B.FxList.Any(f => f.K == "fall"));
            // Ekip üyesinin düşmesi de önizlemeyle aynı
            B = Wagon(Pt(1, 6), Pt(3, 3), Pt(3, 0));
            ActPreviewedAbility(B, BySlot(B, 1), Pt(3, 1));
            Assert.IsTrue(BySlot(B, 2).Overboard);
            Assert.IsTrue(Baskin.Undo(B));
            Assert.IsFalse(Fresh(B, BySlot(B, 2)).Overboard, "geri alma ekip üyesini getirir");
            // Sabotaj
            B = Wagon(Pt(4, 6), Pt(1, 1), Pt(6, 1));
            AddMachine(B, "dron", Pt(4, 7));
            AssertUndoRestores(B, b => Baskin.DoAct(b, BySlot(b, 0).Id, 4, 7), "sabotaj");
            ActPreviewedAbility(B, BySlot(B, 0), Pt(4, 7));
            // Koşu darbesinin ikinci itmesi
            B = Wagon(Pt(1, 6), Pt(2, 6), Pt(6, 6));
            AddMachine(B, "dron", Pt(6, 1));
            AssertUndoRestores(B, b => Baskin.DoAction(b, BySlot(b, 2).Id, Baskin.ActRush, 6, 1), "koşu");
            ActPreviewed(B, BySlot(B, 2), Baskin.ActRush, Pt(6, 1));
            Assert.IsTrue(B.FxList.Any(f => f.K == "fall"));
        }

        // ---------- 10. Takip (Ek5-A3c: tek odada yok) ----------
        /// <summary>Kapının (batı girişi; Katar'da doğu sütunu) içinde, kapıdan 1 ve 2 adımda iki makine (sürüm 15'te takip menzili).</summary>
        static (Baskin.Unit Near, Baskin.Unit Two) NearDoor(Baskin.BState B)
        {
            var w = B.Room.West.OrderBy(t => t.Y).First();
            int dx = w.X == Baskin.N - 1 ? -1 : w.X == 0 ? 1 : 0, dy = w.Y == Baskin.N - 1 ? -1 : w.Y == 0 ? 1 : 0;
            var near = AddMachine(B, "dron", Pt(w.X + dx, w.Y + dy));
            var two = AddMachine(B, "bakim", Pt(w.X + 2 * dx, w.Y + 2 * dy), 2);
            return (near, two);
        }

        /// <summary>Ek5-A3c (tek oda, Ek5-S5, Ek5-S7 c): saldırı odasının kaçışı tesisin girişidir; ayaktakiler kapıdan çıkar, kapının
        /// yanındaki makineler odada kalır, sonraki vagon yok. Eski adı <c>Katar_Follow_EntersNextRoom_NearEastGate_NotClean</c> (sürüm 15: H'nin batı geçidinin yanında 1
        /// ve 2 adımdaki makineler A'ya, A'dan G'ye takip eder, doğu geçidinin yanına yerleşirdi).</summary>
        [Test]
        public void Katar_NoFollow_FinalExit_NearDoor()
        {
            var reps = new List<RoomReport>();
            var p = P();
            var H = EscapeWagon(p, reps, Pt(5, 5), Pt(6, 5), Pt(6, 6));
            NearDoor(H);
            Assert.IsTrue(Baskin.IsFinalExit(H), "kaçış tesisin girişi");
            ToGate(H);
            Assert.AreEqual("won", H.Phase);
            var r = File(p, reps, H);
            Assert.AreEqual(2, r.Machines.Count, "makineler odada kalır");
            Assert.IsTrue(r.Last, "tek oda");
            Assert.IsNull(RaidChain.Next(p, reps), "sonraki vagon yok");
        }

        /// <summary>Ek5-A3c (tek oda): kaçıştan önce kapı karesi yok (kapının yanında makine varken de); geri çekilmenin raporu son
        /// rapordur. Eski adı <c>Katar_Follow_MachineCap_AndNotOnTheWayIn</c> (sürüm 15: dönüşte takipçi donmuş odanın
        /// makine sınırına (7) takılırdı, gidişte A'da takip yoktu).</summary>
        [Test]
        public void Katar_NoFollow_OnTheWayIn()
        {
            var reps = new List<RoomReport>();
            var p = P();
            var B = Wagon(p, reps, Pt(5, 5), Pt(6, 5), Pt(6, 6));
            NearDoor(B);
            Assert.IsFalse(B.Escape);
            CollectionAssert.IsEmpty(Baskin.GateTiles(B), "kaçıştan önce kapı yok");
            Assert.IsTrue(Baskin.Retreat(B));
            var r = File(p, reps, B);
            Assert.IsTrue(r.Last && r.Retreat);
        }

        // ---------- 11. Kendiliğinden bitiş (Ek5-Y5a: AYIR'ın tahta testi yoluyla birlikte kalktı) ----------
        /// <summary>Ek5-A3c (tek oda, Ek5-S7 c): kendiliğinden geçiş yok. Tahtadaki son uzman makine evresinde düşer, öbürleri kapıdan çıkmış:
        /// baskın biter ("won"), gövde son nefesle çıkarılır (Body 2). Eski adı <c>Katar_AutoPass_FollowWorks</c> (sürüm 15: öbürleri
        /// H'nin kapısında beklerken oda kendiliğinden geçilir, AYIR seçilemez, kapının yanındaki makine A'ya takip ederdi).</summary>
        [Test]
        public void Katar_AutoEnd_FinalExit_NoFollow()
        {
            var reps = new List<RoomReport>();
            var p = P();
            var H = EscapeWagon(p, reps, Pt(5, 5), Pt(6, 5), Pt(6, 6));
            var w = H.Room.West.OrderBy(t => t.Y).First();
            ToGate(H, BySlot(H, 0));
            ToGate(H, BySlot(H, 1));
            var ana = BySlot(H, 2);
            Place(ana, Pt(w.X - 2, w.Y));
            ana.Hp = 1; ana.Armor = 0; ana.Ice = 0;
            var m = AddMachine(H, "bakim", Pt(w.X - 1, w.Y));
            m.Intent = new Baskin.Intent { Kind = "melee", Dir = 3 };
            H.StillTurns = 99;
            Assert.IsTrue(Baskin.EndTurn(H));
            Assert.IsTrue(ana.Dead);
            Assert.AreEqual("won", H.Phase, "kendiliğinden geçiş yok: baskın biter");
            Assert.IsTrue(ana.Breath, "son nefes");
            var r = File(p, reps, H);
            Assert.AreEqual(2, r.Team[2].Body, "son nefesle çıkarıldı");
            Assert.IsTrue(r.Last);
            Assert.IsNull(RaidChain.Next(p, reps));
        }

        // ---------- 12. Dizgiler ----------
        [Test]
        public void RoomReport_And_RaidResult_RoundTrip()
        {
            var r = Rep(2, true);
            string plain = r.Encode();
            Assert.AreEqual(15, plain.Split('|').Length, "eski dizgi değişmez");
            r.Team[2] = new RoomMember { State = "k", Hp = 0, Fell = 2, X = 3, Y = 0 };
            r.Machines.Add(new RoomMachine { Type = "dron", X = 1, Y = 2, Hp = 2 });
            r.Machines.Add(new RoomMachine { Type = "bakim", X = 2, Y = 2, Hp = 1 });
            r.Machines.Add(new RoomMachine { Type = "dron", X = 6, Y = 2, Hp = 2 });
            string k = r.Encode();
            Assert.AreEqual(15, k.Split('|').Length, "kişi durumu yeni alan istemez");
            var d = RoomReport.Decode(k);
            Assert.AreEqual(("k", 0, 2, 3, 0), (d.Team[2].State, d.Team[2].Hp, d.Team[2].Fell, d.Team[2].X, d.Team[2].Y));
            // Ek5-Y5a: sürüm 25'in son iki alanı (takip dizinleri ve AYIR) artık yazılmaz. Tek odalı kayıtlarda hep boştu ve kırpılırdı;
            // elle yazılmış dolu alan okunurken yok sayılır, çökmez, yeniden yazınca kalkar
            foreach (var tail in new[] { "|-1||0||0|0|0:0:0:0:0:0|0,2", "|-1||0||0|0|0:0:0:0:0:0||1" })
            {
                d = RoomReport.Decode(k + tail);
                Assert.AreEqual(3, d.Machines.Count, tail);
                Assert.AreEqual(k, d.Encode(), "fazladan alan düşer: " + tail);
            }
            r.Tally = new List<int> { 0, 0, 1, 0, 0, 0 };
            string f = r.Encode();
            Assert.AreEqual(22, f.Split('|').Length, "son alan sayaçlar");
            Assert.AreEqual(f, RoomReport.Decode(f + "|0,2|1").Encode());

            var res = new RaidResult { Success = true, Turns = 9, Hp = new List<int> { 3, 3, 0 }, Armor = new List<int> { 0, 0, 0 }, CiviliansLeft = 2, Down = 1 };
            string legacy = res.Encode();
            Assert.AreEqual("1|0|0|1|9|3,3,0|0,0,0|2", legacy, "boş Overboard: eski dizgi");
            res.Overboard.Add(2);
            string over = res.Encode();
            Assert.AreEqual("1|0|0|1|9|3,3,0|0,0,0|2|||2", over);
            var back = RaidResult.Decode(over);
            CollectionAssert.AreEqual(new[] { 2 }, back.Overboard);
            CollectionAssert.IsEmpty(back.Left);
            CollectionAssert.IsEmpty(back.Extracted);
            Assert.AreEqual(over, back.Encode());
            CollectionAssert.IsEmpty(RaidResult.Decode(legacy).Overboard);
            res.Extracted.Add(0);
            Assert.AreEqual("1|0|0|1|9|3,3,0|0,0,0|2||0|2", res.Encode());
        }

        // ---------- 13. Savunma ----------
        [Test]
        public void Katar_Defense_EdgeClosed_NoFollow()
        {
            var p = P();
            p.Mode = "defense";
            // Ek5-A3c: kanadın tek odası (sürüm 15'te ara vagon, NaWing()[1])
            var room = NaWing()[0];
            var B = Baskin.CreateRoom(p, room, RaidChain.Setup(B0, room, p));
            Assert.IsTrue(B.Defense);
            Assert.IsNull(B.Ev, "savunma olay durumu kurmaz");
            Flat(B, Pt(1, 6), Pt(3, 3), Pt(6, 6));
            Assert.IsFalse(Baskin.IsOpenEdge(B, 3, 0));
            var m = AddMachine(B, "dron", Pt(3, 0));
            Assert.IsTrue(Baskin.DoAct(B, BySlot(B, 1).Id, 3, 1));
            Assert.IsFalse(m.Dead);
            Assert.AreEqual((3, 0, 2), (m.X, m.Y, m.Hp), "kuzeye itme 1 hasar");
        }
    }
}
