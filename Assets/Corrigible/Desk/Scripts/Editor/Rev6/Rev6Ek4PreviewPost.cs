using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Ek 4 · E5 B4k: Edit modda çizilen önizlemelerin Rev6Son'u (PROMPT_rev6_ek4 §2.6). <see cref="Rev6SonDriver"/> <c>[ExecuteAlways]</c>
    /// olmadığından Edit modda OnEnable almaz; <see cref="Drive"/> sürücüyü kameraya ekleyip kaydeder (oyundaki gibi geçiş renderer'ın
    /// <see cref="Rev6SonFeature"/>'ında koşar), <see cref="Release"/> kaydı siler ve global değerleri geri koyar. <see cref="Finish"/> tasarımın
    /// <c>finish()</c>'i gibi bütün sayfaya bir kez uygular (rtex.js:93–100; senvros.js:49 vinyet ve gren 1920 × 1080 sayfanın tamamında).
    /// </summary>
    public static class Rev6Ek4PreviewPost
    {
        /// <summary>Rev6Son malzemesi (Rev6Son.shader).</summary>
        public const string MaterialPath = "Assets/Corrigible/Desk/Art/Rev6/Ek4/Rev6Son.mat";

        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        /// <summary>Kameraya pozun sürücüsünü ekler ve kaydeder (poz tokenlarda yoksa null; geçiş koşmaz).</summary>
        public static Rev6SonDriver Drive(Camera camera, string pose)
        {
            if (camera == null || !Rev6Son.TryFromTheme(SiginakTheme.Active, pose, out _)) return null;
            var driver = camera.gameObject.AddComponent<Rev6SonDriver>();
            typeof(Rev6SonDriver).GetField("targetCamera", Private)?.SetValue(driver, camera);
            typeof(Rev6SonDriver).GetField("initialPose", Private)?.SetValue(driver, pose);
            typeof(Rev6SonDriver).GetMethod("OnEnable", Private)?.Invoke(driver, null);
            return driver;
        }

        /// <summary>Sürücünün kaydını siler (OnDisable) ve global Rev6Son değerlerini <paramref name="restore"/>'a döndürür.</summary>
        public static void Release(Rev6SonDriver driver, Rev6Son.Values restore)
        {
            if (driver != null) typeof(Rev6SonDriver).GetMethod("OnDisable", Private)?.Invoke(driver, null);
            Rev6Son.Apply(restore);
        }

        /// <summary>
        /// Bütün görüntüye pozun Rev6Son'u (Rev6Son.shader, renderer dışında: Blitter + <c>_ScreenParams</c> görüntünün boyu). Kaynak sRGB
        /// doku, sonuç 8 bit sRGB pikseller (alttan üste, Texture2D sırası). Poz ya da malzeme yoksa kaynak aynen döner.
        /// </summary>
        public static Color32[] Finish(Texture2D source, string pose)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (source == null || material == null || !Rev6Son.TryFromTheme(SiginakTheme.Active, pose, out var values)) return source?.GetPixels32();
            int w = source.width, h = source.height;
            var previous = Rev6Son.Current;
            var target = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var read = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var cmd = new CommandBuffer { name = "Rev6Son (önizleme sayfası)" };
            var active = RenderTexture.active;
            try
            {
                Rev6Son.Apply(values);
                cmd.SetGlobalVector("_ScreenParams", new Vector4(w, h, 1f + 1f / w, 1f + 1f / h));
                cmd.SetRenderTarget(target);
                Blitter.BlitTexture(cmd, (RenderTargetIdentifier)source, new Vector4(1, 1, 0, 0), material, 0);
                Graphics.ExecuteCommandBuffer(cmd);
                RenderTexture.active = target;
                read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                read.Apply();
                return read.GetPixels32();
            }
            finally
            {
                RenderTexture.active = active;
                cmd.Release();
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(read);
                Rev6Son.Apply(previous);
            }
        }
    }
}
