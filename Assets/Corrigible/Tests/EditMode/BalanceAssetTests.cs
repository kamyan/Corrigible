using NUnit.Framework;
using UnityEditor;

namespace Corrigible.Tests
{
    /// <summary>Tek kip (kayıt 21): oyunun dengesi (Settings/BalanceConfig.asset) sahadaki sızmacıyla oynar (alan asset'te yoksa C#
    /// varsayılanı, varsa açık değer).</summary>
    public class BalanceAssetTests
    {
        [Test]
        public void Asset_InfiltratorFieldOn()
        {
            var config = AssetDatabase.LoadAssetAtPath<Corrigible.Game.BalanceConfig>("Assets/Corrigible/Settings/BalanceConfig.asset");
            Assert.IsNotNull(config, "Settings/BalanceConfig.asset");
            Assert.IsTrue(config.balance.infiltratorFieldEnabled);
            Assert.AreEqual("f18", Corrigible.Core.FacilityMaps.FingerprintFor(config.balance), "oyunun tesis izi (sürüm 18)");
        }

        /// <summary>
        /// Oyunun okuduğu asset C# varsayılanıyla alan alan aynıdır (testler <c>new Balance()</c> ile koşar, oyun asset'le); bilinçli
        /// iki fark: <c>liberationMapGen</c> (oyunda 1, üretilmiş harita) ve <c>eventFirstDay</c> (oyunda 5: ilk olay V.006; alansız eski kayıt 0
        /// okumalı). Denge değeri iki yerde birden değişir (GELISTIRME.md).
        /// </summary>
        [Test]
        public void Asset_EqualsCodeDefaults_ExceptMapGenAndFirstEvent()
        {
            var config = AssetDatabase.LoadAssetAtPath<Corrigible.Game.BalanceConfig>("Assets/Corrigible/Settings/BalanceConfig.asset");
            Assert.IsNotNull(config, "Settings/BalanceConfig.asset");
            var a = config.balance;
            var d = new Corrigible.Core.Balance();
            Assert.AreEqual(1, a.liberationMapGen, "oyun üretilmiş haritayla oynar");
            Assert.AreEqual(5, a.eventFirstDay, "yeni harekâtın ilk olağan olayı V.006'da");
            var diff = new System.Collections.Generic.List<string>();
            foreach (var f in typeof(Corrigible.Core.Balance).GetFields())
                if (f.Name != "liberationMapGen" && f.Name != "eventFirstDay" && !object.Equals(f.GetValue(a), f.GetValue(d)))
                    diff.Add(f.Name + " asset=" + f.GetValue(a) + " kod=" + f.GetValue(d));
            CollectionAssert.IsEmpty(diff, string.Join("; ", diff));
        }
    }
}
