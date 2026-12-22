using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Corrigible.Core
{
    public sealed partial class Simulation
    {
        public PlanningBoardState Board => Shelter?.Plan;
        internal bool BoardMayAdvance => Board == null || Board.Filing;

        /// <summary>
        /// Tarif defteri: baştan açık altı tarif, ardından sunucu ödülüyle açılan temel ekipman tarifleri açılış
        /// sırasıyla (<see cref="FacilityState.Recipes"/>; tesis aşama 8). Eski sayfaların dizini kaymaz; açılan tarif harekât boyunca
        /// kapanmaz. Cevap tarifleri (aşama 10) yeni sayfa açmaz: önlem defteri açıkken temel tarifin sayfası aynı dizinde, aynı kimlikle
        /// cevaba dönüşür (<see cref="AnswerPage"/>; Söküm anahtarı Levye'nin sayfasını). Kilitli tarif listede olmadığı için
        /// <see cref="QueueProduction"/> onu reddeder.
        /// </summary>
        public List<BoardRecipe> BoardRecipes
        {
            get
            {
                var list = new List<BoardRecipe>
                {
                    Recipe("armor", Loc.T("Zırh plakası"), "armor", B.boardArmorTurns, "metal", B.boardArmorMetal, "kumas", B.boardArmorCloth),
                    Recipe("emp_cell", Loc.T("EMP hücresi"), "emp_cell", B.boardEmpTurns, "metal", B.boardEmpMetal, "devre", B.boardEmpCircuits),
                    // Saha kitleri (kayıt 28): Levye, EMP kiti, Kanca; kişi kaybı defterdeki sayfaları kapatmaz.
                    KitRecipe("kit_tek", PlanningBoardData.EquipmentName("kit_tek")),
                    KitRecipe("kit_emp", PlanningBoardData.EquipmentName("kit_emp")),
                    KitRecipe("kit_ana", PlanningBoardData.EquipmentName("kit_ana")),
                };
                if (Facility != null)
                {
                    bool workbench = Facility.Perks.Contains(FacilityGear.Workbench);
                    foreach (string id in Facility.Recipes)
                        if (FacilityGear.IsGear(id)) list.Add(AnswerPage(FacilityGear.Recipe(B, id, workbench)));
                }
                return list;
            }
        }

        /// <summary>Eksik saha kiti: panoda o türden şarjı olan hiçbir eşya yok (sahibi kim olursa olsun, kişiye bağlı olan da sayılır).</summary>
        public bool BoardKitMissing(string kind) => Board != null && kind != null && kind.StartsWith("kit_", StringComparison.Ordinal)
            && !Board.Equipment.Any(e => e.Kind == kind && e.Charges > 0);

        /// <summary>
        /// Depo tavanına (<c>boardEquipmentCapacity</c>) sayılan teçhizat. Kişiye bağlı eşya sahibinin üzerindedir, depoda yer tutmaz:
        /// tavan dolu olsa da verilir ve ne üretimi ne de fişi durdurur (kapıdan alınan aday vardiyayı durduramaz).
        /// </summary>
        public int BoardDepotCount => Board == null ? 0 : Board.Equipment.Count(e => !e.Bound);

        /// <summary>Kit kilidi: eksik saha kitinin tarifi devre istemez (ya da <c>boardMissingKitCircuits</c> kadar ister). Aşama 10: Söküm
        /// anahtarı açıkken Levye'nin sayfası cevap sürümüdür (+ devre, eksik kit indiriminin üstüne; <see cref="AnswerPage"/>), eksik
        /// kit yolu ve otomatik yol da bunu kullanır (<see cref="BoardRecipe.Reward"/> false kalır).</summary>
        BoardRecipe KitRecipe(string kind, string name) =>
            AnswerPage(Recipe(kind, name, kind, B.boardKitTurns, "metal", B.boardKitMetal, "devre", BoardKitMissing(kind) ? B.boardMissingKitCircuits : B.boardKitCircuits));

        /// <summary>Sıfır adetli girdi tarife yazılmaz.</summary>
        static BoardRecipe Recipe(string id, string name, string output, int turns, string first, int firstCount, string second, int secondCount)
        {
            var recipe = new BoardRecipe { Id = id, Name = name, Output = output, Turns = Math.Max(1, turns) };
            if (firstCount > 0) recipe.Inputs.Add(new BoardMaterial { Kind = first, Quantity = firstCount });
            if (secondCount > 0) recipe.Inputs.Add(new BoardMaterial { Kind = second, Quantity = secondCount });
            return recipe;
        }

        void SetupPlanningBoard()
        {
            if (!B.planningBoardEnabled || Shelter == null) return;
            Shelter.Plan = new PlanningBoardState { Shift = S.Day };
            var names = new List<string>(CandidateData.Founders);
            for (int i = names.Count - 1; i > 0; i--)
            {
                int other = (int)Math.Floor(S.Rng.Next() * (i + 1));
                string hold = names[i]; names[i] = names[other]; names[other] = hold;
            }
            // Kayıt 24: bakım ve ikmal kurucuları (6. ve 7.) Boşta başlar
            string[] jobs = { "tek", "emp", "ana", "craft", "cook", "rest", "rest", "rest" };
            int count = Math.Min(Math.Max(3, B.boardStartResidents), Math.Max(3, B.boardResidentCapacity));
            for (int i = 0; i < count; i++)
            {
                var person = CreateBoardResident("sakin-" + (i + 1).ToString(CultureInfo.InvariantCulture), names[i % names.Count], i);
                person.Job = i < jobs.Length ? jobs[i] : "rest";
                Board.People.Add(person);
            }
            Board.NextResidentId = count + 1;
            AddBoardMaterial("metal", B.boardStartMetal);
            AddBoardMaterial("devre", B.boardStartCircuits);
            AddBoardMaterial("kumas", B.boardStartCloth);
            AddBoardMaterial("kimyasal", B.boardStartChemicals);
            // Kayıt 28: kadronun üç kurucusu birer saha kitiyle başlar (Levye, EMP kiti, Kanca)
            for (int i = 0; i < PlanningBoardData.KitKinds.Length; i++) AddBoardEquipment(PlanningBoardData.KitKinds[i], Board.People[i].Id);
            for (int i = 0; i < Math.Max(0, B.boardStartArmor); i++) AddBoardEquipment("armor", i < 2 ? Board.People[i].Id : null);
            Shelter.Supplies = Math.Min(B.boardSuppliesCapacity, Math.Max(0, B.boardStartSupplies));
            Shelter.Population = Board.People.Count(p => p.Alive);
            // Eski anonim oda işçileri, yedekler ve plaka stoku yeni panoda ikinci katkı sağlamaz.
            foreach (var room in Shelter.Rooms) room.Workers = 0;
            Shelter.Reserves.Clear();
            Shelter.Plates = 0;
            SyncBoardMaterialTotal();
        }

        /// <summary>
        /// Kurucu üretimi: çekim sırası (konu yalnız dizin dışındaysa, sonra profil) kayıt biçiminin parçasıdır. Konusu dizinden gelen ilk
        /// yedi kurucu çekimsizdir (<see cref="FounderSubjects"/>: kadronun üçü ve sonraki ikisi saha, birer üretim ve mutfak); kayıt 28'de
        /// rollerin üç konusu SAHA'da birleşti.
        /// </summary>
        ResidentState CreateBoardResident(string id, string name, int index)
        {
            string[] subjects = PlanningBoardData.Subjects;
            string subject = index >= 0 && index < FounderSubjects.Length ? FounderSubjects[index] : subjects[(int)Math.Floor(S.Rng.Next() * subjects.Length)];
            int profile = (int)Math.Floor(S.Rng.Next() * 4);
            return MakeBoardResident(id, name, subject, profile);
        }

        /// <summary>İlk yedi kurucunun konusu (kayıt 24'ün dizin mod 5 sırası; saha rolleri SAHA oldu).</summary>
        static readonly string[] FounderSubjects =
        {
            PlanningBoardData.FieldSubject, PlanningBoardData.FieldSubject, PlanningBoardData.FieldSubject, "craft", "cook",
            PlanningBoardData.FieldSubject, PlanningBoardData.FieldSubject,
        };

        /// <summary>HAREKET'in tabanı (<see cref="Balance.boardMinFieldMove"/>, en az 1).</summary>
        int MinMove => Math.Max(1, B.boardMinFieldMove);

        /// <summary>Kişi kartını verilen konu ve profilden kurar; RNG çekmez.</summary>
        ResidentState MakeBoardResident(string id, string name, string subject, int profile)
        {
            int step = Math.Max(0, B.boardProfileStatStep);
            var p = new ResidentState
            {
                Id = id, Name = name, MaxHp = Math.Max(2, B.boardBaseHp), Move = Math.Max(MinMove, B.boardBaseMove), Power = Math.Max(1, B.boardBasePower),
                Profession = ProfessionName(subject, profile), TrainingSubject = subject, Job = "rest"
            };
            switch (profile)
            {
                case 0: p.MaxHp += step; p.Move = Math.Max(MinMove, p.Move - step); p.Trait = Loc.N("Dayanıklı, ağır adımlı"); break;
                case 1: p.MaxHp = Math.Max(2, p.MaxHp - step); p.Move += step; p.Trait = Loc.N("Çevik, narin"); break;
                case 2: p.Power += step; p.Move = Math.Max(MinMove, p.Move - step); p.Trait = Loc.N("Güçlü, temkinli"); break;
                default: p.Trait = Loc.N("Dengeli, saha deneyimi az"); break;
            }
            p.Hp = p.MaxHp;
            p.Experience.Add(new ResidentSkill { Subject = subject, Points = B.boardTrainedAt });
            return p;
        }

        /// <summary>Meslek (kart süsü): saha konusunda profile göre üç eski saha mesleğinden biri.</summary>
        static string ProfessionName(string subject, int profile)
        {
            switch (subject)
            {
                case PlanningBoardData.FieldSubject:
                    return profile == 0 ? Loc.N("Elektrikçi") : profile == 1 ? Loc.N("Haberleşmeci") : Loc.N("Elektronikçi");
                case "craft": return Loc.N("Tamirci");
                default: return Loc.N("Aşçı");
            }
        }

        public int BoardSkillTier(ResidentState person, string subject)
        {
            int xp = person?.Skill(subject) ?? 0;
            return xp >= B.boardExpertAt ? 3 : xp >= B.boardExperiencedAt ? 2 : xp >= B.boardTrainedAt ? 1 : 0;
        }

        public void BoardGainExperience(ResidentState person, string subject)
        {
            if (person == null || !person.Alive || !PlanningBoardData.Subjects.Contains(subject)) return;
            GainBoardExperience(person, subject, B.boardWorkGain);
        }

        void GainBoardExperience(ResidentState person, string subject, int amount)
        {
            var skill = person.Experience.FirstOrDefault(x => x.Subject == subject);
            if (skill == null) { skill = new ResidentSkill { Subject = subject }; person.Experience.Add(skill); }
            skill.Points = Math.Min(Math.Max(0, B.boardExpertAt), skill.Points + Math.Max(0, amount));
        }

        string BoardCommandCheck()
        {
            if (S.Ending != null) return Loc.T("Oyun bitti.");
            if (Board == null) return Loc.T("Bu kayıtta vardiya panosu yok.");
            if (S.Raid != null) return Loc.T("Baskın sürerken plan değiştirilemez.");
            return null;
        }

        string BoardResidentJobCheck(ResidentState person, string job)
        {
            if (person == null || !person.Alive) return Loc.T("Bu sakin görev alamıyor.");
            if (!PlanningBoardData.Jobs.Contains(job)) return Loc.T("Böyle bir görev yok.");
            if (job == "rest") return null;
            if (person.Down > 0 || person.Hp <= 0) return Loc.T("Yatan yaralı önce dinlenmeli.");
            if (person.Isolated) return Loc.T("Tecritteki sakin görev alamaz.");
            if (S.Day < (Admission?.File(person.Id)?.IdleUntil ?? -1)) return Loc.T("Bu sakin bu vardiya görev alamaz.");
            // Olay kısıtı: yalnız Boşta açık. Kısıtı yalnız olay kararı kurar; olaylar kapalıyken kimse kısıtlı olmaz.
            if (person.Restricted) return Loc.T("Kısıtlı sakin bu göreve erişemez.");
            return null;
        }

        public string AssignResidentCheck(string personId, string jobId)
        {
            string why = BoardCommandCheck();
            if (why != null) return why;
            var person = Board.Person(personId);
            why = BoardResidentJobCheck(person, jobId);
            if (why != null) return why;
            if (person.Job == jobId) return Loc.T("Kişi zaten bu görevde.");
            // Gelişim yuvasına yalnız DevelopResident girer (yuvanın kendi denetimleri); takas da birini yuvaya sokamaz
            if (PlanningBoardData.IsDevelop(jobId)) return Loc.T("Gelişim yuvasına sürükle.");
            var other = jobId == "rest" ? null : Board.People.FirstOrDefault(p => p.Alive && p.Id != personId && p.Job == jobId);
            if (other != null)
            {
                if (PlanningBoardData.IsDevelop(person.Job)) return Loc.T("Gelişimdeki kişi takas edilemez; önce Boşta'ya al.");
                why = BoardResidentJobCheck(other, person.Job);
                if (why != null) return why;
            }
            return null;
        }

        public ActResult AssignResident(string personId, string jobId) => RunCommand(() =>
        {
            string why = AssignResidentCheck(personId, jobId);
            if (why != null) return ActResult.Fail(why);
            var person = Board.Person(personId);
            var other = jobId == "rest" ? null : Board.People.FirstOrDefault(p => p.Alive && p.Id != personId && p.Job == jobId);
            if (other != null) other.Job = person.Job;
            person.Job = jobId;
            person.Growth = 0;
            return ActResult.Success(Loc.F("{0}: {1}.", person.Name, PlanningBoardData.JobName(jobId)));
        }, "board_assign", personId, jobId);

        /// <summary>
        /// KARAKTER GELİŞTİRME (kayıt 24, Rev6 S25) denetimi: <paramref name="track"/> "har" (HAREKET +1) ya da "can" (CAN +1). Yuva tek
        /// kişiliktir (takas yok); yatan, tecritteki, kısıtlı ve bu vardiya görev alamayan kişi giremez; HAREKET <c>boardMaxFieldMove</c>'da,
        /// CAN kişinin <c>boardDevelopMaxHpGain</c> gelişiminden sonra durur.
        /// </summary>
        public string DevelopResidentCheck(string personId, string track)
        {
            string why = BoardCommandCheck();
            if (why != null) return why;
            string job = PlanningBoardData.DevelopJob(track);
            if (job == null) return Loc.T("Böyle bir gelişim yuvası yok.");
            var person = Board.Person(personId);
            why = BoardResidentJobCheck(person, job);
            if (why != null) return why;
            if (person.Job == job) return Loc.T("Kişi zaten bu yuvada.");
            if (Board.People.Any(p => p.Alive && p.Id != personId && p.Job == job)) return Loc.T("Yuva dolu.");
            if (track == "har" && person.Move >= B.boardMaxFieldMove) return Loc.T("HAREKET en yüksek değerde.");
            if (track == "can" && person.HpGains >= Math.Max(0, B.boardDevelopMaxHpGain)) return Loc.T("CAN gelişimi tamamlandı.");
            return null;
        }

        /// <summary>Kişiyi gelişim yuvasına alır; sayaç sıfırdan başlar. Kayıtta <c>board_develop</c>.</summary>
        public ActResult DevelopResident(string personId, string track) => RunCommand(() =>
        {
            string why = DevelopResidentCheck(personId, track);
            if (why != null) return ActResult.Fail(why);
            var person = Board.Person(personId);
            person.Job = PlanningBoardData.DevelopJob(track);
            person.Growth = 0;
            return ActResult.Success(Loc.F("{0}: {1}.", person.Name, PlanningBoardData.JobName(person.Job)));
        }, "board_develop", personId, track);

        public ActResult EquipResident(string equipmentId, string personId) => RunCommand(() =>
        {
            string why = BoardCommandCheck();
            if (why != null) return ActResult.Fail(why);
            var equipment = Board.EquipmentItem(equipmentId);
            if (equipment == null || equipment.Charges <= 0) return ActResult.Fail(Loc.T("Bu eşya depoda veya kişide bulunmuyor."));
            personId = string.IsNullOrEmpty(personId) ? null : personId;
            var person = personId == null ? null : Board.Person(personId);
            if (personId != null && (person == null || !person.Alive || person.Restricted || person.Isolated)) return ActResult.Fail(Loc.T("Bu sakin teçhizat kullanamıyor."));
            if (equipment.OwnerId == personId) return ActResult.Fail(Loc.T("Eşya zaten bu cepte."));
            if (equipment.Bound) return ActResult.Fail(Loc.T("Bu teçhizat sahibine bağlı; devredilemez."));
            if (person != null)
            {
                // Kayıt 28: üç satır, her biri herhangi bir eşya. Aynı türden ikincisi taşınmaz; yardımcı ekipman en fazla bir tanedir
                // ve yenisi gelince eskisi eşyanın geldiği yere döner (takas). Dolu kişiye başka eşya konmaz.
                var held = Board.Equipment.Where(e => e.Id != equipmentId && e.OwnerId == personId).ToList();
                if (held.Any(e => e.Kind == equipment.Kind)) return ActResult.Fail(Loc.T("Aynı eşyadan ikincisi taşınmaz."));
                var old = FacilityGear.IsGear(equipment.Kind) ? held.FirstOrDefault(e => FacilityGear.IsGear(e.Kind)) : null;
                // Takas, kişiye bağlı eşyayı başkasının cebine ya da depoya geçiremez.
                if (old != null && old.Bound) return ActResult.Fail(Loc.T("Bu cebi kişinin kendi teçhizatı tutuyor."));
                if (old == null && held.Count >= PlanningBoardData.MaxItems) return ActResult.Fail(Loc.T("Kişi en fazla üç eşya taşır."));
                if (old != null) old.OwnerId = equipment.OwnerId;
            }
            equipment.OwnerId = personId;
            return ActResult.Success(Loc.T("Teçhizat yerleştirildi."));
        }, "board_equip", equipmentId, personId);

        public int BoardMaterialFree(string kind) => Board == null ? 0 : Math.Max(0, (Board.Material(kind)?.Quantity ?? 0)
            - Board.Orders.Where(o => !o.Started).Sum(o => o.Reserves.Where(r => r.Kind == kind).Sum(r => r.Quantity))
            - Board.ProductionInputs.Where(m => m.Kind == kind).Sum(m => m.Quantity));

        /// <summary>Yeni üretim yolu ayrı bir komutla açılır; eski kayıtların komut sonuçları korunur.</summary>
        public ActResult EnableAutomaticProduction() => RunCommand(() =>
        {
            var why=BoardCommandCheck(); if(why!=null)return ActResult.Fail(why);
            if(Board.AutomaticProduction)return ActResult.Fail(Loc.T("Otomatik üretim zaten açık."));
            Board.Orders.RemoveAll(o=>!o.Started);
            Board.AutomaticProduction=true;
            return ActResult.Success(Loc.T("Üretim alanı hammaddelerle çalışır."));
        }, "board_auto");

        public ActResult StageProductionMaterial(string kind,int amount) => RunCommand(() =>
        {
            var why=BoardCommandCheck();if(why!=null)return ActResult.Fail(why);
            if(!Board.AutomaticProduction||!PlanningBoardData.MaterialKinds.Contains(kind)||amount<0)return ActResult.Fail(Loc.T("Geçerli hammadde miktarı seç."));
            var input=Board.ProductionInputs.FirstOrDefault(m=>m.Kind==kind);int old=input?.Quantity??0;
            if(amount==old||amount>BoardMaterialFree(kind)+old)return ActResult.Fail(Loc.T("Serbest hammadde yetersiz veya miktar aynı."));
            if(input==null){input=new BoardMaterial{Kind=kind};Board.ProductionInputs.Add(input);}input.Quantity=amount;
            return ActResult.Success(Loc.T("Hammadde üretim alanına kondu; uygun tarif varsa kapanışta işlenir."));
        }, "board_stage",kind,amount.ToString(CultureInfo.InvariantCulture));

        /// <summary>Otomatik yol yalnız baştan açık tarifleri tanır (ödül tarifleri girdiden ayırt edilemez: örme ve vinç = zırh; tesis aşama 8).</summary>
        public BoardRecipe AutomaticProductionRecipe => Board==null ? null : BoardRecipes
            .Where(r=>!r.Reward&&r.Inputs.All(m=>Board.ProductionInputs.Where(i=>i.Kind==m.Kind).Sum(i=>i.Quantity)>=m.Quantity))
            .OrderBy(r=>BoardKitMissing(r.Output)?0:1).FirstOrDefault();

        /// <summary>Pano önizlemesi ve yeni hurda komutu aynı gerekçeyi kullanır.</summary>
        public string ScrapEquipmentCheck(string equipmentId) => CheckScrap(equipmentId, false, out _);

        string CheckScrap(string equipmentId, bool previouslyRecorded, out BoardEquipment equipment)
        {
            equipment = null;
            string why = BoardCommandCheck();
            if (why != null) return why;
            equipment = Board.EquipmentItem(equipmentId);
            if (equipment == null) return Loc.T("Hurdaya ayrılabilen bir eşya seç.");
            if (!previouslyRecorded && equipment.Kind == FacilityGear.Dog) return Loc.T("Köpek hurdaya atılmaz.");
            return equipment.Bound ? Loc.T("Bu teçhizat sahibine bağlı; sökülemez.") : null;
        }

        public ActResult ScrapEquipment(string equipmentId) => ScrapEquipment(equipmentId, previouslyRecorded: false);

        // Aşama 15 Core komutu köpeği de kabul ediyordu. Yalnız kaydedilmiş sonucun tekrarında eski izin geçerlidir.
        internal ActResult ScrapEquipment(string equipmentId, bool previouslyRecorded) => RunCommand(() =>
        {
            string why = CheckScrap(equipmentId, previouslyRecorded, out var equipment);
            if (why != null) return ActResult.Fail(why);
            Board.Equipment.Remove(equipment);
            AddBoardMaterial("metal", B.boardScrapMetal);
            return ActResult.Success(Loc.F("{0} hurdaya ayrıldı; {1} metal kazanıldı.", PlanningBoardData.EquipmentName(equipment.Kind), Math.Max(0, B.boardScrapMetal)));
        }, "board_scrap", equipmentId);

        public ActResult QueueProduction(string recipeId) => RunCommand(() =>
        {
            string why = BoardCommandCheck();
            if (why != null) return ActResult.Fail(why);
            if (Board.Orders.Count != 0) return ActResult.Fail(Loc.T("Önce mevcut üretim emrini tamamla veya iptal et."));
            var recipe = BoardRecipes.FirstOrDefault(r => r.Id == recipeId);
            if (recipe == null) return ActResult.Fail(Loc.T("Böyle bir tarif yok."));
            Board.Orders.Add(new BoardProductionOrder { Id = "is-" + (Board.NextOrderId++).ToString(CultureInfo.InvariantCulture), RecipeId = recipeId, Remaining = recipe.Turns });
            return ActResult.Success(Loc.F("{0} iş emri açıldı. Girdileri ayır.", recipe.Name));
        }, "board_queue", recipeId);

        /// <summary>Geçerli miktar, bu girdinin emirde ayrılmış toplamıdır; tekrar bırakmak ödeme yapmaz.</summary>
        public ActResult ReserveProductionMaterial(string materialKind, int amount) => RunCommand(() =>
        {
            string why = BoardCommandCheck();
            if (why != null) return ActResult.Fail(why);
            var order = Board.Orders.FirstOrDefault();
            if (order == null || order.Started) return ActResult.Fail(Loc.T("Girdisi ayrılabilen bir taslak iş yok."));
            var recipe = BoardRecipes.First(r => r.Id == order.RecipeId);
            int need = recipe.Inputs.FirstOrDefault(i => i.Kind == materialKind)?.Quantity ?? 0;
            var reserve = order.Reserves.FirstOrDefault(i => i.Kind == materialKind);
            int old = reserve?.Quantity ?? 0;
            if (amount < 0 || amount > need || need == 0) return ActResult.Fail(Loc.T("Bu tarif için uygun tür ve miktarı ayır."));
            if (amount == old) return ActResult.Fail(Loc.T("Bu miktar zaten ayrılmış."));
            if (amount > BoardMaterialFree(materialKind) + old) return ActResult.Fail(Loc.T("Serbest hammadde yetersiz."));
            if (reserve == null) { reserve = new BoardMaterial { Kind = materialKind }; order.Reserves.Add(reserve); }
            reserve.Quantity = amount;
            return ActResult.Success(Loc.T("Hammadde iş emrine ayrıldı; kapanışta ödenecek."));
        }, "board_reserve", materialKind, amount.ToString(CultureInfo.InvariantCulture));

        public ActResult CancelProduction(string orderId) => RunCommand(() =>
        {
            string why = BoardCommandCheck();
            if (why != null) return ActResult.Fail(why);
            var order = Board.Order(orderId);
            if (order == null) return ActResult.Fail(Loc.T("Böyle bir iş emri yok."));
            Board.Orders.Remove(order);
            return ActResult.Success(order.Started ? Loc.T("İş iptal edildi. Tüketilen girdiler geri dönmez.") : Loc.T("İş iptal edildi. Ayrılan girdiler serbest bırakıldı."));
        }, "board_cancel", orderId);

        public string BoardPlanCheck()
        {
            string why = BoardCommandCheck();
            if (why != null) return why;
            foreach (var person in Board.People.Where(p => p.Alive))
            {
                why = BoardResidentJobCheck(person, person.Job);
                if (why != null) return Loc.F("{0}: {1}", person.Name, why);
            }
            foreach (var order in Board.Orders.Where(o => !o.Started))
            {
                var recipe = BoardRecipes.FirstOrDefault(r => r.Id == order.RecipeId);
                if (recipe == null) return Loc.T("İş emrinin tarifi bulunamadı.");
                foreach (var input in recipe.Inputs)
                    if (order.Reserves.Where(r => r.Kind == input.Kind).Sum(r => r.Quantity) != input.Quantity)
                        return Loc.F("{0}: {1} adedi {2} olmalı.", recipe.Name, PlanningBoardData.MaterialName(input.Kind), input.Quantity);
            }
            if (Board.Orders.Count > 0 && BoardDepotCount >= B.boardEquipmentCapacity)
                return Loc.T("Teçhizat deposu dolu. Üretimden önce yer aç.");
            return null;
        }

        public double BoardFoodPreview
            => Board == null ? 0 : Math.Min(Math.Max(0, B.boardSuppliesCapacity), Math.Max(0, Shelter.Supplies + BoardFoodBalance)) - Shelter.Supplies;

        double BoardFoodBalance
        {
            get
            {
                if (Board == null) return 0;
                // Obur kişi tayının katını yer. Obur yokken çarpan tam olarak canlı sayısıdır (eski değerle bit düzeyinde aynı).
                double consumption = BoardRawConsumption;
                // Yarım tayın, aşçı tasarrufu düşüldükten sonra çarpılır. Yarım tayın yokken aritmetik eskisiyle bit düzeyinde aynıdır.
                if (HalfRationActive) consumption *= Math.Max(0, B.halfRationFactor);
                double gain = 0;
                // Erzak taksiti kazanca burada eklenir ki fiş ön izlemesi ile kapanış aynı sayıyı yazsın.
                int sacks = SupplyFiles(f => f.SupplyInstallments > 0).Count();
                if (sacks > 0) gain += sacks * Math.Max(0, B.perkSupplies) / Math.Max(1, B.perkSupplyShifts);
                return gain - Math.Max(0, consumption);
            }
        }

        /// <summary>Tam tayınla vardiya tüketimi: kişi başı tayın (obur katıyla), aşçı tasarrufu düşülmüş. Karartmada aşçı sayılmaz.</summary>
        double BoardRawConsumption
        {
            get
            {
                int gluttons = SupplyFiles(f => f.Perks.Contains("obur")).Count();
                double consumption = (Board.People.Count(p => p.Alive) + gluttons * (Math.Max(1, B.perkDoubleRationFactor) - 1)) * Math.Max(0, B.boardSuppliesPerResident);
                var cook = BlackoutActive ? null : Board.People.FirstOrDefault(p => p.Alive && p.Down <= 0 && p.Hp > 0 && p.Job == "cook");
                if (cook != null) consumption -= Math.Min(consumption * B.boardCookingMaxSavingFraction, B.boardCookSaving + BoardSkillTier(cook, "cook") * B.boardCookSavingPerTier);
                return consumption;
            }
        }

        /// <summary>Bu vardiyanın tam tayınla tüketimi (yarım tayın çarpanı uygulanmadan); olay eşikleri bunu okur.</summary>
        public double BoardConsumption => Board == null ? 0 : Math.Max(0, BoardRawConsumption);

        /// <summary>Sığınakta yaşayan (panoda duran, canlı, ayrılmamış) kişilerin dosyaları; yatan kişi de sayılır.</summary>
        IEnumerable<ResidentAdmissionFile> SupplyFiles(Func<ResidentAdmissionFile, bool> match) => Admission == null
            ? Enumerable.Empty<ResidentAdmissionFile>()
            : Admission.Files.Where(f => !f.Departed && f.Resident.Alive && match(f) && Board.People.Contains(f.Resident));

        public ActResult PrintShift() => RunCommand(() =>
        {
            string why = BoardPlanCheck();
            if (why != null) return ActResult.Fail(why);
            // Açık olay fişi kilitler (baskın emrini değil); hedefi gitmiş olay önce kendiliğinden kapanır.
            CloseOrphanShelterEvent();
            why = ShelterEventPrintCheck();
            if (why != null) return ActResult.Fail(why);
            if (Board.Printed) return ActResult.Fail(Loc.T("Bu vardiyanın fişi zaten çıkış tepsisinde."));
            Board.Printed = true;
            Board.ReceiptId = "vardiya-" + S.Day.ToString(CultureInfo.InvariantCulture);
            Board.ReceiptText = BuildBoardReceipt();
            return ActResult.Success(Loc.T("Devir fişi basıldı. Günü bitirmek için devir kutusuna bırak."));
        }, "board_print");

        public ActResult FileShift(string receiptId)
        {
            // Plan fişten sonra da değişebildiği için kapanışta yeniden denetlenir
            string why = BoardPlanCheck();
            if (why != null) return ActResult.Fail(why);
            if (!Board.Printed || string.IsNullOrEmpty(receiptId) || Board.ReceiptId != receiptId || Board.LastFiledReceiptId == receiptId)
                return ActResult.Fail(Loc.T("Bu fiş bu vardiyanın etkin devir fişi değil."));
            // Fişten sonraki baskının açtığı olay da karara bağlanmadan vardiya kapanmaz
            why = ShelterEventPrintCheck();
            if (why != null) return ActResult.Fail(why);
            // Komut eski güne yazılır. Yeniden oynatma aynı fişi bir kez kapatıp bir gün ilerler.
            var result = Rec(ActResult.Success(Loc.T("Vardiya devredildi.")), "board_file", receiptId);
            Board.LastFiledReceiptId = receiptId;
            Board.Filing = true;
            Step();
            return result;
        }

        /// <summary>Planın o dildeki salt okunur baskısı; zaman veya komut üretmez.</summary>
        public string BoardReceiptPreview => Board == null ? null : BuildBoardReceipt();

        string BuildBoardReceipt()
        {
            var lines = new List<string> { Loc.F("Vardiya {0} · Devir fişi", S.Day + 1) };
            foreach (var person in Board.People.Where(p => p.Alive))
                lines.Add(Loc.F("{0}: {1}", person.Name, PlanningBoardData.JobName(person.Job)));
            if (!string.IsNullOrEmpty(Board.RaidSummary)) lines.Add(Board.RaidSummary);
            lines.Add(Loc.F("Beklenen erzak değişimi: {0:0.##}", BoardFoodPreview));
            foreach (var order in Board.Orders)
            {
                var recipe = BoardRecipes.First(r => r.Id == order.RecipeId);
                lines.Add(Loc.F("{0}: kalan {1} vardiya.", recipe.Name, order.Remaining));
            }
            if(Board.AutomaticProduction)lines.Add(Loc.F("Üretim alanı: {0}",AutomaticProductionRecipe?.Name??Loc.T("Uygun tarif yok; malzemeler korunur.")));
            foreach (var person in Board.People.Where(p => p.Alive && PlanningBoardData.IsDevelop(p.Job)))
                lines.Add(Loc.F("{0}: gelişim {1} {2}/{3}", person.Name, person.Job == PlanningBoardData.DevelopMove ? Loc.T("HAREKET") : Loc.T("CAN"),
                    Math.Min(person.Growth + 1, Math.Max(1, B.boardDevelopShifts)), Math.Max(1, B.boardDevelopShifts)));
            if (B.shelterEventsEnabled && Shelter != null)
            {
                if (Shelter.HungryStreak > 0) lines.Add(Loc.F("ERZAK · aç vardiya: {0}.", Shelter.HungryStreak));
                var deserter = NextDeserter;
                if (deserter != null) lines.Add(Loc.F("ERZAK · açlık sürerse {0} ayrılır.", deserter.Name));
                if (HalfRationActive) lines.Add(Loc.F("ERZAK · yarım tayın, {0} vardiya kaldı.", HalfRationShiftsLeft));
                // Sorgu ifşayı eşiğin altına indirince uyarı o anda kalkar: satır da kalkar.
                if (LocationCompromised)
                    lines.Add(!Shelter.FallPending ? Loc.T("İFŞA · eşikte: bu kapanışta konum çözülür.")
                        : FallShiftsLeft > 1 ? Loc.F("İFŞA · konum çözüldü: bu vardiya dahil {0} vardiya kaldı.", FallShiftsLeft)
                        : Loc.T("İFŞA · konum çözüldü: bu vardiya son vardiya."));
                // Terk sayacı bu kapanıştan sonraki değeriyle yazılır (ilk eksik vardiya da görünür); eşiğe varacaksa son satırı.
                if (UnderstaffedCounting)
                {
                    int next = UnderstaffedAtClose;
                    lines.Add(next >= B.abandonUnderstaffedShifts
                        ? Loc.F("SIĞINAK EKSİK · {0}/{1}: bu kapanışta sığınak boşalır.", next, B.abandonUnderstaffedShifts)
                        : Loc.F("SIĞINAK EKSİK · {0}/{1}.", next, B.abandonUnderstaffedShifts));
                }
            }
            if (Admission != null && Admission.Group.Count > 0)
            {
                lines.Add(Loc.F("KAPI · {0} aday bekliyor.", Admission.Group.Count));
                if (S.Day + 1 >= Admission.GroupWaitingUntil) lines.Add(Loc.T("KAPI · son vardiya: karar verilmezse adaylar gider."));
            }
            return string.Join("\n", lines);
        }

        void AdvancePlanningBoard()
        {
            if (Board == null) return;
            double before = Shelter.Supplies;
            double food = BoardFoodBalance;
            // Kapanış sürerken okunur (Board.Filing): bu kapanışın tayın kipi ve karartması.
            bool half = HalfRationActive, blackout = BlackoutActive;
            var working = new HashSet<string>(Board.People.Where(p => p.Alive && p.Down <= 0 && p.Hp > 0).Select(p => p.Id));
            Shelter.Supplies = Math.Min(B.boardSuppliesCapacity, Math.Max(0, Shelter.Supplies + food));
            Shelter.Starving = before + food < 0;
            // Açlık sayacı olaylardan bağımsız sayılır (çekimsiz); ayrılma yalnız olaylar açıkken işler.
            Shelter.HungryStreak = Shelter.Starving ? Shelter.HungryStreak + 1 : Math.Max(0, Shelter.HungryStreak - 1);
            DesertFromHunger();
            Board.LastSuppliesChange = Shelter.Supplies - before;
            Shelter.LastSuppliesChange = Board.LastSuppliesChange;
            Board.LastCompleted.Clear();
            // Taksitler yalnız sığınakta yaşayan kişi için ödenir; erzak payı yukarıdaki dengeye girdi, devre üretimden önce gelir.
            foreach (var file in SupplyFiles(f => f.SupplyInstallments > 0).ToList()) file.SupplyInstallments--;
            foreach (var file in SupplyFiles(f => f.CircuitInstallments > 0).ToList())
            {
                int n = Math.Max(1, B.perkCircuitShifts), total = Math.Max(0, B.perkCircuits);
                int paid = Math.Max(0, n - file.CircuitInstallments);
                AddBoardMaterial("devre", total * (paid + 1) / n - total * paid / n);
                file.CircuitInstallments--;
            }
            foreach (var person in Board.People.Where(p => p.Alive).ToList())
            {
                // Yarım tayında dinlenme ve yatış can vermez; yatış süresi yine azalır (yatan kişi en az 1 canla kalkar).
                if (person.Down > 0) { person.Down--; person.Hp = Math.Min(person.MaxHp, Math.Max(1, person.Hp) + (half ? 0 : Math.Max(0, B.boardRestHeal))); continue; }
                // Kayıt 22 (geliştirici, 2026-11-24: "boşta olmayan ekip üyeleri de vardiya geçtikçe iyileşsin"): yatmayan herkes kapanışta
                // iyileşir; Boşta boardRestHeal, görevdeki (saha rolleri dahil) boardDutyHeal. Yarım tayında kimse can almaz.
                int heal = person.Job == "rest" ? B.boardRestHeal : B.boardDutyHeal;
                if (PlanningBoardData.IsDevelop(person.Job)) AdvanceDevelopment(person);
                else if (person.Job == "cook" && !blackout) BoardGainExperience(person, person.Job);
                if (!half) person.Hp = Math.Min(person.MaxHp, person.Hp + Math.Max(0, heal));
            }
            // Tesis aşama 8: düşen köpeğin dinlenmesi her kapanışta bir azalır (çekimsiz)
            foreach (var item in Board.Equipment) if (item.Rest > 0) item.Rest--;
            // Karartmada Üretim çalışmaz (Mutfak da: tasarruf ve deneyim yok).
            if (!blackout) AdvanceBoardProduction(working);
            // Dinleme nöbeti: bu vardiya çalışan Gözetim görevlisi puan üretir; görev düzeltmesinden önce, öbür
            // görevlerle aynı çalışan kümesiyle
            AdvanceFacilityIntel(working);
            Shelter.Population = Board.People.Count(p => p.Alive);
            SyncBoardMaterialTotal();
            Board.Shift = S.Day;
            // Olay durumlarına göre görev düzeltme: bu vardiya görev alamayan (ikna) Boşta'ya
            // iner. Tecrit ve kısıt kararı görevi hemen indirir; o iki koşul yalnız değişmez korumasıdır.
            // Olaylar kapalıyken bu durumların hiçbiri kurulmaz; döngü bir şey yapmaz.
            foreach (var person in Board.People.Where(p => p.Alive && p.Job != "rest"))
                if (person.Isolated || S.Day < (Admission?.File(person.Id)?.IdleUntil ?? -1) || person.Restricted)
                    person.Job = "rest";
            // Gelişim yuvasının dışındaki herkesin sayacı sıfır (olay, tecrit ya da elle çıkarılan kişi baştan başlar)
            foreach (var person in Board.People)
                if (!PlanningBoardData.IsDevelop(person.Job)) person.Growth = 0;
            Board.Printed = false;
            Board.Filing = false;
            Board.ReceiptId = null;
            Board.ReceiptText = null;
            Board.RaidSummary = null;
        }

        void AdvanceBoardProduction(HashSet<string> working)
        {
            var producer = Board.People.FirstOrDefault(p => working.Contains(p.Id) && p.Job == "craft");
            var order = Board.Orders.FirstOrDefault();
            if(producer==null||BoardDepotCount>=B.boardEquipmentCapacity)return;
            // Tesis (aşama 8, K19): açık emir varken eksik rol kiti de üretilir; üretici o kapanış kiti yapar, emir ilerlemez
            if(order!=null&&ProduceMissingKit(producer))return;
            if(Shelter.Starving)
            {
                // Kit kilidi: aç kapanış yalnız eksik bir rol kitinin üretimini durdurmaz.
                var pending=order!=null?BoardRecipes.FirstOrDefault(r=>r.Id==order.RecipeId):Board.AutomaticProduction?AutomaticProductionRecipe:null;
                if(!B.boardStarvingKitProduction||pending==null||!BoardKitMissing(pending.Output))return;
            }
            if(order==null)
            {
                if(!Board.AutomaticProduction)return;
                var automatic=AutomaticProductionRecipe;if(automatic==null)return;
                if(automatic.Inputs.Any(m=>(Board.Material(m.Kind)?.Quantity??0)<m.Quantity))return;
                foreach(var input in automatic.Inputs){Board.Material(input.Kind).Quantity-=input.Quantity;Board.ProductionInputs.First(i=>i.Kind==input.Kind).Quantity-=input.Quantity;}
                AddBoardEquipment(automatic.Output,null);Board.LastCompleted.Add(automatic.Output);BoardGainExperience(producer,"craft");return;
            }
            var recipe = BoardRecipes.FirstOrDefault(r => r.Id == order.RecipeId);
            if (recipe == null) return;
            if (!order.Started)
            {
                foreach (var input in recipe.Inputs)
                    if (order.Reserves.Where(r => r.Kind == input.Kind).Sum(r => r.Quantity) != input.Quantity || (Board.Material(input.Kind)?.Quantity ?? 0) < input.Quantity) return;
                // Erzak bedeli (tesis aşama 8, köpek): yetmezse emir hammadde eksikliği gibi bekler; yeterse vardiyanın erzak değişimine eklenir
                if (recipe.Supplies > 0 && Shelter.Supplies < recipe.Supplies) return;
                foreach (var input in recipe.Inputs) Board.Material(input.Kind).Quantity -= input.Quantity;
                if (recipe.Supplies > 0)
                {
                    Shelter.Supplies -= recipe.Supplies;
                    Board.LastSuppliesChange -= recipe.Supplies;
                    Shelter.LastSuppliesChange = Board.LastSuppliesChange;
                }
                order.Started = true;
            }
            int progress = 1 + (BoardSkillTier(producer, "craft") >= B.boardCraftSpeedTier ? Math.Max(0, B.boardCraftExtraProgress) : 0);
            order.Remaining = Math.Max(0, order.Remaining - progress);
            BoardGainExperience(producer, "craft");
            if (order.Remaining > 0) return;
            AddBoardEquipment(recipe.Output, null);
            Board.LastCompleted.Add(recipe.Output);
            Board.Orders.Remove(order);
        }

        /// <summary>
        /// Açık emir varken (tesis aşama 8, K19): <see cref="PlanningBoardData.FieldJobs"/> sırasıyla ilk eksik rol kitinin tarifi
        /// üretim alanındaki ve serbest hammaddeyle karşılanıyorsa kit üretilir (girdi önce üretim alanından, eksiği serbest hammaddeden;
        /// emrin ayrılmış girdisine dokunulmaz). Aç kapanışta yalnız <c>boardStarvingKitProduction</c> açıkken. Kit üretildiyse true.
        /// </summary>
        bool ProduceMissingKit(ResidentState producer)
        {
            if (Shelter.Starving && !B.boardStarvingKitProduction) return false;
            string kind = PlanningBoardData.KitKinds.FirstOrDefault(BoardKitMissing);
            if (kind == null) return false;
            var recipe = KitRecipe(kind, PlanningBoardData.EquipmentName(kind));
            int Staged(string k) => Board.ProductionInputs.Where(m => m.Kind == k).Sum(m => m.Quantity);
            if (recipe.Inputs.Any(m => Staged(m.Kind) + BoardMaterialFree(m.Kind) < m.Quantity)) return false;
            foreach (var input in recipe.Inputs)
            {
                int need = input.Quantity;
                foreach (var staged in Board.ProductionInputs.Where(m => m.Kind == input.Kind && m.Quantity > 0))
                {
                    int take = Math.Min(need, staged.Quantity);
                    staged.Quantity -= take;
                    need -= take;
                }
                Board.Material(input.Kind).Quantity -= input.Quantity;
            }
            AddBoardEquipment(kind, null);
            Board.LastCompleted.Add(kind);
            BoardGainExperience(producer, "craft");
            return true;
        }

        /// <summary>
        /// Gelişim yuvasındaki (yatmayan) kişinin kapanışı: sayaç bir artar; <c>boardDevelopShifts</c>'e varınca HAREKET ya da CAN kalıcı
        /// olarak artar (CAN'da can da dolar), kişi Boşta'ya döner. RNG çekmez.
        /// </summary>
        void AdvanceDevelopment(ResidentState person)
        {
            person.Growth++;
            if (person.Growth < Math.Max(1, B.boardDevelopShifts)) return;
            if (person.Job == PlanningBoardData.DevelopMove)
                person.Move = Math.Min(Math.Max(person.Move, B.boardMaxFieldMove), person.Move + Math.Max(0, B.boardDevelopMove));
            else
            {
                int gain = Math.Max(0, B.boardDevelopHp);
                person.MaxHp += gain;
                person.Hp = Math.Min(person.MaxHp, person.Hp + gain);
                person.HpGains++;
            }
            person.Growth = 0;
            person.Job = "rest";
        }

        public void AddBoardMaterial(string kind, int amount)
        {
            if (Board == null || !PlanningBoardData.MaterialKinds.Contains(kind)) return;
            var material = Board.Material(kind);
            if (material == null) { material = new BoardMaterial { Kind = kind }; Board.Materials.Add(material); }
            material.Quantity = Math.Min(Math.Max(0, B.boardMaterialsCapacity), material.Quantity + Math.Max(0, amount));
            SyncBoardMaterialTotal();
        }

        /// <summary>Kişiye bağlı teçhizat (<paramref name="bound"/>) depo tavanı dolu olsa da verilir ve tavana sayılmaz.</summary>
        public BoardEquipment AddBoardEquipment(string kind, string ownerId = null, bool bound = false)
        {
            if (Board == null || (!bound && BoardDepotCount >= B.boardEquipmentCapacity)) return null;
            var equipment = new BoardEquipment { Id = "esya-" + (Board.NextEquipmentId++).ToString(CultureInfo.InvariantCulture), Kind = kind, OwnerId = ownerId, Bound = bound,
                Charges = kind == "emp_cell" ? Math.Max(1, B.boardEmpCellCharges) : 1 };
            Board.Equipment.Add(equipment);
            return equipment;
        }

        void SyncBoardMaterialTotal()
        {
            if (Board != null) Shelter.Materials = Board.Materials.Sum(m => m.Quantity);
        }
    }
}
