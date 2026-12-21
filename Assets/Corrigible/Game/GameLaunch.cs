using UnityEngine;

namespace Corrigible.Game
{
    /// <summary>
    /// Menü sahnesinden (sahanlık) oyun sahnesine taşınan niyet: yeni harekât ya da kayıttan devam. Menü kart saate basılırken
    /// yazar, DeskGame açılışta bir kez okur (<see cref="Take"/>). DeskGame doğrudan açıldıysa (editör, testler, görüntü seti)
    /// niyet yoktur ve bugünkü açılış (emir belgesi, BAŞLA, KAYITTAN DEVAM) çalışır.
    /// </summary>
    public static class GameLaunch
    {
        public enum Mode { None, NewCampaign, Continue }

        public const string EntranceScene = "Giris", DeskScene = "DeskGame";

        public static Mode Pending { get; set; }

        /// <summary>
        /// Menünün YENİ HAREKÂT seçimi (21 Aralık 2026, Docs/OGRETICI-TASARIMI.md Ö-K4): rehberli mi. Menü yazar, DeskGame harekâtı kurarken okur
        /// (<see cref="ResolveGuided"/>); <see cref="Take"/> varsayılana (rehberli) döndürür.
        /// </summary>
        public static bool Guided { get; set; } = true;

        /// <summary>
        /// Menüsüz (doğrudan) açılışın varsayılanı: bu PlayerPrefs anahtarı 1 ise doğrudan açılan DeskGame rehbersiz kurulur (editör, testler,
        /// görüntü seti). Eski kartlı rehberin "bitti" anahtarıdır; oyuncu hep menüden gelir, ona işlemez.
        /// </summary>
        public const string DirectUnguidedKey = "Corrigible.PlanningTutorialDone";

        /// <summary>Kurulacak harekât rehberli mi: menüden gelindiyse menünün seçimi, doğrudan açılışta <see cref="DirectUnguidedKey"/>.</summary>
        public static bool ResolveGuided() => Pending == Mode.None ? PlayerPrefs.GetInt(DirectUnguidedKey, 0) != 1 : Guided;

        /// <summary>
        /// Menüde kartın saate basıldığı an (Time.unscaledTime; Rev6 M3): DeskGame'in kayıttan devam açılışı masa lambasını bu
        /// andan <c>motion.entrance.m3.deskLampAtS</c> sonra yakar. Menüsüz açılışta null.
        /// </summary>
        public static float? StampedAt { get; set; }

        /// <summary>Damga anını okur ve sıfırlar.</summary>
        public static float? TakeStampedAt()
        {
            var t = StampedAt;
            StampedAt = null;
            return t;
        }

        /// <summary>Niyeti okur ve sıfırlar.</summary>
        public static Mode Take()
        {
            var m = Pending;
            Pending = Mode.None;
            Guided = true;
            return m;
        }
    }
}
