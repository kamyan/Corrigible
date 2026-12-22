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
    /// Ek5-E5a, E5b · seçili kişi kartı (<see cref="RaidPersonCardView"/>, RaidHud.prefab › Corners › Person card; PROMPT_rev6_ek5.md §3.7 "Sol alt").
    /// Beklenen yerler ve renkler tasarımın çiziminden (<c>kaynak/three/b7/ui7.js</c>) elle yazılıdır. Parçaların çizimi
    /// <see cref="SteelPanelGraphicTests"/>'te, satırların verisi <see cref="SadeRaidHudTests"/> ve <see cref="FacilityGearSceneTests"/>'te. Sahnesiz.
    /// </summary>
    public sealed class RaidPersonCardTests
    {
        const string Prefab = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab";
        const string Ink = "E9EDEB", Second = "AEB8BC", Mute = "8A959A", Off = "5D676C", White = "FFFFFF", Amber = "F0A830", Green = "3DD68C";

        sealed class Rig
        {
            public RaidHudView Hud; public RaidPersonCardView Card;
            public TMP_Text Text(string field) => PersonCardProbe.Get<TMP_Text>(Card, field);
            public T Get<T>(string field) where T : Object => PersonCardProbe.Get<T>(Card, field);
            public List<PersonCardProbe.Row> Rows => PersonCardProbe.Rows(Card);
            public Image Icon(int row) => PersonCardProbe.Get<Image>(Rows[row].View, "icon");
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

        /// <summary>Tasarımın R02'si: Agnes, yürüyüş açık kip, iki yetenek, plaka.</summary>
        static RaidViewModel Agnes() => Vm(new RaidTeamModel { Letter = 'T', Person = "Agnes", Role = "Teknisyen", Hp = 2, Max = 2, Armor = 1, MoveRange = 4, Power = 1, Ability = true, Move = true },
            new RaidCardRow { Text = "Hareket", Value = "4 kare", Armed = true }, new RaidCardRow { Text = "İkmal alma" }, new RaidCardRow { Text = "Zırh plakası" });

        static RaidViewModel Vm(RaidTeamModel person, params RaidCardRow[] rows)
        {
            var team = new[] { 'T', 'E', 'A' }.Select(l => l == person.Letter ? person : new RaidTeamModel { Letter = l, Hp = 3, Max = 3 }).ToArray();
            return new RaidViewModel { Turn = 2, Phase = "player", Team = team, UnitCard = person, UnitRows = rows, ActionRows = new[] { new RaidCardRow { Text = "Pusu" } }, ActionKey = 0 };
        }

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

        static void Written(Rig r, TMP_Text text, string s, float x, float baseline, DeskFont font, float px, string hex)
        {
            var at = Point(r, text.transform.position);
            Assert.AreEqual(s, text.text); Assert.AreEqual(x, at.x, .05f, s + " x"); Assert.AreEqual(baseline, at.y, .001f, s + " tabanı");
            Assert.AreSame(DeskTheme.Active.Font(font), text.font, s); Assert.AreEqual(px, text.fontSize, 1e-3f, s); Assert.AreEqual(hex, Hex(text.color), s);
            Assert.AreEqual(VerticalAlignmentOptions.Baseline, text.verticalAlignment, s); Assert.AreEqual(TextWrappingModes.NoWrap, text.textWrappingMode, s); Assert.IsFalse(text.enableAutoSizing, s);
        }

        /// <summary>R02'nin kartı (16; 736), 380 × 328: disk, ad, rol, sıra tuşu, can, zırh, sayılar, çizgi ve dört satır tasarımın çizdiği yerde.</summary>
        [Test]
        public void Card_SitsWhereTheDesignDrawsIt()
        {
            WithHud(r =>
            {
                r.Hud.Render(Agnes());
                DeskFont bold = DeskFont.LfBold, mono = DeskFont.PlexMonoSemiBold;
                At(r, r.Card, 16, 736, 380, 328);
                var panel = r.Card.GetComponent<SteelPanelGraphic>(); Assert.IsTrue(panel.Selected, "sarı çerçeve"); Assert.IsTrue(panel.Screws); Assert.IsTrue(panel.raycastTarget, "tahtaya geçirmez");
                At(r, r.Text("letter").transform.parent, 33, 755, 46, 46); Written(r, r.Text("letter"), "T", 56, 788, bold, 26.45f, White);
                Written(r, r.Text("person"), "Agnes", 92, 776, bold, 24, Ink); Written(r, r.Text("role"), "Teknisyen", 92, 801, DeskFont.LfRegular, 16, Second);
                At(r, r.Get<SteelPartGraphic>("orderKey"), 356, 752, 24, 24); Written(r, r.Text("orderText"), "1", 368, 769, mono, 14, Mute);
                Written(r, r.Text("healthLabel"), "CAN", 36, 834, mono, 14, Mute); Assert.AreEqual(1, r.Text("healthLabel").characterSpacing * .14f, 1e-3f, "harf aralığı");
                var pips = PersonCardProbe.All<SteelPartGraphic>(r.Card, "pips"); At(r, pips[0], 76, 821, 14, 14); At(r, pips[1], 94, 821, 14, 14); CollectionAssert.AreEqual(new[] { Part.Pip, Part.Pip }, r.Pips);
                // Dokunun çizimi (2; 2)'den başlar: kalkan (116; 820)'de
                At(r, r.Get<Image>("shield"), 114, 818, 18, 20); Assert.AreEqual(Second, Hex(r.Get<Image>("shield").color));
                Written(r, r.Text("move"), "HAR 4", 232, 834, mono, 15, Second); Written(r, r.Text("power"), "GÜÇ 1", 312, 834, mono, 15, Second);
                At(r, r.Get<SteelPartGraphic>("rule"), 33.5f, 849.5f, 345, 1);
                Assert.IsFalse(r.Get<Image>("loadIcon").gameObject.activeSelf || r.Text("loadLabel").gameObject.activeSelf, "yük yok");
                var rows = r.Rows; Assert.AreEqual(4, rows.Count);
                for (int i = 0; i < 4; i++)
                {
                    float y = 860 + 50 * i; At(r, rows[i].View, 30, y, 352, 44); At(r, r.Icon(i), 40, y + 15, 20, 20);
                    Written(r, rows[i].Label, new[] { "Hareket", "İkmal alma", "Zırh plakası", "Pusu" }[i], 68, y + 29, i == 0 ? bold : DeskFont.LfSemiBold, 19, Ink);
                }
                Written(r, rows[0].ValueText, "4 kare", 370, 888, mono, 15, Second); Assert.AreEqual(HorizontalAlignmentOptions.Right, rows[0].ValueText.horizontalAlignment);
                At(r, rows[1].Cap, 68 + rows[1].Label.GetPreferredValues("İkmal alma").x + 10, 920, 24, 24);
            });
        }

        /// <summary>
        /// Satırın hâlleri (R02, R03): açık kip yeşil çerçevede, ad 700, simge yeşil; kullanılabilir; kullanılmış gri, üstü çizili, değersiz, tuşu durur;
        /// kullanılamıyor gri, kesik çerçevede, çizgisiz, değeri soluk. Şimşek her hâlde kendi renginde. Ekipman kuruluyken eyleminin adını yazar.
        /// </summary>
        [Test]
        public void Rows_HaveTheDesignsStates()
        {
            WithHud(r =>
            {
                var vm = Agnes();
                // Kayıt 28: Hareket ve plaka satırı kalktı; kişi satırlarının hepsi yetenek (şimşek simgesi)
                vm.UnitRows[0] = new RaidCardRow { Text = "Sabotaj", Value = "bitişik kare", Used = true, Spent = true };
                vm.UnitRows[1] = new RaidCardRow { Text = "EMP atışı", Value = "menzil 2–5", Armed = true };
                vm.ActionRows = new[] { new RaidCardRow { Text = "Koşu darbesi", Value = "3 kare", Used = true }, new RaidCardRow { Text = "Örme seti", Label = "Kalas kur", Value = "×2" } };
                r.Hud.Render(vm);
                var rows = r.Rows; var glyph = new SerializedObject(rows[0].View).FindProperty("glyphs");
                CollectionAssert.AreEqual(new[] { Part.Row, Part.RowOn, Part.Row, Part.RowOff, Part.Row }, rows.Select(x => x.Face));
                CollectionAssert.AreEqual(new[] { true, false, false, false, false }, rows.Select(x => x.Struck), "yalnız kullanılmışın üstü çizili");
                CollectionAssert.AreEqual(new[] { null, "menzil 2–5", null, "3 kare", "×2" }, rows.Select(x => x.Value));
                CollectionAssert.AreEqual(new[] { Off, Ink, Ink, Off, Ink }, rows.Select(x => Hex(x.Label.color)), "adlar");
                CollectionAssert.AreEqual(new[] { White, White, White, White, White }, rows.Select((_, i) => Hex(r.Icon(i).color)), "simgeler: şimşek her hâlde kendi renginde");
                CollectionAssert.AreEqual(new[] { "ek5_kart_simsek", "ek5_kart_simsek", "ek5_kart_simsek", "ek5_kart_simsek", "ek5_kart_simsek" }, rows.Select((_, i) => r.Icon(i).sprite.name)); Assert.AreEqual(3, glyph.arraySize);
                Assert.AreEqual(Second, Hex(rows[1].ValueText.color)); Assert.AreEqual(Off, Hex(rows[3].ValueText.color)); Assert.AreEqual("Kalas kur", rows[4].Name);
                CollectionAssert.AreEqual(new[] { false, true, false, true, false }, rows.Select(x => ReferenceEquals(x.Label.font, DeskTheme.Active.Font(DeskFont.LfBold)) || x.Face == Part.RowOff), "yalnız açık kipin adı 700");
                // Beş satırlı kart 50 px yukarıda başlar
                At(r, rows[0].Line, 66, 833, rows[0].Label.GetPreferredValues("Sabotaj").x + 4, 1.8f);
                // Kayıt 28: açık kipteki ilk satır da yetenek; şimşek yeşile dönmez (yürüyüşün yeşil simgesi kalktı)
                r.Hud.Render(Agnes()); Assert.AreEqual(White, Hex(r.Icon(0).color)); Assert.IsFalse(r.Rows[0].Struck);
            });
        }

        /// <summary>Kartın boyu satır sayısıyla büyür, alt kenarı yerinde kalır: h = 124 + 50 × satır + 4 (R01'in kartı yok: kimse seçili değil).</summary>
        [Test]
        public void Height_FollowsTheRows_ClosedWithoutSelection()
        {
            WithHud(r =>
            {
                for (int n = 1; n <= 10; n++)
                {
                    var vm = Agnes(); vm.ActionRows = Enumerable.Range(0, Mathf.Max(0, n - 3)).Select(i => new RaidCardRow { Text = "Pusu" }).ToArray(); if (n < 3) vm.UnitRows = vm.UnitRows.Take(n).ToArray();
                    r.Hud.Render(vm); Assert.AreEqual(n, r.Rows.Count); float h = 128 + 50 * n; At(r, r.Card, 16, 1064 - h, 380, h);
                }
                var none = Agnes(); none.UnitCard = null; r.Hud.Render(none);
                Assert.IsFalse(r.Card.gameObject.activeSelf, "kimse seçili değilken kart yok");
                var logged = Agnes(); logged.FieldLog = new RaidFieldLogModel { Record = true, Lines = new[] { new RaidFieldLogLine { Text = "satır" } } }; r.Hud.Render(logged);
                Assert.IsFalse(r.Card.gameObject.activeSelf, "aynı köşede saha günlüğü açıkken kart yok (Ek5-V215)");
                r.Hud.Render(Agnes()); Assert.IsTrue(r.Card.gameObject.activeSelf); At(r, r.Card, 16, 736, 380, 328);
            });
        }

        /// <summary>Yük taşıyan kişi (R06): sandık ve YÜK rolün önünde, rol sağa kayar; İngilizcede yazı uzun, rol değmez.</summary>
        [Test]
        public void Load_PushesTheRole()
        {
            WithHud(r =>
            {
                var vm = Agnes(); vm.UnitCard.Carrying = true; r.Hud.Render(vm);
                At(r, r.Get<Image>("loadIcon"), 90, 784, 20, 20); Assert.AreEqual(Amber, Hex(r.Get<Image>("loadIcon").color));
                Written(r, r.Text("loadLabel"), "YÜK", 113, 801, DeskFont.PlexMonoSemiBold, 14, Amber);
                Written(r, r.Text("role"), "Teknisyen", 154, 801, DeskFont.LfRegular, 16, Second);
                DeskLoc.Instance.SetLanguage(DeskLang.En); r.Hud.Render(vm);
                var load = r.Text("loadLabel"); Assert.AreEqual("CARGO", load.text);
                Assert.AreEqual(Point(r, load.transform.position).x + load.GetPreferredValues("CARGO").x + 14, Point(r, r.Text("role").transform.position).x, .05f, "rol YÜK'ün 14 px sağında");
            });
        }

        /// <summary>Can kareleri: dolular yeşil, ilk kayıp dolgulu, ötekiler boş çerçeve (tahtadaki etiketin kuralı); zırh son karenin sağında, yoksa kalkan yok.</summary>
        [Test]
        public void Pips_ShowTheLoss_ShieldFollows()
        {
            WithHud(r =>
            {
                var vm = Agnes(); vm.UnitCard.Max = 4; vm.UnitCard.Hp = 1; r.Hud.Render(vm);
                CollectionAssert.AreEqual(new[] { Part.Pip, Part.PipWound, Part.PipLost, Part.PipLost }, r.Pips); At(r, r.Get<Image>("shield"), 150, 818, 18, 20);
                vm.UnitCard.Armor = 0; vm.UnitCard.Hp = 4; r.Hud.Render(vm);
                Assert.IsTrue(r.Pips.All(p => p == Part.Pip)); Assert.IsFalse(r.Get<Image>("shield").gameObject.activeSelf);
                // Baskına giren en yüksek can yuvalara sığar
                Assert.GreaterOrEqual(PersonCardProbe.All<SteelPartGraphic>(r.Card, "pips").Length, Baskin.UnitTypes.Values.Max(t => t.Hp) + 1);
            });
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
            public void ChooseAbility(int index) => Calls.Add("ability " + index);
            public void EnterGate() => Calls.Add("exit");
        }

        /// <summary>22 Aralık 2026: kapıda duran kişinin Çık satırı (<see cref="RaidViewModel.ExitRow"/>) kartın ilk satırıdır; tık kapıdan çıkıştır
        /// (<see cref="IRaidCommands.EnterGate"/>), öbür satırların dizini kaymaz. Rehberin raid.ability çapası ilk satırda: çıkış adımında Çık'ı gösterir.</summary>
        [Test]
        public void ExitRow_FirstRow_ClickLeaves()
        {
            WithHud(r =>
            {
                var commands = new Commands(); r.Card.Bind(commands);
                var vm = Agnes(); vm.UnitRows = new[] { new RaidCardRow { Text = "Sabotaj", Value = "bitişik kare" } };
                vm.ExitRow = new RaidCardRow { Text = "Çık", Value = "yükle", Good = true };
                r.Hud.Render(vm);
                var rows = r.Rows;
                Assert.AreEqual("Çık", rows[0].Name, "ilk satır Çık");
                Assert.AreEqual("yükle", rows[0].Value);
                Assert.AreEqual("Sabotaj", rows[1].Name);
                Assert.IsTrue(rows.All(x => x.Clickable));
                foreach (var row in rows) row.Click();
                CollectionAssert.AreEqual(new[] { "exit", "ability 0", "action 0" }, commands.Calls);
                vm.ExitRow = null; r.Hud.Render(vm);
                Assert.AreEqual("Sabotaj", r.Rows[0].Name, "kapıda değilken Çık yok");
                commands.Calls.Clear(); r.Rows[0].Click();
                CollectionAssert.AreEqual(new[] { "ability 0" }, commands.Calls);
            });
        }

        /// <summary>Tıklanan satırlar: her yetenek satırı (kullanılabiliyorsa; kayıt 28: Hareket ve plaka satırı yok, kişi satırları kitlerin yetenekleri ve
        /// İkmal alma) kendi dizinini kurar, hamle satırı hamlesini. Kilitliyken hiçbiri, ama görünüş değişmez.</summary>
        [Test]
        public void Clicks_ArmTheAbilityAndTheMoves()
        {
            WithHud(r =>
            {
                var commands = new Commands(); r.Card.Bind(commands);
                var vm = Agnes(); vm.UnitRows = new[] { new RaidCardRow { Text = "Sabotaj", Value = "bitişik kare" }, new RaidCardRow { Text = "İkmal alma", Value = "bitişik kare" } }; r.Hud.Render(vm);
                CollectionAssert.AreEqual(new[] { true, true, true }, r.Rows.Select(x => x.Clickable));
                foreach (var row in r.Rows) row.Click();
                CollectionAssert.AreEqual(new[] { "ability 0", "ability 1", "action 0" }, commands.Calls);
                var faces = r.Rows.Select(x => x.Face).ToArray();
                vm.Locked = true; r.Hud.Render(vm);
                Assert.IsTrue(r.Rows.All(x => !x.Clickable), "kilitli"); CollectionAssert.AreEqual(faces, r.Rows.Select(x => x.Face));
                vm.Locked = false; vm.UnitCard.Ability = false; r.Hud.Render(vm); Assert.IsFalse(r.Rows[1].Clickable, "yetenek kullanıldı");
                r.Card.Unbind(); commands.Calls.Clear(); r.Rows[1].Click(); CollectionAssert.IsEmpty(commands.Calls);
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
        /// Damga (A7): ortası (266; Y + 46), 150 × 36, −0,07 rad, en üstte; yazısı Plex 600 17 px #EF4B3C. Yalnız kilitli kişide KİLİTLİ; serbest, donmuş ve kaçışta
        /// kapıdan uzak kişi damgasız (tur sınırı kalktığından YETİŞEMEZ yok). Satırlar kendi hâlinde kalır (kayıt 28: Hareket ve plaka satırı yok, ilk satır kitin yeteneği); suda kilitli kişinin (A7) bütün satırları kapalı.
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
                void Rows(string why, params Part[] faces) => CollectionAssert.AreEqual(faces, r.Rows.Take(faces.Length).Select(x => x.Face), why);
                var dry = Cell((x, y) => !Baskin.CellAt(B, x, y).Flood); var wet = Cell((x, y) => Baskin.CellAt(B, x, y).Flood);
                foreach (var (lang, locked) in new[] { (DeskLang.Tr, "KİLİTLİ"), (DeskLang.En, "LOCKED") })
                {
                    DeskLoc.Instance.SetLanguage(lang); B.Escape = false; B.Turn = 2; who.Locked = who.Moved = false; who.Armor = 1; Kit.Put(who, dry.X, dry.Y);
                    Expect(null, "serbest"); Rows("serbest", Part.Row); // kayıt 28: ilk satır EMP atışı (Hareket satırı yok)
                    // Makinenin kilidi: yeni turda yürüyemez, kuru karede yeteneği serbest
                    who.Locked = who.Moved = true; Expect(locked, "kilitli"); Rows("kuru karede kilitli", Part.Row); Assert.IsFalse(r.Rows[0].Struck); Assert.IsTrue(r.Rows[0].Clickable, "yetenek serbest");
                    Kit.Put(who, wet.X, wet.Y); Expect(locked, "suda kilitli (A7)"); Assert.IsTrue(r.Rows.All(x => x.Face == Part.RowOff && !x.Struck && !x.Clickable), "bütün satırlar kapalı"); Assert.GreaterOrEqual(r.Rows.Count, 1);
                    Kit.Put(who, dry.X, dry.Y);
                    // Kaçış: kapıdan uzak ve yürümüş kişi kaçıncı tur olursa olsun damgasız
                    FacilityDeskKit.StartEscape(B); Expect(locked, "kaçışta kilitli"); who.Locked = false; Expect(null, "yürüdü");
                    B.Turn = 30; Assert.AreEqual(Baskin.DoorReachState.Cannot, Baskin.DoorReach(B).Single(d => d.Unit == who.Id).State);
                    Expect(null, "kapıya bu tur varamaz, sonra varır"); Rows("R08", Part.Row); Assert.IsFalse(r.Rows[0].Struck, "yetenek satırı çizilmez (kayıt 28: Hareket satırı yok)");
                    who.Frozen = true; B.Turn = 2; Expect(null, "donmuş"); who.Frozen = false;

                    // Yeri ve yazısı
                    who.Locked = true; Expect(locked, "kilitli");
                    var top = new Vector3[4]; ((RectTransform)r.Card.transform).GetWorldCorners(top); var at = Point(r, stamp.transform.position) - Point(r, top[1]);
                    Assert.AreEqual(250f, at.x, .01f); Assert.AreEqual(46f, at.y, .01f); Assert.AreEqual(new Vector2(150, 36), stamp.rectTransform.sizeDelta); Assert.AreEqual(.07f * Mathf.Rad2Deg, stamp.transform.localEulerAngles.z, 1e-3f, "sağı yukarıda");
                    Assert.AreSame(r.Card.transform, stamp.transform.parent, "zemini çelik panelden"); Assert.AreEqual(r.Card.transform.childCount - 1, stamp.transform.GetSiblingIndex(), "en üstte"); Assert.IsFalse(stamp.raycastTarget || text.raycastTarget); Assert.AreEqual(Part.Stamp, stamp.Kind);
                    Assert.AreSame(DeskTheme.Active.Font(DeskFont.PlexMonoSemiBold), text.font); Assert.AreEqual(17f, text.fontSize); Assert.AreEqual(2f, text.characterSpacing * .17f, 1e-3f); Assert.AreEqual("EF4B3C", Hex(text.color)); Assert.AreSame(RaidTheme.Active.steelText.For(text.font, text.color), text.fontSharedMaterial);
                    Assert.AreEqual(new Vector2(-1, -8), text.rectTransform.anchoredPosition, "taban ortanın 8 px altında"); Assert.Less(text.GetPreferredValues(locked).x, 140, locked + " çerçeveye değmez");
                }
                // Seçim değişince damga gider
                source.Select(Kit.Letter(Kit.Team(B, "tek"))); Expect(null, "1. cep (Levye) serbest");
            });
        }

        /// <summary>
        /// AYIR (Ek5-S5): Katar'da yalnız Levye taşıyanın (kayıt 28: 1. cep, eski Teknisyen; seçim anahtarı '1') kartında, en altta, kullanılamaz hâlde
        /// (kesik çerçeve, tuşsuz). Tık ve Q onu açmaz, hedef çıkmaz, kayda komut yazılmaz. Öbür kişilerde ve başka bölgede satır yok.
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
                    var rows = r.Rows; var row = rows.Last(); Assert.AreEqual(1, rows.Count(x => x.Name == name), name); Assert.AreEqual(name, row.Name, "en altta");
                    Assert.AreEqual((Part.RowOff, false, (string)null, (string)null, false), (row.Face, row.Struck, row.Key, row.Value, row.Clickable)); Assert.AreEqual(Off, Hex(row.Label.color)); PersonCardProbe.AssertFits(r.Card, name);
                    string state = Baskin.Signature(source.State); row.Click();
                    Assert.IsFalse(source.ActionArmed || source.Armed || source.GearArmed, "tık"); Assert.AreEqual(0, source.Current.AbilityTargets.Length, "hedef yok");
                    source.Arm(); Assert.IsTrue(source.Armed, "Q Levye'nin kendi yeteneği (sabotaj)"); r.Hud.Render(source.Current); Assert.AreEqual(Part.RowOff, r.Rows.Last().Face); source.Arm();
                    Assert.AreEqual(state, Baskin.Signature(source.State)); Assert.AreEqual(commands, sim.Record.commands.Count, "komut yok");
                    foreach (char other in "23") { source.Select(other); r.Hud.Render(source.Current); Assert.IsFalse(r.Rows.Any(x => x.Name == name), other + ": satır yok"); }
                }
            });
            WithRaid(null, (r, source, sim) => { source.Select('1'); r.Hud.Render(source.Current); Assert.AreNotEqual("katar", source.State.Ev?.Id); Assert.IsFalse(r.Rows.Any(x => x.Name == "AYIR"), "Katar dışında yok"); });
        }

        /// <summary>Rehberin çapası karttadır: raid.ability ilk yetenek satırında (ad satırındaki raid.team1'i hiçbir adım göstermiyordu, kalktı; Ek5-Za).</summary>
        [Test]
        public void GuideAnchor_SitsOnTheAbility()
        {
            WithHud(r =>
            {
                r.Hud.Render(Agnes());
                var anchors = r.Card.GetComponentsInChildren<TutorialAnchor>(true).ToDictionary(a => a.Id);
                CollectionAssert.AreEquivalent(new[] { "raid.ability" }, anchors.Keys);
                // Kayıt 28: Hareket satırı kalktı, ilk yetenek satırı listenin başı (prefab'da çapa Row 1'de)
                Assert.AreSame(r.Rows[0].View.gameObject, anchors["raid.ability"].gameObject);
            });
        }
    }
}
