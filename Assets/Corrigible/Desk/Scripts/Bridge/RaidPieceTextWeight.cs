using UnityEngine;
using UnityEngine.Rendering;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Ek5-I7a (Ek5-S104 b): parça yazıları (İKMAL, SOĞUTMA, kapı levhaları) ekran büyüdükçe incelir. Kalınlıkları (<c>pieceText.*.dilate</c>,
    /// malzemenin <c>_IsoPerimeter.x</c>'i) 1080p'nin karesine ayarlı; 4K'da harfler birbirine değiyordu. Baskın kamerası çizmeden önce karenin ölçeğinden
    /// (<see cref="SadeRaidCameraFraming.ScreenScale"/>) genel <c>_PieceTextThin</c>'i yazar, yazı grafiği kalınlığı (1 − değer) ile çarpar. Öbür kameralar
    /// (oda, önizleme, kit sayfaları) ve kapalı bileşen 0 görür: kalınlık malzemedeki gibi. Aynı grafiği kullanan K4 yazıları (e5_k4_yazi_*) bu yüzden aynı kalır.
    /// Edit modda da çalışır: kare çekimi oyunla aynı kalınlığı görür.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class RaidPieceTextWeight : MonoBehaviour
    {
        [Tooltip("Baskın kamerasının kadrajı: kamera, tema ve ölçek kuralı ondan okunur.")]
        [SerializeField] SadeRaidCameraFraming framing;

        static readonly int ThinId = Shader.PropertyToID("_PieceTextThin");

        public SadeRaidCameraFraming Framing => framing;

        /// <summary>Kalınlığın ne kadarı alınır: <c>pieceText.thin.fromScale</c>'de ve altında 0, <c>.toScale</c>'de ve üstünde 1, arası düz çizgi. Token yoksa 0.</summary>
        public static float Thin(RaidTheme theme, float scale) =>
            theme != null && theme.TryNumber("pieceText.thin.fromScale", out float from) && theme.TryNumber("pieceText.thin.toScale", out float to)
                ? Mathf.InverseLerp(from, to, scale) : 0f;

        void OnEnable() => RenderPipelineManager.beginCameraRendering += OnBeginCamera;

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            Shader.SetGlobalFloat(ThinId, 0f);
        }

        void OnBeginCamera(ScriptableRenderContext context, Camera camera) =>
            Shader.SetGlobalFloat(ThinId, framing != null && camera == framing.Camera ? Thin(framing.Theme, SadeRaidCameraFraming.ScreenScale(camera)) : 0f);
    }
}
