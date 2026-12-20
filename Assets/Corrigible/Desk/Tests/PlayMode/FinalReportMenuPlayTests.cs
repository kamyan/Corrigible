using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 Aşama 3 · 3.22 (S34): son raporun MENÜYE DÖN düğmesi dolabın menüye dönüş yolunu kullanır (kayıt, karartma, Giris).
    /// Bitmiş harekâtta kayıt yazılmaz (GameController.Save); kayıtlar BoardPlayKit'in test klasöründe.
    /// </summary>
    public sealed class FinalReportMenuPlayTests
    {
        const string EntrancePath = "Assets/Corrigible/Desk/Scenes/Giris.unity";

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            var menu = SceneManager.GetSceneByPath(EntrancePath);
            if (menu.IsValid() && menu.isLoaded)
            {
                // Son yüklü sahne boşaltılamaz: önce boş bir sahne
                var empty = SceneManager.CreateScene("FinalReportMenu-empty-" + Guid.NewGuid().ToString("N").Substring(0, 6));
                SceneManager.SetActiveScene(empty);
                var unload = SceneManager.UnloadSceneAsync(menu);
                while (unload != null && !unload.isDone) yield return null;
            }
            yield return BoardPlayKit.TearDown();
        }

        [UnityTest]
        public IEnumerator MenuButton_ReturnsToEntrance()
        {
            yield return BoardPlayKit.LoadDesk();
            var sim = BoardPlayKit.Sim;
            sim.S.Ending = "silme";
            var view = FinalReportView.Instance;
            Assert.IsNotNull(view, "FinalReportView");
            var data = FinalReportBuilder.Build(sim);
            Assert.AreEqual(Corrigible.Core.Loc.T("MENÜYE DÖN"), data.MenuAction);
            view.Bind(data);
            yield return BoardPlayKit.WaitSeconds(0.2f);
            var menu = (Button)typeof(FinalReportView).GetField("menuAction", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
            Assert.IsNotNull(menu, "FinalReportView.menuAction");
            Assert.IsTrue(menu.gameObject.activeInHierarchy, "MENÜYE DÖN görünür");
            var cabinet = Object.FindFirstObjectByType<SiginakCabinet>(FindObjectsInactive.Include);
            Assert.IsNotNull(cabinet);
            menu.onClick.Invoke();
            Assert.IsTrue(cabinet.Leaving, "dolabın menüye dönüş yolu başladı");
            float until = Time.realtimeSinceStartup + 5;
            while (SceneManager.GetActiveScene().path != EntrancePath && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(EntrancePath, SceneManager.GetActiveScene().path, "menü sahnesi açıldı");
        }

        /// <summary>
        /// Ek 4 · E3 adım 6 (cevap Q9): SİCİL ikinci sayfa. Tab sayfayı değiştirir, → SİCİL, ← ana sayfa; sekmelere tıklamak da değiştirir.
        /// SİCİL verisi yokken sekmeler gizli ve Tab ana sayfada kalır. Rapor açılış dizisini bitirince <see cref="FinalReportView.Settled"/>.
        /// Etkin sekmenin alt çizgisi açık, öbürününki kapalı; çizgi krem kâğıttan ayrışır (karşıtlık &gt; 4,5).
        /// </summary>
        [UnityTest]
        public IEnumerator RecordPage_TabArrowsAndTabButtons()
        {
            yield return BoardPlayKit.LoadDesk();
            var sim = BoardPlayKit.Sim;
            sim.S.Ending = "silme";
            var view = FinalReportView.Instance;
            var data = FinalReportBuilder.Build(sim);
            Assert.Greater(data.Record.Count, 0, "SİCİL verisi");
            view.Bind(data);
            Assert.IsFalse(view.Settled, "açılış sürüyor");
            float until = Time.realtimeSinceStartup + 6;
            while (!view.Settled && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(view.Settled, "açılış bitti");
            Assert.AreEqual(0, view.Page);
            // Etkin sekmenin alt çizgisi açık ve krem kâğıttan ayrışır (adım 6 düzeltmesi: eskiden beyazdı); öbürününki kapalı
            var tabLines = new[] { "mainTabLine", "recordTabLine" }
                .Select(f => (Image)typeof(FinalReportView).GetField(f, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view)).ToArray();
            var sheet = (RectTransform)typeof(FinalReportView).GetField("sheet", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
            var paper = sheet.Find("Fill").GetComponent<Image>().color;
            void ActiveLine(int p)
            {
                Assert.IsTrue(tabLines[p].enabled && tabLines[p].gameObject.activeInHierarchy, "sayfa " + p + ": etkin sekmenin çizgisi açık");
                Assert.IsFalse(tabLines[1 - p].enabled, "sayfa " + p + ": öbür sekmenin çizgisi kapalı");
                Assert.AreEqual(1, tabLines[p].color.a, 1e-3f, "çizgi saydam değil");
                Assert.Greater(Contrast(tabLines[p].color, paper), 4.5f, "çizgi kâğıttan ayrışır (#" + ColorUtility.ToHtmlStringRGB(tabLines[p].color) + ")");
            }
            ActiveLine(0);
            yield return BoardPlayKit.PressKey(UnityEngine.InputSystem.Key.Tab);
            Assert.AreEqual(1, view.Page, "Tab → SİCİL");
            ActiveLine(1);
            yield return BoardPlayKit.PressKey(UnityEngine.InputSystem.Key.Tab);
            Assert.AreEqual(0, view.Page, "Tab → ana sayfa");
            ActiveLine(0);
            yield return BoardPlayKit.PressKey(UnityEngine.InputSystem.Key.RightArrow);
            Assert.AreEqual(1, view.Page, "→ SİCİL");
            yield return BoardPlayKit.PressKey(UnityEngine.InputSystem.Key.LeftArrow);
            Assert.AreEqual(0, view.Page, "← ana sayfa");
            var recordTab = (Button)typeof(FinalReportView).GetField("recordTab", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
            var mainTab = (Button)typeof(FinalReportView).GetField("mainTab", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
            Assert.IsTrue(recordTab.gameObject.activeInHierarchy && mainTab.gameObject.activeInHierarchy, "sekmeler görünür");
            recordTab.onClick.Invoke();
            Assert.AreEqual(1, view.Page, "SİCİL sekmesi");
            mainTab.onClick.Invoke();
            Assert.AreEqual(0, view.Page, "HAREKÂT sekmesi");
            view.Bind(null);
            data.Record.Clear();
            view.Bind(data);
            Assert.IsFalse(view.HasRecord);
            Assert.IsFalse(recordTab.gameObject.activeSelf, "SİCİL yokken sekme gizli");
            yield return BoardPlayKit.PressKey(UnityEngine.InputSystem.Key.Tab);
            Assert.AreEqual(0, view.Page, "SİCİL yokken Tab ana sayfada");
            view.Bind(null);
        }

        /// <summary>İki rengin bağıl parlaklık karşıtlığı (WCAG: (L1 + 0,05) / (L2 + 0,05); doğrusal Y).</summary>
        static float Contrast(Color a, Color b)
        {
            static float Y(Color c) { var l = c.linear; return 0.2126f * l.r + 0.7152f * l.g + 0.0722f * l.b; }
            float ya = Y(a), yb = Y(b);
            return (Mathf.Max(ya, yb) + 0.05f) / (Mathf.Min(ya, yb) + 0.05f);
        }

        /// <summary>
        /// Ek 4 · E3 3a (geliştirici (b)): menüye dönüş K4'ten (pano pozu; masa lambası poz tarifinin değerinde, K1'in sahne değerinden
        /// küçük) başlayınca karartmanın tabanı lambanın o anki değeri: hiçbir karede o değerin üstüne sıçramaz (eskiden Awake'teki
        /// sahne değeri 5,03'ten başlardı), 1 − k ile söner. Karartma sürerken lambayı açılış dizisi sürer. Ek 4 · E3 12b: 11.11b'den beri
        /// K4'ün tarifinde lamba kapalı (0); o zaman karartma boyunca kapalı kalır (sönme savı yalnız taban 0'dan büyükse).
        /// </summary>
        [UnityTest]
        public IEnumerator MenuReturn_FromBoardPose_DeskLampFadesFromItsCurrentValue()
        {
            yield return BoardPlayKit.LoadDesk();
            yield return BoardPlayKit.EnterBoard();
            yield return BoardPlayKit.WaitSeconds(0.2f); // poz ışığının geçişi kameranınkiyle biter
            var seq = Object.FindFirstObjectByType<OpeningSequence>(FindObjectsInactive.Include);
            var lamp = (Light)typeof(OpeningSequence).GetField("deskLamp", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(seq);
            Assert.IsNotNull(lamp, "OpeningSequence.deskLamp bağlı");
            Assert.IsFalse(seq.DrivesDeskLamp, "K4'te lambayı poz tarifi sürer");
            float before = lamp.intensity;
            var pl = Object.FindFirstObjectByType<PoseLighting>(FindObjectsInactive.Include);
            Assert.IsTrue(pl.Recipe.TryGet(BoardPlayKit.Rig.Current, out var entry));
            Assert.AreEqual(entry.lights.Single(l => l.id == "deskLamp").intensity, before, 1e-3f, "K4'te lamba poz tarifinin değerinde");
            Assert.IsTrue(pl.Recipe.TryGet(SiginakPose.Desk, out var k1));
            Assert.Less(before, k1.lights.Single(l => l.id == "deskLamp").intensity - 0.5f, "K4'ün lambası K1'inkinden küçük (sıçrama sınanabilir)");
            var cabinet = Object.FindFirstObjectByType<SiginakCabinet>(FindObjectsInactive.Include);
            cabinet.ReturnToMenu();
            Assert.IsTrue(seq.DrivesDeskLamp, "karartmada lambayı açılış dizisi sürer");
            Assert.AreEqual(before, (float)typeof(OpeningSequence).GetField("deskIntensity", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(seq), 1e-4f,
                "karartmanın tabanı lambanın o anki değeri");
            int frames = 0; float last = before; bool fell = false;
            float until = Time.realtimeSinceStartup + 5;
            while (SceneManager.GetActiveScene().path == BoardPlayKit.DeskScenePath && lamp != null && Time.realtimeSinceStartup < until)
            {
                Assert.LessOrEqual(lamp.intensity, before + 1e-3f, "kare " + frames + ": lamba o anki değerinin üstüne sıçramaz");
                Assert.LessOrEqual(lamp.intensity, last + 1e-3f, "kare " + frames + ": lamba yalnız söner");
                fell |= lamp.intensity < before - 0.1f;
                last = lamp.intensity; frames++;
                yield return null;
            }
            Assert.Greater(frames, 3, "karartma kare kare örneklendi");
            // Ek 4 · E3 12b: 11.11b'den beri poz 2'nin (K4) tarifinde masa lambası kapalı (0): taban 0 ise sönecek bir şey yok, lamba karartma
            // boyunca 0'da kalır (yukarıdaki savlar: o anki değerin üstüne sıçramaz, yalnız söner); taban 0'dan büyükse söner
            if (before > 0.1f) Assert.IsTrue(fell, "lamba söndü");
            else Assert.LessOrEqual(last, 1e-3f, "K4'te kapalı lamba karartmada kapalı kalır (sıçrama yok)");
            TestContext.WriteLine($"3a menüye dönüş K4'ten: taban {before:0.00}, {frames} kare, son {last:0.00}");
            float wait = Time.realtimeSinceStartup + 5;
            while (SceneManager.GetActiveScene().path != EntrancePath && Time.realtimeSinceStartup < wait) yield return null;
            Assert.AreEqual(EntrancePath, SceneManager.GetActiveScene().path, "menü sahnesi açıldı");
        }
    }
}
