using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Kit = Corrigible.Desk.Tests.FacilityMovesTestKit;
using Part = Corrigible.Desk.SteelPartGraphic.PartKind;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Üstüne gelinen karenin kartı (<see cref="RaidInspectCardView"/>, RaidHud.prefab › Inspect card; SonSalter_BaskinYenileme PROMPT §5): küçük resim, ad,
    /// can kareleri, en çok iki satır. Beklenen yerler ve renkler tasarımın ölçülerinden (<c>veri/hud_olculer.json</c>) elle yazılıdır. Parçaların çizimi
    /// <see cref="SteelPanelGraphicTests"/>'te, satırların verisi <see cref="RaidInspectRowsTests"/>, <see cref="SadeRaidHudTests"/> ve tesis testlerinde. Sahnesiz.
    /// </summary>
    public sealed class RaidInspectCardTests
    {
        const string Prefab = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab";
        const string Thumbs = "Assets/Corrigible/Settings/RaidThumbLibrary.asset";
        const string Ink = "F3EBE1", Ink2 = "D9D3C8", Mute = "A9B3B2", Shield = "D7DEDF", Damage = "FF7A69";
        /// <summary>Yazıların başladığı yer: resmin sağında, resimsiz kartta; kartın sağ payı ve alt kenarı.</summary>
        const float TextX = 1551, BareX = 1443, Right = 1886, Bottom = 948;

        sealed class Rig
        {
            public RaidHudView Hud; public RaidInspectCardView Card;
            public T Get<T>(string field) where T : Object => PersonCardProbe.Get<T>(Card, field);
            public TMP_Text Text(string field) => Get<TMP_Text>(field);
            public SteelPanelGraphic Panel => Card.GetComponent<SteelPanelGraphic>();
            public SteelPartGraphic[] Squares => PersonCardProbe.All<SteelPartGraphic>(Card, "pips").Where(p => p.gameObject.activeSelf).ToArray();
            public Part[] Pips => Squares.Select(p => p.Kind).ToArray();
            public Image[] Arrows => PersonCardProbe.All<Image>(Card, "rowArrows");
            public TMP_Text[] Rows => PersonCardProbe.All<TMP_Text>(Card, "rows").Where(r => r.gameObject.activeSelf).ToArray();
            public void Show(RaidInspectorModel card) => Hud.Render(new RaidViewModel { Turn = 1, Phase = "player", HoverCard = card });
        }

        /// <summary>HUD'un kopyası 1920 × 1080'lik boş bir tuvalde, Türkçe; dil sonra geri konur.</summary>
        static void WithHud(Action<Rig> body)
        {
            var canvas = new GameObject("Kart tuvali", typeof(Canvas)); var lang = DeskLoc.Instance.Lang;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                var screen = (RectTransform)new GameObject("Ekran", typeof(RectTransform)).transform; screen.SetParent(canvas.transform, false); screen.sizeDelta = new Vector2(1920, 1080);
                var hud = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab), screen, false).GetComponent<RaidHudView>();
                var root = (RectTransform)hud.transform; root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero; root.localScale = Vector3.one;
                body(new Rig { Hud = hud, Card = PersonCardProbe.Get<RaidInspectCardView>(hud, "inspectCard") });
            }
            finally { DeskLoc.Instance.SetLanguage(lang); Object.DestroyImmediate(canvas); }
        }

        static RaidCardRow[] Lines(params string[] text) => text.Select(t => new RaidCardRow { Text = t }).ToArray();

        /// <summary>Bakım robotu: resimli, 2 can.</summary>
        static RaidInspectorModel Robot(params string[] rows) => new RaidInspectorModel { Title = "Bakım robotu", Thumb = "thumb_bakim", Tone = RaidInspectTone.Ai, Hp = 2, Max = 2, Rows = Lines(rows) };

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        static Vector2 Point(Rig r, Vector3 world)
        {
            var screen = (RectTransform)r.Hud.transform; Vector2 p = screen.InverseTransformPoint(world);
            return new Vector2(p.x - screen.rect.xMin, screen.rect.yMax - p.y);
        }

        /// <summary>Nesne 1920 × 1080 ekranda bu kutuda: sol üst köşeden, y aşağı (tasarımın ekseni).</summary>
        static void At(Rig r, Component on, float x, float y, float w, float h)
        {
            var c = new Vector3[4]; ((RectTransform)on.transform).GetWorldCorners(c);
            Vector2 a = Point(r, c[1]), b = Point(r, c[3]) - a; string what = on.name + " " + a + " " + b;
            Assert.AreEqual(x, a.x, .05f, what); Assert.AreEqual(y, a.y, .01f, what); Assert.AreEqual(w, b.x, .1f, what); Assert.AreEqual(h, b.y, .01f, what);
        }

        /// <summary>Etiketsiz yazı; satır okunun boşluğu "→" sayılır (ok ayrı dokudur).</summary>
        static string Plain(string s) => Regex.Replace(s.Replace("<space=1em>", "→"), "<[^>]+>", "");

        static void Written(Rig r, TMP_Text text, string s, float x, float baseline, DeskFont font, float px, string hex)
        {
            var at = Point(r, text.transform.position);
            Assert.AreEqual(s, Plain(text.text)); Assert.AreEqual(x, at.x, .05f, s + " x"); Assert.AreEqual(baseline, at.y, .001f, s + " tabanı");
            Assert.AreSame(DeskTheme.Active.Font(font), text.font, s); Assert.AreEqual(px, text.fontSize, 1e-3f, s); Assert.AreEqual(hex, Hex(text.color), s);
            Assert.AreEqual(VerticalAlignmentOptions.Baseline, text.verticalAlignment, s); Assert.AreEqual(HorizontalAlignmentOptions.Left, text.horizontalAlignment, s); Assert.IsFalse(text.enableAutoSizing, s);
        }

        /// <summary>Yazının sağ ucu, ekranda.</summary>
        static float End(Rig r, TMP_Text text) => Point(r, text.transform.position).x + text.GetPreferredValues(text.text).x;
        static float RightOf(Rig r, Component on) { var c = new Vector3[4]; ((RectTransform)on.transform).GetWorldCorners(c); return Point(r, c[3]).x; }

        /// <summary>Makinenin kartı (1416; 828), 488 × 120: resim, ad, sağında can kareleri ve kalkan, altında niyet, eksi can ve kısa tanım; şerit kırmızı.</summary>
        [Test]
        public void Card_SitsWhereTheDesignDrawsIt()
        {
            WithHud(r =>
            {
                var card = Robot("Ateş → Agnes", "Bitişiğe vurur, hasarlı dolabı onarır"); card.Armored = true; card.Rows[0].Value = "−1"; r.Show(card);
                At(r, r.Card, 1416, 828, 488, 120);
                Assert.IsFalse(r.Panel.Selected); Assert.AreEqual(SteelPanelGraphic.StripKind.Alert, r.Panel.Strip); Assert.IsTrue(r.Panel.raycastTarget, "tahtaya geçirmez");
                var picture = r.Get<Image>("picture"); At(r, picture, 1434, 838, 100, 100); Assert.AreEqual("thumb_bakim", picture.sprite.name); Assert.AreEqual(Color.white, picture.color, "resim boyanmaz");
                var glow = r.Get<SteelPlateGraphic>("glow"); At(r, glow, 1464, 878, 40, 40); Assert.IsTrue(glow.gameObject.activeSelf); Assert.Less(glow.transform.GetSiblingIndex(), picture.transform.GetSiblingIndex(), "ışık resmin arkasında");
                Written(r, r.Text("title"), "Bakım robotu", TextX, 866, DeskFont.LfBold, 25, Ink);

                float at = End(r, r.Text("title")) + 14; var pips = r.Squares; CollectionAssert.AreEqual(new[] { Part.PipAi, Part.PipAi }, r.Pips); At(r, pips[0], at, 848, 18, 18); At(r, pips[1], at + 23, 848, 18, 18);
                At(r, r.Get<Image>("shield"), at + 2 * 23 + 5, 846, 22, 22); Assert.AreEqual(Shield, Hex(r.Get<Image>("shield").color));

                Written(r, r.Rows[0], "Ateş → Agnes", TextX, 898, DeskFont.LfMedium, 18, Ink2); Written(r, r.Rows[1], "Bitişiğe vurur, hasarlı dolabı onarır", TextX, 923, DeskFont.LfMedium, 18, Mute); Assert.AreEqual(2, r.Rows.Length);
                Written(r, r.Text("damage"), "−1", End(r, r.Rows[0]) + 12, 898, DeskFont.PlexMonoBold, 17, Damage);

                r.Hud.Render(new RaidViewModel { Turn = 1, Phase = "player" }); Assert.IsFalse(r.Card.gameObject.activeSelf, "üstüne gelinmemişken kapalı");
            });
        }

        /// <summary>Resmi ve canı olmayan kare: yazılar soldan başlar, kare ve kalkan yok, şerit nötr, boy aynı. Telsiz istasyonu: ekibin yeşil can kareleri
        /// ve şeridi. Vuruş önizlemesi: gidecek kareler çizgili, zaten kayıp olan boş; önizleme bitince eski kareler.</summary>
        [Test]
        public void TileStationAndStrike_FollowTheDesignsCards()
        {
            WithHud(r =>
            {
                r.Show(new RaidInspectorModel { Title = "F5", Armored = true, Rows = Lines("3 kare · güvenli") });
                At(r, r.Card, 1416, 828, 488, 120); Written(r, r.Text("title"), "F5", BareX, 866, DeskFont.LfBold, 25, Ink); Written(r, r.Rows.Single(), "3 kare · güvenli", BareX, 898, DeskFont.LfMedium, 18, Ink2);
                Assert.IsFalse(r.Get<Image>("picture").gameObject.activeSelf || r.Get<SteelPlateGraphic>("glow").gameObject.activeSelf || r.Get<Image>("shield").gameObject.activeSelf || r.Text("damage").gameObject.activeSelf); CollectionAssert.IsEmpty(r.Pips);
                Assert.AreEqual(SteelPanelGraphic.StripKind.Neutral, r.Panel.Strip);
                r.Show(new RaidInspectorModel { Title = "F5" }); CollectionAssert.IsEmpty(r.Rows, "satırsız kart"); At(r, r.Card, 1416, 828, 488, 120);

                r.Show(new RaidInspectorModel { Title = "Telsiz istasyonu", Tone = RaidInspectTone.Station, Hp = 2, Max = 3, Rows = Lines("yıkılırsa GÜVEN −1", "üçü de yıkılırsa baskın kaybedilir") });
                CollectionAssert.AreEqual(new[] { Part.Pip, Part.Pip, Part.PipLost }, r.Pips, "ekibin yeşil can kareleri"); Assert.AreEqual(SteelPanelGraphic.StripKind.Team, r.Panel.Strip); Assert.AreEqual(2, r.Rows.Length);
                r.Show(new RaidInspectorModel { Title = "Agnes", Tone = RaidInspectTone.Own, Hp = 3, Max = 3 }); Assert.IsTrue(r.Pips.All(p => p == Part.Pip)); Assert.AreEqual(SteelPanelGraphic.StripKind.Team, r.Panel.Strip);

                var struck = Robot("niyeti silinir"); struck.HpAfter = 1; r.Show(struck); CollectionAssert.AreEqual(new[] { Part.PipAi, Part.PipGoing }, r.Pips);
                struck.Max = 3; struck.HpAfter = 0; r.Show(struck); CollectionAssert.AreEqual(new[] { Part.PipGoing, Part.PipGoing, Part.PipLost }, r.Pips, "ölecek makine");
                struck.HpAfter = 2; r.Show(struck); CollectionAssert.AreEqual(new[] { Part.PipAi, Part.PipAi, Part.PipLost }, r.Pips, "zırhın karşıladığı vuruş");
                r.Show(Robot("Ateş → Agnes")); CollectionAssert.AreEqual(new[] { Part.PipAi, Part.PipAi }, r.Pips, "önizleme bitince");
            });
        }

        /// <summary>7 canlı hedef dolapta (zırhlı düğüm) yedi kare ve kalkan kartın içinde; ad yer açmak için küçülür ve karelere değmez.</summary>
        [Test]
        public void SevenHearts_AllShown_InsideTheCard()
        {
            WithHud(r =>
            {
                var target = new RaidInspectorModel { Title = "YZ düğüm dolabı", Thumb = "thumb_yz_dugumu", Tone = RaidInspectTone.Ai, Armored = true, Hp = 7, Max = 7, Rows = Lines("Hedef dolabı: kırılınca bütün ekip girişten çıkar") };
                r.Show(target); Assert.IsTrue(r.Get<Image>("picture").gameObject.activeSelf);
                CollectionAssert.AreEqual(Enumerable.Repeat(Part.PipAi, 7), r.Pips); var pips = r.Squares; for (int i = 1; i < 7; i++) At(r, pips[i], Point(r, pips[0].transform.position).x + 23 * i, 848, 18, 18);
                Assert.AreEqual(14, Point(r, pips[0].transform.position).x - End(r, r.Text("title")), .5f, "adla kareler arası");
                var shield = r.Get<Image>("shield"); Assert.IsTrue(shield.gameObject.activeSelf, "EMP'ye zırhı kartta"); Assert.AreEqual(Shield, Hex(shield.color)); Assert.AreEqual(5 + 5 + 22, RightOf(r, shield) - RightOf(r, pips[6]), .05f); Assert.LessOrEqual(RightOf(r, shield), Right + .05f);

                target.Hp = 5; r.Show(target); CollectionAssert.AreEqual(Enumerable.Repeat(Part.PipAi, 5).Concat(new[] { Part.PipLost, Part.PipLost }), r.Pips, "kaybedilen kareler çerçeve");
                target.Hp = 7; target.HpAfter = 6; r.Show(target); CollectionAssert.AreEqual(Enumerable.Repeat(Part.PipAi, 6).Append(Part.PipGoing), r.Pips); Assert.LessOrEqual(RightOf(r, shield), Right + .05f, "kartın içinde");
                r.Show(Robot("Ateş → Agnes")); Assert.AreEqual(25, r.Text("title").fontSize, 1e-3f, "küçülme kalmaz"); Assert.IsFalse(shield.gameObject.activeSelf);
            });
        }

        /// <summary>İlk satır açık, ikincisi soluk. Uzun satır önce küçülür (en az 15 px), sığmazsa 25 px adımla sarar; hangi satır sararsa sarsın öbürü de
        /// çizilir, kart yukarı uzar, alt kenarı yerinde kalır. Ek bilgi aynı satıra " · " ile eklenir.</summary>
        [Test]
        public void Rows_ColourSizeWrapAndHeight()
        {
            const string Long = "Üstünden yürünür; üstüne itilen ya da çekilen birim 1 hasar alır.";
            WithHud(r =>
            {
                var card = Robot("Sisli kare: ateş kesilir", "Hedef dolabı: kırılınca bütün ekip girişten çıkar", "üçüncü"); card.Rows[0].Detail = "bu tur"; r.Show(card);
                Written(r, r.Rows[0], "Sisli kare: ateş kesilir · bu tur", TextX, 898, DeskFont.LfMedium, 18, Ink2); Assert.AreEqual(2, r.Rows.Length, "en çok iki satır");
                Assert.That(r.Rows[1].fontSize, Is.InRange(15f, 17.99f), "önce küçülür"); r.Rows[1].ForceMeshUpdate(); Assert.AreEqual(1, r.Rows[1].textInfo.lineCount); Assert.LessOrEqual(End(r, r.Rows[1]), Right + .5f); At(r, r.Card, 1416, 828, 488, 120);

                r.Show(Robot("Ateş → Agnes", Long)); At(r, r.Card, 1416, Bottom - 145, 488, 145);
                Written(r, r.Rows[0], "Ateş → Agnes", TextX, 873, DeskFont.LfMedium, 18, Ink2); Written(r, r.Rows[1], Long, TextX, 898, DeskFont.LfMedium, 15, Mute);
                r.Rows[1].ForceMeshUpdate(); var info = r.Rows[1].textInfo; Assert.AreEqual(2, info.lineCount); Assert.AreEqual(25, info.lineInfo[0].baseline - info.lineInfo[1].baseline, .01f, "sarma adımı");

                r.Show(Robot(Long, "ikinci")); At(r, r.Card, 1416, Bottom - 145, 488, 145); Assert.AreEqual(2, r.Rows.Length, "ilk satır sarsa da ikincisi çizilir");
                Written(r, r.Rows[0], Long, TextX, 873, DeskFont.LfMedium, 15, Ink2); Written(r, r.Rows[1], "ikinci", TextX, 923, DeskFont.LfMedium, 18, Mute);
                r.Show(Robot(Long, Long)); At(r, r.Card, 1416, Bottom - 170, 488, 170); Written(r, r.Rows[1], Long, TextX, 898, DeskFont.LfMedium, 15, Mute);
                r.Show(Robot(Long)); At(r, r.Card, 1416, 828, 488, 120); Written(r, r.Rows.Single(), Long, TextX, 898, DeskFont.LfMedium, 15, Ink2);
                r.Show(Robot("Ateş → Agnes", "ikinci")); Written(r, r.Rows[1], "ikinci", TextX, 923, DeskFont.LfMedium, 18, Mute); At(r, r.Card, 1416, 828, 488, 120);
            });
        }

        /// <summary>Eksi can ilk satırın sonunda, satırın tabanında; uzun niyet ona yer bırakır ve kartın sağ payını geçmez. Değersiz satırda kapalı.</summary>
        [Test]
        public void Damage_FollowsTheFirstRow()
        {
            WithHud(r =>
            {
                var damage = r.Text("damage"); var card = Robot("Koşu darbesi → Güvenlik dronu · bu tur", "ikinci"); card.Rows[0].Value = "−2"; r.Show(card);
                Assert.IsTrue(damage.gameObject.activeSelf); Assert.AreEqual("−2", damage.text); var at = Point(r, damage.transform.position); Assert.AreEqual(End(r, r.Rows[0]) + 12, at.x, .05f); Assert.AreEqual(Point(r, r.Rows[0].transform.position).y, at.y, .001f);
                Assert.LessOrEqual(End(r, damage), Right + .5f);
                r.Show(Robot("Ateş → Agnes")); Assert.IsFalse(damage.gameObject.activeSelf);
                card = Robot("ilk", "ikinci"); card.Rows[1].Value = "−1"; r.Show(card); Assert.IsFalse(damage.gameObject.activeSelf, "yalnız ilk satırın değeri");
            });
        }

        /// <summary>Satırdaki → tasarımın ince oku: yazıdaki yerinde, iki yanındaki yazıya değmeden, satırın renginde. Yazı tipinde ok aranmaz (yedek yazı
        /// tipine düşmez); küçülen satırda ok da küçülür; oksuz satırda kapalı.</summary>
        [Test]
        public void RowArrow_IsDrawnWhereTheDesignsArrowIs()
        {
            WithHud(r =>
            {
                void Between(int row, char next)
                {
                    var text = r.Rows[row]; var arrow = r.Arrows[row]; Assert.IsTrue(arrow.gameObject.activeInHierarchy); text.ForceMeshUpdate(); var info = text.textInfo; var chars = info.characterInfo.Take(info.characterCount).ToArray();
                    CollectionAssert.DoesNotContain(chars.Select(c => c.character), '→'); float X(Vector3 local) => Point(r, text.transform.TransformPoint(local)).x;
                    int after = Array.FindIndex(chars, c => c.character == next), before = after - 1; while (chars[before].character == ' ') before--;
                    float from = X(chars[before].topRight), to = X(chars[after].topLeft), k = text.fontSize / 18, baseline = Point(r, text.transform.position).y;
                    var box = arrow.rectTransform; At(r, arrow, Point(r, box.position).x, baseline - 7 * k, 14 * k, 8 * k); Assert.Greater(Point(r, box.position).x, from, "solundaki yazı"); Assert.Less(RightOf(r, arrow), to, "sağındaki yazı"); Assert.AreEqual(Hex(text.color), Hex(arrow.color));
                }
                r.Show(Robot("Ateş → Bora", "Kilit → Cem")); Assert.AreEqual(2, r.Arrows.Length); Between(0, 'B'); Between(1, 'C'); Assert.AreEqual((Ink2, Mute), (Hex(r.Arrows[0].color), Hex(r.Arrows[1].color)));
                r.Show(Robot("Yeni geldi · koşu darbesi → Güvenlik dronu · E3")); Assert.That(r.Rows[0].fontSize, Is.InRange(15f, 17.99f)); Between(0, 'G');

                r.Show(Robot("Agnes bekler", "ikinci")); Assert.IsFalse(r.Arrows.Any(a => a.gameObject.activeInHierarchy), "oksuz satır");
            });
        }

        /// <summary>Kuralın karesi: sol şerit kuralın renginde; rengi veri verir (kuralın mark'ı, başlık uiText'i), verilmeyince şerit ve başlık tonun kendisi.</summary>
        [Test]
        public void RuleStrip_OpensOnlyWithARulesColour()
        {
            WithHud(r =>
            {
                var card = Robot("Ateş → Agnes"); Assert.IsNull(card.Rule);
                card.Rule = new Color32(0xF2, 0xB3, 0x3D, 255); r.Show(card); Assert.AreEqual(SteelPanelGraphic.StripKind.Rule, r.Panel.Strip); Assert.AreEqual("F2B33D", Hex(r.Panel.StripColor)); At(r, r.Card, 1416, 828, 488, 120);
                Assert.AreEqual(Ink, Hex(r.Text("title").color), "başlığın rengi verilmezse açık");
                card.RuleTitle = new Color32(0xC9, 0xAA, 0xF2, 255); r.Show(card); Assert.AreEqual("C9AAF2", Hex(r.Text("title").color), "başlık kuralın uiText'i");
                card.Rule = null; card.RuleTitle = null; r.Show(card); Assert.AreEqual(SteelPanelGraphic.StripKind.Alert, r.Panel.Strip); Assert.AreEqual(Ink, Hex(r.Text("title").color));
            });
        }

        static IEnumerable<string> Machines => Baskin.UnitTypes.Where(t => t.Value.Side == 'e').Select(t => t.Key);

        /// <summary>Her makinenin kısa tanımı iki dilde kartta tek satırdır ve en küçük boyun altına inmez; adı da can kareleri ve kalkanla birlikte
        /// kendi en küçük boyunun üstünde kalır.</summary>
        [Test]
        public void Brief_EveryMachineFitsBothLanguages()
        {
            float least = RaidTheme.Active.Number("hud.ek5.inspect.row.minFontPx"), titleLeast = RaidTheme.Active.Number("hud.ek5.inspect.title.minFontPx"); Assert.AreEqual((15f, 17f), (least, titleLeast));
            WithHud(r =>
            {
                var briefs = new HashSet<string>();
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                    foreach (var type in Machines)
                    {
                        DeskLoc.Instance.SetLanguage(lang); var data = Baskin.UnitTypes[type]; string brief = RaidInspectText.Brief(type), at = lang + " " + type + " · " + brief;
                        Assert.IsFalse(string.IsNullOrEmpty(brief), at); Assert.IsTrue(briefs.Add(brief), at + ": tanımı çevrilmemiş ya da başka makineninki");
                        r.Show(new RaidInspectorModel { Title = data.Name, Thumb = "thumb_" + type, Tone = RaidInspectTone.Ai, Armored = true, Hp = data.Hp, Max = data.Hp, Rows = Lines("Ateş → Agnes", brief) });
                        var row = r.Rows[1]; row.ForceMeshUpdate(); Assert.AreEqual(brief, Plain(row.text)); Assert.AreEqual(1, row.textInfo.lineCount, at); Assert.GreaterOrEqual(row.fontSize, least, at); Assert.LessOrEqual(End(r, row), Right + .5f, at);
                        Assert.GreaterOrEqual(r.Text("title").fontSize, titleLeast, at + ": ad"); Assert.LessOrEqual(RightOf(r, r.Get<Image>("shield")), Right + .05f, at); At(r, r.Card, 1416, 828, 488, 120);
                    }
            });
        }

        /// <summary>Her makine türünün, kopya dolabının ve hedefin küçük resmi var: eksik olan karta resimsiz düşerdi.</summary>
        [Test]
        public void EveryMachine_HasAPicture()
        {
            var thumbs = AssetDatabase.LoadAssetAtPath<RaidThumbLibrary>(Thumbs); Assert.IsNotNull(thumbs, Thumbs);
            WithHud(r => Assert.AreSame(thumbs, r.Get<RaidThumbLibrary>("thumbs"), "kart bu kütüphaneden okur"));
            Assert.GreaterOrEqual(Machines.Count(), 15); CollectionAssert.IsEmpty(Machines.Where(t => thumbs.Find("thumb_" + t) == null), "resimsiz makine");
            CollectionAssert.AllItemsAreUnique(Machines.Select(t => thumbs.Find("thumb_" + t)), "her makinenin kendi resmi");
            foreach (var other in new[] { "thumb_spawner", "thumb_yz_dugumu" }) Assert.IsNotNull(thumbs.Find(other), other);
        }

        /// <summary>Verinin bütün kartları iki dilde kartın içinde: her birim ve nesne türü, duvar, kanal ve boş kare; başlık en küçük boyunun altına inmez,
        /// yazılar kartın sağ payını geçmez, kart ekrandan ve üstündeki düğmelerden taşmaz; makinenin resmi kendi türünün.</summary>
        [Test]
        public void EveryTilesCard_FitsBothLanguages()
        {
            var owner = new GameObject("Kart verisi"); owner.SetActive(false);
            try
            {
                var source = owner.AddComponent<LiveRaidDataSource>(); var so = new SerializedObject(source);
                so.FindProperty("theme").objectReferenceValue = SadeTheme.Active; so.ApplyModifiedPropertiesWithoutUndo();
                WithHud(r =>
                {
                    var seen = new HashSet<string>(); float longest = 0; string highest = null;
                    foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                    {
                        DeskLoc.Instance.SetLanguage(lang);
                        var b = Baskin.Create(new RaidParams { Seed = 11, Compute = 3 });
                        var free = Enumerable.Range(0, 64).Select(i => new Vector2Int(i % 8, i / 8)).Where(t => Baskin.CellAt(b, t.x, t.y).T == "floor" && Baskin.CellAt(b, t.x, t.y).O == null && Baskin.UnitAt(b, t.x, t.y) == null).ToArray();
                        b.Cells[free[0].y, free[0].x].T = "wall"; b.Cells[free[1].y, free[1].x].T = "cable"; b.Cells[free[2].y, free[2].x].Smoke = true;
                        var unit = b.Units.First(u => u.Side == 'e'); string type = unit.Type;
                        void Check(Vector2Int tile, string what)
                        {
                            var card = Kit.Card(source, tile); r.Show(card); string at = lang + " " + what + " · " + card.Title; seen.Add(what);
                            var title = r.Text("title"); Assert.GreaterOrEqual(title.fontSize, 17f, at + ": başlık küçüldü"); float start = r.Get<Image>("picture").gameObject.activeSelf ? TextX : BareX;
                            foreach (var text in r.Rows.Append(title))
                            {
                                text.ForceMeshUpdate(); Vector2 max = Point(r, text.transform.TransformPoint(text.textBounds.max)), min = Point(r, text.transform.TransformPoint(text.textBounds.min));
                                Assert.LessOrEqual(max.x, Right + .5f, at + ": " + Plain(text.text)); Assert.GreaterOrEqual(min.x, start - 1, at); Assert.LessOrEqual(min.y, Bottom, at + ": alt kenar"); Assert.GreaterOrEqual(text.fontSize, 15f - 1e-3f, at);
                            }
                            var h = ((RectTransform)r.Card.transform).rect.height; if (h > longest) { longest = h; highest = at; }
                            Assert.AreEqual(0, (h - 120) % 25, 1e-3f, at + ": boy yalnız satır sayısından"); if (r.Text("damage").gameObject.activeSelf) Assert.LessOrEqual(End(r, r.Text("damage")), Right + .5f, at + ": eksi can");
                            var all = card.Rows.Select(x => string.IsNullOrEmpty(x.Detail) ? Plain(x.Text) : Plain(x.Text + " · " + x.Detail)).ToArray(); var drawn = r.Rows.Select(x => Plain(x.text)).ToArray();
                            CollectionAssert.AreEqual(all, drawn, at + ": satır kayboldu"); Assert.LessOrEqual(all.Length, RaidInspectText.MaxLines, at);
                            // Satırlar birbirinin üstüne binmez: ikincinin tabanı ilkinin son satırının bir adım altında
                            if (drawn.Length == 2) Assert.AreEqual(25 * r.Rows[0].textInfo.lineCount, Point(r, r.Rows[1].transform.position).y - Point(r, r.Rows[0].transform.position).y, .01f, at + ": satır arası");
                        }
                        source.OpenForValidation(b);
                        foreach (var (tile, what) in new[] { (free[0], "duvar"), (free[1], "kanal"), (free[2], "sis"), (free[3], "boş") }) Check(tile, what);
                        foreach (var kind in Baskin.ObjNames.Keys) { Baskin.CellAt(b, free[4].x, free[4].y).O = new Baskin.Obj { K = kind, Hp = 2, Max = 3 }; Check(free[4], "nesne " + kind); }
                        foreach (var kind in Baskin.UnitTypes.Keys)
                        {
                            unit.Type = kind; Check(new Vector2Int(unit.X, unit.Y), "birim " + kind);
                            if (Baskin.UnitTypes[kind].Side == 'e') Assert.AreEqual("thumb_" + kind, r.Get<Image>("picture").sprite.name, "makinenin resmi");
                        }
                        unit.Type = type;
                        foreach (var u in b.Units.Where(u => u.Side == 'p')) Check(new Vector2Int(u.X, u.Y), "ekip " + u.Type);
                    }
                    TestContext.WriteLine(seen.Count + " tür, iki dil; en uzun kart " + longest + " px: " + highest);
                    Assert.Greater(seen.Count, 30); Assert.Less(longest, Bottom - 122, "sağ üst düğmelere değmez");
                });
            }
            finally { Object.DestroyImmediate(owner); }
        }

        /// <summary>Şeridin ve can karelerinin tonu türden: makine, hedef ve kopya dolabı kırmızı; ekip ve telsiz istasyonu yeşil; boş kare ve
        /// engel nötr. Kalkan zırhlı birimde ve hedef dolapta. Verideki anahtar işareti yalnız bakım robotunda.</summary>
        [Test]
        public void Data_ToneIconAndShieldPerKind()
        {
            var owner = new GameObject("Kart verisi"); owner.SetActive(false);
            try
            {
                var source = owner.AddComponent<LiveRaidDataSource>(); var so = new SerializedObject(source);
                so.FindProperty("theme").objectReferenceValue = SadeTheme.Active; so.ApplyModifiedPropertiesWithoutUndo();
                var b = Baskin.Create(new RaidParams { Seed = 11, Compute = 3 }); source.OpenForValidation(b);
                var tile = Enumerable.Range(0, 64).Select(i => new Vector2Int(i % 8, i / 8)).First(t => Baskin.CellAt(b, t.x, t.y).T == "floor" && Baskin.CellAt(b, t.x, t.y).O == null && Baskin.UnitAt(b, t.x, t.y) == null);
                Assert.AreEqual((RaidInspectTone.Plain, false, false), Read(tile), "boş kare");
                foreach (var (kind, tone, shield) in new[] { ("node", RaidInspectTone.Ai, true), ("core", RaidInspectTone.Ai, true), ("spawner", RaidInspectTone.Ai, false), (Baskin.StationKind, RaidInspectTone.Station, false),
                             ("cool", RaidInspectTone.Plain, false), ("tel", RaidInspectTone.Plain, false) })
                { Baskin.CellAt(b, tile.x, tile.y).O = new Baskin.Obj { K = kind, Hp = 1, Max = 1 }; Assert.AreEqual((tone, false, shield), Read(tile), kind); }
                var robot = b.Units.First(u => u.Side == 'e'); string type = robot.Type; int armor = robot.Armor; robot.Armor = 0;
                robot.Type = "bakim"; Assert.AreEqual((RaidInspectTone.Ai, true, false), Read(new Vector2Int(robot.X, robot.Y)), "bakım robotu");
                robot.Type = "dron"; robot.Armor = 1; Assert.AreEqual((RaidInspectTone.Ai, false, true), Read(new Vector2Int(robot.X, robot.Y)), "zırhlı dron"); robot.Type = type; robot.Armor = armor;
                var tech = b.Units.First(u => u.Side == 'p'); tech.Armor = 0; Assert.AreEqual((RaidInspectTone.Own, false, false), Read(new Vector2Int(tech.X, tech.Y)), "ekip");

                (RaidInspectTone, bool, bool) Read(Vector2Int at) { var card = Kit.Card(source, at); Assert.AreEqual(-1, card.HpAfter); return (card.Tone, card.Wrench, card.Armored); }
            }
            finally { Object.DestroyImmediate(owner); }
        }
    }
}
