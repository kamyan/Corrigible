using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using Corrigible.Game.Raid;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Bina kitleri (BASKIN-MEKANLARI Katman 3–4, Aşama A) ve okunurluk kapısı. Motifi çizilen her kit kütüphanede ve harekât
    /// baskınında (MapSeed ≠ 0) kendi bölgesine verilir; MapSeed 0 (eğitim, örnek baskın, testler) ve kiti olmayan bölge
    /// varsayılan kiti alır. Renk kapısı (Ek5-G3b): on iki bölge kitinin görünen yüzeyleri Rev9 kapısından geçer (RaidKitGate.Rev9Surfaces;
    /// PROMPT_rev6_ek5.md §4.2, eşikler kits.gate.rev9: L* 27–56, kanal tabanı ≤ 30, C* ≤ 30, zemine ΔE00 ≥ 27, ayrılmış renklere ≥ 13, TESSEL'de
    /// ahşaba ≥ 13); kalan yüzey yalnız açık soruyla durur (RaidKitGateRev9Tests.OpenQuestions). Rev3 yüzleri (renk = doku ortalaması ×
    /// _BaseColor, CIEDE2000 ΔE00) eski ölçütle: üst L* 58–74, yan L* ≥ 40, kanal ve kuyu L* ≤ 30, C* ≤ 22, URP Lit, mat, ışımasız; duvar karosu
    /// en çok 3 renderer; duvar deseni ΔL* ≤ 15 yalnız Kit_default'ta (Rev3 yüzleri yalnız onda çizilir); ahşap ve ayrılmış renk uzaklığı bilgi
    /// (Kit_default eski ölçütle bilgi, Ek5-S38; bekleyen kit listesi rev6Pending kalktı). On iki bölgenin hepsinin kiti var; Batı Avrupa
    /// kiti varsayılana en yakın kittir (eğitim ile weu_2 aynı binada geçer); su (Güneydoğu Asya kanalı) mavi değildir. Gedik molozu (Katman 5; Ek5-G5): her bölge kitinin molozu tesisin tasarım molozudur (GLB varyantı,
    /// çarpıştırıcısız, kırmızısız); varsayılan kit bugünkü kırık dolap enkazına düşer.
    /// </summary>
    public class RaidRoomKitTests
    {
        /// <summary>Her bölgenin kendi kiti olmalı (kitsiz bölge varsayılan kite düşerdi).</summary>
        static readonly bool EveryRegionNeedsAKit = true;

        static RaidPieceLibrary Lib => AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(RaidKitTextureBaker.LibraryPath);
        static string[] RegionIds => GameData.Regions.Select(r => r.Id).ToArray();

        /// <summary>Varsayılan kit ve kütüphanedeki bütün kitler.</summary>
        static IEnumerable<RaidRoomKit> AllKits()
        {
            var lib = Lib;
            yield return lib.defaultKit;
            foreach (var k in lib.kits ?? new RaidRoomKit[0]) if (k != null) yield return k;
        }

        static RaidRoomKit Linked(string id) => (Lib.kits ?? new RaidRoomKit[0]).FirstOrDefault(k => k != null && k.id == id);

        static Dictionary<string, List<RaidKitGate.Rev9Surface>> rev9;

        /// <summary>Rev9 kapısının yüzeyleri: on iki bölge kiti ve ortak parçalar (<see cref="RaidKitGate.Rev9Common"/>); sınıf başına bir kez ölçülür.</summary>
        static Dictionary<string, List<RaidKitGate.Rev9Surface>> Rev9Measured
        {
            get
            {
                if (rev9 != null) return rev9;
                RaidKitGate.ReloadGate();
                var lib = Lib;
                var all = (lib.kits ?? new RaidRoomKit[0]).Where(k => k != null).ToDictionary(k => k.id, k => RaidKitGate.Rev9Surfaces(k, lib));
                all[RaidKitGate.Rev9Common] = RaidKitGate.Rev9CommonSurfaces(lib);
                return rev9 = all;
            }
        }

        [OneTimeTearDown]
        public void ForgetRev9() => rev9 = null;

        static string Rev9Line(RaidKitGate.Rev9Surface s, IEnumerable<string> why) =>
            $"{s.Kit} {string.Join("+", s.Parts)} {s.Material.name} ({s.Name}): {string.Join("; ", why)}";

        // ------------------------------------------------------------------ seçim

        [Test]
        public void ListedKits_AreLinkedAndChosenForTheirRegionInCampaignRaids()
        {
            var lib = Lib;
            var ids = RaidKitTextureBaker.KitIds;
            Assert.AreEqual(12, RegionIds.Length, "on iki bölge");
            CollectionAssert.AreEquivalent(RegionIds, ids, "her bölgenin motifi çizilir; motifi olan her kit bir bölgenin");
            CollectionAssert.AreEqual(ids, lib.kits.Select(k => k.id).ToArray(), "kütüphanede motif tablosunun sırasıyla, eksiksiz");
            foreach (var id in ids)
            {
                CollectionAssert.Contains(RegionIds, id, "kit kimliği bir bölge kimliği");
                var kit = Linked(id);
                Assert.IsNotNull(kit, id + ": kit kütüphaneye bağlı (kapıdan geçti)");
                Assert.AreEqual(RaidKitTextureBaker.KitPath(id), AssetDatabase.GetAssetPath(kit));
                // Ek 4 · E5 B4: komşu duvarlar yalnız tasarımın köprü GLB'si (<YZ>/kopru) olan kitte köprüyle birleşir (VERITY, WAYPOINT,
                // EDDY, TESSEL); öteki kitlerin duvarı kare kare çizilir (HEADWATER'ın yan yana çifti istif modeliyle; Ek4-V161, S45)
                Assert.AreEqual(kit.bridgeModel != null && kit.bridgeModel.mesh != null, kit.bridges, id + ": köprü, kitin köprü modeli varsa");
                foreach (uint seed in new uint[] { 1, 4284, 20261102, uint.MaxValue })
                    Assert.AreSame(kit, lib.KitFor(id, seed), $"{id}: harekât baskını (MapSeed {seed}) bölgenin kiti");
                Assert.AreSame(kit, lib.KitById(id), id + ": editörün kitOverride'ı");
            }
            Assert.AreEqual(lib.kits.Length, lib.kits.Where(k => k != null).Select(k => k.id).Distinct().Count(), "her kimlik bir kez");
            CollectionAssert.AreEquivalent(new[] { "weu", "na", "sea", "jk" }, lib.kits.Where(k => k.bridges).Select(k => k.id).ToArray(), "köprülü kitler");
            // Ek5-I5a (Ek5-S182): tasarımın aBridge'i yönü okumaz; TESSEL, WAYPOINT ve VERITY'nin kuzey köprüsü döner
            CollectionAssert.AreEqual(new[] { "sea" }, lib.kits.Append(lib.defaultKit).Where(k => k.bridgeKeepsYaw).Select(k => k.id).ToArray(), "kuzey köprüsü dönmeyen kit yalnız EDDY");
        }

        [Test]
        public void MapSeedZeroAndUnknownRegions_GetTheDefaultKit()
        {
            var lib = Lib;
            foreach (var region in RegionIds)
                Assert.AreSame(lib.defaultKit, lib.KitFor(region, 0), region + ": MapSeed 0 (eğitim, örnek baskın, yakalama seti, testler)");
            foreach (var region in new[] { null, "", "yok", "default", "WEU" })
                Assert.AreSame(lib.defaultKit, lib.KitFor(region, 4284), "bilinmeyen bölge: " + (region ?? "null"));
        }

        /// <summary>Harekât baskınında (MapSeed ≠ 0) hiçbir bölge varsayılan kite düşmez.</summary>
        [Test]
        public void EveryRegion_HasItsOwnKitInCampaignRaids()
        {
            var lib = Lib;
            var missing = RegionIds.Where(r => lib.KitFor(r, 4284) == lib.defaultKit).ToList();
            var line = missing.Count == 0 ? "her bölgenin kiti var" : "kiti olmayan bölgeler (varsayılan kitle çizilir): " + string.Join(", ", missing);
            TestContext.WriteLine(line);
            Debug.Log("[Kit] " + line);
            if (EveryRegionNeedsAKit) Assert.IsEmpty(missing, line);
            // Motifi çizilen bir kit raporda kitsiz görünmemeli
            CollectionAssert.IsEmpty(missing.Intersect(RaidKitTextureBaker.KitIds), "motifi olan kit kütüphanede olmalı");
        }

        [Test]
        public void EveryKit_HasWallColumnChannelAndWellMaterials()
        {
            foreach (var kit in AllKits())
            {
                var slots = new (string name, Material m)[]
                {
                    ("wallTop", kit.wallTop), ("wallWest", kit.wallWest), ("wallSouth", kit.wallSouth), ("columnWest", kit.columnWest),
                    ("columnSouth", kit.columnSouth), ("channelFloor", kit.channelFloor), ("wellFloor", kit.wellFloor),
                };
                foreach (var (name, m) in slots) Assert.IsNotNull(m, kit.id + " " + name);
            }
            foreach (var id in RaidKitTextureBaker.KitIds)
            {
                var kit = Linked(id);
                Assert.IsNotNull(kit, id);
                foreach (var (m, sheet) in new[] { (kit.wallTop, RaidKitTextureBaker.Sheet.Top), (kit.wallWest, RaidKitTextureBaker.Sheet.Side),
                             (kit.wallSouth, RaidKitTextureBaker.Sheet.Side), (kit.columnWest, RaidKitTextureBaker.Sheet.Column),
                             (kit.columnSouth, RaidKitTextureBaker.Sheet.Column), (kit.channelFloor, RaidKitTextureBaker.Sheet.Channel),
                             (kit.wellFloor, RaidKitTextureBaker.Sheet.Well) })
                {
                    Assert.AreEqual(RaidKitTextureBaker.TexturePath(id, sheet), AssetDatabase.GetAssetPath(m.GetTexture("_BaseMap")), m.name + " dokusu");
                    StringAssert.StartsWith(RaidKitTextureBaker.OutRoot + "/" + id + "/", AssetDatabase.GetAssetPath(m), m.name + " kitin klasöründe");
                }
                // Batı yüzü dokunun kendisi; güney yüzü aynı dokunun parlaklık tonu (gri, batıdan koyu)
                Assert.AreEqual(Color.white, kit.wallWest.GetColor("_BaseColor"));
                var tint = kit.wallSouth.GetColor("_BaseColor");
                Assert.Less(tint.maxColorComponent, 1, "güney yüzü batıdan koyu");
                Assert.Less(tint.maxColorComponent - Mathf.Min(tint.r, tint.g, tint.b), 0.06f, "güney tonu yaklaşık gri");
            }
        }

        // ------------------------------------------------------------------ renk kapısı

        [Test]
        public void Lab_MatchesReferenceValues()
        {
            void Near(Vector3 expected, Color c)
            {
                var lab = RaidKitGate.Lab(c);
                Assert.AreEqual(expected.x, lab.x, 0.02f, "L*"); Assert.AreEqual(expected.y, lab.y, 0.02f, "a*"); Assert.AreEqual(expected.z, lab.z, 0.02f, "b*");
            }
            Near(new Vector3(100, 0, 0), Color.white);
            Near(Vector3.zero, Color.black);
            Near(new Vector3(53.585f, 0, 0), new Color32(128, 128, 128, 255));
            Near(new Vector3(70.498f, 6.239f, 27.938f), RaidKitGate.Hex("C9A77A"));
            Near(new Vector3(33.257f, 11.315f, -40.126f), RaidKitGate.Hex("2C4C8E"));
            // Kapı ΔE00 kullanır (S23); CIE76 yalnız bilgi olarak kalır (eski değerler)
            Assert.AreEqual(2.848f, RaidKitGate.DeltaE00(RaidKitGate.Hex("C9A77A"), RaidKitGate.Hex("C9A36B")), 0.01f, "CIEDE2000");
            Assert.AreEqual(52.121f, RaidKitGate.DeltaE00(RaidKitGate.Hex("9A1E14"), RaidKitGate.Hex("24592E")), 0.01f, "CIEDE2000");
            Assert.AreEqual(6.501f, RaidKitGate.DeltaE76(RaidKitGate.Hex("C9A77A"), RaidKitGate.Hex("C9A36B")), 0.01f, "CIE76");
            Assert.AreEqual(79.798f, RaidKitGate.DeltaE76(RaidKitGate.Hex("9A1E14"), RaidKitGate.Hex("24592E")), 0.01f, "CIE76");
        }

        /// <summary>
        /// Kapının ayarları tokendan (Ek5-G3b). Rev9 (on iki bölge kiti; PROMPT_rev6_ek5.md §4.2): raid_tokens.json › kits.gate.rev9, yedeksiz,
        /// RaidTheme'de aynı değerler (L* 27–56, kanal tabanı ≤ 30, C* ≤ 30, zemin #DADCD7 ≥ 27, on altı ayrılmış renk ≥ 13, ahşap yalnız TESSEL ≥ 13).
        /// Eski ölçüt (Kit_default, bilgi; Ek5-S38) kits.gate'ten (D4): ahşap referansı kits.gate.wood (#B58A57), ayrılmış renkler
        /// kits.gate.reserved (PROMPT §3: #1A4789, #3D7BE0, kırmızılar, #854005, #F5D646, şart işaret renkleri), eşikler; bekleyen kit listesi
        /// (rev6Pending) okunmaz.
        /// </summary>
        [Test]
        public void GateSettings_ComeFromKitsGateTokens()
        {
            RaidKitGate.ReloadGate();
            var rev9 = RaidKitGate.Rev9;
            Assert.IsTrue(rev9.FromTokens, rev9.Source);
            CollectionAssert.IsEmpty(rev9.MissingKeys, "kits.gate.rev9'da eksik anahtar");
            var theme = RaidTheme.Active;
            foreach (var (key, value, read) in new[] { ("lMin", 27f, rev9.LMin), ("lMax", 56f, rev9.LMax), ("chromaMax", 30f, rev9.ChromaMax),
                         ("channelLMax", 30f, rev9.ChannelLMax), ("floorMinDE00", 27f, rev9.FloorMinDE00), ("reservedMinDE00", 13f, rev9.ReservedMinDE00),
                         ("woodMinDE00", 13f, rev9.WoodMinDE00) })
            {
                Assert.AreEqual(value, read, "kits.gate.rev9." + key);
                Assert.AreEqual(value, theme.Number("kits.gate.rev9." + key), 1e-5f, "RaidTheme › kits.gate.rev9." + key + " (Tokenları içe aktar)");
            }
            Assert.AreEqual("#DADCD7", ColorDE00.Hex(rev9.Floor.Value));
            Assert.Less(RaidKitGate.DeltaE00(theme.Get("kits.gate.rev9.floor"), rev9.Floor.Value), 0.5f, "RaidTheme › kits.gate.rev9.floor");
            Assert.AreEqual(16, rev9.Reserved.Length, "on altı ayrılmış renk");
            foreach (var (name, color) in rev9.Reserved)
                Assert.Less(RaidKitGate.DeltaE00(theme.Get("kits.gate.rev9.reserved." + name), color), 0.5f, "RaidTheme › kits.gate.rev9.reserved." + name);
            var jk = rev9.WoodFor("jk");
            CollectionAssert.AreEqual(new[] { "#9B7B52", "#6E5536" }, jk.Select(w => ColorDE00.Hex(w.color)), "ahşap yalnız TESSEL (V7)");
            for (int i = 0; i < jk.Length; i++) Assert.Less(RaidKitGate.DeltaE00(theme.Get($"kits.gate.rev9.wood.jk[{i}]"), jk[i].color), 0.5f);
            CollectionAssert.AreEquivalent(new[] { "jk" }, rev9.Wood.Keys);

            // Eski ölçüt (Kit_default, bilgi)
            var gate = RaidKitGate.Gate;
            Assert.IsTrue(gate.FromTokens, gate.Source);
            CollectionAssert.IsEmpty(gate.MissingKeys, "kits.gate'te eksik anahtar");
            Assert.IsTrue(RaidTheme.Active.TryGet("kits.gate.wood", out var wood), "RaidTheme › kits.gate.wood (Tokenları içe aktar)");
            Assert.Less(RaidKitGate.DeltaE00(wood, RaidKitGate.Hex("B58A57")), 0.5f, "ahşap referansı #B58A57");
            CollectionAssert.Contains(gate.Wood.Select(w => ColorDE00.Hex(w.color)).ToList(), "#B58A57");
            var reserved = gate.Reserved.Select(r => ColorDE00.Hex(r.color)).ToList();
            foreach (var hex in new[] { "#1A4789", "#3D7BE0", "#9A1E14", "#B8241A", "#D2483F", "#854005", "#F5D646", "#7A44C8", "#CB57B5", "#13909A" })
                CollectionAssert.Contains(reserved, hex, "kits.gate.reserved");
            Assert.AreEqual(20f, gate.ReservedMinDE00);
            Assert.AreEqual(15f, gate.WoodMinDE00);
            Assert.AreEqual(58f, gate.TopLMin); Assert.AreEqual(74f, gate.TopLMax); Assert.AreEqual(40f, gate.SideLMin);
            Assert.AreEqual(30f, gate.FloorLMax); Assert.AreEqual(22f, gate.ChromaMax);
        }

        /// <summary>
        /// Okunur aralık Rev9 yüzey kümesinde (Ek5-G3b; PROMPT_rev6_ek5.md §4.2): on iki bölge kitinin ve ortak parçaların kapıdaki her yüzeyi büyük
        /// yüzeyde L* lMin–lMax (üst ve yan aynı), kanal tabanında L* ≤ channelLMax, C* ≤ chromaMax (kits.gate.rev9). Açık soruya bağlı yüzeyler
        /// (RaidKitGateRev9Tests.OpenQuestions) TestContext'e yazılır. Kit_default Rev9 kümesinde değil (Ek5-S38); Rev3 yüzlerinin eski sınırları
        /// <see cref="EveryKit_PassesTheWholeGate"/>'te (RaidKitGate.Check).
        /// </summary>
        [Test]
        public void ColourGate_FaceMeansStayInTheReadableRange()
        {
            var cfg = RaidKitGate.Rev9;
            CollectionAssert.IsEmpty(RaidKitGate.Rev9ConfigFailures(cfg));
            var failures = new List<string>();
            var open = new List<string>();
            foreach (var kv in Rev9Measured)
            {
                var gated = kv.Value.Where(s => s.Gated && s.Mean != null).ToList();
                if (kv.Key != RaidKitGate.Rev9Common)
                {
                    Assert.IsTrue(gated.Any(s => s.Role == RaidKitGate.Rev9Role.Wall && s.MainFill), kv.Key + ": büyük yüzeyin ana dolgusu ölçüldü");
                    // HEADWATER'ın talaş tabanı malzemesiyle kapı dışı (Ek5-S144 (a), Ek5-G5): ölçülür, aralığa bakılmaz
                    Assert.IsTrue(kv.Value.Any(s => s.Role == RaidKitGate.Rev9Role.Channel && s.Mean != null && (s.Gated || s.Exception?.Material != null)),
                        kv.Key + ": kanal tabanı ölçüldü");
                }
                foreach (var s in gated)
                {
                    double L = s.Lab.L, C = s.Lab.Chroma;
                    var why = new List<string>();
                    if (s.Role == RaidKitGate.Rev9Role.Channel) { if (L > cfg.ChannelLMax) why.Add($"kanal tabanı L* {L:F1} (≤ {cfg.ChannelLMax})"); }
                    else if (L < cfg.LMin || L > cfg.LMax) why.Add($"L* {L:F1} ({cfg.LMin}–{cfg.LMax})");
                    if (C > cfg.ChromaMax) why.Add($"C* {C:F1} (≤ {cfg.ChromaMax})");
                    if (why.Count == 0) continue;
                    string q = RaidKitGateRev9Tests.OpenQuestionOf(s);
                    if (q != null) open.Add(Rev9Line(s, why) + " · " + q);
                    else failures.Add(Rev9Line(s, why));
                }
            }
            TestContext.WriteLine("açık soruya bağlı (" + open.Count + "):\n" + string.Join("\n", open));
            Assert.IsEmpty(failures, "okunur aralığın dışında, açık soruya bağlı olmayan yüzeyler:\n" + string.Join("\n", failures));
        }

        /// <summary>
        /// Rev9 kapısı (Ek5-G3b; plan Ek5-G3 kabulü "12 kit 0 KALDI"; bekleyen kit listesi rev6Pending'in yerine): kütüphanedeki on iki bölge kiti
        /// (bölge kimlikleriyle) ve ortak parçalar ölçülür, eşikler eksiksiz, kapıda kalan yüzey yok. Kalan yüzey yalnız açık soruyla durur
        /// (RaidKitGateRev9Tests.OpenQuestions; liste ölçümle bire bir: Rev9Gate_Remaining_AreOpenQuestions): yüzeyi ve değeriyle TestContext'e
        /// yazılır. Soru kapanınca satır listeden çıkar ve kapı o yüzeyde de geçmek zorundadır; liste boşalınca bu test tek başına "12 kit 0 KALDI"dır.
        /// </summary>
        [Test]
        public void Rev9Gate_EveryKitPasses()
        {
            var cfg = RaidKitGate.Rev9;
            CollectionAssert.IsEmpty(RaidKitGate.Rev9ConfigFailures(cfg), "eşik yok");
            CollectionAssert.AreEquivalent(RegionIds, Rev9Measured.Keys.Where(k => k != RaidKitGate.Rev9Common), "on iki bölge kiti ölçüldü");
            var failures = new List<string>();
            var open = new List<string>();
            foreach (var kv in Rev9Measured)
            {
                var remaining = kv.Value.Where(s => s.Failures.Count > 0).ToList();
                TestContext.WriteLine($"{kv.Key}: {kv.Value.Count} yüzey · kapı dışı {kv.Value.Count(s => !s.Gated)} · kalan {remaining.Count}");
                foreach (var s in remaining)
                {
                    string q = RaidKitGateRev9Tests.OpenQuestionOf(s);
                    if (q != null) open.Add(Rev9Line(s, s.Failures) + " · " + q);
                    else failures.Add(Rev9Line(s, s.Failures));
                }
            }
            TestContext.WriteLine("açık soruya bağlı kalanlar (" + open.Count + "):\n" + string.Join("\n", open));
            Assert.IsEmpty(failures, "Rev9 kapısında kalan, açık soruya bağlı olmayan yüzeyler:\n" + string.Join("\n", failures));
        }

        /// <summary>
        /// Duvar deseni ΔL* ≤ 15 (%5–%95) yalnız Kit_default'ta (Ek5-G3b): Rev3 yüzleri yalnız onda çizilir (RaidTileSkin; on iki bölge kiti GLB
        /// modelleriyle, onları Rev9 kapısı ölçer).
        /// </summary>
        [Test]
        public void ColourGate_WallPatternContrastIsLow()
        {
            var failures = new List<string>();
            var kit = Lib.defaultKit;
            var faces = RaidKitGate.Faces(kit).Where(f => f.Kind != RaidKitGate.FaceKind.Floor && f.Material != null).ToList();
            Assert.AreEqual(5, faces.Count, "Kit_default'un beş duvar yüzü");
            foreach (var f in faces)
                if (f.Pattern > 15) failures.Add($"{kit.id} {f.Name}: desen ΔL* {f.Pattern:F1} (%5 {f.PatternLow:F1}, %95 {f.PatternHigh:F1}; ≤ 15)");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [Test]
        public void Materials_AreMatteLitWithoutEmission()
        {
            var failures = new List<string>();
            foreach (var kit in AllKits())
                foreach (var f in RaidKitGate.Faces(kit).Where(f => f.Material != null))
                {
                    var m = f.Material;
                    string at = kit.id + " " + f.Name + " (" + m.name + ")";
                    if (m.shader.name != "Universal Render Pipeline/Lit") failures.Add(at + ": URP Lit değil");
                    float max = f.Kind == RaidKitGate.FaceKind.Floor ? 0.35f : 0.15f;
                    if (m.GetFloat("_Smoothness") > max + 1e-4f) failures.Add($"{at}: smoothness {m.GetFloat("_Smoothness")} (≤ {max})");
                    if (m.GetFloat("_Metallic") > 1e-4f) failures.Add(at + ": metalik");
                    if (m.IsKeywordEnabled("_EMISSION")) failures.Add(at + ": _EMISSION açık");
                    if (m.GetColor("_EmissionColor").maxColorComponent > 1e-3f) failures.Add(at + ": ışıma rengi");
                }
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [Test]
        public void WallTile_StaysWithinThreeRenderersWithEveryKit()
        {
            var failures = new List<string>();
            foreach (var kit in AllKits()) failures.AddRange(RaidKitGate.CheckRenderers(kit, Lib));
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        /// <summary>
        /// Kapının tamamı (Ek5-G3b): on iki bölge kiti Rev9 kapısından geçer (açık soruya bağlı yüzeyler hariç; bkz. <see cref="Rev9Gate_EveryKitPasses"/>)
        /// ve her kit (Kit_default dahil) baker'ın kütüphaneye bağlarken kullandığı denetimden (RaidKitGate.Check: Rev3 yüzlerinde L*, C*, desen,
        /// malzeme; duvar karosu en çok 3 renderer). Ahşap ve ayrılmış renk uzaklığı (ΔE00) eski ölçütte bilgidir: Kit_default'unki TestContext'e
        /// yazılır (Ek5-S38).
        /// </summary>
        [Test]
        public void EveryKit_PassesTheWholeGate()
        {
            var failures = AllKits().SelectMany(k => RaidKitGate.Check(k, Lib)).ToList();
            failures.AddRange(Rev9Measured.Values.SelectMany(v => v)
                .Where(s => s.Failures.Count > 0 && RaidKitGateRev9Tests.OpenQuestionOf(s) == null).Select(s => "Rev9 " + Rev9Line(s, s.Failures)));
            var distance = RaidKitGate.DistanceFailures(Lib.defaultKit);
            TestContext.WriteLine("Kit_default ΔE00 uzaklığı (bilgi, Ek5-S38): " + (distance.Count == 0 ? "yok" : string.Join("; ", distance)));
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        // ------------------------------------------------------------------ dokular ve tokenlar

        [Test]
        public void KitTextures_AreUpToDateAndImportedForTiling()
        {
            foreach (var id in RaidKitTextureBaker.KitIds)
                foreach (RaidKitTextureBaker.Sheet sheet in System.Enum.GetValues(typeof(RaidKitTextureBaker.Sheet)))
                {
                    string path = RaidKitTextureBaker.TexturePath(id, sheet), at = id + " " + sheet;
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    Assert.IsNotNull(tex, path);
                    var (w, h) = RaidKitTextureBaker.SheetSize(sheet);
                    Assert.AreEqual(w, tex.width, at); Assert.AreEqual(h, tex.height, at);
                    var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                    Assert.AreEqual(TextureImporterType.Default, ti.textureType, at);
                    Assert.IsTrue(ti.sRGBTexture, at + " sRGB");
                    Assert.IsTrue(ti.mipmapEnabled, at + " mipmap");
                    Assert.AreEqual(TextureWrapMode.Repeat, ti.wrapMode, at);
                    Assert.AreEqual(FilterMode.Bilinear, ti.filterMode, at);
                    Assert.AreEqual(4, ti.anisoLevel, at);
                    Assert.AreEqual(TextureImporterCompression.Uncompressed, ti.textureCompression, at);

                    // Diskteki doku baker'ın ve tokenların güncel çıktısı (tohum sabit: iki çizim aynı)
                    var fresh = RaidKitTextureBaker.Render(id, sheet);
                    var disk = RaidKitGate.Pixels(tex);
                    Assert.AreEqual(fresh.Length, disk.Length, at);
                    int worst = 0;
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            Color32 a = fresh[y * w + x], b = disk[(h - 1 - y) * w + x];
                            worst = Mathf.Max(worst, Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));
                        }
                    Assert.LessOrEqual(worst, 1, at + ": doku eski; Corrigible › Baskın › Kit dokularını üret");
                }
            CollectionAssert.AreEqual(RaidKitTextureBaker.Render("weu", RaidKitTextureBaker.Sheet.Top), RaidKitTextureBaker.Render("weu", RaidKitTextureBaker.Sheet.Top), "sabit tohum");
        }

        [Test]
        public void KitTokens_AreInTheRaidThemeAndListedAsNew13()
        {
            var root = JObject.Parse(File.ReadAllText(SadeThemeSetup.RaidTokensPath));
            Assert.AreEqual("1.4", (string)root["meta"]["version"], "Revizyon 6 paketi (1.4); kit grupları 1.3'te geldi (_new_1_3)");
            var listed = ((JArray)root["_new_1_3"]).Select(t => (string)t).ToList();
            foreach (var id in RaidKitTextureBaker.KitIds)
            {
                CollectionAssert.Contains(listed, "kits." + id);
                foreach (var key in RaidKitTextureBaker.TokenKeys)
                {
                    Assert.IsNotNull(root["kits"]?[id]?[key], $"raid_tokens.json › kits.{id}.{key}");
                    Assert.IsTrue(RaidTheme.Active.TryGet($"kits.{id}.{key}", out _), $"RaidTheme › kits.{id}.{key} (Tokenları içe aktar)");
                }
                // Yüzlerin ortalaması token rengine eşit (baker dokuyu eşitler; 28 Kasım 2026 ölçümünde en kötü ΔE00 ≈ 0,01)
                var kit = Linked(id);
                foreach (var (face, key) in new[] { ("wallTop", "wallTop"), ("wallWest", "wallWest"), ("wallSouth", "wallSouth"), ("columnWest", "wallWest"),
                             ("columnSouth", "wallSouth"), ("channelFloor", "channel"), ("wellFloor", "well") })
                {
                    var f = RaidKitGate.Faces(kit).First(x => x.Name == face);
                    Assert.Less(RaidKitGate.DeltaE00(f.Mean, RaidTheme.Active.Get($"kits.{id}.{key}")), 1f, $"{id} {face} ≈ kits.{id}.{key} (ΔE00)");
                }
            }
        }

        // ------------------------------------------------------------------ kitlerin birbirine göre yeri

        /// <summary>Duvarın üç yüzünün (üst, batı, güney) ortalama renginin varsayılan kite ortalama ΔE00 uzaklığı.</summary>
        static float WallDistance(RaidRoomKit a, RaidRoomKit b)
        {
            var fa = RaidKitGate.Faces(a); var fb = RaidKitGate.Faces(b);
            return new[] { "wallTop", "wallWest", "wallSouth" }
                .Average(n => RaidKitGate.DeltaE00(fa.First(f => f.Name == n).Mean, fb.First(f => f.Name == n).Mean));
        }

        /// <summary>Batı Avrupa kiti varsayılana en yakın kit (BASKIN-MEKANLARI Katman 3: eğitim, MapSeed 0 ile varsayılan kitte;
        /// weu_2 aynı binada geçiyor gibi görünmeli): aynı renk ailesi (ortalama ΔE00 ≤ 3) ve başka hiçbir bölge kiti ondan yakın değil.
        /// ΔE00 sınırları 28 Kasım 2026 ölçümüyle kalibre edildi: weu 1,65, ikinci (na) 3,82 (CIE76'da 1,98 ve 4,11; eski sınırlar 4 ve 1).</summary>
        [Test]
        public void WesternEuropeKit_IsTheClosestToTheDefault()
        {
            var lib = Lib;
            var ranked = lib.kits.Where(k => k != null).Select(k => (k.id, d: WallDistance(k, lib.defaultKit))).OrderBy(x => x.d).ToList();
            var line = string.Join(", ", ranked.Select(x => $"{x.id} {x.d:F1}"));
            TestContext.WriteLine("varsayılana uzaklık (duvar yüzleri, ortalama ΔE00): " + line);
            Assert.AreEqual("weu", ranked[0].id, line);
            Assert.LessOrEqual(ranked[0].d, 3f, line);
            Assert.Greater(ranked[1].d - ranked[0].d, 1.5f, "weu ile en yakın ikinci kit arasında açık fark: " + line);
        }

        /// <summary>Kanal ve kuyu tabanı hiçbir kitte mavi değil (mavi geri alınmış kare ve hareket demek): b* ≥ −3; Güneydoğu Asya'nın
        /// kanalı ve kuyusu sudur (koyu reçine su, smoothness 0,35), ötekilerin kanalı mat.</summary>
        [Test]
        public void ChannelFloors_AreNeverBlue_AndOnlySoutheastAsiaIsWater()
        {
            foreach (var kit in AllKits())
                foreach (var f in RaidKitGate.Faces(kit).Where(f => f.Kind == RaidKitGate.FaceKind.Floor))
                {
                    Assert.GreaterOrEqual(f.Lab.z, -3f, $"{kit.id} {f.Name}: b* {f.Lab.z:F1} (mavi değil)");
                    float smooth = f.Material.GetFloat("_Smoothness");
                    if (kit.id == "sea") Assert.AreEqual(0.35f, smooth, 1e-4f, "sea " + f.Name + ": su");
                    else Assert.LessOrEqual(smooth, 0.15f, kit.id + " " + f.Name + ": mat");
                }
            Assert.Less(RaidKitGate.DeltaE00(RaidKitGate.Faces(Linked("sea")).First(f => f.Name == "channelFloor").Mean, RaidKitGate.Hex("343A33")), 1f,
                "sea kanalı koyu reçine su #343A33 (ΔE00)");
        }

        // ------------------------------------------------------------------ gedik molozu (Katman 5)

        const string RubbleDir = "Assets/Corrigible/Prefabs/Raid/Kits";

        /// <summary>Varsayılan kitin molozu yok: tahta bugünkü gibi kırık dolap enkazını basık ölçekle (0,9 / 0,3 / 0,9) koyar.</summary>
        [Test]
        public void DefaultKit_FallsBackToTheFlattenedCabinetRubble()
        {
            var lib = Lib;
            Assert.IsNull(lib.defaultKit.wallRubble, "varsayılan kit (eğitim, örnek baskın): bugünkü görünüm");
            Assert.AreSame(lib.rubble, lib.BreachRubble(lib.defaultKit, out var scale));
            Assert.AreEqual(new Vector3(0.9f, 0.3f, 0.9f), scale);
            Assert.AreSame(lib.rubble, lib.BreachRubble(null, out scale), "kitsiz tahta da yedeğe düşer");
            Assert.AreEqual(new Vector3(0.9f, 0.3f, 0.9f), scale);
        }

        /// <summary>
        /// Her bölge kitinin gedik molozu tasarımın molozudur (Ek5-G5, Ek5-S143 (a); PROMPT_rev6_ek5 §7.0 'gedik molozu' sütunu, b8/aboard8.js
        /// :116–119): tesisin (Core'un bölge tablosu) <c>Prefabs/Rev6Ek4/Baskin/&lt;TESİS&gt;/gedik_molozu.prefab</c>'ı, aynı adlı GLB'nin varyantı.
        /// Kendi molozu olan altı tesis (TESSEL, EDDY, VERITY, WAYPOINT, HALCYON, PARAGON) paketin GLB'sini, öteki altısı RULE.rubble'ı (EDDY'nin
        /// dağılmış bavulları) tesisin recolor8.js kuralıyla boyanmış alır: ağları EDDY'ninkiyle aynı, malzemeleri EDDY'ninki; yalnız EMBER'in
        /// _maxL'i üç malzemeyi koyulaştırır. Tahta ölçek 1 ile ve 90° adımlarla koyar; çarpıştırıcı ve RaidPiece yok (süs); malzemeler URP Lit,
        /// ışımasız, YZ kırmızısı yok; tasarımın ölçüsünde alçak (≤ 0,30) ve karenin çevresinde (yatay ≤ 0,56: bavulların kırıntısı karenin
        /// kenarına taşar, tasarımdaki gibi). Duvar hasarından beri (SonSalter_DuvarHasari §1, 23 Aralık 2026) molozu yalnız raf duvarı, kit
        /// sayfaları ve yıkığı olmayan kit kullanır: düz duvar ve ayrık blok kendi <c>_yikik</c> modeline döner (altı tesisin boyalı bavul molozu
        /// duvarda yok), yıkık model ve moloz dönmez (yaw 0). Yıkık modellerin ölçüsü RaidWallDamageTests'te (paketin modeller.json'u).
        /// </summary>
        [Test]
        public void EveryRegionKit_HasTheDesignWallRubble()
        {
            var lib = Lib;
            var failures = new List<string>();
            const string Root = "Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Baskin/";
            var own = new HashSet<string> { "TESSEL", "EDDY", "VERITY", "WAYPOINT", "HALCYON", "PARAGON" };
            var eddy = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "EDDY/gedik_molozu.prefab");
            Assert.IsNotNull(eddy, "EDDY molozu");
            string[] Mats(GameObject go) => go.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Select(m => m != null ? m.name : "-").ToArray();
            foreach (var id in RaidKitTextureBaker.KitIds)
            {
                var kit = Linked(id);
                Assert.IsNotNull(kit, id);
                string fac = GameData.Regions.Single(r => r.Id == id).Ai;
                var prefab = kit.wallRubble;
                Assert.IsNotNull(prefab, id + ": wallRubble atanmış");
                Assert.AreEqual(Root + fac + "/gedik_molozu.prefab", AssetDatabase.GetAssetPath(prefab), id + ": tesisin molozu");
                var source = PrefabUtility.GetCorrespondingObjectFromSource(prefab);
                Assert.IsNotNull(source, id + ": GLB varyantı");
                Assert.AreEqual(Rev6Paths.Ek4AssetsDir + "/Baskin/Glb/" + fac + "/gedik_molozu.glb", AssetDatabase.GetAssetPath(source), id);
                Assert.AreSame(prefab, lib.BreachRubble(kit, out var scale), id + ": raf duvarının gedik dalı kitin molozunu kullanır");
                Assert.AreEqual(Vector3.one, scale, id + ": kendi ölçüsünde");
                Assert.IsNotNull(kit.WallModel(false, RaidRoomKit.Broken)?.mesh, id + ": düz duvar kendi yıkığına döner (moloz duvarda kullanılmaz)");
                Assert.IsNotNull(kit.WallModel(true, RaidRoomKit.Broken)?.mesh, id + ": ayrık blok kendi yıkığına döner");
                foreach (int tile in Enumerable.Range(0, 64)) Assert.AreEqual(0f, lib.BreachRubbleYaw(kit, tile), id + ": dönmez (SonSalter_DuvarHasari §1)");

                var renderers = prefab.GetComponentsInChildren<Renderer>(true);
                Assert.Greater(renderers.Length, 0, id);
                CollectionAssert.IsEmpty(prefab.GetComponentsInChildren<Collider>(true), id + ": çarpıştırıcı yok (tıklama karoya düşer)");
                Assert.IsNull(prefab.GetComponentInChildren<RaidPiece>(true), id + ": RaidPiece yok (süs)");
                Assert.IsTrue(renderers.Any(r => r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off), id + ": gölge atar (zemine oturur)");

                float maxY = float.MinValue, maxR = 0;
                foreach (var r in renderers)
                {
                    var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                    Assert.IsNotNull(mesh, id + " " + r.name);
                    var m = r.transform.localToWorldMatrix;
                    foreach (var v in mesh.vertices)
                    {
                        var q = m.MultiplyPoint3x4(v);
                        maxY = Mathf.Max(maxY, q.y); maxR = Mathf.Max(maxR, Mathf.Max(Mathf.Abs(q.x), Mathf.Abs(q.z)));
                    }
                }
                if (maxY > 0.30f) failures.Add($"{id}: yükseklik {maxY:F3} (≤ 0,30)");
                if (maxR > 0.56f) failures.Add($"{id}: yatay uzanım {maxR:F3} (≤ 0,56)");

                var mats = renderers.SelectMany(r => r.sharedMaterials).ToArray();
                CollectionAssert.AllItemsAreNotNull(mats, id);
                foreach (var mat in mats.Distinct())
                {
                    Assert.AreEqual("Universal Render Pipeline/Lit", mat.shader.name, id);
                    Assert.IsFalse(mat.IsKeywordEnabled("_EMISSION"), id + ": moloz ışımaz");
                    Color.RGBToHSV(mat.GetColor("_BaseColor"), out float h, out float sat, out _);
                    Assert.IsFalse((h < .04f || h > .96f) && sat > .5f, id + ": YZ kırmızısı kullanılmaz");
                }

                if (own.Contains(fac)) continue;
                // RULE.rubble: EDDY molozunun ağları ve (EMBER'in üç _maxL malzemesi dışında) malzemeleri
                var a = Mats(eddy); var b = Mats(prefab);
                Assert.AreEqual(a.Length, b.Length, id);
                var differ = Enumerable.Range(0, a.Length).Where(i => a[i] != b[i]).Select(i => b[i]).Distinct().OrderBy(n => n).ToArray();
                CollectionAssert.AreEqual(fac == "EMBER" ? new[] { "e5b_EMBER_gedik_molozu_m10", "e5b_EMBER_gedik_molozu_m6", "e5b_EMBER_gedik_molozu_m8" } : new string[0], differ, id + ": recolor8 kuralının ayırdığı malzemeler");
            }
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        // ------------------------------------------------------------------ adlar (Katman 6)

        /// <summary>
        /// Kitlerin adları (RaidKitText): kütüphanedeki her kitin duvar, kanal ve moloz adı var, adlar kitler arasında tek; varsayılan
        /// kitin adı yok. Tahtasız veri kaynağının kit seçimi (RaidKitText.KitFor) kütüphanenin seçimiyle (KitFor, kitOverride → KitById)
        /// her bölgede ve tohumda aynı: kartın alt satırı tahtanın çizdiği kitin adını söyler.
        /// </summary>
        [Test]
        public void KitNames_CoverEveryKit_AndFollowTheLibrarysChoice()
        {
            var lib = Lib;
            CollectionAssert.AreEquivalent(lib.kits.Where(k => k != null).Select(k => k.id), RaidKitText.KitIds, "her kitin adı var; adı olan her kit kütüphanede");
            Assert.AreEqual(RaidKitText.Default, lib.defaultKit.id);
            Assert.IsFalse(RaidKitText.Has(RaidKitText.Default), "varsayılan kitin adı yok (ek satır çıkmaz)");
            Assert.IsNull(RaidKitText.Cable(RaidKitText.Default));
            foreach (var id in RaidKitText.KitIds)
                foreach (var name in new[] { RaidKitText.Wall(id), RaidKitText.Cable(id), RaidKitText.Rubble(id) })
                    Assert.IsFalse(string.IsNullOrEmpty(name), id);
            foreach (var pick in new System.Func<string, string>[] { RaidKitText.Wall, RaidKitText.Cable, RaidKitText.Rubble })
                Assert.AreEqual(RaidKitText.KitIds.Count(), RaidKitText.KitIds.Select(pick).Distinct().Count(), "adlar kitler arasında tek");
            foreach (var region in RegionIds.Concat(new[] { null, "", "yok", "default", "WEU" }))
                foreach (uint seed in new uint[] { 0, 1, 4284, uint.MaxValue })
                    Assert.AreEqual(lib.KitFor(region, seed).id, RaidKitText.KitFor(region, seed), $"{region ?? "null"} · MapSeed {seed}");
            foreach (var id in RegionIds.Concat(new[] { "default", "yok", "" }))
                Assert.AreEqual(lib.KitById(id).id, RaidKitText.KitFor(id, 0, true), "kitOverride " + id);
        }

        [Test]
        public void Baker_IsDeterministicWithoutUnityRandom()
        {
            foreach (var file in Directory.GetFiles("Assets/Corrigible/Desk/Scripts/Editor/Raid", "RaidKitTextureBaker*.cs"))
            {
                var text = File.ReadAllText(file);
                StringAssert.DoesNotContain("Random.", text, file + ": UnityEngine.Random yok, sabit tohum");
                StringAssert.DoesNotContain("System.Random", text, file);
            }
        }
    }
}
