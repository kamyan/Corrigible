using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis baskınının telsiz ve tahta metinleri (aşama 3; Docs/TESIS-BASKINLARI-TASARIMI.md §7.3, §11.5): kare adının pafta öneki,
    /// gözcü raporu, oda kapanışının satırları ve İngilizce tablo. Saf sınıf (FacilityRaidText); sahne açmaz.
    /// <para>Ek 5 (Ek5-A7a): baskın tek oda (saldırı odası, dizin 3). Kare adı öneksiz, başlık ve ayraçta pafta yok; kaçıştan önce kapı
    /// yok, kaçışta kapı tesisin girişidir ve kapıya basan çıkar (Ek5-S7 c); donanım saldırı
    /// odasında, etkisi sonraki turdan (Ek5-S9 a).</para>
    /// </summary>
    public class FacilityRaidTextTests
    {
        const string TablePath = "Assets/Corrigible/Resources/Localization/strings.txt";

        [TearDown]
        public void RestoreTurkish() => Loc.SetLanguage(Loc.Turkish);

        [Test]
        public void CellName_PrefixesRoom()
        {
            Assert.AreEqual("C3", RaidBoard3D.CellName(2, 5));
            Assert.AreEqual("C3", RaidBoard3D.CellName(0, 2, 5), "eski tek tahta (oda 0) öneksiz");
            Assert.AreEqual("2-C3", RaidBoard3D.CellName(2, 2, 5));
            Assert.AreEqual("1-H8", RaidBoard3D.CellName(1, 7, 0));
            Assert.AreEqual("3-A1", RaidBoard3D.CellName(3, 0, 7));
            Assert.AreEqual("2-C3", FacilityRaidText.Cell(2, 2, 5));
            // Ek 5 (Ek5-A7a): saldırı odası (ve savunma) kanadın tek odası: kare adı öneksiz
            Assert.AreEqual("C3", FacilityRaidText.Cell(FacilityMaps.AttackIndex, 2, 5));
        }

        [Test]
        public void Spotter_FirstRoom_ListsMachinesDeviceAndGate()
        {
            var sim = FacilityDeskKit.New();
            FacilityDeskKit.StartFirst(sim);
            var B = sim.OpenRaidRoom();
            string before = Baskin.Signature(B);
            var lines = FacilityRaidText.Spotter(B);
            Assert.AreEqual(before, Baskin.Signature(B), "gözcü raporu tahtayı değiştirmez");

            // Ek 5: saldırı odası; başlıkta pafta yok, kareler öneksiz, ileri geçit yok, donanım ve hedef bu odada
            Assert.AreEqual(RoomType.Target, B.Room.Type, "saldırı odası");
            Assert.AreEqual("turn", lines[0].Kind);
            Assert.AreEqual("— " + B.Room.Name + " —", lines[0].Text);
            var foes = B.Units.Where(u => u.Side == 'e' && !u.Dead && !u.Out).ToList();
            Assert.Greater(foes.Count, 0, "saldırı odasında makine var");
            foreach (var u in foes)
            {
                string cell = RaidBoard3D.CellName(u.X, u.Y);
                Assert.IsTrue(lines.Any(l => l.Text.StartsWith("Gözcü · ") && l.Text.Contains(cell)), "makinenin karesi: " + cell + "\n" + Dump(lines));
            }
            Assert.IsFalse(lines.Any(l => System.Text.RegularExpressions.Regex.IsMatch(l.Text, @"\b\d-[A-H][1-8]")), "kare adında oda öneki yok\n" + Dump(lines));
            Assert.IsFalse(lines.Any(l => l.Text.StartsWith("Gözcü · ileri geçit")), "saldırı odasında ileri geçit yok\n" + Dump(lines));
            Assert.IsFalse(lines.Any(l => l.Text.Contains("PAFTA")), Dump(lines));
            Assert.IsTrue(lines.Any(l => l.Text.EndsWith(" · yan hedef") && l.Kind == "good"), "donanım saldırı odasında (Ek5-S9 a)\n" + Dump(lines));
            Assert.IsTrue(lines.Any(l => l.Text.StartsWith("Gözcü · ikmal kasası: ")), "hedef saldırı odasında\n" + Dump(lines));
            Assert.IsFalse(lines.Any(l => l.Text.Contains("batı geçidi")), "gidişte batı geçidi yazılmaz");

            // Eski tek tahta: metin yok
            B.Room = null;
            Assert.AreEqual(0, FacilityRaidText.Spotter(B).Count);
            Assert.AreEqual(0, FacilityRaidText.BoardNotes(B).Count);
            Assert.IsNull(FacilityRaidText.GateRow(B));
            Assert.IsNull(FacilityRaidText.Goal(B));
        }

        /// <summary>Ek 5 (Ek5-A7a, Ek5-S7 c): saldırı odasında kaçıştan önce kapı yok (geçit satırı ve amaç yok); kaçışta kapı tesisin
        /// girişidir: geçit satırı "Tesisin girişi", öneksiz kareler, amaç ve KAPIDA notu yok, kapıya basan uzman o an çıkar. Kapının notu iki
        /// hâlde de yok: GİRİŞ / ÇIKIŞ kapının tabelasında (Ek5-C5, Ek5-D1b).</summary>
        [Test]
        public void GateRowNotesAndGoal_FollowTheTeam()
        {
            var sim = FacilityDeskKit.New();
            FacilityDeskKit.StartFirst(sim);
            var B = sim.OpenRaidRoom();
            FacilityDeskKit.Calm(B);
            Assert.AreEqual(0, Baskin.GateTiles(B).Count, "kaçıştan önce kapı yok");
            Assert.IsNull(FacilityRaidText.GateRow(B));
            Assert.IsNull(FacilityRaidText.Goal(B));
            void NoDoorNote(string when)
            {
                var notes = FacilityRaidText.BoardNotes(B);
                Assert.IsFalse(notes.Any(n => n.text == "GİRİŞ" || n.text == "ÇIKIŞ" || n.text == "GEÇİT" || n.text.StartsWith("KAPIDA")), when + ": kapı notu var: " + string.Join(", ", notes.Select(n => n.text)));
                Assert.IsFalse(notes.Any(n => B.Room.West.Any(w => w.Y * 8 + w.X == n.key)), when + ": kapı karesinde not var");
            }
            Assert.Greater(B.Room.West.Count, 0);
            NoDoorNote("kaçıştan önce");

            FacilityDeskKit.StartEscape(B);
            Assert.IsTrue(Baskin.IsFinalExit(B), "saldırı odasının kaçışı tesisin girişidir");
            var gates = Baskin.GateTiles(B);
            Assert.Greater(gates.Count, 0);
            Assert.IsTrue(gates.All(g0 => B.Room.West.Any(w => w.X == g0.X && w.Y == g0.Y)), "kapı batı girişi");
            var row = FacilityRaidText.GateRow(B);
            Assert.AreEqual("Tesisin girişi", row.Name);
            Assert.AreEqual(0, row.Max);
            Assert.AreEqual(string.Join("/", gates.Select(g0 => RaidBoard3D.CellName(g0.X, g0.Y))), row.Cell, "öneksiz kareler");
            Assert.IsNull(FacilityRaidText.Goal(B));
            NoDoorNote("kaçışta");
            Assert.IsTrue(FacilityRaidText.Spotter(B).Any(l => l.Text == "Gözcü · tesisin girişi: " + string.Join(", ", gates.Select(g0 => RaidBoard3D.CellName(g0.X, g0.Y)))
                || l.Text.StartsWith("Gözcü · tesisin girişi: " + RaidBoard3D.CellName(gates[0].X, gates[0].Y))), Dump(FacilityRaidText.Spotter(B)));

            var first = FacilityDeskKit.Standing(B)[0];
            var g = FacilityDeskKit.FreeGate(B, first).Value;
            first.X = g.X; first.Y = g.Y;
            Assert.IsTrue(Baskin.EnterGate(B, first.Id));
            var gone = B.Units.Single(u => u.Id == first.Id);
            Assert.IsTrue(gone.Out, "kapıya basan çıkar");
        }

        /// <summary>Ek 5 (Ek5-A7a): oda kapanışının ayracı pafta numarasız ("— Oda kapandı · n tur —"), düşen ve çıkamayan öneksiz kareyle;
        /// yürünen temiz oda, yürüyerek çıkış ve dönüş satırları yok (tek oda).</summary>
        [Test]
        public void Closed_WritesSeparatorDownAndClear()
        {
            var p = new RaidParams();
            int room = FacilityMaps.AttackIndex;
            var r = FacilityDeskKit.Rep(room, false, "won");
            r.Turns = 4;
            r.Team[1].State = "d"; r.Team[1].Fell = room; r.Team[1].X = 2; r.Team[1].Y = 5;
            var lines = FacilityRaidText.Closed(p, r);
            Assert.AreEqual("— Oda kapandı · 4 tur —", lines[0].Text);
            Assert.AreEqual("turn", lines[0].Kind);
            Assert.IsTrue(lines.Any(l => l.Text.Contains("düştü · C3") && l.Kind == "bad"), Dump(lines));
            Assert.AreEqual(Baskin.UnitTypes["emp"].Name + " düştü · C3", lines[1].Text, "kişisiz kadroda rolün adı");
            Assert.AreEqual(2, lines.Count, Dump(lines));
            Assert.IsFalse(lines.Any(l => l.Text.Contains("PAFTA") || l.Text.Contains("yürüyerek") || l.Text.Contains("DÖNÜŞ")), Dump(lines));

            // Önceki raporda düşmüş olan yeniden yazılmaz
            var again = FacilityRaidText.Closed(p, r, r);
            Assert.IsFalse(again.Any(l => l.Text.Contains("düştü")), Dump(again));
            Assert.AreEqual(1, again.Count, "yalnız ayraç");

            // Geride kalan (kaçışta süre doldu)
            var left = FacilityDeskKit.Rep(room, false, "won");
            left.Team[0].State = "l"; left.Team[0].Fell = room; left.Team[0].X = 0; left.Team[0].Y = 7;
            Assert.IsTrue(FacilityRaidText.Closed(p, left).Any(l => l.Text == Baskin.UnitTypes["tek"].Name + " çıkamadı · A1"));
        }

        /// <summary>Ek 5 (Ek5-A7a, Ek5-S9 a, Ek5-V68): donanım saldırı odasında, etkisi sonraki turdan; pano sonraki n tur uyanma yok,
        /// anten sonraki uyanmada n makine eksik, vana her görevde sonraki n tur yürüyüş yok (ikmalde "can eksik" kalktı). Sayılar dengeden.</summary>
        [Test]
        public void DeviceEffect_ReadsTheBalance()
        {
            Loc.SetLanguage(Loc.Turkish);
            var b = new Balance();
            Assert.AreEqual(Loc.F("Kırılırsa kopya dolapları sonraki {0} tur makine uyandırmaz.", b.facilityPanelQuietTurns), FacilityRaidText.DeviceEffect("pano", b));
            Assert.AreEqual(Loc.F("Kırılırsa sonraki uyanmada {0} makine eksik gelir.", b.facilityAntennaMachines), FacilityRaidText.DeviceEffect("anten", b));
            Assert.AreEqual(Loc.F("Yalnız Teknisyen kapatır: makineler sonraki {0} tur yürüyemez.", b.facilityValveStillTurns), FacilityRaidText.DeviceEffect("vana", b));
            StringAssert.Contains(b.facilityPanelQuietTurns.ToString(), FacilityRaidText.DeviceEffect("pano", b));
            StringAssert.Contains(b.facilityAntennaMachines.ToString(), FacilityRaidText.DeviceEffect("anten", b));
            StringAssert.Contains(b.facilityValveStillTurns.ToString(), FacilityRaidText.DeviceEffect("vana", b));
            foreach (var kind in new[] { "pano", "anten", "vana" })
            {
                StringAssert.DoesNotContain("hedef oda", FacilityRaidText.DeviceEffect(kind, b), kind + ": donanım hedef odasında");
                StringAssert.DoesNotContain("can eksik", FacilityRaidText.DeviceEffect(kind, b), kind);
            }
            var tuned = new Balance { facilityPanelQuietTurns = 5, facilityAntennaMachines = 4, facilityValveStillTurns = 3 };
            StringAssert.Contains("5 tur", FacilityRaidText.DeviceEffect("pano", tuned));
            StringAssert.Contains("4 makine", FacilityRaidText.DeviceEffect("anten", tuned));
            StringAssert.Contains("3 tur", FacilityRaidText.DeviceEffect("vana", tuned));
            Assert.IsNull(FacilityRaidText.DeviceEffect("vana", null));
            Assert.IsNull(FacilityRaidText.DeviceEffect("cool", b));
        }

        /// <summary>Bütün metinler İngilizce tabloda: saldırı odası, kaçış ve tesisin girişinden çıkış boyunca hiçbir kaynak eksik değil.
        /// Ek 5 (Ek5-A7a): tek oda; ileri geçit, dönüş ve yürüyerek çıkış satırları yok.</summary>
        [Test]
        public void English_AllTextsTranslated()
        {
            var english = Loc.ParseTable(File.ReadAllText(TablePath))[Loc.English];
            var missing = new HashSet<string>();
            void OnMissing(string s) => missing.Add(s);
            var produced = new List<string>();
            Loc.Missing += OnMissing;
            try
            {
                Loc.SetLanguage(Loc.English, english);
                var sim = FacilityDeskKit.New();
                FacilityDeskKit.StartFirst(sim);
                var session = new FacilityRaidSession(sim, null);
                var b = sim.B;
                foreach (var kind in new[] { "pano", "anten", "vana" }) produced.Add(FacilityRaidText.DeviceEffect(kind, b));
                var B = session.Open();
                void Texts()
                {
                    produced.AddRange(FacilityRaidText.Spotter(B).Select(l => l.Text));
                    produced.Add(FacilityRaidText.Goal(B));
                    var row = FacilityRaidText.GateRow(B);
                    if (row != null) produced.Add(row.Name);
                    produced.AddRange(FacilityRaidText.BoardNotes(B).Select(n => n.text));
                    for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) produced.Add(FacilityRaidText.VentOther(B, x, y));
                }
                Texts();
                // Kaçış (tesisin girişi), sonra ekip kapıdan çıkar: baskın biter
                FacilityDeskKit.StartEscape(B);
                Texts();
                FacilityDeskKit.PlayRoom(B);
                produced.AddRange(FacilityRaidText.BoardNotes(B).Select(n => n.text));
                var report = session.Preview(B);
                var prev = session.Filed.LastOrDefault();
                Assert.IsTrue(session.File(report).Ok);
                produced.AddRange(FacilityRaidText.Closed(sim.S.Raid.Params, report, prev).Select(l => l.Text));
                Assert.IsTrue(session.Closed, "baskın bitmedi");
            }
            finally { Loc.Missing -= OnMissing; Loc.SetLanguage(Loc.Turkish); }
            CollectionAssert.IsEmpty(missing, "çevirisi olmayan: " + string.Join(" | ", missing));
            var all = string.Join("\n", produced.Where(t => t != null));
            Assert.IsTrue(produced.Any(t => t != null && t.StartsWith("Spotter · facility entrance: ")), all);
            Assert.IsTrue(produced.Any(t => t != null && t.StartsWith("— Room closed · ")), all);
            Assert.IsTrue(produced.Any(t => t != null && t.StartsWith("If broken, ")), all);
            Assert.IsFalse(produced.Any(t => t != null && (t.Contains("SHEET") || t.Contains("RETURN") || t.Contains("forward gate") || t.Contains("walked out"))), all);
        }

        static string Dump(IEnumerable<RaidLogModel> lines) => string.Join("\n", lines.Select(l => "[" + l.Kind + "] " + l.Text));
    }
}
