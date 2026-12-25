using System.Collections;
using System.Linq;
using Corrigible.Game.Audio;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using K = Corrigible.Desk.Tests.FacilityPlayKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ses, oyunda (24 Aralık 2026, geliştiricinin isteği): komuta odasında ve baskında tek müzik (<see cref="SoundBank.gameMusic"/>; parçayı geliştirici seçer) aynı kaynaktan,
    /// kısılmadan ve baştan başlamadan çalar; baskında başka sürekli ses yoktur (telsiz hışırtısı, bina uğultusu ve bölge yatakları
    /// kalktı; dünyanın uğultusu baskında susar). Düzeyler geliştiricinin ses ayarlarına bağlı olduğu için sayıyla değil, komuta
    /// odasındaki düzeyle karşılaştırılır. Baskına girerken hiçbir karede dinleyicisiz kalınmaz: dinleyici yokken Unity ses vermez,
    /// müzik sahnenin etkinleşme karesi boyunca (65–230 ms) susardı (<c>RaidLauncher.SetMainVisible</c>).
    /// </summary>
    public sealed class RaidAudioPlayTests
    {
        int frames, deaf, rewinds, lastSamples;
        AudioSource watched;

        /// <summary>Her karenin sonuna doğru (tuvaller çizilmeden önce, ses güncellemesiyle aynı evrede): açık bir dinleyici var mı ve
        /// izlenen kaynağın çalma konumu geri gitti mi (parça baştan başladıysa gider; parça izlenen süreden uzundur, döngüye varmaz).</summary>
        void Watch()
        {
            frames++;
            if (!Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Any(l => l.enabled)) deaf++;
            if (watched == null) return;
            int at = watched.timeSamples;
            if (at < lastSamples) rewinds++;
            lastSamples = at;
        }

        [UnityTearDown] public IEnumerator Teardown()
        {
            Canvas.willRenderCanvases -= Watch;
            yield return K.UnloadRaid();
            yield return BoardPlayKit.TearDown();
        }

        /// <summary>Yüklü sahnelerdeki bütün döngü kaynakları (kapalı nesneler dahil).</summary>
        static AudioSource[] Loops() =>
            Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(s => s.loop).ToArray();

        /// <summary>Kaynağın düzeyi iki ölçüm arasında değişmeyene dek bekler (geçiş bitti) ve o düzeyi döner.</summary>
        static IEnumerator Settled(AudioSource s, System.Action<float> result)
        {
            float last = -1f;
            for (int i = 0; i < 40; i++)
            {
                yield return BoardPlayKit.WaitSeconds(.25f);
                if (Mathf.Approximately(s.volume, last)) break;
                last = s.volume;
            }
            result(s.volume);
        }

        [UnityTest]
        public IEnumerator Music_SameTrackInRoomAndRaid_Unducked_NoOtherLoop()
        {
            yield return BoardPlayKit.LoadDesk();
            double dsp = AudioSettings.dspTime;
            Assert.IsNotNull(AudioDirector.Instance, "AudioDirector");
            var loops = Loops();
            CollectionAssert.AreEquivalent(new[] { "Music", "Grit" }, loops.Select(s => s.name).ToArray(), "komuta odasının döngü kaynakları");
            var music = loops.First(s => s.name == "Music");
            var grit = loops.First(s => s.name == "Grit");
            var track = music.clip;
            Assert.IsNotNull(track, "komuta odasının müziği");
            Assert.IsTrue(music.isPlaying, "müzik çalıyor");
            Assert.IsNull(music.GetComponent<AudioLowPassFilter>(), "oyunda müzik filtresiz");

            float room = 0f;
            yield return Settled(music, v => room = v);
            if (AudioPrefs.Level(AudioPrefs.Channel.Music) > 0f) Assert.Greater(room, 0f, "komuta odasında müzik duyulur");
            int before = music.timeSamples;

            // Baskın: sahne eklemeli yüklenir, müzik kaynağı DeskGame'de kalır
            var sim = BoardPlayKit.Sim;
            var next = sim.NextLiberationSector(sim.S.Liberation.CurrentRegion);
            Assert.IsNotNull(next, "alınacak sektör yok");
            frames = deaf = rewinds = 0;
            watched = music; lastSamples = before;
            Canvas.willRenderCanvases += Watch;
            var started = BoardPlayKit.Game.StartLiberationRaid(next.Id);
            Assert.IsTrue(started.Ok, started.Msg);
            yield return K.Source();
            Canvas.willRenderCanvases -= Watch;
            Assert.Greater(frames, 0, "kare sayacı hiç çalışmadı");
            Assert.AreEqual(0, deaf, "baskına girerken " + deaf + " karede açık dinleyici yoktu (" + frames + " kare izlendi): müzik o karelerde susar");

            Assert.IsTrue(music != null && music.isPlaying, "baskında müzik sürüyor");
            Assert.AreSame(track, music.clip, "baskında aynı parça sürer");
            // Editörün ses motoru durmuşsa (ses aygıtı değişince olur: "FMOD failed to switch back to normal output") hiçbir kaynak
            // ilerlemez; bu oyunun kusuru değildir. Edit modda AudioSettings.Reset(AudioSettings.GetConfiguration()) motoru yeniden başlatır
            if (AudioSettings.dspTime <= dsp) Assert.Inconclusive("editörün ses saati ilerlemiyor (ses motoru durmuş): çalma konumu ölçülemedi");
            Assert.Greater(music.timeSamples, before, "müzik baştan başlamadı");
            // Yukarıdaki karşılaştırma yalnız son birkaç saniyedeki yeniden başlamayı görür (giriş ~20 sn sürer); her karedeki konum bütününü görür
            Assert.AreEqual(0, rewinds, "baskına girerken müziğin çalma konumu " + rewinds + " kez geri gitti: parça baştan başladı");
            float raid = 0f;
            yield return Settled(music, v => raid = v);
            Assert.AreEqual(room, raid, 1e-4f, "baskında müzik kısılmaz");
            yield return BoardPlayKit.WaitFor(() => grit.volume <= 1e-4f, 10f, "dünyanın uğultusu baskında susmadı");

            var inRaid = Loops();
            CollectionAssert.AreEquivalent(new[] { "Music", "Grit" }, inRaid.Select(s => s.name).ToArray(),
                "baskında başka döngü kaynağı yok (hışırtı, bina sesi, bölge yatağı)");
            var others = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(s => !s.loop && s.isPlaying && s.clip != null && s.clip.length > 20f).Select(s => s.name + ": " + s.clip.name).ToArray();
            CollectionAssert.IsEmpty(others, "baskında uzun süren başka ses çalmıyor");
        }
    }
}
