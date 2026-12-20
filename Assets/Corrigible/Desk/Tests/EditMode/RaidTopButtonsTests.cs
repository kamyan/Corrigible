using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Part = Corrigible.Desk.SteelPartGraphic.PartKind;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-E4 · sağ üst düğmeler (<see cref="RaidTopButtonsView"/>, RaidHud.prefab › Top buttons; PROMPT_rev6_ek5.md §3.7). Beklenen yerler ve renkler
    /// tasarımın çiziminden (<c>kaynak/three/b7/ui7.js</c> btn ve SIRA) elle yazılıdır. SIRA'nın hangi durumda sıraları açtığı
    /// <see cref="RaidLabelFocusTests"/>'te, parçaların çizimi <see cref="SteelPanelGraphicTests"/>'te. Sahnesiz.
    /// </summary>
    public sealed class RaidTopButtonsTests
    {
        const string Prefab = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab";
        const string Ink = "E9EDEB", Mute = "8A959A", Red = "EF4B3C", Yellow = "F5D646", White = "FFFFFF", Dark = "14181A";

        sealed class Rig
        {
            public RaidHudView Hud; public RaidTopButtonsView View; public CanvasGroup Group; public Button Log, Rules, Retreat;
            public TMP_Text LogLabel, RulesLabel, RetreatLabel, LogKey, RulesKey, BadgeCount, OrdersDigit, OrdersLabel, OrdersKey;
            public SteelPartGraphic Badge, OrdersMark; public SteelPanelGraphic Orders; public UiHoverTarget Hold;
            public TMP_Text[] Texts => new[] { LogLabel, RulesLabel, RetreatLabel, LogKey, RulesKey, BadgeCount, OrdersDigit, OrdersLabel, OrdersKey };
        }

        /// <summary>HUD'un kopyası 1920 × 1080'lik boş bir tuvalde, Türkçe; dil sonra geri konur.</summary>
        static void WithHud(Action<Rig> body)
        {
            var canvas = new GameObject("Düğme tuvali", typeof(Canvas)); var lang = DeskLoc.Instance.Lang;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                var screen = (RectTransform)new GameObject("Ekran", typeof(RectTransform)).transform; screen.SetParent(canvas.transform, false); screen.sizeDelta = new Vector2(1920, 1080);
                var hud = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab), screen, false).GetComponent<RaidHudView>();
                var root = (RectTransform)hud.transform; root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero; root.localScale = Vector3.one;
                var hs = new SerializedObject(hud); var view = (RaidTopButtonsView)hs.FindProperty("topButtons").objectReferenceValue; var so = new SerializedObject(view);
                T One<T>(string n) where T : Object { var o = so.FindProperty(n).objectReferenceValue as T; Assert.IsNotNull(o, n + " bağlı"); return o; }
                body(new Rig
                {
                    Hud = hud, View = view, Group = One<CanvasGroup>("group"), Log = One<Button>("log"), Rules = One<Button>("rules"), Retreat = One<Button>("retreat"), LogLabel = One<TMP_Text>("logLabel"),
                    RulesLabel = One<TMP_Text>("rulesLabel"), RetreatLabel = One<TMP_Text>("retreatLabel"), LogKey = One<TMP_Text>("logKey"), RulesKey = One<TMP_Text>("rulesKey"), Badge = One<SteelPartGraphic>("badge"),
                    BadgeCount = One<TMP_Text>("badgeCount"), Orders = One<SteelPanelGraphic>("orders"), OrdersMark = One<SteelPartGraphic>("ordersMark"), OrdersDigit = One<TMP_Text>("ordersDigit"),
                    OrdersLabel = One<TMP_Text>("ordersLabel"), OrdersKey = One<TMP_Text>("ordersKey"), Hold = (UiHoverTarget)hs.FindProperty("ordersButton").objectReferenceValue,
                });
            }
            finally { DeskLoc.Instance.SetLanguage(lang); Object.DestroyImmediate(canvas); }
        }

        static RaidViewModel Vm(int unread = 0, string phase = "player", bool retreat = true, bool armed = false, bool over = false) =>
            new RaidViewModel { Turn = 2, Turns = 8, Phase = phase, CanRetreat = retreat, RetreatArmed = armed, Finished = over, LogUnread = unread > 0, LogUnreadCount = unread };

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <summary>Nesnenin 1920 × 1080 ekrandaki kutusu: sol üst köşeden, y aşağı (tasarımın ekseni).</summary>
        static Rect Box(Rig r, Component on)
        {
            var c = new Vector3[4]; ((RectTransform)on.transform).GetWorldCorners(c);
            Vector2 a = Point(r, c[1]), b = Point(r, c[3]);
            return new Rect(a, b - a);
        }

        static Vector2 Point(Rig r, Vector3 world)
        {
            var screen = (RectTransform)r.Hud.transform; Vector2 p = screen.InverseTransformPoint(world);
            return new Vector2(p.x - screen.rect.xMin, screen.rect.yMax - p.y);
        }

        static void At(Rig r, Component on, float x, float y, float w, float h)
        {
            var b = Box(r, on); string what = on.name + " " + b;
            Assert.AreEqual(x, b.x, .01f, what); Assert.AreEqual(y, b.y, .01f, what); Assert.AreEqual(w, b.width, .1f, what); Assert.AreEqual(h, b.height, .01f, what);
        }

        /// <summary>Düğmeler, tuş başlıkları, rozet ve SIRA tasarımın çizdiği yerde; yazılar tabanlarıyla, tam pikselde.</summary>
        [Test]
        public void Prefab_SitsWhereTheDesignDrawsIt()
        {
            WithHud(r =>
            {
                At(r, r.Log, 1504, 16, 124, 50); At(r, r.Rules, 1636, 16, 138, 50); At(r, r.Retreat, 1782, 16, 122, 50); At(r, r.Orders, 1708, 76, 196, 46);
                At(r, r.LogKey.transform.parent, 1592, 29, 24, 24); At(r, r.RulesKey.transform.parent, 1738, 29, 24, 24); At(r, r.OrdersKey.transform.parent, 1852, 87, 37.2f, 24);
                At(r, r.Badge, 1611, 9, 22, 22); At(r, r.OrdersMark, 1722, 89, 20, 20);
                Assert.IsTrue(new Component[] { r.Log, r.Rules, r.Retreat, r.Orders }.All(b => !b.GetComponent<SteelPanelGraphic>().Screws), "küçük paneller vidasız");
                DeskFont lf = DeskFont.LfBold, mono = DeskFont.PlexMonoSemiBold;
                foreach (var (text, x, y, font, px, spacing, center) in new[]
                {
                    (r.LogLabel, 1518f, 48f, lf, 15f, 0f, false), (r.RulesLabel, 1650f, 48f, lf, 15f, 0f, false), (r.RetreatLabel, 1796f, 48f, lf, 15f, 0f, false), (r.LogKey, 1604f, 46f, mono, 14f, 0f, true), (r.RulesKey, 1750f, 46f, mono, 14f, 0f, true),
                    (r.BadgeCount, 1622f, 25f, lf, 14f, 0f, true), (r.OrdersDigit, 1732f, 105f, mono, 15f, 0f, true), (r.OrdersLabel, 1754f, 106f, mono, 16f, 2f, false), (r.OrdersKey, 1870.6f, 104f, mono, 14f, 0f, true),
                })
                {
                    var at = Point(r, text.transform.position);
                    Assert.AreEqual(x, at.x, .05f, text.name + " x"); Assert.AreEqual(y, at.y, .001f, text.name + " tabanı");
                    Assert.AreSame(DeskTheme.Active.Font(font), text.font, text.name); Assert.AreEqual(px, text.fontSize, 1e-3f, text.name); Assert.AreEqual(spacing, text.characterSpacing * px / 100, 1e-3f, text.name + " harf aralığı");
                    Assert.AreEqual(VerticalAlignmentOptions.Baseline, text.verticalAlignment, text.name); Assert.AreEqual(center ? HorizontalAlignmentOptions.Center : HorizontalAlignmentOptions.Left, text.horizontalAlignment, text.name);
                    Assert.IsFalse(text.enableAutoSizing); Assert.AreEqual(TextWrappingModes.NoWrap, text.textWrappingMode, text.name);
                }
                Assert.AreEqual("L", r.LogKey.text); Assert.AreEqual("?", r.RulesKey.text); Assert.AreEqual("Alt", r.OrdersKey.text); Assert.AreEqual("1", r.OrdersDigit.text);
            });
        }

        /// <summary>Baskın bitince solan köşelerin dışında (R09: düğmeler, rozet ve SIRA görünür); tıklamayı yalnız dört panelin kutusu keser; SIRA'nın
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

        /// <summary>Yazılar ve renkler: GERİ ÇEKİL kırmızı, tuşlar soluk gri; makine evresinde ve kaçışta düğme basılmaz ama soluk çizilmez (R04, R06–R08).
        /// İlk basışta EMİN MİSİN?; öbür düğmeler açıkta kalır (onay GERİ ÇEKİL'in altında açılır, Ek5-V216).</summary>
        [Test]
        public void Buttons_SayWhatTheyDo()
        {
            WithHud(r =>
            {
                r.View.Render(Vm(), false);
                foreach (var (t, s, c) in new[] { (r.LogLabel, "TELSİZ", Ink), (r.RulesLabel, "KURALLAR", Ink), (r.RetreatLabel, "GERİ ÇEKİL", Red), (r.OrdersLabel, "SIRA", Ink), (r.LogKey, "L", Mute), (r.RulesKey, "?", Mute) })
                { Assert.AreEqual(s, t.text); Assert.AreEqual(c, Hex(t.color), s); Assert.AreEqual(1f, t.color.a, s); }
                Assert.IsTrue(r.Retreat.interactable);
                foreach (var (vm, why) in new[] { (Vm(phase: "enemy"), "makine evresi"), (Vm(retreat: false), "kaçış") })
                {
                    r.View.Render(vm, false); Assert.IsFalse(r.Retreat.interactable, why); Assert.AreEqual(Red, Hex(r.RetreatLabel.color), why); Assert.AreEqual(1f, r.RetreatLabel.color.a, why);
                    Assert.IsEmpty(r.Retreat.GetComponentsInParent<CanvasGroup>(true).Where(g => g.alpha < 1), why); Assert.AreEqual(Selectable.Transition.None, r.Retreat.transition);
                }
                r.View.Render(Vm(armed: true), false);
                Assert.AreEqual("EMİN MİSİN?", r.RetreatLabel.text); Assert.IsTrue(r.Retreat.interactable, "ikinci basış");
                foreach (var (t, s) in new[] { (r.LogLabel, "TELSİZ"), (r.RulesLabel, "KURALLAR"), (r.OrdersLabel, "SIRA") }) { Assert.AreEqual(s, t.text); Assert.AreEqual(1f, t.alpha, s + " açıkta"); }
                r.View.Render(Vm(), false); Assert.AreEqual("GERİ ÇEKİL", r.RetreatLabel.text);
            });
        }

        [TestCase(0, false, null)] [TestCase(1, true, "1")] [TestCase(3, true, "3")] [TestCase(9, true, "9")] [TestCase(10, true, "9+")]
        public void Badge_CountsTheUnreadLines(int unread, bool shown, string text)
        {
            WithHud(r =>
            {
                r.View.Render(Vm(unread), false); Assert.AreEqual(shown, r.Badge.gameObject.activeSelf); if (!shown) return;
                Assert.AreEqual(text, r.BadgeCount.text); Assert.AreEqual(White, Hex(r.BadgeCount.color)); Assert.AreEqual(Part.Badge, r.Badge.Kind); Assert.LessOrEqual(r.BadgeCount.GetPreferredValues(text).x, 20, "dairenin içinde");
            });
        }

        /// <summary>SIRA'nın iki hâli <see cref="RaidHudView.OrdersHeld"/>'den: koddan ya da düğmeden tutulunca çerçeve, kare, yazı ve tuş sarı, karenin rakamı
        /// koyu; bırakınca eski hâli. Yeniden çizim hâli bozmaz.</summary>
        [Test]
        public void Orders_TurnYellowWhileHeld()
        {
            WithHud(r =>
            {
                void Is(bool held, string when)
                {
                    Assert.AreEqual(held, r.Orders.Selected, when + ": çerçeve"); Assert.AreEqual(held ? Part.OrderHeld : Part.Order, r.OrdersMark.Kind, when);
                    Assert.AreEqual(held ? Yellow : Ink, Hex(r.OrdersLabel.color), when + ": yazı"); Assert.AreEqual(held ? Yellow : Mute, Hex(r.OrdersKey.color), when + ": Alt"); Assert.AreEqual(held ? Dark : White, Hex(r.OrdersDigit.color), when + ": 1");
                    foreach (var t in r.Texts) Assert.AreSame(RaidTheme.Active.steelText.For(t.font, t.color), t.fontSharedMaterial, when + ": " + t.name + " yazı malzemesi");
                    Assert.IsFalse(new[] { r.Log, r.Rules, r.Retreat }.Any(b => b.GetComponent<SteelPanelGraphic>().Selected), when + ": öbür düğmeler");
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

        /// <summary>İki dilde ve GERİ ÇEKİL'in iki hâlinde taşma yok: yazı, varsa tuş başlığına değmez, yoksa düğmenin içinde kalır.</summary>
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
                        foreach (var (t, right) in new[] { (r.LogLabel, 1592f), (r.RulesLabel, 1738f), (r.RetreatLabel, 1904f - 8), (r.OrdersLabel, 1852f - 8) })
                        {
                            float end = Point(r, t.transform.position).x + t.GetPreferredValues(t.text).x; seen.Add(t.text);
                            Assert.LessOrEqual(end, right - 2, lang + " " + t.text);
                        }
                    }
                }
                CollectionAssert.IsSupersetOf(seen, new[] { "TELSİZ", "KURALLAR", "GERİ ÇEKİL", "EMİN MİSİN?", "SIRA", "RADIO", "RULES", "RETREAT", "SURE?", "ORDER" });
            });
        }

        /// <summary>KURALLAR kartı ve duraklatma SIRA'nın 10 px altında başlar: üst sıradaki düğmelerin hiçbirini örtmez. Kartın boyu ve metinleri
        /// <see cref="RaidRulesCardTests"/>'te.</summary>
        [Test]
        public void RulesAndPause_OpenBelowOrders()
        {
            WithHud(r =>
            {
                var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(RaidPanelsRig.Prefab), r.Hud.transform.parent, false);
                var rect = (RectTransform)root.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; rect.localScale = Vector3.one;
                var panels = root.GetComponent<RaidPanelsView>(); var buttons = new Component[] { r.Log, r.Rules, r.Retreat, r.Orders }; Assert.AreEqual(122, buttons.Max(b => Box(r, b).yMax), .01f);
                var rules = Vm(); rules.OpenPanel = "rules"; var paused = Vm(); paused.Paused = true;
                foreach (var (vm, panel) in new (RaidViewModel, Component)[] { (rules, panels.Rules), (paused, panels.Pause) })
                { panels.Render(vm); Assert.IsTrue(panel.gameObject.activeSelf); Assert.AreEqual(132, Box(r, panel).yMin, .01f, panel.name); Assert.AreEqual(1904, Box(r, panel).xMax, .01f, panel.name); }
            });
        }
    }
}
