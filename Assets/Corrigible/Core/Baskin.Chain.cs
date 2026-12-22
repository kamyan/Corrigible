using System;
using System.Collections.Generic;
using System.Linq;

namespace Corrigible.Core
{
    /// <summary>
    /// Tesis baskınının oda içi zincir kuralları (Docs/TESIS-BASKINLARI-TASARIMI.md §3.2–3.5): kapı kareleri, kapıya erişim ve kapıdan
    /// çıkış, kaçışın başlaması, kademe eki, kadronun yerleşimi. Sıradaki oda, rapor ve sonuç zincir katmanınındır (RaidChain); motor
    /// yalnız tek odanın tahtasını bilir. Örnek tahtada (Room null) hiçbiri çalışmaz.
    /// </summary>
    public static partial class Baskin
    {
        /// <summary>Olay nesneleri (şartın parçası ya da ürünü): oda raporuna yazılmaz.</summary>
        public static bool IsEventObject(string k) => k == "tup" || k == "kol" || k == "enkaz" || k == "varil" || k == "kereste";

        /// <summary>Kapı kareleri: kaçışta odanın girişi (Ek 5'te saldırı odasının tek kapısı: D8/E8, Katar'da H5/H4). Kaçıştan önce,
        /// savunmada (kaçış yok) ve örnek tahtada boş.</summary>
        public static IReadOnlyList<Pt> GateTiles(BState B) =>
            B.Room != null && B.Escape ? B.Room.West : (IReadOnlyList<Pt>)Array.Empty<Pt>();

        /// <summary>Ek 5 (Ek5-A3a): tahta baskının saldırı odası mı (emrin <see cref="RaidChain.AttackRoom"/> dizinli odası; tek odalı
        /// emirde kanadın tek odası). Örnek tahtada false. Saf.</summary>
        public static bool IsAttackRoom(BState B) => B?.Room != null && B.Room.Index == RaidChain.AttackRoom(B.Params);

        /// <summary>
        /// Tesisin girişi: kapı kareleri tahliyedir (Out). Ek 5 (Ek5-A3a, Ek5-S7 c): saldırı odasının kaçışı (kasa açıldıktan,
        /// taşıyıcısız görevde hedef kırıldıktan sonra; savunma değil). Sürüm 15'te kaçıştaki giriş odasıydı (G dönüşü). Saf.
        /// </summary>
        public static bool IsFinalExit(BState B) => B?.Room != null && B.Escape && !B.Defense && IsAttackRoom(B);

        public static bool IsGateTile(BState B, int x, int y) => GateTiles(B).Any(t => t.X == x && t.Y == y);

        /// <summary>Kapıya erişim (Ek5-A3a; <see cref="DoorReach"/>).</summary>
        public enum DoorReachState
        {
            /// <summary>Kapı karesinde duruyor ama çıkmadı (yürüdü, sürükledi, itildi, çekildi, kaydı, koştu ya da kaçış başlarken oradaydı);
            /// kendi turunda kartın Çık satırıyla (<see cref="EnterGate"/>) çıkar.</summary>
            AtDoor,
            /// <summary>Bu tur kendi yürüyüşüyle (<see cref="Reachable"/>) bir kapı karesine basabilir: basınca kapıda durur, Çık ile çıkar
            /// (22 Aralık 2026; eskiden basınca çıkardı).</summary>
            Reaches,
            /// <summary>Bu tur kapıya yetişemez (yürüdü, kilitli ya da donmuş, kapı yürüyüşünün dışında, oyuncu evresi değil).</summary>
            Cannot,
        }

        /// <summary>
        /// Ek 5 (Ek5-A3a) salt okuyucu: tesisin girişinde (<see cref="IsFinalExit"/>) tahtadaki her ayakta uzmanın kapıya erişimi, birim
        /// sırasıyla (<see cref="DoorReachState"/>). Kapıya basan kapıda durur (22 Aralık 2026; Ek5-S7 c'de hemen çıkardı), çıkan
        /// uzman (Out) listede yer almaz. Tesisin girişi değilse (kaçıştan önce, savunma, örnek tahta) boş. Köpek, tutsak ve aygıt sayılmaz.
        /// Durumu değiştirmez, RNG çekmez.
        /// </summary>
        public static List<(int Unit, DoorReachState State)> DoorReach(BState B)
        {
            var o = new List<(int, DoorReachState)>();
            if (!IsFinalExit(B)) return o;
            foreach (var u in B.Units)
            {
                if (!IsSpecialist(u) || !OnBoard(u)) continue;
                var s = IsGateTile(B, u.X, u.Y) ? DoorReachState.AtDoor
                    : CanMove(B, u) && Reachable(B, u).Any(t => IsGateTile(B, t.X, t.Y)) ? DoorReachState.Reaches
                    : DoorReachState.Cannot;
                o.Add((u.Id, s));
            }
            return o;
        }

        /// <summary>
        /// Kaçış başlar (kasa açıldı ya da son hedef kırıldı). Tesis odasında, savunma dışında, Açık hat kazanımı emirdeyse
        /// (<see cref="MoveRules.OpenLineTurns"/> &gt; 0) kopya dolapları sonraki o kadar tur makine uyandırmaz (<see cref="BState.QuietTurns"/>).
        /// Kaçış zaten başladıysa hiçbir şey yapmaz. RNG çekmez; önizleme kopyada aynı yoldan geçer (önizleme = uygulama).
        /// </summary>
        static void BeginEscape(BState B)
        {
            if (B.Escape) return;
            B.Escape = true;
            if (B.Room == null || B.Defense || B.Moves == null || B.Moves.OpenLineTurns <= 0) return;
            B.QuietTurns = Math.Max(B.QuietTurns, B.Turn + B.Moves.OpenLineTurns);
            Say(B, Loc.F("Açık hat: kopya dolapları sonraki {0} tur makine uyandırmaz.", B.Moves.OpenLineTurns), "good");
        }

        /// <summary>Kapıdan çıkabilir mi (<see cref="EnterGate"/>'in önkoşulu): oyuncu evresi, tahtada, kapı karesinde; uzman, tesisin girişinde
        /// (<see cref="IsFinalExit"/>) köpek de. Tutsak ve aygıt çıkmaz. Yürüyüş ve yetenek hakkına bakmaz.</summary>
        public static bool CanEnterGate(BState B, Unit u) =>
            B != null && u != null && B.Phase == "player" && OnBoard(u) && u.Side == 'p' && IsGateTile(B, u.X, u.Y) && (IsSpecialist(u) || IsDog(u) && IsFinalExit(B));

        /// <summary>
        /// Kapıdan çıkış (22 Aralık 2026: kartın Çık satırı; kapıya basan artık kendiliğinden çıkmaz): kapı karesinde duran (yürüyerek, sürükleyerek,
        /// itilerek, çekilerek, kayarak ya da kurulumda gelen) uzman ve tesisin girişinde köpek kendi turunda adım harcamadan çıkar (<see cref="Evacuate"/>;
        /// kapı kareleri yalnız kaçışta vardır). Uzmanın kapıya sürüklediği ve hâlâ onun karesinde yatan gövde onunla çıkar (Out;
        /// <see cref="GateBodyOf"/>); kapıda kendiliğinden düşmüş gövde gitmez. Son uzman çıkınca tesisin girişinde kapıda duran köpek de onunla
        /// çıkar (köpek tek başına tahtada kalıp yükü kaybettirmesin; eskiden kapıya basınca çıkmıştı). Moved/Acted'e bakmaz, değiştirmez. Geri alınır.
        /// </summary>
        public static bool EnterGate(BState B, int uid)
        {
            var u = ById(B, uid);
            if (!CanEnterGate(B, u)) return false;
            Snapshot(B);
            var body = GateBodyOf(B, u);
            Evacuate(B, u);
            if (body != null) body.Out = true;
            u.GateBody = 0;
            if (IsSpecialist(u) && !Alive(B, 'p').Any(IsSpecialist) && !B.Units.Any(v => IsSpecialist(v) && !v.Dead && v.Cab))
                foreach (var dog in B.Units.Where(v => IsDog(v) && CanEnterGate(B, v)).ToList()) Evacuate(B, dog);
            CheckEscape(B);
            return true;
        }

        /// <summary>Çık'ta uzmanla çıkacak gövde (22 Aralık 2026): uzmanın kapıya sürüklediği (<see cref="Unit.GateBody"/>), hâlâ yatan, tesiste ve
        /// uzmanın karesinde duran ekip uzmanı; yoksa null. Sunum (kartın Çık satırının "gövdeyle" değeri) da bunu okur.</summary>
        public static Unit GateBodyOf(BState B, Unit u)
        {
            if (B == null || u == null || u.GateBody == 0 || !IsSpecialist(u)) return null;
            var body = ById(B, u.GateBody);
            return body != null && body.Dead && !body.Out && !body.Overboard && body.Side == 'p' && IsSpecialist(body) && body.X == u.X && body.Y == u.Y ? body : null;
        }

        /// <summary>Zorluk kademesinin makine eki: kademe başına bir, takviye bölgesinde bir, sertleştirilmiş sunucu görevinde ek.</summary>
        internal static int TierExtra(RaidParams p) =>
            Math.Max(0, p.Tier - 1) + (p.Traits.Contains("takviye") ? 1 : 0) + Math.Max(0, p.ExtraMachines);

        /// <summary>Emirdeki kadro (kadro sırasıyla) ayrılmış karelerine; karesi olmayan konmaz.</summary>
        static void AddSquad(BState B, RaidParams p, List<SquadSlot> squad, List<Pt?> spots)
        {
            for (int i = 0; i < squad.Count; i++)
            {
                if (!(spots[i] is Pt at)) continue;
                var u = SquadUnit(B, p, squad[i], at.X, at.Y);
                u.Slot = i;
                B.Units.Add(u);
            }
        }

        /// <summary>
        /// Kaydırılan makinenin karesi: kaynaktan (geçilmez olsa da) başlayan BFS ile yürüyüş uzaklığı en küçük aday (eşitlikte küçük
        /// y, sonra küçük x); BFS'le aday yoksa Manhattan uzaklığı en küçük aday; o da yoksa null. Aday: geçilebilir, birim yok,
        /// geçit ve menfez değil, kadro karesi ve parça karesi değil.
        /// </summary>
        static Pt? NearestOpen(BState B, Pt from, HashSet<int> taken, HashSet<int> excluded)
        {
            bool Cand(int x, int y)
            {
                if (!Passable(B, x, y) || UnitAt(B, x, y) != null) return false;
                var c = CellAt(B, x, y);
                int k = y * N + x;
                return c.Door == 0 && c.Vent == 0 && !taken.Contains(k) && !excluded.Contains(k);
            }
            Pt? Better(Pt? best, Pt t, int[,] d) =>
                best == null || d[t.Y, t.X] < d[best.Value.Y, best.Value.X] ? t : best;
            var dist = new int[N, N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) dist[y, x] = -1;
            if (Inb(from.X, from.Y))
            {
                var q = new Queue<Pt>();
                dist[from.Y, from.X] = 0;
                q.Enqueue(from);
                while (q.Count > 0)
                {
                    var p = q.Dequeue();
                    foreach (var d in Dirs)
                    {
                        int x = p.X + d[0], y = p.Y + d[1];
                        if (!Passable(B, x, y) || dist[y, x] >= 0) continue;
                        dist[y, x] = dist[p.Y, p.X] + 1;
                        q.Enqueue(new Pt(x, y));
                    }
                }
            }
            Pt? best = null;
            // AllTiles y, x sırasıyla: "küçükten büyüğe" karşılaştırmada ilk bulunan eşitliği kazanır
            foreach (var t in AllTiles())
                if (dist[t.Y, t.X] >= 0 && Cand(t.X, t.Y)) best = Better(best, t, dist);
            if (best != null) return best;
            var man = new int[N, N];
            foreach (var t in AllTiles()) man[t.Y, t.X] = Man(t.X, t.Y, from.X, from.Y);
            foreach (var t in AllTiles())
                if (Cand(t.X, t.Y)) best = Better(best, t, man);
            return best;
        }
    }
}
