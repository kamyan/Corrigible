using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Bir Graphic'in ağına dikey degrade (Ek 4 · E3 9d: olay tutanağının metal kıskacı, tasarım K8R'de üst #8A8A82 → alt #50524A).
    /// Köşe renkleri, köşenin dikdörtgendeki yüksekliğine göre alt ve üst rengin arasından alınır ve Graphic'in kendi rengiyle çarpılır;
    /// dilimli (Sliced) sprite'ın köşe yuvarlaklığı ve yumuşak kenarı (<c>_aa</c>) korunur. Renkleri yerleşimi yapan yüz yazar
    /// (<see cref="SetColors"/>; tema anahtarından). Yalnız görünüş; ışın ve tıklama değişmez.
    /// </summary>
    [RequireComponent(typeof(Graphic))]
    public sealed class UIVerticalGradient : BaseMeshEffect
    {
        [SerializeField] Color top = Color.white;
        [SerializeField] Color bottom = Color.white;

        public Color Top => top;
        public Color Bottom => bottom;

        /// <summary>Üst ve alt rengi yazar; değiştiyse ağ yenilenir.</summary>
        public void SetColors(Color topColour, Color bottomColour)
        {
            if (top == topColour && bottom == bottomColour) return;
            top = topColour;
            bottom = bottomColour;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh == null || vh.currentVertCount == 0) return;
            var rect = graphic.rectTransform.rect;
            float h = rect.height;
            var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                float t = h > 0f ? Mathf.Clamp01((v.position.y - rect.yMin) / h) : 1f;
                v.color = (Color32)((Color)v.color * Color.Lerp(bottom, top, t));
                vh.SetUIVertex(v, i);
            }
        }
    }
}
