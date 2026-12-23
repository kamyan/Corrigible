using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 Aşama 3 · 3.10 (K23): görev fişi 600 × 944 sabit kâğıt (space.slipW, space.slipH); eylem bloğunun önündeki esnek boşluk
    /// düğmeyi kâğıdın altında tutar; sektör satırları başlıktaki 01/02/03 kutularına indi (damga sözcüğü, ad ve tür üzerine gelmede);
    /// SAHA değerleri sarar; bilgi fişi içerik boyunda; kartlı oyunda pay space.slipAt (52, 67; E3 4r'de 62'den). En kötü emir ve kuşatma fişi iki dilde
    /// kâğıda sığar (punto küçülmez; <see cref="OperationSlip.Overflowing"/>). Sahne additive açılır, EditMode'da Awake koşmaz: veride
    /// KADRO seçici (Pick) boş (kartlı oyunda zaten doldurulmaz).
    /// </summary>
    public sealed class Rev6MissionSlipTests
    {
        const string ScenePath = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";

        [TearDown]
        public void RestoreTurkish() => Loc.SetLanguage(Loc.Turkish);

        static T One<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).Single();

        static T Ref<T>(SerializedObject so, string field) where T : Object => (T)so.FindProperty(field).objectReferenceValue;

        static void InScene(System.Action<Scene, OperationSlip, SerializedObject> body)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var slip = One<OperationSlip>(scene);
                body(scene, slip, new SerializedObject(slip));
            }
            finally
            {
                Loc.SetLanguage(Loc.Turkish);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        static IEnumerable<string> Languages()
        {
            var table = Loc.ParseTable(File.ReadAllText("Assets/Corrigible/Resources/Localization/strings.txt"));
            foreach (var lang in Loc.Languages)
            {
                Loc.SetLanguage(lang, lang == Loc.Turkish ? null : table[lang]);
                yield return lang;
            }
        }

        // ---------------------------------------------------------------- veri

        static SlipField TwoLine(string glyph, string label, string a, string b, int tier = 0) =>
            new SlipField { Glyph = glyph, Label = label, Value = string.Join("\n", a, b), Tier = tier, HoverTitle = label, HoverLine = a };

        static void Sectors(OperationSlipData d, bool siege)
        {
            d.Sectors.Add(new SlipSector { No = "01", Name = Loc.T("Kablo galerisi"), Kind = Loc.T("YAĞMA"), Mark = SectorMark.Retaken, Siege = siege });
            d.Sectors.Add(new SlipSector { No = "02", Name = Loc.T("Sunucu salonu"), Kind = Loc.T("SUNUCU"), Mark = siege ? SectorMark.Locked : SectorMark.Ready, Highlight = !siege });
            d.Sectors.Add(new SlipSector { No = "03", Name = Loc.T("Uydu bağlantı odası"), Kind = Loc.T("SUNUCU"), Mark = SectorMark.Locked, Hover = Loc.T("KİLİTLİ") });
        }

        static void Members(OperationSlipData d)
        {
            string[] names = { "Anneliese Kowalczyk-Brandt", "Bartholomew Okonkwo-Laurent", "Konstantina Papadopoulou" };
            string[] jobs = { Loc.T("Teknisyen"), Loc.T("EMP uzmanı"), Loc.T("Teknisyen") };
            for (int i = 0; i < 3; i++)
                d.Members.Add(new SlipMember
                {
                    Letter = "T", Hp = "3/3", PersonId = "p" + i, Name = names[i], Profession = jobs[i],
                    Stats = "CAN 3/3 · HAR 3 · GÜÇ 2 · ODAK 2", Equipment = Loc.T("Tel örgü"),
                    Slots = new[] { Loc.T("Tel örgü"), Loc.T("Kalas duvar"), Loc.T("Koku yayıcı") }, Health = 3, MaxHealth = 3, Hover = names[i],
                });
        }

        static void Fields(OperationSlipData d)
        {
            d.Fields.Add(TwoLine("ic_bolt_s", Loc.T("OLAY"), Loc.T("Hidrolik yağ sızıntısı"), Loc.T("Kriyo soğutma hattı")));
            d.Fields.Add(TwoLine("ic_bolt_s", Loc.T("İMZA"), Loc.T("Kaynak robotu kolu"), Loc.T("Vardiya turnikeleri")));
            d.Fields.Add(new SlipField { Glyph = "ic_bolt_s", Label = Loc.T("TEHDİT"), Value = "3/4", Tier = 3, HoverTitle = Loc.T("TEHDİT"), HoverLine = "3/4" });
            d.Fields.Add(new SlipField { Glyph = "ic_robot_s", Label = Loc.T("ÖNLEM"), Value = Loc.T("Kablo galerisi"), Alert = true, HoverTitle = Loc.T("ÖNLEM"), HoverLine = Loc.T("Kablo galerisi") });
            d.Fields.Add(new SlipField { Glyph = "ic_shield_s", Label = Loc.T("KAZANIM"), Value = Loc.T("Tel örgü"), HoverTitle = Loc.T("KAZANIM"), HoverLine = Loc.T("Koku yayıcı") });
        }

        /// <summary>
        /// En kötü emir fişi: beş SAHA satırı (Ek 4 · E3 4d, cevap Q7: değer yalnız ad; tasarımdaki gibi ikisi iki satırlı), iki satırlı görev
        /// (Mars ikmali; kartlı fişte gizli), beş ödül, üç kişi, devre dışı düğme ve kısa gerekçe. Önce beşi de iki satırlıydı (eski "ad: açıklama"
        /// düzeni); fon 23 Aralık 2026'da kalkana dek altı ödül (FON dahil) ve yetersiz fon satırı vardı.
        /// </summary>
        static OperationSlipData Order()
        {
            var d = new OperationSlipData
            {
                Planning = true, RegionId = "mars", Code = "KYGA · HAREKÂT FORMU · OP-12 · V.031", Region = "KUZEY VE ORTA AMERİKA",
                Building = Loc.T("Yörünge istasyonu"), Progress = "SEKTÖRLER 2/3",
                TaskHead = Loc.F("GÖREV · {0:00} {1}", 2, "KENETLENME KİLİDİ"),
                Task = Loc.T("İkmal sandığını yağmala; ekibi kilide ulaştır. Ağırlık yok: itilen süzülür; fırtınada siperde dur."),
                Cost = Loc.T("1 vardiya"),
                TeamName = Loc.T("SAHA KADROSU"), TeamStamp = Loc.T("KADRO EKSİK · PANOYU DÜZENLE"),
                HasAction = true, Action = Loc.T("BASKIN EMRİ VER"),
                ActionState = SlipActionState.Disabled, ActionNote = Loc.T("KADRO EKSİK"), Reason = Loc.T("KADRO EKSİK · PANOYU DÜZENLE"),
            };
            Fields(d);
            Sectors(d, false);
            foreach (var unit in new[] { Loc.T("erzak"), Loc.T("metal"), Loc.T("devre"), Loc.T("kumaş"), Loc.T("kimyasal") })
                d.Rewards.Add(new SlipReward { Amount = "+12", Unit = unit });
            Members(d);
            return d;
        }

        /// <summary>En kötü kuşatma fişi: beş iki satırlı SAHA, iki satırlı savunma görevi, ödülsüz, üç kişi, SAVUN + BIRAK, devre dışı.</summary>
        static OperationSlipData Siege()
        {
            var d = new OperationSlipData
            {
                Planning = true, Siege = true, RegionId = "weu", Code = "KYGA · HAREKÂT FORMU · OP-07 · V.019", Region = "BATI AVRUPA",
                Building = Loc.T("Devlet arşivi"), Progress = "SEKTÖRLER 3/3",
                TaskHead = Loc.F("SAVUNMA · {0:00} {1}", 1, "KABLO GALERİSİ"),
                Task = Loc.F("Kanadı savun: {0} dalgayı durdur, telsiz istasyonlarını koru. Bırakırsan kanat düşer, güven −{1}.", 3, 1),
                Cost = FacilityDefenseText.Cost,
                TeamName = Loc.T("SAHA KADROSU"), TeamStamp = Loc.T("KADRO EKSİK · PANOYU DÜZENLE"),
                HasAction = true, Action = FacilityDefenseText.DefendAction, ActionCost = Loc.F("{0} dalga", 3),
                ActionState = SlipActionState.Disabled, ActionNote = Loc.T("KADRO EKSİK"),
                HasYield = true, YieldEnabled = true, Yield = FacilityDefenseText.YieldAction, YieldCost = Loc.F("güven −{0}", 1),
            };
            Fields(d);
            Sectors(d, true);
            Members(d);
            return d;
        }

        static OperationSlipData Info()
        {
            var d = new OperationSlipData
            {
                RegionId = "afr", Code = "KYGA · HAREKÂT FORMU · OP-03 · V.007", Region = "AFRİKA", Building = Loc.T("Devlet arşivi"),
                Progress = "SEKTÖRLER 0/3", Info = Loc.T("Cephe açmak için komşusunu özgürleştir."),
            };
            d.Fields.Add(new SlipField { Glyph = "ic_bolt_s", Label = Loc.T("BÖLGE"), Value = Loc.T("Kablo galerisi") });
            d.Fields.Add(new SlipField { Glyph = "ic_bolt_s", Label = Loc.T("TEHDİT"), Value = "2/4", Tier = 2 });
            Sectors(d, false);
            return d;
        }

        static Rect LocalRect(RectTransform paper, RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            var pts = c.Select(w => (Vector2)paper.InverseTransformPoint(w)).ToList();
            return Rect.MinMaxRect(pts.Min(p => p.x), pts.Min(p => p.y), pts.Max(p => p.x), pts.Max(p => p.y));
        }

        static bool Inside(Rect outer, Rect inner, float tol = 0.5f) =>
            inner.xMin >= outer.xMin - tol && inner.xMax <= outer.xMax + tol && inner.yMin >= outer.yMin - tol && inner.yMax <= outer.yMax + tol;

        // ---------------------------------------------------------------- sahne

        [Test]
        public void DeskGameScene_SlipIsFixed600x944_SpacerBeforeAction_BoxesInHead()
        {
            InScene((scene, slip, so) =>
            {
                var paper = Ref<RectTransform>(so, "paper");
                Assert.AreEqual(new Vector2(600, 944), paper.sizeDelta, "sahnede sabit kâğıt");
                var fitter = Ref<ContentSizeFitter>(so, "fitter");
                Assert.IsNotNull(fitter, "fitter bağlı");
                Assert.AreSame(paper.GetComponent<ContentSizeFitter>(), fitter);
                Assert.IsFalse(fitter.enabled, "eylemli fiş sabit: içerik boyu kapalı kaydedilir (bilgi fişinde kod açar)");

                var spacer = Ref<LayoutElement>(so, "actionSpacer");
                var actionBlock = Ref<GameObject>(so, "actionBlock");
                Assert.IsNotNull(spacer, "actionSpacer bağlı");
                Assert.AreSame(paper, spacer.transform.parent);
                Assert.AreEqual(1f, spacer.flexibleHeight, "esnek boşluk");
                Assert.AreEqual(0f, spacer.preferredHeight);
                Assert.IsFalse(spacer.ignoreLayout);
                Assert.AreEqual(actionBlock.transform.GetSiblingIndex() - 1, spacer.transform.GetSiblingIndex(), "boşluk Action'ın hemen önünde");

                foreach (var n in new[] { "Sector 1", "Sector 2", "Sector 3" }) Assert.IsNull(paper.Find(n), "sektör satırı kalktı: " + n);

                var head = paper.Find("Head");
                var tag = new SerializedObject(Ref<UiHoverTarget>(so, "buildingHover")).FindProperty("hoverTag").objectReferenceValue;
                Assert.IsNotNull(tag);
                var boxes = so.FindProperty("sectorBoxes");
                Assert.AreEqual(3, boxes.arraySize, "01/02/03");
                for (int i = 0; i < 3; i++)
                {
                    var e = boxes.GetArrayElementAtIndex(i);
                    foreach (var f in new[] { "root", "back", "mark", "frame", "no", "hover" })
                        Assert.IsNotNull(e.FindPropertyRelative(f).objectReferenceValue, "kutu " + i + "." + f);
                    var root = (RectTransform)e.FindPropertyRelative("root").objectReferenceValue;
                    Assert.AreEqual("Sector boxes", root.parent.name);
                    Assert.AreSame(head, root.parent.parent, "kutular başlıkta");
                    Assert.IsTrue(root.parent.GetComponent<LayoutElement>().ignoreLayout, "kutular başlığın düzenine girmez");
                    var no = (TMP_Text)e.FindPropertyRelative("no").objectReferenceValue;
                    Assert.GreaterOrEqual(no.fontSize, 14f, "kutu no");
                    Assert.IsFalse(no.raycastTarget);
                    var hover = (UiHoverTarget)e.FindPropertyRelative("hover").objectReferenceValue;
                    Assert.AreSame(tag, new SerializedObject(hover).FindProperty("hoverTag").objectReferenceValue, "ortak üzerine gelme etiketi");
                    Assert.IsTrue(hover.GetComponent<Image>().raycastTarget, "kutu üzerine gelme hedefi");
                    var frame = (Image)e.FindPropertyRelative("frame").objectReferenceValue;
                    StringAssert.EndsWith(SiginakSpriteManifest.SoftSuffix, frame.sprite.name, "dönük kâğıtta yumuşak kenar");
                }

                var fields = so.FindProperty("fields");
                Assert.AreEqual(LiberationMapBuilder.SlipFieldsMax, fields.arraySize);
                for (int i = 0; i < fields.arraySize; i++)
                {
                    var e = fields.GetArrayElementAtIndex(i);
                    var value = (TMP_Text)e.FindPropertyRelative("value").objectReferenceValue;
                    var label = (TMP_Text)e.FindPropertyRelative("label").objectReferenceValue;
                    Assert.AreEqual(TextWrappingModes.Normal, value.textWrappingMode, "SAHA değeri sarar " + i);
                    // Ek 4 · E3 4d (tasarım K23): satır simgesiz ve düzen grupsuz; etiket ve değer satırın içinde mutlak (değer sütunu kodda,
                    // papers.k23.slip.labelColPx ya da en uzun etiket + 24), satır 40 px (ek satır başına 23 px; yüksekliği kod yazar)
                    var rowGo = (GameObject)e.FindPropertyRelative("root").objectReferenceValue;
                    var row = rowGo.GetComponent<LayoutElement>();
                    Assert.AreSame(row, e.FindPropertyRelative("row").objectReferenceValue, "satırın LayoutElement'i bağlı " + i);
                    Assert.AreEqual(SiginakTheme.Active.NumberOf("papers.k23.slip.rowPx", 0), row.minHeight, "satır en az rowPx " + i);
                    Assert.IsNull(rowGo.GetComponent<HorizontalLayoutGroup>(), "satırda düzen grubu yok " + i);
                    Assert.IsNull(label.GetComponent<LayoutElement>(), "etiket mutlak " + i);
                    Assert.IsFalse(((Image)e.FindPropertyRelative("glyph").objectReferenceValue).gameObject.activeSelf, "simge gizli " + i);
                    Assert.IsNotNull(e.FindPropertyRelative("rule").objectReferenceValue, "satır ayracı " + i);
                }

                var members = so.FindProperty("planningMembers");
                Assert.AreEqual(3, members.arraySize);
                for (int i = 0; i < members.arraySize; i++)
                {
                    var face = (FieldMemberFace)members.GetArrayElementAtIndex(i).objectReferenceValue;
                    // Ek 4 · E3 4d (tasarım K23): ad ve meslek aynı satırda (sol üst çapalı), sağda CAN ve HAR · GÜÇ (sağ üst çapalı), rol diski
                    var fso = new SerializedObject(face);
                    Assert.IsTrue(fso.FindProperty("inlineProfession").boolValue, face.name + ": ad · meslek");
                    foreach (var f in new[] { "disc", "hpLine", "moveLine", "profession", "personName", "equipment" })
                        Assert.IsNotNull(fso.FindProperty(f).objectReferenceValue, face.name + "." + f);
                    foreach (var n in new[] { "Ad", "Meslek", "Teçhizat" })
                    {
                        var rt = (RectTransform)face.transform.Find(n);
                        Assert.IsNotNull(rt, face.name + "/" + n);
                        Assert.AreEqual(new Vector2(0, 1), rt.anchorMin, face.name + "/" + n);
                    }
                    foreach (var n in new[] { "Can", "Hareket" })
                        Assert.AreEqual(new Vector2(1, 1), ((RectTransform)face.transform.Find(n)).anchorMin, face.name + "/" + n + " sağa dayalı");
                }
            });
        }

        /// <summary>K3 onay fişinin kural ve gerekçe yazısı, kadro raporunun durum ve kalıcı ölüm uyarısı ≥ 18 px (Rev6 okunurluk).</summary>
        [Test]
        public void DeskGameScene_FrontSlipAndSquadReportText_AtLeast18()
        {
            InScene((scene, slip, so) =>
            {
                var front = new SerializedObject(One<FrontSlip>(scene));
                foreach (var f in new[] { "rule", "reason" }) Assert.GreaterOrEqual(Ref<TMP_Text>(front, f).fontSize, 18f, "Front slip " + f);
                var report = new SerializedObject(One<SquadReportSlip>(scene));
                var rows = report.FindProperty("rows");
                for (int i = 0; i < rows.arraySize; i++)
                    Assert.GreaterOrEqual(((TMP_Text)rows.GetArrayElementAtIndex(i).FindPropertyRelative("status").objectReferenceValue).fontSize, 18f, "rapor durumu " + i);
                var warning = Ref<TMP_Text>(report, "warning");
                Assert.GreaterOrEqual(warning.fontSize, 18f, "kalıcı ölüm uyarısı");
                var le = warning.GetComponent<LayoutElement>();
                if (le != null && le.preferredHeight > 0) Assert.GreaterOrEqual(le.preferredHeight, 48f, "uyarının satırı 18 px'e göre");
            });
        }

        // ---------------------------------------------------------------- çizim

        [Test]
        public void WorstCase_FitsTheFixedPaper_InBothLanguages()
        {
            InScene((scene, slip, so) =>
            {
                var paper = Ref<RectTransform>(so, "paper");
                var action = (RectTransform)Ref<Button>(so, "action").transform;
                var yieldAction = (RectTransform)Ref<Button>(so, "yieldAction").transform;
                var theme = SiginakTheme.Active;
                float top = theme.NumberOf("space.slipAt[1]", 62), height = theme.NumberOf("space.slipH", 944);
                var bad = new List<string>();
                foreach (var lang in Languages())
                    foreach (var (name, data) in new[] { ("emir", Order()), ("kuşatma", Siege()) })
                    {
                        slip.Show(data, false);
                        Debug.Log("Rev6 3.10 fiş " + lang + " " + name + ": içerik " + slip.ContentHeight + " / kâğıt " + paper.rect.height);
                        Assert.IsTrue(slip.FixedHeight, name);
                        Assert.AreEqual(height, paper.rect.height, 0.5f, lang + " " + name + ": sabit yükseklik");
                        Assert.AreEqual(theme.NumberOf(Loc.IsSource ? "space.slipW.tr" : "space.slipW.en", 600), paper.rect.width, 0.5f, lang + " " + name + ": genişlik");
                        if (slip.Overflowing) bad.Add(lang + " " + name + ": içerik " + slip.ContentHeight + " > " + paper.rect.height);
                        if (!Inside(paper.rect, LocalRect(paper, action))) bad.Add(lang + " " + name + ": düğme kâğıdın dışında " + LocalRect(paper, action));
                        if (data.HasYield && !Inside(paper.rect, LocalRect(paper, yieldAction))) bad.Add(lang + " " + name + ": BIRAK kâğıdın dışında " + LocalRect(paper, yieldAction));
                        Assert.IsTrue(action.gameObject.activeInHierarchy, name);
                        Assert.AreEqual(data.HasYield, yieldAction.gameObject.activeInHierarchy, name);
                        // Ek 4 · E3 4r: fiş harita pozunda sayaç plakalarının altında başlar (slipAt[1] 62 → 67); alt kenar, üst orta pivotun
                        // çevresindeki dönüşün indirdiği köşe dahil, teleks şeridinin (1021) en az 5 px üstünde (eski sav 62 + 944 ≤ 1006,5)
                        float sag = paper.rect.width / 2 * Mathf.Abs(Mathf.Sin(paper.localEulerAngles.z * Mathf.Deg2Rad));
                        Assert.LessOrEqual(top + paper.rect.height * Mathf.Cos(paper.localEulerAngles.z * Mathf.Deg2Rad) + sag, 1021f - 5f, "alt kenar teleks şeridinin (1021) üstünde");
                        slip.Hide();
                    }
                Assert.IsEmpty(bad, string.Join("\n", bad));
            });
        }

        /// <summary>
        /// Ek 4 · E3 4d (tasarım K23, cevap Q7): kartlı fişin yeni düzeni iki dilde. Sağda vardiya (sağ kenarı papers.k23.slip.x.versionRight),
        /// × ve ilerleme satırı gizli, GÖREV bloğu gizli; değer sütunu kuraldan (iki dilde 153,8); hazırken HAZIR gizli, eksikken görünür; boş
        /// ANALİST NOTU kutusu sığdığında görünür; düğmede bedel yok; ÖDÜL öğeleri tek satırda ("FON +10,0 · …", sıfır yazılmaz); kadro
        /// satırında rol diski rengi ve CAN satırı (eksikse hpHurt); çift başlık çizgisi report.head.rule.
        /// </summary>
        [Test]
        public void E3Step4d_DesignSlip_InBothLanguages()
        {
            InScene((scene, slip, so) =>
            {
                var t = SiginakTheme.Active;
                var paper = Ref<RectTransform>(so, "paper");
                foreach (var lang in Languages())
                {
                    var d = Order();
                    d.Fields.RemoveRange(1, d.Fields.Count - 1);
                    d.Fields.Add(new SlipField { Label = Loc.T("İMZA"), Value = Loc.T("Kaynak robotu kolu") });
                    d.Code = Loc.F("{0} · {1}", "KYGA", Loc.T("GÖREV FİŞİ"));
                    d.Version = Loc.F("V.{0:000}", 14);
                    d.ActionState = SlipActionState.Ready; d.ActionNote = null;
                    d.TeamReady = true; d.TeamStamp = Loc.T("HAZIR");
                    d.Rewards.Clear();
                    d.Rewards.Add(new SlipReward { Amount = "+10,0", Unit = Loc.T("devre") });
                    d.Rewards.Add(new SlipReward { Amount = "+0,0", Unit = Loc.T("erzak"), Zero = true });
                    d.Rewards.Add(new SlipReward { Amount = "+3,0", Unit = Loc.T("metal") });
                    string[] roles = { "tek", "emp", "ana" };
                    for (int i = 0; i < d.Members.Count; i++)
                    {
                        var m = d.Members[i];
                        m.Name = new[] { "Agnes", "Walter", "Quinn" }[i];
                        m.Role = roles[i]; m.Hurt = i == 2;
                        m.HpLine = Loc.F("CAN {0}", Loc.F("{0}/{1}", i == 2 ? 3 : 4, 4));
                        m.MoveLine = Loc.F("{0} · {1}", Loc.F("{0} {1}", Loc.T("HAR"), 2), Loc.F("{0} {1}", Loc.T("GÜÇ"), 1));
                    }
                    slip.Show(d, false);
                    var version = Ref<TMP_Text>(so, "version");
                    Assert.IsTrue(version.gameObject.activeInHierarchy, lang + ": vardiya");
                    Assert.AreEqual(d.Version, version.text);
                    float right = paper.InverseTransformPoint(version.rectTransform.TransformPoint(new Vector3(version.rectTransform.rect.xMax, 0))).x + paper.rect.width * 0.5f;
                    Assert.AreEqual(t.NumberOf("papers.k23.slip.x.versionRight", 0), right, 0.5f, "vardiya sağ kenarı");
                    Assert.IsFalse(Ref<Button>(so, "close").gameObject.activeInHierarchy, "× gizli (Esc, harita dışı tık, poz değişimi kapatır)");
                    Assert.IsFalse(Ref<TMP_Text>(so, "progress").gameObject.activeInHierarchy, "ilerleme satırı gizli");
                    Assert.IsFalse(Ref<GameObject>(so, "taskBlock").activeInHierarchy, "GÖREV bloğu gizli");
                    Assert.IsFalse(Ref<TMP_Text>(so, "planningStamp").gameObject.activeInHierarchy, "hazırken HAZIR gizli");
                    Assert.IsTrue(Ref<GameObject>(so, "analystNote").activeInHierarchy, "ANALİST NOTU kutusu");
                    Assert.AreEqual("", Ref<TMP_Text>(so, "analystText").text, "S5: alan boş");
                    Assert.IsFalse(Ref<TMP_Text>(so, "actionCost").gameObject.activeInHierarchy, "düğmede bedel yok");
                    Assert.AreEqual(Loc.F("{0} · {1}", Loc.F("{0} {1}", DeskText.Upper(Loc.T("devre")), "+10,0"), Loc.F("{0} {1}", DeskText.Upper(Loc.T("metal")), "+3,0")),
                        Ref<TMP_Text>(so, "rewardLine").text, lang + ": ödül satırı, sıfır öğe yazılmaz");
                    Assert.IsFalse(slip.Overflowing, lang + ": taşma yok");
                    var fields = so.FindProperty("fields");
                    float pad = t.NumberOf("papers.k23.slip.sahaPadPx", 31), col = t.NumberOf("papers.k23.slip.labelColPx", 153.8f);
                    for (int i = 0; i < d.Fields.Count; i++)
                    {
                        var value = (TMP_Text)fields.GetArrayElementAtIndex(i).FindPropertyRelative("value").objectReferenceValue;
                        Assert.AreEqual(col - pad, value.rectTransform.anchoredPosition.x, 0.01f, lang + ": değer sütunu " + i);
                    }
                    var members = so.FindProperty("planningMembers");
                    for (int i = 0; i < d.Members.Count; i++)
                    {
                        var face = (FieldMemberFace)members.GetArrayElementAtIndex(i).objectReferenceValue;
                        var fso = new SerializedObject(face);
                        var hp = (TMP_Text)fso.FindProperty("hpLine").objectReferenceValue;
                        Assert.AreEqual(d.Members[i].HpLine, hp.text);
                        Assert.AreEqual(t.ColorOf(i == 2 ? "slip.k23.hpHurt" : "slip.k23.hpInk"), hp.color, "CAN rengi " + i);
                        Assert.AreEqual(t.ColorOf("slip.k23.roleDisc." + roles[i]), ((Image)fso.FindProperty("disc").objectReferenceValue).color, "rol diski " + i);
                        Assert.AreEqual(d.Members[i].MoveLine, ((TMP_Text)fso.FindProperty("moveLine").objectReferenceValue).text);
                    }
                    d.TeamReady = false; d.TeamStamp = Loc.T("KADRO EKSİK · PANOYU DÜZENLE");
                    slip.Show(d, false);
                    Assert.IsTrue(Ref<TMP_Text>(so, "planningStamp").gameObject.activeInHierarchy, "eksikken damga görünür");
                    slip.Hide();
                }
                // Çift başlık çizgisi: kalın 3, boşluk 3, ince 1 (report.head.rule). Ek 4 · E4 7a (S65): OP'nin yöntemi; yumuşak kenarlı dolgu
                // (ui_fill_r0_aa Sliced, 1 texel saydam halka) kutusu kalında mürekkep × papers.op.rule.boxPerInk (4/3), incede mürekkep ×
                // report.head.rule.boxPerInkThin; merkezler (−2,5 / −7,5) korunur: merkezler arası (kalın + ince) / 2 + boşluk.
                var rule = paper.Find("Head/Head rule");
                Assert.IsNotNull(rule, "başlık çizgisi başlığın içinde");
                var thick = (RectTransform)rule.Find("Kalın"); var thin = (RectTransform)rule.Find("İnce");
                float perInk = t.NumberOf("papers.op.rule.boxPerInk", 0), perThin = t.NumberOf("report.head.rule.boxPerInkThin", 0);
                Assert.AreEqual(4f / 3f, perInk, 1e-3f);
                Assert.That(perThin, Is.InRange(1.6f, 2.6f), "incenin oranı taramanın içinde");
                Assert.AreEqual(t.NumberOf("report.head.rule.thick", 0) * perInk, thick.rect.height, 0.01f, "kalın çizgi kutusu");
                Assert.AreEqual(t.NumberOf("report.head.rule.thin", 0) * perThin, thin.rect.height, 0.01f, "ince çizgi kutusu");
                float Mid(RectTransform r) => r.anchoredPosition.y - r.rect.height * r.pivot.y + r.rect.height * 0.5f;
                Assert.AreEqual(-2.5f, Mid(thick), 0.01f, "kalının merkezi");
                Assert.AreEqual(-7.5f, Mid(thin), 0.01f, "incenin merkezi");
                Assert.AreEqual((t.NumberOf("report.head.rule.thick", 0) + t.NumberOf("report.head.rule.thin", 0)) * 0.5f + t.NumberOf("report.head.rule.gap", 0),
                    Mid(thick) - Mid(thin), 0.01f, "boşluk");
                foreach (var r in new[] { thick, thin })
                {
                    var img = r.GetComponent<Image>();
                    Assert.AreEqual("ui_fill_r0_aa", img.sprite.name, "yumuşak kenar " + r.name);
                    Assert.AreEqual(Image.Type.Sliced, img.type, r.name);
                    Assert.AreEqual(t.ColorOf("report.head.rule.ink"), img.color, "çizgi mürekkebi " + r.name);
                }
                // İğne 38 px, pivot topun merkezinde
                var pin = Ref<RectTransform>(so, "pin");
                Assert.AreEqual(t.NumberOf("papers.k23.slip.pin.size", 0), pin.sizeDelta.x, 0.01f);
                Assert.AreEqual(new Vector2(t.NumberOf("papers.k23.slip.pin.inset[0]", 0), t.NumberOf("papers.k23.slip.pin.inset[1]", 0)), so.FindProperty("pinInset").vector2Value);
            });
        }

        [Test]
        public void InfoSlip_KeepsItsContentHeight()
        {
            InScene((scene, slip, so) =>
            {
                var paper = Ref<RectTransform>(so, "paper");
                slip.Show(Info(), false);
                Assert.IsFalse(slip.FixedHeight, "bilgi fişi sabit değil");
                Assert.IsFalse(slip.Overflowing);
                Assert.IsTrue(Ref<ContentSizeFitter>(so, "fitter").enabled, "içerik boyu açık");
                Assert.IsFalse(Ref<LayoutElement>(so, "actionSpacer").gameObject.activeSelf, "esnek boşluk kapalı");
                Assert.Less(paper.rect.height, SiginakTheme.Active.NumberOf("space.slipH", 944) - 100, "bilgi fişi kısa kalır");
                Assert.AreEqual(slip.ContentHeight, paper.rect.height, 1f, "kâğıt içerik boyunda");
                // Eylemli fişe geçince sabit yükseklik, yeniden bilgi fişinde içerik boyu
                slip.Show(Order(), false);
                Assert.IsTrue(slip.FixedHeight);
                Assert.IsFalse(Ref<ContentSizeFitter>(so, "fitter").enabled);
                Assert.IsTrue(Ref<LayoutElement>(so, "actionSpacer").gameObject.activeSelf);
                slip.Show(Info(), false);
                Assert.Less(paper.rect.height, SiginakTheme.Active.NumberOf("space.slipH", 944) - 100);
                slip.Hide();
            });
        }

        [Test]
        public void SectorBoxes_MarkHighlightSiegeAndHover_InBothLanguages()
        {
            InScene((scene, slip, so) =>
            {
                var theme = SiginakTheme.Active;
                var boxes = so.FindProperty("sectorBoxes");
                T Box<T>(int i, string f) where T : Object => (T)boxes.GetArrayElementAtIndex(i).FindPropertyRelative(f).objectReferenceValue;
                var done = Ref<Sprite>(so, "markDone");
                var ready = Ref<Sprite>(so, "markReady");
                var locked = Ref<Sprite>(so, "markLocked");
                var reoccupied = Ref<Sprite>(so, "markReoccupied");
                var english = new Dictionary<string, string> { ["GERİ ALINDI"] = "RETAKEN", ["BASKINA HAZIR"] = "READY TO RAID", ["KİLİTLİ"] = "LOCKED", ["KUŞATMA"] = "SIEGE" };
                foreach (var lang in Languages())
                {
                    string Word(string tr) => lang == Loc.Turkish ? tr : english[tr];

                    var d = Order();
                    slip.Show(d, false);
                    Assert.AreSame(done, Box<Image>(0, "mark").sprite, "alındı ✓");
                    Assert.AreSame(ready, Box<Image>(1, "mark").sprite, "sırada ▶");
                    Assert.AreSame(locked, Box<Image>(2, "mark").sprite, "kilitli");
                    // Ek 4 · E3 4d (tasarım K23): kutular çerçeveli; sıradaki siyah dolu (açık ▶), sarı zemin kalktı
                    Assert.IsTrue(Ref<Object>(so, "markDone") != null && so.FindProperty("framedSectors").boolValue, "çerçeveli kutular");
                    Assert.AreEqual(theme.ColorOf("slip.k23.sector.ready"), Box<Image>(1, "back").color, "sıradakinin zemini dolu");
                    Assert.AreEqual(theme.ColorOf("slip.k23.sector.readyMark"), Box<Image>(1, "mark").color, "sıradakinin işareti açık");
                    Assert.AreEqual(Color.clear, Box<Image>(0, "back").color);
                    for (int i = 0; i < 3; i++) Assert.IsTrue(Box<Image>(i, "frame").gameObject.activeSelf, "kutu " + i + " çerçeveli");
                    Assert.AreEqual(theme.ColorOf("slip.k23.sector.done"), Box<Image>(0, "frame").color, "alındı mavi çerçeve");
                    Assert.AreEqual(theme.ColorOf("slip.k23.sector.locked"), Box<Image>(2, "frame").color, "kilitli soluk çerçeve");
                    CollectionAssert.AreEqual(new[] { Word("GERİ ALINDI"), Word("BASKINA HAZIR"), Word("KİLİTLİ") }, Enumerable.Range(0, 3).Select(i => Box<UiHoverTarget>(i, "hover").Title), lang);
                    for (int i = 0; i < 3; i++)
                    {
                        var s = d.Sectors[i];
                        Assert.AreEqual(s.No, Box<TMP_Text>(i, "no").text);
                        var line = Box<UiHoverTarget>(i, "hover").Line;
                        StringAssert.Contains(s.No, line);
                        StringAssert.Contains(s.Name, line);
                        StringAssert.Contains(s.Kind, line);
                        if (s.Hover != null) StringAssert.Contains(s.Hover, line, "kilitlide neden");
                    }

                    var siege = Siege();
                    slip.Show(siege, false);
                    Assert.AreSame(done, Box<Image>(0, "mark").sprite, "kuşatılan kanat ✓");
                    Assert.IsTrue(Box<Image>(0, "frame").gameObject.activeSelf, "kuşatılan kanadın çerçevesi");
                    Assert.AreEqual(theme.ColorOf("stamp.siege"), Box<Image>(0, "frame").color);
                    Assert.AreEqual(Word("KUŞATMA"), Box<UiHoverTarget>(0, "hover").Title);
                    Assert.AreEqual(theme.ColorOf("slip.k23.sector.locked"), Box<Image>(1, "frame").color, "kuşatmada öbür kutu kilitli çerçeve");

                    var re = Order();
                    re.Sectors[0].Reoccupied = true;
                    slip.Show(re, false);
                    Assert.AreSame(reoccupied, Box<Image>(0, "mark").sprite, "yeniden işgal ✕");
                    Assert.IsFalse(Box<Image>(0, "frame").gameObject.activeSelf, "yeniden işgalde çerçeve yok (✕ kendi kutusuyla)");
                    Assert.AreEqual(Word("GERİ ALINDI"), Box<UiHoverTarget>(0, "hover").Title, "damga sırasına göre");

                    var two = Order();
                    two.Sectors.RemoveAt(2);
                    slip.Show(two, false);
                    Assert.IsFalse(Box<RectTransform>(2, "root").gameObject.activeSelf, "veride olmayan kutu kapalı");
                    slip.Hide();
                }
            });
        }

        /// <summary>
        /// 600 px kâğıtta kartlı oyunun yağma ve sunucu görevi tek satır; eski (kartsız) uzun görevler en çok iki satır.
        /// </summary>
        [Test]
        public void TaskLine_IsOneLine_ForLootAndServer_InBothLanguages()
        {
            InScene((scene, slip, so) =>
            {
                var task = Ref<TMP_Text>(so, "task");
                var bad = new List<string>();
                foreach (var lang in Languages())
                {
                    // Ek 4 · E3 4d (cevap Q7, S-K23-4): kartlı fişte GÖREV bloğu gizli; görev satırı yalnız eski (panosuz) fişte
                    var planned = Order();
                    slip.Show(planned, false);
                    Assert.IsFalse(Ref<GameObject>(so, "taskBlock").activeInHierarchy, lang + ": kartlı fişte GÖREV gizli");
                    slip.Hide();
                    var d = Order();
                    d.Planning = false;
                    slip.Show(d, false);
                    float w = task.rectTransform.rect.width;
                    Assert.Greater(w, 500f, "görev 600 px kâğıdın genişliğinde");
                    float one = task.GetPreferredValues("Ag", w, 0).y;
                    foreach (var s in new[] { Loc.T("İkmal kasasını yağmala; ekibi çıkışa ulaştır."), Loc.T("Sunucu çekirdeğini yık; ekibi çıkışa ulaştır.") })
                        if (task.GetPreferredValues(s, w, 0).y > one * 1.5f) bad.Add(lang + " tek satır değil: " + s);
                    foreach (var s in new[] { Loc.T("Bir uzmanı ikmal kasasının yanına götür, yeteneğini seç ve kasaya tıklayarak malzemeleri al."),
                                 Loc.T("Sunucu çekirdeğini yık. Son sektör alınınca bu bölge özgürleşir.") })
                        if (task.GetPreferredValues(s, w, 0).y > one * 2.5f) bad.Add(lang + " ikiden çok satır: " + s);
                    slip.Hide();
                }
                Assert.IsEmpty(bad, string.Join("\n", bad));
            });
        }

        [Test]
        public void Margin_ReadsSlipAt()
        {
            InScene((scene, slip, so) =>
            {
                var paper = Ref<RectTransform>(so, "paper");
                var theme = SiginakTheme.Active;
                var rest = typeof(OperationSlip).GetProperty("RestPosition", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(rest, "RestPosition");
                float x = theme.NumberOf("space.slipAt[0]", 52), y = theme.NumberOf("space.slipAt[1]", 62);
                slip.Show(Order(), false);
                Assert.AreEqual(new Vector2(x + paper.rect.width * 0.5f, -y), (Vector2)rest.GetValue(slip), "solda: kenardan 52, üstten 62");
                Assert.AreEqual(new Vector2(0, 1), paper.anchorMin);
                slip.Show(Order(), true);
                Assert.AreEqual(new Vector2(-(x + paper.rect.width * 0.5f), -y), (Vector2)rest.GetValue(slip), "sağda ayna");
                Assert.AreEqual(new Vector2(1, 1), paper.anchorMin);
                Assert.IsTrue(slip.OnRight);
                // Ek 4 · E3 4d: sağdaki fişte iğne sol üstte; başlık satırı aynalanır, kod yazısı iğnenin altına girmez, vardiya iğnenin yanında
                var withVersion = Order(); withVersion.Version = Loc.F("V.{0:000}", 14);
                slip.Show(withVersion, true);
                var code = Ref<TMP_Text>(so, "code"); var version = Ref<TMP_Text>(so, "version"); var pin = Ref<RectTransform>(so, "pin");
                code.ForceMeshUpdate(); version.ForceMeshUpdate();
                float Local(TMP_Text tx, float x) => paper.InverseTransformPoint(tx.rectTransform.TransformPoint(new Vector3(x, 0))).x + paper.rect.width * 0.5f;
                float pinRight = paper.InverseTransformPoint(pin.TransformPoint(new Vector3(pin.rect.xMax, 0))).x + paper.rect.width * 0.5f;
                Assert.Greater(Local(code, code.textBounds.min.x), pinRight, "sağda: kod yazısı iğnenin sağında");
                Assert.Greater(Local(version, version.textBounds.min.x), pinRight, "sağda: vardiya iğnenin sağında");
                Assert.AreEqual(paper.rect.width - theme.NumberOf("papers.k23.slip.x.versionRight", 0), Local(version, version.rectTransform.rect.xMin), 0.5f, "vardiya x.versionRight'ın aynası");
                Assert.AreEqual(paper.rect.width - theme.NumberOf("papers.k23.slip.x.code", 0), Local(code, code.rectTransform.rect.xMax), 0.5f, "kod x.code'un aynası");
                slip.Show(withVersion, false);
                Assert.AreEqual(theme.NumberOf("papers.k23.slip.x.code", 0), Local(code, code.rectTransform.rect.xMin), 0.5f, "solda kod yine x.code'da");
                Assert.AreEqual(theme.NumberOf("papers.k23.slip.x.versionRight", 0), Local(version, version.rectTransform.rect.xMax), 0.5f, "solda vardiya yine x.versionRight'ta");
                slip.Hide();
            });
        }
    }
}
