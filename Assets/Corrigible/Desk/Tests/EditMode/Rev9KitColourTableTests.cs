using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Corrigible.Desk.EditorTools;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek5-C6 · Rev9 kit renkleri (PROMPT_rev6_ek5.md §4.1'in 64 satırı). Tablo <c>raporlar/C/rev9_malzeme.tsv</c>'den okunur; malzeme ve
    /// dokusu Unity'de yeniden ölçülür. İki ölçü var: <b>kutu</b> = dokunun 8 × 8 hücre ortalaması (planın kabul ölçüsü), <b>tasarım</b> =
    /// tasarımın kendi ölçüsü (recolor8.js: dokunun 8 × 8'e süzgeçsiz çizimi, 64 nokta). İkisinde de alfa ≥ 128.
    /// Satır durumları: <c>kapi</c> ikisi de ≤ 2; <c>olcu</c> yalnız kutu ölçüsü sapar (desenli doku); <c>kare</c> hedef kareler ve GLB
    /// tablonun rengini taşımıyor, kare esas; <c>ag</c> kutu ölçüsünde opak pikseli kalmayan tel ağ; <c>saydam</c> kapının dışında.
    /// </summary>
    public sealed class Rev9KitColourTableTests
    {
        const string TablePath = Rev6Paths.Ek5ReportsDir + "/C/rev9_malzeme.tsv";
        const int FirstLine = 739, LastLine = 802;   // PROMPT_rev6_ek5.md
        const double Limit = 2.0;
        static Rev6Ek4MenuGlb.GlbSet Set => Rev6Ek4MenuGlb.BaskinSet;

        /// <summary>Kutu ölçüsünde ΔE00 ≤ 2 eşiğinden muaf satırlar ve soruları; gerekçeleri adim_Ek5-C6.md'de.</summary>
        static readonly Dictionary<int, string> Exempt = new Dictionary<int, string>
        {
            [743] = "Ek5-S103", [745] = "Ek5-S103", [767] = "Ek5-S62", [775] = "Ek5-S103", [779] = "Ek5-S64",   // kare
            [750] = "Ek5-S65", [758] = "Ek5-S65", [764] = "Ek5-S65", [777] = "Ek5-S63", [800] = "Ek5-S65",        // olcu
        };

        sealed class Row
        {
            public int Line;
            public string Surface, Material, Target, TableBase, Base, State, Question;
            public float Alpha;
            public override string ToString() => $":{Line} {Surface} ({Material})";
        }

        static List<Row> Table()
        {
            var lines = File.ReadAllLines(TablePath);
            var head = lines[0].Split('\t').ToList();
            int C(string name) { int i = head.IndexOf(name); Assert.GreaterOrEqual(i, 0, TablePath + " › " + name); return i; }
            int line = C("prompt"), surface = C("yuzey"), material = C("malzeme"), target = C("tablo_sonra"), table = C("tablo_baseColor"), b = C("baseColor"),
                alpha = C("alfa"), state = C("durum"), question = C("soru");
            return lines.Skip(1).Select(l => l.Split('\t')).Select(f => new Row
            {
                Line = int.TryParse(f[line], out int n) ? n : 0, Surface = f[surface], Material = f[material], Target = f[target], TableBase = f[table],
                Base = f[b], Alpha = float.Parse(f[alpha], CultureInfo.InvariantCulture), State = f[state], Question = f[question],
            }).ToList();
        }

        static Material Mat(string name)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(Set.MaterialPath(name));
            Assert.IsNotNull(m, name);
            return m;
        }

        static string Hex(Color c) => ColorDE00.Hex(c);

        static readonly Dictionary<string, (Vector3? box, Vector3? point)> Means = new Dictionary<string, (Vector3?, Vector3?)>();

        /// <summary>Dokunun kaynağından (disk) iki ortalama; içe aktarma sıkıştırması karışmaz. Opak pikseli olmayan ölçü boş döner.</summary>
        static (Vector3? box, Vector3? point) Mean(Texture map)
        {
            string path = AssetDatabase.GetAssetPath(map);
            if (Means.TryGetValue(path, out var known)) return known;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.IsTrue(tex.LoadImage(File.ReadAllBytes(path)), path);
                int w = tex.width, h = tex.height;
                var px = tex.GetPixels32();
                Vector4 At(int x, int y) { var c = px[(h - 1 - Mathf.Clamp(y, 0, h - 1)) * w + Mathf.Clamp(x, 0, w - 1)]; return new Vector4(c.r, c.g, c.b, c.a); }

                Vector3 boxSum = Vector3.zero, pointSum = Vector3.zero;
                int boxCount = 0, pointCount = 0;
                for (int j = 0; j < 8; j++)
                    for (int i = 0; i < 8; i++)
                    {
                        // Hücrenin alan ortalaması (kenar pikselleri örtüşme oranıyla)
                        float x0 = i * w / 8f, x1 = (i + 1) * w / 8f, y0 = j * h / 8f, y1 = (j + 1) * h / 8f, weight = 0;
                        var cell = Vector4.zero;
                        for (int y = Mathf.FloorToInt(y0); y < y1; y++)
                            for (int x = Mathf.FloorToInt(x0); x < x1; x++)
                            {
                                float k = (Mathf.Min(x + 1, x1) - Mathf.Max(x, x0)) * (Mathf.Min(y + 1, y1) - Mathf.Max(y, y0));
                                cell += At(x, y) * k;
                                weight += k;
                            }
                        cell /= weight;
                        if (cell.w >= 128) { boxSum += (Vector3)cell; boxCount++; }

                        // Tarayıcının süzgeçsiz küçültmesi: hücre merkezinde iki doğrusal örnek
                        float px0 = (i + .5f) * w / 8f - .5f, py0 = (j + .5f) * h / 8f - .5f;
                        int ix = Mathf.FloorToInt(px0), iy = Mathf.FloorToInt(py0);
                        var s = Vector4.Lerp(Vector4.Lerp(At(ix, iy), At(ix + 1, iy), px0 - ix), Vector4.Lerp(At(ix, iy + 1), At(ix + 1, iy + 1), px0 - ix), py0 - iy);
                        if (s.w >= 128) { pointSum += (Vector3)s; pointCount++; }
                    }
                return Means[path] = (boxCount == 0 ? (Vector3?)null : boxSum / boxCount / 255f, pointCount == 0 ? (Vector3?)null : pointSum / pointCount / 255f);
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        /// <summary>Yüzeyin rengi (sRGB): <c>_BaseColor</c> × doku ortalaması; iki ölçüde hedefe ΔE00.</summary>
        static (double? box, double? point) DeltaE(Material m, string target)
        {
            var c = m.GetColor("_BaseColor");
            var map = m.GetTexture("_BaseMap");
            Vector3? one = Vector3.one;
            var (box, point) = map == null ? (one, one) : Mean(map);
            double? D(Vector3? k) => k == null ? (double?)null : ColorDE00.DeltaE00(new Color(c.r * k.Value.x, c.g * k.Value.y, c.b * k.Value.z), RaidKitGate.Hex(target.TrimStart('#')));
            return (D(box), D(point));
        }

        /// <summary>Malzemeler tablodaki ve üretecin JSON'undaki renk ve alfada; JSON Rev9'la üretilmiş (yoksa sonraki kurulum renkleri geri alır).</summary>
        [Test]
        public void Materials_CarryTheRev9Colours()
        {
            var rows = Table();
            CollectionAssert.AreEqual(Enumerable.Range(FirstLine, LastLine - FirstLine + 1), rows.Where(r => r.Line > 0).Select(r => r.Line), "PROMPT'un 64 satırı, sırayla");
            CollectionAssert.AllItemsAreUnique(rows.Select(r => r.Material));
            StringAssert.Contains("\"rev9\": true", File.ReadAllText(Set.jsonPath));
            var json = Rev6Ek4MenuGlb.Load(Set).unityMaterials.ToDictionary(m => m.name);
            var failures = new List<string>();
            foreach (var r in rows)
            {
                var m = Mat(r.Material);
                var c = m.GetColor("_BaseColor");
                if (Hex(c) != r.Base) failures.Add($"{r}: _BaseColor {Hex(c)}, tablo {r.Base}");
                if (Mathf.Abs(c.a - r.Alpha) > 1e-4f) failures.Add($"{r}: alfa {c.a}, tablo {r.Alpha}");
                if (!string.Equals(json[r.Material].baseHex, r.Base, StringComparison.OrdinalIgnoreCase) || Mathf.Abs(json[r.Material].alpha - r.Alpha) > 1e-4f)
                    failures.Add($"{r}: JSON {json[r.Material].baseHex} / {json[r.Material].alpha}");
                // PROMPT'un _BaseColor sütunu; yalnız hedef karelerin taşımadığı beş yüzeyde GLB'nin rengi (kare esas)
                if (r.Line > 0 && r.State != "kare" && r.TableBase != r.Base) failures.Add($"{r}: PROMPT {r.TableBase}, malzeme {r.Base}");
            }
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        /// <summary>
        /// Opak her satır hedefe ΔE00 ≤ 2. Muaf satırlar adıyla ve sorusuyla; muafiyet yalnız bu eşikten ve yalnız gerçekten sapan satır için
        /// (geçen satır listeden çıkarılmalı). Desenli dokularda sapma ölçünün kendisinde: tasarımın ölçüsüyle onlar da ≤ 2.
        /// </summary>
        [Test]
        public void OpaqueSurfaces_MatchTheTableMeans()
        {
            var failures = new List<string>();
            foreach (var r in Table().Where(r => r.Line > 0 && r.State != "saydam"))
            {
                var (box, point) = DeltaE(Mat(r.Material), r.Target);
                bool exempt = Exempt.TryGetValue(r.Line, out var question);
                string at = $"{r}: kutu {box:F2}, tasarım {point:F2}";
                if (exempt || box == null || box > 1.5) TestContext.WriteLine(at + " · " + r.State + (exempt ? " · muaf " + question : ""));
                if (exempt != (r.State == "kare" || r.State == "olcu")) failures.Add(at + " — durum " + r.State + ", muaf " + exempt);
                if (exempt && r.Question != question) failures.Add(at + " — tabloda " + r.Question + ", testte " + question);
                if (box == null && r.State != "ag") failures.Add(at + " — ölçülemedi");
                // Hiç opak örneği kalmayan ağ: tablonun ortalaması da renk çarpanının kendisi
                if (point == null && r.Base != r.Target) failures.Add(at + " — ağın rengi " + r.Base + ", hedef " + r.Target);
                if (exempt ? box <= Limit : box > Limit) failures.Add(at + (exempt ? " — muaf ama geçiyor" : " — hedef " + r.Target));
                if (r.State == "kare" ? point <= Limit : point > Limit) failures.Add(at + " — tasarımın ölçüsü, durum " + r.State);
            }
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        /// <summary>Saydamlar: film bantları × 0,7, streç × 0,35; köprü camının opaklığı aynı kaldı ve iki tesiste ortak (PROMPT §7.0).</summary>
        [Test]
        public void TransparentSurfaces_KeepTheirOpacityFactors()
        {
            foreach (var (name, alpha) in new[] { ("e5b_WAYPOINT_duvar_m6", .45f * .7f), ("e5b_WAYPOINT_duvar_m4", .35f), ("e5b_WAYPOINT_gedik_molozu_m2", .35f), ("e5b_WAYPOINT_kopru_m0", .5f) })
            {
                var m = Mat(name);
                Assert.AreEqual(alpha, m.GetColor("_BaseColor").a, 1e-4f, name);
                Assert.AreEqual(1f, m.GetFloat("_Surface"), name + " saydam");
            }
            foreach (var glb in new[] { "EDDY/kopru", "WAYPOINT/kopru" })
                CollectionAssert.Contains(MaterialsOf(Set.VariantPath(glb)), Mat("e5b_WAYPOINT_kopru_m0"), glb);
        }

        static List<Material> MaterialsOf(string prefab)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
            Assert.IsNotNull(go, prefab);
            return go.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Distinct().ToList();
        }

        /// <summary>
        /// TESSEL köprüsünün çeliği koyulaştı, aynı malzemeyi kullanan saha rölesi, vana ve TESSEL kanalları aynı kaldı: köprü (prefab ve
        /// kitin çizdiği ağ) kendi malzemesinde.
        /// </summary>
        [Test]
        public void TesselBridgeSteel_IsSplitFromTheSharedSteel()
        {
            Material shared = Mat("e5b_ortak_saha_rolesi_m3"), bridge = Mat("e5b_TESSEL_kopru_m0");
            Assert.AreEqual("#7D858A", Hex(shared.GetColor("_BaseColor")));
            Assert.AreEqual("#666C70", Hex(bridge.GetColor("_BaseColor")));
            Assert.AreEqual(shared.GetFloat("_OcclusionStrength"), bridge.GetFloat("_OcclusionStrength"), 1e-5f, "envK aynı");
            foreach (var glb in new[] { "ortak/saha_rolesi", "ortak/vana", "TESSEL/kanal_3kare", "TESSEL/kanal_elektrikli_3kare" })
            {
                var used = MaterialsOf(Set.VariantPath(glb));
                CollectionAssert.Contains(used, shared, glb);
                CollectionAssert.DoesNotContain(used, bridge, glb);
            }
            var prefab = MaterialsOf(Set.VariantPath("TESSEL/kopru"));
            CollectionAssert.Contains(prefab, bridge);
            CollectionAssert.DoesNotContain(prefab, shared);

            var kit = AssetDatabase.LoadAssetAtPath<RaidRoomKit>("Assets/Corrigible/Settings/Kits/Kit_jk.asset");
            CollectionAssert.Contains(kit.bridgeModel.materials, bridge, "oyunda çizilen köprü");
            CollectionAssert.DoesNotContain(kit.bridgeModel.materials, shared);
        }
    }
}
