using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using UnityEngine;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// İnceleme kartının kısa satırları (Ek5-E6b; PROMPT_rev6_ek5.md §3.8, kurulum Docs/UI_Rev6/uygulama_ek5/raporlar/E/metin_karari.md §4): makinenin
    /// niyeti ("E4’e vurur · sıra 1", "yeni geldi · G4’e vurur", "onarım → E4"), yürünebilen kare ("3 kare · güvenli", "3 kare · −1"), sivil sunucu ve
    /// vuruş önizlemesinin yeni canı. Saf ve durumsuz: oynanan tahtayı yazmaz, sonucu kopyada Core'a sorar. Hangi satırın hangi karede çıktığına
    /// <see cref="RaidDataSource"/> karar verir.
    /// </summary>
    public static class RaidInspectText
    {
        /// <summary>Kartta en çok bu kadar yazı satırı durur; can başlığın yanındaki karelerdedir (uzun satır sarar, yine bir satır sayılır).</summary>
        public const int MaxLines = 2;

        /// <summary>Karta sığan satırlar: önce karar anının satırları (önizleme, niyet, yürüyüş, çıkış, bölge olayı), kalan yere açıklamalar.</summary>
        public static RaidCardRow[] Fit(IEnumerable<RaidCardRow> now, IEnumerable<RaidCardRow> facts) =>
            now.Concat(facts).Take(MaxLines).ToArray();

        public static string IntentName(string kind) => kind switch
        {
            "emp" or "kanca" or "sabotaj" or "dinamit" or "duman" => RaidDataSource.AbilityName(kind, false), "repair" => Loc.T("onarım"), "melee" => Loc.T("vuruş"),
            "lob" => Loc.T("havan"), "blast" => Loc.T("patlama"), "lock" => Loc.T("kilit"), "shield" => Loc.T("kalkan"), "clone" => Loc.T("çoğaltma"), "flame" => Loc.T("alev"),
            "ram" => Loc.T("koşu darbesi"), "pull" => Loc.T("çekiş"), "seal" => Loc.T("kalas kurma"), "build" => Loc.T("dron montajı"), "frost" => Loc.T("kırağı"), "thrust" => Loc.T("itki"), _ => Loc.T("ateş"),
        };

        /// <summary>Niyet bu karedekine dokunur mu (onarım, kalkan, çoğaltma dokunmaz; patlama çevresine dokunur).</summary>
        public static bool Threatens(Baskin.IntentView i, int x, int y) => i.HasTarget && !i.TargetNone && i.Kind != "repair" && i.Kind != "shield" && i.Kind != "clone" && i.Kind != "build" && i.Kind != "seal"
            && (i.Area.Count > 0 ? i.Area.Any(a => a.X == x && a.Y == y) : i.TargetX == x && i.TargetY == y);

        /// <summary>Bu tür niyet vurur mu. Onarım, kalkan, çoğaltma, kurma, kilit, kırağı, itme, çekme ve sis vurmaz.</summary>
        public static bool Strikes(string kind) =>
            !(kind is "repair" or "shield" or "clone" or "build" or "seal" or "lock" or "frost" or "ram" or "pull" or "thrust" or "duman");

        /// <summary>Niyet hedef karesine hasar veriyor mu; sızmacının kancası ve sabotajı karede biri varsa verir.</summary>
        static bool Strikes(Baskin.BState B, Baskin.IntentView i) =>
            Strikes(i.Kind) && !i.TargetNone && (!(i.Kind is "kanca" or "sabotaj") || Baskin.UnitAt(B, i.TargetX, i.TargetY) != null);

        /// <summary>
        /// Makinenin niyet satırı (SonSalter_BaskinYenileme hedef/ekran_1): ne yapacağı ve kime, "Ateş → Agnes", hasarı yanında ("−1"); patlayan "patlar ·
        /// çevresine −1". Sırası yazılmaz, tahtadaki etiketindedir. Bu tur gelende <paramref name="arrived"/> başta "yeni geldi". Sise, buluta ya da suya kesilen ve hedefi kalmayan niyet kendi satırıyla. Niyeti de gelişi de
        /// yoksa null.
        /// </summary>
        public static RaidCardRow IntentRow(Baskin.BState B, Baskin.IntentView i, bool arrived)
        {
            if (i == null) return arrived ? Row("ic_bolt_s", Sentence(Loc.T("yeni geldi"))) : null;
            if (i.Smoked) return Row("ic_x_s", Loc.F("Niyet {0} sise kesildi", i.Order), true);
            if (i.Cloud) return Row("ic_x_s", Loc.F("Niyet {0} buluta kesildi", i.Order), true);
            if (i.Flood) return Row("ic_x_s", Loc.F("Niyet {0} suda söndü", i.Order), true);
            if (i.Held) return Row("ic_x_s", Loc.F("Niyet {0} hedefsiz", i.Order), true);
            bool blast = i.Kind == "blast", strikes = blast || i.HasTarget && Strikes(B, i);
            var at = AimTile(B, i);
            string what = blast ? Loc.T("patlar · çevresine −1") : i.HasTarget ? Loc.F("{0} → {1}", IntentName(i.Kind), Aimed(B, at.X, at.Y)) : IntentName(i.Kind);
            what = Sentence(arrived ? Loc.F("{0} · {1}", Loc.T("yeni geldi"), what) : what);
            var row = Row("ic_bolt_s", what);
            int damage = strikes && !blast ? StrikeDamage(B, i, at.X, at.Y) : 0;
            if (damage > 0) row.Value = Loc.F("−{0}", damage);
            return row;
        }

        static string Sentence(string s) => string.IsNullOrEmpty(s) ? s : DeskText.Upper(s.Substring(0, 1)) + s.Substring(1);

        /// <summary>Kartın adını ve hasarını yazdığı kare. Alev yolundaki her kareyi yakar ve hedefi en uzak karedir: önündeki ilk birim ya da nesne; yoksa
        /// niyetin hedefi.</summary>
        static Baskin.Pt AimTile(Baskin.BState B, Baskin.IntentView i)
        {
            if (i.Kind == "flame")
                foreach (var a in i.Area)
                    if (B.Cells[a.Y, a.X].O != null || Baskin.UnitAt(B, a.X, a.Y) is Baskin.Unit u && u.Id != i.Unit) return a;
            return new Baskin.Pt(i.TargetX, i.TargetY);
        }

        /// <summary>Hedef karedekinin adı: kişi adıyla, makine ve nesne türüyle; boş karede ve duvarda karenin adı.</summary>
        static string Aimed(Baskin.BState B, int x, int y)
        {
            var u = Baskin.UnitAt(B, x, y); var o = B.Cells[y, x].O;
            if (u != null) return !string.IsNullOrEmpty(u.PersonName) ? u.PersonName : Baskin.UnitTypes[u.Type].Name;
            if (o != null) return Baskin.IsLoot(B) && Baskin.IsTarget(o.K) ? Loc.T("İkmal kasası") : Loc.T(Baskin.ObjNames[o.K]);
            return FacilityRaidText.Cell(B.Room?.Index ?? 0, x, y);
        }

        /// <summary>Niyetin karede yazacağı hasar: kopyada yalnız bu makine oynar (Core'un tur sonu; hasar burada hesaplanmaz). Zırha takılan ya da
        /// işlemeyen vuruşta 0; aynı evrede uyanan makinenin ve olayın hasarı sayılmaz.</summary>
        static int StrikeDamage(Baskin.BState B, Baskin.IntentView i, int x, int y)
        {
            var copy = Copy(B); copy.Spawns.Clear();
            foreach (var e in copy.Units) if (e.Side == 'e' && e.Id != i.Unit) e.Intent = null;
            Baskin.EndTurn(copy);
            var fx = copy.FxList; bool soaked = false;
            // Olayın adımında durur; atışın kendi tetiklediği (gaz alev alır, çatlak düşer) hasardan önce yazılır
            for (int k = fx.FindIndex(f => f.K == "attack" && f.Unit == i.Unit) + 1; k < fx.Count && (fx[k].K != "ev" || fx[k].Obj is "gaz_alev" or "catlak"); k++)
            {
                bool here = fx[k].X == x && fx[k].Y == y;
                if (here && fx[k].K == "dmg") return fx[k].N;
                if (here && fx[k].K == "armor") return 0;
                // Plaka ve buz bir kısmını emdiyse hasar hemen ardından yazılır (Core Hurt); yazılmadıysa hepsi emildi
                bool plate = here && fx[k].K is "plate" or "ice";
                if (soaked && !plate) return 0;
                soaked = plate;
            }
            return 0;
        }

        /// <summary>Makinenin tek satırlık tanımı (kartın ikinci satırı); tam kural metni KURALLAR kartındadır.</summary>
        public static string Brief(string type) => type switch
        {
            "dron" => Loc.T("Düz hatta ilk karşısına çıkanı vurur"), "bakim" => Loc.T("Bitişiğe vurur, hasarlı dolabı onarır"), "zdron" => Loc.T("Düz hatta vurur; zırhı ilk hasarı keser"),
            "havan" => Loc.T("Üç kare öteye, engellerin üstünden atar"), "bomba" => Loc.T("Yaklaşır, patlar: dört yanına hasar"), "kilit" => Loc.T("Vurduğu kişi bir tur yürüyemez"),
            "kalkan" => Loc.T("Yanındaki makineye zırh verir"), "cogalt" => Loc.T("Yanındaki boş kareye dron uyandırır"), "alev" => Loc.T("Önündeki kareleri yakar"),
            "muhur" => Loc.T("Yanına kırılabilir kalas kurar"), "tampon" => Loc.T("Düz hatta koşar, çarptığını iter"), "montaj" => Loc.T("Hurdadan dron kurar, hurda yoksa vurur"),
            "kirag" => Loc.T("Buzuna giren orada durur"), "capa" => Loc.T("Hattındaki ilk birimi kendine çeker"), "itki" => Loc.T("Hattındaki ilk birimi bir kare iter"),
            _ => Baskin.UnitTypes[type].Desc,
        };

        /// <summary>
        /// Seçili kişinin yürüyebildiği kare: adım sayısı ve orada beklerse bu turun sonunda ne olacağı. Hasar alacaksa "3 kare · −1"; hasar almadan
        /// dokunulacaksa dokunanın adı ("3 kare · kilit"; vuruşu zırh plakası karşılıyorsa da); olay yalnız yerini değiştirecekse ya da donduracaksa yalnız
        /// adım (olay kendi satırında); yoksa "3 kare · güvenli". Yürünemiyorsa ya da kişi orada tahtadan çıkıyorsa satır yok.
        /// </summary>
        public static IEnumerable<RaidCardRow> WalkRows(Baskin.BState B, Baskin.Unit u, int x, int y, Baskin.HazardView hazards)
        {
            var path = u == null ? null : Baskin.MovePath(B, u, x, y);
            if (path == null || !Waits(B, u, x, y, out int damage, out var threat, out var end)) yield break;
            string steps = RaidCellText.Tiles(path.Count - 1);
            bool moved = hazards != null && hazards.Warnings.Any(w => w.Unit == u.Id);
            yield return damage > 0 ? Row("ic_bolt_s", Loc.F("{0} · −{1}", steps, damage)) : threat != null ? Row("ic_bolt_s", Loc.F("{0} · {1}", steps, IntentName(threat.Kind)))
                : moved || end.Dead ? Row("ic_boots_s", steps) : Row("ic_boots_s", Loc.F("{0} · {1}", steps, Loc.T("güvenli")), true);
        }

        /// <summary>
        /// Kişi kareye yürüyüp beklerse makine evresinin sonunda kaybedeceği can: kopyada Core'un yürüyüşü ve tur sonu (<see cref="Baskin.DoMove"/>,
        /// <see cref="Baskin.EndTurn(Baskin.BState)"/>); hasar burada hesaplanmaz. Oyuncunun bilmediği sonuca karışmaz: emrin kopyası yalnız açık alanları taşır
        /// (sızmacının kimliği ve dönüş turu iç alanlardır, yazılmaz), kum fırtınasında uyanma yerleri silinir. Yeni planın zarı kopyada kalır. Kişi karede
        /// tahtadan çıkıyorsa (çıkış, kapı) false. <paramref name="threat"/>: kareye dokunacak ilk niyet; <paramref name="end"/>: tur sonunda kopyadaki kişi
        /// (kaçışın süresi dolunca Core onu hasar yazmadan düşürür: <c>Left</c>).
        /// </summary>
        static bool Waits(Baskin.BState B, Baskin.Unit u, int x, int y, out int damage, out Baskin.IntentView threat, out Baskin.Unit end)
        {
            damage = 0; threat = null; end = null;
            var copy = Copy(B);
            if (!Baskin.DoMove(copy, u.Id, x, y)) return false;
            int Lost() => copy.FxList.Where(f => f.K == "dmg" && f.Unit == u.Id).Sum(f => f.N);
            var walker = copy.Units.First(v => v.Id == u.Id);
            if (!Baskin.OnBoard(walker) && !walker.Dead) return false;
            damage = Lost();
            threat = Baskin.Intents(copy).FirstOrDefault(i => Threatens(i, walker.X, walker.Y));
            if (Baskin.EndTurn(copy)) damage += Lost();
            end = copy.Units.First(v => v.Id == u.Id);
            return true;
        }

        /// <summary>
        /// Ek5-H2 (Ek5-S169 a; astates8.js A10B): bu turun makine evresinde bir makinenin niyetiyle açık kenardan düşecek birimler (Katar). Kopyada
        /// Core'un tur sonu (<see cref="Baskin.EndTurn(Baskin.BState)"/>): "fall" efekti (X/Y son kare, Dx/Dy yön), düşenin turun başındaki karesine
        /// nişanlı bir makine niyeti varsa (itme, koşu darbesi). Düşüş kuralı Core'da; sunum yalnız okur. Açık kenarı olmayan odada, oyuncu turu
        /// değilken ya da tur sonu reddedilirse boş.
        /// </summary>
        public static IReadOnlyList<Baskin.Fx> MachineFalls(Baskin.BState B)
        {
            if (B?.Room == null || B.Phase != "player" || Baskin.OpenEdgeRows(B.Room).Count == 0) return Array.Empty<Baskin.Fx>();
            var aimed = new HashSet<(int, int)>(Baskin.Intents(B).Where(i => i.HasTarget && !i.TargetNone).Select(i => (i.TargetX, i.TargetY)));
            if (aimed.Count == 0) return Array.Empty<Baskin.Fx>();
            var start = B.Units.Where(Baskin.OnBoard).ToDictionary(u => u.Id, u => (u.X, u.Y));
            var copy = Copy(B);
            if (!Baskin.EndTurn(copy)) return Array.Empty<Baskin.Fx>();
            return copy.FxList.Where(f => f.K == "fall" && start.TryGetValue(f.Unit, out var p) && aimed.Contains(p)).ToList();
        }

        /// <summary>Tahtanın kopyası (<see cref="Waits"/> ve <see cref="ColdHit"/>): emrin kopyası yalnız açık alanlarla, kum fırtınasında uyanma
        /// yerleri silinmiş, efekt listesi boş.</summary>
        static Baskin.BState Copy(Baskin.BState B)
        {
            var copy = B.Clone();
            if (B.Params != null) copy.Params = JsonUtility.FromJson<RaidParams>(JsonUtility.ToJson(B.Params));
            if (copy.Fog) copy.Spawns.Clear();
            copy.FxList.Clear();
            return copy;
        }

        /// <summary>
        /// Ek5-G8b düzeltmesi (Ek5-V378): soğuk koridorda duran birimin bu turun makine evresinde aldığı darbe, koridorun fazlası dahil: kopyada Core'un
        /// tur sonu (<see cref="Baskin.EndTurn(Baskin.BState)"/>), koridorun efektinden (<c>brittle</c>, Core'un <c>Hurt</c>'ü) sonraki hasar efekti.
        /// Sayı sunumda hesaplanmaz (makinenin vuruş kuralı Core'da). Koridor bu evrede işlemiyorsa, buz ya da zırh darbeyi (bir kısmını da olsa)
        /// karşılıyorsa ya da tur sonu reddedilirse null.
        /// </summary>
        public static int? ColdHit(Baskin.BState B, int unitId)
        {
            var copy = Copy(B);
            if (!Baskin.EndTurn(copy)) return null;
            var fx = copy.FxList;
            int i = fx.FindIndex(f => f.K == "brittle" && f.Unit == unitId);
            if (i < 0) return null;
            for (int k = i + 1; k < fx.Count; k++)
            {
                var f = fx[k];
                if (f.Unit != unitId) continue;
                if (f.K == "dmg") return f.N;
                if (f.K == "ice" || f.K == "plate") return null;
            }
            return null;
        }

        /// <summary>Telsiz istasyonu: "yıkılırsa GÜVEN −1" (bedel dengeden ve bölgenin özelliğinden, <c>Simulation.StationTrustCost</c>) ve kaybetme kuralı.</summary>
        public static IEnumerable<RaidCardRow> StationRows(Baskin.BState B, Balance rules)
        {
            int cost = (rules ?? new Balance()).liberationTrustPerCivilian + (B?.Params?.Traits?.Contains("kalabalik") == true ? 1 : 0);
            yield return Row("ic_x_s", Loc.F("yıkılırsa GÜVEN −{0}", cost));
            yield return Row("ic_eye_s", Loc.T("üçü de yıkılırsa baskın kaybedilir"));
        }

        /// <summary>
        /// Önizlenen hamleden sonra karedekinin canı, Core'un önizleme efektlerinden (<see cref="Baskin.PreviewResult.Fx"/>); hamle ona vurmuyorsa −1. Zırh,
        /// buz ya da hedef dolabın kalkanı vuruşu karşılıyorsa can aynı kalır; kenardan düşenin canı kalmaz.
        /// </summary>
        public static int HpAfter(Baskin.PreviewResult preview, Baskin.Unit u, Baskin.Obj o, int x, int y)
        {
            if (preview == null || u == null && o == null) return -1;
            var hits = preview.Fx.Where(f => u != null ? f.Unit == u.Id && (f.K == "dmg" || f.K == "plate" || f.K == "ice" || f.K == "fall")
                : f.X == x && f.Y == y && (f.K == "dmg" && f.Obj == o.K || f.K == "armor")).ToList();
            if (hits.Count == 0) return -1;
            return hits.Any(f => f.K == "fall") ? 0 : Math.Max(0, (u?.Hp ?? o.Hp) - hits.Where(f => f.K == "dmg").Sum(f => f.N));
        }

        // ------------------------------------------------------------ Ek5-S156 (a): bandı geçen yürüyüş

        /// <summary>
        /// Ek5-S156 (a): yolun her adımı bantta okun yönünde mi (yolun kare sayısı − 1 adım). Core'un yürüyen yol kuralı (<c>Baskin.BeltFree</c>,
        /// Core'da özel): bant karesinden okun yönündeki aynı yönlü bant karesine adım bedava; banda binmek ve ters yön normal bedel. Kural yalnız
        /// yürüyen yol odasında (<c>"yuruyenyol"</c>); başka odada, yol yoksa ya da iki kareden kısaysa null. Saf; Core'un hücre bayrağını okur.
        /// </summary>
        public static bool[] FreeSteps(Baskin.BState B, IList<Vector2Int> path)
        {
            if (B?.Ev == null || B.Ev.Id != "yuruyenyol" || path == null || path.Count < 2) return null;
            var free = new bool[path.Count - 1];
            for (int i = 0; i < free.Length; i++)
            {
                Vector2Int p = path[i], n = path[i + 1];
                int belt = B.Cells[p.y, p.x].Belt, d = Dir(n.x - p.x, n.y - p.y);
                free[i] = belt != 0 && d >= 0 && belt == d + 1 && B.Cells[n.y, n.x].Belt == belt;
            }
            return free;
        }

        /// <summary>Yön dizini (Core <see cref="Baskin.Dirs"/>: 0 kuzey, 1 doğu, 2 güney, 3 batı); birim vektör değilse −1.</summary>
        static int Dir(int dx, int dy)
        {
            for (int d = 0; d < 4; d++) if (Baskin.Dirs[d][0] == dx && Baskin.Dirs[d][1] == dy) return d;
            return -1;
        }

        /// <summary>
        /// Ek5-S156 (a): yürüyüşün adım satırı, tasarımın kalıbı (astates8.js E1, E3): "3 adım: 1 + bant + 2". Sayılan adımlar bedava parçalarla
        /// bölünür; her bedava parça (ardışık bedava adımlar) "bant"; ilk sayı yürüyüşün toplam bedeli. Bedava adım yoksa null.
        /// </summary>
        public static string BeltSteps(IList<bool> free)
        {
            if (free == null || !free.Any(f => f)) return null;
            var parts = new List<string>();
            int paid = 0, total = 0;
            for (int i = 0; i < free.Count; i++)
            {
                if (!free[i]) { paid++; total++; continue; }
                if (i > 0 && free[i - 1]) continue;
                if (paid > 0) parts.Add(paid.ToString(System.Globalization.CultureInfo.InvariantCulture));
                parts.Add(Loc.T("bant"));
                paid = 0;
            }
            if (paid > 0) parts.Add(paid.ToString(System.Globalization.CultureInfo.InvariantCulture));
            string sum = parts[0];
            for (int i = 1; i < parts.Count; i++) sum = Loc.F("{0} + {1}", sum, parts[i]);
            return total == 1 ? Loc.F("1 adım: {0}", sum) : Loc.F("{0} adım: {1}", total, sum);
        }

        /// <summary>
        /// Ek5-S156 (a): seçili kişinin yolu bandı geçiyorsa varış karesinin kartının iki satırı: adım satırı (<see cref="BeltSteps"/>), ardından
        /// <paramref name="second"/> (çıkışta <see cref="ExitRow"/>) ya da kuralın kısa sözü "bantta ok yönü bedava". Kişi orada beklerse makine
        /// evresinde kaybedeceği can adım satırının sayısı ("−1"), ona dokunacak niyet satırın sonu (<see cref="WalkRows"/>'un kuralı; tasarımın
        /// E1'inde yok, veri). Yol bandı geçmiyorsa boş.
        /// </summary>
        public static IEnumerable<RaidCardRow> BeltWalkRows(Baskin.BState B, Baskin.Unit u, int x, int y, RaidCardRow second)
        {
            var path = u == null ? null : Baskin.MovePath(B, u, x, y);
            string steps = BeltSteps(FreeSteps(B, path?.Select(p => new Vector2Int(p.X, p.Y)).ToList()));
            if (steps == null) yield break;
            var walk = Row("ic_boots_s", steps);
            if (Waits(B, u, x, y, out int damage, out var threat, out _) && (damage > 0 || threat != null))
            {
                walk.Icon = "ic_bolt_s";
                if (damage > 0) walk.Value = Loc.F("−{0}", damage); else walk.Text = Loc.F("{0} · {1}", steps, IntentName(threat.Kind));
            }
            yield return walk;
            yield return second ?? Row("ic_eye_s", Loc.T("bantta ok yönü bedava"));
        }

        /// <summary>
        /// Ek5-S156 (a), Ek5-S168 VARSAYIMI: çıkış karesine bandı geçerek varanın ikinci satırı. Core'un kuralı (22 Aralık 2026): kapıya basan
        /// kapıda durur, kartın Çık satırıyla çıkar; baskın tahtada (ve asansör kabininde) uzman kalmayınca biter, taşıyıcı çıktıysa kazanılır.
        /// Yükü taşıyan son uzmanda "yük kapıda: çıkınca baskın biter"; yükü taşıyan çıkarken başkası kalıyorsa "yük kapıda: tahtada kalan 2", yükü
        /// taşımayan son uzman "son uzman: çıkınca baskın biter", ötekiler bugünkü çıkış satırı ("Tahtada kalan: 2"). Köpek, tutsak ve aygıt sayılmaz.
        /// </summary>
        public static RaidCardRow ExitRow(Baskin.BState B, Baskin.Unit u)
        {
            var carrier = B.Carrier != 0 ? B.Units.FirstOrDefault(v => v.Id == B.Carrier) : null;
            bool carries = Baskin.IsLoot(B) && carrier != null && carrier == u;
            int others = B.Units.Count(v => v != u && Baskin.IsSpecialist(v) && !v.Dead && (Baskin.OnBoard(v) || v.Cab));
            if (others == 0) return Row("ic_eye_s", carries ? Loc.T("yük kapıda: çıkınca baskın biter") : Loc.T("son uzman: çıkınca baskın biter"), true);
            if (carries) return Row("ic_eye_s", Loc.F("yük kapıda: tahtada kalan {0}", others), true);
            return new RaidCardRow { Icon = "ic_boots_s", Text = Loc.F("Tahtada kalan: {0}", others) };
        }

        /// <summary>
        /// Ek5-H1b düzeltmesi (doğrulayıcının 1. bulgusu): bandı geçerek çıkış karesine varanın kartında <see cref="ExitRow"/>'un yerine bugünkü
        /// çıkış kartının uyarıları, önemlisi önce (<c>RaidDataSource.InspectRows</c>'un çıkış dalıyla aynı kural): son uzman çıkarken yükü taşıyan
        /// köpek tahtadaysa yükün kaybı, tahtada yatan düşenler ve yere düşmüş yük (Ek5-S82 b, <see cref="FacilityRaidText.LeftBehindRow"/>). İkisi
        /// de yoksa boş.
        /// </summary>
        public static IEnumerable<RaidCardRow> ExitWarnings(Baskin.BState B, Baskin.Unit u)
        {
            var carrier = B.Carrier != 0 ? B.Units.FirstOrDefault(v => v.Id == B.Carrier) : null;
            bool last = !B.Units.Any(v => v != u && Baskin.IsSpecialist(v) && !v.Dead && (Baskin.OnBoard(v) || v.Cab));
            if (last && carrier != null && carrier != u && Baskin.OnBoard(carrier) && Baskin.IsDog(carrier))
                yield return Row("ic_x_s", Loc.T("Köpek yükle kalırsa yük kaybedilir"));
            if (FacilityRaidText.LeftBehindRow(B) is RaidCardRow left) yield return left;
        }

        static RaidCardRow Row(string icon, string text, bool good = false) => new RaidCardRow { Icon = icon, Text = text, Good = good };
    }
}
