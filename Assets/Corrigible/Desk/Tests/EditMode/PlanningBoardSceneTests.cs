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
            // Ek 5 · F2 (PROMPT §2.2–§2.3, board.k4v8.type.band ve colors): uzman bantları zeytin, yazı #E6DEC4; ötekiler krem, yazı mürekkep;
            // 17 px = 15,01 mm. Renkler tasarımın rengi: BoardInk köşe rengini lambaya göre hesaplar
            ("TXT_P_tek", "tek", DeskFont.CpBold, 15.013f, "#E6DEC4"),
            ("TXT_P_emp", "emp", DeskFont.CpBold, 15.013f, "#E6DEC4"),
            ("TXT_P_ana", "ana", DeskFont.CpBold, 15.013f, "#E6DEC4"),
            ("TXT_P_uret", "uret", DeskFont.CpBold, 15.013f, "#2B2722"),
            ("TXT_P_mutf", "mutf", DeskFont.CpBold, 15.013f, "#2B2722"),
            ("TXT_P_bosta", "bosta", DeskFont.CpBold, 15.013f, "#2B2722"),
            // Tesis aşama 5: GÖZETİM plakası (sahnede kapalı kaydedilir; görünüm çalışma anında açar, tek kipte hep açık)
            ("TXT_P_gozet", "gozet", DeskFont.CpBold, 15.013f, "#2B2722"),
            // Ek5-F6, F7, F8, F9: formun (CP 700 22 px) ve dosyanın (19 px) başlığı, DEPO'nun iki bandı ve KARAKTER GELİŞTİRME bandı (17 px)
            ("TXT_P_order", "order", DeskFont.CpBold, 19.429f, "#2B2722"),
            ("TXT_P_dosya", "dosya", DeskFont.CpBold, 16.779f, "#2B2722"),
            ("TXT_P_ham", "ham", DeskFont.CpBold, 15.013f, "#2B2722"),
            ("TXT_P_kit", "kit", DeskFont.CpBold, 15.013f, "#2B2722"),
            ("TXT_P_gelis", "gelis", DeskFont.CpBold, 15.013f, "#2B2722"),
            // Ek 4 · E3 11.3 (board.k4.back/flap/title, board.colors.flapLocked): siyah emaye levha, metal kapak, kâğıt başlık. Ek 5 · F9c: renkler
            // hedef karedeki mürekkep (board.k4.back.text: sol uç, sağa doğru inkRight; flap.text); ışık payı BoardInk'te
            ("TXT_Back", "back", DeskFont.CpBold, 19.4f, "#7F7F8A"),
            ("TXT_FlapA", "flapA", DeskFont.CpBold, 18.6f, "#050200"),
            ("TXT_FlapB", "flapB", DeskFont.CpBold, 18.6f, "#FFB060"),
            // Ek 5 · F2: başlığın mürekkebi sol uçta board.k4v8.title.ink, sağa doğru inkRight'a açılır (BoardInk)
            ("TXT_Title", "title", DeskFont.CpBold, 23f, "#0A0500"),
            // Ek 5 · F2: BASKIN KADROSU, 16 px = 14,13 mm (board.k4v8.type.field)
            ("TXT_FieldBand", "field", DeskFont.CpBold, 14.13f, "#E6DEC4"),
            // Ek 5 · F9b: kutunun ön yüzündeki şablon hedefin puntosunda (board.k4v8.scrap.text.stencil: em 55,9 px, yazının derinliğinde 43,89 mm)
            ("TXT_P_hurda", "hurda", DeskFont.StencilExtraBold, 43.886f, "#DFE9E6"),
            ("TXT_LockTag", "lockTag[0]", DeskFont.KalamBold, 7.14f, "#1A2F5A"),
        };

        /// <summary>Dinamik yuvalar (görünüm yazar; DeskLocText yok).</summary>
        static readonly (string slot, DeskFont font, float em, string colour)[] DynamicPlates =
        {
            // Ek 4 · E3 11.3: bakalit sürüm şeridi (board.k4.slate.text); Ek 5 · F9c: hedefin puntosu (25,9 px hücre) ve sol uçtaki mürekkebi (sağa doğru inkRight)
            ("TXT_Header", DeskFont.CpBold, 18.7f, "#F6F0E4"),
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
            (typeof(BoardView3D), new[] { "model", "backSign", "hurdaLid", "lamp", "boardLamp", "header",
                "hurdaLine2", "backTarget", "personPrefab", "itemPrefab", "materialPrefab", "chipPrefab", "cardRoot", "portraits", "deckView",
                "store", "order", "folder", "hurda", "marks", "drag", "hoverTag", "boardEntry", "staticColliders",
                // Revizyon 3 · Aşama 5 (PLAN §2.3 #8)
                "recipePrefab", "book", "boardFace",
                // Tesis aşama 5: GÖZETİM cebinin plakası, bandı ve şeritleri
                "watchParts", "deckTray",
                // Rev6 A3 · K4 (S25): KARAKTER GELİŞTİRME bandı; Ek 4 · E3 11a: üst sıranın dinamik süsleri
                "developBand", "topRow" }),
            (typeof(BoardTopRowView), new[] { "squadCount", "craftCount", "cookCount", "emptySlots", "emptyMesh", "emptyLowMesh", "watchFills" }),
            // Ek 5 · F5: kapalı destenin arka yüzleri
            (typeof(BostaDeckView), new[] { "backs", "topSheet", "digit", "selectedFrame" }),
            (typeof(BoardDragController), new[] { "view", "modelRoot", "rig", "board", "marks", "hurda", "hoverTag" }),
            (typeof(BoardMarks), new[] { "root", "modelRoot", "glowPrefab", "focusPrefab", "dimPrefab", "smudge" }),
            (typeof(HurdaBin), new[] { "lid", "front", "slot", "focusFrame" }),
            (typeof(StoreView), new[] { "counts" }),
            // Ek5-F6: yuvalar, boş tarif yeri, ok, damga (iki çerçevesi) ve üstüne gelme kutusu
            (typeof(WorkOrderView), new[] { "recipeHome", "slots", "recipePlace", "arrow", "stamp", "stampFrame", "stampShort", "stampDone", "stampText",
                "hit", "hoverTag", "drag" }),
            (typeof(DevelopmentBandView), new[] { "slots" }),
            // Aşama 5 (R18a, R18d): defter (dört RecipeBookPage ayrı denetlenir: sahnede dört tane)
            (typeof(RecipeBookView), new[] { "root", "frame", "cover", "leaf", "pageLeft", "pageRight", "leafFront", "leafBack", "closedHit", "hitLeft", "hitRight" }),
            (typeof(PersonFolderView), new[] { "cover", "frame", "coverTitle", "coverLine", "coverHit", "hoverTag", "pageLeft", "pageRight",
                "rowTemplate", "previousPage", "nextPage", "dossier",
                // Revizyon 3 · Aşama 6 (R17f, PLAN §2.3; W0 adı fileTag). Aşama 7: İNCELE/ERİŞİM/TAHLİYE sekmeleri, not satırı ve damga söküldü
                "fileTag" }),
            (typeof(FileTagView), new[] { "label" }),
            (typeof(PlanningBoardPresenter), new[] { "board3D", "drag", "backSign", "hurdaFront", "admission" }),
        };

        /// <summary>Rev6 A3 · K4: iki KARAKTER GELİŞTİRME yuvasının zorunlu alanları (sahnede iki tane; Required tek bileşen bekler).</summary>
        static readonly string[] DevelopmentSlotFields =
            { "title", "valueFrom", "valueTo", "note", "emptyHint", "arrow", "emptyPlace", "boxes", "boxEmpty", "boxFull" };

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
            // Ek 4 · E4 8e (§15 cevap 8): üçüncü taraf örneği (SM_Board (1), iç içe prefab) yerinde; LOD0–4'ün MeshFilter'ı odanın ince profilli
            // gövdesini (e4_k4_pano_govde: alt mesh 0 çerçeve, 1 mantar) gösterir. Eski kural "mesh üçüncü taraf modeli" idi.
            Assert.IsTrue(PrefabUtility.IsPartOfPrefabInstance(board.gameObject), "SM_Board (1) üçüncü taraf örneği yerinde");
            Assert.AreEqual(Rev6Ek4RoomMeshes.MeshDir + "/" + Rev6Ek4RoomMeshes.K4BoardMesh + ".asset", AssetDatabase.GetAssetPath(board.sharedMesh), "pano gövdesi e4_k4_pano_govde");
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
        /// Deste tepsisinin çarpıştırıcısı destenin altında (Ek 5 · F5: 718; 172,7; GÖZETİM açık da kapalı da).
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
            Assert.IsTrue(BoardLayout.BostaZone(false).Contains(Mm(deck)));
            Near(BoardLayout.Deck(false), Mm(deck), 0.5f, "Bosta_Deck");
            var tray = presenter.transform.Find("Deste tepsisi").GetComponent<BoxCollider>();
            Near(BoardLayout.Deck(false), BoardLayout.LocalToMm(model.transform.InverseTransformPoint(tray.transform.TransformPoint(tray.center))), 0.5f, "Deste tepsisi destenin altında");
            Assert.GreaterOrEqual(tray.size.x * 1000f, BoardLayout.PersonSizeMm.x, "Deste tepsisi fişi kaplar (Ek 5 · F3)");
            Assert.GreaterOrEqual(tray.size.y * 1000f, BoardLayout.PersonSizeMm.y, "Deste tepsisi fişi kaplar");
            Assert.AreSame(tray, One<BoardView3D>().DeckTray, "BoardView3D.deckTray");
            Assert.IsFalse(BoardLayout.Pocket("watch").Overlaps(BoardLayout.Bosta), "GÖZETİM BOŞTA'yla çakışmaz");
            Near(new Vector2(BoardLayout.HandLeftX, BoardLayout.Deck(false).y), Mm(model.Anchor("Bosta_HandLeft")), 0.5f, "Bosta_HandLeft");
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
            Assert.Less(hzf, BoardLayout.FaceZ - 0.14f, "kutu panodan ≈ 14 cm öne çıkık (Ek5-F9b: ön yüz z −0,1557)");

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
            foreach (var c in new Collider[] { hurda.Front, Reference<PersonFolderView>(view3D, "folder").Hit })
                CollectionAssert.DoesNotContain(statics, c, "kendi görünümü açıp kapar: " + c.name);
        }

        /// <summary>
        /// KOS aşama 8'den beri hurda kutusu panonun sağ alt köşesinde. Ek 4 · E3 11.11 (k4.md §4.11, K4-S9; adı tarihî): tasarımın zeytin cephane
        /// kutusu panonun önünde ve çerçeveden sağa taşar (hedef karede kutu 1460–1772 × 745–1038 px, çerçevenin dış kenarı 1746 px). Kutunun
        /// gövdesi, duvar levhası ve kapağı (Ek5-F9b: e5_k4_hurda, e5_k4_hurda_kapak) K4 kadrajında hedefin kutusunda ± 3 px; ön yüz hedefin ön
        /// yüzünde ± 3 px; bırakma hacmi ön yüzü kaplar; kadrajın içinde (alttan taşmaz); DEPO'nun altında, CAN +1 kâğıdının sağında. Eski
        /// galvaniz gövde "Pano ekleri"nden çıktı (bütün alt mesh'leri boş). Kapağın menteşesi gövdenin arka üst kenarında (HurdaLid ve
        /// PartDriver.pivotLocal), yarık çapası kapağın üstünde.
        /// </summary>
        [Test]
        public void SavedScene_HurdaBinInsideTheBoardFrame_AtK4()
        {
            var model = Model();
            var theme = SiginakTheme.Active;
            float N(string key) => theme.NumberOf(key, float.NaN);
            var boardMesh = model.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == "SM_Board_LOD0");
            // Çerçevenin sağ dikmesi: ön yüzde (FaceZ ± 1,5 mm) x > iç alanın sağı − 5 cm olan köşelerin en büyüğü dış kenardır
            var front = boardMesh.sharedMesh.vertices.Select(v => model.transform.InverseTransformPoint(boardMesh.transform.TransformPoint(v)))
                .Where(v => Mathf.Abs(v.z - BoardLayout.FaceZ) < 0.0015f && v.x > InnerRight - 0.05f).Select(v => Mathf.Round(v.x * 1000f) / 1000f).Distinct().OrderBy(x => x).ToArray();
            Assert.GreaterOrEqual(front.Length, 2, "çerçevenin iç ve dış kenarı");
            // Ek 4 · E4 8e (§15 cevap 8, ince profil): çerçevenin iç kenarı mantar alt mesh'inin (1) sağ kenarı; bant tasarımın ≈ 15 mm'si
            // (board.k4.frame.bandMm), iç alanın sağ kenarı profilin ≈ 1 mm altına girer. Eski SM_Board'da profil ≈ 23 mm, ≈ 9 mm idi (E3 11.1).
            var cork = boardMesh.sharedMesh.GetTriangles(1).Select(i => model.transform.InverseTransformPoint(boardMesh.transform.TransformPoint(boardMesh.sharedMesh.vertices[i]))).ToArray();
            float inner = cork.Max(v => v.x);
            Assert.AreEqual(BoardLayout.FaceZ, cork.Min(v => v.z), 0.0002f, "mantar baskı düzleminde");
            Assert.AreEqual(InnerRight - 0.001f, inner, 0.002f, "çerçevenin iç kenarı (iç alanın ≈ 1 mm solunda)");
            float outer = front[front.Length - 1];
            // Ek 5 · F9c: sağ bant hedef karede 1728–1746 px, 15,7 mm (board.k4.frame.bandMm[1])
            Assert.AreEqual(0.0157f, outer - inner, 0.0005f, "ince profil: sağ bant 15,7 mm");

            var inserts = model.GetComponentsInChildren<MeshFilter>(true).Single(f => f.sharedMesh != null && f.sharedMesh.name == Rev6Ek4RoomMeshes.K4InsertsMesh);
            for (int sm = 0; sm < inserts.sharedMesh.subMeshCount; sm++) Assert.AreEqual(0, inserts.sharedMesh.GetTriangles(sm).Length, "Pano ekleri alt mesh " + sm + " boş (eski galvaniz gövde dahil)");
            var box = model.GetComponentsInChildren<MeshFilter>(true).SingleOrDefault(f => f.sharedMesh != null && f.sharedMesh.name == Rev6Ek5BoardProps.ScrapMesh);
            Assert.IsNotNull(box, "hurda kutusu (e5_k4_hurda) modelde");
            Assert.AreEqual(Rev6Ek5BoardProps.ScrapSubMeshes, box.sharedMesh.subMeshCount, "kutu, duvar levhası, kalemlik");
            var lid = model.Part("HurdaLid");
            Assert.AreEqual(Rev6Ek5BoardProps.ScrapLidMesh, lid.GetComponent<MeshFilter>().sharedMesh.name, "kapak e5_k4_hurda_kapak");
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
                    // Kalemlik ve vidalar (gövdenin son alt mesh'i) kutunun solunda: hedefin kutusu onları saymaz
                    for (int sm = 0; sm < mesh.subMeshCount; sm++)
                    {
                        if (mf == box && sm == Rev6Ek5BoardProps.ScrapSubMeshes - 1) continue;
                        points.AddRange(mesh.GetTriangles(sm).Distinct().Select(i => m.MultiplyPoint3x4(mesh.vertices[i])));
                    }
                }
                var got = PxRect(points);
                var want = Rect.MinMaxRect(N("board.k4.hurda.boxPx[0]"), N("board.k4.hurda.boxPx[1]"), N("board.k4.hurda.boxPx[2]"), N("board.k4.hurda.boxPx[3]"));
                foreach (var (w, g, what) in new[] { (want.xMin, got.xMin, "sol"), (want.yMin, got.yMin, "üst"), (want.xMax, got.xMax, "sağ"), (want.yMax, got.yMax, "alt") })
                    Assert.AreEqual(w, g, 3f, "K4'te kutunun " + what + " kenarı hedefin kutusunda ± 3 px: " + got);
                var face = PxRect(new[] { new Vector3(x0, y0, zf), new Vector3(x1, y1, zf) });
                var wantFace = Rect.MinMaxRect(N("board.k4.hurda.frontPx[0]"), N("board.k4.hurda.frontPx[1]"), N("board.k4.hurda.frontPx[2]"), N("board.k4.hurda.frontPx[3]"));
                foreach (var (w, g, what) in new[] { (wantFace.xMin, face.xMin, "sol"), (wantFace.yMin, face.yMin, "üst"), (wantFace.xMax, face.xMax, "sağ"), (wantFace.yMax, face.yMax, "alt") })
                    Assert.AreEqual(w, g, 3f, "ön yüzün " + what + " kenarı hedefin ön yüzünde ± 3 px: " + face);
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
                // DEPO'nun altında, CAN +1 kâğıdının sağında (pano mm'si)
                var box2 = BoardLayout.Hurda;
                Assert.GreaterOrEqual(box2.yMin, BoardLayout.Depot.yMax, "kutu DEPO bandının altında");
                Assert.GreaterOrEqual(box2.xMin, BoardLayout.Pocket(PlanningBoardData.DevelopHp).xMax, "kutu CAN +1 kâğıdının sağında");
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
            foreach (var (field, part) in new[] { ("backSign", "BackSign"), ("hurdaLid", "HurdaLid"), ("lamp", "Lamp") })
                Assert.AreSame(model.Part(part), Reference<PartDriver>(view3D, field), field);
            Assert.AreSame(model.LightPoint("BoardLamp"), Reference<Light>(view3D, "boardLamp"));
            Assert.AreSame(model.Slot("TXT_Header").Text, Reference<TMP_Text>(view3D, "header"));
            Assert.IsFalse(model.Part("LockRod").gameObject.activeSelf, "kilit çubuğu hiç görünmez: pano kilitlenmez");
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

        /// <summary>Alt görünümler kendi nesnelerinde ve PLAN §1.2 / NOTES_W4 yerlerinde (işaret tuvali, konular, dosya, iş emri; KAYIPLAR yok).</summary>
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

            // 2026-11-24: EĞİTİM bölümü kaldırıldı (konu listesi sahnede yok); Ek 5 · F4: boş yuva yazıları da kalktı, yazı grubu boş kaldığı için silindi
            Assert.IsNull(presenter.transform.Find("Pano yazıları"), "konu listesi ve boş yuva yazıları kaldırıldı");

            var order = Reference<WorkOrderView>(view3D, "order");
            Assert.IsNull(order.GetComponent<BoardView3D>(), "WorkOrderView kendi nesnesinde (punto taraması istisnası)");
            // Ek5-F6: formun tek sabit yazısı başlıktır (İŞ EMRİ, modelin TXT_P_order'ı); yuvalar, damga koddan
            Assert.IsEmpty(order.GetComponentsInChildren<DeskLocText>(true), "formda sabit yazı yok");
            Assert.AreEqual("İŞ EMRİ", model.Slot("TXT_P_order").GetComponentInChildren<DeskLocText>(true).Source, "başlık");
            // Damga formun çocuğu, boş, koddan yazılır; tarif kartının yerinin çapası Order_Recipe
            var stamp = Reference<TMP_Text>(order, "stampText");
            Assert.IsTrue(stamp.transform.IsChildOf(order.transform), "damga formun çocuğu");
            Assert.IsEmpty(stamp.text, "damga boş kaydedilir");
            Assert.IsNull(stamp.GetComponent<DeskLocText>(), "damga dinamik (DeskLocText yok)");
            Assert.IsFalse(Reference<GameObject>(order, "stamp").activeSelf, "damga pasif");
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
            // Ek5-F10: kapağın yazısı dosya kapalıyken dil değişimini duymaz (model gizli); etiketin başlığı yine oyunun dilinde
            var language = DeskLoc.Instance.Lang;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.En);
                Assert.AreEqual("PERSONAL FILE", folder.HoverTitle, "etiketin başlığı EN");
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                Assert.AreEqual("KİŞİ DOSYASI", folder.HoverTitle, "etiketin başlığı TR");
            }
            finally { DeskLoc.Instance.SetLanguage(language); }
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
            // Ek5-F7: dört satır (KAYIT, KARAR, İZLER, USTALIK), beş konu için beş ustalık yeri
            foreach (var field in new[] { "labels", "values" })
            {
                var rows = References<TMP_Text>(paper, field);
                Assert.AreEqual(4, rows.Length, field);
                foreach (var row in rows) Assert.IsTrue(row != null && row.transform.IsChildOf(paper.transform), field + " kâğıdın çocuğu");
            }
            Assert.AreEqual(5, paper.Skills.Count, "beş ustalık");
            foreach (var skill in paper.Skills)
                Assert.IsTrue(skill.name.transform.IsChildOf(paper.transform) && skill.dot.transform.IsChildOf(paper.transform) && skill.boxes.transform.IsChildOf(paper.transform), "ustalık kâğıdın çocuğu");
            foreach (var field in new[] { "nameText", "jobText", "hintText", "stampText" })
                Assert.IsTrue(Reference<TMP_Text>(paper, field).transform.IsChildOf(paper.transform), field);
            Assert.IsTrue(paper.Photo.transform.IsChildOf(paper.transform), "fotoğraf kâğıdın çocuğu");
            Assert.IsTrue(paper.Portrait.transform.IsChildOf(paper.Photo.transform), "portre fotoğrafla açılıp kapanır");
            Assert.IsTrue(paper.StampText.transform.IsChildOf(paper.Stamp.transform), "sözcük damgayla açılıp kapanır");
            Assert.AreSame(Reference<PortraitLibrary>(view3D, "portraits"), Reference<PortraitLibrary>(paper, "portraits"), "portre kitaplığı panonunki");
            // Kapalı dosyanın tıklama alanı kâğıdın kendisi (Ek5-F7)
            var cover = Reference<Collider>(folder, "coverHit").bounds;
            Vector2 lo = BoardLayout.LocalToMm(model.transform.InverseTransformPoint(cover.min)), hi = BoardLayout.LocalToMm(model.transform.InverseTransformPoint(cover.max));
            Assert.Less(Vector2.Distance(new Vector2(BoardLayout.Folder.xMin, BoardLayout.Folder.yMax), lo), 0.5f, "tıklama alanının sol altı");
            Assert.Less(Vector2.Distance(new Vector2(BoardLayout.Folder.xMax, BoardLayout.Folder.yMin), hi), 0.5f, "tıklama alanının sağ üstü");

            // Ek5-F10 (Ek5-S1): KAYIPLAR panoda yok (kayıp yalnız operasyon raporunda); eski yerinde CAN +1 kâğıdı var
            Assert.IsFalse(view3D.transform.parent.GetComponentsInChildren<Transform>(true).Any(t => t.name.Contains("KAYIPLAR")), "Planning board/KAYIPLAR sahneden silindi");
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
                // GÖZETİM plakası kapalı kaydedilir (görünüm çalışma anında açar); EĞİTİM'inki silindi (Rev6 A3 · K4); kayıt 28: TEKNİSYEN, EMP ve
                // ANALİST başlıkları kapalı (Rev3Model yuvaları duruyor, BASKIN KADROSU bandı onların yerinde); ötekiler etkin
                bool off = key == "gozet" || key == "tek" || key == "emp" || key == "ana";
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
        /// açar). Ek 5 · F5 (kaynak/three/k4v8.js GÖZETİM): PAFTA çipi yerine üç kutu (21 × 21 px, adım 28, ilki 1189; 304) ve 13 × 13 px dolguları;
        /// dolgular sahnede kapalı, hangisinin açılacağını <see cref="BoardTopRowView"/> anlık görüntüden okur (Ek5-V261). Yazı yok.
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

            var pocket = BoardLayout.Pocket("watch");
            Vector2 Mm(Vector3 world) => BoardLayout.LocalToMm(model.transform.InverseTransformPoint(world));
            // Ek 5 · F2: bant cebin üstünde (20,7 mm yukarıda başlar, 26,5 mm boyunda), yazı bandın üstünde
            var strip = new Rect(pocket.x - 2.65f, pocket.y - 23f, 194.3f, 26.5f);
            Assert.IsTrue(strip.Contains(Mm(model.Slot("TXT_P_gozet").transform.position)), "plaka GÖZETİM bandında");

            var band = parts.Single(p => p.name == "Gözetim bandı");
            Assert.IsTrue(band.transform.IsChildOf(model.transform), "bant modelin Body'sinde");
            Assert.IsNull(band.GetComponent<MeshRenderer>(), "PAFTA çipi kalktı (Ek 5 · F5); cep, bant ve kutular çocukları, kapalı bayrakta birlikte gizlenirler");
            Assert.IsEmpty(band.GetComponentsInChildren<TMP_Text>(true), "kutular yazısız");
            Rect Box(MeshFilter f)
            {
                var bounds = f.sharedMesh.bounds;
                var min = Mm(f.transform.TransformPoint(new Vector3(bounds.min.x, bounds.max.y, bounds.center.z)));
                var max = Mm(f.transform.TransformPoint(new Vector3(bounds.max.x, bounds.min.y, bounds.center.z)));
                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
            void Same(Rect want, Rect got, string what)
            {
                Assert.AreEqual(want.xMin, got.xMin, 0.6f, what + " sol");
                Assert.AreEqual(want.xMax, got.xMax, 0.6f, what + " sağ");
                Assert.AreEqual(want.yMin, got.yMin, 0.6f, what + " üst");
                Assert.AreEqual(want.yMax, got.yMax, 0.6f, what + " alt");
            }
            Same(pocket, Box(band.transform.Find("Cep · gozet").GetComponent<MeshFilter>()), "cep");
            Same(strip, Box(band.transform.Find("Bant · gozet/Kâğıt").GetComponent<MeshFilter>()), "bant kâğıdı");

            Rect Px(Rect mm) => new Rect(BoardLayout.MmToPx(mm.min), mm.size * BoardLayout.PxPerMm);
            void Edges(Rect want, MeshFilter f, string what)
            {
                var got = Px(Box(f));
                foreach (var (side, a, b) in new[] { ("sol", want.xMin, got.xMin), ("sağ", want.xMax, got.xMax), ("üst", want.yMin, got.yMin), ("alt", want.yMax, got.yMax) })
                    Assert.AreEqual(a, b, 0.2f, what + " " + side + " px");
                bool edge = what == "kenarı";
                Assert.AreEqual(edge ? "e5_k4_saydam" : "e5_k4_gozetim", f.GetComponent<MeshRenderer>().sharedMaterial.name, what);
                Assert.AreEqual(!edge, f.GetComponent<BoardPaper>() != null, what + ": çizginin ve dolgunun ışığı panodaki yerinden");
            }
            // Tuvalin strokeRect'i: 21 × 21 px kutu, adım 28; kalınlık 1,8: çizginin tam pikseli ışıklı mesh'te, iki yanındaki yarım pikseller ayrı
            // mesh'te. Dolgu fillRect(1193 + 28k, 308, 13, 13)
            Edges(Rect.MinMaxRect(1189, 304, 1266, 325), band.transform.Find("Kutular").GetComponent<MeshFilter>(), "üç kutu");
            Edges(Rect.MinMaxRect(1188, 303, 1267, 326), band.transform.Find("Kutuların kenarı").GetComponent<MeshFilter>(), "kenarı");
            var fills = References<GameObject>(Reference<BoardTopRowView>(view, "topRow"), "watchFills");
            Assert.AreEqual(3, fills.Length, "üç kanat, üç dolgu");
            for (int k = 0; k < fills.Length; k++)
            {
                Assert.IsTrue(fills[k].transform.IsChildOf(band.transform), "dolgu GÖZETİM'le birlikte görünür");
                Assert.IsFalse(fills[k].activeSelf, "dolgu sahnede kapalı");
                Edges(new Rect(1193 + 28 * k, 308, 13, 13), fills[k].GetComponent<MeshFilter>(), k + ". dolgu");
            }
            Assert.Less(BoardLayout.MmToPx(BoardLayout.CardCentre("watch") + BoardLayout.PersonSizeMm / 2).y, 303.6f, "kutular kişi fişinin altında");
        }

        /// <summary>
        /// Ek 5 · F5 (PROMPT §2.4): kapalı deste sahnede kurulu: üç arka yüz (üstteki 903; 168, her alttaki 3 px sağ-aşağı, 0,15 mm arkada), üst kâğıtta
        /// çerçeve, sayı, iğne ve kapalı kaydedilen seçim çerçevesi. Kökü kapalı kaydedilir (n = 0'da cep boş).
        /// </summary>
        [Test]
        public void SavedScene_ClosedDeck_IsThreeBackSheets()
        {
            var model = Model();
            var deck = One<BostaDeckView>();
            Assert.IsNotNull(deck.Backs);
            Assert.IsFalse(deck.Backs.activeSelf, "boş cep kaydedilir");
            Assert.IsTrue(deck.TopSheet.IsChildOf(deck.Backs.transform) && deck.Digit.transform.IsChildOf(deck.TopSheet) && deck.SelectedFrame.transform.IsChildOf(deck.TopSheet));
            Assert.IsFalse(deck.SelectedFrame.activeSelf, "seçim çerçevesi kapalı kaydedilir");
            Assert.IsEmpty(deck.Digit.text, "sayı koddan");
            Assert.IsNotNull(deck.Digit.GetComponent<BoardInk>());
            var sheets = deck.Backs.GetComponentsInChildren<BoardPaper>(true).Where(p => p.name == "Kâğıt").OrderBy(p => model.transform.InverseTransformPoint(p.transform.position).z).ToList();
            Assert.AreEqual(BoardLayout.DeckSheets, sheets.Count, "üç kâğıt");
            for (int i = 0; i < sheets.Count; i++)
            {
                var at = model.transform.InverseTransformPoint(sheets[i].transform.position);
                var px = BoardLayout.MmToPx(BoardLayout.LocalToMm(at));
                Assert.AreEqual(1003 + 3 * i, px.x, 0.2f, i + ". kâğıdın ortası x px");
                Assert.AreEqual(226 + 3 * i, px.y, 0.2f, i + ". kâğıdın ortası y px");
                Assert.AreEqual(0.5f - 0.15f * i, (BoardLayout.FaceZ - at.z) * 1000f, 1e-3f, i + ". kâğıdın derinliği mm (Ek5-V248)");
                Assert.AreEqual(i == 0 ? "e5_k4_deste" : "e5_k4_deste_alt", sheets[i].GetComponent<MeshRenderer>().sharedMaterial.name);
            }
        }

        static bool Inside(Rect outer, Rect inner) =>
            inner.xMin >= outer.xMin - 0.01f && inner.xMax <= outer.xMax + 0.01f && inner.yMin >= outer.yMin - 0.01f && inner.yMax <= outer.yMax + 0.01f;

        /// <summary>
        /// TXT_S_* gizli. Ek 5 · F4 (PROMPT §2.2; kaynak/three/k4v8.js slipEmpty()): kadro ceplerinde üç boş kit yuvası (kayıt 28: her biri herhangi bir
        /// eşya), yazısız kesik çerçeve, kit kâğıtlarının satırlarında (<see cref="KitPaperLayout.Stack"/>); öbür ceplerde hiç yok. Dolu yuvayı kâğıdı
        /// örter. Eski şerit yazıları, sekme harfleri ve boş yuva mesh'i kalktı.
        /// </summary>
        [Test]
        public void SavedScene_FieldPocketsHaveThreeEmptyKitFrames()
        {
            var model = Model();
            foreach (var name in HiddenSlots) Assert.IsFalse(model.Slot(name).gameObject.activeSelf, name + " gizli");
            Assert.IsNull(model.Slot("TXT_S_egit"), "EĞİTİM şerit yuvası silindi");
            Assert.IsNull(model.Slot("TXT_Topics"), "konu satırları silindi");
            foreach (var t in presenter.GetComponentsInChildren<Transform>(true))
                Assert.IsFalse(t.name.StartsWith("Şerit · ") || t.name.StartsWith("Sekme harfi · ") || t.name == "Boş yuvalar", t.name + " kalktı");

            var top = Reference<BoardTopRowView>(One<BoardView3D>(), "topRow");
            var frames = References<MeshFilter>(top, "emptySlots");
            CollectionAssert.AreEqual(new[] { "tek · 1", "tek · 2", "tek · 3", "emp · 1", "emp · 2", "emp · 3", "ana · 1", "ana · 2", "ana · 3" },
                frames.Select(f => f.name).ToArray(), "cep sırasıyla üç satır");
            Mesh normal = Reference<Mesh>(top, "emptyMesh"), low = Reference<Mesh>(top, "emptyLowMesh");
            var rows = new KitRow[KitPaperLayout.MaxRows];
            float px = BoardLayout.PxPerMm;
            for (int i = 0; i < frames.Length; i++)
            {
                string job = BoardLayout.Jobs[i / KitPaperLayout.MaxRows];
                KitPaperLayout.Stack(job, KitPaperLayout.RowCount(job, 0), 0, rows);
                var want = BoardLayout.CardCentre(job) + new Vector2(0, rows[i % KitPaperLayout.MaxRows].CentrePx / px);
                var at = model.transform.InverseTransformPoint(frames[i].transform.position);
                Assert.Less(Vector2.Distance(want, BoardLayout.LocalToMm(at)), 0.05f, frames[i].name + ": yeri " + BoardLayout.LocalToMm(at));
                Assert.AreEqual(BoardLayout.FaceZ - SiginakTheme.Active.Number("board.k4v8.liftMm.tint") / 1000f, at.z, 1e-5f, frames[i].name + ": mantarın hemen önünde, kâğıtların arkasında");
                Assert.AreSame(normal, frames[i].sharedMesh, frames[i].name);
                Assert.AreSame(Rev6Ek5BoardParts.EmptySlotMaterial, frames[i].GetComponent<MeshRenderer>().sharedMaterial, frames[i].name + ": saydam katman");
                Assert.IsTrue(frames[i].gameObject.activeInHierarchy && frames[i].GetComponent<Collider>() == null, frames[i].name + ": açık, ışın yakalamaz");
            }
            foreach (var (mesh, h) in new[] { (normal, 26f), (low, 22f) })
            {
                Assert.AreEqual(200f, mesh.bounds.size.x * 1000f * px, 0.01f, mesh.name);
                Assert.AreEqual(h, mesh.bounds.size.y * 1000f * px, 0.01f, mesh.name);
                // Saydam parçalar üst üste binmez ve arada boşluk kalmaz: alanların toplamı yuvanın alanı; kesiklerin payı 5 / 9. Ek5-F12a: 1,6 px'lik çizgi
                // iki tam piksel satırına 0,8 payla çizilir (tuvalin kenar yumuşatması); alan × pay tasarımın 1,6 px'i
                const float share = 1.6f / 2;
                var v = mesh.vertices; var c = mesh.colors; var tri = mesh.triangles;
                float all = 0, ink = 0, dark = c.Max(q => q.a);
                for (int k = 0; k < tri.Length; k += 3)
                {
                    float a = Vector3.Cross(v[tri[k + 1]] - v[tri[k]], v[tri[k + 2]] - v[tri[k]]).magnitude / 2 * 1e6f * px * px;
                    all += a;
                    if (c[tri[k]].a > dark - 0.01f) ink += a;
                }
                Assert.AreEqual(200 * h, all, 0.5f, mesh.name + ": katmanlar kesişmez");
                Assert.AreEqual(2 * (198 + h - 2) * 1.6f * 5 / 9, ink * share, 12f, mesh.name + ": kesik çizginin alanı × payı");
                float fill = SiginakTheme.Active.ColorOf("board.k4v8.kit.empty.fill").a, stroke = SiginakTheme.Active.ColorOf("board.k4v8.kit.empty.ink").a;
                Assert.AreEqual(1 - (1 - fill) * (1 - stroke * share), dark, 0.01f, mesh.name + ": kesiğin örtüsü (dolgu üstünde çizgi × pay)");
            }
        }

        /// <summary>Kayıt 28: kadro cebinin üç boş çerçevesi tam boy kâğıtların yerinde (26 px, y 292 / 321 / 350); üstündeki fişin ya da kit kâğıdının
        /// gölgesi yalnız o kâğıt varken çerçeveye düşer.</summary>
        [Test]
        public void EmptyFrames_FollowTheThreePaperStack()
        {
            var top = Reference<BoardTopRowView>(One<BoardView3D>(), "topRow");
            var rows = new KitRow[KitPaperLayout.MaxRows];
            var above = new MaterialPropertyBlock();
            MeshFilter first = top.EmptySlots[6], second = top.EmptySlots[7], third = top.EmptySlots[8];
            void Place(int count, bool person, int filled)
            {
                KitPaperLayout.Stack("ana", count, 0, rows);
                top.PlaceEmptySlots("ana", rows, person, filled);
            }
            float TopPx(MeshFilter f) => BoardLayout.MmToPx(BoardLayout.LocalToMm(Model().transform.InverseTransformPoint(f.transform.position))).y - f.sharedMesh.bounds.size.y * 500f * BoardLayout.PxPerMm;
            bool Shaded(MeshFilter f) { f.GetComponent<MeshRenderer>().GetPropertyBlock(above); return above.GetVector("_Above").z > 0.5f; }
            try
            {
                Place(3, true, 0);
                Assert.AreEqual(292f, TopPx(first), 0.15f, "ilk çerçeve");
                Assert.AreEqual(321f, TopPx(second), 0.15f, "ikinci çerçeve");
                Assert.AreEqual(350f, TopPx(third), 0.15f, "üçüncü çerçeve");
                foreach (var f in new[] { first, second, third }) Assert.AreSame(Reference<Mesh>(top, "emptyMesh"), f.sharedMesh, f.name + ": 26 px çerçeve");
                Assert.IsTrue(Shaded(first) && !Shaded(second) && !Shaded(third), "fişin gölgesi ilk çerçeveye düşer; üstünde kâğıt yokken gölge yok");
                Place(3, true, 1);
                Assert.IsTrue(Shaded(second) && !Shaded(third), "ilk kâğıdın gölgesi ikinci çerçeveye düşer");
                Place(3, true, 3);
                Assert.IsTrue(Shaded(third), "ikinci kâğıdın gölgesi üçüncü çerçeveye düşer");
            }
            finally
            {
                Place(3, false, 0);
                foreach (var f in new[] { first, second, third }) f.GetComponent<MeshRenderer>().SetPropertyBlock(null);
            }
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
            // Ek 5 · F9b: kanca pozu board.k4.book.hook (kapak karşıdan dik durur, ön yüzü hedefin (201,6–386,2; 627,9–883,6) px'i), ölçek recipeBook.hookScale
            Assert.Less(Vector3.Distance(RecipeBookView.ClosedPoseLocal.position, local), 1e-4f, "kanca pozu (board.k4.book.hook)");
            var tilt = Quaternion.Inverse(model.transform.rotation) * book.transform.rotation;
            Assert.Less(Quaternion.Angle(Quaternion.identity, tilt), 0.05f, "eğimsiz (Ek5-F9b; eskiden x −4°)");
            float hookScale = SiginakTheme.Active.NumberOf("recipeBook.hookScale", float.NaN);
            Assert.AreEqual(1.493f, hookScale, 1e-4f, "recipeBook.hookScale 1,493 (Ek5-F9b)");
            Assert.Less(Vector3.Distance(Vector3.one * hookScale, book.transform.localScale), 1e-4f, "kancada kök × 1,493");
            var coverText = book.Slot("TXT_Cover").Text;
            Assert.AreEqual("TARİF DEFTERİ", coverText.GetComponent<DeskLocText>().Source);
            Assert.AreEqual(TextWrappingModes.Normal, coverText.textWrappingMode, "TARİF / DEFTERİ iki satır");
            Assert.IsFalse(coverText.enableAutoSizing);
            var coverLine = coverText.transform.parent.GetComponentsInChildren<TextMeshPro>(true)
                .SingleOrDefault(t => t.TryGetComponent<DeskLocText>(out var l) && l.Source == "KYGA · 07");
            Assert.IsNotNull(coverLine, "kapakta KYGA · 07 (DeskLocText)");

            // Kapak ve yaprak parçaları manifestle aynı (D §1.1); kayıt 28 (21 Aralık 2026): sahnedeki kapağın menteşesi sırtın ortasında
            // (pivot z −0,15 mm, içerik 8,85 mm geride) ve açık ucu −180°: açık defterde iki sayfa aynı düzlemde, aynı boyda görünür
            var cover = book.Part("Cover");
            var leaf = book.Part("Leaf");
            Assert.AreEqual(-0.00015f, cover.PivotLocal.z, 1e-6f, "kapağın menteşesi sırtın ortasında");
            foreach (var (part, to) in new[] { (cover, -180f), (leaf, -176f) })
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
            Assert.AreEqual(Rev6Ek4RoomMeshes.K4BookBodyMesh, body.GetComponent<MeshFilter>().sharedMesh.name, "ipsiz gövde (ip panoda, e5_k4_defter_ip)");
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
            // Ek 4 · E4 7c: sayfalar oda kopyalarında (e4_tarif_sayfa_L/R; Rev3 Recipe page L/R.mat değişmez, bkz. Rev6K4SceneTests.RecipeBook_PagesUseRoomCopies)
            string pageL = Rev6Ek4RoomMaterials.Dir + "/e4_tarif_sayfa_L.mat", pageR = Rev6Ek4RoomMaterials.Dir + "/e4_tarif_sayfa_R.mat";
            Assert.AreEqual(pageL, AssetDatabase.GetAssetPath(coverMats[2]), "Cover yuva 2 (sol sayfa)");
            Assert.AreEqual(pageR, AssetDatabase.GetAssetPath(bodyMats[2]), "Body yuva 2 (sağ sayfa)");
            foreach (var (page, path) in new[] { (leafFront, pageR), (leafBack, pageL) })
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
                Reference<TMP_Text>(view3D, "header"), Reference<TMP_Text>(view3D, "hurdaLine2"),
                Reference<TMP_Text>(Reference<PersonFolderView>(view3D, "folder"), "coverLine"),
                // Aşama 5: damga koddan yazılır
                Reference<TMP_Text>(Reference<WorkOrderView>(view3D, "order"), "stampText"),
                // Aşama 6: dosya etiketi koddan (FileTagView)
                Reference<TMP_Text>(Reference<FileTagView>(Reference<PersonFolderView>(view3D, "folder"), "fileTag"), "label"),
            };
            dynamic.AddRange(References<TMP_Text>(Reference<StoreView>(view3D, "store"), "counts"));
            // Ek 4 · E3 11a, Ek 5 · F2, F5: bantların sayıları (BoardTopRowView) ve destenin sayısı (BostaDeckView) koddan
            var top = Reference<BoardTopRowView>(view3D, "topRow");
            foreach (var f in new[] { "squadCount", "craftCount", "cookCount" }) dynamic.Add(Reference<TMP_Text>(top, f));
            dynamic.Add(One<BostaDeckView>().Digit);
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
            // İki gelişim kâğıdı (HAREKET, CAN), her biri bütün alanlarıyla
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
