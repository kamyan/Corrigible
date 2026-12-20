using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// K4 panosundaki bir kâğıt (Ek 5 · Ek5-F1): <c>e5_k4_*</c> kâğıt malzemesinin ışık haritasını kâğıdın panodaki yerinden, üstten alta
    /// geçişini kâğıdın kendi boyundan örnekletir (<see cref="BoardPaperLight.TilingOf"/>). Yer, boy değişince (kart sürüklenince) yeniden yazılır;
    /// malzeme kopyalanmaz (özellik bloğu). Mesh'in UV0'ı sınırlarında 0–1 olmalı (eğik kâğıdın
    /// kenar şeridi sınırın 1 px dışına taşar: sınır kâğıdındır). Eğim (≤ 0,6°) sayılmaz.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class BoardPaper : MonoBehaviour
    {
        static readonly int MapSt = Shader.PropertyToID("_BaseMap_ST"), ShadeSt = Shader.PropertyToID("_DetailAlbedoMap_ST");

        [Tooltip("Pano modelinin kökü (yereli BoardLayout'un metre uzayı). Boşsa üstteki PlanningBoardView.")]
        [SerializeField] Transform board;
        [Tooltip("Ayrıntı dokusunun kâğıtta gösterilen kesiti: ölçek (x, y), kayma (z, w). Portre baskısı kâğıdın oranına bununla kırpılır.")]
        [SerializeField] Vector4 crop = new Vector4(1, 1, 0, 0);

        Transform found;
        MeshFilter filter;
        MeshRenderer paper;
        MaterialPropertyBlock block;
        Rect written;

        /// <summary>Kâğıdın pano mm'sindeki dikdörtgeni (mesh sınırlarından); pano bulunmazsa boş.</summary>
        public Rect RectMm
        {
            get
            {
                var root = Board;
                if (filter == null) filter = GetComponent<MeshFilter>();
                if (root == null || filter.sharedMesh == null) return default;
                var b = filter.sharedMesh.bounds;
                var toBoard = root.worldToLocalMatrix * transform.localToWorldMatrix;
                var centre = BoardLayout.LocalToMm(toBoard.MultiplyPoint3x4(b.center));
                var size = new Vector2(toBoard.MultiplyVector(new Vector3(b.size.x, 0, 0)).magnitude, toBoard.MultiplyVector(new Vector3(0, b.size.y, 0)).magnitude) * 1000f;
                return new Rect(centre - size * 0.5f, size);
            }
        }

        Transform Board
        {
            get
            {
                if (board != null) return board;
                if (found == null)
                {
                    var view = GetComponentInParent<PlanningBoardView>(true);
                    found = view != null ? view.transform : null;
                }
                return found;
            }
        }

        public Vector4 Crop => crop;

        public void Configure(Transform boardRoot)
        {
            board = boardRoot;
            Write(true);
        }

        public void Configure(Transform boardRoot, Vector4 shown)
        {
            crop = shown;
            Configure(boardRoot);
        }

        void OnTransformParentChanged() => found = null;

        void OnEnable() => Write(true);

        void LateUpdate() => Write(false);

        void Write(bool force)
        {
            var mm = RectMm;
            if (mm.width <= 0 || (!force && Near(mm, written))) return;
            written = mm;
            if (paper == null) paper = GetComponent<MeshRenderer>();
            block ??= new MaterialPropertyBlock();
            BoardPaperLight.TilingOf(mm, out var map, out var shade);
            paper.GetPropertyBlock(block);
            block.SetVector(MapSt, map);
            block.SetVector(ShadeSt, new Vector4(shade.x * crop.x, shade.y * crop.y, shade.z * crop.x + crop.z, shade.w * crop.y + crop.w));
            paper.SetPropertyBlock(block);
        }

        static bool Near(Rect a, Rect b) =>
            Mathf.Abs(a.x - b.x) < 0.05f && Mathf.Abs(a.y - b.y) < 0.05f && Mathf.Abs(a.width - b.width) < 0.05f && Mathf.Abs(a.height - b.height) < 0.05f;
    }
}
