using System.Linq;
using System.Text.RegularExpressions;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// YZ ALARMI ile İFŞA'nın örtüsü (SonSalter_IlkSaatler PROMPT §8): ne zaman örtülü başladıkları, bilgi kâğıdının metni ve sahnedeki pozlar.
    /// Açılışın sırası <c>GaugeCoverPlayTests</c>'tedir.
    /// </summary>
    public sealed class GaugeCoverTests
    {
        DeskLang language;
        [SetUp] public void Remember() => language = DeskLoc.Instance.Lang;
        [TearDown] public void Restore() => DeskLoc.Instance.SetLanguage(language);

        [Test]
        public void NewCampaign_StartsCovered_UntilTheShownValueIsOne()
        {
            var sim = FacilityDeskKit.New();
            foreach (Gauge g in System.Enum.GetValues(typeof(Gauge))) Assert.IsFalse(GaugeCovers.StartsOpen(sim, g, -1) || GaugeCovers.Due(sim, g), g.ToString());
            sim.S.Alarm = 0.5;
            Assert.IsFalse(GaugeCovers.Due(sim, Gauge.Alarm), "sayaç daha 00 gösterir");
            sim.S.Alarm = 1;
            Assert.IsTrue(GaugeCovers.Due(sim, Gauge.Alarm));
            Assert.IsFalse(GaugeCovers.Due(sim, Gauge.Exposure), "öteki örtülü kalır");
            sim.Shelter.Exposure = 1;
            Assert.IsTrue(GaugeCovers.Due(sim, Gauge.Exposure));
        }

        [Test]
        public void OldFile_ReadsThePast_NewFileItsOwnNote()
        {
            var sim = FacilityDeskKit.New();
            Assert.IsTrue(GaugeCovers.StartsOpen(sim, Gauge.Alarm, 1) && GaugeCovers.StartsOpen(sim, Gauge.Exposure, 1));
            FacilityDeskKit.Raid(sim, sim.NextLiberationSector(sim.S.Liberation.CurrentRegion).Id, false);
            sim.S.Alarm = 0; // kurulum: karartma düşürdü
            Assert.IsTrue(GaugeCovers.StartsOpen(sim, Gauge.Alarm, -1), "eski dosya: kaybedilmiş baskın");
            Assert.IsFalse(GaugeCovers.StartsOpen(sim, Gauge.Alarm, 0), "yeni dosya kendi notunu izler");
            Assert.IsFalse(GaugeCovers.StartsOpen(sim, Gauge.Exposure, -1));
            sim.ShelterEvents.Log.Add(new ShelterEventLogEntry { Kind = "ifsa" });
            Assert.IsTrue(GaugeCovers.StartsOpen(sim, Gauge.Exposure, -1), "eski dosya: günlükte ifşa");
            Assert.IsFalse(GaugeCovers.StartsOpen(sim, Gauge.Exposure, 0));
            sim.Shelter.Exposure = 2;
            Assert.IsTrue(GaugeCovers.StartsOpen(sim, Gauge.Exposure, 0), "değeri görünen gösterge kayıttan örtülü gelmez");
        }

        static string Plain(string rich) => Regex.Replace(rich, "<[^>]+>", " ").Replace("  ", " ");

        [TestCase(DeskLang.Tr, "10 olunca YZ karşı saldırır.|+0,5 her vardiya|+1 kaybedilen baskın|−2 karartma", "6 olunca YZ sığınağı bulur.|+1 görmezden gelinen iz|+2 sabotaj|−1 sorgu", "YZ ALARMI hızlandı (+0,5).")]
        [TestCase(DeskLang.En, "At 10 the AI counter-attacks.|+0.5 every shift|+1 lost raid|−2 blackout", "At 6 the AI finds the shelter.|+1 ignored trace|+2 sabotage|−1 interrogation", "AI ALARM sped up (+0.5).")]
        public void Note_SaysTheThreshold_AndWhatMovesTheNumber(DeskLang lang, string alarm, string exposure, string faster)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = Simulation.NewGame(79, new Balance { shelterEventsEnabled = true });
            string[] Rows(Gauge g) => GaugeNote.Text(sim, g).Split('\n').Select(l => Regex.Replace(Plain(l), " +", " ").Trim()).ToArray();
            CollectionAssert.AreEqual(alarm.Split('|'), Rows(Gauge.Alarm));
            CollectionAssert.AreEqual(exposure.Split('|'), Rows(Gauge.Exposure));
            sim.Shelter.Exposure = 3;
            CollectionAssert.AreEqual(exposure.Split('|').Append(faster), Rows(Gauge.Exposure));
            Assert.AreEqual(1, sim.AlarmPerShift, 1e-9, "ifşa 3: vardiya başına yarım daha");
            CollectionAssert.AreEqual(alarm.Replace("+0,5", "+1").Replace("+0.5", "+1").Split('|'), Rows(Gauge.Alarm), "alarm kâğıdı gerçekten artacak kadarını yazar");
        }

        [Test]
        public void Scene_Covers_StandInFrontOfTheirGauges_AndTheNoteFits([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var scene = EditorSceneManager.OpenScene(DeskSpriteManifest.Root + "/Scenes/DeskGame.unity", OpenSceneMode.Additive);
            try
            {
                var gauges = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SiginakGauges>(true)).Single();
                foreach (var (gauge, at, light, prefix) in new[]
                {
                    (Gauge.Alarm, new Vector3(-0.456f, 1.078f, 2.30f), new Vector3(-0.226f, 1.088f, 2.12f), "ortu_alarm_"),
                    (Gauge.Exposure, new Vector3(0.3375f, 1.0745f, 2.30f), new Vector3(0.109f, 1.103f, 2.18f), "ortu_ifsa_"),
                })
                {
                    var part = gauges.PartOf(gauge);
                    Assert.IsTrue(part.cover != null && part.frame != null && part.top != null && part.target != null, gauge + " bağları");
                    Assert.Less(Vector3.Distance(at, part.cover.transform.position), 1e-4f, gauge + " örtünün yeri");
                    Assert.AreEqual(Quaternion.identity, part.cover.transform.rotation);
                    Assert.AreEqual(Vector3.one, part.cover.transform.lossyScale);
                    var glow = (Renderer)new SerializedObject(part.cover).FindProperty("glow").objectReferenceValue;
                    Assert.Less(Vector3.Distance(light, glow.transform.position), 1e-4f, gauge + " ışığın yeri");
                    Assert.AreEqual(16, part.cover.PoseCount);
                    for (int i = 0; i < 16; i++) Assert.AreEqual(prefix + i.ToString("00"), part.cover.PoseMesh(i).name);
                    Assert.IsTrue(part.cover.GetComponent<Collider>() == null, "örtü tıklanmaz");

                    part.cover.Rest();
                    Assert.AreEqual(0, part.cover.Pose);
                    part.cover.Step(0.2175f);
                    Assert.AreEqual(1, part.cover.Glow, 1e-3f, "ilk yanış");
                    part.cover.Step(0.435f);
                    Assert.AreEqual(0, part.cover.Glow, 1e-3f, "iki yanışın arası");
                    part.cover.Step(0.88f);
                    Assert.AreEqual((0, 0f), (part.cover.Pose, part.cover.Glow), "inerken ışık yok");
                    part.cover.Step(1.38f);
                    Assert.AreEqual(15, part.cover.Pose);
                    part.cover.Step(1.41f);
                    Assert.AreEqual(-1, part.cover.Pose, "kumaş kayboldu");
                    part.cover.Rest();
                }
                // Kâğıdın eni 300, iç payı 12: hiçbir satır kırılmaz, sayı 44 px'lik sütunda sağa dayalı
                var line = (TMP_Text)new SerializedObject(scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<HoverTag>(true)).First(h => h.name == "SiginakHud")).FindProperty("line").objectReferenceValue;
                var sim = FacilityDeskKit.New();
                sim.Shelter.Exposure = 3;
                line.gameObject.SetActive(true);
                line.rectTransform.anchorMin = line.rectTransform.anchorMax = new Vector2(0, 1);
                line.rectTransform.sizeDelta = new Vector2(276, 200); // kâğıdın 300 px eni, iki yanda 12
                foreach (Gauge g in System.Enum.GetValues(typeof(Gauge)))
                {
                    string text = GaugeNote.Text(sim, g);
                    var info = line.GetTextInfo(text);
                    Assert.AreEqual(text.Split('\n').Length, info.lineCount, g + " satırı kırılmaz");
                    Assert.LessOrEqual(line.GetPreferredValues(text, 10000, 10000).x, 276, g.ToString());
                    var numbers = info.characterInfo.Take(info.characterCount).Where(c => c.fontAsset != null && c.fontAsset.name.StartsWith("CP-Bold")).GroupBy(c => c.lineNumber).ToList();
                    Assert.AreEqual(3, numbers.Count, "üç sayı kalın");
                    float left = info.characterInfo[0].origin;
                    foreach (var n in numbers) Assert.AreEqual(44, n.Last().xAdvance - left, 1.5f, "sütunun sağı");
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
