using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>Bina planı çizilirken ilerleyen kenarın beyaz parıltısı (SonSalter_IlkSaatler PROMPT §6): ortasında dolu, iki yanına doğru sönen dik şerit.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PlanRevealEdge : MaskableGraphic
    {
        /// <summary>Şeridin bütün eni ÷ token'daki genişlik (parıltının iki yandaki sönen ucu).</summary>
        public const float Tails = 1.35f;
        static readonly float[] Profile = { 0, 0.3f, 0.72f, 0.3f, 0 };

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            int n = Profile.Length;
            for (int i = 0; i < n; i++)
            {
                float x = Mathf.Lerp(r.xMin, r.xMax, i / (n - 1f));
                Color32 c = new Color(color.r, color.g, color.b, color.a * Profile[i]);
                vh.AddVert(new Vector3(x, r.yMin), c, Vector4.zero);
                vh.AddVert(new Vector3(x, r.yMax), c, Vector4.zero);
            }
            for (int i = 0; i < 2 * (n - 1); i += 2) { vh.AddTriangle(i, i + 1, i + 3); vh.AddTriangle(i, i + 3, i + 2); }
        }
    }
}
