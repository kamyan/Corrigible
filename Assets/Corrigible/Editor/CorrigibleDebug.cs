using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Game;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.UI;

namespace Corrigible.EditorTools
{
    /// <summary>
    /// Test yardımcıları: harekâtın durum satırı ve arayüz dahil ekran görüntüsü. Görüntü için Overlay canvas'lar geçici olarak
    /// ayrı bir kameraya bağlanıp RenderTexture'a çizilir; edit ve Play modda çalışır.
    /// </summary>
    public static class CorrigibleDebug
    {
        static GameController Game => Object.FindFirstObjectByType<GameController>();

        /// <summary>
        /// Ekran görüntüsü: önce ana kamera (3B ve dünya canvas'ları), sonra Overlay canvas'lar ayrı bir arayüz kamerasıyla
        /// saydam dokuya çizilip üstüne bindirilir (URP ikinci kamerada rengi temizlediği için birleştirme CPU'da). Overlay'ler kameranın önüne konmaz; böylece yakın 3B nesneler (sığınak anahtar rayı)
        /// arayüzün önüne çıkmaz, TMP ölçeği de bozulmaz. Arayüz kamerası yalnız geçici katmanı (31; projede başka kullanan yok) görür, ana
        /// kamera o katmanı görmez. Arayüz kamerası dik izdüşümlü ve dünya merkezinde: Overlay'in kendi izdüşümü gibi; perspektif ve
        /// −10000'deki eski yer (float hassasiyeti ≈ 0,1 px) yazı ve 9 dilim kenarlarını 50 düzeye dek kaydırıyordu (E1 adım 8).
        /// Ana kameranın dokusu ekrandaki MSAA'yı ve renk biçimini taşır (<see cref="ScreenMsaa"/>, <see cref="ScreenColorFormat"/>): URP,
        /// hedef dokusu olan kamerada örnek sayısını ve ara renk tamponunun biçimini dokudan alır. Doku 1 örnekli kalırsa kare ekrandan
        /// ayrılır (menü: MSAA 4×, E1 5e); 8 bit kalırsa sahne HDR'siz çizilir, ışıklar kırpılır ve bloom ekrandakinden zayıf olur
        /// (E1 adım 8). HDR doku sonra ekrana son kopyadaki gibi sRGB 8 bite indirilir.
        /// Birleştirme ekrandaki GPU karışımının aynısıdır (<see cref="Over"/>; Ek 4 · E1 adım 8, ScreenCapture ile doğrulandı):
        /// arayüz ön çarpımlı ve doğrusal uzayda karışır. Arayüzün kendi kayıpları (doğrusal köşe renginin 8 bitte koyuları
        /// yutması: #050505 → #000000) ekranda da vardır; kare onları olduğu gibi gösterir.
        /// </summary>
        public static string Capture(string path = "Temp/ui_shot.png", int width = 1920, int height = 1080)
        {
            var cam = Camera.main;
            if (cam == null) return "kamera yok";
            const int CaptureLayer = 31;
            // Ek 4 · E4 adım 0a (test_arac §2.2): bütün geçici durum try/finally ile geri verilir. Eskiden yazım (ya da okuma) atarsa ana
            // kamera RT'ye bağlı, Overlay tuvalleri 31. katmanda ve ScreenSpaceCamera kipinde kalıyor, sonraki bütün kareler bozuluyordu.
            // Çizim sırası ve yazılan baytlar değişmedi.
            RenderTexture rt = null, ldr = null, uiRt = null;
            GameObject uiGo = null;
            Texture2D tex = null, uiTex = null;
            var saved = new List<(Canvas, RenderMode, Camera, float)>();
            var layers = new List<(GameObject, int)>();
            var prevTarget = cam.targetTexture;
            int prevMask = cam.cullingMask;
            var prev = RenderTexture.active;
            try
            {
                rt = new RenderTexture(width, height, 24, ScreenColorFormat(cam)) { antiAliasing = ScreenMsaa(cam) };
                ldr = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
                uiRt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                uiGo = new GameObject("CaptureUI");
                uiGo.hideFlags = HideFlags.HideAndDontSave;
                var ui = uiGo.AddComponent<Camera>();
                ui.orthographic = true;
                ui.clearFlags = CameraClearFlags.SolidColor;
                ui.backgroundColor = Color.clear;
                ui.cullingMask = 1 << CaptureLayer;
                ui.nearClipPlane = 0.1f; ui.farClipPlane = 100;
                ui.targetTexture = uiRt;
                var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
                foreach (var c in canvases)
                {
                    // Yalnız Overlay yakalamaya uyarlanır. Baskının kameraya bağlı arka planı kendi uzaklığında kalır.
                    if (c.renderMode != RenderMode.ScreenSpaceOverlay || !c.isRootCanvas) continue;
                    saved.Add((c, c.renderMode, c.worldCamera, c.planeDistance));
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = ui;
                    c.planeDistance = 10;
                    foreach (var t in c.GetComponentsInChildren<Transform>(true)) { layers.Add((t.gameObject, t.gameObject.layer)); t.gameObject.layer = CaptureLayer; }
                }
                cam.targetTexture = rt;
                cam.cullingMask &= ~(1 << CaptureLayer);
                Canvas.ForceUpdateCanvases();
                foreach (var c in canvases) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)c.transform);
                Canvas.ForceUpdateCanvases();
                cam.Render();
                ui.Render();

                // Ekrana son kopya: doğrusal HDR → sRGB 8 bit (MSAA burada çözülür). Etkin doku Blit'ten ÖNCE saklanır (yukarıda, prev): Blit
                // etkin dokuyu hedefe (ldr) çevirir; sonra saklansaydı sonda ldr etkin kalır, Release "Releasing render texture that is set
                // to be RenderTexture.active!" uyarısı verirdi (Ek 4 · E2 adım 8d; okunan pikseller aynı)
                Graphics.Blit(rt, ldr);
                RenderTexture.active = ldr;
                tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                RenderTexture.active = uiRt;
                uiTex = new Texture2D(width, height, TextureFormat.RGBA32, false);
                uiTex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                RenderTexture.active = prev;
                var basePx = tex.GetPixels32();
                var uiPx = uiTex.GetPixels32();
                for (int i = 0; i < basePx.Length; i++) basePx[i] = Over(uiPx[i], basePx[i]);
                tex.SetPixels32(basePx);
                tex.Apply();
                var png = tex.EncodeToPNG();
                // Klasör yoksa açılır (Ek 4 · E4 adım 0a): eskiden yeni bir çıktı klasöründe yazım atıyordu
                string dir = Path.GetDirectoryName(Path.GetFullPath(path));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllBytes(path, png);
                return Path.GetFullPath(path);
            }
            finally
            {
                RenderTexture.active = prev;
                cam.targetTexture = prevTarget;
                cam.cullingMask = prevMask;
                foreach (var (go, layer) in layers) if (go != null) go.layer = layer;
                foreach (var (c, mode, wc, pd) in saved) if (c != null) { c.renderMode = mode; c.worldCamera = wc; c.planeDistance = pd; }
                if (uiTex != null) Object.DestroyImmediate(uiTex);
                if (tex != null) Object.DestroyImmediate(tex);
                if (uiGo != null) Object.DestroyImmediate(uiGo);
                if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
                if (ldr != null) { ldr.Release(); Object.DestroyImmediate(ldr); }
                if (uiRt != null) { uiRt.Release(); Object.DestroyImmediate(uiRt); }
            }
        }

        /// <summary>
        /// Arayüz dokusunun bir pikselini (<paramref name="ui"/>) tabanın (<paramref name="under"/>, sRGB kodlu) üstüne koyar; ekrandaki
        /// karışımın aynısı. Arayüz saydam (0, 0, 0, 0) zemine çizildi; UI/Default ve TMP SDF ön çarpımlı karışır (Blend One
        /// OneMinusSrcAlpha, renk ve alfa için; parçacık rengi alfayla çarpar). Ön çarpımlı "üstüne" birleşmeli olduğu için dokuda tek
        /// katman kalır: renk = katmanların ön çarpımlı toplamı, alfa = kaplama a. Doku sRGB (R8G8B8A8_SRGB): renk kodlu, alfa doğrusal;
        /// karışım doğrusal uzayda: out = enc(dec(ui.rgb) + dec(under.rgb)·(1 − a)), a = ui.a / 255.
        /// </summary>
        public static Color32 Over(Color32 ui, Color32 under)
        {
            if (ui.a == 0 && ui.r == 0 && ui.g == 0 && ui.b == 0) return new Color32(under.r, under.g, under.b, 255);
            if (ui.a == 255) return new Color32(ui.r, ui.g, ui.b, 255);
            double inv = 1 - ui.a / 255.0;
            return new Color32(Encode(SrgbToLinear[ui.r] + SrgbToLinear[under.r] * inv), Encode(SrgbToLinear[ui.g] + SrgbToLinear[under.g] * inv),
                Encode(SrgbToLinear[ui.b] + SrgbToLinear[under.b] * inv), 255);
        }

        /// <summary>sRGB baytı → doğrusal değer (IEC 61966-2-1).</summary>
        static readonly double[] SrgbToLinear = Enumerable.Range(0, 256).Select(i => Decode(i / 255.0)).ToArray();

        /// <summary>Kodlama eşikleri: doğrusal x için bayt k, x &lt; Edges[k] olan en küçük k (sRGB uzayında en yakına yuvarlama).</summary>
        static readonly double[] EncodeEdges = Enumerable.Range(0, 255).Select(k => Decode((k + 0.5) / 255.0)).ToArray();

        static double Decode(double c) => c <= 0.04045 ? c / 12.92 : System.Math.Pow((c + 0.055) / 1.055, 2.4);

        static byte Encode(double linear)
        {
            int lo = 0, hi = EncodeEdges.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (linear < EncodeEdges[mid]) hi = mid; else lo = mid + 1;
            }
            return (byte)lo;
        }

        /// <summary>
        /// Kameranın ekrana çizerken kullandığı ara renk tamponunun biçimi: URP 17.3 (UniversalRenderPipeline.cs:1417–1421, 1488;
        /// UniversalRenderPipelineCore.cs:1561–1576) hedef dokusuz kamerada HDR açıksa (kamera <c>allowHDR</c> ve varlık <c>supportsHDR</c>)
        /// 32 bit hassasiyette ve alfa gerekmiyorsa B10G11R11, değilse R16G16B16A16; HDR kapalıysa 8 bit LDR. Hedef dokusu olan kamerada
        /// ara tampon dokunun biçimini alır (UniversalRenderPipelineCore.cs:1607–1612), bu yüzden kare dokusu bu biçimde açılır.
        /// </summary>
        public static GraphicsFormat ScreenColorFormat(Camera cam)
        {
            var asset = UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset;
            bool hdr = cam != null && cam.allowHDR && asset != null && asset.supportsHDR;
            if (!hdr) return SystemInfo.GetGraphicsFormat(DefaultFormat.LDR);
            if (!Graphics.preserveFramebufferAlpha && asset.hdrColorBufferPrecision != UnityEngine.Rendering.Universal.HDRColorBufferPrecision._64Bits &&
                SystemInfo.IsFormatSupported(GraphicsFormat.B10G11R11_UFloatPack32, GraphicsFormatUsage.Blend))
                return GraphicsFormat.B10G11R11_UFloatPack32;
            if (SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormatUsage.Blend)) return GraphicsFormat.R16G16B16A16_SFloat;
            return SystemInfo.GetGraphicsFormat(DefaultFormat.HDR);
        }

        /// <summary>
        /// Kameranın ekrana çizerken kullandığı MSAA örnek sayısı: URP 17.3 (UniversalRenderPipeline.cs:1407–1409) hedef dokusuz
        /// kamerada <c>allowMSAA</c> açıksa varlığın <c>msaaSampleCount</c>'unu alır, değilse 1. Menü ve oda 4× (oda Ek 4 · E2 adım 0d'den
        /// beri: allowMSAA açık, AA yok); baskın kamerası da Ek 4 · E5 adım B2'den beri aynı (allowMSAA açık, AA yok; önceden TAA'lı ve 1'di).
        /// </summary>
        public static int ScreenMsaa(Camera cam)
        {
            var asset = UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset;
            return cam != null && cam.allowMSAA && asset != null ? Mathf.Max(1, asset.msaaSampleCount) : 1;
        }

        /// <summary>Harekâtın kısa durumu: gün, fon, cephe, özgür bölgeler, baskın, son.</summary>
        public static string Status()
        {
            var sim = Game?.Sim;
            if (sim == null) return "oyun yok";
            var s = sim.S;
            return $"gün {s.Day}, fon {s.Fon:0.0}, cephe {s.Liberation.CurrentRegion}, özgür {s.Liberation.Regions.Count(r => r.Completed)}/{s.Liberation.Regions.Count}, baskın {(s.Raid != null ? s.Raid.Params.SectorId : "-")}, son {s.Ending ?? "-"}";
        }
    }
}
