using System;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Baskına giriş geçişi oynuyor mu (Docs/UI_Rev6/SonSalter_BaskinGecisi, §7). <see cref="RaidLauncher"/> sahnenin etkinleşmesinden hemen önce
    /// açar (Baskin'in Awake/Start'ı açık görür), geçiş ya da başlatıcı bitince kapatır. Açıkken baskın girdi almaz (kaynak, HUD, tahtanın
    /// üzerine gelme), açılış sesi ikinci kez çalmaz ve kök tuvaller <see cref="HudAlpha"/> ile görünür (<see cref="RaidIntroCanvases"/>).
    /// Baskin tek başına ya da geçişsiz açılınca kapalıdır: HUD ilk kareden görünür.
    /// </summary>
    public static class RaidIntro
    {
        public static bool Playing { get; private set; }

        /// <summary>Kök tuvallerin saydamlığı (geçiş sürerken 0'dan 1'e çıkar; kapalıyken her zaman 1).</summary>
        public static float HudAlpha => Playing ? hudAlpha : 1;

        static float hudAlpha = 1;

        /// <summary>Geçiş bitti (girdi açıldı).</summary>
        public static event Action Ended;

        public static void Begin()
        {
            Playing = true;
            hudAlpha = 0;
        }

        public static void SetHud(float alpha) => hudAlpha = Mathf.Clamp01(alpha);

        public static void End()
        {
            if (!Playing) return;
            Playing = false;
            hudAlpha = 1;
            Ended?.Invoke();
        }

        // Play kipine her girişte temiz başlar (alan yeniden yüklenmese de)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Playing = false;
            hudAlpha = 1;
            Ended = null;
        }
    }
}
