using System.Collections;
using Corrigible.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using K = Corrigible.Desk.Tests.FacilityPlayKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-I7b · iki kat çözünürlük gerçek baskında (Ek5-S106 (b), Ek5-V423): tercih baskına açık girer, baskın sürerken değişirse hemen uygulanır,
    /// baskın kapanınca eski boru hattı döner. Anahtarı ayarlar dolabında (Ek5-Y8), duraklatmada yalnız Devam et var. Anahtar (<see cref="VideoPrefs"/>) testten sonra eski hâline döner.
    /// </summary>
    public sealed class RaidDoubleScalePlayTests
    {
        const string Key = VideoPrefs.RaidDoubleScaleKey;
        bool had; int before;

        [SetUp] public void Keep() { had = PlayerPrefs.HasKey(Key); before = PlayerPrefs.GetInt(Key); PlayerPrefs.DeleteKey(Key); }

        [UnityTearDown] public IEnumerator Teardown()
        {
            if (had) PlayerPrefs.SetInt(Key, before); else PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
            yield return K.UnloadRaid();
            yield return BoardPlayKit.TearDown();
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator ThePref_ChangesTheScaleAtOnce_AndClosingRestoresTheAsset()
        {
            var desk = QualitySettings.renderPipeline;
            VideoPrefs.RaidDoubleScale = true;
            yield return K.OpenRaid();
            var quality = Object.FindFirstObjectByType<RaidShadowQuality>(); float want = RaidShadowQuality.ScaleFor(K.Board.Camera.pixelHeight);
            Assert.Greater(want, 1.05f, "ekran " + Screen.width + " × " + Screen.height);
            yield return BoardPlayKit.WaitFor(() => Mathf.Approximately(want, quality.RenderScale), 5, "tercih açıkken baskın " + want + " ile açılır, şimdi " + quality.RenderScale);
            Assert.IsTrue(quality.Applied); Assert.AreNotSame(desk, QualitySettings.renderPipeline);

            // Dokuya çekim bir kat kalır; sonraki ekran karesi yine iki kat
            var rt = new RenderTexture(64, 36, 24); var camera = K.Board.Camera; camera.targetTexture = rt; camera.Render(); Assert.AreEqual(1f, quality.RenderScale); camera.targetTexture = null; Object.Destroy(rt);
            yield return BoardPlayKit.WaitFor(() => Mathf.Approximately(want, quality.RenderScale), 5, "çekimden sonra");

            yield return K.Unselect();
            K.Live.Cancel(); Assert.IsTrue(K.Live.Current.Paused); yield return BoardPlayKit.Frames(2);
            Assert.AreEqual(1, Object.FindFirstObjectByType<RaidPauseView>().GetComponentsInChildren<Button>(true).Length, "yalnız Devam et");
            VideoPrefs.RaidDoubleScale = false; yield return BoardPlayKit.Frames(2);
            Assert.AreEqual((1f, true), (quality.RenderScale, K.Live.Current.Paused), "kapalı");
            VideoPrefs.RaidDoubleScale = true;
            yield return BoardPlayKit.WaitFor(() => Mathf.Approximately(want, quality.RenderScale), 5, "yeniden açık");

            yield return K.UnloadRaid();
            Assert.AreSame(desk, QualitySettings.renderPipeline, "eski boru hattı"); Assert.AreEqual(1, PlayerPrefs.GetInt(Key), "tercih baskından sonra da durur");
        }
    }
}
