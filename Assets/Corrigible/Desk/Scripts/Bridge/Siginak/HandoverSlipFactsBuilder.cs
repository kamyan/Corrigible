using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Devir fişinin verisini simülasyondan kurar (Revizyon 3 · R19c, PLAN W4; <see cref="PlanningBoardSnapshotBuilder"/> deseni).
    /// Saf okuma: Core durumunu değiştirmez, RNG çekmez, komut yazmaz; çağırıp çağırmamak oyunu değiştirmez (fişi okumak zaman
    /// ilerletmez). Yalnız public durum okunur; gizli gelecek (sıradaki gelen, adayın kimliği, ipucu ve müdahale hazırlığı) okunmaz.
    /// Görünür sözcük üretmez: veri dilden bağımsızdır, metni <c>HandoverSlipFormat</c> o anki dilde yazar.
    /// <list type="bullet">
    /// <item>Saha: <c>BoardDropRules.Occupant</c> + kişinin eşyaları yuva sırasıyla (kit, zırh, yardımcı; aynı yuvada oluşturma sırası).</item>
    /// <item>GÖREVLER (Rev6 · S35) · sığınak: cep sırası (craft, cook, gelisim_har, gelisim_can; cebi açıkken watch = GÖZETİM), sonra BOŞTA
    /// destesi panodaki sırayla (uygunlar önce, sonra yatan ve kısıtlı; <c>PlanningBoardSnapshotBuilder</c> ile aynı); durum eki önceliği
    /// yatıyor &gt; kısıtlı &gt; yaralı (kart şeridiyle aynı). Üretim Core'un kapanış kuralıyla (<c>AdvanceBoardProduction</c>); GÖZETİM
    /// ayrıntısı <c>FacilityWatchText</c>'in saf okumalarıyla (yalnız görevli varken).</item>
    /// <item>ERZAK: <c>BoardFoodPreview</c>. İYİLEŞME: canı eksik ya da yatan her canlı kişi, tutar <c>BoardPreviewText.CloseHeal</c>
    /// (Core'un <c>AdvancePlanningBoard</c> kuralı; CAN gelişimini bu kapanışta bitirenin can artışı tahmine girmez).</item>
    /// <item>UYARILAR, kutu sırasıyla: KARŞI SALDIRI, KAPI (grubun son vardiyası), İFŞA, SIĞINAK EKSİK, ERZAK; kapıdaki aday sayısından
    /// biçimleyici KAPI · aday bekliyor satırını üretir. Eski DOSYA kutuları aşama 7'de kalktı; arşivdeki eski fişler yine okunur.</item>
    /// </list>
    /// Basılıyken plan kilitli olduğundan veri basılan planla aynıdır. Tahmin, kapanışın başında koşan gizli kabul olaylarını
    /// (müdahale, kapatma) bilerek bilmez: R19c "gelecekteki gizli olayı yazmaz".
    /// </summary>
    public static class HandoverSlipFactsBuilder
    {
        /// <summary>Sığınak satırlarının cep sırası (saha cepleri ayrı bölümde). GÖZETİM yalnız cebi açıkken (oyunda hep) sona eklenir.</summary>
        static readonly string[] ShelterPockets = { "craft", "cook", PlanningBoardData.DevelopMove, PlanningBoardData.DevelopHp };

        /// <summary>Fişin verisi; simülasyon ya da kartlı pano yoksa null.</summary>
        public static HandoverSlipFacts Build(Simulation sim)
        {
            var board = sim?.Board;
            if (board == null) return null;
            var shelter = sim.Shelter;
            double supplies = shelter.Supplies;
            var f = new HandoverSlipFacts
            {
                receiptId = board.ReceiptId,
                shift = sim.S.Day + 1,
                copy = 1,
                alive = board.People.Count(p => p.Alive),
                capacity = sim.B.boardResidentCapacity,
                supplies = supplies,
                suppliesCapacity = ShelterLogic.SuppliesCapacity(shelter, sim.B),
                suppliesAfter = supplies + sim.BoardFoodPreview,
                openApplications = sim.Admission?.Group.Count ?? 0,
            };
            FillField(f, board);
            FillShelter(f, sim, board);
            FillProduction(f, sim, board);
            FillWatch(f, sim, board);
            FillHealing(f, sim, board);
            FillRations(f, sim);
            FillWarnings(f, sim, board);
            return f;
        }

        // ---------------------------------------------------------------- saha

        static void FillField(HandoverSlipFacts f, PlanningBoardState board)
        {
            foreach (string role in PlanningBoardData.FieldJobs)
            {
                var person = BoardDropRules.Occupant(board, role);
                var row = new SlipFieldRow { role = role, name = person?.Name };
                if (person != null)
                    foreach (var e in board.Equipment.Where(x => x.OwnerId == person.Id).OrderBy(x => SlotRank(x.Kind)))
                        row.items.Add(e.Kind);
                f.field.Add(row);
            }
        }

        /// <summary>Yuva sırası: kit, zırh, yardımcı (<c>OrderBy</c> kararlı: aynı yuvada Core'un oluşturma sırası kalır).</summary>
        static int SlotRank(string kind)
        {
            string slot = PlanningBoardData.EquipmentSlot(kind);
            return slot == "kit" ? 0 : slot == "armor" ? 1 : 2;
        }

        // ---------------------------------------------------------------- sığınak

        static void FillShelter(HandoverSlipFacts f, Simulation sim, PlanningBoardState board)
        {
            foreach (string job in ShelterPockets)
            {
                var occupant = BoardDropRules.Occupant(board, job);
                if (occupant != null) f.shelter.Add(ShelterRow(sim, occupant, job));
            }
            // Tesis aşama 5: GÖZETİM'deki kişi kendi göreviyle; cep kapalıyken "watch" emeklidir ve BOŞTA satırına düşer (eski davranış)
            bool watch = BoardDropRules.WatchOpen(sim);
            var watcher = watch ? BoardDropRules.Occupant(board, BoardLayout.WatchJob, true) : null;
            if (watcher != null) f.shelter.Add(ShelterRow(sim, watcher, BoardLayout.WatchJob));
            // BOŞTA destesi: üstte uygun kişiler (yatan ve kısıtlı olmayan), sonra kalanlar; ikisi de panodaki sırayla
            var later = new List<ResidentState>();
            foreach (var p in board.People)
            {
                if (!p.Alive || BoardDropRules.PlaceOf(board, p, watch) != "rest") continue;
                if (PlanningBoardSnapshotBuilder.DeckFirst(sim, p)) f.shelter.Add(ShelterRow(sim, p, "rest"));
                else later.Add(p);
            }
            foreach (var p in later) f.shelter.Add(ShelterRow(sim, p, "rest"));
        }

        static SlipShelterRow ShelterRow(Simulation sim, ResidentState p, string job)
        {
            var row = new SlipShelterRow { name = p.Name, job = job };
            int idle = (sim.Admission?.File(p.Id)?.IdleUntil ?? -1) - sim.S.Day;
            if (p.Down > 0)
            {
                row.state = SlipPersonState.Down;
                row.stateShifts = p.Down;
            }
            else if (p.Isolated)
            {
                // KOS aşama 4: kalan kapanış; sabotaj kararı bekleyen (bitişi yok) 0
                int until = sim.Admission?.File(p.Id)?.IsolatedUntil ?? -1;
                row.state = SlipPersonState.Isolated;
                row.stateShifts = until < 0 ? 0 : Math.Max(0, until - sim.S.Day);
            }
            else if (p.Restricted)
            {
                // Kalan vardiya kart şeridindeki gibi: kısıt bitişi − bugün; 0 ya da altı "kısıtlı · bitti"
                int left = (sim.Admission?.File(p.Id)?.RestrictedUntil ?? -1) - sim.S.Day;
                row.state = left > 0 ? SlipPersonState.Restricted : SlipPersonState.RestrictionEnded;
                row.stateShifts = Math.Max(0, left);
            }
            else if (idle > 0)
            {
                row.state = SlipPersonState.Idle;
                row.stateShifts = idle;
            }
            else if (p.Hp < p.MaxHp) row.state = SlipPersonState.Hurt;
            return row;
        }

        // ---------------------------------------------------------------- GÖZETİM ve İYİLEŞME (Rev6 · S35)

        /// <summary>GÖZETİM ayrıntısı: cep açık mı; görevli varsa <c>FacilityWatchText</c>'in okumaları (saf).</summary>
        static void FillWatch(HandoverSlipFacts f, Simulation sim, PlanningBoardState board)
        {
            f.watchOpen = BoardDropRules.WatchOpen(sim);
            if (!f.watchOpen || BoardDropRules.Occupant(board, BoardLayout.WatchJob, true) == null) return;
            // Ek 5 (Ek5-A7a, Ek5-S55 varsayılanı): kanadın tek paftası, numara 1 (açılacak plan yoksa 0); kart şeridi ve bırakma önizlemesiyle aynı
            f.watchSheet = FacilityWatchText.Sheet(sim);
            f.watchSheets = FacilityWatchText.SheetsPerClose(sim);
            f.watchIntel = FacilityWatchText.Intel(sim);
            f.watchCost = FacilityWatchText.Cost(sim);
            f.watchGain = FacilityWatchText.Gain(sim);
        }

        /// <summary>İYİLEŞME: canı eksik ya da yatan her canlı kişi panodaki sırayla, kapanışta alacağı canla (yarım tayında 0 olabilir).</summary>
        static void FillHealing(HandoverSlipFacts f, Simulation sim, PlanningBoardState board)
        {
            f.healKnown = true;
            foreach (var p in board.People)
                if (p.Alive && (p.Down > 0 || p.Hp < p.MaxHp))
                    f.heal.Add(new SlipHeal { name = p.Name, amount = BoardPreviewText.CloseHeal(sim, p, p.Job) });
        }

        // ---------------------------------------------------------------- üretim

        /// <summary>
        /// Üretim, Core'un <c>AdvanceBoardProduction</c> koşullarıyla (Aşama 5: kural tek yerde, <see cref="ProductionForecast"/>; iş
        /// emri formu aynı sonucu okur): ayakta bir üretici, açlık yok, teçhizat deposunda yer; iş emri varsa (önce gelir) başlamış ya da
        /// girdileri tam ayrılmış ve stokta, yoksa otomatik üretimin seçeceği tarif ve stok (bir kapanışta biter: "0/1 → 1/1"). Açlık
        /// temkinli okunur: kapanış erzağı 0'a iniyorsa açlık sayılır (Core'un kırpılmamış dengesi public değil; tam 0 dengesi tek fark).
        /// Fiş verisi dilden bağımsızdır: tahminin çevrilmiş durma nedeni buraya girmez.
        /// </summary>
        static void FillProduction(HandoverSlipFacts f, Simulation sim, PlanningBoardState board)
        {
            var outlook = ProductionForecast.Of(sim);
            if (outlook.IsNone) return;
            var production = f.production;
            production.itemType = outlook.Output;
            production.turns = outlook.Turns;
            production.done = outlook.Done;
            production.maker = outlook.Maker;
            production.kind = outlook.Works ? SlipProductionKind.Progress : SlipProductionKind.NoOutput;
            production.after = outlook.After;
        }

        // ---------------------------------------------------------------- ERZAK (KOS aşama 4)

        /// <summary>
        /// Açlık, ayrılacak kişi, yarım tayın ve karartma (olaylar açıkken; Core'un public okuyucuları). Biri varsa tek ERZAK kutusu;
        /// kutunun adı ayrılacak kişidir.
        /// </summary>
        static void FillRations(HandoverSlipFacts f, Simulation sim)
        {
            if (!sim.B.shelterEventsEnabled || sim.Shelter == null) return;
            f.hungryStreak = Math.Max(0, sim.Shelter.HungryStreak);
            f.halfRationLeft = sim.HalfRationShiftsLeft;
            f.blackout = sim.BlackoutActive;
            f.nextDeserter = sim.NextDeserter?.Name;
        }

        static bool HasRations(HandoverSlipFacts f) =>
            f.hungryStreak > 0 || f.halfRationLeft > 0 || f.blackout || !string.IsNullOrEmpty(f.nextDeserter);

        // ---------------------------------------------------------------- uyarılar

        static void FillWarnings(HandoverSlipFacts f, Simulation sim, PlanningBoardState board)
        {
            // Tesis aşama 11 (§8.5): karar vardiyasında karar verilmediyse kanat bu kapanışta kendiliğinden bırakılır (ilk kutu)
            if (FacilityDefenseText.PreCheck(sim) != null)
            {
                f.siegeTrust = FacilityDefenseText.YieldTrust(sim);
                f.warnings.Add(new SlipWarning { kind = SlipWarningKind.Siege });
            }
            if (sim.Admission == null) return;

            // KAPI: bekleme süresinin son vardiyası; karar verilmezse grup bu kapanışta gider (Core'un grup süre aşımıyla aynı kural)
            if (AdmissionSnapshotBuilder.GroupLastShift(sim))
                f.warnings.Add(new SlipWarning { kind = SlipWarningKind.DoorLastShift });

            // İFŞA ve SIĞINAK EKSİK (KOS aşama 6): yalnız public durum; kutu sırası KAPI, İFŞA, SIĞINAK EKSİK, ERZAK
            if (sim.B.shelterEventsEnabled && sim.ShelterEvents != null)
            {
                f.exposure = sim.Shelter.Exposure;
                f.exposureThreshold = sim.B.exposureThreshold;
                f.exposurePending = sim.Shelter.FallPending && sim.LocationCompromised;
                f.exposureWarned = sim.LocationCompromised && !f.exposurePending;
                f.exposureShiftsLeft = f.exposurePending ? sim.FallShiftsLeft : 0;
                if (sim.UnderstaffedCounting)
                {
                    f.shelterShort = sim.UnderstaffedAtClose;
                    f.shelterShortMax = sim.B.abandonUnderstaffedShifts;
                }
                if (sim.LocationCompromised) f.warnings.Add(new SlipWarning { kind = SlipWarningKind.Exposure });
                if (f.shelterShort > 0) f.warnings.Add(new SlipWarning { kind = SlipWarningKind.ShelterShort });
            }

            // ERZAK (KOS aşama 4): tek kutu
            if (HasRations(f)) f.warnings.Add(new SlipWarning { kind = SlipWarningKind.Rations, name = f.nextDeserter });
        }
    }
}
