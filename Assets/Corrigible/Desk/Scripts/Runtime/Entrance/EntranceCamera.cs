using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Menü sahnesinin (sahanlık) kamerası: pozlar arasında yumuşak geçiş (sığınak kamerasının eğrisiyle). Kamera fizikseldir
    /// (Rev6 Aşama 2, S8): dikey görüş açısı odak uzaklığına çevrilir ve dikey lens kaydırması uygulanır; böylece doğal
    /// objektifte (M0, ≈43 mm tam kare karşılığı) dikeyler dik kalır. Girdi okumaz; ne zaman nereye gideceğini menünün
    /// bağlayıcısı söyler. Ek 4 · E1 5f: poza giderken pozun Rev6Son değerlerini sürücüden ister (<see cref="MenuPose.sonPose"/>);
    /// istek burada, çünkü kare çekici de denetleyiciyi atlayıp <see cref="Go(MenuPose, float)"/>'yu çağırır.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class EntranceCamera : MonoBehaviour
    {
        [SerializeField] Camera view;
        [Tooltip("Pozun Rev6Son değerlerini süren sürücü (Main Camera'da). Boşsa kamera geçişi son işlemi değiştirmez.")]
        [SerializeField] Rev6SonDriver son;
        [SerializeField, Min(0.01f)] float transitionSeconds = 0.6f;

        [Tooltip("Fiziksel sensör (mm); oda kamerasıyla aynı (SiginakCameraRig).")] [SerializeField]
        Vector2 sensorSizeMm = new Vector2(36f, 20.25f);

        struct State
        {
            public Vector3 position;
            public Quaternion rotation;
            public float fieldOfView, shift;
        }

        State from, to;
        float elapsed = float.MaxValue, duration = 1;
        int startFrame = -1;

        public Camera View => view;
        public bool Moving => elapsed < duration;
        public float Remaining => Mathf.Max(0, duration - elapsed);

        /// <summary>Şu anki dikey görüş açısı (derece; fiziksel kameranın odak uzaklığından).</summary>
        public float FieldOfView => view != null && view.usePhysicalProperties ? Camera.FocalLengthToFieldOfView(view.focalLength, view.sensorSize.y) : view != null ? view.fieldOfView : 60;

        /// <summary>Şu anki dikey lens kaydırması.</summary>
        public float LensShiftY => view != null ? view.lensShift.y : 0;

        void Awake()
        {
            if (view == null) view = GetComponent<Camera>();
        }

        /// <summary>
        /// Poza geçer; <paramref name="seconds"/> &lt; 0 ise varsayılan süre, 0 ise hemen. Pozun Rev6Son adı varsa sürücü o pozun
        /// değerlerine geçer (kendi karışım süresiyle; hemen geçişte hemen).
        /// </summary>
        public void Go(MenuPose pose, float seconds = -1)
        {
            if (pose.anchor == null) return;
            if (view == null) view = GetComponent<Camera>();
            from = Capture();
            to = new State { position = pose.anchor.position, rotation = pose.anchor.rotation, fieldOfView = pose.fieldOfView, shift = pose.lensShiftY };
            duration = seconds < 0 ? transitionSeconds : Mathf.Max(0.0001f, seconds);
            elapsed = seconds == 0 ? duration : 0;
            startFrame = Time.frameCount;
            if (seconds == 0) Apply(to);
            if (son != null && !string.IsNullOrEmpty(pose.sonPose)) son.Request(pose.sonPose, seconds == 0);
        }

        /// <summary>Kaydırmasız poza geçer (dolabın kendi çapası gibi).</summary>
        public void Go(Transform anchor, float fieldOfView, float seconds = -1) => Go(new MenuPose(anchor, fieldOfView), seconds);

        State Capture() => new State { position = transform.position, rotation = transform.rotation, fieldOfView = FieldOfView, shift = LensShiftY };

        void LateUpdate()
        {
            // Go'nun karesindeki deltaTime bir önceki karenin süresidir, geçişe sayılmaz (Ek5-S96 b): geçiş istenen süreden kısa olmaz
            if (elapsed >= duration || Time.frameCount == startFrame) return;
            elapsed += Time.unscaledDeltaTime;
            Apply(Lerp(from, to, Ease(Mathf.Clamp01(elapsed / duration))));
        }

        static State Lerp(State a, State b, float t) => new State
        {
            position = Vector3.Lerp(a.position, b.position, t),
            rotation = Quaternion.Slerp(a.rotation, b.rotation, t),
            fieldOfView = Mathf.Lerp(a.fieldOfView, b.fieldOfView, t),
            shift = Mathf.Lerp(a.shift, b.shift, t),
        };

        void Apply(State s)
        {
            transform.SetPositionAndRotation(s.position, s.rotation);
            view.usePhysicalProperties = true;
            view.sensorSize = sensorSizeMm;
            view.gateFit = Camera.GateFitMode.Vertical;
            view.focalLength = Camera.FieldOfViewToFocalLength(Mathf.Clamp(s.fieldOfView, 5, 100), sensorSizeMm.y);
            view.lensShift = new Vector2(0, s.shift);
        }

        static float Ease(float t) => t < 0.5f ? 4 * t * t * t : 1 - Mathf.Pow(-2 * t + 2, 3) / 2;
    }
}
