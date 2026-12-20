using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Corrigible.Desk
{
    /// <summary>
    /// Ek 4 · E5 B3c: baskın sahnesi açıkken ana ışığın gölge haritasını tasarımın keskinliğine çeker (th_celik.js:14: 4096, tek
    /// kademe ±9). URP'de gölge çözünürlüğü, kademe sayısı ve uzaklığı yalnız boru hattı varlığında durur ve oda ile menü de aynı
    /// <c>PC_RPAsset</c>'i kullanır (2048, 4 kademe, 50; Ek4-S152). Bu bileşen yalnız Play'de, açılınca etkin kalite düzeyinin varlığını
    /// bellekte kopyalar (<see cref="HideFlags.HideAndDontSave"/>; diske yazılmaz), kopyada yalnız bu üç değeri değiştirir ve
    /// <see cref="QualitySettings.renderPipeline"/> olarak atar; kapanınca (sahne boşaltılınca ya da Play biterken) önceki varlığı geri
    /// koyar ve kopyayı yok eder. <c>PC_RPAsset</c>, <c>QualitySettings</c> ve <c>GraphicsSettings</c> değişmez (Ek4-S155). Değerleri tek
    /// seferlik sahne betiği <c>light.key.runtimeShadow</c> tokenlarından yazar; testi tokenla karşılaştırır. Edit modda hiçbir şey yapmaz.
    /// <para>Ek5-I7b (Ek5-S106 (b), Ek5-V423): aynı kopya "İki kat çözünürlük" seçeneğini de taşır (<see cref="SetDoubleScale"/>). Seçenek açıkken yalnız
    /// verilen kamera, yalnız ekrana çizerken <see cref="ScaleFor"/> kadar büyük çizilir; öbür kameralar 1'de kalır. Dokuya çekim de 1'de kalır: URP, son
    /// işlemden sonra geçişi olan kamerayı dokuya 1'den büyük ölçekle yanlış çizer (resim karenin köşesine küçülür). Kapalıyken kameralara bağlanmaz.</para>
    /// </summary>
    public sealed class RaidShadowQuality : MonoBehaviour
    {
        [Tooltip("Ana ışığın gölge haritası (px; light.key.runtimeShadow.resolution).")]
        [SerializeField] int resolution = 4096;
        [Tooltip("Kademe sayısı (light.key.runtimeShadow.cascades).")]
        [SerializeField, Range(1, 4)] int cascades = 1;
        [Tooltip("Gölge uzaklığı (birim; light.key.runtimeShadow.distance). Kamera tahtadan 20 birim geride; tahtanın en uzak köşesi ≈ 25,7.")]
        [SerializeField, Min(1)] float distance = 30f;

        UniversalRenderPipelineAsset clone;
        RenderPipelineAsset previous;
        bool applied;
        Camera doubled;
        bool listening;
        Volume halo;

        public int Resolution => resolution;
        public int Cascades => cascades;
        public float Distance => distance;

        /// <summary>Kopya şu an etkin kalite düzeyinin boru hattı mı.</summary>
        public bool Applied => applied && clone != null && QualitySettings.renderPipeline == clone;

        /// <summary>Kopyanın çizim ölçeği; kopya yokken 1.</summary>
        public float RenderScale => Applied ? clone.renderScale : 1;

        /// <summary>İki kat çözünürlüğü açar ya da kapatır; sonraki karede görünür. Kopyadan önce de çağrılabilir.</summary>
        public void SetDoubleScale(Camera camera, bool on) { doubled = on ? camera : null; Listen(); }

        /// <summary>Ekranın yüksekliğine göre ölçek: en çok <c>render.raid.maxScale</c>, çizilen yükseklik en çok <c>render.raid.maxHeightPx</c>, en az 1.</summary>
        public static float ScaleFor(float screenHeight)
        {
            var t = RaidTheme.Active;
            return t == null || screenHeight <= 0 ? 1 : Mathf.Max(1, Mathf.Min(t.Number("render.raid.maxScale", 1), t.Number("render.raid.maxHeightPx") / screenHeight));
        }

        void OnEnable()
        {
            if (!Application.isPlaying || applied) return;
            var current = QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline;
            if (current is not UniversalRenderPipelineAsset source) return;
            previous = QualitySettings.renderPipeline;
            clone = Instantiate(source);
            clone.name = source.name + " (baskın gölgesi)";
            clone.hideFlags = HideFlags.HideAndDontSave;
            clone.mainLightShadowmapResolution = resolution;
            clone.shadowCascadeCount = cascades;
            clone.shadowDistance = distance;
            QualitySettings.renderPipeline = clone;
            applied = true;
            Listen();
        }

        void Listen()
        {
            bool want = applied && doubled != null;
            if (want == listening) return;
            listening = want;
            if (want) { RenderPipelineManager.beginCameraRendering += BeforeCamera; return; }
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            if (clone != null) clone.renderScale = 1;
            if (halo != null) halo.weight = 0;
        }

        // URP kameranın ölçeğini ve Volume'lerini bu olaydan sonra okur: yazılan değer aynı karede, yalnız bu kamera için geçerlidir
        void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            float scale = camera == doubled && camera.targetTexture == null ? ScaleFor(camera.pixelHeight) : 1;
            clone.renderScale = scale;
            bool quarter = scale > 1 && scale >= RaidTheme.Active.Number("render.raid.bloomQuarterFromScale", float.MaxValue);
            if (quarter && halo == null) halo = Halo();
            if (halo != null) halo.weight = quarter ? 1 : 0;
        }

        // Bloom çizilen boyun yarısından başlar: iki katta ekrandaki hale yarıya iner. Çeyrekten başlayınca kapalı hâlin boyuna döner
        static Volume Halo()
        {
            var volume = new GameObject("Baskın halesi (iki kat)") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = float.MaxValue;
            volume.sharedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile.hideFlags = HideFlags.HideAndDontSave;
            volume.sharedProfile.Add<Bloom>().downscale.Override(BloomDownscaleMode.Quarter);
            return volume;
        }

        void OnDisable() => Restore();

        void OnDestroy() => Restore();

        void Restore()
        {
            if (!applied) return;
            applied = false;
            Listen();
            if (halo != null)
            {
                foreach (var c in halo.sharedProfile.components) CoreUtils.Destroy(c);
                CoreUtils.Destroy(halo.sharedProfile);
                CoreUtils.Destroy(halo.gameObject);
                halo = null;
            }
            if (QualitySettings.renderPipeline == clone) QualitySettings.renderPipeline = previous;
            previous = null;
            if (clone != null) { if (Application.isPlaying) Destroy(clone); else DestroyImmediate(clone); }
            clone = null;
        }
    }
}
