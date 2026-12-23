using System;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Telsiz istasyonunun modeli (22 Aralık 2026; <c>Docs/UI_Rev6/SonSalter_TelsizIstasyonu/PROMPT.md</c> §2): candan direğin iki menteşesinin
    /// açısı ve yanan lambalar (tablo), en çok can 3 değilse oran, can 0'da enkaz; kırık parçalar kendi karesinde; bütün kitlerde aynı model;
    /// tahta canı her eşitlemede Core'dan okur (Geri al, kayıttan dönüş); ekran ve büyük çanak kameraya bakar, kopan bölüm ekranda sağa düşer.
    /// Lambaların renkleri RaidPieceStateTests'te tokenla; vuruşun düşüşü ve yıkılmanın enkazı oyunda RaidStationLookPlayTests'te.
    /// </summary>
    public sealed class RaidStationLookTests
    {
        const string Prefab = "Assets/Corrigible/Desk/Prefabs/Raid/Gear/RadioStation.prefab";
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Emission = Shader.PropertyToID("_EmissionColor");
        static RaidPieceLibrary Lib => AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>("Assets/Corrigible/Settings/RaidPieceLibrary.asset");

        /// <summary>PROMPT §2'nin tablosu: can (en çok 3), orta X, üst X, yanan lamba sayısı (alttan; cihaz_ekran malzemesiyle hep yanar).</summary>
        static readonly (int hp, float middle, float top, int lit)[] Table = { (3, 0, 0, 3), (2, 0, 122, 2), (1, 112, 40, 1) };

        static void WithStation(Action<RaidPiece, RaidStationLook> body)
        {
            var piece = Object.Instantiate(Lib.relay);
            try
            {
                piece.SetStateStyle(Lib.pieceState);
                body(piece, piece.GetComponent<RaidStationLook>());
            }
            finally { Object.DestroyImmediate(piece.gameObject); }
        }

        /// <summary>Menteşenin dinlenmeye göre açısı (derece), yerel X ekseninde; başka eksende dönüş varsa NaN.</summary>
        static float Angle(Transform t, Quaternion rest)
        {
            (Quaternion.Inverse(rest) * t.localRotation).ToAngleAxis(out float angle, out var axis);
            if (angle < 1e-3f) return 0;
            return Mathf.Abs(Mathf.Abs(axis.x) - 1) < 1e-4f ? angle * Mathf.Sign(axis.x) : float.NaN;
        }

        [TestCase(3, 3, 0)]
        [TestCase(2, 3, 1)]
        [TestCase(1, 3, 2)]
        [TestCase(0, 3, RaidStationLook.Fallen)]
        [TestCase(-2, 3, RaidStationLook.Fallen)]
        // Siper'le 4 can: 2/3'ten fazlası (4, 3) ilk satır, 1/3'ten fazlası (2) ikinci, 1 üçüncü
        [TestCase(4, 4, 0)]
        [TestCase(3, 4, 0)]
        [TestCase(2, 4, 1)]
        [TestCase(1, 4, 2)]
        [TestCase(7, 9, 0)]
        [TestCase(6, 9, 1)]
        [TestCase(4, 9, 1)]
        [TestCase(3, 9, 2)]
        [TestCase(1, 9, 2)]
        public void RowOf_ThirdsOfTheMaximum(int hp, int max, int row) => Assert.AreEqual(row, RaidStationLook.RowOf(hp, max), hp + "/" + max);

        /// <summary>Prefab PROMPT'un değerlerini taşır: satırlar, düşüş 0,35 s, sekme 6°; kütüphanenin telsiz istasyonu bu prefab.</summary>
        [Test]
        public void Prefab_CarriesThePromptsTable()
        {
            var look = Lib.relay.GetComponent<RaidStationLook>();
            Assert.AreEqual(Prefab, AssetDatabase.GetAssetPath(Lib.relay));
            Assert.IsNotNull(look, "RaidStationLook");
            CollectionAssert.AreEqual(Table.Select(r => (r.middle, r.top, r.lit)).ToArray(), look.Rows.Select(r => (r.middle, r.top, r.lit)).ToArray(), "satırlar");
            Assert.AreEqual(0.35f, look.FallSeconds, 1e-6f); Assert.AreEqual(6f, look.BounceDegrees, 1e-6f);
            Assert.AreSame(Lib.relay, look.Piece);
            Assert.AreEqual("orta", look.Middle.name); Assert.AreEqual("ust", look.Top.name); Assert.AreSame(look.Middle, look.Top.parent, "üst ortanın çocuğu");
            Assert.AreEqual("direk", look.Middle.parent.name); Assert.IsNotNull(look.Middle.parent.Find("alt"), "direk/alt");
            Assert.IsNotNull(look.Standing.transform.Find("telsiz_istasyonu"), "ayakta"); Assert.IsNotNull(look.Wreck.transform.Find("telsiz_istasyonu_enkaz"), "enkaz");
            Assert.IsFalse(look.Wreck.activeSelf, "enkaz başta gizli"); Assert.IsTrue(look.Standing.activeSelf);
            var lamps = Lib.relay.State.Lamps;
            CollectionAssert.AreEqual(new[] { "lamba_1_cam", "lamba_2_cam", "lamba_3_cam" }, lamps.Select(l => l.renderer.name).ToArray(), "lambalar alttan üste");
        }

        /// <summary>
        /// Tablo: her canda orta ve üst menteşenin açısı (yerel X), yanan lambalar (yanık #0F5A38 + ışıma, sönük #1B2422 ışımasız), cihaz ekranı
        /// ışır (malzemesi ve parçanın boyadığı blok); can 0'da istasyon gizli, enkaz görünür, lambalar sönük. Düzenleme kipinde Hit de son hâli
        /// anında çizer.
        /// </summary>
        [Test]
        public void Show_DrawsTheTableRow()
        {
            WithStation((piece, look) =>
            {
                var style = Lib.pieceState;
                Quaternion middleRest = look.Middle.localRotation, topRest = look.Top.localRotation;
                var screen = look.Standing.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name == "cihaz_ekran");
                Assert.IsTrue(screen.sharedMaterials.Any(m => m.IsKeywordEnabled("_EMISSION") && m.GetColor(Emission).maxColorComponent > 0.1f), "cihaz ekranı ışır");
                var block = new MaterialPropertyBlock();
                // Parça bütün renderer'ları boyadığında (oynadı, parlama) ekranın ışıması korunur (preserveEmission)
                piece.SetSpent(true);
                Assert.IsTrue(Enumerable.Range(0, screen.sharedMaterials.Length).Any(j =>
                {
                    screen.GetPropertyBlock(block, j);
                    var e = block.GetVector(Emission);
                    return Mathf.Max(e.x, e.y, e.z) > 0.1f;
                }), "boyanan ekran ışır");
                piece.SetSpent(false);
                foreach (var row in Table)
                    {
                        look.Show(row.hp, 3); string at = row.hp + " can: ";
                        Assert.IsTrue(look.Standing.activeSelf, at + "ayakta"); Assert.IsFalse(look.Wreck.activeSelf, at + "enkaz gizli");
                        Assert.AreEqual(row.middle, Angle(look.Middle, middleRest), 0.01f, at + "orta");
                        Assert.AreEqual(row.top, Angle(look.Top, topRest), 0.01f, at + "üst");
                        var lamps = piece.State.Lamps;
                        for (int i = 0; i < lamps.Length; i++)
                        {
                            bool lit = i < row.lit;
                            lamps[i].renderer.GetPropertyBlock(block, lamps[i].index);
                            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(lit ? style.stationLampOn : style.stationLampOff), ColorUtility.ToHtmlStringRGB(block.GetColor(BaseColor)), at + "lamba " + (i + 1));
                            var glow = lit ? (Vector3)(Vector4)(style.stationLampGlow.linear * style.stationLampGlowK) : Vector3.zero;
                            Assert.AreEqual(0, (glow - (Vector3)block.GetVector(Emission)).magnitude, 1e-4f, at + "lamba " + (i + 1) + " ışıması");
                        }
                        Assert.IsTrue(screen.gameObject.activeInHierarchy, at + "ekran");
                    }
                look.Show(0, 3);
                Assert.IsFalse(look.Standing.activeSelf, "0 can: istasyon gizli"); Assert.IsTrue(look.Wreck.activeSelf, "0 can: enkaz");
                Assert.AreEqual(0, piece.State.LitLamps, "0 can: lamba yok");
                // Geri dönüş (Geri al): enkazdan ayakta, açılar sıfır
                look.Show(3, 3);
                Assert.IsTrue(look.Standing.activeSelf); Assert.IsFalse(look.Wreck.activeSelf);
                Assert.AreEqual(0, Angle(look.Middle, middleRest), 0.01f); Assert.AreEqual(0, Angle(look.Top, topRest), 0.01f);
                // Düzenleme kipinde vuruş da anında son hâl; can bitince poz kalır (enkazı tahtanın yıkılması gösterir)
                look.Hit(2); Assert.IsFalse(look.Falling); Assert.AreEqual(1, look.Shown); Assert.AreEqual(122, Angle(look.Top, topRest), 0.01f);
                look.Hit(0); Assert.AreEqual(1, look.Shown, "can 0'da vuruş pozu bozmaz"); Assert.IsTrue(look.Standing.activeSelf);
            });
        }

        /// <summary>Kopan parçalar kendi karesinde kalır: her canda (ve enkazda) modelin bütün köşeleri yatayda karenin ±0,5'i içinde (1 canda
        /// en dışı 0,497). 1 canda düşen üst bölümün ucu tasarımın açılarıyla zeminin altına girer (0,21); zemin örter, hedef karede de görünmez.</summary>
        [Test]
        public void BrokenParts_StayOnTheirSquare()
        {
            WithStation((piece, look) =>
            {
                foreach (int hp in new[] { 3, 2, 1, 0 })
                {
                    look.Show(hp, 3);
                    float reach = 0;
                    foreach (var f in piece.GetComponentsInChildren<MeshFilter>(false))
                    {
                        var m = f.transform.localToWorldMatrix;
                        foreach (var v in f.sharedMesh.vertices)
                        {
                            var p = piece.transform.InverseTransformPoint(m.MultiplyPoint3x4(v));
                            reach = Mathf.Max(reach, Mathf.Abs(p.x), Mathf.Abs(p.z));
                        }
                    }
                    Assert.LessOrEqual(reach, 0.5f, hp + " can: komşu kareye taşar");
                }
            });
        }

        /// <summary>Bütün kitlerde (EDDY dahil) telsiz istasyonu bu modeldir; kitin eski sivil sunucusu (EDDY kiosku) çizilmez.</summary>
        [Test]
        public void EveryKit_DrawsThisModel()
        {
            var lib = Lib;
            Assert.Greater(lib.kits.Length, 10, "kitler");
            foreach (var kit in lib.kits.Where(k => k != null))
                Assert.AreSame(lib.relay, RaidBoard3D.ObjectPrefab(lib, kit, Baskin.StationKind), kit.name);
            Assert.AreSame(lib.relay, RaidBoard3D.ObjectPrefab(lib, null, Baskin.StationKind), "kitsiz");
            Assert.AreSame(lib.relay, lib.Object(Baskin.StationKind, RaidPieceLibrary.Look.Damaged), "hasar görünüşü aynı model");
        }

        /// <summary>
        /// Tahta canı her eşitlemede Core'dan okur: oda açılınca (kayıttan dönüş) ve can değişip yeniden yayımlanınca (Geri al'ın yaptığı gibi
        /// hücreler kopyadan geri gelince) model canla aynı, canlandırmasız. Yıkılan istasyonun yerinde moloz kalmaz, kare boştur.
        /// </summary>
        [Test]
        public void Board_DrawsTheHealthItReads()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Corrigible/Scenes/Baskin.unity", OpenSceneMode.Additive);
            try
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                var sim = FacilityDeskKit.New();
                FacilityDeskKit.StartFirst(sim);
                live.OpenFacilityForValidation(sim);
                FacilityMovesTestKit.Republish(live);
                var B = live.State;
                var stations = Baskin.Stations(B).ToList();
                Assert.AreEqual(3, stations.Count, "üç istasyon");
                RaidStationLook Look(int x, int y) => board.ObjectPiece(x, y)?.GetComponent<RaidStationLook>();
                foreach (var s in stations)
                {
                    var look = Look(s.X, s.Y);
                    Assert.IsNotNull(look, "istasyon " + s.X + "," + s.Y + " yeni modelle");
                    Assert.AreEqual(RaidStationLook.RowOf(s.O.Hp, s.O.Max), look.Shown, "açılışta candan");
                }
                // Ekran ve büyük çanak kameraya bakar (PROMPT §1.3: yalnız hattın kök dönüşü ve GLB_kok'un 180°'si); kopan bölüm ekranda sağa düşer
                // (§2; 2 canda üst bölümün lambası 0,25, 1 canda orta bölümün ucu 0,34 sağa gider)
                var first = Look(stations[0].X, stations[0].Y);
                var cam = board.Camera.transform;
                float Facing(string mesh)
                {
                    var f = first.Standing.GetComponentsInChildren<MeshFilter>(true).Single(m => m.name == mesh);
                    var n = f.sharedMesh.normals.Aggregate(Vector3.zero, (sum, v) => sum + f.transform.TransformDirection(v));
                    return Vector3.Dot(n.normalized, -cam.forward);
                }
                Assert.Greater(Facing("cihaz_ekran"), 0.5f, "cihazın ekranı kameraya bakar");
                Assert.Greater(Facing("canak_buyuk_canak"), 0.5f, "büyük çanak kameraya bakar");
                Vector3 Lamp3() => first.Standing.GetComponentsInChildren<Transform>(true).Single(t => t.name == "lamba_3").position;
                first.Show(3, 3);
                Vector3 lamp3 = Lamp3(), hinge = first.Top.position;
                first.Show(2, 3);
                Assert.Greater(Vector3.Dot(Lamp3() - lamp3, cam.right), 0.15f, "2 can: üst bölüm ekranda sağa düşer");
                first.Show(1, 3);
                Assert.Greater(Vector3.Dot(first.Top.position - hinge, cam.right), 0.15f, "1 can: orta bölüm ekranda sağa düşer");
                FacilityMovesTestKit.Republish(live);
                Assert.AreEqual(RaidStationLook.RowOf(stations[0].O.Hp, stations[0].O.Max), first.Shown, "eşitleme Core'un canına döndürür");
                // Can değişir (vuruş), hücreler kopyadan geri gelir (Geri al), istasyon yıkılır: her yayımda model Core'la aynı
                var (sx, sy) = (stations[0].X, stations[0].Y);
                int max = stations[0].O.Max;
                var before = B.Clone();
                foreach (int hp in new[] { max - 1, 1, max })
                {
                    Baskin.CellAt(B, sx, sy).O.Hp = hp;
                    FacilityMovesTestKit.Republish(live);
                    Assert.AreEqual(RaidStationLook.RowOf(hp, max), Look(sx, sy).Shown, hp + " can");
                }
                Baskin.CellAt(B, sx, sy).O.Hp = 1; FacilityMovesTestKit.Republish(live);
                B.Cells = before.Clone().Cells;
                FacilityMovesTestKit.Republish(live);
                Assert.AreEqual(RaidStationLook.RowOf(Baskin.CellAt(B, sx, sy).O.Hp, max), Look(sx, sy).Shown, "Geri al: önceki can");
                Assert.IsTrue(Look(sx, sy).Standing.activeSelf);
                Baskin.CellAt(B, sx, sy).O = null;
                FacilityMovesTestKit.Republish(live);
                Assert.IsNull(board.ObjectPiece(sx, sy), "yıkılan istasyon kalkar");
                Assert.IsFalse(board.RubbleAt(sx, sy), "yerinde moloz yok, kare yürünebilir");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
