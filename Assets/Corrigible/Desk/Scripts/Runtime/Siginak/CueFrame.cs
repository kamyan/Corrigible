using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Panonun gezen çerçevesi (ilk saatler planı, aşama 4; SonSalter_IlkSaatler PROMPT §4): zırh yuvası, tarif, malzeme, Gözetim cebi ve Gelişim
    /// yuvası için tek nesne. Kendi dünya tuvali vardır (1 birim = 1 mm); <see cref="Place"/> onu hedefin önüne taşır, içindeki <see cref="CueBox"/>
    /// yuvayı doldurur, çevresine kenarı ve haleyi çizer. Dinlenirken görünmez. Yeri hep koddan gelir: hedeflerin çoğu her çizimde yeniden dizilen
    /// kartlardır.
    /// </summary>
    public sealed class CueFrame : MonoBehaviour
    {
        [SerializeField] CueGlow glow;
        [Tooltip("Çerçevenin ölçüsü (mm); tuvalin kendi dikdörtgeni.")]
        [SerializeField] RectTransform area;
        [SerializeField] Canvas canvas;

        public CueGlow Glow => glow;
        public float Level => glow != null ? glow.Level : 0;

        /// <param name="mmPerPx">Hedefin uzaklığında bir ekran pikseli (1080p): kenar ve hale her bakışta aynı kalınlıkta.</param>
        /// <param name="overPaper">Dolgunun altında yazı var (<see cref="CueBox.OverPaper"/>).</param>
        /// <param name="order">Tuvalin sırası: çerçeve üstünde durduğu karttan sonra çizilir.</param>
        public void Place(Vector3 centre, Quaternion rotation, Vector2 sizeMm, float fill, float framePx, float mmPerPx, int order, bool overPaper = false)
        {
            transform.SetPositionAndRotation(centre, rotation);
            if (canvas != null && canvas.sortingOrder != order) canvas.sortingOrder = order;
            if (area != null && area.sizeDelta != sizeMm) area.sizeDelta = sizeMm;
            var t = SiginakTheme.Active;
            if (t == null || glow == null || glow.Box == null) return;
            glow.Box.OverPaper(overPaper);
            glow.Box.Shape(fill, framePx * mmPerPx, t.NumberOf("deskCue.boardHaloPx", 13) * mmPerPx);
        }

        public void SetLevel(float level) { if (glow != null) glow.SetLevel(level); }

        /// <summary>Çerçeve kendisi titrer (boş yuvada kımıldayacak başka bir şey yok).</summary>
        public void Nudge() { if (glow != null) glow.Nudge(); }
    }
}
