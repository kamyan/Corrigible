using System.Collections.Generic;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Tahtanın zemin işaretleri tek dörtgende (SonSalter_BaskinYenileme): yürüme alanı, yol, yeteneğin hedefleri ve alanı, nişan, vurulacak kareler,
    /// uyanma yeri, seçili kişi. Kareler iki 8 × 8 dokuya yazılır, çizimi <c>RaidMarks.shader</c> yapar. Kural bilmez: tahta hangi karede ne
    /// olduğunu söyler, <see cref="Apply"/> bir kez yükler. (x, y) sütun ve satır, 0-7.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class RaidMarksLayer : MonoBehaviour
    {
        public enum Mark { Move, Target, Area, Threat, Aim, Wake, Selected }

        const int N = 8;
        static readonly int CellsA = Shader.PropertyToID("_CellsA"), CellsB = Shader.PropertyToID("_CellsB");

        [Tooltip("Corrigible/RaidMarks malzemesi")] [SerializeField] Material material;

        readonly Color32[] a = new Color32[N * N], b = new Color32[N * N];
        Texture2D textureA, textureB;
        MaterialPropertyBlock block;
        Mesh mesh;
        bool dirty = true;

        void Awake() { Init(); Apply(); }

        /// <summary>Dokular ve dörtgen; düzenleme kipinde (EditMode testleri tahtayı Awake'siz kurar) ilk <see cref="Apply"/>'da.</summary>
        void Init()
        {
            if (textureA != null) return;
            textureA = NewTexture(); textureB = NewTexture(); block = new MaterialPropertyBlock();
            // Tahtanın kök uzayında: (0,0) karesinin kuzeybatı köşesi başlangıç, satır −z'ye büyür; uv kare sayısıdır
            mesh = new Mesh { name = "Raid marks", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(new[] { new Vector3(0, 0, 0), new Vector3(N, 0, 0), new Vector3(N, 0, -N), new Vector3(0, 0, -N) });
            mesh.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(N, 0), new Vector2(N, N), new Vector2(0, N) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0); mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = GetComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }

        void OnDestroy() { Kill(textureA); Kill(textureB); Kill(mesh); }
        static void Kill(Object o) { if (o == null) return; if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        static Texture2D NewTexture() => new Texture2D(N, N, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };

        /// <summary>İşaret bu karede çizili mi (testler ve kabinin saydamlaşması okur).</summary>
        public bool Has(int x, int y, Mark mark)
        {
            if (x < 0 || y < 0 || x >= N || y >= N) return false;
            int i = y * N + x;
            return mark switch
            {
                Mark.Move => a[i].r, Mark.Target => a[i].g, Mark.Area => a[i].b, Mark.Threat => a[i].a,
                Mark.Aim => b[i].r, Mark.Wake => b[i].b, _ => b[i].a,
            } > 0;
        }
        /// <summary>Karede yol çizgisi var mı.</summary>
        public bool HasPath(int x, int y) => b[y * N + x].g > 0;
        public Material Material => material;

        /// <summary>Bütün işaretleri siler; <see cref="Apply"/>'a kadar ekranda değişmez.</summary>
        public void Clear() { for (int i = 0; i < a.Length; i++) { a[i] = default; b[i] = default; } dirty = true; }

        /// <summary>Yol dışındaki işaretleri siler: yolu fare, ötekileri durum değiştirir.</summary>
        public void ClearTiles() { for (int i = 0; i < a.Length; i++) { a[i] = default; b[i] = new Color32(0, b[i].g, 0, 0); } dirty = true; }

        public void Clear(Mark mark) { for (int k = 0; k < a.Length; k++) Set(k % N, k / N, mark, false); }

        public void Set(int x, int y, Mark mark, bool on = true)
        {
            if (x < 0 || y < 0 || x >= N || y >= N) return;
            int i = y * N + x; byte v = on ? (byte)255 : (byte)0; dirty = true;
            switch (mark)
            {
                case Mark.Move: a[i].r = v; break;
                case Mark.Target: a[i].g = v; break;
                case Mark.Area: a[i].b = v; break;
                case Mark.Threat: a[i].a = v; break;
                case Mark.Aim: b[i].r = v; break;
                case Mark.Wake: b[i].b = v; break;
                case Mark.Selected: b[i].a = v; break;
            }
        }

        public void Set(IEnumerable<(int x, int y)> tiles, Mark mark) { foreach (var (x, y) in tiles) Set(x, y, mark); }

        /// <summary>Yürüyüş yolu: ilk kare kişinin, son kare varış; ikisine nokta konmaz.</summary>
        public void SetPath(IReadOnlyList<(int x, int y)> path)
        {
            for (int i = 0; i < b.Length; i++) b[i].g = 0;
            dirty = true;
            if (path == null) return;
            for (int i = 1; i + 1 < path.Count; i++) b[path[i].y * N + path[i].x].g = (byte)(Way(path[i], path[i - 1]) | Way(path[i], path[i + 1]));
        }

        static int Way((int x, int y) from, (int x, int y) to) => to.y < from.y ? 1 : to.x > from.x ? 2 : to.y > from.y ? 4 : 8;

        /// <summary>Dokuları yükler; değişen yoksa bir şey yapmaz.</summary>
        public void Apply()
        {
            if (!dirty) return;
            Init();
            dirty = false;
            // Dokunun ilk satırı v = 0'dır; gölgelendirici satırı doğrudan okur
            textureA.SetPixels32(a); textureA.Apply(false); textureB.SetPixels32(b); textureB.Apply(false);
            block.SetTexture(CellsA, textureA); block.SetTexture(CellsB, textureB); GetComponent<MeshRenderer>().SetPropertyBlock(block);
        }
    }
}
