using System;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Menü kamerasının bir pozu (Rev6 Aşama 2): çapa, dikey görüş açısı ve dikey lens kaydırması. Kamera fizikseldir
    /// (sensör 36 × 20,25 mm, dikey sığdırma); kaydırma dikeyleri dik tutarak kadrajı yukarı alır (M0: tokens ›
    /// cameras.M0.lensShiftY). Değerler sahnede durur; tokenlar belgeler ve testler ikisini karşılaştırır. Ek 4 · E1 5f: pozun Rev6Son
    /// adı (<see cref="sonPose"/>); kamera poza giderken sürücüsünden o pozun değerlerini ister (<see cref="EntranceCamera.Go(MenuPose, float)"/>).
    /// </summary>
    [Serializable]
    public struct MenuPose
    {
        public Transform anchor;
        [Range(5, 100)] public float fieldOfView;
        [Range(-0.5f, 0.5f)] public float lensShiftY;
        [Tooltip("Rev6Son pozu (tokenlarda post.rev6Son.poses altında: M0, M1, M2, MS). Boş: geçiş son işlemi değiştirmez.")]
        public string sonPose;

        public MenuPose(Transform anchor, float fieldOfView, float lensShiftY = 0, string sonPose = null)
        {
            this.anchor = anchor;
            this.fieldOfView = fieldOfView;
            this.lensShiftY = lensShiftY;
            this.sonPose = sonPose;
        }

        public bool Valid => anchor != null && fieldOfView > 0;
    }
}
