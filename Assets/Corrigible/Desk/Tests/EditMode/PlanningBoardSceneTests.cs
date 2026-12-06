using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using Corrigible.Game;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Kaydedilmiş DeskGame: kartlı pano (Revizyon 3 · Aşama 3) PlanningBoard modeline bağlı, eski uGUI pano tuvali kaldırıldı (Aşama 10, T1c), kapıdaki
    /// kabul istasyonu (Aşama 6; eski uGUI kabul penceresi kaldırıldı, D20) ve masadaki vardiya şalteri (fiş çıkışıyla) kendi
    /// denetçileriyle ayrı çalışır.
    /// </summary>
    public sealed class PlanningBoardSceneTests
    {
        const string Path = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        const string StringsPath = "Assets/Corrigible/Resources/Localization/strings.txt";
        const string CardDir = "Assets/Corrigible/Desk/Prefabs/Rev3Board/";
        Scene scene, previous;
        GameObject[] roots;
        PlanningBoardPresenter presenter;
        PlanningBoardView board;

        /// <summary>PLAN §3.6 (D3) sabit plakaları: yuva, token anahtarı (board.plates.*), font, em mm, renk.</summary>
        static readonly (string slot, string key, DeskFont font, float em, string colour)[] StaticPlates =
        {
            // Ek 4 · E3 11.4 (tasarım K4, board.k4.fieldBand/prodBand): uzman bantları zeytin, yazı açık; üretim bantları krem, yazı koyu; em 15 mm
            ("TXT_P_tek", "tek", DeskFont.CpBold, 15f, "#E0DAC6"),
            ("TXT_P_emp", "emp", DeskFont.CpBold, 15f, "#E0DAC6"),
            ("TXT_P_ana", "ana", DeskFont.CpBold, 15f, "#E0DAC6"),
            ("TXT_P_uret", "uret", DeskFont.CpBold, 15f, "#3C2E14"),
            ("TXT_P_mutf", "mutf", DeskFont.CpBold, 15f, "#3C2E14"),
            // Tesis aşama 5: GÖZETİM plakası (sahnede kapalı kaydedilir; görünüm çalışma anında açar, tek kipte hep açık). E3 11.6: mavi, em 15.
            // BOŞTA bandı E3 11.6'dan beri dinamik ("BOŞTA — {0} kişi"; DynamicPlates)
            ("TXT_P_gozet", "gozet", DeskFont.CpBold, 15f, "#6F8EC4"),
            // Ek 4 · E3 11b (board.k4.order/folder/depot/develop): formun başlığı (k4b CP 700 19 px), dosya kâğıdının başlığı, krem DEPO bantları,
            // KARAKTER GELİŞTİRME bandı (k4b CP 700 17 px)
            ("TXT_P_order", "order", DeskFont.CpBold, 16.8f, "#33302B"),
            ("TXT_P_dosya", "dosya", DeskFont.CpBold, 15f, "#2D1F05"),
            ("TXT_P_ham", "ham", DeskFont.CpBold, 14.1f, "#3D3016"),
            ("TXT_P_kit", "kit", DeskFont.CpBold, 14.1f, "#3D3016"),
            ("TXT_P_gelis", "gelis", DeskFont.CpBold, 15f, "#33302B"),
            // Ek 4 · E3 11.3 (board.k4.back/flap/title, board.colors.flapLocked): siyah emaye levha, metal kapak, kâğıt başlık
            ("TXT_Back", "back", DeskFont.CpBold, 19.4f, "#A8A59C"),
            ("TXT_FlapA", "flapA", DeskFont.CpBold, 18.6f, "#070500"),
            ("TXT_FlapB", "flapB", DeskFont.CpBold, 18.6f, "#FFB060"),
            ("TXT_Title", "title", DeskFont.CpBold, 23f, "#4E432F"),
            // E3 11.4: SAHA bandı em 12,4 (K4'te 14 px), board.k4.saha
            ("TXT_FieldBand", "field", DeskFont.CpBold, 12.4f, "#EFE6CF"),
            // Ek 4 · E3 11.11: cephane kutusunun ön yüzünde krem şablon (board.k4.hurda.stencil: büyük harf 34 mm → em 42,5 mm)
            ("TXT_P_hurda", "hurda", DeskFont.StencilExtraBold, 42.5f, "#D6D0B9"),
            ("TXT_LockTag", "lockTag[0]", DeskFont.KalamBold, 7.14f, "#1A2F5A"),
        };

        /// <summary>Dinamik yuvalar (görünüm yazar; DeskLocText yok).</summary>
        static readonly (string slot, DeskFont font, float em, string colour)[] DynamicPlates =
        {
            // Ek 4 · E3 11.3: bakalit sürüm şeridi (board.k4.slate.text); 11.6: BOŞTA bandı (board.k4.bosta.text)
            ("TXT_Header", DeskFont.CpBold, 19.4f, "#DCD2BD"),
            ("TXT_P_bosta", DeskFont.CpBold, 15f, "#3A3631"),
        };

        /// <summary>
        /// Ek 4 · E3 11.9: eski kit sayaçları (kayıt 24: beş yığın; TXT_Count_5 silindi) kapalı kaydedilir: yığının sayısı kit kartının yüzünde
        /// (ItemDepotFace). StoreView onları boş yazar; okunurluk taraması kapalı yazıyı da ölçtüğü için em 12,4 mm.
        /// </summary>
        static readonly (string slot, DeskFont font, float em, string colour)[] HiddenCounters =
        {
            ("TXT_Count_0", DeskFont.CpBold, 12.4f, "#1C150E"), ("TXT_Count_1", DeskFont.CpBold, 12.4f, "#1C150E"),
            ("TXT_Count_2", DeskFont.CpBold, 12.4f, "#1C150E"), ("TXT_Count_3", DeskFont.CpBold, 12.4f, "#1C150E"),
            ("TXT_Count_4", DeskFont.CpBold, 12.4f, "#1C150E"),
        };

        static readonly string[] HiddenSlots = { "TXT_S_tek", "TXT_S_emp", "TXT_S_ana", "TXT_S_uret", "TXT_S_mutf" };

        /// <summary>Her bileşenin dolu olması gereken alanları (tek seferlik bağlayıcı yazar; R3 yeniden içe aktarma bekçisi).</summary>
        static readonly (Type type, string[] fields)[] Required =
        {
            (typeof(BoardView3D), new[] { "model", "backSign", "flap", "hurdaLid", "lockRod", "lamp", "boardLamp", "header", "lockTagLine2",
                "hurdaLine2", "backTarget", "personPrefab", "itemPrefab", "materialPrefab", "chipPrefab", "cardRoot", "portraits", "deckView",
                "store", "order", "folder", "lostEnvelope", "hurda", "marks", "drag", "hoverTag", "boardEntry", "staticColliders",
                // Revizyon 3 · Aşama 5 (PLAN §2.3 #8)
                "recipePrefab", "book", "boardFace",
                // Tesis aşama 5: GÖZETİM cebinin plakası, bandı ve şeritleri
                "watchParts", "deckTray",
                // Rev6 A3 · K4 (S25): KARAKTER GELİŞTİRME bandı; Ek 4 · E3 11a: üst sıranın dinamik süsleri
                "developBand", "topRow" }),
            (typeof(BoardTopRowView), new[] { "bostaLabel", "sheetTitle", "sheetLine", "kitLetters", "armorLetters", "aidLetters", "ghosts", "ghostNames" }),
            (typeof(BoardDragController), new[] { "view", "modelRoot", "rig", "board", "marks", "hurda", "hoverTag" }),
            (typeof(BoardMarks), new[] { "root", "modelRoot", "glowPrefab", "focusPrefab", "dimPrefab", "smudge" }),
            (typeof(HurdaBin), new[] { "lid", "front", "slot", "focusFrame" }),
            (typeof(StoreView), new[] { "counts", "newTag" }),
            (typeof(WorkOrderView), new[] { "numberText", "recipeText", "stampText", "stampFrame", "recipeHome", "dropHintText",
                // Rev6 A3 · K4: dört girdi yuvası, çıktı kutusu, EKSİK damgası, "← defterden" notu
                "slotFrames", "slotKinds", "slotHints", "outputFrame", "outputName", "outputLine", "missingFrame", "missingStamp", "bookNote" }),
            (typeof(DevelopmentBandView), new[] { "hint", "slots" }),
            // Aşama 5 (R18a, R18d): defter (dört RecipeBookPage ayrı denetlenir: sahnede dört tane) ve YENİ etiketi
            (typeof(RecipeBookView), new[] { "root", "frame", "cover", "leaf", "pageLeft", "pageRight", "leafFront", "leafBack", "closedHit", "hitLeft", "hitRight" }),
            (typeof(NewItemTag), new[] { "background", "word", "group" }),
            (typeof(PersonFolderView), new[] { "cover", "frame", "coverTitle", "coverLine", "coverHit", "hoverTag", "pageLeft", "pageRight",
                "rowTemplate", "previousPage", "nextPage", "dossier",
                // Revizyon 3 · Aşama 6 (R17f, PLAN §2.3; W0 adı fileTag). Aşama 7: İNCELE/ERİŞİM/TAHLİYE sekmeleri, not satırı ve damga söküldü
                "fileTag" }),
            (typeof(FileTagView), new[] { "label" }),
            (typeof(LostEnvelopeView), new[] { "cover", "frame", "body", "coverText", "hit", "hoverTag", "page", "pageTitle", "rowTemplate" }),
            (typeof(PlanningBoardPresenter), new[] { "board3D", "drag", "backSign", "hurdaFront", "admission" }),
        };

        /// <summary>Rev6 A3 · K4: iki KARAKTER GELİŞTİRME yuvasının zorunlu alanları (sahnede iki tane; Required tek bileşen bekler).</summary>
        static readonly string[] DevelopmentSlotFields =
            { "title", "sub", "who", "valueFrom", "valueTo", "shiftWord", "remain", "note", "emptyHint", "emptyFrame", "boxes", "fills", "ticks" };

        [OneTimeSetUp]
        public void OpenSavedScene()
        {
            var existing = SceneManager.GetSceneByPath(Path);
            if (existing.IsValid() && existing.isLoaded)
                Assert.Ignore("Sahne doğrulaması boş sahne açıkken çalıştırılmalı; kullanıcının açık sahnesine dokunulmadı.");
            previous = SceneManager.GetActiveScene();
            scene = EditorSceneManager.OpenScene(Path, OpenSceneMode.Additive);
            roots = scene.GetRootGameObjects();
            presenter = One<PlanningBoardPresenter>();
            board = One<PlanningBoardView>();
        }

        [OneTimeTearDown]
        public void CloseSavedSceneWithoutSaving()
        {
            if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }

        [Test]
        public void SavedScene_BoardEntryPointsAndPhysicalShiftUseTheirOwnControllers()
        {
            var game = One<GameController>();
            var surface = One<LiberationDeskView>();
            var desk = One<SiginakDesk>();
            var shift = One<SiginakShift>();
            var door = One<SiginakDoor>();
            Assert.AreSame(board, Reference<PlanningBoardView>(presenter, "view"));
            Assert.AreSame(game, Reference<GameController>(presenter, "game"));
            Assert.AreSame(surface, Reference<LiberationDeskView>(presenter, "surface"));
            Assert.AreSame(One<SiginakCameraRig>(), Reference<SiginakCameraRig>(presenter, "rig"));
            foreach (var entryPoint in new Component[] { surface, desk, door })
                Assert.AreSame(presenter, Reference<PlanningBoardPresenter>(entryPoint, "planningBoard"), entryPoint.GetType().Name);
            var target = Reference<DeskTarget>(presenter, "target");
            Assert.AreSame(target, Reference<DeskTarget>(desk, "shelfTarget"));
            Assert.IsTrue(target.gameObject.activeInHierarchy);
            Assert.IsNotNull(target.GetComponent<Collider>(), "Odadaki fiziksel panoya basılabilmeli.");
            // Revizyon 3 · Aşama 4: fiş kodu SiginakShift'ten kapanışa taşındı (PLAN §2.2 #7)
            var close = One<SiginakShiftClose>();
            Assert.AreSame(close, Reference<SiginakShiftClose>(shift, "close"));
            Assert.AreSame(close, Reference<SiginakShiftClose>(desk, "shiftClose"));
            Assert.AreSame(One<ShiftReceiptMachine>(), Reference<ShiftReceiptMachine>(close, "machine"));
            Assert.IsNull(new SerializedObject(shift).FindProperty("receiptMachine"), "SiginakShift.receiptMachine kalktı");
            // Revizyon 3 · Aşama 6 (PLAN §2.2 #12–#13): kabul akışı aynı sunucuyu kullanır; dört giriş noktası aynı akışa bağlı
            var admission = One<SiginakAdmission>();
            Assert.AreSame(presenter, Reference<PlanningBoardPresenter>(admission, "planningBoard"), "SiginakAdmission.planningBoard");
            Assert.AreSame(game, Reference<GameController>(admission, "game"));
            Assert.AreSame(surface, Reference<LiberationDeskView>(admission, "surface"));
            Assert.AreSame(desk, Reference<SiginakDesk>(admission, "desk"));
            Assert.AreSame(door, Reference<SiginakDoor>(admission, "doorController"));
            foreach (var owner in new Component[] { surface, desk, door, presenter })
                Assert.AreSame(admission, Reference<SiginakAdmission>(owner, "admission"), owner.GetType().Name + ".admission");
        }

        /// <summary>
        /// Pano sol duvarda (Ek 4 · E2 1a: kök board.place.pos / yawDeg, K1 kadrajının dışında; eskiden sığınak dolabının yerindeydi); görünen
        /// pano kullanıcının mantar panosu (SM_Board), baskı alanı onun yüzünde; K4 kamerası modelin
        /// Cam_K4 çapası, FOV 41° (D1). Rev6 A3 · K4 (S73): iç alan 1430 × 820 mm; SM_Board genişlik ve yükseklikte ×1,24.
        /// </summary>
        [Test]
        public void SavedScene_SmallerBoardOccupiesOldShelterAreaAndPreservesSettingsCabinet()
        {
            var room = presenter.transform.parent;
            // Aşama 10 (T1a): eski raf sahneden kalktı; kıyas için silinmeden önceki dünya konumu sabitte
            var oldShelfPosition = new Vector3(-1.5f, 0, 1.72f);
            Assert.IsNull(room.Find("Shelf"), "T1a: eski raf silindi");
            Assert.IsNull(room.Find("Shelter controller"), "T1a: maket denetçisi silindi");
            Assert.IsEmpty(roots.SelectMany(r => r.GetComponentsInChildren<SiginakShelter>(true)), "T1a: sahnede SiginakShelter yok");
            Assert.IsTrue(One<SiginakTutorial>().enabled, "Kartlı başlangıç rehberi sahnede etkin");
            // Ek 4 · E2 adım 1a (K7): pano eski raf alanından (oldShelfPosition) sol duvara taşındı; kök token board.place.pos / yawDeg'de
            // (±1 mm, ±0,1°), K1'de bütün parça ve çarpıştırıcı köşeleri kadrajın solunda (u < −8 px)
            var theme = SiginakTheme.Active;
            Assert.IsNotNull(theme, "SiginakTheme");
            Assert.Less(Vector3.Distance(presenter.transform.position, theme.Vector("board.place.pos")), 0.001f,
                "pano kökü board.place.pos: " + presenter.transform.position.ToString("F4"));
            Assert.AreEqual(0f, Mathf.DeltaAngle(presenter.transform.eulerAngles.y, theme.NumberOf("board.place.yawDeg", float.NaN)), 0.1f, "pano yaw'ı board.place.yawDeg");
            Assert.Greater(Vector3.Distance(presenter.transform.position, oldShelfPosition), .35f, "pano eski raf alanında değil (sol duvar)");
            var k1Cam = Rev6K1Camera.Make(One<SiginakCameraRig>());
            Assert.IsNotNull(k1Cam, "K1 yuvası");
            try
            {
                var screen = BoardCorners(presenter.transform).Select(c => (c.name, p: Rev6K1Camera.ToScreen(k1Cam, c.p))).ToList();
                Assert.Greater(screen.Count, 8, "panonun parça köşeleri");
                var right = screen.Where(s => s.p.z > 0).OrderByDescending(s => s.p.x).FirstOrDefault();
                Assert.IsTrue(right.name == null || right.p.x < -8f, "K1'de pano kadraj dışında: en sağ köşe " + right.name + " u " + right.p.x.ToString("0.0") + " px");
            }
            finally { Rev6K1Camera.Release(k1Cam); }
            var cabinet = One<SettingsCabinet>();
            Assert.IsTrue(cabinet.gameObject.activeInHierarchy);
            var model = Model();
            // Model entegrasyonu 2: görünen pano kullanıcının yerleştirdiği üçüncü taraf mantar pano (SM_Board); eski gövdenin
            // mesh'i sahneden kalktı, parçaları (levha, plaka, hurda kapağı, lamba ışığı) ve çapalar Rev3 modelinde kalır.
            var body = model.transform.Find("Body");
            Assert.IsNull(body.GetComponent<MeshFilter>(), "eski pano gövdesinin mesh'i kalktı");
            Assert.IsNull(body.GetComponent<MeshRenderer>(), "eski pano gövdesinin renderer'ı kalktı");
            var board = model.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == "SM_Board_LOD0");
            Assert.IsFalse(AssetDatabase.GetAssetPath(board.sharedMesh).StartsWith("Assets/Corrigible/"), "yeni pano üçüncü taraf modeli");
            Assert.IsEmpty(board.GetComponentsInParent<Collider>(true).Where(c => c.transform.IsChildOf(model.transform)), "pano modeli çarpıştırıcı taşımaz");
            var min = Vector3.positiveInfinity; var max = Vector3.negativeInfinity;
            var b = board.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var local = model.transform.InverseTransformPoint(board.transform.TransformPoint(corner));
                min = Vector3.Min(min, local); max = Vector3.Max(max, local);
            }
            Assert.Less(max.x - min.x, 2.4f, "Önceki 2,86 m pano küçültülmeli.");
            Assert.Less(BoardLayout.InnerHeightMm / 1000f, 1.7f, "Önceki 1,83 m pano küçültülmeli.");
            // iç baskı alanı (cepler, BOŞTA, iş emri, depo) yeni panonun yüzünde; yüz baskı düzlemine (FaceZ) oturur (±1 mm)
            Assert.LessOrEqual(min.x, BoardLayout.InnerLeft, "iç alan solda pano içinde");
            Assert.GreaterOrEqual(max.x, BoardLayout.InnerLeft + BoardLayout.InnerWidthMm / 1000f, "iç alan sağda pano içinde");
            Assert.GreaterOrEqual(max.y, BoardLayout.InnerTop, "iç alan üstte pano içinde");
            Assert.LessOrEqual(min.y, BoardLayout.InnerTop - BoardLayout.InnerHeightMm / 1000f, "iç alan altta pano içinde");
            Assert.AreEqual(BoardLayout.FaceZ, min.z, 0.0015f, "pano yüzü baskı düzleminde");
            // LODGroup açık: K1 uzaklığında LOD1+ seçilebilir; her LOD'un ön yüzü de baskı düzleminde (baskı katmanı titremez)
            var lods = model.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name.StartsWith("SM_Board_LOD")).ToArray();
            Assert.GreaterOrEqual(lods.Length, 1);
            foreach (var lod in lods)
            {
                float z = float.PositiveInfinity;
                foreach (var v in lod.sharedMesh.vertices) z = Mathf.Min(z, model.transform.InverseTransformPoint(lod.transform.TransformPoint(v)).z);
                Assert.AreEqual(BoardLayout.FaceZ, z, 0.0015f, lod.name + " yüzü baskı düzleminde");
            }
            var rig = One<SiginakCameraRig>();
            Assert.IsTrue(rig.TryGetPose(SiginakPose.Shelf, out var k4));
            Assert.AreEqual(model.Anchor("Cam_K4"), k4.anchor);
            // D1: 41° (Rev6 A3 · K4: Cam_K4 1,1695 m geride → kart düzleminde 1,235 px/mm); token cameras.K4.fovV 42,5 olarak kalır (SiginakFoundationTests)
            Assert.AreEqual(41f, k4.fieldOfView, 0.01f, "D1: K4 FOV 41°");
        }

        /// <summary>
        /// Sekiz cep (GÖZETİM ve iki KARAKTER GELİŞTİRME yuvası dahil), BOŞTA, iş emri, depo ve hurda hedefleri token board.layoutMm'den; model
        /// çapaları aynı yerde (±0,5 mm).
        /// Deste tepsisinin çarpıştırıcısı destenin altında (sahne GÖZETİM kapalı kaydedilir: 1098; GÖZETİM açıkken, yani tek kipte hep, çalışma anında 980).
        /// </summary>
        [Test]
        public void SavedScene_PocketsAndTargetsFollowLayoutMm()
        {
            var model = Model();
            Vector2 Mm(Transform t) => BoardLayout.LocalToMm(model.transform.InverseTransformPoint(t.position));
            void Near(Vector2 want, Vector2 got, float tol, string what)
            {
                Assert.AreEqual(want.x, got.x, tol, what + " x");
                Assert.AreEqual(want.y, got.y, tol, what + " y");
            }
            for (int i = 0; i < BoardLayout.Slots.Length; i++)
            {
                string job = BoardLayout.Jobs[i];
                var anchor = model.Anchor("Slot_" + BoardLayout.Slots[i]);
                Assert.IsNotNull(anchor, "Slot_" + BoardLayout.Slots[i]);
                Assert.IsTrue(BoardLayout.Pocket(job).Contains(Mm(anchor)), job + " çapası cebinde");
                Near(BoardLayout.CardCentre(job), Mm(anchor), 0.5f, job);
            }
            Assert.AreEqual(0f, BoardLayout.Pocket("train").width, 0.01f, "EĞİTİM cebi kalktı (Rev6 A3 · K4)");
            var deck = model.Anchor("Bosta_Deck");
            // Sahne GÖZETİM kapalı kaydedilir: deste ve tepsi kapalı geometrinin yerinde; BoardView3D tepsiyi çalışma anında kaydırır
            Assert.IsTrue(BoardLayout.BostaZone(false).Contains(Mm(deck)));
            Near(BoardLayout.Deck(false), Mm(deck), 0.5f, "Bosta_Deck");
            var tray = presenter.transform.Find("Deste tepsisi").GetComponent<BoxCollider>();
            Assert.AreEqual(BoardLayout.Deck(false).x, BoardLayout.LocalToMm(model.transform.InverseTransformPoint(tray.transform.TransformPoint(tray.center))).x, 0.5f, "Deste tepsisi destenin altında");
            Assert.AreSame(tray, One<BoardView3D>().DeckTray, "BoardView3D.deckTray");
            Assert.IsFalse(BoardLayout.Pocket("watch").Overlaps(BoardLayout.Bosta), "GÖZETİM BOŞTA'yla çakışmaz");
            Assert.AreEqual(BoardLayout.HandLeftX, Mm(model.Anchor("Bosta_HandLeft")).x, 0.5f, "Bosta_HandLeft");
            Assert.IsTrue(BoardLayout.Order.Contains(Mm(model.Anchor("Order_Recipe"))), "Order_Recipe");
            Assert.IsTrue(BoardLayout.Inputs.Contains(Mm(model.Anchor("Order_Inputs"))), "Order_Inputs");
            Near(BoardLayout.FolderFace.center, Mm(model.Anchor("Folder")), 0.5f, "Folder");
            for (int i = 0; i < BoardLayout.MaterialKinds.Length; i++)
            {
                var a = model.Anchor("Mat_" + BoardLayout.MaterialKinds[i]);
                Near(BoardLayout.Material(i), Mm(a), 0.5f, a.name);
                Assert.IsTrue(BoardLayout.Depot.Contains(Mm(a)), a.name + " DEPO bandında");
            }
            for (int i = 0; i < BoardLayout.KitKinds.Length; i++)
            {
                var a = model.Anchor("Kit_" + i);
                Near(BoardLayout.Kit(i), Mm(a), 0.5f, a.name);
                Assert.IsTrue(BoardLayout.Depot.Contains(Mm(a)), a.name + " DEPO bandında");
            }

            var view3D = One<BoardView3D>();
            var hurda = Reference<HurdaBin>(view3D, "hurda");
            var front = (BoxCollider)hurda.Front;
            Assert.IsNotNull(front, "hurda ön yüzü");
            // Ek 4 · E3 11.11 (K4-S9): bırakma hedefi cephane kutusunun hacmi (gövde + kapak; board.k4.hurda.body ve lid), ön yüzü z −0,168
            var (hx0, hx1, hy0, hy1, hzf, hzb) = Rev6Ek4RoomMeshes.HurdaBody();
            float thick = SiginakTheme.Active.NumberOf("board.k4.hurda.lid.thickMm", float.NaN) / 1000f;
            float over = SiginakTheme.Active.NumberOf("board.k4.hurda.lid.overhangMm", float.NaN) / 1000f;
            var lo = model.transform.InverseTransformPoint(front.transform.TransformPoint(front.center - front.size / 2f));
            var hi = model.transform.InverseTransformPoint(front.transform.TransformPoint(front.center + front.size / 2f));
            Assert.AreEqual(hx0 - over, lo.x, 0.001f, "HURDA sol"); Assert.AreEqual(hx1 + over, hi.x, 0.001f, "HURDA sağ");
            Assert.AreEqual(hy0, lo.y, 0.001f, "HURDA alt"); Assert.AreEqual(hy1 + thick, hi.y, 0.001f, "HURDA üst (kapak dahil)");
            Assert.AreEqual(hzf - over, lo.z, 0.001f, "HURDA ön yüzü (kapağın ön kenarı)"); Assert.AreEqual(hzb, hi.z, 0.001f, "HURDA arka yüzü");
            Assert.Less(hzf, BoardLayout.FaceZ - 0.15f, "kutu panodan ≈ 15 cm öne çıkık");

            var statics = References<Collider>(view3D, "staticColliders");
            var face = statics.OfType<BoxCollider>().SingleOrDefault(c => c.name == "Pano yüzü");
            Assert.IsNotNull(face, "Pano yüzü sabit hedeflerde");
            var faceCentre = BoardLayout.LocalToMm(model.transform.InverseTransformPoint(face.transform.TransformPoint(face.center)));
            Near(new Vector2(BoardLayout.InnerWidthMm, BoardLayout.InnerHeightMm) * 0.5f, faceCentre, 0.5f, "Pano yüzü merkezi");
            Assert.AreEqual(BoardLayout.InnerWidthMm, face.size.x * 1000f, 0.5f);
            Assert.AreEqual(BoardLayout.InnerHeightMm, face.size.y * 1000f, 0.5f);
            Assert.IsEmpty(face.GetComponents<MonoBehaviour>().OfType<IEventSystemHandler>(), "Pano yüzü işleyicisiz (tıklama denetleyiciye kabarır)");
            var back = Reference<DeskTarget>(view3D, "backTarget").GetComponent<BoxCollider>();
            Near(BoardLayout.Back.center, BoardLayout.LocalToMm(model.transform.InverseTransformPoint(back.transform.TransformPoint(back.center))), 0.5f, "MASAYA DÖN");
            CollectionAssert.Contains(statics, back);
            // Aşama 5 (§1.12 defter kipi): pano yüzü ayrıca boardFace; defterin çarpıştırıcıları sabit hedef değil (defter yönetir)
            Assert.AreSame(face, Reference<Collider>(view3D, "boardFace"), "boardFace = Pano yüzü");
            var bookView = Reference<RecipeBookView>(view3D, "book");
            foreach (var c in bookView.GetComponentsInChildren<Collider>(true))
                CollectionAssert.DoesNotContain(statics, c, "defter çarpıştırıcısı sabit hedeflerde değil: " + c.name);
            foreach (var c in new Collider[] { hurda.Front, Reference<PersonFolderView>(view3D, "folder").Hit, Reference<LostEnvelopeView>(view3D, "lostEnvelope").Hit })
                CollectionAssert.DoesNotContain(statics, c, "kendi görünümü açıp kapar: " + c.name);
        }

        /// <summary>
        /// KOS aşama 8'den beri hurda kutusu panonun sağ alt köşesinde. Ek 4 · E3 11.11 (k4.md §4.11, K4-S9; adı tarihî): tasarımın zeytin cephane
        /// kutusu panonun önünde ve çerçeveden sağa taşar (hedef karede kutu 1460–1772 × 745–1038 px, çerçevenin dış kenarı 1746 px). Kutunun
        /// gövdesi, dirseği ve kapağı (e3_k4_hurda, e3_k4_hurda_kapak) ile bırakma hacmi K4 kadrajında hedefin kutusunda ± 6 px; ön yüz hedefin ön
        /// yüzünde ± 6 px; kadrajın içinde (alttan taşmaz); DEPO'nun altında, CAN gelişim panelinin sağında ve KAYIPLAR klasörüyle kesişmez. Eski
        /// galvaniz gövde "Pano ekleri"nden çıktı (bütün alt mesh'leri boş). Kapağın menteşesi gövdenin arka üst kenarında (HurdaLid ve
        /// PartDriver.pivotLocal), yarık çapası kapağın üstünde.
        /// </summary>
        [Test]
        public void SavedScene_HurdaBinInsideTheBoardFrame_AtK4()
        {
            var model = Model();
            var theme = SiginakTheme.Active;
            float N(string key) => theme.NumberOf(key, float.NaN);
            var boardMesh = model.GetComponentsInChildren<MeshFilter>(true).Single(f => f.sharedMesh != null && f.sharedMesh.name == "SM_Board_LOD0");
            // Çerçevenin sağ dikmesi: ön yüzde (FaceZ) x > iç alanın sağı − 5 cm olan köşelerin iki değeri iç ve dış kenardır
            var front = boardMesh.sharedMesh.vertices.Select(v => model.transform.InverseTransformPoint(boardMesh.transform.TransformPoint(v)))
                .Where(v => Mathf.Abs(v.z - BoardLayout.FaceZ) < 0.0015f && v.x > InnerRight - 0.05f).Select(v => Mathf.Round(v.x * 1000f) / 1000f).Distinct().OrderBy(x => x).ToArray();
            Assert.GreaterOrEqual(front.Length, 2, "çerçevenin iç ve dış kenarı");
            // Ek 4 · E3 11.1 (cevap Q1 C): SM_Board'ın profili ≈ 23 mm; iç alanın sağ kenarı profilin ≈ 9 mm altına girer (adim_11a.md sapma 2)
            Assert.AreEqual(InnerRight - 0.009f, front[front.Length - 2], 0.004f, "SM_Board çerçevesinin iç kenarı (iç alanın ≈ 9 mm solunda)");
            float outer = front[front.Length - 1];

            var inserts = model.GetComponentsInChildren<MeshFilter>(true).Single(f => f.sharedMesh != null && f.sharedMesh.name == Rev6Ek4RoomMeshes.K4InsertsMesh);
            for (int sm = 0; sm < inserts.sharedMesh.subMeshCount; sm++) Assert.AreEqual(0, inserts.sharedMesh.GetTriangles(sm).Length, "Pano ekleri alt mesh " + sm + " boş (eski galvaniz gövde dahil)");
            var box = model.GetComponentsInChildren<MeshFilter>(true).SingleOrDefault(f => f.sharedMesh != null && f.sharedMesh.name == Rev6Ek4RoomMeshes.K4HurdaMesh);
            Assert.IsNotNull(box, "cephane kutusu (e3_k4_hurda) modelde");
            var lid = model.Part("HurdaLid");
            Assert.AreEqual(Rev6Ek4RoomMeshes.K4HurdaLidMesh, lid.GetComponent<MeshFilter>().sharedMesh.name, "kapak e3_k4_hurda_kapak");
            var pivot = Rev6Ek4RoomMeshes.HurdaLidPivot();
            Assert.Less(Vector3.Distance(pivot, lid.PivotLocal), 1e-4f, "kapağın menteşesi gövdenin arka üst kenarında (pivotLocal)");
            Assert.Less(Vector3.Distance(pivot, lid.transform.localPosition), 1e-4f, "kapak menteşede");
            Assert.AreEqual(PartAxis.X, lid.Axis);
            Assert.AreEqual(28f, lid.RangeTo, 1e-4f, "kapak 0 → 28° (+x ön kenarı kaldırır)");
            var slot = model.Anchor("Hurda_Slot");
            var (x0, x1, y0, y1, zf, zb) = Rev6Ek4RoomMeshes.HurdaBody();
            Assert.Greater(slot.localPosition.y, y1, "yarık çapası kapağın üstünde");
            Assert.IsTrue(slot.localPosition.x > x0 && slot.localPosition.x < x1 && slot.localPosition.z > zf && slot.localPosition.z < zb, "yarık çapası kutunun üstünde");

            var rig = One<SiginakCameraRig>();
            Assert.IsTrue(rig.TryGetPose(SiginakPose.Shelf, out var k4));
            var go = new GameObject("K4 ölçü") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.enabled = false; cam.aspect = 16f / 9f; cam.fieldOfView = k4.fieldOfView;
                cam.transform.SetPositionAndRotation(k4.anchor.position, k4.anchor.rotation);
                // Kadraj pikseli (1920 × 1080, üstten)
                Vector2 Px(Vector3 local) { var v = cam.WorldToViewportPoint(model.transform.TransformPoint(local)); return new Vector2(v.x * 1920f, (1f - v.y) * 1080f); }
                Rect PxRect(IEnumerable<Vector3> pts) { var p = pts.Select(Px).ToList(); return Rect.MinMaxRect(p.Min(q => q.x), p.Min(q => q.y), p.Max(q => q.x), p.Max(q => q.y)); }
                var points = new List<Vector3>();
                foreach (var mf in new[] { box, lid.GetComponent<MeshFilter>() })
                {
                    var m = model.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    var mesh = mf.sharedMesh;
                    // Kalemlik ve tornavidalar (alt mesh k4HurdaKalemlik, k4HurdaCelik) kutunun solunda: hedefin kutusu onları saymaz
                    var mats = mf.GetComponent<MeshRenderer>().sharedMaterials;
                    for (int sm = 0; sm < mesh.subMeshCount; sm++)
                    {
                        if (mats[sm] != null && (mats[sm].name.StartsWith("e3_k4_hurda_kalemlik", StringComparison.Ordinal) || mats[sm].name == "e3_k4_hurda_celik")) continue;
                        points.AddRange(mesh.GetTriangles(sm).Distinct().Select(i => m.MultiplyPoint3x4(mesh.vertices[i])));
                    }
                }
                var got = PxRect(points);
                var want = Rect.MinMaxRect(N("board.k4.hurda.boxPx[0]"), N("board.k4.hurda.boxPx[1]"), N("board.k4.hurda.boxPx[2]"), N("board.k4.hurda.boxPx[3]"));
                foreach (var (w, g, what) in new[] { (want.xMin, got.xMin, "sol"), (want.yMin, got.yMin, "üst"), (want.xMax, got.xMax, "sağ"), (want.yMax, got.yMax, "alt") })
                    Assert.AreEqual(w, g, 6f, "K4'te kutunun " + what + " kenarı hedefin kutusunda ± 6 px: " + got);
                var face = PxRect(new[] { new Vector3(x0, y0, zf), new Vector3(x1, y1, zf) });
                var wantFace = Rect.MinMaxRect(N("board.k4.hurda.frontPx[0]"), N("board.k4.hurda.frontPx[1]"), N("board.k4.hurda.frontPx[2]"), N("board.k4.hurda.frontPx[3]"));
                foreach (var (w, g, what) in new[] { (wantFace.xMin, face.xMin, "sol"), (wantFace.yMin, face.yMin, "üst"), (wantFace.xMax, face.xMax, "sağ"), (wantFace.yMax, face.yMax, "alt") })
                    Assert.AreEqual(w, g, 6f, "ön yüzün " + what + " kenarı hedefin ön yüzünde ± 6 px: " + face);
                // Çerçeveden sağa taşar (tasarım), kadrajın içinde kalır
                Assert.Greater(got.xMax, Px(new Vector3(outer, 1.05f, BoardLayout.FaceZ)).x, "kutu çerçevenin dış kenarından sağa taşar (tasarım)");
                Assert.Less(got.xMax, 1920f, "kadrajın sağında kalır");
                Assert.Less(got.yMax, 1080f, "K4 kadrajının altından taşmaz");
                // Bırakma hacmi kutunun ön yüzünü kaplar
                var hurda = Reference<HurdaBin>(One<BoardView3D>(), "hurda");
                var col = (BoxCollider)hurda.Front;
                var colPts = new List<Vector3>();
                for (int i = 0; i < 8; i++)
                {
                    var c = col.center + Vector3.Scale(col.size * 0.5f, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    colPts.Add(model.transform.InverseTransformPoint(col.transform.TransformPoint(c)));
                }
                var colPx = PxRect(colPts);
                Assert.IsTrue(colPx.xMin <= face.xMin + 1 && colPx.xMax >= face.xMax - 1 && colPx.yMin <= face.yMin + 1 && colPx.yMax >= face.yMax - 1, "bırakma hacmi ön yüzü kaplar: " + colPx);
                // DEPO'nun altında, CAN gelişim panelinin sağında, KAYIPLAR klasörüyle kesişmez (pano mm'si)
                var box2 = BoardLayout.Hurda;
                Assert.GreaterOrEqual(box2.yMin, BoardLayout.Depot.yMax, "kutu DEPO bandının altında");
                Assert.GreaterOrEqual(box2.xMin, BoardLayout.Pocket(PlanningBoardData.DevelopHp).xMax, "kutu CAN gelişim panelinin sağında");
                var lost = Reference<LostEnvelopeView>(One<BoardView3D>(), "lostEnvelope");
                var lostRect = MeshRectMm(model.transform, lost.Face.transform);
                Assert.IsFalse(lostRect.Overlaps(box2), "kutu KAYIPLAR klasörüyle kesişmez: " + lostRect);
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>BoardView3D, sürükleme denetleyicisi ve sunucu, PlanningBoard modelinin parçalarına ve yuvalarına bağlı.</summary>
        [Test]
        public void SavedScene_BoardView3DRefsPointIntoThePlanningBoardModel()
        {
            var model = Model();
            var view3D = One<BoardView3D>();
            Assert.AreSame(presenter.gameObject, view3D.gameObject, "BoardView3D Planning board kökünde (model örneğinin içinde değil)");
            Assert.AreSame(model, Reference<Rev3Model>(view3D, "model"));
            foreach (var (field, part) in new[] { ("backSign", "BackSign"), ("flap", "Flap"), ("hurdaLid", "HurdaLid"), ("lockRod", "LockRod"), ("lamp", "Lamp") })
                Assert.AreSame(model.Part(part), Reference<PartDriver>(view3D, field), field);
            Assert.AreSame(model.LightPoint("BoardLamp"), Reference<Light>(view3D, "boardLamp"));
            Assert.AreSame(model.Slot("TXT_Header").Text, Reference<TMP_Text>(view3D, "header"));
            var rod = model.Part("LockRod");
            Assert.IsFalse(rod.gameObject.activeSelf, "kilit çubuğu dinlenmede gizli (BoardView3D kilitte gösterir)");
            Assert.IsTrue(Reference<TMP_Text>(view3D, "lockTagLine2").transform.IsChildOf(rod.transform), "kilit 2. satırı çubukla kayar");
            var hurda = Reference<HurdaBin>(view3D, "hurda");
            Assert.IsNull(hurda.GetComponent<BoardView3D>(), "HurdaBin kendi nesnesinde (punto taraması istisnası)");
            Assert.IsTrue(Reference<TMP_Text>(view3D, "hurdaLine2").transform.IsChildOf(hurda.transform));
            Assert.AreSame(model.Part("HurdaLid"), Reference<PartDriver>(hurda, "lid"));
            Assert.AreSame(model.Anchor("Hurda_Slot"), Reference<Transform>(hurda, "slot"));
            var back = Reference<DeskTarget>(view3D, "backTarget");
            Assert.IsNotNull(back.GetComponent<Collider>());
            Assert.IsNull(new SerializedObject(back).FindProperty("lift").objectReferenceValue, "tabelayı BoardView3D kaydırır");
            Assert.IsFalse(PrefabUtility.IsPartOfPrefabInstance(back), "MASAYA DÖN hedefi sahneye ait");

            var cardRoot = Reference<Transform>(view3D, "cardRoot");
            Assert.AreEqual("Kartlar", cardRoot.name);
            Assert.AreSame(presenter.transform, cardRoot.parent);
            Assert.Less(Vector3.Distance(model.transform.position, cardRoot.position), 1e-5f, "kart kökü = model çerçevesi");
            Assert.Less(Quaternion.Angle(model.transform.rotation, cardRoot.rotation), 0.01f);
            Assert.AreEqual(Vector3.one, cardRoot.localScale);
            Assert.AreEqual(0, cardRoot.childCount, "havuz kartları çalışma anında kurulur, sahneye kaydedilmez");

            var entry = Reference<DeskTarget>(presenter, "target");
            Assert.AreSame(entry.GetComponent<Collider>(), Reference<Collider>(view3D, "boardEntry"));
            Assert.AreSame(entry.Tag, Reference<HoverTag>(view3D, "hoverTag"));
            Assert.IsEmpty(new SerializedObject(entry).FindProperty("line").stringValue, "eski yönerge satırı yok (sunucu LineOverride yazar)");

            var drag = One<BoardDragController>();
            Assert.AreSame(presenter.gameObject, drag.gameObject);
            Assert.AreSame(drag, Reference<BoardDragController>(view3D, "drag"));
            var rig = One<SiginakCameraRig>();
            Assert.AreSame(rig.View, Reference<Camera>(drag, "view"));
            Assert.AreSame(model.transform, Reference<Transform>(drag, "modelRoot"));
            Assert.AreSame(rig, Reference<SiginakCameraRig>(drag, "rig"));
            Assert.AreSame(view3D, Reference<BoardView3D>(drag, "board"));
            Assert.AreSame(Reference<BoardMarks>(view3D, "marks"), Reference<BoardMarks>(drag, "marks"));
            Assert.AreSame(hurda, Reference<HurdaBin>(drag, "hurda"));
            Assert.AreSame(entry.Tag, Reference<HoverTag>(drag, "hoverTag"));
            Assert.AreSame(view3D, Reference<BoardView3D>(presenter, "board3D"));
            Assert.AreSame(drag, Reference<BoardDragController>(presenter, "drag"));
            Assert.AreSame(back, Reference<DeskTarget>(presenter, "backSign"), "MASAYA DÖN: sunucu ve görünüm aynı hedefi dinler");
            var hurdaTarget = Reference<DeskTarget>(presenter, "hurdaFront");
            Assert.AreSame(hurda.Front.gameObject, hurdaTarget.gameObject, "hurda DeskTarget'ı ön yüz çarpıştırıcısında");
            Assert.AreEqual("HURDA", hurdaTarget.Title);
            Assert.IsNull(new SerializedObject(hurdaTarget).FindProperty("lift").objectReferenceValue, "kapağı HurdaBin sürer");
            Assert.AreSame(presenter.gameObject, Reference<BostaDeckView>(view3D, "deckView").gameObject);

            var counts = References<TMP_Text>(Reference<StoreView>(view3D, "store"), "counts");
            Assert.AreEqual(BoardLayout.KitKinds.Length, counts.Length, "kayıt 24: beş kit yığını");
            for (int i = 0; i < counts.Length; i++) Assert.AreSame(model.Slot("TXT_Count_" + i).Text, counts[i], "TXT_Count_" + i);
            Assert.IsNull(model.Slot("TXT_Count_5"), "6. kit sayacı silindi");

            // Eleştiri #7: üzerine gelme etiketinin ≈ 2 px çerçevesi kâğıdın çocuğu, kapalı başlar
            var frame = Reference<Image>(entry.Tag, "frame");
            Assert.IsTrue(frame.transform.IsChildOf(Reference<RectTransform>(entry.Tag, "paper")));
            Assert.IsFalse(frame.enabled);
            Assert.IsFalse(frame.raycastTarget);
        }

        /// <summary>Beş kart prefab'ı (CONTRACTS › Shared assets; Aşama 5 tarif kartı) türleriyle bağlı.</summary>
        [Test]
        public void SavedScene_CardPrefabsAreReferenced()
        {
            var view3D = One<BoardView3D>();
            foreach (var (field, file, kind) in new[]
                     {
                         ("personPrefab", "PersonCard", BoardCardKind.Person), ("itemPrefab", "ItemCard", BoardCardKind.Item),
                         ("materialPrefab", "MaterialCard", BoardCardKind.Material), ("chipPrefab", "ChipCard", BoardCardKind.Chip),
                         ("recipePrefab", "RecipeCard", BoardCardKind.Recipe),
                     })
            {
                var card = Reference<BoardCardView>(view3D, field);
                Assert.IsTrue(EditorUtility.IsPersistent(card), field + " prefab varlığı olmalı");
                Assert.AreEqual(CardDir + file + ".prefab", AssetDatabase.GetAssetPath(card), field);
                Assert.AreEqual(kind, card.Kind, field);
                Assert.IsNotNull(card.GetComponent<BoxCollider>(), field);
            }
            Assert.IsTrue(EditorUtility.IsPersistent(Reference<PortraitLibrary>(view3D, "portraits")));
        }

        /// <summary>Alt görünümler kendi nesnelerinde ve PLAN §1.2 / NOTES_W4 yerlerinde (işaret tuvali, konular, dosya, KAYIPLAR, iş emri).</summary>
        [Test]
        public void SavedScene_BoardSubViewsAreWired()
        {
            var model = Model();
            var view3D = One<BoardView3D>();
            Vector3 Local(Transform t) => model.transform.InverseTransformPoint(t.position);

            var marks = Reference<BoardMarks>(view3D, "marks");
            var canvas = marks.GetComponent<Canvas>();
            Assert.IsNotNull(canvas, "Pano işaretleri tuval");
            Assert.AreEqual("Pano işaretleri", marks.name);
            Assert.AreEqual(RenderMode.WorldSpace, canvas.renderMode);
            Assert.IsEmpty(marks.GetComponentsInChildren<GraphicRaycaster>(true), "işaretler ışın yakalamaz");
            Assert.AreEqual(0.001f, marks.transform.lossyScale.x, 1e-6f, "1 birim = 1 mm");
            Assert.AreEqual(BoardLayout.FaceZ - 0.0026f, Local(marks.transform).z, 1e-5f, "yüzün 2,6 mm önünde");
            Assert.AreSame(model.transform, Reference<Transform>(marks, "modelRoot"));

            // 2026-11-24: EĞİTİM bölümü kaldırıldı (konu listesi sahnede yok)
            var texts = presenter.transform.Find("Pano yazıları");
            Assert.IsNotNull(texts, "Planning board/Pano yazıları");
            Assert.IsNull(texts.Find("Eğitim konuları"), "konu listesi kaldırıldı");

            var order = Reference<WorkOrderView>(view3D, "order");
            Assert.IsNull(order.GetComponent<BoardView3D>(), "WorkOrderView kendi nesnesinde (punto taraması istisnası)");
            Assert.IsTrue(Reference<TMP_Text>(order, "numberText").transform.IsChildOf(order.transform));
            Assert.IsTrue(Reference<TMP_Text>(order, "recipeText").transform.IsChildOf(order.transform));
            var form = order.GetComponentsInChildren<DeskLocText>(true).Select(l => l.Source).ToList();
            CollectionAssert.IsSupersetOf(form, new[] { "İŞ EMRİ · ÜRETİM", "TARİF", "KAPANIŞTA: 1 ürün → DEPO" });
            Assert.IsFalse(form.Any(s => s.Contains("bırak")), "yönerge yok (B C17)");
            // Aşama 5 (R18c; PLAN §2.3 #7): DURDU damgası formun çocuğu, boş, koddan yazılır; TARİF kutusunun çapası Order_Recipe
            var stamp = Reference<TMP_Text>(order, "stampText");
            Assert.IsTrue(stamp.transform.IsChildOf(order.transform), "damga formun çocuğu");
            Assert.IsEmpty(stamp.text, "damga boş kaydedilir");
            Assert.IsNull(stamp.GetComponent<DeskLocText>(), "damga dinamik (DeskLocText yok)");
            Assert.IsFalse(Reference<GameObject>(order, "stampFrame").activeSelf, "damga çerçevesi pasif");
            Assert.AreSame(model.Anchor("Order_Recipe"), Reference<Transform>(order, "recipeHome"), "recipeHome = Order_Recipe");

            var folder = Reference<PersonFolderView>(view3D, "folder");
            var fm = folder.GetComponent<Rev3Model>();
            Assert.IsNotNull(fm, "PersonFolderView PersonFolder örneğinin kökünde");
            Assert.AreEqual("PersonFolder", fm.ModelName);
            Assert.AreSame(presenter.transform, folder.transform.parent);
            var want = model.transform.InverseTransformPoint(model.Anchor("Folder").position) - new Vector3(0.065f, 0.09f, 0f);
            Assert.Less(Vector3.Distance(want, Local(folder.transform)), 1e-4f, "dosya kökü = Folder − (0,065, 0,09, 0)");
            Assert.AreSame(fm.Part("Cover"), Reference<PartDriver>(folder, "cover"));
            Assert.AreSame(fm.Slot("TXT_Face").Text, Reference<TMP_Text>(folder, "coverTitle"));
            Assert.AreEqual("KİŞİ DOSYASI", fm.Slot("TXT_Face").Text.GetComponent<DeskLocText>().Source);
            Assert.IsTrue(Reference<TMP_Text>(folder, "coverLine").transform.IsChildOf(fm.Part("Cover").transform), "kapak 2. satırı kapakla döner");
            foreach (var (field, slot) in new[] { ("pageLeft", "TXT_PageL"), ("pageRight", "TXT_PageR") })
            {
                var page = Reference<RectTransform>(folder, field);
                Assert.AreSame(fm.Slot(slot).transform, page.parent, field);
                Assert.AreEqual(Vector3.one * 0.001f, page.localScale, field);
                Assert.AreEqual(new Vector2(120f, 168f), page.sizeDelta, field);
                Assert.IsNotNull(page.GetComponent<Canvas>(), field);
            }
            Assert.IsFalse(Reference<TMP_Text>(folder, "rowTemplate").gameObject.activeSelf, "satır şablonu pasif");
            // Aşama 7: eski sekmeler ve TAHLİYE damgası sökülü; yaprak gezinmesi sağ sayfanın altında (sekmelerin yeri)
            foreach (string gone in new[] { "Sekme hedefi · İNCELE", "Sekme hedefi · ERİŞİM", "Sekme hedefi · TAHLİYE", "Sekme · İNCELE", "Sekme · ERİŞİM",
                         "Sekme · TAHLİYE", "TAHLİYE damgası", "Not" })
                Assert.IsFalse(folder.GetComponentsInChildren<Transform>(true).Any(x => x.name == gone), "emekli parça sahnede: " + gone);
            Assert.IsNull(typeof(PersonFolderView).GetField("reviewTab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance));
            foreach (string nav in new[] { "previousPage", "nextPage" })
                Assert.LessOrEqual(((RectTransform)Reference<Collider>(folder, nav).transform).anchoredPosition.y, -148f + 1e-3f, nav + " sağ sayfanın altında");
            Assert.IsEmpty(folder.GetComponentsInChildren<GraphicRaycaster>(true));
            Assert.IsEmpty(folder.GetComponentsInChildren<DeskTarget>(true), "dosya tıklamayı kendisi alır");
            // Ek 4 · E3 11.7: kapalı dosya modeli (Body) dinlenmede gizli; panoda yerine açık kâğıt durur (11b düzeltmesi: bağlar kilitli)
            var closedModel = Reference<GameObject>(folder, "closedModel");
            Assert.AreSame(folder.transform, closedModel.transform.parent, "closedModel dosya kökünün çocuğu");
            Assert.AreEqual("Body", closedModel.name);
            Assert.IsTrue(fm.Part("Cover").transform.IsChildOf(closedModel.transform), "kapak gizlenen modelin içinde");
            var restCopy = Object.Instantiate(folder.gameObject, folder.transform.parent).GetComponent<PersonFolderView>();
            try
            {
                Assert.IsTrue(restCopy.ModelVisible, "kayıtlı sahnede model etkin (Awake'ten önce)");
                typeof(PersonFolderView).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .Invoke(restCopy, null);
                Assert.IsFalse(restCopy.ModelVisible, "dinlenmede (kapalı, yerinde) model gizli");
            }
            finally { Object.DestroyImmediate(restCopy.gameObject); }
            var paper = Reference<PersonFilePaperView>(view3D, "folderPaper");
            Assert.IsTrue(paper.transform.IsChildOf(presenter.transform), "dosya kâğıdı Planning board altında");
            var paperRows = References<TMP_Text>(paper, "rows");
            Assert.GreaterOrEqual(paperRows.Length, 14, "satır havuzu ≥ 14");
            foreach (var row in paperRows)
                Assert.IsTrue(row != null && row.transform.IsChildOf(paper.transform), "satır kâğıdın çocuğu");
            var paperRules = References<Renderer>(paper, "rules");
            Assert.IsNotEmpty(paperRules, "bölüm çizgileri");
            foreach (var rule in paperRules)
                Assert.IsTrue(rule != null && rule.transform.IsChildOf(paper.transform), "çizgi kâğıdın çocuğu");
            foreach (var field in new[] { "nameText", "jobText", "hintText" })
                Assert.IsTrue(Reference<TMP_Text>(paper, field).transform.IsChildOf(paper.transform), field);
            var portrait = Reference<MeshRenderer>(paper, "portrait");
            Assert.IsTrue(portrait.transform.IsChildOf(paper.transform), "portre kâğıdın çocuğu");
            Assert.AreSame(Reference<PortraitLibrary>(view3D, "portraits"), Reference<PortraitLibrary>(paper, "portraits"), "portre kitaplığı panonunki");
            var clip = Reference<Renderer>(paper, "portraitClip");
            Assert.IsTrue(clip.transform.IsChildOf(paper.transform), "ataş kâğıdın çocuğu");
            Assert.AreEqual(Rev6Ek4RoomMeshes.K4FolderClipMesh, clip.GetComponent<MeshFilter>().sharedMesh.name, "ataş kendi mesh'inde (e3_k4_dosya_atas)");
            Assert.AreEqual(portrait.gameObject.activeSelf, clip.gameObject.activeSelf, "ataş portreyle aynı durumda kaydedilir");

            var lost = Reference<LostEnvelopeView>(view3D, "lostEnvelope");
            var body = Reference<GameObject>(lost, "body");
            Assert.AreNotSame(lost.gameObject, body);
            Assert.AreSame(lost.transform, body.transform.parent);
            var lm = body.GetComponent<Rev3Model>();
            Assert.AreEqual("PersonFolder", lm.ModelName);
            // Ek 4 · E3 11.11 (k4.md §4.10): dinlenmedeki görünüş manila klasör (face); model klasörün ortasından okuma pozuna çıkar (root = model)
            Assert.AreSame(body.transform, Reference<Transform>(lost, "root"), "okuma pozuna giden kök modelin kendisi (klasör yerinde kalır)");
            var faceGo = Reference<GameObject>(lost, "face");
            Assert.IsTrue(faceGo.transform.IsChildOf(lost.transform) && faceGo.activeSelf, "klasör yüzü KAYIPLAR altında, etkin kaydedilir (kayıp yokken görünüm gizler)");
            Assert.AreEqual(Rev6Ek4RoomMeshes.K4LostMesh, faceGo.GetComponent<MeshFilter>().sharedMesh.name, "klasör e3_k4_kayip");
            var lostRect = MeshRectMm(model.transform, faceGo.transform);
            var lostWant = new Rect(SiginakTheme.Active.NumberOf("board.k4.lost.rectMm[0]", float.NaN), SiginakTheme.Active.NumberOf("board.k4.lost.rectMm[1]", float.NaN),
                SiginakTheme.Active.NumberOf("board.k4.lost.rectMm[2]", float.NaN), SiginakTheme.Active.NumberOf("board.k4.lost.rectMm[3]", float.NaN));
            Assert.AreEqual(BoardLayout.LostCentre.x, lostRect.center.x, 1f, "KAYIPLAR merkezi x (board.layoutMm.lostCentre)");
            Assert.AreEqual(BoardLayout.LostCentre.y, lostRect.center.y, 1f, "KAYIPLAR merkezi y");
            Assert.AreEqual(lostWant.width, lostRect.width, 2f, "klasörün eni (sekmeler dahil; k4.md §4.10 [858, 627, 189, 225])");
            Assert.AreEqual(lostWant.height, lostRect.height, 1f, "klasörün boyu");
            var inner = new Rect(0, 0, BoardLayout.InnerWidthMm, BoardLayout.InnerHeightMm);
            Assert.IsTrue(inner.Contains(lostRect.min) && inner.Contains(lostRect.max), "KAYIPLAR iç alanda: " + lostRect);
            foreach (var other in new[] { BoardLayout.Depot, BoardLayout.Hurda, BoardLayout.Pocket(PlanningBoardData.DevelopHp), BoardLayout.Folder })
                Assert.IsFalse(lostRect.Overlaps(other), "KAYIPLAR " + other + " ile kesişmez");
            var modelRect = MeshRectMm(model.transform, body.transform);
            Assert.Less(Vector2.Distance(modelRect.center, lostRect.center), 1f, "model klasörün ortasında (oradan okuma pozuna çıkar)");
            Assert.Less(Local(body.transform).z, BoardLayout.FaceZ, "model pano yüzünün önünde");
            Assert.IsFalse(lm.Slot("TXT_Face").gameObject.activeSelf, "KAYIPLAR örneğinin kapak yazısı gizli");
            Assert.AreSame(lm.Part("Cover"), Reference<PartDriver>(lost, "cover"));
            var so = new SerializedObject(lost);
            var stripText = Reference<TMP_Text>(lost, "coverText");
            Assert.IsTrue(stripText.transform.IsChildOf(lm.Part("Cover").transform), "modelin kapak şeridi yazısı (okuma pozunda kapakta)");
            Assert.IsFalse(stripText.gameObject.activeSelf, "eski dikey şerit kapalı (yüz bağlıyken görünüm açmaz; etiket ve sayfa başlığı taşır)");
            Assert.IsTrue(Reference<TMP_Text>(lost, "countText").transform.IsChildOf(faceGo.transform), "sayı satırı klasörde");
            var tabs = so.FindProperty("tabs");
            Assert.GreaterOrEqual(tabs.arraySize, 4, "en çok dört sekme");
            Assert.AreEqual(tabs.arraySize, so.FindProperty("tabNames").arraySize);
            Assert.AreEqual(tabs.arraySize, so.FindProperty("tabJobs").arraySize);
            for (int i = 0; i < tabs.arraySize; i++)
            {
                var tab = (Transform)tabs.GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.IsTrue(tab != null && tab.IsChildOf(faceGo.transform), "sekme " + i + " klasörde");
                Assert.IsFalse(tab.gameObject.activeSelf, "sekme " + i + " kapalı kaydedilir (görünüm kayıp sayısınca açar)");
                Assert.IsTrue(((TMP_Text)so.FindProperty("tabNames").GetArrayElementAtIndex(i).objectReferenceValue).transform.IsChildOf(tab), "sekme " + i + " adı");
                Assert.IsTrue(((TMP_Text)so.FindProperty("tabJobs").GetArrayElementAtIndex(i).objectReferenceValue).transform.IsChildOf(tab), "sekme " + i + " mesleği");
            }
            Assert.IsTrue(Reference<Collider>(lost, "hit").transform.IsChildOf(lost.transform));
            Assert.AreSame(lm.Slot("TXT_PageR").transform, Reference<RectTransform>(lost, "page").parent);
            Assert.IsTrue(lostRect.Contains(BoardLayout.LocalToMm(model.transform.InverseTransformPoint(lost.SlotWorld))), "ölen kartın gittiği nokta klasörün cebinde");
            var hit = (BoxCollider)Reference<Collider>(lost, "hit");
            var hitMm = BoardLayout.LocalToMm(model.transform.InverseTransformPoint(hit.transform.TransformPoint(hit.center)));
            Assert.IsTrue(lostRect.Contains(hitMm), "tıklama kutusu klasörün üstünde");
            Assert.AreEqual(lostRect.width, hit.size.x * 1000f, 2f, "tıklama kutusu görünen klasörü kaplar (genişlik)");
            Assert.AreEqual(lostRect.height, hit.size.y * 1000f, 1.5f, "tıklama kutusu görünen klasörü kaplar (boy)");
        }

        /// <summary>
        /// Eleştiri #11: her plaka yuvasının DeskLocText kaynağı token board.plates.tr.&lt;k&gt; ile, strings.txt İngilizcesi
        /// board.plates.en.&lt;k&gt; ile aynı; font, punto (3B TMP: em mm / 100), renk PLAN §3.6 (D3). Belgeli sapmalar: hurda plakası
        /// yalnız 1. satır (2. satır denge değerinden, eleştiri #9), kilit etiketi yalnız 1. satır (2. satır neden, B C22).
        /// </summary>
        [Test]
        public void SavedScene_BoardPlates_TokenStringsAndSlotsAgree()
        {
            var model = Model();
            var theme = SiginakTheme.Active;
            var desk = DeskTheme.Active;
            Assert.IsNotNull(theme);
            Assert.IsNotNull(desk);
            var tables = Loc.ParseTable(File.ReadAllText(StringsPath));
            tables.TryGetValue("en", out var en);
            en ??= new Dictionary<string, string>();
            var problems = new List<string>();
            string First(string s) { int cut = s?.IndexOf(" · ", StringComparison.Ordinal) ?? -1; return cut > 0 ? s.Substring(0, cut) : s; }

            foreach (var (slot, key, font, em, colour) in StaticPlates)
            {
                var t = model.Slot(slot)?.Text;
                if (t == null) { problems.Add(slot + ": yuva yok"); continue; }
                string tr = theme.Text("board.plates.tr." + key), enToken = theme.Text("board.plates.en." + key);
                if (key == "hurda") { tr = First(tr); enToken = First(enToken); }
                // GÖZETİM plakası kapalı kaydedilir (görünüm çalışma anında açar); EĞİTİM'inki silindi (Rev6 A3 · K4); ötekiler etkin
                bool off = key == "gozet";
                if (t.gameObject.activeSelf == off) problems.Add(slot + (off ? ": sahnede açık" : ": etkin değil"));
                var loc = t.GetComponent<DeskLocText>();
                if (loc == null) problems.Add(slot + ": DeskLocText yok");
                else if (loc.Source != tr) problems.Add($"{slot}: kaynak '{loc.Source}' ≠ token '{tr}'");
                if (tr != null && (!en.TryGetValue(tr, out var e) || e != enToken))
                    problems.Add($"{slot}: strings.txt EN '{(en.TryGetValue(tr, out var x) ? x : "(yok)")}' ≠ token '{enToken}'");
                CheckStyle(t, slot, desk.Font(font), em, colour, problems);
            }
            foreach (var (slot, font, em, colour) in DynamicPlates)
            {
                var t = model.Slot(slot)?.Text;
                if (t == null) { problems.Add(slot + ": yuva yok"); continue; }
                if (!t.gameObject.activeSelf) problems.Add(slot + ": etkin değil");
                if (t.GetComponent<DeskLocText>() != null) problems.Add(slot + ": dinamik yuvada DeskLocText var");
                CheckStyle(t, slot, desk.Font(font), em, colour, problems);
            }
            foreach (var (slot, font, em, colour) in HiddenCounters)
            {
                var t = model.Slot(slot)?.Text;
                if (t == null) { problems.Add(slot + ": yuva yok"); continue; }
                if (t.gameObject.activeSelf) problems.Add(slot + ": sahnede açık (E3 11.9: sayı kit kartının yüzünde)");
                if (t.GetComponent<DeskLocText>() != null) problems.Add(slot + ": dinamik yuvada DeskLocText var");
                CheckStyle(t, slot, desk.Font(font), em, colour, problems);
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        /// <summary>
        /// Tesis aşama 5 (§7.2): GÖZETİM cebinin plakası ve bandı <c>BoardView3D.watchParts</c>'a bağlı ve sahnede kapalı (görünüm çalışma anında
        /// açar). Ek 4 · E3 11.6 (tasarım K4): "Gözetim bandı" mavi kenarlı beyaz bant, kraft panel ve PAFTA çipi (mesh e3_k4_gozetim, cebin tamamı);
        /// PAFTA çipinin iki yazısı bandın çocuğu (1. satır dinamik, BoardTopRowView; 2. satır "kapanışta"). GÖZETİM'in şerit satırları kalktı (çip
        /// sütunu yok; yerinde PAFTA çipi).
        /// </summary>
        [Test]
        public void SavedScene_WatchPocketParts_AreBoundAndHiddenByDefault()
        {
            var model = Model();
            var view = One<BoardView3D>();
            var parts = References<GameObject>(view, "watchParts");
            CollectionAssert.AreEquivalent(new[] { "TXT_P_gozet", "Gözetim bandı" }, parts.Select(p => p.name).ToArray());
            CollectionAssert.AreEqual(parts, view.WatchParts);
            foreach (var part in parts) Assert.IsFalse(part.activeSelf, part.name + ": sahnede kapalı");
            Assert.AreSame(model.Slot("TXT_P_gozet").gameObject, parts.Single(p => p.name == "TXT_P_gozet"));
            Assert.AreEqual("WATCH", model.Slot("TXT_P_gozet").SampleEn);
            Assert.IsNull(presenter.transform.Find("Pano yazıları/Şerit · gozet · 1"), "GÖZETİM şerit satırı yok");

            var pocket = BoardLayout.Pocket("watch");
            Vector2 Mm(Vector3 world) => BoardLayout.LocalToMm(model.transform.InverseTransformPoint(world));
            Assert.IsTrue(pocket.Contains(Mm(model.Slot("TXT_P_gozet").transform.position)), "plaka GÖZETİM cebinde");

            var band = parts.Single(p => p.name == "Gözetim bandı");
            Assert.IsTrue(band.transform.IsChildOf(model.transform), "bant modelin Body'sinde");
            var renderer = band.GetComponent<MeshRenderer>();
            CollectionAssert.AreEqual(new[] { "e3_k4_kraft_acik", "e3_k4_beyaz_kagit", "e3_k4_mavi", "e3_k4_vida" }, renderer.sharedMaterials.Select(m => m.name).ToArray());
            var mesh = band.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(Rev6Ek4RoomMeshes.K4WatchMesh, mesh.name);
            var bounds = mesh.bounds;
            var min = Mm(band.transform.TransformPoint(new Vector3(bounds.min.x, bounds.max.y, bounds.center.z)));
            var max = Mm(band.transform.TransformPoint(new Vector3(bounds.max.x, bounds.min.y, bounds.center.z)));
            Assert.AreEqual(pocket.xMin, min.x, 0.6f, "bant ve panel cebin sol kenarında");
            Assert.AreEqual(pocket.xMax, max.x, 0.6f, "sağ kenar");
            Assert.AreEqual(pocket.yMin, min.y, 0.6f, "üst kenar (bant)");
            Assert.AreEqual(pocket.yMax, max.y, 0.6f, "alt kenar (panel)");

            var top = Reference<BoardTopRowView>(view, "topRow");
            var title = Reference<TMP_Text>(top, "sheetTitle");
            var line = Reference<GameObject>(top, "sheetLine");
            Assert.IsTrue(title.transform.IsChildOf(band.transform) && line.transform.IsChildOf(band.transform), "PAFTA yazıları bantla birlikte görünür");
            Assert.IsNull(title.GetComponent<DeskLocText>(), "1. satır dinamik");
            Assert.IsEmpty(title.text, "boş kaydedilir");
            Assert.AreEqual("kapanışta", line.GetComponent<DeskLocText>().Source);
            var theme = SiginakTheme.Active;
            var chip = new Rect(theme.Number("board.k4.pafta.rectMm[0]"), theme.Number("board.k4.pafta.rectMm[1]"), theme.Number("board.k4.pafta.rectMm[2]"),
                theme.Number("board.k4.pafta.rectMm[3]"));
            Assert.IsTrue(Inside(pocket, chip), "PAFTA çipi cepte");
            Assert.IsTrue(chip.Contains(Mm(title.transform.position)) && chip.Contains(Mm(line.transform.position)), "yazılar çipin üstünde");
            var card = new Rect(BoardLayout.CardCentre("watch") - BoardLayout.PersonSizeMm / 2, BoardLayout.PersonSizeMm);
            Assert.IsFalse(card.Overlaps(chip), "çip kişi kartının sağında");
        }

        static bool Inside(Rect outer, Rect inner) =>
            inner.xMin >= outer.xMin - 0.01f && inner.xMax <= outer.xMax + 0.01f && inner.yMin >= outer.yMin - 0.01f && inner.yMax <= outer.yMax + 0.01f;

        /// <summary>
        /// TXT_S_* gizli. Ek 4 · E3 11.5 (K4-S3, tasarım K4): Pano yazıları altındaki şerit satırları boş yuva oldu: uzman ceplerinde üç ("kit yok",
        /// "zırh yok", "yardımcı —"), ÜRETİM ve MUTFAK'ta bir ("yardımcı —"), GÖZETİM ve gelişimde yok. Her biri çip sütununun satırında
        /// (<see cref="BoardLayout.ItemOffsetMm"/>; sol kenar çipin solu + board.k4.placeholder.text.leftMm), LF 400 em 12,4 #8A8070, tek satır; sekme
        /// harfi ayrı yazı (DeskLocText'siz, BoardTopRowView yazar). Sahibi olan eşyanın çipi boş yuvayı örter.
        /// </summary>
        [Test]
        public void SavedScene_StripRowsReplaceImportedSlots()
        {
            var model = Model();
            foreach (var name in HiddenSlots) Assert.IsFalse(model.Slot(name).gameObject.activeSelf, name + " gizli");
            var texts = presenter.transform.Find("Pano yazıları");
            Assert.IsNotNull(texts, "eleştiri #12: Planning board/Pano yazıları");
            Assert.IsFalse(PrefabUtility.IsPartOfPrefabInstance(texts), "sahneye ait (model örneğinin içinde değil)");
            var lf = DeskTheme.Active.Font(DeskFont.LfRegular);
            var theme = SiginakTheme.Active;
            float leftMm = theme.Number("board.k4.placeholder.text.leftMm");
            var chip = BoardLayout.ItemChipSizeMm;
            var top = Reference<BoardTopRowView>(One<BoardView3D>(), "topRow");
            var letters = new[] { References<TMP_Text>(top, "kitLetters"), References<TMP_Text>(top, "armorLetters"), References<TMP_Text>(top, "aidLetters") };
            var problems = new List<string>();
            Vector2 Mm(Transform t) => BoardLayout.LocalToMm(model.transform.InverseTransformPoint(t.position));
            Assert.IsNull(model.Slot("TXT_S_egit"), "EĞİTİM şerit yuvası silindi");
            Assert.IsNull(model.Slot("TXT_Topics"), "konu satırları silindi");
            string[] words = { "kit yok", "zırh yok", "yardımcı —" };
            for (int s = 0; s < BoardLayout.Slots.Length; s++)
            {
                string job = BoardLayout.Jobs[s];
                bool field = BoardLayout.IsFieldJob(job);
                int rows = field ? 3 : (job == "craft" || job == "cook") ? 1 : 0;
                var centre = BoardLayout.CardCentre(job);
                for (int i = 0; i < 3; i++)
                {
                    string name = "Şerit · " + BoardLayout.Slots[s] + " · " + (i + 1);
                    var t = texts.GetComponentsInChildren<TMP_Text>(true).SingleOrDefault(x => x.name == name);
                    var letter = texts.GetComponentsInChildren<TMP_Text>(true).SingleOrDefault(x => x.name == "Sekme harfi · " + BoardLayout.Slots[s] + " · " + (i + 1));
                    if (i >= rows) { if (t != null || letter != null) problems.Add(name + " olmamalı"); continue; }
                    if (t == null) { problems.Add(name + " yok"); continue; }
                    int slot = field ? i : 2;
                    var loc = t.GetComponent<DeskLocText>();
                    if (loc == null || loc.Source != words[slot]) problems.Add(name + ": kaynak " + (loc != null ? loc.Source : "(yok)") + " ≠ " + words[slot]);
                    var at = centre + BoardLayout.ItemOffsetMm(i);
                    var mm = Mm(t.transform);
                    if (Mathf.Abs(mm.x - (at.x - chip.x / 2 + leftMm)) > 0.5f || Mathf.Abs(mm.y - at.y) > 0.5f) problems.Add(name + ": yer " + mm + " (beklenen " + (at.x - chip.x / 2 + leftMm) + ", " + at.y + ")");
                    if (!Mathf.Approximately(t.rectTransform.pivot.x, 0f)) problems.Add(name + ": sola dayalı değil");
                    CheckStyle(t, name, lf, 12.4f, "#8A8070", problems);
                    if (letter == null) { problems.Add(name + ": sekme harfi yok"); continue; }
                    if (letter.GetComponent<DeskLocText>() != null) problems.Add(letter.name + ": dinamik olmalı");
                    if (!letters[slot].Contains(letter)) problems.Add(letter.name + ": BoardTopRowView'da yuvasının dizisinde değil");
                    var lm = Mm(letter.transform);
                    if (Mathf.Abs(lm.y - at.y) > 0.5f || lm.x > at.x - chip.x / 2 + theme.Number("board.k4.chip.tabMm") || lm.x < at.x - chip.x / 2) problems.Add(letter.name + ": sekmede değil " + lm);
                }
            }
            Assert.AreEqual(3, letters[0].Length, "kit harfi: üç uzman cebi");
            Assert.AreEqual(3, letters[1].Length, "zırh harfi: üç uzman cebi");
            Assert.AreEqual(5, letters[2].Length, "yardımcı harfi: üç uzman cebi + ÜRETİM + MUTFAK");
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        /// <summary>
        /// Aşama 5 (R18a; PLAN §2.3, E25): kapalı 3B tarif defteri Aşama 3'ün referans pozunda kalır (D11), kökünde RecipeBookView ve
        /// kapalı gövde çarpıştırıcısı; dört sayfa yüzü RecipeBookPage.prefab örneği (sol Cover'da, sağ Body'de, yaprağın iki yüzü Leaf'te),
        /// kapak ve yaprak PartDriver'ları manifestle aynı; defter malzemeleri sahne örneğinde. D6'nın geçici uGUI defter tuvali,
        /// PlanningBoardMotion'ın defter alanları ve eski tarif kartları yok; defter altında düğme, ışın yakalayıcı ya da ekran tuvali yok.
        /// </summary>
        [Test]
        public void SavedScene_RecipeBook_3D_NoTemporaryCanvas()
        {
            var model = Model();
            var book = presenter.GetComponentsInChildren<Rev3Model>(true).SingleOrDefault(m => m.ModelName == "RecipeBook");
            Assert.IsNotNull(book, "kapalı 3B RecipeBook");
            Assert.AreSame(presenter.transform, book.transform.parent);
            var local = model.transform.InverseTransformPoint(book.transform.position);
            // Ek 4 · E3 11.11 (K4-S8): kanca pozu board.k4.book.hook (kapak ön yüzünün K4 izdüşüm merkezi hedefin (292; 755,5) px'i), ölçek recipeBook.hookScale
            Assert.Less(Vector3.Distance(RecipeBookView.ClosedPoseLocal.position, local), 1e-4f, "kanca pozu (board.k4.book.hook)");
            var tilt = Quaternion.Inverse(model.transform.rotation) * book.transform.rotation;
            Assert.Less(Quaternion.Angle(Quaternion.Euler(-4f, 0f, 0f), tilt), 0.05f, "x −4° eğik");
            float hookScale = SiginakTheme.Active.NumberOf("recipeBook.hookScale", float.NaN);
            Assert.AreEqual(1.55f, hookScale, 1e-4f, "recipeBook.hookScale 1,55 (K4-S8)");
            Assert.Less(Vector3.Distance(Vector3.one * hookScale, book.transform.localScale), 1e-4f, "kancada kök × 1,55");
            var coverText = book.Slot("TXT_Cover").Text;
            Assert.AreEqual("TARİF DEFTERİ", coverText.GetComponent<DeskLocText>().Source);
            Assert.AreEqual(TextWrappingModes.Normal, coverText.textWrappingMode, "TARİF / DEFTERİ iki satır");
            Assert.IsFalse(coverText.enableAutoSizing);
            var coverLine = coverText.transform.parent.GetComponentsInChildren<TextMeshPro>(true)
                .SingleOrDefault(t => t.TryGetComponent<DeskLocText>(out var l) && l.Source == "KYGA · 07");
            Assert.IsNotNull(coverLine, "kapakta KYGA · 07 (DeskLocText)");

            // Kapak ve yaprak parçaları manifestle aynı (D §1.1)
            var cover = book.Part("Cover");
            var leaf = book.Part("Leaf");
            foreach (var (part, to) in new[] { (cover, -178f), (leaf, -176f) })
            {
                Assert.IsNotNull(part);
                Assert.AreEqual(PartKind.Rotate, part.Kind, part.PartName);
                Assert.AreEqual(PartAxis.Y, part.Axis, part.PartName);
                Assert.AreEqual(0f, part.RangeFrom, 1e-4f, part.PartName);
                Assert.AreEqual(to, part.RangeTo, 1e-4f, part.PartName);
                Assert.AreEqual(0f, part.Rest, 1e-4f, part.PartName);
            }
            Assert.IsTrue(leaf.gameObject.activeSelf, "kapalı defterde yaprak görünür");
            var body = cover.transform.parent;
            Assert.AreEqual("Body", body.name);

            // RecipeBookView ve bağları (BoardView3D.book)
            var view = book.GetComponent<RecipeBookView>();
            Assert.IsNotNull(view, "RecipeBookView defter kökünde");
            Assert.AreSame(view, Reference<RecipeBookView>(One<BoardView3D>(), "book"));
            Assert.AreSame(book.transform, Reference<Transform>(view, "root"));
            Assert.AreSame(model.transform, Reference<Transform>(view, "frame"));
            Assert.AreSame(cover, Reference<PartDriver>(view, "cover"));
            Assert.AreSame(leaf, Reference<PartDriver>(view, "leaf"));
            var pageLeft = Reference<RecipeBookPage>(view, "pageLeft");
            var pageRight = Reference<RecipeBookPage>(view, "pageRight");
            var leafFront = Reference<RecipeBookPage>(view, "leafFront");
            var leafBack = Reference<RecipeBookPage>(view, "leafBack");
            Assert.AreSame(cover.transform, pageLeft.transform.parent, "sol sayfa kapakla döner");
            Assert.AreSame(body, pageRight.transform.parent, "sağ sayfa gövdede");
            Assert.AreSame(leaf.transform, leafFront.transform.parent.parent, "yaprak ön yüzü Leaf/Yaprak ön altında");
            Assert.AreSame(leaf.transform, leafBack.transform.parent.parent, "yaprak arka yüzü Leaf/Yaprak arka altında");
            Assert.Less(Quaternion.Angle(Quaternion.Euler(0f, 180f, 0f), pageLeft.transform.localRotation), 0.01f, "sol sayfa kapağın +z'sine bakar");
            Assert.Less(Quaternion.Angle(Quaternion.identity, pageRight.transform.localRotation), 0.01f, "sağ sayfa −z'ye bakar");
            Assert.Less(Vector3.Distance(book.Slot("TXT_PageR").transform.position, pageRight.transform.position), 1e-5f, "sağ sayfa TXT_PageR yuvasında");
            foreach (var page in new[] { pageLeft, pageRight, leafFront, leafBack })
            {
                Assert.AreEqual(CardDir + "RecipeBookPage.prefab", PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(page.gameObject), page.name + ": sayfa prefab'ı örneği");
                Assert.IsFalse(page.gameObject.activeSelf, page.name + ": kapalı defterde pasif (görünüm açınca etkinleştirir)");
                var canvas = page.GetComponent<Canvas>();
                Assert.IsNotNull(canvas, page.name);
                Assert.AreEqual(RenderMode.WorldSpace, canvas.renderMode, page.name);
                Assert.AreEqual(Vector3.one * 0.001f, page.transform.localScale, page.name + ": 1 birim = 1 mm");
                Assert.IsNotNull(page.Hit, page.name + ": çarpıştırıcı");
                Assert.IsFalse(page.Hit.enabled, page.name + ": çarpıştırıcı kapalı");
            }
            var closedHit = Reference<BoxCollider>(view, "closedHit");
            Assert.AreSame(book.gameObject, closedHit.gameObject, "kapalı gövde çarpıştırıcısı kökte");
            Assert.Less(Vector3.Distance(new Vector3(0.0525f, 0.074f, 0f), closedHit.center), 1e-5f);
            Assert.Less(Vector3.Distance(new Vector3(0.105f, 0.148f, 0.018f), closedHit.size), 1e-5f);
            Assert.AreSame(pageLeft.Hit, Reference<BoxCollider>(view, "hitLeft"));
            Assert.AreSame(pageRight.Hit, Reference<BoxCollider>(view, "hitRight"));
            Assert.IsTrue(book.GetComponentsInChildren<Collider>(true).All(c => !c.enabled), "defter çarpıştırıcıları kapalı kaydedilir (yalnız K4 etkileşimliyken açılır)");

            // Malzemeler (sahne örneğinde; prefab ve paylaşılan malzemeler değişmez)
            var coverMats = cover.GetComponent<MeshRenderer>().sharedMaterials;
            var bodyMats = body.GetComponent<MeshRenderer>().sharedMaterials;
            // Ek 4 · E3 11.11 (k4.md §4.12): yeşil bez kapak ve sırt (oda kopyası e3_k4_defter_bez; Rev3 malzemeleri değişmez), ipsiz gövde mesh'i
            Assert.AreEqual(Rev6Ek4RoomMaterials.Dir + "/e3_k4_defter_bez.mat", AssetDatabase.GetAssetPath(coverMats[0]), "Cover yuva 0 (yeşil bez)");
            Assert.AreEqual(Rev6Ek4RoomMaterials.Dir + "/e3_k4_defter_bez.mat", AssetDatabase.GetAssetPath(bodyMats[0]), "Body yuva 0 (yeşil bez)");
            Assert.AreEqual(Rev6Ek4RoomMeshes.K4BookBodyMesh, body.GetComponent<MeshFilter>().sharedMesh.name, "ipsiz gövde (ip panoda, e3_k4_defter_ip)");
            Assert.IsNotNull(cover.transform.Find("Kapak giysisi"), "kapak giysisi (sırt, köşelikler, etiket) Cover'ın çocuğu");
            var bso = new SerializedObject(view);
            Assert.AreEqual(3, bso.FindProperty("spreadTabs").arraySize, "üç açılım sekmesi");
            Assert.AreEqual(3, bso.FindProperty("spreadTabMaterials").arraySize, "sekme malzemeleri: açık, sonraki, öbür");
            Assert.IsNotNull(bso.FindProperty("hookString").objectReferenceValue, "çivi ve ip bağlı");
            for (int i = 0; i < 3; i++)
            {
                var tabR = (Renderer)bso.FindProperty("spreadTabs").GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.IsTrue(tabR != null && tabR.transform.IsChildOf(book.transform), "sekme " + (i + 1) + " defterin çocuğu");
                Assert.IsNull(tabR.GetComponent<Collider>(), "sekme tıklanmaz (çarpıştırıcı yok)");
            }
            Assert.AreEqual(Rev3BoardTextureBaker.RecipePageLeftMaterialPath, AssetDatabase.GetAssetPath(coverMats[2]), "Cover yuva 2 (sol sayfa)");
            Assert.AreEqual(Rev3BoardTextureBaker.RecipePageRightMaterialPath, AssetDatabase.GetAssetPath(bodyMats[2]), "Body yuva 2 (sağ sayfa)");
            foreach (var (page, path) in new[] { (leafFront, Rev3BoardTextureBaker.RecipePageRightMaterialPath), (leafBack, Rev3BoardTextureBaker.RecipePageLeftMaterialPath) })
            {
                var paper = page.transform.parent.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.GetComponent<MeshFilter>() != null && !r.transform.IsChildOf(page.transform));
                Assert.AreEqual(path, AssetDatabase.GetAssetPath(paper.sharedMaterial), page.transform.parent.name + ": kâğıt malzemesi");
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, paper.shadowCastingMode, page.transform.parent.name + ": gölgesiz");
                Assert.IsNull(paper.GetComponent<Collider>(), page.transform.parent.name + ": kâğıt çarpıştırıcısız");
            }

            // D6'nın geçici defteri ve eski uGUI tarif kartları yok
            var room = presenter.transform.parent;
            Assert.IsFalse(room.Cast<Transform>().Any(t => t.name == "Geçici tarif defteri"), "geçici tarif defteri tuvali silindi");
            var motion = board.Motion;
            Assert.IsNotNull(motion, "PlanningBoardMotion kalır (deste kodu; Aşama 10)");
            var mso = new SerializedObject(motion);
            foreach (var field in new[] { "bookButton", "bookClose", "previous", "next", "bookRoot", "cover", "leftPage", "rightPage", "bookGroup", "pageNumber", "detailsRoot" })
                Assert.IsNull(mso.FindProperty(field).objectReferenceValue, "PlanningBoardMotion." + field + " boş");
            Assert.IsEmpty(board.Recipes, "PlanningBoardView.recipes boş (API kalır)");
            Assert.IsEmpty(book.GetComponentsInChildren<Button>(true), "ekranda düğme yok");
            Assert.IsEmpty(book.GetComponentsInChildren<GraphicRaycaster>(true), "defter altında uGUI ışın yakalayıcısı yok");
            Assert.IsTrue(book.GetComponentsInChildren<Canvas>(true).All(c => c.renderMode == RenderMode.WorldSpace), "defter altında ekran tuvali yok");
            foreach (var t in room.GetComponentsInChildren<TMP_Text>(true))
                Assert.AreNotEqual("AÇMAK İÇİN TIKLA", t.text, "D6: tıkla yazısı yok");
        }

        [Test]
        public void SavedScene_NoCommunityRegisterOrShiftControlRemainsOnBoard()
        {
            Assert.IsEmpty(board.Traces, "İkinci bir topluluk sicil listesi kaldırılmalı.");
            foreach (string field in new[] { "machine", "machineLabel", "receipt", "receiptRoot", "coverOpen", "coverClosed" })
                Assert.IsNull(new SerializedObject(board).FindProperty(field).objectReferenceValue, field);
            Assert.IsNull(board.MachineButton);
            Assert.IsNull(board.Receipt);
            Assert.IsEmpty(board.GetComponentsInChildren<ShiftReceiptMachine>(true));
            Assert.IsEmpty(board.GetComponentsInChildren<ShiftReceiptPaper>(true));
            Assert.IsEmpty(board.GetComponentsInChildren<EvrakTray>(true));
        }

        [Test]
        public void SavedScene_PhysicalPrinterPaperAndExistingEvrakTrayAreWired()
        {
            var shift = One<SiginakShift>();
            var machine = One<ShiftReceiptMachine>();
            var paper = One<ShiftReceiptPaper>();
            var tray = One<EvrakTray>();
            Assert.IsFalse(machine.transform.IsChildOf(board.transform), "Fiş çıkışı panonun dışında, vardiya şalterinde durmalı.");
            Assert.IsFalse(paper.transform.IsChildOf(board.transform));
            Assert.AreSame(paper, machine.Paper);
            Assert.AreSame(tray, Reference<EvrakTray>(machine, "tray"), "Mevcut EVRAK kutusu kullanılmalı.");
            var stationSwitch = Reference<ShiftSwitch>(shift, "shiftSwitch");
            Assert.AreSame(stationSwitch, Reference<ShiftSwitch>(machine, "shiftSwitch"));
            Assert.IsNotNull(Reference<Transform>(stationSwitch, "coverHinge"), "Kapak gerçek dönüş parçası olmalı.");
            Assert.IsNotNull(Reference<Transform>(stationSwitch, "lever"), "Kol gerçek dönüş parçası olmalı (vardiya şalteri).");
            Assert.IsNotNull(Reference<Transform>(machine, "output"));
            // R19: plakanın 2. satırını ShiftPlate yazar; makinenin eski satır alanı boş (PLAN §2.2 #5)
            Assert.IsNull(new SerializedObject(machine).FindProperty("status").objectReferenceValue, "ShiftReceiptMachine.status boş");
            var plate = Reference<ShiftPlate>(stationSwitch, "plate");
            Assert.AreSame(stationSwitch.gameObject, plate.gameObject);
            Assert.IsNotNull(Reference<TMP_Text>(plate, "line2"));
            var camera = One<SiginakCameraRig>().View;
            Assert.AreSame(camera, Reference<Camera>(machine, "view"));
            Assert.AreSame(camera, Reference<Camera>(paper, "view"));
            Assert.AreSame(Reference<Transform>(machine, "output"), Reference<Transform>(paper, "output"), "fiş ve makine aynı ağız ucunu kullanır");
            Assert.IsNotNull(Reference<Transform>(paper, "start"), "çıkışın başı SlipStart çapası");
            Assert.AreSame(tray, Reference<EvrakTray>(paper, "tray"));
            var face = Reference<HandoverSlipFace>(paper, "face");
            Assert.AreSame(paper.transform, face.transform.parent, "fiş yüzü kâğıdın çocuğu (kimlik yereli)");
            var dragSurface = Reference<Transform>(paper, "dragSurface");
            Assert.AreEqual("Slip over", dragSurface.name, "sürükleme düzlemi EVRAK üstü çapası");
            Assert.AreSame(tray.transform, dragSurface.parent);
            Assert.AreSame(dragSurface, Reference<Transform>(tray, "slipOver"));
            Assert.IsNotNull(Reference<Collider>(paper, "hitArea"));
            Assert.IsNull(new SerializedObject(paper).FindProperty("heading").objectReferenceValue, "Revizyon 2 başlık yazısı kalktı");
            Assert.IsNull(new SerializedObject(paper).FindProperty("body").objectReferenceValue, "Revizyon 2 gövde yazısı kalktı");
            var dropArea = Reference<Collider>(tray, "receiptDropArea");
            Assert.IsTrue(dropArea.transform == tray.transform || dropArea.transform.IsChildOf(tray.transform));
            Assert.IsFalse(paper.gameObject.activeSelf, "Yeni sahnede henüz basılmamış kâğıt görünmemeli.");
        }

        /// <summary>
        /// Revizyon 3 · Aşama 6 (D20, PLAN §2.2 #14–#15): eski uGUI kabul penceresi (<c>SiginakRoom/Admission papers</c>) alt ağacıyla
        /// kalktı; <c>PlanningBoardView</c>'ın kabul alanları ve İNCELE/KISITLA/TAHLİYE düğmeleri aşama 7'de koddan da silindi; kabul kapıdaki istasyonda
        /// (<see cref="AdmissionStation"/>, <see cref="SiginakAdmission"/>). Eski uGUI pano tuvali yine gizli; pano altında etkin bölge,
        /// kart, yüzey ya da GraphicRaycaster yok.
        /// </summary>
        [Test]
        public void SavedScene_OldAdmissionWindowRemoved_StationWired()
        {
            var room = presenter.transform.parent;
            Assert.IsFalse(room.Cast<Transform>().Any(t => t.name == "Admission papers"), "eski kabul penceresi silindi");
            Assert.IsFalse(roots.SelectMany(r => r.GetComponentsInChildren<TMP_Text>(true)).Any(t => t.text == "KAPI · BAŞVURU VE GÜVENLİK DOSYASI"),
                "eski pencerenin başlığı sahnede yok");
            var so = new SerializedObject(board);
            foreach (var field in new[] { "admissionCanvas", "admissionControls", "admissionsRoot", "admissionProtocol", "admissionPapers", "admissionFindings",
                         "inspections", "decisions", "admissionClose", "review", "restrict", "dismiss" })
                Assert.IsNull(so.FindProperty(field), "PlanningBoardView." + field + " silindi (aşama 7)");

            var station = One<AdmissionStation>();
            var admission = One<SiginakAdmission>();
            Assert.AreSame(room, station.transform.parent, "istasyon SiginakRoom altında");
            Assert.AreSame(station, Reference<AdmissionStation>(admission, "station"));
            Assert.IsEmpty(station.GetComponentsInChildren<Canvas>(true).Where(c => c.renderMode != RenderMode.WorldSpace), "istasyonda ekran tuvali yok");
            Assert.IsEmpty(station.GetComponentsInChildren<Button>(true), "istasyonda düz düğme yok");
            Assert.IsEmpty(station.GetComponentsInChildren<GraphicRaycaster>(true), "istasyonda uGUI ışın yakalayıcısı yok");

            // Aşama 10 (T1c): eski uGUI tuval silindi; bileşenler yerinde, alanlar boş (D20 emsali, API kalır)
            Assert.IsNull(presenter.transform.Find("Serbest pano kartları"), "T1c: eski pano tuvali silindi");
            Assert.IsNull(so.FindProperty("canvas").objectReferenceValue, "PlanningBoardView.canvas boş");
            Assert.IsNull(board.DragPlane, "PlanningBoardView.dragPlane boş");
            foreach (var array in new Array[] { board.ProductionMaterials, board.People, board.Equipment, board.Materials, board.Zones, board.Subjects })
                Assert.IsEmpty(array, "T1c: dizi boşaltıldı, null eleman kalmaz");
            Assert.IsEmpty(presenter.GetComponentsInChildren<PlanningBoardDropZone>(false), "etkin eski bırakma bölgesi yok");
            Assert.IsEmpty(presenter.GetComponentsInChildren<PlanningBoardCard>(false), "etkin eski kart yok");
            Assert.IsEmpty(presenter.GetComponentsInChildren<PlanningBoardSurface>(false), "etkin eski yüzey yok");
            Assert.IsEmpty(presenter.GetComponentsInChildren<GraphicRaycaster>(false), "pano altında etkin uGUI ışın yakalayıcısı yok");
        }

        [Test]
        public void SavedScene_PhysicalClosingFadeCoversTheScreenButStartsTransparent()
        {
            // Revizyon 3 · Aşama 4: kararma SiginakShiftClose'un (PLAN §2.2 #7); öksüz ikinci kopya silindi (#9)
            var fade = Reference<CanvasGroup>(One<SiginakShiftClose>(), "fade");
            Assert.IsNull(new SerializedObject(One<SiginakShift>()).FindProperty("receiptFade"), "SiginakShift.receiptFade kalktı");
            Assert.AreEqual(1, roots.Count(r => r.name == "Planning shift blackout"), "tek kararma tuvali");
            Assert.AreEqual(0, fade.alpha);
            Assert.IsFalse(fade.blocksRaycasts);
            var canvas = fade.GetComponent<Canvas>();
            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
            var image = fade.GetComponentInChildren<Image>(true);
            Assert.IsNotNull(image);
            Assert.AreEqual(Color.black, image.color);
            var rect = image.rectTransform;
            Assert.AreEqual(Vector2.zero, rect.anchorMin);
            Assert.AreEqual(Vector2.one, rect.anchorMax);
            Assert.AreEqual(Vector2.zero, rect.offsetMin);
            Assert.AreEqual(Vector2.zero, rect.offsetMax);
        }

        /// <summary>Eksik betik yok; dinamik pano yazılarında DeskLocText yok; pano yazılarında otomatik punto yok.</summary>
        [Test]
        public void SavedScene_NoMissingScriptsAndBoardTextsFollowTheirKind()
        {
            foreach (var transform in roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)))
                Assert.AreEqual(0, GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject), transform.name);
            var view3D = One<BoardView3D>();
            var dynamic = new List<TMP_Text>
            {
                Reference<TMP_Text>(view3D, "header"), Reference<TMP_Text>(view3D, "lockTagLine2"), Reference<TMP_Text>(view3D, "hurdaLine2"),
                Reference<TMP_Text>(Reference<WorkOrderView>(view3D, "order"), "numberText"),
                Reference<TMP_Text>(Reference<WorkOrderView>(view3D, "order"), "recipeText"),
                Reference<TMP_Text>(Reference<PersonFolderView>(view3D, "folder"), "coverLine"),
                Reference<TMP_Text>(Reference<LostEnvelopeView>(view3D, "lostEnvelope"), "coverText"),
                // Aşama 5: damga ve YENİ sözcüğü koddan yazılır
                Reference<TMP_Text>(Reference<WorkOrderView>(view3D, "order"), "stampText"),
                Reference<TMP_Text>(Reference<NewItemTag>(Reference<StoreView>(view3D, "store"), "newTag"), "word"),
                // Aşama 6: dosya etiketi koddan (FileTagView)
                Reference<TMP_Text>(Reference<FileTagView>(Reference<PersonFolderView>(view3D, "folder"), "fileTag"), "label"),
            };
            dynamic.AddRange(References<TMP_Text>(Reference<StoreView>(view3D, "store"), "counts"));
            // Ek 4 · E3 11a: BOŞTA bandı, PAFTA çipinin 1. satırı, hayalet adları ve boş yuvaların sekme harfleri koddan (BoardTopRowView)
            var top = Reference<BoardTopRowView>(view3D, "topRow");
            dynamic.Add(Reference<TMP_Text>(top, "bostaLabel"));
            dynamic.Add(Reference<TMP_Text>(top, "sheetTitle"));
            foreach (var f in new[] { "ghostNames", "kitLetters", "armorLetters", "aidLetters" }) dynamic.AddRange(References<TMP_Text>(top, f));
            foreach (var t in dynamic)
                Assert.IsNull(t.GetComponent<DeskLocText>(), "Dinamik yazı; sabit çevirici metni ezmemeli: " + t.name);

            foreach (var t in presenter.GetComponentsInChildren<TMP_Text>(true))
            {
                Assert.IsFalse(t.enableAutoSizing, "pano yazısı otomatik puntosuz: " + t.name);
                Assert.IsNotNull(t.font, t.name);
            }
        }

        /// <summary>Kartlı pano bileşenlerinin bütün zorunlu referansları dolu (eleştiri #12 ve R3: yeniden içe aktarmada kopan bağ).</summary>
        [Test]
        public void SavedScene_Rev3BoardComponentsHaveEveryReference()
        {
            var problems = new List<string>();
            foreach (var (type, fields) in Required)
            {
                var all = roots.SelectMany(r => r.GetComponentsInChildren(type, true)).ToList();
                if (all.Count != 1) { problems.Add(type.Name + ": sahnede " + all.Count + " tane (1 olmalı)"); continue; }
                var so = new SerializedObject(all[0]);
                foreach (var field in fields)
                {
                    var p = so.FindProperty(field);
                    if (p == null) { problems.Add(type.Name + "." + field + ": alan yok"); continue; }
                    if (p.isArray && p.propertyType != SerializedPropertyType.String)
                    {
                        if (p.arraySize == 0) problems.Add(type.Name + "." + field + ": boş dizi");
                        for (int i = 0; i < p.arraySize; i++)
                            if (p.GetArrayElementAtIndex(i).objectReferenceValue == null) problems.Add(type.Name + "." + field + "[" + i + "]: boş");
                    }
                    else if (p.propertyType != SerializedPropertyType.ObjectReference) problems.Add(type.Name + "." + field + ": nesne alanı değil");
                    else if (p.objectReferenceValue == null) problems.Add(type.Name + "." + field + ": boş");
                }
            }
            // Rev6 A3 · K4: iki gelişim yuvası (HAREKET, CAN), her biri bütün alanlarıyla
            var slots = roots.SelectMany(r => r.GetComponentsInChildren<DevelopmentSlotView>(true)).ToList();
            if (slots.Count != 2) problems.Add("DevelopmentSlotView: sahnede " + slots.Count + " tane (2 olmalı)");
            foreach (var view in slots)
            {
                var so = new SerializedObject(view);
                foreach (var field in DevelopmentSlotFields)
                {
                    var p = so.FindProperty(field);
                    if (p == null) { problems.Add("DevelopmentSlotView." + field + ": alan yok"); continue; }
                    if (p.isArray)
                    {
                        if (p.arraySize != 3) problems.Add(view.name + "." + field + ": " + p.arraySize + " öğe (3 olmalı)");
                        for (int i = 0; i < p.arraySize; i++)
                            if (p.GetArrayElementAtIndex(i).objectReferenceValue == null) problems.Add(view.name + "." + field + "[" + i + "]: boş");
                    }
                    else if (p.objectReferenceValue == null) problems.Add(view.name + "." + field + ": boş");
                }
            }
            CollectionAssert.AreEquivalent(new[] { PlanningBoardData.DevelopMove, PlanningBoardData.DevelopHp }, slots.Select(v => v.Job).ToArray(), "yuvaların görevi");
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        // ================================================================== yardımcılar

        Rev3Model Model() => presenter.GetComponentsInChildren<Rev3Model>(true).Single(m => m.ModelName == "PlanningBoard");

        /// <summary>
        /// Kökün altındaki bütün renderer'ların (yerel sınır) ve çarpıştırıcıların sekiz köşesi, dünyada (kapalılar dahil; Ek 4 · E2 1a:
        /// pano K1 kadrajının dışında mı).
        /// </summary>
        static IEnumerable<(string name, Vector3 p)> BoardCorners(Transform root)
        {
            IEnumerable<Vector3> Eight(Bounds b) => Enumerable.Range(0, 8)
                .Select(i => b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r.localBounds.size.sqrMagnitude < 1e-12f) continue;
                foreach (var c in Eight(r.localBounds)) yield return (r.name, r.transform.TransformPoint(c));
            }
            foreach (var col in root.GetComponentsInChildren<Collider>(true))
            {
                Bounds b;
                switch (col)
                {
                    case BoxCollider bc: b = new Bounds(bc.center, bc.size); break;
                    case MeshCollider mc when mc.sharedMesh != null: b = mc.sharedMesh.bounds; break;
                    case SphereCollider sc: b = new Bounds(sc.center, Vector3.one * 2 * sc.radius); break;
                    case CapsuleCollider cc: b = new Bounds(cc.center, Vector3.one * Mathf.Max(cc.height, 2 * cc.radius)); break;
                    default: continue;
                }
                foreach (var c in Eight(b)) yield return ("çarpıştırıcı " + col.name, col.transform.TransformPoint(c));
            }
        }

        /// <summary>İç alanın sağ kenarı (model yereli x).</summary>
        static float InnerRight => BoardLayout.InnerLeft + BoardLayout.InnerWidthMm / 1000f;

        /// <summary>Kökün altındaki mesh'lerin (TMP hariç, etkin olmayanlar dahil) pano mm dikdörtgeni.</summary>
        static Rect MeshRectMm(Transform model, Transform root)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null || f.GetComponent<TMP_Text>() != null) continue;
                var m = model.worldToLocalMatrix * f.transform.localToWorldMatrix;
                foreach (var v in f.sharedMesh.vertices)
                {
                    var mm = BoardLayout.LocalToMm(m.MultiplyPoint3x4(v));
                    x0 = Mathf.Min(x0, mm.x); x1 = Mathf.Max(x1, mm.x); y0 = Mathf.Min(y0, mm.y); y1 = Mathf.Max(y1, mm.y);
                }
            }
            return x0 > x1 ? default : Rect.MinMaxRect(x0, y0, x1, y1);
        }

        static void CheckStyle(TMP_Text t, string what, TMP_FontAsset font, float emMm, string colour, List<string> problems)
        {
            bool ui = t is TextMeshProUGUI;
            float want = ui ? emMm : emMm / 100f;
            if (font != null && t.font != font) problems.Add($"{what}: font {(t.font != null ? t.font.name : "(yok)")} ≠ {font.name}");
            if (Mathf.Abs(t.fontSize - want) > (ui ? 0.01f : 1e-4f)) problems.Add($"{what}: punto {t.fontSize} ≠ {want}");
            if (t.enableAutoSizing) problems.Add(what + ": otomatik punto");
            if (t.textWrappingMode != TextWrappingModes.NoWrap) problems.Add(what + ": tek satır değil (sarıyor)");
            if (colour != null && ColorUtility.TryParseHtmlString(colour, out var c))
            {
                var got = t.color;
                if (Mathf.Abs(got.r - c.r) > 0.006f || Mathf.Abs(got.g - c.g) > 0.006f || Mathf.Abs(got.b - c.b) > 0.006f || Mathf.Abs(got.a - c.a) > 0.006f)
                    problems.Add($"{what}: renk #{ColorUtility.ToHtmlStringRGBA(got)} ≠ {colour}");
            }
        }

        T One<T>() where T : Component => roots.SelectMany(r => r.GetComponentsInChildren<T>(true)).Single();

        static T Reference<T>(Object owner, string field) where T : Object
        {
            var property = new SerializedObject(owner).FindProperty(field);
            Assert.IsNotNull(property, owner.GetType().Name + "." + field);
            var reference = property.objectReferenceValue as T;
            Assert.IsNotNull(reference, owner.GetType().Name + "." + field);
            return reference;
        }

        static T[] References<T>(Object owner, string field) where T : Object
        {
            var property = new SerializedObject(owner).FindProperty(field);
            Assert.IsNotNull(property, owner.GetType().Name + "." + field);
            Assert.IsTrue(property.isArray, owner.GetType().Name + "." + field + " dizi");
            var result = new T[property.arraySize];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = property.GetArrayElementAtIndex(i).objectReferenceValue as T;
                Assert.IsNotNull(result[i], owner.GetType().Name + "." + field + "[" + i + "]");
            }
            return result;
        }
    }
}
