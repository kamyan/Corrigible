using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Game.Raid;
using UnityEngine;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Baskına giriş geçişinin verisi (Docs/UI_Rev6/SonSalter_BaskinGecisi §4–5): açılan baskının gerçek durumundan ekibin telsiz raporu
    /// (açılış; sayfa sayfa her makine türü, her istasyon ve görevin hedefi ayrı satırda) ve rapora göre çizilen tahta. Yalnız okur; sahne
    /// açılınca bir kez kurulur.
    /// </summary>
    public static class CrtRevealBuilder
    {
        static readonly string[] Words = { Loc.N("Bir"), Loc.N("İki"), Loc.N("Üç"), Loc.N("Dört"), Loc.N("Beş"), Loc.N("Altı"), Loc.N("Yedi"), Loc.N("Sekiz") };

        /// <summary>Makine türünün rapor cümlesi: tek makine ve çok makine (İngilizcede çoğul ayrı; {0} sayının yazısı).</summary>
        static readonly Dictionary<string, (string One, string Many)> Sentences = new Dictionary<string, (string One, string Many)>
        {
            ["dron"] = (Loc.N("Bir güvenlik dronu."), Loc.N("{0} güvenlik dronu.")),
            ["bakim"] = (Loc.N("Bir bakım robotu."), Loc.N("{0} bakım robotu.")),
            ["zdron"] = (Loc.N("Bir zırhlı dron."), Loc.N("{0} zırhlı dron.")),
            ["havan"] = (Loc.N("Bir havan robotu."), Loc.N("{0} havan robotu.")),
            ["bomba"] = (Loc.N("Bir patlayan robot."), Loc.N("{0} patlayan robot.")),
            ["kilit"] = (Loc.N("Bir kilitleyici."), Loc.N("{0} kilitleyici.")),
            ["kalkan"] = (Loc.N("Bir kalkan dronu."), Loc.N("{0} kalkan dronu.")),
            ["cogalt"] = (Loc.N("Bir çoğaltıcı."), Loc.N("{0} çoğaltıcı.")),
            ["alev"] = (Loc.N("Bir alev robotu."), Loc.N("{0} alev robotu.")),
            ["muhur"] = (Loc.N("Bir mühürleyici."), Loc.N("{0} mühürleyici.")),
            ["tampon"] = (Loc.N("Bir tampon."), Loc.N("{0} tampon.")),
            ["montaj"] = (Loc.N("Bir montajcı."), Loc.N("{0} montajcı.")),
            ["kirag"] = (Loc.N("Bir kırağı dronu."), Loc.N("{0} kırağı dronu.")),
            ["capa"] = (Loc.N("Bir çapa robotu."), Loc.N("{0} çapa robotu.")),
            ["itki"] = (Loc.N("Bir itki dronu."), Loc.N("{0} itki dronu.")),
        };

        /// <summary>İstasyon satırları (geliştirici, 24 Aralık 2026: her istasyon ayrı satırda, tahtadaki sırayla).</summary>
        static readonly string[] StationLines =
        {
            Loc.N("Birinci istasyon."), Loc.N("İkinci istasyon."), Loc.N("Üçüncü istasyon."), Loc.N("Dördüncü istasyon."), Loc.N("Beşinci istasyon."),
            Loc.N("Altıncı istasyon."),
        };

        /// <summary>Raporun tahtaya getirdiği yer (istasyon ya da görevin hedefi) ve onu getiren satır.</summary>
        public struct Spot { public int X, Y, Line; }

        /// <summary>Raporda adı geçen makine türleri (testler her türün iki cümlesini denetler).</summary>
        public static IEnumerable<string> ReportedTypes => Sentences.Keys;

        static DeskLang Lang => Loc.Lang == Loc.English ? DeskLang.En : DeskLang.Tr;

        /// <summary>Sayı yazıyla, cümle başında (Bir … Sekiz); daha çoksa rakam.</summary>
        public static string Number(int n) => n >= 1 && n <= Words.Length ? Loc.T(Words[n - 1]) : DeskFormat.Int(n);

        /// <summary>Ayaktaki makineler, tahtadaki sırayla (satır satır, soldan sağa); safa geçen sızmacı makine sayılmaz.</summary>
        public static List<Baskin.Unit> Machines(Baskin.BState B) =>
            Baskin.Alive(B, 'e').Where(u => !Baskin.IsTurncoat(u)).OrderBy(u => u.Y).ThenBy(u => u.X).ToList();

        /// <summary>Bir türün cümlesi: "İki güvenlik dronu." / "Two security drones.".</summary>
        public static string Sentence(string type, int count)
        {
            if (Sentences.TryGetValue(type, out var s)) return count == 1 ? Loc.T(s.One) : Loc.F(s.Many, Number(count));
            string name = Baskin.UnitTypes.TryGetValue(type, out var t) ? DeskText.Lower(t.Name, Lang) : type;
            return count == 1 ? Loc.F("Bir {0}.", name) : Loc.F("{0} {1}.", Number(count), name);
        }

        /// <summary><paramref name="n"/>. istasyonun satırı (1'den): "Birinci istasyon." / "Station one."; altıdan çoksa rakamla.</summary>
        public static string StationLine(int n) => n >= 1 && n <= StationLines.Length ? Loc.T(StationLines[n - 1]) : Loc.F("{0}. istasyon.", DeskFormat.Int(n));

        /// <summary>Görevin hedefi, tahtadaki sırayla: ikmalde kasa, sunucu görevinde sunucu (son bölgede çekirdek); savunmada yok.</summary>
        public static List<(int X, int Y, string Kind)> Targets(Baskin.BState B)
        {
            var o = new List<(int X, int Y, string Kind)>();
            if (Baskin.IsDefense(B)) return o;
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                    if (Baskin.CellAt(B, x, y).O is Baskin.Obj t && Baskin.IsTarget(t.K)) o.Add((x, y, t.K));
            return o;
        }

        /// <summary>Hedefin satırı (geliştirici, 24 Aralık 2026): "Kasa içeride." / "Sunucu içeride." / "Çekirdek içeride.".</summary>
        public static string TargetLine(Baskin.BState B, string kind) =>
            Baskin.IsLoot(B) ? Loc.T("Kasa içeride.") : kind == "core" ? Loc.T("Çekirdek içeride.") : Loc.T("Sunucu içeride.");

        /// <summary>Makinenin tahtadaki harfi: raporda geçen adının ilk harfi, gösterilen dilde büyük (güvenlik dronu G / security drone S).</summary>
        public static string MachineLetter(string type)
        {
            string name = Baskin.UnitTypes.TryGetValue(type, out var t) ? t.Name : type;
            return string.IsNullOrEmpty(name) ? "" : DeskText.Upper(name.Substring(0, 1), Lang);
        }

        /// <summary>
        /// Telsiz raporunun satırları ve makinelerin geldiği satır (satır yazılıp bitince tahtada belirir). Sayfalı (geliştirici, 24 Aralık
        /// 2026): ilk satır açılış ("Kapıdayız." / "Mevzideyiz.") ve rapor boyunca üstte kalır. Sayfa 1: her makine türü ayrı satırda, sayısıyla,
        /// tahtadaki sırayla (satır satır, soldan sağa ilk görünen tür önce; 23 Aralık 2026 akşamı: "N makine daha" yok); makine yoksa "Makine
        /// yok." ve savunmada gelen dalga. Sayfa 2 (robot satırları silinince): her istasyon ayrı satırda ("Birinci istasyon."). Sayfa 3
        /// (istasyon satırları silinince): görevin hedefi ("Kasa içeride.", "Sunucu içeride."); savunmada yok.
        /// </summary>
        public static string[] Report(Baskin.BState B, List<(Baskin.Unit Unit, int Line)> appear = null) => Report(B, appear, null, out _);

        /// <param name="spots">Verilirse istasyonların ve hedefin yeri, getiren satırla (satır yazılınca belirir).</param>
        /// <param name="pages">Satırların sayfası (<see cref="CrtRevealSchedule"/>): 0 açılış, 1 makineler, sonra istasyonlar, sonra hedef.</param>
        public static string[] Report(Baskin.BState B, List<(Baskin.Unit Unit, int Line)> appear, List<Spot> spots, out int[] pages)
        {
            var lines = new List<string>();
            var pageOf = new List<int>();
            int page = 0;
            void Add(string text)
            {
                lines.Add(text);
                pageOf.Add(page);
            }
            bool defense = Baskin.IsDefense(B);
            Add(defense ? Loc.T("Mevzideyiz.") : Loc.T("Kapıdayız."));

            page = 1;
            var groups = Machines(B).GroupBy(u => u.Type).Select(g => g.ToList()).ToList();
            if (groups.Count == 0)
            {
                Add(Loc.T("Makine yok."));
                var wave = defense ? FacilityDefenseRaidText.NextWave(B) : null;
                if (wave != null) Add(Loc.F("Dalga {0}. turda.", wave.Arrive));
            }
            foreach (var group in groups)
            {
                appear?.AddRange(group.Select(u => (u, lines.Count)));
                Add(Sentence(group[0].Type, group.Count));
            }

            var stations = Baskin.Stations(B);
            if (stations.Count > 0) page++;
            for (int i = 0; i < stations.Count; i++)
            {
                spots?.Add(new Spot { X = stations[i].X, Y = stations[i].Y, Line = lines.Count });
                Add(StationLine(i + 1));
            }

            var targets = Targets(B);
            if (targets.Count > 0)
            {
                page++;
                foreach (var t in targets) spots?.Add(new Spot { X = t.X, Y = t.Y, Line = lines.Count });
                Add(TargetLine(B, targets[0].Kind));
            }
            pages = pageOf.ToArray();
            return lines.ToArray();
        }

        /// <summary>Satırda makinelerin belirme aralığı: 0,208 sn; üçten çoksa hepsi 0,55 sn içinde.</summary>
        public static float TokenStep(int count) => count > 1 ? Mathf.Min(CrtRevealTimeline.TokenStep, CrtRevealTimeline.TokenSpan / (count - 1)) : CrtRevealTimeline.TokenStep;

        /// <summary>
        /// Geçişin bütün verisi: künyeler ve başlıklar (<see cref="CrtViewBuilder.Transition"/>), rapor, tahta. <paramref name="camera"/>
        /// canlı baskın kamerası (izdüşüm her karede ondan okunur).
        /// </summary>
        public static CrtRevealData Build(Simulation sim, Baskin.BState B, RaidBoard3D board, Camera camera)
        {
            var t = CrtViewBuilder.Transition(sim);
            var d = new CrtRevealData
            {
                Channel = t.Channel, Code = t.RevealCode ?? t.Code, Footer = t.Footer,
                Incoming = t.RevealIncoming ?? Loc.F("{0}   /   {1}", "—", Loc.T("GELEN")), Local = t.RevealLocal,
                TitleTop = t.RevealTitleTop, TitleBottom = t.RevealTitleBottom, Sub = t.RevealSub,
            };
            var appear = new List<(Baskin.Unit Unit, int Line)>();
            var spots = new List<Spot>();
            d.Lines = Report(B, appear, spots, out d.Pages);
            d.Schedule = CrtRevealSchedule.For(d.Lines, d.Pages);
            FillBoard(d.Board, B, appear, board != null && board.EntryDoor != null, d.Schedule, spots);
            if (camera != null) d.Board.Project = Projection(camera);
            // 16:9'dan yüksek ekranda eski katman yüksekliğe göre ölçeklenir (eşleşme yüksekliğe): eski ızgara aynı oranla büyür
            float w = Screen.width, h = Screen.height;
            float scale = Mathf.Min(w / 1920f, h / 1080f);
            if (scale > 0) d.Board.ScaleOld(h / 1080f / scale);
            return d;
        }

        /// <summary>Karenin noktası (sütun, satır, yükseklik) → baskın kamerasındaki yer, 1920 × 1080 biriminde, y aşağı.</summary>
        public static System.Func<float, float, float, Vector2> Projection(Camera cam) => (x, y, h) =>
        {
            Vector3 s = cam.WorldToScreenPoint(RaidBoard3D.W(x, y) + Vector3.up * h);
            float k = SadeRaidCameraFraming.ScreenScale(cam);
            return new Vector2(960 + (s.x - cam.pixelWidth * 0.5f) / k, 540 - (s.y - cam.pixelHeight * 0.5f) / k);
        };

        /// <summary>
        /// Tahtanın çizimi: duvarlar, nesneler, istasyonlar, hedef, ekip, makineler (rapordaki sırayla), niyetler, giriş kapısı. Ekip ilk satır,
        /// her türün makineleri kendi satırı yazılıp bitince belirir (<paramref name="schedule"/>); makinenin niyeti onunla, nişan aldığı istasyon
        /// sonra belirecekse onunla gelir. İstasyonlar ve görevin hedefi kendi satırları (<paramref name="spots"/>) yazılınca belirir; satırı
        /// olmayan istasyon fragmandaki anda, hedef duvarlarla birlikte.
        /// </summary>
        public static void FillBoard(CrtBoardData data, Baskin.BState B, List<(Baskin.Unit Unit, int Line)> appear, bool door, CrtRevealSchedule schedule,
            List<Spot> spots = null)
        {
            data.Items.Clear();
            data.Tokens.Clear();
            data.Intents.Clear();
            // Satırı yazılınca belirenin anı: satırın sonu + 0,12 sn (satırı yoksa 0: duvarlarla ya da fragmandaki anda)
            var spotAt = new Dictionary<(int, int), float>();
            if (spots != null && schedule != null)
                foreach (var s in spots)
                    if (s.Line >= 0 && s.Line < schedule.Count) spotAt[(s.X, s.Y)] = schedule.LineEnd(s.Line) + CrtRevealTimeline.TokenLag;
            float SpotAt(int x, int y) => spotAt.TryGetValue((x, y), out float at) ? at : 0;
            var stations = Baskin.Stations(B);
            var stationCells = new HashSet<(int, int)>(stations.Select(s => (s.X, s.Y)));
            bool loot = Baskin.IsLoot(B);
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                {
                    var c = Baskin.CellAt(B, x, y);
                    if (c.T == "wall") data.Items.Add(new CrtBoardData.Item { Shape = CrtBoardData.Shape.Wall, X = x, Y = y });
                    else if (c.O != null && !stationCells.Contains((x, y)))
                    {
                        bool target = Baskin.IsTarget(c.O.K);
                        var shape = loot && target ? CrtBoardData.Shape.Crate : CrtBoardData.Shape.Block;
                        data.Items.Add(new CrtBoardData.Item { Shape = shape, X = x, Y = y, At = target ? SpotAt(x, y) : 0 });
                    }
                }
            foreach (var s in stations) data.Items.Add(new CrtBoardData.Item { Shape = CrtBoardData.Shape.Station, X = s.X, Y = s.Y, At = SpotAt(s.X, s.Y) });

            // Ekip ilk satır ("Kapıdayız.") yazılınca, kapı açılırken sırayla; köpeğin harfi tahtadaki gibi Ö
            float teamAt = schedule != null && schedule.Count > 0 ? schedule.LineEnd(0) : CrtRevealTimeline.FirstLine;
            var team = Baskin.Alive(B, 'p');
            for (int i = 0; i < team.Count; i++)
            {
                var u = team[i];
                data.Tokens.Add(new CrtBoardData.Token
                {
                    X = u.X, Y = u.Y, Machine = false, Letter = Baskin.IsDog(u) ? Loc.T("Ö") : Baskin.UnitInitial(u), At = teamAt + 0.167f * i,
                });
            }

            // Makine satırı yazılıp bitince belirir: satırın sonu + 0,12 sn, sonrakiler aralıkla
            var appearAt = new Dictionary<int, float>();
            foreach (var line in appear.GroupBy(a => a.Line))
            {
                var units = line.Select(a => a.Unit).ToList();
                float end = schedule != null && line.Key < schedule.Count ? schedule.LineEnd(line.Key) : CrtRevealTimeline.FirstLine;
                float step = TokenStep(units.Count), start = end + CrtRevealTimeline.TokenLag;
                for (int i = 0; i < units.Count; i++)
                {
                    appearAt[units[i].Id] = start + step * i;
                    data.Tokens.Add(new CrtBoardData.Token { X = units[i].X, Y = units[i].Y, Machine = true, Letter = MachineLetter(units[i].Type), At = start + step * i });
                }
            }

            // İstasyona nişan alan makinenin çizgisi istasyon belirince uzar (boşluğa uzamaz)
            foreach (var i in Baskin.Intents(B))
                if (i.HasTarget && !i.TargetNone && appearAt.TryGetValue(i.Unit, out float at))
                    data.Intents.Add(new CrtBoardData.Intent
                    {
                        FromX = i.FromX, FromY = i.FromY, ToX = i.TargetX, ToY = i.TargetY, At = Mathf.Max(at, SpotAt(i.TargetX, i.TargetY)),
                    });

            data.Gate = door ? Gate(B.Exits) : null;
        }

        /// <summary>Giriş kapısının iki ayağı: uçtaki geçit karelerinden kenar boyunca 0,4 öteye, dışarı doğru 0,44 (kare biriminde).</summary>
        public static (Vector2 A, Vector2 B)? Gate(IReadOnlyList<Baskin.Pt> exits)
        {
            if (exits == null || exits.Count == 0) return null;
            Vector3 dir = RaidBoard3D.GateDirection(exits);
            if (dir == Vector3.zero) return null;
            // Tahta uzayında +z kuzey (satır 0): kare biriminde dışarı yönü (x, −z)
            var outward = new Vector2(dir.x, -dir.z);
            var along = new Vector2(Mathf.Abs(outward.y), Mathf.Abs(outward.x));
            var ends = exits.OrderBy(p => p.X * along.x + p.Y * along.y).ToList();
            var a = new Vector2(ends[0].X, ends[0].Y) - along * 0.4f + outward * 0.44f;
            var b = new Vector2(ends[ends.Count - 1].X, ends[ends.Count - 1].Y) + along * 0.4f + outward * 0.44f;
            return (a, b);
        }
    }
}
