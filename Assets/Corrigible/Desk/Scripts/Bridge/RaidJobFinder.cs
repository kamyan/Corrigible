using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>Baskında bir kişinin (ya da ekibin) sıradaki işi (<see cref="RaidJobFinder"/>).</summary>
    public enum RaidJob
    {
        None,
        /// <summary>Kaçışta yerde yatan arkadaşı almak: yanına varmak, sırtlamak.</summary>
        Rescue,
        /// <summary>Bitişikteki ikmal kasasını açmak.</summary>
        Loot,
        /// <summary>Taşıyanı düşen kasayı yerden almak (karesine yürüyerek).</summary>
        Cargo,
        /// <summary>Kaçıştan önce sırtındaki arkadaşı bırakmak: eli boş kimse yokken iş ilerlemez.</summary>
        Drop,
        /// <summary>Durduğu kareden çekilmek: kasanın üstünde kalmış, hedefin tek boş yanını tutuyor ya da arkadaşıyla suda.</summary>
        Step,
        /// <summary>Kapı karesinde: çıkmak.</summary>
        Exit,
        /// <summary>Kaçışta kapıya yaklaşmak.</summary>
        Gate,
        /// <summary>Yeteneğin ya da koşunun işe yarar hedefi var.</summary>
        Strike,
        /// <summary>Kepenkte bekleyene yardım.</summary>
        Joint,
        /// <summary>Kaçıştan önce hedefe (kasa, sunucu) yaklaşmak.</summary>
        Approach,
        /// <summary>Yürüyünce bir makineye vurabileceği yere geçmek; savunmanın barikat turunda istasyonların yanına.</summary>
        Place,
        /// <summary>Barikat turunda ekipmanını kurmak.</summary>
        Gear,
        /// <summary>Nişan alınan kareden çıkmak.</summary>
        Dodge,
        /// <summary>Kimsenin işi kalmadı: emri iletmek.</summary>
        Order,
    }

    /// <summary>Bir iş: kimin (<see cref="Unit"/>), hangi satırla (<see cref="Kind"/>; <see cref="RaidCardRow.Move"/>) ya da hangi karelerde.</summary>
    public sealed class RaidTask
    {
        public static readonly RaidTask Nothing = new RaidTask();
        static readonly Baskin.Pt[] NoTiles = new Baskin.Pt[0];

        public RaidJob Job;
        public int Unit;
        /// <summary>İş kartta bir satırsa satırın kimliği; tahtada bir yerse null.</summary>
        public string Kind;
        /// <summary>Tahtadaki yer: kasa, düşen kişi, kapı ya da yürünecek kareler.</summary>
        public IReadOnlyList<Baskin.Pt> Tiles = NoTiles;
        /// <summary>Alınacak arkadaş (<see cref="RaidJob.Rescue"/>), yoksa 0.</summary>
        public int Body;
    }

    /// <summary>
    /// Baskında sıradaki işi bulan tek yer (ilk saatler planı, aşama 2; Docs/ILK-SAATLER-PLANI.md). Yalnız okur: komut vermez, RNG çekmez, geleceği
    /// (makine evresini) denemez; oyuncunun gördüğünden başka bir şeye bakmaz. İşareti (<see cref="RaidCue"/>) ve EMRİ İLET'in onayını aynı
    /// ölçü besler: işi kalmayan kişi için onay istenmez (<see cref="HasWork"/>).
    /// <para>
    /// Pusu iş sayılmaz (hemen her karede kurulabilir), EMP'nin boş kareye, Levye'nin arkadaşa ya da istasyona uzanması da: hedef sayılan
    /// makine, kopya dolabı ve sunucudur. Örnek tahtada (oda yok) iş aranmaz.
    /// </para>
    /// </summary>
    public static class RaidJobFinder
    {
        const int N = Baskin.N, Far = int.MaxValue;

        // ---------- Ekibin sıradaki işi ----------
        /// <summary>
        /// Sıradaki iş. Sıra: yerdeki arkadaş → açılabilecek kasa (herkesin yolunu belirler) → seçili kişinin işi → kadro sırasıyla
        /// öbürleri → <see cref="RaidJob.Order"/>. Oyuncunun sırası değilse ya da oda yoksa <see cref="RaidTask.Nothing"/>.
        /// </summary>
        public static RaidTask Find(Baskin.BState B, Baskin.Unit selected)
        {
            if (B?.Room == null || B.Phase != "player") return RaidTask.Nothing;
            var tasks = new List<RaidTask>();
            foreach (var u in B.Units.Where(u => Acts(B, u)).OrderBy(u => u == selected ? 0 : 1).ThenBy(u => Baskin.IsSpecialist(u) ? 0 : 1).ThenBy(u => u.Slot).ThenBy(u => u.Id))
            {
                var task = JobOf(B, u);
                if (task.Job != RaidJob.None) tasks.Add(task);
            }
            return tasks.FirstOrDefault(t => t.Job == RaidJob.Rescue) ?? tasks.FirstOrDefault(t => t.Job == RaidJob.Loot) ?? tasks.FirstOrDefault()
                ?? new RaidTask { Job = RaidJob.Order };
        }

        /// <summary>İşi aranan birimler: tahtadaki uzmanlar, kasayı taşıyan ya da yerdeki kasanın üstünde duran köpek.</summary>
        static bool Acts(Baskin.BState B, Baskin.Unit u) => Baskin.OnBoard(u) && u.Side == 'p' && (Baskin.IsSpecialist(u) || Baskin.IsDog(u) && (B.Carrier == u.Id || OnCargo(B, u)));

        static bool OnCargo(Baskin.BState B, Baskin.Unit u) => B.Carrier == 0 && B.CargoX >= 0 && u.X == B.CargoX && u.Y == B.CargoY;

        /// <summary>Kişinin bu tur yapacak işi var mı. Oda yoksa (örnek tahta) eski ölçü: hakkı duruyor mu.</summary>
        public static bool HasWork(Baskin.BState B, Baskin.Unit u) =>
            B.Room == null ? Baskin.CanMove(B, u) || Baskin.CanAct(B, u) : JobOf(B, u).Job != RaidJob.None;

        /// <summary>Kişinin sıradaki işi (yoksa <see cref="RaidTask.Nothing"/>).</summary>
        public static RaidTask JobOf(Baskin.BState B, Baskin.Unit u)
        {
            if (B?.Room == null || B.Phase != "player" || u == null || !Acts(B, u)) return RaidTask.Nothing;
            return B.Escape && !B.Defense ? Leaving(B, u) : Working(B, u);
        }

        // ---------- Kaçış ----------
        static RaidTask Leaving(Baskin.BState B, Baskin.Unit u)
        {
            bool fetches = Fetcher(B) == u;
            // İtilerek ya da kayarak kasanın üstünde kalan onu almış olmaz (kasa yürüyerek alınır); üstündeki köpek de yolu tutar: önce çekilir
            if (OnCargo(B, u) && (fetches || Baskin.IsDog(u))) return Aside(B, u, (x, y) => true) ?? Stay(B, u);
            if (fetches)
            {
                var at = new[] { new Baskin.Pt(B.CargoX, B.CargoY) };
                if (Closer(B, u, at)) return Task(RaidJob.Cargo, u, at);
            }
            if (u.Carry == 0 && Fallen(B) is Baskin.Unit body && Rescuer(B, body) == u)
            {
                var at = new[] { new Baskin.Pt(body.X, body.Y) };
                if (Baskin.ActionTargets(B, u, Baskin.ActCarry, body.Id).Count > 0) return new RaidTask { Job = RaidJob.Rescue, Unit = u.Id, Kind = Baskin.ActCarry, Tiles = at, Body = body.Id };
                // Suda kimse kaldıramaz: gövde sudaysa yürünecek yer yanındaki kuru karedir
                var spots = LiftSpots(B, body);
                var free = spots.Where(p => Baskin.UnitAt(B, p.X, p.Y) is not Baskin.Unit v || v == u).ToList();
                if (Closer(B, u, free.Count > 0 ? free : spots))
                    return new RaidTask { Job = RaidJob.Rescue, Unit = u.Id, Tiles = Baskin.InFlood(B, body.X, body.Y) ? spots : at, Body = body.Id };
                return Stay(B, u);
            }
            // Yük içerideyken son kişi çıkarsa baskın kaybedilir: çıkması istenmez, bekler
            if (fetches || DogInside(B, u) && Baskin.IsGateTile(B, u.X, u.Y)) return Stay(B, u);
            if (Baskin.CanEnterGate(B, u)) return Row(RaidJob.Exit, u, RaidMoveInfoText.Exit);
            var gate = Baskin.GateTiles(B);
            if (Closer(B, u, gate)) return Task(RaidJob.Gate, u, gate);
            return Stay(B, u);
        }

        /// <summary>Gidecek yeri yok ya da bekliyor: vurabiliyorsa vurur, nişan alınmışsa çekilir.</summary>
        static RaidTask Stay(Baskin.BState B, Baskin.Unit u) => Hit(B, u) ?? Dodge(B, u) ?? RaidTask.Nothing;

        /// <summary>Yerdeki kasayı alacak kişi: en yakın, sırtı boş uzman; öylesi yetişemiyorsa arkadaşını taşıyan (kasa karesine yürüyerek alınır).</summary>
        static Baskin.Unit Fetcher(Baskin.BState B)
        {
            if (B.CargoX < 0 || B.Carrier != 0) return null;
            var at = new[] { new Baskin.Pt(B.CargoX, B.CargoY) };
            return Nearest(B, at, false) ?? Nearest(B, at, true);
        }

        /// <summary>Kasa köpekte, köpek kapıya varmadı ve <paramref name="u"/> ayaktaki son uzman: o çıkarsa kasa içeride kalır.</summary>
        static bool DogInside(Baskin.BState B, Baskin.Unit u) =>
            B.Carrier != 0 && Last(B, u) && B.Units.FirstOrDefault(v => v.Id == B.Carrier) is Baskin.Unit dog && Baskin.IsDog(dog) && Baskin.OnBoard(dog) &&
            !Baskin.IsGateTile(B, dog.X, dog.Y) && Distance(B, Baskin.GateTiles(B), false)[dog.Y, dog.X] < Far;

        /// <summary>Baskındaki son uzman mı (kabindeki tahtaya döner, sayılır).</summary>
        static bool Last(Baskin.BState B, Baskin.Unit u) => Baskin.IsSpecialist(u) && !B.Units.Any(v => v != u && Baskin.IsSpecialist(v) && v.Side == 'p' && !v.Dead && !v.Out);

        /// <summary>Gövdenin sırtlanabileceği kareler: kendi karesi ve dört komşusu; su basmış karede eylem yapılmaz.</summary>
        static List<Baskin.Pt> LiftSpots(Baskin.BState B, Baskin.Unit body) =>
            Dry(B, Around(new[] { new Baskin.Pt(body.X, body.Y) }).Prepend(new Baskin.Pt(body.X, body.Y))).Where(p => Open(B, p.X, p.Y)).ToList();

        static List<Baskin.Pt> Dry(Baskin.BState B, IEnumerable<Baskin.Pt> tiles) => tiles.Where(p => !Baskin.InFlood(B, p.X, p.Y)).ToList();

        /// <summary>Alınacak arkadaş: yerde yatan, kimsenin taşımadığı ilk kişi. Sedye varsa yatanlar kendiliğinden çıkar.</summary>
        public static Baskin.Unit Fallen(Baskin.BState B) =>
            FacilityMoveText.Stretcher(B) ? null : B.Units.FirstOrDefault(b => FacilityMoveText.Lying(b) && Baskin.CarrierOf(B, b) == null && Rescuer(B, b) != null);

        /// <summary>Düşene en yakın, sırtı boş kişi; eşitse kasayı taşımayan. Yolu olan kimse yoksa null.</summary>
        static Baskin.Unit Rescuer(Baskin.BState B, Baskin.Unit body) => Nearest(B, LiftSpots(B, body), false);

        /// <summary>Kapıdaki kişi yerdeki arkadaşını, yerdeki kasayı ya da kasayı taşıyan köpeği bekliyor: çıkmadığı için onay istenmez.</summary>
        public static bool Waits(Baskin.BState B, Baskin.Unit u) => B?.Room != null && B.Escape && !B.Defense &&
            (u.Carry == 0 && Fallen(B) is Baskin.Unit body && Rescuer(B, body) == u || Fetcher(B) == u || DogInside(B, u));

        static Baskin.Unit Nearest(Baskin.BState B, IReadOnlyList<Baskin.Pt> goals, bool carrying)
        {
            var map = Distance(B, goals, false);
            return B.Units.Where(u => Baskin.IsSpecialist(u) && Baskin.OnBoard(u) && u.Side == 'p' && u.Carry != 0 == carrying && map[u.Y, u.X] < Far)
                .OrderBy(u => map[u.Y, u.X]).ThenBy(u => u.Id == B.Carrier ? 1 : 0).ThenBy(u => u.Slot).ThenBy(u => u.Id).FirstOrDefault();
        }

        /// <summary>
        /// Çıkarsa arkada yerde yatan biri kalır mı: <paramref name="u"/> tahtadaki son uzman ve taşımadığı bir düşen var. Sedye varsa kimse
        /// kalmaz; kabindeki uzman tahtaya döner, o yüzden son sayılmaz.
        /// </summary>
        public static IReadOnlyList<Baskin.Unit> LeftBehind(Baskin.BState B, Baskin.Unit u)
        {
            var none = new Baskin.Unit[0];
            if (B?.Room == null || u == null || FacilityMoveText.Stretcher(B) || !Last(B, u)) return none;
            return B.Units.Where(b => FacilityMoveText.Lying(b) && b.Id != u.Carry).ToList();
        }

        // ---------- Kaçıştan önce ve savunma ----------
        static RaidTask Working(Baskin.BState B, Baskin.Unit u)
        {
            if (!Baskin.IsSpecialist(u)) return RaidTask.Nothing;
            if (u.Carry != 0 && (B.Defense || Opens(B, u)) && !Mates(B, u).Any(v => v.Carry == 0 && (B.Defense || Opens(B, v))))
                // Suyun ortasına bırakılan bir daha kaldırılamaz: önce kuruya çıkar
                return LiftSpots(B, u).Count > 0 ? Row(RaidJob.Drop, u, Baskin.ActDrop) : Ashore(B, u) ?? RaidTask.Nothing;
            if (Baskin.CanAct(B, u) && Baskin.CrateNear(B, u)) return Row(RaidJob.Loot, u, Baskin.CrateAbility);
            var hit = Hit(B, u);
            // Yürümeden vurmak yürüyüşü bitirir: önce yaklaşmak, yalnız ekibe ya da istasyona nişan almış makine beklemez
            if (hit != null && (!Baskin.CanMove(B, u) || HitsAttacker(B, u))) return hit;
            if (Goal(B, u) is List<Baskin.Pt> goal && Closer(B, u, Access(B, u, goal[0]))) return Task(RaidJob.Approach, u, goal);
            if (hit != null) return hit;
            if (B.HoldId != 0 && B.HoldId != u.Id && Baskin.ActionTargets(B, u, Baskin.ActJoint).Any(p => p.X == B.HoldX && p.Y == B.HoldY)) return Row(RaidJob.Joint, u, Baskin.ActJoint);
            if (Baskin.BarricadeTurn(B))
            {
                var guard = Around(Baskin.Stations(B).Select(s => new Baskin.Pt(s.X, s.Y)).ToList());
                bool Guards(int x, int y) => guard.Any(p => p.X == x && p.Y == y);
                var free = Baskin.CanMove(B, u) && !Guards(u.X, u.Y) ? Baskin.Reachable(B, u).Where(p => Guards(p.X, p.Y)).ToList() : new List<Baskin.Pt>();
                if (free.Count > 0) return Task(RaidJob.Place, u, Closest(u, free));
                // Kartta ekipmanın tek satırı var; kimliği ilk eylemininki (RaidMoveInfoText.TagGear)
                var gear = FacilityGearText.GearOptions(B, u);
                return gear.Any(o => o.Usable) ? Row(RaidJob.Gear, u, gear[0].Kind) : RaidTask.Nothing;
            }
            if (Blocks(B, u) && Aside(B, u, (x, y) => !Baskin.TargetsLeft(B).Any(t => Man(t.X, t.Y, x, y) == 1)) is RaidTask aside) return aside;
            var spots = HitsAfterWalk(B, u);
            // Aynı vuruş nişan alınmamış bir kareden de yapılabiliyorsa yalnız oralar yanar
            if (spots.Count > 0) return Task(RaidJob.Place, u, Closest(u, Safest(B, spots)));
            return Dodge(B, u) ?? RaidTask.Nothing;
        }

        /// <summary>Kişinin yürüdüğü hedef: en yakın kasa ya da sunucu. Sunucuyu yalnız Levye kırar: ekipte Levye varsa hedef onundur.</summary>
        static List<Baskin.Pt> Goal(Baskin.BState B, Baskin.Unit u)
        {
            if (B.Defense || u.Carry != 0 || !Baskin.CanMove(B, u)) return null;
            var left = Baskin.TargetsLeft(B).Select(t => new Baskin.Pt(t.X, t.Y)).ToList();
            if (left.Count == 0) return null;
            if (!Opens(B, u)) return null;
            var map = left.Select(t => (tile: t, at: Distance(B, Access(B, u, t), false)[u.Y, u.X])).OrderBy(t => t.at).First();
            return new List<Baskin.Pt> { map.tile };
        }

        /// <summary>Hedefi açacak ya da kıracak kişilerden mi: kasayı herkes açar, sunucuyu ekipte Levye varken yalnız o.</summary>
        static bool Opens(Baskin.BState B, Baskin.Unit u) =>
            Baskin.IsLoot(B) || Baskin.HasAbility(u, "sabotaj") || !Mates(B, u).Any(v => Baskin.HasAbility(v, "sabotaj"));

        static IEnumerable<Baskin.Unit> Mates(Baskin.BState B, Baskin.Unit u) => B.Units.Where(v => v != u && Baskin.IsSpecialist(v) && Baskin.OnBoard(v) && v.Side == 'p');

        /// <summary>Hedefe el uzatılan kareler: bitişik, kuru, geçilir; başkasının durduğu kare ancak boşu yoksa.</summary>
        static List<Baskin.Pt> Access(Baskin.BState B, Baskin.Unit u, Baskin.Pt target)
        {
            var all = Dry(B, Around(new[] { target })).Where(p => Open(B, p.X, p.Y)).ToList();
            var free = all.Where(p => Baskin.UnitAt(B, p.X, p.Y) is not Baskin.Unit v || v == u).ToList();
            return free.Count > 0 ? free : all;
        }

        /// <summary>Kişi hedefin yanını tutuyor ama açamıyor, hedeflerin hiçbirinde açacak arkadaşına boş kare kalmamış.</summary>
        static bool Blocks(Baskin.BState B, Baskin.Unit u)
        {
            bool Able(Baskin.Unit v) => v.Carry == 0 && Opens(B, v);
            if (B.Defense || !Baskin.CanMove(B, u) || Able(u) || !Mates(B, u).Any(Able)) return false;
            var left = Baskin.TargetsLeft(B);
            return left.Any(t => Man(t.X, t.Y, u.X, u.Y) == 1) && left.SelectMany(t => Dry(B, Around(new[] { new Baskin.Pt(t.X, t.Y) }))).Where(p => Open(B, p.X, p.Y))
                .All(p => Baskin.UnitAt(B, p.X, p.Y) is Baskin.Unit v && !(Baskin.IsSpecialist(v) && v.Side == 'p' && Able(v)));
        }

        /// <summary>Yürüyebildiği <paramref name="fits"/> karelerinden en yakınları (nişan alınmamış varsa yalnız onlar); yoksa null.</summary>
        static RaidTask Aside(Baskin.BState B, Baskin.Unit u, System.Func<int, int, bool> fits)
        {
            if (!Baskin.CanMove(B, u)) return null;
            var spots = Safest(B, Baskin.Reachable(B, u).Where(p => fits(p.X, p.Y)).ToList());
            return spots.Count > 0 ? Task(RaidJob.Step, u, Closest(u, spots)) : null;
        }

        /// <summary>Sudan çıkmak: kuruya en çok yaklaştıran kareler.</summary>
        static RaidTask Ashore(Baskin.BState B, Baskin.Unit u)
        {
            var dry = new List<Baskin.Pt>();
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) if (Open(B, x, y) && !Baskin.InFlood(B, x, y) && Baskin.UnitAt(B, x, y) == null) dry.Add(new Baskin.Pt(x, y));
            var map = Distance(B, dry, false);
            int best = Baskin.CanMove(B, u) ? Baskin.Reachable(B, u).Select(p => map[p.Y, p.X]).DefaultIfEmpty(Far).Min() : Far;
            return best < map[u.Y, u.X] ? Aside(B, u, (x, y) => map[y, x] == best) : null;
        }

        /// <summary>Nişan alınmamış kareler; hepsine nişan alınmışsa hepsi.</summary>
        static List<Baskin.Pt> Safest(Baskin.BState B, List<Baskin.Pt> tiles)
        {
            var aimed = Aimed(B);
            var safe = tiles.Where(p => !aimed(p.X, p.Y)).ToList();
            return safe.Count > 0 ? safe : tiles;
        }

        static int Man(int x, int y, int x2, int y2) => System.Math.Abs(x - x2) + System.Math.Abs(y - y2);

        static IReadOnlyList<Baskin.Pt> Around(IReadOnlyList<Baskin.Pt> tiles) =>
            tiles.SelectMany(t => Baskin.Dirs.Select(d => new Baskin.Pt(t.X + d[0], t.Y + d[1]))).Where(p => Inside(p.X, p.Y)).ToList();

        // ---------- Vuruş ----------
        /// <summary>Kişinin şimdi vurabileceği işe yarar hedef varsa satırı; yoksa null.</summary>
        static RaidTask Hit(Baskin.BState B, Baskin.Unit u)
        {
            string kind = HitKind(B, u);
            return kind == null ? null : Row(RaidJob.Strike, u, kind);
        }

        static string HitKind(Baskin.BState B, Baskin.Unit u)
        {
            if (!Baskin.IsSpecialist(u)) return null;
            if (Baskin.CanAct(B, u))
                foreach (var ability in Baskin.AbilitiesOf(u))
                    if (Baskin.Targets(B, u, ability).Any(p => Good(B, u, ability, p))) return ability;
            return Baskin.ActionTargets(B, u, Baskin.ActRush).Count > 0 ? Baskin.ActRush : null;
        }

        /// <summary>Yeteneğin bu karedeki hedefi işe yarar mı: makine; Levye'de kopya dolabı ve sunucu; bitişikteki ikmal kasası.</summary>
        public static bool Good(Baskin.BState B, Baskin.Unit u, string ability, Baskin.Pt p)
        {
            var at = Baskin.UnitAt(B, p.X, p.Y);
            if (at != null)
            {
                // Her vuruş makineden bir şey götürür: buzunu, zırh plakasını ya da canını
                return at.Side == 'e';
            }
            string o = Baskin.CellAt(B, p.X, p.Y).O?.K;
            if (o == null) return false;
            if (Baskin.IsTarget(o)) return Baskin.IsLoot(B) ? System.Math.Abs(p.X - u.X) + System.Math.Abs(p.Y - u.Y) == 1 : ability == "sabotaj";
            return o == "spawner" && ability == "sabotaj";
        }

        /// <summary>Şimdi vurabileceği makinelerden biri ekibe ya da bir istasyona nişan almış mı.</summary>
        static bool HitsAttacker(Baskin.BState B, Baskin.Unit u)
        {
            var reach = new HashSet<int>();
            foreach (var ability in Baskin.AbilitiesOf(u))
                foreach (var p in Baskin.Targets(B, u, ability)) if (Baskin.UnitAt(B, p.X, p.Y) is Baskin.Unit e && e.Side == 'e') reach.Add(e.Id);
            foreach (var p in Baskin.ActionTargets(B, u, Baskin.ActRush)) if (Baskin.UnitAt(B, p.X, p.Y) is Baskin.Unit e) reach.Add(e.Id);
            return reach.Count > 0 && Baskin.Intents(B).Any(i => reach.Contains(i.Unit) && Strikes(i) &&
                (B.Units.Any(v => v.Side == 'p' && Baskin.OnBoard(v) && RaidInspectText.Threatens(i, v.X, v.Y)) || Baskin.Stations(B).Any(s => RaidInspectText.Threatens(i, s.X, s.Y))));
        }

        static bool Strikes(Baskin.IntentView i) => RaidInspectText.Strikes(i.Kind) && !i.Held && !i.Smoked && !i.Cloud && !i.Flood;

        /// <summary>Nişan alınmış, ayakta duran istasyonlar.</summary>
        public static List<Baskin.Pt> AimedStations(Baskin.BState B)
        {
            var intents = Baskin.Intents(B).Where(Strikes).ToList();
            // EMP'nin alanı komşuları da sayar, istasyona yalnız hedef karede dokunur
            return Baskin.Stations(B).Where(s => intents.Any(i => i.Kind == "emp" ? i.HasTarget && !i.TargetNone && i.TargetX == s.X && i.TargetY == s.Y : RaidInspectText.Threatens(i, s.X, s.Y)))
                .Select(s => new Baskin.Pt(s.X, s.Y)).ToList();
        }

        /// <summary>Yürüyünce bir makineye vurabileceği kareler. Tahtanın tek kopyasında kişi yerinden kaldırılıp denenir; oyun durumu değişmez.</summary>
        static List<Baskin.Pt> HitsAfterWalk(Baskin.BState B, Baskin.Unit u)
        {
            var o = new List<Baskin.Pt>();
            if (!Baskin.CanMove(B, u) || !Baskin.CanAct(B, u) || Baskin.AbilitiesOf(u).Count == 0 || !B.Units.Any(e => e.Side == 'e' && Baskin.OnBoard(e))) return o;
            var copy = B.Clone();
            var ghost = copy.Units.First(v => v.Id == u.Id);
            ghost.Moved = true;
            foreach (var p in Baskin.Reachable(B, u))
            {
                ghost.X = p.X; ghost.Y = p.Y;
                if (HitKind(copy, ghost) != null) o.Add(p);
            }
            return o;
        }

        // ---------- Yol ----------
        /// <summary>Bulunduğu kareye nişan alınmış ve yürüyebileceği, nişan alınmamış bir kare var.</summary>
        static RaidTask Dodge(Baskin.BState B, Baskin.Unit u)
        {
            if (!Baskin.CanMove(B, u)) return null;
            var aimed = Aimed(B);
            if (!aimed(u.X, u.Y)) return null;
            var safe = Baskin.Reachable(B, u).Where(p => !aimed(p.X, p.Y)).ToList();
            return safe.Count > 0 ? Task(RaidJob.Dodge, u, Closest(u, safe)) : null;
        }

        /// <summary>Kareye bir makine görünür biçimde nişan almış mı (niyetler bir kez okunur).</summary>
        static System.Func<int, int, bool> Aimed(Baskin.BState B)
        {
            var intents = Baskin.Intents(B).Where(Strikes).ToList();
            return (x, y) => intents.Any(i => RaidInspectText.Threatens(i, x, y));
        }

        /// <summary>Bu tur yürüyerek <paramref name="goals"/>'a yaklaşabilir mi. Makineler yolu kesiyorsa onlar yokmuş gibi yeniden bakılır.</summary>
        static bool Closer(Baskin.BState B, Baskin.Unit u, IReadOnlyList<Baskin.Pt> goals)
        {
            if (goals.Count == 0 || !Baskin.CanMove(B, u)) return false;
            var map = Distance(B, goals, true);
            if (map[u.Y, u.X] == Far) map = Distance(B, goals, false);
            int here = map[u.Y, u.X];
            return here > 0 && here < Far && Baskin.Reachable(B, u).Any(p => map[p.Y, p.X] < here);
        }

        /// <summary>Her karenin <paramref name="goals"/>'a adım uzaklığı (geçilmezse <see cref="Far"/>); hedef karesi dolu olsa da sayılır.</summary>
        static int[,] Distance(Baskin.BState B, IReadOnlyList<Baskin.Pt> goals, bool machinesBlock)
        {
            var map = new int[N, N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) map[y, x] = Far;
            var queue = new Queue<Baskin.Pt>();
            foreach (var g in goals) if (Inside(g.X, g.Y) && Open(B, g.X, g.Y) && map[g.Y, g.X] == Far) { map[g.Y, g.X] = 0; queue.Enqueue(g); }
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var d in Baskin.Dirs)
                {
                    int x = p.X + d[0], y = p.Y + d[1];
                    if (!Inside(x, y) || map[y, x] != Far || !Open(B, x, y)) continue;
                    // Yol tersine aranır: adım (x, y)'den p'ye atılır
                    if (B.Ev != null && !Baskin.CanStep(B, x, y, p.X, p.Y)) continue;
                    if (machinesBlock && Baskin.UnitAt(B, x, y)?.Side == 'e') continue;
                    map[y, x] = map[p.Y, p.X] + 1;
                    queue.Enqueue(new Baskin.Pt(x, y));
                }
            }
            return map;
        }

        /// <summary>İşaretin yakacağı kareler: en yakın dördü (tahtanın yarısı yanmasın).</summary>
        static List<Baskin.Pt> Closest(Baskin.Unit u, List<Baskin.Pt> tiles) =>
            tiles.OrderBy(p => System.Math.Abs(p.X - u.X) + System.Math.Abs(p.Y - u.Y)).ThenBy(p => p.Y).ThenBy(p => p.X).Take(4).ToList();

        static bool Open(Baskin.BState B, int x, int y) { var c = Baskin.CellAt(B, x, y); return c.T != "wall" && c.O == null; }
        static bool Inside(int x, int y) => x >= 0 && y >= 0 && x < N && y < N;

        static RaidTask Row(RaidJob job, Baskin.Unit u, string kind) => new RaidTask { Job = job, Unit = u.Id, Kind = kind };
        static RaidTask Task(RaidJob job, Baskin.Unit u, IReadOnlyList<Baskin.Pt> tiles) => new RaidTask { Job = job, Unit = u.Id, Tiles = tiles };
    }
}
