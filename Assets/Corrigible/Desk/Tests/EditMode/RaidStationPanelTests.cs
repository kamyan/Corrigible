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
using Part = Corrigible.Desk.SteelPartGraphic.PartKind;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Telsiz istasyonları paneli (<see cref="RaidStationPanelView"/>, RaidHud.prefab › Station panel; SonSalter_BaskinYenileme PROMPT §5): istasyon başına
    /// simge ve can kareleri, yazı yok; vurulanın arkası 0,6 sn kırmızı. Beklenen ölçü ve renkler <c>veri/hud_olculer.json</c> › istasyon'dan elle yazılıdır.
    /// HUD'un öbür panelleriyle birlikte yeri <see cref="RaidHudEk5LayoutTests"/>'te. Sahnesiz.
    /// </summary>
    public sealed class RaidStationPanelTests
    {
        /// <summary>Ekip; yıkılan simge (#FF5C4A %55) ve vuruş ışığı (#FF5C4A %28), ikisi de panelin (#141A1C) üstünde karışmış.</summary>
        const string Alive = "87E7AB", Broken = "953E35", Hit = "562C29";

        sealed class Rig
        {
            public RaidPanelsRig Panels; public RaidStationPanelView View; public SteelPanelGraphic Panel; public SteelPlateGraphic[] Plates; public Image[] Icons; public SteelPartGraphic[] Pips;

            public Rig(RaidPanelsRig r)
            {
                Panels = r; View = PersonCardProbe.Get<RaidStationPanelView>(r.Hud, "stationPanel"); Panel = PersonCardProbe.Get<SteelPanelGraphic>(View, "panel");
                Plates = PersonCardProbe.All<SteelPlateGraphic>(View, "plates"); Icons = PersonCardProbe.All<Image>(View, "icons"); Pips = PersonCardProbe.All<SteelPartGraphic>(View, "pips");
            }

            public Rect Box(Component c) => Panels.Box(c);
            /// <summary>İstasyonun açık can kareleri.</summary>
            public SteelPartGraphic[] Squares(int station) { int each = Pips.Length / Icons.Length; return Pips.Skip(station * each).Take(each).Where(p => p.gameObject.activeSelf).ToArray(); }
            public Part[] Life(int station) => Squares(station).Select(p => p.Kind).ToArray();
            /// <summary>Arkası yanan istasyonlar.</summary>
            public int[] Lit() => Enumerable.Range(0, Plates.Length).Where(i => Plates[i].Fill.a > 0).ToArray();
            public void Show(params RaidStationModel[] stations) { var vm = RaidPanelsRig.Vm(); vm.Stations = stations; Panels.Hud.Render(vm); }
        }

        static RaidStationModel[] Of(int max, params int[] hp) => hp.Select((h, i) => new RaidStationModel { Hp = h, Max = max, Cell = "B" + (2 + i) }).ToArray();

        static void With(Action<Rig> body) => RaidPanelsRig.With(r => body(new Rig(r)));

        static Part[] Life(int hp, int max) => Enumerable.Range(0, max).Select(i => i < hp ? Part.Pip : Part.PipLost).ToArray();

        /// <summary>Karışmış renk: her kanalda bir birim yuvarlama payı.</summary>
        static void Near(string hex, Color got, string what)
        {
            Assert.IsTrue(ColorUtility.TryParseHtmlString("#" + hex, out var want)); string say = what + ": beklenen " + hex + ", bulunan " + RaidPanelsRig.Hex(got);
            Assert.AreEqual(want.r, got.r, 1.5f / 255, say); Assert.AreEqual(want.g, got.g, 1.5f / 255, say); Assert.AreEqual(want.b, got.b, 1.5f / 255, say); Assert.AreEqual(1, got.a, 1e-4f, what + ": opak");
        }

        /// <summary>Panel (16; 136), 420 × 70, TUR panelinin 8 px altında, solunda ekibin çizgisi; yazı yok. Baskın bitince solan köşelerin dışında, tıklamayı
        /// yalnız panelin kutusu keser, yerleşim bileşeni yok.</summary>
        [Test]
        public void Prefab_SitsUnderTheTurnPanel()
        {
            With(r =>
            {
                Assert.AreSame(r.Panels.Hud.transform, r.View.transform.parent, "köşelerin solan grubunda değil");
                r.Show(Of(3, 3, 3, 3));
                var turn = r.Box(PersonCardProbe.Get<SteelPanelGraphic>(PersonCardProbe.Get<RaidTurnPanelView>(r.Panels.Hud, "turnPanel"), "panel")); var box = r.Box(r.Panel);
                r.Panels.At(r.Panel, 16, 136, 420, 70);
                Assert.AreEqual(turn.xMin, box.xMin, .05f, "TUR ile aynı sol kenar"); Assert.AreEqual(turn.width, box.width, .05f, "TUR ile aynı en"); Assert.AreEqual(8f, box.yMin - turn.yMax, .05f, "TUR'un 8 px altında");
                Assert.AreEqual(SteelPanelGraphic.StripKind.Team, r.Panel.Strip); Assert.AreEqual(Alive, RaidPanelsRig.Hex(r.Panel.Line(RaidTheme.Active)), "ekibin çizgisi");
                Assert.IsEmpty(r.View.GetComponentsInChildren<TMP_Text>(true), "yazı yok");
                CollectionAssert.AreEqual(new Graphic[] { r.Panel }, r.View.GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget).ToArray(), "tıklamayı yalnız panel keser");
                Assert.IsEmpty(r.View.GetComponentsInChildren<LayoutGroup>(true));
                Assert.AreEqual((3, 3), (r.Icons.Length, r.Plates.Length)); Assert.GreaterOrEqual(r.Pips.Length / r.Icons.Length, 5, "Siper'in eki ve hurda payıyla en çok can");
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

        /// <summary>Kaçının ayakta kaldığını simgeler söyler: ayaktaki yeşil, yıkılan soluk kırmızı ve can karelerinin hepsi boş; hasar alanınki kısmen.</summary>
        [Test]
        public void Stations_ShowTheirHealth_AndWhichStillStand()
        {
            With(r =>
            {
                foreach (var hp in new[] { new[] { 3, 3, 3 }, new[] { 3, 1, 2 }, new[] { 3, 0, 2 }, new[] { 0, 0, 1 }, new[] { 0, 0, 0 } })
                {
                    r.Show(Of(3, hp)); string at = string.Join(",", hp) + ": ";
                    for (int i = 0; i < 3; i++)
                    {
                        Assert.IsTrue(r.Icons[i].gameObject.activeSelf); Near(hp[i] > 0 ? Alive : Broken, r.Icons[i].color, at + "simge " + (i + 1));
                        CollectionAssert.AreEqual(Life(hp[i], 3), r.Life(i), at + "kareler " + (i + 1));
                    }
                }
                // Azalan istasyon sayısı (üçten az): fazlası gizlenir, tabağı ve kareleri de
                r.Show(Of(3, 3, 2)); Assert.IsTrue(r.Icons[1].gameObject.activeSelf); Assert.IsFalse(r.Icons[2].gameObject.activeSelf); Assert.IsFalse(r.Plates[2].gameObject.activeSelf); Assert.IsEmpty(r.Life(2));
            });
        }

        /// <summary>Canı düşen istasyonun arkası kırmızı yanar ve 0,6 saniyede söner; yıkan vuruşta da. Paneli ilk açan, geri alan ve yeni tahtayı gösteren çizimde yanmaz.</summary>
        [Test]
        public void StruckStation_GlowsRed_ForSixTenths()
        {
            With(r =>
            {
                r.Show(Of(3, 3, 2, 1)); Assert.IsEmpty(r.Lit(), "ilk çizimde yaralı istasyon yanmaz");
                r.Show(Of(3, 3, 1, 1)); CollectionAssert.AreEqual(new[] { 1 }, r.Lit(), "yalnız vurulan"); Assert.AreEqual(1f, r.View.Flash(1)); Near(Hit, r.Plates[1].Fill, "vuruş ışığı");

                var update = typeof(RaidStationPanelView).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic); Assert.IsNotNull(update);
                update.Invoke(r.View, null); float left = Mathf.Max(0, 1 - Time.unscaledDeltaTime / .6f); Assert.AreEqual(left, r.View.Flash(1), 1e-4f, "0,6 saniyede söner");
                r.Show(Of(3, 3, 1, 1)); Assert.AreEqual(left, r.View.Flash(1), 1e-4f, "aynı can yeniden çizilince baştan yanmaz");

                r.Show(Of(3, 3, 2, 1)); Assert.IsEmpty(r.Lit(), "geri alınınca söner"); Assert.AreEqual(0f, r.View.Flash(1));
                r.Show(Of(3, 3, 2, 0)); CollectionAssert.AreEqual(new[] { 2 }, r.Lit(), "yıkan vuruş"); Near(Broken, r.Icons[2].color, "yıkılanın simgesi");

                // Yeni tahta: telsiz dizisi yenidir
                var vm = RaidPanelsRig.Vm(); vm.Stations = Of(3, 1, 1, 1); vm.Radio = new List<RadioLine>(); r.View.Render(vm); Assert.IsEmpty(r.Lit(), "yeni tahtada yanmaz");
            });
        }

        /// <summary>Üç canda panel 420 px; Siper'le canı artan istasyonda genişler. İstasyonlar eşit aralıklı: simge 23 px'ten başlar 40 px, kareler ondan 9 px
        /// sonra 17 px ve 5 px arayla, sonuncusu sağ kenardan 16 px içeride; ışık istasyonun 6 px dışına taşar, komşusuna değmez.</summary>
        [TestCase(3, 420f)]
        [TestCase(4, 485f)]
        [TestCase(5, 551f)]
        public void Panel_WidensWithTheHealth_EverythingStaysInside(int max, float width)
        {
            With(r =>
            {
                r.Show(Of(max, max, max - 1, 0)); var box = r.Box(r.Panel);
                Assert.AreEqual(width, box.width, .05f, "panelin eni"); Assert.AreEqual(70, box.height, .05f);
                float each = 40 + 9 + max * 22 - 5, step = (width - 23 - 16 - each) / 2, last = box.xMin + 5;
                for (int i = 0; i < 3; i++)
                {
                    string at = "istasyon " + (i + 1); float x = box.xMin + 23 + i * step;
                    r.Panels.At(r.Icons[i], x, box.yMin + 15, 40, 40); r.Panels.At(r.Plates[i], x - 6, box.yMin + 9, each + 12, 52);
                    var squares = r.Squares(i); Assert.AreEqual(max, squares.Length, at);
                    for (int k = 0; k < max; k++) r.Panels.At(squares[k], x + 49 + k * 22, box.yMin + 26, 17, 17);
                    var plate = r.Box(r.Plates[i]); Assert.Greater(plate.xMin, last, at + " öncekine değmez"); last = plate.xMax;
                    Assert.AreEqual("Assets/Corrigible/Desk/Art/Rev6/BaskinYenileme/Simge/istasyon.png", AssetDatabase.GetAssetPath(r.Icons[i].sprite), at + " simgesi");
                }
                Assert.Less(last, box.xMax, "ışık panelin içinde"); Assert.AreEqual(box.xMax - 16, r.Box(r.Squares(2)[max - 1]).xMax, .05f, "son kare sağ kenardan 16 px içeride");
            });
        }

        /// <summary>Panel ekranın solundaki öbür panellere değmez: takvimli TUR, on kutulu kişi kartı.</summary>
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
