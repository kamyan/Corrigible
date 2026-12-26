using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskının arka planındaki yeşil CRT paraziti (25 Aralık 2026): masanın hemen üstündeki düzlemin malzemesini (<c>CrtStatic.shader</c>) sürer.
    /// Bant ve karıncalanma baskına geçişin rapor ekranıyla aynı hesaptan ve aynı andan akar (<see cref="CrtRevealTimeline"/>):
    /// geçiş sürerken anı <see cref="Follow"/> yazar, geçiş bitince kaldığı yerden sürer. Zaman ölçeksizdir. Yalnız görünüş; kural ve komut bilmez.
    /// </summary>
    [ExecuteAlways]
    public sealed class RaidCrtStatic : MonoBehaviour
    {
        static readonly int RollY = Shader.PropertyToID("_CrtRollY"), Frame = Shader.PropertyToID("_CrtFrame"),
            Half = Shader.PropertyToID("_CrtHalf"), Strength = Shader.PropertyToID("_Strength");

        /// <summary>Karıncalanmanın sayacı bu sürede (sn) başa döner: kayan noktalı sayaç uzun oturumda da tek tek artar.</summary>
        const float Wrap = 3600;

        [SerializeField] MeshRenderer surface;
        [Tooltip("Kadrajı ve kamerası (ekranın 1080 birimindeki boyu).")]
        [SerializeField] Camera view;

        static float origin, level = 1;
        static int followed = -1;
        MaterialPropertyBlock block;

        public MeshRenderer Surface => surface;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear() { origin = 0; level = 1; followed = -1; }

        /// <summary>Baskına geçiş: gösterilen an (sn) ve parazitin görünürlüğü. Çağrılmayan karede parazit tam görünür ve kendi akar.</summary>
        public static void Follow(float seconds, float strength)
        {
            origin = Time.unscaledTime - seconds; level = Mathf.Clamp01(strength); followed = Time.frameCount;
        }

        /// <summary>Şu anki an (sn).</summary>
        public static float Seconds => Mathf.Repeat(Time.unscaledTime - origin, Wrap);

        void OnEnable() => LateUpdate();

        void LateUpdate()
        {
            if (surface == null || view == null) return;
            block = block ?? new MaterialPropertyBlock();
            float t = Application.isPlaying ? Seconds : 0;
            // Geçiş her kare yazar; bir iki kare atlayan geçişte (kamera devri) görünürlük oynamasın
            float strength = !Application.isPlaying || Time.frameCount - followed > 2 ? 1 : level;
            var half = CrtRevealMaterial.HalfScreen(Mathf.Max(1, view.pixelWidth), Mathf.Max(1, view.pixelHeight));
            block.SetVector(Half, new Vector4(half.x, half.y, 0, 0));
            block.SetFloat(RollY, CrtRevealTimeline.RollY(t));
            block.SetFloat(Frame, Mathf.FloorToInt(t * 60));
            block.SetFloat(Strength, strength);
            surface.SetPropertyBlock(block);
        }
    }
}
