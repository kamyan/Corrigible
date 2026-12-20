using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Baskın tahtasının çelik paftası. Ek5-B2b (PROMPT_rev6_ek5 §3.4; b7/board7.js <c>buildPafta</c>; Ek5-S13 a, karma yol):
    /// <list type="bullet">
    /// <item><b>GLB parçaları</b> (<c>Prefabs/Rev6Ek4/Baskin/pafta/pafta_bos</c>, bu kökün çocuğu): 64 plaka, 64 derz, çerçeve, pah şeridi,
    /// koordinatlar, takozlar, bant, cıvatalar, kaide. Plaka ve derz dizileri kare sırasıyla (<c>k = 8y + x</c>, Core karesi) serileştirilir;
    /// kanal karelerinde ikisi de kapanır. Plakaların tonu her kurulumda <see cref="ToneSequence"/>'tan.</item>
    /// <item><b>Gövde</b>: GLB'nin tek parça gövdesi kapalı (kanalı her odada başka yerde); yerine kanal boşluklarını izleyen kutular
    /// (<see cref="BodyRects"/>, board7.js <c>bodyRects</c>'in C# eşi), çalışma anı ağı: boy 8 + 2·<see cref="rim"/>, üstü
    /// y −<see cref="bodyDrop"/>, kalınlık <see cref="thickness"/>.</item>
    /// <item><b>Pah şeridi</b> gölge atmaz (glTF bu bayrağı taşımaz), gölge alır.</item>
    /// </list>
    /// Ölçüler raid_tokens <c>board.*</c>'tan tek seferlik sahne betiğiyle yazılır (testi tokenla karşılaştırır). Tahta
    /// (<see cref="RaidBoard3D.Build"/>) her odada <see cref="Build"/>'i çağırır; çarpıştırıcı yok (tıklama karoların çarpıştırıcısına düşer).
    /// Gövdenin ağı <see cref="HideFlags.DontSave"/>; sahneye yazılmaz.
    /// Tahta dünyası: kare (x, y) merkezi (x − 3,5; 0; 3,5 − y) (<see cref="RaidBoard3D.W"/>); tasarımın (u, v) karesi aynı kare. Plakaların
    /// üstü y 0, derzlerin üstü y −0,046.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RaidSteelBoard : MonoBehaviour
    {
        const int Cells = 64;

        [Header("GLB parçaları (pafta_bos)")]
        [Tooltip("Kare sırasıyla 64 plaka (k = 8y + x); kanal karesinde kapanır.")]
        [SerializeField] MeshRenderer[] plates = Array.Empty<MeshRenderer>();
        [Tooltip("Kare sırasıyla 64 derz tabanı (k = 8y + x); kanal karesinde kapanır.")]
        [SerializeField] MeshRenderer[] joints = Array.Empty<MeshRenderer>();
        [Tooltip("GLB'nin deliksiz gövdesi: hep kapalı, yerine body'nin ağı.")]
        [SerializeField] MeshRenderer glbBody;
        [Tooltip("Dış pah şeridinin dört parçası: gölge atmaz.")]
        [SerializeField] MeshRenderer[] edgeStrip = Array.Empty<MeshRenderer>();
        [Tooltip("Plaka malzemeleri, ton 0…5 sırasıyla (board.plates.toneMaterials).")]
        [SerializeField] Material[] tones = Array.Empty<Material>();
        [Tooltip("Ton dizisinin tohumu (board.plates.toneSeed; board7.js rng(9)).")]
        [SerializeField, Min(1)] int toneSeed = 9;

        [Header("Gövde (çalışma anı ağı)")]
        [SerializeField] MeshFilter body;
        [Tooltip("Kenar çerçevesinin genişliği (board.rimUnits).")]
        [SerializeField, Min(0)] float rim = 0.46f;
        [Tooltip("Gövde kalınlığı (board.thickness).")]
        [SerializeField, Min(0.01f)] float thickness = 0.32f;
        [Tooltip("Gövdenin üst yüzün altına inişi (board.bodyDropUnits; plakanın kalınlığı).")]
        [SerializeField, Min(0)] float bodyDrop = 0.05f;

        Mesh bodyMesh;
        readonly HashSet<(int x, int y)> built = new HashSet<(int, int)>();
        bool hasBuilt;

        public float Rim => rim;
        public float Thickness => thickness;
        public float BodyDrop => bodyDrop;
        /// <summary>Paftanın dış boyu (8 + 2·kenar).</summary>
        public float TopSize => 8 + 2 * rim;
        public MeshFilter Body => body;
        public IReadOnlyList<MeshRenderer> Plates => plates;
        public IReadOnlyList<MeshRenderer> Joints => joints;
        public MeshRenderer GlbBody => glbBody;
        public IReadOnlyList<MeshRenderer> EdgeStrip => edgeStrip;
        public IReadOnlyList<Material> Tones => tones;
        public int ToneSeed => toneSeed;
        /// <summary>Son kurulumun kanal kareleri: plakası ve derzi kapalı, gövdesi boş (testler).</summary>
        public IReadOnlyCollection<(int x, int y)> Holes => built;

        /// <summary>Paftayı kurar; <paramref name="channel"/> kanal kareleri (Core x, y): plaka ve derz kapalı, gövdede boşluk. Kalan plakaların
        /// tonu diziden baştan atanır. Aynı kareler için yeniden kurmaz.</summary>
        public void Build(IEnumerable<(int x, int y)> channel)
        {
            var set = new HashSet<(int, int)>();
            if (channel != null) foreach (var c in channel) if (c.x >= 0 && c.y >= 0 && c.x < 8 && c.y < 8) set.Add(c);
            if (hasBuilt && set.SetEquals(built) && bodyMesh != null) return;
            built.Clear(); built.UnionWith(set);
            hasBuilt = true;
            var tone = ToneSequence(set, tones.Length, (uint)toneSeed);
            for (int k = 0; k < Cells; k++)
            {
                bool solid = tone[k] >= 0;
                if (k < joints.Length && joints[k] != null) joints[k].enabled = solid;
                if (k >= plates.Length || plates[k] == null) continue;
                plates[k].enabled = solid;
                if (solid && tones.Length > 0) plates[k].sharedMaterial = tones[tone[k]];
            }
            if (glbBody != null) glbBody.enabled = false;
            Assign(body, ref bodyMesh, BoxesMesh(BodyRects(set, -rim, 8 + rim), thickness, bodyDrop, "Steel board body"));
            ApplyShadowFlags();
        }

        /// <summary>
        /// Plakaların tonu (0 … <paramref name="toneCount"/> − 1), <c>k = 8y + x</c> sırasıyla; kanal karesi −1. board7.js <c>buildPafta</c>:
        /// üreteç rtex.js <c>rng</c> (xorshift32, tohum × 2654435761) her kurulumda baştan başlar, kareler satır satır gezilir, kanal karesi
        /// sayı çekmez; kanal yer değiştirince arkasındaki karelerin tonu da değişir.
        /// </summary>
        public static int[] ToneSequence(ICollection<(int x, int y)> channel, int toneCount, uint seed)
        {
            var result = new int[Cells];
            uint s = unchecked(seed * 2654435761u);
            if (s == 0) s = 1;
            for (int k = 0; k < Cells; k++)
            {
                if (channel != null && channel.Contains((k % 8, k / 8))) { result[k] = -1; continue; }
                s ^= s << 13; s ^= s >> 17; s ^= s << 5;
                result[k] = (int)(((ulong)s * (uint)Mathf.Max(1, toneCount)) >> 32);
            }
            return result;
        }

        void OnDestroy()
        {
            Release(ref bodyMesh);
        }

        static void Assign(MeshFilter filter, ref Mesh slot, Mesh mesh)
        {
            Release(ref slot);
            slot = mesh;
            if (filter != null) filter.sharedMesh = mesh;
        }

        static void Release(ref Mesh m)
        {
            if (m == null) return;
            if (Application.isPlaying) Destroy(m); else DestroyImmediate(m);
            m = null;
        }

        // ------------------------------------------------------------------ geometri (tasarım (u, v) → tahta dünyası (u − 4; ·; 4 − v))
        static float X(float u) => u - 4f;
        static float Z(float v) => 4f - v;

        /// <summary>
        /// board7.js <c>bodyRects</c>: satır satır (v) kanal karelerinin dışındaki parçalar; aynı parça listesine sahip ardışık satırlar
        /// birleşir. Dönüş tasarım koordinatında [x0, x1, z0, z1] (u ve v).
        /// </summary>
        public static List<(float x0, float x1, float z0, float z1)> BodyRects(ICollection<(int x, int y)> channel, float lo, float hi)
        {
            var rows = new List<(float z0, float z1, List<(float a, float b)> seg)> { (lo, 0, new List<(float, float)> { (lo, hi) }) };
            for (int v = 0; v < 8; v++)
            {
                var seg = new List<(float a, float b)>();
                float x0 = lo;
                for (int u = 0; u < 8; u++)
                    if (channel.Contains((u, v)))
                    {
                        if (u > x0 + 1e-6f || Mathf.Approximately(x0, lo)) seg.Add((x0, u));
                        x0 = u + 1;
                    }
                seg.Add((x0, hi));
                rows.Add((v, v + 1, seg.FindAll(s => s.b - s.a > 1e-6f)));
            }
            rows.Add((8, hi, new List<(float, float)> { (lo, hi) }));
            var merged = new List<(float z0, float z1, List<(float a, float b)> seg)>();
            foreach (var r in rows)
            {
                if (merged.Count > 0 && Same(merged[merged.Count - 1].seg, r.seg)) { var c = merged[merged.Count - 1]; merged[merged.Count - 1] = (c.z0, r.z1, c.seg); }
                else merged.Add(r);
            }
            var outList = new List<(float, float, float, float)>();
            foreach (var r in merged) foreach (var s in r.seg) outList.Add((s.a, s.b, r.z0, r.z1));
            return outList;
        }

        static bool Same(List<(float a, float b)> p, List<(float a, float b)> q)
        {
            if (p.Count != q.Count) return false;
            for (int i = 0; i < p.Count; i++) if (!Mathf.Approximately(p[i].a, q[i].a) || !Mathf.Approximately(p[i].b, q[i].b)) return false;
            return true;
        }

        /// <summary>Kutular (tasarım [x0, x1, z0, z1]) tek ağda: üstü y −<paramref name="drop"/>, altı ondan <paramref name="depth"/> aşağıda;
        /// altı yüz, düz normaller. UV yüz başına 0–1, GLB'nin kutularıyla köşe köşe aynı (dışarıdan bakınca sol üst (0, 0)): gövdenin pürüz
        /// haritası aynı yere düşer.</summary>
        public static Mesh BoxesMesh(List<(float x0, float x1, float z0, float z1)> rects, float depth, float drop, string name = "Steel board body")
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
            float y1 = -drop, y0 = -drop - depth;
            foreach (var (u0, u1, w0, w1) in rects)
            {
                float xa = X(u0), xb = X(u1), za = Z(w1), zb = Z(w0); // za < zb
                var c = new[]
                {
                    new Vector3(xa, y0, za), new Vector3(xb, y0, za), new Vector3(xb, y0, zb), new Vector3(xa, y0, zb),
                    new Vector3(xa, y1, za), new Vector3(xb, y1, za), new Vector3(xb, y1, zb), new Vector3(xa, y1, zb),
                };
                Quad(v, n, t, uv, c[4], c[7], c[6], c[5], Vector3.up);      // üst
                Quad(v, n, t, uv, c[3], c[0], c[1], c[2], Vector3.down);    // alt
                Quad(v, n, t, uv, c[0], c[4], c[5], c[1], Vector3.back);    // −z
                Quad(v, n, t, uv, c[2], c[6], c[7], c[3], Vector3.forward); // +z
                Quad(v, n, t, uv, c[3], c[7], c[4], c[0], Vector3.left);    // −x
                Quad(v, n, t, uv, c[1], c[5], c[6], c[2], Vector3.right);   // +x
            }
            var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        /// <summary>Dörtgen (a, b, c, d saat yönünde, normalin karşısından bakınca); sarım normale göre düzeltilir.</summary>
        static void Quad(List<Vector3> v, List<Vector3> n, List<int> t, List<Vector2> uv, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) n.Add(normal);
            uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1));
            // Unity ön yüzü saat yönü (kameradan bakınca): normal (b − a) × (c − a) ile aynı yöndeyse sıra a b c
            bool cw = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0;
            if (cw) t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            else t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }

        /// <summary>Gölge ayarı: gövde düşürür, pah şeridinin dört parçası düşürmez (PROMPT_rev6_ek5 §3.4 "Gölge atmaz"); hepsi alır.
        /// Öteki GLB parçalarının bayrakları prefab'dadır.</summary>
        public void ApplyShadowFlags()
        {
            if (body != null && body.TryGetComponent(out MeshRenderer br)) { br.shadowCastingMode = ShadowCastingMode.On; br.receiveShadows = true; }
            foreach (var strip in edgeStrip)
                if (strip != null) { strip.shadowCastingMode = ShadowCastingMode.Off; strip.receiveShadows = true; }
        }
    }
}
