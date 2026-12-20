using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>Baskın HUD'unun komut davranışı: geri alma, önizleme, iptal sırası, tur onayı, seçim kartı, geri çekilme.</summary>
    public class SadeRaidHudTests
    {
        GameObject owner;
        LiveRaidDataSource source;

        [SetUp]
        public void Setup()
        {
            owner = new GameObject("Baskın veri sınırı");
            owner.SetActive(false);
            source = owner.AddComponent<LiveRaidDataSource>();
            var so = new SerializedObject(source);
            so.FindProperty("theme").objectReferenceValue = SadeTheme.Active;
            so.ApplyModifiedPropertiesWithoutUndo();
            source.OpenForValidation(Baskin.Create(new RaidParams { Seed = 11, Compute = 3 }));
        }

        [TearDown]
        public void Cleanup() => Object.DestroyImmediate(owner);

        static Baskin.Unit Technician(Baskin.BState b) => b.Units.First(u => u.Type == "tek");

        /// <summary>Teknisyenin bitişiğine bir robot koyar (sabotaj hedefi) ve tahtayı yeniden açar; robotun karesini döner.</summary>
        Vector2Int RobotNextToTechnician()
        {
            var b = Baskin.Create(new RaidParams { Seed = 11, Compute = 3 });
            var tech = Technician(b);
            var robot = b.Units.First(u => u.Side == 'e' && !u.Dead);
            foreach (var d in Baskin.Dirs)
            {
                int x = tech.X + d[0], y = tech.Y + d[1];
                if (x < 0 || y < 0 || x >= Baskin.N || y >= Baskin.N) continue;
                var c = Baskin.CellAt(b, x, y);
                if (c.T != "floor" || c.O != null || b.Units.Any(u => !u.Dead && u.X == x && u.Y == y)) continue;
                robot.X = x; robot.Y = y;
                source.OpenForValidation(b);
                return new Vector2Int(x, y);
            }
            Assert.Fail("Teknisyenin yanında boş kare yok");
            return default;
        }

        /// <summary>Kareye gelinmiş ve gecikme dolmuş gibi üzerine gelme kartı (EditMode'da Update çalışmaz).</summary>
        RaidInspectorModel Card(Vector2Int tile)
        {
            source.Hover(tile);
            typeof(RaidDataSource).GetField("hoverVisible", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(source, true);
            typeof(RaidDataSource).GetMethod("Publish", BindingFlags.Instance | BindingFlags.NonPublic, null, System.Type.EmptyTypes, null)
                .Invoke(source, null);
            Assert.IsNotNull(source.Current.HoverCard);
            return source.Current.HoverCard;
        }

        /// <summary>Üstünde birim ve nesne olmayan, çıkış olmayan zemin kareleri (tahta sırasıyla).</summary>
        static Vector2Int[] EmptyFloor(Baskin.BState b) =>
            Enumerable.Range(0, Baskin.N * Baskin.N).Select(i => new Vector2Int(i % Baskin.N, i / Baskin.N))
                .Where(t => Baskin.CellAt(b, t.x, t.y).T == "floor" && Baskin.CellAt(b, t.x, t.y).O == null && Baskin.UnitAt(b, t.x, t.y) == null
                    && !b.Exits.Any(p => p.X == t.x && p.Y == t.y))
                .ToArray();

        /// <summary>
        /// Elektrikli kanalın kartı (BASKIN-MEKANLARI Katman 6): başlık “Elektrikli kanal”, kural satırı (üstünden yürünür, itilen ya da
        /// çekilen 1 hasar alır). Üstünde birim duran kanal birimin kartını gösterir.
        /// </summary>
        [Test]
        public void HoverCard_CableTileShowsTitleAndRule()
        {
            var tile = EmptyFloor(source.State)[0];
            source.State.Cells[tile.y, tile.x].T = "cable";
            var card = Card(tile);
            Assert.AreEqual(Loc.T("Elektrikli kanal"), card.Title);
            CollectionAssert.AreEqual(new[] { Loc.T("Üstünden yürünür; üstüne itilen ya da çekilen birim 1 hasar alır.") }, card.Rows.Select(r => r.Text).ToArray());
            Assert.IsFalse(card.Rows[0].Good, "hasar satırı kırmızı");

            var robot = source.State.Units.First(u => u.Side == 'e' && Baskin.OnBoard(u));
            source.State.Cells[robot.Y, robot.X].T = "cable";
            var onIt = Card(new Vector2Int(robot.X, robot.Y));
            Assert.AreNotEqual(Loc.T("Elektrikli kanal"), onIt.Title, "kanaldaki robotun kartı robotun");
            Assert.IsFalse(onIt.Rows.Any(r => r.Text == Loc.T("Üstünden yürünür; üstüne itilen ya da çekilen birim 1 hasar alır.")), "kanal kuralı robotun kartında yok");

            var floor = EmptyFloor(source.State)[0];
            Assert.AreEqual(FacilityRaidText.Cell(0, floor.x, floor.y), Card(floor).Title, "zemin karesinin başlığı karenin adı (Ek5-E6b)");
        }

        /// <summary>
        /// Şebeke faz değişimi (Japonya-Kore): kanal kartının kuralı yalnız canlı fazı söyler (Baskin.CableHurt: sönük kanal güvenli);
        /// olay satırı canlı/sönük durumunu verir.
        /// </summary>
        [Test]
        public void HoverCard_CableRuleInPhaseEventNamesOnlyTheLivePhase()
        {
            var b = Baskin.Create(new RaidParams { Seed = 11, Compute = 3 });
            var free = EmptyFloor(b);
            Vector2Int live = free[0], dead = free[1];
            b.Cells[live.y, live.x].T = "cable"; b.Cells[live.y, live.x].Phase = 1;
            b.Cells[dead.y, dead.x].T = "cable"; b.Cells[dead.y, dead.x].Phase = 2;
            b.Ev = new Baskin.EvState { Id = "faz" };
            source.OpenForValidation(b);
            Assert.AreEqual(1, b.Turn, "1. turda A fazı canlı");
            string rule = Loc.T("Yalnız canlı fazda üstüne itilen ya da çekilen birim 1 hasar alır.");
            string plain = Loc.T("Üstünden yürünür; üstüne itilen ya da çekilen birim 1 hasar alır.");

            var a = Card(live);
            Assert.AreEqual(Loc.T("Elektrikli kanal"), a.Title);
            var rows = a.Rows.Select(r => r.Text).ToArray();
            CollectionAssert.Contains(rows, Loc.T("Canlı kanal: evre sonunda 1 hasar"));
            CollectionAssert.Contains(rows, rule);
            CollectionAssert.DoesNotContain(rows, plain);

            rows = Card(dead).Rows.Select(r => r.Text).ToArray();
            CollectionAssert.Contains(rows, Loc.T("Sönük kanal: güvenli"));
            CollectionAssert.Contains(rows, rule);
            CollectionAssert.DoesNotContain(rows, plain);
        }

        /// <summary>Bölgenin baskını: boş zemin karelerinden bir duvar, bir kayar raf duvarı, bir kanal, bir gedik (Madenci'nin yıktığı
        /// duvarın yeri) ve bir sade zemin hazırlar. MapSeed ≠ 0 harekât baskını (bölgenin kiti), 0 örnek baskın. Örnek tahta MapSeed'den bağımsız <c>Layouts</c> verir.</summary>
        static Baskin.BState KitBoard(string region, uint mapSeed, out Vector2Int[] tiles)
        {
            var b = Baskin.Create(new RaidParams { Seed = 11, Compute = 3, Region = region, MapSeed = mapSeed });
            tiles = EmptyFloor(b).Take(5).ToArray();
            Assert.AreEqual(5, tiles.Length);
            Vector2Int wall = tiles[0], shelf = tiles[1], cable = tiles[2], breach = tiles[3];
            b.Cells[wall.y, wall.x].T = "wall";
            b.Cells[shelf.y, shelf.x].T = "wall"; b.Cells[shelf.y, shelf.x].Shelf = true;
            b.Cells[cable.y, cable.x].T = "cable";
            b.Rubble.Add(new Baskin.Pt(breach.x, breach.y));
            return b;
        }

        /// <summary>
        /// Bina kitinin adları veride (BASKIN-MEKANLARI Katman 6): duvar (kayar raf duvarı olayın adını korur: "Kayar arşiv rafı"), kanal, gedik.
        /// Üstüne gelme kartında yalnız kuralın adı (Ek 5, Ek5-E6a: gri alt satır kalktı); kurallar kartının lejantı kanalın adını alır.
        /// </summary>
        [Test]
        public void KitName_StaysInData_HoverCardNamesOnlyTheRule()
        {
            string Name(Vector2Int tile) => RaidKitText.Subtitle(source.State, tile.x, tile.y, source.KitId);
            // Varsayılan kit: bölge Batı Avrupa ama MapSeed 0 (örnek baskın gibi)
            source.OpenForValidation(KitBoard("weu", 0, out var t));
            Assert.AreEqual(RaidKitText.Default, source.KitId);
            Assert.IsNull(source.Current.CableName, "lejant bugünkü gibi");
            foreach (var tile in t) Assert.IsNull(Name(tile), "varsayılan kitte ad yok: " + tile);
            Assert.AreEqual(Loc.T("Duvar"), Card(t[0]).Title);

            // Doğu Avrupa harekât baskını: arşiv kiti
            source.OpenForValidation(KitBoard("eeu", 4242, out t));
            Assert.AreEqual("eeu", source.KitId);
            var names = new[] { (Loc.T("Duvar"), Loc.T("Arşiv rafı")), (Loc.T("Duvar"), Loc.T("Kayar arşiv rafı")), (Loc.T("Elektrikli kanal"), Loc.T("Döküm ızgaralı kanal")), (FacilityRaidText.Cell(0, t[3].x, t[3].y), Loc.T("Dağılmış dosyalar")), (FacilityRaidText.Cell(0, t[4].x, t[4].y), null) };
            for (int i = 0; i < t.Length; i++)
            {
                var card = Card(t[i]);
                Assert.AreEqual(names[i], (card.Title, Name(t[i])), "kural adı başlıkta, binadaki adı veride");
                Assert.IsFalse(names[i].Item2 != null && card.Rows.Any(r => r.Text.Contains(names[i].Item2)), "kartta bina adı yok: " + names[i].Item2);
            }
            Assert.AreEqual(Loc.T("Döküm ızgaralı kanal"), source.Current.CableName);
            var robot = source.State.Units.First(u => u.Side == 'e' && Baskin.OnBoard(u));
            source.State.Cells[robot.Y, robot.X].T = "cable";
            Assert.IsNull(Name(new Vector2Int(robot.X, robot.Y)), "kanaldaki robotun karesinde mekân adı yok");

            // Japonya-Kore: kanal "Bara kanalı"
            source.OpenForValidation(KitBoard("jk", 4242, out t));
            Assert.AreEqual(Loc.T("Bara kanalı"), Name(t[2]));
            Assert.AreEqual(Loc.T("Bara kanalı"), source.Current.CableName);

            // Editörün kitOverride'ı MapSeed 0'da da kiti zorlar (yalnız editörde)
            var so = new SerializedObject(source);
            so.FindProperty("kitOverride").stringValue = "sea";
            so.ApplyModifiedPropertiesWithoutUndo();
            source.OpenForValidation(KitBoard("weu", 0, out t));
            Assert.AreEqual("sea", source.KitId);
            Assert.AreEqual(Loc.T("Kum torbası barikatı"), Name(t[0]));
        }

        /// <summary>
        /// Kurallar kartının lejantı, canlı veriyle: bina kitinde "Elektrikli kanal · bara kanalı". On iki kitin hepsi TR ve EN'de tek satırda, kesilmeden
        /// sığar (Ek5-E12c: satır bütün eni kaplar, sarmaz); kit adlarının İngilizcesinde Türkçe harf yok.
        /// </summary>
        [Test]
        public void RulesLegend_ChannelRowNamesTheKitsChannelAndFits()
        {
            RaidPanelsRig.With(r =>
            {
                var names = new SerializedObject(r.Panels.Rules).FindProperty("names"); Assert.AreEqual(11, names.arraySize);
                var ch = (TMPro.TMP_Text)names.GetArrayElementAtIndex(6).objectReferenceValue;
                source.Panel("rules"); var vm = source.Current;
                vm.CableName = null; r.Panels.Render(vm); Assert.AreEqual(Loc.T("Elektrikli kanal"), ch.text, "varsayılan kitte yalnız kanal");
                float height = ((RectTransform)r.Panels.Rules.transform).sizeDelta.y;
                foreach (var lang in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(lang); r.Panels.Render(vm); if (lang == DeskLang.En) height = ((RectTransform)r.Panels.Rules.transform).sizeDelta.y;
                    foreach (var kit in RaidKitText.KitIds)
                    {
                        vm.CableName = RaidKitText.Cable(kit); r.Panels.Render(vm); ch.ForceMeshUpdate(true, true);
                        string at = lang + " " + kit + ": " + ch.GetParsedText();
                        Assert.AreEqual(RaidText.Get("legend.channel") + " · " + DeskText.Lower(vm.CableName, DeskFormat.Lang), ch.GetParsedText(), at);
                        if (lang == DeskLang.En)
                            foreach (var n in new[] { RaidKitText.Wall(kit), RaidKitText.Cable(kit), RaidKitText.Rubble(kit) })
                                Assert.IsFalse(n.Any("ğüşıöçĞÜŞİÖÇ".Contains), "İngilizcede Türkçe harf: " + n);
                        Assert.AreEqual(1, ch.textInfo.lineCount, at); Assert.IsFalse(ch.isTextTruncated, at);
                        Assert.Less(r.Point(ch.transform.position).x + ch.preferredWidth, 1904 - 18, at + ": kartın içinde");
                        Assert.AreEqual(height, ((RectTransform)r.Panels.Rules.transform).sizeDelta.y, .01f, at + ": kanalın adı kartı uzatmaz");
                    }
                    vm.CableName = null;
                }
            });
        }

        [Test]
        public void MoveUndo_RestoresPositionRightsAndDoesNotConsumeRandom()
        {
            source.Select('T');
            var tech = Technician(source.State);
            var before = (tech.X, tech.Y);
            int rng = source.State.Rs;
            var destination = source.Current.Moves.First();
            source.Move(destination);
            Assert.IsFalse(source.Current.Team[0].Move);
            Assert.IsTrue(source.Current.CanUndo);
            Assert.AreEqual(destination.x, Technician(source.State).X);
            source.Undo();
            Assert.AreEqual(before, (Technician(source.State).X, Technician(source.State).Y));
            Assert.IsTrue(source.Current.Team[0].Move);
            Assert.AreEqual(rng, source.State.Rs);
        }

        [Test]
        public void Preview_IsReadOnlyAndCancelUnwindsArmedThenSelectionThenPanel()
        {
            var robot = RobotNextToTechnician();
            source.Select('T');
            source.Arm();
            Assert.IsTrue(source.Current.AbilityArmed);
            var positions = source.State.Units.Select(u => (u.X, u.Y, u.Hp)).ToArray();
            source.Hover(robot);
            CollectionAssert.AreEqual(positions, source.State.Units.Select(u => (u.X, u.Y, u.Hp)).ToArray());
            source.Cancel();
            Assert.IsFalse(source.Current.AbilityArmed);
            Assert.IsNotNull(source.Current.UnitCard);
            source.Cancel();
            Assert.IsNull(source.Current.UnitCard);
            source.Panel("log");
            source.Cancel();
            Assert.IsNull(source.Current.OpenPanel);
            Assert.IsFalse(source.Current.Paused);
        }

        [Test]
        public void AbilityUndo_RestoresVictimAndActionRights()
        {
            var robot = RobotNextToTechnician();
            var before = source.State.Units.Select(u => (u.Id, u.Hp, u.X, u.Y)).ToArray();
            source.Select('T');
            source.Arm();
            source.Use(robot);
            Assert.IsFalse(source.Current.Team[0].Ability);
            Assert.IsTrue(source.Current.CanUndo);
            source.Undo();
            CollectionAssert.AreEqual(before, source.State.Units.Select(u => (u.Id, u.Hp, u.X, u.Y)).ToArray());
            Assert.IsTrue(source.Current.Team[0].Ability);
        }

        [Test]
        public void TurnRequiresConfirmationThenLocksAllCommands()
        {
            source.EndTurn();
            Assert.IsTrue(source.Current.EndConfirm);
            Assert.IsFalse(source.Current.Locked);
            source.Cancel();
            Assert.IsFalse(source.Current.EndConfirm);
            source.EndTurn(); source.EndTurn();
            Assert.IsTrue(source.Current.Locked);
            source.Select('T');
            Assert.IsNull(source.Current.UnitCard);
            source.Arm();
            Assert.IsFalse(source.Current.AbilityArmed);
            source.Speed(true);
            Assert.IsTrue(source.Current.FastMachines);
            source.Speed(false);
            Assert.IsFalse(source.Current.FastMachines);
        }

        [TestCase('T', 2, "bitişik kare")]
        [TestCase('E', 2, "menzil 2–5")]
        [TestCase('A', 2, "menzil 5")]
        public void Selection_UsesUnitSpecificRows(char unit, int count, string value)
        {
            source.Select(unit);
            var vm = source.Current;
            Assert.AreEqual(count, vm.UnitRows.Length);
            Assert.AreEqual(unit, vm.UnitCard.Letter);
            // Ek5-E5a: satırların kısa değeri ve hâli. Yürüyüş açık kip; yetenek kurulunca açık olan odur; kullanılan hak üstü çizili
            Assert.AreEqual(RaidCellText.Tiles(vm.UnitCard.MoveRange), vm.UnitRows[0].Value);
            Assert.AreEqual(value, vm.UnitRows[1].Value);
            Assert.AreEqual((true, false, false, false), (vm.UnitRows[0].Armed, vm.UnitRows[0].Used, vm.UnitRows[1].Armed, vm.UnitRows[1].Used));
            source.Arm(); vm = source.Current;
            Assert.AreEqual((false, false, true), (vm.UnitRows[0].Armed, vm.UnitRows[0].Used, vm.UnitRows[1].Armed));
            source.Cancel(); source.State.Units.First(u => Baskin.UnitTypes[u.Type].Short == unit.ToString()).Moved = true; source.Select(unit); vm = source.Current;
            Assert.AreEqual((false, true, true), (vm.UnitRows[0].Armed, vm.UnitRows[0].Used, vm.UnitRows[0].Spent), "yürüdü");
            Assert.AreEqual((false, false), (vm.UnitRows[1].Used, vm.UnitRows[1].Spent), "yetenek hakkı duruyor");
        }

        [Test]
        public void BadDestinationsCannotMoveOrDamageAndRetreatRequiresTwoRequests()
        {
            source.Select('T');
            source.Move(new Vector2Int(-1, -1));
            source.Arm();
            source.Use(new Vector2Int(99, 99));
            Assert.IsFalse(source.Current.CanUndo);
            source.Retreat();
            Assert.IsTrue(source.Current.RetreatArmed);
            source.Cancel();
            Assert.IsFalse(source.Current.RetreatArmed);
            source.Retreat(); source.Retreat();
            Assert.IsTrue(source.State.Retreated);
        }
    }
}
