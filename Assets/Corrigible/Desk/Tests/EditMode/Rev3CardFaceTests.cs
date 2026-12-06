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
    /// malzemesi, ışın hedefi yok, DeskLocText yok, en çok 4 font malzemesi); portre dörtgeni ve kırpması; ustalık harflerinin
    /// birbirine değmemesi (TR + EN) ve en kötü TR/EN yazıların tek satıra sığması.
    /// Prefab'lar <c>Corrigible/Revizyon 3/Aşama 3/Kart prefab'larını kur</c> ile kurulur; yoksa testler atlanır.
    /// Aşama 5 (PLAN §1.6, W2): tarif kartı (<c>RecipeCard.prefab</c>) aynı kalıpta; yüz düzeni, ilerleme kutuları, TR/EN taşma.
    /// Rev6 3.23 (C-kisi): kişi kartı 84 × 128; beş ustalık satırı ve kare pipler, şerit bandı, YATIŞ çapraz bandı, KISITLI/TECRİT damgası,
    /// YENİ etiketi; iç içe modelin tek geçersiz kılması kök ölçeği. Sayılar literal (token kayması yakalanır) ve <see cref="PersonCardLayout"/>'a eşit.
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

        // Rev6 3.23 (C-kisi): satır merkezleri 43 … 83, harf taban çizgisi merkez + 2,8
        static readonly float[] Baselines = { 45.8f, 55.8f, 65.8f, 75.8f, 85.8f };
        static readonly float[] PipX = { 58.2f, 66.6f, 75.0f };
        static readonly float[] StatCentresTr = { 18f, 46.5f, 70.5f }, StatCentresEn = { 13.5f, 37f, 65.5f };
        static readonly float[] StatWidthsTr = { 30f, 27f, 21f }, StatWidthsEn = { 21f, 26f, 31f };
        static readonly float[] DividersTr = { 33f, 60f }, DividersEn = { 24f, 50f };

        struct Spec
        {
            public string Path, Model;
            public BoardCardKind Kind;
            public Vector2 Mm;
            public Spec(string path, string model, BoardCardKind kind, float w, float h) { Path = path; Model = model; Kind = kind; Mm = new Vector2(w, h); }
        }

        static readonly Spec[] Specs =
        {
            new Spec(PersonPath, "CardPerson", BoardCardKind.Person, 84, 128),
            new Spec(ItemPath, "CardItem", BoardCardKind.Item, 80, 50),
            // Ek 4 · E3 11.8–11.9 (tasarım K4): hammadde kartı 97 × 70, fiş 95 × 55 (kökteki düz kâğıt; model gövdesi çalışma anında gizli)
            new Spec(MaterialPath, "CardMaterial", BoardCardKind.Material, 97, 70),
            new Spec(ChipPath, "CardChip", BoardCardKind.Chip, 95, 55),
            new Spec(RecipePath, "CardRecipe", BoardCardKind.Recipe, 112, 80),
        };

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
                    if (spec.Kind == BoardCardKind.Person)
                    {
                        // Rev6 3.23: 80 × 120 model 84 × 128'e yalnız kök ölçeğiyle (CardPerson.prefab değişmez; Rev3ModelTests kilidi). Ek 4 · E3 11.4
                        // (K4-S11): mıknatıs pirinç raptiye: Magnet'in mesh'i (e3_k4_raptiye) ve malzemesi (k4Pirinc) geçersiz kılınır, başka şey yok
                        var overrides = PrefabUtility.GetObjectOverrides(m, false);
                        var magnet = m.transform.Find("Body/Magnet");
                        Assert.IsNotNull(magnet, n + "Body/Magnet");
                        var allowed = new Object[] { m.transform, magnet.GetComponent<MeshFilter>(), magnet.GetComponent<MeshRenderer>() };
                        Assert.IsTrue(overrides.Count >= 1 && overrides.All(o => allowed.Contains(o.instanceObject)),
                            n + "iç içe modelde yalnız kök dönüşümü ve raptiye: " + string.Join(", ", overrides.Select(o => o.instanceObject.name + " " + o.instanceObject.GetType().Name)));
                        Assert.IsTrue(overrides.Any(o => o.instanceObject == m.transform), n + "kök dönüşümü geçersiz kılınır");
                        Assert.AreEqual(Rev6Ek4RoomMeshes.K4PinMesh, magnet.GetComponent<MeshFilter>().sharedMesh.name, n + "raptiye mesh'i");
                        Assert.AreEqual("e3_k4_pirinc", magnet.GetComponent<MeshRenderer>().sharedMaterial.name, n + "pirinç");
                        var rootSource = PrefabUtility.GetCorrespondingObjectFromSource(m.transform);
                        var paths = (PrefabUtility.GetPropertyModifications(m) ?? new PropertyModification[0])
                            .Where(x => x.target == rootSource && !x.propertyPath.StartsWith("m_LocalPosition") && !x.propertyPath.StartsWith("m_LocalRotation")
                                && !x.propertyPath.StartsWith("m_LocalEulerAnglesHint"))
                            .Select(x => x.propertyPath).ToList();
                        Assert.IsTrue(paths.Count > 0 && paths.All(x => x.StartsWith("m_LocalScale")), n + "kökte yalnız ölçek: " + string.Join(", ", paths));
                        Assert.IsEmpty(PrefabUtility.GetAddedComponents(m), n + "eklenen bileşen olmamalı");
                        Assert.IsEmpty(PrefabUtility.GetRemovedComponents(m), n + "silinen bileşen olmamalı");
                        Assert.IsEmpty(PrefabUtility.GetAddedGameObjects(m), n + "eklenen nesne olmamalı");
                        Near(new Vector3(84f / 80f, 128f / 120f, 1f), m.transform.localScale, 1e-5f, n + "model ölçeği (1,05; 1,0667; 1)");
                    }
                    else Assert.IsFalse(PrefabUtility.HasPrefabInstanceAnyOverrides(m, false), n + "iç içe modelde geçersiz kılma olmamalı");
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }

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

                Assert.IsEmpty(prefab.GetComponentsInChildren<GraphicRaycaster>(true), n + "GraphicRaycaster olmamalı");
                Assert.IsEmpty(prefab.GetComponentsInChildren<Mask>(true), n + "Mask olmamalı");
                Assert.IsEmpty(prefab.GetComponentsInChildren<RectMask2D>(true), n + "RectMask2D olmamalı");
            }
        }

        [Test]
        public void FaceCanvasCorners_MatchModelFaceSlot()
        {
            foreach (var spec in Specs)
            {
                var card = Spawn(spec.Path);
                var slot = card.Model != null ? card.Model.Slot("FACE") : null;
                Assert.IsNotNull(slot, spec.Kind + ": modelde FACE yuvası");
                var a = new Vector3[4];
                ((RectTransform)slot.transform).GetWorldCorners(a);
                if (card.DesignPaper)
                {
                    // Ek 4 · E3 11.8–11.9: tuval kökteki düz kâğıdın (mesh) köşelerinde; model gövdesi gizli (geçersiz kılmasız)
                    var paper = card.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == "Fiş kâğıdı" || f.name == "Kart kâğıdı");
                    var bounds = paper.sharedMesh.bounds;
                    var size = new Vector2(spec.Mm.x / 1000f, spec.Mm.y / 1000f);
                    var tl = paper.transform.TransformPoint(new Vector3(-size.x / 2f, size.y / 2f, 0));
                    var br = paper.transform.TransformPoint(new Vector3(size.x / 2f, -size.y / 2f, 0));
                    a = new[] { new Vector3(tl.x, br.y, a[0].z), new Vector3(tl.x, tl.y, a[1].z), new Vector3(br.x, tl.y, a[2].z), new Vector3(br.x, br.y, a[3].z) };
                    Assert.AreEqual(spec.Mm.x / 1000f, bounds.size.x, 2.5e-3f, spec.Kind + ": kâğıt genişliği (gölge şeridi dahil ≤ 1,3 mm)");
                    if (spec.Kind == BoardCardKind.Chip) card.Bind(new ChipData { Id = "chip:metal:0", Kind = "metal", Name = "METAL" });
                    else card.Bind(new MaterialCardData { Kind = "metal", Name = "METAL", Stock = 3, Free = 3 });
                    Assert.IsFalse(card.Body.enabled, spec.Kind + ": model gövdesi çalışma anında gizli");
                }
                var b = new Vector3[4];
                ((RectTransform)card.Face.transform).GetWorldCorners(b);
                for (int i = 0; i < 4; i++)
                    Assert.Less(Vector3.Distance(a[i], b[i]), 0.0001f, spec.Kind + ": tuval köşesi " + i + " FACE ± 0,1 mm (" + a[i].ToString("F5") + " / " + b[i].ToString("F5") + ")");
            }
        }

        // ================================================================== E9 · yerleşim

        [Test]
        public void PersonFace_LayoutMatchesPlan()
        {
            var card = Spawn(PersonPath);
            var pf = card.Face as PersonCardFace;
            Assert.IsNotNull(pf, "PersonCardFace");
            var face = (RectTransform)pf.transform;

            // Ek 4 · E3 11.4 (K4-S11): ad CP 700, em 14 → 15,9 mm (cards.person.nameMm; tasarımın 18 px'i 1,132 px/mm'de)
            TextAt(face, pf.NameText, 4.6f, 14.6f, 15.9f, HorizontalAlignmentOptions.Left, "ad");
            Assert.AreEqual("CP-Bold SDF", pf.NameText.font.name, "ad CP 700");
            Width(pf.NameText, 61.5f, "ad");
            TextAt(face, pf.JobText, 4.8f, 26.2f, 9.5f, HorizontalAlignmentOptions.Left, "meslek");
            Width(pf.JobText, 76f, "meslek");

            // ustalık: 5 satır × 3 kare pip (Rev6 3.23)
            Assert.AreEqual(5, PersonCardFace.Rows, "beş ustalık satırı (T E A Ü M)");
            Assert.AreEqual(5, pf.Letters.Count, "5 ustalık harfi");
            Assert.AreEqual(15, pf.Pips.Count, "15 pip");
            var theme = SiginakTheme.Active;
            if (theme != null && theme.TryNumber("cards.person.masteryRows", out float rows))
                Assert.AreEqual(rows, PersonCardFace.Rows, "token cards.person.masteryRows");
            for (int i = 0; i < PersonCardFace.Rows; i++)
            {
                Assert.AreEqual(Baselines[i], PersonCardLayout.LetterBaselineMm(i), Tol, "PersonCardLayout harf tabanı " + i);
                TextAt(face, pf.Letters[i], 44f, Baselines[i], 9.5f, HorizontalAlignmentOptions.Left, "ustalık harfi " + i);
                for (int j = 0; j < PersonCardFace.PipsPerRow; j++)
                {
                    var pip = pf.Pips[i * PersonCardFace.PipsPerRow + j];
                    Assert.IsNotNull(pip, "pip " + i + "." + j);
                    Assert.AreEqual(PipX[j], PersonCardLayout.PipXmm(j), Tol, "PersonCardLayout pip x " + j);
                    CentreAt(face, pip.rectTransform, new Vector2(PipX[j], 43f + 10f * i), new Vector2(6.2f, 6.2f), "pip " + i + "." + j);
                }
            }
            Assert.AreEqual("pip_sq_fill", Field<Sprite>(pf, "pipFill")?.name, "dolu kare pip");
            Assert.AreEqual("pip_sq_ring", Field<Sprite>(pf, "pipRing")?.name, "boş kare pip");

            // değerler
            CollectionAssert.AreEqual(StatCentresTr, PersonCardLayout.StatCentres(false), "PersonCardLayout TR merkezler");
            CollectionAssert.AreEqual(StatWidthsTr, PersonCardLayout.StatWidths(false), "PersonCardLayout TR genişlikler");
            CollectionAssert.AreEqual(DividersTr, PersonCardLayout.Dividers(false), "PersonCardLayout TR bölmeler");
            for (int i = 0; i < PersonCardFace.Stats; i++)
            {
                TextAt(face, pf.StatLabels[i], StatCentresTr[i], 97f, 9.5f, HorizontalAlignmentOptions.Center, "değer etiketi " + i);
                TextAt(face, pf.StatValues[i], StatCentresTr[i], 110f, 11.5f, HorizontalAlignmentOptions.Center, "değer " + i);
                Width(pf.StatLabels[i], StatWidthsTr[i], "değer etiketi " + i);
                Width(pf.StatValues[i], StatWidthsTr[i], "değer " + i);
            }
            for (int i = 0; i < 2; i++)
                CentreAt(face, pf.Dividers[i], new Vector2(DividersTr[i], 100.5f), new Vector2(0.3f, 23f), "bölme " + i);

            // şerit ve bandı
            TextAt(face, pf.StripText, 42f, 123f, 9.4f, HorizontalAlignmentOptions.Center, "şerit");
            Width(pf.StripText, 75f, "şerit");
            Assert.IsNotNull(pf.StripBand, "şerit bandı bağlı");
            RectAt(face, pf.StripBand.rectTransform, new Vector2(3f, 114f), new Vector2(78f, 11f), "şerit bandı");
            Assert.AreSame(pf.StripText.transform.parent, pf.StripBand.transform.parent, "bant ve yazı kardeş");
            Assert.AreEqual(pf.StripText.transform.GetSiblingIndex() - 1, pf.StripBand.transform.GetSiblingIndex(), "bant yazının hemen önünde (altında çizilir)");
            Assert.AreEqual(9.4f, pf.StripEmMm, Tol, "şeridin tasarım puntosu");

            // durum katmanları
            var ov = pf.Overlay;
            Assert.IsNotNull(ov, "CardStateOverlay");
            Assert.IsNotNull(ov.Stamp, "YATIŞ bandı");
            PivotAt(face, ov.Stamp, new Vector2(28.5f, 58.5f), 26f, "YATIŞ bandı");
            Near(new Vector2(62f, 13f), ov.Stamp.rect.size, Tol, "YATIŞ bandı boyutu");
            foreach (var g in new Graphic[] { ov.StampFill, ov.StampFrame })
            {
                Assert.IsNotNull(g, "YATIŞ bandının zemini ve çerçevesi");
                Assert.AreSame(ov.Stamp, g.transform.parent, g.name + " bandın çocuğu");
                Near(Vector2.zero, g.rectTransform.anchorMin, 1e-6f, g.name + " gerilir (anchorMin)");
                Near(Vector2.one, g.rectTransform.anchorMax, 1e-6f, g.name + " gerilir (anchorMax)");
                Near(Vector2.zero, g.rectTransform.offsetMin, 1e-4f, g.name + " payı yok");
                Near(Vector2.zero, g.rectTransform.offsetMax, 1e-4f, g.name + " payı yok");
            }
            Assert.AreEqual("stamp_frame", ov.StampFrame.sprite?.name, "YATIŞ çerçevesi çift çizgi");
            Assert.AreEqual(Image.Type.Sliced, ov.StampFrame.type);
            Assert.AreEqual(10f, ov.StampWord.fontSize, Tol, "YATIŞ sözcüğü em");
            Near(new Vector2(0, -1.2f), ov.StampWord.rectTransform.anchoredPosition, Tol, "YATIŞ sözcüğünün taban çizgisi (merkezin 0,12 em altı)");
            Assert.AreEqual(VerticalAlignmentOptions.Baseline, ov.StampWord.verticalAlignment, "YATIŞ sözcüğü hizası");

            Assert.IsNotNull(ov.RestrictStamp, "KISITLI/TECRİT damgası");
            PivotAt(face, ov.RestrictStamp, new Vector2(41.6f, 61f), 6f, "KISITLI damgası");
            Near(new Vector2(60f, 15f), ov.RestrictStamp.rect.size, Tol, "KISITLI damgası boyutu");
            Assert.AreEqual(Image.Type.Tiled, ov.RestrictDashed.type, "KISITLI: kesik çerçeve döşemeli");
            Assert.AreEqual("stamp_frame_dashed", ov.RestrictDashed.sprite?.name);
            Assert.AreEqual(Image.Type.Sliced, ov.RestrictDouble.type, "TECRİT: çift çerçeve 9 dilim");
            Assert.AreEqual("stamp_frame", ov.RestrictDouble.sprite?.name);
            Assert.AreEqual(10f, ov.RestrictedWord.fontSize, Tol, "KISITLI sözcüğü em");
            Assert.IsTrue(ov.RestrictedWord.transform.IsChildOf(ov.RestrictStamp), "sözcük damganın içinde");

            Assert.IsNotNull(ov.NewTag, "YENİ etiketi");
            RectAt(face, ov.NewTag.rectTransform, new Vector2(3.4f, 70.4f), new Vector2(34.6f, 11.2f), "YENİ etiketi");
            Assert.AreEqual(8.6f, ov.NewWord.fontSize, Tol, "YENİ sözcüğü em");

            RectAt(face, ov.LostCorner.rectTransform, new Vector2(54f, 1.6f), new Vector2(28.4f, 28.4f), "KAYIP köşesi");
            CornerWordAt(face, ov.LostWord, new Vector2(74.4f, 9.6f), "KAYIP");
            RectAt(face, ov.SelectedFrame.rectTransform, new Vector2(0.6f, 0.6f), new Vector2(82.8f, 126.8f), "seçim çerçevesi");
            foreach (var t in new Component[] { ov.Stamp, ov.RestrictStamp, ov.NewTag, ov.LostCorner, ov.LostWord, ov.SelectedFrame })
                Assert.IsFalse(t.gameObject.activeSelf, t.name + " başta gizli");

            // Söküldü: YARALI bandı ve sözcüğü, kısıt köşesi (Rev6 3.23); eski İNCELE bayrağı (aşama 7)
            const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            foreach (var gone in new[] { "tape", "injuredWord", "restrictedCorner", "restrictedWord", "flagWord", "flag" })
                Assert.IsNull(typeof(CardStateOverlay).GetField(gone, Private), "CardStateOverlay." + gone + " söküldü");
            Assert.IsNull(typeof(PersonCardFace).GetField("red", Private), "kartta kırmızı yok (S22)");
            var cardFlag = Field<PartDriver>(card, "flag");
            Assert.IsNotNull(cardFlag, "kartın Flag parçası bağlı (gizlemek için)");
            card.Bind(Person("Cem", "Elektronikçi", "Teknisyen", false));
            Assert.IsFalse(cardFlag.gameObject.activeSelf, "bayrak kurulumda gizlenir");

            // EN değer hücreleri (HP 3–24 · MOVE 24–50 · POWER 50–81; harf aralığı sıkılmaz) ve geri dönüş
            CollectionAssert.AreEqual(StatCentresEn, PersonCardLayout.StatCentres(true), "PersonCardLayout EN merkezler");
            CollectionAssert.AreEqual(StatWidthsEn, PersonCardLayout.StatWidths(true), "PersonCardLayout EN genişlikler");
            CollectionAssert.AreEqual(DividersEn, PersonCardLayout.Dividers(true), "PersonCardLayout EN bölmeler");
            card.Portraits = null;
            card.English = true;
            card.Bind(Person("Cem", "Electronics", "Technician", true));
            for (int i = 0; i < PersonCardFace.Stats; i++)
            {
                TextAt(face, pf.StatLabels[i], StatCentresEn[i], 97f, 9.5f, HorizontalAlignmentOptions.Center, "EN değer etiketi " + i);
                Width(pf.StatLabels[i], StatWidthsEn[i], "EN değer etiketi " + i);
                TextAt(face, pf.StatValues[i], StatCentresEn[i], 110f, 11.5f, HorizontalAlignmentOptions.Center, "EN değer " + i);
                Assert.AreEqual(0f, pf.StatLabels[i].characterSpacing, 1e-4f, "EN etiketin harf aralığı sıkılmaz " + i);
            }
            for (int i = 0; i < 2; i++)
                CentreAt(face, pf.Dividers[i], new Vector2(DividersEn[i], 100.5f), new Vector2(0.3f, 23f), "EN bölme " + i);
            card.English = false;
            card.Bind(Person("Cem", "Elektronikçi", "Teknisyen", false));
            for (int i = 0; i < PersonCardFace.Stats; i++)
                TextAt(face, pf.StatLabels[i], StatCentresTr[i], 97f, 9.5f, HorizontalAlignmentOptions.Center, "TR'ye dönen değer etiketi " + i);
        }

        [Test]
        public void ItemMaterialChipFaces_LayoutMatchesPlan()
        {
            // eşya 80 × 50
            var item = Spawn(ItemPath);
            var itf = item.Face as ItemCardFace;
            Assert.IsNotNull(itf, "ItemCardFace");
            var face = (RectTransform)itf.transform;
            TextAt(face, itf.SlotLabel, 5f, 9f, 5.4f, HorizontalAlignmentOptions.Left, "yuva etiketi");
            Assert.AreEqual(0.4f / 5.4f * 100f, itf.SlotLabel.characterSpacing, 0.05f, "yuva etiketi aralığı 0,4 mm");
            TextAt(face, itf.UseLine, 5f, 17.6f, 5.4f, HorizontalAlignmentOptions.Left, "kullanım satırı");
            Width(itf.UseLine, 46f, "kullanım satırı");
            Assert.AreEqual(TextWrappingModes.Normal, itf.UseLine.textWrappingMode, "kullanım satırı sarar");
            RectAt(face, itf.Pictogram.rectTransform, new Vector2(53f, 3.4f), new Vector2(23f, 23f), "piktogram");
            RectAt(face, itf.BandIcon.rectTransform, new Vector2(2.5f, 36.7f), new Vector2(9.6f, 9.6f), "bant simgesi");
            TextAt(face, itf.ItemName, 14.6f, 44.8f, 9.4f, HorizontalAlignmentOptions.Left, "eşya adı");
            Width(itf.ItemName, 63.5f, "eşya adı");

            // kullanım satırının satır aralığı 6,4 mm (yüz doğrudan bağlanır: Ek 4 · E3 11.9'dan beri sahipsiz eşya kit kartı yüzünde, eski yüz gizli)
            itf.Bind(new ItemCardData { Id = "esya-1", Kind = "armor", Name = "Zırh plakası", SlotLabel = "ZIRH", Slot = ItemSlotKind.Armor,
                UseLine = "ilk hasarı karşılar, kırılır ve bir sonraki baskında yeniden takılmalıdır" });
            itf.UseLine.ForceMeshUpdate(true, true);
            var lines = itf.UseLine.textInfo;
            Assert.GreaterOrEqual(lines.lineCount, 2, "satır aralığı ölçümü için iki satır");
            Assert.AreEqual(6.4f, lines.lineInfo[0].baseline - lines.lineInfo[1].baseline, 0.1f, "kullanım satırı aralığı (mm)");

            // hammadde 97 × 70 (Ek 4 · E3 11.9, tasarım K4): ad sol üstte, büyük serbest sayısı sağ altta, "ayrılan n" sol altta; simge, pip,
            // "serbest", "+n" ve "stok n" gizli (board.k4.depot.material)
            var mat = Spawn(MaterialPath);
            var mf = mat.Face as MaterialCardFace;
            Assert.IsNotNull(mf, "MaterialCardFace");
            Assert.IsTrue(mf.DesignK4, "tasarımın kartı");
            face = (RectTransform)mf.transform;
            TextAt(face, mf.MaterialName, 7f, 19.4f, 12.4f, HorizontalAlignmentOptions.Left, "hammadde adı");
            TextAt(face, mf.FreeText, 97f - 8.8f, 61.5f, 23.9f, HorizontalAlignmentOptions.Right, "serbest sayısı");
            TextAt(face, mf.HeldText, 6f, 61.7f, 12.4f, HorizontalAlignmentOptions.Left, "ayrılan n");
            mat.Bind(new MaterialCardData { Kind = "devre", Name = "DEVRE", Stock = 2, Free = 0, Held = 2, StockLine = "stok 2", HeldLine = "ayrı 2" });
            Assert.AreEqual("0", mf.FreeText.text);
            Color zero = SiginakTheme.Active != null && SiginakTheme.Active.TryGet("board.k4.depot.material.free.zeroInk", out var zc) ? zc : (Color)new Color32(0xC8, 0x57, 0x2B, 0xFF);
            Assert.AreEqual(zero, mf.FreeText.color, "sıfır turuncu");
            Assert.AreEqual(Corrigible.Core.Loc.F("ayrılan {0}", 2), mf.HeldText.text, "ayrılan n (yeni satır)");
            foreach (var g in new Graphic[] { Field<Image>(mf, "icon"), mf.FreeWord, mf.MoreText, mf.StockText })
                Assert.IsFalse(g.gameObject.activeSelf, g.name + " gizli");
            Assert.IsTrue(mf.Pips.All(x => !x.gameObject.activeSelf), "pipler gizli");

            // fiş 95 × 55 (Ek 4 · E3 11.8, k4b): ad CP 700 ortada (taban merkez + 3,5 mm), altında "depodan" (+21,2 mm); simge ve "1" gizli
            var chip = Spawn(ChipPath);
            var cf = chip.Face as ChipCardFace;
            Assert.IsNotNull(cf, "ChipCardFace");
            face = (RectTransform)cf.transform;
            TextAt(face, cf.ChipName, 47.5f, 31f, 15f, HorizontalAlignmentOptions.Center, "fiş adı");
            TextAt(face, cf.SubText, 47.5f, 48.7f, 12.4f, HorizontalAlignmentOptions.Center, "fişin alt satırı");
            chip.Bind(new ChipData { Id = "chip:metal:0", Kind = "metal", Name = "METAL" });
            Assert.AreEqual(Corrigible.Core.Loc.T("depodan"), cf.SubText.text, "\"depodan\" BoardCardView'dan");
            Assert.IsFalse(Field<Image>(cf, "icon").gameObject.activeSelf, "fiş simgesi gizli");
            Assert.IsFalse(cf.OneText.gameObject.activeSelf, "fiş '1' gizli");
            Assert.IsNull(Field<PartDriver>(chip, "magnet"), "fişte mıknatıs yok");
        }

        // ================================================================== E10 · yazı kuralları

        [Test]
        public void CardTexts_NoAutoSize_SharedMaterial_NoRaycast_NoLocText()
        {
            var materials = new HashSet<Material>();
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
                    Assert.AreSame(t.font.material, t.fontSharedMaterial, w + "fontSharedMaterial == font.material");
                    Assert.IsFalse(t.raycastTarget, w + "raycastTarget");
                    Assert.AreEqual(TextOverflowModes.Overflow, t.overflowMode, w + "taşma kipi");
                    materials.Add(t.fontSharedMaterial);
                }
                foreach (var g in prefab.GetComponentsInChildren<Graphic>(true))
                    Assert.IsFalse(g.raycastTarget, n + g.name + ": raycastTarget");
                Assert.IsEmpty(prefab.GetComponentsInChildren<DeskLocText>(true), n + "kart yazılarında DeskLocText olmamalı");

                var face = prefab.GetComponent<BoardCardView>().Face;
                foreach (var (text, _) in face.SingleLineFields)
                    Assert.AreEqual(TextWrappingModes.NoWrap, text.textWrappingMode, n + text.name + ": tek satırlık alan sarmamalı");
            }
            Assert.LessOrEqual(materials.Count, 4, "kartlarda en çok 4 font malzemesi (eleştirmen 6): " + string.Join(", ", materials.Select(m => m.name)));
        }

        [Test]
        public void Portrait_QuadAndLibraryCrop()
        {
            var prefab = Load(PersonPath);
            var view = prefab.GetComponent<BoardCardView>();
            var r = view.PortraitRenderer;
            Assert.IsNotNull(r, "portre dörtgeni");
            // Rev6 3.23: fotoğraf kâğıdı (4; 38) 34 × 44, resim içte 31,2 × 41,2, merkez face (21; 60)
            Near(new Vector3(-0.021f, 0.004f, -0.0009f), r.transform.localPosition, 0.00005f, "portre merkezi face (21; 60), z −0,0009");
            Near(new Vector3(0.0312f, 0.0412f, 1f), r.transform.localScale, 0.00005f, "portre 31,2 × 41,2 mm");
            var portraitMm = PersonCardLayout.PortraitMm;
            Near(new Vector2(21f, 60f), portraitMm.center, Tol, "PersonCardLayout portre merkezi");
            Near(new Vector2(31.2f, 41.2f), portraitMm.size, Tol, "PersonCardLayout portre boyu");
            Assert.AreSame(prefab.transform, r.transform.parent, "portre kartın kökünde (modelin içinde değil)");
            Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode, "portre gölge vermez");
            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsTrue(mesh != null, "portre ağı");
            Assert.AreEqual(2, mesh.triangles.Length / 3, "portre 2 üçgen");
            Assert.AreEqual("PersonPortraitQuad", mesh.name, "dar portrenin ağı (yerleşik Quad değil)");
            // dar portre (31,2 × 41,2) kütüphane kırpmasının (228 × 250) orta dilimini gösterir: yüz ezilmez
            Assert.AreEqual(0.0849f, mesh.uv.Min(u => u.x), 1e-3f, "portre UV u0");
            Assert.AreEqual(0.9151f, mesh.uv.Max(u => u.x), 1e-3f, "portre UV u1");
            Assert.AreEqual(0f, mesh.uv.Min(u => u.y), 1e-5f, "portre UV v0");
            Assert.AreEqual(1f, mesh.uv.Max(u => u.y), 1e-5f, "portre UV v1");
            Near(new Vector2(0.0849f, 0.9151f), PersonCardLayout.PortraitU, 1e-3f, "PersonCardLayout.PortraitU");
            Assert.IsTrue(r.GetComponent<Collider>() == null, "portrede çarpıştırıcı yok");
            Assert.AreSame(r, ((PersonCardFace)view.Face).Overlay.Portrait, "KAYIP karartması aynı portreye");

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
            d.Strip = "Boşta";
            card.Bind(d);
            Assert.AreEqual(n + 1, CardFace.ChangedBinds, "değişen veri bir kez yazılmalı");
        }

        // ================================================================== eleştirmen 5 · ustalık harfleri

        [TestCase(false)]
        [TestCase(true)]
        public void Mastery_GlyphsDoNotOverlap(bool english)
        {
            var card = Spawn(PersonPath);
            card.Portraits = null;
            card.English = english;
            card.Bind(Person("Cem", english ? "Electronics" : "Elektronikçi", english ? "Technician" : "Teknisyen", english));
            var pf = (PersonCardFace)card.Face;
            var face = (RectTransform)pf.transform;
            var problems = new List<string>();
            float prevBottom = float.NegativeInfinity;
            string prev = null;
            // Kayıt 24: beş ustalık konusu; yüzün kalan satırları boş kalır
            int used = System.Math.Min(PersonCardFace.Rows, PlanningBoardData.Subjects.Length);
            for (int i = used; i < PersonCardFace.Rows; i++) Assert.IsEmpty(pf.Letters[i].text, "kullanılmayan ustalık satırı " + i);
            for (int i = 0; i < used; i++)
            {
                var t = pf.Letters[i];
                Assert.IsNotEmpty(t.text, "ustalık harfi " + i);
                if (!GlyphExtent(t, face, problems, out float top, out float bottom)) continue;
                if (top <= prevBottom)
                    problems.Add("'" + prev + "' (alt " + prevBottom.ToString("0.00") + ") ile '" + t.text + "' (üst " + top.ToString("0.00") + ") değiyor");
                prevBottom = bottom;
                prev = t.text;
            }
            if (prevBottom >= 90f) problems.Add("son ustalık harfi değer etiketine (y 90) değiyor: " + prevBottom.ToString("0.00"));
            Assert.IsEmpty(problems, (english ? "EN" : "TR") + "\n" + string.Join("\n", problems));
        }

        /// <summary>Tasarımdan gelen dokunmaları yalnız raporlar (eleştirmen 5: alanlar sessizce kaydırılmaz).</summary>
        [Test]
        public void Name_DesignTouches_AreReported()
        {
            var card = Spawn(PersonPath);
            card.Portraits = null;
            card.English = false;
            var pf = (PersonCardFace)card.Face;
            var face = (RectTransform)pf.transform;
            var notes = new List<string>();
            foreach (var name in new[] { "İpek", "Gülşen", "Yağmur", "Şükrü", "Suna 12" })
            {
                card.Bind(Person(name, "Elektronikçi", "Teknisyen", false));
                if (!GlyphExtent(pf.NameText, face, notes, out float top, out float bottom)) continue;
                // Rev6 3.23: ad altındaki kırmızı çizgi kalktı (S22); yalnız üst sınır raporlanır
                if (top < 2.5f) notes.Add(name + ": üst " + top.ToString("0.00") + " mm iç çerçeveyi (2,5) geçiyor");
            }
            TestContext.WriteLine(notes.Count == 0 ? "tasarım dokunması yok" : string.Join("\n", notes));
            Assert.Pass(notes.Count + " tasarım dokunması raporlandı");
        }

        // ================================================================== taşma · TR ve EN

        [Test]
        public void Overflow_TrEn()
        {
            var failures = new List<string>();
            foreach (bool english in new[] { false, true })
            {
                string lang = english ? "EN" : "TR";
                var words = Words(english);

                // kişi
                var person = Spawn(PersonPath);
                person.Portraits = null;
                person.English = english;
                person.Words = words;
                var pf = (PersonCardFace)person.Face;
                var names = new[] { "Suna 12", "Eren 14", "Levent 30", "Gülizar", "Mehmet" };
                var jobs = Professions(english);
                var strips = Strips(english);
                for (int k = 0; k < strips.Count; k++)
                {
                    var d = Person(names[k % names.Length], jobs[k % jobs.Length], strips[k], english);
                    switch (k % 5)
                    {
                        case 0: d.Injured = true; d.Hurt = true; d.StripTone = StripTone.Hurt; d.IsNew = true; break;
                        case 1: d.Bedridden = true; d.StripTone = StripTone.Bed; break;
                        case 2: d.Restricted = true; d.StripTone = StripTone.Ink; break;
                        case 3: d.Isolated = true; d.StripTone = StripTone.Ink; break;
                        default: d.Lost = true; break;
                    }
                    person.Bind(d);
                    CheckSingleLines(pf, lang + " kişi", failures);
                    var ov = pf.Overlay;
                    if (d.Restricted || d.Isolated) CheckFit(ov.RestrictedWord, 52f, lang + (d.Isolated ? " TECRİT damgası" : " KISITLI damgası"), failures);
                    if (d.Bedridden) CheckFit(ov.StampWord, 58f, lang + " YATIŞ bandı", failures);
                    if (d.IsNew) CheckFit(ov.NewWord, 32.6f, lang + " YENİ etiketi", failures);
                    if (d.Lost) CheckFit(ov.LostWord, 22f, lang + " KAYIP köşesi", failures);
                    if (pf.StripText.fontSize < pf.StripEmMm * pf.StripMinScale - 0.01f)
                        failures.Add(lang + " şerit '" + d.Strip + "' " + pf.StripText.fontSize.ToString("0.00") + " mm < en küçük oran");
                }
                foreach (var job in jobs)
                {
                    person.Bind(Person("Cem", job, strips[0], english));
                    CheckSingleLines(pf, lang + " meslek", failures);
                }

                // eşya
                var item = Spawn(ItemPath);
                item.Words = words;
                var itf = (ItemCardFace)item.Face;
                var itemNames = ItemNames(english);
                var useLines = UseLines(english);
                for (int k = 0; k < BoardLayout.KitKinds.Length; k++)
                {
                    var slot = k < 3 ? ItemSlotKind.Kit : k == 3 ? ItemSlotKind.Armor : ItemSlotKind.Aid;
                    string label = slot == ItemSlotKind.Kit ? words.Kit : slot == ItemSlotKind.Armor ? words.Armor : words.Aid;
                    foreach (var use in useLines)
                    {
                        item.Bind(new ItemCardData { Id = "esya-" + k, Kind = BoardLayout.KitKinds[k], Name = itemNames[k], SlotLabel = label, UseLine = use, Slot = slot });
                        CheckSingleLines(itf, lang + " eşya", failures);
                        itf.UseLine.ForceMeshUpdate(true, true);
                        if (itf.UseLine.textInfo.lineCount > itf.MaxUseLines)
                            failures.Add(lang + " eşya kullanım satırı " + itf.UseLine.textInfo.lineCount + " satır > " + itf.MaxUseLines + ": '" + use + "'");
                    }
                }

                // hammadde ve fiş
                var mat = Spawn(MaterialPath);
                mat.Words = words;
                var mf = (MaterialCardFace)mat.Face;
                var chip = Spawn(ChipPath);
                var cf = (ChipCardFace)chip.Face;
                var matNames = MaterialNames(english);
                for (int k = 0; k < BoardLayout.MaterialKinds.Length; k++)
                {
                    string kind = BoardLayout.MaterialKinds[k];
                    mat.Bind(new MaterialCardData
                    {
                        Kind = kind, Name = matNames[k], Stock = 64, Free = 60, Held = 60,
                        StockLine = Fmt(english, "stok {0}", "stock {0}", 64), HeldLine = Fmt(english, "ayrı {0}", "held {0}", 60),
                    });
                    CheckSingleLines(mf, lang + " hammadde", failures);
                    CheckFit(mf.FreeWord, 30f, lang + " serbest sözcüğü", failures);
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
                float width = t.preferredWidth;
                int lines = t.textInfo.lineCount;
                bool fitsRect = max <= t.rectTransform.rect.width + 0.01f;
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

        static BoardWords Words(bool english) => new BoardWords
        {
            Injured = Tr(english, "YARALI", "INJURED"), Bedridden = Tr(english, "YATIYOR", "LAID UP"),
            Restricted = Tr(english, "KISITLI", "RESTRICTED"), Isolated = Tr(english, "TECRİT", "ISOLATED"), Lost = Tr(english, "KAYIP", "LOST"),
            Free = Tr(english, "serbest", "free"), Kit = Tr(english, "KİT", "KIT"), Armor = Tr(english, "ZIRH", "ARMOUR"), Aid = Tr(english, "YARDIMCI", "AID"),
            New = Tr(english, "YENİ", "NEW"),
        };

        /// <summary>Core'un meslekleri; EN tablodan (yoksa D2'nin kısa karşılığı). D2 uygulanmadan EN uzun meslekler taşar.</summary>
        static string[] Professions(bool english) => new[]
        {
            Tr(english, "Elektronikçi", "Electronics"), Tr(english, "Elektrikçi", "Electrician"), Tr(english, "Haberleşmeci", "Radio operator"),
            Tr(english, "Tamirci", "Mechanic"), Tr(english, "Aşçı", "Cook"),
        };

        /// <summary>Şeridin bütün biçimleri (PLAN §4.3), en uzun sayılarla.</summary>
        static List<string> Strips(bool english)
        {
            var list = new List<string>
            {
                Fmt(english, "Kayıp · V.{0:000}", "Lost · S.{0:000}", 131),
                Fmt(english, "Yatıyor · {0} v.", "Laid up · {0} sh.", 12),
                Fmt(english, "Kısıtlı · {0} v.", "Restricted {0} sh.", 12),
                Tr(english, "Kısıtlı · bitti", "Restricted · over"),
                Tr(english, "Boşta", "Idle"),
                // Rev6 3.23 · S16: yaralının şeridi (kapanış canı; yarım tayında sıfır)
                Fmt(english, "kapanışta +{0} can", "+{0} HP at closing", 6),
                Tr(english, "+0 · yarım tayın", "+0 · half rations"),
                // banda sığmayan en uzun gerçek şeritler: küçülür, bandın içinde kalır
                Fmt(english, "Dinleme · PAFTA {0}", "Listening · SHEET {0}", 12),
                Tr(english, "Tecritte · karar bekliyor", "Isolated · awaiting decision"),
                Tr(english, "Sonraki vardiya görev yok", "No duty next shift"),
                Fmt(english, "Görev yok · {0} v.", "No duty · {0} sh.", 12),
                Fmt(english, "{0} · karartma", "{0} · blackout", Tr(english, "Üretim", "Production")),
                Fmt(english, "{0} · karartma", "{0} · blackout", Tr(english, "Mutfak", "Kitchen")),
                // Tesis aşama 5: GÖZETİM görevlisinin şeridi (dinleme puanı)
                Fmt(english, "Dinleme {0}/{1}", "Listening {0}/{1}", 3, 3),
                Tr(english, "Dinleme · bitti", "Listening · done"),
                // KARAKTER GELİŞTİRME (kayıt 24): gelişim yuvasının şeridi
                Fmt(english, "Gelişimde · {0}/{1}", "Developing · {0}/{1}", 3, 3),
            };
            var topics = new[]
            {
                Tr(english, "Teknisyen", "Technician"), Tr(english, "EMP", "EMP"), Tr(english, "Analiz", "Analysis"), Tr(english, "Üretim", "Production"),
                Tr(english, "Mutfak", "Kitchen"),
            };
            foreach (var t in topics) list.Add(Fmt(english, "{0} +{1}", "{0} +{1}", t, 12));
            list.Add(Tr(english, "EMP uzmanı", "EMP specialist"));
            list.Add(Tr(english, "Analist", "Analyst"));
            list.AddRange(topics);
            return list;
        }

        static string[] ItemNames(bool english) => new[]
        {
            Tr(english, "Teknisyen kiti", "Technician kit"), Tr(english, "EMP kiti", "EMP kit"), Tr(english, "Analist kiti", "Analyst kit"),
            Tr(english, "Zırh plakası", "Armour plate"), Tr(english, "EMP hücresi", "EMP cell"),
        };

        static string[] UseLines(bool english) => new[]
        {
            Fmt(english, "saha rolü: {0}", "field role: {0}", Tr(english, "EMP uzmanı", "EMP specialist")),
            Tr(english, "ilk hasarı karşılar, kırılır", "absorbs the first hit, then breaks"),
            Fmt(english, "EMP uzmanı: ilk atış +{0} hasar; baskında tükenir", "EMP specialist: first shot +{0} damage; one raid", 1),
            Fmt(english, "EMP uzmanı: ilk {0} atış +{1} hasar; baskında tükenir", "EMP specialist: first {0} shots +{1} damage; one raid", 2, 1),
        };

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

        static void PivotAt(RectTransform face, RectTransform rt, Vector2 mm, float rotZ, string what)
        {
            Near(mm, FaceMm(face, rt.position), Tol, what + " dönme merkezi (face mm)");
            Assert.AreEqual(0f, Mathf.DeltaAngle(rt.localEulerAngles.z, rotZ), 0.1f, what + " açısı");
        }

        /// <summary>Köşe sözcüğü: dönme merkezi tasarım merkezinde, −45° (tasarımda +45°), taban çizgisi merkezin 1,8 mm altında, 4,6 mm.</summary>
        static void CornerWordAt(RectTransform face, TMP_Text t, Vector2 centreMm, string what)
        {
            Assert.IsNotNull(t, what);
            PivotAt(face, t.rectTransform, centreMm, -45f, what);
            Assert.AreEqual(VerticalAlignmentOptions.Baseline, t.verticalAlignment, what + " taban hizası");
            var rt = t.rectTransform;
            Assert.AreEqual(-1.8f, (0.5f - rt.pivot.y) * rt.rect.height, Tol, what + " taban çizgisi merkezin 1,8 mm altında");
            Assert.AreEqual(4.6f, t.fontSize, Tol, what + " em");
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
