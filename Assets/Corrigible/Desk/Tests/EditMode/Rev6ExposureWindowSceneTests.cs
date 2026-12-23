using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 Aşama 3 · 3.8 (S72): kaydedilmiş <c>DeskGame</c>'de İFŞA panosunun penceresi (tek seferlik <c>Rev6A3K1HaritaIfsaOnce</c>'un
    /// kurduğu; Ek 4 · E2 2e'de alt yuva olarak yeniden konumlandı ve ölçeklendi). Bağlar ve yazı ayarları, K1'de satırların okunurluğu ve
    /// TR/EN en uzun satırların sığması, kutunun YZ ALARMI'nın sağında aynı satırda durması (2d/2e), raf ve komşularla boşluğu, tepe lambası
    /// ve çarpıştırıcının çerçeveyi kaplaması. Kullanıcının sahnesi açıkken atlanır; sahne kaydedilmeden kapanır.
    /// </summary>
    public sealed class Rev6ExposureWindowSceneTests
    {
        const string Path = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";

        Scene scene, previous;
        bool userScene, opened;

        static SiginakTheme T => SiginakTheme.Active;
        static float N(string k, float f) => T != null ? T.NumberOf(k, f) : f;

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

        T1 One<T1>() where T1 : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T1>(true)).Single();
        IEnumerable<Transform> All() => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true));

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (var p = t; p != null; p = p.parent) parts.Insert(0, p.name);
            return string.Join("/", parts);
        }

        static Color Ink() => T != null && T.TryGet("exposure.window.ink", out Color c) ? c : new Color32(0xFF, 0x3A, 0x22, 0xFF);

        Transform Frame(ExposurePanel panel)
        {
            var frame = panel.transform.Find("ExposureBoard/Frame");
            Assert.IsNotNull(frame, "ExposureBoard/Frame");
            return frame;
        }

        static MeshRenderer BodyOf(Transform t)
        {
            Assert.IsNotNull(t);
            var r = t.GetComponentInChildren<MeshRenderer>(true);
            Assert.IsNotNull(r, t.name + " MeshRenderer");
            return r;
        }

        [Test]
        public void Window_Wired_UnderBoardFrame_ThemedAndUnlocalized()
        {
            RequireScene();
            var panel = One<ExposurePanel>();
            var top = panel.WindowTop as TextMeshPro;
            var bottom = panel.WindowBottom as TextMeshPro;
            Assert.IsNotNull(top, "windowTop bağlı ve 3B TextMeshPro");
            Assert.IsNotNull(bottom, "windowBottom bağlı ve 3B TextMeshPro");
            Assert.AreNotSame(top.gameObject, bottom.gameObject, "iki ayrı satır");
            var window = Frame(panel).Find("Window");
            Assert.IsNotNull(window, "ExposureBoard/Frame/Window");
            foreach (var t in new[] { top, bottom })
            {
                Assert.AreSame(window, t.transform.parent, PathOf(t.transform) + ": …/Exposure panel/ExposureBoard/Frame/Window/ altında");
                StringAssert.EndsWith("Exposure panel/ExposureBoard/Frame/Window/" + t.name, PathOf(t.transform));
                Assert.AreEqual("CP-Bold SDF", t.font != null ? t.font.name : null, t.name + ": statik CP-Bold SDF (Türkçe glifler ve ·)");
                Assert.AreSame(t.font.material, t.fontSharedMaterial, t.name + ": fontun kendi ışıksız malzemesi");
                Assert.IsFalse(t.enableAutoSizing, t.name + ": otomatik punto yok");
                Assert.AreEqual(TextWrappingModes.NoWrap, t.textWrappingMode, t.name);
                Assert.IsNull(t.GetComponent<DeskLocText>(), t.name + ": dinamik satır DeskLocText taşımaz");
                Assert.IsTrue(string.IsNullOrEmpty(t.text), t.name + ": sahnede boş (köprü yazar): " + t.text);
                var ink = Ink();
                Assert.Less(Mathf.Abs(t.color.r - ink.r) + Mathf.Abs(t.color.g - ink.g) + Mathf.Abs(t.color.b - ink.b), 0.03f, t.name + ": renk exposure.window.ink");
                Assert.AreEqual(ShadowCastingMode.Off, t.GetComponent<MeshRenderer>().shadowCastingMode, t.name + ": gölge yok");
                Assert.AreEqual(N("exposure.window.emM", 0.037f) * 10f, t.fontSize, 1e-3f, t.name + ": fontSize = emM × 10");
            }
            Assert.Greater(top.transform.position.y, bottom.transform.position.y, "üst satır üstte");
            var glass = window.Find("Window glass");
            Assert.IsNotNull(glass, "Window glass");
            Assert.AreEqual("Exposure window", BodyOf(glass).sharedMaterials[0].name, "camın malzemesi");
        }

        [Test]
        public void Window_K1_Legible_LongestLinesFit()
        {
            RequireScene();
            var panel = One<ExposurePanel>();
            var top = panel.WindowTop as TextMeshPro;
            var bottom = panel.WindowBottom as TextMeshPro;
            Assert.IsNotNull(top);
            Assert.IsNotNull(bottom);
            var cam = Rev6K1Camera.Make(One<SiginakCameraRig>());
            Assert.IsNotNull(cam, "K1 yuvası");
            float min = N("exposure.window.minPxK1", 14);
            var glassB = BodyOf(Frame(panel).Find("Window/Window glass")).bounds;
            try
            {
                foreach (var t in new[] { top, bottom })
                {
                    float em = t.fontSize * t.transform.lossyScale.y * 0.1f;
                    var c = t.rectTransform.TransformPoint(t.rectTransform.rect.center);
                    float px = Rev6K1Camera.Px(cam, c, c + t.transform.up * em);
                    Debug.Log($"[Rev6ExposureWindowSceneTests] {t.name}: K1 {px:0.0} px");
                    Assert.GreaterOrEqual(px, min, t.name + ": K1'de em ≥ exposure.window.minPxK1");
                    var corners = new Vector3[4];
                    t.rectTransform.GetWorldCorners(corners);
                    foreach (var p in corners) Assert.IsTrue(Rev6K1Camera.InFrame(cam, p), t.name + ": K1 kadrajında");
                }
                float glassInner = glassB.size.x - 0.02f;
                var samples = new[]
                {
                    ("KONUM ÇÖZÜLDÜ", new object[0]), ("AÇIK HAT · FİNAL", new object[0]), ("{0} VARDİYA KALDI", new object[] { 2 }),
                    ("SON VARDİYA", new object[0]), ("İFŞA {0}/{1}", new object[] { 12, 6 }),
                };
                foreach (var lang in new[] { Loc.Turkish, Loc.English })
                    foreach (var (src, args) in samples)
                    {
                        string s = string.Format(CultureInfo.InvariantCulture, DeskLoc.Instance.In(src, lang), args);
                        float w = top.GetPreferredValues(s).x * top.transform.lossyScale.x;
                        Assert.LessOrEqual(w, glassInner, $"{lang} “{s}”: camın iç genişliğine sığar");
                        Assert.LessOrEqual(w, top.rectTransform.rect.width * top.transform.lossyScale.x + 1e-4f, $"{lang} “{s}”: satır kutusuna sığar");
                    }
            }
            finally
            {
                Rev6K1Camera.Release(cam);
                top.text = string.Empty;
                bottom.text = string.Empty;
            }
        }

        [Test]
        public void Board_Grown_TopKept_ClearOfNeighbours_ColliderCovers()
        {
            RequireScene();
            var panel = One<ExposurePanel>();
            var frame = Frame(panel);
            var faceB = BodyOf(frame.Find("Face")).bounds;
            var rimB = BodyOf(frame.Find("Rim")).bounds;
            var glassB = BodyOf(frame.Find("Window/Window glass")).bounds;

            // Boyut ve üst kenar
            Assert.AreEqual(N("layout3d.exposureBoard.size[0]", 0.58f), faceB.size.x, 0.003f, "yüzün genişliği token");
            Assert.AreEqual(N("layout3d.exposureBoard.size[1]", 0.226f), faceB.size.y, 0.003f, "yüzün boyu token");
            // Ek 4 · E2 2d/2e: YZ ALARMI çerçevesinin sağında, aynı satırda (tasarım K1); telsiz fişi (alarmın altında, kapalı başlar) de solda kalır
            var alarm = One<AlarmPanel>();
            var alarmB = BodyOf(alarm.transform.Find("AlarmBoard/Body")).bounds;
            var alarmColMax = alarm.GetComponentsInChildren<BoxCollider>(false).Where(c => c.enabled)
                .Select(c => BoxWorld(c).Max(p => p.x)).DefaultIfEmpty(float.MinValue).Max();
            Assert.Greater(rimB.min.x, alarmB.max.x, "çerçeve YZ ALARMI'nın sağında");
            Assert.Greater(rimB.min.x, alarmColMax, "çerçeve YZ ALARMI çarpıştırıcısının sağında");
            Assert.AreEqual(alarmB.center.y, rimB.center.y, 0.005f, "aynı satırda: merkez y farkı ≤ 5 mm");
            var radio = All().FirstOrDefault(t => t.name == "Radio plaque");
            Assert.IsNotNull(radio, "telsiz fişi");
            var brass = radio.Find("Brass");
            Assert.IsNotNull(brass, "Radio plaque/Brass");
            Assert.Less(MeshWorld(brass.GetComponent<MeshFilter>()).Max(p => p.x), rimB.min.x, "telsiz fişi çerçevenin solunda (açılınca üst üste binmez)");

            // Yatay komşular
            var shell = panel.transform.parent;
            var freed = shell.Find("Freed board");
            Assert.IsNotNull(freed, "Shell/Freed board");
            float freedMax = freed.GetComponentsInChildren<Renderer>(false).Where(Solid).Select(r => r.bounds.max.x).DefaultIfEmpty(float.MinValue).Max();
            Assert.Greater(rimB.min.x, freedMax, "çerçeve kurtarılan bölgeler panosunun sağında");
            var sw = (ShiftSwitch)new SerializedObject(One<SiginakLastSwitch>()).FindProperty("lastSwitch").objectReferenceValue;
            Assert.IsNotNull(sw, "son şalter");
            float switchMin = sw.GetComponentsInChildren<Renderer>(false).Where(Solid).Select(r => r.bounds.min.x).DefaultIfEmpty(float.MaxValue).Min();
            Assert.Less(rimB.max.x, switchMin, "çerçeve son şalterin solunda");

            // Çarpıştırıcı çerçeveyi kaplar, cam yüzün içinde
            var box = panel.GetComponent<BoxCollider>();
            Assert.IsNotNull(box);
            var center = panel.transform.TransformPoint(box.center);
            var size = Vector3.Scale(box.size, panel.transform.lossyScale);
            Assert.AreEqual(rimB.center.x, center.x, 0.002f, "çarpıştırıcının merkezi x");
            Assert.AreEqual(rimB.center.y, center.y, 0.002f, "çarpıştırıcının merkezi y");
            Assert.AreEqual(rimB.size.x, size.x, 0.004f, "çarpıştırıcının genişliği çerçeve");
            Assert.AreEqual(rimB.size.y, size.y, 0.004f, "çarpıştırıcının boyu çerçeve");
            Assert.IsTrue(glassB.min.x >= faceB.min.x && glassB.max.x <= faceB.max.x && glassB.min.y >= faceB.min.y && glassB.max.y <= faceB.max.y,
                $"cam yüzün içinde: cam {glassB}, yüz {faceB}");

            // Ek 4 · E2 2e (K32): KONUM lambası kutunun tepesinde (kubbe ve taban kutunun üst yüzünde, x'te kutunun içinde); eski
            // KONUM levhası ve gövde lambası çizilmez. Hücreler (mercek, halka, kapak) yüzün içinde
            var top = frame.Find("Tepe lambası");
            Assert.IsNotNull(top, "Frame/Tepe lambası");
            foreach (var r in top.GetComponentsInChildren<Renderer>(false).Where(Solid))
            {
                Assert.GreaterOrEqual(r.bounds.min.y, rimB.max.y - 0.002f, r.name + ": kutunun üstünde");
                Assert.IsTrue(r.bounds.min.x >= rimB.min.x && r.bounds.max.x <= rimB.max.x, r.name + ": x'te kutunun içinde");
            }
            foreach (var old in new[] { frame.Find("Beacon plate"), panel.transform.Find("ExposureBoard/Body/Lamp") })
                if (old != null) Assert.IsEmpty(old.GetComponentsInChildren<Renderer>(false).Where(Solid), old.name + ": çizilmez");
            var cells = frame.Find("Hücreler");
            Assert.IsNotNull(cells, "Frame/Hücreler");
            foreach (var r in cells.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && r.GetComponent<TMP_Text>() == null))
                Assert.IsTrue(r.bounds.min.x >= faceB.min.x && r.bounds.max.x <= faceB.max.x && r.bounds.min.y >= faceB.min.y && r.bounds.max.y <= faceB.max.y,
                    PathOf(r.transform) + ": yüzün içinde");
        }

        /// <summary>
        /// K1'de İFŞA çerçevesinin alt kenarı sayaç rafının (ve plakalarının) en az 4 px üstünde. Ek 4 · E2: 2e'den 3a'ya dek beklenen
        /// kırmızıydı (kutunun alt kenarı ≈ 476 px, eski raf ≈ 464 px); 3a'da raf (<c>layout3d.counterBank</c>, × 0,935) tasarımın yerine
        /// (≈ 515 px) indi ve test yeşile döndü (kabulü 3a'nın). Öbür kutu savları <see cref="Board_Grown_TopKept_ClearOfNeighbours_ColliderCovers"/>'ta.
        /// Ek 4 · E3 1d (Q2 ve teyidi): raf haritanın arkasına 24,4 cm geri gitti (üstü K1'de ≈ 473 px); kural değişmedi, İFŞA ve YZ ALARMI
        /// <c>layout3d.k1.wallBoxLiftM</c> (22 mm) yukarı alındı ve test ≈ 6 px'le geçer (kutular kalkmasaydı −3 px). Ek 4 · E3 düzen
        /// (geliştiricinin 3 Aralık talimatı): raf haritayla 7,92 cm öne geldi (üstü K1'de ≈ 485 px); kutular kaldırmasız tasarım yüksekliğine
        /// döndü (wallBoxLiftM 0) ve test ≈ 8,6 px'le geçer.
        /// </summary>
        [Test]
        public void Board_K1_ClearOfRack_Step3a()
        {
            RequireScene();
            var rimB = BodyOf(Frame(One<ExposurePanel>()).Find("Rim")).bounds;
            var cam = Rev6K1Camera.Make(One<SiginakCameraRig>());
            Assert.IsNotNull(cam, "K1 yuvası");
            try
            {
                var bottomEdge = new[] { new Vector3(rimB.center.x, rimB.min.y, rimB.min.z), new Vector3(rimB.min.x, rimB.min.y, rimB.min.z), new Vector3(rimB.max.x, rimB.min.y, rimB.min.z) };
                float frameLow = bottomEdge.Min(p => Rev6K1Camera.ToScreen(cam, p).y);
                var rackPoints = new List<(string, Vector3)>();
                var bank = One<CounterBank>();
                for (int i = 0; i < bank.PlateCount; i++)
                {
                    var plate = bank.Plate((CounterBank.Slot)i);
                    if (plate == null || plate.Plate == null) continue;
                    var corners = new Vector3[4];
                    plate.Plate.GetWorldCorners(corners);
                    rackPoints.AddRange(corners.Select(p => ("CounterPlate " + i, p)));
                }
                foreach (var rack in All().Where(t => t.name == "CounterRack"))
                    foreach (var r in rack.GetComponentsInChildren<Renderer>(false))
                        if (Solid(r))
                            rackPoints.AddRange(Corners(r.bounds).Select(p => (r.name, p)));
                Assert.IsNotEmpty(rackPoints, "sayaç rafı ve plakaları bulundu");
                var high = rackPoints.Select(q => (q.Item1, y: Rev6K1Camera.ToScreen(cam, q.Item2).y)).OrderByDescending(q => q.y).First();
                Debug.Log($"[Rev6ExposureWindowSceneTests] çerçevenin alt kenarı satır {1080 - frameLow:0.0}, rafın üstü satır {1080 - high.y:0.0} ({high.Item1}), boşluk {frameLow - high.y:0.0} px");
                Assert.GreaterOrEqual(frameLow - high.y, 4f, $"K1'de çerçevenin alt kenarı rafın ({high.Item1}) en az 4 px üstünde (Ek 4 · E2 3a)");
            }
            finally { Rev6K1Camera.Release(cam); }
        }

        /// <summary>Ölçüme giren renderer: açık, TMP değil (üretilmemiş yazı ağının sınırı sıfırda olabilir), boş sınırlı değil.</summary>
        static bool Solid(Renderer r) => r.enabled && r.GetComponent<TMP_Text>() == null && r.bounds.size.sqrMagnitude > 1e-10f;

        static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
        }

        /// <summary>Kutu çarpıştırıcısının köşeleri dünyada (fizik eşitlemesi beklemeden, dönüşümden).</summary>
        static IEnumerable<Vector3> BoxWorld(BoxCollider c) =>
            Corners(new Bounds(c.center, c.size)).Select(p => c.transform.TransformPoint(p)).ToList();

        /// <summary>Mesh sınırının köşeleri dünyada (kapalı nesnede de; renderer sınırı kapalıyken boş).</summary>
        static IEnumerable<Vector3> MeshWorld(MeshFilter mf)
        {
            Assert.IsNotNull(mf);
            var m = mf.transform.localToWorldMatrix;
            return Corners(mf.sharedMesh.bounds).Select(p => m.MultiplyPoint3x4(p)).ToList();
        }
    }
}
