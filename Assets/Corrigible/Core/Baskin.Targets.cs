using System;
using System.Collections.Generic;
using System.Linq;

namespace Corrigible.Core
{
    /// <summary>
    /// Makine aklı: hedef seçimi ve tur planı (kayıt 27). Makine yalnız ekibe (uzman, köpek, yem) ve telsiz istasyonlarına nişan alır; duvara,
    /// boş kareye, engele ve öbür nesnelere nişan almaz. Bu tur hiçbirine ulaşamıyorsa yürüyebildiği yere kadar en yakın hedefe yaklaşır ve
    /// niyetsiz bekler. Onarım, kalkan, çoğaltma, kurma ve mühür saldırı değildir, işe yaradıkları yerde sürer. Saldırısı hedefe dönükken itilen
    /// makine (21 Aralık 2026) ve hedefi hattan çekilen makine (24 Aralık 2026) ateşini tutmaz: aynı yöne önünde ne varsa ona vurur, duvar da
    /// olsa (<see cref="ITarget.Ahead"/>, Baskin.WallHits.cs). Patlayan robot ayrık: çevresi boşalınca bekler (itilen yine patlar).
    /// </summary>
    public static partial class Baskin
    {
        /// <summary>Makinelerin hedefi olan ekip birimi: uzman, köpek ve yürüyen yem. Taret, vinç ve tutsak hedef alınmaz (hattaysa vurulur).</summary>
        static bool Prey(BState B, Unit e, Unit u) => u != null && u.Side == 'p' && u.Id != e.Id && (IsSpecialist(u) || IsDog(u) || TeamLike(B, e, u));

        /// <summary>Saldırı niyeti mi (onarım, kalkan, çoğaltma, mühür ve kurma değildir).</summary>
        static bool IsAttack(string kind) => kind == "shoot" || kind == "melee" || kind == "lob" || kind == "lock" || kind == "blast" || IsSignatureThreat(kind);

        /// <summary>Niyet nesneye hasar verebilir mi: kilit, çekme, koşu, itiş ve kırağı yalnız birime işler.</summary>
        static bool HurtsObjects(string kind) => kind == "shoot" || kind == "melee" || kind == "lob" || kind == "blast" || kind == "flame";

        /// <summary>Saldırının değeceği kareler: patlamanın çevresi, imza niyetinin alanı, öbürlerinde hedef kare.</summary>
        static IEnumerable<Pt> Struck(string kind, int dir, int px, int py, ITarget t) =>
            t == null || t.None ? Enumerable.Empty<Pt>()
            : kind == "blast" ? BlastArea(px, py)
            : IsSignatureThreat(kind) ? SignatureArea(kind, dir, px, py, t)
            : new[] { new Pt(t.X, t.Y) };

        /// <summary>
        /// Niyetin şimdiki hedefi (sunum ve makine evresi). Hamlelerden sonra hatta birim de istasyon da kalmadıysa (hedef hattan çekildi, öldü)
        /// makine ateşini tutmaz (24 Aralık 2026, geliştiricinin isteği): itilen makine gibi aynı yöne önünde ne varsa ona saldırır (birim, nesne,
        /// boş kare, duvar; <see cref="Ahead"/>). Hatta kalan başka birim yine vurulur. Ateşini yalnız şunlar tutar (<see cref="ITarget.Held"/>):
        /// çevresinde kimse kalmayan Patlayan (itilmediyse), önünde tahtada kare olmayan saldırı ve sızmacı. Sis, bulut ve su kendi sonucunu
        /// taşır.
        /// </summary>
        static ITarget AimNow(BState B, Unit e)
        {
            string kind = e.Intent.Kind;
            int dir = e.Intent.Dir;
            var t = IntentTarget(B, e, kind, dir, e.X, e.Y);
            bool field = IsTurncoat(e);
            if (e.Pushed && !field && IsAttack(kind)) return Ahead(B, e, kind, dir, t);
            // Hedefi kaçan saldırı önündekine gider; Patlayan'ın yönü yok, çevresi boşsa bekler
            bool ahead = !field && IsAttack(kind) && kind != "blast";
            if (t == null) return ahead ? Ahead(B, e, kind, dir, null) : null;
            if (!field && !IsAttack(kind)) return t;
            if (t.None)
            {
                if (t.Smoked || t.Cloud || t.Flood) return t;
                if (ahead) return Ahead(B, e, kind, dir, t);
                t.Held = true;
                return t;
            }
            var tiles = !field ? Struck(kind, dir, e.X, e.Y, t) : kind == "emp" ? BlastArea(t.X, t.Y).Concat(new[] { new Pt(t.X, t.Y) }) : new[] { new Pt(t.X, t.Y) };
            // Sızmacının EMP'si istasyona yalnız nişan karesinde işler (çevresindeki birimleri iter); sabotajı ve kancası yalnız birime
            bool objects = field ? kind == "emp" || kind == "dinamit" : HurtsObjects(kind);
            if (tiles.Any(a => UnitAt(B, a.X, a.Y) is Unit v ? v.Id != e.Id : objects && StationAt(B, a.X, a.Y) && (!field || a.X == t.X && a.Y == t.Y))) return t;
            if (ahead) return Ahead(B, e, kind, dir, t);
            t.None = t.Held = true;
            return t;
        }

        /// <summary>Saldırı aynı yöne önündekine gider (itilen makine, hedefi kaçan makine): hattın durduğu kare (birim, nesne, duvar ya da
        /// boş kare), yoksa yalnız önündeki duvar (<see cref="WallTarget"/>), o da yoksa hattın boş son karesi (<see cref="OpenLine"/>, saldırı
        /// boşa gider). Önünde tahtada kare yoksa null: makine ateşini tutar. Vardığı duvarlar da vurulur (<see cref="ReachedWalls"/>).</summary>
        static ITarget Ahead(BState B, Unit e, string kind, int dir, ITarget t)
        {
            // Kıyıda dışarı bakan atış ve kilit kendi karesinde biter (K 0): önünde kare yok
            if (t != null && t.None && t.K == 0 && !t.Smoked && !t.Cloud && !t.Flood) t = null;
            var a = t ?? WallTarget(B, e, kind, dir) ?? OpenLine(B, e, kind, dir);
            // Sis, bulut ve su kendi sonucunu taşır: saldırı önündekine gitmez (itilen makinede de)
            if (a != null && !a.Smoked && !a.Cloud && !a.Flood) a.Ahead = true;
            return a;
        }

        /// <summary>Makine bu tur ateşini tutar mı: <see cref="AimNow"/> öyle dedi (çevresi boş Patlayan) ya da saldırısının önünde tahtada kare
        /// yok (hat tahtanın dışına bakıyor).</summary>
        static bool HoldsFire(Unit e, ITarget t) => t != null ? t.Held : IsTurncoat(e) || IsAttack(e.Intent.Kind);

        /// <summary>İstasyona vuruşun puanı (uzmanın 10'unun altında) ve istasyonu bu vuruşla yıkmanın eki.</summary>
        const double StationHitScore = 9, StationLastHit = 3;

        /// <summary>İstasyona bu hasarla vurmanın puanı.</summary>
        static double StationScore(BState B, int x, int y, int damage) => StationHitScore + (CellAt(B, x, y).O.Hp <= damage ? StationLastHit : 0);

        /// <summary>Niyetin puanı; 0 ve altı: bu kareden bu yöne işi yok (duvar, boş kare, kendi makinesi, öbür nesneler).</summary>
        static double ScoreTarget(BState B, Unit e, string kind, int dir, int px, int py)
        {
            var t = IntentTarget(B, e, kind, dir, px, py);
            if (t == null || t.None) return 0;
            if (IsSignatureIntent(kind)) return SignatureScore(B, e, kind, dir, px, py, t);
            if (CellAt(B, t.X, t.Y).T == "wall") return 0;
            var u = UnitAt(B, t.X, t.Y);
            if (u != null && u.Id == e.Id) u = null;
            switch (kind)
            {
                // Onarım yalnızca hasarlı hedef dolaba anlamlı; birime yöneltilen onarım hiçbir şey yapmaz
                case "repair": return u == null && CellAt(B, t.X, t.Y).O is Obj ro && IsTarget(ro.K) && ro.Hp < ro.Max ? 14 : 0;
                // Kalkan: yanındaki zırhsız makineye; çoğaltma: yanındaki boş zemine (makine sınırı dolmadıysa)
                case "shield": return u != null && u.Side == 'e' && u.Armor == 0 ? 12 : 0;
                case "clone": return u == null && CellAt(B, t.X, t.Y).T == "floor" && CellAt(B, t.X, t.Y).O == null && Machines(B) < MaxEnemies ? 7 : 0;
                // Kilit hasar vermez: yalnız ekip üyesine anlamlı
                case "lock": return u != null && IsSpecialist(u) && !u.Locked ? 9 + (HasAbility(u, "sabotaj") ? 3 : 0) : 0;
                // Patlama: çevredeki ekip ve istasyonlar çeker; makine ve hedef dolap iter (yön tek: dir 0)
                case "blast":
                {
                    if (dir != 0) return 0;
                    double sum = 0;
                    bool any = false;
                    foreach (var a in BlastArea(px, py))
                    {
                        var v = UnitAt(B, a.X, a.Y);
                        if (v != null && v.Id == e.Id) v = null;
                        if (v != null)
                        {
                            bool prey = Prey(B, e, v);
                            any |= prey;
                            sum += v.Side != 'p' ? -3 : !prey ? 0 : IsSpecialist(v) ? 9 + (HasAbility(v, "sabotaj") ? 3 : 0) : TeamLike(B, e, v) ? 9 : 2;
                        }
                        else if (StationAt(B, a.X, a.Y)) { any = true; sum += StationScore(B, a.X, a.Y, 1); }
                        else if (CellAt(B, a.X, a.Y).O is Obj ao) sum += IsTarget(ao.K) ? -20 : ao.K == "spawner" || ao.K == "yayici" ? -10 : 0;
                    }
                    return any ? sum : 0;
                }
            }
            int damage = kind == "melee" ? 2 : 1;
            if (u == null) return StationAt(B, t.X, t.Y) ? StationScore(B, t.X, t.Y, damage) : 0;
            if (!Prey(B, e, u)) return 0;
            if (IsSpecialist(u))
                return 10 + (HasAbility(u, "sabotaj") ? 3 : 0) + (u.Hp <= damage ? 4 : 0) + (B.Smart && u.Id == B.Carrier ? 8 : 0)
                    + (B.Smart && HasAbility(u, "sabotaj") && !IsLoot(B) && TargetsLeft(B).Any(g => Man(g.X, g.Y, u.X, u.Y) == 1) ? 4 : 0);
            // Aşama 8 (K9): yem ve havlayan köpek ekip üyesi gibi, susan köpek düşük
            return TeamLike(B, e, u) ? 10 + (u.Hp <= damage ? 4 : 0) : 3;
        }

        /// <summary>
        /// Bu tur kimseye ulaşamayan makinenin varacağı kareler: en yakın hedefin yanındaki boş ve kuru kareye yürüme uzaklığı en küçük olanlar
        /// (dolu ya da su basmış yanda beklemez, öbür yana dolaşır). Yolu kapalı hedefte kuş uçuşu uzaklık sayılır (gidebildiği yere kadar).
        /// İstasyona yalnız ona vurabilen makine yürür; kilit, çekme, koşu, itiş ve kırağı ekibe yürür (tahtada ekip yoksa istasyona). Kilit ve
        /// mühür köpeğe işlemez, susan köpeğe yürümez. Havan hedefin yanına değil, tam <see cref="LobRange"/> uzağındaki atış yerine yürür. Bulunduğu kare en
        /// iyilerdense makine yerinde bekler. Gelişmiş akıl eşit yakınlıkta olayın ve pusunun karesinden kaçar.
        /// </summary>
        static List<Pt> Approach(BState B, Unit e, List<Pt> spots, HashSet<int> danger)
        {
            var kinds = UnitTypes[e.Type].Kinds;
            bool teamOnly = kinds.All(k => k == "lock" || k == "seal");
            var goals = B.Units.Where(u => OnBoard(u) && Prey(B, e, u) && (!teamOnly || TeamLike(B, e, u))).Select(u => new Pt(u.X, u.Y)).ToList();
            var stations = goals.Count == 0 || kinds.Any(HurtsObjects) ? Stations(B).Select(s => new Pt(s.X, s.Y)).ToList() : new List<Pt>();
            goals.AddRange(stations);
            if (goals.Count == 0) return new List<Pt> { spots[0] };
            // Varış karesi: makinenin durup iş görebildiği kare, hedeften düz hatta uzaklığıyla
            int[,] From(int far) => Steps(B, goals.SelectMany(g => Dirs.Select(d => new Pt(g.X + d[0] * far, g.Y + d[1] * far)))
                .Where(p => Inb(p.X, p.Y) && !InFlood(B, p.X, p.Y) && (UnitAt(B, p.X, p.Y) is not Unit v || v.Id == e.Id)), null, e);
            int[,] steps = null;
            if (kinds.All(k => k == "lob"))
            {
                steps = From(LobRange);
                if (spots.All(p => steps[p.Y, p.X] < 0)) steps = null;
            }
            steps ??= From(1);
            double Cost(Pt p) => (steps[p.Y, p.X] >= 0 ? steps[p.Y, p.X] : 100 + goals.Min(g => Man(g.X, g.Y, p.X, p.Y)))
                - (B.Smart && B.Ev != null ? 0.1 * EventPos(B, e, p) : 0) + (danger != null && danger.Contains(Key(p)) ? 0.1 * B.Moves.LinePenalty : 0);
            var cost = spots.Select(Cost).ToList();
            double best = cost.Min();
            return cost[0] - best < 1e-9 ? new List<Pt> { spots[0] } : spots.Where((p, i) => cost[i] - best < 1e-9).ToList();
        }

        /// <summary>Makine <paramref name="at"/> karesine geçerse önceki bir makinenin atışını keser ya da vuracağı alana girer mi (makineyi hatta
        /// iten oyuncunun hamlesi buna bağlı değildir, itilen makine vurulur).</summary>
        static bool InComradesFire(BState B, Unit e, Pt at, List<Unit> planned)
        {
            int x = e.X, y = e.Y;
            e.X = at.X; e.Y = at.Y;
            bool hit = planned.Any(s => Struck(s.Intent.Kind, s.Intent.Dir, s.X, s.Y, IntentTarget(B, s, s.Intent.Kind, s.Intent.Dir, s.X, s.Y)).Any(t => t.X == at.X && t.Y == at.Y));
            e.X = x; e.Y = y;
            return hit;
        }

        /// <summary>
        /// Makinelerin planı: her makine sırayla yürüyebildiği karelerden en iyi niyeti seçer, seçtiği kareye geçer ve niyetini gösterir. İşe
        /// yarayan niyeti olmayan makine hedefe yaklaşıp niyetsiz bekler (<see cref="Approach"/>). Makine başına bir çekim (eşitlikte).
        /// </summary>
        static void PlanEnemies(BState B)
        {
            int order = 0;
            var carrier = B.Smart && B.Carrier != 0 ? ById(B, B.Carrier) : null;
            if (carrier != null && !OnBoard(carrier)) carrier = null;
            var focus = carrier ?? (B.Smart ? Alive(B, 'p').FirstOrDefault(u => IsSpecialist(u) && HasAbility(u, "sabotaj")) : null);
            // Bölge olayında önceki makinelerin seçtiği tetikler (kola darbe, tüp, gaz): sonrakiler aynısını yeniden saymaz
            var claims = B.Smart && B.Ev != null ? new EventClaims() : null;
            // Tesis aşama 10, makine aklı (aygıt 2. kademe): planın başındaki pusu kareleri ve taret hatları; oradaki varış karesi cezalı (çekimsiz)
            var danger = B.Moves != null && B.Moves.Jam >= 2 ? new HashSet<int>(DangerTiles(B).Select(Key)) : null;
            // Niyeti kurulmuş makineler: sonrakiler onların hattına ve vuracağı karelere girmez (makine makineye nişan almış olmaz)
            var planned = new List<Unit>();
            // İtilme işareti yalnız bir makine evresine kadar sürer (21 Aralık 2026)
            foreach (var u in B.Units) u.Pushed = false;
            foreach (var e in Alive(B, 'e'))
            {
                // Aşama 8: niyetsiz makine (bırakılan tutsak, komutla kilitlenen) bu planda planlanmaz; çekim de yok
                if (e.Idle) { e.Idle = false; e.Intent = null; e.Order = 0; continue; }
                if (IsTurncoat(e)) { PlanTurncoat(B, e, ref order); continue; }
                var type = UnitTypes[e.Type];
                var spots = new List<Pt> { new Pt(e.X, e.Y) };
                // Kriyo hattında donan makine bu plan yürüyemez (niyeti bulunduğu kareden); tesis hazırlığında (Eşik) ilk
                // StillTurns turun planı da yürüyüşsüz
                if (!e.Frozen && B.Turn > B.StillTurns) spots.AddRange(Reachable(B, e).Where(p => !InComradesFire(B, e, p, planned)));
                // Konum tercihi ekip üyelerine bakar: uzmanlar, yem ve (erimdeki makine için) havlayan köpek (aşama 8)
                var players = B.Units.Where(u => OnBoard(u) && TeamLike(B, e, u)).ToList();
                var best = new List<(Pt pos, string kind, int dir)>();
                double bestScore = double.NegativeInfinity;
                foreach (var pos in spots)
                {
                    // Konum tercihi: uzaktan vuranlar mesafede durmayı, ötekiler yaklaşmayı sever
                    int near = players.Count > 0 ? players.Min(p => Man(p.X, p.Y, pos.X, pos.Y)) : 0;
                    double posScore = type.Ranged ? (near <= 1 ? -2 : 0) : -0.2 * near;
                    if (danger != null && danger.Contains(Key(pos))) posScore -= B.Moves.LinePenalty;
                    // Gelişmiş akıl taşıyıcıyı (yoksa Teknisyen'i) kovalar ve bölge olayının sonraki adımını bilir
                    if (focus != null) posScore -= (type.Ranged ? 0.1 : 0.25) * Man(focus.X, focus.Y, pos.X, pos.Y) * (carrier != null ? 2 : 1);
                    if (B.Smart && B.Ev != null) posScore += EventPos(B, e, pos);
                    foreach (var kind in type.Kinds)
                        for (int dir = 0; dir < 4; dir++)
                        {
                            double hit = ScoreTarget(B, e, kind, dir, pos.X, pos.Y);
                            if (hit <= 0) continue;
                            double sc = hit + posScore + (claims != null ? EventAim(B, e, kind, dir, pos.X, pos.Y, claims) : 0);
                            if (sc > bestScore + 1e-9) { bestScore = sc; best.Clear(); best.Add((pos, kind, dir)); }
                            else if (Math.Abs(sc - bestScore) < 1e-9) best.Add((pos, kind, dir));
                        }
                }
                if (best.Count == 0) best.AddRange(Approach(B, e, spots, danger).Select(p => (p, (string)null, 0)));
                var pk = best[(int)Math.Floor(Rnd(B) * best.Count)];
                e.X = pk.pos.X; e.Y = pk.pos.Y;
                if (pk.kind == null) { e.Intent = null; e.Order = 0; continue; }
                e.Intent = new Intent { Kind = pk.kind, Dir = pk.dir };
                if (claims != null) Claim(B, e, pk.kind, pk.dir, claims);
                e.Order = ++order;
                if (IsAttack(pk.kind)) planned.Add(e);
            }
            // Havlama yalnız bu planı etkiler (aşama 8)
            foreach (var u in B.Units) u.Bark = false;
        }
    }
}
