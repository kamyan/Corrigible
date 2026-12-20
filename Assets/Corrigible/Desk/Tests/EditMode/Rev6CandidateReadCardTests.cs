using System.IO;
using System.Linq;
using System.Text;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 Aşama 3 · 3.17 (S28, K8A-oku): aday kartının ekran kartı. Veri <see cref="AdmissionSnapshotBuilder.ReadCard"/> ile anlık
    /// görüntüden kurulur (saf, gizli kimlik okunmaz: aynı kademedeki insan ve sızmacıda birebir aynı); sahnede
    /// <c>SiginakHud/Aday okuma kartı</c> tek ve kabul köprüsüne bağlı, teleks şeridinin altında (karartma şeride değmez), kart 700 × 640 ve
    /// +0,7° (Unity'de karşı saat yönü); kayıtlı hâlde kapalı. Görünüm TR ve EN'de sığar, puntolar ≥ 14 px (değer ≥ 20, ad ≥ 40).
    /// Sahne gerektiren testler kullanıcının açık DeskGame'ine dokunmaz (<c>Assert.Ignore</c>); boş sahnede koş.
    /// </summary>
    public sealed class Rev6CandidateReadCardTests
    {
        const string ScenePath = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        const string ViewPath = "Assets/Corrigible/Desk/Scripts/Runtime/Admission/CandidateReadCardView.cs";
        const string BuilderPath = "Assets/Corrigible/Desk/Scripts/Bridge/Siginak/AdmissionSnapshotBuilder.cs";
        const string FocusPath = "Assets/Corrigible/Desk/Scripts/Bridge/Siginak/DocReadFocus.cs";
        const string TurkishOnly = "çğıöşüÇĞİÖŞÜ";

        Scene scene, previous;
        bool opened;

        [SetUp]
        public void Turkish() => DeskLoc.Instance.SetLanguage(DeskLang.Tr);

        [TearDown]
        public void RestoreTurkish() => DeskLoc.Instance.SetLanguage(DeskLang.Tr);

        [OneTimeTearDown]
        public void CloseWithoutSaving()
        {
            if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            opened = false;
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
        }

        void Open()
        {
            if (opened) return;
            var existing = SceneManager.GetSceneByPath(ScenePath);
            if (existing.IsValid() && existing.isLoaded)
                Assert.Ignore("Sahne doğrulaması boş sahne açıkken çalıştırılmalı; kullanıcının açık sahnesine dokunulmadı.");
            previous = SceneManager.GetActiveScene();
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            opened = true;
        }

        T[] All<T>() where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();

        // ---------------------------------------------------------------- kurulum

        static Simulation Game(uint seed = 79, int capacity = 0, double robot = -1)
        {
            var b = new Balance { shelterEventsEnabled = false, planningBoardEnabled = true, liberationAlarmPerShift = 0, admissionKnockMin = 1, admissionKnockMax = 1 };
            if (capacity > 0) b.boardResidentCapacity = capacity;
            if (robot >= 0) b.candidateTier0Robot = b.candidateTier1Robot = b.candidateTier2Robot = robot;
            return Simulation.NewGame(seed, b);
        }

        static Simulation ToGroup(Simulation sim)
        {
            for (int i = 0; i < 8 && sim.Admission.Group.Count == 0; i++)
            {
                var printed = sim.PrintShift();
                Assert.IsTrue(printed.Ok, printed.Msg);
                var filed = sim.FileShift(sim.Board.ReceiptId);
                Assert.IsTrue(filed.Ok, filed.Msg);
            }
            Assert.Greater(sim.Admission.Group.Count, 0, "kurulum: kapıda aday grubu");
            return sim;
        }

        static AdmissionSnapshot Build(Simulation sim) => AdmissionSnapshotBuilder.Build(sim, new AdmissionUi());

        /// <summary>Ekran kartı verisinin bütün alanları (null ile "" ayrılır).</summary>
        static string Dump(CandidateReadCardData d)
        {
            if (d == null) return "null";
            string S(string v) => v == null ? "∅" : "'" + v + "'";
            var sb = new StringBuilder();
            sb.Append(S(d.CandidateId)).Append('|').Append(S(d.Shift)).Append('|').Append(S(d.Name)).Append('|').Append(S(d.Profession)).Append('|')
                .Append(S(d.Stats)).Append('|').Append(S(d.PortraitKey)).Append('|').Append(d.PortraitFlip).Append('|').Append(S(d.Foot)).Append('|')
                .Append(d.Tier).Append('|').Append(string.Join(",", d.TierNames.Select(S))).Append('|');
            foreach (var r in d.Rows) sb.Append('[').Append(S(r.Label)).Append(';').Append(S(r.Value)).Append(';').Append(S(r.Detail)).Append(']');
            sb.Append('|').Append(S(d.AdmitTitle)).Append('|').Append(S(d.AdmitSub)).Append('|').Append(S(d.RejectTitle)).Append('|').Append(S(d.RejectSub))
                .Append('|').Append(S(d.SlipLine)).Append('|').Append(S(d.DismissLine)).Append('|').Append(d.AdmitEnabled).Append('|').Append(d.RejectEnabled)
                .Append('|').Append(d.AdmitImpression == null ? "∅" : string.Join(",", d.AdmitImpression)).Append('|').Append(S(d.AdmitImpressionColor));
            return sb.ToString();
        }

        // ---------------------------------------------------------------- veri

        /// <summary>
        /// Ekran kartı verisi dünyadaki kartla ve grup fişiyle aynı kaynaktan: kimlik, ad, meslek (Core'un Loc.N anahtarı çevrilmiş), beden,
        /// portre, üç kademe adı (kartın <c>TierNames</c>'i), NEDEN = şüphe satırı, GETİRİ/BEDEL yalnız varsa, alt not Core gerekçesi ya da
        /// fişin ipucu, kapı fişi satırı, KABUL izi (<c>ImpressionLines</c>). Kurucu saftır: RNG, komut sayısı ve pano aynı.
        /// </summary>
        [Test]
        public void ReadCardData_FromSnapshot([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = ToGroup(Game());
            uint rng = sim.S.Rng.State;
            int commands = sim.Record.commands.Count;
            string board = JsonUtility.ToJson(sim.Board);
            var s = Build(sim);
            var g = s.Group;
            Assert.IsNotNull(g, "kurulum: grup görüntüsü");
            for (int i = 0; i < g.Cards.Count; i++)
            {
                var c = g.Cards[i];
                var d = AdmissionSnapshotBuilder.ReadCard(s, i, sim.B);
                string at = lang + " kart " + i;
                Assert.IsNotNull(d, at);
                var resident = sim.Admission.Group.Single(a => a.Resident.Id == c.Id).Resident;
                Assert.AreEqual(c.Id, d.CandidateId, at);
                Assert.AreEqual(Loc.F("{0} · kapı", c.Arrived), d.Shift, at);
                Assert.AreEqual(c.Name, d.Name, at);
                Assert.AreEqual(string.IsNullOrEmpty(resident.Profession) ? null : Loc.T(resident.Profession), d.Profession, at + ": meslek");
                Assert.AreEqual(c.Profession, d.Profession, at + ": kartın mesleği");
                Assert.AreEqual(c.Stats, d.Stats, at);
                Assert.AreEqual(c.PortraitKey, d.PortraitKey, at);
                Assert.AreEqual(c.PortraitFlip, d.PortraitFlip, at);
                Assert.AreEqual(c.Tier, d.Tier, at);
                Assert.IsNotNull(c.TierNames, at + ": kartın kademe adları");
                // Ek 4 · E3 10g (kapi_kabul §4): ekran kartında tablonun yazımı ("Kefilli"), dünyadaki kartta büyük harf ("KEFİLLİ")
                for (int t = 0; t < 3; t++)
                {
                    Assert.AreEqual(CandidateData.TierName(t), d.TierNames[t], at + ": ekran kartında kademe adı büyük harfe çevrilmez");
                    Assert.AreEqual(DeskText.Upper(CandidateData.TierName(t)), c.TierNames[t], at + ": dünyadaki kartta büyük harf");
                }
                Assert.AreEqual(DeskLoc.Instance.Ctx("readCard", "NEDEN"), d.Rows[0].Label, at);
                Assert.AreEqual(c.Suspicion, d.Rows[0].Value, at + ": NEDEN = şüphe satırı");
                bool gains = c.Perks.Any(p => !p.Cost), costs = c.Perks.Any(p => p.Cost);
                Assert.AreEqual(1 + (gains ? 1 : 0) + (costs ? 1 : 0), d.Rows.Count, at + ": satır sayısı");
                if (gains)
                {
                    var row = d.Rows[1];
                    Assert.AreEqual(Loc.T("GETİRİ"), row.Label, at);
                    foreach (var p in c.Perks.Where(p => !p.Cost)) StringAssert.Contains(p.Name, row.Value, at + ": " + p.Id);
                }
                if (costs)
                {
                    var row = d.Rows[d.Rows.Count - 1];
                    Assert.AreEqual(Loc.T("BEDEL"), row.Label, at);
                    foreach (var p in c.Perks.Where(p => p.Cost)) StringAssert.Contains(p.Name, row.Value, at + ": " + p.Id);
                }
                Assert.AreEqual(c.ChooseReason ?? g.HintLine, d.Foot, at + ": alt not");
                Assert.AreEqual(Loc.F("kapı fişi: {0}", g.RoomTitle), d.SlipLine, at);
                Assert.AreEqual(Loc.T("sağ tık / ESC: kartı bırak"), d.DismissLine, at);
                Assert.AreEqual(Loc.T("GERİ ÇEVİR"), d.RejectTitle, at);
                Assert.AreEqual(AdmissionSnapshotBuilder.StampCap(StampChoice.Admit), d.AdmitTitle, at);
                Assert.AreEqual(c.CanChoose && !s.Locked, d.AdmitEnabled, at);
                Assert.AreEqual(g.CanPass, d.RejectEnabled, at);
                CollectionAssert.AreEqual(AdmissionSnapshotBuilder.ImpressionLines(StampChoice.Admit, sim.B), d.AdmitImpression, at);
                Assert.AreEqual(AdmissionSnapshotBuilder.StampColorHex(StampChoice.Admit), d.AdmitImpressionColor, at);
            }
            Assert.IsNull(AdmissionSnapshotBuilder.ReadCard(s, g.Cards.Count, sim.B), "olmayan kart");
            Assert.IsNull(AdmissionSnapshotBuilder.ReadCard(s, -1, sim.B));
            Assert.IsNull(AdmissionSnapshotBuilder.ReadCard(null, 0, sim.B));
            Assert.AreEqual(rng, sim.S.Rng.State, "kurucu RNG çekmez");
            Assert.AreEqual(commands, sim.Record.commands.Count, "kurucu komut yazmaz");
            Assert.AreEqual(board, JsonUtility.ToJson(sim.Board), "kurucu panoyu değiştirmez");
        }

        /// <summary>Dolu sığınakta yollanacak kişi işaretlenmeden KABUL soluk ve alt not Core'un gerekçesidir.</summary>
        [Test]
        public void ReadCardData_FullShelter_AdmitDisabled_FootIsCoreReason()
        {
            var sim = ToGroup(Game(capacity: 8));
            var s = Build(sim);
            var d = AdmissionSnapshotBuilder.ReadCard(s, 0, sim.B);
            Assert.IsFalse(d.AdmitEnabled, "işaretsiz KABUL soluk");
            Assert.IsTrue(d.RejectEnabled, "GERİ ÇEVİR açık");
            Assert.IsNotNull(s.Group.Cards[0].ChooseReason, "kurulum: Core gerekçesi");
            Assert.AreEqual(s.Group.Cards[0].ChooseReason, d.Foot);
        }

        /// <summary>
        /// Gizlilik: aynı tohumda sızmacı olasılıkları 0 ve 1 → her kartın ekran kartı verisi birebir aynı (TR ve EN). Kurucu ve görünüm
        /// kaynağı gizli kimliği anmaz.
        /// </summary>
        [Test]
        public void ReadCardData_SameForHumanAndInfiltrator()
        {
            foreach (uint seed in new uint[] { 79, 3, 11 })
            {
                var human = ToGroup(Game(seed, robot: 0));
                var robot = ToGroup(Game(seed, robot: 1));
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(lang);
                    var a = Build(human);
                    var b = Build(robot);
                    Assert.AreEqual(a.Group.Cards.Count, b.Group.Cards.Count);
                    for (int i = 0; i < a.Group.Cards.Count; i++)
                        Assert.AreEqual(Dump(AdmissionSnapshotBuilder.ReadCard(a, i, human.B)), Dump(AdmissionSnapshotBuilder.ReadCard(b, i, robot.B)),
                            "tohum " + seed + " " + lang + " kart " + i);
                }
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            }
            foreach (string path in new[] { BuilderPath, ViewPath })
            {
                Assert.IsTrue(File.Exists(path), path);
                string source = File.ReadAllText(path);
                foreach (string hidden in new[] { "Identity", "Robot" })
                    Assert.IsFalse(source.Contains(hidden), path + ": gizli kimlik anılmaz (" + hidden + ")");
            }
        }

        // ---------------------------------------------------------------- sahne

        /// <summary>
        /// Kayıtlı DeskGame: <c>SiginakHud/Aday okuma kartı</c> tek, <c>SiginakAdmission.readCard</c> ona bağlı, kardeş sırası "Telex
        /// strip"ten önce (şerit üstte çizilir); karartma alt 59 px'i açık bırakır; kart 700 × 640, +0,7°; kapalı kaydedilmiş (alfa 0,
        /// ışın geçirmez); sabit iki yazı DeskLocText; dönük kâğıt yumuşak kenarlı sprite kullanır.
        /// </summary>
        [Test]
        public void Scene_ReadCard_IsWired_UnderTheTelex_ClosedWhenSaved()
        {
            Open();
            var views = All<CandidateReadCardView>();
            Assert.AreEqual(1, views.Length, "tek ekran kartı");
            var view = views[0];
            Assert.AreEqual("Aday okuma kartı", view.name);
            var strip = All<TelexStrip>().Single();
            Assert.AreSame(strip.transform, view.transform.parent, "SiginakHud'un çocuğu");
            Assert.AreSame(strip.StripRect.parent, view.transform.parent, "teleks şeridiyle kardeş");
            Assert.Less(view.transform.GetSiblingIndex(), strip.StripRect.GetSiblingIndex(), "Telex strip'ten önce (şerit üstte)");
            var admission = All<SiginakAdmission>().Single();
            Assert.AreSame(view, new SerializedObject(admission).FindProperty("readCard").objectReferenceValue, "SiginakAdmission.readCard");

            Assert.IsNotNull(view.Group, "CanvasGroup");
            Assert.AreEqual(0f, view.Group.alpha, 1e-6f, "kapalı kaydedilmiş");
            Assert.IsFalse(view.Group.blocksRaycasts, "kayıtlı hâlde ışın geçirmez");
            Assert.IsNotNull(view.Dim, "karartma");
            Assert.AreEqual(59f, view.Dim.rectTransform.offsetMin.y, 0.01f, "karartma teleks şeridine değmez (alt 59 px)");
            Assert.IsTrue(view.Dim.raycastTarget, "karartma dünyaya tık geçirmez");
            Assert.IsNotNull(view.Card, "kart");
            Assert.AreEqual(new Vector2(700, 640), view.Card.sizeDelta);
            Assert.AreEqual(0.7f, Mathf.DeltaAngle(0f, view.Card.localEulerAngles.z), 0.01f, "kart +0,7° (karşı saat yönü)");
            Assert.IsNotNull(view.AdmitButton, "KABUL düğmesi");
            Assert.IsNotNull(view.RejectButton, "GERİ ÇEVİR düğmesi");
            Assert.IsNotNull(view.Portrait, "portre");

            var sources = view.GetComponentsInChildren<DeskLocText>(true).Select(l => l.Source).ToList();
            CollectionAssert.Contains(sources, "KYGA · ADAY KARTI");
            CollectionAssert.Contains(sources, "KADEME");
            // Ek 4 · E3 10g: gölge önceden bulanıklaştırılmış 9 dilim sprite (admission.readCard.shadow.sprite)
            string shadowSprite = SiginakTheme.Active != null ? SiginakTheme.Active.Text("admission.readCard.shadow.sprite") : null;
            foreach (var img in view.Card.GetComponentsInChildren<Image>(true))
                if (img.sprite != null)
                    Assert.IsTrue(img.sprite.name.EndsWith("_aa") || img.sprite.name == "ui_fill_r8" || img.sprite.name == shadowSprite,
                        "dönük kartta yumuşak kenar: " + img.name + " = " + img.sprite.name);
            var shadowImg = (Image)new SerializedObject(view).FindProperty("shadow").objectReferenceValue;
            Assert.IsNotNull(shadowImg, "gölge");
            Assert.AreEqual(shadowSprite, shadowImg.sprite != null ? shadowImg.sprite.name : null, "gölge sprite'ı (Ek 4 · E3 10g)");
            Assert.AreEqual(Image.Type.Sliced, shadowImg.type, "9 dilim");
        }

        /// <summary>
        /// Ek 4 · E3 10g (kapi_kabul §4; kfix.js:39–64): ekran kartının tasarıma uyan sabitleri <c>admission.readCard.layout</c>'tan
        /// (ad ve meslek kutusu, satır etiketinin kayması, satır çizgileri ve adım 54, alt not, düğme başlık/alt satır, kapı fişi satırı), yazı
        /// rolleri (künye harf aralığı 0,1333 em, vardiya satırı kendi rolü 0,0667 em, ad 0,05 em; font varlığı ve punto rolden) ve gölge
        /// (sprite kutudan padPx taşar, dyPx aşağı, alfa doğrusal karışımda 1 − (1 − α)^k). Kademe adları tablonun yazımıyla.
        /// </summary>
        [Test]
        public void View_E3Step10_DesignLayout()
        {
            Open();
            var view = All<CandidateReadCardView>().Single();
            var theme = SiginakTheme.Active;
            Assert.IsNotNull(theme);
            float L(string k) { Assert.IsTrue(theme.TryNumber("admission.readCard.layout." + k, out float v), "token admission.readCard.layout." + k); return v; }
            var sim = ToGroup(Game());
            var s = Build(sim);
            var d = AdmissionSnapshotBuilder.ReadCard(s, 0, sim.B);
            view.Show(d, false);
            try
            {
                var so = new SerializedObject(view);
                T F<T>(string name) where T : UnityEngine.Object => (T)so.FindProperty(name).objectReferenceValue;
                float Top(Component c) => -((RectTransform)c.transform).anchoredPosition.y;
                Assert.AreEqual(L("nameY"), Top(view.NameText), 0.01f, "ad kutusunun üstü");
                Assert.AreEqual(L("jobY"), Top(F<TMPro.TMP_Text>("professionText")), 0.01f, "meslek kutusunun üstü");
                Assert.AreEqual(L("footY"), Top(view.Foot), 0.01f, "alt not");
                var rows = so.FindProperty("rows");
                var label0 = (TMPro.TMP_Text)rows.GetArrayElementAtIndex(0).FindPropertyRelative("label").objectReferenceValue;
                Assert.AreEqual(414f + L("labelDropPx"), Top(label0), 0.01f, "ilk satır etiketi (RowsTop + kayma)");
                Assert.AreEqual(414f - 4f, Top(view.RowValue(0)), 0.01f, "değer kutusu yerinde (RowsTop − ValueRise)");
                var rule0 = (Image)rows.GetArrayElementAtIndex(0).FindPropertyRelative("rule").objectReferenceValue;
                float valueBottom = Top(view.RowValue(0)) + ((RectTransform)view.RowValue(0).transform).sizeDelta.y;
                Assert.AreEqual(Mathf.Max(414f + 18f, valueBottom) + L("ruleGap"), Top(rule0), 0.01f, "satır çizgisi değerin altında ruleGap");
                if (d.Rows.Count > 1 && string.IsNullOrEmpty(d.Rows[0].Detail))
                {
                    var label1 = (TMPro.TMP_Text)rows.GetArrayElementAtIndex(1).FindPropertyRelative("label").objectReferenceValue;
                    Assert.AreEqual(Top(rule0) + 1f + L("rowGapAfterRule") + L("labelDropPx"), Top(label1), 0.01f, "sonraki satır: çizgi + 1 + rowGapAfterRule");
                }
                Assert.AreEqual(27f + 6f, L("ruleGap") + L("rowGapAfterRule"), 1e-3f, "satır adımı 54 px korunur (ruleGap + rowGapAfterRule 1.4'teki gibi 33)");
                var admit = so.FindProperty("admit");
                var admitTitle = (TMPro.TMP_Text)admit.FindPropertyRelative("title").objectReferenceValue;
                var admitSub = (TMPro.TMP_Text)admit.FindPropertyRelative("sub").objectReferenceValue;
                Assert.AreEqual(L("buttonTitleY"), Top(admitTitle), 0.01f, "düğme başlığı");
                Assert.AreEqual(L("buttonSubY"), Top(admitSub), 0.01f, "düğme alt satırı");
                var slipLine = F<TMPro.TMP_Text>("slipLine");
                if (slipLine.gameObject.activeSelf)
                    Assert.AreEqual(new Vector2(L("slipCentre[0]"), L("slipCentre[1]")), ((RectTransform)slipLine.transform).anchoredPosition, "kapı fişi satırı");
                // yazı rolleri (font varlığı ve punto kaynak testi)
                Assert.IsTrue(theme.TryType("readCardHead", out var head) && Mathf.Abs(head.letterSpacingEm - 0.1333f) < 1e-4f, "künye 2 px aralık");
                Assert.IsTrue(theme.TryType("readCardShift", out var shiftRole) && Mathf.Abs(shiftRole.letterSpacingEm - 0.0667f) < 1e-4f && shiftRole.size == 15, "vardiya rolü");
                Assert.IsTrue(theme.TryType("readCardName", out var nameRole) && Mathf.Abs(nameRole.letterSpacingEm - 0.05f) < 1e-4f && nameRole.size == 40, "ad 2 px aralık");
                Assert.AreEqual(head.letterSpacingEm * 100f, F<TMPro.TMP_Text>("head").characterSpacing, 0.01f, "künyeye uygulandı");
                Assert.AreEqual(nameRole.letterSpacingEm * 100f, view.NameText.characterSpacing, 0.01f, "ada uygulandı");
                var shift = F<TMPro.TMP_Text>("shift");
                Assert.AreEqual(shiftRole.letterSpacingEm * 100f, shift.characterSpacing, 0.01f, "vardiya satırına kendi rolü");
                Assert.AreEqual(DeskTheme.Active.Font(DeskFont.CpBold), shift.font, "vardiya CP 700");
                // gölge
                var shadow = F<Image>("shadow");
                float pad = theme.NumberOf("admission.readCard.shadow.padPx", -1f), dy = theme.NumberOf("admission.readCard.shadow.dyPx", 0f);
                Assert.GreaterOrEqual(pad, 0f, "admission.readCard.shadow.padPx");
                var rt = (RectTransform)shadow.transform;
                Assert.AreEqual(new Vector2(-pad, pad - dy), rt.anchoredPosition, "gölge kutudan pad taşar, dy aşağı");
                Assert.AreEqual(new Vector2(700f + 2f * pad, 640f + 2f * pad), rt.sizeDelta);
                float a = theme.NumberOf("admission.readCard.shadow.alpha", 0f), k = theme.NumberOf("admission.readCard.shadow.linearK", 1f);
                Assert.AreEqual(0.6f, a, 1e-4f, "tasarımın α 0,6");
                Assert.AreEqual(1f - Mathf.Pow(1f - a, k), shadow.color.a, 1e-4f, "doğrusal karışıma uyarlanmış alfa");
                // kademe adları
                for (int t = 0; t < 3; t++) Assert.AreEqual(CandidateData.TierName(t), view.TierText(t).text, "kademe " + t);
            }
            finally { view.Hide(false); }
        }

        /// <summary>
        /// Sahnedeki görünüm, tohum 1–40'ın ilk grubundaki her kart için TR ve EN'de sığar (<c>!Overflowing</c>); EN'de Türkçe harf yok (ad
        /// hariç); yazılar ≥ 14 px, değer ≥ 20 px, ad ≥ 40 px (Overlay, 1080p tasarım pikseli).
        /// </summary>
        [Test]
        public void View_FitsTrAndEn()
        {
            Open();
            var view = All<CandidateReadCardView>().Single();
            int checkedCards = 0, degraded = 0;
            for (uint seed = 1; seed <= 40; seed++)
            {
                var sim = ToGroup(Game(seed));
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(lang);
                    var s = Build(sim);
                    for (int i = 0; i < s.Group.Cards.Count; i++)
                    {
                        string at = "tohum " + seed + " " + lang + " kart " + i;
                        var d = AdmissionSnapshotBuilder.ReadCard(s, i, sim.B);
                        view.Show(d, false);
                        Assert.IsTrue(view.IsOpen, at);
                        Assert.IsFalse(view.Overflowing, at + ": taşma");
                        if (view.Degraded) degraded++;
                        Assert.GreaterOrEqual(view.NameText.fontSize, 40f - 0.01f, at + ": ad ≥ 40 px");
                        for (int r = 0; r < d.Rows.Count; r++)
                            Assert.GreaterOrEqual(view.RowValue(r).fontSize, 20f - 0.01f, at + ": değer ≥ 20 px");
                        foreach (var t in view.Texts.Where(x => x.gameObject.activeInHierarchy && !string.IsNullOrEmpty(x.text)))
                        {
                            Assert.GreaterOrEqual(t.fontSize, 14f - 0.01f, at + ": " + t.name + " ≥ 14 px");
                            if (lang != DeskLang.En) continue;
                            var loc = t.GetComponent<DeskLocText>();
                            string text = loc != null ? DeskLoc.Instance.T(loc.Source) : t.text;
                            foreach (var a in sim.Admission.Group) text = text.Replace(a.Resident.Name, "");
                            foreach (var p in sim.Board.People) text = text.Replace(p.Name, "");
                            Assert.IsFalse(text.Any(ch => TurkishOnly.IndexOf(ch) >= 0), at + ": EN'de Türkçe harf: " + t.name + " = " + t.text);
                        }
                        checkedCards++;
                    }
                }
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            }
            view.Hide(false);
            Assert.GreaterOrEqual(checkedCards, 80, "örnek sayısı (40 tohum × 2 dil × en az 1 kart)");
            Debug.Log("[Rev6CandidateReadCardTests] " + checkedCards + " kart, ayrıntısız (Degraded) " + degraded);
        }

        // ---------------------------------------------------------------- kaynak

        /// <summary>AGENTS kural 5 ve 9: görünüm ad aramaz ve <c>Loc</c> çağırmaz (metinler çevrilmiş gelir); K8D köprüsü ad aramaz.</summary>
        [Test]
        public void RuntimeFiles_NoNameLookup_NoLoc()
        {
            var banned = new[] { "Find(\"", "GameObject.Find", "FindObjectOfType", "FindObjectsOfType", "FindFirstObjectByType", "FindAnyObjectByType" };
            foreach (string path in new[] { ViewPath, FocusPath })
            {
                Assert.IsTrue(File.Exists(path), path);
                string source = File.ReadAllText(path);
                foreach (string b in banned) Assert.IsFalse(source.Contains(b), path + ": " + b);
            }
            string view = File.ReadAllText(ViewPath);
            foreach (string b in new[] { "Loc.T(", "Loc.F(", "Loc.N(" }) Assert.IsFalse(view.Contains(b), ViewPath + ": " + b);
        }
    }
}
