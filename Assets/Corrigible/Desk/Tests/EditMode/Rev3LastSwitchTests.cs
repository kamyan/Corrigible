using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using K = Corrigible.Desk.Tests.KosDeskKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// KOS aşama 6 (sunum · son şalter), Mars finali (Docs/MARS-FINALI-TASARIMI.md §2): kilidin öncelik sırası ("mühürlü · n/12 bölge",
    /// final sürerken kanat ve İFŞA), açık şalterin satırı, BAĞLANTI EMRİ kâğıdı (TR/EN), plakanın kısa metinleri ve paylaşılan
    /// <see cref="ShiftSwitch"/>'in token öneki (masa şalteri ve dolap kolu değişmez). Saf okuma: kilit ve kâğıt komut yazmaz, RNG çekmez.
    /// </summary>
    public sealed class Rev3LastSwitchTests
    {
        const string TurkishOnly = "çğıöşüÇĞİÖŞÜ";

        [SetUp] public void Turkish() => DeskLoc.Instance.SetLanguage(DeskLang.Tr);
        [TearDown] public void Back() => DeskLoc.Instance.SetLanguage(DeskLang.Tr);

        static LastSwitchViewBuilder.LockInputs Ui(bool raid = false, bool tutorial = false, bool story = false, bool busy = false)
            => new LastSwitchViewBuilder.LockInputs { RaidLoaded = raid, Tutorial = tutorial, Story = story, DeskBusy = busy };

        /// <summary>Hata ayıklama kurulumu: on iki bölgenin bütün sektörleri geri alınmış (komut değil, kayda girmez).</summary>
        static void FreeAll(Simulation sim)
        {
            foreach (var r in sim.S.Liberation.Regions) foreach (var s in r.Sectors) s.Captured = true;
            Assert.IsTrue(sim.AllRegionsFree, "kurulum: on iki bölge özgür");
        }

        static int Free(Simulation sim) => sim.S.Liberation.Regions.Count(r => r.Completed);

        [Test]
        public void Lock_PriorityOrder_SealedUntilTwelveRegions()
        {
            var sim = K.New();
            var (plate, line) = LastSwitchViewBuilder.Lock(sim, Ui());
            int total = sim.S.Liberation.Regions.Count;
            Assert.AreEqual(GameData.Regions.Length, total);
            Assert.AreEqual(Loc.F("mühürlü · {0}/{1} bölge", Free(sim), total), plate, "Core gerekçesi: özgür bölge sayısı");
            Assert.AreEqual(sim.LastSwitchCheck(), line);
            Assert.AreEqual(Loc.F("Şalter mühürlü: on iki bölge özgür olunca açılır ({0}/{1}).", Free(sim), total), line);
            Assert.AreEqual(Loc.T("masa meşgul"), LastSwitchViewBuilder.Lock(sim, Ui(busy: true)).plate, "masa meşgul Core gerekçesinden önce");
            Assert.AreEqual(Loc.T("belge açık"), LastSwitchViewBuilder.Lock(sim, Ui(story: true, busy: true)).plate);
            Assert.AreEqual(Loc.T("mühürlü · rehber"), LastSwitchViewBuilder.Lock(sim, Ui(tutorial: true, story: true, busy: true)).plate);
            Assert.AreEqual(Loc.T("Rehber bitene kadar son şalter mühürlü."), LastSwitchViewBuilder.Lock(sim, Ui(tutorial: true)).line);
            Assert.AreEqual(Loc.T("baskın sürüyor"), LastSwitchViewBuilder.Lock(sim, Ui(raid: true, tutorial: true, story: true, busy: true)).plate);
            Assert.AreEqual(Loc.T("Baskın sürüyor: son şalter çekilemez."), LastSwitchViewBuilder.Lock(sim, Ui(raid: true)).line);

            // Vardiya şalteri açmaz (alt sınır yok): on bir bölge özgürken de mühürlü, sayı plakada
            K.CloseTo(sim, 6);
            var all = sim.S.Liberation.Regions;
            foreach (var r in all.Take(all.Count - 1)) foreach (var s in r.Sectors) s.Captured = true;
            Assert.AreEqual(Loc.F("mühürlü · {0}/{1} bölge", total - 1, total), LastSwitchViewBuilder.Lock(sim, Ui()).plate, "11/12 hâlâ mühürlü");
            FreeAll(sim);
            Assert.IsNull(LastSwitchViewBuilder.Lock(sim, Ui()).plate, "12/12 açık");
            Assert.IsNull(LastSwitchViewBuilder.Lock(sim, Ui()).line);
            Assert.AreEqual(Loc.T("mühürlü · rehber"), LastSwitchViewBuilder.Lock(sim, Ui(tutorial: true)).plate, "rehber sürerken 12/12'de de mühürlü");

            // Seçilmemiş sunucu ödülü Core'un gerekçesidir: bölge sayısı değil, düz "mühürlü"
            sim.Facility.PendingReward = all[all.Count - 1].Id;
            var reward = LastSwitchViewBuilder.Lock(sim, Ui());
            Assert.AreEqual(Loc.T("mühürlü"), reward.plate);
            Assert.AreEqual(Loc.T("Önce sunucu ödülünü seç: tarif ya da kazanım."), reward.line);
            sim.Facility.PendingReward = "";

            // Açık olay, basılmış fiş engel değildir (K6)
            sim.ShelterEvents.Pending = new ShelterEventInstance { Kind = "anma", OpenedShift = sim.S.Day, PersonId = sim.Board.People.First(p => p.Alive).Id };
            Assert.IsNull(LastSwitchViewBuilder.Lock(sim, Ui()).plate, "açık olay engel değil");
            sim.ShelterEvents.Pending = null;
            Assert.IsTrue(sim.PrintShift().Ok);
            Assert.IsNull(LastSwitchViewBuilder.Lock(sim, Ui()).plate, "basılmış fiş engel değil");

            sim.S.Ending = "silme";
            Assert.AreEqual(Loc.T("harekât bitti"), LastSwitchViewBuilder.Lock(sim, Ui(raid: true)).plate, "harekât bitti en önce");
            Assert.AreEqual(Loc.T("Harekât bitti."), LastSwitchViewBuilder.Lock(sim, Ui(raid: true)).line);
            Assert.AreEqual(Loc.T("harekât bitti"), LastSwitchViewBuilder.Lock(null, Ui()).plate, "simülasyon yokken");
        }

        /// <summary>
        /// Şalter çekilince oyun bitmez; final sürerken kilit kanadı ve İFŞA'yı yazar ("kanat 1/3 · İFŞA 2/6"), rehberden ve masadan önce
        /// gelir, baskın ondan önce. Olaylar kapalıyken (eşik yok) yalnız kanat.
        /// </summary>
        [Test]
        public void Lock_WhileFinal_WingAndExposure([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = K.New();
            FreeAll(sim);
            K.Expose(sim, "iz", 2);
            Assert.IsTrue(sim.PullLastSwitch().Ok);
            Assert.IsNull(sim.S.Ending, "son şalter oyunu bitirmez");
            Assert.IsTrue(sim.MarsOpen);
            Assert.AreEqual(Loc.T("Son şalter çekildi: final sürüyor."), sim.LastSwitchCheck());

            var (plate, line) = LastSwitchViewBuilder.Lock(sim, Ui());
            Assert.AreEqual(Loc.F("kanat {0}/3 · İFŞA {1}/{2}", 1, 2, sim.B.exposureThreshold), plate);
            Assert.AreEqual(LastSwitchViewBuilder.FinalPlate(sim), plate);
            Assert.AreEqual(Loc.F("Hat açık: her vardiya İFŞA {0} artar. Mars'ta {1} kanat kaldı.", sim.B.finalExposurePerShift, 3), line);
            Assert.AreEqual(LastSwitchViewBuilder.FinalLine(sim), line);
            Assert.AreEqual(plate, LastSwitchViewBuilder.Lock(sim, Ui(tutorial: true, story: true, busy: true)).plate, "final rehberden ve masadan önce");
            Assert.AreEqual(Loc.T("baskın sürüyor"), LastSwitchViewBuilder.Lock(sim, Ui(raid: true)).plate, "baskın finalden önce");

            // İkinci kanat: ilk kanat alındı
            sim.S.Liberation.Mars.Sectors[0].Captured = true;
            Assert.AreEqual(Loc.F("kanat {0}/3 · İFŞA {1}/{2}", 2, 2, sim.B.exposureThreshold), LastSwitchViewBuilder.Lock(sim, Ui()).plate);
            Assert.AreEqual(Loc.F("Hat açık: her vardiya İFŞA {0} artar. Mars'ta {1} kanat kaldı.", sim.B.finalExposurePerShift, 2), LastSwitchViewBuilder.Lock(sim, Ui()).line);
            sim.S.Liberation.Mars.Sectors[1].Captured = true;
            Assert.AreEqual(Loc.F("kanat {0}/3 · İFŞA {1}/{2}", 3, 2, sim.B.exposureThreshold), LastSwitchViewBuilder.Lock(sim, Ui()).plate, "çekirdek kanadı");

            // Eşik kapalı: İFŞA yazılmaz
            int threshold = sim.B.exposureThreshold;
            sim.B.exposureThreshold = 0;
            Assert.AreEqual(Loc.F("kanat {0}/3", 3), LastSwitchViewBuilder.FinalPlate(sim));
            sim.B.exposureThreshold = threshold;

            if (lang == DeskLang.En)
                foreach (var s in new[] { plate, line })
                    Assert.IsFalse(s.Any(c => TurkishOnly.IndexOf(c) >= 0), "İngilizcede Türkçe harf: " + s);
        }

        [Test]
        public void Lock_And_Order_ArePure()
        {
            var sim = K.New();
            FreeAll(sim);
            uint rng = sim.S.Rng.State;
            int commands = sim.Record.commands.Count;
            string board = JsonUtility.ToJson(sim.Board);
            LastSwitchViewBuilder.Lock(sim, Ui());
            LastSwitchViewBuilder.Variant(sim);
            LastSwitchViewBuilder.Order(sim);
            Assert.AreEqual(rng, sim.S.Rng.State);
            Assert.AreEqual(commands, sim.Record.commands.Count);
            Assert.AreEqual(board, JsonUtility.ToJson(sim.Board));

            // Şalterin damgası RNG çekmez; final sürerken okuyucular da saf
            Assert.IsTrue(sim.PullLastSwitch().Ok);
            Assert.AreEqual(rng, sim.S.Rng.State, "son şalter çekim yapmaz");
            Assert.AreEqual(commands + 1, sim.Record.commands.Count, "last_switch kayda yazılır");
            Assert.AreEqual("last_switch", sim.Record.commands[sim.Record.commands.Count - 1].kind);
            string mars = JsonUtility.ToJson(sim.S.Liberation.Mars);
            LastSwitchViewBuilder.Lock(sim, Ui());
            LastSwitchViewBuilder.FinalPlate(sim);
            LastSwitchViewBuilder.FinalLine(sim);
            Assert.AreEqual(rng, sim.S.Rng.State);
            Assert.AreEqual(commands + 1, sim.Record.commands.Count);
            Assert.AreEqual(mars, JsonUtility.ToJson(sim.S.Liberation.Mars));
        }

        /// <summary>Açık şalterin satırı tek çeşittir (çekilme ve tahliye kalktı): "açık · çek", geri alınmaz karar, kırmızı mürekkep.</summary>
        [Test]
        public void Variant_OpenSwitch_SingleLine([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = K.New();
            FreeAll(sim);
            var v = LastSwitchViewBuilder.Variant(sim);
            Assert.IsTrue(v.alarm, "geri alınmaz karar: kırmızı mürekkep");
            Assert.AreEqual(Loc.T("açık · çek"), v.plate);
            Assert.AreEqual(Loc.T("Mühür kırıldı: şalter kesilen son hattı açar. Bu karar geri alınmaz."), v.line);
            Assert.AreEqual(lang == DeskLang.En ? "open · pull" : "açık · çek", v.plate, "sabit beklenen");

            // Güven, konum ve kadro çeşidi değiştirmez (tahliye yok)
            sim.S.Trust = 1;
            sim.Shelter.Exposure = sim.B.exposureThreshold;
            K.Understaffed(sim, 2);
            Assert.AreEqual(v, LastSwitchViewBuilder.Variant(sim));
            foreach (var s in new[] { v.plate, v.line })
            {
                StringAssert.DoesNotContain("Mars", s, "Mars'ın adı şalter çekilene kadar geçmez");
                StringAssert.DoesNotContain(GameData.Mars.Ai, s);
            }
        }

        [Test]
        public void Order_LinkOrder_TrEn([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = K.New();
            FreeAll(sim);
            var down = sim.Board.People.First(p => p.Alive);
            down.Down = 2;
            var o = LastSwitchViewBuilder.Order(sim);
            Assert.AreEqual(Loc.T("BAĞLANTI EMRİ"), o.Title);
            Assert.AreEqual(lang == DeskLang.En ? "LINK ORDER" : "BAĞLANTI EMRİ", o.Title, "sabit beklenen (paylaşılan anahtar yakalansın)");
            Assert.AreEqual(lang == DeskLang.En ? "LINKED" : "BAĞLANDI", o.Received, "sabit beklenen");
            Assert.AreEqual(Loc.T("DAMGALA"), o.Action);
            Assert.AreEqual(Loc.T("Bu karar geri alınmaz."), o.Closing);
            Assert.AreEqual(Loc.T("Son şalter · kesilen son hattın açılması"), o.Re);
            Assert.IsTrue(o.NoDossier);
            Assert.IsFalse(o.HasSave);
            Assert.AreEqual(3, o.Paragraphs.Length, "emir belgesinde üç paragraf yuvası var");
            var regions = sim.S.Liberation.Regions;
            Assert.AreEqual(Loc.F("Kurtarılan: {0} bölge, {1} sektör. Şalter, YZ'lerin kesilen son hattını yeniden açar; hattın öbür ucundaki son YZ uyanır.",
                regions.Count, regions.Sum(r => r.CapturedCount)), o.Paragraphs[0]);
            StringAssert.StartsWith(Loc.F("İçeridekiler ({0}): {1}", sim.Board.People.Count(p => p.Alive), ""), o.Paragraphs[1]);
            StringAssert.Contains(Loc.F("{0} (sedyeyle)", down.Name), o.Paragraphs[1]);
            Assert.AreEqual(Loc.F("{0}\n{1}", Loc.F("Hat açıkken sığınak ağa bağlı kalır: her vardiya İFŞA {0} artar. Baskın yine telsiz ve ozalit paftayla oynanır.", sim.B.finalExposurePerShift),
                Loc.T("Damgalamadan vazgeç: Esc ya da sağ tık.")), o.Paragraphs[2], "hattın bedeli ve görünür vazgeçiş satırı");
            foreach (var s in new[] { o.Title, o.Re, o.Paragraphs[0], o.Paragraphs[2], o.Closing })
            {
                StringAssert.DoesNotContain("Mars", s, "Mars'ın adı şalter çekilene kadar geçmez");
                StringAssert.DoesNotContain(GameData.Mars.Ai, s);
            }
            if (lang == DeskLang.En)
                foreach (var s in new[] { o.Title, o.To, o.Re, o.Paragraphs[0], o.Paragraphs[2], o.Closing, o.SignOffice, o.Received, o.Action })
                    Assert.IsFalse(s.Any(c => TurkishOnly.IndexOf(c) >= 0), "İngilizcede Türkçe harf: " + s);
        }

        /// <summary>
        /// Gerekçe plakası: ilk satır şalterin adı (o anki dilde; İngilizcede oyunun adı "CORRIGIBLE" değil "LAST SWITCH"); kapak kalkıkken
        /// "BAĞLANTI · kolu indir", kol inikken "BAĞLANTI · damgala", hazırken açık şalterin satırı, kilitliyken kilidin kısa nedeni.
        /// </summary>
        [Test]
        public void Plate_NameLine_AndLinkWhileArmed([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var go = new GameObject("plate test");
            try
            {
                var l1 = new GameObject("l1").AddComponent<TMPro.TextMeshPro>(); l1.transform.SetParent(go.transform);
                var l2 = new GameObject("l2").AddComponent<TMPro.TextMeshPro>(); l2.transform.SetParent(go.transform);
                var plate = go.AddComponent<LastSwitchPlate>();
                plate.Configure(l2, null, l1);
                string open = Loc.T("açık · çek"), why = Loc.T("Mühür kırıldı: şalter kesilen son hattı açar. Bu karar geri alınmaz.");
                plate.Show(ShiftPhase.CoverUp, null, null, open, why, true);
                Assert.AreEqual(lang == DeskLang.En ? "LAST SWITCH" : "SON ŞALTER", l1.text);
                Assert.AreEqual(lang == DeskLang.En ? "LINK · pull the lever" : "BAĞLANTI · kolu indir", l2.text);
                Assert.AreEqual(why, plate.Line, "kapak kalkıkken üzerine gelme satırı açık şalterin satırı");
                plate.Show(ShiftPhase.Waiting, null, null, open, why, true);
                Assert.AreEqual(Loc.T("BAĞLANTI · damgala"), l2.text);
                Assert.AreEqual(lang == DeskLang.En ? "LINK · stamp" : "BAĞLANTI · damgala", l2.text);
                plate.Show(ShiftPhase.Ready, null, null, open, why, true);
                Assert.AreEqual(open, l2.text);
                string sealedPlate = Loc.F("mühürlü · {0}/{1} bölge", 7, 12), sealedLine = Loc.F("Şalter mühürlü: on iki bölge özgür olunca açılır ({0}/{1}).", 7, 12);
                plate.Show(ShiftPhase.Locked, sealedPlate, sealedLine, open, why, true);
                Assert.AreEqual(sealedPlate, l2.text);
                Assert.AreEqual(sealedLine, plate.Line);
                Assert.AreEqual(lang == DeskLang.En ? "sealed · 7/12 regions" : "mühürlü · 7/12 bölge", l2.text);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Names_TruncatesWithPlusN()
        {
            var names = Enumerable.Range(1, 12).Select(i => "Uzunadlıkişi " + i).ToList();
            string s = FinalReportBuilder.Names(names, 60);
            Assert.LessOrEqual(s.Length, 70);
            StringAssert.Contains("… +", s);
            Assert.AreEqual("—", FinalReportBuilder.Names(new string[0], 60));
            Assert.AreEqual("A, B", FinalReportBuilder.Names(new[] { "A", "B" }, 60));
        }

        [Test]
        public void ShiftSwitch_StateTokens_DefaultUnchanged_LastSwitchFromTokens()
        {
            var theme = SiginakTheme.Active;
            Assume.That(theme != null, "SiginakTheme");
            var go = new GameObject("switch test");
            try
            {
                var hinge = new GameObject("cover").transform; hinge.SetParent(go.transform);
                var lever = new GameObject("lever").transform; lever.SetParent(go.transform);
                var sw = go.AddComponent<ShiftSwitch>();
                sw.Configure(hinge, lever, null, null, null, null, null);
                sw.ConfigureShiftClose(null, true);
                Assert.AreEqual("shiftClose", sw.StateTokens, "varsayılan önek: masa şalteri ve dolap kolu bugünkü anahtarları okur");
                sw.Advance(0);
                Assert.AreEqual(theme.NumberOf("shiftClose.states.ready.lever", 35), sw.LeverDeg, 0.01f);

                var so = new SerializedObject(sw);
                so.FindProperty("stateTokens").stringValue = "lastSwitch";
                so.ApplyModifiedPropertiesWithoutUndo();
                Assert.AreEqual("lastSwitch", sw.StateTokens);
                sw.Press();
                sw.Advance(2);
                Assert.AreEqual(115, sw.CoverGoalDeg, 0.01f, "lastSwitch.states.cover.cover");
                sw.Press();
                sw.Advance(2);
                Assert.AreEqual(-55, sw.LeverGoalDeg, 0.01f, "lastSwitch.states.waiting.lever");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
