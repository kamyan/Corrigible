using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Revizyon 3 · Aşama 3 kart yüzleri (PLAN §5.1 E8–E10, eleştirmen 5 ve 6): dört kart prefab'ının kökü, iç içe modeli ve yüz tuvali;
    /// yüz mm'si → RectTransform yerleşimi (§3.2–3.4 tabloları, ± 0,05 mm); yazı kuralları (otomatik punto yok, paylaşılan font
    /// malzemesi, ışın hedefi yok, DeskLocText yok, en çok 4 font malzemesi); portre kütüphanesinin kırpması ve en kötü TR/EN yazıların tek
    /// satıra sığması.
    /// Prefab'lar <c>Corrigible/Revizyon 3/Aşama 3/Kart prefab'larını kur</c> ile kurulur; yoksa testler atlanır.
    /// Aşama 5 (PLAN §1.6, W2): tarif kartı (<c>RecipeCard.prefab</c>) aynı kalıpta; yüz düzeni, ilerleme kutuları, TR/EN taşma.
    /// Ek 5 · Ek5-F3: kişi kartı yatay fiş oldu (modelsiz ve tuvalsiz 3B kâğıt); yüzü, yazıları ve portresi <c>Rev6PersonCardTests</c>'te.
    /// </summary>
    public class Rev3CardFaceTests
    {
        const string Dir = "Assets/Corrigible/Desk/Prefabs/Rev3Board/";
        const string PersonPath = Dir + "PersonCard.prefab", ItemPath = Dir + "ItemCard.prefab";
        const string MaterialPath = Dir + "MaterialCard.prefab", ChipPath = Dir + "ChipCard.prefab";
        /// <summary>Aşama 5 (R18b): tarif kartı; Aşama 5'in tek seferlik kurulumuyla oluştu (script silindi).</summary>
        const string RecipePath = Dir + "RecipeCard.prefab";
        const string TablePath = "Assets/Corrigible/Resources/Localization/strings.txt";
        const float Tol = 0.05f;   // mm

        struct Spec
        {
            public string Path, Model;
            public BoardCardKind Kind;
            public Vector2 Mm;
            public Spec(string path, string model, BoardCardKind kind, float w, float h) { Path = path; Model = model; Kind = kind; Mm = new Vector2(w, h); }
        }

        static readonly Spec[] Specs =
        {
            // Ek 5 · F8: depodaki eşya 140 × 76 px, hammadde kartı 112 × 76 px; F6: fiş iş emrinin yuva kâğıdı, 104 × 70 px (model gövdesi çalışma anında gizli)
            new Spec(ItemPath, "CardItem", BoardCardKind.Item, 123.6f, 67.1f),
            new Spec(MaterialPath, "CardMaterial", BoardCardKind.Material, 98.9f, 67.1f),
            new Spec(ChipPath, "CardChip", BoardCardKind.Chip, 91.8f, 61.8f),
            new Spec(RecipePath, "CardRecipe", BoardCardKind.Recipe, 112, 80),
        };

        static bool Canvasless(Spec s) => s.Kind == BoardCardKind.Chip || s.Kind == BoardCardKind.Material || s.Kind == BoardCardKind.Item;

        readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in spawned) if (o != null) Object.DestroyImmediate(o);
            spawned.Clear();
            Loc.SetLanguage(Loc.Turkish);
        }

        // ================================================================== E8 · kök, model, tuval

        [Test]
        public void Prefabs_RootColliderModelAndFaceCanvas()
        {
            foreach (var spec in Specs)
            {
                var prefab = Load(spec.Path);
                string n = spec.Kind + ": ";
                var view = prefab.GetComponent<BoardCardView>();
                Assert.IsTrue(view != null, n + "kökte BoardCardView");
                Assert.AreEqual(spec.Kind, view.Kind, n + "tür");

                var box = prefab.GetComponent<BoxCollider>();
                Assert.IsTrue(box != null, n + "kökte BoxCollider");
                Assert.AreSame(box, view.Collider, n + "BoardCardView.hit");
                Near(new Vector3(spec.Mm.x / 1000f, spec.Mm.y / 1000f, 0.004f), box.size, 1e-5f, n + "çarpıştırıcı boyutu");
                Near(new Vector3(0, 0, -0.002f), box.center, 1e-5f, n + "çarpıştırıcı merkezi");

                var model = prefab.transform.Find("Model");
                Assert.IsTrue(model != null, n + "Model çocuğu");
                var source = PrefabUtility.GetCorrespondingObjectFromSource(model.gameObject);
                Assert.IsNotNull(source, n + "Model iç içe prefab olmalı");
                Assert.AreEqual(Rev3ModelImporter.PrefabPath("board", spec.Model), AssetDatabase.GetAssetPath(source), n + "Model kaynağı");
                Assert.AreSame(model.GetComponent<Rev3Model>(), view.Model, n + "BoardCardView.model");
                Assert.IsNotNull(view.Body, n + "BoardCardView.body");

                var contents = PrefabUtility.LoadPrefabContents(spec.Path);
                try
                {
                    var m = contents.transform.Find("Model").gameObject;
                    Assert.IsFalse(PrefabUtility.HasPrefabInstanceAnyOverrides(m, false), n + "iç içe modelde geçersiz kılma olmamalı");
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }

                Assert.IsEmpty(prefab.GetComponentsInChildren<GraphicRaycaster>(true), n + "GraphicRaycaster olmamalı");
                Assert.IsEmpty(prefab.GetComponentsInChildren<Mask>(true), n + "Mask olmamalı");
                Assert.IsEmpty(prefab.GetComponentsInChildren<RectMask2D>(true), n + "RectMask2D olmamalı");
                if (Canvasless(spec))
                {
                    // Ek 5 · F6, F8: fişin ve hammadde kartının yüzü tuvalsiz, K4 kâğıdı; kökü kâğıdın ortası
                    Assert.IsEmpty(prefab.GetComponentsInChildren<Canvas>(true), n + "tuval yok");
                    Assert.IsTrue(view.DesignPaper, n + "model gövdesi gizli");
                    Assert.IsNull(Field<Material>(view, "faceMaterial"), n + "gizli gövdeye malzeme bağlanmaz");
                    if (spec.Kind == BoardCardKind.Item)
                    {
                        // Ek5-F10: eski 80 × 50 yüz kalktı; eşyanın kit kâğıdı (sahibinde) ve kit kartı (depoda) var
                        Assert.IsNull(view.Face, n + "eski yüz yok");
                        CollectionAssert.AreEquivalent(new[] { "Model", "Cep yüzü", "Depo yüzü" }, prefab.transform.Cast<Transform>().Select(t => t.name).ToArray(), n + "çocuklar");
                        Assert.AreSame(prefab.transform.Find("Cep yüzü").GetComponent<ItemChipFace>(), view.ChipFace, n + "kit kâğıdı");
                        Assert.AreSame(prefab.transform.Find("Depo yüzü").GetComponent<ItemDepotFace>(), view.DepotFace, n + "kit kartı");
                        continue;
                    }
                    Near(Vector3.zero, view.Face.transform.localPosition, 1e-6f, n + "yüzün yeri");
                    var paper = view.Face.GetComponentsInChildren<BoardPaper>(true).Single(p => p.name == "Kâğıt");
                    Near((Vector3)(spec.Mm / 1000f) + Vector3.forward, paper.transform.localScale, 5e-5f, n + "kâğıdın boyu");
                    continue;
                }

                var face = prefab.transform.Find("Face") as RectTransform;
                Assert.IsTrue(face != null, n + "Face çocuğu (RectTransform)");
                var canvas = face.GetComponent<Canvas>();
                Assert.IsTrue(canvas != null, n + "Face tuvali");
                Assert.AreEqual(RenderMode.WorldSpace, canvas.renderMode, n + "World Space");
                Assert.AreSame(face.GetComponent<CardFace>(), view.Face, n + "BoardCardView.face");
                Assert.AreEqual(spec.Kind, view.Face.Kind, n + "yüz türü");
                Near(spec.Mm, face.sizeDelta, 1e-4f, n + "tuval sizeDelta = kart mm");
                Near(new Vector2(0, 1), face.pivot, 1e-6f, n + "sol üst pivot");
                Near(Vector3.one * 0.001f, face.localScale, 1e-7f, n + "ölçek 0,001");
                Near(new Vector3(-spec.Mm.x / 2000f, spec.Mm.y / 2000f, -0.0010f), face.localPosition, 1e-6f, n + "tuval konumu");
                Assert.AreEqual(Quaternion.identity, face.localRotation, n + "tuval dönüşü");
            }
        }

        [Test]
        public void FaceCanvasCorners_MatchModelFaceSlot()
        {
            foreach (var spec in Specs.Where(s => !Canvasless(s)))
            {
                var card = Spawn(spec.Path);
                var slot = card.Model != null ? card.Model.Slot("FACE") : null;
                Assert.IsNotNull(slot, spec.Kind + ": modelde FACE yuvası");
                var a = new Vector3[4];
                ((RectTransform)slot.transform).GetWorldCorners(a);
                var b = new Vector3[4];
                ((RectTransform)card.Face.transform).GetWorldCorners(b);
                for (int i = 0; i < 4; i++)
                    Assert.Less(Vector3.Distance(a[i], b[i]), 0.0001f, spec.Kind + ": tuval köşesi " + i + " FACE ± 0,1 mm (" + a[i].ToString("F5") + " / " + b[i].ToString("F5") + ")");
            }
        }

        // ================================================================== E9 · yerleşim

        [Test]
        public void MaterialChipFaces_LayoutMatchesPlan()
        {
            // hammadde (Ek5-F8): yalnız ad (CP 700 15 px; taban 22) ve depoda kalan sayı (34 px, sağa dayalı; taban 66); sıfır turuncu
            var mat = Spawn(MaterialPath);
            var mf = mat.Face as MaterialCardFace;
            Assert.IsNotNull(mf, "MaterialCardFace");
            mat.Bind(new MaterialCardData { Kind = "devre", Name = "DEVRE", Stock = 12, Free = 10, Held = 2, HoverLine = "serbest 10 · stok 12 · ayrı 2" });
            CollectionAssert.AreEquivalent(new[] { "DEVRE", "10" }, mf.AllTexts.Select(t => t.text).ToArray(), "yalnız ad ve serbest sayı");
            Assert.IsEmpty(mf.GetComponentsInChildren<Graphic>(true).Where(g => !(g is TMP_Text)), "simge, pip yok");
            Assert.AreEqual("serbest 10 · stok 12 · ayrı 2", mat.Line, "stok ve ayrılan üstüne gelince");
            var half = BoardLayout.MaterialSizeMm / 2000f;
            float metre = PersonCardLayout.Metre;
            Near(new Vector2(-half.x + 10 * metre, half.y - 22 * metre), (Vector2)mf.MaterialName.transform.localPosition, 2e-5f, "hammadde adı");
            Assert.AreEqual(PersonCardLayout.FontSize(15), mf.MaterialName.fontSize, 1e-5f, "ad 15 px");
            Near(new Vector2(half.x - 12 * metre, half.y - 66 * metre), (Vector2)mf.FreeText.transform.localPosition, 2e-5f, "serbest sayı");
            Assert.AreEqual(PersonCardLayout.FontSize(34), mf.FreeText.fontSize, 1e-5f, "sayı 34 px");
            Assert.AreEqual(1f, mf.FreeText.rectTransform.pivot.x, "sayı sağa dayalı");
            Color32 ink = new Color32(0x2B, 0x27, 0x22, 0xFF), empty = new Color32(0xC8, 0x57, 0x2B, 0xFF);
            Assert.AreEqual((Color)ink, mf.FreeText.color, "sayı mürekkep");
            mat.Bind(new MaterialCardData { Kind = "devre", Name = "DEVRE", Stock = 2, Free = 0, Held = 2 });
            Assert.AreEqual("0", mf.FreeText.text);
            Assert.AreEqual((Color)empty, mf.FreeText.color, "sıfır turuncu");

            // fiş (Ek5-F6): iş emrinin dolu yuvası; ad CP 700 18 px ortada, taban yuvanın üstünden 42 px; sağ üstte tik; boyu girdi sayısından
            var chip = Spawn(ChipPath);
            var cf = chip.Face as ChipCardFace;
            Assert.IsNotNull(cf, "ChipCardFace");
            chip.Bind(new ChipData { Id = "chip:metal:0", Kind = "metal", Name = "METAL" });
            Assert.AreEqual("METAL", cf.ChipName.text);
            Assert.IsFalse(chip.Body.enabled, "fişin model gövdesi çalışma anında gizli");
            Assert.AreEqual(Corrigible.Core.Loc.T("depodan"), chip.Line, "geldiği yer üstüne gelince");
            foreach (int used in new[] { 3, 4 })
            {
                float px = used == 3 ? 18f : 15f;
                chip.FitChip(used, px);
                var want = BoardLayout.OrderSlot(0, used).size / 1000f;
                Assert.Less(Vector2.Distance(want, cf.Paper.Paper.localScale), 1e-5f, used + " girdide kâğıdın boyu");
                Assert.Less(Vector2.Distance(want, chip.Collider.size), 1e-5f, used + " girdide çarpıştırıcı kâğıt kadar");
                Assert.AreEqual(PersonCardLayout.FontSize(px), cf.ChipName.fontSize, 1e-5f, used + " girdide punto");
                Assert.AreEqual(want.y / 2 - 42 * PersonCardLayout.Metre, cf.ChipName.transform.localPosition.y, 1e-5f, "adın tabanı");
                Assert.Less(Vector2.Distance(want / 2, cf.Paper.Check.localPosition), 1e-5f, "tik kâğıdın sağ üst köşesinden");
            }
            Assert.IsNull(Field<PartDriver>(chip, "magnet"), "fişte mıknatıs yok");
        }

        // ================================================================== E10 · yazı kuralları

        [Test]
        public void CardTexts_NoAutoSize_SharedMaterial_NoRaycast_NoLocText()
        {
            HashSet<Material> materials = new HashSet<Material>(), inks = new HashSet<Material>();
            foreach (var spec in Specs)
            {
                var prefab = Load(spec.Path);
                string n = spec.Kind + ": ";
                var texts = prefab.GetComponentsInChildren<TMP_Text>(true);
                Assert.IsNotEmpty(texts, n + "yazı yok");
                foreach (var t in texts)
                {
                    string w = n + t.name + ": ";
                    Assert.IsFalse(t.enableAutoSizing, w + "otomatik punto");
                    Assert.IsNotNull(t.font, w + "font");
                    Assert.IsFalse(t.raycastTarget, w + "raycastTarget");
                    if (t.GetComponent<BoardInk>() != null)
                    {
                        inks.Add(t.fontSharedMaterial);
                        // Ek 5 · F4, F6: kit kâğıdının, fişin ve tarif kartının form yüzünün adı K4 kâğıtlarının yazı malzemelerinde (board.k4v8.textMaterials)
                        StringAssert.StartsWith("Assets/Corrigible/Desk/Art/Rev6/Ek5/Siginak/Materials/e5_k4_yazi_", AssetDatabase.GetAssetPath(t.fontSharedMaterial), w + "paylaşılan K4 yazı malzemesi");
                        continue;
                    }
                    materials.Add(t.fontSharedMaterial);
                    Assert.AreSame(t.font.material, t.fontSharedMaterial, w + "fontSharedMaterial == font.material");
                    Assert.AreEqual(TextOverflowModes.Overflow, t.overflowMode, w + "taşma kipi");
                }
                foreach (var g in prefab.GetComponentsInChildren<Graphic>(true))
                    Assert.IsFalse(g.raycastTarget, n + g.name + ": raycastTarget");
                Assert.IsEmpty(prefab.GetComponentsInChildren<DeskLocText>(true), n + "kart yazılarında DeskLocText olmamalı");

                var face = prefab.GetComponent<BoardCardView>().Face;
                if (face == null) continue;   // eşya: iki yüzünün yazıları BoardInk'te
                foreach (var (text, _) in face.SingleLineFields)
                    Assert.AreEqual(TextWrappingModes.NoWrap, text.textWrappingMode, n + text.name + ": tek satırlık alan sarmamalı");
            }
            Assert.AreEqual(5, inks.Count, "K4 kâğıtlarının yazı malzemeleri: kit ve fiş, depo adı, depo sayısı, ×n (CP) ve tarif (LF): " + string.Join(", ", inks.Select(m => m.name)));
            Assert.LessOrEqual(materials.Count, 4, "kartlarda en çok 4 font malzemesi (eleştirmen 6): " + string.Join(", ", materials.Select(m => m.name)));
        }

        [Test]
        public void PortraitLibrary_Crop()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Unlit/Texture");
            Assert.IsNotNull(shader, "test gölgelendiricisi");
            var template = new Material(shader);
            var tex = new Texture2D(4, 4);
            var lib = ScriptableObject.CreateInstance<PortraitLibrary>();
            spawned.Add(lib); spawned.Add(template); spawned.Add(tex);
            lib.Configure(new[] { new PortraitLibrary.Entry { key = "cem", tex = tex } }, template, tex);
            var m = lib.For("Cem");
            Assert.IsNotNull(m, "Cem'in portre malzemesi");
            bool baseMap = m.HasProperty("_BaseMap");
            var scale = baseMap ? m.GetTextureScale("_BaseMap") : m.mainTextureScale;
            var offset = baseMap ? m.GetTextureOffset("_BaseMap") : m.mainTextureOffset;
            Near(new Vector2(0.7600f, 0.7353f), scale, 1e-3f, "portre kırpma ölçeği");
            Near(new Vector2(0.1200f, 0.1882f), offset, 1e-3f, "portre kırpma kayması");
            lib.ClearCache();
        }

        [Test]
        public void Bind_SameData_DoesNotRewrite()
        {
            var card = Spawn(PersonPath);
            card.Portraits = null;
            card.English = false;
            var d = Person("Cem", "Elektronikçi", "Teknisyen", false);
            card.Bind(d);
            int n = CardFace.ChangedBinds;
            card.Bind(d);
            Assert.AreEqual(n, CardFace.ChangedBinds, "aynı veri yeniden yazılmamalı");
            d.StatValues[0] = "2/4";
            card.Bind(d);
            Assert.AreEqual(n + 1, CardFace.ChangedBinds, "değişen veri bir kez yazılmalı");
        }

        // ================================================================== taşma · TR ve EN

        [Test]
        public void Overflow_TrEn()
        {
            var failures = new List<string>();
            foreach (bool english in new[] { false, true })
            {
                string lang = english ? "EN" : "TR";
                // hammadde ve fiş
                var mat = Spawn(MaterialPath);
                var mf = (MaterialCardFace)mat.Face;
                var chip = Spawn(ChipPath);
                var cf = (ChipCardFace)chip.Face;
                var matNames = MaterialNames(english);
                for (int k = 0; k < BoardLayout.MaterialKinds.Length; k++)
                {
                    string kind = BoardLayout.MaterialKinds[k];
                    mat.Bind(new MaterialCardData { Kind = kind, Name = matNames[k], Stock = 99, Free = 88, Held = 11 });
                    CheckSingleLines(mf, lang + " hammadde", failures);
                    chip.Bind(new ChipData { Id = "chip:" + kind + ":0", Kind = kind, Name = matNames[k], Index = 0 });
                    CheckSingleLines(cf, lang + " fiş", failures);
                }
            }
            Assert.IsEmpty(failures, "taşan ya da sarılan alanlar:\n" + string.Join("\n", failures));
        }

        static void CheckSingleLines(CardFace face, string what, List<string> failures)
        {
            foreach (var (t, max) in face.SingleLineFields)
            {
                if (t == null || !t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text)) continue;
                t.ForceMeshUpdate(true, true);
                bool world = t is TextMeshPro;   // 3B yazı metre; preferredWidth 10 mm'ye yuvarlanır
                float width = world ? t.textBounds.size.x * 1000f : t.preferredWidth;
                int lines = t.textInfo.lineCount;
                bool fitsRect = max <= t.rectTransform.rect.width * (world ? 1000f : 1f) + 0.01f;
                if (lines != 1 || width > max + 0.01f || (fitsRect && t.isTextOverflowing))
                    failures.Add(what + "/" + t.name + ": '" + t.text + "' " + width.ToString("0.0") + " > " + max.ToString("0.0") + " mm, satır " + lines
                        + (t.isTextOverflowing ? ", taşıyor" : ""));
            }
        }

        static void CheckFit(TMP_Text t, float max, string what, List<string> failures)
        {
            if (t == null || string.IsNullOrEmpty(t.text)) return;
            t.ForceMeshUpdate(true, true);
            // preferredWidth 0,01 birime yukarı yuvarlanır: mm tuvalinde önemsiz, metre ölçekli 3B sözcükte 10 mm. Orada çizilen sınır.
            float width = max < 1f ? t.textBounds.size.x : t.preferredWidth;
            if (t.textInfo.lineCount > 1 || width > max * 1.001f)
                failures.Add(what + ": '" + t.text + "' " + width.ToString("0.0000") + " > " + max.ToString("0.0000"));
        }

        /// <summary>
        /// Depodaki kit kartı (Ek5-F8), depodaki her tür sayısında ve iki dilde: ad en çok iki satır, ad ve sayı kartın içinde ve birbirinin dışında, çarpıştırıcı
        /// kart kadar. Tasarımın kartında ve iki satırlık ızgarada ad 15 px; daha alçak kartta (yedi ve daha çok tür) sığana dek küçülür.
        /// </summary>
        [Test]
        public void DepotCard_AllItemNames_FitAtEveryCount()
        {
            var card = Spawn(ItemPath);
            var face = card.DepotFace;
            var kinds = BoardLayout.KitKinds.Concat(BoardLayout.GearKinds).ToArray();
            var failures = new List<string>();
            float smallest = float.MaxValue;
            foreach (string lang in new[] { Loc.Turkish, Loc.English })
            {
                Loc.SetLanguage(lang, lang == Loc.English ? Loc.ParseTable(File.ReadAllText(TablePath))[lang] : null);
                for (int n = 1; n <= kinds.Length; n++)
                    foreach (string kind in kinds)
                    {
                        string name = PlanningBoardData.EquipmentName(kind), what = lang + " " + n + " tür, " + name + ": ";
                        card.Bind(new ItemCardData { Id = "esya", Kind = kind, Name = name });
                        card.SetDepotStack(n, "×12");
                        Assert.IsTrue(card.DepotMode);
                        var size = BoardLayout.DepotStack(0, n).size / 1000f;
                        Near(size, (Vector2)card.Collider.size, 1e-5f, what + "çarpıştırıcı");
                        Near(size, (Vector2)face.Paper.localScale, 1e-5f, what + "kâğıt");
                        Assert.Less(Mathf.Abs(face.Shadow.sharedMesh.bounds.size.y / size.y - 1), 1.2f, what + "gölge kartın boyunda");
                        Rect Ink(TMP_Text t)
                        {
                            // harflerin kendisi (textBounds satırın bütün boyunu sayar)
                            t.ForceMeshUpdate(true, true);
                            float k = t.fontSize / t.font.faceInfo.pointSize * t.font.faceInfo.scale * 0.1f;
                            Vector2 lo = Vector2.one * 9, hi = -lo, at = t.transform.localPosition;
                            foreach (var ch in t.textInfo.characterInfo.Take(t.textInfo.characterCount).Where(ch => ch.isVisible))
                            {
                                var m = ch.textElement.glyph.metrics;
                                var p = at + new Vector2(ch.origin + m.horizontalBearingX * k, ch.baseLine + (m.horizontalBearingY - m.height) * k);
                                lo = Vector2.Min(lo, p);
                                hi = Vector2.Max(hi, p + new Vector2(m.width, m.height) * k);
                            }
                            return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
                        }
                        Rect a = Ink(face.NameText), c = Ink(face.CountText), paper = new Rect(-size / 2, size);
                        if (face.NameText.textInfo.lineCount > (n <= 6 ? 2 : 1)) failures.Add(what + face.NameText.textInfo.lineCount + " satır");
                        if (a.Overlaps(c)) failures.Add(what + "ad sayının üstünde");
                        foreach (var r in new[] { a, c })
                            if (r.xMin < paper.xMin || r.xMax > paper.xMax || r.yMin < paper.yMin || r.yMax > paper.yMax) failures.Add(what + "kâğıttan taşıyor " + r + " / " + paper);
                        float em = face.NameText.fontSize / PersonCardLayout.FontSize(1);
                        smallest = Mathf.Min(smallest, em);
                        if (n <= 6) Assert.AreEqual(15f, em, 1e-3f, what + "punto küçülmez");
                    }
            }
            Assert.IsEmpty(failures, string.Join("\n", failures));
            // Ek5-S132 (a): ızgara kalır, sayfalama yok; sınır punto taramasındaki istisnanın alt ucu
            Assert.Greater(smallest, SiginakTextScan.DepotNameFloor, "en küçük ad (px): on iki türde Kumanda kelepçesi ×12");
            TestContext.WriteLine("en küçük ad " + smallest.ToString("0.0") + " px");
        }

        // ================================================================== Aşama 5 · tarif kartı (PLAN §1.6, W2)

        [Test]
        public void Prefab_RecipeCard_RootColliderModelFace()
        {
            var prefab = Load(RecipePath);
            var view = prefab.GetComponent<BoardCardView>();
            Assert.AreEqual(BoardCardKind.Recipe, view.Kind, "tür");
            Assert.IsInstanceOf<RecipeCardFace>(view.Face, "yüz RecipeCardFace");
            Assert.AreEqual(BoardCardKind.Recipe, view.Face.Kind);
            var so = new SerializedObject(view);
            Assert.AreEqual(1, so.FindProperty("faceMaterialSlot").intValue, "yüz malzemesi yuvası 1 (cardFace)");
            var faceMat = Field<Material>(view, "faceMaterial");
            Assert.IsNotNull(faceMat, "yüz malzemesi");
            StringAssert.EndsWith("/CardFace Recipe.mat", AssetDatabase.GetAssetPath(faceMat), "CardFace Recipe.mat");
            var magnet = Field<PartDriver>(view, "magnet");
            Assert.IsNotNull(magnet, "mıknatıs bağlı");
            Assert.AreSame(view.Model.Part("Magnet"), magnet, "mıknatıs = iç içe modelin Magnet parçası");
            Assert.IsNull(Field<PartDriver>(view, "flag"), "tarif kartında bayrak yok");
            Assert.IsNotNull(view.Body, "model gövdesi");

            var rf = (RecipeCardFace)view.Face;
            Assert.AreEqual(5, rf.Icons.Count, "beş çıktı simgesi (Rev6 A3 · K4: kit dizileri 5 elemanlı, 6. kit yuvası kalktı)");
            Assert.AreEqual(BoardLayout.KitKinds.Length, rf.Icons.Count, "çıktı simgeleri kit türleriyle aynı sayıda");
            foreach (var sp in rf.Icons) Assert.IsNotNull(sp, "çıktı simgesi (eşya kartıyla aynı set)");
            Assert.AreEqual(4, rf.MaterialIcons.Count, "dört hammadde simgesi");
            foreach (var sp in rf.MaterialIcons) Assert.IsNotNull(sp, "hammadde simgesi (fiş kartıyla aynı set)");
            Assert.AreEqual(RecipeCardFace.Columns, rf.InputIcons.Count);
            Assert.AreEqual(RecipeCardFace.MaxBoxes, rf.Boxes.Count);
            Assert.AreEqual(RecipeCardFace.MaxBoxes, rf.BoxFills.Count);
            for (int i = 0; i < RecipeCardFace.MaxBoxes; i++)
            {
                Assert.IsNotNull(rf.Boxes[i], "kutu " + i);
                Assert.IsNotNull(rf.BoxFills[i], "kutu dolgusu " + i);
                Assert.IsFalse(rf.Boxes[i].gameObject.activeSelf, "kutu " + i + " başta gizli");
                Assert.IsTrue(rf.BoxFills[i].transform.IsChildOf(rf.Boxes[i].transform), "dolgu kutunun çocuğu");
            }
            Assert.IsEmpty(prefab.GetComponentsInChildren<DeskLocText>(true), "tarif kartında DeskLocText yok");
        }

        [Test]
        public void RecipeCardFace_Layout_Mm()
        {
            var card = Spawn(RecipePath);
            var rf = card.Face as RecipeCardFace;
            Assert.IsNotNull(rf, "RecipeCardFace");
            var face = (RectTransform)rf.transform;

            TextAt(face, rf.NameText, 6f, 15f, 12.1f, HorizontalAlignmentOptions.Left, "tarif adı");
            Width(rf.NameText, 81f, "tarif adı");
            RectAt(face, rf.Icon.rectTransform, new Vector2(88f, 4f), new Vector2(17f, 17f), "çıktı simgesi");
            TextAt(face, rf.NeedsLabel, 6f, 28f, 5.4f, HorizontalAlignmentOptions.Left, "GİRDİ");
            Assert.AreEqual(0.5f / 5.4f * 100f, rf.NeedsLabel.characterSpacing, 0.05f, "GİRDİ aralığı 0,5 mm");
            for (int i = 0; i < RecipeCardFace.Columns; i++)
            {
                // Tesis aşama 9 (K21): üçüncü sütun yalnız üç girdili tarifte açılır ve dar adımla (34 mm) kaydedilir
                float dx = i < 2 ? 50f * i : 34f * i;
                RectAt(face, rf.InputIcons[i].rectTransform, new Vector2(6f + dx, 31f), new Vector2(12f, 12f), "girdi simgesi " + i);
                TextAt(face, rf.InputQty[i], 20f + dx, 42f, 9.5f, HorizontalAlignmentOptions.Left, "girdi sayısı " + i);
                Width(rf.InputQty[i], 28f, "girdi sayısı " + i);
                TextAt(face, rf.InputNames[i], 6f + dx, 54f, 9.4f, HorizontalAlignmentOptions.Left, "girdi adı " + i);
                Width(rf.InputNames[i], 48f, "girdi adı " + i);
            }
            for (int i = 0; i < RecipeCardFace.MaxBoxes; i++)
            {
                RectAt(face, rf.Boxes[i].rectTransform, new Vector2(6f + 8.2f * i, 60f), new Vector2(6.4f, 6.4f), "ilerleme kutusu " + i);
                CentreAt(face, rf.BoxFills[i].rectTransform, new Vector2(6f + 8.2f * i + 3.2f, 63.2f), new Vector2(4f, 4f), "kutu dolgusu " + i);
            }
            TextAt(face, rf.TurnsText, 6f, 74f, 9.4f, HorizontalAlignmentOptions.Left, "süre");
            Width(rf.TurnsText, 52f, "süre");
            TextAt(face, rf.OutText, 107f, 74f, 9.4f, HorizontalAlignmentOptions.Right, "→ 1 ürün");
            Width(rf.OutText, 48f, "→ 1 ürün");

            StringAssert.StartsWith("LF-Bold", rf.NameText.font.name, "ad LF 700");
            foreach (var t in rf.InputNames) StringAssert.StartsWith("LF-Regular", t.font.name, "girdi adı LF 400");
            foreach (var t in new[] { rf.NeedsLabel, rf.TurnsText, rf.OutText, rf.InputQty[0], rf.InputQty[1] })
                StringAssert.StartsWith("CP-Bold", t.font.name, t.name + " CP 700");
            // punto kuralı (D6-A): ad ≥ 12 mm, değerler ≥ 9,4 mm; "GİRDİ" gerekçeli küçük yazı
            Assert.GreaterOrEqual(rf.NameText.fontSize, 12f - Tol);
            foreach (var t in rf.ValueTexts) Assert.GreaterOrEqual(t.fontSize, 9.4f - Tol, t.name + " ≥ 9,4 mm");
            CollectionAssert.AreEqual(new[] { rf.NeedsLabel }, rf.SmallTexts.Select(x => x.text).ToArray(), "tek gerekçeli küçük yazı GİRDİ");
        }

        [Test]
        public void RecipeCard_ProgressBoxes_OnlyMultiShift()
        {
            var card = Spawn(RecipePath);
            var rf = (RecipeCardFace)card.Face;
            void Check(int turns, int done, int visible, int filled)
            {
                card.Bind(Recipe("emp_cell", "EMP hücresi", "metal", "Metal", "devre", "Devre", turns, done, false));
                string n = "Turns " + turns + ", Done " + done + ": ";
                Assert.AreEqual(visible, rf.VisibleBoxes, n + "görünen kutu");
                Assert.AreEqual(filled, rf.FilledBoxes, n + "dolu kutu");
            }
            Check(1, -1, 0, 0);   // tek vardiyalık, defterden kopya
            Check(1, 0, 0, 0);    // tek vardiyalık emir: kutu yok (D7-A)
            Check(2, -1, 0, 0);   // kopya (emir yok): kutu yok
            Check(2, 0, 2, 0);    // başlamamış iki vardiyalık emir
            Check(2, 1, 2, 1);    // 1/2
            Check(2, 2, 2, 2);
            Check(3, 1, 3, 1);    // tesis aşama 9: üç vardiyalık tarif (köpek) üç kutu
            Check(4, 1, 3, 1);    // en çok üç kutu çizilir
            Check(1, -1, 0, 0);   // geri döner
        }

        [Test]
        public void RecipeCard_Bind_SameData_DoesNotRewrite()
        {
            var card = Spawn(RecipePath);
            var d = Recipe("armor", "Zırh plakası", "metal", "Metal", "kumas", "Kumaş", 1, -1, false);
            card.Bind(d);
            Assert.AreEqual("armor", card.Id);
            Assert.AreEqual("Zırh plakası", card.HoverTitle, "üzerine gelme başlığı tarifin adı");
            int n = CardFace.ChangedBinds;
            card.Bind(Recipe("armor", "Zırh plakası", "metal", "Metal", "kumas", "Kumaş", 1, -1, false));
            Assert.AreEqual(n, CardFace.ChangedBinds, "aynı veri yeniden yazılmamalı");
            card.Bind(Recipe("armor", "Zırh plakası", "metal", "Metal", "kumas", "Kumaş", 2, 1, false));
            Assert.AreEqual(n + 1, CardFace.ChangedBinds, "değişen veri bir kez yazılmalı");
            var rf = (RecipeCardFace)card.Face;
            Assert.AreEqual("Zırh plakası", rf.NameText.text);
            Assert.AreEqual("×2", rf.InputQty[0].text);
            Assert.AreEqual("Kumaş", rf.InputNames[1].text);
            Assert.IsNotNull(rf.Icon.sprite, "çıktı simgesi (armor)");
            Assert.AreSame(rf.Icons[3], rf.Icon.sprite, "armor = KitKinds[3]");
            Assert.AreSame(rf.MaterialIcons[2], rf.InputIcons[1].sprite, "kumaş = MaterialKinds[2]");
        }

        /// <summary>
        /// Tek kip: ad 12 mm'den küçülmez; tam adı ad alanına sığmayan tesis tarifi kısa kart adını yazar ("Kumanda kelepçesi" →
        /// "Kelepçe"), sığan ad kısa adı olsa da tam yazılır. Üzerine gelme başlığı hep tam ad; kısa ad değişince yüz yeniden yazar.
        /// </summary>
        [Test]
        public void RecipeCard_LongName_UsesShortCardName()
        {
            var card = Spawn(RecipePath);
            var rf = (RecipeCardFace)card.Face;
            var d = Recipe("clamp", "Kumanda kelepçesi", "devre", "Devre", "metal", "Metal", 1, -1, false);
            d.ShortName = "Kelepçe";
            card.Bind(d);
            Assert.AreEqual("Kelepçe", rf.NameText.text, "sığmayan ad kısa adla yazılır");
            Assert.AreEqual("Kumanda kelepçesi", card.HoverTitle, "üzerine gelme başlığı tam ad");
            float w = rf.NameText.GetPreferredValues(rf.NameText.text, float.PositiveInfinity, float.PositiveInfinity).x;
            Assert.LessOrEqual(w, rf.SingleLineFields.First(f => f.text == rf.NameText).maxWidthMm + 0.05f, "kısa ad sığar");

            var fits = Recipe("turret", "Yaylı taret", "metal", "Metal", "devre", "Devre", 1, -1, false);
            fits.ShortName = "Taret";
            card.Bind(fits);
            Assert.AreEqual("Yaylı taret", rf.NameText.text, "sığan ad kısa adı olsa da tam yazılır");

            var noShort = Recipe("clamp", "Kumanda kelepçesi", "devre", "Devre", "metal", "Metal", 1, -1, false);
            card.Bind(noShort);
            Assert.AreEqual("Kumanda kelepçesi", rf.NameText.text, "kısa adı yoksa tam ad (yedek)");
            int n = CardFace.ChangedBinds;
            card.Bind(d);
            Assert.AreEqual(n + 1, CardFace.ChangedBinds, "kısa adın gelmesi yüzü yeniden yazar");
            Assert.AreEqual("Kelepçe", rf.NameText.text);
        }

        /// <summary>
        /// Tek kip: oyunun bütün tarif adları (beş temel, yedi tesis ekipmanı, beş cevap) TR ve EN'de, kısa kart adıyla birlikte
        /// (<see cref="PlanningBoardData.CardName"/>), tarif kartının ad alanına 12 mm'de sığar.
        /// </summary>
        [Test]
        public void RecipeCard_EveryRecipeName_FitsTrEn()
        {
            var card = Spawn(RecipePath);
            var rf = (RecipeCardFace)card.Face;
            float max = rf.SingleLineFields.First(f => f.text == rf.NameText).maxWidthMm + 0.05f;
            var english = Loc.ParseTable(File.ReadAllText("Assets/Corrigible/Resources/Localization/strings.txt"))[Loc.English];
            var ids = new[] { "kit_tek", "kit_emp", "kit_ana", "armor", "emp_cell" }.Concat(FacilityGear.Kinds).Concat(FacilityGear.Answers);
            var failures = new List<string>();
            try
            {
                foreach (bool en in new[] { false, true })
                {
                    Loc.SetLanguage(en ? Loc.English : Loc.Turkish, en ? english : null);
                    foreach (var id in ids)
                    {
                        var d = Recipe(id, FacilityGear.RecipeName(id), "metal", "Metal", "devre", "Devre", 1, -1, en);
                        d.ShortName = PlanningBoardData.CardName(id);
                        card.Bind(d);
                        float w = rf.NameText.GetPreferredValues(rf.NameText.text, float.PositiveInfinity, float.PositiveInfinity).x;
                        if (w > max) failures.Add($"{(en ? "EN" : "TR")} {id} “{rf.NameText.text}” {w:0.0} > {max:0.0}");
                    }
                }
            }
            finally { Loc.SetLanguage(Loc.Turkish); }
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        /// <summary>
        /// E11: beş tarif × TR/EN, tek ve iki vardiya, bütün ilerleme durumları. Tek satırlık alanlar sığar; süre ile "→ 1 ürün"
        /// arasında ≥ 2 mm; kutular ayraçla ve süre satırıyla çakışmaz; ad kırmızı çizgiyi geçmez; girdi adları ayraca değmez.
        /// </summary>
        [Test]
        public void RecipeCard_Overflow_TrEn()
        {
            var failures = new List<string>();
            var notes = new List<string>();
            var card = Spawn(RecipePath);
            var rf = (RecipeCardFace)card.Face;
            var face = (RectTransform)rf.transform;
            foreach (bool english in new[] { false, true })
            {
                string lang = english ? "EN" : "TR";
                foreach (var r in Recipes(english))
                    foreach (int turns in new[] { 1, 2 })
                        foreach (int done in new[] { -1, 0, 1, 2 })
                        {
                            if (done > turns) continue;
                            card.Bind(Recipe(r[0], r[1], r[2], r[3], r[4], r[5], turns, done, english));
                            string what = lang + " " + r[0] + " " + turns + "/" + done;
                            CheckSingleLines(rf, what, failures);

                            float turnsRight = 6f + rf.TurnsText.preferredWidth, outLeft = 107f - rf.OutText.preferredWidth;
                            // TMP preferredWidth 0,01 mm'ye yuvarlanır; tam 2,0 mm boşluk kabul (tasarımda "2 vardiya" ile "→ 1 ürün" arası)
                            if (outLeft - turnsRight < 2f - 0.05f)
                                failures.Add(what + ": süre (sağ " + turnsRight.ToString("0.0") + ") ile çıktı (sol " + outLeft.ToString("0.0") + ") arası < 2 mm");

                            if (rf.VisibleBoxes > 0 && GlyphExtent(rf.TurnsText, face, notes, out float tTop, out _) && tTop < 60f + 6.4f + 0.3f)
                                failures.Add(what + ": kutular (alt 66,4) süre yazısına (üst " + tTop.ToString("0.00") + ") değiyor");

                            if (GlyphExtent(rf.NameText, face, notes, out _, out float nBottom))
                            {
                                if (nBottom > 18.6f) failures.Add(what + ": ad (alt " + nBottom.ToString("0.00") + ") kırmızı çizgiyi (18,6) geçiyor");
                                else if (nBottom > 18.35f) notes.Add(what + ": ad kırmızı çizgiye değiyor (alt " + nBottom.ToString("0.00") + ")");
                            }
                            foreach (var t in rf.InputNames)
                                if (t.gameObject.activeSelf && GlyphExtent(t, face, notes, out _, out float iBottom) && iBottom > 58f - 0.15f)
                                    failures.Add(what + ": girdi adı '" + t.text + "' (alt " + iBottom.ToString("0.00") + ") ayraca (58) değiyor");
                        }
            }
            if (notes.Count > 0) TestContext.WriteLine(string.Join("\n", notes.Distinct()));
            Assert.IsEmpty(failures, "taşan ya da çakışan alanlar:\n" + string.Join("\n", failures));
        }

        /// <summary>Core'un tarifleri (sırası, adları ve girdi türleri; <c>Simulation.BoardRecipes</c>): kimlik, ad, iki girdi (tür, ad).</summary>
        static IEnumerable<string[]> Recipes(bool english)
        {
            string metal = Tr(english, "Metal", "Metal"), devre = Tr(english, "Devre", "Circuit");
            string kumas = Tr(english, "Kumaş", "Cloth");
            yield return new[] { "armor", Tr(english, "Zırh plakası", "Armour plate"), "metal", metal, "kumas", kumas };
            yield return new[] { "emp_cell", Tr(english, "EMP hücresi", "EMP cell"), "metal", metal, "devre", devre };
            yield return new[] { "kit_tek", Tr(english, "Teknisyen kiti", "Technician kit"), "metal", metal, "devre", devre };
            yield return new[] { "kit_emp", Tr(english, "EMP kiti", "EMP kit"), "metal", metal, "devre", devre };
            yield return new[] { "kit_ana", Tr(english, "Analist kiti", "Analyst kit"), "metal", metal, "devre", devre };
        }

        /// <summary>Kurucunun (W4) verdiği biçimde tarif kartı verisi (EN çoğulu "2 shifts", "→ 1 item", "INPUT").</summary>
        static RecipeCardData Recipe(string id, string name, string k0, string n0, string k1, string n1, int turns, int done, bool english)
        {
            var d = new RecipeCardData
            {
                Id = id, RecipeId = id, Name = name, IconKey = id, Turns = turns, Done = done,
                TurnsLine = turns == 1 ? Tr(english, "1 vardiya", "1 shift") : Fmt(english, "{0} vardiya", "{0} shifts", turns),
                OutLine = Tr(english, "→ 1 ürün", "→ 1 item"), NeedsLabel = Tr(english, "GİRDİ", "INPUT"),
            };
            d.Inputs.Add(new RecipeInput { Kind = k0, Name = n0, Quantity = 2, BookQty = "× 2", CardQty = "×2" });
            d.Inputs.Add(new RecipeInput { Kind = k1, Name = n1, Quantity = 1, BookQty = "× 1", CardQty = "×1" });
            return d;
        }

        // ================================================================== örnek veri

        static PersonCardData Person(string name, string job, string strip, bool english)
        {
            var d = new PersonCardData { Id = "sakin-1", Name = name, Job = job, Strip = strip, StripTone = StripTone.Ink, PortraitKey = name };
            var letters = (english ? "T E A P K" : "T E A Ü M").Split(' ');
            // Kayıt 24: beş konu; kurucu gibi yalnız ilk beş yuvayı doldurur (dizinin kalanı boş kalır)
            for (int i = 0; i < letters.Length; i++) { d.MasteryLetters[i] = letters[i]; d.MasteryTiers[i] = i % 4; }
            d.StatLabels[0] = Tr(english, "CAN", "HP");
            d.StatLabels[1] = Tr(english, "HAR", "MOVE");
            d.StatLabels[2] = Tr(english, "GÜÇ", "POWER");
            d.StatValues[0] = "3/4"; d.StatValues[1] = "5"; d.StatValues[2] = "2";
            return d;
        }

        static string[] MaterialNames(bool english) => new[]
        {
            Tr(english, "METAL", "METAL"), Tr(english, "DEVRE", "CIRCUIT"), Tr(english, "KUMAŞ", "CLOTH"), Tr(english, "KİMYASAL", "CHEMICAL"),
        };

        static Dictionary<string, string> enTable;
        static bool enLoaded;

        /// <summary>Türkçe kaynak; EN'de çeviri tablosundaki karşılık, yoksa <paramref name="enFallback"/> (henüz birleşmemiş yazı).</summary>
        static string Tr(bool english, string tr, string enFallback)
        {
            if (!english) return tr;
            if (!enLoaded)
            {
                enLoaded = true;
                if (File.Exists(TablePath))
                {
                    var table = Loc.ParseTable(File.ReadAllText(TablePath));
                    if (table.TryGetValue(Loc.English, out var en)) enTable = en;
                }
            }
            return enTable != null && enTable.TryGetValue(tr, out var v) && !string.IsNullOrEmpty(v) ? v : enFallback;
        }

        static string Fmt(bool english, string tr, string enFallback, params object[] args) =>
            string.Format(english ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo("tr-TR"), Tr(english, tr, enFallback), args);

        // ================================================================== yardımcılar

        static GameObject Load(string path)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (p == null) Assert.Ignore("Kart prefab'ı yok (Corrigible/Revizyon 3/Aşama 3/Kart prefab'larını kur): " + path);
            return p;
        }

        BoardCardView Spawn(string path)
        {
            var go = Object.Instantiate(Load(path));
            spawned.Add(go);
            var view = go.GetComponent<BoardCardView>();
            Assert.IsTrue(view != null, path + ": BoardCardView");
            return view;
        }

        static T Field<T>(Object owner, string field) where T : Object
        {
            var p = new SerializedObject(owner).FindProperty(field);
            Assert.IsNotNull(p, owner.GetType().Name + "." + field + " alanı");
            return p.objectReferenceValue as T;
        }

        /// <summary>Dünya noktası → face mm (sol üstten, y aşağı).</summary>
        static Vector2 FaceMm(RectTransform face, Vector3 world)
        {
            var l = face.InverseTransformPoint(world);
            return new Vector2(l.x, -l.y);
        }

        /// <summary>Yazının taban çizgisi noktası (Baseline hizasında dikdörtgenin dikey ortası; yatayda hizanın ucu), face mm.</summary>
        static Vector2 BaselineMm(RectTransform face, TMP_Text t)
        {
            var c = new Vector3[4];
            t.rectTransform.GetWorldCorners(c);
            Vector3 left = (c[0] + c[1]) * 0.5f, right = (c[2] + c[3]) * 0.5f;
            var h = t.horizontalAlignment;
            var p = h == HorizontalAlignmentOptions.Right ? right : h == HorizontalAlignmentOptions.Center ? (left + right) * 0.5f : left;
            return FaceMm(face, p);
        }

        static void TextAt(RectTransform face, TMP_Text t, float x, float baseline, float em, HorizontalAlignmentOptions align, string what)
        {
            Assert.IsNotNull(t, what + " bağlı değil");
            Assert.AreEqual(VerticalAlignmentOptions.Baseline, t.verticalAlignment, what + ": taban çizgisi hizası");
            Assert.AreEqual(align, t.horizontalAlignment, what + ": yatay hiza");
            Near(new Vector2(x, baseline), BaselineMm(face, t), Tol, what + " taban çizgisi (face mm)");
            Assert.AreEqual(em, t.fontSize, Tol, what + " em (mm)");
        }

        // ================================================================== Ek 5 · F4 · kit kâğıdı

        /// <summary>
        /// Sahibi olan eşya kit kâğıdı yüzünde (kaynak/three/k4v8.js slip()): 200 × 26 px kâğıt, yalnız adı, CP 700 15 px, sol pay 12, taban 18; sekme,
        /// harf ve iğne yok. Çarpıştırıcı kâğıdın boyunda. 176 px'e sığmayan ad iki satıra sarar (punto küçülmez), 22 px'lik kâğıtta tek satıra iner.
        /// </summary>
        [Test]
        public void ItemCard_WithAnOwner_IsAKitPaperWithItsNameOnly()
        {
            var card = Spawn(ItemPath);
            var chip = card.ChipFace;
            Assert.IsNotNull(chip, "ItemChipFace");
            CollectionAssert.AreEquivalent(new[] { "Gölge", "Kâğıt", "Ad" }, chip.transform.Cast<Transform>().Select(t => t.name).ToArray(), "sekme, harf ve iğne yok");
            Assert.IsNotNull(chip.Paper.GetComponent<BoardPaper>(), "kâğıt ışık haritalı");
            Assert.IsNotNull(chip.NameText.GetComponent<BoardInk>(), "yazı BoardInk ile");
            float m = PersonCardLayout.Metre;
            void Bound(string name, float height, int lines)
            {
                card.Bind(new ItemCardData { Id = "esya-1", Kind = "kit_tek", Name = name, Slot = ItemSlotKind.Kit, OwnerId = "sakin-1" });
                card.SetChipHeight(height);
                Assert.IsTrue(card.ChipMode && chip.gameObject.activeSelf && !card.DepotMode, "kit kâğıdı yüzü");
                Near(new Vector3(200 * m, height * m, 1), chip.Paper.localScale, 1e-5f, "kâğıt");
                Near(new Vector3(200 * m, height * m, card.Collider.size.z), card.Collider.size, 1e-4f, "çarpıştırıcı");
                var t = chip.NameText;
                t.ForceMeshUpdate(true, true);
                Assert.AreEqual(name, t.text);
                Assert.AreEqual(lines, t.textInfo.lineCount, name + " · " + height + ": satır");
                Assert.AreEqual(PersonCardLayout.FontSize(15), t.fontSize, 1e-5f, "punto küçülmez");
                Assert.AreEqual(12, (t.transform.localPosition.x + 100 * m) / m, 0.05f, "sol pay px");
                float first = (height * m / 2 - t.transform.localPosition.y - t.textInfo.lineInfo[0].baseline) / m;
                Assert.AreEqual(KitPaperLayout.BaselinePx(height, lines == 2), first, 0.3f, name + " · " + height + ": ilk taban px");
                if (lines == 2) Assert.AreEqual(KitPaperLayout.LinePx(height), (t.textInfo.lineInfo[0].baseline - t.textInfo.lineInfo[1].baseline) / m, 0.3f, name + " · " + height + ": satır aralığı px");
                for (int i = 0; i < t.textInfo.characterCount; i++)
                {
                    var c = t.textInfo.characterInfo[i];
                    if (!c.isVisible) continue;
                    Vector3 a = c.bottomLeft + t.transform.localPosition, b = c.topRight + t.transform.localPosition;
                    Assert.IsTrue(a.x > -100 * m && b.x < 100 * m && a.y > -height * m / 2 && b.y < height * m / 2, name + " · " + height + ": '" + c.character + "' kâğıdın içinde");
                }
            }
            Bound("Teknisyen kiti", 26, 1);
            Assert.AreEqual(18f, KitPaperLayout.BaselinePx(26, false), 1e-4f);
            Assert.IsFalse(chip.Wraps);
            Bound("Zırh plakası", 22, 1);
            Bound("Güçlendirilmiş zırh plakası", 44, 2);
            Assert.IsTrue(chip.Wraps);
            Bound("Güçlendirilmiş zırh plakası", 31, 2);
            Bound("Güçlendirilmiş zırh plakası", 22, 1);
            foreach (var (height, mesh) in new[] { (26f, "200x26"), (22f, "200x22"), (44f, "200x44") })
            {
                card.SetChipHeight(height);
                StringAssert.EndsWith(mesh, chip.Shadow.sharedMesh.name, "gölge kâğıdın boyunda");
            }
        }

        /// <summary>Oyunun on iki eşyasının adı iki dilde de tek satır (PROMPT §2.5'in sarması bugünkü adlarda hiç çalışmaz).</summary>
        [Test]
        public void ItemNames_FitOneLineOnTheKitPaper_TrAndEn()
        {
            var card = Spawn(ItemPath);
            var en = Loc.ParseTable(File.ReadAllText(TablePath))["en"];
            var kinds = new[] { "kit_tek", "kit_emp", "kit_ana", "armor", "emp_cell" }.Concat(FacilityGear.Kinds).ToArray();
            Assert.AreEqual(12, kinds.Length);
            foreach (var kind in kinds)
            {
                string tr = PlanningBoardData.EquipmentName(kind);
                Assert.AreNotEqual(kind, tr, "adı var");
                foreach (var name in new[] { tr, en[tr] })
                {
                    card.Bind(new ItemCardData { Id = "esya-1", Kind = kind, Name = name, OwnerId = "sakin-1" });
                    Assert.IsFalse(card.ChipFace.Wraps, name);
                }
            }
        }

        static void Width(TMP_Text t, float mm, string what) => Assert.AreEqual(mm, t.rectTransform.rect.width, Tol, what + " genişliği (mm)");

        static void RectAt(RectTransform face, RectTransform rt, Vector2 topLeftMm, Vector2 sizeMm, string what)
        {
            Assert.IsNotNull(rt, what);
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            Near(topLeftMm, FaceMm(face, c[1]), Tol, what + " sol üst (face mm)");
            Near(sizeMm, rt.rect.size, Tol, what + " boyutu (mm)");
        }

        static void CentreAt(RectTransform face, RectTransform rt, Vector2 centreMm, Vector2 sizeMm, string what)
        {
            Assert.IsNotNull(rt, what);
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            Near(centreMm, FaceMm(face, (c[0] + c[2]) * 0.5f), Tol, what + " merkezi (face mm)");
            Near(sizeMm, rt.rect.size, Tol, what + " boyutu (mm)");
        }

        /// <summary>Yazının gliflerinin dikey uçları (face mm, y aşağı), font ölçülerinden: üst = taban − bearingY, alt = üst + yükseklik.</summary>
        static bool GlyphExtent(TMP_Text t, RectTransform face, List<string> problems, out float top, out float bottom)
        {
            top = float.PositiveInfinity;
            bottom = float.NegativeInfinity;
            var font = t.font;
            if (font == null) { problems.Add(t.name + ": font yok"); return false; }
            float baseline = BaselineMm(face, t).y;
            float scale = t.fontSize / font.faceInfo.pointSize * font.faceInfo.scale;
            string text = System.Text.RegularExpressions.Regex.Replace(t.text ?? "", "<[^>]*>", "");
            foreach (char ch in text)
            {
                if (char.IsWhiteSpace(ch)) continue;
                if (!font.HasCharacter(ch, false, true) || !font.characterLookupTable.TryGetValue(ch, out var character) || character.glyph == null)
                {
                    problems.Add(t.name + ": fontta '" + ch + "' yok");
                    continue;
                }
                var m = character.glyph.metrics;
                float gTop = baseline - m.horizontalBearingY * scale;
                top = Mathf.Min(top, gTop);
                bottom = Mathf.Max(bottom, gTop + m.height * scale);
            }
            return !float.IsInfinity(top);
        }

        static void Near(Vector2 expected, Vector2 actual, float tol, string what) =>
            Assert.IsTrue(Mathf.Abs(expected.x - actual.x) <= tol && Mathf.Abs(expected.y - actual.y) <= tol,
                what + ": beklenen " + expected.ToString("F4") + ", olan " + actual.ToString("F4"));

        static void Near(Vector3 expected, Vector3 actual, float tol, string what) =>
            Assert.IsTrue(Mathf.Abs(expected.x - actual.x) <= tol && Mathf.Abs(expected.y - actual.y) <= tol && Mathf.Abs(expected.z - actual.z) <= tol,
                what + ": beklenen " + expected.ToString("F6") + ", olan " + actual.ToString("F6"));
    }
}
