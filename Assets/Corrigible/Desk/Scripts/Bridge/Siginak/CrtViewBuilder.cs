using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// CRT (K5) metinleri simülasyondan. Ekran telsizin göstergesidir: sığınak ağa bağlanmaz, sahayla yalnız telsiz hattı
    /// konuşur. Durum: hat açılıyor (baskın emri verildi, sahne henüz açılmadı) · hat açık (sahne yüklü) · hat kapandı (bu
    /// vardiyada baskın oldu, sonuç teleksde) · hat kapalı (Teknisyen yaralı, yedek yok) · dinlemede.
    /// </summary>
    public static class CrtViewBuilder
    {
        public static CrtState State(Simulation sim, bool raidLoaded)
        {
            if (sim == null) return CrtState.Waiting;
            if (sim.S.Raid != null) return raidLoaded ? CrtState.Live : CrtState.Establishing;
            var log = sim.S.RaidLog.LastOrDefault();
            if (log != null && log.Day == sim.S.Day) return CrtState.Cut;
            if (sim.Board != null) return sim.PlanningRaidCheck() == null ? CrtState.Waiting : CrtState.Disabled;
            var team = sim.S.Teams.FirstOrDefault();
            if (team != null && !sim.SquadCanRaid(team)) return CrtState.Disabled;
            return CrtState.Waiting;
        }

        /// <summary>Baskının (sürüyorsa) ya da sıradaki sektörün kaydı; dönüşte son baskın.</summary>
        static LiberationSectorState Sector(Simulation sim)
        {
            var lib = sim.S.Liberation;
            if (lib.ActiveSector != null) return sim.LiberationSector(lib.ActiveSector);
            var log = sim.S.RaidLog.LastOrDefault(l => l.SectorId != null);
            if (sim.S.Raid == null && log != null && log.Day == sim.S.Day) return sim.LiberationSector(log.SectorId);
            return sim.NextLiberationSector(lib.CurrentRegion);
        }

        static string Region(Simulation sim, string id) => DeskText.Upper(sim.RegionName(id));

        /// <summary>
        /// Ekrandaki kısa bölge adı (Revizyon 2 · S1: “BATI AVR. / 01”): iki sözcüklü adda ikinci sözcük dört harften uzunsa
        /// ilk üç harfi ve nokta. K1'den okunsun diye satır kısa tutulur. İngilizcede tasarım ilk sözcüğü kısaltır (“E. EUROPE / 02”).
        /// Kısaltma haritada başka bir bölgenin kısaltmasıyla aynıysa (üretilmiş haritada “Sand Shore” / “Stony Shore” →
        /// “S. SHORE”) ad tam yazılır.
        /// </summary>
        public static string ShortRegion(Simulation sim, string id)
        {
            string mine = Abbreviate(Region(sim, id));
            foreach (var r in GameData.Regions)
                if (r.Id != id && Abbreviate(Region(sim, r.Id)) == mine) return Region(sim, id);
            return mine;
        }

        static string Abbreviate(string name)
        {
            var words = name.Split(' ');
            if (words.Length != 2 || words[1].Length <= 4) return string.Join(" ", words);
            if (Loc.Lang == Loc.English) return words[0].Substring(0, 1) + ". " + words[1];
            return words[0] + " " + words[1].Substring(0, 3) + ".";
        }

        /// <summary>Kanal YZ trafiğini dinler: alarm eşiğe ulaşınca YZ karşı saldırır. Buçuklu alarm ondalığıyla yazılır (9,5 "10" görünmez).</summary>
        public static string Alarm(Simulation sim) =>
            Loc.F("YZ ALARMI {0}/{1}", ShelterViewBuilder.Rate(sim.S.Alarm), DeskFormat.Number(sim.B.liberationAlarmThreshold, 0));

        /// <param name="alarmCovered">Göstergenin örtüsü inmedi: YZ ALARMI satırı daha yok (SonSalter_IlkSaatler PROMPT §8).</param>
        public static CrtScreenData Screen(Simulation sim, bool raidLoaded, bool alarmCovered = false)
        {
            var d = new CrtScreenData { Channel = Loc.T("TELSİZ · KANAL 07") };
            if (sim == null) { d.Title = Loc.T("DİNLEMEDE"); return d; }
            d.State = State(sim, raidLoaded);
            var team = sim.S.Teams.FirstOrDefault();
            string name = DeskText.Upper(LiberationMapBuilder.TeamName(team));
            // Teknisyensiz kadro baskına çıkamaz: Teknisyen yatıyor ve yerine çıkacak yedek yok
            bool injured = sim.Board != null ? sim.PlanningRaidCheck() != null : team != null && !sim.SquadCanRaid(team);
            // Baskın vardiyayı doldurur: dönen ekip sonraki vardiyada hazır
            bool back = team != null && team.Busy > 0 && sim.S.Raid == null;
            int days = team?.Members.FirstOrDefault(m => m.Role == "tek")?.Down ?? 0;
            d.TeamLine = sim.S.Raid != null ? Loc.F("{0} · SAHADA", name)
                : back ? Loc.F("{0} · DÖNDÜ · SONRAKİ VARDİYA", name)
                : injured ? Loc.F("{0} · TEKNİSYEN YARALI · {1} GÜN", name, days) : Loc.F("{0} · HAZIR", name);
            if (sim.Board != null && injured && !back && sim.S.Raid == null) d.TeamLine = Loc.T("SAHA · KADRO HAZIR DEĞİL");
            // K5a: yaralı ekip satırı ters video (renk değil biçim)
            d.TeamInverse = injured && !back && sim.S.Raid == null;
            var sector = Sector(sim);
            var lib = sim.S.Liberation;
            // Boşta dört satır (Revizyon 2 · S1): durum, ekip, cephe / sektör, YZ alarmı; ipucu yalnız hat kapalıyken
            d.FrontLine = sector != null
                ? Loc.F("{0} / {1:00}", ShortRegion(sim, sector.Region), sector.Index + 1)
                : Loc.F("{0} · ÖZGÜR", ShortRegion(sim, lib.CurrentRegion));
            switch (d.State)
            {
                case CrtState.Establishing: d.Title = Loc.T("HAT AÇILIYOR"); break;
                case CrtState.Live: d.Title = Loc.T("HAT AÇIK"); break;
                case CrtState.Cut: d.Title = Loc.T("HAT KAPANDI"); d.Sub = Loc.T("SONUÇ TELEKSTE"); break;
                case CrtState.Disabled:
                    d.Title = Loc.T("HAT KAPALI");
                    d.Sub = alarmCovered ? null : Alarm(sim);
                    d.Hint = sim.Board != null ? sim.PlanningRaidCheck() : Loc.T("Teknisyen kalkınca ya da bir yedek uzman hazır olunca hat açılabilir.");
                    break;
                default:
                    d.Title = Loc.T("DİNLEMEDE");
                    d.Sub = alarmCovered ? null : Alarm(sim);
                    break;
            }
            // KOS aşama 4: hat kapalıyken baskın gerekçesi kalır; başka durumlarda ipucu satırı açlık, yarım tayın ve karartmayı yazar
            if (d.State != CrtState.Disabled) d.Hint = ShelterEventSnapshotBuilder.CrtHint(sim);
            // Tesis aşama 11 (§8.5): bekleyen karşı saldırı (bekleyen ödülden sonra gelir; ödül ipucu onu ezer)
            if (d.State != CrtState.Live && d.State != CrtState.Establishing && FacilityDefenseText.CrtHint(sim) is string siege) d.Hint = siege;
            // Tesis aşama 9 (K28): bekleyen sunucu ödülü (durum yayının durumudur, DİNLEMEDE kalır); ipucu kâğıdın yerini gösterir (kapıdan gelir, bırakılınca EVRAK'a iner)
            if (FacilityRewardText.Pending(sim) && d.State != CrtState.Live && d.State != CrtState.Establishing) d.Hint = Loc.T("SUNUCU ÖDÜLÜ BEKLİYOR · KAPI ÇEKMECESİ");
            // Mars finali: ipucu yoksa yörünge hattı ve kanat
            if (string.IsNullOrEmpty(d.Hint) && d.State != CrtState.Live && d.State != CrtState.Establishing && MarsText.CrtHint(sim) is string mars) d.Hint = mars;
            return d;
        }

        public static CrtTransitionData Transition(Simulation sim)
        {
            var d = new CrtTransitionData
            {
                Channel = Loc.T("TELSİZ · KANAL 07"), Title = Loc.T("HAT AÇILIYOR"), Sync = Loc.T("SİNYAL"),
                Footer = Loc.T("KYGA-07 · ANALOG HAT"),
                CutTitle = Loc.T("HAT KAPANDI"), CutSub = Loc.T("SONUÇ TELEKSTE"),
                RevealLocal = Loc.F("{0}   /   {1}", Loc.T("SIĞINAK 07"), Loc.T("YEREL")),
                RevealTitleTop = Loc.T("TAKTİK"), RevealTitleBottom = Loc.T("SİMÜLASYON"), RevealSub = Loc.T("Telsiz raporlarından kuruldu."),
            };
            if (sim == null) return d;
            var sector = Sector(sim);
            var team = sim.S.Teams.FirstOrDefault();
            int shift = sim.S.Day + 1;
            d.RevealIncoming = Loc.F("{0}   /   {1}", DeskText.Upper(LiberationMapBuilder.TeamName(team)), Loc.T("GELEN"));
            if (sector == null) { d.Code = d.RevealCode = Loc.F("V.{0:000}", shift); return d; }
            // Giriş geçişinin künyesi: bölgenin yapay zekâsı ve vardiya (eski künyenin yerinde, sağa yaslı)
            d.RevealCode = Loc.F("{0}   /   {1}", Region(sim, sector.Region), Loc.F("V.{0:000}", shift));
            string kind = FacilityDefenseText.CrtMission(sim) ?? (sector.MissionKind == "loot" ? Loc.T("YAĞMA") : Loc.T("SUNUCU YIKIMI"));
            d.Code = Loc.F("V.{0:000} · OP-{1:00}", shift, sector.Index + 1);
            d.Target = Loc.F("{0} · {1} / {2:00} {3}", DeskText.Upper(LiberationMapBuilder.TeamName(team)), Region(sim, sector.Region), sector.Index + 1,
                DeskText.Upper(sector.Name));
            // Saha görüntü vermez: gözcü telsizden bildirir, durum masadaki paftada (binanın maketi) figürlerle tutulur
            d.Camera = Loc.F("SAHA MASASI · {0} · GÖREV: {1}", DeskText.Upper(GameData.Region(sector.Region).Building), kind);
            return d;
        }
    }
}
