using System;
using UnityEngine;

namespace Corrigible.Game
{
    /// <summary>
    /// Oyuncunun görüntü tercihleri (PlayerPrefs'te kalıcı; <see cref="Audio.AudioPrefs"/> gibi). Kayıt dosyasına girmez. Değer önbelleğe alınmaz: testler ve
    /// araçlar anahtarı doğrudan yedekleyip geri koyabilir.
    /// </summary>
    public static class VideoPrefs
    {
        /// <summary>Baskının tahtası iki kat çözünürlükte çizilir (Ek5-I7b; Ek5-S106 (b)); 1 = açık, anahtar yoksa kapalı.</summary>
        public const string RaidDoubleScaleKey = "corrigible.video.raidDoubleScale";

        public static event Action Changed;

        public static bool RaidDoubleScale
        {
            get => PlayerPrefs.GetInt(RaidDoubleScaleKey, 0) == 1;
            set
            {
                if (value == RaidDoubleScale) return;
                PlayerPrefs.SetInt(RaidDoubleScaleKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }
    }
}
