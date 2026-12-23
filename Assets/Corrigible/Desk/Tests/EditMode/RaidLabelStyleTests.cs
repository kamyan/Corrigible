using System;
using System.IO;
using System.Linq;
using Corrigible.Desk.EditorTools;
using Corrigible.Game.Raid;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 5 · Ek5-D2a, D2b: tahta etiketinin Ek 5 geometrisi (PROMPT_rev6_ek5.md §3.6; tasarımın <c>sr7.js</c> tag / orderBox / label / dmg / tab çizimi).
    /// Beklenen sayılar tasarımın çiziminden elle yazılıdır; prefab'ın token'larla eşliği <c>RaidLabelFocusTests</c>'te. Sahnesiz.
    /// </summary>
    public class RaidLabelStyleTests
    {
        const string Prefab = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidScreenLabel.prefab";

        /// <summary>Çapa (dünyanın sıfırı) 1920 × 1080'in tam ortasında: yazıların tabanı zaten tam pikselde durur, yerleşim tasarımın sayılarıyla okunur
        /// (ara piksel <see cref="Captions_SitOnWholePixels"/>'te).</summary>
        static void WithLabel(Action<RaidScreenLabel> body)
        {
            var screen = new RenderTexture(1920, 1080, 0);
            var canvas = new GameObject("Etiket tuvali", typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var camera = new GameObject("Etiket kamerası").AddComponent<Camera>(); camera.transform.position = new Vector3(0, 0, -10); camera.targetTexture = screen;
            try
            {
                var label = Object.Instantiate(AssetDatabase.LoadAssetAtPath<RaidScreenLabel>(Prefab), canvas.transform);
                label.Configure(camera, canvas, label.Style.font, 14);
                Assert.IsTrue(label.Steel, "çelik görünüş hazır");
                body(label);
            }
            finally { Object.DestroyImmediate(canvas.gameObject); Object.DestroyImmediate(camera.gameObject); Object.DestroyImmediate(screen); }
        }

        static T Ref<T>(RaidScreenLabel label, string field) where T : Object => (T)new SerializedObject(label).FindProperty(field).objectReferenceValue;
        static Image Img(RaidScreenLabel label, string field) => Ref<Image>(label, field);
        static Image[] Pips(RaidScreenLabel label)
        {
            var a = new SerializedObject(label).FindProperty("pips");
            return Enumerable.Range(0, a.arraySize).Select(i => (Image)a.GetArrayElementAtIndex(i).objectReferenceValue).Where(p => p.gameObject.activeSelf).ToArray();
        }

        /// <summary>Çocuğun kutunun sol ortasına göre dikdörtgeni (tasarımın ekseni: x sağa, y aşağı, kutunun ortası 0).</summary>
        static void AssertBox(Graphic g, float x, float y, float w, float h, string what)
        {
            var r = g.rectTransform;
            Assert.IsTrue(g.gameObject.activeSelf, what + " çizilir");
            Assert.AreEqual(new Vector2(0, .5f), r.anchorMin, what); Assert.AreEqual(new Vector2(.5f, .5f), r.pivot, what);
            Assert.AreEqual(x, r.anchoredPosition.x - r.sizeDelta.x / 2, 1e-3f, what + " x"); Assert.AreEqual(y, -r.anchoredPosition.y - r.sizeDelta.y / 2, 1e-3f, what + " y");
            Assert.AreEqual(w, r.sizeDelta.x, 1e-3f, what + " en"); Assert.AreEqual(h, r.sizeDelta.y, 1e-3f, what + " boy");
        }

        static void AssertStretch(Image g, float margin, float down, string what)
        {
            var r = g.rectTransform;
            Assert.IsTrue(g.gameObject.activeSelf, what + " çizilir");
            Assert.AreEqual(Vector2.zero, r.anchorMin, what); Assert.AreEqual(Vector2.one, r.anchorMax, what);
            Assert.AreEqual(Vector2.one * (2 * margin), r.sizeDelta, what + " payı"); Assert.AreEqual(new Vector2(0, -down), r.anchoredPosition, what + " kayması");
        }

        static void AssertColor(string hex, float alpha, Color actual, string what)
        {
            Assert.AreEqual(hex, ColorUtility.ToHtmlStringRGB(actual), what); Assert.AreEqual(alpha, actual.a, 2e-3f, what + " alfası");
        }

        /// <summary>Tasarımın alfasının doğrusal karışımdaki karşılığı.</summary>
        static float Lin(float a, float k) => 1 - Mathf.Pow(1 - a, k);

        static Vector2 Size(RaidScreenLabel label) => Ref<RectTransform>(label, "root").sizeDelta;

        [Test]
        public void UnitTags_HaveTheDesignsGeometry()
        {
            WithLabel(label =>
            {
                var s = label.Style;
                // Makine: 14 + simge 24 + can × 18 + 6
                foreach (int max in new[] { 1, 2, 3, 5, 8 })
                {
                    label.ShowMachine(s.crate, max - 1, max);
                    Assert.AreEqual(new Vector2(14 + 24 + max * 18 + 6, 32), Size(label), max + " canlı makine");
                    AssertBox(Img(label, "target"), 7, -13, 26, 26, "makinenin simgesi (ortası 11 + 9; 26 px tuval)"); AssertColor("EF4B3C", 1, Img(label, "target").color, "simge kırmızı");
                    Assert.IsFalse(Ref<TMP_Text>(label, "caption").gameObject.activeSelf, "makinede yazı yok");
                    var pips = Pips(label);
                    Assert.AreEqual(max, pips.Length);
                    for (int i = 0; i < max; i++) AssertBox(pips[i], 35 + i * 18, -7, 14, 14, "can karesi " + i);
                    for (int i = 0; i < max - 1; i++) { Assert.IsNull(pips[i].sprite); AssertColor("EF4B3C", 1, pips[i].color, "dolu can"); }
                    Assert.AreEqual(s.frame, pips[max - 1].sprite, "kayıp can çerçeve"); AssertColor("EF4B3C", 1, pips[max - 1].color, "kayıp can");
                }
                // Sırası gelen makine: 1,5 px kırmızı kenar (tasarımın stroke'u); bitince nötr
                label.SetActiveTurn(true); label.Refresh(Vector3.zero);
                Assert.AreEqual(s.edge, Img(label, "edgeLine").sprite); AssertColor("EF4B3C", 1, Img(label, "edgeLine").color, "sırası gelen kenar");
                label.SetActiveTurn(false); label.Refresh(Vector3.zero);
                AssertColor("5B6469", 1, Img(label, "edgeLine").color, "sırası geçen kenar");
                // Uzman: 14 + harf 24 + can × 18 + zırh 20 + yük 24 + 6; harf 17 px, ortası 11 + 8, tabanı ortanın 6 px altında; kaybedilen ilk can
                // dolgulu çerçeve, ötekiler boş çerçeve
                var text = Ref<TMP_Text>(label, "caption");
                foreach (bool armored in new[] { false, true })
                    foreach (bool loaded in new[] { false, true })
                    {
                        label.ShowPawn("T", 2, 4, armored, loaded);
                        Assert.AreEqual(new Vector2(14 + 24 + 4 * 18 + (armored ? 20 : 0) + (loaded ? 24 : 0) + 6, 32), Size(label), "uzman, zırh " + armored + ", yük " + loaded);
                        Assert.AreEqual("T", text.text); Assert.AreEqual(17, text.fontSize); Assert.AreEqual(TextAlignmentOptions.Baseline, text.alignment); Assert.AreEqual(new Vector2(19, -6), text.rectTransform.anchoredPosition);
                        AssertColor("E9EDEB", 1, text.color, "harf"); Assert.IsFalse(Img(label, "target").gameObject.activeSelf, "uzmanda simge yok");
                        var own = Pips(label);
                        for (int i = 0; i < 4; i++) { AssertBox(own[i], 35 + i * 18, -7, 14, 14, "uzmanın canı " + i); AssertColor(i < 2 ? "3DD68C" : "EF4B3C", 1, own[i].color, "uzmanın canı " + i); }
                        Assert.IsNull(own[1].sprite); Assert.AreEqual(s.wound, own[2].sprite, "kaybedilen ilk can dolgulu"); Assert.AreEqual(s.frame, own[3].sprite, "ötekiler boş");
                        Assert.AreEqual(armored, Img(label, "armor").gameObject.activeSelf); Assert.AreEqual(loaded, Img(label, "loadIcon").gameObject.activeSelf);
                        if (armored) AssertBox(Img(label, "armor"), 35 + 4 * 18 + 4, -7, 13, 17, "zırh");
                        if (loaded) AssertBox(Img(label, "loadIcon"), 35 + 4 * 18 + 4 + (armored ? 20 : 0), -9, 18, 18, "yük");
                    }
                label.ShowPawn("A", 3, 3); Assert.IsTrue(Pips(label).All(p => p.sprite == null), "yarasız");
                label.ShowMachine(s.crate, 1, 3); Assert.AreEqual(s.frame, Pips(label)[1].sprite, "makinenin kaybettiği can dolgusuz");
                // Zırh 20 (13 × 17, üstü ortanın 7 px üstünde), yük 24 (çantanın ortası + 9)
                label.ShowHealth(3, 4, Color.black, false, true, null, load: true);
                Assert.AreEqual(new Vector2(14 + 4 * 18 + 20 + 24 + 6, 32), Size(label), "harfsiz, zırhlı, yüklü");
                AssertColor("3DD68C", 1, Pips(label)[0].color, "ekibin canı"); AssertColor("EF4B3C", 1, Pips(label)[3].color, "kayıp can kırmızı");
                AssertBox(Img(label, "armor"), 11 + 4 * 18 + 4, -7, 13, 17, "zırh"); AssertColor("AEB8BC", 1, Img(label, "armor").color, "zırh");
                AssertBox(Img(label, "loadIcon"), 11 + 4 * 18 + 4 + 20, -9, 18, 18, "yük"); AssertColor("F0A830", 1, Img(label, "loadIcon").color, "yük");
                // Kutu, kenar ve gölge
                AssertColor("1F2326", 1, Img(label, "paper").color, "zemin"); AssertColor("5B6469", 1, Img(label, "edgeLine").color, "kenar");
                Assert.AreEqual(s.edge, Img(label, "edgeLine").sprite); AssertStretch(Img(label, "edgeLine"), 1, 0, "kenar");
                Assert.AreEqual(s.shadow, Img(label, "shade").sprite); AssertStretch(Img(label, "shade"), 16, 2, "gölge");
                AssertColor("000000", Lin(.5f, s.shadowLinearK), Img(label, "shade").color, "gölge");
                label.SetSelected(true); label.Refresh(Vector3.zero);
                Assert.AreEqual(s.edgeSelected, Img(label, "edgeLine").sprite); AssertColor("F5D646", 1, Img(label, "edgeLine").color, "seçili kenar");
                label.SetSelected(false);
                // Harfin yerine yazı (aygıtın ve tutsağın kalan turu, CIVATALI; tasarımda yok): 17 px, soldan, tabanı ortanın 6 px altında; pipler 8 px sonra
                label.ShowPawn("T", 2, 3, note: "3 TUR");
                float nw = Mathf.Ceil(text.GetPreferredValues("3 TUR").x);
                Assert.AreEqual(17, text.fontSize); Assert.AreEqual(-6, text.rectTransform.anchoredPosition.y, 1e-3f); Assert.AreEqual(11, text.rectTransform.anchoredPosition.x, 1e-3f);
                AssertColor("E9EDEB", 1, text.color, "yazı");
                Assert.AreEqual(14 + nw + 8 + 3 * 18 + 6, Size(label).x, 1e-3f); AssertBox(Pips(label)[0], 11 + nw + 8, -7, 14, 14, "yazılı etiketin ilk canı");
                label.ShowMachine(s.crate, 2, 2, note: "3 TUR");
                Assert.AreEqual(14 + nw + 8 + 24 + 2 * 18 + 6, Size(label).x, 1e-3f); AssertBox(Img(label, "target"), 11 + nw + 8 - 4, -13, 26, 26, "yazıdan sonra simge");
            });
        }

        /// <summary>Sıra kutusunun yeri (tasarımın orderBox'ı): etiketli makinede ortası etiketin sol kenarının 22 px solunda ve aynı satırda, etiketin
        /// eni ne olursa olsun; etiketsizken (Alt) çapanın 24 px üstünde. UYANDI / GELDİ yazısı en solda, 5 px boşlukla.</summary>
        [Test]
        public void OrderBox_AttachesToTheTagsLeft_OrStandsAlone()
        {
            WithLabel(order => WithLabel(tag => WithLabel(state =>
            {
                tag.SetScreenOffset(new Vector2(20, 26));
                foreach (int max in new[] { 1, 3, 8 })
                    foreach (RaidScreenLabel.Order s in Enum.GetValues(typeof(RaidScreenLabel.Order)))
                    {
                        tag.ShowMachine(tag.Style.crate, max, max);
                        order.ShowOrder("2", s, tag);
                        float left = 20 - (44 + max * 18) / 2f;
                        Assert.AreEqual(new Vector2(left - 22, 26), order.ScreenOffset, max + " canlı, " + s);
                        Assert.AreEqual(left, tag.Left, 1e-3f); Assert.AreEqual(left + 44 + max * 18, tag.Right, 1e-3f); Assert.AreEqual(6, tag.Left - order.Right, 1e-3f, "kutuyla etiket arası");
                        state.ShowBuilding("UYANDI", RaidScreenLabel.Kind.Ai); state.PlaceBefore(order);
                        Assert.AreEqual(5, order.Left - state.Right, 1e-3f, "yazı kutunun solunda"); Assert.AreEqual(26, state.ScreenOffset.y, 1e-3f, "aynı satır");
                        order.PlaceOrder(null); Assert.AreEqual(new Vector2(0, 24), order.ScreenOffset, "etiketi kapanınca");
                    }
            })));
        }

        /// <summary>Rehber sekmesi (tasarımın tab'ı): sarı, keskin köşeli 32 px kutu; eni yazı (son harfin aralığıyla) + 24; sol kenarı çapanın 6 px sağında, ortası 20 px üstünde.</summary>
        [Test]
        public void GuideTab_HasTheDesignsGeometry()
        {
            WithLabel(label =>
            {
                var text = Ref<TMP_Text>(label, "caption");
                label.ShowGuideTab("ÜSTÜNE GEL");
                float tw = text.GetPreferredValues("ÜSTÜNE GEL").x;
                Assert.AreEqual(new Vector2(tw + 1.5f + 24, 32), Size(label), "tasarımın ölçüsü son harfin 1,5 px aralığını da sayar"); Assert.AreEqual(6, label.Left, 1e-3f); Assert.AreEqual(20, label.ScreenOffset.y);
                Assert.AreEqual(16, text.fontSize); Assert.AreEqual(9.375f, text.characterSpacing, 1e-3f, "1,5 px aralık"); Assert.AreEqual(new Vector2(12, -6), text.rectTransform.anchoredPosition);
                AssertColor("F5D646", 1, Img(label, "paper").color, "zemin"); Assert.IsNull(Img(label, "paper").sprite, "keskin köşe"); AssertColor("14181A", 1, text.color, "yazı");
                Assert.IsFalse(Img(label, "edgeLine").gameObject.activeSelf, "kenarsız"); Assert.AreEqual(label.Style.orderShadow, Img(label, "shade").sprite); AssertStretch(Img(label, "shade"), 16, 0, "gölge");
                Assert.IsEmpty(Pips(label));
                label.ShowPawn("T", 4, 4); Assert.AreEqual(new Vector2(6, 20), label.ScreenOffset, "yeri çağıran verir");
            });
        }

        /// <summary>Sıra kutusu: 32 × 32, etiketsizken ortası çapanın 24 px üstünde, iğnesiz; bekleyen, sırası gelen ve oynamış hâlleri.</summary>
        [Test]
        public void OrderBox_IsASquareWithoutANeedle_InEveryState()
        {
            Assert.IsEmpty(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab).GetComponentsInChildren<Transform>(true).Where(t => t.name == "Needle"), "prefab'da iğne yok");
            WithLabel(label =>
            {
                var s = label.Style;
                var text = Ref<TMP_Text>(label, "caption");
                foreach (RaidScreenLabel.Order state in Enum.GetValues(typeof(RaidScreenLabel.Order)))
                {
                    bool active = state == RaidScreenLabel.Order.Active, done = state == RaidScreenLabel.Order.Done;
                    label.ShowOrder("3", state);
                    Assert.AreEqual(new Vector2(32, 32), Size(label), state + ""); Assert.AreEqual(new Vector2(0, 24), label.ScreenOffset, state + " çapanın üstünde");
                    Assert.AreEqual(20, text.fontSize); Assert.AreEqual(new Vector2(16, -7), text.rectTransform.anchoredPosition, state + " rakamın tabanı");
                    Assert.IsNull(Img(label, "paper").sprite, "keskin köşe"); Assert.IsEmpty(Pips(label));
                    Assert.IsFalse(Img(label, "target").gameObject.activeSelf || Img(label, "armor").gameObject.activeSelf || Img(label, "loadIcon").gameObject.activeSelf);
                    var drawn = label.GetComponentsInChildren<Graphic>(false).Select(g => g.name).OrderBy(n => n).ToArray();
                    CollectionAssert.AreEquivalent(active ? new[] { "Shade", "Paper", "Caption" } : done ? new[] { "Shade", "Paper", "Edge", "Caption", "Strike" } : new[] { "Shade", "Paper", "Edge", "Caption" }, drawn, state + ": yalnız kutunun parçaları");
                    if (active)
                    {
                        AssertColor("EF4B3C", 1, Img(label, "paper").color, "sırası gelen zemin"); AssertColor("FFFFFF", 1, text.color, "rakam");
                        Assert.AreEqual(s.orderGlow, Img(label, "shade").sprite); AssertStretch(Img(label, "shade"), 36, 0, "parıltı"); AssertColor("EF4B3C", Lin(.75f, s.glowLinearK), Img(label, "shade").color, "parıltı");
                        continue;
                    }
                    float box = done ? Lin(.55f, s.doneLinearK) : 1;
                    AssertColor("1F2326", box, Img(label, "paper").color, state + " zemin"); AssertColor(done ? "8A959A" : "EF4B3C", done ? .55f : 1, Img(label, "edgeLine").color, state + " çerçeve");
                    Assert.AreEqual(s.orderFrame, Img(label, "edgeLine").sprite); AssertStretch(Img(label, "edgeLine"), 1, 0, "çerçeve");
                    Assert.AreEqual(s.orderShadow, Img(label, "shade").sprite); AssertStretch(Img(label, "shade"), 16, 0, "gölge ofsetsiz");
                    AssertColor(done ? "8A959A" : "EF4B3C", done ? .75f : 1, text.color, state + " rakam");
                    if (done) { AssertBox(Img(label, "strikeLine"), 16 - 11, 0, 22, 2, "çizik (−10 … 10, uçlarda + 1)"); AssertColor("8A959A", 1, Img(label, "strikeLine").color, "çizik"); }
                }
            });
        }

        [Test]
        public void DamageAndPlaceTags_HaveTheDesignsGeometry()
        {
            WithLabel(label =>
            {
                var s = label.Style;
                var text = Ref<TMP_Text>(label, "caption");
                label.ShowDamage("−1");
                Assert.AreEqual(new Vector2(50, 34), Size(label)); Assert.AreEqual(new Vector2(60, 19), label.ScreenOffset);
                Assert.Greater(label.ScreenOffset.x - 25, s.orderBox / 2, "sıra kutusunun sağında, örtmez");
                Assert.AreEqual(22, text.fontSize); Assert.AreEqual(new Vector2(25, -8), text.rectTransform.anchoredPosition); AssertColor("EF4B3C", 1, text.color, "hasar");
                Assert.AreEqual(s.damageEdge, Img(label, "edgeLine").sprite); AssertStretch(Img(label, "edgeLine"), 1, 0, "hasar kenarı");
                Assert.AreEqual(s.damageGlow, Img(label, "shade").sprite); AssertStretch(Img(label, "shade"), 28, 0, "hasar parıltısı");
                AssertColor("EF4B3C", Lin(.6f, s.damageGlowLinearK), Img(label, "shade").color, "hasar parıltısı");

                // Yer ve bina: yazı + 24, simge 28 (ortası 22), pipler 12 px, adım 16, yazıdan 8 px sonra
                foreach (var (kind, icon, pips, ink, edge) in new[] { (RaidScreenLabel.Kind.Gate, false, 0, "3DD68C", "3DD68C"), (RaidScreenLabel.Kind.Ai, false, 0, "EF4B3C", "EF4B3C"),
                             (RaidScreenLabel.Kind.Plain, false, 3, "E9EDEB", "5B6469"), (RaidScreenLabel.Kind.Crate, true, 0, "E9EDEB", "5B6469"), (RaidScreenLabel.Kind.Relay, true, 2, "E9EDEB", "5B6469"),
                             (RaidScreenLabel.Kind.Warn, true, 0, "E9EDEB", "5B6469"), (RaidScreenLabel.Kind.None, false, 0, "AEB8BC", "5B6469"),
                             (RaidScreenLabel.Kind.Civ, true, 0, "5AA2F0", "5AA2F0"), (RaidScreenLabel.Kind.Copy, false, 0, "E3AE74", "B5651D") })
                {
                    label.ShowBuilding("ANA VANA", kind, Mathf.Max(0, pips - 1), pips);
                    Assert.AreEqual(16, text.fontSize); Assert.AreEqual(6.25f, text.characterSpacing, 1e-3f, "1 px aralık");
                    float tw = text.GetPreferredValues("ANA VANA").x, x = 12 + (icon ? 28 : 0);
                    Assert.AreEqual(tw + 24 + (icon ? 28 : 0) + (pips > 0 ? pips * 16 + 8 : 0), Size(label).x, 1e-2f, kind + " eni"); Assert.AreEqual(32, Size(label).y);
                    Assert.AreEqual(x, text.rectTransform.anchoredPosition.x, 1e-3f); Assert.AreEqual(-6, text.rectTransform.anchoredPosition.y, 1e-3f);
                    AssertColor(ink, 1, text.color, kind + " yazısı"); AssertColor(edge, 1, Img(label, "edgeLine").color, kind + " kenarı");
                    Assert.AreEqual(icon, Img(label, "target").gameObject.activeSelf);
                    // Ek 5'in simgeleri 26 px tuval (sandık, sivil sunucu), uyarı Ek 4'ün 28 px dokusu, telsiz istasyonu ikon_telsiz'in 20 px'i
                    // (SonSalter_TelsizIstasyonu PROMPT §3); ortası hep 22, ayrılan yer 28
                    float canvas = kind == RaidScreenLabel.Kind.Crate || kind == RaidScreenLabel.Kind.Civ ? 26 : kind == RaidScreenLabel.Kind.Relay ? 20 : 28;
                    if (icon) AssertBox(Img(label, "target"), 22 - canvas / 2, -canvas / 2, canvas, canvas, kind + " simgesi");
                    if (kind == RaidScreenLabel.Kind.Civ) { AssertColor("5AA2F0", 1, Img(label, "target").color, "sivil simgesi"); Assert.AreEqual(s.civil, Img(label, "target").sprite); }
                    var shown = Pips(label);
                    Assert.AreEqual(pips, shown.Length);
                    for (int i = 0; i < pips; i++) AssertBox(shown[i], x + tw + 8 + i * 16, -6, 12, 12, kind + " canı " + i);
                    if (pips > 0) AssertColor("8A959A", 1, shown[pips - 1].color, "eksik can nötr");
                }
            });
        }

        /// <summary>
        /// Ek5-G6 · kural etiketi ve kural hasarı (sa8.js label kind 'rule', rdmg): etiket bina etiketinin ölçüsünde (yazı + 1 + 24 + 28, boy 32,
        /// yazı 40'ta, ▲ ortası 22'de 14 px üçgen 16 px dokuda), zemin chipBg, kenar chipStroke, yazı chipText, ▲ ui, gölge siyah α .45. Hasar
        /// kutusu yazı (Plex 21) + 22 × 32, yazı tabanı ortadan 8 aşağı, kutu çapadan d kayık ve 18 yukarıda; zemin chipBg, kenar chipStroke,
        /// yazı şeridin text'i, parıltı sh'si, üssü ve dokusu zemine göre (açık 1,8, koyu 0,35; bulanıklık 12, Ek5-G6 düzeltmesi).
        /// </summary>
        [Test]
        public void RuleTagAndRuleDamage_HaveTheDesignsGeometry()
        {
            var rule = Corrigible.Desk.Bridge.RaidRuleStyles.Active?.For("vinc");
            Assert.IsNotNull(rule?.Label, "rules.label"); Assert.IsNotNull(rule.Damage, "rules.damage");
            WithLabel(label =>
            {
                var s = label.Style;
                var text = Ref<TMP_Text>(label, "caption");
                label.ShowRule("VİNÇ 1", rule);
                Assert.AreEqual(16, text.fontSize); Assert.AreEqual(6.25f, text.characterSpacing, 1e-3f, "1 px aralık");
                float tw = text.GetPreferredValues("VİNÇ 1").x;
                Assert.AreEqual(tw + 1 + 24 + 28, Size(label).x, 1e-2f, "kural etiketinin eni"); Assert.AreEqual(32, Size(label).y);
                Assert.AreEqual(new Vector2(40, -6), text.rectTransform.anchoredPosition, "yazı X0 + 40");
                Assert.AreEqual(rule.ChipText, text.color, "yazı chipText");
                var icon = Img(label, "target");
                Assert.IsNotNull(s.rule, "▲ dokusu (etiket_doku.py)"); Assert.AreSame(s.rule, icon.sprite, "▲"); AssertBox(icon, 22 - 8, -8, 16, 16, "▲ ortası 22");
                Assert.AreEqual(rule.Ui, icon.color, "▲ ui");
                Assert.AreEqual(rule.ChipBg, Img(label, "paper").color, "zemin chipBg"); Assert.AreEqual(rule.ChipStroke, Img(label, "edgeLine").color, "kenar chipStroke");
                Assert.AreEqual(s.edgeSelected, Img(label, "edgeLine").sprite, "kenar 2,2 → 2,4'lük doku");
                AssertColor("000000", Lin(.45f, s.shadowLinearK), Img(label, "shade").color, "gölge");
                Assert.IsEmpty(Pips(label));

                // Ek5-G7 (Ek5-S152 (a)): üç zemin sınıfı (açık 1,8, orta 1,0, çok koyu 0,35), her biri kendi dokusuyla
                foreach (var ground in new[] { RaidRuleStyle.DamageGround.Light, RaidRuleStyle.DamageGround.Mid, RaidRuleStyle.DamageGround.Dark })
                {
                    bool light = ground == RaidRuleStyle.DamageGround.Light;
                    label.ShowRuleDamage("−1", rule, ground, new Vector2(-72, 6));
                    Assert.AreEqual(ground, label.Ground); Assert.AreEqual(light, label.LightGround);
                    Assert.AreEqual(21, text.fontSize); Assert.AreEqual(0, text.characterSpacing, 1e-3f);
                    float w = text.GetPreferredValues("−1").x + 22;
                    Assert.AreEqual(w, Size(label).x, 1e-2f, "hasar kutusunun eni"); Assert.AreEqual(32, Size(label).y);
                    Assert.AreEqual(new Vector2(-72, -6 + 18), label.ScreenOffset, "çapadan d kayık, 18 yukarıda");
                    Assert.AreEqual(new Vector2(w / 2, -8), text.rectTransform.anchoredPosition, "taban ortadan 8 aşağı");
                    Assert.AreEqual(rule.DamageText, text.color, "yazı şeridin text'i (kırmızı değil)");
                    Assert.AreEqual(rule.ChipBg, Img(label, "paper").color); Assert.AreEqual(rule.ChipStroke, Img(label, "edgeLine").color);
                    Assert.AreEqual(s.damageEdge, Img(label, "edgeLine").sprite);
                    // Ek5-G6 düzeltmesi: parıltı tasarımın bulanıklığıyla (12), zeminin üssüyle pişmiş kendi dokusunda; makinenin kutusununki (14) değil
                    var sprite = light ? s.ruleGlowLight : ground == RaidRuleStyle.DamageGround.Mid ? s.ruleGlowMid : s.ruleGlowDark;
                    Assert.IsNotNull(sprite, "kural parıltısının dokusu");
                    Assert.AreEqual(sprite, Img(label, "shade").sprite, ground + " zeminin dokusu");
                    Assert.AreEqual(Image.Type.Sliced, Img(label, "shade").type); AssertStretch(Img(label, "shade"), 28, 0, "kural parıltısı");
                    float k = light ? 1.8f : ground == RaidRuleStyle.DamageGround.Mid ? 1f : 0.35f;
                    Assert.AreEqual(1 - Mathf.Pow(1 - rule.Glow.a, k), Img(label, "shade").color.a, 2e-3f, ground + " zeminde parıltının üssü");
                    Assert.AreNotEqual(ColorUtility.ToHtmlStringRGB(s.ai), ColorUtility.ToHtmlStringRGB(text.color), "makinenin kırmızısı değil");
                }
            });
        }

        /// <summary>
        /// Yazının tabanı her türde tam pikselde durur, tasarımın yerinden en çok yarım piksel ötede (yarım aşağı yuvarlanır); kutu ve pipler çapayla ara
        /// pikselde kalır. 1080p, 1440p ve 4K (Ek5-E2b: ara pikseldeki "E" tasarımın 1,11 katı mürekkep çiziyordu).
        /// </summary>
        [Test]
        public void Captions_SitOnWholePixels()
        {
            WithLabel(label =>
            {
                var text = Ref<TMP_Text>(label, "caption"); var root = Ref<RectTransform>(label, "root"); var canvas = label.GetComponentInParent<Canvas>(); var layer = (RectTransform)canvas.transform;
                float Y(Vector3 world) => (layer.InverseTransformPoint(world).y - layer.rect.yMin) * canvas.scaleFactor;
                foreach (float scale in new[] { 1f, 4 / 3f, 2f })
                {
                    canvas.scaleFactor = scale;
                    foreach (var (what, baseline, show) in new (string, float, Action)[] { ("uzman", 6, () => label.ShowPawn("E", 2, 4)), ("yazılı", 6, () => label.ShowPawn("T", 2, 3, note: "3 TUR")), ("bina", 6, () => label.ShowBuilding("SUNUCU", RaidScreenLabel.Kind.Ai)),
                                 ("sıra", 7, () => label.ShowOrder("2", RaidScreenLabel.Order.Active)), ("hasar", 8, () => label.ShowDamage("−1")), ("sekme", 6, () => label.ShowGuideTab("ÜSTÜNE GEL")) })
                    {
                        show();
                        foreach (float at in new[] { 20f, 20.2f, 20.28f, 20.5f, 20.72f, -13.4f })
                        {
                            label.SetScreenOffset(new Vector2(6.3f, at)); label.Refresh(Vector3.zero);
                            float box = Y(root.TransformPoint(root.rect.center)), drawn = Y(text.rectTransform.position), wanted = box - baseline * scale; string name = what + " " + at + " × " + scale;
                            Assert.AreEqual(540 + at * scale, box, 1e-2f, name + ": kutu çapayla");
                            Assert.AreEqual(Mathf.Round(drawn), drawn, 1e-2f, name + ": taban tam pikselde"); Assert.LessOrEqual(Mathf.Abs(drawn - wanted), .5f + 1e-2f, name + ": en çok yarım piksel");
                            if (what == "uzman") Assert.AreEqual(0, Pips(label)[0].rectTransform.anchoredPosition.y, name + ": pipler kutuyla");
                        }
                    }
                }
                // Yarım piksel aşağı (tasarımın tuvali öyle yuvarlar)
                canvas.scaleFactor = 1; label.ShowPawn("E", 2, 4); label.SetScreenOffset(new Vector2(0, 20.5f)); label.Refresh(Vector3.zero); Assert.AreEqual(554, Y(text.rectTransform.position), 1e-2f);
            });
        }

        /// <summary>Dokular token'ın yollarında, 2 kat çözünürlükte (4K'da keskin); çizgi kalınlıkları dokudan ölçülür. Yeni doku üretilince
        /// <c>Tools/ek5/etiket_doku.py</c> koşar.</summary>
        [Test]
        public void Sprites_AreTheTokensAtTwiceTheSize()
        {
            var ek5 = JObject.Parse(File.ReadAllText(SadeThemeSetup.RaidTokensPath))["labels"]["ek5"];
            int scale = (int)ek5["textureScale"];
            Assert.AreEqual(2, scale);
            var steel = new SerializedObject(AssetDatabase.LoadAssetAtPath<RaidScreenLabel>(Prefab)).FindProperty("steel");
            var glyphs = ((JObject)ek5["unity"]["glyphs"]).Properties().ToArray();
            Assert.AreEqual(14, glyphs.Length, "sa8.js'in MICO'su");
            foreach (var p in ((JObject)ek5["unity"]["sprites"]).Properties().Concat(glyphs))
            {
                var path = (string)p.Value;
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Assert.IsNotNull(sprite, path);
                if (glyphs.Contains(p)) Assert.AreEqual(Vector2.one * 52, sprite.rect.size, path + ": 26 px tuval, 2 kat");
                else Assert.AreEqual(sprite, steel.FindPropertyRelative(p.Name).objectReferenceValue, p.Name + " prefab'da");
                if (!path.Contains("/Ek5/") && !path.Contains("/TelsizIstasyonu/")) continue;
                Assert.AreEqual(100 * scale, sprite.pixelsPerUnit, path); Assert.AreEqual(1, sprite.texture.mipmapCount, path + " mip'siz"); Assert.AreEqual(TextureFormat.RGBA32, sprite.texture.format, path);
            }
            var labelFont = steel.FindPropertyRelative("font").objectReferenceValue;
            Assert.AreEqual(ek5["unity"]["font"].ToString(), AssetDatabase.GetAssetPath(labelFont));
            Assert.AreEqual("IBM Plex Mono 600", (string)ek5["font"], "tasarım sayfası Plex'in 700'ünü yüklemez, 600 çizer (Ek5-V19)");
            Assert.AreSame(DeskTheme.Active.plexMonoSemiBold, labelFont, "etiketler 600");

            float[] Row(string key, out Sprite sprite)
            {
                var path = (string)ek5["unity"]["sprites"][key];
                sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                var t = new Texture2D(2, 2);
                try { t.LoadImage(File.ReadAllBytes(path)); return Enumerable.Range(0, t.width).Select(x => t.GetPixel(x, t.height / 2).a).ToArray(); }
                finally { Object.DestroyImmediate(t); }
            }
            foreach (var (key, width) in new[] { ("edge", 1.5f), ("edgeSelected", 2.4f), ("orderFrame", 2.2f), ("damageEdge", 2.4f), ("frame", 2f) })
            {
                var row = Row(key, out var sprite);
                Assert.AreEqual(width, row.Take(row.Length / 2).Sum() / scale, 0.02f, key + " kalınlığı (px)");
                Assert.AreEqual(0, row[row.Length / 2], 1e-3f, key + " içi saydam");
                Assert.AreEqual(Vector4.one * ((row.Length - 2 * scale) / 2f), sprite.border, key + ": ortada 2 px düz alan");
            }
            foreach (var (key, w, margin) in new[] { ("orderGlow", 32, 36), ("damageGlow", 50, 28) })
            {
                var row = Row(key, out var sprite);
                Assert.AreEqual((w + 2 * margin) * scale, row.Length, key); Assert.AreEqual(Vector4.zero, sprite.border);
                Assert.Less(row[0], 0.01f, key + " kenarda söner"); Assert.Greater(row[row.Length / 2], 0.85f, key + " ortası dolu");
            }
            // Ek5-G6 düzeltmesi · kural hasarının parıltısı (rules.damage: boy 32, bulanıklık 12, pay 28): dikeyde kutunun profili (dilimsiz),
            // yatayda dilim pay + 3σ + 1 = 47; açık zeminin dokusu ortanınkinden, ortanınki koyununkinden geniş (üs 1,8 > 1,0 > 0,35; Ek5-G7); ▲ 16 px tuval
            var rules = JObject.Parse(File.ReadAllText(SadeThemeSetup.RaidTokensPath))["rules"];
            float rh = (float)rules["damage"]["heightPx"], sigma = (float)rules["damage"]["glowBlurPx"] / 2, rm = (float)ek5["damage"]["glowMarginPx"];
            Assert.AreEqual(12, 2 * sigma, "tasarımın shadowBlur'ı (sa8.js:62)");
            int rb = (int)rm + Mathf.CeilToInt(3 * sigma) + 1;
            var glowRows = new System.Collections.Generic.List<float[]>();
            foreach (var key in new[] { "ruleGlowLight", "ruleGlowMid", "ruleGlowDark" })
            {
                var row = Row(key, out var sprite);
                Assert.AreEqual((2 * rb + 2) * scale, sprite.rect.width, key); Assert.AreEqual((rh + 2 * rm) * scale, sprite.rect.height, key);
                Assert.AreEqual(new Vector4(rb * scale, 0, rb * scale, 0), sprite.border, key + ": yalnız yatay dilim");
                Assert.Less(row[0], 0.01f, key + " kenarda söner"); Assert.Greater(row[row.Length / 2], 0.97f, key + " ortası dolu (dilim düz)");
                glowRows.Add(row);
            }
            int at = (int)((rm - 6) * scale);
            Assert.Greater(glowRows[0][at], glowRows[1][at], "kutunun 6 px dışında: açık zeminin dokusu ortanınkinden dolu (üs büyük)");
            Assert.Greater(glowRows[1][at], glowRows[2][at], "kutunun 6 px dışında: orta zeminin dokusu koyununkinden dolu");
            var ruleIcon = AssetDatabase.LoadAssetAtPath<Sprite>((string)ek5["unity"]["sprites"]["rule"]);
            Assert.AreEqual(Vector2.one * (float)rules["label"]["iconPx"] * scale, ruleIcon.rect.size, "▲ dokusu iconPx × 2");
            var iconRow = Row("rule", out _);
            Assert.AreEqual(0, iconRow[0], 1e-3f, "▲ kenarı saydam"); Assert.Greater(iconRow[iconRow.Length / 2], 0.9f, "▲ ortası dolu");
        }
    }
}
