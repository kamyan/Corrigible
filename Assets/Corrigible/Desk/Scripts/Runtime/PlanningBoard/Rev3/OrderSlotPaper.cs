using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// İŞ EMRİ'nde dolu yuvanın kâğıdı (Ek 5 · Ek5-F6; kaynak/three/k4v8.js): krem kâğıt, hammaddenin adı ve sağ üstte yeşil tik. Hammadde fişinin yüzü
    /// (<see cref="ChipCardFace"/>) ve girdisi ödenmiş emrin yuvası (<see cref="OrderSlotView"/>) aynı kâğıttır. Kâğıdın kökü ortasıdır; eni yuvanın
    /// eni (üç girdiye kadar 104, dört girdide 78 px), adın puntosunu form verir (<see cref="NameEm"/>). Ölçüler token <c>board.k4v8.px.order</c> ve
    /// <c>type.orderSlot</c>.
    /// </summary>
    public sealed class OrderSlotPaper : MonoBehaviour
    {
        [Tooltip("Birim kâğıt; ölçeği kâğıdın boyu.")]
        [SerializeField] Transform paper;
        [SerializeField] MeshFilter shadow;
        [Tooltip("Gölge mesh'leri: geniş (üç girdiye kadar) ve dar (dört girdi) yuva.")]
        [SerializeField] Mesh[] shadows = new Mesh[2];
        [SerializeField] TMP_Text nameText;
        [Tooltip("Yeşil tik; mesh'inin kökü kâğıdın sağ üst köşesi.")]
        [SerializeField] Transform check;

        const string Type = "board.k4v8.type.orderSlot.";
        int shown;
        float shownEm;

        public TMP_Text NameText => nameText;
        public Transform Paper => paper;
        public Transform Check => check;
        public MeshFilter Shadow => shadow;

        /// <summary>Kâğıdı <paramref name="used"/> girdili formun yuvasına göre boylar ve adın puntosunu (px) yazar; aynıysa iş yapmaz.</summary>
        public void Fit(int used, float em)
        {
            if (shown == used && Mathf.Approximately(shownEm, em)) return;
            shown = used;
            shownEm = em;
            var size = BoardLayout.OrderSlot(0, used).size / 1000f;
            if (paper != null) paper.localScale = new Vector3(size.x, size.y, 1);
            var mesh = Pick(shadows, used);
            if (shadow != null && mesh != null && shadow.sharedMesh != mesh) shadow.sharedMesh = mesh;
            if (check != null) check.localPosition = new Vector3(size.x / 2, size.y / 2, check.localPosition.z);
            PlaceName(nameText, size, em);
        }

        /// <summary>Formun genişliğine göre mesh: [0] üç girdiye kadar, [1] dört girdi.</summary>
        public static Mesh Pick(Mesh[] wideNarrow, int used)
        {
            int i = used >= BoardLayout.OrderSlotCount ? 1 : 0;
            return wideNarrow != null && i < wideNarrow.Length ? wideNarrow[i] : null;
        }

        /// <summary>Yuvanın adı: ortada, taban yuvanın üst kenarından; yazının ebeveyninin kökü yuvanın ortası.</summary>
        public static void PlaceName(TMP_Text t, Vector2 size, float em)
        {
            if (t == null) return;
            float m = PersonCardLayout.Metre;
            t.fontSize = PersonCardLayout.FontSize(em);
            t.rectTransform.sizeDelta = new Vector2(size.x, 2 * em * m);
            t.rectTransform.anchoredPosition3D = new Vector3(0, size.y / 2 - BoardViewUtil.Num(Type + "baseline", 42) * m, t.transform.localPosition.z);
        }

        /// <summary>
        /// Formdaki hammadde adlarının ortak puntosu (px): tasarımın 18'i; dört girdide dar yuvaya sığmayan ad varsa hepsi birlikte küçülür (Ek5-S129).
        /// </summary>
        public static float NameEm(IEnumerable<string> names, int used, TMP_FontAsset font)
        {
            float em = BoardViewUtil.Num(Type + "em", 18);
            if (font == null) return em;
            float most = 0;
            foreach (string name in names) most = Mathf.Max(most, Advance(name, font));
            float room = BoardLayout.OrderSlot(0, used).width * BoardLayout.PxPerMm - 2 * BoardViewUtil.Num(Type + "pad", 3);
            return most * em > room ? room / most : em;
        }

        /// <summary>Yazının eni, em cinsinden (harflerin ilerlemeleri).</summary>
        internal static float Advance(string name, TMP_FontAsset font)
        {
            float sum = 0;
            foreach (char c in name ?? "")
                sum += font.characterLookupTable.TryGetValue(c, out var ch) ? ch.glyph.metrics.horizontalAdvance : font.faceInfo.pointSize * 0.6f;
            return sum / font.faceInfo.pointSize;
        }
    }
}
