using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>KURALLAR kartı ve duraklatmanın testleri için ortak kurulum: 1920 × 1080'lik boş ekranda baskın HUD'unun ve panellerin kopyası (Ek5-E12c).</summary>
    sealed class RaidPanelsRig
    {
        public const string Prefab = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidPanels.prefab", HudPrefab = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab";
        public const string Ink = "E9EDEB", Ink2 = "AEB8BC", Mute = "8A959A";

        public RectTransform Screen; public RaidPanelsView Panels; public RaidHudView Hud; public readonly Commands Pressed = new Commands();

        /// <summary>Dil Türkçe başlar, sonra geri konur.</summary>
        public static void With(Action<RaidPanelsRig> body)
        {
            var canvas = new GameObject("Panel tuvali", typeof(Canvas)); var lang = DeskLoc.Instance.Lang;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr); var rig = new RaidPanelsRig();
                rig.Screen = (RectTransform)new GameObject("Ekran", typeof(RectTransform)).transform; rig.Screen.SetParent(canvas.transform, false); rig.Screen.sizeDelta = new Vector2(1920, 1080);
                rig.Hud = rig.Fill(HudPrefab).GetComponent<RaidHudView>(); rig.Panels = rig.Fill(Prefab).GetComponent<RaidPanelsView>();
                var so = new SerializedObject(rig.Hud); so.FindProperty("panels").objectReferenceValue = rig.Panels; so.ApplyModifiedPropertiesWithoutUndo();
                body(rig);
            }
            finally { DeskLoc.Instance.SetLanguage(lang); Object.DestroyImmediate(canvas); }
        }

        GameObject Fill(string prefab)
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(prefab), Screen, false); var r = (RectTransform)go.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; r.localScale = Vector3.one; return go;
        }

        public static RaidViewModel Vm(string panel = null, bool paused = false, bool over = false) => new RaidViewModel
        {
            Turn = 2, Turns = 10, Phase = over ? "lost" : "player", CanRetreat = true, OpenPanel = panel, Paused = paused, Finished = over, BlueprintWing = 1, ResultRows = Array.Empty<RaidResultRow>(), Team = Team("TEA"),
        };

        public static RaidTeamModel[] Team(string letters) => letters.Select(c => new RaidTeamModel { Letter = c, Name = c.ToString(), Hp = 3, Max = 3 }).ToArray();

        /// <summary>Ekranın sol üst köşesinden, y aşağı (tasarımın ekseni).</summary>
        public Vector2 Point(Vector3 world) { Vector2 p = Screen.InverseTransformPoint(world); return new Vector2(p.x - Screen.rect.xMin, Screen.rect.yMax - p.y); }
        public Rect Box(Component on) { var c = new Vector3[4]; ((RectTransform)on.transform).GetWorldCorners(c); Vector2 a = Point(c[1]), b = Point(c[3]); return Rect.MinMaxRect(a.x, a.y, b.x, b.y); }

        public void At(Component on, float x, float y, float w, float h)
        {
            var b = Box(on); string what = on.name + " " + b;
            Assert.AreEqual(x, b.x, .05f, what); Assert.AreEqual(y, b.y, .01f, what); Assert.AreEqual(w, b.width, .1f, what); Assert.AreEqual(h, b.height, .01f, what);
        }

        public void Text(TMP_Text t, string s, float x, float y, DeskFont font, float px, float spacing, string ink)
        {
            var at = Point(t.transform.position); Assert.AreEqual(s, Plain(t)); Assert.AreEqual(x, at.x, .05f, s + " x"); Assert.AreEqual(y, at.y, .001f, s + " tabanı");
            Assert.AreSame(DeskTheme.Active.Font(font), t.font, s); Assert.AreEqual(px, t.fontSize, 1e-3f, s); Assert.AreEqual(spacing, t.characterSpacing * px / 100, 1e-3f, s + " harf aralığı"); Assert.AreEqual(ink, Hex(t.color), s);
            Assert.AreSame(RaidTheme.Active.steelText.For(t.font, t.color), t.fontSharedMaterial, s + " yazı malzemesi"); Assert.AreEqual(VerticalAlignmentOptions.Baseline, t.verticalAlignment, s); Assert.IsFalse(t.enableAutoSizing, s);
        }

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <summary>Yazı, başındaki satır adımı etiketi olmadan.</summary>
        public static string Plain(TMP_Text t) => t.text.StartsWith("<line-height") ? t.text.Substring(t.text.IndexOf('>') + 1) : t.text;

        /// <summary>Dosyadaki görüntünün opak pikselleri (içe aktarma ayarı okunmaya kapalıdır).</summary>
        public static Color32[] Opaque(string path)
        {
            var t = new Texture2D(2, 2);
            try { Assert.IsTrue(t.LoadImage(File.ReadAllBytes(path)), path); return t.GetPixels32().Where(p => p.a == 255).ToArray(); }
            finally { Object.DestroyImmediate(t); }
        }

        public sealed class Commands : IRaidCommands
        {
            public int Rules, Cancels; public readonly System.Collections.Generic.List<bool> Pages = new System.Collections.Generic.List<bool>();
            public void ToggleRules() => Rules++;
            public void TurnRules(bool room) => Pages.Add(room);
            public void CancelPending() => Cancels++;
            public void SelectUnit(char letter) { } public void ClearSelection() { } public void HoverTile(Vector2Int tile) { } public void ClearHover() { }
            public void MoveSelectedTo(Vector2Int tile) { } public void ArmAbility() { } public void UseAbilityOn(Vector2Int tile) { } public void Undo() { } public void EndTurn() { }
            public void SpeedUpMachines(bool on) { } public void RequestRetreat() { } public void ToggleLog() { } public void ContinueToReport() { } public void ArmAction() { } public void ChooseAction(int index) { }
        }
    }
}
