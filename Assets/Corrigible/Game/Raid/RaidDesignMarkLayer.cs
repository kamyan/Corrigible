using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Ek 4 · E5 B3b: tasarımın yer işaretlerini ve yürüyüş yolunu <see cref="RaidBoard3D"/>'nin işaret kökünde çizer (bileşen değil; tahta
    /// her <see cref="RaidBoard3D.Build"/>'te yenisini kurar). İşaretler türe göre havuzlanır: <see cref="Begin"/> → <see cref="Put"/> …
    /// → <see cref="End"/> bir karenin işaretlerini yazar, kullanılmayanlar gizlenir. Düzlemler yatay (normal +y), doku tuvalinin üstü
    /// tahta dünyasında +z'de (tasarımın PlaneGeometry'si −π/2 döner; tasarım z'si ters). Yol tek ağ: kesik parçalar, köşe daireleri, uç
    /// üçgeni (board7.js:123–129).
    /// </summary>
    public sealed class RaidDesignMarkLayer
    {
        public enum Kind { Walk, Hover, Exit, Target, Incoming, Brackets, BracketHot, Guide, Rings, Sel, HoverObj, TargetX, Vent, Ghost }

        static readonly int KindCount = Enum.GetValues(typeof(Kind)).Length;
        static Mesh unitQuad;

        readonly RaidDesignMarks spec;
        readonly Transform root;
        readonly List<MeshRenderer>[] pools;
        readonly int[] used;
        readonly List<(Kind kind, int x, int y)> shown = new List<(Kind, int, int)>();
        MeshRenderer pathRenderer, pathFreeRenderer;
        Mesh pathMesh, pathFreeMesh;

        public RaidDesignMarkLayer(RaidDesignMarks spec, Transform root)
        {
            this.spec = spec ?? throw new ArgumentNullException(nameof(spec));
            this.root = root;
            pools = new List<MeshRenderer>[KindCount];
            for (int i = 0; i < KindCount; i++) pools[i] = new List<MeshRenderer>();
            used = new int[KindCount];
        }

        /// <summary>Son <see cref="End"/>'de görünen işaretler (tür, kare); testler okur.</summary>
        public IReadOnlyList<(Kind kind, int x, int y)> Shown => shown;
        /// <summary>Çizili yolun ağı (yoksa null; testler okur).</summary>
        public Mesh PathMesh => pathRenderer != null && pathRenderer.gameObject.activeSelf ? pathMesh : null;
        /// <summary>Çizili yolun bantta bedava parçasının ağı (Ek5-S156 a; yoksa null; testler okur).</summary>
        public Mesh PathFreeMesh => pathFreeRenderer != null && pathFreeRenderer.gameObject.activeSelf ? pathFreeMesh : null;

        public void Begin()
        {
            Array.Clear(used, 0, used.Length);
            shown.Clear();
        }

        /// <summary>(x, y) karesine işaret; <paramref name="baseY"/> karenin üst yüzü (zemin 0, duvar bloğu üstü).</summary>
        public void Put(Kind kind, int x, int y, float baseY = 0)
        {
            var material = MaterialOf(kind);
            if (material == null || root == null) return;
            int i = (int)kind;
            var pool = pools[i];
            if (used[i] == pool.Count) pool.Add(NewQuad(kind, material));
            var r = pool[used[i]++];
            float s = SizeOf(kind);
            var p = RaidBoard3D.W(x, y);
            r.transform.localPosition = new Vector3(p.x, baseY + HeightOf(kind), p.z);
            r.transform.localScale = new Vector3(s, 1, s);
            if (!r.gameObject.activeSelf) r.gameObject.SetActive(true);
            shown.Add((kind, x, y));
        }

        /// <summary>Başka katmanın çizdiği işaret (<see cref="RaidMarksLayer"/>): düzlem kurulmaz, <see cref="Shown"/> bilir.</summary>
        public void Note(Kind kind, int x, int y) => shown.Add((kind, x, y));

        public void End()
        {
            for (int i = 0; i < KindCount; i++)
                for (int j = used[i]; j < pools[i].Count; j++)
                    if (pools[i][j] != null && pools[i][j].gameObject.activeSelf) pools[i][j].gameObject.SetActive(false);
        }

        /// <summary>Bütün işaretleri gizler (yol hariç).</summary>
        public void HideAll() { Begin(); End(); }

        public Material MaterialOf(Kind kind) => kind switch
        {
            Kind.Walk => spec.walk, Kind.Hover => spec.hover, Kind.Exit => spec.exit, Kind.Target => spec.target,
            Kind.Incoming => spec.incoming, Kind.Brackets => spec.brackets, Kind.BracketHot => spec.bracketHot, Kind.Guide => spec.guide,
            Kind.Rings => spec.rings, Kind.Sel => spec.sel,
            Kind.HoverObj => spec.hoverObj, Kind.TargetX => spec.targetX, Kind.Vent => spec.vent, Kind.Ghost => spec.ghost, _ => null,
        };

        public float SizeOf(Kind kind) => kind switch
        {
            Kind.Guide => spec.guideSize, Kind.Rings => spec.ringsSize, Kind.Sel => spec.selSize,
            Kind.HoverObj => spec.hoverObjSize, Kind.Vent => spec.ventSize, Kind.Ghost => spec.ghostSize, _ => spec.size,
        };

        public float HeightOf(Kind kind) => kind switch
        {
            Kind.Walk => spec.yWalk, Kind.Hover => spec.yHover, Kind.Exit => spec.yExit, Kind.Target => spec.yTarget,
            Kind.Incoming => spec.yIncoming, Kind.Brackets => spec.yBrackets, Kind.BracketHot => spec.yBrackets, Kind.Guide => spec.yGuide,
            Kind.Rings => spec.yRings, Kind.Sel => spec.ySel,
            Kind.HoverObj => spec.yHoverObj, Kind.TargetX => spec.yTargetX, Kind.Vent => spec.yVent, Kind.Ghost => spec.yGhost, _ => spec.yWalk,
        };

        MeshRenderer NewQuad(Kind kind, Material material)
        {
            var go = new GameObject("Design mark " + kind, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.GetComponent<MeshFilter>().sharedMesh = UnitQuad();
            var r = go.GetComponent<MeshRenderer>();
            Flat(r, material);
            return r;
        }

        static void Flat(MeshRenderer r, Material material)
        {
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        /// <summary>1 × 1 yatay kare (merkez kökte, normal +y); UV (0, 0) −x −z köşesinde, v +z'ye.</summary>
        public static Mesh UnitQuad()
        {
            if (unitQuad != null) return unitQuad;
            unitQuad = new Mesh { name = "Design mark quad", hideFlags = HideFlags.HideAndDontSave };
            unitQuad.SetVertices(new List<Vector3> { new Vector3(-0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f) });
            unitQuad.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            unitQuad.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
            unitQuad.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            unitQuad.RecalculateBounds();
            return unitQuad;
        }

        // ------------------------------------------------------------------ yol
        /// <summary>
        /// Kare merkezlerinden geçen kesik yol (ilk kare birimin karesi); iki kareden kısaysa siler. Ek5-S156 (a): <paramref name="free"/> adım
        /// başına (yolun kare sayısı − 1) bantta okun yönündeki bedava adım; ardışık bedava adımlar tek ince parçadır (tasarımın <c>pathFree</c>'si,
        /// aboard8.js:154–158: köşe noktası yalnız parçanın başında ve sonunda), ince parça <see cref="RaidDesignMarks.pathFree"/> ile ayrı
        /// çizilir. Bedava adım yoksa ya da ince malzeme boşsa yol bugünkü gibi (her kare bir köşe).
        /// <paramref name="freeOnly"/>: yalnız ince parça; yolun noktaları <see cref="RaidMarksLayer"/>'da.
        /// </summary>
        public void SetPath(IList<(int x, int y)> path, IList<bool> free = null, bool freeOnly = false)
        {
            if (path == null || path.Count < 2 || spec.path == null || root == null) { ClearPath(); return; }
            if (pathRenderer == null) pathRenderer = PathRenderer("Design move path", spec.path);
            var points = new List<Vector2>(path.Count);
            var thin = new List<bool>(path.Count);
            bool any = spec.pathFree != null && free != null && free.Count == path.Count - 1 && free.Any(f => f);
            for (int i = 0; i < path.Count; i++)
            {
                var w = RaidBoard3D.W(path[i].x, path[i].y);
                // Bedava adım bir önceki bedava adımın devamıysa parça uzar (bant düz, okun yönü tek)
                if (any && i >= 2 && free[i - 1] && free[i - 2]) { points[points.Count - 1] = new Vector2(w.x, w.z); continue; }
                points.Add(new Vector2(w.x, w.z));
                if (i > 0) thin.Add(any && free[i - 1]);
            }
            var mesh = PathMeshOf(points, spec, any ? thin : null, false);
            if (pathMesh != null) Kill(pathMesh);
            pathMesh = mesh;
            pathRenderer.GetComponent<MeshFilter>().sharedMesh = mesh;
            pathRenderer.gameObject.SetActive(!freeOnly);
            if (pathFreeMesh != null) Kill(pathFreeMesh);
            pathFreeMesh = null;
            if (!any) { if (pathFreeRenderer != null) pathFreeRenderer.gameObject.SetActive(false); return; }
            if (pathFreeRenderer == null) pathFreeRenderer = PathRenderer("Design move path (free)", spec.pathFree);
            pathFreeMesh = PathMeshOf(points, spec, thin, true);
            pathFreeRenderer.GetComponent<MeshFilter>().sharedMesh = pathFreeMesh;
            pathFreeRenderer.gameObject.SetActive(true);
        }

        MeshRenderer PathRenderer(string name, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            var r = go.GetComponent<MeshRenderer>();
            Flat(r, material);
            return r;
        }

        public void ClearPath()
        {
            if (pathRenderer != null) pathRenderer.gameObject.SetActive(false);
            if (pathFreeRenderer != null) pathFreeRenderer.gameObject.SetActive(false);
        }

        /// <summary>Ağları bırakır (tahta yeniden kurulurken ya da yok olurken).</summary>
        public void Release()
        {
            if (pathMesh != null) Kill(pathMesh);
            if (pathFreeMesh != null) Kill(pathFreeMesh);
            pathMesh = pathFreeMesh = null;
        }

        static void Kill(UnityEngine.Object o) { if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o); }

        /// <summary>
        /// Tasarımın yolu (board7.js:123–129; tahta dünyasının XZ düzleminde noktalar): her parça boyunca <c>pathSegment.x</c> uzunluğunda,
        /// <c>pathSegment.y</c> eninde kesikler <c>pathStep</c> arayla; ilk parça baştan <c>pathTrimStart</c>, son parça sondan
        /// <c>pathTrimEnd</c>, köşelerde <c>pathCornerGap</c> kırpılır; iç köşelerde daire; son parçanın yönünde, uçtan
        /// <c>pathArrowBack</c> geride üçgen.
        /// </summary>
        public static Mesh PathMeshOf(IList<Vector2> pts, RaidDesignMarks spec) => PathMeshOf(pts, spec, null, false);

        /// <summary>
        /// Ek5-S156 (a): <paramref name="thin"/> parça başına (nokta sayısı − 1) bantta bedava parça mı. <paramref name="freePart"/> false: sayılan
        /// parçaların kesikleri, köşe daireleri ve uç (yolun malzemesi); true: yalnız bedava parçaların ince kesikleri (<c>pathFreeSegment</c>,
        /// <c>pathFreeStep</c>; aboard8.js:156 <c>thin</c>). Kırpılar ikisinde aynı. <paramref name="thin"/> null: bütün parçalar sayılan.
        /// </summary>
        public static Mesh PathMeshOf(IList<Vector2> pts, RaidDesignMarks spec, IList<bool> thin, bool freePart)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < pts.Count - 1; i++)
            {
                bool isThin = thin != null && i < thin.Count && thin[i];
                if (isThin != freePart) continue;
                float len = isThin ? spec.pathFreeSegment.x : spec.pathSegment.x, half = (isThin ? spec.pathFreeSegment.y : spec.pathSegment.y) * 0.5f;
                float step = isThin ? spec.pathFreeStep : spec.pathStep;
                Vector2 a = pts[i], b = pts[i + 1];
                float L = Vector2.Distance(a, b);
                if (L < 1e-5f) continue;
                Vector2 d = (b - a) / L, n = new Vector2(-d.y, d.x);
                float s0 = i == 0 ? spec.pathTrimStart : spec.pathCornerGap, s1 = i == pts.Count - 2 ? spec.pathTrimEnd : spec.pathCornerGap;
                for (float s = s0; s < L - s1; s += step)
                {
                    float e = Mathf.Min(s + len, L - s1);
                    Vector2 p0 = a + d * s, p1 = a + d * e;
                    Tri(v, t, To3(p0 - n * half, spec.pathY), To3(p1 - n * half, spec.pathY), To3(p1 + n * half, spec.pathY));
                    Tri(v, t, To3(p0 - n * half, spec.pathY), To3(p1 + n * half, spec.pathY), To3(p0 + n * half, spec.pathY));
                }
            }
            if (freePart) return Finish(v, t);
            for (int i = 1; i < pts.Count - 1; i++)
            {
                var c = To3(pts[i], spec.pathJointY);
                for (int s = 0; s < spec.pathJointSegments; s++)
                {
                    float a0 = 2 * Mathf.PI * s / spec.pathJointSegments, a1 = 2 * Mathf.PI * (s + 1) / spec.pathJointSegments;
                    Tri(v, t, c, c + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * spec.pathJointRadius, c + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * spec.pathJointRadius);
                }
            }
            if (pts.Count >= 2 && spec.pathArrow != null && spec.pathArrow.Length == 3)
            {
                Vector2 end = pts[pts.Count - 1], prev = pts[pts.Count - 2];
                var dir = (end - prev).normalized;
                if (dir != Vector2.zero)
                {
                    var nrm = new Vector2(-dir.y, dir.x);
                    var at = end - dir * spec.pathArrowBack;
                    Vector3 P(Vector2 q) => To3(at + dir * q.x + nrm * q.y, spec.pathArrowY);
                    Tri(v, t, P(spec.pathArrow[0]), P(spec.pathArrow[1]), P(spec.pathArrow[2]));
                }
            }
            return Finish(v, t);
        }

        static Mesh Finish(List<Vector3> v, List<int> t)
        {
            var m = new Mesh { name = "Design move path", hideFlags = HideFlags.DontSave };
            var normals = new List<Vector3>(v.Count);
            for (int i = 0; i < v.Count; i++) normals.Add(Vector3.up);
            m.SetVertices(v); m.SetNormals(normals); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        static Vector3 To3(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        /// <summary>Üçgen; sarım yukarı bakacak biçimde düzeltilir (Unity ön yüzü: (b − a) × (c − a) normal yönünde).</summary>
        static void Tri(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            if (Vector3.Cross(b - a, c - a).y >= 0) t.AddRange(new[] { i, i + 1, i + 2 });
            else t.AddRange(new[] { i, i + 2, i + 1 });
        }
    }
}
