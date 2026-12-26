using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Part = Corrigible.Desk.SteelPartGraphic.PartKind;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Sağ üstteki dört simgeli düğme (<see cref="RaidTopButtonsView"/>, RaidHud.prefab › Top buttons; SonSalter_BaskinYenileme PROMPT §5). Beklenen
    /// yerler ve renkler <c>veri/hud_olculer.json</c> › ustDugme'den elle yazılıdır. SIRA'nın hangi durumda sıraları açtığı
    /// <see cref="RaidLabelFocusTests"/>'te. Sahnesiz.
    /// </summary>
    public sealed class RaidTopButtonsTests
    {
        const string Ink = "D9D3C8", Leave = "FF7A69", Held = "F5D646", White = "FFFFFF";

        sealed class Rig
        {
            public RaidPanelsRig Screen; public RaidHudView Hud; public RaidTopButtonsView View; public CanvasGroup Group; public Button Log, Rules, Retreat; public SteelPanelGraphic Orders;
            public Image LogIcon, RulesIcon, OrdersIcon, RetreatIcon; public TMP_Text LogLabel, RulesLabel, OrdersLabel, RetreatLabel, BadgeCount; public SteelPartGraphic Badge; public UiHoverTarget Hold;

            public Rig(RaidPanelsRig r)
            {
                Screen = r; Hud = r.Hud; View = PersonCardProbe.Get<RaidTopButtonsView>(Hud, "topButtons"); Hold = PersonCardProbe.Get<UiHoverTarget>(Hud, "ordersButton");
                T One<T>(string name) where T : UnityEngine.Object => PersonCardProbe.Get<T>(View, name);
                Group = One<CanvasGroup>("group"); Log = One<Button>("log"); Rules = One<Button>("rules"); Retreat = One<Button>("retreat"); Orders = One<SteelPanelGraphic>("orders");
                LogIcon = One<Image>("logIcon"); RulesIcon = One<Image>("rulesIcon"); OrdersIcon = One<Image>("ordersIcon"); RetreatIcon = One<Image>("retreatIcon");
                LogLabel = One<TMP_Text>("logLabel"); RulesLabel = One<TMP_Text>("rulesLabel"); OrdersLabel = One<TMP_Text>("ordersLabel"); RetreatLabel = One<TMP_Text>("retreatLabel");
                Badge = One<SteelPartGraphic>("badge"); BadgeCount = One<TMP_Text>("badgeCount");
            }

            /// <summary>Soldan sağa: telsiz, kurallar, sıra, geri çekil.</summary>
            public (Component button, Image icon, TMP_Text label)[] All => new (Component, Image, TMP_Text)[] { (Log, LogIcon, LogLabel), (Rules, RulesIcon, RulesLabel), (Orders, OrdersIcon, OrdersLabel), (Retreat, RetreatIcon, RetreatLabel) };
        }

        /// <summary>HUD'un ve panellerin kopyası 1920 × 1080'lik boş ekranda, Türkçe; dil sonra geri konur.</summary>
        static void WithHud(Action<Rig> body) => RaidPanelsRig.With(r => body(new Rig(r)));

        static RaidViewModel Vm(int unread = 0, string phase = "player", bool retreat = true, bool armed = false, bool over = false) =>
            new RaidViewModel { Turn = 2, Phase = phase, CanRetreat = retreat, RetreatArmed = armed, Finished = over, LogUnread = unread > 0, LogUnreadCount = unread };

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <summary>Düğmeler 84 × 84, 8 px arayla, sağdan 16, üstten 22; simge 34 px, yazı ortada, tabanı 67; rozet TELSİZ'in köşesinden 8 px taşar.</summary>
        [Test]
        public void Prefab_SitsWhereTheDesignDrawsIt()
        {
            WithHud(r =>
            {
                r.View.Render(Vm(3), false); var names = new[] { "telsiz", "kurallar", "sira", "cekil" }; var said = new[] { "Telsiz", "Kurallar", "Sıra", "Geri çekil" };
                for (int i = 0; i < 4; i++)
                {
                    var (button, icon, label) = r.All[i]; float x = 1544 + i * 92; r.Screen.At(button, x, 22, 84, 84); r.Screen.At(icon, x + 25, 35, 34, 34); Assert.AreEqual(names[i], icon.sprite.name, "simge");
                    r.Screen.Text(label, said[i], x + 42, 89, DeskFont.LfSemiBold, 15, 0, i == 3 ? Leave : Ink); Assert.AreEqual(HorizontalAlignmentOptions.Center, label.horizontalAlignment, said[i]); Assert.AreEqual(TextWrappingModes.NoWrap, label.textWrappingMode, said[i]);
                    Assert.AreEqual(SteelPanelGraphic.StripKind.None, button.GetComponent<SteelPanelGraphic>().Strip, said[i] + ": düğmede renkli çizgi yok");
                }
                r.Screen.At(r.Badge, 1610, 14, 26, 26); r.Screen.Text(r.BadgeCount, "3", 1623, 32, DeskFont.LfBold, 15, 0, White); Assert.AreEqual(HorizontalAlignmentOptions.Center, r.BadgeCount.horizontalAlignment);
                Assert.LessOrEqual(r.Screen.Box(r.Badge).xMax, r.Screen.Box(r.Rules).xMin + .01f, "rozet KURALLAR'a binmez");
            });
        }

        /// <summary>Baskın bitince solan köşelerin dışında (R09: düğmeler, rozet ve SIRA görünür); tıklamayı yalnız dört düğmenin kutusu keser; SIRA'nın
        /// basılı tutulması HUD'a bağlı.</summary>
        [Test]
        public void StaysOnScreenWhenTheRaidIsOver_ButTakesNoClicks()
        {
            WithHud(r =>
            {
                Assert.AreSame(r.Hud.transform, r.View.transform.parent, "köşelerin solan grubunda değil"); Assert.AreSame(r.Orders.gameObject, r.Hold.gameObject, "RaidHudView.ordersButton SIRA düğmesi");
                CollectionAssert.AreEquivalent(new[] { "Log", "Rules", "Retreat", "Orders" }, r.View.GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget).Select(g => g.name));
                r.View.Render(Vm(3), false); Assert.IsTrue(r.Group.blocksRaycasts && r.Group.interactable);
                r.View.Render(Vm(3, "won", retreat: false, over: true), false);
                Assert.IsFalse(r.Group.blocksRaycasts || r.Group.interactable, "sonuç kartı açıkken tıklanmaz"); Assert.AreEqual(1f, r.Group.alpha, "görünür kalır");
                Assert.IsTrue(r.Badge.gameObject.activeInHierarchy && r.Orders.gameObject.activeInHierarchy);
            });
        }

        /// <summary>Tık komutuna gider: TELSİZ kaydı, KURALLAR kartı, GERİ ÇEKİL geri çekilmeyi ister; bağ çözülür.</summary>
        [Test]
        public void Clicks_GoToTheirCommands()
        {
            WithHud(r =>
            {
                var said = new Said(); r.View.Bind(said); r.Log.onClick.Invoke(); r.Rules.onClick.Invoke(); r.Retreat.onClick.Invoke(); CollectionAssert.AreEqual(new[] { "log", "rules", "retreat" }, said.Calls);
                r.View.Unbind(); foreach (var b in new[] { r.Log, r.Rules, r.Retreat }) { b.onClick.Invoke(); Assert.AreEqual(Selectable.Transition.None, b.transition, b.name); }
                Assert.AreEqual(3, said.Calls.Count, "bağ çözülür");
            });
        }

        sealed class Said : IRaidCommands
        {
            public readonly List<string> Calls = new List<string>();
            public void ToggleLog() => Calls.Add("log"); public void ToggleRules() => Calls.Add("rules"); public void RequestRetreat() => Calls.Add("retreat");
            public void SelectUnit(char letter) { } public void ClearSelection() { } public void HoverTile(Vector2Int tile) { } public void ClearHover() { }
            public void MoveSelectedTo(Vector2Int tile) { } public void ArmAbility() { } public void UseAbilityOn(Vector2Int tile) { } public void Undo() { } public void EndTurn() { }
            public void CancelPending() { } public void SpeedUpMachines(bool on) { } public void ContinueToReport() { } public void ArmAction() { } public void ChooseAction(int index) { }
        }

        /// <summary>Yazılar ve renkler: GERİ ÇEKİL kırmızı, öbürleri krem, simge yazısının renginde; makine evresinde ve kaçışta düğme basılmaz ama soluk
        /// çizilmez (R04, R06–R08). İlk basışta “Emin misin?”; öbür düğmeler açıkta kalır (onay GERİ ÇEKİL'in altında açılır, Ek5-V216).</summary>
        [Test]
        public void Buttons_SayWhatTheyDo()
        {
            WithHud(r =>
            {
                void Is(string retreat, string when)
                {
                    foreach (var ((_, icon, label), text, ink) in r.All.Zip(new[] { ("Telsiz", Ink), ("Kurallar", Ink), ("Sıra", Ink), (retreat, Leave) }, (a, b) => (a, b.Item1, b.Item2)))
                    {
                        Assert.AreEqual(text, label.text, when); Assert.AreEqual((ink, ink), (Hex(label.color), Hex(icon.color)), when + ": " + text); Assert.AreEqual((1f, 1f), (label.color.a, icon.color.a), when + ": " + text + " açıkta");
                    }
                }
                r.View.Render(Vm(), false); Is("Geri çekil", "sıra sende"); Assert.IsTrue(r.Retreat.interactable);
                foreach (var (vm, why) in new[] { (Vm(phase: "enemy"), "makine evresi"), (Vm(retreat: false), "kaçış") })
                {
                    r.View.Render(vm, false); Assert.IsFalse(r.Retreat.interactable, why); Is("Geri çekil", why);
                    Assert.IsEmpty(r.Retreat.GetComponentsInParent<CanvasGroup>(true).Where(g => g.alpha < 1), why); Assert.AreEqual(Selectable.Transition.None, r.Retreat.transition);
                }
                r.View.Render(Vm(armed: true), false); Is("Emin misin?", "ilk basış"); Assert.IsTrue(r.Retreat.interactable, "ikinci basış");
                r.View.Render(Vm(), false); Is("Geri çekil", "vazgeçince"); Assert.AreEqual(15, r.RetreatLabel.fontSize, 1e-3f, "küçülen yazı eski boyuna döner");
            });
        }

        [TestCase(0, false, null)] [TestCase(1, true, "1")] [TestCase(3, true, "3")] [TestCase(9, true, "9")] [TestCase(10, true, "9+")]
        public void Badge_CountsTheUnreadLines(int unread, bool shown, string text)
        {
            WithHud(r =>
            {
                r.View.Render(Vm(unread), false); Assert.AreEqual(shown, r.Badge.gameObject.activeSelf); if (!shown) return;
                Assert.AreEqual(text, r.BadgeCount.text); Assert.AreEqual(White, Hex(r.BadgeCount.color)); Assert.AreEqual(Part.Badge, r.Badge.Kind); Assert.LessOrEqual(r.BadgeCount.GetPreferredValues(text).x, 22, "26 px dairenin içinde");
            });
        }

        /// <summary>SIRA'nın iki hâli <see cref="RaidHudView.OrdersHeld"/>'den: koddan ya da düğmeden tutulunca çerçeve, simge ve yazı sarı; bırakınca eski
        /// hâli. Yeniden çizim hâli bozmaz, öbür düğmeler değişmez.</summary>
        [Test]
        public void Orders_TurnYellowWhileHeld()
        {
            WithHud(r =>
            {
                void Is(bool held, string when)
                {
                    Assert.AreEqual(held, r.Orders.Selected, when + ": çerçeve"); Assert.AreEqual((held ? Held : Ink, held ? Held : Ink), (Hex(r.OrdersIcon.color), Hex(r.OrdersLabel.color)), when + ": simge ve yazı"); Assert.AreEqual("Sıra", r.OrdersLabel.text, when);
                    foreach (var t in r.All.Select(b => b.label).Append(r.BadgeCount)) Assert.AreSame(RaidTheme.Active.steelText.For(t.font, t.color), t.fontSharedMaterial, when + ": " + t.name + " yazı malzemesi");
                    foreach (var (button, icon, _) in r.All.Where(b => b.button != r.Orders)) { Assert.IsFalse(button.GetComponent<SteelPanelGraphic>().Selected, when + ": " + button.name); Assert.AreEqual(button == r.Retreat ? Leave : Ink, Hex(icon.color), when + ": " + button.name); }
                }
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var source = new Source { Current = Vm() }; typeof(RaidHudView).GetField("source", flags).SetValue(r.Hud, source);
                void Frame() => typeof(RaidHudView).GetMethod("Orders", flags).Invoke(r.Hud, null);
                r.View.Render(source.Current, r.Hud.OrdersHeld); Is(false, "açılış");
                r.Hud.HoldOrders(true); Is(true, "koddan (R05)"); r.View.Render(source.Current, r.Hud.OrdersHeld); Is(true, "yeniden çizim"); r.Hud.HoldOrders(false); Is(false, "bırakınca");
                var press = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
                r.Hold.OnPointerEnter(press); Frame(); Is(false, "üstüne gelmek"); r.Hold.OnPointerDown(press); Frame(); Is(true, "düğme basılı");
                source.Current.Paused = true; Frame(); Is(false, "duraklatma"); source.Current.Paused = false; Frame(); Is(true, "devam"); r.Hold.OnPointerUp(press); Frame(); Is(false, "düğme bırakıldı");
            });
        }

        sealed class Source : IRaidDataSource
        {
            public RaidViewModel Current { get; set; }
            public event Action<RaidViewModel> Changed { add { } remove { } }
        }

        /// <summary>İki dilde ve GERİ ÇEKİL'in iki hâlinde taşma yok: yazı düğmenin içinde, en çok 80 px; yalnız “Emin misin?” küçülür, 14 px'in altına inmez.</summary>
        [Test]
        public void Texts_FitInBothLanguages()
        {
            WithHud(r =>
            {
                var seen = new List<string>();
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(lang);
                    foreach (bool armed in new[] { false, true })
                    {
                        r.View.Render(Vm(3, armed: armed), false);
                        foreach (var (button, _, label) in r.All)
                        {
                            string at = lang + " " + label.text; float half = label.GetPreferredValues(label.text).x / 2, x = r.Screen.Point(label.transform.position).x; var box = r.Screen.Box(button); seen.Add(label.text);
                            Assert.LessOrEqual(2 * half, 80.1f, at); Assert.GreaterOrEqual(x - half, box.xMin + 1.9f, at); Assert.LessOrEqual(x + half, box.xMax - 1.9f, at);
                            if (label.text == "Emin misin?") Assert.GreaterOrEqual(label.fontSize, 14, at); else Assert.AreEqual(15, label.fontSize, 1e-3f, at);
                        }
                    }
                }
                CollectionAssert.AreEquivalent(new[] { "Telsiz", "Kurallar", "Sıra", "Geri çekil", "Emin misin?", "Radio", "Rules", "Order", "Retreat", "Sure?" }, seen.Distinct());
            });
        }

        /// <summary>KURALLAR kartı ve duraklatma düğmelerin altında başlar: hiçbirini örtmez. Kartın boyu ve metinleri <see cref="RaidRulesCardTests"/>'te.</summary>
        [Test]
        public void RulesAndPause_OpenBelowTheButtons()
        {
            WithHud(r =>
            {
                var panels = r.Screen.Panels; float below = r.All.Max(b => r.Screen.Box(b.button).yMax); Assert.AreEqual(106, below, .01f);
                var rules = Vm(); rules.OpenPanel = "rules"; var paused = Vm(); paused.Paused = true;
                foreach (var (vm, panel) in new (RaidViewModel, Component)[] { (rules, panels.Rules), (paused, panels.Pause) })
                { panels.Render(vm); Assert.IsTrue(panel.gameObject.activeSelf); var box = r.Screen.Box(panel); Assert.AreEqual(132, box.yMin, .01f, panel.name); Assert.Greater(box.yMin, below + 10, panel.name); Assert.AreEqual(1904, box.xMax, .01f, panel.name); }
            });
        }
    }
}
