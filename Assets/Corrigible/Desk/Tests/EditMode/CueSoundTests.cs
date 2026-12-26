using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Audio;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>İşaretlerin sesi (ilk saatler planı, aşama 5): her nesnenin sesi vardır, müziğin altında kalmaz ve irkiltmez.</summary>
    public sealed class CueSoundTests
    {
        static SoundBank Bank => AssetDatabase.LoadAssetAtPath<SoundBank>("Assets/Corrigible/Settings/SoundBank.asset");

        /// <summary>Klibin en yüksek 50 ms'si (rms); <paramref name="average"/> ise ortalaması.</summary>
        static double Loudness(AudioClip clip, bool average = false)
        {
            var data = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(data, 0), clip.name + ": örnekler okunamadı");
            int window = average ? data.Length : Math.Max(1, clip.frequency * clip.channels / 20);
            double best = 0;
            for (int s = 0; s < data.Length; s += window)
            {
                double sum = 0;
                int end = Math.Min(data.Length, s + window);
                for (int i = s; i < end; i++) sum += data[i] * data[i];
                best = Math.Max(best, Math.Sqrt(sum / (end - s)));
            }
            return best;
        }

        static void Audible(IEnumerable<(string name, Cue cue, float volume)> sounds)
        {
            var bank = Bank;
            double music = Loudness(bank.gameMusic, true) * bank.gameMusicVolume;
            foreach (var (name, cue, volume) in sounds)
            {
                var c = bank.Cue(cue);
                Assert.IsNotNull(c.clip, name + ": klip yok");
                double at = Loudness(c.clip) * c.volume * bank.sfxVolume * volume;
                Assert.Greater(at, music * 2, name + " (" + c.clip.name + ") müziğin altında kalıyor: çarpanını büyüt");
                Assert.That(at, Is.InRange(0.018, 0.035), name + " (" + c.clip.name + ") öbür işaretlerle aynı düzeyde değil: çarpanını ayarla");
            }
        }

        [Test]
        public void EveryRoomSpot_HasItsSound_AtTheSameQuietLevel()
        {
            var theme = AssetDatabase.LoadAssetAtPath<SiginakTheme>("Assets/Corrigible/Desk/Resources/SiginakTheme.asset");
            var sounds = new List<(string, Cue, float)>();
            foreach (CueSpot spot in Enum.GetValues(typeof(CueSpot)))
            {
                // Göstergeler artık işaretle yanmaz, örtüleri iner (SiginakGauges); adları sahnedeki sayılar kaymasın diye durur
                if (spot is CueSpot.None or CueSpot.ExposureGauge or CueSpot.AlarmGauge) { Assert.IsNull(CueSound.Of(spot)); continue; }
                var sound = CueSound.Of(spot);
                Assert.IsTrue(sound.HasValue, spot + " sessiz kımıldar");
                float volume = theme.NumberOf(CueSound.Room + sound.Value.key, -1);
                Assert.Greater(volume, 0, "tema: " + CueSound.Room + sound.Value.key);
                sounds.Add((spot.ToString(), sound.Value.cue, volume));
            }
            Audible(sounds.GroupBy(s => s.Item2).Select(g => g.First()));
        }

        [Test]
        public void RaidSounds_AreAtTheSameQuietLevel()
        {
            var theme = AssetDatabase.LoadAssetAtPath<RaidTheme>("Assets/Corrigible/Desk/Resources/RaidTheme.asset");
            Audible(new[] { CueSound.Figure, CueSound.Thing, CueSound.Row, CueSound.End }.Select(s =>
            {
                float volume = theme.Number(CueSound.Raid + s.key, -1);
                Assert.Greater(volume, 0, "tema: " + CueSound.Raid + s.key);
                return (s.key, s.cue, volume);
            }).ToList());
        }
    }
}
