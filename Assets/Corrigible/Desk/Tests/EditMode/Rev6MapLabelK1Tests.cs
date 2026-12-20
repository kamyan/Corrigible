using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 Aşama 3 · 3.9 (S33): üretilmiş haritanın bölge adları K1'den okunur. Ölçü, adın em'inin K1 kamerasında satır yönündeki
    /// (yatay) izdüşümü: her tohumda her ad ≥ <c>space.mapGen.labelMinScreenPxK1</c> (14 px). Kâğıt masada yattığı için dikey
    /// izdüşüm bakış açısıyla kısalır; yalnız loglanır (plan_k1-harita-ifsa §3.1 karar). Ad kutusunun iki ucu kadrajda; bağlanınca
    /// ad tam yazılır (TR ve EN; "…" yok). Sahne eklemeli açılır, kaydedilmeden kapanır; kullanıcının sahnesi açıkken atlanır.
    /// </summary>
    public sealed class Rev6MapLabelK1Tests
    {
        const string Path = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        /// <summary>K1'de anahtar rayının örttüğü bant (harita y; bilgi, iddia yok).</summary>
        const float KeyRailY = 914;

        Scene scene, previous;
        bool userScene, opened;
        LiberationMapLayer layer;
        Dictionary<LiberationRegionMarks, bool> active;

        [OneTimeSetUp]
        public void Prepare()
        {
            var existing = SceneManager.GetSceneByPath(Path);
            userScene = existing.IsValid() && existing.isLoaded;
            previous = SceneManager.GetActiveScene();
        }

        [OneTimeTearDown]
        public void CloseWithoutSaving()
        {
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            if (layer != null) layer.SetMap(null);
            if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }

        [TearDown]
        public void Restore()
        {
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            if (layer == null) return;
            // Bağlama kökleri açıp kapatır (Bind(null) çocukları da kapatır, kullanılmaz): kökler geri, dünya haritası geri
            if (active != null) foreach (var kv in active) if (kv.Key != null) kv.Key.gameObject.SetActive(kv.Value);
            layer.SetMap(WorldMap.Generate(79));
        }

        void RequireScene()
        {
            if (userScene) Assert.Ignore("Sahne doğrulaması boş sahne açıkken çalıştırılmalı; kullanıcının açık sahnesine dokunulmadı.");
            if (opened) return;
            scene = EditorSceneManager.OpenScene(Path, OpenSceneMode.Additive);
            opened = true;
            layer = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<LiberationMapLayer>(true)).Single();
        }

        [TestCase(1u)]
        [TestCase(7u)]
        [TestCase(13u)]
        [TestCase(42u)]
        [TestCase(79u)]
        [TestCase(100u)]
        public void Labels_K1_HorizontalEmAtLeastMinimum_NamesFull(uint seed)
        {
            RequireScene();
            var th = SiginakTheme.Active;
            float min = th != null ? th.NumberOf("space.mapGen.labelMinScreenPxK1", 14) : 14;
            var sim = Simulation.NewGame(seed, new Balance { shelterEventsEnabled = false, liberationMapGen = 1 });
            active = layer.Regions.Where(m => m != null).ToDictionary(m => m, m => m.gameObject.activeSelf);
            layer.SetMap(sim.Map);
            Assert.IsNotNull(layer.Layout, "üretilmiş haritanın yerleşimi");
            var rig = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SiginakCameraRig>(true)).Single();
            var cam = Rev6K1Camera.Make(rig);
            Assert.IsNotNull(cam, "K1 yuvası");
            var failures = new List<string>();
            float minH = float.MaxValue, minV = float.MaxValue;
            string minHId = "-", minVId = "-";
            int underRail = 0;
            try
            {
                foreach (var p in layer.Layout.Placements.Values)
                {
                    var c = layer.MapToWorld(p.Label);
                    float h = Rev6K1Camera.Px(cam, c, layer.MapToWorld(p.Label + new Vector2(p.FontSize, 0)));
                    float v = Rev6K1Camera.Px(cam, c, layer.MapToWorld(p.Label - new Vector2(0, p.FontSize)));
                    if (h < minH) { minH = h; minHId = p.Id; }
                    if (v < minV) { minV = v; minVId = p.Id; }
                    if (h < min) failures.Add($"tohum {seed} {p.Id}: punto {p.FontSize}, y {p.Label.y:0}: K1 yatay em {h:0.0} px < {min}");
                    float half = Mathf.Max(p.LabelBox.x, p.FontSize) * 0.5f;
                    foreach (var end in new[] { p.Label - new Vector2(half, 0), p.Label + new Vector2(half, 0) })
                        if (!Rev6K1Camera.InFrame(cam, layer.MapToWorld(end))) failures.Add($"tohum {seed} {p.Id}: ad kutusunun ucu {end} K1 kadrajı dışında");
                    if (p.Label.y > KeyRailY) underRail++;
                }
            }
            finally { Rev6K1Camera.Release(cam); }
            Debug.Log($"[Rev6MapLabelK1Tests] tohum {seed}: yatay en az {minH:0.0} ({minHId}), dikey en az {minV:0.0} ({minVId}); anahtar rayı altında (y>{KeyRailY}) {underRail} ad");

            // Ad tam (iki dil): bağlanınca etiketin metni bölgenin adının büyük harfi; iki satıra bölünse de kısalmaz
            foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
            {
                DeskLoc.Instance.SetLanguage(lang);
                var state = LiberationMapBuilder.Build(sim);
                layer.Bind(state);
                foreach (var m in layer.Regions)
                {
                    if (m == null) continue;
                    var s = state.Find(m.RegionId);
                    if (s == null) continue;
                    var label = new SerializedObject(m).FindProperty("label").objectReferenceValue as TMP_Text;
                    Assert.IsNotNull(label, m.RegionId + ": etiket");
                    string want = DeskText.Upper(s.Name);
                    string got = label.text ?? "";
                    if (got.Contains("…")) failures.Add($"tohum {seed} {lang} {m.RegionId}: ad kısaltılmış “{got}”");
                    string Squash(string x) => new string(x.Where(ch => !char.IsWhiteSpace(ch)).ToArray());
                    if (Squash(got) != Squash(want)) failures.Add($"tohum {seed} {lang} {m.RegionId}: ad “{got}”, beklenen “{want}”");
                }
            }
            Assert.IsEmpty(failures, string.Join("\n", failures.Take(30)));
        }
    }
}
