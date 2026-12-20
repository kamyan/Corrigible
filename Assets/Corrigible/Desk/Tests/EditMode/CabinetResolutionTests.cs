using System;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-Y8 (Ek5-S179 (b), Ek5-V475) · baskın tahtasının çözünürlük anahtarı iki ayarlar dolabında da kapağın iç yüzündeki siyah kutuda: dolabın kendi
    /// düğme parçaları, iki yanında 1× ve 2×, kutunun üstünde ÇÖZÜNÜRLÜK levhası, AYAR KARTI'nda bir satır. Kapak açıkken dolabın kendi pozundan ölçülür.
    /// </summary>
    public sealed class CabinetResolutionTests
    {
        const string Room = "Assets/Corrigible/Desk/Scenes/DeskGame.unity", Menu = "Assets/Corrigible/Desk/Scenes/Giris.unity";

        static SerializedProperty P(Object owner, string field) => new SerializedObject(owner).FindProperty(field);
        static T Ref<T>(Object owner, string field) where T : Object => (T)P(owner, field).objectReferenceValue;
        static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();

        /// <summary>Dolap kapağı açık (<c>leafOpenDeg</c>) ve iç kökü görünür; kamera dolabın pozunda (K9 ya da M1), 1920 × 1080.</summary>
        static void With(string path, Action<SettingsCabinet, Transform, Camera> check)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            var cam = new GameObject("Dolap ölçüsü") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
            cam.enabled = false; cam.nearClipPlane = 0.03f; cam.targetTexture = new RenderTexture(1920, 1080, 0) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var cabinet = All<SettingsCabinet>(scene).Single();
                var anchor = cabinet.CameraAnchor; cam.fieldOfView = cabinet.CameraFieldOfView;
                var menu = All<EntranceController>(scene).SingleOrDefault();
                if (menu != null)
                {
                    var pose = P(menu, "cabinetPose"); anchor = (Transform)pose.FindPropertyRelative("anchor").objectReferenceValue;
                    cam.usePhysicalProperties = true; cam.sensorSize = new Vector2(36, 20.25f); cam.gateFit = Camera.GateFitMode.Vertical;
                    cam.focalLength = Camera.FieldOfViewToFocalLength(pose.FindPropertyRelative("fieldOfView").floatValue, 20.25f); cam.lensShift = new Vector2(0, pose.FindPropertyRelative("lensShiftY").floatValue);
                }
                cam.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
                Ref<GameObject>(cabinet, "interior").SetActive(true);
                var hinge = Ref<Transform>(cabinet, "leafHinge"); hinge.localRotation = Quaternion.Euler(0, P(cabinet, "leafOpenDeg").floatValue, 0);
                Physics.SyncTransforms();
                check(cabinet, hinge, cam);
            }
            finally
            {
                var rt = cam.targetTexture; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(cam.gameObject);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        static Renderer Node(Transform hinge, string name) => hinge.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name == name);

        /// <summary>Ağın (yazıda görünen gliflerin) köşeleri, <paramref name="on"/>'un yerelinde.</summary>
        static Bounds In(Transform on, Component c)
        {
            Bounds? all = null;
            void Add(Vector3 world) { var p = on.InverseTransformPoint(world); if (all is Bounds b) { b.Encapsulate(p); all = b; } else all = new Bounds(p, Vector3.zero); }
            if (c is TMP_Text t)
            {
                t.ForceMeshUpdate(true, true);
                for (int i = 0; i < t.textInfo.characterCount; i++) { var ch = t.textInfo.characterInfo[i]; if (!ch.isVisible) continue; Add(t.transform.TransformPoint(ch.bottomLeft)); Add(t.transform.TransformPoint(ch.topRight)); }
            }
            else
            {
                var m = c.GetComponent<MeshFilter>().sharedMesh.bounds;
                for (int i = 0; i < 8; i++) Add(c.transform.TransformPoint(m.center + Vector3.Scale(m.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            }
            Assert.IsTrue(all.HasValue, c.name + ": ölçülecek köşe yok"); return all.Value;
        }

        static void Inside(Bounds inner, Bounds outer, float pad, string what)
        {
            Assert.GreaterOrEqual(inner.min.x, outer.min.x + pad, what + " (x alt)"); Assert.LessOrEqual(inner.max.x, outer.max.x - pad, what + " (x üst)");
            Assert.GreaterOrEqual(inner.min.y, outer.min.y + pad, what + " (y alt)"); Assert.LessOrEqual(inner.max.y, outer.max.y - pad, what + " (y üst)");
        }

        /// <summary>
        /// Anahtar SES düğmesinin eşi (aynı ağlar ve malzemeler, ±knobDeg, sürüklemesi açısal), lambası ve çevrilen yazısı yok. Tıklanır kutusu siyah kutuyu
        /// sarar ve kapağın hedefinin önünde durur: kameradan kutuya giden ışın önce anahtara çarpar, kapak kapanmaz. Kutuya giren mavi teli örtmez.
        /// SES düğmesi üzerine gelince kalkar, bu kalkmaz: kamera yüze eğik baktığı için kalkan kol yazısını örterdi.
        /// </summary>
        [TestCase(Room, "k9.cabinet", 1u | 1u << 3), TestCase(Menu, "menu.rev6.cabinet", 1u)]
        public void Switch_IsTheCabinetsOwnKnob_OnTheDoorBox(string path, string tokens, uint layers)
        {
            With(path, (cabinet, hinge, cam) =>
            {
                CabinetToggle toggle = Ref<CabinetToggle>(cabinet, "resolution"), sound = Ref<CabinetToggle>(cabinet, "sound");
                Assert.IsNotNull(toggle, "SettingsCabinet.resolution"); Assert.AreSame(hinge, toggle.transform.parent); Assert.AreSame(toggle.gameObject, toggle.Target.gameObject);
                Assert.AreEqual(("ÇÖZÜNÜRLÜK", "Tahta daha net; ekran kartını daha çok yorar."), (P(toggle.Target, "title").stringValue, P(toggle.Target, "line").stringValue));
                float deg = SiginakTheme.Active.NumberOf(tokens + ".knobDeg", -1);
                Assert.AreEqual((true, -deg, deg), (P(toggle, "rotary").boolValue, P(toggle, "onDeg").floatValue, P(toggle, "offDeg").floatValue), "2× sağda, 1× solda");
                foreach (var f in new[] { "lamp", "lampPart", "lampOn", "lampOff", "offLabel", "onLabel" }) Assert.IsNull(P(toggle, f).objectReferenceValue, f);
                PartDriver knob = Ref<PartDriver>(toggle, "handlePart"), ses = Ref<PartDriver>(sound, "handlePart"); Assert.AreEqual((PartKind.Rotate, PartAxis.Z), (knob.Kind, knob.Axis)); Assert.AreEqual(deg, knob.transform.localEulerAngles.z, 0.01f, "kayıtlı hâl kapalı (1×)");
                Assert.AreEqual((0f, SiginakTheme.Active.NumberOf("motion.hoverLiftMm", -1) * .001f), (toggle.HoverLift, sound.HoverLift), "üzerine gelince kalkış (çözünürlük, SES)");
                foreach (var part in ses.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mine = knob.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name == part.name);
                    Assert.AreSame(part.GetComponent<MeshFilter>().sharedMesh, mine.GetComponent<MeshFilter>().sharedMesh, part.name); Assert.AreSame(part.sharedMaterial, mine.sharedMaterial, part.name);
                }

                var node = Node(hinge, "Node-43"); var box = In(toggle.transform, node); var hit = toggle.GetComponent<BoxCollider>(); var reach = new Bounds(hit.center, hit.size);
                Assert.IsTrue(reach.Contains(box.min) && reach.Contains(box.max) || (reach.min - box.min).magnitude + (reach.max - box.max).magnitude < 0.02f, "kutuyu sarar");
                foreach (var part in knob.GetComponentsInChildren<MeshRenderer>(true)) { var b = In(toggle.transform, part); Inside(b, box, 0, part.name + " kutunun yüzünde"); Assert.LessOrEqual(b.min.z, box.min.z + 1e-4f, part.name + " yüzün önünde"); }
                foreach (var r in toggle.GetComponentsInChildren<MeshRenderer>(true).Concat(hinge.Find("Çözünürlük levhası").GetComponentsInChildren<MeshRenderer>(true))) Assert.AreEqual(layers, r.renderingLayerMask, r.name + " ışık katmanı");

                // Kutunun ön yüzü kameradan en az 40 × 40 px; ışın önce anahtara çarpar
                var px = new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) }.Select(s => cam.WorldToScreenPoint(toggle.transform.TransformPoint(hit.center + Vector3.Scale(hit.size / 2, new Vector3(s.Item1, s.Item2, -1))))).ToArray();
                float w = px.Max(p => p.x) - px.Min(p => p.x), h = px.Max(p => p.y) - px.Min(p => p.y); Assert.GreaterOrEqual(Mathf.Min(w, h), 40, "ön yüz " + w.ToString("0.0") + " × " + h.ToString("0.0") + " px");
                foreach (var (u, v) in new[] { (0f, 0f), (-0.9f, -0.9f), (0.9f, -0.9f), (-0.9f, 0.9f), (0.9f, 0.9f) })
                {
                    var at = toggle.transform.TransformPoint(hit.center + Vector3.Scale(hit.size / 2, new Vector3(u, v, -1))); var ray = new Ray(cam.transform.position, at - cam.transform.position);
                    Assert.IsTrue(hit.Raycast(ray, out var first, 10), "ışın anahtara çarpar"); var leaf = Ref<DeskTarget>(cabinet, "leafTarget").GetComponent<Collider>();
                    if (leaf.Raycast(ray, out var behind, 10)) Assert.Less(first.distance, behind.distance, "kapağın hedefi arkada (" + u + ", " + v + ")");
                }

                // Kutuya giren mavi tel (Node-50) düğmenin ve yazıların üstünden geçmez: kutunun üst yarısından girer
                var wire = Node(hinge, "Node-50"); var mesh = wire.GetComponent<MeshFilter>().sharedMesh;
                var ends = mesh.vertices.Select(p => toggle.transform.InverseTransformPoint(wire.transform.TransformPoint(p))).Where(p => Mathf.Abs(p.x) <= box.extents.x && p.y >= box.min.y && p.y <= box.max.y && p.z <= box.min.z).ToArray(); Assert.IsNotEmpty(ends, "telin kutunun önündeki ucu");
                foreach (var c in knob.GetComponentsInChildren<MeshRenderer>(true).Cast<Component>().Concat(toggle.GetComponentsInChildren<TMP_Text>(true))) Assert.Less(In(toggle.transform, c).max.y, ends.Min(p => p.y), c.name + " telin altında");
            });
        }

        /// <summary>
        /// 1×, 2×, ÇÖZÜNÜRLÜK levhası ve kartın beş satırı iki dilde okunur: em ≥ <c>labelMinPx</c> (16) ve çizimde hiçbir yazı 14 px'in altına inmez. 1× ve 2× kutunun
        /// yüzünde, düğmenin iki yanında; levhanın yazısı GLB etiket yüzünün, kart satırları kartın iç çerçevesinin ve cebin üstünün içinde. Yeni satır kapanıştan
        /// hemen önce; öbür satırların boyu 0,1744 kalır.
        /// </summary>
        [TestCase(Room, "k9.cabinet"), TestCase(Menu, "menu.rev6.cabinet")]
        public void LabelsPlateAndCard_FitAndRead_InBothLanguages(string path, string tokens)
        {
            With(path, (cabinet, hinge, cam) =>
            {
                float min = SiginakTheme.Active.NumberOf(tokens + ".labelMinPx", -1); Assert.AreEqual(16, min);
                void Reads(TMP_Text t, string what) { var (px, _) = SiginakTextScan.MeasureWorld(t, new[] { ("dolap", cam) }, true, false); Assert.GreaterOrEqual(px, min, what + " (px)"); Assert.IsFalse(t.enableAutoSizing, what); Assert.Less((t.transform.lossyScale - Vector3.one).magnitude, 1e-4f, what + " ölçeksiz"); }
                var toggle = Ref<CabinetToggle>(cabinet, "resolution"); var node = Node(hinge, "Node-43"); var knob = Ref<PartDriver>(toggle, "handlePart").transform;
                // Kutunun köşeleri yuvarlak: yazılar ön yüzün düz kısmında kalır, yoksa eğik bakışta kenardan taşar
                var corners = node.GetComponent<MeshFilter>().sharedMesh.vertices.Select(p => toggle.transform.InverseTransformPoint(node.transform.TransformPoint(p))).ToArray(); float front = corners.Min(p => p.z); var flat = new Bounds(corners.First(p => p.z < front + 1e-5f), Vector3.zero); foreach (var p in corners.Where(p => p.z < front + 1e-5f)) flat.Encapsulate(p);
                TMP_Text one = toggle.transform.Find("TXT_1×").GetComponent<TMP_Text>(), two = toggle.transform.Find("TXT_2×").GetComponent<TMP_Text>();
                Assert.AreEqual(("1×", "2×"), (one.text, two.text)); Assert.Less(one.transform.localPosition.x, knob.localPosition.x, "1× solda"); Assert.Greater(two.transform.localPosition.x, knob.localPosition.x, "2× sağda");
                foreach (var t in new[] { one, two })
                {
                    Assert.IsNull(t.GetComponent<DeskLocText>(), t.text + " iki dilde aynı"); Reads(t, t.text); Inside(In(toggle.transform, t), flat, 0, t.text + " kutunun düz yüzünde");
                    // İki kamera da yüze çok eğik bakar: kol iki konumda da, dururken ve üzerine gelinmişken, yazıya giden ışını kesmez (kutu ağlar, kendi yerelinde)
                    var ink = In(toggle.transform, t);
                    foreach (string at in new[] { "offDeg", "onDeg" })
                    foreach (float lift in new[] { 0, toggle.HoverLift }.Distinct())
                    {
                        knob.localRotation = Quaternion.Euler(0, 0, P(toggle, at).floatValue); knob.localPosition = knob.GetComponent<PartDriver>().PivotLocal + Vector3.back * lift;
                        foreach (var part in knob.GetComponentsInChildren<MeshFilter>(true))
                            for (int i = 0; i <= 6; i++)
                                for (int j = 0; j <= 4; j++)
                                {
                                    var point = part.transform.InverseTransformPoint(toggle.transform.TransformPoint(new Vector3(Mathf.Lerp(ink.min.x, ink.max.x, i / 6f), Mathf.Lerp(ink.min.y, ink.max.y, j / 4f), ink.center.z))); var eye = part.transform.InverseTransformPoint(cam.transform.position);
                                    Assert.IsFalse(part.sharedMesh.bounds.IntersectRay(new Ray(eye, point - eye), out float d) && d < (point - eye).magnitude, part.name + " " + at + " konumunda, " + (lift * 1000).ToString("0.#") + " mm kalkışta " + t.text + " yazısını örter");
                                }
                    }
                }

                var plate = hinge.Find("Çözünürlük levhası"); var label = plate.GetComponentInChildren<TMP_Text>(true); var face = Node(plate, "Yüz · Node-38");
                var genel = Ref<GameObject>(cabinet, "interior").transform.Find("Etiketler/TXT_GENEL").GetComponent<TMP_Text>();
                Assert.AreSame(genel.fontSharedMaterial, label.fontSharedMaterial, "dolabın öbür levhalarının yazısı"); Assert.AreEqual(genel.color, label.color);
                Assert.GreaterOrEqual(In(hinge, plate.Find("Gövde · Node-37").GetComponent<MeshRenderer>()).min.y, In(hinge, Node(hinge, "Node-43")).max.y + 0.002f, "levha kutunun üstünde");

                var lines = Enumerable.Range(1, 5).Select(i => hinge.Find("TXT_Satır" + i).GetComponent<TMP_Text>()).ToArray(); var sources = lines.Select(t => t.GetComponent<DeskLocText>().Source).ToArray();
                Assert.AreEqual("ÇÖZÜNÜRLÜK: baskın tahtası 1× / 2×", sources[3]); Assert.AreEqual("Dönmek için kapağı kapat.", sources[4]);
                for (int i = 0; i < 5; i++) if (i != 3) Assert.AreEqual(0.1744f, lines[i].fontSize, 1e-5f, "satır " + (i + 1));
                for (int i = 1; i < 5; i++) Assert.Less(lines[i].transform.localPosition.y, lines[i - 1].transform.localPosition.y - 0.025f, "satır aralığı " + i);
                var card = In(hinge, Node(hinge, "Node-53")); var pocket = In(hinge, Node(hinge, "Node-52"));
                var english = Loc.ParseTable(System.IO.File.ReadAllText("Assets/Corrigible/Resources/Localization/strings.txt"))[Loc.English];
                foreach (bool en in new[] { false, true })
                {
                    string lang = en ? " EN" : " TR"; string Text(string source) => en ? english[source] : source;
                    label.text = Text("ÇÖZÜNÜRLÜK"); Reads(label, label.text); Inside(In(hinge, label), In(hinge, face), 0.003f, label.text + " levhanın yüzünde");
                    Assert.AreEqual("", SiginakFontPreview.MissingStatic(label.font, label.text), label.text);
                    for (int i = 0; i < 5; i++)
                    {
                        lines[i].text = Text(sources[i]); Reads(lines[i], lines[i].text); var ink = In(hinge, lines[i]); Assert.AreEqual("", SiginakFontPreview.MissingStatic(lines[i].font, lines[i].text), lines[i].text);
                        Assert.GreaterOrEqual(ink.min.x, card.min.x + 0.010f, lines[i].text + " kartın iç çerçevesinde" + lang); Assert.LessOrEqual(ink.max.x, card.max.x - 0.010f, lines[i].text + " kartın iç çerçevesinde" + lang);
                        Assert.GreaterOrEqual(ink.min.y, pocket.max.y + 0.003f, lines[i].text + " cebin üstünde" + lang);
                    }
                }
            });
        }
    }
}
