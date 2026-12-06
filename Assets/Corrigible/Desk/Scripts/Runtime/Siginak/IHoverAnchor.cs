using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>Etiketin nesneye göre hangi yanda durduğu (Rev6 menüsü: M2 kartın solunda, MS kolun sağında).</summary>
    public enum HoverSide
    {
        Left,
        Right
    }

    /// <summary>
    /// Üzerine gelme etiketini imleç yerine nesnenin yanına, boş duvara koyan kaynak (Rev6 Aşama 2 · M2/MS): kâğıt dünya
    /// çapasından 26 px uzakta durur, işaretçi ucu nesneye bakar, hiçbir cihazı örtmez. İkinci satır daha küçük ve soluktur
    /// (MS: "vazgeç: başka yere bas"). Çapa yoksa etiket eski yoluyla imleci izler.
    /// </summary>
    public interface IHoverAnchor
    {
        /// <summary>Etiketin bağlandığı dünya noktası (yoksa null: imleç yolu).</summary>
        Transform TagAnchor { get; }

        HoverSide TagSide { get; }

        /// <summary>Gösterilecek ikinci satır (çevrilmiş; yoksa null).</summary>
        string Line2 { get; }
    }
}
