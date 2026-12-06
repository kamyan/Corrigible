using System.IO;
using Corrigible.EditorTools;
using UnityEngine;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Sığınak odasının 3B görüntüsü (Overlay arayüz olmadan; ayrıntı denetimi için): ana kamera rig pozundan render edilir, sonra
    /// eski pozuna döner. Overlay dahil durumlu set için <see cref="Rev3CaptureSet"/>.
    /// </summary>
    public static class SiginakCapture
    {
        public const string OutDir = Rev3CaptureSet.DefaultOutDir;

        static SiginakCameraRig Rig() => Object.FindFirstObjectByType<SiginakCameraRig>(FindObjectsInactive.Include);

        /// <summary>Pozu (<see cref="SiginakPose"/> adı: Desk, Map, Shelf, Crt, Shift, Door) sığınak rig'iyle render eder; <paramref name="gray"/> renk körlüğü denetimi için gri kopya da yazar.</summary>
        public static string Render(string pose = "Desk", string file = null, bool gray = false, int width = 1920, int height = 1080)
        {
            var rig = Rig();
            if (rig == null) return "Sahnede SiginakCameraRig yok (DeskGame açık mı?)";
            if (!System.Enum.TryParse(pose, out SiginakPose rigPose)) return "Poz yok: " + pose + " (" + string.Join(", ", System.Enum.GetNames(typeof(SiginakPose))) + ")";
            var cam = rig.GetComponent<Camera>();
            var before = rig.Current;
            try
            {
                rig.Snap(rigPose);
                string path = Path.Combine(OutDir, file ?? "3d_" + pose + ".png");
                Write(cam, width, height, path, false);
                if (gray) Write(cam, width, height, Path.ChangeExtension(path, null) + "_gray.png", true);
                return path;
            }
            finally { rig.Snap(before); }
        }

        /// <summary>Serbest bakış (ayrıntı denetimi): dünya konumundan hedefe, dikey FOV.</summary>
        public static string RenderFrom(Vector3 position, Vector3 target, float fieldOfView, string file, int width = 1920, int height = 1080)
        {
            var rig = Rig();
            if (rig == null) return "Sahnede SiginakCameraRig yok (DeskGame açık mı?)";
            var cam = rig.GetComponent<Camera>();
            var before = rig.Current;
            try
            {
                cam.usePhysicalProperties = false;
                cam.lensShift = Vector2.zero;
                cam.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
                cam.fieldOfView = fieldOfView;
                string path = Path.Combine(OutDir, file);
                Write(cam, width, height, path, false);
                return path;
            }
            finally { rig.Snap(before); }
        }

        /// <summary>
        /// Ekrandaki yolun aynısı (<see cref="CorrigibleDebug.Capture"/> ile aynı desen; Ek 4 · E2 adım 0a): kare dokusu kameranın ekrandaki
        /// ara tamponunun biçiminde (<see cref="CorrigibleDebug.ScreenColorFormat"/>; HDR açıksa B10G11R11) ve MSAA'sıyla
        /// (<see cref="CorrigibleDebug.ScreenMsaa"/>) açılır; URP hedef dokusu olan kamerada ikisini de dokudan alır. Sonra ekrana son
        /// kopyadaki gibi <c>Graphics.Blit</c> ile sRGB 8 bite iner (MSAA burada çözülür), piksel o dokudan okunur. Eskiden doku ARGB32
        /// sRGB ve sabit 4× idi: sahne HDR'siz çiziliyor, 1'i aşan yüzeyler (lamba başı, lamba altındaki kâğıt) kırpılıyordu.
        /// </summary>
        static void Write(Camera cam, int width, int height, string path, bool gray)
        {
            var rt = new RenderTexture(width, height, 24, CorrigibleDebug.ScreenColorFormat(cam)) { antiAliasing = CorrigibleDebug.ScreenMsaa(cam) };
            var ldr = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                // Ekrana son kopya: doğrusal HDR → sRGB 8 bit (MSAA burada çözülür)
                Graphics.Blit(rt, ldr);
                RenderTexture.active = ldr;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                if (gray)
                {
                    var px = tex.GetPixels();
                    for (int i = 0; i < px.Length; i++) { float g = px[i].grayscale; px[i] = new Color(g, g, g); }
                    tex.SetPixels(px);
                }
                tex.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = previous;
                rt.Release();
                Object.DestroyImmediate(rt);
                RenderTexture.ReleaseTemporary(ldr);
                Object.DestroyImmediate(tex);
            }
        }
    }
}
