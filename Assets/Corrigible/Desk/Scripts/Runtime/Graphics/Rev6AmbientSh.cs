using UnityEngine;
using UnityEngine.Rendering;

namespace Corrigible.Desk
{
    /// <summary>
    /// Önceden hesaplanmış ortam sondası (Ek 4 · E4 3c; PROMPT §2.5): roomenv gökyüzünün (<c>Rev6Env_R0</c>, dönüş 0) Unity'nin Skybox
    /// ortamında ürettiği SH (L2, 3 kanal × 9 katsayı). Editörde geçici bir ek sahnede <c>DynamicGI.UpdateEnvironment</c> ile çıkarılır;
    /// çalışma anında <c>DynamicGI</c> yok, <c>SiginakPosePost</c> K9 pozunda <c>RenderSettings.ambientProbe</c>'a bunu yazar.
    /// </summary>
    public sealed class Rev6AmbientSh : ScriptableObject
    {
        public const int Count = 27;

        [Tooltip("SphericalHarmonicsL2[kanal, i] sırasıyla: önce R'nin 9 katsayısı, sonra G, sonra B.")]
        [SerializeField] float[] coefficients = new float[Count];
        [Tooltip("Kaynak (gökyüzü malzemesi, dönüş, ortam şiddeti).")]
        [SerializeField] string source = "";

        public string Source => source;

        /// <summary>Kayıtlı katsayıların SH'ı (dizi eksikse sıfır).</summary>
        public SphericalHarmonicsL2 Probe
        {
            get
            {
                var sh = new SphericalHarmonicsL2();
                if (coefficients == null || coefficients.Length < Count) return sh;
                for (int c = 0; c < 3; c++)
                for (int i = 0; i < 9; i++)
                    sh[c, i] = coefficients[c * 9 + i];
                return sh;
            }
        }

        public void Set(SphericalHarmonicsL2 sh, string from)
        {
            if (coefficients == null || coefficients.Length != Count) coefficients = new float[Count];
            for (int c = 0; c < 3; c++)
            for (int i = 0; i < 9; i++)
                coefficients[c * 9 + i] = sh[c, i];
            source = from ?? "";
        }
    }
}
