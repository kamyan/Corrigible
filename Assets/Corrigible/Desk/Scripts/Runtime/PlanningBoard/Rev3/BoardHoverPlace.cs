using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Panodaki üzerine gelme etiketinin yeri (Ek5-F10). Kâğıtlar sık dizili: imlecin sol üstünde açılan etiket komşu kâğıtların yazısını kapatıyordu.
    /// Etiket kâğıdın yanında, hiçbir yazıyı örtmeyen en yakın yerde durur; öyle yer yoksa önce başka kâğıtların, sonra kendi kâğıdının yazısını en az
    /// örten yerde. Yer etiket açılırken bir kez aranır. Paylar ve adım token <c>board.k4v8.hover</c> (ekran px'i, 1920 × 1080).
    /// </summary>
    static class BoardHoverPlace
    {
        // Başka kâğıdın yazısı önce gelir: bir piksel bile kendi kâğıdının bütün yazısından ağır (kayıt 28'in sık kadro cebinde on kat yetmedi,
        // Walter'ın etiketi yandaki kişinin adına biniyordu); uzaklık yalnız eşitlikte seçer
        const float OtherWeight = 1000, DistanceWeight = 0.1f;

        static readonly List<TMP_Text> found = new List<TMP_Text>();
        static readonly List<(Rect rect, float weight)> near = new List<(Rect, float)>();

        /// <summary><paramref name="size"/> boyundaki etiketin sol alt köşesi (tuval birimi); kaynak panoda değilse null.</summary>
        public static Vector2? Find(Transform board, Camera cam, Canvas canvas, Component source, Vector2 size)
        {
            if (board == null || cam == null || canvas == null || source == null || !source.transform.IsChildOf(board)) return null;
            var hit = source is BoardCardView card ? card.Collider : source.GetComponentInChildren<Collider>();
            if (hit == null) return null;

            float scale = canvas.scaleFactor, gap = BoardViewUtil.Num("board.k4v8.hover.gap", 24), step = Mathf.Max(1, BoardViewUtil.Num("board.k4v8.hover.step", 8)),
                edge = BoardViewUtil.Num("board.k4v8.hover.edge", 8);
            var area = ((RectTransform)canvas.transform).rect.size;
            var paper = ScreenRect(cam, scale, hit.bounds, Matrix4x4.identity);
            var lo = Vector2.Max(Vector2.one * edge, paper.min - size - Vector2.one * gap);
            var hi = Vector2.Min(area - size - Vector2.one * edge, paper.max + Vector2.one * gap);

            near.Clear();
            var reach = Rect.MinMaxRect(lo.x, lo.y, hi.x + size.x, hi.y + size.y);
            board.GetComponentsInChildren(false, found);
            foreach (var t in found)
            {
                if (!t.enabled || string.IsNullOrEmpty(t.text) || (t.TryGetComponent(out MeshRenderer ink) && !ink.enabled)) continue;
                var bounds = t.textBounds;
                if (bounds.size.x <= 0 || bounds.size.x > 1e4f) continue;   // görünen harfi yok
                var rect = ScreenRect(cam, scale, bounds, t.transform.localToWorldMatrix);
                if (rect.Overlaps(reach)) near.Add((rect, t.transform.IsChildOf(source.transform) ? 1 : OtherWeight));
            }
            found.Clear();

            Vector2? best = null;
            float least = float.MaxValue;
            for (float y = lo.y; y <= hi.y; y += step)
                for (float x = lo.x; x <= hi.x; x += step)
                {
                    var at = new Vector2(x, y);
                    var off = at + size / 2 - paper.center;
                    float cost = DistanceWeight * (Mathf.Abs(off.x) + Mathf.Abs(off.y));
                    for (int i = 0; i < near.Count && cost < least; i++)
                    {
                        var r = near[i].rect;
                        float w = Mathf.Min(r.xMax, x + size.x) - Mathf.Max(r.xMin, x), h = Mathf.Min(r.yMax, y + size.y) - Mathf.Max(r.yMin, y);
                        if (w > 0 && h > 0) cost += near[i].weight * w * h;
                    }
                    if (cost >= least) continue;
                    least = cost;
                    best = at;
                }
            return best;
        }

        /// <summary>Kutunun ekrandaki dikdörtgeni (tuval birimi, y yukarı).</summary>
        static Rect ScreenRect(Camera cam, float scale, Bounds b, Matrix4x4 m)
        {
            Vector2 lo = Vector2.positiveInfinity, hi = Vector2.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector2 p = cam.WorldToScreenPoint(m.MultiplyPoint3x4(corner)) / scale;
                lo = Vector2.Min(lo, p);
                hi = Vector2.Max(hi, p);
            }
            return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
        }
    }
}
