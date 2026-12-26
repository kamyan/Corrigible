using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 Aşama 3 · OP (KARTLAR OP): operasyon raporunun yatay kâğıdı. Kurucu aynı veriden kâğıdın düzenini kurar (bölge · kanat
    /// başlığı, bina · tur alt satırı, tek damga, KAZANÇ · BÖLGE · YZ blokları, KİŞİLER ve S16 yara satırı, not, S17 dipnotu); eski
    /// alanlar (KAZANÇ gözleri, SONUÇLAR) değişmez ve kurucu oyunu değiştirmez. Sahne testi en kötü dört kişilik raporun iki dilde
    /// kâğıda sığdığını ölçer. Boş sahne açıkken koşar (DeskGame eklemeli açılır, kaydedilmeden kapanır).
    /// </summary>
    public sealed class Rev6OperationReportTests
    {
        const string ScenePath = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";

        static Simulation New() => Simulation.NewGame(79, new Balance { shelterEventsEnabled = false, liberationAlarmPerShift = 0 });

        static void Language(bool en) => Loc.SetLanguage(en ? Loc.English : Loc.Turkish,
            en ? Loc.ParseTable(File.ReadAllText("Assets/Corrigible/Resources/Localization/strings.txt"))[Loc.English] : null);

        [TearDown] public void Restore() => Loc.SetLanguage(Loc.Turkish);

        static string Fingerprint(Simulation sim) => sim.S.Rng.State + "|" + sim.Record.commands.Count + "|"
            + string.Join(",", sim.Board.People.Select(p => p.Id + p.Job + p.Hp + p.Down + string.Join(";", p.Experience.Select(x => x.Points))))
            + "|" + string.Join(",", sim.Board.Materials.Select(m => m.Quantity));

        static OperationReportData Raid(Simulation sim, bool success, params int[] fates)
        {
            var started = sim.StartLiberationRaid("weu_1");
            Assert.IsTrue(started.Ok, started.Msg);
            FacilityDeskKit.ResolveRaid(sim, success, fates);
            return OperationReportBuilder.Build(sim);
        }

        [TestCase(false)] [TestCase(true)]
        public void Success_RegionTitle_SingleStamp_ThreeBlocks_People(bool en)
        {
            Language(en);
            var sim = New();
            var d = Raid(sim, true);
            var log = sim.S.RaidLog.Last();
            var sector = sim.LiberationSector(log.SectorId);
            Assert.AreEqual(Loc.F("{0} · {1}", DeskText.Upper(sim.RegionName(log.Region)), (sector.Index + 1).ToString("00")), d.Region);
            StringAssert.EndsWith(d.Duration, d.Subtitle, "alt satır: bina · tur");
            Assert.AreEqual(d.Title, d.Stamp, "tek damga başlığın metni");
            Assert.AreEqual("stamp.sectorRetaken", d.StampKey);
            CollectionAssert.AreEqual(new[] { Loc.T("KAZANÇ"), Loc.T("BÖLGE"), Loc.T("YZ") }, d.Blocks.Select(b => b.Title).ToArray());
            foreach (var b in d.Blocks)
            {
                Assert.That(b.Lines.Count, Is.InRange(1, 4), b.Title);
                Assert.IsTrue(b.Lines.All(l => !string.IsNullOrEmpty(l.Text)), b.Title);
            }
            var squad = log.LiberationReward.Squad;
            Assert.AreEqual(squad.Count, d.People.Count, "KİŞİLER kadro kadar");
            Assert.AreEqual(Loc.T("KİŞİLER"), d.PeopleTitle);
            foreach (var p in d.People)
            {
                // Kayıt 28: roller kalktı; diskte kişinin adının baş harfi, halka ekip figürünün kenar rengi
                Assert.AreEqual(Baskin.NameInitial(p.Name), p.Role, p.Name);
                Assert.AreEqual("team.rim", p.RoleColorKey, p.Name);
                Assert.IsNotEmpty(p.Name);
                Assert.IsFalse(p.Lost);
                Assert.IsNotEmpty(p.Outcome);
            }
            StringAssert.StartsWith(Loc.T("Kayıp yok."), d.Footnote);
            StringAssert.Contains(Loc.T("Deneyim yalnız saha rolünden, üretimden ve mutfaktan gelir."), d.Footnote, "S17");
            // Eski alanlar aynen (teleks, sayaç fişleri ve eski testler)
            Assert.AreEqual(5, d.Gains.Count, "ERZAK + dört hammadde (FON 23 Aralık 2026'da kalktı)");
            Assert.IsNotEmpty(d.Results);
            Assert.AreEqual(Loc.T("MASAYA DÖN"), d.Action);
        }

        [Test]
        public void Failed_StampIsLost_NoGains_NoteSaysReturned()
        {
            var sim = New();
            var d = Raid(sim, false);
            Assert.AreEqual("stamp.lost", d.StampKey);
            Assert.AreEqual(d.Title, d.Stamp);
            Assert.AreEqual("—", d.Blocks[0].Lines[0].Text, "başarısızda kazanç yok");
            Assert.AreEqual(OperationTone.Neutral, d.Blocks[0].Lines[0].Tone);
            Assert.AreEqual(Loc.T("Ekip geri döndü. Toparlandıktan sonra yeniden deneyebilirsin."), d.Note);
            Assert.IsEmpty(d.Gains);
        }

        /// <summary>
        /// Ek5-S79: kırılan YZ sunucusu alarmı düşürmez. Değişmeyen alarm sıfır farkla ("3 → 3") yazılmaz, yalnız düzeyi soluk durur;
        /// sonuç satırı da "değişmedi" der. Başarısız baskında önce → sonra yazar.
        /// </summary>
        [TestCase(false)] [TestCase(true)]
        public void AiBlock_UnchangedAlarm_ShowsTheLevel_NotAZeroDifference(bool en)
        {
            Language(en);
            var sim = New();
            sim.S.Alarm = 3;
            OperationReportData d = null;
            foreach (string id in new[] { "weu_1", "weu_2", "weu_3" })
            {
                if (d != null)
                {
                    // Önceki baskının vardiyası kapanır (New: vardiya alarmı 0)
                    Assert.IsTrue(sim.PrintShift().Ok);
                    Assert.IsTrue(sim.FileShift(sim.Board.ReceiptId).Ok);
                }
                FacilityDeskKit.Raid(sim, id, true);
                d = OperationReportBuilder.Build(sim);
                Assert.AreEqual(3, sim.S.Alarm, id);
                var line = d.Blocks[2].Lines[0];
                Assert.AreEqual(Loc.F("YZ ALARMI {0}/{1}", 3, 10), line.Text, id);
                Assert.AreEqual(OperationTone.Neutral, line.Tone, id);
                // Sunucunun raporunda ödül satırı yuvayı doldurunca değişmemiş alarm satırı düşer
                var row = d.Results.SingleOrDefault(r => r.Label == Loc.T("YZ alarmı"));
                if (id != "weu_3") Assert.IsNotNull(row, id);
                if (row != null) Assert.AreEqual(Loc.F("değişmedi · {0}", Loc.F("{0}/{1}", 3, 10)), row.Value, id);
            }
            Assert.AreEqual("server", sim.S.RaidLog.Last().MissionKind, "son kanat: sunucu kırıldı");
            string alarm = Loc.T("YZ ALARMI");
            Assert.IsFalse(OperationReportBuilder.Build(sim, true).Blocks[2].Lines.Any(l => l.Text.StartsWith(alarm)), "örtülü göstergenin değişmeyen satırı yazılmaz");

            var lost = New();
            lost.S.Alarm = 3;
            Assert.AreEqual(Loc.F("YZ ALARMI {0} → {1}", 3, 4), Raid(lost, false).Blocks[2].Lines[0].Text);
            Assert.AreEqual(Loc.F("YZ ALARMI {0} → {1}", 3, 4), OperationReportBuilder.Build(lost, true).Blocks[2].Lines[0].Text, "örtülüyken de artış yazılır");
        }

        [Test]
        public void PermanentLoss_LostStamp_AndFootnoteNames()
        {
            var sim = New();
            var squad = sim.PlanningSquad();
            var d = Raid(sim, true, FacilityDeskKit.Returns, FacilityDeskKit.Returns, FacilityDeskKit.LeftBehind);
            var lost = d.People.Single(p => p.PersonId == squad[2].PersonId);
            Assert.IsTrue(lost.Lost, "kaçışta düşüp tesiste kalan: KAYBEDİLDİ damgası");
            Assert.AreEqual(string.Empty, lost.Outcome);
            Assert.IsNull(lost.Injury);
            Assert.IsNull(lost.Xp);
            Assert.AreEqual(Loc.T("KAYBEDİLDİ"), d.LostLabel);
            StringAssert.StartsWith(Loc.F("Kayıp: {0}.", lost.Name), d.Footnote);
            Assert.AreEqual(OperationTone.Alert, d.NoteTone, "kaybedilen sakinin uyarısı");
        }

        [Test]
        public void Rescued_HasBedrestOutcome_AndInjuryFromSimulation()
        {
            var sim = New();
            var d = Raid(sim, true, FacilityDeskKit.Rescued);
            var log = sim.S.RaidLog.Last();
            var rescued = d.People[0];
            StringAssert.Contains("vardiya yatış", rescued.Outcome);
            Assert.AreEqual(OperationTone.Alert, rescued.OutcomeTone);
            Assert.IsNull(rescued.Xp, "düşen deneyim kazanmaz");
            var now = sim.Board.Person(rescued.PersonId);
            Assert.Less(now.Hp, now.MaxHp);
            Assert.AreEqual(OperationReportBuilder.InjuryLine(now.Hp, now.MaxHp, BoardPreviewText.CloseHeal(sim, now, now.Job), sim.HalfRationActive),
                rescued.Injury, "S16: yara satırı simülasyondan");

            // Dönen kişinin deneyimi: kademe ve puan bugünkü kişiden, kazanç SONUÇLAR'daki "+n deneyim" ile aynı formülden
            string FieldMark = Loc.T("S Ü M").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)[0];
            foreach (var o in log.LiberationReward.Squad.Where(o => !o.Dead && !o.Down))
            {
                var p = d.People.Single(x => x.PersonId == o.PersonId);
                var person = sim.Board.Person(o.PersonId);
                var type = Baskin.UnitTypes[o.Type];
                int tier = sim.BoardSkillTier(person, o.Type), xp = person.Skill(o.Type);
                int next = tier == 0 ? sim.B.boardTrainedAt : tier == 1 ? sim.B.boardExperiencedAt : tier == 2 ? sim.B.boardExpertAt : -1;
                var candidates = Enumerable.Range(0, Math.Max(0, sim.B.boardWorkGain) + 1)
                    // Kayıt 28: deneyim SAHA ustalığına yazılır; harfi panonun ustalık harflerinden (TR S, EN F)
                    .Select(g => next > 0 ? Loc.F("{0} +{1} · kademe {2} ({3}/{4})", FieldMark, g, tier, xp, next) : Loc.F("{0} +{1} · kademe {2}", FieldMark, g, tier))
                    .ToList();
                CollectionAssert.Contains(candidates, p.Xp, p.Name);
            }
        }

        [Test]
        public void InjuryLine_S16()
        {
            Assert.AreEqual(Loc.F("CAN {0}/{1} · kapanışta +{2}", 3, 4, 1), OperationReportBuilder.InjuryLine(3, 4, 1, false));
            Assert.AreEqual(Loc.F("CAN {0}/{1} · kapanışta +0 · yarım tayın", 3, 4), OperationReportBuilder.InjuryLine(3, 4, 0, true));
            Assert.AreEqual(Loc.F("CAN {0}/{1} · kapanışta +{2}", 3, 4, 0), OperationReportBuilder.InjuryLine(3, 4, 0, false));
        }

        [Test]
        public void Build_DoesNotMutateTheGame()
        {
            var sim = New();
            Assert.IsTrue(sim.StartLiberationRaid("weu_1").Ok);
            FacilityDeskKit.ResolveRaid(sim, true, FacilityDeskKit.Rescued, FacilityDeskKit.Returns, FacilityDeskKit.LeftBehind);
            string before = Fingerprint(sim);
            var d = OperationReportBuilder.Build(sim);
            Assert.IsNotNull(d);
            Assert.AreEqual(before, Fingerprint(sim));
        }

        [Test]
        public void ServerReward_AppearsInRegionBlock()
        {
            var sim = FacilityDeskKit.New();
            FacilityDeskKit.CompleteRegion(sim);
            var d = OperationReportBuilder.Build(sim);
            var region = d.Blocks[1];
            Assert.AreEqual(Loc.T("BÖLGE"), region.Title);
            Assert.That(region.Lines.Count, Is.InRange(1, 4));
            Assert.IsTrue(region.Lines.Any(l => l.Text == Loc.F("{0}: {1}", Loc.T("Sunucu ödülü"), Loc.T("tarif ya da kazanım")) && l.Tone == OperationTone.Good));
            Assert.AreEqual(OperationTone.Retaken, region.Lines[0].Tone, "bölge özgür: mavi");
            Assert.AreEqual(Loc.T("ÖDÜLÜ SEÇ"), d.Action);
        }

        // ---------------------------------------------------------------- sahne

        /// <summary>En kötü rapor: dört kişi (iki yaralı, biri kayıp, biri unvanlı), dolu bloklar, uzun uyarı ve dipnot.</summary>
        static OperationReportData Worst()
        {
            var d = new OperationReportData
            {
                Head = Loc.T("KYGA · OPERASYON RAPORU"),
                Number = Loc.F("V.{0:000}", 31),
                Success = true,
                Title = Loc.T("SEKTÖR GERİ ALINDI"),
                Stamp = Loc.T("SEKTÖR GERİ ALINDI"),
                StampKey = "stamp.sectorRetaken",
                Region = Loc.F("{0} · {1}", "SOUTHEAST ASIA", "03"),
                Subtitle = Loc.F("{0} · {1}", Loc.T("Kereste fabrikası"), Loc.F("{0} tur", 28)),
                GainsTitle = Loc.T("KAZANÇ"),
                PeopleTitle = Loc.T("KİŞİLER"),
                LostLabel = Loc.T("KAYBEDİLDİ"),
                Action = Loc.T("ÖDÜLÜ SEÇ"),
                Note = Loc.T("Kaybedilen sakinlerin yerleri boş kaldı. Kadroyu vardiya panosunda yeniden düzenle."),
                NoteTone = OperationTone.Alert,
                Footnote = Loc.F("{0} {1}", Loc.F("Kayıp: {0}.", "Ayşe Demirtaş"), Loc.T("Deneyim yalnız saha rolünden, üretimden ve mutfaktan gelir.")),
            };
            OperationLine L(string text, OperationTone tone = OperationTone.Plain) => new OperationLine { Text = text, Tone = tone };
            d.Blocks.Add(new OperationBlock { Title = Loc.T("KAZANÇ"), Lines = { L(Loc.F("{0} · {1}", Loc.F("{0} {1}", Loc.T("KURTULAN"), "+12"),
                Loc.F("{0} · {1}", Loc.F("{0} {1}", Loc.T("HAMMADDE"), "+4"), Loc.F("{0} {1}", Loc.T("ERZAK"), "+3")))),
                L(Loc.F("{0}: {1}", Loc.T("Sivil güven"), "+1"), OperationTone.Good) } });
            d.Blocks.Add(new OperationBlock { Title = Loc.T("BÖLGE"), Lines = { L(Loc.F("{0} · {1}", "SOUTHEAST ASIA %67", Loc.F("kanat {0} hazır", "03"))),
                L(Loc.F("{0}: {1}", Loc.T("YZ karşı saldırısı"), "SOUTHEAST ASIA · Liman"), OperationTone.Alert),
                L(Loc.F("{0}: {1}", Loc.T("Sunucu ödülü"), Loc.T("tarif ya da kazanım")), OperationTone.Good) } });
            d.Blocks.Add(new OperationBlock { Title = Loc.T("YZ"), Lines = { L(Loc.F("{0} · {1}", Loc.T("YZ ALARMI"), Loc.T("EŞİK AŞILDI")), OperationTone.Alert),
                L(Loc.F("{0} · {1}", Loc.F("kırılan sivil: {0}", 2), Loc.F("GÜVEN {0} · {1}/{2}", "−1", 4, 10))) } });
            d.People.Add(new OperationPerson { Role = "T", RoleColorKey = "team.technician", Name = "Deniz Karaosmanoğlu",
                Outcome = Loc.F("{0} · {1}", Loc.T("döndü"), Loc.T("yaralı")), Injury = Loc.F("CAN {0}/{1} · kapanışta +{2}", 2, 4, 1),
                Xp = Loc.F("{0} +{1} · kademe {2} ({3}/{4})", "T", 2, 1, 5, 8), Title = Loc.F("yeni unvan: {0}", "Kapıcı / Sandıkçı") });
            d.People.Add(new OperationPerson { Role = "E", RoleColorKey = "team.empSpecialist", Name = "Mehmet Yılmazer",
                Outcome = Loc.F("kurtarıldı · {0} vardiya yatış", 2), OutcomeTone = OperationTone.Alert,
                Injury = Loc.F("CAN {0}/{1} · kapanışta +0 · yarım tayın", 1, 3) });
            d.People.Add(new OperationPerson { Role = "A", RoleColorKey = "team.analyst", Name = "Ayşe Demirtaş", Lost = true, Outcome = "" });
            d.People.Add(new OperationPerson { Role = "T", RoleColorKey = "team.technician", Name = "Can Öztürk", Outcome = Loc.T("döndü"),
                Xp = Loc.F("{0} +{1} · kademe {2}", "T", 1, 3) });
            return d;
        }

        static Rect Local(RectTransform space, RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            var q = c.Select(space.InverseTransformPoint).ToArray();
            return Rect.MinMaxRect(q.Min(p => p.x), q.Min(p => p.y), q.Max(p => p.x), q.Max(p => p.y));
        }

        [TestCase(false)] [TestCase(true)]
        public void Scene_FullReport_FitsThePaper(bool en)
        {
            Language(en);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<OperationReportView>(true)).Single();
                var so = new SerializedObject(view);
                Assert.AreEqual(OperationReportData.MaxPeople, view.PeopleSlots, "KİŞİLER yuvası");
                Assert.AreEqual(3, so.FindProperty("blocks").arraySize);
                var paper = (RectTransform)so.FindProperty("paper").objectReferenceValue;
                Assert.IsNotNull(paper);
                Assert.IsNull(paper.GetComponent<LayoutGroup>(), "kâğıt sabit: yerleşim grubu yok");
                Assert.IsNull(paper.GetComponent<ContentSizeFitter>());
                foreach (var gone in new[] { "Pin", "Team ring", "Results", "Gains", "Meta" })
                    Assert.IsFalse(view.GetComponentsInChildren<Transform>(true).Any(t => t.name == gone), gone + " kalktı");

                var d = Worst();
                view.Show(d, false);
                var rect = paper.rect;
                var bad = new List<string>();
                foreach (var t in paper.GetComponentsInChildren<TMP_Text>(false))
                {
                    if (string.IsNullOrEmpty(t.text)) continue;
                    t.ForceMeshUpdate(true, true);
                    var b = t.textBounds;
                    if (b.size == Vector3.zero) continue;
                    foreach (var c in new[] { b.min, b.max, new Vector3(b.min.x, b.max.y), new Vector3(b.max.x, b.min.y) })
                    {
                        var q = paper.InverseTransformPoint(t.transform.TransformPoint(c));
                        if (q.x < rect.xMin - 0.5f || q.x > rect.xMax + 0.5f || q.y < rect.yMin - 0.5f || q.y > rect.yMax + 0.5f)
                        { bad.Add(t.name + " · " + t.text); break; }
                    }
                }
                Assert.IsEmpty(bad, "kâğıttan taşan yazı:\n" + string.Join("\n", bad));

                var action = (RectTransform)((Component)so.FindProperty("action").objectReferenceValue).transform;
                var actionRect = Local(paper, action);
                foreach (var field in new[] { "note", "footnote" })
                {
                    var t = (TMP_Text)so.FindProperty(field).objectReferenceValue;
                    Assert.IsTrue(t.gameObject.activeSelf, field);
                    var r = Local(paper, t.rectTransform);
                    Assert.LessOrEqual(rect.yMax - r.yMin, 590.5f, field + " kâğıdın alt payının üstünde");
                    Assert.IsFalse(r.Overlaps(actionRect), field + " düğmeye binmiyor");
                }
                // Kayıp satırında KAYBEDİLDİ damgası, unvanlı satırda unvan damgası; yaralı satırlarda amber alt satır
                var people = so.FindProperty("people");
                Transform Slot(int i, string f) => (Transform)people.GetArrayElementAtIndex(i).FindPropertyRelative(f).objectReferenceValue;
                Assert.IsTrue(Slot(2, "lostStamp").gameObject.activeSelf);
                Assert.IsFalse(Slot(2, "titleStamp").gameObject.activeSelf);
                Assert.IsTrue(Slot(0, "titleStamp").gameObject.activeSelf);
                var injury = (TMP_Text)people.GetArrayElementAtIndex(0).FindPropertyRelative("injury").objectReferenceValue;
                Assert.IsTrue(injury.gameObject.activeSelf);
                Assert.AreEqual(SiginakTheme.Active.ColorOf("stamp.injured"), injury.color, "S16 amber");
                var stampText = (TMP_Text)so.FindProperty("stampText").objectReferenceValue;
                var th = SiginakTheme.Active;
                Assert.AreEqual(th.ColorOf("report.stampInk"), stampText.color, "tek damga soluk lacivert çift (Ek 4 · E3 adım 5, OP-S4)");
                Assert.AreEqual(th.ColorOf("report.stampInk"), ((TMP_Text)people.GetArrayElementAtIndex(0).FindPropertyRelative("titleText").objectReferenceValue).color, "unvan damgası aynı mürekkep");
                Assert.AreNotEqual(th.ColorOf("stamp.sectorRetaken"), th.ColorOf("report.stampInk"), "haritanın damgası ayrı token");

                E3Step5(view, so, paper, actionRect);
                view.Hide();
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Kâğıt-yerel taban (px, kâğıdın üstünden aşağı): TMP satırının tabanı kâğıdın dönüşüyle birlikte.</summary>
        static float Baseline(RectTransform paper, TMP_Text t, int line)
        {
            t.ForceMeshUpdate(true, true);
            var w = t.transform.TransformPoint(new Vector3(0, t.textInfo.lineInfo[line].baseline, 0));
            return paper.rect.yMax - paper.InverseTransformPoint(w).y;
        }

        /// <summary>
        /// Ek 4 · E3 adım 5 (op_fin §2; plan §6): yazı rolleri tokendan (type.op*), mürekkepler, ortak çift başlık çizgisi
        /// (report.head.rule), yerleşim papers.op'tan, KİŞİLER akışı (OP-V1: en uzun gövdenin son tabanı + 22; kısa gövdede sahnedeki yer)
        /// ve satırların sağ yarısı düğmeye binmez. En kötü rapor açıkken çağrılır (TR ve EN).
        /// </summary>
        static void E3Step5(OperationReportView view, SerializedObject so, RectTransform paper, Rect actionRect)
        {
            var th = SiginakTheme.Active;
            T Ref<T>(string f) where T : UnityEngine.Object => (T)so.FindProperty(f).objectReferenceValue;
            void Role(TMP_Text t, string role)
            {
                Assert.IsTrue(th.TryType(role, out var s), "type." + role);
                Assert.AreEqual(DeskTheme.Active.Font(s.font), t.font, t.name + ": " + role + " fontu");
                Assert.AreEqual(s.size, t.fontSize, 1e-3f, t.name + ": " + role + " punto");
                Assert.AreEqual(s.letterSpacingEm * 100f, t.characterSpacing, 1e-3f, t.name + ": " + role + " harf aralığı");
            }
            Role(Ref<TMP_Text>("head"), "opHead");
            Role(Ref<TMP_Text>("number"), "opHead");
            Role(Ref<TMP_Text>("title"), "opRegion");
            Role(Ref<TMP_Text>("subtitle"), "opSub");
            Role(Ref<TMP_Text>("stampText"), "opStamp");
            Role(Ref<TMP_Text>("peopleTitle"), "opBlockTitle");
            Role(Ref<TMP_Text>("footnote"), "opFootnote");
            var blocks = so.FindProperty("blocks");
            var people = so.FindProperty("people");
            for (int i = 0; i < blocks.arraySize; i++)
            {
                var title = (TMP_Text)blocks.GetArrayElementAtIndex(i).FindPropertyRelative("title").objectReferenceValue;
                var body = (TMP_Text)blocks.GetArrayElementAtIndex(i).FindPropertyRelative("body").objectReferenceValue;
                Role(title, "opBlockTitle");
                Role(body, "opBody");
                Assert.AreEqual(th.ColorOf("report.neutral"), title.color, title.name + " mürekkebi");
                Assert.AreEqual(th.NumberOf("papers.op.blocks.lineSpacing"), body.lineSpacing, 1e-3f, "gövde satır adımı");
                Assert.AreEqual(th.NumberOf("papers.op.blocks.w[" + i + "]"), body.rectTransform.rect.width, 0.01f, "gövde genişliği (sütun arası 15; sonuncusu sağ payda)");
                Assert.LessOrEqual(Local(paper, body.rectTransform).xMax, paper.rect.xMax - th.NumberOf("space.opReport.pad") + 0.01f, "gövde sağ kenar payının içinde");
            }
            for (int i = 0; i < people.arraySize; i++)
            {
                TMP_Text P(string f) => (TMP_Text)people.GetArrayElementAtIndex(i).FindPropertyRelative(f).objectReferenceValue;
                Role(P("name"), "opName");
                Role(P("injury"), "opInjury");
                Role(P("titleText"), "opTitleStamp");
                Role(P("lostText"), "opTitleStamp");
            }
            foreach (var f in new[] { "head", "number", "peopleTitle" })
                Assert.AreEqual(th.ColorOf("report.neutral"), Ref<TMP_Text>(f).color, f + " mürekkebi (report.neutral)");
            Assert.AreEqual(th.ColorOf("report.footnote"), Ref<TMP_Text>("footnote").color, "dipnot report.footnote");

            // Satırlar ve sınırlar sahnede tokenla aynı (papers.op)
            Assert.AreEqual(th.NumberOf("papers.op.people.rowsTop"), so.FindProperty("rowsTop").floatValue, 1e-3f);
            Assert.AreEqual(th.NumberOf("papers.op.people.rowH"), so.FindProperty("rowHeight").floatValue, 1e-3f);
            Assert.AreEqual(th.NumberOf("papers.op.people.injuredRowH"), so.FindProperty("injuredRowHeight").floatValue, 1e-3f);
            Assert.AreEqual(th.NumberOf("papers.op.people.rowsBottom"), so.FindProperty("rowsBottom").floatValue, 1e-3f);
            Assert.AreEqual(th.NumberOf("papers.op.people.gapBelowBlocks"), so.FindProperty("peopleGap").floatValue, 1e-3f);
            Assert.AreEqual(th.NumberOf("papers.op.footnote.contentBottom"), so.FindProperty("contentBottom").floatValue, 1e-3f);
            Assert.AreEqual(th.NumberOf("papers.op.stamp.maxW"), so.FindProperty("stampMaxWidth").floatValue, 1e-3f);
            // Damganın çift çerçevesi (adım 5 düzeltmesi; op_fin §2.1 "dış ≈ 2, boşluk 3, iç ≈ 2"): ui_frame_double_6px_aa × frameScale
            // (çizgi merkezleri arası 5), kutu yüksekliği papers.op.stamp.h
            var stampFrame = Ref<Image>("stampFrame");
            Assert.AreEqual("ui_frame_double_6px_aa", stampFrame.sprite.name, "damganın çift çerçevesi");
            Assert.AreEqual(Image.Type.Sliced, stampFrame.type);
            Assert.AreEqual(th.NumberOf("papers.op.stamp.frameScale"), stampFrame.pixelsPerUnitMultiplier, 1e-4f, "çerçeve ölçeği (merkezler arası 5 px)");
            Assert.AreEqual(th.NumberOf("papers.op.stamp.h"), Ref<RectTransform>("stamp").rect.height, 0.01f, "damga kutusu");
            Assert.AreEqual(Ref<RectTransform>("stamp").rect.size, stampFrame.rectTransform.rect.size, "çerçeve damganın kutusunu doldurur");
            Assert.AreEqual(th.NumberOf("papers.op.action.h") + 2 * th.NumberOf("papers.op.action.ringPx"), actionRect.height, 0.01f,
                "düğmenin görünen yüzü 58 (sprite'ın 1 px saydam halkası: kutu 60)");

            // Ortak çift başlık çizgisi: kalın 3 / boşluk 3 / ince 1; yumuşak kenarlı dolgu (ui_fill_r0_aa) kutusu N × 4/3 (papers.op.rule
            // .boxPerInk: kenarlar orantılı küçülür, 3 px → 0,5 · 1 · 1 · 0,5), mürekkep, kâğıt-yerel merkezler
            var head = paper.Find("Head");
            var thick = (RectTransform)head.Find("Rule top/Soft line");
            var thin = (RectTransform)head.Find("Rule bottom/Soft line");
            float boxPerInk = th.NumberOf("papers.op.rule.boxPerInk");
            Assert.AreEqual(4f / 3f, boxPerInk, 1e-3f);
            Assert.AreEqual(th.NumberOf("report.head.rule.thick") * boxPerInk, thick.rect.height, 0.01f, "kalın çizgi kutusu");
            // Ek 4 · E4 7a (S65): incenin kutusu kendi oranıyla (report.head.rule.boxPerInkThin; 4/3'te ≈ 0,6 px mürekkep kalıyordu)
            Assert.AreEqual(th.NumberOf("report.head.rule.thin") * th.NumberOf("report.head.rule.boxPerInkThin"), thin.rect.height, 0.01f, "ince çizgi kutusu");
            float Mid(RectTransform r) { var c = new Vector3[4]; r.GetWorldCorners(c); return paper.rect.yMax - paper.InverseTransformPoint((c[0] + c[2]) / 2).y; }
            Assert.AreEqual(th.NumberOf("papers.op.rule.thickCenter"), Mid(thick), 0.05f, "kalın çizginin merkezi");
            Assert.AreEqual(th.NumberOf("papers.op.rule.thinCenter"), Mid(thin), 0.05f, "ince çizginin merkezi");
            Assert.AreEqual((th.NumberOf("report.head.rule.thick") + th.NumberOf("report.head.rule.thin")) / 2 + th.NumberOf("report.head.rule.gap"),
                Mid(thin) - Mid(thick), 0.05f, "boşluk 3");
            foreach (var r in new[] { thick, thin })
            {
                Assert.AreEqual("ui_fill_r0_aa", r.GetComponent<Image>().sprite.name, "yumuşak kenar");
                Assert.AreEqual(Image.Type.Sliced, r.GetComponent<Image>().type);
                Assert.AreEqual(th.ColorOf("report.head.rule.ink"), r.GetComponent<Image>().color, "çizgi mürekkebi");
            }
            // Orta çizgi (2 px) ve satır ayraçları (1 px) da dönük kâğıtta yumuşak kenarlı dolguyla (sprite'sız düz kutu basamaklanırdı)
            var mid = (RectTransform)paper.Find("Rule mid");
            Assert.AreEqual("ui_fill_r0_aa", mid.GetComponent<Image>().sprite.name, "orta çizgi yumuşak kenarlı");
            Assert.AreEqual(th.NumberOf("papers.op.ruleMid.inkPx") * boxPerInk, mid.rect.height, 0.01f, "orta çizgi kutusu");
            Assert.AreEqual(th.NumberOf("papers.op.ruleMid.center"), Mid(mid), 0.05f, "orta çizginin merkezi");
            for (int i = 0; i < people.arraySize; i++)
            {
                var dv = (Image)people.GetArrayElementAtIndex(i).FindPropertyRelative("divider").objectReferenceValue;
                Assert.AreEqual("ui_fill_r0_aa", dv.sprite.name, "satır ayracı " + i);
                Assert.AreEqual(th.NumberOf("papers.op.people.dividerInkPx") * boxPerInk, dv.rectTransform.rect.height, 0.01f);
            }

            // KİŞİLER akışı (OP-V1): başlığın tabanı = max(sahnedeki taban, en uzun gövdenin son tabanı + 22); gerçek TMP satırlarıyla
            var peopleTitle = Ref<TMP_Text>("peopleTitle");
            float restBase = th.NumberOf("papers.op.people.titleTop") + peopleTitle.font.faceInfo.ascentLine / peopleTitle.font.faceInfo.pointSize * peopleTitle.fontSize;
            float deepest = 0;
            int maxLines = 0;
            for (int i = 0; i < blocks.arraySize; i++)
            {
                var body = (TMP_Text)blocks.GetArrayElementAtIndex(i).FindPropertyRelative("body").objectReferenceValue;
                if (!body.gameObject.activeInHierarchy) continue;
                body.ForceMeshUpdate(true, true);
                int n = body.textInfo.lineCount;
                maxLines = Mathf.Max(maxLines, n);
                deepest = Mathf.Max(deepest, Baseline(paper, body, n - 1));
            }
            Assert.GreaterOrEqual(maxLines, 3, "en kötü raporda üç satırlı blok var");
            float gap = th.NumberOf("papers.op.people.gapBelowBlocks");
            Assert.AreEqual(Mathf.Max(restBase, deepest + gap), Baseline(paper, peopleTitle, 0), 1f, "KİŞİLER akıyor (en uzun gövde + 22)");
            var row0 = (RectTransform)people.GetArrayElementAtIndex(0).FindPropertyRelative("root").objectReferenceValue;
            float flow = Baseline(paper, peopleTitle, 0) - restBase;
            Assert.AreEqual(th.NumberOf("papers.op.people.rowsTop") + flow, -row0.anchoredPosition.y, 1f, "satırlar başlıkla birlikte akar");

            // Satırların sağ yarısı (deneyim, unvan, kayıp damgası) düğmeye binmez
            for (int i = 0; i < people.arraySize; i++)
            {
                var el = people.GetArrayElementAtIndex(i);
                if (!((RectTransform)el.FindPropertyRelative("root").objectReferenceValue).gameObject.activeSelf) continue;
                foreach (var f in new[] { "xp", "titleStamp", "lostStamp" })
                {
                    var c = (Component)el.FindPropertyRelative(f).objectReferenceValue;
                    if (!c.gameObject.activeInHierarchy) continue;
                    if (c is TMP_Text tt && string.IsNullOrEmpty(tt.text)) continue;
                    Assert.IsFalse(Local(paper, (RectTransform)c.transform).Overlaps(actionRect), "satır " + i + " · " + f + " düğmeye binmiyor");
                }
            }

            // Kısa gövdeler (en çok iki satır): KİŞİLER sahnedeki yerinde, satırlar rowsTop'tan
            var d = Worst();
            foreach (var b in d.Blocks) b.Lines.RemoveRange(1, b.Lines.Count - 1);
            view.Show(d, false);
            Assert.AreEqual(restBase, Baseline(paper, peopleTitle, 0), 0.6f, "kısa gövdede KİŞİLER tabanı 290,5");
            Assert.AreEqual(th.NumberOf("papers.op.people.rowsTop"), -row0.anchoredPosition.y, 0.01f, "satırlar rowsTop'ta");
        }
    }
}
