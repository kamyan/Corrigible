using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 5 · Ek5-D1b: tahtanın her etiketi kendi kuralıyla (PROMPT_rev6_ek5.md §3.6; kuralın kendisi sahnesiz <c>RaidLabelFocusTests</c>'te,
    /// oyundaki yolu <c>RaidLabelFocusPlayTests</c>'te). Baskin sahnesinde tesis odası kurulur, odak tahtaya doğrudan verilir; görünen
    /// etiketler hem tahtanın kaydından hem ekran katmanının nesnelerinden okunur. Boş sahne açıkken koşar (Baskin.unity eklemeli açılır).
    /// </summary>
    public class RaidLabelVisibilityTests
    {
        const string Hp = "Unit HP", State = "Unit state", Order = "Order flag", Object = "Object HP", Note = "Note tag", Smoke = "Smoke tag", Hazard = "Hazard tag";

        static void WithRaid(Action<RaidBoard3D, LiveRaidDataSource, Baskin.BState> body)
        {
            var lang = DeskLoc.Instance.Lang;
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                var sim = FacilityDeskKit.New();
                FacilityDeskKit.StartFirst(sim);
                live.OpenFacilityForValidation(sim);
                FacilityDeskKit.Arm(live.State); FacilityMovesTestKit.Republish(live); // kurulum: bekleyen makineler de hedefli
                try { body(board, live, live.State); }
                finally { board.DesignLayer?.Release(); var body3D = board.SteelBoard != null && board.SteelBoard.Body != null ? board.SteelBoard.Body.sharedMesh : null; if (body3D != null && !AssetDatabase.Contains(body3D)) UnityEngine.Object.DestroyImmediate(body3D); }
            }
            finally { DeskLoc.Instance.SetLanguage(lang); EditorSceneManager.CloseScene(scene, true); }
        }

        static Transform Layer(RaidBoard3D board) => ((Canvas)new SerializedObject(board).FindProperty("screenLabelCanvas").objectReferenceValue).transform;

        /// <summary>Görünen etiketler; ekran katmanında duran nesnelerle birebir (gizlenen etiketin ekrandaki eşi de gizlidir). Niyet rozeti ve
        /// kural hasarı kutusu (Ek5-G6) etiket değildir, her zaman görünür.</summary>
        static List<(string name, int unit, int x, int y, RaidWorldLabel label)> Shown(RaidBoard3D board, string what)
        {
            var labels = board.VisibleLabels.ToList();
            var screen = Enumerable.Range(0, Layer(board).childCount).Select(i => Layer(board).GetChild(i).gameObject).Where(g => g.activeSelf).Select(g => g.name)
                .Where(n => n != "Intent badge" && n != "Rule damage").ToList();
            CollectionAssert.AreEquivalent(labels.Select(l => l.name), screen, what + ": ekran katmanı tahtanın kaydıyla aynı");
            return labels;
        }

        static IEnumerable<string> Names(IEnumerable<(string name, int unit, int x, int y, RaidWorldLabel label)> labels) => labels.Select(l => l.name);

        static string[] Texts(RaidBoard3D board) => Layer(board).GetComponentsInChildren<TMP_Text>(false).Where(t => t.gameObject.activeInHierarchy).Select(t => t.text).ToArray();

        /// <summary>Etiketi olan nesne (Ek5-D5: telsiz istasyonu ve soğutma ünitesi de).</summary>
        static bool Places(Baskin.BState B, string kind) => kind != "tup" && kind != "kol" && !(kind == "varil" && B.Ev?.Id == "varil") && !(kind == "kereste" && B.Ev?.Id == "kereste");

        /// <summary>Etiketi canını da gösteren nesne: soğutma ünitesi yalnız adını taşır, canı inceleme kartında.</summary>
        static bool Pipped(Baskin.BState B, string kind) => Places(B, kind) && kind != "cool";

        /// <summary>Boş odakta hiçbir etiket yok; üstüne gelinen karede yalnız o karenin etiketleri, hepsi. Seçim etiket açmaz (seçilinin
        /// canı kişi kartında; SonSalter_BaskinYenileme hedef/ekran_2). Sonuç kartında hepsi kapalı.</summary>
        [Test]
        public void Labels_OnlyUnderTheCursor_NotOnTheSelected()
        {
            WithRaid((board, live, B) =>
            {
                // Her türden bir şey: sis, durum yazısı (kilitli uzman), yük notu
                var free = Enumerable.Range(0, 64).Where(k => Baskin.CellAt(B, k % 8, k / 8).T == "floor" && Baskin.CellAt(B, k % 8, k / 8).O == null && Baskin.CellAt(B, k % 8, k / 8).Vent == 0 && Baskin.UnitAt(B, k % 8, k / 8) == null).ToList();
                Baskin.CellAt(B, free[0] % 8, free[0] / 8).Smoke = true;
                B.CargoX = free[1] % 8; B.CargoY = free[1] / 8;
                var team = FacilityDeskKit.Standing(B);
                team[1].Locked = true;
                FacilityMovesTestKit.Republish(live);
                var notes = live.MarksFor(live.Current).Notes;
                var intents = Baskin.Intents(B).Select(i => i.Unit).ToHashSet();
                Assert.IsTrue(board.SteelLabels);
                Assert.IsTrue(notes.Any(n => n.text == Loc.T("YÜK")) && notes.Any(n => n.text == Loc.T("MENFEZ")), "kurulum: notlar");

                board.SetLabelFocus(default);
                CollectionAssert.IsEmpty(Shown(board, "boş odak"));

                int objects = 0, places = 0, machines = 0;
                for (int k = 0; k < 64; k++)
                {
                    int x = k % 8, y = k / 8;
                    var expected = new List<string>();
                    var u = B.Units.FirstOrDefault(v => Baskin.OnBoard(v) && v.X == x && v.Y == y);
                    if (u != null)
                    {
                        expected.Add(Hp);
                        if (u.Locked) expected.Add(State);
                        if (u.Side == 'e' && intents.Contains(u.Id)) { expected.Add(Order); machines++; }
                    }
                    var o = Baskin.CellAt(B, x, y).O;
                    if (o != null && Places(B, o.K)) { expected.Add(Object); objects++; }
                    expected.AddRange(notes.Where(n => n.key == k).Select(_ => Note));
                    if (Baskin.CellAt(B, x, y).Smoke) expected.Add(Smoke);
                    places += expected.Count;
                    board.SetLabelFocus(new RaidLabelFocus { HoverTile = (x, y) });
                    var shown = Shown(board, "üstünde " + x + "," + y);
                    Assert.IsTrue(shown.All(l => l.x == x && l.y == y), x + "," + y + ": başka karenin etiketi açıldı");
                    CollectionAssert.AreEquivalent(expected, Names(shown).Where(n => n != Hazard), "üstünde " + x + "," + y);
                }
                Assert.Greater(objects, 0, "kurulum: can etiketli nesne");
                Assert.Greater(machines, 1, "kurulum: niyetli makineler");

                // Seçim tek başına etiket açmaz; seçilinin üstüne gelinince ya da seçili vurulunca açılır
                foreach (var u in team)
                {
                    var own = u.Locked ? new[] { Hp, State } : new[] { Hp };
                    board.SetLabelFocus(new RaidLabelFocus { SelectedUnit = u.Id });
                    CollectionAssert.IsEmpty(Shown(board, "seçili " + u.Type), "seçili " + u.Type);
                    foreach (var focus in new[] { new RaidLabelFocus { SelectedUnit = u.Id, HoverTile = (u.X, u.Y) }, new RaidLabelFocus { SelectedUnit = u.Id, RecentHits = new[] { u.Id } } })
                    {
                        board.SetLabelFocus(focus);
                        CollectionAssert.AreEquivalent(own, Shown(board, "seçili ve açık " + u.Type).Where(l => l.unit == u.Id).Select(l => l.name), "seçili, imleç " + (focus.HoverTile != null) + ": " + u.Type);
                    }
                }
                var enemy = B.Units.First(v => v.Side == 'e' && Baskin.OnBoard(v));
                board.SetLabelFocus(new RaidLabelFocus { SelectedUnit = enemy.Id });
                CollectionAssert.IsEmpty(Shown(board, "makine seçilmez"));
                board.SetLabelFocus(new RaidLabelFocus { SelectedUnit = team[0].Id, HoverTile = (enemy.X, enemy.Y), ShowAllOrders = true, Phase = RaidLabelFocus.Stage.Over });
                CollectionAssert.IsEmpty(Shown(board, "sonuç kartı"));
                Debug.Log("[Ek5-D1b] 64 kare: " + places + " etiket, " + objects + " nesne, " + machines + " niyetli makine");
            });
        }

        /// <summary>Alt: bütün niyetli makinelerin sıra kutuları, etiketsiz; üstündeki makinede etiketiyle. Makine evresinde sırası gelenin
        /// etiketi ve kutusu, vurulan piyonun etiketi. Niyetsiz makinenin kutusu yok. Sync odağı yeniden okur.</summary>
        [Test]
        public void OrderBoxes_AllWhileAltIsHeld_AttachedWithTheLabelOtherwise()
        {
            WithRaid((board, live, B) =>
            {
                var machines = B.Units.Where(v => v.Side == 'e' && Baskin.OnBoard(v)).ToList();
                Assert.Greater(machines.Count, 2, "kurulum: en az üç makine");
                machines[0].Intent = null;
                FacilityMovesTestKit.Republish(live);
                var ordered = Baskin.Intents(B).Select(i => i.Unit).ToList();
                CollectionAssert.DoesNotContain(ordered, machines[0].Id);

                board.SetLabelFocus(new RaidLabelFocus { ShowAllOrders = true });
                var bare = Shown(board, "Alt");
                Assert.IsTrue(bare.All(l => l.name == Order), "Alt yalnız sıra kutularını açar: " + string.Join(", ", Names(bare)));
                CollectionAssert.AreEquivalent(ordered, bare.Select(l => l.unit), "niyetli her makine");

                var m = machines.First(v => ordered.Contains(v.Id));
                board.SetLabelFocus(new RaidLabelFocus { ShowAllOrders = true, HoverTile = (m.X, m.Y) });
                var both = Shown(board, "Alt ve üstünde");
                CollectionAssert.AreEquivalent(ordered, both.Where(l => l.name == Order).Select(l => l.unit));
                CollectionAssert.AreEqual(new[] { m.Id }, both.Where(l => l.name == Hp).Select(l => l.unit));
                board.Sync(B, live.MarksFor(live.Current));
                CollectionAssert.AreEquivalent(Names(both), Names(Shown(board, "Sync sonrası")), "Sync odağı yeniden okur");

                var pawn = FacilityDeskKit.Standing(B)[0];
                board.SetLabelFocus(new RaidLabelFocus { Phase = RaidLabelFocus.Stage.Machines, ActiveMachine = m.Id, RecentHits = new[] { pawn.Id } });
                CollectionAssert.AreEquivalent(new[] { (Hp, m.Id), (Order, m.Id), (Hp, pawn.Id) }, Shown(board, "makinenin sırası").Select(l => (l.name, l.unit)));

                // Sırası gelen ve oynayan makinenin kutusu yeniden yazılır; yazmak kapalı etiketi açmaz
                board.SetLabelFocus(new RaidLabelFocus { Phase = RaidLabelFocus.Stage.Machines });
                board.SetIntentPresentation(m.Id, "now");
                CollectionAssert.IsEmpty(Shown(board, "kutu etkin yazıldı"));
                board.SetIntentPresentation(m.Id, "done");
                CollectionAssert.IsEmpty(Shown(board, "kutu bitti yazıldı"));
            });
        }

        /// <summary>Kapının adı yalnız tabelada: hiçbir karede, kaçıştan önce ve sonra, iki dilde GİRİŞ / ÇIKIŞ etiketi yok; kapı modelindeki
        /// tabela duruyor (Ek5-C5).</summary>
        [Test]
        public void Door_HasNoLabel_TheSignSpeaks()
        {
            WithRaid((board, live, B) =>
            {
                var gate = new[] { "GİRİŞ", "ÇIKIŞ", "ENTRY", "EXIT", "ENTRANCE", "GEÇİT" };
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(lang);
                    foreach (bool escape in new[] { false, true })
                    {
                        if (escape && !B.Escape) FacilityDeskKit.StartEscape(B);
                        FacilityMovesTestKit.Republish(live);
                        for (int k = 0; k < 64; k++)
                        {
                            board.SetLabelFocus(new RaidLabelFocus { HoverTile = (k % 8, k / 8), ShowAllOrders = true });
                            CollectionAssert.IsEmpty(Texts(board).Where(t => gate.Contains(t)), lang + " · kaçış " + escape + " · kare " + k);
                        }
                    }
                }
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                var signs = board.EntryDoor.GetComponentsInChildren<TMP_Text>(false).Select(t => t.text).ToList();
                CollectionAssert.Contains(signs, "ÇIKIŞ", "kaçışta tabela ÇIKIŞ");
            });
        }

        /// <summary>Uyanan makinenin UYANDI yazısı, makinenin etiketiyle birlikte ve görünür olduğu anda tam boyda açılır: etiket uyanırken gizli
        /// olduğundan 1,6 kattan inen damga (Revizyon 2) üstüne ilk gelişe kalıyordu, kalktı.</summary>
        [Test]
        public void WokenMachine_OpensItsStateLabelAtFullSize()
        {
            WithRaid((board, live, B) =>
            {
                var machine = B.Units.First(v => v.Side == 'e' && Baskin.OnBoard(v) && Baskin.Intents(B).Any(i => i.Unit == v.Id));
                ((Dictionary<int, int>)typeof(RaidBoard3D).GetField("woke", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(board))[machine.Id] = B.Turn;
                FacilityMovesTestKit.Republish(live);
                for (int i = 0; i < 2; i++)
                {
                    board.SetLabelFocus(default);
                    CollectionAssert.IsEmpty(Shown(board, "boşta, " + i));
                    board.SetLabelFocus(new RaidLabelFocus { HoverTile = (machine.X, machine.Y) });
                    CollectionAssert.AreEquivalent(new[] { Hp, State, Order }, Names(Shown(board, "üstünde, " + i)));
                    CollectionAssert.Contains(Texts(board), Loc.T("UYANDI"));
                    foreach (var box in Layer(board).GetComponentsInChildren<RaidScreenLabel>(false))
                        Assert.AreEqual(1f, box.transform.localScale.x, 1e-4f, box.name + ": boyu, " + i);
                }
                // Sıra kutusu etiketin soluna yapışık, aynı satırda; ikisi birlikte çapanın 7 px üstünde ortalı (labels.ek5.anchors.machinePx). Yazı kutunun
                // solunda 5 px boşlukla; üç etiket birbirini örtmez. Etiketi kapanınca (Alt) kutu tepenin 24 px üstünde tek başına
                var shown = Shown(board, "yerleşim").ToDictionary(l => l.name, l => l.label);
                Rect order = shown[Order].ScreenBounds, state = shown[State].ScreenBounds, hp = shown[Hp].ScreenBounds;
                float px = Layer(board).GetComponent<Canvas>().scaleFactor;
                var anchor = (Vector2)board.Camera.WorldToScreenPoint(shown[Order].transform.position);
                Assert.AreEqual(44 * px, order.width, 0.05f, "kutu 44 px"); Assert.AreEqual(order.height, hp.height, 0.05f, "kutu etiketin boyunda");
                Assert.AreEqual(hp.xMin, order.xMax, 0.5f, "kutu etikete yapışık"); Assert.AreEqual(hp.center.y, order.center.y, 0.5f, "kutu etiketle aynı satırda");
                Assert.AreEqual(anchor.x, (order.xMin + hp.xMax) / 2, 0.5f, "ikisi birlikte ortada"); Assert.AreEqual(7 * px, hp.center.y - anchor.y, 0.5f, "etiket 7 px yukarıda");
                Assert.AreEqual(5 * px, order.xMin - state.xMax, 0.5f, "yazı kutunun solunda"); Assert.AreEqual(order.center.y, state.center.y, 0.5f, "yazı kutuyla aynı satırda");
                Assert.IsFalse(hp.Overlaps(state), "can etiketi yazıyı örtmez");
                board.SetLabelFocus(new RaidLabelFocus { ShowAllOrders = true });
                order = Shown(board, "Alt").Single(l => l.unit == machine.Id).label.ScreenBounds;
                Assert.AreEqual(anchor.x, order.center.x, 0.5f, "tek başına kutu çapanın tam üstünde"); Assert.AreEqual(24 * px, order.center.y - anchor.y, 0.5f, "tek başına kutu 24 px yukarıda");
            });
        }

        /// <summary>İnceleme kartının "yeni geldi" satırı UYANDI etiketiyle aynı kaydı okur (Ek5-E6b, <see cref="RaidBoard3D.JustWoke(int)"/>): uyanan makinenin
        /// kartında ilk satır o tur "Yeni geldi" ile başlar; öbür makinede ve bir tur sonra başlamaz.</summary>
        [Test]
        public void WokenMachine_CardSaysJustArrivedForOneTurn()
        {
            WithRaid((board, live, B) =>
            {
                string First(Baskin.Unit m) => FacilityMovesTestKit.Card(live, new Vector2Int(m.X, m.Y)).Rows[0].Text;
                var machines = B.Units.Where(v => v.Side == 'e' && Baskin.OnBoard(v) && Baskin.Intents(B).Any(i => i.Unit == v.Id)).ToList(); Assert.GreaterOrEqual(machines.Count, 2, "kurulum");
                string arrived = Loc.T("yeni geldi"); arrived = DeskText.Upper(arrived.Substring(0, 1)) + arrived.Substring(1); // satır büyük harfle başlar
                foreach (var m in machines) StringAssert.DoesNotStartWith(arrived, First(m), m.Type + ": baştan beri tahtada");
                ((Dictionary<int, int>)typeof(RaidBoard3D).GetField("woke", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(board))[machines[0].Id] = B.Turn;
                Assert.IsTrue(board.JustWoke(machines[0].Id)); StringAssert.StartsWith(arrived + " · ", First(machines[0]), "uyandığı tur"); StringAssert.DoesNotStartWith(arrived, First(machines[1]), "öbür makine");
                B.Turn++; FacilityMovesTestKit.Republish(live);
                Assert.IsFalse(board.JustWoke(machines[0].Id)); StringAssert.DoesNotStartWith(arrived, First(machines[0]), "bir tur sonra");
            });
        }

        /// <summary>Kurulu yeteneğin önizleme yazısı (Ek5-D2a) birimin etiketini, sıra kutusunu ve durum yazısını örtmez (Ek5-D2b: etiket görünüyorsa
        /// sağında, 5 px boşlukla aynı satırda; değilse hasar kutusunun yerinde); her birimde ve nesnede, etiketle, Alt'ta ve etiketsiz, kısa ve
        /// uzun yazıyla; aynı karenin iki yazısı da birbirini örtmez.</summary>
        [Test]
        public void AbilityPreview_LeavesTheMachinesLabelsReadable()
        {
            WithRaid((board, live, B) =>
            {
                var machines = B.Units.Where(v => v.Side == 'e' && Baskin.OnBoard(v) && Baskin.Intents(B).Any(i => i.Unit == v.Id)).ToList();
                Assert.IsNotEmpty(machines);
                float px = Layer(board).GetComponent<Canvas>().scaleFactor;
                var woke = (Dictionary<int, int>)typeof(RaidBoard3D).GetField("woke", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(board);
                foreach (var m in machines) woke[m.Id] = B.Turn;
                FacilityMovesTestKit.Republish(live);
                var previews = (List<RaidWorldLabel>)typeof(RaidBoard3D).GetField("paperLabels", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(board);
                var pawn = FacilityDeskKit.Standing(B)[0];
                int objectTile = Enumerable.Range(0, 64).First(k => Baskin.CellAt(B, k % 8, k / 8).O is { } o && Places(B, o.K));
                var tiles = machines.Select(m => (m.X, m.Y, what: m.Type, names: new[] { Hp, State, Order }))
                    .Append((pawn.X, pawn.Y, pawn.Type, new[] { Hp })).Append((objectTile % 8, objectTile / 8, "nesne", new[] { Object })).ToList();
                foreach (var (x, y, what, names) in tiles)
                    foreach (string text in new[] { "−1", Loc.T("YÜKLÜ") })
                        foreach (bool hover in new[] { true, false })
                            foreach (bool alt in new[] { false, true })
                            {
                                // Odak önizlemeden önce de sonra da değişse yazı yerini bulur
                                board.SetLabelFocus(default);
                                board.SetPreview(new List<(float, float, string, Color)> { (x, y, text, Color.red), (x, y, "−2", Color.red) }, new List<(int, int, int, int)>());
                                board.SetLabelFocus(new RaidLabelFocus { HoverTile = hover ? (x, y) : ((int, int)?)null, ShowAllOrders = alt });
                                string at = text + " · " + what + " · üstünde " + hover + " · Alt " + alt;
                                var boxes = previews.Where(p => p.gameObject.activeSelf).Select(p => p.ScreenBounds).ToList();
                                Assert.AreEqual(2, boxes.Count); Assert.IsFalse(boxes[0].Overlaps(boxes[1]), at + ": iki yazı üst üste");
                                var labels = board.VisibleLabels.Where(l => l.x == x && l.y == y && l.name != Note && l.name != Hazard && l.name != Smoke).ToList();
                                CollectionAssert.AreEquivalent(hover ? names : alt && names.Contains(Order) ? new[] { Order } : new string[0], labels.Select(l => l.name), at);
                                foreach (var l in labels) foreach (var box in boxes) Assert.IsFalse(box.Overlaps(l.label.ScreenBounds), at + " · " + l.name + ": " + box + " ↔ " + l.label.ScreenBounds);
                                if (hover)
                                {
                                    var tag = labels.Single(l => l.name == Hp || l.name == Object).label.ScreenBounds;
                                    // Karenin öbür yazıları (MENFEZ gibi) daha sağa taşıyorsa onlardan sonra
                                    float right = board.VisibleLabels.Where(l => l.x == x && l.y == y).Max(l => l.label.ScreenBounds.xMax);
                                    Assert.AreEqual(5 * px, boxes[0].xMin - right, 0.5f, at + ": etiketin sağında"); Assert.AreEqual(tag.center.y, boxes[0].center.y, 0.5f, at + ": aynı satırda");
                                }
                                board.ClearPreview();
                            }
            });
        }

        /// <summary>Tahtanın canlandırmasını adım adım yürütür (EditMode'da saat durur; iç canlandırmalar birkaç adımda kesilir); her adımda
        /// <paramref name="each"/>.</summary>
        static void Play(IEnumerator routine, Action each)
        {
            for (int guard = 0; routine.MoveNext(); guard++)
            {
                Assert.Less(guard, 500, "canlandırma bitmedi");
                each();
                if (routine.Current is IEnumerator inner) for (int i = 0; i < 3 && inner.MoveNext(); i++) each();
            }
            each();
        }

        /// <summary>Ek5-D7a (D4 devri): makinenin darbesi oynadıkça (hasar; plakanın ya da buzun karşıladığı; soğuğun fazlası önden) ışını ve sıra
        /// kutusu etkin, son darbeden sonra oku soluk. Darbesiz atışta (boş kare) atışla birlikte söner.</summary>
        [TestCase("dmg")]
        [TestCase("plate")]
        [TestCase("ice")]
        [TestCase("plate dmg")]
        [TestCase("brittle ice plate dmg")]
        [TestCase("")]
        public void MachineTurn_StaysActive_WhileItsBlowPlays(string blows)
        {
            WithRaid((board, live, B) =>
            {
                FacilityMovesTestKit.Republish(live);
                var pawn = FacilityDeskKit.Standing(B)[0];
                var id = B.Units.First(v => v.Side == 'e' && Baskin.OnBoard(v) && board.IntentOverlay.ContainsKey(v.Id)).Id;
                var next = B.Units.First(v => v.Side == 'e' && Baskin.OnBoard(v) && board.IntentOverlay.ContainsKey(v.Id) && v.Id != id).Id;
                RaidIntentLayer.Arrow Arrow() => board.IntentLayer[board.IntentOverlay[id]];
                var fx = new List<Baskin.Fx> { new Baskin.Fx { K = "attack", Unit = id, X = pawn.X, Y = pawn.Y } };
                fx.AddRange(blows.Split(' ').Where(k => k.Length > 0).Select(k => new Baskin.Fx { K = k, Unit = pawn.Id, X = pawn.X, Y = pawn.Y, N = 1 }));
                int last = fx.Count - 1, now = -1;
                var held = new HashSet<int>(); bool over = false;
                LogAssert.ignoreFailingMessages = true; // atış çizgisinin meş'i, yalnız EditMode (Blows_OfRealPhases_LeaveTheLabelsAtTheState)
                fx.Add(new Baskin.Fx { K = "attack", Unit = next, X = pawn.X, Y = pawn.Y });
                void On(Baskin.Fx f, int index, int count)
                {
                    now = index;
                    if (index > last) Assert.AreEqual((false, true), (Arrow().Beam, Arrow().Faded), "sıradaki makineden önce söndü");
                    else if (index > 0) Assert.IsTrue(Arrow().Beam, fx[index].K + " başlarken ışın");
                }
                board.EffectPlaying += On;
                try
                {
                    Play(board.Animate(B, fx, true), () =>
                    {
                        if (now < 1 || now > last) return;
                        // Son darbe bitince söner (sıradaki makineden önceki bekleme de bu adımda); ondan önce ve darbelerin arasında hep etkin
                        if (now == last && Arrow().Faded && held.Contains(now)) { over = true; return; }
                        Assert.AreEqual((true, false, false), (Arrow().Beam, Arrow().Faded, over), fx[now].K + " oynarken");
                        held.Add(now);
                    });
                }
                finally { board.EffectPlaying -= On; }
                Assert.AreEqual((last + 1, last), (now, held.Count), "her darbe ışın yanarken oynadı");
            });
        }

        /// <summary>B5 devri: evre içinde tahtadan kalkan birimin etiketi düşüş başlarken kalkar ve odak onu göstermeye devam etse de sonraki
        /// Sync'e dek açılmaz; makinenin sıra kutusu yalnız Alt'ta, "oynamış" olarak kalır. Sync'ten sonra yatan uzman üstüne gelinince okunur.</summary>
        [TestCase("die")]
        [TestCase("fall")]
        [TestCase("evac")]
        [TestCase("scrap")]
        [TestCase("dog-down")]
        [TestCase("device-break")]
        public void FallenUnit_LosesItsLabelWithTheFall(string kind)
        {
            WithRaid((board, live, B) =>
            {
                var pawn = FacilityDeskKit.Standing(B)[0];
                var machine = B.Units.First(v => v.Side == 'e' && Baskin.OnBoard(v) && Baskin.Intents(B).Any(i => i.Unit == v.Id));
                var focus = new RaidLabelFocus { Phase = RaidLabelFocus.Stage.Machines, SelectedUnit = pawn.Id, ActiveMachine = machine.Id, RecentHits = new[] { pawn.Id } };
                board.Sync(B, live.MarksFor(live.Current));
                board.SetLabelFocus(focus);
                foreach (var u in new[] { pawn, machine })
                {
                    Assert.IsTrue(board.VisibleLabels.Any(l => l.unit == u.Id && l.name == Hp), "düşüşten önce açık");
                    int steps = 0;
                    Play(board.Animate(B, new List<Baskin.Fx> { new Baskin.Fx { K = kind, Unit = u.Id, X = u.X, Y = u.Y, Dy = -1 } }, true), () =>
                    {
                        steps++;
                        Assert.IsFalse(board.VisibleLabels.Any(l => l.unit == u.Id), kind + " " + u.Type + ", adım " + steps + ": etiket duruyor");
                    });
                    Assert.Greater(steps, 0);
                    // Odak değişse de (üstüne gelme, sıra) açılmaz
                    var over = focus; over.HoverTile = (u.X, u.Y);
                    board.SetLabelFocus(over);
                    Assert.IsFalse(board.VisibleLabels.Any(l => l.unit == u.Id), kind + " " + u.Type + ": odak değişince geri geldi");
                    board.SetLabelFocus(focus);
                }
                Assert.AreEqual(0, board.VisibleLabels.Count(), "ikisi de düştü");
                var alt = focus; alt.ShowAllOrders = true;
                board.SetLabelFocus(alt);
                Assert.IsTrue(board.VisibleLabels.All(l => l.name == Order), "Alt yalnız kutuları açar");
                Assert.IsTrue(board.VisibleLabels.Any(l => l.unit == machine.Id), "düşen makinenin kutusu evrenin sonuna dek Alt'ta");

                pawn.Dead = true; pawn.Hp = 0;
                board.Sync(B, live.MarksFor(live.Current));
                board.SetLabelFocus(new RaidLabelFocus { HoverTile = (pawn.X, pawn.Y) });
                CollectionAssert.AreEquivalent(new[] { Hp, State }, board.VisibleLabels.Where(l => l.unit == pawn.Id).Select(l => l.name), "yatan uzmanın üstünde etiketi ve DÜŞTÜ");
            });
        }

        /// <summary>Ek5-D5 (PROMPT §3.6; görünüşü SonSalter_BaskinYenileme PROMPT §5): üstüne gelinen telsiz istasyonu ekibin yeşiliyle, kopya dolabı, sunucu
        /// sektörünün hedef dolabı (düğüm, çekirdek), engel, hurda, enkaz ve koku yayıcı kırmızıyla, yalnız can kareleriyle açılır; adı inceleme kartının başlığında,
        /// iki dilde. Canını göstermeyen soğutma ünitesi adıyla açılır. Etiketler modelin tepesinden (telsiz istasyonu 1,20'den) 22 px yukarıda. Bütün sıra
        /// kutuları açıkken de tek etiket odur.</summary>
        [Test]
        public void Buildings_OpenTheirOwnLabel_UnderTheCursor()
        {
            WithRaid((board, live, B) =>
            {
                float px = Layer(board).GetComponent<Canvas>().scaleFactor;
                var free = Enumerable.Range(0, 64).Where(k => Baskin.CellAt(B, k % 8, k / 8).T == "floor" && Baskin.CellAt(B, k % 8, k / 8).O == null && Baskin.CellAt(B, k % 8, k / 8).Vent == 0 && Baskin.UnitAt(B, k % 8, k / 8) == null
                    && k % 8 > 1 && k % 8 < 6 && k / 8 > 1 && k / 8 < 6).Take(5).ToArray();
                const string Team = "87E7AB", Machine = "FF5C4A", Neutral = "5B6469";
                var kinds = new[] { (k: Baskin.StationKind, hp: 3, pips: 3, tr: "Telsiz istasyonu", en: "Radio station", line: Team), (k: "cool", hp: 1, pips: 0, tr: "Soğutma ünitesi", en: "Cooling unit", line: Neutral),
                    (k: "spawner", hp: 2, pips: 2, tr: "Kopya dolabı", en: "Replica cabinet", line: Machine), (k: "node", hp: 7, pips: 7, tr: "YZ düğüm dolabı", en: "AI node cabinet", line: Machine),
                    (k: "core", hp: 5, pips: 5, tr: "Çekirdek dolabı", en: "Core cabinet", line: Machine), (k: "tel", hp: 2, pips: 2, tr: "Tel örgü", en: "Wire mesh", line: Machine),
                    (k: "kalas", hp: 3, pips: 3, tr: "Kalas duvar", en: "Plank wall", line: Machine), (k: "hurda", hp: 1, pips: 1, tr: "Hurda", en: "Scrap", line: Machine),
                    (k: "enkaz", hp: 2, pips: 2, tr: "Enkaz yığını", en: "Rubble pile", line: Machine), (k: "yayici", hp: 2, pips: 2, tr: "Koku yayıcı", en: "Scent emitter", line: Machine) };
                Assert.AreEqual(5, free.Length, "boş kare");
                // Hedef dolap yalnız sunucu görevinde dolaptır (ikmalde KASA); bölge olayı yok (kuralın karesinde kart kuralındır)
                B.Params.MissionKind = "server"; B.Ev = null;
                // Beş kareye sırayla beşer nesne
                foreach (var (lang, from) in new[] { (DeskLang.Tr, 0), (DeskLang.En, 0), (DeskLang.Tr, 5), (DeskLang.En, 5) })
                {
                    for (int i = 0; i < free.Length; i++) Baskin.CellAt(B, free[i] % 8, free[i] / 8).O = new Baskin.Obj { K = kinds[from + i].k, Hp = kinds[from + i].hp, Max = kinds[from + i].hp };
                    DeskLoc.Instance.SetLanguage(lang);
                    FacilityMovesTestKit.Republish(live);
                    for (int i = 0; i < free.Length; i++)
                    {
                        var (kind, hp, pips, tr, en, line) = kinds[from + i]; int x = free[i] % 8, y = free[i] / 8; string what = kind + " " + lang, name = lang == DeskLang.Tr ? tr : en;
                        board.SetLabelFocus(new RaidLabelFocus { HoverTile = (x, y), ShowAllOrders = true });
                        var shown = Shown(board, what);
                        Assert.IsTrue(shown.Where(l => l.name != Object).All(l => l.name == Order), what + ": sıra kutularından başka etiket yok");
                        var label = shown.Single(l => l.name == Object).label;
                        Assert.AreEqual((x, y), (shown.Single(l => l.name == Object).x, shown.Single(l => l.name == Object).y), what);
                        var so = new SerializedObject(label.Box); var dots = so.FindProperty("pips");
                        Image Img(string field) => (Image)so.FindProperty(field).objectReferenceValue;
                        var squares = Enumerable.Range(0, dots.arraySize).Select(d => (Image)dots.GetArrayElementAtIndex(d).objectReferenceValue).Where(d => d.gameObject.activeSelf).ToList();
                        Assert.AreEqual((pips, pips), (label.Health, squares.Count), what + " can kareleri");
                        foreach (var d in squares) Assert.AreEqual(line, ColorUtility.ToHtmlStringRGB(d.color), what + " can karesinin rengi");
                        Assert.IsTrue(Img("edgeLine").gameObject.activeSelf, what + " çizgisi"); Assert.AreEqual(line, ColorUtility.ToHtmlStringRGB(Img("edgeLine").color), what + " çizgisi");
                        Assert.IsFalse(Img("target").gameObject.activeSelf, what + ": simgesiz");
                        var captions = label.Box.GetComponentsInChildren<TMP_Text>(false);
                        if (pips > 0) Assert.IsEmpty(captions.Select(t => t.text), what + ": yazısız");
                        else
                        {
                            var caption = captions.Single(t => t.text.Length > 0);
                            Assert.AreEqual(DeskText.Upper(name, lang), caption.text, what);
                            caption.ForceMeshUpdate(); Assert.IsFalse(caption.isTextOverflowing, what + ": yazı taşıyor");
                            Assert.AreEqual("E9EDEB", ColorUtility.ToHtmlStringRGB(caption.color), what + " yazısının rengi");
                        }
                        // Telsiz istasyonu 1,20'ye, tepe lambasının üstüne bağlanır (SonSalter_TelsizIstasyonu PROMPT §3; RaidLabelPlacement.civilHeight)
                        float top = kind == Baskin.StationKind ? 1.2f : board.GetComponentsInChildren<RaidPiece>().Single(p => p.Kind == kind && p.X == x && p.Y == y).VisualHeight;
                        var anchor = (Vector2)board.Camera.WorldToScreenPoint(RaidBoard3D.W(x, y) + Vector3.up * top);
                        var r = label.ScreenBounds;
                        Assert.AreEqual((pips > 0 ? 44 : 32) * px, r.height, 0.05f, what + " boyu"); Assert.AreEqual(anchor.x, r.center.x, 0.6f, what + " ortası"); Assert.AreEqual(anchor.y + 22 * px, r.center.y, 0.6f, what + " yeri");
                        // Adı etikette yazmadığı için inceleme kartında
                        Assert.AreEqual(name, FacilityMovesTestKit.Card(live, new Vector2Int(x, y)).Title, what + ": kartın başlığı");
                        live.ClearHover();
                    }
                }
            });
        }

        static T Private<T>(RaidBoard3D board, string field) => (T)typeof(RaidBoard3D).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(board);

        /// <summary>Ek5-D4 (D1 devri): darbe oynadığı an vurulanın açık etiketi yeni canı ve kırılan plakayı gösterir, evrenin sonundaki Sync'i
        /// beklemez; iki plakadan biri kırılınca plaka kalır; kalkanın ve verilen plakanın zırhı, nesnenin canı da. Durum okunur, değişmez.</summary>
        [Test]
        public void Blow_RewritesTheVictimsLabelAtOnce()
        {
            WithRaid((board, live, B) =>
            {
                var pawn = FacilityDeskKit.Standing(B)[0];
                var machine = B.Units.First(v => v.Side == 'e' && Baskin.OnBoard(v));
                int at = Enumerable.Range(0, 64).First(k => Baskin.CellAt(B, k % 8, k / 8).O is { } o && Pipped(B, o.K));
                var obj = Baskin.CellAt(B, at % 8, at / 8).O;
                pawn.Hp = pawn.Max = 4; pawn.Armor = 2; machine.Armor = 0; obj.Hp = obj.Max = 3;
                FacilityMovesTestKit.Republish(live);
                var labels = Private<Dictionary<int, RaidWorldLabel>>(board, "hpLabels");
                RaidWorldLabel tag = labels[pawn.Id], foe = labels[machine.Id], thing = labels[-at - 1];
                Assert.AreEqual((4, true), (tag.Health, tag.Plated)); Assert.AreEqual((machine.Hp, false), (foe.Health, foe.Plated)); Assert.AreEqual(3, thing.Health);
                // Core'un sonucu durumda, efektleri listede; tahta hâlâ evreden önceki hâlinde (köprünün akışı)
                pawn.Hp = 1; pawn.Armor = 0; machine.Armor = 1; obj.Hp = 1;
                Baskin.Fx Fx(string k, Baskin.Unit u, int n = 0) => new Baskin.Fx { K = k, Unit = u.Id, X = u.X, Y = u.Y, N = n };
                var fx = new List<Baskin.Fx> { Fx("plate", pawn), Fx("plate", pawn), Fx("dmg", pawn, 1), Fx("shield", machine), new Baskin.Fx { K = "dmg", X = at % 8, Y = at / 8, N = 2, Obj = obj.K }, Fx("dmg", pawn, 2) };
                var pawns = new[] { (4, true), (4, false), (3, false), (3, false), (3, false), (1, false) };
                int now = -1, steps = 0;
                void On(Baskin.Fx f, int index, int count) { now = index; board.SetLabelFocus(board.LabelFocus.After(f)); }
                board.SetLabelFocus(new RaidLabelFocus { Phase = RaidLabelFocus.Stage.Machines });
                board.EffectPlaying += On;
                try
                {
                    Play(board.Animate(B, fx, true), () =>
                    {
                        if (now < 0) return;
                        steps++;
                        Assert.IsTrue(board.VisibleLabels.Any(l => l.unit == pawn.Id && l.name == Hp), "vurulanın etiketi açık, efekt " + now);
                        Assert.AreEqual(pawns[now], (tag.Health, tag.Plated), "uzmanın canı ve plakası, efekt " + now);
                        Assert.AreEqual((machine.Hp, now >= 3), (foe.Health, foe.Plated), "kalkan, efekt " + now);
                        Assert.AreEqual(now >= 4 ? 1 : 3, thing.Health, "nesnenin canı, efekt " + now);
                        Assert.IsEmpty(Texts(tag), "etikette yazı yok");
                        Assert.IsFalse(board.VisibleLabels.Any(l => l.unit == machine.Id || l.name == Object), "yazmak kapalı etiketi açmaz");
                    });
                }
                finally { board.EffectPlaying -= On; }
                Assert.AreEqual(5, now); Assert.Greater(steps, 6);
                Assert.AreEqual((1, 0, 1, 1), (pawn.Hp, pawn.Armor, machine.Armor, obj.Hp), "durum değişmedi");
                // Eşitleme aynı değerleri yazar: etikette sıçrama yok
                FacilityMovesTestKit.Republish(live);
                Assert.AreEqual((1, false), (tag.Health, tag.Plated)); Assert.AreEqual((machine.Hp, true), (foe.Health, foe.Plated)); Assert.AreEqual(1, thing.Health);
            });
        }

        static string Texts(RaidWorldLabel label) => string.Join("|", label.Box.GetComponentsInChildren<TMP_Text>(true).Where(t => t.gameObject.activeSelf).Select(t => t.text));

        /// <summary>Core'un gerçek makine evreleri: canlandırma bitince her birimin ve nesnenin etiketi, Sync'ten önce, durumdaki canı ve plakayı
        /// gösterir (efektlerden yürüyen değer durumla aynı yere varır; bir iki plakalı uzmanlar dahil).</summary>
        [Test]
        public void Blows_OfRealPhases_LeaveTheLabelsAtTheState()
        {
            WithRaid((board, live, B) =>
            {
                var labels = Private<Dictionary<int, RaidWorldLabel>>(board, "hpLabels");
                int phases = 0, hits = 0, plates = 0, compared = 0;
                // Atış çizgisinin meş'i EditMode'da MeshFilter.mesh uyarısını hata olarak yazar (canlandırma yalnız Play için); başka hata
                // canlandırma adım adım yürütüldüğünden doğrudan testten çıkar
                LogAssert.ignoreFailingMessages = true;
                for (int turn = 0; turn < 14 && B.Phase == "player"; turn++)
                {
                    var team = FacilityDeskKit.Standing(B);
                    if (team.Length == 0) break;
                    // Kurulum: makinelerin hepsi hedefli, uzmanların ve istasyonların canı bol; zırhlar tura göre 0, 1, 2
                    FacilityDeskKit.Arm(B);
                    for (int i = 0; i < team.Length; i++) { team[i].Max = 9; team[i].Hp = 9; team[i].Armor = (turn + i) % 3; }
                    foreach (var s in Baskin.Stations(B)) { s.O.Max = 9; s.O.Hp = 9; }
                    FacilityMovesTestKit.Republish(live);
                    var units = B.Units.Where(Baskin.OnBoard).ToList();
                    var objects = Enumerable.Range(0, 64).Where(k => Baskin.CellAt(B, k % 8, k / 8).O is { } o && Pipped(B, o.K)).Select(k => (k, o: Baskin.CellAt(B, k % 8, k / 8).O)).ToList();
                    foreach (var u in units) Assert.AreEqual((u.Hp, u.Armor > 0), (labels[u.Id].Health, labels[u.Id].Plated), "eşitleme, " + u.Type);
                    Assert.IsTrue(Baskin.EndTurn(B));
                    var fx = new List<Baskin.Fx>(B.FxList);
                    hits += fx.Count(f => f.K == "dmg" && f.Unit > 0); plates += fx.Count(f => f.K == "plate");
                    Play(board.Animate(B, fx, true), () => { });
                    string list = "tur " + turn + ": " + string.Join(" ", fx.Select(f => f.K + (f.Unit > 0 ? "#" + f.Unit : "") + (f.N != 0 ? "×" + f.N : "")));
                    foreach (var u in units.Where(Baskin.OnBoard)) { compared++; Assert.AreEqual((u.Hp, u.Armor > 0), (labels[u.Id].Health, labels[u.Id].Plated), u.Type + "#" + u.Id + " · " + list); }
                    foreach (var (k, o) in objects.Where(p => Baskin.CellAt(B, p.k % 8, p.k / 8).O == p.o)) { compared++; Assert.AreEqual(o.Hp, labels[-k - 1].Health, o.K + " · " + list); }
                    phases++;
                }
                Debug.Log("[Ek5-D4] " + phases + " evre, " + hits + " hasar, " + plates + " plaka, " + compared + " etiket durumla aynı");
                Assert.Greater(phases, 5); Assert.Greater(hits, 5); Assert.Greater(plates, 3);
            });
        }

        /// <summary>Ek5-D4 (SonSalter_BaskinYenileme veri/hud_olculer.json › hasar): darbe oynadığı an, dizilişten bağımsız, her vurulan karede hasar damgası
        /// 78 × 56, karenin ortasında, 1,1 yüksekliğinin 27 px üstünde; aynı hedefte tek damga. Darbenin yazısı açık etikete ve damganın yerine değmez.</summary>
        [Test]
        public void DamageBox_OpensWithTheBlow_AtTheDesignsPlace()
        {
            WithRaid((board, live, B) =>
            {
                float px = Layer(board).GetComponent<Canvas>().scaleFactor;
                var boxes = Private<Dictionary<int, RaidWorldLabel>>(board, "damageBoxes");
                Rect Box(RaidWorldLabel l) => l.ScreenBounds;
                List<RaidWorldLabel> Popups() => board.GetComponentsInChildren<RaidWorldLabel>(true).Where(l => l.name == "Effect popup").ToList();
                void Placed(RaidWorldLabel l, int x, int y, string text, string what)
                {
                    var r = Box(l);
                    var anchor = (Vector2)board.Camera.WorldToScreenPoint(RaidBoard3D.W(x, y) + Vector3.up * 1.1f);
                    Assert.AreEqual(78 * px, r.width, 0.05f, what + " eni"); Assert.AreEqual(56 * px, r.height, 0.05f, what + " boyu");
                    Assert.AreEqual(0, r.center.x - anchor.x, 0.05f, what + " ortada"); Assert.AreEqual(27 * px, r.center.y - anchor.y, 0.05f, what + " yukarıda");
                    Assert.AreEqual(text, Texts(l), what);
                }
                var unitsHit = FacilityDeskKit.Standing(B).Concat(B.Units.Where(v => v.Side == 'e' && Baskin.OnBoard(v))).ToList();
                foreach (var u in unitsHit)
                {
                    board.SetLabelFocus(new RaidLabelFocus { HoverTile = (u.X, u.Y) });
                    RaidWorldLabel first = null;
                    foreach (int n in new[] { 1, 2 })
                    {
                        // Darbenin ilk adımı: kutu o anda açık (gecikmesiz)
                        var routine = board.Animate(B, new List<Baskin.Fx> { new Baskin.Fx { K = "dmg", Unit = u.Id, X = u.X, Y = u.Y, N = n } }, true);
                        Assert.IsTrue(routine.MoveNext());
                        Placed(boxes[u.Id], u.X, u.Y, "−" + n, u.Type + " −" + n);
                        if (n == 1) first = boxes[u.Id];
                        else Assert.IsTrue(first == null && boxes.Count(b => b.Key == u.Id) == 1, u.Type + ": yeni darbe eski kutuyu kapatır");
                        Play(routine, () => { });
                    }
                    FacilityMovesTestKit.Republish(live);
                    foreach (string kind in new[] { "plate", "ice", "brittle" })
                        foreach (bool open in new[] { true, false })
                        {
                            board.SetLabelFocus(open ? new RaidLabelFocus { HoverTile = (u.X, u.Y) } : default);
                            var before = Popups();
                            Assert.IsTrue(board.Animate(B, new List<Baskin.Fx> { new Baskin.Fx { K = kind, Unit = u.Id, X = u.X, Y = u.Y } }, true).MoveNext());
                            var popup = Popups().Except(before).Single().ScreenBounds;
                            string what = u.Type + " · " + kind + " · etiket " + open;
                            Assert.Greater(popup.yMin, Box(boxes[u.Id]).yMax, what + ": hasar kutusunun yeri");
                            Assert.Less(popup.yMin - Box(boxes[u.Id]).yMax, 40 * px, what + ": karesinden kopmaz");
                            foreach (var l in board.VisibleLabels.Where(l => l.unit == u.Id)) Assert.Greater(popup.yMin, l.label.ScreenBounds.yMax, what + ": " + l.name + " örtülü");
                        }
                }
                // Nesne: aynı kutu, karenin kendi anahtarıyla
                int at = Enumerable.Range(0, 64).First(k => Baskin.CellAt(B, k % 8, k / 8).O is { } o && Places(B, o.K));
                Assert.IsTrue(board.Animate(B, new List<Baskin.Fx> { new Baskin.Fx { K = "dmg", X = at % 8, Y = at / 8, N = 1, Obj = Baskin.CellAt(B, at % 8, at / 8).O.K } }, false).MoveNext());
                Placed(boxes[-at - 1], at % 8, at / 8, "−1", "nesne");
                Debug.Log("[Ek5-D4] hasar kutusu " + unitsHit.Count + " birimde ve bir nesnede tasarımın yerinde");
            });
        }

        /// <summary>Tahtada yazı yok (SonSalter_BaskinYenileme PROMPT §5): uzmanın etiketi solda ekibin çizgisi ve yeşil can kareleri, makineninki yalnız kırmızı
        /// can kareleri; harf, simge ve kişi adı yazmaz (kartlarda).</summary>
        [Test]
        public void UnitLabels_AreOnlySquares_NoLetterIconOrName()
        {
            WithRaid((board, live, B) =>
            {
                T Of<T>(RaidScreenLabel l, string field) where T : UnityEngine.Object => (T)new SerializedObject(l).FindProperty(field).objectReferenceValue;
                int pawns = 0, machines = 0;
                foreach (var u in B.Units.Where(Baskin.OnBoard).ToList())
                {
                    bool machine = u.Side == 'e';
                    if (!machine && !Baskin.IsSpecialist(u)) continue;
                    board.SetLabelFocus(new RaidLabelFocus { HoverTile = (u.X, u.Y) });
                    var box = Shown(board, u.Type).Single(l => l.unit == u.Id && l.name == Hp).label.Box;
                    Assert.IsFalse(Of<TMP_Text>(box, "caption").gameObject.activeSelf, u.Type + ": yazısız"); Assert.IsFalse(Of<Image>(box, "target").gameObject.activeSelf, u.Type + ": simgesiz");
                    var line = Of<Image>(box, "edgeLine"); var style = box.Style;
                    Assert.AreEqual(!machine, line.gameObject.activeSelf, u.Type + ": sol çizgi yalnız ekipte"); if (!machine) Assert.AreEqual(style.teamColor, line.color, u.Type + " çizgisi");
                    var list = new SerializedObject(box).FindProperty("pips");
                    var squares = Enumerable.Range(0, list.arraySize).Select(i => (Image)list.GetArrayElementAtIndex(i).objectReferenceValue).Where(p => p.gameObject.activeSelf).ToList();
                    Assert.AreEqual(u.Max, squares.Count, u.Type + " can kareleri"); Assert.AreEqual(u.Hp, squares.Count(p => p.color == (machine ? style.machineColor : style.teamColor)), u.Type + " dolu kareleri");
                    if (machine) { machines++; continue; }
                    pawns++;
                    Assert.IsNotEmpty(u.PersonName); Assert.IsFalse(Texts(board).Any(t => t.Contains(u.PersonName)), "kişi adı etikette");
                }
                Assert.Greater(pawns, 2); Assert.Greater(machines, 1);
            });
        }

        /// <summary>Ek5-D2b: yürüyen, itilen ya da hamle yapan birimin etiketleri parçasını izler (sıçramasını değil); gizli etiket de taşınır, yolda
        /// açılınca biriminin üstündedir. Eşitleme hepsini kareye döndürür.</summary>
        [Test]
        public void Labels_FollowTheirUnit_AlsoWhileHidden()
        {
            WithRaid((board, live, B) =>
            {
                var late = typeof(RaidBoard3D).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
                var machine = B.Units.First(v => v.Side == 'e' && Baskin.OnBoard(v) && Baskin.Intents(B).Any(i => i.Unit == v.Id));
                foreach (var (u, names) in new[] { (FacilityDeskKit.Standing(B)[0], new[] { Hp }), (machine, new[] { Hp, Order }) })
                {
                    var over = new RaidLabelFocus { HoverTile = (u.X, u.Y) };
                    board.SetLabelFocus(over);
                    var home = Shown(board, "durur").Where(l => l.unit == u.Id).ToDictionary(l => l.name, l => l.label.transform.position);
                    CollectionAssert.AreEquivalent(names, home.Keys);
                    var piece = board.UnitPiece(u.Id).transform;
                    var from = piece.position;
                    foreach (bool hidden in new[] { false, true })
                        foreach (var step in new[] { new Vector3(.4f, .25f, 0), new Vector3(1, 0, -.6f), Vector3.zero })
                        {
                            board.SetLabelFocus(hidden ? default : over);
                            piece.position = from + step;
                            late.Invoke(board, null);
                            board.SetLabelFocus(over);
                            foreach (var l in Shown(board, "yürür").Where(l => l.unit == u.Id))
                                Assert.Less(Vector3.Distance(home[l.name] + new Vector3(step.x, 0, step.z), l.label.transform.position), 1e-3f, u.Type + " · " + l.name + " · gizli " + hidden + " · " + step);
                        }
                }
            });
        }

        /// <summary>Ek5-D2b: etiketin altı, tasarımın tepe yüksekliğinde, içe aktarılmış Ek 5 prefab'ının gerçek tepesinin üstünde kalır (PROMPT §3.6:
        /// etiket modeli örtmez); her makine türü, uzman ve köpek.</summary>
        [Test]
        public void LabelAnchors_ClearTheRealModels()
        {
            WithRaid((board, live, B) =>
            {
                var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>("Assets/Corrigible/Settings/RaidPieceLibrary.asset");
                var place = board.LabelPlacement;
                var cam = board.Camera;
                float canvas = Layer(board).GetComponent<Canvas>().scaleFactor;
                // Etiketin ortasından altına (labels.ek5.unit.heightPx'in yarısı)
                float half = Private<Dictionary<int, RaidWorldLabel>>(board, "hpLabels").Values.First().Style.unitHeight / 2;
                var lines = new List<string>(); var low = new List<string>();
                foreach (var type in Baskin.UnitTypes.Where(t => t.Value.Side == 'e' || t.Key == "kopek" || t.Value.Short != null && t.Value.Ability != null))
                {
                    float top = type.Value.Side == 'e' ? place.MachineTop(type.Key) : type.Key == "kopek" ? place.dogHeight : place.pawnHeight;
                    float offset = (type.Value.Side == 'e' ? place.machine : place.pawn).y - half;
                    var piece = UnityEngine.Object.Instantiate(lib.Unit(type.Key), RaidBoard3D.W(3, 3), Quaternion.identity);
                    try
                    {
                        float real = piece.VisualHeight, gap = cam.WorldToScreenPoint(RaidBoard3D.W(3, 3) + Vector3.up * top).y / canvas + offset - cam.WorldToScreenPoint(RaidBoard3D.W(3, 3) + Vector3.up * real).y / canvas;
                        lines.Add(type.Key + " tepe " + top.ToString("0.00") + " model " + real.ToString("0.000") + " boşluk " + gap.ToString("0.0") + " px");
                        if (gap < 3) low.Add(lines.Last());
                    }
                    finally { UnityEngine.Object.DestroyImmediate(piece.gameObject); }
                }
                Debug.Log("[Ek5-D2b] tepeler\n" + string.Join("\n", lines));
                Assert.Greater(lines.Count, 18); Assert.IsEmpty(low, "etiket modelin tepesini örtüyor");
            });
        }

        /// <summary>İlk niyetli makinenin karesi (oyuncu evresinde; yoksa null).</summary>
        static Baskin.Pt? IntentTile(Baskin.BState B)
        {
            if (B == null || B.Phase != "player") return null;
            var first = Baskin.Intents(B).OrderBy(i => i.Order).FirstOrDefault();
            if (first == null) return null;
            var u = B.Units.FirstOrDefault(v => v.Id == first.Unit && !v.Dead);
            return u == null ? (Baskin.Pt?)null : new Baskin.Pt(u.X, u.Y);
        }

        /// <summary>Rehber sekmesi (Ek5-D6; R01, <c>sr7.js :38</c>; tahtanın sekmesi kaldı, öğretici 22 Aralık 2026'da kalktı): gösterilen karenin ekrandaki sağ köşesinin 6 px sağında, ortası 20 px üstünde;
        /// öteki etiketlerin altında; kare işaretiyle birlikte gelir gider; odak değişince ve tahta yeniden eşitlenince kalır, sonuç kartında yok;
        /// aynı karenin önizleme yazısını itmez; yeni kurulan tahtada boş.</summary>
        [Test]
        public void GuideTab_StandsAtTheTilesRightCorner_WithTheGuideMark()
        {
            const string Guide = "Guide tab";
            WithRaid((board, live, B) =>
            {
                var cam = board.Camera;
                var m = IntentTile(B);
                Assert.IsNotNull(m, "niyetli makine");
                int x = m.Value.X, y = m.Value.Y;
                var unit = B.Units.First(v => v.Side == 'e' && Baskin.OnBoard(v) && v.X == x && v.Y == y);
                var here = new RaidLabelFocus { HoverTile = (x, y) };
                bool Marked() => board.DesignLayer.Shown.Any(s => s.kind == RaidDesignMarkLayer.Kind.Guide && s.x == x && s.y == y);
                int Marks() => board.DesignLayer.Shown.Count(s => s.kind == RaidDesignMarkLayer.Kind.Guide);
                string Text() => board.VisibleLabels.Single(l => l.name == Guide).label.Box.GetComponentsInChildren<TMP_Text>(false).Single().text;
                void Place(string what)
                {
                    var tab = board.VisibleLabels.Single(l => l.name == Guide);
                    Assert.AreEqual((0, x, y), (tab.unit, tab.x, tab.y), what);
                    var corners = new[] { (-.5f, -.5f), (.5f, -.5f), (.5f, .5f), (-.5f, .5f) }.Select(d => cam.WorldToScreenPoint(RaidBoard3D.W(x + d.Item1, y + d.Item2))).ToList();
                    var right = corners.OrderByDescending(c => c.x).First();
                    var box = tab.label.ScreenBounds;
                    float px = box.height / 32;
                    Assert.AreEqual(right.x + 6 * px, box.xMin, .5f, what + ": sol kenar"); Assert.AreEqual(right.y + 20 * px, box.center.y, .5f, what + ": orta");
                    Assert.AreEqual(box, board.GuideTabBounds.Value, what);
                }

                board.SetLabelFocus(default);
                Assert.IsNull(board.GuideTabBounds); Assert.AreEqual(0, Marks());
                var previews = (List<RaidWorldLabel>)typeof(RaidBoard3D).GetField("paperLabels", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(board);
                Rect Preview()
                {
                    board.SetPreview(new List<(float, float, string, Color)> { (x, y, "−1", Color.red) }, new List<(int, int, int, int)>());
                    var box = previews.Single(p => p.gameObject.activeSelf).ScreenBounds;
                    board.ClearPreview();
                    foreach (var p in previews) p.SetVisible(false); // EditMode'da OnDisable çalışmaz: ekrandaki eşi de gizlensin
                    return box;
                }
                var bare = Preview(); board.SetLabelFocus(here); var beside = Preview(); board.SetLabelFocus(default);

                board.SetGuideTile((x, y), "ÜSTÜNE GEL");
                CollectionAssert.AreEqual(new[] { Guide }, Names(Shown(board, "boş odakta sekme")));
                Place("boş odak"); Assert.AreEqual("ÜSTÜNE GEL", Text()); Assert.IsTrue(Marked()); Assert.AreEqual(1, Marks());
                Assert.AreEqual(bare, Preview(), "önizleme yazısı etiketsizken yerinde");

                board.SetLabelFocus(here);
                CollectionAssert.AreEquivalent(new[] { Guide, Hp, Order }, Names(Shown(board, "üstüne gelinmiş")).Where(n => n != Hazard));
                Place("üstüne gelinmiş"); Assert.AreEqual(beside, Preview(), "önizleme yazısı etiketin yanında");
                Assert.AreEqual(0, board.VisibleLabels.Single(l => l.name == Guide).label.Box.transform.GetSiblingIndex(), "öteki etiketlerin altında");
                foreach (var l in board.VisibleLabels.Where(l => l.unit == unit.Id)) Assert.IsFalse(l.label.ScreenBounds.Overlaps(board.GuideTabBounds.Value), l.name + " sekmeye değiyor");

                board.SetLabelFocus(default);
                FacilityMovesTestKit.Republish(live);
                Place("yeniden eşitlendi"); Assert.IsTrue(Marked());
                board.SetLabelFocus(new RaidLabelFocus { Phase = RaidLabelFocus.Stage.Over });
                CollectionAssert.IsEmpty(Shown(board, "sonuç kartı")); Assert.IsNull(board.GuideTabBounds);
                board.SetLabelFocus(default);

                float wide = board.GuideTabBounds.Value.width;
                board.SetGuideTile((x, y), "HOVER");
                Assert.AreEqual("HOVER", Text()); Place("HOVER"); Assert.Less(board.GuideTabBounds.Value.width, wide);
                board.SetGuideTile((x, y));
                CollectionAssert.IsEmpty(Shown(board, "yazısız")); Assert.IsTrue(Marked(), "yazısız: yalnız kare işareti");
                board.SetGuideTile((x, y), "ÜSTÜNE GEL"); Place("yeniden");
                board.SetGuideTile(null);
                CollectionAssert.IsEmpty(Shown(board, "kaldırıldı")); Assert.AreEqual(0, Marks());
                FacilityMovesTestKit.Republish(live);
                CollectionAssert.IsEmpty(Shown(board, "kaldırıldı, yeniden eşitlendi").Where(l => l.name == Guide)); Assert.AreEqual(0, Marks());
                board.SetGuideTile((8, 0), "ÜSTÜNE GEL");
                CollectionAssert.IsEmpty(board.VisibleLabels.Where(l => l.name == Guide)); Assert.AreEqual(0, Marks(), "tahtanın dışı");

                board.SetGuideTile((x, y), "ÜSTÜNE GEL");
                board.Build(B); FacilityMovesTestKit.Republish(live);
                CollectionAssert.IsEmpty(board.VisibleLabels.Where(l => l.name == Guide), "yeni tahta boş"); Assert.AreEqual(0, Marks());
                board.SetGuideTile((x, y), "ÜSTÜNE GEL");
                Place("yeni tahta"); Assert.IsTrue(Marked());
                board.SetGuideTile(null);
            });
        }

        /// <summary>Ek5-V21: etiket çapasında durur; komşu etiketten ve HUD panelinden kaçmaz. Yalnız ekrandan taşan içeri çekilir; makinenin etiketi ve
        /// sıra kutusu aynı miktarda kayar.</summary>
        [Test]
        public void Labels_StayAtTheirAnchor_OnlyTheScreenEdgePullsThemIn()
        {
            WithRaid((board, live, B) =>
            {
                var cam = board.Camera;
                var machine = B.Units.First(v => v.Side == 'e' && Baskin.OnBoard(v) && Baskin.Intents(B).Any(i => i.Unit == v.Id));
                var focus = new RaidLabelFocus { HoverTile = (machine.X, machine.Y), ShowAllOrders = true, SelectedUnit = FacilityDeskKit.Standing(B)[0].Id };
                var home = cam.transform.position;
                var anchors = new Dictionary<RaidWorldLabel, Vector3>();
                void Apply(Vector3 at) { cam.transform.position = at; board.SetLabelFocus(focus); }
                Rect Screen() => cam.pixelRect;
                bool Inside(Rect r) { var s = Screen(); return r.xMin >= s.xMin - .5f && r.yMin >= s.yMin - .5f && r.xMax <= s.xMax + .5f && r.yMax <= s.yMax + .5f; }

                Apply(home);
                var labels = board.VisibleLabels.ToList();
                Assert.Greater(labels.Count, 3);
                foreach (var l in labels)
                {
                    Assert.IsTrue(Inside(l.label.ScreenBounds), l.name + ": tahtanın ortasında ekran içinde");
                    anchors[l.label] = l.label.transform.position;
                    l.label.ResetAnchor();
                    Assert.Less(Vector3.Distance(anchors[l.label], l.label.transform.position), 1e-4f, l.name + ": çapasından kaymış");
                }
                // Makinenin etiketinin ortası ekranın dört kenarına getirilir (Ek5-D2b: etiket artık makinenin tepesinde): etiketi ve kutusu birlikte içeri
                // çekilir, dönünce çapasına iner
                var at = labels.Single(l => l.unit == machine.Id && l.name == Hp).label.ScreenBounds.center;
                float unit = 2 * cam.orthographicSize / cam.pixelHeight;
                foreach (var (name, target) in new[] { ("sol", new Vector2(Screen().xMin, at.y)), ("sağ", new Vector2(Screen().xMax, at.y)), ("üst", new Vector2(at.x, Screen().yMax)), ("alt", new Vector2(at.x, Screen().yMin)) })
                {
                    Apply(home + cam.transform.right * ((at.x - target.x) * unit) + cam.transform.up * ((at.y - target.y) * unit));
                    var own = board.VisibleLabels.Where(l => l.unit == machine.Id).ToList();
                    CollectionAssert.AreEquivalent(new[] { Hp, Order }, own.Select(l => l.name));
                    var shifts = new List<Vector2>();
                    foreach (var l in own)
                    {
                        Assert.IsTrue(Inside(l.label.ScreenBounds), name + " · " + l.name + ": " + l.label.ScreenBounds + " ekran " + Screen());
                        shifts.Add((Vector2)cam.WorldToScreenPoint(l.label.transform.position) - (Vector2)cam.WorldToScreenPoint(anchors[l.label]));
                    }
                    Assert.Greater(shifts[0].magnitude, 1f, name + ": çekilmedi");
                    Assert.Less((shifts[0] - shifts[1]).magnitude, .5f, name + ": etiket ve kutu birlikte");
                }
                Apply(home);
                foreach (var pair in anchors) Assert.Less(Vector3.Distance(pair.Value, pair.Key.transform.position), 1e-3f, "kamera dönünce çapaya iner");
            });
        }
    }
}
