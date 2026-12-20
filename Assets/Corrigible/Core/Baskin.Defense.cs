using System;
using System.Collections.Generic;
using System.Linq;

namespace Corrigible.Core
{
    /// <summary>
    /// Tesis aşama 11: savunmanın tahtası (Docs/TESIS-BASKINLARI-TASARIMI.md §9.2; uygulama tasarımı §2.3–2.9). Savunma
    /// emri (<see cref="RaidParams.Mode"/> "defense") aynı oda zinciriyle oynanır; oda kurulumu <c>RaidChain.SetupDefense</c>'tır,
    /// tahta <see cref="DefenseBoard"/>. Barikat turu (ilk tur makinesiz), dalgalar odanın kapısından (<see cref="DefenseSchedule"/>),
    /// saha rölesi (kırılırsa kayıp), süre
    /// dolunca ayakta biri varsa kanat tutulur. Uyanma, şart takvimi ve tetikleri, hazırlık yoktur; şart parçaları yerindedir. Her kural
    /// <see cref="BState.Defense"/> arkasındadır: saldırı ve örnek tahta değişmez. Dalga türleri dalga başına ayrı akıştan çekilir
    /// (<c>Rng.Mix</c>); tahtanın kendi akışı (<c>Rnd</c>) yalnız makine planında çekilir. S.Rng'ye dokunmaz.
    /// Ek 5 (Ek5-A3b, Ek5-S8 a): savunma tek odadır, kanadın saldırı odası. Saha rölesi hedefin yerinde, ekip rölenin yanında başlar
    /// (<see cref="RelayTiles"/>), dalgalar odanın tek kapısından gelir (<see cref="IncomingTile"/>). Savunma tahtasında kapı karesi yoktur
    /// (<see cref="GateTiles"/>: kaçış yok): İÇERİ ÇEKİL, terk edilen oda, takipçiler ve dalga gecikmesi yoktur.
    /// </summary>
    public static partial class Baskin
    {
        /// <summary>Saha rölesinin nesne kimliği (savunmanın hedef odasında hedef dolabın yerinde).</summary>
        public const string RelayKind = "role";
        /// <summary>Makine aklı (belge §15): röleye vuruşun puanı (uzmanın 10'u ile yaralı uzmanın 14'ü arası) ve patlama alanındaki
        /// rölenin katkısı. Kod sabiti; ölçümle doğrulanır.</summary>
        const double RelayHitScore = 11, RelayBlastScore = 6;
        /// <summary>Dalga türlerinin akış tuzu (dalga numarası eklenir).</summary>
        const uint WaveSalt = 0x57415645u;

        /// <summary>Yerleşmeyi bekleyen makine: dalga numarası (1'den), tür, can, zırh, sökük cıvata ve geliş turu.</summary>
        public sealed class Incoming
        {
            public int Wave;
            public string Type;
            public int Hp, Armor;
            public bool Unbolted, Assembled;
            public int Arrive;
            public Incoming Clone() => (Incoming)MemberwiseClone();
        }

        /// <summary>
        /// Savunma dalgası: numarası (1'den), çıkış turu, geliş turu ve makine sayısı; okuyucuda (<see cref="DefenseWaves"/>) ayrıca
        /// yerleşen ve kuyrukta bekleyen makine sayısı.
        /// </summary>
        public sealed class DefenseWave
        {
            public int N, Depart, Arrive, Count;
            public int Arrived, Queued;
        }

        /// <summary>Sonraki turlarda gelecek makine (<see cref="DefenseIncoming"/>): geliş turu, dalga, tür ve tahmini karesi
        /// (yalnız sonraki tur gelecekler için; yer yoksa ya da daha sonra gelecekse −1).</summary>
        public sealed class IncomingView
        {
            public int Turn, Wave, X = -1, Y = -1;
            public string Type;
        }

        // ---------- Dalga takvimi ----------
        /// <summary>Bir dalganın makine sayısı: taban (en az 0) + en çok 3 olmak üzere kademe (K14; kademe 1/2/3/4 → taban 1 ile 2/3/4/4).</summary>
        public static int DefenseWaveSize(int baseSize, int tier) => Math.Max(0, baseSize) + Math.Min(Math.Max(0, tier), 3);

        /// <summary>
        /// Dalga takvimi (saf, çekimsiz). Dalga k (1..<paramref name="waves"/>) <c>D = first + (k−1) × interval</c> turunda çıkar ve
        /// <c>baseSize + min(tier, 3)</c> makinedir; gelişi <c>max(D, 2)</c>: ilk tur (barikat) makinesizdir.
        /// </summary>
        public static List<DefenseWave> DefenseSchedule(int first, int interval, int waves, int baseSize, int tier)
        {
            var o = new List<DefenseWave>();
            first = Math.Max(1, first);
            interval = Math.Max(1, interval);
            int size = DefenseWaveSize(baseSize, tier);
            for (int k = 1; k <= waves; k++)
            {
                int d = first + (k - 1) * interval;
                o.Add(new DefenseWave { N = k, Depart = d, Arrive = Math.Max(d, 2), Count = size });
            }
            return o;
        }

        // ---------- Kurulum ----------
        /// <summary>
        /// Savunma odasının tahtası (<see cref="CreateRoom"/> <see cref="RoomSetup.Defense"/> iken; <see cref="RoomBoard"/> kalıbı): tur
        /// 1'den, süre toplam (Kısa nöbet uygulanmaz), uyanma yok, olay durumu yok ama hücreler kademenin şartlı hâlinden
        /// (parçalar yerinde, nesne olan parça sıradan nesne), önlem kaplaması ve izler (plan = emirdeki tahta), hedef
        /// dolabın yerine saha rölesi (<see cref="RoomSetup.RelayHp"/>). Kadro rölenin yanında (Ek5-A3b, <see cref="RelayTiles"/>); köpek
        /// ardından. Başlangıç makinesi yok (barikat turu);
        /// bu odaya düşen dalgalar <see cref="BState.Incoming"/>'de, dalga türleri dalga başına ayrı akıştan. Tahtanın
        /// kendi akışından yalnız boş çekim 1.
        /// </summary>
        internal static BState DefenseBoard(RaidParams p, FacilityRoom room, RoomSetup setup)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            if (room == null) throw new ArgumentNullException(nameof(room));
            if (setup == null) throw new ArgumentNullException(nameof(setup));
            if (room.Event != null && !string.IsNullOrEmpty(p.Event) && p.Event != room.Event)
                throw new ArgumentException("Baskının olayı odanın olayı değil: " + p.Event + " / " + room.Event + " (" + room.Id + ")", nameof(p));
            var B = new BState
            {
                Params = p, Rs = setup.Seed, Room = room, Layout = room.NameKey,
                Turn = 1, MaxTurns = Math.Max(1, setup.Turns), SpawnPerTurn = 0, IsCore = false,
                Signature = string.IsNullOrEmpty(p.Signature) ? null : p.Signature,
                EnemyHp = p.Traits.Contains("guclu") ? 1 : 0,
                EnemyMove = p.Traits.Contains("devriye") ? 1 : 0,
                Fog = p.Traits.Contains("sis"),
                Smart = p.Tactics > 0,
                Moves = setup.Moves ?? MoveRules.From(null),
                Defense = true,
            };
            Rnd(B);
            bool eventOn = room.Event != null && !string.IsNullOrEmpty(p.Event);
            var src = !eventOn ? room.BaseCells : p.Tier >= 3 ? room.Cells3 : room.Cells1;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var c = src[y, x].Clone();
                    var o = c.O;
                    if (o != null)
                    {
                        int hp = o.Hp;
                        if (IsTarget(o.K)) { o.K = "node"; hp = 4; }
                        else if (o.K == "civ") hp = Math.Max(1, p.CivilianHp);
                        else if (o.K == "cool" || o.K == "tup" || o.K == "kol" || o.K == "varil" || o.K == "kereste") hp = 1;
                        else if (o.K == "spawner") hp = 2;
                        else if (IsDevice(o.K)) hp = Math.Max(1, setup.DeviceHp);
                        o.Hp = o.Max = hp;
                    }
                    B.Cells[y, x] = c;
                }
            // Önlem kaplaması ve izler saldırı tahtasının sırasıyla (hedef dolap henüz dolap: plan = emirdeki tahta)
            ApplyCounterCells(B.Cells, room, eventOn, B.Moves.DoubleWall, B.Moves.Emitter, B.Moves.DoubleWalls, B.Moves.EmitterHp);
            if (setup.Marks != null && setup.Marks.Count > 0) FacilityMarks.Apply(B.Cells, room, setup.Marks, B.Rubble, eventOn);
            // Saha rölesi hedefin yerinde (sunucu dolabı ya da ikmal kasası)
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                    if (B.Cells[y, x].O is Obj t && IsTarget(t.K)) B.Cells[y, x].O = NewObj(RelayKind, Math.Max(1, setup.RelayHp));
            B.Exits = new List<Pt>(room.West);
            var excluded = eventOn ? new HashSet<int>(room.PartTiles(3)) : new HashSet<int>();
            var squad = SquadOf(p);
            var extra = EnteringUnits(B, squad);
            int count = squad.Count + extra.Count;
            // Ek 5 (Ek5-A3b, Ek5-S8 a): tek odalı savunmada ekip saha rölesinin yanında başlar (dalgalar kapıdan gelir); röle yoksa batı
            // girişinden
            var relay = RelayAt(B);
            var spots = relay != null ? RelayTiles(B, relay.Value, excluded, count)
                : SquadTiles(B, room, excluded, count);
            AddSquad(B, p, squad, spots);
            AddUnits(B, extra, spots.Skip(squad.Count).ToList());
            // Gelecekler: dalgalar (numara ve sıra)
            if (setup.Waves != null)
                foreach (var w in setup.Waves.Where(w => w != null).OrderBy(w => w.N))
                {
                    B.Waves.Add(new DefenseWave { N = w.N, Depart = w.Depart, Arrive = w.Arrive, Count = w.Count });
                    var r = new Rng(Rng.Mix(unchecked((uint)p.Seed), WaveSalt + (uint)w.N));
                    for (int i = 0; i < w.Count; i++)
                    {
                        var tp = WakeType(B, r.Next());
                        B.Incoming.Add(new Incoming { Wave = w.N, Type = tp, Hp = UnitTypes[tp].Hp + B.EnemyHp, Armor = UnitTypes[tp].Armor, Arrive = w.Arrive });
                    }
                }
            Say(B, Loc.F("Savunma: {0}. turun sonuna kadar dayan. Bu tur barikat turu: makine yok.", B.MaxTurns), "sys");
            Say(B, Loc.T("Saha rölesini koru: kırılırsa kanat düşer."), "sys");
            return B;
        }

        /// <summary>
        /// Ek 5 (Ek5-A3b, Ek5-S8 a): tek odalı savunmada kadronun (ve ardından köpeklerin) kareleri, sırayla: saha
        /// rölesinin dik komşularına yürüme uzaklığı (<see cref="Steps"/>; duvar ve nesne geçilmez, birimler sayılmaz) en küçük boş zemin
        /// (kapı, menfez, döküm oluğu ve parça karesi değil; eşitlikte küçük y, sonra küçük x). Uzaklık 0 rölenin bitişiğidir. Yer yoksa
        /// null. Çekimsiz.
        /// </summary>
        static List<Pt?> RelayTiles(BState B, Pt relay, HashSet<int> excluded, int count)
        {
            var s = Steps(B, Dirs.Select(d => new Pt(relay.X + d[0], relay.Y + d[1])));
            var o = new List<Pt?>();
            var taken = new HashSet<int>();
            for (int i = 0; i < count; i++)
            {
                Pt? best = null;
                foreach (var t in AllTiles())
                {
                    var c = CellAt(B, t.X, t.Y);
                    if (c.T != "floor" || c.O != null || c.Door != 0 || c.Vent != 0 || c.Melt || excluded.Contains(Key(t)) || taken.Contains(Key(t)) || s[t.Y, t.X] < 0) continue;
                    if (best == null || s[t.Y, t.X] < s[best.Value.Y, best.Value.X]) best = t;
                }
                o.Add(best);
                if (best != null) taken.Add(Key(best.Value));
            }
            return o;
        }

        // ---------- Tur sonu ----------
        /// <summary>
        /// Gelen makinelerin yerleşimi (<see cref="EndTurn"/>'de tur arttıktan sonra, plandan önce; çekimsiz): geliş turu gelmiş girdiler
        /// sırayla. Kare: batı girişi sırasıyla boş olan, yoksa batıdan yürüme uzaklığı en küçük boş zemin
        /// (<see cref="IncomingTile"/>). Yer yoksa ya da makine sınırı doluysa girdi ve ardındakiler kuyrukta kalır, sonraki tur yeniden
        /// denenir. Fx "spawn" (her makine) ve "wave" (dalganın bu turda ilk yerleşeninde; N dalga, Unit adet).
        /// </summary>
        static void PlaceIncoming(BState B)
        {
            if (B.Incoming.Count == 0 || B.Phase != "player" || B.Room == null) return;
            var keep = new List<Incoming>();
            var placed = new List<(Incoming In, Unit U)>();
            bool blocked = false;
            foreach (var inc in B.Incoming)
            {
                if (blocked || inc.Arrive > B.Turn) { keep.Add(inc); continue; }
                var at = Machines(B) < MaxEnemies ? IncomingTile(B, null) : null;
                if (at == null) { blocked = true; keep.Add(inc); continue; }
                var u = NewUnit(B, inc.Type, at.Value.X, at.Value.Y);
                u.Hp = Math.Max(1, Math.Min(u.Max, inc.Hp));
                u.Armor = Math.Max(0, inc.Armor);
                u.Unbolted = inc.Unbolted;
                u.Assembled = inc.Assembled;
                B.Units.Add(u);
                AddFx(B, new Fx { K = "spawn", X = u.X, Y = u.Y });
                placed.Add((inc, u));
            }
            B.Incoming = keep;
            foreach (var g in placed.GroupBy(x => x.In.Wave))
            {
                var first = g.First().U;
                int n = g.Count();
                AddFx(B, new Fx { K = "wave", X = first.X, Y = first.Y, N = g.Key, Unit = n });
                Say(B, Loc.F("Dalga {0}: {1} makine giriş kapısında.", g.Key, n), "bad");
            }
        }

        /// <summary>Gelen makinenin karesi: batı girişi sırasıyla boş olan (geçilebilir, ayakta birim yok); yoksa batıdan yürüme uzaklığı
        /// en küçük boş zemin (kablo, kapı ve menfez değil; eşitlikte küçük y, x). <paramref name="taken"/> ayrıca dolu sayılır.</summary>
        static Pt? IncomingTile(BState B, HashSet<int> taken)
        {
            var s = ExitSteps(B);
            bool Free(int x, int y) => Passable(B, x, y) && UnitAt(B, x, y) == null && (taken == null || !taken.Contains(y * N + x));
            foreach (var w in B.Room.West) if (Free(w.X, w.Y)) return w;
            Pt? best = null;
            foreach (var t in AllTiles())
            {
                var c = CellAt(B, t.X, t.Y);
                if (s[t.Y, t.X] < 0 || c.T != "floor" || c.Door != 0 || c.Vent != 0 || !Free(t.X, t.Y)) continue;
                if (best == null || s[t.Y, t.X] < s[best.Value.Y, best.Value.X]) best = t;
            }
            return best;
        }

        /// <summary>Savunmanın süresi doldu (son turun makine evresinden sonra): ekipten biri ayaktaysa kanat tutuldu;
        /// röle kırılınca baskın zaten kaybedilmiştir.</summary>
        static void DefenseTimeUp(BState B)
        {
            if (B.Units.Any(u => IsSpecialist(u) && !u.Dead && !u.Out))
            {
                B.Phase = "won";
                B.OutcomeSuccess = true;
                B.OutcomeReason = Loc.T("Kanat tutuldu.");
                Say(B, B.OutcomeReason, "good");
                return;
            }
            Lose(B, Loc.T("Ekibin tamamı yere düştü."));
        }

        /// <summary>Saha rölesi kırıldı (<see cref="HurtObj"/>; her kaynak): savunma kaybedilir. Fx "relay-break".</summary>
        static void RelayBroken(BState B, int x, int y)
        {
            AddFx(B, new Fx { K = "relay-break", X = x, Y = y, Obj = RelayKind });
            if (B.Phase != "player") return;
            Say(B, Loc.T("Saha rölesi kırıldı."), "bad");
            Lose(B, Loc.T("Saha rölesi kırıldı."));
        }

        static Pt? RelayAt(BState B)
        {
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) if (B.Cells[y, x].O?.K == RelayKind) return new Pt(x, y);
            return null;
        }

        // Baştaki "1:" sürüm 15'in odadan odaya değişen başlangıç turuydu; tek odada sabit, imza dizgisi değişmesin diye yazılır
        static string DefenseSignature(BState B) =>
            "1:" + string.Join(",", B.Incoming.Select(i => $"{i.Wave}{i.Type}{i.Hp}.{i.Armor}{(i.Unbolted ? "U" : "")}{(i.Assembled ? "M" : "")}@{i.Arrive}"));

        // ---------- Okuyucular (saf; sunum ve bot) ----------
        /// <summary>Savunma tahtası mı.</summary>
        public static bool IsDefense(BState B) => B != null && B.Defense;

        /// <summary>Bu odanın dalgaları (numara sırasıyla; gecikme dahil): çıkış ve geliş turu, makine sayısı, yerleşen ve geliş turu
        /// gelmiş ama kuyrukta bekleyen makine. Savunma değilse boş.</summary>
        public static List<DefenseWave> DefenseWaves(BState B)
        {
            var o = new List<DefenseWave>();
            if (!IsDefense(B)) return o;
            foreach (var w in B.Waves)
            {
                int left = B.Incoming.Count(i => i.Wave == w.N);
                o.Add(new DefenseWave
                {
                    N = w.N, Depart = w.Depart, Arrive = w.Arrive, Count = w.Count,
                    Arrived = B.Turn >= w.Arrive ? Math.Max(0, w.Count - left) : 0,
                    Queued = B.Incoming.Count(i => i.Wave == w.N && i.Arrive <= B.Turn),
                });
            }
            return o;
        }

        /// <summary>
        /// Bu turdan sonra gelecek makineler, bekleme sırasıyla: geliş turu (kuyruktaki için sonraki tur), dalga, tür; sonraki tur
        /// gelecekler için yerleşimin bugünkü tahtadaki tahmini karesi (makine sınırı ve yer; makineler bu arada yer değiştirir). Savunma
        /// değilse boş. Çekimsiz, tahtayı değiştirmez.
        /// </summary>
        public static List<IncomingView> DefenseIncoming(BState B)
        {
            var o = new List<IncomingView>();
            if (!IsDefense(B) || B.Room == null) return o;
            var taken = new HashSet<int>();
            int room = MaxEnemies - Machines(B);
            foreach (var inc in B.Incoming)
            {
                var v = new IncomingView { Turn = Math.Max(inc.Arrive, B.Turn + 1), Wave = inc.Wave, Type = inc.Type };
                if (v.Turn == B.Turn + 1 && room > 0)
                {
                    var at = IncomingTile(B, taken);
                    if (at != null) { v.X = at.Value.X; v.Y = at.Value.Y; taken.Add(at.Value.Y * N + at.Value.X); room--; }
                    else room = 0;
                }
                o.Add(v);
            }
            return o;
        }

        /// <summary>Saha rölesinin canı ve azami canı; tahtada röle yoksa −1.</summary>
        public static int RelayHp(BState B) => RelayAt(B) is Pt t ? CellAt(B, t.X, t.Y).O.Hp : -1;
        public static int RelayMax(BState B) => RelayAt(B) is Pt t ? CellAt(B, t.X, t.Y).O.Max : -1;

        /// <summary>Savunmada odanın ilk turu (barikat turu: makine yok).</summary>
        public static bool BarricadeTurn(BState B) => IsDefense(B) && B.Turn == 1;

        /// <summary>TUR BİTİR verilebilir: oyuncu evresi.</summary>
        public static bool CanEndTurn(BState B) => B != null && B.Phase == "player";

        /// <summary>Yalnız testler: makine planı (<see cref="PlanEnemies"/>).</summary>
        internal static void TestPlan(BState B) => PlanEnemies(B);
    }
}
