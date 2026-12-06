using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Rev6 3.11: üç paftanın yeri (K23). HUD referans koordinatında (1080 yükseklik, sol alt orijin). Paftalar fişin karşı tarafında,
    /// alt köşeye yaslı: fiş solda ise sağ altta (dış kenar W − at.x), sağda ise sol altta. Sıra hep soldan sağa giriş, ara, hedef;
    /// 2/3 stagger kadar aşağıda. Yer düz diziliş için yetmezse (16:10, 4:3 ya da kadro raporu açıkken) paftalar yelpaze gibi biner
    /// (punto küçülmez); tek pafta bile sığmazsa Fits false (paftalar o sürece gizli). Saf yerleşim: MonoBehaviour değil, durum tutmaz.
    /// </summary>
    public static class FacilityPlanBandLayout
    {
        /// <summary>Girdi: pafta boyu, düz dizilişte aralık, 2/3'ün aşağı kayması, dış kenar ve alt pay, fişle (ya da raporla) yatay boşluk,
        /// üç paftanın dönüşü (Unity z derecesi).</summary>
        public struct Spec
        {
            public Vector2 Sheet;
            public float Gap, Stagger, Edge, Bottom, SlipGap;
            public float[] Tilt;
        }

        /// <summary>Çıktı: sığdı mı, yelpaze mi, bandın HUD'daki dikdörtgeni (dönük paftaların payıyla), üç paftanın merkezi ve dönüşü.</summary>
        public struct Result
        {
            public bool Fits, Fanned;
            public Rect Band;
            public Vector2[] Centers;
            public float[] Tilt;
        }

        /// <summary>Dönük paftanın sınır kutusu payı (px).</summary>
        public const float Slack = 4;

        /// <param name="hud">HUD'un boyu (referans px).</param>
        /// <param name="slip">Fişin HUD'daki eksenli sınır kutusu (sol alt orijin).</param>
        /// <param name="slipOnRight">Fiş sağda (paftalar sol altta).</param>
        /// <param name="report">Kadro raporu açıksa sınır kutusu; paftalar raporun yanından başlar.</param>
        public static Result Solve(Vector2 hud, Rect slip, bool slipOnRight, Rect? report, Spec s)
        {
            var r = new Result { Centers = new Vector2[3], Tilt = new float[3] };
            for (int i = 0; i < 3; i++) r.Tilt[i] = s.Tilt != null && i < s.Tilt.Length ? s.Tilt[i] : 0;
            float inner = slipOnRight
                ? Mathf.Min(slip.xMin, report?.xMin ?? float.MaxValue) - s.SlipGap
                : Mathf.Max(slip.xMax, report?.xMax ?? float.MinValue) + s.SlipGap;
            float outer = slipOnRight ? s.Edge : hud.x - s.Edge;
            float span = slipOnRight ? inner - outer : outer - inner;
            float w = s.Sheet.x, h = s.Sheet.y, natural = 3 * w + 2 * s.Gap;
            if (span < w) return r; // Fits false: tek pafta bile sığmıyor
            r.Fits = true;
            r.Fanned = span < natural;
            float step = r.Fanned ? (span - w) / 2 : w + s.Gap, used = w + 2 * step;
            float x0 = slipOnRight ? outer : outer - used;
            for (int i = 0; i < 3; i++)
                r.Centers[i] = new Vector2(x0 + w / 2 + i * step, s.Bottom + h / 2 - (i == 1 ? s.Stagger : 0));
            r.Band = Rect.MinMaxRect(x0 - Slack, s.Bottom - s.Stagger - Slack, x0 + used + Slack, s.Bottom + h + Slack);
            return r;
        }
    }
}
