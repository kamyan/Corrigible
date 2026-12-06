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
            return m;
        }
    }
}
