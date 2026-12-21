using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Bina planının üç paftası (Docs/TESIS-BASKINLARI-TASARIMI.md §7.1; tesis aşama 5): görev fişinin açık olduğu bölgenin sıradaki
    /// kanadı (<see cref="Simulation.NextLiberationSector"/>). Bilinen odanın (<see cref="Simulation.FacilityKnown"/>) paftası planın
    /// kendisidir: yapı, sabit nesneler ve bugünkü kademede görünen şart parçaları (<see cref="Simulation.FacilityPlanCells"/>,
    /// <see cref="FacilityRoom.PartsAt"/>); bilinmeyen odada yalnız başlık ve "PLAN YOK" damgası. Yalnız <see cref="FacilityRoom"/> ve
    /// planın kareleri okunur: oda kurulumu, baskın tahtası ve baskın kayıtları okunmaz, bu yüzden robot, niyet, robot sayısı ve
    /// uyanma karesi veriye giremez, veri baskın tohumundan bağımsızdır. Saf okumadır: komut yazmaz, RNG çekmez. Tesis aşama 10: planın
    /// kaplamasındaki yapısal önlemler (çift cidar, koku yayıcı) kırmızı kalem işaretleridir (<see cref="FacilityPlanSheetData.Counters"/>).
    /// Tesis planı yokken (koddan kurulan simülasyonsuz çağrı), bölgede alınacak kanat yokken ya da plan kanadı bulamazsa null.
    /// Cephe dışındaki bölgenin bilgi fişinde sıradaki kanat yalnız en az bir odası biliniyorsa gösterilir
    /// (<see cref="FacilityPlanData.Front"/> false; plan bilgisi zaten oyuncunundur, emir yine yalnız cepheden verilir). Hiçbir odası
    /// bilinmeyen kanadın üç boş "PLAN YOK" paftası bilgi fişinde haritayı örtmekten başka iş görmez (cephe dışında bilgi kaynağı yok).
    /// Rev6 3.11 (S31): bilinen paftada lejant (planın karelerinden, en çok <see cref="LegendMax"/> satır) ve kutulu durum satırı
    /// ("plan biliniyor" / "dinleme bekleniyor"); kişi, vardiya ve YZ satırı yazılmaz.
    /// <para>Ek 5 (Ek5-A7b, Ek5-S54): kanadın tek odası saldırı odasıdır (<see cref="FacilityMaps.AttackIndex"/>); kanat başına tek pafta
    /// kurulur (<see cref="FacilityPlanSheetData.Index"/> 1, başlık "PAFTA · HEDEF"; "PAFTA 1/1" yazılmaz). Sahnenin üç yaprağından yalnız
    /// ilki dolar (<c>FacilityPlanSheets.Show</c> veri dışındakileri kapatır). Savunulan kanatta terk notu yazılmaz (Ek5-S8 a: oda terk
    /// edilmez).</para>
    /// </summary>
    public static class FacilityPlanBuilder
    {
        /// <summary>Rev6 3.11 (S31): lejantın en çok satır sayısı (karedeki lejant 4 satır; sahnedeki havuz 4).</summary>
        public const int LegendMax = 4;

        public static FacilityPlanData Build(Simulation sim, string regionId) => Build(sim, regionId, null);

        /// <summary>
        /// Tesis aşama 11 (§8.4): <paramref name="sectorId"/> verilirse o kanadın paftaları (bölgenin kanadı olmalı); verilmezse görev fişinin
        /// kuşatma kipindeki kanat (<see cref="FacilityDefenseText.SlipSector"/>: savunulacak, alınmış kanat), yoksa sıradaki kanat.
        /// </summary>
        public static FacilityPlanData Build(Simulation sim, string regionId, string sectorId)
        {
            var plan = sim?.FacilityPlan;
            if (plan == null || string.IsNullOrEmpty(regionId) || sim.S.Liberation == null) return null;
            var siege = FacilityDefenseText.SlipSector(sim, regionId);
            var next = sectorId != null ? sim.LiberationSector(sectorId) : siege ?? sim.NextLiberationSector(regionId);
            if (next != null && next.Region != regionId) next = null;
            var wing = next == null ? null : plan.Wing(next.Id);
            if (wing == null) return null;
            // Ek 5 (Ek5-S54): kanadın tek paftası, saldırı odasının planı
            var room = wing.FirstOrDefault(r => r.Index == FacilityMaps.AttackIndex);
            if (room == null) return null;
            bool defended = siege != null && siege.Id == next.Id;
            var d = new FacilityPlanData
            {
                RegionId = regionId, SectorId = next.Id, Wing = next.Index + 1,
                Front = regionId == sim.S.Liberation.CurrentRegion || defended,
            };
            // Öğretici baskın (TutorialRoom): kanadın sıradaki emri eğitim odasında; paftası eğitim odasının sabit, bilinen planıdır (antet odanın
            // adı). Kanadın gerçek odası alınınca evraktan bilinir (inceleme, 21 Aralık 2026)
            if (!defended && sim.NextRaidIsTutorial(next))
                room = TutorialRoom.Room(new RaidParams { SectorId = next.Id, Region = next.Region, Rooms = new List<string> { room.Id } });
            d.Sheets.Add(Sheet(sim, room, room.NameKey == TutorialRoom.NameKey));
            return d.Front || d.Sheets.Any(s => s.Known) ? d : null;
        }

        /// <summary>Paftadaki odanın kısa adı (Ek 5: pafta hep saldırı odasıdır).</summary>
        public static string TypeWord => Loc.T("HEDEF");

        static FacilityPlanSheetData Sheet(Simulation sim, FacilityRoom room, bool known = false)
        {
            // Ek 5 (Ek5-S54): tek pafta, numarası 1; başlıkta pafta sayısı yok (yeni anahtar "PAFTA · {0}"). Eğitim odasının planı hep bilinir
            var s = new FacilityPlanSheetData { RoomId = room.Id, Index = 1, Known = known || sim.FacilityKnown(room.Id) };
            s.Title = Loc.F("PAFTA · {0}", TypeWord);
            if (!s.Known)
            {
                s.Stamp = Loc.T("PLAN YOK");
                s.Status = Loc.T("dinleme bekleniyor");
                s.HoverTitle = Loc.F("PAFTA · {0}", Loc.T("PLAN YOK"));
                // Ek 5 (Ek5-A7b düzeltme): evrak sıradaki kanadın tek odasını açar (Core LearnFacilityPapers, AttackIndex); giriş planı yok.
                // Yeni anahtar; sürüm 15'in "sıradakinin giriş planı" satırı tabloda kalır
                s.HoverLine = Loc.T("Bu odanın planı bilinmiyor. Ekibin girdiği oda teybe kaydedilir; kanat alınınca sıradaki kanadın planı evraktan çıkar; Gözetim görevindeki kişi de her vardiya bir odanın planını çıkarır.");
                return s;
            }

            var cells = sim.FacilityPlanCells(room);
            // Şart parçaları planın kareleriyle aynı kurala uyar (Simulation.FacilityPlanCells): bölge olayları açık ve odada şart var
            bool events = sim.B.liberationRegionEvents && room.Event != null;
            int copies = 0, coolers = 0, civilians = 0, cables = 0;
            bool vent = false, shutter = false;
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                {
                    var c = cells?[y, x];
                    var t = new PlanTile { X = x, Y = y };
                    if (c != null)
                    {
                        t.Ground = c.Shutter && c.T == "wall" ? PlanGround.Shutter : c.T == "wall" ? PlanGround.Wall : c.T == "cable" ? PlanGround.Cable : PlanGround.Floor;
                        t.Phase = t.Ground == PlanGround.Cable ? c.Phase : 0;
                        t.Door = c.Door;
                        t.Vent = c.Vent;
                        t.Item = Item(c.O?.K);
                    }
                    switch (t.Item)
                    {
                        case PlanItem.Copy: copies++; break;
                        case PlanItem.Cooler: coolers++; break;
                        case PlanItem.Civilian: civilians++; break;
                    }
                    // Tesis aşama 10 (K41): yapısal önlemler planın kaplamasından (Simulation.FacilityPlanCells = emirdeki tahta)
                    if (c != null && c.T == "wall" && c.Double) s.Counters.Add(new PlanMark { Kind = "cidar", X = x, Y = y });
                    if (c?.O?.K == "yayici") s.Counters.Add(new PlanMark { Kind = "yayici", X = x, Y = y });
                    if (t.Ground == PlanGround.Cable) cables++;
                    if (t.Ground == PlanGround.Shutter) shutter = true;
                    vent |= t.Vent != 0;
                    s.Tiles.Add(t);
                }
            // Tesis aşama 11 (§8.4, K39-6): kalıcı tahtanın izleri; yalnız plana uygulanmış olanlar (Core FacilityMarks.Apply'ın atladığı iz
            // planda da tahtada da yoktur: kareye bakılır, kural kopyalanmaz)
            var marks = sim.FacilityMarksOf(room.Id);
            var shown = new List<FacilityMark>();
            foreach (var m in marks)
            {
                if (m == null || m.X < 0 || m.Y < 0 || m.X >= Baskin.N || m.Y >= Baskin.N) continue;
                var c = cells?[m.Y, m.X];
                if (c == null || !Applied(c, m)) continue;
                shown.Add(m);
                if (FacilityMarks.IsObjectKind(m.Kind)) continue;
                s.Traces.Add(new PlanMark
                {
                    Kind = m.Kind, X = m.X, Y = m.Y, Hp = m.Hp, Max = m.Max,
                    Item = m.Kind == FacilityMarks.Device ? Item(room.Device) : Item(m.Kind),
                });
            }
            foreach (var m in shown.Where(x => FacilityMarks.IsObjectKind(x.Kind)))
                s.Traces.Add(new PlanMark { Kind = m.Kind, X = m.X, Y = m.Y, Hp = m.Hp, Max = m.Max, Item = Item(m.Kind) });
            if (events)
                foreach (var p in room.PartsAt(sim.Tier))
                    s.Marks.Add(new PlanMark
                    {
                        Kind = p.Kind, X = p.At.X, Y = p.At.Y, Dir = p.Dir,
                        ToX = p.To.HasValue ? p.To.Value.X : -1, ToY = p.To.HasValue ? p.To.Value.Y : -1,
                    });

            // Tesis aşama 12 (Katar): açık kenar satırları (Core Baskin.OpenEdgeRows; giriş vagonu şartsız)
            s.OpenEdges.AddRange(FacilityConditionText.PlanOpenRows(sim, room));

            string eventName = events && Baskin.RegionEvents.TryGetValue(room.Event, out var ev) ? Loc.T(ev.Name) : null;
            string device = room.Device != null && Baskin.ObjNames.TryGetValue(room.Device, out var dn) ? Loc.T(dn) : null;
            // Antet: oda adı; altında şartın adı (şart rengiyle) ya da donanım. Sözle tamamı üzerine gelme etiketinde
            s.Caption = room.Name;
            s.Note = eventName ?? device;
            s.NoteIsEvent = eventName != null;
            s.Status = Loc.T("plan biliniyor");
            Letters(s, room, device);
            Legend(s, room, device, copies, coolers, civilians, cables > 0, shutter, vent);

            // Üzerine gelme: plan sözle (çizimin anahtarı)
            var lines = new List<string>();
            if (device != null) lines.Add(Loc.F("Donanım: {0}", device));
            if (s.Tiles.Any(t => t.Item == PlanItem.Target)) lines.Add(room.Mission == "loot" ? Loc.T("İkmal kasası") : Loc.T("Hedef dolap"));
            if (copies > 0) lines.Add(Loc.F("Kopya dolabı: {0}", copies));
            if (coolers > 0) lines.Add(Loc.F("Soğutma ünitesi: {0}", coolers));
            if (civilians > 0) lines.Add(Loc.F("Telsiz istasyonu: {0}", civilians));
            if (cables > 0) lines.Add(Loc.T("Kablo kanalı"));
            if (shutter) lines.Add(Loc.T("Ağır kepenk"));
            if (vent) lines.Add(Loc.T("Menfez"));
            if (eventName != null) lines.Add(Loc.F("Olay: {0}", eventName));
            // Tesis aşama 12: şartın kuralı (Katar açık kenar, Yalpa yatış takvimi)
            string condition = FacilityConditionText.PlanLine(sim, room);
            if (condition != null) lines.Add(condition);
            s.CounterRange = sim.B.facilityEmitterRange;
            lines.AddRange(FacilityCounterText.PlanLines(sim, s.Counters.Any(m => m.Kind == "cidar"), s.Counters.Any(m => m.Kind == "yayici")));
            // Tesis aşama 11: izler ve YZ onarımı. Ek 5 (Ek5-S8 a): savunma tek oda, terk notu (PlanAbandonNote) yazılmaz
            string traceLine = FacilityDefenseText.PlanMarks(shown);
            if (traceLine != null) lines.Add(traceLine);
            lines.AddRange(FacilityDefenseText.PlanRepairs(sim, room));
            s.HoverTitle = Loc.F("PAFTA · {0}", DeskText.Upper(room.Name));
            s.HoverLine = string.Join(" · ", lines);
            return s;
        }

        /// <summary>
        /// Rev6 3.11 (S31): lejant planın karelerinden (hedef, donanım, kopya, soğutma, sivil, kablo, kepenk, menfez sırasıyla; en çok
        /// <see cref="LegendMax"/>). Antet donanımı zaten yazıyorsa (şartsız oda: Note = donanım) donanım lejantta tekrarlanmaz.
        /// </summary>
        static void Legend(FacilityPlanSheetData s, FacilityRoom room, string device, int copies, int coolers, int civilians, bool cables, bool shutter, bool vent)
        {
            void Add(PlanItem item, string word, PlanGround ground = PlanGround.Floor, bool v = false)
            {
                if (s.Legend.Count < LegendMax)
                    s.Legend.Add(new PlanLegendEntry { Item = item, Ground = ground, Vent = v, Word = word, Letter = s.ItemLetters.TryGetValue(item, out var l) ? l : null });
            }
            if (s.Tiles.Any(t => t.Item == PlanItem.Target)) Add(PlanItem.Target, room.Mission == "loot" ? Loc.T("İkmal kasası") : Loc.T("Hedef dolap"));
            var dev = Item(room.Device);
            if (s.NoteIsEvent && device != null && dev != PlanItem.None && s.Tiles.Any(t => t.Item == dev)) Add(dev, device);
            if (copies > 0) Add(PlanItem.Copy, Loc.T("Kopya dolabı"));
            if (coolers > 0) Add(PlanItem.Cooler, Loc.T("Soğutma ünitesi"));
            if (civilians > 0) Add(PlanItem.Civilian, Loc.T("Telsiz istasyonu"));
            if (cables) Add(PlanItem.None, Loc.T("Kablo kanalı"), PlanGround.Cable);
            if (shutter) Add(PlanItem.None, Loc.T("Ağır kepenk"), PlanGround.Shutter);
            if (vent) Add(PlanItem.None, Loc.T("Menfez"), v: true);
        }

        /// <summary>Ek 4 · E3 4e: harfli kutu olarak çizilen nesneler (kls.js paftaPlan "box"; pano ve anten kesik kutu).</summary>
        public static bool Lettered(PlanItem item) => item is PlanItem.Target or PlanItem.Copy or PlanItem.Cooler or PlanItem.Civilian or PlanItem.Panel or PlanItem.Antenna;

        /// <summary>
        /// Ek 4 · E3 4e (cevap Q13 (b)): paftadaki harfli nesnelerin harfi, var olan çevrilmiş adlarının ilk harfi (EN'de EN addan); iki
        /// nesnenin ilk harfi aynıysa ikisi de ilk iki harfle (yeni çeviri satırı yok).
        /// </summary>
        static void Letters(FacilityPlanSheetData s, FacilityRoom room, string device)
        {
            var names = new Dictionary<PlanItem, string>();
            var dev = Item(room.Device);
            foreach (var t in s.Tiles)
            {
                if (!Lettered(t.Item) || names.ContainsKey(t.Item)) continue;
                string name = t.Item switch
                {
                    PlanItem.Target => room.Mission == "loot" ? Loc.T("İkmal kasası") : Loc.T("Hedef dolap"),
                    PlanItem.Copy => Loc.T("Kopya dolabı"),
                    PlanItem.Cooler => Loc.T("Soğutma ünitesi"),
                    PlanItem.Civilian => Loc.T("Telsiz istasyonu"),
                    _ => t.Item == dev ? device : null,
                };
                if (!string.IsNullOrEmpty(name)) names[t.Item] = name.Trim();
            }
            foreach (var kv in names)
            {
                string first = Head(kv.Value, 1), two = Head(kv.Value, 2);
                bool clash = names.Any(o => o.Key != kv.Key && Head(o.Value, 1) == first);
                // İlk iki harf de çakışırsa (Sivil sunucu ↔ Sigorta panosu) ilk harf + ikinci sözcüğün baş harfi ("Ss", "Sp")
                bool clash2 = clash && names.Any(o => o.Key != kv.Key && Head(o.Value, 2) == two);
                s.ItemLetters[kv.Key] = !clash ? first : !clash2 ? two : Initials(kv.Value);
            }
        }

        static string Initials(string name)
        {
            var words = name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return words.Length > 1 ? string.Concat(Head(words[0], 1), DeskText.Lower(words[1].Substring(0, 1), DeskFormat.Lang)) : Head(name, 2);
        }

        static string Head(string name, int n)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string h = name.Substring(0, Math.Min(n, name.Length));
            return string.Concat(DeskText.Upper(h.Substring(0, 1)), h.Length > 1 ? DeskText.Lower(h.Substring(1), DeskFormat.Lang) : "");
        }

        /// <summary>İz planın karesine uygulanmış mı (Core <c>FacilityMarks.Apply</c>'ın sonucu karede okunur).</summary>
        static bool Applied(Baskin.Cell c, FacilityMark m) => m.Kind switch
        {
            FacilityMarks.Wall => c.T == "floor" && !c.Shutter,
            FacilityMarks.Shutter => c.Shutter && c.T == "floor",
            FacilityMarks.Device => c.O == null,
            FacilityMarks.Cool or FacilityMarks.Spawner => c.O == null,
            _ => c.O?.K == m.Kind,
        };

        /// <summary>Planın nesnesi (Core nesne kimliği → pafta işareti). Hedef dolabın türü (çekirdek ya da düğüm) baskında belli olur.</summary>
        public static PlanItem Item(string kind) => kind switch
        {
            null => PlanItem.None,
            "core" or "node" => PlanItem.Target,
            "spawner" => PlanItem.Copy,
            "cool" => PlanItem.Cooler,
            "civ" => PlanItem.Civilian,
            "pano" => PlanItem.Panel,
            "anten" => PlanItem.Antenna,
            "vana" => PlanItem.Valve,
            "enkaz" => PlanItem.Debris,
            "tup" or "varil" => PlanItem.Tank,
            "kol" => PlanItem.Arm,
            "tel" or "kalas" => PlanItem.Barrier,
            "hurda" => PlanItem.Scrap,
            _ => PlanItem.None,
        };
    }
}
