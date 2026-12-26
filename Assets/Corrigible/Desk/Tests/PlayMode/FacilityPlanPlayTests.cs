using System.Collections;
using System.Linq;
using System.Reflection;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis aşama 5 (§7.1), gerçek DeskGame: görev fişi açılınca bina planının üç paftası açılır (asset dengesi; tesis tek baskın
    /// kipi), kadrajdadır, fişi ve kadro raporunu örtmez, fiş kapanınca kapanır; TR ve EN. Rev6 3.11 (K23): paftalar fişin karşı
    /// tarafında sağ alt köşede (dış kenardan 35, alttan 145 referans px; teleks şeridinin üstünde); 16:9'da rapor kapalıyken düz
    /// diziliş, rapor açıkken raporun yanından yelpaze (ya da dar oranda gizli). Paftalar komut yazmaz, RNG çekmez.
    /// </summary>
    public sealed class FacilityPlanPlayTests
    {
        [UnityTearDown] public IEnumerator TearDown() { yield return BoardPlayKit.TearDown(); }

        static T Field<T>(Object o, string name) => (T)o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(o);

        static Rect ScreenRect(RectTransform r)
        {
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            float x0 = c.Min(p => p.x), x1 = c.Max(p => p.x), y0 = c.Min(p => p.y), y1 = c.Max(p => p.y);
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        /// <summary>Dünya tuvalindeki RectTransform'un ekran kutusu (sol alt orijin).</summary>
        static Rect ScreenRect(RectTransform r, Camera view)
        {
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            var s = c.Select(p => view.WorldToScreenPoint(p)).ToArray();
            return Rect.MinMaxRect(s.Min(p => p.x), s.Min(p => p.y), s.Max(p => p.x), s.Max(p => p.y));
        }

        /// <summary><paramref name="a"/>'nın <paramref name="b"/>'nin altında kalan payı (eksenli kutular).</summary>
        static float Covered(Rect a, Rect b)
        {
            float w = Mathf.Max(0, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)), h = Mathf.Max(0, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));
            return w * h / Mathf.Max(1e-3f, a.width * a.height);
        }

        /// <summary>Dünya tuvalindeki yazının satır başına glif kutuları (ekran, sol alt orijin).</summary>
        static System.Collections.Generic.List<Rect> LineBoxes(TMPro.TMP_Text t, Camera view)
        {
            t.ForceMeshUpdate();
            var info = t.textInfo;
            var boxes = new System.Collections.Generic.List<Rect>();
            for (int li = 0; li < info.lineCount; li++)
            {
                var line = info.lineInfo[li];
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                for (int k = line.firstCharacterIndex; k <= line.lastCharacterIndex; k++)
                {
                    var ch = info.characterInfo[k];
                    if (!ch.isVisible) continue;
                    foreach (var corner in new[] { ch.bottomLeft, ch.topRight, new Vector3(ch.bottomLeft.x, ch.topRight.y), new Vector3(ch.topRight.x, ch.bottomLeft.y) })
                    {
                        var s = view.WorldToScreenPoint(t.transform.TransformPoint(corner));
                        x0 = Mathf.Min(x0, s.x); x1 = Mathf.Max(x1, s.x); y0 = Mathf.Min(y0, s.y); y1 = Mathf.Max(y1, s.y);
                    }
                }
                if (x1 > x0) boxes.Add(Rect.MinMaxRect(x0, y0, x1, y1));
            }
            return boxes;
        }

        static void OnScreen(Rect r, string what)
        {
            Assert.That(r.xMin, Is.GreaterThanOrEqualTo(0f), what);
            Assert.That(r.xMax, Is.LessThanOrEqualTo((float)Screen.width), what);
            Assert.That(r.yMin, Is.GreaterThanOrEqualTo(0f), what);
            Assert.That(r.yMax, Is.LessThanOrEqualTo((float)Screen.height), what);
        }

        /// <summary>SonSalter_IlkSaatler PROMPT §6: bilinen plan paftanın ilk açılışında çizilir; yenilenen fiş baştan başlatmaz, ikinci açılış oynatmaz, PLAN YOK çizilmez.</summary>
        [UnityTest]
        public IEnumerator Plan_IsDrawnOnlyOnTheFirstLook_AndTheNotesRememberIt()
        {
            yield return BoardPlayKit.LoadDesk();
            var map = Object.FindFirstObjectByType<SiginakMap>();
            var plans = Object.FindFirstObjectByType<FacilityPlanSheets>(FindObjectsInactive.Include);
            var sim = BoardPlayKit.Sim;
            Assert.IsTrue(BoardPlayKit.Game.ExecuteBoardCommand(s => s.QueueProduction("armor")).Ok);
            int begun = 0;
            System.Action<string> count = _ => begun++;
            plans.Revealed += count;
            BoardPlayKit.Rig.Focus(SiginakPose.Map);
            yield return BoardPlayKit.WaitFor(() => map.SlipOpen && plans.IsOpen && !BoardPlayKit.Rig.InTransition, 10, "fiş açık");
            yield return BoardPlayKit.Frames(3);
            Assert.AreEqual(((string)null, 0), (plans.Revealing, begun), "PLAN YOK çizilmez");

            string room = plans.Data.Sheets[0].RoomId;
            sim.Facility.Known.Add(room); // kurulum: Gözetim planı açtı
            ShiftPlayKit.RaiseChanged();
            yield return BoardPlayKit.WaitFor(() => plans.RevealTime > 0.2f, 3, "çizim başladı");
            float at = plans.RevealTime;
            ShiftPlayKit.RaiseChanged();
            yield return null;
            Assert.GreaterOrEqual(plans.RevealTime, at, "yenilenen fiş çizimi baştan başlatmaz");
            CollectionAssert.Contains(SiginakDeskStore.LoadPlansSeen(sim.Record), room, "not çizim başlarken yazılır");
            yield return BoardPlayKit.WaitFor(() => plans.Revealing == null, 3, "çizim bitti");
            BoardPlayKit.Rig.Focus(SiginakPose.Desk);
            yield return BoardPlayKit.WaitFor(() => !plans.IsOpen && !BoardPlayKit.Rig.InTransition, 10, "fiş kapandı");
            BoardPlayKit.Rig.Focus(SiginakPose.Map);
            yield return BoardPlayKit.WaitFor(() => plans.IsOpen && !BoardPlayKit.Rig.InTransition, 10, "ikinci bakış");
            yield return BoardPlayKit.Frames(3);
            Assert.AreEqual(((string)null, 1), (plans.Revealing, begun), "bir kez");
            plans.Revealed -= count;
        }

        [UnityTest]
        public IEnumerator Plans_OpenInTheBottomCorner_AndStayClearOfTheReport_InBothLanguages()
        {
            yield return BoardPlayKit.LoadDesk();
            var map = Object.FindFirstObjectByType<SiginakMap>();
            var plans = Object.FindFirstObjectByType<FacilityPlanSheets>(FindObjectsInactive.Include);
            var slip = Object.FindFirstObjectByType<OperationSlip>(FindObjectsInactive.Include);
            var report = Object.FindFirstObjectByType<SquadReportSlip>(FindObjectsInactive.Include);
            Assert.IsNotNull(BoardPlayKit.Sim.FacilityPlan, "tesis planı");
            var before = BoardPlayKit.Snapshot();
            foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
            {
                DeskLoc.Instance.SetLanguage(lang);
                map.ShowMissions();
                yield return ShiftPlayKit.WaitForPose(SiginakPose.Map);
                yield return BoardPlayKit.WaitFor(() => map.SlipOpen, 2, "görev fişi açılmadı");
                yield return BoardPlayKit.WaitSeconds(.7f);
                Assert.IsTrue(map.PlansOpen, lang + ": paftalar açık");
                Assert.AreEqual(slip.RegionId, plans.RegionId);
                // Ek 5 (Ek5-A7b, Ek5-S54): kanat başına tek pafta; sahnenin ilk yaprağı dolar, öbür ikisi kapalı (sahne baytı değişmez)
                Assert.AreEqual(1, plans.Data.Sheets.Count, "tek pafta");
                Assert.IsTrue(plans.Sheet(0).gameObject.activeSelf, "pafta1 yaprağı açık");
                Assert.IsFalse(plans.Sheet(1).gameObject.activeSelf || plans.Sheet(2).gameObject.activeSelf, "öbür iki yaprak kapalı");
                Assert.AreEqual(Corrigible.Core.Loc.F("PAFTA · {0}", FacilityPlanBuilder.TypeWord), plans.Data.Sheets[0].Title);
                Assert.IsTrue(plans.Data.Sheets.All(s => !s.Known), "yeni harekâtta bilinen oda yok");
                Assert.AreEqual(Corrigible.Core.Loc.T("PLAN YOK"), Field<TMPro.TMP_Text>(plans.Sheet(0), "stampWord").text);
                var band = ScreenRect(plans.Band);
                OnScreen(band, lang + ": paftalar kadrajda");
                Assert.IsFalse(band.Overlaps(ScreenRect(slip.Paper)), lang + ": paftalar fişi örtmez");
                Assert.IsTrue(plans.Fits, lang + ": rapor kapalıyken paftalar sığar");
                Assert.AreEqual(1f, Field<CanvasGroup>(plans, "group").alpha, 0.01f);
                // Rev6 3.11: alt köşe. HUD yükseklikle ölçeklenir (CanvasScaler match 1): referans px × Screen.height / 1080
                float scale = Screen.height / 1080f;
                Assert.That(band.yMin, Is.GreaterThanOrEqualTo(Screen.height * 74f / 1080f - 1), lang + ": paftalar teleks şeridinin üstünde");
                // Ek 4 · E3 4r (geliştiricinin 3 Aralık 11:08 talimatı: harita pozunda hem sayaç plakaları hem tuşların olduğu plaka görünür;
                // eski sav "paftalar alt yarıda"): plakalar paftalarca ve fişçe en çok %2 örtülür (sayaç rayından beri beş plaka, iki dilde;
                // önce EN plakası iki satırdı ve yalnız ilk satırı açık kalırdı). Ek 4 · E3 4s
                // (geliştiricinin 3 Aralık 17:25 cevabı 1: paftalar aşağıda, tasarımdaki yerde): 4r'nin "paftalar tuş rayının üstünde" savı
                // kalktı; fiş açıkken paftaların altında kalan tuş günlüğe yazılır (kabul edildi), açıkta kalan tuşun çarpıştırıcı merkezine
                // gerçek EventSystem ışını tuşa çarpar. Fişin altında kalan tuş (fiş solda: SIĞINAK; fiş 944 px, SORU) atlanır ve günlüğe
                // yazılır. Fiş kapanınca (Esc) üç tuş da ışınla tıklanır (aşağıda)
                var railKeys = Object.FindFirstObjectByType<StationKeyRail>();
                float railTop = float.MinValue;
                foreach (var r in railKeys.GetComponentsInChildren<Renderer>(false))
                    if (r.enabled)
                        for (int k = 0; k < 8; k++)
                        {
                            var b = r.bounds;
                            var c = new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z);
                            railTop = Mathf.Max(railTop, BoardPlayKit.View.WorldToScreenPoint(c).y);
                        }
                Debug.Log("E3 4s: " + lang + " fiş " + (slip.OnRight ? "sağda" : "solda") + " · paftaların alt kenarı " + band.yMin.ToString("0.0") + " · tuş rayının üstü " + railTop.ToString("0.0") + " (sol alt köken)");
                Assert.That(band.yMin, Is.LessThan(railTop), lang + ": paftalar tasarımdaki yerde (tuş rayının üstüne kaymadı)");
                var slipRect = ScreenRect(slip.Paper);
                var bank = Object.FindFirstObjectByType<CounterBank>();
                for (int i = 0; i < bank.PlateCount; i++)
                {
                    var plate = bank.Plate((CounterBank.Slot)i);
                    var plateRect = ScreenRect(plate.Plate, BoardPlayKit.View);
                    Assert.LessOrEqual(Covered(plateRect, band), 0.02f, lang + ": plaka " + i + " paftaların altında değil");
                    // Sayaç rayı (22 Aralık 2026): EN plakası da tek satır ve 26 birim (Ek 4 · E3 4r'de 40 birimdi, yalnız ilk satır açık kalırdı);
                    // iki dilde bütün plaka fişin altında değil
                    Assert.LessOrEqual(Covered(plateRect, slipRect), 0.02f, lang + ": plaka " + i + " fişin altında değil");
                    Assert.AreEqual(1, LineBoxes(plate.Label, BoardPlayKit.View).Count, lang + ": plaka " + i + " tek satır");
                }
                for (int i = 0; i < railKeys.Count; i++)
                {
                    var key = railKeys[i].transform;
                    var at = BoardPlayKit.ScreenPoint(key.GetComponentInChildren<Collider>().bounds.center);
                    if (slipRect.Contains(at)) { Debug.Log("E3 4r: " + lang + " " + key.name + " fişin altında (fiş " + (slip.OnRight ? "sağda" : "solda") + ")"); continue; }
                    var hit = BoardPlayKit.FirstHit(at);
                    if (hit.gameObject != null && hit.gameObject.GetComponentInParent<FacilityPlanSheet>(true) != null)
                    {
                        Debug.Log("E3 4s: " + lang + " " + key.name + " fiş açıkken paftanın altında (" + hit.gameObject.name + "; fiş " + (slip.OnRight ? "sağda" : "solda") + ")");
                        continue;
                    }
                    Assert.IsNotNull(hit.gameObject, lang + ": " + key.name + " ışın");
                    Assert.IsTrue(hit.gameObject.transform.IsChildOf(key), lang + ": " + key.name + " ışını tuşa çarpar, " + hit.gameObject.name + "'a değil");
                }
                if (slip.OnRight) Assert.That(band.xMin, Is.GreaterThanOrEqualTo((35 - FacilityPlanBandLayout.Slack) * scale - 1), lang + ": sol alt (ayna)");
                else Assert.That(band.xMax, Is.LessThanOrEqualTo(Screen.width - (35 - FacilityPlanBandLayout.Slack) * scale + 1), lang + ": sağ alt");
                if (Screen.width / (float)Screen.height >= 16f / 9f - 0.01f) Assert.IsFalse(plans.Fanned, lang + ": 16:9'da rapor kapalıyken düz diziliş");

                map.HandleEnter();
                yield return BoardPlayKit.WaitSeconds(.4f);
                Assert.IsTrue(map.SquadReportOpen);
                Assert.IsTrue(map.PlansOpen, "kadro raporu açıkken paftalar açık (yelpaze ya da dar oranda gizli)");
                // Rev6 3.11: rapor fişin üst iç köşesinde; paftalar raporun yanından başlar (yumuşak geçişin bitmesi beklenir)
                yield return BoardPlayKit.WaitSeconds(.5f);
                var withReport = ScreenRect(plans.Band);
                var reportRect = ScreenRect(report.Paper);
                Assert.That(reportRect.yMax, Is.GreaterThan(ScreenRect(slip.Paper).yMax - 40 * Screen.height / 1080f), lang + ": rapor fişin üst köşesinde");
                Assert.IsTrue(!plans.Fits || !withReport.Overlaps(reportRect), lang + ": paftalar kadro raporuyla çakışmaz");
                if (plans.Fits)
                {
                    Assert.IsFalse(withReport.Overlaps(ScreenRect(slip.Paper)), lang + ": rapor açıkken de fişi örtmez");
                    if (Screen.width / (float)Screen.height >= 16f / 9f - 0.01f) Assert.IsTrue(plans.Fanned, lang + ": 16:9'da rapor açıkken yelpaze");
                }
                else Assert.AreEqual(0f, Field<CanvasGroup>(plans, "group").alpha, 0.01f, lang + ": sığmayan paftalar görünmez");

                Assert.IsTrue(map.HandleEscape());
                Assert.IsTrue(map.HandleEscape());
                yield return BoardPlayKit.WaitSeconds(.5f);
                Assert.IsFalse(map.SlipOpen);
                Assert.IsFalse(map.PlansOpen, "fiş kapanınca paftalar kapanır");
                Assert.IsFalse(plans.gameObject.activeSelf);
                // Ek 4 · E3 4s (geliştiricinin 3 Aralık 17:25 cevabı 1): fiş (ve paftalar) kapanınca harita pozundan üç tuşun çarpıştırıcı
                // merkezine gerçek EventSystem ışını tuşa çarpar (fiş açıkken paftaların ya da fişin altında kalanlar dahil)
                Assert.AreEqual(SiginakPose.Map, BoardPlayKit.Rig.Current, lang + ": hâlâ harita pozunda");
                for (int i = 0; i < railKeys.Count; i++)
                {
                    var key = railKeys[i].transform;
                    var hit = BoardPlayKit.FirstHit(BoardPlayKit.ScreenPoint(key.GetComponentInChildren<Collider>().bounds.center));
                    Assert.IsNotNull(hit.gameObject, lang + ": fiş kapalıyken " + key.name + " ışını");
                    Assert.IsTrue(hit.gameObject.transform.IsChildOf(key), lang + ": fiş kapalıyken " + key.name + " ışını tuşa çarpar, " + hit.gameObject.name + "'a değil");
                }
                BoardPlayKit.Rig.ResetView();
                yield return ShiftPlayKit.WaitForPose(SiginakPose.Desk);
            }
            Assert.AreEqual(before, BoardPlayKit.Snapshot(), "paftalar komut yazmaz, RNG çekmez");
        }
    }
}
