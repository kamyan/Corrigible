using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// SonSalter_InsanFigurleri · baskın tahtasının insan figürleri (<see cref="RaidFigure"/>, Pawn_Figur.prefab, RaidFigureSet.asset): kişinin başı ve
    /// yapısı, elindeki ve asılı kitler, hâllerin duruşu, sargı, taraf değiştirenin rengi, köpeğin iki duruşu ve kartın resimleri. Sahnesiz.
    /// </summary>
    public sealed class RaidFigureTests
    {
        static RaidPieceLibrary Lib => AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>("Assets/Corrigible/Settings/RaidPieceLibrary.asset");
        static RaidFigureSet Set => AssetDatabase.LoadAssetAtPath<RaidFigureSet>("Assets/Corrigible/Settings/RaidFigureSet.asset");

        static Baskin.Unit Person(string name, params string[] abilities) => new Baskin.Unit
            { Id = 7, Type = Baskin.FieldType, Side = 'p', Slot = 0, PersonName = name, Hp = 4, Max = 4, Abilities = abilities.ToList() };

        static void With(Baskin.Unit u, System.Action<RaidPiece, RaidFigure> body)
        {
            var piece = Object.Instantiate(Lib.Unit(u, RaidPieceLibrary.Look.Normal));
            try
            {
                Assert.IsNotNull(piece.Figure, u.Type + " figür");
                piece.Figure.Dress(u); piece.Rebind(); piece.SetStateStyle(Lib.pieceState);
                body(piece, piece.Figure);
            }
            finally { Object.DestroyImmediate(piece.gameObject); }
        }

        static MeshFilter Part(RaidPiece p, string name) => p.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == name);
        static int Hung(RaidPiece p) => p.GetComponentsInChildren<MeshFilter>(true).Count(f => f.name.StartsWith("Kit") && f.gameObject.activeSelf);

        /// <summary>Duruşun adı, yapı ön eki (E_ / K_) olmadan.</summary>
        static string Pose(RaidFigure f) => f.PoseId.Substring(2);

        /// <summary>Görünen parçaların en üst noktası ve kare ortasından en uzak yanı (köşelerden; kutu değil).</summary>
        static (float top, float side) Reach(RaidPiece p)
        {
            float top = 0, side = 0;
            foreach (var f in p.GetComponentsInChildren<MeshFilter>()) foreach (var v in f.sharedMesh.vertices)
            {
                var w = f.transform.TransformPoint(v) - p.transform.position;
                top = Mathf.Max(top, w.y); side = Mathf.Max(side, Mathf.Abs(w.x), Mathf.Abs(w.z));
            }
            return (top, side);
        }

        static Color Drawn(RaidPieceState.Part part)
        {
            var block = new MaterialPropertyBlock();
            part.renderer.GetPropertyBlock(block, part.index);
            return block.GetColor("_BaseColor");
        }
        static void Near(Color want, Color got, string what) => Assert.Less(Vector4.Distance(want, got), 2 / 255f, what);

        [Test]
        public void Roster_IsThePortraitRoster_AndEveryPersonHasTheirOwnHead()
        {
            string json = File.ReadAllText("Assets/Corrigible/Desk/Data/Rev3/portreler.json"); int from = json.IndexOf("\"people\"");
            var portraits = Regex.Matches(json.Substring(from, json.IndexOf('}', from) - from), "\"([a-z]+)\"\\s*:\\s*\"[^\"]*\"").Cast<Match>().Select(m => m.Groups[1].Value).ToHashSet();
            var people = Set.people;
            Assert.AreEqual(74, people.Length); CollectionAssert.AreEquivalent(portraits, people.Select(p => p.id), "kadro.json ile portreler.json aynı kişiler");
            foreach (var p in people)
            {
                Assert.AreEqual(p.id, Set.PersonOf(Person(p.id)).id, "adından bulunur");
                var head = Set.HeadOf(p.head);
                Assert.IsNotNull(head?.mesh, p.id + " baş"); Assert.IsNotNull(head.bandage, p.id + " sargı");
                Assert.IsTrue(head.mesh.isReadable, "tıklama modelden okunur");
                Assert.AreEqual(3 + 1, Set.MaterialsOf(p.build, p.skin).Length, p.id);
                CollectionAssert.AllItemsAreNotNull(Set.MaterialsOf(p.build, p.skin), p.id);
            }
            Assert.AreEqual(74, people.Select(p => p.head).Distinct().Count(), "başlar ayrı");
        }

        [Test]
        public void NamelessAndUnknown_GetTheirTypesFigure_GadgetsDoNot()
        {
            foreach (string type in new[] { "tek", "emp", "ana", "maden", "duman" })
                With(new Baskin.Unit { Id = 3, Type = type, Side = 'p', Hp = 2, Max = 2 }, (p, f) => Assert.IsNotNull(Part(p, "Bas").sharedMesh, type));
            With(Person("Zork"), (p, f) => { Assert.AreSame(Set.HeadOf(Set.unknown.head).mesh, Part(p, "Bas").sharedMesh, "bilinmeyen ad"); Assert.AreEqual("kitsiz_hazir", Pose(f)); });
            Assert.IsFalse(RaidFigure.Is(new Baskin.Unit { Type = "kopek", Side = 'p', Class = Baskin.ClassDog }));
            Assert.IsFalse(RaidFigure.Is(new Baskin.Unit { Type = "bakim", Side = 'e', Slot = -1 }));
            Assert.IsTrue(RaidFigure.Is(new Baskin.Unit { Type = Baskin.FieldType, Side = 'e', Slot = 1 }), "taraf değiştiren");
        }

        /// <summary>İlk kit elde, ötekiler asılı; kullanılan yeteneğin kiti ele geçer; taşırken hepsi asılı; düşende ve sırtta kit yok.</summary>
        [Test]
        public void KitAndState_ChooseThePose_AndTheRestHangs()
        {
            foreach (var (ability, kit) in new[] { ("sabotaj", "levye"), ("emp", "emp"), ("kanca", "kanca") })
                With(Person("Iris", ability), (p, f) =>
                {
                    Assert.AreEqual(kit + "_hazir", Pose(f)); Assert.AreEqual(0, Hung(p), "tek kit elde");
                    p.SetSpent(true); Assert.AreEqual(kit + "_sakin", Pose(f), "oynadı");
                    p.SetSpent(false); Assert.AreEqual(kit + "_hazir", Pose(f));
                });
            With(Person("Iris"), (p, f) => { Assert.AreEqual("kitsiz_hazir", Pose(f)); p.SetSpent(true); Assert.AreEqual("kitsiz_sakin", Pose(f)); });
            With(Person("Iris", "sabotaj", "emp", "kanca"), (p, f) =>
            {
                var body = Part(p, "Govde");
                Assert.AreEqual("levye_hazir", Pose(f)); Assert.AreEqual(2, Hung(p));
                f.SetAct(RaidFigure.Act.Strike); Assert.AreEqual("levye_vurus", Pose(f)); f.SetAct(RaidFigure.Act.None);
                f.Use("kanca"); Assert.AreEqual("kanca_hazir", Pose(f)); Assert.AreEqual(2, Hung(p));
                f.SetAct(RaidFigure.Act.Pull); Assert.AreEqual("kanca_ceker", Pose(f)); f.SetAct(RaidFigure.Act.None);
                f.SetLoad(RaidFigure.Load.Crate); Assert.AreEqual("sandik", Pose(f)); Assert.AreEqual(3, Hung(p), "kasa taşırken üçü de asılı");
                f.SetLoad(RaidFigure.Load.Person); Assert.AreEqual("sirtlayan", Pose(f)); Assert.AreEqual(3, Hung(p));
                f.SetLoad(RaidFigure.Load.None); Assert.AreEqual("kanca_hazir", Pose(f), "kit elde kalır");
                Assert.AreSame(Set.BodyOf("K", "kanca_hazir").mesh, body.sharedMesh);
                // Geri al: yetenek kullanılmamış sayılır, ilk kit yeniden elde; kullanıldıysa kullanılan kit elde kalır
                var B = new Baskin.BState { Units = new List<Baskin.Unit>() }; var me = Person("Iris", "sabotaj", "emp", "kanca"); B.Units.Add(me);
                me.Acted = true; f.Read(B, me, 0); Assert.AreEqual("kanca_hazir", Pose(f)); me.Acted = false; f.Read(B, me, 0); Assert.AreEqual("levye_hazir", Pose(f), "geri alındı");
                f.Use("kanca");
                p.SetDown(true); Assert.AreEqual("dustu", Pose(f)); Assert.AreEqual(0, Hung(p)); Near(Lib.pieceState.pawnDoneFront, Drawn(p.State.Front), "düşenin ceketi söner");
                f.SetCarried(true); Assert.AreEqual("sirtta", Pose(f)); Assert.IsFalse(p.State.Ring.renderer.enabled && p.State.Ring.renderer.gameObject.activeInHierarchy, "sırttakinin tabanı yok");
                f.SetCarried(false); p.SetDown(false); Assert.AreEqual("kanca_hazir", Pose(f)); Assert.IsTrue(p.State.Ring.renderer.enabled && p.State.Ring.renderer.gameObject.activeInHierarchy, "taban geri gelir");
            });
        }

        /// <summary>Duruş, yük ve sargı durumdan okunur: geri almada ve yüklemede aynı eşitleme aynı figürü verir.</summary>
        [Test]
        public void Read_TakesLoadWoundAndBackFromTheState()
        {
            var B = new Baskin.BState { Units = new List<Baskin.Unit>() };
            var carrier = Person("Harold", "kanca"); var body = Person("Edith"); body.Id = 8; body.Hp = 0; body.Dead = true; carrier.Carry = body.Id;
            B.Units.Add(carrier); B.Units.Add(body);
            With(carrier, (p, f) =>
            {
                f.Read(B, carrier, 0); Assert.AreEqual("sirtlayan", Pose(f)); Assert.IsFalse(f.Hurt);
                carrier.Carry = 0; carrier.Hp = 2; f.Read(B, carrier, carrier.Id); Assert.AreEqual("sandik", Pose(f)); Assert.IsTrue(f.Hurt, "canının yarısı");
                Assert.IsTrue(Part(p, "Bas_sargi").gameObject.activeInHierarchy); Assert.IsTrue(Part(p, "Govde_sargi").gameObject.activeInHierarchy);
                carrier.Hp = 3; f.SetAct(RaidFigure.Act.Pull); f.Read(B, carrier, 0); Assert.AreEqual("kanca_hazir", Pose(f), "hamle duruşu biter"); Assert.IsFalse(Part(p, "Bas_sargi").gameObject.activeInHierarchy);
                carrier.Carry = body.Id;
            });
            With(body, (p, f) =>
            {
                p.SetDown(true); f.Read(B, body, 0); Assert.AreEqual("sirtta", Pose(f));
                carrier.Carry = 0; f.Read(B, body, 0); Assert.AreEqual("dustu", Pose(f));
            });
        }

        /// <summary>Figür kendi karesinde kalır, etiketin çapası en uzun başın üstünde, tıklama kutusu ayakta ve yatarken modeli tutar.</summary>
        [Test]
        public void Figure_StaysOnItsTile_UnderTheLabel()
        {
            float height = new RaidLabelPlacement().pawnHeight; var heads = new List<string>(); var sides = new List<string>();
            Assert.AreEqual(1.2f, height, 1e-6f);
            foreach (var person in Set.people)
                With(Person(person.id), (p, f) => { var r = Reach(p); if (r.top > height + .001f) heads.Add(person.id + " " + r.top.ToString("0.000")); if (r.side > .5f) sides.Add(person.id + " " + r.side.ToString("0.000")); });
            foreach (string kit in new[] { "sabotaj", "emp", "kanca" }) foreach (string who in new[] { "hugo", "iris" })
                With(Person(who, kit), (p, f) =>
                {
                    foreach (bool spent in new[] { false, true }) { p.SetSpent(spent); p.transform.rotation = Quaternion.Euler(0, 45, 0); var r = Reach(p); if (r.side > .5f) sides.Add(who + " " + Pose(f) + " " + r.side.ToString("0.000")); }
                });
            Assert.IsEmpty(heads, "etiketin çapasından uzun baş"); Assert.IsEmpty(sides, "karesinden taşan figür");
            With(Person("Hugo", "sabotaj"), (p, f) =>
            {
                var box = p.GetComponent<BoxCollider>();
                Assert.AreEqual(.98f, box.size.y, 1e-4f); p.SetDown(true); Assert.AreEqual(.32f, box.size.y, 1e-4f); p.SetDown(false); Assert.AreEqual(.98f, box.size.y, 1e-4f);
                Assert.AreEqual(1, p.GetComponentsInChildren<Collider>(true).Length);
            });
        }

        [Test]
        public void Turncoat_WearsTheMachinesColours_AndItsRingLightsOnItsTurn()
        {
            var style = Lib.pieceState;
            Assert.AreEqual("AF3124", ColorUtility.ToHtmlStringRGB(style.pawnTurnedFront));
            Assert.AreEqual("6A8D7E", ColorUtility.ToHtmlStringRGB(style.pawnDoneFront));
            With(Person("Victor", "sabotaj"), (p, f) =>
            {
                var green = Drawn(p.State.Front); var ring = Drawn(p.State.Ring);
                p.SetTurned(true); Near(style.pawnTurnedFront, Drawn(p.State.Front), "kırmızı ceket"); Near(style.machineRing, Drawn(p.State.Ring), "makine halkası"); Near(style.machineRing, Drawn(p.State.Band), "makine bandı");
                p.SetMachineTurn(RaidPieceState.Turn.Active); Near(style.pawnTurnedFront, Drawn(p.State.Front), "sırası gelince ceket aynı");
                p.SetMachineTurn(RaidPieceState.Turn.Waiting); p.SetTurned(false); Near(green, Drawn(p.State.Front), "geri"); Near(ring, Drawn(p.State.Ring), "halka geri");
            });
        }

        /// <summary>Tahtada: hamlesini yaptıktan sonra taraf değiştirenin Acted'ı açık kalır; yine de oynamış sayılmaz (halkası makine rengi, duruşu
        /// hazır), çünkü sırası makine evresindedir.</summary>
        [Test]
        public void Board_TurncoatWhoHadActed_IsNotShownAsPlayed()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var sim = FacilityDeskKit.New(); FacilityDeskKit.StartFirst(sim); live.OpenFacilityForValidation(sim);
                var B = live.State; var u = B.Units.First(v => RaidFigure.Is(v) && !v.Dead);
                u.Acted = true; FacilityMovesTestKit.Republish(live);
                var piece = live.Board.UnitPiece(u.Id); Near(Lib.pieceState.pawnDoneBand, Drawn(piece.State.Ring), "ekipteyken oynadı");
                u.Side = 'e'; u.Slot = Mathf.Max(0, u.Slot); FacilityMovesTestKit.Republish(live); piece = live.Board.UnitPiece(u.Id);
                Near(Lib.pieceState.machineRing, Drawn(piece.State.Ring), "makine halkası sönük değil"); Near(Lib.pieceState.pawnTurnedFront, Drawn(piece.State.Front), "kırmızı ceket");
                StringAssert.EndsWith("_hazir", piece.Figure.PoseId);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void Dog_SitsWhenItHasPlayed_AndTheDecoyIsOneModel()
        {
            var dog = Object.Instantiate(Lib.dog);
            try
            {
                dog.SetStateStyle(Lib.pieceState); var body = Part(dog, "Govde"); var ready = body.sharedMesh;
                dog.SetSpent(true); Assert.AreNotSame(ready, body.sharedMesh, "oynayınca oturur"); Near(Lib.pieceState.pawnDoneFront, Drawn(dog.State.Front), "yeleği söner");
                dog.SetSpent(false); Assert.AreSame(ready, body.sharedMesh);
            }
            finally { Object.DestroyImmediate(dog.gameObject); }
            Assert.AreEqual(1, Lib.decoy.GetComponentsInChildren<Renderer>(true).Length);
        }

        [Test]
        public void Pictures_CoverEveryoneAndTheDog()
        {
            var thumbs = AssetDatabase.LoadAssetAtPath<RaidThumbLibrary>("Assets/Corrigible/Settings/RaidThumbLibrary.asset");
            foreach (string id in Set.people.Select(p => p.id).Concat(new[] { "tek", "emp", "ana", "maden", "duman", "kopek" }))
            {
                var s = thumbs.Find("figur_" + id); Assert.IsNotNull(s, id);
                Assert.AreEqual(new Vector2(160, 224), s.rect.size, id);
            }
            Assert.IsNull(thumbs.Find("thumb_maint")); Assert.IsNull(thumbs.Find(null));
        }
    }
}
