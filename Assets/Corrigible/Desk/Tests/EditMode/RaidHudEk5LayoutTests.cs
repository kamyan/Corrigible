using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-E13b · Baskın HUD'unun on üç paneli birlikte (PROMPT_rev6_ek5.md §3.7, 1920 × 1080): TUR, TELSİZ İSTASYONLARI (tasarımda yok), sağ üst düğmeler, SIRA, kişi kartı, inceleme
    /// kartı, Geri al + EMRİ İLET, makine paneli, rehberin notu, saha günlüğü, emrin onayı, olay şeridi, sonuç kartı. Hedef dikdörtgenler jetondan
    /// (<c>hud.ek5</c>) hesaplanır; yanındaki sayılar belgeden elle yazılıdır. Bir arada açılabilen paneller iki dilde, en uzun yazılarıyla da
    /// birbirine değmez ve hiçbir yazı panelinden taşmaz. Tek tek panellerin içi kendi testlerinde. Sahnesiz.
    /// </summary>
    public sealed class RaidHudEk5LayoutTests
    {
        static readonly DeskLang[] Langs = { DeskLang.Tr, DeskLang.En };

        /// <summary>HUD'un kopyası; paneller adlarıyla.</summary>
        sealed class Desk
        {
            public RaidPanelsRig R; public RaidResultCardView Result; public Dictionary<string, Component> Panels;
            public T Of<T>(string field) where T : Object => PersonCardProbe.Get<T>(R.Hud, field);

            public Desk(RaidPanelsRig rig)
            {
                R = rig; Result = rig.Panels.GetComponentInChildren<RaidResultCardView>(true);
                var so = new SerializedObject(rig.Hud); so.FindProperty("resultCard").objectReferenceValue = Result; so.ApplyModifiedPropertiesWithoutUndo();
                var top = Of<RaidTopButtonsView>("topButtons"); var command = Of<RaidCommandView>("command");
                T On<T>(Object view, string field) where T : Object => PersonCardProbe.Get<T>(view, field);
                Panels = new Dictionary<string, Component>
                {
                    ["TUR"] = Of<RaidTurnPanelView>("turnPanel"), ["istasyon"] = Of<RaidStationPanelView>("stationPanel"), ["TELSİZ"] = On<UnityEngine.UI.Button>(top, "log"), ["KURALLAR"] = On<UnityEngine.UI.Button>(top, "rules"), ["GERİ ÇEKİL"] = On<UnityEngine.UI.Button>(top, "retreat"),
                    ["SIRA"] = On<SteelPanelGraphic>(top, "orders"), ["kişi"] = Of<RaidPersonCardView>("personCard"), ["inceleme"] = Of<RaidInspectCardView>("inspectCard"),
                    ["Geri al"] = On<UnityEngine.UI.Button>(command, "undo"), ["EMRİ İLET"] = On<UnityEngine.UI.Button>(command, "end"), ["makineler"] = On<SteelPanelGraphic>(command, "machines"),
                    ["rehber"] = rig.Hud.GuideNote, ["günlük"] = Of<RaidFieldLogView>("fieldLog"), ["onay"] = Of<RaidConfirmPanelView>("endConfirm"), ["geri çekilme"] = Of<RaidConfirmPanelView>("retreatConfirm"),
                    ["olay"] = Of<RaidEventStripView>("eventStrip"), ["sonuç"] = Result, ["kurallar kartı"] = rig.Panels.Rules, ["duraklatma"] = rig.Panels.Pause.GetComponentInChildren<SteelPanelGraphic>(true),
                };
            }

            /// <summary>Baskın bitince köşelerin grubu söner (0,2 sn): orada duranlar açık sayılmaz.</summary>
            public Dictionary<string, Rect> Open(RaidViewModel vm) => Panels.Where(p => p.Value.gameObject.activeInHierarchy && (!vm.Finished || !p.Value.transform.IsChildOf(Of<CanvasGroup>("cornerGroup").transform)))
                .ToDictionary(p => p.Key, p => R.Box(p.Value));

            /// <summary>Kaynağın yaptığı gibi yazar: önce görünüm, sonra rehberin notu (yanını <see cref="SiginakTutorial.NoteOnRight"/> seçer), şerit belirmiş.
            /// Önceki hâlin haberi önce söner.</summary>
            public Dictionary<string, Rect> Show(RaidViewModel vm, TutorialNoteData note = null, bool first = false)
            {
                var strip = (RaidEventStripView)Panels["olay"]; R.Hud.Render(RaidPanelsRig.Vm()); strip.Step(10);
                R.Hud.Render(vm); if (note != null) R.Hud.GuideNote.Show(note, SiginakTutorial.NoteOnRight(vm, first)); else R.Hud.GuideNote.Hide();
                strip.Step(.2f); return Open(vm);
            }

            public float Width(string panel, string field) { var t = PersonCardProbe.Get<TMP_Text>(Panels[panel], field); return t.GetPreferredValues(t.text).x; }
        }

        static void With(Action<Desk> body) => RaidPanelsRig.With(r => body(new Desk(r)));

        static float N(string key) => RaidTheme.Active.Number("hud.ek5." + key);
        /// <summary>Sağ kenara dayalı panelin solu: atPx ekranın sağ kenarından.</summary>
        static float Right(string panel, float width) => 1920 - N(panel + ".atPx[0]") - width;
        static Rect Fixed(string key) => new Rect(N(key + ".atPx[0]"), N(key + ".atPx[1]"), N(key + ".sizePx[0]"), N(key + ".sizePx[1]"));
        /// <summary>Alt kenarı yerinde duran, satırı arttıkça yukarı büyüyen panel.</summary>
        static Rect Up(string key, string at, float x, float width, float height) => new Rect(x, 1080 - N(at + "[1]") - height, width, height);
        static float Tall(string key, int rows) => N(key + ".headPx") + rows * N(key + ".stepPx") + N(key + ".footPx");

        /// <summary>Odanın takvimi varsa sekiz tur hücresi, yoksa en dar hâl.</summary>
        static Rect Turn(bool calendar) => new Rect(N("turn.atPx[0]"), N("turn.atPx[1]"), Mathf.Max(N("turn.minWidthPx"), calendar ? N("turn.cellsXPx") + 8 * N("turn.stepPx") + N("turn.padRightPx") : 0), N("turn.heightPx"));
        /// <summary>Üç istasyon, en çok <paramref name="hp"/> can: simge, can kareleri ve aralık sığmazsa panel genişler.</summary>
        static Rect Stations(int hp)
        {
            float pad = N("station.xPx"), gap = N("station.gapPx"), group = Mathf.Max((N("station.widthPx") - 2 * pad) / 3, N("station.pipsXPx") + hp * (N("station.pipPx") + N("station.pipGapPx")) + gap);
            return new Rect(N("station.atPx[0]"), N("station.atPx[1]"), Mathf.Max(N("station.widthPx"), 2 * pad + 3 * group - gap), N("station.heightPx"));
        }
        static Rect Person(int rows) => Up("card", "card.atPx", N("card.atPx[0]"), N("card.widthPx"), N("card.headPx") + rows * N("card.row.stepPx") + N("card.footPx"));
        static Rect Inspect(int rows, float bottom = 0) { var r = Up("inspect", "inspect.atPx", Right("inspect", N("inspect.widthPx")), N("inspect.widthPx"), Tall("inspect", rows)); if (bottom > 0) r.y = bottom - r.height; return r; }
        static Rect Guide(int lines, bool right) { string side = right ? "guide.right" : "guide.left"; float w = N(side + ".widthPx"); return Up("guide", side + ".atPx", right ? Right(side, w) : N(side + ".atPx[0]"), w, Tall("guide", lines)); }
        static Rect Log(int lines) => Up("log", "log.atPx", N("log.atPx[0]"), N("log.widthPx"), Tall("log", lines));
        static Rect Confirm(int lines) => Up("confirm", "confirm.atPx", Right("confirm", N("confirm.widthPx")), N("confirm.widthPx"), Tall("confirm", lines));
        static Rect Event(float text) => new Rect(960 - (text + N("event.padPx")) / 2, N("event.yPx"), text + N("event.padPx"), N("event.heightPx"));
        static Rect Result(params int[] lines) => new Rect(N("result.atPx[0]"), N("result.atPx[1]"), N("result.widthPx"), N("result.headPx") + lines.Sum(n => N("result.row.gapPx") + n * N("result.row.stepPx")) + N("result.footPx"));

        static RaidCardRow Row(string text, string value = null) => new RaidCardRow { Text = text, Value = value };
        static RaidTeamModel Person(char letter, string name, string role) => new RaidTeamModel { Letter = letter, Person = name, Name = name, Role = role, Hp = 2, Max = 4, Armor = 1, MoveRange = 4, Power = 1, Ability = true, Move = true };
        static RaidEventModel News(RaidEventKind kind, int count = 0, int wave = 0, string reason = null) { var e = new RaidEventModel { Kind = kind, Count = count, Wave = wave, Reason = reason }; e.Text = RaidEventText.Of(e); return e; }
        static RaidInspectorModel Machine(params string[] rows) => new RaidInspectorModel { Title = Baskin.UnitTypes["bakim"].Name, Tone = RaidInspectTone.Ai, Wrench = true, Hp = 2, Max = 2, Rows = rows.Select(r => Row(r)).ToArray() };
        static TutorialNoteData Note(string title, string body, bool first) => new TutorialNoteData { Head = Loc.T("REHBER"), Step = first ? Loc.T("İLK KEZ") : Loc.F("ADIM {0}/{1}", 12, 35), Title = title, Body = body, ShowOk = true, Ok = first ? Loc.T("ANLADIM") : Loc.T("SONRAKİ"), Skip = first ? null : Loc.T("EĞİTİMİ BİTİR") };

        static RaidStationModel[] Three(int max, params int[] hp) => hp.Select((h, i) => new RaidStationModel { Hp = h, Max = max, Cell = "B" + (2 + i) }).ToArray();

        /// <summary>Takvimi olan oda (tur hücreleri açık), üç sağlam istasyon.</summary>
        static RaidViewModel Vm(int turn, Action<RaidViewModel> set = null)
        {
            var vm = RaidPanelsRig.Vm(); vm.Turn = turn; vm.TurnEvents = new string[turn + 8]; vm.TurnEventColor = new Color32(0x9B, 0x6B, 0xE6, 255); vm.CanUndo = true; vm.Stations = Three(3, 3, 3, 3);
            vm.Team = new[] { Person('T', "Agnes", Loc.T("Teknisyen")), Person('E', "Walter", Loc.T("EMP uzmanı")), Person('A', "Quinn", Loc.T("Analist")) }; set?.Invoke(vm); return vm;
        }

        static void Pick(RaidViewModel vm, int i, params RaidCardRow[] rows) { vm.UnitCard = vm.Team[i]; vm.UnitRows = rows; }

        /// <summary>
        /// Kartların hâlleri (R01, R02, R04, R06, R08, R09, R10), tasarımın satır sayılarıyla, iki dilde: her panel jetonun dediği dikdörtgende ve bu
        /// belgede yazan yerde; on üç panelin hepsi en az bir kez ölçülür. Takvimsiz odada TUR dar, istasyonsuz örnek tahtada istasyon paneli kapalı.
        /// </summary>
        [Test]
        public void Panels_SitInTheDesignsRectangles([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            With(d =>
            {
                DeskLoc.Instance.SetLanguage(lang); var seen = new HashSet<string>();
                void Check(string card, Dictionary<string, Rect> open, params (string panel, Rect token, float x, float y, float w, float h)[] want)
                {
                    foreach (var (panel, token, x, y, w, h) in want)
                    {
                        string at = lang + " " + card + " · " + panel; Assert.IsTrue(open.ContainsKey(panel), at + " açık değil"); var r = open[panel]; seen.Add(panel);
                        Near(new Rect(x, y, w, h), token, at + ": jeton"); Near(token, r, at);
                    }
                    CollectionAssert.AreEquivalent(want.Select(p => p.panel), open.Keys.Except(new[] { "TELSİZ", "KURALLAR", "GERİ ÇEKİL", "SIRA" }), lang + " " + card + ": açık paneller");
                    foreach (var (panel, key, x, y, w, h) in new[] { ("TELSİZ", "buttons.log", 1504f, 16f, 124f, 50f), ("KURALLAR", "buttons.rules", 1636, 16, 138, 50), ("GERİ ÇEKİL", "buttons.retreat", 1782, 16, 122, 50), ("SIRA", "buttons.orders", 1708, 76, 196, 46) })
                    { Near(new Rect(x, y, w, h), Fixed(key), panel + ": jeton"); Near(Fixed(key), open[panel], lang + " " + card + " · " + panel); seen.Add(panel); }
                }
                (string, Rect, float, float, float, float) T8 = ("TUR", Turn(true), 16, 16, 370, 116), Sta = ("istasyon", Stations(3), 16, 140, 283, 82), Undo = ("Geri al", Fixed("undo"), 1504, 976, 116, 88), End = ("EMRİ İLET", Fixed("end"), 1632, 976, 272, 88);

                // "Bir\niki": tasarımın iki satırı, dile bağlı olmadan
                Check("R01", d.Show(Vm(1, v => v.HoverCard = Machine("E4’e vurur · sıra 1")), Note("NOT", "Bir\niki", false)), T8, Sta, Undo, End, ("rehber", Guide(2, false), 16, 872, 420, 192), ("inceleme", Inspect(2), 1504, 842, 400, 118));
                Check("R02", d.Show(Vm(1, v => { Pick(v, 0, Row("1"), Row("2"), Row("3"), Row("4")); v.HoverCard = new RaidInspectorModel { Title = "F5", Rows = new[] { Row("3") } }; })), T8, Sta, Undo, End, ("kişi", Person(4), 16, 736, 380, 328), ("inceleme", Inspect(1), 1504, 872, 400, 88));
                Check("R04", d.Show(Vm(2, v => { v.Phase = "enemy"; v.Locked = true; v.FieldLog = new RaidFieldLogModel { Lines = new[] { "a", "b", "c" }.Select(s => new RaidFieldLogLine { Text = s }).ToArray() }; })), T8, Sta, Undo, ("günlük", Log(3), 16, 931, 420, 133), ("makineler", Fixed("end"), 1632, 976, 272, 88));
                float woke = 0; var r06 = d.Show(Vm(5, v => { Pick(v, 1, Row("1"), Row("2"), Row("3"), Row("4")); v.Events = new List<RaidEventModel> { News(RaidEventKind.Wake, 4) }; }), Note("YÜK", "Bir\niki", true), true);
                woke = d.Width("olay", "text") + N("event.text.font[3]"); Check("R06", r06, T8, Sta, Undo, End, ("kişi", Person(4), 16, 736, 380, 328), ("rehber", Guide(2, true), 1504, 768, 400, 192), ("olay", Event(woke), 960 - (woke + 80) / 2, 16, woke + 80, 54));
                Check("R06 + inceleme", d.Show(Vm(5, v => v.HoverCard = Machine("sıra 1")), Note("YÜK", "Bir\niki", true), true), T8, Sta, Undo, End, ("rehber", Guide(2, true), 1504, 768, 400, 192), ("inceleme", Inspect(2, Guide(2, true).yMin - N("guide.inspectGapPx")), 1504, 638, 400, 118));
                Check("R08", d.Show(Vm(8, v => { Pick(v, 2, Row("1"), Row("2"), Row("3")); v.EndConfirm = true; v.Unused = new[] { Idle("Quinn", 0) }; })), T8, Sta, ("kişi", Person(3), 16, 786, 380, 278), ("onay", Confirm(1), 1504, 912, 400, 152));
                Check("R09", d.Show(Over(new[] { "1", "2", "3" })), T8, Sta, ("sonuç", Result(1, 1, 1), 1300, 300, 560, 372));
                Check("R10", d.Show(Vm(4, v => v.CanUndo = false)), T8, Sta, Undo, End);
                Check("takvimsiz oda", d.Show(Vm(4, v => { v.TurnEvents = null; v.TurnEventColor = null; })), ("TUR", Turn(false), 16, 16, 250, 116), Sta, Undo, End);
                Check("dört canlı istasyonlar", d.Show(Vm(4, v => v.Stations = Three(4, 4, 2, 0))), T8, ("istasyon", Stations(4), 16, 140, 325, 82), Undo, End);
                Check("örnek tahta", d.Show(Vm(4, v => v.Stations = Three(3))), T8, Undo, End);
                CollectionAssert.AreEquivalent(new[] { "TUR", "istasyon", "TELSİZ", "KURALLAR", "GERİ ÇEKİL", "SIRA", "kişi", "inceleme", "Geri al", "EMRİ İLET", "makineler", "rehber", "günlük", "onay", "olay", "sonuç" }, seen, "on üç panelin hepsi");
            });
        }

        static void Near(Rect want, Rect got, string what)
        {
            string say = what + " beklenen " + want + " bulunan " + got;
            Assert.AreEqual(want.x, got.x, .1f, say); Assert.AreEqual(want.y, got.y, .1f, say); Assert.AreEqual(want.width, got.width, .1f, say); Assert.AreEqual(want.height, got.height, .1f, say);
        }

        static RaidUnusedModel Idle(string name, int threat) => new RaidUnusedModel { Letter = 'A', Name = name, Move = true, Ability = true, ThreatOrder = threat };

        static RaidViewModel Over(string[] values) => Vm(8, v =>
        {
            v.Finished = v.Success = true; v.Phase = "won"; v.ResultHead = RaidResultText.Head(14); v.ResultTitle = Loc.T("SEKTÖR GERİ ALINDI"); var labels = new[] { Loc.T("HEDEF"), Loc.T("İSTASYON"), Loc.T("TAHLİYE") };
            v.ResultRows = values.Select((x, i) => new RaidResultRow { Label = labels[i], Value = x }).ToArray();
        });

        static string Widest(IEnumerable<string> names) => names.OrderByDescending(n => n.Length).First();

        /// <summary>Bir arada açılabilen panellerin hâlleri, her biri en uzun yazısıyla. Yan yana gelmeyenler (kişi kartı ile günlük, onayla EMRİ İLET, kurallar
        /// kartıyla inceleme kartı) kaynağın kuralıyla zaten ayrılır.</summary>
        static IEnumerable<(string name, RaidViewModel vm, TutorialNoteData note, bool first)> Worst()
        {
            string person = Widest(CandidateData.Names.Concat(CandidateData.Founders)), role = Widest(Baskin.UnitTypes.Values.Where(u => u.Side == 'p').Select(u => u.Name)), gear = Widest(Baskin.GearActionKinds.Select(FacilityGearText.Name));
            var rows = new[] { Row(Loc.T("Hareket"), Loc.F("{0} kare", 4)), Row(Loc.T("EMP atışı"), Loc.F("menzil {0}", "2–5")), Row(Loc.T("Zırh plakası")) };
            var moves = new[] { Loc.T("Pusu"), Loc.T("Koşu darbesi"), Loc.F("Sürükle: {0}", person), Loc.T("Fırlat"), Loc.T("Büyük sandığı aç"), Loc.T("Menfez") }.Select(x => Row(x)).ToArray();
            void Full(RaidViewModel v) { v.Team[1] = Person('S', person, role); v.Team[1].Carrying = true; Pick(v, 1, rows); v.GearRows = new[] { Row(gear, Loc.F("×{0}", 1)) }; v.GearKey = 0; v.ActionRows = moves; v.ActionKey = 0; }
            var card = Machine(Loc.F("{0} · {1}", Loc.T("patlar · çevresine −1"), Loc.F("sıra {0}", 12)), Loc.T("Bitişik kareye vurur (2 hasar) ya da hasarlı hedef dolabı onarır."), Loc.T("Zırh"));
            var refused = News(RaidEventKind.Rejected, reason: Loc.T("Takip ve AYIR yalnız Katar vagonunun dönüş geçişinde olur.")); string four = Widest(PlanningTutorialFlow.FirstNotes.Select(n => PlanningTutorialFlow.BodyText(n, null)));
            string title = Widest(PlanningTutorialFlow.FirstNotes.Select(PlanningTutorialFlow.TitleText)); var record = new RaidFieldLogModel { Record = true, Lines = Enumerable.Range(0, 20).Select(_ => new RaidFieldLogLine { Text = Loc.T(Baskin.RegionEvents["raf"].Desc), Tone = RaidFieldLogTone.Old }).ToArray() };
            var idle = new[] { Idle(person, 12), Idle(Widest(CandidateData.Founders), 11), Idle(CandidateData.Founders[0], 10) }; var worn = Three(4, 4, 1, 0);

            yield return ("kişi kartı on satır, inceleme, haber", Vm(10, v => { Full(v); v.Stations = worn; v.HoverCard = card; v.EventHeld = refused; }), null, false);
            yield return ("kişi kartı, sağda not, inceleme, haber", Vm(10, v => { Full(v); v.HoverCard = card; v.EventHeld = refused; }), Note(title, four, true), true);
            yield return ("bütün kayıt, sağda not, inceleme, haber", Vm(10, v => { v.FieldLog = record; v.HoverCard = card; v.EventHeld = refused; }), Note(title, four, false), false);
            yield return ("sol altta not, en uzun haber", Vm(10, v => { v.HoverCard = card; v.EventHeld = News(RaidEventKind.Barricade); }), Note(title, four, false), false);
            yield return ("makine evresi, kurallar kartı", Vm(8, v => { v.Phase = "enemy"; v.OpenPanel = "rules"; v.EventHeld = refused; v.FieldLog = new RaidFieldLogModel { Lines = Enumerable.Range(0, 3).Select(i => new RaidFieldLogLine { Text = Loc.F("{0} · {1} · sırada", 12, DeskText.Upper(Baskin.UnitTypes["bakim"].Name)), Tone = RaidFieldLogTone.Next }).ToArray() }; }), null, false);
            yield return ("kurallar kartı, kişi kartı", Vm(8, v => { Full(v); v.OpenPanel = "rules"; v.HoverCard = card; v.EventHeld = refused; }), null, false);
            yield return ("emrin onayı", Vm(12, v => { Full(v); v.EndConfirm = true; v.Unused = idle; v.Stations = worn; v.HoverCard = card; v.EventHeld = refused; }), null, false);
            yield return ("geri çekilmenin onayı, sağda not", Vm(10, v => { Full(v); v.RetreatArmed = true; v.HoverCard = card; v.EventHeld = refused; }), Note(title, four, true), true);
            yield return ("duraklatma", Vm(10, v => { Full(v); v.Paused = true; v.HoverCard = card; }), Note(title, four, true), true);
            yield return ("sonuç, rehberin notu", Over(new[] { RaidResultText.Target(new[] { ("loot", 0, 1) }, true, true, false), Loc.F("{0}/{1} ayakta", 3, 3), RaidResultText.Team(true, 1, 3, 1, new[] { person, "Quinn", "Walter" }, 1).Value }), Note(title, four, false), false);
        }

        /// <summary>Bir arada açılabilen paneller, en uzun yazılarıyla ve iki dilde: dikdörtgenleri kesişmez, hepsi ekranın içindedir.</summary>
        [Test]
        public void OpenTogether_NoPanelTouchesAnother([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            With(d =>
            {
                DeskLoc.Instance.SetLanguage(lang); var report = new List<string>(); var seen = new HashSet<string>();
                foreach (var (name, vm, note, first) in Worst())
                {
                    var open = d.Show(vm, note, first); var all = open.ToArray(); seen.UnionWith(open.Keys); report.Add(lang + " " + name + ": " + string.Join(" ", all.Select(p => p.Key + " " + p.Value)));
                    foreach (var (panel, r) in all) Assert.IsTrue(r.xMin >= 16 - .1f && r.yMin >= 16 - .1f && r.xMax <= 1904.1f && r.yMax <= 1064.1f, lang + " " + name + ": " + panel + " " + r + " ekranın 16 px içinde");
                    for (int i = 0; i < all.Length; i++) for (int j = i + 1; j < all.Length; j++) Assert.IsFalse(all[i].Value.Overlaps(all[j].Value), lang + " " + name + ": " + all[i] + " ile " + all[j]);
                }
                CollectionAssert.IsSubsetOf(d.Panels.Keys, seen, "her panel bir arada ölçüldü"); TestContext.WriteLine(string.Join("\n", report));
            });
        }

        /// <summary>Aynı hâllerde hiçbir yazı panelinden taşmaz, kesilmez ve 14 px'in altına inmez. Notun metni kutusuna göre değil paneline göre ölçülür:
        /// kutusu tek satırdır, not metnin satırı kadar büyür (Ek5-E8a).</summary>
        [Test]
        public void LongestTexts_StayInTheirPanels([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            With(d =>
            {
                DeskLoc.Instance.SetLanguage(lang); int count = 0;
                foreach (var (name, vm, note, first) in Worst())
                {
                    var open = d.Show(vm, note, first);
                    foreach (var (panel, r) in open)
                        foreach (var t in d.Panels[panel].GetComponentsInChildren<TMP_Text>())
                        {
                            t.ForceMeshUpdate(true, true); if (string.IsNullOrEmpty(t.text) || t.textInfo.characterCount == 0) continue; string what = lang + " " + name + " · " + panel + " · " + t.name + ": " + t.text; count++;
                            // Kayan kayıt kendi penceresinde kesilir (RaidFieldLogTests), damga yatıktır: kutusu dönmüş hâliyle ölçülür
                            if (panel == "günlük" && vm.FieldLog.Record && t.name.StartsWith("Line")) { Assert.LessOrEqual(t.GetPreferredValues(t.text).x, N("log.wrapPx") + .1f, what); continue; }
                            var b = t.textBounds; var ends = new[] { b.min, b.max, new Vector3(b.min.x, b.max.y), new Vector3(b.max.x, b.min.y) }.Select(p => d.R.Point(t.transform.TransformPoint(p))).ToArray();
                            Assert.IsTrue(ends.All(p => p.x >= r.xMin - .5f && p.x <= r.xMax + .5f && p.y >= r.yMin - .5f && p.y <= r.yMax + .5f), what + " " + string.Join(" ", ends) + " dışarıda: " + r);
                            Assert.GreaterOrEqual(t.fontSize, 14f, what);
                            // Reddedilen raporun nedeni sığmazsa üç noktayla biter (Ek5-V229); oyunun öbür yazılarından hiçbiri kesilmez
                            if (panel == "olay" && vm.EventHeld.Kind == RaidEventKind.Rejected) continue;
                            Assert.IsFalse(t.isTextTruncated, what + " kesildi");
                            foreach (var c in t.textInfo.characterInfo.Take(t.textInfo.characterCount)) Assert.IsTrue(c.isVisible || char.IsWhiteSpace(c.character) || c.character == '​', what + " görünmeyen harf: " + c.character);
                        }
                }
                Assert.Greater(count, 250, "yazılar ölçüldü"); TestContext.WriteLine(lang + " " + count + " yazı");
            });
        }
    }
}
