using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>Tesisin kanalı (PROMPT_rev6_ek5 §7.0 'kanal' sütunu; tasarımın KIT.&lt;TESİS&gt;.channel'ı, olmayanda bmodels.js trench).</summary>
    public enum RaidChannelStyle
    {
        /// <summary>Kablo kanalı (bmodels.js trench): VERITY, CAIRN, SOLACE, QUORUM ve varsayılan kit.</summary>
        Trench,
        /// <summary>TESSEL vinç rayı (sk.js tChannel).</summary>
        CraneRail,
        /// <summary>HEADWATER talaş kanalı (sk.js hwChannel).</summary>
        Sawdust,
        /// <summary>EMBER boru kanalı (sk.js eChannel).</summary>
        Pipes,
        /// <summary>BOREALIS ısıtmalı boru (sk.js bChannel).</summary>
        HeatedPipe,
        /// <summary>EDDY kablo demeti (sk.js aChannel).</summary>
        Hoses,
        /// <summary>WAYPOINT kılavuz ray (sk2.js wChannel).</summary>
        GuideRail,
        /// <summary>HALCYON ızgara (sk2.js hChannel).</summary>
        Grate,
        /// <summary>PARAGON kablo zinciri (sk2.js pChannel).</summary>
        CableChain,
    }

    /// <summary>
    /// Kanalın ağı, düz dizinin boyunca tek parça (Ek5-G2b; Ek4-S160 (c)): tasarım kanalı karo karo değil, dizinin boyu kadar tek nesne kurar
    /// (b8/aboard8.js: <c>CK(o.len)</c>); kablolar ve kıvrımlar boya göre yayılır, karo sınırında kırılmaz. Biçim tasarımın kodundan
    /// (bmodels.js <c>trench</c>, sk.js <c>channelShell</c>, <c>edgeHazard</c>, <c>tChannel</c>, <c>hwChannel</c>, <c>eChannel</c>, <c>bChannel</c>,
    /// <c>aChannel</c>; sk2.js <c>shell</c>, <c>wChannel</c>, <c>hChannel</c>, <c>pChannel</c>) ve three.js'in geometrilerinden (kutu, silindir, küre,
    /// simit, düzlem, tüp, yuvarlak kutu): aynı köşe, normal ve UV düzeni.
    /// <para>Yuva = tesisin <c>kanal_3kare</c> GLB'sindeki malzeme sırası (GLTFExporter ilk kullanım sırasıyla dizer; <see cref="RaidRoomKit.channelMaterials"/>).
    /// Uzunluğa göre tekrar eden dokular (şerit len × 3, deniz len, ızgara len × 2) GLB'nin 3 karelik tekrarına göre U'da len / 3 ile çarpılır;
    /// malzeme olduğu gibi kullanılır. Merkez orijinde, +x boyunca <c>length</c> kare; koordinatlar tasarımınkiyle kurulur (x doğu, z güney),
    /// ağa tahtanınkine çevrilerek yazılır (z kuzey). 3 karelik ağ GLB'nin kâhinidir (RaidChannelMeshTests).</para>
    /// </summary>
    public static class RaidChannelMesh
    {
        const float PI = Mathf.PI;
        static readonly float[] Signs = { -1, 1 };

        /// <summary>Kanalın malzeme sayısı (GLB'nin malzeme listesi).</summary>
        public static int SlotCount(RaidChannelStyle style) => style switch
        {
            RaidChannelStyle.Trench => 11, RaidChannelStyle.CraneRail => 7, RaidChannelStyle.Sawdust => 5, RaidChannelStyle.Pipes => 5,
            RaidChannelStyle.HeatedPipe => 5, RaidChannelStyle.Hoses => 10, RaidChannelStyle.GuideRail => 4, RaidChannelStyle.Grate => 4,
            _ => 6,
        };

        /// <summary>İki parça: gölge düşüren gövde ve düşürmeyen (taban, şerit, toz, düzlemler); yuvaları malzeme sırası. Ağlar biçim ve boyla
        /// <see cref="RaidMeshCache"/>'te saklanır (Ek5-G5: domain reload'dan önce yok edilir, açık tahta yeniden kurulanı alır).</summary>
        public static RaidRuleMesh.Part[] Build(RaidChannelStyle style, int length)
        {
            var recipe = new RaidMeshCache.Recipe { kind = "kanal", ints = new[] { (int)style, length } };
            return RaidMeshCache.Get("kanal " + style + " " + length, recipe, () => Make(style, length));
        }

        static RaidRuleMesh.Part[] Make(RaidChannelStyle style, int length)
        {
            var g = new Group(length);
            switch (style)
            {
                case RaidChannelStyle.Trench: Trench(g); break;
                case RaidChannelStyle.CraneRail: CraneRail(g); break;
                case RaidChannelStyle.Sawdust: Sawdust(g); break;
                case RaidChannelStyle.Pipes: Pipes(g); break;
                case RaidChannelStyle.HeatedPipe: HeatedPipe(g); break;
                case RaidChannelStyle.Hoses: Hoses(g); break;
                case RaidChannelStyle.GuideRail: GuideRail(g); break;
                case RaidChannelStyle.Grate: Grate(g); break;
                default: CableChain(g); break;
            }
            return new[] { g.Join("Kanal " + style + " " + length, true), g.Join("Kanal " + style + " " + length + " · gölgesiz", false) }
                .Where(p => p != null).ToArray();
        }

        /// <summary>Kanal karelerinin düz dizileri (ilk kare, boy, güneye mi). Köşe ve kavşakta uzun dizi önce alınır, öteki kol bir sonraki
        /// kareden başlar (Ek5-S141'in varsayılanı; oluklar da böyle, <see cref="RaidRuleModels.Troughs"/>).</summary>
        public static List<(int x, int y, int len, bool south)> Runs(IEnumerable<(int x, int y)> cells)
        {
            var left = new HashSet<(int x, int y)>(cells);
            var list = new List<(int, int, int, bool)>();
            while (left.Count > 0)
            {
                (int x, int y, int len, bool south) best = (0, 0, 0, false);
                foreach (var (x, y) in left.OrderBy(c => c.y).ThenBy(c => c.x))
                    foreach (bool south in new[] { false, true })
                    {
                        int len = 0;
                        while (left.Contains(south ? (x, y + len) : (x + len, y))) len++;
                        if (len > best.len) best = (x, y, len, south);
                    }
                for (int i = 0; i < best.len; i++) left.Remove(best.south ? (best.x, best.y + i) : (best.x + i, best.y));
                list.Add(best);
            }
            return list;
        }

        // ------------------------------------------------------------------ tasarımın kanalları (sayılar tasarımın kodundan)
        static void Shell(Group g, float depth, bool hazard)
        {
            float len = g.Len;
            g.Put(0, false, Geo.Box(len, 0.02f, 0.9f), P(0, -depth, 0));
            foreach (var s in Signs) g.Put(1, true, Geo.Box(len, depth, 0.05f), P(0, -depth / 2, s * 0.475f));
            foreach (var s in Signs) g.Put(1, true, Geo.Box(0.05f, depth, 0.9f), P(s * (len / 2 - 0.025f), -depth / 2, 0));
            if (!hazard) return;
            // edgeHazard: şerit dokusu len × 3 tekrar (GLB'de 9)
            foreach (var s in Signs) g.Put(2, false, Geo.Box(len + 0.12f, 0.006f, 0.07f, len / 3f), P(0, 0.004f, s * (0.9f / 2 + 0.085f)));
        }

        static void Trench(Group g)
        {
            float len = g.Len, depth = 0.26f;
            g.Put(0, false, Geo.Box(len, 0.02f, 0.9f), P(0, -depth, 0));
            foreach (var s in Signs) g.Put(1, true, Geo.Box(len, depth, 0.05f), P(0, -depth / 2, s * 0.475f));
            foreach (var s in Signs) g.Put(1, true, Geo.Box(0.05f, depth, 0.9f), P(s * (len / 2 - 0.025f), -depth / 2, 0));
            foreach (var z in new[] { -0.2f, 0.18f })
            {
                g.Put(2, true, Geo.Box(len - 0.1f, 0.012f, 0.26f), P(0, -depth + 0.09f, z));
                foreach (var s in Signs) g.Put(2, true, Geo.Box(len - 0.1f, 0.04f, 0.01f), P(0, -depth + 0.11f, z + s * 0.13f));
            }
            for (int i = 0; i < 5; i++)
            {
                float z = -0.29f + i * 0.045f + (i > 2 ? 0.3f : 0), y = -depth + 0.13f + (i % 2) * 0.03f;
                var pts = new Vector3[13];
                for (int k = 0; k <= 12; k++)
                    pts[k] = new Vector3(-len / 2 + 0.05f + (k / 12f) * (len - 0.1f), y + Mathf.Sin(k * 1.3f + i) * 0.012f, z + Mathf.Cos(k * 0.9f + i) * 0.01f);
                g.Put(3 + i, true, Geo.Tube(pts, 48, 0.022f, 8), Matrix4x4.identity);
            }
            foreach (var s in Signs) g.Put(8, false, Geo.Box(len + 0.12f, 0.006f, 0.07f, len / 3f), P(0, 0.004f, s * 0.535f));
            foreach (var s in Signs) g.Put(9, false, Geo.Box(0.07f, 0.006f, 1.0f), P(s * (len / 2 + 0.035f), 0.004f, 0));
            var grate = P(len / 2 - 0.5f, 0.02f, 0) * R(0, 0.08f, 0);
            for (int i = 0; i < 9; i++) g.Put(10, true, Geo.Box(0.02f, 0.025f, 0.86f), grate * P(-0.4f + i * 0.1f, 0, 0));
            foreach (var z in new[] { -0.4f, 0f, 0.4f }) g.Put(10, true, Geo.Box(0.84f, 0.02f, 0.02f), grate * P(0, 0.005f, z));
        }

        static void CraneRail(Group g)
        {
            float len = g.Len;
            Shell(g, 0.22f, true);
            int head = 4;
            foreach (var z in new[] { -0.2f, 0.2f })
            {
                g.Put(3, true, Geo.Box(len - 0.08f, 0.05f, 0.05f), P(0, -0.17f, z));
                g.Put(3, true, Geo.Box(len - 0.08f, 0.02f, 0.09f), P(0, -0.2f, z));
                g.Put(head++, true, Geo.Box(len - 0.08f, 0.018f, 0.08f), P(0, -0.137f, z));
            }
            for (int i = 0; i < len * 4; i++) g.Put(6, true, Geo.Box(0.06f, 0.03f, 0.66f), P(-len / 2 + 0.12f + i * 0.25f, -0.215f, 0));
        }

        static void Sawdust(Group g)
        {
            float len = g.Len;
            Shell(g, 0.22f, true);
            var r = Rng(g.Length);
            for (int i = 0; i < len * 3; i++)
            {
                float radius = 0.12f + r() * 0.1f, x = -len / 2 + 0.2f + r() * (len - 0.4f), z = (r() - 0.5f) * 0.6f;
                g.Put(3, false, Geo.Sphere(radius, 12, 8), Matrix4x4.TRS(new Vector3(x, -0.2f, z), Quaternion.identity, new Vector3(1.6f, 0.35f, 1.1f)));
            }
            g.Put(4, true, Geo.Box(len - 0.3f, 0.005f, 0.06f), P(0, -0.12f, -0.18f));
            g.Put(4, true, Geo.Box(len - 0.3f, 0.005f, 0.06f), P(0, -0.12f, 0.18f));
            foreach (var sx in Signs) g.Put(4, true, Geo.Torus(0.18f, 0.012f, 6, 20, PI), P(sx * (len / 2 - 0.15f), -0.12f, 0) * R(PI / 2, 0, sx > 0 ? -PI / 2 : PI / 2));
        }

        static void Pipes(Group g)
        {
            float len = g.Len;
            Shell(g, 0.24f, true);
            foreach (var (y, z, rad) in new[] { (-0.14f, -0.2f, 0.08f), (-0.14f, 0.05f, 0.08f), (-0.15f, 0.27f, 0.06f) })
            {
                g.Put(3, true, Geo.Cylinder(rad, rad, len - 0.1f, 14), P(0, y, z) * R(0, 0, PI / 2));
                for (int i = 0; i < len; i++) g.Put(4, true, Geo.Cylinder(rad * 1.3f, rad * 1.3f, 0.03f, 14), P(-len / 2 + 0.5f + i, y, z) * R(0, 0, PI / 2));
            }
        }

        static void HeatedPipe(Group g)
        {
            float len = g.Len;
            Shell(g, 0.22f, true);
            g.Put(3, true, Geo.Cylinder(0.07f, 0.07f, len - 0.1f, 14), P(0, -0.13f, 0) * R(0, 0, PI / 2));
            int n = g.Length * 40;
            var pts = new Vector3[n + 1];
            for (int k = 0; k <= n; k++)
            {
                float t = k / (float)n;
                pts[k] = new Vector3(-len / 2 + 0.05f + t * (len - 0.1f), -0.13f + Mathf.Sin(t * len * 30) * 0.075f, Mathf.Cos(t * len * 30) * 0.075f);
            }
            g.Put(4, true, Geo.Tube(pts, g.Length * 160, 0.012f, 6), Matrix4x4.identity);
        }

        static void Hoses(Group g)
        {
            float len = g.Len;
            Shell(g, 0.22f, true);
            int flange = 5;
            foreach (var (z, y, rad) in new[] { (-0.24f, -0.155f, 0.06f), (-0.06f, -0.165f, 0.055f), (0.12f, -0.155f, 0.06f), (0.29f, -0.17f, 0.045f) })
            {
                var pts = new Vector3[17];
                for (int k = 0; k <= 16; k++)
                {
                    float t = k / 16f;
                    pts[k] = new Vector3(-len / 2 + 0.07f + t * (len - 0.14f), y + Mathf.Sin(t * PI * len * 0.7f + z * 9) * 0.012f, z + Mathf.Sin(t * 5 + z * 7) * 0.015f);
                }
                g.Put(3, true, Geo.Tube(pts, g.Length * 12, rad, 10), Matrix4x4.identity);
                g.Put(4, true, Geo.Cylinder(rad * 0.55f, rad * 0.55f, 0.02f, 14), P(-len / 2 + 0.06f, y, z) * R(0, 0, PI / 2));
                g.Put(flange++, true, Geo.Cylinder(rad * 1.02f, rad * 1.02f, 0.03f, 14), P(-len / 2 + 0.085f, y, z) * R(0, 0, PI / 2));
            }
            for (int i = 1; i < len; i++) g.Put(9, true, Geo.Box(0.05f, 0.03f, 0.86f), P(-len / 2 + i, -0.09f, 0));
        }

        static void GuideRail(Group g)
        {
            float len = g.Len;
            Shell(g, 0.24f, false);
            int n = Mathf.RoundToInt(len * 3);
            for (int i = 0; i < n; i++) g.Put(2, true, Geo.Box(0.1f, 0.04f, 0.7f), P(-len / 2 + 0.17f + i * (len - 0.34f) / Mathf.Max(1, n - 1), -0.21f, 0));
            foreach (var s in Signs)
            {
                g.Put(3, true, Geo.Box(len - 0.06f, 0.05f, 0.035f), P(0, -0.17f, s * 0.22f));
                g.Put(3, true, Geo.Box(len - 0.06f, 0.012f, 0.07f), P(0, -0.19f, s * 0.22f));
            }
        }

        static void Grate(Group g)
        {
            float len = g.Len;
            Shell(g, 0.3f, false);
            g.Put(2, false, Geo.Plane(len - 0.1f, 0.84f, len / 3f), P(0, -0.2f, 0) * R(-PI / 2, 0, 0));
            g.Put(3, false, Geo.Plane(len - 0.06f, 0.88f, len / 3f), P(0, -0.02f, 0) * R(-PI / 2, 0, 0));
        }

        static void CableChain(Group g)
        {
            float len = g.Len;
            Shell(g, 0.24f, false);
            int n = Mathf.RoundToInt(len * 8);
            for (int i = 0; i < n; i++) g.Put(2, true, Geo.RoundedBox(0.1f, 0.07f, 0.2f, 0.015f), P(-len / 2 + 0.07f + i * 0.125f, -0.12f, 0.05f));
            var zs = new[] { 0.17f, 0.21f, 0.25f };
            for (int k = 0; k < 3; k++) g.Put(3 + k, true, Geo.Cylinder(0.012f, 0.012f, len - 0.1f, 8), P(0, -0.07f, zs[k] - 0.21f + 0.05f) * R(0, 0, PI / 2));
        }

        // ------------------------------------------------------------------ yardımcılar
        static Matrix4x4 P(float x, float y, float z) => Matrix4x4.Translate(new Vector3(x, y, z));

        /// <summary>three.js Euler (XYZ sırası): Rx · Ry · Rz.</summary>
        static Matrix4x4 R(float x, float y, float z) =>
            Matrix4x4.Rotate(Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(y * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(z * Mathf.Rad2Deg, Vector3.forward));

        /// <summary>Tasarımın rtex.js rng'si (xorshift32; tohum × 2654435761).</summary>
        static Func<float> Rng(int seed)
        {
            uint s = unchecked((uint)seed * 2654435761u);
            if (s == 0) s = 1;
            return () =>
            {
                s ^= s << 13; s ^= s >> 17; s ^= s << 5;
                return (float)(s / 4294967296.0);
            };
        }

        /// <summary>Kanalın parçaları: yuva ve gölge başına alt ağ.</summary>
        sealed class Group
        {
            public readonly int Length;
            public readonly float Len;
            readonly SortedDictionary<(bool casts, int slot), Geo> parts = new SortedDictionary<(bool, int), Geo>();

            public Group(int length) { Length = length; Len = length; }

            public void Put(int slot, bool casts, Geo geo, Matrix4x4 m)
            {
                if (!parts.TryGetValue((casts, slot), out var into)) parts[(casts, slot)] = into = new Geo();
                into.Append(geo, m);
            }

            public RaidRuleMesh.Part Join(string name, bool casts)
            {
                var list = parts.Where(p => p.Key.casts == casts).ToList();
                if (list.Count == 0) return null;
                var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
                var tris = new List<int>[list.Count];
                for (int i = 0; i < list.Count; i++)
                {
                    int from = v.Count;
                    var geo = list[i].Value;
                    // Tasarımın ekseni (z güney) → tahtanın (z kuzey); sarım da döner
                    v.AddRange(geo.V.Select(p => new Vector3(p.x, p.y, -p.z)));
                    n.AddRange(geo.N.Select(p => new Vector3(p.x, p.y, -p.z)));
                    uv.AddRange(geo.Uv);
                    tris[i] = new List<int>(geo.T.Count);
                    for (int t = 0; t < geo.T.Count; t += 3) { tris[i].Add(geo.T[t] + from); tris[i].Add(geo.T[t + 2] + from); tris[i].Add(geo.T[t + 1] + from); }
                }
                var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave, subMeshCount = list.Count };
                if (v.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
                for (int i = 0; i < list.Count; i++) mesh.SetTriangles(tris[i], i);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                return new RaidRuleMesh.Part { Name = name, Mesh = mesh, Slots = list.Select(p => p.Key.slot).ToArray(), Casts = casts };
            }
        }

        /// <summary>three.js geometrisi (tasarımın ekseninde, ön yüz saat yönünün tersi). Add three'nin UV'sini alır, glTFast'ın içe aktardığı hâliyle (u, 1 − v) yazar.</summary>
        sealed class Geo
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<int> T = new List<int>();

            int Add(Vector3 p, Vector3 n, float u, float v) { V.Add(p); N.Add(n); Uv.Add(new Vector2(u, 1 - v)); return V.Count - 1; }
            void Face(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }

            public void Append(Geo g, Matrix4x4 m)
            {
                int from = V.Count;
                var nm = m.inverse.transpose;
                bool flip = m.determinant < 0;
                V.AddRange(g.V.Select(p => m.MultiplyPoint3x4(p)));
                N.AddRange(g.N.Select(p => nm.MultiplyVector(p).normalized));
                Uv.AddRange(g.Uv);
                for (int t = 0; t < g.T.Count; t += 3)
                {
                    if (flip) { T.Add(g.T[t] + from); T.Add(g.T[t + 2] + from); T.Add(g.T[t + 1] + from); }
                    else { T.Add(g.T[t] + from); T.Add(g.T[t + 1] + from); T.Add(g.T[t + 2] + from); }
                }
            }

            // BoxGeometry'nin buildPlane'i (u, v, w eksen; udir, vdir; genişlik, yükseklik, derinlik; bölme)
            void BuildPlane(int u, int v, int w, float udir, float vdir, float width, float height, float depth, int gx, int gy, float su)
            {
                int start = V.Count;
                for (int iy = 0; iy <= gy; iy++)
                {
                    float y = iy * height / gy - height / 2;
                    for (int ix = 0; ix <= gx; ix++)
                    {
                        float x = ix * width / gx - width / 2;
                        var p = Vector3.zero; p[u] = x * udir; p[v] = y * vdir; p[w] = depth / 2;
                        var n = Vector3.zero; n[w] = depth > 0 ? 1 : -1;
                        Add(p, n, ix / (float)gx * su, 1 - iy / (float)gy);
                    }
                }
                for (int iy = 0; iy < gy; iy++)
                    for (int ix = 0; ix < gx; ix++)
                    {
                        int a = start + ix + (gx + 1) * iy, b = start + ix + (gx + 1) * (iy + 1), c = start + ix + 1 + (gx + 1) * (iy + 1), d = start + ix + 1 + (gx + 1) * iy;
                        Face(a, b, d); Face(b, c, d);
                    }
            }

            /// <summary>BoxGeometry; <paramref name="su"/> U'nun çarpanı (boya göre tekrar eden doku).</summary>
            public static Geo Box(float w, float h, float d, float su = 1, int seg = 1)
            {
                var g = new Geo();
                g.BuildPlane(2, 1, 0, -1, -1, d, h, w, seg, seg, su);
                g.BuildPlane(2, 1, 0, 1, -1, d, h, -w, seg, seg, su);
                g.BuildPlane(0, 2, 1, 1, 1, w, d, h, seg, seg, su);
                g.BuildPlane(0, 2, 1, 1, -1, w, d, -h, seg, seg, su);
                g.BuildPlane(0, 1, 2, 1, -1, w, h, d, seg, seg, su);
                g.BuildPlane(0, 1, 2, -1, -1, w, h, -d, seg, seg, su);
                return g;
            }

            /// <summary>PlaneGeometry (xy düzleminde, normal +z).</summary>
            public static Geo Plane(float w, float h, float su = 1)
            {
                var g = new Geo();
                for (int iy = 0; iy <= 1; iy++)
                    for (int ix = 0; ix <= 1; ix++)
                        g.Add(new Vector3(ix * w - w / 2, -(iy * h - h / 2), 0), Vector3.forward, ix * su, 1 - iy);
                g.Face(0, 2, 1); g.Face(2, 3, 1);
                return g;
            }

            /// <summary>CylinderGeometry (y ekseninde, bir kat, kapaklı).</summary>
            public static Geo Cylinder(float rt, float rb, float h, int seg)
            {
                var g = new Geo();
                float slope = (rb - rt) / h;
                for (int y = 0; y <= 1; y++)
                {
                    float radius = y * (rb - rt) + rt;
                    for (int x = 0; x <= seg; x++)
                    {
                        float u = x / (float)seg, th = u * 2 * PI, sin = Mathf.Sin(th), cos = Mathf.Cos(th);
                        g.Add(new Vector3(radius * sin, -y * h + h / 2, radius * cos), new Vector3(sin, slope, cos).normalized, u, 1 - y);
                    }
                }
                for (int x = 0; x < seg; x++)
                {
                    int a = x, b = seg + 1 + x, c = seg + 1 + x + 1, d = x + 1;
                    g.Face(a, b, d); g.Face(b, c, d);
                }
                foreach (bool top in new[] { true, false })
                {
                    float radius = top ? rt : rb, sign = top ? 1 : -1;
                    if (radius <= 0) continue;
                    int centre = g.V.Count;
                    for (int x = 1; x <= seg; x++) g.Add(new Vector3(0, h / 2 * sign, 0), new Vector3(0, sign, 0), 0.5f, 0.5f);
                    int rim = g.V.Count;
                    for (int x = 0; x <= seg; x++)
                    {
                        float th = x / (float)seg * 2 * PI, cos = Mathf.Cos(th), sin = Mathf.Sin(th);
                        g.Add(new Vector3(radius * sin, h / 2 * sign, radius * cos), new Vector3(0, sign, 0), cos * 0.5f + 0.5f, sin * 0.5f * sign + 0.5f);
                    }
                    for (int x = 0; x < seg; x++)
                    {
                        int c = centre + x, i = rim + x;
                        if (top) g.Face(i, i + 1, c); else g.Face(i + 1, i, c);
                    }
                }
                return g;
            }

            /// <summary>SphereGeometry (tam küre).</summary>
            public static Geo Sphere(float r, int ws, int hs)
            {
                var g = new Geo();
                var grid = new int[hs + 1, ws + 1];
                for (int iy = 0; iy <= hs; iy++)
                {
                    float v = iy / (float)hs, off = iy == 0 ? 0.5f / ws : iy == hs ? -0.5f / ws : 0;
                    for (int ix = 0; ix <= ws; ix++)
                    {
                        float u = ix / (float)ws;
                        var p = new Vector3(-r * Mathf.Cos(u * 2 * PI) * Mathf.Sin(v * PI), r * Mathf.Cos(v * PI), r * Mathf.Sin(u * 2 * PI) * Mathf.Sin(v * PI));
                        grid[iy, ix] = g.Add(p, p.normalized, u + off, 1 - v);
                    }
                }
                for (int iy = 0; iy < hs; iy++)
                    for (int ix = 0; ix < ws; ix++)
                    {
                        int a = grid[iy, ix + 1], b = grid[iy, ix], c = grid[iy + 1, ix], d = grid[iy + 1, ix + 1];
                        if (iy != 0) g.Face(a, b, d);
                        if (iy != hs - 1) g.Face(b, c, d);
                    }
                return g;
            }

            /// <summary>TorusGeometry (xy düzleminde, yay <paramref name="arc"/>).</summary>
            public static Geo Torus(float radius, float tube, int rs, int ts, float arc)
            {
                var g = new Geo();
                for (int j = 0; j <= rs; j++)
                    for (int i = 0; i <= ts; i++)
                    {
                        float u = i / (float)ts * arc, v = j / (float)rs * 2 * PI;
                        var p = new Vector3((radius + tube * Mathf.Cos(v)) * Mathf.Cos(u), (radius + tube * Mathf.Cos(v)) * Mathf.Sin(u), tube * Mathf.Sin(v));
                        var c = new Vector3(radius * Mathf.Cos(u), radius * Mathf.Sin(u), 0);
                        g.Add(p, (p - c).normalized, i / (float)ts, j / (float)rs);
                    }
                for (int j = 1; j <= rs; j++)
                    for (int i = 1; i <= ts; i++)
                    {
                        int a = (ts + 1) * j + i - 1, b = (ts + 1) * (j - 1) + i - 1, c = (ts + 1) * (j - 1) + i, d = (ts + 1) * j + i;
                        g.Face(a, b, d); g.Face(b, c, d);
                    }
                return g;
            }

            /// <summary>RoundedBoxGeometry (iki bölme; yarıçap en kısa yarı kenarı geçmez). UV'siz (malzemesi dokusuz).</summary>
            public static Geo RoundedBox(float w, float h, float d, float r)
            {
                r = Mathf.Min(r, w / 2, h / 2, d / 2);
                const int seg = 5;
                var unit = Box(1, 1, 1, 1, seg);
                var g = new Geo();
                var core = new Vector3(w, h, d) / 2 - Vector3.one * r;
                for (int i = 0; i < unit.V.Count; i++)
                {
                    var p = unit.V[i];
                    var s = new Vector3(Mathf.Sign(p.x), Mathf.Sign(p.y), Mathf.Sign(p.z));
                    var n = (p - s * (0.5f / seg)).normalized;
                    g.Add(Vector3.Scale(core, s) + n * r, n, 0, 1);
                }
                g.T.AddRange(unit.T);
                return g;
            }

            /// <summary>TubeGeometry (CatmullRomCurve3, merkezcil; açık uçlu): yay boyuna eşit adımlı noktalar, Frenet çatısı.</summary>
            public static Geo Tube(Vector3[] pts, int segments, float radius, int radial)
            {
                var curve = new CatmullRom(pts);
                var tangents = new Vector3[segments + 1]; var normals = new Vector3[segments + 1]; var binormals = new Vector3[segments + 1];
                for (int i = 0; i <= segments; i++) tangents[i] = curve.TangentAt(i / (float)segments);
                float min = float.MaxValue; var normal = Vector3.zero;
                var t0 = tangents[0];
                if (Mathf.Abs(t0.x) <= min) { min = Mathf.Abs(t0.x); normal = Vector3.right; }
                if (Mathf.Abs(t0.y) <= min) { min = Mathf.Abs(t0.y); normal = Vector3.up; }
                if (Mathf.Abs(t0.z) <= min) normal = Vector3.forward;
                var vec = Vector3.Cross(t0, normal).normalized;
                normals[0] = Vector3.Cross(t0, vec); binormals[0] = Vector3.Cross(t0, normals[0]);
                for (int i = 1; i <= segments; i++)
                {
                    normals[i] = normals[i - 1]; binormals[i] = binormals[i - 1];
                    vec = Vector3.Cross(tangents[i - 1], tangents[i]);
                    if (vec.magnitude > 1e-12f)
                    {
                        vec.Normalize();
                        float theta = Mathf.Acos(Mathf.Clamp(Vector3.Dot(tangents[i - 1], tangents[i]), -1, 1));
                        normals[i] = Matrix4x4.Rotate(Quaternion.AngleAxis(theta * Mathf.Rad2Deg, vec)).MultiplyVector(normals[i]);
                    }
                    binormals[i] = Vector3.Cross(tangents[i], normals[i]);
                }
                var g = new Geo();
                for (int i = 0; i <= segments; i++)
                {
                    var p = curve.PointAt(i / (float)segments);
                    for (int j = 0; j <= radial; j++)
                    {
                        float v = j / (float)radial * 2 * PI, sin = Mathf.Sin(v), cos = -Mathf.Cos(v);
                        var n = (cos * normals[i] + sin * binormals[i]).normalized;
                        g.Add(p + radius * n, n, i / (float)segments, j / (float)radial);
                    }
                }
                for (int j = 1; j <= segments; j++)
                    for (int i = 1; i <= radial; i++)
                    {
                        int a = (radial + 1) * (j - 1) + (i - 1), b = (radial + 1) * j + (i - 1), c = (radial + 1) * j + i, d = (radial + 1) * (j - 1) + i;
                        g.Face(a, b, d); g.Face(b, c, d);
                    }
                return g;
            }
        }

        /// <summary>three.js CatmullRomCurve3 (centripetal) ve Curve'ün yay boyu eşlemesi (200 bölme).</summary>
        sealed class CatmullRom
        {
            readonly Vector3[] p;
            readonly float[] lengths;
            const int Divisions = 200;

            public CatmullRom(Vector3[] points)
            {
                p = points;
                lengths = new float[Divisions + 1];
                var last = Point(0);
                for (int i = 1; i <= Divisions; i++) { var cur = Point(i / (float)Divisions); lengths[i] = lengths[i - 1] + Vector3.Distance(cur, last); last = cur; }
            }

            public Vector3 Point(float t)
            {
                int l = p.Length;
                float q = (l - 1) * t;
                int i = Mathf.FloorToInt(q);
                float w = q - i;
                if (w == 0 && i == l - 1) { i = l - 2; w = 1; }
                var p0 = i > 0 ? p[i - 1] : 2 * p[0] - p[1];
                var p1 = p[i]; var p2 = p[i + 1];
                var p3 = i + 2 < l ? p[i + 2] : 2 * p[l - 1] - p[l - 2];
                float dt0 = Mathf.Pow((p0 - p1).sqrMagnitude, 0.25f), dt1 = Mathf.Pow((p1 - p2).sqrMagnitude, 0.25f), dt2 = Mathf.Pow((p2 - p3).sqrMagnitude, 0.25f);
                if (dt1 < 1e-4f) dt1 = 1;
                if (dt0 < 1e-4f) dt0 = dt1;
                if (dt2 < 1e-4f) dt2 = dt1;
                return new Vector3(Calc(p0.x, p1.x, p2.x, p3.x, dt0, dt1, dt2, w), Calc(p0.y, p1.y, p2.y, p3.y, dt0, dt1, dt2, w), Calc(p0.z, p1.z, p2.z, p3.z, dt0, dt1, dt2, w));
            }

            static float Calc(float x0, float x1, float x2, float x3, float dt0, float dt1, float dt2, float t)
            {
                float t1 = ((x1 - x0) / dt0 - (x2 - x0) / (dt0 + dt1) + (x2 - x1) / dt1) * dt1;
                float t2 = ((x2 - x1) / dt1 - (x3 - x1) / (dt1 + dt2) + (x3 - x2) / dt2) * dt1;
                float c0 = x1, c1 = t1, c2 = -3 * x1 + 3 * x2 - 2 * t1 - t2, c3 = 2 * x1 - 2 * x2 + t1 + t2;
                return c0 + c1 * t + c2 * t * t + c3 * t * t * t;
            }

            float UtoT(float u)
            {
                float target = u * lengths[Divisions];
                int lo = 0, hi = Divisions;
                while (lo <= hi)
                {
                    int i = lo + (hi - lo) / 2;
                    float c = lengths[i] - target;
                    if (c < 0) lo = i + 1; else if (c > 0) hi = i - 1; else { hi = i; break; }
                }
                int k = hi;
                if (k < 0) return 0;
                if (lengths[k] == target || k >= Divisions) return k / (float)Divisions;
                float before = lengths[k], seg = lengths[k + 1] - before;
                return (k + (target - before) / seg) / Divisions;
            }

            public Vector3 PointAt(float u) => Point(UtoT(u));

            public Vector3 TangentAt(float u)
            {
                float t = UtoT(u), t1 = Mathf.Max(0, t - 1e-4f), t2 = Mathf.Min(1, t + 1e-4f);
                return (Point(t2) - Point(t1)).normalized;
            }
        }
    }
}
