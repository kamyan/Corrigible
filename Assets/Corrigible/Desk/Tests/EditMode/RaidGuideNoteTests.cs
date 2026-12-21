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
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-E8a · baskının rehber notu (<see cref="RaidGuideNoteView"/>, RaidHud.prefab › Guide note; PROMPT_rev6_ek5.md §3.7 "Rehber notu") ve HUD
    /// hedefini gösteren işaretçinin baskın kipi (<see cref="TutorialPointerView"/>, Ek5-S112 (a)). Beklenen yerler ve renkler tasarımın çiziminden
    /// (<c>kaynak/three/b7/ui7.js</c>, R01 sol altta, R06 sağ altta) elle yazılıdır. Sahnesiz.
    /// </summary>
    public sealed class RaidGuideNoteTests
    {
        const string Prefabs = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/";
        const string Yellow = "F5D646", Ink = "E9EDEB", Second = "AEB8BC", Mute = "8A959A";
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        RectTransform screen; RaidHudView hud; RaidGuideNoteView note; RaidInspectCardView card;

        /// <summary>1920 × 1080'lik boş ekran, içinde HUD'un kopyası; dil sonra geri konur.</summary>
        void WithHud(Action body)
        {
            var canvas = new GameObject("Rehber tuvali", typeof(Canvas)); var lang = DeskLoc.Instance.Lang;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                screen = (RectTransform)new GameObject("Ekran", typeof(RectTransform)).transform; screen.SetParent(canvas.transform, false); screen.sizeDelta = new Vector2(1920, 1080);
                hud = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "RaidHud.prefab"), screen, false).GetComponent<RaidHudView>();
                var root = (RectTransform)hud.transform; root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero; root.localScale = Vector3.one;
                note = hud.GuideNote; card = PersonCardProbe.Get<RaidInspectCardView>(hud, "inspectCard"); typeof(RaidGuideNoteView).GetMethod("Awake", Private).Invoke(note, null);
                body();
            }
            finally { DeskLoc.Instance.SetLanguage(lang); Object.DestroyImmediate(canvas); }
        }

        T Get<T>(string field) where T : Object => PersonCardProbe.Get<T>(note, field);
        TMP_Text Text(string field) => Get<TMP_Text>(field);
        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <summary>Nesnenin kutusu ekranda: sol üst köşeden, y aşağı (tasarımın ekseni).</summary>
        Rect Box(Component on)
        {
            var c = new Vector3[4]; ((RectTransform)on.transform).GetWorldCorners(c); Vector2 a = Point(c[1]), b = Point(c[3]); return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        Vector2 Point(Vector3 world) { Vector2 p = screen.InverseTransformPoint(world); return new Vector2(p.x - screen.rect.xMin, screen.rect.yMax - p.y); }

        /// <summary>Yazının mürekkebinin sol ve sağ ucu.</summary>
        (float left, float right) Span(TMP_Text t) { t.ForceMeshUpdate(); return (Point(t.transform.TransformPoint(t.textBounds.min)).x, Point(t.transform.TransformPoint(t.textBounds.max)).x); }

        void At(Component on, float x, float y, float w, float h)
        {
            var r = Box(on); string what = on.name + " " + r;
            Assert.AreEqual(x, r.x, .05f, what); Assert.AreEqual(y, r.y, .05f, what); Assert.AreEqual(w, r.width, .05f, what); Assert.AreEqual(h, r.height, .05f, what);
        }

        void Written(string field, string s, float x, float baseline, DeskFont font, float px, float spacing, string hex)
        {
            var t = Text(field); var at = Point(t.transform.position);
            Assert.AreEqual(s, Plain(t)); Assert.AreEqual(x, at.x, .05f, s + " x"); Assert.AreEqual(baseline, at.y, .001f, s + " tabanı"); Assert.AreEqual(px, t.fontSize, 1e-3f, s); Assert.AreEqual(spacing, t.characterSpacing * px / 100, 1e-3f, s + " harf aralığı");
            Assert.AreSame(DeskTheme.Active.Font(font), t.font, s); Assert.AreEqual(hex, Hex(t.color), s); Assert.AreEqual(VerticalAlignmentOptions.Baseline, t.verticalAlignment, s); Assert.AreSame(RaidTheme.Active.steelText.For(t.font, t.color), t.fontSharedMaterial, s + " malzemesi");
        }

        static string Plain(TMP_Text t) => System.Text.RegularExpressions.Regex.Replace(t.text, "<[^>]+>", "");

        static TutorialNoteData Intent() => new TutorialNoteData
        {
            Head = "REHBER", Step = "ADIM 12/35", Title = "MAKİNELERİN NİYETİ", Body = "Makinenin üstüne gel: canı ve sırası açılır. Kırmızı ok vuracağı kareyi gösterir. Bütün sıra için Alt.",
            ShowOk = true, Ok = "SONRAKİ", Skip = "EĞİTİMİ BİTİR",
        };

        static TutorialNoteData FirstTime() => new TutorialNoteData { Head = "REHBER", Step = "İLK KEZ", Title = "YÜK", Body = "Yüklüyken hareket 2 kare. Yükü kapıya getiren baskını bitirir.", ShowOk = true, Ok = "ANLADIM" };

        /// <summary>R01 (sol alt, bilgi adımı) ve R06 (sağ alt, İLK KEZ) tasarımın yerlerinde. Yazının tabanı ve köşesi ui7.js'ten; boy 96 + satır × 25 + 46.</summary>
        [Test]
        public void Note_SitsWhereTheDesignDrawsIt_OnBothSides()
        {
            WithHud(() =>
            {
                Assert.IsFalse(note.gameObject.activeSelf, "rehber yazana dek kapalı"); Assert.AreSame(hud.transform, note.transform.parent, "köşelerin grubunda değil: baskın bitince de okunur");
                note.Show(Intent(), false);
                At(note, 16, 872, 420, 192); var panel = Get<SteelPanelGraphic>("panel"); Assert.IsTrue(panel.Screws); Assert.AreEqual(SteelPanelGraphic.StripKind.Guide, panel.Strip); Assert.IsFalse(panel.Selected); Assert.IsTrue(panel.raycastTarget, "tahtaya geçirmez");
                Written("head", "REHBER", 36, 902, DeskFont.PlexMonoSemiBold, 14, 2, Mute); Written("title", "MAKİNELERİN NİYETİ", 36, 934, DeskFont.PlexMonoSemiBold, 18, 1.5f, Ink);
                Written("step", "ADIM 12/35", 418 - 2, 902, DeskFont.PlexMonoSemiBold, 14, 2, Yellow); Assert.AreEqual(HorizontalAlignmentOptions.Right, Text("step").horizontalAlignment);
                Written("body", Intent().Body, 36, 966, DeskFont.LfRegular, 17, 0, Second); var body = Text("body"); body.ForceMeshUpdate(); Assert.AreEqual(2, body.textInfo.lineCount); Assert.AreEqual(25, body.textInfo.lineInfo[0].baseline - body.textInfo.lineInfo[1].baseline, .01f, "satır adımı"); Assert.AreEqual(380, body.rectTransform.rect.width, "420 − 40");
                Written("okLabel", "SONRAKİ", 36, 1042, DeskFont.LfBold, 17, 0, Yellow); var skip = Text("skipLabel"); Written("skipLabel", "EĞİTİMİ BİTİR", 416 - skip.GetPreferredValues(skip.text).x, 1042, DeskFont.LfBold, 17, 0, Second);

                note.Show(FirstTime(), true);
                At(note, 1504, 768, 400, 192); Written("head", "REHBER", 1524, 798, DeskFont.PlexMonoSemiBold, 14, 2, Mute); Written("step", "İLK KEZ", 1886 - 2, 798, DeskFont.PlexMonoSemiBold, 14, 2, Yellow); Written("title", "YÜK", 1524, 830, DeskFont.PlexMonoSemiBold, 18, 1.5f, Ink);
                Written("body", FirstTime().Body, 1524, 862, DeskFont.LfRegular, 17, 0, Second); Assert.AreEqual(360, body.rectTransform.rect.width, "400 − 40"); Written("okLabel", "ANLADIM", 1524, 938, DeskFont.LfBold, 17, 0, Yellow);

                foreach (var (text, lines) in new[] { ("Kısa.", 1), ("Bir\niki\nüç\ndört", 4), ("Bir\niki\nüç\ndört\nbeş\naltı\nyedi", 7) })
                    foreach (var right in new[] { false, true })
                    {
                        var d = FirstTime(); d.Body = text; note.Show(d, right); var r = Box(note);
                        Assert.AreEqual(96 + lines * 25 + 46, r.height, 1e-2f, lines + " satır"); Assert.AreEqual(right ? 960 : 1064, r.yMax, 1e-2f, "alt kenarı yerinde");
                    }
                note.Hide(); Assert.IsFalse(note.gameObject.activeSelf);
            });
        }

        /// <summary>Bilgi adımında SONRAKİ (oklu) ve EĞİTİMİ BİTİR, bekleme adımında yalnız EĞİTİMİ BİTİR, İLK KEZ'de yalnız ANLADIM (oksuz). Çizgi yazının
        /// (okla) eninde, tabanın 5 px altında; tık yalnız kendi olayını verir.</summary>
        [Test]
        public void Actions_FollowTheStep_AndAreClickable()
        {
            WithHud(() =>
            {
                var ok = Get<Button>("ok"); var skip = Get<Button>("skip"); var arrow = Get<Image>("okArrow"); string clicked = ""; note.OkClicked += () => clicked += "ileri "; note.SkipClicked += () => clicked += "bitir ";
                (bool ok, bool arrow, bool skip) Open() => (ok.gameObject.activeInHierarchy, arrow.gameObject.activeInHierarchy, skip.gameObject.activeInHierarchy);
                void Line(string line, string label, float extra)
                {
                    var t = Text(label); var r = Box(Get<SteelPartGraphic>(line)); float x = Point(t.transform.position).x, w = t.GetPreferredValues(t.text).x + extra;
                    Assert.AreEqual(Point(t.transform.position).y + 5, r.center.y, .01f, label); Assert.AreEqual(1.5f, r.height, .01f); Assert.AreEqual(x - .75f, r.xMin, .05f); Assert.AreEqual(x + w + .75f, r.xMax, .05f); Assert.AreEqual(Hex(t.color), Hex(Get<SteelPartGraphic>(line).color));
                    var hit = Box(t.transform.parent); Assert.AreEqual(x - 8, hit.xMin, .05f); Assert.AreEqual(x + w + 8, hit.xMax, .05f); Assert.AreEqual(36, hit.height, .01f); Assert.Greater(hit.yMax, r.yMax, "çizgi kutunun içinde"); Assert.IsTrue(t.transform.parent.GetComponent<Image>().raycastTarget);
                }
                foreach (var right in new[] { false, true })
                {
                    note.Show(Intent(), right); Assert.AreEqual((true, true, true), Open(), "bilgi adımı"); Line("okLine", "okLabel", 20.5f); Line("skipLine", "skipLabel", 0);
                    Assert.AreEqual(Yellow, Hex(arrow.color)); Assert.IsFalse(Box(ok).Overlaps(Box(skip))); Assert.IsFalse(Text("okLabel").text.Contains("→"), "ok yazıda değil: ayrı doku");
                    ok.onClick.Invoke(); Assert.AreEqual("ileri ", clicked); skip.onClick.Invoke(); Assert.AreEqual("ileri bitir ", clicked); clicked = "";

                    var wait = Intent(); wait.ShowOk = false; note.Show(wait, right); Assert.AreEqual((false, false, true), Open(), "bekleme adımı"); Line("skipLine", "skipLabel", 0); Assert.AreEqual(right ? 1884 : 416, Box(skip).xMax - 8, .05f, "sağda kalır"); Assert.AreEqual(Second, Hex(Text("skipLabel").color));
                    note.Show(FirstTime(), right); Assert.AreEqual((true, false, false), Open(), "İLK KEZ"); Line("okLine", "okLabel", 0);
                }
                // SONRAKİ'nin oku yazının sağ ucundan 5,4 px sonra, tabanın 6,6 px üstünden (R01: çizgisi y 1039)
                note.Show(Intent(), false); var label = Text("okLabel"); At(arrow, 36 + label.GetPreferredValues("SONRAKİ").x + 5.4f, 1042 - 6.6f, 13.2f, 7.6f);
            });
        }

        /// <summary>Ek5-V207: not sağ alttayken inceleme kartı onun 12 px üstünde durur (boyu değişince de), not solda ya da kapalıyken kendi yerinde.</summary>
        [Test]
        public void InspectCard_StandsOnTheNote_OnlyOnTheRight()
        {
            WithHud(() =>
            {
                void Hover() => hud.Render(new RaidViewModel { Turn = 1, Phase = "player", HoverCard = new RaidInspectorModel { Title = "F5", Rows = new[] { new RaidCardRow { Text = "3 kare · güvenli" } } } });
                Hover(); At(card, 1504, 872, 400, 88);
                note.Show(FirstTime(), true); At(card, 1504, 768 - 12 - 88, 400, 88); Hover(); At(card, 1504, 668, 400, 88);
                var tall = FirstTime(); tall.Body = "Bir\niki\nüç\ndört"; note.Show(tall, true); At(card, 1504, 718 - 12 - 88, 400, 88); Assert.AreEqual(12, Box(note).yMin - Box(card).yMax, .01f);
                var face = card.GetComponent<SteelPanelGraphic>(); Assert.IsFalse(face.raycastTarget, "yükselince tahtanın karesine binebilir: üstüne gelmeyi kesmez"); Assert.IsFalse(card.GetComponentsInChildren<Graphic>().Any(g => g.raycastTarget));
                note.Show(Intent(), false); At(card, 1504, 872, 400, 88); note.Show(FirstTime(), true); note.Hide(); At(card, 1504, 872, 400, 88); Assert.IsTrue(face.raycastTarget, "kendi yerinde tıkı tutar");
            });
        }

        /// <summary>Ek5-V207, Ek5-E8b, Ek5-E9: sol alt boşsa not solda; seçili kişinin kartı ya da saha günlüğü açıkken ya da not İLK KEZ ise sağda. Baskın
        /// bitince ikisi de kapanır, not solda kalır. Kurala uyan not kişi kartına, inceleme kartına, TUR paneline ve düğmelere değmez.</summary>
        [Test]
        public void Side_IsLeft_UntilThePersonCardOrAFirstNoteTakesIt()
        {
            WithHud(() =>
            {
                var person = PersonCardProbe.Card(hud);
                RaidViewModel Vm(bool selected, bool finished = false)
                {
                    var team = new[] { new RaidTeamModel { Letter = 'T', Person = "Agnes", Role = "Teknisyen", Hp = 3, Max = 3, MoveRange = 4, Power = 1 } };
                    return new RaidViewModel { Turn = 1, Phase = finished ? "won" : "player", Finished = finished, Team = team, UnitCard = selected ? team[0] : null, UnitRows = new[] { new RaidCardRow { Text = "Hareket" }, new RaidCardRow { Text = "Sabotaj" } }, HoverCard = new RaidInspectorModel { Title = "F5", Rows = new[] { new RaidCardRow { Text = "3 kare · güvenli" } } } };
                }
                Assert.IsFalse(SiginakTutorial.NoteOnRight(null, false), "henüz yayım yok"); Assert.IsTrue(SiginakTutorial.NoteOnRight(null, true));
                var log = PersonCardProbe.Get<RaidFieldLogView>(hud, "fieldLog");
                foreach (var logged in new[] { false, true })
                foreach (var (selected, first, right) in new[] { (false, false, logged), (true, false, true), (false, true, true), (true, true, true) })
                {
                    var vm = Vm(selected); string at = "kişi " + selected + ", günlük " + logged + ", ilk kez " + first;
                    if (logged) vm.FieldLog = new RaidFieldLogModel { Record = true, Lines = Enumerable.Range(1, 30).Select(i => new RaidFieldLogLine { Text = "satır " + i, Tone = RaidFieldLogTone.Old }).ToArray() };
                    hud.Render(vm); Assert.AreEqual(logged, log.gameObject.activeInHierarchy, at);
                    Assert.AreEqual(right, SiginakTutorial.NoteOnRight(vm, first), at); Assert.AreEqual(selected && !logged, person.gameObject.activeInHierarchy, at + ": sol altta tek panel");
                    note.Show(first ? FirstTime() : Intent(), right); Assert.AreEqual(right ? 1504 : 16, Box(note).x, .05f, at);
                    foreach (var other in new Component[] { person, log, card, PersonCardProbe.Get<RaidTurnPanelView>(hud, "turnPanel"), PersonCardProbe.Get<RaidCommandView>(hud, "command") }) if (other.gameObject.activeInHierarchy) Assert.IsFalse(Box(other).Overlaps(Box(note)), at + ": " + other.name);
                }
                Assert.IsFalse(SiginakTutorial.NoteOnRight(Vm(true, true), false), "baskın bitti");
            });
        }

        /// <summary>Oyunun bütün baskın adımları ve ilk kez notları (kartsız rehberinkiler de) iki yanda ve iki dilde: metin en çok üç cümle ve dört satır
        /// (Ek5-S118 a), yazılar notun içinde, başlık küçülmez, eylemler çakışmaz; not solda TUR paneline, sağda inceleme kartıyla birlikte sağ üst
        /// düğmelere değmez; EMRİ İLET'i örtmez.</summary>
        [Test]
        public void EveryRaidText_FitsBothSides_TrEn()
        {
            // Önlem yürürlükte: raidTurn en uzun hâliyle (eki yalnız o zaman çıkar)
            var sim = FacilityDeskKit.New(); sim.Facility.Counter.Clear(); foreach (var _ in FacilityCounters.Classes) sim.Facility.Counter.Add(0); sim.Facility.Counter[0] = 1; Assert.AreEqual(1, sim.Countermeasures.Count);
            WithHud(() =>
            {
                hud.Render(new RaidViewModel { Turn = 1, Phase = "player", HoverCard = new RaidInspectorModel { Title = "Bakım robotu", Tone = RaidInspectTone.Ai, Wrench = true, Hp = 2, Max = 2, Rows = new[] { "E4’e vurur · sıra 1", "Bitişik kareye vurur (2 hasar) ya da hasarlı hedef dolabı onarır.", "Zırh" }.Select(x => new RaidCardRow { Text = x }).ToArray() } });
                var turns = PersonCardProbe.Get<RaidTurnPanelView>(hud, "turnPanel"); var top = PersonCardProbe.Get<RaidTopButtonsView>(hud, "topButtons"); var command = PersonCardProbe.Get<RaidCommandView>(hud, "command");
                var steps = PlanningTutorialFlow.Steps.Where(s => s.Id.StartsWith("raid") || s.Id == "result").ToArray(); Assert.AreEqual(10, steps.Length); float highest = float.MaxValue; string which = null; var lines = new List<string>(); var bad = new List<string>();
                var all = steps.Concat(PlanningTutorialFlow.FirstNotes).Select(s => (s.Id, s.Info, First: PlanningTutorialFlow.FirstNotes.Contains(s), Title: (Func<string>)(() => PlanningTutorialFlow.TitleText(s)), Body: (Func<string>)(() => PlanningTutorialFlow.BodyText(s, sim))))
                    .Concat(TutorialFlow.Steps.Where(s => s.Id == "raid" || s.Id == "result").Select(s => (Id: "kartsız " + s.Id, s.Info, First: false, Title: (Func<string>)(() => Loc.T(s.Title)), Body: (Func<string>)(() => TutorialFlow.BodyText(s, sim)))))
                    // Öğretici baskın (Ö6): eğitim odasının tahta metni ve senaryonun notları (inceleme, 21 Aralık 2026: EN tahta metni dört satırı aşıyordu)
                    .Concat(new[] { (Id: "eğitim odası raidBoard", Info: true, First: false, Title: (Func<string>)(() => PlanningTutorialFlow.TitleText(steps[0])), Body: (Func<string>)(() => PlanningTutorialFlow.TutorialBoardBody)) })
                    .Concat(PlanningTutorialFlow.ScriptNotes.Select((n, i) => (Id: "senaryo " + i, Info: false, First: false, Title: (Func<string>)(() => Loc.T(n.Title)), Body: (Func<string>)(() => Loc.T(n.Body)))))
                    // Ö7: baskının yeni İLK KEZ notları (robotlar, binalar, olaylar, bölge kuralları; eski dördü yukarıda)
                    .Concat(FirstTimeCatalog.Raid.Where(e => !e.Legacy).Select(e => (Id: "İLK KEZ " + e.Id, Info: false, First: true, Title: (Func<string>)(() => e.Title(new FirstTimeContext { Sim = sim })), Body: (Func<string>)(() => e.Body(new FirstTimeContext { Sim = sim })))))
                    .ToArray(); Assert.AreEqual(17 + PlanningTutorialFlow.ScriptNotes.Length + FirstTimeCatalog.Raid.Count(e => !e.Legacy), all.Length);
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(lang);
                    Assert.AreEqual(lang == DeskLang.Tr ? "YÜK" : "THE LOAD", PlanningTutorialFlow.TitleText(PlanningTutorialFlow.FirstNotes.Single(n => n.Id == "firstCarrier")));
                    foreach (var s in all)
                        foreach (var right in new[] { false, true })
                        {
                            bool first = s.First; string at = lang + " " + s.Id + (right ? " sağda" : " solda");
                            note.Show(new TutorialNoteData
                            {
                                Head = Loc.T("REHBER"), Step = first ? Loc.T("İLK KEZ") : Loc.F("ADIM {0}/{1}", 35, 35), Title = s.Title(), Body = s.Body(),
                                ShowOk = first || s.Info, Ok = first ? Loc.T("ANLADIM") : Loc.T("SONRAKİ"), Skip = first ? null : Loc.T("EĞİTİMİ BİTİR"),
                            }, right);
                            Rect box = Box(note); Assert.AreEqual(18, Text("title").fontSize, 1e-3f, at + ": başlık küçülmez");
                            foreach (var f in new[] { "head", "step", "title", "body", "okLabel", "skipLabel" })
                            {
                                var t = Text(f); if (!t.gameObject.activeInHierarchy) continue; var (l, r) = Span(t);
                                Assert.GreaterOrEqual(l, box.xMin + 19, at + " " + f); Assert.LessOrEqual(r, box.xMax - 17, at + " " + f); Assert.GreaterOrEqual(t.fontSize, 14, at + " " + f);
                            }
                            var body = Text("body"); body.ForceMeshUpdate(); Assert.AreEqual(96 + body.textInfo.lineCount * 25 + 46, box.height, .01f, at + ": boy satır sayısından");
                            int sentences = System.Text.RegularExpressions.Regex.Matches(s.Body(), @"[.!?](?=\s|$)").Count; lines.Add(at + " " + sentences + " cümle " + body.textInfo.lineCount + " satır");
                            // Bütün aşımlar birlikte yazılır (Ö7: altmışa yakın İLK KEZ notu)
                            if (sentences < 1 || sentences > 3) bad.Add(at + ": " + sentences + " cümle · " + s.Body());
                            if (body.textInfo.lineCount > 4) bad.Add(at + ": " + body.textInfo.lineCount + " satır · " + s.Body());
                            StringAssert.DoesNotContain("’", s.Body(), at);
                            Assert.Less(Span(Text("head")).right, Span(Text("step")).left, at); if (!first && s.Info) Assert.Less(Box(Get<Button>("ok")).xMax, Box(Get<Button>("skip")).xMin, at + ": eylemler");
                            foreach (var other in new Component[] { turns, command, card }) Assert.IsFalse(Box(other).Overlaps(box), at + ": " + other.name);
                            foreach (var b in top.GetComponentsInChildren<Button>()) { Assert.IsFalse(Box(b).Overlaps(box), at + ": " + b.name); Assert.IsFalse(Box(b).Overlaps(Box(card)), at + ": kart " + b.name); }
                            if (right && box.yMin < highest) { highest = box.yMin; which = at; }
                        }
                }
                TestContext.WriteLine("sağ altta en uzun not " + (960 - highest) + " px: " + which + "\n" + string.Join("\n", lines));
                Assert.IsEmpty(bad, string.Join("\n", bad));
            });
        }

        /// <summary>
        /// HUD hedefinin işaretçisi tahtanın rehber sekmesiyle (<see cref="RaidScreenLabel.ShowGuideTab"/>, R01) aynı: kutunun boyu, zemini, yazısının
        /// fontu, puntosu, aralığı, rengi ve yeri. Çerçeve sarı ve düz; masaya dönünce masanın görünüşü geri gelir.
        /// </summary>
        [Test]
        public void RaidPointer_WearsTheBoardsTab_AndLeavesTheTargetReadable()
        {
            // Tahtanın etiketi: çapası 1920 × 1080'in ortasında (RaidLabelStyleTests'teki gibi)
            var board = new RenderTexture(1920, 1080, 0); var camera = new GameObject("Etiket kamerası").AddComponent<Camera>(); camera.transform.position = new Vector3(0, 0, -10); camera.targetTexture = board;
            var layer = new GameObject("Etiket tuvali", typeof(Canvas)).GetComponent<Canvas>(); layer.renderMode = RenderMode.ScreenSpaceOverlay;
            var tile = Object.Instantiate(AssetDatabase.LoadAssetAtPath<RaidScreenLabel>(Prefabs + "RaidScreenLabel.prefab"), layer.transform); tile.Configure(camera, layer, tile.Style.font, 14);
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Corrigible/Desk/Scenes/DeskGame.unity", UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                WithHud(() =>
                {
                    var source = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TutorialPointerView>(true)).Single();
                    var p = Object.Instantiate(source, screen, false); var area = (RectTransform)p.transform; area.anchorMin = Vector2.zero; area.anchorMax = Vector2.one; area.offsetMin = area.offsetMax = Vector2.zero;
                    T On<T>(string n) where T : Object => PersonCardProbe.Get<T>(p, n);
                    void Call(string m) => typeof(TutorialPointerView).GetMethod(m, Private).Invoke(p, null);
                    Call("Awake"); var text = On<TMP_Text>("tagText"); var tag = On<RectTransform>("tag"); var frame = On<Image>("top");
                    string Desk() => string.Join(" ", text.font.name, text.fontSize, text.characterSpacing, text.alignment, Hex(text.color), text.rectTransform.anchorMin, text.rectTransform.anchorMax, text.rectTransform.anchoredPosition, text.rectTransform.sizeDelta, text.fontSharedMaterial.name, tag.sizeDelta, tag.localEulerAngles, frame.color, On<Image>("tagPaper").enabled, p.Corners.All(c => c.enabled));
                    p.Point(default, "BAK"); string desk = Desk();

                    p.SetRaid(true); var paper = tag.GetComponentInChildren<SteelPartGraphic>(); var caption = PersonCardProbe.Get<TMP_Text>(tile, "caption");
                    Assert.AreEqual(SteelPartGraphic.PartKind.GuideTab, paper.Kind); Assert.IsFalse(paper.raycastTarget); Assert.AreEqual(0, paper.transform.GetSiblingIndex(), "yazının arkasında"); Assert.IsFalse(On<Image>("tagPaper").enabled || On<Graphic>("tagPin").gameObject.activeSelf || On<Shadow>("tagShadow").enabled || p.Corners.Any(c => c.enabled), "masanın süsleri kapalı");
                    foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                        foreach (var key in new[] { "BAK", "Q · YETENEK", "EMRİ İLET", "BURAYA BAS", "ÜSTÜNE GEL" })
                        {
                            DeskLoc.Instance.SetLanguage(lang); string s = Loc.T(key); p.Point(default, s); tile.ShowGuideTab(s);
                            Assert.AreEqual(PersonCardProbe.Get<RectTransform>(tile, "root").sizeDelta, tag.sizeDelta, s + ": kutu"); Assert.AreEqual((caption.text, caption.font, caption.fontSize, caption.alignment, Hex(caption.color), caption.fontSharedMaterial), (text.text, text.font, text.fontSize, text.alignment, Hex(text.color), text.fontSharedMaterial), s);
                            Assert.AreEqual(caption.characterSpacing, text.characterSpacing, 1e-4f, s); Assert.AreEqual(caption.rectTransform.anchoredPosition, text.rectTransform.anchoredPosition, s);
                        }
                    Assert.AreEqual(Hex(tile.Style.guideColor), Hex(RaidTheme.Active.Get("labels.ek5.guide.fill"))); Assert.AreEqual(Yellow, Hex(frame.color)); Assert.AreEqual(1, frame.color.a, "çerçeve opak");

                    // Üç HUD hedefi: hücreler, ilk yetenek satırı, EMRİ İLET (ekran px, sol üst)
                    hud.Render(new RaidViewModel { Turn = 1, Phase = "player" });
                    var rows = new Rect(30, 810, 352, 44); var personCard = new Rect(16, 636, 380, 428);
                    var anchors = hud.GetComponentsInChildren<TutorialAnchor>(); Rect Target(string id) => Box(anchors.Single(a => a.Id == id));
                    foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                        foreach (var (id, key) in new[] { (TutorialTargets.RaidTurns, "BAK"), (TutorialTargets.RaidAbility, "Q · YETENEK"), (TutorialTargets.RaidEnd, "EMRİ İLET") })
                        {
                            DeskLoc.Instance.SetLanguage(lang); hud.Render(new RaidViewModel { Turn = 1, Phase = "player" });
                            var target = id == TutorialTargets.RaidAbility ? rows : Target(id); string at = lang + " " + id + " " + target;
                            Vector3 a = screen.TransformPoint(new Vector3(screen.rect.xMin + target.xMin, screen.rect.yMax - target.yMax)), b = screen.TransformPoint(new Vector3(screen.rect.xMin + target.xMax, screen.rect.yMax - target.yMin));
                            p.Point(Rect.MinMaxRect(a.x, a.y, b.x, b.y), Loc.T(key)); Call("LateUpdate");
                            Rect tab = Box(tag), above = Box(frame); Assert.AreEqual(target.xMin - 4, above.xMin, .1f, at); Assert.AreEqual(target.yMin - 4, above.yMin, .1f, at); Assert.AreEqual(target.width + 8, above.width, .1f, at); Assert.AreEqual(3, above.height, .01f, at);
                            Assert.IsTrue(tab.xMin >= 0 && tab.yMin >= 0 && tab.xMax <= 1920 && tab.yMax <= 1080, at + ": sekme ekranda " + tab);
                            if (id != TutorialTargets.RaidEnd) { Assert.AreEqual(above.xMax + 6, tab.xMin, .1f, at); Assert.AreEqual(above.yMin - 20, tab.center.y, .1f, at + ": karedeki gibi köşede"); }
                            else
                            {
                                Assert.AreEqual(above.xMin, tab.xMin, .1f, at); Assert.AreEqual(target.yMin - 14, tab.yMin, .1f, at); Assert.GreaterOrEqual(tab.yMin, 960, at + ": notun ve kartın altında");
                                var command = PersonCardProbe.Get<RaidCommandView>(hud, "command"); var label = PersonCardProbe.Get<TMP_Text>(command, "endLabel"); label.ForceMeshUpdate();
                                Assert.Less(tab.yMax, Point(label.transform.TransformPoint(label.textBounds.max)).y, at + ": yazısı açık"); Assert.IsFalse(tab.Overlaps(Box(PersonCardProbe.Get<SteelPartGraphic>(command, "endKey"))), at + ": Enter açık");
                            }
                            if (id == TutorialTargets.RaidAbility) Assert.GreaterOrEqual(tab.xMin, personCard.xMax - 14, at + ": satırların sağında");
                        }
                    // 21:9 ekran: bu tuval ene bakar, HUD boya sığar; işaret HUD'un ölçeğinde (810 / 1080)
                    screen.sizeDelta = new Vector2(1920, 810); p.Point(new Rect(screen.TransformPoint(new Vector3(-600, 0)), new Vector2(200, 40)), "BAK"); Call("LateUpdate"); Assert.AreEqual(24, Box(tag).height, .01f, "32 × 0,75"); Assert.AreEqual(2.25f, Box(frame).height, .01f); Assert.AreEqual(Box(frame).xMax + 4.5f, Box(tag).xMin, .05f);
                    screen.sizeDelta = new Vector2(1920, 1080);
                    DeskLoc.Instance.SetLanguage(DeskLang.Tr); p.Point(default, "BAK"); p.SetRaid(false); Assert.IsFalse(paper.gameObject.activeSelf); Assert.AreEqual(desk, Desk(), "masaya dönünce eskisi");
                });
            }
            finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true); foreach (var o in new Object[] { layer.gameObject, camera.gameObject, board }) Object.DestroyImmediate(o); }
        }
    }
}
