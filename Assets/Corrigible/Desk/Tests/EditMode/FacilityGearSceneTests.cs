using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ekipman ve dördüncü birimin HUD'u RaidHud.prefab içeriğinde (aşama 9; tasarım §2.1, §3.1, §3.4, §11.4; Ek5-E5a): seçili kişi kartında
    /// ekipman satırı uzmanın satırlarından sonra, hamlelerden önce (R başlığı, tık ChooseGear; hamlelerin eşlemesi kayar), en kötü durumda
    /// (3 + 1 + 6 satır) iki dilde taşmaz ve TUR panelinin altına değmez; köpek ve tutsak aynı kartı alır, yazıları sığar; kart komut
    /// panelinin solunda kalır; R ve 4 tuşları tekil.
    /// </summary>
    public class FacilityGearSceneTests
    {
        const string HudPath = "Assets/Corrigible/Desk/Prefabs/Sade/Raid/RaidHud.prefab";

        sealed class Commands : IRaidCommands
        {
            public readonly List<string> Calls = new List<string>();
            public void SelectUnit(char letter) => Calls.Add("unit " + letter);
            public void ClearSelection() { }
            public void HoverTile(Vector2Int tile) { }
            public void ClearHover() { }
            public void MoveSelectedTo(Vector2Int tile) { }
            public void ArmAbility() { }
            public void UseAbilityOn(Vector2Int tile) { }
            public void Undo() { }
            public void EndTurn() { }
            public void CancelPending() { }
            public void SpeedUpMachines(bool on) { }
            public void RequestRetreat() { }
            public void ToggleLog() { }
            public void ToggleRules() { }
            public void ContinueToReport() { }
            public void ArmAction() { }
            public void ChooseAction(int index) => Calls.Add("action " + index);
            public void SelectUnitId(int id) => Calls.Add("id " + id);
            public void ArmGear() { }
            public void ChooseGear(int index) => Calls.Add("gear " + index);
        }

        static string Longest => CandidateData.Names.Concat(CandidateData.Founders).OrderByDescending(n => n.Length).First();

        static RaidTeamModel[] Team(bool dog)
        {
            var team = new[] { 'T', 'E', 'A' }.Select(l => new RaidTeamModel { Letter = l, Name = Loc.F("{0} · {1}", Longest, Loc.T("EMP UZMANI")), Person = Longest, Role = Loc.F("{0} · YEDEK", Loc.T("EMP UZMANI")), Hp = 3, Max = 3, Move = true, Ability = true, MoveRange = 3, Power = 1,
                Equipment = Loc.F("{0} · {1}", PlanningBoardData.EquipmentName("kit_emp"), Loc.F("{0} · {1} hak", PlanningBoardData.EquipmentName(FacilityGear.Wire), 2)) }).ToList();
            team[0].Selected = true;
            if (dog) team.Add(new RaidTeamModel { Letter = Loc.T("Ö")[0], UnitId = 99, Dog = true, Name = Loc.T("KÖPEK"), Hp = 3, Max = 3, MoveRange = 5,
                Equipment = Loc.F("Sahibi: {0} · +{1} köpek", Longest, 1), Person = Loc.T("Köpek"), Role = Loc.F("Sahibi: {0} · +{1} köpek", Longest, 1), Move = true, Ability = true });
            return team.ToArray();
        }

        static RaidViewModel Vm(RaidTeamModel[] team, RaidCardRow[] gears, int gearKey, RaidCardRow[] actions, int actionKey)
        {
            return new RaidViewModel
            {
                Turn = 2, Phase = "player", Trust = 11, TrustMax = 20, BlueprintWing = 1, BlueprintSheet = 2,
                Goal = Loc.T("Amaç: ekibi geçide götür, sonra GEÇ"),
                Targets = new[] { new RaidTargetModel { Name = "Çekirdek", Cell = "F4", Thumb = "thumb_cabinet_core", Hp = 4, Max = 4, Armor = true } },
                Team = team, UnitCard = team[0],
                UnitRows = new[]
                {
                    new RaidCardRow { Icon = "ic_boots_s", Text = Loc.T("Hareket"), Detail = Loc.F("{0} kare", 3), Value = Loc.F("{0} kare", 3) },
                    new RaidCardRow { Icon = "ic_bolt_s", Text = Loc.T("Sis bombası"), Detail = Loc.F("düz hat, 1–4 · {0} bomba", 2), Value = Loc.F("{0} · {1} hak", "1–4", 2) },
                    new RaidCardRow { Icon = "mk_armor_13", Text = Loc.T("Zırh plakası"), Detail = Loc.T("ilk hasarı karşılar"), Good = true },
                },
                Effects = new[] { Loc.T("Nişanlı ateşi keser"), Loc.T("bu tur") },
                GearRows = gears, GearKey = gearKey, ActionRows = actions, ActionKey = actionKey,
            };
        }

        /// <summary>Ekipman satırı: yem ve kalan hak.</summary>
        static RaidCardRow GearRow() => new RaidCardRow { Icon = "ic_bolt_s", Text = PlanningBoardData.EquipmentName(FacilityGear.Decoy),
            Detail = Loc.F("{0} · {1} hak", Loc.F("evre başına {0} kare · {1} tur", 2, 3), 1), Value = Loc.F("×{0}", 1) };

        static RaidCardRow[] Six(string drag) => new[]
        {
            new RaidCardRow { Icon = "ic_bolt_s", Text = Loc.T("Pusu"), Detail = Loc.F("yetenek yerine · hat {0} kare", 4) },
            new RaidCardRow { Icon = "ic_bolt_s", Text = Loc.T("Koşu darbesi"), Detail = Loc.F("yürüyüş + yetenek · {0}+ kare koş · {1} iter", 3, 2) },
            new RaidCardRow { Icon = "ic_boots_s", Text = Loc.F("Sürükle: {0}", drag), Detail = Loc.F("yürüyüş + yetenek · menzil {0}", 2) },
            new RaidCardRow { Icon = "ic_eye_s", Text = Loc.T("Fırlat"), Detail = Loc.F("{0} kare içinde alıcı yok", 3), Value = Loc.F("{0} kare", 3), Used = true },
            new RaidCardRow { Icon = "ic_eye_s", Text = Loc.T("Büyük sandığı aç"), Detail = Loc.F("yetenek yerine · {0} tutuyor", drag) },
            new RaidCardRow { Icon = "ic_boots_s", Text = Loc.T("Menfez"), Detail = Loc.T("yürüdü · yürüyüş ister"), Used = true, Spent = true },
        };


        static void WithHud(System.Action<GameObject, RaidHudView> body)
        {
            var root = PrefabUtility.LoadPrefabContents(HudPath);
            var lang = DeskLoc.Instance.Lang;
            try
            {
                if (root.GetComponentInParent<Canvas>() == null) root.AddComponent<Canvas>();
                body(root, root.GetComponentInChildren<RaidHudView>(true));
            }
            finally { DeskLoc.Instance.SetLanguage(lang); PrefabUtility.UnloadPrefabContents(root); }
        }

        [Test]
        public void Card_GearRow_AfterTheUnitRows_RKey_ClickChoosesGear()
        {
            WithHud((root, hud) =>
            {
                var card = PersonCardProbe.Card(hud);
                var commands = new Commands();
                card.Bind(commands);
                var actions = Six("Bernard").Take(2).ToArray();
                hud.Render(Vm(Team(false), new[] { GearRow() }, 0, actions, 1));
                var rows = PersonCardProbe.Rows(card);
                Assert.AreEqual(6, rows.Count, "üç uzman satırı, ekipman, iki hamle");
                CollectionAssert.AreEqual(new[] { GearRow().Text, actions[0].Text, actions[1].Text }, rows.Skip(3).Select(r => r.Name), "ekipman satırı plakadan sonra ilk");
                // Kayıt 28 (21 Aralık 2026): baskında tuş göstergesi yok (RaidKeyCaps); satırlarda Q, R, E başlığı çıkmaz, tuşlar çalışır
                Assert.IsTrue(rows.All(r => r.Key == null), "tuş başlığı yok");
                Assert.AreEqual(Loc.F("×{0}", 1), rows[3].Value, "kalan hak");
                foreach (var r in rows.Skip(3)) r.Click();
                CollectionAssert.AreEqual(new[] { "gear 0", "action 0", "action 1" }, commands.Calls);
                // Ekipmansız: hamleler uzmanın satırlarından hemen sonra
                commands.Calls.Clear();
                hud.Render(Vm(Team(false), System.Array.Empty<RaidCardRow>(), -1, actions, 0));
                rows = PersonCardProbe.Rows(card);
                Assert.AreEqual(5, rows.Count);
                Assert.IsNull(rows[3].Key, "kayıt 28: tuş başlığı yok");
                foreach (var r in rows.Skip(3)) r.Click();
                CollectionAssert.AreEqual(new[] { "action 0", "action 1" }, commands.Calls);
                // Kullanılamaz ekipman satırı tıklanmaz, R başlığı yok
                var used = GearRow(); used.Used = true;
                hud.Render(Vm(Team(false), new[] { used }, -1, actions, 0));
                rows = PersonCardProbe.Rows(card);
                Assert.IsFalse(rows[3].Clickable);
                Assert.IsNull(rows[3].Key);
            });
        }

        /// <summary>
        /// En kötü kart (3 satır + ekipman + 6 hamle = <see cref="Bridge.RaidDataSource.MaxCardRows"/>; en uzun kişi adı) iki dilde 380 px'e sığar;
        /// 1080 başvuru yüksekliğinde kartın tepesi TUR panelinin altından aşağıda.
        /// </summary>
        [Test]
        public void Card_GearRow_WorstCase_FitsBothLanguages()
        {
            WithHud((root, hud) =>
            {
                var card = PersonCardProbe.Card(hud); var rect = (RectTransform)card.transform;
                var status = (RectTransform)root.transform.Find("Turn panel");
                Assert.IsNotNull(status, "TUR paneli");
                var report = new List<string>();
                foreach (var l in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(l);
                    hud.Render(Vm(Team(false), new[] { GearRow() }, 0, Six(Longest), 0));
                    Assert.AreEqual(Bridge.RaidDataSource.MaxCardRows, PersonCardProbe.Rows(card).Count);
                    report.AddRange(PersonCardProbe.AssertFits(card, l.ToString()));
                    float top = rect.anchoredPosition.y + rect.rect.height, below = 1080 + status.anchoredPosition.y - status.pivot.y * status.rect.height;
                    report.Add(l + ": kartın tepesi " + top.ToString("0") + ", TUR panelinin altı " + below.ToString("0"));
                    Assert.Less(top, below, string.Join("\n", report));
                    // Ekipmanın iki eylemi varken satır kurulu eylemin adını yazar: en uzunları da sığar
                    foreach (var kind in Baskin.GearActionKinds)
                    {
                        var armed = GearRow(); armed.Armed = true; armed.Label = FacilityGearText.Name(kind);
                        hud.Render(Vm(Team(false), new[] { armed }, 0, Six(Longest), 0));
                        Assert.AreEqual(armed.Label, PersonCardProbe.Rows(card)[3].Name);
                        PersonCardProbe.AssertFits(card, l + " " + kind);
                    }
                }
                TestContext.WriteLine(string.Join("\n", report));
            });
        }

        /// <summary>Köpeğin ve tutsağın kartı: yazılar iki dilde sığar; sıra tuşu yok (köpeği 4 tuşu seçer); köpekte HAR ve GÜÇ, tutsakta GÜÇ yok.
        /// Uzman, köpekli kadroda da kendi kartını alır; kayıt 28: sıra tuşu (1–3) kimsede gösterilmez. Kart komut panelinin solunda kalır.</summary>
        [Test]
        public void Card_DogAndCaptive_FitBothLanguages()
        {
            WithHud((root, hud) =>
            {
                var card = PersonCardProbe.Card(hud); var rect = (RectTransform)card.transform; var command = (RectTransform)root.transform.Find("Corners/Command");
                var order = PersonCardProbe.Get<SteelPartGraphic>(card, "orderKey").gameObject; var move = PersonCardProbe.Get<TMP_Text>(card, "move"); var power = PersonCardProbe.Get<TMP_Text>(card, "power");
                var report = new List<string>();
                foreach (var l in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(l);
                    var team = Team(true); var vm = Vm(team, System.Array.Empty<RaidCardRow>(), -1, Six(Longest).Take(2).ToArray(), 0);
                    foreach (var person in team)
                    {
                        vm.UnitCard = person; hud.Render(vm);
                        report.AddRange(PersonCardProbe.AssertFits(card, l + " " + person.Letter));
                        // Kayıt 28 (21 Aralık 2026): baskında tuş göstergesi yok; sıra tuşu kimsede görünmez (1–3 yine seçer)
                        Assert.IsFalse(order.activeSelf, "sıra tuşu " + person.Letter); Assert.AreEqual(!person.Dog, move.gameObject.activeSelf); Assert.AreEqual(!person.Dog, power.gameObject.activeSelf);
                    }
                    foreach (var type in Baskin.UnitTypes.Where(u => u.Value.Side == 'e' && u.Value.Short != null))
                    {
                        vm.UnitCard = new RaidTeamModel { Letter = 'M', UnitId = 7, Person = type.Value.Name, Role = Loc.F("TUTSAK · {0} TUR", 2), Hp = 1, Max = 2, MoveRange = 3 }; hud.Render(vm);
                        report.AddRange(PersonCardProbe.AssertFits(card, l + " tutsak"));
                        Assert.IsFalse(order.activeSelf || power.gameObject.activeSelf); Assert.IsTrue(move.gameObject.activeSelf);
                    }
                    Assert.Less(rect.anchoredPosition.x + rect.rect.width, 1920 + command.anchoredPosition.x - command.pivot.x * command.rect.width, "komut paneli");
                }
                TestContext.WriteLine(string.Join("\n", report));
            });
        }

        [Test]
        public void KeyMap_RGear_Digit4_Free()
        {
            var keys = RaidHudView.LetterKeys;
            CollectionAssert.AllItemsAreUnique(keys.Select(k => k.key).ToArray());
            CollectionAssert.AllItemsAreUnique(keys.Select(k => k.id).ToArray());
            Assert.AreEqual("gear", keys.Single(k => k.key == Key.R).id);
            Assert.AreEqual("action", keys.Single(k => k.key == Key.E).id);
            CollectionAssert.AreEqual(new[] { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 }, RaidHudView.DigitKeys);
            // SIRA'nın tuşu Alt (Ek5-E4): iki yandaki de, öbür tuşların hiçbiri değil
            CollectionAssert.AreEqual(new[] { Key.LeftAlt, Key.RightAlt }, RaidHudView.OrderKeys);
            var taken = RaidHudView.DigitKeys.Concat(new[] { Key.Enter, Key.Escape, Key.F1, Key.Space, Key.Slash }).ToArray();
            CollectionAssert.IsEmpty(RaidHudView.OrderKeys.Intersect(taken).ToArray());
            // Tab sıradaki kişi (Ek5-E5b), yalnız tek başına: Alt/Cmd + Tab pencere, Shift + Tab Steam katmanı, metin alanında alan değiştirir
            Assert.AreEqual(Key.Tab, RaidHudView.NextPersonKey); CollectionAssert.DoesNotContain(taken.Concat(RaidHudView.OrderKeys).ToArray(), RaidHudView.NextPersonKey); taken = taken.Append(RaidHudView.NextPersonKey).ToArray();
            Assert.IsTrue(RaidHudView.SwitchesPerson(true, false, false)); Assert.IsFalse(RaidHudView.SwitchesPerson(false, false, false)); Assert.IsFalse(RaidHudView.SwitchesPerson(true, true, false), "Alt + Tab"); Assert.IsFalse(RaidHudView.SwitchesPerson(true, false, true), "metin alanı");
            taken = taken.Concat(RaidHudView.OrderKeys).ToArray();
            CollectionAssert.IsEmpty(keys.Select(k => k.key).Intersect(taken).ToArray());
        }
            /// <summary>
        /// Tahtanın ekipman çizimi (aşama 9; tasarım §5.1–5.2, §11.4): aygıt ve köpek kendi parçasıyla (dron değil), aygıt Dir'e bakar
        /// ve yön her eşitlemede yazılır; tutsak ekip yönüne döner, etiketi son turda kırmızı; taret ve vinç hattı, yem yolu, havlama
        /// erimi; niyetsiz makinenin notu yok (Ek5-D4); engel kendi parçası, kırılınca yerine enkaz konmaz; kepenk, kalkık kepenk, sandık nişi (kapalı/açık)
        /// ve tutuş krikosu süsleri yalnız tesis odasında; düşen köpek ve kırık aygıt çizilmez; havlama önizlemesi erimi boyar. Eski tek
        /// tahtada hiçbiri.
        /// </summary>
        [Test]
        public void Board_GearMarksAndDecor()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                var sim = FacilityDeskKit.New();
                FacilityDeskKit.StartFirst(sim);
                live.OpenFacilityForValidation(sim);
                var B = live.State;
                FacilityDeskKit.Calm(B); FacilityMovesTestKit.Floor(B); FacilityMovesTestKit.Park(B);
                B.Ev = null;
                foreach (var (x, y) in new[] { (2, 1), (4, 1), (6, 3) }) Assert.AreEqual(0, Baskin.CellAt(B, x, y).Door, "süs karesi kapı değil");
                var T = FacilityMovesTestKit.Team(B, "tek");
                var tur = FacilityGearTestKit.AddGadget(B, "taret", 1, 3, 1, 3, T.Slot);
                var m1 = FacilityGearTestKit.AddMachine(B, "dron", 3, 3);
                var win = FacilityGearTestKit.AddGadget(B, "vinc", 1, 4, 1, 3, T.Slot);
                var m2 = FacilityGearTestKit.AddMachine(B, "dron", 3, 4);
                var dec = FacilityGearTestKit.AddGadget(B, "yem", 2, 6, 1, 3, T.Slot);
                var dog = FacilityGearTestKit.AddDog(B, T.Slot, 5, 2);
                dog.Bark = true;
                var cap = FacilityGearTestKit.Captive(B, FacilityGearTestKit.AddMachine(B, "bakim", 6, 1), T.Slot, 0);
                // Planı atlanan makine (Core: bırakılan tutsak ve kilitli makine planda Intent'siz kalır, Idle silinir)
                var idle = FacilityGearTestKit.AddMachine(B, "dron", 6, 5);
                Baskin.CellAt(B, 4, 6).O = new Baskin.Obj { K = "kalas", Hp = 3, Max = 3 };
                Baskin.CellAt(B, 5, 6).O = new Baskin.Obj { K = "tel", Hp = 1, Max = 1 };
                var shut = Baskin.CellAt(B, 2, 1); shut.T = "wall"; shut.Shutter = true;
                var up = Baskin.CellAt(B, 4, 1); up.T = "floor"; up.Shutter = true;
                var niche = Baskin.CellAt(B, 6, 3); niche.T = "wall"; niche.Crate = true;
                FacilityMovesTestKit.Put(T, 2, 2);
                B.HoldId = T.Id; B.HoldX = 2; B.HoldY = 1;
                FacilityMovesTestKit.Republish(live);

                // Parçalar: kendi modelleri, aygıtın yönü
                Assert.IsNotNull(board.UnitPiece(tur.Id).transform.Find("Visual/Barrel"), "taret kendi parçası (dron değil)");
                Assert.IsNotNull(board.UnitPiece(dog.Id).transform.Find("Visual/GLB_kok/kopek"), "köpek kendi parçası (Ek 4 · E5 B4: ortak/kopek)");
                Assert.IsNotNull(board.UnitPiece(win.Id).transform.Find("Visual/Drum"), "vinç kendi parçası");
                Assert.IsNotNull(board.UnitPiece(dec.Id).transform.Find("Visual/KeyWing"), "yem kendi parçası");
                Assert.AreEqual(0, Mathf.DeltaAngle(board.UnitPiece(tur.Id).transform.eulerAngles.y, RaidBoard3D.GadgetYaw(1)), 0.5f, "taret doğuya");
                tur.Dir = 2;
                FacilityMovesTestKit.Republish(live);
                Assert.AreEqual(0, Mathf.DeltaAngle(board.UnitPiece(tur.Id).transform.eulerAngles.y, RaidBoard3D.GadgetYaw(2)), 0.5f, "yön her eşitlemede");
                tur.Dir = 1;
                // Ek5-C4: makineler niyete döner, dinlenme yönü 135; tutsağın ekip yönü onun tersi (eskiden 45, makinelerin −135'inin tersi)
                Assert.AreEqual(0, Mathf.DeltaAngle(board.UnitPiece(cap.Id).transform.eulerAngles.y, RaidBoard3D.CaptiveYaw), 0.5f, "tutsak ekip yönünde");
                Assert.AreEqual(0, Mathf.DeltaAngle(board.UnitPiece(idle.Id).transform.eulerAngles.y, RaidBoard3D.DefaultMachineYaw), 0.5f, "niyetsiz makine dinlenme yönünde");
                Assert.IsNotNull(board.ObjectPiece(4, 6).transform.Find("Visual/GLB_kok/kalas"), "kalas kendi parçası (Ek5-G2a: kural/kalas)");
                Assert.IsNotNull(board.ObjectPiece(5, 6).transform.Find("Visual/Strand"), "tel kendi parçası");

                // İşaretler ve etiketler
                FacilityMovesTestKit.Republish(live);
                var marks = live.MarksFor(live.Current);
                Assert.AreEqual(2, marks.Devices.Count, "taret ve vinç hattı");
                Assert.IsTrue(marks.Devices.Any(d => d.kind == "taret" && d.hit == 3 * 8 + 3), "taret hattı makinede");
                Assert.IsTrue(marks.Devices.Any(d => d.kind == "vinc" && d.hit == 4 * 8 + 3), "vinç hattı makinede");
                Assert.AreEqual(2, board.DeviceLineCount, "iki hat çizili");
                Assert.AreEqual(1, marks.DecoyPaths.Count, "yemin yolu");
                Assert.AreEqual(6 * 8 + 2, marks.DecoyPaths[0][0]);
                CollectionAssert.AreEqual(new[] { 6 * 8 + 2, 6 * 8 + 3 }, marks.DecoyPaths[0], "yem kalasta durur");
                Assert.AreEqual(marks.DecoyPaths[0].Length - 1, board.DecoyPathSegments);
                int r = B.Moves.BarkRange;
                int bark = Enumerable.Range(0, 64).Count(k => System.Math.Abs(k % 8 - dog.X) + System.Math.Abs(k / 8 - dog.Y) <= r);
                Assert.AreEqual(bark, marks.Bark.Count, "havlama erimi");
                Assert.AreEqual(bark, board.BarkTiles, "erim boyalı");
                Assert.AreEqual((Loc.T("SON TUR"), true), marks.Tags[cap.Id], "tutsağın son turu kırmızı");
                Assert.AreEqual(Loc.T("KÖPEK"), marks.Tags[dog.Id].text);
                Assert.AreEqual(Loc.F("{0} TUR", 3), marks.Tags[tur.Id].text);
                Assert.IsFalse(marks.Tags.ContainsKey(T.Id), "uzmanın etiketinde kişinin adı");
                Assert.IsFalse(marks.Notes.Any(n => n.key == 5 * 8 + 6), "niyetsiz makinenin notu yok (inceleme kartında)");
                Assert.IsFalse(marks.Spent.Contains(tur.Id), "aygıt harcanmış boyanmaz");

                // Süsler
                Assert.AreEqual("shutter", board.DecorAt(2, 1));
                Assert.AreEqual("shutterOpen", board.DecorAt(4, 1));
                Assert.AreEqual("crateNiche", board.DecorAt(6, 3));
                Assert.IsTrue(board.HoldJackShown, "tutuş krikosu");
                B.CrateOpen = true; B.HoldId = 0;
                FacilityMovesTestKit.Republish(live);
                Assert.AreEqual("crateNicheOpen", board.DecorAt(6, 3), "açılan niş");
                Assert.IsFalse(board.HoldJackShown, "tutuş bitti");

                // Havlama önizlemesi: erim boyanır
                dog.Bark = false;
                live.SelectId(dog.Id);
                live.ArmAction();
                Assert.AreEqual(Baskin.ActBark, live.ActionKind, "köpeğin ilk komutu havla");
                live.Hover(new Vector2Int(dog.X, dog.Y));
                FacilityMovesTestKit.Republish(live);
                Assert.AreEqual(bark, board.PreviewAreaTiles, "önizlemenin erimi");
                live.Cancel();
                FacilityMovesTestKit.Republish(live);
                Assert.AreEqual(0, board.PreviewAreaTiles, "Esc önizlemeyi siler");

                // Kırılan engel enkaz bırakmaz; düşen köpek ve kırık aygıt çizilmez
                Baskin.CellAt(B, 4, 6).O = null;
                dog.Dead = true; dog.Hp = 0;
                tur.Dead = true; tur.Hp = 0;
                FacilityMovesTestKit.Republish(live);
                Assert.IsNull(board.ObjectPiece(4, 6), "kalas kalktı");
                Assert.IsFalse(board.RubbleAt(4, 6), "yerine enkaz konmaz");
                Assert.IsNull(board.UnitPiece(dog.Id), "düşen köpek tahtadan kalkar");
                Assert.IsNull(board.UnitPiece(tur.Id), "kırık aygıt tahtadan kalkar");
                Assert.AreEqual(1, board.DeviceLineCount, "kırık taretin hattı yok");

                // Eski tek tahta: hiçbiri
                var p = new RaidParams
                {
                    Seed = 731, Region = "cn", Compute = 5, IsCore = true, Tier = 3, RaidNumber = 3,
                    Traits = new List<string> { GameData.Region("cn").Trait, "kopya" }, Signature = GameData.Region("cn").Enemy,
                };
                live.OpenForValidation(Baskin.Create(p));
                var old = live.MarksFor(live.Current);
                CollectionAssert.IsEmpty(old.Devices); CollectionAssert.IsEmpty(old.DecoyPaths); CollectionAssert.IsEmpty(old.Bark); CollectionAssert.IsEmpty(old.Tags);
                Assert.AreEqual(0, board.DeviceLineCount);
                Assert.AreEqual(0, board.DecoyPathSegments);
                Assert.AreEqual(0, board.BarkTiles);
                Assert.IsFalse(board.HoldJackShown);
                for (int k = 0; k < 64; k++) Assert.IsNull(board.DecorAt(k % 8, k / 8), "eski tahtada süs yok");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
