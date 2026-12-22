using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Game.Raid;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Tesis baskınının oyuncu metinleri (aşama 3; Docs/TESIS-BASKINLARI-TASARIMI.md §7.3, §11.5): oda açılışında gözcü raporu, oda
    /// kapanınca telsiz satırları (ayraç, düşenler), kapının satırı ve amaç, tahtanın
    /// kâğıt etiketleri, hover satırları. Saf ve durumsuz: tahtayı ve raporları okur, değiştirmez; UnityEngine kullanmaz. Örnek tahtada
    /// (Room null) metin üretmez.
    /// <para>Ek 5 (Ek5-A7a): baskın tek odadır (kanadın saldırı odası, <see cref="FacilityMaps.AttackIndex"/>; savunma da, Ek5-S8 a).
    /// Kareler öneksizdir ("C3"; <see cref="Cell"/>), başlıklarda pafta numarası yoktur, yürünen temiz oda, dönüş ve koklanan oda satırı
    /// kalktı (Ek5-S59).</para>
    /// </summary>
    public static class FacilityRaidText
    {
        /// <summary>
        /// 22 Aralık 2026: kapıda duran kişinin kart satırı (kartın en üstünde; kapıya basan artık kendiliğinden çıkmaz): kaçışta kapı karesinde
        /// duran ve çıkabilen (<see cref="Baskin.CanEnterGate"/>) uzman ya da köpek; değilse null. Değer: tahtada başka uzman kalmıyorsa
        /// "baskın biter", yük ondaysa "yükle", aynı karede ekip gövdesi yatıyorsa "gövdeyle".
        /// </summary>
        public static RaidCardRow ExitCardRow(Baskin.BState B, Baskin.Unit u)
        {
            if (B?.Room == null || u == null || !Baskin.CanEnterGate(B, u)) return null;
            bool specialist = Baskin.IsSpecialist(u);
            bool last = specialist && !B.Units.Any(v => v != u && Baskin.IsSpecialist(v) && !v.Dead && (Baskin.OnBoard(v) || v.Cab));
            bool body = Baskin.GateBodyOf(B, u) != null;
            string value = last ? Loc.T("baskın biter") : B.Carrier == u.Id ? Loc.T("yükle") : body ? Loc.T("gövdeyle") : string.Empty;
            return new RaidCardRow { Icon = "ic_boots_s", Text = Loc.T("Çık"), Detail = Loc.T("kapıdan tesisten çıkar · adım harcamaz"), Value = value, Good = true };
        }

        /// <summary>Paftadaki kare adı. Ek 5 (Ek5-A7a): saldırı odasında (<see cref="FacilityMaps.AttackIndex"/>; tek odalı baskının ve
        /// savunmanın tek odası) öneksiz ("C3"); başka oda dizini (sürüm 15'in paftaları) önekiyle ("2-C3"); oda ≤ 0 öneksiz.</summary>
        public static string Cell(int room, int x, int y) => RaidBoard3D.CellName(room == FacilityMaps.AttackIndex ? 0 : room, x, y);

        /// <summary>Core'un telsiz satırlarının sunum kopyası.</summary>
        public static List<RaidLogModel> Log(IEnumerable<Baskin.LogLine> lines) =>
            lines == null ? new List<RaidLogModel>() : lines.Select(l => new RaidLogModel { Text = l.Text, Kind = l.Kind }).ToList();

        static int RoomOf(Baskin.BState B) => B?.Room?.Index ?? 0;
        static DeskLang Lang => Loc.Lang == Loc.English ? DeskLang.En : DeskLang.Tr;
        static string Lower(string s) => DeskText.Lower(s, Lang);
        static string Cells(int room, IEnumerable<Baskin.Pt> tiles) => string.Join(Loc.T(" · "), tiles.Select(t => Cell(room, t.X, t.Y)));
        static RaidLogModel Line(string text, string kind) => new RaidLogModel { Text = text, Kind = kind };
        static IEnumerable<Baskin.Pt> Tiles(Baskin.BState B, System.Func<Baskin.Cell, bool> where)
        {
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                    if (where(Baskin.CellAt(B, x, y))) yield return new Baskin.Pt(x, y);
        }
        static List<Baskin.Unit> Machines(Baskin.BState B) => B.Units.Where(u => u.Side == 'e' && !u.Dead && !u.Out).ToList();

        /// <summary>
        /// Gözcü raporu (oda açılışında; yalnız bulunan satırlar): başlık, makineler türüne göre (birim sırası), kopya dolapları,
        /// hedef (kaçıştan önce), sağlam donanım, sivil sunucu sayısı, kapı kareleri, menfez çifti, ağır kepenk.
        /// Hazırlık satırları Core'un kendi açılış satırlarıdır, yinelenmez.
        /// </summary>
        public static List<RaidLogModel> Spotter(Baskin.BState B)
        {
            var o = new List<RaidLogModel>();
            if (B?.Room == null) return o;
            int room = RoomOf(B);
            // Ek 5 (Ek5-A7a): tek oda; başlıkta pafta numarası yok
            o.Add(Line(Loc.F("— {0} —", B.Room.Name), "turn"));
            var foes = Machines(B);
            foreach (var g in foes.GroupBy(u => u.Type))
                o.Add(Line(Loc.F("Gözcü · {0}: {1}", Lower(Baskin.UnitTypes[g.Key].Name), Cells(room, g.Select(u => new Baskin.Pt(u.X, u.Y)))), "bad"));
            if (foes.Count == 0) o.Add(Line(Loc.T("Gözcü · ayakta makine yok."), "sys"));
            var spawners = Tiles(B, c => c.O?.K == "spawner").ToList();
            if (spawners.Count > 0) o.Add(Line(Loc.F("Gözcü · kopya dolabı: {0}", Cells(room, spawners)), "bad"));
            if (!B.Escape)
            {
                bool loot = Baskin.IsLoot(B);
                foreach (var g in Baskin.TargetsLeft(B).GroupBy(t => t.O.K))
                {
                    string name = loot ? Loc.T("İkmal kasası") : Loc.T(Baskin.ObjNames[g.Key]);
                    o.Add(Line(Loc.F("Gözcü · {0}: {1}", Lower(name), Cells(room, g.Select(t => new Baskin.Pt(t.X, t.Y)))), "sys"));
                }
            }
            if (B.Room.Device != null && B.Room.DeviceAt is Baskin.Pt d && Baskin.CellAt(B, d.X, d.Y).O?.K == B.Room.Device)
                o.Add(Line(Loc.F("Gözcü · {0}: {1} · yan hedef", Lower(Loc.T(Baskin.ObjNames[B.Room.Device])), Cell(room, d.X, d.Y)), "good"));
            var stations = Baskin.Stations(B);
            if (stations.Count > 0) o.Add(Line(Loc.F("Gözcü · telsiz istasyonları: {0}", Cells(room, stations.Select(t => new Baskin.Pt(t.X, t.Y)))), "sys"));
            var gates = Baskin.GateTiles(B);
            if (gates.Count > 0) o.Add(Line(Loc.F("Gözcü · tesisin girişi: {0}", Cells(room, gates)), "sys"));
            var vents = B.Room.Vents;
            if (vents.Count == 2 && vents.All(v => Baskin.CellAt(B, v.X, v.Y).Vent > 0 && Baskin.CellAt(B, v.X, v.Y).T != "wall"))
                o.Add(Line(Loc.F("Gözcü · menfez: {0} ↔ {1}", Cell(room, vents[0].X, vents[0].Y), Cell(room, vents[1].X, vents[1].Y)), "sys"));
            if (B.Room.Shutter is Baskin.Pt s && Baskin.CellAt(B, s.X, s.Y).T == "wall")
                o.Add(Line(Loc.F("Gözcü · ağır kepenk: {0}", Cell(room, s.X, s.Y)), "sys"));
            // Aşama 7: kapalı büyük sandık nişi (iki uzman açar) ve odaya taşınan ya da yatan gövdeler (taşınmazsa ölür)
            foreach (var niche in Tiles(B, cell => cell.Crate))
                if (!B.CrateOpen) o.Add(Line(Loc.F("Gözcü · büyük sandık: {0} · iki uzman", Cell(room, niche.X, niche.Y)), "good"));
            foreach (var body in B.Units.Where(FacilityMoveText.Lying))
                o.Add(Line(Loc.F("Gözcü · yerde: {0} · {1}", FacilityMoveText.Who(body), Cell(room, body.X, body.Y)), "bad"));
            // Aşama 10: YZ'nin önlemleri (çift cidar, koku yayıcı, cıvatalı makine; yalnız bulunanlar)
            o.AddRange(FacilityCounterText.Spotter(B));
            // Aşama 12: Yalpa odasının yatış düzeni
            o.AddRange(FacilityConditionText.SpotterTilt(B));
            return o;
        }

        /// <summary>
        /// Oda kapanınca telsiz satırları: ayraç (tur), bu ziyarette düşen ya da çıkamayan kişiler (kare). <paramref name="previous"/>: bu
        /// rapordan önceki rapor (verilirse orada zaten düşmüş kişi yeniden yazılmaz).
        /// </summary>
        /// <para>Aşama 7: bugünkü satırlardan sonra gövdeler (tesisten çıkarılan), bu
        /// ziyarette kalkan kepenkler ve açılan büyük sandık (<paramref name="crate"/>: odanın sandık nişi; yoksa karesiz satır).</para>
        /// <para>Aşama 12: kenardan düşen (<c>"k"</c>) "Vagondan düştü: … · kare · {n} vardiya" (<paramref name="rules"/>: yatışın dengesi; verilmezse
        /// C# varsayılanı).</para>
        /// <para>Ek 5 (Ek5-A7a): tek oda. Ayraçta pafta numarası yok; yürünen temiz oda, yürüyerek çıkış, ekiple geçen köpek ve tutsak
        /// (GEÇ yok) ve koklanan oda (Ek5-S59) satırları kalktı; AYIR ve takip satırı yok (Ek5-S5).</para>
        public static List<RaidLogModel> Closed(RaidParams p, RoomReport r, RoomReport previous = null, Baskin.Pt? crate = null, Balance rules = null)
        {
            var o = new List<RaidLogModel>();
            if (r == null) return o;
            o.Add(Line(Loc.F("— Oda kapandı · {0} tur —", r.Turns), "turn"));
            for (int i = 0; i < r.Team.Count; i++)
            {
                var m = r.Team[i];
                var was = previous != null && i < previous.Team.Count ? previous.Team[i] : null;
                if (m.State == "a" || m.Fell != r.Room) continue;
                if (was != null && was.State != "a") continue;
                string at = Cell(r.Room, m.X, m.Y);
                if (m.State == "k") { o.Add(Line(FacilityConditionText.ClosedOverboard(PersonName(p, i), at, rules ?? new Balance()), "bad")); continue; }
                o.Add(Line(Loc.F("{0} düştü · {1}", PersonName(p, i), at), "bad"));
            }
            for (int i = 0; i < r.Team.Count; i++)
            {
                var m = r.Team[i];
                var was = previous != null && i < previous.Team.Count ? previous.Team[i] : null;
                if (m.Body == 2 && was?.Body != 2) o.Add(Line(Loc.F("{0} tesisten çıkarıldı", PersonName(p, i)), "good"));
            }
            if (r.Opened != null) foreach (int k in r.Opened) o.Add(Line(Loc.F("Kepenk kalktı · {0}", Cell(r.Room, k % Baskin.N, k / Baskin.N)), "good"));
            if (r.Crate) o.Add(Line(crate is Baskin.Pt c ? Loc.F("Büyük sandık açıldı · {0}", Cell(r.Room, c.X, c.Y)) : Loc.T("Büyük sandık açıldı."), "good"));
            return o;
        }

        /// <summary>
        /// Kaçışta kapının satırı (hedeflerin başında; can taşımaz, Max 0): "Tesisin girişi" ve kareleri ("D8/E8"). Örnek tahtada ve
        /// kaçıştan önce (kapı karesi yokken) null.
        /// </summary>
        public static RaidTargetModel GateRow(Baskin.BState B)
        {
            if (B?.Room == null || !B.Escape) return null;
            var gates = Baskin.GateTiles(B);
            if (gates.Count == 0) return null;
            int room = RoomOf(B);
            string cell = Cell(room, gates[0].X, gates[0].Y) + string.Concat(gates.Skip(1).Select(g => "/" + RaidBoard3D.CellName(g.X, g.Y)));
            return new RaidTargetModel { Name = Loc.T("Tesisin girişi"), Thumb = "ic_arrow_s", Hp = 0, Max = 0, Armor = false, Broken = false, Cell = cell };
        }

        /// <summary>Tesis odasının amaç satırı: yük yerdeyse (taşıyıcı düştü; aşama 7) onu almak, tesisin girişi dahil. Öbür durumda ve örnek
        /// tahtada null (amacı veri kaynağı yazar). Ek 5: tek oda, geçitten geçme amaçları kalktı (Ek5-B6b).</summary>
        public static string Goal(Baskin.BState B) =>
            B?.Room == null || B.CargoX < 0 ? null : Loc.F("Amaç: yükü yerden al ({0})", Cell(RoomOf(B), B.CargoX, B.CargoY));

        /// <summary>
        /// Tahtanın kâğıt etiketleri (kare anahtarı y*8+x): menfez karelerinde MENFEZ, kepenkte (hâlâ duvarsa) KEPENK; aşama 7: tutulan iş
        /// karesinde TUTULUYOR, kapalı sandık nişinde SANDIK, yerdeki yükte YÜK. Örnek tahtada boş. Tahta bunları yalnız üstüne gelinen karede
        /// gösterir (Ek5-D1b). Kapının notu yok: GİRİŞ / ÇIKIŞ kapının tabelasında (Ek5-C5); ileri geçidin GEÇİT'i ve KAPIDA n/m tek odada
        /// kalktı (Ek5-B6a).
        /// </summary>
        public static List<(int key, string text)> BoardNotes(Baskin.BState B)
        {
            var o = new List<(int key, string text)>();
            if (B?.Room == null) return o;
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                {
                    var c = Baskin.CellAt(B, x, y);
                    if (c.Vent > 0 && c.T != "wall") o.Add((y * Baskin.N + x, Loc.T("MENFEZ")));
                    else if (B.HoldId != 0 && B.HoldX == x && B.HoldY == y) o.Add((y * Baskin.N + x, Loc.T("TUTULUYOR")));
                    else if (c.Shutter && c.T == "wall") o.Add((y * Baskin.N + x, Loc.T("KEPENK")));
                    else if (c.Crate && !B.CrateOpen) o.Add((y * Baskin.N + x, Loc.T("SANDIK")));
                }
            if (B.CargoX >= 0) o.Add((B.CargoY * Baskin.N + B.CargoX, Loc.T("YÜK")));
            return o;
        }

        /// <summary>
        /// Son çıkışın üzerine gelme kartının "Yerde kalan: …" satırı (Ek5-S82 b): tahtada yatan düşenler ve yere düşmüş yük (karesiyle).
        /// Buradan çıkan ekip onları bırakır (gövde taşınmazsa ölür, oda raporunda yük kaybı). Sedye'de çıkan ekip yatanları da götürür: yalnız
        /// yük yazılır (Ek5-S76 a). İkisi de yoksa ve örnek tahtada null.
        /// </summary>
        public static RaidCardRow LeftBehindRow(Baskin.BState B)
        {
            if (B?.Room == null) return null;
            var left = FacilityMoveText.Stretcher(B) ? new List<string>() : B.Units.Where(FacilityMoveText.Lying).Select(FacilityMoveText.Who).ToList();
            if (B.CargoX >= 0) left.Add(Loc.F("yük ({0})", Cell(RoomOf(B), B.CargoX, B.CargoY)));
            return left.Count == 0 ? null : new RaidCardRow { Icon = "ic_x_s", Text = Loc.F("Yerde kalan: {0}", string.Join(Loc.T(" · "), left)) };
        }

        /// <summary>Menfez karesinin öbür ucu (aynı menfez numaralı öbür kare), önekli; yoksa null.</summary>
        public static string VentOther(Baskin.BState B, int x, int y)
        {
            if (B?.Room == null) return null;
            int vent = Baskin.CellAt(B, x, y).Vent;
            if (vent <= 0) return null;
            for (int oy = 0; oy < Baskin.N; oy++)
                for (int ox = 0; ox < Baskin.N; ox++)
                    if ((ox != x || oy != y) && Baskin.CellAt(B, ox, oy).Vent == vent) return Cell(RoomOf(B), ox, oy);
            return null;
        }

        /// <summary>
        /// Donanım kırılınca (vana: kapatılınca) ne olur (dengeden); denge yoksa ya da tür donanım değilse null. Ek 5 (Ek5-A7a, Ek5-S9 a):
        /// donanım saldırı odasındadır, etkisi aynı baskında sonraki turdan başlar (Core <c>DeviceDown</c>): pano sonraki
        /// <see cref="Balance.facilityPanelQuietTurns"/> tur uyanma yok, anten sonraki uyanmada <see cref="Balance.facilityAntennaMachines"/>
        /// makine eksik, vana her görevde sonraki <see cref="Balance.facilityValveStillTurns"/> tur yürüyüş yok (Ek5-V68).
        /// </summary>
        public static string DeviceEffect(string kind, Balance b)
        {
            if (b == null) return null;
            switch (kind)
            {
                case "pano": return Loc.F("Kırılırsa kopya dolapları sonraki {0} tur makine uyandırmaz.", b.facilityPanelQuietTurns);
                case "anten": return Loc.F("Kırılırsa sonraki uyanmada {0} makine eksik gelir.", b.facilityAntennaMachines);
                case "vana": return Loc.F("Yalnız Levye taşıyan kapatır: makineler sonraki {0} tur yürüyemez.", b.facilityValveStillTurns);
                default: return null;
            }
        }

        /// <summary>Kadronun <paramref name="slot"/>. kişisinin adı; kişisiz kadroda rolün adı (kadro verilmezse Teknisyen, EMP uzmanı,
        /// Analist).</summary>
        public static string PersonName(RaidParams p, int slot)
        {
            var squad = p?.Squad;
            if (squad != null && squad.Count > 0)
            {
                if (slot < 0 || slot >= squad.Count) return null;
                var s = squad[slot];
                if (!string.IsNullOrEmpty(s.PersonName)) return s.PersonName;
                return Baskin.UnitTypes.TryGetValue(s.Type ?? "", out var t) ? t.Name : s.Type;
            }
            var roles = new[] { "tek", "emp", "ana" };
            return slot >= 0 && slot < roles.Length ? Baskin.UnitTypes[roles[slot]].Name : null;
        }
    }
}
