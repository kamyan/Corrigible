using System;
using Corrigible.Core;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Karo giydirmenin komşu maskesi (BASKIN-MEKANLARI Katman 3–4). Tahta (<see cref="RaidBoard3D"/>) ve editördeki kit önizlemesi
    /// aynı hesabı kullanır; böylece ikisi ayrışmaz. Bitler aynı türden 4 komşu içindir: N = 1 (y − 1, dünya +Z), E = 2 (x + 1,
    /// +X), S = 4 (y + 1, −Z), W = 8 (x − 1, −X). Tahta dışı "floor" sayılır. Yalnız okur; durumu değiştirmez.
    /// </summary>
    public static class RaidTileMask
    {
        public const int N = 1, E = 2, S = 4, W = 8, All = N | E | S | W;
        /// <summary>Kayar rafın rayı: yok, kuzey–güney (el çarkı batı yüzünde), doğu–batı (el çarkı güney yüzünde).</summary>
        public const int AxisNone = 0, AxisNS = 1, AxisEW = 2;
        /// <summary>Çift: yok, batı karesi (iki karelik istif burada çizilir), doğu karesi (gövdesi gizli).</summary>
        public const int PairNone = 0, PairWest = 1, PairEast = 2;
        /// <summary>Kenarlar maske sırasıyla (N, E, S, W): kare kayması ve bit.</summary>
        public static readonly (int dx, int dy, int bit)[] Sides = { (0, -1, N), (1, 0, E), (0, 1, S), (-1, 0, W) };

        /// <summary>Karonun türü; tahta dışı ya da boş tür "floor".</summary>
        public static string KindAt(Func<int, int, string> kind, int x, int y)
            => x < 0 || y < 0 || x >= Baskin.N || y >= Baskin.N ? "floor" : kind(x, y) ?? "floor";

        /// <summary>Aynı türden 4 komşunun maskesi (N/E/S/W bitleri).</summary>
        public static int Mask(Func<int, int, string> kind, int x, int y)
        {
            string self = KindAt(kind, x, y);
            int mask = 0;
            foreach (var (dx, dy, bit) in Sides)
                if (KindAt(kind, x + dx, y + dy) == self) mask |= bit;
            return mask;
        }

        /// <summary>Ayrık duvar: 8 komşusunun hiçbiri duvar değil (salonda kolon gibi okunur).</summary>
        public static bool Isolated(Func<int, int, string> kind, int x, int y)
        {
            if (KindAt(kind, x, y) != "wall") return false;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if ((dx != 0 || dy != 0) && KindAt(kind, x + dx, y + dy) == "wall") return false;
            return true;
        }

        /// <summary>
        /// Kayar rafın ray yönü komşu raf karelerinden (geçit karesi de raftır): doğu ya da batı komşusu rafsa doğu–batı, kuzey ya da
        /// güney komşusu rafsa kuzey–güney; komşu raf yoksa <paramref name="fallback"/> (ör. olayın rayından).
        /// </summary>
        public static int ShelfAxis(Func<int, int, bool> shelf, int x, int y, int fallback = AxisNS)
        {
            bool On(int cx, int cy) => cx >= 0 && cy >= 0 && cx < Baskin.N && cy < Baskin.N && shelf(cx, cy);
            if (On(x - 1, y) || On(x + 1, y)) return AxisEW;
            if (On(x, y - 1) || On(x, y + 1)) return AxisNS;
            return fallback;
        }

        /// <summary>Bir karonun giydirmesi: maske, ayrık blok ve raf yönü (<see cref="RaidTileSkin.Apply"/>'ın girdisi).</summary>
        public readonly struct Dress
        {
            public readonly int Mask;
            public readonly bool Isolated;
            public readonly int ShelfAxis;
            /// <summary>Ek 4 · E5 B4 (S45): x yönündeki sabit duvar dizisinde çift (<see cref="PairNone"/>, <see cref="PairWest"/>,
            /// <see cref="PairEast"/>); kitin iki karelik istifi (<see cref="RaidRoomKit.pairModel"/>) varsa kullanılır.</summary>
            public readonly int Pair;
            /// <summary>Duvar hasarı (SonSalter_DuvarHasari §2): <see cref="RaidRoomKit.Intact"/> ya da <see cref="RaidRoomKit.Damaged"/> (Core'un
            /// <see cref="Baskin.Cell.WallHits"/>'i 0'dan büyük). Hasarlı duvarın maskesi 0 ve çifti yok: köprü ve iki karelik istif yalnız sağlam
            /// duvarlar arasında.</summary>
            public readonly int State;
            public Dress(int mask, bool isolated, int shelfAxis, int pair = PairNone, int state = 0)
            { Mask = mask; Isolated = isolated; ShelfAxis = shelfAxis; Pair = pair; State = state; }
            public override string ToString() => $"mask {Mask} isolated {Isolated} shelf {ShelfAxis} pair {Pair} state {State}";
        }

        /// <summary>
        /// Duvarın türü (SonSalter_DuvarHasari §2 "türü baskın kurulurken seçilir, sonra değişmez"): ayrık blok mu ve x yönündeki çifti. Yıkılan
        /// duvar (<paramref name="rubble"/>, Core'un <see cref="Baskin.BState.Rubble"/>'ı) duvar sayılır: komşusu yıkılıp tek kalan blok ayrık bloğa,
        /// çifti yıkılan istif başka çifte dönmez. Raf duvarı çifte girmez, ayrıklıkta duvardır (<see cref="For(Baskin.BState,int,int)"/>).
        /// </summary>
        public static (bool Isolated, int Pair) SetupType(Func<int, int, string> kind, Func<int, int, bool> shelf, Func<int, int, bool> rubble, int x, int y)
        {
            bool In(int cx, int cy) => cx >= 0 && cy >= 0 && cx < Baskin.N && cy < Baskin.N;
            string Setup(int cx, int cy)
            {
                string k = KindAt(kind, cx, cy);
                return k != "wall" && rubble != null && In(cx, cy) && rubble(cx, cy) ? "wall" : k;
            }
            string Fixed(int cx, int cy) { string k = Setup(cx, cy); return k == "wall" && shelf != null && In(cx, cy) && shelf(cx, cy) ? "shelf" : k; }
            return (Isolated(Setup, x, y), Pair(Fixed, x, y));
        }

        /// <summary>Durumdan duvarın türü (<see cref="SetupType(Func{int,int,string},Func{int,int,bool},Func{int,int,bool},int,int)"/>).</summary>
        public static (bool Isolated, int Pair) SetupType(Baskin.BState B, int x, int y)
            => SetupType((cx, cy) => Baskin.CellAt(B, cx, cy).T, (cx, cy) => Baskin.CellAt(B, cx, cy).Shelf, Rubble(B), x, y);

        /// <summary>Karede yıkılmış duvar var mı (Core'un moloz izi); durumda iz yoksa null.</summary>
        public static Func<int, int, bool> Rubble(Baskin.BState B)
        {
            var list = B?.Rubble;
            if (list == null || list.Count == 0) return null;
            return (cx, cy) => { foreach (var p in list) if (p.X == cx && p.Y == cy) return true; return false; };
        }

        /// <summary>
        /// Karonun giydirmesi türden ve raf bayrağından. Duvarda maske yalnız raf olmayan sağlam duvar komşularını sayar (köprü yalnız iki
        /// sağlam sabit duvar arasına girer); raf duvarında maske 0, raf yönü dolu. Ayrıklık bütün duvarları sayar. Kanalda maske kanal
        /// komşularıdır. Zeminde her şey sıfır.
        /// </summary>
        /// <param name="hits">Duvar hasarı: karenin aldığı darbe (Core'un <see cref="Baskin.Cell.WallHits"/>'i ya da tahtanın o an gösterdiği); null
        /// ise bütün duvarlar sağlam. Hasarlı duvar köprü ve çift almaz, komşusu ona köprü kurmaz.</param>
        /// <param name="rubble">Yıkılmış duvarlar: türde duvar sayılır (<see cref="SetupType(Func{int,int,string},Func{int,int,bool},Func{int,int,bool},int,int)"/>).</param>
        /// <param name="frozen">Tahtanın kurulumda sakladığı tür (null döndürürse yukarıdaki gibi hesaplanır).</param>
        public static Dress For(Func<int, int, string> kind, Func<int, int, bool> shelf, int x, int y, int fallbackAxis = AxisNS,
            Func<int, int, int> hits = null, Func<int, int, bool> rubble = null, Func<int, int, (bool Isolated, int Pair)?> frozen = null)
        {
            string self = KindAt(kind, x, y);
            if (self == "cable") return new Dress(Mask(kind, x, y), false, AxisNone);
            if (self != "wall") return new Dress(0, false, AxisNone);
            bool In(int cx, int cy) => cx >= 0 && cy >= 0 && cx < Baskin.N && cy < Baskin.N;
            bool Shelf(int cx, int cy) => In(cx, cy) && shelf != null && shelf(cx, cy);
            if (Shelf(x, y)) return new Dress(0, false, ShelfAxis(Shelf, x, y, fallbackAxis));
            int Hits(int cx, int cy) => hits != null && In(cx, cy) ? hits(cx, cy) : 0;
            // Köprünün komşusu: sabit (raf değil) ve sağlam duvar
            string Live(int cx, int cy)
            {
                string k = KindAt(kind, cx, cy);
                return k != "wall" ? k : Shelf(cx, cy) ? "shelf" : Hits(cx, cy) > 0 ? "damaged" : k;
            }
            int state = Hits(x, y) > 0 ? RaidRoomKit.Damaged : RaidRoomKit.Intact;
            var type = frozen?.Invoke(x, y) ?? SetupType(kind, shelf, rubble, x, y);
            // Çift (iki karelik istif) yalnız iki karesi de sağlam duvarken (SonSalter_DuvarHasari §2, HEADWATER istif_2kare)
            int pair = type.Pair;
            if (pair != PairNone && (state != RaidRoomKit.Intact || Live(x + (pair == PairWest ? 1 : -1), y) != "wall")) pair = PairNone;
            return new Dress(state == RaidRoomKit.Intact ? Mask(Live, x, y) : 0, type.Isolated, AxisNone, pair, state);
        }

        /// <summary>
        /// Ek 4 · E5 B4 (S45'in cevabı: "yan yana iki duvar köprü yerine iki karelik istif modeliyle çizilir"): sabit duvarın x yönündeki
        /// dizisi batıdan ikişer çiftlenir; dizinin çift sıradaki karesi (0, 2, …) doğu komşusuyla <see cref="PairWest"/>, tek sıradaki
        /// <see cref="PairEast"/>; tek uzunluklu dizinin son karesi ve tek duvar çiftsiz.
        /// </summary>
        public static int Pair(Func<int, int, string> fixedKind, int x, int y)
        {
            if (KindAt(fixedKind, x, y) != "wall") return PairNone;
            int west = 0, east = 0;
            while (KindAt(fixedKind, x - west - 1, y) == "wall") west++;
            while (KindAt(fixedKind, x + east + 1, y) == "wall") east++;
            int length = west + east + 1;
            if (length < 2) return PairNone;
            if (west % 2 == 1) return PairEast;
            return west + 1 < length ? PairWest : PairNone;
        }

        /// <summary>Durumdan giydirme: türler, raf bayrakları ve darbeler hücrelerden, yıkılan duvarlar moloz izinden, yedek raf yönü olayın
        /// rayından.</summary>
        public static Dress For(Baskin.BState B, int x, int y)
            => For(B, x, y, (cx, cy) => Baskin.CellAt(B, cx, cy).WallHits, null);

        /// <summary>Durumdan giydirme, tahtanın gösterdiği darbelerle (<paramref name="hits"/>; canlandırma sırasında vuruşu gelmemiş duvar eski
        /// hâlinde) ve kurulumda saklanan türle (<paramref name="frozen"/>).</summary>
        public static Dress For(Baskin.BState B, int x, int y, Func<int, int, int> hits, Func<int, int, (bool Isolated, int Pair)?> frozen)
            => For((cx, cy) => Baskin.CellAt(B, cx, cy).T, (cx, cy) => Baskin.CellAt(B, cx, cy).Shelf, x, y, RailAxis(B), hits, Rubble(B), frozen);

        /// <summary>Karede arşiv rafı ya da istifin konteyneri var (ya da vardı) mı: Core'un raf bayrağı ya da raf olayının rayı. Raf
        /// yıkılınca Core bayrağı düşürür (<c>ShelfBroken</c>), ray kalır; yıkılan raf bu yüzden yine raf sayılır ve kitin molozunu alır
        /// (SonSalter_DuvarHasari: raf duvarı eski molozunu korur).</summary>
        public static bool ShelfCell(Baskin.BState B, int x, int y)
        {
            if (B == null) return false;
            if (Baskin.CellAt(B, x, y).Shelf) return true;
            var area = B.Ev != null && B.Ev.Id == "raf" ? B.Ev.Area : null;
            if (area == null) return false;
            foreach (var p in area) if (p.X == x && p.Y == y) return true;
            return false;
        }

        /// <summary>Arşiv rafı olayının ray yönü (rayın ilk iki karesinden); olay yoksa kuzey–güney. İstifin konteyneri karo değil, kendi
        /// modelidir (<see cref="RaidRuleModels"/>, Ek5-G2a).</summary>
        public static int RailAxis(Baskin.BState B)
        {
            var area = B?.Ev != null && B.Ev.Id == "raf" ? B.Ev.Area : null;
            return area != null && area.Count >= 2 && area[0].Y == area[1].Y ? AxisEW : AxisNS;
        }
    }
}
