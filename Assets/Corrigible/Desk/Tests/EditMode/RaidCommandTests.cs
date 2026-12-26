using System;
using System.Linq;
using System.Reflection;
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
    /// Geri al, EMRİ İLET ve makine evresinin paneli (<see cref="RaidCommandView"/>, RaidHud.prefab › Corners/Command; SonSalter_BaskinYenileme
    /// PROMPT §5). Beklenen yerler ve renkler tasarımın ölçülerinden (<c>veri/hud_olculer.json</c> › emir, geriAl, makineler) elle yazılıdır.
    /// Parçaların çizimi <see cref="SteelPanelGraphicTests"/>'te. Sahnesiz.
    /// </summary>
    public sealed class RaidCommandTests
    {
        const string Prefab = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab";
        const string Ink = "F3EBE1", Ink2 = "D9D3C8", GoInk = "06271A", Ai = "FF5C4A", MachineInk = "FF8573", MachineFill = "180C0B";
        /// <summary>Kapalı Geri al'ın içi: #D9D3C8, panelin #141A1C'si üstünde %42.</summary>
        const string Off = "676864";
        /// <summary>Dilimler, makine panelinin zemini üstünde: biten #F3EBE1 %14, sıradaki #FF5C4A %20.</summary>
        const string Done = "372B29", Next = "461C18";

        sealed class Rig
        {
            public RaidHudView Hud; public RaidCommandView View; public Button Undo, End; public Image UndoIcon, Enter; public UiHoverTarget Hover;
            public TMP_Text UndoLabel, EndLabel, Sub, Title, Count; public SteelPartGraphic Face; public SteelPlateGraphic Machines, Line; public SteelPlateGraphic[] Slices;
            public SteelPlateGraphic[] Shown => Slices.Where(s => s.gameObject.activeSelf).ToArray();
        }

        sealed class Sent : IRaidCommands
        {
            public int Undos, Ends;
            public void Undo() => Undos++;
            public void EndTurn() => Ends++;
            public void SelectUnit(char letter) { } public void ClearSelection() { } public void HoverTile(Vector2Int tile) { } public void ClearHover() { }
            public void MoveSelectedTo(Vector2Int tile) { } public void ArmAbility() { } public void UseAbilityOn(Vector2Int tile) { } public void CancelPending() { }
            public void SpeedUpMachines(bool on) { } public void RequestRetreat() { } public void ToggleLog() { } public void ToggleRules() { } public void ContinueToReport() { } public void ArmAction() { } public void ChooseAction(int index) { }
        }

        /// <summary>HUD'un kopyası 1920 × 1080'lik boş bir tuvalde, Türkçe; dil sonra geri konur.</summary>
        static void WithHud(Action<Rig> body)
        {
            var canvas = new GameObject("Komut tuvali", typeof(Canvas)); var lang = DeskLoc.Instance.Lang;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                var screen = (RectTransform)new GameObject("Ekran", typeof(RectTransform)).transform; screen.SetParent(canvas.transform, false); screen.sizeDelta = new Vector2(1920, 1080);
                var hud = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab), screen, false).GetComponent<RaidHudView>();
                var root = (RectTransform)hud.transform; root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero; root.localScale = Vector3.one;
                var view = PersonCardProbe.Get<RaidCommandView>(hud, "command"); var so = new SerializedObject(view);
                T One<T>(string n) where T : Object => PersonCardProbe.Get<T>(so, n);
                body(new Rig
                {
                    Hud = hud, View = view, Undo = One<Button>("undo"), End = One<Button>("end"), UndoIcon = One<Image>("undoIcon"), Enter = One<Image>("enterIcon"), Hover = One<UiHoverTarget>("endHover"),
                    UndoLabel = One<TMP_Text>("undoLabel"), EndLabel = One<TMP_Text>("endLabel"), Sub = One<TMP_Text>("endSub"), Title = One<TMP_Text>("machinesTitle"), Count = One<TMP_Text>("machinesCount"),
                    Face = One<SteelPartGraphic>("endFace"), Machines = One<SteelPlateGraphic>("machines"), Line = One<SteelPlateGraphic>("machinesLine"), Slices = PersonCardProbe.All<SteelPlateGraphic>(view, "slices"),
                });
            }
            finally { DeskLoc.Instance.SetLanguage(lang); Object.DestroyImmediate(canvas); }
        }

        /// <param name="left">Daha oynayabilen kişi.</param>
        /// <param name="move">Kaçıncı makine oynuyor; <paramref name="moves"/> hepsi.</param>
        static RaidViewModel Vm(string phase = "player", int turn = 2, bool undo = true, bool confirm = false, bool fast = false, bool over = false, int left = 0, int move = 0, int moves = 0) => new RaidViewModel
        {
            Turn = turn, Phase = phase, Locked = phase != "player", CanUndo = undo && phase == "player", EndConfirm = confirm, FastMachines = fast, Finished = over, CanStillPlay = left, MachineMove = move, MachineMoves = moves,
        };

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        static Vector2 Point(Rig r, Vector3 world)
        {
            var screen = (RectTransform)r.Hud.transform; Vector2 p = screen.InverseTransformPoint(world);
            return new Vector2(p.x - screen.rect.xMin, screen.rect.yMax - p.y);
        }

        /// <summary>Nesnenin 1920 × 1080 ekrandaki kutusu: sol üst köşeden, y aşağı (tasarımın ekseni).</summary>
        static Rect Box(Rig r, Component on)
        {
            var c = new Vector3[4]; ((RectTransform)on.transform).GetWorldCorners(c); Vector2 a = Point(r, c[1]), b = Point(r, c[3]);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        static void At(Rig r, Component on, float x, float y, float w, float h)
        {
            var b = Box(r, on); string what = on.name + " " + b;
            Assert.AreEqual(x, b.x, .05f, what); Assert.AreEqual(y, b.y, .01f, what); Assert.AreEqual(w, b.width, .05f, what); Assert.AreEqual(h, b.height, .01f, what);
        }

        static void Text(Rig r, TMP_Text t, string s, float x, float y, DeskFont font, float px, HorizontalAlignmentOptions align, string ink)
        {
            var at = Point(r, t.transform.position); Assert.AreEqual(s, t.text);
            Assert.AreEqual(x, at.x, .05f, s + " x"); Assert.AreEqual(y, at.y, .001f, s + " tabanı");
            Assert.AreSame(DeskTheme.Active.Font(font), t.font, s); Assert.AreEqual(px, t.fontSize, 1e-3f, s); Assert.AreEqual(0, t.characterSpacing, s); Assert.AreEqual(ink, Hex(t.color), s); Assert.AreEqual(1f, t.color.a, s);
            Assert.AreSame(RaidTheme.Active.steelText.For(t.font, t.color), t.fontSharedMaterial, s + " yazı malzemesi");
            Assert.AreEqual(VerticalAlignmentOptions.Baseline, t.verticalAlignment, s); Assert.AreEqual(align, t.horizontalAlignment, s);
            Assert.IsFalse(t.enableAutoSizing, s); Assert.AreEqual(TextWrappingModes.NoWrap, t.textWrappingMode, s);
        }

        static float Wide(TMP_Text t) => t.GetPreferredValues(t.text).x;

        static void EndTexts(Rig r, string label, string sub)
        {
            Text(r, r.EndLabel, label, 1558, 1013, DeskFont.LfExtraBold, 35, HorizontalAlignmentOptions.Left, GoInk);
            Text(r, r.Sub, sub, 1559, 1040, DeskFont.LfSemiBold, 17, HorizontalAlignmentOptions.Left, GoInk);
        }

        /// <summary>Türkçede düğmeler, yazılar ve Enter'in simgesi tasarımın çizdiği yerde: Geri al çizgisiz panel, EMRİ İLET düz yeşil.</summary>
        [Test]
        public void Prefab_SitsWhereTheDesignDrawsIt()
        {
            WithHud(r =>
            {
                r.View.Render(Vm(left: 2));
                At(r, r.Undo, 1416, 960, 104, 104); At(r, r.End, 1532, 960, 372, 104); At(r, r.Face, 1532, 960, 372, 104); At(r, r.UndoIcon, 1448, 980, 40, 40); At(r, r.Enter, 1834, 986, 50, 50);
                Text(r, r.UndoLabel, "Geri al", 1468, 1041, DeskFont.LfSemiBold, 16, HorizontalAlignmentOptions.Center, Ink2); EndTexts(r, "EMRİ İLET", "2 kişi daha oynayabilir");
                Assert.AreEqual(SteelPanelGraphic.StripKind.None, r.Undo.GetComponent<SteelPanelGraphic>().Strip, "düğmede çizgi yok"); Assert.AreEqual(Part.Go, r.Face.Kind);
                Assert.IsNotNull(r.UndoIcon.sprite, "Geri al'ın simgesi"); Assert.IsNotNull(r.Enter.sprite, "Enter'in simgesi"); Assert.AreEqual((Ink2, GoInk), (Hex(r.UndoIcon.color), Hex(r.Enter.color)));
                foreach (var part in new Component[] { r.EndLabel, r.Sub, r.Enter }) Assert.AreSame(r.Face.transform, part.transform.parent, part.name + " yüzle birlikte küçülür");
            });
        }

        /// <summary>Alt yazı daha kaç kişinin oynayabildiğini söyler, kimse kalmayınca “Herkes oynadı”. İki dilde de iki yazı kendi puntosunda, Enter'in
        /// simgesinin soluna sığar (SEND ORDERS da).</summary>
        [Test]
        public void EndButton_SaysHowManyCanStillPlay_InBothLanguages()
        {
            WithHud(r =>
            {
                foreach (var (lang, left, label, sub) in new[]
                {
                    (DeskLang.Tr, 3, "EMRİ İLET", "3 kişi daha oynayabilir"), (DeskLang.Tr, 1, "EMRİ İLET", "1 kişi daha oynayabilir"), (DeskLang.Tr, 0, "EMRİ İLET", "Herkes oynadı"),
                    (DeskLang.En, 3, "SEND ORDERS", "3 more can act"), (DeskLang.En, 0, "SEND ORDERS", "Everyone has acted"), (DeskLang.Tr, 4, "EMRİ İLET", "4 kişi daha oynayabilir"),
                })
                {
                    DeskLoc.Instance.SetLanguage(lang); r.View.Render(Vm(left: left)); EndTexts(r, label, sub);
                    foreach (var t in new[] { r.EndLabel, r.Sub }) { float right = Point(r, t.transform.position).x + Wide(t); Assert.LessOrEqual(right, 1834, lang + " " + t.text + " Enter'in soluna sığar, sağ ucu " + right); }
                    Assert.IsTrue(r.Enter.gameObject.activeInHierarchy, "Enter'in simgesi görünür");
                }
            });
        }

        /// <summary>Kapalı Geri al: simge ve yazı %42'ye, paneli de saydama iner, tıklanmaz. Geri alınacak hamle yokken, kilitliyken ve duraklatınca;
        /// makine evresinde bütünüyle gizli.</summary>
        [Test]
        public void Undo_FadesWhenThereIsNothingToTakeBack()
        {
            WithHud(r =>
            {
                RaidViewModel With(Action<RaidViewModel> set) { var vm = Vm(); set(vm); return vm; }
                foreach (var (vm, on, why) in new[] { (Vm(), true, "hamle var"), (Vm(undo: false), false, "hamle yok"), (Vm("enemy"), false, "makine evresi"), (With(v => v.Locked = true), false, "kilitli"), (With(v => v.Paused = true), false, "duraklatma"), (Vm(), true, "yeniden") })
                {
                    r.View.Render(vm); Assert.AreEqual(on, r.Undo.interactable, why); Assert.AreEqual(vm.Phase != "enemy", r.Undo.gameObject.activeSelf, why);
                    Assert.AreEqual(on ? Ink2 : Off, Hex(r.UndoIcon.color), why); Assert.AreEqual(1f, r.UndoIcon.color.a, why + ": renk zeminle karışmış, opak");
                    Text(r, r.UndoLabel, "Geri al", 1468, 1041, DeskFont.LfSemiBold, 16, HorizontalAlignmentOptions.Center, on ? Ink2 : Off);
                    var panel = r.Undo.GetComponent<SteelPanelGraphic>(); Assert.AreSame(panel, r.Undo.targetGraphic); Assert.AreEqual(on ? 1 : .26f, panel.Opacity, 1e-4f, why); Assert.AreEqual(Color.white, panel.color, why);
                    Assert.IsEmpty(r.Undo.GetComponentsInParent<CanvasGroup>(true).Where(g => g.alpha < 1), why); Assert.AreEqual(Selectable.Transition.None, r.Undo.transition);
                }
            });
        }

        /// <summary>Makine evresinde Geri al ile EMRİ İLET'in yerinde, ikisinin kutusunda panel: başlık ve kaçıncı makinenin oynadığı iki dilde sığar;
        /// hız açık da kapalı da aynıdır (Boşluk'un ipucu yok).</summary>
        [Test]
        public void MachinePhase_ShowsThePanelInTheButtonsPlace()
        {
            WithHud(r =>
            {
                r.View.Render(Vm()); Assert.IsTrue(r.End.gameObject.activeSelf); Assert.IsFalse(r.Machines.gameObject.activeSelf, "oyuncunun evresinde panel yok");
                foreach (var (lang, fast, title) in new[] { (DeskLang.Tr, false, "Makineler oynuyor"), (DeskLang.Tr, true, "Makineler oynuyor"), (DeskLang.En, false, "Machines are acting"), (DeskLang.En, true, "Machines are acting") })
                {
                    DeskLoc.Instance.SetLanguage(lang); r.View.Render(Vm("enemy", fast: fast, move: 12, moves: 24)); string what = lang + " " + fast;
                    Assert.IsFalse(r.Undo.gameObject.activeSelf || r.End.gameObject.activeSelf, what + ": düğmeler gizli"); Assert.IsTrue(r.Machines.gameObject.activeInHierarchy, what);
                    At(r, r.Machines, 1416, 960, 488, 104); At(r, r.Line, 1416, 960, 5, 104); Assert.AreEqual((MachineFill, Ai), (Hex(r.Machines.Fill), Hex(r.Line.Fill)), what); Assert.AreEqual((1f, 1f), (r.Machines.Fill.a, r.Line.Fill.a), what);
                    Text(r, r.Title, title, 1443, 1000, DeskFont.LfBold, 27, HorizontalAlignmentOptions.Left, MachineInk); Text(r, r.Count, "12/24", 1884, 1000, DeskFont.PlexMonoSemiBold, 22, HorizontalAlignmentOptions.Right, Ink);
                    CollectionAssert.AreEquivalent(new[] { title, "12/24" }, r.Machines.GetComponentsInChildren<TMP_Text>().Select(t => t.text), what + ": başka yazı yok");
                    Assert.LessOrEqual(1443 + Wide(r.Title) + 14, 1884 - Wide(r.Count), what + ": başlık sayıya değmez");
                }
                r.View.Render(Vm()); Assert.IsTrue(r.Undo.gameObject.activeSelf && r.End.gameObject.activeSelf); Assert.IsFalse(r.Machines.gameObject.activeSelf);
            });
        }

        /// <summary>Her makineye bir dilim: panelin 27 px solundan 20 px sağına eşit böler, aralarında 7 px. Oynayan kırmızı, bitenler soluk açık,
        /// sıradakiler soluk kırmızı. Makine yoksa sayı da dilim de yok; dilimden çok makinede dilimler panelde kalır, sayı doğruyu söyler.</summary>
        [Test]
        public void MachineSlices_FollowWhoseMoveItIs()
        {
            WithHud(r =>
            {
                foreach (int moves in new[] { 1, 2, 4, 7, r.Slices.Length, r.Slices.Length + 6 })
                {
                    r.View.Render(Vm("enemy", move: 1, moves: moves)); int n = Mathf.Min(moves, r.Slices.Length); var shown = r.Shown;
                    Assert.AreEqual(n, shown.Length, moves + " makine"); CollectionAssert.AreEqual(r.Slices.Take(n), shown, "soldan sağa"); Assert.AreEqual("1/" + moves, r.Count.text);
                    float wide = (441f - 7 * (n - 1)) / n; Assert.Greater(wide, 7, moves + " makinede dilim görünür");
                    for (int i = 0; i < n; i++) At(r, shown[i], 1443 + i * (wide + 7), 1015, wide, 30);
                    Assert.AreEqual(1884, Box(r, shown[n - 1]).xMax, .05f, moves + " makine: son dilim sağ payda biter");
                }
                for (int now = 0; now <= 4; now++)
                {
                    r.View.Render(Vm("enemy", move: now, moves: 4)); Assert.AreEqual(now + "/4", r.Count.text);
                    CollectionAssert.AreEqual(Enumerable.Range(1, 4).Select(i => i < now ? Done : i == now ? Ai : Next), r.Shown.Select(s => Hex(s.Fill)), now + ". makine"); Assert.IsTrue(r.Shown.All(s => s.Fill.a == 1), "zeminle karışmış, opak");
                }
                r.View.Render(Vm("enemy")); Assert.IsEmpty(r.Shown, "makine yok"); Assert.IsFalse(r.Count.gameObject.activeSelf, "0/0 yazılmaz"); Assert.IsTrue(r.Title.gameObject.activeInHierarchy);
                r.View.Render(Vm("enemy", move: 1, moves: 3)); Assert.IsTrue(r.Count.gameObject.activeInHierarchy, "yeniden gelir"); Assert.AreEqual(3, r.Shown.Length);
            });
        }

        /// <summary>Düğme kaçıncı tur olursa olsun açık ve basılır kalır, tur sayısı yazmaz (tur sınırı yok); onayda ikisi de gizli (onay aynı
        /// yerde, Ek5-E10), vazgeçince geri gelir. Baskın biter bitmez (evre kazanıldı ya da
        /// kaybedildi; sonuç kartı gelmeden) ve sonuç kartında Geri al, düğme ve panel birlikte kalkar.</summary>
        [Test]
        public void AnyTurn_KeepsTheButton_RaidOver_HidesAll()
        {
            WithHud(r =>
            {
                foreach (int turn in new[] { 2, 8, 24 })
                {
                    r.View.Render(Vm(turn: turn, confirm: true)); Assert.IsFalse(new Component[] { r.Undo, r.End, r.Machines }.Any(c => c.gameObject.activeInHierarchy), "onay açık");
                    r.View.Render(Vm(turn: turn, left: 1)); Assert.IsTrue(r.End.gameObject.activeInHierarchy && r.End.interactable, "turu düğme bitirir"); Assert.IsTrue(r.Undo.gameObject.activeInHierarchy);
                    // Kayıt 28: tuş göstergeleri kalktı (RaidKeyCaps); Enter'in yazısı değil simgesi var
                    CollectionAssert.AreEquivalent(new[] { "EMRİ İLET", "1 kişi daha oynayabilir" }, r.End.GetComponentsInChildren<TMP_Text>().Select(t => t.text));
                }
                foreach (var vm in new[] { Vm("won", 8), Vm("lost", 8), Vm("won", 8, over: true), Vm("enemy", 8, over: true) })
                {
                    r.View.Render(vm); Assert.IsFalse(new Component[] { r.Undo, r.End, r.Machines }.Any(c => c.gameObject.activeInHierarchy), vm.Phase + " " + vm.Finished);
                    r.View.Render(Vm()); Assert.IsTrue(r.Undo.gameObject.activeInHierarchy && r.End.gameObject.activeInHierarchy, "yeni baskında geri gelir");
                }
                // Reddedilen oda raporu (olmamalı; RaidDataSource.FailRoom): oda bitmiş olsa da EMRİ İLET görünür ve basılır, olay şeridi
                // "EMRİ İLET ile yeniden dene" der (kayıt 28: tuş adı yazılmaz, yeniden deneme fareyle de olur)
                var held = Vm("won", 8); held.EventHeld = new RaidEventModel { Kind = RaidEventKind.Rejected, Reason = "Baskın yok." };
                r.View.Render(held);
                Assert.IsTrue(r.End.gameObject.activeInHierarchy && r.End.interactable, "reddedilen rapor: EMRİ İLET yeniden dener");
                Assert.IsFalse(r.Undo.interactable, "reddedilen raporda geri alınacak hamle yok");
                r.View.Render(Vm("won", 8)); Assert.IsFalse(r.End.gameObject.activeInHierarchy, "yeniden denenince (haber kalkınca) baskın bitmiş");
            });
        }

        /// <summary>EMRİ İLET'in yüzü basılıyken ortasına doğru 0,97'ye küçülür ve × 1,22 parlar, üstüne gelince durur, basılmazken basılı görünmez;
        /// tıklamayı alan kutu yerinde kalır. Tıkı yalnız iki düğme ve makine evresinin paneli tutar.</summary>
        [Test]
        public void EndButton_PressesItsFace_NotItsClickArea()
        {
            WithHud(r =>
            {
                CollectionAssert.AreEquivalent(new[] { "Undo", "End" }, r.View.GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget).Select(g => g.name), "tıkı tutan kutular");
                void Is(bool down, string when)
                {
                    typeof(RaidCommandView).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(r.View, null);
                    float w = down ? 372 * .97f : 372, h = down ? 104 * .97f : 104; At(r, r.Face, 1718 - w / 2, 1012 - h / 2, w, h); At(r, r.End, 1532, 960, 372, 104); Assert.AreEqual(down ? 1.22f : 1, r.Face.Light, 1e-4f, when);
                }
                var press = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
                r.View.Render(Vm()); Is(false, "boşta"); r.Hover.OnPointerEnter(press); Is(false, "üstünde"); r.Hover.OnPointerDown(press); Is(true, "basılı"); r.Hover.OnPointerUp(press); Is(false, "bırakınca");
                r.Hover.OnPointerDown(press); Is(true, "yeniden basılı"); var locked = Vm(); locked.Locked = true; r.View.Render(locked); Is(false, "kilitli"); r.View.Render(Vm()); r.Hover.OnPointerExit(press); Is(false, "ayrılınca");
            });
        }

        /// <summary>Komutlar doğru düğmede; bağ çözülünce ikisi de susar.</summary>
        [Test]
        public void Buttons_SendTheirOwnCommands()
        {
            WithHud(r =>
            {
                var sent = new Sent(); r.View.Render(Vm()); r.View.Bind(sent);
                r.Undo.onClick.Invoke(); Assert.AreEqual((1, 0), (sent.Undos, sent.Ends), "Geri al"); r.End.onClick.Invoke(); Assert.AreEqual((1, 1), (sent.Undos, sent.Ends), "EMRİ İLET");
                r.View.Unbind(); r.Undo.onClick.Invoke(); r.End.onClick.Invoke(); Assert.AreEqual((1, 1), (sent.Undos, sent.Ends), "bağ çözülür");
            });
        }
    }
}
