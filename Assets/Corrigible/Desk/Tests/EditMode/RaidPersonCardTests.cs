using System;
using System.Collections.Generic;
using System.Linq;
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
    /// Seçili kişi kartı (<see cref="RaidPersonCardView"/>, RaidHud.prefab › Corners › Person card; SonSalter_BaskinYenileme PROMPT §5): portre, ad, can,
    /// sayılar, hamle kutuları, damga. Beklenen yerler ve renkler tasarımın ölçülerinden (<c>veri/hud_olculer.json</c>) elle yazılıdır. Parçaların çizimi
    /// <see cref="SteelPanelGraphicTests"/>'te, satırların verisi <see cref="SadeRaidHudTests"/> ve <see cref="FacilityGearSceneTests"/>'te. Sahnesiz.
    /// </summary>
    public sealed class RaidPersonCardTests
    {
        const string Prefab = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab";
        const string Icons = "Assets/Corrigible/Settings/RaidIconLibrary.asset";
        const string Ink = "F3EBE1", Mute = "A9B3B2", Teal = "87E7AB", Shield = "D7DEDF", Amber = "F0A830", Yellow = "F5D646", Dark = "17150A";
        /// <summary>Kartın sol kenarı ve ilk kutunun karttaki yeri.</summary>
        const float Left = 16, BoxX = 187, BoxY = 112;

        sealed class Rig
        {
            public RaidHudView Hud; public RaidPersonCardView Card;
            public TMP_Text Text(string field) => PersonCardProbe.Get<TMP_Text>(Card, field);
            public T Get<T>(string field) where T : Object => PersonCardProbe.Get<T>(Card, field);
            public List<PersonCardProbe.Row> Rows => PersonCardProbe.Rows(Card);
            /// <summary>Açık can kareleri, soldan sağa.</summary>
            public Part[] Pips => PersonCardProbe.All<SteelPartGraphic>(Card, "pips").Where(p => p.gameObject.activeSelf).Select(p => p.Kind).ToArray();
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
                body(new Rig { Hud = hud, Card = PersonCardProbe.Card(hud) });
            }
            finally { DeskLoc.Instance.SetLanguage(lang); Object.DestroyImmediate(canvas); }
        }

        /// <summary>Agnes: zırhlı, portresiz; iki yetenek, bir ekipman ve pusu (dört kutu).</summary>
        static RaidViewModel Agnes() => Vm(new RaidTeamModel { Letter = 'T', Person = "Agnes", Role = "Teknisyen", Hp = 2, Max = 2, Armor = 1, MoveRange = 4, Power = 1, Ability = true, Move = true },
            new RaidCardRow { Text = "Sabotaj", Move = "sabotaj", Value = "bitişik kare", Reach = "1" }, new RaidCardRow { Text = "İkmal alma", Move = "ikmal", Value = "bitişik kare", Reach = "1" });

        static RaidViewModel Vm(RaidTeamModel person, params RaidCardRow[] rows)
        {
            var team = new[] { 'T', 'E', 'A' }.Select(l => l == person.Letter ? person : new RaidTeamModel { Letter = l, Hp = 3, Max = 3 }).ToArray();
            return new RaidViewModel { Turn = 2, Phase = "player", Team = team, UnitCard = person, UnitRows = rows,
                GearRows = new[] { new RaidCardRow { Text = "Örme seti", Move = "tel", Value = "×2", Reach = "×2" } }, ActionRows = new[] { new RaidCardRow { Text = "Pusu", Move = "pusu" } }, ActionKey = 0 };
        }

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <summary>Renk, <paramref name="hex"/>'in panel üstünde bu saydamlıktaki opak karşılığı.</summary>
        static void Same(string hex, float alpha, Color actual, string what)
        {
            Assert.IsTrue(ColorUtility.TryParseHtmlString("#" + hex, out var ink)); var c = SteelGraphic.OnPanel(RaidTheme.Active, ink, alpha);
            for (int i = 0; i < 3; i++) Assert.AreEqual(c[i], actual[i], .006f, what + ": beklenen " + Hex(c) + ", çizilen " + Hex(actual));
        }

        const string Open = "açık", Armed = "kurulu", Spent = "harcanmış", Blocked = "kapalı", Hover = "üstünde";

        /// <summary>Kutunun görünen hâli: sarı dolu, üstü çizili, kesik çerçeveli, düz çerçeveli ya da çerçevesiz.</summary>
        static string Look(PersonCardProbe.Row row) =>
            Hex(row.Face.Fill) == Yellow ? Armed : row.Struck ? Spent : row.Face.EdgeWidth <= 0 ? Open : row.Face.Dash != Vector2.zero ? Blocked : Hover;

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

        /// <summary>Yazının tabanı, fontu, boyu ve rengi; <paramref name="x"/> yazının dayandığı yer (sol, orta ya da sağ).</summary>
        static void Written(Rig r, TMP_Text text, string s, float x, float baseline, DeskFont font, float px, string hex)
        {
            var at = Point(r, text.transform.position);
            Assert.AreEqual(s, text.text); Assert.AreEqual(x, at.x, .05f, s + " x"); Assert.AreEqual(baseline, at.y, .001f, s + " tabanı");
            Assert.AreSame(DeskTheme.Active.Font(font), text.font, s); Assert.AreEqual(px, text.fontSize, 1e-3f, s); Assert.AreEqual(hex, Hex(text.color), s);
            Assert.AreEqual(VerticalAlignmentOptions.Baseline, text.verticalAlignment, s); Assert.AreEqual(TextWrappingModes.NoWrap, text.textWrappingMode, s); Assert.IsFalse(text.enableAutoSizing, s);
        }

        /// <summary>Dört kutulu kart (16; 858), 574 × 206: portre kutusunda harf, ad, kit, sağda adım ve güç, can kareleri ve kalkan, altta kutular.</summary>
        [Test]
        public void Card_SitsWhereTheDesignDrawsIt()
        {
            WithHud(r =>
            {
                r.Hud.Render(Agnes());
                DeskFont bold = DeskFont.LfBold, mono = DeskFont.PlexMonoSemiBold;
                At(r, r.Card, 16, 858, 574, 206);
                var panel = r.Card.GetComponent<SteelPanelGraphic>(); Assert.AreEqual(SteelPanelGraphic.StripKind.Guide, panel.Strip); Assert.IsFalse(panel.Selected); Assert.IsTrue(panel.raycastTarget, "tahtaya geçirmez");
                At(r, r.Get<SteelPlateGraphic>("portraitBack"), 35, 872, 150, 178); Assert.AreEqual("0C1112", Hex(r.Get<SteelPlateGraphic>("portraitBack").Fill));
                var frame = r.Get<SteelPlateGraphic>("portraitFrame"); At(r, frame, 35, 872, 150, 178); Same(Teal, .55f, frame.Edge, "portrenin çerçevesi"); Assert.AreEqual(2, frame.EdgeWidth); Assert.AreEqual(Vector2.zero, frame.Dash);
                Written(r, r.Text("letter"), "T", 110, 988, bold, 76, Teal);
                Written(r, r.Text("person"), "Agnes", 203, 900, bold, 31, Ink); Written(r, r.Text("role"), "Teknisyen", 203, 924, DeskFont.LfMedium, 17, Mute);

                // Adım ve güç kartın sağ payına dayalı: simge, sayı; yazıyla adı yok
                float edge = 16 + 574 - 18;
                foreach (var (text, icon, value, sprite) in new[] { ("power", "powerIcon", "1", "guc"), ("move", "moveIcon", "4", "adim") })
                {
                    edge -= r.Text(text).GetPreferredValues(value).x; Written(r, r.Text(text), value, edge, 899, mono, 24, Ink);
                    var image = r.Get<Image>(icon); edge -= 6 + 26; At(r, image, edge, 877, 26, 26); Assert.AreEqual(Mute, Hex(image.color)); Assert.AreEqual(sprite, image.sprite.name); edge -= 20;
                }

                var pips = PersonCardProbe.All<SteelPartGraphic>(r.Card, "pips"); At(r, pips[0], 203, 937, 21, 21); At(r, pips[1], 229, 937, 21, 21); CollectionAssert.AreEqual(new[] { Part.Pip, Part.Pip }, r.Pips);
                At(r, r.Get<Image>("shield"), 260, 935, 25, 25); Assert.AreEqual(Shield, Hex(r.Get<Image>("shield").color));
                Assert.IsFalse(r.Get<Image>("loadIcon").gameObject.activeSelf || r.Text("loadLabel").gameObject.activeSelf, "yük yok"); Assert.IsFalse(r.Get<SteelPartGraphic>("stamp").gameObject.activeSelf, "damga yok");

                var rows = r.Rows; Assert.AreEqual(4, rows.Count);
                for (int i = 0; i < 4; i++)
                {
                    float left = Left + BoxX + 94 * i; string name = new[] { "Sabotaj", "İkmal alma", "Örme seti", "Pusu" }[i];
                    At(r, rows[i].View, left, 970, 86, 80); At(r, rows[i].Icon, left + 24, 979, 38, 38); Assert.AreEqual(new[] { "sabotaj", "ikmal", "tel", "pusu" }[i], rows[i].Icon.sprite.name);
                    Written(r, rows[i].Label, name, left + 43, 1036, DeskFont.LfSemiBold, 14.5f, Ink); Assert.AreEqual(HorizontalAlignmentOptions.Center, rows[i].Label.horizontalAlignment, name);
                }
                CollectionAssert.AreEqual(new[] { "1", "1", "×2", null }, rows.Select(x => x.Value), "köşede yalnız sayı");
                Written(r, rows[0].ValueText, "1", Left + BoxX + 80, 987, mono, 13, Mute); Assert.AreEqual(HorizontalAlignmentOptions.Right, rows[0].ValueText.horizontalAlignment);
                PersonCardProbe.AssertFits(r.Card, "Agnes");
            });
        }

        /// <summary>
        /// Kutunun hâlleri: kullanılabilir; kurulu sarı dolu, yazısı koyu; harcanmış soluk (.38) ve üstü çizili; kullanılamıyor soluk (.55), kesik
        /// çerçevede, çizgisiz. Kurulu eylem harcanmış sayılsa da sarı kalır. Ekipman kuruluyken eyleminin adını yazar.
        /// </summary>
        [Test]
        public void Boxes_HaveTheDesignsStates()
        {
            WithHud(r =>
            {
                var vm = Agnes();
                vm.UnitRows[0] = new RaidCardRow { Text = "Sabotaj", Move = "sabotaj", Reach = "1", Used = true, Spent = true };
                vm.UnitRows[1] = new RaidCardRow { Text = "EMP atışı", Move = "emp", Reach = "2–5", Armed = true };
                vm.GearRows = new[] { new RaidCardRow { Text = "Örme seti", Label = "Kalas kur", Move = "kalas", Reach = "×2" } };
                vm.ActionRows = new[] { new RaidCardRow { Text = "Koşu darbesi", Move = "kosu", Reach = "3", Used = true } };
                r.Hud.Render(vm);
                var rows = r.Rows;
                CollectionAssert.AreEqual(new[] { Spent, Armed, Open, Blocked }, rows.Select(Look));
                CollectionAssert.AreEqual(new[] { true, false, false, false }, rows.Select(x => x.Struck), "yalnız kullanılmışın üstü çizili");
                CollectionAssert.AreEqual(new[] { "1", "2–5", "×2", "3" }, rows.Select(x => x.Value)); Assert.AreEqual("Kalas kur", rows[2].Name);
                CollectionAssert.AreEqual(new[] { "sabotaj", "emp", "kalas", "kosu" }, rows.Select(x => x.Icon.sprite.name));

                Same(Ink, .075f, rows[2].Face.Fill, "zemin"); Assert.AreEqual(0, rows[2].Face.EdgeWidth, "çerçevesiz");
                Assert.AreEqual((Ink, Ink, Mute), (Hex(rows[2].Label.color), Hex(rows[2].Icon.color), Hex(rows[2].ValueText.color)));
                Assert.AreEqual((Yellow, Dark, Dark, Dark), (Hex(rows[1].Face.Fill), Hex(rows[1].Label.color), Hex(rows[1].Icon.color), Hex(rows[1].ValueText.color)), "kurulu"); Assert.AreEqual(0, rows[1].Face.EdgeWidth);
                foreach (var (row, alpha) in new[] { (rows[0], .38f), (rows[3], .55f) })
                {
                    Same(Ink, .075f * alpha, row.Face.Fill, row.Name + " zemini"); Same(Ink, alpha, row.Label.color, row.Name); Same(Ink, alpha, row.Icon.color, row.Name + " simgesi"); Same(Mute, alpha, row.ValueText.color, row.Name + " sayısı");
                }
                Assert.AreEqual(0, rows[0].Face.EdgeWidth, "harcanmışın çerçevesi yok");
                Same(Mute, .55f, rows[3].Face.Edge, "kesik çerçeve"); Assert.AreEqual(2, rows[3].Face.EdgeWidth); Assert.AreEqual(new Vector2(6, 5), rows[3].Face.Dash);

                // Çizgi simgenin ortasından, eğik
                var line = rows[0].Line; var at = Point(r, line.transform.position); Assert.AreEqual(Left + BoxX + 43, at.x, .05f); Assert.AreEqual(970 + 28, at.y, .01f);
                Assert.AreEqual(new Vector2(60, 3), line.rectTransform.rect.size); Assert.AreEqual(24, line.transform.localEulerAngles.z, .01f); Same(Ink, .38f, line.Fill, "çizgi");

                vm.UnitRows[1].Used = vm.UnitRows[1].Spent = true; r.Hud.Render(vm); Assert.AreEqual(Armed, Look(r.Rows[1])); Assert.IsFalse(r.Rows[1].Struck, "kurulu eylem çizilmez");
                r.Hud.Render(Agnes()); Assert.IsTrue(r.Rows.All(x => Look(x) == Open), "eski hâl kalmaz");
            });
        }

        /// <summary>Üstünde durulan kutu aydınlanır ve açık çerçeve alır; kurulu, harcanmış ve kapalı kutu değişmez ama üstünde durulduğunu bilir
        /// (hamle penceresi). İmleç çekilince eski hâli.</summary>
        [Test]
        public void Box_LightsUnderThePointer()
        {
            WithHud(r =>
            {
                var vm = Agnes(); vm.UnitRows[0].Armed = true; vm.UnitRows[1].Used = vm.UnitRows[1].Spent = true; vm.GearRows[0].Used = true; r.Hud.Render(vm);
                var before = r.Rows.Select(Look).ToArray(); CollectionAssert.AreEqual(new[] { Armed, Spent, Blocked, Open }, before);
                foreach (var row in r.Rows) { row.View.OnPointerEnter(null); Assert.IsTrue(row.View.Over, row.Name); }
                CollectionAssert.AreEqual(new[] { Armed, Spent, Blocked, Hover }, r.Rows.Select(Look));
                var face = r.Rows[3].Face; Same(Ink, .17f, face.Fill, "aydınlanan zemin"); Same(Ink, .6f, face.Edge, "açık çerçeve"); Assert.AreEqual(2, face.EdgeWidth);
                r.Hud.Render(vm); Assert.AreEqual(Hover, Look(r.Rows[3]), "yeniden çizim ışığı söndürmez");
                foreach (var row in r.Rows) { row.View.OnPointerExit(null); Assert.IsFalse(row.View.Over, row.Name); }
                CollectionAssert.AreEqual(before, r.Rows.Select(Look));
            });
        }

        /// <summary>Kutuya 14 px'te de sığmayan adda simge küçülüp yukarı çıkar ve ad iki satıra bölünür; kısa ad gelince eski düzen.</summary>
        [Test]
        public void LongNames_SplitInTwo_NeverUnder14Px()
        {
            WithHud(r =>
            {
                var vm = Agnes(); vm.UnitRows[0].Text = "Koşu darbesi"; vm.UnitRows[1].Text = "Uzun adlı ekipman"; r.Hud.Render(vm);
                float top = 970, left = Left + BoxX; var rows = r.Rows;
                Assert.IsTrue(rows[0].TwoLines, "Koşu darbesi"); Assert.AreEqual(14f, rows[0].Label.fontSize, 1e-3f); At(r, rows[0].Icon, left + 28, top + 6, 30, 30);
                var two = rows[1]; Assert.IsTrue(two.TwoLines); Assert.AreEqual("Uzun adlı ekipman", two.Name); Assert.AreEqual(14f, two.Label.fontSize, 1e-3f);
                At(r, two.Icon, left + 94 + 28, top + 6, 30, 30); Assert.AreEqual(top + 54, Point(r, two.Label.transform.position).y, .01f, "ilk satırın tabanı");
                two.Label.ForceMeshUpdate(); var info = two.Label.textInfo; Assert.AreEqual(2, info.lineCount); Assert.AreEqual(15, info.lineInfo[0].baseline - info.lineInfo[1].baseline, .01f, "satır adımı");
                PersonCardProbe.AssertFits(r.Card, "uzun adlar");

                r.Hud.Render(Agnes()); two = r.Rows[1]; Assert.IsFalse(two.TwoLines); Assert.AreEqual(14.5f, two.Label.fontSize, 1e-3f); At(r, two.Icon, left + 94 + 24, top + 9, 38, 38);
                Assert.AreEqual(top + 66, Point(r, two.Label.transform.position).y, .01f);
            });
        }

        /// <summary>Kart kutu sayısıyla büyür: üçe kadar 480, dörtte 574 px; sonrakiler alt satıra geçer ve kart yukarı uzar, alt kenarı yerinde kalır.
        /// Kimse seçili değilken ve saha günlüğü açıkken kart yok.</summary>
        [Test]
        public void Size_FollowsTheBoxes_ClosedWithoutSelection()
        {
            WithHud(r =>
            {
                for (int n = 1; n <= 10; n++)
                {
                    var vm = Agnes(); vm.GearRows = Array.Empty<RaidCardRow>(); vm.UnitRows = vm.UnitRows.Take(n).ToArray();
                    vm.ActionRows = Enumerable.Range(0, Mathf.Max(0, n - 2)).Select(i => new RaidCardRow { Text = "Pusu", Move = "pusu" }).ToArray();
                    r.Hud.Render(vm); var rows = r.Rows; Assert.AreEqual(n, rows.Count);
                    float w = n < 4 ? 480 : 574, h = n <= 4 ? 206 : n <= 8 ? 294 : 382; At(r, r.Card, 16, 1064 - h, w, h);
                    for (int i = 0; i < n; i++) At(r, rows[i].View, Left + BoxX + 94 * (i % 4), 1064 - h + BoxY + 88 * (i / 4), 86, 80);
                }
                var none = Agnes(); none.UnitCard = null; r.Hud.Render(none);
                Assert.IsFalse(r.Card.gameObject.activeSelf, "kimse seçili değilken kart yok");
                var logged = Agnes(); logged.FieldLog = new RaidFieldLogModel { Record = true, Lines = new[] { new RaidFieldLogLine { Text = "satır" } } }; r.Hud.Render(logged);
                Assert.IsFalse(r.Card.gameObject.activeSelf, "aynı köşede saha günlüğü açıkken kart yok (Ek5-V215)");
                r.Hud.Render(Agnes()); Assert.IsTrue(r.Card.gameObject.activeSelf); At(r, r.Card, 16, 858, 574, 206);
            });
        }

        /// <summary>Yük taşıyan kişi: sandık ve YÜK can karelerinin satırında, kartın sağ payına dayalı, iki dilde; rol yerinden oynamaz, en uzun can
        /// satırı ve kalkan yüke değmez.</summary>
        [Test]
        public void Load_StandsAtTheRightOfTheHearts()
        {
            WithHud(r =>
            {
                var vm = Agnes(); vm.UnitCard.Carrying = true; vm.UnitCard.Max = vm.UnitCard.Hp = 4;
                foreach (var (lang, name) in new[] { (DeskLang.Tr, "YÜK"), (DeskLang.En, "CARGO") })
                    foreach (float width in new[] { 574f, 480f })
                    {
                        DeskLoc.Instance.SetLanguage(lang); vm.ActionRows = width > 500 ? Agnes().ActionRows : Array.Empty<RaidCardRow>(); r.Hud.Render(vm);
                        var load = r.Text("loadLabel"); float x = 16 + width - 18 - load.GetPreferredValues(name).x;
                        Written(r, load, name, x, 953, DeskFont.PlexMonoSemiBold, 15, Amber); At(r, r.Get<Image>("loadIcon"), x - 26, 937, 20, 20); Assert.AreEqual(Amber, Hex(r.Get<Image>("loadIcon").color));
                        Written(r, r.Text("role"), "Teknisyen", 203, 924, DeskFont.LfMedium, 17, Mute);
                        var shield = new Vector3[4]; r.Get<Image>("shield").rectTransform.GetWorldCorners(shield); Assert.Less(Point(r, shield[3]).x, x - 26, lang + ": kalkan yüke değmez");
                    }
                vm.UnitCard.Carrying = false; r.Hud.Render(vm); Assert.IsFalse(r.Get<Image>("loadIcon").gameObject.activeSelf || r.Text("loadLabel").gameObject.activeSelf);
            });
        }

        /// <summary>Can kareleri: dolular yeşil, kayıplar boş çerçeve; zırh son karenin sağında, yoksa kalkan yok.</summary>
        [Test]
        public void Pips_ShowTheLoss_ShieldFollows()
        {
            WithHud(r =>
            {
                var vm = Agnes(); vm.UnitCard.Max = 4; vm.UnitCard.Hp = 1; r.Hud.Render(vm);
                CollectionAssert.AreEqual(new[] { Part.Pip, Part.PipLost, Part.PipLost, Part.PipLost }, r.Pips); At(r, r.Get<Image>("shield"), 203 + 4 * 26 + 5, 935, 25, 25);
                vm.UnitCard.Armor = 0; vm.UnitCard.Hp = 4; r.Hud.Render(vm);
                Assert.IsTrue(r.Pips.All(p => p == Part.Pip)); Assert.IsFalse(r.Get<Image>("shield").gameObject.activeSelf);
                // Baskına giren en yüksek can yuvalara sığar
                Assert.GreaterOrEqual(PersonCardProbe.All<SteelPartGraphic>(r.Card, "pips").Length, Baskin.UnitTypes.Values.Max(t => t.Hp) + 1);
            });
        }

        /// <summary>Köpekte adım da güç de yok, tutsakta (güç 0) yalnız adım; uzun ad sayılara değmeden küçülür.</summary>
        [Test]
        public void Stats_HiddenForTheDogAndTheCaptive_NameStopsBeforeThem()
        {
            WithHud(r =>
            {
                (bool Move, bool Power) Shown()
                {
                    Assert.AreEqual(r.Text("move").gameObject.activeSelf, r.Get<Image>("moveIcon").gameObject.activeSelf); Assert.AreEqual(r.Text("power").gameObject.activeSelf, r.Get<Image>("powerIcon").gameObject.activeSelf);
                    return (r.Text("move").gameObject.activeSelf, r.Text("power").gameObject.activeSelf);
                }
                var vm = Agnes(); r.Hud.Render(vm); Assert.AreEqual((true, true), Shown(), "kişi");
                vm.UnitCard.Power = 0; r.Hud.Render(vm); Assert.AreEqual((true, false), Shown(), "tutsak"); var move = r.Text("move"); Assert.AreEqual(572 - move.GetPreferredValues("4").x, Point(r, move.transform.position).x, .05f, "adım sağa yaslanır");
                vm.UnitCard.Dog = true; vm.UnitCard.Power = 1; r.Hud.Render(vm); Assert.AreEqual((false, false), Shown(), "köpek");

                vm = Agnes(); vm.UnitCard.Person = "Maximilian Weber"; r.Hud.Render(vm); Assert.Less(r.Text("person").fontSize, 31f); PersonCardProbe.AssertFits(r.Card, "uzun ad");
                r.Hud.Render(Agnes()); Assert.AreEqual(31f, r.Text("person").fontSize, 1e-3f);
            });
        }

        /// <summary>Portresi olan kişide resim kutuyu esnemeden doldurur ve harf kapanır; portresizde harf (kişide adının baş harfi) görünür, eski resim kalmaz.</summary>
        [Test]
        public void Portrait_ReplacesTheLetter()
        {
            WithHud(r =>
            {
                var vm = Agnes(); vm.UnitCard.PortraitKey = "Agnes"; r.Hud.Render(vm);
                var face = r.Get<RawImage>("portrait"); Assert.IsTrue(face.gameObject.activeSelf); Assert.IsFalse(r.Text("letter").gameObject.activeSelf); At(r, face, 35, 872, 150, 178);
                Assert.AreSame(r.Get<PortraitLibrary>("portraits").TextureFor(PortraitLibrary.KeyOf("Agnes")), face.texture);
                var uv = face.uvRect; Assert.AreEqual(150f / 178, uv.width * face.texture.width / (uv.height * face.texture.height), 1e-3f, "oran korunur"); Assert.That(uv.xMin >= 0 && uv.yMin >= 0 && uv.xMax <= 1 && uv.yMax <= 1, uv.ToString());

                vm = Agnes(); vm.UnitCard.Initial = "A"; r.Hud.Render(vm); Assert.IsFalse(face.gameObject.activeSelf, "portresiz"); Assert.IsTrue(r.Text("letter").gameObject.activeSelf); Assert.AreEqual("A", r.Text("letter").text);
                vm.UnitCard.PortraitKey = "Kimse"; r.Hud.Render(vm); Assert.AreNotEqual(face.gameObject.activeSelf, r.Text("letter").gameObject.activeSelf, "resim ya da harf: ikisi birden değil");
            });
        }

        /// <summary>Kutunun simgesi hamlenin adıyla bulunur (<see cref="RaidCardRow.Move"/>): kodun yazdığı her hamlenin resmi var, eksik olan sessizce güç
        /// simgesine düşerdi.</summary>
        [Test]
        public void EveryMove_HasAnIcon()
        {
            var icons = AssetDatabase.LoadAssetAtPath<RaidThumbLibrary>(Icons); Assert.IsNotNull(icons, Icons);
            WithHud(r => Assert.AreSame(icons, r.Get<RaidThumbLibrary>("icons"), "kart bu kütüphaneden okur"));
            var moves = new[] { "sabotaj", "emp", "kanca", "dinamit", "duman", Baskin.CrateAbility, RaidMoveInfoText.Exit, RaidMoveInfoText.TagDetach(new RaidCardRow()).Move }
                .Concat(Baskin.UnitTypes.Values.Where(t => t.Side == 'p' && !string.IsNullOrEmpty(t.Ability)).Select(t => t.Ability)).Concat(Baskin.AllActionKinds).Distinct().ToList();
            Assert.Greater(moves.Count, 20);
            CollectionAssert.IsEmpty(moves.Where(m => icons.Find(m) == null), "simgesiz hamle");
            CollectionAssert.AllItemsAreUnique(moves.Select(m => icons.Find(m)), "her hamlenin kendi resmi");
            foreach (var stat in new[] { "adim", "guc" }) Assert.IsNotNull(icons.Find(stat), stat);
        }

        sealed class Commands : IRaidCommands
        {
            public readonly List<string> Calls = new List<string>();
            public void SelectUnit(char letter) { }
            public void ClearSelection() { }
            public void HoverTile(Vector2Int tile) { }
            public void ClearHover() { }
            public void MoveSelectedTo(Vector2Int tile) { }
            public void ArmAbility() => Calls.Add("ability");
            public void UseAbilityOn(Vector2Int tile) { }
            public void Undo() { }
            public void EndTurn() { }
            public void CancelPending() { }
            public void SpeedUpMachines(bool on) { }
            public void RequestRetreat() { }
            public void ToggleLog() { }
            public void ToggleRules() { }
            public void ContinueToReport() { }
            public void ArmAction() { }
            public void ChooseAction(int index) => Calls.Add("action " + index);
            public void ChooseGear(int index) => Calls.Add("gear " + index);
            public void ChooseAbility(int index) => Calls.Add("ability " + index);
            public void EnterGate() => Calls.Add("exit");
        }

        /// <summary>22 Aralık 2026: kapıda duran kişinin Çık'ı (<see cref="RaidViewModel.ExitRow"/>) kartın ilk kutusudur; tık kapıdan çıkıştır
        /// (<see cref="IRaidCommands.EnterGate"/>), öbür kutuların dizini kaymaz.</summary>
        [Test]
        public void ExitRow_FirstBox_ClickLeaves()
        {
            WithHud(r =>
            {
                var commands = new Commands(); r.Card.Bind(commands);
                var vm = Agnes(); vm.UnitRows = vm.UnitRows.Take(1).ToArray();
                vm.ExitRow = RaidMoveInfoText.TagExit(new RaidCardRow { Text = "Çık", Good = true });
                r.Hud.Render(vm);
                var rows = r.Rows;
                Assert.AreEqual("Çık", rows[0].Name, "ilk kutu Çık"); Assert.AreEqual("cik", rows[0].Icon.sprite.name);
                Assert.IsNull(rows[0].Value, "sayısı yok");
                Assert.AreEqual("Sabotaj", rows[1].Name);
                Assert.IsTrue(rows.All(x => x.Clickable));
                foreach (var row in rows) row.Click();
                CollectionAssert.AreEqual(new[] { "exit", "ability 0", "gear 0", "action 0" }, commands.Calls);
                vm.ExitRow.Used = true; r.Hud.Render(vm); Assert.IsFalse(r.Rows[0].Clickable, "kullanılamayan Çık");
                vm.ExitRow = null; r.Hud.Render(vm);
                Assert.AreEqual("Sabotaj", r.Rows[0].Name, "kapıda değilken Çık yok");
                commands.Calls.Clear(); r.Rows[0].Click();
                CollectionAssert.AreEqual(new[] { "ability 0" }, commands.Calls);
            });
        }

        /// <summary>Tıklanan kutular: yetenek, ekipman ve hamle kendi dizinini kurar. Yeteneğini kullananın yalnız yetenekleri kapanır; kullanılamayan kutu
        /// basılmaz. Kilitliyken hiçbiri basılmaz ama görünüş değişmez.</summary>
        [Test]
        public void Clicks_ArmTheAbilityTheGearAndTheMoves()
        {
            WithHud(r =>
            {
                var commands = new Commands(); r.Card.Bind(commands);
                var vm = Agnes(); vm.GearRows = vm.GearRows.Append(new RaidCardRow { Text = "Lokum", Move = "lokum" }).ToArray(); vm.ActionRows = vm.ActionRows.Append(new RaidCardRow { Text = "Koşu darbesi", Move = "kosu" }).ToArray(); r.Hud.Render(vm);
                CollectionAssert.AreEqual(Enumerable.Repeat(true, 6), r.Rows.Select(x => x.Clickable));
                foreach (var row in r.Rows) row.Click();
                CollectionAssert.AreEqual(new[] { "ability 0", "ability 1", "gear 0", "gear 1", "action 0", "action 1" }, commands.Calls);
                var looks = r.Rows.Select(Look).ToArray();
                vm.Locked = true; r.Hud.Render(vm);
                Assert.IsTrue(r.Rows.All(x => !x.Clickable), "kilitli"); CollectionAssert.AreEqual(looks, r.Rows.Select(Look));
                vm.Locked = false; vm.UnitCard.Ability = false; r.Hud.Render(vm); CollectionAssert.AreEqual(new[] { false, false, true, true, true, true }, r.Rows.Select(x => x.Clickable), "yetenek kullanıldı");
                vm.UnitCard.Ability = true; vm.UnitRows[1].Used = vm.GearRows[0].Used = vm.ActionRows[1].Used = true; r.Hud.Render(vm); CollectionAssert.AreEqual(new[] { true, false, false, true, true, false }, r.Rows.Select(x => x.Clickable), "kullanılamayan kutular");
                r.Card.Unbind(); commands.Calls.Clear(); foreach (var row in r.Rows) row.Click(); CollectionAssert.IsEmpty(commands.Calls);
            });
        }

        /// <summary>Kart gerçek bir baskının verisiyle (makinesiz, düz zemin; tohum 79): ışınlama ve durumlar test kurulumudur, komutlar gerçek yoldan.
        /// <paramref name="region"/> null ise harekâtın ilk bölgesi.</summary>
        static void WithRaid(string region, Action<Rig, LiveRaidDataSource, Simulation> body) => WithHud(r =>
        {
            var go = new GameObject("Baskın verisi"); go.SetActive(false);
            try
            {
                var source = go.AddComponent<LiveRaidDataSource>(); var commands = go.AddComponent<RaidCommands>();
                var so = new SerializedObject(commands); so.FindProperty("source").objectReferenceValue = source; so.ApplyModifiedPropertiesWithoutUndo();
                var sim = region == null ? FacilityDeskKit.New() : FacilityDeskKit.Reach(79, region); FacilityDeskKit.StartFirst(sim); source.OpenFacilityForValidation(sim);
                FacilityDeskKit.Calm(source.State); Kit.Floor(source.State); Kit.Plain(source.State); Kit.Park(source.State);
                r.Card.Bind(commands); body(r, source, sim);
            }
            finally { Object.DestroyImmediate(go); }
        });

        /// <summary>
        /// Damga: kutuların alanının ortasında, 5° eğik, en üstte; yazısı Plex 700 34 px #FF5C4A. Yalnız kilitli kişide KİLİTLİ; serbest, donmuş ve kaçışta
        /// kapıdan uzak kişi damgasız (tur sınırı kalktığından YETİŞEMEZ yok). Kutular kendi hâlinde kalır (ilki kitin yeteneği); suda kilitli kişinin bütün kutuları kapalı.
        /// </summary>
        [Test]
        public void PersonCard_Stamp_OnlyForTheLocked_TrEn()
        {
            // Su basmış bölme: havuz karesinde eylem yok
            WithRaid("eeu", (r, source, sim) =>
            {
                var B = source.State; var who = Kit.Team(B, "emp"); Assert.AreEqual("bolme", B.Ev?.Id); source.Select(Kit.Letter(who)); // kayıt 28: seçim anahtarı cep sırası
                var stamp = r.Get<SteelPartGraphic>("stamp"); var text = r.Text("stampText");
                Baskin.Pt Cell(Func<int, int, bool> ok) { for (int x = Baskin.N - 1; x >= 0; x--) for (int y = 1; y < Baskin.N; y++) { var c = Baskin.CellAt(B, x, y); if (c.T == "floor" && c.O == null && Baskin.UnitAt(B, x, y) == null && ok(x, y)) return new Baskin.Pt(x, y); } Assert.Fail("kare yok"); return default; }
                void Expect(string what, string why)
                {
                    Kit.Republish(source); r.Hud.Render(source.Current);
                    Assert.AreEqual(what, source.Current.UnitCard.Stamp, why); Assert.AreEqual(what != null, stamp.gameObject.activeSelf, why); if (what != null) Assert.AreEqual(what, text.text, why);
                }
                void First(string why) => Assert.AreEqual(Open, Look(r.Rows[0]), why);
                var dry = Cell((x, y) => !Baskin.CellAt(B, x, y).Flood); var wet = Cell((x, y) => Baskin.CellAt(B, x, y).Flood);
                foreach (var (lang, locked) in new[] { (DeskLang.Tr, "KİLİTLİ"), (DeskLang.En, "LOCKED") })
                {
                    DeskLoc.Instance.SetLanguage(lang); B.Escape = false; B.Turn = 2; who.Locked = who.Moved = false; who.Armor = 1; Kit.Put(who, dry.X, dry.Y);
                    Expect(null, "serbest"); First("serbest");
                    // Makinenin kilidi: yeni turda yürüyemez, kuru karede yeteneği serbest
                    who.Locked = who.Moved = true; Expect(locked, "kilitli"); First("kuru karede kilitli"); Assert.IsTrue(r.Rows[0].Clickable, "yetenek serbest");
                    Kit.Put(who, wet.X, wet.Y); Expect(locked, "suda kilitli (A7)"); Assert.IsTrue(r.Rows.All(x => Look(x) == Blocked && !x.Clickable), "bütün kutular kapalı"); Assert.GreaterOrEqual(r.Rows.Count, 1);
                    Kit.Put(who, dry.X, dry.Y);
                    // Kaçış: kapıdan uzak ve yürümüş kişi kaçıncı tur olursa olsun damgasız
                    FacilityDeskKit.StartEscape(B); Expect(locked, "kaçışta kilitli"); who.Locked = false; Expect(null, "yürüdü");
                    B.Turn = 30; Assert.AreEqual(Baskin.DoorReachState.Cannot, Baskin.DoorReach(B).Single(d => d.Unit == who.Id).State);
                    Expect(null, "kapıya bu tur varamaz, sonra varır"); First("yeteneği açık");
                    who.Frozen = true; B.Turn = 2; Expect(null, "donmuş"); who.Frozen = false;

                    // Yeri ve yazısı
                    who.Locked = true; Expect(locked, "kilitli");
                    var top = new Vector3[4]; ((RectTransform)r.Card.transform).GetWorldCorners(top); var at = Point(r, stamp.transform.position) - Point(r, top[1]);
                    float room = ((RectTransform)r.Card.transform).rect.width - BoxX - 18, wide = text.GetPreferredValues(locked).x;
                    Assert.AreEqual(BoxX + room / 2, at.x, .05f, "kutuların ortasında"); Assert.AreEqual(152f, at.y, .01f); Assert.AreEqual(5f, stamp.transform.localEulerAngles.z, 1e-2f, "sağı yukarıda");
                    Assert.AreEqual(wide + 28, stamp.rectTransform.sizeDelta.x, .05f); Assert.AreEqual(50f, stamp.rectTransform.sizeDelta.y, 1e-3f); Assert.LessOrEqual(stamp.rectTransform.sizeDelta.x, room + .05f, locked + " kutuların alanından taşmaz");
                    Assert.AreSame(r.Card.transform, stamp.transform.parent, "zemini çelik panelden"); Assert.AreEqual(r.Card.transform.childCount - 1, stamp.transform.GetSiblingIndex(), "en üstte"); Assert.IsFalse(stamp.raycastTarget || text.raycastTarget); Assert.AreEqual(Part.Stamp, stamp.Kind);
                    Assert.AreSame(DeskTheme.Active.Font(DeskFont.PlexMonoBold), text.font); Assert.AreEqual(34f, text.fontSize, 1e-3f); Assert.AreEqual(2f, text.characterSpacing * .34f, 1e-3f); Assert.AreEqual("FF5C4A", Hex(text.color)); Assert.AreSame(RaidTheme.Active.steelText.For(text.font, text.color), text.fontSharedMaterial);
                    Assert.AreEqual(new Vector2(1, -12), text.rectTransform.anchoredPosition, "taban ortanın 12 px altında");
                }
                // Seçim değişince damga gider
                source.Select(Kit.Letter(Kit.Team(B, "tek"))); Expect(null, "1. cep (Levye) serbest");
            });
        }

        /// <summary>
        /// AYIR (Ek5-S5): Katar'da yalnız Levye taşıyanın (kayıt 28: 1. cep, eski Teknisyen; seçim anahtarı '1') kartında, en sonda, kullanılamaz hâlde
        /// (kesik çerçeve, sayısız). Tık ve Q onu açmaz, hedef çıkmaz, kayda komut yazılmaz. Öbür kişilerde ve başka bölgede kutusu yok.
        /// </summary>
        [Test]
        public void PersonCard_DetachRow_OnlyTheCrowbarInKatar_TrEn()
        {
            WithRaid("na", (r, source, sim) =>
            {
                Assert.AreEqual("katar", source.State.Ev?.Id); int commands = sim.Record.commands.Count;
                foreach (var (lang, name) in new[] { (DeskLang.Tr, "AYIR"), (DeskLang.En, "DETACH") })
                {
                    DeskLoc.Instance.SetLanguage(lang); source.Select('1'); r.Hud.Render(source.Current);
                    var rows = r.Rows; var row = rows.Last(); Assert.AreEqual(1, rows.Count(x => x.Name == name), name); Assert.AreEqual(name, row.Name, "en sonda");
                    Assert.AreEqual((Blocked, false, (string)null, false, "ayir"), (Look(row), row.Struck, row.Value, row.Clickable, row.Icon.sprite.name)); Same(Ink, .55f, row.Label.color, name); PersonCardProbe.AssertFits(r.Card, name);
                    string state = Baskin.Signature(source.State); row.Click();
                    Assert.IsFalse(source.ActionArmed || source.Armed || source.GearArmed, "tık"); Assert.AreEqual(0, source.Current.AbilityTargets.Length, "hedef yok");
                    source.Arm(); Assert.IsTrue(source.Armed, "Q Levye'nin kendi yeteneği (sabotaj)"); r.Hud.Render(source.Current); Assert.AreEqual(Blocked, Look(r.Rows.Last())); Assert.AreEqual(Armed, Look(r.Rows[0])); source.Arm();
                    Assert.AreEqual(state, Baskin.Signature(source.State)); Assert.AreEqual(commands, sim.Record.commands.Count, "komut yok");
                    foreach (char other in "23") { source.Select(other); r.Hud.Render(source.Current); Assert.IsFalse(r.Rows.Any(x => x.Name == name), other + ": kutu yok"); }
                }
            });
            WithRaid(null, (r, source, sim) => { source.Select('1'); r.Hud.Render(source.Current); Assert.AreNotEqual("katar", source.State.Ev?.Id); Assert.IsFalse(r.Rows.Any(x => x.Name == "AYIR"), "Katar dışında yok"); });
        }
    }
}
