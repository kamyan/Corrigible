using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Game.Raid;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Yetenek kartındaki bir tesis hamlesi seçeneği (aşama 7): tür, sürüklemede gövdenin kimliği, kullanılabilirlik (kararı Core
    /// verir: <see cref="Baskin.CanAction"/> ve hedef var), ad, kullanılabilirkenki ayrıntı ve kullanılamıyorsa nedeni.
    /// </summary>
    public sealed class MoveOption
    {
        public string Kind; public int Other; public bool Usable;
        public string Name, Detail, Reason;
        /// <summary>Kartın sağındaki kısa değer (Ek5-E5a): erimi olan hamlede "3 kare", öbürlerinde boş.</summary>
        public string Value;
        /// <summary>Hamlenin istediği hak bu tur kullanıldı (kartta üstü çizili).</summary>
        public bool Spent;
        /// <summary>Kartın ayrıntı sütunu: kullanılabilirken bedel ve değer, değilse nedeni.</summary>
        public string Shown => Usable ? Detail : Reason;
    }

    /// <summary>
    /// Tesis hamlelerinin oyuncu metinleri (aşama 7; Docs/TESIS-BASKINLARI-TASARIMI.md §4, §11.5): yetenek kartının hamle satırları
    /// (hangi hamle bu odada anlamlı, adı, bedeli, kullanılamıyorsa neden), kurulu hamlenin iki etkisi ve
    /// karenin hover satırları (gövde, yük, sandık
    /// nişi, kepenk, tutuş, pusu hattı). Saf ve durumsuz: tahtayı okur, değiştirmez. Değerler <see cref="Baskin.BState.Moves"/>'tan
    /// ve dengeden (kural 7). Örnek tahtada (Room ya da Moves null) seçenek ve satır üretmez.
    /// </summary>
    public static class FacilityMoveText
    {
        /// <summary>Ekip uzmanının yürüyüşü (Core'un WalkRange kuralı): kişinin kartındaki değer, yoksa türün.</summary>
        public static int Range(Baskin.Unit u) => u.MoveRange > 0 ? u.MoveRange : Baskin.UnitTypes[u.Type].Move;

        /// <summary>Kartta ve kayıtta kısa ad: kişinin adı, kişisiz kadroda rolün adı.</summary>
        public static string Who(Baskin.Unit u) => u == null ? string.Empty : !string.IsNullOrEmpty(u.PersonName) ? u.PersonName : Baskin.UnitTypes[u.Type].Name;

        /// <summary>
        /// Son nefes (Core: <see cref="Baskin.Unit.Breath"/>; aşama 6): oda biterken bu evrede düşen ve ayakta çıkan ekiple giden gövde
        /// (Core'un oda raporunda Body 2). Yalnız oda biterken yazılır; örnek tahtada hep false.
        /// </summary>
        public static bool GoesWithTeam(Baskin.Unit u) => u != null && u.Breath && Baskin.LyingBody(u);

        /// <summary>Tahtada yatan ve ekiple gitmeyen gövde (<see cref="Baskin.LyingBody"/>, son nefes değil): taşınmazsa ölür; Sedye'de
        /// (<see cref="Stretcher"/>) ekipten biri ayakta çıkarsa o da çıkar.</summary>
        public static bool Lying(Baskin.Unit u) => Baskin.LyingBody(u) && !u.Breath;

        /// <summary>Sedye bu tahtada işler (Core: <c>RaidChain.Report</c>; Ek5-S76 a): saldırıda, ekipten biri ayakta çıkarsa odada yatanlar da
        /// çıkarılır. Savunmada ve örnek tahtada false.</summary>
        public static bool Stretcher(Baskin.BState B) => B?.Room != null && B.Moves != null && B.Moves.Stretcher && !Baskin.IsDefense(B);

        /// <summary>Baskın bitti ve bu gövdeyi sedye çıkardı (oda raporunun Body 2'si; Core'un kuralıyla aynı).</summary>
        public static bool OnStretcher(Baskin.BState B, Baskin.Unit u) => Stretcher(B) && Lying(u) && (B.Phase == "won" || B.Phase == "lost")
            && B.Units.Any(v => Baskin.IsSpecialist(v) && v.Out && !v.Dead);

        static Baskin.Unit ById(Baskin.BState B, int id) => B.Units.FirstOrDefault(v => v.Id == id);

        /// <summary>Hamle satırının simgesi (var olan sprite'lar): pusu ve koşu yıldırım, sürükleme ve menfez bot, fırlatma ve iş göz.</summary>
        public static string Icon(string kind) => FacilityGearText.Handles(kind) ? FacilityGearText.Icon(kind) : kind == Baskin.ActAmbush || kind == Baskin.ActRush ? "ic_bolt_s"
            : kind == Baskin.ActDrag || kind == Baskin.ActVent ? "ic_boots_s" : "ic_eye_s";

        // ---------- Seçenekler ----------
        /// <summary>
        /// Uzmanın bu odada anlamlı hamleleri, <see cref="Baskin.ActionKinds"/> sırasıyla; sürüklemede yanındaki her gövde ayrı seçenek
        /// (<see cref="Baskin.DragBodies"/> sırası; yanında gövde yoksa tek, kullanılamaz satır). Örnek tahtada ve tahtada olmayan
        /// uzmanda boş. Aşama 9: uzman olmayan birimde (köpek, tutsak) yalnız kendi komutları (<see cref="FacilityGearText.UnitKinds"/>);
        /// aygıtta boş. Uzmanın ekipman eylemleri burada yok (ayrı satır ve R: <see cref="FacilityGearText.GearOptions"/>).
        /// </summary>
        public static List<MoveOption> Options(Baskin.BState B, Baskin.Unit u)
        {
            var o = new List<MoveOption>();
            if (B?.Room == null || B.Moves == null || u == null || u.Side != 'p' || !Baskin.OnBoard(u)) return o;
            if (!Baskin.IsSpecialist(u)) { foreach (var k in FacilityGearText.UnitKinds(B, u)) o.Add(Make(B, u, k, 0)); return o; }
            foreach (var kind in Baskin.ActionKinds)
            {
                if (!Relevant(B, u, kind)) continue;
                if (kind != Baskin.ActDrag) { o.Add(Make(B, u, kind, 0)); continue; }
                var bodies = Baskin.DragBodies(B, u);
                if (bodies.Count == 0) o.Add(Make(B, u, kind, 0));
                else foreach (int b in bodies) o.Add(Make(B, u, kind, b));
            }
            return o;
        }

        /// <summary>
        /// Hamle bu odada anlamlı mı (kartta satırı var mı): pusu ve koşu her zaman; sürükleme tahtada yatan gövde varken; fırlatma
        /// taşıyıcıda; iki kişilik iş kapalı kepenk ya da açılmamış sandık nişi varken; menfez Analist'te ve menfezli odada.
        /// </summary>
        public static bool Relevant(Baskin.BState B, Baskin.Unit u, string kind)
        {
            switch (kind)
            {
                case Baskin.ActAmbush: case Baskin.ActRush: return true;
                case Baskin.ActDrag: return B.Units.Any(Baskin.LyingBody);
                case Baskin.ActThrow: return B.Carrier != 0 && B.Carrier == u.Id;
                case Baskin.ActJoint: return JointWorks(B).Count > 0;
                case Baskin.ActVent: return u.Type == "ana" && HasVents(B);
                default: return false;
            }
        }

        internal static MoveOption Make(Baskin.BState B, Baskin.Unit u, string kind, int other)
        {
            var targets = Baskin.ActionTargets(B, u, kind, other);
            bool usable = Baskin.CanAction(B, u, kind) && targets.Count > 0;
            return new MoveOption { Kind = kind, Other = other, Usable = usable, Name = Name(B, u, kind, other), Detail = Detail(B, u, kind), Reason = usable ? null : Reason(B, u, kind, other),
                Value = kind == Baskin.ActThrow ? RaidCellText.Tiles(Baskin.ThrowRangeFor(B, u)) : kind == Baskin.ActBark ? RaidCellText.Tiles(B.Moves.BarkRange) : null, Spent = !usable && Spent(u, kind) };
        }

        /// <summary>Hamlenin istediği hak bu tur kullanıldı mı: yeteneğin yerine olanlarda yetenek, yürüyüş isteyenlerde ikisinden biri. Kilitli ve donmuş
        /// uzman yürümemiştir.</summary>
        static bool Spent(Baskin.Unit u, string kind) => u.Acted || Baskin.CostOf(kind) != Baskin.ActionCost.Ability && u.Moved && !u.Locked && !u.Frozen;

        /// <summary>İki kişilik işin kareleri: kapalı kepenk ve açılmamış büyük sandık nişi (tahta sırasıyla).</summary>
        public static List<Baskin.Pt> JointWorks(Baskin.BState B)
        {
            var o = new List<Baskin.Pt>();
            if (B?.Room == null) return o;
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                {
                    var c = Baskin.CellAt(B, x, y);
                    if (c.Shutter && c.T == "wall" || c.Crate && !B.CrateOpen) o.Add(new Baskin.Pt(x, y));
                }
            return o;
        }

        static bool HasVents(Baskin.BState B)
        {
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                    if (Baskin.CellAt(B, x, y).Vent > 0 && Baskin.CellAt(B, x, y).T != "wall") return true;
            return false;
        }

        /// <summary>İki kişilik iş bu uzman için sandık mı: bitişik (sekiz komşu) iş karesinin türü; bitişik yoksa kepenk varsa kepenk.</summary>
        static bool JointIsCrate(Baskin.BState B, Baskin.Unit u)
        {
            var works = JointWorks(B);
            var near = works.Where(p => Math.Max(Math.Abs(p.X - u.X), Math.Abs(p.Y - u.Y)) == 1).ToList();
            if (near.Count > 0) return Baskin.CellAt(B, near[0].X, near[0].Y).Crate;
            return !works.Any(p => Baskin.CellAt(B, p.X, p.Y).Shutter);
        }

        /// <summary>Hamlenin satır adı (sürüklemede gövdenin adıyla).</summary>
        public static string Name(Baskin.BState B, Baskin.Unit u, string kind, int other = 0)
        {
            switch (kind)
            {
                case Baskin.ActAmbush: return Loc.T("Pusu");
                case Baskin.ActRush: return Loc.T("Koşu darbesi");
                case Baskin.ActDrag:
                    var body = other != 0 ? ById(B, other) : null;
                    return body != null ? Loc.F("Sürükle: {0}", Who(body)) : Loc.T("Sürükle");
                case Baskin.ActThrow: return Loc.T("Fırlat");
                case Baskin.ActJoint: return JointIsCrate(B, u) ? Loc.T("Büyük sandığı aç") : Loc.T("Kepengi kaldır");
                case Baskin.ActVent: return Loc.T("Menfez");
                default: return FacilityGearText.Name(kind);
            }
        }

        /// <summary>Kullanılabilirkenki ayrıntı: bedel ve değer (dengeden).</summary>
        public static string Detail(Baskin.BState B, Baskin.Unit u, string kind)
        {
            var m = B.Moves;
            switch (kind)
            {
                case Baskin.ActAmbush: return Loc.F("yetenek yerine · hat {0} kare", Baskin.AmbushRangeFor(B, u));
                // Mars finali: ağırlıksızlıkta tek itme, makine çarpana dek süzülür
                case Baskin.ActRush: return Baskin.Weightless(B) ? Loc.F("yürüyüş + yetenek · {0}+ kare koş · çarpana dek iter", m.RushRun)
                    : Loc.F("yürüyüş + yetenek · {0}+ kare koş · {1} iter", m.RushRun, Baskin.RushPushFor(B, u));
                case Baskin.ActDrag: return Loc.F("yürüyüş + yetenek · menzil {0}", Math.Max(0, Range(u) - Baskin.DragCostFor(B, u)));
                case Baskin.ActThrow: return Loc.F("yetenek yerine · düz hat {0} kare", Baskin.ThrowRangeFor(B, u));
                case Baskin.ActJoint:
                    var holder = B.HoldId != 0 ? ById(B, B.HoldId) : null;
                    return holder != null ? Loc.F("yetenek yerine · {0} tutuyor", Who(holder)) : Loc.T("yetenek yerine · iki uzman aynı tur");
                case Baskin.ActVent: return Loc.T("yürüyüş · yetenek kalır");
                default: return FacilityGearText.Detail(B, u, kind);
            }
        }

        /// <summary>
        /// Kullanılamayan hamlenin nedeni (ilk tutan; yalnız açıklama, kararı Core verir): yeteneğin yerine olanlarda yetenek kullanıldı;
        /// yürüyüş isteyenlerde kilitli, donmuş, yetenek kullanıldı, yürüdü; sonra türün hedefsizlik nedeni.
        /// </summary>
        public static string Reason(Baskin.BState B, Baskin.Unit u, string kind, int other = 0)
        {
            // §B.9 su basmış bölme: suda yetenek harcayan hamle yok (menfez yürüyüştür)
            if (FacilityConditionText.InFlood(B, u) && Baskin.CostOf(kind) != Baskin.ActionCost.Move) return FacilityConditionText.FloodReason;
            // Aşama 9: ekipman ve birim eylemlerinin nedenleri ayrı (hak, boş zemin, güvence, köpek ve tutsak)
            if (FacilityGearText.Handles(kind)) return FacilityGearText.Reason(B, u, kind);
            if (Baskin.CostOf(kind) == Baskin.ActionCost.Ability)
            {
                if (u.Acted) return Loc.T("yetenek kullanıldı");
                return kind == Baskin.ActAmbush ? Loc.T("çevre kapalı") : kind == Baskin.ActThrow ? Loc.F("{0} kare içinde alıcı yok", Baskin.ThrowRangeFor(B, u)) : Loc.T("bitişikte iş yok");
            }
            if (u.Locked) return Loc.T("kilitli");
            if (u.Frozen) return Loc.T("donmuş");
            if (u.Acted) return Loc.T("yetenek kullanıldı");
            if (u.Moved) return Loc.T("yürüdü · yürüyüş ister");
            switch (kind)
            {
                // Aşama 10: hattın makinesi cıvatalıysa koşu darbesi onu hedef almaz (Core); neden "cıvatalı: itilmez"
                case Baskin.ActRush: return FacilityCounterText.Reason(B, u, kind) ?? (Baskin.RushFloodBlocked(B, u) ? FacilityConditionText.FloodReason : Loc.T("hatta makine yok"));
                case Baskin.ActDrag: return other == 0 || !Baskin.DragBodies(B, u).Contains(other) ? Loc.T("yanında yatan yok") : Loc.T("yürüyüş yetmez");
                default: return Loc.T("menfeze ulaşılamaz");
            }
        }

        /// <summary>Kurulu hamlenin kart alt düğmeleri: iki etki ve tonları ("good" yeşil, "bad" kırmızı, "plain").</summary>
        public static (string[] Texts, string[] Tones) Effects(Baskin.BState B, Baskin.Unit u, string kind)
        {
            switch (kind)
            {
                case Baskin.ActAmbush: return (new[] { Loc.T("Hatta duran ilk makine · −1"), Loc.T("makine evresinde") }, new[] { "bad", "plain" });
                // Aşama 12: Katar vagonunda itme kenardan düşürebilir (Core Push; önizleme satırı karede)
                case Baskin.ActRush:
                    if (Baskin.Weightless(B)) return (new[] { Loc.T("Makine çarpana dek süzülür"), Loc.T("çarparsa −1") }, new[] { "bad", "plain" });
                    return (new[] { Loc.F("Makineyi {0} kare iter", Baskin.RushPushFor(B, u)), FacilityConditionText.IsKatar(B) ? FacilityConditionText.RushEdgeEffect : Loc.T("çarparsa −1") }, new[] { "bad", "plain" });
                case Baskin.ActDrag: return (new[] { Loc.T("Gövde yanında gelir"), Loc.T("bu tur yetenek yok") }, new[] { "good", "plain" });
                case Baskin.ActThrow: return (new[] { Loc.T("Yük ekip üyesine geçer"), Loc.F("düz hat {0} kare", Baskin.ThrowRangeFor(B, u)) }, new[] { "good", "plain" });
                case Baskin.ActJoint: return (new[] { JointIsCrate(B, u) ? Loc.T("Sandık açılır") : Loc.T("Kepenk kalkar"), Loc.T("iki uzman aynı tur") }, new[] { "good", "plain" });
                case Baskin.ActVent: return (new[] { Loc.T("Öbür uçtan çıkar"), Loc.T("yetenek kalır") }, new[] { "good", "plain" });
                default: return FacilityGearText.Effects(B, u, kind);
            }
        }

        // ---------- Hover kartı ----------
        /// <summary>Karede tahtada yatan gövde (kapıda ve çıkarılmış olan değil); yoksa null.</summary>
        public static Baskin.Unit BodyAt(Baskin.BState B, int x, int y) => B?.Room == null ? null : B.Units.FirstOrDefault(u => Baskin.LyingBody(u) && u.X == x && u.Y == y);

        /// <summary>Birimsiz ve nesnesiz karenin tesis başlığı: sandık nişi (açık ya da kapalı), kalkık kepenk; öbürlerinde null.</summary>
        public static string TileTitle(Baskin.BState B, int x, int y)
        {
            if (B?.Room == null) return null;
            var c = Baskin.CellAt(B, x, y);
            if (c.Crate) return B.CrateOpen ? Loc.T("Açılmış büyük sandık") : Loc.T("Büyük sandık");
            if (c.Shutter && c.T != "wall") return Loc.T("Kalkık kepenk");
            return null;
        }

        /// <summary>
        /// Karenin tesis hover satırları (sırayla): yatan gövde (birimsiz karede iki satır, ayakta birimin altındaysa tek; ekiple giden son
        /// nefes tek satır), yerdeki yük, kapalı sandık nişi, kapalı ve kalkık kepenk, tutulan iş, pusu hattı. Örnek tahtada boş.
        /// <paramref name="lines"/>: durumun elde olan kayma hatları (<see cref="FacilityConditionText.TiltRows"/>).
        /// </summary>
        public static List<RaidCardRow> TileRows(Baskin.BState B, int x, int y, Balance rules, IReadOnlyList<Baskin.HazardLine> lines = null)
        {
            var o = new List<RaidCardRow>();
            if (B?.Room == null) return o;
            var body = BodyAt(B, x, y);
            if (GoesWithTeam(body)) o.Add(new RaidCardRow { Icon = "ic_eye_s", Text = Loc.T("Son nefeste düştü: ekip onu da götürür"), Good = true });
            else if (body != null)
            {
                if (Baskin.UnitAt(B, x, y) == null)
                {
                    o.Add(new RaidCardRow { Icon = "ic_x_s", Text = Stretcher(B) ? Loc.T("Yerde: biri ayakta çıkarsa sedyeyle çıkar") : Loc.T("Yerde: taşınmazsa ölür") });
                    o.Add(new RaidCardRow { Icon = "ic_boots_s", Text = Loc.T("Yanındaki ya da üstündeki uzman E ile sürükler") });
                }
                else o.Add(new RaidCardRow { Icon = "ic_x_s", Text = Loc.F("Altında: {0} (yerde)", Who(body)) });
            }
            if (B.CargoX == x && B.CargoY == y) o.Add(new RaidCardRow { Icon = "ic_eye_s", Text = Loc.T("Yük yerde: kareye giren ilk ekip üyesi alır"), Good = true });
            var c = Baskin.CellAt(B, x, y);
            var r = rules ?? new Balance();
            if (c.Crate && !B.CrateOpen)
            {
                o.Add(new RaidCardRow { Icon = "ic_eye_s", Text = Loc.T("İki uzman aynı tur bitişikten açar (E)") });
                o.Add(new RaidCardRow { Icon = "ic_eye_s", Text = Loc.F("Kazanılırsa +{0} metal +{1} devre", r.facilityBigCrateMetal, r.facilityBigCrateCircuits), Good = true });
            }
            if (c.Shutter && c.T == "wall") o.Add(new RaidCardRow { Icon = "ic_eye_s", Text = Loc.T("İki uzman aynı tur bitişikten kaldırır (E)") });
            else if (c.Shutter) o.Add(new RaidCardRow { Icon = "ic_eye_s", Text = Loc.T("Açık kalır; makineler de geçer") });
            if (B.HoldId != 0 && B.HoldX == x && B.HoldY == y) o.Add(new RaidCardRow { Icon = "ic_eye_s", Text = Loc.F("Tutuluyor: {0} · ikinci uzman bu tur", Who(ById(B, B.HoldId))) });
            foreach (var u in B.Units.Where(v => v.Side == 'p' && v.AmbushDir >= 0))
                if (Baskin.AmbushLine(B, u).Any(p => p.X == x && p.Y == y))
                {
                    o.Add(new RaidCardRow { Icon = "ic_bolt_s", Text = Loc.F("Pusu hattı · {0}: makine evresinde burada duran ilk makine −1", Who(u)), Good = true });
                    break;
                }
            // Aşama 12: Katar'ın açık kenarı (kuzey ve güney satırı), Yalpa'nın kayma satırları (Core okuyucuları)
            if (FacilityConditionText.OpenEdgeRow(B, x, y, rules) is RaidCardRow edge) o.Add(edge);
            o.AddRange(FacilityConditionText.TiltRows(B, x, y, lines));
            return o;
        }
    }
}
