using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>Zaman çizelgesinin değerlerini <c>CrtReveal.shader</c>'a yazar. Çizim dokusu RawImage'ın <c>texture</c>'ıdır (<c>_MainTex</c>).</summary>
    public static class CrtRevealMaterial
    {
        static readonly int Raid = Shader.PropertyToID("_CrtRaid"), Half = Shader.PropertyToID("_CrtHalf"), Board = Shader.PropertyToID("_CrtBoard"),
            ScanY = Shader.PropertyToID("_CrtScanY"), Flat = Shader.PropertyToID("_CrtFlat"), Colour = Shader.PropertyToID("_CrtColour"),
            Flash = Shader.PropertyToID("_CrtFlash"), RollY = Shader.PropertyToID("_CrtRollY"), LinePhase = Shader.PropertyToID("_CrtLinePhase"),
            Glitch = Shader.PropertyToID("_CrtGlitch"), Frame = Shader.PropertyToID("_CrtFrame"), Veil = Shader.PropertyToID("_CrtVeil");

        /// <summary>Ekranın 1080 birimindeki yarısı (16:9'da 960, 540); <c>SadeRaidCameraFraming.ScreenScale</c> ile aynı ölçek.</summary>
        public static Vector2 HalfScreen(float pixelWidth, float pixelHeight)
        {
            float scale = Mathf.Min(pixelWidth / 1920f, pixelHeight / 1080f);
            return new Vector2(pixelWidth / scale * 0.5f, pixelHeight / scale * 0.5f);
        }

        /// <summary>Katman görünmez (perde kapalı): kamera ısınırken eski katman ekranda kalır.</summary>
        public static void Hide(Material m) => m.SetFloat(Veil, -9);

        public static void Bind(Material m, Texture raid, Vector2 half)
        {
            m.SetTexture(Raid, raid);
            m.SetVector(Half, new Vector4(half.x, half.y, 0, 0));
        }

        /// <param name="glitch">Atlamanın ilk iki karesi: satırlar zaman çizelgesinden bağımsız kayar (§7).</param>
        public static void Apply(Material m, float t, bool glitch = false) => Apply(m, t, t, glitch);

        /// <param name="t">Çizelge anı (<see cref="CrtRevealSchedule.Canon"/>).</param>
        /// <param name="real">Gerçek an: yuvarlanan bant, tarama çizgileri ve karıncalanma rapor uzarken de akar.</param>
        public static void Apply(Material m, float t, float real, bool glitch)
        {
            Vector2 center = CrtRevealTimeline.Center(t);
            m.SetVector(Board, new Vector4(CrtRevealTimeline.Scale(t), center.x, center.y, 0));
            m.SetFloat(ScanY, CrtRevealTimeline.ScanY(t));
            m.SetFloat(Flat, CrtRevealTimeline.Flat(t));
            m.SetFloat(Colour, CrtRevealTimeline.Colour(t));
            m.SetFloat(Flash, CrtRevealTimeline.Flash(t));
            m.SetFloat(RollY, CrtRevealTimeline.RollY(real));
            m.SetFloat(LinePhase, CrtRevealTimeline.LinePhase(real));
            m.SetFloat(Glitch, glitch || CrtRevealTimeline.Glitch(t) ? 1 : 0);
            m.SetFloat(Veil, CrtRevealTimeline.Veil(t));
            // Karıncalanma saniyede 60 kez değişir; kare hızına bağlı değil
            m.SetFloat(Frame, Mathf.FloorToInt(real * 60));
        }
    }
}
