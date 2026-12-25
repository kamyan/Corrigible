using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Baskın tahtasının parça kütüphanesini (bütün bölge kitleri, makineler, oda parçaları) bu sahneyle birlikte yükler ve bellekte tutar.
    /// DeskGame'de durur (baskına geçişte donma düzeltmesi, 23 Aralık 2026): kütüphane bellekte değilken Baskin.unity'nin ilk eklemeli
    /// yüklemesi ~2.500 dosyadan ~35.000 nesne okur ve yükleme kilidini ~0,8 sn tutar; editörde Game view bu kilidi bekler, HAT AÇILIYOR
    /// donar. Kütüphane önceden yüklüyse aynı yükleme ~3.300 nesne okur (~26 ms). Yük, masanın yüklenmesine düşer (menüden girişte siyah
    /// perdenin altında). Odanın ve menünün malzemesi sayılmaz (<c>RaidMaterialEnvKTests</c>).
    /// </summary>
    public sealed class RaidAssetPreload : MonoBehaviour
    {
        [SerializeField] RaidPieceLibrary library;

        public RaidPieceLibrary Library => library;

        public void Configure(RaidPieceLibrary pieces) => library = pieces;
    }
}
