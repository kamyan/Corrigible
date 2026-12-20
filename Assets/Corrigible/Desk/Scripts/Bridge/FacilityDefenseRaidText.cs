using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Game.Raid;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Tesis aşama 11 (Docs/TESIS-BASKINLARI-TASARIMI.md §9.2; aşama 11 tasarımı §8.7): savunmanın baskın sahnesindeki metinleri.
    /// Antet, tur şeridinin dalga işaretleri, amaç ve dalga satırı, barikat turu, gözcü, telsiz, son tur ve geri çekilme onayları, sonuç
    /// kartı, kurallar kartının savunma bölümü ve hover satırları (saha rölesi, iz, batı girişi). Kaynak yalnız Core'un public okumalarıdır
    /// (<see cref="Baskin.IsDefense"/>, <see cref="Baskin.DefenseWaves"/>, <see cref="Baskin.DefenseIncoming"/>, <see cref="Baskin.RelayHp"/>,
    /// <see cref="Baskin.RelayMax"/>, <see cref="Baskin.BarricadeTurn"/>, <see cref="RaidParams.Marks"/>): dalga takvimi ve röle canı
    /// kopyalanmaz (K40).
    /// <para>Ek 5 (Ek5-A7a, Ek5-S8 a): savunma tek odadır (kanadın saldırı odası, röle orada). İÇERİ ÇEKİL, oda terk bedeli
    /// (<c>facilityDefenseRoomTrust</c>), terk edilen odadan gelen takipçi ve "Terk edilen oda" satırları kalktı; sonuç kartında pafta yok.</para>
    /// Saf: tahtayı ve raporları okur, değiştirmez; UnityEngine kullanmaz. Savunma değilse (<see cref="On"/> false) metin üretmez: saldırı
    /// baskını aşama 10'daki gibidir (iz hover'ı hariç: izli saldırı tahtasında da önceki baskının izini söyler).
    /// </summary>
    public static class FacilityDefenseRaidText
    {
        /// <summary>Tesis odasında savunma tahtası.</summary>
        public static bool On(Baskin.BState B) => B?.Room != null && Baskin.IsDefense(B);

        static int RoomOf(Baskin.BState B) => B?.Room?.Index ?? 0;
        // Ek 5 (Ek5-A7a): savunmanın tek odasında kare öneksiz (FacilityRaidText.Cell)
        static string Cell(int room, int x, int y) => FacilityRaidText.Cell(room, x, y);
        static RaidLogModel Line(string text, string kind) => new RaidLogModel { Text = text, Kind = kind };

        // ------------------------------------------------------------------ şerit, amaç, hedef satırları

        /// <summary>Tur şeridinin dalga işareti (numaranın yanında küçük harf): "D" (dalga).</summary>
        public static string WaveGlyph => Loc.T("D");

        /// <summary>
        /// Tur şeridi (<see cref="RaidViewModel.TurnEvents"/>): [tur] o turun başında bu odaya dalga gelir (Core <see cref="Baskin.DefenseWaves"/>,
        /// terk gecikmesi dahil); dizi uzunluğu süre + 1. Savunma değilse null.
        /// </summary>
        public static string[] TurnEvents(Baskin.BState B)
        {
            if (!On(B)) return null;
            var o = new string[Math.Max(1, B.MaxTurns) + 1];
            foreach (var w in Baskin.DefenseWaves(B))
                if (w.Arrive >= 1 && w.Arrive < o.Length) o[w.Arrive] = WaveGlyph;
            return o;
        }

        /// <summary>Bu odaya henüz gelmemiş ilk dalga (geliş sırasıyla); yoksa null.</summary>
        public static Baskin.DefenseWave NextWave(Baskin.BState B) =>
            !On(B) ? null : Baskin.DefenseWaves(B).Where(w => w.Arrive > B.Turn).OrderBy(w => w.Arrive).ThenBy(w => w.N).FirstOrDefault();

        /// <summary>Savunmanın dalga sayısı (dengeden; denge yoksa tahtanın bildiği en büyük dalga numarası).</summary>
        static int WaveTotal(Baskin.BState B, Balance rules) =>
            rules != null ? RaidChain.DefenseWaveCount(rules) : B.Waves.Count > 0 ? B.Waves.Max(w => w.N) : 0;

        /// <summary>Amaç satırı: "Amaç: 10. tura dayan · röleyi koru". Savunma değilse null.</summary>
        public static string Goal(Baskin.BState B)
        {
            if (!On(B)) return null;
            return Loc.F("Amaç: {0}. tura dayan · röleyi koru", B.MaxTurns);
        }

        /// <summary>
        /// Hedef verisinin dalga satırı (can taşımaz, Max 0): "DALGA 2/3 · 3 makine · 5. tur" (bu odaya gelecek ilk dalga). Gelecek dalga
        /// yoksa ya da savunma değilse null.
        /// </summary>
        public static RaidTargetModel WaveRow(Baskin.BState B, Balance rules)
        {
            var w = NextWave(B);
            if (w == null) return null;
            return new RaidTargetModel
            {
                Name = Loc.F("DALGA {0}/{1} · {2} makine · {3}. tur", w.N, Math.Max(w.N, WaveTotal(B, rules)), w.Count, w.Arrive),
                Thumb = "ic_arrow_s", Hp = 0, Max = 0, Armor = false, Broken = false, Cell = null,
            };
        }

        /// <summary>Hedef verisinin saha rölesi satırının adı.</summary>
        public static string RelayName => Loc.T(Baskin.ObjNames[Baskin.RelayKind]);

        /// <summary>Barikat turunun olay şeridi (odanın ilk turu; makine yok).</summary>
        public static string BarricadeSlip => Loc.T("SAVUNMA · BARİKAT · makine yok");

        // ------------------------------------------------------------------ gözcü ve telsiz

        /// <summary>
        /// Savunma odasının gözcü satırları (oda açılışında, <see cref="FacilityRaidText.Spotter"/>'dan sonra): barikat turu ve ilk dalga
        /// ("Gözcü · barikat turu · dalga 1: 2. tur, 2 makine, batı girişi"), önceki baskının izleri ("Gözcü · önceki baskından: 2 yıkık
        /// duvar, 1 tel"), hedef odasında saha rölesi. Savunma değilse yalnız iz satırı (izli saldırı tahtası). Ek 5 (Ek5-S8 a): terk edilen
        /// oda yok, takipçi satırı kalktı.
        /// </summary>
        public static List<RaidLogModel> Spotter(Baskin.BState B)
        {
            var o = new List<RaidLogModel>();
            if (B?.Room == null) return o;
            int room = RoomOf(B);
            if (On(B))
            {
                var w = NextWave(B);
                o.Add(Line(w != null ? Loc.F("Gözcü · barikat turu · dalga {0}: {1}. tur, {2} makine, giriş kapısı", w.N, w.Arrive, w.Count)
                    : Loc.T("Gözcü · barikat turu · bu odaya dalga gelmez"), "bad"));
                if (RelayAt(B) is Baskin.Pt r)
                    o.Add(Line(Loc.F("Gözcü · saha rölesi: {0} · {1} can", Cell(room, r.X, r.Y), Baskin.RelayHp(B)), "sys"));
            }
            string traces = TraceList(B);
            if (traces != null) o.Add(Line(Loc.F("Gözcü · önceki baskından: {0}", traces), "sys"));
            return o;
        }

        /// <summary>Dalga gelişinin olay şeridi: "DALGA 2 geldi: 3 makine".</summary>
        public static string WaveSlip(int wave, int count) => Loc.F("DALGA {0} geldi: {1} makine", wave, count);

        /// <summary>
        /// Savunmada oda kapanınca ek telsiz satırı: savunmanın kapanışı ("Savunma bitti: kanat tutuldu · 10 tur" / "Savunma bitti: kanat
        /// düştü"). Savunma değilse boş. Ek 5 (Ek5-S8 a): tek oda, içeri çekilme ("Oda terk edildi: PAFTA n") satırı kalktı.
        /// </summary>
        public static List<RaidLogModel> Closed(RaidParams p, RoomReport r)
        {
            var o = new List<RaidLogModel>();
            if (r == null || !RaidChain.IsDefense(p)) return o;
            if (r.Last) o.Add(r.Success ? Line(Loc.F("Savunma bitti: kanat tutuldu · {0} tur", r.Turns), "good") : Line(Loc.T("Savunma bitti: kanat düştü"), "bad"));
            return o;
        }

        // ------------------------------------------------------------------ düğmeler ve onaylar

        /// <summary>Savunmanın son turu: onayın satırı.</summary>
        public static string LastTurnWarning => Loc.T("Ayakta biri kalırsa kanat tutulur.");

        /// <summary>GERİ ÇEKİL'in onay metni: "Savunma kaybedilir: kanat düşer, güven −{n}. Yerde yatanlar ölür." (kanadın düşüşü; Ek 5: terk edilen oda yok).</summary>
        public static string RetreatBody(int trust) => Loc.F("Savunma kaybedilir: kanat düşer, güven −{0}. Yerde yatanlar ölür.", Math.Max(0, trust));

        /// <summary>
        /// Kurallar kartının kazanma satırının yerine savunma bölümü (üç satır): barikat, dalga, röle ve süre. Ek 5 (Ek5-A7a, Ek5-S8 a): tek
        /// oda, içeri çekilme satırı kalktı; <paramref name="roomTrust"/> kullanılmaz (A8a'nın sahne testi çağırır).
        /// </summary>
        public static string Rules(int turns, int roomTrust = 0) => string.Join(Loc.T("\n"), new[]
        {
            Loc.T("Savunma · barikat: odanın ilk turu makinesizdir; ekibi yerleştir, engel kur."),
            Loc.T("Savunma · dalga: makineler giriş kapısından gelir; tur şeridinde D işaretli turlarda."),
            Loc.F("Savunma · röle: saha rölesi kırılırsa kanat düşer. {0}. tur sonunda ayakta biri varsa kanat tutulur.", turns),
        });

        // ------------------------------------------------------------------ sonuç kartı

        /// <summary>Sonuç kartının damgası: "KANAT TUTULDU", röle kırıldıysa "RÖLE KIRILDI", değilse "KANAT DÜŞTÜ".</summary>
        public static string ResultTitle(bool held, bool relayBroken) =>
            held ? Loc.T("KANAT TUTULDU") : relayBroken ? Loc.T("RÖLE KIRILDI") : Loc.T("KANAT DÜŞTÜ");

        // ------------------------------------------------------------------ hover

        /// <summary>Saha rölesinin hover satırları: can ve kural, makinelerin hedef alması.</summary>
        public static List<RaidCardRow> RelayRows(Baskin.Obj o)
        {
            var rows = new List<RaidCardRow>();
            if (o?.K != Baskin.RelayKind) return rows;
            rows.Add(new RaidCardRow { Icon = "ic_x_s", Text = Loc.F("Saha rölesi · {0} can · kırılırsa kanat düşer", o.Hp) });
            rows.Add(new RaidCardRow { Icon = "ic_eye_s", Text = Loc.T("Makineler röleyi de hedef alır") });
            return rows;
        }

        /// <summary>
        /// Savunmada batı girişi karesi: başlık ve satır ("Dalga buradan girer (5. tur)"; gelecek dalga yoksa "Bu odaya başka dalga gelmez").
        /// Savunma değilse ya da kare batı girişi değilse null.
        /// </summary>
        public static (string Title, RaidCardRow Row)? WestEntry(Baskin.BState B, int x, int y)
        {
            if (!On(B) || !B.Room.West.Any(w => w.X == x && w.Y == y)) return null;
            var w = NextWave(B);
            var row = new RaidCardRow { Icon = "ic_arrow_s", Text = w != null ? Loc.F("Dalga buradan girer ({0}. tur)", w.Arrive) : Loc.T("Bu odaya başka dalga gelmez") };
            return (Loc.T("Giriş kapısı"), row);
        }

        /// <summary>Bu odanın, tahtaya uygulanmış izleri (emirdeki <see cref="RaidParams.Marks"/>; kare tahtada okunur, Core'un uygulamasıyla).</summary>
        public static List<FacilityMark> AppliedMarks(Baskin.BState B)
        {
            var o = new List<FacilityMark>();
            var marks = B?.Params?.Marks;
            if (B?.Room == null || marks == null) return o;
            foreach (var m in marks)
            {
                if (m == null || m.Room != B.Room.Id || m.X < 0 || m.Y < 0 || m.X >= Baskin.N || m.Y >= Baskin.N) continue;
                if (Applied(Baskin.CellAt(B, m.X, m.Y), m)) o.Add(m);
            }
            return o;
        }

        /// <summary>İz tahtanın karesine uygulanmış mı (bina planının okuması gibi: kare tahtada okunur).</summary>
        static bool Applied(Baskin.Cell c, FacilityMark m) => m.Kind switch
        {
            FacilityMarks.Wall => c.T == "floor" && !c.Shutter,
            FacilityMarks.Shutter => c.Shutter && c.T == "floor",
            FacilityMarks.Device => c.O == null,
            FacilityMarks.Cool or FacilityMarks.Spawner => c.O == null,
            _ => c.O?.K == m.Kind,
        };

        /// <summary>Odanın izleri sözle, türüne göre: "2 yıkık duvar, 1 tel"; iz yoksa null.</summary>
        public static string TraceList(Baskin.BState B)
        {
            var marks = AppliedMarks(B);
            if (marks.Count == 0) return null;
            return string.Join(Loc.T(", "), marks.GroupBy(m => m.Kind).Select(g => Loc.F("{0} {1}", g.Count(), FacilityDefenseText.KindName(g.Key))));
        }

        /// <summary>Karenin iz satırı: "Önceki baskından: yıkık duvar" (engelde kalan canıyla). İz yoksa boş.</summary>
        public static List<RaidCardRow> TraceRows(Baskin.BState B, int x, int y) =>
            AppliedMarks(B).Where(m => m.X == x && m.Y == y).Take(1)
                .Select(m => new RaidCardRow { Icon = "ic_eye_s", Text = Loc.F("Önceki baskından: {0}", FacilityDefenseText.KindName(m.Kind)) }).ToList();

        /// <summary>Gidişte izle kırık gelen donanım (emirde donanım izi ve karesi boş): hedef verisinde "KIRILDI" satırı. Yoksa null.</summary>
        public static Baskin.Pt? MarkedDevice(Baskin.BState B)
        {
            if (B?.Room?.Device == null || B.Escape || !(B.Room.DeviceAt is Baskin.Pt d)) return null;
            if (Baskin.CellAt(B, d.X, d.Y).O != null) return null;
            return AppliedMarks(B).Any(m => m.Kind == FacilityMarks.Device) ? d : (Baskin.Pt?)null;
        }

        /// <summary>Saha rölesinin karesi; tahtada yoksa null.</summary>
        public static Baskin.Pt? RelayAt(Baskin.BState B)
        {
            if (B == null) return null;
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                    if (Baskin.CellAt(B, x, y).O?.K == Baskin.RelayKind) return new Baskin.Pt(x, y);
            return null;
        }

        /// <summary>Savunmada gelecek tur gelecek makinelerin tahmini kareleri (Core <see cref="Baskin.DefenseIncoming"/>; tahtada "robot
        /// gelecek" işareti). Savunma değilse boş.</summary>
        public static List<Baskin.Pt> IncomingTiles(Baskin.BState B) =>
            !On(B) ? new List<Baskin.Pt>() : Baskin.DefenseIncoming(B).Where(i => i.X >= 0 && i.Y >= 0 && i.Turn == B.Turn + 1).Select(i => new Baskin.Pt(i.X, i.Y)).ToList();
    }
}
