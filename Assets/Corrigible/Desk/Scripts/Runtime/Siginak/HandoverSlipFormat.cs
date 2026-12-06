using System;
using System.Collections.Generic;
using Corrigible.Core;

namespace Corrigible.Desk
{
    /// <summary>
    /// <see cref="HandoverSlipFacts"/> → o anki dilde fiş satırları (Revizyon 3 · R19c; Rev6 · S35 dört bölüm). Bütün sözcükler
    /// <c>Loc.T</c> / <c>Loc.F</c> dizgi sabitleriyle; sayılar <see cref="DeskFormat"/> ile (TR virgül, EN nokta, eksi U+2212),
    /// büyük harf <see cref="DeskText.Upper(string)"/> ile. Kişi adları çevrilmez. Saf: yalnız verilen veriyi okur, durum tutmaz.
    /// <list type="bullet">
    /// <item>GÖREVLER (<c>GÖREVLER@@slip</c> → DUTIES): SAHA (dolu ceplerin adları; ayrıntı kişi kişi eşyalar), ÜRETİM (üretici;
    /// ayrıntı üretim tahmini), MUTFAK, GÖZETİM (yalnız cebi açıkken ya da görevli varken; ayrıntı dinleme ve pafta, veriden), BOŞTA
    /// (Boşta'dakiler, sonra gelişimdekiler; ayrıntı durum ekleri ve "X gelişimde · HAREKET/CAN"). Durum ekleri görev satırının
    /// ayrıntısında "ad durum" parçaları olarak " · " ile. Bilinmeyen eski iş (train, care…) BOŞTA'ya düşer.</item>
    /// <item>ERZAK (sol sütun): "önce → sonra" ve "beklenen değişim ±n"; tavan sayaçta (Ek 4 · E3 7d: alt başlık yok).</item>
    /// <item>İYİLEŞME (sağ sütun): tutara göre gruplu ("Selin, İpek +1 can"); yarım tayında "+0 · yarım tayın"; yaralı yoksa
    /// "yaralı yok"; eski arşiv fişinde "—".</item>
    /// <item>UYARILAR (Karar D9-A): tür başına tek satır, aynı türün adları virgülle, sıra verideki ilk görünüş sırası. Kapıda aday
    /// varsa ve grubun son vardiyası değilse KAPI satırı (<see cref="SlipWarningKind.Door"/>; KARŞI SALDIRI'dan sonra, yoksa başta).
    /// Önek rengi: tehdit (İFŞA, KARŞI SALDIRI; <see cref="IsThreat"/>) kırmızı, öteki amber (yüz boyar).</item>
    /// </list>
    /// </summary>
    public static class HandoverSlipFormat
    {
        /// <summary>Eşya listesi ve durum ekleri arasındaki ayraç (sözcük değil; dile göre değişmez).</summary>
        public const string Separator = " · ";
        /// <summary>Aynı satırdaki adlar ve aynı türden uyarının adları arasındaki ayraç.</summary>
        public const string NameSeparator = ", ";
        /// <summary>SAHA ayrıntısında kişiler arası ayraç (sözcük değil).</summary>
        public const string GroupSeparator = "; ";
        /// <summary>Boş saha cebi, boş görev ve bilinmeyen veri.</summary>
        public const string EmptyPocket = "—";
        /// <summary>Ek 4 · E3 7d (tasarım): iyileşme tutarı kalın; çeviri anahtarı değişmez, tutar argümanda biçimlenir (sözcük değil).</summary>
        public const string BoldAmount = "<b>{0}</b>";

        /// <summary>Uyarı önekinin rengi: tehdit (kırmızı) mi, değilse amber (S22/S27: kırmızı yalnız YZ ve tehdit).</summary>
        public static bool IsThreat(SlipWarningKind k) => k == SlipWarningKind.Exposure || k == SlipWarningKind.Siege;

        /// <summary>Fişin satırları; <paramref name="f"/> null ise boş satırlar.</summary>
        public static HandoverSlipLines Format(HandoverSlipFacts f)
        {
            var l = new HandoverSlipLines();
            if (f == null) return l;
            int shift = Math.Max(0, f.shift), copy = Math.Max(1, f.copy);

            // Ek 4 · E3 7d (cevap Q8: tasarım): künye "KYGA · DEVİR FİŞİ" (yeni satır); başlık iki alan: büyük "V.014", küçük " → V.015"
            // (var olan "V.{0:000}" ve "{0} → {1}" satırları; birleştirme yok, kural 9); alt başlık gösterilmez (kişi ve erzak tavanı sayaçlarda)
            l.HeaderLeft = Loc.T("KYGA · DEVİR FİŞİ");
            l.HeaderRight = Loc.F("No. {0:000}/{1}", shift, copy);
            l.Title = Loc.F("V.{0:000}", shift);
            l.TitleNext = Loc.F("{0} → {1}", string.Empty, Loc.F("V.{0:000}", shift + 1));
            l.Subtitle = string.Empty;

            // ---- GÖREVLER
            l.DutiesLabel = DeskLoc.Instance.Ctx("slip", "GÖREVLER");
            Duties(f, l);

            // ---- ERZAK | İYİLEŞME
            l.RationsLabel = Loc.T("ERZAK");
            // Fark ekranda yazılan iki değerden: "24,0 → 21,9" altında "−2,1" (yuvarlama farkı görünmesin)
            double before = Math.Round(f.supplies, 1, MidpointRounding.AwayFromZero);
            double after = Math.Round(f.suppliesAfter, 1, MidpointRounding.AwayFromZero);
            l.RationsValue = Loc.F("{0} → {1}", DeskFormat.Number(before, 1), DeskFormat.Number(after, 1));
            l.RationsDetail = Loc.F("beklenen değişim {0}", DeskFormat.Signed(after - before, 1));
            l.HealingLabel = Loc.T("İYİLEŞME");
            Healing(f, l.Healing);

            // ---- UYARILAR
            l.WarningsLabel = Loc.T("UYARILAR");
            if (f.warnings != null)
                foreach (var w in f.warnings)
                {
                    // Eski yan dosyanın sökülmüş türleri (0–3) yazılmaz; KAPI (aday bekliyor) veriden değil openApplications'tan
                    if (w == null || !Enum.IsDefined(typeof(SlipWarningKind), w.kind) || w.kind == SlipWarningKind.Door) continue;
                    var box = l.Warnings.Find(b => b.Kind == w.kind);
                    if (box == null)
                    {
                        box = new HandoverSlipLines.Box { Kind = w.kind, Prefix = WarningPrefix(w.kind) };
                        l.Warnings.Add(box);
                    }
                    // köprü aynı türün adlarını virgülle birleştirip yazar: kesim (… +n) için ad ad ayrılır
                    if (string.IsNullOrEmpty(w.name)) continue;
                    foreach (var part in w.name.Split(new[] { NameSeparator }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string name = part.Trim();
                        if (name.Length > 0 && !box.Names.Contains(name)) box.Names.Add(name);
                    }
                }
            foreach (var box in l.Warnings)
                box.Text = box.Kind == SlipWarningKind.Rations ? RationsText(f)
                    : box.Kind == SlipWarningKind.Exposure ? ExposureText(f)
                    : box.Kind == SlipWarningKind.ShelterShort ? ShelterShortText(f)
                    : box.Kind == SlipWarningKind.Siege ? SiegeText(f)
                    : WarningText(box.Kind, box.Names);
            if (f.openApplications > 0 && !l.Warnings.Exists(b => b.Kind == SlipWarningKind.DoorLastShift))
            {
                // Eski KAPANIŞTA · KAPI satırı UYARILAR'a taşındı (S35): KARŞI SALDIRI'dan sonra, yoksa başta
                int at = l.Warnings.FindIndex(b => b.Kind == SlipWarningKind.Siege) + 1;
                l.Warnings.Insert(at, new HandoverSlipLines.Box
                {
                    Kind = SlipWarningKind.Door,
                    Prefix = WarningPrefix(SlipWarningKind.Door),
                    Text = Loc.F("{0} aday bekliyor", f.openApplications),
                });
            }

            // Ek 4 · E3 7d: alt blok tek satır (yeni satır); plan satırı ve eylem satırı fişte gösterilmez (eski satırlar tabloda kalır)
            l.Footer = Loc.T("EVRAK tepsisine bırak: vardiya kapanır");
            l.Action = string.Empty;
            return l;
        }

        // ---------------------------------------------------------------- GÖREVLER

        static void Duties(HandoverSlipFacts f, HandoverSlipLines l)
        {
            // SAHA: dolu ceplerin adları cep sırasıyla; ayrıntı eşyası olan her kişi
            var fieldNames = new List<string>();
            var fieldItems = new List<string>();
            if (f.field != null)
                foreach (var r in f.field)
                {
                    if (r == null || string.IsNullOrEmpty(r.name)) continue;
                    fieldNames.Add(r.name);
                    string items = Items(r.items);
                    if (!string.IsNullOrEmpty(items)) fieldItems.Add(Loc.F("{0}: {1}", r.name, items));
                }
            l.Duties.Add(new HandoverSlipLines.Duty
            {
                Kind = HandoverSlipLines.DutyKind.Field,
                Label = DeskText.Upper(Loc.T("Saha")),
                Names = fieldNames.Count > 0 ? string.Join(NameSeparator, fieldNames) : EmptyPocket,
                Detail = string.Join(GroupSeparator, fieldItems),
            });

            var craft = new List<SlipShelterRow>();
            var cook = new List<SlipShelterRow>();
            var watch = new List<SlipShelterRow>();
            var idle = new List<SlipShelterRow>();
            var develop = new List<SlipShelterRow>();
            if (f.shelter != null)
                foreach (var r in f.shelter)
                {
                    if (r == null) continue;
                    switch (r.job)
                    {
                        case "craft": craft.Add(r); break;
                        case "cook": cook.Add(r); break;
                        case "watch": watch.Add(r); break;
                        default:
                            if (PlanningBoardData.IsDevelop(r.job)) develop.Add(r);
                            else idle.Add(r);   // rest ve bilinmeyen eski iş (train, care, gather)
                            break;
                    }
                }

            // ÜRETİM: üretici adı ad sütununda; ayrıntı üretim tahmini ve durum ekleri
            var craftDetail = new List<string> { Production(f.production) };
            AddStates(craft, craftDetail);
            l.Duties.Add(Duty(HandoverSlipLines.DutyKind.Craft, Loc.T("ÜRETİM"), craft, craftDetail));

            var cookDetail = new List<string>();
            AddStates(cook, cookDetail);
            l.Duties.Add(Duty(HandoverSlipLines.DutyKind.Cook, Loc.T("MUTFAK"), cook, cookDetail));

            if (f.watchOpen || watch.Count > 0)
            {
                var watchDetail = new List<string>();
                if (watch.Count > 0) watchDetail.Add(WatchLine(f));
                AddStates(watch, watchDetail);
                l.Duties.Add(Duty(HandoverSlipLines.DutyKind.Watch, Loc.T("GÖZETİM"), watch, watchDetail));
            }

            // BOŞTA: Boşta'dakiler veri sırasıyla, sonra gelişimdekiler ("X gelişimde · HAREKET"; ayrı satır değil)
            var idleDetail = new List<string>();
            AddStates(idle, idleDetail);
            foreach (var r in develop)
            {
                string topic = r.job == PlanningBoardData.DevelopHp ? Loc.T("CAN") : Loc.T("HAREKET");
                string part = Loc.F("{0} gelişimde · {1}", r.name ?? string.Empty, topic);
                string state = StateWord(r.state, r.stateShifts);
                idleDetail.Add(string.IsNullOrEmpty(state) ? part : Loc.F("{0} · {1}", part, state));
            }
            var idleAll = new List<SlipShelterRow>(idle);
            idleAll.AddRange(develop);
            l.Duties.Add(Duty(HandoverSlipLines.DutyKind.Idle, DeskText.Upper(Loc.T("Boşta")), idleAll, idleDetail));
        }

        static HandoverSlipLines.Duty Duty(HandoverSlipLines.DutyKind kind, string label, List<SlipShelterRow> rows, List<string> detail)
        {
            var names = new List<string>(rows.Count);
            foreach (var r in rows) if (!string.IsNullOrEmpty(r.name)) names.Add(r.name);
            detail.RemoveAll(string.IsNullOrEmpty);
            return new HandoverSlipLines.Duty
            {
                Kind = kind,
                Label = label,
                Names = names.Count > 0 ? string.Join(NameSeparator, names) : EmptyPocket,
                Detail = string.Join(Separator, detail),
            };
        }

        /// <summary>Durum eki olan her kişi için "ad durum" parçası (yaralı, yatıyor n …).</summary>
        static void AddStates(List<SlipShelterRow> rows, List<string> parts)
        {
            foreach (var r in rows)
            {
                string state = StateWord(r.state, r.stateShifts);
                if (!string.IsNullOrEmpty(state)) parts.Add(Loc.F("{0} {1}", r.name ?? string.Empty, state));
            }
        }

        /// <summary>
        /// GÖZETİM ayrıntısı: <c>FacilityWatchText.CloseLine</c>'ın aynısı, fişin verisinden ("kapanışta PAFTA 2 çıkar", "kapanışta
        /// PAFTA 2–3 çıkar", "kapanışta dinleme 0/3 → 1/3"); açılacak pafta yoksa "Dinleme · bitti".
        /// </summary>
        public static string WatchLine(HandoverSlipFacts f)
        {
            if (f == null) return string.Empty;
            int s = f.watchSheet, sheets = f.watchSheets, i = f.watchIntel, c = f.watchCost, g = f.watchGain;
            if (s > 0 && sheets > 1) return Loc.F("kapanışta PAFTA {0}–{1} çıkar", s, s + sheets - 1);
            if (s > 0 && g > 0 && i + g >= c) return Loc.F("kapanışta PAFTA {0} çıkar", s);
            if (c > 0 && s > 0) return Loc.F("kapanışta dinleme {0}/{1} → {2}/{1}", i, c, Math.Min(i + g, c));
            return Loc.T("Dinleme · bitti");
        }

        // ---------------------------------------------------------------- İYİLEŞME

        static void Healing(HandoverSlipFacts f, List<string> lines)
        {
            if (!f.healKnown) { lines.Add(EmptyPocket); return; }
            if (f.heal == null || f.heal.Count == 0) { lines.Add(Loc.T("yaralı yok")); return; }
            var amounts = new List<int>();
            foreach (var h in f.heal) if (h != null && !amounts.Contains(h.amount)) amounts.Add(h.amount);
            amounts.Sort((a, b) => b.CompareTo(a));
            foreach (int n in amounts)
            {
                var names = new List<string>();
                foreach (var h in f.heal) if (h != null && h.amount == n && !string.IsNullOrEmpty(h.name)) names.Add(h.name);
                if (names.Count == 0) continue;
                string who = string.Join(NameSeparator, names);
                lines.Add(n == 0 && f.halfRationLeft > 0 ? Loc.F("{0} +0 · yarım tayın", who) : Loc.F("{0} +{1} can", who, string.Format(BoldAmount, Math.Max(0, n))));
            }
            if (lines.Count == 0) lines.Add(Loc.T("yaralı yok"));
        }

        // ---------------------------------------------------------------- uyarılar

        /// <summary>Uyarı satırının öneki: "KAPI ·" (son vardiya ve aday bekliyor), "ERZAK ·", "İFŞA ·", "SIĞINAK EKSİK ·" ya da "KARŞI SALDIRI ·".</summary>
        public static string WarningPrefix(SlipWarningKind kind)
        {
            switch (kind)
            {
                case SlipWarningKind.DoorLastShift:
                case SlipWarningKind.Door: return Loc.T("KAPI ·");
                case SlipWarningKind.Rations: return Loc.T("ERZAK ·");
                case SlipWarningKind.Exposure: return Loc.T("İFŞA ·");
                case SlipWarningKind.ShelterShort: return Loc.T("SIĞINAK EKSİK ·");
                case SlipWarningKind.Siege: return Loc.T("KARŞI SALDIRI ·");
                default: return string.Empty;
            }
        }

        /// <summary>
        /// İFŞA kutusu (KOS aşama 6): "konum çözüldü · bu vardiya son", kararla varılan eşiğin ilk uyarı vardiyasında "konum çözüldü ·
        /// n vardiya kaldı", ya da "eşikte · kapanışta konum çözülür".
        /// </summary>
        public static string ExposureText(HandoverSlipFacts f)
            => f == null || !f.exposurePending ? Loc.T("eşikte · kapanışta konum çözülür")
            : f.exposureShiftsLeft > 1 ? Loc.F("konum çözüldü · {0} vardiya kaldı", f.exposureShiftsLeft)
            : Loc.T("konum çözüldü · bu vardiya son");

        /// <summary>Tesis aşama 11: KARŞI SALDIRI kutusu: "Karar verilmezse kanat bırakılır (güven −1)."</summary>
        public static string SiegeText(HandoverSlipFacts f) => Loc.F("Karar verilmezse kanat bırakılır (güven −{0}).", f?.siegeTrust ?? 0);

        /// <summary>
        /// SIĞINAK EKSİK kutusu (KOS aşama 6; baskın kadrosunun "KADRO EKSİK"inden ayrı ad): "n/m" ya da sınıra varınca
        /// "n/m · bu kapanışta boşalır".
        /// </summary>
        public static string ShelterShortText(HandoverSlipFacts f)
        {
            if (f == null) return string.Empty;
            return f.shelterShortMax > 0 && f.shelterShort >= f.shelterShortMax
                ? Loc.F("{0}/{1} · bu kapanışta boşalır", f.shelterShort, f.shelterShortMax)
                : Loc.F("{0}/{1}", f.shelterShort, f.shelterShortMax);
        }

        /// <summary>
        /// ERZAK kutusunun metni (KOS aşama 4): "aç n V", "sürerse {ad} ayrılır", "yarım tayın n V", "karartma", <see cref="Separator"/>
        /// ile. Kesilmez (tek kutu, ad tek); dört parçası birden KAPI uyarısıyla en kötü fişe sığsın diye kısa
        /// (<c>Rev3HandoverSlipFaceTests.Layout_Screen_WorstCase_TrEn_FitsWithinMax</c>; karartmanın açıklaması CRT'de).
        /// </summary>
        public static string RationsText(HandoverSlipFacts f)
        {
            if (f == null) return string.Empty;
            var parts = new List<string>(4);
            if (f.hungryStreak > 0) parts.Add(Loc.F("aç {0} V", f.hungryStreak));
            if (!string.IsNullOrEmpty(f.nextDeserter)) parts.Add(Loc.F("sürerse {0} ayrılır", f.nextDeserter));
            if (f.halfRationLeft > 0) parts.Add(Loc.F("yarım tayın {0} V", f.halfRationLeft));
            if (f.blackout) parts.Add(Loc.T("karartma"));
            return string.Join(Separator, parts);
        }

        /// <summary>
        /// Uyarı kutusunun metni (ERZAK, İFŞA ve SIĞINAK EKSİK kutularının metni kendi yöntemlerinden). Ad taşıyan kutuda
        /// <paramref name="shown"/> kutuda yazılan ad sayısıdır; adların hepsi sığmıyorsa kalanlar "… +n" olur (D9-A: punto küçülmez,
        /// kutu kesilir). Kapı uyarısı ad taşımaz.
        /// </summary>
        public static string WarningText(SlipWarningKind kind, IReadOnlyList<string> names, int shown = int.MaxValue)
        {
            if (kind == SlipWarningKind.DoorLastShift) return Loc.T("Son vardiya: karar verilmezse adaylar gider.");
            return Names(names, shown);
        }

        static string Names(IReadOnlyList<string> names, int shown)
        {
            int count = names?.Count ?? 0;
            if (count == 0) return EmptyPocket;
            shown = Math.Max(1, Math.Min(shown, count));
            if (shown >= count) return string.Join(NameSeparator, names);
            var head = new string[shown];
            for (int i = 0; i < shown; i++) head[i] = names[i];
            return Loc.F("{0} … +{1}", string.Join(NameSeparator, head), count - shown);
        }

        // ---------------------------------------------------------------- satırlar

        /// <summary>ÜRETİM ayrıntısı: "iş emri yok · çıktı yok", "{ürün} · çıktı yok" ya da "{ürün} 0/1 → 1/1" (üretici ad sütununda).</summary>
        public static string Production(SlipProduction p)
        {
            if (p == null || p.kind == SlipProductionKind.None || string.IsNullOrEmpty(p.itemType)) return Loc.T("iş emri yok · çıktı yok");
            string item = PlanningBoardData.EquipmentName(p.itemType);
            if (p.kind == SlipProductionKind.NoOutput) return Loc.F("{0} · çıktı yok", item);
            return Loc.F("{0} {1}/{2} → {3}/{2}", item, p.done, p.turns, p.after);
        }

        /// <summary>Saha eşyasının fişteki kısa adı (küçük harf): kit, zırh, EMP hücresi, bakım kiti.</summary>
        public static string ItemWord(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return string.Empty;
            if (kind.StartsWith("kit_", StringComparison.Ordinal)) return Loc.T("kit");
            switch (kind)
            {
                case "armor": return Loc.T("zırh");
                case "emp_cell": return Loc.T("EMP hücresi");
                default: return PlanningBoardData.EquipmentName(kind);
            }
        }

        /// <summary>Kişinin eşyaları " · " ile (kit · zırh · EMP hücresi).</summary>
        public static string Items(List<string> items)
        {
            if (items == null || items.Count == 0) return string.Empty;
            var words = new List<string>(items.Count);
            foreach (var kind in items)
            {
                string w = ItemWord(kind);
                if (!string.IsNullOrEmpty(w)) words.Add(w);
            }
            return string.Join(Separator, words);
        }

        /// <summary>Durum eki (ince): yaralı, yatıyor n, kısıtlı n, kısıtlı · bitti, tecritte n, görev yok n; durum yoksa boş.</summary>
        public static string StateWord(SlipPersonState state, int shifts)
        {
            switch (state)
            {
                case SlipPersonState.Hurt: return Loc.T("yaralı");
                case SlipPersonState.Down: return Loc.F("yatıyor {0}", shifts);
                case SlipPersonState.Restricted: return Loc.F("kısıtlı {0}", shifts);
                case SlipPersonState.RestrictionEnded: return Loc.T("kısıtlı · bitti");
                case SlipPersonState.Isolated: return Loc.F("tecritte {0}", shifts);
                case SlipPersonState.Idle: return Loc.F("görev yok {0}", shifts);
                default: return string.Empty;
            }
        }

        /// <summary>Tabanı alınmış tam sayı (alt başlığın erzak ve tavanı).</summary>
        public static int Floor(double v) => (int)Math.Floor(v + 1e-9);
    }

    /// <summary>
    /// Fişin o anki dildeki satırları, yukarıdan aşağı yüzdeki sırasıyla (Rev6 · S35): başlık satırı (sol/sağ), başlık, alt başlık,
    /// GÖREVLER (SAHA, ÜRETİM, MUTFAK, [GÖZETİM], BOŞTA), ERZAK | İYİLEŞME iki sütunu, UYARILAR, alt satır ve eylem satırı. Düz metin
    /// (zengin metin etiketi yok).
    /// </summary>
    public sealed class HandoverSlipLines
    {
        /// <summary>GÖREVLER satırının türü.</summary>
        public enum DutyKind { Field, Craft, Cook, Watch, Idle }

        /// <summary>GÖREVLER satırı: etiket (SAHA…), adlar (yoksa "—") ve ayrıntı (eşyalar, üretim, dinleme, durum ekleri; boş olabilir).</summary>
        public sealed class Duty
        {
            public DutyKind Kind;
            public string Label = string.Empty, Names = string.Empty, Detail = string.Empty;
        }

        /// <summary>Uyarı satırı: tür, önek (“KAPI ·”), metin ve (ad taşıyan türde) adlar.</summary>
        public sealed class Box
        {
            public SlipWarningKind Kind;
            public string Prefix = string.Empty, Text = string.Empty;
            public readonly List<string> Names = new List<string>();
        }

        public string HeaderLeft = string.Empty, HeaderRight = string.Empty, Title = string.Empty, TitleNext = string.Empty, Subtitle = string.Empty;
        public string DutiesLabel = string.Empty, RationsLabel = string.Empty, HealingLabel = string.Empty, WarningsLabel = string.Empty;
        public readonly List<Duty> Duties = new List<Duty>();
        public string RationsValue = string.Empty, RationsDetail = string.Empty;
        public readonly List<string> Healing = new List<string>();
        public readonly List<Box> Warnings = new List<Box>();
        public string Footer = string.Empty, Action = string.Empty;
    }
}
