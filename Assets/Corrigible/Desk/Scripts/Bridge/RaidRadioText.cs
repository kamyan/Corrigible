using System.Collections.Generic;
using Corrigible.Core;
using UnityEngine;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Telsiz kutusunun cümleleri (SonSalter_TelsizKonusmalari). Yalnız yazar: tahtayı, kaydı ve simülasyonun rastgeleliğini kullanmaz. Aynı
    /// cümlenin birkaç biçimi varsa sırayla döner, art arda aynısı gelmez. Türkçe metin anahtardır, İngilizcesi
    /// <c>Resources/Localization/strings.txt</c>'te.
    /// </summary>
    public static class RaidRadioText
    {
        static readonly Dictionary<string, int> turns = new Dictionary<string, int>();

        /// <summary>Yeni baskın: cümleler baştan döner.</summary>
        public static void Reset() => turns.Clear();

        // Play'e girerken sıra baştan (Enter Play Mode Options açık: domain yeniden yüklenmez)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => Reset();

        static string Pick(string key, params string[] forms)
        {
            turns.TryGetValue(key, out int i);
            turns[key] = i + 1;
            return forms[i % forms.Length];
        }

        /// <summary>Kişi adları çevrilmez, Türkçe büyük harf kuralına da girmez: “IRIS” (“IRİS” değil). Zaten büyük harfli metin aynı kalır.</summary>
        public static string Name(string s) => (s ?? string.Empty).ToUpperInvariant();

        /// <summary>Başlıkta konuşan: kişinin adı; kişisiz kadroda rolün adı oyunun diliyle büyür (“TEKNİSYEN”).</summary>
        public static string Speaker(Baskin.Unit u) =>
            u == null ? string.Empty : !string.IsNullOrEmpty(u.PersonName) ? u.PersonName : DeskText.Upper(RaidRadioNews.Called(u));

        /// <summary>Makine satırında birimin büyük harfli adı: kişi (sızmacı da) değişmez kültürle, kişisiz kadro ve ekipman oyunun diliyle,
        /// makine saha günlüğündeki adıyla.</summary>
        public static string Upper(Baskin.Unit u)
        {
            if (u == null) return string.Empty;
            if (!string.IsNullOrEmpty(u.PersonName)) return Name(u.PersonName);
            return u.Side == 'p' ? DeskText.Upper(RaidRadioNews.Called(u)) : RaidFieldLogText.NameOf(u);
        }

        // ---------- Satırlar ----------
        static RadioLine Order(string text) => new RadioLine { Voice = RadioVoice.Order, Head = Loc.T("KOMUTA   /   GİDEN"), Text = text };
        static RadioLine Team(string who, string text) => new RadioLine { Voice = RadioVoice.Team, Head = Loc.F("{0}   /   GELEN", Name(who)), Text = text };

        // ---------- Turuncu: oyuncunun emri ----------
        /// <summary>Yürüyüş. <paramref name="threatened"/>: durduğu kare bir makinenin hedefiydi, gittiği değil.</summary>
        public static RadioLine Move(string name, string cell, bool threatened, bool escape) => Order(
            threatened ? Loc.F("{0}, çık oradan! {1}.", name, RaidCellText.To(cell))
            : escape ? Loc.F("{0}, {1} koş.", name, RaidCellText.To(cell))
            : Pick("move", Loc.F("{0}, {1} geç.", name, RaidCellText.To(cell)), Loc.F("{0}, {1} ilerle.", name, RaidCellText.To(cell))));

        /// <summary>Yetenek: <c>armedAbility</c> (sabotaj, emp, kanca, dinamit, duman ya da kasadan ikmal alma).</summary>
        public static RadioLine Ability(string name, string ability, string cell) => Order(ability switch
        {
            Baskin.CrateAbility => Loc.F("{0}, kasayı al.", name),
            "sabotaj" => Loc.F("{0}, sabotaj. Hedef {1}.", name, cell),
            "emp" => Loc.F("{0}, EMP. Hedef {1}.", name, cell),
            "dinamit" => Loc.F("{0}, dinamiti koy. Hedef {1}.", name, cell),
            "duman" => Loc.F("{0}, sis at. Hedef {1}.", name, cell),
            "kanca" => Loc.F("{0}, kancayı at. Hedef {1}.", name, cell),
            _ => Loc.F("{0}, {1}.", name, DeskText.Lower(RaidDataSource.AbilityName(ability, false), DeskFormat.Lang)),
        });

        /// <summary>Hamle ve ekipman: <c>KipKind</c>. <paramref name="other"/>: taşınan ya da yükü alan kişi; <paramref name="label"/>: hamlenin
        /// karttaki adı (kendi cümlesi olmayan eylemde: havla, getir, komut).</summary>
        public static RadioLine Action(string name, string kind, string cell, string other, string label) => Order(kind switch
        {
            Baskin.ActAmbush => Loc.F("{0}, pusuya yat.", name),
            Baskin.ActRush => Loc.F("{0}, koşu darbesi. Hedef {1}.", name, cell),
            Baskin.ActCarry => Loc.F("{0}, {1} sende. Taşı.", name, other),
            Baskin.ActDrop => Loc.F("{0}, {1} burada kalsın. Bırak.", name, other),
            Baskin.ActThrow => Loc.F("{0}, yükü at. {1} tutacak.", name, other),
            Baskin.ActJoint => Loc.F("{0}, kepengi kaldır.", name),
            Baskin.ActVent => Loc.F("{0}, menfezden geç.", name),
            Baskin.ActWire => Loc.F("{0}, tel çek. {1}.", name, cell),
            Baskin.ActPlank => Loc.F("{0}, kalas kur. {1}.", name, cell),
            Baskin.ActCharge => Loc.F("{0}, duvarı yık. {1}.", name, cell),
            Baskin.ActTurret => Loc.F("{0}, tareti kur. {1}.", name, cell),
            Baskin.ActDecoy => Loc.F("{0}, yemi sal.", name),
            Baskin.ActWinch => Loc.F("{0}, vinci kur. {1}.", name, cell),
            Baskin.ActClamp => Loc.F("{0}, kelepçele. Hedef {1}.", name, cell),
            _ => Loc.F("{0}, {1}.", name, DeskText.Lower(label ?? string.Empty, DeskFormat.Lang)),
        });

        public static RadioLine Gate(string name) => Order(Loc.F("{0}, çık.", name));
        public static RadioLine Undo() => Order(Loc.T("Düzeltiyorum. Bekle."));
        public static RadioLine Retreat() => Order(Loc.T("Çekilin! Herkes kapıya."));

        /// <summary>EMRİ İLET: sıra makinelerde.</summary>
        public static RadioLine TurnOver(bool escape) => Order(escape
            ? Pick("over.escape", Loc.T("Durmayın. Kapıya yaklaşın."), Loc.T("Az kaldı. Dayanın."))
            : Pick("over", Loc.T("Siperde kalın."), Loc.T("Yerinizi koruyun."), Loc.T("Kımıldamayın, geliyorlar.")));

        // ---------- Yeşil: sahadaki ekip ----------
        public static RadioLine Ready(string squad, bool defense) => Team(squad, defense ? Loc.T("Mevzideyiz. Gelsinler.") : Loc.T("İçerideyiz. Emrini bekliyoruz."));
        public static RadioLine Fell(string who, string name) => Team(who, Loc.F("{0} düştü!", name));
        public static RadioLine StationLost(string who, int left) => Team(who, left == 1 ? Loc.T("Tek istasyon kaldı.")
            : left == 2 ? Loc.T("İki hat kaldı. Üçü de giderse kopuyoruz.") : Loc.T("İstasyonu kaybettik."));
        public static RadioLine CargoTaken(string who) => Team(who, Loc.T("Kasa bende. Çıkıyoruz."));
        public static RadioLine CargoDropped(string who) => Team(who, Loc.T("Kasa yerde!"));
        public static RadioLine TargetDown(string who, bool last) => Team(who, last ? Loc.T("Hedef tamam. Çıkışa!") : Loc.T("Hedef tamam."));
        public static RadioLine MachineDown(string who, string machine, int count) =>
            Team(who, count > 1 ? Loc.F("{0} makine birden düştü.", count) : Loc.F("{0} düştü.", machine));
        public static RadioLine Hurt(string who, int hp) => Team(who, hp <= 1 ? Loc.T("Ağır yaralıyım.") : Loc.T("Vuruldum. Ayaktayım."));
        public static RadioLine PlateHeld(string who) => Team(who, Loc.T("Plaka tuttu."));
        public static RadioLine Locked(string who) => Team(who, Loc.T("Kilitlendim. Kımıldayamıyorum."));
        public static RadioLine StationHurt(string who) => Team(who, Loc.T("İstasyon hasar aldı."));
        public static RadioLine MachineHurt(string who) => Team(who, Loc.T("İsabet. Hâlâ çalışıyor."));
        public static RadioLine Armored(string who) => Team(who, Loc.T("Zırhlı. İşlemedi."));
        /// <summary>Sessiz evre. "Herkes ayakta" yalnız kimse düşmemişken (<paramref name="allUp"/>); düşen varsa hep ilk söyleyiş.</summary>
        public static RadioLine Quiet(string who, bool allUp = true) => Team(who, allUp
            ? Pick("quiet", Loc.T("Hasar yok. Emrini bekliyoruz."), Loc.T("Herkes ayakta. Seni dinliyoruz."))
            : Loc.T("Hasar yok. Emrini bekliyoruz."));

        /// <summary>
        /// Oyuncu uzun durunca (ilk saatler planı, aşama 2; 90 saniye) sıradaki işi olan kişinin tek cümlesi: gördüğünü söyler, ne yapılacağını
        /// değil. <paramref name="other"/>: yerdeki ya da kepenkte bekleyen kişinin adı. İşi olmayana satır yok (null).
        /// </summary>
        public static RadioLine Waiting(string who, RaidJob job, string other, bool loot, bool carries, bool barricade)
        {
            string text = job switch
            {
                RaidJob.Rescue => Loc.F("{0} hâlâ yerde.", other),
                RaidJob.Loot => Loc.T("Kasanın başındayım."),
                RaidJob.Cargo => Loc.T("Kasa ortada kaldı."),
                RaidJob.Drop => Loc.T("Ellerim dolu."),
                RaidJob.Step => Loc.T("Burada durmamalıyım."),
                RaidJob.Exit => Loc.T("Kapının önündeyim."),
                RaidJob.Gate => carries ? Loc.T("Kasa bende, kapıya gidelim mi?") : Loc.T("Kapı açık. Burada işimiz bitti."),
                RaidJob.Strike => Loc.T("Makine menzilimde."),
                RaidJob.Joint => Loc.F("{0} kepengi tutuyor.", other),
                RaidJob.Approach => loot ? Loc.T("Kasayı buradan görüyorum.") : Loc.T("Sunucu hâlâ çalışıyor."),
                RaidJob.Place => barricade ? Loc.T("Daha gelmediler. İstasyonlar açıkta.") : Loc.T("Buradan makineye yetişemiyorum."),
                RaidJob.Gear => Loc.T("Ekipmanım hâlâ çantada."),
                RaidJob.Dodge => Loc.T("Bana nişan aldılar."),
                RaidJob.Order => Loc.T("Biz hazırız."),
                _ => null,
            };
            return text == null ? null : Team(who, text);
        }

        /// <summary>Komuta odasına dönüş. <paramref name="who"/>: son çıkan (yoksa ayaktaki ilk) kişi; <paramref name="home"/>: ayakta
        /// dönenler; <paramref name="carried"/>: taşınanlar; <paramref name="lost"/>: dönmeyenler. Kimse dönmediyse kadronun adıyla
        /// "Cevap yok." ve dalga düz.</summary>
        public static RadioLine Return(string squad, string who, int home, IReadOnlyList<string> carried, IReadOnlyList<string> lost, bool won, bool defense)
        {
            if (home == 0)
            {
                var silence = Team(squad, Loc.T("Cevap yok."));
                silence.Silent = true;
                return silence;
            }
            if (lost.Count > 1) return Team(who, Loc.F("{0} ve {1} gelmiyor. Dönüyorum.", lost[0], lost[1]));
            if (lost.Count == 1) return Team(who, home == 1 ? Loc.F("{0} gelmiyor. Dönüyorum.", lost[0]) : Loc.F("{0} gelmiyor. Dönüyoruz.", lost[0]));
            if (carried.Count > 0) return Team(who, home == 1 ? Loc.F("{0} sırtımda. Dönüyorum.", carried[0]) : Loc.F("{0} sırtımızda. Dönüyoruz.", carried[0]));
            if (!won) return Team(who, Loc.T("Olmadı. Dönüyoruz."));
            if (defense) return Team(who, Loc.T("Tuttuk. Eve dönüyoruz."));
            return Team(who, home == 1 ? Loc.T("Çıktım. Eve dönüyorum.") : home == 2 ? Loc.T("İkimiz de çıktık. Eve dönüyoruz.") : Loc.T("Üçümüz de çıktık. Eve dönüyoruz."));
        }

        // ---------- Kırmızı: makineler ----------
        /// <summary>Sırası gelen makine: “1 · ROBOT / HAREKET”, “VURUŞ → İSTASYON C1”. <paramref name="intent"/>:
        /// <see cref="RaidInspectText.IntentName"/>; <paramref name="aimed"/>: hedefi, büyük harfle (<see cref="RaidFieldLogText.Machine.Aimed"/>).</summary>
        public static RadioLine Machine(int order, string name, string intent, string aimed, bool cut) => new RadioLine
        {
            Voice = RadioVoice.Machine,
            Head = Loc.F("{0} · {1}   /   HAREKET", order, name),
            Text = cut ? Loc.T("BOŞA GİTTİ") : Loc.F("{0} → {1}", DeskText.Upper(intent), aimed),
        };

        public static string Hit(int damage) => Loc.F("−{0}", damage);

        /// <summary>Hareket satırının harf sınırı: kişi kartının yanında daralan kutuda en küçük puntoyla bir satır.</summary>
        const int MovesLength = 44;

        /// <summary>Makinelerin yer değiştirmesi: “DRON F5 · ROBOT C4 · DRON C3”. En çok beşi ve bir satır kadarı yazılır, gerisi “+2”.</summary>
        public static RadioLine Moves(IReadOnlyList<(string name, string cell)> moved)
        {
            var parts = new List<string>();
            string dot = Loc.T(" · "); int length = 0;
            foreach (var (name, cell) in moved)
            {
                string next = Loc.F("{0} {1}", name, cell);
                length += next.Length + dot.Length;
                // En çok beş ad, kutunun bir satırı kadar; kalanı sayı ("+2") olur
                if (parts.Count == 5 || parts.Count > 0 && length + 2 > MovesLength) break;
                parts.Add(next);
            }
            if (moved.Count > parts.Count) parts.Add(Loc.F("+{0}", moved.Count - parts.Count));
            return new RadioLine { Voice = RadioVoice.Machine, Head = Loc.T("MAKİNELER   /   HAREKET"), Text = string.Join(dot, parts) };
        }
    }
}
