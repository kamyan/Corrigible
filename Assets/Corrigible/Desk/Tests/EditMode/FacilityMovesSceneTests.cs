using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis hamlelerinin HUD'u Baskin sahnesinde (aşama 7; belge §11.5; Ek5-E5a): seçili kişi kartında hamle satırları uzmanın satırlarından
    /// sonra gelir, tıklanınca o hamleyi kurar, E başlığı yalnız E'nin satırında; en kötü durumda iki dilde taşmaz ve TUR panelinin altına
    /// değmez; harf tuşları tekil. Boş sahne açıkken koşar (Baskin.unity eklemeli açılır).
    /// </summary>
    public class FacilityMovesSceneTests
    {
        sealed class Commands : IRaidCommands
        {
            public readonly List<int> Chosen = new List<int>();
            public int Armed;
            public void SelectUnit(char letter) { }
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
            public void ArmAction() => Armed++;
            public void ChooseAction(int index) => Chosen.Add(index);
        }

        static RaidViewModel Vm(RaidCardRow[] actions, int key)
        {
            var team = new[] { 'T', 'E', 'A' }.Select(l => new RaidTeamModel { Letter = l, Name = l.ToString(), Hp = 3, Max = 3, Move = true, Ability = true, MoveRange = 3, Power = 1 }).ToArray();
            team[0].Selected = true;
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
                ActionRows = actions, ActionKey = key,
            };
        }

        static RaidCardRow[] Six(string drag) => new[]
        {
            new RaidCardRow { Icon = "ic_bolt_s", Text = Loc.T("Pusu"), Detail = Loc.T("adım harcamaz · tetiklenirse sonraki tur kit yok") },
            new RaidCardRow { Icon = "ic_bolt_s", Text = Loc.T("Koşu darbesi"), Detail = Loc.F("yürüyüş + yetenek · {0}+ kare koş · {1} iter", 3, 2) },
            new RaidCardRow { Icon = "ic_boots_s", Text = Loc.F("Taşı: {0}", drag), Detail = Loc.F("yetenek yerine · yürüyüş {0} kareye iner", 2) },
            new RaidCardRow { Icon = "ic_eye_s", Text = Loc.T("Fırlat"), Detail = Loc.F("{0} kare içinde alıcı yok", 3), Value = Loc.F("{0} kare", 3), Used = true },
            new RaidCardRow { Icon = "ic_eye_s", Text = Loc.T("Kepengi kaldır"), Detail = Loc.F("yetenek yerine · {0} tutuyor", drag) },
            new RaidCardRow { Icon = "ic_boots_s", Text = Loc.T("Menfez"), Detail = Loc.T("yürüdü · yürüyüş ister"), Used = true, Spent = true },
        };


        static void WithCard(System.Action<RaidHudView, RaidPersonCardView> body)
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            var lang = DeskLoc.Instance.Lang;
            try
            {
                var hud = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidHudView>(true)).Single();
                body(hud, PersonCardProbe.Card(hud));
            }
            finally { DeskLoc.Instance.SetLanguage(lang); EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void Card_ActionRows_FollowTheUnitRows_BoundAndKeyed()
        {
            WithCard((hud, card) =>
            {
                var commands = new Commands();
                card.Bind(commands);
                // Hamlesiz: yalnız uzmanın satırları
                hud.Render(Vm(System.Array.Empty<RaidCardRow>(), -1));
                Assert.AreEqual(3, PersonCardProbe.Rows(card).Count);

                var rows = Six("Bernard");
                hud.Render(Vm(rows, 2));
                var shown = PersonCardProbe.Rows(card);
                Assert.AreEqual(9, shown.Count, "üç uzman satırı, sonra altı hamle");
                // Kayıt 28 (21 Aralık 2026): baskında tuş göstergesi yok (RaidKeyCaps); satırlarda Q/E başlığı çıkmaz, tuşlar çalışır
                Assert.IsTrue(shown.All(r => r.Key == null), "tuş başlığı yok");
                for (int i = 0; i < 6; i++)
                {
                    var row = shown[3 + i];
                    Assert.AreEqual(rows[i].Text, row.Name);
                    // Ek5-E5a: kartta açıklama yok, kısa değer var (PROMPT_rev6_ek5.md §3.7)
                    Assert.AreEqual(rows[i].Spent ? null : rows[i].Value, row.Value, row.Name);
                    Assert.IsNull(row.Key, "kayıt 28: tuş başlığı yok: " + i);
                    Assert.AreEqual(!rows[i].Used, row.Clickable, "kullanılamaz satır tıklanmaz: " + i);
                    row.Click();
                }
                CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5 }, commands.Chosen, "satıra tık o hamleyi seçer");

                // Daha az satır: fazlası kapanır
                hud.Render(Vm(rows.Take(2).ToArray(), 0));
                Assert.AreEqual(5, PersonCardProbe.Rows(card).Count);
                hud.Render(Vm(System.Array.Empty<RaidCardRow>(), -1));
                Assert.AreEqual(3, PersonCardProbe.Rows(card).Count);

                // Kart kodunda ad araması yok
                foreach (var file in new[] { "RaidPersonCardView", "RaidPersonRowView" }) StringAssert.DoesNotContain("Find(", File.ReadAllText("Assets/Corrigible/Desk/Scripts/Runtime/Raid/" + file + ".cs"));
            });
        }

        /// <summary>
        /// En kötü kart (üç satır + altı hamle; en uzun kişi adı) iki dilde 380 px'e sığar: yazılar küçülmez, birbirine değmez
        /// (<see cref="PersonCardProbe.AssertFits"/>); 1080 başvuru yüksekliğinde kartın tepesi TUR panelinin altından aşağıda.
        /// </summary>
        [Test]
        public void Card_WorstCase_FitsBothLanguages()
        {
            WithCard((hud, card) =>
            {
                string longest = CandidateData.Names.Concat(CandidateData.Founders).OrderByDescending(n => n.Length).First();
                var rect = (RectTransform)card.transform; var status = (RectTransform)hud.transform.Find("Turn panel"); var report = new List<string>();
                Assert.AreEqual(Vector2.zero, rect.pivot, "kart alttan bağlı"); Assert.AreEqual(Vector2.zero, rect.anchorMin); Assert.AreEqual(1, status.anchorMin.y, 1e-4, "TUR paneli üstten bağlı");
                foreach (var l in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(l);
                    var vm = Vm(Six(longest), 0); vm.UnitCard.Person = longest; vm.UnitCard.Role = Loc.F("{0} · YEDEK", Baskin.UnitTypes["duman"].Name); vm.UnitCard.Carrying = true;
                    hud.Render(vm);
                    Assert.AreEqual(9, PersonCardProbe.Rows(card).Count);
                    Assert.AreEqual(380, rect.rect.width, 1e-3f);
                    report.AddRange(PersonCardProbe.AssertFits(card, l.ToString()));
                    float top = rect.anchoredPosition.y + rect.rect.height, below = 1080 + status.anchoredPosition.y - status.pivot.y * status.rect.height;
                    report.Add(l + ": kartın tepesi " + top.ToString("0") + ", TUR panelinin altı " + below.ToString("0"));
                    Assert.Less(top, below, string.Join("\n", report));
                }
                TestContext.WriteLine(string.Join("\n", report));
            });
        }

        [Test]
        public void KeyMap_LettersUnique_EFree()
        {
            var keys = RaidHudView.LetterKeys;
            CollectionAssert.AllItemsAreUnique(keys.Select(k => k.key).ToArray());
            CollectionAssert.AllItemsAreUnique(keys.Select(k => k.id).ToArray());
            CollectionAssert.IsSubsetOf(new[] { Key.Q, Key.E, Key.Z, Key.L }, keys.Select(k => k.key).ToArray());
            Assert.AreEqual("action", keys.Single(k => k.key == Key.E).id);
            var taken = new[] { Key.Digit1, Key.Digit2, Key.Digit3, Key.Enter, Key.Escape, Key.F1, Key.Space, Key.Slash, Key.LeftAlt, Key.RightAlt, RaidHudView.NextPersonKey };
            CollectionAssert.IsEmpty(keys.Select(k => k.key).Intersect(taken).ToArray());
        }

        /// <summary>
        /// Tahtanın tesis işaretleri (aşama 7, belge §5): pusu kurulunca menzili boyanır, yük yere düşünce sandık parçası görünür, sürükleme
        /// kipinde gövdenin karesi çerçevelenir; Esc odağı kaldırır, geri alma boyayı siler. Eski tek tahtada üçü de yok.
        /// </summary>
        [Test]
        public void Board_AmbushTilesCargoFocus()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Corrigible.Game.Raid.RaidBoard3D>(true)).Single();
                var sim = FacilityDeskKit.New();
                FacilityDeskKit.StartFirst(sim);
                live.OpenFacilityForValidation(sim);
                var B = live.State;
                FacilityDeskKit.Calm(B); FacilityMovesTestKit.Floor(B); FacilityMovesTestKit.Park(B);
                var T = FacilityMovesTestKit.Team(B, "tek"); var E = FacilityMovesTestKit.Team(B, "emp"); var A = FacilityMovesTestKit.Team(B, "ana");
                FacilityMovesTestKit.Put(T, 3, 4);
                FacilityMovesTestKit.Republish(live);
                Assert.AreEqual(0, board.AmbushTileCount, "kurulu pusu yok");
                Assert.IsFalse(board.CargoShown, "yük yerde değil");
                Assert.IsFalse(board.FocusShown, "hamle kipi kapalı");

                // Kayıt 28: seçim tuşu cep sırası (Baskin.UnitKey), türün harfi değil
                live.Select(FacilityMovesTestKit.Letter(T));
                live.ArmAction();
                Assert.AreEqual(Baskin.ActAmbush, live.ActionKind);
                live.UseAction(new Vector2Int(3, 4));
                Assert.IsTrue(FacilityMovesTestKit.Team(B, "tek").Ambush, "pusu kuruldu");
                Assert.AreEqual(4, board.AmbushTileCount, "Levye'nin dört komşusu boyalı");
                Assert.AreEqual(4, live.MarksFor(live.Current).Ambush.Count);

                B.CargoX = 1; B.CargoY = 1;
                FacilityMovesTestKit.Republish(live);
                Assert.IsTrue(board.CargoShown, "yerdeki yükün parçası");
                Assert.AreEqual(1 * 8 + 1, live.MarksFor(live.Current).Cargo);

                // Taşıma kipi: sırtlanacak gövdenin karesi çerçevelenir
                FacilityMovesTestKit.Put(A, 5, 5); FacilityMovesTestKit.Put(E, 5, 4); FacilityMovesTestKit.MakeBody(E);
                FacilityMovesTestKit.Republish(live);
                live.Select(FacilityMovesTestKit.Letter(A));
                // Kart satırına tık hemen sırtlar (25 Aralık 2026); kipi E döngüsü kurar
                for (int i = 0; i < 12 && live.ActionKind != Baskin.ActCarry; i++) live.ArmAction();
                Assert.AreEqual(Baskin.ActCarry, live.ActionKind);
                Assert.IsTrue(board.FocusShown, "gövdenin karesinde odak");
                Assert.AreEqual(4 * 8 + 5, live.MarksFor(live.Current).Focus);
                live.Cancel();
                Assert.IsFalse(board.FocusShown, "Esc kipi ve odağı kapatır");

                // Geri alma pusuyu siler: boya da kalkar
                live.Select(FacilityMovesTestKit.Letter(T));
                live.Undo();
                Assert.AreEqual(0, board.AmbushTileCount, "geri alınan pusunun boyası yok");

                // Eski tek tahta: işaretlerin hiçbiri
                var p = new RaidParams
                {
                    Seed = 731, Region = "cn", Compute = 5, IsCore = true, Tier = 3, RaidNumber = 3,
                    Traits = new List<string> { GameData.Region("cn").Trait, "kopya" }, Signature = GameData.Region("cn").Enemy,
                };
                live.OpenForValidation(Baskin.Create(p));
                var marks = live.MarksFor(live.Current);
                CollectionAssert.IsEmpty(marks.Ambush);
                Assert.AreEqual(-1, marks.Cargo);
                Assert.AreEqual(-1, marks.Focus);
                Assert.AreEqual(0, board.AmbushTileCount);
                Assert.IsFalse(board.CargoShown);
                Assert.IsFalse(board.FocusShown);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>
        /// Taşınan yük (Ek 5 · Ek5-C7; PROMPT_rev6_ek5.md §5.2 ortak/yuk): taşıyan piyonun sağ önünde (+0,22; 0,1; −0,24), yaw 45 (GLB'nin yarım turuyla
        /// 225: lambası piyonun uzağında, sağda), tasarımın ölçüsünde; taşıyan yürüyünce onunla gider, el değiştirince yeni taşıyana geçer, yük yere düşünce ya da taşıyan yokken gizlidir.
        /// </summary>
        [Test]
        public void Board_CarriedLoad_FollowsTheCarrier()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Corrigible.Game.Raid.RaidBoard3D>(true)).Single();
                var sim = FacilityDeskKit.New();
                FacilityDeskKit.StartFirst(sim);
                live.OpenFacilityForValidation(sim);
                var B = live.State;
                FacilityDeskKit.Calm(B); FacilityMovesTestKit.Floor(B); FacilityMovesTestKit.Park(B);
                var T = FacilityMovesTestKit.Team(B, "tek"); var E = FacilityMovesTestKit.Team(B, "emp");
                FacilityMovesTestKit.Put(T, 3, 4); FacilityMovesTestKit.Put(E, 5, 4);
                B.Carrier = 0;
                FacilityMovesTestKit.Republish(live);
                Assert.IsNull(board.CarriedShown, "taşıyan yok");

                void At(Baskin.Unit u, string what)
                {
                    var load = board.CarriedShown;
                    Assert.IsNotNull(load, what);
                    // 25 Aralık 2026: kasa insan figürünün kucağında, "kasa taşıyor" duruşunun noktasında
                    var figure = board.UnitPiece(u.Id).Figure;
                    Assert.Less(Vector3.Distance(figure.CrateAt, load.position), 1e-3f, what + " yeri"); StringAssert.EndsWith("_sandik", figure.PoseId, what);
                    var off = load.position - Corrigible.Game.Raid.RaidBoard3D.W(u.X, u.Y);
                    Assert.That(off.y, Is.InRange(0.3f, 0.7f), what + " elde"); Assert.Less(new Vector2(off.x, off.z).magnitude, 0.4f, what + " kendi karesinde");
                    Assert.AreEqual(225f, load.eulerAngles.y, 0.01f, what + " yönü");
                    var lamp = load.GetComponentsInChildren<Renderer>().Single(r => r.sharedMaterial.IsKeywordEnabled("_EMISSION"));
                    var view = Quaternion.Inverse(Quaternion.Euler(45, 45, 0)) * (lamp.bounds.center - load.position);
                    Assert.Greater(view.x, 0.03f, what + ": lamba ekranda yükün sağında");
                }
                B.Carrier = T.Id; FacilityMovesTestKit.Republish(live); At(T, "Teknisyen taşıyor");
                var b = board.CarriedShown.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((x, y) => { x.Encapsulate(y); return x; });
                Assert.AreEqual(0.2f, b.size.y, 0.03f, "ortak/yuk'un boyu (PROMPT: 0,28 × 0,20 × 0,21)");
                Assert.IsEmpty(board.CarriedShown.GetComponentsInChildren<Collider>(true), "yük tıklanmaz");
                FacilityMovesTestKit.Put(T, 4, 4); FacilityMovesTestKit.Republish(live); At(T, "taşıyan yürüdü");
                B.Carrier = E.Id; FacilityMovesTestKit.Republish(live); At(E, "EMP uzmanı aldı");
                B.Carrier = 0; B.CargoX = 1; B.CargoY = 1; FacilityMovesTestKit.Republish(live);
                Assert.IsNull(board.CarriedShown, "yük yerde: taşınan parça gizli");
                Assert.IsTrue(board.CargoShown, "yerdeki yükün parçası");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Operasyon raporu kâğıdının yuvaları modelle aynı (Rev6 OP): KİŞİLER satırı <see cref="OperationReportData.MaxPeople"/>,
        /// üç blok (KAZANÇ, BÖLGE, YZ). SONUÇLAR listesi kâğıtta gösterilmez (bütçesi <c>MaxResults</c> teleks ve testler için kalır).</summary>
        [Test]
        public void OperationReport_PeopleSlots_MatchModel()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Desk/Scenes/DeskGame.unity", OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<OperationReportView>(true)).Single();
                var so = new SerializedObject(view);
                var people = so.FindProperty("people");
                Assert.IsNotNull(people, "OperationReportView.people");
                Assert.AreEqual(OperationReportData.MaxPeople, people.arraySize, "rapor kâğıdının KİŞİLER yuvası");
                Assert.AreEqual(OperationReportData.MaxPeople, view.PeopleSlots);
                Assert.AreEqual(3, so.FindProperty("blocks").arraySize, "KAZANÇ · BÖLGE · YZ");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
