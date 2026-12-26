using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-E12b · baskının sonuç kartı (<see cref="RaidResultCardView"/>, RaidPanels.prefab; PROMPT_rev6_ek5.md §3.7 "Sonuç kartı", R09) ve metinleri
    /// (<see cref="RaidResultText"/>; raporlar/E/metin_karari.md §3.2, §3.3). Beklenen yerler ve renkler tasarımın çiziminden
    /// (<c>kaynak/three/b7/ui7.js</c> "sonuç kartı"), yazı renkleri SonSalter_BaskinYenileme'den (PROMPT §5, <c>veri/hud_olculer.json</c>) elle yazılıdır. Yaralı, Core'un sığınağa yazdığı yaranın kendisiyle karşılaştırılır. Sahnesiz;
    /// yalnız bağ testi Baskin.unity'yi eklemeli açar. Gerçek tık ve Enter FacilityRaidPlayTests'te
    /// (<c>Result_WithARealMouse_ButtonsKeysAndBoardDoNothing_TheCardOpensTheReport</c>).
    /// </summary>
    public sealed class RaidResultCardTests
    {
        const string Prefab = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidPanels.prefab";
        const string Ink = "F3EBE1", Mute = "A9B3B2", GoInk = "06271A", Won = "8CC2FF", WonEdge = "5AA2F0", Lost = "EF4B3C";

        static readonly (string title, bool won)[] Stamps =
        {
            ("SEKTÖR GERİ ALINDI", true), ("GERİ ÇEKİLDİ", false), ("EKİP DÜŞTÜ", false), ("İKMAL KAYBEDİLDİ", false),
            ("İSTASYONLAR YIKILDI", false), ("KANAT TUTULDU", true), ("KANAT DÜŞTÜ", false),
        };

        sealed class Sent : IRaidCommands
        {
            public int Reports;
            public void ContinueToReport() => Reports++;
            public void SelectUnit(char letter) { } public void ClearSelection() { } public void HoverTile(Vector2Int tile) { } public void ClearHover() { }
            public void MoveSelectedTo(Vector2Int tile) { } public void ArmAbility() { } public void UseAbilityOn(Vector2Int tile) { } public void Undo() { } public void EndTurn() { } public void CancelPending() { }
            public void SpeedUpMachines(bool on) { } public void RequestRetreat() { } public void ToggleLog() { } public void ToggleRules() { } public void ArmAction() { } public void ChooseAction(int index) { }
        }

        RectTransform screen; GameObject root; RaidResultCardView card;

        /// <summary>1920 × 1080'lik boş ekran, içinde panellerin kopyası; dil sonra geri konur.</summary>
        void WithCard(Action body)
        {
            var canvas = new GameObject("Sonuç tuvali", typeof(Canvas)); var lang = DeskLoc.Instance.Lang;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                screen = (RectTransform)new GameObject("Ekran", typeof(RectTransform)).transform; screen.SetParent(canvas.transform, false); screen.sizeDelta = new Vector2(1920, 1080);
                root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab), screen, false);
                var r = (RectTransform)root.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; r.localScale = Vector3.one;
                card = root.GetComponentInChildren<RaidResultCardView>(true);
                body();
            }
            finally { DeskLoc.Instance.SetLanguage(lang); Object.DestroyImmediate(canvas); }
        }

        T Get<T>(string field) where T : Object => PersonCardProbe.Get<T>(card, field);
        TMP_Text[] Pool(string field) { var a = new SerializedObject(card).FindProperty(field); return Enumerable.Range(0, a.arraySize).Select(i => (TMP_Text)a.GetArrayElementAtIndex(i).objectReferenceValue).ToArray(); }
        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
        static string Plain(TMP_Text t) => t.text.Substring(t.text.IndexOf('>') + 1);
        Vector2 Point(Vector3 world) { Vector2 p = screen.InverseTransformPoint(world); return new Vector2(p.x - screen.rect.xMin, screen.rect.yMax - p.y); }
        Rect Box(Component on) { var c = new Vector3[4]; ((RectTransform)on.transform).GetWorldCorners(c); Vector2 a = Point(c[1]), b = Point(c[3]); return Rect.MinMaxRect(a.x, a.y, b.x, b.y); }

        void At(Component on, float x, float y, float w, float h)
        {
            var b = Box(on); string what = on.name + " " + b;
            Assert.AreEqual(x, b.x, .05f, what); Assert.AreEqual(y, b.y, .01f, what); Assert.AreEqual(w, b.width, .1f, what); Assert.AreEqual(h, b.height, .01f, what);
        }

        void Text(TMP_Text t, string s, float x, float y, DeskFont font, float px, float spacing, string ink)
        {
            var at = Point(t.transform.position); Assert.AreEqual(s, Plain(t)); Assert.AreEqual(x, at.x, .05f, s + " x"); Assert.AreEqual(y, at.y, .001f, s + " tabanı");
            Assert.AreSame(DeskTheme.Active.Font(font), t.font, s); Assert.AreEqual(px, t.fontSize, 1e-3f, s); Assert.AreEqual(spacing, t.characterSpacing * px / 100, 1e-3f, s + " harf aralığı"); Assert.AreEqual(ink, Hex(t.color), s);
            Assert.AreSame(RaidTheme.Active.steelText.For(t.font, t.color), t.fontSharedMaterial, s + " yazı malzemesi"); Assert.AreEqual(VerticalAlignmentOptions.Baseline, t.verticalAlignment, s); Assert.IsFalse(t.enableAutoSizing, s);
        }

        static RaidViewModel Vm(string title, bool won, params RaidResultRow[] rows) => new RaidViewModel { Turn = 8, Phase = won ? "won" : "lost", Finished = true, Success = won, ResultHead = RaidResultText.Head(14), ResultTitle = title, ResultRows = rows };
        static RaidResultRow[] Rows(string target, RaidResultRow team, int standing = 3) => RaidResultText.Rows(target, standing, 3, team);
        static string Loot(bool won = true) => RaidResultText.Target(new[] { ("loot", won ? 0 : 1, 1) }, true, won, false);
        static string Row(RaidResultRow r) => r.Label + " " + r.Value;

        /// <summary>R09: kart (1300, 300, 560 × 372), bütün yazıları ve tek düğmesi tasarımın çizdiği yerde.</summary>
        [Test]
        public void Card_SitsWhereTheDesignDrawsIt()
        {
            WithCard(() =>
            {
                Assert.IsFalse(card.gameObject.activeSelf, "baskın bitene dek kapalı");
                card.Render(Vm(Loc.T("SEKTÖR GERİ ALINDI"), true, Rows(Loot(), RaidResultText.Team(true, 3, 3, wounded: new[] { "Quinn" }))));
                Assert.IsTrue(card.gameObject.activeSelf); At(card, 1300, 300, 560, 372);
                var panel = card.GetComponent<SteelPanelGraphic>(); Assert.AreEqual((SteelPanelGraphic.StripKind.None, true), (panel.Strip, panel.raycastTarget), "çizgisiz (sonucu damga söyler), tıkı tahtaya geçirmez");
                Text(Get<TMP_Text>("head"), "BASKIN · V.014", 1328, 332, DeskFont.PlexMonoSemiBold, 14, 2, Mute);

                var stamp = Get<SteelPartGraphic>("stamp"); Assert.AreEqual(SteelPartGraphic.PartKind.ResultStamp, stamp.Kind); Assert.AreEqual(new Vector2(1580, 384), Point(stamp.transform.position)); Assert.AreEqual(new Vector2(464, 64), stamp.rectTransform.rect.size);
                Assert.AreEqual(.035f * Mathf.Rad2Deg, Mathf.DeltaAngle(0, stamp.transform.localEulerAngles.z), 1e-3f, "2° sola yatık"); Assert.AreEqual(Vector3.one, stamp.transform.localScale);
                var said = Get<TMP_Text>("stampText"); Assert.AreSame(stamp.transform, said.transform.parent, "yazı damgayla yatar"); Assert.AreEqual(-12, said.transform.localPosition.y, .001f, "taban merkezin 12 px altında");
                Assert.AreEqual((32f, 3f), (said.fontSize, Mathf.Round(said.characterSpacing * 32 / 100 * 1000) / 1000)); Assert.AreSame(DeskTheme.Active.Font(DeskFont.PlexMonoSemiBold), said.font);

                var labels = Pool("labels"); var values = Pool("values"); Assert.AreEqual((3, 3), (labels.Length, values.Length));
                string[] name = { "HEDEF", "İSTASYON", "TAHLİYE" }, value = { "İkmal kasası alındı", "3/3 ayakta", "3/3 · Quinn yaralı" };
                for (int i = 0; i < 3; i++) { Text(labels[i], name[i], 1328, 450 + 42 * i, DeskFont.PlexMonoSemiBold, 14, 1, Mute); Text(values[i], value[i], 1490, 450 + 42 * i, DeskFont.LfRegular, 18, 0, Ink); }

                var go = Get<Button>("go"); At(go, 1326, 588, 508, 60); At(Get<SteelPartGraphic>("goFace"), 1326, 588, 508, 60);
                Assert.AreEqual(SteelPartGraphic.PartKind.Go, Get<SteelPartGraphic>("goFace").Kind); Assert.IsFalse(Get<SteelPartGraphic>("goKey").gameObject.activeSelf, "kayıt 28: Enter başlığı çizilmez (RaidKeyCaps; Enter yine geçirir)");
                Text(Get<TMP_Text>("goLabel"), "RAPORA GEÇ", 1550, 626, DeskFont.LfBold, 22, 0, GoInk);
                CollectionAssert.AreEqual(new[] { go }, card.GetComponentsInChildren<Button>(true), "tek düğme"); Assert.AreEqual((Selectable.Transition.None, Navigation.Mode.None), (go.transition, go.navigation.mode));
            });
        }

        /// <summary>Yedi damga, iki dilde: kazanılan mavi, öbürleri çerçevesi ve yazısı kırmızı (Ek5-V232 (4)); yazı iç çerçeveye sığar.</summary>
        [Test]
        public void Stamps_AllFitTheFrame_InBothLanguages()
        {
            WithCard(() =>
            {
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(lang);
                    foreach (var (title, won) in Stamps)
                    {
                        string shown = Loc.T(title); if (lang == DeskLang.En) Assert.AreNotEqual(title, shown, "çevrilmiş");
                        card.Render(Vm(shown, won, Rows(Loot(won), RaidResultText.Team(false, 3, 3)))); var text = Get<TMP_Text>("stampText"); var stamp = Get<SteelPartGraphic>("stamp");
                        Assert.AreEqual(shown, text.text); Assert.AreEqual((won ? WonEdge : Lost, won ? Won : Lost), (Hex(stamp.color), Hex(text.color)), shown);
                        text.ForceMeshUpdate(); var b = text.textBounds; float x = text.transform.localPosition.x; Assert.AreEqual(1, text.textInfo.lineCount, shown);
                        Assert.Greater(x + b.min.x, -225 + 8, shown + " iç çerçevenin solu"); Assert.Less(x + b.max.x, 225 - 8, shown + " iç çerçevenin sağı");
                        Assert.AreEqual(372, Box(card).height, .01f, "boyu damga değiştirmez");
                    }
                }
            });
        }

        /// <summary>Boy 150 + Σ(18 + n × 24) + 96: uzun değer alt satıra iner, altındaki satırlar ve düğme birlikte iner, kart ekranda kalır.</summary>
        [Test]
        public void LongValues_Wrap_AndPushTheButtonDown()
        {
            WithCard(() =>
            {
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(lang);
                    var team = RaidResultText.Team(true, 1, 3, 1, new[] { "Agnes", "Quinn", "Walter" }, 1);
                    card.Render(Vm(Loc.T("SEKTÖR GERİ ALINDI"), true, Rows(Loot(), team))); var values = Pool("values"); var labels = Pool("labels"); int[] lines = values.Select(v => { v.ForceMeshUpdate(); return v.textInfo.lineCount; }).ToArray();
                    CollectionAssert.AreEqual(new[] { 1, 1, 2 }, lines, lang + ": " + team.Value); Assert.AreEqual(team.Value, Plain(values[2]));
                    foreach (var v in values) { Assert.AreEqual(TextOverflowModes.Overflow, v.overflowMode, "ikinci satır kesilmez"); Assert.LessOrEqual(v.textBounds.size.x, 340 + .5f, v.text); }
                    At(card, 1300, 300, 560, 372 + 24); At(Get<Button>("go"), 1326, 588 + 24, 508, 60); Assert.Less(Box(card).yMax, 1080);
                    var last = values[2].textInfo; float bottom = Point(values[2].transform.TransformPoint(new Vector3(0, last.lineInfo[1].descender))).y, step = last.lineInfo[0].baseline - last.lineInfo[1].baseline;
                    Assert.AreEqual(24, step, .01f, "satır adımı"); Assert.Less(bottom, Box(Get<Button>("go")).yMin, "düğme değerin üstünde");

                    // Üstteki satır uzarsa altındakiler iner
                    card.Render(Vm(Loc.T("SEKTÖR GERİ ALINDI"), true, new RaidResultRow { Label = "A", Value = team.Value }, new RaidResultRow { Label = "B", Value = "1" }, new RaidResultRow { Label = "C", Value = "2" }));
                    CollectionAssert.AreEqual(new[] { 450f, 516f, 558f }, values.Select(v => Mathf.Round(Point(v.transform.position).y)).ToArray()); CollectionAssert.AreEqual(values.Select(v => v.transform.position.y), labels.Select(v => v.transform.position.y));
                }
                // Örnek tahta tek satır gönderebilir: fazlası kapanır, kart kısalır
                card.Render(Vm(Loc.T("EKİP DÜŞTÜ"), false, new RaidResultRow { Label = "A", Value = "1" })); At(card, 1300, 300, 560, 150 + 42 + 96); Assert.AreEqual(1, Pool("values").Count(v => v.gameObject.activeSelf)); Assert.AreEqual(1, Pool("labels").Count(v => v.gameObject.activeSelf));
                card.Render(new RaidViewModel { Turn = 1, Phase = "player" }); Assert.IsFalse(card.gameObject.activeSelf, "yeni baskında kapanır");
            });
        }

        /// <summary>RAPORA GEÇ, EMRİ İLET'in aynısıdır (Ek5-V232 (7)): basılıyken yüzü ortasına doğru küçülür ve parlar, üstüne gelince durur; tıklamayı alan kutu yerinde kalır.</summary>
        [Test]
        public void Button_OpensTheReport_AndPressesLikeTheOrderButton()
        {
            WithCard(() =>
            {
                card.Render(Vm(Loc.T("GERİ ÇEKİLDİ"), false, Rows(Loot(false), RaidResultText.Team(false, 3, 3))));
                var order = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab").GetComponentInChildren<RaidCommandView>(true); Assert.AreEqual(PersonCardProbe.Get<SteelPartGraphic>(order, "endFace").Kind, Get<SteelPartGraphic>("goFace").Kind);
                var go = Get<Button>("go"); var hover = Get<UiHoverTarget>("goHover"); var face = Get<SteelPartGraphic>("goFace"); Assert.AreSame(go.gameObject, hover.gameObject);
                void Is(bool down, string when)
                {
                    RaidCommandView.Press(RaidTheme.Active, go, hover, face); At(go, 1326, 588, 508, 60); var b = Box(face); Assert.AreEqual(down ? 1.22f : 1, face.Light, 1e-4f, when);
                    Assert.AreEqual(down ? 508 * .97f : 508, b.width, .05f, when); Assert.AreEqual(down ? 60 * .97f : 60, b.height, .01f, when); Assert.AreEqual(1580, b.center.x, .05f, when + ": ortası yerinde"); Assert.AreEqual(618, b.center.y, .01f, when + ": ortası yerinde");
                }
                var ped = new UnityEngine.EventSystems.PointerEventData(null); Is(false, "boşta"); hover.OnPointerEnter(ped); Is(false, "üstünde"); hover.OnPointerDown(ped); Is(true, "basılı"); hover.OnPointerUp(ped); hover.OnPointerExit(ped); Is(false, "bırakınca");
                var sent = new Sent(); card.Bind(sent); go.onClick.Invoke(); Assert.AreEqual(1, sent.Reports, "rapora geçirir"); card.Unbind(); go.onClick.Invoke(); Assert.AreEqual(1, sent.Reports, "bağ çözülür");
            });
        }

        /// <summary>HEDEF, İSTASYON (savunmada ilk satır DALGA) ve ekip satırlarının metinleri (metin_karari.md §3.3).</summary>
        [Test]
        public void Rows_SayTheDecidedWords()
        {
            var lang = DeskLoc.Instance.Lang;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                string T(bool loot, bool won, bool lost, params (string, int, int)[] t) => RaidResultText.Target(t, loot, won, lost);
                Assert.AreEqual("İkmal kasası alındı", T(true, true, false, ("loot", 0, 1))); Assert.AreEqual("İkmal kasası kayboldu", T(true, false, true, ("loot", 0, 1))); Assert.AreEqual("İkmal kasası geride kaldı", T(true, false, false, ("loot", 2, 2))); Assert.AreEqual("İkmal kasası kırıldı", T(true, false, false, ("loot", 0, 1)));
                Assert.AreEqual("Düğüm kırıldı", T(false, true, false, ("node", 0, 4))); Assert.AreEqual("Düğüm 3/4", T(false, false, false, ("node", 3, 4))); Assert.AreEqual("Çekirdek 5/6", T(false, false, false, ("core", 5, 6))); Assert.AreEqual("Çekirdek kırıldı", T(false, true, false, ("core", 0, 6)));
                Assert.AreEqual("1/3 kırıldı", T(false, false, false, ("node", 0, 4), ("node", 2, 4), ("core", 6, 6)), "örnek tahta: kırılan / toplam");

                CollectionAssert.AreEqual(new[] { "HEDEF x", "İSTASYON 2/3 ayakta", "EKİP 2/3 ayakta" }, Rows("x", RaidResultText.Team(false, 2, 3), 2).Select(Row));
                CollectionAssert.AreEqual(new[] { "DALGA 2/3", "İSTASYON 0/3 ayakta", "EKİP 3/3 ayakta" }, RaidResultText.Rows(RaidResultText.Waves(2, 3), 0, 3, RaidResultText.Team(false, 3, 3)).Select(Row), "savunma");
                Assert.AreEqual("TAHLİYE 3/3", Row(RaidResultText.Team(true, 3, 3))); Assert.AreEqual("TAHLİYE 3/3 · Agnes, Quinn yaralı", Row(RaidResultText.Team(true, 3, 3, wounded: new[] { "Agnes", "Quinn" })), "birden çok ad virgülle");
                Assert.AreEqual("EKİP 3/3 ayakta", Row(RaidResultText.Team(false, 3, 3, wounded: new[] { "Quinn" })), "yaralı yalnız TAHLİYE'de");
                Assert.AreEqual("TAHLİYE 1/3 · 1 çıkarıldı · Agnes yaralı · 1 vagondan düştü", Row(RaidResultText.Team(true, 1, 3, 1, new[] { "Agnes" }, 1)), "eklerin sırası"); Assert.AreEqual("EKİP 2/3 ayakta · 1 vagondan düştü", Row(RaidResultText.Team(false, 2, 3, overboard: 1)));
                Assert.AreEqual(("BASKIN · V.007", "BASKIN"), (RaidResultText.Head(7), RaidResultText.Head(0)));

                DeskLoc.Instance.SetLanguage(DeskLang.En);
                Assert.AreEqual(("RAID · S.014", "RAID"), (RaidResultText.Head(14), RaidResultText.Head(0)));
                CollectionAssert.AreEqual(new[] { "TARGET Supply crate taken", Loc.T("İSTASYON") + " 3/3 standing", "EXTRACTED 3/3 · Quinn injured" }, Rows(T(true, true, false, ("loot", 0, 1)), RaidResultText.Team(true, 3, 3, wounded: new[] { "Quinn" })).Select(Row)); Assert.AreEqual("TEAM 3/3 standing", Row(RaidResultText.Team(false, 3, 3)));
            }
            finally { DeskLoc.Instance.SetLanguage(lang); }
        }

        /// <summary>Baskını bitirir (ekip kapıdan çıkar) ve sonuç yazılmadan önce kartın yaralılarını, ardından Core'un yazdığını döndürür.</summary>
        static (string[] card, Simulation sim) Finish(Simulation sim, params (string type, int hp)[] left)
        {
            var B = sim.OpenRaidRoom(); FacilityDeskKit.Calm(B);
            // Kayıt 28: kartlı oyunda kadro tek tür (saha); eski rol kimliği cep sırasıdır (kartsız oyunda tür aynen; FacilityMovesTestKit.IsRole)
            foreach (var (type, hp) in left) { var u = B.Units.Single(x => Baskin.IsSpecialist(x) && FacilityMovesTestKit.IsRole(x, type)); Assert.Less(hp, u.Max, "yara"); u.Hp = hp; }
            FacilityDeskKit.StartEscape(B); FacilityDeskKit.ToGateCore(B); var rep = sim.AdvanceRaidRoom(sim.RaidRoomReport(B)); Assert.IsTrue(rep.Ok, rep.Msg);
            var card = RaidResultText.Wounded(sim, sim.S.Raid.Params, sim.FacilityRaidResult());
            var end = sim.ResolveRaid(sim.FacilityRaidResult()); Assert.IsTrue(end.Ok, end.Msg); return (card, sim);
        }

        /// <summary>Kartlı oyun: yaralı yazılanlar, Core'un (<c>ReturnPlanningSquad</c>) canı tam dönmeyenleridir; baskına yaralı giren de yaralıdır.</summary>
        [Test]
        public void Wounded_AreThePeopleCoreSendsHomeHurt()
        {
            Simulation New(Action<Simulation> before = null) { var s = FacilityDeskKit.New(); Assert.IsNotNull(s.Board, "kartlı oyun"); before?.Invoke(s); FacilityDeskKit.StartFirst(s); return s; }
            string[] Hurt(Simulation s, IEnumerable<string> ids) => ids.Select(id => s.Board.Person(id)).Where(p => p.Alive && p.Hp < p.MaxHp).Select(p => p.Name).ToArray();
            void Same(Simulation s, int expected, params (string, int)[] left)
            {
                var ids = s.S.Raid.Params.Squad.Select(x => x.PersonId).ToArray(); var (card, after) = Finish(s, left); Assert.AreEqual(expected, card.Length, string.Join(", ", card)); CollectionAssert.AreEqual(Hurt(after, ids), card, "kartın adları Core'un yazdığı yaralılar");
            }
            Same(New(), 0); Same(New(), 1, ("tek", 1)); Same(New(), 2, ("ana", 1), ("tek", 1));
            string role = null; Same(New(s => { var p = s.Board.People.First(x => x.Alive && x.Job == PlanningBoardData.FieldJobs[0]); p.Hp = p.MaxHp - 1; role = p.Name; }), 1); Assert.IsNotNull(role, "baskına yaralı giren, yaralı döner");
        }

        /// <summary>Kartsız oyun: kural <c>ReturnSquad</c>'ın (<c>Wounds</c>); adlar uzmanlığın adıdır.</summary>
        [Test]
        public void Wounded_FollowTheCardlessGameToo()
        {
            var balance = FacilityDeskKit.Bal(); balance.planningBoardEnabled = false; var sim = Simulation.NewGame(79, balance); Assert.IsNull(sim.Board); FacilityDeskKit.StartFirst(sim); var region = sim.S.Raid.Params;
            var (card, after) = Finish(sim, ("tek", 1)); var hurt = region.Squad.Where(x => !x.Rookie && after.S.Teams.SelectMany(t => t.Members).Any(m => m.Role == x.Type && m.Wounds > 0)).Select(x => Baskin.UnitTypes[x.Type].Name).ToArray();
            CollectionAssert.AreEqual(new[] { Baskin.UnitTypes["tek"].Name }, hurt); CollectionAssert.AreEqual(hurt, card);
        }

        /// <summary>Düşen, çıkarılan, geride kalan: canı 0, yaralı sayılmaz (yatar ya da ölür).</summary>
        [Test]
        public void Wounded_LeaveOutTheFallen()
        {
            var sim = FacilityDeskKit.New(); FacilityDeskKit.StartFirst(sim); var p = sim.S.Raid.Params;
            Assert.IsEmpty(RaidResultText.Wounded(sim, p, new RaidResult { Hp = new List<int> { 0, 0, 0 }, Extracted = new List<int> { 1 } })); Assert.IsEmpty(RaidResultText.Wounded(null, null, new RaidResult()), "örnek tahta: kadro yok");
            CollectionAssert.AreEqual(new[] { p.Squad[2].PersonName }, RaidResultText.Wounded(sim, p, new RaidResult { Hp = new List<int> { 0, 99, 1 } }));
        }

        /// <summary>Kâğıt sonuç kartı kalktı; Baskin.unity'de kart HUD'a bağlı, tuvali çelik yüzün kanallarını verir.</summary>
        [Test]
        public void Scene_CardIsWired_AndThePaperMemoIsGone()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab); Assert.IsFalse(prefab.GetComponentsInChildren<Transform>(true).Any(t => t.name.StartsWith("ResultMemo"))); Assert.AreEqual(1, prefab.GetComponentsInChildren<RaidResultCardView>(true).Length);
            Assert.IsFalse(prefab.GetComponentsInChildren<MonoBehaviour>(true).Any(m => m == null), "eksik betik");
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var hud = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidHudView>(true)).Single(); Assert.IsNotNull(hud.ResultCard); Assert.AreEqual(scene, hud.ResultCard.gameObject.scene);
                var canvas = hud.ResultCard.GetComponentInParent<Canvas>(true).rootCanvas; Assert.AreEqual("RaidPanelCanvas", canvas.name); Assert.AreEqual(31, (int)canvas.additionalShaderChannels);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
