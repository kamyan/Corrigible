namespace Corrigible.Desk
{
    /// <summary>İş emri girdi yuvasının durumu (Rev6 A3 · K4): boş (depodan alınabilir), dolu (fiş oturdu ya da emir başladı), eksik (depoda 0).</summary>
    public enum OrderSlotState { Empty, Filled, Missing }

    /// <summary>
    /// İş emri formunun bir girdi yuvası (Rev6 A3 · K4, <see cref="OrderData.Slots"/>): hammadde türü, büyük harfli adı, el yazısı ipucu
    /// ("depodan", "depoda 0", "ödendi") ve oturan fişin kimliği. Metinler çevrilmiş gelir; görünüm <c>Loc</c> çağırmaz.
    /// </summary>
    public sealed class OrderSlotData
    {
        public string Kind, KindLabel, Hint;
        /// <summary>Yuvaya oturan fiş ("chip:metal:0"); fiş yoksa (boş, eksik ya da başlamış emir) null.</summary>
        public string ChipId;
        public OrderSlotState State;
        /// <summary>Başlamış emir: girdi ödendi, fiş yok.</summary>
        public bool Paid;
    }

    /// <summary>
    /// KARAKTER GELİŞTİRME yuvasının verisi (Rev6 S25, K4; <see cref="BoardSnapshot.Development"/>): başlık, değer önce → sonra, VARDİYA
    /// sayacı (<see cref="Done"/> / <see cref="Need"/>), kalan kapanış ve el notu. Boş yuvada <see cref="PersonId"/> null ve
    /// <see cref="EmptyHint"/> dolu. Metinler çevrilmiş gelir.
    /// </summary>
    public sealed class DevelopmentData
    {
        public string Job, Title, Sub, PersonId, Who, ValueFrom, ValueTo, ShiftWord, Remain, Note, EmptyHint;
        public int Done, Need;
    }
}
