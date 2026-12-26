using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Kapının yanındaki belge çekmecesi (<see cref="PassDrawer"/>; Docs/UI_Rev6/SonSalter_BelgeCekmecesi) tek başına: açma ve kapama hedefi,
    /// animasyonsuz kurulum, tablaya bağlı kol ve kapak, beş durumun ışığı (<see cref="DocDrawerState"/>), nabız ve akan oklar, bekleyen
    /// belgenin kımıldayışı, tıkların ve seslerin olayları. Tabla ve kol boş nesnelerdeki <see cref="PartDriver"/>'dır (hareketi parçanın
    /// Update'i sürer; burada konum elle verilir). Örnekler test sonunda silinir, açık sahneye dokunulmaz.
    /// </summary>
    public sealed class PassDrawerTests
    {
        const float Out = 0.24f;
        readonly List<Object> spawned = new List<Object>();
        PassDrawer drawer;
        PassDrawer.Parts parts;
        GameObject spot;

        [TearDown]
        public void TearDown()
        {
            for (int i = spawned.Count - 1; i >= 0; i--) if (spawned[i] != null) Object.DestroyImmediate(spawned[i]);
            spawned.Clear();
        }

        void Build()
        {
            var root = new GameObject("Belge çekmecesi");
            spawned.Add(root);
            GameObject Child(string name)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                return go;
            }
            Renderer Lit(string name) => Child(name).AddComponent<MeshRenderer>();
            Light Lamp(string name)
            {
                var l = Child(name).AddComponent<Light>();
                l.enabled = false;
                return l;
            }
            parts = new PassDrawer.Parts
            {
                drawer = Child("Tabla").AddComponent<PartDriver>(), lever = Child("Kol").AddComponent<PartDriver>(), flap = Child("Kapak").transform,
                glass = Lit("Cam"), tube = Lit("Tup"), arrows = Enumerable.Range(1, 6).Select(i => Lit("Ok_" + i)).ToArray(),
                inside = Lamp("isik_ic"), front = Lamp("isik_on"), leverLight = Lamp("isik_kol"),
            };
            parts.drawer.Configure("Tabla", PartKind.Slide, PartAxis.Z, 0f, -Out, 0f, Vector3.zero);
            parts.lever.Configure("Kol", PartKind.Rotate, PartAxis.X, PassDrawer.LeverDownDeg, PassDrawer.LeverUpDeg, PassDrawer.LeverDownDeg, Vector3.zero);
            spot = Child("drawerSpot");
            drawer = root.AddComponent<PassDrawer>();
            drawer.Configure(parts, new[] { spot });
        }

        static float Glow(Renderer r)
        {
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            Vector4 v = block.GetVector("_EmissionColor");
            return Mathf.Max(v.x, v.y, v.z);
        }

        float FlapDeg => Mathf.DeltaAngle(0, parts.flap.localEulerAngles.x);

        [Test]
        public void OpenClose_TargetsTheEndsOfTheSlide()
        {
            Build();
            var sounds = new List<PassDrawerSound>();
            drawer.Sound += sounds.Add;
            var slide = parts.drawer;
            Assert.IsFalse(drawer.IsOpen);
            Assert.IsTrue(drawer.FullyClosed, "dinlenmede kapalı");
            drawer.Open();
            Assert.IsTrue(drawer.IsOpen);
            Assert.IsTrue(slide.Moving, "tabla açılmaya başladı");
            Assert.IsFalse(drawer.FullyOpen, "hareket bitmeden tam açık değil");
            drawer.Open();
            CollectionAssert.AreEqual(new[] { PassDrawerSound.Open }, sounds, "açıkken yeniden açılmaz");
            drawer.SetOpenNow(true);
            Assert.IsTrue(drawer.FullyOpen);
            Assert.AreEqual(-Out, slide.transform.localPosition.z, 1e-5f, "tabla odaya doğru (yerel −Z) kaydı");
            drawer.Close();
            Assert.IsFalse(drawer.IsOpen);
            Assert.IsFalse(drawer.FullyClosed, "hareket bitmeden tam kapalı değil");
            drawer.Close();
            drawer.SetOpenNow(false);
            Assert.IsTrue(drawer.FullyClosed);
            Assert.AreEqual(0f, slide.transform.localPosition.z, 1e-5f);
            CollectionAssert.AreEqual(new[] { PassDrawerSound.Open, PassDrawerSound.Close }, sounds, "kapalıyken yeniden kapanmaz");
        }

        /// <summary>Kol ve kapak tablanın yolundan hesaplanır: yarıda kesilen açılışta ve animasyonsuz kurulumda da birlikte.</summary>
        [Test]
        public void LeverAndFlap_FollowTheTray()
        {
            Build();
            foreach (float k in new[] { 0f, 0.05f, PassDrawer.FlapAt, 0.6f, 1f, 0.4f, 0f })
            {
                parts.drawer.Set(-Out * k);
                drawer.Advance(0.016f);
                Assert.AreEqual(Mathf.Lerp(PassDrawer.LeverDownDeg, PassDrawer.LeverUpDeg, k), parts.lever.Value, 1e-2f, "kol, yol " + k);
                Assert.AreEqual(PassDrawer.FlapOpenDeg * Mathf.Clamp01(k / PassDrawer.FlapAt), FlapDeg, 1e-2f, "kapak, yol " + k);
                Assert.AreEqual(k > 0, spot.activeSelf, "drawerSpot yalnız çekmece kapalı değilken, yol " + k);
            }
            drawer.Open();
            parts.drawer.Set(-Out * 0.5f);
            drawer.Close();
            drawer.Advance(0f);
            Assert.AreEqual(Mathf.Lerp(PassDrawer.LeverDownDeg, PassDrawer.LeverUpDeg, 0.5f), parts.lever.Value, 1e-2f, "yarıda kesilen açılış: kol tablanın yerinde");
            drawer.SetOpenNow(true);
            Assert.AreEqual(PassDrawer.LeverUpDeg, parts.lever.Value, 1e-3f);
            Assert.AreEqual(PassDrawer.FlapOpenDeg, FlapDeg, 1e-2f);
            drawer.SetOpenNow(false);
            Assert.AreEqual(PassDrawer.LeverDownDeg, parts.lever.Value, 1e-3f);
            Assert.AreEqual(0, FlapDeg, 1e-2f);
        }

        [Test]
        public void Close_ByLeverAndSending()
        {
            Build();
            var sounds = new List<PassDrawerSound>();
            drawer.Sound += sounds.Add;
            drawer.SetOpenNow(true);
            drawer.Close(true, true);
            Assert.IsTrue(drawer.Pulling, "belge gidiyor");
            parts.drawer.Set(-Out * 0.3f);
            drawer.Advance(0.016f);
            Assert.IsTrue(drawer.Pulling, "tabla girene dek");
            parts.drawer.Set(0f);
            drawer.Advance(0.016f);
            Assert.IsFalse(drawer.Pulling);
            drawer.SetOpenNow(true);
            drawer.Close(true);
            Assert.IsFalse(drawer.Pulling, "belgesiz kapanış gönderiş değil");
            CollectionAssert.AreEqual(new[] { PassDrawerSound.Switch, PassDrawerSound.Switch }, sounds, "kolla kapanışın sesi kolun");
        }

        [Test]
        public void States_LightTheirParts()
        {
            Build();
            void Check(DocDrawerState state, bool open, bool glass, bool tube, bool arrows, bool front, bool lever, bool inside)
            {
                drawer.SetOpenNow(open);
                drawer.SetState(state);
                drawer.Advance(0f);
                Assert.AreEqual(state, drawer.State);
                Assert.AreEqual(glass, Glow(parts.glass) > 0, state + ": cam");
                Assert.AreEqual(tube, Glow(parts.tube) > 0, state + ": ampul");
                foreach (var r in parts.arrows) Assert.AreEqual(arrows, Glow(r) > 0, state + ": " + r.name);
                Assert.AreEqual(front, parts.front.enabled, state + ": öndeki ışık");
                Assert.AreEqual(lever, parts.leverLight.enabled, state + ": kolun ışığı");
                Assert.AreEqual(inside, parts.inside.enabled, state + ": içerideki ışık");
            }
            Check(DocDrawerState.Empty, false, false, false, false, false, false, false);
            Check(DocDrawerState.DocWaiting, false, true, true, false, true, false, true);
            Check(DocDrawerState.Open, true, false, true, false, true, false, true);
            Check(DocDrawerState.DecisionReady, true, false, true, true, false, true, true);
            var t = SiginakTheme.Active;
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(t.ColorOf("admission.docDrawer.lights.green.color")), ColorUtility.ToHtmlStringRGB(parts.leverLight.color));
            // Gönderiliyor: oklar arrows.fadeS'te, ampul tabla girdikçe söner
            drawer.SetState(DocDrawerState.Sending);
            drawer.Advance(t.NumberOf("admission.docDrawer.arrows.fadeS", 0.4f) * 0.5f);
            Assert.Greater(drawer.ArrowLevel, 0, "oklar sönerken");
            drawer.Advance(t.NumberOf("admission.docDrawer.arrows.fadeS", 0.4f));
            Assert.AreEqual(0, drawer.ArrowLevel, "oklar söndü");
            Assert.IsFalse(parts.leverLight.enabled);
            Assert.IsTrue(parts.inside.enabled, "tabla dışarıdayken ampul yanar");
            parts.drawer.Set(0f);
            drawer.Advance(0f);
            Assert.AreEqual(0, Glow(parts.tube), "tabla girince ampul de söndü");
            Check(DocDrawerState.Empty, false, false, false, false, false, false, false);
        }

        /// <summary>Kapak açılırken cam ampule devreder: hiçbir adımda ışık sıçramaz ve açılıp kapanan çekmecede nabız sürer.</summary>
        [Test]
        public void OpeningWhileWaiting_NeverJumps()
        {
            Build();
            drawer.SetState(DocDrawerState.DocWaiting);
            drawer.Advance(1.3f);
            float glass = drawer.GlassLevel, front = parts.front.intensity;
            float step = 0.05f * SiginakTheme.Active.NumberOf("admission.docDrawer.lights.amber.intensity", 1);
            drawer.SetState(DocDrawerState.Open);
            Assert.AreEqual(glass, drawer.GlassLevel, 1e-4f, "durum değişince cam aynı");
            Assert.AreEqual(front, parts.front.intensity, 1e-4f, "durum değişince ışık aynı");
            for (int i = 1; i <= 100; i++)
            {
                parts.drawer.Set(-Out * i / 100f);
                drawer.Advance(0f);
                Assert.Less(Mathf.Abs(parts.front.intensity - front), step, "adım " + i);
                front = parts.front.intensity;
            }
            Assert.AreEqual(0, drawer.GlassLevel, "açık çekmecede cam sönük");
            drawer.SetOpenNow(false);
            drawer.SetState(DocDrawerState.DocWaiting);
            Assert.AreEqual(glass, drawer.GlassLevel, 1e-4f, "okunmadan kapanan çekmecede nabız kaldığı yerden");
        }

        [Test]
        public void PulseAndArrows_FromTokens()
        {
            var t = SiginakTheme.Active;
            float hz = t.NumberOf("admission.docDrawer.glow.pulseHz", -1), low = t.NumberOf("admission.docDrawer.glow.low", -1);
            Assert.AreEqual(1f, PassDrawer.Pulse(0), 1e-4f, "belge gelince tam yanık");
            Assert.AreEqual(low, PassDrawer.Pulse(0.5f / hz), 1e-4f, "yarı dönemde en düşük");
            Assert.AreEqual(1f, PassDrawer.Pulse(1f / hz), 1e-4f);
            // Parlaklık yukarıdan aşağı akar: her ok bir öncekinden stepS sonra aynı düzeydedir
            float step = t.NumberOf("admission.docDrawer.arrows.stepS", -1), period = t.NumberOf("admission.docDrawer.arrows.periodS", -1),
                peak = t.NumberOf("admission.docDrawer.arrows.peak", -1), arrowLow = t.NumberOf("admission.docDrawer.arrows.low", -1);
            Assert.AreEqual(peak, PassDrawer.ArrowAt(0.18f * period, 0), 1e-3f, "doruk");
            Assert.AreEqual(arrowLow, PassDrawer.ArrowAt(0.7f * period, 0), 1e-4f, "dip");
            for (int i = 0; i < 6; i++)
                Assert.AreEqual(PassDrawer.ArrowAt(0.3f, 0), PassDrawer.ArrowAt(0.3f + i * step, i), 1e-3f, "ok " + (i + 1));
        }

        [Test]
        public void Tokens_MatchThePackage()
        {
            Assert.AreEqual(0.45f, PassDrawer.TrayOutS, 1e-4f, "trayOutS");
            Assert.AreEqual(0.6f, PassDrawer.TrayInS, 1e-4f, "trayInS");
            Assert.AreEqual(-48f, PassDrawer.LeverDownDeg, 1e-4f, "lever.downDeg");
            Assert.AreEqual(62f, PassDrawer.LeverUpDeg, 1e-4f, "lever.upDeg");
            Assert.AreEqual(-78f, PassDrawer.FlapOpenDeg, 1e-4f, "flap.openDeg");
            Assert.AreEqual(0.22f, PassDrawer.FlapAt, 1e-4f, "flap.openAt");
        }

        /// <summary>
        /// Bekleyen belge: kapı pozunda <c>nudge.afterS</c> sonra tabla <c>nudge.moveM</c>'yi aşmadan çıkıp girer ve yerine oturur, sesi bir
        /// kez; <c>nudge.repeatS</c>'te bir yinelenir. Başka pozda ve başka durumda kımıldamaz.
        /// </summary>
        [Test]
        public void Nudge_OnlyWhileWaitingAtTheDoor()
        {
            Build();
            var t = SiginakTheme.Active;
            float after = t.NumberOf("admission.docDrawer.nudge.afterS", -1), repeat = t.NumberOf("admission.docDrawer.nudge.repeatS", -1),
                move = t.NumberOf("admission.docDrawer.nudge.moveM", -1), span = t.NumberOf("admission.docDrawer.nudge.forS", -1);
            int sounds = 0;
            drawer.Sound += s => { if (s == PassDrawerSound.Nudge) sounds++; };
            float Run(float seconds)
            {
                float most = 0;
                for (float s = 0; s < seconds; s += 0.01f)
                {
                    drawer.Advance(0.01f);
                    Assert.IsTrue(drawer.FullyClosed, "kımıldarken de kapalı sayılır (tık açar)");
                    most = Mathf.Max(most, -parts.drawer.Value);
                }
                return most;
            }
            drawer.SetState(DocDrawerState.DocWaiting);
            Assert.AreEqual(0, Run(after * 2), "başka pozda kımıldamaz");
            drawer.CanNudge = true;
            Assert.AreEqual(0, Run(after - 0.5f), "süre dolmadan kımıldamaz");
            Assert.That(Run(0.5f + span + 0.2f), Is.InRange(move * 0.5f, move + 1e-5f), "tablanın yolu");
            Assert.AreEqual(1, sounds);
            Assert.IsFalse(drawer.Nudging);
            Assert.AreEqual(0, parts.drawer.Value, "yerine oturdu");
            Run(repeat);
            Assert.AreEqual(2, sounds, "yinelenir");
            // Kımıldarken tık: açılış sürer, kımıldama biter
            Run(repeat - span - 0.4f);
            for (int i = 0; i < 200 && !drawer.Nudging; i++) drawer.Advance(0.01f);
            Assert.IsTrue(drawer.Nudging, "üçüncü kımıldama");
            drawer.Open();
            Assert.IsFalse(drawer.Nudging);
            Assert.IsTrue(parts.drawer.Moving, "açılıyor");
            drawer.SetOpenNow(false);
            drawer.SetState(DocDrawerState.Empty);
            sounds = 0;
            Assert.AreEqual(0, Run(after + 2), "boş çekmece kımıldamaz");
            Assert.AreEqual(0, sounds);
        }

        [Test]
        public void Clicks_RaiseEvents()
        {
            Build();
            int d = 0, s = 0;
            drawer.DrawerClicked += () => d++;
            drawer.SwitchClicked += () => s++;
            drawer.ClickDrawer();
            drawer.ClickSwitch();
            drawer.ClickSwitch();
            Assert.AreEqual(1, d);
            Assert.AreEqual(2, s);
        }
    }
}
