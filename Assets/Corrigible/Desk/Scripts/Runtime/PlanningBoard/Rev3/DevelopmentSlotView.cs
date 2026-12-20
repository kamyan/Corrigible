using System;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// KARAKTER GELİŞTİRME'nin bir kâğıdı (Ek 5 · Ek5-F9; kaynak/three/k4v8.js): başlık ve solda yuva. Dolu yuvada kişinin fişini
    /// <see cref="BoardView3D"/> koyar (<see cref="BoardLayout.CardCentre"/>); sağında değer önce → sonra, kapanış sayacının kutuları ve el notu.
    /// Boş yuvada kesik kutu ve "kişi sürükle"; değer ve not yazılmaz, kutular yukarı çıkar. Kökü kâğıdın sol üst köşesi; ölçüler token
    /// <c>board.k4v8.px.develop</c> ve <c>type.develop*</c>. Saf sunum: yalnız <see cref="DevelopmentData"/>'yı çizer.
    /// </summary>
    public sealed class DevelopmentSlotView : MonoBehaviour
    {
        [Tooltip("Core görevi: gelisim_har ya da gelisim_can (sahnede).")]
        [SerializeField] string job;
        [SerializeField] TMP_Text title, valueFrom, valueTo, note, emptyHint;
        [Tooltip("Değerler arasındaki ok; yeri önceki değerin eniyle değişir.")]
        [SerializeField] Transform arrow;
        [Tooltip("Boş yuvanın kesik kutusu.")]
        [SerializeField] GameObject emptyPlace;
        [Tooltip("Kapanış sayacının kutuları, soldan sağa.")]
        [SerializeField] MeshFilter[] boxes = new MeshFilter[3];
        [SerializeField] Mesh boxEmpty, boxFull;

        const string Px = "board.k4v8.px.develop.";

        public string Job => job;
        public TMP_Text Title => title;
        public TMP_Text ValueFrom => valueFrom;
        public TMP_Text ValueTo => valueTo;
        public TMP_Text Note => note;
        public TMP_Text EmptyHint => emptyHint;
        public Transform Arrow => arrow;
        public GameObject EmptyPlace => emptyPlace;
        public MeshFilter[] Boxes => boxes;
        /// <summary>Dolu sayaç kutusu sayısı (testler okur).</summary>
        public int FilledBoxes => Array.FindAll(boxes, b => b != null && b.gameObject.activeSelf && b.sharedMesh == boxFull).Length;

        /// <summary>Kâğıdı yazar; <paramref name="d"/> null ise boş yuva, yazısız ve kutusuz.</summary>
        public void Bind(DevelopmentData d)
        {
            bool filled = d != null && !string.IsNullOrEmpty(d.PersonId);
            BoardViewUtil.SetText(title, d?.Title);
            BoardViewUtil.SetText(valueFrom, filled ? d.ValueFrom : "");
            BoardViewUtil.SetText(valueTo, filled ? d.ValueTo : "");
            BoardViewUtil.SetText(note, filled ? d.Note : "");
            BoardViewUtil.SetText(emptyHint, filled ? "" : d?.EmptyHint);
            Show(emptyPlace, !filled);
            if (arrow != null) Show(arrow.gameObject, filled);
            if (filled) PlaceGain(d.ValueFrom);

            // Kapanış sayısı kutudan çoksa yalnız kutular kadarı görünür
            int shown = d == null ? 0 : Mathf.Clamp(d.Need, 0, boxes.Length), done = d == null ? 0 : Mathf.Clamp(d.Done, 0, shown);
            float x = N("box[0]", 244), y = filled ? N("box[1]", 110) : N("boxYEmpty", 92), step = N("boxStep", 30);
            for (int i = 0; i < boxes.Length; i++)
            {
                if (boxes[i] == null) continue;
                Show(boxes[i].gameObject, i < shown);
                var mesh = i < done ? boxFull : boxEmpty;
                if (boxes[i].sharedMesh != mesh) boxes[i].sharedMesh = mesh;
                Put(boxes[i].transform, x + i * step, y);
            }
        }

        /// <summary>Ok ve sonraki değer önceki değerin bittiği yerden (tasarımda aynı satırın devamı).</summary>
        void PlaceGain(string from)
        {
            if (valueFrom == null || valueTo == null || arrow == null) return;
            float x = N("valueX", 244) + OrderSlotPaper.Advance(from, valueFrom.font) * BoardViewUtil.Num("board.k4v8.type.developValue.em", 24) + N("arrowGap", 34);
            float y = N("valueY", 92);
            Put(arrow, x, y);
            Put(valueTo.transform, x + N("gainStep", 33.2f), y);
        }

        static float N(string key, float fallback) => BoardViewUtil.Num(Px + key, fallback);

        /// <summary>Kâğıdın sol üst köşesinden px; derinlik sahnedeki.</summary>
        static void Put(Transform t, float x, float y)
        {
            var at = new Vector3(x * PersonCardLayout.Metre, -y * PersonCardLayout.Metre, t.localPosition.z);
            if ((t.localPosition - at).sqrMagnitude < 1e-12f) return;
            if (t is RectTransform r) r.anchoredPosition3D = at;
            else t.localPosition = at;
        }

        static void Show(GameObject o, bool on)
        {
            if (o != null && o.activeSelf != on) o.SetActive(on);
        }
    }
}
