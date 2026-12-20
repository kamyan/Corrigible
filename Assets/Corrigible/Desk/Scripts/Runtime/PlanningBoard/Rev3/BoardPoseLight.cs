using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Corrigible.Desk
{
    /// <summary>
    /// K4 panosunun ışık payını yalnız pano pozunda açar (Ek 5 · Ek5-F2b, Ek5-S125 (b); token <c>board.k4v8.surface</c>): mantarın ve çerçevenin
    /// gölgelendiricisi <see cref="WeightProperty"/> genel değerini okur. 0 iken pano Ek 4'teki gibi çizilir (masa, dolap, tezgâh, açılış;
    /// düzenleyicide de), 1 iken tasarımın K4 karesindeki gibi. Ağırlık <see cref="BoardPoseBloom"/>'un ağırlığıdır: parıltı kapanırken pay
    /// açılır. Duvardaki iz (<see cref="Wall"/>) uçuşta görünmez: kamera panoya otururken, son karışım süresinde açılır; ayrılırken aynı sürede
    /// söner. Malzeme varlıklarına dokunmaz, yalnız kamera pozunu okur.
    /// <para>
    /// Ek 5 · Ek5-F9b: HURDA'nın (<see cref="PaintedShadow"/>) ve TARİF DEFTERİ'nin (<see cref="RecipeBookView.ShadowWeight"/>) çizilmiş gölgeleri
    /// pano lambasının gölgesidir. Lamba yalnız K4'te yanar ve kameranın geçişi boyunca açılıp söner (<see cref="PoseLighting"/>); çizilmiş gölge de
    /// onunla açılır, öbür pozlarda kapalıdır. Gölgesi çizili nesneler (<see cref="ShadowCasters"/>) o sırada gerçek zamanlı gölge atmaz, öbür
    /// pozlarda oda ışıklarının gölgesini atar.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BoardPoseLight : MonoBehaviour
    {
        public const string WeightProperty = "_K4BoardLight", WallProperty = "_Weight";
        static readonly int WeightId = Shader.PropertyToID(WeightProperty), WallId = Shader.PropertyToID(WallProperty);   // WallId: iz ve çizilmiş gölgeler

        [SerializeField] SiginakCameraRig rig;
        [Tooltip("Poz ağırlığının kaynağı (K4 parıltısı).")]
        [SerializeField] BoardPoseBloom pose;
        [Tooltip("Duvardaki iz; kayıtlı hâli kapalı, ağırlığı 0 iken çizilmez.")]
        [SerializeField] MeshRenderer wall;
        [Tooltip("HURDA'nın pano lambasındaki çizilmiş gölgesi (BoardTint); kayıtlı hâli kapalı, ağırlığı 0 iken çizilmez.")]
        [SerializeField] MeshRenderer paintedShadow;
        [Tooltip("Gölgesi çizili nesneler: çizilmiş gölge görünürken gerçek zamanlı gölge atmaz, öbür pozlarda atar.")]
        [SerializeField] Renderer[] shadowCasters = new Renderer[0];
        [Tooltip("Kendi çizilmiş gölgesini yöneten defter (yalnız kancadayken).")]
        [SerializeField] RecipeBookView book;

        float wallWeight, shadowWeight;
        MaterialPropertyBlock block;

        public BoardPoseBloom Pose => pose;
        public MeshRenderer Wall => wall;
        /// <summary>Duvardaki izin şu anki ağırlığı.</summary>
        public float WallWeight => wallWeight;
        public MeshRenderer PaintedShadow => paintedShadow;
        public IReadOnlyList<Renderer> ShadowCasters => shadowCasters;
        /// <summary>Çizilmiş gölgelerin şu anki ağırlığı (pano lambasının geçişi: 0 öbür pozlar, 1 K4).</summary>
        public float ShadowWeight => shadowWeight;

        public void Configure(SiginakCameraRig cameraRig, BoardPoseBloom source, MeshRenderer wallGlow)
        {
            rig = cameraRig;
            pose = source;
            wall = wallGlow;
        }

        void OnEnable()
        {
            if (pose == null || rig == null) return;
            pose.WeightChanged += Write;
            WriteWall(0);
            WriteShadows(0);
            Write(pose.Weight);
        }

        void OnDisable()
        {
            if (pose != null) pose.WeightChanged -= Write;
            Shader.SetGlobalFloat(WeightId, 0);
            WriteWall(0);
            WriteShadows(0);
        }

        /// <summary>Genel değer etki alanı yenilenmeden kalır: oyun her açılışta paysız başlasın.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnLoad() => Shader.SetGlobalFloat(WeightId, 0);

        void Write(float weight)
        {
            Shader.SetGlobalFloat(WeightId, weight);
            if (rig.TransitionRemaining > 0) return;
            WriteWall(weight);   // poz hemen oturdu (kare çekimi, açılış)
            WriteShadows(pose.Target);
        }

        void Update()
        {
            if (rig == null) return;
            float blend = Rev6Son.BlendSeconds(SiginakTheme.Active);
            float target = pose != null && pose.Target > 0 && rig.TransitionRemaining <= blend ? 1 : 0;
            if (wallWeight != target) WriteWall(blend <= 0 ? target : Mathf.MoveTowards(wallWeight, target, Time.unscaledDeltaTime / blend));
            // Gölge lambayla birlikte: kameranın kalan süresinde hedefe varır, yarıda dönülürse olduğu yerden sürer
            float lamp = pose != null ? pose.Target : 0, left = rig.TransitionRemaining, dt = Time.unscaledDeltaTime;
            if (shadowWeight != lamp) WriteShadows(left <= 0 ? lamp : Mathf.Lerp(shadowWeight, lamp, dt / (left + dt)));
        }

        void WriteShadows(float weight)
        {
            shadowWeight = weight;
            bool painted = weight > 0;
            block ??= new MaterialPropertyBlock();
            block.SetFloat(WallId, weight);
            if (paintedShadow != null)
            {
                paintedShadow.enabled = painted;
                paintedShadow.SetPropertyBlock(block);
            }
            var cast = painted ? ShadowCastingMode.Off : ShadowCastingMode.On;
            foreach (var r in shadowCasters) if (r != null && r.shadowCastingMode != cast) r.shadowCastingMode = cast;
            if (book != null) book.ShadowWeight = weight;
        }

        void WriteWall(float weight)
        {
            wallWeight = weight;
            if (wall == null) return;
            wall.enabled = weight > 0;
            block ??= new MaterialPropertyBlock();
            block.SetFloat(WallId, weight);
            wall.SetPropertyBlock(block);
        }
    }
}
