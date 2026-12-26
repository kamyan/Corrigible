using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Corrigible.Desk.Tests.RaidPanelsRig;

namespace Corrigible.Desk.Tests
{
    /// <summary>Ek5-E12c · baskının duraklatması (<see cref="RaidPauseView"/>, RaidPanels.prefab; Ek5-S114 (a), Ek5-V234; yüzeyi ve renkleri SonSalter_BaskinYenileme PROMPT §5). Perdesi <see cref="RaidOutcomeDimTests"/>'te. Sahnesiz.</summary>
    public sealed class RaidPauseTests
    {
        /// <summary>Ana yazının rengi (<c>veri/hud_olculer.json</c> › murekkep.ana).</summary>
        const string Ink = "F3EBE1";

        static T Get<T>(RaidPanelsRig r, string field) where T : Object => PersonCardProbe.Get<T>(r.Panels.Pause, field);

        /// <summary>(1504, 132, en 400): solunda gri çizgi, başlık ve tek koyu düğme (yanındaki Esc başlığı kayıt 28'de gizli); yeşil ve kırmızı yok; üst düğmelerden hiçbirini örtmez.</summary>
        [Test]
        public void Panel_SitsUnderTheButtons_WithOneQuietButton()
        {
            With(r =>
            {
                var pause = r.Panels.Pause; r.Hud.Render(Vm(paused: true)); Assert.IsTrue(pause.gameObject.activeSelf); r.At(pause, 1504, 132, 400, 110);
                var panel = pause.GetComponent<SteelPanelGraphic>(); Assert.AreEqual((SteelPanelGraphic.StripKind.Neutral, true), (panel.Strip, panel.raycastTarget), "gri çizgi, tıkı tahtaya geçirmez"); Assert.AreEqual("A9B3B2", Hex(panel.Line(RaidTheme.Active)));
                r.Text(Get<TMP_Text>(r, "title"), "DURAKLATILDI", 1524, 162, DeskFont.PlexMonoSemiBold, 15, 2, Ink);
                var resume = Get<Button>(r, "resume"); r.At(resume, 1520, 182, 368, 46); var face = resume.GetComponent<SteelPanelGraphic>(); Assert.AreEqual(SteelPanelGraphic.StripKind.None, face.Strip, "düğmede çizgi yok"); Assert.AreEqual((Selectable.Transition.None, Navigation.Mode.None), (resume.transition, resume.navigation.mode));
                r.Text(Get<TMP_Text>(r, "resumeLabel"), "Devam et", 1538, 212, DeskFont.LfSemiBold, 17, 0, Ink); Assert.IsFalse(Get<TMP_Text>(r, "resumeKey").gameObject.activeInHierarchy, "kayıt 28: Esc başlığı çizilmez (RaidKeyCaps; Esc yine sürdürür)");
                CollectionAssert.AreEqual(new[] { resume }, pause.GetComponentsInChildren<Button>(true), "tek düğme"); Assert.IsTrue(pause.GetComponentsInChildren<SteelPartGraphic>(true).All(p => p.Kind == SteelPartGraphic.PartKind.Key), "yeşil düğme ve damga yok");
                var top = PersonCardProbe.Get<RaidTopButtonsView>(r.Hud, "topButtons").GetComponentsInChildren<SteelPanelGraphic>(true); Assert.AreEqual(4, top.Length, "dört düğme");
                foreach (var b in top) Assert.IsFalse(r.Box(b).Overlaps(r.Box(pause)), b.name);

                r.Panels.Bind(r.Pressed); resume.onClick.Invoke(); Assert.AreEqual((1, 0), (r.Pressed.Cancels, r.Pressed.Rules), "Devam et Esc'in işini yapar"); r.Panels.Unbind(); resume.onClick.Invoke(); Assert.AreEqual(1, r.Pressed.Cancels, "bağ çözülür");
                DeskLoc.Instance.SetLanguage(DeskLang.En); r.Hud.Render(Vm(paused: true)); Assert.AreEqual(("PAUSED", "Resume"), (Get<TMP_Text>(r, "title").text, Get<TMP_Text>(r, "resumeLabel").text)); Assert.Less(r.Point(Get<TMP_Text>(r, "resumeLabel").transform.position).x + Get<TMP_Text>(r, "resumeLabel").preferredWidth + 12, r.Box(resume).xMax);
                r.Hud.Render(Vm()); Assert.IsFalse(pause.gameObject.activeSelf); r.Hud.Render(Vm(paused: true, over: true)); Assert.IsFalse(pause.gameObject.activeSelf, "sonuçta yok");
            });
        }

        /// <summary>Duraklatmada ? ve L işlemez (düğmeleri perdenin altında): KURALLAR aynı yere açılmaz, kayıt okundu sayılmaz. Esc sürdürür.</summary>
        [Test]
        public void WhilePaused_ThePanelKeysDoNothing()
        {
            var owner = new GameObject("Duraklama verisi"); owner.SetActive(false);
            try
            {
                var source = owner.AddComponent<LiveRaidDataSource>(); var so = new SerializedObject(source); so.FindProperty("theme").objectReferenceValue = SadeTheme.Active; so.ApplyModifiedPropertiesWithoutUndo();
                source.OpenForValidation(Baskin.Create(new RaidParams { Seed = 11, Compute = 3 }));
                source.Panel("rules"); Assert.IsTrue(source.Current.RulesOpen); source.Cancel(); Assert.AreEqual((false, false), (source.Current.RulesOpen, source.Current.Paused), "Esc önce kartı kapatır");
                source.Cancel(); Assert.IsTrue(source.Current.Paused); bool unread = source.Current.LogUnread;
                foreach (var id in new[] { "rules", "log" }) { source.Panel(id); Assert.AreEqual((true, (string)null, unread), (source.Current.Paused, source.Current.OpenPanel, source.Current.LogUnread), id); }
                source.Cancel(); Assert.IsFalse(source.Current.Paused); source.Panel("rules"); Assert.IsTrue(source.Current.RulesOpen, "sürünce yeniden açılır");
            }
            finally { Object.DestroyImmediate(owner); }
        }
    }
}
