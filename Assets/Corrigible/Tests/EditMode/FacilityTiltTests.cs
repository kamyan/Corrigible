using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;
using static Corrigible.Tests.FacilityKit;

namespace Corrigible.Tests
{
    /// <summary>
    /// Tesis aşama 12, Yalpa (oc, "yalpa"; Docs/TESIS-BASKINLARI-TASARIMI.md §10.2): kimlik, takvim (2., 4., 6. tur sonu; batı, doğu,
    /// batı; bütçe içinde), kayanlar ve sabitler, çarpma hasarı ve tavanı, cıvata, kapı ve menfez, pusu ve tutuş, RNG, işaretler,
    /// efektler ve makine aklı. Tahta düzeyi (plan 79, oc_1 kanadı); düz zemin, makinesiz kurulum. Ek 5 (sürüm 16): kanadın tek odası
    /// saldırı odasıdır (Yalpa'lı hedef odası, kuzeye dönük: Turn 3, kapı (3,0)(4,0) = D8/E8; yatış yine batı ve doğuya).
    /// </summary>
    public class FacilityTiltTests
    {
        static readonly Balance B0 = Bal();
        static IReadOnlyList<FacilityRoom> OcWing => Wing("oc_1");
        static RaidParams P(int seed = 13) => Params(OcWing, seed);
        static Baskin.Pt Pt(int x, int y) => new Baskin.Pt(x, y);

        /// <summary>Saldırı odası (Yalpa, Turn 3) ilk ziyaret tahtası: düz zemin, makinesiz, makineler yürümez, verilen tur.
        /// Ek 5: önceki sürümde ara oda (A) tahtasıydı; tahta kuralları oda tipine bağlı değil.</summary>
        static Baskin.BState Mid(RaidParams p, int turn, params Baskin.Pt[] spots)
        {
            var B = Open(p, new List<RoomReport>());
            Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index);
            Assert.AreEqual(3, B.Room.Turn, "saldırı odası kuzeye dönük");
            Assert.AreEqual("yalpa", B.Ev?.Id, "saldırı odası Yalpa'lı");
            Flat(B, spots);
            B.StillTurns = 99;
            B.Turn = turn;
            return B;
        }

        static Baskin.BState Mid(int turn, params Baskin.Pt[] spots) => Mid(P(), turn, spots);

        static void Obj(Baskin.BState B, Baskin.Pt at, string k, int hp = 1) => Baskin.CellAt(B, at.X, at.Y).O = new Baskin.Obj { K = k, Hp = hp, Max = hp };

        /// <summary>Yalnız olay adımı (makine evresi yok): efektler temizlenir.</summary>
        static void Step(Baskin.BState B)
        {
            B.FxList.Clear();
            Baskin.TestEventStep(B);
        }

        static List<Baskin.Fx> Slides(Baskin.BState B) => B.FxList.Where(f => f.K == "slide").ToList();

        // ---------- 1. Kimlik ----------
        [Test]
        public void Yalpa_Identity()
        {
            // Ek 5 (sürüm 16): bölgenin üç odası kanat başına saldırı odası; Yalpa dahil kapı kuzeyde (Turn 3, D8/E8)
            Assert.AreEqual(3, Plan79.Region("oc").Count);
            foreach (var r in Plan79.Region("oc"))
            {
                Assert.AreEqual((RoomType.Target, "yalpa", 3), (r.Type, r.Event, r.Turn), r.Id);
                CollectionAssert.AreEqual(new[] { (3, 0), (4, 0) }, r.West.Select(w => (w.X, w.Y)).ToArray(), r.Id + ": kapı D8/E8");
            }
            FacilityMaps.ClearCache();
            foreach (var r in FacilityMaps.For(79, new FacilityRules(true, false, true, true)).Region("oc"))
                Assert.AreEqual("yag", r.Event, "alt bayrak kapalı " + r.Id);
            FacilityMaps.ClearCache();
            Assert.AreEqual("yalpa", FacilityMaps.EventFor(GameData.Region("oc"), new FacilityRules(false, true, true, true)));
            Assert.AreEqual("yag", FacilityMaps.EventFor(GameData.Region("oc"), new FacilityRules(true, false, true, true)));
            Assert.IsEmpty(Baskin.OpenEdgeRows(Plan79.Room("oc_1.3")), "Yalpa'da açık kenar yok");
        }

        // ---------- 2. Takvim ----------
        [Test]
        public void Yalpa_Tilt_Schedule_WestEastWest()
        {
            var B = Mid(1, Pt(3, 3), Pt(3, 5), Pt(4, 1));
            CollectionAssert.AreEqual(new[] { (2, -1), (4, 1), (6, -1), (8, 1), (10, -1) },
                Enumerable.Range(1, 11).Where(t => Baskin.TiltAt(B, t)).Select(t => (t, Baskin.TiltDir(t))), "her çift tur (kayıt 27: tur sınırı yok)");
            // Gerçek tur sonları: 2. turda batı, 4. turda doğu
            var tilts = new List<(int Turn, int Dir)>();
            for (int t = 1; t <= 4; t++)
            {
                Assert.AreEqual(t, B.Turn);
                Assert.IsTrue(Baskin.EndTurn(B));
                foreach (var f in B.FxList.Where(f => f.K == "ev" && f.Obj == "yalpa")) tilts.Add((t, f.Dx));
            }
            CollectionAssert.AreEqual(new[] { (2, -1), (4, 1) }, tilts);
            Assert.IsTrue(B.Log.Any(l => l.Text == Loc.T("Platform batıya yattı.")));
            Assert.IsTrue(B.Log.Any(l => l.Text == Loc.T("Platform doğuya yattı.")));
            // Ek 5: dönüş odası yok (kanadın tek odası); önceki sürümün 6 turluk dönüş tahtası sınaması kalktı
            var p = P();
            var H = Open(p, new List<RoomReport>());
            var hv = Baskin.Hazards(H);
            Assert.AreEqual(("←", "→", "←"), (hv.Turns[2], hv.Turns[4], hv.Turns[6]));
            Assert.IsNull(hv.Turns[3]);
        }

        // ---------- 3. Kayanlar ve sabitler ----------
        [Test]
        public void Yalpa_Tilt_SlidesUnitsBodiesCargoScrapGadgetsDog_ObjectsStay()
        {
            var B = Mid(2, Pt(3, 3), Pt(2, 5), Pt(6, 1));
            var tek = BySlot(B, 0);
            var emp = BySlot(B, 1);
            var ana = BySlot(B, 2);
            Down(B, ana);
            Obj(B, Pt(1, 5), "civ");
            var dron = AddMachine(B, "dron", Pt(5, 6));
            B.CargoX = 6; B.CargoY = 2;
            var g = AddGadget(B, "taret", Pt(6, 4), Baskin.Dirs[0]);
            var dog = AddDog(B, 0, Pt(6, 5));
            Obj(B, Pt(4, 7), "hurda");
            Obj(B, Pt(6, 7), "tel", 3);
            Obj(B, Pt(1, 0), "yayici");
            Step(B);
            Assert.AreEqual((2, 3), (tek.X, tek.Y));
            Assert.AreEqual((2, 5, 2), (emp.X, emp.Y, emp.Hp), "sivile çarptı: 1 hasar, yerinde");
            Assert.AreEqual((5, 1), (ana.X, ana.Y), "gövde kayar");
            Assert.AreEqual((4, 6), (dron.X, dron.Y));
            Assert.AreEqual((5, 2), (B.CargoX, B.CargoY), "yerdeki yük kayar");
            Assert.AreEqual((5, 4), (g.X, g.Y), "aygıt kayar");
            Assert.AreEqual((5, 5), (dog.X, dog.Y), "köpek kayar");
            Assert.AreEqual("hurda", Baskin.CellAt(B, 3, 7).O?.K, "hurda kayar");
            Assert.IsNull(Baskin.CellAt(B, 4, 7).O);
            Assert.AreEqual(("civ", 1), (Baskin.CellAt(B, 1, 5).O.K, Baskin.CellAt(B, 1, 5).O.Hp), "sivil sabit ve hasarsız");
            Assert.AreEqual("tel", Baskin.CellAt(B, 6, 7).O?.K, "örülmüş engel sabit");
            Assert.AreEqual("yayici", Baskin.CellAt(B, 1, 0).O?.K, "yayıcı sabit");
            // Sırttaki gövde taşıyanla kayar; taşıyanın boşalttığı kareye arkadaki hurda kayabilir
            B = Mid(2, Pt(3, 3), Pt(3, 3), Pt(6, 1));
            tek = BySlot(B, 0);
            var body = BySlot(B, 1);
            Down(B, body);
            Assert.IsTrue(Baskin.DoAction(B, tek.Id, Baskin.ActCarry, body.X, body.Y, body.Id));
            Obj(B, Pt(4, 3), "hurda");
            Step(B);
            Assert.AreEqual((2, 3), (tek.X, tek.Y));
            Assert.AreEqual((2, 3), (body.X, body.Y));
            Assert.AreEqual("hurda", Baskin.CellAt(B, 3, 3).O?.K, "hurda taşıyanın karesine kayar");
        }

        [Test]
        public void Yalpa_Scrap_StaysIfItWouldCutTheTeamOff()
        {
            // Ek 5: kapı kuzeyde (3,0)(4,0). Doğu kenarındaki ekip kapıya yalnız x = 4 koridorundan bağlı (doğuda (5,6) ağzı; x = 3 duvarı
            // kapı satırının altında); hurda koridorun doğusundaki cepte (5,3): batı yatışında koridora kayarsa ekibi kapıdan koparır
            var B = Mid(2, Pt(6, 5), Pt(6, 6), Pt(6, 7));
            for (int y = 0; y < Baskin.N; y++)
            {
                if (y != 0) Baskin.CellAt(B, 3, y).T = "wall";
                if (y != 3 && y != 6) Baskin.CellAt(B, 5, y).T = "wall";
            }
            Obj(B, Pt(5, 3), "hurda");
            Step(B);
            Assert.AreEqual("hurda", Baskin.CellAt(B, 5, 3).O?.K, "koridoru kesecek hurda yerinde kalır");
            Assert.IsNull(Baskin.CellAt(B, 4, 3).O);
            Assert.IsFalse(Slides(B).Any(f => f.Obj == "hurda"));
        }

        // ---------- 4. Çarpma ve tavan ----------
        [Test]
        public void Yalpa_Tilt_CrashDamage_CappedOnePerStep()
        {
            var B = Mid(2, Pt(0, 3), Pt(0, 5), Pt(1, 5));
            var tek = BySlot(B, 0);
            var emp = BySlot(B, 1);
            var ana = BySlot(B, 2);
            var d1 = AddMachine(B, "dron", Pt(4, 2));
            Baskin.CellAt(B, 3, 2).T = "cable";
            var d2 = AddMachine(B, "dron", Pt(5, 6));
            Obj(B, Pt(4, 6), "civ");
            int team0 = B.EvDamageTeam;
            Step(B);
            Assert.AreEqual((0, 3, 2), (tek.X, tek.Y, tek.Hp), "tahta kenarı (batı duvar): 1 hasar");
            Assert.AreEqual((0, 5, 2), (emp.X, emp.Y, emp.Hp), "öndeki çarptı; arkadaki ona çarpınca ikinci hasarı almaz (tavan)");
            Assert.AreEqual((1, 5, 1), (ana.X, ana.Y, ana.Hp), "arkadaki öndekine çarptı: 1 hasar");
            Assert.AreEqual((3, 2, 2), (d1.X, d1.Y, d1.Hp), "kabloya kayan yanar");
            Assert.AreEqual((5, 6, 2), (d2.X, d2.Y, d2.Hp), "nesneye çarpan 1 hasar");
            Assert.AreEqual(1, Baskin.CellAt(B, 4, 6).O.Hp, "nesne hasar almaz");
            Assert.AreEqual(team0 + 3, B.EvDamageTeam, "olay hasarı");
            CollectionAssert.AreEqual(new[] { 0, 0, 0, 1, 0 }, Slides(B).Select(f => f.N).ToArray(), "yokuş aşağı sıra: tek, emp, ana, d1, d2");
            Assert.IsEmpty(B.Ev.Hurt, "tavan adımın sonunda sıfırlanır");
        }

        /// <summary>23 Aralık 2026 (geliştiricinin kararı): Yalpa'nın yatışında düz duvara kayan robot da duvarı çatlatır; ekip üyesi çatlatmaz.</summary>
        [Test]
        public void Yalpa_Tilt_RobotIntoWall_CracksIt_TeamDoesNot()
        {
            var B = Mid(2, Pt(3, 3), Pt(2, 6), Pt(4, 1));
            var robotWall = Baskin.CellAt(B, 1, 4);
            robotWall.T = "wall";
            var teamWall = Baskin.CellAt(B, 1, 6);
            teamWall.T = "wall";
            var d = AddMachine(B, "dron", Pt(2, 4));
            var emp = BySlot(B, 1);
            Step(B);
            Assert.AreEqual((2, 4), (d.X, d.Y), "çarptı, yerinde");
            Assert.AreEqual(1, robotWall.WallHits, "yatış da sayılır");
            Assert.IsTrue(B.FxList.Any(f => f.K == "wall-crack" && f.X == 1 && f.Y == 4 && f.Unit == d.Id));
            Assert.AreEqual((2, 6), (emp.X, emp.Y));
            Assert.AreEqual(0, teamWall.WallHits, "ekip üyesi çatlatmaz");
        }

        // ---------- 5. Cıvata ve önlem defteri ----------
        [Test]
        public void Yalpa_BoltedMachine_DoesNotSlide_NoBoltFx()
        {
            var p = P();
            p.Counters = new List<int> { 1, 0, 0, 0, 0, 0 };
            var B = Mid(p, 2, Pt(3, 3), Pt(3, 5), Pt(4, 1));
            var z = AddMachine(B, "zdron", Pt(5, 4));
            var d = AddMachine(B, "dron", Pt(5, 6));
            Assert.IsTrue(Baskin.Bolted(B, z));
            Step(B);
            Assert.AreEqual((5, 4, 3), (z.X, z.Y, z.Hp));
            Assert.IsFalse(B.FxList.Any(f => f.K == "bolted"), "sessiz tutar");
            Assert.IsFalse(B.Log.Any(l => l.Text.Contains(Loc.F("{0} cıvatalı: yerinden oynamadı.", Baskin.UnitTypes["zdron"].Name))));
            Assert.IsFalse(Slides(B).Any(f => f.Unit == z.Id), "cıvatalının hattı yok");
            Assert.AreEqual((4, 6), (d.X, d.Y));
        }

        [Test]
        public void Yalpa_Tilt_NotCountedAsPush()
        {
            var p = P();
            p.Counters = new List<int> { 0, 0, 0, 0, 0, 0 };
            var B = Mid(p, 2, Pt(3, 3), Pt(3, 5), Pt(4, 1));
            Assert.IsTrue(B.Moves.Tally);
            AddMachine(B, "dron", Pt(5, 6));
            AddMachine(B, "dron", Pt(0, 6));
            Step(B);
            Assert.GreaterOrEqual(Slides(B).Count, 4);
            CollectionAssert.AreEqual(new int[6], B.TallyArray(), "kayma itme sayılmaz");
        }

        // ---------- 6. Kapı ve menfez ----------
        [Test]
        public void Yalpa_BodiesAndCargo_NotOntoGateOrVent_GateUnitsStay()
        {
            // Ek 5: kapı kuzey kenarında (3,0)(4,0), iki karesi yatış yönünde yan yana. Batı yatışı (2. tur): kapıdan çıkan uzman, menfezin
            // yanındaki yük, öbür kapı karesine kayan uzman. Ek5-A3a (Ek5-S7 (c)): kaçışta kapı tesisin girişidir; kapıya giren hemen çıkar
            // (sürüm 15'te kapıda beklerdi), kayan uzman kapı karesinde tahtada kalır
            var B = Mid(2, Pt(5, 5), Pt(5, 6), Pt(6, 6));
            StartEscape(B);
            var w = B.Room.West.OrderBy(t => t.X).ToList();
            CollectionAssert.AreEqual(new[] { (3, 0), (4, 0) }, w.Select(t => (t.X, t.Y)).ToArray());
            var tek = BySlot(B, 0);
            var emp = BySlot(B, 1);
            ToGate(B, tek);
            var gate = (tek.X, tek.Y);
            Assert.AreEqual((w[0].X, w[0].Y), gate);
            Baskin.CellAt(B, 2, 1).Vent = 1;
            B.Carrier = 0;
            B.CargoX = 3; B.CargoY = 1;
            Place(emp, Pt(w[1].X + 1, 0));
            Step(B);
            Assert.AreEqual((3, 1), (B.CargoX, B.CargoY), "yük menfeze kaymaz");
            Assert.AreEqual(gate, (tek.X, tek.Y), "çıkan uzman kaymaz");
            Assert.IsTrue(tek.Out, "kapıya giren çıktı");
            Assert.AreEqual((w[1].X, w[1].Y), (emp.X, emp.Y), "geçit karesine kayar");
            Assert.IsFalse(emp.Out, "kayan uzman çıkmaz");
            Assert.IsTrue(Baskin.OnBoard(emp));
            // Doğu yatışı (4. tur): kapı karesinin batısında yatan gövde kapı karesine kaymaz
            var C = Mid(4, Pt(5, 5), Pt(5, 6), Pt(6, 6));
            StartEscape(C);
            var ana = BySlot(C, 2);
            Place(ana, Pt(w[0].X - 1, 0));
            Down(C, ana);
            Step(C);
            Assert.AreEqual((w[0].X - 1, 0), (ana.X, ana.Y), "gövde kapı karesine kaymaz");
            Assert.IsTrue(C.FxList.Any(f => f.K == "ev" && f.Obj == "yalpa" && f.Dx == 1), "doğu yatışı");
        }

        // ---------- 7. Pusu ve tutuş ----------
        [Test]
        public void Yalpa_Ambush_FiresFromSetSquare()
        {
            var B = Mid(2, Pt(5, 1), Pt(6, 1), Pt(3, 3));
            var ana = BySlot(B, 2);
            ana.AmbushDir = 2; ana.AmbushX = 3; ana.AmbushY = 3;
            var d = AddMachine(B, "dron", Pt(3, 5));
            Obj(B, Pt(2, 5), "civ");
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual((2, 3), (ana.X, ana.Y), "pusucu kaydı");
            Assert.AreEqual((3, 5), (d.X, d.Y), "makine sivile çarptı, yerinde");
            Assert.IsTrue(B.FxList.Any(f => f.K == "ambush-hit" && f.Unit == d.Id), "hat kurulduğu kareden ateşlenir");
            Assert.AreEqual(1, d.Hp, "çarpma 1 + pusu 1");
        }

        [Test]
        public void Yalpa_Hold_SameAsPushed()
        {
            foreach (int turn in new[] { 1, 2 })
            {
                var B = Mid(turn, Pt(3, 3), Pt(3, 5), Pt(4, 1));
                var tek = BySlot(B, 0);
                B.HoldId = tek.Id; B.HoldX = 2; B.HoldY = 3;
                Assert.IsTrue(Baskin.EndTurn(B));
                Assert.AreEqual((0, -1, -1), (B.HoldId, B.HoldX, B.HoldY), "tutuş tur sonunda boşa gider (yatıştan önce) " + turn);
            }
        }

        // ---------- 8. RNG ----------
        [Test]
        public void Yalpa_DrawsNoRandomness()
        {
            var B = Mid(2, Pt(3, 3), Pt(3, 5), Pt(4, 1));
            AddMachine(B, "dron", Pt(5, 6));
            Obj(B, Pt(4, 7), "hurda");
            int rs = B.Rs;
            Baskin.Hazards(B);
            Baskin.Slides(B);
            Assert.AreEqual(rs, B.Rs);
            Step(B);
            Assert.AreEqual(rs, B.Rs, "yatış çekim yapmaz");
        }

        // ---------- 9. İşaretler ----------
        [Test]
        public void Yalpa_Hazards()
        {
            // Önceki tur: soluk oklar batı kenarında, "YALPA 2"
            var B = Mid(1, Pt(3, 3), Pt(1, 5), Pt(4, 1));
            Obj(B, Pt(0, 5), "civ");
            var hv = Baskin.Hazards(B);
            Assert.AreEqual(1 + Baskin.TurnsAhead + 1, hv.Turns.Length);
            Assert.AreEqual(("←", "→"), (hv.Turns[2], hv.Turns[4]));
            Assert.IsNull(hv.Turns[1] ?? hv.Turns[3] ?? hv.Turns[5]);
            Assert.IsNull(hv.Next);
            Assert.AreEqual(8, hv.Edges.Count(e => e.Kind == "tilt_next" && e.X == 0 && e.X2 == -1));
            Assert.AreEqual(Loc.F("YALPA {0}", 2), hv.Marks.Single(m => m.Kind == "tilt_next").Label);
            Assert.IsEmpty(hv.Lines);
            // Yatış turu: kayma hatları = Slides = uygulamanın sonucu; koyu oklar, "YALPA 1"; uyarılar
            B.Turn = 2;
            var tek = BySlot(B, 0);
            var emp = BySlot(B, 1);
            hv = Baskin.Hazards(B);
            Assert.AreEqual("←", hv.Next);
            Assert.AreEqual(8, hv.Edges.Count(e => e.Kind == "tilt" && e.X == 0));
            Assert.AreEqual(Loc.F("YALPA {0}", 1), hv.Marks.Single(m => m.Kind == "tilt").Label);
            string Line(Baskin.HazardLine l) => $"{l.Kind}{l.X}{l.Y}>{l.X2}{l.Y2}:{l.Hit}";
            var predicted = hv.Lines.Select(Line).ToList();
            CollectionAssert.AreEqual(Baskin.Slides(B).Select(Line), predicted);
            Assert.Contains("slide33>23:False", predicted);
            Assert.Contains("slide15>05:True", predicted, "sivile çarpan: ucu kırmızı");
            string tag = Loc.T(Baskin.RegionEvents["yalpa"].Tag);
            Assert.AreEqual(Loc.F("{0}: yer değiştirir", tag), hv.Warnings.Single(x => x.Unit == tek.Id).Text);
            Assert.AreEqual(Loc.F("{0}: {1} hasar", tag, 1), hv.Warnings.Single(x => x.Unit == emp.Id).Text);
            Assert.IsTrue(Baskin.EndTurn(B));
            var actual = B.FxList.Where(f => f.K == "slide").Select(f => $"slide{f.X}{f.Y}>{f.X + f.Dx}{f.Y + f.Dy}:{f.N == 0}").ToList();
            CollectionAssert.AreEqual(predicted, actual, "önizleme = uygulama");
            // 3. tur: sonraki yatış doğuya (4. tur), doğu kenarında soluk oklar
            hv = Baskin.Hazards(B);
            Assert.AreEqual(3, B.Turn);
            Assert.AreEqual(8, hv.Edges.Count(e => e.Kind == "tilt_next" && e.X == Baskin.N - 1 && e.X2 == Baskin.N));
        }

        // ---------- 9b. Hatlar öngörüden (Ek5-Y3, Ek5-S177 b) ----------
        static string Slide(Baskin.HazardLine l) => $"#{l.Unit} {l.X}{l.Y}>{l.X2}{l.Y2}:{l.Hit}";
        static string Slide(Baskin.Fx f) => $"#{f.Unit} {f.X}{f.Y}>{f.X + f.Dx}{f.Y + f.Dy}:{f.N == 0}";

        static Baskin.Unit Foe(Baskin.BState B, string type, Baskin.Pt at, string kind, int dir, int order)
        {
            var e = AddMachine(B, type, at);
            e.Order = order;
            e.Intent = new Baskin.Intent { Kind = kind, Dir = dir };
            return e;
        }

        /// <summary>A11'in durumu: çapa robotu (5,2) hattındaki uzmanı (2,2) önce (4,2)'ye çeker, doğu yatışında uzman ona çarpar. Hat
        /// çekildiği kareden, birimin kimliğiyle; eski kareden hat yok; uyarı çarpanda ve çapada; gerçek tur aynısını yapar.</summary>
        [Test]
        public void Yalpa_Slides_PulledUnit_FromItsNewSquare()
        {
            var B = Mid(4, Pt(2, 2), Pt(0, 6), Pt(0, 7));
            var tek = BySlot(B, 0);
            var anchor = Foe(B, "capa", Pt(5, 2), "pull", 3, 1);
            var hv = Baskin.Hazards(B);
            var l = hv.Lines.Single(x => x.Unit == tek.Id);
            Assert.AreEqual(("slide", 4, 2, 5, 2, true), (l.Kind, l.X, l.Y, l.X2, l.Y2, l.Hit), "çekildiği kareden çapaya");
            Assert.IsFalse(hv.Lines.Any(x => x.X == 2 && x.Y == 2), "şimdiki kareden hat yok");
            Assert.IsFalse(hv.Lines.Any(x => x.Unit == anchor.Id), "çapa kaymaz");
            CollectionAssert.AreEquivalent(new[] { tek.Id, anchor.Id }, hv.Warnings.Where(w => w.Damage == 1).Select(w => w.Unit), "−1 çarpanda ve çapada");
            Assert.AreEqual((2, 2), (tek.X, tek.Y), "durum değişmedi");
            var predicted = hv.Lines.Select(Slide).ToList();
            CollectionAssert.AreEqual(predicted, Baskin.Slides(B).Select(Slide), "Hazards = Slides");
            Assert.IsTrue(Baskin.EndTurn(B));
            CollectionAssert.AreEqual(predicted, Slides(B).Select(Slide), "önizleme = uygulama");
            Assert.AreEqual((4, 2), (tek.X, tek.Y));
        }

        /// <summary>Çekiş ve itiş niyeti olan tahtalar (çapa, tampon, bakım robotu, dron; rastgele duvar, kablo, hurda, yük ve gövde; batı ve
        /// doğu yatışı): hatlar gerçek turun kaymalarıyla aynı, sırası ve kimlikleriyle; hesap RNG çekmez ve durumu değiştirmez.</summary>
        [Test]
        public void Yalpa_Slides_EqualEndTurn_WithPullAndPushIntents()
        {
            int displaced = 0, crashed = 0, lines = 0, scraps = 0, loads = 0, bodies = 0;
            for (int seed = 1; seed <= 24; seed++)
            {
                int k = 0;
                int Next(int n) => (int)(Rng.Mix((uint)seed, (uint)(++k)) % (uint)n);
                var taken = new HashSet<(int, int)>();
                Baskin.Pt Free(Func<int, int, bool> ok = null)
                {
                    for (int guard = 0; guard < 500; guard++)
                    {
                        int x = Next(Baskin.N), y = 1 + Next(Baskin.N - 1);
                        if (!taken.Contains((x, y)) && (ok == null || ok(x, y))) { taken.Add((x, y)); return Pt(x, y); }
                    }
                    throw new InvalidOperationException("boş kare yok " + seed);
                }
                // Uzmanlar; çapa birincinin, tampon ikincinin hattında (yatay: ikisi de yatışın ekseninde oynatır)
                var a = Free((x, y) => x >= 1 && x <= 6); var b = Free((x, y) => y != a.Y); var c = Free((x, y) => y != a.Y && y != b.Y);
                var B = Mid(P(seed), seed % 2 == 0 ? 2 : 4, a, b, c);
                int pull = a.X >= 4 ? -1 : 1, ram = b.X >= 4 ? -1 : 1;
                taken.Add((a.X + 3 * pull, a.Y)); taken.Add((b.X + 2 * ram, b.Y));
                Foe(B, "capa", Pt(a.X + 3 * pull, a.Y), "pull", pull < 0 ? 1 : 3, 1);
                Foe(B, "tampon", Pt(b.X + 2 * ram, b.Y), "ram", ram < 0 ? 1 : 3, 2);
                Foe(B, "bakim", Free(), "melee", Next(4), 3);
                Foe(B, "dron", Free(), "shoot", Next(4), 4);
                for (int i = 0; i < 5; i++) { var w = Free((x, y) => y != a.Y); Baskin.CellAt(B, w.X, w.Y).T = i < 4 ? "wall" : "cable"; }
                Obj(B, Free((x, y) => y != a.Y), "hurda");
                var load = Free((x, y) => y != a.Y); B.Carrier = 0; B.CargoX = load.X; B.CargoY = load.Y;
                if (seed % 3 == 0) Down(B, BySlot(B, 2));
                int rs = B.Rs;
                string before = string.Join(" ", B.Units.Select(u => u.Id + ":" + u.X + u.Y + ":" + u.Hp));
                var predicted = Baskin.Slides(B);
                CollectionAssert.AreEqual(predicted.Select(Slide), Baskin.Hazards(B).Lines.Select(Slide), "Hazards = Slides, tohum " + seed);
                Assert.AreEqual(rs, B.Rs, "RNG çekilmez");
                Assert.AreEqual(before, string.Join(" ", B.Units.Select(u => u.Id + ":" + u.X + u.Y + ":" + u.Hp)), "durum değişmez");
                displaced += predicted.Count(l => l.Unit != 0 && B.Units.First(u => u.Id == l.Unit) is var u && (u.X != l.X || u.Y != l.Y));
                crashed += predicted.Count(l => l.Hit);
                lines += predicted.Count;
                scraps += predicted.Count(l => l.Unit == 0 && Baskin.CellAt(B, l.X, l.Y).O?.K == "hurda");
                loads += predicted.Count(l => l.Unit == 0 && l.X == B.CargoX && l.Y == B.CargoY);
                bodies += predicted.Count(l => l.Unit != 0 && B.Units.First(u => u.Id == l.Unit).Dead);
                Assert.IsTrue(Baskin.EndTurn(B), "tohum " + seed);
                CollectionAssert.AreEqual(Slides(B).Select(Slide), predicted.Select(Slide), "gerçek turun kaymaları, tohum " + seed);
            }
            TestContext.WriteLine($"hat {lines}: yer değiştiren birimin {displaced}, çarpan {crashed}, hurda {scraps}, yük {loads}, gövde {bodies}");
            Assert.GreaterOrEqual(displaced, 20, "çekilen ve itilen birimler gerçekten sınandı");
            Assert.GreaterOrEqual(crashed, 10);
            Assert.Greater(scraps, 0); Assert.Greater(loads, 0); Assert.Greater(bodies, 0);
        }

        /// <summary>Ek5-V428: öngörüde uyanan, tahtada henüz olmayan makine kayar ve çarpar (uyarı onu sayar) ama hattı verilmez; tahtadakilerin
        /// hatları gerçek turla aynı.</summary>
        [Test]
        public void Yalpa_Slides_MachineWakingInTheForecast_HasNoLine()
        {
            var B = Mid(2, Pt(3, 6), Pt(6, 6), Pt(0, 7));
            var anchor = AddMachine(B, "capa", Pt(4, 3));
            var dron = AddMachine(B, "dron", Pt(6, 1));
            B.Spawns.Add(Pt(5, 3));
            var here = new HashSet<int>(B.Units.Select(u => u.Id));
            var hv = Baskin.Hazards(B);
            Assert.AreEqual(1, hv.Warnings.Single(w => w.Unit == anchor.Id).Damage, "öngörü: uyanan makine kayıp çapaya çarpar");
            Assert.IsFalse(hv.Lines.Any(l => l.X == 5 && l.Y == 3), "uyanacak makinenin hattı yok");
            Assert.IsTrue(hv.Lines.All(l => l.Unit == 0 || here.Contains(l.Unit)));
            Assert.IsTrue(hv.Lines.Any(l => l.Unit == dron.Id), "tahtadaki makinenin hattı var");
            var predicted = hv.Lines.Select(Slide).ToList();
            CollectionAssert.AreEqual(predicted, Baskin.Slides(B).Select(Slide));
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.IsTrue(B.Units.Any(u => !here.Contains(u.Id)), "makine uyandı");
            CollectionAssert.AreEqual(predicted, Slides(B).Where(f => f.Unit == 0 || here.Contains(f.Unit)).Select(Slide), "tahtadakiler aynı");
        }

        // ---------- 10. Efektler ----------
        [Test]
        public void Yalpa_Fx()
        {
            var B = Mid(2, Pt(3, 3), Pt(1, 5), Pt(4, 1));
            Obj(B, Pt(0, 5), "civ");
            Obj(B, Pt(5, 7), "hurda");
            B.CargoX = 6; B.CargoY = 2;
            Assert.IsTrue(Baskin.EndTurn(B));
            var ev = B.FxList.Where(f => f.K == "ev" && f.Obj == "yalpa").ToList();
            Assert.AreEqual(1, ev.Count);
            Assert.AreEqual((-1, -1, -1), (ev[0].Dx, ev[0].X, ev[0].Y));
            var sl = Slides(B);
            Assert.AreEqual(5, sl.Count, "üç uzman, hurda, yük");
            Assert.AreEqual(0, sl.Single(f => f.Unit == BySlot(B, 1).Id).N, "çarpan: N 0");
            Assert.AreEqual(1, sl.Single(f => f.Obj == "hurda").N);
            Assert.AreEqual(1, sl.Single(f => f.Obj == "cargo").N);
            Assert.IsFalse(B.FxList.Any(f => f.K == "push"), "push yazılmaz");
            // 4. tur doğuya
            B.Turn = 4;
            Assert.IsTrue(Baskin.EndTurn(B));
            Assert.AreEqual(1, B.FxList.Single(f => f.K == "ev" && f.Obj == "yalpa").Dx);
        }

        // ---------- 11. Makine aklı ----------
        [Test]
        public void Yalpa_MachineMind_AvoidsCrashSquareOnTiltTurn()
        {
            var B = Mid(2, Pt(3, 3), Pt(3, 5), Pt(4, 1));
            var e = AddMachine(B, "dron", Pt(5, 6));
            Baskin.CellAt(B, 4, 2).T = "wall";
            Assert.AreEqual(-0.5, Baskin.TestEventPos(B, e, Pt(0, 6)), "yokuş aşağısı tahta kenarı");
            Assert.AreEqual(-0.5, Baskin.TestEventPos(B, e, Pt(5, 2)), "yokuş aşağısı duvar");
            Assert.AreEqual(0.0, Baskin.TestEventPos(B, e, Pt(5, 5)), "açık");
            B.Turn = 3;
            Assert.AreEqual(0.0, Baskin.TestEventPos(B, e, Pt(0, 6)), "yatış turu değil");
            B.Turn = 4;
            Assert.AreEqual(-0.5, Baskin.TestEventPos(B, e, Pt(7, 6)), "doğu yatışı: doğu kenarı");
            Assert.AreEqual(0.0, Baskin.TestEventPos(B, e, Pt(0, 6)));
        }
    }
}
