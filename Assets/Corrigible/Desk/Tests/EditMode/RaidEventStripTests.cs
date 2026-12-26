using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-E11 · olay şeridi (<see cref="RaidEventStripView"/>, RaidHud.prefab › Corners; PROMPT_rev6_ek5.md §3.7 "Geçici olay şeridi", Ek5-V227). Beklenen yerler
    /// tasarımın çiziminden (<c>kaynak/three/b7/ui7.js</c> :81-84, R06), panel yüzeyi ve renkler SonSalter_BaskinYenileme'nin <c>veri/hud_olculer.json</c>'undan
    /// elle yazılıdır; metinler raporlar/E/metin_karari.md §5'ten. Sahnesiz.
    /// </summary>
    public sealed class RaidEventStripTests
    {
        const string Prefab = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab";
        const string Ink = "F3EBE1", Mute = "A9B3B2", Red = "FF5C4A";

        RectTransform screen; RaidHudView hud; RaidEventStripView strip; TMP_Text text; SteelPanelGraphic panel; SteelPartGraphic mark; CanvasGroup group;
        DeskLang lang;

        [SetUp] public void Keep() => lang = DeskLoc.Instance.Lang;
        [TearDown] public void Back() => DeskLoc.Instance.SetLanguage(lang);

        /// <summary>1920 × 1080'lik boş ekran, içinde HUD'un kopyası, Türkçe.</summary>
        void WithHud(Action body)
        {
            var canvas = new GameObject("Şerit tuvali", typeof(Canvas));
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                screen = (RectTransform)new GameObject("Ekran", typeof(RectTransform)).transform; screen.SetParent(canvas.transform, false); screen.sizeDelta = new Vector2(1920, 1080);
                hud = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab), screen, false).GetComponent<RaidHudView>();
                var root = (RectTransform)hud.transform; root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero; root.localScale = Vector3.one;
                strip = PersonCardProbe.Get<RaidEventStripView>(hud, "eventStrip");
                text = PersonCardProbe.Get<TMP_Text>(strip, "text"); panel = PersonCardProbe.Get<SteelPanelGraphic>(strip, "panel"); mark = PersonCardProbe.Get<SteelPartGraphic>(strip, "mark"); group = PersonCardProbe.Get<CanvasGroup>(strip, "group");
                body();
            }
            finally { Object.DestroyImmediate(canvas); }
        }

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
        bool On => strip.gameObject.activeSelf;

        Vector2 Point(Vector3 world) { Vector2 p = screen.InverseTransformPoint(world); return new Vector2(p.x - screen.rect.xMin, screen.rect.yMax - p.y); }
        Rect Box(Component on) { var c = new Vector3[4]; ((RectTransform)on.transform).GetWorldCorners(c); Vector2 a = Point(c[1]), b = Point(c[3]); return Rect.MinMaxRect(a.x, a.y, b.x, b.y); }

        static RaidEventModel News(RaidEventKind kind, int count = 0, int wave = 0, string reason = null)
        {
            var e = new RaidEventModel { Kind = kind, Count = count, Wave = wave, Reason = reason };
            e.Text = RaidEventText.Of(e);
            return e;
        }

        static RaidViewModel Vm(params RaidEventModel[] events) => new RaidViewModel { Turn = 4, Phase = "player", CanRetreat = true, Events = events.ToList() };

        void Show(RaidEventModel e) { hud.Render(Vm(e)); strip.Step(.2f); Assert.IsTrue(On); }

        /// <summary>R06'nın şeridi: düz koyu panel, ortalı, eni yazının eni + 80; sol kenarda kırmızı şerit, kırmızı baklava ve yazı.</summary>
        [Test]
        public void Wake_SitsWhereTheDesignDrawsIt()
        {
            WithHud(() =>
            {
                Assert.AreEqual("Corners", strip.transform.parent.name, "baskın bitince köşelerle söner");
                Show(News(RaidEventKind.Wake, 4));
                Assert.AreEqual("4 MAKİNE UYANDI", text.text);
                // Tuvalin measureText'i: harfler + son harften sonra da 2 px aralık
                float w = text.GetPreferredValues(text.text).x + 2 + 80; var b = Box(strip);
                Assert.AreEqual(960 - w / 2, b.x, .05f); Assert.AreEqual(16, b.y, .01f); Assert.AreEqual(w, b.width, .05f); Assert.AreEqual(54, b.height, .01f);
                Assert.AreEqual((SteelPanelGraphic.StripKind.Alert, Red), (panel.Strip, Hex(panel.Line(RaidTheme.Active))), "soldaki çizgi");
                var m = Box(mark); Assert.AreEqual(SteelPartGraphic.PartKind.EventMark, mark.Kind); Assert.AreEqual(b.x + 28, m.center.x, .01f); Assert.AreEqual(43, m.center.y, .01f); Assert.AreEqual(12, m.width, .01f); Assert.AreEqual(Red, Hex(mark.color));
                var at = Point(text.transform.position); Assert.AreEqual(b.x + 46, at.x, .01f); Assert.AreEqual(16 + 43, at.y, .001f, "taban");
                Assert.AreSame(DeskTheme.Active.Font(DeskFont.PlexMonoSemiBold), text.font); Assert.AreEqual(20, text.fontSize, 1e-3f); Assert.AreEqual(2, text.characterSpacing * text.fontSize / 100, 1e-3f); Assert.AreEqual(Red, Hex(text.color));
                Assert.AreSame(RaidTheme.Active.steelText.For(text.font, text.color), text.fontSharedMaterial); Assert.AreEqual(VerticalAlignmentOptions.Baseline, text.verticalAlignment); Assert.AreEqual(HorizontalAlignmentOptions.Left, text.horizontalAlignment);
                Assert.AreEqual(TextWrappingModes.NoWrap, text.textWrappingMode);
            });
        }

        /// <summary>Barikat turu tehdit değil: yazı ink, şerit ve baklava mute; ardından gelen haber yine kırmızı.</summary>
        [Test]
        public void Barricade_IsCalm_TheNextNewsIsRedAgain()
        {
            WithHud(() =>
            {
                Show(News(RaidEventKind.Barricade)); Assert.AreEqual("SAVUNMA · BARİKAT · MAKİNE YOK", text.text);
                Assert.AreEqual(Ink, Hex(text.color)); Assert.AreEqual(Mute, Hex(mark.color)); Assert.AreEqual((SteelPanelGraphic.StripKind.Rule, Mute), (panel.Strip, Hex(panel.StripColor)));
                foreach (var red in new[] { News(RaidEventKind.Wave, 4, 1), News(RaidEventKind.Wake, 1), News(RaidEventKind.Rejected, reason: "Baskın yok.") })
                { Show(red); Assert.AreEqual((Red, Red, SteelPanelGraphic.StripKind.Alert), (Hex(text.color), Hex(mark.color), panel.Strip), red.Text); }
            });
        }

        static IEnumerable<RaidEventModel> Every()
        {
            foreach (int n in new[] { 1, 4, 12 }) yield return News(RaidEventKind.Wake, n);
            foreach (int wave in new[] { 1, 3 }) yield return News(RaidEventKind.Wave, 12, wave);
            yield return News(RaidEventKind.Barricade);
            // Core'un en uzun ret nedeni
            yield return News(RaidEventKind.Rejected, reason: Loc.T("Takip ve AYIR yalnız Katar vagonunun dönüş geçişinde olur."));
        }

        /// <summary>Dört olayın yazısı iki dilde: ekranın içinde, TUR paneline ve TELSİZ'e değmez, panelinden taşmaz, 14 px'in altına inmez.</summary>
        [Test]
        public void EveryEvent_FitsBetweenTheTurnPanelAndTheRadioButton([Values(DeskLang.Tr, DeskLang.En)] DeskLang to)
        {
            WithHud(() =>
            {
                DeskLoc.Instance.SetLanguage(to);
                var expected = to == DeskLang.Tr
                    ? new[] { "1 MAKİNE UYANDI", "4 MAKİNE UYANDI", "12 MAKİNE UYANDI", "DALGA 1 GELDİ: 12 MAKİNE", "DALGA 3 GELDİ: 12 MAKİNE", "SAVUNMA · BARİKAT · MAKİNE YOK" }
                    : new[] { "1 MACHINE WOKE", "4 MACHINES WOKE", "12 MACHINES WOKE", "WAVE 1 ARRIVED: 12 MACHINES", "WAVE 3 ARRIVED: 12 MACHINES", "DEFENCE · BARRICADE · NO MACHINES" };
                // Şartın takvimi olan oda; TUR panelinin eni her odada aynı
                var turn = PersonCardProbe.Get<RaidTurnPanelView>(hud, "turnPanel"); var top = PersonCardProbe.Get<RaidTopButtonsView>(hud, "topButtons");
                int i = 0;
                foreach (var e in Every())
                {
                    var vm = Vm(e); vm.Turn = 12; vm.TurnEvents = new string[20]; vm.TurnEventColor = new Color32(0x9B, 0x6B, 0xE6, 255); hud.Render(vm); strip.Step(.2f); text.ForceMeshUpdate();
                    if (i < expected.Length) { Assert.AreEqual(expected[i], text.text); Assert.AreEqual(20, text.fontSize, .001f, text.text); }
                    i++;
                    var b = Box(strip); Assert.AreEqual(960, b.center.x, .01f, "ortada");
                    Assert.Greater(b.xMin, Box(turn).xMax, text.text + ": TUR paneli"); Assert.Less(b.xMax, top.GetComponentsInChildren<Button>().Min(x => Box(x).xMin), text.text + ": TELSİZ");
                    Assert.GreaterOrEqual(text.fontSize, 14, text.text);
                    Assert.LessOrEqual(Point(text.transform.TransformPoint(text.textBounds.max)).x, b.xMax, text.text + " panelin içinde");
                }
            });
        }

        /// <summary>Sığmayan ret nedeni önce küçülür, sonra kesilir; panel büyümez.</summary>
        [Test]
        public void TooLongReason_ShrinksThenEnds()
        {
            WithHud(() =>
            {
                Show(News(RaidEventKind.Rejected, reason: string.Join(" ", Enumerable.Repeat("uzun bir neden", 12)))); text.ForceMeshUpdate();
                Assert.AreEqual(14, text.fontSize, .001f); Assert.AreEqual(1000, Box(strip).width, .5f); Assert.AreEqual(TextOverflowModes.Ellipsis, text.overflowMode); Assert.IsTrue(text.isTextTruncated);
            });
        }

        /// <summary>Haberler sırayla: 0,2 sn belirir, 3 sn durur, 0,2 sn söner; aynı anda tek haber. Yayım süreyi baştan almaz.</summary>
        [Test]
        public void News_ShowInTurn_FadeHoldFade()
        {
            WithHud(() =>
            {
                var vm = Vm(News(RaidEventKind.Wake, 2), News(RaidEventKind.Wave, 4, 1)); hud.Render(vm); Assert.IsFalse(On, "yürütülene dek kapalı");
                strip.Step(.1f); Assert.IsTrue(On); Assert.AreEqual("2 MAKİNE UYANDI", text.text); Assert.AreEqual(.5f, group.alpha, .001f, "belirirken");
                strip.Step(.1f); Assert.AreEqual(1, group.alpha, .001f);
                hud.Render(vm); Assert.IsTrue(On, "yayım haberi bırakmaz");
                strip.Step(2.95f); Assert.AreEqual(1, group.alpha, .001f, "3 sn durur"); Assert.AreEqual("2 MAKİNE UYANDI", text.text);
                strip.Step(.15f); Assert.AreEqual(.5f, group.alpha, .001f, "sönerken"); Assert.AreEqual("2 MAKİNE UYANDI", text.text);
                strip.Step(.15f); Assert.IsFalse(On, "söndü");
                strip.Step(.2f); Assert.IsTrue(On); Assert.AreEqual("DALGA 1 GELDİ: 4 MAKİNE", text.text, "sıradaki haber"); Assert.AreEqual(1, group.alpha, .001f);
                strip.Step(3.3f); strip.Step(.2f); Assert.IsFalse(On); strip.Step(10); Assert.IsFalse(On, "her haber bir kez");
                // Sonra gelen haber aynı listeye eklenir
                vm.Events.Add(News(RaidEventKind.Wave, 4, 2)); hud.Render(vm); strip.Step(.2f); Assert.AreEqual("DALGA 2 GELDİ: 4 MAKİNE", text.text);
                // Dil değişince görünen haber de
                DeskLoc.Instance.SetLanguage(DeskLang.En); vm.Events[2].Text = RaidEventText.Of(vm.Events[2]); hud.Render(vm); Assert.AreEqual("WAVE 2 ARRIVED: 4 MACHINES", text.text); Assert.AreEqual(1, group.alpha, .001f);
                // Yeni tahta: eskisinin haberi kalkar, yenininki gelir
                DeskLoc.Instance.SetLanguage(DeskLang.Tr); hud.Render(Vm()); Assert.IsFalse(On, "yeni baskın"); strip.Step(1); Assert.IsFalse(On);
                hud.Render(Vm(News(RaidEventKind.Barricade))); strip.Step(.2f); Assert.AreEqual("SAVUNMA · BARİKAT · MAKİNE YOK", text.text);
            });
        }

        /// <summary>Reddedilen oda raporu öne geçer ve yeniden denenene dek durur; kabul edilince söner.</summary>
        [Test]
        public void RejectedReport_StaysUntilItIsRetried()
        {
            WithHud(() =>
            {
                var vm = Vm(News(RaidEventKind.Wake, 2)); hud.Render(vm); strip.Step(.2f);
                vm.EventHeld = News(RaidEventKind.Rejected, reason: "Baskın yok."); hud.Render(vm); strip.Step(.2f);
                string line = "ODA RAPORU REDDEDİLDİ: BASKIN YOK. · EMRİ İLET İLE YENİDEN DENE"; Assert.AreEqual(line, text.text);
                for (int i = 0; i < 60; i++) { strip.Step(1); hud.Render(vm); }
                Assert.IsTrue(On); Assert.AreEqual(line, text.text); Assert.AreEqual(1, group.alpha, .001f, "bir dakika sonra da");
                vm.EventHeld = null; hud.Render(vm); strip.Step(.1f); Assert.AreEqual(.5f, group.alpha, .001f, "yeniden denendi: söner"); strip.Step(.11f); Assert.IsFalse(On);
            });
        }

        /// <summary>İmleci ve tıkı tahtaya geçirir.</summary>
        [Test]
        public void Strip_LetsThePointerThrough()
        {
            WithHud(() =>
            {
                Show(News(RaidEventKind.Wake, 4)); Assert.IsFalse(group.blocksRaycasts); Assert.IsFalse(group.interactable);
                foreach (var g in strip.GetComponentsInChildren<Graphic>(true)) Assert.IsFalse(g.raycastTarget, g.name);
                CollectionAssert.IsEmpty(strip.GetComponentsInChildren<Selectable>(true));
            });
        }

        // ------------------------------------------------------------------ haberin kaynağı

        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static void Set(RaidDataSource s, string field, object value) => typeof(RaidDataSource).GetField(field, Private).SetValue(s, value);
        static void Call(RaidDataSource s, string method, params object[] args) => typeof(RaidDataSource).GetMethod(method, Private, null, args.Select(a => a.GetType()).ToArray(), null).Invoke(s, args);

        static void WithSource(Action<LiveRaidDataSource> open, Action<LiveRaidDataSource> body)
        {
            var root = new GameObject("Şerit kaynağı"); root.SetActive(false);
            try { DeskLoc.Instance.SetLanguage(DeskLang.Tr); var source = root.AddComponent<LiveRaidDataSource>(); open(source); body(source); }
            finally { Object.DestroyImmediate(root); }
        }

        /// <summary>Evreyi sahnesiz oynar: efektler kaynağa tahtanın verdiği sırayla gider. Her efektten sonraki haberler.</summary>
        static List<string[]> Play(RaidDataSource s, params Baskin.Fx[] fx)
        {
            s.State.FxList.Clear(); s.State.FxList.AddRange(fx); Set(s, "machineBefore", s.State.Clone()); Set(s, "executing", true);
            var seen = new List<string[]>();
            for (int i = 0; i < fx.Length; i++) { Call(s, "OnEffect", fx[i], i, fx.Length); seen.Add(s.Current.Events.Select(e => e.Text).ToArray()); }
            Set(s, "executing", false);
            return seen;
        }

        static Baskin.Fx Fx(string k, int x = 0, int y = 0, int unit = 0, int n = 0) => new Baskin.Fx { K = k, X = x, Y = y, Unit = unit, N = n };

        /// <summary>Saldırıda uyanan ve kurulan makineler evrenin toplamı olarak, son spawn efekti oynarken, tek kez yazılır; sıradaki evre kendi haberini yazar.</summary>
        [Test]
        public void Wake_IsToldOnce_AtTheLastSpawnOfThePhase()
        {
            WithSource(s => s.OpenForValidation(Baskin.Create(new RaidParams { Seed = 11 })), s =>
            {
                CollectionAssert.IsEmpty(s.Current.Events, "baskın açılışında haber yok");
                var seen = Play(s, Fx("spawn", 1, 1), Fx("dmg", 2, 2, s.State.Units[0].Id, 0), Fx("spawn", 3, 1), Fx("spawn", 4, 1), Fx("move"));
                CollectionAssert.IsEmpty(seen[0]); CollectionAssert.IsEmpty(seen[2]);
                CollectionAssert.AreEqual(new[] { "3 MAKİNE UYANDI" }, seen[3]); CollectionAssert.AreEqual(seen[3], seen[4]);
                CollectionAssert.AreEqual(new[] { "3 MAKİNE UYANDI", "1 MAKİNE UYANDI" }, Play(s, Fx("spawn", 1, 1)).Last());
                CollectionAssert.AreEqual(new[] { "3 MAKİNE UYANDI", "1 MAKİNE UYANDI" }, Play(s, Fx("dmg", 2, 2, s.State.Units[0].Id, 0)).Last(), "uyanan yoksa haber yok");
                DeskLoc.Instance.SetLanguage(DeskLang.En); Call(s, "Publish"); CollectionAssert.AreEqual(new[] { "3 MACHINES WOKE", "1 MACHINE WOKE" }, s.Current.Events.Select(e => e.Text));
                s.OpenForValidation(Baskin.Create(new RaidParams { Seed = 12 })); CollectionAssert.IsEmpty(s.Current.Events, "yeni baskın boş başlar");
            });
        }

        /// <summary>Savunma barikat turuyla açılır; dalga kendi efektinde yazılır, makineleri "uyandı" demez.</summary>
        [Test]
        public void Defense_TellsTheBarricade_ThenEachWave()
        {
            WithSource(s => { var sim = FacilitySiegeDeskKit.NewSieged().sim; FacilitySiegeDeskKit.Defend(sim); s.OpenFacilityForValidation(sim); }, s =>
            {
                CollectionAssert.AreEqual(new[] { RaidEventKind.Barricade }, s.Current.Events.Select(e => e.Kind));
                var seen = Play(s, Fx("wave", 0, 3, 2, 1), Fx("spawn", 0, 3), Fx("spawn", 0, 4));
                CollectionAssert.AreEqual(new[] { "SAVUNMA · BARİKAT · makine yok", "DALGA 1 geldi: 2 makine" }, seen[0]); CollectionAssert.AreEqual(seen[0], seen[2]);
            });
        }

        /// <summary>Reddedilen raporun haberi yeniden denenene dek tutulur; Enter'ın yolu (<see cref="RaidDataSource.EndTurn"/>) kaldırır.</summary>
        [Test]
        public void RejectedReport_IsHeld_AndClearedByTheRetry()
        {
            WithSource(s => { var sim = FacilityDeskKit.New(); FacilityDeskKit.StartFirst(sim); s.OpenFacilityForValidation(sim); }, s =>
            {
                Assert.IsNull(s.Current.EventHeld); LogAssert.Expect(LogType.Error, "Tesis baskını: Baskın yok."); Call(s, "FailRoom", "Baskın yok.");
                Assert.AreEqual("Oda raporu reddedildi: Baskın yok. · EMRİ İLET ile yeniden dene", s.Current.EventHeld.Text); Call(s, "Publish"); Assert.IsNotNull(s.Current.EventHeld, "yayımlar kaldırmaz");
                s.EndTurn(); Call(s, "Publish"); Assert.IsNull(s.Current.EventHeld);
            });
        }

        /// <summary>"YAYINDA" gözcünün ilk raporunda söner; rapor olmayan efekt (kalkan) söndürmez.</summary>
        [Test]
        public void OnAir_EndsWithTheSpottersFirstReport()
        {
            WithSource(s => s.OpenForValidation(Baskin.Create(new RaidParams { Seed = 11 })), s =>
            {
                int u = s.State.Units[0].Id; Set(s, "onAir", true); Play(s, Fx("shield", 0, 0, u)); Assert.IsTrue(s.Current.OnAir); Play(s, Fx("dmg", 0, 0, u)); Assert.IsFalse(s.Current.OnAir);
            });
        }
    }
}
