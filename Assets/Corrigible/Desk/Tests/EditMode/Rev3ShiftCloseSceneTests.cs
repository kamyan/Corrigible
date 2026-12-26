using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game;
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
    /// Revizyon 3 · Aşama 4 (R19 vardiya kapanışı) kaydedilmiş <c>DeskGame</c>: tek seferlik sahne script'inin (PLAN §2.2) kurduğu
    /// bağlar ve ölçüler. Plakanın iki satırı TR/EN sığar (E6), fiş yolu teleks daktilosunun çapalarından (E16, Karar D12-B;
    /// teleks modeli değişimi: fiş ağzı kalktı), kapanış odadaki şaltere ve modelin parçalarına bağlı (E17), EVRAK hedef ışığı (E18),
    /// K6 ve K1 kadrajları (E19), token ↔ tablo ↔ kod metinleri (E7), çalışma kodunda ada göre arama yok (E20), kolun sesi (D10). Rev6 K6:
    /// elde ekran kâğıdı (<see cref="HeldSlipOverlay"/>), EVRAK kesik çerçevesi (<see cref="EvrakDropFrame"/>) ve EVRAK lambası; ekran kâğıdı
    /// K6'da şalteri, tepsiyi ve plakayı örtmez. Sahne açıkken (kullanıcının sahnesi) sahne testleri atlanır; sahne kaydedilmeden kapatılır.
    /// </summary>
    public sealed class Rev3ShiftCloseSceneTests
    {
        const string Path = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        const string StringsPath = "Assets/Corrigible/Resources/Localization/strings.txt";
        const string SlipViewPath = "Assets/Corrigible/Desk/Prefabs/Siginak/HandoverSlipView.prefab";
        const string HeldFacePath = "Assets/Corrigible/Desk/Prefabs/Siginak/HeldSlipFace.prefab";
        const string AmberOffPath = "Assets/Corrigible/Desk/Art/Rev3/Materials/jewelAmberOff.mat", AmberOnPath = "Assets/Corrigible/Desk/Art/Rev3/Materials/jewelAmberOn.mat";
        const string SoundBankPath = "Assets/Corrigible/Settings/SoundBank.asset";
        /// <summary>CP-Bold SDF: punto birimi başına büyük harf (16 mm ↔ 0,27169812; D §2).</summary>
        const float CapMmToFontSize = 0.27169812f / 16f;
        /// <summary>Pirinç plakanın model yereli y aralığı (OBJ; D §1.1).</summary>
        const float BrassMinY = 0.0449f, BrassMaxY = 0.0770f;

        /// <summary>PLAN §4 plaka metinlerinin İngilizcesi: tabloda henüz yoksa ölçüm bunlarla yapılır (tablo denetimi E7'de).</summary>
        static readonly Dictionary<string, string> PlateEnglish = new Dictionary<string, string>
        {
            { "kapağı kaldır", "lift the cover" }, { "kolu indir", "pull the lever" }, { "fişi EVRAK’a koy", "file the slip in PAPERS" },
            { "fiş basılamadı", "slip not printed" }, { "baskın sürüyor", "raid in progress" }, { "harekât bitti", "campaign over" },
            { "belge açık", "document open" }, { "rapor açık", "report open" }, { "plan düzeltilmeli", "plan needs fixing" },
        };

        Scene scene, previous;
        GameObject[] roots;
        bool userScene, opened;

        [OneTimeSetUp]
        public void Prepare()
        {
            var existing = SceneManager.GetSceneByPath(Path);
            userScene = existing.IsValid() && existing.isLoaded;
            previous = SceneManager.GetActiveScene();
        }

        [OneTimeTearDown]
        public void CloseSavedSceneWithoutSaving()
        {
            if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }

        /// <summary>Kaydedilmiş sahneyi bir kez ekleyerek açar (PlanningBoardSceneTests kalıbı); kullanıcının açık sahnesine dokunmaz.</summary>
        void RequireScene()
        {
            if (userScene) Assert.Ignore("Sahne doğrulaması boş sahne açıkken çalıştırılmalı; kullanıcının açık sahnesine dokunulmadı.");
            if (opened) return;
            scene = EditorSceneManager.OpenScene(Path, OpenSceneMode.Additive);
            roots = scene.GetRootGameObjects();
            opened = true;
        }

        // ================================================================== E6 · plakanın iki satırı

        /// <summary>
        /// E6: 1. satır (VARDİYAYI BİTİR, CP-Bold 11,5 mm) ve 2. satır (CP-Bold 6,4 mm; dinamik, DeskLocText yok) otomatik puntosuz ve
        /// sarmasız; 2. satırın her durum ve her kilit nedeni metni TR ve EN'de 236 mm yuvaya tek satır sığar, çizilen sınırı pirinç
        /// plakanın içinde (model y 0,0449..0,0770) ve 1. satırla çakışmaz (C §9 #9).
        /// </summary>
        [Test]
        public void Plate_TwoLines_FitTrEn_NoAutoSize()
        {
            RequireScene();
            var theme = Theme();
            var desk = DeskTheme.Active;
            Assert.IsNotNull(desk, "DeskTheme");
            var sw = RoomSwitch();
            var model = ModelUnder(sw.transform, "ShiftSwitch");
            var line1 = model.Slot("TXT_Plate").Text;
            var plate = Reference<ShiftPlate>(sw, "plate");
            var line2 = Reference<TMP_Text>(plate, "line2");
            var problems = new List<string>();

            var loc1 = line1.GetComponent<DeskLocText>();
            if (loc1 == null || loc1.Source != theme.Text("shiftClose.plate.line1.tr"))
                problems.Add("TXT_Plate: DeskLocText kaynağı '" + (loc1 != null ? loc1.Source : "(yok)") + "' ≠ token shiftClose.plate.line1.tr");
            CheckStyle(line1, "TXT_Plate", desk.Font(DeskFont.CpBold), theme.NumberOf("shiftClose.plate.line1.capMm", 11.5f) * CapMmToFontSize, problems);
            if (line2.name != "TXT_Plate2") problems.Add("ShiftPlate.line2 '" + line2.name + "' (TXT_Plate2 bekleniyordu)");
            if (!line2.transform.IsChildOf(model.transform)) problems.Add("TXT_Plate2 ShiftSwitch modelinin içinde değil");
            if (line2.GetComponent<DeskLocText>() != null) problems.Add("TXT_Plate2: dinamik yazıda DeskLocText var");
            CheckStyle(line2, "TXT_Plate2", desk.Font(DeskFont.CpBold), theme.NumberOf("shiftClose.plate.line2CapMm", 6.4f) * CapMmToFontSize, problems);
            float slot = line2.rectTransform.rect.width;
            Assert.AreEqual(0.236f, slot, 1e-4f, "plaka yuvasının genişliği (manifest 236 mm)");

            var en = Loc.ParseTable(File.ReadAllText(StringsPath)).TryGetValue(Loc.English, out var table) ? new Dictionary<string, string>(table) : new Dictionary<string, string>();
            foreach (var kv in PlateEnglish) if (!en.ContainsKey(kv.Key)) en[kv.Key] = kv.Value;

            string text1 = line1.text, text2 = line2.text;
            bool wasEnglish = DeskLoc.Instance.Lang == DeskLang.En;
            int measured = 0;
            float minGap = float.MaxValue;
            try
            {
                foreach (var lang in new[] { Loc.Turkish, Loc.English })
                {
                    Loc.SetLanguage(lang, lang == Loc.English ? en : null);
                    line1.text = theme.Text(lang == Loc.English ? "shiftClose.plate.line1.en" : "shiftClose.plate.line1.tr");
                    line1.ForceMeshUpdate(true, true);
                    var b1 = line1.textBounds;
                    if (line1.textInfo.lineCount != 1 || b1.size.x > line1.rectTransform.rect.width * 1.001f)
                        problems.Add($"{lang} 1. satır '{line1.text}' {b1.size.x * 1000:0.0} mm, {line1.textInfo.lineCount} satır");
                    var ink1 = Ink(line1);
                    float line1Bottom = ink1.Min(p => p.y);
                    CheckOnBrass(line1, ink1, model.transform, lang + " 1. satır", problems);

                    foreach (var text in Line2Texts())
                    {
                        line2.text = text;
                        line2.ForceMeshUpdate(true, true);
                        var b = line2.textBounds;
                        measured++;
                        if (line2.textInfo.lineCount != 1 || b.size.x > slot * 1.001f)
                            problems.Add($"{lang} 2. satır '{text}' {b.size.x * 1000:0.0} mm > {slot * 1000:0} mm ya da {line2.textInfo.lineCount} satır");
                        var ink = Ink(line2);
                        CheckOnBrass(line2, ink, model.transform, lang + " 2. satır '" + text + "'", problems);
                        float top = ink.Select(p => line1.transform.InverseTransformPoint(line2.transform.TransformPoint(p)).y).Max();
                        minGap = Mathf.Min(minGap, line1Bottom - top);
                        if (top > line1Bottom + 1e-5f)
                            problems.Add($"{lang} 2. satır '{text}' 1. satırla çakışıyor: üst {top * 1000:0.00} mm > 1. satırın altı {line1Bottom * 1000:0.00} mm (plaka yereli)");
                    }
                }
            }
            finally
            {
                Loc.SetLanguage(Loc.Turkish);
                if (wasEnglish) DeskLoc.Instance.SetLanguage(DeskLang.En);
                line1.text = text1;
                line2.text = text2;
                line1.ForceMeshUpdate(true, true);
                line2.ForceMeshUpdate(true, true);
            }
            Assert.AreEqual(2 * 9, measured, "dört durum + beş kilit nedeni, iki dil");
            TestContext.WriteLine($"1. ve 2. satır arasında en dar boşluk {minGap * 1000:0.00} mm (mürekkep sınırı)");
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        /// <summary>2. satırın o anki dilde üretilebilen bütün metinleri: dört durum (Locked hariç) ve <c>LockReason</c>'ın beş nedeni.</summary>
        static IEnumerable<string> Line2Texts()
        {
            yield return ShiftPlate.TextFor(ShiftPhase.Ready, null);
            yield return ShiftPlate.TextFor(ShiftPhase.CoverUp, null);
            yield return ShiftPlate.TextFor(ShiftPhase.Waiting, null);
            yield return ShiftPlate.TextFor(ShiftPhase.Rejecting, null);
            yield return SiginakShiftClose.LockReason(true, false, false, false, false, null).plate;
            yield return SiginakShiftClose.LockReason(false, true, false, false, false, null).plate;
            yield return SiginakShiftClose.LockReason(false, false, true, false, false, null).plate;
            yield return SiginakShiftClose.LockReason(false, false, false, true, false, null).plate;
            yield return SiginakShiftClose.LockReason(false, false, false, false, false, "plan").plate;
        }

        /// <summary>
        /// Görünür karakterlerin çizilen (mürekkep) sınırı, metnin yerelinde dört köşe: x <c>textBounds</c>'tan, y her karakterin
        /// dörtgeninin ortası ± glifinin yarı yüksekliği (SDF dolgusu sayılmaz; <c>textBounds</c> dolguyu da kapsar).
        /// </summary>
        static Vector3[] Ink(TMP_Text t)
        {
            float bottom = float.MaxValue, top = float.MinValue;
            var info = t.textInfo;
            for (int i = 0; i < info.characterCount; i++)
            {
                var ch = info.characterInfo[i];
                if (!ch.isVisible) continue;
                float mid = (ch.topLeft.y + ch.bottomLeft.y) * 0.5f;
                float half = (ch.topLeft.y - ch.bottomLeft.y) * 0.5f;
                if (ch.textElement != null && ch.textElement.glyph != null)
                    half = Mathf.Min(half, ch.textElement.glyph.metrics.height * ch.scale * 0.5f);
                bottom = Mathf.Min(bottom, mid - half);
                top = Mathf.Max(top, mid + half);
            }
            var b = t.textBounds;
            if (bottom > top) { bottom = b.min.y; top = b.max.y; }
            return new[] { new Vector3(b.min.x, bottom, 0), new Vector3(b.max.x, bottom, 0), new Vector3(b.min.x, top, 0), new Vector3(b.max.x, top, 0) };
        }

        static void CheckOnBrass(TMP_Text t, IEnumerable<Vector3> corners, Transform model, string what, List<string> problems)
        {
            foreach (var p in corners)
            {
                float y = model.InverseTransformPoint(t.transform.TransformPoint(p)).y;
                if (y < BrassMinY - 1e-5f || y > BrassMaxY + 1e-5f)
                {
                    problems.Add($"{what}: çizilen sınır pirinç plakanın dışında (model y {y * 1000:0.0} mm; plaka {BrassMinY * 1000:0.0}..{BrassMaxY * 1000:0.0})");
                    return;
                }
            }
        }

        static void CheckStyle(TMP_Text t, string what, TMP_FontAsset font, float size, List<string> problems)
        {
            if (font != null && t.font != font) problems.Add($"{what}: font {(t.font != null ? t.font.name : "(yok)")} ≠ {font.name}");
            if (Mathf.Abs(t.fontSize - size) > 2e-4f) problems.Add($"{what}: punto {t.fontSize:0.0000} ≠ {size:0.0000}");
            if (t.enableAutoSizing) problems.Add(what + ": otomatik punto açık (punto küçülmez)");
            if (t.textWrappingMode != TextWrappingModes.NoWrap) problems.Add(what + ": sarıyor (tek satır olmalı)");
        }

        // ================================================================== E16 · fiş yolu

        /// <summary>
        /// E16 (teleks modeli değişimi): fişin başı ve ucu teleks daktilosunun <c>Slip feed/SlipStart</c> ve <c>SlipExit</c> çapaları
        /// (Teleprinter yereli ±0,5 mm, token <c>shiftClose.slip.typewriterLocal*</c>; ikisi de 10° arkaya yaslanmış), aralarındaki yol
        /// 200 mm; Karar D12-B ile çıkış 40 mm içeriden başlar, yol 260 mm. Dil pozu silindirde: merkez çıkıştan 20 mm yukarıda
        /// (<c>tongueOffsetMm</c>), dönüş çapanınki; fiş orada pasif kaydedilir. Tek kâğıt akışı: fişin dil pozu teleks kâğıdının
        /// dinlenme pozuyla örtüşür (merkez ±3 mm, düzlem ±1°, aynı x aralığı ±2 mm); besleme başında fişin üst kenarı yazım çizgisinin
        /// altında (görünmez).
        /// </summary>
        [Test]
        public void SlipPath_UsesTypewriterAnchors()
        {
            RequireScene();
            var theme = Theme();
            var printer = One<Teleprinter>();
            var paper = One<ShiftReceiptPaper>();
            var machine = One<ShiftReceiptMachine>();
            var start = Reference<Transform>(paper, "start");
            var exit = Reference<Transform>(paper, "output");
            Assert.AreEqual("SlipStart", start.name);
            Assert.AreEqual("SlipExit", exit.name);
            Assert.AreEqual("Slip feed", exit.parent.name);
            Assert.AreSame(exit.parent, start.parent);
            Assert.AreSame(printer.transform, exit.parent.parent, "çapalar teleks daktilosunun (Teleprinter) altında");
            Assert.AreSame(exit, Reference<Transform>(machine, "output"));

            var tp = printer.transform;
            AssertNear(theme.Vector("shiftClose.slip.typewriterLocalStart"), tp.InverseTransformPoint(start.position), 0.0005f, "SlipStart daktilo yereli");
            AssertNear(theme.Vector("shiftClose.slip.typewriterLocalExit"), tp.InverseTransformPoint(exit.position), 0.0005f, "SlipExit daktilo yereli");
            var tilt = Quaternion.Euler(theme.Vector("shiftClose.slip.typewriterLocalEuler"));
            foreach (var anchor in new[] { start, exit })
                Assert.Less(Quaternion.Angle(tilt, Quaternion.Inverse(tp.rotation) * anchor.rotation), 0.05f, anchor.name + " 10° arkaya yaslanmış");
            Assert.AreEqual(0.20f, Vector3.Distance(start.position, exit.position), 0.0005f, "çapalar arası 200 mm");

            var so = new SerializedObject(paper);
            Assert.AreEqual(0.04f, so.FindProperty("feedHiddenM").floatValue, 1e-5f, "D12-B: 40 mm içeriden");
            AssertNear(theme.Vector("shiftClose.slip.tongueOffsetMm") * 0.001f, so.FindProperty("tongueOffset").vector3Value, 1e-5f, "dil ofseti (token)");
            AssertNear(Vector3.zero, so.FindProperty("tongueEuler").vector3Value, 1e-3f, "dil dönüşü = çapanınki");
            var inward = (start.position - exit.position).normalized;
            float path = Vector3.Distance(start.position + inward * 0.04f, paper.TongueTarget.position);
            Assert.AreEqual(path, paper.FeedPathM, 1e-4f, "çıkış yolu SlipStart + 40 mm'den silindirdeki duruşa");
            Assert.AreEqual(0.260f, paper.FeedPathM, 0.0005f, "D12-B: 40 + 200 + 20 = 260 mm");

            var tongue = paper.TongueTarget;
            AssertNear(exit.position + exit.rotation * new Vector3(0, 0.02f, 0), tongue.position, 0.0005f, "silindirde: çıkış + 20 mm");
            Assert.Less(Quaternion.Angle(exit.rotation, tongue.rotation), 0.05f, "dönüş çapanınki");
            Assert.Greater(tp.InverseTransformDirection(tongue.rotation * Vector3.up).y, 0.98f, "fiş dik (üstü yukarı)");
            Assert.Less(tp.InverseTransformDirection(tongue.rotation * Vector3.back).z, -0.98f, "fişin yüzü (−z) öne, klavyeye");
            Assert.Less(Vector3.Distance(paper.transform.position, tongue.position), 1e-4f, "kaydedilmiş poz = dil pozu");
            Assert.Less(Quaternion.Angle(paper.transform.rotation, tongue.rotation), 0.05f, "kaydedilmiş dönüş = dil dönüşü");
            Assert.IsFalse(paper.gameObject.activeSelf, "basılmamış fiş görünmez");

            // Tek kâğıt akışı: fiş teleks kâğıdının yerinde (dinlenme pozu: alt ve üst kenarın orta noktası, kâğıt düzlemi)
            var sheet = Reference<Renderer>(printer, "paperRenderer");
            var pts = sheet.GetComponent<MeshFilter>().sharedMesh.vertices.Select(v => tp.InverseTransformPoint(sheet.transform.TransformPoint(v))).ToList();
            float lowY = pts.Min(p => p.y), highY = pts.Max(p => p.y), sheetMinX = pts.Min(p => p.x), sheetMaxX = pts.Max(p => p.x);
            var lo = pts.Where(p => p.y < lowY + 0.002f).Aggregate(Vector3.zero, (a, c) => a + c) / pts.Count(p => p.y < lowY + 0.002f);
            var hi = pts.Where(p => p.y > highY - 0.002f).Aggregate(Vector3.zero, (a, c) => a + c) / pts.Count(p => p.y > highY - 0.002f);
            var sheetCentre = new Vector3((sheetMinX + sheetMaxX) / 2, (lo.y + hi.y) / 2, (lo.z + hi.z) / 2);
            var tongueLocal = tp.InverseTransformPoint(tongue.position);
            Assert.Less(Vector3.Distance(sheetCentre, tongueLocal), 0.003f, "fişin merkezi teleks kâğıdının merkezinde (±3 mm): " + tongueLocal.ToString("F4") + " / " + sheetCentre.ToString("F4"));
            var sheetUp = new Vector3(0, hi.y - lo.y, hi.z - lo.z).normalized;   // kenar ortalamaları x'te kayık: yalnız y–z eğimi
            Assert.Less(Vector3.Angle(sheetUp, tp.InverseTransformDirection(tongue.rotation * Vector3.up)), 1f, "fiş kâğıtla aynı düzlemde (±1°)");
            float slipHalfW = Theme().NumberOf("shiftClose.slip.sizeMm[0]") * 0.0005f;
            Assert.AreEqual(sheetMinX, tongueLocal.x - slipHalfW, 0.002f, "fişin sol kenarı kâğıdınki");
            Assert.AreEqual(sheetMaxX, tongueLocal.x + slipHalfW, 0.002f, "fişin sağ kenarı kâğıdınki");
            var line = Reference<Transform>(printer, "printLine");
            var up = tp.InverseTransformDirection(exit.up);
            float feedTop = tp.InverseTransformPoint(paper.FeedFrom).y + Theme().NumberOf("shiftClose.slip.sizeMm[1]") * 0.0005f * up.y;
            Assert.Less(feedTop, tp.InverseTransformPoint(line.position).y, "besleme başında fişin üst kenarı yazım çizgisinin altında");
        }

        // ================================================================== E17 · bağlar

        /// <summary>Kapanışın ve parçalarının dolu olması gereken alanları (tek seferlik sahne script'i yazar; R3/R8 bekçisi).</summary>
        static readonly (Type type, string[] fields)[] Required =
        {
            (typeof(SiginakShiftClose), new[] { "game", "surface", "desk", "rig", "shiftSwitch", "machine", "tray", "telex", "fade", "view", "briefing" }),
            (typeof(ShiftPlate), new[] { "line2", "target" }),
            (typeof(ShiftReceiptPaper), new[] { "output", "start", "dragSurface", "hitArea", "view", "face", "tray", "held", "worldVisual" }),
            (typeof(ShiftReceiptMachine), new[] { "shiftSwitch", "paper", "tray", "view", "output" }),
            (typeof(EvrakTray), new[] { "sheet", "sheetTitle", "receiptDropArea", "targetLight", "slipOver", "filedSlip", "lamp", "lampOff", "lampOn" }),
            (typeof(HeldSlipOverlay), new[] { "paper", "root", "group", "paperImage", "face", "canvasRect" }),
            (typeof(EvrakDropFrame), new[] { "tray", "view", "frame", "tab", "tabText", "canvasRect" }),
        };

        /// <summary>
        /// E17: makinenin ve kapanışın şalteri SiginakShift'inki (dolabın MENÜYE DÖN kolu değil, o eski kipte); şalterin kapak/kol/lamba/bant
        /// bağları ShiftSwitch modelinin Cover/Lever/ReadyLamp/LockBand parçalarında; fiş ağzı (SlipMouth) ve lambası odadan kalktı
        /// (fiş teleks daktilosundan basılır); plakanın 2. satırı
        /// modelin TXT_Plate2'si; fiş yüzü ve tepsideki kopya HandoverSlipView prefab'ının örnekleri (içinde HandoverSlip modeli);
        /// bütün zorunlu alanlar dolu.
        /// </summary>
        [Test]
        public void ShiftCloseIsWired()
        {
            RequireScene();
            var problems = new List<string>();
            foreach (var (type, fields) in Required)
            {
                var all = roots.SelectMany(r => r.GetComponentsInChildren(type, true)).ToList();
                if (all.Count != 1) { problems.Add(type.Name + ": sahnede " + all.Count + " tane (1 olmalı)"); continue; }
                var so = new SerializedObject(all[0]);
                foreach (var field in fields)
                {
                    var p = so.FindProperty(field);
                    if (p == null) problems.Add(type.Name + "." + field + ": alan yok");
                    else if (p.objectReferenceValue == null) problems.Add(type.Name + "." + field + ": boş");
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));

            var shift = One<SiginakShift>();
            var close = One<SiginakShiftClose>();
            var rig = One<SiginakCameraRig>();
            var sw = RoomSwitch();
            var machine = One<ShiftReceiptMachine>();
            var paper = One<ShiftReceiptPaper>();
            var tray = One<EvrakTray>();
            Assert.AreSame(close, Reference<SiginakShiftClose>(shift, "close"));
            Assert.AreSame(close, Reference<SiginakShiftClose>(One<SiginakDesk>(), "shiftClose"));
            Assert.AreSame(One<GameController>(), Reference<GameController>(close, "game"));
            Assert.AreSame(One<LiberationDeskView>(), Reference<LiberationDeskView>(close, "surface"));
            Assert.AreSame(One<SiginakDesk>(), Reference<SiginakDesk>(close, "desk"));
            Assert.AreSame(rig, Reference<SiginakCameraRig>(close, "rig"));
            Assert.AreSame(sw, Reference<ShiftSwitch>(close, "shiftSwitch"));
            Assert.AreSame(machine, Reference<ShiftReceiptMachine>(close, "machine"));
            Assert.AreSame(tray, Reference<EvrakTray>(close, "tray"));
            Assert.AreSame(Reference<TelexFeed>(shift, "telex"), Reference<TelexFeed>(close, "telex"));
            Assert.AreSame(Reference<SiginakBriefing>(shift, "briefing"), Reference<SiginakBriefing>(close, "briefing"));
            foreach (var owner in new Object[] { close, machine, paper })
                Assert.AreSame(rig.View, Reference<Camera>(owner, "view"), owner.GetType().Name + ".view rig'in kamerası");
            var fade = Reference<CanvasGroup>(close, "fade");
            Assert.AreEqual("Planning shift blackout", fade.name);
            Assert.IsNull(fade.transform.parent, "kararma kök tuvalde");

            // Şalter: odadaki tek R19 şalteri; dolabın kolu eski kipte (Risk 1, 5)
            Assert.AreSame(sw, Reference<ShiftSwitch>(machine, "shiftSwitch"));
            Assert.AreSame(sw.gameObject, machine.gameObject);
            Assert.IsTrue(sw.ShiftCloseMode, "oda şalteri R19 kipinde");
            var others = roots.SelectMany(r => r.GetComponentsInChildren<ShiftSwitch>(true)).Where(s => s != sw).ToList();
            Assert.IsNotEmpty(others, "ayarlar dolabının MENÜYE DÖN kolu da ShiftSwitch");
            // KOS aşama 6: son şalter de R19 kipinde, ama kendi açılarıyla ("lastSwitch") ve plakasız; vardiya kapanışına bağlı değil
            foreach (var other in others)
            {
                if (other.name == "Last switch") { Assert.IsTrue(other.ShiftCloseMode); Assert.AreEqual("lastSwitch", other.StateTokens); Assert.IsNull(other.Plate); continue; }
                Assert.IsFalse(other.ShiftCloseMode, other.name + ": eski kip (shiftClose kapalı)");
            }

            var model = ModelUnder(sw.transform, "ShiftSwitch");
            Assert.IsTrue(Reference<Transform>(sw, "coverHinge").IsChildOf(model.Part("Cover").transform), "kapak = Cover parçası");
            Assert.IsTrue(Reference<Transform>(sw, "lever").IsChildOf(model.Part("Lever").transform), "kol = Lever parçası");
            Assert.IsTrue(Reference<Renderer>(sw, "readyLamp").transform.IsChildOf(model.Part("ReadyLamp").transform), "hazır lambası = ReadyLamp");
            Assert.IsTrue(Reference<GameObject>(sw, "lockBand").transform.IsChildOf(model.Part("LockBand").transform), "kilit bandı = LockBand");
            Assert.IsFalse(roots.SelectMany(r => r.GetComponentsInChildren<Rev3Model>(true)).Any(m => m.ModelName == "SlipMouth"), "fiş ağzı odadan kalktı");
            Assert.IsNull(new SerializedObject(machine).FindProperty("slipLamp").objectReferenceValue, "fiş ağzı lambası yok");

            var plate = Reference<ShiftPlate>(sw, "plate");
            Assert.AreSame(sw.gameObject, plate.gameObject);
            var line2 = Reference<TMP_Text>(plate, "line2");
            Assert.AreEqual("TXT_Plate2", line2.name);
            Assert.IsTrue(line2.transform.IsChildOf(model.transform));
            var target = Reference<DeskTarget>(plate, "target");
            Assert.AreSame(sw.Target, target);
            Assert.AreSame(sw.GetComponent<DeskTarget>(), target);
            Assert.IsNull(new SerializedObject(target).FindProperty("lift").objectReferenceValue, "kapağı şalter döndürür (DeskTarget.lift boş)");
            Assert.IsNull(new SerializedObject(machine).FindProperty("status").objectReferenceValue, "plakayı yalnız ShiftPlate yazar");

            // Fiş yüzü ve tepsideki kopya
            var face = Reference<HandoverSlipFace>(paper, "face");
            CheckSlipInstance(face, "fiş yüzü");
            Assert.AreSame(paper.transform, face.transform.parent);
            Assert.Less(face.transform.localPosition.magnitude, 1e-6f, "kimlik yereli");
            Assert.Less(Quaternion.Angle(Quaternion.identity, face.transform.localRotation), 0.01f, "kimlik yereli");
            Assert.AreSame(tray, Reference<EvrakTray>(paper, "tray"));
            Assert.AreSame(tray, Reference<EvrakTray>(machine, "tray"));
            var filed = Reference<HandoverSlipFace>(tray, "filedSlip");
            CheckSlipInstance(filed, "tepsideki kopya");
            Assert.AreNotSame(face, filed);
            Assert.AreEqual("Filed slip", filed.name);
            Assert.AreSame(tray.transform, filed.transform.parent);
            Assert.IsFalse(filed.gameObject.activeSelf, "kopya dosyalanan fiş yokken gizli");
            var drop = tray.SlipDropPose;
            Assert.Less(Vector3.Distance(drop.position, filed.transform.position), 0.0005f, "kopya bırakma pozunda");
            Assert.Less(Quaternion.Angle(drop.rotation, filed.transform.rotation), 0.05f, "kopya bırakma pozunda");

            // Tek fiş çarpıştırıcısı: kökte, 100 × 150 × 6 mm, merkez z −2 mm (D §0.9)
            var box = Reference<Collider>(paper, "hitArea") as BoxCollider;
            Assert.IsNotNull(box, "hitArea BoxCollider");
            Assert.AreSame(paper.gameObject, box.gameObject);
            AssertNear(new Vector3(0.26f, 0.225f, 0.006f), box.size, 1e-5f, "fiş kutusu (teleks kâğıdının boyu)");
            AssertNear(new Vector3(0, 0, -0.003f), box.center, 1e-5f, "fiş kutusunun merkezi (6 mm kıvrım)");
            Assert.AreEqual(1, paper.GetComponentsInChildren<Collider>(true).Length, "fiş ağacında tek çarpıştırıcı");
            Assert.IsEmpty(paper.GetComponentsInChildren<GraphicRaycaster>(true), "fiş yüzü ışın yakalamaz");

            // Rev6 K6: elde ekran kâğıdı (SiginakHud/Held slip) ve EVRAK kesik çerçevesi (SiginakHud/Evrak drop frame)
            var hud = roots.Single(r => r.name == "SiginakRoom").transform.Find("SiginakHud");
            Assert.IsNotNull(hud, "SiginakRoom/SiginakHud");
            var overlay = One<HeldSlipOverlay>();
            Assert.AreSame(paper, Reference<ShiftReceiptPaper>(overlay, "paper"));
            Assert.AreSame(overlay, Reference<HeldSlipOverlay>(paper, "held"));
            Assert.AreEqual("Held slip", overlay.name);
            Assert.AreSame(hud, overlay.transform.parent, "katman SiginakHud'ın çocuğu");
            Assert.IsNotNull(overlay.GetComponent<Canvas>(), "iç içe tuval");
            Assert.IsNotNull(overlay.GetComponent<GraphicRaycaster>(), "katmanın ışın yakalayıcısı (kâğıdın dokusu)");
            Assert.AreSame(hud, Reference<RectTransform>(overlay, "canvasRect"));
            Assert.AreSame(face.gameObject, Reference<GameObject>(paper, "worldVisual"), "gizlenen dünya görünüşü kâğıdın yüzü");
            var heldFace = Reference<HandoverSlipFace>(overlay, "face");
            Assert.IsTrue(PrefabUtility.IsOutermostPrefabInstanceRoot(heldFace.gameObject), "ekran yüzü prefab örneğinin kökü");
            Assert.AreEqual(HeldFacePath, PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(heldFace.gameObject), "HeldSlipFace örneği");
            var slipRoot = Reference<RectTransform>(overlay, "root");
            Assert.IsFalse(slipRoot.gameObject.activeSelf, "ekran kâğıdı kaydedilmiş hâlde kapalı");
            Assert.IsTrue(heldFace.transform.IsChildOf(slipRoot));
            Assert.AreSame(slipRoot.gameObject, Reference<CanvasGroup>(overlay, "group").gameObject);
            AssertNear(new Vector3(0, 1, 0), slipRoot.pivot, 1e-6f, "sol üst pivot");
            var paperImage = Reference<Image>(overlay, "paperImage");
            Assert.AreEqual(Image.Type.Sliced, paperImage.type, "9 dilimli kâğıt");
            Assert.IsTrue(paperImage.raycastTarget, "ışın hedefi kâğıdın dokusu");
            Assert.AreEqual("held_slip_paper", paperImage.sprite != null ? paperImage.sprite.name : null);
            Assert.AreEqual(1, overlay.GetComponentsInChildren<Graphic>(true).Count(g => g.raycastTarget), "katmanda tek ışın hedefi");

            var dropFrame = One<EvrakDropFrame>();
            Assert.AreEqual("Evrak drop frame", dropFrame.name);
            Assert.AreSame(hud, dropFrame.transform.parent);
            Assert.AreSame(tray, Reference<EvrakTray>(dropFrame, "tray"));
            Assert.AreSame(rig.View, Reference<Camera>(dropFrame, "view"), "çerçeve rig'in kamerasıyla izdüşer");
            Assert.AreSame(hud, Reference<RectTransform>(dropFrame, "canvasRect"));
            var frameRect = Reference<RectTransform>(dropFrame, "frame");
            var tabRect = Reference<RectTransform>(dropFrame, "tab");
            Assert.IsFalse(frameRect.gameObject.activeSelf, "çerçeve kaydedilmiş hâlde kapalı");
            Assert.IsFalse(tabRect.gameObject.activeSelf, "sekme kaydedilmiş hâlde kapalı");
            var frameImage = frameRect.GetComponent<Image>();
            Assert.AreEqual("ui_frame_dashed_2px_aa", frameImage.sprite != null ? frameImage.sprite.name : null, "kesik çerçeve (yumuşak kenarlı)");
            Assert.AreEqual(Image.Type.Tiled, frameImage.type);
            Assert.IsFalse(frameImage.raycastTarget);
            var tabText = Reference<TMP_Text>(dropFrame, "tabText");
            Assert.IsTrue(tabText.transform.IsChildOf(tabRect));
            var tabLoc = tabText.GetComponent<DeskLocText>();
            Assert.IsNotNull(tabLoc, "sekme metni DeskLocText");
            Assert.AreEqual("EVRAK · BIRAK", tabLoc.Source);
            Assert.IsEmpty(dropFrame.GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget), "çerçeve ışın yakalamaz");

            // Kardeş sırası: Evrak drop frame < Held slip < Hover tag (Facility plan < Squad report < Operation slip < Hover tag korunur)
            var hover = hud.Find("Hover tag");
            Assert.IsNotNull(hover);
            Assert.Less(dropFrame.transform.GetSiblingIndex(), overlay.transform.GetSiblingIndex());
            Assert.Less(overlay.transform.GetSiblingIndex(), hover.GetSiblingIndex(), "Held slip Hover tag'den önce (etiket kâğıdın üstünde çizilir)");
        }

        static void CheckSlipInstance(HandoverSlipFace face, string what)
        {
            Assert.IsTrue(PrefabUtility.IsOutermostPrefabInstanceRoot(face.gameObject), what + ": prefab örneğinin kökü");
            Assert.AreEqual(SlipViewPath, PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(face.gameObject), what + ": HandoverSlipView örneği");
            Assert.IsTrue(face.GetComponentsInChildren<Rev3Model>(true).Any(m => m.ModelName == "HandoverSlip"), what + ": içinde HandoverSlip modeli");
            Assert.IsEmpty(face.GetComponentsInChildren<Collider>(true), what + ": çarpıştırıcısız");
        }

        /// <summary>
        /// PLAN §2.2 #3, #8, #9 ve §2.3: Revizyon 2 fiş küpü ve tuvali, eski sürükleme düzlemi ve öksüz ikinci karartma silindi; eski yolun
        /// parçaları (K6a pozu, amber ışık) kaldı.
        /// </summary>
        [Test]
        public void Rev2Leftovers_RemovedAndOldPathKept()
        {
            RequireScene();
            var paper = One<ShiftReceiptPaper>();
            Assert.IsNull(paper.transform.Find("Devir kâğıdı"), "Revizyon 2 küpü silindi");
            Assert.IsNull(paper.transform.Find("Fiş baskısı"), "Revizyon 2 tuvali silindi");
            Assert.IsEmpty(paper.GetComponentsInChildren<Canvas>(true).Where(c => c.GetComponentInParent<HandoverSlipFace>(true) == null),
                "fişin altında yüz dışında tuval yok");
            var room = roots.Single(r => r.name == "SiginakRoom").transform;
            Assert.IsNull(room.Find("Desk/Kâğıt taşıma düzlemi"), "eski sürükleme düzlemi silindi");
            Assert.AreEqual(1, roots.Count(r => r.name == "Planning shift blackout"), "öksüz ikinci karartma silindi");

            Assert.IsNotNull(room.Find("Poses/K6a"), "eski yolun K6a pozu kalır");
            Assert.IsTrue(One<SiginakCameraRig>().TryGetPose(SiginakPose.Shift, out var k6a) && k6a.anchor == room.Find("Poses/K6a"), "Shift → K6a");
            Assert.IsNotNull(room.Find("Desk/Shift switch/Amber light"), "eski ShiftSequence'ın amber ışığı kalır");
        }

        // ================================================================== E18 · EVRAK hedef ışığı

        /// <summary>
        /// E18: EVRAK hedef ışığı Point, renk / şiddet (× <c>targetIntensityScale</c>) / menzil / gölge <c>shiftClose.evrakHighlight</c>'tan,
        /// kaydedilmiş hâlde kapalı, tepsi kutusunun xz sınırında ve tepsinin üstünde, çarpıştırıcısız, PoseLighting'e bağlı değil; EVRAK
        /// üstü çapası tepsi yereli (0; 0,10; 0), dünya Euler (77,39; −4; 4,58).
        /// </summary>
        [Test]
        public void EvrakTargetLight()
        {
            RequireScene();
            var theme = Theme();
            var tray = One<EvrakTray>();
            var light = Reference<Light>(tray, "targetLight");
            Assert.AreSame(tray.transform, light.transform.parent);
            Assert.AreEqual("Slip target light", light.name);
            Assert.AreEqual(LightType.Point, light.type);
            Assert.IsTrue(theme.TryGet("shiftClose.evrakHighlight.color", out var colour), "token renk");
            Assert.AreEqual(colour.r, light.color.r, 1.01f / 255);
            Assert.AreEqual(colour.g, light.color.g, 1.01f / 255);
            Assert.AreEqual(colour.b, light.color.b, 1.01f / 255);
            float scale = new SerializedObject(tray).FindProperty("targetIntensityScale").floatValue;
            Assert.Greater(scale, 0f, "URP çarpanı");
            Assert.AreEqual(theme.NumberOf("shiftClose.evrakHighlight.intensity", 0.55f) * scale, light.intensity, 1e-4f);
            Assert.AreEqual(theme.NumberOf("shiftClose.evrakHighlight.range", 0.35f), light.range, 1e-4f);
            Assert.AreEqual(LightShadows.None, light.shadows, "gölgesiz (K6 gölge bütçesi 2)");
            Assert.IsFalse(light.enabled, "kaydedilmiş hâlde kapalı");
            Assert.IsEmpty(light.GetComponentsInChildren<Collider>(true));
            AssertNear(new Vector3(0, 0.11f, -0.02f), light.transform.localPosition, 0.001f, "three.js dress_room_switch.js:64");

            var box = Reference<Collider>(tray, "receiptDropArea") as BoxCollider;
            Assert.IsNotNull(box);
            var inBox = box.transform.InverseTransformPoint(light.transform.position) - box.center;
            Assert.LessOrEqual(Mathf.Abs(inBox.x), box.size.x / 2, "tepsinin xz sınırında (x)");
            Assert.LessOrEqual(Mathf.Abs(inBox.z), box.size.z / 2, "tepsinin xz sınırında (z)");
            var trayModel = ModelUnder(tray.transform, "PaperTray");
            Assert.Greater(trayModel.transform.InverseTransformPoint(light.transform.position).y, trayModel.ManifestBounds.max.y, "tepsinin dudağının üstünde");

            var lighting = roots.SelectMany(r => r.GetComponentsInChildren<PoseLighting>(true)).Single();
            Assert.IsFalse(Enumerable.Range(0, lighting.BindingCount).Any(i => lighting.BindingAt(i).light == light), "poz tarifi şiddetini ezmesin");

            var over = Reference<Transform>(tray, "slipOver");
            Assert.AreEqual("Slip over", over.name);
            Assert.AreSame(tray.transform, over.parent);
            AssertNear(new Vector3(0, 0.10f, 0), over.localPosition, 0.001f, "EVRAK üstü konum (tepsi yereli)");
            // Ek 4 · E2 3d: tepsiye göre (tepsinin yaw'ı layout3d.paperTray.yawDeg; 1.4'te −4°, dünyada Euler(77,39; −4; 4,58))
            Assert.Less(Quaternion.Angle(tray.transform.rotation * Quaternion.Euler(77.39f, 0f, 4.58f), over.rotation), 0.1f, "EVRAK üstü dönüş tepsiye göre (dress_room_switch.js:59)");
            Assert.AreEqual(theme.NumberOf("layout3d.paperTray.yawDeg"), tray.transform.eulerAngles.y, 0.1f, "tepsi döndürülmedi (K13)");
            Assert.IsEmpty(over.GetComponentsInChildren<Collider>(true));
            Assert.AreSame(over, Reference<Transform>(One<ShiftReceiptPaper>(), "dragSurface"));

            // Rev6 K6: EVRAK lambası (SlipMouth lambasının sahnedeki kopyası): yalnız malzeme değiştirir, ışık bütçesine girmez
            var lamp = Reference<Renderer>(tray, "lamp");
            Assert.AreEqual("EVRAK lamp", lamp.name);
            Assert.AreSame(tray.transform, lamp.transform.parent, "tepsinin çocuğu");
            var off = AssetDatabase.LoadAssetAtPath<Material>(AmberOffPath);
            // Ek 4 · E3 7 düzeltmesi: yanık cam oda kopyası (shiftClose.evrakLamp.on → materials.room.e3.evrakLamba); jewelAmberOn değişmez
            string onPath = Corrigible.Desk.EditorTools.Rev6Ek4RoomMaterials.Dir + "/" + theme.Text("shiftClose.evrakLamp.on") + ".mat";
            var on = AssetDatabase.LoadAssetAtPath<Material>(onPath);
            Assert.IsNotNull(off, AmberOffPath);
            Assert.IsNotNull(on, onPath);
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<Material>(AmberOnPath).shader, on.shader, "oda kopyası jewelAmberOn'un shader'ında");
            Assert.IsTrue(on.IsKeywordEnabled("_EMISSION"), "yanık cam ışır");
            Assert.AreSame(off, Reference<Material>(tray, "lampOff"));
            Assert.AreSame(on, Reference<Material>(tray, "lampOn"));
            Assert.AreSame(off, lamp.sharedMaterial, "kaydedilmiş hâlde sönük");
            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, lamp.shadowCastingMode);
            Assert.IsEmpty(lamp.GetComponentsInChildren<Collider>(true), "tepsi tıkını bozmaz");
            Assert.IsEmpty(lamp.GetComponentsInChildren<PartDriver>(true), "malzemeyi Awake'te sıfırlamaz");
            Assert.IsEmpty(lamp.GetComponentsInChildren<Light>(true), "ışık değil");
            var lampInBox = box.transform.InverseTransformPoint(lamp.transform.position) - box.center;
            Assert.LessOrEqual(Mathf.Abs(lampInBox.x), box.size.x / 2, "tepsinin xz sınırında (x)");
            Assert.Less(tray.transform.InverseTransformPoint(lamp.transform.position).z, -0.13f, "tepsinin ön yüzünde");
            var tokenPos = new Vector3(theme.NumberOf("shiftClose.evrakLamp.localPos[0]", -0.115f), theme.NumberOf("shiftClose.evrakLamp.localPos[1]", 0.02f),
                theme.NumberOf("shiftClose.evrakLamp.localPos[2]", -0.1335f));
            AssertNear(tokenPos, lamp.transform.localPosition, 0.0005f, "lamba konumu token'dan");
        }

        // ================================================================== E19 · K6

        /// <summary>
        /// E19: K6 pozu <c>cameras.K6</c> (Ek 4 · E3 7a: (0,3109; 1,2691; 0,4355) → (0,7776; 0,82; 1,0832), FOV 43,91; 1.4 değeri (0,40; 1,28; 0,42), 42), lens kaydırması yok; 1920 × 1080'de şalter,
        /// EVRAK bırakma kutusu ve plakanın iki satırı dört köşesiyle kadrajda (fiş teleks daktilosunda basılır, K1'de görülür:
        /// <see cref="K1Pose_FramesTypewriterSlipAndTray"/>).
        /// </summary>
        [Test]
        public void K6Pose_FramesSwitchTrayAndPlate()
        {
            RequireScene();
            var theme = Theme();
            var rig = One<SiginakCameraRig>();
            Assert.IsTrue(rig.TryGetPose(SiginakPose.ShiftClose, out var k6), "rig'de ShiftClose (K6) yuvası");
            var room = roots.Single(r => r.name == "SiginakRoom").transform;
            Assert.AreSame(room.Find("Poses/K6"), k6.anchor);
            var pos = theme.Vector("cameras.K6.pos");
            var target = theme.Vector("cameras.K6.target");
            AssertNear(pos, k6.anchor.position, 0.001f, "K6 konumu");
            Assert.Less(Vector3.Angle(target - pos, k6.anchor.forward), 0.05f, "K6 hedefe bakar");
            Assert.Less(Vector3.Angle(Vector3.up, k6.anchor.up), 90f, "K6 dik");
            Assert.AreEqual(theme.NumberOf("cameras.K6.fovV", 42), k6.fieldOfView, 1e-4f);
            Assert.AreEqual(0, k6.lensShiftY, 1e-6f);

            var sw = RoomSwitch();
            var switchModel = ModelUnder(sw.transform, "ShiftSwitch");
            var trayBox = (BoxCollider)Reference<Collider>(One<EvrakTray>(), "receiptDropArea");
            var plate = Reference<ShiftPlate>(sw, "plate");

            var go = new GameObject("K6 kadraj testi", typeof(Camera)) { hideFlags = HideFlags.HideAndDontSave };
            var texture = new RenderTexture(1920, 1080, 0) { hideFlags = HideFlags.HideAndDontSave };
            var problems = new List<string>();
            try
            {
                var cam = go.GetComponent<Camera>();
                cam.enabled = false;
                cam.targetTexture = texture;
                cam.aspect = 16f / 9f;
                cam.usePhysicalProperties = true;
                cam.sensorSize = new SerializedObject(rig).FindProperty("sensorSizeMm").vector2Value;
                cam.gateFit = Camera.GateFitMode.Vertical;
                cam.focalLength = Camera.FieldOfViewToFocalLength(k6.fieldOfView, cam.sensorSize.y);
                cam.lensShift = new Vector2(0, k6.lensShiftY);
                cam.nearClipPlane = 0.03f;
                go.transform.SetPositionAndRotation(k6.anchor.position, k6.anchor.rotation);

                InFrame(cam, BoundsCorners(switchModel.ManifestBounds).Select(switchModel.transform.TransformPoint), "şalter", problems);
                InFrame(cam, BoundsCorners(new Bounds(trayBox.center, trayBox.size)).Select(trayBox.transform.TransformPoint), "EVRAK kutusu", problems);
                foreach (var t in new[] { switchModel.Slot("TXT_Plate").Text, Reference<TMP_Text>(plate, "line2") })
                {
                    var corners = new Vector3[4];
                    t.rectTransform.GetWorldCorners(corners);
                    InFrame(cam, corners, "plaka " + t.name, problems);
                }
            }
            finally
            {
                go.GetComponent<Camera>().targetTexture = null;
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(go);
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        /// <summary>
        /// Rev6 K6: ekran kâğıdı en uzun hâlinde (<c>handMaxPx</c> 1000) ve 1,5° dönükken K6'da (rig yuvası) 1920 × 1080'de şalter modelinin,
        /// EVRAK bırakma kutusunun ve plakanın iki satırının ekran AABB'leriyle kesişmez ve alttaki teleks şeridinin üstünde (y &lt; 1021)
        /// biter. K6 kamerası değişmez.
        /// </summary>
        [Test]
        public void K6_ScreenSlipLeavesSwitchTrayAndPlateOpen()
        {
            RequireScene();
            var rig = One<SiginakCameraRig>();
            Assert.IsTrue(rig.TryGetPose(SiginakPose.ShiftClose, out var k6), "rig'de ShiftClose (K6) yuvası");
            var sw = RoomSwitch();
            var switchModel = ModelUnder(sw.transform, "ShiftSwitch");
            var trayBox = (BoxCollider)Reference<Collider>(One<EvrakTray>(), "receiptDropArea");
            var plate = Reference<ShiftPlate>(sw, "plate");

            // Ekran kâğıdının dönük dikdörtgeni (1080p referans, y aşağı): sol üst pivot etrafında +1,5° (uGUI z+, saat yönünün tersi)
            var rest = HeldSlipOverlay.RestRectRef(HeldSlipOverlay.HandMaxPx);
            float a = HeldSlipOverlay.RotationDeg * Mathf.Deg2Rad, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
            var slipCorners = new[] { new Vector2(0, 0), new Vector2(rest.width, 0), new Vector2(0, -rest.height), new Vector2(rest.width, -rest.height) }
                .Select(c => new Vector2(rest.x + c.x * cos - c.y * sin, rest.y - (c.x * sin + c.y * cos))).ToList();
            var slip = Rect.MinMaxRect(slipCorners.Min(c => c.x), slipCorners.Min(c => c.y), slipCorners.Max(c => c.x), slipCorners.Max(c => c.y));
            TestContext.WriteLine($"ekran kâğıdı x {slip.xMin:0}–{slip.xMax:0}, y {slip.yMin:0}–{slip.yMax:0}");
            Assert.GreaterOrEqual(slip.yMin, 0, "kâğıt ekranın üstünden taşmaz");
            Assert.Less(slip.yMax, 1021, "kâğıt teleks şeridinin üstünde biter");

            var go = new GameObject("K6 ekran kâğıdı testi", typeof(Camera)) { hideFlags = HideFlags.HideAndDontSave };
            var texture = new RenderTexture(1920, 1080, 0) { hideFlags = HideFlags.HideAndDontSave };
            var problems = new List<string>();
            try
            {
                var cam = go.GetComponent<Camera>();
                cam.enabled = false;
                cam.targetTexture = texture;
                cam.aspect = 16f / 9f;
                cam.usePhysicalProperties = true;
                cam.sensorSize = new SerializedObject(rig).FindProperty("sensorSizeMm").vector2Value;
                cam.gateFit = Camera.GateFitMode.Vertical;
                cam.focalLength = Camera.FieldOfViewToFocalLength(k6.fieldOfView, cam.sensorSize.y);
                cam.lensShift = new Vector2(0, k6.lensShiftY);
                cam.nearClipPlane = 0.03f;
                go.transform.SetPositionAndRotation(k6.anchor.position, k6.anchor.rotation);

                void Clear(IEnumerable<Vector3> world, string what)
                {
                    var pts = world.Select(w => cam.WorldToViewportPoint(w)).Select(v => new Vector2(v.x * 1920f, (1 - v.y) * 1080f)).ToList();
                    var r = Rect.MinMaxRect(pts.Min(p => p.x), pts.Min(p => p.y), pts.Max(p => p.x), pts.Max(p => p.y));
                    TestContext.WriteLine($"{what}: x {r.xMin:0}–{r.xMax:0}, y {r.yMin:0}–{r.yMax:0}");
                    if (r.Overlaps(slip)) problems.Add($"{what} ekran kâğıdıyla örtüşüyor (x {r.xMin:0}–{r.xMax:0}, y {r.yMin:0}–{r.yMax:0})");
                }
                Clear(BoundsCorners(switchModel.ManifestBounds).Select(switchModel.transform.TransformPoint), "şalter");
                // Ek 4 · E3 7a/7b: alçak tepsi K1 öncelikli; yeni K6'da kutunun sol-arka alt köşesi kâğıdın sağ kenarının altına girer (tasarımda da
                // kâğıt ile bırakma çerçevesi bitişik, 588–610 ↔ 605). Ölçüt: kutunun ortası ve ön sol üst köşesi kâğıdın sağında, örtüşme kutu
                // genişliğinin ≤ %10'u.
                {
                    var pts = BoundsCorners(new Bounds(trayBox.center, trayBox.size)).Select(trayBox.transform.TransformPoint)
                        .Select(w => cam.WorldToViewportPoint(w)).Select(v => new Vector2(v.x * 1920f, (1 - v.y) * 1080f)).ToList();
                    var r = Rect.MinMaxRect(pts.Min(q => q.x), pts.Min(q => q.y), pts.Max(q => q.x), pts.Max(q => q.y));
                    TestContext.WriteLine($"EVRAK kutusu: x {r.xMin:0}–{r.xMax:0}, y {r.yMin:0}–{r.yMax:0}");
                    // kâğıdın dönük sağ kenarı (sağ üst → sağ alt köşe) o yükseklikte
                    var tr = slipCorners[1]; var br = slipCorners[3];
                    float EdgeX(float y) => tr.x + (br.x - tr.x) * Mathf.Clamp01((y - tr.y) / (br.y - tr.y));
                    float overlap = pts.Max(q => Mathf.Max(0, EdgeX(q.y) - q.x));
                    var flv = cam.WorldToViewportPoint(trayBox.transform.TransformPoint(trayBox.center + Vector3.Scale(trayBox.size * 0.5f, new Vector3(-1, 1, -1))));
                    var fl = new Vector2(flv.x * 1920f, (1 - flv.y) * 1080f);
                    TestContext.WriteLine($"EVRAK kutusu: kâğıdın dönük kenarına örtüşme {overlap:0.0} px (kutu {r.width:0} px), ön sol üst köşe ({fl.x:0}, {fl.y:0})");
                    if (r.center.x <= EdgeX(r.center.y) || overlap > 0.1f * r.width || fl.x <= EdgeX(fl.y))
                        problems.Add($"EVRAK kutusu ekran kâğıdıyla örtüşüyor (x {r.xMin:0}–{r.xMax:0}, örtüşme {overlap:0} px)");
                }
                foreach (var t in new[] { switchModel.Slot("TXT_Plate").Text, Reference<TMP_Text>(plate, "line2") })
                {
                    var corners = new Vector3[4];
                    t.rectTransform.GetWorldCorners(corners);
                    Clear(corners, "plaka " + t.name);
                }
            }
            finally
            {
                go.GetComponent<Camera>().targetTexture = null;
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(go);
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        /// <summary>
        /// E19 (teleks modeli değişimi): fiş K1'de (masa) basılır. K1'de (rig yuvası: FOV, lens kaydırması) 1920 × 1080'de daktilodaki
        /// fişin kutusu (dil pozunda), teleks kâğıdı ve EVRAK bırakma kutusu dört köşesiyle kadrajda; fiş kutusu ekranda en az 40 px
        /// geniş (tıklanır).
        /// </summary>
        [Test]
        public void K1Pose_FramesTypewriterSlipAndTray()
        {
            RequireScene();
            var rig = One<SiginakCameraRig>();
            Assert.IsTrue(rig.TryGetPose(SiginakPose.Desk, out var k1), "rig'de Desk (K1) yuvası");
            var paper = One<ShiftReceiptPaper>();
            var paperBox = (BoxCollider)Reference<Collider>(paper, "hitArea");
            var trayBox = (BoxCollider)Reference<Collider>(One<EvrakTray>(), "receiptDropArea");
            var sheet = Reference<Renderer>(One<Teleprinter>(), "paperRenderer");
            var go = new GameObject("K1 kadraj testi", typeof(Camera)) { hideFlags = HideFlags.HideAndDontSave };
            var texture = new RenderTexture(1920, 1080, 0) { hideFlags = HideFlags.HideAndDontSave };
            var problems = new List<string>();
            try
            {
                var cam = go.GetComponent<Camera>();
                cam.enabled = false;
                cam.targetTexture = texture;
                cam.aspect = 16f / 9f;
                cam.usePhysicalProperties = true;
                cam.sensorSize = new SerializedObject(rig).FindProperty("sensorSizeMm").vector2Value;
                cam.gateFit = Camera.GateFitMode.Vertical;
                cam.focalLength = Camera.FieldOfViewToFocalLength(k1.fieldOfView, cam.sensorSize.y);
                cam.lensShift = new Vector2(0, k1.lensShiftY);
                cam.nearClipPlane = 0.03f;
                go.transform.SetPositionAndRotation(k1.anchor.position, k1.anchor.rotation);
                var tongue = paper.TongueTarget;
                var atTongue = Matrix4x4.TRS(tongue.position, tongue.rotation, Vector3.one);
                var slipCorners = BoundsCorners(new Bounds(paperBox.center, paperBox.size)).Select(atTongue.MultiplyPoint3x4).ToList();
                InFrame(cam, slipCorners, "daktilodaki fiş", problems);
                InFrame(cam, BoundsCorners(sheet.bounds), "teleks kâğıdı", problems);
                InFrame(cam, BoundsCorners(new Bounds(trayBox.center, trayBox.size)).Select(trayBox.transform.TransformPoint), "EVRAK kutusu", problems);
                var xs = slipCorners.Select(c => cam.WorldToViewportPoint(c).x * 1920f).ToList();
                if (xs.Max() - xs.Min() < 40) problems.Add("fiş K1'de " + (xs.Max() - xs.Min()).ToString("0") + " px geniş (≥ 40)");
            }
            finally
            {
                go.GetComponent<Camera>().targetTexture = null;
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(go);
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        static IEnumerable<Vector3> BoundsCorners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
        }

        static void InFrame(Camera cam, IEnumerable<Vector3> world, string what, List<string> problems)
        {
            foreach (var w in world)
            {
                var v = cam.WorldToViewportPoint(w);
                if (v.z <= cam.nearClipPlane || v.x < 0.01f || v.x > 0.99f || v.y < 0.01f || v.y > 0.99f)
                {
                    problems.Add($"{what}: köşe kadraj dışında (görüntü {v.x:0.000}, {v.y:0.000}, z {v.z:0.000})");
                    return;
                }
            }
        }

        // ================================================================== E7 · metinler

        /// <summary>
        /// E7: R19 token metinlerinin (plaka 1. satır, dört durumun 2. satırı, devir teleksi; fiş ağzının plakası odadan kalktı) Türkçesi çeviri
        /// tablosunda ve İngilizcesi token'la aynı (D3-A: EN'de PAPERS); kod aynı Türkçe anahtarları kullanır; sahnedeki sabit plaka
        /// yazıları token kaynağından.
        /// </summary>
        [Test]
        public void ShiftCloseTexts_TokenStringsAndTableAgree()
        {
            var theme = Theme();
            var tables = Loc.ParseTable(File.ReadAllText(StringsPath));
            tables.TryGetValue(Loc.English, out var en);
            en ??= new Dictionary<string, string>();
            var problems = new List<string>();
            foreach (var key in new[]
                     {
                         "shiftClose.plate.line1", "shiftClose.states.ready.plate2", "shiftClose.states.cover.plate2", "shiftClose.states.waiting.plate2",
                         "shiftClose.states.locked.plate2", "shiftClose.afterDrop.telex", "shiftClose.evrakTarget.tab",
                     })
            {
                string tr = theme.Text(key + ".tr"), enToken = theme.Text(key + ".en");
                if (string.IsNullOrEmpty(tr) || string.IsNullOrEmpty(enToken)) { problems.Add(key + ": token yok"); continue; }
                if (!en.TryGetValue(tr, out var e)) problems.Add($"{key}: '{tr}' çeviri tablosunda yok (token EN '{enToken}')");
                else if (e != enToken) problems.Add($"{key}: strings.txt EN '{e}' ≠ token '{enToken}'");
            }
            Assert.AreEqual("file the slip in PAPERS", theme.Text("shiftClose.states.waiting.plate2.en"), "D3-A yerel ezme (_local_a4)");
            Assert.AreEqual("PAPERS · DROP", theme.Text("shiftClose.evrakTarget.tab.en"), "Rev6 K6 sekmesi (D3-A: EVRAK = PAPERS)");

            bool wasEnglish = DeskLoc.Instance.Lang == DeskLang.En;
            try
            {
                Loc.SetLanguage(Loc.Turkish);
                void Same(string got, string key, string what) { if (got != theme.Text(key)) problems.Add($"{what}: kod '{got}' ≠ token {key} '{theme.Text(key)}'"); }
                Same(ShiftPlate.TextFor(ShiftPhase.Ready, null), "shiftClose.states.ready.plate2.tr", "hazır");
                Same(ShiftPlate.TextFor(ShiftPhase.CoverUp, null), "shiftClose.states.cover.plate2.tr", "kapak kalkık");
                Same(ShiftPlate.TextFor(ShiftPhase.Waiting, null), "shiftClose.states.waiting.plate2.tr", "fiş bekliyor");
                Same(SiginakShiftClose.LockReason(true, false, false, false, false, null).plate, "shiftClose.states.locked.plate2.tr", "kilitli (baskın)");
            }
            finally { if (wasEnglish) DeskLoc.Instance.SetLanguage(DeskLang.En); }

            if (!userScene)
            {
                RequireScene();
                var sw = RoomSwitch();
                var plate1 = ModelUnder(sw.transform, "ShiftSwitch").Slot("TXT_Plate").Text.GetComponent<DeskLocText>();
                if (plate1 == null || plate1.Source != theme.Text("shiftClose.plate.line1.tr")) problems.Add("TXT_Plate kaynağı token line1.tr değil");
                var tab = roots.SelectMany(r => r.GetComponentsInChildren<EvrakDropFrame>(true)).Select(f => f.TabText).FirstOrDefault();
                var tabLoc = tab != null ? tab.GetComponent<DeskLocText>() : null;
                if (tabLoc == null || tabLoc.Source != theme.Text("shiftClose.evrakTarget.tab.tr")) problems.Add("EVRAK sekmesinin kaynağı token evrakTarget.tab.tr değil");
                // Fiş ağzının DEVİR FİŞİ plakası odadan kalktı (teleks modeli değişimi)
                if (roots.SelectMany(r => r.GetComponentsInChildren<DeskLocText>(true)).Any(t => t.Source == theme.Text("shiftClose.slipMouth.plate.tr")))
                    problems.Add("DEVİR FİŞİ plakası hâlâ sahnede");
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        // ================================================================== E20 · ada göre arama yok

        /// <summary>E20 (AGENTS kural 5): Desk çalışma ve köprü kodunda ada göre arama yok (<c>GameObject.Find</c>, <c>.Find("…")</c>,
        /// <c>transform.Find</c>, etiket araması). Yorum satırları ve simge kitaplığının kendi araması (<see cref="RaidThumbLibrary.Find"/>) sayılmaz.</summary>
        [Test]
        public void ShiftCloseCode_HasNoNameLookups()
        {
            var lookup = new Regex(@"GameObject\.Find\s*\(|\.Find\s*\(\s*""|\btransform\.Find\s*\(|FindWithTag\s*\(|FindGameObjectsWithTag\s*\(");
            var files = new[] { "Assets/Corrigible/Desk/Scripts/Runtime", "Assets/Corrigible/Desk/Scripts/Bridge" }
                .SelectMany(d => Directory.GetFiles(d, "*.cs", SearchOption.AllDirectories)).ToList();
            Assert.Greater(files.Count, 100, "kaynaklar bulundu");
            foreach (var r19 in new[] { "SiginakShiftClose.cs", "ShiftPlate.cs", "HandoverSlipFace.cs", "ShiftReceiptPaper.cs", "ShiftReceiptMachine.cs", "EvrakTray.cs", "ShiftSwitch.cs",
                         "HeldSlipOverlay.cs", "EvrakDropFrame.cs" })
                Assert.IsTrue(files.Any(f => f.Replace('\\', '/').EndsWith("/" + r19, StringComparison.Ordinal)), r19 + " taranır");
            // Kitaplık yalnız o dosyada RaidThumbLibrary türüyle tanımlı adından tanınır; sahnede arama yapmaz, elindeki resimler arasında bakar
            Func<string, string> LibraryFree(string source)
            {
                var names = Regex.Matches(source, @"\bRaidThumbLibrary\s+(\w+)\s*[;,)=]").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToArray();
                if (names.Length == 0) return line => line;
                var own = new Regex(@"(?<![\w.])(?:" + string.Join("|", names) + @")\.Find\s*\(");
                return line => own.Replace(line, "(");
            }
            var free = LibraryFree("void Render(RaidThumbLibrary icons, bool on)");
            Assert.IsFalse(lookup.IsMatch(free("s = icons.Find(row.Move) ?? icons.Find(\"guc\");")), "kitaplığın kendi araması");
            foreach (var bad in new[] { "GameObject.Find(\"a\")", "transform.Find(\"a\")", "Shader.Find(\"a\")", "icons.transform.Find(\"a\")", "hud.icons.Find(\"a\")", "icons.Find(\"a\"); root.Find(\"b\")" })
                Assert.IsTrue(lookup.IsMatch(free(bad)), bad + " yakalanır");
            Assert.IsTrue(lookup.IsMatch(LibraryFree("Transform icons;")("icons.Find(\"a\")")), "aynı adlı Transform yakalanır");
            var hits = new List<string>();
            foreach (var file in files)
            {
                var lines = File.ReadAllLines(file); var strip = LibraryFree(string.Join("\n", lines));
                for (int i = 0; i < lines.Length; i++)
                {
                    var line = lines[i].TrimStart();
                    if (line.StartsWith("//", StringComparison.Ordinal)) continue;
                    if (lookup.IsMatch(strip(line))) hits.Add(file.Replace('\\', '/') + ":" + (i + 1) + "  " + line.Trim());
                }
            }
            Assert.IsEmpty(hits, "ada göre arama:\n" + string.Join("\n", hits));
        }

        // ================================================================== D10 · ses

        /// <summary>D10: kol sesi (cue 109, <c>ShiftLever</c>) bankada tek girdi; klibi geliştirici Inspector'da seçer (önce geçici SwitchClack).</summary>
        [Test]
        public void SoundBank_LeverHasItsClip()
        {
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(SoundBankPath);
            Assert.IsNotNull(bank, SoundBankPath);
            Assert.AreEqual(109, (int)Cue.ShiftLever);
            var lever = bank.cues.Where(c => c.cue == Cue.ShiftLever).ToList();
            Assert.AreEqual(1, lever.Count, "cue 109 bankada bir kez");
            Assert.IsNotNull(lever[0].clip, "kolun klibi");
            Assert.That(lever[0].volume, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f));
            Assert.AreEqual(Cue.ShiftLever, SiginakShiftClose.CueOf(ShiftSound.Lever));
        }

        /// <summary>D5 = c: kapanışın kol dışındaki sesleri (107, 108, 110–114) kendi yer tutucu kliplerinde; hiçbiri kolun geçici klibini ödünç almaz.</summary>
        [Test]
        public void SoundBank_ShiftCloseCuesHaveOwnClips()
        {
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(SoundBankPath);
            Assert.IsNotNull(bank, SoundBankPath);
            var clack = bank.Cue(Cue.SwitchClack).clip;
            foreach (var cue in new[] { Cue.ShiftCoverOpen, Cue.ShiftCoverShut, Cue.SlipPrint, Cue.SlipTear, Cue.SlipFile, Cue.ShiftGong, Cue.SlipMouthEmpty })
            {
                Assert.IsNotNull(bank.Cue(cue).clip, cue + ": klip yok (D5 = c)");
                Assert.AreNotSame(clack, bank.Cue(cue).clip, cue.ToString());
            }
        }

        // ================================================================== yardımcılar

        static SiginakTheme Theme()
        {
            var theme = SiginakTheme.Active;
            Assert.IsNotNull(theme, "SiginakTheme (Resources)");
            return theme;
        }

        /// <summary>Odadaki vardiya şalteri (SiginakShift'in; sahnede dolabın kolu da ShiftSwitch, E §0.3).</summary>
        ShiftSwitch RoomSwitch() => Reference<ShiftSwitch>(One<SiginakShift>(), "shiftSwitch");

        static Rev3Model ModelUnder(Transform t, string name)
        {
            var model = t.GetComponentsInChildren<Rev3Model>(true).FirstOrDefault(m => m.ModelName == name);
            Assert.IsNotNull(model, t.name + " altında " + name + " modeli");
            return model;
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

        static void AssertNear(Vector3 expected, Vector3 actual, float tolerance, string what)
        {
            Assert.LessOrEqual(Vector3.Distance(expected, actual), tolerance,
                $"{what}: {actual.x:0.#####}, {actual.y:0.#####}, {actual.z:0.#####} ≠ {expected.x:0.#####}, {expected.y:0.#####}, {expected.z:0.#####}");
        }
    }
}
