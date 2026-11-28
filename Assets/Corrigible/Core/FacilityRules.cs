namespace Corrigible.Core
{
    /// <summary>
    /// Tesis şartlarının alt bayrakları (<see cref="FacilityMaps.EventFor"/>'un tek girdisi; plan önbelleğinin anahtarı). Her bayrak bir
    /// bölgenin <see cref="RegionDef.FacilityEvent"/>'ini açar; kapalıyken o bölge bugünkü olayını (<see cref="RegionDef.Event"/>) oynar.
    /// Aşama 12: na "katar", oc "yalpa". Bina şartları ilk aşama (KAPI-BELGELERI §B.9): cn "robotkol", sea "yuruyenyol"; ikinci aşama: in "kabin", me "varil"; üçüncü: af "oluk", eeu "bolme"; dördüncü: sa "kereste", ru "koridor"; beşinci: jk "istif". Yeni şart eklenince
    /// buraya bir bayrak ve <see cref="Allows"/>'a bir satır eklenir. Saf, değer türü.
    /// </summary>
    public readonly struct FacilityRules
    {
        public readonly bool Katar, Yalpa, RobotArm, Walkway, Cabin, Barrel, Trough, Flood, Lumber, Cold, Stack;

        /// <summary>İkinci, üçüncü, dördüncü ve beşinci aşamanın bayrakları (kabin, varil, oluk, su, kereste, koridor, istif) verilmezse açık sayılır.</summary>
        public FacilityRules(bool katar, bool yalpa, bool robotArm, bool walkway, bool cabin = true, bool barrel = true, bool trough = true, bool flood = true,
            bool lumber = true, bool cold = true, bool stack = true)
        {
            Stack = stack;
            Lumber = lumber;
            Cold = cold;
            Trough = trough;
            Flood = flood;
            Cabin = cabin;
            Barrel = barrel;
            Katar = katar;
            Yalpa = yalpa;
            RobotArm = robotArm;
            Walkway = walkway;
        }

        /// <summary>Bütün şartlar açık (oyunun varsayılanı).</summary>
        public static FacilityRules All => new FacilityRules(true, true, true, true, true, true, true, true, true, true, true);
        /// <summary>Bütün şartlar kapalı: her bölge bugünkü olayını oynar (aşama 11 planı).</summary>
        public static FacilityRules None => new FacilityRules(false, false, false, false, false, false, false, false, false, false, false);

        /// <summary>Harekâtın bayrakları (<see cref="Balance.facilityKatar"/>, <see cref="Balance.facilityYalpa"/>,
        /// <see cref="Balance.facilityRobotArm"/>, <see cref="Balance.facilityWalkway"/>, <see cref="Balance.facilityCabin"/>,
        /// <see cref="Balance.facilityBarrel"/>, <see cref="Balance.facilityTrough"/>, <see cref="Balance.facilityFlood"/>,
        /// <see cref="Balance.facilityLumber"/>, <see cref="Balance.facilityColdAisle"/>, <see cref="Balance.facilityStack"/>).</summary>
        public static FacilityRules Of(Balance b) =>
            b == null ? All : new FacilityRules(b.facilityKatar, b.facilityYalpa, b.facilityRobotArm, b.facilityWalkway, b.facilityCabin, b.facilityBarrel, b.facilityTrough, b.facilityFlood,
                b.facilityLumber, b.facilityColdAisle, b.facilityStack);

        /// <summary>Bu tesis şartı (<see cref="RegionDef.FacilityEvent"/>) açık mı.</summary>
        public bool Allows(string facilityEvent)
        {
            switch (facilityEvent)
            {
                case "katar": return Katar;
                case "yalpa": return Yalpa;
                case "robotkol": return RobotArm;
                case "yuruyenyol": return Walkway;
                case "kabin": return Cabin;
                case "varil": return Barrel;
                case "oluk": return Trough;
                case "bolme": return Flood;
                case "kereste": return Lumber;
                case "koridor": return Cold;
                case "istif": return Stack;
                default: return false;
            }
        }

        public bool Equals(FacilityRules o) => Katar == o.Katar && Yalpa == o.Yalpa && RobotArm == o.RobotArm && Walkway == o.Walkway && Cabin == o.Cabin && Barrel == o.Barrel && Trough == o.Trough && Flood == o.Flood && Lumber == o.Lumber && Cold == o.Cold && Stack == o.Stack;
    }
}
