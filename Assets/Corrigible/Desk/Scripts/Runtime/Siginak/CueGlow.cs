using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Kâğıttaki asıl düğmenin işareti (ilk saatler planı, aşama 1): düğmenin dolgusunun üstünde, yazının altında duran görüntü. Dinlenirken
    /// alfası 0'dır (düğme tasarımdaki gibi); işaret düğmedeyken <c>deskCue.color</c> renginde nabızla belirir, <see cref="Nudge"/> yüzü
    /// yatay titretir. Panoda aynı bileşen dolgu yerine bir çerçeve yakar (kartların üstünü örtmesin). SonSalter_IlkSaatler PROMPT §2–§4: çevresindeki
    /// çerçeve ve hale <see cref="CueBox"/>'ta, baskının satırı ve EMRİ İLET <see cref="SteelPartGraphic"/>'te çizilir; burada yalnız düzeyleri.
    /// </summary>
    [DefaultExecutionOrder(100)] // fişler düğme yüzünün yüksekliğini Update ve LateUpdate'te yazar; titreme onlardan sonra, yalnız x'e
    public sealed class CueGlow : MonoBehaviour
    {
        [SerializeField] Image glow;
        [Tooltip("Çevresindeki çerçeve ve hale (fişin düğmesi, panonun yuvası); boş olabilir.")]
        [SerializeField] CueBox box;
        [Tooltip("Titreyen parça (düğmenin yüzü); boşsa titremez.")]
        [SerializeField] RectTransform face;
        [Tooltip("Dolgu değil çerçeve (panodaki işler): deskCue.frameColor, tam alfa.")]
        [SerializeField] bool frame;
        [Tooltip("Baskının satırı ya da EMRİ İLET (aşama 2): biçimi ve rengi parçada (CueRow, CueEnd), burada yalnız alfa.")]
        [SerializeField] SteelPartGraphic steel;

        float level, nudgeAt = -1, restX;

        public float Level => level;
        public Image Glow => glow;
        public CueBox Box => box;
        public SteelPartGraphic Steel => steel;

        public void Configure(Image image, RectTransform shake) { glow = image; face = shake; }

        void OnDisable()
        {
            EndNudge();
            SetLevel(0);
        }

        public void SetLevel(float value)
        {
            if (glow == null && box == null && steel == null || Mathf.Approximately(level, value)) return;
            bool rises = level <= 0;
            level = value;
            if (steel != null) { steel.color = new Color(1, 1, 1, value); return; }
            var t = SiginakTheme.Active;
            if (box != null)
            {
                string at = frame ? "deskCue.board" : "deskCue.button";
                if (rises && t != null) box.ShapePx(t.NumberOf(at + "FramePx", 4), t.NumberOf(at + "HaloPx", 13));
                box.SetLevel(value);
            }
            if (glow == null || t == null) return;
            var c = t.ColorOf(frame ? "deskCue.frameColor" : "deskCue.color");
            c.a = frame ? Mathf.Sqrt(value) /* ince çerçeve aydınlık kâğıtta nabzın ortasında da seçilsin */ : value * t.NumberOf("deskCue.buttonAlpha", 0.4f);
            glow.color = c;
        }

        public void Nudge()
        {
            if (face == null || !isActiveAndEnabled) return;
            if (nudgeAt < 0) restX = face.anchoredPosition.x;
            nudgeAt = Time.unscaledTime;
        }

        void EndNudge()
        {
            if (nudgeAt < 0) return;
            nudgeAt = -1;
            if (face != null) SetX(restX);
        }

        void SetX(float x) => face.anchoredPosition = new Vector2(x, face.anchoredPosition.y);

        void LateUpdate()
        {
            if (nudgeAt < 0) return;
            float w = CueShake.Wave(Time.unscaledTime - nudgeAt, out bool done);
            if (done) { EndNudge(); return; }
            SetX(restX + w * SiginakTheme.Active.NumberOf("deskCue.buttonShakePx", 3));
        }
    }
}
