using System;
using System.Collections.Generic;
using System.Linq;

namespace Corrigible.Core
{
    /// <summary>
    /// Telsiz istasyonları (kayıt 27, 20 Aralık 2026): her baskın odasında üç istasyon vardır ve makineler yalnız onlara ve ekibe saldırır.
    /// Baskının tur sınırı yoktur; üç istasyon da yıkılınca ya da ekibin tamamı düşünce kaybedilir (saldırıda, kaçışta ve savunmada). Kimlik
    /// eski sivil sunucununkidir ("civ"): oda planı ve oda raporu onunla yazılır.
    /// </summary>
    public static partial class Baskin
    {
        /// <summary>Telsiz istasyonunun nesne kimliği (taslakta 'S').</summary>
        public const string StationKind = "civ";

        /// <summary>İstasyonun canı: emirdeki değer, Siper kazanımının savunmadaki eki (<see cref="RaidParams.CivilianHp"/>'ye yazılır),
        /// "kisa" özelliğinde (Eski direkler) 1 eksik; en az 1.</summary>
        static int StationHp(RaidParams p) => StationHp(p.CivilianHp, p.Traits);
        internal static int StationHp(int hp, IEnumerable<string> traits) => Math.Max(1, hp - (traits.Contains("kisa") ? 1 : 0));

        /// <summary>Ayaktaki istasyonlar (y, x sırasıyla).</summary>
        public static List<(int X, int Y, Obj O)> Stations(BState B)
        {
            var o = new List<(int, int, Obj)>();
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) if (CellAt(B, x, y).O is Obj s && s.K == StationKind) o.Add((x, y, s));
            return o;
        }

        static bool StationAt(BState B, int x, int y) => Inb(x, y) && CellAt(B, x, y).O?.K == StationKind;

        /// <summary>İstasyon yıkıldı (her kaynak): güven düşer (<see cref="BState.Collateral"/>); sonuncusuysa baskın kaybedilir.</summary>
        static void StationDown(BState B)
        {
            B.Collateral++;
            int left = Stations(B).Count;
            Say(B, left > 0 ? Loc.F("Telsiz istasyonu yıkıldı: {0} istasyon kaldı.", left) : Loc.T("Son telsiz istasyonu da yıkıldı."), "bad");
            if (left == 0 && B.Phase == "player") Lose(B, Loc.T("Telsiz istasyonlarının hepsi yıkıldı: bağlantı koptu."));
        }
    }
}
