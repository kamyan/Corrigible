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
        [Tooltip("Yıkılan duvarın yerinde kalan alçak moloz (süs: RaidPiece ve çarpıştırıcı yok). Duvar hasarından beri (23 Aralık 2026) yalnız " +
                 "yıkığı (wallBroken) olmayan duvarda ve raf duvarında; kit sayfaları da çizer. Boşsa kırık dolap enkazı basık ölçekle.")]
        public GameObject wallRubble;

        [Header("Revizyon 3 model bağları")]
        public RaidModelMesh wallModel;
        [Tooltip("Duvar hasarı (23 Aralık 2026, SonSalter_DuvarHasari): düz duvarın ilk darbeden sonraki hâli (<duvar>_hasarli). Boşsa sağlam model " +
                 "ve çatlak çizgileri.")]
        public RaidModelMesh wallDamaged;
        [Tooltip("Düz duvarın ikinci darbeden (ya da gedikten) sonra karede kalan yıkığı (<duvar>_yikik); taş üstünde durur. Boşsa wallRubble.")]
        public RaidModelMesh wallBroken;
        [Tooltip("Ek5-I3 (Ek5-S175 b): düz duvarın kare başına rengi (TESSEL'in konteynerleri, EDDY'nin bavulları). Boşsa (form None) kitin tek rengi.")]
        public RaidTilePalette tilePalette;
        public RaidModelMesh isolatedModel;
        [Tooltip("Ayrık bloğun ilk darbeden sonraki hâli (isolatedModel'in _hasarli'si). Boşsa duvarın hasarlısı.")]
        public RaidModelMesh isolatedDamaged;
        [Tooltip("Ayrık bloğun yıkığı (isolatedModel'in _yikik'i). Boşsa duvarın yıkığı.")]
        public RaidModelMesh isolatedBroken;
        [Tooltip("EDDY'nin bavul kafesi (duvar3) üç hâliyle: sağlam, hasarlı, yıkık. Oyun tahtada çizmez (kitte duvar3 karosu yok); yalnız testler " +
                 "ve paketin tasarım kareleri okur (kit sayfaları duvar3'ü kartın modeliyle çizer). Kafesin oyundaki prefabı Rev3Raid/Wall3_sea.")]
        public RaidModelMesh wall3Model, wall3Damaged, wall3Broken;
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
        [Tooltip("Duvar renginin çarpanı (SonSalter_BaskinYenileme §1; raid_tokens board.kitTint, doğrusal, _BaseColor): koyu paftada duvar zeminden " +
                 "ayrılsın. Duvarın üç hâli, istif ve EDDY'nin kafesi.")]
        [Range(0, 1)] public float wallTint = 1;
        [Tooltip("Ayrık bloğun çarpanı (üç hâli). VERITY'de yalnız bu: siyah veri bloğu değişmez.")]
        [Range(0, 1)] public float isolatedTint = 1;
        [Tooltip("Köprünün çarpanı.")]
        [Range(0, 1)] public float bridgeTint = 1;
        [Tooltip("Kapılar tasarımın GLB kapıları: batı ve doğu kenarında yaw 90, kuzey ve güney kenarında 0 (kenara paralel), kenardan 0,42 " +
                 "dışarıda. Kapalıysa eski alçak kapının tablosu: yaw batı 0, doğu 180, kuzey 90, güney 270, " +
                 "kenardan 0,15 dışarıda (varsayılan kit: örnek tahta, Mars finali).")]
        public bool designDoorPose;

        /// <summary>Duvarın hâli: 0 sağlam, 1 hasarlı (ilk darbe), 2 yıkık (SonSalter_DuvarHasari §2; hâl Core'dan,
        /// <see cref="RaidTileMask.Dress.State"/>).</summary>
        public const int Intact = 0, Damaged = 1, Broken = 2;

        static bool Has(RaidModelMesh m) => m != null && m.mesh != null;

        /// <summary>
        /// Duvar türünün (düz ya da ayrık blok) bu hâldeki modeli. Ayrık bloğun modeli yoksa kitin düz duvarı (sağlamı gibi hasarlısı ve yıkığı da);
        /// hasarlısı yoksa sağlamı (çatlak çizgileri tahtada), yıkığı yoksa null (tahta <see cref="wallRubble"/>'ı ya da kütüphanenin molozunu koyar).
        /// </summary>
        public RaidModelMesh WallModel(bool isolated, int state)
        {
            bool iso = isolated && Has(isolatedModel);
            var intact = iso ? isolatedModel : wallModel;
            if (state == Intact) return intact;
            var model = state == Damaged ? (iso ? isolatedDamaged : wallDamaged) : (iso ? isolatedBroken : wallBroken);
            return Has(model) ? model : state == Damaged ? intact : null;
        }

        /// <summary>Kitin modelinin renk çarpanı (<see cref="RaidWallTint"/>); kitin olmayan modelde (raf) 1.</summary>
        public float TintOf(RaidModelMesh model)
        {
            if (!Has(model)) return 1;
            if (ReferenceEquals(model, isolatedModel) || ReferenceEquals(model, isolatedDamaged) || ReferenceEquals(model, isolatedBroken)) return isolatedTint;
            if (ReferenceEquals(model, bridgeModel)) return bridgeTint;
            return ReferenceEquals(model, wallModel) || ReferenceEquals(model, wallDamaged) || ReferenceEquals(model, wallBroken) || ReferenceEquals(model, pairModel)
                || ReferenceEquals(model, wall3Model) || ReferenceEquals(model, wall3Damaged) || ReferenceEquals(model, wall3Broken) ? wallTint : 1;
        }

        /// <summary>Duvar türünün hasarlı modeli var mı (yoksa ilk darbe sağlam modelin üstüne çatlak çizer).</summary>
        public bool HasDamaged(bool isolated) => Has(isolated && Has(isolatedModel) ? isolatedDamaged : wallDamaged);

        /// <summary>Modelin karedeki malzemeleri: düz duvarın üç hâli kare başına rengini (<see cref="tilePalette"/>) taşır, sağlamınkiyle
        /// aynı renk (SonSalter_DuvarHasari §2); öbür modeller kendi malzemeleriyle. Verilen dizi değişmez.</summary>
        public Material[] DressedMaterials(RaidModelMesh model, int x, int y)
        {
            if (model == null) return null;
            if (tilePalette == null || tilePalette.Empty || !Has(wallModel)) return model.materials;
            if (ReferenceEquals(model, wallModel)) return tilePalette.Dress(model.materials, x, y);
            if ((ReferenceEquals(model, wallDamaged) || ReferenceEquals(model, wallBroken)) && model.paletteSlots != null && model.paletteSlots.Length > 0)
                return tilePalette.DressSlots(model.materials, model.paletteSlots, wallModel.materials, x, y);
            return model.materials;
        }

        /// <summary>
        /// Yıkık duvarın modelini kurar (SonSalter_DuvarHasari §1–2): türün <c>_yikik</c>'i karenin ortasında (<paramref name="at"/>, zemin y = 0),
        /// dönmeden, ölçek 1, kare başına rengiyle; çarpıştırıcı yok. Renderer'ın gölge ve ışık ayarları <paramref name="template"/>'ten (duvar
        /// karosunun gövdesi). Yıkığı olmayan kitte null (çağıran eski molozu koyar). Tahta ve kit önizlemesi aynı yolu kullanır (kit sayfaları değişmedi, kitin molozunu çizer).
        /// </summary>
        public GameObject SpawnBroken(bool isolated, int x, int y, Transform parent, Vector3 at, Renderer template = null)
        {
            var model = WallModel(isolated, Broken);
            if (model == null) return null;
            var go = new GameObject("Breach rubble", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.identity);
            var renderer = go.GetComponent<MeshRenderer>();
            go.GetComponent<MeshFilter>().sharedMesh = model.mesh;
            renderer.sharedMaterials = DressedMaterials(model, x, y);
            RaidWallTint.Apply(renderer, TintOf(model));
            if (template != null)
            {
                go.layer = template.gameObject.layer;
                renderer.shadowCastingMode = template.shadowCastingMode;
                renderer.receiveShadows = template.receiveShadows;
                renderer.lightProbeUsage = template.lightProbeUsage;
                renderer.reflectionProbeUsage = template.reflectionProbeUsage;
                renderer.renderingLayerMask = template.renderingLayerMask;
            }
            return go;
        }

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
