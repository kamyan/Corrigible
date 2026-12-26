using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Ek5-I4a · kural hasarı kutusunun (−1, SOĞUK'ta +1) yeri: durumdan, olayın görünüşünden ve stilden kutunun çapası, kayması ve yanı.
    /// Ek5-I4b · kural etiketinin karesi (<see cref="TagTile"/>) ve itilmesi (<see cref="TagPush"/>), DÜŞER'in yeri (<see cref="Fall"/>).
    /// Saf: sahneye, imlece ve seçime bakmaz; ölçülerin hepsi stilden (<c>rules.damage</c>, <c>rules.label</c>), kodda ölçü yok.
    /// Oyuncunun turundaki tahmin ve makine evresindeki darbe aynı işlevi okur: kutu ikisinin arasında sıçramaz.
    /// Kural (tasarımın A1, A3, A4, A8, A11 ve A12 kutularından):
    /// 1. Yan: kuralın oku birimin karesinden çıkıyorsa okun ekrandaki yönünün karşısı, kareye giriyorsa geldiği yanın karşısı; kuralın
    ///    nesnesi (yanan varil, robot kol) komşu karedeyse <see cref="ObjectSide"/>; yoksa sol.
    /// 2. Sıra: zeminden ya da koldan gelen darbe gövde sırasında, patlama (<c>topRules</c>) künye sırasında (birimin tepesi).
    /// 3. Kayıp çarpan birimin (Yalpa, Hit) kutusu engelin karesinin üstünde; ekranda engelin tam üstündeki karede birim varsa altında.
    /// 4. Kutu birimin etiketini (görünen ya da darbeyle açılacak) kesiyorsa aynı sırada kendi yanındaki kenara itilir (<see cref="Push"/>).
    /// </summary>
    public static class RaidRulePlacement
    {
        /// <summary>Kutunun sırası: gövde, künye (birimin tepesi), çarptığı engelin üstü, altı.</summary>
        public enum Row { Body, Top, HitAbove, HitBelow }

        /// <summary>Kutunun yeri. <see cref="Lift"/>: çapanın birimin karesinden farkı (dünya; kutu birimiyle giderken aynı kalır);
        /// <see cref="Offset"/>: kutunun çapadan kayması (tasarımın d'si, 1080p px, y aşağı).</summary>
        public readonly struct Place
        {
            public readonly Row Row;
            public readonly bool Right;
            public readonly Vector3 Lift;
            public readonly Vector2 Offset;
            public Place(Row row, bool right, Vector3 lift, Vector2 offset) { Row = row; Right = right; Lift = lift; Offset = offset; }
        }

        /// <summary>Izgara yönü ekranda sağa mı gider (x doğuya, y güneye büyür; ikisi de ekranda sağa iner ya da çıkar).</summary>
        static bool GoesRight(int dx, int dy) => dx + dy > 0;
        /// <summary>Izgara yönü ekranda yukarı mı gider (doğu ve kuzey).</summary>
        static bool GoesUp(int dx, int dy) => dx - dy > 0;

        /// <summary>(<paramref name="x"/>, <paramref name="y"/>) karesindeki birimin kutusu. <paramref name="top"/>: birimin tepesi
        /// (<c>labels.ek5.anchors</c>, kare biriminde); <paramref name="unit"/>: birim (0: karede duran). Niyetle çekilip çarpacak birimde kare
        /// çarpacağı yerdir (<see cref="StrikeTile"/>).</summary>
        public static Place Box(Baskin.BState B, Baskin.HazardView hv, RaidRuleStyle rule, int x, int y, float top, int unit = 0)
        {
            var d = rule.Damage;
            if (unit == 0) unit = Baskin.UnitAt(B, x, y)?.Id ?? 0;
            var hit = HitLine(hv, unit, x, y);
            if (hit != null) return HitBox(B, hit, d);
            bool blast = Array.IndexOf(d.TopRules, rule.Key) >= 0;
            bool right = ArrowSide(hv, unit, x, y) ?? ObjectSide(B, hv, x, y, blast) ?? false;
            return new Place(blast ? Row.Top : Row.Body, right, Vector3.up * (blast ? top : d.AnchorHeight), Sided(blast ? d.TopOffset : d.Offset, right));
        }

        /// <summary>Hat (<paramref name="x"/>, <paramref name="y"/>) karesindeki birimin mi: kayma hattı birimini taşır (Ek5-Y3; hat öngörüden,
        /// makine onu önce çekerse başka kareden çıkar), birimsiz hat (hurda, yük, vincin itmesi) karesinden.</summary>
        static bool Of(Baskin.HazardLine l, int unit, int x, int y) => l.Unit != 0 ? l.Unit == unit : l.X == x && l.Y == y;

        /// <summary>Birimin çarpacağı kayma hattı (Yalpa, Hit); yoksa null.</summary>
        static Baskin.HazardLine HitLine(Baskin.HazardView hv, int unit, int x, int y) => hv.Lines.FirstOrDefault(l => l.Kind == "slide" && l.Hit && Of(l, unit, x, y));

        /// <summary>Kuralın birime vuracağı kare (Ek5-Y3): birim kayıp çarpacaksa hattının başladığı kare (makinelerin niyetinden sonraki yeri),
        /// yoksa durduğu kare. Kutunun çapası (<see cref="Place.Lift"/>) bu kareden; kutu engelin yanında, okun ucunda durur.</summary>
        public static (int x, int y) StrikeTile(Baskin.HazardView hv, Baskin.Unit u) => HitLine(hv, u.Id, u.X, u.Y) is { } hit ? (hit.X, hit.Y) : (u.X, u.Y);

        /// <summary>Token'ın kayması sağ yanın değeridir; solda x'i terslenir.</summary>
        static Vector2 Sided(Vector2 offset, bool right) => right ? offset : new Vector2(-offset.x, offset.y);

        /// <summary>Kuralın okunun karşı yanı (sağ mı): kareden çıkan ok önce, sonra kareye giren; ok yoksa null.</summary>
        static bool? ArrowSide(Baskin.HazardView hv, int unit, int x, int y)
        {
            if (hv.Lines.FirstOrDefault(l => Of(l, unit, x, y)) is { } leaves) return !GoesRight(leaves.X2 - leaves.X, leaves.Y2 - leaves.Y);
            if (hv.Lines.FirstOrDefault(l => l.X2 == x && l.Y2 == y) is { } comes) return !GoesRight(comes.X - x, comes.Y - y);
            return null;
        }

        /// <summary>
        /// Komşu karedeki kural nesnesine göre yan (sağ mı); komşuda nesne yoksa null. Aynı nesnenin vurduğu birimlerin kutuları aynı yanda
        /// durur: nesne birinin solundaysa hepsi sağa. Nesne birimin sağ üstündeyse (doğu) sağdaki kutu nesnenin gövdesini keserdi: o birimin
        /// kutusu solda kalır (kutu nesneyi kapatmaz, önceki kuraldan önce gelir). Ekranda aynı satırdaki sağ komşu (güneydoğu) da uyarılı bir
        /// uzmansa kutu yine solda kalır (Ek5-V438): onun etiketi darbeyle açılır, sağdaki kutuyu keserdi. Plakanın ya da buzun karşıladığı
        /// darbe de açar (hasar 0; Ek5-I4b). Künye sırasında (<paramref name="blast"/>) ekibin kutusu, sağ satır komşusu sıra numaralı bir
        /// makineyse de solda kalır: insan figürünün künyesi makineninkiyle aynı boya çıktı (25 Aralık 2026), sağdaki kutu sıra kutusunun altına girerdi.
        /// </summary>
        static bool? ObjectSide(Baskin.BState B, Baskin.HazardView hv, int x, int y, bool blast)
        {
            var objects = Objects(B, hv);
            if (!objects.Any(o => Beside(o, (x, y)))) return null;
            if (objects.Any(o => Beside(o, (x, y)) && GoesRight(o.x - x, o.y - y) && GoesUp(o.x - x, o.y - y))) return false;
            var struck = hv.Warnings.Where(w => w.Damage > 0).Select(w => B.Units.FirstOrDefault(u => u.Id == w.Unit && Baskin.OnBoard(u))).Where(u => u != null).Select(u => (x: u.X, y: u.Y)).ToList();
            // Ortak nesneyle bağlı birimler (iki varilin arasındaki birim iki öbeği birleştirir)
            var group = new List<(int x, int y)> { (x, y) };
            for (int i = 0; i < group.Count; i++)
                foreach (var o in objects)
                    if (Beside(o, group[i])) group.AddRange(struck.Where(t => Beside(o, t) && !group.Contains(t)).ToList());
            bool right = group.Any(t => objects.Any(o => Beside(o, t) && !GoesRight(o.x - t.x, o.y - t.y)));
            // Sağdaki satır komşusu da uyarılı bir uzmansa (hasarı plaka karşılasa da) kutu onun etiketinin altına girerdi; sol boşsa (sol üstte
            // nesne, solda böyle komşu yok) sola
            bool Crew(int side) => B.Units.Any(u => u.Side == 'p' && u.X == x + side && u.Y == y + side && Baskin.OnBoard(u) && hv.Warnings.Any(w => w.Unit == u.Id))
                || blast && Baskin.UnitAt(B, x, y)?.Side == 'p' && Baskin.UnitAt(B, x + side, y + side) is { Side: 'e', Order: > 0 };
            return right && !(Crew(1) && !Crew(-1) && !objects.Contains((x, y - 1)));
        }

        /// <summary>Kuralın nesneleri (Ek5-V412): yanan variller ve robot kol.</summary>
        static List<(int x, int y)> Objects(Baskin.BState B, Baskin.HazardView hv)
        {
            var o = hv.Marks.Where(m => m.Kind == "barrel_hot").Select(m => (x: m.X, y: m.Y)).ToList();
            if (hv.Event == "robotkol" && B.Ev != null) o.Add((B.Ev.P.X, B.Ev.P.Y));
            return o;
        }

        static bool Beside((int x, int y) a, (int x, int y) b) => Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y) == 1;

        /// <summary>
        /// Çarpan birimin kutusu. Tasarımın iki noktası (A11) doğuya yatış: kaymalar okun ortasından, engel ekranda sağ üstte. Öteki yönlerde
        /// kutu engelin karesine aynı uzaklıkta kalır: x engelin yanına göre terslenir, çapa engelden yarım kare geri, ekranda yukarı giden eş
        /// yön boyunca (yukarı giden yatışta bu, okun ortasıdır).
        /// </summary>
        static Place HitBox(Baskin.BState B, Baskin.HazardLine hit, RaidRuleStyle.DamageStyle d)
        {
            int ox = hit.X2, oy = hit.Y2;
            bool right = GoesRight(ox - hit.X, oy - hit.Y);
            var (ux, uy) = right ? (1, 0) : (0, -1);
            var anchor = (RaidBoard3D.W(ox, oy) + RaidBoard3D.W(ox - ux, oy - uy)) * 0.5f + Vector3.up * d.HitHeight;
            // Ekranda engelin tam üstündeki kare (kuzeydoğu)
            bool below = B.Units.Any(u => Baskin.OnBoard(u) && u.X == ox + 1 && u.Y == oy - 1);
            return new Place(below ? Row.HitBelow : Row.HitAbove, right, anchor - RaidBoard3D.W(hit.X, hit.Y), Sided(below ? d.HitBelowOffset : d.HitOffset, right));
        }

        /// <summary>
        /// Çakışma: kutu (<paramref name="box"/>) etiketlerden birini kesiyorsa aynı sırada kendi yanındaki kenarının <paramref name="gap"/>
        /// ötesine itilir; x'teki kayma (ekran px'i), kesmiyorsa 0. Bitişik etiketler (sıra kutusu) sırayla aşılır.
        /// </summary>
        public static float Push(Rect box, IReadOnlyList<Rect> labels, bool right, float gap)
        {
            float shift = 0;
            for (int pass = 0; pass < labels.Count; pass++)
            {
                bool moved = false;
                foreach (var l in labels)
                {
                    if (!new Rect(box.x + shift, box.y, box.width, box.height).Overlaps(l)) continue;
                    shift = right ? l.xMax + gap - box.xMin : l.xMin - gap - box.xMax;
                    moved = true;
                }
                if (!moved) break;
            }
            return shift;
        }

        // ------------------------------------------------------------------ Ek5-I4b · kural etiketi ve DÜŞER
        /// <summary>Kural etiketinin karesi: kuralın nesnesinin karesi. Robot kolun etiketi (KAYNAK) vuracağı karede değil kolun üstünde (A12);
        /// öteki kuralların işareti zaten nesnenin karesinde.</summary>
        public static (int x, int y) TagTile(Baskin.BState B, Baskin.HazardView hv, Baskin.HazardMark mark) =>
            mark.Kind == "weld" && hv.Event == "robotkol" && B?.Ev != null ? (B.Ev.P.X, B.Ev.P.Y) : (mark.X, mark.Y);

        /// <summary>Kural etiketinin kayması (ekran px'i, y yukarı): görünen bir etiketi (<paramref name="labels"/>) kesiyorsa onun satırına iner
        /// ya da çıkar ve sağına, sağda ekran bitiyorsa soluna, <paramref name="gap"/> boşlukla geçer; kesmiyorsa 0.</summary>
        public static Vector2 TagPush(Rect tag, IReadOnlyList<Rect> labels, float gap, Rect screen)
        {
            foreach (var l in labels)
            {
                if (!tag.Overlaps(l)) continue;
                var row = new Rect(tag.x, l.center.y - tag.height / 2, tag.width, tag.height);
                float push = Push(row, labels, true, gap);
                if (row.xMax + push > screen.xMax) push = Push(row, labels, false, gap);
                return new Vector2(push, row.y - tag.y);
            }
            return Vector2.zero;
        }

        /// <summary>DÜŞER'in yeri (A10, A10B): düşüş okunun ucunun dışında, düşenin son karesinden (<paramref name="x"/>, <paramref name="y"/>)
        /// itişin yönünde. Token'ın kayması güneye düşüşün değeridir (ekranda sağa ve aşağı); öteki yönlerde okun ekrandaki yönüne göre terslenir.
        /// Dönen: çapa (dünya) ve kayma (1080p px, y aşağı).</summary>
        public static (Vector3 anchor, Vector2 offset) Fall(int x, int y, int dx, int dy, RaidRuleStyle.FallStyle f)
        {
            var offset = Sided(f.Offset, GoesRight(dx, dy));
            return (RaidBoard3D.W(x + dx * f.Out, y + dy * f.Out) + Vector3.up * f.Height, GoesUp(dx, dy) ? new Vector2(offset.x, -offset.y) : offset);
        }
    }
}
