using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Ek 4 · E3 adım 0b: tasarım kartlarının oyun durumları, gerçek komutlarla (hepsi <c>Rec(...)</c> ile kayda girer, kayıttan aynen
    /// yeniden oynanır). Ayrı bir simülasyonda kurulur (<see cref="AdmissionFixtures.NewSimulation"/>: tohum 79, oyunun denge asset'i,
    /// panonun açılış komutları); Play'deki adım onu <c>ContinueFrom</c> ile kayıttan açar ya da (FR3) yalnız son raporu ondan kurar.
    /// Simülasyona doğrudan yazım yoktur; her tarif sabit günlü ve belirlenimcidir (aynı tohum, aynı komutlar → aynı oyun).
    /// <list type="bullet">
    /// <item><see cref="K3t"/> (K23, K23-EN): 13. gün (V.014), karargâh (weu) özgür, sağ yarıda etiketli cephe seçili, cephenin 01'i
    /// alınmış (kadrodan biri yaralı döndü), GÖZETİM'de bir kişi, 1/3 ve 2/3 paftaları biliniyor.</item>
    /// <item><see cref="K4t"/> (K4; Ek 5 · F0'da yeniden seçildi, Ek5-S86 (a)): 13. gün, tohum 79'un sekiz kurucusu, kayıp ve kabul yok;
    /// tasarımın cepleri, yaralı Analist (3/4), gelişimde bir kişi (1/3), destede bir kişi, girdisi eksik zırh emri, depoda bir rol kiti
    /// ve bir zırh plakası.</item>
    /// <item><see cref="FR3"/> (FIN): uzun harekât; on iki bölge 45. günün baskınıyla özgür (n = 46 vardiya), en az bir kanat yeniden
    /// işgal (bırakılan kuşatma), son şalter aynı gün, Mars'ın üç kanadı 46, 48, 50. günlerde.</item>
    /// <item><see cref="KLSt"/> (KLS; Ek 4 · E4 adım 0b): FR3'ün aynı komutları 7/12'de durur (<see cref="FR3Until"/>): son şalter mühürlü.</item>
    /// <item><see cref="KLSa"/>, <see cref="KLSp"/> (bilgi kareleri): 12/12, ödül seçilmiş (şalter çekilebilir) ve 12/12'nin baskını
    /// kazanılmış, ödül bekliyor.</item>
    /// </list>
    /// Varamayan tarif <see cref="InvalidOperationException"/> atar (adım düşer, nedeni günlükte).
    /// </summary>
    public static class Ek4Fixtures
    {
        public const uint Seed = 79;
        /// <summary>Tasarımın günü: V.014 (<c>FixtureAt(n)</c> V.(n+1) verir, Ek4-V32).</summary>
        public const int DesignDay = 13;
        /// <summary>K3t'nin baskın günleri: karargâhın 01, 02, 03'ü (aralarda ekip <c>Busy</c>: birer kapanış) ve cephenin 01'i.</summary>
        public static readonly int[] RaidDays = { 1, 3, 5, 11 };
        /// <summary>
        /// GÖZETİM'in başladığı gün (kapanışından önce atanır). 12: tasarımın paftaları (1/3 evraktan, 2/3 bu kapanışın dinlemesinden
        /// bilinir, 3/3 PLAN YOK; görevlinin satırı "kapanışta PAFTA 3"). Planın 10. günü üç paftayı da açıyordu (sapma, adim_0).
        /// </summary>
        public const int WatchDay = 12;
        /// <summary>
        /// K4t (Ek 5 · F0): karargâhın 01, 02, 03'ünün günleri (<see cref="K4Schedule"/> notu). Günler, takas ve sandıklar 1 320 tariflik
        /// taramanın en iyisi: 13. günde serbest hammadde metal 2, devre 4, kumaş 0, kimyasal 4 ve erzak 4 (tasarım 3 / 0 / 2 / 1 ve 22).
        /// </summary>
        public static readonly int[] K4RaidDays = { 1, 8, 11 };
        /// <summary>K4t: Robin'in mutfağa geçtiği gün (üç kapanış: ustalığı eğitimli kalır, tüketim −2,5; öncesinde mutfak Iris'te), Margot'nun
        /// gelişime girdiği gün (13. günde 1/3) ve Victor'un üretimi Nell'e bıraktığı ustalık kademesi (tasarımın "Üretim 2/3"ü).</summary>
        public const int K4CookDay = 10, K4DevelopDay = 12, K4CraftTier = 2;
        /// <summary>FR3: baştaki boşta kapanışlar, kaç bölge özgürken başarısız baskınlar başlar (alarm kuşatmaya varana dek), 12/12'nin günü.</summary>
        public const int FinalIdle = 2, FinalFailAfter = 9, FinalLastDay = 45;

        /// <summary>
        /// Uzun harekâtın (FR3, KLSt, KLSa, KLSp) dengesi: sunucunun alarm düşüşü eski değerinde (4). Tarif E3 değerleriyle kilitli (7/12
        /// 22. gün, bırakılan tek kuşatma 36. gün, 12/12 45. gün: FIN'in 46 vardiyası); Ek5-S79'un 0'ıyla kuşatmalar kendiliğinden gelir ve
        /// tasarımın çizelgesi kurulamaz. Fikstür, eski bir kayıt gibi değerini kendi taşır; oyunun dengesi değişmez.
        /// </summary>
        static void FinalBalance(Balance b) => b.liberationAlarmPerServer = 4;

        /// <summary>
        /// K4t'nin dengesi: iki ikmal baskınının ödülünde, 25 Aralık 2026'da kalkan büyük sandığın verdiği 2 metal ve 1 devre. Tarif o ödülle
        /// kilitli (13. günün panosu tasarımın karesi); fikstür değerini kendi taşır, oyunun dengesi değişmez.
        /// </summary>
        static void K4Balance(Balance b) { b.boardLootMetal += 2; b.boardLootCircuits += 1; }

        const string HQ = "weu";
        const string Watcher = "Victor", Analyst = "Quinn", Developer = "Margot", Spare = "Iris";
        const string Tech = "Agnes", Emp = "Walter", Crafter = "Nell", Cook = "Robin";

        /// <summary>Tarifin sonucu: simülasyon, seçilen cephe ve günlük notları (kararlar, kabuller, baskınlar).</summary>
        public sealed class Result
        {
            public Simulation Sim;
            public string Region;
            public readonly List<string> Notes = new List<string>();
            public string Note => string.Join(" · ", Notes);
            /// <summary>FR3: 12/12'nin günü (son bölgenin son kanadının alındığı gün; n = gün + 1).</summary>
            public int LastRegionDay = -1;
            /// <summary>K3t: cephenin 01'inde kurtarılan (yaralı) Analist'in kimliği.</summary>
            public string Analyst;
            /// <summary><see cref="FR3Until"/>: durma koşulunun tuttuğu yer ("g22 ödül sonrası"); notlara yazılmaz (notlar FR3'ünkilerin öneki kalır).</summary>
            public string StoppedAfter;
        }

        // ---------------------------------------------------------------- ortak

        static ResidentState Person(Simulation sim, string name) =>
            sim.Board.People.FirstOrDefault(p => p.Name == name) ?? throw new InvalidOperationException("kişi yok: " + name);

        static void Must(ActResult r, string what)
        {
            if (!r.Ok) throw new InvalidOperationException(what + ": " + r.Msg);
        }

        /// <summary>Karar bekleyen olay tutanağını güvenli seçenekle (yoksa ilk açık seçenekle) karara bağlar (<c>event_decide</c>;
        /// <c>Rev3CaptureSet.FixtureDecided</c> kalıbı). <paramref name="prefer"/>: açıksa önce bu seçenek (K4t).</summary>
        static void DecidePending(Simulation sim, Result res, Func<string, string> prefer = null)
        {
            if (sim.PendingShelterEvent == null) return;
            var options = sim.ShelterEventOptions();
            string wanted = prefer?.Invoke(sim.PendingShelterEvent.Kind);
            var pick = options.FirstOrDefault(o => o.Id == wanted && o.Open) ?? options.FirstOrDefault(o => o.Safe && o.Open)
                       ?? options.FirstOrDefault(o => o.Open);
            string kind = sim.PendingShelterEvent.Kind;
            if (pick == null) throw new InvalidOperationException("g" + sim.S.Day + " " + kind + ": açık seçenek yok");
            Must(sim.DecideShelterEvent(pick.Id), "g" + sim.S.Day + " " + kind);
            res.Notes.Add("g" + sim.S.Day + " " + kind + "→" + pick.Id);
        }

        /// <summary>Vardiyayı kapatır: fiş basılır ve dosyalanır (<c>board_print</c>, <c>board_file</c>).</summary>
        static void Close(Simulation sim)
        {
            int day = sim.S.Day;
            Must(sim.PrintShift(), "g" + day + " fiş");
            Must(sim.FileShift(sim.Board.ReceiptId), "g" + day + " dosyalama");
        }

        /// <summary>Bekleyen sunucu ödülü varsa tarif seçilir (<c>server_reward</c>).</summary>
        static void Reward(Simulation sim, Result res)
        {
            string region = sim.Facility?.PendingReward;
            if (RaidChainFixture.ChooseReward(sim)) res.Notes.Add("g" + sim.S.Day + " ödül " + region);
        }

        // ---------------------------------------------------------------- K3t

        /// <summary>
        /// K23 kartının tohumu (<see cref="Rev3CaptureSet.ScanK23Seed"/> taraması, 2 Aralık 2026). Tohum 79'da karargâhın (weu) cephesindeki
        /// üç bölgenin (sa HEADWATER x 469, af 735, jk 454; harita pikseli) etiketi sol yarıda: fiş sağa düşer (plan 0b: "sağ yarıda bölge
        /// yoksa adım düşer; tohum taraması ayrı ve sabit K23Seed"). 79–86 taramasında tarif 80 (cephe jk TESSEL), 81 (af CAIRN) ve 86'da
        /// (sa HEADWATER, x 1436) tutar; tasarımın cephesi HEADWATER olduğu için 86 (başlık, ip ve iğne aynı adla ölçülür; adim_0 varsayımı).
        /// Kişilerin görevleri tohuma bağlıdır (86: Agnes TEK, Quinn EMP, Victor ANA); bölge adları kimliğe bağlı, tohumdan bağımsızdır.
        /// </summary>
        public const uint K23Seed = 86;

        /// <summary>K23 kartının durumu. <paramref name="labelRight"/>: bölgenin harita etiketi sağ yarıda mı (Play'de
        /// <c>!SiginakMap.SlipOnRight(id)</c>, haritası <paramref name="seed"/>'in; fiş solda).</summary>
        public static Result K3t(Func<string, bool> labelRight, uint seed = K23Seed)
        {
            if (labelRight == null) throw new ArgumentNullException(nameof(labelRight));
            var sim = AdmissionFixtures.NewSimulation(seed);
            var res = new Result { Sim = sim };
            if (seed != Seed) res.Notes.Add("tohum " + seed);
            for (int guard = 0; guard < 64; guard++)
            {
                DecidePending(sim, res);
                int d = sim.S.Day;
                if (d >= DesignDay) break;
                if (RaidDays.Contains(d)) Raid(sim, res, d, labelRight);
                if (d == WatchDay)
                {
                    // Gözetimci: Boşta'nın görev alabilen ilki (tohum 79'da Victor, tasarımınki; yatan yaralı alamaz)
                    var watcher = sim.Board.People.FirstOrDefault(p => p.Alive && p.Job == "rest" && sim.AssignResidentCheck(p.Id, "watch") == null)
                                  ?? throw new InvalidOperationException("g" + d + ": GÖZETİM'e alınabilecek boştaki kişi yok");
                    Must(sim.AssignResident(watcher.Id, "watch"), "g" + d + " GÖZETİM");
                    res.Notes.Add("g" + d + " GÖZETİM " + watcher.Name);
                }
                Close(sim);
            }
            DecidePending(sim, res);
            if (sim.S.Day != DesignDay) throw new InvalidOperationException("fikstür " + DesignDay + ". güne varmadı (gün " + sim.S.Day + ")");
            if (sim.PendingShelterEvent != null) throw new InvalidOperationException("13. günde bekleyen olay: " + sim.PendingShelterEvent.Kind);
            int waiting = sim.Admission?.Group.Count ?? 0;
            if (waiting > 0)
            {
                Must(sim.PassCandidates(), "kapıdaki adaylar");
                res.Notes.Add("g" + DesignDay + " kapıdaki " + waiting + " aday geri çevrildi");
            }
            // Analist yaralı döndü ve yatarken Boşta'ya alındı; ayağa kalkınca cebine döner (tasarımda kadroda, CAN 3/4)
            var analyst = res.Analyst != null ? sim.Board.Person(res.Analyst) : null;
            if (analyst != null && analyst.Alive && analyst.Job != "ana")
            {
                Must(sim.AssignResident(analyst.Id, "ana"), "Analist cebine");
                res.Notes.Add("g" + DesignDay + " " + analyst.Name + " → ANA");
            }
            Check(sim, res, labelRight);
            return res;
        }

        static void Raid(Simulation sim, Result res, int d, Func<string, bool> labelRight)
        {
            var next = sim.NextLiberationSector(sim.S.Liberation.CurrentRegion);
            if (next == null) throw new InvalidOperationException("g" + d + ": açık kanat yok");
            Must(sim.StartLiberationRaid(next.Id), "g" + d + " baskın " + next.Id);
            string how;
            if (next.Region != HQ)
            {
                res.Analyst = sim.S.Raid.Params.Squad.Count > 2 ? sim.S.Raid.Params.Squad[2].PersonId : null;
                RaidChainFixture.Resolve(sim, RaidChainFixture.End.Win, RaidChainFixture.Returns, RaidChainFixture.Returns, RaidChainFixture.Rescued);
                how = "kazandı · ANA kurtarıldı";
            }
            else
            {
                RaidChainFixture.Win(sim);
                how = "kazandı";
            }
            res.Notes.Add("g" + d + " " + next.Id + " " + how);
            // Karargâh özgür: ödül, sonra sabit sırada etiketi sağ yarıda olan ilk cephe
            if (sim.LiberationRegion(next.Region).Completed && next.Region == HQ)
            {
                Reward(sim, res);
                var frontier = sim.LiberationFrontier.ToList();
                var pick = frontier.FirstOrDefault(labelRight);
                if (pick == null) throw new InvalidOperationException("sağ yarıda etiketli cephe yok (cephe: " + string.Join(", ", frontier) + "); ayrı K23Seed taraması gerekir");
                Must(sim.SelectLiberationRegion(pick), "cephe " + pick);
                res.Region = pick;
                res.Notes.Add("g" + d + " cephe " + pick + " (sıra " + string.Join(", ", frontier) + ")");
            }
        }

        static void Check(Simulation sim, Result res, Func<string, bool> labelRight)
        {
            var hq = sim.LiberationRegion(HQ);
            if (hq == null || !hq.Completed) throw new InvalidOperationException("karargâh özgür değil");
            string region = sim.S.Liberation.CurrentRegion;
            if (region != res.Region || !labelRight(region)) throw new InvalidOperationException("cephe " + region + ": etiket sağ yarıda değil");
            var front = sim.LiberationRegion(region);
            if (!front.Sectors[0].Captured) throw new InvalidOperationException("cephenin 01'i alınmadı");
            var next = sim.NextLiberationSector(region);
            var known = Enumerable.Range(1, 3).Select(i => sim.FacilityKnown(FacilityMaps.RoomId(next.Id, i))).ToArray();
            if (!known.Any(k => k)) throw new InvalidOperationException("hiç pafta bilinmiyor: " + next.Id);
            res.Notes.Add("paftalar " + next.Id + " " + string.Join("", known.Select(k => k ? "1" : "0")));
            var hurt = sim.Board.People.Where(p => p.Alive && p.Hp < p.MaxHp).ToList();
            if (hurt.Count == 0) throw new InvalidOperationException("kadroda yaralı yok");
            res.Notes.Add("yaralı " + string.Join(", ", hurt.Select(p => p.Name + " " + p.Hp + "/" + p.MaxHp + " " + p.Job)));
        }

        // ---------------------------------------------------------------- K4t

        /// <summary>
        /// K4 kartının durumu (Ek 5 · F0; tasarımın kişileri = tohum 79'un sekiz kurucusu, "8/10 kişi"): yalnız gerçek komutlar, kayıp ve
        /// kabul yok. Eski tarif iki kayıp istiyordu ve tek odalı Core'da 11. günde tıkanıyordu (ölümlerin "anma" olayının yası bir uzmanı
        /// yatırıyordu; Ek5-S86). Günlük iş <see cref="K4Schedule"/>'da, 13. günün panosu burada: Analist cebine döner, Victor GÖZETİM'e,
        /// Iris Boşta'ya, zırh plakası emri açılır ve iki metali ayrılır (kumaş 0: form EKSİK).
        /// </summary>
        public static Result K4t()
        {
            var sim = AdmissionFixtures.NewSimulation(Seed, K4Balance);
            var res = new Result { Sim = sim };
            for (int guard = 0; guard < 64; guard++)
            {
                DecidePending(sim, res, K4Choice);
                PassDoor(sim, res);
                if (sim.S.Day >= DesignDay) break;
                K4Schedule(sim, res);
                Close(sim);
            }
            string day = "g" + DesignDay + " ";
            if (sim.S.Day != DesignDay) throw new InvalidOperationException("K4t " + DesignDay + ". güne varmadı (gün " + sim.S.Day + ")");
            Job(sim, Analyst, "ana");
            Job(sim, Watcher, "watch");
            ScrapSpares(sim, 1);
            Must(sim.QueueProduction("armor"), day + "zırh emri");
            Must(sim.ReserveProductionMaterial("metal", sim.BoardRecipes.First(r => r.Id == "armor").Inputs.First(i => i.Kind == "metal").Quantity), day + "metal");
            res.Notes.Add(day + Analyst + " → ANA, " + Watcher + " → GÖZETİM, zırh emri (metal ayrıldı)");
            CheckBoard(sim, res);
            return res;
        }

        /// <summary>K4t'nin olay kararları: takas metal verir erzak alır, erzak uyarısında tam tayın (yarım tayında kimse iyileşmez); öbürleri güvenli.</summary>
        static string K4Choice(string kind) => kind == "takas" ? "metal" : kind == "erzak_azaliyor" ? "tam" : null;

        /// <summary>
        /// K4t'nin bir vardiyası (kapanıştan önce). Görevler: mutfak <see cref="K4CookDay"/>'e dek Iris'te; üretim Victor'da, kademesi
        /// <see cref="K4CraftTier"/> olunca Nell'de. Her kapanış bir ürün: kumaş varsa zırh plakası, yoksa Teknisyen kiti (devre harcar);
        /// depodaki ürünler ertesi gün sökülür (bir kit kalır), böylece 13. günde kumaş biter. Baskın günlerinde karargâhın sıradaki kanadı:
        /// iki ikmal baskınının ödülü <see cref="K4Balance"/>'tan, üçüncüsünde Analist yaralı kurtarılır (iki vardiya yatar, 13. günde 3/4); karargâh
        /// özgür kalınca ödül ve ilk cephe seçilir (GÖZETİM'in açacağı pafta olsun).
        /// </summary>
        static void K4Schedule(Simulation sim, Result res)
        {
            int d = sim.S.Day;
            bool victorCrafts = sim.BoardSkillTier(Person(sim, Watcher), "craft") < K4CraftTier;
            Job(sim, victorCrafts ? Crafter : Watcher, "rest");
            Job(sim, victorCrafts ? Watcher : Crafter, "craft");
            Job(sim, d < K4CookDay ? Cook : Spare, "rest");
            Job(sim, d < K4CookDay ? Spare : Cook, "cook");
            if (d == K4DevelopDay)
            {
                Must(sim.DevelopResident(Person(sim, Developer).Id, "har"), "g" + d + " gelişim");
                res.Notes.Add("g" + d + " " + Developer + " → gelişim HAREKET");
            }
            ScrapSpares(sim, 0);
            string product = new[] { "armor", "kit_tek" }.FirstOrDefault(id => sim.BoardRecipes.First(r => r.Id == id).Inputs.All(i => sim.BoardMaterialFree(i.Kind) >= i.Quantity));
            if (product != null)
            {
                Must(sim.QueueProduction(product), "g" + d + " emir " + product);
                foreach (var input in sim.BoardRecipes.First(r => r.Id == product).Inputs)
                    Must(sim.ReserveProductionMaterial(input.Kind, input.Quantity), "g" + d + " " + product + " " + input.Kind);
            }
            if (!K4RaidDays.Contains(d)) return;
            var next = sim.NextLiberationSector(sim.S.Liberation.CurrentRegion) ?? throw new InvalidOperationException("g" + d + ": açık kanat yok");
            Must(sim.StartLiberationRaid(next.Id), "g" + d + " baskın " + next.Id);
            if (d == K4RaidDays[K4RaidDays.Length - 1])
            {
                RaidChainFixture.Resolve(sim, RaidChainFixture.End.Win, RaidChainFixture.Returns, RaidChainFixture.Returns, RaidChainFixture.Rescued);
                res.Notes.Add("g" + d + " " + next.Id + " kazandı · ANA kurtarıldı");
            }
            else
            {
                RaidChainFixture.Win(sim);
                res.Notes.Add("g" + d + " " + next.Id + " kazandı");
            }
            Reward(sim, res);
            if (!sim.LiberationRegion(next.Region).Completed) return;
            res.Region = sim.LiberationFrontier.First();
            Must(sim.SelectLiberationRegion(res.Region), "g" + d + " cephe " + res.Region);
            res.Notes.Add("g" + d + " cephe " + res.Region);
        }

        /// <summary>Görev değişmiyorsa komut yazılmaz (Core aynı göreve ikinci atamayı reddeder).</summary>
        static void Job(Simulation sim, string name, string job)
        {
            var p = Person(sim, name);
            if (p.Job != job) Must(sim.AssignResident(p.Id, job), "g" + sim.S.Day + " " + name + " → " + job);
        }

        /// <summary>Depodaki (sahipsiz) zırh plakalarından en yeni <paramref name="keepArmor"/> tanesi, Teknisyen kitlerinden en yenisi kalır; öbürleri HURDA'ya.</summary>
        static void ScrapSpares(Simulation sim, int keepArmor)
        {
            foreach (var (kind, keep) in new[] { ("kit_tek", 1), ("armor", keepArmor) })
            {
                var stored = sim.Board.Equipment.Where(e => string.IsNullOrEmpty(e.OwnerId) && e.Kind == kind).ToList();
                foreach (var item in stored.Take(stored.Count - keep)) Must(sim.ScrapEquipment(item.Id), "g" + sim.S.Day + " hurda " + kind);
            }
        }

        /// <summary>Kapıdaki adaylar geri çevrilir (kimse alınmaz).</summary>
        static void PassDoor(Simulation sim, Result res)
        {
            int waiting = sim.Admission?.Group.Count ?? 0;
            if (waiting == 0) return;
            Must(sim.PassCandidates(), "g" + sim.S.Day + " kapıdaki adaylar");
            res.Notes.Add("g" + sim.S.Day + " kapıdaki " + waiting + " aday geri çevrildi");
        }

        /// <summary>K4t'nin kabulü: tasarımın cepleri, kayıp yok, destede yalnız Iris, Analist 3/4, gelişim 1/3, iş emrinde yalnız kumaş eksik,
        /// depoda bir kit ve bir zırh, plan açık, kapı ve olay boş.</summary>
        static void CheckBoard(Simulation sim, Result res)
        {
            void Need(bool ok, string what) { if (!ok) throw new InvalidOperationException("K4t: " + what); }
            var jobs = new Dictionary<string, string>
            {
                [Tech] = "tek", [Emp] = "emp", [Analyst] = "ana", [Crafter] = "craft", [Cook] = "cook", [Watcher] = "watch",
                [Developer] = PlanningBoardData.DevelopMove, [Spare] = "rest",
            };
            Need(sim.Board.People.Count == jobs.Count && sim.Board.People.All(p => p.Alive), "kişiler " + string.Join(", ", sim.Board.People.Select(p => p.Name + (p.Alive ? "" : " öldü"))));
            foreach (var kv in jobs) Need(Person(sim, kv.Key).Job == kv.Value, kv.Key + " cebinde değil (" + Person(sim, kv.Key).Job + ")");
            var ana = Person(sim, Analyst);
            Need(ana.Hp == ana.MaxHp - 1 && ana.Down == 0, Analyst + " " + ana.Hp + "/" + ana.MaxHp + " yatış " + ana.Down);
            Need(Person(sim, Developer).Growth == 1, Developer + " gelişim " + Person(sim, Developer).Growth);
            Need(!sim.Board.Printed && sim.PendingShelterEvent == null && (sim.Admission?.Group.Count ?? 0) == 0, "plan kilitli, olay ya da aday bekliyor");
            var order = sim.Board.Orders.Single();
            var lacking = sim.BoardRecipes.First(r => r.Id == order.RecipeId).Inputs.Where(i => order.Reserves.Where(r => r.Kind == i.Kind).Sum(r => r.Quantity) < i.Quantity).ToList();
            Need(order.RecipeId == "armor" && lacking.Count == 1 && lacking[0].Kind == "kumas" && sim.BoardMaterialFree("kumas") == 0, "iş emrinde eksik girdi kumaş değil");
            var stored = sim.Board.Equipment.Where(e => string.IsNullOrEmpty(e.OwnerId)).Select(e => e.Kind).OrderBy(k => k, StringComparer.Ordinal).ToList();
            Need(stored.SequenceEqual(new[] { "armor", "kit_tek" }), "depo " + string.Join(", ", stored));
            res.Notes.Add("erzak " + sim.Shelter.Supplies.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " · serbest "
                          + string.Join(", ", PlanningBoardData.MaterialKinds.Select(k => k + " " + sim.BoardMaterialFree(k))) + " · boşta " + Spare);
        }

        // ---------------------------------------------------------------- FR3

        /// <summary>
        /// FIN kartının durumu (uzun harekât, yalnız gerçek komutlar): her vardiya bekleyen olay güvenli seçenekle; vadesi gelen kuşatma
        /// bırakılır (<c>siege_yield</c>; deterministik kural "hepsini bırak"); ödül her bölgenin sonunda (tarif); aday grubu geri çevrilir;
        /// bölge bitince <c>LiberationFrontier</c>'ın ilk bölgesi; ilk <see cref="FinalIdle"/> vardiya boşta; <see cref="FinalFailAfter"/>
        /// bölge özgürken sıradaki kanada geri çekilen baskınlar alarm kuşatmaya varana dek (ilk kuşatmada biter; bırakılan kanat yeniden
        /// işgal olur, sonra yeniden alınır); on iki bölge 45. günün baskınıyla özgür (n = 46); son şalter aynı gün, Mars'ın kanatları
        /// 46, 48, 50. günlerde (aralarda boşta kapanış). Biten oyun kaydedilmez: görünüm bu simülasyondan kurulur.
        /// </summary>
        public static Result FR3()
        {
            var sim = AdmissionFixtures.NewSimulation(Seed, FinalBalance);
            var res = new Result { Sim = sim };
            bool failing = false, failed = false;
            int fails = 0;
            for (int guard = 0; guard < 120 && sim.S.Ending == null; guard++)
            {
                DecidePending(sim, res);
                int d = sim.S.Day;
                if (sim.SiegeDecisionDue)
                {
                    var sector = sim.PendingSiege.Sector;
                    Must(sim.YieldSector(), "g" + d + " kuşatma");
                    res.Notes.Add("g" + d + " kuşatma " + sector + " bırakıldı");
                    failing = false; failed = true;
                }
                Reward(sim, res);
                if ((sim.Admission?.Group.Count ?? 0) > 0) Must(sim.PassCandidates(), "g" + d + " kapı");
                if (!sim.MarsOpen && !sim.AllRegionsFree && sim.LiberationRegion(sim.S.Liberation.CurrentRegion).Completed)
                {
                    string pick = sim.LiberationFrontier.FirstOrDefault() ?? throw new InvalidOperationException("g" + d + ": cephe yok");
                    Must(sim.SelectLiberationRegion(pick), "g" + d + " cephe " + pick);
                    res.Notes.Add("g" + d + " cephe " + pick);
                }
                if (!failed && !failing && sim.S.Liberation.Regions.Count(r => r.Completed) == FinalFailAfter)
                {
                    failing = true;
                    res.Notes.Add("g" + d + " geri çekilmeler başlar");
                }
                bool raided = false;
                if (d >= FinalIdle && !sim.MarsOpen && !sim.AllRegionsFree)
                {
                    var next = sim.NextLiberationSector(sim.S.Liberation.CurrentRegion);
                    if (next != null && sim.LiberationRaidCheck(next.Id) == null)
                    {
                        Must(sim.StartLiberationRaid(next.Id), "g" + d + " baskın " + next.Id);
                        if (failing) { RaidChainFixture.Resolve(sim, RaidChainFixture.End.Retreat); fails++; }
                        else RaidChainFixture.Win(sim);
                        raided = true;
                    }
                }
                Reward(sim, res);
                if (sim.AllRegionsFree && !sim.MarsOpen && sim.S.Ending == null)
                {
                    res.LastRegionDay = d;
                    Must(sim.PullLastSwitch(), "g" + d + " son şalter");
                    res.Notes.Add("g" + d + " 12/12 · son şalter");
                }
                else if (sim.MarsOpen && !raided && res.LastRegionDay >= 0 && (d - res.LastRegionDay) % 2 == 1)
                {
                    var next = sim.NextLiberationSector(GameData.MarsId) ?? throw new InvalidOperationException("g" + d + ": Mars kanadı yok");
                    Must(sim.StartLiberationRaid(next.Id), "g" + d + " Mars " + next.Id);
                    RaidChainFixture.Win(sim);
                    res.Notes.Add("g" + d + " " + next.Id);
                }
                if (sim.S.Ending != null) break;
                Close(sim);
            }
            res.Notes.Add("geri çekilme " + fails);
            if (sim.S.Ending != "silme") throw new InvalidOperationException("son: " + (sim.S.Ending ?? "yok") + " (gün " + sim.S.Day + ")");
            if (!sim.MarsOpen || sim.S.Liberation.Mars.Sectors.Any(s => !s.Captured)) throw new InvalidOperationException("Mars 3/3 değil");
            int reoccupied = sim.Facility.Sieges.Count(e => e != null && (e.Outcome == "birak" || e.Outcome == "kendi" || e.Outcome == "dustu"));
            if (reoccupied == 0) throw new InvalidOperationException("yeniden işgal yok");
            res.Notes.Add("n " + (res.LastRegionDay + 1) + (res.LastRegionDay == FinalLastDay ? "" : " (tasarım 46)") + " · yeniden işgal " + reoccupied +
                          " · son gün " + sim.S.Day + " · ton " + (sim.VictoryTone ?? "-") + " · ölü " + sim.Board.People.Count(p => !p.Alive));
            return res;
        }

        // ---------------------------------------------------------------- FR3Until, KLSt, KLSa, KLSp (Ek 4 · E4 adım 0b)

        /// <summary>KLS kartının (KLSM) özgür bölge sayısı: tasarımda 7/12.</summary>
        public const int KlsRegions = 7;

        /// <summary>KLSt'nin durma koşulu: tam <see cref="KlsRegions"/> bölge özgür; bekleyen olay, kuşatma ve sunucu ödülü yok.</summary>
        public static bool KlsSealedStop(Simulation sim) =>
            sim.S.Liberation.Regions.Count(r => r.Completed) == KlsRegions && sim.PendingShelterEvent == null && sim.PendingSiege == null &&
            string.IsNullOrEmpty(sim.Facility?.PendingReward);

        /// <summary>KLSa'nın durma koşulu: on iki bölge özgür, ödül seçilmiş, kuşatma yok, Mars kapalı, oyun sürüyor (son şalter çekilebilir).</summary>
        public static bool KlsOpenStop(Simulation sim) =>
            sim.AllRegionsFree && !sim.MarsOpen && sim.S.Ending == null && sim.PendingSiege == null && string.IsNullOrEmpty(sim.Facility?.PendingReward);

        /// <summary>KLSp'nin durma koşulu: on iki bölge özgür, Mars kapalı, sunucu ödülü bekliyor (12/12'nin baskını kazanıldı, ödülden önce).</summary>
        public static bool KlsPendingStop(Simulation sim) =>
            sim.AllRegionsFree && !sim.MarsOpen && sim.S.Ending == null && !string.IsNullOrEmpty(sim.Facility?.PendingReward);

        /// <summary>
        /// <see cref="FR3"/>'ün aynı tarifi, aynı komutlar ve aynı notlarla; <paramref name="stop"/> her komuttan sonra (ve başta) sınanır, tutunca
        /// o anki simülasyon döner (kapanış yapılmaz). FR3'ün kendisi değişmez: bu ayrı döngü onun adım yardımcılarını paylaşır (FIN bayt aynı).
        /// Komut birimleri: olay kararı, kuşatma kararı, ödül, kapı, cephe seçimi, baskın (başlat + çözüm zinciri bir birim), son şalter, Mars
        /// baskını, kapanış (fiş + dosyalama bir birim). Koşul hiç tutmazsa (oyun biter ya da döngü sınırı) atar. Notlar FR3'ünkilerin önekidir.
        /// </summary>
        public static Result FR3Until(Func<Simulation, bool> stop, string what = "durma koşulu")
        {
            if (stop == null) throw new ArgumentNullException(nameof(stop));
            var sim = AdmissionFixtures.NewSimulation(Seed, FinalBalance);
            var res = new Result { Sim = sim };
            bool Hit(string after)
            {
                if (!stop(sim)) return false;
                res.StoppedAfter = "g" + sim.S.Day + " " + after;
                return true;
            }
            if (Hit("başta")) return res;
            bool failing = false, failed = false;
            int fails = 0;
            for (int guard = 0; guard < 120 && sim.S.Ending == null; guard++)
            {
                DecidePending(sim, res);
                if (Hit("olay kararı")) return res;
                int d = sim.S.Day;
                if (sim.SiegeDecisionDue)
                {
                    var sector = sim.PendingSiege.Sector;
                    Must(sim.YieldSector(), "g" + d + " kuşatma");
                    res.Notes.Add("g" + d + " kuşatma " + sector + " bırakıldı");
                    failing = false; failed = true;
                    if (Hit("kuşatma")) return res;
                }
                Reward(sim, res);
                if (Hit("ödül")) return res;
                if ((sim.Admission?.Group.Count ?? 0) > 0)
                {
                    Must(sim.PassCandidates(), "g" + d + " kapı");
                    if (Hit("kapı")) return res;
                }
                if (!sim.MarsOpen && !sim.AllRegionsFree && sim.LiberationRegion(sim.S.Liberation.CurrentRegion).Completed)
                {
                    string pick = sim.LiberationFrontier.FirstOrDefault() ?? throw new InvalidOperationException("g" + d + ": cephe yok");
                    Must(sim.SelectLiberationRegion(pick), "g" + d + " cephe " + pick);
                    res.Notes.Add("g" + d + " cephe " + pick);
                    if (Hit("cephe")) return res;
                }
                if (!failed && !failing && sim.S.Liberation.Regions.Count(r => r.Completed) == FinalFailAfter)
                {
                    failing = true;
                    res.Notes.Add("g" + d + " geri çekilmeler başlar");
                }
                bool raided = false;
                if (d >= FinalIdle && !sim.MarsOpen && !sim.AllRegionsFree)
                {
                    var next = sim.NextLiberationSector(sim.S.Liberation.CurrentRegion);
                    if (next != null && sim.LiberationRaidCheck(next.Id) == null)
                    {
                        Must(sim.StartLiberationRaid(next.Id), "g" + d + " baskın " + next.Id);
                        if (failing) { RaidChainFixture.Resolve(sim, RaidChainFixture.End.Retreat); fails++; }
                        else RaidChainFixture.Win(sim);
                        raided = true;
                        if (Hit("baskın " + next.Id)) return res;
                    }
                }
                Reward(sim, res);
                if (Hit("ödül")) return res;
                if (sim.AllRegionsFree && !sim.MarsOpen && sim.S.Ending == null)
                {
                    res.LastRegionDay = d;
                    Must(sim.PullLastSwitch(), "g" + d + " son şalter");
                    res.Notes.Add("g" + d + " 12/12 · son şalter");
                    if (Hit("son şalter")) return res;
                }
                else if (sim.MarsOpen && !raided && res.LastRegionDay >= 0 && (d - res.LastRegionDay) % 2 == 1)
                {
                    var next = sim.NextLiberationSector(GameData.MarsId) ?? throw new InvalidOperationException("g" + d + ": Mars kanadı yok");
                    Must(sim.StartLiberationRaid(next.Id), "g" + d + " Mars " + next.Id);
                    RaidChainFixture.Win(sim);
                    res.Notes.Add("g" + d + " " + next.Id);
                    if (Hit("Mars " + next.Id)) return res;
                }
                if (sim.S.Ending != null) break;
                Close(sim);
                if (Hit("kapanış")) return res;
            }
            throw new InvalidOperationException("FR3Until: " + what + " tutmadı (gün " + sim.S.Day + ", son " + (sim.S.Ending ?? "yok") + ", geri çekilme " + fails + ")");
        }

        /// <summary>
        /// KLS kartının durumu (KLSM): FR3'ün komutlarıyla <see cref="KlsRegions"/> bölge özgür (E3 notlarına göre g22, V.023; tasarım V.026:
        /// veri), bekleyen olay, kuşatma ve ödül yok; kapıda grup varsa gerçek komutla geri çevrilir (<c>candidate_pass</c>). Son şalter mühürlü
        /// ("mühürlü · 7/12 bölge"). Varamazsa atar.
        /// </summary>
        public static Result KLSt()
        {
            var res = FR3Until(KlsSealedStop, KlsRegions + "/12");
            var sim = res.Sim;
            int waiting = sim.Admission?.Group.Count ?? 0;
            if (waiting > 0)
            {
                Must(sim.PassCandidates(), "g" + sim.S.Day + " kapı");
                res.Notes.Add("g" + sim.S.Day + " kapıdaki " + waiting + " aday geri çevrildi");
            }
            int free = sim.S.Liberation.Regions.Count(r => r.Completed);
            if (free != KlsRegions) throw new InvalidOperationException("KLSt: özgür bölge " + free + " (beklenen " + KlsRegions + ")");
            if (sim.AllRegionsFree || sim.LastSwitchCheck() == null) throw new InvalidOperationException("KLSt: son şalter mühürlü değil");
            res.Notes.Add("gün " + sim.S.Day + " (V." + (sim.S.Day + 1).ToString("000") + (sim.S.Day + 1 == 26 ? "" : "; tasarım V.026") + ") · " + free + "/" +
                          sim.S.Liberation.Regions.Count);
            return res;
        }

        /// <summary>KLSa (bilgi): 12/12, son bölgenin ödülü seçilmiş, <c>PullLastSwitch</c>'ten önce (şalter çekilebilir, amber). Bekleyen olay
        /// güvenli seçenekle, kapıdaki grup geri çevrilir (gerçek komutlar).</summary>
        public static Result KLSa()
        {
            var res = FR3Until(KlsOpenStop, "12/12 · ödül seçildi");
            var sim = res.Sim;
            DecidePending(sim, res);
            int waiting = sim.Admission?.Group.Count ?? 0;
            if (waiting > 0)
            {
                Must(sim.PassCandidates(), "g" + sim.S.Day + " kapı");
                res.Notes.Add("g" + sim.S.Day + " kapıdaki " + waiting + " aday geri çevrildi");
            }
            string why = sim.LastSwitchCheck();
            if (why != null) throw new InvalidOperationException("KLSa: şalter çekilebilir değil: " + why);
            res.Notes.Add("gün " + sim.S.Day + " · 12/12 · çekilebilir");
            return res;
        }

        /// <summary>KLSp (bilgi): 12/12'nin baskını kazanıldı, sunucu ödülü bekliyor (karar bekleyen şalter; KLSP).</summary>
        public static Result KLSp()
        {
            var res = FR3Until(KlsPendingStop, "12/12 · ödül bekliyor");
            var sim = res.Sim;
            res.Notes.Add("gün " + sim.S.Day + " · 12/12 · ödül " + sim.Facility.PendingReward + " bekliyor · " + (sim.LastSwitchCheck() ?? "-"));
            return res;
        }
    }
}
