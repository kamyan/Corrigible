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
    /// Ek5-E3 · TUR paneli (<see cref="RaidTurnPanelView"/>, RaidHud.prefab › Turn panel; PROMPT_rev6_ek5.md §3.7). Beklenen yerler, durumlar ve
    /// renkler tasarımın çiziminden (<c>kaynak/three/b7/ui7.js</c>) ve kartların durumlarından (<c>states7.js</c> R01–R10) elle yazılıdır. Parçaların
    /// çizimi <see cref="SteelPanelGraphicTests"/>'te, savunmanın dalga işareti <see cref="FacilityDefenseSceneTests"/>'te. Sahnesiz.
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

        static RaidViewModel Vm(int turn, int turns, string phase = "player", bool over = false) =>
            new RaidViewModel { Turn = turn, Turns = turns, Phase = phase, LastTurn = turn >= turns, Finished = over };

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
            // En çok tur: hedef odası + Eşik (saldırı) + Açık hat (kaçış); savunma
            var b = new Balance();
            Assert.GreaterOrEqual(r.Cells.Length, Mathf.Max(b.facilityTargetTurns + b.facilityThresholdTurns + b.facilityOpenLineTurns, b.facilityDefenseTurns), "en uzun baskının her turu");
            // Eski kayıt kendi dengesiyle oynanır: saldırı odası 10 tur (Ek5-S78'den önce)
            Assert.GreaterOrEqual(r.Cells.Length, 10 + b.facilityThresholdTurns + b.facilityOpenLineTurns, "eski kaydın en uzun baskını");
            Assert.AreEqual(r.Cells.Length, r.Digits.Length); Assert.AreEqual(r.Cells.Length, r.Marks.Length);
            Assert.IsFalse(r.Marks.Any(m => m.gameObject.activeSelf), "kural çubuğu verisi gelene dek kapalı");
        }

        /// <summary>Kartların hücreleri: g geçmiş, ş şimdiki, S son tur dolu, i ilerideki, k son iki (kesik). En = max(250; 108 + N · adım + 14).</summary>
        [TestCase("R01", 1, 8, "player", false, "şiiiiikk", 370f)]
        [TestCase("R04", 2, 8, "enemy", false, "gşiiiikk", 370f)]
        [TestCase("R06", 5, 8, "player", false, "ggggşikk", 370f)]
        [TestCase("R08", 8, 8, "player", false, "gggggggS", 370f)]
        [TestCase("R09", 8, 8, "won", true, "gggggggş", 370f)]
        [TestCase("süre doldu: Core 9. turda", 9, 8, "lost", true, "gggggggş", 370f)]
        [TestCase("süre doldu, sonuç kartı gelmeden", 9, 8, "lost", false, "gggggggş", 370f)]
        [TestCase("R10", 4, 10, "player", false, "gggşiiiikk", 382f)]
        [TestCase("son turun makineleri", 8, 8, "enemy", false, "gggggggS", 370f)]
        [TestCase("son iki turdan ilki", 7, 8, "player", false, "ggggggşk", 370f)]
        [TestCase("kısa oda", 2, 4, "player", false, "gşkk", 250f)]
        [TestCase("kısa nöbet (Ek5-S78: 8 − 1)", 1, 7, "player", false, "şiiiikk", 339f)]
        [TestCase("Eşik ya da Açık hat (8 + 1)", 8, 9, "player", false, "gggggggşk", 356f)]
        [TestCase("Eşik ve Açık hat (8 + 1 + 1)", 9, 10, "player", false, "ggggggggşk", 382f)]
        [TestCase("eski kayıt, Eşik ve Açık hat (10 + 1 + 1)", 10, 12, "player", false, "gggggggggşkk", 434f)]
        public void Cells_FollowTheTurn(string card, int turn, int turns, string phase, bool over, string want, float width)
        {
            WithPanel(r =>
            {
                r.View.Render(Vm(turn, turns, phase, over));
                float step = turns > 8 ? 26 : 31, size = step - 5;
                Assert.AreEqual(new Vector2(width, 116), r.Panel.rectTransform.sizeDelta); Assert.AreEqual(new Vector2(turns * step - 5, size), r.Row.sizeDelta, "hücre sırası");
                var kinds = new Dictionary<char, (Part kind, string ink)>
                {
                    ['g'] = (Part.CellPast, "5D676C"), ['ş'] = (Part.CellCurrent, "14181A"), ['S'] = (Part.CellCurrentLast, "FFFFFF"), ['i'] = (Part.CellNext, "6FA6FF"), ['k'] = (Part.CellLast, "EF4B3C"),
                };
                for (int i = 0; i < r.Cells.Length; i++)
                {
                    string at = card + " · tur " + (i + 1);
                    Assert.AreEqual(i < turns, r.Cells[i].gameObject.activeSelf, at); if (i >= turns) continue;
                    var c = r.Cells[i].rectTransform; Assert.AreEqual(new Vector2(i * step, 0), c.anchoredPosition, at); Assert.AreEqual(new Vector2(size, size), c.sizeDelta, at);
                    Assert.AreEqual(kinds[want[i]].kind, r.Cells[i].Kind, at); Assert.AreEqual(kinds[want[i]].ink, Hex(r.Digits[i].color), at + " rakamı"); Assert.AreEqual((i + 1).ToString(), r.Digits[i].text);
                    // Taban: ortadan 5 px aşağıda, tam pikselde (26 → 18; 21 → 15,5 → 16)
                    Assert.AreEqual(new Vector2(0, size > 21 ? -18 : -16), r.Digits[i].rectTransform.anchoredPosition, at + " tabanı");
                }
                Assert.AreEqual(Mathf.Min(turn, turns) + "/" + turns, r.Number.text); Assert.AreEqual("E9EDEB", Hex(r.Number.color)); Assert.AreEqual("8A959A", Hex(r.Label.color));
            });
        }

        /// <summary>Evre çipi: kimin oynadığı; makine evresi son turda da MAKİNELER yazar. Evre bitince BASKIN BİTTİ, sonuç kartı gelmeden de
        /// (SIRA SENDE'ye ya da SON TUR'a dönmez). Sağ kenardan 16, üstten 14 px; eni yazı + 44.</summary>
        [TestCase(1, "player", false, Part.ChipYours, "SIRA SENDE", "3DD68C")]
        [TestCase(2, "enemy", false, Part.ChipMachines, "MAKİNELER", "EF4B3C")]
        [TestCase(8, "player", false, Part.ChipLast, "SON TUR", "EF4B3C")]
        [TestCase(8, "enemy", false, Part.ChipMachines, "MAKİNELER", "EF4B3C")]
        [TestCase(8, "lost", true, Part.ChipOver, "BASKIN BİTTİ", "AEB8BC")]
        [TestCase(3, "won", true, Part.ChipOver, "BASKIN BİTTİ", "AEB8BC")]
        [TestCase(9, "lost", false, Part.ChipOver, "BASKIN BİTTİ", "AEB8BC")]
        [TestCase(3, "lost", false, Part.ChipOver, "BASKIN BİTTİ", "AEB8BC")]
        [TestCase(3, "won", false, Part.ChipOver, "BASKIN BİTTİ", "AEB8BC")]
        public void Chip_SaysWhoPlays(int turn, string phase, bool over, Part kind, string text, string ink)
        {
            WithPanel(r =>
            {
                r.View.Render(Vm(turn, 8, phase, over));
                Assert.AreEqual(kind, r.Chip.Kind); Assert.AreEqual(text, r.ChipText.text); Assert.AreEqual(ink, Hex(r.ChipText.color));
                // Plex Mono 15 px: harf 9 px + aralık 1,5 px, sonuncudan sonra da (ui7.js meas)
                float w = text.Length * 10.5f + 44; var rt = r.Chip.rectTransform;
                Assert.AreEqual(w, rt.sizeDelta.x, .1f, "çipin eni"); Assert.AreEqual(30f, rt.sizeDelta.y); Assert.AreEqual(370 - 16 - w, rt.anchoredPosition.x, .1f); Assert.AreEqual(-14f, rt.anchoredPosition.y);
            });
        }

        /// <summary>Bütün yazılar açık yazı malzemesinde; dolu hücrelerin koyu rakamı fontun kendi malzemesinde (Ek5-S115).</summary>
        [Test]
        public void Inks_PickTheirMaterial()
        {
            WithPanel(r =>
            {
                r.View.Render(Vm(3, 8)); var ink = RaidTheme.Active.steelText;
                foreach (var t in new[] { r.Label, r.Number, r.ChipText }.Concat(r.Digits.Take(8))) Assert.AreSame(ink.For(t.font, t.color), t.fontSharedMaterial, t.name + " " + t.text);
                Assert.AreSame(r.Number.font.material, r.Digits[2].fontSharedMaterial, "koyu rakam"); Assert.AreNotSame(r.Number.font.material, r.Number.fontSharedMaterial, "açık sayı");
                // Aynı hücre sonra açık renge döner
                r.View.Render(Vm(4, 8)); Assert.AreNotSame(r.Number.font.material, r.Digits[2].fontSharedMaterial, "geçmişe dönen rakam");
            });
        }

        /// <summary>İki dilde, her evrede ve en uzun baskında taşma yok: sayı hücrelere, çip başlığa değmez; çipin yazısı çipin, rakam hücrenin içinde.
        /// Tasarımın 34 px'i 102 px'lik “10/10”a yetmez: yalnız o sayı küçülür.</summary>
        [Test]
        public void Texts_FitInBothLanguages()
        {
            WithPanel(r =>
            {
                var small = new HashSet<string>(); int n = 0;
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(lang);
                    for (int turns = 4; turns <= r.Cells.Length; turns++)
                        for (int turn = 1; turn <= turns; turn++)
                            foreach (var (phase, over) in new[] { ("player", false), ("enemy", false), ("lost", true) })
                            {
                                r.View.Render(Vm(turn, turns, phase, over)); string at = $"{lang} {turn}/{turns} {phase}: "; n++;
                                float W(TMP_Text t) => t.GetPreferredValues(t.text).x;
                                Assert.LessOrEqual(20 + W(r.Number), 108 - 5, at + r.Number.text); if (r.Number.fontSize < 34) { small.Add(turn + "/" + turns); Assert.GreaterOrEqual(r.Number.fontSize, 24, at); }
                                float left = r.Chip.rectTransform.anchoredPosition.x; Assert.LessOrEqual(20 + W(r.Label), left - 8, at + r.Label.text + " · " + r.ChipText.text);
                                Assert.LessOrEqual(32 + W(r.ChipText), r.Chip.rectTransform.sizeDelta.x - 8, at + r.ChipText.text);
                                for (int i = 0; i < turns; i++) Assert.LessOrEqual(W(r.Digits[i]), r.Cells[i].rectTransform.sizeDelta.x, at + r.Digits[i].text);
                            }
                }
                CollectionAssert.AreEquivalent(new[] { "10/10", "10/11", "11/11", "10/12", "11/12", "12/12" }, small, "yalnız iki haneli tur küçülür (" + n + " hâl)");
            });
        }

        /// <summary>Kural turlarının çubuğu (ui7.js m.ev; A1'in #9B6BE6'sı): renk verilmemişken yok. Verilince hücrenin 3 px altında, iki yandan
        /// 2 px içeride, 3,5 px (şimdiki tur 5 px), geçmiş turda α ,4. Ek5-G7: rakam hep düz (alt çizgi ve tek harfli olayın küçük harfi, savunmanın
        /// "D" / "W"'si ve Yalpa'nın oku, kalktı); her tur işleyen kuralda (Robot kol) bütün turlar çubuklu.</summary>
        [Test]
        public void RuleTurns_AreBarred_DigitsPlain()
        {
            WithPanel(r =>
            {
                var vm = Vm(4, 8); vm.TurnEvents = new string[9]; foreach (int t in new[] { 2, 4, 6, 8 }) vm.TurnEvents[t] = "olay";
                r.View.Render(vm);
                Assert.IsFalse(r.Marks.Any(m => m.gameObject.activeSelf), "rengi yokken çubuk yok"); Assert.AreEqual("6", r.Digits[5].text, "rakam altı çizilmez"); Assert.AreEqual("5", r.Digits[4].text);
                r.View.MarkColor = new Color32(0x9B, 0x6B, 0xE6, 255); r.View.Render(vm);
                Assert.AreEqual("6", r.Digits[5].text, "çubuk varken altı çizilmez");
                for (int i = 0; i < 8; i++)
                {
                    var m = r.Marks[i]; Assert.AreEqual(i % 2 == 1, m.gameObject.activeSelf, "tur " + (i + 1)); if (!m.gameObject.activeSelf) continue;
                    Assert.AreEqual(new Vector2(2, -29), m.rectTransform.anchoredPosition); Assert.AreEqual(new Vector2(22, i == 3 ? 5 : 3.5f), m.rectTransform.sizeDelta);
                    Assert.AreEqual("9B6BE6", Hex(m.color)); Assert.AreEqual(i < 3 ? .4f : 1f, m.color.a, 1e-4f);
                }
                // Tek harfli olay (savunmanın dalgası "D" / "W", Yalpa'nın "←" / "→"): çubuk, rakam düz
                vm.TurnEvents = new string[9]; vm.TurnEvents[2] = "D"; vm.TurnEvents[6] = "→"; r.View.Render(vm);
                Assert.AreEqual("2", r.Digits[1].text); Assert.AreEqual("6", r.Digits[5].text);
                CollectionAssert.AreEqual(new[] { 1, 5 }, Enumerable.Range(0, 8).Where(i => r.Marks[i].gameObject.activeSelf), "dalga ve yatış turu çubuklu");
                // Her tur işleyen kural (rules.kaynak.everyTurn; tasarımın A12'si): olay yazısı olmasa da sekiz turun hepsi
                vm.TurnEvents = new string[9]; vm.RuleAlwaysOn = true; r.View.Render(vm);
                Assert.IsTrue(r.Marks.Take(8).All(m => m.gameObject.activeSelf), "her tur çubuklu");
                Assert.AreEqual(.4f, r.Marks[0].color.a, 1e-4f, "geçmiş tur soluk"); Assert.AreEqual(5f, r.Marks[3].rectTransform.sizeDelta.y, "bu tur kalın");
                vm.RuleAlwaysOn = false;
                r.View.MarkColor = null; r.View.Render(vm); Assert.IsFalse(r.Marks.Any(m => m.gameObject.activeSelf), "renk kalkınca çubuk da");
            });
        }
    }
}
