namespace Corrigible.Desk
{
    /// <summary>CRT ekranının hâli (K5 notu › durumlar): bekleniyor · kuruluyor · yayın açık · kesildi · devre dışı (ekip yaralı).</summary>
    public enum CrtState { Waiting, Establishing, Live, Cut, Disabled }

    /// <summary>CRT'deki bekleme ekranı (K5a). Metinler gösterilecek hâlde; fosfor tek renk, durum biçimle ayrılır.</summary>
    public sealed class CrtScreenData
    {
        public CrtState State;
        public string Channel, Title, Sub, TeamLine, FrontLine, Hint;
        /// <summary>Ekip satırı ters video (fosfor zemin, koyu yazı): yaralı ekip.</summary>
        public bool TeamInverse;
    }

    /// <summary>Baskın geçiş karesi (K5b) metinleri.</summary>
    public sealed class CrtTransitionData
    {
        public string Channel, Code, Title, Sync, Target, Camera, Footer, CutTitle, CutSub;
        /// <summary>Giriş geçişinin (SonSalter_BaskinGecisi) sağ üst künyesi (“VERITY   /   V.001”), raporun başlığı (“ALFA   /   GELEN”), kesmeden
        /// sonraki başlık (“SIĞINAK 07   /   YEREL”), büyük iki satır ve alt satır.</summary>
        public string RevealCode, RevealIncoming, RevealLocal, RevealTitleTop, RevealTitleBottom, RevealSub;
    }
}
