using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Game.Raid;
using UnityEngine;

namespace Corrigible.Game.Audio
{
    /// <summary>
    /// Oyunun sesi. Simülasyonu yalnızca okur, hiçbir karar vermez; rastgelelik UnityEngine.Random'dan gelir, simülasyon
    /// RNG'sine dokunmaz. Görünümler tek seferlik sesleri <see cref="Sfx"/> üzerinden çalar.
    /// <list type="bullet">
    /// <item>Müzik: komuta odasında ve baskında aynı parça (<see cref="SoundBank.gameMusic"/>) olduğu gibi çalar, baskında
    /// kısılmaz; baskın sahnesi odanın üstüne yüklendiği için parça kesilmeden sürer. Harekât bitince kısılır. Dünyanın uğultusu
    /// (grit) odada duvarın ardından (alçak geçiren filtre) duyulur, baskında susar.</item>
    /// <item>Bölge tamamen geri alınınca alarm; harekât bitince kapanış ezgisi.</item>
    /// <item>Baskında sürekli arka plan sesi yoktur (24 Aralık 2026: telsiz hışırtısı, bina uğultusu ve bölgelerin ortam yatakları
    /// kalktı): yalnız müzik ve olay sesleri duyulur. Saha sahayı görmez, telsizden duyar: baskın sesleri (Raid*) ve bölge
    /// olaylarının sesleri (Ev*) telsizin dar bandından geçer (<see cref="SoundBank.fieldThroughRadio"/>).</item>
    /// <item>Menü sahnesinde (kapının dışı, <c>game</c> boş) müziğin yerine drone duvarın ardından çalar, yanında dünyanın
    /// uğultusu; tek seferlik sesler aynı.</item>
    /// </list>
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        public static AudioDirector Instance { get; private set; }

        [SerializeField] GameController game;
        [SerializeField] SoundBank bank;
        [Tooltip("Müziğin ve uğultunun hedefe yaklaşma hızı (birim/saniye).")]
        [SerializeField, Min(0.05f)] float fadeSpeed = 0.35f;

        public SoundBank Bank => bank;

        /// <summary>Sürekli çalan iki kaynak: müzik (menüde drone) ve dünyanın uğultusu. Başka döngü yok.</summary>
        AudioSource music, grit;
        /// <summary>Telsiz konuşmasının tek kaynağı: yeni satır süren konuşmayı keser.</summary>
        AudioSource radio;
        int lastVoice = -1;
        readonly List<AudioSource> voices = new List<AudioSource>();
        readonly Dictionary<AudioSource, (AudioHighPassFilter Low, AudioLowPassFilter High)> radioBand = new Dictionary<AudioSource, (AudioHighPassFilter, AudioLowPassFilter)>();
        bool ended;

        void Awake()
        {
            Instance = this;
            // Oyunda oda ve baskın müziği olduğu gibi çalar; menüde (oyun yok) drone duvarın ardından duyulur
            music = Looping("Music", game != null ? bank.gameMusic : bank.drone);
            if (game == null) BehindTheWall(music);
            grit = BehindTheWall(Looping("Grit", bank.grit));
            foreach (var s in new[] { music, grit })
                if (s.clip != null) s.Play();
            radio = NewSource("Radio voice");
            for (int i = 0; i < 10; i++) voices.Add(RadioBand(NewSource("Sfx " + i)));
        }

        /// <summary>Döngüyle çalan kaynak; sessiz başlar.</summary>
        AudioSource Looping(string name, AudioClip clip)
        {
            var s = NewSource(name);
            s.clip = clip; s.loop = true; s.volume = 0;
            return s;
        }

        /// <summary>Kaynağı sığınağın duvarının ardına koyar (alçak geçiren filtre).</summary>
        AudioSource BehindTheWall(AudioSource s)
        {
            s.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = bank.pausedCutoff;
            return s;
        }

        /// <summary>Kaynağa telsiz bandını (alçak ve yüksek kesim) ekler; kapalı başlar.</summary>
        AudioSource RadioBand(AudioSource s)
        {
            var low = s.gameObject.AddComponent<AudioHighPassFilter>();
            var high = s.gameObject.AddComponent<AudioLowPassFilter>();
            low.cutoffFrequency = bank.radioLowCut;
            high.cutoffFrequency = bank.radioHighCut;
            radioBand[s] = (low, high);
            SetRadioBand(s, false);
            return s;
        }

        void SetRadioBand(AudioSource s, bool on)
        {
            if (!radioBand.TryGetValue(s, out var f)) return;
            f.Low.enabled = f.High.enabled = on;
        }

        /// <summary>Sahadan gelen ses: baskın tahtasının olayları (adım, atış, hasar, patlama, uyanma) ve bölge olayları.</summary>
        static bool FromField(Cue cue) => cue >= Cue.RaidStep && cue <= Cue.RaidSpawn || cue >= Cue.EvCo2Burst && cue <= Cue.EvOilSlide;

        AudioSource NewSource(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = 0;
            return s;
        }

        void Start()
        {
            if (game == null) return;   // menü sahnesi: oyun yok
            game.EventsRaised += OnEvents;
            game.NewGameStarted += Rebase;
            game.GameLoaded += Rebase;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (game == null) return;
            game.EventsRaised -= OnEvents;
            game.NewGameStarted -= Rebase;
            game.GameLoaded -= Rebase;
        }

        void Rebase() => ended = game != null && game.Sim?.S.Ending != null;

        // ------------------------------------------------------------------ çalma
        public void PlayCue(Cue cue, float volume = 1f, float pan = 0f, float pitch = 1f)
        {
            var c = bank.Cue(cue);
            if (c.clip == null) return;
            var s = voices.FirstOrDefault(v => !v.isPlaying) ?? voices.OrderBy(v => v.time / Mathf.Max(0.01f, v.clip != null ? v.clip.length : 1)).Last();
            s.clip = c.clip;
            SetRadioBand(s, bank.fieldThroughRadio && RaidLauncher.IsRaidLoaded && FromField(cue));
            s.volume = c.volume * volume * bank.sfxVolume * Fx;
            s.panStereo = pan;
            s.pitch = pitch * (1 + Random.Range(-c.pitchJitter, c.pitchJitter));
            s.Play();
        }

        /// <summary>Telsiz konuşmalarından rastgele biri; aynısı art arda gelmez, süren konuşma kesilir. Klip zaten telsizden: bant süzgeci yok.</summary>
        public void PlayRadioVoice()
        {
            var clips = bank.raidVoices;
            if (clips == null || clips.Length == 0 || radio == null) return;
            int i = Random.Range(0, clips.Length);
            if (i == lastVoice && clips.Length > 1) i = (i + Random.Range(1, clips.Length)) % clips.Length;
            lastVoice = i;
            if (clips[i] == null) return;
            radio.Stop();
            radio.clip = clips[i];
            radio.volume = bank.raidVoiceVolume * bank.sfxVolume * Fx;
            radio.Play();
        }

        void Play(AudioClip clip, float volume)
        {
            if (clip == null) return;
            var s = voices.FirstOrDefault(v => !v.isPlaying) ?? voices[0];
            s.clip = clip; s.volume = volume * bank.sfxVolume * Fx; s.panStereo = 0; s.pitch = 1;
            SetRadioBand(s, false);
            s.Play();
        }

        // Oyuncu ayarları (Ayarlar penceresi): genel düzey ve sessiz mod dinleyiciye, kanallar kaynaklara
        static float Fx => AudioPrefs.Level(AudioPrefs.Channel.Effects);
        static float MusicLevel => AudioPrefs.Level(AudioPrefs.Channel.Music);
        static float AmbienceLevel => AudioPrefs.Level(AudioPrefs.Channel.Ambience);

        // ------------------------------------------------------------------ müzik
        void Update()
        {
            AudioListener.volume = AudioPrefs.Muted ? 0 : AudioPrefs.Level(AudioPrefs.Channel.Master);
            if (music == null || grit == null) return;   // betikler oyun sırasında yeniden derlendiyse
            float musicTarget = 0, gritTarget = 0;
            if (game == null)
            {
                // Menü sahnesi (kapının dışı): drone duvarın ardından, dünyanın uğultusu merdivenden
                musicTarget = bank.musicVolume;
                gritTarget = bank.gritVolume * 0.5f * bank.musicVolume;
            }
            else if (game.Sim != null)
            {
                // Oda ve baskın: aynı parça, baskında kısılmaz. Dünyanın uğultusu baskında susar (sürekli arka plan sesi yok)
                musicTarget = (ended ? 0.4f : 1f) * bank.gameMusicVolume;
                gritTarget = ended || RaidLauncher.IsRaidLoaded ? 0 : bank.gritVolume * 0.5f * bank.musicVolume;
            }
            // Uzun kare (sahne etkinleşmesi 0,6–0,8 sn sürebilir) açılışı tek adımda bitirmesin: adım kare başına en çok 0,05 sn sayılır
            float step = fadeSpeed * Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            music.volume = Mathf.MoveTowards(music.volume, musicTarget * MusicLevel, step);
            grit.volume = Mathf.MoveTowards(grit.volume, gritTarget * AmbienceLevel, step);
        }

        // ------------------------------------------------------------------ olaylar
        void OnEvents(List<SimEvent> events)
        {
            foreach (var e in events)
            {
                if (e.Type == SimEventType.RegionLiberated) Play(bank.alarm, 0.5f);
                else if (e.Type == SimEventType.Counterattack) Play(bank.alarm, 0.9f);
                else if (e.Type == SimEventType.End) { ended = true; PlayCue(Cue.EndErase); }
            }
        }
    }
}
