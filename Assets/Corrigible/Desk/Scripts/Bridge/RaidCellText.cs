using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Kareyle ilgili kısa HUD metinleri. <see cref="Hits"/>: kare adına Türkçe yönelme eki (Ek5-E0, Ek5-V25): "E4’e", "G2’ye", "A6’ya" vurur. Eki kare adının son rakamının okunuşu belirler:
    /// bir, üç, dört, beş, sekiz → ’e; iki, yedi → ’ye; altı → ’ya. Çeviri tablosunda üç ayrı biçim durur; İngilizcede üçü de "hits E4".
    /// Saf ve durumsuz; kare adını <see cref="FacilityRaidText.Cell"/> verir. Metin kararı:
    /// Docs/UI_Rev6/uygulama_ek5/raporlar/E/metin_karari.md.
    /// </summary>
    public static class RaidCellText
    {
        /// <summary>Kare sayısı: "3 kare" / "3 tiles", "1 kare" / "1 tile".</summary>
        public static string Tiles(int count) => count == 1 ? Loc.T("1 kare") : Loc.F("{0} kare", count);

        /// <summary>Gidilen kare (telsizin emri): "G6’ya", "C2’ye", "D8’e"; İngilizcede yalnız kare adı.</summary>
        public static string To(string cell)
        {
            switch (string.IsNullOrEmpty(cell) ? '\0' : cell[cell.Length - 1])
            {
                case '2':
                case '7': return Loc.F("{0}’ye", cell);
                case '6': return Loc.F("{0}’ya", cell);
                default: return Loc.F("{0}’e", cell);
            }
        }

        /// <summary>Makinenin vuracağı kare: "E4’e vurur" / "hits E4".</summary>
        public static string Hits(string cell)
        {
            switch (string.IsNullOrEmpty(cell) ? '\0' : cell[cell.Length - 1])
            {
                case '2':
                case '7': return Loc.F("{0}’ye vurur", cell);
                case '6': return Loc.F("{0}’ya vurur", cell);
                default: return Loc.F("{0}’e vurur", cell);
            }
        }
    }
}
