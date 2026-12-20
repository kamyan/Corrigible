using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static Corrigible.Desk.Tests.FacilityMovesTestKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis aşama 12, parça P4b (aşama 12 tasarımı §11.4, §11.6): Katar ve Yalpa'nın sahne ve asset bağları. İki yeni renk
    /// (<c>RaidPieceLibrary.hazardBrink</c>, <c>hazardTilt</c>; asset ve C# yedeği aynı); tahtanın <c>brink</c>, <c>tilt</c>, <c>tilt_next</c>
    /// kenar dalları ve <c>slide</c> hattı kendi çizgileriyle çizilir, bilinmeyen tür yolundan kesik grafit çerçeveye düşmez ("Hazard mark"
    /// yok); "YALPA n" etiketi taşıyıcı karede tek kâğıt. Sahne ve prefab değişmez: Baskin.unity eklemeli açılır, kaydedilmez. Boş sahne
    /// açıkken koşar. Ek 5 (Ek5-A7a): şartlı oda kanadın tek odası (saldırı odası).
    /// </summary>
    public sealed class FacilityConditionSceneTests
    {
        const string LibraryPath = "Assets/Corrigible/Settings/RaidPieceLibrary.asset";

        static void AssertColor(Color expected, Color actual, string what)
        {
            Assert.AreEqual(expected.r, actual.r, 0.002f, what + " r");
            Assert.AreEqual(expected.g, actual.g, 0.002f, what + " g");
            Assert.AreEqual(expected.b, actual.b, 0.002f, what + " b");
            Assert.AreEqual(1, actual.a, 0.002f, what + " a");
        }

        [Test]
        public void HazardColors_Set_AssetAndFallback()
        {
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(LibraryPath);
            Assert.IsNotNull(lib);
            var brink = new Color(0xA9 / 255f, 0x52 / 255f, 0x0A / 255f);
            var tilt = new Color(0x2C / 255f, 0x6E / 255f, 0x73 / 255f);
            AssertColor(brink, lib.hazardBrink, "asset hazardBrink #A9520A");
            AssertColor(tilt, lib.hazardTilt, "asset hazardTilt #2C6E73");
            var fresh = ScriptableObject.CreateInstance<RaidPieceLibrary>();
            try
            {
                AssertColor(brink, fresh.hazardBrink, "C# yedeği hazardBrink");
                AssertColor(tilt, fresh.hazardTilt, "C# yedeği hazardTilt");
            }
            finally { Object.DestroyImmediate(fresh); }
        }

        static int ActiveMarks(RaidBoard3D board) => board.GetComponentsInChildren<Transform>(false).Count(t => t.name == "Hazard mark");

        static void WithRoom(string region, System.Action<LiveRaidDataSource, RaidBoard3D> body, System.Action<Simulation> before = null)
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            var lang = DeskLoc.Instance.Lang;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                var sim = FacilityDeskKit.Reach(79, region);
                before?.Invoke(sim);
                FacilityDeskKit.StartFirst(sim);
                live.OpenFacilityForValidation(sim);
                // Ek 5 (Ek5-A7a): kanadın tek odası (saldırı odası) şartlı; giriş odası ve GEÇ yok. Hedefler alt satırın sağına (Plain)
                var B = live.State;
                Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index, "saldırı odası açıldı");
                FacilityDeskKit.Calm(B); Floor(B); Plain(B, Baskin.N - 1); Park(B);
                Republish(live);
                body(live, board);
            }
            finally { DeskLoc.Instance.SetLanguage(lang); EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Ters sınama hedefi: <c>brink</c> dalı yokken kenar turnike kolu gibi (tür "edge") çizilirdi; işaret türü olsaydı kesik
        /// grafit çerçeveye düşerdi. Ek5-G5'ten beri kenar zemin örtüsüyle (<see cref="RaidFloorOverlays"/>).</summary>
        [Test]
        public void Katar_BrinkEdges_OwnStrokes_NoFallbackFrame()
        {
            WithRoom("na", (live, board) =>
            {
                var B = live.State;
                Assert.AreEqual("katar", B.Ev?.Id);
                int edges = Baskin.Hazards(B).Edges.Count(e => e.Kind == "brink");
                Assert.Greater(edges, 0);
                // Ek5-G5: kenar tasarımın zemin örtüsüyle (şerit), kare başına bir kez; örtüsüz vektör (kare başına çizgi ve tırnak) RaidFloorOverlaysTests'te
                Assert.AreEqual(edges, board.HazardShownCount("brink"), "her kenar karesi şeritte bir kez");
                Assert.Greater(board.GetComponentsInChildren<Transform>(false).Count(t => t.name == "Floor overlay brink"), 0, "kenar şeridi");
                Assert.AreEqual(0, board.HazardShownCount("edge"), "turnike kolu yok");
                Assert.AreEqual(0, ActiveMarks(board), "kesik grafit çerçeve (bilinmeyen tür) yok");
            });
        }

        [Test]
        public void Yalpa_TiltArrowsLabelAndSlideLines_NoFallbackFrame()
        {
            WithRoom("oc", (live, board) =>
            {
                var B = live.State;
                Assert.AreEqual("yalpa", B.Ev?.Id);
                Assert.Greater(Baskin.Hazards(B).Edges.Count(e => e.Kind == "tilt_next"), 0, "Core: gelecek turun kenarı");
                // Ek5-G6: çelikte kenar okları ekran katmanında (A11'in köşeli oku; gelecek turda soluk), 3B çizgi yok. Düzeltme: tasarım
                // (astates8.js:174, v 0–7) kenarın her satırına ok çiziyor, duvar satırına da; Core'un kenarı yalnız yönü ve türü verir
                int col = Baskin.N;
                var edges = board.RuleArrows.Where(r => r.Shape == RaidIntentLayer.RuleShape.Edge).ToList();
                Assert.AreEqual(col, edges.Count, "batı kenarının her satırında soluk ok");
                Assert.AreEqual(col, edges.Select(r => Mathf.Round(r.From.z * 100)).Distinct().Count(), "satır başına bir ok");
                Assert.IsTrue(edges.All(r => r.Faded), "gelecek tur: soluk");
                Assert.AreEqual(1, board.HazardShownCount("tilt_next"), "YALPA 2 etiketi (3B ok yok)");
                Assert.AreEqual(0, ActiveMarks(board), "önceki tur: kesik grafit çerçeve yok");
                Assert.AreEqual(0, board.HazardShownCount("slide"));
                Assert.AreEqual(0, board.RuleArrows.Count(r => r.Shape == RaidIntentLayer.RuleShape.Arrow));

                Put(Team(B, "ana"), 0, 3);
                Machine(B, 4, 3);
                Baskin.CellAt(B, 2, 2).O = new Baskin.Obj { K = "hurda", Hp = 2, Max = 2 };
                B.Turn = 2;
                Republish(live);
                var lines = Baskin.Slides(B);
                Assert.Greater(lines.Count(l => !l.Hit), 0);
                Assert.Greater(lines.Count(l => l.Hit), 0);
                // Ek5-G6 (A11): kayma okları ekran katmanında, çarpan da varış karesine kadar (−1 kural hasarı kutusunda); 3B hat yok
                var arrows = board.RuleArrows.Where(r => r.Shape == RaidIntentLayer.RuleShape.Arrow).ToList();
                Assert.AreEqual(lines.Count, arrows.Count, "her kayma bir ok");
                foreach (var l in lines)
                    Assert.IsTrue(arrows.Any(r => r.From == RaidBoard3D.W(l.X, l.Y) && r.To == RaidBoard3D.W(l.X2, l.Y2)), "ok " + l.X + "," + l.Y + " → " + l.X2 + "," + l.Y2);
                Assert.AreEqual(0, board.HazardShownCount("slide"), "3B hat yok");
                var tilts = board.RuleArrows.Where(r => r.Shape == RaidIntentLayer.RuleShape.Edge).ToList();
                Assert.AreEqual(col, tilts.Count, "kenarın her satırında"); Assert.IsTrue(tilts.All(r => !r.Faded), "yatış turu: koyu oklar");
                Assert.AreEqual(1, board.HazardShownCount("tilt"), "YALPA 1 etiketi");
                Assert.AreEqual(0, board.HazardShownCount("tilt_next"));
                // Kural hasarı: çarpacak her birimin yanında şeridin renginde kutu (Core'un uyarısı)
                var hurt = Baskin.Hazards(B).Warnings.Where(w => w.Damage > 0 && B.Units.Any(u => u.Id == w.Unit && Baskin.OnBoard(u))).Select(w => w.Unit).ToList();
                CollectionAssert.AreEquivalent(hurt, board.RuleDamageBoxes.Select(b => b.unit), "kural hasarı kutuları");
                Assert.IsTrue(board.RuleDamageBoxes.All(b => b.label.Box.ShowsRuleDamage), "şeridin renginde (makinenin kırmızısı değil)");
                // Ek5-G6 düzeltmesi: kutular künye ve etiketlerin altında (tasarım rdmg'yi etiketlerden önce çizer, sa8.js:61, :82)
                var canvas = board.RuleDamageBoxes.First().label.Box.transform.parent;
                int top = board.RuleDamageBoxes.Max(b => b.label.Box.transform.GetSiblingIndex());
                var tags = canvas.Cast<Transform>().Where(t => t.name == "Hazard tag" || t.name == "Unit HP").ToList();
                Assert.Greater(tags.Count, 0);
                Assert.IsTrue(tags.All(t => t.GetSiblingIndex() > top), "kural hasarı kutusu etiketlerin altında");
                Assert.AreEqual(0, ActiveMarks(board), "yatış turu: kesik grafit çerçeve yok");

                // Ek5-Y3 (A11): çapa robotu uzmanı önce çeker; ok çekildiği kareden çapaya, şimdiki karesinden ok yok
                var pulled = Team(B, "ana");
                for (int x = 0; x < Baskin.N; x++) { var c = Baskin.CellAt(B, x, 3); c.T = "floor"; c.O = null; c.Shutter = c.Crate = false; c.Vent = 0; }
                foreach (var u in B.Units.Where(u => Baskin.OnBoard(u) && u.Y == 3 && u.Id != pulled.Id)) u.Y = 6;
                Put(pulled, 2, 3);
                var anchor = Machine(B, 5, 3); anchor.Type = "capa"; anchor.Order = 1; anchor.Intent = new Baskin.Intent { Kind = "pull", Dir = 3 };
                B.Turn = 4;
                Republish(live);
                arrows = board.RuleArrows.Where(r => r.Shape == RaidIntentLayer.RuleShape.Arrow).ToList();
                Assert.AreEqual(Baskin.Slides(B).Count, arrows.Count, "her kayma bir ok (çekişle)");
                Assert.AreEqual(1, arrows.Count(r => r.From == RaidBoard3D.W(4, 3) && r.To == RaidBoard3D.W(5, 3)), "ok çekildiği kareden çapaya");
                Assert.IsFalse(arrows.Any(r => r.From == RaidBoard3D.W(2, 3)), "şimdiki karesinden ok yok");
                Assert.IsTrue(board.RuleDamageBoxes.Any(b => b.unit == anchor.Id), "vurulan çapanın −1 kutusu");
            });
        }
    }
}
