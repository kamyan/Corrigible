using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using K = Corrigible.Desk.Tests.FacilityPlayKit;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis aşama 12, parça P4b — bitti ölçütü (aşama 12 tasarımı §11.7; "iki tesis oynanır"): Katar ve Yalpa gerçek DeskGame'de, Play'de
    /// oynanır. <see cref="Katar_WingPlayedFromSlip_FallThenExit"/>: WAYPOINT fişinden (bina "Sevkiyat katarı", OLAY "Katar") Enter →
    /// kadro raporu → Enter; giriş vagonunda kenar yok; ara vagonda kenar çizgileri (Core sayısı), gerçek Q ve tahta tıkıyla EMP makineyi
    /// kenardan düşürür (önizleme satırı, düşme canlandırması), Z geri getirir, yeniden düşürür; EMP kendi Analist'ini düşürür (kart ve telsiz
    /// fişi); hedeften kaçışta TAKİP EDER etiketi ve "1 makine takip eder", gerçek Q ile AYIR, Enter (rapora yazılırdı); dönüşte AYIR'sız
    /// Enter ile takip (giriş vagonu oynanır, gözcü satırı); sonuç kartının eki, operasyon raporunun satırı (5 vardiya, Alert), pano kartı,
    /// sonuç teleksi bir kez; kayıttan devamda yinelenme yok. <see cref="Yalpa_WingPlayedFromSlip_TiltShownAndSlides"/>: HALCYON fişi
    /// ("Yüzer maden platformu", OLAY "Yalpa"); giriş odasında şerit çipsiz; ara odada şerit okları, önceki turda soluk oklar ve "YALPA 2",
    /// yatış turunda kayma hatları (çarpanın ucu kırmızı, cıvatalı hatsız) ve hover; gerçek Enter: yatış canlandırması, birim, gövde, yük ve
    /// hurda Core'daki yeni karelerinde, duvara çarpan −1, cıvatalı yerinde; kayan makine önce kayar, sonra kayma karesinden yürür (ters
    /// sınama hedefi: itmenin kısayolu); kanat biter, rapor. Tohum 79 (Reach birkaç saniye). Kurulum (ışınlama, makineler, cıvata kademesi)
    /// test kurulumudur; emir, hamle, AYIR, GEÇ ve raporlar gerçek yoldan.
    /// <para>Ek 5 (Ek5-A7b): kanadın tek odası saldırı odasıdır ve bölgenin olayı orada işler (giriş ve ara oda, GEÇ, pafta çevirme
    /// yok). Aşağıdaki "ara oda" ve "giriş vagonu" anlatımları sürüm 15'indir: şartlar saldırı odasında sınanır. Katar'da tek vagon
    /// oynanır: kenardan düşme aynı, AYIR ve takip yok (Ek5-S5), kaçışta kapıdan çıkılır (Ek5-S7 c). Yalpa tur sınırı olmadan, çift turların
    /// sonunda yatar.</para>
    /// </summary>
    public sealed class FacilityConditionPlayTests
    {
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            yield return K.UnloadRaid();
            yield return ShiftPlayKit.End();
        }

        static Simulation Sim => BoardPlayKit.Sim;
        static SiginakOperation Operation => BoardPlayKit.Find<SiginakOperation>();
        static int Telexes(string status) => ShiftPlayKit.Telex.Lines.Count(l => l.status == status);
        static (int x, int y) TileOf(Vector3 w) => (Mathf.RoundToInt(w.x + 3.5f), Mathf.RoundToInt(3.5f - w.z));

        /// <summary>
        /// Kadrodaki uzman (geri almadan sonra yeniden okunmalı). Kayıt 28: roller kalktı, kampanya kadrosu tek türdür (<see cref="Baskin.FieldType"/>);
        /// eski rol kimliği (tek, emp, ana) cep sırasıdır (<see cref="PlanningBoardData.FieldJobs"/>: 1. cep Levye, 2. cep EMP kiti, 3. cep Kanca).
        /// Eski türde (örnek tahta) türün kendisi.
        /// </summary>
        static Baskin.Unit Member(LiveRaidDataSource src, string role) => src.State.Units.First(u => u.Side == 'p' && IsRole(u, role));
        static bool IsRole(Baskin.Unit u, string role) =>
            u.Type == role || u.Type == Baskin.FieldType && Baskin.IsSpecialist(u) && u.Slot >= 0 && u.Slot == System.Array.IndexOf(PlanningBoardData.FieldJobs, role);

        /// <summary>Hover kartı (gecikme dolana kadar beklenir).</summary>
        static IEnumerator HoverCard(LiveRaidDataSource src, int x, int y)
        {
            src.ClearHover();
            src.Hover(new Vector2Int(x, y));
            yield return BoardPlayKit.WaitFor(() => src.Current.HoverCard != null, 2, "hover kartı " + x + "," + y);
        }

        static bool Row(RaidInspectorModel card, string text, string detail = null) => card != null && card.Rows.Any(r => r.Text == text && (detail == null || r.Detail == detail));
        static string Rows(RaidInspectorModel card) => card == null ? "(kart yok)" : card.Title + ": " + string.Join(" | ", card.Rows.Select(r => r.Text + " [" + r.Detail + "]"));

        /// <summary>Masa: harekât bölgeye getirilir, rapor dosyalanır, fişte bina ve OLAY; Enter → kadro raporu → Enter (baskın emri).</summary>
        static IEnumerator OrderFromSlip(string region, string building, string ev, System.Action<Simulation> setup = null)
        {
            yield return BoardPlayKit.LoadDesk(tune: FacilityRewardPlayKit.Tune);
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            Assert.IsNotNull(Sim.FacilityPlan, "tesis planı");
            FacilityRegionPlayKit.Reach(Sim, region);
            setup?.Invoke(Sim);
            ShiftPlayKit.RaiseChanged();
            yield return BoardPlayKit.WaitSeconds(.5f);
            yield return FacilityRegionPlayKit.Drain();
            var map = Object.FindFirstObjectByType<SiginakMap>();
            var slip = Object.FindFirstObjectByType<OperationSlip>(FindObjectsInactive.Include);
            map.ShowMissions();
            yield return ShiftPlayKit.WaitForPose(SiginakPose.Map);
            yield return BoardPlayKit.WaitFor(() => map.SlipOpen, 2, "görev fişi açılmadı");
            yield return BoardPlayKit.WaitSeconds(.8f);
            Assert.AreEqual(region, slip.RegionId, "fiş hedef bölgenin");
            var data = LiberationMapBuilder.Slip(Sim, region);
            // Ek 4 · E3 4d (tasarım K23, cevap Q7): kartlı oyunda cephenin bina satırı sıradaki kanadı da yazar ("bina · kanat 01");
            // FacilityConditionDeskTests.Slip_BuildingHover_ReadsTheRegionNote'un savıyla aynı kural
            var next = Sim.NextLiberationSector(region);
            bool front = Sim.Board != null && region == Sim.S.Liberation.CurrentRegion && !Sim.LiberationRegion(region).Completed && next != null;
            Assert.AreEqual(front ? Loc.F("{0} · {1}", building, Loc.F("kanat {0:00}", next.Index + 1)) : building, data.Building, "bina satırı");
            Assert.AreEqual(ev, data.Fields.First(f => f.Label == Loc.T("OLAY")).Value, "OLAY satırı");
            int commands = Sim.Record.commands.Count;
            yield return BoardPlayKit.PressKey(Key.Enter);
            yield return BoardPlayKit.WaitSeconds(.4f);
            Assert.IsTrue(map.SquadReportOpen, "kadro raporu açıldı");
            yield return BoardPlayKit.PressKey(Key.Enter);
            yield return BoardPlayKit.Frames(3);
            Assert.IsTrue(Sim.Record.commands.Skip(commands).Any(c => c.kind == "liberation_raid"), "baskın emri kayıtta (liberation_raid)");
            yield return K.Source();
            Assert.AreEqual(region, Sim.S.Raid.Params.Region);
            Assert.AreEqual(region, K.Live.KitId, "bölgenin kiti");
        }

        // Ek 5 (Ek5-A7b): AllToGate (herkes kapıda, GEÇ) kalktı; tek odada GEÇ yok (Ek5-S7 c).

        /// <summary>
        /// Bina şartları ilk aşama (KAPI-BELGELERI §B.9): EDDY'nin havalimanı terminali gerçek DeskGame'de. Fişte bina "Havalimanı terminali"
        /// ve OLAY "Yürüyen yol"; giriş odası şartsız; ara odada bant kareleri çizili (Core'daki bant sayısı kadar işaret), hover satırı kuralı
        /// yazar; bandın arkasına konan Teknisyen gerçek seçim ve tahta tıkıyla, bant olmasa varamayacağı kareye yürür. Ekran görüntüleri
        /// Temp/walkway_*.png (gözle bakmak için).
        /// </summary>
        [UnityTest, Timeout(480000)]
        public IEnumerator Walkway_WingPlayedFromSlip_BeltsShownAndFree()
        {
            yield return OrderFromSlip("sea", "Havalimanı terminali", "Yürüyen yol");
            var src = K.Live;
            var board = K.Board;
            Assert.AreEqual("yuruyenyol", Sim.S.Raid.Params.Event);
            // Ek 5: tek oda; bölgenin olayı saldırı odasında (sürüm 15'te giriş odası şartsız, olay ara odada)
            var B = src.State;
            Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index, "saldırı odası");
            Assert.AreEqual("yuruyenyol", B.Ev?.Id);
            Assert.AreEqual("Havalimanı terminali", src.Current.BlueprintBuilding, "antette bina");
            yield return K.Settle(src, "saldırı odası");
            K.Calm(src);
            yield return K.Settle(src, "makineler kalktı");
            var belts = new List<(int x, int y, int dir)>();
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                    if (Baskin.CellAt(B, x, y).Belt != 0) belts.Add((x, y, Baskin.CellAt(B, x, y).Belt - 1));
            Assert.GreaterOrEqual(belts.Count, 2, "saldırı odasında bant");
            int shown = new[] { "belt_n", "belt_e", "belt_s", "belt_w" }.Sum(k => board.HazardShownCount(k));
            // Ek5-G4b: şerit akış boyunca tek dokulu düzlem; düzlemin her karesi bir kez kayıtlı (eski vektörde dolgu ve ok çizgisi, 2 ×)
            Assert.AreEqual(belts.Count, shown, "her bant karesi çizili (dokulu düzlem)");

            // Bandın başı (aynı yönlü öncülü olmayan kare) ve arkasındaki kare
            var head = belts.First(b => !belts.Any(o => o.dir == b.dir && o.x == b.x - Baskin.Dirs[b.dir][0] && o.y == b.y - Baskin.Dirs[b.dir][1]));
            int dx = Baskin.Dirs[head.dir][0], dy = Baskin.Dirs[head.dir][1];
            int len = belts.Count(b => b.dir == head.dir && (dx != 0 ? b.y == head.y : b.x == head.x));
            // Uzman bandın başında, yürüyüşü 1 kare (test kurulumu): bant boyu bedava, ucuna varır
            var T = Member(src, "tek");
            K.Put(T, head.x, head.y);
            T.MoveRange = 1;
            src.ClearHover();
            yield return K.Settle(src, "uzman bandın başında");

            // Hover: bant karesinde kural satırı (baskın ilk kişiyi seçili açar; seçili kişi varken aynı karede yürüyüş kartı çıkar)
            src.ClearSelection();
            yield return HoverCard(src, head.x + dx, head.y + dy);
            Assert.IsTrue(Row(src.Current.HoverCard, FacilityConditionText.PlanWalkway), "hover: " + Rows(src.Current.HoverCard));
            src.ClearHover();

            // Gerçek seçim: varılabilir kareler bandın ucuna uzanır (bant olmasa 1 kare)
            src.Select(K.Letter(T));
            Assert.AreEqual(K.Letter(T), src.Selected);
            var far = new Baskin.Pt(head.x + dx * (len - 1), head.y + dy * (len - 1));
            Assert.IsTrue(Baskin.Reachable(B, T).Any(p => p.X == far.X && p.Y == far.Y), $"bandın ucu ({len} kare) 1 kare yürüyüşle varılır");
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/walkway_select.png"));
            yield return BoardPlayKit.Frames(3);

            // Gerçek tık: uzman bandın üstünden uzak kareye yürür
            K.ClickTile(far.X, far.Y);
            yield return K.Settle(src, "bant yürüyüşü");
            Assert.AreEqual((far.X, far.Y), (T.X, T.Y), "tık uzmanı bandın ötesine yürüttü");
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/walkway_moved.png"));
            yield return BoardPlayKit.Frames(3);
        }

        /// <summary>
        /// Bina şartları ikinci aşama (§B.9): SOLACE'ın gökdelen asansörü. Fişte bina "Gökdelen", OLAY "Asansör"; ara odada iki durak çizili,
        /// kabinin durağı ayrı (stop_cab); kabinin durağına konan Teknisyen gerçek Enter'larla 2. turun sonunda öbür durağa taşınır, hasar
        /// almaz. Ekran görüntüsü Temp/cabin_*.png.
        /// </summary>
        [UnityTest, Timeout(480000)]
        public IEnumerator Cabin_WingPlayedFromSlip_CarCarriesRider()
        {
            yield return OrderFromSlip("in", "Gökdelen", "Asansör");
            var src = K.Live;
            var board = K.Board;
            Assert.AreEqual("kabin", Sim.S.Raid.Params.Event);
            // Ek 5: tek oda; bölgenin olayı saldırı odasında (sürüm 15'te GEÇ'ten sonraki ara odada)
            var B = src.State;
            Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index, "saldırı odası");
            Assert.AreEqual("kabin", B.Ev?.Id);
            Assert.AreEqual("KABİN", src.Current.TurnEvents[2], "şeritte kalkış turu");
            yield return K.Settle(src, "saldırı odası");
            K.Calm(src);
            var from = B.Ev.Mode == 0 ? B.Ev.P : B.Ev.Q;
            var to = B.Ev.Mode == 0 ? B.Ev.Q : B.Ev.P;
            var T = Member(src, "tek");
            foreach (var u in K.Standing(B)) if (u.X == to.X && u.Y == to.Y) K.Put(u, from.X == 0 ? 1 : 0, 0);
            K.Put(T, from.X, from.Y);
            int hp = T.Hp;
            src.ClearHover();
            yield return K.Settle(src, "uzman kabinde");
            Assert.Greater(board.HazardShownCount("stop_cab"), 0, "kabinin durağı çizili");
            Assert.Greater(board.HazardShownCount("stop"), 0, "öbür durak çizili");
            yield return HoverCard(src, from.X, from.Y);
            Assert.IsTrue(Row(src.Current.HoverCard, "Kabin bu durakta: kalkınca üstündekini öbür durağa taşır"), "hover: " + Rows(src.Current.HoverCard));
            yield return HoverCard(src, to.X, to.Y);
            Assert.IsTrue(Row(src.Current.HoverCard, "İniş durağı: burada biri durursa kabin kalkmaz, bekler"), "hover: " + Rows(src.Current.HoverCard));
            src.ClearHover();
            yield return K.EndTurnConfirmed(src);
            Assert.AreEqual(2, B.Turn);
            K.Calm(src);
            K.Put(T, from.X, from.Y);
            src.ClearHover();
            yield return K.Settle(src, "kalkış turu");
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/cabin_before.png"));
            yield return BoardPlayKit.Frames(3);
            yield return K.EndTurnConfirmed(src);
            Assert.AreEqual((to.X, to.Y), (T.X, T.Y), "kabin Teknisyen'i öbür durağa taşıdı");
            Assert.AreEqual(hp, T.Hp, "iniş hasarı yok");
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/cabin_after.png"));
            yield return BoardPlayKit.Frames(3);
        }

        /// <summary>
        /// Bina şartları ikinci aşama (§B.9): EMBER'in varilleri. Fişte OLAY "Varil"; ara odada üç varil; hover kuralı yazar; Teknisyen gerçek
        /// seçim, Q ve tıkla varili tutuşturur (TUTUŞTU, barrel_hot ve dört komşu çizili); bir tur sonra varil patlar, komşudaki makine 1
        /// hasar alır. Ekran görüntüsü Temp/barrel_*.png.
        /// </summary>
        [UnityTest, Timeout(480000)]
        public IEnumerator Barrel_WingPlayedFromSlip_LitThenBlasts()
        {
            yield return OrderFromSlip("me", "Akaryakıt deposu", "Varil");
            var src = K.Live;
            var board = K.Board;
            Assert.AreEqual("varil", Sim.S.Raid.Params.Event);
            // Ek 5: tek oda; bölgenin olayı saldırı odasında (sürüm 15'te GEÇ'ten sonraki ara odada)
            var B = src.State;
            Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index, "saldırı odası");
            Assert.AreEqual("varil", B.Ev?.Id);
            yield return K.Settle(src, "saldırı odası");
            K.Calm(src);
            var barrels = B.Ev.Fuses.ToList();
            Assert.AreEqual(3, barrels.Count, "üç varil");
            Baskin.Fuse f = null; Baskin.Pt? side = null, other = null;
            foreach (var b in barrels)
            {
                var free = Baskin.BlastArea(b.X, b.Y).Where(a => a.X >= 0 && a.Y >= 0 && a.X < Baskin.N && a.Y < Baskin.N
                    && Baskin.CellAt(B, a.X, a.Y).T == "floor" && Baskin.CellAt(B, a.X, a.Y).O == null && Baskin.UnitAt(B, a.X, a.Y) == null).ToList();
                if (free.Count >= 2) { f = b; side = free[0]; other = free[1]; break; }
            }
            Assert.IsNotNull(f, "iki boş komşusu olan varil");
            var T = Member(src, "tek");
            K.Put(T, side.Value.X, side.Value.Y);
            var m = K.AddMachine(src, "bakim", other.Value.X, other.Value.Y);
            src.ClearHover();
            yield return K.Settle(src, "kurulum");
            yield return HoverCard(src, f.X, f.Y);
            Assert.IsTrue(Row(src.Current.HoverCard, "Vurulursa bir tur sonra patlar: dört yanına 1 hasar"), "hover: " + Rows(src.Current.HoverCard));
            src.ClearHover();
            src.Select(K.Letter(T));
            yield return BoardPlayKit.PressKey(Key.Q);
            Assert.IsTrue(src.Armed, "gerçek Q sabotajı kurar");
            K.ClickTile(f.X, f.Y);
            yield return K.Settle(src, "tutuşma");
            Assert.AreEqual(B.Turn + 1, f.Due, "varil tutuştu");
            Assert.AreEqual("varil", Baskin.CellAt(B, f.X, f.Y).O?.K, "varil kırılmadı");
            Assert.Greater(board.HazardShownCount("barrel_hot"), 0, "tutuşmuş varil çizili");
            Assert.Greater(board.HazardShownCount("barrel_blast"), 0, "patlama alanı çizili");
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/barrel_lit.png"));
            yield return BoardPlayKit.Frames(3);
            int mhp = m.Hp;
            yield return K.EndTurnConfirmed(src);
            Assert.AreEqual("varil", Baskin.CellAt(B, f.X, f.Y).O?.K, "aynı evrede patlamaz");
            // Makine ve uzman komşu karelerinde kalır (test kurulumu): bir tur sonra patlama
            m.X = other.Value.X; m.Y = other.Value.Y; m.Intent = null;
            K.Put(T, side.Value.X, side.Value.Y);
            mhp = m.Hp;
            src.ClearHover();
            yield return K.Settle(src, "patlama öncesi");
            yield return K.EndTurnConfirmed(src);
            Assert.IsNull(Baskin.CellAt(B, f.X, f.Y).O, "varil patladı");
            Assert.AreEqual(mhp - 1, m.Hp, "komşu makine 1 hasar");
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/barrel_blast.png"));
            yield return BoardPlayKit.Frames(3);
        }

        /// <summary>
        /// Bina şartları üçüncü aşama (§B.9): CAIRN'in döküm oluğu. Fişte bina "Bakır izabe tesisi", OLAY "Döküm oluğu"; ara odada oluk
        /// kareleri çizili; hover kuralı yazar; olukta turunu bitiren Teknisyen gerçek Enter'la 1 hasar alır. Ekran görüntüsü Temp/trough.png.
        /// </summary>
        [UnityTest, Timeout(480000)]
        public IEnumerator Trough_WingPlayedFromSlip_BurnsWhoStays()
        {
            yield return OrderFromSlip("af", "Bakır izabe tesisi", "Döküm oluğu");
            var src = K.Live;
            var board = K.Board;
            Assert.AreEqual("oluk", Sim.S.Raid.Params.Event);
            // Ek 5: tek oda; bölgenin olayı saldırı odasında (sürüm 15'te GEÇ'ten sonraki ara odada)
            var B = src.State;
            Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index, "saldırı odası");
            Assert.AreEqual("oluk", B.Ev?.Id);
            yield return K.Settle(src, "saldırı odası");
            K.Calm(src);
            var melt = new List<(int x, int y)>();
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) if (Baskin.CellAt(B, x, y).Melt) melt.Add((x, y));
            Assert.GreaterOrEqual(melt.Count, 3, "oluk");
            // Ek5-G4b: oluk düz dizi başına tek dokulu düzlem; her kare bir kez kayıtlı (eski vektörde dolgu ve kenar, 2 ×)
            Assert.IsNotNull(board.RuleMarkLayer, "dokulu düzlem katmanı (Baskin.unity'nin ruleMarks'ı)");
            Assert.AreEqual(melt.Count, board.HazardShownCount("melt"), "her oluk karesi çizili (dokulu düzlem)");
            var T = Member(src, "tek");
            K.Put(T, melt[0].x, melt[0].y);
            int hp = T.Hp + T.Armor;   // zırh plakası ilk hasarı karşılar
            src.ClearHover();
            yield return K.Settle(src, "uzman olukta");
            yield return HoverCard(src, melt[1].x, melt[1].y);
            Assert.IsTrue(Row(src.Current.HoverCard, FacilityConditionText.PlanTrough), "hover: " + Rows(src.Current.HoverCard));
            src.ClearHover();
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/trough.png"));
            yield return BoardPlayKit.Frames(3);
            yield return K.EndTurnConfirmed(src);
            Assert.AreEqual(hp - 1, T.Hp + T.Armor, "olukta turunu bitiren 1 hasar (plaka ya da can)");
        }

        /// <summary>
        /// Bina şartları üçüncü aşama (§B.9): QUORUM'un su basmış bölmesi. Fişte bina "Denizaltı", OLAY "Su basmış bölme"; ara odada su
        /// kareleri çizili; hover kuralı yazar; suda duran Teknisyen seçilince gerçek Q yeteneği kurmaz, kart nedeni "suda: eylem yok";
        /// kuru kareye yürüyünce Q kurulur. Ekran görüntüsü Temp/flood.png.
        /// </summary>
        [UnityTest, Timeout(480000)]
        public IEnumerator Flood_WingPlayedFromSlip_NoActionInWater()
        {
            yield return OrderFromSlip("eeu", "Denizaltı", "Su basmış bölme");
            var src = K.Live;
            var board = K.Board;
            Assert.AreEqual("bolme", Sim.S.Raid.Params.Event);
            // Ek 5: tek oda; bölgenin olayı saldırı odasında (sürüm 15'te GEÇ'ten sonraki ara odada)
            var B = src.State;
            Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index, "saldırı odası");
            Assert.AreEqual("bolme", B.Ev?.Id);
            yield return K.Settle(src, "saldırı odası");
            K.Calm(src);
            var wet = new List<(int x, int y)>();
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) if (Baskin.CellAt(B, x, y).Flood) wet.Add((x, y));
            Assert.GreaterOrEqual(wet.Count, 4, "havuz");
            // Ek5-G4b: havuz başına tek dokulu düzlem; her kare bir kez kayıtlı (eski vektörde dolgu ve dalga, 2 ×)
            Assert.AreEqual(wet.Count, board.HazardShownCount("flood"), "her su karesi çizili (dokulu düzlem)");
            var T = Member(src, "tek");
            K.Put(T, wet[0].x, wet[0].y);
            src.ClearHover();
            yield return K.Settle(src, "uzman suda");
            yield return HoverCard(src, wet[0].x, wet[0].y);
            src.ClearHover();
            src.Select(K.Letter(T));
            Assert.AreEqual(K.Letter(T), src.Selected);
            Assert.IsFalse(Baskin.CanAct(B, T), "suda eylem yok");
            yield return BoardPlayKit.PressKey(Key.Q);
            Assert.IsFalse(src.Armed, "gerçek Q suda yeteneği kurmaz");
            Assert.IsTrue(src.Current.Effects != null && src.Current.Effects.Contains("Suda eylem yok"), "alt düğme: suda eylem yok");
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/flood.png"));
            yield return BoardPlayKit.Frames(3);
            // Kuru komşuya yürüyünce yetenek açılır
            var dry = Baskin.Reachable(B, T).FirstOrDefault(p => !Baskin.CellAt(B, p.X, p.Y).Flood);
            K.ClickTile(dry.X, dry.Y);
            yield return K.Settle(src, "kuru kareye yürüdü");
            Assert.IsFalse(Baskin.CellAt(B, T.X, T.Y).Flood, "kuru karede");
            Assert.IsTrue(Baskin.CanAct(B, T), "kuru karede eylem açık");
        }

        /// <summary>
        /// Bina şartları dördüncü aşama (§B.9): HEADWATER'ın kereste yığınları. Fişte bina "Kereste fabrikası", OLAY "Yangın"; ara odada
        /// yığınlar çizili; hover kuralı yazar; Teknisyen'in gerçek Q sabotajı yığını tutuşturmaz (ateş değil); yığına bitişik dronun atışı
        /// gerçek Enter'la tutuşturur, bir tur sonra yığın yanar. Ekran görüntüleri Temp/lumber_lit.png ve Temp/lumber_burnt.png.
        /// </summary>
        [UnityTest, Timeout(480000)]
        public IEnumerator Lumber_WingPlayedFromSlip_ShotLightsThenBurns()
        {
            yield return OrderFromSlip("sa", "Kereste fabrikası", "Yangın");
            var src = K.Live;
            var board = K.Board;
            Assert.AreEqual("kereste", Sim.S.Raid.Params.Event);
            // Ek 5: tek oda; bölgenin olayı saldırı odasında (sürüm 15'te GEÇ'ten sonraki ara odada)
            var B = src.State;
            Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index, "saldırı odası");
            Assert.AreEqual("kereste", B.Ev?.Id);
            yield return K.Settle(src, "saldırı odası");
            K.Calm(src);
            var piles = B.Ev.Fuses.ToList();
            Assert.GreaterOrEqual(piles.Count, 1, "yığın");
            Assert.AreEqual(piles.Count, board.HazardShownCount("lumber"), "her yığın çizili (kesik çerçeve)");
            // Alev nesnede kesilmez: alevci yığının bir yanında, Teknisyen tam karşısında (kayıt 27: hattında birim ya da istasyon yoksa makine ateş etmez)
            Baskin.Fuse f = null; Baskin.Pt side = default, gun = default; int dir = -1;
            bool Inside(Baskin.Pt p) => p.X >= 0 && p.Y >= 0 && p.X < Baskin.N && p.Y < Baskin.N;
            bool Clear(Baskin.Pt p) => Inside(p) && Baskin.CellAt(B, p.X, p.Y).T == "floor" && Baskin.CellAt(B, p.X, p.Y).O == null && Baskin.UnitAt(B, p.X, p.Y) == null;
            foreach (var pile in piles)
                for (int i = 0; i < 4 && f == null; i++)
                {
                    var from = new Baskin.Pt(pile.X - Baskin.Dirs[i][0], pile.Y - Baskin.Dirs[i][1]);
                    var past = new Baskin.Pt(pile.X + Baskin.Dirs[i][0], pile.Y + Baskin.Dirs[i][1]);
                    if (Clear(from) && Clear(past)) { f = pile; dir = i; gun = from; side = past; }
                }
            Assert.IsNotNull(f, "karşılıklı iki komşusu boş yığın");
            var T = Member(src, "tek");
            K.Put(T, side.X, side.Y);
            src.ClearHover();
            yield return K.Settle(src, "kurulum");
            yield return HoverCard(src, f.X, f.Y);
            Assert.IsTrue(Row(src.Current.HoverCard, "Atış, alev ya da patlama değerse bir tur sonra yanar; başka darbe işlemez"), "hover: " + Rows(src.Current.HoverCard));
            src.ClearHover();
            src.Select(K.Letter(T));
            yield return BoardPlayKit.PressKey(Key.Q);
            Assert.IsTrue(src.Armed, "gerçek Q sabotajı kurar");
            K.ClickTile(f.X, f.Y);
            yield return K.Settle(src, "sabotaj");
            Assert.AreEqual(0, f.Due, "sabotaj ateş değil");
            Assert.AreEqual("kereste", Baskin.CellAt(B, f.X, f.Y).O?.K, "yığın yerinde");
            // Yığına bitişik alevci, yığının arkasındaki Teknisyen'e alev püskürtür (test kurulumu)
            T.Max = T.Hp = 4;
            var d = K.AddMachine(src, "alev", gun.X, gun.Y);
            d.Order = 1;
            d.Intent = new Baskin.Intent { Kind = "flame", Dir = dir };
            yield return K.Settle(src, "alevci");
            int turn = B.Turn;
            yield return K.EndTurnConfirmed(src);
            Assert.AreEqual(turn + 1, f.Due, "alev yığını tutuşturdu");
            Assert.AreEqual("kereste", Baskin.CellAt(B, f.X, f.Y).O?.K, "aynı evrede yanmaz");
            Assert.Greater(board.HazardShownCount("lumber_lit"), 0, "tutuşmuş yığın çizili");
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/lumber_lit.png"));
            yield return BoardPlayKit.Frames(3);
            K.Calm(src);   // alevci kalkar: yanma yalnız fitilden
            yield return K.Settle(src, "yanma öncesi");
            yield return K.EndTurnConfirmed(src);
            Assert.IsNull(Baskin.CellAt(B, f.X, f.Y).O, "yığın yandı");
            Assert.IsFalse(board.RubbleAt(f.X, f.Y), "yanan yığının yerine enkaz yok");
            Assert.IsTrue(board.AshAt(f.X, f.Y), "yanan yığının yerinde kül izi (Ek5-G2a)");
            Assert.AreEqual(0, board.HazardShownCount("lumber_lit"), "yanan yığının işareti kalktı");
            Assert.AreEqual(B.Ev.Fuses.Count(z => z.Due == 0), board.HazardShownCount("lumber"), "kalan yığınlar çizili");
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/lumber_burnt.png"));
            yield return BoardPlayKit.Frames(3);
        }

        /// <summary>
        /// Bina şartları dördüncü aşama (§B.9): BOREALIS'in soğuk koridoru. Fişte bina "Kutup veri merkezi", OLAY "Soğuk koridor"; ara
        /// odada koridor kareleri çizili; hover kuralı yazar; koridordaki makineye gerçek Q sabotajı 1 fazla vurur. Ekran görüntüsü
        /// Temp/cold_aisle.png.
        /// </summary>
        [UnityTest, Timeout(480000)]
        public IEnumerator ColdAisle_WingPlayedFromSlip_HitLandsHarder()
        {
            yield return OrderFromSlip("ru", "Kutup veri merkezi", "Soğuk koridor");
            var src = K.Live;
            var board = K.Board;
            Assert.AreEqual("koridor", Sim.S.Raid.Params.Event);
            // Ek 5: tek oda; bölgenin olayı saldırı odasında (sürüm 15'te GEÇ'ten sonraki ara odada)
            var B = src.State;
            Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index, "saldırı odası");
            Assert.AreEqual("koridor", B.Ev?.Id);
            yield return K.Settle(src, "saldırı odası");
            K.Calm(src);
            var cold = new List<(int x, int y)>();
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) if (Baskin.CellAt(B, x, y).Cold) cold.Add((x, y));
            Assert.GreaterOrEqual(cold.Count, 3, "koridor");
            // Ek5-G4b: koridor dikdörtgen başına tek dokulu düzlem; her kare bir kez kayıtlı (eski vektörde dolgu ve çizgi, 2 ×)
            Assert.AreEqual(cold.Count, board.HazardShownCount("cold"), "her koridor karesi çizili (dokulu düzlem)");
            (int x, int y) at = default, side = default;
            bool found = false;
            foreach (var c in cold)
            {
                foreach (var dv in Baskin.Dirs)
                {
                    int sx = c.x + dv[0], sy = c.y + dv[1];
                    if (sx < 0 || sy < 0 || sx >= Baskin.N || sy >= Baskin.N) continue;
                    var cell = Baskin.CellAt(B, sx, sy);
                    // Sabotaj makineyi uzmanın tersine iter: o kare boş zemin olmalı (çarpışma hasarı karışmasın)
                    int px = c.x - dv[0], py = c.y - dv[1];
                    bool pushFree = px >= 0 && py >= 0 && px < Baskin.N && py < Baskin.N && Baskin.CellAt(B, px, py).T == "floor"
                        && Baskin.CellAt(B, px, py).O == null && Baskin.UnitAt(B, px, py) == null;
                    if (cell.T == "floor" && cell.O == null && Baskin.UnitAt(B, sx, sy) == null && Baskin.UnitAt(B, c.x, c.y) == null && pushFree) { at = c; side = (sx, sy); found = true; break; }
                }
                if (found) break;
            }
            Assert.IsTrue(found, "koridor karesi, boş komşusu ve itmenin boş karesi");
            var T = Member(src, "tek");
            K.Put(T, side.x, side.y);
            var m = K.AddMachine(src, "bakim", at.x, at.y);
            m.Hp = m.Max = 5;
            m.Armor = 0;
            src.ClearHover();
            yield return K.Settle(src, "kurulum");
            yield return HoverCard(src, at.x, at.y);
            Assert.IsTrue(Row(src.Current.HoverCard, FacilityConditionText.PlanColdAisle), "hover: " + Rows(src.Current.HoverCard));
            src.ClearHover();
            src.Select(K.Letter(T));
            yield return BoardPlayKit.PressKey(Key.Q);
            Assert.IsTrue(src.Armed, "gerçek Q sabotajı kurar");
            K.ClickTile(at.x, at.y);
            yield return K.Settle(src, "sabotaj");
            Assert.AreEqual(5 - (System.Math.Max(1, T.Power) + 1), m.Hp, "koridorda darbe 1 fazla");
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/cold_aisle.png"));
            yield return BoardPlayKit.Frames(3);
        }

        /// <summary>
        /// Bina şartları beşinci aşama (§B.9): TESSEL'in konteyner limanı. Fişte OLAY "İstif"; şeritte 2. tur "VİNÇ"; konteyner ve iniş
        /// yeri çizili; konteynerin kartı vincin kural kartı (Ek5-G8b, S154 a: "VİNÇ · kare", satırı "dinamit işlemez"). Taşıma turunda Teknisyen
        /// iniş yerinde: iniş yeri ve itme oku çizili, hover kuralın kalıbını yazar (S155 a: "konteyner bu tur sonunda iner"; vinç beklerken
        /// Core'un satırı); tur sonunda Teknisyen 1 hasar alır ve gidiş yönünde bir kare itilir, konteyner iner. İtme karesi kapalıysa
        /// (duvar ya da kenar) vinç bekler. Ekran görüntüsü Temp/stack_*.png.
        /// </summary>
        [UnityTest, Timeout(480000)]
        public IEnumerator Stack_WingPlayedFromSlip_CranePushesOnLanding()
        {
            yield return OrderFromSlip("jk", "Konteyner limanı", "İstif");
            var src = K.Live;
            var board = K.Board;
            Assert.AreEqual("istif", Sim.S.Raid.Params.Event);
            // Ek 5: tek oda; bölgenin olayı saldırı odasında (sürüm 15'te GEÇ'ten sonraki ara odada)
            var B = src.State;
            Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index, "saldırı odası");
            Assert.AreEqual("istif", B.Ev?.Id);
            Assert.AreEqual("VİNÇ", src.Current.TurnEvents[2], "şeritte taşıma turu");
            yield return K.Settle(src, "saldırı odası");
            K.Calm(src);
            var from = B.Ev.Mode == 0 ? B.Ev.P : B.Ev.Q;
            var land = B.Ev.Mode == 0 ? B.Ev.Q : B.Ev.P;
            int dx = System.Math.Sign(land.X - from.X), dy = System.Math.Sign(land.Y - from.Y);
            int px = land.X + dx, py = land.Y + dy;
            Assert.IsTrue(Baskin.IsContainer(B, from.X, from.Y), "konteyner kalkış yerinde");
            Assert.Greater(board.HazardShownCount("crane_spot"), 0, "iniş yeri çizili");
            src.ClearHover();
            yield return HoverCard(src, from.X, from.Y);
            // Ek5-G8b (Ek5-S154 a): konteynerin karesi vincin kural karesi; kart kuralın kartı (eskiden FacilityConditionText.ContainerTitle)
            StringAssert.StartsWith(RaidRuleCardText.Name("vinc") + " · ", src.Current.HoverCard?.Title ?? "", "kart: " + Rows(src.Current.HoverCard));
            Assert.AreEqual(0, src.Current.HoverCard.Max, "kural kartında CAN yok");
            Assert.IsTrue(Row(src.Current.HoverCard, "Geçilmez; atışı durdurur; dinamit işlemez"), "hover: " + Rows(src.Current.HoverCard));
            src.ClearHover();
            yield return K.EndTurnConfirmed(src);
            Assert.AreEqual(2, B.Turn);
            K.Calm(src);
            var T = Member(src, "tek");
            bool inBoard = px >= 0 && py >= 0 && px < Baskin.N && py < Baskin.N;
            bool open = inBoard && Baskin.CellAt(B, px, py).T != "wall" && Baskin.CellAt(B, px, py).O == null
                && Baskin.CellAt(B, px, py).Door == 0 && Baskin.CellAt(B, px, py).Vent == 0;
            foreach (var u in K.Standing(B))
                if (u != T && (u.X == land.X && u.Y == land.Y || u.X == px && u.Y == py)) K.Put(u, land.X == 0 && land.Y == 0 ? 1 : 0, 0);
            K.Put(T, land.X, land.Y);
            T.Armor = 0;
            int hp = T.Hp;
            src.ClearHover();
            yield return K.Settle(src, "taşıma turu");
            Assert.Greater(board.HazardShownCount(open ? "crane_land" : "crane_wait"), 0, "iniş yeri bu turun işaretiyle");
            // Ek5-G6: çelikte itme oku ekran katmanında (vincin şeridinde), 3B çizgi yok
            Assert.Greater(board.HazardShownCount("shove") + board.RuleArrows.Count(r => r.Shape == RaidIntentLayer.RuleShape.Arrow), 0, "itme oku çizili");
            yield return HoverCard(src, land.X, land.Y);
            // Ek5-G8b (Ek5-S155 a): iniş turunda kural kartının satırı tasarımın kalıbı (astates8.js :72); vinç beklerken Core'un satırı
            string row = open ? Loc.T("konteyner bu tur sonunda iner") : "Bu tur vinç bekler: iniş yeri kapalı ya da duran itilemez";
            Assert.IsTrue(Row(src.Current.HoverCard, row), "hover: " + Rows(src.Current.HoverCard));
            src.ClearHover();
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/stack_before.png"));
            yield return BoardPlayKit.Frames(3);
            yield return K.EndTurnConfirmed(src);
            Assert.AreEqual(hp - 1, T.Hp, "konteyner 1 hasar verdi");
            if (open)
            {
                Assert.AreEqual((px, py), (T.X, T.Y), "Teknisyen gidiş yönünde itildi");
                Assert.AreEqual("wall", Baskin.CellAt(B, land.X, land.Y).T, "konteyner indi");
                Assert.AreEqual("floor", Baskin.CellAt(B, from.X, from.Y).T);
            }
            else
            {
                Assert.AreEqual((land.X, land.Y), (T.X, T.Y), "itilemedi");
                Assert.AreEqual("wall", Baskin.CellAt(B, from.X, from.Y).T, "vinç bekledi");
            }
            yield return BoardPlayKit.Frames(4);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../Temp/stack_after.png"));
            yield return BoardPlayKit.Frames(3);
        }

        /// <summary>
        /// Katar (Ek 5, Ek5-A7b): WAYPOINT fişinden emir; kanadın tek vagonu saldırı odasıdır (kenar çizgileri Core sayısı kadar), gerçek
        /// Q ve tahta tıkıyla EMP makineyi kenardan düşürür, Z geri getirir, yeniden düşürür; EMP kendi Analist'ini düşürür. Hedeften
        /// sonra kaçışta ekip doğu kapısından çıkar (Ek5-S7 c).
        /// Sonuç kartının eki, operasyon raporunun satırı (5 vardiya), pano kartı, teleks bir kez; kayıttan devamda yinelenme yok.
        /// Sürüm 15'te giriş, ara ve hedef vagonları, AYIR ve takip oynanırdı.
        /// </summary>
        [UnityTest, Timeout(480000)]
        public IEnumerator Katar_WingPlayedFromSlip_FallThenExit()
        {
            // ---- 1–2. Masa ve emir
            yield return OrderFromSlip("na", "Sevkiyat katarı", "Katar");
            var src = K.Live;
            var board = K.Board;
            Assert.AreEqual("katar", Sim.S.Raid.Params.Event, "emir Katar şartıyla");

            // ---- 3. Tek vagon (saldırı odası): kenar, EMP ile makine ve Analist düşer
            var B = src.State;
            Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index, "saldırı vagonu");
            Assert.AreEqual("katar", B.Ev?.Id);
            Assert.IsTrue(src.Current.Log.Any(l => l.Text == Loc.F("— {0} —", B.Room.Name)), "gözcü vagonun adını yazar");
            Assert.AreEqual(DeskText.Upper(B.Room.Name), src.Current.Place, "görev çipinde vagonun adı");
            Assert.AreEqual("Sevkiyat katarı", src.Current.BlueprintBuilding, "antette bina");
            int core = Baskin.Hazards(B).Edges.Count(e => e.Kind == "brink");
            Assert.Greater(core, 0);
            Assert.AreEqual(core, board.HazardShownCount("brink"), "kenar şeridi (Ek5-G5 zemin örtüsü) Core'un kenar karesi başına bir kez");
            yield return K.Settle(src, "kurulum öncesi");
            K.Calm(src); K.Floor(src); K.Park(src);
            var m = K.Machine(B, 3, 0);
            int mid = m.Id;
            var E = Member(src, "emp");
            K.Put(E, 3, 3); K.Put(Member(src, "ana"), 6, 6); K.Put(Member(src, "tek"), 5, 6);
            src.ClearHover();
            yield return K.Settle(src, "kurulum");
            var played = new List<Baskin.Fx>();
            System.Action<Baskin.Fx, int, int> watch = (fx, i, n) => played.Add(fx);
            board.EffectPlaying += watch;
            src.Select(K.Letter(E));   // kayıt 28: seçim tuşu cep sırası ('2'), rol harfi değil
            yield return BoardPlayKit.PressKey(Key.Q);
            Assert.IsTrue(src.Armed, "gerçek Q EMP'yi kurar");
            yield return HoverCard(src, 3, 1);
            Assert.IsTrue(Row(src.Current.HoverCard, "Kenardan düşer · yok olur"), "önizleme: makine kenardan düşer");
            Assert.IsTrue(src.MarksFor(src.Current) != null);
            K.ClickTile(3, 1);
            Assert.IsTrue(B.Units.First(u => u.Id == mid).Dead, "makine kenardan düştü");
            Assert.AreEqual(Loc.F("{0} kenardan düştü.", Baskin.UnitTypes[m.Type].Name), src.Current.Log.Last().Text, "telsiz kaydı");
            yield return K.Settle(src, "düşme");
            Assert.IsTrue(played.Any(f => f.K == "fall" && f.Unit == mid), "fall canlandırması oynadı");
            Assert.IsTrue(board.UnitPiece(mid) == null || !board.UnitPiece(mid).gameObject.activeSelf, "parça yok");
            yield return BoardPlayKit.PressKey(Key.Z);
            yield return K.Settle(src, "geri alma");
            B = src.State;
            Assert.IsFalse(B.Units.First(u => u.Id == mid).Dead, "Z makineyi geri getirir");
            Assert.IsTrue(board.UnitPiece(mid) != null && board.UnitPiece(mid).gameObject.activeSelf, "parça yeniden kuruldu");
            Assert.AreEqual((3, 0), TileOf(board.UnitPiece(mid).transform.position), "parça kendi karesinde");
            src.Select(K.Letter(E));
            yield return BoardPlayKit.PressKey(Key.Q);
            K.ClickTile(3, 1);
            yield return K.Settle(src, "yeniden düşme");
            Assert.IsTrue(B.Units.First(u => u.Id == mid).Dead, "Q + tık yeniden verildi");
            // EMP kendi Analist'ini düşürür (yeteneği yeniden açık: test kurulumu)
            var A = Member(src, "ana");
            Member(src, "emp").Acted = false;
            K.Put(A, 3, 0);
            src.ClearHover();
            yield return K.Settle(src, "Analist");
            src.Select(K.Letter(E));
            yield return BoardPlayKit.PressKey(Key.Q);
            yield return HoverCard(src, 3, 1);
            Assert.IsTrue(Row(src.Current.HoverCard, Loc.F("Vagondan düşer · {0} vardiya yatar", 5)), "önizleme: ekip üyesi");
            K.ClickTile(3, 1);
            Assert.IsTrue(A.Overboard, "Analist kenardan düştü");
            Assert.AreEqual(Loc.F("{0} vagondan düştü.", A.PersonName), src.Current.Log.Last().Text, "telsiz kaydı");
            yield return K.Settle(src, "ekip düşmesi");
            Assert.AreEqual("VAGONDAN DÜŞTÜ", src.Current.Team.Single(t => t.Letter == K.Letter(A)).DownText, "kartta VAGONDAN DÜŞTÜ");
            Assert.IsTrue(board.UnitPiece(A.Id) == null || !board.UnitPiece(A.Id).gameObject.activeSelf, "kenardan düşen tahtada yatmaz");
            board.EffectPlaying -= watch;

            // ---- 4. Hedef ve kaçış: kaçışta kapı tesisin kapısı (doğu)
            yield return K.TakeTarget(src);
            B = src.State;
            Assert.IsTrue(Baskin.IsFinalExit(B), "kaçışta tesisin girişi");
            Assert.IsTrue(B.Room.West.All(p => p.X == Baskin.N - 1), "kapı doğu kenarında (H5/H4)");

            // ---- 5. Kapıdan çıkış (kapıda Çık ile çıkar)
            yield return K.WalkOut(src);

            // ---- 6. Sonuç kartı
            yield return BoardPlayKit.WaitFor(() => src.Current.Finished, 6, "sonuç kartı");
            Assert.AreEqual(Loc.T("SEKTÖR GERİ ALINDI"), src.Current.ResultTitle);
            StringAssert.EndsWith(Loc.F("· {0} vagondan düştü", 1), src.Current.ResultRows.Last().Value, "ekip satırının eki");
            int retaken = Telexes("SEKTÖR GERİ ALINDI");
            var person = Sim.Board.People.First(p => p.Id == Sim.S.Raid.Params.Squad[A.Slot].PersonId);
            yield return BoardPlayKit.WaitSeconds(.8f);
            src.Continue();
            yield return BoardPlayKit.WaitFor(() => !RaidLauncher.IsRaidLoaded, 8, "baskın sahnesi kapanmadı");
            var raidres = Sim.Record.commands.Last(c => c.kind == "raidres");
            Assert.AreEqual(1, RaidResult.Decode(raidres.a).Overboard.Count, "raidres: Overboard dolu");
            Assert.IsTrue(person.Alive, "kenardan düşen yaşar");
            Assert.AreEqual(5, person.Down, "5 vardiya yatış");

            // ---- 7. Rapor, pano, teleks
            yield return BoardPlayKit.WaitFor(() => Operation.ReportOpen, 8, "operasyon raporu inmedi");
            yield return BoardPlayKit.WaitSeconds(1.2f);
            var report = OperationReportBuilder.Build(Sim);
            var row = report.Results.FirstOrDefault(r => r.Value == FacilityConditionText.ReportOverboard(5));
            Assert.IsNotNull(row, "Analist satırı: vagondan düştü · 5 vardiya yatış (" + string.Join(" | ", report.Results.Select(r => r.Label + "=" + r.Value)) + ")");
            Assert.AreEqual(OperationTone.Alert, row.Tone);
            var card = PlanningBoardSnapshotBuilder.Build(Sim, new BoardUiState(), false, false, false).People.First(p => p.Id == person.Id);
            Assert.AreEqual(Loc.F("Yatıyor · {0} v.", 5), card.Strip, "pano kartında yatış 5");
            yield return BoardPlayKit.PressKey(Key.Enter);
            yield return BoardPlayKit.WaitFor(() => !Operation.Busy, 4, "rapor dosyalanmadı");
            yield return BoardPlayKit.WaitSeconds(.6f);
            Assert.AreEqual(retaken + 1, Telexes("SEKTÖR GERİ ALINDI"), "sonuç teleksi bir kez");

            // ---- 8. Kayıttan devam: yinelenme yok, yatış aynı
            int telex = Telexes("SEKTÖR GERİ ALINDI");
            Sim.Record.day = Sim.S.Day;
            SaveStore.Write(Sim.Record);
            yield return ShiftPlayKit.Continue();
            DeskLoc.Instance.SetLanguage(DeskLang.Tr);
            yield return BoardPlayKit.WaitSeconds(1f);
            Assert.AreEqual(telex, Telexes("SEKTÖR GERİ ALINDI"), "kayıttan devamda teleks yinelenmez");
            Assert.IsFalse(Operation.ReportOpen, "rapor yeniden açılmaz");
            var again = Sim.Board.People.First(p => p.Id == person.Id);
            Assert.IsTrue(again.Alive);
            Assert.AreEqual(5, again.Down, "kayıttan devamda yatış aynı");
        }

        [UnityTest, Timeout(420000)]
        public IEnumerator Yalpa_WingPlayedFromSlip_TiltShownAndSlides()
        {
            // ---- 1. Masa ve emir (cıvata kademesi 1: kurulum)
            yield return OrderFromSlip("oc", "Yüzer maden platformu", "Yalpa", s => s.Facility.Counter[FacilityCounters.Index(FacilityCounters.Push)] = 1);
            var src = K.Live;
            var board = K.Board;
            Assert.AreEqual("yalpa", Sim.S.Raid.Params.Event);

            // ---- 2–3. Ek 5: tek oda; yalpa saldırı odasında (sürüm 15'te giriş odası şartsız); tur sınırı yok, çift turların sonunda yatar (kayıt 27)
            var B = src.State;
            Assert.AreEqual(FacilityMaps.AttackIndex, B.Room.Index, "saldırı odası");
            Assert.AreEqual("yalpa", B.Ev?.Id);
            Debug.Log("[FacilityConditionPlayTests] Yalpa saldırı odası " + B.Room.Id);
            Assert.AreEqual("Yüzer maden platformu", src.Current.BlueprintBuilding, "antette bina");
            Assert.AreEqual("←", src.Current.TurnEvents[2]);
            Assert.AreEqual("→", src.Current.TurnEvents[4]);
            Assert.IsNull(src.Current.TurnEvents[1], "tek turda yatış yok");
            Assert.IsNull(src.Current.TurnEvents[3], "tek turda yatış yok");
            yield return K.Settle(src, "kurulum öncesi");
            K.Calm(src); K.Floor(src); K.Park(src);
            yield return K.Settle(src, "kurulum");

            // ---- 4. Tur 1: soluk oklar ve YALPA 2
            // Ek5-G6 (A11): kenar okları ekran katmanında, gelecek turda soluk; 3B'de yalnız YALPA 2 etiketi. Düzeltme: tasarım kenarın her
            // satırına ok çiziyor, duvar satırına da (astates8.js:174); Core'un kenarı yalnız yönü ve türü verir
            int col = Baskin.N;
            Assert.AreEqual(col, board.RuleArrows.Count(r => r.Shape == RaidIntentLayer.RuleShape.Edge && r.Faded), "soluk oklar");
            Assert.AreEqual(1, board.HazardShownCount("tilt_next"), "YALPA 2");
            Assert.AreEqual("YALPA 2", src.MarksFor(src.Current).Hazards.Marks.Single(h => h.Kind == "tilt_next").Label);
            Assert.AreEqual(0, board.HazardShownCount("slide"));
            yield return K.EndTurnConfirmed(src);
            Assert.AreEqual(2, B.Turn, "yatış turu");

            // ---- 5. Tur 2: kurulum, hatlar, hover
            K.Calm(src); K.Floor(src);
            var A = Member(src, "ana"); var T = Member(src, "tek"); var E = Member(src, "emp");
            K.Put(A, 0, 3);
            K.Put(T, 7, 0);
            K.Put(E, 6, 6); K.MakeBody(src, E);
            // Açıktaki makine: batısı boş zemin olan kare (kapalı kepenk ve sandık nişi duvar kalır)
            var spot = (from y in new[] { 2, 3, 1, 4 } from x in new[] { 4, 3, 5 }
                        where Baskin.CellAt(B, x, y).T == "floor" && Baskin.CellAt(B, x - 1, y).T == "floor" && Baskin.CellAt(B, x - 1, y).O == null
                              && Baskin.UnitAt(B, x, y) == null && Baskin.UnitAt(B, x - 1, y) == null && !Baskin.IsGateTile(B, x, y)
                        select (x, y)).First();
            var e = K.Machine(B, spot.x, spot.y);
            var bolted = K.AddMachine(src, "zdron", 5, 5);
            Baskin.CellAt(B, 2, 4).O = new Baskin.Obj { K = "hurda", Hp = 2, Max = 2 };
            B.CargoX = 6; B.CargoY = 1;
            src.ClearHover();
            yield return K.Settle(src, "yatış kurulumu");
            Assert.IsTrue(Baskin.Bolted(B, bolted), "imza makinesi cıvatalı");
            var slides = Baskin.Slides(B);
            // Ek5-G6 (A11): kayma okları ekran katmanında, her kayma bir ok (çarpan da varış karesine; −1 kural hasarı kutusunda)
            Assert.AreEqual(slides.Count, board.RuleArrows.Count(r => r.Shape == RaidIntentLayer.RuleShape.Arrow), "kayma okları çizili");
            Assert.AreEqual(0, board.HazardShownCount("slide"), "3B hat yok");
            Assert.IsTrue(board.RuleDamageBoxes.Any(b => b.unit == A.Id && b.label.Box.ShowsRuleDamage), "duvara çarpacak uzmanın kural hasarı kutusu");
            Assert.IsTrue(slides.Any(l => l.X == 0 && l.Y == 3 && l.Hit), "duvara bitişik uzmanın hattının ucu kırmızı (Hit)");
            Assert.IsFalse(slides.Any(l => l.X == 5 && l.Y == 5), "cıvatalıda hat yok");
            Assert.AreEqual(col, board.RuleArrows.Count(r => r.Shape == RaidIntentLayer.RuleShape.Edge && !r.Faded), "koyu oklar");
            Assert.AreEqual(1, board.HazardShownCount("tilt"), "YALPA 1");
            yield return HoverCard(src, e.X, e.Y);
            Assert.IsTrue(Row(src.Current.HoverCard, "Yatışta 1 kare kayar", "batı"), "hover: kayar · " + Rows(src.Current.HoverCard) + " · hatlar " + string.Join(";", slides.Select(l => l.X + "," + l.Y + ">" + l.X2 + (l.Hit ? "!" : ""))) + " · tur " + B.Turn + " e " + e.X + "," + e.Y);
            yield return HoverCard(src, 5, 5);
            Assert.IsTrue(Row(src.Current.HoverCard, "Cıvatalı: yatışta kaymaz"), "hover: cıvatalı · " + Rows(src.Current.HoverCard));
            src.ClearHover();
            // Beklenen: kopyada evre (makinelerin planı yatıştan sonra); kayan makine kaydıktan sonra yürümeli
            var copy = B.Clone();
            Assert.IsTrue(Baskin.EndTurn(copy));
            var slideE = slides.Single(l => l.X == e.X && l.Y == e.Y);
            Assert.IsFalse(slideE.Hit, "açıktaki makine kayar");
            var arrival = (slideE.X2, slideE.Y2);
            var planned = copy.Units.First(u => u.Id == e.Id);
            Assert.AreNotEqual(arrival, (planned.X, planned.Y), "kurulum: makine kaydıktan sonra yürür");
            int aHp = A.Hp;

            // ---- Gerçek Enter: yatış
            var fxs = new List<Baskin.Fx>();
            System.Action<Baskin.Fx, int, int> watch = (fx, i, n) => fxs.Add(fx);
            board.EffectPlaying += watch;
            var trail = new List<(int, int)> { TileOf(board.UnitPiece(e.Id).transform.position) };
            int turn = B.Turn;
            yield return BoardPlayKit.PressKey(Key.Enter);
            if (src.Current.EndConfirm) yield return BoardPlayKit.PressKey(Key.Enter);
            float waited = 0;
            while ((src.Executing || src.Busy || B.Turn == turn) && waited < 15)
            {
                if (board.UnitPiece(e.Id) != null && TileOf(board.UnitPiece(e.Id).transform.position) is var tile && tile != trail[trail.Count - 1]) trail.Add(tile);
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            board.EffectPlaying -= watch;
            yield return K.Settle(src, "yatış evresi");
            Assert.IsTrue(fxs.Any(f => f.K == "ev" && f.Obj == "yalpa" && f.Dx < 0), "yalpa canlandırması oynadı (batı)");
            Assert.IsTrue(src.Current.Log.Any(l => l.Turn == turn && l.Text == "Platform batıya yattı."), "telsiz kaydı: " + string.Join(" | ", src.Current.Log.Select(l => l.Turn + " " + l.Text)));
            Assert.AreEqual((planned.X, planned.Y), (e.X, e.Y), "makine Core'daki karesinde");
            Assert.AreEqual(arrival, trail[1], "makine önce kaydı, sonra kayma karesinden yürüdü: " + string.Join(" ", trail));
            Assert.AreEqual((planned.X, planned.Y), trail[trail.Count - 1], "yürüyüş planındaki karede bitti");
            Assert.AreEqual(RaidBoard3D.W(e.X, e.Y), board.UnitPiece(e.Id).transform.position, "parça W(x,y)");
            // Cıvatalı yatışta tutar (kayma ve cıvata efekti yok); sonra planına yürüyebilir
            Assert.IsFalse(fxs.Any(f => (f.K == "slide" || f.K == "bolted") && f.Unit == bolted.Id), "cıvatalı kaymaz, sessiz tutar");
            var boltedPlanned = copy.Units.First(u => u.Id == bolted.Id);
            Assert.AreEqual((boltedPlanned.X, boltedPlanned.Y), (bolted.X, bolted.Y), "cıvatalı Core'daki karesinde");
            Assert.AreEqual(aHp - 1, A.Hp, "duvara çarpan 1 hasar");
            Assert.AreEqual((0, 3), (A.X, A.Y));
            Assert.AreEqual((5, 6), (E.X, E.Y), "gövde kaydı");
            Assert.AreEqual(RaidBoard3D.W(5, 6), board.UnitPiece(E.Id).transform.position, "gövdenin parçası");
            Assert.AreEqual((5, 1), (B.CargoX, B.CargoY), "yük kaydı");
            Assert.AreEqual("hurda", Baskin.CellAt(B, 1, 4).O?.K, "hurda kaydı");
            Assert.IsNotNull(board.ObjectPiece(1, 4), "hurdanın parçası yeni karede");
            Assert.IsNull(board.ObjectPiece(2, 4), "eski karede parça yok");
            Assert.AreEqual(RaidBoard3D.W(1, 4), board.ObjectPiece(1, 4).transform.position);

            // ---- 7. Kanadın kalanı, sonuç kartı, rapor (yatan EMP uzmanı kurulumdu: ayağa kalkar)
            E.Dead = false; E.Hp = E.Max;
            src.ClearHover();
            var visits = new List<string>();
            yield return K.PlayWing(src, visits);
            Assert.AreEqual(Loc.T("SEKTÖR GERİ ALINDI"), src.Current.ResultTitle);
            Assert.AreEqual("BASKIN · V." + (Sim.S.Day + 1).ToString("000"), src.Current.ResultHead, "sonuç kartının üst yazısı (yer satırı kalktı, Ek5-V232)");
            yield return BoardPlayKit.WaitSeconds(.8f);
            src.Continue();
            yield return BoardPlayKit.WaitFor(() => !RaidLauncher.IsRaidLoaded, 8, "baskın sahnesi kapanmadı");
            yield return BoardPlayKit.WaitFor(() => Operation.ReportOpen, 8, "operasyon raporu inmedi");
            var report = OperationReportBuilder.Build(Sim);
            Assert.IsTrue(report.Success);
            StringAssert.StartsWith(Sim.RegionName("oc") + " · ", report.Target, "raporun hedefi (bölge ve kanat)");
        }
    }
}
