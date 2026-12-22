using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using Corrigible.Game.Audio;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Revizyon 3 · Aşama 5 (R18; PLAN §2.3, W6) kaydedilmiş DeskGame: tarif defterinin çarpıştırıcıları K4'te örtülmez ve K1'de pano
    /// erişimini çalmaz (E26), sayfa tuvalleri sayfa yüzlerinin önünde, yeni kod ada göre aramaz (E28), tarif kartı prefab'ı bağlı,
    /// sahnedeki yeni yazılar token ve çeviri tablosuyla tutarlı. Sahne gerektiren testler kullanıcının açık DeskGame'ine dokunmaz
    /// (<c>Assert.Ignore</c>); boş sahnede koş.
    /// </summary>
    public sealed class Rev3RecipeBookSceneTests
    {
        const string ScenePath = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        const string StringsPath = "Assets/Corrigible/Resources/Localization/strings.txt";
        const string CardDir = "Assets/Corrigible/Desk/Prefabs/Rev3Board/";
        const string SoundBankPath = "Assets/Corrigible/Settings/SoundBank.asset";

        Scene scene, previous;
        bool opened;
        PlanningBoardPresenter presenter;

        // ================================================================== sahne

        /// <summary>Sahneyi ilk istekte açar (kullanıcının açık DeskGame'i varsa yoksayar).</summary>
        void Open()
        {
            if (opened) return;
            var existing = SceneManager.GetSceneByPath(ScenePath);
            if (existing.IsValid() && existing.isLoaded)
                Assert.Ignore("Sahne doğrulaması boş sahne açıkken çalıştırılmalı; kullanıcının açık sahnesine dokunulmadı.");
            previous = SceneManager.GetActiveScene();
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            opened = true;
            presenter = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlanningBoardPresenter>(true)).Single();
        }

        [OneTimeTearDown]
        public void CloseWithoutSaving()
        {
            if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            opened = false;
        }

        BoardView3D View3D => presenter.GetComponent<BoardView3D>();
        Rev3Model Model() => presenter.GetComponentsInChildren<Rev3Model>(true).Single(m => m.ModelName == "PlanningBoard");
        RecipeBookView Book() => Reference<RecipeBookView>(View3D, "book");
        SiginakCameraRig Rig() => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SiginakCameraRig>(true)).Single();

        // ================================================================== E26 · ışın

        /// <summary>
        /// E26: K4 kamerasından (Cam_K4) kapalı defterin merkezine atılan ışının ilk çarpıştırıcısı defterin gövdesi (K4 etkileşimi
        /// taklit edilir: Pano erişimi kapalı, defter gövdesi açık; sabit hedefler, dosya önüne geçmez). K1'de (kaydedilmiş
        /// hâl: defter etkileşimsiz, çarpıştırıcıları kapalı) defter ışında yok; Ek 4 · E2 1a'dan beri pano ve defter K1 kadrajının dışında
        /// (sol duvar; K1'den panoya tık yok, SIĞINAK tuşu K4'e götürür), eski "K1'de ilk çarpışma Pano erişimi" savı kalktı.
        /// Okuma pozunda (kök <see cref="RecipeBookView.ReadPoseLocal"/>, kapak −178°, yaprak gizli) iki köşe sekmesinin merkezine atılan
        /// ışın o sayfanın çarpıştırıcısına, sekmenin bölgesinde çarpar. K4 ışınları <c>PhysicsRaycaster</c> gibi yakın düzlemden başlar
        /// (<see cref="HitsFromNear"/>; çapadan atılan ışın K4'ün yakın düzlem kırığını görmüyordu, Ek 4 · E2 1a).
        /// </summary>
        [Test]
        public void BookHit_NotOccluded_K4_And_NotStealingK1()
        {
            Open();
            var model = Model();
            var view = Book();
            var closedHit = Reference<BoxCollider>(view, "closedHit");
            var entry = Reference<Collider>(View3D, "boardEntry");
            Assert.IsFalse(closedHit.enabled, "kaydedilmiş sahnede defter gövdesi kapalı (yalnız K4 etkileşimliyken açılır)");
            Assert.IsTrue(entry.enabled, "Pano erişimi K1'de açık");
            var rig = Rig();
            Assert.IsTrue(rig.TryGetPose(SiginakPose.Shelf, out var k4), "K4 pozu");
            Assert.IsTrue(rig.TryGetPose(SiginakPose.Desk, out var k1), "K1 pozu");
            Assert.AreSame(model.Anchor("Cam_K4"), k4.anchor);
            var centre = closedHit.transform.TransformPoint(closedHit.center);

            // K1: kaydedilmiş hâl. Defter çarpıştırıcısı ışında yok; pano (Pano erişimi) ve defter K1 kadrajının dışında (Ek 4 · E2 1a)
            Physics.SyncTransforms();
            var k1Hits = HitsFromNear(k1, centre);
            Assert.IsFalse(k1Hits.Any(h => h.collider.transform.IsChildOf(view.transform)), "K1'de defter çarpıştırıcısı ışında yok");
            var k1Cam = Rev6K1Camera.Make(rig);
            Assert.IsNotNull(k1Cam, "K1 ölçüm kamerası");
            try
            {
                foreach (var (what, p) in new[] { ("defter", centre), ("Pano erişimi", entry.bounds.center), ("Pano erişimi sağ ucu", entry.bounds.max) })
                    Assert.IsFalse(Rev6K1Camera.InFrame(k1Cam, p), "K1'de " + what + " kadraj dışında: " + Rev6K1Camera.ToScreen(k1Cam, p).ToString("F0"));
            }
            finally { Rev6K1Camera.Release(k1Cam); }

            // K4 etkileşimi: Pano erişimi kapanır, kapalı defterin gövdesi açılır (BoardView3D.ApplyInteractivity, RecipeBookView.UpdateColliders)
            try
            {
                entry.enabled = false;
                closedHit.enabled = true;
                Physics.SyncTransforms();
                var k4Hits = HitsFromNear(k4, centre);
                Assert.IsNotEmpty(k4Hits, "K4'ten defterin merkezine ışın");
                Assert.AreSame(closedHit, k4Hits[0].collider, "K4'te defterin önünde başka çarpıştırıcı yok: ilk çarpışma " + k4Hits[0].collider.name);
            }
            finally
            {
                closedHit.enabled = false;
                entry.enabled = true;
            }

            // Okuma pozu: köşe sekmeleri sayfa çarpıştırıcılarında
            var root = view.Root;
            var cover = Reference<PartDriver>(view, "cover");
            var leaf = Reference<PartDriver>(view, "leaf");
            var pageLeft = Reference<RecipeBookPage>(view, "pageLeft");
            var pageRight = Reference<RecipeBookPage>(view, "pageRight");
            Vector3 rootPos = root.position; Quaternion rootRot = root.rotation; Quaternion coverRot = cover.transform.localRotation;
            try
            {
                var read = RecipeBookView.ReadPoseLocal;
                root.SetPositionAndRotation(model.transform.TransformPoint(read.position), model.transform.rotation * read.rotation);
                cover.Set(cover.RangeTo);
                leaf.gameObject.SetActive(false);
                foreach (var p in new[] { pageLeft, pageRight }) { p.gameObject.SetActive(true); p.Hit.enabled = true; }
                Physics.SyncTransforms();
                Assert.AreEqual(0.315f, Vector3.Distance(k4.anchor.position, root.TransformPoint(new Vector3(0f, 0.074f, 0f))), 0.03f,
                    "okuma pozunda sırt ortası kameraya ≈ 0,32 m (R18a)");
                foreach (var (page, right, mm) in new[] { (pageRight, true, new Vector2(91f, 132f)), (pageLeft, false, new Vector2(8f, 132f)) })
                {
                    var target = page.WorldAt(mm);
                    var hits = HitsFromNear(k4, target);
                    Assert.IsNotEmpty(hits, page.name);
                    Assert.AreSame(page.Hit, hits[0].collider, page.name + ": köşe sekmesinin önünde " + hits[0].collider.name);
                    var got = page.PageMm(hits[0].point);
                    Assert.Less(Vector2.Distance(mm, got), 1.5f, page.name + ": çarpma noktası sekmede " + got);
                    var zone = RecipeBookView.ZoneAt(right, got, right ? 0 : 1, 3, false);
                    Assert.AreEqual(right ? BookZone.Next : BookZone.Prev, zone, page.name);
                }
            }
            finally
            {
                foreach (var p in new[] { pageLeft, pageRight }) { p.Hit.enabled = false; p.gameObject.SetActive(false); }
                leaf.gameObject.SetActive(true);
                cover.transform.localRotation = coverRot;
                root.SetPositionAndRotation(rootPos, rootRot);
                Physics.SyncTransforms();
            }
        }

        /// <summary>
        /// Ek 4 · E2 1a (K8): K4 yuvasının yakın düzlemi token <c>cameras.K4.nearM</c>'de ve açık defterin (okuma ve alçak poz; kapak −178°,
        /// yaprak gizli, sayfalar açık) kameraya en yakın noktasından en az 3 cm önde. Eski 0,45 m, 0,315 m'deki açık defteri kesiyordu:
        /// defter K4'te çizilmiyor, yakın düzlemden başlayan ışın onu atlayıp "Pano yüzü"ne çarpıyordu (ProductionPlayTests 6/21).
        /// </summary>
        [Test]
        public void K4NearClip_InFrontOfOpenBook()
        {
            Open();
            var model = Model();
            var view = Book();
            Assert.IsTrue(Rig().TryGetPose(SiginakPose.Shelf, out var k4), "K4 pozu");
            var theme = SiginakTheme.Active;
            Assert.IsNotNull(theme, "SiginakTheme");
            Assert.AreEqual(theme.NumberOf("cameras.K4.nearM", float.NaN), k4.nearClip, 1e-4f, "K4 nearClip = cameras.K4.nearM");
            var cam = k4.anchor;
            var root = view.Root;
            var cover = Reference<PartDriver>(view, "cover");
            var leaf = Reference<PartDriver>(view, "leaf");
            var pages = new[] { Reference<RecipeBookPage>(view, "pageLeft"), Reference<RecipeBookPage>(view, "pageRight") };
            Vector3 rootPos = root.position; Quaternion rootRot = root.rotation; Quaternion coverRot = cover.transform.localRotation;
            var pageActive = pages.Select(p => p.gameObject.activeSelf).ToArray();
            bool leafActive = leaf.gameObject.activeSelf;
            try
            {
                cover.Set(cover.RangeTo);
                leaf.gameObject.SetActive(false);
                foreach (var p in pages) p.gameObject.SetActive(true);
                foreach (var (name, pose) in new[] { ("okuma", RecipeBookView.ReadPoseLocal), ("alçak", RecipeBookView.LowPoseLocal) })
                {
                    root.SetPositionAndRotation(model.transform.TransformPoint(pose.position), model.transform.rotation * pose.rotation);
                    float nearest = float.MaxValue; string what = null;
                    foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                    {
                        if (!r.enabled || r is ParticleSystemRenderer || r.localBounds.size.sqrMagnitude < 1e-12f) continue;
                        var b = r.localBounds;
                        for (int i = 0; i < 8; i++)
                        {
                            var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                            float depth = Vector3.Dot(r.transform.TransformPoint(c) - cam.position, cam.forward);
                            if (depth < nearest) { nearest = depth; what = r.name; }
                        }
                    }
                    Assert.Less(nearest, 1f, name + " pozu: defterin parçaları bulundu");
                    Debug.Log($"[Rev3RecipeBookSceneTests] {name} pozu: defterin K4 kamerasına en yakın noktası {nearest:0.000} m ({what}), yakın düzlem {Near(k4):0.000} m");
                    Assert.Less(Near(k4), nearest - 0.03f, name + " pozu: K4 yakın düzlemi açık defterin en yakın noktasından (" + what + ", " + nearest.ToString("0.000") + " m) en az 3 cm önde");
                }
            }
            finally
            {
                for (int i = 0; i < pages.Length; i++) pages[i].gameObject.SetActive(pageActive[i]);
                leaf.gameObject.SetActive(leafActive);
                cover.transform.localRotation = coverRot;
                root.SetPositionAndRotation(rootPos, rootRot);
            }
        }

        /// <summary>Bu sahnenin çarpıştırıcılarına <paramref name="from"/>'dan <paramref name="to"/>'ya (biraz ötesine) ışın; yakından uzağa.</summary>
        List<RaycastHit> Hits(Vector3 from, Vector3 to)
        {
            var dir = to - from;
            return Physics.RaycastAll(from, dir.normalized, dir.magnitude + 0.05f, ~0, QueryTriggerInteraction.Collide)
                .Where(h => h.collider != null && h.collider.gameObject.scene == scene)
                .OrderBy(h => h.distance).ToList();
        }

        /// <summary>Yuvanın yakın düzlemi; 0 = rig'in varsayılanı 0,03 (<c>SiginakCameraRig.NearOf</c>).</summary>
        static float Near(SiginakCameraRig.PoseSlot slot) => slot.nearClip > 0 ? slot.nearClip : 0.03f;

        /// <summary>
        /// Yuvanın kamerasından <paramref name="to"/>'ya ışın, <c>Camera.ScreenPointToRay</c> ve <c>PhysicsRaycaster</c> gibi yakın düzlemden
        /// (yuvanın <c>nearClip</c>'i; ışının yakın düzlemi kestiği nokta) başlar: yakın düzlemin önündeki çarpıştırıcıyı oyun da görmez.
        /// </summary>
        List<RaycastHit> HitsFromNear(SiginakCameraRig.PoseSlot slot, Vector3 to)
        {
            var cam = slot.anchor;
            var dir = (to - cam.position).normalized;
            float cos = Vector3.Dot(dir, cam.forward);
            Assert.Greater(cos, 0.1f, "hedef kameranın önünde");
            return Hits(cam.position + dir * (Near(slot) / cos), to);
        }

        // ================================================================== sayfa tuvalleri

        /// <summary>
        /// Sayfa tuvalleri sayfa yüzlerinin önünde (Risk 4): sol tuval Cover yerelinde z ≥ 0,0090 ve Cover ağının sayfa yüzü (alt ağ 2)
        /// ile bütün ağın önünde (kapak açılınca +z okuyucuya döner); sağ tuval <c>TXT_PageR</c> yuvasında, gövdenin sayfa yüzünün önünde
        /// (−z); yaprak yüzlerinin tuvalleri kendi kâğıtlarının önünde, kâğıtlar Leaf ağının dışında.
        /// </summary>
        [Test]
        public void PageCanvases_InFrontOfPageFaces()
        {
            Open();
            var view = Book();
            var cover = Reference<PartDriver>(view, "cover");
            var leaf = Reference<PartDriver>(view, "leaf");
            var body = cover.transform.parent;
            var pageLeft = Reference<RecipeBookPage>(view, "pageLeft");
            var pageRight = Reference<RecipeBookPage>(view, "pageRight");
            var leafFront = Reference<RecipeBookPage>(view, "leafFront");
            var leafBack = Reference<RecipeBookPage>(view, "leafBack");

            var coverMesh = cover.GetComponent<MeshFilter>().sharedMesh;
            float coverFace = SubmeshZ(coverMesh, 2, max: true);
            float coverMax = coverMesh.vertices.Max(v => v.z);
            float zl = pageLeft.transform.localPosition.z;
            // Kayıt 28 (21 Aralık 2026): menteşe sırtın ortasına indi (pivot z −0,15 mm), kapağın içeriği aynı miktar geride; eski sınır o kaymayla okunur
            float shift = -0.009f - cover.PivotLocal.z;
            Assert.GreaterOrEqual(zl - shift, 0.0090f, "sol tuval Cover yereli z ≥ 0,0090 (eski menteşeye göre; TXT_PageL yuvası 0,7 mm içeride)");
            Assert.Greater(zl, coverFace + 0.0002f, "sol tuval sol sayfa yüzünün ≥ 0,2 mm önünde (" + coverFace + ")");
            Assert.Greater(zl, coverMax, "sol tuval kapak ağının bütün köşelerinin önünde");
            Assert.Less(Vector3.Dot(pageLeft.transform.forward, cover.transform.forward), -0.999f, "sol tuval kapağın +z'sinden okunur (tuvalin yazı yüzü −ileri)");

            var bodyMesh = body.GetComponent<MeshFilter>().sharedMesh;
            float bodyFace = SubmeshZ(bodyMesh, 2, max: false);
            var slot = view.GetComponent<Rev3Model>().Slot("TXT_PageR");
            Assert.Less(Vector3.Distance(slot.transform.position, pageRight.transform.position), 1e-5f, "sağ tuval TXT_PageR yuvasında");
            Assert.Less(pageRight.transform.localPosition.z, bodyFace - 0.0002f, "sağ tuval sağ sayfa yüzünün ≥ 0,2 mm önünde (" + bodyFace + ")");

            var leafMesh = leaf.GetComponent<MeshFilter>().sharedMesh;
            float leafMin = leafMesh.vertices.Min(v => v.z), leafMax = leafMesh.vertices.Max(v => v.z);
            foreach (var (page, front) in new[] { (leafFront, true), (leafBack, false) })
            {
                var face = page.transform.parent;
                var paper = face.GetComponentsInChildren<MeshFilter>(true).Single(f => !f.transform.IsChildOf(page.transform)).transform;
                float paperZ = leaf.transform.InverseTransformPoint(paper.position).z;
                float pageZ = leaf.transform.InverseTransformPoint(page.transform.position).z;
                if (front)
                {
                    Assert.LessOrEqual(paperZ, leafMin + 1e-6f, "ön kâğıt yaprak ağının önünde (−z; kayan nokta payı)");
                    Assert.Less(pageZ, paperZ, "ön tuval kâğıdın önünde");
                    Assert.Greater(Vector3.Dot(page.transform.forward, leaf.transform.forward), 0.999f, "ön tuval −z'ye okunur");
                }
                else
                {
                    Assert.GreaterOrEqual(paperZ, leafMax - 1e-6f, "arka kâğıt yaprak ağının arkasında (+z; kayan nokta payı)");
                    Assert.Greater(pageZ, paperZ, "arka tuval kâğıdın arkasında (+z yüzünde)");
                    Assert.Less(Vector3.Dot(page.transform.forward, leaf.transform.forward), -0.999f, "arka tuval +z'ye okunur");
                }
                var size = Vector3.Scale(paper.GetComponent<MeshFilter>().sharedMesh.bounds.size, paper.localScale);
                Assert.AreEqual(0.099f, size.x, 1e-4f, face.name + " kâğıt genişliği");
                Assert.AreEqual(0.140f, size.y, 1e-4f, face.name + " kâğıt yüksekliği");
            }
        }

        static float SubmeshZ(Mesh mesh, int submesh, bool max)
        {
            Assert.Greater(mesh.subMeshCount, submesh, mesh.name + ": alt ağ " + submesh + " (pageFace)");
            var v = mesh.vertices;
            var zs = mesh.GetIndices(submesh).Select(i => v[i].z).ToList();
            return max ? zs.Max() : zs.Min();
        }

        // ================================================================== E28 · ada göre arama yok

        /// <summary>E28 (AGENTS kural 5): Aşama 5'in yeni ve değişen görünüm/köprü dosyalarında ada göre arama yok. Yorum satırları sayılmaz.</summary>
        [Test]
        public void BookCode_HasNoNameLookups()
        {
            var lookup = new Regex(@"GameObject\.Find\s*\(|\.Find\s*\(\s*""|\btransform\.Find\s*\(|FindWithTag\s*\(|FindGameObjectsWithTag\s*\(|FindObjectOfType|FindObjectsOfType|FindFirstObjectByType|FindAnyObjectByType|FindObjectsByType");
            const string rt = "Assets/Corrigible/Desk/Scripts/Runtime/PlanningBoard/Rev3/";
            const string br = "Assets/Corrigible/Desk/Scripts/Bridge/";
            var files = new[]
            {
                rt + "RecipeBookView.cs", rt + "RecipeBookPage.cs", rt + "BookPageShape.cs", rt + "BookTypes.cs", rt + "RecipeCardFace.cs",
                rt + "WorkOrderView.cs", rt + "StoreView.cs", rt + "BoardView3D.cs", rt + "BoardDragController.cs",
                rt + "BoardCardView.cs", br + "Board3D/ProductionForecast.cs", br + "Board3D/PlanningBoardSnapshotBuilder.cs",
                br + "Board3D/BoardDropRules.cs", br + "PlanningBoardPresenter.cs",
            };
            var hits = new List<string>();
            foreach (var file in files)
            {
                Assert.IsTrue(File.Exists(file), file);
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    var line = lines[i].TrimStart();
                    if (line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith("///", StringComparison.Ordinal)) continue;
                    if (lookup.IsMatch(line)) hits.Add(file + ":" + (i + 1) + "  " + line.Trim());
                }
            }
            Assert.IsEmpty(hits, "ada göre arama:\n" + string.Join("\n", hits));
        }

        // ================================================================== tarif kartı prefab'ı

        /// <summary>PLAN §1.6 / §2.3 #8: BoardView3D.recipePrefab = RecipeCard.prefab kökü (tür Recipe, kök kutu 112 × 80 × 4 mm,
        /// merkez z −2 mm, yüz RecipeCardFace World Space tuvalde, mıknatıs iç içe CardRecipe'in Magnet parçası); sahnede tarif kartı yok.</summary>
        [Test]
        public void RecipeCardPrefab_Wired()
        {
            Open();
            var card = Reference<BoardCardView>(View3D, "recipePrefab");
            Assert.IsTrue(EditorUtility.IsPersistent(card), "prefab varlığı");
            Assert.AreEqual(CardDir + "RecipeCard.prefab", AssetDatabase.GetAssetPath(card));
            Assert.AreEqual(BoardCardKind.Recipe, card.Kind);
            var box = card.GetComponent<BoxCollider>();
            Assert.IsNotNull(box, "kök çarpıştırıcı");
            Assert.Less(Vector3.Distance(new Vector3(0.112f, 0.08f, 0.004f), box.size), 1e-5f, "112 × 80 × 4 mm");
            Assert.Less(Vector3.Distance(new Vector3(0f, 0f, -0.002f), box.center), 1e-5f, "merkez z −2 mm");
            var face = card.GetComponentInChildren<RecipeCardFace>(true);
            Assert.IsNotNull(face, "RecipeCardFace");
            var canvas = face.GetComponentInParent<Canvas>(true);
            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.WorldSpace, canvas.renderMode);
            Assert.IsNotNull(card.Model, "iç içe CardRecipe modeli");
            Assert.AreEqual("CardRecipe", card.Model.ModelName);
            Assert.AreSame(card.Model.Part("Magnet"), Reference<PartDriver>(card, "magnet"), "mıknatıs = modelin Magnet parçası");
            var cardRoot = Reference<Transform>(View3D, "cardRoot");
            Assert.AreEqual(0, cardRoot.childCount, "havuz kartları (tarif dahil) çalışma anında kurulur");
            Assert.IsEmpty(presenter.GetComponentsInChildren<RecipeCardFace>(true), "sahnede tarif kartı kayıtlı değil");
        }

        // ================================================================== yazılar, token, tablo

        /// <summary>
        /// Sahnedeki Aşama 5 yazıları: kapağın "TARİF DEFTERİ" ve "KYGA · 07" kaynaklarının İngilizcesi tabloda (RECIPE BOOK, KYGA · 07);
        /// kapak alt yazısı CP 700 em 6,2 mm rgba(233,223,194,0,65); İŞ EMRİ'nin damgası (Ek5-F6) CP 700 21 px, tasarım −2,9° (Unity z +2,9°), yeri
        /// <c>board.layoutMm.orderMissing</c>, boş kaydedilir, formun içinde ve yuvalarla, tarif kartıyla çakışmaz.
        /// </summary>
        [Test]
        public void Texts_TokensAndTableAgree()
        {
            Open();
            var theme = SiginakTheme.Active;
            var desk = DeskTheme.Active;
            Assert.IsNotNull(theme, "SiginakTheme");
            Assert.IsNotNull(desk, "DeskTheme");
            var tables = Loc.ParseTable(File.ReadAllText(StringsPath));
            Assert.IsTrue(tables.TryGetValue(Loc.English, out var en), "EN tablosu");
            var problems = new List<string>();
            void Near(Color want, Color got, string what)
            {
                if (Mathf.Abs(want.r - got.r) > 0.006f || Mathf.Abs(want.g - got.g) > 0.006f || Mathf.Abs(want.b - got.b) > 0.006f || Mathf.Abs(want.a - got.a) > 0.006f)
                    problems.Add(what + ": renk #" + ColorUtility.ToHtmlStringRGBA(got) + " ≠ #" + ColorUtility.ToHtmlStringRGBA(want));
            }
            var model = Model();

            // Kapak
            var book = Book().GetComponent<Rev3Model>();
            var coverText = book.Slot("TXT_Cover").Text;
            if (!en.TryGetValue("TARİF DEFTERİ", out var coverEn) || coverEn != book.Slot("TXT_Cover").SampleEn)
                problems.Add("TARİF DEFTERİ: EN '" + coverEn + "' ≠ manifest sampleEn '" + book.Slot("TXT_Cover").SampleEn + "'");
            var line = coverText.transform.parent.GetComponentsInChildren<TextMeshPro>(true)
                .SingleOrDefault(t => t.TryGetComponent<DeskLocText>(out var l) && l.Source == "KYGA · 07");
            if (line == null) problems.Add("kapakta KYGA · 07 yok");
            else
            {
                if (!en.TryGetValue("KYGA · 07", out var lineEn) || lineEn != "KYGA · 07") problems.Add("KYGA · 07: EN '" + lineEn + "'");
                if (line.text != "KYGA · 07") problems.Add("KYGA · 07: yazı '" + line.text + "'");
                if (line.font != desk.Font(DeskFont.CpBold)) problems.Add("KYGA · 07: font " + (line.font != null ? line.font.name : "yok"));
                if (Mathf.Abs(line.fontSize - 0.062f) > 1e-4f) problems.Add("KYGA · 07: punto " + line.fontSize + " ≠ 0,062 (em 6,2 mm)");
                if (line.enableAutoSizing) problems.Add("KYGA · 07: otomatik punto");
                Near(new Color(233f / 255f, 223f / 255f, 194f / 255f, 0.65f), line.color, "KYGA · 07");
                var mm = line.transform.localPosition * 1000f;
                if (Mathf.Abs(mm.x - 55f) > 0.5f || mm.y < 14f || mm.y > 20f) problems.Add("KYGA · 07: Cover yereli " + mm + " (x 55, alttan ≈ 14 mm)");
            }

            // İŞ EMRİ'nin damgası (EKSİK, HAZIR, n/m, DURDU)
            var order = Reference<WorkOrderView>(View3D, "order");
            var stamp = Reference<TMP_Text>(order, "stampText");
            if (!(stamp is TextMeshPro)) problems.Add("damga 3B TMP değil");
            if (stamp.font != desk.Font(DeskFont.CpBold)) problems.Add("damga: font CP-Bold değil");
            if (Mathf.Abs(stamp.fontSize - PersonCardLayout.FontSize(21)) > 1e-4f) problems.Add("damga: punto " + stamp.fontSize + " ≠ 21 px");
            if (!string.IsNullOrEmpty(stamp.text)) problems.Add("damga boş kaydedilmeli: '" + stamp.text + "'");
            if (stamp.GetComponent<DeskLocText>() != null) problems.Add("damga: DeskLocText");
            if (stamp.enableAutoSizing || stamp.textWrappingMode != TextWrappingModes.NoWrap) problems.Add("damga: otomatik punto ya da sarma");
            var root = order.Stamp.transform;
            if (root.gameObject.activeSelf) problems.Add("damga etkin kaydedilmiş");
            var rel = Quaternion.Inverse(model.transform.rotation) * root.rotation;
            if (Quaternion.Angle(Quaternion.Euler(0f, 0f, 2.9f), rel) > 0.05f) problems.Add("damga: dönüş " + rel.eulerAngles + " (tasarım −2,9° = Unity z +2,9°)");
            var mmStamp = BoardLayout.LocalToMm(model.transform.InverseTransformPoint(root.position));
            if (Vector2.Distance(mmStamp, BoardLayout.OrderMissing.center) > 0.5f) problems.Add("damga yerinde değil (board.layoutMm.orderMissing): " + mmStamp);
            var stampHalf = Extent(BoardLayout.OrderMissing.size / 2f, 2.9f);
            var around = new Rect(mmStamp - stampHalf, stampHalf * 2f);
            if (!Inside(BoardLayout.Sheet, around)) problems.Add("damga formdan taşıyor: " + around);
            if (around.Overlaps(new Rect(BoardLayout.Recipe - BoardLayout.RecipeStripSizeMm / 2f, BoardLayout.RecipeStripSizeMm))) problems.Add("damga tarif kartıyla çakışıyor");
            for (int i = 0; i < BoardLayout.OrderSlotCount; i++)
                if (around.Overlaps(BoardLayout.OrderSlot(i, BoardLayout.OrderSlotCount))) problems.Add("damga yuva " + i + " ile çakışıyor");
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        static bool Inside(Rect outer, Rect inner) => outer.Contains(inner.min) && outer.Contains(inner.max);

        /// <summary>Dönük dikdörtgenin eksen hizalı yarı boyutu (mm, derece).</summary>
        static Vector2 Extent(Vector2 half, float degrees)
        {
            float r = Mathf.Abs(degrees) * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(half.x * c + half.y * s, half.x * s + half.y * c);
        }

        /// <summary>D5 = c: defter ve üretim sesleri (115–119) bankada yer tutucu klipli (klipsiz cue sessiz kalırdı).</summary>
        [Test]
        public void SoundBank_BookCuesHaveClips()
        {
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(SoundBankPath);
            Assert.IsNotNull(bank, SoundBankPath);
            foreach (var cue in new[] { Cue.BoardBookOpen, Cue.BoardPageTurn, Cue.BoardBookClose, Cue.BoardRecipeLift, Cue.BoardProductSlide })
            {
                Assert.That((int)cue, Is.InRange(115, 119), cue.ToString());
                Assert.IsNotNull(bank.Cue(cue).clip, cue + ": klip yok (D5 = c)");
            }
        }

        // ================================================================== yardımcılar

        static T Reference<T>(Object owner, string field) where T : Object
        {
            var property = new SerializedObject(owner).FindProperty(field);
            Assert.IsNotNull(property, owner.GetType().Name + "." + field);
            var reference = property.objectReferenceValue as T;
            Assert.IsNotNull(reference, owner.GetType().Name + "." + field);
            return reference;
        }
    }
}
