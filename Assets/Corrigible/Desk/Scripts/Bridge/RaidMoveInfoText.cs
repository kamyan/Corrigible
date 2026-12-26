using System;
using Corrigible.Core;
using Corrigible.Desk;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Kişi kartı satırlarının hamle penceresi verisi (25 Aralık 2026, <see cref="RaidMovePopupView"/>): hamlenin kimliği, adı ve iki kısa etkisi.
    /// Tesis hamlelerinin ve ekipmanın satırları kurulu hamlenin alt satırlarıyla aynıdır (<see cref="FacilityMoveText.Effects"/>); kit
    /// yeteneklerininki daha açık yazılır (<see cref="AbilityLines"/>). Saf: durum değiştirmez.
    /// </summary>
    public static class RaidMoveInfoText
    {
        /// <summary>Çık satırının kimliği (Core'da hamle değil, komut).</summary>
        public const string Exit = "cik";

        /// <summary>Katar'daki AYIR satırı (kapalı; canlandırması yok).</summary>
        public static RaidCardRow TagDetach(RaidCardRow row) => Tag(row, "ayir", row?.Text, new[] { Loc.T("Vagonu bağlantısından ayırır"), Loc.T("bu baskında kullanılmaz") });

        /// <summary>Satıra hamlesini yazar; <paramref name="row"/> null ise null.</summary>
        public static RaidCardRow Tag(RaidCardRow row, string move, string title, string[] lines)
        {
            if (row == null) return null;
            row.Move = move; row.MoveTitle = title; row.MoveLines = lines ?? Array.Empty<string>();
            return row;
        }

        public static RaidCardRow TagExit(RaidCardRow row) => Tag(row, Exit, Loc.T("Çık"), new[] { Loc.T("Kapıdan dışarı çıkar"), Loc.T("adım harcamaz") });

        /// <summary>Kit yeteneğinin satırı; sınırlı yetenekte pencerenin başlığı kalan hakkı da söyler (kutuda yalnız menzil yazar).</summary>
        /// <param name="loot">İkmal görevi: odada vurulacak hedef dolap yoktur.</param>
        public static RaidCardRow TagAbility(RaidCardRow row, Baskin.Unit u, string ability, bool loot) => 
            Tag(row, ability, ability is "dinamit" or "duman" ? Loc.F("{0} · {1} hak", row?.Text, Math.Max(0, u?.Charges ?? 0)) : row?.Text, AbilityLines(u, ability, loot));

        /// <summary>Pusunun canlandırması kişinin kitiyle (<see cref="AmbushClip"/>).</summary>
        public static RaidCardRow TagMove(RaidCardRow row, Baskin.BState B, Baskin.Unit u, string kind)
        {
            Tag(row, kind, row?.Text, FacilityMoveText.Effects(B, u, kind).Texts);
            if (row != null && kind == Baskin.ActAmbush && Baskin.AmbushKit(u) is string kit) row.MoveClip = AmbushClip(kit);
            return row;
        }

        /// <summary>Kitin pusuda tetiklenişinin canlandırması.</summary>
        public static string AmbushClip(string kit) => Baskin.ActAmbush + "_" + kit;

        /// <summary>Ekipman satırı: kurulu eylem, kurulu değilse satırın ilk eylemi (örme setinde tel).</summary>
        public static RaidCardRow TagGear(RaidCardRow row, Baskin.BState B, Baskin.Unit u, string armedKind)
        {
            if (row == null) return null;
            var options = FacilityGearText.GearOptions(B, u);
            string kind = armedKind ?? (options.Count > 0 ? options[0].Kind : null);
            return kind == null ? row : Tag(row, kind, FacilityGearText.Name(kind), FacilityGearText.Effects(B, u, kind).Texts);
        }

        /// <summary>Kit yeteneğinin penceredeki iki satırı.</summary>
        static string[] AbilityLines(Baskin.Unit u, string ability, bool loot)
        {
            switch (ability)
            {
                case Baskin.CrateAbility: return new[] { Loc.T("Kasadaki yükü alır"), Loc.T("Alınca kaçış başlar") };
                case "sabotaj": return new[] { Loc.T("Bitişiğe vurur, makineyi iter"), loot ? Loc.F("Makineye −{0} can", Math.Max(1, u?.Power ?? 1)) : Loc.F("Hedef dolaba −2, makineye −{0}", Math.Max(1, u?.Power ?? 1)) };
                case "emp": return new[] { Loc.T("Uzaktaki kareye vurur · −1 can"), Loc.T("Çevresindekileri iter") };
                case "kanca": return new[] { Loc.T("Hattaki ilk makineyi yanına çeker"), Loc.T("Çektiği makineye −1 can") };
                default: return AbilityEffects(u, ability);
            }
        }

        /// <summary>Kurulu kit yeteneğinin iki kısa etkisi (<see cref="RaidViewModel.Effects"/>).</summary>
        public static string[] AbilityEffects(Baskin.Unit u, string ability)
        {
            switch (ability)
            {
                case null: return Array.Empty<string>();
                case Baskin.CrateAbility: return new[] { Loc.T("Kasadan ikmal al"), Loc.T("kaçış başlar") };
                case "sabotaj":
                    int hit = Math.Max(1, u?.Power ?? 1);
                    return new[] { Loc.T("Dolaba vur · −2 can"), hit == 1 ? Loc.T("Robota vur · −1 can") : Loc.F("Robota vur · −{0} can", hit) };
                case "emp": return new[] { Loc.T("−1 hedef"), Loc.T("itme") };
                case "dinamit": return new[] { Loc.T("Duvarı yık"), Loc.T("Robota vur · −1 can") };
                case "duman": return new[] { Loc.T("Nişanlı ateşi keser"), Loc.T("bu tur") };
                default: return new[] { Loc.T("Robota vur · −1 can"), Loc.T("çeker") };
            }
        }
    }
}
