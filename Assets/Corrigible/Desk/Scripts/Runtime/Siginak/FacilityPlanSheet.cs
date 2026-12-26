using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Bina planının bir paftası (tesis aşama 5; §7.1): ozalit kâğıt, başlık ("PAFTA 1/3 · GİRİŞ"), 8 × 8 çizim alanı ve antet
    /// (oda adı; şart ya da donanım). Bilinen odada çizim <see cref="FacilityPlanSketch"/>'in yedi katmanıdır (ızgara, duvar, menfez
    /// bağı, yapı ve nesneler, şart alanları, şart parçaları, aşama 10'da önlemlerin kırmızı kalemi); bilinmeyende yalnız dış çerçeve ve "PLAN YOK" damgası. Renkler
    /// <c>plan.*</c> token'larından (tokens_siginak.json). Üzerine gelince ortak etiket planı sözle verir. Kararı vermez, yalnız çizer.
    /// Rev6 3.11: başlığın sağında ölçek (1:50) ve altında ince çizgi; bilinen paftada çizimin altında A–H, solunda 1–8 (8 üstte, baskın
    /// tahtasıyla aynı), antet sütununda lejant (S31; çizimdeki işaretin örneği ve adı); sağ altta kutulu durum satırı. Bilinmeyende
    /// PLAN YOK damgası planStamp yazısıyla, space.planSheet.stampDeg kadar dönük.
    /// Ek 4 · E3 4e (tasarım K23, kls.js paftaPlan; cevap Q13 (b)): başlık çizgisi mürekkep rengi; duvar karesi 2 px içeride dolu kare;
    /// harfli kutu nesneleri (harf var olan adın ilk harfi; pano ve anten kesik), kepenk taraması, menfez kilidi, geçitte kanat ve kesik
    /// yay; lejant "harf + ad"; antetin notu kırmızı kalem (Kalam, plan.pen). Bilinen paftada durum satırı gizli. Bilinmeyende iç çerçeve
    /// ve ortasında sarabilen PLAN YOK damgası (iç pay space.planSheet.stampPad, en çok space.planSheet.stampMaxPx).
    /// </summary>
    public sealed class FacilityPlanSheet : MonoBehaviour
    {
        [SerializeField] Image shadow, fill, edge;
        [SerializeField] UiHoverTarget hover;
        [SerializeField] TMP_Text title, caption, note;
        [Tooltip("Çizim alanı (8 kare); katmanlar onu doldurur.")]
        [SerializeField] RectTransform drawing;
        [SerializeField] UILineGraphic grid, walls, links, lines, areas, parts;
        [Tooltip("Tesis aşama 10 (K41): YZ'nin yapısal önlemleri, kırmızı kalem (plan.counter); parts'ın üstünde.")]
        [SerializeField] UILineGraphic counter;
        [SerializeField] RectTransform stamp;
        [SerializeField] Image stampFrame;
        [SerializeField] TMP_Text stampWord;
        [SerializeField] Sprite frameSolid, frameDashed;

        /// <summary>Rev6 3.11 (S31): lejant satırı: örnek işaret ve adı.</summary>
        [Serializable] public sealed class LegendRow
        {
            public GameObject root;
            public UILineGraphic glyph;
            public TMP_Text word;
            [Tooltip("Ek 4 · E3 4e: harfli satırda işaretin yerine harf.")]
            public TMP_Text letter;
        }

        [Tooltip("Ek 4 · E3 4e: kesik mürekkep katmanı (pano/anten kutusu, geçidin yayı).")]
        [SerializeField] UILineGraphic dashed;
        [Tooltip("Ek 4 · E3 4e: harfli kutuların açık zemini (Lines'ın altında).")]
        [SerializeField] UILineGraphic fills;
        [Tooltip("Ek 4 · E3 4e: harfli kutuların harf havuzu (çizimin üstünde).")]
        [SerializeField] TMP_Text[] letters = Array.Empty<TMP_Text>();
        [Tooltip("Ek 4 · E3 4e: bilinmeyen paftanın iç çerçevesi (çizim karesinin yerine).")]
        [SerializeField] Image unknownFrame;

        [Tooltip("Rev6 3.11: başlığın sağında ölçek (1:50).")]
        [SerializeField] TMP_Text scale;
        [Tooltip("Rev6 3.11: başlığın altındaki ince çizgi.")]
        [SerializeField] Image titleRule;
        [Tooltip("Rev6 3.11: çizimin altında A–H, solunda 1–8 (8 üstte); yalnız bilinen paftada.")]
        [SerializeField] TMP_Text[] columnNames = Array.Empty<TMP_Text>(), rowNames = Array.Empty<TMP_Text>();
        [Tooltip("Rev6 3.11 (S31): antet sütununda lejant havuzu (FacilityPlanBuilder.LegendMax).")]
        [SerializeField] LegendRow[] legend = Array.Empty<LegendRow>();
        [Tooltip("Lejant örneğinin kenarı (px).")]
        [SerializeField] float legendGlyph = 16;
        [Tooltip("Rev6 3.11 (S31): sağ altta kutulu durum satırı.")]
        [SerializeField] RectTransform statusBox;
        [SerializeField] Image statusFrame;
        [SerializeField] TMP_Text status;

        [Header("İlk açılışta çizim (SonSalter_IlkSaatler PROMPT §6)")]
        [Tooltip("Antet ve lejant: çizimden sonra belirir.")]
        [SerializeField] CanvasGroup legendGroup;
        [Tooltip("İlerleyen kenarın beyaz parıltısı (paftanın son çocuğu; dinlenirken kapalı).")]
        [SerializeField] PlanRevealEdge revealEdge;

        /// <summary>Testler ve yerleşim: paftanın kendi dikdörtgeni.</summary>
        public RectTransform Rect => (RectTransform)transform;

        /// <summary>Son çizilen pafta (testler ve üzerine gelme okur).</summary>
        public FacilityPlanSheetData Data { get; private set; }
        /// <summary>Son çizim (katman yolları).</summary>
        public FacilityPlanSketch Sketch { get; private set; }

        public void Render(FacilityPlanSheetData d)
        {
            Data = d;
            var t = SiginakTheme.Active;
            bool known = d != null && d.Known;
            shadow.color = t.ColorOf("plan.shadow");
            fill.color = t.ColorOf("plan.paper");
            edge.color = t.ColorOf("plan.edge");
            title.text = d?.Title ?? "";
            title.color = caption.color = note.color = t.ColorOf("plan.line");
            caption.gameObject.SetActive(known && !string.IsNullOrEmpty(d.Caption));
            caption.text = known ? d.Caption ?? "" : "";
            note.gameObject.SetActive(known && !string.IsNullOrEmpty(d.Note));
            note.text = known ? d.Note ?? "" : "";
            // Ek 4 · E3 4e: antetin notu kırmızı kalem (Kalam; plan.pen)
            note.color = t.ColorOf(unknownFrame != null ? "plan.pen" : known && d.NoteIsEvent ? "plan.part" : "plan.line");
            hover.Title = d?.HoverTitle;
            hover.Line = d?.HoverLine;

            float cell = drawing.rect.width / FacilityPlanSketch.N;
            Sketch = FacilityPlanSketch.Draw(d, cell);
            Layer(grid, Sketch.Grid, "plan.grid");
            Layer(walls, Sketch.Walls, "plan.wall");
            walls.Thickness = unknownFrame != null ? cell - 2 * FacilityPlanSketch.WallInset : cell;
            Layer(links, Sketch.Links, "plan.line");
            links.SetDash(new[] { 1.5f, 3f });
            // Tesis aşama 11 (K39-6): izler mürekkep katmanında (sahne değişmez)
            Layer(lines, Sketch.Traces.Count == 0 ? Sketch.Lines : new List<List<Vector2>>(Sketch.Lines.Concat(Sketch.Traces)), "plan.line");
            Layer(areas, Sketch.Areas, "plan.part");
            areas.SetDash(new[] { 3f, 2.5f });
            Layer(parts, Sketch.Parts, "plan.part");
            if (counter != null) Layer(counter, Sketch.Counter, "plan.counter");
            if (dashed != null)
            {
                Layer(dashed, Sketch.Dashed, "plan.line");
                dashed.SetDash(new[] { 5f, 4f });
            }
            if (fills != null)
            {
                Layer(fills, Sketch.Fills, "plan.boxFill");
                fills.Thickness = cell - 6;
            }
            Letters(t);
            // Bilinmeyen pafta: çizim karesinin çerçevesi yerine paftanın iç çerçevesi
            if (unknownFrame != null)
            {
                unknownFrame.gameObject.SetActive(!known && d != null);
                unknownFrame.color = t.ColorOf("plan.unknownFrame");
                if (!known) lines.gameObject.SetActive(false);
            }

            stamp.gameObject.SetActive(!known && d != null);
            if (!known && d != null) Stamp(t, d.Stamp ?? "");

            // Rev6 3.11: ölçek, başlık çizgisi, kenar adları, lejant ve durum (başlığa ApplyType yapılmaz: sahnedeki CP 700 14 kalır)
            if (scale != null)
            {
                scale.text = Loc.T("1:50");
                t.ApplyType(scale, "planScale");
                scale.color = t.ColorOf("plan.line");
            }
            if (titleRule != null) titleRule.color = t.ColorOf(unknownFrame != null ? "plan.line" : "plan.edge");
            Edges(t, known);
            Legend(t, known ? d.Legend : null);
            // Ek 4 · E3 4e: bilinen paftada durum satırı yazılmaz (plan çizimde); bilinmeyende "dinleme bekleniyor"
            Status(t, known && unknownFrame != null ? null : d?.Status);
        }

        /// <summary>Ek 4 · E3 4e: harf havuzu çizimdeki harfli kutuların ortasına (CP 700 14, mürekkep); fazlası kapalı.</summary>
        void Letters(SiginakTheme t)
        {
            for (int i = 0; i < letters.Length; i++)
            {
                var l = letters[i];
                bool on = Sketch != null && i < Sketch.Letters.Count;
                l.gameObject.SetActive(on);
                if (!on) continue;
                var (center, word) = Sketch.Letters[i];
                l.text = word;
                l.color = t.ColorOf("plan.line");
                var rt = l.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = drawing.anchoredPosition + new Vector2(center.x, -center.y);
            }
        }

        /// <summary>Kenar adları: sütun adları çizimin altında kare ortalarında, satır adları solunda (y = 0 en üstte, "8").</summary>
        void Edges(SiginakTheme t, bool known)
        {
            float c = drawing.rect.width / FacilityPlanSketch.N, h = drawing.rect.height;
            var o = drawing.anchoredPosition; // drawing: çapa ve pivot sol üst (0,1); kenar yazıları aynı çapada
            for (int x = 0; x < columnNames.Length; x++)
            {
                var l = columnNames[x];
                l.gameObject.SetActive(known);
                if (!known) continue;
                l.text = FacilityPlanSketch.ColumnName(x);
                t.ApplyType(l, "planEdge");
                l.color = t.ColorOf("plan.line");
                var rt = l.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.pivot = new Vector2(0.5f, 1);
                rt.anchoredPosition = o + new Vector2((x + 0.5f) * c, -h - 3);
            }
            for (int y = 0; y < rowNames.Length; y++)
            {
                var l = rowNames[y];
                l.gameObject.SetActive(known);
                if (!known) continue;
                l.text = FacilityPlanSketch.RowName(y);
                t.ApplyType(l, "planEdge");
                l.color = t.ColorOf("plan.line");
                var rt = l.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.pivot = new Vector2(1, 0.5f);
                rt.anchoredPosition = o + new Vector2(-4, -(y + 0.5f) * c);
            }
        }

        /// <summary>Lejant: verideki satır kadar açık; örnek işaret çizimin mürekkebiyle.</summary>
        void Legend(SiginakTheme t, List<PlanLegendEntry> entries)
        {
            for (int i = 0; i < legend.Length; i++)
            {
                var row = legend[i];
                var e = entries != null && i < entries.Count ? entries[i] : null;
                row.root.SetActive(e != null);
                if (e == null) continue;
                row.word.text = e.Word ?? "";
                t.ApplyType(row.word, "planLegend");
                row.word.color = t.ColorOf("plan.line");
                row.glyph.color = t.ColorOf("plan.line");
                // Ek 4 · E3 4e (Q13 (b)): harfli satırda işaretin yerine harf ("S sivil sunucu")
                bool lettered = row.letter != null && !string.IsNullOrEmpty(e.Letter);
                if (row.letter != null)
                {
                    row.letter.gameObject.SetActive(lettered);
                    row.letter.text = e.Letter ?? "";
                    row.letter.color = t.ColorOf("plan.line");
                }
                row.glyph.gameObject.SetActive(!lettered);
                row.glyph.SetPathsTopLeft(lettered ? new List<List<Vector2>>() : FacilityPlanSketch.Sample(e, legendGlyph), Vector2.zero);
            }
        }

        /// <summary>Durum satırı: kutu yazıya göre (iç pay 8/4 px), düz çerçeve, mürekkep rengi.</summary>
        void Status(SiginakTheme t, string word)
        {
            if (statusBox == null) return;
            bool on = !string.IsNullOrEmpty(word);
            statusBox.gameObject.SetActive(on);
            if (!on) return;
            status.text = word;
            t.ApplyType(status, "planStatus");
            status.textWrappingMode = TextWrappingModes.NoWrap;
            status.color = statusFrame.color = t.ColorOf("plan.line");
            statusFrame.sprite = frameSolid;
            statusFrame.type = Image.Type.Sliced;
            statusFrame.fillCenter = false;
            statusBox.sizeDelta = status.GetPreferredValues(word) + new Vector2(16, 8);
        }

        static float DrawSeconds => Mathf.Max(0.01f, SiginakTheme.Active.NumberOf("plan.revealS", 0.9f));
        static float LegendSeconds => Mathf.Max(0.01f, SiginakTheme.Active.NumberOf("plan.revealLegendS", 0.2f));
        /// <summary>Çizimin bütün süresi: önce plan soldan sağa, sonra antet ve lejant.</summary>
        public static float RevealSeconds => DrawSeconds + LegendSeconds;

        IEnumerable<MaskableGraphic> Drawn
        {
            get
            {
                foreach (var g in new[] { walls, links, lines, areas, parts, counter, dashed, fills }) if (g != null) yield return g;
                foreach (var l in letters) if (l is MaskableGraphic m) yield return m;
                foreach (var c in columnNames) if (c is MaskableGraphic n) yield return n;
            }
        }

        /// <summary>Çizimin ilerleyen kenarı birkaç pikselde söner; parıltı çizimin altından ve üstünden biraz taşar.</summary>
        const float EdgeSoft = 6, EdgeOver = 12;

        bool clipped;

        /// <summary>
        /// Planın <paramref name="t"/>. saniyedeki hâli: ızgara ve satır numaraları baştan görünür, çizim ve sütun harfleri kenarın soluna kadar, antet en son. Eksi değer
        /// kesmeyi kaldırır (dinlenen pafta). Kesme çizerin kendi dikdörtgenidir (kök tuvalin ekseninde): nesneler yer değiştirmez.
        /// </summary>
        public void SetReveal(float t)
        {
            bool on = t >= 0 && t < RevealSeconds;
            if (!on && !clipped) return;
            clipped = on;
            float p = on ? Mathf.Clamp01(t / DrawSeconds) : 1;
            var r = drawing.rect;
            var root = drawing.GetComponentInParent<Canvas>(true)?.rootCanvas;
            var at = drawing.TransformPoint(new Vector3(Mathf.Lerp(r.xMin, r.xMax, p), r.center.y));
            float x = root != null ? root.transform.InverseTransformPoint(at).x : 0;
            var clip = UnityEngine.Rect.MinMaxRect(-20000, -20000, x, 20000);
            foreach (var g in Drawn)
            {
                g.SetClipRect(clip, on && root != null && p < 1);
                g.SetClipSoftness(on && p < 1 ? new Vector2(EdgeSoft, 0) : Vector2.zero);
            }
            if (legendGroup != null) legendGroup.alpha = on ? Mathf.Clamp01((t - DrawSeconds) / LegendSeconds) : 1;
            if (revealEdge == null) return;
            bool edgeOn = on && p < 1;
            if (revealEdge.gameObject.activeSelf != edgeOn) revealEdge.gameObject.SetActive(edgeOn);
            if (!edgeOn || root == null) return;
            var rt = revealEdge.rectTransform;
            rt.position = at;
            rt.rotation = root.transform.rotation; // pafta hafif dönük, kesme dik
            rt.sizeDelta = new Vector2(SiginakTheme.Active.NumberOf("plan.revealEdgePx", 18) * PlanRevealEdge.Tails, r.height + 2 * EdgeOver);
        }

        void OnDisable() => SetReveal(-1);

        void Layer(UILineGraphic g, List<List<Vector2>> paths, string key)
        {
            g.color = SiginakTheme.Active.ColorOf(key);
            g.gameObject.SetActive(paths.Count > 0);
            g.SetPathsTopLeft(paths, Vector2.zero);
        }

        // Damga: OperationSlip'teki kalıp (renk + kenar deseni token'dan; Rev6 3.11: planStamp CP 700 28, space.planSheet.stampDeg
        // dönük; kenar 2 px, iç pay 8/4 px)
        void Stamp(SiginakTheme t, string word)
        {
            const string key = "stamp.noPlan";
            var c = t.ColorOf(key);
            bool dashed = t.Text(key + ".edge") == "dashed";
            stampFrame.sprite = dashed ? frameDashed : frameSolid;
            stampFrame.type = dashed ? Image.Type.Tiled : Image.Type.Sliced;
            stampFrame.fillCenter = !dashed;
            stampFrame.color = c;
            stampWord.color = c;
            stampWord.text = word;
            t.ApplyType(stampWord, "planStamp");
            if (unknownFrame == null)
            {
                stampWord.textWrappingMode = TextWrappingModes.NoWrap;
                stamp.sizeDelta = stampWord.GetPreferredValues(word) + new Vector2(16, 8);
            }
            else
            {
                // Ek 4 · E3 4e (tasarım K23): iç pay space.planSheet.stampPad, kutu en çok space.planSheet.stampMaxPx (TR iki satır, EN tek),
                // sola dayalı; iç çerçevenin ortasında
                var pad = new Vector2(t.NumberOf("space.planSheet.stampPad[0]", 20), t.NumberOf("space.planSheet.stampPad[1]", 16));
                float max = t.NumberOf("space.planSheet.stampMaxPx", 187);
                var one = stampWord.GetPreferredValues(word);
                bool wrap = one.x + 2 * pad.x > max;
                stampWord.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
                stampWord.alignment = TextAlignmentOptions.Left;
                var size = wrap ? stampWord.GetPreferredValues(word, max - 2 * pad.x, 0) : one;
                if (wrap) size.x = Mathf.Min(size.x, max - 2 * pad.x);
                stamp.sizeDelta = size + 2 * pad;
                var frame = (RectTransform)unknownFrame.transform;
                stamp.anchoredPosition = (Vector2)stamp.parent.InverseTransformPoint(frame.TransformPoint(frame.rect.center)) - stamp.parent.GetComponent<RectTransform>().rect.center;
            }
            stamp.localRotation = Quaternion.Euler(0, 0, t.NumberOf("space.planSheet.stampDeg", 8));
        }
    }
}
