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
    /// Ek5-E6a · üstüne gelinen karenin kartı (<see cref="RaidInspectCardView"/>, RaidHud.prefab › Inspect card; PROMPT_rev6_ek5.md §3.7 "Sağ alt ·
    /// inceleme"). Beklenen yerler ve renkler tasarımın çiziminden (<c>kaynak/three/b7/ui7.js</c>, <c>states7.js</c>) elle yazılıdır. Parçaların çizimi
    /// <see cref="SteelPanelGraphicTests"/>'te, satırların verisi <see cref="SadeRaidHudTests"/> ve tesis testlerinde. Sahnesiz.
    /// </summary>
    public sealed class RaidInspectCardTests
    {
        const string Prefab = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab";
        const string Ink = "E9EDEB", Second = "AEB8BC", Mute = "8A959A", Red = "EF4B3C", Green = "3DD68C";

        sealed class Rig
        {
            public RaidHudView Hud; public RaidInspectCardView Card;
            public T Get<T>(string field) where T : Object => PersonCardProbe.Get<T>(Card, field);
            public TMP_Text Text(string field) => Get<TMP_Text>(field);
            public SteelPartGraphic[] Squares(string field) => PersonCardProbe.All<SteelPartGraphic>(Card, field).Where(p => p.gameObject.activeSelf).ToArray();
            public Part[] Pips(string field = "pips") => Squares(field).Select(p => p.Kind).ToArray();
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

        /// <summary>Tasarımın R01'i: bakım robotu, 2 can, tek satır.</summary>
        static RaidInspectorModel Robot(params string[] rows) => new RaidInspectorModel { Title = "Bakım robotu", Tone = RaidInspectTone.Ai, Wrench = true, Hp = 2, Max = 2, Rows = Lines(rows) };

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

        /// <summary>Etiketsiz yazı; satır okunun boşluğu "→" sayılır (ok ayrı dokudur, Ek5-E6b).</summary>
        static string Plain(string s) => Regex.Replace(s.Replace("<space=1em>", "→"), "<[^>]+>", "");

        static void Written(Rig r, TMP_Text text, string s, float x, float baseline, DeskFont font, float px, string hex)
        {
            var at = Point(r, text.transform.position);
            Assert.AreEqual(s, Plain(text.text)); Assert.AreEqual(x, at.x, .05f, s + " x"); Assert.AreEqual(baseline, at.y, .001f, s + " tabanı");
            Assert.AreSame(DeskTheme.Active.Font(font), text.font, s); Assert.AreEqual(px, text.fontSize, 1e-3f, s); Assert.AreEqual(hex, Hex(text.color), s);
            Assert.AreEqual(VerticalAlignmentOptions.Baseline, text.verticalAlignment, s); Assert.AreEqual(HorizontalAlignmentOptions.Left, text.horizontalAlignment, s); Assert.IsFalse(text.enableAutoSizing, s);
        }

        /// <summary>R01'in kartı (1504; 842), 400 × 118: anahtar, kırmızı başlık, CAN ve iki dolu kare, tek satır; vidalı, seçili değil, şeritsiz.</summary>
        [Test]
        public void Card_SitsWhereTheDesignDrawsIt()
        {
            WithHud(r =>
            {
                r.Show(Robot("E4’e vurur · sıra 1"));
                At(r, r.Card, 1504, 842, 400, 118);
                var panel = r.Card.GetComponent<SteelPanelGraphic>(); Assert.IsFalse(panel.Selected); Assert.IsTrue(panel.Screws); Assert.AreEqual(SteelPanelGraphic.StripKind.None, panel.Strip); Assert.IsTrue(panel.raycastTarget, "tahtaya geçirmez");
                // 26 × 26 doku, ortası tasarımın çizdiği noktada: (1530; 869)
                At(r, r.Get<Image>("wrench"), 1517, 856, 26, 26); Assert.AreEqual(Red, Hex(r.Get<Image>("wrench").color)); Assert.IsFalse(r.Get<Image>("station").gameObject.activeSelf);
                Written(r, r.Text("title"), "BAKIM ROBOTU", 1548, 875, DeskFont.PlexMonoSemiBold, 17, Red); Assert.AreEqual(1.5f, r.Text("title").characterSpacing * .17f, 1e-3f, "harf aralığı");
                Written(r, r.Text("healthLabel"), "CAN", 1522, 912, DeskFont.PlexMonoSemiBold, 14, Mute); Assert.AreEqual(1, r.Text("healthLabel").characterSpacing * .14f, 1e-3f);
                var pips = r.Squares("pips"); CollectionAssert.AreEqual(new[] { Part.PipAi, Part.PipAi }, r.Pips()); At(r, pips[0], 1564, 899, 14, 14); At(r, pips[1], 1582, 899, 14, 14);
                CollectionAssert.IsEmpty(r.Pips("pipsAfter")); Assert.IsFalse(r.Get<Image>("arrow").gameObject.activeSelf || r.Get<Image>("shield").gameObject.activeSelf);
                Written(r, r.Rows.Single(), "E4’e vurur · sıra 1", 1522, 942, DeskFont.LfRegular, 18, Ink);

                r.Hud.Render(new RaidViewModel { Turn = 1, Phase = "player" }); Assert.IsFalse(r.Card.gameObject.activeSelf, "üstüne gelinmemişken kapalı");
            });
        }

        /// <summary>Canı ve simgesi olmayan kart (R02): 88 px, başlık soldan ve açık renkte; telsiz istasyonu (R05'in sivil sunucusunun yerinde): yeşil simge,
        /// başlık ve can kareleri; vuruş önizlemesi (R03): iki dolu kare, ok, bir dolu bir boş kare.</summary>
        [Test]
        public void TileStationAndStrike_FollowTheDesignsCards()
        {
            WithHud(r =>
            {
                r.Show(new RaidInspectorModel { Title = "F5", Rows = Lines("3 kare · güvenli") });
                At(r, r.Card, 1504, 872, 400, 88); Written(r, r.Text("title"), "F5", 1522, 905, DeskFont.PlexMonoSemiBold, 17, Ink); Written(r, r.Rows.Single(), "3 kare · güvenli", 1522, 942, DeskFont.LfRegular, 18, Ink);
                Assert.IsFalse(r.Get<Image>("wrench").gameObject.activeSelf || r.Get<Image>("station").gameObject.activeSelf || r.Text("healthLabel").gameObject.activeSelf); CollectionAssert.IsEmpty(r.Pips());

                r.Show(new RaidInspectorModel { Title = "Telsiz istasyonu", Tone = RaidInspectTone.Station, Rows = Lines("yıkılırsa GÜVEN −1") });
                At(r, r.Card, 1504, 872, 400, 88); At(r, r.Get<Image>("station"), 1521, 888, 20, 20);
                Assert.AreEqual("Assets/Corrigible/Desk/Art/Rev6/TelsizIstasyonu/ikon_telsiz.png", UnityEditor.AssetDatabase.GetAssetPath(r.Get<Image>("station").sprite), "etiketteki ve paneldeki simge (SonSalter_TelsizIstasyonu PROMPT §3)"); Assert.AreEqual(Green, Hex(r.Get<Image>("station").color)); Assert.IsFalse(r.Get<Image>("wrench").gameObject.activeSelf);
                Written(r, r.Text("title"), "TELSİZ İSTASYONU", 1548, 905, DeskFont.PlexMonoSemiBold, 17, Green);
                r.Show(new RaidInspectorModel { Title = "Telsiz istasyonu", Tone = RaidInspectTone.Station, Hp = 2, Max = 3, Rows = Lines("yıkılırsa GÜVEN −1", "üçü de yıkılırsa baskın kaybedilir") });
                CollectionAssert.AreEqual(new[] { Part.Pip, Part.Pip, Part.PipLost }, r.Pips(), "ekibin yeşil can kareleri");

                var struck = Robot("niyeti silinir"); struck.HpAfter = 1; r.Show(struck);
                At(r, r.Card, 1504, 842, 400, 118); CollectionAssert.AreEqual(new[] { Part.PipAi, Part.PipAi }, r.Pips()); CollectionAssert.AreEqual(new[] { Part.PipAi, Part.PipLost }, r.Pips("pipsAfter"));
                // Çizgi 1606–1622, uç 1626; y 906. Doku (1604; 901)'den başlar. Yeni kareler 1634'ten
                At(r, r.Get<Image>("arrow"), 1604, 901, 24, 10); Assert.AreEqual(Second, Hex(r.Get<Image>("arrow").color));
                var after = r.Squares("pipsAfter"); At(r, after[0], 1634, 899, 14, 14); At(r, after[1], 1652, 899, 14, 14);

                r.Show(Robot("E4’e vurur · sıra 1")); CollectionAssert.IsEmpty(r.Pips("pipsAfter"), "önizleme bitince ok ve yeni kareler kapanır"); Assert.IsFalse(r.Get<Image>("arrow").gameObject.activeSelf);
            });
        }

        /// <summary>D5 devri: 7 canlı hedef dolapta (zırhlı düğüm) yedi kare ve kalkan kartın içinde; vuruş önizlemesinde yeni yedi kare ve kalkan da.</summary>
        [Test]
        public void SevenHearts_AllShown_InsideTheCard()
        {
            WithHud(r =>
            {
                float Right(Component c) { var w = new Vector3[4]; ((RectTransform)c.transform).GetWorldCorners(w); return Point(r, w[3]).x; }
                var target = new RaidInspectorModel { Title = "Yönetim düğümü", Tone = RaidInspectTone.Ai, Armored = true, Hp = 7, Max = 7, Rows = Lines("Hedef dolabı: kırılınca bütün ekip girişten çıkar") };
                r.Show(target);
                CollectionAssert.AreEqual(Enumerable.Repeat(Part.PipAi, 7), r.Pips()); At(r, r.Squares("pips")[6], 1672, r.Card.transform.position.y * 0 + Point(r, r.Text("healthLabel").transform.position).y - 13, 14, 14);
                var shield = r.Get<Image>("shield"); Assert.IsTrue(shield.gameObject.activeSelf, "EMP'ye zırhı kartta"); Assert.AreEqual(Second, Hex(shield.color)); Assert.Greater(Right(shield), Right(r.Squares("pips")[6])); Assert.LessOrEqual(Right(shield), 1904 - 18);

                target.Hp = 5; r.Show(target); CollectionAssert.AreEqual(Enumerable.Repeat(Part.PipAi, 5).Concat(new[] { Part.PipLost, Part.PipLost }), r.Pips(), "kaybedilen kareler çerçeve");
                target.Hp = 7; target.HpAfter = 6; r.Show(target);
                CollectionAssert.AreEqual(Enumerable.Repeat(Part.PipAi, 6).Append(Part.PipLost), r.Pips("pipsAfter")); Assert.Greater(Right(shield), Right(r.Squares("pipsAfter")[6]), "kalkan yeni karelerin sağında"); Assert.LessOrEqual(Right(shield), 1904 - 14, "kartın içinde");
            });
        }

        /// <summary>İlk satır 18 px açık, sonrakiler 16 px ikinci renkte (tasarımın A kareleri); uzun satır 30 px adımla sarar, kart sardığı kadar uzar
        /// ve alt kenarı yerinde kalır; değer aynı satıra " · " ile eklenir.</summary>
        [Test]
        public void Rows_ColourSizeWrapAndHeight()
        {
            WithHud(r =>
            {
                var card = Robot("Niyet · sıra 1", "Bitişik kareye vurur (2 hasar) ya da hasarlı hedef dolabı onarır.", "Zırh"); card.Rows[0].Detail = "vuruş";
                r.Show(card);
                At(r, r.Card, 1504, 960 - (52 + 5 * 30 + 6), 400, 208);
                var rows = r.Rows; float y = 960 - 208 + 70 + 30;
                Written(r, rows[0], "Niyet · sıra 1 · vuruş", 1522, y, DeskFont.LfRegular, 18, Ink);
                Written(r, rows[1], "Bitişik kareye vurur (2 hasar) ya da hasarlı hedef dolabı onarır.", 1522, y + 30, DeskFont.LfRegular, 16, Second);
                rows[1].ForceMeshUpdate(); var info = rows[1].textInfo; Assert.AreEqual(2, info.lineCount); Assert.AreEqual(30, info.lineInfo[0].baseline - info.lineInfo[1].baseline, .01f, "sarma adımı");
                Written(r, rows[2], "Zırh", 1522, y + 90, DeskFont.LfRegular, 16, Second);
            });
        }

        /// <summary>Satırdaki → tasarımın ince oku: E2'nin kartında "kopya → D7 · tur sonunda" okunun mürekkebi x 1579–1590, y 907–912; ardından gelen yazı da
        /// tasarımdaki yerinde. Yazı tipinde ok aranmaz (yedek yazı tipine düşmez); küçük satırda ok da küçülür; oksuz satırda kapalı.</summary>
        [Test]
        public void RowArrow_IsDrawnWhereTheDesignsArrowIs()
        {
            WithHud(r =>
            {
                Image[] Arrows() => PersonCardProbe.All<Image>(r.Card, "rowArrows");
                r.Show(new RaidInspectorModel { Title = "Çoğaltıcı", Tone = RaidInspectTone.Ai, Rows = Lines("kopya → D7 · tur sonunda", "kilit → G6") });
                At(r, r.Card, 1504, 842, 400, 118); var arrows = Arrows(); Assert.AreEqual(5, arrows.Length); CollectionAssert.AreEqual(new[] { true, true }, r.Rows.Select((x, i) => arrows[i].gameObject.activeInHierarchy));
                At(r, arrows[0], 1578, 905, 14, 8); Assert.AreEqual(Ink, Hex(arrows[0].color)); Assert.AreEqual(Second, Hex(arrows[1].color)); Assert.AreEqual(14 * 16 / 18f, arrows[1].rectTransform.rect.width, .01f);
                var row = r.Rows[0]; row.ForceMeshUpdate(); var info = row.textInfo; CollectionAssert.DoesNotContain(info.characterInfo.Take(info.characterCount).Select(c => c.character), '→');
                var d = info.characterInfo.Take(info.characterCount).First(c => c.character == 'D'); Assert.AreEqual(1599, Point(r, row.transform.TransformPoint(d.bottomLeft)).x, 1.5f, "okun sağındaki yazı (tasarımda 1599)");

                r.Show(Robot("E4’e vurur · sıra 1")); Assert.IsFalse(Arrows().Any(a => a.gameObject.activeInHierarchy), "oksuz satır");
            });
        }

        /// <summary>Kuralın karesi (A kareleri): sol şerit kuralın renginde; rengi veri verir (Ek5-G7: kuralın mark'ı, başlık uiText'i; sa8.js:85),
        /// verilmeyince şerit yok, başlık tonun rengi.</summary>
        [Test]
        public void RuleStrip_OpensOnlyWithARulesColour()
        {
            WithHud(r =>
            {
                var panel = r.Card.GetComponent<SteelPanelGraphic>(); var card = Robot("E4’e vurur · sıra 1"); Assert.IsNull(card.Rule);
                card.Rule = new Color32(0xF2, 0xB3, 0x3D, 255); r.Show(card); Assert.AreEqual(SteelPanelGraphic.StripKind.Rule, panel.Strip); Assert.AreEqual("F2B33D", Hex(panel.StripColor)); At(r, r.Card, 1504, 842, 400, 118);
                Assert.AreEqual(Red, Hex(r.Text("title").color), "başlığın rengi verilmezse tonunki");
                card.RuleTitle = new Color32(0xC9, 0xAA, 0xF2, 255); r.Show(card); Assert.AreEqual("C9AAF2", Hex(r.Text("title").color), "başlık kuralın uiText'i (A şeridi)");
                card.Rule = null; card.RuleTitle = null; r.Show(card); Assert.AreEqual(SteelPanelGraphic.StripKind.None, panel.Strip); Assert.AreEqual(Red, Hex(r.Text("title").color));
            });
        }

        /// <summary>Verinin bütün kartları iki dilde kartın içinde: her birim ve nesne türü, duvar, kanal ve boş kare; başlık küçülmez, yazılar kartın
        /// sağ payını geçmez, kart ekrandan ve üstündeki düğmelerden taşmaz.</summary>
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
                            var title = r.Text("title"); Assert.AreEqual(17, title.fontSize, 1e-3f, at + ": başlık küçülmez");
                            foreach (var text in r.Rows.Append(title))
                            {
                                text.ForceMeshUpdate(); Vector2 max = Point(r, text.transform.TransformPoint(text.textBounds.max)), min = Point(r, text.transform.TransformPoint(text.textBounds.min));
                                Assert.LessOrEqual(max.x, 1904 - 18 + .5f, at + ": " + Plain(text.text)); Assert.GreaterOrEqual(min.x, 1522 - 1, at); Assert.LessOrEqual(min.y, 960 - 6, at + ": alt kenar"); Assert.GreaterOrEqual(text.fontSize, 14f, at);
                            }
                            var h = ((RectTransform)r.Card.transform).rect.height; if (h > longest) { longest = h; highest = at; }
                            Assert.AreEqual(0, (h - 58) % 30, 1e-3f, at + ": boy yalnız satır sayısından");
                            CollectionAssert.AreEqual(card.Rows.Select(x => x.Detail == null ? Plain(x.Text) : Plain(x.Text + " · " + x.Detail)), r.Rows.Select(x => Plain(x.text)), at + ": bütün satırlar kartta");
                        }
                        source.OpenForValidation(b);
                        foreach (var (tile, what) in new[] { (free[0], "duvar"), (free[1], "kanal"), (free[2], "sis"), (free[3], "boş") }) Check(tile, what);
                        foreach (var kind in Baskin.ObjNames.Keys) { Baskin.CellAt(b, free[4].x, free[4].y).O = new Baskin.Obj { K = kind, Hp = 2, Max = 3 }; Check(free[4], "nesne " + kind); }
                        foreach (var kind in Baskin.UnitTypes.Keys) { unit.Type = kind; Check(new Vector2Int(unit.X, unit.Y), "birim " + kind); }
                        unit.Type = type;
                        foreach (var u in b.Units.Where(u => u.Side == 'p')) Check(new Vector2Int(u.X, u.Y), "ekip " + u.Type);
                    }
                    TestContext.WriteLine(seen.Count + " tür, iki dil; en uzun kart " + longest + " px: " + highest);
                    Assert.Greater(seen.Count, 30); Assert.Less(longest, 960 - 122, "sağ üst düğmelere değmez");
                });
            }
            finally { Object.DestroyImmediate(owner); }
        }

        /// <summary>Başlığın rengi türden (PROMPT §3.7): makine, hedef ve kopya dolabı kırmızı; ekip ve telsiz istasyonu yeşil; boş kare, donanım ve
        /// engel açık. Anahtar yalnız bakım robotunda; kalkan zırhlı birimde ve hedef dolapta.</summary>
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
                             ("cool", RaidInspectTone.Plain, false), ("pano", RaidInspectTone.Plain, false), ("tel", RaidInspectTone.Plain, false) })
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
