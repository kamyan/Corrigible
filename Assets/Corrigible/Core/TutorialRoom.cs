using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Corrigible.Core
{
    /// <summary>
    /// Öğretici baskın (21 Aralık 2026; Docs/OGRETICI-TASARIMI.md §4, Ö-K1 ve Ö-K5): rehberli harekâtın (<see cref="Balance.guidedCampaign"/>)
    /// ilk baskını elle çizilmiş sabit odada geçer; rehbersiz harekâtın ilk baskını kanadın üretilmiş odasıdır.
    /// <list type="bullet">
    /// <item>Oda (<see cref="Rows"/>): 8 × 8, kapı kuzeyde (D8, E8), ortada ikmal sandığı, üç telsiz istasyonu, beş duvar; kepenk, menfez,
    /// büyük sandık, kopya dolabı (uyanma), donanım ve oda kuralı yok. Odanın kimliği kanadın saldırı odasınınkidir (rapor dizini 3).</item>
    /// <item>Makineler sabit karelerde: bakım robotu (G6) ve dron (B6); ilk turun planı yürüyüşsüz, yerlerinde nişan alırlar (dron A3'teki
    /// istasyona, robot H6'daki istasyona). Oda tohumu sabittir (<see cref="Seed"/>): tahta her harekâtta aynı, yalnız kadronun değerleri
    /// panodaki kişilerinkidir.</item>
    /// <item>Senaryo (<see cref="Script"/>): Teknisyen dronu sabotajla duvara iter, Analist robotu kancayla çeker, EMP onu bitirir; Analist
    /// sandığı açar, öbür ikisi kapıdan çıkar, Analist sandıkla çıkar (üç tur). Her kurucu kadrosunda (HAREKET ≥ 3, güç ve EMP hücresi ne
    /// olursa olsun) kazanır.</item>
    /// <item>Dönüşte odanın gerçek kanat olmadığı yerler atlanır (<see cref="RaidParams.Tutorial"/>): teyp (kanadın planı öğrenilmez),
    /// kalıcı izler ve YZ'nin önlem sayımı. Ödül, sektörün alınması, kadronun dönüşü olağandır.</item>
    /// <item>Kayıt: işaret emirde dengeden ve durumdan türetilir (yeniden oynatmada aynı). Rehberli kaydın tesis izi <see cref="Fingerprint"/>
    /// ekini taşır; oda değişirse <see cref="Version"/> artar, eski rehberli kayıt yeniden oynatılmaz (sessizce ayrışmaz).</item>
    /// </list>
    /// </summary>
    public static class TutorialRoom
    {
        /// <summary>Odanın ve senaryonun sürümü; rehberli kaydın tesis izine girer (<see cref="FacilityMaps.FingerprintFor"/>).</summary>
        public const int Version = 1;
        /// <summary>Oda tohumu (makinelerin nişan eşitliği bu akıştan; S.Rng'ye dokunmaz).</summary>
        public const int Seed = 20261221;
        /// <summary>Rehberli kaydın tesis izi eki ("t1").</summary>
        public static string Fingerprint => "t" + Version.ToString(CultureInfo.InvariantCulture);
        /// <summary>Odanın adı (tahtanın başlığı).</summary>
        public static readonly string NameKey = Loc.N("EĞİTİM ODASI");

        /// <summary>
        /// Odanın satırları (gerçek koordinat; y = 0 en üst satır, tahtada 8. sıra): E kapı, C ikmal sandığı, S telsiz istasyonu, # duvar.
        /// Dönüş 3: kanonik batı girişi kuzeyde.
        /// </summary>
        public static readonly string[] Rows =
        {
            "...EE...",
            "........",
            "#......S",
            "#.......",
            "...C.#..",
            ".S...#..",
            "..#.....",
            "......S.",
        };

        /// <summary>Bakım robotunun ve dronun sabit kareleri.</summary>
        public static readonly Baskin.Pt Maintenance = new Baskin.Pt(6, 2), Drone = new Baskin.Pt(1, 2);

        /// <summary>Senaryonun adımı: uzmanın türü ("tek", "emp", "ana") ve hedef kare; tur sonunda tür ve kare yoktur.</summary>
        public sealed class Step
        {
            public const string Walk = "move", Ability = "act", EndTurn = "end";
            public string Kind, Unit;
            public int X, Y;
            public bool IsEnd => Kind == EndTurn;
            public override string ToString() => IsEnd ? "e" : (Kind == Walk ? "m:" : "a:") + Unit + "." + X.ToString(CultureInfo.InvariantCulture) + "." + Y.ToString(CultureInfo.InvariantCulture);
        }

        static Step M(string unit, int x, int y) => new Step { Kind = Step.Walk, Unit = unit, X = x, Y = y };
        static Step A(string unit, int x, int y) => new Step { Kind = Step.Ability, Unit = unit, X = x, Y = y };
        static Step E() => new Step { Kind = Step.EndTurn };

        /// <summary>
        /// Senaryo, sırasıyla. 1. tur: Teknisyen C6'ya yürür, B6'daki dronu sabotajla A6'daki duvara iter (düşer); Analist D6'ya yürür, G6'daki
        /// robotu kancayla F6'ya çeker; EMP F8'e yürür, F6'yı vurur (robot düşer); tur biter. 2. tur: Analist D5'e yürür, D4'teki sandığı açar
        /// (kaçış başlar); EMP E8'den, Teknisyen D8'den çıkar; tur biter. 3. tur: Analist D8'den sandıkla çıkar, baskın kazanılır.
        /// </summary>
        public static readonly IReadOnlyList<Step> Script = new[]
        {
            M("tek", 2, 2), A("tek", 1, 2), M("ana", 3, 2), A("ana", 6, 2), M("emp", 5, 0), A("emp", 5, 2), E(),
            M("ana", 3, 3), A("ana", 3, 4), M("emp", 4, 0), M("tek", 3, 0), E(),
            M("ana", 3, 0),
        };

        /// <summary>
        /// Emrin öğretici olup olmadığı: rehberli harekâtın ilk baskını (S.Raids 1, sektörün ilk denemesi), ikmal görevi, savunma değil.
        /// Durumdan ve dengeden türetilir: yeniden oynatmada aynı sonucu verir.
        /// </summary>
        public static bool Applies(Balance b, int raids, LiberationSectorState sector, bool defense) =>
            b != null && b.guidedCampaign == 1 && !defense && raids == 1 && sector != null && sector.Attempts == 1 && sector.MissionKind == "loot";

        /// <summary>
        /// Kanadın sıradaki emri öğretici mi (emirden önce; <see cref="Applies"/>'ın emirde artan sayaçları burada bir eksik: harekâtta baskın yok,
        /// kanat hiç denenmedi). Görev fişi, plan paftası ve dinleme nöbeti okur (inceleme, 21 Aralık 2026): fiş eğitim odasında olmayan bölge
        /// özelliğini, olayı ve imzayı yazmaz, pafta eğitim odasının planıdır, dinleme kanadın gerçek odasına puan harcamaz.
        /// </summary>
        public static bool NextIsTutorial(Balance b, int raids, LiberationSectorState sector, bool defense = false) =>
            b != null && b.guidedCampaign == 1 && !defense && raids == 0 && sector != null && !sector.Captured && sector.Attempts == 0 && sector.MissionKind == "loot";

        /// <summary>Emrin değerlerini öğretici odaya göre sadeleştirir: imza, oda kuralı, bölge özelliği, kademe ekleri ve izler yok.</summary>
        internal static void Prepare(RaidParams p)
        {
            p.Tutorial = true;
            p.Signature = null;
            p.Event = null;
            p.Traits = new List<string>();
            p.Tier = p.RaidNumber = 1;
            p.ExtraMachines = p.TargetHpBonus = 0;
            p.IsCore = false;
            p.Marks = new List<FacilityMark>();
        }

        /// <summary>Emrin öğretici odası (kimlik kanadın saldırı odasınınki, dizin 3). Oda kurulamazsa InvalidOperationException.</summary>
        public static FacilityRoom Room(RaidParams p)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            string sector = p.SectorId ?? "";
            int wing = int.TryParse(sector.Substring(sector.LastIndexOf('_') + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int w) ? w : 1;
            var draft = new Baskin.RoomDraft
            {
                Id = p.Rooms != null && p.Rooms.Count > 0 ? p.Rooms[0] : FacilityMaps.RoomId(sector, FacilityMaps.AttackIndex),
                Region = p.Region, SectorId = sector, Wing = wing, Index = FacilityMaps.AttackIndex,
                MapKind = RaidMaps.Vault, Mission = "loot", Rows = (string[])Rows.Clone(), Turn = 3, Fixed = true,
            };
            var room = Baskin.BuildRoom(draft, Seed, new Rng((uint)Seed), out string why)
                ?? throw new InvalidOperationException("Öğretici oda kurulamadı: " + why);
            room.NameKey = NameKey;
            return room;
        }

        /// <summary>Öğretici odanın tahtası: sabit tohum, sabit makineler, emrin hamle kuralları (<see cref="MoveRules.From(Balance, RaidParams)"/>).</summary>
        public static Baskin.BState Open(Balance b, RaidParams p)
        {
            var room = Room(p);
            var setup = FacilityMaps.Setup(b, room, Seed);
            setup.Moves = MoveRules.From(b, p);
            setup.Machines = 0;
            setup.FixedMachines = new[] { ("bakim", Maintenance), ("dron", Drone) };
            return Baskin.CreateRoom(p, room, setup);
        }

        /// <summary>Adımın uzmanı (tahtada, oyuncunun tarafında, türüyle); yoksa null.</summary>
        public static Baskin.Unit UnitOf(Baskin.BState B, Step s) =>
            s == null || s.IsEnd ? null : B?.Units.FirstOrDefault(u => u.Side == 'p' && u.Type == s.Unit && Baskin.OnBoard(u));

        /// <summary>Adımı uygular (yürüme <see cref="Baskin.DoMove"/>, yetenek <see cref="Baskin.DoAct"/>, tur <see cref="Baskin.EndTurn"/>);
        /// olmazsa false ve durum değişmez.</summary>
        public static bool Apply(Baskin.BState B, Step s)
        {
            if (B == null || s == null) return false;
            if (s.IsEnd) return Baskin.EndTurn(B);
            var u = UnitOf(B, s);
            if (u == null) return false;
            return s.Kind == Step.Walk ? Baskin.DoMove(B, u.Id, s.X, s.Y) : Baskin.DoAct(B, u.Id, s.X, s.Y);
        }

        /// <summary>
        /// Senaryonun kaç adımının oynandığı (0..<see cref="Script"/> sayısı), tahtanın hâlinden: geçmiş turların adımları oynanmıştır; bu turda
        /// yürüyüş uzmanın yürümesiyle (ya da çıkmasıyla), yetenek kullanmasıyla oynanmış sayılır, tur sonu tur ilerleyince. Kazanılmış tahtada
        /// hepsi. Rehberin girdi kapısı ve notu bunu okur (Ö-K2); devamda oda baştan açılınca 0 döner. Yalnız okur.
        /// </summary>
        public static int Progress(Baskin.BState B)
        {
            if (B == null) return 0;
            if (B.Phase == "won") return Script.Count;
            int turn = 1;
            for (int i = 0; i < Script.Count; i++)
            {
                var s = Script[i];
                if (B.Turn > turn) { if (s.IsEnd) turn++; continue; }
                if (s.IsEnd) return i;
                var u = B.Units.FirstOrDefault(v => v.Side == 'p' && v.Type == s.Unit);
                if (u == null || !(s.Kind == Step.Walk ? u.Moved || u.Out : u.Acted)) return i;
            }
            return Script.Count;
        }
    }
}
