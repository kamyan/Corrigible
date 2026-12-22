using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>İLK KEZ notunun okuduğu durum (<see cref="FirstTimeNotes"/> her karede doldurur; yalnız okunur).</summary>
    public sealed class FirstTimeContext
    {
        public Simulation Sim;
        /// <summary>Açık baskın tahtası (yoksa null).</summary>
        public Baskin.BState Raid;
        /// <summary>Rehberin eski dört "ilk kez" notunun koşulları (<see cref="PlanningTutorialFlow.FirstNotes"/>: düşen uzman, uyanma, olay, yük).</summary>
        public PlanningTutorialContext Legacy = new PlanningTutorialContext();
        /// <summary>Kapı: aday grubu bekliyor, kamera kabul tezgâhında; olay tutanağı ve sunucu ödülü kapının çekmecesinde ya da elde.</summary>
        public bool GroupWaiting, AtCounter, EventAtDoor, EventInHand, RewardAtDoor, RewardInHand;
    }

    /// <summary>Bir İLK KEZ notu: kimlik, yeri (baskın ya da masa), koşulu, başlığı, metni ve işaret ettiği yer (yoksa null).</summary>
    public sealed class FirstTimeEntry
    {
        public string Id;
        /// <summary>Baskın tahtasında açılır (değilse masada).</summary>
        public bool Raid;
        /// <summary>Rehberin eski "ilk kez" notu (<see cref="PlanningTutorialFlow.FirstNotes"/>): rehberli ilk baskında da açılır, tur sınırı yok.</summary>
        public bool Legacy;
        /// <summary>Açıkken koşul her seçimde yeniden okunur; tutmazsa not görülmeden kapanır (kuşatmaya karar verildi, konum tehdidi kalktı:
        /// metni artık olmayan bir durumu anlatmasın; inceleme, Ö7).</summary>
        public bool Live;
        public Func<FirstTimeContext, bool> When;
        public Func<FirstTimeContext, string> Title, Body;
        public Func<FirstTimeContext, TutorialTargetSpec> Target;

        /// <summary>İşaret edilen yer (yoksa ya da okunamazsa null).</summary>
        public TutorialTargetSpec TargetFor(FirstTimeContext c)
        {
            if (Target == null || c?.Sim == null) return null;
            try { return Target(c); }
            catch (Exception) { return null; }
        }

        public bool Holds(FirstTimeContext c)
        {
            if (c?.Sim == null || Raid && c.Raid == null) return false;
            try { return When(c); }
            catch (Exception) { return false; }
        }
    }

    /// <summary>
    /// İLK KEZ notlarının kataloğu (21 Aralık 2026, Docs/OGRETICI-TASARIMI.md §5, Ö-K6 "hepsi"): oyunda bir şey ilk kez görülünce bir kez çıkan
    /// not. Baskında: rehberin eski dört notu (Ö-K9), görev türü, telsiz istasyonu, kaçış, her makine türü, her bölge olayı ve özelliği, odanın
    /// nesneleri (donanım, kepenk, büyük sandık, menfez, kopya dolabı, soğutma ünitesi, elektrikli kanal, çatlak duvar), YZ önlemi, sızmacı ve
    /// savunma. Masada: kapıya gelenler ve işlemleri (aday grubu, tezgâh, olay tutanağı, karar, sunucu ödülü), harita olayları (kuşatma,
    /// tehdit kademesi, YZ önlemi) ve son aşamalar (İFŞA, konumun çözülmesi, son şalterin mührü, açık hat). Sıra önceliktir. Metinler
    /// çoğunlukla oyunun kendi tablolarından (makine, olay ve özellik açıklamaları, kartların satırları); eksikler strings.txt'e eklendi.
    /// Rehberin konu adımları (olay, karar, kapı, damga, İFŞA) buraya taşındı: metinleri aynı satırlardır.
    /// </summary>
    public static class FirstTimeCatalog
    {
        /// <summary>Kampanyada açılan bölge olayları (tesis olayları ve Mars'ın yörüngesi; eski olaylar yalnız kapalı denge bayraklarıyla gelir).</summary>
        public static readonly string[] LiveEvents =
            { "katar", "kereste", "bulut", "bolme", "koridor", "varil", "oluk", "kabin", "robotkol", "istif", "yuruyenyol", "yalpa", "yorunge" };

        static readonly string LabelHover = Loc.N("ÜSTÜNE GEL"), LabelLook = Loc.N("BAK"), LabelCrate = Loc.N("KASA"), LabelExit = Loc.N("ÇIKIŞ");

        // Baskın: oyunun var olan satırları
        static readonly string StationBody = Loc.N("Tur sınırı yok. Üç telsiz istasyonu da yıkılırsa ya da bütün uzmanlar düşerse baskın kaybedilir.");
        static readonly string LootBody = Loc.N("İkmal kasasını herhangi bir uzmanla bitişik kareden aç; sonra bütün ekip girişten çıkmalı.");
        // Notun metni tam cümle (Ek5-S118 a: bir-üç cümle); tahtanın üzerine gelme satırları noktasızdır, onlar kullanılmaz
        static readonly string TargetBody = Loc.N("Hedef dolabı kırılınca kaçış başlar: bütün ekip girişten çıkmalı.");
        static readonly string CoreBody = Loc.N("Çekirdek kırılınca kaçış başlar: bütün ekip girişten çıkmalı.");
        static readonly string EscapeBody = Loc.N("Kaçış başladı: bütün ekip girişten çıkmalı. Kapıya gelen kişi kartın Çık satırıyla tesisten çıkar.");
        static readonly string CableBody = Loc.N("Üstünden yürünür; üstüne itilen ya da çekilen birim 1 hasar alır.");
        static readonly string CrackBody = Loc.N("Duvar çatladı: bir vuruş daha onu yıkar.");
        static readonly string DefenseBody = Loc.N("Savunma · barikat: odanın ilk turu makinesizdir; ekibi yerleştir, engel kur.");
        // Baskın: yeni satırlar (21 Aralık 2026)
        static readonly string ShutterBody = Loc.N("Ağır kepengi iki kişi aynı tur bitişik karelerden kaldırır. Kalkan kepenk açık kalır; makineler de geçer.");
        static readonly string BigCrateBody = Loc.N("Büyük sandığı iki kişi aynı tur bitişik karelerden açar. Baskın kazanılırsa ek metal ve devre getirir.");
        static readonly string VentBody = Loc.N("Her kişi menfezden öbür uca geçer: yürüyüş sayılır, yeteneği kalır. Menfez ucuna yürüyen de aynı tur geçer.");
        static readonly string SpawnerBody = Loc.N("Makineler kopya dolabının yanındaki kırmızı halkalı karelerde uyanır. Dolap kırılınca oradan makine uyanmaz.");
        static readonly string CoolerBody = Loc.N("Kırılan soğutma ünitesi patlar: dört yanındaki herkes 1 hasar alır.");
        static readonly string TurncoatBody = Loc.N("Sahadaki bir uzman taraf değiştirdi: artık makinelerle birlikte. Onu tahtada yere indirirsen dönüşte tecritte kararını bekler; ayakta kalır ya da tahtadan düşerse kaybedilir.");
        static readonly string CounterRaidBody = Loc.N("YZ'nin öğrendiği önlem bu odada. İşaretli karenin üstüne gel: kart neyin değiştiğini yazar.");
        static readonly string TurncoatTitle = Loc.N("TARAF DEĞİŞTİRDİ");

        // Masa: rehberin konu adımlarının metinleri (aynı satırlar)
        static readonly string EventTitle = Loc.N("OLAY TUTANAĞI"), EventBody = Loc.N("Kapı çaldı, teleks OLAY satırını bastı: tutanak kapının çekmecesine bırakıldı, çekmecenin lambası yanıyor. KAPI tuşuyla kapıya dön, çekmeceyi aç ve tutanağı al. Karar verilmeden devir fişi basılmaz: şalterin plakası “olay bekliyor” der.");
        static readonly string DecideTitle = Loc.N("SATIR SEÇ, KARARA BAĞLA"), DecideBody = Loc.N("Her satırın bedeli yanında, bilinen riski altında yazar. GÜVENLİ etiketli satır her durumda açıktır ama bedelsiz değildir. Bir satır seç (1–3) ve KARAR kutusuna bas; Esc tutanağı çekmeceye geri koyar. Karar çekmeceye konunca yanındaki şalteri çekip dışarıya bildir.");
        static readonly string DoorTitle = Loc.N("KAPIDA ADAYLAR"), DoorBody = Loc.N("Teleks KAPI satırını bastı. KAPI tuşuyla kapıya dön, inik tezgâha tıkla. Karar vermezsen grup birkaç vardiya sonra gider.");
        static readonly string StampTitle = Loc.N("KARTI OKU, DAMGALA"), StampBody = Loc.N("Şüphe satırı kim olabileceğini, altındakiler getirdiğini yazar; getirdiği kit ve zırh onunla kalır. En çok birini al: KABUL bir karta, GERİ ÇEVİR fişe. Sığınak doluysa önce fişte yollanacak kişiyi işaretle; {0} erzak yolluk götürür.");
        static readonly string ExposureTitle = Loc.N("İFŞA VE İZLER");
        // Masa: yeni satırlar (21 Aralık 2026)
        static readonly string RewardTitle = Loc.N("KAPI · SUNUCU ÖDÜLÜ");
        static readonly string RewardBody = Loc.N("Sunucu kanadı alındı: ödül kâğıdı kapının çekmecesinde. KAPI tuşuyla kapıya dön, kâğıdı al; tarif ya da kazanımdan birini seç (1–2, Enter). Seçilmeden yeni baskın emri verilmez.");
        static readonly string SiegeTitle = Loc.N("KUŞATMA");
        static readonly string SiegeBody = Loc.N("Alarm eşiğe vardı: YZ son geri alınan kanadı kuşattı. Sonraki vardiya haritada o kanadın fişini aç: SAVUN ile savunma baskınına çık ya da BIRAK. O vardiya başka baskın emri verilmez.");
        /// <summary>Kapanışta başlayan kuşatmanın kararı başlayan vardiyadadır (<c>Simulation.SiegeDecisionDue</c>; inceleme, Ö7).</summary>
        static readonly string SiegeNowBody = Loc.N("Alarm eşiğe vardı: YZ son geri alınan kanadı kuşattı. Bu vardiya haritada o kanadın fişini aç: SAVUN ile savunma baskınına çık ya da BIRAK. Bu vardiya başka baskın emri verilmez.");
        static readonly string TierBody = Loc.N("{0} bölge özgür: YZ sertleşti. Kademeyi görev fişinin TEHDİT satırı yazar.");
        static readonly string CounterTitle = Loc.N("YZ ÖNLEMİ");
        static readonly string CounterBody = Loc.N("YZ baskınlarda en sık kullandığın yolu saydı ve ona karşı bir önlem öğrendi. Görev fişinin ÖNLEM satırı önlemi yazar; üstüne gelince ayrıntısı çıkar.");
        static readonly string LocationTitle = Loc.N("KONUM ÇÖZÜLDÜ");
        static readonly string SealTitle = Loc.N("MÜHÜR KIRILDI"), SealBody = Loc.N("Mühür kırıldı: şalter kesilen son hattı açar. Bu karar geri alınmaz.");
        static readonly string MarsTitle = Loc.N("AÇIK HAT · FİNAL");

        public static readonly IReadOnlyList<FirstTimeEntry> Raid = BuildRaid();
        public static readonly IReadOnlyList<FirstTimeEntry> Desk = BuildDesk();
        public static IEnumerable<FirstTimeEntry> All => Raid.Concat(Desk);

        static Func<FirstTimeContext, string> Text(string key) => _ => Loc.T(key);
        static Func<FirstTimeContext, string> Upper(Func<string> name) => _ => DeskText.Upper(name());
        static TutorialTargetSpec Tile(int x, int y, string label) => new TutorialTargetSpec { Tile = new Baskin.Pt(x, y), Label = Loc.T(label) };
        static TutorialTargetSpec Tile(Baskin.Pt? p, string label) => p is Baskin.Pt t ? Tile(t.X, t.Y, label) : null;
        static TutorialTargetSpec Anchor(string anchor) => new TutorialTargetSpec { Anchor = anchor, Label = Loc.T(LabelLook) };

        /// <summary>Tahtada koşulu tutan ilk kare (satır satır).</summary>
        static Baskin.Pt? Find(Baskin.BState B, Func<Baskin.Cell, int, int, bool> match)
        {
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                    if (match(Baskin.CellAt(B, x, y), x, y)) return new Baskin.Pt(x, y);
            return null;
        }
        static Baskin.Unit Machine(Baskin.BState B, string type) =>
            Baskin.Alive(B, 'e').Where(u => !Baskin.IsTurncoat(u) && u.Type == type).OrderBy(u => u.Id).FirstOrDefault();
        static Baskin.Pt? Target(Baskin.BState B) => Find(B, (c, _, _) => c.O != null && Baskin.IsTarget(c.O.K));
        static bool Attack(Baskin.BState B) => !Baskin.IsDefense(B);

        static FirstTimeEntry Legacy(string id)
        {
            var n = PlanningTutorialFlow.FirstNotes.Single(s => s.Id == id);
            return new FirstTimeEntry
            {
                Id = id, Raid = true, Legacy = true, When = c => n.Topic(c.Legacy),
                Title = _ => PlanningTutorialFlow.TitleText(n), Body = c => PlanningTutorialFlow.BodyText(n, c.Sim),
            };
        }

        /// <summary>Notun kâğıdına sığmayan olay metinlerinin kısası (en çok üç cümle, dört satır); tam metni karenin üstüne gelme kartı yazar.</summary>
        static readonly Dictionary<string, string> ShortEvents = new Dictionary<string, string>
        {
            ["istif"] = Loc.N("Vinç çift turların sonunda işaretli konteyneri öbür işaretli yere indirir. Oradaki birim 1 hasar alır ve itilir."),
            ["kereste"] = Loc.N("Alev ya da patlama değen kereste bir tur sonra yanıp yok olur. Yığın siperdir; sabotaj, koşu darbesi, çarpma, dinamit ve EMP onu tutuşturmaz."),
        };

        static IReadOnlyList<FirstTimeEntry> BuildRaid()
        {
            var list = new List<FirstTimeEntry>
            {
                Legacy("firstDown"),
                new FirstTimeEntry { Id = "firstDefense", Raid = true, When = c => Baskin.IsDefense(c.Raid),
                    Title = Text("SAVUNMA"), Body = Text(DefenseBody), Target = _ => Anchor(TutorialTargets.RaidTurns) },
                new FirstTimeEntry { Id = "firstTurncoat", Raid = true, When = c => c.Raid.Units.Any(u => Baskin.IsTurncoat(u) && Baskin.OnBoard(u)),
                    Title = Text(TurncoatTitle), Body = Text(TurncoatBody),
                    Target = c => c.Raid.Units.Where(u => Baskin.IsTurncoat(u) && Baskin.OnBoard(u)).Select(u => Tile(u.X, u.Y, LabelHover)).FirstOrDefault() },
                new FirstTimeEntry { Id = "firstStation", Raid = true, When = c => Baskin.Stations(c.Raid).Count > 0,
                    Title = Upper(() => Loc.T(Baskin.ObjNames[Baskin.StationKind])), Body = Text(StationBody),
                    Target = c => Baskin.Stations(c.Raid).Select(s => Tile(s.X, s.Y, LabelLook)).FirstOrDefault() },
                new FirstTimeEntry { Id = "firstLoot", Raid = true, When = c => Baskin.IsLoot(c.Raid) && !c.Raid.Escape && Target(c.Raid) != null,
                    Title = Text(LabelCrate), Body = Text(LootBody), Target = c => Tile(Target(c.Raid), LabelCrate) },
                new FirstTimeEntry { Id = "firstServer", Raid = true,
                    When = c => Attack(c.Raid) && !Baskin.IsLoot(c.Raid) && !c.Raid.IsCore && !c.Raid.Escape && Target(c.Raid) != null,
                    Title = Upper(() => Loc.T(Baskin.ObjNames["node"])), Body = Text(TargetBody), Target = c => Tile(Target(c.Raid), LabelLook) },
                new FirstTimeEntry { Id = "firstCore", Raid = true, When = c => c.Raid.IsCore && !c.Raid.Escape && Target(c.Raid) != null,
                    Title = Upper(() => Loc.T(Baskin.ObjNames["core"])), Body = Text(CoreBody), Target = c => Tile(Target(c.Raid), LabelLook) },
                Legacy("firstWake"),
                Legacy("firstHazard"),
            };
            foreach (var id in LiveEvents)
            {
                string ev = id;
                list.Add(new FirstTimeEntry
                {
                    Id = "ev:" + ev, Raid = true, When = c => c.Raid.Ev?.Id == ev,
                    Title = Upper(() => Loc.T(Baskin.RegionEvents[ev].Name)),
                    Body = _ => ShortEvents.TryGetValue(ev, out var key) ? Loc.T(key) : Loc.T(Baskin.RegionEvents[ev].Desc),
                });
            }
            list.Add(Legacy("firstCarrier"));
            list.Add(new FirstTimeEntry { Id = "firstEscape", Raid = true, When = c => c.Raid.Escape && Baskin.GateTiles(c.Raid).Count > 0,
                Title = Text(LabelExit), Body = Text(EscapeBody), Target = c => Tile(Baskin.GateTiles(c.Raid).FirstOrDefault(), LabelExit) });
            // Makine türleri (imza makineleri dahil): tahtada ilk görülüş
            foreach (var type in Baskin.UnitTypes.Values.Where(t => t.Side == 'e').Select(t => t.Id).ToArray())
            {
                string t = type;
                list.Add(new FirstTimeEntry
                {
                    Id = "m:" + t, Raid = true, When = c => Machine(c.Raid, t) != null,
                    Title = Upper(() => Baskin.UnitTypes[t].Name), Body = _ => Baskin.UnitTypes[t].Desc,
                    Target = c => Machine(c.Raid, t) is Baskin.Unit u ? Tile(u.X, u.Y, LabelHover) : null,
                });
            }
            // Odanın nesneleri: donanım (türüne göre), kepenk, büyük sandık, menfez, kopya dolabı, soğutma ünitesi, elektrikli kanal, çatlak duvar
            foreach (var kind in new[] { "pano", "anten", "vana" })
            {
                string k = kind;
                list.Add(new FirstTimeEntry
                {
                    Id = "dev:" + k, Raid = true,
                    // Savunmada donanım kırılınca etkisi yok (Baskin.HurtObj): not yalnız saldırıda
                    When = c => Attack(c.Raid) && c.Raid.Room?.Device == k && c.Raid.Room.DeviceAt is Baskin.Pt p && Baskin.CellAt(c.Raid, p.X, p.Y).O?.K == k,
                    Title = Upper(() => Loc.T(Baskin.ObjNames[k])), Body = c => FacilityRaidText.DeviceEffect(k, c.Sim.B),
                    Target = c => Tile(c.Raid.Room.DeviceAt, LabelHover),
                });
            }
            list.Add(new FirstTimeEntry { Id = "firstShutter", Raid = true,
                When = c => c.Raid.Room?.Shutter is Baskin.Pt s && Baskin.CellAt(c.Raid, s.X, s.Y).Shutter && Baskin.CellAt(c.Raid, s.X, s.Y).T == "wall",
                Title = Upper(() => Loc.T("Ağır kepenk")), Body = Text(ShutterBody), Target = c => Tile(c.Raid.Room.Shutter, LabelHover) });
            list.Add(new FirstTimeEntry { Id = "firstBigCrate", Raid = true,
                When = c => Attack(c.Raid) && !c.Raid.CrateOpen && c.Raid.Room?.BigCrate is Baskin.Pt s && Baskin.CellAt(c.Raid, s.X, s.Y).Crate,
                Title = Upper(() => Loc.T("Büyük sandık")), Body = Text(BigCrateBody), Target = c => Tile(c.Raid.Room.BigCrate, LabelHover) });
            list.Add(new FirstTimeEntry { Id = "firstVent", Raid = true,
                When = c => c.Raid.Room != null && c.Raid.Room.Vents.Count == 2 && c.Raid.Room.Vents.All(v => Baskin.CellAt(c.Raid, v.X, v.Y).Vent > 0 && Baskin.CellAt(c.Raid, v.X, v.Y).T != "wall"),
                Title = Upper(() => Loc.T("Menfez")), Body = Text(VentBody), Target = c => Tile(c.Raid.Room.Vents[0], LabelHover) });
            // Savunmada dalgalar kapıdan girer, kopya dolabından uyanma yok
            list.Add(new FirstTimeEntry { Id = "firstSpawner", Raid = true, When = c => Attack(c.Raid) && Find(c.Raid, (x, _, _) => x.O?.K == "spawner") != null,
                Title = Upper(() => Loc.T(Baskin.ObjNames["spawner"])), Body = Text(SpawnerBody),
                Target = c => Tile(Find(c.Raid, (x, _, _) => x.O?.K == "spawner"), LabelLook) });
            list.Add(new FirstTimeEntry { Id = "firstCooler", Raid = true, When = c => Find(c.Raid, (x, _, _) => x.O?.K == "cool") != null,
                Title = Upper(() => Loc.T(Baskin.ObjNames["cool"])), Body = Text(CoolerBody),
                Target = c => Tile(Find(c.Raid, (x, _, _) => x.O?.K == "cool"), LabelLook) });
            list.Add(new FirstTimeEntry { Id = "firstCable", Raid = true, When = c => Find(c.Raid, (x, _, _) => x.T == "cable") != null,
                Title = Upper(() => Loc.T("Elektrikli kanal")), Body = Text(CableBody),
                Target = c => Tile(Find(c.Raid, (x, _, _) => x.T == "cable"), LabelLook) });
            list.Add(new FirstTimeEntry { Id = "firstCrack", Raid = true, When = c => Find(c.Raid, (_, x, y) => Baskin.WallHitsLeft(c.Raid, x, y) > 0) != null,
                Title = Upper(() => Loc.T("Çatlak duvar")), Body = Text(CrackBody),
                Target = c => Tile(Find(c.Raid, (_, x, y) => Baskin.WallHitsLeft(c.Raid, x, y) > 0), LabelHover) });
            // YZ önlemi tahtada: civatalı makine, çift cidar ya da koku yayıcı
            list.Add(new FirstTimeEntry { Id = "firstCounterRaid", Raid = true, When = c => CounterAt(c.Raid) != null,
                Title = Text(CounterTitle), Body = Text(CounterRaidBody), Target = c => Tile(CounterAt(c.Raid), LabelHover) });
            // Bölge özellikleri (emirdeki Traits). Kademenin getirdikleri ("kopya", "guclu") tabloda değil; onları kademe notu anlatır (Tier)
            foreach (var trait in GameData.Regions.Select(r => r.Trait).Where(t => t != null && Baskin.RegionTraits.ContainsKey(t)).Distinct().ToArray())
            {
                string t = trait;
                list.Add(new FirstTimeEntry
                {
                    Id = "tr:" + t, Raid = true, When = c => c.Raid.Params?.Traits?.Contains(t) == true,
                    Title = Upper(() => Loc.T(Baskin.RegionTraits[t].Name)), Body = _ => Loc.T(Baskin.RegionTraits[t].Desc),
                });
            }
            return list;
        }

        static Baskin.Pt? CounterAt(Baskin.BState B)
        {
            var bolted = B.Units.FirstOrDefault(u => Baskin.OnBoard(u) && u.Side == 'e' && Baskin.Bolted(B, u));
            if (bolted != null) return new Baskin.Pt(bolted.X, bolted.Y);
            return Find(B, (c, x, y) => c.O?.K == "yayici" || Baskin.IsDoubleWall(B, x, y));
        }

        /// <summary>Tehdit kademesi: kademeye ilk varış (başlık haritanın TEHDİT satırının üzerine gelme başlığı, gövde kademenin etkisiyle).</summary>
        static FirstTimeEntry Tier(int tier) => new FirstTimeEntry
        {
            Id = "firstTier" + tier, When = c => c.Sim.MaxTier >= tier && c.Sim.Tier >= tier, Title = c => Loc.F("TEHDİT · {0}/{1}", tier, c.Sim.MaxTier),
            Body = c => Loc.F("{0} {1}", Loc.F(TierBody, c.Sim.S.Liberation.Regions.Count(r => r.Completed)), RaidDataSource.TierText(tier)),
            Target = _ => Anchor(TutorialTargets.DeskMap),
        };

        /// <summary>Rehberin İFŞA adımının metni (sahadaki sızmacı açıkken köpek ve EMP satırıyla; iki satır da tabloda).</summary>
        static string ExposureText(Balance b) => b.infiltratorFieldEnabled
            ? Loc.F("YZ ALARMI'nın sağındaki İFŞA kutusu YZ'nin seni ne kadar bildiğini sayar. Bir iz şüphedir, iki iz güçlü kanıttır; görmezden gelinen iz ifşayı artırır. Sahada köpeğin hırlaması ve EMP sonrası kilitlenme şüphe uyandırır; insanlarda da görülebilir. İfşa {0} olunca KONUM ÇÖZÜLDÜ: sorgu ya da son baskın yetişmezse sığınak düşer.", b.exposureThreshold)
            : Loc.F("YZ ALARMI'nın sağındaki İFŞA kutusu YZ'nin seni ne kadar bildiğini sayar. Bir iz şüphedir, iki iz güçlü kanıttır; görmezden gelinen iz ifşayı artırır, tecrit her zaman bulgu vermez. İfşa {0} olunca teleks KONUM ÇÖZÜLDÜ der: sorgu ya da son baskın yetişmezse sığınak düşer.", b.exposureThreshold);

        static IReadOnlyList<FirstTimeEntry> BuildDesk() => new List<FirstTimeEntry>
        {
            // Kapı ve işlemleri (rehberin eski konu adımları): elde tutanak, tezgâhta grup, çekmecede tutanak ya da ödül, kapıda grup
            new FirstTimeEntry { Id = "firstDecide", When = c => c.EventInHand, Title = Text(DecideTitle), Body = Text(DecideBody) },
            new FirstTimeEntry { Id = "firstStamp", When = c => c.GroupWaiting && c.AtCounter, Title = Text(StampTitle),
                Body = c => Loc.F(StampBody, Loc.Num(c.Sim.DismissSuppliesPreview, "0.##")) },
            new FirstTimeEntry { Id = "firstEvent", When = c => c.EventAtDoor && !c.EventInHand, Title = Text(EventTitle), Body = Text(EventBody),
                Target = _ => Anchor(TutorialTargets.DeskKeys) },
            new FirstTimeEntry { Id = "firstReward", When = c => c.RewardAtDoor && !c.RewardInHand, Title = Text(RewardTitle), Body = Text(RewardBody),
                Target = _ => Anchor(TutorialTargets.DeskKeys) },
            new FirstTimeEntry { Id = "firstDoor", When = c => c.GroupWaiting && !c.AtCounter, Title = Text(DoorTitle), Body = Text(DoorBody),
                Target = _ => Anchor(TutorialTargets.DeskKeys) },
            // Harita olayları
            new FirstTimeEntry { Id = "firstSiege", Live = true, When = c => c.Sim.PendingSiege != null, Title = Text(SiegeTitle),
                Body = c => Loc.T(c.Sim.SiegeDecisionDue ? SiegeNowBody : SiegeBody),
                Target = _ => Anchor(TutorialTargets.DeskMap) },
            Tier(2), Tier(3), Tier(4),
            new FirstTimeEntry { Id = "firstCounter", When = c => c.Sim.Facility != null && c.Sim.Countermeasures.Count > 0, Title = Text(CounterTitle),
                Body = Text(CounterBody), Target = _ => Anchor(TutorialTargets.DeskMap) },
            // Son aşamalar: İFŞA, konumun çözülmesi, son şalterin mührü, açık hat (Mars)
            new FirstTimeEntry { Id = "firstExposure", When = c => c.Sim.Shelter != null && c.Sim.Shelter.Exposure > 0 && ShelterEventSnapshotBuilder.ExposureVisible(c.Sim),
                Title = Text(ExposureTitle), Body = c => ExposureText(c.Sim.B), Target = _ => Anchor(TutorialTargets.DeskThreat) },
            // Uyarı kapanışta kurulur (FallPending); eşiğe varılan vardiyada sayı bir eksik olurdu (inceleme, Ö7)
            new FirstTimeEntry { Id = "firstLocation", Live = true, When = c => c.Sim.LocationCompromised && c.Sim.Shelter != null && c.Sim.Shelter.FallPending, Title = Text(LocationTitle),
                Body = c => c.Sim.FallShiftsLeft > 1 ? Loc.F("YZ sığınağın yerini buldu. {0} vardiyan var: son baskın ya da sorgu.", c.Sim.FallShiftsLeft)
                    : Loc.T("YZ sığınağın yerini buldu. Bu vardiya son: son baskın ya da sorgu."), Target = _ => Anchor(TutorialTargets.DeskThreat) },
            new FirstTimeEntry { Id = "firstSeal", When = c => MarsText.SealBroken(c.Sim) && !LastSwitchViewBuilder.DecisionPending(c.Sim),
                Title = Text(SealTitle), Body = Text(SealBody), Target = _ => Anchor(TutorialTargets.DeskLast) },
            new FirstTimeEntry { Id = "firstMars", When = c => c.Sim.MarsOpen, Title = Text(MarsTitle),
                // Şalterin satırıyla aynı: İFŞA artışı yalnız sığınak olayları açıkken (LastSwitchViewBuilder.FinalExposureRises)
                Body = c => LastSwitchViewBuilder.FinalLine(c.Sim), Target = _ => Anchor(TutorialTargets.DeskMap) },
        };
    }
}
