using System;
using System.Collections.Generic;
using System.Linq;

namespace Corrigible.Core
{
    /// <summary>
    /// İtilen makine ve duvar vuruşu (geliştiricinin isteği, 21 Aralık 2026). Saldırısı bir hedefe dönükken itilen, çekilen ya da kaydırılan
    /// makine (<see cref="Unit.Pushed"/>) makine evresinde ateşini tutmaz: yeni yerinden aynı yöne, önünde ne varsa ona saldırır (birim, nesne,
    /// boş kare, duvar). 24 Aralık 2026'dan beri hedefi hattan çekilen makine de böyle (<see cref="Ahead"/>; Patlayan değil). Duvarlara doğrudan
    /// nişan alınmaz (plan duvarı puanlamaz); duvar yalnız önündekine giden saldırıyla ve çarpan robotla hasar alır. Düz duvar ilk vuruşta
    /// çatlar (<see cref="Cell.WallHits"/>, "wall-crack" Fx'i), <see cref="MoveRules.WallHits"/>'inci vuruşta yıkılır ("wall-break" Fx'i; zemin,
    /// moloz izi <see cref="BState.Rubble"/>, sonraki ziyarete kalıcı). Can çubuğu yoktur. Çift cidar, kepenk, sandık nişi, konteyner ve raf
    /// dayanır. 23 Aralık 2026'dan beri itilip düz duvara çarpan robot da (hangi tarafta olursa olsun: makine, tutsak) aynı sayaca bir vuruş
    /// işletir (<see cref="SlamWall"/>; itme, koşu darbesi, Tampon, İtki, Mars süzülmesi, Yalpa'nın yatışı, yağda kayma). Ekip, köpek, aygıt ve
    /// sızmacı çarpınca duvar etkilenmez; tahta kenarı sayılmaz. Dinamit ve lokum eskisi gibi tek hamlede yıkar. Sızmacı (dönek uzman) itilen
    /// makine kuralına da girmez. RNG çekmez.
    /// </summary>
    public static partial class Baskin
    {
        /// <summary>Makinenin saldırısı şu an bir şeye dönük mü (zorla oynatılmadan önceki karesinde): ateşini tutacak (çevresi boş Patlayan,
        /// önünde kare yok), suda duran makine ve sızmacı hayır. Zaten işaretli olan için de hayır (yeniden bakılmaz).</summary>
        static bool AimLive(BState B, Unit u)
        {
            if (u.Pushed || u.Dead || u.Side != 'e' || u.Intent == null || IsTurncoat(u) || !IsAttack(u.Intent.Kind)) return false;
            var t = AimNow(B, u);
            return t != null && !t.Held && !t.Flood;
        }

        /// <summary>Birim zorla yerinden oynamak üzere (itme, kanca, vinç, yağda kayma) ve oynayacağı kesin: saldırısı şu an bir şeye dönük
        /// makine işaretlenir; işaret plan yenilenene dek kalır. Çok adımlı itmede bakış ilk karede bir kez yapılır (<see cref="Push"/>,
        /// <see cref="Slide"/>, <see cref="Displace"/>): ara karelerin hattı sayılmaz.</summary>
        static void Shove(BState B, Unit u)
        {
            if (AimLive(B, u)) u.Pushed = true;
        }

        /// <summary>Düz duvar mı: itilen makinenin vuruşu ve duvara çarpan robot onu çatlatır ve yıkar. Çift cidar, ağır kepenk, konteyner ve raf
        /// (Shelf bayraklı duvar) dayanır.</summary>
        public static bool WallBreakable(BState B, int x, int y)
        {
            if (B == null || !Inb(x, y)) return false;
            var c = CellAt(B, x, y);
            return c.T == "wall" && !c.Double && !c.Shutter && !c.Shelf;
        }

        /// <summary>Çatlak düz duvarı yıkmaya kalan vuruş (sunumun kartı için); çatlak değilse ya da dayanıklıysa 0.</summary>
        public static int WallHitsLeft(BState B, int x, int y) =>
            WallBreakable(B, x, y) && CellAt(B, x, y).WallHits > 0 ? Math.Max(1, SignatureRules(B).WallHits - CellAt(B, x, y).WallHits) : 0;

        /// <summary>Önündekine giden saldırı (<see cref="Ahead"/>) yalnız önündeki duvara varıyor (imza niyeti duvarda kesildi, hattında birim
        /// yok): hedef o duvar, saldırı ateşlenir ama birime işlemez (None).</summary>
        static ITarget WallTarget(BState B, Unit e, string kind, int dir)
        {
            var w = LineWall(B, e, kind, dir);
            return w is Pt p ? new ITarget { X = p.X, Y = p.Y, K = Man(e.X, e.Y, p.X, p.Y), None = true, Wall = true } : null;
        }

        /// <summary>Önündekine giden saldırının hattı hiçbir şeye varmıyor (atış bütün satırı boş geçti, çekme ya da itiş boşa, koşu ilk adımda kesildi):
        /// saldırı boşa gider, hedef hattın menzil içindeki son karesi (None). Önünde tahtada kare yoksa null: makine ateşini tutar.</summary>
        static ITarget OpenLine(BState B, Unit e, string kind, int dir)
        {
            var d = Dirs[dir];
            int range = kind == "shoot" ? N : kind == "lock" ? LockRange : kind == "lob" ? LobRange : IsSignatureThreat(kind) ? SignatureRange(B, kind) : 1;
            int k = 0;
            while (k < range && Inb(e.X + d[0] * (k + 1), e.Y + d[1] * (k + 1))) k++;
            return k == 0 ? null : new ITarget { X = e.X + d[0] * k, Y = e.Y + d[1] * k, K = k, None = true };
        }

        /// <summary>İmza niyetinin (alev, koşu, çekme, kırağı, itiş) hattında, menzil içinde, önce birime (alev birimlerin içinden geçer),
        /// nesneye, sise ya da buluta takılmadan varılan ilk duvar; <see cref="SignatureTarget"/>'in kesilme kurallarıyla aynı.</summary>
        static Pt? LineWall(BState B, Unit e, string kind, int dir)
        {
            if (!IsSignatureThreat(kind) || InCloud(B, e.X, e.Y)) return null;
            var d = Dirs[dir];
            int range = SignatureRange(B, kind);
            bool stopsAtUnit = kind == "pull" || kind == "ram" || kind == "thrust";
            for (int i = 1; i <= range; i++)
            {
                int nx = e.X + d[0] * i, ny = e.Y + d[1] * i;
                if (!Inb(nx, ny)) return null;
                var cell = CellAt(B, nx, ny);
                if (cell.T == "wall") return new Pt(nx, ny);
                if (cell.Smoke || InCloud(B, nx, ny)) return null;
                if (kind != "flame" && cell.O != null) return null;
                if (kind == "ram" && !CanStep(B, nx - d[0], ny - d[1], nx, ny)) return null;
                if (stopsAtUnit && UnitAt(B, nx, ny) is Unit v && v.Id != e.Id) return null;
                if (kind == "ram" && Frosted(B, nx, ny)) return null;
                if (kind == "frost" && i == range) return null;
            }
            return null;
        }

        /// <summary>Önündekine giden saldırının vuracağı duvarlar: atış ve kilitte hattın durduğu duvar, yakın vuruş ve havanda hedef kare
        /// duvarsa o, patlamada çevredeki duvarlar, imza niyetlerinde <see cref="LineWall"/>. Sis, bulut ve su duvara vardırmaz.</summary>
        static List<Pt> ReachedWalls(BState B, Unit e, ITarget t)
        {
            var walls = new List<Pt>();
            if (t == null || t.Flood || t.Smoked || t.Cloud) return walls;
            string kind = e.Intent.Kind;
            if (kind == "blast") walls.AddRange(BlastArea(e.X, e.Y).Where(p => CellAt(B, p.X, p.Y).T == "wall"));
            else if (IsSignatureThreat(kind)) { if (LineWall(B, e, kind, e.Intent.Dir) is Pt p) walls.Add(p); }
            else if (!t.None && CellAt(B, t.X, t.Y).T == "wall") walls.Add(new Pt(t.X, t.Y));
            return walls;
        }

        /// <summary>Makine evresi ve öngörü (<see cref="Forecast"/>): niyet uygulanır (hedefi olmayan saldırı boşa gider), sonra önündekine
        /// giden saldırının (itilen ya da hedefi kaçan makine, <see cref="ITarget.Ahead"/>) vardığı duvarlar vurulur (<see cref="HitWall"/>). Duvarlar saldırıdan önce bulunur: koşu makineyi yürütür,
        /// patlama onu yok eder. Koşu duvara varmadan düştüyse (kablo) ya da duvarın önüne varamadıysa duvar vurulmaz.</summary>
        static void ResolveIntent(BState B, Unit e, ITarget t)
        {
            string kind = e.Intent.Kind;
            int dir = e.Intent.Dir, ex = e.X, ey = e.Y;
            var walls = t != null && t.Ahead && !IsTurncoat(e) ? ReachedWalls(B, e, t) : null;
            if (t != null && !t.None) ApplyIntent(B, e, t);
            if (walls == null) return;
            foreach (var w in walls)
            {
                if (B.Phase != "player") return;
                if (kind == "ram" && (e.Dead || Man(e.X, e.Y, w.X, w.Y) != 1)) continue;
                HitWall(B, e, w.X, w.Y, kind == "blast" ? new[] { Math.Sign(w.X - ex), Math.Sign(w.Y - ey) } : Dirs[dir]);
            }
        }

        /// <summary>Robot gövdesi mi (türü makine türü): düşman makinesi ve kelepçeli tutsak evet; ekip, sızmacı, köpek ve aygıt hayır.</summary>
        public static bool IsRobot(Unit u) => u?.Type != null && UnitTypes.TryGetValue(u.Type, out var t) && t.Side == 'e';

        /// <summary>
        /// 23 Aralık 2026 (geliştiricinin isteği): itilen ya da kayan robot düz duvara çarptı. Duvar, itilen makinenin vuruşuyla aynı sayaca bir
        /// vuruş alır (<see cref="HitWall"/>, çarpma kipi): ilki çatlatır, <see cref="MoveRules.WallHits"/>'incisi yıkar. Robot çarpma hasarını
        /// yine alır, yerinde kalır (açılan boşluğa girmez). Tahta kenarı, dayanıklı duvar ve robot olmayan birim sayılmaz (sessiz). Tavan
        /// darbesini çağıran yazar (<see cref="Push"/>).
        /// </summary>
        static void SlamWall(BState B, Unit u, int x, int y, int[] d)
        {
            if (!Inb(x, y) || !IsRobot(u) || !WallBreakable(B, x, y)) return;
            HitWall(B, u, x, y, d, slam: true);
        }

        /// <summary>
        /// İtilen makinenin saldırısı duvara vardı. Düz duvarın vuruş sayacı artar: ilki çatlatır ("wall-crack", N vuruş sayısı),
        /// <see cref="MoveRules.WallHits"/>'incisi yıkar ("wall-break"; zemin, moloz izi, sayaç sıfırlanır). Dayanıklı duvar
        /// (<see cref="WallBreakable"/> değil) yalnız telsize düşer. Darbe tavan çatlağını tetikler (<see cref="Struck"/>). Moloz sıçramaz, yıkım
        /// sayacı (oyuncunun) sayılmaz. <paramref name="slam"/> (duvara çarpan robot, <see cref="SlamWall"/>): telsiz satırı "çarptı" der,
        /// tavan darbesini çağıran yazar.
        /// </summary>
        static void HitWall(BState B, Unit e, int x, int y, int[] d, bool slam = false)
        {
            var c = CellAt(B, x, y);
            if (c.T != "wall") return;
            string name = UnitName(e);
            if (!WallBreakable(B, x, y)) { Say(B, Loc.F("{0} duvara vurdu: duvar dayandı.", name), "sys"); return; }
            c.WallHits++;
            if (c.WallHits < SignatureRules(B).WallHits)
            {
                AddFx(B, new Fx { K = "wall-crack", X = x, Y = y, Dx = d[0], Dy = d[1], Unit = e.Id, N = c.WallHits });
                Say(B, slam ? Loc.F("{0} duvara çarptı: duvar çatladı.", name) : Loc.F("{0} duvara vurdu: duvar çatladı.", name), "sys");
                if (!slam) Struck(B, x, y, x, y);
                return;
            }
            c.WallHits = 0;
            c.T = "floor";
            B.Rubble.Add(new Pt(x, y));
            AddFx(B, new Fx { K = "wall-break", X = x, Y = y, Dx = d[0], Dy = d[1], Unit = e.Id });
            Say(B, slam ? Loc.F("{0} duvara çarptı: duvar yıkıldı.", name) : Loc.F("{0} duvarı yıktı.", name), "sys");
            if (!slam) Struck(B, x, y, x, y);
        }

        /// <summary>Çatlak duvarlar (imzada yalnız varsa, "|W").</summary>
        static string WallHitSignature(BState B)
        {
            var cracked = AllTiles().Where(p => CellAt(B, p.X, p.Y).WallHits > 0).Select(p => $"{p.X}{p.Y}:{CellAt(B, p.X, p.Y).WallHits}").ToArray();
            return cracked.Length == 0 ? "" : "|W" + string.Join(",", cracked);
        }
    }
}
