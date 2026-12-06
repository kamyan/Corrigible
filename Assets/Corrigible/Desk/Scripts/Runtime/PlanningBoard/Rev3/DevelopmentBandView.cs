using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// KARAKTER GELİŞTİRME bandı (Rev6 S25, K4; <c>Planning board/Gelişim</c>): pirinç bandın sağındaki dinamik ipucu ("kişiyi sürükle ·
    /// 3 kapanış sonra kalıcı +1") ve iki yuva (<see cref="DevelopmentSlotView"/>: [0] HAREKET, [1] CAN). <see cref="BoardView3D"/>
    /// her çizimde <see cref="Render"/>'ı çağırır. Saf sunum.
    /// </summary>
    public sealed class DevelopmentBandView : MonoBehaviour
    {
        [Tooltip("Bandın sağındaki ipucu satırı (dinamik; denge değerinden).")]
        [SerializeField] TMP_Text hint;
        [Tooltip("[0] HAREKET (gelisim_har), [1] CAN (gelisim_can).")]
        [SerializeField] DevelopmentSlotView[] slots = new DevelopmentSlotView[2];

        public TMP_Text Hint => hint;
        public DevelopmentSlotView[] Slots => slots;

        public void Render(BoardSnapshot s)
        {
            BoardViewUtil.SetText(hint, s?.DevelopHint);
            if (slots == null) return;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                var d = s != null && i < s.Development.Length ? s.Development[i] : null;
                slots[i].Bind(d);
            }
        }
    }
}
