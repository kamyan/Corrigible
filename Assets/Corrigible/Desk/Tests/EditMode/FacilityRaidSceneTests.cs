using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis baskını Baskin sahnesinde (aşama 3; Docs/TESIS-BASKINLARI-TASARIMI.md §3.3–3.5, §11.5): ilk odanın geçit satırı, donanımı,
    /// amacı ve anteti; kapı, geri alma ve GEÇ ile sıradaki paftanın açılması (raid_room); kanadın tamamı ve sonuç kartı; eski tek
    /// tahtanın değişmemesi. GameController'sız: rapor doğrudan simülasyona (OpenFacilityForValidation). Düzenleme modunda geçiş
    /// eşzamanlıdır. Boş sahne açıkken koşar (Baskin.unity eklemeli açılır).
    /// <para>Ek 5 (Ek5-A7a; test adları tarihî): emrin tek odası saldırı odası; geçit satırı, GEÇ ve sıradaki pafta yok. Kaçışta tesisin
    /// girişine basan uzman çıkar (Ek5-S7 c), son uzman çıkınca oda raporu dosyalanır (raid_room) ve sonuç kartı açılır; kareler ve
    /// gözcü başlığı öneksiz (Ek5-S54), antet tek pafta.</para>
    /// </summary>
    public class FacilityRaidSceneTests
    {
        static void WithLive(System.Action<LiveRaidDataSource> body)
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                body(live);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        static Simulation Facility()
        {
            var sim = FacilityDeskKit.New();
            FacilityDeskKit.StartFirst(sim);
            return sim;
        }

        static char Letter(Baskin.Unit u) => Baskin.UnitTypes[u.Type].Short[0];

        /// <summary>Ayaktaki uzman kapı karesine ışınlanır (kurulum), sonra gerçek yoldan seçilip kapıya sokulur.</summary>
        static void ToGate(LiveRaidDataSource live, Baskin.Unit u)
        {
            var g = FacilityDeskKit.FreeGate(live.State, u);
            Assert.IsTrue(g.HasValue, "boş kapı karesi yok: " + live.State.Room.Id);
            u.X = g.Value.X; u.Y = g.Value.Y;
            live.ClearHover();
            live.Select(Letter(u));
            Assert.AreEqual(Letter(u), live.Selected, "seçilemedi: " + u.Type);
            live.EnterGate();
            Assert.IsTrue(u.Out, "kapıya girmedi: " + u.Type);
        }

        static void AllToGate(LiveRaidDataSource live)
        {
            FacilityDeskKit.Calm(live.State);
            foreach (var u in FacilityDeskKit.Standing(live.State)) ToGate(live, u);
        }

        /// <summary>
        /// Tek kip · MapSeed bekçisi (tasarım §4.4 madde 9): kampanya emrinden açılan tesis odası bölgenin bina kitini giyer. Emrin
        /// MapSeed'i harekâtın tohumudur (0 olsaydı bütün tesis tahtaları derleme hatası vermeden varsayılan kite düşerdi).
        /// </summary>
        [Test]
        public void FacilityRoom_UsesRegionKit()
        {
            var sim = Facility();
            var p = sim.S.Raid.Params;
            Assert.AreEqual(sim.S.Seed, p.MapSeed, "emrin MapSeed'i harekâtın tohumu");
            Assert.AreNotEqual(0u, p.MapSeed);
            Assert.AreEqual(p.Region, RaidKitText.KitFor(p.Region, p.MapSeed), "tahtasız kural: bölgenin kiti");
            WithLive(live =>
            {
                live.OpenFacilityForValidation(sim);
                Assert.IsNotNull(live.State.Room, "tesis odası");
                Assert.AreEqual(p.Region, live.State.Params.Region);
                Assert.AreEqual(p.Region, live.KitId, "odanın kiti bölgenin kiti");
                Assert.AreNotEqual(RaidKitText.Default, live.KitId);
            });
        }

        [Test]
        public void FacilityRoom_GateRowDeviceAndGoal()
        {
            WithLive(live =>
            {
                var sim = Facility();
                live.OpenFacilityForValidation(sim);
                var vm = live.Current;
                Assert.AreEqual(FacilityMaps.AttackIndex, live.State.Room.Index, "emrin tek odası saldırı odası");
                Assert.AreEqual(RoomType.Target, live.State.Room.Type);
                Assert.IsFalse(vm.Targets.Any(t => t.Name == Loc.T("İleri geçit")), "geçit satırı yok");
                Assert.AreEqual(0, Baskin.GateTiles(live.State).Count, "kaçıştan önce kapı yok");
                // Ek5-S9 a: donanım saldırı odasında
                var device = vm.Targets.Single(t => t.Name == Loc.T(Baskin.ObjNames[live.State.Room.Device]));
                Assert.IsFalse(device.Armor, "donanım zırhlı hedef değil");
                Assert.AreEqual("thumb_cooling", device.Thumb);
                StringAssert.DoesNotContain("-", device.Cell, "kare öneksiz");
                Assert.AreEqual(Loc.T("Amaç: kasadan ikmal al"), vm.Goal, "ilk kanat ikmal");
                Assert.AreEqual(1, vm.BlueprintWing);
                Assert.AreEqual(1, vm.BlueprintSheet, "tek pafta");
                Assert.AreEqual(DeskText.Upper(live.State.Room.Name), vm.Place);
                Assert.AreEqual(Loc.F("— {0} —", live.State.Room.Name), vm.Log[0].Text, "gözcü başlığı pafta numarasız");
                Assert.IsFalse(vm.Log.Any(l => l.Text.Contains("PAFTA")), string.Join(" | ", vm.Log.Select(l => l.Text)));
                Assert.IsFalse(vm.Finished);
                Assert.AreEqual(0, sim.S.Raid.Reports.Count, "açılış rapor yazmaz");
            });
        }

        [Test]
        public void GateAndPass_OpenTheNextSheet()
        {
            WithLive(live =>
            {
                var sim = Facility();
                live.OpenFacilityForValidation(sim);
                FacilityDeskKit.Calm(live.State);
                FacilityDeskKit.StartEscape(live.State);
                Assert.IsTrue(Baskin.IsFinalExit(live.State), "kaçışta kapı tesisin girişi");
                var first = FacilityDeskKit.Standing(live.State).First();
                int id = first.Id;
                ToGate(live, first);
                Assert.IsTrue(first.Out, "kapıya basan çıkar (kapıda bekleme yok)");
                Assert.AreEqual(0, sim.S.Raid.Reports.Count, "tahtada uzman varken oda bitmez");

                // Geri alma son çıkışı kaldırır; uzman yeniden çıkar
                live.Undo();
                var back = live.State.Units.First(u => u.Id == id);
                Assert.IsFalse(back.Out, "geri alma çıkışı kaldırır");
                Assert.AreEqual(3, FacilityDeskKit.Standing(live.State).Length);
                foreach (var u in FacilityDeskKit.Standing(live.State)) ToGate(live, u);

                // Son uzman çıkınca oda raporu dosyalanır, sonuç kartı açılır; sıradaki pafta yok
                Assert.AreEqual(1, sim.S.Raid.Reports.Count);
                Assert.AreEqual("raid_room", sim.Record.commands.Last().kind);
                Assert.IsTrue(sim.RaidRoomsClosed);
                Assert.IsTrue(live.Current.Finished, "sonuç kartı");
                Assert.AreEqual(FacilityMaps.AttackIndex, live.State.Room.Index);
                Assert.IsTrue(live.Current.Log.Any(l => l.Text.StartsWith("— Oda kapandı · ")), "kapanış satırı");
                Assert.IsFalse(live.Current.Log.Any(l => l.Text.Contains("PAFTA")), string.Join(" | ", live.Current.Log.Select(l => l.Text)));
            });
        }

        [Test]
        public void WholeWing_ResultCardSumsTheRooms()
        {
            WithLive(live =>
            {
                var sim = Facility();
                int start = sim.Record.commands.Count;
                live.OpenFacilityForValidation(sim);
                Assert.AreEqual(FacilityMaps.AttackIndex, live.State.Room.Index);
                FacilityDeskKit.StartEscape(live.State);
                AllToGate(live);
                Assert.IsTrue(live.Current.Finished, "sonuç kartı yok");
                var reps = sim.S.Raid.Reports;
                Assert.AreEqual(1, reps.Count, "kanadın tek odası");
                Assert.IsTrue(sim.RaidRoomsClosed);
                CollectionAssert.AreEqual(new[] { "raid_room" }, sim.Record.commands.Skip(start).Select(c => c.kind).ToArray());
                Assert.AreEqual(Loc.T("SEKTÖR GERİ ALINDI"), live.Current.ResultTitle);
                Assert.AreEqual(RaidResultText.Head(live.Current.BlueprintShift), live.Current.ResultHead, "üst yazı: tur ve pafta yok (Ek5-V232)");
                Assert.IsTrue(live.Current.ResultRows.Any(r => r.Label == Loc.T("TAHLİYE") && r.Value == "3/3"));
                // Ek 4'ün yürüyerek çıkış ve temiz pafta satırları (dönüş yolu) kalktı
                Assert.IsFalse(live.Current.Log.Any(l => l.Text.Contains("yürüyerek") || l.Text.Contains("PAFTA")), string.Join(" | ", live.Current.Log.Select(l => l.Text)));
                Assert.IsFalse(sim.S.RaidLog.Any(), "sonuç (raidres) yalnız kartın ardından");
                // Kart açıkken dil değişirse hedef odasının satırları da yeni dilde (önbellekteki ad açılış dilinde donmaz)
                Assert.AreEqual(("HEDEF", "İkmal kasası alındı"), (live.Current.ResultRows[0].Label, live.Current.ResultRows[0].Value));
                var lang = DeskLoc.Instance.Lang;
                try
                {
                    DeskLoc.Instance.SetLanguage(DeskLang.En);
                    live.ClearHover();
                    Assert.AreEqual(("TARGET", "Supply crate taken"), (live.Current.ResultRows[0].Label, live.Current.ResultRows[0].Value));
                }
                finally { DeskLoc.Instance.SetLanguage(lang); }
            });
        }

        /// <summary>Kayda geçen paftalar (Ek 5, Ek5-B6b: telsiz masası kalktı, veri durur; FacilityRadioDeskTests'ten): Core'un bilinen
        /// odalarından, bu baskında dosyalananlar; açılışta ve raporsuz devamda boş. Okunması komut yazmaz, RNG çekmez; yayın kapanış
        /// satırıyla biter.</summary>
        [Test]
        public void Source_RecordedSheetsFollowTheKnownRooms()
        {
            WithLive(live =>
            {
                var sim = Facility();
                var rooms = sim.S.Raid.Params.Rooms;
                Assert.AreEqual(1, rooms.Count, "emrin tek odası");
                live.OpenFacilityForValidation(sim);
                Assert.IsFalse(live.Current.OnAir, "açılışta yayın yok");
                CollectionAssert.IsEmpty(live.Current.TapeSheets, "açılışta kayıt yok");
                live.OpenFacilityForValidation(sim);
                CollectionAssert.IsEmpty(live.Current.TapeSheets, "raporsuz devamda kayıt yok");

                FacilityDeskKit.Calm(live.State);
                FacilityDeskKit.StartEscape(live.State);
                int commands = sim.Record.commands.Count;
                foreach (var u in FacilityDeskKit.Standing(live.State)) ToGate(live, u);
                Assert.IsTrue(sim.RaidRoomsClosed, "son uzman çıkınca oda dosyalandı");
                Assert.IsTrue(sim.FacilityKnown(rooms[0]), "girilen oda bilinir (Core)");
                CollectionAssert.AreEqual(new[] { 1 }, live.Current.TapeSheets, "kayda geçen pafta");
                Assert.IsFalse(live.Current.OnAir, "kapanış satırıyla biter (düzenleme modunda eşzamanlı)");
                Assert.AreEqual(commands + 1, sim.Record.commands.Count, "yalnız oda raporu (raid_room)");
                uint rng = sim.S.Rng.State;
                live.ClearHover();
                Assert.AreEqual(rng, sim.S.Rng.State, "okunması RNG çekmez");
            });
        }
    }
}
