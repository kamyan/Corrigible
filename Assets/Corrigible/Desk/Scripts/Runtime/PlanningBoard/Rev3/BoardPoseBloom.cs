using UnityEngine;
using UnityEngine.Rendering;

namespace Corrigible.Desk
{
    /// <summary>
    /// K4 pozunda parıltıyı kapatır (Ek 5 · Ek5-F2, Ek5-S124 (b)): tasarımın pano karesi parıltısızdır, bizde beyaz kâğıdın parıltısı ince yazıyı
    /// soldurur. Kamera panoya (<see cref="SiginakPose.Shelf"/>) giderken hacmin ağırlığı 0 → 1, dönerken 1 → 0 olur; süre K9'unkiyle aynı
    /// (<c>post.rev6Son.blendSec</c>), poz hemen oturduysa (kare çekimi, açılış) hemen. Öbür pozlarda ağırlık 0 ve hacim kapalıdır: oda, tezgâh,
    /// dolap ve masa pozu hacim yokmuş gibi çizilir. Profilde yalnız Bloom şiddeti değişir (<c>Settings/RoomK4VolumeProfile.asset</c>, token
    /// <c>board.k4v8.post.bloomIntensity</c>). Yalnız kamera pozunu okur.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BoardPoseBloom : MonoBehaviour
    {
        [SerializeField] SiginakCameraRig rig;
        [Tooltip("K4 hacmi: global, önceliği K9 hacminden yüksek, kayıtlı ağırlığı 0 ve kapalı.")]
        [SerializeField] Volume volume;
        [SerializeField] SiginakPose pose = SiginakPose.Shelf;

        bool blending;
        float weight, from, to, start, duration;

        public Volume Volume => volume;
        /// <summary>Karışımın şu anki ağırlığı (0 öbür pozlar, 1 K4).</summary>
        public float Weight => weight;
        /// <summary>Karışımın gittiği ağırlık: kamera K4'teyken ya da oraya giderken 1.</summary>
        public float Target => to;
        /// <summary>Ağırlık yazıldı (aynı karede; dinleyen: <see cref="BoardPoseLight"/>).</summary>
        public event System.Action<float> WeightChanged;

        public void Configure(SiginakCameraRig cameraRig, Volume boardVolume)
        {
            rig = cameraRig;
            volume = boardVolume;
        }

        void OnEnable()
        {
            if (rig == null) return;
            rig.PoseChanged += OnPose;
            Apply(rig.Current, true);
        }

        void OnDisable()
        {
            if (rig != null) rig.PoseChanged -= OnPose;
            blending = false;
            weight = 0;
            Write();
        }

        void OnPose(SiginakPose p) => Apply(p, rig.TransitionRemaining <= 0);

        void Apply(SiginakPose p, bool instant)
        {
            from = weight;
            to = p == pose ? 1 : 0;
            duration = instant ? 0 : Rev6Son.BlendSeconds(SiginakTheme.Active);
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
            weight = t >= 1 ? to : Mathf.Lerp(from, to, t);
            blending = t < 1;
            Write();
        }

        void Write()
        {
            if (volume != null)
            {
                volume.weight = weight;
                volume.enabled = weight > 0;
            }
            WeightChanged?.Invoke(weight);
        }
    }
}
