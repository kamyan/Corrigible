using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>25 Aralık 2026 · Baskının arka planındaki yeşil CRT paraziti (<see cref="RaidCrtStatic"/>, <c>CrtStatic.shader</c>).</summary>
    public sealed class RaidCrtStaticTests
    {
        const string Folder = "Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/";

        [Test]
        public void Shaders_Compile_AndShareTheNoise()
        {
            foreach (var name in new[] { "CrtStatic.shader", "CrtReveal.shader" })
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(Folder + name); Assert.IsNotNull(shader, name); Assert.IsFalse(ShaderUtil.ShaderHasError(shader), name);
            }
            foreach (var file in new[] { "CrtStatic.shader", "CrtRevealCore.hlsl" })
            {
                string text = System.IO.File.ReadAllText(Folder + file); StringAssert.Contains("CrtNoise.hlsl", text, file); StringAssert.Contains("CrtStaticLight(", text, file); StringAssert.Contains("CrtPhosphor(", text, file);
            }
        }

        [Test]
        public void Scene_PlaneLiesOnTheTable_UnderTheBoard()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Corrigible/Scenes/Baskin.unity");
            try
            {
                var roots = scene.GetRootGameObjects(); var crt = roots.SelectMany(r => r.GetComponentsInChildren<RaidCrtStatic>(true)).Single();
                var table = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Single(t => t.name == "SteelTable");
                Assert.IsTrue(crt.gameObject.activeInHierarchy && crt.enabled); Assert.IsNotNull(crt.Surface); Assert.AreEqual(table.localScale, crt.transform.localScale);
                float up = crt.transform.position.y - table.position.y; Assert.That(up, Is.GreaterThan(0).And.LessThan(.05f), "masanın hemen üstünde");
                Assert.AreEqual(Folder + "CrtStatic.mat", AssetDatabase.GetAssetPath(crt.Surface.sharedMaterial)); Assert.AreEqual("Corrigible/Raid/CrtStatic", crt.Surface.sharedMaterial.shader.name);
                Assert.Less(crt.Surface.sharedMaterial.renderQueue, 3000, "tahtanın saydam işaretlerinden önce"); Assert.IsNull(crt.GetComponent<Collider>(), "ışın tutmaz");
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, crt.Surface.shadowCastingMode);
                Assert.AreEqual("MainCamera", ((Camera)new SerializedObject(crt).FindProperty("view").objectReferenceValue).tag);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        /// <summary>Geçişte parazit tahtanın fosfor hâline karışmaz; gerçek renk başlamadan önce tam görünür.</summary>
        [Test]
        public void Reveal_StaticIsFullBeforeTheRealColours()
        {
            Assert.AreEqual(0, CrtRevealTimeline.StaticIn(5)); Assert.AreEqual(0, CrtRevealTimeline.Colour(5.45f)); Assert.AreEqual(1, CrtRevealTimeline.StaticIn(5.45f), 1e-4f);
            Assert.AreEqual(1, CrtRevealTimeline.StaticIn(CrtRevealTimeline.End));
        }

        [Test]
        public void Follow_ContinuesFromTheRevealsMoment()
        {
            RaidCrtStatic.Follow(12.5f, 1); Assert.AreEqual(12.5f, RaidCrtStatic.Seconds, .05f);
        }
    }
}
