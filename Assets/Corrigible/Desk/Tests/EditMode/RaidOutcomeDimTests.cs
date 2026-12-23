using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Baskın sonucunun karartması (Ek5-E12a; PROMPT_rev6_ek5.md §3.3 "R09 karartması", sr7.js:16–17) ve sonuçta ekranda kalan düğmeler
    /// (Ek5-V228). Baskin.unity eklemeli açılır, baskın R09 kartının verisiyle gerçek yoldan biter. Boş sahne açıkken koşar. Gerçek fare ve tuşlar
    /// FacilityRaidPlayTests'te (<c>Result_WithARealMouse_ButtonsKeysAndBoardDoNothing_TheCardOpensTheReport</c>).
    /// </summary>
    public class RaidOutcomeDimTests
    {
        const string Key = "hud.ek5.outcomeDim.";

        static void WithRaid(Action<LiveRaidDataSource, RaidOutcomeDim> body)
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                T One<T>() => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).Single();
                body(One<LiveRaidDataSource>(), One<RaidOutcomeDim>());
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>R09'un tahtası; ekip kapıdan çıkar, baskın kazanılır.</summary>
        static void Win(LiveRaidDataSource live)
        {
            Assert.IsEmpty(Rev6Ek4RaidScenes.Apply(live, "R09").Hard);
            var exit = Rev6Ek4RaidScenes.ExitAtTheDoor(live, 5f);
            for (int guard = 0; guard < 64 && exit.MoveNext(); guard++) { }
            Assert.IsTrue(live.Current.Finished && live.Current.Success, "baskın kazanıldı");
        }

        static T Field<T>(Object view, string name) where T : Object => (T)new SerializedObject(view).FindProperty(name).objectReferenceValue;

        [Test]
        public void OutcomeDim_CentreStopsAndGlow_FromTokens()
        {
            var t = RaidTheme.Active;
            WithRaid((live, dim) =>
            {
                var canvas = dim.GetComponent<Canvas>(); var shade = Field<RaidOutcomeShade>(dim, "shade");
                // Sıra: tahtanın üstünde, okların, etiketlerin, HUD'un ve panellerin altında
                int Order(string name) => live.gameObject.scene.GetRootGameObjects().Single(g => g.name == name).GetComponent<Canvas>().sortingOrder;
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode); Assert.AreEqual((int)t.Number(Key + "canvasOrder"), canvas.sortingOrder);
                CollectionAssert.AreEqual(new[] { 8, 9, 10, 20, 50 }, new[] { canvas.sortingOrder, Order("RaidIntentCanvas"), Order("WorldLabels"), Order("RaidHUDCanvas"), Order("RaidPanelCanvas") });
                var scaler = dim.GetComponent<CanvasScaler>(); Assert.AreEqual((new Vector2(1920, 1080), CanvasScaler.ScreenMatchMode.Expand), (scaler.referenceResolution, scaler.screenMatchMode), "HUD ile aynı ölçek");
                // Ek5-V228: tıklamayı yutmaz; tahtayı baskının evresi kilitler
                Assert.IsNull(dim.GetComponent<GraphicRaycaster>()); Assert.IsFalse(shade.raycastTarget);
                Assert.IsFalse(canvas.enabled, "baskın sürerken kapalı kaydedilir");

                Assert.IsEmpty(Rev6Ek4RaidScenes.Apply(live, "R09").Hard);
                dim.Refresh(); Assert.IsFalse(canvas.enabled, "baskın sürüyor");
                Win(live);
                // Kapı kuzeyde (D8, E8): tasarımın (4,0; 0,6; −0,1) noktası, 1080p'de (626,9; 247,7)
                Vector2 At(params (int x, int y)[] gate)
                {
                    live.State.Exits = gate.Select(g => new Baskin.Pt(g.x, g.y)).ToList();
                    dim.Refresh(); Canvas.ForceUpdateCanvases(); dim.Refresh();
                    Assert.IsTrue(canvas.enabled); Assert.AreEqual((1f, 1f), (shade.Dark, shade.Opening));
                    return new Vector2(960 + shade.Centre.x, 540 - shade.Centre.y);
                }
                CollectionAssert.AreEquivalent(new[] { (3, 0), (4, 0) }, live.State.Exits.Select(e => (e.X, e.Y)), "R09'un kapısı");
                Near(new Vector2(626.9f, 247.7f), At((3, 0), (4, 0)), "kuzey kapısı");
                Near(new Vector2(1293.1f, 247.7f), At((7, 3), (7, 4)), "doğu kapısı (Katar H5, H4)");
                Near(new Vector2(626.9f, 718.8f), At((0, 3), (0, 4)), "batı kapısı"); Near(new Vector2(1293.1f, 718.8f), At((3, 7), (4, 7)), "güney kapısı");
                // Kenarda olmayan geçitte açıklık yok, yalnız karartma
                live.State.Exits = new List<Baskin.Pt> { new Baskin.Pt(3, 3) }; dim.Refresh(); Assert.AreEqual((1f, 0f), (shade.Dark, shade.Opening));
                // Neden sonucun kartında yazar, açıklık yine kapıda (geri çekilme, kayıp)
                Near(new Vector2(626.9f, 247.7f), At((3, 0), (4, 0)), "yeniden kuzey");
            });
            Assert.AreEqual(new Vector3(0, .6f, 4.1f), RaidBoard3D.GateEdge(new[] { new Baskin.Pt(3, 0), new Baskin.Pt(4, 0) }, .1f, .6f), "Ek5-V14: Ek 5 dünyası (4; 0,6; 0,1)");

            // Açıklık her sonuçta var: planın her odasında (saldırı, savunma, Mars) geçit tahtanın kenarındadır
            var plan = FacilityMaps.For(79); Assert.IsNotEmpty(plan.Region(GameData.MarsId));
            foreach (var room in plan.Rooms.Concat(plan.Region(GameData.MarsId))) Assert.IsNotNull(RaidBoard3D.GateEdge(room.West.ToList(), .1f, .6f), room.Id);

            // Çizim: duraklar ve parıltı, tasarımın tuvalinin sRGB sonucuna karşı (karartma, sonra Screen)
            Color dark = t.Get(Key + "color"), warm = t.Get(Key + "glow.color"); float alpha = t.Number(Key + "alpha"), radius = t.Number(Key + "radiusPx"), glow = t.Number(Key + "glow.radiusPx");
            float Open(float r) { float k = r / radius, mid = t.Number(Key + "stops[1][0]"), o = t.Number(Key + "stops[1][1]"); return k < mid ? Mathf.Lerp(1, o, k / mid) : k < 1 ? Mathf.Lerp(o, 0, (k - mid) / (1 - mid)) : 0; }
            Color Design(float grey, float r)
            {
                var c = Color.Lerp(new Color(grey, grey, grey), dark, alpha * (1 - Open(r))); float a = t.Number(Key + "glow.alpha") * Mathf.Max(0, 1 - r / glow);
                return new Color(c.r + a * warm.r * (1 - c.r), c.g + a * warm.g * (1 - c.g), c.b + a * warm.b * (1 - c.b));
            }
            var radii = new[] { 0f, 60, 120, 187, 230, 272, 310, 339, 345, 700 };
            foreach (var grey in new[] { .04f, t.Number(Key + "fit[0]"), .2f, .35f, .5f, t.Number(Key + "fit[1]"), .85f })
            {
                var drawn = Draw(grey, 1, 1, radii);
                for (int i = 0; i < radii.Length; i++) Assert.LessOrEqual(ColorDE00.DeltaE00(Design(grey, radii[i]), drawn[i]), 5, $"gri {grey}, r {radii[i]}");
                // Açıklığın dışında iki fit grisinde birebir
                if (grey == t.Number(Key + "fit[0]") || grey == t.Number(Key + "fit[1]")) foreach (int i in new[] { 8, 9 }) Assert.LessOrEqual(ColorDE00.DeltaE00(Design(grey, radii[i]), drawn[i]), 1, $"fit {grey}, r {radii[i]}");
            }
            // Başlangıç: karartma ve açıklık yokken ekran değişmez; açıklık kapalıyken merkez de kararır
            Assert.LessOrEqual(ColorDE00.DeltaE00(new Color(.5f, .5f, .5f), Draw(.5f, 0, 0, radii)[0]), 1);
            var closed = Draw(.5f, 1, 0, radii); Assert.LessOrEqual(ColorDE00.DeltaE00(closed[0], closed[9]), .5f);
        }

        static void Near(Vector2 want, Vector2 got, string what) => Assert.LessOrEqual((want - got).magnitude, .2f, what + ": " + got.ToString("F2"));

        /// <summary>Karartmanın kendi şekli ve malzemesi düz gri zemine çizilir; açıklığın merkezinden sağa verilen uzaklıklardaki renkler (sRGB).</summary>
        static Color[] Draw(float grey, float dark, float opening, float[] radii)
        {
            var owner = new GameObject("Karartma", typeof(Canvas)); var mesh = new Mesh(); var target = new RenderTexture(1920, 64, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Texture2D read = null;
            var previous = RenderTexture.active;
            try
            {
                var shade = new GameObject("Shade", typeof(RectTransform)).AddComponent<RaidOutcomeShade>(); shade.transform.SetParent(owner.transform, false);
                shade.rectTransform.sizeDelta = new Vector2(1920, 64); shade.Show(new Vector2(-900.5f, .5f), dark, opening);
                using (var vh = new VertexHelper())
                {
                    typeof(RaidOutcomeShade).GetMethod("OnPopulateMesh", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(VertexHelper) }, null).Invoke(shade, new object[] { vh });
                    vh.FillMesh(mesh);
                }
                using (var buffer = new CommandBuffer())
                {
                    buffer.SetRenderTarget(target); buffer.ClearRenderTarget(false, true, new Color(grey, grey, grey).linear); buffer.SetGlobalFloat("unity_GUIZTestMode", (float)CompareFunction.Always);
                    buffer.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(-960, 960, -32, 32, -10, 10));
                    buffer.DrawMesh(mesh, Matrix4x4.identity, AssetDatabase.LoadAssetAtPath<Material>("Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/Materials/e5_sonuc_karartma.mat"), 0, 0);
                    Graphics.ExecuteCommandBuffer(buffer);
                }
                RenderTexture.active = target; read = new Texture2D(1920, 64, TextureFormat.RGBA32, false); read.ReadPixels(new Rect(0, 0, 1920, 64), 0, 0); read.Apply();
                return radii.Select(r => read.GetPixel(59 + Mathf.RoundToInt(r), 32)).ToArray();
            }
            finally
            {
                RenderTexture.active = previous; target.Release();
                foreach (var o in new Object[] { owner, mesh, target, read }) if (o != null) Object.DestroyImmediate(o);
            }
        }

        /// <summary>Ek5-V228, R09: sonuçta dört düğme görünür ama komutları hiçbir şey açmaz; Alt, Esc ve sağ tık da durumu değiştirmez, tahta tık almaz.</summary>
        [Test]
        public void Result_ButtonsStayOnScreen_AndDoNothing()
        {
            WithRaid((live, dim) =>
            {
                Win(live); live.Hud.Render(live.Current);
                var top = Field<RaidTopButtonsView>(live.Hud, "topButtons"); var group = Field<CanvasGroup>(top, "group"); var commands = live.GetComponent<RaidCommands>();
                Assert.IsTrue(top.gameObject.activeInHierarchy); Assert.AreEqual((1f, false, false), (group.alpha, group.interactable, group.blocksRaycasts), "görünür, imleç almaz");
                foreach (var button in top.GetComponentsInChildren<Button>(true)) Assert.AreEqual(Selectable.Transition.None, button.transition, button.name + " sönük çizilmez");
                string Look() { var vm = live.Current; return string.Join(" ", vm.OpenPanel ?? "-", vm.Paused, vm.RetreatArmed, vm.EndConfirm, vm.FieldLog != null, vm.LogUnreadCount, live.Selected, live.State.Phase, live.State.Retreated, live.LabelFocus.ShowAllOrders, vm.Finished); }
                string before = Look(); int commandsBefore = live.State.Log.Count;
                foreach (var (what, act) in new (string, Action)[] { ("TELSİZ, L", commands.ToggleLog), ("KURALLAR, ?", commands.ToggleRules), ("GERİ ÇEKİL", commands.RequestRetreat), ("GERİ ÇEKİL, ikinci", commands.RequestRetreat),
                             ("Esc, sağ tık", commands.CancelPending), ("Tab", commands.SelectNextUnit), ("1–3", () => commands.SelectUnit('T')), ("Z", commands.Undo), ("Q", commands.ArmAbility) })
                { act(); Assert.AreEqual(before, Look(), what); }
                Assert.AreEqual(commandsBefore, live.State.Log.Count); Assert.IsFalse(live.Board.InputEnabled, "tahta tık almaz");
                foreach (var (alt, button) in new[] { (true, false), (false, true) }) Assert.IsFalse(RaidHudView.ShowsOrders(alt, false, false, button, live.Current), "Alt ve SIRA");
            });
        }

        /// <summary>Duraklatmanın perdesi (Ek 4'ünki): düz, tam ekran, α 0,32, tıklamayı yutar; sonuçta yok.</summary>
        [Test]
        public void PauseCurtain_IsPlain_AndNotDrawnAtTheResult()
        {
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidPanels.prefab"));
            try
            {
                var view = root.GetComponentInChildren<RaidPanelsView>(true); var curtain = Field<Image>(view.Pause, "curtain"); var r = curtain.rectTransform;
                RaidViewModel Vm(bool paused, bool finished) => new RaidViewModel { Turn = 3, Phase = finished ? "won" : "player", Paused = paused, Finished = finished, ResultRows = Array.Empty<RaidResultRow>() };
                view.Render(Vm(false, false)); Assert.IsFalse(curtain.gameObject.activeSelf);
                view.Render(Vm(true, false)); Assert.IsTrue(curtain.gameObject.activeSelf && curtain.raycastTarget); Assert.IsNull(curtain.sprite);
                var want = DeskTheme.Active.Get("sade.plaque.bg"); want.a = .32f; Assert.AreEqual(want, curtain.color, "hud.ek5.pause.curtain, masa perdesinin rengi");
                Assert.AreEqual((Vector2.zero, Vector2.one, Vector2.zero), (r.anchorMin, r.anchorMax, r.sizeDelta)); Assert.AreEqual(0, r.GetSiblingIndex(), "kartların altında");
                view.Render(Vm(false, true)); Assert.IsFalse(curtain.gameObject.activeSelf); view.Render(Vm(true, true)); Assert.IsFalse(curtain.gameObject.activeSelf);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
