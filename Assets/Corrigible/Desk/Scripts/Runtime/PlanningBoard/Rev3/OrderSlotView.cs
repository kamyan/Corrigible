using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// İŞ EMRİ formunun bir girdi yuvası (Ek 5 · Ek5-F6): kesik çerçeve (<see cref="Look"/>) ve içinde hammaddenin adı; girdisi ödenmiş emirde dolu
    /// kâğıt (<see cref="OrderSlotPaper"/>). Ayrılan birimin kâğıdı fişin kendisidir: yuva altında boş kalır. <see cref="WorkOrderView"/> çizer.
    /// </summary>
    public sealed class OrderSlotView : MonoBehaviour
    {
        /// <summary>Yuvanın görünüşü. Boş: depoda var, ayrılmamış; eksik: depoda serbesti yok; hedef: sürüklenen hammaddenin yuvası.</summary>
        public enum Look { Hidden, Empty, Missing, Target, Seated, Paid }

        [SerializeField] MeshFilter frame;
        [Tooltip("Çerçeve mesh'leri: geniş (üç girdiye kadar) ve dar (dört girdi) yuva.")]
        [SerializeField] Mesh[] empty = new Mesh[2], missing = new Mesh[2], target = new Mesh[2];
        [SerializeField] TMP_Text nameText;
        [SerializeField] OrderSlotPaper paper;

        public Look Shown { get; private set; }
        public MeshFilter Frame => frame;
        public TMP_Text NameText => nameText;
        public OrderSlotPaper Paper => paper;

        /// <summary>Yuvayı <paramref name="used"/> girdili formun <paramref name="index"/>. yerine koyar ve çizer. <paramref name="label"/> çevrilmiş ad.</summary>
        public void Show(Look look, int index, int used, string label, float em)
        {
            Shown = look;
            if (gameObject.activeSelf != (look != Look.Hidden)) gameObject.SetActive(look != Look.Hidden);
            if (look == Look.Hidden) return;
            var rect = BoardLayout.OrderSlot(index, used);
            var at = BoardLayout.MmToLocal(rect.center, transform.localPosition.z);
            if ((transform.localPosition - at).sqrMagnitude > 1e-12f) transform.localPosition = at;

            var mesh = OrderSlotPaper.Pick(look == Look.Missing ? missing : look == Look.Target ? target : empty, used);
            bool framed = look != Look.Seated && look != Look.Paid;
            if (frame != null)
            {
                if (frame.gameObject.activeSelf != framed) frame.gameObject.SetActive(framed);
                if (mesh != null && frame.sharedMesh != mesh) frame.sharedMesh = mesh;
            }
            if (nameText != null)
            {
                BoardViewUtil.SetText(nameText, framed ? label : "");
                var ink = BoardViewUtil.Col(look == Look.Missing ? "board.k4v8.colors.missing" : "board.k4v8.colors.ink", nameText.color);
                if (nameText.color != ink) nameText.color = ink;
                OrderSlotPaper.PlaceName(nameText, rect.size / 1000f, em);
            }
            if (paper == null) return;
            bool paid = look == Look.Paid;
            if (paper.gameObject.activeSelf != paid) paper.gameObject.SetActive(paid);
            if (!paid) return;
            paper.Fit(used, em);
            BoardViewUtil.SetText(paper.NameText, label);
        }
    }
}
