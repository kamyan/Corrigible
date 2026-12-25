using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskından komuta odasına geçen tek telsiz satırı (SonSalter_TelsizKonusmalari §7, "Üçümüz de çıktık. Eve dönüyoruz."). Baskın sahnesi
    /// kapanacağı için oda raporu dosyalanınca baskında yazılır (<c>RaidDataSource.CheckRoomEnd</c>); komuta odası dönüşte okur ve siler
    /// (<c>SiginakCrt.Depart</c>). Kayda yazılmaz: oyun kapanıp açıldıysa satır yoktur.
    /// </summary>
    public static class RadioHandoff
    {
        public static RadioLine Line;

        // Play'e girerken alan sıfırlanır (Enter Play Mode Options açık: domain yeniden yüklenmez)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Line = null;
    }
}
