using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Rev6 Aşama 3 testlerinin K1 ölçüm kamerası (MonoBehaviour değil): rig'in K1 yuvasıyla aynı fiziksel kamera (sensör, dikey kapı,
    /// odak FOV'dan, lens kaydırması), 1920×1080 hedef; <c>SiginakTextScan.MakeCamera</c>'nın kopyası. Rig'e ve sahneye dokunmaz;
    /// nesneler <c>HideAndDontSave</c>, <see cref="Release"/> siler.
    /// </summary>
    internal static class Rev6K1Camera
    {
        public const int Width = 1920, Height = 1080;

        /// <summary>K1 (<see cref="SiginakPose.Desk"/>) ölçüm kamerası; yuva yoksa null.</summary>
        public static Camera Make(SiginakCameraRig rig)
        {
            if (rig == null || !rig.TryGetPose(SiginakPose.Desk, out var slot)) return null;
            var sensor = new SerializedObject(rig).FindProperty("sensorSizeMm").vector2Value;
            var go = new GameObject("Rev6 K1 test camera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.targetTexture = new RenderTexture(Width, Height, 0) { hideFlags = HideFlags.HideAndDontSave };
            cam.usePhysicalProperties = true;
            cam.sensorSize = sensor;
            cam.gateFit = Camera.GateFitMode.Vertical;
            cam.focalLength = Camera.FieldOfViewToFocalLength(slot.fieldOfView, sensor.y);
            cam.lensShift = new Vector2(0, slot.lensShiftY);
            cam.nearClipPlane = 0.03f;
            go.transform.SetPositionAndRotation(slot.anchor.position, slot.anchor.rotation);
            return cam;
        }

        public static void Release(Camera cam)
        {
            if (cam == null) return;
            var rt = cam.targetTexture;
            cam.targetTexture = null;
            // Release GPU belleğini boşaltır; HideAndDontSave doku nesnesi ayrıca yok edilir (SiginakTextScan.Release gibi)
            if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
            Object.DestroyImmediate(cam.gameObject);
        }

        /// <summary>Ekran noktası (px; y yukarı, Unity ekran uzayı).</summary>
        public static Vector3 ToScreen(Camera cam, Vector3 world) => cam.WorldToScreenPoint(world);

        /// <summary>İki dünya noktasının ekrandaki uzaklığı (px).</summary>
        public static float Px(Camera cam, Vector3 a, Vector3 b) => Vector2.Distance(cam.WorldToScreenPoint(a), cam.WorldToScreenPoint(b));

        /// <summary>Nokta kameranın önünde ve 1920×1080 kadrajın içinde mi?</summary>
        public static bool InFrame(Camera cam, Vector3 world)
        {
            var s = cam.WorldToScreenPoint(world);
            return s.z > 0 && s.x >= 0 && s.x <= Width && s.y >= 0 && s.y <= Height;
        }
    }
}
