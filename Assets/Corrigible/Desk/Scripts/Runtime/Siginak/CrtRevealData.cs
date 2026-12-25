namespace Corrigible.Desk
{
    /// <summary>
    /// Baskına giriş geçişinin (SonSalter_BaskinGecisi) metinleri ve tahtası; köprü baskın açılınca bir kez doldurur. Metinler gösterilecek hâlde.
    /// </summary>
    public sealed class CrtRevealData
    {
        public CrtBoardData Board = new CrtBoardData();

        /// <summary>Künyeler (eski katmanın Channel, Code, Footer yazılarının yerinde).</summary>
        public string Channel, Code, Footer;

        /// <summary>Raporun başlığı (“ALFA   /   GELEN”) ve kesmeden sonraki başlık (“SIĞINAK 07   /   YEREL”).</summary>
        public string Incoming, Local;

        /// <summary>Kesmeden sonraki büyük iki satır (TAKTİK, SİMÜLASYON) ve alt satır.</summary>
        public string TitleTop, TitleBottom, Sub;

        /// <summary>Telsiz raporunun satırları: açılış; her makine türü ayrı satırda (ya da "Makine yok."); her istasyon ayrı satırda; görevin
        /// hedefi ("Kasa içeride.", "Sunucu içeride.").</summary>
        public string[] Lines = new string[0];

        /// <summary>Satırların sayfası (<see cref="CrtRevealSchedule"/>): 0 açılış (kalır), 1 robotlar, 2 istasyonlar, 3 hedef.</summary>
        public int[] Pages = new int[0];

        /// <summary>Satırların zamanı (<see cref="CrtRevealSchedule.For"/>); boşsa <see cref="Lines"/> ve <see cref="Pages"/>'ten kurulur.</summary>
        public CrtRevealSchedule Schedule;
    }
}
