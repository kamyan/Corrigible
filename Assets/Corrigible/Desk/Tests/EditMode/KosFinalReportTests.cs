using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game;
using NUnit.Framework;
using UnityEngine;
using K = Corrigible.Desk.Tests.KosDeskKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// KOS aşama 6 (sunum · sonlar): son raporunun yeni sonları (düşüş, terk) ve zaferin tonları; ölçüt kutusu ve SİCİL; başarım
    /// eşlemesi; gizli bilginin yalnız son raporunda okunması (kaynak taraması ve son yokken kurucuların aynılığı). Mars finali
    /// (Docs/MARS-FINALI-TASARIMI.md): son şalter sonu değildir (ÇEKİLME ve TAHLİYE kalktı); zafer Mars'tan sonra gelince başlık Mars'ı anar.
    /// </summary>
    public sealed class KosFinalReportTests
    {
        [SetUp] public void Turkish() => DeskLoc.Instance.SetLanguage(DeskLang.Tr);
        [TearDown] public void Back() => DeskLoc.Instance.SetLanguage(DeskLang.Tr);

        static string Everything(FinalReportData d) => string.Join(" | ", new[] { d.Stamp, d.Reason, d.Headline, d.Sub, d.ToneLine, d.CriteriaTitle, d.CriteriaRule }
            .Concat(d.Indicators.SelectMany(i => new[] { i.Label, i.Value, i.Sub }))
            .Concat(d.Moments.Select(m => m.Text))
            .Concat(d.Criteria.SelectMany(c => new[] { c.Label, c.Value, c.Limit, c.Verdict }))
            .Concat(d.Record.SelectMany(r => new[] { r.Title, r.Body })).Where(s => s != null));

        static Simulation AtShiftFive()
        {
            var sim = K.New();
            K.CloseTo(sim, 5);
            return sim;
        }

        /// <summary>Hata ayıklama kurulumu: on iki bölgenin bütün sektörleri geri alınmış (komut değil, kayda girmez).</summary>
        static void FreeAll(Simulation sim)
        {
            foreach (var r in sim.S.Liberation.Regions) foreach (var s in r.Sectors) s.Captured = true;
            Assert.IsTrue(sim.AllRegionsFree, "kurulum: on iki bölge özgür");
        }

        /// <summary>Son şalter oyunu bitirmez: çekilince son yok, rapor yok (ÇEKİLME/TAHLİYE kalktı); "salter" sonu tanımlı değil.</summary>
        [Test]
        public void LastSwitch_IsNotAnEnding()
        {
            var sim = AtShiftFive();
            FreeAll(sim);
            Assert.IsTrue(sim.PullLastSwitch().Ok);
            Assert.IsNull(sim.S.Ending);
            Assert.IsNull(sim.EndReport);
            Assert.IsNull(FinalReportBuilder.Build(sim), "son yokken rapor yok");
            Assert.IsFalse(GameData.Endings.Any(e => e.Id == "salter"), "ÇEKİLME/TAHLİYE sonu kalktı");
            CollectionAssert.AreEqual(new[] { "topluluk", "silme", "dagilma", "vuruldu", "sizma", "dusus", "terk" }, GameData.Endings.Select(e => e.Id).ToArray());
        }

        /// <summary>
        /// Mars'tan sonraki zafer: başlık "Hat kesildi. Mars susuyor."; İFŞA ölçütü şalterin çekildiği andaki değeri okur (final her
        /// vardiya İFŞA'yı artırsa da). Mars açılmadan gelen zafer (eski 12/12 yolu) eski başlığı yazar.
        /// </summary>
        [Test]
        public void Victory_AfterMars_HeadlineAndSwitchExposure([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = AtShiftFive();
            sim.Shelter.MinTrust = sim.B.victoryCleanMinTrust;
            FreeAll(sim);
            Assert.IsTrue(sim.PullLastSwitch().Ok);
            Assert.AreEqual(sim.S.Day, sim.Shelter.SwitchShift);
            int atSwitch = sim.Shelter.SwitchExposure;
            sim.Shelter.Exposure = sim.B.victoryCleanMaxExposure + 3;   // hat açıkken biriken İFŞA ölçüte girmez
            sim.S.Ending = "silme";
            var r = sim.EndReport;
            Assert.AreEqual(sim.S.Day, r.SwitchShift);
            var d = FinalReportBuilder.Build(sim);
            Assert.AreEqual(FinalOutcome.Won, d.Outcome);
            Assert.AreEqual(Loc.T("KAZANILDI"), d.Stamp);
            Assert.AreEqual(Loc.T("Hat kesildi. Mars susuyor."), d.Headline);
            Assert.AreEqual(lang == DeskLang.En ? "The line is cut. Mars is silent." : "Hat kesildi. Mars susuyor.", d.Headline, "sabit beklenen");
            var exposure = d.Criteria.Single(c => c.Label == Loc.T("İfşa (şalter çekilirken)"));
            Assert.AreEqual(DeskFormat.Int(atSwitch), exposure.Value);
            Assert.AreEqual(atSwitch <= sim.B.victoryCleanMaxExposure, exposure.Met);
            Assert.IsFalse(d.Criteria.Any(c => c.Label == Loc.T("İfşa")), "Mars'ta ölçütün adı çekimi anar");

            // Mars açılmadan zafer: eski başlık ve düz "İfşa" ölçütü
            var plain = AtShiftFive();
            plain.S.Ending = "silme";
            var p = FinalReportBuilder.Build(plain);
            Assert.AreEqual(Loc.F("Bütün bölgeler özgür. YZ'nin son sunucusu {0}. vardiyada düştü.", plain.S.Day + 1), p.Headline);
            Assert.IsTrue(p.Criteria.Any(c => c.Label == Loc.T("İfşa")));
            Assert.AreEqual(-1, plain.EndReport.SwitchShift, "şalter çekilmedi");
        }

        /// <summary>
        /// Final sürerken her kapanış İFŞA'yı 1 artırır (kaynak "mars"); eşikte bugünkü KONUM ÇÖZÜLDÜ uyarısı ve düşüş gelir. Rapor
        /// SİCİL'de kaynağı çevrilmiş adıyla yazar, ham kimliği değil.
        /// </summary>
        [Test]
        public void Fall_DuringMars_ExposureStepsNamedOpenLine([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = AtShiftFive();
            K.Expose(sim, "iz", sim.B.exposureThreshold - 1);
            FreeAll(sim);
            Assert.IsTrue(sim.PullLastSwitch().Ok);
            for (int guard = 0; sim.S.Ending == null && guard < 10; guard++) K.Close(sim);
            Assert.AreEqual("dusus", sim.S.Ending);
            var r = sim.EndReport;
            Assert.Greater(r.ExposureSteps.Count(x => x.Cause == "mars"), 0, "finalin İFŞA adımı");
            Assert.IsTrue(r.ExposureSteps.Where(x => x.Cause == "mars").All(x => x.Delta == sim.B.finalExposurePerShift));
            var d = FinalReportBuilder.Build(sim);
            Assert.AreEqual(Loc.T("SIĞINAK DÜŞTÜ"), d.Reason);
            Assert.IsTrue(d.Moments.Any(m => m.Text == Loc.T("KONUM ÇÖZÜLDÜ uyarısı")), string.Join(" | ", d.Moments.Select(m => m.Text)));
            StringAssert.Contains(Loc.T("açık hat (final)"), d.Record[2].Body);
            if (lang == DeskLang.En) StringAssert.DoesNotContain(" · mars · ", d.Record[2].Body, "ham kimlik görünmez");
        }

        [Test]
        public void Fall_RealCloses_ReasonMomentsAndExposureSteps([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = K.New();
            K.Close(sim);
            K.Expose(sim, "iz", sim.B.exposureThreshold - 1);
            K.Expose(sim, "sabotaj", 1);
            K.Close(sim);
            K.Close(sim);
            Assert.AreEqual("dusus", sim.S.Ending);
            var d = FinalReportBuilder.Build(sim);
            Assert.AreEqual(Loc.T("KAYBEDİLDİ"), d.Stamp);
            Assert.AreEqual(Loc.T("SIĞINAK DÜŞTÜ"), d.Reason);
            Assert.AreEqual(Loc.T("Konum çözüldü · Sığınak 07 düştü"), d.Moments.Last().Text);
            Assert.IsTrue(d.Moments.Last().Alert);
            Assert.IsTrue(d.Moments.Any(m => m.Text == Loc.T("KONUM ÇÖZÜLDÜ uyarısı")), "zorunlu ek an");
            Assert.AreEqual(Loc.T("NEDEN"), d.CriteriaTitle);
            Assert.AreEqual(Loc.F("İfşa {0}/{1}: {2} görmezden gelinen iz, {3} sabotaj. İçeride {4} kişi kaldı · {5} bölge özgürdü.",
                sim.B.exposureThreshold, sim.B.exposureThreshold, 1, 1, sim.EndReport.Survivors.Count, sim.EndReport.RegionsFree), d.ToneLine);
            var steps = d.Record[2].Body;
            StringAssert.Contains(Loc.T("görmezden gelinen iz"), steps);
            StringAssert.Contains(Loc.F("= {0} / eşik {1}", sim.B.exposureThreshold, sim.B.exposureThreshold), steps);
            Assert.AreEqual(sim.EndReport.ExposureSteps.Sum(x => x.Delta), sim.EndReport.Exposure, "adımların toplamı ifşa");
        }

        [Test]
        public void Abandon_ReasonAndFirstDesertionMoment()
        {
            var sim = AtShiftFive();
            var gone = sim.Board.People.First(p => p.Alive);
            sim.ShelterEvents.Log.Add(new ShelterEventLogEntry { Shift = 2, Kind = "ayrilma", PersonId = gone.Id });
            sim.S.Ending = "terk";
            var d = FinalReportBuilder.Build(sim);
            Assert.AreEqual(Loc.T("SIĞINAK BOŞALDI"), d.Reason);
            Assert.AreEqual(Loc.T("Sığınak boşaldı"), d.Moments.Last().Text);
            Assert.IsTrue(d.Moments.Any(m => m.Text == Loc.F("İlk açlık ayrılması: {0}", gone.Name) && m.Code == Loc.F("V.{0:000}", 3)));
            StringAssert.StartsWith(Loc.F("Açlıktan ayrılan {0} · kalan {1} · sığınak eksik {2}/{3}.", sim.Shelter.Deserted, sim.EndReport.Survivors.Count, sim.Shelter.UnderstaffedStreak, sim.B.abandonUnderstaffedShifts), d.ToneLine);
            // NEDEN kutusu gerçek veriyle: dolgu satırı yok, kalanların sınırı acil eşik
            CollectionAssert.AreEqual(new[] { Loc.T("Açlıktan ayrılan"), Loc.T("Kalan"), Loc.T("Sığınak eksik") }, d.Criteria.Select(c => c.Label).ToArray());
            var kept = d.Criteria[1];
            Assert.AreEqual(DeskFormat.Int(sim.EndReport.Survivors.Count), kept.Value);
            Assert.AreEqual(Loc.F("acil eşik < {0}", sim.B.candidateEmergencyBelow), kept.Limit);
        }

        [Test]
        public void Victory_Clean_ToneLineAndCriteria([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = AtShiftFive();
            sim.Shelter.MinTrust = sim.B.victoryCleanMinTrust;
            sim.S.Ending = "silme";
            var r = sim.EndReport;
            Assert.AreEqual("temiz", r.Tone);
            var d = FinalReportBuilder.Build(sim);
            Assert.AreEqual(FinalOutcome.Won, d.Outcome);
            Assert.AreEqual(Loc.T("TEMİZ"), d.Reason);
            // Ek 4 · E3 adım 6 (tasarım FIN, FIN-S8): ton satırı tasarımın bileşimi "TEMİZ ZAFER · 12/12 bölge · Silme" (Mars yokken Mars parçası yok)
            Assert.AreEqual(Loc.F("{0} · {1}", Loc.F("{0} · {1}", Loc.T("TEMİZ ZAFER"), Loc.F("{0}/{1} bölge", r.RegionsFree, sim.S.Liberation.Regions.Count)),
                GameData.Ending("silme").Title), d.ToneLine);
            Assert.AreEqual("temiz", d.ToneKey);
            Assert.AreEqual(Loc.T("TON ÖLÇÜTLERİ"), d.CriteriaTitle);
            Assert.AreEqual(r.Criteria.Count, d.Criteria.Count, "ölçüt satırları EndReport.Criteria ile birebir");
            for (int i = 0; i < r.Criteria.Count; i++) Assert.AreEqual(r.Criteria[i].Met, d.Criteria[i].Met, r.Criteria[i].Id);
            Assert.IsTrue(d.Criteria.All(c => c.Verdict == Loc.T("TUTTU")));

            sim.Shelter.Exposure = sim.B.victoryCleanMaxExposure + 2;
            var costly = FinalReportBuilder.Build(sim);
            Assert.AreEqual(Loc.T("BEDELLİ"), costly.Reason);
            // Bedeller tutmayan ölçütlerden, bölge sayısından sonra ve sonun adından önce
            Assert.AreEqual(Loc.F("{0} · {1}", Loc.F("{0} · {1}", Loc.F("{0} · {1}", Loc.T("BEDELLİ ZAFER"), Loc.F("{0}/{1} bölge", r.RegionsFree, sim.S.Liberation.Regions.Count)),
                Loc.F("ifşa {0}", sim.Shelter.Exposure)), GameData.Ending("silme").Title), costly.ToneLine);
            Assert.AreEqual("bedelli", costly.ToneKey);
            Assert.AreEqual(Loc.T("TUTMADI"), costly.Criteria.Single(c => c.Met == false).Verdict);
        }

        [Test]
        public void EveryEnding_TrEn_BuildsWithoutException()
        {
            foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
            {
                DeskLoc.Instance.SetLanguage(lang);
                foreach (var ending in GameData.Endings)
                {
                    var sim = K.New();
                    sim.S.Ending = ending.Id;
                    var d = FinalReportBuilder.Build(sim);
                    Assert.IsNotNull(d, ending.Id);
                    Assert.IsFalse(string.IsNullOrEmpty(d.Stamp), ending.Id);
                    Assert.IsFalse(string.IsNullOrEmpty(d.Headline), ending.Id);
                    Assert.AreEqual(3, d.Record.Count, ending.Id + ": SİCİL");
                    if (ending.Id == "dusus" || ending.Id == "terk" || ending.Id == "silme")
                    {
                        Assert.IsFalse(string.IsNullOrEmpty(d.ToneLine), ending.Id + ": ton satırı");
                        Assert.Greater(d.Criteria.Count, 0, ending.Id + ": ölçüt kutusu");
                    }
                }
            }
        }

        // ---------------------------------------------------------------- aşama 6 düzeltmeleri

        /// <summary>
        /// Core'un yazabildiği her ifşa kaynağı sunumda eşlenmiş (Core'un kaynağı taranır: olaylar ve Mars finali; yeni bir kimlik
        /// eklenirse test kırılır); bilinmeyen kimlik ham gösterilmez, çevrilmiş genel metne düşer.
        /// </summary>
        [Test]
        public void Ids_CoreIdsMapped_UnknownIdsNeverRaw([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var causes = new System.Collections.Generic.List<string>();
            foreach (var file in new[] { "Assets/Corrigible/Core/Simulation.ShelterEvents.cs", "Assets/Corrigible/Core/Simulation.Mars.cs" })
                causes.AddRange(Regex.Matches(File.ReadAllText(file), @"ChangeExposure\([^,]+,\s*""(\w+)""").Cast<Match>().Select(m => m.Groups[1].Value));
            CollectionAssert.Contains(causes, "mars", "Mars finalinin kapanış adımı taranır");
            causes.AddRange(new[] { "iz", "ikinci_iz" });   // yoksay kararı olayın türünü (e.Kind) yazar
            CollectionAssert.IsSubsetOf(causes.Distinct().ToList(), FinalReportBuilder.KnownExposureCauses, "Core'un ifşa kaynakları");

            foreach (var id in FinalReportBuilder.KnownExposureCauses)
            {
                // Eşlenmiş: genel metne düşmez (Türkçede "sabotaj" kimliğiyle aynı yazılır; İngilizcede ham kimlik görünmez)
                Assert.AreNotEqual(Loc.T("başka kaynak"), FinalReportBuilder.Cause(id), id);
                Assert.AreNotEqual(Loc.T("başka kaynak"), ShelterEventSnapshotBuilder.ExposureSource(id), id);
                if (lang == DeskLang.En)
                {
                    Assert.AreNotEqual(id, FinalReportBuilder.Cause(id), id);
                    Assert.AreNotEqual(id, ShelterEventSnapshotBuilder.ExposureSource(id), id);
                }
            }
            foreach (var unknown in new[] { "zzz", "xyz" })
            {
                Assert.AreEqual(Loc.T("başka kaynak"), FinalReportBuilder.Cause(unknown));
                Assert.AreEqual(Loc.T("başka kaynak"), ShelterEventSnapshotBuilder.ExposureSource(unknown));
                Assert.AreEqual(Loc.T("başka kaynak"), FinalReportBuilder.Cause(null));
            }
            if (lang == DeskLang.En) Assert.AreEqual("other source", FinalReportBuilder.Cause("zzz"));
        }

        /// <summary>
        /// Paylaşılan anahtarlar İngilizcede yanlış metin üretmez (beklenenler sabit dizgi): şalterin adı oyunun adı değil; plakanın
        /// BAĞLANTI metinleri kendi çevirisini alır.
        /// </summary>
        [Test]
        public void English_SwitchNameAndLinkTexts_NotSharedWithGameTitle()
        {
            DeskLoc.Instance.SetLanguage(DeskLang.En);
            Assert.AreEqual("LAST SWITCH", LastSwitchViewBuilder.SwitchName);
            Assert.AreNotEqual(Loc.T("SON ŞALTER"), LastSwitchViewBuilder.SwitchName, "oyunun adından ayrı");
            Assert.AreEqual("LINK · pull the lever", Loc.T("BAĞLANTI · kolu indir"));
            Assert.AreEqual("LINK · stamp", Loc.T("BAĞLANTI · damgala"));
            Assert.AreEqual("LINK ORDER", Loc.T("BAĞLANTI EMRİ"));
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            Assert.AreEqual("SON ŞALTER", LastSwitchViewBuilder.SwitchName, "Türkçede görünüş aynı");
        }

        /// <summary>SİCİL'de tek izli gizli kişi İngilizcede tekil ("1 trace"), birden çok izde çoğul.</summary>
        [Test]
        public void Record_HiddenTraceCount_SingularAndPlural()
        {
            DeskLoc.Instance.SetLanguage(DeskLang.En);
            var sim = AtShiftFive();
            var file = sim.Admission.Files.First(f => f.Resident.Alive);
            var id = file.Identity ?? (file.Identity = new AdmissionIdentity());
            typeof(AdmissionIdentity).GetField("Robot", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(id, true);
            file.Founder = false;
            file.ClueCount = 1;
            sim.S.Ending = "terk";
            string body = FinalReportBuilder.Build(sim).Record[2].Body;
            StringAssert.Contains("· 1 trace (", body);
            Assert.IsFalse(body.Contains("1 traces"), body);
            file.ClueCount = 2;
            StringAssert.Contains("· 2 traces (", FinalReportBuilder.Build(sim).Record[2].Body);
        }

        // ---------------------------------------------------------------- başarımlar

        [Test]
        public void Achievements_MapEveryEnding()
        {
            CollectionAssert.AreEqual(new[] { Achievements.Eradication, Achievements.EradicationClean }, Achievements.ForEnding("silme", "temiz"));
            CollectionAssert.AreEqual(new[] { Achievements.Eradication }, Achievements.ForEnding("silme", "bedelli"));
            CollectionAssert.AreEqual(new[] { Achievements.Eradication }, Achievements.ForEnding("silme", "golgeli"));
            CollectionAssert.AreEqual(new[] { Achievements.Eradication }, Achievements.ForEnding("silme"), "eski oda yolu: yalnız kimlik");
            Assert.IsEmpty(Achievements.ForEnding("salter"), "çekilme ve tahliye sonu kalktı: başarımı yok");
            CollectionAssert.AreEqual(new[] { Achievements.ShelterFallen }, Achievements.ForEnding("dusus"));
            CollectionAssert.AreEqual(new[] { Achievements.ShelterAbandoned }, Achievements.ForEnding("terk"));
            foreach (var id in new[] { "topluluk", "dagilma", "vuruldu", "sizma", null }) Assert.IsEmpty(Achievements.ForEnding(id), id ?? "null");
            foreach (var e in GameData.Endings) Assert.IsNotNull(Achievements.ForEnding(e.Id), e.Id);
        }

        // ---------------------------------------------------------------- gizlilik

        [Test]
        public void Privacy_NoEnding_NoReport_AndHiddenReadersOnlyInFinalReportBuilder()
        {
            var sim = K.New();
            Assert.IsNull(FinalReportBuilder.Build(sim), "son yokken rapor yok");
            Assert.IsNull(sim.EndReport);
            var allowed = new[] { "FinalReportBuilder.cs" };
            var rx = new Regex(@"\.Identity\b|\.Robot\b|\bEndReport\b|\bVictoryTone\b|\bHiddenInfiltrator\b");
            var offenders = Directory.GetFiles("Assets/Corrigible/Desk/Scripts/Bridge", "*.cs", SearchOption.AllDirectories)
                .Concat(Directory.GetFiles("Assets/Corrigible/Desk/Scripts/Runtime", "*.cs", SearchOption.AllDirectories))
                .Where(f => !allowed.Contains(Path.GetFileName(f)))
                .SelectMany(f => File.ReadAllLines(f).Select((l, i) => (f, i, l)))
                .Where(x => !x.l.TrimStart().StartsWith("//") && rx.IsMatch(Regex.Replace(x.l, "//.*$", "")))
                .Select(x => Path.GetFileName(x.f) + ":" + (x.i + 1) + " " + x.l.Trim()).ToList();
            Assert.IsEmpty(offenders, "gizli kimlik ve son raporu verisi sunumda yalnız FinalReportBuilder'da:\n" + string.Join("\n", offenders));
        }

        [Test]
        public void Privacy_PresentationReaders_SameForRobotAndHuman_BeforeEnding()
        {
            // Aynı tohum, aynı kararlar; yalnız bir dosyanın gizli kimliği farklı (hata ayıklama kurulumu, yansımayla)
            Simulation Make(bool robot)
            {
                var sim = K.New();
                K.CloseTo(sim, 5);
                var file = sim.Admission.Files.First(f => f.Resident.Alive);
                var id = file.Identity ?? (file.Identity = new AdmissionIdentity());
                typeof(AdmissionIdentity).GetField("Robot", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(id, robot);
                file.Founder = false;
                file.ClueCount = 1;
                K.Expose(sim, "iz", 2, file.PersonId);
                return sim;
            }
            var a = Make(true);
            var b = Make(false);
            string Snap(Simulation s) => string.Join("\n", new[]
            {
                JsonUtility.ToJson(HandoverSlipFactsBuilder.Build(s)),
                ShelterEventSnapshotBuilder.ExposureHint(s), ShelterEventSnapshotBuilder.ExposureLevel(s).ToString(),
                ShelterEventSnapshotBuilder.CrtHint(s) ?? "-",
                string.Join("/", ShelterEventSnapshotBuilder.TelexLines(s, 0, out _).Select(t => t.Status + t.Message)),
                LastSwitchViewBuilder.Lock(s, default).plate ?? "-", LastSwitchViewBuilder.Variant(s).line,
                string.Join("/", LastSwitchViewBuilder.Order(s).Paragraphs), LastSwitchViewBuilder.Order(s).Title,
                FinalReportBuilder.Build(s) == null ? "rapor yok" : "rapor var",
            });
            Assert.AreEqual(Snap(a), Snap(b), "son yokken sunum gizli kimliği ele vermez");

            // Son varken yalnız SİCİL'in ORTAYA ÇIKMAMIŞ bölümü (ve gölge ölçütü) ayrışır
            a.S.Ending = b.S.Ending = "terk";
            var ra = FinalReportBuilder.Build(a);
            var rb = FinalReportBuilder.Build(b);
            Assert.AreEqual(ra.Record[1].Body, rb.Record[1].Body, "KAPI aynı");
            Assert.AreNotEqual(ra.Record[2].Body, rb.Record[2].Body, "ORTAYA ÇIKMAMIŞ yalnız son raporunda");
        }
    }
}
