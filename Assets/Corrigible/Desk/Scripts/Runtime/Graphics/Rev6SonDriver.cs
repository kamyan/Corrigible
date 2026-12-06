using System.Collections.Generic;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Rev6Son geçişini bir kamera için poza göre sürer (PROMPT_rev6_ek4 §2.6): <see cref="Request"/> pozun token değerlerine
    /// (<c>post.rev6Son.poses.&lt;poz&gt;</c>) <see cref="Rev6Son.BlendSeconds"/> içinde doğrusal geçer. Pozu sahnenin kendi kamera denetleyicisi
    /// ister (ör. menüde M0/M1/M2/MS). Değerler kameraya aittir: geçiş (<see cref="Rev6SonFeature"/>) yalnız sürücüsü açık kamerada ve o
    /// kameranın değerleriyle koşar (<see cref="TryGet"/>); iki sahne kamerası (oda ve baskın) aynı karede birbirinin değerini bozmaz.
    /// </summary>
    public sealed class Rev6SonDriver : MonoBehaviour
    {
        [Tooltip("Geçişin koşacağı sahne kamerası (boşsa bu nesnenin kamerası).")]
        [SerializeField] Camera targetCamera;
        [Tooltip("Açılışta istenen poz (tokenlarda post.rev6Son.poses altında). Boş: sıfır, geçiş koşmaz.")]
        [SerializeField] string initialPose = "";

        static readonly Dictionary<Camera, Rev6SonDriver> drivers = new Dictionary<Camera, Rev6SonDriver>();

        /// <summary>Kameranın açık sürücüsü (geçiş yalnız onda koşar).</summary>
        public static bool TryGet(Camera camera, out Rev6SonDriver driver)
        {
            driver = null;
            return camera != null && drivers.TryGetValue(camera, out driver) && driver != null;
        }

        /// <summary>Kamera açık bir sürücünün kamerası mı.</summary>
        public static bool Drives(Camera camera) => TryGet(camera, out _);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearOnLoad() => drivers.Clear();

        Camera registered;
        Rev6Son.Values from, to, now;
        float startTime, duration;
        bool blending;

        /// <summary>Son istenen poz (boş: sıfır).</summary>
        public string Pose { get; private set; } = "";

        /// <summary>Şu an uygulanacak değerler (karışım sürüyorsa ara değer).</summary>
        public Rev6Son.Values Now => now;

        /// <summary>
        /// Pozun değerlerine geçer. <paramref name="instant"/> ya da karışım süresi 0 ise hemen. Poz tokenlarda yoksa sıfıra geçer ve false döner.
        /// </summary>
        public bool Request(string pose, bool instant = false)
        {
            var theme = SiginakTheme.Active;
            bool found = Rev6Son.TryFromTheme(theme, pose, out var target);
            Pose = found ? pose : "";
            float blend = instant ? 0f : Rev6Son.BlendSeconds(theme);
            from = now;
            to = target;
            if (blend <= 0f || from.Equals(to))
            {
                blending = false;
                now = to;
                return found;
            }
            startTime = Time.unscaledTime;
            duration = blend;
            blending = true;
            return found;
        }

        void OnEnable()
        {
            registered = targetCamera != null ? targetCamera : GetComponent<Camera>();
            if (registered != null) drivers[registered] = this;
            now = default;
            blending = false;
            if (!string.IsNullOrEmpty(initialPose)) Request(initialPose, true);
        }

        void Update()
        {
            if (!blending) return;
            float t = (Time.unscaledTime - startTime) / duration;
            now = Rev6Son.Values.Lerp(from, to, t);
            if (t >= 1f) blending = false;
        }

        void OnDisable()
        {
            if (registered != null && drivers.TryGetValue(registered, out var d) && d == this) drivers.Remove(registered);
            registered = null;
            blending = false;
            now = default;
            if (drivers.Count == 0) Rev6Son.Reset();
        }
    }
}
