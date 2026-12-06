using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Son raporunun işgal ızgarası (Ek 4 · E3 adım 6; tasarım FIN, PROMPT §5.11): satır başına bölge, sütun başına vardiya. Özgür hücre
    /// dolu mavi; işgal hücresi açık pembe zemin üstünde 45° ("/") kırmızı tarama. Aynı ağ sağ sütunun küçük karelerini de çizer
    /// (<see cref="Swatch"/>: lejantın taramalı ve mavi karesi, FİNAL · MARS'ın kanat kareleri, alınmayan kanadın boş çerçevesi).
    /// <para>Ölçüler kâğıt-yerel px'tir (kâğıdın sol üstü köken, y aşağı); grafik kâğıdın sol üstüne dayalı ve kâğıt boyundadır
    /// (pivot sol üst). Değerleri görünüm temadan yazar (<c>papers.fin.grid</c>); buradaki varsayılanlar tasarımın ölçüsü.</para>
    /// <para>Tarama çalışırken üretilen küçük döşeme dokusuyla çizilir (adım × adım texel, kenarları alt örneklemeyle yumuşatılmış; tekrarlı):
    /// dönük kâğıtta da çizgiler basamaklanmaz. Dolu hücreler aynı dokunun tam kapalı texelini örnekler (tek çizim çağrısı).</para>
    /// <para><see cref="Drawn"/> sütunların soldan ne kadarının açıldığı (0 → 1; açılışta görünüm sürer). Özel shader yok.</para>
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class OccupationGrid : MaskableGraphic
    {
        /// <summary>Küçük kare: lejantın işgal (taramalı) ve özgür (mavi) karesi, kanat karesi (dolu) ya da alınmayan kanat (boş çerçeve).</summary>
        public enum SwatchKind { Occupied, Free, Wing, WingOpen }

        /// <summary>Kâğıt-yerel dikdörtgen (sol üst, y aşağı) ve türü.</summary>
        public struct Swatch
        {
            public Rect Rect;
            public SwatchKind Kind;
            public Swatch(Rect rect, SwatchKind kind) { Rect = rect; Kind = kind; }
        }

        float x0 = 161, y0 = 217, colStep = 15, cellW = 12, rowStep = 20, cellH = 14, frameWidth = 1.5f;
        float hatchWidth = 1.5f, hatchPitch = 7;
        Color free = new Color32(0x3C, 0x5E, 0x8E, 0xFF), occupied = new Color32(0xFF, 0xE5, 0xDA, 0xFF), hatch = new Color32(0x92, 0x69, 0x63, 0xFF);
        Color legendFree = new Color32(0x1A, 0x46, 0x8D, 0xFF), wing = new Color32(0x2B, 0x4F, 0x8E, 0xFF), wingFrame = new Color32(0x67, 0x5F, 0x50, 0xFF);
        readonly List<bool[]> rows = new List<bool[]>();
        readonly List<Swatch> swatches = new List<Swatch>();
        int columns;
        float drawn = 1;
        Texture2D hatchTexture;
        int hatchKey = -1;

        /// <summary>Sütun sayısı (n).</summary>
        public int Columns => columns;
        /// <summary>Sütun adımı (n ≤ <c>maxWidth</c>/adımda 15; fazlasında genişlik/n).</summary>
        public float ColumnStep => colStep;
        public float CellWidth => cellW;

        /// <summary>Açılan kısım (0 → 1, soldan sütun sütun).</summary>
        public float Drawn
        {
            get => drawn;
            set { value = Mathf.Clamp01(value); if (Mathf.Approximately(drawn, value)) return; int before = VisibleColumns; drawn = value; if (VisibleColumns != before) SetVerticesDirty(); }
        }

        /// <summary>Görünen sütun sayısı.</summary>
        public int VisibleColumns => drawn >= 1 ? columns : Mathf.Clamp(Mathf.CeilToInt(drawn * columns), 0, columns);

        /// <summary>Yerleşim (kâğıt-yerel px): ilk hücrenin sol üstü, sütun adımı ve hücre genişliği, satır adımı ve hücre yüksekliği.</summary>
        public void SetLayout(float firstX, float firstY, float columnStep, float cellWidth, float rowPitch, float cellHeight, float swatchFrame)
        {
            x0 = firstX; y0 = firstY; colStep = columnStep; cellW = cellWidth; rowStep = rowPitch; cellH = cellHeight; frameWidth = swatchFrame;
            SetVerticesDirty();
        }

        public void SetColors(Color freeCell, Color occupiedFill, Color hatchLine, Color legendFreeSwatch, Color wingSwatch, Color wingOpenFrame)
        {
            free = freeCell; occupied = occupiedFill; hatch = hatchLine; legendFree = legendFreeSwatch; wing = wingSwatch; wingFrame = wingOpenFrame;
            SetVerticesDirty();
        }

        /// <summary>Taramanın çizgi kalınlığı ve yatay adımı (px; adım tam sayıya yuvarlanır, doku döşemesi).</summary>
        public void SetHatch(float width, float pitch)
        {
            hatchWidth = Mathf.Max(0.25f, width); hatchPitch = Mathf.Max(2, Mathf.Round(pitch));
            SetMaterialDirty(); SetVerticesDirty();
        }

        /// <summary>Satırlar (yukarıdan aşağı) ve sütun sayısı; <c>rows[r][k]</c> k + 1. vardiyanın sonunda bölge özgür mü.</summary>
        public void SetCells(IReadOnlyList<bool[]> cells, int columnCount)
        {
            rows.Clear();
            if (cells != null) rows.AddRange(cells);
            columns = Mathf.Max(0, columnCount);
            SetVerticesDirty();
        }

        public void SetSwatches(IReadOnlyList<Swatch> list)
        {
            swatches.Clear();
            if (list != null) swatches.AddRange(list);
            SetVerticesDirty();
        }

        /// <summary>Hücrenin kâğıt-yerel dikdörtgeni (satır ve sütun 0 tabanlı).</summary>
        public Rect Cell(int row, int column) => new Rect(x0 + column * colStep, y0 + row * rowStep, cellW, cellH);

        /// <summary>k. vardiyanın (1 tabanlı) sütun ortası (kâğıt-yerel x).</summary>
        public float ColumnCenter(int shift) => x0 + (shift - 1) * colStep + cellW / 2;

        public override Texture mainTexture => Hatch();

        protected override void OnDestroy()
        {
            if (hatchTexture != null) { if (Application.isPlaying) Destroy(hatchTexture); else DestroyImmediate(hatchTexture); hatchTexture = null; }
            base.OnDestroy();
        }

        /// <summary>
        /// Tarama dokusu: adım × adım texel; texel'in "/" şeridiyle kapsanma oranı (8 × 8 alt örnek) alfada. Şeridin ekseni texel (0, 0)'ın
        /// ortasından geçer ve texel tamamen kapalıdır: dolu hücreler o texeli örnekler.
        /// </summary>
        Texture2D Hatch()
        {
            int p = Mathf.RoundToInt(hatchPitch);
            int key = p * 1000 + Mathf.RoundToInt(hatchWidth * 100);
            if (hatchTexture != null && hatchKey == key) return hatchTexture;
            if (hatchTexture == null)
                hatchTexture = new Texture2D(p, p, TextureFormat.RGBA32, false) { name = "OccupationGrid hatch", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            else hatchTexture.Reinitialize(p, p);
            var px = new Color32[p * p];
            const int S = 8;
            float half = hatchWidth / 2 * Mathf.Sqrt(2);   // yatay mesafede yarım kalınlık (45°)
            for (int j = 0; j < p; j++)
                for (int i = 0; i < p; i++)
                {
                    int hit = 0;
                    for (int sy = 0; sy < S; sy++)
                        for (int sx = 0; sx < S; sx++)
                        {
                            float u = i + (sx + 0.5f) / S, v = j + (sy + 0.5f) / S;
                            float d = Mathf.Repeat(u - v + p / 2f, p) - p / 2f;
                            if (Mathf.Abs(d) <= half) hit++;
                        }
                    px[j * p + i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * hit / (S * S)));
                }
            px[0] = new Color32(255, 255, 255, 255);
            hatchTexture.SetPixels32(px);
            hatchTexture.Apply(false, false);
            hatchKey = key;
            return hatchTexture;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            float p = Mathf.Max(2, Mathf.Round(hatchPitch));
            var solid = new Vector2(0.5f / p, 0.5f / p);
            int visible = VisibleColumns;
            for (int row = 0; row < rows.Count; row++)
            {
                var cells = rows[row];
                for (int k = 0; k < visible && k < cells.Length; k++)
                {
                    var c = Cell(row, k);
                    if (cells[k]) Quad(vh, r, c, free, solid, false);
                    else { Quad(vh, r, c, occupied, solid, false); Quad(vh, r, c, hatch, Vector2.zero, true); }
                }
            }
            foreach (var s in swatches)
            {
                switch (s.Kind)
                {
                    case SwatchKind.Occupied: Quad(vh, r, s.Rect, occupied, solid, false); Quad(vh, r, s.Rect, hatch, Vector2.zero, true); break;
                    case SwatchKind.Free: Quad(vh, r, s.Rect, legendFree, solid, false); break;
                    case SwatchKind.Wing: Quad(vh, r, s.Rect, wing, solid, false); break;
                    default:
                    {
                        var q = s.Rect; float f = frameWidth;
                        Quad(vh, r, new Rect(q.xMin, q.yMin, q.width, f), wingFrame, solid, false);
                        Quad(vh, r, new Rect(q.xMin, q.yMax - f, q.width, f), wingFrame, solid, false);
                        Quad(vh, r, new Rect(q.xMin, q.yMin + f, f, q.height - 2 * f), wingFrame, solid, false);
                        Quad(vh, r, new Rect(q.xMax - f, q.yMin + f, f, q.height - 2 * f), wingFrame, solid, false);
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Kâğıt-yerel dikdörtgeni (y aşağı) grafiğin yerel uzayına (y yukarı) kenarı yumuşatılmış dörtgen olarak ekler: iç dörtgen tam renk,
        /// çevresinde kenarın iki yanına yarımşar px'lik saydamlaşan halka (köşe yamuklarıyla). Kâğıt −0,20° dönük; sert kenarlı hücreler
        /// ekran pikseline oturunca satır boyunca bir yerde bir px basamaklanıyordu (tasarımda kenarlar yumuşak).
        /// </summary>
        void Quad(VertexHelper vh, Rect area, Rect q, Color col, Vector2 uv, bool hatched)
        {
            col *= color;
            var clear = col; clear.a = 0;
            float f = Mathf.Min(0.5f, q.width / 2, q.height / 2);
            float p = Mathf.Max(2, Mathf.Round(hatchPitch));
            Vector2 Uv(float x, float y) => hatched ? new Vector2(x / p, y / p) : uv;
            void Add(float x, float y, Color c) => vh.AddVert(new Vector3(area.xMin + x, area.yMax - y), c, Uv(area.xMin + x, area.yMax - y));
            int i = vh.currentVertCount;
            // iç: 0 sol üst, 1 sağ üst, 2 sağ alt, 3 sol alt; dış: 4…7 aynı sırayla
            Add(q.xMin + f, q.yMin + f, col); Add(q.xMax - f, q.yMin + f, col); Add(q.xMax - f, q.yMax - f, col); Add(q.xMin + f, q.yMax - f, col);
            Add(q.xMin - f, q.yMin - f, clear); Add(q.xMax + f, q.yMin - f, clear); Add(q.xMax + f, q.yMax + f, clear); Add(q.xMin - f, q.yMax + f, clear);
            vh.AddTriangle(i, i + 1, i + 2); vh.AddTriangle(i, i + 2, i + 3);
            vh.AddTriangle(i + 4, i + 5, i + 1); vh.AddTriangle(i + 4, i + 1, i);
            vh.AddTriangle(i + 1, i + 5, i + 6); vh.AddTriangle(i + 1, i + 6, i + 2);
            vh.AddTriangle(i + 3, i + 2, i + 6); vh.AddTriangle(i + 3, i + 6, i + 7);
            vh.AddTriangle(i + 4, i, i + 3); vh.AddTriangle(i + 4, i + 3, i + 7);
        }
    }
}
