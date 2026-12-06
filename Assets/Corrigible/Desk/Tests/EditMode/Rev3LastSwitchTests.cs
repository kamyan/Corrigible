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

        // ---------------------------------------------------------------- Ek 4 · E4 4b · görünüş (LastSwitchLook)

        const string SalterMats = "Assets/Corrigible/Desk/Art/Rev6/Ek4/Salter/Materials/";

        static LastSwitchLook.Look LookOf(Simulation sim, ShiftPhase phase, bool stamping = false)
            => LastSwitchLook.Resolve(LastSwitchViewBuilder.LookInputs(sim, phase, stamping));

        static void AreLook(LastSwitchLook.Band band, LastSwitchLook.Seal seal, LastSwitchLook.Lamp lamp, bool padlock, LastSwitchLook.Look actual, string what)
        {
            Assert.AreEqual(band, actual.Band, what + ": bant");
            Assert.AreEqual(seal, actual.Seal, what + ": mühür");
            Assert.AreEqual(lamp, actual.Lamp, what + ": lamba");
            Assert.AreEqual(padlock, actual.Padlock, what + ": asma kilit");
        }

        /// <summary>
        /// Ek 4 · E4 4b: <see cref="LastSwitchViewBuilder.DecisionPending"/>, <see cref="Simulation.LastSwitchCheck"/>'in on iki bölgeden sonraki
        /// iki yüklemiyle (kuşatma, sunucu ödülü) aynı: bekleyen ödül ve vadesi gelmemiş kuşatma (<c>SiegeDecisionDue</c> false) için doğru, ikisi
        /// yokken yanlış; metne bakmaz (TR ve EN).
        /// </summary>
        [Test]
        public void DecisionPending_MatchesLastSwitchCheck([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            Assert.IsFalse(LastSwitchViewBuilder.DecisionPending(null), "simülasyon yok");
            var sim = K.New();
            FreeAll(sim);
            Assert.IsNull(sim.LastSwitchCheck(), "12/12, karar yok: çekilebilir");
            Assert.IsFalse(LastSwitchViewBuilder.DecisionPending(sim));

            var all = sim.S.Liberation.Regions;
            sim.Facility.PendingReward = all[all.Count - 1].Id;
            Assert.IsTrue(LastSwitchViewBuilder.DecisionPending(sim), "bekleyen sunucu ödülü");
            Assert.AreEqual(Loc.T("Önce sunucu ödülünü seç: tarif ya da kazanım."), sim.LastSwitchCheck());
            sim.Facility.PendingReward = "";

            Assume.That(sim.DefenseOn, "savunma açık (Balance.facilityDefenseEnabled)");
            var reg = all[0];
            sim.Facility.Sieges.Add(new FacilitySiegeEntry { Sector = reg.Sectors[0].Id, Region = reg.Id, Day = sim.S.Day, Due = sim.S.Day + 1 });
            Assert.IsFalse(sim.SiegeDecisionDue, "kurulum: kuşatmanın vadesi gelmedi");
            Assert.IsTrue(LastSwitchViewBuilder.DecisionPending(sim), "vadesi gelmemiş kuşatma da bekleyen karar");
            Assert.AreEqual(Loc.T("Önce karşı saldırıya karar ver: savun ya da bırak."), sim.LastSwitchCheck());
            sim.Facility.PendingReward = all[all.Count - 1].Id;
            Assert.AreEqual(Loc.T("Önce karşı saldırıya karar ver: savun ya da bırak."), sim.LastSwitchCheck(), "kuşatma ödülden önce (aynı sıra)");
            Assert.IsTrue(LastSwitchViewBuilder.DecisionPending(sim));
            sim.Facility.PendingReward = "";
            sim.Facility.Sieges.RemoveAt(sim.Facility.Sieges.Count - 1);
            Assert.IsFalse(LastSwitchViewBuilder.DecisionPending(sim));
            Assert.IsNull(sim.LastSwitchCheck());
        }

        /// <summary>
        /// Ek 4 · E4 4b (E4_plan §5 tablosu): sim durumundan son şalterin görünüşü (bant, mühür, lamba, asma kilit), satırlar öncelik sırasıyla
        /// (ilk tutan kazanır): final &gt; on iki bölge özgür değil &gt; bekleyen karar &gt; sunum kilidi &gt; çekilebilir (evre: kapak, kol, damga).
        /// TR ve EN aynı (metin karşılaştırılmaz). Bekleyen ödül ve vadesi gelmemiş kuşatma birer durum; KLSP (12/12 + bekleyen karar) "&lt; 12/12"
        /// satırına eşit. Bileşende kapak kalkık, kol inik ve damgada bandın renderer'ı çizilmez. Kayıttan yükleme: görünüş yalnız sim'den türer;
        /// kayıtlı (mühürlü) hâldeki yeni bileşen finalin görünüşüne oturur (kolun final duruşu <c>Rev3ShiftSwitchTests</c>'te).
        /// </summary>
        [Test]
        public void LastSwitchLook_StatesFromSim([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            const LastSwitchLook.Band BOn = LastSwitchLook.Band.On, BNone = LastSwitchLook.Band.None, BFallen = LastSwitchLook.Band.Fallen;
            const LastSwitchLook.Seal SIntact = LastSwitchLook.Seal.Intact, SCut = LastSwitchLook.Seal.Cut, SNone = LastSwitchLook.Seal.None;
            const LastSwitchLook.Lamp LOff = LastSwitchLook.Lamp.Off, LAmber = LastSwitchLook.Lamp.Amber, LRed = LastSwitchLook.Lamp.Red;
            var theme = SiginakTheme.Active;
            Assume.That(theme != null, "SiginakTheme");
            bool padlock = theme.Bool("lastSwitch.plate.padlockInFinal", true);

            AreLook(BOn, SIntact, LOff, false, LookOf(null, ShiftPhase.Locked), "simülasyon yok (eski oda yolu)");
            var sim = K.New();
            var sealedLook = LookOf(sim, ShiftPhase.Locked);
            AreLook(BOn, SIntact, LOff, false, sealedLook, "0/12");
            var all = sim.S.Liberation.Regions;
            foreach (var r in all.Take(all.Count - 1)) foreach (var s in r.Sectors) s.Captured = true;
            AreLook(BOn, SIntact, LOff, false, LookOf(sim, ShiftPhase.Locked), "11/12");
            sim.Facility.PendingReward = all[all.Count - 1].Id;
            AreLook(BOn, SIntact, LOff, false, LookOf(sim, ShiftPhase.Locked), "11/12 + bekleyen ödül");
            sim.Facility.PendingReward = "";

            FreeAll(sim);
            sim.Facility.PendingReward = all[all.Count - 1].Id;
            var klsp = LookOf(sim, ShiftPhase.Locked);
            AreLook(BOn, SIntact, LOff, false, klsp, "12/12 + bekleyen ödül (KLSP)");
            Assert.AreEqual(sealedLook.ToString(), klsp.ToString(), "KLSP = mühürlü satırı");
            Assert.AreEqual(Loc.T("mühürlü"), LastSwitchViewBuilder.Lock(sim, Ui()).plate, "plaka da mühürlü");
            AreLook(BOn, SIntact, LOff, false, LookOf(sim, ShiftPhase.Ready), "bekleyen karar evreden önce");
            sim.Facility.PendingReward = "";

            Assume.That(sim.DefenseOn, "savunma açık");
            var reg = all[0];
            sim.Facility.Sieges.Add(new FacilitySiegeEntry { Sector = reg.Sectors[0].Id, Region = reg.Id, Day = sim.S.Day, Due = sim.S.Day + 1 });
            Assert.IsFalse(sim.SiegeDecisionDue, "kurulum: kuşatmanın vadesi gelmedi");
            AreLook(BOn, SIntact, LOff, false, LookOf(sim, ShiftPhase.Locked), "12/12 + vadesi gelmemiş kuşatma");
            sim.Facility.Sieges.RemoveAt(sim.Facility.Sieges.Count - 1);

            Assert.IsNotNull(LastSwitchViewBuilder.Lock(sim, Ui(tutorial: true)).plate, "kurulum: rehber kilidi");
            AreLook(BNone, SCut, LOff, false, LookOf(sim, ShiftPhase.Locked), "12/12 + sunum kilidi");
            Assert.IsNull(LastSwitchViewBuilder.Lock(sim, Ui()).plate, "kurulum: çekilebilir");
            AreLook(BFallen, SCut, LAmber, false, LookOf(sim, ShiftPhase.Ready), "çekilebilir");
            AreLook(BNone, SCut, LAmber, false, LookOf(sim, ShiftPhase.CoverUp), "kapak kalkık");
            AreLook(BNone, SCut, LAmber, false, LookOf(sim, ShiftPhase.Waiting), "kol inik");
            AreLook(BNone, SCut, LAmber, false, LookOf(sim, ShiftPhase.Rejecting), "ret");
            AreLook(BNone, SCut, LRed, false, LookOf(sim, ShiftPhase.Waiting, true), "damga");

            var off = AssetDatabase.LoadAssetAtPath<Material>(SalterMats + "e4_salter_lamba_sonuk.mat");
            var amber = AssetDatabase.LoadAssetAtPath<Material>(SalterMats + "e4_salter_lamba_amber.mat");
            var red = AssetDatabase.LoadAssetAtPath<Material>(SalterMats + "e4_salter_lamba_kirmizi.mat");
            Assert.IsNotNull(off); Assert.IsNotNull(amber); Assert.IsNotNull(red);
            var roots = new System.Collections.Generic.List<GameObject>();
            LastSwitchLook Build(out GameObject band, out GameObject fallen, out GameObject seal, out GameObject cut, out GameObject lockObj, out MeshRenderer glass, out Light light)
            {
                var root = new GameObject("look test");
                roots.Add(root);
                GameObject Part(string n) { var p = new GameObject(n); p.transform.SetParent(root.transform, false); p.AddComponent<MeshRenderer>(); return p; }
                band = Part("bant"); fallen = Part("düşmüş bant"); seal = Part("mühür"); cut = Part("kesik mühür"); lockObj = Part("asma kilit");
                glass = Part("lamba camı").GetComponent<MeshRenderer>();
                glass.sharedMaterial = off;
                light = new GameObject("lamba ışığı").AddComponent<Light>();
                light.transform.SetParent(root.transform, false);
                light.enabled = false;
                // prefab'ın kayıtlı hâli: mühürlü
                fallen.SetActive(false); cut.SetActive(false); lockObj.SetActive(false);
                var look = root.AddComponent<LastSwitchLook>();
                look.Configure(new[] { band }, new[] { fallen }, new[] { seal }, new[] { cut }, lockObj, glass, off, amber, red, light);
                return look;
            }
            try
            {
                var l = Build(out var b, out var f, out var s, out var c, out var p, out var g, out var li);
                foreach (var (phase, stamping, what) in new[] { (ShiftPhase.CoverUp, false, "kapak kalkık"), (ShiftPhase.Waiting, false, "kol inik"), (ShiftPhase.Waiting, true, "damga") })
                {
                    l.Show(LastSwitchViewBuilder.LookInputs(sim, phase, stamping));
                    Assert.IsFalse(b.activeInHierarchy && b.GetComponent<Renderer>().enabled, what + ": bandın renderer'ı çizilmez");
                    Assert.IsFalse(f.activeInHierarchy, what + ": düşmüş bant yok");
                    Assert.IsFalse(s.activeSelf, what + ": sağlam mühür yok");
                    Assert.IsTrue(c.activeSelf, what + ": kesik mühür");
                    Assert.AreSame(stamping ? red : amber, g.sharedMaterial, what + ": lamba camı");
                    Assert.IsTrue(li.enabled, what + ": lambanın ışığı yanar");
                    Assert.AreEqual(theme.ColorOf(stamping ? "lastSwitch.lamp.red" : "lastSwitch.lamp.amber"), li.color, what + ": ışığın rengi");
                }
                l.Show(LastSwitchViewBuilder.LookInputs(sim, ShiftPhase.Ready, false));
                Assert.IsTrue(f.activeSelf, "çekilebilir: bant düşmüş");
                Assert.IsFalse(b.activeSelf);
                sim.Facility.PendingReward = all[all.Count - 1].Id;
                l.Show(LastSwitchViewBuilder.LookInputs(sim, ShiftPhase.Locked, false));
                Assert.IsTrue(b.activeSelf && s.activeSelf, "KLSP: bant ve mühür takılı");
                Assert.IsFalse(f.activeSelf || c.activeSelf || p.activeSelf);
                Assert.AreSame(off, g.sharedMaterial, "KLSP: lamba sönük");
                Assert.IsFalse(li.enabled, "KLSP: ışık kapalı");
                sim.Facility.PendingReward = "";

                Assert.IsTrue(sim.PullLastSwitch().Ok, "kurulum: şalter çekilir");
                Assert.IsTrue(sim.MarsOpen);
                AreLook(BNone, SNone, LRed, padlock, LookOf(sim, ShiftPhase.Locked), "final");
                AreLook(BNone, SNone, LRed, padlock, LookOf(sim, ShiftPhase.Ready), "final evreden önce");
                // kayıttan yükleme: kayıtlı hâldeki yeni bileşen yalnız sim'den finalin görünüşüne oturur
                var fresh = Build(out var b2, out var f2, out var s2, out var c2, out var p2, out var g2, out var li2);
                fresh.Show(LastSwitchViewBuilder.LookInputs(sim, ShiftPhase.Locked, false));
                Assert.IsFalse(b2.activeSelf || f2.activeSelf || s2.activeSelf || c2.activeSelf, "final: bant ve mühür yok");
                Assert.AreEqual(padlock, p2.activeSelf, "final: asma kilit");
                Assert.AreSame(red, g2.sharedMaterial, "final: lamba kırmızı");
                Assert.IsTrue(li2.enabled);
                Assert.AreEqual(fresh.Current.ToString(), LookOf(sim, ShiftPhase.Locked).ToString());
            }
            finally { foreach (var r in roots) Object.DestroyImmediate(r); }
        }

        /// <summary>
        /// Ek 4 · E4 4b, adım 4 düzeltmesi (doğrulayıcı bulgu 5): gerçek kayıttan yükleme. FR3'ün gerçek komutlarıyla 12/12 ve ödül seçilmiş
        /// (<see cref="Corrigible.Desk.EditorTools.Ek4Fixtures.KLSa"/>; çekilebilir, amber), sonra <c>PullLastSwitch</c>; kayıt JSON'a yazılıp
        /// okunur ve <see cref="Replay.Restore"/> ile yeniden oynatılır. Geri gelen simülasyonda final açık; son şalterin görünüşü (bant, mühür,
        /// lamba, asma kilit) ve köprünün final duruşu girdisi (<c>HasSwitch &amp;&amp; MarsOpen</c>) kaydedilen oyununkiyle aynı.
        /// </summary>
        [Test, Category("Uzun")]
        public void LastSwitchLook_FinalSurvivesSaveAndReplay()
        {
            var theme = SiginakTheme.Active;
            Assume.That(theme != null, "SiginakTheme");
            bool padlock = theme.Bool("lastSwitch.plate.padlockInFinal", true);
            var sim = Corrigible.Desk.EditorTools.Ek4Fixtures.KLSa().Sim;
            AreLook(LastSwitchLook.Band.Fallen, LastSwitchLook.Seal.Cut, LastSwitchLook.Lamp.Amber, false, LookOf(sim, ShiftPhase.Ready), "KLSa: çekilebilir");
            Assert.IsTrue(sim.PullLastSwitch().Ok, "son şalter çekilir (gerçek komut)");
            Assert.IsTrue(sim.MarsOpen);
            Assert.AreEqual(1, sim.Record.commands.Count(c => c.kind == "last_switch"));
            sim.Record.day = sim.S.Day;
            var restored = Replay.Restore(JsonUtility.FromJson<GameRecord>(JsonUtility.ToJson(sim.Record)));
            Assert.AreEqual(0, restored.ReplayFailures, "kayıt aynen oynar");
            Assert.IsTrue(restored.MarsOpen, "kayıttan devamda final açık");
            foreach (var phase in new[] { ShiftPhase.Locked, ShiftPhase.Ready })
            {
                var saved = LookOf(sim, phase);
                var loaded = LookOf(restored, phase);
                Assert.AreEqual(saved.ToString(), loaded.ToString(), "görünüş kayıttan aynen gelir (" + phase + ")");
                AreLook(LastSwitchLook.Band.None, LastSwitchLook.Seal.None, LastSwitchLook.Lamp.Red, padlock, loaded, "kayıttan final (" + phase + ")");
            }
            Assert.IsTrue(LastSwitchViewBuilder.HasSwitch(restored) && restored.MarsOpen, "SiginakLastSwitch.ShowLook'un SetFinal girdisi kayıttan da doğru");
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
