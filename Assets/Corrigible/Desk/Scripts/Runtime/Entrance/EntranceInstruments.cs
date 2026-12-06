using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Sahanlığın ışıyan parçaları (Rev6 Aşama 2; Ek 4 · E1 3d/3e): iki kafesli lambanın camı (sağ ve sol ayrı söner; M3'te önce sağ,
    /// sonra sol) ve ÇIKIŞ kutusunun üç gösterge lambası (GLB <c>cikis_govde</c> Node-3/5/7: yeşil, kırmızı, sarı). Hepsi URP/Lit
    /// ışıması (<c>_EmissionColor</c>, <c>_EMISSION</c>). Paylaşılan malzemelere dokunmaz (ÇIKIŞ lambalarının MAT16/17/18'i dolabın kanal
    /// lambalarıyla ortak, K43): parlaklık renderer başına MaterialPropertyBlock ile ölçeklenir. Oyun durumuna dokunmaz.
    /// <para>
    /// Dolabın gösterge lambaları da (kapalı model <c>ayarlar_dolabi</c> Node-3/5/7) aynı yoldan yanar (8d tur 15; seviye 1; M3'te bir artık
    /// seviyeye kısılır, tur 29, <see cref="SetIndicators"/>):
    /// malzemenin HDR ışıması GPU'ya sRGB → doğrusal çevrilmeden gidiyor, <c>MaterialPropertyBlock.SetColor</c> çeviriyor. Kanıt: aynı
    /// değer <c>SetVector</c>'la (çevrilmeden) verilince kare malzemeyle aynı, <c>SetColor</c>'la verilince tasarımın lambası. Ek 4'ün
    /// ışıma değerleri (K29) gama yazıldığı için malzemeyle yanan lamba soluk ve beyazımsı kalıyordu.
    /// </para>
    /// </summary>
    public sealed class EntranceInstruments : MonoBehaviour
    {
        [Tooltip("Sağ ve sol lambanın camı (emisyon _EmissionColor × seviye).")]
        [SerializeField] Renderer rightGlass, leftGlass;

        [Tooltip("ÇIKIŞ kutusunun gösterge lambaları (emisyon _EmissionColor × seviye; ana şalter inince söner).")]
        [SerializeField] Renderer[] exitLamps = new Renderer[0];

        [Tooltip("Dolabın gösterge lambaları (MAT16/17/18, ÇIKIŞ'la ortak): menüde yanık (seviye 1), M3'te artık seviyeye kısılır; ışıma ÇIKIŞ'takiyle aynı yoldan (MaterialPropertyBlock).")]
        [SerializeField] Renderer[] cabinetLamps = new Renderer[0];

        MaterialPropertyBlock block;

        void OnEnable()
        {
            // Malzemeyle yanan lamba ışımayı doğrusala çevirmeden alır (sınıf notu); blok çevirir. Açılış bunlara dokunmaz; M3'te SetIndicators kısar.
            if (cabinetLamps == null) return;
            foreach (var lamp in cabinetLamps) Glow(lamp, 1);
        }

        public void Configure(Renderer right, Renderer left, Renderer[] exit)
        {
            rightGlass = right; leftGlass = left; exitLamps = exit ?? new Renderer[0];
        }

        /// <summary>Lamba camının parlaklığı (0 sönük, 1 yanık); <paramref name="right"/> sağ lamba.</summary>
        public void SetLamp(bool right, float level) => Glow(right ? rightGlass : leftGlass, level);

        /// <summary>İki lamba ve ÇIKIŞ göstergeleri birlikte (açılış ve kapanış).</summary>
        public void SetPower(float level)
        {
            SetLamp(true, level);
            SetLamp(false, level);
            SetExitIndicators(level);
        }

        /// <summary>ÇIKIŞ kutusunun gösterge lambaları (ana şalter inince söner).</summary>
        public void SetExitIndicators(float level)
        {
            if (exitLamps == null) return;
            foreach (var lamp in exitLamps) Glow(lamp, level);
        }

        /// <summary>
        /// M3'te ÇIKIŞ'ın (<paramref name="exitLevel"/>) ve kapalı dolabın (<paramref name="cabinetLevel"/>) gösterge lambaları (Ek 4 · E1
        /// 8d tur 26 ve 29). Tasarımın dizi panosunun 2. paneli M0 karesinin karartılmışıdır: ÇIKIŞ'ın lambaları orada sönüğe yakın
        /// (M0'a doğrusal oran ≈ 0,03), dolabınkiler ise çevrelerindeki dolap yüzüyle aynı oranda kararmış ama yanık (≈ 0,10–0,19).
        /// Dolabınkiler yalnız burada kısılır; açılışta ve ÇIKIŞ'ta yanık kalır (OnEnable).
        /// </summary>
        public void SetIndicators(float exitLevel, float cabinetLevel)
        {
            SetExitIndicators(exitLevel);
            if (cabinetLamps == null) return;
            foreach (var lamp in cabinetLamps) Glow(lamp, cabinetLevel);
        }

        void Glow(Renderer glass, float level)
        {
            if (glass == null) return;
            var m = glass.sharedMaterial;
            if (m == null || !m.IsKeywordEnabled("_EMISSION")) return;
            block ??= new MaterialPropertyBlock();
            glass.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", m.GetColor("_EmissionColor") * Mathf.Clamp01(level));
            glass.SetPropertyBlock(block);
        }
    }
}
