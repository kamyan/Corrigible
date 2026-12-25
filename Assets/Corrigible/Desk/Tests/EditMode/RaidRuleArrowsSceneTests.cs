using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static Corrigible.Desk.Tests.FacilityMovesTestKit;
using Shape = Corrigible.Game.Raid.RaidIntentLayer.RuleShape;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 5 · Ek5-G6: kural okları, kavis, dönüş yayı, kenar okları, kural hasarı ve kural etiketi tahtada (PROMPT_rev6_ek5.md §7.2; tasarımın
    /// <c>sa8.js</c> rArrow / arc / rdmg ve <c>astates8.js</c> A5, A10B, A11, A12) ve şart dokularının ısıtılması (Ek5-S146 a). Ekran katmanının
    /// çizimi sahnesiz <c>RaidIntentLayerTests</c>'te, etiketin geometrisi <c>RaidLabelStyleTests</c>'te. Odalar Core'un harekât planından
    /// (<c>RaidRuleModelTests</c>'in yolu) kurulur, Baskin sahnesi eklemeli açılır, kaydedilmez. Boş sahne açıkken koşar.
    /// </summary>
    public sealed class RaidRuleArrowsSceneTests
    {
        static IEnumerable<string> Regions => GameData.Regions.Select(r => r.Id);

        /// <summary>Bölgenin şartlı odaları (saldırı odası), Core'un harekât planından.</summary>
        static IEnumerable<Baskin.BState> Rooms(uint seed, string region)
        {
            var plan = FacilityMaps.For(seed);
            foreach (var room in plan.Region(region).Where(r => r.Index == FacilityMaps.AttackIndex))
            {
                var def = GameData.Region(region);
                var p = new RaidParams
                {
                    Seed = 1000 + room.Wing, Region = region, RegionName = region, SectorId = room.SectorId, Compute = 4, RaidNumber = room.Wing, Tier = 2,
                    MissionKind = room.Mission, CivilianHp = 3, Traits = new List<string> { def.Trait }, Signature = def.Enemy, MapSeed = seed,
                    Rooms = plan.Wing(room.SectorId).Select(r => r.Id).ToList(),
                    Event = FacilityMaps.EventFor(def, FacilityRules.All),
                };
                yield return RaidChain.Open(new Balance(), plan, p, new List<RoomReport>());
            }
        }

        static void WithBoard(Action<LiveRaidDataSource, RaidBoard3D> body)
        {
            var lang = DeskLoc.Instance.Lang;
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            RaidBoard3D board = null;
            try
            {
                DeskLoc.Instance.SetLanguage(DeskLang.Tr);
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                body(live, board);
            }
            finally
            {
                if (board != null)
                {
                    board.DesignLayer?.Release();
                    var mesh = board.SteelBoard != null && board.SteelBoard.Body != null ? board.SteelBoard.Body.sharedMesh : null;
                    if (mesh != null && !AssetDatabase.Contains(mesh)) UnityEngine.Object.DestroyImmediate(mesh);
                }
                DeskLoc.Instance.SetLanguage(lang);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>Odayı açar, sonra baskın bitene dek, en çok on iki turda (tur sınırı yok), her turda <paramref name="turn"/>'ü çağırır (Core'un EndTurn'ü;
        /// tahta her turda eşitlenir).</summary>
        static void PlayTurns(LiveRaidDataSource live, Baskin.BState B, Action<int> turn)
        {
            live.OpenForValidation(B);
            for (int i = 0; i < 12 && live.State.Phase == "player"; i++)
            {
                turn(live.State.Turn);
                if (!Baskin.EndTurn(live.State)) break;
                Republish(live);
            }
        }

        static Vector3 W(int x, int y) => RaidBoard3D.W(x, y);

        /// <summary>
        /// Ek5-S146 (a): tahta kurulurken odanın kuralının dokuları üretilir; ilk turun eşitlemesi ve tur geçişleri yeni doku üretmez (önbellek
        /// isabeti). Her bölgenin şartlı odası, oyuncu turu bitene dek.
        /// </summary>
        [TestCaseSource(nameof(Regions))]
        public void Warm_FirstSyncAndTurns_ProduceNoNewTexture(string region)
        {
            WithBoard((live, board) =>
            {
                foreach (var B in Rooms(79, region))
                {
                    string id = region + " " + (B.Ev?.Id ?? "-");
                    RaidRuleMarkTexture.Clear();
                    int turns = 0, warm = -1;
                    PlayTurns(live, B, t =>
                    {
                        if (warm < 0)
                        {
                            warm = RaidRuleMarkTexture.Misses;
                            Assert.AreEqual(RaidBoard3D.LastWarmCount, warm, id + ": ilk eşitleme yeni doku üretmedi (hepsi ısıtmada)");
                            if (B.Ev != null && RaidRuleStyle.RuleKeyForEvent(B.Ev.Id) != null && Baskin.Hazards(live.State).Marks.Any(h => RaidRuleMarkLayout.Handles(h.Kind)))
                                Assert.Greater(warm, 0, id + ": ısıtma doku üretti");
                        }
                        Assert.AreEqual(warm, RaidRuleMarkTexture.Misses, id + " tur " + t + ": yeni doku yok");
                        turns++;
                    });
                    Assert.Greater(turns, 1, id + ": en az iki tur");
                    Assert.AreEqual(warm, RaidRuleMarkTexture.Misses, id + ": son tur");
                    TestContext.WriteLine(id + ": ısıtma " + RaidBoard3D.LastWarmCount + " doku, " + RaidBoard3D.LastWarmMs.ToString("0.0") + " ms; " + turns + " tur");
                }
            });
        }

        /// <summary>Kabin (A5): kalkış turunda kabin durağından varış durağına tek kavis, kabinin şeridinde; kabin beklerken ya da varış durağı
        /// doluyken kavis yok. Ek5-G7: kalkış turunda durağın etiketi "KABİN 1 · A → B".</summary>
        [Test]
        public void Kabin_ArcOnlyOnDepartureTurns()
        {
            WithBoard((live, board) =>
            {
                int departures = 0, waits = 0;
                foreach (var B in Rooms(79, "in"))
                {
                    Assert.AreEqual("kabin", B.Ev?.Id);
                    PlayTurns(live, B, t =>
                    {
                        var S = live.State;
                        // Kurulum: oynamayan ekipte makineler birikir (dolu sınırda uyanma gelmez) ve oda kaybedilir (öngörü orada durur): fazlası
                        // kalkar, ekip ve istasyonlar sağlam
                        foreach (var e in S.Units.Where(u => u.Side == 'e' && !u.Dead).Skip(4).ToList()) { e.Dead = true; e.Intent = null; }
                        foreach (var u in S.Units.Where(u => u.Side == 'p' && !u.Dead)) u.Hp = u.Max = 9;
                        foreach (var s in Baskin.Stations(S)) s.O.Hp = s.O.Max = 9;
                        Republish(live);
                        var hv = Baskin.Hazards(S);
                        var arcs = board.RuleArrows.Where(r => r.Shape == Shape.Arc).ToList();
                        var from = hv.Marks.FirstOrDefault(h => h.Kind == "stop_cab"); var to = hv.Marks.FirstOrDefault(h => h.Kind == "stop");
                        // Ek5-G7 düzeltmesi: kalkışı Core söyler (kabin durağının etiketi "KABİN 1"; varış durağı Core'un öngörüsünde doluysa "KABİN BEKLER")
                        bool leaves = from != null && to != null && from.Label == Loc.F("KABİN {0}", 1);
                        Assert.AreEqual(leaves ? 1 : 0, arcs.Count, "tur " + t + ": kalkışta tek kavis");
                        if (!leaves) return;
                        departures++;
                        Assert.AreEqual(W(from.X, from.Y), arcs[0].From); Assert.AreEqual(W(to.X, to.Y), arcs[0].To);
                        Assert.AreEqual(RaidRuleStyles.Live.For("kabin").Mark, arcs[0].Mark, "kabinin şeridi");
                        Assert.AreEqual(2.2f, arcs[0].Path.Height, 1e-4f, "kabinin tepesinden");
                        // Ek5-G7 (Ek5-S153 (a)): kalkış turunda kabin durağının etiketi tasarımınki gibi "KABİN 1 · A → B" (durak harfleri Core'un
                        // P / Q'su; sunumda kurulur)
                        string a = from.X == S.Ev.P.X && from.Y == S.Ev.P.Y ? "A" : "B", b = a == "A" ? "B" : "A";
                        board.SetLabelFocus(new RaidLabelFocus { HoverTile = (from.X, from.Y) });
                        var texts = board.VisibleLabels.Where(l => l.name == "Hazard tag").Select(l => l.label.Box.CaptionText).ToList();
                        CollectionAssert.Contains(texts, Loc.F("KABİN {0} · {1} → {2}", 1, a, b), "tur " + t + ": kalkış etiketi (" + string.Join(" | ", texts) + ")");
                        board.SetLabelFocus(default);
                        // Ek5-G7 düzeltmesi: varış durağı yalnız Core'un öngörüsünde dolarsa (uyanma karesine dron konur; şimdiki durumda durak boş)
                        // Core "KABİN BEKLER" der: sunum etiketi yeniden yazmaz, kavis çizmez
                        S.Spawns.Insert(0, new Baskin.Pt(to.X, to.Y));
                        try
                        {
                            Republish(live);
                            var held = Baskin.Hazards(S).Marks.First(h => h.Kind == "stop_cab");
                            Assert.AreEqual(Loc.T("KABİN BEKLER"), held.Label, "tur " + t + ": Core öngörüde dolu durağı görür");
                            Assert.AreEqual(0, board.RuleArrows.Count(r => r.Shape == Shape.Arc), "tur " + t + ": bekleyen kabinde kavis yok");
                            board.SetLabelFocus(new RaidLabelFocus { HoverTile = (from.X, from.Y) });
                            var waiting = board.VisibleLabels.Where(l => l.name == "Hazard tag").Select(l => l.label.Box.CaptionText).ToList();
                            CollectionAssert.Contains(waiting, Loc.T("KABİN BEKLER"), "tur " + t + ": Core'un etiketi (" + string.Join(" | ", waiting) + ")");
                            CollectionAssert.DoesNotContain(waiting, Loc.F("KABİN {0} · {1} → {2}", 1, a, b));
                            board.SetLabelFocus(default);
                            waits++;
                        }
                        finally
                        {
                            S.Spawns.RemoveAt(0);
                            Republish(live);
                        }
                    });
                }
                Assert.Greater(departures, 0, "en az bir kalkış turu");
                Assert.AreEqual(departures, waits, "her kalkış turunda öngörüde dolan durak denendi");
            });
        }

        /// <summary>Robot kol (A12): kaynak karesinden sıradaki karesine, kolun merkezi etrafında saat yönünde tek dönüş yayı (kol geçersiz yönü
        /// atlarsa yay da uzar); sıradaki kare yoksa yay yok.</summary>
        [Test]
        public void RobotArm_TurnArcFromWeldToNext()
        {
            WithBoard((live, board) =>
            {
                int shown = 0;
                foreach (var B in Rooms(79, "cn"))
                {
                    Assert.AreEqual("robotkol", B.Ev?.Id);
                    PlayTurns(live, B, t =>
                    {
                        var S = live.State;
                        var hv = Baskin.Hazards(S);
                        var turns = board.RuleArrows.Where(r => r.Shape == Shape.Turn).ToList();
                        var weld = hv.Marks.FirstOrDefault(h => h.Kind == "weld"); var next = hv.Marks.FirstOrDefault(h => h.Kind == "weld_next");
                        Assert.AreEqual(weld != null && next != null ? 1 : 0, turns.Count, "tur " + t);
                        if (turns.Count == 0) return;
                        shown++;
                        Assert.AreEqual(W(S.Ev.P.X, S.Ev.P.Y), turns[0].Center, "kolun merkezi");
                        Assert.AreEqual(W(weld.X, weld.Y), turns[0].From); Assert.AreEqual(W(next.X, next.Y), turns[0].To);
                        Assert.AreEqual(RaidRuleStyles.Live.For("kaynak").Mark, turns[0].Mark, "kaynağın şeridi");
                        // Kol saat yönünde döner, geçersiz yönleri atlar (Core ArmTurn): yay saat yönünde bir, iki ya da üç çeyrek
                        float Angle(Baskin.HazardMark h) => Mathf.Atan2(h.Y - S.Ev.P.Y, h.X - S.Ev.P.X);
                        float quarters = Mathf.Repeat(Angle(next) - Angle(weld), 2 * Mathf.PI) / (Mathf.PI / 2);
                        Assert.AreEqual(Mathf.Round(quarters), quarters, 1e-3f, "tur " + t + ": çeyrek tur");
                        Assert.That(Mathf.Round(quarters), Is.InRange(1, 3), "tur " + t + ": saat yönünde (y aşağı)");
                    });
                }
                Assert.Greater(shown, 0, "en az bir yay");
            });
        }

        /// <summary>Kural etiketi (PROMPT §7.2): olayın etiketi kural etiketiyle çizilir, yalnız üstüne gelince görünür.</summary>
        [Test]
        public void RuleTags_DrawnAsRuleLabels_OnlyOnHover()
        {
            WithBoard((live, board) =>
            {
                int atAnchor = 0, pushed = 0;
                foreach (var region in new[] { "in", "cn", "jk", "me" })
                    foreach (var B in Rooms(79, region))
                    {
                        live.OpenForValidation(B);
                        board.SetLabelFocus(default);
                        Assert.IsFalse(board.VisibleLabels.Any(l => l.name == "Hazard tag"), region + ": boş odakta kural etiketi yok");
                        foreach (var h in Baskin.Hazards(live.State).Marks.Where(m => !string.IsNullOrEmpty(m.Label) && RaidRuleStyle.RuleKeyForKind(m.Kind) is string key && RaidRuleStyles.Live.For(key) != null))
                        {
                            board.SetLabelFocus(new RaidLabelFocus { HoverTile = (h.X, h.Y) });
                            var tags = board.VisibleLabels.Where(l => l.name == "Hazard tag").ToList();
                            Assert.IsTrue(tags.All(l => l.label.Box.ShowsRule), region + " " + h.Kind + ": kural etiketi");
                            // Ek5-G6 düzeltmesi: kutu çapanın rules.label.offsetPx kadar üstünde (tasarımın d'si, y aşağı)
                            var lift = RaidRuleStyles.Live.For(RaidRuleStyle.RuleKeyForKind(h.Kind)).Label.Offset;
                            var want = new Vector2(lift.x, -lift.y);
                            foreach (var l in tags)
                            {
                                if (l.label.Box.ScreenOffset == want) { atAnchor++; continue; }
                                // Ek5-I4b: görünen bir künyeyi ya da yer etiketini kesen kural etiketi çapasında kalmaz, onun satırında yanına
                                // geçer (RaidRulePlacement.TagPush). Üretici 17'nin tohum 79 odalarında böyle bir kare var; çapadan kayan etiket
                                // ancak bu yüzden kaymış olabilir: görünen bir etiketin satırındadır ve hiçbirini kesmez
                                var mine = l.label.ScreenBounds;
                                var others = board.VisibleLabels.Where(o => o.name != "Hazard tag").ToList();
                                string seen = "kayma " + l.label.Box.ScreenOffset + ", beklenen " + want + ", kutu " + mine + "; görünen etiketler: "
                                    + string.Join(", ", others.Select(o => o.name + " (" + o.x + "," + o.y + ") " + o.label.ScreenBounds));
                                Assert.IsTrue(others.Any(o => Mathf.Abs(o.label.ScreenBounds.center.y - mine.center.y) < 1f), region + " " + h.Kind + ": çapadan kayma (" + seen + ")");
                                Assert.IsFalse(others.Any(o => o.label.ScreenBounds.Overlaps(mine)), region + " " + h.Kind + ": itilen kural etiketi bir etiketi kesiyor (" + seen + ")");
                                TestContext.WriteLine(region + " " + h.Kind + " (" + h.X + "," + h.Y + ") itildi: " + seen);
                                pushed++;
                            }
                        }
                    }
                Assert.Greater(atAnchor, 2, "çapasında duran kural etiketi (itilen: " + pushed + ")");
            });
        }

        /// <summary>
        /// Katar (A10B): makinenin itme niyetinin hedefi açık kenar satırındaysa ve itiş tahtanın dışına çıkıyorsa itilenin karesinden tahta
        /// dışına kesik kural oku (Katar'ın şeridi); itiş tahtada kalıyorsa ok yok.
        /// </summary>
        [Test]
        public void Katar_RamToTheOpenEdge_DashedPushArrow()
        {
            WithBoard((live, board) =>
            {
                var B = Rooms(79, "na").First();
                Assert.AreEqual("katar", B.Ev?.Id);
                live.OpenForValidation(B);
                var S = live.State;
                FacilityDeskKit.Calm(S); Floor(S); Plain(S, 0); Park(S);
                var pawn = Team(S, "ana");
                Put(pawn, 3, Baskin.N - 1);
                var ram = Machine(S, 3, Baskin.N - 2);
                ram.Intent = new Baskin.Intent { Kind = "ram", Dir = 2 };
                Republish(live);
                var view = Baskin.Intents(S).Single(i => i.Unit == ram.Id);
                Assert.IsTrue(view.HasTarget && !view.TargetNone && view.TargetX == 3 && view.TargetY == Baskin.N - 1, "kurulum: Tampon'un hedefi kenarda");
                var push = board.RuleArrows.Where(r => r.Shape == Shape.Arrow && r.Dashed).ToList();
                Assert.AreEqual(1, push.Count, "tek kesik itme oku");
                Assert.AreEqual(W(3, Baskin.N - 1), push[0].From); Assert.AreEqual(W(3, Baskin.N), push[0].To, "tahta dışına bir kare");
                Assert.AreEqual(RaidRuleStyles.Live.For("katar").Mark, push[0].Mark, "Katar'ın şeridi");

                // Doğuya itiş tahtada kalır: ok yok
                Put(pawn, 5, Baskin.N - 1); Put(ram, 3, Baskin.N - 1); ram.Intent = new Baskin.Intent { Kind = "ram", Dir = 1 };
                Republish(live);
                Assert.AreEqual(0, board.RuleArrows.Count(r => r.Dashed), "kenar boyunca itiş kural değil");
            });
        }

        /// <summary>
        /// Ek5-H2 (Ek5-S169 a; astates8.js A10B): makinenin niyeti birimi açık kenardan düşürecekse tahtada oyuncunun önizlemesindeki DÜŞER kural
        /// etiketi (Katar'ın şeridi), kenarın dışında; bilgi Core'un tur sonundan (<see cref="RaidInspectText.MachineFalls"/>, kopyada; asıl tahta
        /// değişmez). İtiş tahtada kalıyorsa etiket yok.
        /// </summary>
        [Test]
        public void Katar_MachinePushOffTheEdge_FallsRuleLabel()
        {
            WithBoard((live, board) =>
            {
                var B = Rooms(79, "na").First();
                live.OpenForValidation(B);
                var S = live.State;
                FacilityDeskKit.Calm(S); Floor(S); Plain(S, 0); Park(S);
                var pawn = Team(S, "ana");
                Put(pawn, 3, Baskin.N - 1);
                var ram = Machine(S, 3, Baskin.N - 2);
                ram.Intent = new Baskin.Intent { Kind = "ram", Dir = 2 };
                Republish(live);
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var falls = RaidInspectText.MachineFalls(S);
                TestContext.WriteLine("MachineFalls " + clock.Elapsed.TotalMilliseconds.ToString("0.00") + " ms");
                Assert.AreEqual(1, falls.Count, "Tampon itişiyle tek düşüş");
                Assert.AreEqual(pawn.Id, falls[0].Unit);
                Assert.AreEqual((3, Baskin.N - 1, 0, 1), (falls[0].X, falls[0].Y, falls[0].Dx, falls[0].Dy), "son kare ve yön");
                Assert.AreEqual((3, Baskin.N - 1), (pawn.X, pawn.Y), "asıl tahta yerinde");
                Assert.IsFalse(pawn.Dead || pawn.Out, "asıl birim düşmedi");
                var tags = Labels(board).Where(l => l.Box != null && l.Box.CaptionText == FacilityConditionText.FallsTag).ToList();
                Assert.AreEqual(1, tags.Count, "tek DÜŞER");
                Assert.IsTrue(tags[0].Box.ShowsRule, "kural etiketi (oyuncunun önizlemesindeki gibi)");
                // Ek5-I4b: yeri düşüş okunun ucunun dışında (tasarımın A10'u); kuzey kenarında aynalı
                void Beyond(int edge, int dy)
                {
                    var tag = Labels(board).Single(l => l.Box != null && l.Box.CaptionText == FacilityConditionText.FallsTag);
                    var fall = RaidRuleStyles.Live.For("katar").Label.Fall;
                    float px = tag.Box.GetComponentInParent<Canvas>().scaleFactor;
                    Vector2 at = board.Camera.WorldToScreenPoint(RaidBoard3D.W(3, edge + dy * fall.Out) + Vector3.up * fall.Height);
                    Vector2 center = at + new Vector2(fall.Offset.x, -fall.Offset.y) * (dy * px);
                    Assert.AreEqual(0, (center - tag.ScreenBounds.center).magnitude, 0.6f, "satır " + edge + ": " + center + " " + tag.ScreenBounds.center);
                }
                Beyond(Baskin.N - 1, 1);
                Put(pawn, 3, 0); Put(ram, 3, 1); ram.Intent = new Baskin.Intent { Kind = "ram", Dir = 0 };
                Republish(live);
                Beyond(0, -1);

                // Doğuya itiş tahtada kalır: etiket yok
                Put(pawn, 5, Baskin.N - 1); Put(ram, 3, Baskin.N - 1); ram.Intent = new Baskin.Intent { Kind = "ram", Dir = 1 };
                Republish(live);
                Assert.IsEmpty(RaidInspectText.MachineFalls(S), "kenar boyunca itiş düşürmez");
                Assert.IsFalse(Labels(board).Any(l => l.Box != null && l.Box.CaptionText == FacilityConditionText.FallsTag), "DÜŞER yok");
            });
        }

        /// <summary>Tahtanın açık önizleme yazıları (<c>RaidBoard3D.paperLabels</c>).</summary>
        static List<RaidWorldLabel> Labels(RaidBoard3D board) =>
            ((List<RaidWorldLabel>)typeof(RaidBoard3D).GetField("paperLabels", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(board)).Where(p => p != null && p.gameObject.activeSelf).ToList();
    }
}
