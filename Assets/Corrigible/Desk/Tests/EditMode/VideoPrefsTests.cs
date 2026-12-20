using Corrigible.Desk.Bridge;
using Corrigible.Game;
using NUnit.Framework;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>Ek5-I7b · görüntü tercihi (<see cref="VideoPrefs"/>; Ek5-S106 (b), Ek5-V424). PlayerPrefs geliştiricinin gerçek tercihleridir: anahtar her testten sonra eski hâline döner.</summary>
    public sealed class VideoPrefsTests
    {
        const string Key = VideoPrefs.RaidDoubleScaleKey;
        bool had; int before;

        [SetUp] public void Keep() { had = PlayerPrefs.HasKey(Key); before = PlayerPrefs.GetInt(Key); PlayerPrefs.DeleteKey(Key); }

        [TearDown] public void PutBack() { if (had) PlayerPrefs.SetInt(Key, before); else PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); }

        [Test]
        public void RaidDoubleScale_StartsOff_AndIsKeptInPlayerPrefs()
        {
            Assert.AreEqual("corrigible.video.raidDoubleScale", Key); Assert.IsFalse(VideoPrefs.RaidDoubleScale); Assert.IsFalse(PlayerPrefs.HasKey(Key), "okumak yazmaz");
            int changes = 0; void Count() => changes++; VideoPrefs.Changed += Count;
            try
            {
                VideoPrefs.RaidDoubleScale = false; Assert.AreEqual((0, false), (changes, PlayerPrefs.HasKey(Key)), "aynı değer yazılmaz");
                VideoPrefs.RaidDoubleScale = true; Assert.AreEqual((1, 1, true), (changes, PlayerPrefs.GetInt(Key), VideoPrefs.RaidDoubleScale));
                VideoPrefs.RaidDoubleScale = false; Assert.AreEqual((2, 0, false), (changes, PlayerPrefs.GetInt(Key, 5), VideoPrefs.RaidDoubleScale));
            }
            finally { VideoPrefs.Changed -= Count; }
        }

        /// <summary>Dolabın çözünürlük anahtarının ayarı (<see cref="BridgeSettings"/>; Ek5-Y8) aynı tercihi okur ve yazar.</summary>
        [Test]
        public void CabinetSetting_ReadsAndWritesTheSamePref()
        {
            var owner = new GameObject("Ayar köprüsü");
            try
            {
                IDeskSettings settings = owner.AddComponent<BridgeSettings>(); Assert.IsFalse(settings.RaidDoubleScale);
                settings.RaidDoubleScale = true; Assert.AreEqual((true, 1), (VideoPrefs.RaidDoubleScale, PlayerPrefs.GetInt(Key)));
                VideoPrefs.RaidDoubleScale = false; Assert.IsFalse(settings.RaidDoubleScale);
            }
            finally { Object.DestroyImmediate(owner); }
        }
    }
}
