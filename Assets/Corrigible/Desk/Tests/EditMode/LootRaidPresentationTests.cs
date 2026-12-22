using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    public sealed class LootRaidPresentationTests
    {
        [Test]
        public void LootCommandRoute_PresentsCargoObjectiveAndCollectedResult()
        {
            var root = new GameObject("İkmal görev sunumu");
            root.SetActive(false);
            try
            {
                var source = root.AddComponent<LiveRaidDataSource>();
                var state = Baskin.Create(new RaidParams { Seed = 11, MissionKind = "loot", Region = "weu", SectorId = "weu_2" });
                for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) state.Cells[y, x] = new Baskin.Cell { T = "floor" };
                state.Cells[3, 3].O = new Baskin.Obj { K = "node", Hp = 4, Max = 4 };
                for (int x = 5; x < 8; x++) state.Cells[7, x].O = new Baskin.Obj { K = Baskin.StationKind, Hp = 3, Max = 3 };
                var technician = state.Units.First(u => u.Type == "tek");
                technician.X = 2; technician.Y = 3;
                // Öteki uzmanlar giriş karelerinin yakınında (üstünde duran kaçış başlarken hemen çıkar)
                var emp = state.Units.First(u => u.Type == "emp"); emp.X = 2; emp.Y = 1;
                var analyst = state.Units.First(u => u.Type == "ana"); analyst.X = 3; analyst.Y = 0;
                state.Spawns.Clear();
                source.OpenForValidation(state);
                Assert.IsTrue(source.Current.CanRetreat);
                Assert.IsTrue(source.Current.IsLootMission);
                Assert.AreEqual(Loc.T("İkmal kasası"), source.Current.Targets.Single().Name);
                // Yağma hedefi ikmal sandığı (sunucu dolabı değil); görev çipinin başında oda, ipucunda bina ve oda
                Assert.AreEqual("thumb_crate", source.Current.Targets.Single().Thumb);
                Assert.AreEqual(DeskText.Upper(Loc.T("UPS odası")), source.Current.Place);
                StringAssert.StartsWith(Loc.F("Yer · {0} · {1:00} {2}", Loc.T("Banka veri merkezi"), 2, Loc.T("UPS odası")), source.Current.AbilityTip);
                source.Select('T');
                Assert.AreEqual(Loc.T("İkmal alma"), source.Current.UnitRows[1].Text);
                source.Arm();
                source.Use(new Vector2Int(3, 3));
                // Kasa açıldı: kaçış başlar, bütün ekip girişten çıkmalı; geri çekilme yok
                Assert.IsFalse(source.Current.Finished);
                Assert.IsTrue(source.Current.Escaping);
                Assert.IsFalse(source.Current.CanRetreat);
                Assert.AreEqual(Loc.T("Amaç: malzemeyle girişten çık"), source.Current.Goal);
                // Düzenleme modunda EMRİ İLET makineleri oynatmaz: tur motorda biter (makineler devre dışı)
                foreach (var e in state.Units.Where(u => u.Side == 'e')) e.Dead = true;
                Assert.IsTrue(Baskin.EndTurn(state));
                source.Select('T');
                source.Move(new Vector2Int(0, 2));
                // Teknisyen malzemeyle çıktı: kartı tahliye edildi, seçilemez; baskın öteki uzmanlar çıkana kadar sürer
                Assert.IsFalse(source.Current.Finished);
                Assert.IsTrue(source.Current.Team.First(t => t.Letter == 'T').Out);
                Assert.AreEqual(Loc.T("Amaç: ekibi girişten çıkar"), source.Current.Goal);
                source.Select('T');
                Assert.AreNotEqual('T', source.Selected);
                source.Select('E');
                source.Move(new Vector2Int(0, 1));
                Assert.IsFalse(source.Current.Finished);
                source.Select('A');
                source.Move(new Vector2Int(0, 0));
                Assert.IsTrue(source.Current.Finished);
                Assert.IsTrue(source.Current.Success);
                Assert.AreEqual(Loc.T("SEKTÖR GERİ ALINDI"), source.Current.ResultTitle);
                Assert.IsTrue(source.Current.Targets.Single().Broken);
                CollectionAssert.AreEqual(new[] { (Loc.T("HEDEF"), "İkmal kasası alındı"), (Loc.T("İSTASYON"), "3/3 ayakta"), (Loc.T("TAHLİYE"), "3/3") }, source.Current.ResultRows.Select(r => (r.Label, r.Value)));
                Assert.AreEqual("BASKIN", source.Current.ResultHead, "örnek tahtanın vardiyası yok (Ek5-V232)");
            }
            finally { Object.DestroyImmediate(root); }
        }

        /// <summary>
        /// İkmal sandığı parçası: düğüm dolabından ayrı, kırmızısız (kırmızı yalnız YZ), dolaptan alçak; açık hâli ve küçük resmi
        /// var. Küçük resim sprite kaydında adla bulunur.
        /// </summary>
        [Test]
        public void LootCrate_IsItsOwnRedlessPiece()
        {
            var lib = UnityEditor.AssetDatabase.LoadAssetAtPath<Corrigible.Game.Raid.RaidPieceLibrary>("Assets/Corrigible/Settings/RaidPieceLibrary.asset");
            Assert.IsNotNull(lib.lootCrate);
            Assert.IsNotNull(lib.lootCrateOpen);
            Assert.AreNotSame(lib.node, lib.lootCrate);
            foreach (var go in new[] { lib.lootCrate.gameObject, lib.lootCrateOpen })
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials.Where(m => m != null && m.HasProperty("_BaseColor")))
                    {
                        Color.RGBToHSV(m.GetColor("_BaseColor"), out float h, out float sat, out _);
                        Assert.IsFalse((h < 0.04f || h > 0.96f) && sat > 0.5f, go.name + "/" + r.name + " kırmızı: " + m.name);
                    }
            // Gövde boyu (etiket ve TMP hariç; RaidPiece.VisualHeight) sahneye kurulmuş kopyalarda
            var crate = Object.Instantiate(lib.lootCrate);
            var node = Object.Instantiate(lib.node);
            var open = Object.Instantiate(lib.lootCrateOpen);
            try
            {
                Assert.Less(crate.VisualHeight, node.VisualHeight - 0.15f, "sandık dolaptan alçak");
                // Ek5-C2 (Ek5-V17): boşalan kasa tasarımın ikmal_kasasi_bos GLB'si (içi boş, kapağı dik; sstates.js:17 r π/2). Gövdesi kapalı kasadan
                // ve dolaptan alçak, karede; kapağın boyu tasarımın (modeller.json: 1,112; Ek 4'ün kapağı 0,753'tü), batıya en çok 0,7 uzanır
                var model = open.transform.Find("Visual/GLB_kok/ikmal_kasasi_bos");
                Assert.IsNotNull(model, "boş kasanın modeli");
                var lid = model.Find("Node-21");
                Assert.IsNotNull(lid, "kapağın düğümü");
                Bounds Box(System.Func<Renderer, bool> pick) => open.GetComponentsInChildren<Renderer>().Where(pick).Select(r => r.bounds).Aggregate((x, y) => { x.Encapsulate(y); return x; });
                var b = Box(_ => true);
                float body = Box(r => !r.transform.IsChildOf(lid)).max.y;
                Assert.Less(body, node.VisualHeight, "boşalan sandığın gövdesi dolaptan alçak");
                Assert.Less(body, crate.VisualHeight, "boşalan sandığın gövdesi kapalı sandıktan alçak");
                Assert.AreEqual(1.112f, b.max.y, 0.005f, "dik kapağın boyu tasarımın");
                Assert.LessOrEqual(Mathf.Max(b.max.x, b.max.z, -b.min.z), 0.4501f, "boşalan sandığın gövdesi karenin içinde");
                Assert.LessOrEqual(-b.min.x, 0.7f, "açık kapak");
            }
            finally { Object.DestroyImmediate(crate.gameObject); Object.DestroyImmediate(node.gameObject); Object.DestroyImmediate(open); }
            Assert.IsTrue(DeskSprites.Instance.TryGet("thumb_crate", out var e) && e.sprite != null, "küçük resim kayıtta");
        }

        /// <summary>Kadro, 1–3 sırası ve kişi kartının adı gerçek kadrodan (kişisiz uzmanda ad rol, rol satırı boş); Madenci'nin ve Sis uzmanının yetenek
        /// satırı kalan hakla.</summary>
        [Test]
        public void PickedSquad_DrivesPersonCardAndAbilityRows()
        {
            var root = new GameObject("Seçilen kadro sunumu");
            root.SetActive(false);
            try
            {
                var source = root.AddComponent<LiveRaidDataSource>();
                var state = Baskin.Create(new RaidParams
                {
                    Seed = 11, Roles = new System.Collections.Generic.List<string> { "tek", "maden", "duman" },
                    Squad = new System.Collections.Generic.List<SquadSlot> { new SquadSlot { Type = "tek", Hp = 3 }, new SquadSlot { Type = "maden", Hp = 3 }, new SquadSlot { Type = "duman", Hp = 2 } },
                });
                source.OpenForValidation(state);
                CollectionAssert.AreEqual(new[] { 'T', 'M', 'S' }, source.Current.Team.Select(t => t.Letter).ToArray());
                Assert.AreEqual(Loc.T("MADENCİ"), source.Current.Team[1].Name);
                source.Select('M');
                // Kayıt 28: kartta Hareket satırı kalktı; yetenek satırı ilk satır
                Assert.AreEqual(Loc.T("Dinamit"), source.Current.UnitRows[0].Text);
                Assert.AreEqual(Loc.F("bitişik · {0} dinamit", 2), source.Current.UnitRows[0].Detail);
                Assert.AreEqual(Loc.F("{0} · {1} hak", Loc.T("1 kare"), 2), source.Current.UnitRows[0].Value);
                Assert.AreEqual(Loc.T("Madenci"), source.Current.UnitCard.Person); Assert.IsNull(source.Current.UnitCard.Role);
                source.Select('S');
                Assert.AreEqual(Loc.F("düz hat, 1–4 · {0} bomba", 3), source.Current.UnitRows[0].Detail);
                Assert.AreEqual(Loc.F("{0} · {1} hak", "1–4", 3), source.Current.UnitRows[0].Value);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
