using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using K = Corrigible.Desk.Tests.FacilityPlayKit;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis ekipmanı oyunda (aşama 9; tasarım §2, §5, §6, §11.6): yedi ekipmanın her eylemi gerçek giriş yolundan verilir (uzman seçilir,
    /// R tuşu → ekipman kipi, tahtaya tık → <c>Baskin.DoAction</c>), kart satırı ve R fişi, hedef çerçevesi, geri alma görüntüsü, telsiz
    /// kaydının satırı ve tahtadaki parça doğrulanır, Z ile geri alınır ve yeniden verilir; aygıtlar makine evresinde canlanır (taret vuruşu, yem
    /// adımı, vinç çekişi) ve süresi bitince hurdaya döner; köpek dördüncü kartta, 4 tuşu ve kart tıkıyla seçilir, E ile havlar ve
    /// getirir (iki komutu var, Ek5-S196 a), düşünce karttan TAHTADAN ÇEKİLDİ olur ve tahtadan kalkar; kelepçelenen makine tahtada tıkla seçilir, E ile komut verir,
    /// süresi bitince serbest kalır, inceleme kartı planı niyetsiz geçirdiğini söyler (Ek5-D4: tahtada notu yok). Masa asset dengesiyle kurulur (asset değişmez). Ekipman, köpek, makineler ve ışınlamalar test kurulumudur (kayda girmez); eylemler gerçek yoldan.
    /// </summary>
    public sealed class FacilityGearPlayTests
    {
        [UnityTearDown] public IEnumerator Teardown()
        {
            yield return K.UnloadRaid();
            yield return BoardPlayKit.TearDown();
        }

        static LiveRaidDataSource Src => K.Live;
        /// <summary>
        /// Kadrodaki uzman (geri almadan sonra yeniden okunmalı: <c>Baskin.Undo</c> birim listesini yeniler). Kayıt 28: roller kalktı, kampanya
        /// kadrosu tek türdür (<see cref="Baskin.FieldType"/>); eski rol kimliği (tek, emp, ana) cep sırasıdır (<see cref="PlanningBoardData.FieldJobs"/>:
        /// 1. cep Levye, 2. cep EMP kiti, 3. cep Kanca). Eski türde (örnek tahta) türün kendisi.
        /// </summary>
        static Baskin.Unit U(string type) => Src.State.Units.First(u => u.Side == 'p' && IsRole(u, type));
        static bool IsRole(Baskin.Unit u, string type) =>
            u.Type == type || u.Type == Baskin.FieldType && Baskin.IsSpecialist(u) && u.Slot >= 0 && u.Slot == System.Array.IndexOf(PlanningBoardData.FieldJobs, type);
        /// <summary>Uzmana ekipman ve hak (test kurulumu, kayda girmez; <c>FacilityPlayKit.GearUp</c>'ın kayıt 28 kadrosunda da bulan karşılığı);
        /// bu tur eylemi yeniden açık.</summary>
        static Baskin.Unit GearUp(string type, string gear, int left)
        {
            var u = U(type);
            u.Gear = gear; u.GearLeft = left; u.Acted = false;
            Src.ClearHover();
            return u;
        }
        static Baskin.Unit ById(int id) => Src.State.Units.FirstOrDefault(u => u.Id == id);
        static string At(string what) => what + " · pafta " + Src.State.Room?.Index + " · tur " + Src.State.Turn + " · evre " + Src.State.Phase;

        static IEnumerator Ready()
        {
            yield return K.Settle(Src, "kurulum öncesi");
            K.Calm(Src); K.Floor(Src); K.Park(Src);
            Src.State.Ev = null;
            yield return K.Settle(Src, "kurulum");
        }

        /// <summary>Son eylemin kayda (TELSİZ) yazdığı satırlar; tıktan hemen sonra.</summary>
        static string[] lastLines;

        /// <summary>
        /// Ekipman eylemini oyuncunun yolundan verir: uzman harfle seçilir, R'ye eylem kurulana kadar basılır (kartın ekipman satırı kurulu
        /// ve R fişi onda, hedef çerçeveli), tahtadaki hedefe tıklanır; geri alma görüntüsü alındı, kip kapandı, telsiz kaydının satırı yazıldı.
        /// </summary>
        static IEnumerator Give(Baskin.Unit u, string kind, int x, int y)
        {
            yield return K.Settle(Src, kind + " öncesi");
            Src.ClearHover();
            Src.Select(K.Letter(u));
            Assert.AreEqual(K.Letter(u), Src.Selected, At("seçilemedi: " + u.Type));
            yield return K.ArmGearByKey(Src, kind);
            var vm = Src.Current;
            Assert.IsTrue(vm.GearArmed, At(kind + ": ekipman kipi açık"));
            Assert.AreEqual(1, vm.GearRows.Length, At(kind + ": kartta tek ekipman satırı"));
            Assert.IsTrue(vm.GearRows[0].Armed, At(kind + ": satır kurulu"));
            Assert.AreEqual(0, vm.GearKey, At(kind + ": R fişi ekipman satırında"));
            Assert.IsFalse(string.IsNullOrEmpty(vm.GearRows[0].Text), At(kind + ": satırda ekipmanın adı"));
            Assert.IsFalse(vm.ActionArmed, At(kind + ": hamle kipi kapalı (tek kip)"));
            CollectionAssert.Contains(vm.AbilityTargets, new Vector2Int(x, y), At(kind + ": hedef çerçeveli"));
            int hist = Src.State.Hist.Count, logged = Src.Current.Log.Length;
            K.ClickTile(x, y);
            Assert.AreEqual(hist + 1, Src.State.Hist.Count, At(kind + ": tahtaya tık eylemi vermedi"));
            Assert.IsFalse(Src.GearArmed, At(kind + ": başarılı eylem kipi kapatır"));
            lastLines = Src.Current.Log.Skip(logged).Select(l => l.Text).ToArray();
            CollectionAssert.IsNotEmpty(lastLines, At(kind + ": telsiz kaydında satırı"));
            yield return K.Settle(Src, kind);
        }

        static IEnumerator UndoByKey(string what)
        {
            yield return K.Settle(Src, what + " geri alma öncesi");
            int hist = Src.State.Hist.Count;
            Assert.Greater(hist, 0, At(what + ": geri alınacak eylem yok"));
            yield return BoardPlayKit.PressKey(Key.Z);
            Assert.AreEqual(hist - 1, Src.State.Hist.Count, At(what + ": Z geri almadı"));
            yield return K.Settle(Src, what + " geri alma");
        }

        /// <summary>EMRİ İLET (onay sorulursa bir kez daha) ve makine evresi biter; evrede oynayan efektler toplanır.</summary>
        static IEnumerator EndTurnCollect(List<Baskin.Fx> seen)
        {
            yield return K.Settle(Src, "tur öncesi");
            var board = K.Board;
            void On(Baskin.Fx f, int i, int n) => seen.Add(f);
            board.EffectPlaying += On;
            try
            {
                int turn = Src.State.Turn;
                Src.EndTurn();
                if (Src.Current.EndConfirm) Src.EndTurn();
                yield return BoardPlayKit.WaitFor(() => Src.State.Turn != turn || Src.State.Phase != "player" || Src.Current.Finished, 15, At("tur bitmedi"));
                yield return K.Settle(Src, "makine evresi", 15);
            }
            finally { board.EffectPlaying -= On; }
        }

        static RaidHudView Hud => (RaidHudView)typeof(RaidDataSource).GetField("hud", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(Src);
        static T Private<T>(object on, string field) => (T)on.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(on);
        /// <summary>Seçili kişi kartında yazan ad (Ek5-E5a); kart kapalıysa null.</summary>
        static string CardName { get { var card = Private<RaidPersonCardView>(Hud, "personCard"); return card.gameObject.activeInHierarchy ? Private<TMPro.TMP_Text>(card, "person").text : null; } }

        static bool Near(float yaw, float want) => Mathf.Abs(Mathf.DeltaAngle(yaw, want)) < 1f;

        [UnityTest]
        public IEnumerator Gear_AllSeven_GivenInPlay()
        {
            yield return K.OpenRaid();
            var board = K.Board;
            var given = new HashSet<string>();
            yield return Ready();
            var B = Src.State;

            // ---------- Örme seti: tel (1 hak), sonra kalas (2 hak); R döngüsü tel → kalas
            var t = GearUp("tek", FacilityGear.Wire, 3);
            K.Put(t, 3, 4); Src.ClearHover();
            yield return Give(t, Baskin.ActWire, 3, 3);
            Assert.AreEqual("tel", Baskin.CellAt(Src.State, 3, 3).O?.K, "tel kuruldu");
            CollectionAssert.Contains(lastLines, Loc.F("{0} tel ördü.", t.PersonName));
            Assert.IsNotNull(board.ObjectPiece(3, 3)?.transform.Find("Visual/Strand"), "tahtada tel örgü parçası");
            yield return UndoByKey("tel");
            Assert.IsNull(Baskin.CellAt(Src.State, 3, 3).O, "geri alınan tel");
            Assert.IsNull(board.ObjectPiece(3, 3), "tel parçası kalktı");
            Assert.IsFalse(board.RubbleAt(3, 3), "geri alınan telin yerine enkaz konmaz");
            t = U("tek");
            yield return Give(t, Baskin.ActWire, 3, 3);
            given.Add(Baskin.ActWire);
            t = U("tek"); t.Acted = false; Src.ClearHover();
            yield return Give(t, Baskin.ActPlank, 4, 4);
            Assert.AreEqual("kalas", Baskin.CellAt(Src.State, 4, 4).O?.K, "kalas kuruldu");
            Assert.IsNotNull(board.ObjectPiece(4, 4)?.transform.Find("Visual/GLB_kok/kalas"), "tahtada kalas parçası (Ek5-G2a: kural/kalas)");
            Assert.AreEqual(0, U("tek").GearLeft, "tel 1 + kalas 2 hak");
            yield return UndoByKey("kalas");
            yield return Give(U("tek"), Baskin.ActPlank, 4, 4);
            given.Add(Baskin.ActPlank);

            // ---------- Dinamit lokumu: EMP uzmanının yanındaki duvar kalıcı zemine döner
            var e = GearUp("emp", FacilityGear.Charge, 1);
            Baskin.CellAt(Src.State, 6, 2).T = "wall";
            K.Put(e, 6, 3); Src.ClearHover();
            yield return K.Settle(Src, "duvar");
            yield return Give(e, Baskin.ActCharge, 6, 2);
            Assert.AreEqual("floor", Baskin.CellAt(Src.State, 6, 2).T, "duvar yıkıldı");
            CollectionAssert.Contains(lastLines, Loc.F("{0} lokumla duvarı yıktı.", e.PersonName));
            yield return UndoByKey("lokum");
            Assert.AreEqual("wall", Baskin.CellAt(Src.State, 6, 2).T, "geri alınan lokum");
            yield return Give(U("emp"), Baskin.ActCharge, 6, 2);
            given.Add(Baskin.ActCharge);

            // ---------- Aygıtlar: Analist taret, yem ve vinç kurar (her biri bir hak; yetenek yerine)
            // Yer odadan okunur: kendisi ve üç komşusu boş zemin (kepenk, istasyon ve kasa Floor'dan sonra da durur)
            var centre = (from cy in Enumerable.Range(1, 3) from cx in Enumerable.Range(1, 5)
                          where new[] { (0, 0), (0, -1), (-1, 0), (1, 0) }.All(d => Open(cx + d.Item1, cy + d.Item2))
                          select new Baskin.Pt(cx, cy)).First();
            bool Open(int cx, int cy)
            {
                var c = Baskin.CellAt(Src.State, cx, cy);
                return c.T == "floor" && c.O == null && c.Vent == 0 && Baskin.UnitAt(Src.State, cx, cy) == null;
            }
            foreach (var (gear, kind, dx, dy, part) in new[]
            {
                (FacilityGear.Turret, Baskin.ActTurret, 0, -1, "Visual/Barrel"),
                (FacilityGear.Decoy, Baskin.ActDecoy, -1, 0, "Visual/GLB_kok/Govde"),
                (FacilityGear.Winch, Baskin.ActWinch, 1, 0, "Visual/Drum"),
            })
            {
                var a = GearUp("ana", gear, 1);
                int x = centre.X + dx, y = centre.Y + dy;
                K.Put(a, centre.X, centre.Y); Src.ClearHover();
                yield return Give(a, kind, x, y);
                var g = Src.State.Units.Last(v => Baskin.IsGadget(v));
                Assert.AreEqual((kind, x, y), (g.Type, g.X, g.Y), kind + " kuruldu");
                Assert.AreEqual((x, y), board.PieceTile(g.Id), kind + ": parça karesinde");
                Assert.IsNotNull(board.UnitPiece(g.Id).transform.Find(part), kind + ": kendi parçası (dron değil)");
                Assert.IsTrue(Near(board.UnitPiece(g.Id).transform.eulerAngles.y, RaidBoard3D.GadgetYaw(g.Dir)), kind + ": Dir'e bakar");
                CollectionAssert.Contains(lastLines, Loc.F("{0} {1} kurdu.", a.PersonName, DeskText.Lower(Baskin.UnitTypes[kind].Name, DeskLang.Tr)));
                yield return UndoByKey(kind);
                Assert.IsFalse(Src.State.Units.Any(v => Baskin.IsGadget(v) && v.X == x && v.Y == y), kind + ": geri alınan aygıt");
                Assert.IsNull(board.PieceTile(g.Id), kind + ": geri alınan aygıtın parçası yok");
                yield return Give(U("ana"), kind, x, y);
                given.Add(kind);
            }

            // ---------- Kumanda kelepçesi: Teknisyen'in yanındaki makine ele geçer, ekip yönüne döner
            var c = GearUp("tek", FacilityGear.Clamp, 1);
            K.Put(c, 5, 5);
            var m = K.Machine(Src.State, 6, 5);
            Src.ClearHover();
            yield return K.Settle(Src, "makine");
            float machineYaw = board.UnitPiece(m.Id).transform.eulerAngles.y;
            yield return Give(c, Baskin.ActClamp, 6, 5);
            Assert.IsTrue(Baskin.IsCaptive(ById(m.Id)), "makine tutsak");
            CollectionAssert.Contains(lastLines, Loc.F("{0} {1} makinesini ele geçirdi.", c.PersonName, DeskText.Lower(Baskin.UnitTypes[m.Type].Name, DeskLang.Tr)));
            // Ek5-C4: tutsağın ekip yönü makinelerin dinlenme yönünün (135) tersi; serbest makine niyetine, niyetsiz 135'e bakar
            Assert.IsTrue(Near(board.UnitPiece(m.Id).transform.eulerAngles.y, RaidBoard3D.CaptiveYaw), "tutsak ekip yönünde");
            yield return UndoByKey("kelepçe");
            Assert.IsFalse(Baskin.IsCaptive(ById(m.Id)), "geri alınan kelepçe");
            Assert.IsTrue(Near(board.UnitPiece(m.Id).transform.eulerAngles.y, machineYaw), "geri alınan tutsak kelepçeden önceki yönünde");
            Assert.IsFalse(Near(machineYaw, RaidBoard3D.CaptiveYaw), "ekip yönü makinenin yönünden ayrı");
            yield return Give(U("tek"), Baskin.ActClamp, 6, 5);
            given.Add(Baskin.ActClamp);

            CollectionAssert.AreEquivalent(Baskin.GearActionKinds, given, "yedi ekipman eyleminin hepsi oyunda verildi");
        }

        [UnityTest]
        public IEnumerator Devices_RunInMachinePhase_ThenScrap()
        {
            yield return K.OpenRaid();
            var board = K.Board;
            yield return Ready();
            var B = Src.State;
            // Taret doğuya (hattında makine), vinç güneye (hattında makine), yem doğuya; uzmanlar kurar
            var a = GearUp("ana", FacilityGear.Turret, 1);
            K.Put(a, 1, 1); Src.ClearHover();
            yield return Give(a, Baskin.ActTurret, 2, 1);
            var m1 = K.Machine(Src.State, 5, 1);
            var e = GearUp("emp", FacilityGear.Winch, 1);
            K.Put(e, 6, 3); Src.ClearHover();
            yield return Give(e, Baskin.ActWinch, 6, 4);
            var m2 = K.AddMachine(Src, "dron", 6, 7);
            var t = GearUp("tek", FacilityGear.Decoy, 1);
            K.Put(t, 2, 4); Src.ClearHover();
            yield return Give(t, Baskin.ActDecoy, 3, 4);
            var turret = Src.State.Units.First(v => v.Type == "taret");
            var winch = Src.State.Units.First(v => v.Type == "vinc");
            var decoy = Src.State.Units.First(v => v.Type == "yem");
            Src.ClearHover();
            yield return K.Settle(Src, "aygıtlar");
            Assert.AreEqual(2, board.DeviceLineCount, "taret ve vinç hattı çizili");
            Assert.Greater(board.DecoyPathSegments, 0, "yemin yolu çizili");
            int hp = m1.Hp;

            var seen = new List<Baskin.Fx>();
            yield return EndTurnCollect(seen);
            Assert.IsTrue(seen.Any(f => f.K == "turret-hit" && f.Unit == m1.Id), "taret vuruşu canlandı");
            Assert.Less(ById(m1.Id).Hp, hp, "makine hasar aldı");
            Assert.IsTrue(seen.Any(f => f.K == "decoy-step" && f.Unit == decoy.Id), "yem adımı canlandı");
            Assert.AreEqual((ById(decoy.Id).X, ById(decoy.Id).Y), board.PieceTile(decoy.Id), "yemin parçası yeni karesinde");
            Assert.IsTrue(seen.Any(f => f.K == "winch-pull" && f.Unit == m2.Id), "vinç çekişi canlandı");
            if (!ById(m2.Id).Dead) Assert.AreEqual((ById(m2.Id).X, ById(m2.Id).Y), board.PieceTile(m2.Id), "çekilen makinenin parçası durumdaki karesinde");
            Assert.AreEqual(2, ById(turret.Id).Turns, "aygıtın çalışması bir düştü");
            // Kurulum: makineler kalkar (ekip sonraki evrelerde düşmesin)
            K.Calm(Src);
            yield return K.Settle(Src, "makineler kalktı");

            // Üç evre sonra aygıtlar hurdaya döner (karede hurda nesnesi, parça yok)
            for (int i = 0; i < 2; i++) yield return EndTurnCollect(seen);
            Assert.IsTrue(seen.Any(f => (f.K == "scrap" || f.K == "device-break") && f.Unit == turret.Id), "taret durdu");
            Assert.IsTrue(ById(turret.Id).Dead, "taret tahtadan kalktı");
            Assert.IsNull(board.PieceTile(turret.Id), "taretin parçası yok");
            var tx = ById(turret.Id).X; var ty = ById(turret.Id).Y;
            if (Baskin.CellAt(Src.State, tx, ty).O?.K == "hurda")
                Assert.IsNotNull(board.ObjectPiece(tx, ty)?.transform.Find("Visual/GLB_kok/hurda"), "hurda parçası (Ek5-G2a: kural/hurda)");
            Assert.IsTrue(Src.State.Cells.Cast<Baskin.Cell>().Any(cell => cell.O?.K == "hurda"), "en az bir aygıt hurdaya döndü");
            Assert.AreEqual(0, board.DeviceLineCount, "hurdaya dönen aygıtların hattı yok");
        }

        [UnityTest]
        public IEnumerator Dog_Key4_Card_Commands_Withdraw()
        {
            yield return K.OpenRaid();
            var board = K.Board;
            yield return Ready();
            var B = Src.State;
            var owner = U("tek");
            var dog = K.AddDog(Src, owner.Slot, 3, 3);
            yield return K.Settle(Src, "köpek");
            Assert.AreEqual(4, Src.Current.Team.Length, "kadronun dördüncüsü: köpek");
            Assert.IsTrue(Src.Current.Team[3].Dog, "dördüncüsü köpek");
            Assert.IsNotNull(board.UnitPiece(dog.Id).transform.Find("Visual/GLB_kok/Govde"), "tahtada köpek parçası (figur/kopek)");

            // 4 tuşu ve tahtada köpeğe tık seçer; kart köpeğin, hamleleri satırlarında (Ek5-E5a: ekip kartları şeridi kalktı)
            yield return K.SelectDog(Src, dog.Id);
            Assert.AreEqual(Loc.T("Köpek"), CardName, "köpeğin kartı");
            CollectionAssert.IsSupersetOf(Src.Current.ActionRows.Select(r => r.Text), new[] { Loc.T("Havla") }, "köpeğin komutları kartta");
            Src.Select(K.Letter(owner));   // kayıt 28: kampanya kadrosunda seçim tuşu cep sırası ('1'), rol harfi 'T' değil
            Assert.AreEqual(0, Src.SelectedOther, "harf seçimi köpeği bırakır");
            Assert.AreNotEqual(Loc.T("Köpek"), CardName, "kart uzmana geçti");
            Src.ClearSelection();
            Assert.IsNull(CardName, "kimse seçili değilken kart yok");
            K.ClickTile(dog.X, dog.Y);
            yield return null;
            Assert.AreEqual(dog.Id, Src.SelectedOther, "tahtadaki tık köpeği seçer");
            Assert.AreEqual(Loc.T("Köpek"), CardName);

            // Havla: E + tık köpeğin karesine
            yield return K.ArmByKey(Src, Baskin.ActBark);
            int hist = Src.State.Hist.Count;
            K.ClickTile(dog.X, dog.Y);
            Assert.AreEqual(hist + 1, Src.State.Hist.Count, "havla verildi");
            Assert.IsTrue(ById(dog.Id).Bark, "köpek havladı");
            yield return K.Settle(Src, "havla");
            Assert.Greater(board.BarkTiles, 0, "havlama erimi boyalı");

            // Getir: yük köpeğin yanında (kurulum: komutun hakkı yeniden)
            ById(dog.Id).Acted = false;
            Src.State.CargoX = dog.X + 1; Src.State.CargoY = dog.Y;
            Src.ClearHover();
            yield return K.Settle(Src, "yük");
            yield return K.SelectDog(Src, dog.Id);
            yield return K.ArmByKey(Src, Baskin.ActFetch);
            hist = Src.State.Hist.Count;
            K.ClickTile(dog.X + 1, dog.Y);
            Assert.AreEqual(hist + 1, Src.State.Hist.Count, "getir verildi");
            Assert.AreEqual(dog.Id, Src.State.Carrier, "köpek yükü taşıyor");
            yield return K.Settle(Src, "getir");
            Assert.IsFalse(board.CargoShown, "yerdeki yük kalktı");

            // Köpek düşer (kurulum: canı 1, karesinde uyanma işareti) → tahtadan ve karttan çekilir
            Src.State.Carrier = 0; Src.State.CargoX = Src.State.CargoY = -1;
            var d = ById(dog.Id); d.Hp = 1;
            Src.State.Spawns.Add(new Baskin.Pt(d.X, d.Y));
            Src.ClearHover();
            var seen = new List<Baskin.Fx>();
            yield return EndTurnCollect(seen);
            Assert.IsTrue(seen.Any(f => f.K == "dog-down" && f.Unit == dog.Id), "köpek çekildi");
            Assert.IsNull(board.PieceTile(dog.Id), "köpek tahtadan kalktı");
            var card = Src.Current.Team.FirstOrDefault(x => x.Dog);
            Assert.IsNotNull(card, "köpeğin kartı");
            Assert.IsTrue(card.Down, "kart düşmüş");
            Assert.AreEqual(Loc.T("TAHTADAN ÇEKİLDİ"), card.DownText);
        }

        [UnityTest]
        public IEnumerator Captive_SelectedOnBoard_Command_Released()
        {
            yield return K.OpenRaid();
            var board = K.Board;
            yield return Ready();
            var c = GearUp("tek", FacilityGear.Clamp, 1);
            K.Put(c, 3, 3);
            var m = K.Machine(Src.State, 4, 3);
            m.Type = "dron"; m.Max = m.Hp = 2;
            Src.ClearHover();
            yield return Give(c, Baskin.ActClamp, 4, 3);
            Assert.IsTrue(Baskin.IsCaptive(ById(m.Id)));

            // Tutsak yakalandığı tur oynamaz: tur biter, sonra tahtada tıkla seçilir ve E ile komut verir
            yield return K.EndTurnConfirmed(Src);
            var cap = ById(m.Id);
            Assert.IsTrue(Baskin.IsCaptive(cap), "tutsak bir tur sonra da ekipte");
            var victim = K.AddMachine(Src, "dron", cap.X + 1, cap.Y);
            victim.Hp = 1;
            Src.ClearHover();
            yield return K.Settle(Src, "hedef");
            K.ClickTile(cap.X, cap.Y);
            Assert.AreEqual(cap.Id, Src.SelectedOther, "tutsak tahtada tıkla seçilir");
            Assert.AreEqual('\0', Src.Selected, "harf seçimi yok");
            yield return K.ArmByKey(Src, Baskin.ActCommand);
            Assert.IsTrue(Src.Current.ActionRows.Any(r => r.Armed), "tutsağın kartında komut satırı kurulu");
            int hist = Src.State.Hist.Count;
            K.ClickTile(victim.X, victim.Y);
            Assert.AreEqual(hist + 1, Src.State.Hist.Count, "komut verildi");
            yield return K.Settle(Src, "komut");
            Assert.IsTrue(ById(victim.Id).Dead, "tutsak dron hedefi vurdu");
            Assert.AreEqual((Loc.F("TUTSAK · {0}", 3), false), Src.MarksFor(Src.Current).Tags[cap.Id], "etiket: kalan üç tur");

            // İki tur daha: son tur (kırmızı); bir tur daha: serbest, makine yönüne döner, bu planı niyetsiz geçirir
            yield return K.EndTurnConfirmed(Src);
            yield return K.EndTurnConfirmed(Src);
            Assert.IsTrue(Baskin.IsCaptive(ById(m.Id)), "son turda hâlâ tutsak");
            Assert.AreEqual((Loc.T("SON TUR"), true), Src.MarksFor(Src.Current).Tags[m.Id], "etiket: son tur kırmızı");
            var seen = new List<Baskin.Fx>();
            yield return EndTurnCollect(seen);
            Assert.IsTrue(seen.Any(f => f.K == "release" && f.Unit == m.Id), "serbest kalma canlandı");
            var freed = ById(m.Id);
            Assert.IsFalse(Baskin.IsCaptive(freed), "makine yeniden YZ'nin");
            Assert.AreEqual('e', freed.Side);
            Assert.IsTrue(Near(board.UnitPiece(m.Id).transform.eulerAngles.y, RaidBoard3D.DefaultMachineYaw), "makine yönüne döndü (niyetsiz: 135, Ek5-C4)");
            Assert.IsFalse(Src.MarksFor(Src.Current).Notes.Any(n => n.key == freed.Y * 8 + freed.X), "niyetsiz makinenin tahtada notu yok");
            Src.Hover(new Vector2Int(freed.X, freed.Y));
            for (float until = Time.realtimeSinceStartup + 3; Src.Current.HoverCard == null && Time.realtimeSinceStartup < until;) yield return null;
            Assert.IsNotNull(Src.Current.HoverCard, "inceleme kartı açılmadı");
            CollectionAssert.Contains(Src.Current.HoverCard.Rows.Select(r => r.Text).ToList(), Loc.T("Bu planı niyetsiz geçiriyor"), "inceleme kartı söyler");
        }

        // ---------- Sedye (kazanım): baskın biterken gövdenin parçası (Ek5-Y7a, Ek5-S183 b) ----------

        /// <summary>
        /// Gerçek bitiş: kaçışta EMP uzmanı makine evresinde düşer ve bir tur yerde yatar (son nefes değil); öbür iki uzman kapıdan çıkar.
        /// Sedye'yle gövdenin parçası sonuç kartından önce, son nefesin canlandırmasıyla kapıya doğru kayar ve tahtadan kalkar; kart ve rapor
        /// bugünkü gibi (ÇIKARILDI, Body 2). Sedye'siz parça yerinde kalır (YERDE, Body 0). Makinenin yeri Core'un kopyasında seçilir.
        /// </summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator Stretcher_RaidEnds_BodyLeavesTheBoard_BeforeTheResult([Values(true, false)] bool perk)
        {
            yield return perk ? K.OpenRaid(FacilityGear.Stretcher) : K.OpenRaid();
            yield return K.Escape(Src);
            var B = Src.State; var board = K.Board; var emp = U("emp"); int id = emp.Id;
            Assert.AreEqual(perk, B.Moves.Stretcher, "kurulum: Sedye");

            // EMP uzmanını iki tur içinde düşüren, başkasına dokunmayan makine kurulumu
            int machine = 0; Baskin.Pt at = default, from = default;
            foreach (var p in from y in Enumerable.Range(1, 4) from x in Enumerable.Range(1, 4) select new Baskin.Pt(x, y))
            {
                if (!Free(B, p.X, p.Y)) continue;
                foreach (var m in B.Units.Where(u => u.Side == 'e').Select(u => u.Id).Take(6).ToList())
                {
                    foreach (var d in Baskin.Dirs)
                    {
                        if (!Free(B, p.X + d[0], p.Y + d[1])) continue;
                        var copy = B.Clone();
                        var e = copy.Units.First(u => u.Id == id);
                        e.X = p.X; e.Y = p.Y; e.Hp = 1; e.Armor = 0;
                        K.Machine(copy, p.X + d[0], p.Y + d[1], m);
                        for (int n = 0; n < 2 && !e.Dead && copy.Phase == "player"; n++) if (!Baskin.EndTurn(copy)) break;
                        if (copy.Phase != "player" || !Baskin.LyingBody(e) || copy.Units.Count(u => u.Side == 'p' && u.Dead) != 1) continue;
                        machine = m; at = p; from = new Baskin.Pt(p.X + d[0], p.Y + d[1]);
                        break;
                    }
                    if (machine != 0) break;
                }
                if (machine != 0) break;
            }
            Assert.AreNotEqual(0, machine, At("EMP uzmanını düşüren makine kurulumu bulunamadı"));
            K.Put(emp, at.X, at.Y); emp.Hp = 1; emp.Armor = 0;
            K.Machine(B, from.X, from.Y, machine);
            Src.ClearHover();
            yield return K.Settle(Src, "kurulum");
            for (int n = 0; n < 2 && !ById(id).Dead; n++) yield return K.EndTurnConfirmed(Src);
            Assert.IsTrue(Baskin.LyingBody(ById(id)), At("makine evresinde düştü, yatıyor"));
            Assert.AreEqual("player", Src.State.Phase, "baskın sürüyor");
            K.Calm(Src);
            Assert.AreEqual((at.X, at.Y), board.PieceTile(id), "baskın sürerken gövde karesinde yatar");

            yield return K.ToGate(Src, U("tek"));
            Assert.AreEqual((at.X, at.Y), board.PieceTile(id), "ilk çıkan gövdeyi kaldırmaz");
            var last = U("ana");
            var gate = K.FreeGate(Src.State, last).Value;
            K.Put(last, gate.X, gate.Y);
            Src.ClearHover();
            Src.Select(K.Letter(last));
            var piece = board.UnitPiece(id);
            Vector3 rest = piece.transform.position; float moved = 0;
            Src.EnterGate();
            // Sedyesiz son uzman yerde yatanı bırakıyor: bir kez sorulur (ilk saatler planı, aşama 2)
            Assert.AreEqual(!perk, Src.Current.LeaveConfirm, "yerde kalan onayı");
            if (!perk) Src.EnterGate();
            Assert.AreNotEqual("player", Src.State.Phase, "son uzman çıktı: baskın bitti");
            Assert.IsFalse(ById(id).Breath, "son nefes değil");
            for (float until = Time.realtimeSinceStartup + 10; !Src.Current.Finished && Time.realtimeSinceStartup < until;)
            {
                if (piece != null) moved = Mathf.Max(moved, (piece.transform.position - rest).magnitude);
                yield return null;
            }
            Assert.IsTrue(Src.Current.Finished, At("sonuç kartı gelmedi"));
            yield return BoardPlayKit.Frames(2);

            var card = Src.Current.Team.First(c => c.Letter == K.Letter(emp));
            var report = BoardPlayKit.Sim.S.Raid.Reports.Last();
            Assert.IsTrue(Src.Current.Success, "sonuç Sedye'ye bağlı değil");
            if (perk)
            {
                Assert.Greater(moved, .3f, "parça sonuç kartından önce kapıya doğru kaydı");
                Assert.IsNull(board.PieceTile(id), "gövdenin parçası tahtada değil");
                Assert.AreEqual(2, report.Team[emp.Slot].Body, "raporda çıkarıldı");
                Assert.AreEqual(Loc.T("ÇIKARILDI"), card.DownText);
            }
            else
            {
                Assert.Less(moved, .02f, "Sedye'siz gövde kıpırdamaz");
                Assert.AreEqual((at.X, at.Y), board.PieceTile(id), "Sedye'siz gövde yerinde yatar");
                Assert.AreEqual(0, report.Team[emp.Slot].Body, "raporda yerde kaldı");
                Assert.AreNotEqual(Loc.T("ÇIKARILDI"), card.DownText);
            }
        }

        /// <summary>Kapı karesi olmayan, birimsiz ve nesnesiz zemin.</summary>
        static bool Free(Baskin.BState b, int x, int y) => x >= 0 && y >= 0 && x < Baskin.N && y < Baskin.N && Baskin.CellAt(b, x, y).T == "floor"
            && Baskin.CellAt(b, x, y).O == null && Baskin.UnitAt(b, x, y) == null && !Baskin.IsGateTile(b, x, y);
    }
}
