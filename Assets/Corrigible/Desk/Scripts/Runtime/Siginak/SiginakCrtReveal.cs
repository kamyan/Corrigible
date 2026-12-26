using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskına giriş geçişinin katmanı (Docs/UI_Rev6/SonSalter_BaskinGecisi §3): tam ekran Overlay (sıra 61, eski CRT katmanının yanında) ve
    /// ayrı bir kameranın çizdiği çizim tuvali (tahta, harfler, telsiz raporu, künyeler). Çizim ve baskın kamerasının karesi iki dokuya yazılır;
    /// <c>CrtReveal.shader</c> ikisini zamanın değerleriyle birleştirir. Sırayı ve zamanı köprü (<c>SiginakCrt.Reveal</c>) sürer: <see cref="Begin"/>,
    /// her kare <see cref="Show"/>, sonda <see cref="Handoff"/> ve <see cref="End"/>. Kameralar ve dokular geçiş boyunca yaşar, sahnede durmaz.
    /// </summary>
    public sealed class SiginakCrtReveal : MonoBehaviour
    {
        public const int UiLayer = 5;
        /// <summary>Çizim kamerası sahnelerden uzakta durur (baskın kamerası 200, oda kamerası 30 birim öteyi görmez).</summary>
        const float RigY = -500;
        const float InkX = 115, LineSize = 61, MinLineSize = 44, LineWidth = 640, CursorGap = 9, HeaderY = 290;
        static readonly float[] TitleY = { 415, 541 };
        const float SubY = 668;
        /// <summary>Başlık ve gövde bu anda kesilir (fragmanın 77. karesi; sol sütunun kararması bu anın çevresinde).</summary>
        public const float CutAt = 3.208f;

        [SerializeField] Canvas screenCanvas;
        [SerializeField] RawImage screen;
        [Tooltip("Corrigible/UI/CrtReveal; geçişte kopyası kullanılır.")]
        [SerializeField] Material material;
        [Tooltip("Screen Space – Camera tuvali (1920 × 1080, Expand); kamerası geçişte kurulur, o zamana dek kapalı.")]
        [SerializeField] Canvas drawingCanvas;
        [Tooltip("Ortada 1920 × 1080: sol sütunun ve künyelerin yerleri bu alanın piksel biriminde.")]
        [SerializeField] RectTransform column;
        [SerializeField] CrtBoardDrawing board;
        [SerializeField] RectTransform labelRoot;
        [SerializeField] TMP_Text labelTemplate;
        [SerializeField] CrtRadioPanel panel;
        [SerializeField] TMP_Text header;
        [Tooltip("Raporun ilk üç satırı; daha çok satırda (her makine türü ayrı satır) ilki çoğaltılır.")]
        [SerializeField] TMP_Text[] lines = new TMP_Text[3];
        [SerializeField] TMP_Text titleTop, titleBottom, sub;
        [SerializeField] TMP_Text channel, code, footer;
        [Tooltip("Eski katman (HAT AÇILIYOR): künyeler onun Channel, Code ve Footer yazılarının üstüne oturur.")]
        [SerializeField] CrtTransition oldLayer;

        CrtRevealData data;
        Camera raidCamera, drawCamera, presenter;
        RenderTexture drawTexture, raidTarget, raidTexture;
        Material live;
        CommandBuffer copy;
        readonly List<TMP_Text> labelPool = new List<TMP_Text>();
        /// <summary>Bu geçişin satırları (sahnedeki üç satır ve gerekirse çoğaltılanlar) ve harf sayıları.</summary>
        readonly List<TMP_Text> rows = new List<TMP_Text>(), extraRows = new List<TMP_Text>();
        int[] lengths = new int[0];
        CrtRevealSchedule schedule;
        bool showingLocal;

        /// <summary>Geçiş kurulu mu (<see cref="Begin"/> ile <see cref="End"/> arası).</summary>
        public bool Open => data != null;

        /// <summary><see cref="Begin"/>'den beri baskın kamerasının dokuya çizdiği kare (ısınma iki kare bekler).</summary>
        public int RaidFrames { get; private set; }

        /// <summary>Gösterilen an (geçişin gerçek saniyesi); sönmede <see cref="Fade"/>'e verilen an. Kare çekimi ve testler okur.</summary>
        public float Seconds { get; private set; }

        /// <summary>Gösterilen anın çizelge karşılığı (<see cref="CrtRevealSchedule.Canon"/>, <see cref="CrtRevealTimeline"/>'ın anları).</summary>
        public float Canonical { get; private set; }

        /// <summary>Kurulu geçişin satır zamanı (<see cref="Begin"/> ile <see cref="End"/> arası; yoksa null).</summary>
        public CrtRevealSchedule Schedule => data != null ? schedule : null;

        /// <summary>Bu geçişin rapor satırları (sırayla).</summary>
        public IReadOnlyList<TMP_Text> Rows => rows;

        public Canvas ScreenCanvas => screenCanvas;
        public RawImage ScreenImage => screen;
        public Material Material => material;
        public Canvas DrawingCanvas => drawingCanvas;
        public RenderTexture DrawTexture => drawTexture;
        public RenderTexture RaidTexture => raidTexture;
        public Camera DrawCamera => drawCamera;
        public TMP_Text[] Lines => lines;

        /// <summary>
        /// Geçişi kurar: dokular, çizim ve sunum kameraları, baskın kamerasının hedefi, metinler. Katman perdesi kapalı açılır (eski katman
        /// ekranda kalır); ilk <see cref="Show"/> açar.
        /// </summary>
        public void Begin(CrtRevealData revealData, Camera raid)
        {
            Cleanup();
            if (revealData == null || raid == null) return;
            data = revealData;
            schedule = data.Schedule ?? CrtRevealSchedule.For(data.Lines, data.Pages);
            raidCamera = raid;
            RaidFrames = 0;
            Seconds = Canonical = 0;
            gameObject.SetActive(true);

            int w = Mathf.Max(1, UnityEngine.Screen.width), h = Mathf.Max(1, UnityEngine.Screen.height);
            Vector2 half = CrtRevealMaterial.HalfScreen(w, h);
            // Derinliksiz hedefe URP kamerası hiçbir şey çizmez ("Fake or uninitialized surface"): çizim dokusu derinlik tamponlu
            drawTexture = NewTexture(Mathf.Max(1, Mathf.RoundToInt(half.x * 2)), Mathf.Max(1, Mathf.RoundToInt(half.y * 2)), 24, 1, true, "CRT çizim");
            // Dokuya çizen kamera dokunun örnek sayısını kullanır: ekrandaki kareyle aynı olsun diye MSAA'lı hedefe çizer, her karede mip'li dokuya çözülür
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            int msaa = raid.allowMSAA && urp != null ? Mathf.Max(1, urp.msaaSampleCount) : 1;
            // URP dokuya çizen kamerada ara tamponu dokunun biçimiyle kurar: 8 bitlik hedefte kamera HDR'siz çizer (bloom ve ton eşleme
            // ekrandakinden ayrılır). Hedef boru hattının HDR biçiminde; her karede mip'li sRGB dokuya kopyalanır (MSAA çözülür, sRGB yazılır)
            raidTarget = NewTexture(w, h, RaidFormat(raid, urp), 24, msaa, false, "CRT baskın hedefi");
            raidTexture = NewTexture(w, h, 0, 1, true, "CRT baskın");
            copy = new CommandBuffer { name = "CRT baskın karesi" };
            copy.Blit(raidTarget, raidTexture);
            copy.GenerateMips(raidTexture);

            // Ekrana çizen kamera kalmayınca URP Overlay tuvallerini çizmez: tek işi zemini temizlemek olan bir kamera ekranı tutar
            presenter = NewCamera("CRT sunum kamerası", 100, 0, null);
            drawCamera = NewCamera("CRT çizim kamerası", -50, 1 << UiLayer, drawTexture);
            drawCamera.orthographic = true;
            drawCamera.orthographicSize = half.y;
            RenderPipelineManager.endCameraRendering += AfterCamera;
            raid.targetTexture = raidTarget;

            live = new Material(material) { hideFlags = HideFlags.DontSave, name = material.name + " (geçiş)" };
            CrtRevealMaterial.Bind(live, raidTexture, half);
            CrtRevealMaterial.Hide(live);
            screen.material = live;
            screen.texture = drawTexture;
            screen.color = Color.white;
            screenCanvas.enabled = true;

            drawingCanvas.worldCamera = drawCamera;
            drawingCanvas.planeDistance = 50;
            drawingCanvas.gameObject.SetActive(true);

            Texts();
            // Isınma (donma düzeltmesi): ilk Show'a dek tahta çizimi ve bütün harfleri son hâlleriyle gizli katmana çizilir (perde kapalı);
            // oturumun ilk baskınında harfler raporun ortasında tek karede kurulmaz, ağlar ve yazı atlası önceden ısınır
            board.Show(data.Board, CrtRevealTimeline.ReportEnd, schedule.ReportEnd);
            ShowLabels();
        }

        /// <summary>
        /// Geçişin <paramref name="seconds"/> anı (<see cref="CrtRevealTimeline"/>). <paramref name="glitch"/>: atlamanın ilk iki karesi.
        /// <paramref name="alpha"/>: katmanın saydamlığı (atlanarak gelindiyse 0,1 sn'de belirir).
        /// </summary>
        public void Show(float seconds, bool glitch = false, float alpha = 1)
        {
            if (data == null) return;
            // Gerçek an satırları, belirteçleri ve sürekli oynayanları; çizelge anı (rapor uzarken bekler) gerisini sürer
            float t = Seconds = seconds;
            float c = Canonical = schedule.Canon(t);
            board.Show(data.Board, c, t);
            ShowLabels();

            float level = CrtRevealTimeline.Column(c);
            bool cut = c >= CutAt;
            if (cut != showingLocal)
            {
                showingLocal = cut;
                header.text = cut ? data.Local : data.Incoming;
                Place(header, InkX, HeaderY);
            }
            Tint(header, 209, level);

            float voice = 0;
            Vector2? cursor = null;
            for (int i = 0; i < rows.Count; i++)
            {
                var line = rows[i];
                // Sayfası değişen satır silinir (açılış kalır); silinmeden önce kısa bir sönüş
                bool on = !cut && lengths[i] > 0 && t < schedule.ClearAt(i);
                if (line.enabled != on) line.enabled = on;
                if (!on) continue;
                int typed = schedule.Typed(i, lengths[i], t);
                if (line.maxVisibleCharacters != typed) line.maxVisibleCharacters = typed;
                Tint(line, 249, level * schedule.Fade(i, t));
                voice = Mathf.Max(voice, schedule.Voice(i, lengths[i], t));
            }
            // İmleç son başlamış satırın sonunda; satır sönerken gizlenir, sayfa arasında yeni sayfanın ilk satırının başında bekler
            if (!cut)
            {
                int at = schedule.CursorLine(t, out bool waiting);
                if (at >= 0 && at < rows.Count && lengths[at] > 0) cursor = CursorAt(at, waiting ? 0 : schedule.Typed(at, lengths[at], t));
            }
            panel.Show(c, t, voice, cursor);

            foreach (var title in new[] { titleTop, titleBottom })
            {
                if (title.enabled != cut) title.enabled = cut;
                Tint(title, 245, level);
            }
            if (sub.enabled != cut) sub.enabled = cut;
            Tint(sub, 204, level);

            float frame = CrtRevealTimeline.FrameText(c);
            Tint(channel, 189, frame);
            Tint(code, 165, frame);
            Tint(footer, 145, frame);

            CrtRevealMaterial.Apply(live, c, t, glitch);
            // Baskının arka planındaki parazit aynı anla akar; gerçek renk gelirken belirir (o ana dek tahtanın fosfor hâline karışmaz)
            RaidCrtStatic.Follow(t, CrtRevealTimeline.StaticIn(c));
            screen.color = new Color(1, 1, 1, Mathf.Clamp01(alpha));
        }

        /// <summary>
        /// Son an (t = <see cref="CrtRevealTimeline.End"/>): baskın kamerası ekrana döner, katman son dokusunu dondurur; köprü onu
        /// <see cref="Fade"/> ile 0,12 sn'de söndürür (iki kat çözünürlük açıkken kamera ekrana başka çizer).
        /// </summary>
        public void Handoff()
        {
            if (raidCamera != null && raidCamera.targetTexture == raidTarget) raidCamera.targetTexture = null;
            if (presenter != null) presenter.enabled = false;
            if (drawCamera != null) drawCamera.enabled = false;
        }

        public void Fade(float alpha, float seconds)
        {
            Seconds = seconds;
            if (screen != null) screen.color = new Color(1, 1, 1, Mathf.Clamp01(alpha));
        }

        /// <summary>Geçişi kapatır: dokular bırakılır, kameralar silinir, katman kapanır. Kurulu değilken de güvenli.</summary>
        public void End()
        {
            Cleanup();
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        void OnDestroy() => Cleanup();

        void Cleanup()
        {
            RenderPipelineManager.endCameraRendering -= AfterCamera;
            if (raidCamera != null && raidTarget != null && raidCamera.targetTexture == raidTarget) raidCamera.targetTexture = null;
            raidCamera = null;
            // Kamerasız Screen Space – Camera tuvali Overlay gibi çizilir: önce tuval kapanır
            if (drawingCanvas != null)
            {
                drawingCanvas.gameObject.SetActive(false);
                drawingCanvas.worldCamera = null;
            }
            Kill(ref drawCamera);
            Kill(ref presenter);
            if (screen != null)
            {
                screen.texture = null;
                screen.material = material;
                screen.color = Color.white;
            }
            copy?.Release();
            copy = null;
            Release(ref drawTexture);
            Release(ref raidTexture);
            Release(ref raidTarget);
            Gone(live);
            live = null;
            // Sonraki geçiş tuvali açtığında tahta bu baskının (o zaman yok olmuş) kamerasıyla yeniden kurulmasın, eski harfler görünmesin
            if (board != null) board.Show(null, 0);
            foreach (var l in labelPool) if (l != null && l.gameObject.activeSelf) l.gameObject.SetActive(false);
            data = null;
            schedule = null;
            showingLocal = false;
            RaidFrames = 0;
        }

        void AfterCamera(ScriptableRenderContext context, Camera cam)
        {
            if (cam == null) return;
            if (cam == drawCamera && drawTexture != null) drawTexture.GenerateMips();
            else if (cam == raidCamera && raidTarget != null && cam.targetTexture == raidTarget)
            {
                Graphics.ExecuteCommandBuffer(copy);
                RaidFrames++;
            }
        }

        // ---------- metinler ----------

        void Texts()
        {
            header.text = data.Incoming;
            int count = data.Lines?.Length ?? 0;
            rows.Clear();
            for (int i = 0; i < count; i++)
            {
                var row = Row(i);
                if (row != null) rows.Add(row);
            }
            // Kullanılmayan satırlar boş ve kapalı
            foreach (var l in lines) if (l != null && !rows.Contains(l)) { l.text = ""; l.enabled = false; }
            foreach (var l in extraRows) if (!rows.Contains(l)) { l.text = ""; l.enabled = false; }
            if (lengths.Length != rows.Count) lengths = new int[rows.Count];
            for (int i = 0; i < rows.Count; i++) rows[i].text = data.Lines[i] ?? "";
            titleTop.text = data.TitleTop;
            titleBottom.text = data.TitleBottom;
            sub.text = data.Sub;
            channel.text = data.Channel;
            code.text = data.Code;
            footer.text = data.Footer;
            // Kapalı TMP ölçülmez: yerleştirirken hepsi açık, Show gösterileni seçer
            foreach (var t in new[] { header, titleTop, titleBottom, sub }) t.enabled = true;
            foreach (var l in rows) l.enabled = true;
            Mirror(channel, oldLayer != null ? oldLayer.ChannelText : null);
            Mirror(code, oldLayer != null ? oldLayer.CodeText : null);
            Mirror(footer, oldLayer != null ? oldLayer.FooterText : null);
            Place(header, InkX, HeaderY);

            // 640 px'i geçen satır varsa hepsi birlikte küçülür (en az 44 px); satır aralığı daralırsa (bir sayfada dörtten çok satır) onunla
            // birlikte. Satır sayfadaki yerine oturur (açılış en üstte, sayfanın satırları altında; schedule.Slot)
            float widest = 0;
            foreach (var l in rows)
            {
                l.fontSize = LineSize;
                l.maxVisibleCharacters = 99999;
                if (!string.IsNullOrEmpty(l.text)) widest = Mathf.Max(widest, l.GetPreferredValues(l.text).x);
            }
            float size = widest > LineWidth ? Mathf.Max(MinLineSize, LineSize * LineWidth / widest) : LineSize;
            int slots = Mathf.Max(1, schedule.Slots);
            size = Mathf.Min(size, LineSize * CrtRadioPanel.LineStepFor(slots) / CrtRadioPanel.LineStep);
            for (int i = 0; i < rows.Count; i++)
            {
                var l = rows[i];
                l.fontSize = size;
                Place(l, InkX, CrtRadioPanel.LineYOf(SlotOf(i), slots));
                lengths[i] = string.IsNullOrEmpty(l.text) ? 0 : l.textInfo.characterCount;
                l.maxVisibleCharacters = 0;
            }
            // Ses dalgası en kalabalık sayfanın altına sığmazsa aşağı iner
            panel.Layout(slots);
            Place(titleTop, InkX, TitleY[0]);
            Place(titleBottom, InkX, TitleY[1]);
            Place(sub, InkX, SubY);
            showingLocal = false;
        }

        /// <summary>
        /// Metni ilk harfinin mürekkebi <paramref name="inkX"/>'te, büyük harflerin ortası <paramref name="capY"/>'de duracak yere koyar
        /// (1920 × 1080 biriminde, y aşağı; gecis.json › yazilar).
        /// </summary>
        void Place(TMP_Text text, float inkX, float capY)
        {
            var rt = text.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0, 0.5f);
            rt.anchoredPosition = new Vector2(inkX - 960, 540 - capY);
            text.ForceMeshUpdate(true, true);
            var info = text.textInfo;
            if (info == null || info.characterCount == 0) return;
            var c = info.characterInfo[0];
            float ink = c.textElement != null ? c.origin + c.textElement.glyph.metrics.horizontalBearingX * c.scale : c.origin;
            float capMid = c.baseLine + text.font.faceInfo.capLine * c.scale * 0.5f;
            rt.anchoredPosition -= new Vector2(ink, capMid);
        }

        /// <summary>İmleç: son görünen harfin bittiği yer + 9 px, satırın ortası.</summary>
        Vector2 CursorAt(int line, int typed)
        {
            var text = rows[line];
            var info = text.textInfo;
            float x = info.characterCount == 0 ? 0 : typed > 0 ? info.characterInfo[Mathf.Min(typed, info.characterCount) - 1].xAdvance : info.characterInfo[0].origin;
            Vector2 at = ToDrawing(text.rectTransform, new Vector3(x, 0, 0));
            return new Vector2(at.x + CursorGap, CrtRadioPanel.LineYOf(SlotOf(line), Mathf.Max(1, schedule.Slots)));
        }

        /// <summary>Satırın ekrandaki sırası (çizelgenin satırı yoksa kendi sırası).</summary>
        int SlotOf(int line) => line < schedule.Count ? schedule.Slot(line) : line;

        /// <summary>Raporun <paramref name="i"/>. satırı: sahnedeki üç satır, sonrakiler ilkinin kopyası (bir kez kurulur, geçişler arasında kalır).</summary>
        TMP_Text Row(int i)
        {
            if (i < lines.Length) return lines[i];
            var first = lines.Length > 0 ? lines[0] : null;
            if (first == null) return null;
            int extra = i - lines.Length;
            while (extraRows.Count <= extra)
            {
                var copyRow = Instantiate(first, first.transform.parent);
                copyRow.name = first.name + " " + (lines.Length + extraRows.Count + 1);
                extraRows.Add(copyRow);
            }
            return extraRows[extra];
        }

        /// <summary>Bir yazının yerel noktası, çizimin 1920 × 1080 biriminde (y aşağı).</summary>
        Vector2 ToDrawing(RectTransform rt, Vector3 local)
        {
            Vector3 p = column.InverseTransformPoint(rt.TransformPoint(local));
            return new Vector2(960 + p.x, 540 - p.y);
        }

        /// <summary>
        /// Künye eski katmandaki yazının tam üstüne oturur: aynı yer, boy, aralık ve hiza (eski katman ekran yüksekliğine göre ölçeklenir,
        /// bu tuval Expand). Eski katman görünmüyorsa sahnedeki 16:9 yeri kalır.
        /// </summary>
        void Mirror(TMP_Text mine, TMP_Text old)
        {
            if (mine == null || old == null || !old.isActiveAndEnabled || old.canvas == null) return;
            Canvas.ForceUpdateCanvases();
            float w = UnityEngine.Screen.width, h = UnityEngine.Screen.height, scale = Mathf.Min(w / 1920f, h / 1080f);
            float k = old.canvas.rootCanvas.scaleFactor / Mathf.Max(0.0001f, scale);
            var from = old.rectTransform;
            Vector3 pivot = from.position;
            var rt = mine.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = from.pivot;
            rt.sizeDelta = from.rect.size * k;
            rt.anchoredPosition = new Vector2((pivot.x - w * 0.5f) / scale, (pivot.y - h * 0.5f) / scale);
            mine.font = old.font;
            mine.fontSize = old.fontSize * k;
            mine.fontStyle = old.fontStyle;
            mine.characterSpacing = old.characterSpacing;
            mine.alignment = old.alignment;
            mine.textWrappingMode = old.textWrappingMode;
            mine.overflowMode = old.overflowMode;
        }

        static void Tint(TMP_Text text, float grey, float alpha)
        {
            if (text == null) return;
            // Sol sütun ve künyeler yeşil kanala yazar (tarama dokunmaz)
            alpha = Mathf.Clamp01(alpha);
            var c = new Color(0, CrtBoardDrawing.Shade(grey, alpha) / 255f, 0, alpha);
            if (text.color != c) text.color = c;
        }

        void ShowLabels()
        {
            var list = board.Labels;
            while (labelPool.Count < list.Count)
            {
                var copyLabel = Instantiate(labelTemplate, labelRoot);
                copyLabel.name = labelTemplate.name;
                labelPool.Add(copyLabel);
            }
            for (int i = 0; i < labelPool.Count; i++)
            {
                var l = labelPool[i];
                bool on = i < list.Count;
                if (l.gameObject.activeSelf != on) l.gameObject.SetActive(on);
                if (!on) continue;
                var label = list[i];
                if (l.text != label.Text) l.text = label.Text;
                if (l.fontSize != label.Size) l.fontSize = label.Size;
                // Tahtanın harfleri kırmızı kanala (tarama gerçek tahtayla değiştirir)
                float alpha = Mathf.Clamp01(label.Alpha);
                var c = new Color(CrtBoardDrawing.Shade(label.Grey, alpha) / 255f, 0, 0, alpha);
                if (l.color != c) l.color = c;
                l.rectTransform.anchoredPosition = new Vector2(label.At.x - 960, 540 - label.At.y);
            }
        }

        // ---------- dokular ve kameralar ----------

        static RenderTexture NewTexture(int w, int h, int depth, int msaa, bool mips, string name) =>
            NewTexture(w, h, GraphicsFormat.R8G8B8A8_SRGB, depth, msaa, mips, name);

        static RenderTexture NewTexture(int w, int h, GraphicsFormat format, int depth, int msaa, bool mips, string name)
        {
            var desc = new RenderTextureDescriptor(w, h, format, depth)
            {
                msaaSamples = msaa, useMipMap = mips, autoGenerateMips = false, sRGB = GraphicsFormatUtility.IsSRGBFormat(format),
            };
            var t = new RenderTexture(desc) { name = name, hideFlags = HideFlags.DontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            t.Create();
            return t;
        }

        /// <summary>Baskın kamerasının hedef biçimi: boru hattının ekrandaki ara tamponuyla aynı (HDR açıksa kayan noktalı).</summary>
        static GraphicsFormat RaidFormat(Camera raid, UniversalRenderPipelineAsset urp)
        {
            if (!raid.allowHDR || urp == null || !urp.supportsHDR) return GraphicsFormat.R8G8B8A8_SRGB;
            if (urp.hdrColorBufferPrecision == HDRColorBufferPrecision._64Bits) return GraphicsFormat.R16G16B16A16_SFloat;
            return SystemInfo.IsFormatSupported(GraphicsFormat.B10G11R11_UFloatPack32, GraphicsFormatUsage.Render)
                ? GraphicsFormat.B10G11R11_UFloatPack32 : GraphicsFormat.R16G16B16A16_SFloat;
        }

        Camera NewCamera(string name, float depth, int mask, RenderTexture target)
        {
            var go = new GameObject(name) { layer = UiLayer };
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(new Vector3(0, RigY, -100), Quaternion.identity);
            var c = go.AddComponent<Camera>();
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = new Color(0, 0, 0, 0);
            c.cullingMask = mask;
            c.depth = depth;
            c.nearClipPlane = 0.3f;
            c.farClipPlane = 200;
            c.allowHDR = false;
            c.allowMSAA = false;
            c.useOcclusionCulling = false;
            c.targetTexture = target;
            var u = c.GetUniversalAdditionalCameraData();
            u.renderType = CameraRenderType.Base;
            u.renderPostProcessing = false;
            u.renderShadows = false;
            u.requiresDepthTexture = false;
            u.requiresColorTexture = false;
            u.antialiasing = AntialiasingMode.None;
            u.dithering = false;
            u.stopNaN = false;
            return c;
        }

        static void Gone(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        static void Kill(ref Camera c)
        {
            if (c != null) Gone(c.gameObject);
            c = null;
        }

        static void Release(ref RenderTexture t)
        {
            if (t != null)
            {
                t.Release();
                Gone(t);
            }
            t = null;
        }
    }
}
