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

        [Test]
        public void StationPiece_IsTheRelay()
        {
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>("Assets/Corrigible/Settings/RaidPieceLibrary.asset");
            Assert.IsNotNull(lib);
            Assert.AreSame(lib.relay, lib.Object(Baskin.StationKind), "telsiz istasyonu");
        }
    }
}
