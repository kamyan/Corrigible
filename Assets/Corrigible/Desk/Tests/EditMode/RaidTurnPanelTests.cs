using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Part = Corrigible.Desk.SteelPartGraphic.PartKind;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-E3 · TUR paneli (<see cref="RaidTurnPanelView"/>, RaidHud.prefab › Turn panel; PROMPT_rev6_ek5.md §3.7). Beklenen yerler ve renkler
    /// tasarımın çiziminden (<c>kaynak/three/b7/ui7.js</c>) elle yazılıdır. Baskında tur sınırı yoktur (20 Aralık 2026): sayı yalnız turdur; hücreler
    /// yalnız kuralın takvimi varken, şimdiki turun iki öncesinden beş sonrasına kayan bir penceredir. Parçaların çizimi <see cref="SteelPanelGraphicTests"/>'te, savunmanın dalga işareti <see cref="FacilityDefenseSceneTests"/>'te. Sahnesiz.
    /// </summary>
    public sealed class RaidTurnPanelTests
    {
        const string Prefab = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab";

        sealed class Rig
        {
            public RaidTurnPanelView View; public SteelPanelGraphic Panel; public TMP_Text Label, Number, ChipText; public RectTransform Row;
            public SteelPartGraphic Chip; public SteelPartGraphic[] Cells, Marks; public TMP_Text[] Digits;
        }

        static Rig Read(RaidTurnPanelView view)
        {
            var so = new SerializedObject(view);
            T One<T>(string n) where T : Object => (T)so.FindProperty(n).objectReferenceValue;
            T[] Many<T>(string n) where T : Object { var p = so.FindProperty(n); return Enumerable.Range(0, p.arraySize).Select(i => (T)p.GetArrayElementAtIndex(i).objectReferenceValue).ToArray(); }
            return new Rig
            {
                View = view, Panel = One<SteelPanelGraphic>("panel"), Label = One<TMP_Text>("label"), Number = One<TMP_Text>("number"), Row = One<RectTransform>("cellRow"), Chip = One<SteelPartGraphic>("chip"),
                ChipText = One<TMP_Text>("chipText"), Cells = Many<SteelPartGraphic>("cells"), Marks = Many<SteelPartGraphic>("marks"), Digits = Many<TMP_Text>("digits"),
            };
        }

        /// <summary>Prefab'ın panelinin kopyası boş bir tuvalde, Türkçe; dil sonra geri konur.</summary>
        static void WithPanel(Action<Rig> body)
        {
            var canvas = new GameObject("TUR tuvali", typeof(Canvas)); var lang = DeskLoc.Instance.Lang;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab).GetComponentInChildren<RaidTurnPanelView>(true);
                body(Read(Object.Instantiate(src.gameObject, canvas.transform, false).GetComponent<RaidTurnPanelView>()));
            }
            finally { DeskLoc.Instance.SetLanguage(lang); Object.DestroyImmediate(canvas); }
        }

        static readonly Color32 Rule = new Color32(0x9B, 0x6B, 0xE6, 255);

        /// <summary><paramref name="events"/>: kuralın işlediği turlar; boşsa odanın takvimi yok.</summary>
        static RaidViewModel Vm(int turn, string phase = "player", bool over = false, params int[] events)
        {
            var vm = new RaidViewModel { Turn = turn, Phase = phase, Finished = over };
            if (events.Length == 0) return vm;
            vm.TurnEvents = new string[Math.Max(turn + 6, events.Max()) + 1]; foreach (int e in events) vm.TurnEvents[e] = "olay";
            return vm;
        }

        /// <summary>HUD'un yaptığı gibi: kuralın rengi takvim varken verilir.</summary>
        static void Show(Rig r, RaidViewModel vm) { r.View.MarkColor = vm.TurnEvents == null ? (Color?)null : Rule; r.View.Render(vm); }

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <summary>Panel (16; 16), 116 px yüksek, vidasız; yazıların yeri, fontu ve aralığı tasarımın çiziminde. Baskın bitince solan köşelerin dışında
        /// (R09: panel BASKIN BİTTİ ile durur), tıklamayı yalnız panelin kutusu keser, yerleşim bileşeni yok, rehberin çapası hücrelerde.</summary>
        [Test]
        public void Prefab_SitsWhereTheDesignDrawsIt()
        {
            var hud = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab); var r = Read(hud.GetComponentInChildren<RaidTurnPanelView>(true));
            Assert.AreSame(r.View, new SerializedObject(hud.GetComponent<RaidHudView>()).FindProperty("turnPanel").objectReferenceValue);
            Assert.AreSame(hud.transform, r.View.transform.parent, "köşelerin solan grubunda değil"); Assert.IsFalse(r.Panel.Screws, "küçük panel vidasız");
            foreach (var (rt, x, y) in new[] { (r.Panel.rectTransform, 16f, 16f), (r.Label.rectTransform, 20f, 34f), (r.Number.rectTransform, 20f, 96f), (r.Row, 108f, 70f), (r.ChipText.rectTransform, 32f, 21f) })
            {
                Assert.AreEqual(new Vector2(0, 1), rt.anchorMin, rt.name); Assert.AreEqual(rt.anchorMin, rt.anchorMax, rt.name); Assert.AreEqual(0f, rt.pivot.x, rt.name);
                Assert.AreEqual(new Vector2(x, -y), rt.anchoredPosition, rt.name);
            }
            var font = DeskTheme.Active.Font(DeskFont.PlexMonoSemiBold);
            foreach (var (text, px, spacing) in new[] { (r.Label, 14f, 2f), (r.Number, 34f, 0f), (r.ChipText, 15f, 1.5f) }.Concat(r.Digits.Select(d => (d, 15f, 0f))))
            {
                Assert.AreSame(font, text.font, text.name); Assert.AreEqual(px, text.fontSize, 1e-3f, text.name); Assert.AreEqual(spacing, text.characterSpacing * px / 100, 1e-3f, text.name + " harf aralığı");
                Assert.AreEqual(VerticalAlignmentOptions.Baseline, text.verticalAlignment, text.name + ": yeri tabanı"); Assert.AreEqual(.5f, text.rectTransform.pivot.y, text.name);
                Assert.IsFalse(text.enableAutoSizing); Assert.AreEqual(TextWrappingModes.NoWrap, text.textWrappingMode, text.name);
            }
            CollectionAssert.AreEqual(new Graphic[] { r.Panel }, r.View.GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget).ToArray(), "tıklamayı yalnız panel keser");
            Assert.IsEmpty(r.View.GetComponentsInChildren<LayoutGroup>(true)); Assert.AreEqual("raid.turns", r.Row.GetComponent<TutorialAnchor>().Id);
            Assert.GreaterOrEqual(r.Cells.Length, 8, "pencerenin sekiz turu");
            Assert.AreEqual(r.Cells.Length, r.Digits.Length); Assert.AreEqual(r.Cells.Length, r.Marks.Length);
            Assert.IsFalse(r.Marks.Any(m => m.gameObject.activeSelf), "kural çubuğu verisi gelene dek kapalı");
        }

        /// <summary>Takvimi olan odada hücreler: g geçmiş, ş şimdiki, i ilerideki. Pencere hep sekiz tur; 3. turdan sonra şimdiki tur üçüncü
        /// hücrede durur, turlar altından kayar. Panelin eni değişmez.</summary>
        [TestCase(1, "player", false, "şiiiiiii", 1)]
        [TestCase(2, "enemy", false, "gşiiiiii", 1)]
        [TestCase(3, "player", false, "ggşiiiii", 1)]
        [TestCase(4, "player", false, "ggşiiiii", 2)]
        [TestCase(8, "player", false, "ggşiiiii", 6)]
        [TestCase(12, "enemy", false, "ggşiiiii", 10)]
        [TestCase(40, "player", false, "ggşiiiii", 38)]
        [TestCase(9, "lost", true, "ggşiiiii", 7)]
        [TestCase(9, "won", false, "ggşiiiii", 7)]
        public void Cells_SlideWithTheTurn(int turn, string phase, bool over, string want, int first)
        {
            WithPanel(r =>
            {
                Show(r, Vm(turn, phase, over, turn));
                Assert.AreEqual(new Vector2(370, 116), r.Panel.rectTransform.sizeDelta); Assert.AreEqual(new Vector2(8 * 31 - 5, 26), r.Row.sizeDelta, "hücre sırası");
                var kinds = new Dictionary<char, (Part kind, string ink)> { ['g'] = (Part.CellPast, "5D676C"), ['ş'] = (Part.CellCurrent, "14181A"), ['i'] = (Part.CellNext, "6FA6FF") };
                for (int i = 0; i < r.Cells.Length; i++)
                {
                    string at = "tur " + turn + " · hücre " + (i + 1);
                    Assert.AreEqual(i < 8, r.Cells[i].gameObject.activeSelf, at); if (i >= 8) continue;
                    var c = r.Cells[i].rectTransform; Assert.AreEqual(new Vector2(i * 31, 0), c.anchoredPosition, at); Assert.AreEqual(new Vector2(26, 26), c.sizeDelta, at);
                    Assert.AreEqual(kinds[want[i]].kind, r.Cells[i].Kind, at); Assert.AreEqual(kinds[want[i]].ink, Hex(r.Digits[i].color), at + " rakamı"); Assert.AreEqual((first + i).ToString(), r.Digits[i].text, at);
                    Assert.AreEqual(new Vector2(0, -18), r.Digits[i].rectTransform.anchoredPosition, at + " tabanı");
                }
                Assert.AreEqual(turn.ToString(), r.Number.text, "yalnız tur: sınır yok"); Assert.AreEqual("E9EDEB", Hex(r.Number.color)); Assert.AreEqual("8A959A", Hex(r.Label.color));
            });
        }

        /// <summary>Takvimi olmayan odada hücre yok: panel en dar hâlinde, tur sayısı ve çip.</summary>
        [Test]
        public void NoCalendar_NoCells()
        {
            WithPanel(r =>
            {
                foreach (int turn in new[] { 1, 7, 25 })
                {
                    Show(r, Vm(turn)); string at = "tur " + turn;
                    Assert.AreEqual(new Vector2(250, 116), r.Panel.rectTransform.sizeDelta, at); Assert.IsFalse(r.Cells.Any(c => c.gameObject.activeSelf), at); Assert.IsFalse(r.Marks.Any(m => m.gameObject.activeInHierarchy), at);
                    Assert.AreEqual(turn.ToString(), r.Number.text); Assert.AreEqual("SIRA SENDE", r.ChipText.text);
                }
                // Takvim gelince açılır, gidince yeniden kapanır
                Show(r, Vm(5, events: 6)); Assert.AreEqual(8, r.Cells.Count(c => c.gameObject.activeSelf));
                Show(r, Vm(6)); Assert.AreEqual(0, r.Cells.Count(c => c.gameObject.activeSelf)); Assert.AreEqual(250f, r.Panel.rectTransform.sizeDelta.x);
                // Takvim var, rengi yok: gösterilecek kural yok
                r.View.MarkColor = null; r.View.Render(Vm(5, events: 6)); Assert.AreEqual(0, r.Cells.Count(c => c.gameObject.activeSelf), "renksiz takvim");
            });
        }

        /// <summary>Evre çipi: kimin oynadığı. Evre bitince BASKIN BİTTİ, sonuç kartı gelmeden de (SIRA SENDE'ye dönmez). Sağ kenardan 16, üstten
        /// 14 px; eni yazı + 44; panelin iki eninde de.</summary>
        [TestCase(1, "player", false, Part.ChipYours, "SIRA SENDE", "3DD68C")]
        [TestCase(30, "player", false, Part.ChipYours, "SIRA SENDE", "3DD68C")]
        [TestCase(2, "enemy", false, Part.ChipMachines, "MAKİNELER", "EF4B3C")]
        [TestCase(8, "lost", true, Part.ChipOver, "BASKIN BİTTİ", "AEB8BC")]
        [TestCase(3, "won", true, Part.ChipOver, "BASKIN BİTTİ", "AEB8BC")]
        [TestCase(3, "lost", false, Part.ChipOver, "BASKIN BİTTİ", "AEB8BC")]
        [TestCase(3, "won", false, Part.ChipOver, "BASKIN BİTTİ", "AEB8BC")]
        public void Chip_SaysWhoPlays(int turn, string phase, bool over, Part kind, string text, string ink)
        {
            WithPanel(r =>
            {
                foreach (var (vm, width) in new[] { (Vm(turn, phase, over), 250f), (Vm(turn, phase, over, turn + 1), 370f) })
                {
                    Show(r, vm);
                    Assert.AreEqual(kind, r.Chip.Kind); Assert.AreEqual(text, r.ChipText.text); Assert.AreEqual(ink, Hex(r.ChipText.color));
                    // Plex Mono 15 px: harf 9 px + aralık 1,5 px, sonuncudan sonra da (ui7.js meas)
                    float w = text.Length * 10.5f + 44; var rt = r.Chip.rectTransform;
                    Assert.AreEqual(w, rt.sizeDelta.x, .1f, "çipin eni"); Assert.AreEqual(30f, rt.sizeDelta.y); Assert.AreEqual(width - 16 - w, rt.anchoredPosition.x, .1f); Assert.AreEqual(-14f, rt.anchoredPosition.y);
                }
            });
        }

        /// <summary>Bütün yazılar açık yazı malzemesinde; dolu hücrelerin koyu rakamı fontun kendi malzemesinde (Ek5-S115).</summary>
        [Test]
        public void Inks_PickTheirMaterial()
        {
            WithPanel(r =>
            {
                Show(r, Vm(2, events: 4)); var ink = RaidTheme.Active.steelText;
                foreach (var t in new[] { r.Label, r.Number, r.ChipText }.Concat(r.Digits.Take(8))) Assert.AreSame(ink.For(t.font, t.color), t.fontSharedMaterial, t.name + " " + t.text);
                Assert.AreSame(r.Number.font.material, r.Digits[1].fontSharedMaterial, "koyu rakam"); Assert.AreNotSame(r.Number.font.material, r.Number.fontSharedMaterial, "açık sayı");
                // Aynı hücre sonra açık renge döner
                Show(r, Vm(3, events: 4)); Assert.AreNotSame(r.Number.font.material, r.Digits[1].fontSharedMaterial, "geçmişe dönen rakam");
            });
        }

        /// <summary>İki dilde, her evrede ve uzun baskında taşma yok: sayı hücrelere, çip başlığa değmez; çipin yazısı çipin, rakam hücrenin içinde.
        /// Sayı hep tasarımın 34 px'inde.</summary>
        [Test]
        public void Texts_FitInBothLanguages()
        {
            WithPanel(r =>
            {
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(lang);
                    for (int turn = 1; turn <= 99; turn++)
                        foreach (var (phase, over) in new[] { ("player", false), ("enemy", false), ("lost", true) })
                            foreach (bool calendar in turn <= 92 ? new[] { false, true } : new[] { false }) // takvimin son hücresi turdan 7 sonrası
                            {
                                Show(r, calendar ? Vm(turn, phase, over, turn) : Vm(turn, phase, over)); string at = $"{lang} tur {turn} {phase}" + (calendar ? " takvimli: " : ": ");
                                float W(TMP_Text t) => t.GetPreferredValues(t.text).x;
                                Assert.AreEqual(34f, r.Number.fontSize, 1e-3f, at); Assert.LessOrEqual(20 + W(r.Number), 108 - 5, at + r.Number.text);
                                float left = r.Chip.rectTransform.anchoredPosition.x; Assert.LessOrEqual(20 + W(r.Label), left - 8, at + r.Label.text + " · " + r.ChipText.text);
                                Assert.LessOrEqual(32 + W(r.ChipText), r.Chip.rectTransform.sizeDelta.x - 8, at + r.ChipText.text);
                                if (calendar) for (int i = 0; i < 8; i++) Assert.LessOrEqual(W(r.Digits[i]), r.Cells[i].rectTransform.sizeDelta.x, at + r.Digits[i].text);
                            }
                }
            });
        }

        /// <summary>Kural turlarının çubuğu (ui7.js m.ev): turun kendisine bağlıdır, pencere kayınca onunla kayar. Hücrenin 3 px altında, iki yandan 2 px
        /// içeride, 3,5 px (şimdiki tur 5 px), geçmiş turda α ,4. Ek5-G7: rakam hep düz; tek harfli olay (savunmanın dalgası "D" / "W", Yalpa'nın oku) da
        /// yalnız çubuktur. Her tur işleyen kuralda (Robot kol) bütün turlar çubuklu.</summary>
        [Test]
        public void RuleTurns_AreBarred_ByTheirTurn_DigitsPlain()
        {
            WithPanel(r =>
            {
                int[] Marked() => Enumerable.Range(0, 8).Where(i => r.Marks[i].gameObject.activeSelf).Select(i => int.Parse(r.Digits[i].text)).ToArray();
                Show(r, Vm(4, events: new[] { 1, 2, 4, 6, 8, 10 }));
                CollectionAssert.AreEqual(new[] { 2, 4, 6, 8 }, Marked(), "pencere 2–9");
                foreach (int i in new[] { 0, 2, 4, 6 })
                {
                    var m = r.Marks[i]; Assert.AreEqual(new Vector2(2, -29), m.rectTransform.anchoredPosition); Assert.AreEqual(new Vector2(22, i == 2 ? 5 : 3.5f), m.rectTransform.sizeDelta);
                    Assert.AreEqual("9B6BE6", Hex(m.color)); Assert.AreEqual(i < 2 ? .4f : 1f, m.color.a, 1e-4f);
                }
                // İleri bir turda: mutlak tur
                Show(r, Vm(12, events: new[] { 4, 11, 12, 14, 16 })); CollectionAssert.AreEqual(new[] { 11, 12, 14, 16 }, Marked(), "pencere 10–17");
                Assert.AreEqual(5f, r.Marks[2].rectTransform.sizeDelta.y, "bu tur kalın"); Assert.AreEqual(.4f, r.Marks[1].color.a, 1e-4f, "geçmiş tur soluk");
                // Takvim pencereden kısaysa kalan turlar çubuksuz, rakamları yerinde
                var vm = Vm(12); vm.TurnEvents = new string[14]; vm.TurnEvents[13] = "→"; Show(r, vm); CollectionAssert.AreEqual(new[] { 13 }, Marked()); Assert.AreEqual("17", r.Digits[7].text);
                // Tek harfli olay: çubuk, rakam düz
                vm = Vm(2, events: 4); vm.TurnEvents[4] = "D"; Show(r, vm); CollectionAssert.AreEqual(new[] { 4 }, Marked(), "dalga turu çubuklu"); Assert.AreEqual("4", r.Digits[3].text);
                // Her tur işleyen kural (rules.kaynak.everyTurn): olay yazısı olmasa da sekiz turun hepsi
                vm = Vm(4); vm.TurnEvents = new string[11]; vm.RuleAlwaysOn = true; Show(r, vm);
                Assert.AreEqual(8, Marked().Length, "her tur çubuklu"); Assert.AreEqual(.4f, r.Marks[0].color.a, 1e-4f, "geçmiş tur soluk"); Assert.AreEqual(5f, r.Marks[2].rectTransform.sizeDelta.y, "bu tur kalın");
            });
        }
    }
}
