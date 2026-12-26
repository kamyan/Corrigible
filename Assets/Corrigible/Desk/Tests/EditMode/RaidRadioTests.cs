using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Corrigible.Desk.Tests.FacilityMovesTestKit;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Telsiz kutusu (SonSalter_TelsizKonusmalari): cümleler (<see cref="RaidRadioText"/>), ekibin haberi (<see cref="RaidRadioNews"/>, §6'nın
    /// on üç satırı), veri kaynağının kancaları (canlandırmasız yol), prefab (tıklamayı geçirir) ve Core kaydının değişmediği. Sahnesiz.
    /// Makine evresinin kancaları (EMRİ İLET, makine satırları, vuruş) PlayMode'da (<c>RaidRadioPlayTests</c>).
    /// </summary>
    public sealed class RaidRadioTests
    {
        const string CaptionPath = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RadioCaption.prefab", HudPath = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab";
        static readonly Regex TurkishLetters = new Regex("[ğüşıöçĞÜŞİÖÇ]");
        DeskLang lang;

        [SetUp] public void Remember() { lang = DeskLoc.Instance.Lang; DeskLoc.Instance.SetLanguage(DeskLang.Tr); RaidRadioText.Reset(); RadioHandoff.Line = null; }
        [TearDown] public void Restore() { DeskLoc.Instance.SetLanguage(lang); RaidRadioText.Reset(); RadioHandoff.Line = null; }

        // ---------- Cümleler ----------

        [Test]
        public void Order_NellToG6_RotatesItsForms_AndRunsFromTheAim()
        {
            Assert.AreEqual("Nell, G6’ya geç.", RaidRadioText.Move("Nell", "G6", false, false).Text);
            Assert.AreEqual("Nell, G6’ya ilerle.", RaidRadioText.Move("Nell", "G6", false, false).Text, "biçimler sırayla döner");
            Assert.AreEqual("Nell, G6’ya geç.", RaidRadioText.Move("Nell", "G6", false, false).Text);
            Assert.AreEqual("Hazel, çık oradan! D8’e.", RaidRadioText.Move("Hazel", "D8", true, false).Text);
            var order = RaidRadioText.Move("Nell", "C2", false, true);
            Assert.AreEqual((RadioVoice.Order, "KOMUTA   /   GİDEN", "Nell, C2’ye koş."), (order.Voice, order.Head, order.Text));
        }

        [Test]
        public void Names_KeepTheirLetters_InTheHead()
        {
            var team = RaidRadioText.Fell("Iris", "Nell");
            Assert.AreEqual(("IRIS   /   GELEN", "Nell düştü!"), (team.Head, team.Text), "kişi adı Türkçe büyük harf kuralına girmez");
            var machine = RaidRadioText.Machine(1, "ROBOT", "vuruş", "İSTASYON C1", false);
            Assert.AreEqual((RadioVoice.Machine, "1 · ROBOT   /   HAREKET", "VURUŞ → İSTASYON C1"), (machine.Voice, machine.Head, machine.Text));
            Assert.AreEqual("BOŞA GİTTİ", RaidRadioText.Machine(2, "DRON", null, null, true).Text);
            Assert.AreEqual("−2", RaidRadioText.Hit(2));
        }

        [TestCase("G6", "G6’ya")]
        [TestCase("C2", "C2’ye")]
        [TestCase("B7", "B7’ye")]
        [TestCase("D8", "D8’e")]
        [TestCase("A1", "A1’e")]
        [TestCase("E4", "E4’e")]
        public void CellTo_TakesTheTurkishSuffix_AndNoneInEnglish(string cell, string turkish)
        {
            Assert.AreEqual(turkish, RaidCellText.To(cell));
            DeskLoc.Instance.SetLanguage(DeskLang.En);
            Assert.AreEqual(cell, RaidCellText.To(cell));
        }

        [Test]
        public void Return_SpeaksForWhoCameHome()
        {
            var none = Array.Empty<string>();
            Assert.AreEqual("Üçümüz de çıktık. Eve dönüyoruz.", RaidRadioText.Return("Alfa", "Hazel", 3, none, none, true, false).Text);
            Assert.AreEqual("İkimiz de çıktık. Eve dönüyoruz.", RaidRadioText.Return("Alfa", "Hazel", 2, none, none, true, false).Text);
            Assert.AreEqual("Nell sırtımızda. Dönüyoruz.", RaidRadioText.Return("Alfa", "Hazel", 2, new[] { "Nell" }, none, true, false).Text);
            Assert.AreEqual("Nell ve Iris gelmiyor. Dönüyorum.", RaidRadioText.Return("Alfa", "Hazel", 1, none, new[] { "Nell", "Iris" }, false, false).Text);
            Assert.AreEqual("Tuttuk. Eve dönüyoruz.", RaidRadioText.Return("Alfa", "Hazel", 3, none, none, true, true).Text);
            var silence = RaidRadioText.Return("Alfa", "Alfa", 0, none, new[] { "Nell", "Iris", "Hazel" }, false, false);
            Assert.AreEqual(("ALFA   /   GELEN", "Cevap yok.", true), (silence.Head, silence.Text, silence.Silent), "kimse dönmedi: kadronun adı, dalga düz");
        }

        /// <summary>Makinelerin hareketi tek satıra sığar: en çok beş ad ve 44 harf, gerisi sayı (“+3”). İlk makine adı ne kadar uzun olursa olsun yazılır,
        /// yazılanlarla sayının toplamı hep hareket edenlerin sayısıdır. Oyundaki bütün makine adlarıyla, iki dilde.</summary>
        [Test]
        public void Moves_KeepToOneLine_AndCountTheRest()
        {
            const int Longest = 44;
            RadioLine Of(string name, int count) => RaidRadioText.Moves(Enumerable.Range(1, count).Select(i => (name, "E" + i)).ToList());
            Assert.AreEqual("DRON E1", Of("DRON", 1).Text);
            Assert.AreEqual("DRON E1 · DRON E2 · DRON E3", Of("DRON", 3).Text, "sığınca hepsi yazılır, sayı yok");
            Assert.AreEqual("DRON E1 · DRON E2 · DRON E3 · DRON E4 · +3", Of("DRON", 7).Text);
            Assert.AreEqual("KT E1 · KT E2 · KT E3 · KT E4 · KT E5 · +2", Of("KT", 7).Text, "kısa adda da beşten çoğu yazılmaz");
            string giant = new string('X', 60);
            Assert.AreEqual(giant + " E1", Of(giant, 1).Text, "ilki hep yazılır");
            Assert.AreEqual(giant + " E1 · +2", Of(giant, 3).Text, "sığmayan ilkinden sonrası sayı");

            foreach (var l in new[] { DeskLang.Tr, DeskLang.En })
            {
                DeskLoc.Instance.SetLanguage(l);
                foreach (var type in Baskin.UnitTypes.Values.Where(t => t.Side == 'e'))
                    for (int count = 1; count <= 8; count++)
                    {
                        string name = RaidFieldLogText.NameOf(new Baskin.Unit { Type = type.Id, Side = 'e' });
                        var line = Of(name, count); string at = l + " " + line.Text;
                        Assert.AreEqual(RadioVoice.Machine, line.Voice, at);
                        Assert.LessOrEqual(line.Text.Length, Longest, at);
                        var parts = line.Text.Split(new[] { " · " }, StringSplitOptions.None);
                        int rest = parts.Last().StartsWith("+") ? int.Parse(parts.Last().Substring(1)) : 0, named = parts.Length - (rest > 0 ? 1 : 0);
                        Assert.That(named, Is.InRange(1, 5), at); Assert.AreEqual(count, named + rest, at);
                        CollectionAssert.AreEqual(Enumerable.Range(1, named).Select(i => name + " E" + i), parts.Take(named), at + ": hamle sırasıyla");
                    }
            }
        }

        /// <summary>Her cümle iki dilde çözülür (eksik çeviri yok); İngilizcede Türkçe harf kalmaz.</summary>
        [Test]
        public void EveryLine_ResolvesInBothLanguages()
        {
            var missing = new List<string>();
            void Miss(string key) => missing.Add(key);
            Loc.Missing += Miss;
            try
            {
                foreach (var l in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(l);
                    RaidRadioText.Reset();
                    var lines = AllLines().ToList();
                    Assert.IsEmpty(missing, l + " eksik: " + string.Join(" | ", missing));
                    if (l == DeskLang.En)
                        foreach (var line in lines)
                        {
                            Assert.IsFalse(TurkishLetters.IsMatch(line.Head + line.Text), "İngilizcede Türkçe harf: " + line.Head + " · " + line.Text);
                            Assert.IsFalse(Regex.IsMatch(line.Text, "[A-H][1-8]’"), "İngilizcede kare eki yok: " + line.Text);
                        }
                }
            }
            finally { Loc.Missing -= Miss; }
        }

        static IEnumerable<RadioLine> AllLines()
        {
            var none = Array.Empty<string>();
            for (int i = 0; i < 2; i++) yield return RaidRadioText.Move("Nell", "G6", false, false);
            yield return RaidRadioText.Move("Nell", "D8", true, false);
            yield return RaidRadioText.Move("Nell", "C2", false, true);
            foreach (var ab in new[] { Baskin.CrateAbility, "sabotaj", "emp", "dinamit", "duman", "kanca" }) yield return RaidRadioText.Ability("Nell", ab, "E4");
            foreach (var kind in new[] { Baskin.ActAmbush, Baskin.ActRush, Baskin.ActCarry, Baskin.ActDrop, Baskin.ActThrow, Baskin.ActVent, Baskin.ActWire, Baskin.ActPlank,
                         Baskin.ActCharge, Baskin.ActTurret, Baskin.ActDecoy, Baskin.ActWinch, Baskin.ActClamp })
                yield return RaidRadioText.Action("Nell", kind, "E4", "Iris", "x");
            yield return RaidRadioText.Action("Nell", Baskin.ActJoint, "E4", "", "x");
            yield return RaidRadioText.Gate("Nell");
            yield return RaidRadioText.Undo();
            yield return RaidRadioText.Retreat();
            for (int i = 0; i < 3; i++) { yield return RaidRadioText.TurnOver(false); yield return RaidRadioText.TurnOver(true); }
            yield return RaidRadioText.Ready("Alfa", false);
            yield return RaidRadioText.Ready("Alfa", true);
            yield return RaidRadioText.Fell("Iris", "Nell");
            yield return RaidRadioText.StationLost("Iris", 2);
            yield return RaidRadioText.StationLost("Iris", 1);
            yield return RaidRadioText.StationLost("Iris", 3);
            foreach (RaidJob job in Enum.GetValues(typeof(RaidJob)))
                if (job != RaidJob.None)
                {
                    yield return RaidRadioText.Waiting("Iris", job, "Nell", true, true, true);
                    yield return RaidRadioText.Waiting("Iris", job, "Nell", false, false, false);
                }
            yield return RaidRadioText.CargoTaken("Iris");
            yield return RaidRadioText.CargoDropped("Iris");
            yield return RaidRadioText.TargetDown("Iris", false);
            yield return RaidRadioText.TargetDown("Iris", true);
            yield return RaidRadioText.MachineDown("Iris", "Drone", 1);
            yield return RaidRadioText.MachineDown("Iris", "Drone", 3);
            yield return RaidRadioText.Hurt("Iris", 2);
            yield return RaidRadioText.Hurt("Iris", 1);
            yield return RaidRadioText.PlateHeld("Iris");
            yield return RaidRadioText.Locked("Iris");
            yield return RaidRadioText.StationHurt("Iris");
            yield return RaidRadioText.MachineHurt("Iris");
            yield return RaidRadioText.Armored("Iris");
            for (int i = 0; i < 2; i++) yield return RaidRadioText.Quiet("Iris");
            foreach (int home in new[] { 1, 2, 3 })
            {
                yield return RaidRadioText.Return("Alfa", "Iris", home, none, none, true, false);
                yield return RaidRadioText.Return("Alfa", "Iris", home, new[] { "Nell" }, none, true, false);
                yield return RaidRadioText.Return("Alfa", "Iris", home, none, new[] { "Nell" }, true, false);
            }
            yield return RaidRadioText.Return("Alfa", "Iris", 1, none, new[] { "Nell", "Hazel" }, false, false);
            yield return RaidRadioText.Return("Alfa", "Iris", 3, none, none, false, false);
            yield return RaidRadioText.Return("Alfa", "Iris", 3, none, none, true, true);
            yield return RaidRadioText.Return("Alfa", "Alfa", 0, none, none, false, false);
            yield return RaidRadioText.Machine(1, "DRONE", RaidInspectText.IntentName("shoot"), "E4", false);
            yield return RaidRadioText.Machine(1, "DRONE", null, null, true);
            yield return RaidRadioText.Moves(Enumerable.Range(0, 7).Select(i => ("DRONE", "E" + (i + 1))).ToList());
        }

        // ---------- Ekibin haberi (§6) ----------

        static Baskin.Fx F(string kind, int unit = 0, int x = 0, int y = 0, string obj = null, int n = 0) =>
            new Baskin.Fx { K = kind, Unit = unit, X = x, Y = y, Obj = obj, N = n };

        /// <summary>Sade saldırı odası: ekip alt satırda (1,6), (3,6), (6,6); üç istasyon (0,3), (7,3), (4,1) (Floor siler, yeniden konur);
        /// makineler kalkmış.</summary>
        static Baskin.BState Board(out Baskin.Unit a, out Baskin.Unit b, out Baskin.Unit c)
        {
            var (_, _, B) = AttackRoom();
            Floor(B); Plain(B); Park(B);
            foreach (var (x, y) in new[] { (0, 3), (7, 3), (4, 1) }) Baskin.CellAt(B, x, y).O = new Baskin.Obj { K = Baskin.StationKind, Hp = 2, Max = 2 };
            a = Team(B, "tek"); b = Team(B, "emp"); c = Team(B, "ana");
            Put(a, 1, 6); Put(b, 3, 6); Put(c, 6, 6);
            return B;
        }

        /// <summary>Kalkmış makinelerden <paramref name="other"/> olmayan ilki ayağa kalkar (kitin Machine'i hep ilkini kaldırır).</summary>
        static Baskin.Unit Up(Baskin.BState B, int x, int y, Baskin.Unit other)
        {
            var e = B.Units.First(v => v.Side == 'e' && v != other && !Baskin.IsTurncoat(v));
            e.Dead = false; e.Out = false; e.Cab = false; e.Frozen = false; e.Hp = e.Max; e.X = x; e.Y = y;
            return e;
        }

        static string Head(Baskin.Unit u) => Loc.F("{0}   /   GELEN", RaidRadioText.Name(RaidRadioText.Speaker(u)));
        static Baskin.Unit Nearest(Baskin.BState B, int x, int y, int not = 0) => B.Units.Where(u => Baskin.IsSpecialist(u) && Baskin.OnBoard(u) && u.Id != not)
            .OrderBy(u => Math.Abs(u.X - x) + Math.Abs(u.Y - y)).ThenBy(u => u.Id).First();
        static void Says(RadioLine line, Baskin.Unit who, string text, string what)
        {
            Assert.IsNotNull(line, what);
            Assert.AreEqual((RadioVoice.Team, Head(who), text), (line.Voice, line.Head, line.Text), what);
        }

        [Test]
        public void News_PersonDown_BeatsTheStation_AndTheNearestSpeaks()
        {
            var B = Board(out var a, out var b, out _);
            var st = Baskin.Stations(B)[0];
            var before = B.Clone();
            a.Dead = true; a.Hp = 0; B.Cells[st.Y, st.X].O = null;
            var fx = new[] { F("break", 0, st.X, st.Y, Baskin.StationKind), F("die", a.Id, a.X, a.Y) };
            Says(RaidRadioNews.Of(fx, before, B, 0), b, Loc.F("{0} düştü!", RaidRadioNews.Called(a)), "1: kişi önce, en yakındaki söyler");
            Says(RaidRadioNews.Of(new[] { F("fall", a.Id, a.X, a.Y) }, before, B, 0), b, Loc.F("{0} düştü!", RaidRadioNews.Called(a)), "1: kenardan düşen");
        }

        [Test]
        public void News_StationLost_CountsWhatIsLeft()
        {
            var B = Board(out _, out _, out _);
            var stations = Baskin.Stations(B);
            Assert.AreEqual(3, stations.Count, "odada üç istasyon");
            var before = B.Clone();
            var st = stations[0];
            B.Cells[st.Y, st.X].O = null;
            var fx = new[] { F("break", 0, st.X, st.Y, Baskin.StationKind) };
            Says(RaidRadioNews.Of(fx, before, B, 0), Nearest(B, st.X, st.Y), "İki hat kaldı. Üçü de giderse kopuyoruz.", "2");
            B.Cells[stations[1].Y, stations[1].X].O = null;
            Says(RaidRadioNews.Of(fx, before, B, 0), Nearest(B, st.X, st.Y), "Tek istasyon kaldı.", "2: biri kaldı");
        }

        [Test]
        public void News_Cargo_Target_AndMachines()
        {
            var B = Board(out var a, out var b, out var c);
            var before = B.Clone();
            Says(RaidRadioNews.Of(new[] { F("cargo-drop", 0, 5, 6) }, before, B, 0), Nearest(B, 5, 6), "Kasa yerde!", "3");
            Says(RaidRadioNews.Of(new[] { F("break", 0, 2, 2, "core") }, before, B, a.Id), a, "Hedef tamam.", "4: hamleyi yapan");
            B.Escape = true;
            Says(RaidRadioNews.Of(new[] { F("break", 0, 2, 2, "core") }, before, B, a.Id), a, "Hedef tamam. Çıkışa!", "4: kaçış");
            B.Escape = false;
            before.Carrier = 0; B.Carrier = c.Id;
            Says(RaidRadioNews.Of(Array.Empty<Baskin.Fx>(), before, B, c.Id), c, "Kasa bende. Çıkıyoruz.", "5: yürüyüşle alınan kasa da haberdir");
            B.Carrier = 0;

            var m = Machine(B, 4, 3); var n = Up(B, 5, 3, m);
            before = B.Clone();
            m.Dead = true;
            Says(RaidRadioNews.Of(new[] { F("die", m.Id, 4, 3) }, before, B, a.Id), a, Loc.F("{0} düştü.", RaidRadioNews.Called(m)), "6: hamleyi yapan");
            Assert.AreEqual(Loc.T(Baskin.UnitTypes[m.Type].Name), RaidRadioNews.Called(m), "makinenin adı türün çevrilmiş adı");
            n.Dead = true;
            Says(RaidRadioNews.Of(new[] { F("die", m.Id, 4, 3), F("die", n.Id, 5, 3) }, before, B, 0), Nearest(B, 4, 3), "2 makine birden düştü.", "6: evrede en yakın");
        }

        [Test]
        public void News_ThePersonSpeaksForThemself()
        {
            var B = Board(out var a, out var b, out var c);
            var before = B.Clone();
            Says(RaidRadioNews.Of(new[] { F("lock", b.Id, b.X, b.Y) }, before, B, 0), b, "Kilitlendim. Kımıldayamıyorum.", "7");
            c.Hp = 2;
            Says(RaidRadioNews.Of(new[] { F("dmg", c.Id, c.X, c.Y, n: 1) }, before, B, 0), c, "Vuruldum. Ayaktayım.", "8");
            c.Hp = 1;
            Says(RaidRadioNews.Of(new[] { F("dmg", c.Id, c.X, c.Y, n: 1) }, before, B, 0), c, "Ağır yaralıyım.", "8: can 1");
            Says(RaidRadioNews.Of(new[] { F("plate", c.Id, c.X, c.Y) }, before, B, 0), c, "Plaka tuttu.", "9");
            Says(RaidRadioNews.Of(new[] { F("lock", b.Id, b.X, b.Y), F("dmg", c.Id, c.X, c.Y, n: 1) }, before, B, 0), b, "Kilitlendim. Kımıldayamıyorum.", "7 önce");
        }

        [Test]
        public void News_StationHurt_MachineHurt_Armour_AndQuiet()
        {
            var B = Board(out var a, out _, out _);
            var st = Baskin.Stations(B)[0];
            var m = Machine(B, 4, 3);
            var before = B.Clone();
            Says(RaidRadioNews.Of(new[] { F("dmg", 0, st.X, st.Y, Baskin.StationKind, 1) }, before, B, 0), Nearest(B, st.X, st.Y), "İstasyon hasar aldı.", "10");
            Says(RaidRadioNews.Of(new[] { F("dmg", m.Id, 4, 3, n: 1) }, before, B, a.Id), a, "İsabet. Hâlâ çalışıyor.", "11: hamlede");
            Says(RaidRadioNews.Of(new[] { F("armor", 0, 4, 3) }, before, B, a.Id), a, "Zırhlı. İşlemedi.", "12: hamlede");
            var middle = Nearest(B, Baskin.N / 2, Baskin.N / 2);
            Says(RaidRadioNews.Of(new[] { F("dmg", m.Id, 4, 3, n: 1) }, before, B, 0), middle, "Hasar yok. Emrini bekliyoruz.", "13: evrede makinenin yarası haber değil");
            Says(RaidRadioNews.Of(Array.Empty<Baskin.Fx>(), before, B, 0), middle, "Herkes ayakta. Seni dinliyoruz.", "13: biçim döner");
        }

        /// <summary>Sessiz evre doğruyu söyler: düşen varken "Herkes ayakta" denmez; köpek vurulduysa "hasar yok" da denmez.</summary>
        [Test]
        public void News_Quiet_StaysTrue()
        {
            var B = Board(out var a, out var b, out var c);
            var before = B.Clone();
            var middle = Nearest(B, Baskin.N / 2, Baskin.N / 2);
            Says(RaidRadioNews.Of(Array.Empty<Baskin.Fx>(), before, B, 0), middle, "Hasar yok. Emrini bekliyoruz.", "ilk biçim");
            c.Dead = true;   // önceki turda düştü
            var speaker = Nearest(B, Baskin.N / 2, Baskin.N / 2);
            for (int i = 0; i < 3; i++)
                Says(RaidRadioNews.Of(Array.Empty<Baskin.Fx>(), before, B, 0), speaker, "Hasar yok. Emrini bekliyoruz.", "düşen varken biçim dönmez (" + i + ")");
            c.Dead = false;
            var dog = FacilityGearTestKit.AddDog(B, a.Slot, 5, 5);
            var withDog = B.Clone();
            Assert.IsNull(RaidRadioNews.Of(new[] { F("dmg", dog.Id, 5, 5, n: 1) }, withDog, B, 0), "köpek vuruldu: ekip susar");
            Assert.IsNull(RaidRadioNews.Of(new[] { F("die", dog.Id, 5, 5) }, withDog, B, 0), "köpek düştü: ekip susar");
        }

        [Test]
        public void News_NoLine_OnAPlainWalk_AfterTheEnd_OrWithNobodyStanding()
        {
            var B = Board(out var a, out var b, out var c);
            var before = B.Clone();
            Assert.IsNull(RaidRadioNews.Of(Array.Empty<Baskin.Fx>(), before, B, a.Id), "düz yürüyüş");
            B.Phase = "won";
            Assert.IsNull(RaidRadioNews.Of(new[] { F("die", a.Id, a.X, a.Y) }, before, B, 0), "baskın bitti");
            B.Phase = "player";
            a.Out = b.Out = c.Out = true;
            Assert.IsNull(RaidRadioNews.Of(new[] { F("cargo-drop", 0, 5, 6) }, before, B, 0), "ayakta kimse yok");
        }

        /// <summary>Gerçek evre: Core'un efektleriyle ekip bir satır söyler.</summary>
        [Test]
        public void News_ReadsARealMachinePhase()
        {
            var B = Board(out _, out _, out _);
            Up(B, 5, 2, Machine(B, 4, 3));
            FacilityDeskKit.Arm(B);
            var before = B.Clone();
            Assert.IsTrue(Baskin.EndTurn(B));
            var line = RaidRadioNews.Of(B.FxList, before, B, 0);
            if (B.Phase == "won" || B.Phase == "lost") Assert.IsNull(line);
            else { Assert.IsNotNull(line, "evrenin haberi"); Assert.AreEqual(RadioVoice.Team, line.Voice); }
        }

        // ---------- Veri kaynağı (canlandırmasız yol) ----------

        static LiveRaidDataSource Source(out GameObject go, out Simulation sim, uint seed = 79)
        {
            go = new GameObject("Baskın verisi"); go.SetActive(false);
            var source = go.AddComponent<LiveRaidDataSource>();
            sim = FacilityDeskKit.New(seed); FacilityDeskKit.StartFirst(sim); source.OpenFacilityForValidation(sim);
            return source;
        }

        static void Tick(RaidDataSource source) => typeof(RaidDataSource).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(source, null);

        static Baskin.Pt Step(Baskin.BState B, Baskin.Unit u)
        {
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                    if ((x != u.X || y != u.Y) && Baskin.MovePath(B, u, x, y) is List<Baskin.Pt> p && p.Count > 1) return new Baskin.Pt(x, y);
            Assert.Fail("yürünecek kare yok: " + u.PersonName);
            return default;
        }

        [Test]
        public void Source_SaysTheOpening_TheOrders_AndTheReturn()
        {
            var source = Source(out var go, out _);
            try
            {
                var B = source.State;
                FacilityDeskKit.Calm(B); Floor(B); Plain(B); Park(B); Republish(source);
                Assert.IsEmpty(source.Current.Radio, "açılış satırı geçiş bitince gelir");
                Tick(source);
                var radio = source.Current.Radio;
                Assert.AreEqual(1, radio.Count);
                Assert.AreEqual((RadioVoice.Team, "İçerideyiz. Emrini bekliyoruz."), (radio[0].Voice, radio[0].Text), "ekibin açılışı");

                var u = FacilityDeskKit.Standing(B)[0];
                var to = Step(B, u);
                source.Select(Letter(u)); source.Move(new Vector2Int(to.X, to.Y));
                Assert.AreEqual(2, radio.Count, "düz yürüyüşten sonra ekip susar");
                Assert.AreEqual(RadioVoice.Order, radio[1].Voice);
                Assert.AreEqual(Loc.F("{0}, {1} geç.", RaidRadioNews.Called(u), RaidCellText.To(FacilityRaidText.Cell(B.Room.Index, to.X, to.Y))), radio[1].Text);
                source.Undo();
                Assert.AreEqual("Düzeltiyorum. Bekle.", radio.Last().Text);
                // Reddedilen tık (takımdaşın karesi) satır söylemez ve söyleyiş sırasını harcamaz: sonraki yürüyüş ikinci biçimle
                var mate = FacilityDeskKit.Standing(B).First(v => v != u);
                source.Select(Letter(u)); source.Move(new Vector2Int(mate.X, mate.Y));
                Assert.AreEqual("Düzeltiyorum. Bekle.", radio.Last().Text, "reddedilen tıkta emir yok");
                source.Move(new Vector2Int(to.X, to.Y));
                Assert.AreEqual(Loc.F("{0}, {1} ilerle.", RaidRadioNews.Called(u), RaidCellText.To(FacilityRaidText.Cell(B.Room.Index, to.X, to.Y))), radio.Last().Text, "biçim sırası atlamadı");
                source.Undo();
                Assert.AreSame(radio, source.Current.Radio, "liste yalnız sona eklenir");

                // Herkes kapıdan çıkar: dönüşün satırı oda raporu dosyalanınca yazılır, son çıkan konuşur
                FacilityDeskKit.StartEscape(B); Republish(source);
                var team = FacilityDeskKit.Standing(B);
                Baskin.Unit last = null;
                foreach (var v in team)
                {
                    var g = FacilityDeskKit.FreeGate(B, v).Value; Put(v, g.X, g.Y); Republish(source);
                    source.Select(Letter(v)); source.EnterGate(); last = v;
                    Assert.AreEqual(Loc.F("{0}, çık.", RaidRadioNews.Called(v)), radio.Last().Text);
                }
                Assert.AreEqual("won", B.Phase);
                var home = RadioHandoff.Line;
                Assert.IsNotNull(home, "dönüşün satırı");
                Assert.AreEqual((RadioVoice.Team, Head(last)), (home.Voice, home.Head), "son çıkan konuşur");
                Assert.AreEqual(team.Length == 3 ? "Üçümüz de çıktık. Eve dönüyoruz." : team.Length == 2 ? "İkimiz de çıktık. Eve dönüyoruz." : "Çıktım. Eve dönüyorum.", home.Text);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Source_Retreat_SaysTheOrder_AndAHomecomingWithoutTheWin()
        {
            var source = Source(out var go, out _);
            try
            {
                var B = source.State;
                FacilityDeskKit.Calm(B); Republish(source);
                var first = FacilityDeskKit.Standing(B).First(Baskin.IsSpecialist);
                source.Retreat();
                Assert.IsNull(RadioHandoff.Line, "onay sorulur");
                source.Retreat();
                Assert.AreEqual((RadioVoice.Order, "Çekilin! Herkes kapıya."), (source.Current.Radio.Last().Voice, source.Current.Radio.Last().Text), "onaylanan geri çekilme");
                Assert.AreEqual("lost", B.Phase);
                var home = RadioHandoff.Line;
                Assert.IsNotNull(home);
                Assert.AreEqual((Head(first), "Olmadı. Dönüyoruz."), (home.Head, home.Text), "kimse kapıdan çıkmadı: ayaktaki ilk kişi konuşur");
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Telsizin kancaları Core'a dokunmaz: veri kaynağıyla oynanan tahta ve kayıt, aynı hamlelerin saf Core ikiziyle aynıdır.</summary>
        [Test]
        public void Source_LeavesTheCoreRecordUnchanged()
        {
            var source = Source(out var go, out var sim, 79);
            try
            {
                var twin = FacilityDeskKit.New(79); FacilityDeskKit.StartFirst(twin);
                var T = new FacilityRaidSession(twin, null).Open();
                var B = source.State;
                Assert.AreEqual(Baskin.Signature(T), Baskin.Signature(B), "aynı tohum, aynı tahta");
                for (int round = 0; round < 2 && B.Phase == "player"; round++)
                {
                    foreach (var u in FacilityDeskKit.Standing(B).Where(v => Baskin.CanMove(B, v)).ToList())
                    {
                        var to = Step(B, u);
                        source.Select(Letter(u)); source.Move(new Vector2Int(to.X, to.Y));
                        Assert.IsTrue(Baskin.DoMove(T, u.Id, to.X, to.Y), "ikizde de yürür");
                        if (round == 0) { source.Undo(); Assert.IsTrue(Baskin.Undo(T)); source.Select(Letter(u)); source.Move(new Vector2Int(to.X, to.Y)); Assert.IsTrue(Baskin.DoMove(T, u.Id, to.X, to.Y)); }
                        if (B.Phase != "player") break;
                    }
                    if (B.Phase != "player") break;
                    Assert.IsTrue(Baskin.EndTurn(B)); Assert.IsTrue(Baskin.EndTurn(T)); Republish(source);
                    Assert.AreEqual(Baskin.Signature(T), Baskin.Signature(B), "tur " + round);
                }
                Assert.AreEqual(Baskin.Signature(T), Baskin.Signature(B));
                Assert.AreEqual(twin.S.Rng.State, sim.S.Rng.State, "simülasyonun rastgeleliği");
                Assert.AreEqual(JsonUtility.ToJson(twin.Record), JsonUtility.ToJson(sim.Record), "kayıt");
                Assert.IsNotEmpty(source.Current.Radio, "telsiz konuştu");
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ---------- Prefab ve görünüm ----------

        [Test]
        public void Caption_LetsClicksThrough_AndSitsBottomCentre()
        {
            var root = PrefabUtility.LoadPrefabContents(CaptionPath);
            try
            {
                var group = root.GetComponent<CanvasGroup>();
                Assert.AreEqual((false, false), (group.interactable, group.blocksRaycasts), "kutu tıklamayı ve sürüklemeyi geçirir");
                Assert.IsEmpty(root.GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget).Select(g => g.name), "hiçbir çizim ışın hedefi değil");
                Assert.IsNull(root.GetComponentInChildren<Canvas>(true), "kendi tuvali yok (HUD'un sırasında çizilir)");
                Assert.IsNull(root.GetComponentInChildren<GraphicRaycaster>(true));
                var view = root.GetComponent<RadioCaptionView>();
                var box = view.Box;
                Assert.AreEqual((new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 16), 104f), (box.anchorMin, box.anchorMax, box.pivot, box.anchoredPosition, box.sizeDelta.y));
                foreach (var t in new[] { view.Head, view.Text, view.Hit })
                {
                    Assert.AreEqual((TextAlignmentOptions.BaselineLeft, TextWrappingModes.NoWrap, false, false), (t.alignment, t.textWrappingMode, t.richText, t.raycastTarget), t.name);
                    Assert.AreEqual((new Vector2(0, 1), new Vector2(0, .5f)), (t.rectTransform.anchorMin, t.rectTransform.pivot), t.name);
                }
                Assert.AreEqual((20f, 12f, new Vector2(40, -34)), (view.Head.fontSize, view.Head.characterSpacing, view.Head.rectTransform.anchoredPosition), "başlık: Plex Mono 20, aralık 2,4");
                Assert.AreEqual(new Vector2(40, -81), view.Text.rectTransform.anchoredPosition);
                var wave = (RectTransform)view.Wave.transform;
                Assert.AreEqual((new Vector2(1, 1), new Vector2(-36, -28), new Vector2(132, 36)), (wave.anchorMin, wave.anchoredPosition, wave.sizeDelta));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            var hud = PrefabUtility.LoadPrefabContents(HudPath);
            try
            {
                var view = hud.GetComponent<RaidHudView>();
                Assert.IsNotNull(view.Radio, "HUD kutuyu tanır");
                Assert.AreEqual(hud.transform, view.Radio.transform.parent, "köşelerin grubunda değil (baskın bitince de satır süresini doldurur)");
            }
            finally { PrefabUtility.UnloadPrefabContents(hud); }
        }

        /// <summary>raid_tokens.json › hud.ek5.radio ile RaidTheme.asset aynı (FillRaid ile dolduruldu).</summary>
        [Test]
        public void Tokens_MatchTheAsset()
        {
            var json = JObject.Parse(File.ReadAllText("Assets/Corrigible/Desk/Data/Sade/raid_tokens.json"));
            var radio = (JObject)json["hud"]["ek5"]["radio"];
            var theme = AssetDatabase.LoadAssetAtPath<RaidTheme>("Assets/Corrigible/Desk/Resources/RaidTheme.asset");
            int checkedCount = 0;
            void Walk(JToken t, string key)
            {
                if (t is JObject o) { foreach (var p in o.Properties()) if (p.Name != "_") Walk(p.Value, key + "." + p.Name); return; }
                if (t is JArray a) { for (int i = 0; i < a.Count; i++) Walk(a[i], key + "[" + i + "]"); return; }
                if (t.Type == JTokenType.String && ((string)t).StartsWith("#"))
                {
                    Assert.IsTrue(ColorUtility.TryParseHtmlString((string)t, out var c), key);
                    var got = theme.Get(key);
                    Assert.AreEqual(c.r, got.r, .002f, key); Assert.AreEqual(c.g, got.g, .002f, key); Assert.AreEqual(c.b, got.b, .002f, key); Assert.AreEqual(c.a, got.a, .002f, key);
                }
                else if (t.Type == JTokenType.Boolean) Assert.AreEqual((bool)t, theme.Bool(key, !(bool)t), key);
                else if (t.Type == JTokenType.Integer || t.Type == JTokenType.Float) Assert.AreEqual((float)t, theme.Number(key, float.NaN), 1e-4f, key);
                else return;
                checkedCount++;
            }
            Walk(radio, "hud.ek5.radio");
            Assert.Greater(checkedCount, 40, "dal okundu");
            var times = RadioCaptionView.Times(theme);
            Assert.AreEqual((.126f, .18f, .9f, .7f), (times.FadeIn, times.FadeOut, times.OrderLeast, times.MachineLeast), "kutunun süreleri temadan");
        }

        /// <summary>HUD'da kutu: emrin satırı yazılır, eni yazıya göre (600–1060); makinenin vuruşu yeri baştan ayrılmış kutuya gelir; en uzun
        /// İngilizce satır en az 24 px'le sığar; duraklatınca donar.</summary>
        [Test]
        public void Caption_WritesTheLine_FitsTheLongest_AndFreezesOnPause()
        {
            var canvas = new GameObject("Telsiz tuvali", typeof(Canvas));
            try
            {
                var screen = (RectTransform)new GameObject("Ekran", typeof(RectTransform)).transform; screen.SetParent(canvas.transform, false); screen.sizeDelta = new Vector2(1920, 1080);
                var hud = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(HudPath), screen, false).GetComponent<RaidHudView>();
                var view = hud.Radio;
                var lines = new List<RadioLine> { RaidRadioText.Move("Nell", "G6", false, false) };
                view.Render(lines, false); view.Step(.3f);
                Assert.AreEqual(1f, view.Group.alpha, .001f, "kutu açıldı");
                Assert.AreEqual(("KOMUTA   /   GİDEN", "Nell, G6’ya geç."), (view.Head.text, view.Text.text));
                Assert.AreEqual(600f, view.Box.sizeDelta.x, .01f, "kısa satırda en az en");
                Assert.AreEqual(ColorUtility.ToHtmlStringRGB(RaidTheme.Active.Get("hud.ek5.radio.order")), ColorUtility.ToHtmlStringRGB(view.Head.color));

                var machine = RaidRadioText.Machine(1, "ROBOT", "vuruş", "İSTASYON C1", false);
                lines.Add(machine); view.Render(lines, true); view.Step(.02f);
                float width = view.Box.sizeDelta.x;
                Assert.IsFalse(view.Hit.gameObject.activeSelf, "vuruş henüz gelmedi");
                machine.Hit = RaidRadioText.Hit(2); view.Step(.02f);
                Assert.AreEqual((true, "−2"), (view.Hit.gameObject.activeSelf, view.Hit.text), "vuruş darbeyle gelir");
                Assert.AreEqual(width, view.Box.sizeDelta.x, .01f, "vuruş gelince kutu genişlemez");
                Assert.Greater(view.Hit.rectTransform.anchoredPosition.x, view.Text.rectTransform.anchoredPosition.x + view.Text.GetPreferredValues(view.Text.text).x, "vuruş yazının sağında");

                view.Paused = true; float age = view.Queue.Age;
                typeof(RadioCaptionView).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);
                Assert.AreEqual(age, view.Queue.Age, "duraklatınca donar");
                view.Paused = false;

                DeskLoc.Instance.SetLanguage(DeskLang.En);
                RaidRadioText.Reset();
                var all = AllLines().ToList();
                var longest = all.Where(l => l.Voice != RadioVoice.Machine).OrderByDescending(l => l.Text.Length).Take(4)
                    .Concat(all.Where(l => l.Voice == RadioVoice.Machine).OrderByDescending(l => l.Text.Length).Take(2)).ToList();
                foreach (var line in longest)
                {
                    view.Clear(); view.Say(line); view.Step(.02f);
                    Assert.GreaterOrEqual(view.Text.fontSize, 24f, line.Text);
                    Assert.LessOrEqual(view.Box.sizeDelta.x, 1060.01f, line.Text);
                    Assert.LessOrEqual(view.Text.rectTransform.anchoredPosition.x + view.Text.GetPreferredValues(line.Text).x, view.Box.sizeDelta.x - 42 + .5f, "sağ boşluk: " + line.Text);
                }
            }
            finally { Object.DestroyImmediate(canvas); }
        }
    }
}
