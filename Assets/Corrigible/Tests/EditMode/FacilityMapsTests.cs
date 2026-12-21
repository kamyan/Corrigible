using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Corrigible.Core;
using NUnit.Framework;

namespace Corrigible.Tests
{
    /// <summary>
    /// Tesis odalarının üreticisi (<see cref="FacilityMaps"/>, aşama 1; Ek 5 sürüm 16): harekâtın 36 odası (kanat başına saldırı odası)
    /// ve Mars'ın 3 odası, kimlikler, kapı kareleri (D8/E8, Katar'da H5/H4), her odanın kendi denetimleri, determinizm ve altın özet,
    /// tohum 1–200'ün istisnasız üretimi, S.Rng'nin dokunulmazlığı, her şartın saldırı odasında yer bulması, ayrılmış kareler, kademe
    /// varyantı, donanım kuralı (hedef odasında, Ek5-S9; pano / anten / vana eşit, Ek5-S69), satır sözlüğü, yapı kuralları (testin kendi
    /// BFS'iyle; saldırı odasında ağır kepenk ve menfez çifti, Ek5-S71 (b)), bölge özellikleri ve hız.
    /// Plan bölge bölge tembel üretilir; testler gereken bölgeyi ister (<see cref="FacilityPlan.Region"/>), hepsini değil.
    /// </summary>
    public class FacilityMapsTests
    {
        /// <summary>Satır sözlüğü (<see cref="FacilityMaps"/>): döküm ve taslak bunun dışında harf taşımaz.</summary>
        const string Dict = ".#~Eo=CPRVSKU";

        static int Count(IEnumerable<string> rows, char c) => rows.Sum(r => r.Count(ch => ch == c));
        static bool In(int x, int y) => x >= 0 && y >= 0 && x < Baskin.N && y < Baskin.N;
        static int Man(int ax, int ay, int bx, int by) => Math.Abs(ax - bx) + Math.Abs(ay - by);

        /// <summary>Karenin ekrandaki adı: sütun 'A' + x, satır N − y (Desk'in pafta ve tahta kuralı; Ek5-V12).</summary>
        static string Square(Baskin.Pt t) => ((char)('A' + t.X)).ToString() + (Baskin.N - t.Y).ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Satırlar üzerinde yürüyüş uzaklığı (testin kendi BFS'i; <paramref name="walk"/> yürünür harf; ulaşılamayan −1).</summary>
        static int[,] Bfs(IReadOnlyList<string> rows, IEnumerable<(int x, int y)> from, Func<char, bool> walk)
        {
            var d = new int[Baskin.N, Baskin.N];
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) d[y, x] = -1;
            var q = new Queue<(int x, int y)>();
            foreach (var f in from) { d[f.y, f.x] = 0; q.Enqueue(f); }
            while (q.Count > 0)
            {
                var (x, y) = q.Dequeue();
                foreach (var dd in Baskin.Dirs)
                {
                    int nx = x + dd[0], ny = y + dd[1];
                    if (!In(nx, ny) || d[ny, nx] >= 0 || !walk(rows[ny][nx])) continue;
                    d[ny, nx] = d[y, x] + 1; q.Enqueue((nx, ny));
                }
            }
            return d;
        }

        /// <summary>Hücreler üzerinde yürüyüş uzaklığı (testin kendi BFS'i: duvar ve nesne geçilmez; ulaşılamayan −1).</summary>
        static int[,] CellBfs(Baskin.Cell[,] cells, IEnumerable<Baskin.Pt> from)
        {
            bool Walk(int x, int y) => cells[y, x].T != "wall" && cells[y, x].O == null;
            var d = new int[Baskin.N, Baskin.N];
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) d[y, x] = -1;
            var q = new Queue<(int x, int y)>();
            foreach (var f in from) if (Walk(f.X, f.Y) && d[f.Y, f.X] < 0) { d[f.Y, f.X] = 0; q.Enqueue((f.X, f.Y)); }
            while (q.Count > 0)
            {
                var (x, y) = q.Dequeue();
                foreach (var dd in Baskin.Dirs)
                {
                    int nx = x + dd[0], ny = y + dd[1];
                    if (!In(nx, ny) || d[ny, nx] >= 0 || !Walk(nx, ny)) continue;
                    d[ny, nx] = d[y, x] + 1; q.Enqueue((nx, ny));
                }
            }
            return d;
        }

        static List<(int x, int y)> Tiles(IReadOnlyList<string> rows, Func<char, bool> pick)
        {
            var o = new List<(int x, int y)>();
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) if (pick(rows[y][x])) o.Add((x, y));
            return o;
        }

        /// <summary>Hücrenin yapısı (can hariç): zemin, nesne türü, geçit, menfez, kepenk ve şart bayrakları.</summary>
        static bool SameCell(Baskin.Cell a, Baskin.Cell b) =>
            a.T == b.T && a.O?.K == b.O?.K && a.Door == b.Door && a.Vent == b.Vent && a.Shutter == b.Shutter
            && a.Crack == b.Crack && a.Shelf == b.Shelf && a.Phase == b.Phase;

        static (int, int)[] Xy(IEnumerable<Baskin.Pt> pts) => pts.Select(t => (t.X, t.Y)).ToArray();

        /// <summary>Tema adları (sürüm 16: kanat başına bir, bugünkü hedef odasınınki).</summary>
        static readonly string[] TrainNames = { "Ön ikmal vagonu", "Arka ikmal vagonu", "Kumanda vagonu" };
        static readonly string[] PlatformNames = { "İskele ambarı", "Güverte ambarı", "Platform kumanda odası" };
        static readonly string[] OrbitNames = { "Kumanya bölmesi", "Reaktör denetimi", "Çekirdek odası" };

        // ---------- Kimlik ve şekil ----------
        /// <summary>
        /// Ek 5 (sürüm 16): harekâtın 36 odası, kanat başına tek oda (saldırı odası: hedef odası, dizin <see cref="FacilityMaps.AttackIndex"/>);
        /// giriş ve ara oda yok. Kimlik, görev, şart, donanım (hedef odasında, Ek5-S9; pano / anten / vana, Ek5-S69), ağır kepenk ve menfez
        /// çifti (Ek5-S71 (b); ileri geçit yok), adlar (na ve oc'de tema adları, öbür bölgelerde türün adları) ve Mars'ın 3 odası (tema
        /// adları, <see cref="FacilityPlan.Rooms"/>'a girmez).
        /// </summary>
        [Test]
        public void Plan_Has36Rooms_WithStableIds([Values(1u, 79u, 4242u)] uint seed)
        {
            var plan = FacilityMaps.For(seed);
            var rooms = plan.Rooms;
            Assert.AreEqual(36, rooms.Count);
            CollectionAssert.AllItemsAreUnique(rooms.Select(r => r.Id).ToList());
            foreach (var r in rooms)
            {
                var def = GameData.Region(r.Region);
                Assert.AreEqual(FacilityMaps.RoomId(r.SectorId, r.Index), r.Id);
                Assert.AreEqual((FacilityMaps.AttackIndex, RoomType.Target), (r.Index, r.Type), r.Id);
                Assert.AreSame(r, plan.Room(r.Id), r.Id);
                Assert.AreSame(r, plan.Room(r.SectorId, FacilityMaps.AttackIndex), r.Id);
                Assert.IsNull(plan.Room(r.SectorId, 1), r.Id + ": giriş odası yok");
                Assert.IsNull(plan.Room(r.SectorId, 2), r.Id + ": ara oda yok");
                Assert.AreEqual(r.Wing <= 2 ? "loot" : "server", r.Mission, r.Id);
                Assert.AreEqual(FacilityMaps.EventFor(def, FacilityRules.All), r.Event, r.Id);
                CollectionAssert.Contains(FacilityMaps.Devices, r.Device, r.Id);
                Assert.AreEqual(2, r.Vents.Count, r.Id + ": menfez çifti");
                Assert.IsNotNull(r.Shutter, r.Id + ": ağır kepenk");
                Assert.AreEqual(2, r.ShutterDoors.Count, r.Id + ": kepengin iki yanı");
            }
            foreach (var wing in rooms.GroupBy(r => r.SectorId))
            {
                Assert.AreEqual(1, wing.Count(), wing.Key);
                CollectionAssert.AreEqual(wing.ToList(), plan.Wing(wing.Key).ToList(), wing.Key);
            }
            foreach (var region in rooms.GroupBy(r => r.Region))
            {
                Assert.AreEqual(3, region.Count(), region.Key);
                CollectionAssert.AreEqual(new[] { 1, 2, 3 }, region.Select(r => r.Wing).ToArray(), region.Key);
                CollectionAssert.AllItemsAreUnique(region.Select(r => r.NameKey).ToList(), "bölgede ad tekrarı " + region.Key);
                if (region.Key == "na") CollectionAssert.AreEqual(TrainNames, region.Select(r => r.NameKey).ToArray());
                else if (region.Key == "oc") CollectionAssert.AreEqual(PlatformNames, region.Select(r => r.NameKey).ToArray());
                else foreach (var r in region) CollectionAssert.Contains(RaidMaps.Names[r.MapKind], r.NameKey, r.Id);
            }
            var mars = plan.Region(GameData.MarsId);
            Assert.AreEqual(3, mars.Count, "Mars");
            CollectionAssert.AreEqual(OrbitNames, mars.Select(r => r.NameKey).ToArray(), "Mars adları");
            foreach (var r in mars)
            {
                Assert.AreEqual((FacilityMaps.AttackIndex, RoomType.Target), (r.Index, r.Type), r.Id);
                Assert.AreEqual(FacilityMaps.RoomId(r.SectorId, FacilityMaps.AttackIndex), r.Id);
                Assert.AreSame(r, plan.Room(r.Id), r.Id);
                Assert.AreEqual(FacilityMaps.EventFor(GameData.Mars, FacilityRules.All), r.Event, r.Id);
                CollectionAssert.Contains(FacilityMaps.Devices, r.Device, r.Id);
                Assert.IsTrue(r.Shutter != null && r.Vents.Count == 2, r.Id + ": Mars odasında kepenk ve menfez");
            }
            Assert.IsFalse(rooms.Any(r => r.Region == GameData.MarsId), "Mars planın odalarına girmez");
        }

        /// <summary>
        /// Ek 5 kabulü: her saldırı odasının kapı kareleri (<see cref="FacilityRoom.West"/>) kuzeyde (3,0)(4,0) = D8/E8, Katar'da doğuda
        /// (7,3)(7,4) = H5/H4 (sütun 'A' + x, satır 8 − y). Kanonik giriş (0,3)(0,4); dönüş 3 (Katar 2); kapı hücreleri planın tahtasında.
        /// Mars dahil.
        /// </summary>
        [Test]
        public void AttackRoom_Door_D8E8_KatarH5H4([Values(1u, 79u, 4242u)] uint seed)
        {
            var plan = FacilityMaps.For(seed);
            int katar = 0;
            foreach (var r in plan.Rooms.Concat(plan.Region(GameData.MarsId)))
            {
                bool k = r.Event == "katar";
                if (k) katar++;
                CollectionAssert.AreEqual(k ? new[] { (7, 3), (7, 4) } : new[] { (3, 0), (4, 0) }, Xy(r.West), r.Id + ": kapı kareleri");
                CollectionAssert.AreEqual(k ? new[] { "H5", "H4" } : new[] { "D8", "E8" }, r.West.Select(Square).ToArray(), r.Id + ": ekrandaki ad");
                Assert.AreEqual(k ? 2 : 3, r.Turn, r.Id + ": dönüş");
                CollectionAssert.AreEquivalent(new[] { (0, 3), (0, 4) }, Xy(r.West.Select(r.ToCanon)), r.Id + ": kanonik giriş");
                foreach (var w in r.West)
                {
                    var back = r.FromCanon(r.ToCanon(w));
                    Assert.AreEqual((w.X, w.Y), (back.X, back.Y), r.Id);
                    Assert.AreEqual(1, r.BaseCells[w.Y, w.X].Door, r.Id + ": kapı hücresi");
                }
                Assert.IsEmpty(r.West.Where(w => Baskin.OpenEdgeRows(r).Contains(w.Y)), r.Id + ": kapı açık kenarda");
            }
            Assert.AreEqual(3, katar, "Katar'ın üç odası (na)");
        }

        [Test]
        public void Ids_DoNotParseAsSectors()
        {
            foreach (var r in FacilityMaps.For(79).Rooms)
            {
                Assert.AreEqual(-1, GameData.SectorIndex(r.Id), r.Id);
                Assert.IsTrue(FacilityMaps.ParseRoomId(r.Id, out var sector, out int index), r.Id);
                Assert.AreEqual(r.SectorId, sector, r.Id);
                Assert.AreEqual(r.Index, index, r.Id);
            }
            foreach (var bad in new[] { "weu_2.0", "weu_2.4", "weu_2", ".1", "weu_2.x", "", null })
                Assert.IsFalse(FacilityMaps.ParseRoomId(bad, out _, out _), bad ?? "null");
        }

        /// <summary>
        /// Recheck, üreticinin odayı kabul etmeden önce çalıştırdığı denetimin aynısıdır: burada yalnız planın üretimden sonra
        /// değişmediğini korur (önbellekteki plan paylaşılır). Bağımsız iddia: hedef dolabın ve donanımın girişe bağlı bir komşusu
        /// testin kendi BFS'iyle şartsız tahtada ve iki kademe hâlinde; kepengin iki yanı da (Ek5-S71 (b); bölme kepengi saldırı odasında
        /// olabilir, kuralı <see cref="Structure_FollowsTheRules"/>'ta).
        /// </summary>
        [Test]
        public void EveryRoom_PassesItsChecks([Range(1, 12)] int seed)
        {
            foreach (var r in FacilityMaps.For((uint)seed).Rooms)
            {
                string why = FacilityMaps.Recheck(r);
                Assert.IsNull(why, r.Id + ": " + why + "\n" + string.Join("\n", r.Rows));
                Assert.IsNotNull(r.Shutter, r.Id);
                Assert.IsNotNull(r.Ev3, r.Id);
                Assert.IsNotNull(r.Ev1, r.Id);
                foreach (var (name, cells) in new[] { ("base", r.BaseCells), ("k1", r.Cells1), ("k3", r.Cells3) })
                {
                    if (cells == null) continue;
                    var d = CellBfs(cells, r.West);
                    bool Near(Baskin.Pt t) => Baskin.Dirs.Any(dd => In(t.X + dd[0], t.Y + dd[1]) && d[t.Y + dd[1], t.X + dd[0]] >= 0);
                    Assert.IsTrue(Near(r.TargetAt.Value), $"{r.Id} {name}: hedefe yol yok");
                    Assert.IsTrue(Near(r.DeviceAt.Value), $"{r.Id} {name}: donanıma yol yok");
                    Assert.IsTrue(r.ShutterDoors.All(t => d[t.Y, t.X] >= 0), $"{r.Id} {name}: kepengin yanına yol yok");
                }
            }
        }

        // ---------- Determinizm ----------
        [Test]
        public void SameSeed_SameRooms_RegardlessOfOrder()
        {
            FacilityMaps.ClearCache();
            var first = FacilityMaps.For(17).Rooms.Select(FacilityMaps.Dump).ToList();
            FacilityMaps.ClearCache();
            var again = FacilityMaps.For(17).Rooms.Select(FacilityMaps.Dump).ToList();
            CollectionAssert.AreEqual(first, again);
            // Önce tek bölge, sonra hepsi: bölge akışları bağımsız, üretim sırası sonucu değiştirmez
            FacilityMaps.ClearCache();
            var plan = FacilityMaps.For(17);
            var oc = plan.Region("oc").Select(FacilityMaps.Dump).ToList();
            CollectionAssert.AreEqual(first, plan.Rooms.Select(FacilityMaps.Dump).ToList());
            CollectionAssert.AreEqual(first.Where(d => d.StartsWith("oc_", StringComparison.Ordinal)).ToList(), oc);
            FacilityMaps.ClearCache();
            var other = new HashSet<string>(FacilityMaps.For(18).Rooms.Select(FacilityMaps.Dump));
            Assert.AreEqual(0, first.Count(other.Contains), "For(17) ile For(18) ortak döküm");
        }

        /// <summary>Altın değer aşama 1'de (Core) Unity dışında, Mono koşum takımıyla yakalandı; sürüm 11'den beri Unity'de Core ile
        /// yakalanır: 36 odanın dökümü (kimlik, tür, ad, donanım, şart, satırlar, parçalar). Değişirse üretim değişmiştir: bilinçliyse
        /// <see cref="FacilityMaps.GeneratorVersion"/>'ı artır ve değeri yeniden yakala.</summary>
        /// <summary>Baskın üç telsiz istasyonuyla oynanır (kayıt 27): her bölgenin, her kanadın, Mars'ın odasında tam üç istasyon.</summary>
        [Test]
        public void EveryRoom_HasExactlyThreeStations()
        {
            foreach (uint seed in new uint[] { 1, 7, 79, 4242 })
            {
                var plan = FacilityMaps.For(seed);
                foreach (var r in plan.Rooms) Assert.AreEqual(3, Count(r.Rows, 'S'), seed + " " + r.Id);
                foreach (var s in new[] { "mars_1", "mars_2", "mars_3" })
                    foreach (var r in plan.Wing(s) ?? new List<FacilityRoom>()) Assert.AreEqual(3, Count(r.Rows, 'S'), seed + " " + r.Id);
            }
        }

        [Test]
        public void Golden_Seed79()
        {
            Assert.AreEqual(16, FacilityMaps.GeneratorVersion, "16: tek oda (Ek 5; kapı D8/E8, Katar H5/H4, hedef odasında donanım pano / anten / vana, saldırı odasında kepenk ve menfez); 15: istif (jk); 14: kereste ve soğuk koridor (sa, ru); 13: döküm oluğu ve su basmış bölme (af, eeu); 12: kabin ve varil (in, me); 11: robot kol ve yürüyen yol (cn, sea); 10: simetrik geçit ve döndürülmüş oda; 9: sahadaki sızmacı; 8: aşama 14 (kişisel işler ve unvanlar); 7: aşama 13 (imza makineleri); 6: aşama 12 (Katar ve Yalpa; na ve oc planı); 5: aşama 11 (kalıcı tahta, kuşatma ve savunma); 4: aşama 10 (önlem defteri); 3: aşama 8 (kurallar)");
            FacilityMaps.ClearCache();
            // Sürüm 16 (Ek 5, 11 Aralık 2026): değerler Unity'de Core ile yakalandı. Sürüm 10–15'in alt bayrak değerleri (her bina şartı
            // aşaması kapalıyken) tek dizide, sürüm 16'nın üretimiyle. Ek5-A1c'de yeniden kilitlendi (sürüm 16 yayımlanmadı: donanım üçünden
            // eşit, Ek5-S69; saldırı odasında kepenk ve menfez, Ek5-S71 (b)); A1'in değerleri sırasıyla 0xADE0FB14, 0x383DB718, 0x5878D6AA,
            // 0x551B9941, 0x3DF6BF07, 0xAB64518B, 0xD848F1A8. Kayıt 27'de yeniden kilitlendi: her odada tam üç telsiz istasyonu.
            Assert.AreEqual(0xCC9910B1u, FacilityMaps.Digest(FacilityMaps.For(79)), "sürüm 16: bütün şartlar");
            Assert.AreEqual(0xEE06C7AFu, FacilityMaps.Digest(FacilityMaps.For(79, new FacilityRules(true, true, true, true, true, true, true, true, true, true, false))), "istif kapalı");
            Assert.AreEqual(0xAEF98AF7u, FacilityMaps.Digest(FacilityMaps.For(79, new FacilityRules(true, true, true, true, true, true, true, true, false, false, false))), "kereste ve soğuk koridor da kapalı");
            Assert.AreEqual(0xD162E31Eu, FacilityMaps.Digest(FacilityMaps.For(79, new FacilityRules(true, true, true, true, true, true, false, false, false, false, false))), "döküm oluğu ve su da kapalı");
            Assert.AreEqual(0xD334B85Bu, FacilityMaps.Digest(FacilityMaps.For(79, new FacilityRules(true, true, true, true, false, false, false, false, false, false, false))), "kabin ve varil de kapalı");
            Assert.AreEqual(0x1E4C4F97u, FacilityMaps.Digest(FacilityMaps.For(79, new FacilityRules(true, true, false, false, false, false, false, false, false, false, false))), "robot kol ve yürüyen yol da kapalı (Katar ve Yalpa açık)");
            // Bütün alt bayraklar kapalıyken plan (şartlar aşama 11'inki)
            Assert.AreEqual(0xB275A1BEu, FacilityMaps.Digest(FacilityMaps.For(79, FacilityRules.None)), "alt bayraklar kapalı");
        }

        /// <summary>Aşama 12 (K4): önbellek anahtarı tohum ve alt bayraklar; aynı tohum farklı bayrakla farklı plan nesnesi ve şart, bayraksız
        /// bölgelerin odaları aynı. Ek 5: odalar kanadın saldırı odası (".3").</summary>
        [Test]
        public void Cache_KeyedBySeedAndSubFlags()
        {
            FacilityMaps.ClearCache();
            var on = FacilityMaps.For(79);
            Assert.AreSame(on, FacilityMaps.For(79, FacilityRules.All));
            Assert.IsTrue(on.Katar && on.Yalpa);
            var off = FacilityMaps.For(79, FacilityRules.None);
            Assert.AreNotSame(on, off);
            Assert.IsFalse(off.Katar || off.Yalpa);
            Assert.AreEqual("asansor", off.Room("na_1.3").Event);
            Assert.AreEqual("yag", off.Room("oc_1.3").Event);
            var katar = FacilityMaps.For(79, new FacilityRules(true, false, true, true));
            Assert.AreEqual("katar", katar.Room("na_1.3").Event);
            Assert.AreEqual("yag", katar.Room("oc_1.3").Event);
            var again = FacilityMaps.For(79);
            Assert.AreNotSame(on, again, "son istenen plan önbellekte");
            Assert.AreEqual("katar", again.Room("na_1.3").Event);
            Assert.AreEqual("yalpa", again.Room("oc_1.3").Event);
            // §B.9: cn'nin geometrisi aynı, yalnız olay kimliği farklı; sea'de bantlar (FacilityArmWalkwayTests)
            foreach (var def in GameData.Regions.Where(d => d.Id != "na" && d.Id != "oc" && d.Id != "cn" && d.Id != "sea" && d.Id != "in" && d.Id != "me" && d.Id != "af" && d.Id != "eeu" && d.Id != "sa" && d.Id != "ru" && d.Id != "jk"))
                CollectionAssert.AreEqual(off.Region(def.Id).Select(FacilityMaps.Dump).ToList(), again.Region(def.Id).Select(FacilityMaps.Dump).ToList(), def.Id);
        }

        /// <summary>
        /// Ek 5 kabulü: tohum 1–200'de 12 bölge ve Mars istisnasız üretilir (tükenen oda istisna atar; istisnalar toplanır, tohum listesiyle
        /// raporlanır), her bölge 3 oda, kapılar sabit (D8/E8; Katar H5/H4). Deneme ortalaması, en çok deneme, yedek türe düşen odalar
        /// (bölge ve şartla) ve onların tohumları çıktıya yazılır (<see cref="FacilityMaps.AttemptsPerKind"/> ölçümü).
        /// </summary>
        [Test, Timeout(1200 * 1000)]
        public void AllRegions_Seeds1To200_GenerateWithFixedDoors()
        {
            int rooms = 0, maxAttempt = 0;
            long attempts = 0;
            var failures = new List<string>();
            var fallbacks = new Dictionary<string, List<uint>>();
            var regions = GameData.Regions.Select(d => d.Id).Concat(new[] { GameData.MarsId }).ToList();
            for (uint seed = 1; seed <= 200; seed++)
            {
                var plan = new FacilityPlan(seed);
                foreach (var id in regions)
                {
                    IReadOnlyList<FacilityRoom> list;
                    try { list = plan.Region(id); }
                    catch (InvalidOperationException e) { failures.Add($"{seed} {id}: {e.Message}"); continue; }
                    Assert.AreEqual(3, list.Count, $"{seed} {id}");
                    foreach (var r in list)
                    {
                        rooms++; attempts += r.Attempt + 1; maxAttempt = Math.Max(maxAttempt, r.Attempt + 1);
                        bool k = r.Event == "katar";
                        CollectionAssert.AreEqual(k ? new[] { (7, 3), (7, 4) } : new[] { (3, 0), (4, 0) }, Xy(r.West), $"{seed} {r.Id}: kapı kareleri");
                        Assert.AreEqual(k ? 2 : 3, r.Turn, $"{seed} {r.Id}: dönüş");
                        if (!r.KindFallback) continue;
                        string key = $"{id} {r.Event ?? "-"} → {r.MapKind}";
                        if (!fallbacks.TryGetValue(key, out var seeds)) fallbacks[key] = seeds = new List<uint>();
                        seeds.Add(seed);
                    }
                }
            }
            string fb = string.Join("; ", fallbacks.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key}: {kv.Value.Count} ({string.Join(",", kv.Value.Take(12))}{(kv.Value.Count > 12 ? ",…" : "")})"));
            string line = $"odalar: {rooms}, ortalama deneme {(double)attempts / Math.Max(1, rooms):0.00}, en çok {maxAttempt}, yedek tür {fallbacks.Values.Sum(v => v.Count)}; {fb}";
            UnityEngine.Debug.Log("[tek oda] " + line);
            TestContext.WriteLine(line);
            foreach (var f in failures) TestContext.WriteLine("TÜKENDİ " + f);
            Assert.IsEmpty(failures, string.Join("\n", failures.Take(20)));
        }

        static void Shift(Simulation s)
        {
            if (s.Board == null) { s.Step(); return; }
            var r = s.PrintShift();
            if (r.Ok) s.FileShift(s.Board.ReceiptId);
        }

        /// <summary>Bina planı S.Rng'ye dokunmaz: planın üretimi (önbellek boşken) ve vardiyalar boyunca planın okunması RNG durumunu
        /// değiştirmez (tek kipte karşılaştırılacak plansız oyun yok: plan hep üretilir).</summary>
        [Test]
        public void MainRng_Untouched([Values(5u, 79u)] uint seed)
        {
            FacilityMaps.ClearCache();
            var sim = Simulation.NewGame(seed, new Balance());
            uint before = sim.S.Rng.State;
            Assert.AreEqual(36, sim.FacilityPlan.Rooms.Count);
            Assert.AreEqual(before, sim.S.Rng.State, "plan üretimi S.Rng'yi değiştirdi");
            var twin = Simulation.NewGame(seed, new Balance());
            for (int i = 0; i < 6; i++)
            {
                Shift(sim);
                FacilityMaps.ClearCache();
                Assert.AreEqual(36, sim.FacilityPlan.Rooms.Count);
                Shift(twin);
                Assert.AreEqual(twin.S.Rng.State, sim.S.Rng.State, "vardiya " + (i + 1));
            }
            Assert.AreEqual(twin.Record.commands.Count, sim.Record.commands.Count);
        }

        // ---------- Her şart saldırı odasında ----------
        /// <summary>
        /// Belgenin sözleşmesi: her şart saldırı odasında (oyunun kuralıyla: kapı kuzeyde, Katar'da doğuda) yer bulur. Gerçek planlardan:
        /// 20 tohum, bütün şartlar açık ve kapalı (<see cref="FacilityRules"/>; kapalıda bölgelerin eski olayları), üstüne Mars kanatları.
        /// <see cref="Baskin.RegionEvents"/>'in her şartı altı harita türünün hepsinde atanan türle çıkar (yedek türe inmeden), şart istenen
        /// şarttır ve son denetimden geçer. Tablo test çıktısına yazılır. Ek5-Y5b: eskiden üreticinin test kancası (türü ve şartı zorlayan)
        /// okunurdu; kanca giriş ve ara odayla kalktı.
        /// </summary>
        [Test]
        public void EveryEvent_FindsAPlace_InTheAttackRoom()
        {
            var failures = new List<string>();
            var found = new Dictionary<(string ev, string kind), int>();
            foreach (var rules in new[] { FacilityRules.All, FacilityRules.None })
                for (uint seed = 1; seed <= 20; seed++)
                {
                    var plan = FacilityMaps.For(seed, rules);
                    var rooms = plan.Rooms.Concat(Enumerable.Range(1, 3).SelectMany(i => plan.Wing(GameData.MarsId + "_" + i))).ToList();
                    Assert.AreEqual(39, rooms.Count, "tohum " + seed);
                    foreach (var room in rooms)
                    {
                        string at = $"{room.Id}/{room.MapKind}/{seed}";
                        Assert.AreEqual((FacilityMaps.AttackIndex, RoomType.Target), (room.Index, room.Type), at);
                        Assert.AreEqual(FacilityMaps.EventFor(GameData.Region(room.Region), rules), room.Event, at + ": bölgenin şartı");
                        Assert.AreEqual(room.Event == "katar" ? 2 : 3, room.Turn, at + ": dönüş");
                        Assert.IsNull(FacilityMaps.Recheck(room), at);
                        if (room.KindFallback) failures.Add(at + ": yedek tür");
                        var key = (room.Event, room.MapKind);
                        found[key] = found.TryGetValue(key, out int n) ? n + 1 : 1;
                    }
                }
            FacilityMaps.ClearCache();
            foreach (var ev in Baskin.RegionEvents.Keys)
            {
                foreach (var kind in RaidMaps.Kinds) if (!found.ContainsKey((ev, kind))) failures.Add($"{ev}/{kind}: hiç oda yok");
                TestContext.WriteLine($"{ev,-10}: {string.Join("  ", RaidMaps.Kinds.Select(k => k + " " + (found.TryGetValue((ev, k), out int n) ? n : 0)))}");
            }
            foreach (var f in failures) TestContext.WriteLine("EKSİK " + f);
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        // ---------- Ayrılmış kareler ve kademe ----------
        /// <summary>
        /// Ayrılmış kareler odanın kendi alanlarından yeniden kurulur (ileri geçit, menfez uçları, donanımın erişim karesi, kepengin
        /// iki yanı; sürüm 16'nın saldırı odasında ileri geçit yok, menfez uçları ve kepengin iki yanı Ek5-S71 (b) ile var) ve
        /// <see cref="FacilityRoom.Reserved"/> ile aynı
        /// olmalı. Parça kuralı üreticinin son denetimindekinin (parca) yazılı karşılığıdır: o denetim gevşerse burada kırılır.
        /// </summary>
        [Test]
        public void ReservedTiles_StayFree([Range(1, 12)] int seed)
        {
            foreach (var r in FacilityMaps.For((uint)seed).Rooms)
            {
                var reserved = new HashSet<(int, int)>(r.Reserved.Select(t => (t.X, t.Y)));
                var expected = new HashSet<(int, int)>(r.Vents.Concat(r.ShutterDoors).Select(t => (t.X, t.Y)));
                if (r.DeviceAccess is Baskin.Pt da) expected.Add((da.X, da.Y));
                Assert.AreEqual(4, r.Vents.Concat(r.ShutterDoors).Select(t => (t.X, t.Y)).Distinct().Count(), r.Id + ": menfez uçları ve kepengin yanları");
                Assert.IsTrue(expected.SetEquals(reserved), $"{r.Id}: ayrılmış kareler");
                foreach (var p in r.Parts)
                {
                    if (p.Kind == "hol" || p.Kind == "turnike" || p.Kind == "turnike-acik") continue;
                    Assert.IsFalse(reserved.Contains((p.At.X, p.At.Y)), $"{r.Id}: {p.Kind} {p.At.X},{p.At.Y} ayrılmış karede");
                    if (FacilityMaps.IsPhysicalPart(p.Kind))
                        Assert.IsTrue(r.West.All(w => Man(w.X, w.Y, p.At.X, p.At.Y) >= 2), $"{r.Id}: {p.Kind} {p.At.X},{p.At.Y} girişe bitişik");
                }
            }
        }

        /// <summary>
        /// Kademe varyantı: tavanda (af) ve tüpte (sa) en çok bir parça yalnız 3. kademede; 1–2. kademenin hâli 3. kademeninkinin
        /// o parça çıkmış hâli. Öbür şartlarda iki hâl aynı başvuru (tek kurulum). Öbür bölgelerden tohum başına biri sınanır (hepsi
        /// değil: süre).
        /// </summary>
        [Test]
        public void TierVariant_LowIsSubsetOfHigh([Range(1, 30)] int seed)
        {
            // Bina şartları açıkken af oluk, sa kereste oynar: tavan ve tüp yalnız şartlar kapalı planda (ikisi de sınanır)
            var others = GameData.Regions.Where(d => d.Id != "af" && d.Id != "sa").ToList();
            var regions = new[] { "af", "sa", others[seed % others.Count].Id };
            foreach (var r in new[] { FacilityMaps.For((uint)seed), FacilityMaps.For((uint)seed, FacilityRules.None) }.SelectMany(plan => regions.SelectMany(id => plan.Region(id))))
            {
                var high = r.Parts.Where(p => p.MinTier == 3).ToList();
                if (r.Event != "tavan" && r.Event != "tup")
                {
                    Assert.AreEqual(0, high.Count, r.Id);
                    Assert.AreSame(r.Cells3, r.Cells1, r.Id);
                    Assert.AreSame(r.Ev3, r.Ev1, r.Id);
                    continue;
                }
                Assert.LessOrEqual(high.Count, 1, r.Id);
                var diff = new HashSet<(int, int)>(high.Select(p => (p.At.X, p.At.Y)));
                if (r.Event == "tavan")
                {
                    var low = r.PartsAt(1).Where(p => p.Kind == "catlak").Select(p => (p.At.X, p.At.Y)).OrderBy(t => t).ToList();
                    var cracks = new List<(int, int)>();
                    for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) if (r.Cells1[y, x].Crack) cracks.Add((x, y));
                    CollectionAssert.AreEqual(low, cracks.OrderBy(t => t).ToList(), r.Id);
                }
                else
                {
                    var low = r.PartsAt(1).Where(p => p.Kind == "tup").Select(p => (p.At.X, p.At.Y, p.Dir)).ToList();
                    CollectionAssert.AreEqual(low, r.Ev1.Fuses.Select(f => (f.X, f.Y, f.Dir)).ToList(), r.Id);
                    var tubes = new List<(int, int)>();
                    for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) if (r.Cells1[y, x].O?.K == "tup") tubes.Add((x, y));
                    CollectionAssert.AreEquivalent(low.Select(t => (t.X, t.Y)).ToList(), tubes, r.Id);
                }
                // Hücre hücre: fark karesi dışında aynı; fark karesinde düşük kademede o parça yok
                for (int y = 0; y < Baskin.N; y++)
                    for (int x = 0; x < Baskin.N; x++)
                    {
                        Baskin.Cell lo = r.Cells1[y, x], hi = r.Cells3[y, x];
                        if (!diff.Contains((x, y))) { Assert.IsTrue(SameCell(lo, hi), $"{r.Id} {x},{y}"); continue; }
                        if (r.Event == "tavan") Assert.IsTrue(hi.Crack && !lo.Crack && lo.T == hi.T && lo.O?.K == hi.O?.K, $"{r.Id} fark {x},{y}");
                        else Assert.IsTrue(hi.O?.K == "tup" && lo.O?.K != "tup" && lo.T == hi.T, $"{r.Id} fark {x},{y}");
                    }
            }
        }

        // ---------- Donanım (Ek5-S9 (a)) ----------
        /// <summary>
        /// Donanım kuralı (sürüm 16, Ek5-S69): her kanadın saldırı odasının donanımı <see cref="FacilityMaps.Devices"/>'tan (pano, anten,
        /// vana) kanat başına tek çekimle, eşit olasılıkla gelir. Tohum 1–100'ün 36 odasında (3600 oda) her donanımın payı 1/3'e yakın
        /// (0,30–0,37; 3600 örnekte bir standart sapma ≈ 0,008); vana da gelir (sürüm 16'nın ilk hâlinde hiç gelmiyordu).
        /// </summary>
        [Test]
        public void Devices_TargetRoomDrawsOneOfThree_Equally()
        {
            CollectionAssert.AreEqual(new[] { "pano", "anten", "vana" }, FacilityMaps.Devices);
            var seen = new Dictionary<string, int> { ["pano"] = 0, ["anten"] = 0, ["vana"] = 0 };
            int rooms = 0;
            for (int seed = 1; seed <= 100; seed++)
                foreach (var r in FacilityMaps.For((uint)seed).Rooms)
                {
                    Assert.IsTrue(seen.ContainsKey(r.Device ?? ""), $"{seed} {r.Id}: {r.Device}");
                    seen[r.Device]++;
                    rooms++;
                }
            TestContext.WriteLine(string.Join(", ", seen.Select(kv => $"{kv.Key} {kv.Value}")) + $" / {rooms}");
            Assert.AreEqual(3600, rooms);
            foreach (var kv in seen)
            {
                double share = kv.Value / (double)rooms;
                Assert.IsTrue(share >= 0.30 && share <= 0.37, $"{kv.Key}: {kv.Value}/{rooms} = {share:F3}");
            }
        }

        /// <summary>
        /// Donanımın yeri (sürüm 16): hedef dolaptan ayrı kare (odak hedef dolap kalır), boş zeminde nesne olarak üç hâlde de yerinde;
        /// kanonik x ≥ 2 (girişin önü boş), hedefin 3×3'ünün ve kasa odasının dışında; geçilebilir komşusu var, tekse erişim karesi
        /// (<see cref="FacilityRoom.DeviceAccess"/>, ayrılmış; kepenkten sonra kurulur); canı dengeden (<see cref="FacilityMaps.Setup"/>:
        /// pano, anten, vana); dökümde tek harf.
        /// </summary>
        [Test]
        public void AttackRoom_DevicePlacement([Range(1, 12)] int seed)
        {
            var b = new Balance();
            foreach (var r in FacilityMaps.For((uint)seed).Rooms)
            {
                Assert.IsNotNull(r.DeviceAt, r.Id);
                Assert.IsNotNull(r.TargetAt, r.Id);
                var dv = r.DeviceAt.Value;
                var tg = r.TargetAt.Value;
                Assert.AreEqual((tg.X, tg.Y), (r.Focus.X, r.Focus.Y), r.Id + ": odak hedef dolap");
                foreach (var (name, cells) in new[] { ("base", r.BaseCells), ("k1", r.Cells1), ("k3", r.Cells3) })
                    if (cells != null) Assert.AreEqual(r.Device, cells[dv.Y, dv.X].O?.K, $"{r.Id} {name}: donanım yerinde");
                Assert.GreaterOrEqual(r.ToCanon(dv).X, 2, r.Id + ": girişin önünde");
                Assert.GreaterOrEqual(Math.Max(Math.Abs(dv.X - tg.X), Math.Abs(dv.Y - tg.Y)), 2, r.Id + ": hedefin 3×3'ünde");
                Assert.IsFalse(r.Inner.Contains(dv.Y * Baskin.N + dv.X), r.Id + ": kasa odasında");
                Assert.IsFalse(r.West.Any(w => w.X == dv.X && w.Y == dv.Y), r.Id + ": kapı karesinde");
                var open = Baskin.Dirs.Select(d => new Baskin.Pt(dv.X + d[0], dv.Y + d[1]))
                    .Where(t => In(t.X, t.Y) && r.BaseCells[t.Y, t.X].T != "wall" && r.BaseCells[t.Y, t.X].O == null).ToList();
                Assert.IsNotEmpty(open, r.Id + ": donanımın geçilebilir komşusu yok");
                if (open.Count == 1)
                {
                    Assert.IsNotNull(r.DeviceAccess, r.Id + ": tek komşu erişim karesi");
                    Assert.AreEqual((open[0].X, open[0].Y), (r.DeviceAccess.Value.X, r.DeviceAccess.Value.Y), r.Id);
                    Assert.IsTrue(r.Reserved.Any(t => t.X == open[0].X && t.Y == open[0].Y), r.Id + ": erişim karesi ayrılmış");
                }
                else Assert.IsNull(r.DeviceAccess, r.Id);
                int hp = r.Device == "pano" ? b.facilityPanelHp : r.Device == "anten" ? b.facilityAntennaHp : b.facilityValveHp;
                Assert.Greater(hp, 0, r.Id);
                Assert.AreEqual(hp, FacilityMaps.Setup(b, r, 0).DeviceHp, r.Id + ": can dengeden");
                Assert.AreEqual(1, Count(r.Rows, 'P') + Count(r.Rows, 'R') + Count(r.Rows, 'V'), r.Id);
                Assert.AreEqual(r.Device == "pano" ? 'P' : r.Device == "anten" ? 'R' : 'V', r.Rows[dv.Y][dv.X], r.Id);
            }
        }

        [Test]
        public void Plan_HasNoRobots([Values(1u, 79u)] uint seed)
        {
            foreach (var r in FacilityMaps.For(seed).Rooms)
            {
                Assert.AreEqual(Baskin.N, r.Rows.Count, r.Id);
                Assert.AreEqual(Baskin.N, r.DraftRows.Length, r.Id);
                foreach (var row in r.Rows) Assert.IsTrue(row.Length == Baskin.N && row.All(ch => Dict.IndexOf(ch) >= 0), r.Id + ": " + row);
                // Taslakta menfez ve kepenk yok (serpiştirmeden sonra konur)
                foreach (var row in r.DraftRows) Assert.IsTrue(row.Length == Baskin.N && row.All(ch => Dict.IndexOf(ch) >= 0 && ch != 'o' && ch != '='), r.Id + ": " + row);
                foreach (var robot in new[] { 'd', 'm', 'Y' })
                {
                    Assert.AreEqual(0, Count(r.Rows, robot), r.Id);
                    Assert.AreEqual(0, Count(r.DraftRows, robot), r.Id);
                }
            }
        }

        // ---------- Yapı ----------
        /// <summary>
        /// Yapı kuralları <see cref="FacilityRoom.Rows"/> üzerinden, kanonik düzende (giriş batıda), testin kendi BFS'iyle (yürünür: '.',
        /// '~', 'E', 'o'; kepenk açıkken '=' de): saldırı odasının girişi kanonik (0,3)(0,4), ileri geçit yok (sürüm 16'da G ve A planda
        /// yok); tek hedef dolap ve tek donanım, ikisine de girişten yol var. Ek5-S71 (b), A odasının kuralları hedefin erişimiyle: tek
        /// ağır kepenk, kanonik x 1–6; karşılıklı iki yanı girişe bağlı; açılınca girişten hedef dolabın en yakın komşusuna yol en az
        /// <see cref="FacilityMaps.ShutterSaving"/> kısalır; bölme kepenginde (Ek5-V63) açıkken en çok türün yol sınırı
        /// (<see cref="RaidMaps.PathRange"/>), kapalıyken en çok sınır + (<see cref="FacilityMaps.GateClosedMaxSteps"/> −
        /// <see cref="FacilityMaps.GateMaxSteps"/>). Tam iki menfez ucu: batı ucu x ≤ 3 ve girişten en az 2 kare, öbürü x ≥ 4 ve hedefe ya da
        /// donanıma en çok 2 kare; uçlar arası yürüyüş (kepenk kapalı) en az <see cref="FacilityMaps.VentMinWalk"/>.
        /// </summary>
        [Test]
        public void Structure_FollowsTheRules([Range(1, 12)] int seed)
        {
            var plan = FacilityMaps.For((uint)seed);
            int partitions = 0, rooms = 0;
            foreach (var r in plan.Rooms.Concat(plan.Region(GameData.MarsId)))
            {
                rooms++;
                var rows = Enumerable.Range(0, Baskin.N).Select(y => new string(Enumerable.Range(0, Baskin.N)
                    .Select(x => { var a = r.FromCanon(new Baskin.Pt(x, y)); return r.Rows[a.Y][a.X]; }).ToArray())).ToList();
                bool Closed(char ch) => ".~Eo".IndexOf(ch) >= 0;
                bool Open(char ch) => Closed(ch) || ch == '=';
                var E = Tiles(rows, ch => ch == 'E');
                var focus = Tiles(rows, ch => ch == 'C').Single();
                var device = Tiles(rows, ch => "PRV".IndexOf(ch) >= 0).Single();
                var dist = Bfs(rows, E, Closed);
                var open = Bfs(rows, E, Open);
                CollectionAssert.AreEqual(new[] { (0, 3), (0, 4) }, E.ToArray(), r.Id + ": kanonik giriş");
                Assert.IsTrue(Baskin.Dirs.Any(d => In(focus.x + d[0], focus.y + d[1]) && dist[focus.y + d[1], focus.x + d[0]] >= 0), r.Id + ": hedefe yol yok");
                Assert.IsTrue(Baskin.Dirs.Any(d => In(device.x + d[0], device.y + d[1]) && dist[device.y + d[1], device.x + d[0]] >= 0), r.Id + ": donanıma yol yok");
                // Ağır kepenk: hedefin erişimine yolu kısaltır
                var shutters = Tiles(rows, ch => ch == '=');
                Assert.AreEqual(1, shutters.Count, r.Id + ": kepenk");
                var sh = shutters[0];
                Assert.AreEqual((sh.x, sh.y), (r.ToCanon(r.Shutter.Value).X, r.ToCanon(r.Shutter.Value).Y), r.Id);
                Assert.IsTrue(sh.x >= 1 && sh.x <= 6, r.Id + ": kepenk x " + sh.x);
                Assert.IsTrue(r.ShutterDoors.Select(r.ToCanon).All(t => Man(t.X, t.Y, sh.x, sh.y) == 1 && dist[t.Y, t.X] >= 0), r.Id + ": kepengin yanları");
                var goals = Baskin.Dirs.Select(d => (x: focus.x + d[0], y: focus.y + d[1])).Where(t => In(t.x, t.y)).ToList();
                int closedPath = goals.Select(t => dist[t.y, t.x]).Where(v => v >= 0).Min();
                int openPath = goals.Select(t => open[t.y, t.x]).Where(v => v >= 0).Min();
                Assert.GreaterOrEqual(closedPath - openPath, FacilityMaps.ShutterSaving, $"{r.Id}: kepenk kazancı {closedPath} → {openPath}");
                if (r.ShutterPartition)
                {
                    partitions++;
                    int max = RaidMaps.PathRange(r.MapKind).Max;
                    Assert.LessOrEqual(openPath, max, r.Id + ": bölme kepengi açıkken yol");
                    Assert.LessOrEqual(closedPath, max + FacilityMaps.GateClosedMaxSteps - FacilityMaps.GateMaxSteps, r.Id + ": bölme kepengi kapalıyken yol");
                }
                // Menfez çifti
                var vents = Tiles(rows, ch => ch == 'o');
                Assert.AreEqual(2, vents.Count, r.Id + ": menfez");
                var westEnd = vents.Where(v => v.x <= 3).ToList();
                var farEnd = vents.Where(v => v.x >= 4).ToList();
                Assert.IsTrue(westEnd.Count == 1 && farEnd.Count == 1, r.Id + ": menfez uçları");
                var we = westEnd[0];
                var fe = farEnd[0];
                Assert.IsTrue(E.All(e => Man(e.x, e.y, we.x, we.y) >= 2), r.Id + ": batı menfezi girişe yakın");
                Assert.IsTrue(Man(focus.x, focus.y, fe.x, fe.y) <= 2 || Man(device.x, device.y, fe.x, fe.y) <= 2, r.Id + ": ileri menfez uzak");
                Assert.GreaterOrEqual(Bfs(rows, westEnd, Closed)[fe.y, fe.x], FacilityMaps.VentMinWalk, r.Id + ": menfez yürüyüşü");
                CollectionAssert.AreEquivalent(new[] { we, fe }, r.Vents.Select(r.ToCanon).Select(t => (t.X, t.Y)).ToArray(), r.Id);
            }
            TestContext.WriteLine($"tohum {seed}: {rooms} oda, bölme kepengi {partitions}");
        }

        /// <summary>
        /// Bölge özellikleri planda (geliştirici kararı): duvar ve kablo ekleyen/yıkan özellikler (dar, sebeke, acik) ve nesne ekleyenler
        /// (sogutma, kalabalik, fabrika) saldırı odasında (sürüm 16'da kanadın tek odası, hedef odası). Fark serpiştirme öncesi taslağa göre
        /// ölçülür. Bölme kepengi (zeminden kurulan kepenk ve yola dik iki duvarı; Ek5-S71 (b) ile saldırı odasında da) özellik sayılmaz.
        /// </summary>
        [Test]
        public void RegionTraits_LiveInThePlan()
        {
            var deltas = new Dictionary<string, int>();
            for (uint seed = 1; seed <= 5; seed++)
            {
                var plan = FacilityMaps.For(seed);
                foreach (var id in new[] { "eeu", "jk", "ru", "in", "sea", "af" })
                    foreach (var r in plan.Region(id))
                    {
                        string trait = GameData.Region(id).Trait;
                        int walls = Count(r.Rows, '#') + Count(r.Rows, '=') - Count(r.DraftRows, '#') - PartitionWalls(r);
                        int cables = Count(r.Rows, '~') - Count(r.DraftRows, '~');
                        int cool = Count(r.Rows, 'K') - Count(r.DraftRows, 'K');
                        int civ = Count(r.Rows, 'S') - Count(r.DraftRows, 'S');
                        int spawner = Count(r.Rows, 'U') - Count(r.DraftRows, 'U');
                        int delta = trait == "dar" || trait == "acik" ? walls : trait == "sebeke" ? cables : trait == "sogutma" ? cool : trait == "kalabalik" ? civ : spawner;
                        deltas[id] = Math.Max(deltas.TryGetValue(id, out int m) ? m : int.MinValue, Math.Abs(delta));
                        switch (trait)
                        {
                            case "dar": Assert.IsTrue(walls >= 0 && walls <= 3, $"{r.Id}: dar {walls}"); break;
                            case "acik":
                                Assert.IsTrue(walls <= 0 && walls >= -3, $"{r.Id}: acik {walls}");
                                var sh = r.Shutter.Value;
                                Assert.AreEqual('=', r.Rows[sh.Y][sh.X], r.Id + ": kepenk yerinde değil");
                                Assert.IsTrue(r.BaseCells[sh.Y, sh.X].T == "wall" && r.BaseCells[sh.Y, sh.X].Shutter, r.Id);
                                break;
                            case "sebeke":
                                Assert.IsTrue(cables >= 0 && cables <= 3, $"{r.Id}: sebeke {cables}");
                                foreach (var t in r.Vents.Concat(r.West)) Assert.AreEqual("floor", r.BaseCells[t.Y, t.X].T, $"{r.Id}: {t.X},{t.Y} kablo");
                                break;
                            case "sogutma": Assert.IsTrue(cool >= 0 && cool <= 2, $"{r.Id}: sogutma {cool}"); break;
                            case "kalabalik": Assert.AreEqual(3, Count(r.Rows, 'S'), r.Id + ": her odada üç istasyon"); break;
                            case "fabrika": Assert.IsTrue(spawner >= 0 && spawner <= 1, $"{r.Id}: fabrika {spawner}"); break;
                        }
                        // Duvar/kablo ekleyen özellik nesneye dokunmaz
                        if (trait == "dar" || trait == "acik" || trait == "sebeke") Assert.IsTrue(cool == 0 && civ == 0 && spawner == 0, r.Id);
                    }
            }
            foreach (var kv in deltas.OrderBy(k => k.Key, StringComparer.Ordinal)) TestContext.WriteLine($"{kv.Key}: en büyük fark {kv.Value}");
            // Her özellik en az bir odada işler
            foreach (var id in new[] { "eeu", "jk", "af", "ru", "sea" }) Assert.Greater(deltas[id], 0, id);
        }

        /// <summary>Bölme kepenginin (<see cref="FacilityRoom.ShutterPartition"/>) taslakta duvar olmayıp dökümde duvar ya da kepenk olan
        /// kareleri: kepenk ve yola dik iki komşusu (sürüm 15'in A odası yardımcısı; Ek5-S71 (b) ile saldırı odasında). Bölme yoksa 0.</summary>
        static int PartitionWalls(FacilityRoom r)
        {
            if (!r.ShutterPartition || !(r.Shutter is Baskin.Pt sh)) return 0;
            var a = r.ShutterDoors[0];
            int dx = Math.Sign(sh.X - a.X), dy = Math.Sign(sh.Y - a.Y);
            int n = r.DraftRows[sh.Y][sh.X] != '#' ? 1 : 0;
            foreach (var (x, y) in new[] { (sh.X + dy, sh.Y + dx), (sh.X - dy, sh.Y - dx) })
                if (In(x, y) && r.DraftRows[y][x] != '#' && r.Rows[y][x] == '#') n++;
            return n;
        }

        // ---------- Hız ve ölçüm ----------
        /// <summary>
        /// 5 tohumda 36 oda, tohum başına ortalama 1500 ms'den az (eşik sürüm 15'in 108 odası için konmuştu; Unity dışında Mono ile o
        /// zaman ~200 ms/tohum iyileştirmeli, ~325 ms/tohum Debug ölçülmüştü). Süre, ortalama deneme, yedek tür sayısı ve ret dağılımı yazılır.
        /// </summary>
        [Test]
        public void Generation_IsFastEnough()
        {
            var whys = new Dictionary<string, int>();
            FacilityMaps.RejectHook = (id, kind, why) => whys[why] = (whys.TryGetValue(why, out int n) ? n : 0) + 1;
            try
            {
                long total = 0;
                int rooms = 0, attempts = 0, fallback = 0;
                for (uint seed = 1; seed <= 5; seed++)
                {
                    FacilityMaps.ClearCache();
                    var sw = Stopwatch.StartNew();
                    var all = FacilityMaps.For(seed).Rooms;
                    sw.Stop();
                    total += sw.ElapsedMilliseconds;
                    rooms += all.Count;
                    attempts += all.Sum(r => r.Attempt + 1);
                    fallback += all.Count(r => r.KindFallback);
                }
                double avg = total / 5.0;
                TestContext.WriteLine($"Ortalama {avg:F0} ms/tohum; ortalama deneme {attempts / (double)rooms:F2}; yedek tür {fallback}/{rooms}");
                TestContext.WriteLine("Ret: " + string.Join(", ", whys.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}")));
                Assert.Less(avg, 1500.0);
            }
            finally { FacilityMaps.RejectHook = null; FacilityMaps.ClearCache(); }
        }

        /// <summary>
        /// Ölçüm (iddiasız, elle çalıştırılır): 200 tohumda (1000–1199) tür × şart başına ortalama deneme, ret dağılımı, yedek tür oranı
        /// ve tükenen tohumlar (Mars dahil).
        /// </summary>
        [Test, Explicit, Timeout(3600 * 1000)]
        public void Measure_Attempts_200Seeds()
        {
            var whys = new Dictionary<string, int>();
            FacilityMaps.RejectHook = (id, kind, why) => whys[why] = (whys.TryGetValue(why, out int n) ? n : 0) + 1;
            try
            {
                var cells = new Dictionary<string, List<int>>();
                int rooms = 0, fallback = 0, exhausted = 0;
                var regions = GameData.Regions.Select(d => d.Id).Concat(new[] { GameData.MarsId }).ToList();
                for (uint seed = 1000; seed < 1200; seed++)
                {
                    FacilityMaps.ClearCache();
                    var plan = FacilityMaps.For(seed);
                    foreach (var id in regions)
                    {
                        IReadOnlyList<FacilityRoom> list;
                        try { list = plan.Region(id); }
                        catch (InvalidOperationException e) { exhausted++; TestContext.WriteLine($"tohum {seed} {id}: {e.Message}"); continue; }
                        foreach (var r in list)
                        {
                            rooms++;
                            if (r.KindFallback) fallback++;
                            string key = $"{r.MapKind} {r.Event ?? "-"}";
                            if (!cells.TryGetValue(key, out var l)) cells[key] = l = new List<int>();
                            l.Add(r.Attempt + 1);
                        }
                    }
                }
                TestContext.WriteLine($"Tükenen bölge {exhausted}; yedek tür {fallback}/{rooms}");
                TestContext.WriteLine("Ret: " + string.Join(", ", whys.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}")));
                foreach (var kv in cells.OrderBy(k => k.Key, StringComparer.Ordinal))
                    TestContext.WriteLine($"{kv.Key}: {kv.Value.Count} oda, ortalama deneme {kv.Value.Average():F1}, en çok {kv.Value.Max()}");
            }
            finally { FacilityMaps.RejectHook = null; FacilityMaps.ClearCache(); }
        }

        [Test]
        public void RegionHashes_AreDistinct()
        {
            CollectionAssert.AllItemsAreUnique(GameData.Regions.Select(r => FacilityMaps.Fnv1a32(r.Id)).ToList());
            Assert.AreEqual(12, GameData.Regions.Length);
        }
    }
}
