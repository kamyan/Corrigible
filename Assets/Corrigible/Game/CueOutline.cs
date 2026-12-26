using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Corrigible.Game
{
    /// <summary>
    /// İşaretin konturu (SonSalter_IlkSaatler PROMPT §2 ve §3): verilen köklerin görünen ağlarının dış çevresinde ince amber çizgi. Her ağın
    /// köşe normalleri ortalanmış bir kabuğu vardır (keskin köşede çizgi açılmasın); kabuk kaynağın yerini, duruşunu ve açık olup olmadığını
    /// her karede okur, kendi durumu yoktur. Kabuklar kaynağın altında değil bu bileşenin altında durur: parçanın boyu, tıklanması ve
    /// yok edilmesi etkilenmez, geri alınan ya da yeniden kurulan parçanın konturu da kalmaz. Kök istenirse yüzüyle de ambere çalar (<see cref="Root"/>):
    /// renk malzemenin üstüne biner, parçanın kendi malzemesi ve bloğu değişmez.
    /// </summary>
    [DefaultExecutionOrder(200)] // parçalar sallanır, sarsılır: kabuk onlardan sonra oturur
    public sealed class CueOutline : MonoBehaviour
    {
        [Tooltip("CueOutline.shader: şişen kabuk.")]
        [SerializeField] Material shell;
        [Tooltip("CueOutline.shader: gövdenin görünen yüzünü şablona yazan geçiş (renk yok).")]
        [SerializeField] Material mask;
        [Tooltip("İşlemcide okunamayan ağların önceden hazırlanmış kabukları (şalterin kapağı ve kolu); öbürlerinin kabuğu ilk gösterimde kurulur.")]
        [SerializeField] Baked[] baked = System.Array.Empty<Baked>();

        [System.Serializable] public struct Baked { public Mesh source, shell; }

        /// <summary>Çizginin dışındaki yumuşak hale: her kat kalınlığın katı (x) ve alfanın katı (y), içten dışa.</summary>
        static readonly Vector2[] glow = { new Vector2(1.6f, .19f), new Vector2(2.2f, .13f), new Vector2(2.9f, .085f), new Vector2(3.7f, .05f), new Vector2(4.6f, .02f) };

        /// <summary>Kabuğun kameraya yaklaşması, kalınlığın katı (alt kenar zeminin içinde kaybolmasın).</summary>
        const float PullPer = 2.3f;

        /// <summary>Çevresi çizilen kök ve yüzünün ambere çalma payı (0: yalnız kontur).</summary>
        public readonly struct Root
        {
            public readonly Component Target;
            public readonly float Tint;
            public Root(Component target, float tint = 0) { Target = target; Tint = tint; }
        }

        /// <summary>Bir ağın kabuğu ve o anki kaynağı.</summary>
        sealed class Shell { public MeshFilter Filter; public MeshRenderer Renderer; public MeshFilter From; public Renderer FromRenderer; public int Id; }

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Units = Shader.PropertyToID("_Units"), IdOf = Shader.PropertyToID("_Id"), WidenOf = Shader.PropertyToID("_Widen"), FadeOf = Shader.PropertyToID("_Fade"), TintOf = Shader.PropertyToID("_Tint"), PullOf = Shader.PropertyToID("_Pull");
        static readonly Dictionary<Mesh, Mesh> smooth = new Dictionary<Mesh, Mesh>();
        static readonly List<MeshFilter> found = new List<MeshFilter>();

        readonly List<Shell> shells = new List<Shell>();
        readonly List<Root> roots = new List<Root>();
        readonly List<Material[]> numbered = new List<Material[]>();
        MaterialPropertyBlock block;
        Color tint;
        int used;

        /// <summary>Konturu çizilen kökler ve görünen kabuk sayısı (testler okur).</summary>
        public IReadOnlyList<Root> Roots => roots;
        public int Shown { get { int n = 0; foreach (var s in shells) if (s.Renderer != null && s.Renderer.gameObject.activeSelf) n++; return n; } }
        public float Alpha { get; private set; }

        public void Configure(Material shellMaterial, Material maskMaterial, params Baked[] shells) { shell = shellMaterial; mask = maskMaterial; baked = shells; }

        void OnEnable() { foreach (var b in baked) if (b.source != null && b.shell != null) smooth[b.source] = b.shell; }

        /// <summary>Ağın kabuğu var ya da kurulabilir.</summary>
        public static bool Drawable(Mesh mesh) => mesh != null && (mesh.isReadable || smooth.TryGetValue(mesh, out var made) && made != null);

        /// <summary>Yalnız bu köklerin çevresini çizer; <paramref name="alpha"/> 0 ya da boş liste hepsini kapatır.</summary>
        public void Show(IReadOnlyList<Root> targets, Color color, Color face, float units, float alpha)
        {
            Alpha = targets != null && targets.Count > 0 ? alpha : 0;
            if (Alpha <= 0 || shell == null || mask == null) { if (roots.Count > 0 || used > 0) Hide(); return; }
            roots.Clear();
            for (int i = 0; i < targets.Count; i++) roots.Add(targets[i]);
            tint = face;
            block ??= new MaterialPropertyBlock();
            color.a = alpha;
            block.SetColor(BaseColor, color);
            block.SetFloat(Units, units);
            block.SetFloat(PullOf, units * PullPer);
            Sync();
        }

        public void Hide()
        {
            roots.Clear();
            Alpha = 0;
            used = 0;
            Trim();
        }

        void OnDisable() => Hide();

        void OnDestroy()
        {
            foreach (var set in numbered) foreach (var m in set) Kill(m);
            numbered.Clear();
        }

        void LateUpdate() { if (roots.Count > 0) Sync(); }

        /// <summary>Köklerin o anki ağlarını toplar: figürün duruşu, asılan kit ya da istasyonun hâli değişmişse kabuk da değişir.</summary>
        void Sync()
        {
            used = 0;
            for (int i = 0; i < roots.Count; i++)
            {
                if (roots[i].Target == null) continue;
                roots[i].Target.GetComponentsInChildren(false, found);
                tint.a = roots[i].Tint * Alpha;
                block.SetColor(TintOf, tint);
                foreach (var f in found)
                {
                    if (!Drawable(f.sharedMesh) || !f.TryGetComponent<MeshRenderer>(out var r) || !r.enabled || !Solid(f, r)) continue;
                    Place(f, r, i);
                }
            }
            Trim();
        }

        /// <summary>Yazı, ışık halesi ve saydam yüz kontur istemez.</summary>
        static bool Solid(MeshFilter f, MeshRenderer r) =>
            !f.TryGetComponent<TMP_Text>(out _) && !f.TryGetComponent<TMP_SubMesh>(out _) && r.sharedMaterial != null && r.sharedMaterial.renderQueue < (int)RenderQueue.Transparent;

        void Place(MeshFilter from, MeshRenderer renderer, int id)
        {
            if (used == shells.Count) shells.Add(NewShell());
            var s = shells[used++];
            var mesh = Smooth(from.sharedMesh);
            if (s.Filter.sharedMesh != mesh) s.Filter.sharedMesh = mesh;
            if (s.Id != id + 1) { s.Id = id + 1; s.Renderer.sharedMaterials = Numbered(id); }
            s.Renderer.gameObject.layer = from.gameObject.layer;
            var t = s.Filter.transform;
            t.SetPositionAndRotation(from.transform.position, from.transform.rotation);
            t.localScale = from.transform.lossyScale; // bileşenin kökü ölçeksiz durur
            s.Renderer.SetPropertyBlock(block);
            if (!s.Filter.gameObject.activeSelf) s.Filter.gameObject.SetActive(true);
        }

        void Trim() { for (int i = used; i < shells.Count; i++) if (shells[i].Filter != null && shells[i].Filter.gameObject.activeSelf) shells[i].Filter.gameObject.SetActive(false); }

        Shell NewShell()
        {
            var go = new GameObject("Cue shell", typeof(MeshFilter), typeof(MeshRenderer)) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return new Shell { Filter = go.GetComponent<MeshFilter>(), Renderer = r };
        }

        /// <summary>
        /// Bir kökün malzemeleri: şablon, çizgi, hale katları (sıraları kuyrukta; ikinciden sonrakiler ağın son alt ağını yeniden çizer). Her kökün
        /// şablon numarası ayrıdır: arkadaki istasyonun gövdesi öndekinin çizgisini silmesin.
        /// </summary>
        Material[] Numbered(int i)
        {
            i %= 15; // şablonun üst dört biti
            while (numbered.Count <= i)
            {
                float id = 16 * (numbered.Count + 1);
                var set = new Material[2 + glow.Length];
                for (int k = 0; k < set.Length; k++)
                {
                    var m = set[k] = new Material(k == 0 ? mask : shell) { hideFlags = HideFlags.DontSave };
                    m.SetFloat(IdOf, id);
                    if (k < 2) continue;
                    m.SetFloat(WidenOf, glow[k - 2].x); m.SetFloat(FadeOf, glow[k - 2].y);
                    m.renderQueue = shell.renderQueue + k - 1;
                }
                numbered.Add(set);
            }
            return numbered[i];
        }

        /// <summary>Ağın kabuğu: aynı yerdeki köşeler tek köşe, normali yüzlerin açıyla ağırlıklı ortalaması; bütün alt ağlar bir arada.</summary>
        public static Mesh Smooth(Mesh source)
        {
            if (smooth.TryGetValue(source, out var made) && made != null) return made;
            made = Shape(source);
            made.hideFlags = HideFlags.DontSave;
            made.UploadMeshData(true);
            return smooth[source] = made;
        }

        /// <summary>Kabuğun kendisi (hazır kabukları da bu kurar).</summary>
        public static Mesh Shape(Mesh source)
        {
            var points = source.vertices;
            var corners = source.triangles;
            var at = new Dictionary<Vector3Int, int>(points.Length);
            var of = new int[points.Length];
            var v = new List<Vector3>(points.Length);
            float grid = Mathf.Max(1e-6f, source.bounds.size.magnitude * 2e-5f);
            for (int i = 0; i < points.Length; i++)
            {
                var key = Vector3Int.RoundToInt(points[i] / grid);
                if (!at.TryGetValue(key, out int k)) { at[key] = k = v.Count; v.Add(points[i]); }
                of[i] = k;
            }
            var normals = new Vector3[v.Count];
            var t = new List<int>(corners.Length);
            for (int i = 0; i + 2 < corners.Length; i += 3)
            {
                int a = of[corners[i]], b = of[corners[i + 1]], c = of[corners[i + 2]];
                if (a == b || b == c || c == a) continue;
                t.Add(a); t.Add(b); t.Add(c);
                var n = Vector3.Cross(v[b] - v[a], v[c] - v[a]).normalized;
                normals[a] += n * Vector3.Angle(v[b] - v[a], v[c] - v[a]);
                normals[b] += n * Vector3.Angle(v[c] - v[b], v[a] - v[b]);
                normals[c] += n * Vector3.Angle(v[a] - v[c], v[b] - v[c]);
            }
            for (int i = 0; i < normals.Length; i++) normals[i] = normals[i] == Vector3.zero ? Vector3.up : normals[i].normalized;
            // İki alt ağ aynı üçgenler (0: şablon, 1: kabuk): iki malzeme sırayla çizer
            var mesh = new Mesh { name = source.name + " (kontur)", indexFormat = v.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16, subMeshCount = 2 };
            mesh.SetVertices(v);
            mesh.SetNormals(normals);
            mesh.SetTriangles(t, 0);
            mesh.SetTriangles(t, 1);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Kill(Object o) { if (o == null) return; if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
    }
}
