using System.Collections.Generic;
using UnityEngine;

namespace Corrigible.Desk.EditorTools.Rev6
{
    /// <summary>
    /// Rev6 modelleri için küçük yordamsal mesh kurucusu (editör): kutu, pahlı kutu, silindir, yarım küre, boru (yuvarlatılmış
    /// köşeli çoklu çizgi) ve eğri kablo. Her parça bir malzeme anahtarına yazılır; <see cref="Build"/> anahtar başına bir
    /// alt mesh üretir. Birim metre; UV metre cinsinden (doku tekrarı malzemede). Sahne kurmaz, yalnız mesh üretir
    /// (Rev3TextureBaker'ın doku için yaptığını mesh için yapar).
    /// </summary>
    public sealed class Rev6MeshKit
    {
        readonly List<Vector3> v = new();
        readonly List<Vector3> n = new();
        readonly List<Vector2> uv = new();
        readonly List<string> order = new();
        readonly Dictionary<string, List<int>> tris = new();

        public IReadOnlyList<string> Materials => order;
        public int TriangleCount { get { int c = 0; foreach (var t in tris.Values) c += t.Count / 3; return c; } }

        List<int> T(string mat)
        {
            if (!tris.TryGetValue(mat, out var list)) { list = new List<int>(); tris[mat] = list; order.Add(mat); }
            return list;
        }

        /// <summary>
        /// Verilmemiş döndürme (<c>default</c> = (0, 0, 0, 0)) birim döndürmedir. Bileşen bileşen sınanır: Unity'nin
        /// <c>Quaternion ==</c> işleci nokta çarpımıyla karşılaştırır ve (0, 0, 0, 0) için <c>false</c> döner; o zaman
        /// <c>Matrix4x4.TRS</c> geçersiz dörtlükle çağrılır ve konsola "Quaternion To Matrix conversion failed" düşer (Ek 4 · E2 2B düzeltmesi).
        /// </summary>
        public static Quaternion OrIdentity(Quaternion q) => q.x == 0f && q.y == 0f && q.z == 0f && q.w == 0f ? Quaternion.identity : q;

        int Vert(Matrix4x4 m, Vector3 p, Vector3 normal, Vector2 tex)
        {
            v.Add(m.MultiplyPoint3x4(p));
            n.Add(m.MultiplyVector(normal).normalized);
            uv.Add(tex);
            return v.Count - 1;
        }

        /// <summary>Dörtgen (a, b, c, d saat yönünün tersine, dışarıdan bakınca; Unity solak: önden bakınca saat yönü).</summary>
        public void Quad(string mat, Matrix4x4 m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            var t = T(mat);
            int i0 = Vert(m, a, normal, ua), i1 = Vert(m, b, normal, ub), i2 = Vert(m, c, normal, uc), i3 = Vert(m, d, normal, ud);
            t.Add(i0); t.Add(i1); t.Add(i2);
            t.Add(i0); t.Add(i2); t.Add(i3);
        }

        /// <summary>Merkezli kutu; UV yüz başına metre (u yatay, v dikey).</summary>
        public void Box(string mat, Vector3 center, Vector3 size, Quaternion rotation = default, string frontMat = null)
        {
            rotation = OrIdentity(rotation);
            var m = Matrix4x4.TRS(center, rotation, Vector3.one);
            Vector3 h = size / 2;
            // +x, -x, +y, -y, +z, -z
            Face(mat, m, Vector3.right, Vector3.forward, Vector3.up, h.x, h.z, h.y);
            Face(mat, m, Vector3.left, Vector3.back, Vector3.up, h.x, h.z, h.y);
            Face(mat, m, Vector3.up, Vector3.right, Vector3.forward, h.y, h.x, h.z);
            Face(mat, m, Vector3.down, Vector3.right, Vector3.back, h.y, h.x, h.z);
            Face(mat, m, Vector3.forward, Vector3.left, Vector3.up, h.z, h.x, h.y);
            Face(frontMat ?? mat, m, Vector3.back, Vector3.right, Vector3.up, h.z, h.x, h.y);
        }

        /// <summary>Kutunun yalnız bir yüzü (ön yüze doku basmak için): normal yönünde, u/v eksenleri ve yarı ölçüleriyle.</summary>
        public void Face(string mat, Matrix4x4 m, Vector3 normal, Vector3 uAxis, Vector3 vAxis, float depth, float hu, float hv, bool unitUv = false)
        {
            Vector3 c = normal * depth;
            Vector3 a = c - uAxis * hu - vAxis * hv, b = c + uAxis * hu - vAxis * hv, cc = c + uAxis * hu + vAxis * hv, d = c - uAxis * hu + vAxis * hv;
            Vector2 s = unitUv ? Vector2.one : new Vector2(hu * 2, hv * 2);
            // Önden bakınca (normal kameraya) a sol alt, b sağ alt, c sağ üst, d sol üst; Unity'de saat yönü ön yüzdür
            var t = T(mat);
            int i0 = Vert(m, a, normal, new Vector2(0, 0)), i1 = Vert(m, b, normal, new Vector2(s.x, 0)), i2 = Vert(m, cc, normal, new Vector2(s.x, s.y)), i3 = Vert(m, d, normal, new Vector2(0, s.y));
            // Sol-el koordinatında normal yönünden bakınca a→d→c saat yönü
            t.Add(i0); t.Add(i3); t.Add(i2);
            t.Add(i0); t.Add(i2); t.Add(i1);
        }

        /// <summary>
        /// Dikdörtgen yüzey (ör. levhanın ön yüzü): <paramref name="center"/> merkez, yüz normali <paramref name="normal"/>,
        /// u ekseni <paramref name="right"/>; UV 0–1 (bütün doku).
        /// </summary>
        public void Panel(string mat, Vector3 center, Vector2 size, Vector3 normal, Vector3 right)
        {
            Vector3 up = Vector3.Cross(normal, right).normalized;
            // Sol-el: normal kameraya bakarken sağ = right, yukarı = up olmalı
            if (Vector3.Dot(Vector3.Cross(right, up), normal) > 0) up = -up;
            var m = Matrix4x4.TRS(center, Quaternion.identity, Vector3.one);
            Face(mat, m, normal, right, up, 0, size.x / 2, size.y / 2, true);
        }

        /// <summary>Pahlı kutu (köşe pahı <paramref name="bevel"/>): ön ve arka yüz pahlı sekizgen kesit gibi; ışıkta kenar parlar.</summary>
        public void BevelBox(string mat, Vector3 center, Vector3 size, float bevel, Quaternion rotation = default, string frontMat = null)
        {
            rotation = OrIdentity(rotation);
            bevel = Mathf.Min(bevel, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.45f);
            // İç kutu + altı yüz şeridi + kenar pahları (yaklaşık): iç kutunun her yüzü pah kadar içeride, kenarlarda eğik dörtgenler
            var m = Matrix4x4.TRS(center, rotation, Vector3.one);
            Vector3 h = size / 2, i = h - Vector3.one * bevel;
            // Yüzler (pah kadar küçük)
            Face(mat, m, Vector3.right, Vector3.forward, Vector3.up, h.x, i.z, i.y);
            Face(mat, m, Vector3.left, Vector3.back, Vector3.up, h.x, i.z, i.y);
            Face(mat, m, Vector3.up, Vector3.right, Vector3.forward, h.y, i.x, i.z);
            Face(mat, m, Vector3.down, Vector3.right, Vector3.back, h.y, i.x, i.z);
            Face(mat, m, Vector3.forward, Vector3.left, Vector3.up, h.z, i.x, i.y);
            Face(frontMat ?? mat, m, Vector3.back, Vector3.right, Vector3.up, h.z, i.x, i.y);
            // On iki kenar pahı
            var axes = new[] { Vector3.right, Vector3.up, Vector3.forward };
            float[] hh = { h.x, h.y, h.z }, ii = { i.x, i.y, i.z };
            for (int a = 0; a < 3; a++)
            {
                int b = (a + 1) % 3, c = (a + 2) % 3;
                for (int sb = -1; sb <= 1; sb += 2)
                for (int sc = -1; sc <= 1; sc += 2)
                {
                    Vector3 along = axes[a] * ii[a];
                    Vector3 p1 = axes[b] * (sb * hh[b]) + axes[c] * (sc * ii[c]);
                    Vector3 p2 = axes[b] * (sb * ii[b]) + axes[c] * (sc * hh[c]);
                    Vector3 nrm = (axes[b] * sb + axes[c] * sc).normalized;
                    AddOriented(mat, m, p1 - along, p1 + along, p2 + along, p2 - along, nrm);
                }
            }
            // Sekiz köşe üçgeni
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 px = new Vector3(sx * h.x, sy * i.y, sz * i.z), py = new Vector3(sx * i.x, sy * h.y, sz * i.z), pz = new Vector3(sx * i.x, sy * i.y, sz * h.z);
                AddTri(mat, m, px, py, pz, new Vector3(sx, sy, sz).normalized);
            }
        }

        void AddOriented(string mat, Matrix4x4 m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            var t = T(mat);
            int i0 = Vert(m, a, normal, new Vector2(0, 0)), i1 = Vert(m, b, normal, new Vector2(1, 0)), i2 = Vert(m, c, normal, new Vector2(1, 1)), i3 = Vert(m, d, normal, new Vector2(0, 1));
            // Unity'de ön yüz: normal yönünden bakınca saat yönü, Cross(b − a, c − a) normale bakar
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0) { t.Add(i0); t.Add(i1); t.Add(i2); t.Add(i0); t.Add(i2); t.Add(i3); }
            else { t.Add(i0); t.Add(i2); t.Add(i1); t.Add(i0); t.Add(i3); t.Add(i2); }
        }

        void AddTri(string mat, Matrix4x4 m, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            var t = T(mat);
            int i0 = Vert(m, a, normal, Vector2.zero), i1 = Vert(m, b, normal, Vector2.right), i2 = Vert(m, c, normal, Vector2.up);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0) { t.Add(i0); t.Add(i1); t.Add(i2); }
            else { t.Add(i0); t.Add(i2); t.Add(i1); }
        }

        /// <summary>Silindir: yerel y ekseni boyunca, merkez <paramref name="center"/>, döndürme <paramref name="rotation"/>.</summary>
        public void Cylinder(string mat, Vector3 center, float radius, float height, int segments, Quaternion rotation = default, bool caps = true, float radiusTop = -1, string capMat = null)
        {
            rotation = OrIdentity(rotation);
            if (radiusTop < 0) radiusTop = radius;
            var m = Matrix4x4.TRS(center, rotation, Vector3.one);
            var t = T(mat);
            float y0 = -height / 2, y1 = height / 2;
            float slope = (radius - radiusTop) / Mathf.Max(1e-5f, height);
            int start = v.Count;
            for (int s = 0; s <= segments; s++)
            {
                float a = s / (float)segments * Mathf.PI * 2;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var nrm = new Vector3(dir.x, slope, dir.z).normalized;
                Vert(m, dir * radius + Vector3.up * y0, nrm, new Vector2(a * radius, 0));
                Vert(m, dir * radiusTop + Vector3.up * y1, nrm, new Vector2(a * radius, height));
            }
            for (int s = 0; s < segments; s++)
            {
                int a0 = start + s * 2, a1 = a0 + 1, b0 = a0 + 2, b1 = a0 + 3;
                t.Add(a0); t.Add(a1); t.Add(b1);
                t.Add(a0); t.Add(b1); t.Add(b0);
            }
            if (!caps) return;
            Disc(capMat ?? mat, m, y1, radiusTop, segments, true);
            Disc(capMat ?? mat, m, y0, radius, segments, false);
        }

        void Disc(string mat, Matrix4x4 m, float y, float r, int segments, bool up)
        {
            var t = T(mat);
            var nrm = up ? Vector3.up : Vector3.down;
            int c = Vert(m, new Vector3(0, y, 0), nrm, new Vector2(0.5f, 0.5f));
            int first = v.Count;
            for (int s = 0; s <= segments; s++)
            {
                float a = s / (float)segments * Mathf.PI * 2;
                Vert(m, new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), nrm, new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int s = 0; s < segments; s++)
            {
                if (up) { t.Add(c); t.Add(first + s + 1); t.Add(first + s); }
                else { t.Add(c); t.Add(first + s); t.Add(first + s + 1); }
            }
        }

        /// <summary>Yarım küre (kubbe yerel +y), yükseklik oranı <paramref name="squash"/> (vida başı için ≈0,45).</summary>
        public void Dome(string mat, Vector3 center, float radius, Quaternion rotation, int segments = 14, int rings = 5, float squash = 1)
        {
            var m = Matrix4x4.TRS(center, rotation, new Vector3(1, squash, 1));
            var t = T(mat);
            int start = v.Count;
            for (int r = 0; r <= rings; r++)
            {
                float phi = r / (float)rings * Mathf.PI / 2;
                for (int s = 0; s <= segments; s++)
                {
                    float a = s / (float)segments * Mathf.PI * 2;
                    var p = new Vector3(Mathf.Cos(a) * Mathf.Cos(phi), Mathf.Sin(phi), Mathf.Sin(a) * Mathf.Cos(phi));
                    // Ölçekli küreye normal: ters ölçekle
                    var nrm = new Vector3(p.x, p.y / Mathf.Max(0.05f, squash), p.z);
                    v.Add(m.MultiplyPoint3x4(p * radius));
                    n.Add(Matrix4x4.Rotate(rotation).MultiplyVector(nrm).normalized);
                    uv.Add(new Vector2(s / (float)segments, r / (float)rings));
                }
            }
            int row = segments + 1;
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < segments; s++)
            {
                int a = start + r * row + s, b = a + row;
                t.Add(a); t.Add(b); t.Add(b + 1);
                t.Add(a); t.Add(b + 1); t.Add(a + 1);
            }
        }

        /// <summary>Vida başı: duvar ya da panel yüzüne oturan basık kubbe ve yarık. <paramref name="outward"/> yüz normali.</summary>
        public void Screw(string mat, string slotMat, Vector3 at, Vector3 outward, float radius, float slotAngleDeg = 35)
        {
            var rot = Quaternion.FromToRotation(Vector3.up, outward);
            Dome(mat, at, radius, rot, 12, 3, 0.45f);
            var slotRot = rot * Quaternion.Euler(0, slotAngleDeg, 0);
            Box(slotMat, at + outward * radius * 0.42f, new Vector3(radius * 1.7f, radius * 0.5f, radius * 0.28f), slotRot * Quaternion.Euler(90, 0, 0));
        }

        /// <summary>Boru: köşeleri <paramref name="bend"/> yarıçapla yuvarlatılmış çoklu çizgi boyunca.</summary>
        public void Pipe(string mat, IList<Vector3> points, float radius, float bend, int sides = 12)
        {
            var path = new List<Vector3> { points[0] };
            for (int i = 1; i < points.Count; i++)
            {
                Vector3 a = points[i - 1], b = points[i];
                if (i < points.Count - 1)
                {
                    Vector3 c = points[i + 1];
                    Vector3 din = (b - a).normalized, dout = (c - b).normalized;
                    Vector3 p1 = b - din * bend, p2 = b + dout * bend;
                    path.Add(p1);
                    for (int k = 1; k < 8; k++)
                    {
                        float t = k / 8f;
                        path.Add((1 - t) * (1 - t) * p1 + 2 * (1 - t) * t * b + t * t * p2);
                    }
                    path.Add(p2);
                }
                else path.Add(b);
            }
            Tube(mat, path, radius, sides);
        }

        /// <summary>Catmull-Rom eğrisi boyunca kablo.</summary>
        public void Cable(string mat, IList<Vector3> points, float radius, int samplesPerSegment = 12, int sides = 10)
        {
            var path = new List<Vector3>();
            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector3 p0 = points[Mathf.Max(0, i - 1)], p1 = points[i], p2 = points[i + 1], p3 = points[Mathf.Min(points.Count - 1, i + 2)];
                for (int k = 0; k < samplesPerSegment; k++)
                {
                    float t = k / (float)samplesPerSegment;
                    float t2 = t * t, t3 = t2 * t;
                    path.Add(0.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3));
                }
            }
            path.Add(points[points.Count - 1]);
            Tube(mat, path, radius, sides);
        }

        /// <summary>Yol boyunca kapaklı tüp (paralel taşınan çerçeve).</summary>
        public void Tube(string mat, IList<Vector3> path, float radius, int sides)
        {
            var t = T(mat);
            Vector3 prevNormal = Vector3.zero;
            int start = v.Count;
            float along = 0;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 tangent = i == 0 ? path[1] - path[0] : i == path.Count - 1 ? path[i] - path[i - 1] : path[i + 1] - path[i - 1];
                tangent.Normalize();
                if (i == 0)
                {
                    prevNormal = Vector3.Cross(tangent, Mathf.Abs(tangent.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                }
                else
                {
                    along += Vector3.Distance(path[i], path[i - 1]);
                    prevNormal = Vector3.ProjectOnPlane(prevNormal, tangent).normalized;
                }
                Vector3 binormal = Vector3.Cross(tangent, prevNormal);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2;
                    Vector3 dir = prevNormal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                    v.Add(path[i] + dir * radius);
                    n.Add(dir);
                    uv.Add(new Vector2(a * radius, along));
                }
            }
            int row = sides + 1;
            for (int i = 0; i < path.Count - 1; i++)
            for (int s = 0; s < sides; s++)
            {
                int a = start + i * row + s, b = a + row;
                t.Add(a); t.Add(a + 1); t.Add(b + 1);
                t.Add(a); t.Add(b + 1); t.Add(b);
            }
            // Uç kapakları
            for (int end = 0; end < 2; end++)
            {
                int i = end == 0 ? 0 : path.Count - 1;
                Vector3 tangent = end == 0 ? (path[0] - path[1]).normalized : (path[i] - path[i - 1]).normalized;
                int ring = start + i * row;
                int c = v.Count;
                v.Add(path[i]); n.Add(tangent); uv.Add(new Vector2(0.5f, 0.5f));
                int capStart = v.Count;
                for (int s = 0; s <= sides; s++) { v.Add(v[ring + s]); n.Add(tangent); uv.Add(Vector2.zero); }
                for (int s = 0; s < sides; s++)
                {
                    if (end == 0) { t.Add(c); t.Add(capStart + s + 1); t.Add(capStart + s); }
                    else { t.Add(c); t.Add(capStart + s); t.Add(capStart + s + 1); }
                }
            }
        }

        /// <summary>
        /// Malzeme anahtarının alt mesh yuvasını (boş da olsa) bu sırada ayırır: sahnedeki renderer'ın malzeme dizisi alt mesh sırasıyla eşleşir;
        /// bir anahtar geometrisiz kalırsa alt mesh sayısı düşer ve fazla malzeme son alt mesh'i yeniden çizer (Ek 4 · E3 11c düzeltmesi).
        /// </summary>
        public void Reserve(string mat) => T(mat);

        /// <summary>Bütün UV'leri tek noktaya kilitler (paket atlasının bir renk şeridini kullanmak için), verilen malzeme anahtarında.</summary>
        public void LockUv(string mat, Vector2 at)
        {
            if (!tris.TryGetValue(mat, out var list)) return;
            foreach (int i in list) uv[i] = at;
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = order.Count;
            for (int i = 0; i < order.Count; i++) mesh.SetTriangles(tris[order[i]], i);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
