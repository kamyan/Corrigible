using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Desk.EditorTools;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// KOS aşama 8 (ikinci tur kararları, inceleme sonrası): CRT masasındaki telsiz. Telsiz ve altındaki cihaz kapı kanadının
    /// süpürmesinden çekildi; ahize kordonu hiçbir konumda hem kanattan hem CRT'den uzak kalamadığı için (CRT camını deliyor ya da
    /// ekran metninin önünden geçiyordu) <c>SM_Radio</c>'nun LOD'ları kordonsuz türev mesh'lerle (<c>SceneMeshes/Radio</c>) çizilir.
    /// Sahne açıkken (kullanıcının sahnesi) atlanır; sahne kaydedilmeden kapatılır.
    /// <para>
    /// Ek 4 · E3 2 (Ek4-S44, cevap Q4; K36): ölçer cihazı (eski <c>Radio/SM_Device_1</c>) CRT'nin ayağı oldu (<c>CRT/Ayak</c>); telsiz kökünde
    /// yalnız <c>SM_Radio</c> ve kadran ışığı kaldı. Telsiz masanın arka yükseltisine indi, yeri <c>layout3d.crt.radio.localPos</c>. Savlar
    /// telsize iner; CRT'nin tabanı ayağın üst yüzünde (± 2 mm).
    /// </para>
    /// <para>
    /// Ek 4 · E3 düzen (geliştiricinin 3 Aralık talimatı): masanın yükseltisi silindi; telsiz yalnız aşağı indi (E2'deki x, z; tabanı CRT
    /// masasının üst yüzünde, kök y 0,7154); CRT E2 yerinde, ayağın üstünde.
    /// </para>
    /// </summary>
    public sealed class KosStage8SceneTests
    {
        const string Path = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        const string RadioMeshes = "Assets/Corrigible/Desk/Art/Rev3/SceneMeshes/Radio/";

        Scene scene, previous;
        bool userScene, opened;
        JObject tokens;

        [OneTimeSetUp]
        public void Prepare()
        {
            var existing = SceneManager.GetSceneByPath(Path);
            userScene = existing.IsValid() && existing.isLoaded;
            previous = SceneManager.GetActiveScene();
            tokens = JObject.Parse(File.ReadAllText(SiginakThemeSetup.TokensPath));
        }

        [OneTimeTearDown]
        public void CloseWithoutSaving()
        {
            if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }

        void RequireScene()
        {
            if (userScene) Assert.Ignore("Sahne doğrulaması boş sahne açıkken çalıştırılmalı; kullanıcının açık sahnesine dokunulmadı.");
            if (opened) return;
            scene = EditorSceneManager.OpenScene(Path, OpenSceneMode.Additive);
            opened = true;
        }

        Transform Named(string name, string parent)
            => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .Single(t => t.name == name && t.parent != null && t.parent.name == parent);

        /// <summary>Kök altındaki LOD0 köşeleri, dünya uzayında (telsiz kökünde E3 2'den beri yalnız telsiz).</summary>
        static List<Vector3> Lod0Points(Transform radio)
            => radio.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name.EndsWith("_LOD0"))
                .SelectMany(f => f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v))).ToList();

        [Test]
        public void Radio_DrawsCordlessDerivedMeshes_AtDecidedPlace()
        {
            RequireScene();
            var radio = Named("Radio", "CRT desk");
            // Kapıdan uzağa: masa ekseninde 9,3 cm geri ve 2,7 cm sola (aşama 7 konumu 0,235; 0,155); kanatla 1 cm, CRT ile 1 cm pay.
            // Ek 4 · E3 2: yükseltinin üstüne indi ve yeni CRT'nin arkasına geçti (y 0,87 → 0,8254, z 0,248 → 0,3993); ikinci kupaya yer
            // açmak için 10 cm sola (x 0,208 → 0,108); düzeltmede 2 cm sağa (0,128: K1'de sol ucu CRT'nin solundan görünmesin, kupa döndü).
            // Ek 4 · E3 düzen: yükselti silindi, telsiz E2'deki x, z'sine (0,208; 0,248) ve masanın üst yüzüne indi (kök y 0,7154)
            var want = (JArray)tokens["layout3d"]["crt"]["radio"]["localPos"];
            Assert.Less(Vector3.Distance(new Vector3((float)want[0], (float)want[1], (float)want[2]), radio.localPosition), 1e-4f,
                "telsiz kökünün yeri (layout3d.crt.radio.localPos): " + radio.localPosition.ToString("F4"));
            Assert.IsNull(radio.Find("SM_Device_1"), "ölçer cihazı telsiz kökünde değil (CRT'nin ayağı)");
            var lods = radio.Find("SM_Radio").GetComponentsInChildren<MeshFilter>(true);
            Assert.AreEqual(5, lods.Length, "SM_Radio LOD0–4");
            foreach (var f in lods)
            {
                string path = AssetDatabase.GetAssetPath(f.sharedMesh);
                Assert.AreEqual(RadioMeshes + f.name + "_NoCord.asset", path, f.name + ": kordonsuz türev mesh");
                // Kordon gövdenin solundan sarkıyordu (kök yerelinde x ≈ −0,42); gövde −0,24'ten sola geçmez
                float minX = f.sharedMesh.vertices.Min(v => radio.InverseTransformPoint(f.transform.TransformPoint(v)).x);
                Assert.Greater(minX, -0.25f, f.name + ": gövdeden sola sarkan parça (kordon) kalmamalı");
            }
            var lodGroup = radio.Find("SM_Radio").GetComponent<LODGroup>();
            Assert.IsNotNull(lodGroup);
            Assert.AreEqual(5, lodGroup.GetLODs().Length);
        }

        [Test]
        public void Radio_ClearOfCrt()
        {
            RequireScene();
            var desk = Named("CRT", "CRT desk").parent;
            var radio = Named("Radio", "CRT desk");
            var tv = Named("CRT", "CRT desk").GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == "SM_TV_2_LOD0");
            var lo = Vector3.positiveInfinity; var hi = Vector3.negativeInfinity;
            foreach (var v in tv.sharedMesh.vertices)
            {
                var p = desk.InverseTransformPoint(tv.transform.TransformPoint(v));
                lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
            }
            const float margin = 0.005f;
            var inside = Lod0Points(radio).Select(desk.InverseTransformPoint)
                .Count(p => p.x > lo.x - margin && p.x < hi.x + margin && p.y > lo.y - margin && p.y < hi.y + margin && p.z > lo.z - margin && p.z < hi.z + margin);
            Assert.AreEqual(0, inside, "telsiz köşesi CRT kutusuna 5 mm'den yakın");
            // Ek 4 · E3 2: CRT'nin tabanı ayağın (ölçer cihazı × 0,6) üst yüzünde, ± 2 mm
            var stand = Named("Ayak", "CRT").GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == "SM_Device_1_LOD0");
            float standTop = stand.sharedMesh.vertices.Max(v => stand.transform.TransformPoint(v).y);
            float crtBase = tv.sharedMesh.vertices.Min(v => tv.transform.TransformPoint(v).y);
            Assert.AreEqual(standTop, crtBase, 0.002f, "CRT tabanı (" + crtBase.ToString("0.0000") + ") ayağın üstünde (" + standTop.ToString("0.0000") + ")");
        }

        [Test]
        public void Radio_DoorLeafSweep_KeepsOneCentimetre()
        {
            RequireScene();
            var door = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DoorProp>(true)).Single();
            var leaf = door.Leaf;
            var parts = leaf.GetComponentsInChildren<MeshFilter>(true).Where(f => f.transform.parent == leaf && f.sharedMesh != null).ToList();
            Assert.That(parts.Select(f => f.name), Does.Contain("LeafMesh"));
            var points = Lod0Points(Named("Radio", "CRT desk"));
            Assert.Greater(points.Count, 5000);
            float closest = float.MaxValue; int at = -1;
            for (int a = 0; a <= 95; a++)
            {
                // Rev6 A3 (3.14, Kararlar 8): kanadın pozu DoorProp'tan (dışa açılışta dış menteşe çizgisi etrafında; yoksa eski pivot)
                door.LeafPose(a, out var leafPos, out var leafRot);
                var toLeaf = Matrix4x4.TRS(leafPos, leafRot, leaf.localScale).inverse * leaf.parent.worldToLocalMatrix;
                foreach (var f in parts)
                {
                    var toPart = Matrix4x4.TRS(f.transform.localPosition, f.transform.localRotation, f.transform.localScale).inverse * toLeaf;
                    var b = f.sharedMesh.bounds;
                    foreach (var w in points)
                    {
                        var p = toPart.MultiplyPoint3x4(w);
                        // Kutunun dışındaki nokta için en büyük eksen açıklığı (> 0: değmiyor; mesh kutusu kanattan büyük, temkinli)
                        float gap = Mathf.Max(Mathf.Max(b.min.x - p.x, p.x - b.max.x), Mathf.Max(Mathf.Max(b.min.y - p.y, p.y - b.max.y), Mathf.Max(b.min.z - p.z, p.z - b.max.z)));
                        if (gap < closest) { closest = gap; at = a; }
                    }
                }
            }
            Assert.GreaterOrEqual(closest, 0.01f, "kanat " + at + "°'de telsize/cihaza 1 cm'den yakın");
        }
    }
}
