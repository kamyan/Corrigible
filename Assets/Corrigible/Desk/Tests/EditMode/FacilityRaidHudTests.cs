using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis baskınının HUD'u (aşama 3; Docs/TESIS-BASKINLARI-TASARIMI.md §3.3, §11.5): kapıdaki uzman seçilmez, donanımın
    /// tıklanan kutusu. Ek 5: antet ve görev formunun satırları (Ek5-B6b), ekip kartı (Ek5-E5a) ve
    /// EMRİ İLET'in GEÇ dalı (Ek5-E7; tek odada geçit yok, FacilitySingleRoomTests) HUD'dan kalktı, testleri de; son turun onayı <see cref="RaidConfirmPanelTests"/>'te (Ek5-E10).
    /// </summary>
    public class FacilityRaidHudTests
    {
        /// <summary>Çıkan ve düşen uzman seçilmez: tuşu yanıt vermez, kişi kartı açılmaz (Ek5-E5a: ekip kartları şeridi kalktı; kartlar soluk ve
        /// tıklanmazdı). Seçili uzman tahtadan çıkınca kart kapanır.</summary>
        [Test]
        public void OutAndFallen_CannotBeSelected_NoPersonCard()
        {
            var root = new GameObject("Çıkan uzman"); root.SetActive(false);
            try
            {
                var source = root.AddComponent<LiveRaidDataSource>();
                source.OpenForValidation(Baskin.Create(new RaidParams { Seed = 11 }));
                source.Select('T');
                Assert.AreEqual('T', source.Selected); Assert.IsNotNull(source.Current.UnitCard, "tahtadaki uzmanın kartı");

                var state = Baskin.Create(new RaidParams { Seed = 11 });
                Baskin.Unit U(char letter) => state.Units.First(u => Baskin.UnitTypes[u.Type].Short == letter.ToString());
                U('T').Out = true; U('E').Dead = true; U('E').Hp = 0;
                source.OpenForValidation(state);
                foreach (char letter in "TE")
                {
                    source.Select(letter);
                    Assert.AreNotEqual(letter, source.Selected, letter + " seçilmez"); Assert.IsNull(source.Current.UnitCard, letter + " kartı yok");
                }
                var team = source.Current.Team;
                Assert.IsTrue(team.First(t => t.Letter == 'T').Out); Assert.IsTrue(team.First(t => t.Letter == 'E').Down);
                source.Select('A');
                Assert.AreEqual('A', source.Current.UnitCard?.Letter, "öbür uzman seçilir");
            }
            finally { Object.DestroyImmediate(root); }
        }

        /// <summary>
        /// Ek5-E5a devri: donanımın çarpıştırıcısı (pano, çağrı anteni, vana) arkasındaki hiçbir karenin ortasını örtmez; yoksa tık ve üstüne gelme
        /// öndeki kareye gider (direk boyunca uzanan anten kutusu çaprazındaki kareyi kapatıyordu). Kendi kaidesinde ise vurulur.
        /// </summary>
        [TestCase("pano")]
        [TestCase("anten")]
        [TestCase("vana")]
        public void DevicePieces_LeaveTheTilesBehindClickable(string kind)
        {
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>("Assets/Corrigible/Settings/RaidPieceLibrary.asset");
            var piece = Object.Instantiate(lib.Object(kind), Vector3.zero, Quaternion.identity);
            try
            {
                Physics.SyncTransforms();
                var box = piece.GetComponentInChildren<Collider>(); var t = RaidTheme.Active;
                var look = Quaternion.Euler(t.Number("camera.eulerDeg[0]"), t.Number("camera.eulerDeg[1]"), 0) * Vector3.forward;
                bool Hits(Vector3 at) => box.Raycast(new Ray(at - look * 20, look), out _, 40);
                for (int x = -7; x <= 7; x++)
                    for (int z = -7; z <= 7; z++)
                        if (x != 0 || z != 0) Assert.IsFalse(Hits(new Vector3(x, 0, z)), $"{kind}: ({x}; {z}) ötedeki karenin ortasını örtüyor");
                Assert.IsTrue(Hits(new Vector3(0, .2f, 0)), kind + ": kaidesinden seçilir");
            }
            finally { Object.DestroyImmediate(piece.gameObject); }
        }

        [Test]
        public void DevicePieces_FallBackToTheCoolingUnit_NotTheCivilianServer()
        {
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>("Assets/Corrigible/Settings/RaidPieceLibrary.asset");
            Assert.IsNotNull(lib);
            Assert.AreSame(lib.relay, lib.Object(Baskin.StationKind), "telsiz istasyonu");
            foreach (var (kind, own, scale) in new[] { ("pano", lib.fusePanel, lib.fusePanelFallbackScale), ("anten", lib.antenna, lib.antennaFallbackScale), ("vana", lib.valve, lib.valveFallbackScale) })
            {
                if (own != null) { Assert.AreSame(own, lib.Object(kind), kind); Assert.AreEqual(Vector3.one, lib.FallbackScale(kind), kind); continue; }
                Assert.IsFalse(lib.HasOwnPiece(kind), kind);
                Assert.AreSame(lib.cooling, lib.Object(kind), kind + ": yedek parça soğutma ünitesi (sivil sunucu değil)");
                Assert.AreEqual(scale, lib.FallbackScale(kind), kind);
            }
        }
    }
}
