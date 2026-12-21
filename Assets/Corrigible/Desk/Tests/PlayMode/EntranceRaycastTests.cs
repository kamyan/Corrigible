using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 4 · E1 (3. adımın doğrulaması, E1_plan §3e): menünün dört pozunda (M0, M2, MS, M1) her hedefin çarpıştırıcı merkezinin ekran
    /// noktasından atılan ışın o hedefe çarpar. Eski gövdeler kapanıp GLB seti geldikten sonra bir hedefin başka bir çarpıştırıcının
    /// arkasında kalmasını yakalar (öbür PlayMode testleri <c>OnPointerClick</c>'i doğrudan çağırdığı için yakalamaz). Hem
    /// <c>Physics.Raycast</c> hem oyunun kullandığı <c>EventSystem.RaycastAll</c> (ilk sonuç) sınanır. Her pozda o pozun zorunlu listesi
    /// (levhalar ×4, saat, kart, deste, dolap kapalı / kapak, sürgüler ×4, SES, DİL, ÇIKIŞ; dolap hedefleri yalnız erişilebildikleri pozda)
    /// ve ekranda merkezi görünen öbür etkin hedefler (M1'de yalnız dolabınkiler: açık kapak destenin önüne geçer).
    /// </summary>
    public sealed class EntranceRaycastTests
    {
        const string Menu = "Assets/Corrigible/Desk/Scenes/Giris.unity";
        TutorialPreferenceScope tutorialPrefs;
        string storage, previousStorage;
        DeskLang previousLang;
        EntranceController ctrl;
        TimeClock clock;
        SettingsCabinet cabinet;
        EntranceCamera cam;

        static T F<T>(object o, string n) => (T)o.GetType().GetField(n, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(o);

        static IEnumerator Wait(Func<bool> done, float seconds = 12)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(done(), "beklenen durum oluşmadı");
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            tutorialPrefs = new TutorialPreferenceScope();
            previousStorage = UnityEditor.SessionState.GetString(BoardPlayKit.StorageKey, "");
            storage = Path.Combine(Path.GetTempPath(), "Corrigible-EntranceRay-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(storage);
            UnityEditor.SessionState.SetString(BoardPlayKit.StorageKey, storage);
            previousLang = DeskLoc.Instance.Lang;
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            var a = SceneManager.LoadSceneAsync(Menu, LoadSceneMode.Single);
            while (!a.isDone) yield return null;
            yield return null;
            ctrl = Object.FindFirstObjectByType<EntranceController>();
            clock = F<TimeClock>(ctrl, "clock");
            cabinet = F<SettingsCabinet>(ctrl, "cabinet");
            cam = F<EntranceCamera>(ctrl, "cam");
            yield return Wait(() => ctrl.Ready);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            tutorialPrefs?.Dispose();
            var empty = SceneManager.CreateScene("EntranceRay-empty-" + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            var s = SceneManager.GetSceneByPath(Menu);
            if (s.IsValid() && s.isLoaded)
            {
                var a = SceneManager.UnloadSceneAsync(s);
                while (a != null && !a.isDone) yield return null;
            }
            yield return null;
            Cursor.visible = true;
            DeskLoc.Instance.SetLanguage(previousLang);
            // Önceki değer yoksa anahtar silinir (boş dizgi bırakılmaz; Rev3*FlowTests ve BoardPlayKit gibi; Ek 4 · E2 8bc)
            if (string.IsNullOrEmpty(previousStorage)) UnityEditor.SessionState.EraseString(BoardPlayKit.StorageKey);
            else UnityEditor.SessionState.SetString(BoardPlayKit.StorageKey, previousStorage);
            if (Directory.Exists(storage)) Directory.Delete(storage, true);
        }

        static string PathOf(Transform t)
        {
            var sb = new StringBuilder(t.name);
            for (var x = t.parent; x != null; x = x.parent) sb.Insert(0, x.name + "/");
            return sb.ToString();
        }

        /// <summary>Hedefin çarpıştırıcı merkezinin ekran noktası (ekranda değilse null).</summary>
        static Vector3? ScreenPoint(Camera view, DeskTarget t)
        {
            var col = t.GetComponent<Collider>();
            var sp = view.WorldToScreenPoint(col.bounds.center);
            if (sp.z <= view.nearClipPlane || sp.x < 1 || sp.y < 1 || sp.x > view.pixelWidth - 1 || sp.y > view.pixelHeight - 1) return null;
            return sp;
        }

        /// <summary>Işın sonucu: null = doğru hedef; değilse neye çarptığı.</summary>
        static string Miss(Camera view, DeskTarget t, Vector3 sp)
        {
            if (!Physics.Raycast(view.ScreenPointToRay(sp), out var hit, 100f)) return "Physics: hiçbir şeye çarpmadı";
            var got = hit.collider.GetComponentInParent<DeskTarget>();
            if (got != t) return "Physics: " + PathOf(hit.collider.transform) + " (" + (got != null ? got.name : "hedefsiz") + ")";
            var e = new PointerEventData(EventSystem.current) { position = sp };
            var list = new List<RaycastResult>();
            EventSystem.current.RaycastAll(e, list);
            if (list.Count == 0) return "EventSystem: sonuç yok";
            var first = list[0].gameObject;
            var gt = first != null ? first.GetComponentInParent<DeskTarget>() : null;
            if (gt != t) return "EventSystem ilk sonuç: " + (first != null ? PathOf(first.transform) : "null");
            return null;
        }

        IEnumerator Settle()
        {
            yield return null;
            yield return null;
            Physics.SyncTransforms();
        }

        /// <param name="extra">Zorunlu listenin dışında sınanacak hedefler (null: hepsi). M1'de yalnız dolabın kendi hedefleri: açık kapak
        /// arkasındaki deste gibi dolabın dışındakiler o pozda erişilecek hedefler değil.</param>
        void Check(string pose, IEnumerable<DeskTarget> required, List<string> failures, List<string> log, Func<DeskTarget, bool> extra = null)
        {
            var view = cam.View;
            Physics.SyncTransforms();
            var must = required.ToList();
            foreach (var t in must)
            {
                if (t == null) { failures.Add(pose + ": zorunlu hedef boş"); continue; }
                var col = t.GetComponent<Collider>();
                if (!t.gameObject.activeInHierarchy || col == null || !col.enabled) { failures.Add(pose + " · " + t.name + ": etkin değil"); continue; }
                var sp = ScreenPoint(view, t);
                if (sp == null) { failures.Add(pose + " · " + t.name + ": merkezi ekranda değil"); continue; }
                var miss = Miss(view, t, sp.Value);
                log.Add(pose + " · " + t.name + " (" + sp.Value.x.ToString("F0") + ", " + sp.Value.y.ToString("F0") + "): " + (miss ?? "isabet"));
                if (miss != null) failures.Add(pose + " · " + t.name + ": " + miss);
            }
            // Zorunlu listede olmayan, etkin ve merkezi ekranda görünen öbür hedefler de kendi ışınlarıyla vurulmalı
            foreach (var t in Object.FindObjectsByType<DeskTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (must.Contains(t) || (extra != null && !extra(t))) continue;
                var col = t.GetComponent<Collider>();
                if (col == null || !col.enabled) continue;
                var sp = ScreenPoint(view, t);
                if (sp == null) continue;
                var miss = Miss(view, t, sp.Value);
                log.Add(pose + " · (ek) " + t.name + ": " + (miss ?? "isabet"));
                if (miss != null) failures.Add(pose + " · (ek) " + t.name + ": " + miss);
            }
        }

        [UnityTest]
        public IEnumerator EveryTarget_IsHitFromItsOwnScreenPoint_InM0_M2_MS_M1()
        {
            // Kayıtlı kampanya gibi: kart rafta (kepenk kalkar), deste ve saat tıklanır
            clock.ShowCard(13, 3, 12);
            yield return new WaitForSecondsRealtime(.6f);
            var failures = new List<string>();
            var log = new List<string>();
            var plates = new[] { "plateContinue", "plateNew", "plateSettings", "plateExit" }.Select(n => F<DeskTarget>(ctrl, n)).ToArray();
            var clockT = F<DeskTarget>(clock, "clockTarget");
            var cardT = F<DeskTarget>(clock, "cardTarget");
            var deckT = F<DeskTarget>(clock, "stackTarget");
            var closedT = F<DeskTarget>(cabinet, "closedTarget");
            var exitT = F<ShiftSwitch>(ctrl, "mainSwitch").Target;

            cam.Go(F<MenuPose>(ctrl, "overview"), 0);
            yield return Settle();
            Check("M0", plates.Concat(new[] { clockT, cardT, deckT, closedT, exitT }), failures, log);

            cam.Go(F<MenuPose>(ctrl, "clockPose"), 0);
            yield return Settle();
            Check("M2", new[] { clockT, cardT }, failures, log);

            // Ö-K4 (21 Aralık 2026): öğretici seçiminin iki fişi M2'de kendi noktalarından vurulur (deste kutusu seçim boyunca kapalı)
            var left = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            deckT.OnPointerClick(left);
            deckT.OnPointerClick(left);
            Assert.IsTrue(clock.Choosing, "öğretici seçimi açılmadı");
            yield return Settle();
            Check("M2 seçim", new[] { F<DeskTarget>(clock, "guidedTarget"), F<DeskTarget>(clock, "unguidedTarget") }, failures, log, t => false);
            clock.Disarm();
            yield return Settle();

            cam.Go(F<MenuPose>(ctrl, "switchPose"), 0);
            yield return Settle();
            Check("MS", new[] { exitT, plates[3] }, failures, log);

            cam.Go(F<MenuPose>(ctrl, "overview"), 0);
            yield return Settle();
            cabinet.RequestOpen();
            yield return Wait(() => cabinet.Current == SettingsCabinet.State.Open && !cam.Moving);
            yield return Settle();
            var inside = new List<DeskTarget> { F<DeskTarget>(cabinet, "leafTarget") };
            inside.AddRange(F<CabinetFader[]>(cabinet, "channels").Select(f => F<DeskTarget>(f, "target")));
            inside.Add(F<DeskTarget>(F<CabinetToggle>(cabinet, "sound"), "target"));
            inside.Add(F<DeskTarget>(F<CabinetSelector>(cabinet, "language"), "target"));
            inside.Add(F<DeskTarget>(F<CabinetToggle>(cabinet, "resolution"), "target"));
            Assert.AreEqual(8, inside.Count(t => t != null), "kapak, dört sürgü, SES, DİL, ÇÖZÜNÜRLÜK");
            Check("M1", inside, failures, log, t => t.GetComponentInParent<SettingsCabinet>() == cabinet);

            Debug.Log("EntranceRaycastTests\n" + string.Join("\n", log));
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }
    }
}
