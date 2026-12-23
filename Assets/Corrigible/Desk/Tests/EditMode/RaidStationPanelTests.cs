using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
    /// TELSİZ İSTASYONLARI paneli (<see cref="RaidStationPanelView"/>, RaidHud.prefab › Station panel; 20 Aralık 2026): istasyon başına simge ve can
    /// kareleri, sağ üstte ayakta kalanların sayısı. Tasarımda yoktur; yeri ve ölçüleri raid_tokens <c>hud.ek5.station</c>'ın değerleriyle elle
    /// yazılıdır. HUD'un öbür panelleriyle birlikte yeri <see cref="RaidHudEk5LayoutTests"/>'te. Sahnesiz.
    /// </summary>
    public sealed class RaidStationPanelTests
    {
        const string Alive = "3DD68C", Lost = "EF4B3C";

        sealed class Rig
        {
            public RaidPanelsRig Panels; public RaidStationPanelView View; public SteelPanelGraphic Panel; public TMP_Text Label, Count; public Image[] Icons; public SteelPartGraphic[] Pips;

            public Rig(RaidPanelsRig r)
            {
                Panels = r; View = PersonCardProbe.Get<RaidStationPanelView>(r.Hud, "stationPanel"); Assert.IsNotNull(View, "RaidHud.prefab › stationPanel");
                Panel = PersonCardProbe.Get<SteelPanelGraphic>(View, "panel"); Label = PersonCardProbe.Get<TMP_Text>(View, "label"); Count = PersonCardProbe.Get<TMP_Text>(View, "count");
                Icons = PersonCardProbe.All<Image>(View, "icons").ToArray(); Pips = PersonCardProbe.All<SteelPartGraphic>(View, "pips").ToArray();
            }

            public Rect Box(Component c) => Panels.Box(c);
            /// <summary>Yazının çizildiği kutu: tabanından yukarı puntosu kadar, eni yazının kendi eni.</summary>
            public Rect Ink(TMP_Text t) { var at = Panels.Point(t.transform.position); return new Rect(at.x, at.y - t.fontSize, t.GetPreferredValues(t.text).x, t.fontSize); }
            /// <summary>İstasyonun açık can kareleri.</summary>
            public Part[] Life(int station) { int each = Pips.Length / Icons.Length; return Pips.Skip(station * each).Take(each).Where(p => p.gameObject.activeSelf).Select(p => p.Kind).ToArray(); }
            public void Show(params RaidStationModel[] stations) { var vm = RaidPanelsRig.Vm(); vm.Stations = stations; Panels.Hud.Render(vm); }
        }

        static RaidStationModel[] Of(int max, params int[] hp) => hp.Select((h, i) => new RaidStationModel { Hp = h, Max = max, Cell = "B" + (2 + i) }).ToArray();

        static void With(Action<Rig> body) => RaidPanelsRig.With(r => body(new Rig(r)));

        static Part[] Life(int hp, int max) => Enumerable.Range(0, max).Select(i => i < hp ? Part.Pip : Part.PipLost).ToArray();

        /// <summary>Panel TUR panelinin altında, üst ortanın solunda; yazıları tabanından yerleşik, tıklamayı yalnız çeliği keser.</summary>
        [Test]
        public void Prefab_SitsUnderTheTurnPanel()
        {
            var hud = AssetDatabase.LoadAssetAtPath<GameObject>(RaidPanelsRig.HudPrefab);
            With(r =>
            {
                Assert.AreSame(hud.transform, hud.GetComponentInChildren<RaidStationPanelView>(true).transform.parent, "köşelerin solan grubunda değil");
                r.Show(Of(3, 3, 3, 3));
                var turn = r.Box(PersonCardProbe.Get<SteelPanelGraphic>(PersonCardProbe.Get<RaidTurnPanelView>(r.Panels.Hud, "turnPanel"), "panel")); var box = r.Box(r.Panel);
                Assert.AreEqual(turn.xMin, box.xMin, .05f, "TUR ile aynı sol kenar"); Assert.AreEqual(8f, box.yMin - turn.yMax, .05f, "TUR'un 8 px altında");
                Assert.AreEqual((16f, 140f, 82f), (Mathf.Round(box.x), Mathf.Round(box.y), Mathf.Round(box.height)));
                foreach (var text in new[] { r.Label, r.Count })
                {
                    Assert.AreSame(DeskTheme.Active.Font(DeskFont.PlexMonoSemiBold), text.font, text.name); Assert.AreEqual(14f, text.fontSize, 1e-3f, text.name);
                    Assert.AreEqual(VerticalAlignmentOptions.Baseline, text.verticalAlignment, text.name); Assert.IsFalse(text.enableAutoSizing, text.name); Assert.AreEqual(TextWrappingModes.NoWrap, text.textWrappingMode, text.name);
                    Assert.AreEqual(box.y + 30, r.Panels.Point(text.transform.position).y, .05f, text.name + " tabanı");
                }
                CollectionAssert.AreEqual(new Graphic[] { r.Panel }, r.View.GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget).ToArray(), "tıklamayı yalnız panel keser");
                Assert.IsEmpty(r.View.GetComponentsInChildren<LayoutGroup>(true));
                Assert.AreEqual(3, r.Icons.Length); Assert.GreaterOrEqual(r.Pips.Length / r.Icons.Length, 5, "Siper'in eki ve hurda payıyla en çok can");
            });
        }

        /// <summary>İstasyonu olmayan tahtada (örnek tahta) panel yok; istasyon gelince açılır.</summary>
        [Test]
        public void NoStations_NoPanel()
        {
            With(r =>
            {
                r.Show(); Assert.IsFalse(r.View.gameObject.activeSelf, "boş liste");
                var vm = RaidPanelsRig.Vm(); vm.Stations = null; r.Panels.Hud.Render(vm); Assert.IsFalse(r.View.gameObject.activeSelf, "liste yok");
                r.Show(Of(3, 3, 3, 3)); Assert.IsTrue(r.View.gameObject.activeSelf);
                r.Show(); Assert.IsFalse(r.View.gameObject.activeSelf, "yeniden kapanır");
            });
        }

        /// <summary>Sayı ayakta kalan / hepsi; tek istasyon kalınca kırmızı. Yıkılanın simgesi soluk, can karelerinin hepsi boş; hasar alanınki kısmen.</summary>
        [Test]
        public void Stations_ShowTheirHealthAndTheStandingCount()
        {
            With(r =>
            {
                string off = RaidPanelsRig.Hex(RaidTheme.Active.Get("hud.ek5.ink.off"));
                foreach (var (hp, count, ink) in new[] { (new[] { 3, 3, 3 }, "3/3", RaidPanelsRig.Ink), (new[] { 3, 1, 2 }, "3/3", RaidPanelsRig.Ink), (new[] { 3, 0, 2 }, "2/3", RaidPanelsRig.Ink), (new[] { 0, 0, 1 }, "1/3", Lost), (new[] { 0, 0, 0 }, "0/3", Lost) })
                {
                    r.Show(Of(3, hp)); string at = string.Join(",", hp) + ": ";
                    Assert.AreEqual(count, r.Count.text, at); Assert.AreEqual(ink, RaidPanelsRig.Hex(r.Count.color), at + "sayının rengi"); Assert.AreEqual(RaidPanelsRig.Mute, RaidPanelsRig.Hex(r.Label.color), at + "başlık");
                    for (int i = 0; i < 3; i++)
                    {
                        Assert.IsTrue(r.Icons[i].gameObject.activeSelf); Assert.AreEqual(hp[i] > 0 ? Alive : off, RaidPanelsRig.Hex(r.Icons[i].color), at + "simge " + (i + 1));
                        CollectionAssert.AreEqual(Life(hp[i], 3), r.Life(i), at + "kareler " + (i + 1));
                    }
                    Assert.AreSame(RaidTheme.Active.steelText.For(r.Count.font, r.Count.color), r.Count.fontSharedMaterial, at + "yazı malzemesi");
                }
                // Azalan istasyon sayısı (üçten az): fazlası gizlenir, kareleri de
                r.Show(Of(3, 3, 2)); Assert.AreEqual("2/2", r.Count.text); Assert.IsFalse(r.Icons[2].gameObject.activeSelf); Assert.IsEmpty(r.Life(2));
            });
        }

        /// <summary>Üç canda panel 283 px; Siper'le canı artan istasyonda genişler. Simge ve kareler hep panelin içinde, istasyonlar birbirine değmez.</summary>
        [TestCase(3, 283f)]
        [TestCase(4, 325f)]
        [TestCase(5, 367f)]
        public void Panel_WidensWithTheHealth_EverythingStaysInside(int max, float width)
        {
            With(r =>
            {
                r.Show(Of(max, max, max - 1, 0)); var box = r.Box(r.Panel);
                Assert.AreEqual(width, box.width, .05f, "panelin eni");
                float last = box.xMin;
                for (int i = 0; i < 3; i++)
                {
                    var parts = new List<Rect> { r.Box(r.Icons[i]) }; parts.AddRange(r.Pips.Skip(i * r.Pips.Length / 3).Take(r.Pips.Length / 3).Where(p => p.gameObject.activeSelf).Select(p => r.Box(p)));
                    Assert.AreEqual(1 + max, parts.Count, "simge ve " + max + " kare");
                    foreach (var p in parts) { Assert.Greater(p.xMin, last, "istasyon " + (i + 1) + " sırası"); last = p.xMax; Assert.LessOrEqual(p.xMax, box.xMax - 8, "panelin içinde"); Assert.GreaterOrEqual(p.yMin, box.yMin + 30, "başlığın altında"); Assert.LessOrEqual(p.yMax, box.yMax - 8); }
                }
                Assert.AreEqual(box.xMax - 20, r.Ink(r.Count).xMax, .6f, "sayı sağ kenardan 20 px içeride");
                // ikon_telsiz 20 × 20, eski 26 px simgenin ortasında: istasyonun yerinden 33 px sağda, panelin üstünden 55 px aşağıda (SonSalter_TelsizIstasyonu PROMPT §3)
                var icon = r.Box(r.Icons[0]);
                Assert.AreEqual((20f, 20f), (icon.width, icon.height), "simge 20 px");
                Assert.AreEqual(box.xMin + 33, icon.center.x, .05f, "simgenin ortası"); Assert.AreEqual(box.yMin + 55, icon.center.y, .05f, "simgenin ortası");
                foreach (var i in r.Icons) Assert.AreEqual("Assets/Corrigible/Desk/Art/Rev6/TelsizIstasyonu/ikon_telsiz.png", UnityEditor.AssetDatabase.GetAssetPath(i.sprite), "ikon_telsiz");
            });
        }

        /// <summary>İki dilde, her sayıda başlık ve sayı çakışmaz, panelin içinde kalır.</summary>
        [Test]
        public void Title_AndCount_FitInBothLanguages([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            With(r =>
            {
                DeskLoc.Instance.SetLanguage(lang);
                foreach (int max in new[] { 3, 4 })
                    for (int standing = 0; standing <= 3; standing++)
                    {
                        r.Show(Of(max, Enumerable.Range(0, 3).Select(i => i < standing ? max : 0).ToArray())); string at = lang + " " + max + " can, " + standing + " ayakta: ";
                        Rect box = r.Box(r.Panel), label = r.Ink(r.Label), count = r.Ink(r.Count);
                        Assert.AreEqual(Loc.T("TELSİZ İSTASYONLARI"), r.Label.text); Assert.AreEqual(box.xMin + 20, label.xMin, .05f, at + "başlığın solu");
                        Assert.GreaterOrEqual(count.xMin - label.xMax, 8f, at + r.Label.text + " · " + r.Count.text); Assert.LessOrEqual(count.xMax, box.xMax - 8, at);
                    }
            });
        }

        /// <summary>Panel ekranın solundaki öbür panellere değmez: takvimli TUR, on satırlı kişi kartı.</summary>
        [Test]
        public void Panel_TouchesNoOtherLeftPanel()
        {
            With(r =>
            {
                var vm = RaidPanelsRig.Vm(); vm.Stations = Of(5, 5, 5, 5); vm.Turn = 12; vm.TurnEvents = new string[20]; vm.TurnEventColor = Color.white;
                vm.UnitCard = vm.Team[0]; vm.UnitRows = Enumerable.Range(1, 10).Select(i => new RaidCardRow { Text = "satır " + i }).ToArray(); r.Panels.Hud.Render(vm);
                var box = r.Box(r.Panel); var others = new List<(string name, Rect at)>
                {
                    ("TUR", r.Box(PersonCardProbe.Get<SteelPanelGraphic>(PersonCardProbe.Get<RaidTurnPanelView>(r.Panels.Hud, "turnPanel"), "panel"))),
                    ("kişi kartı", r.Box(PersonCardProbe.Card(r.Panels.Hud))),
                };
                foreach (var (name, at) in others) Assert.IsFalse(box.Overlaps(at), name + " " + at + " istasyon paneline değiyor " + box);
            });
        }
    }
}
