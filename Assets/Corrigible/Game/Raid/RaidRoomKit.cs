using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Bina kiti (BASKIN-MEKANLARI Katman 3–5): baskın tahtasının duvar barikatı, kablo kanalının içi ve gedik molozu bölgenin
    /// binasına göre. Kurallı işaretler (kanalın kenar şeridi ve bakırı, kayar rafın el çarkı) kitten bağımsızdır; kit yalnız
    /// malzemeleri ve süsü değiştirir. Kiti köprü seçer (<see cref="RaidPieceLibrary.KitFor"/> → <see cref="RaidBoard3D.SetDress"/>);
    /// karolara <see cref="RaidTileSkin.Apply"/> giydirir. Boş bırakılan malzeme karonun varsayılan kitteki malzemesine düşer.
    /// Varlıklar <c>Assets/Corrigible/Settings/Kits/Kit_&lt;id&gt;.asset</c>.
    /// </summary>
    [CreateAssetMenu(menuName = "Corrigible/Raid Room Kit", fileName = "Kit_")]
    public sealed class RaidRoomKit : ScriptableObject
    {
        [Tooltip("Kitin kimliği: bölge kimliği (weu, eeu, me…) ya da varsayılan kit için \"default\".")]
        public string id = "default";
        [Tooltip("Bu kiti kullanan bölgeler (boşsa yalnız kimliğiyle aynı bölge).")]
        public string[] regions = new string[0];

        [Header("Duvar barikatı (Katman 3)")]
        [Tooltip("Blokların üst yüzü (ayrık blokta da).")]
        public Material wallTop;
        [Tooltip("Batı yüzü (kameranın gördüğü −X; doğu yüzü de bu).")]
        public Material wallWest;
        [Tooltip("Güney yüzü (kameranın gördüğü −Z; kuzey yüzü de bu).")]
        public Material wallSouth;
        [Tooltip("Ayrık blok (8 komşusunda duvar yok): kitin dik istifinin batı yüzü.")]
        public Material columnWest;
        [Tooltip("Ayrık bloğun güney yüzü.")]
        public Material columnSouth;
        [Tooltip("Komşu iki sabit duvarın arasındaki boşluğa köprü parçası girer (dizi tek yapı gibi okunur). Varsayılan kitte kapalı: " +
                 "eğitim ve örnek baskın bugünkü görünümle çizilir.")]
        public bool bridges = true;
        [Tooltip("Ek5-I5a (Ek5-S182): kuzey komşusuyla arasındaki köprü modeli dönmez; doğu köprüsünün yönünde, iki karenin sınırının ortasında durur. " +
                 "Yalnız EDDY'nin film köprüsü: tasarımın aBridge'i yönü okumaz (sk.js:440). Kapalıysa prefabın dönüşü (TESSEL, WAYPOINT, VERITY).")]
        public bool bridgeKeepsYaw;

        [Header("Kablo kanalı (Katman 4)")]
        [Tooltip("Göbeğin ve kolların oluk tabanı.")]
        public Material channelFloor;
        [Tooltip("Komşusu olmayan tek kanal karesinin (kitin kuyusu) tabanı.")]
        public Material wellFloor;
        [Tooltip("Ek5-G2b: tesisin kanalı (PROMPT_rev6_ek5 §7.0 'kanal' sütunu); düz dizinin boyunca tek parça (RaidChannelMesh).")]
        public RaidChannelStyle channelStyle;
        [Tooltip("Ek5-G2b: kanalın malzemeleri, tesisin kanal_3kare GLB'sindeki sırayla (yuva = malzeme dizini). Boşsa karo karo eski kanal.")]
        public Material[] channelMaterials = new Material[0];

        [Header("Gedik molozu (Katman 5)")]
        [Tooltip("Yıkılan duvarın yerinde kalan alçak moloz (süs: RaidPiece ve çarpıştırıcı yok). Boşsa kırık dolap enkazı basık ölçekle.")]
        public GameObject wallRubble;

        [Header("Revizyon 3 model bağları")]
        public RaidModelMesh wallModel;
        [Tooltip("Ek5-I3 (Ek5-S175 b): düz duvarın kare başına rengi (TESSEL'in konteynerleri, EDDY'nin bavulları). Boşsa (form None) kitin tek rengi.")]
        public RaidTilePalette tilePalette;
        public RaidModelMesh isolatedModel;
        public RaidModelMesh bridgeModel;
        [Tooltip("Eski sivil sunucunun kitteki modeli. Oyun çizmez: üç telsiz istasyonu bütün kitlerde aynı modeldir (RaidPieceLibrary.relay).")]
        public RaidPiece civilianModel;
        [Tooltip("Ek5-H2 (Ek5-S162 a): kitin kopya dolabı (\"spawner\"). Boşsa kütüphanenin ortak dolabı (RaidPieceLibrary.spawner). " +
                 "Bugün yalnız EDDY'de: kırmızı tarayıcı kabin (EDDY/kopya_kabini; PROMPT_rev6_ek5 :914).")]
        public RaidPiece spawnerModel;
        [Tooltip("Giriş satırındaki süs kapısı; oyun karesi veya çarpıştırıcısı değildir.")]
        public GameObject entryDoor;

        [Header("Ek 4 · E5 B4 (GLB kiti)")]
        [Tooltip("Komşu iki sabit duvarın (x yönünde çift) yerine çizilen iki karelik istif (S45; HEADWATER istif_2kare). Batı karede çizilir, " +
                 "doğu karenin gövdesi gizlenir; boşsa her kare kendi duvarı ve köprüsü.")]
        public RaidModelMesh pairModel;
        [Tooltip("Yalnız Baskin-ortamlari kit sayfası (Ek 4 evi; Ek5-S61 a): VERITY kutusunun kepengi (kapi_gecit). Oyun okumaz: tek odada " +
                 "ileri geçit yok. Boşsa sayfa çıkış, o da yoksa giriş kapısını çizer.")]
        public GameObject gateDoor;
        [Tooltip("Kaçışta odanın kapısı: tasarımın ÇIKIŞ'ı (VERITY kapi_cikis, yeşil lamba). Boşsa giriş kapısı.")]
        public GameObject exitDoor;
        [Tooltip("Kapılar tasarımın GLB kapıları: batı ve doğu kenarında yaw 90, kuzey ve güney kenarında 0 (kenara paralel), kenardan 0,42 " +
                 "dışarıda. Kapalıysa eski alçak kapının tablosu: yaw batı 0, doğu 180, kuzey 90, güney 270, " +
                 "kenardan 0,15 dışarıda (varsayılan kit: örnek tahta, Mars finali).")]
        public bool designDoorPose;

        /// <summary>Kit bu bölgenin mi (kimliği ya da bölge listesi).</summary>
        public bool Serves(string region)
        {
            if (string.IsNullOrEmpty(region)) return false;
            if (id == region) return true;
            if (regions != null) foreach (var r in regions) if (r == region) return true;
            return false;
        }
    }
}
