using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Bir eksende saydamlığı değişen düz şerit (SonSalter_BaskinYenileme PROMPT §5): üst kenardaki evre ışığı (aşağı söner) ve evre bandı (iki yana
    /// söner). Duraklar <see cref="Set"/>'le verilir: x kenardan uzaklık (px), y alfa. Dokusuz, arayüzün kendi malzemesiyle.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SoftBandGraphic : MaskableGraphic
    {
        [SerializeField] bool horizontal;
        [SerializeField] Vector2[] stops = System.Array.Empty<Vector2>();

        public Vector2[] Stops => stops;

        /// <param name="along">Duraklar soldan sağa; değilse yukarıdan aşağı.</param>
        public void Set(bool along, Vector2[] points)
        {
            horizontal = along; stops = points ?? System.Array.Empty<Vector2>(); SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var box = GetPixelAdjustedRect();
            for (int i = 0; i < stops.Length; i++)
            {
                Color c = color; c.a *= stops[i].y; float d = stops[i].x;
                vh.AddVert(horizontal ? new Vector3(box.xMin + d, box.yMin) : new Vector3(box.xMin, box.yMax - d), c, Vector2.zero);
                vh.AddVert(horizontal ? new Vector3(box.xMin + d, box.yMax) : new Vector3(box.xMax, box.yMax - d), c, Vector2.zero);
                if (i == 0) continue;
                int n = 2 * i;
                vh.AddTriangle(n - 2, n - 1, n + 1); vh.AddTriangle(n + 1, n, n - 2);
            }
        }
    }
}
