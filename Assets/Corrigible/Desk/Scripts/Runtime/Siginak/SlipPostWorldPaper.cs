using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Masadaki devir fişinin son işlem sonrası kâğıdı (Ek 4 · E2 7. adım, K45; token <c>shiftClose.slip.postWorld</c>). Fişin yüz
    /// tuvali PostWorld katmanındadır (sayaç plakalarıyla aynı yol, K17): ton eşlemesiz çizildiği için kâğıt tasarımın parlaklığına
    /// (K1'de L* 87) çıkar; ışıklı gövde Neutral tavanında L* ≤ 83 kalırdı. Tuvalin ilk çocuğu düz renkli bir Image'dır (bu bileşenin
    /// nesnesi), yazılar onun üstünde. Kâğıt daktilodayken (<see cref="ShiftReceiptPaper.InPrinter"/>: basılırken ve dil pozunda)
    /// yalnız daktilodan çıkan kısmı boyar: alt kenarı çıkış çapasının (<c>SlipExit</c>) <see cref="belowExitMm"/> altında, gövdenin
    /// görünen ışıklı kısmının bittiği yerde (daktilonun içindeki gölgeli kâğıt eskisi gibi ışıklı gövdeden görünür). Daktilodan
    /// çıkınca (elde, uçarken, tepside) tam boydur. Yalnız görünüş; fişin durumunu ve tıklamayı değiştirmez.
    /// </summary>
    public sealed class SlipPostWorldPaper : MonoBehaviour
    {
        [SerializeField] ShiftReceiptPaper receipt;
        [Tooltip("Fişin yüz tuvali (sol üst pivot, tuval birimi = tasarım mm'si).")]
        [SerializeField] RectTransform face;
        [Tooltip("Kâğıt Image'ının RectTransform'u (tuvali kaplar; alt kenarı daktiloda kesilir).")]
        [SerializeField] RectTransform paper;
        [Tooltip("Daktilonun çıkış çapası (Teleprinter/Slip feed/SlipExit).")]
        [SerializeField] Transform exit;
        [Tooltip("Daktilodayken kâğıdın görünen alt kenarı çıkış çapasının bu kadar altında (tuval mm'si; token shiftClose.slip.postWorld.belowExitMm).")]
        [SerializeField] float belowExitMm = 30f;

        float laid = float.NaN;

        /// <summary>Kâğıdın alt kenarının tuvalin altından yüksekliği (tuval birimi; 0 = tam boy).</summary>
        public float BottomInset => paper != null ? paper.offsetMin.y : 0;

        public void Configure(ShiftReceiptPaper slip, RectTransform faceRoot, RectTransform paperRect, Transform exitAnchor, float belowExit)
        {
            receipt = slip; face = faceRoot; paper = paperRect; exit = exitAnchor; belowExitMm = belowExit;
            laid = float.NaN;
        }

        void OnEnable() => laid = float.NaN;

        void LateUpdate()
        {
            if (paper == null || face == null) return;
            float bottom = 0;
            if (receipt != null && exit != null && receipt.InPrinter)
            {
                float h = face.rect.height;
                // Tuvalin yerelinde y aşağı negatif (sol üst köken): kesim çizgisi çıkışın belowExitMm altı
                float cut = Mathf.Clamp(face.InverseTransformPoint(exit.position).y - belowExitMm, -h, 0);
                bottom = cut + h;
            }
            if (Mathf.Approximately(bottom, laid)) return;
            laid = bottom;
            paper.offsetMin = new Vector2(paper.offsetMin.x, bottom);
        }
    }
}
