using System.IO;
using System.Linq;
using Corrigible.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Portreler (20 Aralık 2026): on kurucunun ve altmış dört adayın hepsinin NPC296Portraits'tan basılmış kendi fotoğrafı vardır
    /// (<c>Desk/Data/Rev3/portreler.json</c>; men / women sprite'ları, <c>PortraitPhotoBaker</c>). İki kişi aynı yüzü taşımaz.
    /// </summary>
    public class ResidentPortraitTests
    {
        const string LibraryPath = "Assets/Corrigible/Desk/Data/Rev3/PortraitLibrary.asset";

        [Test]
        public void EveryPortraitedResident_HasATexture()
        {
            var lib = AssetDatabase.LoadAssetAtPath<PortraitLibrary>(LibraryPath);
            Assert.IsNotNull(lib, LibraryPath);
            var people = CandidateData.Founders.Concat(CandidateData.Names).ToList();
            CollectionAssert.AreEquivalent(people.Select(n => n.ToLowerInvariant()).ToArray(), lib.Entries.Select(e => e.key).ToArray(), "kitaplığın anahtarları = kurucular + adaylar");
            foreach (string name in people)
            {
                string key = PortraitLibrary.KeyOf(name);
                var tex = lib.TextureFor(key);
                Assert.IsNotNull(tex, name + ": portre dokusu yok");
                Assert.AreEqual("Assets/Corrigible/Desk/Art/Rev6/Portreler/portre_" + key + ".png", AssetDatabase.GetAssetPath(tex), name);
                Assert.AreEqual(key, Corrigible.Desk.Bridge.PlanningBoardSnapshotBuilder.PortraitKeyOf(name), name + ": kartın portre anahtarı kitaplığınkiyle aynı");
            }
        }

        [Test]
        public void EveryPerson_HasAFaceOfTheirOwn()
        {
            var map = (JObject)JObject.Parse(File.ReadAllText("Assets/Corrigible/Desk/Data/Rev3/portreler.json"))["people"];
            var sprites = map.Properties().Select(p => (string)p.Value).ToList();
            CollectionAssert.AllItemsAreUnique(sprites, "aynı yüz iki kişide");
            foreach (string s in sprites) StringAssert.IsMatch("^(men|man|women|woman)-", s, "yalnız men ve women sprite'ları");
        }
    }
}
