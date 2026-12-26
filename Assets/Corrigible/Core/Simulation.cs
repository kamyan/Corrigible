using System;
using System.Collections.Generic;
using System.Linq;

namespace Corrigible.Core
{
    /// <summary>
    /// Corrigible simülasyon çekirdeği: YZ işgali altındaki dünyayı son sığınaktan sektör sektör geri alma harekâtı.
    /// UnityEngine'e bağımlı değildir; aynı tohum ve aynı komutlar her zaman aynı sonucu verir (kayıt bunun üstüne kurulu).
    /// Zaman yalnız oyuncunun vardiyayı bitirmesiyle (<see cref="Step"/>) ilerler; durumu yalnız komutlar değiştirir.
    /// </summary>
    public sealed partial class Simulation
    {
        public readonly WorldState S;
        public readonly Balance B;

        Simulation(WorldState s, Balance b) { S = s; B = b; }

        /// <summary>Kayıt: başlangıç koşulları + başarılı komutlar. Kaydetme/devam ettirme bunun üzerinden yapılır.</summary>
        public GameRecord Record;

        ActResult Rec(ActResult r, string kind, string a = null, string b = null)
        {
            if (r.Ok && Record != null) Record.commands.Add(new SavedCommand { day = S.Day, kind = kind, a = a, b = b });
            return r;
        }

        /// <summary>Komutu uygular; başarılıysa komutu kayda yazar (fon defteri 23 Aralık 2026'da fonla birlikte kalktı).</summary>
        ActResult RunCommand(Func<ActResult> apply, string kind, string a = null, string b = null)
        {
            var result = apply();
            // Basılmış devir fişi değişen planı izler (pano kilitlenmez)
            if (result.Ok && Board != null && Board.Printed) Board.ReceiptText = BuildBoardReceipt();
            return Rec(result, kind, a, b);
        }

        // ---------- Kurulum ----------
        /// <summary>Yeni oyun. Tohum verilmezse bütün tohumlardan rastgele; oyuncunun yeni harekâtı tohumunu <see cref="CalmSeeds"/>'ten verir.</summary>
        public static Simulation NewGame(uint? seed = null, Balance balance = null)
        {
            var b = balance ?? new Balance();
            uint sd = seed ?? (uint)new Random().Next(0, int.MaxValue);
            var s = new WorldState { Seed = sd, Rng = new Rng(sd) };
            var sim = new Simulation(s, b);
            // Üretilmiş harita kendi akışından (S.Rng'den tüketmez); dünya haritasında null
            if (b.liberationMapGen == 1) sim.Map = WorldMap.Generate(sd);
            sim.SetupLiberation();
            sim.SetupPlanningBoard();
            if (sim.Board != null) sim.SetupAdmissions();
            // Çekim yapmaz; olaylar kapalı olsa da kurulur (okuyucular null denetlemesin).
            if (sim.Board != null) sim.SetupShelterEvents();
            sim.Record = new GameRecord { seed = sd, balance = b.Clone(), map = sim.MapFingerprint, facility = sim.FacilityFingerprint };
            s.Events.Clear();
            return sim;
        }

        static RegionDef Def(string id) => GameData.Region(id);

        /// <summary>
        /// Bu harekâtın üretilmiş haritası (<c>Balance.liberationMapGen</c> = 1): hücreler, bölgeler, bağlantılar, adlar ve sunumun
        /// çizdiği geometri. Dünya haritasında (0) null. Kayda yazılmaz; tohumdan yeniden üretilir.
        /// </summary>
        public WorldMap Map { get; private set; }

        /// <summary>Bu harekâtın komşuluk tablosu: üretilmiş haritanın bağlantıları ya da dünya haritasının <c>GameData.Links</c>'i.</summary>
        public IReadOnlyList<LinkDef> Links => Map != null ? Map.LinkDefs : GameData.Links;

        /// <summary>
        /// Bölgenin oyuncuya görünen adı: bölgeyi tutan YZ'nin adı (<c>RegionDef.Ai</c>; iki haritada da, iki dilde de aynı, çevrilmez;
        /// Docs/TESIS-BASKINLARI-TASARIMI.md §1). G5 haritası aynı adı parmak izine yazar.
        /// </summary>
        public string RegionName(string id) => GameData.Region(id).Ai;

        /// <summary>
        /// Bölge adının kaynağı (geçmişte başka dilde yazılmış metni tanımak için; sunum). YZ adı çevrilmediği için
        /// <see cref="RegionName"/> ile aynıdır; tabloda kendi karşılığıyla durur.
        /// </summary>
        public string RegionSourceName(string id) => RegionName(id);

        /// <summary>Haritanın parmak izi (kayda yazılır, yüklemede karşılaştırılır).</summary>
        public string MapFingerprint => Map?.Fingerprint ?? WorldMap.WorldFingerprint;

        /// <summary>Kayıttan yeniden oynatmada başarısız olan komut sayısı (<see cref="Replay.Restore"/> yazar; 0 olmalı).</summary>
        public int ReplayFailures { get; internal set; }

        /// <summary>İşgal oranı (%): geri alınmamış sektörlerin payı.</summary>
        public double Occupation
        {
            get
            {
                int total = 0, open = 0;
                foreach (var r in S.Liberation.Regions) { total += r.Sectors.Count; open += r.Sectors.Count - r.CapturedCount; }
                return total == 0 ? 0 : 100.0 * open / total;
            }
        }

        void Moment(string kind, string text) => S.Moments.Add(new Moment { Day = S.Day, Kind = kind, Text = text });

        void End(string key)
        {
            if (S.Ending != null) return;
            S.Ending = key;
            S.Events.Add(new SimEvent { Type = SimEventType.End, Key = key });
        }

        // ---------- Bir vardiya ----------
        /// <summary>Vardiyayı bitirir: ekiplerin toparlanması, sığınağın üretimi ve tüketimi, tesis aşama 11'in kuşatması (karar
        /// verilmeyen kanadın bırakılması) ve YZ onarımı, YZ alarmı, kapı.</summary>
        public void Step()
        {
            if (S.Ending != null || S.Blocked || !BoardMayAdvance) return;
            // Kapanışta kurulan kuşatmanın karar vardiyası artmış gündür (K5; kayda girmez)
            stepping = true;
            try { StepCore(); }
            finally { stepping = false; }
        }

        void StepCore()
        {
            S.Day++;
            StepTeams();
            if (Board != null)
            {
                // Sıra kayıt biçiminin parçasıdır. Çekim yapanlar: vadeli sonuçlar ve tecrit bitişi, kapı (32), olağan olay açılışı (2).
                AdvanceAdmissions();
                AdvanceShelterPeople();
                AdvancePlanningBoard();
                AdvanceShelterDelayed();
                // Kapı pano kapanışının arkasındadır: yeni grup ertesi vardiyanın başında bekler.
                AdvanceCandidateDoor();
                // Sayaçlar ve sonlar (topluluk > dusus > terk) olay açılışından önce: son kapanışta kâğıt açılmaz, bu kapanışın
                // sabotajı düşüşün nedeni olamaz. Uyarı açılıştan sonra kurulur (sabotajla varılan eşik aynı kapanışta uyarır).
                // Son gelirse alarm adımı işlemez (dagilma en sonda).
                // Mars finali: İFŞA her kapanışta artar (sonlardan önce; eşikte uyarı bu kapanışta kurulur)
                AdvanceFinalExposure();
                AdvanceShelterEndings();
                OpenShelterEvent();
                AdvanceShelterWarnings();
            }
            else ShelterLogic.Advance(S, B);
            // Tesis aşama 11 (K11): karar verilmeyen kuşatma alarmdan önce bırakılır; sonra işgaldeki kanatların onarımı (çekimsiz)
            AdvanceFacilitySiege();
            AdvanceFacilityRepairs();
            StepAlarm();
            S.Hist.Add(new HistPoint { Day = S.Day, Real = Js.Round(Occupation * 10) / 10 });
            if (Board == null) StepDoor();
        }

        public List<SimEvent> DrainEvents()
        {
            var e = new List<SimEvent>(S.Events);
            S.Events.Clear();
            return e;
        }
    }
}
