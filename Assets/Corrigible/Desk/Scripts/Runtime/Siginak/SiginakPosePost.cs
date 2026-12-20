using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Corrigible.Desk
{
    /// <summary>
    /// K9 pozunun son işlemi ve ortamı (Ek 4 · E4 3c–3e; PROMPT §2.5–§2.6, §5.9). Kamera K9'a (<see cref="SiginakPose.Cabinet"/>) giderken:
    /// <list type="bullet">
    /// <item>Rev6Son <c>post.rev6Son.poses.K9</c> (sürücü kendi karışımıyla), öbür pozlarda <c>roomOther</c> (sıfır);</item>
    /// <item>K9 hacminin ağırlığı 0 → 1 (ACES, Post Exposure, Bloom; <c>Settings/RoomK9VolumeProfile.asset</c>), öbür pozlarda 1 → 0;</item>
    /// <item>ortam: girişte <c>RenderSettings</c>'in Trilight anlık görüntüsü alınır; ortam kipi Custom olur ve sonda Trilight'ın o anki SH'ı
    /// ile roomenv SH'ı (<see cref="Rev6AmbientSh"/>, editörde önceden hesaplanmış) doğrusal karışır; yansıma Custom roomenv küpüne geçer, şiddeti
    /// 0 → 1; dolabın gövdesini saran yerel yansıma sondası yalnız bu sürede açık, şiddeti 0 → <c>reflectionIntensity</c> × <c>probeIntensity</c> (Ek 4 · E4C C4 K9b). Çıkışta karışım geri döner, son karede anlık görüntü aynen geri yazılır
    /// (K1 aynı kalır);</item>
    /// <item>kabuğun beton duvarları (<c>walls</c>, M_Wall) roomenv SH'ını tasarımın envK'sıyla (<c>wallEnvK</c>, rk9.js:155 0,12; PROMPT §2.5)
    /// alır: SH'ları Trilight × (1 − w) + roomenv × w × envK, renderer başına ışık sondası (<see cref="LightProbeUsage.CustomProvided"/>) ile.
    /// M_Wall K1'de de kullanıldığından envK malzemeye (Occlusion) yazılamaz; çıkışın son karesinde renderer'ların sonda kipi ve özellik
    /// blokları girişteki gibi geri konur (adım 3 düzeltmesi: K9'da duvar şeridi ışık yüzünden L 46'ydı, tasarım 26);</item>
    /// <item>kameranın renderer'ı K9 renderer'ına (yalnız SSAO'su farklı kopya), çıkışta oda renderer'ına (indeksler URP varlığının listesinden;
    /// varlık ve feature ayarları çalışma anında yazılmaz);</item>
    /// <item>teleks şeridinde durum · ileti CP 700 (<see cref="TelexStrip.SetBold"/>).</item>
    /// </list>
    /// Karışım süresi <c>post.rev6Son.blendSec</c> (0,25 s); kamera pozu hemen oturduysa (kare çekimi, açılış) hemen. <c>RenderSettings</c>'e
    /// yalnız bu sahne etkin sahneyken yazılır (baskın eklemeli yüklenince ya da sahne kapanırken başka sahnenin ayarına dokunulmaz).
    /// Tonemapping kipi karışmaz: ağırlık 0'dan büyük olunca ACES'e geçer (girişte ve çıkışta bir kare; bilinir).
    /// </summary>
    public sealed class SiginakPosePost : MonoBehaviour
    {
        [SerializeField] SiginakCameraRig rig;
        [SerializeField] Rev6SonDriver son;
        [Tooltip("K9 hacmi: global, öncelik > 0, kayıtlı ağırlık 0.")]
        [SerializeField] Volume volume;
        [SerializeField] TelexStrip telex;
        [SerializeField] SiginakPose pose = SiginakPose.Cabinet;
        [SerializeField] string sonPose = "K9", otherSonPose = "roomOther";

        [Header("Ortam ve yansıma (3c)")]
        [Tooltip("roomenv gökyüzünün önceden hesaplanmış SH'ı (Art/Rev6/Ek4/Env/e4_roomenv_sh.asset).")]
        [SerializeField] Rev6AmbientSh ambient;
        [Tooltip("Custom yansıma küpü (Art/Rev6/Ek4/Env/e4_roomenv_kup.hdr, Cube).")]
        [SerializeField] Texture reflection;
        [SerializeField] float reflectionIntensity = 1;
        [Tooltip("Dolabın gövdesini saran yerel yansıma sondası (k9.env.probe; kayıtlı hâli kapalı; yalnız K9 karışımında açık).")]
        [SerializeField] ReflectionProbe probe;
        [Tooltip("Yerel sondanın şiddet çarpanı (k9.env.probe.intensity; Ek 4 · E4C C4 K9b): sonda reflectionIntensity × bu × ağırlık alır, " +
                 "genel yansıma (RenderSettings) değişmez. Varsayılan 1 eski davranış.")]
        [SerializeField] float probeIntensity = 1;
        [Tooltip("Kabuğun beton duvar renderer'ları (M_Wall; k9.env.wallMaterial). K9 karışımında roomenv SH'ını wallEnvK ile alırlar.")]
        [SerializeField] Renderer[] walls = System.Array.Empty<Renderer>();
        [Tooltip("Duvarın envK'sı (k9.env.wallEnvK; tasarımda 0,12, rk9.js:155): roomenv SH'ının duvara düşen payı.")]
        [SerializeField, Range(0, 1)] float wallEnvK = 0.12f;

        [Header("Renderer (3d)")]
        [SerializeField] Camera targetCamera;
        [SerializeField] ScriptableRendererData roomRenderer, poseRenderer;

        bool inPose, blending, hasSnapshot, wallsSaved;
        float weight, from, to, start, duration;
        Snapshot snapshot;
        SphericalHarmonicsL2 trilight;
        LightProbeUsage[] wallUsage;
        MaterialPropertyBlock[] wallBlock;
        MaterialPropertyBlock wallScratch;
        readonly SphericalHarmonicsL2[] wallSh = new SphericalHarmonicsL2[1];

        /// <summary>Kamera bu bileşenin pozunda mı (son istek).</summary>
        public bool InPose => inPose;
        /// <summary>K9 karışımının şu anki ağırlığı (0 oda, 1 K9).</summary>
        public float Weight => weight;
        public Volume Volume => volume;

        void OnEnable()
        {
            if (rig != null)
            {
                rig.PoseChanged += OnPose;
                Apply(rig.Current, true);
            }
        }

        void OnDisable()
        {
            if (rig != null) rig.PoseChanged -= OnPose;
            if (probe != null) probe.enabled = false; // yansımadan önce (bkz. Write)
            // Sahne kapanırken etkin sahne başkası olabilir: ortam yalnız bu sahnenin ayarıysa geri yazılır
            if (hasSnapshot && OwnsRenderSettings) snapshot.Restore();
            hasSnapshot = false;
            RestoreWalls();
            blending = false;
            inPose = false;
            weight = 0;
            if (volume != null) volume.weight = 0;
            if (telex != null) telex.SetBold(false);
            SetRenderer(false);
        }

        void OnPose(SiginakPose p) => Apply(p, rig == null || rig.TransitionRemaining <= 0);

        bool OwnsRenderSettings => gameObject.scene.IsValid() && gameObject.scene.isLoaded && gameObject.scene == SceneManager.GetActiveScene();

        static float BlendSeconds => Rev6Son.BlendSeconds(SiginakTheme.Active);

        void Apply(SiginakPose p, bool instant)
        {
            bool want = p == pose;
            if (son != null && son.enabled) son.Request(want ? sonPose : otherSonPose, instant);
            if (telex != null) telex.SetBold(want);
            SetRenderer(want);
            if (want && !hasSnapshot && OwnsRenderSettings)
            {
                snapshot = Snapshot.Take();
                trilight = RenderSettings.ambientProbe;
                hasSnapshot = true;
                SaveWalls();
            }
            inPose = want;
            from = weight;
            to = want ? 1 : 0;
            duration = instant ? 0 : BlendSeconds;
            start = Time.unscaledTime;
            blending = true;
            Step();
        }

        void Update()
        {
            if (blending) Step();
        }

        void Step()
        {
            float t = duration <= 0 ? 1 : Mathf.Clamp01((Time.unscaledTime - start) / duration);
            weight = Mathf.Lerp(from, to, t);
            if (t >= 1) { weight = to; blending = false; }
            Write();
        }

        void Write()
        {
            if (volume != null) volume.weight = weight;
            if (!hasSnapshot || !OwnsRenderSettings) return;
            if (weight <= 0 && !inPose)
            {
                // Çıkışın son karesi: girişteki anlık görüntü aynen. Sonda yansımadan ÖNCE kapanır: açıkken yansıma değişirse Unity'nin
                // listesinde kalır, yok edilince URP her çizimde hata verir ve kare boş çıkar (Ek5-E13b)
                if (probe != null) probe.enabled = false;
                snapshot.Restore();
                hasSnapshot = false;
                RestoreWalls();
                return;
            }
            var room = ambient != null ? ambient.Probe : trilight;
            RenderSettings.ambientMode = AmbientMode.Custom;
            RenderSettings.ambientProbe = trilight * (1 - weight) + room * weight;
            WriteWalls(trilight * (1 - weight) + room * (weight * wallEnvK));
            if (reflection != null)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = reflection;
                RenderSettings.reflectionIntensity = reflectionIntensity * weight;
            }
            if (probe != null)
            {
                probe.intensity = reflectionIntensity * probeIntensity * weight;
                probe.enabled = weight > 0;
            }
        }

        /// <summary>Duvar renderer'larının sonda kipini ve (varsa) özellik bloğunu girişte saklar.</summary>
        void SaveWalls()
        {
            if (wallsSaved || walls == null || walls.Length == 0) return;
            wallUsage = new LightProbeUsage[walls.Length];
            wallBlock = new MaterialPropertyBlock[walls.Length];
            for (int i = 0; i < walls.Length; i++)
            {
                var r = walls[i];
                if (r == null) continue;
                wallUsage[i] = r.lightProbeUsage;
                if (!r.HasPropertyBlock()) continue;
                wallBlock[i] = new MaterialPropertyBlock();
                r.GetPropertyBlock(wallBlock[i]);
            }
            wallsSaved = true;
        }

        /// <summary>Duvarlara kendi SH'larını verir (bloğun öbür özellikleri korunur).</summary>
        void WriteWalls(SphericalHarmonicsL2 sh)
        {
            if (!wallsSaved) return;
            wallScratch ??= new MaterialPropertyBlock();
            wallSh[0] = sh;
            foreach (var r in walls)
            {
                if (r == null) continue;
                r.GetPropertyBlock(wallScratch);
                wallScratch.CopySHCoefficientArraysFrom(wallSh);
                r.lightProbeUsage = LightProbeUsage.CustomProvided;
                r.SetPropertyBlock(wallScratch);
            }
        }

        /// <summary>Duvarların sonda kipi ve özellik bloğu girişteki gibi (blok yoksa kaldırılır).</summary>
        void RestoreWalls()
        {
            if (!wallsSaved) return;
            for (int i = 0; i < walls.Length; i++)
            {
                var r = walls[i];
                if (r == null) continue;
                r.lightProbeUsage = wallUsage[i];
                r.SetPropertyBlock(wallBlock[i]);
            }
            wallsSaved = false;
        }

        void SetRenderer(bool k9)
        {
            if (targetCamera == null) return;
            var data = targetCamera.GetUniversalAdditionalCameraData();
            var asset = UniversalRenderPipeline.asset;
            if (data == null || asset == null) return;
            var want = k9 ? poseRenderer : roomRenderer;
            if (want == null) return;
            var list = asset.rendererDataList;
            for (int i = 0; i < list.Length; i++)
                if (list[i] == want) { data.SetRenderer(i); return; }
        }

        /// <summary><c>RenderSettings</c>'in bu bileşenin değiştirdiği alanlarının kopyası (girişte alınır, çıkışta aynen geri yazılır).</summary>
        struct Snapshot
        {
            AmbientMode ambientMode;
            Color sky, equator, ground;
            float ambientIntensity, reflectionIntensity;
            SphericalHarmonicsL2 probe;
            DefaultReflectionMode reflectionMode;
            Texture customReflection;

            public static Snapshot Take() => new Snapshot
            {
                ambientMode = RenderSettings.ambientMode,
                sky = RenderSettings.ambientSkyColor,
                equator = RenderSettings.ambientEquatorColor,
                ground = RenderSettings.ambientGroundColor,
                ambientIntensity = RenderSettings.ambientIntensity,
                probe = RenderSettings.ambientProbe,
                reflectionMode = RenderSettings.defaultReflectionMode,
                customReflection = RenderSettings.customReflectionTexture,
                reflectionIntensity = RenderSettings.reflectionIntensity,
            };

            public void Restore()
            {
                RenderSettings.ambientMode = ambientMode;
                RenderSettings.ambientSkyColor = sky;
                RenderSettings.ambientEquatorColor = equator;
                RenderSettings.ambientGroundColor = ground;
                RenderSettings.ambientIntensity = ambientIntensity;
                RenderSettings.ambientProbe = probe;
                RenderSettings.defaultReflectionMode = reflectionMode;
                RenderSettings.customReflectionTexture = customReflection;
                RenderSettings.reflectionIntensity = reflectionIntensity;
            }
        }

        public void Configure(SiginakCameraRig cameraRig, Rev6SonDriver driver, Volume k9Volume, TelexStrip strip, Rev6AmbientSh sh, Texture cube,
            ReflectionProbe localProbe, Camera camera, ScriptableRendererData room, ScriptableRendererData k9)
        {
            rig = cameraRig; son = driver; volume = k9Volume; telex = strip; ambient = sh; reflection = cube; probe = localProbe;
            targetCamera = camera; roomRenderer = room; poseRenderer = k9;
        }

        /// <summary>Duvarların envK'sı (adım 3 düzeltmesi; değerler <c>k9.env.wallEnvK</c> ve <c>k9.env.wallMaterial</c>).</summary>
        public void ConfigureWalls(Renderer[] wallRenderers, float envK)
        {
            walls = wallRenderers ?? System.Array.Empty<Renderer>();
            wallEnvK = envK;
        }
    }
}
