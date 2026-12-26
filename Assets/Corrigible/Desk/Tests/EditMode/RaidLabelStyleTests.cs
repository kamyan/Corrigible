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
    /// Tahta etiketinin geometrisi (SonSalter_BaskinYenileme PROMPT §5; <c>veri/hud_olculer.json</c> › etiket, can, hasar): parçanın yazısız etiketi, etikete
    /// yapışık kırmızı sıra kutusu, yalnız kareleri gösteren bina, hasar damgası ve canlandırması; değişmeyen yer yazısı, rehber sekmesi ve kural etiketi.
    /// Beklenen sayılar tasarımdan elle yazılıdır; prefab'ın token'larla eşliği <c>RaidLabelFocusTests</c>'te. Sahnesiz.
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

        /// <summary>Çizilen parçaların adları (prefab'daki nesneler).</summary>
        static void AssertDrawn(RaidScreenLabel label, string what, params string[] names) =>
            CollectionAssert.AreEquivalent(names, label.GetComponentsInChildren<Graphic>(false).Where(g => !(g is TMP_SubMeshUI)).Select(g => g.name).ToArray(), what + ": yalnız bu parçalar");
        static string[] PipNames(int count, params string[] others) => Enumerable.Range(0, count).Select(i => "Pip" + i).Concat(others).ToArray();

        /// <summary>Dilimli çerçevenin ekrandaki kalınlığı (px): dokunun dilim kenarı, görüntünün ölçeğiyle.</summary>
        static float Stroke(Image g) { Assert.AreEqual(Image.Type.Sliced, g.type); return g.sprite.border.x * 100 / g.sprite.pixelsPerUnit / g.pixelsPerUnitMultiplier; }

        /// <summary>Düz koyu yüzey: #141A1C (%95'in doğrusal karışımdaki karşılığı), köşesiz.</summary>
        static void AssertSurface(RaidScreenLabel label, string what)
        {
            AssertColor("141A1C", .985f, Img(label, "paper").color, what + " yüzeyi"); Assert.IsNull(Img(label, "paper").sprite, what + ": köşesiz"); AssertStretch(Img(label, "paper"), 0, 0, what + " yüzeyi");
        }

        /// <summary>Can kareleri: 18 px, 5 px arayla; dolu olan <paramref name="full"/>, boş olan 2,5 px iç çerçeve (#F3EBE1 %26, yüzeyin üstünde).</summary>
        static void AssertSquares(RaidScreenLabel label, float x, int hp, int max, string full, string what)
        {
            var pips = Pips(label); Assert.AreEqual(max, pips.Length, what);
            for (int i = 0; i < max; i++)
            {
                AssertBox(pips[i], x + i * 23, -9, 18, 18, what + " can karesi " + i);
                if (i < hp) { Assert.IsNull(pips[i].sprite, what + " dolu"); AssertColor(full, 1, pips[i].color, what + " dolu can"); }
                else { Assert.AreEqual(label.Style.frame, pips[i].sprite, what + " boş"); Assert.AreEqual(2.5f, Stroke(pips[i]), 1e-3f, what + " boş karenin kenarı"); AssertColor("4E504F", 1, pips[i].color, what + " boş can"); }
            }
        }

        /// <summary>Etiketin sol kenarındaki 5 px çizgi, etiketin boyunca.</summary>
        static void AssertLine(RaidScreenLabel label, string hex, float height, string what)
        {
            var line = Img(label, "edgeLine"); AssertBox(line, 0, -height / 2, 5, height, what + " çizgisi"); Assert.IsNull(line.sprite, what); AssertColor(hex, 1, line.color, what + " çizgisi");
        }

        /// <summary>Makinenin etiketi: 44 px yüzey ve kırmızı can kareleri; yazı, simge, çizgi, kenar ve gölge yok.</summary>
        [Test]
        public void MachineTag_IsOnlySquares()
        {
            WithLabel(label =>
            {
                foreach (int max in new[] { 1, 2, 3, 5, 8 })
                {
                    string what = max + " canlı makine";
                    label.ShowMachine(max - 1, max);
                    Assert.AreEqual(new Vector2(10 + max * 23 + 8, 44), Size(label), what); AssertSurface(label, what); AssertSquares(label, 10, max - 1, max, "FF5C4A", what);
                    AssertDrawn(label, what, PipNames(max, "Paper"));
                    Assert.IsTrue(label.IsHealth); Assert.AreEqual((max - 1, max), (label.ShownHealth, label.Maximum), what);
                }
                // Zırhı (tasarımda yok): son kareden 5 px sonra, kareden 4 px büyük kalkan
                label.ShowMachine(2, 2, armor: true);
                Assert.AreEqual(new Vector2(10 + 2 * 23 + 25 + 8, 44), Size(label), "zırhlı makine"); AssertBox(Img(label, "armor"), 10 + 2 * 23, -11, 17, 22, "makinenin zırhı"); Assert.IsTrue(label.HasArmor);
                // Nesnenin can etiketi makineninki gibi
                label.ShowHealth(1, 2, Color.black, false, false, label.Style.crate, machine: true);
                AssertSquares(label, 10, 1, 2, "FF5C4A", "nesne"); AssertDrawn(label, "nesne", PipNames(2, "Paper"));
            });
        }

        /// <summary>Ekibin etiketi: solda 5 px yeşil çizgi, yeşil kareler; zırh kalkanı ve yük çantası karelerin sağında. Harf yok. Tutsak da ekibin renginde.</summary>
        [Test]
        public void TeamTag_HasTheLineOnTheLeft()
        {
            WithLabel(label =>
            {
                foreach (bool armored in new[] { false, true })
                    foreach (bool loaded in new[] { false, true })
                    {
                        string what = "uzman, zırh " + armored + ", yük " + loaded;
                        label.ShowPawn(2, 4, armored, loaded);
                        Assert.AreEqual(new Vector2(15 + 4 * 23 + (armored ? 25 : 0) + (loaded ? 30 : 0) + 8, 44), Size(label), what);
                        AssertSurface(label, what); AssertLine(label, "87E7AB", 44, what); AssertSquares(label, 15, 2, 4, "87E7AB", what);
                        AssertDrawn(label, what, PipNames(4, new[] { "Paper", "Edge" }.Concat(armored ? new[] { "Armor" } : new string[0]).Concat(loaded ? new[] { "Load" } : new string[0]).ToArray()));
                        if (armored) { AssertBox(Img(label, "armor"), 15 + 4 * 23, -11, 17, 22, "zırh"); Assert.AreEqual(label.Style.shield, Img(label, "armor").sprite); AssertColor("D7DEDF", 1, Img(label, "armor").color, "zırh"); }
                        if (loaded) { AssertBox(Img(label, "loadIcon"), 15 + 4 * 23 + (armored ? 25 : 0), -11, 22, 22, "yük"); Assert.AreEqual(label.Style.brief, Img(label, "loadIcon").sprite); AssertColor("F0A830", 1, Img(label, "loadIcon").color, "yük"); }
                    }
                label.ShowMachine(1, 2, ours: true); AssertLine(label, "87E7AB", 44, "tutsak"); AssertSquares(label, 15, 1, 2, "87E7AB", "tutsak");
                // Etiket başka birime geçince çizgi ve ekler kalmaz
                label.ShowPawn(2, 4, true, true); label.ShowMachine(2, 2); AssertDrawn(label, "ekipten makineye", PipNames(2, "Paper"));
            });
        }

        /// <summary>Kalan tur ya da CIVATALI (başka yerde yazmaz; tasarımda yok): 17 px, tabanı ortanın 6 px altında, karelerden önce; kareler yazıdan 8 px
        /// sonra.</summary>
        [Test]
        public void Note_StandsBeforeTheSquares()
        {
            WithLabel(label =>
            {
                var text = Ref<TMP_Text>(label, "caption");
                foreach (string note in new[] { "3 TUR", "3 TURNS", "CIVATALI" })
                    foreach (bool ours in new[] { false, true })
                    {
                        if (ours) label.ShowPawn(2, 3, note: note); else label.ShowMachine(2, 3, note: note);
                        float x = ours ? 15 : 10, nw = Mathf.Ceil(text.GetPreferredValues(note).x);
                        Assert.IsTrue(text.gameObject.activeSelf); Assert.AreEqual(note, text.text); Assert.AreEqual(17, text.fontSize); Assert.AreSame(label.Style.font, text.font);
                        Assert.AreEqual(x, text.rectTransform.anchoredPosition.x, 1e-3f); Assert.AreEqual(-6, text.rectTransform.anchoredPosition.y, 1e-3f); AssertColor("E9EDEB", 1, text.color, "yazı");
                        Assert.AreEqual(x + nw + 8 + 3 * 23 + 8, Size(label).x, 1e-3f, note); Assert.AreEqual(44, Size(label).y); AssertSquares(label, x + nw + 8, 2, 3, ours ? "87E7AB" : "FF5C4A", note);
                    }
                label.ShowPawn(2, 3); Assert.IsFalse(text.gameObject.activeSelf, "yazısı bitince");
            });
        }

        /// <summary>Darbe oynadığı an can ve zırh yerinde değişir: kareler boşalır, kalkan kalkınca etiket daralır; çizgi, yük ve en çok can aynı.</summary>
        [Test]
        public void SetHealth_RewritesTheSquaresInPlace()
        {
            WithLabel(label =>
            {
                label.ShowPawn(4, 4, true, true); label.SetHealth(3, true); AssertSquares(label, 15, 3, 4, "87E7AB", "darbe"); Assert.IsTrue(label.HasArmor);
                label.SetHealth(3, false); Assert.IsFalse(label.HasArmor); Assert.AreEqual(15 + 4 * 23 + 30 + 8, Size(label).x, 1e-3f, "kalkanın yeri kapanır"); AssertBox(Img(label, "loadIcon"), 15 + 4 * 23, -11, 22, 22, "yük kalır"); AssertLine(label, "87E7AB", 44, "çizgi kalır");
                label.SetHealth(-2, false); Assert.AreEqual(0, label.ShownHealth); AssertSquares(label, 15, 0, 4, "87E7AB", "bitti");
                label.ShowBuilding("ANA VANA", RaidScreenLabel.Kind.Ai, 3, 3); label.SetHealth(1, false); Assert.AreEqual(1, label.ShownHealth); AssertSquares(label, 15, 1, 3, "FF5C4A", "bina");
                label.ShowBuilding("ÇIKIŞ", RaidScreenLabel.Kind.Gate); label.SetHealth(1, false); Assert.IsEmpty(Pips(label), "canı olmayan yerde bir şey yapmaz");
            });
        }

        /// <summary>Sıra kutusunun yeri: etiketli makinede etiketin soluna yapışık ve aynı satırda, etiketin eni ne olursa olsun; etiketsizken (SIRA, Alt)
        /// ortası çapanın 24 px üstünde. UYANDI / GELDİ yazısı en solda, 5 px boşlukla.</summary>
        [Test]
        public void OrderBox_AttachesToTheTagsLeft_OrStandsAlone()
        {
            WithLabel(order => WithLabel(tag => WithLabel(state =>
            {
                tag.SetScreenOffset(new Vector2(22, 7));
                foreach (int max in new[] { 1, 3, 8 })
                    foreach (RaidScreenLabel.Order s in Enum.GetValues(typeof(RaidScreenLabel.Order)))
                    {
                        tag.ShowMachine(max, max);
                        order.ShowOrder("2", s, tag);
                        float width = 10 + max * 23 + 8, left = 22 - width / 2;
                        Assert.AreEqual(new Vector2(left - 22, 7), order.ScreenOffset, max + " canlı, " + s);
                        Assert.AreEqual(left, tag.Left, 1e-3f); Assert.AreEqual(left + width, tag.Right, 1e-3f); Assert.AreEqual(tag.Left, order.Right, 1e-3f, "kutu etikete yapışık"); Assert.AreEqual(44, order.Right - order.Left, 1e-3f);
                        Assert.AreEqual(0, (order.Left + tag.Right) / 2, 1e-3f, "22 px sağa kaymış etiketle kutu birlikte ortada"); Assert.AreEqual(Size(tag).y, Size(order).y, "aynı boy");
                        state.ShowBuilding("UYANDI", RaidScreenLabel.Kind.Ai); state.PlaceBefore(order);
                        Assert.AreEqual(5, order.Left - state.Right, 1e-3f, "yazı kutunun solunda"); Assert.AreEqual(7, state.ScreenOffset.y, 1e-3f, "aynı satır");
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
                Assert.IsEmpty(Pips(label)); Assert.AreSame(label.Style.font, text.font); AssertDrawn(label, "sekme", "Shade", "Paper", "Caption");
                label.ShowPawn(4, 4); Assert.AreEqual(new Vector2(6, 20), label.ScreenOffset, "yeri çağıran verir");
            });
        }

        /// <summary>Sıra kutusu: 44 × 44 dolu kırmızı kare, Plex 700 25 px koyu rakam; çerçevesiz, iğnesiz. Sırası gelende parıltı; oynamışta yüzeyin renginde
        /// soluk kutu ve çizik rakam (ikisi tasarımda yok).</summary>
        [Test]
        public void OrderBox_IsASolidSquare_InEveryState()
        {
            Assert.IsEmpty(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab).GetComponentsInChildren<Transform>(true).Where(t => t.name == "Needle"), "prefab'da iğne yok");
            WithLabel(label =>
            {
                var s = label.Style;
                var text = Ref<TMP_Text>(label, "caption");
                Assert.AreSame(DeskTheme.Active.plexMonoBold, s.boldFont, "rakam ve damga 700");
                foreach (RaidScreenLabel.Order state in Enum.GetValues(typeof(RaidScreenLabel.Order)))
                {
                    bool active = state == RaidScreenLabel.Order.Active, done = state == RaidScreenLabel.Order.Done;
                    label.ShowOrder("3", state);
                    Assert.AreEqual(new Vector2(44, 44), Size(label), state + ""); Assert.AreEqual(new Vector2(0, 24), label.ScreenOffset, state + " çapanın üstünde");
                    Assert.AreEqual("3", text.text); Assert.AreEqual(25, text.fontSize); Assert.AreSame(s.boldFont, text.font, state + " rakamı 700"); Assert.AreEqual(TextAlignmentOptions.Baseline, text.alignment);
                    Assert.AreEqual(22, text.rectTransform.anchoredPosition.x, 1e-3f, state + " rakamı ortada"); Assert.AreEqual(-9, text.rectTransform.anchoredPosition.y, 1e-3f, state + " rakamın tabanı");
                    Assert.IsNull(Img(label, "paper").sprite, "keskin köşe");
                    AssertDrawn(label, state + "", active ? new[] { "Shade", "Paper", "Caption" } : done ? new[] { "Paper", "Caption", "Strike" } : new[] { "Paper", "Caption" });
                    if (done)
                    {
                        AssertColor("141A1C", Lin(.985f * .55f, 1.8f), Img(label, "paper").color, "oynamış zemin"); AssertColor("8A959A", .75f, text.color, "oynamış rakam");
                        AssertBox(Img(label, "strikeLine"), 22 - 11, 0, 22, 2, "çizik (−10 … 10, uçlarda + 1)"); AssertColor("8A959A", 1, Img(label, "strikeLine").color, "çizik");
                        continue;
                    }
                    AssertColor("FF5C4A", 1, Img(label, "paper").color, state + " zemin"); AssertColor("1A0705", 1, text.color, state + " rakam");
                    if (active) { Assert.AreEqual(s.orderGlow, Img(label, "shade").sprite); AssertStretch(Img(label, "shade"), 36, 0, "parıltı"); AssertColor("EF4B3C", .75f, Img(label, "shade").color, "parıltı"); }
                }
            });
        }

        /// <summary>Canı olan binada yalnız kareler (adı inceleme kartında): parça etiketinin ölçüleri; istasyon, sivil ve kapı ekibin renginde, ötekiler
        /// kırmızı.</summary>
        [Test]
        public void BuildingWithHealth_ShowsSquaresOnly()
        {
            WithLabel(label =>
            {
                foreach (RaidScreenLabel.Kind kind in Enum.GetValues(typeof(RaidScreenLabel.Kind)))
                {
                    bool ours = kind == RaidScreenLabel.Kind.Relay || kind == RaidScreenLabel.Kind.Civ || kind == RaidScreenLabel.Kind.Gate; string own = ours ? "87E7AB" : "FF5C4A";
                    label.ShowBuilding("ANA VANA", RaidScreenLabel.Kind.Warn);
                    label.ShowBuilding("ANA VANA", kind, 2, 3);
                    Assert.AreEqual(new Vector2(15 + 3 * 23 + 8, 44), Size(label), kind + ""); AssertSurface(label, kind + ""); AssertLine(label, own, 44, kind + ""); AssertSquares(label, 15, 2, 3, own, kind + "");
                    AssertDrawn(label, kind + "", PipNames(3, "Paper", "Edge")); Assert.AreEqual(2, label.ShownHealth); Assert.IsFalse(label.IsHealth, "birimin etiketi değil");
                }
            });
        }

        /// <summary>Canı olmayan yer (çıkış, UYANDI, KİLİTLİ): 32 px düz yüzey, solda türün renginde 5 px çizgi, Plex 600 16 px yazı (iki yanda 12 px),
        /// simgesi olanda 28 px yer (ortası çizgiden 22 px sonra).</summary>
        [TestCase("ANA VANA")]
        [TestCase("ÇIKIŞ")]
        [TestCase("EXIT")]
        public void PlaceTag_KeepsItsWords(string words)
        {
            WithLabel(label =>
            {
                var s = label.Style;
                var text = Ref<TMP_Text>(label, "caption");
                foreach (var (kind, icon, ink, line) in new[] { (RaidScreenLabel.Kind.Gate, 0, "3DD68C", "3DD68C"), (RaidScreenLabel.Kind.Ai, 0, "EF4B3C", "EF4B3C"), (RaidScreenLabel.Kind.Plain, 0, "E9EDEB", "5B6469"),
                             (RaidScreenLabel.Kind.Crate, 26, "E9EDEB", "5B6469"), (RaidScreenLabel.Kind.Relay, 20, "E9EDEB", "5B6469"), (RaidScreenLabel.Kind.Warn, 28, "E9EDEB", "5B6469"), (RaidScreenLabel.Kind.None, 0, "AEB8BC", "5B6469"),
                             (RaidScreenLabel.Kind.Civ, 26, "5AA2F0", "5AA2F0"), (RaidScreenLabel.Kind.Copy, 0, "E3AE74", "B5651D") })
                {
                    // Önceki etiketin kareleri ve kalın yazısı kalmaz
                    label.ShowBuilding(words, kind, 2, 3); label.ShowOrder("2", RaidScreenLabel.Order.Normal);
                    label.ShowBuilding(words, kind);
                    Assert.AreEqual(words, text.text); Assert.AreEqual(16, text.fontSize); Assert.AreSame(s.font, text.font); Assert.AreEqual(6.25f, text.characterSpacing, 1e-3f, "1 px aralık");
                    float tw = text.GetPreferredValues(words).x, x = 5 + 12 + (icon > 0 ? 28 : 0);
                    Assert.AreEqual(x + tw + 12, Size(label).x, 1e-2f, kind + " eni"); Assert.AreEqual(32, Size(label).y);
                    Assert.AreEqual(x, text.rectTransform.anchoredPosition.x, 1e-3f); Assert.AreEqual(-6, text.rectTransform.anchoredPosition.y, 1e-3f);
                    AssertSurface(label, kind + ""); AssertColor(ink, 1, text.color, kind + " yazısı"); AssertLine(label, line, 32, kind + "");
                    AssertDrawn(label, kind + "", icon > 0 ? new[] { "Paper", "Edge", "Caption", "Target" } : new[] { "Paper", "Edge", "Caption" });
                    // Simgelerin tuvali: sandık ve sivil sunucu 26 px, uyarı 28, telsiz istasyonu 20 (SonSalter_TelsizIstasyonu PROMPT §3)
                    if (icon == 0) continue;
                    AssertBox(Img(label, "target"), 5 + 22 - icon / 2f, -icon / 2f, icon, icon, kind + " simgesi");
                    var (sprite, tint) = kind switch { RaidScreenLabel.Kind.Crate => (s.crate, "AEB8BC"), RaidScreenLabel.Kind.Relay => (s.relay, "3DD68C"), RaidScreenLabel.Kind.Civ => (s.civil, "5AA2F0"), _ => (s.warn, "FFFFFF") };
                    Assert.AreEqual(sprite, Img(label, "target").sprite, kind + " simgesi"); AssertColor(tint, 1, Img(label, "target").color, kind + " simgesi");
                }
            });
        }

        /// <summary>Hasar damgası: 78 × 56 #D8301F kutu, 3 px açık çerçeve (#FFF0E6 %92, kırmızının üstünde), Plex 700 40 px beyaz sayı; ortası çapanın 27 px
        /// üstünde. Parıltısı yok.</summary>
        [Test]
        public void DamageStamp_HasTheDesignsGeometry()
        {
            WithLabel(label =>
            {
                var text = Ref<TMP_Text>(label, "caption");
                foreach (string value in new[] { "−1", "−3" })
                {
                    label.ShowDamage(value);
                    Assert.AreEqual(new Vector2(78, 56), Size(label)); Assert.AreEqual(new Vector2(0, 27), label.ScreenOffset, "çapanın üstünde, ortalı");
                    AssertColor("D8301F", 1, Img(label, "paper").color, "zemin"); Assert.IsNull(Img(label, "paper").sprite, "keskin köşe");
                    var edge = Img(label, "edgeLine"); AssertStretch(edge, 0, 0, "çerçeve"); Assert.AreEqual(label.Style.frame, edge.sprite); Assert.AreEqual(3, Stroke(edge), 1e-3f, "çerçeve 3 px"); AssertColor("FCE1D6", 1, edge.color, "çerçeve");
                    Assert.AreEqual(value, text.text); Assert.AreEqual(40, text.fontSize); Assert.AreSame(label.Style.boldFont, text.font); Assert.AreEqual(new Vector2(39, -15), text.rectTransform.anchoredPosition); AssertColor("FFFFFF", 1, text.color, "sayı");
                    Assert.LessOrEqual(text.GetPreferredValues(value).x, 78 - 2 * 3, "sayı çerçevenin içinde"); AssertDrawn(label, "damga", "Paper", "Edge", "Caption");
                }
            });
        }

        /// <summary>
        /// Damganın canlandırması: 0,09 sn'de 0,4 → 1,28, 0,20 sn'de 1; 1,05 sn'lik ömrü boyunca 26 px yükselir, son 0,25 sn'de söner. Sayı kutusuyla
        /// birlikte büyür ve yükselir (piksele oturtulmaz). Yalnız damgada işler.
        /// </summary>
        [Test]
        public void DamageStamp_SlamsSettlesRisesAndFades()
        {
            WithLabel(label =>
            {
                var root = Ref<RectTransform>(label, "root"); var fade = Ref<CanvasGroup>(label, "fade"); var text = Ref<TMP_Text>(label, "caption");
                label.ShowDamage("−1");
                foreach (var (at, scale, alpha) in new[] { (0f, .4f, 1f), (.045f, .84f, 1f), (.09f, 1.28f, 1f), (.145f, 1.14f, 1f), (.2f, 1f, 1f), (.5f, 1f, 1f), (.8f, 1f, 1f), (.925f, 1f, .5f), (1.04f, 1f, .04f) })
                {
                    Assert.IsTrue(label.StampAt(at), at + " sn: sürüyor"); label.Refresh(Vector3.zero);
                    Assert.AreEqual(scale, root.localScale.x, 1e-3f, at + " sn boyu"); Assert.AreEqual(root.localScale.x, root.localScale.y); Assert.AreEqual(alpha, fade.alpha, 1e-3f, at + " sn saydamlığı");
                    Assert.AreEqual(0, label.ScreenOffset.x); Assert.AreEqual(27 + 26 * at / 1.05f, label.ScreenOffset.y, 1e-3f, at + " sn yüksekliği");
                    Assert.AreEqual(new Vector2(39, -15), text.rectTransform.anchoredPosition, at + " sn: sayı kutusunda"); Assert.AreEqual(new Vector2(78, 56), root.sizeDelta);
                }
                foreach (float at in new[] { 1.05f, 3f })
                {
                    Assert.IsFalse(label.StampAt(at), at + " sn: ömrü bitti"); label.Refresh(Vector3.zero);
                    Assert.AreEqual(0, fade.alpha, 1e-3f); Assert.AreEqual(53, label.ScreenOffset.y, 1e-3f, "26 px'te durur"); Assert.AreEqual(1, root.localScale.x, 1e-3f);
                }
            });
            WithLabel(label =>
            {
                label.ShowOrder("2", RaidScreenLabel.Order.Normal); Assert.IsFalse(label.StampAt(.09f), "sıra kutusu damga değil"); label.Refresh(Vector3.zero);
                Assert.AreEqual(Vector3.one, Ref<RectTransform>(label, "root").localScale); Assert.AreEqual(new Vector2(0, 24), label.ScreenOffset);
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
                    // Damgadan sonra da kendi yazı tipi ve çerçevesiyle
                    label.ShowDamage("−1"); label.ShowRuleDamage("−1", rule, ground, new Vector2(-72, 6));
                    Assert.AreSame(s.font, text.font); Assert.AreEqual(1, Img(label, "edgeLine").pixelsPerUnitMultiplier, 1e-5f, "çerçevenin ölçeği"); AssertStretch(Img(label, "edgeLine"), 1, 0, "çerçeve");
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
        /// Yazının tabanı damga dışında her türde tam pikselde durur, tasarımın yerinden en çok yarım piksel ötede (yarım aşağı yuvarlanır); kutu ve pipler çapayla ara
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
                    foreach (var (what, baseline, show) in new (string, float, Action)[] { ("yazılı", 6, () => label.ShowPawn(2, 3, note: "3 TUR")), ("bina", 6, () => label.ShowBuilding("SUNUCU", RaidScreenLabel.Kind.Ai)),
                                 ("sıra", 9, () => label.ShowOrder("2", RaidScreenLabel.Order.Active)), ("sekme", 6, () => label.ShowGuideTab("ÜSTÜNE GEL")) })
                    {
                        show();
                        foreach (float at in new[] { 20f, 20.2f, 20.28f, 20.5f, 20.72f, -13.4f })
                        {
                            label.SetScreenOffset(new Vector2(6.3f, at)); label.Refresh(Vector3.zero);
                            float box = Y(root.TransformPoint(root.rect.center)), drawn = Y(text.rectTransform.position), wanted = box - baseline * scale; string name = what + " " + at + " × " + scale;
                            Assert.AreEqual(540 + at * scale, box, 1e-2f, name + ": kutu çapayla");
                            Assert.AreEqual(Mathf.Round(drawn), drawn, 1e-2f, name + ": taban tam pikselde"); Assert.LessOrEqual(Mathf.Abs(drawn - wanted), .5f + 1e-2f, name + ": en çok yarım piksel");
                            if (what == "yazılı") Assert.AreEqual(0, Pips(label)[0].rectTransform.anchoredPosition.y, name + ": pipler kutuyla");
                        }
                    }
                    // Damganın sayısı kutusuyla ara pikselde kalır: yükselirken oturtulsa titrerdi
                    label.ShowDamage("−1");
                    foreach (float at in new[] { 27f, 27.28f, 30.5f }) { label.SetScreenOffset(new Vector2(0, at)); label.Refresh(Vector3.zero); Assert.AreEqual(540 + (at - 15) * scale, Y(text.rectTransform.position), 1e-2f, "damga " + at + " × " + scale); }
                }
                // Yarım piksel aşağı (tasarımın tuvali öyle yuvarlar)
                canvas.scaleFactor = 1; label.ShowPawn(2, 4, note: "3 TUR"); label.SetScreenOffset(new Vector2(0, 20.5f)); label.Refresh(Vector3.zero); Assert.AreEqual(554, Y(text.rectTransform.position), 1e-2f);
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
            Assert.AreEqual("IBM Plex Mono 700", (string)ek5["unit"]["boldFont"]); Assert.AreSame(DeskTheme.Active.plexMonoBold, steel.FindPropertyRelative("boldFont").objectReferenceValue, "sıra rakamı ve damga 700");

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
            foreach (var (key, w, margin) in new[] { ("orderGlow", 44, 36), ("damageGlow", 78, 28) })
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
