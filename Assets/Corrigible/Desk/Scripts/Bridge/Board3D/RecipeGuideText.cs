using System;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Tarif sayfasının altındaki iki kısa yazı (25 Aralık 2026): eşya ne işe yarar (<see cref="Does"/>) ve nasıl kullanılır
    /// (<see cref="Use"/>). Açık, cevaba dönüşmüş ve kapalı sayfaların hepsinde yazar. Süreler denge değerlerinden okunur; saf: durum
    /// değiştirmez, RNG çekmez, komut yazmaz.
    /// </summary>
    public static class RecipeGuideText
    {
        /// <summary>Sayfanın "ne işe yarar"ı: süreler YZ'nin o türe karşı açtığı önlemle (Parazit, Kısa bağ) düşülür, baskındaki gibi.</summary>
        public static string Does(Simulation sim, string kind, string answer = null) =>
            Does(sim?.B, kind, answer, sim != null && sim.CounterLevel(kind == FacilityGear.Clamp ? FacilityCounters.Capture : FacilityCounters.Gadget) >= 1);

        /// <summary>Ne işe yarar. <paramref name="answer"/>: sayfa cevap tarifine dönüştüyse cevabın kimliği, yoksa null.
        /// <paramref name="countered"/>: süreyi kısaltan önlem açık mı (<see cref="Baskin.DeviceTurnsFor"/>, <see cref="Baskin.ClampTurnsFor"/>).</summary>
        public static string Does(Balance b, string kind, string answer = null, bool countered = false)
        {
            b = b ?? new Balance();
            switch (answer)
            {
                case FacilityGear.AnsSokum: return Loc.T("Levye gibi vurur ve iter; cıvatalı makineyi de yerinden söker.");
                case FacilityGear.AnsPiercer: return Loc.T("Bitişik duvarı yıkar; çift cidara daha az hak harcar.");
                case FacilityGear.AnsSteelWire: return Loc.T("Bitişik kareye engel kurar. Teli daha dayanıklıdır; kalas atışı da keser.");
            }
            int device = Math.Max(1, b.facilityDeviceTurns - (countered ? Math.Max(0, b.facilityJamTurns) : 0) + (answer == FacilityGear.AnsSpring ? Math.Max(0, b.facilitySpringTurns) : 0));
            switch (kind)
            {
                case "armor": return Loc.T("İlk 1 hasarı emer, sonra kırılır.");
                case "kit_tek": return Loc.T("Bitişik dolaba ağır vurur; bitişik makineye vurur ve onu bir kare iter.");
                case "kit_emp": return Loc.T("Düz hatta uzağa, engellerin üstünden vurur; çevresini iter. Hedef dolaba işlemez.");
                case "kit_ana": return Loc.T("Hattaki ilk makineye vurur ve yanına çeker; duvara takılırsa seni oraya atar.");
                case FacilityGear.Wire: return Loc.T("Bitişik kareye engel kurar. Tel yürüyüşü keser; kalas atışı da keser.");
                case FacilityGear.Charge: return Loc.T("Bitişik duvarı yıkar; molozu arkadaki kareye hasar verir.");
                case FacilityGear.Turret: return Loc.F("Her tur, hattındaki ilk makineye ateş eder. {0} tur çalışır.", device);
                case FacilityGear.Decoy: return Loc.F("Gönderdiğin yöne yürür; makineler onu ekipten sanır. {0} tur çalışır.", device);
                case FacilityGear.Winch: return Loc.F("Her tur, hattındaki ilk birimi ya da yükü kendine çeker. {0} tur çalışır.", device);
                case FacilityGear.Clamp:
                    return Loc.F("Bitişik makineyi {0} tur senin yapar. Bir kez kullanılır, sonra tükenir.",
                        Math.Max(1, b.facilityClampTurns - (countered ? Math.Max(0, b.facilityShortClampTurns) : 0) + (answer == FacilityGear.AnsRelay ? Math.Max(0, b.facilityRelayTurns) : 0)));
                case FacilityGear.Dog: return Loc.T("Baskına dördüncü birim girer: havlar, yük taşır. Ölmez; düşerse dinlenir.");
                default: return string.Empty;
            }
        }

        /// <summary>Nasıl kullanılır (cevap sayfasında temelinki).</summary>
        public static string Use(string kind)
        {
            switch (kind)
            {
                case "armor": return Loc.T("Kadrodaki birinin kartına bırak. Baskında kendiliğinden işler.");
                case "kit_tek": return Loc.T("Kadrodaki birine ver. Hedefin yanına yürü, Sabotaj kutusunu seç, kareye tıkla.");
                case "kit_emp": return Loc.T("Kadrodaki birine ver. EMP atışı kutusunu seç, en az iki kare ötedeki işarete tıkla.");
                case "kit_ana": return Loc.T("Kadrodaki birine ver. Kanca kutusunu seç, hattaki işaretli kareye tıkla.");
                case FacilityGear.Wire: return Loc.T("Kutusuna tıkla: önce tel, sonra kalas. Bitişik boş kareye kur; kalas daha çok hak harcar.");
                case FacilityGear.Charge: return Loc.T("Duvarın yanına yürü, kutusunu seç, duvara tıkla. Arkasında dost olmasın.");
                case FacilityGear.Turret: return Loc.T("Bitişik boş kareye kur; senden öteye bakar. Hattına önce dost girerse ateş etmez.");
                case FacilityGear.Decoy: return Loc.T("Bitişik boş kareye tıkla: o yöne yürür. Ekipten uzağa gönder.");
                case FacilityGear.Winch: return Loc.T("Bitişik boş kareye kur; senden öteye bakar. Dostu da çeker.");
                case FacilityGear.Clamp: return Loc.T("Makinenin yanına yürü, kutusunu seç, makineye tıkla. Sonraki tur onu sen oynatırsın.");
                case FacilityGear.Dog: return Loc.T("Kadrodaki birine ver. Köpeği seç: Havla makineleri ona çeker, Getir yükü aldırır.");
                default: return string.Empty;
            }
        }
    }
}
