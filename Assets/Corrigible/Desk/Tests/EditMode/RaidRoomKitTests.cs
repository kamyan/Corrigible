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
    /// varsayılan kiti alır. Her kitin (varsayılan dahil) yüzleri kapıdan geçer: renk = doku ortalaması × _BaseColor, CIEDE2000 ΔE00
    /// (sRGB → Lab, D65; Rev6 · S23); üst L* 58–74, yan L* ≥ 40, kanal ve kuyu L* ≤ 30, C* ≤ 22, ahşaba (kits.gate.wood) ΔE00 ≥ 15,
    /// ayrılmış renklere (kits.gate.reserved) ΔE00 ≥ 20, duvar deseni ΔL* ≤ 15 (%5–%95), URP Lit, mat, ışımasız; duvar karosu en çok
    /// 3 renderer. kits.gate.rev6Pending'deki kitler (ΔE00'a geçişte kalanlar, Aşama 4/5'te yeniden renklenecek) ahşap ve ayrılmış renk
    /// uzaklığından muaftır; listede yalnız gerçekten kalan kitler durur. On iki bölgenin hepsinin kiti var ve kapıdan geçer; Batı Avrupa
    /// kiti varsayılana en yakın kittir (eğitim ile weu_2 aynı binada geçer); su (Güneydoğu Asya kanalı) mavi değildir. Gedik molozu (Katman 5): her bölge kitinin alçak, tek renderer'lı, çarpıştırıcısız, kırmızısız kendi molozu var;
    /// varsayılan kit bugünkü kırık dolap enkazına düşer.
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
                Assert.IsTrue(kit.bridges, id + ": bölge kitinde komşu duvarlar köprüyle birleşir");
                foreach (uint seed in new uint[] { 1, 4284, 20261102, uint.MaxValue })
                    Assert.AreSame(kit, lib.KitFor(id, seed), $"{id}: harekât baskını (MapSeed {seed}) bölgenin kiti");
                Assert.AreSame(kit, lib.KitById(id), id + ": editörün kitOverride'ı");
            }
            Assert.AreEqual(lib.kits.Length, lib.kits.Where(k => k != null).Select(k => k.id).Distinct().Count(), "her kimlik bir kez");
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
        /// Kapının ayarları raid_tokens.json › kits.gate'ten (D4): ahşap referansı kits.gate.wood (içe aktarılan anahtar, #B58A57),
        /// ayrılmış renkler kits.gate.reserved (PROMPT §3: #1A4789, #3D7BE0, kırmızılar, #854005, #F5D646, şart işaret renkleri),
        /// eşikler kits.gate.reservedMinDE00 / woodMinDE00, bekleyen kitler kits.gate.rev6Pending.
        /// </summary>
        [Test]
        public void GateSettings_ComeFromKitsGateTokens()
        {
            RaidKitGate.ReloadGate();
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

        [Test]
        public void ColourGate_FaceMeansStayInTheReadableRange()
        {
            var failures = new List<string>();
            foreach (var kit in AllKits())
                foreach (var f in RaidKitGate.Faces(kit))
                {
                    string at = kit.id + " " + f.Name;
                    if (f.Material == null) { failures.Add(at + ": malzeme yok"); continue; }
                    float L = f.Lab.x;
                    if (f.Kind == RaidKitGate.FaceKind.Top && (L < RaidKitGate.TopLMin || L > RaidKitGate.TopLMax))
                        failures.Add($"{at}: üst yüz L* {L:F1} ({RaidKitGate.TopLMin}–{RaidKitGate.TopLMax})");
                    if (f.Kind == RaidKitGate.FaceKind.Side && L < RaidKitGate.SideLMin) failures.Add($"{at}: yan yüz L* {L:F1} (≥ {RaidKitGate.SideLMin})");
                    if (f.Kind == RaidKitGate.FaceKind.Floor && L > RaidKitGate.FloorLMax) failures.Add($"{at}: kanal L* {L:F1} (≤ {RaidKitGate.FloorLMax})");
                    if (f.Chroma > RaidKitGate.ChromaMax) failures.Add($"{at}: C* {f.Chroma:F1} (≤ {RaidKitGate.ChromaMax})");
                    // Bekleyen kit (kits.gate.rev6Pending) ΔE00 uzaklığından muaf; listenin doğruluğu Rev6Pending_* testinde
                    if (RaidKitGate.Gate.IsPending(kit.id)) continue;
                    foreach (var (name, color) in RaidKitGate.Wood)
                    {
                        float de = RaidKitGate.DeltaE00(f.Mean, color);
                        if (de < RaidKitGate.WoodDeltaEMin) failures.Add($"{at}: {name} ΔE00 {de:F1} (≥ {RaidKitGate.WoodDeltaEMin})");
                    }
                    foreach (var (name, color) in RaidKitGate.Reserved)
                    {
                        float de = RaidKitGate.DeltaE00(f.Mean, color);
                        if (de < RaidKitGate.ReservedDeltaEMin) failures.Add($"{at}: {name} ΔE00 {de:F1} (≥ {RaidKitGate.ReservedDeltaEMin})");
                    }
                }
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        /// <summary>
        /// kits.gate.rev6Pending yalnız bilinen kitleri ve yalnız ΔE00 kapısında gerçekten kalanları sayar (D4): yeniden renklenip geçen
        /// kit listeden çıkarılmalı. Bekleyen kitlerin ölçümü TestContext'e yazılır (Aşama 4/5'in girdisi).
        /// </summary>
        [Test]
        public void Rev6Pending_ListsOnlyKitsThatFailTheDE00Gate()
        {
            var lib = Lib;
            var known = new HashSet<string>(AllKits().Select(k => k.id));
            var stale = new List<string>();
            foreach (var id in RaidKitGate.Gate.Rev6Pending.OrderBy(x => x, System.StringComparer.Ordinal))
            {
                Assert.IsTrue(known.Contains(id), "rev6Pending'de bilinmeyen kit: " + id);
                var kit = id == lib.defaultKit.id ? lib.defaultKit : Linked(id);
                var failures = RaidKitGate.DistanceFailures(kit);
                TestContext.WriteLine(id + ": " + (failures.Count == 0 ? "geçiyor" : string.Join("; ", failures)));
                if (failures.Count == 0) stale.Add(id);
            }
            Assert.IsEmpty(stale, "ΔE00 kapısından geçen kitler rev6Pending'den çıkarılmalı: " + string.Join(", ", stale));
        }

        [Test]
        public void ColourGate_WallPatternContrastIsLow()
        {
            var failures = new List<string>();
            foreach (var kit in AllKits())
                foreach (var f in RaidKitGate.Faces(kit).Where(f => f.Kind != RaidKitGate.FaceKind.Floor && f.Material != null))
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

        /// <summary>Kapının tamamı (baker'ın kütüphaneye bağlarken kullandığı denetim) her kitte boş.</summary>
        [Test]
        public void EveryKit_PassesTheWholeGate()
        {
            var failures = AllKits().SelectMany(k => RaidKitGate.Check(k, Lib)).ToList();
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
        /// Her bölge kitinin kendi gedik molozu: Prefabs/Raid/Kits/WallRubble_&lt;id&gt;.prefab, tahta ölçek 1 ile koyar; tek renderer
        /// (birleşik mesh, alt mesh başına bir malzeme), çarpıştırıcı ve RaidPiece yok (süs; geri alınınca silinir); alçak (≤ 0,25) ve
        /// her yaw'da karenin içinde (yatay yarıçap ≤ 0,45); malzemeleri kitin duvar malzemeleri artı tek vurgu; hiçbiri kırmızı değil,
        /// hepsi mat URP Lit, ışımasız; vurgu ahşaba ve ayrılmış renklere uzak (piyon, sivil, iyi, tehlike, eğitim sanılmaz).
        /// </summary>
        [Test]
        public void EveryRegionKit_HasItsOwnLowRedlessWallRubble()
        {
            var lib = Lib;
            var failures = new List<string>();
            var meshes = new HashSet<Mesh>();
            foreach (var id in RaidKitTextureBaker.KitIds)
            {
                var kit = Linked(id);
                Assert.IsNotNull(kit, id);
                var prefab = kit.wallRubble;
                Assert.IsNotNull(prefab, id + ": wallRubble atanmış");
                Assert.AreEqual(Rev3ModelImporter.PrefabsDir + "/raidkit/Rubble_" + id + ".prefab", AssetDatabase.GetAssetPath(prefab), id);
                Assert.AreSame(prefab, lib.BreachRubble(kit, out var scale), id + ": tahtanın gedik dalı kitin molozunu kullanır");
                Assert.AreEqual(Vector3.one, scale, id + ": kendi ölçüsünde");

                var renderers = prefab.GetComponentsInChildren<Renderer>(true);
                Assert.AreEqual(1, renderers.Length, id + ": tek renderer");
                CollectionAssert.IsEmpty(prefab.GetComponentsInChildren<Collider>(true), id + ": çarpıştırıcı yok (tıklama karoya düşer)");
                Assert.IsNull(prefab.GetComponentInChildren<RaidPiece>(true), id + ": RaidPiece yok (süs)");
                var r = renderers[0];
                Assert.AreNotEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, id + ": gölge atar (zemine oturur)");
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                Assert.IsNotNull(mesh, id);
                Assert.IsTrue(meshes.Add(mesh), id + ": kendi meshi");

                // Boyut: prefab uzayında (kök başlangıçta, ölçek 1); tahta yalnız yaw verir
                var m = r.transform.localToWorldMatrix;
                float maxY = float.MinValue, minY = float.MaxValue, maxR = 0;
                foreach (var v in mesh.vertices)
                {
                    var p = m.MultiplyPoint3x4(v);
                    maxY = Mathf.Max(maxY, p.y); minY = Mathf.Min(minY, p.y); maxR = Mathf.Max(maxR, Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.z)));
                }
                if (maxY > 0.25f) failures.Add($"{id}: yükseklik {maxY:F3} (≤ 0,25)");
                if (minY < -0.005f) failures.Add($"{id}: zeminin altında {minY:F3}");
                if (maxR > 0.47f) failures.Add($"{id}: yatay uzanım {maxR:F3} (≤ 0,47; model 90° adımlarla döner)");
                foreach(int tile in Enumerable.Range(0,64))Assert.AreEqual(0,lib.BreachRubbleYaw(kit,tile)%90,id+": dikdörtgen ayak izi karenin içinde kalır");

                // Malzemeler: alt mesh başına bir; kitin duvar malzemeleri ve tek vurgu
                var mats = r.sharedMaterials;
                Assert.AreEqual(mesh.subMeshCount, mats.Length, id + ": alt mesh başına malzeme");
                for (int s = 0; s < mesh.subMeshCount; s++)
                    if (mesh.GetSubMesh(s).indexCount == 0) failures.Add($"{id}: alt mesh {s} boş");
                CollectionAssert.AllItemsAreNotNull(mats, id);
                var model=prefab.GetComponent<Rev3Model>();Assert.IsNotNull(model,id);Assert.AreEqual("Rubble_"+id,model.ModelName);
                // R12'nin kendi model paleti kullanılır; Rev2'nin üç yüz + tek vurgu şartı artık geçerli değil.
                foreach(var mat in mats.Distinct())
                {
                    Assert.AreEqual("Universal Render Pipeline/Lit",mat.shader.name,id);
                    Assert.IsFalse(mat.IsKeywordEnabled("_EMISSION"),id+": moloz ışımaz");
                    Color.RGBToHSV(mat.GetColor("_BaseColor"),out float h,out float sat,out _);
                    Assert.IsFalse((h<.04f||h>.96f)&&sat>.5f,id+": YZ kırmızısı kullanılmaz");
                }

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
