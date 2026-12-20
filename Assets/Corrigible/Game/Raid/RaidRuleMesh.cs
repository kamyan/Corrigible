using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Boyu odaya göre değişen kural nesnelerinin ağları (Ek 5 · Ek5-G2a): döküm oluğu, su havuzu, yürüyen yol ve söndürme bulutu. Biçim
    /// tasarımın kodundan (kaynak/three/sk.js <c>trough</c>, <c>pool</c>, <c>walkway</c>; sk2.js <c>cloud</c>): aynı kutular, düzlemler, silindirler
    /// ve küreler, aynı köşe ve UV düzeni. Ölçekleme yok: boy uzayınca dokular karo başına aynı yoğunlukta sürer, uçlar yalnız iki başta.
    /// <para>Koordinatlar tasarımınkiyle kurulur (x doğu, z güney) ve ağa yazılırken tahtanınkine çevrilir (z kuzey). UV'ler malzemenin doku
    /// ölçeğine (<c>_BaseMap</c> tiling) bölünür: GLB'nin malzemesi olduğu gibi kullanılır. Sabit boylu GLB'ler (4 kare oluk ve bant, 2 × 3 havuz,
    /// artı bulut) kurucunun test kâhinidir (RaidRuleModelTests).</para>
    /// <para>Ağlar biçimin anahtarıyla saklanır ve paylaşılır (aynı boy bir kez kurulur), sahneye ya da varlığa yazılmaz (<see cref="RaidMeshCache"/>).</para>
    /// </summary>
    public static class RaidRuleMesh
    {
        /// <summary>Bir renderer'lık ağ: alt ağ başına malzemenin yuvası (nesnenin malzeme listesindeki sırası) ve gölge düşürüp düşürmediği.</summary>
        public sealed class Part
        {
            public string Name;
            public Mesh Mesh;
            public int[] Slots;
            public bool Casts;
        }

        // ------------------------------------------------------------------ ölçüler (tasarımın sayıları, birim = kare)
        const float TroughDepth = 0.2f, MeltY = -0.07f;
        const float PoolDepth = 0.22f, WaterY = -0.06f, PoolWall = 0.05f, RimOut = 0.045f, RimIn = 0.025f;
        /// <summary>Havuz dokularının karo başına düzeni, 2 × 3 havuzdan: duvar ve su dokusu iki kare eninde, su üç kare boyunda.</summary>
        const float WallPeriod = 2f, WaterPeriodX = 2f, WaterPeriodZ = 3f, RimPeriod = 2.1f;

        /// <summary>Ek5-G5: ağlar <see cref="RaidMeshCache"/>'te (domain reload'dan önce yok edilir, açık tahta tarifle yeniden kurulanı alır).</summary>
        static Part[] Cached(string key, string kind, int[] ints, float[] floats, Func<Part[]> build) =>
            RaidMeshCache.Get(key, new RaidMeshCache.Recipe { kind = kind, ints = ints, floats = floats }, build);

        static string Key(string shape, IEnumerable<Vector2> tiling)
        {
            var sb = new StringBuilder(shape);
            foreach (var t in tiling) sb.Append('|').Append(t.x.ToString("R")).Append(',').Append(t.y.ToString("R"));
            return sb.ToString();
        }

        // ------------------------------------------------------------------ döküm oluğu
        /// <summary>Oluk: yuvalar 0 uzun duvar (tuğla), 1 uç duvar, 2 eriyik, 3 kenar demiri. Merkezi orijinde, +x boyunca <paramref name="length"/> kare.</summary>
        public static Part[] Trough(int length, IReadOnlyList<Vector2> tiling) => Cached(Key("oluk " + length, tiling), "oluk", new[] { length }, RaidMeshCache.Flat(tiling), () =>
        {
            float len = length, half = len / 2;
            var wall = new Builder(); var end = new Builder(); var melt = new Builder(); var rim = new Builder();
            var brick = Repeat(len, 1, tiling[0]);
            foreach (float s in Signs) wall.Box(len, TroughDepth, 0.06f, new Vector3(0, -TroughDepth / 2, s * 0.47f), brick);
            foreach (float s in Signs) end.Box(0.06f, TroughDepth, 0.94f, new Vector3(s * (half - 0.03f), -TroughDepth / 2, 0), Repeat(1, 1, tiling[1]));
            melt.Floor(-half + 0.05f, half - 0.05f, -0.43f, 0.43f, MeltY, Repeat(len / 2, 1, tiling[2]));
            foreach (float s in Signs)
            {
                rim.Box(len + 0.06f, 0.03f, 0.07f, new Vector3(0, 0.012f, s * 0.5f));
                for (int i = 1; i < length; i++) rim.Box(0.05f, 0.035f, 0.08f, new Vector3(-half + i, 0.03f, s * 0.5f));
            }
            foreach (float s in Signs) rim.Box(0.07f, 0.03f, 1.06f, new Vector3(s * (half + 0.03f), 0.012f, 0));
            return new[]
            {
                Join("Oluk", true, (0, wall), (1, end), (3, rim)),
                Join("Oluk eriyiği", false, (2, melt)),
            };
        });

        // ------------------------------------------------------------------ yürüyen yol
        /// <summary>Bant: yuvalar 0 kayış, 1 alüminyum eşik, 2 cam korkuluk, 3 küpeşte ve dikmeler, 4 uç tarağı. İlk karenin merkezi orijinde, +x
        /// boyunca <paramref name="length"/> kare; <paramref name="flow"/> −1 akışın −x'e olduğunu söyler (kayışın oku döner).</summary>
        public static Part[] Walkway(int length, int flow, IReadOnlyList<Vector2> tiling) => Cached(Key("bant " + length + " " + flow, tiling), "bant", new[] { length, flow }, RaidMeshCache.Flat(tiling), () =>
        {
            float len = length, x0 = -0.5f, x1 = len - 0.5f, cx = (x0 + x1) / 2;
            var belt = new Builder(); var sill = new Builder(); var glass = new Builder(); var rail = new Builder(); var comb = new Builder();
            belt.Floor(x0 + 0.02f, x1 - 0.02f, -0.4f, 0.4f, 0.003f, Repeat(len, 1, tiling[0]), flow < 0);
            foreach (float s in Signs)
            {
                float z = s * 0.448f;
                sill.Box(len - 0.04f, 0.03f, 0.05f, new Vector3(cx, 0.015f, z));
                glass.Box(len - 0.32f, 0.12f, 0.012f, new Vector3(cx, 0.095f, z));
                rail.RoundedBox(len - 0.32f, 0.026f, 0.034f, 0.012f, new Vector3(cx, 0.168f, z));
                rail.CylinderZ(0.08f, 0.034f, 20, new Vector3(x0 + 0.16f, 0.095f, z));
                rail.CylinderZ(0.08f, 0.034f, 20, new Vector3(x1 - 0.16f, 0.095f, z));
            }
            comb.Box(0.11f, 0.012f, 0.84f, new Vector3(x0 + 0.055f, 0.006f, 0), Repeat(1, 1, tiling[4]), true);
            comb.Box(0.11f, 0.012f, 0.84f, new Vector3(x1 - 0.055f, 0.006f, 0), Repeat(1, 1, tiling[4]));
            return new[]
            {
                Join("Bant", true, (1, sill), (3, rail), (4, comb)),
                Join("Bant kayışı", false, (0, belt)),
                Join("Bant camı", false, (2, glass)),
            };
        });

        // ------------------------------------------------------------------ su havuzu
        /// <summary>
        /// Havuz: yuvalar 0 perçinli duvar, 1 taban, 2 su, 3 kenar. <paramref name="cells"/> su kareleri (Core x, y; herhangi bitişik biçim);
        /// orijin, kutusunun (en küçük x, en küçük y) köşesinin kare merkezi. Dış köşede duvar ve kenar tasarımdaki gibi üst üste biner, iç köşede
        /// iki duvar ve iki kenar birbirine uzar: boşluk kalmaz. Su dokusu 2 × 3 karede bir aynalanır: ek yeri görünmez.
        /// </summary>
        public static Part[] Pool(IEnumerable<(int x, int y)> cells, IReadOnlyList<Vector2> tiling)
        {
            var set = new HashSet<(int x, int y)>(cells);
            int ux = int.MaxValue, uy = int.MaxValue;
            foreach (var c in set) { ux = Math.Min(ux, c.x); uy = Math.Min(uy, c.y); }
            var local = new HashSet<(int x, int y)>();
            foreach (var c in set) local.Add((c.x - ux, c.y - uy));
            var sorted = new List<(int x, int y)>(local);
            sorted.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            var flat = new List<int>();
            foreach (var c in sorted) { flat.Add(c.x); flat.Add(c.y); }
            return Cached(Key("havuz " + string.Join(" ", sorted), tiling), "havuz", flat.ToArray(), RaidMeshCache.Flat(tiling), () =>
            {
                var wall = new Builder(); var floor = new Builder(); var water = new Builder(); var rim = new Builder();
                bool Wet(int x, int y) => local.Contains((x, y));
                foreach (var (x, y) in sorted)
                {
                    // Taban ve su: kare kare, kıyıda 0,03 içeride (tasarımın w − 0,06'sı)
                    float a = x - 0.5f, b = y - 0.5f;
                    float l = Wet(x - 1, y) ? 0 : 0.03f, r = Wet(x + 1, y) ? 0 : 0.03f, n = Wet(x, y - 1) ? 0 : 0.03f, s = Wet(x, y + 1) ? 0 : 0.03f;
                    floor.Floor(a + l, a + 1 - r, b + n, b + 1 - s, -PoolDepth + 0.005f, (u, v) => Over(u, 1 - v, tiling[1]), false, l, 1 - r, n, 1 - s);
                    float m0 = x, m1 = y;
                    water.Floor(a + l, a + 1 - r, b + n, b + 1 - s, WaterY,
                        (u, v) => Over(Mirror((m0 + u) / WaterPeriodX), 1 - Mirror((m1 + 1 - v) / WaterPeriodZ), tiling[2]), false, l, 1 - r, n, 1 - s);
                }
                // Kıyılar: düz parçalar hâlinde duvar (içeride) ve kenar (dışarı taşar). dz: −1 kuzey kıyısı, +1 güney; dx: −1 batı, +1 doğu
                foreach (var e in Shores(local))
                {
                    float len = e.b - e.a, w0 = e.a - (e.innerA ? PoolWall : 0), w1 = e.b + (e.innerB ? PoolWall : 0);
                    float r0 = e.a - (e.innerA ? RimIn : PoolWall), r1 = e.b + (e.innerB ? RimIn : PoolWall);
                    float wc = e.at - e.side * PoolWall / 2, rc = e.at + e.side * (RimOut - RimIn) / 2;
                    // Duvarın perçin dokusu havuzun köşesinden sayılan karelerle sürer (iki karede bir)
                    UvMap wallUv = (u, v) => Over((w0 + 0.5f + (w1 - w0) * u) / WallPeriod, v, tiling[0]);
                    UvMap rimUv = (u, v) => Over((r1 - r0) / RimPeriod * u, v, tiling[3]);
                    if (e.alongX)
                    {
                        wall.Box(w1 - w0, PoolDepth, PoolWall, new Vector3((w0 + w1) / 2, -PoolDepth / 2, wc), wallUv);
                        rim.Box(r1 - r0, 0.05f, RimOut + RimIn, new Vector3((r0 + r1) / 2, 0.02f, rc), rimUv);
                    }
                    else
                    {
                        wall.Box(PoolWall, PoolDepth, w1 - w0, new Vector3(wc, -PoolDepth / 2, (w0 + w1) / 2), wallUv);
                        rim.Box(RimOut + RimIn, 0.05f, r1 - r0, new Vector3(rc, 0.02f, (r0 + r1) / 2), rimUv);
                    }
                }
                return new[]
                {
                    Join("Havuz", true, (0, wall), (1, floor), (3, rim)),
                    Join("Havuz suyu", false, (2, water)),
                };
            });
        }

        /// <summary>Havuzun kıyıları: her yönde bitişik karelerin düz kenarı tek parça. at: kenarın yeri (kare merkezleri tam sayı), a–b: boyu, side:
        /// suyun dışına bakan yön, innerA/innerB: uç iç (girintili) köşede mi.</summary>
        static List<(bool alongX, float at, float a, float b, int side, bool innerA, bool innerB)> Shores(HashSet<(int x, int y)> cells)
        {
            var list = new List<(bool, float, float, float, int, bool, bool)>();
            int mx = 0, my = 0;
            foreach (var c in cells) { mx = Math.Max(mx, c.x); my = Math.Max(my, c.y); }
            foreach (int side in new[] { -1, 1 })
            {
                for (int y = 0; y <= my; y++)
                    for (int x = 0; x <= mx; x++)
                    {
                        if (!Shore(x, y)) continue;
                        int e = x;
                        while (Shore(e + 1, y)) e++;
                        list.Add((true, y + side * 0.5f, x - 0.5f, e + 0.5f, side, cells.Contains((x - 1, y + side)), cells.Contains((e + 1, y + side))));
                        x = e;
                    }
                bool Shore(int x, int y) => cells.Contains((x, y)) && !cells.Contains((x, y + side));
                for (int x = 0; x <= mx; x++)
                    for (int y = 0; y <= my; y++)
                    {
                        if (!ShoreX(x, y)) continue;
                        int e = y;
                        while (ShoreX(x, e + 1)) e++;
                        list.Add((false, x + side * 0.5f, y - 0.5f, e + 0.5f, side, cells.Contains((x + side, y - 1)), cells.Contains((x + side, e + 1))));
                        y = e;
                    }
                bool ShoreX(int x, int y) => cells.Contains((x, y)) && !cells.Contains((x + side, y));
            }
            return list;
        }

        // ------------------------------------------------------------------ söndürme bulutu
        /// <summary>
        /// Bulut: yuva 0. Kare başına on basık küre (sk2.js <c>cloud</c>; üreteç rtex.js <c>rng</c>, <paramref name="seed"/> 5 A9'un bulutu). Kareler
        /// verilen sırayla (Core'un alanı: meme karesi, sonra komşuları), ilk kare orijinde. Saydam küreler tahtanın kamerasına göre uzaktan yakına
        /// dizilir: tek ağda da tasarımdaki gibi örtüşür.
        /// </summary>
        public static Part[] Cloud(IReadOnlyList<(int x, int y)> cells, uint seed, Vector3 toCamera)
        {
            var key = new StringBuilder("bulut ").Append(seed).Append(' ').Append(toCamera.ToString("F3"));
            foreach (var c in cells) key.Append(' ').Append(c.x - cells[0].x).Append(',').Append(c.y - cells[0].y);
            var ints = new List<int> { unchecked((int)seed) };
            foreach (var c in cells) { ints.Add(c.x - cells[0].x); ints.Add(c.y - cells[0].y); }
            return Cached(key.ToString(), "bulut", ints.ToArray(), new[] { toCamera.x, toCamera.y, toCamera.z }, () =>
            {
                uint s = unchecked(seed * 2654435761u);
                if (s == 0) s = 1;
                double Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s / 4294967296.0; }
                var puffs = new List<(Vector3 at, float r)>();
                foreach (var c in cells)
                    for (int i = 0; i < 10; i++)
                    {
                        float r = (float)(0.19 + Next() * 0.15);
                        float x = (float)(c.x - cells[0].x + (Next() - 0.5) * 0.66), y = (float)(0.08 + Next() * 0.26), z = (float)(c.y - cells[0].y + (Next() - 0.5) * 0.66);
                        puffs.Add((new Vector3(x, y, z), r));
                    }
                var eye = new Vector3(toCamera.x, toCamera.y, -toCamera.z);
                puffs.Sort((a, b) => Vector3.Dot(a.at, eye).CompareTo(Vector3.Dot(b.at, eye)));
                var cloud = new Builder();
                foreach (var (at, r) in puffs) cloud.Sphere(r, 14, 10, at, new Vector3(1, 0.62f, 1));
                return new[] { Join("Bulut", false, (0, cloud)) };
            });
        }

        // ------------------------------------------------------------------ UV
        static readonly float[] Signs = { -1f, 1f };
        /// <summary>Yüzün (u, v)'si (three: v yukarı, 0–1) → ağın UV'si.</summary>
        delegate Vector2 UvMap(float u, float v);

        /// <summary>İstenen doku yeri (tekrar sayısıyla; v yukarı) → malzemenin ölçeği çarpınca oraya düşen UV. glTF V'yi aşağı sayar, glTFast çevirir:
        /// sonuç GLB'nin ağındakiyle aynıdır.</summary>
        static Vector2 Over(float u, float v, Vector2 tiling) => new Vector2(u / tiling.x, (tiling.y - v) / tiling.y);

        static UvMap Repeat(float ru, float rv, Vector2 tiling) => (u, v) => Over(u * ru, v * rv, tiling);

        /// <summary>0 → 1 → 0 giden katlama (aynalı tekrar).</summary>
        static float Mirror(float t) => Mathf.PingPong(t, 1f);

        // ------------------------------------------------------------------ geometri (three.js'in köşe düzeni)
        static Part Join(string name, bool casts, params (int slot, Builder part)[] parts)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave, subMeshCount = parts.Length };
            var slots = new int[parts.Length];
            var triangles = new List<int>[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                int from = v.Count;
                slots[i] = parts[i].slot;
                v.AddRange(parts[i].part.V); n.AddRange(parts[i].part.N); uv.AddRange(parts[i].part.Uv);
                triangles[i] = parts[i].part.T.ConvertAll(t => t + from);
            }
            if (v.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
            for (int i = 0; i < parts.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateBounds();
            return new Part { Name = name, Mesh = mesh, Slots = slots, Casts = casts };
        }

        /// <summary>Köşeleri tasarımın ekseninde alır, tahtanınkine (z ters) yazar; üçgenin sarımı da döner.</summary>
        sealed class Builder
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<int> T = new List<int>();
            static readonly UvMap Plain = (u, v) => new Vector2(u, 1 - v);

            int Add(Vector3 p, Vector3 n, Vector2 uv)
            {
                V.Add(new Vector3(p.x, p.y, -p.z)); N.Add(new Vector3(n.x, n.y, -n.z)); Uv.Add(uv);
                return V.Count - 1;
            }

            // three'nin ön yüzü saat yönünün tersine, Unity'ninki saat yönünde: z çevrilince sıra da çevrilir
            void Tri(int a, int b, int c) { T.Add(a); T.Add(c); T.Add(b); }

            void Quad(Vector3 p, Vector3 du, Vector3 dv, Vector3 normal, UvMap uv)
            {
                // PlaneGeometry: satırlar yukarıdan aşağı (v 1 → 0), sütunlar u 0 → 1; üçgenler (a, b, d), (b, c, d)
                int a = Add(p, normal, uv(0, 1)), d = Add(p + du, normal, uv(1, 1)), b = Add(p + dv, normal, uv(0, 0)), c = Add(p + du + dv, normal, uv(1, 0));
                Tri(a, b, d); Tri(b, c, d);
            }

            /// <summary>BoxGeometry; <paramref name="turned"/> kutu düşeyde 180° dönük.</summary>
            public void Box(float w, float h, float d, Vector3 at, UvMap uv = null, bool turned = false)
            {
                uv ??= Plain;
                float k = turned ? -1 : 1;
                Vector3 X = new Vector3(k * w, 0, 0), Y = new Vector3(0, h, 0), Z = new Vector3(0, 0, k * d);
                Vector3 x = X / 2, y = Y / 2, z = Z / 2, nx = new Vector3(k, 0, 0), nz = new Vector3(0, 0, k);
                Quad(at + x + y + z, -Z, -Y, nx, uv);
                Quad(at - x + y - z, Z, -Y, -nx, uv);
                Quad(at - x + y - z, X, Z, Vector3.up, uv);
                Quad(at - x - y + z, X, -Z, Vector3.down, uv);
                Quad(at - x + y + z, X, -Y, nz, uv);
                Quad(at + x + y - z, -X, -Y, -nz, uv);
            }

            /// <summary>Yere yatık düzlem (PlaneGeometry, rotation.x −π/2), x0–x1 ve z0–z1; üst kenar (v = 1) kuzeyde. <paramref name="turned"/> doku
            /// düşeyde 180° dönük. ua–ub, va–vb: düzlemin dokudaki payı (kırpılmış karede), kuzeyden güneye 1 − va … 1 − vb.</summary>
            public void Floor(float x0, float x1, float z0, float z1, float y, UvMap uv, bool turned = false, float ua = 0, float ub = 1, float va = 0, float vb = 1)
            {
                UvMap part = (u, v) => uv(Mathf.Lerp(ua, ub, u), Mathf.Lerp(1 - vb, 1 - va, v));
                if (turned) Quad(new Vector3(x1, y, z1), new Vector3(x0 - x1, 0, 0), new Vector3(0, 0, z0 - z1), Vector3.up, part);
                else Quad(new Vector3(x0, y, z0), new Vector3(x1 - x0, 0, 0), new Vector3(0, 0, z1 - z0), Vector3.up, part);
            }

            /// <summary>RoundedBoxGeometry (iki bölmeli): 5 × 5 bölünmüş birim kutunun köşeleri yarıçapa yuvarlanır. Düz renkli parçada: UV yok.</summary>
            public void RoundedBox(float w, float h, float d, float radius, Vector3 at)
            {
                const int seg = 5;
                var box = new Vector3(w, h, d) / 2 - Vector3.one * radius;
                var faces = new[]
                {
                    (n: Vector3.right, u: Vector3.back, v: Vector3.down), (n: Vector3.left, u: Vector3.forward, v: Vector3.down),
                    (n: Vector3.up, u: Vector3.right, v: Vector3.forward), (n: Vector3.down, u: Vector3.right, v: Vector3.back),
                    (n: Vector3.forward, u: Vector3.right, v: Vector3.down), (n: Vector3.back, u: Vector3.left, v: Vector3.down),
                };
                foreach (var f in faces)
                {
                    int first = V.Count;
                    for (int iy = 0; iy <= seg; iy++)
                        for (int ix = 0; ix <= seg; ix++)
                        {
                            var p = f.n * 0.5f + f.u * ((float)ix / seg - 0.5f) + f.v * ((float)iy / seg - 0.5f);
                            Vector3 sign = new Vector3(Sign(p.x), Sign(p.y), Sign(p.z)), normal = (p - sign * (0.5f / seg)).normalized;
                            Add(at + Vector3.Scale(box, sign) + normal * radius, normal, Vector2.zero);
                        }
                    for (int iy = 0; iy < seg; iy++)
                        for (int ix = 0; ix < seg; ix++)
                        {
                            int a = first + ix + (seg + 1) * iy, b = a + seg + 1, c = b + 1, e = a + 1;
                            Tri(a, b, e); Tri(b, c, e);
                        }
                }
            }

            static float Sign(float v) => v > 1e-6f ? 1 : v < -1e-6f ? -1 : 0;

            /// <summary>Ekseni z boyunca silindir (iki kapağıyla). Düz renkli parçada: UV yok.</summary>
            public void CylinderZ(float radius, float length, int seg, Vector3 at)
            {
                Vector3 Rim(int i) { float t = (float)i / seg * Mathf.PI * 2; return new Vector3(Mathf.Sin(t), -Mathf.Cos(t), 0); }
                int side = V.Count;
                for (int i = 0; i <= seg; i++)
                {
                    var n = Rim(i);
                    Add(at + n * radius + Vector3.forward * (length / 2), n, Vector2.zero);
                    Add(at + n * radius + Vector3.back * (length / 2), n, Vector2.zero);
                }
                for (int i = 0; i < seg; i++)
                {
                    int a = side + i * 2, b = a + 1, c = a + 3, d = a + 2;
                    Tri(a, b, d); Tri(b, c, d);
                }
                foreach (float s in Signs)
                {
                    var n = new Vector3(0, 0, s);
                    int centre = Add(at + n * (length / 2), n, Vector2.zero), ring = V.Count;
                    for (int i = 0; i <= seg; i++) Add(at + Rim(i) * radius + n * (length / 2), n, Vector2.zero);
                    for (int i = 0; i < seg; i++) if (s > 0) Tri(ring + i, ring + i + 1, centre); else Tri(ring + i + 1, ring + i, centre);
                }
            }

            /// <summary>SphereGeometry, <paramref name="scale"/> ile basık. Düz renkli parçada: UV yok.</summary>
            public void Sphere(float radius, int segW, int segH, Vector3 at, Vector3 scale)
            {
                int first = V.Count;
                for (int iy = 0; iy <= segH; iy++)
                    for (int ix = 0; ix <= segW; ix++)
                    {
                        float u = (float)ix / segW * Mathf.PI * 2, v = (float)iy / segH * Mathf.PI;
                        var n = new Vector3(-Mathf.Cos(u) * Mathf.Sin(v), Mathf.Cos(v), Mathf.Sin(u) * Mathf.Sin(v));
                        Add(at + Vector3.Scale(n * radius, scale), new Vector3(n.x / scale.x, n.y / scale.y, n.z / scale.z).normalized, Vector2.zero);
                    }
                for (int iy = 0; iy < segH; iy++)
                    for (int ix = 0; ix < segW; ix++)
                    {
                        int b = first + ix + (segW + 1) * iy, a = b + 1, c = b + segW + 1, d = c + 1;
                        if (iy != 0) Tri(a, b, d);
                        if (iy != segH - 1) Tri(b, c, d);
                    }
            }
        }
    }
}
