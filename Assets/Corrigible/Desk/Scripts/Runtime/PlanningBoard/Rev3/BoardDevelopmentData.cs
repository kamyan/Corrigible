namespace Corrigible.Desk
{
    /// <summary>İş emri girdi yuvasının durumu (Rev6 A3 · K4): boş (depodan alınabilir), dolu (fiş oturdu ya da emir başladı), eksik (depoda 0).</summary>
    public enum OrderSlotState { Empty, Filled, Missing }

    /// <summary>
    /// İş emri formunun bir girdi yuvası (Rev6 A3 · K4, <see cref="OrderData.Slots"/>): hammadde türü, büyük harfli adı ve
    /// oturan fişin kimliği. Metinler çevrilmiş gelir; görünüm <c>Loc</c> çağırmaz.
    /// </summary>
    public sealed class OrderSlotData
    {
        public string Kind, KindLabel;
        /// <summary>Yuvaya oturan fiş ("chip:metal:0"); fiş yoksa (boş, eksik ya da başlamış emir) null.</summary>
        public string ChipId;
        public OrderSlotState State;
        /// <summary>Başlamış emir: girdi ödendi, fiş yok.</summary>
        public bool Paid;
    }

    /// <summary>
    /// KARAKTER GELİŞTİRME yuvasının verisi (<see cref="BoardSnapshot.Development"/>): başlık, bugünkü değer ("HAR 2") ve gelişimden sonraki sayı,
    /// tamamlanan ve gereken kapanış (<see cref="Done"/> / <see cref="Need"/>), el notu. Boş yuvada <see cref="PersonId"/>, değerler ve not null,
    /// <see cref="EmptyHint"/> dolu. Metinler çevrilmiş gelir.
    /// </summary>
    public sealed class DevelopmentData
    {
        public string Job, Title, PersonId, ValueFrom, ValueTo, Note, EmptyHint;
        public int Done, Need;
    }
}
