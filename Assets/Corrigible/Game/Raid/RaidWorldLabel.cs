using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>Kameraya dönük, piksel boyutu korunan kâğıt etiket. Yalnız sunum verisi taşır.</summary>
    public sealed class RaidWorldLabel : MonoBehaviour
    {
        Camera view;
        TextMeshPro text;
        Mesh paper;
        MeshRenderer paperRenderer;
        Color paperColor, edgeColor;
        float pixels = 12, minimumPixels = 11, opacity = 1;
        bool dashed;
        Vector2 preferred;
        float glyphHeight;
        Color textColor;
        bool dirty = true;
        float lastPixelHeight;
        Vector3 anchor;
        Shader overlayShader;
        RaidScreenLabel screenLabel;
        int textRenderQueue;
        readonly Dictionary<Material, Material> overlayMaterials = new Dictionary<Material, Material>();

        Material OverlayMaterial(Material source)
        {
            if (source == null) return null;
            if (overlayMaterials.ContainsValue(source)) return source;
            if (overlayMaterials.TryGetValue(source, out var cached)) return cached;
            var material = new Material(source) { name = source.name + " Raid world overlay", hideFlags = HideFlags.DontSave };
            if (overlayShader != null) material.shader = overlayShader;
            material.renderQueue = textRenderQueue;
            overlayMaterials[source] = material;
            return material;
        }

        void RefreshSubmeshMaterials()
        {
            // Fallback glifleri de kâğıtla aynı derinlik davranışına uyar (✓ gibi).
            foreach (var submesh in text.GetComponentsInChildren<TMP_SubMesh>(true))
                submesh.sharedMaterial = OverlayMaterial(submesh.sharedMaterial);
        }

        public void SetAnchor(Vector3 value) { anchor = value; transform.position = value; }
        /// <summary>Etiketin bağlı olduğu dünya noktası (kenara kıstırma kaydırsa da değişmez).</summary>
        public Vector3 Anchor => anchor;
        public void ResetAnchor() { transform.position = anchor; }

        /// <summary>Yazısına dokunmadan gösterir ya da gizler (Ek 5 · Ek5-D1b: görünürlüğü odak bilir); ekran etiketi de birlikte
        /// (<see cref="OnDisable"/> yalnız Play'de gizler, geri açmaz). <c>Show…</c> çağrısı etiketi yine görünür yapar.</summary>
        public void SetVisible(bool value)
        {
            if (gameObject.activeSelf != value) gameObject.SetActive(value);
            if (screenLabel == null || screenLabel.gameObject.activeSelf == value) return;
            screenLabel.gameObject.SetActive(value);
            if (value) screenLabel.Refresh(transform.position);
        }

        public Rect ScreenBounds
        {
            get
            {
                if (screenLabel != null) { screenLabel.Refresh(transform.position); return screenLabel.ScreenBounds; }
                Refresh();
                if (view == null || glyphHeight <= 0) return default;
                var center = view.WorldToScreenPoint(transform.position);
                var size = preferred * (lastPixelHeight / glyphHeight) + new Vector2(10, 6);
                return new Rect((Vector2)center - size * 0.5f, size);
            }
        }

        public void ConfigureScreen(Camera camera, Canvas layer, RaidScreenLabel label, TMP_FontAsset font, Color paperInk, float fontPixels, float minimumFontPixels = 11)
        {
            view = camera; screenLabel = label; paperColor = paperInk; pixels = fontPixels;
            screenLabel.Configure(camera, layer, font, minimumFontPixels); screenLabel.SetPaperColor(paperInk);
        }

        public void ShowHealth(int hp, int max, Color ink, bool target = false, bool armor = false, Sprite glyph = null, Color? loss = null, string personName = null,
            bool machine = false, bool load = false)
        {
            if (screenLabel == null) { Show(Corrigible.Core.Loc.F("{0}/{1}", hp, max), ink, ink); return; }
            gameObject.SetActive(true); screenLabel.SetPaperColor(paperColor);
            screenLabel.ShowHealth(hp, max, ink, target, armor, glyph, loss, personName, machine, load); screenLabel.Refresh(transform.position);
        }
        /// <summary>Ek 4 · E5 B5: ekran etiketi çelik görünüşte mi (yoksa kâğıt ya da dünya yazısı).</summary>
        public bool Steel => screenLabel != null && screenLabel.Steel;
        /// <summary>Çelik görünüşün değerleri (ekran etiketi yoksa null).</summary>
        public RaidLabelStyle Style => screenLabel != null ? screenLabel.Style : null;
        /// <summary>Kutunun çapadan kayması (1080p px, y yukarı) ve dayanağı (yalnız ekran etiketinde).</summary>
        public void SetScreenOffset(Vector2 offset, Vector2? pivot = null) { if (screenLabel != null) screenLabel.SetScreenOffset(offset, pivot); }
        /// <summary>Seçili uzmanın etiketi (çelikte sarı kenar).</summary>
        public void SetSelected(bool value) { if (screenLabel != null) screenLabel.SetSelected(value); }
        /// <summary>Sırası gelen makinenin etiketi (çelikte kırmızı kenar).</summary>
        public void SetActiveTurn(bool value) { if (screenLabel != null) screenLabel.SetActiveTurn(value); }
        /// <summary>Ekrandaki kutu (yoksa null).</summary>
        public RaidScreenLabel Box => screenLabel;
        /// <summary>Etikette yazılı can ve plaka (ekran etiketi yoksa 0 ve yok).</summary>
        public int Health => screenLabel != null ? screenLabel.ShownHealth : 0;
        public bool Plated => screenLabel != null && screenLabel.HasArmor;
        /// <summary>Yazılı canı ve plakayı yerinde değiştirir (<see cref="RaidScreenLabel.SetHealth"/>); görünürlüğe dokunmaz.</summary>
        public void SetHealth(int hp, bool armored) { if (screenLabel != null) screenLabel.SetHealth(hp, armored); }
        /// <summary>Uzmanın, köpeğin ve aygıtın çelik etiketi; görünüş çelik değilken <see cref="ShowHealth"/> kullanılır.</summary>
        public void ShowPawn(string letter, int hp, int max, bool armor = false, bool load = false, string note = null)
        {
            if (screenLabel == null) return;
            gameObject.SetActive(true); screenLabel.ShowPawn(letter, hp, max, armor, load, note); screenLabel.Refresh(transform.position);
        }
        /// <summary>Makinenin ve tutsağın çelik etiketi.</summary>
        public void ShowMachine(Sprite icon, int hp, int max, bool armor = false, string note = null)
        {
            if (screenLabel == null) return;
            gameObject.SetActive(true); screenLabel.ShowMachine(icon, hp, max, armor, note); screenLabel.Refresh(transform.position);
        }
        /// <summary>Bina ve yer etiketi (tasarımın label'ı; tür, simge, pipler). Ekran etiketi yoksa düz yazı.</summary>
        public void ShowBuilding(string value, RaidScreenLabel.Kind kind, Color fallbackInk, int hp = 0, int max = 0)
        {
            if (screenLabel == null) { Show(max > 0 ? Corrigible.Core.Loc.F("{0} {1}/{2}", value, hp, max) : value, fallbackInk, fallbackInk); return; }
            gameObject.SetActive(true); screenLabel.ShowBuilding(value, kind, hp, max); screenLabel.Refresh(transform.position);
        }
        /// <summary>Rehber sekmesi (tasarımın tab'ı). Ekran etiketi yoksa düz yazı.</summary>
        public void ShowGuideTab(string value, Color fallbackInk)
        {
            if (screenLabel == null) { Show(value, fallbackInk, fallbackInk); return; }
            gameObject.SetActive(true); screenLabel.ShowGuideTab(value); screenLabel.Refresh(transform.position);
        }
        /// <summary>Çelik sıra kutusu (bekliyor, sırası, oynadı); <paramref name="attached"/>: makinenin görünen etiketi, yoksa null.</summary>
        public void ShowOrder(string number, RaidScreenLabel.Order state, RaidWorldLabel attached = null)
        {
            if (screenLabel == null) { Show(number, Color.black, Color.black); return; }
            gameObject.SetActive(true); screenLabel.ShowOrder(number, state, attached != null ? attached.screenLabel : null); screenLabel.Refresh(transform.position);
        }
        /// <summary>Hasar kutusu (tasarımın dmg'si).</summary>
        public void ShowDamage(string value, Color fallbackInk)
        {
            if (screenLabel == null) { Show(value, fallbackInk, fallbackInk); return; }
            gameObject.SetActive(true); screenLabel.ShowDamage(value); screenLabel.Refresh(transform.position);
        }

        /// <summary>Ek5-G6 · kural etiketi (<see cref="RaidScreenLabel.ShowRule"/>). Ekran etiketi yoksa düz yazı (stilin çip renkleriyle).</summary>
        public void ShowRule(string value, RaidRuleStyle style, Color fallbackInk, Color fallbackEdge, bool dashedEdge = false)
        {
            if (screenLabel == null) { Show(value, fallbackInk, fallbackEdge, dashedEdge); return; }
            gameObject.SetActive(true); screenLabel.ShowRule(value, style); screenLabel.Refresh(transform.position);
        }
        /// <summary>Ek5-G6 · kural hasarı (<see cref="RaidScreenLabel.ShowRuleDamage"/>; şeridin renginde). Ekran etiketi yoksa düz yazı.</summary>
        public void ShowRuleDamage(string value, RaidRuleStyle style, RaidRuleStyle.DamageGround ground, Vector2 offset, Color fallbackInk)
        {
            if (screenLabel == null) { Show(value, fallbackInk, fallbackInk); return; }
            gameObject.SetActive(true); screenLabel.ShowRuleDamage(value, style, ground, offset); screenLabel.Refresh(transform.position);
        }

        /// <summary>Niyet rozeti (yalnız simge, kâğıtsız); ekran etiketi yoksa gizli.</summary>
        public void ShowIcon(Sprite icon, float size, Color tint)
        {
            if (screenLabel == null || icon == null) { gameObject.SetActive(false); return; }
            gameObject.SetActive(true); screenLabel.ShowIcon(icon, size, tint); screenLabel.Refresh(transform.position);
        }

        /// <summary>Kâğıt görünüşte sıra sayısı (rakam 20 px); ekran etiketi yoksa düz yazı.</summary>
        public void ShowFlag(string value, Color ink, Color edge)
        {
            if (screenLabel == null) { Show(value, ink, edge); return; }
            gameObject.SetActive(true); screenLabel.SetPaperColor(paperColor);
            screenLabel.ShowFlag(value, ink, edge); screenLabel.Refresh(transform.position);
        }

        public void OffsetPixels(Vector2 offset)
        {
            if (view == null) return;
            var screen = view.WorldToScreenPoint(anchor);
            transform.position = view.ScreenToWorldPoint(screen + new Vector3(offset.x, offset.y, 0));
            if (screenLabel != null) screenLabel.Refresh(transform.position);
        }

        public void Configure(Camera camera, TMP_FontAsset font, Material fontMaterial, Material paperMaterial, Color paperInk, float fontPixels = 12, float minimumFontPixels = 11, Shader overlayFontShader = null)
        {
            view = camera; paperColor = paperInk; pixels = fontPixels; minimumPixels = minimumFontPixels;
            overlayShader = overlayFontShader != null ? overlayFontShader : Shader.Find("TextMeshPro/Distance Field Overlay");
            textRenderQueue = Mathf.Max(3101, paperMaterial != null ? paperMaterial.renderQueue + 1 : 3101);
            if (text == null)
            {
                var body = new GameObject("Text", typeof(TextMeshPro));
                body.transform.SetParent(transform, false);
                text = body.GetComponent<TextMeshPro>();
            }
            text.font = font;
            text.fontSharedMaterial = OverlayMaterial(fontMaterial != null ? fontMaterial : font != null ? font.material : text.fontSharedMaterial);
            text.fontStyle = FontStyles.Bold;
            text.fontSize = 28;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.enableAutoSizing = false;
            text.raycastTarget = false;
            text.sortingOrder = 54;
            if (paper == null)
            {
                var back = new GameObject("Paper", typeof(MeshFilter), typeof(MeshRenderer));
                back.transform.SetParent(transform, false);
                paper = new Mesh { name = "Raid label paper" };
                back.GetComponent<MeshFilter>().sharedMesh = paper;
                paperRenderer = back.GetComponent<MeshRenderer>();
            }
            paperRenderer.sharedMaterial = paperMaterial;
            paperRenderer.sortingOrder = 53;
            paperRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            paperRenderer.receiveShadows = false;
            preferred = default; dirty = true;
        }

        public void Show(string value, Color ink, Color edge, bool dashedEdge = false)
        {
            if (screenLabel != null)
            {
                gameObject.SetActive(true); screenLabel.SetPaperColor(paperColor);
                screenLabel.ShowText(value, ink, edge, pixels); screenLabel.Refresh(transform.position); return;
            }
            // Play'den çıkarken ekran etiketi önce yok edilir; dünya yazısı hiç kurulmadıysa çizecek bir şey yok
            if (text == null) return;
            if (text.text == value && textColor == ink && edgeColor == edge && dashed == dashedEdge && preferred.y > 0)
            {
                gameObject.SetActive(true); Refresh(); return;
            }
            textColor = ink; edgeColor = edge; dashed = dashedEdge;
            dirty = true;
            text.text = value;
            text.color = ink;
            preferred = text.GetPreferredValues(value);
            preferred.x = Mathf.Max(preferred.x, 0.2f); preferred.y = Mathf.Max(preferred.y, 0.1f);
            // Satır metriğinin tam sınırında kırpılmaya güvenmeyelim; kâğıt yine preferred boyutunda kalır.
            text.rectTransform.sizeDelta = preferred + new Vector2(2, 2);
            gameObject.SetActive(true);
            text.ForceMeshUpdate();
            RefreshSubmeshMaterials();
            glyphHeight = Mathf.Max(0.1f, text.textBounds.size.y);
            Refresh();
        }

        public void SetOpacity(float value) { if (Mathf.Approximately(opacity, value)) return; opacity = value; screenLabel?.SetOpacity(value); dirty = true; Refresh(); }
        public void SetPaperColor(Color value) { if (paperColor == value) return; paperColor = value; screenLabel?.SetPaperColor(value); dirty = true; Refresh(); }

        void LateUpdate() { if (view != null && (text != null || screenLabel != null)) Refresh(); }

        void Refresh()
        {
            if (screenLabel != null) { screenLabel.Refresh(transform.position); return; }
            if (view == null || text == null || preferred.y <= 0) return;
            transform.rotation = view.transform.rotation;
            float canvasScale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            float pixelHeight = Mathf.Max(minimumPixels, pixels * canvasScale);
            float unitsPerPixel = view.orthographic ? 2 * view.orthographicSize / Mathf.Max(1, view.pixelHeight) : 0.012f;
            // TMP satır yüksekliği yerine gerçek glif sınırı: dünya yazısı gerçekten en az 11 piksel olsun.
            float scale = pixelHeight * unitsPerPixel / glyphHeight;
            transform.localScale = Vector3.one * scale;
            if (!dirty && Mathf.Approximately(lastPixelHeight, pixelHeight)) return;
            dirty = false; lastPixelHeight = pixelHeight;
            float onePixel = glyphHeight / pixelHeight;
            float x = preferred.x * 0.5f + onePixel * 5, y = preferred.y * 0.5f + onePixel * 3;
            var verts = new List<Vector3>(); var colors = new List<Color>(); var triangles = new List<int>();
            void Rect(float x0, float y0, float x1, float y1, float z, Color c)
            {
                int start = verts.Count; c.a *= opacity;
                verts.Add(new Vector3(x0, y0, z)); verts.Add(new Vector3(x1, y0, z)); verts.Add(new Vector3(x1, y1, z)); verts.Add(new Vector3(x0, y1, z));
                for (int i = 0; i < 4; i++) colors.Add(c);
                triangles.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }
            Rect(-x + onePixel, -y - onePixel, x + onePixel, y - onePixel, 0.04f, new Color(0, 0, 0, 0.28f));
            Rect(-x, -y, x, y, 0.025f, paperColor);
            float stroke = onePixel * 1.2f;
            if (dashed)
            {
                for (float t = -x; t < x; t += onePixel * 7)
                { float end = Mathf.Min(x, t + onePixel * 4); Rect(t, -y, end, -y + stroke, 0.015f, edgeColor); Rect(t, y - stroke, end, y, 0.015f, edgeColor); }
                for (float t = -y; t < y; t += onePixel * 7)
                { float end = Mathf.Min(y, t + onePixel * 4); Rect(-x, t, -x + stroke, end, 0.015f, edgeColor); Rect(x - stroke, t, x, end, 0.015f, edgeColor); }
            }
            else
            {
                Rect(-x, -y, x, -y + stroke, 0.015f, edgeColor); Rect(-x, y - stroke, x, y, 0.015f, edgeColor);
                Rect(-x, -y, -x + stroke, y, 0.015f, edgeColor); Rect(x - stroke, -y, x, y, 0.015f, edgeColor);
            }
            paper.Clear(); paper.SetVertices(verts); paper.SetColors(colors); paper.SetTriangles(triangles, 0); paper.RecalculateBounds();
            text.color = new Color(textColor.r, textColor.g, textColor.b, textColor.a * opacity);
        }

        void OnDestroy()
        {
            if (screenLabel != null) Destroy(screenLabel.gameObject);
            if (paper != null) Destroy(paper);
            foreach (var material in overlayMaterials.Values) if (material != null) Destroy(material);
            overlayMaterials.Clear();
        }
        void OnDisable() { if (screenLabel != null) screenLabel.gameObject.SetActive(false); }
    }
}
