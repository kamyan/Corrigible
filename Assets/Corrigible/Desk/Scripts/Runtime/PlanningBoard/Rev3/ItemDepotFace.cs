using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Depodaki eşyanın kit kartı (<c>ItemCard.prefab</c>'ın <c>Depo yüzü</c> çocuğu; Ek 5 · Ek5-F8, kaynak/three/k4v8.js): krem kâğıt, eşyanın adı ve
    /// yığının sayısı ("×n", yalnız yığının üst kartında). Kayıt 28'den beri kart kişinin altındaki kit kâğıdının boyunda (200 × 26 px): ad solda, sayı
    /// sağda; çok türde kart ızgarada daralır (<see cref="BoardLayout.DepotStack"/>; Ek5-S132). Alçak kartta ad tek satırdır ve sığana dek küçülür. Ölçüler token <c>board.k4v8.type.depotName</c>, <c>depotCount</c> ve <c>depot.grid</c>. Kâğıt ışık haritalı (<see cref="BoardPaper"/>),
    /// yazılar <see cref="BoardInk"/>'in izleme kipinde. Veri anlık görüntüden gelir (çevrilmiş); yüz <c>Loc</c> çağırmaz.
    /// </summary>
    public sealed class ItemDepotFace : MonoBehaviour
    {
        [SerializeField] TMP_Text nameText, countText;
        [Tooltip("Birim kâğıt; ölçeği kartın boyu.")]
        [SerializeField] Transform paper;
        [SerializeField] MeshFilter shadow;
        [Tooltip("Gölge mesh'leri kartın boyuna göre (BoardLayout.DepotShape): 0 kit kâğıdı boyu, sonra ızgaranın satırları.")]
        [SerializeField] Mesh[] shadows = new Mesh[4];

        const string Name = "board.k4v8.type.depotName.", Grid = "board.k4v8.depot.grid.";
        string shownName = "", shownCount = "";
        int stacks;

        public TMP_Text NameText => nameText;
        public TMP_Text CountText => countText;
        public Transform Paper => paper;
        public MeshFilter Shadow => shadow;
        /// <summary>Kartın pano mm boyu (depodaki dolu yığın sayısına göre).</summary>
        public Vector2 SizeMm => BoardLayout.DepotStack(0, Mathf.Max(1, stacks)).size;

        /// <summary>Kartın adını bağlar; aynıysa yazmaz.</summary>
        public void Bind(ItemCardData d)
        {
            if (d != null) Show(d.Name, shownCount, Mathf.Max(1, stacks));
        }

        /// <summary>Kartı <paramref name="filled"/> dolu yığınlı depoya göre boylar ve yığının sayısını yazar ("×n"; boş gizler).</summary>
        public void Fit(int filled, string count) => Show(shownName, count, filled);

        void Show(string name, string count, int filled)
        {
            name ??= "";
            count ??= "";
            if (shownName == name && shownCount == count && stacks == filled) return;
            shownName = name;
            shownCount = count;
            stacks = filled;
            var size = SizeMm / 1000f;
            if (paper != null) paper.localScale = new Vector3(size.x, size.y, 1);
            if (shadow != null && shadows.Length > 0)
            {
                var mesh = shadows[Mathf.Clamp(BoardLayout.DepotShape(filled), 0, shadows.Length - 1)];
                if (shadow.sharedMesh != mesh) shadow.sharedMesh = mesh;
            }
            if (nameText == null || countText == null) return;
            PlaceCell(size);
        }

        /// <summary>Alçak kart: ad solda (iki satırlık yer yoksa küçülür), sayı sağda.</summary>
        void PlaceCell(Vector2 size)
        {
            float m = PersonCardLayout.Metre, w = size.x / m, h = size.y / m, drop = Num(Grid + "drop", 0.32f);
            bool low = h < Num("board.k4v8.depot.wrapMinHeight", 31);
            float pad = Num(Grid + "pad", 6), countEm = Num(Grid + (low ? "lowCountEm" : "countEm"), 22), em = Num(Name + "em", 15);
            float room = w - 2 * pad - Width(shownCount, countEm) - Num(Grid + "space", 4), wide = Width(shownName, em), line = 0;
            if (wide > room)
            {
                if (low) em *= room / wide;
                else line = Num(Grid + "line", 16);
            }
            Put(nameText, size, shownName, TextAlignmentOptions.BaselineLeft, pad, room, h / 2 + drop * em - line / 2, em, line);
            Put(countText, size, shownCount, TextAlignmentOptions.BaselineRight, pad, w - 2 * pad, h / 2 + drop * countEm, countEm, 0);
        }

        static float Num(string token, float fallback) => BoardViewUtil.Num(token, fallback);
        float Width(string text, float em) => OrderSlotPaper.Advance(text, nameText.font) * em;

        /// <summary>Yazıyı kartın sol üstünden px'le yerleştirir (<paramref name="line"/> &gt; 0: iki satır, satır aralığı). Yazının yatay dayanağı sol.</summary>
        static void Put(TMP_Text t, Vector2 size, string text, TextAlignmentOptions align, float left, float width, float baseline, float em, float line)
        {
            float m = PersonCardLayout.Metre;
            var face = t.font.faceInfo;
            t.fontSize = PersonCardLayout.FontSize(em);
            t.alignment = align;
            t.textWrappingMode = line > 0 ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.lineSpacing = line > 0 ? (line / em - face.lineHeight / face.pointSize) * 100f : 0;
            t.text = text;
            var r = t.rectTransform;
            r.sizeDelta = new Vector2(width + 0.5f, 2 * (em + line)) * m;   // yarım px pay: tam sığan satır yuvarlamada sarmasın
            r.anchoredPosition3D = new Vector3(left * m - size.x / 2, size.y / 2 - baseline * m, r.localPosition.z);
        }
    }
}
