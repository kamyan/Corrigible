using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>Olay şeridinin yazıları (Ek5-E11, Ek5-V227; metin_karari.md §5), gösterilen dilde.</summary>
    public static class RaidEventText
    {
        public static string Of(RaidEventModel e)
        {
            switch (e.Kind)
            {
                case RaidEventKind.Wake: return e.Count == 1 ? Loc.T("1 MAKİNE UYANDI") : Loc.F("{0} MAKİNE UYANDI", e.Count);
                case RaidEventKind.Wave: return FacilityDefenseRaidText.WaveSlip(e.Wave, e.Count);
                case RaidEventKind.Barricade: return FacilityDefenseRaidText.BarricadeSlip;
                case RaidEventKind.Rejected: return Loc.F("Oda raporu reddedildi: {0} · Enter ile yeniden dene", e.Reason);
                default: return Loc.T("SON TUR");
            }
        }
    }
}
