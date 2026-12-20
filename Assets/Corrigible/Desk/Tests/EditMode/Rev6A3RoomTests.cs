using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using K = Corrigible.Desk.Tests.KosDeskKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 Aşama 3 · K1 (3.3–3.8): kalıcı alt teleks şeridi (960 × 44, uçlarda üçer delik, oda ışığı örtüsü; Ek 4 · E2 5: kod ve etiket
    /// CP 700, durum · ileti CP 400, yazı x 520 ve taban 1050, Edge/Shadow/Grain kapalı, 2 px opak alt çizgi), teleks tür etiketleri
    /// (S27: etiket rengi telexKind.*, kırmızı yalnız YZ ve tehdit), İFŞA penceresi (S72: üç durum, sayılar Balance'tan), sayaç plakaları
    /// (altı plaka, punto küçülmez, sabit genişlik; Ek 4 · E2 4b/4c: TR 26 px, EN 40 px ve sarar, yayıcı yok) ve rehberin köşe parantezleri.
    /// </summary>
    public sealed class Rev6A3RoomTests
    {
        const string DeskScene = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        readonly List<Object> made = new List<Object>();

        [SetUp] public void Turkish() => DeskLoc.Instance.SetLanguage(DeskLang.Tr);

        [TearDown]
        public void Clean()
        {
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            foreach (var o in made) if (o != null) Object.DestroyImmediate(o);
            made.Clear();
        }

        static string Hex(string key) => ColorUtility.ToHtmlStringRGB(SiginakTheme.Active.ColorOf(key));

        // ---------------------------------------------------------------- teleks etiketi (S27)

        /// <summary>
        /// S27 + Ek 4 · E2 5 (K40, kfix.js:19–26): kod kalın (#6E665A), etiket kalın (telexKind rengi), YZ satırında etiketin yerine kırmızı
        /// kalın durum; geri kalan (durum · ileti) ince. Aralıklar tokendan: kodun sonu + gapCodePx, etiketin sonu + gapTagPx.
        /// </summary>
        [Test]
        public void Strip_Tag_UsesTelexKindColor_AiIsThreat_FailedIsNotRed()
        {
            var tags = new[] { TelexTag.Devir, TelexTag.Belge, TelexTag.Karar, TelexTag.Kapi, TelexTag.Olay, TelexTag.Rapor, TelexTag.Harekat };
            string gapCode = "<space=" + SiginakTheme.Active.NumberOf("space.telexStrip.gapCodePx", -1) + "px>";
            string gapTag = "<space=" + SiginakTheme.Active.NumberOf("space.telexStrip.gapTagPx", -1) + "px>";
            Assert.AreEqual("<space=22px>", gapCode, "kfix: kodun sonu + 22 px");
            Assert.AreEqual("<space=16px>", gapTag, "kfix: etiketin sonu + 16 px");
            foreach (var tag in tags)
            {
                var line = new TelexLine { code = "014/04", status = "X", message = "ileti", kind = TelexKind.Info, tag = tag };
                string s = TelexStrip.Format(line);
                StringAssert.StartsWith("<color=#" + Hex("telexStripInk.code") + "><b>014/04</b></color>" + gapCode, s, tag + ": kod kalın, ardından 22 px");
                StringAssert.Contains("<color=#" + Hex("telexKind." + TelexStrip.TagKey(tag)) + "><b>" + TelexStrip.TagWord(tag) + "</b></color>" + gapTag, s, tag.ToString());
                StringAssert.Contains(">X · <font=", s, tag + ": durum ince, ' · ' ile iletiye bağlı");
                StringAssert.DoesNotContain("<b>X</b>", s, tag + ": durum kalın değil");
                StringAssert.DoesNotContain(Hex("status.threat"), s, tag + ": etiketli satır kırmızı değil");
            }
            // YAPILAMADI artık kırmızı değil; kırmızı yalnız YZ satırında (etiketin yerinde durum)
            var failed = new TelexLine { code = "014/04", status = "YAPILAMADI", message = "malzeme yok", kind = TelexKind.Failed, tag = TelexTag.Harekat };
            StringAssert.DoesNotContain(Hex("status.threat"), TelexStrip.Format(failed));
            var ai = new TelexLine { code = "014/04", status = "YZ KARŞI SALDIRISI", message = "kanat düştü", kind = TelexKind.Alarm, tag = TelexTag.Harekat, ai = true };
            string a = TelexStrip.Format(ai);
            StringAssert.Contains("<color=#" + Hex("status.threat") + "><b>YZ KARŞI SALDIRISI</b></color>" + gapTag, a, "YZ: kırmızı CP 700 (S27)");
            StringAssert.DoesNotContain(TelexStrip.TagWord(TelexTag.Harekat), a, "YZ satırında etiket yok, durum kırmızı");
            StringAssert.Contains("><font=\"CP-Regular SDF\">kanat düştü</font>", a, "YZ satırının iletisi ince");
            // Durum etiketle aynıysa tekrar yazılmaz
            var door = new TelexLine { code = "014/04", status = TelexStrip.TagWord(TelexTag.Kapi), message = "2 aday kapıda", tag = TelexTag.Kapi };
            string d = TelexStrip.Format(door);
            Assert.AreEqual(1, CountOf(d, TelexStrip.TagWord(TelexTag.Kapi) + "<"), "KAPI bir kez: " + d);
            // Etiketsiz satır (K1 "014/03 KYGA-07 · HAT AÇIK"; Ek 4 · E2 5, K40): kod kalın, durum ileti stilinde (CP 400) · ileti
            var plain = new TelexLine { code = "014/03", status = "KYGA-07", message = "HAT AÇIK" };
            string p = TelexStrip.Format(plain);
            StringAssert.StartsWith("<color=#" + Hex("telexStripInk.code") + "><b>014/03</b></color>" + gapCode, p, "kod CP 700");
            StringAssert.Contains("<color=#" + Hex("telexStripInk.message") + ">KYGA-07 · <font=\"CP-Regular SDF\">HAT AÇIK</font></color>", p);
            StringAssert.DoesNotContain("<b>KYGA-07</b>", p, "durum kalın değil");
            Assert.AreEqual(1, CountOf(p, "<b>"), "etiketsiz satırda yalnız kod kalın: " + p);
            foreach (var tag in tags) StringAssert.DoesNotContain(">" + TelexStrip.TagWord(tag) + "<", p);
            Assert.AreEqual(p, TelexStrip.Format(plain, false), "Format(l) = Format(l, false)");
            // Ek 4 · E4 3e: K9 pozunda durum · ileti bütünüyle CP 700 (<b>; CP-Regular sarmalı yok), kod aynı
            string b = TelexStrip.Format(plain, true);
            StringAssert.StartsWith("<color=#" + Hex("telexStripInk.code") + "><b>014/03</b></color>" + gapCode, b, "K9: kod aynı");
            StringAssert.Contains("<color=#" + Hex("telexStripInk.message") + "><b>KYGA-07 · HAT AÇIK</b></color>", b, "K9: durum · ileti kalın");
            StringAssert.DoesNotContain("CP-Regular SDF", b, "K9: ince sarmal yok");
            Assert.AreEqual(2, CountOf(b, "<b>"), "K9: kod ve ileti kalın: " + b);
            var info = new TelexLine { code = "014/03", status = "DİL", message = "ENGLISH", kind = TelexKind.Info };
            StringAssert.Contains("><b>DİL · ENGLISH</b></color>", TelexStrip.Format(info, true), "K9: DİL satırı CP 700");
            StringAssert.Contains(">DİL · <font=\"CP-Regular SDF\">ENGLISH</font>", TelexStrip.Format(info, false), "K1: DİL satırı ince");
        }

        /// <summary>
        /// Ek 4 · E2 5 (K40): yazının dinlenme yeri sahnedeki y'si; Update her karede 0'a yazmaz. Animasyonsuz satır (Restore) dinlenme
        /// yerinde, yeni satır (Show) ilk karede şerit yüksekliğinin yarısı aşağıdan başlar.
        /// </summary>
        [Test]
        public void Strip_Update_KeepsSceneRestY_NewLineRisesFromBelow()
        {
            var root = new GameObject("Telex strip", typeof(RectTransform));
            made.Add(root);
            var stripRt = (RectTransform)root.transform;
            stripRt.sizeDelta = new Vector2(960, 44);
            var textGo = new GameObject("Text", typeof(RectTransform));
            textGo.transform.SetParent(stripRt, false);
            var label = textGo.AddComponent<TextMeshProUGUI>();
            var trt = label.rectTransform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.anchoredPosition = new Vector2(3, -2.83f);
            var strip = root.AddComponent<TelexStrip>();
            strip.Configure(stripRt, label);
            Assert.AreEqual(-2.83f, strip.RestTextY, 1e-4f, "dinlenme y'si sahnedeki değer");
            var update = typeof(TelexStrip).GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(update);

            strip.Restore(new TelexLine { code = "014/01", status = "KYGA-07", message = "HAT AÇIK" });
            update.Invoke(strip, null);
            Assert.AreEqual(-2.83f, trt.anchoredPosition.y, 1e-4f, "animasyonsuz satır dinlenme yerinde (eskiden 0'a yazılıyordu)");
            Assert.AreEqual(3, trt.anchoredPosition.x, 1e-4f, "x'e dokunulmaz");
            update.Invoke(strip, null);
            Assert.AreEqual(-2.83f, trt.anchoredPosition.y, 1e-4f, "ikinci karede de aynı");

            strip.Show(new TelexLine { code = "014/02", status = "DEVİR", message = "fiş basıldı", tag = TelexTag.Devir });
            update.Invoke(strip, null);
            Assert.AreEqual(-2.83f - 22, trt.anchoredPosition.y, 1e-3f, "yeni satır şeridin yarısı aşağıdan başlar");
            strip.Settle();
            update.Invoke(strip, null);
            Assert.AreEqual(-2.83f, trt.anchoredPosition.y, 1e-4f, "Settle: dinlenme yerinde");
        }

        /// <summary>
        /// Ek 4 · E4 3e: <see cref="TelexStrip.SetBold"/> gösterilen satırı yeniden yazar (bayrak tek başına ekrandaki satırı
        /// yenilemez); sonraki satırlar da bayrağa göre biçimlenir, kapatınca bugünkü biçim döner.
        /// </summary>
        [Test]
        public void Strip_SetBold_RefillsShownLine()
        {
            var root = new GameObject("Telex strip", typeof(RectTransform));
            made.Add(root);
            var textGo = new GameObject("Text", typeof(RectTransform));
            textGo.transform.SetParent(root.transform, false);
            var label = textGo.AddComponent<TextMeshProUGUI>();
            var strip = root.AddComponent<TelexStrip>();
            strip.Configure((RectTransform)root.transform, label);
            var line = new TelexLine { code = "014/03", status = "KYGA-07", message = "HAT AÇIK" };
            strip.SetBold(true);
            Assert.IsTrue(string.IsNullOrEmpty(label.text), "satır yokken yazmaz");
            strip.SetBold(false);
            strip.Restore(line);
            Assert.AreEqual(TelexStrip.Format(line, false), label.text);
            strip.SetBold(true);
            Assert.IsTrue(strip.BoldMessage);
            Assert.AreEqual(TelexStrip.Format(line, true), label.text, "gösterilen satır kalın yeniden yazıldı");
            var next = new TelexLine { code = "014/04", status = "DİL", message = "ENGLISH", kind = TelexKind.Info };
            strip.Restore(next);
            Assert.AreEqual(TelexStrip.Format(next, true), label.text, "yeni satır da kalın");
            strip.SetBold(false);
            Assert.AreEqual(TelexStrip.Format(next, false), label.text, "kapatınca bugünkü biçim");
        }

        [Test]
        public void Strip_TagWords_AreTranslated()
        {
            DeskLoc.Instance.SetLanguage(DeskLang.En);
            Assert.AreEqual("HANDOVER", TelexStrip.TagWord(TelexTag.Devir));
            Assert.AreEqual("DOCUMENT", TelexStrip.TagWord(TelexTag.Belge));
            Assert.AreEqual("REPORT", TelexStrip.TagWord(TelexTag.Rapor));
            foreach (TelexTag tag in System.Enum.GetValues(typeof(TelexTag)))
                Assert.IsFalse(TelexStrip.TagWord(tag).Any(c => "çğışöüÇĞİŞÖÜÂâ".IndexOf(c) >= 0), tag + " İngilizcede Türkçe harf yok");
        }

        static int CountOf(string s, string part)
        {
            int n = 0;
            for (int i = s.IndexOf(part, System.StringComparison.Ordinal); i >= 0; i = s.IndexOf(part, i + 1, System.StringComparison.Ordinal)) n++;
            return n;
        }

        // ---------------------------------------------------------------- İFŞA penceresi (S72)

        [Test]
        public void ExposureWindow_ThreeStates_NumbersFromBalance([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var sim = K.New(tweak: b => { b.exposureThreshold = 7; });
            sim.Shelter.Exposure = 2;
            var (top, bottom) = ShelterEventSnapshotBuilder.ExposureWindow(sim);
            Assert.AreEqual(string.Empty, top, "harekât boyunca üst satır boş");
            Assert.AreEqual(Loc.F("İFŞA {0}/{1}", 2, 7), bottom, "eşik Balance'tan (sabit /6 değil)");
            StringAssert.Contains("2/7", bottom);

            // Mars finali açık: AÇIK HAT · FİNAL
            sim.S.Liberation.Mars = new LiberationRegionState { Id = GameData.MarsId };
            sim.S.Liberation.Mars.Sectors.Add(new LiberationSectorState { Id = GameData.MarsId + "_1", Region = GameData.MarsId, Index = 0, MissionKind = "loot" });
            Assert.IsTrue(sim.MarsOpen);
            (top, bottom) = ShelterEventSnapshotBuilder.ExposureWindow(sim);
            Assert.AreEqual(Loc.T("AÇIK HAT · FİNAL"), top);
            Assert.AreEqual(Loc.F("İFŞA {0}/{1}", 2, 7), bottom);

            // Konum çözüldü öncelikli (finalde de): son vardiya ve kalan vardiya
            sim.Shelter.Exposure = 7;
            sim.Shelter.FallPending = true;
            Assert.IsTrue(sim.LocationCompromised);
            (top, bottom) = ShelterEventSnapshotBuilder.ExposureWindow(sim);
            Assert.AreEqual(Loc.T("KONUM ÇÖZÜLDÜ"), top);
            Assert.AreEqual(Loc.T("SON VARDİYA"), bottom);
            sim.Shelter.FallGrace = 1;
            (top, bottom) = ShelterEventSnapshotBuilder.ExposureWindow(sim);
            Assert.AreEqual(Loc.F("{0} VARDİYA KALDI", 2), bottom);
            if (lang == DeskLang.En)
            {
                Assert.AreEqual("LOCATION COMPROMISED", top);
                Assert.AreEqual("2 SHIFTS LEFT", bottom);
                Assert.IsFalse((top + bottom).Any(c => "çğışÇĞİŞ".IndexOf(c) >= 0));
            }
        }

        [Test]
        public void ExposureWindow_HiddenWhenThresholdOff()
        {
            var sim = K.New(tweak: b => b.exposureThreshold = 0);
            Assert.AreEqual((string.Empty, string.Empty), ShelterEventSnapshotBuilder.ExposureWindow(sim));
        }

        // ---------------------------------------------------------------- sahne

        [Test]
        public void Scene_TelexStrip_960x44_HolesAndShade_NoEdgeLine()
        {
            var scene = EditorSceneManager.OpenScene(DeskScene, OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
                Assert.IsFalse(all.Any(t => t.name == "Edge line"), "S26: üst kenar satırı yok");
                var strip = all.Select(t => t.GetComponent<TelexStrip>()).Single(s => s != null);
                var rt = strip.StripRect;
                Assert.IsNotNull(rt);
                Assert.IsTrue(rt.gameObject.activeSelf, "şerit kalıcı (etkin kaydedilmiş)");
                Assert.AreEqual(new Vector2(960, 44), rt.sizeDelta);
                Assert.AreEqual(new Vector2(0.5f, 0), rt.anchorMin);
                Assert.AreEqual(15, rt.anchoredPosition.y, 0.01f, "alttan 15 px: üst kenar y 1021 (1080 − 15 − 44)");
                Assert.AreEqual(19, strip.Text.fontSize, 0.01f, "type.telexCode 19 px");
                Assert.IsNotNull(strip.Shade, "oda ışığı örtüsü bağlı");
                Assert.AreEqual(rt.childCount - 1, strip.Shade.transform.GetSiblingIndex(), "örtü en üstte");
                float pitch = SiginakTheme.Active.NumberOf("space.telexStrip.holePitch", 0);
                Assert.AreEqual(12, pitch, "kfix: delik adımı 12");
                foreach (var side in new[] { "Holes left", "Holes right" })
                {
                    var col = rt.Find(side);
                    Assert.IsNotNull(col, side);
                    var holes = col.GetComponentsInChildren<Image>(true).Where(i => i.transform != col).ToList();
                    Assert.AreEqual(3, holes.Count, side + ": üç delik");
                    var ys = holes.Select(h => -((RectTransform)h.transform).anchoredPosition.y).OrderBy(y => y).ToArray();
                    CollectionAssert.AreEqual(new[] { 10f, 22f, 34f }, ys, side + " y 10/22/34");
                    Assert.AreEqual(14, Mathf.Abs(((RectTransform)col).anchoredPosition.x), 0.01f, side + ": kenardan 14 px");
                    Assert.IsTrue(holes.All(h => !h.raycastTarget));
                    // Ek5-F12a (Ek5-S136 (a)): deliğin kendi yumuşak kenarlı dairesi; ortak sh_circle_32 bu boyda baklavaya dönüyordu
                    foreach (var h in holes)
                    {
                        Assert.AreEqual("Assets/Corrigible/Desk/Art/Siginak/Sprites/ui_telex_hole.png", AssetDatabase.GetAssetPath(h.sprite), side + ": deliğin sprite'ı");
                        float dia = SiginakTheme.Active.NumberOf("space.telexStrip.holeDiaPx", 0);
                        Assert.AreEqual(5.6f, dia, 1e-4f, "kfix.js: yarıçap 2,8");
                        Assert.AreEqual(new Vector2(dia, dia), ((RectTransform)h.transform).sizeDelta, side + ": çap");
                        Assert.IsTrue(h.color == SiginakTheme.Active.ColorOf("telexStripInk.hole"), side + ": renk");
                    }
                }
                Assert.IsTrue(rt.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget), "şerit tıklamayı yutmaz");

                // Ek 4 · E2 5 (K40, K41, S26; kfix.js:19–26): üç katman kapalı, 2 px opak alt çizgi, yazı kutusu x 520–1406, dolgu aynı
                var t = SiginakTheme.Active;
                foreach (var name in new[] { "Edge", "Shadow", "Grain" })
                {
                    var off = rt.Find(name);
                    Assert.IsTrue(off == null || !off.gameObject.activeSelf, name + " kapalı (tasarımda yok; S26: üst kenar çizgisi yok)");
                }
                var fill = rt.Find("Fill").GetComponent<Image>();
                // Ek 4 · E3 1b (Ek4-V46): köşe kare (space.telexStrip.cornerPx 0). Fill ve Shadow köşesiz dolgu (ui_fill_r0), kapalı Edge
                // köşesiz 1 px çerçeve (ui_frame_1px_r0); Shade ve Bottom line sprite'sız
                Assert.AreEqual(0, t.NumberOf("space.telexStrip.cornerPx", -1), "space.telexStrip.cornerPx 0");
                foreach (var (name, sprite) in new[] { ("Fill", "ui_fill_r0"), ("Shadow", "ui_fill_r0"), ("Edge", "ui_frame_1px_r0") })
                {
                    var img = rt.Find(name).GetComponent<Image>();
                    Assert.IsNotNull(img.sprite, name + " sprite");
                    Assert.AreEqual(sprite, img.sprite.name, name + ": köşesiz sprite (E3 1b)");
                    Assert.AreEqual(Image.Type.Sliced, img.type, name + " dilimli");
                }
                foreach (var name in new[] { "Shade", "Bottom line" })
                    Assert.IsNull(rt.Find(name).GetComponent<Image>().sprite, name + ": sprite'sız (kare)");
                Assert.AreEqual(Hex("ui.telexStrip[0]"), ColorUtility.ToHtmlStringRGB(fill.color), "K41: dolgu #EFE4BC kalır");
                Assert.AreEqual("EFE4BC", ColorUtility.ToHtmlStringRGB(fill.color));
                var line = rt.Find("Bottom line") as RectTransform;
                Assert.IsNotNull(line, "alt çizgi (kfix: 480, 1063, 960 × 2)");
                Assert.IsTrue(line.gameObject.activeSelf);
                Assert.AreEqual(Vector2.zero, line.anchorMin); Assert.AreEqual(new Vector2(1, 0), line.anchorMax);
                Assert.AreEqual(0, line.pivot.y); Assert.AreEqual(Vector2.zero, line.anchoredPosition);
                Assert.AreEqual(t.NumberOf("space.telexStrip.bottomLinePx", -1), line.rect.height, 1e-4f, "2 px");
                Assert.AreEqual(2, line.rect.height, 1e-4f);
                Assert.AreEqual(960, line.rect.width, 1e-4f, "şerit boyunca");
                var lineImg = line.GetComponent<Image>();
                Assert.AreEqual(Hex("telexStripInk.bottomLine"), ColorUtility.ToHtmlStringRGB(lineImg.color));
                Assert.AreEqual("D3C9A5", ColorUtility.ToHtmlStringRGB(lineImg.color), "rgba(0,0,0,0,12) dolgunun üstünde, sRGB'de");
                Assert.AreEqual(1, lineImg.color.a, 1e-4f, "opak (arayüz doğrusal karışır)");
                Assert.IsFalse(lineImg.raycastTarget);
                Assert.Greater(line.GetSiblingIndex(), fill.transform.GetSiblingIndex(), "Fill'in üstünde");
                Assert.Less(line.GetSiblingIndex(), strip.Shade.transform.GetSiblingIndex(), "Shade'in altında (oda ışığıyla kararır)");
                var trt = strip.Text.rectTransform;
                Assert.AreEqual(t.NumberOf("space.telexStrip.textXPx", -1), trt.offsetMin.x, 1e-3f, "yazı kutusu solu tokendan");
                Assert.AreEqual(t.NumberOf("space.paperPad.telexStrip[1]", -1), trt.offsetMin.x, 1e-3f, "paperPad sol = textXPx");
                Assert.AreEqual(-t.NumberOf("space.paperPad.telexStrip[3]", -1), trt.offsetMax.x, 1e-3f, "sağ pay");
                Assert.AreEqual(40, trt.offsetMin.x, 1e-3f, "ekranda x 520 (480 + 40)");
                Assert.AreEqual(-34, trt.offsetMax.x, 1e-3f, "ekranda x 1406 (sağ deliklerin solunda)");
                Assert.IsTrue(t.TryType("telexMessage", out var msgType));
                Assert.AreEqual(msgType.letterSpacingEm * 100f, strip.Text.characterSpacing, 1e-4f, "harf aralığı type.telexMessage'tan (0,026 em ≈ 0,5 px)");
                Assert.AreEqual("CP-Regular SDF", strip.Text.font.name, "temel font CP 400; kalınlar <b> ile CP-Bold SDF");
                Assert.AreEqual(TextWrappingModes.NoWrap, strip.Text.textWrappingMode, "tek satır");
                Assert.AreEqual(TextOverflowModes.Ellipsis, strip.Text.overflowMode, "EN uzarsa kesilir (…)");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>
        /// Ek 4 · E2 5 (K40; kfix.js:19–26, PROMPT §5.0): K1 satırı sahnenin şeridinde TMP ile dizilir. Kod CP-Bold SDF (ağırlık tablosu,
        /// sahte kalın değil), durum ve ileti CP-Regular SDF; kodun solu x 520, taban 1050 ± 0,5 (büyük harf üstü ≈ 1039); kodun sonu + 22 px'te
        /// ileti (K1: 613,4); etiketli satırda etiketin sonu + 16. İki dilde aynı; EN'de uzun satır tek satırda "…" ile kesilir, kutudan
        /// (x 1406) taşmaz. Ekran px'i şeridin yerelinden: şeridin üstü y 1021, solu x 480 (1920 × 1080 tuval).
        /// </summary>
        [Test]
        public void Scene_TelexStrip_K1Line_Baseline1050_CodeBoldAt520([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            DeskLoc.Instance.SetLanguage(lang);
            var t = SiginakTheme.Active;
            var scene = EditorSceneManager.OpenScene(DeskScene, OpenSceneMode.Additive);
            try
            {
                var strip = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TelexStrip>(true)).Single();
                var rt = strip.StripRect;
                var text = strip.Text;
                float stripTop = t.NumberOf("space.telexStrip.y", -1), stripLeft = t.NumberOf("space.telexStrip.x", -1);
                Assert.AreEqual(1021, stripTop); Assert.AreEqual(480, stripLeft);
                Vector2 Px(Vector3 local)
                {
                    var p = rt.InverseTransformPoint(text.rectTransform.TransformPoint(local));
                    return new Vector2(stripLeft + (p.x - rt.rect.xMin), stripTop + (rt.rect.yMax - p.y));
                }

                // K1 satırı (tasarım: "014/03 KYGA-07 · HAT AÇIK"; etiketsiz)
                text.text = TelexStrip.Format(new TelexLine { code = "014/03", status = "KYGA-07", message = Loc.T("HAT AÇIK") });
                text.ForceMeshUpdate(true, true);
                var info = text.textInfo;
                Assert.AreEqual(1, info.lineCount, lang + ": tek satır");
                var first = info.characterInfo[0];
                Assert.AreEqual('0', first.character);
                for (int i = 0; i < 6; i++)
                    Assert.AreEqual("CP-Bold SDF", info.characterInfo[i].fontAsset.name, lang + ": kod CP 700 (" + info.characterInfo[i].character + ")");
                float baseline = Px(new Vector3(first.origin, first.baseLine)).y;
                Assert.AreEqual(t.NumberOf("hud.telex.shift.baseline", -1), baseline, 0.5f, lang + ": taban 1050 (tasarım)");
                Assert.AreEqual(stripTop + t.NumberOf("space.telexStrip.baselinePx", -1), baseline, 0.5f, lang + ": taban = şeridin üstü + baselinePx");
                float cap = Px(new Vector3(first.origin, first.baseLine + text.font.faceInfo.capLine * first.scale)).y;
                Assert.AreEqual(1039, cap, 0.5f, lang + ": büyük harf üstü (tasarım 1039)");
                Assert.AreEqual(t.NumberOf("hud.telex.shift.x", -1), Px(new Vector3(first.origin, 0)).x, 0.5f, lang + ": kodun solu x 520");
                // Kodun sonu (6. karakterin ilerlemesi) + 22 px = durumun başı
                var c6 = info.characterInfo[5];
                float codeEnd = Px(new Vector3(c6.xAdvance, 0)).x;
                int k = 6;
                while (k < info.characterCount && !info.characterInfo[k].isVisible) k++;
                Assert.AreEqual('K', info.characterInfo[k].character, lang + ": kodun ardından durum");
                Assert.AreEqual("CP-Regular SDF", info.characterInfo[k].fontAsset.name, lang + ": durum CP 400");
                float statusX = Px(new Vector3(info.characterInfo[k].origin, 0)).x;
                Assert.AreEqual(codeEnd + t.NumberOf("space.telexStrip.gapCodePx", -1), statusX, 0.5f, lang + ": kodun sonu + 22");
                Assert.AreEqual(613.4f, statusX, 1f, lang + ": tasarımda ileti x 613,4 (mürekkep 614)");
                for (int i = k; i < info.characterCount; i++)
                    if (info.characterInfo[i].isVisible)
                        Assert.AreEqual("CP-Regular SDF", info.characterInfo[i].fontAsset.name, lang + ": durum · ileti CP 400 (" + info.characterInfo[i].character + ")");

                // Etiketli satır: etiket CP 700, etiketin sonu + 16 px = durum
                text.text = TelexStrip.Format(new TelexLine { code = "014/05", status = "V.014", message = "x", tag = TelexTag.Devir });
                text.ForceMeshUpdate(true, true);
                info = text.textInfo;
                string word = TelexStrip.TagWord(TelexTag.Devir);
                int w0 = 6;
                while (!info.characterInfo[w0].isVisible) w0++;
                int w1 = w0 + word.Length - 1;
                Assert.AreEqual(word, new string(Enumerable.Range(w0, word.Length).Select(i => info.characterInfo[i].character).ToArray()));
                Assert.AreEqual("CP-Bold SDF", info.characterInfo[w0].fontAsset.name, lang + ": etiket CP 700");
                float tagX = Px(new Vector3(info.characterInfo[w0].origin, 0)).x;
                Assert.AreEqual(Px(new Vector3(info.characterInfo[5].xAdvance, 0)).x + 22, tagX, 0.5f, lang + ": etiket kodun sonu + 22'de");
                int s0 = w1 + 1;
                while (!info.characterInfo[s0].isVisible) s0++;
                Assert.AreEqual('V', info.characterInfo[s0].character);
                Assert.AreEqual(Px(new Vector3(info.characterInfo[w1].xAdvance, 0)).x + t.NumberOf("space.telexStrip.gapTagPx", -1),
                    Px(new Vector3(info.characterInfo[s0].origin, 0)).x, 0.5f, lang + ": etiketin sonu + 16");

                // Uzun satır: tek satır, "…" ile kesilir, yazı kutusunun sağını (x 1406) geçmez
                text.text = TelexStrip.Format(new TelexLine { code = "014/06", status = Loc.T("SEKTÖR GERİ ALINDI"), tag = TelexTag.Rapor,
                    message = string.Join(" · ", Enumerable.Repeat(Loc.T("KYGA-07 HAT AÇIK"), 8)) });
                text.ForceMeshUpdate(true, true);
                info = text.textInfo;
                Assert.AreEqual(1, info.lineCount, lang + ": uzun satır sarmaz");
                int last = -1;
                for (int i = 0; i < info.characterCount; i++) if (info.characterInfo[i].isVisible) last = i;
                Assert.AreEqual('…', info.characterInfo[last].character, lang + ": sonda üç nokta");
                Assert.LessOrEqual(Px(new Vector3(info.characterInfo[last].topRight.x, 0)).x, 1406.5f, lang + ": kutudan taşmaz (sağ delikler 1423'te)");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>
        /// Sayaç plakaları (Ek 4 · E2 4b/4c, K16, K18, S4): altı plaka Slot sırasıyla; genişlik sabit (<c>space.counterPlate.k1.wPx</c> =
        /// CounterPlate.columnPx, iki dilde aynı); TR 26 px tek satır, EN 40 px ve yazı sarar (RAW / MATERIALS, FREE / REGIONS iki satır, öbür
        /// dördü tek; satır adımı 14 px); punto 16, harf aralığı 0,5 px; kök pivotu üstte (EN aşağı uzar). Yayıcı yok: CounterBank'ta
        /// LateUpdate kalmadı, Layout kökü kımıldatmaz ve komşu aralıkları tasarımınki (11 / 10 / 9 / 2 / 7 px; plakalar çakışmaz).
        /// Ek 4 · E3 1d (Q2): punto <c>type.counterPlateLabel</c> 16,5 birim (E3 düzen ek talimat 2'den beri 16,75); ölçüler tuval birimi, raf geride olduğu için 1 birim K1'de
        /// ≈ 0,87 px: tasarımın aralıkları K1 px'inden (xPx) ÷ r ile karşılaştırılır. Ek 4 · E3 plaka (geliştiricinin 3 Aralık 13:56 talimatı
        /// "simetrik ve aynı boyda"): altı plaka 140 birim (wPx), modül eksenlerinde, komşu aralıkları eşit (4,65 birim; tasarımın 11 / 10 / 9 /
        /// 2 / 7'si yerine), ortak harf aralığı <c>type.counterPlateLabel</c> 0,3 birim (kfix 0,5; ÖZGÜR BÖLGE 114 birime sığsın).
        /// </summary>
        [Test]
        public void Scene_CounterPlates_SixInOrder_FixedWidth_Tr26_En40Wrapped_NoSpread()
        {
            Assert.IsNull(typeof(CounterBank).GetMethod("LateUpdate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic), "yayıcı (CounterBank.LateUpdate → Spread) kalktı");
            var t = SiginakTheme.Active;
            var scene = EditorSceneManager.OpenScene(DeskScene, OpenSceneMode.Additive);
            try
            {
                var bank = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CounterBank>(true)).Single();
                Assert.AreEqual(6, bank.PlateCount);
                string[] tr = { "VARDİYA", "FON", "ERZAK", "HAMMADDE", "ÖZGÜR BÖLGE", "GÜVEN" };
                var plates = Enumerable.Range(0, 6).Select(i => bank.Plate((CounterBank.Slot)i)).ToArray();
                var xPx = Enumerable.Range(0, 6).Select(i => t.NumberOf("space.counterPlate.k1.xPx[" + i + "]", -1)).ToArray();
                var wPx = Enumerable.Range(0, 6).Select(i => t.NumberOf("space.counterPlate.k1.wPx[" + i + "]", -1)).ToArray();
                var rest = plates.Select(p => p.transform.localPosition).ToArray();
                Assert.IsTrue(t.TryType("counterPlateLabel", out var plateType), "type.counterPlateLabel");
                float plateSize = plateType.size;
                // Ek 4 · E3 1d (Q2): xPx K1 ekran px'i, plakalar rafla geride: K1 px / tuval birimi r = kökün dünya ölçeği × f / derinlik (≈ 0,87)
                float f = 540f / Mathf.Tan(t.NumberOf("cameras.K1.fovV", 0) * 0.5f * Mathf.Deg2Rad);
                float r = plates[0].transform.lossyScale.x * f / (plates[0].transform.position.z - t.NumberOf("cameras.K1.pos[2]", 0));
                for (int i = 0; i < 6; i++)
                {
                    Assert.IsNotNull(plates[i], "plaka " + i);
                    Assert.AreEqual(tr[i], plates[i].Label.GetComponent<DeskLocText>().Source);
                    Assert.IsFalse(plates[i].GetComponentsInChildren<Graphic>(true).Any(g => g.raycastTarget), "plaka tıklamayı yutmaz");
                    Assert.IsEmpty(plates[i].GetComponentsInChildren<GraphicRaycaster>(true));
                    Assert.AreEqual(wPx[i], plates[i].ColumnPx, 0.01f, tr[i] + ": sabit genişlik = token");
                    Assert.AreEqual(new Vector2(0.5f, 1), plates[i].Plate.pivot, tr[i] + ": pivot üstte (EN aşağı uzar)");
                }
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(lang);
                    bool en = lang == DeskLang.En;
                    float h = t.NumberOf(en ? "space.counterPlate.hEnPx" : "space.counterPlate.hPx", -1);
                    Assert.AreEqual(en ? 40 : 26, h, lang + " yükseklik tokenı");
                    float pad = t.NumberOf(en ? "space.counterPlate.padXEnPx" : "space.counterPlate.padXTrPx", -1);
                    Assert.AreEqual(13, pad, lang + " iç pay");
                    foreach (var p in plates) { p.Label.text = Loc.T(p.Label.GetComponent<DeskLocText>().Source); p.Layout(); p.Label.ForceMeshUpdate(); }
                    for (int i = 0; i < 6; i++)
                    {
                        var p = plates[i];
                        string what = lang + " " + p.Label.text;
                        Assert.AreEqual(h, p.Plate.sizeDelta.y, 0.01f, what + ": yükseklik");
                        Assert.AreEqual(wPx[i], p.WidthPx, 0.01f, what + ": genişlik sabit (yazı sığar, plaka genişlemez)");
                        Assert.AreEqual(plateSize, p.Label.fontSize, 0.01f, what + ": punto küçülmez (type.counterPlateLabel; E3 1d'de 16,5, düzen ek talimat 2'den beri 16,75 birim)");
                        Assert.AreEqual(plateType.letterSpacingEm * plateType.size, p.Label.characterSpacing * 0.01f * p.Label.fontSize, 1e-3f, what + ": ortak harf aralığı (token; E3 plakada 0,3 birim)");
                        var info = p.Label.textInfo;
                        int lines = en && (i == 3 || i == 4) ? 2 : 1;
                        Assert.AreEqual(lines, info.lineCount, what + ": satır sayısı");
                        var box = p.Label.rectTransform.rect;
                        Assert.AreEqual(p.WidthPx - 2 * pad, box.width, 0.01f, what + ": yazı kutusu iç payın içinde");
                        for (int l = 0; l < info.lineCount; l++)
                        {
                            var li = info.lineInfo[l];
                            float x0 = float.MaxValue, x1 = float.MinValue;
                            for (int c = li.firstCharacterIndex; c <= li.lastVisibleCharacterIndex; c++)
                            {
                                var ci = info.characterInfo[c];
                                if (!ci.isVisible) continue;
                                x0 = Mathf.Min(x0, ci.bottomLeft.x); x1 = Mathf.Max(x1, ci.topRight.x);
                            }
                            Assert.GreaterOrEqual(x0, box.xMin - 0.5f, what + ": satır " + l + " sol iç paya sığar");
                            Assert.LessOrEqual(x1, box.xMax + 0.5f, what + ": satır " + l + " sağ iç paya sığar");
                        }
                        if (lines == 2)
                            Assert.AreEqual(-t.NumberOf("space.counterPlate.lineStepEnPx", -1), info.lineInfo[1].baseline - info.lineInfo[0].baseline, 0.05f,
                                what + ": satır adımı 14 px");
                        Assert.AreEqual(rest[i], p.transform.localPosition, what + ": Layout kökü kımıldatmaz (yayıcı yok)");
                    }
                    // Komşu aralıkları (tuval birimi): plakalar aynı derinlikte, kökün kamera sağı boyunca izdüşümü / ölçek; tasarımınki
                    // K1 px'inden ÷ r (E3 1d'den beri 1 birim ≈ 0,87 px; E2'de 1)
                    var x = plates.Select(p => Vector3.Dot(p.transform.position, p.transform.right) / p.transform.lossyScale.x).ToArray();
                    for (int i = 0; i < 5; i++)
                    {
                        float gap = (x[i + 1] - x[i]) - (plates[i].WidthPx + plates[i + 1].WidthPx) / 2;
                        float want = (xPx[i + 1] - xPx[i]) / r - wPx[i];
                        Assert.AreEqual(want, gap, 0.5f, lang + ": " + i + "–" + (i + 1) + " arası K1 yerleriyle (xPx) tutarlı");
                        Assert.GreaterOrEqual(gap, 2, lang + ": " + i + "–" + (i + 1) + " çakışmaz");
                        // E3 plaka: modül eksenlerinde, aynı genişlikte: aralıklar eşit
                        float gap0 = (x[1] - x[0]) - (plates[0].WidthPx + plates[1].WidthPx) / 2;
                        Assert.AreEqual(gap0, gap, 0.05f, lang + ": " + i + "–" + (i + 1) + " arası öbürleriyle eşit (simetrik, aynı boy)");
                    }
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Modal karartmalar alt teleks şeridine değmez (kfix: karartma y 0–1021): FIN karartmasının alt kenarı şeridin üstünde.</summary>
        [Test]
        public void Scene_FinalReportDim_StopsAboveTelexStrip()
        {
            var scene = EditorSceneManager.OpenScene(DeskScene, OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<FinalReportView>(true)).Single();
                var dim = (Image)new SerializedObject(view).FindProperty("dim").objectReferenceValue;
                Assert.IsNotNull(dim);
                var strip = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TelexStrip>(true)).Single().StripRect;
                float stripTop = strip.anchoredPosition.y + strip.sizeDelta.y;   // alttan (pivot alt)
                Assert.GreaterOrEqual(dim.rectTransform.offsetMin.y, stripTop, "FIN karartması şeridin üstünde biter (" + stripTop + " px)");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void Scene_GuidePointer_FourYellowCorners_NoRaycast()
        {
            var scene = EditorSceneManager.OpenScene(DeskScene, OpenSceneMode.Additive);
            try
            {
                var pointer = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TutorialPointerView>(true)).Single();
                Assert.AreEqual(8, pointer.Corners.Length, "dört köşe, ikişer kol");
                Assert.IsTrue(pointer.Corners.All(c => c != null && !c.raycastTarget));
                var marker = SiginakTheme.Active.ColorOf("guide.marker.color");
                Assert.AreEqual("F5D646", ColorUtility.ToHtmlStringRGB(marker));
                Assert.AreEqual(6, SiginakTheme.Active.NumberOf("guide.marker.px", 0));
                Assert.AreEqual(1, SiginakTheme.Active.NumberOf("guide.marker.pulseHz", 0));
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
