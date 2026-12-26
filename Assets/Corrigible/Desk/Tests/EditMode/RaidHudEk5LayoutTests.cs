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
    /// Ek5-E13b · Baskın HUD'unun on iki paneli birlikte (SonSalter_BaskinYenileme PROMPT §5, 1920 × 1080): TUR, telsiz istasyonları, sağ üstte dört düğme, kişi kartı, inceleme
    /// kartı, Geri al + EMRİ İLET, makine paneli, saha günlüğü, emrin onayı, olay şeridi, sonuç kartı. Hedef dikdörtgenler jetondan
    /// (<c>hud.ek5</c>) hesaplanır; yanındaki sayılar tasarımın ölçülerinden (<c>veri/hud_olculer.json</c>) elle yazılıdır. Bir arada açılabilen paneller iki dilde, en uzun yazılarıyla da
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
                    ["Geri al"] = On<UnityEngine.UI.Button>(command, "undo"), ["EMRİ İLET"] = On<UnityEngine.UI.Button>(command, "end"), ["makineler"] = On<SteelPlateGraphic>(command, "machines"),
                    ["günlük"] = Of<RaidFieldLogView>("fieldLog"), ["onay"] = Of<RaidConfirmPanelView>("endConfirm"), ["geri çekilme"] = Of<RaidConfirmPanelView>("retreatConfirm"),
                    ["olay"] = Of<RaidEventStripView>("eventStrip"), ["sonuç"] = Result, ["kurallar kartı"] = rig.Panels.Rules, ["duraklatma"] = rig.Panels.Pause.GetComponentInChildren<SteelPanelGraphic>(true),
                };
            }

            /// <summary>Baskın bitince köşelerin grubu söner (0,2 sn): orada duranlar açık sayılmaz.</summary>
            public Dictionary<string, Rect> Open(RaidViewModel vm) => Panels.Where(p => p.Value.gameObject.activeInHierarchy && (!vm.Finished || !p.Value.transform.IsChildOf(Of<CanvasGroup>("cornerGroup").transform)))
                .ToDictionary(p => p.Key, p => R.Box(p.Value));

            /// <summary>Kaynağın yaptığı gibi yazar, şerit belirmiş. Önceki hâlin haberi önce söner.</summary>
            public Dictionary<string, Rect> Show(RaidViewModel vm)
            {
                var strip = (RaidEventStripView)Panels["olay"]; R.Hud.Render(RaidPanelsRig.Vm()); strip.Step(10);
                R.Hud.Render(vm); strip.Step(.2f); return Open(vm);
            }

            public float Width(string panel, string field) { var t = PersonCardProbe.Get<TMP_Text>(Panels[panel], field); return t.GetPreferredValues(t.text).x; }
        }

        static void With(Action<Desk> body) => RaidPanelsRig.With(r => body(new Desk(r)));

        static float N(string key) => RaidTheme.Active.Number("hud.ek5." + key);
        /// <summary>Sağ kenara dayalı panelin solu: atPx ekranın sağ kenarından.</summary>
        static float Right(string panel, float width) => 1920 - N(panel + ".atPx[0]") - width;
        /// <summary>Sağ alt köşeye dayalı, boyu değişmeyen parça.</summary>
        static Rect Low(string key) => new Rect(Right(key, N(key + ".sizePx[0]")), 1080 - N(key + ".atPx[1]") - N(key + ".sizePx[1]"), N(key + ".sizePx[0]"), N(key + ".sizePx[1]"));
        /// <summary>Sağ üstteki dört düğme, soldan 0–3: telsiz, kurallar, sıra, geri çekil.</summary>
        static Rect Top(int i) { float w = N("buttons.sizePx[0]"), gap = N("buttons.gapPx"); return new Rect(1920 - N("buttons.rightPx") - (4 - i) * w - (3 - i) * gap, N("buttons.yPx"), w, N("buttons.sizePx[1]")); }
        /// <summary>Alt kenarı yerinde duran, satırı arttıkça yukarı büyüyen panel.</summary>
        static Rect Up(string key, string at, float x, float width, float height) => new Rect(x, 1080 - N(at + "[1]") - height, width, height);
        static float Tall(string key, int rows) => N(key + ".headPx") + rows * N(key + ".stepPx") + N(key + ".footPx");

        /// <summary>Beş tur kutusu hep var: boy odanın takvimine bağlı değil.</summary>
        static Rect Turn() => new Rect(N("turn.atPx[0]"), N("turn.atPx[1]"), N("turn.sizePx[0]"), N("turn.sizePx[1]"));
        /// <summary>Üç istasyon, en çok <paramref name="hp"/> can: simgeler, can kareleri ve en az aralık sığmazsa panel genişler.</summary>
        static Rect Stations(int hp)
        {
            float gap = N("pips.gapPx"), each = N("station.iconPx") + N("station.iconGapPx") + hp * (N("station.pipPx") + gap) - gap;
            return new Rect(N("station.atPx[0]"), N("station.atPx[1]"), Mathf.Max(N("station.sizePx[0]"), N("station.leftPx") + N("station.rightPx") + 3 * each + 2 * N("station.minGapPx")), N("station.sizePx[1]"));
        }
        /// <summary>Üç ya da dört kutu enini, dörtten fazlası boyunu büyütür.</summary>
        static Rect Person(int boxes)
        {
            float most = N("card.maxBoxes"), width = N("card.baseWidthPx") + Mathf.Clamp(boxes, N("card.minBoxes"), most) * (N("card.box.sizePx[0]") + N("card.box.gapPx"));
            return Up("card", "card.atPx", N("card.atPx[0]"), width, N("card.heightPx") + Mathf.Floor((boxes - 1) / most) * N("card.box.stepYPx"));
        }
        /// <summary>İki yazı satırına kadar aynı boy.</summary>
        static Rect Inspect() => Up("inspect", "inspect.atPx", Right("inspect", N("inspect.widthPx")), N("inspect.widthPx"), N("inspect.heightPx"));
        static Rect Log(int lines) => Up("log", "log.atPx", N("log.atPx[0]"), N("log.widthPx"), Tall("log", lines));
        static Rect Confirm(int lines) => Up("confirm", "confirm.atPx", Right("confirm", N("confirm.widthPx")), N("confirm.widthPx"), Tall("confirm", lines));
        static Rect Event(float text) => new Rect(960 - (text + N("event.padPx")) / 2, N("event.yPx"), text + N("event.padPx"), N("event.heightPx"));
        static Rect Result(params int[] lines) => new Rect(N("result.atPx[0]"), N("result.atPx[1]"), N("result.widthPx"), N("result.headPx") + lines.Sum(n => N("result.row.gapPx") + n * N("result.row.stepPx")) + N("result.footPx"));

        /// <summary>Kartın satırı; kişi kartının kutusunda köşedeki sayıyla (<paramref name="reach"/>).</summary>
        static RaidCardRow Row(string text, string reach = null) => new RaidCardRow { Text = text, Reach = reach };
        static RaidTeamModel Person(char letter, string name, string role) => new RaidTeamModel { Letter = letter, Person = name, Name = name, Role = role, Hp = 2, Max = 4, Armor = 1, MoveRange = 4, Power = 1, Ability = true, Move = true };
        static RaidEventModel News(RaidEventKind kind, int count = 0, int wave = 0, string reason = null) { var e = new RaidEventModel { Kind = kind, Count = count, Wave = wave, Reason = reason }; e.Text = RaidEventText.Of(e); return e; }
        static RaidInspectorModel Machine(params string[] rows) => new RaidInspectorModel { Title = Baskin.UnitTypes["bakim"].Name, Thumb = "thumb_bakim", Tone = RaidInspectTone.Ai, Wrench = true, Hp = 2, Max = 2, Rows = rows.Select(r => Row(r)).ToArray() };

        static RaidStationModel[] Three(int max, params int[] hp) => hp.Select((h, i) => new RaidStationModel { Hp = h, Max = max, Cell = "B" + (2 + i) }).ToArray();

        /// <summary>Takvimi olan oda, üç sağlam istasyon; üç kişi daha oynayabilir.</summary>
        static RaidViewModel Vm(int turn, Action<RaidViewModel> set = null)
        {
            var vm = RaidPanelsRig.Vm(); vm.Turn = turn; vm.TurnEvents = new string[turn + 8]; vm.TurnEventColor = new Color32(0x9B, 0x6B, 0xE6, 255); vm.CanUndo = true; vm.CanStillPlay = 3; vm.Stations = Three(3, 3, 3, 3);
            vm.Team = new[] { Person('T', "Agnes", Loc.T("Teknisyen")), Person('E', "Walter", Loc.T("EMP uzmanı")), Person('A', "Quinn", Loc.T("Analist")) }; set?.Invoke(vm); return vm;
        }

        static void Pick(RaidViewModel vm, int i, params RaidCardRow[] rows) { vm.UnitCard = vm.Team[i]; vm.UnitRows = rows; }

        /// <summary>
        /// Kartların hâlleri (R01, R02, R04, R06, R08, R09, R10), iki dilde: her panel jetonun dediği dikdörtgende ve tasarımın ölçüsündeki yerde; on iki
        /// panelin hepsi en az bir kez ölçülür. Takvimsiz odada TUR aynı boyda, makine evresinde Geri al yok, istasyonsuz örnek tahtada istasyon paneli kapalı.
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
                    foreach (var (panel, i, x) in new[] { ("TELSİZ", 0, 1544f), ("KURALLAR", 1, 1636f), ("SIRA", 2, 1728f), ("GERİ ÇEKİL", 3, 1820f) })
                    { Near(new Rect(x, 22, 84, 84), Top(i), panel + ": jeton"); Near(Top(i), open[panel], lang + " " + card + " · " + panel); seen.Add(panel); }
                }
                (string, Rect, float, float, float, float) T8 = ("TUR", Turn(), 16, 22, 420, 106), Sta = ("istasyon", Stations(3), 16, 136, 420, 70), Undo = ("Geri al", Low("undo"), 1416, 960, 104, 104), End = ("EMRİ İLET", Low("end"), 1532, 960, 372, 104),
                    Look = ("inceleme", Inspect(), 1416, 828, 488, 120);

                Check("R01", d.Show(Vm(1, v => v.HoverCard = Machine("E4’e vurur · sıra 1"))), T8, Sta, Undo, End, Look);
                Check("R02", d.Show(Vm(1, v => { Pick(v, 0, Row("1"), Row("2"), Row("3"), Row("4")); v.HoverCard = new RaidInspectorModel { Title = "F5", Rows = new[] { Row("3") } }; })), T8, Sta, Undo, End, ("kişi", Person(4), 16, 858, 574, 206), Look);
                Check("altı kutu", d.Show(Vm(1, v => Pick(v, 0, Row("1"), Row("2"), Row("3"), Row("4"), Row("5"), Row("6")))), T8, Sta, Undo, End, ("kişi", Person(6), 16, 770, 574, 294));
                Check("R04", d.Show(Vm(2, v => { v.Phase = "enemy"; v.Locked = true; v.FieldLog = new RaidFieldLogModel { Lines = new[] { "a", "b", "c" }.Select(s => new RaidFieldLogLine { Text = s }).ToArray() }; })), T8, Sta, ("günlük", Log(3), 16, 931, 420, 133), ("makineler", Low("machines"), 1416, 960, 488, 104));
                float woke = 0; var r06 = d.Show(Vm(5, v => { Pick(v, 1, Row("1"), Row("2"), Row("3"), Row("4")); v.Events = new List<RaidEventModel> { News(RaidEventKind.Wake, 4) }; }));
                woke = d.Width("olay", "text") + N("event.text.font[3]"); Check("R06", r06, T8, Sta, Undo, End, ("kişi", Person(4), 16, 858, 574, 206), ("olay", Event(woke), 960 - (woke + 80) / 2, 16, woke + 80, 54));
                Check("R06 + inceleme", d.Show(Vm(5, v => v.HoverCard = Machine("sıra 1"))), T8, Sta, Undo, End, Look);
                Check("R08", d.Show(Vm(8, v => { Pick(v, 2, Row("1"), Row("2"), Row("3")); v.EndConfirm = true; v.Unused = new[] { Idle("Quinn", 0) }; })), T8, Sta, ("kişi", Person(3), 16, 858, 480, 206), ("onay", Confirm(1), 1504, 912, 400, 152));
                Check("R09", d.Show(Over(new[] { "1", "2", "3" })), T8, Sta, ("sonuç", Result(1, 1, 1), 1300, 300, 560, 372));
                Check("R10", d.Show(Vm(4, v => v.CanUndo = false)), T8, Sta, Undo, End);
                Check("takvimsiz oda", d.Show(Vm(4, v => { v.TurnEvents = null; v.TurnEventColor = null; })), T8, Sta, Undo, End);
                Check("dört canlı istasyonlar", d.Show(Vm(4, v => v.Stations = Three(4, 4, 2, 0))), T8, ("istasyon", Stations(4), 16, 136, 485, 70), Undo, End);
                Check("örnek tahta", d.Show(Vm(4, v => v.Stations = Three(3))), T8, Undo, End);
                CollectionAssert.AreEquivalent(new[] { "TUR", "istasyon", "TELSİZ", "KURALLAR", "GERİ ÇEKİL", "SIRA", "kişi", "inceleme", "Geri al", "EMRİ İLET", "makineler", "günlük", "onay", "olay", "sonuç" }, seen, "on iki panelin hepsi");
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
        static IEnumerable<(string name, RaidViewModel vm)> Worst()
        {
            string person = Widest(CandidateData.Names.Concat(CandidateData.Founders)), role = Widest(Baskin.UnitTypes.Values.Where(u => u.Side == 'p').Select(u => u.Name)), gear = Widest(Baskin.GearActionKinds.Select(FacilityGearText.Name));
            var rows = new[] { Row(Loc.T("Sabotaj"), "1"), Row(Loc.T("EMP atışı"), "2–5"), Row(Loc.T("İkmal alma"), "1") };
            var moves = new[] { Loc.T("Pusu"), Loc.T("Koşu darbesi"), Loc.F("Yere bırak: {0}", person), Loc.T("Fırlat"), Loc.T("Kepengi kaldır"), Loc.T("Menfez") }.Select(x => Row(x)).ToArray();
            void Full(RaidViewModel v) { v.Team[1] = Person('S', person, role); v.Team[1].Carrying = true; Pick(v, 1, rows); v.GearRows = new[] { Row(gear, Loc.F("×{0}", 1)) }; v.GearKey = 0; v.ActionRows = moves; v.ActionKey = 0; }
            var card = Machine(Loc.F("{0} · {1}", Loc.T("patlar · çevresine −1"), Loc.F("sıra {0}", 12)), Loc.T("Bitişik kareye vurur (2 hasar) ya da hasarlı hedef dolabı onarır."));
            card.Rows[0].Value = Loc.F("−{0}", 1); card.Armored = true;
            var refused = News(RaidEventKind.Rejected, reason: Loc.T("Takip ve AYIR yalnız Katar vagonunun dönüş geçişinde olur."));
            var record = new RaidFieldLogModel { Record = true, Lines = Enumerable.Range(0, 20).Select(_ => new RaidFieldLogLine { Text = Loc.T(Baskin.RegionEvents["raf"].Desc), Tone = RaidFieldLogTone.Old }).ToArray() };
            var idle = new[] { Idle(person, 12), Idle(Widest(CandidateData.Founders), 11), Idle(CandidateData.Founders[0], 10) }; var worn = Three(4, 4, 1, 0);

            yield return ("kişi kartı on kutu, inceleme, haber", Vm(10, v => { Full(v); v.Stations = worn; v.HoverCard = card; v.EventHeld = refused; }));
            yield return ("bütün kayıt, inceleme, haber", Vm(10, v => { v.FieldLog = record; v.HoverCard = card; v.EventHeld = refused; }));
            yield return ("en uzun haber, inceleme", Vm(10, v => { v.HoverCard = card; v.EventHeld = News(RaidEventKind.Barricade); }));
            yield return ("makine evresi, kurallar kartı", Vm(8, v => { v.Phase = "enemy"; v.MachineMove = v.MachineMoves = 12; v.OpenPanel = "rules"; v.EventHeld = refused; v.FieldLog = new RaidFieldLogModel { Lines = Enumerable.Range(0, 3).Select(i => new RaidFieldLogLine { Text = Loc.F("{0} · {1} · sırada", 12, DeskText.Upper(Baskin.UnitTypes["bakim"].Name)), Tone = RaidFieldLogTone.Next }).ToArray() }; }));
            yield return ("kurallar kartı, kişi kartı", Vm(8, v => { Full(v); v.OpenPanel = "rules"; v.HoverCard = card; v.EventHeld = refused; }));
            yield return ("emrin onayı", Vm(12, v => { Full(v); v.EndConfirm = true; v.Unused = idle; v.Stations = worn; v.HoverCard = card; v.EventHeld = refused; }));
            yield return ("geri çekilmenin onayı", Vm(10, v => { Full(v); v.RetreatArmed = true; v.HoverCard = card; v.EventHeld = refused; }));
            yield return ("duraklatma", Vm(10, v => { Full(v); v.Paused = true; v.HoverCard = card; }));
            yield return ("sonuç", Over(new[] { RaidResultText.Target(new[] { ("loot", 0, 1) }, true, true, false), Loc.F("{0}/{1} ayakta", 3, 3), RaidResultText.Team(true, 1, 3, 1, new[] { person, "Quinn", "Walter" }, 1).Value }));
        }

        /// <summary>Bir arada açılabilen paneller, en uzun yazılarıyla ve iki dilde: dikdörtgenleri kesişmez, hepsi ekranın içindedir.</summary>
        [Test]
        public void OpenTogether_NoPanelTouchesAnother([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            With(d =>
            {
                DeskLoc.Instance.SetLanguage(lang); var report = new List<string>(); var seen = new HashSet<string>();
                foreach (var (name, vm) in Worst())
                {
                    var open = d.Show(vm); var all = open.ToArray(); seen.UnionWith(open.Keys); report.Add(lang + " " + name + ": " + string.Join(" ", all.Select(p => p.Key + " " + p.Value)));
                    foreach (var (panel, r) in all) Assert.IsTrue(r.xMin >= 16 - .1f && r.yMin >= 16 - .1f && r.xMax <= 1904.1f && r.yMax <= 1064.1f, lang + " " + name + ": " + panel + " " + r + " ekranın 16 px içinde");
                    for (int i = 0; i < all.Length; i++) for (int j = i + 1; j < all.Length; j++) Assert.IsFalse(all[i].Value.Overlaps(all[j].Value), lang + " " + name + ": " + all[i] + " ile " + all[j]);
                }
                CollectionAssert.IsSubsetOf(d.Panels.Keys, seen, "her panel bir arada ölçüldü"); TestContext.WriteLine(string.Join("\n", report));
            });
        }

        /// <summary>Yazının inebileceği en küçük boy: 14 px; yalnız hamle kutusunun köşesindeki sayı tasarımın kendi boyunda (jetondan).</summary>
        static float Least(TMP_Text t)
        {
            var box = t.GetComponentInParent<RaidPersonRowView>();
            return box != null && t == PersonCardProbe.Get<TMP_Text>(box, "value") ? N("card.box.value.font[2]") : 14;
        }

        /// <summary>Aynı hâllerde hiçbir yazı panelinden taşmaz, kesilmez ve en küçük boyunun (<see cref="Least"/>) altına inmez.</summary>
        [Test]
        public void LongestTexts_StayInTheirPanels([Values(DeskLang.Tr, DeskLang.En)] DeskLang lang)
        {
            With(d =>
            {
                DeskLoc.Instance.SetLanguage(lang); int count = 0; var small = new List<string>();
                foreach (var (name, vm) in Worst())
                {
                    var open = d.Show(vm);
                    foreach (var (panel, r) in open)
                        foreach (var t in d.Panels[panel].GetComponentsInChildren<TMP_Text>())
                        {
                            t.ForceMeshUpdate(true, true); if (string.IsNullOrEmpty(t.text) || t.textInfo.characterCount == 0) continue; string what = lang + " " + name + " · " + panel + " · " + t.name + ": " + t.text; count++;
                            // Kayan kayıt kendi penceresinde kesilir (RaidFieldLogTests), damga yatıktır: kutusu dönmüş hâliyle ölçülür
                            if (panel == "günlük" && vm.FieldLog.Record && t.name.StartsWith("Line")) { Assert.LessOrEqual(t.GetPreferredValues(t.text).x, N("log.wrapPx") + .1f, what); continue; }
                            var b = t.textBounds; var ends = new[] { b.min, b.max, new Vector3(b.min.x, b.max.y), new Vector3(b.max.x, b.min.y) }.Select(p => d.R.Point(t.transform.TransformPoint(p))).ToArray();
                            Assert.IsTrue(ends.All(p => p.x >= r.xMin - .5f && p.x <= r.xMax + .5f && p.y >= r.yMin - .5f && p.y <= r.yMax + .5f), what + " " + string.Join(" ", ends) + " dışarıda: " + r);
                            if (t.fontSize < Least(t) - 1e-3f) small.Add(what + " " + t.fontSize.ToString("0.00") + " px");
                            // Reddedilen raporun nedeni sığmazsa üç noktayla biter (Ek5-V229); oyunun öbür yazılarından hiçbiri kesilmez
                            if (panel == "olay" && vm.EventHeld.Kind == RaidEventKind.Rejected) continue;
                            Assert.IsFalse(t.isTextTruncated, what + " kesildi");
                            foreach (var c in t.textInfo.characterInfo.Take(t.textInfo.characterCount)) Assert.IsTrue(c.isVisible || char.IsWhiteSpace(c.character) || c.character == '​', what + " görünmeyen harf: " + c.character);
                        }
                }
                Assert.IsEmpty(small, "küçülen yazılar:\n" + string.Join("\n", small)); Assert.Greater(count, 250, "yazılar ölçüldü"); TestContext.WriteLine(lang + " " + count + " yazı");
            });
        }
    }
}
