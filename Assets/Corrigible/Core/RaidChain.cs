using System;
using System.Collections.Generic;
using System.Linq;

namespace Corrigible.Core
{
    /// <summary>Zincirde oynanacak oda: dizini (sürüm 16'da 3, saldırı odası).</summary>
    public readonly struct RoomStep
    {
        public readonly int Room;
        public RoomStep(int room) { Room = room; }
    }

    /// <summary>
    /// Tesis baskınının oda zinciri (Docs/TESIS-BASKINLARI-TASARIMI.md §3.5, §11): saf, durumsuz, RNG'siz. Girdi her zaman
    /// <see cref="RaidParams"/> ve biten odaların raporlarıdır (+ plan ve denge). Sıradaki oda, odanın kurulum değerleri (hazırlık,
    /// izler), odayı açma, biten tahtanın raporu ve baskının sonucu buradan gelir. Simülasyon (<c>Simulation.AdvanceRaidRoom</c>), sunum
    /// ve bot aynı fonksiyonları çağırır; canlı oyun, kaydet-devam ve yeniden oynatma her odayı raporlardan kurar.
    /// Ek 5 (Ek5-A2): baskın tek odadır. Emirde kanadın tek odası (saldırı odası, <see cref="AttackRoom"/>) yazılıdır; zincirin tek adımı
    /// o odadır, tek rapor baskının son raporudur (savunma da tek oda, Ek5-S8 a).
    /// </summary>
    public static class RaidChain
    {
        /// <summary>Tesis baskını: emirde kanadın tek odası yazılı (Ek 5, sürüm 16; saldırı ve savunma). Harekât emrinde hep doğru; bekçi
        /// olarak kalır (emir yok, koddan kurulan örnek tahta ya da sürüm 15'in üç odalı emri).</summary>
        public static bool IsFacility(RaidParams p) => p?.Rooms != null && p.Rooms.Count == 1;

        /// <summary>
        /// Ek 5: saldırı odasının dizini; sonraki adımların "saldırı odası" dediği budur. Emrin son odasının dizini (sürüm 16'nın tek
        /// odalı emrinde emrin tek odası, üç odalı emirde hedef odası); emir ya da çözülen oda kimliği yoksa
        /// <see cref="FacilityMaps.AttackIndex"/> (3). Saf.
        /// </summary>
        public static int AttackRoom(RaidParams p) =>
            p?.Rooms != null && p.Rooms.Count > 0 && FacilityMaps.ParseRoomId(p.Rooms[p.Rooms.Count - 1], out _, out int index) ? index : FacilityMaps.AttackIndex;

        /// <summary>
        /// Emrin <paramref name="index"/> dizinli odasının kimliği (raporların <see cref="RoomReport.Room"/>'u ve <see cref="RoomStep.Room"/>
        /// oda dizinidir, emirdeki sıra değil: sürüm 16'nın tek odalı emrinde 3); emirde yoksa null. Saf.
        /// </summary>
        public static string RoomIdAt(RaidParams p, int index) =>
            p?.Rooms?.FirstOrDefault(id => FacilityMaps.ParseRoomId(id, out _, out int i) && i == index);

        /// <summary>Tesis aşama 11: savunma emri (<see cref="RaidParams.Mode"/> "defense"; Ek 5'te tek oda).</summary>
        public static bool IsDefense(RaidParams p) => p?.Mode == "defense";

        /// <summary>Emirdeki kırık donanım izlerinin türleri (<see cref="RaidParams.Marks"/>, "donanim"; plandaki odanın donanımı). Kırık
        /// donanım baskınlar arasında kırık kalır: hedef odasının hazırlığı sürer (belge §9.1, K30). Plan ya da iz yoksa boş.</summary>
        public static HashSet<string> MarkedDevices(RaidParams p, FacilityPlan plan)
        {
            var o = new HashSet<string>();
            if (p?.Marks == null || plan == null) return o;
            foreach (var m in p.Marks)
                if (m != null && m.Kind == FacilityMarks.Device && plan.Room(m.Room)?.Device is string d) o.Add(d);
            return o;
        }

        /// <summary>Baskının kadro boyu (raporun Team satırı sayısı).</summary>
        public static int SquadCount(RaidParams p) => Baskin.SquadOf(p).Count;

        /// <summary>Oda tohumu: baskın tohumundan türetme (G 2, A 4, H 6). S.Rng'ye dokunmaz.</summary>
        public static int RoomSeed(int raidSeed, int room) => unchecked((int)Rng.Mix((uint)raidSeed, (uint)(room * 2)));

        /// <summary>
        /// Sıradaki oda (Ek 5, Ek5-A2): rapor yoksa saldırı odası (<see cref="AttackRoom"/>, saldırıda ve savunmada); bir rapor
        /// geldiyse baskın biter (null).
        /// </summary>
        public static RoomStep? Next(RaidParams p, IReadOnlyList<RoomReport> reports) =>
            reports.Count == 0 ? new RoomStep(AttackRoom(p)) : (RoomStep?)null;

        /// <summary>Rapor baskının son odası mı: ondan sonra oynanacak oda yok (<see cref="Next"/>). Ek 5'in tek odalı emrinde her rapor son
        /// rapordur.</summary>
        public static bool EndsHere(RaidParams p, IReadOnlyList<RoomReport> before, RoomReport r) =>
            Next(p, before.Concat(new[] { r }).ToList()) == null;

        /// <summary>
        /// Odanın kurulumu: dengeden oda değerleri (<see cref="FacilityMaps.Setup"/>) ve oda tohumu; kırık donanımların hazırlığı
        /// (emirdeki izler; baskın tek oda olduğu için aynı baskında önceden kırılmış donanım olmaz). Aşama 8: emirdeki kazanımlar (<see cref="RaidParams.Perks"/>) hamle değerlerine
        /// (<see cref="MoveRules.From(Balance, RaidParams)"/>), Eşik saldırı odasının süresine işler (Ek5-S57); Açık hat kaçış başlayınca
        /// (<c>Baskin.BeginEscape</c>, Ek5-A3a).
        /// Aşama 11: emirdeki odanın izleri (<see cref="RoomSetup.Marks"/>); <paramref name="plan"/> verilirse emirdeki kırık
        /// donanım izleri de odanın hazırlığına girer (<see cref="MarkedDevices"/>). Savunma emri <see cref="SetupDefense"/>'a dallanır.
        /// </summary>
        public static RoomSetup Setup(Balance b, FacilityRoom room, RaidParams p, FacilityPlan plan = null)
        {
            if (IsDefense(p)) return SetupDefense(b, room, p);
            int idx = room.Index;
            var s = FacilityMaps.Setup(b, room, RoomSeed(p.Seed, idx));
            var perks = p.Perks ?? new List<string>();
            s.Moves = MoveRules.From(b, p);
            // Eşik (Ek5-S57): saldırı odasına +facilityThresholdTurns (sürüm 15'te giriş odasına)
            if (idx == AttackRoom(p) && perks.Contains(FacilityGear.Threshold)) s.Turns += Math.Max(0, b.facilityThresholdTurns);
            // Aşama 11: izler; izsiz emirde hiçbir şey
            if (p.Marks != null && p.Marks.Count > 0)
            {
                var mine = p.Marks.Where(m => m != null && m.Room == room.Id).ToList();
                if (mine.Count > 0) s.Marks = mine;
            }
            var broken = MarkedDevices(p, plan);
            if (broken.Contains("pano")) s.QuietTurns = b.facilityPanelQuietTurns;
            if (broken.Contains("anten")) s.MachinesLess = b.facilityAntennaMachines;
            if (broken.Contains("vana"))
            {
                if (p.MissionKind == "loot") s.StillTurns = b.facilityValveStillTurns;
                else s.TargetHpLess = b.facilityValveTargetHp;
            }
            return s;
        }

        /// <summary>
        /// Savunma odasının kurulumu (aşama 11, belge §9.2): oda değerleri ve oda tohumu, toplam süre
        /// (<see cref="Balance.facilityDefenseTurns"/>), saha rölesinin canı (Siper eki), odanın izleri ve dalgalar
        /// (<see cref="Baskin.DefenseSchedule"/>). Hazırlık yoktur. Değerler sıkıştırılır (tur, aralık,
        /// can ≥ 1; dalga, taban ≥ 0).
        /// Ek 5 (Ek5-A3b, Ek5-S8 a): savunma tek odadır (kanadın saldırı odası), dalgaların hepsi bu odaya.
        /// </summary>
        static RoomSetup SetupDefense(Balance b, FacilityRoom room, RaidParams p)
        {
            int idx = room.Index;
            var s = FacilityMaps.Setup(b, room, RoomSeed(p.Seed, idx));
            var perks = p.Perks ?? new List<string>();
            s.Moves = MoveRules.From(b, p);
            s.Defense = true;
            s.Machines = 0;
            s.Turns = DefenseTurns(b);
            s.RelayHp = DefenseRelayHp(b, perks);
            if (p.Marks != null && p.Marks.Count > 0)
            {
                var mine = p.Marks.Where(m => m != null && m.Room == room.Id).ToList();
                if (mine.Count > 0) s.Marks = mine;
            }
            s.Waves = DefenseSchedule(b, p.Tier);
            return s;
        }

        /// <summary>Savunmanın toplam süresi (tek tur sayacı): <see cref="Balance.facilityDefenseTurns"/>, en az 1.</summary>
        public static int DefenseTurns(Balance b) => Math.Max(1, b.facilityDefenseTurns);

        /// <summary>Savunmanın dalga sayısı: <see cref="Balance.facilityDefenseWaves"/>, en az 0.</summary>
        public static int DefenseWaveCount(Balance b) => Math.Max(0, b.facilityDefenseWaves);

        /// <summary>Dengeden dalga takvimi (<see cref="Baskin.DefenseSchedule"/>; savunma tahtası ve emirden önceki önizleme).</summary>
        public static List<Baskin.DefenseWave> DefenseSchedule(Balance b, int tier) =>
            Baskin.DefenseSchedule(b.facilityDefenseFirstWave, b.facilityDefenseWaveTurns, DefenseWaveCount(b), b.facilityDefenseWaveBase, tier);

        /// <summary>Saha rölesinin canı: <see cref="Balance.facilityDefenseRelayHp"/> (en az 1) + Siper'le <see cref="Balance.facilityCoverRelayHp"/>.</summary>
        public static int DefenseRelayHp(Balance b, IReadOnlyCollection<string> perks) =>
            Math.Max(1, b.facilityDefenseRelayHp) + (perks != null && perks.Contains(FacilityGear.Cover) ? Math.Max(0, b.facilityCoverRelayHp) : 0);

        /// <summary>Sıradaki odanın tahtası (<see cref="Baskin.CreateRoom"/>). Emrin odası yoksa, odalar bittiyse ya da oda planda
        /// yoksa InvalidOperationException. Oda emirden dizinle bulunur (<see cref="RoomIdAt"/>).</summary>
        public static Baskin.BState Open(Balance b, FacilityPlan plan, RaidParams p, IReadOnlyList<RoomReport> reports)
        {
            if (!IsFacility(p)) throw new InvalidOperationException("Baskının odaları yok");
            var step = Next(p, reports) ?? throw new InvalidOperationException("Baskının odaları bitti");
            string id = RoomIdAt(p, step.Room);
            var room = (id == null ? null : plan?.Room(id)) ?? throw new InvalidOperationException("Oda yok: " + (id ?? FacilityMaps.RoomId(p.SectorId, step.Room)));
            return Baskin.CreateRoom(p, room, Setup(b, room, p, plan));
        }

        /// <summary>Düşen kişi tesisten çıkarıldı mı (yaşar): son raporda gövdesi çıkarıldı (Body 2). Savunma kancası (aşama 11, K22):
        /// kazanılan savunmada odada yatan (Body 0, Fell = oda) çıkarılmış sayılır;
        /// kaybedilen ya da geri çekilinen savunmada kimse. Aşama 12: Katar'da kenardan düşen ("k")
        /// çıkarılmış sayılmaz; <see cref="RaidResult.Overboard"/>'dadır (ölmez, yatar).</summary>
        public static bool IsExtracted(RaidParams p, RoomReport last, RoomMember m)
        {
            if (IsDefense(p)) return m.State == "d" && last != null && last.Success && m.Body == 0 && m.Fell == last.Room;
            return m.State == "d" && m.Body == 2;
        }

        /// <summary>
        /// Biten tahtanın (evre won ya da lost) raporu: kadro sırasıyla kişiler, yük, ayaktaki makineler, olay nesneleri dışındaki bütün nesneler, yıkılan duvarlar, kırılan
        /// donanım; son oda bilgisi ve başarı. Sonuç <see cref="RoomReport.Decode"/>(<see cref="RoomReport.Encode"/>) kopyasıdır
        /// (yeniden oynatmadaki nesnenin aynısı).
        /// </summary>
        public static RoomReport Report(RaidParams p, IReadOnlyList<RoomReport> reports, Baskin.BState B)
        {
            if (B.Phase != "won" && B.Phase != "lost") throw new InvalidOperationException("Oda bitmedi: " + B.Phase);
            var step = Next(p, reports) ?? throw new InvalidOperationException("Baskının odaları bitti");
            if (B.Room == null || B.Room.Index != step.Room) throw new InvalidOperationException("Tahta beklenen oda değil");
            var r = new RoomReport
            {
                Room = step.Room, Turns = Math.Min(B.Turn, B.MaxTurns), End = B.Phase,
                Retreat = B.Retreated, Collateral = B.Collateral,
            };
            int count = SquadCount(p);
            for (int i = 0; i < count; i++)
            {
                var u = B.Units.FirstOrDefault(v => v.Slot == i && (Baskin.IsSpecialist(v) || Baskin.IsTurncoat(v)));
                if (u == null) throw new InvalidOperationException("Kadro yerleşmedi: " + i);
                string st = Baskin.IsTurncoat(u) ? (u.Dead && !u.Overboard && !u.Out ? "x" : "t") : u.Left ? "l" : u.Overboard ? "k" : u.Dead ? "d" : "a";
                r.Team.Add(new RoomMember
                {
                    State = st, Hp = st == "a" ? u.Hp : 0, Armor = u.Armor, Emp = u.EmpBoosts, Charges = u.Charges, Gear = u.Gear != null ? u.GearLeft : -1,
                    Fell = st == "a" ? 0 : step.Room, X = u.X, Y = u.Y,
                    // Gövde: tesisten çıkarıldı (2) ya da yerde (0). Son nefes (Unit.Breath, yalnız tesisin girişinde yazılır): ekiple gider (2)
                    Body = st != "d" ? 0 : u.Out || u.Breath && Baskin.IsFinalExit(B) ? 2 : 0,
                    Work = u.Work, Dragged = u.Dragged,
                });
            }
            if (!Baskin.IsLoot(B)) r.Cargo = -1;
            else if (B.Carrier != 0)
            {
                var c = B.Units.FirstOrDefault(v => v.Id == B.Carrier);
                // Aşama 8 (K33): yükü köpek taşıyorsa Cargo sahibin kadro sırasıdır; tesisin girişinde tahliye olmadan tahtada kalan
                // köpeğin yükü kaybedilir (taşıyıcı çıkmadı; köpek yaşar)
                bool lost = c == null || c.Dead || Baskin.IsDog(c) && Baskin.IsFinalExit(B) && !c.Out;
                r.Cargo = lost ? -2 : Baskin.IsDog(c) ? c.Owner : c.Slot;
                r.CargoDog = !lost && Baskin.IsDog(c);
            }
            // Tesis odası: yük yerde kaldı (taşıyıcı düştü, kimse almadı): baskın ikmal olarak kaybedilir
            else if (B.CargoX >= 0) r.Cargo = -2;
            else r.Cargo = -1;
            r.CargoAt = B.CargoX >= 0 ? B.CargoY * Baskin.N + B.CargoX : -1;
            foreach (var m in B.Units)
                if (m.Side == 'e' && !Baskin.IsTurncoat(m) && !m.Dead && !m.Out) r.Machines.Add(new RoomMachine { Type = m.Type, X = m.X, Y = m.Y, Hp = m.Hp, Armor = m.Armor, Unbolted = m.Unbolted, Assembled = m.Assembled });
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                {
                    var o = Baskin.CellAt(B, x, y).O;
                    if (o == null || Baskin.IsEventObject(o.K)) continue;
                    r.Objects.Add(new RoomObject { K = o.K, X = x, Y = y, Hp = o.Hp, Max = o.Max, MachineBuilt = o.MachineBuilt });
                    if (o.K == "civ") r.Civilians++;
                }
            foreach (var t in B.Rubble) r.Rubble.Add(t.Y * Baskin.N + t.X);
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                    if (Baskin.CellAt(B, x, y).Shutter && Baskin.CellAt(B, x, y).T != "wall") r.Opened.Add(y * Baskin.N + x);
            r.Crate = B.CrateOpen;
            r.Units = ReportUnits(p, B);
            // Aşama 10: bu ziyaretin sınıf sayaçları (Core sayımı; ResolveRaid tavanla toplar)
            r.Tally = B.TallyArray().ToList();
            r.Device = B.Room.Device != null && B.Room.DeviceAt is Baskin.Pt d && Baskin.CellAt(B, d.X, d.Y).O?.K != B.Room.Device ? B.Room.Device : "";
            bool defense = IsDefense(p) && B.Defense;
            r.Last = EndsHere(p, reports, r);
            // Sedye (Ek 5, Ek5-S76 a, Ek5-V426; kayıt 26): ekipten en az biri kapıdan ayakta çıktıysa saldırı odasında yatan bütün düşenler de
            // çıkarılır (Body 2). "Ayakta çıktı" tahtadan okunur (Out): geri çekilmede rapor "a" yazar ama kimse çıkmamıştır, Sedye işlemez.
            // Baskının sonucuna bakmaz (yük kaybedilse de çıkarır); vagondan düşen (k), geride kalan (l) ve dönen (t, x) gövde değildir
            if (r.Last && B.Moves != null && B.Moves.Stretcher && !defense && B.Units.Any(u => Baskin.IsSpecialist(u) && u.Out && !u.Dead))
                foreach (var m in r.Team)
                    if (m.State == "d" && m.Body == 0) m.Body = 2;
            r.Success = r.End == "won";
            return RoomReport.Decode(r.Encode());
        }

        /// <summary>
        /// Baskının sonucu, yalnız raporlardan: başarı ve geri çekilme son rapordan; kırılan sivil ve tur toplam; ayaktaki sivil her
        /// odanın son ziyaretinden toplam; can, plaka, geride kalan ve düşen son raporun kadrosundan. Son rapor Last değilse
        /// InvalidOperationException.
        /// </summary>
        public static RaidResult Result(RaidParams p, IReadOnlyList<RoomReport> reports)
        {
            var last = reports.Count > 0 ? reports[reports.Count - 1] : null;
            if (last == null || !last.Last) throw new InvalidOperationException("Baskının son odası raporlanmadı");
            var res = new RaidResult
            {
                Success = last.Success, Retreat = last.Retreat,
                // Savunmanın tur sayacı tektir: süre son raporun turudur (aşama 11)
                Collateral = reports.Sum(r => r.Collateral), Turns = IsDefense(p) ? last.Turns : reports.Sum(r => r.Turns),
                CiviliansLeft = reports.GroupBy(r => r.Room).Sum(g => g.Last().Civilians),
                Reason = "",
            };
            for (int i = 0; i < last.Team.Count; i++)
            {
                var m = last.Team[i];
                bool up = m.State == "a";
                res.Hp.Add(up ? m.Hp : 0);
                res.Armor.Add(m.Armor);
                if (m.State == "l" || m.State == "t") res.Left.Add(i);
                if (m.FieldTurned) res.Turned.Add(i);
                if (m.State == "x") res.Subdued.Add(i);
                if (m.State == "k") res.Overboard.Add(i);
                if (!up) res.Down++;
                if (IsExtracted(p, last, m)) res.Extracted.Add(i);
            }
            return res;
        }

        /// <summary>
        /// Raporun birimleri (aşama 8): kadronun köpekli her kişisi için (kadro sırasıyla) tahtadaki köpek, sonra tahtadaki ayaktaki
        /// tutsaklar ve aygıtlar (birim sırasıyla). Ekipmansız baskında boş.
        /// </summary>
        static List<RoomUnit> ReportUnits(RaidParams p, Baskin.BState B)
        {
            var o = new List<RoomUnit>();
            var squad = Baskin.SquadOf(p);
            for (int i = 0; i < squad.Count; i++)
            {
                if (squad[i].Gear != FacilityGear.Dog) continue;
                var d = B.Units.FirstOrDefault(v => Baskin.IsDog(v) && v.Owner == i);
                if (d != null) o.Add(Snap(d, d.Dead ? "d" : "a"));
            }
            foreach (var u in B.Units)
                if (Baskin.IsCaptive(u) && !u.Dead && !u.Out) o.Add(Snap(u, "a"));
            foreach (var u in B.Units)
                if (Baskin.IsGadget(u) && !u.Dead && !u.Out) o.Add(Snap(u, "a"));
            return o;
        }

        static RoomUnit Snap(Baskin.Unit u, string state) => new RoomUnit
        {
            Class = u.Class, Type = u.Type, Owner = u.Owner, State = state, Hp = state == "a" ? u.Hp : 0, Armor = u.Armor, X = u.X, Y = u.Y, Dir = u.Dir, Turns = u.Turns,
            Assembled = u.Assembled,
        };
    }
}
