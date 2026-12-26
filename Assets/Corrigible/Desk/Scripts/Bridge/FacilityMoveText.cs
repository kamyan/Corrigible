using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Game.Raid;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Yetenek kartındaki bir tesis hamlesi seçeneği (aşama 7): tür, taşımada gövdenin kimliği, kullanılabilirlik (kararı Core
    /// verir: <see cref="Baskin.CanAction"/> ve hedef var), ad, kullanılabilirkenki ayrıntı ve kullanılamıyorsa nedeni.
    /// </summary>
    public sealed class MoveOption
    {
        public string Kind; public int Other; public bool Usable;
        public string Name, Detail, Reason;
        /// <summary>Kartın sağındaki kısa değer (Ek5-E5a): erimi olan hamlede "3 kare", öbürlerinde boş.</summary>
        public string Value;
        /// <summary>Hamle kutusundaki sayı: erimi olan hamlede kare sayısı, öbürlerinde boş.</summary>
        public string Reach;
        /// <summary>Hamlenin istediği hak bu tur kullanıldı (kartta üstü çizili).</summary>
        public bool Spent;
        /// <summary>Kartın ayrıntı sütunu: kullanılabilirken bedel ve değer, değilse nedeni.</summary>
        public string Shown => Usable ? Detail : Reason;
    }

    /// <summary>
    /// Tesis hamlelerinin oyuncu metinleri (aşama 7; Docs/TESIS-BASKINLARI-TASARIMI.md §4, §11.5): yetenek kartının hamle satırları
    /// (hangi hamle bu odada anlamlı, adı, bedeli, kullanılamıyorsa neden), kurulu hamlenin iki etkisi ve
    /// karenin hover satırları (gövde, yük,
    /// kepenk, tutuş, pusu). Saf ve durumsuz: tahtayı okur, değiştirmez. Değerler <see cref="Baskin.BState.Moves"/>'tan
    /// ve dengeden (kural 7). Örnek tahtada (Room ya da Moves null) seçenek ve satır üretmez.
    /// </summary>
    public static class FacilityMoveText
    {
        /// <summary>Ekip uzmanının yürüyüşü (Core'un WalkRange kuralı): kişinin kartındaki değer, yoksa türün.</summary>
        public static int Range(Baskin.Unit u) => u.MoveRange > 0 ? u.MoveRange : Baskin.UnitTypes[u.Type].Move;

        /// <summary>Kartın Hareket sayısı: birimin bu andaki yürüyüşü; düşen birini taşırken yavaş (Core <see cref="Baskin.WalkNow"/>).</summary>
        public static int RangeNow(Baskin.BState B, Baskin.Unit u) => Baskin.WalkNow(B, u);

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

        /// <summary>Hamle satırının simgesi (var olan sprite'lar): pusu ve koşu yıldırım, taşıma, yere bırakma ve menfez bot, fırlatma ve iş göz.</summary>
        public static string Icon(string kind) => FacilityGearText.Handles(kind) ? FacilityGearText.Icon(kind) : kind == Baskin.ActAmbush || kind == Baskin.ActRush ? "ic_bolt_s"
            : kind == Baskin.ActCarry || kind == Baskin.ActDrop || kind == Baskin.ActVent ? "ic_boots_s" : "ic_eye_s";

        // ---------- Seçenekler ----------
        /// <summary>
        /// Uzmanın bu odada anlamlı hamleleri, <see cref="Baskin.ActionKinds"/> sırasıyla; taşımada yanındaki her gövde ayrı seçenek
        /// (<see cref="Baskin.CarryBodies"/> sırası; yanında gövde yoksa tek, kullanılamaz satır). Örnek tahtada ve tahtada olmayan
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
                if (kind != Baskin.ActCarry) { o.Add(Make(B, u, kind, 0)); continue; }
                var bodies = Baskin.CarryBodies(B, u);
                if (bodies.Count == 0) o.Add(Make(B, u, kind, 0));
                else foreach (int b in bodies) o.Add(Make(B, u, kind, b));
            }
            return o;
        }

        /// <summary>
        /// Hamle bu odada anlamlı mı (kartta satırı var mı): pusu (vuran kiti olmayanda kullanılamaz) ve koşu her zaman; taşıma tahtada kimsenin taşımadığı gövde
        /// varken; fırlatma taşıyıcıda; iki kişilik iş kapalı kepenk varken; menfez menfezli odada (kayıt 28: her kişi geçer). Düşen birini
        /// taşıyanda yalnız yere bırakma (25 Aralık 2026).
        /// </summary>
        public static bool Relevant(Baskin.BState B, Baskin.Unit u, string kind)
        {
            if (u.Carry != 0 || kind == Baskin.ActDrop) return u.Carry != 0 && kind == Baskin.ActDrop;
            switch (kind)
            {
                case Baskin.ActAmbush: case Baskin.ActRush: return true;
                case Baskin.ActCarry: return B.Units.Any(b => Baskin.LyingBody(b) && Baskin.CarrierOf(B, b) == null);
                case Baskin.ActThrow: return B.Carrier != 0 && B.Carrier == u.Id;
                case Baskin.ActJoint: return JointWorks(B).Count > 0;
                case Baskin.ActVent: return HasVents(B);
                default: return false;
            }
        }

        internal static MoveOption Make(Baskin.BState B, Baskin.Unit u, string kind, int other)
        {
            var targets = Baskin.ActionTargets(B, u, kind, other);
            bool usable = Baskin.CanAction(B, u, kind) && targets.Count > 0;
            int reach = kind == Baskin.ActThrow ? Baskin.ThrowRangeFor(B, u) : kind == Baskin.ActBark ? B.Moves.BarkRange : 0;
            return new MoveOption { Kind = kind, Other = other, Usable = usable, Name = Name(B, u, kind, other), Detail = Detail(B, u, kind), Reason = usable ? null : Reason(B, u, kind, other),
                Value = reach > 0 ? RaidCellText.Tiles(reach) : null, Reach = reach > 0 ? reach.ToString() : null, Spent = !usable && Spent(u, kind) };
        }

        /// <summary>Hamlenin istediği hak bu tur kullanıldı mı: yeteneğin yerine olanlarda yetenek, yürüyüş isteyenlerde ikisinden biri. Kilitli ve donmuş
        /// uzman yürümemiştir.</summary>
        static bool Spent(Baskin.Unit u, string kind) => kind != Baskin.ActAmbush && u.Acted || !ForAbility(kind) && u.Moved && !u.Locked && !u.Frozen;

        /// <summary>Hamle yalnız yeteneği ister (yürümüş kişi de yapar): yetenek yerine olanlar ve taşıma.</summary>
        static bool ForAbility(string kind) => Baskin.CostOf(kind) is Baskin.ActionCost.Ability or Baskin.ActionCost.AbilityOnly;

        /// <summary>İki kişilik işin kareleri: kapalı kepenk (tahta sırasıyla).</summary>
        public static List<Baskin.Pt> JointWorks(Baskin.BState B)
        {
            var o = new List<Baskin.Pt>();
            if (B?.Room == null) return o;
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                {
                    var c = Baskin.CellAt(B, x, y);
                    if (c.Shutter && c.T == "wall") o.Add(new Baskin.Pt(x, y));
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

        /// <summary>Hamlenin satır adı (taşımada ve yere bırakmada gövdenin adıyla).</summary>
        public static string Name(Baskin.BState B, Baskin.Unit u, string kind, int other = 0)
        {
            switch (kind)
            {
                case Baskin.ActAmbush: return Loc.T("Pusu");
                case Baskin.ActRush: return Loc.T("Koşu darbesi");
                case Baskin.ActCarry:
                    var body = other != 0 ? ById(B, other) : null;
                    return body != null ? Loc.F("Taşı: {0}", Who(body)) : Loc.T("Taşı");
                case Baskin.ActDrop: return Loc.F("Yere bırak: {0}", Who(ById(B, u.Carry)));
                case Baskin.ActThrow: return Loc.T("Fırlat");
                case Baskin.ActJoint: return Loc.T("Kepengi kaldır");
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
                case Baskin.ActAmbush: return Loc.T("adım harcamaz · tetiklenirse sonraki tur kit yok");
                // Mars finali: ağırlıksızlıkta tek itme, makine çarpana dek süzülür
                case Baskin.ActRush: return Baskin.Weightless(B) ? Loc.F("yürüyüş + yetenek · {0}+ kare koş · çarpana dek iter", m.RushRun)
                    : Loc.F("yürüyüş + yetenek · {0}+ kare koş · {1} iter", m.RushRun, Baskin.RushPushFor(B, u));
                case Baskin.ActCarry: return Loc.F("yetenek yerine · yürüyüş {0} kareye iner", Baskin.CarryRange(B, u));
                case Baskin.ActDrop: return Loc.T("adım harcamaz · gövde bu karede kalır");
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
            if (kind == Baskin.ActAmbush) return u.Ambush ? Loc.T("pusu kurulu") : Loc.T("vuran kit yok");
            if (ForAbility(kind))
            {
                if (u.Acted) return SpentReason(u);
                if (kind == Baskin.ActCarry) return Loc.T("yanında yatan yok");
                return kind == Baskin.ActThrow ? Loc.F("{0} kare içinde alıcı yok", Baskin.ThrowRangeFor(B, u)) : Loc.T("bitişikte iş yok");
            }
            if (u.Locked) return Loc.T("kilitli");
            if (u.Frozen) return Loc.T("donmuş");
            if (u.Acted) return SpentReason(u);
            if (u.Moved) return Loc.T("yürüdü · yürüyüş ister");
            switch (kind)
            {
                // Aşama 10: hattın makinesi cıvatalıysa koşu darbesi onu hedef almaz (Core); neden "cıvatalı: itilmez"
                case Baskin.ActRush: return FacilityCounterText.Reason(B, u, kind) ?? (Baskin.RushFloodBlocked(B, u) ? FacilityConditionText.FloodReason : Loc.T("hatta makine yok"));
                default: return Loc.T("menfeze ulaşılamaz");
            }
        }

        /// <summary>Kitin neden kullanılamadığı: bu tur kullanıldı ya da geçen makine evresinde pusuda tetiklendi (<see cref="Baskin.Unit.Fired"/>).</summary>
        public static string SpentReason(Baskin.Unit u) => u.Fired ? Loc.T("kit pusuda kullanıldı") : Loc.T("yetenek kullanıldı");

        /// <summary>Kurulu hamlenin kart alt düğmeleri: iki etki ve tonları ("good" yeşil, "bad" kırmızı, "plain").</summary>
        public static (string[] Texts, string[] Tones) Effects(Baskin.BState B, Baskin.Unit u, string kind)
        {
            switch (kind)
            {
                case Baskin.ActAmbush: return (new[] { Loc.T("Menziline girene kitin vurur"), Loc.T("Vurursa sonraki tur kit yok") }, new[] { "bad", "plain" });
                // Aşama 12: Katar vagonunda itme kenardan düşürebilir (Core Push; önizleme satırı karede)
                case Baskin.ActRush:
                    if (Baskin.Weightless(B)) return (new[] { Loc.T("Makine çarpana dek süzülür"), Loc.T("çarparsa −1") }, new[] { "bad", "plain" });
                    return (new[] { Loc.F("Makineyi {0} kare iter", Baskin.RushPushFor(B, u)), FacilityConditionText.IsKatar(B) ? FacilityConditionText.RushEdgeEffect : Loc.T("çarparsa −1") }, new[] { "bad", "plain" });
                case Baskin.ActCarry: return (new[] { Loc.T("Sırtlar, birlikte gider"), Loc.T("yalnız yürür") }, new[] { "good", "plain" });
                case Baskin.ActDrop: return (new[] { Loc.T("Gövde yerde kalır"), Loc.T("adım harcamaz") }, new[] { "good", "plain" });
                case Baskin.ActThrow: return (new[] { Loc.T("Yük ekip üyesine geçer"), Loc.F("düz hat {0} kare", Baskin.ThrowRangeFor(B, u)) }, new[] { "good", "plain" });
                case Baskin.ActJoint: return (new[] { Loc.T("Kepenk kalkar"), Loc.T("iki uzman aynı tur") }, new[] { "good", "plain" });
                case Baskin.ActVent: return (new[] { Loc.T("Öbür uçtan çıkar"), Loc.T("yetenek kalır") }, new[] { "good", "plain" });
                default: return FacilityGearText.Effects(B, u, kind);
            }
        }

        // ---------- Hover kartı ----------
        /// <summary>Karede tahtada yatan gövde (çıkarılmış olan değil; birinin taşıdığı önce); yoksa null.</summary>
        public static Baskin.Unit BodyAt(Baskin.BState B, int x, int y) => B?.Room == null ? null : B.Units.Where(u => Baskin.LyingBody(u) && u.X == x && u.Y == y).OrderBy(u => Baskin.CarrierOf(B, u) != null ? 0 : 1).FirstOrDefault();

        /// <summary>Birimsiz ve nesnesiz karenin tesis başlığı: kalkık kepenk; öbürlerinde null.</summary>
        public static string TileTitle(Baskin.BState B, int x, int y)
        {
            if (B?.Room == null) return null;
            var c = Baskin.CellAt(B, x, y);
            if (c.Shutter && c.T != "wall") return Loc.T("Kalkık kepenk");
            return null;
        }

        /// <summary>
        /// Karenin tesis hover satırları (sırayla): yatan gövde (birimsiz karede iki satır, ayakta birimin altındaysa tek; ekiple giden son
        /// nefes tek satır; taşınan gövde "Sırtında"), yerdeki yük, kapalı ve kalkık kepenk, tutulan iş, pusunun kareleri. Örnek tahtada boş.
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
                    o.Add(new RaidCardRow { Icon = "ic_boots_s", Text = Loc.T("Yanındaki ya da üstündeki kişi sırtlar") });
                }
                else if (Baskin.CarrierOf(B, body) != null) o.Add(new RaidCardRow { Icon = "ic_boots_s", Text = Loc.F("Sırtında: {0} · yalnız yürür", Who(body)) });
                else o.Add(new RaidCardRow { Icon = "ic_x_s", Text = Loc.F("Altında: {0} (yerde)", Who(body)) });
            }
            if (B.CargoX == x && B.CargoY == y) o.Add(new RaidCardRow { Icon = "ic_eye_s", Text = Loc.T("Yük yerde: kareye giren ilk ekip üyesi alır"), Good = true });
            var c = Baskin.CellAt(B, x, y);
            if (c.Shutter && c.T == "wall") o.Add(new RaidCardRow { Icon = "ic_eye_s", Text = Loc.T("İki kişi aynı tur bitişikten kaldırır") });
            else if (c.Shutter) o.Add(new RaidCardRow { Icon = "ic_eye_s", Text = Loc.T("Açık kalır; makineler de geçer") });
            if (B.HoldId != 0 && B.HoldX == x && B.HoldY == y) o.Add(new RaidCardRow { Icon = "ic_eye_s", Text = Loc.F("Tutuluyor: {0} · ikinci uzman bu tur", Who(ById(B, B.HoldId))) });
            foreach (var u in B.Units.Where(v => v.Side == 'p' && v.Ambush))
                if (Baskin.AmbushTiles(B, u).Any(p => p.X == x && p.Y == y))
                {
                    o.Add(new RaidCardRow { Icon = "ic_bolt_s", Text = Loc.F("Pusu · {0}: makine evresinde buraya gelene kiti vurur", Who(u)), Good = true });
                    break;
                }
            // Aşama 12: Katar'ın açık kenarı (kuzey ve güney satırı), Yalpa'nın kayma satırları (Core okuyucuları)
            if (FacilityConditionText.OpenEdgeRow(B, x, y, rules) is RaidCardRow edge) o.Add(edge);
            o.AddRange(FacilityConditionText.TiltRows(B, x, y, lines));
            return o;
        }
    }
}
