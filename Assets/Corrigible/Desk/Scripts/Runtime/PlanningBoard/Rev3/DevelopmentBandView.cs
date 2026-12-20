using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// KARAKTER GELİŞTİRME'nin iki kâğıdı (Ek 5 · Ek5-F9; <c>Planning board/Gelişim</c>, <see cref="DevelopmentSlotView"/>: [0] HAREKET, [1] CAN).
    /// <see cref="BoardView3D"/> her çizimde <see cref="Render"/>'ı çağırır. Saf sunum.
    /// </summary>
    public sealed class DevelopmentBandView : MonoBehaviour
    {
        [Tooltip("[0] HAREKET (gelisim_har), [1] CAN (gelisim_can).")]
        [SerializeField] DevelopmentSlotView[] slots = new DevelopmentSlotView[2];

        public DevelopmentSlotView[] Slots => slots;

        public void Render(BoardSnapshot s)
        {
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != null) slots[i].Bind(s != null && i < s.Development.Length ? s.Development[i] : null);
        }
    }
}
