using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Kapının yanındaki çift taraflı belge çekmecesi (<see cref="PassDrawer"/>; Docs/KAPI-BELGELERI-VE-YZ-MEKANLARI-TASARIMI.md §A) tek
    /// başına: açma ve kapama hedefi, animasyonsuz kurulum, lambanın üç durumu, şalterin çekilip kendiliğinden dönmesi, tıkların ve
    /// seslerin olayları; Rev6 Aşama 3: beş durum (<see cref="DocDrawerState"/>), iç saatli yanıp sönme, nokta ışığı ve
    /// <c>admission.docDrawer.*</c> süreleri. Parçalar boş nesnelerdeki <see cref="PartDriver"/>'dır (hareketi parçanın Update'i sürer; burada hedef ve
    /// anlık konum sınanır). Örnekler test sonunda silinir, açık sahneye dokunulmaz.
    /// </summary>
    public sealed class PassDrawerTests
    {
        readonly List<Object> spawned = new List<Object>();
        PassDrawer drawer;
        PartDriver slide, lamp, lever;
        Material off, amber, green;

        [TearDown]
        public void TearDown()
        {
            for (int i = spawned.Count - 1; i >= 0; i--) if (spawned[i] != null) Object.DestroyImmediate(spawned[i]);
            spawned.Clear();
        }

        T Keep<T>(T o) where T : Object { spawned.Add(o); return o; }

        void Build()
        {
            var root = Keep(new GameObject("Belge çekmecesi"));
            var tabla = new GameObject("Tabla"); tabla.transform.SetParent(root.transform, false);
            slide = tabla.AddComponent<PartDriver>();
            slide.Configure("Drawer", PartKind.Slide, PartAxis.Z, 0f, -0.28f, 0f, Vector3.zero);
            var lampGo = GameObject.CreatePrimitive(PrimitiveType.Cube); lampGo.transform.SetParent(root.transform, false);
            off = Keep(new Material(Shader.Find("Hidden/InternalErrorShader")) { name = "off" });
            amber = Keep(new Material(off) { name = "amber" });
            green = Keep(new Material(off) { name = "green" });
            lamp = lampGo.AddComponent<PartDriver>();
            lamp.Configure("Lamp", PartKind.Swap, PartAxis.Y, 0, 0, 0, Vector3.zero, lampGo.GetComponent<Renderer>(), 0, new[] { off, amber, green });
            var kol = new GameObject("Kol"); kol.transform.SetParent(root.transform, false);
            lever = kol.AddComponent<PartDriver>();
            lever.Configure("Lever", PartKind.Rotate, PartAxis.X, -20f, 60f, -20f, Vector3.zero);
            drawer = root.AddComponent<PassDrawer>();
            drawer.Configure(slide, lamp, lever, null, null);
        }

        [Test]
        public void OpenClose_TargetsTheEndsOfTheSlide()
        {
            Build();
            var sounds = new List<PassDrawerSound>();
            drawer.Sound += sounds.Add;
            Assert.IsFalse(drawer.IsOpen);
            Assert.IsTrue(drawer.FullyClosed, "dinlenmede kapalı");
            drawer.Open();
            Assert.IsTrue(drawer.IsOpen);
            Assert.IsTrue(slide.Moving, "tabla açılmaya başladı");
            Assert.IsFalse(drawer.FullyOpen, "hareket bitmeden tam açık değil");
            drawer.Open();
            CollectionAssert.AreEqual(new[] { PassDrawerSound.Open }, sounds, "açıkken yeniden açılmaz");
            drawer.SetOpenNow(true);
            Assert.AreEqual(-0.28f, slide.Value, 1e-5f, "tam açık: aralığın öbür ucu");
            Assert.IsTrue(drawer.FullyOpen);
            Assert.AreEqual(-0.28f, slide.transform.localPosition.z, 1e-5f, "tabla odaya doğru (yerel −Z) kaydı");
            drawer.Close();
            Assert.IsFalse(drawer.IsOpen);
            Assert.IsFalse(drawer.FullyClosed, "hareket bitmeden tam kapalı değil");
            drawer.SetOpenNow(false);
            Assert.IsTrue(drawer.FullyClosed);
            Assert.AreEqual(0f, slide.transform.localPosition.z, 1e-5f);
            CollectionAssert.AreEqual(new[] { PassDrawerSound.Open, PassDrawerSound.Close }, sounds);
        }

        [Test]
        public void Lamp_ThreeStates()
        {
            Build();
            var r = lamp.GetComponent<Renderer>();
            drawer.SetLamp(PassDrawer.Lamp.Amber, false);
            Assert.AreSame(amber, r.sharedMaterial);
            drawer.SetLamp(PassDrawer.Lamp.Green, false);
            Assert.AreSame(green, r.sharedMaterial);
            Assert.AreEqual(PassDrawer.Lamp.Green, drawer.LampState);
            drawer.SetLamp(PassDrawer.Lamp.Off, true);
            Assert.AreSame(off, r.sharedMaterial);
            Assert.IsFalse(drawer.Blinking, "sönük lamba yanıp sönmez");
            drawer.SetLamp(PassDrawer.Lamp.Green, true);
            Assert.IsTrue(drawer.Blinking);
            Assert.AreSame(green, r.sharedMaterial, "edit modda yanıp sönme kareyi söndürmez");
        }

        [Test]
        public void Switch_PullsAndReturns()
        {
            Build();
            var sounds = new List<PassDrawerSound>();
            drawer.Sound += sounds.Add;
            drawer.PullSwitch();
            Assert.IsTrue(drawer.Pulling);
            Assert.IsTrue(lever.Moving, "kol iniyor");
            drawer.PullSwitch();
            CollectionAssert.AreEqual(new[] { PassDrawerSound.Switch }, sounds, "çekilirken yeniden çekilmez");
            lever.Set(60f);
            drawer.Advance(5f);
            Assert.IsFalse(drawer.Pulling, "bekleme bitti");
            Assert.IsTrue(lever.Moving, "kol dinlenmeye dönüyor");
            drawer.Deny();
            CollectionAssert.AreEqual(new[] { PassDrawerSound.Switch, PassDrawerSound.Deny }, sounds);
            drawer.SetOpenNow(false);
            Assert.AreEqual(-20f, lever.Value, 1e-5f, "SetOpenNow kolu dinlenmeye alır");
        }

        // ---------------------------------------------------------------- Rev6 Aşama 3 (3.15): beş durum, iç saatli yanıp sönme, nokta ışığı

        [Test]
        public void States_MapToLamp()
        {
            Build();
            var cases = new[]
            {
                (DocDrawerState.Empty, PassDrawer.Lamp.Off, false),
                (DocDrawerState.DocWaiting, PassDrawer.Lamp.Amber, true),
                (DocDrawerState.Open, PassDrawer.Lamp.Amber, false),
                (DocDrawerState.DecisionReady, PassDrawer.Lamp.Green, true),
                (DocDrawerState.Sending, PassDrawer.Lamp.Off, false),
            };
            foreach (var (state, lampState, blinking) in cases)
            {
                drawer.SetState(state);
                Assert.AreEqual(state, drawer.State);
                Assert.AreEqual(lampState, drawer.LampState, state + " lambası");
                Assert.AreEqual(blinking, drawer.Blinking, state + " yanıp sönmesi");
            }
        }

        [Test]
        public void Blink_HalfOfBlinkS_IsDark()
        {
            Build();
            var r = lamp.GetComponent<Renderer>();
            drawer.SetLamp(PassDrawer.Lamp.Amber, true);
            float b = PassDrawer.BlinkS;
            drawer.Advance(b * 0.25f);
            Assert.AreEqual(1, lamp.SwapState, "döngünün ilk yarısı yanık");
            Assert.AreSame(amber, r.sharedMaterial);
            drawer.Advance(b * 0.5f);
            Assert.AreEqual(0, lamp.SwapState, "döngünün ikinci yarısı sönük");
            Assert.AreSame(off, r.sharedMaterial);
            drawer.Advance(b * 0.5f);
            Assert.AreEqual(1, lamp.SwapState, "yeni döngü yanık");
            drawer.SetLamp(PassDrawer.Lamp.Amber, false);
            drawer.Advance(b * 0.5f);
            Assert.AreEqual(1, lamp.SwapState, "sabit lamba hiç sönmez");
        }

        [Test]
        public void LampLight_FollowsTokens()
        {
            Build();
            var lightGo = new GameObject("Lamba ışığı"); lightGo.transform.SetParent(drawer.transform, false);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.enabled = false;
            drawer.Configure(slide, lamp, lever, null, null, light);
            Assert.AreSame(light, drawer.LampLight);
            drawer.SetState(DocDrawerState.DocWaiting);
            Assert.IsTrue(light.enabled, "belge var: ışık yanar (saat 0, açık yarı)");
            Assert.AreEqual(PassDrawer.LampColor(PassDrawer.Lamp.Amber).r, light.color.r, 1e-3f);
            Assert.AreEqual(PassDrawer.LampColor(PassDrawer.Lamp.Amber).g, light.color.g, 1e-3f);
            Assert.AreEqual(PassDrawer.LampColor(PassDrawer.Lamp.Amber).b, light.color.b, 1e-3f);
            // Ek 4 · E3 8f (K33): şiddet ve menzil kapı pozunun ışık turlarında kalibre edilir; ışık tokenı izler
            Assert.AreEqual(SiginakTheme.Active.NumberOf("admission.docDrawer.lampLight", -1f), light.intensity, 1e-4f, "admission.docDrawer.lampLight");
            Assert.AreEqual(SiginakTheme.Active.NumberOf("admission.docDrawer.lampRangeM", -1f), light.range, 1e-4f, "admission.docDrawer.lampRangeM");
            Assert.AreEqual(PassDrawer.LampLightIntensity, light.intensity, 1e-4f);
            Assert.AreEqual(PassDrawer.LampRangeM, light.range, 1e-4f);
            drawer.Advance(PassDrawer.BlinkS * 0.75f);
            Assert.IsFalse(light.enabled, "yanıp sönmenin sönük yarısında ışık da söner");
            drawer.SetState(DocDrawerState.DecisionReady);
            Assert.IsTrue(light.enabled);
            Assert.AreEqual(PassDrawer.LampColor(PassDrawer.Lamp.Green).g, light.color.g, 1e-3f, "karar hazır: yeşil");
            drawer.SetState(DocDrawerState.Sending);
            Assert.IsFalse(light.enabled, "gönderiliyor: söner");
        }

        [Test]
        public void Timings_FromDocDrawerTokens()
        {
            Assert.AreEqual(0.45f, PassDrawer.TrayOutS, 1e-4f, "admission.docDrawer.trayOutS");
            Assert.AreEqual(0.6f, PassDrawer.TrayInS, 1e-4f, "admission.docDrawer.trayInS");
            Assert.AreEqual(0.15f, PassDrawer.LeverS, 1e-4f, "admission.docDrawer.leverS");
            Assert.AreEqual(0.12f, PassDrawer.LeverHoldS, 1e-4f, "admission.docDrawer.leverHoldS");
            Assert.AreEqual(0.8f, PassDrawer.BlinkS, 1e-4f, "admission.docDrawer.blinkS");
            Assert.AreEqual("FFB060", ColorUtility.ToHtmlStringRGB(PassDrawer.LampColor(PassDrawer.Lamp.Amber)));
            Assert.AreEqual("7FE08F", ColorUtility.ToHtmlStringRGB(PassDrawer.LampColor(PassDrawer.Lamp.Green)));
            Assert.AreEqual("3A2A12", ColorUtility.ToHtmlStringRGB(PassDrawer.LampColor(PassDrawer.Lamp.Off)));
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
