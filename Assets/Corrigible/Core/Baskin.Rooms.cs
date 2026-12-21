using System;
using System.Collections.Generic;
using System.Linq;

namespace Corrigible.Core
{
    /// <summary>
    /// Tesis odaları (Docs/TESIS-BASKINLARI-TASARIMI.md): giydirilmiş taslaktan odanın planı (<see cref="BuildRoom"/>: plan tahtası,
    /// bölge özelliği, kepenk ve menfez, şart, son denetim) ve planın taktik tahtası (<see cref="CreateRoom"/>). Plan
    /// kendi akışlarından üretilir (<see cref="FacilityMaps"/>); oda kurulumu yalnız oda tohumundan çeker. Şart kurulumu
    /// <see cref="EventSetup"/>'ı değiştirmeden kullanır: ayrılmış karelere geçici bir maske konur.
    /// </summary>
    public static partial class Baskin
    {
        /// <summary>Giydirilmiş taslak ve odanın kimliği (<see cref="FacilityMaps"/> kurar, <see cref="BuildRoom"/> okur).</summary>
        internal sealed class RoomDraft
        {
            public string Id, Region, SectorId, MapKind, Device, Event, Mission;
            public int Wing, Index;
            public List<string> Traits = new List<string>();
            public string[] Rows;
            public HashSet<int> Inner = new HashSet<int>();
            /// <summary>Sürüm 10: satırlar ve iç kareler bu dönüşle döndürülmüştür (<see cref="FacilityRoom.Turn"/>).</summary>
            public int Turn;
            /// <summary>Elle çizilmiş sabit oda (öğretici oda, <see cref="TutorialRoom"/>): bölge özelliği serpiştirilmez; kepenk, menfez ve
            /// büyük sandık konmaz (RNG çekilmez). Yapı ve son denetim olağandır.</summary>
            public bool Fixed;
        }

        /// <summary>Sürüm 10: karenin kanonik (giriş batıda) x'i; tesis odası döndürülmüş olabilir, örnek tahtada gerçek x.</summary>
        internal static int CanonX(BState B, Pt t) => CanonX(B?.Room ?? B?.PlanRoom, t);
        static int CanonX(FacilityRoom room, Pt t) => room == null ? t.X : room.ToCanon(t).X;

        /// <summary>Şart kurulumunda ayrılmış karelere konan geçici nesne (kurulumdan sonra kalkar).</summary>
        const string MaskKind = "_mask";

        /// <summary>Tesis odasının donanımı: sigorta panosu, çağrı anteni, soğutma vanası.</summary>
        public static bool IsDevice(string k) => k == "pano" || k == "anten" || k == "vana";

        /// <summary>Taslak harfinin nesnesi (yer tutucu canlarla; oda kurulurken canlar dengeden yeniden yazılır).</summary>
        static Obj DraftObj(char ch)
        {
            switch (ch)
            {
                case 'C': return NewObj("node", 4);
                case 'P': return NewObj("pano", 1);
                case 'R': return NewObj("anten", 1);
                case 'V': return NewObj("vana", 1);
                case 'S': return NewObj(StationKind, 1);
                case 'K': return NewObj("cool", 1);
                case 'U': return NewObj("spawner", 2);
                default: return null;
            }
        }

        /// <summary>Hücrenin döküm harfi (<see cref="FacilityRoom.Rows"/>): kepenk, duvar, kablo, kapı, menfez, nesne, zemin sırasıyla.</summary>
        static char RowChar(Cell c)
        {
            if (c.Shutter) return '=';
            if (c.T == "wall") return '#';
            if (c.T == "cable") return '~';
            if (c.Door == 1) return 'E';
            if (c.Vent != 0) return 'o';
            if (c.O == null) return '.';
            switch (c.O.K)
            {
                case "node": case "core": return 'C';
                case "pano": return 'P';
                case "anten": return 'R';
                case "vana": return 'V';
                case StationKind: return 'S';
                case "cool": return 'K';
                case "spawner": return 'U';
                default: return '?';
            }
        }

        static Cell[,] CloneCells(Cell[,] src)
        {
            var o = new Cell[N, N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) o[y, x] = src[y, x].Clone();
            return o;
        }

        static string[] DumpRows(Cell[,] cells) =>
            Enumerable.Range(0, N).Select(y => new string(Enumerable.Range(0, N).Select(x => RowChar(cells[y, x])).ToArray())).ToArray();

        // ---------- Plan ----------
        /// <summary>
        /// Odanın planı: taslaktan hücreler, bölge özelliği (serpiştirme, yapı kurallarını bozmadan), donanım erişimi,
        /// kepenk ve menfez, yapı denetimi, şart (iki kademe) ve son denetim. Olmazsa null ve <paramref name="why"/> kısa ret kodu.
        /// Sürüm 16 (Ek5-S9 (a)): odak hedef dolaptır; donanım ayrı karededir (<see cref="FacilityRoom.DeviceAt"/>), tek
        /// geçilebilir komşusu ayrılır. Ek5-S71 (b): donanım erişiminden sonra yapı akışından ağır kepenk ve menfez çifti konur
        /// (<see cref="ShutterGoals"/>); kepenkten sonra donanımın erişimi yeniden kurulur.
        /// </summary>
        internal static FacilityRoom BuildRoom(RoomDraft d, int traitSeed, Rng structure, out string why)
        {
            why = null;
            var cells = new Cell[N, N];
            var west = new List<Pt>();
            Pt? target = null, device = null;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    char ch = d.Rows[y][x];
                    var c = new Cell { T = ch == '#' ? "wall" : ch == '~' ? "cable" : "floor", O = DraftObj(ch) };
                    if (ch == 'E') { c.Door = 1; west.Add(new Pt(x, y)); }
                    if (c.O != null && IsTarget(c.O.K)) target = new Pt(x, y);
                    if (c.O != null && IsDevice(c.O.K)) device = new Pt(x, y);
                    cells[y, x] = c;
                }
            // Odak: hedef dolap
            if (target == null) { why = "odak"; return null; }
            var room = new FacilityRoom
            {
                Id = d.Id, Region = d.Region, SectorId = d.SectorId, Wing = d.Wing, Index = d.Index, Type = RoomType.Target, Mission = d.Mission,
                MapKind = d.MapKind, Device = d.Device, Event = d.Event, West = west, Focus = target.Value,
                DeviceAt = device, TargetAt = target,
                DraftRows = d.Rows, Inner = d.Inner ?? new HashSet<int>(), Turn = d.Turn,
            };
            var P = new BState
            {
                Params = new RaidParams { Tier = 3, Event = d.Event, Traits = d.Traits, CivilianHp = 1, MissionKind = d.Mission, Region = d.Region, SectorId = d.SectorId },
                Rs = traitSeed, Cells = cells, Exits = new List<Pt>(west), PlanRoom = room,
            };
            // Serpiştirme: kapı karelerine parça düşmez; her parça yapı kurallarını korur (kepenk ve menfez
            // henüz yok). "acik" dalı duvar yıkar, yolu yalnız açar.
            if (!d.Fixed)
                ApplyRegionTraits(P, P.Params, west,
                    allow: pt => CellAt(P, pt.X, pt.Y).Door == 0,
                    ok: b => StructureWhy(b, room) == null);
            // Sürüm 16 (Ek5-S9 (a)): odanın donanımı; erişim serpiştirmeden sonra, tek geçilebilir komşu ayrılır
            if (room.DeviceAt != null && !DeviceReach(P, room)) { why = "donanim"; return null; }
            // Ek5-S71 (b): ağır kepenk ve menfez çifti (yapı akışından, donanım erişiminden sonra; yer yoksa ret ve yeniden deneme).
            // Kepenkten sonra donanımın erişimi yeniden kurulur: bölme kepenginin duvarı bir komşusunu kapatmış olabilir
            // Sabit oda (öğretici): kepenk ve menfez yok
            if (!d.Fixed)
            {
                if (!PlaceShutter(P, room, structure)) { why = "kepenk"; return null; }
                if (room.DeviceAt != null && !DeviceReach(P, room)) { why = "donanim"; return null; }
                if (!PlaceVents(P, room, structure)) { why = "menfez"; return null; }
            }
            var reserved = new List<Pt>(room.Vents);
            if (room.DeviceAccess is Pt da) reserved.Add(da);
            reserved.AddRange(room.ShutterDoors);
            room.Reserved = reserved.GroupBy(Key).Select(g => g.First()).OrderBy(t => t.Y).ThenBy(t => t.X).ToList();
            why = FinalWhy(P.Cells, room, null, new HashSet<int>());
            if (why != null) return null;
            room.BaseCells = CloneCells(P.Cells);
            room.Rows = DumpRows(room.BaseCells);
            if (d.Event != null)
            {
                var v3 = SetupVariant(P, room, 3);
                if (v3.Ev == null) { why = "sart"; return null; }
                var v1 = v3;
                if (d.Event == "tavan" || d.Event == "tup")
                {
                    v1 = SetupVariant(P, room, 1);
                    if (v1.Ev == null || !LowSubsetOfHigh(d.Event, v1, v3)) { why = "sart-kademe"; return null; }
                }
                room.Cells3 = v3.Cells; room.Ev3 = v3.Ev;
                room.Cells1 = v1.Cells; room.Ev1 = v1.Ev;
                room.Parts = ExtractParts(d.Event, v1, v3);
            }
            if (!d.Fixed) PlaceBigCrate(room);
            why = RecheckRoom(room);
            return why == null ? room : null;
        }

        /// <summary>
        /// Büyük sandık (aşama 6, belge §4.5): ikmal kanadının hedef odasında bir duvar nişi (<see cref="Cell.Crate"/>; T = "wall"
        /// kalır, satırlar ve özet değişmez). Aday: üç hâlde de duvar, kepenk ve raf rayı değil; sekiz komşusundan en az ikisi iş
        /// karesi (üç hâlde de geçilebilir, geçit ve menfez değil, kademe 3 parçası değil, her hâlde batı girişine bağlı). Hedef dolaba
        /// Manhattan uzaklığı, sonra y, sonra x küçük olan seçilir; RNG yok. Aday yoksa sandık yok.
        /// </summary>
        static void PlaceBigCrate(FacilityRoom room)
        {
            if (room.Mission != "loot" || room.TargetAt == null || room.BaseCells == null) return;
            var states = new List<Cell[,]> { room.BaseCells };
            if (room.Cells1 != null) states.Add(room.Cells1);
            if (room.Cells3 != null && room.Cells3 != room.Cells1) states.Add(room.Cells3);
            var rail = new HashSet<int>();
            foreach (var ev in new[] { room.Ev1, room.Ev3 })
                if (room.Event == "raf" && ev?.Area != null) foreach (var t in ev.Area) rail.Add(Key(t));
            var parts = room.Event != null ? new HashSet<int>(room.PartTiles(3)) : new HashSet<int>();
            var steps = states.Select(c => ExitSteps(new BState { Cells = c, Exits = new List<Pt>(room.West) })).ToList();
            bool Work(int x, int y)
            {
                if (!Inb(x, y) || parts.Contains(y * N + x)) return false;
                for (int i = 0; i < states.Count; i++)
                {
                    var c = states[i][y, x];
                    // §B.9: sandığın iş karesi oluk ya da su olmaz
                    if (c.T == "wall" || c.O != null || c.Door != 0 || c.Vent != 0 || c.Melt || c.Flood || steps[i][y, x] < 0) return false;
                }
                return true;
            }
            var focus = room.TargetAt.Value;
            Pt? best = null;
            foreach (var t in AllTiles())
            {
                if (rail.Contains(Key(t)) || states.Any(c => c[t.Y, t.X].T != "wall" || c[t.Y, t.X].Shutter)) continue;
                int work = 0;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        if ((dx != 0 || dy != 0) && Work(t.X + dx, t.Y + dy)) work++;
                if (work < 2) continue;
                if (best == null || Man(t.X, t.Y, focus.X, focus.Y) < Man(best.Value.X, best.Value.Y, focus.X, focus.Y)) best = t;
            }
            if (best == null) return;
            room.BigCrate = best;
            foreach (var c in states) c[best.Value.Y, best.Value.X].Crate = true;
        }

        /// <summary>
        /// Hedef odasında donanımın erişimi (sürüm 16, Ek5-S9 (a)): geçilebilir komşusu yoksa false; tek komşu
        /// <see cref="FacilityRoom.DeviceAccess"/> olur (ayrılmış kare), birden çoksa erişim karesi yoktur. Kepenkten önce ve sonra çağrılır
        /// (Ek5-S71 (b)); kepenk yalnız duvar ekler, ikinci çağrının komşuları birincininkinin alt kümesidir.
        /// </summary>
        static bool DeviceReach(BState P, FacilityRoom room)
        {
            var dv = room.DeviceAt.Value;
            var access = Dirs.Select(dd => new Pt(dv.X + dd[0], dv.Y + dd[1])).Where(t => Passable(P, t.X, t.Y)).ToList();
            room.DeviceAccess = access.Count == 1 ? access[0] : (Pt?)null;
            return access.Count > 0;
        }

        /// <summary>
        /// Kepengin kısalttığı yolun amacı (Ek5-S71 (b)): hedef
        /// dolabın tahtadaki dört komşusu (ikmal kasası, sunucu dolabı ya da Mars çekirdeği; hedefin kendisi geçilmez, geçilemeyen komşu
        /// uzaklıkta −1 olur ve sayılmaz). Büyük sandık kepenkten sonra, hedefe en yakın duvar nişine yerleşir (<see cref="PlaceBigCrate"/>).
        /// </summary>
        static List<Pt> ShutterGoals(FacilityRoom room) =>
            Dirs.Select(d => new Pt(room.Focus.X + d[0], room.Focus.Y + d[1])).Where(t => Inb(t.X, t.Y)).ToList();

        /// <summary>
        /// Ağır kepenk (yapı akışından 1 çekim): x 1–6'da var olan bir duvar; odağa ve kapı
        /// karelerine bitişik değil, karşılıklı iki yanı geçilebilir ve girişe bağlı, açılınca hedefin erişimine (<see cref="ShutterGoals"/>)
        /// yolu en az <see cref="FacilityMaps.ShutterSaving"/> adım kısaltır.
        /// </summary>
        static bool PlaceShutter(BState P, FacilityRoom room, Rng structure)
        {
            var goals = ShutterGoals(room);
            var s0 = ExitSteps(P);
            int Near(int[,] s) => goals.Select(f => s[f.Y, f.X]).Where(v => v >= 0).DefaultIfEmpty(-1).Min();
            int d0 = Near(s0);
            if (d0 < 0) return false;
            var doors = AllTiles().Where(t => CellAt(P, t.X, t.Y).Door != 0).ToList();
            bool Open(int x, int y) => Passable(P, x, y) && s0[y, x] >= 0;
            var cands = new List<(Pt At, Pt A, Pt B)>();
            foreach (var t in AllTiles())
            {
                var c = CellAt(P, t.X, t.Y);
                if (c.T != "wall" || CanonX(room, t) < 1 || CanonX(room, t) > 6 || Dist(t, room.Focus) == 1 || doors.Any(dr => Dist(dr, t) == 1)) continue;
                // Karşılıklı iki yan: önce kuzey–güney, sonra batı–doğu (ikisi de geçilebilir ve girişe bağlı)
                (Pt A, Pt B)? pair = null;
                if (Open(t.X, t.Y - 1) && Open(t.X, t.Y + 1)) pair = (new Pt(t.X, t.Y - 1), new Pt(t.X, t.Y + 1));
                else if (Open(t.X - 1, t.Y) && Open(t.X + 1, t.Y)) pair = (new Pt(t.X - 1, t.Y), new Pt(t.X + 1, t.Y));
                if (pair == null) continue;
                c.T = "floor";
                int d1 = Near(ExitSteps(P));
                c.T = "wall";
                if (d1 < 0 || d0 - d1 < FacilityMaps.ShutterSaving) continue;
                if (Dirs.Count(dd => Open(t.X + dd[0], t.Y + dd[1])) < 2) continue;
                cands.Add((t, pair.Value.A, pair.Value.B));
            }
            // Gevşetme (§9.2/1, ilk sıra): mevcut duvarda aday yoksa hedefe giden en kısa yolun üstüne
            // duvar–kepenk–duvar bölmesi
            bool partition = cands.Count == 0;
            if (partition) cands = PartitionShutters(P, room, s0, doors, goals);
            if (cands.Count == 0) return false;
            var pick = cands[(int)Math.Floor(structure.Next() * cands.Count)];
            if (partition) foreach (var w in PartitionSides(P, pick.At, pick.A)) CellAt(P, w.X, w.Y).T = "wall";
            var at = CellAt(P, pick.At.X, pick.At.Y);
            at.T = "wall";
            at.Shutter = true;
            room.Shutter = pick.At;
            room.ShutterPartition = partition;
            room.ShutterDoors = new List<Pt> { pick.A, pick.B };
            return true;
        }

        /// <summary>
        /// Bölme kepengi adayları (yol sırasıyla): girişten hedefin en yakın erişimine (<paramref name="goals"/>) giden en kısa yolun
        /// x 2–6'daki boş zemin karesi; odağa ve kapı karelerine bitişik değil. Kare kepenk, yola dik iki boş zemin komşusu duvar olunca
        /// hedefe yol açıkken en çok türün yol sınırı (<see cref="RaidMaps.PathRange"/>'in üst ucu), kapalıyken en çok
        /// <see cref="FacilityMaps.GateClosedMaxSteps"/> − <see cref="FacilityMaps.GateMaxSteps"/> fazlası kalmalı ve kepenk açılınca en az
        /// <see cref="FacilityMaps.ShutterSaving"/> kısalmalı (Ek5-S71 (b), Ek5-V63). Kapı komşuları yolun önceki ve sonraki karesi.
        /// </summary>
        static List<(Pt At, Pt A, Pt B)> PartitionShutters(BState P, FacilityRoom room, int[,] s0, List<Pt> doors, List<Pt> goals)
        {
            var o = new List<(Pt At, Pt A, Pt B)>();
            Pt? end = null;
            foreach (var f in goals) if (s0[f.Y, f.X] >= 0 && (end == null || s0[f.Y, f.X] < s0[end.Value.Y, end.Value.X])) end = f;
            if (end == null) return o;
            // Hedeften girişe doğru geri yürüyüş (eşitlikte Dirs sırası), sonra girişten hedefe sıralanır
            var path = new List<Pt> { end.Value };
            var p = end.Value;
            while (s0[p.Y, p.X] > 0)
            {
                foreach (var d in Dirs)
                {
                    int x = p.X + d[0], y = p.Y + d[1];
                    if (Inb(x, y) && s0[y, x] == s0[p.Y, p.X] - 1 && Passable(P, x, y)) { p = new Pt(x, y); break; }
                }
                path.Add(p);
            }
            path.Reverse();
            // Ek5-V63: hedefin en yakın erişimi açıkken en çok türün yol sınırı, kapalıyken bölmenin payı kadar fazlası
            int openMax = RaidMaps.PathRange(room.MapKind).Max;
            int closedMax = openMax + FacilityMaps.GateClosedMaxSteps - FacilityMaps.GateMaxSteps;
            int Min(int[,] s) => goals.Select(f => s[f.Y, f.X]).Where(v => v >= 0).DefaultIfEmpty(-1).Min();
            for (int i = 1; i < path.Count - 1; i++)
            {
                var t = path[i];
                var c = CellAt(P, t.X, t.Y);
                if (CanonX(room, t) < 2 || CanonX(room, t) > 6 || c.T != "floor" || c.O != null || c.Door != 0 || c.Vent != 0) continue;
                if (Dist(t, room.Focus) == 1 || doors.Any(dr => Dist(dr, t) == 1)) continue;
                var prev = path[i - 1];
                var sides = PartitionSides(P, t, prev);
                c.T = "wall";
                foreach (var w in sides) CellAt(P, w.X, w.Y).T = "wall";
                var closed = ExitSteps(P);
                c.T = "floor";
                var open = ExitSteps(P);
                foreach (var w in sides) CellAt(P, w.X, w.Y).T = "floor";
                int dc = Min(closed), dOpen = Min(open);
                var next = new Pt(2 * t.X - prev.X, 2 * t.Y - prev.Y);
                if (dc < 0 || dc > closedMax || dOpen < 0 || dOpen > openMax) continue;
                if (dc - dOpen < FacilityMaps.ShutterSaving) continue;
                if (!Inb(next.X, next.Y) || !Passable(P, next.X, next.Y) || closed[next.Y, next.X] < 0 || closed[prev.Y, prev.X] < 0) continue;
                o.Add((t, prev, next));
            }
            return o;
        }

        /// <summary>Bölme kepenginin (yolda <paramref name="prev"/>'den sonra gelen kare) yola dik iki komşusundan boş zemin olanlar
        /// (bölmenin duvarları olurlar).</summary>
        static List<Pt> PartitionSides(BState P, Pt t, Pt prev)
        {
            var o = new List<Pt>();
            int dx = t.X - prev.X, dy = t.Y - prev.Y;
            foreach (var s in new[] { new Pt(t.X + dy, t.Y + dx), new Pt(t.X - dy, t.Y - dx) })
            {
                if (!Inb(s.X, s.Y)) continue;
                var c = CellAt(P, s.X, s.Y);
                if (c.T == "floor" && c.O == null && c.Door == 0 && c.Vent == 0) o.Add(s);
            }
            return o;
        }

        /// <summary>
        /// Menfez çifti (yapı akışından 1 çekim; Ek5-S71 (b)): batı ucu kanonik x ≤ 3 ve girişten en az 2 kare,
        /// ileri uç kanonik x ≥ 4 ve hedef dolaba ya da donanıma en çok 2 kare; uçlar arası yürüyüş en az <see cref="FacilityMaps.VentMinWalk"/>. Uçlar boş zemin, girişe bağlı, kepenge ve
        /// kopya dolabına bitişik değil, donanımın erişim karesi değil.
        /// </summary>
        static bool PlaceVents(BState P, FacilityRoom room, Rng structure)
        {
            var s = ExitSteps(P);
            var spawners = AllTiles().Where(t => CellAt(P, t.X, t.Y).O?.K == "spawner").ToList();
            bool Ok(Pt t)
            {
                var c = CellAt(P, t.X, t.Y);
                return c.T == "floor" && c.O == null && c.Door == 0 && s[t.Y, t.X] >= 0
                    && !(room.Shutter is Pt sh && Dist(sh, t) == 1) && !spawners.Any(sp => Dist(sp, t) == 1)
                    && !(room.DeviceAccess is Pt da && Same(da, t));
            }
            var westEnds = AllTiles().Where(t => Ok(t) && CanonX(room, t) <= 3 && room.West.Min(w => Dist(w, t)) >= 2).ToList();
            bool Far(Pt t) => Dist(t, room.Focus) <= 2 || room.DeviceAt is Pt dv && Dist(t, dv) <= 2;
            var fwdEnds = AllTiles().Where(t => Ok(t) && CanonX(room, t) >= 4 && Far(t)).ToList();
            var pairs = new List<(Pt W, Pt F)>();
            foreach (var w in westEnds)
            {
                var walk = Steps(P, new[] { w });
                foreach (var f in fwdEnds) if (walk[f.Y, f.X] >= FacilityMaps.VentMinWalk) pairs.Add((w, f));
            }
            if (pairs.Count == 0) return false;
            var pick = pairs[(int)Math.Floor(structure.Next() * pairs.Count)];
            CellAt(P, pick.W.X, pick.W.Y).Vent = 1;
            CellAt(P, pick.F.X, pick.F.Y).Vent = 1;
            room.Vents = new List<Pt> { pick.W, pick.F };
            return true;
        }

        /// <summary>Karelerden yürüyüş uzaklığı (duvar ve nesne geçilmez, <paramref name="open"/> karesi geçilir: açık kepenk;
        /// ulaşılamayan −1). <paramref name="walker"/> verilirse karşı tarafın birimi de geçilmez (<see cref="Reachable"/> gibi). Tahtayı değiştirmez.</summary>
        static int[,] Steps(BState B, IEnumerable<Pt> from, Pt? open = null, Unit walker = null)
        {
            var dist = new int[N, N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) dist[y, x] = -1;
            var q = new Queue<Pt>();
            bool Walk(int x, int y) => (Passable(B, x, y) || open is Pt o && o.X == x && o.Y == y)
                && (walker == null || UnitAt(B, x, y) is not Unit v || v.Side == walker.Side);
            foreach (var f in from) if (Walk(f.X, f.Y) && dist[f.Y, f.X] < 0) { dist[f.Y, f.X] = 0; q.Enqueue(f); }
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                foreach (var d in Dirs)
                {
                    int x = p.X + d[0], y = p.Y + d[1];
                    if (!Inb(x, y) || !Walk(x, y) || dist[y, x] >= 0) continue;
                    dist[y, x] = dist[p.Y, p.X] + 1; q.Enqueue(new Pt(x, y));
                }
            }
            return dist;
        }

        // ---------- Denetim ----------
        /// <summary>
        /// Yapı kuralları (birimler ve turnike yönü yok sayılır; kepenk kapalı): odağın girişe bağlı bir komşusu ("odak"), donanımın
        /// girişe bağlı bir komşusu ("donanim"), en çok iki kapalı cep ("cep"), kopya dolapları girişe bağlı ("dolap"); kepenk ve menfez
        /// konduysa onların yanları ("kepenk", "menfez"). Geçerse null.
        /// </summary>
        internal static string StructureWhy(BState B, FacilityRoom c)
        {
            var s = ExitSteps(B);
            if (!Dirs.Any(d => Inb(c.Focus.X + d[0], c.Focus.Y + d[1]) && s[c.Focus.Y + d[1], c.Focus.X + d[0]] >= 0)) return "odak";
            if (c.DeviceAt is Pt dv && !Dirs.Any(d => Inb(dv.X + d[0], dv.Y + d[1]) && s[dv.Y + d[1], dv.X + d[0]] >= 0)) return "donanim";
            int pockets = 0;
            foreach (var t in AllTiles()) if (Passable(B, t.X, t.Y) && s[t.Y, t.X] < 0) pockets++;
            if (pockets > 2) return "cep";
            foreach (var t in AllTiles())
            {
                if (CellAt(B, t.X, t.Y).O?.K != "spawner") continue;
                if (!Dirs.Any(d => Inb(t.X + d[0], t.Y + d[1]) && s[t.Y + d[1], t.X + d[0]] >= 0)) return "dolap";
            }
            if (c.Shutter != null && c.ShutterDoors.Any(t => !Passable(B, t.X, t.Y) || s[t.Y, t.X] < 0)) return "kepenk";
            foreach (var v in c.Vents)
            {
                var cell = CellAt(B, v.X, v.Y);
                if (cell.T != "floor" || cell.O != null || s[v.Y, v.X] < 0) return "menfez";
            }
            return null;
        }

        /// <summary>
        /// Son denetim: yapı kuralları, şart parçaları (<paramref name="parts"/> verilirse: parça ayrılmış kareye düşmez, fiziksel
        /// parça girişten en az 2 kare; hol ve turnike kenarı hariç) ve başlangıç makinelerinin yeri (<paramref name="excluded"/>
        /// kareleri dışında en az bir bakım, <see cref="FacilityMaps.MinDroneSpots"/> dron yeri).
        /// </summary>
        static string FinalWhy(Cell[,] cells, FacilityRoom c, IEnumerable<PlanPart> parts, HashSet<int> excluded)
        {
            var B = new BState { Cells = cells, Exits = new List<Pt>(c.West) };
            var why = StructureWhy(B, c);
            if (why != null) return why;
            if (parts != null)
            {
                var reserved = new HashSet<int>(c.Reserved.Select(Key));
                foreach (var p in parts)
                {
                    if (p.Kind == "hol" || p.Kind == "turnike" || p.Kind == "turnike-acik") continue;
                    if (reserved.Contains(Key(p.At))) return "parca";
                    if (FacilityMaps.IsPhysicalPart(p.Kind) && c.West.Any(w => Dist(w, p.At) < 2)) return "parca";
                }
            }
            var s0 = ExitSteps(B);
            var taken = new HashSet<int>();
            foreach (var t in SquadTiles(B, c, excluded, 3)) if (t is Pt q) taken.Add(Key(q));
            if (MachineSpots(B, c, s0, excluded, taken, true).Count < FacilityMaps.MinMaintSpots) return "makine-yeri";
            if (MachineSpots(B, c, s0, excluded, taken, false).Count < FacilityMaps.MinDroneSpots) return "makine-yeri";
            return null;
        }

        /// <summary>
        /// Planın bütün hâllerini yeniden sınar: şartsız tahta, kademe 1–2, kademe 3, rafın öbür konumu (geçit son karede) ve istif
        /// konteynerinin öbür konumu. Geçerse
        /// null, değilse "hâl:kod".
        /// </summary>
        internal static string RecheckRoom(FacilityRoom r)
        {
            string why = FinalWhy(r.BaseCells, r, null, new HashSet<int>());
            if (why != null) return "base:" + why;
            if (r.Event == null) return null;
            if (r.Cells3 == null || r.Ev3 == null || r.Cells1 == null || r.Ev1 == null) return "sart:yok";
            var ex = new HashSet<int>(r.PartTiles(3));
            why = FinalWhy(r.Cells1, r, r.PartsAt(1), ex);
            if (why != null) return "k1:" + why;
            why = FinalWhy(r.Cells3, r, r.PartsAt(3), ex);
            if (why != null) return "k3:" + why;
            if (r.Event == "raf")
            {
                foreach (var (cells, ev) in new[] { (r.Cells1, r.Ev1), (r.Cells3, r.Ev3) })
                {
                    var alt = CloneCells(cells);
                    var rail = ev.Area;
                    alt[rail[0].Y, rail[0].X].T = "wall";
                    alt[rail[rail.Count - 1].Y, rail[rail.Count - 1].X].T = "floor";
                    why = FinalWhy(alt, r, r.PartsAt(3), ex);
                    if (why != null) return "raf:" + why;
                }
            }
            if (r.Event == "istif")
            {
                // §B.9: konteyner öbür iniş yerindeyken de oda geçerli
                foreach (var (cells, ev) in new[] { (r.Cells1, r.Ev1), (r.Cells3, r.Ev3) })
                {
                    var alt = CloneCells(cells);
                    Pt a = StackFrom(ev), b = StackLand(ev);
                    alt[a.Y, a.X].T = "floor";
                    alt[b.Y, b.X].T = "wall";
                    why = FinalWhy(alt, r, r.PartsAt(3), ex);
                    if (why != null) return "istif:" + why;
                }
            }
            return null;
        }

        // ---------- Şart ----------
        /// <summary>
        /// Şartı plan tahtasının kopyasına <paramref name="tier"/> kademesiyle kurar (<see cref="EventSetup"/> değişmeden): ayrılmış
        /// kareler kurulum boyunca maskelenir (turnike hariç: hol kenarı kapıya değebilir, maske hole serbest giriş açardı). Olmazsa Ev null.
        /// </summary>
        static (Cell[,] Cells, EvState Ev) SetupVariant(BState P, FacilityRoom c, int tier)
        {
            var E = P.Clone();
            var q = P.Params;
            E.Params = new RaidParams
            {
                Tier = tier, Event = q.Event, Traits = q.Traits, CivilianHp = q.CivilianHp, MissionKind = q.MissionKind,
                Region = q.Region, SectorId = q.SectorId,
            };
            bool mask = c.Event != "turnike";
            if (mask)
                foreach (var t in c.Reserved)
                {
                    var cell = E.Cells[t.Y, t.X];
                    if (cell.T != "wall" && cell.O == null) cell.O = NewObj(MaskKind, 1);
                }
            EventSetup(E, E.Params, c.DraftRows);
            if (mask)
                foreach (var t in c.Reserved)
                    if (E.Cells[t.Y, t.X].O?.K == MaskKind) E.Cells[t.Y, t.X].O = null;
            return (E.Cells, E.Ev);
        }

        /// <summary>
        /// Düşük kademenin kurulumu yüksek kademeninkinin kırpılmışı mı: tavanda çatlaklar alt küme ve en çok bir eksik, öbür her
        /// şey aynı; tüpte tüp listesi önek ve en çok bir eksik, hücreler eksik tüpün karesi dışında aynı.
        /// </summary>
        static bool LowSubsetOfHigh(string ev, (Cell[,] Cells, EvState Ev) lo, (Cell[,] Cells, EvState Ev) hi)
        {
            bool SameCell(Cell a, Cell b, bool obj) => a.T == b.T && a.Shelf == b.Shelf && a.Phase == b.Phase && (!obj || a.O?.K == b.O?.K);
            if (ev == "tavan")
            {
                int extra = 0;
                foreach (var t in AllTiles())
                {
                    Cell a = lo.Cells[t.Y, t.X], b = hi.Cells[t.Y, t.X];
                    if (!SameCell(a, b, true)) return false;
                    if (a.Crack && !b.Crack) return false;
                    if (b.Crack && !a.Crack) extra++;
                }
                return extra <= 1;
            }
            if (ev == "tup")
            {
                var f1 = lo.Ev.Fuses; var f3 = hi.Ev.Fuses;
                if (f1.Count > f3.Count || f3.Count - f1.Count > 1) return false;
                for (int i = 0; i < f1.Count; i++) if (f1[i].X != f3[i].X || f1[i].Y != f3[i].Y || f1[i].Dir != f3[i].Dir) return false;
                var diff = new HashSet<int>(f3.Skip(f1.Count).Select(f => f.Y * N + f.X));
                foreach (var t in AllTiles())
                {
                    Cell a = lo.Cells[t.Y, t.X], b = hi.Cells[t.Y, t.X];
                    if (!SameCell(a, b, !diff.Contains(Key(t))) || a.Crack != b.Crack) return false;
                }
                return true;
            }
            return true;
        }

        /// <summary>Şartın parçaları (en yüksek kademenin kurulumundan); yalnız düşük kademede olmayan çatlak ve tüp 3. kademededir. Aşama 12:
        /// Katar ve Yalpa parça üretmez (kenar geometriden, <see cref="IsOpenEdge"/>; yatış takvimden, <see cref="TiltAt"/>).</summary>
        static List<PlanPart> ExtractParts(string ev, (Cell[,] Cells, EvState Ev) lo, (Cell[,] Cells, EvState Ev) hi)
        {
            var o = new List<PlanPart>();
            var e = hi.Ev;
            var cells = hi.Cells;
            void Add(string kind, Pt at, int dir = -1, int min = 1, Pt? to = null) => o.Add(new PlanPart { Kind = kind, At = at, Dir = dir, MinTier = min, To = to });
            switch (ev)
            {
                case "bulut":
                    Add("meme", e.P);
                    if (!Same(e.P, e.Q)) Add("meme", e.Q);
                    foreach (var t in e.Area.Concat(e.Area2).GroupBy(Key).Select(g => g.First())) Add("bulut", t);
                    break;
                case "raf":
                    foreach (var t in e.Area) Add("raf", t);
                    break;
                case "gaz":
                    Add("sizinti", e.P);
                    foreach (var t in e.Area) Add("gaz", t);
                    break;
                case "tavan":
                    foreach (var t in AllTiles())
                        if (cells[t.Y, t.X].Crack) Add("catlak", t, min: lo.Cells[t.Y, t.X].Crack ? 1 : 3);
                    break;
                case "asansor": case "kabin":
                    Add("durak", e.P);
                    Add("durak", e.Q);
                    break;
                case "kriyo":
                    foreach (var t in e.Area) Add("kriyo", t);
                    break;
                case "turnike":
                    foreach (var t in e.Area) Add("hol", t);
                    foreach (var g in HolEdges(new BState { Cells = cells, Ev = e }).ToList())
                        Add(g.Both ? "turnike-acik" : "turnike", new Pt(g.X, g.Y), to: new Pt(g.X2, g.Y2));
                    break;
                case "kaynak": case "robotkol":
                    Add("kol", e.P, dir: e.Mode);
                    break;
                case "faz":
                    foreach (var t in AllTiles())
                    {
                        var c = cells[t.Y, t.X];
                        if (c.T == "cable" && c.Phase != 0) Add(c.Phase == 1 ? "faz-a" : "faz-b", t);
                    }
                    break;
                case "suzgec":
                    Add("suzgec", e.P);
                    break;
                case "yuruyenyol":
                    // §B.9: her bant karesi yönüyle (paftada ok)
                    foreach (var t in AllTiles())
                        if (cells[t.Y, t.X].Belt != 0) Add("bant", t, dir: cells[t.Y, t.X].Belt - 1);
                    break;
                case "tup":
                    foreach (var f in e.Fuses)
                        Add("tup", new Pt(f.X, f.Y), dir: f.Dir, min: lo.Ev.Fuses.Any(l => l.X == f.X && l.Y == f.Y && l.Dir == f.Dir) ? 1 : 3);
                    break;
                case "oluk":
                    foreach (var t in AllTiles()) if (cells[t.Y, t.X].Melt) Add("oluk", t);
                    break;
                case "bolme":
                    foreach (var t in AllTiles()) if (cells[t.Y, t.X].Flood) Add("su", t);
                    break;
                case "varil":
                    // §B.9: üç varil, kademeden bağımsız
                    foreach (var f in e.Fuses) Add("varil", new Pt(f.X, f.Y), min: 1);
                    break;
                case "kereste":
                    // §B.9: en çok 4 yığın, kademeden bağımsız
                    foreach (var f in e.Fuses) Add("kereste", new Pt(f.X, f.Y), min: 1);
                    break;
                case "koridor":
                    foreach (var t in AllTiles()) if (cells[t.Y, t.X].Cold) Add("koridor", t);
                    break;
                case "yorunge":
                    // Mars: siper kareleri, kademeden bağımsız
                    foreach (var t in AllTiles()) if (cells[t.Y, t.X].Shelter) Add("siper", t, min: 1);
                    break;
                case "istif":
                    // §B.9: konteyner başlangıç yerinde (P), öbür iniş yeri (Q); kademeden bağımsız
                    Add("konteyner", StackFrom(e), min: 1);
                    Add("vinc_yeri", StackLand(e), min: 1);
                    break;
                case "yag":
                    Add("hortum", e.P);
                    foreach (var t in e.Area) Add("yag", t);
                    break;
            }
            return o;
        }

        /// <summary>
        /// Şartın ilk <paramref name="turns"/> turda olay adımı işleyen turları. Darbe
        /// ve evre güdümlü şartlarda (kaynak, robot kol, tavan, tüp, varil, kereste) ve hep açık şartlarda (yürüyen yol, döküm oluğu, su, soğuk koridor) boş.
        /// </summary>
        internal static IReadOnlyList<int> EventStepTurns(string id, int turns)
        {
            var B = new BState { Ev = new EvState { Id = id } };
            var o = new List<int>();
            for (int t = 1; t <= turns; t++)
            {
                bool step;
                switch (id)
                {
                    case "bulut": step = t % 2 == 1; break;
                    case "raf": step = ShiftAt(B, t); break;
                    case "gaz": step = GasFillAt(t) || GasVentAt(t); break;
                    case "asansor": step = LiftDeparts(B, t); break;
                    case "kabin": step = CabinDeparts(t); break;
                    case "istif": step = StackAt(B, t); break;
                    case "yorunge": step = StormAt(B, t); break;
                    case "kriyo": step = FreezeAt(t); break;
                    case "turnike": step = GateTurnAt(B, t); break;
                    case "suzgec": step = DrainAt(t); break;
                    // §B.9: robot kol her evre işler (kaynak gibi boş); yürüyen yolun takvimi yok (boş)
                    case "yag": step = t == 2; break;
                    case "faz": step = LivePhase(t + 1) != LivePhase(t); break;
                    // Aşama 12: Yalpa çift turlar; Katar'ın adımı yok
                    case "yalpa": step = TiltAt(B, t); break;
                    default: step = false; break;
                }
                if (step) o.Add(t);
            }
            return o;
        }

        // ---------- Oda kurulumu ----------
        /// <summary>
        /// Tesis odasının taktik tahtası: yapı, sabit nesneler ve şart parçaları plandan kopyalanır; makineler oda tohumuyla
        /// (setup.Seed) yerleşir. Serpiştirme yoktur. S.Rng'ye dokunmaz. Hazırlık ve izler oda zincirinin işidir
        /// (RaidChain.Setup).
        /// </summary>
        public static BState CreateRoom(RaidParams p, FacilityRoom room, RoomSetup setup)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            if (room == null) throw new ArgumentNullException(nameof(room));
            if (setup == null) throw new ArgumentNullException(nameof(setup));
            // Aşama 11: savunma odası kendi tahtasını kurar (Baskin.Defense.cs)
            var B = setup.Defense ? DefenseBoard(p, room, setup) : RoomBoard(p, room, setup);
            PlanEnemies(B);
            FieldDogReport(B);
            if (!p.Traits.Contains("guvenli")) PlaceSpawns(B);
            B.FxList.Clear();
            return B;
        }

        /// <summary>
        /// <see cref="CreateRoom"/>'un ilk bölümü: tahta, başlangıç makineleri (planlanmadan önceki yerlerinde), kadro, kademe ekleri ve imza, olay, açılış ve hazırlık satırları. Testler makinelerin
        /// başlangıç yerini buradan okur (plan onları yürütür). setup ekleri varsayılanındayken çıktı ve çekim sırası aşama 1'in aynısı.
        /// </summary>
        internal static BState RoomBoard(RaidParams p, FacilityRoom room, RoomSetup setup)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            if (room == null) throw new ArgumentNullException(nameof(room));
            if (setup == null) throw new ArgumentNullException(nameof(setup));
            if (room.Event != null && !string.IsNullOrEmpty(p.Event) && p.Event != room.Event)
                throw new ArgumentException("Baskının olayı odanın olayı değil: " + p.Event + " / " + room.Event + " (" + room.Id + ")", nameof(p));
            var B = new BState
            {
                Params = p, Rs = setup.Seed, Room = room, Layout = room.NameKey,
                SpawnPerTurn = p.Traits.Contains("kopya") ? 2 : 1,
                IsCore = p.IsCore && p.MissionKind != "loot",
                Signature = string.IsNullOrEmpty(p.Signature) ? null : p.Signature,
                EnemyHp = p.Traits.Contains("guclu") ? 1 : 0,
                EnemyMove = p.Traits.Contains("devriye") ? 1 : 0,
                Fog = p.Traits.Contains("sis"),
                Smart = p.Tactics > 0,
                Moves = setup.Moves ?? MoveRules.From(null),
            };
            Rnd(B);
            bool eventOn = room.Event != null && !string.IsNullOrEmpty(p.Event);
            var src = !eventOn ? room.BaseCells : p.Tier >= 3 ? room.Cells3 : room.Cells1;
            var ev = !eventOn ? null : p.Tier >= 3 ? room.Ev3 : room.Ev1;
            int cabinet = p.Traits.Contains("zirhli") ? 1 : 0;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var c = src[y, x].Clone();
                    var o = c.O;
                    if (o != null)
                    {
                        int hp = o.Hp;
                        if (IsTarget(o.K))
                        {
                            o.K = B.IsCore ? "core" : "node";
                            hp = (B.IsCore ? 5 : 4) + cabinet + (IsLoot(B) || B.IsCore ? 0 : p.TargetHpBonus);
                            // Tesis hazırlığı (soğutma vanası kapalı, sunucu görevi): hedef dolap eksik canla, en az 1
                            if (setup.TargetHpLess > 0) hp = Math.Max(1, hp - setup.TargetHpLess);
                        }
                        else if (o.K == StationKind) hp = StationHp(p);
                        else if (o.K == "cool" || o.K == "tup" || o.K == "kol" || o.K == "varil" || o.K == "kereste") hp = 1;
                        else if (o.K == "spawner") hp = 2;
                        else if (IsDevice(o.K)) hp = Math.Max(1, setup.DeviceHp);
                        o.Hp = o.Max = hp;
                    }
                    B.Cells[y, x] = c;
                }
            // Tesis aşama 10: önlemlerin yapısal kaplaması (çift cidar, koku yayıcı; RNG'siz), kadro ve makine karelerinden önce
            ApplyCounterCells(B.Cells, room, eventOn, B.Moves.DoubleWall, B.Moves.Emitter, B.Moves.DoubleWalls, B.Moves.EmitterHp);
            // Tesis aşama 11: odanın izleri (kalıcı tahta; RNG'siz), kaplamadan sonra, kadro ve makine karelerinden önce. İzsiz emirde hiçbir şey
            if (setup.Marks != null && setup.Marks.Count > 0) FacilityMarks.Apply(B.Cells, room, setup.Marks, B.Rubble, eventOn);
            B.Exits = new List<Pt>(room.West);
            var excluded = eventOn ? new HashSet<int>(room.PartTiles(3)) : new HashSet<int>();
            // Kadronun kareleri önce ayrılır; makineler (kadrodan önce eklenir: kimlik sırası Create ile eş) onlara konmaz
            var squad = SquadOf(p);
            // Aşama 8: ekiple giren köpekler kadrodan sonra yer alır; kareleri makineye kapalıdır
            var extra = EnteringUnits(B, squad);
            var spots = SquadTiles(B, room, excluded, squad.Count + extra.Count);
            var taken = new HashSet<int>(spots.Where(t => t != null).Select(t => Key(t.Value)));
            var bodyTiles = new HashSet<int>(spots.Skip(squad.Count).Where(t => t != null).Select(t => Key(t.Value)));
            var s0 = ExitSteps(B);
            // Tesis hazırlığı (çağrı anteni kırık, hedef odası): önce kademe ekinden, yetmezse başlangıç dronundan; bakım robotu kalır
            int tierCut = Math.Min(Math.Max(0, setup.MachinesLess), TierExtra(p));
            int startCut = Math.Max(0, setup.MachinesLess) - tierCut;
            int start = setup.Machines - Math.Min(startCut, Math.Max(0, setup.Machines - 1));
            // Öğretici oda (TutorialRoom): makineler elle çizilen karelerinde, aynı yerde (kadrodan önce; RNG'siz)
            if (setup.FixedMachines != null)
                foreach (var (kind, at) in setup.FixedMachines) B.Units.Add(NewUnit(B, kind, at.X, at.Y));
            else
            for (int m = 0; m < start; m++)
            {
                bool maint = m == 0;
                var cand = MachineSpots(B, room, s0, excluded, taken, maint);
                // Sürüm 10: odağın yanında boş kare kalmadıysa (dar oda, koku yayıcı) bakım robotu öbür makine karelerinden birine konur:
                // makine ve çekim sayısı önlemden bağımsız kalır
                if (cand.Count == 0 && maint) cand = MachineSpots(B, room, s0, excluded, taken, false);
                if (cand.Count == 0) continue;
                var t = cand[(int)Math.Floor(Rnd(B) * cand.Count)];
                B.Units.Add(NewUnit(B, maint ? "bakim" : "dron", t.X, t.Y));
            }
            AddSquad(B, p, squad, spots);
            AddTierMachines(B, p, pt => CellAt(B, pt.X, pt.Y).Door == 0 && CellAt(B, pt.X, pt.Y).Vent == 0 && !CellAt(B, pt.X, pt.Y).Melt && !excluded.Contains(Key(pt)) && !bodyTiles.Contains(Key(pt)), tierCut);
            if (B.Signature != null) ApplySignature(B, p, p.Tier >= 3 ? 2 : 1);
            B.Ev = ev?.Clone();
            // Aşama 11: izden gelen moloz raf rayındaysa raf durur (izsiz emirde Rubble boş)
            if (B.Ev != null && B.Rubble.Count > 0 && B.Rubble.Any(t => src[t.Y, t.X].Shelf)) B.Ev.Stop = true;
            if (B.Ev != null) SayEvent(B, B.Ev.Id);
            SayOpening(B, p);
            B.QuietTurns = Math.Max(0, setup.QuietTurns);
            B.StillTurns = Math.Max(0, Math.Max(setup.StillTurns, setup.ThresholdTurns));
            // Sabit makineler ilk turu yerlerinde planlar (yürümeden nişan alır; öğretici odanın niyetleri her harekâtta aynı)
            if (setup.FixedMachines != null) B.StillTurns = Math.Max(B.StillTurns, 1);
            int less = tierCut + (setup.Machines - start);
            if (B.QuietTurns > 0) Say(B, Loc.F("Sigorta panosu kırık: kopya dolapları ilk {0} tur makine uyandırmaz.", B.QuietTurns), "good");
            if (less > 0) Say(B, Loc.F("Çağrı anteni kırık: {0} makine eksik geldi.", less), "good");
            if (setup.TargetHpLess > 0 && !IsLoot(B)) Say(B, Loc.F("Soğutma vanası kapalı: hedef dolap {0} can eksik.", setup.TargetHpLess), "good");
            if (setup.StillTurns > 0) Say(B, Loc.F("Soğutma vanası kapalı: makineler ilk {0} tur yürüyemez.", setup.StillTurns), "good");
            if (setup.ThresholdTurns > 0) Say(B, Loc.F("Eşik: makineler ilk {0} tur yürüyemez.", setup.ThresholdTurns), "good");
            // Köpekler (aşama 8) en sonda (kademe ekleri ve imzadan sonra): öbür birimlerin kimlik sırası değişmez
            AddUnits(B, extra, spots.Skip(squad.Count).ToList());
            return B;
        }

        /// <summary>
        /// Kadronun kareleri, kadro sırasıyla: önce giriş kareleri (batı girişi, y artan), taşanlar girişe yürüme uzaklığı en küçük boş
        /// zemine (kapı, menfez ve parça karesi değil; eşitlikte küçük y, sonra küçük x). Yer yoksa null.
        /// </summary>
        static List<Pt?> SquadTiles(BState B, FacilityRoom room, HashSet<int> excluded, int count)
        {
            var g = room.West;
            var o = new List<Pt?>();
            var taken = new HashSet<int>();
            int[,] s = null;
            for (int i = 0; i < count; i++)
            {
                if (i < g.Count) { o.Add(g[i]); taken.Add(Key(g[i])); continue; }
                s = s ?? ExitSteps(B);
                Pt? best = null;
                foreach (var t in AllTiles())
                {
                    var c = CellAt(B, t.X, t.Y);
                    // §B.9: kadro döküm oluğunda başlamaz (su PhysicalKinds'te)
                    if (c.T != "floor" || c.O != null || c.Door != 0 || c.Vent != 0 || c.Melt || excluded.Contains(Key(t)) || taken.Contains(Key(t)) || s[t.Y, t.X] < 0) continue;
                    if (best == null || s[t.Y, t.X] < s[best.Value.Y, best.Value.X]) best = t;
                }
                o.Add(best);
                if (best != null) taken.Add(Key(best.Value));
            }
            return o;
        }

        /// <summary>
        /// Başlangıç makinesinin aday kareleri (y, x sırası): boş zemin, uzak yarı (x ≥ 4), girişe bağlı; kapı, menfez, parça ve
        /// kadro karesi değil. Bakım robotu odağa en çok 2 kare (odak kasa odasındaysa içeride); dron kasa odasının dışında ve girişe
        /// açık atış hattı yok.
        /// </summary>
        static List<Pt> MachineSpots(BState B, FacilityRoom room, int[,] s0, HashSet<int> excluded, HashSet<int> taken, bool maint)
        {
            var o = new List<Pt>();
            int focusKey = Key(room.Focus);
            foreach (var t in AllTiles())
            {
                var c = CellAt(B, t.X, t.Y);
                int k = Key(t);
                if (c.T != "floor" || c.O != null || UnitAt(B, t.X, t.Y) != null || c.Door != 0 || c.Vent != 0 || c.Melt) continue;
                if (excluded.Contains(k) || taken.Contains(k) || CanonX(room, t) < 4 || s0[t.Y, t.X] < 0) continue;
                if (maint)
                {
                    if (Dist(t, room.Focus) > 2 || room.Inner.Contains(focusKey) && !room.Inner.Contains(k)) continue;
                }
                else
                {
                    if (room.Inner.Contains(k)) continue;
                    // Girişin ateş hattı: kanonik batıya doğru (dönük odada gerçek yönü başka) duvar ya da nesne yoksa giriş karesi görür
                    var ct = room.ToCanon(t);
                    int sx = ct.X - 1;
                    bool Clear(int cx) { var a = room.FromCanon(new Pt(cx, ct.Y)); return CellAt(B, a.X, a.Y).T != "wall" && CellAt(B, a.X, a.Y).O == null; }
                    while (sx > 0 && Clear(sx)) sx--;
                    if (sx == 0 && room.West.Any(w => Same(w, room.FromCanon(new Pt(0, ct.Y))))) continue;
                }
                o.Add(t);
            }
            return o;
        }
    }
}
