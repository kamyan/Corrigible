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
    /// Ek5-E7 · Geri al, EMRİ İLET ve makine evresinin paneli (<see cref="RaidCommandView"/>, RaidHud.prefab › Corners/Command; PROMPT_rev6_ek5.md §3.7).
    /// Beklenen yerler ve renkler tasarımın çiziminden (<c>kaynak/three/b7/ui7.js</c> › Geri al + EMRİ İLET) elle yazılıdır. Parçaların çizimi
    /// <see cref="SteelPanelGraphicTests"/>'te. Sahnesiz.
    /// </summary>
    public sealed class RaidCommandTests
    {
        const string Prefab = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab";
        const string Ink = "E9EDEB", Mute = "8A959A", Off = "5D676C", GoInk = "06271A";

        sealed class Rig
        {
            public RaidHudView Hud; public RaidCommandView View; public Button Undo, End; public Image UndoIcon; public UiHoverTarget Hover;
            public TMP_Text UndoLabel, EndLabel, EndKeyText, Title, Hint; public SteelPartGraphic Face, Key; public SteelPanelGraphic Machines;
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
                var view = (RaidCommandView)new SerializedObject(hud).FindProperty("command").objectReferenceValue; var so = new SerializedObject(view);
                T One<T>(string n) where T : Object { var o = so.FindProperty(n).objectReferenceValue as T; Assert.IsNotNull(o, n + " bağlı"); return o; }
                body(new Rig
                {
                    Hud = hud, View = view, Undo = One<Button>("undo"), End = One<Button>("end"), UndoIcon = One<Image>("undoIcon"), Hover = One<UiHoverTarget>("endHover"), UndoLabel = One<TMP_Text>("undoLabel"),
                    EndLabel = One<TMP_Text>("endLabel"), EndKeyText = One<TMP_Text>("endKeyText"), Title = One<TMP_Text>("machinesTitle"), Hint = One<TMP_Text>("machinesHint"),
                    Face = One<SteelPartGraphic>("endFace"), Key = One<SteelPartGraphic>("endKey"), Machines = One<SteelPanelGraphic>("machines"),
                });
            }
            finally { DeskLoc.Instance.SetLanguage(lang); Object.DestroyImmediate(canvas); }
        }

        static RaidViewModel Vm(string phase = "player", int turn = 2, bool undo = true, bool confirm = false, bool fast = false, bool over = false) =>
            new RaidViewModel { Turn = turn, Turns = 8, LastTurn = turn == 8, Phase = phase, Locked = phase != "player", CanUndo = undo && phase == "player", EndConfirm = confirm, FastMachines = fast, Finished = over };

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        static Vector2 Point(Rig r, Vector3 world)
        {
            var screen = (RectTransform)r.Hud.transform; Vector2 p = screen.InverseTransformPoint(world);
            return new Vector2(p.x - screen.rect.xMin, screen.rect.yMax - p.y);
        }

        /// <summary>Nesnenin 1920 × 1080 ekrandaki kutusu: sol üst köşeden, y aşağı (tasarımın ekseni).</summary>
        static void At(Rig r, Component on, float x, float y, float w, float h)
        {
            var c = new Vector3[4]; ((RectTransform)on.transform).GetWorldCorners(c); Vector2 a = Point(r, c[1]), b = Point(r, c[3]); string what = on.name + " " + a + " " + (b - a);
            Assert.AreEqual(x, a.x, .05f, what); Assert.AreEqual(y, a.y, .01f, what); Assert.AreEqual(w, b.x - a.x, .05f, what); Assert.AreEqual(h, b.y - a.y, .01f, what);
        }

        static void Text(Rig r, TMP_Text t, string s, float x, float y, DeskFont font, float px, bool center, string ink)
        {
            var at = Point(r, t.transform.position); Assert.AreEqual(s, t.text);
            Assert.AreEqual(x, at.x, .05f, s + " x"); Assert.AreEqual(y, at.y, .001f, s + " tabanı");
            Assert.AreSame(DeskTheme.Active.Font(font), t.font, s); Assert.AreEqual(px, t.fontSize, 1e-3f, s); Assert.AreEqual(0, t.characterSpacing, s); Assert.AreEqual(ink, Hex(t.color), s); Assert.AreEqual(1f, t.color.a, s);
            Assert.AreSame(RaidTheme.Active.steelText.For(t.font, t.color), t.fontSharedMaterial, s + " yazı malzemesi");
            Assert.AreEqual(VerticalAlignmentOptions.Baseline, t.verticalAlignment, s); Assert.AreEqual(center ? HorizontalAlignmentOptions.Center : HorizontalAlignmentOptions.Left, t.horizontalAlignment, s);
            Assert.IsFalse(t.enableAutoSizing, s); Assert.AreEqual(TextWrappingModes.NoWrap, t.textWrappingMode, s);
        }

        /// <summary>Türkçede düğmeler, yazılar ve Enter'in çerçevesi tasarımın çizdiği yerde (R01): Geri al vidasız panel, EMRİ İLET tek satırda.</summary>
        [Test]
        public void Prefab_SitsWhereTheDesignDrawsIt()
        {
            WithHud(r =>
            {
                r.View.Render(Vm());
                At(r, r.Undo, 1504, 976, 116, 88); At(r, r.End, 1632, 976, 272, 88); At(r, r.Face, 1632, 976, 272, 88); At(r, r.UndoIcon, 1548, 1003, 30, 22);
                At(r, r.Key, 1828, 1012, 56, 24);
                Text(r, r.UndoLabel, "Geri al", 1562, 1046, DeskFont.LfSemiBold, 17, true, Ink); Text(r, r.EndLabel, "EMRİ İLET", 1654, 1032, DeskFont.LfBold, 26, false, GoInk);
                Text(r, r.EndKeyText, "Enter", 1856, 1029, DeskFont.PlexMonoSemiBold, 14, true, GoInk);
                Assert.IsFalse(r.Undo.GetComponent<SteelPanelGraphic>().Screws, "küçük panel vidasız"); Assert.AreEqual((Part.Go, Part.GoKey), (r.Face.Kind, r.Key.Kind));
                Assert.AreSame(r.Face.transform, r.Key.transform.parent, "çerçeve düğmenin yeşiline karışır"); Assert.AreEqual(Ink, Hex(r.UndoIcon.color));
            });
        }

        /// <summary>Yazı Enter'in soluna (14 px arayla) sığmazsa Enter sağ üst köşeye (y 986), yazı alta (y 1042) geçer (PROMPT_rev6_ek5.md §3.7): Türkçede tek satır,
        /// İngilizcede SEND ORDERS iki satır. İkisinde de taşma ve üst üste binme yok.</summary>
        [Test]
        public void EndButton_EnLayout_MovesEnterKeyWhenTextOverflows()
        {
            WithHud(r =>
            {
                foreach (var (lang, text, tight) in new[] { (DeskLang.Tr, "EMRİ İLET", false), (DeskLang.En, "SEND ORDERS", true), (DeskLang.Tr, "EMRİ İLET", false) })
                {
                    DeskLoc.Instance.SetLanguage(lang); r.View.Render(Vm()); string what = lang + " " + r.EndLabel.text;
                    At(r, r.Key, 1828, tight ? 986 : 1012, 56, 24);
                    Text(r, r.EndLabel, text, 1654, tight ? 1042 : 1032, DeskFont.LfBold, 26, false, GoInk); Text(r, r.EndKeyText, "Enter", 1856, tight ? 1003 : 1029, DeskFont.PlexMonoSemiBold, 14, true, GoInk);
                    float right = 1654 + r.EndLabel.preferredWidth; Assert.AreEqual(tight, right + 14 > 1828, what + " sağ ucu " + right);
                    if (tight) { Assert.LessOrEqual(right, 1884, what + " düğmede"); Assert.Greater(1042 - r.EndLabel.font.faceInfo.capLine / r.EndLabel.font.faceInfo.pointSize * 26, 986 + 24, what + " Enter'in altında"); }
                }
            });
        }

        /// <summary>Kapalı Geri al: simge ve yazı soluk (C.off), panel saydamlaşmaz, tıklanmaz. Makine evresinde, geri alınacak hamle yokken, kilitliyken ve duraklatınca.</summary>
        [Test]
        public void Undo_TurnsDimWithoutFadingThePanel()
        {
            WithHud(r =>
            {
                RaidViewModel With(Action<RaidViewModel> set) { var vm = Vm(); set(vm); return vm; }
                foreach (var (vm, on, why) in new[] { (Vm(), true, "hamle var"), (Vm(undo: false), false, "hamle yok"), (Vm("enemy"), false, "makine evresi"), (With(v => v.Locked = true), false, "kilitli"), (With(v => v.Paused = true), false, "duraklatma"), (Vm(), true, "yeniden") })
                {
                    r.View.Render(vm); Assert.AreEqual(on, r.Undo.interactable, why); Assert.AreEqual(on ? Ink : Off, Hex(r.UndoIcon.color), why); Assert.AreEqual(1f, r.UndoIcon.color.a, why);
                    Text(r, r.UndoLabel, "Geri al", 1562, 1046, DeskFont.LfSemiBold, 17, true, on ? Ink : Off);
                    Assert.AreEqual(Color.white, r.Undo.GetComponent<SteelPanelGraphic>().color, why); Assert.IsEmpty(r.Undo.GetComponentsInParent<CanvasGroup>(true).Where(g => g.alpha < 1), why); Assert.AreEqual(Selectable.Transition.None, r.Undo.transition);
                }
            });
        }

        /// <summary>Makine evresinde EMRİ İLET'in yerinde, onun kutusunda panel (R04): iki dilde başlık ve Boşluk ipucu sığar; hız açıkken ipucu normal hızı söyler.</summary>
        [Test]
        public void MachinePhase_ShowsThePanelInTheButtonsPlace()
        {
            WithHud(r =>
            {
                r.View.Render(Vm()); Assert.IsTrue(r.End.gameObject.activeSelf); Assert.IsFalse(r.Machines.gameObject.activeSelf, "oyuncunun evresinde panel yok");
                foreach (var (lang, fast, title, hint) in new[] { (DeskLang.Tr, false, "MAKİNELER OYNUYOR", "Boşluk · hızlı yürüt"), (DeskLang.Tr, true, "MAKİNELER OYNUYOR", "Boşluk · normal hız"), (DeskLang.En, false, "MACHINES ACTING", "Space · fast forward"), (DeskLang.En, true, "MACHINES ACTING", "Space · normal speed") })
                {
                    DeskLoc.Instance.SetLanguage(lang); r.View.Render(Vm("enemy", fast: fast));
                    Assert.IsFalse(r.End.gameObject.activeSelf, "düğme gizli"); Assert.IsTrue(r.Machines.gameObject.activeInHierarchy); Assert.IsFalse(r.Machines.Screws || r.Machines.Selected || r.Machines.raycastTarget);
                    At(r, r.Machines, 1632, 976, 272, 88); Text(r, r.Title, title, 1768, 1018, DeskFont.LfBold, 19, true, Mute); Text(r, r.Hint, hint, 1768, 1044, DeskFont.PlexMonoRegular, 14, true, Off);
                    foreach (var t in new[] { r.Title, r.Hint }) Assert.LessOrEqual(t.preferredWidth, 272 - 16, t.text);
                }
                r.View.Render(Vm()); Assert.IsTrue(r.End.gameObject.activeSelf); Assert.IsFalse(r.Machines.gameObject.activeSelf);
            });
        }

        /// <summary>Son turda düğme açık ve basılır kalır, alt yazısı yok (SON TUR'u TUR paneli söyler); onayda ikisi de gizli (onay aynı
        /// yerde, Ek5-E10), vazgeçince geri gelir. Baskın biter bitmez (evre kazanıldı ya da
        /// kaybedildi; sonuç kartı gelmeden) ve sonuç kartında Geri al, düğme ve panel birlikte kalkar.</summary>
        [Test]
        public void LastTurn_KeepsTheButton_RaidOver_HidesAll()
        {
            WithHud(r =>
            {
                foreach (int turn in new[] { 2, 8 })
                {
                    r.View.Render(Vm(turn: turn, confirm: true)); Assert.IsFalse(new Component[] { r.Undo, r.End, r.Machines }.Any(c => c.gameObject.activeInHierarchy), "onay açık");
                    r.View.Render(Vm(turn: turn)); Assert.IsTrue(r.End.gameObject.activeInHierarchy && r.End.interactable, "turu düğme bitirir"); Assert.IsTrue(r.Undo.gameObject.activeInHierarchy);
                    CollectionAssert.AreEquivalent(new[] { "EMRİ İLET", "Enter" }, r.End.GetComponentsInChildren<TMP_Text>().Select(t => t.text));
                }
                foreach (var vm in new[] { Vm("won", 8), Vm("lost", 8), Vm("won", 8, over: true), Vm("enemy", 8, over: true) })
                {
                    r.View.Render(vm); Assert.IsFalse(new Component[] { r.Undo, r.End, r.Machines }.Any(c => c.gameObject.activeInHierarchy), vm.Phase + " " + vm.Finished);
                    r.View.Render(Vm()); Assert.IsTrue(r.Undo.gameObject.activeInHierarchy && r.End.gameObject.activeInHierarchy, "yeni baskında geri gelir");
                }
            });
        }

        /// <summary>EMRİ İLET'in yüzü üstüne gelince 2 px kalkar, basılıyken 2 px iner, basılmazken durur; tıklamayı alan kutu ve rehberin çapası yerinde kalır. Bağlanan
        /// komutlar doğru düğmede.</summary>
        [Test]
        public void EndButton_LiftsItsFace_NotItsClickArea()
        {
            WithHud(r =>
            {
                CollectionAssert.AreEquivalent(new[] { "Undo", "End" }, r.View.GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget).Select(g => g.name), "tıklanan kutular");
                foreach (var (on, id) in new[] { (r.End, "raid.end"), (r.Undo, "raid.undo") }) Assert.AreEqual(id, on.GetComponent<TutorialAnchor>().Id);
                void Is(float y, string when) { typeof(RaidCommandView).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(r.View, null); At(r, r.Face, 1632, 976 - y, 272, 88); At(r, r.End, 1632, 976, 272, 88); Assert.AreEqual(y, r.Face.rectTransform.anchoredPosition.y, when); }
                var press = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
                r.View.Render(Vm()); Is(0, "boşta"); r.Hover.OnPointerEnter(press); Is(2, "üstünde"); r.Hover.OnPointerDown(press); Is(-2, "basılı"); r.Hover.OnPointerUp(press); Is(2, "bırakınca");
                var locked = Vm(); locked.Locked = true; r.View.Render(locked); Is(0, "kilitli"); r.View.Render(Vm()); r.Hover.OnPointerExit(press); Is(0, "ayrılınca");
            });
        }
    }
}
