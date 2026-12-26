using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Üzerine gelme etiketi (K1 notu › ekran katmanı): 9 dilim kâğıt, 1,5 px mürekkep, sert gölge; başlık CP 700 18, satır
    /// LF 400 15 (klavye kısayolu yazılmaz). 400 ms gecikmeyle imlecin sol üstünde açılır, ekrandan taşarsa yansır.
    /// Etiket açıkken sahibi değişirse ya da sahibinin başlığı/satırı değişirse metin hemen yenilenir (bırakma önizlemesi bir
    /// hedeften ötekine geçer). <see cref="ShowAt(IHoverSource, Vector2)"/> etiketi imleç yerine verilen ekran noktasına koyar
    /// (klavye yolu). Sahibi <see cref="IHoverFrame"/> ise isteğe bağlı çerçeve onun rengini alır, değilse gizlenir.
    /// Sahibi <see cref="IHoverAnchor"/> ise ve çapası varsa (Rev6 menüsü · M2/MS) kâğıt imleç yerine çapanın yanında, boş
    /// duvarda durur: çapadan 26 px uzakta, üst kenarı çapanın 18 px üstünde, işaretçi ucu nesneye bakar; genişlik en geniş
    /// satır + 36 px (düzenin iç payı). Bu yol yalnız <see cref="pointer"/> bağlıysa çalışır (odanın etiketleri
    /// değişmez).
    /// Planlama panosunda yeri <see cref="Placer"/> seçer (kâğıtların yazısını örtmeyen yer; Ek5-F10); orada etiket imleçle gitmez.
    /// <para>
    /// <see cref="Layout.Rev6Menu"/> (Ek 4 · E1 adım 6; yalnız Giris, rmenu2.js:362–371): kâğıt düzen grubuyla değil kodla kurulur,
    /// değerler <c>menu.rev6.hoverTag.*</c> tokenlarından. Kutu w = en geniş satır + 36 (alt satırlar 19 px'te ölçülür), h = 30 + 28 × satır;
    /// yazılar x0 + 18'de, tabanlar kutunun üstünden 36 · 64 · 90. Keskin köşeli dolgu, önceden bulanıklaştırılmış 9 dilim gölge
    /// (α 0,55, 18 bulanıklık, 6 px aşağı; doğrusal karışıma pişirilmiş, shadow.linearK), 5 px içeride 2 px iç çerçeve, işaretçi üçgen (taban kutu kenarında üstten 16 … 38, uç çapanın
    /// 6 px berisinde). Çapasız (imleç) yolda aynı kâğıt, işaretçisiz. <see cref="Layout.Classic"/> (oda) eskisi gibidir.
    /// </para>
    /// </summary>
    public sealed class HoverTag : MonoBehaviour
    {
        /// <summary>Kâğıdın kurulma biçimi.</summary>
        public enum Layout
        {
            /// <summary>Düzen grubu ve ContentSizeFitter (oda; Revizyon 3 kâğıdı).</summary>
            Classic,
            /// <summary>Ek 4 menü kâğıdı: ölçü, yazı tabanları, gölge, iç çerçeve ve üçgen işaretçi kodla (menu.rev6.hoverTag).</summary>
            Rev6Menu
        }

        [SerializeField] RectTransform paper;
        [SerializeField] TMP_Text title, line;
        [SerializeField] Canvas canvas;
        [Tooltip("İsteğe bağlı ≈ 2 px çerçeve (kâğıdın çocuğu): sahibi IHoverFrame ise rengini alır, değilse gizli.")]
        [SerializeField] Image frame;
        [Header("Yanda duran etiket (Rev6 menüsü)")]
        [Tooltip("Kâğıdın kenarındaki işaretçi (45° döndürülmüş kare); boşsa yanda durma yolu kapalı.")]
        [SerializeField] RectTransform pointer;
        [Tooltip("İkinci, soluk satır (IHoverAnchor.Line2).")]
        [SerializeField] TMP_Text line2;
        [Tooltip("Dünya çapasını ekrana çeviren kamera (boşsa Camera.main).")]
        [SerializeField] Camera worldCamera;
        [Header("Düzen")]
        [Tooltip("Classic: düzen grubu (oda). Rev6Menu: Ek 4 menü kâğıdı (Giris), yerleşim kodla, değerler menu.rev6.hoverTag tokenlarından; " +
                 "işaretçi aynı nesnedeki UIPolygonGraphic'tir.")]
        [SerializeField] Layout layout = Layout.Classic;
        [Tooltip("Rev6Menu: önceden bulanıklaştırılmış 9 dilim gölge (e4u_hover_golge); kutudan shadow.pad taşar, shadow.dy aşağı.")]
        [SerializeField] Image menuShadow;
        [Tooltip("Rev6Menu: kâğıt dolgusu (keskin köşe, grain yok).")]
        [SerializeField] Graphic menuFill;
        [Tooltip("Rev6Menu: iç çerçeve (9 dilim e4u_hover_cerceve); çizgi ortası kenardan frame.inset içeride.")]
        [SerializeField] Image menuFrame;

        IHoverSource owner, shownOwner;
        float since;
        string shownTitle, shownLine, shownLine2;
        bool anchored, immediate;
        /// <summary>Kâğıt noktanın üstünde ortalı durur, alt kenarı bu kadar yukarıda (px); eksi ise imlecin yanındaki yerleşim.</summary>
        float above = -1;
        Vector2 anchor;
        // Placer'ın seçtiği yer ve hangi boy için seçildiği (boy değişince yeniden sorulur)
        Vector2 placedSize;
        Vector2? placed;
        bool layoutDirty;

        /// <summary>
        /// Etiketin yerini seçen: (sahip, etiketin boyu) → sol alt köşe, tuval birimi; null ise etiket imlecin yanındadır. Yalnız imleç yolunda sorulur
        /// (<see cref="ShowAt(IHoverSource, Vector2)"/> verilen noktada kalır). Panoyu <see cref="BoardView3D"/> bağlar.
        /// </summary>
        public System.Func<IHoverSource, Vector2, Vector2?> Placer { get; set; }

        /// <summary>Etiketi şu an isteyen kaynak (yoksa null).</summary>
        public IHoverSource Owner => owner;
        /// <summary>Kâğıt ekranda mı.</summary>
        public bool Visible => paper != null && paper.gameObject.activeSelf;
        /// <summary>Kâğıdın kurulma biçimi (oda Classic, Giris Rev6Menu).</summary>
        public Layout TagLayout => layout;

        public void Configure(RectTransform paperRoot, TMP_Text titleText, TMP_Text lineText, Canvas rootCanvas)
        {
            paper = paperRoot; title = titleText; line = lineText; canvas = rootCanvas;
        }

        /// <summary>Çerçeveyi bağlar (tek seferlik sahne script'i; null çerçevesiz etiket).</summary>
        public void ConfigureFrame(Image frameImage) => frame = frameImage;

        /// <summary>Etiketi imlecin yanında, gecikmeyle açar.</summary>
        public void Show(IHoverSource target) => Open(target, false, default, false);

        /// <summary>Etiketi <paramref name="screen"/> ekran noktasının (piksel) yanında, gecikmeyle açar (klavye yolu).</summary>
        public void ShowAt(IHoverSource target, Vector2 screen) => Open(target, true, screen, false);

        /// <summary>
        /// Etiketi ekran noktasının yanında açar; <paramref name="now"/> ise gecikme beklenmez (ör. reddedilen bırakmanın
        /// gerekçesi bırakılan yerde hemen görünür).
        /// </summary>
        public void ShowAt(IHoverSource target, Vector2 screen, bool now) => Open(target, true, screen, now);

        /// <summary>Etiketi hemen açar: noktanın üstünde yatayda ortalı, alt kenarı <paramref name="gap"/> px (1080p) yukarıda (göstergelerin bilgi kâğıdı).</summary>
        public void ShowAbove(IHoverSource target, Vector2 screen, float gap)
        {
            Open(target, true, screen, true);
            above = gap;
        }

        /// <summary>
        /// Açık ya da gecikmesini bekleyen etiketin ekran noktasını gecikmeyi yeniden başlatmadan günceller (sürüklenen kartın
        /// bırakma önizlemesi imleçle birlikte gider). Etiketin sahibi <paramref name="target"/> değilse hiçbir şey yapmaz.
        /// </summary>
        public void SetAnchor(IHoverSource target, Vector2 screen)
        {
            if (owner != target || target == null) return;
            anchored = true;
            anchor = screen;
        }

        public void Hide(IHoverSource target)
        {
            if (owner != target) return;
            owner = null;
            shownOwner = null;
            anchored = immediate = false;
            if (paper != null) paper.gameObject.SetActive(false);
        }

        void Open(IHoverSource target, bool atPoint, Vector2 screen, bool now)
        {
            owner = target;
            placedSize = Vector2.zero;
            since = Time.unscaledTime;
            anchored = atPoint;
            anchor = screen;
            immediate = now;
            above = -1;
        }

        static float Delay
        {
            get
            {
                var t = SiginakTheme.Active;
                return t != null ? t.NumberOf("motion.tooltipDelayS", 0.4f) : 0.4f;
            }
        }

        void LateUpdate()
        {
            if (owner == null || paper == null) return;
            bool visible = paper.gameObject.activeSelf;
            if (!visible && !immediate && Time.unscaledTime - since < Delay) return;
            if (!visible || owner != shownOwner) Fill();
            else
            {
                // Değeri değişen başlık ya da satır (dolabın sürgüsü, bırakma önizlemesinin hedefi)
                var t = owner.HoverTitle;
                if (t != shownTitle) SetTitle(t);
                var l = owner.Line;
                if (l != shownLine) SetLine(l);
                var l2 = SecondLine;
                if (l2 != shownLine2) SetLine2(l2);
                ApplyFrame();
            }
            if (!visible) paper.gameObject.SetActive(true);
            Place();
        }

        void Fill()
        {
            shownOwner = owner;
            SetTitle(owner.HoverTitle);
            SetLine(owner.Line);
            SetLine2(SecondLine);
            ApplyFrame();
        }

        string SecondLine => owner is IHoverAnchor a && pointer != null ? a.Line2 : null;

        void SetLine2(string text)
        {
            shownLine2 = text;
            menuDirty = layoutDirty = true;
            if (line2 == null) return;
            line2.gameObject.SetActive(!string.IsNullOrEmpty(text));
            line2.text = text ?? "";
        }

        void SetTitle(string text)
        {
            shownTitle = text;
            menuDirty = layoutDirty = true;
            if (title != null) title.text = text ?? "";
        }

        void SetLine(string text)
        {
            shownLine = text;
            menuDirty = layoutDirty = true;
            if (line == null) return;
            line.gameObject.SetActive(!string.IsNullOrEmpty(text));
            line.text = text ?? "";
        }

        void ApplyFrame()
        {
            if (frame == null) return;
            Color? tint = owner is IHoverFrame f ? f.Frame : (Color?)null;
            bool on = tint.HasValue;
            if (frame.enabled != on) frame.enabled = on;
            if (on && frame.color != tint.Value) frame.color = tint.Value;
        }

        // Rev6 menüsü (A.4): ekran pikseli 1920 × 1080 referansında
        const float BesideGap = 26, BesideTop = 18, PointerY = 27;

        void PlaceBeside(IHoverAnchor a)
        {
            if (canvas == null) return;
            var cam = worldCamera != null ? worldCamera : Camera.main;
            if (cam == null) return;
            var screen = cam.WorldToScreenPoint(a.TagAnchor.position);
            if (screen.z <= 0) return;
            float scale = canvas.scaleFactor;
            Vector2 at = (Vector2)screen / scale;
            var area = ((RectTransform)canvas.transform).rect;
            // Boyut kâğıdın düzeninden (VerticalLayoutGroup + ContentSizeFitter; Giris'te yatay da tercih edilen): yazılar değişmiş
            // olabilir, düzen hemen kurulur ve konum gerçek boyuta göre hesaplanır
            LayoutRebuilder.ForceRebuildLayoutImmediate(paper);
            var size = paper.rect.size;
            var side = a.TagSide;
            float x = side == HoverSide.Left ? at.x - BesideGap - size.x : at.x + BesideGap;
            // Sığmazsa öbür yana yansır
            if (x < 8 && side == HoverSide.Left) { side = HoverSide.Right; x = at.x + BesideGap; }
            else if (x + size.x > area.width - 8 && side == HoverSide.Right) { side = HoverSide.Left; x = at.x - BesideGap - size.x; }
            float top = Mathf.Min(at.y + BesideTop, area.height - 8);
            paper.anchorMin = paper.anchorMax = Vector2.zero;
            paper.pivot = Vector2.zero;
            paper.anchoredPosition = new Vector2(x, top - size.y);
            // İşaretçi: kâğıdın nesneye bakan kenarında, üstten PointerY
            pointer.gameObject.SetActive(true);
            pointer.anchorMin = pointer.anchorMax = new Vector2(side == HoverSide.Left ? 1 : 0, 1);
            pointer.pivot = new Vector2(0.5f, 0.5f);
            pointer.anchoredPosition = new Vector2(0, -PointerY);
            pointer.localRotation = Quaternion.Euler(0, 0, 45);
        }

        void Place()
        {
            if (layout == Layout.Rev6Menu)
            {
                PlaceMenu();
                return;
            }
            if (pointer != null && owner is IHoverAnchor a && a.TagAnchor != null)
            {
                PlaceBeside(a);
                return;
            }
            if (pointer != null) pointer.gameObject.SetActive(false);
            if (!anchored && Placer != null)
            {
                if (layoutDirty) LayoutRebuilder.ForceRebuildLayoutImmediate(paper);
                layoutDirty = false;
                if (placedSize != paper.rect.size)
                {
                    placedSize = paper.rect.size;
                    placed = Placer(owner, placedSize);
                }
                if (placed.HasValue)
                {
                    paper.anchorMin = paper.anchorMax = Vector2.zero;
                    paper.pivot = Vector2.zero;
                    paper.anchoredPosition = placed.Value;
                    return;
                }
            }
            Vector2 point;
            if (anchored) point = anchor;
            else
            {
                var mouse = Mouse.current;
                if (mouse == null) return;
                point = mouse.position.ReadValue();
            }
            if (canvas == null) return;
            var area = (RectTransform)canvas.transform;
            float scale = canvas.scaleFactor;
            Vector2 cursor = point / scale;
            if (above >= 0 && layoutDirty)
            {
                // Tek seferlik yer: yazının boyu bilinmeden ortalanmaz
                LayoutRebuilder.ForceRebuildLayoutImmediate(paper);
                layoutDirty = false;
            }
            var size = paper.rect.size;
            // Varsayılan: imlecin sol üstü; sığmazsa yatayda/dikeyde yansır
            float x = cursor.x - 12 - size.x, y = cursor.y + 12;
            if (x < 8) x = cursor.x + 18;
            if (y + size.y > area.rect.height - 8) y = cursor.y - 18 - size.y;
            if (above >= 0)
            {
                x = Mathf.Clamp(cursor.x - size.x / 2, 8, area.rect.width - 8 - size.x);
                y = Mathf.Min(cursor.y + above, area.rect.height - 8 - size.y);
            }
            paper.anchorMin = paper.anchorMax = Vector2.zero;
            paper.pivot = Vector2.zero;
            paper.anchoredPosition = new Vector2(x, y);
        }

        // ---------------------------------------------------------------- Rev6 menü düzeni (Ek 4 · E1 adım 6)

        const string MenuKey = "menu.rev6.hoverTag.";
        bool menuReady, menuDirty = true;
        Vector2 menuSize;
        UIPolygonGraphic menuPointer;
        readonly Vector2[] pointerCorners = new Vector2[3];
        bool pointerShaped;

        static float MN(string key, float fallback)
        {
            var t = SiginakTheme.Active;
            return t != null ? t.NumberOf(MenuKey + key, fallback) : fallback;
        }

        static Color MC(string key, Color fallback)
        {
            var t = SiginakTheme.Active;
            return t != null && t.TryGet(MenuKey + key, out var c) ? c : fallback;
        }

        static void Stretch(RectTransform rt, float inset) => Stretch(rt, new Vector2(inset, inset), new Vector2(-inset, -inset));

        static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        /// <summary>
        /// İlk kullanımda bir kez: kâğıdın düzen bileşenleri kapanır (tek aralıklı düzen grubu 36 · 64 · 90 tabanlarını veremez; sahnede
        /// de kapalı), yazılar taban hizalı ve sarmasız olur, başlığın kabı (Head) kâğıdı kaplar, işaretçi kâğıdın sol alt köşesine oturur
        /// (üçgenin köşeleri kâğıt yerelinde).
        /// </summary>
        void InitMenu()
        {
            menuReady = true;
            foreach (var g in paper.GetComponentsInChildren<LayoutGroup>(true)) g.enabled = false;
            foreach (var f in paper.GetComponentsInChildren<ContentSizeFitter>(true)) f.enabled = false;
            paper.anchorMin = paper.anchorMax = Vector2.zero;
            paper.pivot = Vector2.zero;
            foreach (var t in new[] { title, line, line2 })
            {
                if (t == null) continue;
                t.alignment = TextAlignmentOptions.BaselineLeft;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.overflowMode = TextOverflowModes.Overflow;
                t.margin = Vector4.zero;
                var rt = t.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.pivot = new Vector2(0, 0.5f);
                if (rt.parent is RectTransform holder && holder != paper) Stretch(holder, 0);
            }
            if (menuFill != null) Stretch(menuFill.rectTransform, 0);
            if (pointer != null)
            {
                menuPointer = pointer.GetComponent<UIPolygonGraphic>();
                pointer.anchorMin = pointer.anchorMax = pointer.pivot = Vector2.zero;
                pointer.anchoredPosition = Vector2.zero;
                pointer.sizeDelta = Vector2.zero;
                pointer.localRotation = Quaternion.identity;
            }
        }

        /// <summary>
        /// Kâğıdın ölçüsü ve yazıların yeri (yazı değişince yeniden): w = en geniş satır + extraW (başlık kendi puntosunda, alt satırlar
        /// measure3At puntosunda ölçülür: kare 18 px'lik 3. satırı 19 px'te ölçüyor), h = h0 + rowH × satır; satırlar görünenler sırasıyla
        /// x0 + padX'te, tabanları kutunun üstünden baselines[i].
        /// </summary>
        Vector2 MenuLayout()
        {
            if (!menuReady) InitMenu();
            if (!menuDirty) return menuSize;
            menuDirty = false;
            float padX = MN("padX", 18), measureAt = MN("measure3At", 19);
            float widest = 0;
            int rows = 0;
            if (title != null) widest = Mathf.Max(widest, PlaceRow(title, rows++, padX, 1));
            if (Shown(line)) widest = Mathf.Max(widest, PlaceRow(line, rows++, padX, measureAt / line.fontSize));
            if (Shown(line2)) widest = Mathf.Max(widest, PlaceRow(line2, rows++, padX, measureAt / line2.fontSize));
            menuSize = new Vector2(widest + MN("extraW", 36), MN("h0", 30) + MN("rowH", 28) * rows);
            paper.sizeDelta = menuSize;
            ApplyMenuStyle();
            return menuSize;
        }

        static bool Shown(TMP_Text t) => t != null && t.gameObject.activeSelf && !string.IsNullOrEmpty(t.text);

        /// <summary>Satırı yerine koyar (taban hizalı yazının tabanı dikdörtgenin ortasında); ölçü puntosundaki genişliğini döndürür.</summary>
        float PlaceRow(TMP_Text t, int row, float padX, float measureScale)
        {
            float width = string.IsNullOrEmpty(t.text) ? 0 : t.GetPreferredValues(t.text, 100000, 100000).x;
            float fallback = row == 0 ? 36 : row == 1 ? 64 : 90 + 26 * (row - 2);
            float baseline = MN("baselines[" + row + "]", fallback);
            var rt = t.rectTransform;
            rt.sizeDelta = new Vector2(Mathf.Ceil(width) + 2, MN("rowH", 28));
            rt.anchoredPosition = new Vector2(padX, -baseline);
            return width * measureScale;
        }

        /// <summary>Dolgu, gölge, iç çerçeve ve işaretçinin rengi ve yeri (tokenlardan).</summary>
        void ApplyMenuStyle()
        {
            var paperColor = MC("paper", new Color32(0xEC, 0xE3, 0xCB, 0xFF));
            if (menuFill != null) menuFill.color = paperColor;
            if (menuPointer != null) menuPointer.color = paperColor;
            if (menuShadow != null)
            {
                // Sprite kutunun pad px dışına taşar (Tools/ek4/hover_golge.py); gölge dy px aşağıda
                float pad = MN("shadow.pad", 32), dy = MN("shadow.dy", 6);
                Stretch(menuShadow.rectTransform, new Vector2(-pad, -pad - dy), new Vector2(pad, pad - dy));
                // Doku doğrusal karışıma pişirilmiş (a' = 1 − (1 − a)^k; tuval gama uzayında karıştırır): alfası normalize, tepe değeri burada
                float k = MN("shadow.linearK", 1);
                menuShadow.color = new Color(0, 0, 0, 1 - Mathf.Pow(1 - MN("shadow.alpha", 0.55f), k));
            }
            if (menuFrame != null)
            {
                // Tuvalin strokeRect'i çizgiyi inset'in iki yanına yayar (5 px içeride 2 px: 4–6 px); sprite'ın çizgisi dış kenarında
                Stretch(menuFrame.rectTransform, MN("frame.inset", 5) - MN("frame.w", 2) / 2);
                // Tuval yarı saydam çizgiyi kâğıdın üstüne gama uzayında karıştırır; doğrusal uzayda aynı alfa daha açık kalırdı:
                // kâğıtla önceden karıştırılıp opak çizilir (çizgi hep kâğıdın üstünde)
                var ink = MC("frame", new Color32(0x28, 0x24, 0x1E, 0xD9));
                var over = Color.Lerp(paperColor, ink, ink.a);
                over.a = 1;
                menuFrame.color = over;
            }
        }

        void PlaceMenu()
        {
            if (canvas == null) return;
            var size = MenuLayout();
            var area = ((RectTransform)canvas.transform).rect;
            float scale = canvas.scaleFactor;
            if (pointer != null && owner is IHoverAnchor a && a.TagAnchor != null)
            {
                var cam = worldCamera != null ? worldCamera : Camera.main;
                if (cam == null) return;
                var screen = cam.WorldToScreenPoint(a.TagAnchor.position);
                if (screen.z <= 0) return;
                Vector2 at = (Vector2)screen / scale;
                float gap = MN("gap", BesideGap);
                var side = a.TagSide;
                float x = side == HoverSide.Left ? at.x - gap - size.x : at.x + gap;
                // Sığmazsa öbür yana yansır
                if (x < 8 && side == HoverSide.Left) { side = HoverSide.Right; x = at.x + gap; }
                else if (x + size.x > area.width - 8 && side == HoverSide.Right) { side = HoverSide.Left; x = at.x - gap - size.x; }
                float top = Mathf.Min(at.y + MN("top", BesideTop), area.height - 8);
                var origin = new Vector2(x, top - size.y);
                paper.anchoredPosition = origin;
                ShapePointer(side, at - origin, size);
                return;
            }
            if (pointer != null) pointer.gameObject.SetActive(false);
            Vector2 point;
            if (anchored) point = anchor;
            else
            {
                var mouse = Mouse.current;
                if (mouse == null) return;
                point = mouse.position.ReadValue();
            }
            Vector2 cursor = point / scale;
            // Varsayılan: imlecin sol üstü; sığmazsa yatayda/dikeyde yansır
            float cx = cursor.x - 12 - size.x, cy = cursor.y + 12;
            if (cx < 8) cx = cursor.x + 18;
            if (cy + size.y > area.height - 8) cy = cursor.y - 18 - size.y;
            paper.anchoredPosition = new Vector2(cx, cy);
        }

        /// <summary>
        /// Üçgen işaretçi (kâğıt yerelinde; <paramref name="at"/> çapa): taban kutunun çapaya bakan kenarında, üstten pointer.base[0] …
        /// pointer.base[1]; uç çapanın pointer.tipIn kadar berisinde (kenardan gap − tipIn = 20 px dışarıda). Köşeler değişmedikçe ağ
        /// yeniden kurulmaz.
        /// </summary>
        void ShapePointer(HoverSide side, Vector2 at, Vector2 size)
        {
            pointer.gameObject.SetActive(true);
            if (menuPointer == null) return;
            bool left = side == HoverSide.Left;
            float edge = left ? size.x : 0, tipIn = MN("pointer.tipIn", 6);
            var b0 = new Vector2(edge, size.y - MN("pointer.base[0]", 16));
            var tip = new Vector2(left ? at.x - tipIn : at.x + tipIn, at.y);
            var b1 = new Vector2(edge, size.y - MN("pointer.base[1]", 38));
            if (pointerShaped && pointerCorners[0] == b0 && pointerCorners[1] == tip && pointerCorners[2] == b1) return;
            pointerShaped = true;
            pointerCorners[0] = b0;
            pointerCorners[1] = tip;
            pointerCorners[2] = b1;
            menuPointer.SetConvex(pointerCorners);
        }
    }
}
