using System;
using UnityEngine;

namespace Corrigible.Game.Audio
{
    /// <summary>
    /// Oyunun sesleri ve karışım ayarları. Çoğu klip kodla üretilmiş yer tutucudur; gerçek seslerle değiştirmek için klipleri
    /// buradan değiştirmek yeterli (müzik ve uğultu döngüye uygun olmalı).
    /// </summary>
    [CreateAssetMenu(menuName = "Corrigible/Sound Bank", fileName = "SoundBank")]
    public sealed class SoundBank : ScriptableObject
    {
        [Header("Müzik (döngüler)")]
        [Tooltip("Komuta odasında ve baskında çalan parça: olduğu gibi çalar, baskında kısılmaz.")] public AudioClip gameMusic;
        [Tooltip("Menüde (kapının dışı) müziğin yerine duvarın ardından çalar.")] public AudioClip drone;
        [Tooltip("Dünyanın uğultusu ve paraziti: menüde ve odada duvarın ardından; baskında susar.")] public AudioClip grit;

        [Header("Harekât")]
        [Tooltip("Bir bölge tamamen geri alındı.")] public AudioClip alarm;

        [Header("Ses olayları")]
        [Tooltip("Tek seferlik ses olayları (Cue).")]
        public CueClip[] cues = Array.Empty<CueClip>();

        [Header("Karışım")]
        [Tooltip("Oda ve baskın müziğinin düzeyi (gameMusic).")]
        [Range(0, 1)] public float gameMusicVolume = 0.25f;
        [Tooltip("Menüdeki drone'un düzeyi; dünyanın uğultusu da bununla çarpılır.")]
        [Range(0, 1)] public float musicVolume = 0.55f;
        [Range(0, 1)] public float sfxVolume = 0.8f;
        [Range(0, 1)] public float gritVolume = 0.35f;
        [Tooltip("Menüdeki drone'a ve dünyanın uğultusuna uygulanan alçak geçiren filtre (Hz): sığınağın duvarlarının ardından duyulur.")]
        public float pausedCutoff = 900f;

        [Header("Telsiz")]
        [Tooltip("Baskında saha sesleri (adım, atış, patlama, bölge olayları) telsizin dar bandından duyulur.")]
        public bool fieldThroughRadio = true;
        [Tooltip("Telsiz bandının alt sınırı (Hz).")] public float radioLowCut = 450f;
        [Tooltip("Telsiz bandının üst sınırı (Hz).")] public float radioHighCut = 3000f;

        [Tooltip("Baskında telsiz kutusunda bir satır belirince bunlardan rastgele biri çalar (Assets/RadioSounds).")]
        public AudioClip[] raidVoices = Array.Empty<AudioClip>();
        [Range(0, 1)] public float raidVoiceVolume = 0.5f;

        public CueClip Cue(Cue cue)
        {
            foreach (var c in cues) if (c.cue == cue) return c;
            return default;
        }

    }

    [Serializable]
    public struct CueClip
    {
        public Cue cue;
        public AudioClip clip;
        [Range(0, 1)] public float volume;
        [Tooltip("Perde rastgele bu kadar oynar (tekrar eden seslerde makine tekdüzeliğini kırar).")]
        [Range(0, 0.2f)] public float pitchJitter;
    }
}
