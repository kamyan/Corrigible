using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-E10 · baskının onay panelleri (<see cref="RaidConfirmPanelView"/>, RaidHud.prefab › Corners; PROMPT_rev6_ek5.md §3.7; tur sınırı kalktığından beri emrin onayı yalnız hakkı duran birimi sorar): emrin onayı
    /// sağ altta, geri çekilmeninki GERİ ÇEKİL'in altında (Ek5-V216). Beklenen yerler ve renkler tasarımın çiziminden (<c>kaynak/three/b7/ui7.js</c>, R08)
    /// elle yazılıdır. Metinler raporlar/E/metin_karari.md §5'ten. Sahnesiz.
    /// </summary>
    public sealed class RaidConfirmPanelTests
    {
        const string Prefab = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab";
        const string Ink = "E9EDEB", Ink2 = "AEB8BC", Mute = "8A959A", Red = "EF4B3C", GoInk = "06271A";

        RectTransform screen; RaidHudView hud; RaidConfirmPanelView end, retreat;

        /// <summary>1920 × 1080'lik boş ekran, içinde HUD'un kopyası, Türkçe; dil sonra geri konur.</summary>
        void WithHud(Action body)
        {
            var canvas = new GameObject("Onay tuvali", typeof(Canvas)); var lang = DeskLoc.Instance.Lang;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                screen = (RectTransform)new GameObject("Ekran", typeof(RectTransform)).transform; screen.SetParent(canvas.transform, false); screen.sizeDelta = new Vector2(1920, 1080);
                hud = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab), screen, false).GetComponent<RaidHudView>();
                var root = (RectTransform)hud.transform; root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero; root.localScale = Vector3.one;
                end = PersonCardProbe.Get<RaidConfirmPanelView>(hud, "endConfirm"); retreat = PersonCardProbe.Get<RaidConfirmPanelView>(hud, "retreatConfirm");
                body();
            }
            finally { DeskLoc.Instance.SetLanguage(lang); Object.DestroyImmediate(canvas); }
        }

        static T Get<T>(Component on, string field) where T : Object => PersonCardProbe.Get<T>(on, field);
        static TMP_Text[] Pool(RaidConfirmPanelView v, string field) { var a = new SerializedObject(v).FindProperty(field); return Enumerable.Range(0, a.arraySize).Select(i => (TMP_Text)a.GetArrayElementAtIndex(i).objectReferenceValue).ToArray(); }
        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
        static string Plain(TMP_Text t) => t.text.Substring(t.text.IndexOf('>') + 1);

        Vector2 Point(Vector3 world) { Vector2 p = screen.InverseTransformPoint(world); return new Vector2(p.x - screen.rect.xMin, screen.rect.yMax - p.y); }
        Rect Box(Component on) { var c = new Vector3[4]; ((RectTransform)on.transform).GetWorldCorners(c); Vector2 a = Point(c[1]), b = Point(c[3]); return Rect.MinMaxRect(a.x, a.y, b.x, b.y); }

        void At(Component on, float x, float y, float w, float h)
        {
            var b = Box(on); string what = on.name + " " + b;
            Assert.AreEqual(x, b.x, .05f, what); Assert.AreEqual(y, b.y, .01f, what); Assert.AreEqual(w, b.width, .1f, what); Assert.AreEqual(h, b.height, .01f, what);
        }

        /// <param name="align">0 sola, 1 ortaya, 2 sağa dayalı; x o noktanın yeri.</param>
        void Text(TMP_Text t, string s, float x, float y, DeskFont font, float px, float spacing, int align, string ink)
        {
            var at = Point(t.transform.position); Assert.AreEqual(s, t.text);
            Assert.AreEqual(x, at.x, .05f, s + " x"); Assert.AreEqual(y, at.y, .001f, s + " tabanı"); Assert.AreEqual(Mathf.Round(at.y), at.y, .001f, s + " tam pikselde");
            Look(t, s, font, px, spacing, ink);
            Assert.AreEqual(new[] { HorizontalAlignmentOptions.Left, HorizontalAlignmentOptions.Center, HorizontalAlignmentOptions.Right }[align], t.horizontalAlignment, s); Assert.AreEqual(TextWrappingModes.NoWrap, t.textWrappingMode, s);
        }

        static void Look(TMP_Text t, string s, DeskFont font, float px, float spacing, string ink)
        {
            Assert.AreSame(DeskTheme.Active.Font(font), t.font, s); Assert.AreEqual(px, t.fontSize, 1e-3f, s); Assert.AreEqual(spacing, t.characterSpacing * px / 100, 1e-3f, s + " harf aralığı"); Assert.AreEqual(ink, Hex(t.color), s);
            Assert.AreSame(RaidTheme.Active.steelText.For(t.font, t.color), t.fontSharedMaterial, s + " yazı malzemesi"); Assert.AreEqual(VerticalAlignmentOptions.Baseline, t.verticalAlignment, s); Assert.IsFalse(t.enableAutoSizing, s);
        }

        static RaidViewModel Vm(bool confirm = false, bool armed = false, params RaidUnusedModel[] unused) =>
            new RaidViewModel { Turn = 8, Phase = "player", CanRetreat = true, EndConfirm = confirm, RetreatArmed = armed, Unused = unused };

        static RaidConfirmLine Line(string text, string strong = null) => new RaidConfirmLine { Text = text, Strong = strong };
        static readonly RaidUnusedModel Idle = Unused("Walter", true, false, 0);

        /// <summary>Panelin bütün düğmeleri ve yazıları tasarımın çizdiği yerde; <paramref name="top"/> panelin üst kenarı, <paramref name="h"/> boyu.</summary>
        void Frame(RaidConfirmPanelView v, float top, float h, string title, string action, bool go)
        {
            At(v, 1504, top, 400, h); var panel = v.GetComponent<SteelPanelGraphic>();
            Assert.AreEqual((SteelPanelGraphic.StripKind.Alert, true, true), (panel.Strip, panel.Screws, panel.raycastTarget), "kırmızı şerit, vida, tıkı tahtaya geçirmez"); Assert.AreEqual(h, v.Height);
            Text(Get<TMP_Text>(v, "title"), title, 1524, top + 30, DeskFont.PlexMonoSemiBold, 15, 2, 0, Red);
            // Sağa dayalı yazı tuvalde son harfin aralığından sonra biter: harfin kendisi 2 px içeride
            Text(Get<TMP_Text>(v, "mark"), Loc.T("ONAY"), 1886 - 2, top + 30, DeskFont.PlexMonoSemiBold, 14, 2, 2, Mute);
            float by = top + h - 60; var ok = Get<Button>(v, "ok"); var cancel = Get<Button>(v, "cancel"); var cap = Get<TMP_Text>(v, "cancelKey");
            At(ok, 1520, by, 200, 46); At(cancel, 1730, by, 158, 46); At(cap.transform.parent, 1834, by + 11, 37.2f, 24);
            Text(Get<TMP_Text>(v, "okLabel"), action, 1620, by + 30, DeskFont.LfBold, 18, 0, 1, go ? GoInk : Red); Text(Get<TMP_Text>(v, "cancelLabel"), Loc.T("Vazgeç"), 1748, by + 30, DeskFont.LfSemiBold, 17, 0, 0, Ink);
            Text(cap, "Esc", 1852.6f, by + 28, DeskFont.PlexMonoSemiBold, 14, 0, 1, Mute); Assert.AreEqual(SteelPartGraphic.PartKind.Key, cap.transform.parent.GetComponent<SteelPartGraphic>().Kind);
            Assert.AreEqual(go ? SteelPartGraphic.PartKind.Go : (SteelPartGraphic.PartKind?)null, ok.GetComponent<SteelPartGraphic>()?.Kind);
            foreach (var b in go ? new[] { cancel } : new[] { ok, cancel }) Assert.AreEqual((false, SteelPanelGraphic.StripKind.None), (b.GetComponent<SteelPanelGraphic>().Screws, b.GetComponent<SteelPanelGraphic>().Strip), b.name + " küçük panel vidasız");
            foreach (var b in new[] { ok, cancel }) Assert.AreEqual((Selectable.Transition.None, Navigation.Mode.None), (b.transition, b.navigation.mode), b.name);
        }

        /// <summary>Tek satır, panel R08'in yerinde (1504, 912, 400 × 152).</summary>
        [Test]
        public void EndConfirm_SitsWhereTheDesignDrawsIt()
        {
            WithHud(() =>
            {
                hud.Render(Vm(true, false, Idle)); Frame(end, 912, 152, "HAKKI DURAN BİRİM", "EMRİ İLET", true);
                var line = Pool(end, "lines")[0]; Assert.AreEqual("Walter · hareket kullanılmadı", Plain(line)); Look(line, "satır", DeskFont.LfRegular, 17, 0, Ink2);
                Assert.AreEqual(1524, Box(line).xMin, .01f); Assert.AreEqual(912 + 62, Point(line.transform.position).y, .001f);
                Assert.AreEqual(1, Pool(end, "lines").Concat(Pool(end, "strongs")).Count(t => t.gameObject.activeSelf), "başka satır yok"); Assert.IsFalse(retreat.gameObject.activeSelf);
            });
        }

        /// <summary>Boy = 58 + satır × 24 + 70 ve panel alt kenarından (y 1064) büyür; satırların tabanı 62 + i × 24. Panelin kalın bölümü (bugün onu yazan onay yok) yazının
        /// ardından aynı satırda, sığmazsa alt satırdan; uzun satır 360 px'te sarar ve sonraki satırı iter.</summary>
        [Test]
        public void Height_FollowsTheLines_StrongContinuesTheSentence()
        {
            WithHud(() =>
            {
                TMP_Text[] lines = Pool(end, "lines"), strongs = Pool(end, "strongs"); float Base(TMP_Text t) => Point(t.transform.position).y; const string idle = "Walter · hareket kullanılmadı";
                for (int n = 1; n <= 3; n++)
                {
                    hud.Render(Vm(true, false, Enumerable.Repeat(Idle, n).ToArray())); Frame(end, 1064 - (128 + n * 24), 128 + n * 24, "HAKKI DURAN BİRİM", "EMRİ İLET", true);
                    for (int i = 0; i < n; i++) { Assert.AreEqual(Box(end).yMin + 62 + i * 24, Base(lines[i]), .001f); Assert.AreEqual(idle, Plain(lines[i])); Look(lines[i], idle, DeskFont.LfRegular, 17, 0, Ink2); }
                }
                // Paneli ekibin kalabalığından bağımsız: altı satıra kadar, kalın bölümüyle
                void Show(params RaidConfirmLine[] body) => end.Render(RaidConfirmText.EndTitle, Loc.T("EMRİ İLET"), body);
                var plain = Line("Walter oynamadı.");
                for (int n = 1; n <= 6; n++) { Show(Enumerable.Repeat(plain, n).ToArray()); Frame(end, 1064 - (128 + n * 24), 128 + n * 24, "HAKKI DURAN BİRİM", "EMRİ İLET", true); }
                Show(Line("Agnes oynamadı.", "Emir geri alınmaz.")); Frame(end, 912, 152, "HAKKI DURAN BİRİM", "EMRİ İLET", true); Look(strongs[0], "kalın bölüm", DeskFont.LfBold, 17, 0, Ink);
                Assert.AreEqual(("Agnes oynamadı.", "Emir geri alınmaz."), (Plain(lines[0]), Plain(strongs[0]))); Assert.AreEqual(Base(lines[0]), Base(strongs[0]), .001f);
                float gap = Box(strongs[0]).xMin - (1524 + lines[0].GetPreferredValues("Agnes oynamadı.").x); Assert.That(gap, Is.InRange(3f, 6f), "arada bir boşluk");

                Show(Line("Agnes ile Walter'ın yürüyüşü duruyor.", "Emir geri alınmaz."), plain); Assert.AreEqual(128 + 3 * 24, end.Height, "sığmayan kalın bölüm alt satırda");
                Assert.AreEqual(Base(lines[0]) + 24, Base(strongs[0]), .001f); Assert.AreEqual(1524, Box(strongs[0]).xMin, .01f); Assert.AreEqual(Base(lines[0]) + 48, Base(lines[1]), .001f);
                Show(Line(null, "Maximilian, Konstantinos, Alessandro oynamadı."), plain); Assert.AreEqual(128 + 3 * 24, end.Height, "uzun satır sarar"); Assert.AreEqual(Base(strongs[0]) + 48, Base(lines[1]), .001f);
            });
        }

        /// <summary>Geri çekilmenin onayı (Ek5-S114, Ek5-V216): GERİ ÇEKİL'in altında, üst kenarı 132'de kalır; solda çelik zeminde kırmızı yazılı GERİ ÇEKİL. Geri al ve
        /// EMRİ İLET yerinde durur, üstteki düğme ikinci basışı bekler. Metni baskının türünden; iki dilde de 360 px'te sarar.</summary>
        [Test]
        public void RetreatConfirm_OpensUnderItsButton_WithTheRaidsOwnText()
        {
            WithHud(() =>
            {
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(lang);
                    foreach (var (set, body) in new (Action<RaidViewModel>, string)[]
                    {
                        (v => { }, "Ekip binadan çıkar; operasyon başarısız sayılır. Hedef dolaplar ayakta kalır."), (v => v.IsLootMission = true, "Ekip binadan çıkar; operasyon başarısız sayılır. İkmal kasası geride kalır."),
                        (v => { v.BlueprintWing = 1; v.IsLootMission = true; }, "Ekip binadan çıkar; operasyon başarısız sayılır. Yerde yatanlar ölür."), (v => { v.BlueprintWing = 1; v.RetreatBody = FacilityDefenseRaidText.RetreatBody(2); }, null),
                    })
                    {
                        var vm = Vm(armed: true); set(vm); hud.Render(vm); string want = body == null ? vm.RetreatBody : DeskLoc.Instance.T(body); var line = Pool(retreat, "lines")[0];
                        Assert.AreEqual(want, Plain(line), lang + ""); int rows = Mathf.RoundToInt((retreat.Height - 128) / 24f); Assert.AreEqual(Mathf.CeilToInt(line.GetPreferredValues(line.text, 360, float.PositiveInfinity).y / 24), rows); Assert.That(rows, Is.InRange(2, 3), want);
                        Frame(retreat, 132, 128 + rows * 24, Loc.T("GERİ ÇEKİL"), Loc.T("GERİ ÇEKİL"), false); Look(line, want, DeskFont.LfRegular, 17, 0, Ink2);
                        Assert.IsFalse(end.gameObject.activeSelf); Assert.IsTrue(PersonCardProbe.Get<RaidCommandView>(hud, "command").gameObject.activeSelf, "komut düğmeleri yerinde");
                    }
                }
                hud.Render(Vm()); Assert.IsFalse(end.gameObject.activeSelf || retreat.gameObject.activeSelf); Assert.AreEqual(0, retreat.Height);
                foreach (var over in new[] { Vm(true, false, Idle), Vm(armed: true) }) { over.Finished = true; hud.Render(over); Assert.IsFalse(end.gameObject.activeSelf || retreat.gameObject.activeSelf, "sonuç kartı açıkken onay yok"); }
            });
        }

        /// <summary>İki dilde, adı en uzun üçlüde ve her hâlde yazı panelin içinde: başlık ONAY'a, düğme yazısı kenarına, satır 360 px'e sığar ya da sarar; panel ekranda kalır.</summary>
        [Test]
        public void Texts_FitInBothLanguages()
        {
            WithHud(() =>
            {
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(lang);
                    var unused = Vm(true, false, Unused("Maximilian", true, true, 3), Unused("Konstantinos", true, false, 2), Unused("Alessandro", false, true, 1));
                    foreach (var vm in new[] { unused, Vm(true, false, Idle), Vm(armed: true) })
                    {
                        hud.Render(vm); var v = vm.EndConfirm ? end : retreat; var box = Box(v); string what = lang + " " + Get<TMP_Text>(v, "title").text;
                        Assert.IsTrue(box.yMin >= 132 && box.yMax <= 1064, what + " " + box);
                        foreach (var t in v.GetComponentsInChildren<TMP_Text>())
                        {
                            t.ForceMeshUpdate(); float left = Point(t.transform.TransformPoint(t.textBounds.min)).x, right = Point(t.transform.TransformPoint(t.textBounds.max)).x;
                            Assert.IsTrue(left >= box.xMin + 14 && right <= box.xMax - 14, what + ": " + t.text + " " + left + "–" + right);
                        }
                        var title = Get<TMP_Text>(v, "title"); var mark = Get<TMP_Text>(v, "mark"); Assert.LessOrEqual(1524 + title.GetPreferredValues(title.text).x + 10, 1886 - mark.GetPreferredValues(mark.text).x, what);
                        foreach (var (b, label, pad) in new[] { ("ok", "okLabel", 8f), ("cancel", "cancelLabel", 8f) }) { var t = Get<TMP_Text>(v, label); float right = Point(t.transform.TransformPoint(t.textBounds.max)).x; Assert.LessOrEqual(right + pad, b == "ok" ? Box(Get<Button>(v, b)).xMax : 1834, what + " " + t.text); }
                        var rows = Pool(v, "lines").Concat(Pool(v, "strongs")).Where(t => t.gameObject.activeSelf).OrderBy(t => Point(t.transform.position).y).ToArray();
                        Assert.LessOrEqual(Point(rows.Last().transform.TransformPoint(rows.Last().textBounds.min)).y, box.yMax - 60, what + " son satır düğmelere değmez");
                    }
                }
            });
        }

        static RaidUnusedModel Unused(string name, bool move, bool ability, int order) => new RaidUnusedModel { Letter = 'T', Name = name, Move = move, Ability = ability, ThreatOrder = order };

        /// <summary>Hakkı duran birimin onayı (Ek5-S28): başlığı ve satırları bugünkü metinler; vuracak makine ikinci satırda.</summary>
        [Test]
        public void UnusedRights_AreListedByName()
        {
            WithHud(() =>
            {
                var vm = Vm(true); vm.Turn = 2; vm.Unused = new[] { Unused("Agnes", true, true, 2), Unused("Walter", true, false, 0), Unused("Quinn", false, true, 0) };
                hud.Render(vm); Frame(end, 1064 - (128 + 4 * 24), 128 + 4 * 24, "HAKKI DURAN BİRİM", "EMRİ İLET", true);
                CollectionAssert.AreEqual(new[] { "Agnes · hareket + yetenek kullanılmadı\n#2 dron onu vuracak · −1", "Walter · hareket kullanılmadı", "Quinn · yetenek kullanılmadı" }, Pool(end, "lines").Where(t => t.gameObject.activeSelf).Select(Plain));
            });
        }

        /// <summary>Emrin onayı açıkken Geri al ile EMRİ İLET gizli, inceleme kartı panelin 12 px üstünde; kapanınca ikisi de eski yerinde. Rehberin notu da alttaysa yüksek olanın
        /// üstünde. Rehberin <c>raid.end</c> işareti onay açıkken panelin düğmesindedir.</summary>
        [Test]
        public void EndConfirm_ReplacesTheCommandButtons_AndLiftsTheInspectCard()
        {
            WithHud(() =>
            {
                var command = PersonCardProbe.Get<RaidCommandView>(hud, "command"); var card = PersonCardProbe.Get<RaidInspectCardView>(hud, "inspectCard"); var hover = new RaidInspectorModel { Title = "Robot", Hp = 2, Max = 2 };
                string Anchor() => hud.GetComponentsInChildren<TutorialAnchor>().Single(a => a.Id == "raid.end").transform.parent.name;
                RaidViewModel With(RaidViewModel vm) { vm.HoverCard = hover; return vm; }
                hud.Render(With(Vm())); float own = Box(card).yMax; Assert.AreEqual(960, own, .01f); Assert.AreEqual("Command", Anchor()); Assert.IsTrue(card.GetComponentInChildren<SteelPanelGraphic>().raycastTarget);
                hud.Render(With(Vm(true, false, Idle))); Assert.IsFalse(command.gameObject.activeSelf); Assert.AreEqual(912 - 12, Box(card).yMax, .01f); Assert.AreEqual("End confirm", Anchor()); Assert.IsFalse(card.GetComponentInChildren<SteelPanelGraphic>().raycastTarget, "tahtaya bindiği yerde tıkı geçirir");
                hud.Render(With(Vm(true, false, Idle, Idle, Idle))); Assert.AreEqual(864 - 12, Box(card).yMax, .01f);
                card.StandOn(500); Assert.AreEqual(1080 - 500, Box(card).yMax, .01f, "yüksek olan not"); hud.Render(With(Vm())); Assert.AreEqual(1080 - 500, Box(card).yMax, .01f); card.StandOn(0);
                Assert.AreEqual(own, Box(card).yMax, .01f); Assert.IsTrue(command.gameObject.activeSelf); Assert.AreEqual("Command", Anchor());
                hud.Render(With(Vm(armed: true))); Assert.AreEqual(own, Box(card).yMax, .01f, "geri çekilmenin onayı köşeye dokunmaz"); Assert.AreEqual("Command", Anchor());
            });
        }

        /// <summary>Sağ alttaki rehber notu emrin onayı açıkken gizli; sol alttaki kalır, geri çekilmenin onayı notu etkilemez. KURALLAR'ınki
        /// <see cref="RaidRulesCardTests"/>'te.</summary>
        [Test]
        public void GuideNote_HidesOnlyBesideTheEndConfirm()
        {
            var selected = Vm(true); selected.UnitCard = new RaidTeamModel();
            Assert.IsFalse(SiginakTutorial.NoteHidden(null, true)); Assert.IsFalse(SiginakTutorial.NoteHidden(Vm(true), false), "sol altta"); Assert.IsTrue(SiginakTutorial.NoteHidden(Vm(true), true), "İLK KEZ"); Assert.IsTrue(SiginakTutorial.NoteHidden(selected, false), "kişi kartı açık");
            Assert.IsFalse(SiginakTutorial.NoteHidden(Vm(armed: true), true)); Assert.IsFalse(SiginakTutorial.NoteHidden(Vm(), true));
        }

        // ------------------------------------------------------------------ akış: aynı anda tek onay

        static void WithSource(Action<LiveRaidDataSource> body, Baskin.BState state = null)
        {
            var root = new GameObject("Onay kaynağı"); root.SetActive(false);
            try { var source = root.AddComponent<LiveRaidDataSource>(); source.OpenForValidation(state ?? Baskin.Create(new RaidParams { Seed = 11 })); body(source); }
            finally { Object.DestroyImmediate(root); }
        }

        /// <summary>Perde kalktı, düğmeler onay açıkken basılır: aynı anda tek onay açıktır; kurallar kartı ikisinin de yerinde olduğundan onunla birlikte durmaz; başka bir komut
        /// onayı kapatır, turu ya da baskını bitirmez. Telsiz kaydı emrin onayıyla birlikte açık kalır (Ek5-E9).</summary>
        [Test]
        public void OneConfirmAtATime()
        {
            WithSource(s =>
            {
                (bool end, bool retreat, string panel) Now() => (s.Current.EndConfirm, s.Current.RetreatArmed, s.Current.OpenPanel);
                s.EndTurn(); Assert.AreEqual((true, false, (string)null), Now()); s.Retreat(); Assert.AreEqual((false, true, (string)null), Now(), "geri çekilme emrin onayını kapatır"); s.EndTurn(); Assert.AreEqual((true, false, (string)null), Now(), "emir geri çekilmenin onayını kapatır");
                Assert.IsFalse(s.State.Retreated); Assert.AreEqual("player", s.State.Phase);
                s.Panel("rules"); Assert.AreEqual((false, false, "rules"), Now()); s.EndTurn(); Assert.AreEqual((true, false, (string)null), Now()); s.Cancel(); Assert.AreEqual((false, false, (string)null), Now());
                s.Panel("rules"); s.Retreat(); Assert.AreEqual((false, true, (string)null), Now()); s.Panel("rules"); Assert.AreEqual((false, false, "rules"), Now()); s.Panel("rules");
                s.Panel("log"); s.EndTurn(); Assert.AreEqual((true, false, "log"), Now(), "telsiz kaydı açık kalır"); s.Cancel();
                foreach (var (what, act) in new (string, Action)[] { ("seçmek", () => s.Select('T')), ("yetenek", s.Arm), ("bırakmak", s.ClearSelection) }) { s.Retreat(); Assert.IsTrue(s.Current.RetreatArmed, what); act(); Assert.AreEqual((false, false), (s.Current.EndConfirm, s.Current.RetreatArmed), what); }
                Assert.IsFalse(s.State.Retreated);
            });
        }

        /// <summary>Geri çekilmenin onayı açıkken Enter etkisiz (Ek5-S120 b); emrin onayı açıkken ve onay yokken turu ilerletir.</summary>
        [Test]
        public void Enter_DoesNothingWhileTheRetreatIsAsked()
        {
            Assert.IsTrue(RaidHudView.EnterWorks(null)); Assert.IsTrue(RaidHudView.EnterWorks(Vm())); Assert.IsTrue(RaidHudView.EnterWorks(Vm(true))); Assert.IsFalse(RaidHudView.EnterWorks(Vm(armed: true)));
            WithSource(s =>
            {
                s.Retreat(); Assert.IsFalse(RaidHudView.EnterWorks(s.Current)); s.Cancel(); Assert.IsTrue(RaidHudView.EnterWorks(s.Current), "Esc'ten sonra yine çalışır");
                s.Retreat(); s.Select('T'); Assert.IsTrue(RaidHudView.EnterWorks(s.Current), "başka komut onayı kapatır");
            });
        }

        /// <summary>Alt basılıyken Enter emri iletmez (Ek5-S108 b): tam ekranı açıp kapatan Alt + Enter turu bitirmesin. Enter yoksa ya da geri çekilmenin onayı açıksa zaten iletmez.</summary>
        [Test]
        public void SendsOrder_EnterAlone_NotWithAlt()
        {
            var states = new (string name, RaidViewModel vm, bool works)[]
            {
                ("baskın yok", null, true), ("oyuncunun sırası", Vm(), true), ("EMRİ İLET onayı", Vm(true), true), ("geri çekilme onayı", Vm(armed: true), false),
                ("sonuç kartı", new RaidViewModel { Finished = true }, true), ("makine evresi", new RaidViewModel { Phase = "enemy", Locked = true }, true),
            };
            foreach (var (name, vm, works) in states)
            {
                Assert.AreEqual(works, RaidHudView.SendsOrder(true, false, vm), name + " · Enter");
                Assert.IsFalse(RaidHudView.SendsOrder(true, true, vm), name + " · Alt + Enter");
                Assert.IsFalse(RaidHudView.SendsOrder(false, true, vm), name + " · yalnız Alt");
                Assert.IsFalse(RaidHudView.SendsOrder(false, false, vm), name + " · tuş yok");
            }
        }

        /// <summary>Hakkı duran birim yalnız Core'un hâlâ yürütebileceği ya da yeteneğini kullandırabileceği uzmandır (Ek5-S121 b): yeteneğini kullanmış uzman yürüyemez, sorulmaz;
        /// suda yürüyüş sayılır, yetenek sayılmaz. Emrin sorusu ile onayın satırları aynı kuraldan.</summary>
        [Test]
        public void UnusedRights_AreOnlyTheOnesCoreStillAllows()
        {
            var room = FacilityMovesTestKit.AttackRoom().B; var team = room.Units.Where(Baskin.IsSpecialist).ToArray(); foreach (var u in room.Units) { u.Moved = false; u.Acted = true; }
            WithSource(s => { s.EndTurn(); Assert.IsFalse(s.Current.EndConfirm, "yeteneğini kullanan yürüyemez"); Assert.AreNotEqual("player", s.State.Phase, "sormadan biter"); }, room.Clone());
            team[0].Acted = false; team[1].Moved = true; team[1].Acted = false;
            WithSource(s =>
            {
                s.EndTurn(); Assert.IsTrue(s.Current.EndConfirm); Assert.AreEqual("player", s.State.Phase);
                CollectionAssert.AreEquivalent(new[] { (true, true), (false, true) }, s.Current.Unused.Select(u => (u.Move, u.Ability)));
                foreach (var row in s.Current.Unused) { var u = s.State.Units.Single(x => Baskin.IsSpecialist(x) && Baskin.UnitKey(s.State, x) == row.Letter); Assert.AreEqual((Baskin.CanMove(s.State, u), Baskin.CanAct(s.State, u)), (row.Move, row.Ability), row.Name); }
            }, room.Clone());
            team[1].Acted = true; room.Ev = new Baskin.EvState { Id = "bolme" }; Baskin.CellAt(room, team[0].X, team[0].Y).Flood = true;
            WithSource(s => { s.EndTurn(); Assert.AreEqual((true, false), (s.Current.Unused.Single().Move, s.Current.Unused.Single().Ability), "suda yalnız yürüyüş"); }, room.Clone());
        }

        /// <summary>Tur sınırı yok (20 Aralık 2026): EMRİ İLET'in sorusu yalnız duran haktandır (22 Aralık 2026'dan beri bir de kapıda çıkmayan
        /// kişiden; kaçışta ekip kapıdan uzağa alınır). Herkes oynadıysa kaçıncı tur olursa olsun, kaçışta da, örnek tahtada da sormadan biter.</summary>
        [Test]
        public void EndTurn_NeverAsksAboutTheClock()
        {
            foreach (bool escape in new[] { false, true })
            {
                var room = FacilityMovesTestKit.AttackRoom().B; foreach (var u in room.Units) u.Moved = u.Acted = true;
                room.Turn = 40; room.Escape = escape;
                foreach (var u in room.Units.Where(v => v.Side == 'p' && Baskin.IsGateTile(room, v.X, v.Y)))
                {
                    var t = Enumerable.Range(0, Baskin.N * Baskin.N).Select(k => new Baskin.Pt(k % Baskin.N, k / Baskin.N)).First(p =>
                        Baskin.CellAt(room, p.X, p.Y).T == "floor" && Baskin.CellAt(room, p.X, p.Y).O == null && !Baskin.IsGateTile(room, p.X, p.Y) && Baskin.UnitAt(room, p.X, p.Y) == null);
                    u.X = t.X; u.Y = t.Y;
                }
                WithSource(s => { s.EndTurn(); Assert.IsFalse(s.Current.EndConfirm); Assert.IsNull(RaidConfirmText.End(s.Current)); Assert.AreNotEqual("player", s.State.Phase, "sormadan biter"); }, room);
            }
            var old = Baskin.Create(new RaidParams { Seed = 11 }); foreach (var u in old.Units) u.Moved = u.Acted = true; old.Turn = 40;
            WithSource(s => { s.EndTurn(); Assert.IsFalse(s.Current.EndConfirm); Assert.AreNotEqual("player", s.State.Phase); }, old);
        }
    }
}
