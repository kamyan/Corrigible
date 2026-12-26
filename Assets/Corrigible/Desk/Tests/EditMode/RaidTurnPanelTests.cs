using System;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Strip = Corrigible.Desk.SteelPanelGraphic.StripKind;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// TUR paneli (<see cref="RaidTurnPanelView"/>), üst kenardaki evre ışığı (<see cref="RaidPhaseLineView"/>) ve evre bandı (<see cref="RaidPhaseBandView"/>),
    /// RaidHud.prefab (SonSalter_BaskinYenileme PROMPT §5). Beklenen yerler, renkler ve süreler <c>veri/hud_olculer.json</c>'dan (tur, evreCizgisi, bant)
    /// elle yazılıdır. Baskında tur sınırı yoktur (20 Aralık 2026): beş kutu hep bu tur ile sonraki dört turdur. Savunmanın dalga işareti
    /// <see cref="FacilityDefenseSceneTests"/>'te. Sahnesiz.
    /// </summary>
    public sealed class RaidTurnPanelTests
    {
        const string Team = "87E7AB", Machine = "FF5C4A", Neutral = "A9B3B2", Ink = "F3EBE1", Mute = "A9B3B2", Dark = "14181A", RuleHex = "9B6BE6";
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        sealed class Rig
        {
            public RaidPanelsRig Screen; public RaidTurnPanelView View; public SteelPanelGraphic Panel; public TMP_Text Label, Number, Phase; public SteelPlateGraphic[] Boxes; public TMP_Text[] Digits; public Image[] Signs;
            public RaidThumbLibrary Icons;

            public Rig(RaidPanelsRig r)
            {
                Screen = r; View = PersonCardProbe.Get<RaidTurnPanelView>(r.Hud, "turnPanel"); Panel = PersonCardProbe.Get<SteelPanelGraphic>(View, "panel");
                Label = PersonCardProbe.Get<TMP_Text>(View, "label"); Number = PersonCardProbe.Get<TMP_Text>(View, "number"); Phase = PersonCardProbe.Get<TMP_Text>(View, "phase");
                Boxes = PersonCardProbe.All<SteelPlateGraphic>(View, "boxes"); Digits = PersonCardProbe.All<TMP_Text>(View, "digits"); Signs = PersonCardProbe.All<Image>(View, "signs"); Icons = PersonCardProbe.Get<RaidThumbLibrary>(View, "icons");
            }

            /// <summary>Çubuğu olan kutuların turları.</summary>
            public int[] Marked() => Enumerable.Range(0, Boxes.Length).Where(i => Boxes[i].Bar.a > 0).Select(i => int.Parse(Digits[i].text)).ToArray();
        }

        /// <summary>HUD'un kopyasındaki panel, Türkçe; dil sonra geri konur.</summary>
        static void With(Action<Rig> body) => RaidPanelsRig.With(r => body(new Rig(r)));

        static readonly Color32 Rule = new Color32(0x9B, 0x6B, 0xE6, 255);

        /// <summary><paramref name="events"/>: kuralın işlediği turlar; boşsa odanın takvimi yok.</summary>
        static RaidViewModel Vm(int turn, string phase = "player", bool over = false, params int[] events)
        {
            var vm = new RaidViewModel { Turn = turn, Phase = phase, Finished = over };
            if (events.Length == 0) return vm;
            vm.TurnEvents = new string[Math.Max(turn + 6, events.Max()) + 1]; foreach (int e in events) vm.TurnEvents[e] = "olay";
            vm.TurnEventColor = Rule; vm.TurnEventIcon = "dalga";
            return vm;
        }

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <summary>Karışmış renk: her kanalda bir birim yuvarlama payı.</summary>
        static void Near(string hex, Color got, string what)
        {
            Assert.IsTrue(ColorUtility.TryParseHtmlString("#" + hex, out var want)); string say = what + ": beklenen " + hex + ", bulunan " + Hex(got);
            Assert.AreEqual(want.r, got.r, 1.5f / 255, say); Assert.AreEqual(want.g, got.g, 1.5f / 255, say); Assert.AreEqual(want.b, got.b, 1.5f / 255, say); Assert.AreEqual(1, got.a, 1e-4f, what + ": opak");
        }

        /// <summary>Panel (16; 22), 420 × 106; yazılar tabanlarıyla, kutular 53 × 36 ve 6 px arayla, olayın simgesi 22 px. Baskın bitince solan köşelerin
        /// dışında (R09: panel ekranda kalır), tıklamayı yalnız panelin kutusu keser, yerleşim bileşeni yok.</summary>
        [Test]
        public void Prefab_SitsWhereTheDesignDrawsIt()
        {
            With(r =>
            {
                Assert.AreSame(r.Screen.Hud.transform, r.View.transform.parent, "köşelerin solan grubunda değil"); Assert.AreEqual((5, 5, 5), (r.Boxes.Length, r.Digits.Length, r.Signs.Length), "bu tur ve sonraki dört tur");
                Assert.IsFalse(r.Signs.Any(s => s.gameObject.activeSelf), "simge verisi gelene dek kapalı");
                r.View.Render(Vm(3, events: 5)); r.Screen.At(r.Panel, 16, 22, 420, 106);
                r.Screen.Text(r.Label, "TUR", 43, 49, DeskFont.PlexMonoSemiBold, 16, 2.6f, Team); r.Screen.Text(r.Number, "3", 43, 110, DeskFont.PlexMonoSemiBold, 66, 0, Ink); r.Screen.Text(r.Phase, "Sıra sende", 133, 62, DeskFont.LfBold, 25, 0, Team);
                for (int i = 0; i < 5; i++)
                {
                    float x = 133 + i * 59; r.Screen.At(r.Boxes[i], x, 78, 53, 36); r.Screen.At(r.Signs[i], x + 7.5f, 85, 22, 22); var d = r.Digits[i]; var at = r.Screen.Point(d.transform.position);
                    Assert.AreEqual(x + (i == 2 ? 40 : 26.5f), at.x, .05f, "rakam " + (i + 1) + ": simgeli kutuda sağda, simgesizde ortada"); Assert.AreEqual(103, at.y, .01f, "rakam " + (i + 1) + " tabanı");
                    Assert.AreSame(DeskTheme.Active.Font(DeskFont.PlexMonoSemiBold), d.font); Assert.AreEqual(18, d.fontSize, 1e-3f); Assert.AreEqual(HorizontalAlignmentOptions.Center, d.horizontalAlignment); Assert.AreEqual(VerticalAlignmentOptions.Baseline, d.verticalAlignment);
                }
                foreach (var t in new[] { r.Label, r.Number, r.Phase }.Concat(r.Digits)) { Assert.IsFalse(t.enableAutoSizing, t.name); Assert.AreEqual(TextWrappingModes.NoWrap, t.textWrappingMode, t.name); }
                CollectionAssert.AreEqual(new Graphic[] { r.Panel }, r.View.GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget).ToArray(), "tıklamayı yalnız panel keser");
                Assert.IsEmpty(r.View.GetComponentsInChildren<LayoutGroup>(true));
            });
        }

        /// <summary>İlk kutu hep oynanan tur (açık zemin, koyu rakam), ardından sonraki dört tur; geçen turlar durmaz. Takvim olmasa da kutular aynı,
        /// panelin eni değişmez.</summary>
        [TestCase(1, "player", false)]
        [TestCase(2, "enemy", false)]
        [TestCase(12, "player", false)]
        [TestCase(40, "enemy", false)]
        [TestCase(9, "lost", true)]
        [TestCase(9, "won", false)]
        public void Boxes_AreThisTurnAndTheNextFour(int turn, string phase, bool over)
        {
            With(r =>
            {
                foreach (bool calendar in new[] { false, true })
                {
                    r.View.Render(calendar ? Vm(turn, phase, over, turn + 9) : Vm(turn, phase, over)); string at = "tur " + turn + (calendar ? " takvimli" : "");
                    Assert.AreEqual(turn.ToString(), r.Number.text, "yalnız tur: sınır yok"); Assert.AreEqual(Ink, Hex(r.Number.color)); Assert.AreEqual(new Vector2(420, 106), r.Panel.rectTransform.sizeDelta, at);
                    CollectionAssert.AreEqual(Enumerable.Range(turn, 5).Select(n => n.ToString()), r.Digits.Select(d => d.text), at);
                    for (int i = 0; i < 5; i++)
                    {
                        Assert.IsTrue(r.Boxes[i].gameObject.activeInHierarchy, at); Near(i == 0 ? Ink : "24292A", r.Boxes[i].Fill, at + " kutu " + (i + 1)); Assert.AreEqual(i == 0 ? Dark : Mute, Hex(r.Digits[i].color), at + " rakam " + (i + 1));
                    }
                    Assert.IsEmpty(r.Marked(), at + ": pencerede olay yok"); Assert.IsFalse(r.Signs.Any(s => s.gameObject.activeSelf), at);
                }
                r.View.Render(Vm(0)); Assert.AreEqual("1", r.Number.text, "ilk tur 1'dir"); Assert.AreEqual("1", r.Digits[0].text);
            });
        }

        /// <summary>Evrenin adı ve rengi: çizgi, TUR ve evre aynı renkte. Evre bitince “Baskın bitti”, sonuç kartı gelmeden de (“Sıra sende”ye dönmez).</summary>
        [TestCase(1, "player", false, Strip.Team, "Sıra sende", "Your turn", Team)]
        [TestCase(30, "player", false, Strip.Team, "Sıra sende", "Your turn", Team)]
        [TestCase(2, "enemy", false, Strip.Alert, "Makineler", "Machines", Machine)]
        [TestCase(8, "lost", true, Strip.Neutral, "Baskın bitti", "Raid over", Neutral)]
        [TestCase(3, "won", true, Strip.Neutral, "Baskın bitti", "Raid over", Neutral)]
        [TestCase(3, "lost", false, Strip.Neutral, "Baskın bitti", "Raid over", Neutral)]
        [TestCase(3, "won", false, Strip.Neutral, "Baskın bitti", "Raid over", Neutral)]
        [TestCase(3, "enemy", true, Strip.Neutral, "Baskın bitti", "Raid over", Neutral)]
        public void Phase_SaysWhoPlays(int turn, string phase, bool over, Strip strip, string tr, string en, string tone)
        {
            With(r =>
            {
                foreach (var (lang, title, text) in new[] { (DeskLang.Tr, "TUR", tr), (DeskLang.En, "TURN", en) })
                foreach (var vm in new[] { Vm(turn, phase, over), Vm(turn, phase, over, turn + 1) })
                {
                    DeskLoc.Instance.SetLanguage(lang); r.View.Render(vm);
                    Assert.AreEqual((title, text), (r.Label.text, r.Phase.text)); Assert.AreEqual(strip, r.Panel.Strip); Assert.AreEqual((tone, tone, tone), (Hex(r.Panel.Line(RaidTheme.Active)), Hex(r.Label.color), Hex(r.Phase.color)));
                }
            });
        }

        /// <summary>Bütün yazılar açık yazı malzemesinde; bu turun koyu rakamı fontun kendi malzemesinde (Ek5-S115).</summary>
        [Test]
        public void Inks_PickTheirMaterial()
        {
            With(r =>
            {
                var ink = RaidTheme.Active.steelText;
                foreach (var vm in new[] { Vm(2, events: 4), Vm(2, "enemy", events: new[] { 2, 3 }), Vm(2, "won") })
                {
                    r.View.Render(vm);
                    foreach (var t in new[] { r.Label, r.Number, r.Phase }.Concat(r.Digits)) Assert.AreSame(ink.For(t.font, t.color), t.fontSharedMaterial, t.name + " " + t.text);
                    Assert.AreSame(r.Number.font.material, r.Digits[0].fontSharedMaterial, "koyu rakam"); Assert.AreNotSame(r.Number.font.material, r.Number.fontSharedMaterial, "açık sayı"); Assert.AreNotSame(r.Number.font.material, r.Digits[1].fontSharedMaterial, "sonraki tur");
                }
            });
        }

        /// <summary>İki dilde, her evrede ve uzun baskında taşma yok: sayı kutulara, TUR evrenin adına değmez; evrenin adı panelin, rakam kutusunun
        /// içinde ve simgesinin sağında. Sayı iki haneye dek tasarımın 66 px'inde, üç hanede küçülür.</summary>
        [Test]
        public void Texts_FitInBothLanguages()
        {
            With(r =>
            {
                static float W(TMP_Text t) => t.GetPreferredValues(t.text).x;
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(lang);
                    foreach (int turn in Enumerable.Range(1, 99).Append(100).Append(250))
                        foreach (var (phase, over) in new[] { ("player", false), ("enemy", false), ("lost", true) })
                            foreach (bool calendar in turn <= 95 ? new[] { false, true } : new[] { false }) // simgeli son kutunun turu iki haneli
                            {
                                r.View.Render(calendar ? Vm(turn, phase, over, Enumerable.Range(turn, 5).ToArray()) : Vm(turn, phase, over)); string at = $"{lang} tur {turn} {phase}" + (calendar ? " takvimli: " : ": ");
                                if (turn < 100) Assert.AreEqual(66, r.Number.fontSize, 1e-3f, at); Assert.LessOrEqual(27 + W(r.Number), 117 - 5, at + r.Number.text);
                                Assert.LessOrEqual(27 + W(r.Label), 117 - 8, at + r.Label.text); Assert.AreEqual(25, r.Phase.fontSize, 1e-3f, at); Assert.LessOrEqual(117 + W(r.Phase), 420 - 16, at + r.Phase.text);
                                for (int i = 0; i < 5; i++)
                                {
                                    float x = r.Digits[i].rectTransform.anchoredPosition.x, half = W(r.Digits[i]) / 2; Assert.AreEqual(18, r.Digits[i].fontSize, 1e-3f, at);
                                    Assert.LessOrEqual(x + half, 53, at + r.Digits[i].text); Assert.GreaterOrEqual(x - half, calendar ? 18.5f + 11 - .5f : 0, at + r.Digits[i].text + " simgeye biniyor");
                                }
                            }
                }
            });
        }

        /// <summary>Kuralın işlediği turun kutusu: altında 4 px çubuk, solunda kuralın simgesi, zemini kuralın renginde %26. İşaret turun kendisine
        /// bağlıdır, tur ilerleyince onunla sola kayar; bu turda zemin ve rakam bu turunki kalır, simge koyudur. Rakam hep düz: tek harfli olay
        /// (savunmanın dalgası "D" / "W", Yalpa'nın oku) yazılmaz. Her tur işleyen kuralda (Robot kol) bütün kutular işaretli.</summary>
        [Test]
        public void RuleTurns_AreMarked_ByTheirTurn_DigitsPlain()
        {
            With(r =>
            {
                var events = new[] { 1, 2, 4, 6, 8, 10 };
                r.View.Render(Vm(4, events: events)); CollectionAssert.AreEqual(new[] { 4, 6, 8 }, r.Marked(), "tur 4–8");
                for (int i = 0; i < 5; i++)
                {
                    bool falls = i % 2 == 0; string at = "kutu " + (i + 1); Assert.AreEqual(falls, r.Signs[i].gameObject.activeSelf, at);
                    Near(i == 0 ? Ink : falls ? "372F51" : "24292A", r.Boxes[i].Fill, at); Near(i == 0 ? Dark : falls ? "E9DEFA" : Mute, r.Digits[i].color, at + " rakamı"); if (!falls) continue;
                    Assert.AreEqual(RuleHex, Hex(r.Boxes[i].Bar), at + " çubuğu"); Assert.AreEqual(4, new SerializedObject(r.Boxes[i]).FindProperty("barHeight").floatValue, 1e-3f, at + " çubuğu");
                    Assert.AreEqual("dalga", r.Signs[i].sprite.name); Assert.AreEqual(i == 0 ? Dark : RuleHex, Hex(r.Signs[i].color), at + " simgesi");
                }
                // Tur ilerleyince işaret turuyla kayar, geçen turunki kalkar
                r.View.Render(Vm(5, events: events)); CollectionAssert.AreEqual(new[] { 6, 8 }, r.Marked(), "tur 5–9"); Assert.IsFalse(r.Signs[0].gameObject.activeSelf); Assert.IsTrue(r.Signs[1].gameObject.activeSelf); Near("24292A", r.Boxes[2].Fill, "eski olay kutusu düzleşir");
                r.View.Render(Vm(12, events: new[] { 4, 11, 12, 14, 16 })); CollectionAssert.AreEqual(new[] { 12, 14, 16 }, r.Marked(), "tur 12–16");
                // Takvim pencereden kısaysa kalan turlar işaretsiz, rakamları yerinde
                var vm = Vm(12, events: 13); vm.TurnEvents = new string[14]; vm.TurnEvents[13] = "→"; r.View.Render(vm); CollectionAssert.AreEqual(new[] { 13 }, r.Marked()); Assert.AreEqual("16", r.Digits[4].text);
                // Tek harfli olay: işaret, rakam düz
                vm = Vm(2, events: 4); vm.TurnEvents[4] = "D"; r.View.Render(vm); CollectionAssert.AreEqual(new[] { 4 }, r.Marked(), "dalga turu"); Assert.AreEqual("4", r.Digits[2].text);
                // Her tur işleyen kural (rules.kaynak.everyTurn): olay yazısı, hatta takvim olmasa da beş kutunun hepsi
                foreach (var calendar in new[] { new string[11], null }) { vm = Vm(4, events: 5); vm.TurnEvents = calendar; vm.RuleAlwaysOn = true; r.View.Render(vm); CollectionAssert.AreEqual(new[] { 4, 5, 6, 7, 8 }, r.Marked(), "her tur işaretli"); Assert.IsTrue(r.Signs.All(s => s.gameObject.activeSelf)); }
                // Rengi olmayan takvim: gösterilecek kural yok
                vm = Vm(4, events: 5); vm.TurnEventColor = null; r.View.Render(vm); Assert.IsEmpty(r.Marked(), "renksiz takvim"); Assert.IsFalse(r.Signs.Any(s => s.gameObject.activeSelf)); Near("24292A", r.Boxes[1].Fill, "renksiz takvim");
                // Simgesi olmayan olay: çubuk durur, rakam ortada
                foreach (var icon in new[] { null, "böyle bir simge yok" })
                {
                    vm = Vm(4, events: 5); vm.TurnEventIcon = icon; r.View.Render(vm); CollectionAssert.AreEqual(new[] { 5 }, r.Marked()); Assert.IsFalse(r.Signs[1].gameObject.activeSelf); Assert.AreEqual(26.5f, r.Digits[1].rectTransform.anchoredPosition.x, 1e-3f, "simgesiz rakam ortada");
                }
            });
        }

        /// <summary>Kaynağın her kurala verdiği simge kutunun kütüphanesinde: olmayan simge kutuyu sessizce simgesiz bırakırdı.</summary>
        [Test]
        public void EveryRule_HasItsSign()
        {
            With(r =>
            {
                var icon = typeof(RaidDataSource).GetMethod("TurnIcon", BindingFlags.Static | BindingFlags.NonPublic); Assert.IsNotNull(icon, "RaidDataSource.TurnIcon"); Assert.IsNotNull(r.Icons.Find("dalga"), "savunmanın dalgası");
                foreach (var key in RaidRuleStyle.RuleKeys)
                {
                    var rule = RaidRuleStyles.Active.For(key); Assert.IsNotNull(rule, key); var name = (string)icon.Invoke(null, new object[] { rule });
                    Assert.IsNotNull(r.Icons.Find(name), key + ": " + name); var vm = Vm(4, events: 5); vm.TurnEventIcon = name; vm.TurnEventColor = rule.UiMark; r.View.Render(vm); Assert.AreEqual(name, r.Signs[1].sprite.name, key); Assert.IsTrue(r.Signs[1].gameObject.activeSelf, key);
                }
            });
        }

        // ------------------------------------------------------------------ üst kenarın ışığı

        static RaidViewModel Phase(string phase, bool over = false, bool fast = false) { var vm = RaidPanelsRig.Vm(); vm.Phase = phase; vm.Finished = over; vm.FastMachines = fast; return vm; }

        /// <summary>Üst kenarda tam en, 5 px düz ışık ve aşağı sönen parıltı; sıra sende yeşil, makinelerde kırmızı, baskın bitince yok. Işın tutmaz.</summary>
        [Test]
        public void PhaseLine_TakesThePhasesColour()
        {
            RaidPanelsRig.With(r =>
            {
                var line = PersonCardProbe.Get<RaidPhaseLineView>(r.Hud, "phaseLine"); Assert.AreSame(r.Hud.transform, line.transform.parent, "köşelerin solan grubunda değil");
                foreach (var (phase, over, tone) in new[] { ("player", false, Team), ("enemy", false, Machine), ("player", false, Team), ("won", false, null), ("enemy", false, Machine), ("lost", true, null), ("enemy", true, null), ("player", false, Team) })
                {
                    line.Render(Phase(phase, over)); string at = phase + (over ? " (bitti)" : ""); Assert.AreEqual(tone != null, line.Light.enabled, at);
                    if (tone != null) { Assert.AreEqual(tone, Hex(line.Light.color), at); Assert.AreEqual(1, line.Light.color.a, 1e-4f, at); }
                }
                r.Hud.Render(Phase("enemy")); Assert.AreEqual(Machine, Hex(line.Light.color), "HUD her yayımda yazar"); r.Hud.Render(Phase("player")); Assert.AreEqual(Team, Hex(line.Light.color));
                r.At(line.Light, 0, 0, 1920, 36); var stops = line.Light.Stops;
                Assert.AreEqual((new Vector2(0, 1), new Vector2(5, 1)), (stops[0], stops[1]), "5 px düz"); Assert.Less(stops[2].y, .2f, "altı parıltı"); Assert.AreEqual(new Vector2(36, 0), stops[stops.Length - 1], "kutunun dibinde söner");
                for (int i = 1; i < stops.Length; i++) { Assert.GreaterOrEqual(stops[i].x, stops[i - 1].x, "aşağı"); Assert.LessOrEqual(stops[i].y, stops[i - 1].y, "sönerek"); }
                Assert.IsFalse(line.GetComponentsInChildren<Graphic>(true).Any(g => g.raycastTarget), "tıklamayı tutmaz");
            });
        }

        // ------------------------------------------------------------------ evre bandı

        static void WithBand(Action<RaidPanelsRig, RaidPhaseBandView, CanvasGroup> body) => RaidPanelsRig.With(r => body(r, r.Hud.PhaseBand, PersonCardProbe.Get<CanvasGroup>(r.Hud.PhaseBand, "group")));

        /// <summary>İlk yayımda çıkmaz; evre değişince evrenin adı ve rengiyle geçer, aynı evrenin yayımları onu baştan almaz. Geçiş sürerken değişen evre
        /// bandı çıkarmaz.</summary>
        [Test]
        public void Band_CrossesOnlyWhenThePhaseChanges()
        {
            WithBand((r, band, group) =>
            {
                var text = PersonCardProbe.Get<TMP_Text>(band, "text"); void Off(string when) { Assert.IsFalse(band.Showing, when); Assert.AreEqual(0, group.alpha, when); }
                Off("prefab"); r.Hud.Render(Phase("player")); Off("ilk yayım"); r.Hud.Render(Phase("player")); Off("aynı evre");
                r.Hud.Render(Phase("enemy")); Assert.IsTrue(band.Showing, "HUD evreyi iletir"); Assert.AreEqual(("MAKİNELER", Machine), (band.Text, Hex(text.color)));
                band.Step(.4f); Assert.AreEqual(1, group.alpha, 1e-3f); r.Hud.Render(Phase("enemy")); Assert.AreEqual(1, group.alpha, 1e-3f, "yayım bandı baştan almaz"); band.Step(.41f); Off("0,8 sn sonra"); r.Hud.Render(Phase("enemy")); Off("evre sürüyor");
                r.Hud.Render(Phase("player")); Assert.IsTrue(band.Showing); Assert.AreEqual(("SIRA SENDE", Team), (band.Text, Hex(text.color)));
                // Bant geçerken evre yine değişirse yenisi baştan geçer
                band.Step(.4f); r.Hud.Render(Phase("enemy")); Assert.AreEqual("MAKİNELER", band.Text); Assert.AreEqual(0, group.alpha, 1e-3f); band.Step(.7f); Assert.IsTrue(band.Showing); band.Step(.2f); Off("bitti");
                DeskLoc.Instance.SetLanguage(DeskLang.En); band.Render(Phase("player"), false); Assert.AreEqual("YOUR TURN", band.Text); band.Render(Phase("enemy"), false); Assert.AreEqual("MACHINES", band.Text); band.Step(1);
                band.Render(Phase("player"), true); Off("baskına giriş geçişi"); band.Render(Phase("player"), false); Off("geçişten sonra"); band.Render(Phase("enemy"), false); Assert.IsTrue(band.Showing);
            });
        }

        /// <summary>Ekranın ortasında 118 px; yazı 64 px, iki yanda 460 px'te söner.</summary>
        [Test]
        public void Band_SitsWhereTheDesignDrawsIt()
        {
            WithBand((r, band, group) =>
            {
                band.Render(Phase("player"), false); band.Render(Phase("enemy"), false); band.Step(.4f); var text = PersonCardProbe.Get<TMP_Text>(band, "text"); var ground = PersonCardProbe.Get<SoftBandGraphic>(band, "ground");
                r.At(band, 0, 438, 1920, 118); r.At(ground, 0, 438, 1920, 118); r.Text(text, "MAKİNELER", 964.5f, 520, DeskFont.LfExtraBold, 64, 9, Machine); Assert.AreEqual(HorizontalAlignmentOptions.Center, text.horizontalAlignment, "son harfin aralığı kadar sağda: harfler ortada");
                Assert.AreEqual("0D0F10", Hex(ground.color)); var stops = ground.Stops; Assert.AreEqual((new Vector2(0, 0), new Vector2(1920, 0)), (stops[0], stops[stops.Length - 1]), "kenarlarda söner");
                CollectionAssert.IsOrdered(stops.Select(s => s.x)); Assert.IsTrue(stops.Where(s => s.x >= 460 && s.x <= 1460).All(s => s.y == 1), "ortası dolu"); Assert.AreEqual(2, stops.Count(s => s.x >= 460 && s.x <= 1460)); Assert.IsTrue(stops.Where(s => s.x < 460 || s.x > 1460).All(s => s.y < 1));
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En }) foreach (var phase in new[] { "player", "enemy" })
                { DeskLoc.Instance.SetLanguage(lang); band.Render(Phase(phase), false); Assert.LessOrEqual(text.GetPreferredValues(text.text).x, 1000, lang + " " + band.Text + ": dolu bölümün içinde"); }
            });
        }

        /// <summary>0,8 sn, hızlı kipte 0,35 sn; girişi 0,16, çıkışı 0,18 sn, hızlıda aynı oranda kısa. Soldan girer, sağa çıkar; dururken ortadadır.</summary>
        [TestCase(false, .8f, .16f, .18f)]
        [TestCase(true, .35f, .07f, .07875f)]
        public void Band_LastsAsLongAsTheDesignSays(bool fast, float total, float enter, float leave)
        {
            WithBand((r, band, group) =>
            {
                var slider = PersonCardProbe.Get<RectTransform>(band, "slider"); void At(float alpha, float x, string when) { Assert.IsTrue(band.Showing, when); Assert.AreEqual(alpha, group.alpha, .01f, when); Assert.AreEqual(x, slider.anchoredPosition.x, .5f, when); }
                foreach (var phase in new[] { "enemy", "player" })
                {
                    band.Render(Phase(phase == "enemy" ? "player" : "enemy", fast: fast), false); band.Step(1); band.Render(Phase(phase, fast: fast), false);
                    At(0, -90, "başta solda"); band.Step(enter / 2); At(.5f, -22.5f, "girerken"); band.Step(enter / 2); At(1, 0, "girdi");
                    band.Step(total - enter - leave / 2); At(.5f, 22.5f, "çıkarken"); band.Step(leave / 2 - .005f); Assert.IsTrue(band.Showing, "süre dolmadı"); band.Step(.01f); Assert.IsFalse(band.Showing, total + " sn sonra"); Assert.AreEqual(0, group.alpha);
                }
            });
        }

        /// <summary>Oyunu ve girdiyi bekletmez: ışın tutmaz, tıklanacak parçası yok. Duraklatınca donar.</summary>
        [Test]
        public void Band_BlocksNoInput_AndFreezesOnPause()
        {
            WithBand((r, band, group) =>
            {
                band.Render(Phase("player"), false); band.Render(Phase("enemy"), false); band.Step(.08f);
                Assert.IsFalse(group.blocksRaycasts || group.interactable); Assert.IsFalse(band.GetComponentsInChildren<Graphic>(true).Any(g => g.raycastTarget)); Assert.IsEmpty(band.GetComponentsInChildren<Selectable>(true));
                var paused = Phase("enemy"); paused.Paused = true; band.Render(paused, false); var update = typeof(RaidPhaseBandView).GetMethod("Update", Private); Assert.IsNotNull(update);
                for (int i = 0; i < 100; i++) update.Invoke(band, null); Assert.IsTrue(band.Showing, "duraklatınca donar"); Assert.AreEqual(.5f, group.alpha, 1e-3f);
                band.Render(Phase("enemy"), false); band.Step(.08f); Assert.AreEqual(1, group.alpha, 1e-3f, "kaldığı yerden sürer");
            });
        }

        /// <summary>Baskın bitince (sonuç kartı gelmeden de) kalkar ve çıkmaz.</summary>
        [TestCase("won", false)]
        [TestCase("lost", false)]
        [TestCase("won", true)]
        [TestCase("lost", true)]
        [TestCase("enemy", true)]
        public void Band_IsHiddenWhenTheRaidIsOver(string phase, bool over)
        {
            WithBand((r, band, group) =>
            {
                band.Render(Phase("player"), false); band.Render(Phase("enemy"), false); band.Step(.3f); Assert.IsTrue(band.Showing);
                band.Render(Phase(phase, over), false); Assert.IsFalse(band.Showing, "geçen bant kalkar"); Assert.AreEqual(0, group.alpha); band.Step(.1f); Assert.AreEqual(0, group.alpha); band.Render(Phase(phase, true), false); Assert.IsFalse(band.Showing);
            });
        }
    }
}
