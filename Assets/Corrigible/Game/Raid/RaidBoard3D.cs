using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Corrigible.Core;
using Corrigible.Game.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Baskının 3D tahtası (Into the Breach tarzı izometrik görünüm). Kurallar Core'daki <see cref="Baskin"/>'de; bu bileşen
    /// durumu çizer, fareyle kare seçtirir ve bir hamlenin efekt listesini (<see cref="Baskin.Fx"/>) sırayla canlandırır.
    /// Kare (x, y) dünyada <see cref="W"/> konumundadır: x sağa-aşağı, y sola-aşağı (izometrik elmas).
    /// </summary>
    public sealed partial class RaidBoard3D : MonoBehaviour
    {
        /// <summary>Karoların ve vurguların çizildiği bilgi: baskın veri kaynağı hesaplar, tahta yalnızca gösterir.</summary>
        public sealed class Marks
        {
            public HashSet<int> Moves = new HashSet<int>(), Targets = new HashSet<int>(), Heal = new HashSet<int>(), Spawns = new HashSet<int>();
            /// <summary>Kopyalama niyetinin hedef kareleri: kesikli kahverengi hayalet halka (raid.js ghostWake), iğnesiz.</summary>
            public HashSet<int> Clones = new HashSet<int>();
            /// <summary>Ek5-H2 (Ek5-S163 a): kopya karesinin niyet türü (clone, build, seal); tasarımın hayaletinin modeli bundan
            /// (<see cref="CloneUnitType"/>).</summary>
            public Dictionary<int, string> CloneKinds = new Dictionary<int, string>();
            /// <summary>Düşman niyetinin ya da önizlenen hamlenin vuracağı kareler.</summary>
            public HashSet<int> Danger = new HashSet<int>();
            /// <summary>Önizlenen EMP'nin ya da patlamanın alanı.</summary>
            public HashSet<int> Area = new HashSet<int>();
            /// <summary>Önizlenen hamlenin iteceği makineler: canlı okları soluk (yeni yerinden vuracağı ok ayrıca çizilir).</summary>
            public HashSet<int> FadedUnits = new HashSet<int>();
            public HashSet<int> Spent = new HashSet<int>();
            /// <summary>Ek5-Y7a (Ek5-S183 b): baskın biterken sedyenin çıkardığı gövdeler (oda raporunda Body 2). Son nefes gibi tahtadan kalkmıştır,
            /// eşitleme parçalarını çizmez.</summary>
            public HashSet<int> Gone = new HashSet<int>();
            /// <summary>Salt sunum örneğinde başlangıçta kırık gelen dolaplar; canlı oyunda boş kalır.</summary>
            public HashSet<int> Rubble = new HashSet<int>();
            public int Selected = -1;
            /// <summary>Ek 4 · E5 B3b: veri kaynağının üzerine gelinen karesi (y*8+x; yoksa −1). Tasarımın işaretlerinde yürüyüş işaretinin
            /// yerine "üzerine gelinen", yetenek hedefinde "sıcak parantez" çizilir; bugünkü işaretlerde kullanılmaz.</summary>
            public int Hover = -1;
            /// <summary>İkmal görevinde kasa alındıysa çıkışlar (giriş kareleri) ve malzemeyi taşıyan birim; yoksa boş / −1.</summary>
            public HashSet<int> Exits = new HashSet<int>();
            public int Carrier = -1;
            public List<(int fx, int fy, int tx, int ty)> Arrows = new List<(int, int, int, int)>();
            /// <summary>Okun niyet türü (21 Aralık 2026): önizlemede itilen makinenin oku yeni karesinden çıkar, canlı niyetlerle eşleşmez; türü
            /// buradan okunur (havan yayı, yakın vuruşun eğrisi). Yoksa canlı niyetten, o da yoksa atış.</summary>
            public Dictionary<(int fx, int fy, int tx, int ty), string> ArrowKinds = new Dictionary<(int fx, int fy, int tx, int ty), string>();
            /// <summary>Sisli kareler (bu turun makine evresinde nişanlı ateş kesilir) ve önizlemede atılacak sis.</summary>
            public HashSet<int> Smoke = new HashSet<int>(), SmokePreview = new HashSet<int>();
            /// <summary>Sise ya da söndürme bulutuna kesilen niyetler: kesik ok kesildiği karede biter (cloud: buluta kesildi).</summary>
            public List<(int fx, int fy, int tx, int ty, string kind, bool cloud)> SmokedArrows = new List<(int, int, int, int, string, bool)>();
            /// <summary>Bölge olayının katmanı (<see cref="Baskin.Hazards"/>; yetenek önizlemesinde hamleden sonraki hâli); olay yoksa
            /// null ya da boş.</summary>
            public Baskin.HazardView Hazards;
            /// <summary>Tesis odasının kâğıt etiketleri (kare anahtarı, yazı: MENFEZ, KEPENK, YÜK, KİLİTLİ…); yalnız üstüne gelinen karede
            /// görünür (Ek5-D1b). Kapının adı burada değil, tabelasındadır (Ek5-C5). Örnek tahtada (Room null) köprü bunu hiç doldurmaz:
            /// boş kalır, etiket kurulmaz.</summary>
            public List<(int key, string text)> Notes = new List<(int, string)>();
            /// <summary>Tesis odası: kurulu pusuların kareleri (y*8+x; kitlerin menzili, <see cref="Baskin.AmbushTiles"/>): karo boyası. Örnek
            /// tahtada boş.</summary>
            public HashSet<int> Ambush = new HashSet<int>();
            /// <summary>Tesis odası: yerdeki yükün karesi (y*8+x); yoksa −1.</summary>
            public int Cargo = -1;
            /// <summary>Hamle kipinde odak karesi (sırtlanacak gövde, iki kişilik iş; y*8+x); yoksa −1.</summary>
            public int Focus = -1;
            /// <summary>Tesis odası (aşama 9): ayaktaki taret ve vinçlerin hatları, kurulduğu kareden hattın son karesine (kind "taret" /
            /// "vinc"; hit: hattın vuracağı ya da çekeceği ilk kare y*8+x, yoksa −1). Örnek tahtada boş.</summary>
            public List<(int fx, int fy, int tx, int ty, string kind, int hit)> Devices = new List<(int, int, int, int, string, int)>();
            /// <summary>Yemlerin bir sonraki evredeki yolu (kare anahtarları, ilk kare yemin karesi). Boş: yem yok.</summary>
            public List<int[]> DecoyPaths = new List<int[]>();
            /// <summary>Havlayan köpeklerin erim kareleri (y*8+x): karo boyası.</summary>
            public HashSet<int> Bark = new HashSet<int>();
            /// <summary>Uzman olmayan ekip birimlerinin etiket adı (aygıtta kalan tur, köpekte KÖPEK, tutsakta kalan tur); urgent: kırmızı
            /// mürekkep (tutsağın son turu). Köprü yazar; uzmanda ve örnek tahtada boş (uzmanın etiketinde kişinin adı).</summary>
            public Dictionary<int, (string text, bool urgent)> Tags = new Dictionary<int, (string, bool)>();
        }

        [SerializeField] RaidPieceLibrary lib;
        [SerializeField] Camera cam;
        [SerializeField] Transform tilesRoot;
        [SerializeField] Transform piecesRoot;
        [SerializeField] Transform marksRoot;
        [Header("Ek 4 · E5 B3: çelik pafta ve tasarımın yer işaretleri")]
        [Tooltip("Çelik pafta (plakalar, derzler, gövde). Atanırsa zemin karolarının görüntüsü kapanır (çarpıştırıcılar kalır), kanal kareleri " +
                 "paftada delik olur ve kenar harfleri GLB'den gelir. Boşsa bugünkü karolar ve kenar yazıları.")]
        [SerializeField] RaidSteelBoard steelBoard;
        [Tooltip("Tasarımın yer işaretleri ve yolu (birim; raid_tokens marks.rev6, marks.path). Malzemeler eksikse bugünkü px'li işaretler.")]
        [SerializeField] RaidDesignMarks designMarks = new RaidDesignMarks();
        [Tooltip("Ek5-G4b: tesis şartlarının kare işaretleri dokulu düzlemlerle (rules.marks; e5_sart_isaret, harfler Plex Mono 700). Malzeme ya da " +
                 "harf fontu boşsa bugünkü vektör çizim (yedek).")]
        [SerializeField] RaidRuleMarks ruleMarks = new RaidRuleMarks();
        [Header("Masa maketi / dünya etiketleri")]
        [SerializeField] Material ghostMaterial;
        [SerializeField] TMP_FontAsset handFont;
        [SerializeField] Material handLabelMaterial;
        [Tooltip("Dünya kâğıtları için TMP Overlay shader'ı; player build'de shader referansını korur.")]
        [SerializeField] Shader worldLabelShader;
        [Tooltip("Sade tahta: ekran etiket prefab'ı atanırsa can sayıları yerine noktalar çizilir.")]
        [SerializeField] RaidScreenLabel screenLabelPrefab;
        [SerializeField] Canvas screenLabelCanvas;
        /// <summary>Sonuç kartında (S7) tahtanın etiketleri ve sıra kutuları gizli: karartılmış tahtada yalnız spot.</summary>
        public bool LabelsHidden
        {
            get => screenLabelCanvas != null && !screenLabelCanvas.enabled;
            set
            {
                if (screenLabelCanvas != null && screenLabelCanvas.enabled == value) screenLabelCanvas.enabled = !value;
                // Ek 4 · E5 B5: niyet okları etiketlerle birlikte gizlenir (sonuç kartı)
                if (intentLayer != null) intentLayer.Hidden = value;
            }
        }
        /// <summary>Etiketlerin odağı (Ek 5; <see cref="RaidLabelFocus"/>). Köprü değişince verir; etiketlerin görünürlüğü
        /// (PROMPT_rev6_ek5.md §3.6) o an ve her <see cref="Sync"/>'in sonunda bu değerden okunur (<see cref="ApplyLabelFocus"/>).</summary>
        public RaidLabelFocus LabelFocus { get; private set; }
        public void SetLabelFocus(RaidLabelFocus focus) { LabelFocus = focus; ApplyLabelFocus(); }
        [SerializeField, Min(.1f)] float markScale = 1;
        [SerializeField] Color paperColor = new Color(0.984f, 0.969f, 0.925f);
        [SerializeField] Color verifiedColor = new Color(0.102f, 0.278f, 0.537f);
        [SerializeField] Color graphiteColor = new Color(0.118f, 0.106f, 0.086f);
        [SerializeField] Color highlighterColor = new Color(0.961f, 0.863f, 0.388f, 0.95f);
        [Tooltip("Düşman turunda bir adımın süresi (saniye).")]
        [SerializeField, Min(0.05f)] float stepTime = 0.32f;
        [Header("Makinelerin yer değiştirmesi (tur sonu)")]
        [Tooltip("Robot yeni yerine yürürken kare başına süre (saniye).")]
        [SerializeField, Min(0.05f)] float machineStepSeconds = 0.16f;
        [Tooltip("İki robotun yürüyüşü arasındaki duraklama (saniye).")]
        [SerializeField, Min(0)] float machinePauseSeconds = 0.08f;
        [Tooltip("Bütün yürüyüşlerin üst sınırı (saniye); aşılırsa adımlar kısalır, en az machineMinStepSeconds.")]
        [SerializeField, Min(0.5f)] float machineMovesMaxSeconds = 3f;
        [SerializeField, Min(0.03f)] float machineMinStepSeconds = 0.1f;
        [Tooltip("Her karede robotun küçük sıçraması (dünya birimi).")]
        [SerializeField, Min(0)] float machineStepHop = 0.1f;
        [Tooltip("Pafta kenarındaki kare harf ve sayılarının boyu.")]
        [SerializeField, Min(0.1f)] float coordinateSize = 2.2f;
        [Header("Ek 4 · E5 B5: çelik etiketler ve niyet katmanı")]
        [Tooltip("Saldırı, kalkan ve kopya niyetlerinin ekran katmanı (Screen Space Overlay, sıra 9; raid_tokens intents.ek5). Atanırsa ve etiketler " +
                 "çelikse bu türlerin 3B oku ve gölgesi çizilmez (renderer kapalı; veri ve sunum evreleri aynı), ok bu katmanda çizilir.")]
        [SerializeField] RaidIntentLayer intentLayer;
        [Tooltip("Çelik etiketlerin bağlantı noktaları ve tepeler (raid_tokens labels.ek5.anchors; tasarımın TOP'u).")]
        [SerializeField] RaidLabelPlacement labelPlacement = new RaidLabelPlacement();

        public event Action<int, int> TileClicked;
        public event Action<(int x, int y)?> HoverChanged;
        /// <summary>Oynamaya başlayan efekt, tam efekt listesindeki sırası ve tam listenin uzunluğu (bölünmüş evrede de; <see cref="Animate"/>).</summary>
        public event Action<Baskin.Fx, int, int> EffectPlaying;
        public bool Busy { get; private set; }
        public bool InputEnabled { get; set; } = true;
        public bool FastMachines { get; set; }
        public float MachineDelay { get; set; }
        (int x, int y)? externalHover;
        /// <summary>Ekip kartı üstüne gelme işareti; UI seçimi ya da simülasyonu değiştirmez.</summary>
        public void SetExternalHover((int x, int y)? tile) => externalHover = tile;
        public Camera Camera => cam;

        RaidRoomKit kit;
        /// <summary>Tahtanın bina kiti (köprü <see cref="SetDress"/> ile verir); verilmediyse varsayılan kit, kütüphane yoksa null.</summary>
        public RaidRoomKit Kit => kit != null ? kit : lib != null ? lib.defaultKit : null;
        /// <summary>Çelik pafta (Ek 4 · E5 B3a; yoksa null).</summary>
        public RaidSteelBoard SteelBoard => steelBoard;
        /// <summary>Tasarımın yer işaretlerinin değerleri (Ek 4 · E5 B3b).</summary>
        public RaidDesignMarks DesignMarks => designMarks;
        /// <summary>Tasarımın yer işaretleri çiziliyor mu (malzemeler tam ve tahta kuruldu); testler ve köprü okur.</summary>
        public RaidDesignMarkLayer DesignLayer => design;
        /// <summary>Şart işareti düzlemlerinin değerleri (Ek5-G4b).</summary>
        public RaidRuleMarks RuleMarks => ruleMarks;
        /// <summary>Şart işaretleri düzlemle mi çiziliyor (malzeme ve font bağlı, tahta kuruldu; değilse null ve vektör çizim); testler okur.</summary>
        public RaidRuleMarkLayer RuleMarkLayer => ruleLayer;
        /// <summary>Zemin örtüleri çiziliyor mu (Ek5-G5; kütüphanenin <see cref="RaidPieceLibrary.floorOverlays"/>'ı tam, tahta kuruldu; değilse
        /// null: buz ve kenar vektör, vinç örtüsüz); testler okur.</summary>
        public RaidFloorOverlayLayer FloorOverlayLayer => floorLayer;

        /// <summary>
        /// Kart durumunun zemin örtüleri (Ek5-G5; sarı-siyah hat, Ek5-S39 (a): oyunun verisinde yok, kartı kuran yükleyici yazar). Sonraki
        /// <see cref="Sync"/>'te çizilir; <see cref="Build"/> boşaltır. null ya da boş: kart örtüsü yok.
        /// </summary>
        public void SetCardFloor(IEnumerable<RaidFloorOverlays.Card> cards)
        {
            cardFloor.Clear();
            if (cards != null) cardFloor.AddRange(cards.Where(c => c != null));
        }

        /// <summary>
        /// Rehberin gösterdiği kare (tasarımın <c>isaret_guide</c>'ı) ve sağ köşesindeki sarı sekme (tasarımın tab'ı, R01; Ek 5 · Ek5-D6).
        /// <paramref name="label"/> o dildeki yazı; boşsa yalnız kare işareti. null kare ikisini de kaldırır. Rehber her karede çağırır:
        /// değişmeyen kare ve yazı bir şey yapmaz. Simülasyona ve tıklamaya dokunmaz.
        /// </summary>
        public void SetGuideTile((int x, int y)? tile, string label = null)
        {
            if (!(tile is (int gx, int gy) && InBoard(gx, gy))) { tile = null; label = null; }
            if (guideTile == tile && guideText == label) return;
            guideTile = tile; guideText = label;
            RefreshDesign();
            if (cam == null || marksRoot == null) return;
            DropLabels(l => l.rule == LabelRule.Guide);
            SyncGuideTab();
            ApplyLabelFocus();
        }

        /// <summary>Rehber sekmesinin ekrandaki kutusu (piksel, y yukarı); görünmüyorsa null. Rehberin notu buna da değmesin diye.</summary>
        public Rect? GuideTabBounds => guideTab != null && guideTab.gameObject.activeSelf ? guideTab.ScreenBounds : (Rect?)null;

        /// <summary>
        /// Bina kitini seçer; tek giriş noktası köprüdür (<c>RaidDataSource.OpenState</c>, <see cref="Build"/>'den önce). Harekât baskını
        /// (MapSeed ≠ 0) bölgesinin kitini, MapSeed 0 (örnek baskın) varsayılan kiti alır; <paramref name="force"/>
        /// <paramref name="region"/>'ı kit kimliği sayar (editördeki kitOverride: MapSeed 0'da da o kit). Tahta Params okumaz.
        /// </summary>
        public void SetDress(string region, uint mapSeed, bool force = false)
        {
            kit = lib == null ? null : force ? lib.KitById(region) : lib.KitFor(region, mapSeed);
        }

        public const float TileTop = 0f;
        public static Vector3 W(float x, float y) => new Vector3(x - 3.5f, TileTop, 3.5f - y);
        static int Key(int x, int y) => y * Baskin.N + x;

        readonly Dictionary<int, RaidPiece> units = new Dictionary<int, RaidPiece>();
        readonly Dictionary<int, RaidPiece> objects = new Dictionary<int, RaidPiece>();
        readonly Dictionary<int, GameObject> rubble = new Dictionary<int, GameObject>();
        /// <summary>Çatlak duvarlar (21 Aralık 2026, Core Baskin.WallHits.cs): itilen makinenin ilk vuruşu düz duvarı çatlatır; kırık çizgiler
        /// duvar modelinin üstünde ve zemine bakan yan yüzlerinde (can çubuğu yok). Kök karo nesnesinin çocuğu; Faces açık yüzlerin maskesi.</summary>
        readonly Dictionary<int, (GameObject Root, int Faces)> cracks = new Dictionary<int, (GameObject Root, int Faces)>();
        /// <summary>Karedeki duvarın çatlak çizgileri kurulu mu (testler).</summary>
        public bool CrackAt(int x, int y) => cracks.TryGetValue(Key(x, y), out var c) && c.Root != null;
        /// <summary>Karede duvar karosu kurulu mu (testler).</summary>
        public bool TileIsWall(int x, int y) => walls[Key(x, y)];
        /// <summary>Yanan yığınların kül izleri (Ek5-G2a): enkaz değil, yerdeki iz.</summary>
        readonly Dictionary<int, GameObject> ashes = new Dictionary<int, GameObject>();
        /// <summary>Tesis kurallarının nesneleri (Ek5-G2a): oluk, havuz, bant, bulut, meme, asansör, konteyner. Her kurulumda yeniden.</summary>
        RaidRuleModels rules;
        /// <summary>Kural nesneleri (testler; tahta kurulmadıysa null).</summary>
        public RaidRuleModels RuleModels => rules;
        readonly Renderer[] tint = new Renderer[64];
        readonly GameObject[] frames = new GameObject[64];
        readonly GameObject[] spawnMarks = new GameObject[64];
        readonly GameObject[] modelMoves = new GameObject[64], modelHits = new GameObject[64], modelClones = new GameObject[64];
        public GameObject EntryDoor { get; private set; }
        /// <summary>Duvar kareleri ve vurgulu kareler (yürüme, hedef): tıklamanın hangi kareye düşeceği.</summary>
        readonly bool[] walls = new bool[64];
        /// <summary>Karo nesneleri ve türleri: Madenci duvarı yıkınca (ya da geri alınınca) karo durumdan yeniden kurulur.</summary>
        readonly GameObject[] tileObjects = new GameObject[64];
        readonly string[] tileKinds = new string[64];
        /// <summary>Karoların giydirmesi (duvar ve kanal prefab'larında; zeminde null): komşu maskesi <see cref="RaidTileMask"/>'tan.</summary>
        readonly RaidTileSkin[] tileSkins = new RaidTileSkin[64];
        readonly Dictionary<int, GameObject> breaches = new Dictionary<int, GameObject>();
        /// <summary>Duvar hasarı (SonSalter_DuvarHasari §2): karenin kurulumdaki duvar türü (ayrık blok, çift, raf). Baskın kurulurken
        /// (<see cref="Build"/>) seçilir, sonra değişmez (komşusu yıkılan blok ayrık bloğa dönmez); sonradan duvar olan kare (kayan raf) ilk
        /// giydirmesinde alır.</summary>
        readonly (bool Isolated, int Pair, bool Shelf)?[] setupTypes = new (bool, int, bool)?[64];
        /// <summary>Canlandırma sırasında tahtanın gösterdiği darbeler: vuruşu henüz oynamamış duvar eski hâlinde kalır (<see cref="Animate"/>
        /// başlarken karolardan alınır, vuruş oynayınca ilerler). <see cref="Sync"/> ve <see cref="Build"/> bırakır: hâl yine Core'dan.</summary>
        readonly int[] heldHits = new int[64];
        bool holdHits;
        /// <summary>Karo nesnesinin kurulduğu yer (tilesRoot'a göre): ilk darbenin itmesi buraya oturur.</summary>
        readonly Vector3[] tileHome = new Vector3[64];
        /// <summary>Karede gösterilen duvar hâli (testler): duvar karosunda 0 sağlam, 1 hasarlı; yıkık duvarın yerinde (gedik molozu ya da
        /// yıkık model) 2; ikisi de yoksa −1.</summary>
        public int WallStateAt(int x, int y)
        {
            int k = Key(x, y);
            if (walls[k] && tileSkins[k] != null) return tileSkins[k].AppliedState;
            return breaches.TryGetValue(k, out var b) && b != null ? RaidRoomKit.Broken : -1;
        }
        /// <summary>Duvar karosunun gövdesindeki model (testler; karo yoksa ya da Revizyon 1 kutusuysa null).</summary>
        public RaidModelMesh WallModelAt(int x, int y) => tileSkins[Key(x, y)] != null ? tileSkins[Key(x, y)].AppliedModel : null;
        /// <summary>Yıkık duvarın yerindeki nesne (testler; yoksa null).</summary>
        public GameObject BreachAt(int x, int y) => breaches.TryGetValue(Key(x, y), out var b) ? b : null;
        readonly List<RaidWorldLabel> smokeLabels = new List<RaidWorldLabel>();
        /// <summary>Tesis odasının kâğıt etiketleri (<see cref="Marks.Notes"/>): tembel havuz, artan gizlenir.</summary>
        readonly List<RaidWorldLabel> noteLabels = new List<RaidWorldLabel>();
        /// <summary>Bölge olayının katmanı (<see cref="SyncHazards"/>): tembel havuzlar; her Sync baştan dağıtır, artanı gizler.</summary>
        readonly List<Renderer> hazardFills = new List<Renderer>();
        readonly List<RaidArrow> hazardMarks = new List<RaidArrow>(), hazardStrokes = new List<RaidArrow>();
        readonly List<RaidWorldLabel> hazardLabels = new List<RaidWorldLabel>();
        /// <summary>Titreyen işaretler (alev almış gaz, çökecek tavan, kapanacak geçit…): Update ölçeklerini oynatır.</summary>
        readonly List<Transform> hazardPulse = new List<Transform>();
        /// <summary>Çizilen olay katmanı (tür, kare, nesne): canlandırma dağılan bulutu, boşalan gazı Sync'i beklemeden söndürür.</summary>
        readonly List<(string kind, int key, GameObject go)> hazardShown = new List<(string, int, GameObject)>();
        int hazardFillsUsed, hazardMarksUsed, hazardStrokesUsed, hazardLabelsUsed;
        readonly HashSet<int> pickable = new HashSet<int>();
        readonly RaycastHit[] hits = new RaycastHit[16];
        static readonly Comparer<RaycastHit> ByDistance = Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));
        readonly RaidArrow[] moveFrames = new RaidArrow[64], dangerFrames = new RaidArrow[64], repairFrames = new RaidArrow[64];
        readonly RaidArrow[] moveHatches = new RaidArrow[64], dangerHatches = new RaidArrow[64], wakeRings = new RaidArrow[64], ghostRings = new RaidArrow[64], exitFrames = new RaidArrow[64];
        readonly Dictionary<int, RaidWorldLabel> hpLabels = new Dictionary<int, RaidWorldLabel>();
        /// <summary>Makinelerin eşitlemedeki niyet sırası (niyeti silinmiş makine dahil); makine evresinde sırası geçenler buradan bulunur.</summary>
        readonly Dictionary<int, int> machineOrder = new Dictionary<int, int>();
        readonly Dictionary<int, RaidWorldLabel> orderLabels = new Dictionary<int, RaidWorldLabel>(), stateLabels = new Dictionary<int, RaidWorldLabel>();
        readonly Dictionary<int, RaidArrow> downMarks = new Dictionary<int, RaidArrow>();
        readonly List<RaidWorldLabel> paperLabels = new List<RaidWorldLabel>();
        /// <summary>Açık hasar kutuları (Ek 5 · Ek5-D4): birimin kimliği ya da nesnenin −kare − 1'i.</summary>
        readonly Dictionary<int, RaidWorldLabel> damageBoxes = new Dictionary<int, RaidWorldLabel>();
        // ---------- Ek 5 (Ek5-D1b): her etiket kendi kuralıyla (PROMPT_rev6_ek5.md §3.6; RaidLabelFocus). Sync etiketi yazar ve kuralıyla
        // kaydeder; odak değişince yalnız görünürlük yeniden okunur. Kaydı silinen etiket (düşen birim, sönen olay, uygulanan niyet) sonraki
        // Sync'e dek hiçbir odakta açılmaz. Niyet okları ve rozetleri, önizlemenin yazıları ve efekt yazıları kurala girmez.
        /// <summary>Etiketin kuralı: ekip biriminin etiketi; makinenin etiketi; makinenin sıra kutusu; yer (nesne, sis, not, olay); rehber sekmesi.</summary>
        enum LabelRule { Pawn, Machine, Order, Place, Guide }
        /// <summary>Kayıtlı etiketler; bir birimin etiketleri art arda durur (kenara birlikte kıstırılır). lift: birimin etiketinin çapası, parçasının
        /// kökünden (yürürken ve itilirken korunur; yer etiketinde 0).</summary>
        readonly List<(RaidWorldLabel label, LabelRule rule, int unit, int x, int y, Vector3 lift)> labelRules = new List<(RaidWorldLabel, LabelRule, int, int, int, Vector3)>();
        /// <summary>Bu turda uyanan (gelen) makineler: UYANDI yazısı sıra kutusunun solunda.</summary>
        readonly HashSet<int> wokeUnits = new HashSet<int>();
        /// <summary>Test erişimcisi: şu an görünen kayıtlı etiketler (havuzdaki adı, birimi ya da 0, karesi).</summary>
        public IEnumerable<(string name, int unit, int x, int y, RaidWorldLabel label)> VisibleLabels =>
            labelRules.Where(l => l.label != null && l.label.gameObject.activeSelf).Select(l => (l.label.name, l.unit, l.x, l.y, l.label));
        /// <summary>
        /// Rev6 Aşama 1 · şart stilleri (RaidTheme'in rules.* dalı; köprü <c>RaidDataSource</c> verir). Tesis şartlarının (13 kural)
        /// işaret, etiket ve efekt renkleri yalnız buradan gelir. Null (editör önizlemesi, temasız test) ya da kural temada yoksa ve
        /// örnek tahtanın eski olaylarında (<see cref="RaidRuleStyle.RuleKeyForEvent"/> null) eski renkler (<see cref="RaidPieceLibrary"/>
        /// hazard* yedekleri) kullanılır. Desen ve glif adları stilde taşınır, çizimi Aşama 5'tir.
        /// </summary>
        public IRaidRuleStyles RuleStyles { get; set; }
        /// <summary>Çizilen olay katmanının olayı (<see cref="Baskin.HazardView.Event"/>; SyncHazards yazar).</summary>
        string hazardEvent;
        readonly List<Mesh> effectMeshes = new List<Mesh>();
        readonly Dictionary<int, Baskin.IntentView> shownIntents = new Dictionary<int, Baskin.IntentView>();
        readonly Dictionary<int, RaidArrow> intentArrowByUnit = new Dictionary<int, RaidArrow>();
        /// <summary>Ek 4 · E5 B5: niyeti ekran katmanında çizilen makinenin oku (birim → katmandaki sıra).</summary>
        readonly Dictionary<int, int> intentOverlay = new Dictionary<int, int>();
        /// <summary>Sise ya da buluta kesilen niyetin soluk oku (makinenin karesi → katmandaki sırası).</summary>
        readonly Dictionary<int, int> cutOverlay = new Dictionary<int, int>();
        /// <summary>Ek 4 · E5 B5: etiketler çelik mi (ekran etiketi prefab'ı çelik görünüşte).</summary>
        public bool SteelLabels => screenLabelPrefab != null && screenLabelPrefab.Steel;
        /// <summary>Niyet oklarının ekran katmanı (Ek 4 · E5 B5, Ek 5 · Ek5-D3; yoksa null).</summary>
        public RaidIntentLayer IntentLayer => intentLayer;
        /// <summary>Çelik etiketlerin bağlantı noktaları (Ek 5 · Ek5-D2b).</summary>
        public RaidLabelPlacement LabelPlacement => labelPlacement;
        /// <summary>Niyeti ekran katmanında çizilen birimler ve katmandaki sıraları (testler).</summary>
        public IReadOnlyDictionary<int, int> IntentOverlay => intentOverlay;
        /// <summary>Ekran katmanında çizilen niyet türü: saldırılar, kalkan, kopya ve montajcının kurması (Ek 5 · Ek5-D3, Ek5-D5); onarım, mühür ve
        /// patlama 3B'de kalır (tasarımda karşılıkları yok).</summary>
        public static bool OverlayKind(string kind) => kind != "seal" && kind != "repair" && kind != "blast";
        RaidArrow selectionFrame;
        Renderer selectionFill;
        RaidArrow activeIntentHighlight;
        GameObject hoverFrame;
        // ---------- Ek 4 · E5 B3b: tasarımın yer işaretleri (designMarks hazırsa; yoksa null ve bugünkü işaretler). Sync'in işaret kümeleri
        // burada tutulur: üzerine gelme değişince (Update) ve rehber karesi verilince yeniden çizilir.
        RaidDesignMarkLayer design;
        // Ek5-G4b: şart işareti düzlemleri (ruleMarks hazırsa; yoksa null ve DrawRuleHazard'ın vektör çizimi)
        RaidRuleMarkLayer ruleLayer;
        // Ek5-G5: zemin örtüleri (kütüphanenin floorOverlays'i hazırsa; yoksa null) ve kart durumunun örtüleri (SetCardFloor)
        RaidFloorOverlayLayer floorLayer;
        readonly List<RaidFloorOverlays.Card> cardFloor = new List<RaidFloorOverlays.Card>();
        readonly HashSet<int> dWalk = new HashSet<int>(), dTarget = new HashSet<int>(), dBrackets = new HashSet<int>(), dGate = new HashSet<int>(),
            dIncoming = new HashSet<int>(), dRings = new HashSet<int>(), dArea = new HashSet<int>();
        // Ek5-H2 (Ek5-S163 a): kopya niyetinin hedefleri (tasarımın hayaleti: kesik halka + saydam model; model kare başına, türüyle)
        readonly HashSet<int> dGhost = new HashSet<int>();
        readonly Dictionary<int, (string type, GameObject model)> cloneGhosts = new Dictionary<int, (string, GameObject)>();
        // 22 Aralık 2026: saldırıda uyanma karesinde (boşken) doğacak robotun kırmızı saydam hayaleti; halka altında kalır
        readonly HashSet<int> dWake = new HashSet<int>();
        readonly Dictionary<int, GameObject> wakeGhosts = new Dictionary<int, GameObject>();
        /// <summary>Uyanma hayaletinin malzemesi: bütün tahtaların ortak tek kopyası (düzenleme modunda OnDestroy çalışmadığından tahta başına
        /// kopya birikirdi); kaynak malzeme ya da renk değişince yenilenir.</summary>
        static Material wakeGhostMaterial;
        static Material wakeGhostSource;
        static Color wakeGhostColor;
        // Ek5-B5: binalı ya da nesneli kareler (üzerine gelinince hoverObj), menfez çiftinin uçları (durağan işaret), niyeti iptal edilmiş
        // gösterilen makineler (hedefleri targetX; sonraki Sync'e dek) ve niyetini uygulamış olanlar (sonra düşseler de iptal sayılmaz)
        readonly HashSet<int> dSolid = new HashSet<int>(), dVent = new HashSet<int>(), dCut = new HashSet<int>(), dDone = new HashSet<int>();
        bool dExit, dNoHover, dNoSel;
        int dSel = -1, dHover = -1;
        (int x, int y)? guideTile;
        /// <summary>Rehber sekmesinin yazısı (o dilde; yoksa null) ve etiketi (Ek 5 · Ek5-D6). Kare ve yazı <see cref="Build"/>'de boşalır; rehber
        /// yeniden verir.</summary>
        string guideText;
        RaidWorldLabel guideTab;
        readonly List<RaidArrow> arrows = new List<RaidArrow>();
        readonly List<RaidArrow> previewArrows = new List<RaidArrow>();
        readonly List<GameObject> ghosts = new List<GameObject>();
        // ---------- Tesis hamleleri (aşama 7): yerdeki yük, odak çerçevesi, hamle önizlemesinin çizgileri ve hayaletleri.
        // Örnek tahtada Marks'ın bu alanları boş: havuzlar hiç kurulmaz, odak gizli kalır.
        readonly List<RaidArrow> previewStrokes = new List<RaidArrow>();
        readonly List<GameObject> previewGhosts = new List<GameObject>();
        int previewStrokesUsed;
        GameObject cargoPiece, carriedPiece, focusFrame;
        // ---------- Tesis ekipmanı (aşama 9): aygıt hatları, yem yolları, havlama erimi ve önizlemenin erimi; karo süsleri (kepenk,
        // sandık nişi, tutuş krikosu). Örnek tahtada alanlar boş, süs hücresi yok: havuzlar hiç kurulmaz.
        readonly List<RaidArrow> deviceLines = new List<RaidArrow>(), decoyLines = new List<RaidArrow>();
        readonly Renderer[] barkFills = new Renderer[64], ambushFills = new Renderer[64], previewAreaFills = new Renderer[64];
        /// <summary>Karo süsleri: kare anahtarı → (tür, nesne). Tür değişince yeniden kurulur, karo kalkınca silinir.</summary>
        readonly Dictionary<int, (string kind, GameObject go)> decor = new Dictionary<int, (string, GameObject)>();
        /// <summary>Senaryo kartının yönleri (Unity Y): nesneler kare anahtarıyla, makineler kimlikle (kartın turunda); oyunda boş
        /// (<see cref="SetCardYaws"/>).</summary>
        readonly Dictionary<int, float> cardObjectYaw = new Dictionary<int, float>(), cardMachineYaw = new Dictionary<int, float>();
        int cardTurn;
        /// <summary>Ek5-G8a: kartın yönü niyetine baskın gelen makineleri (durum dosyasında açık <c>r</c>'si olanlar; <see cref="SetCardYaws"/>).</summary>
        readonly HashSet<int> cardMachineForced = new HashSet<int>();
        /// <summary>Ek5-G8a: senaryo kartının duvar giydirmesi (kare anahtarı → giydirme; tasarımın duvar, duvar2 ve köprüleri), kartın turunda;
        /// oyunda boş (<see cref="SetCardTiles"/>).</summary>
        readonly Dictionary<int, RaidTileMask.Dress> cardTiles = new Dictionary<int, RaidTileMask.Dress>();
        int cardTilesTurn;
        bool cardTilesDirty;
        /// <summary>Ek5-G8b: senaryo kartının duvar modelleri (kare anahtarı → prefab ve yaw; kitte olmayan blok, EDDY duvar3) ve kurulan
        /// nesneleri; kartın giydirmesiyle aynı turda geçerli, oyunda boş (<see cref="SetCardModels"/>).</summary>
        readonly Dictionary<int, (GameObject Prefab, float Yaw)> cardModels = new Dictionary<int, (GameObject, float)>();
        readonly Dictionary<int, GameObject> cardModelObjects = new Dictionary<int, GameObject>();
        MaterialPropertyBlock mpb;
        (int x, int y)? hover;
        /// <summary>İmlecin gerçekten altındaki kare (arayüzün ya da kilidin altında null); ekip kartından gelen kare (<see cref="SetExternalHover"/>)
        /// ve testin <see cref="Hover"/>'ı sayılmaz. Köprü, imleç kımıldamadan seçim ya da kip değişince kareyi buradan korur.</summary>
        public (int x, int y)? PointerTile { get; private set; }
        int buildVersion;
        int layoutWidth, layoutHeight;
        Vector3 layoutCameraPosition;
        Quaternion layoutCameraRotation;
        float layoutCameraSize;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int MainColor = Shader.PropertyToID("_Color");
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");
        float PixelWorld => (cam != null ? Mathf.Max(0.001f, 2 * cam.orthographicSize / Mathf.Max(1, cam.pixelHeight) * Mathf.Min(cam.pixelWidth / 1920f, cam.pixelHeight / 1080f)) : 1f / 114.905f) * markScale;
        static Color Alpha(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);

        // ------------------------------------------------------------------ kurulum
        public void Build(Baskin.BState B)
        {
            buildVersion++;
            // Parçalar dünya konumuyla yerleşir: yarıda kalan yatıştan (TiltRoll) eğik kalmış kökler önce dinlenme pozuna döner
            ResetRoots();
            StopAllCoroutines(); Busy = false; hover = null; PointerTile = null;
            ReleaseEffectMeshes(); ClearFx();
            mpb ??= new MaterialPropertyBlock();
            Clear(tilesRoot); Clear(piecesRoot); Clear(marksRoot);
            units.Clear(); machineOrder.Clear(); objects.Clear(); rubble.Clear(); cracks.Clear(); ashes.Clear(); arrows.Clear(); previewArrows.Clear(); ghosts.Clear(); labelRules.Clear();
            hpLabels.Clear(); orderLabels.Clear(); stateLabels.Clear(); paperLabels.Clear(); damageBoxes.Clear(); shownIntents.Clear(); intentArrowByUnit.Clear(); downMarks.Clear();
            intentOverlay.Clear(); cutOverlay.Clear(); if (intentLayer != null) { intentLayer.Clear(); intentLayer.ClearRules(RuleGroupHazard); intentLayer.ClearRules(RuleGroupPreview); intentLayer.ClearRules(RuleGroupIntent); }
            foreach (var l in ruleDamageLabels) if (l != null) Kill(l.gameObject); ruleDamageLabels.Clear(); ruleDamageUnits.Clear(); ruleDamagePlaces.Clear(); ruleDamageForecast.Clear(); ruleDamageHazards = null; damagePlaces.Clear();
            arrowShadows.Clear(); extraArrows.Clear(); woke.Clear(); foreach (var b in badgeLabels) if (b != null) Kill(b.gameObject); badgeLabels.Clear();
            breaches.Clear(); foreach (var l in smokeLabels) if (l != null) Kill(l.gameObject); smokeLabels.Clear();
            Array.Clear(setupTypes, 0, 64); holdHits = false;
            foreach (var l in noteLabels) if (l != null) Kill(l.gameObject); noteLabels.Clear();
            // Tesis hamlelerinin havuzları marksRoot ve piecesRoot altında: kökler temizlendi, başvurular da sıfırlanır
            previewStrokes.Clear(); previewGhosts.Clear(); previewStrokesUsed = 0; cargoPiece = null; carriedPiece = null; movePathArrow = null; movePathShown.Clear();
            deviceLines.Clear(); decoyLines.Clear(); Array.Clear(barkFills, 0, 64); Array.Clear(ambushFills, 0, 64); Array.Clear(previewAreaFills, 0, 64); decor.Clear(); cardObjectYaw.Clear(); cardMachineYaw.Clear();
            cardMachineForced.Clear(); cardTiles.Clear(); cardTilesDirty = false; cardModels.Clear(); cardModelObjects.Clear();
            hazardFills.Clear(); hazardMarks.Clear(); hazardStrokes.Clear(); hazardPulse.Clear(); hazardShown.Clear(); holdPiece = null;
            foreach (var l in hazardLabels) if (l != null) Kill(l.gameObject); hazardLabels.Clear();
            // Ek5-G8b: düzenleme modunda yok edilen etiketin OnDestroy'u çalışmaz (Play'de ekran kutusunu o siler): sahipsiz kutular kalkar
            if (!Application.isPlaying) SweepScreenLabels();
            // Ek 4 · E5 B3: tasarımın işaret katmanı (eski katmanın nesneleri marksRoot'la gitti; yolun ağı bırakılır) ve çelik pafta
            design?.Release();
            design = designMarks != null && designMarks.Ready ? new RaidDesignMarkLayer(designMarks, marksRoot) : null;
            // Hayaletlerin modelleri marksRoot'la gitti
            cloneGhosts.Clear(); wakeGhosts.Clear();
            ruleLayer = ruleMarks != null && ruleMarks.Ready ? new RaidRuleMarkLayer(ruleMarks, marksRoot) : null;
            floorLayer = lib != null && lib.floorOverlays != null && lib.floorOverlays.Ready ? new RaidFloorOverlayLayer(lib.floorOverlays, marksRoot) : null;
            cardFloor.Clear();
            dWalk.Clear(); dTarget.Clear(); dBrackets.Clear(); dGate.Clear(); dIncoming.Clear(); dRings.Clear(); dSolid.Clear(); dVent.Clear(); dArea.Clear(); dCut.Clear(); dDone.Clear();
            dGhost.Clear(); dWake.Clear();
            dExit = dNoHover = dNoSel = false; dSel = dHover = -1;
            guideTile = null; guideText = null; guideTab = null;
            rules = new RaidRuleModels(lib.rules, piecesRoot, W, cam != null ? -cam.transform.forward : new Vector3(-1, Mathf.Sqrt(2), -1));
            BuildSteelBoard(B);
            for (int y = 0; y < Baskin.N; y++)
            for (int x = 0; x < Baskin.N; x++)
            {
                var c = Baskin.CellAt(B, x, y);
                int k = Key(x, y);
                BuildTile(x, y, TileKind(B, x, y));
                tint[k] = Flat($"Tint {x},{y}", W(x, y) + Vector3.up * 0.02f, 0.94f, lib.highlight).GetComponent<Renderer>();
                tint[k].enabled = false;
                // raid.js mark(): yetenek hedefi yeşil çift çerçeve (8/3 px), hareket taraması kenarı 4 px; 1 doku pikseli = 0,98/256
                var targetFrame = Mark($"Frame {x},{y}", W(x, y), 0.03f);
                targetFrame.SetDoubleFrame(0.873f, 0.0306f, 0.72f, 0.0115f, Alpha(lib.target, 0.95f));
                frames[k] = targetFrame.gameObject;
                moveFrames[k] = Mark("Move edge", W(x, y), 0.027f);
                moveFrames[k].SetFrame(0.90f, 0.0153f, Alpha(lib.move, 0.9f));
                moveHatches[k] = Mark("Move hatch", W(x, y), 0.024f);
                moveHatches[k].SetHatch(0.98f, Alpha(lib.move, 0.34f), 0.019f, true);
                dangerFrames[k] = Mark("Danger edge", W(x, y), 0.031f);
                dangerHatches[k] = Mark("Danger hatch", W(x, y), 0.028f);
                repairFrames[k] = Mark("Repair edge", W(x, y), 0.034f);
                repairFrames[k].SetFrame(0.88f, PixelWorld * 2, Alpha(lib.threat, 0.85f), true);
                wakeRings[k] = Mark("Wake pin ring", W(x, y), 0.04f);
                wakeRings[k].SetCircle(0.3275f, Alpha(lib.threat, 0.95f), 0.035f, false, true);
                ghostRings[k] = Mark("Clone ring", W(x, y), 0.04f);
                ghostRings[k].SetCircle(0.3275f, Alpha(lib.intentQuiet, 0.95f), 0.035f, true, true);
                exitFrames[k] = Mark("Exit edge", W(x, y), 0.036f);
                exitFrames[k].SetFrame(0.80f, PixelWorld * 3.5f, lib.good, true);
                if (lib.spawnMarker != null)
                {
                    spawnMarks[k] = Instantiate(lib.spawnMarker, W(x, y), Quaternion.identity, marksRoot);
                    spawnMarks[k].SetActive(false);
                }
                modelMoves[k] = ModelMark(lib.moveMarker,x,y,.024f);
                modelHits[k] = ModelMark(lib.hitMarker,x,y,.028f);
                modelClones[k] = ModelMark(lib.cloneMarker,x,y,.04f);
            }
            // Kapı modeli girişin kenarında, tahtaya bakar (tesis sürüm 10: giriş her kenarda olabilir). Kenar karelerden; FromToRotation
            // zıt vektörde ters dönebileceği için açık yaw tablosu. Ek 5: tek oda, tek kapı (ileri geçit yok; Ek5-B6a)
            EntryDoor = null; entryDoorPrefab = null;
            builtExits = new List<Baskin.Pt>(B.Exits);
            PlaceEntryDoor(B);
            // Duvar hasarı: duvarların türü kurulumda seçilir (yıkılmış duvar da duvar sayılır: kayıttan dönüşte ve önceki ziyaretin
            // molozunda tür planınki), sonra değişmez
            var setupRubble = new HashSet<int>(B.Rubble.Select(p => Key(p.X, p.Y)));
            for (int k = 0; k < 64; k++) if (B.Cells[k / Baskin.N, k % Baskin.N].T == "wall" || setupRubble.Contains(k)) SetupOf(B, k);
            // Karo giydirme bütün karolar kurulduktan sonra: maske komşulara bakar (durumdan; lastState ilk kurulumda yok)
            for (int k = 0; k < 64; k++) SkinTile(B, k);
            builtChannelKey = null;
            BuildChannels(B);
            hoverFrame = Frame("Hover", Vector3.zero, lib.hover, 0.94f, PixelWorld * 1.8f);
            hoverFrame.SetActive(false);
            // Hamle kipinin odak çerçevesi (aşama 7): grafit, hedef çerçevesinden küçük; yalnız Marks.Focus verilince görünür
            focusFrame = Frame("Action focus", Vector3.zero, graphiteColor, 0.86f, PixelWorld * 2);
            focusFrame.SetActive(false);
            // raid.js frameTex('#1A4789', 10, 4): dış 0,873 kalın, iç 0,72 ince, α .10 dolgu
            selectionFrame = Mark("Selected double frame", Vector3.zero, 0.04f);
            selectionFrame.SetDoubleFrame(0.873f, 0.0383f, 0.72f, 0.0153f, Alpha(verifiedColor, 0.95f));
            selectionFill = Flat("Selected fill", Vector3.zero, 0.873f, lib.highlight).GetComponent<Renderer>();
            SetColor(selectionFill, Alpha(verifiedColor, 0.10f));
            selectionFill.enabled = false;
            activeIntentHighlight = NewArrow("Current intent highlighter");
            activeIntentHighlight.gameObject.SetActive(false);
            // Çelik paftada A–H / 8–1 GLB'nin çerçevesinde (pafta_bos; Ek5-B2b): kenar yazıları kurulmaz
            if (steelBoard == null) BuildCoordinates();
            RefreshDesign();
            // Ek5-G6 (S146 a): odanın kuralının bütün hâllerinin işaret dokuları ilk Sync'ten önce (perdenin ardında) üretilir
            WarmRuleMarks(B);
        }

        /// <summary>Karonun türü: zemin, duvar, kanal; konteynerin karesi (Core'da raylı duvar) kitin duvarıyla değil modeliyle çizilir.</summary>
        static string TileKind(Baskin.BState B, int x, int y) => Baskin.IsContainer(B, x, y) ? ContainerTile : Baskin.CellAt(B, x, y).T;
        const string ContainerTile = "container";

        /// <summary>Karenin işaretlerinin oturduğu yükseklik: bloğun ya da yerdeki konteynerin üstü, yoksa zemin. Vinç konteyneri öbür yerin
        /// üstüne kaldırmışsa kalktığı kare boş görünür, işareti zeminde.</summary>
        float Roof(int k) => walls[k] && (rules == null || rules.HangingFrom != k) ? WallTop : 0;

        /// <summary>Çelik paftayı odanın kanal kareleriyle kurar (yoksa bir şey yapmaz; aynı kareler için yeniden kurmaz).</summary>
        void BuildSteelBoard(Baskin.BState B)
        {
            if (steelBoard == null || B == null) return;
            var channel = new List<(int x, int y)>();
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                {
                    // Kanal, döküm oluğu ve su havuzu paftada açıktır (board7.js bodyRects; aboard8.js channelOf)
                    var c = Baskin.CellAt(B, x, y);
                    if (c.T == "cable" || c.Melt || c.Flood) channel.Add((x, y));
                }
            steelBoard.Build(channel);
        }

        /// <summary>
        /// Tasarımın yer işaretlerini Sync'in kümelerinden yeniden çizer (board7.js:107–122; Ek5-B5): menfez çifti (en altta), yürüyüş
        /// (üzerine gelinen karede "üzerine gelinen"), kaçışta çıkış, hedef ya da iptal edilmiş hedef, GELİYOR, halka, parantez (üzerine
        /// gelinende sıcak), üzerine gelinen bina ya da nesne, seçili, rehber. Boş karede ve birimin üstünde üzerine gelme işareti yok;
        /// kaçıştan önce kapının işareti yok. Duvar karesinde bloğun üstünde. Tasarımın işaretleri yoksa bir şey yapmaz.
        /// </summary>
        void RefreshDesign()
        {
            if (design == null) return;
            int hv = dNoHover ? -1 : dHover >= 0 ? dHover : hover is (int hx, int hy) && InBoard(hx, hy) ? Key(hx, hy) : -1;
            // Niyetin hedefi: iptal edilen (dCut) ve süren niyetlerin kareleri; aynı kareyi süren bir niyet de vuruyorsa kare hedef kalır
            var live = new HashSet<int>(); var cut = new HashSet<int>();
            foreach (var i in shownIntents.Values) (dCut.Contains(i.Unit) ? cut : live).UnionWith(DangerTiles(i));
            design.Begin();
            if (floorMarks != null) floorMarks.ClearTiles();
            if (roofMarks != null) roofMarks.ClearTiles();
            bool wave = lastState != null && Baskin.IsDefense(lastState);
            for (int k = 0; k < 64; k++)
            {
                int x = k % Baskin.N, y = k / Baskin.N;
                float top = Roof(k);
                if (dVent.Contains(k)) design.Put(RaidDesignMarkLayer.Kind.Vent, x, y, top);
                if (dWalk.Contains(k)) { if (k != hv) Mark(RaidDesignMarkLayer.Kind.Walk, RaidMarksLayer.Mark.Move, x, y, top); else if (floorMarks != null) floorMarks.Set(x, y, RaidMarksLayer.Mark.Move); }
                if (floorMarks != null && dArea.Contains(k)) (top > 0 ? roofMarks : floorMarks).Set(x, y, RaidMarksLayer.Mark.Area);
                if (dExit && dGate.Contains(k)) design.Put(RaidDesignMarkLayer.Kind.Exit, x, y, top);
                if (cut.Contains(k) && !live.Contains(k)) design.Put(RaidDesignMarkLayer.Kind.TargetX, x, y, top);
                else if (dTarget.Contains(k)) Mark(RaidDesignMarkLayer.Kind.Target, RaidMarksLayer.Mark.Threat, x, y, top);
                if (dIncoming.Contains(k)) design.Put(RaidDesignMarkLayer.Kind.Incoming, x, y, top);
                if (dRings.Contains(k)) { if (wave) design.Put(RaidDesignMarkLayer.Kind.Rings, x, y, top); else Mark(RaidDesignMarkLayer.Kind.Rings, RaidMarksLayer.Mark.Wake, x, y, top); }
                if (dGhost.Contains(k)) design.Put(RaidDesignMarkLayer.Kind.Ghost, x, y, top);
                if (dBrackets.Contains(k)) Mark(k == hv ? RaidDesignMarkLayer.Kind.BracketHot : RaidDesignMarkLayer.Kind.Brackets, k == hv ? RaidMarksLayer.Mark.Aim : RaidMarksLayer.Mark.Target, x, y, top);
            }
            if (hv >= 0 && !dBrackets.Contains(hv))
            {
                if (dWalk.Contains(hv)) Mark(RaidDesignMarkLayer.Kind.Hover, RaidMarksLayer.Mark.Aim, hv % Baskin.N, hv / Baskin.N, Roof(hv));
                else if (dSolid.Contains(hv)) design.Put(RaidDesignMarkLayer.Kind.HoverObj, hv % Baskin.N, hv / Baskin.N, Roof(hv));
            }
            if (!dNoSel && dSel >= 0) Mark(RaidDesignMarkLayer.Kind.Sel, RaidMarksLayer.Mark.Selected, dSel % Baskin.N, dSel / Baskin.N, Roof(dSel));
            if (guideTile is (int gx, int gy)) design.Put(RaidDesignMarkLayer.Kind.Guide, gx, gy, Roof(Key(gx, gy)));
            design.End();
            if (floorMarks != null) floorMarks.Apply();
            if (roofMarks != null) roofMarks.Apply();
            SyncLiftCover();
        }

        /// <summary>Tek parça çizilen işaret (SonSalter_BaskinYenileme PROMPT §4): zeminde <see cref="floorMarks"/>, duvarın üstünde
        /// <see cref="roofMarks"/>. Sahnesinde katman olmayan tahtada tasarımın düzlemi.</summary>
        void Mark(RaidDesignMarkLayer.Kind kind, RaidMarksLayer.Mark mark, int x, int y, float top)
        {
            var layer = top > 0 ? roofMarks : floorMarks;
            if (layer == null) { design.Put(kind, x, y, top); return; }
            layer.Set(x, y, mark); design.Note(kind, x, y);
        }

        [Header("Zemin işaretleri (SonSalter_BaskinYenileme)")]
        [SerializeField] Transform floorMarksRoot;
        [SerializeField] RaidMarksLayer floorMarks, roofMarks;
        /// <summary>Test erişimcileri: zeminin ve duvar üstlerinin işaretleri.</summary>
        public RaidMarksLayer FloorMarks => floorMarks;
        public RaidMarksLayer RoofMarks => roofMarks;

        /// <summary>
        /// Ek5-I5b (Ek5-S140 b): arkasındaki karede görülecek bir şey olan asansörün üstü saydamlaşır (<see cref="RaidRuleModels.LiftHides"/>).
        /// Birimler gösterildikleri karede sayılır: yürüyen birim yolunun üstündeyken de (<see cref="FollowUnits"/>). Asansör yoksa bir şey yapmaz.
        /// </summary>
        void SyncLiftCover()
        {
            if (rules == null || lastState == null || rules.Lifts.All(l => l == null)) return;
            standing.Clear();
            foreach (var pair in units)
                if (pair.Value != null && pair.Value.gameObject.activeSelf && lastState.Units.Find(u => u.Id == pair.Key) is not { Dead: true })
                {
                    var (x, y) = TileOf(pair.Value.transform.position);
                    if (InBoard(x, y)) standing.Add(Key(x, y));
                }
            rules.SyncLiftCover(lastState, standing, design?.Shown);
        }
        readonly HashSet<int> standing = new HashSet<int>();

        /// <summary>Nesnenin tahtada künyesi (can ya da ad etiketi) var mı: basınçlı tüp, kaynak kolu ve kendi odasındaki varil ile kereste
        /// hasar almaz, etiketleri yok.</summary>
        public static bool Tagged(Baskin.BState B, Baskin.Obj o) =>
            o != null && o.K != "tup" && o.K != "kol" && !(o.K == "varil" && B.Ev?.Id == "varil") && !(o.K == "kereste" && B.Ev?.Id == "kereste");

        /// <summary>
        /// Niyetin vuracağı kareler (kırmızı hedef): EMP, patlama, alev, buz ve koçta alan, patlamanın dışında hedef karesi de. Onarım,
        /// kalkan, kopya, kurma ve mühür zarar vermez: boş. Ek5-H2: Çapa robotunun çekişi (pull) birimi yalnız kendine çeker, vurmaz; tasarım
        /// çekişin hedefini işaretlemez (A11'de yalnız eğri saldırı çizgisi, astates8.js :170): boş. Köprü (<c>MarksFor</c>) tehlike karelerini,
        /// tahta iptal edilmiş hedefi bundan okur.
        /// </summary>
        public static IEnumerable<int> DangerTiles(Baskin.IntentView i)
        {
            if (i == null || !i.HasTarget || i.TargetNone) yield break;
            if (i.Kind == "emp" || i.Kind == "blast" || i.Kind == "flame" || i.Kind == "frost" || i.Kind == "ram")
                foreach (var a in i.Area) yield return Key(a.X, a.Y);
            if (i.Kind != "blast" && i.Kind != "repair" && i.Kind != "shield" && i.Kind != "clone" && i.Kind != "build" && i.Kind != "seal" && i.Kind != "pull")
                yield return Key(i.TargetX, i.TargetY);
        }

        /// <summary>Patlamanın dört çıkış oku çizilir mi: çevresi boşalan (ateşini tutan) ya da suda sönen patlama ok göstermez.</summary>
        public static bool ShowsBlast(Baskin.IntentView i) => i != null && i.Kind == "blast" && i.HasTarget && !i.TargetNone;

        /// <summary>
        /// Ek5-H2 (Ek5-S163 a): kopya niyetinin uyandıracağı makinenin türü (tasarımın hayaleti onun modeli). Core'da çoğaltma ve kurma bir
        /// dron uyandırır (<c>Baskin.cs</c> ApplyIntent "clone", <c>Baskin.Signatures.cs</c> "build"); mühür makine değil kalas kurar: null (yalnız halka).
        /// Core'un kuralının karşılığıdır, kendi kuralı değil: <c>Rev6Ek4RaidBoardTests.CloneUnitType_MatchesCoreSpawn</c> Core'un tur sonunda
        /// gerçekten uyanan türle karşılaştırır (Core türü değiştirirse test kırılır; Ek5-H2 düzeltmesi).
        /// </summary>
        public static string CloneUnitType(string kind) => kind is "clone" or "build" ? "dron" : null;

        /// <summary>Ek5-H2: görünen hayalet modelleri (kare anahtarı, makinenin türü, model); testler okur.</summary>
        public IEnumerable<(int key, string type, GameObject model)> CloneGhosts =>
            cloneGhosts.Where(kv => kv.Value.model != null && kv.Value.model.activeSelf).Select(kv => (kv.Key, kv.Value.type, kv.Value.model));

        /// <summary>
        /// Ek5-H2 (Ek5-S163 a; aboard8.js :150): kopya karelerindeki hayaletin modeli. Türü olan karede (<see cref="CloneUnitType"/>) o makinenin
        /// parçası, bütün ağları <see cref="RaidDesignMarks.ghostModel"/> ile (ışıksız, saydam, gölgesiz, derinlik yazmaz); davranışlar,
        /// çarpıştırıcılar ve yazılar kapalı. Yönü tasarımın sabiti (<see cref="RaidDesignMarks.ghostYawRad"/>). Tasarım işaretleri yokken hiç kurulmaz.
        /// </summary>
        void SyncCloneGhosts(Marks m)
        {
            var want = new Dictionary<int, string>();
            if (design != null && designMarks.ghostModel != null)
                foreach (int k in dGhost)
                    if (m.CloneKinds.TryGetValue(k, out var kind) && CloneUnitType(kind) is string type) want[k] = type;
            foreach (int k in cloneGhosts.Keys.ToList())
            {
                var (type, model) = cloneGhosts[k];
                if (model != null && want.TryGetValue(k, out var t) && t == type) continue;
                if (model != null) Kill(model);
                cloneGhosts.Remove(k);
            }
            foreach (var kv in want)
            {
                if (cloneGhosts.ContainsKey(kv.Key) || lib.Unit(kv.Value) is not RaidPiece prefab || prefab == null) continue;
                cloneGhosts[kv.Key] = (kv.Value, DesignGhost(prefab, kv.Key % Baskin.N, kv.Key / Baskin.N));
            }
        }

        /// <summary>22 Aralık 2026: uyanma hayaletinin gösterdiği tür. Uyanan tür tur sonunda zarla seçilir (Core WakeType: en sık dron);
        /// hayalet en sık uyananı gösterir.</summary>
        public const string WakeGhostType = "dron";

        /// <summary>Uyanma hayaletinin saydamlığı (kopya hayaletininki %50).</summary>
        public const float WakeGhostAlpha = 0.55f;

        /// <summary>22 Aralık 2026: görünen uyanma hayaletleri (kare anahtarı, model); testler okur.</summary>
        public IEnumerable<(int key, GameObject model)> WakeGhosts =>
            wakeGhosts.Where(kv => kv.Value != null && kv.Value.activeSelf).Select(kv => (kv.Key, kv.Value));

        /// <summary>
        /// 22 Aralık 2026: saldırıda uyanma karesinin (Marks.Spawns; boş kare) hayaleti: <see cref="WakeGhostType"/>'ın parçası, kopya hayaletinin
        /// malzemesinin tehdit kırmızısı kopyasıyla (<see cref="WakeGhostAlpha"/>). Düz halka yuvanın arkasında kalıp görünmüyordu; ayakta duran
        /// model yuvanın üstünden görünür. Tasarım işaretleri yokken hiç kurulmaz (nişangâh kalır).
        /// </summary>
        void SyncWakeGhosts()
        {
            var prefab = design != null && designMarks.ghostModel != null ? lib.Unit(WakeGhostType) : null;
            foreach (int k in wakeGhosts.Keys.ToList())
            {
                if (prefab != null && dWake.Contains(k) && wakeGhosts[k] != null) continue;
                if (wakeGhosts[k] != null) Kill(wakeGhosts[k]);
                wakeGhosts.Remove(k);
            }
            if (prefab == null) return;
            foreach (int k in dWake)
                if (!wakeGhosts.ContainsKey(k)) wakeGhosts[k] = DesignGhost(prefab, k % Baskin.N, k / Baskin.N, WakeGhostMaterial(), "Wake ghost ", true);
        }

        Material WakeGhostMaterial()
        {
            var color = Alpha(lib.threat, WakeGhostAlpha);
            if (wakeGhostMaterial != null && wakeGhostSource == designMarks.ghostModel && wakeGhostColor == color) return wakeGhostMaterial;
            if (wakeGhostMaterial != null) Kill(wakeGhostMaterial);
            wakeGhostMaterial = new Material(designMarks.ghostModel) { name = "Wake ghost", hideFlags = HideFlags.DontSave };
            wakeGhostMaterial.SetColor("_BaseColor", color);
            wakeGhostSource = designMarks.ghostModel; wakeGhostColor = color;
            return wakeGhostMaterial;
        }

        /// <param name="pickable">22 Aralık 2026 (uyanma hayaleti): kutuları açık kalır, parçanın karesi hayaletin karesidir; gövdesine tıklayan
        /// arkasındaki kareyi değil uyanma karesini seçer (oyuncu oraya basıp uyanmayı engeller). Kopya hayaleti tıklanmaz.</param>
        GameObject DesignGhost(RaidPiece prefab, int x, int y, Material material = null, string name = "Clone ghost ", bool pickable = false)
        {
            material ??= designMarks.ghostModel;
            var go = Instantiate(prefab.gameObject, marksRoot);
            go.name = name + CellName(x, y);
            var p = go.GetComponent<RaidPiece>();
            if (p != null) { p.SetWorldLabelsVisible(false); p.SetSelected(false); p.X = x; p.Y = y; }
            foreach (var behaviour in go.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
            foreach (var collider in go.GetComponentsInChildren<Collider>(true)) collider.enabled = pickable && !collider.isTrigger && collider.enabled;
            foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.GetComponent<TMP_Text>() != null || renderer.GetComponent<TMP_SubMesh>() != null) { renderer.enabled = false; continue; }
                renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
                renderer.SetPropertyBlock(null);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            go.transform.SetPositionAndRotation(W(x, y), Quaternion.Euler(0, -designMarks.ghostYawRad * Mathf.Rad2Deg, 0));
            go.SetActive(true);
            return go;
        }

        /// <summary>
        /// Makinenin niyeti iptal edilmiş gösterilir (Ek5-B5): hedefi targetX olur, sonraki Sync'te kalkar. Niyetini uygulamış makinede
        /// (<see cref="FinishExecuting"/>: saldırdıktan sonra düşen, infilak eden) iptal yoktur: false döner, hedef ve biten görünüş kalır.
        /// </summary>
        bool CutIntent(int id)
        {
            if (dDone.Contains(id)) return false;
            if (design != null && shownIntents.ContainsKey(id) && dCut.Add(id)) RefreshDesign();
            return true;
        }

        GameObject ModelMark(GameObject prefab,int x,int y,float height)
        {
            if (prefab == null) return null;
            var go = Instantiate(prefab,W(x,y)+Vector3.up*height,Quaternion.identity,marksRoot);
            go.SetActive(false);return go;
        }

        /// <summary>Paftadaki kare adı: sütun harfi ve satır sayısı ("C3"). Telsizde kareler bu adla anılır.</summary>
        public static string CellName(int x, int y) => Column(x) + Row(y);
        /// <summary>
        /// Tesis odasındaki kare adı: pafta numarası önekiyle ("2-C3"; telsizde üç paftanın kareleri karışmasın). <paramref name="room"/>
        /// ≤ 0 (örnek tahta, Room null) öneksiz <see cref="CellName(int,int)"/> ile aynıdır.
        /// </summary>
        public static string CellName(int room, int x, int y) => room <= 0 ? CellName(x, y) : room.ToString(CultureInfo.InvariantCulture) + "-" + CellName(x, y);
        static string Column(int x) => ((char)('A' + x)).ToString();
        static string Row(int y) => (Baskin.N - y).ToString();

        /// <summary>
        /// Paftanın kenar yazıları kameraya bakan kenarlarda: sütun harfleri güneyde (A soldan), satır sayıları batıda (1
        /// kameraya en yakın). Elle yazılmış gibi, mavi mürekkeple; yazı yukarısı ekranın yukarısına bakar.
        /// </summary>
        void BuildCoordinates()
        {
            var font = handFont != null ? handFont : lib.font;
            if (font == null) return;
            const float margin = 4.13f;
            var rotation = Quaternion.Euler(90, 45, 0);
            for (int i = 0; i < Baskin.N; i++)
            {
                Coordinate(Column(i), new Vector3(i - 3.5f, TileTop + 0.006f, -margin), rotation, font);
                Coordinate(Row(i), new Vector3(-margin, TileTop + 0.006f, 3.5f - i), rotation, font);
            }
        }

        void Coordinate(string text, Vector3 position, Quaternion rotation, TMP_FontAsset font)
        {
            var go = new GameObject("Pafta " + text, typeof(TextMeshPro));
            go.transform.SetParent(marksRoot, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var label = go.GetComponent<TextMeshPro>();
            label.font = font;
            label.text = text;
            label.fontSize = coordinateSize;
            label.color = verifiedColor;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta = new Vector2(0.4f, 0.3f);
        }

        // Oynarken Destroy; düzenleme modunda (EditMode testleri tahtayı birden çok kez kurar: tesis odaları, kapıya giren uzman)
        // DestroyImmediate. Oyundaki davranış aynı.
        static void Kill(UnityEngine.Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var go = t.GetChild(i).gameObject;
                go.SetActive(false); Kill(go);
            }
        }

        void ReleaseEffectMeshes()
        {
            foreach (var mesh in effectMeshes) if (mesh != null) Kill(mesh);
            effectMeshes.Clear();
        }

        void OnDisable() { buildVersion++; StopAllCoroutines(); Busy = false; ResetRoots(); ClearFx(); }

        /// <summary>Karoların, parçaların ve işaretlerin kökleri (Yalpa'nın yatışı üçünü birlikte eğer, <see cref="TiltRoll"/>).</summary>
        Transform[] BoardRoots => new[] { tilesRoot, piecesRoot, marksRoot, floorMarksRoot };
        /// <summary>Köklerin dinlenme pozu (yerel; ilk <see cref="ResetRoots"/>'ta okunur, sahnede kökler birim pozdadır).</summary>
        (Vector3 position, Quaternion rotation)[] rootRest;

        /// <summary>Kökleri dinlenme pozuna döndürür (Build ve OnDisable: yarıda kesilen yatış tahtayı eğik bırakmaz).</summary>
        void ResetRoots()
        {
            var roots = BoardRoots;
            rootRest ??= roots.Select(r => r != null ? (r.localPosition, r.localRotation) : (Vector3.zero, Quaternion.identity)).ToArray();
            for (int i = 0; i < roots.Length; i++) if (roots[i] != null) roots[i].SetLocalPositionAndRotation(rootRest[i].position, rootRest[i].rotation);
            if (fxKit != null) fxKit.Board = Matrix4x4.identity;
        }

        // ------------------------------------------------------------------ kapı
        /// <summary>Kapının tahta kenarından dışarı uzaklığı (kare merkezinden 0,5 + 0,42; Ek 5'in kapısı kenardan 0,42 dışarıda,
        /// states7.js z −0,42, astates8.js x 8,42). VERITY kepenginin ön yüzü (gövdeden 0,19 önde) kenarın 0,23 dışında kalır.</summary>
        const float DoorOut = .92f;

        /// <summary>Eski alçak kapının (varsayılan kit) tahta kenarından uzaklığı: kare merkezinden 0,65.</summary>
        const float LegacyDoorOut = .65f;

        /// <summary>
        /// Kenardaki geçidin kapı modelinin yeri ve yaw'ı; kenarda değilse null. Kitin <see cref="RaidRoomKit.designDoorPose"/>'u açıksa
        /// (Ek 4 · E5 B4, GLB kapıları GLB_kok içinde) tasarım gibi kapı kenara paralel, yüzü kameraya: batı ve doğu kenarında yaw 90 (three
        /// r −π/2), kuzey ve güney kenarında 0 (states7.js DOOR r 0, astates8.js), kenardan 0,42 dışarıda. Kapalıysa (varsayılan kit) eski
        /// tablo: batı 0, doğu 180, kuzey 90, güney 270, 0,65.
        /// </summary>
        public static (Vector3 at, float yaw)? DoorPose(IReadOnlyList<Baskin.Pt> gate, RaidRoomKit kit)
        {
            if (gate == null || gate.Count == 0) return null;
            bool design = kit != null && kit.designDoorPose;
            float outside = design ? DoorOut : LegacyDoorOut;
            float midX = (float)gate.Average(p => p.X), midY = (float)gate.Average(p => p.Y);
            if (gate.All(g => g.X == 0)) return (W(-outside, midY), design ? 90f : 0f);
            if (gate.All(g => g.X == Baskin.N - 1)) return (W(Baskin.N - 1 + outside, midY), design ? 90f : 180f);
            if (gate.All(g => g.Y == 0)) return (W(midX, -outside), design ? 0f : 90f);
            if (gate.All(g => g.Y == Baskin.N - 1)) return (W(midX, Baskin.N - 1 + outside), design ? 0f : 270f);
            return null;
        }

        /// <summary>Giriş kapısının kurulduğu prefab (<see cref="EntryDoorPrefab"/>; kaçış başlayınca <see cref="Sync"/> karşılaştırır).</summary>
        GameObject entryDoorPrefab;

        /// <summary>
        /// Odanın kapı modeli: savunmada yok (Ek4-V190; tasarımın R10'u, sstates.js:18 ROOMS: röle, palet, kütük, soğutma). Kaçışta kitin
        /// ÇIKIŞ kapısı (yeşil lamba; kitte yoksa giriş kapısı), öncesinde GİRİŞ. Sunum durumu yalnız okur.
        /// </summary>
        GameObject EntryDoorPrefab(Baskin.BState B)
        {
            if (Kit == null || Kit.entryDoor == null || B.Exits.Count == 0 || Baskin.IsDefense(B)) return null;
            bool exit = B.Escape && B.Room != null && Kit.exitDoor != null;
            return exit ? Kit.exitDoor : Kit.entryDoor;
        }

        /// <summary>Giriş kapısını (yeniden) kurar; yeri <see cref="DoorPose"/>.</summary>
        void PlaceEntryDoor(Baskin.BState B)
        {
            if (EntryDoor != null) Kill(EntryDoor);
            EntryDoor = null;
            entryDoorPrefab = EntryDoorPrefab(B);
            if (entryDoorPrefab == null || !(DoorPose(B.Exits, Kit) is (Vector3 at, float yaw))) return;
            EntryDoor = NewDoor(entryDoorPrefab, at, yaw);
            ShowDoorState(B);
        }

        /// <summary>
        /// Ek5-G2b: kit kapısının GİRİŞ / ÇIKIŞ hâli (<see cref="RaidDoorState"/>; lamba, levha, yazı). Kaçış odanın içinde başlayınca ÇIKIŞ;
        /// geri alınınca ya da kayıttan dönülünce durumdan yeniden. Kapısı prefabla değişen kit (VERITY) ve kapısız oda bileşensizdir.
        /// </summary>
        void ShowDoorState(Baskin.BState B)
        {
            if (EntryDoor != null && EntryDoor.TryGetComponent(out RaidDoorState door)) door.Show(B.Escape && B.Room != null, lib.pieceState);
        }

        /// <summary>
        /// Kapı modeli, prefab'ın ölçeğiyle, <see cref="DoorPose"/>'un yerinde. Ek5-G2b: kit kapıları tasarımın ölçüsünde ve yerinde
        /// (b8/astates8.js DOOR: kenardan 0,42, w 1,62 · h 1,3); derin kapılar (eeu, oc, in) tasarımdaki gibi ızgaranın kenarına taşar.
        /// Ek 4 · E5 B4k'nin taşma kadar dışarı kaydırması kalktı (hedef A5, A7, A11'de kapı kaymıyor).
        /// </summary>
        GameObject NewDoor(GameObject prefab, Vector3 at, float yaw) => Instantiate(prefab, at, Quaternion.Euler(0, yaw, 0), piecesRoot);

        /// <summary>
        /// Geçidin yönü, tahta yerel uzayında: doğu sütunu +x, batı sütunu −x, kuzey satırı (y = 0) +z, güney satırı −z; geçit yoksa
        /// sıfır.
        /// </summary>
        public static Vector3 GateDirection(IReadOnlyList<Baskin.Pt> gate)
        {
            if (gate == null || gate.Count == 0) return Vector3.zero;
            if (gate.All(g => g.X == Baskin.N - 1)) return Vector3.right;
            if (gate.All(g => g.X == 0)) return Vector3.left;
            if (gate.All(g => g.Y == 0)) return Vector3.forward;
            if (gate.All(g => g.Y == Baskin.N - 1)) return Vector3.back;
            return Vector3.zero;
        }

        /// <summary>
        /// Geçidin kenarının ortası (<see cref="W"/> uzayında): tahtanın kenarından <paramref name="outside"/> dışarıda, zeminden
        /// <paramref name="height"/> yukarıda; geçit kenarda değilse null. Kapı modelinin ortası değildir (<see cref="DoorPose"/>, daha dışarıda).
        /// </summary>
        public static Vector3? GateEdge(IReadOnlyList<Baskin.Pt> gate, float outside, float height)
        {
            var outward = GateDirection(gate);
            if (outward == Vector3.zero) return null;
            return W((float)gate.Average(p => p.X), (float)gate.Average(p => p.Y)) + outward * (.5f + outside) + Vector3.up * height;
        }

        void OnDestroy() { ReleaseEffectMeshes(); design?.Release(); }

        GameObject Flat(string name, Vector3 pos, float size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Kill(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(marksRoot, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(90, 0, 0));
            go.transform.localScale = new Vector3(size, size, 1);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        // Kare çerçevesi: dört ince kenar (köşe rengiyle, her zaman üstte)
        GameObject Frame(string name, Vector3 pos, Color color, float size, float thick)
        {
            var mark = Mark(name, pos, 0.03f);
            mark.SetFrame(size, thick, color);
            mark.gameObject.SetActive(true);
            return mark.gameObject;
        }

        /// <summary>Karo işareti: parçalar örter (<c>lib.tileMarks</c>); <paramref name="onTop"/> her zaman üstte.</summary>
        RaidArrow Mark(string name, Vector3 position, float height, bool onTop = false)
        {
            var mark = NewArrow(name, onTop ? null : lib.tileMarks);
            mark.transform.position = position + Vector3.up * height;
            mark.gameObject.SetActive(false);
            return mark;
        }

        RaidWorldLabel NewPaperLabel(string name, float pixels, bool hand = false)
        {
            var go = new GameObject(name, typeof(RaidWorldLabel));
            go.transform.SetParent(marksRoot, false);
            var label = go.GetComponent<RaidWorldLabel>();
            if (screenLabelPrefab != null && screenLabelCanvas != null)
            {
                var screen = Instantiate(screenLabelPrefab, screenLabelCanvas.transform);
                screen.name = name;
                label.ConfigureScreen(cam, screenLabelCanvas, screen, hand && handFont != null ? handFont : lib.font, paperColor, pixels, hand ? 15 : 11);
                return label;
            }
            label.Configure(cam, hand && handFont != null ? handFont : lib.font, hand && handFont != null ? handLabelMaterial : lib.labelMaterial, lib.overlay, paperColor, pixels, hand ? 15 : 11, worldLabelShader);
            return label;
        }

        RaidWorldLabel PieceLabel(Dictionary<int, RaidWorldLabel> pool, int id, string name, float pixels = 12, bool hand = false)
        {
            if (!pool.TryGetValue(id, out var label)) { label = NewPaperLabel(name, pixels, hand); pool[id] = label; }
            return label;
        }

        // ------------------------------------------------------------------ eşitleme
        /// <summary>Görseli duruma anında eşitler (canlandırma yok).</summary>
        public void Sync(Baskin.BState B, Marks m)
        {
            // Sahne kapanırken (Play durur, oyun kapanır) arayüz son bir “üzerinden çıkıldı” gönderebilir; kamera ya da tahta gitmiştir
            if (cam == null || this == null) return;
            lastState = B;
            // Duvar hasarı: canlandırmanın tuttuğu darbeler bırakılır, hâl Core'dan (Geri al ve kayıttan dönüşte canlandırmasız son hâl)
            holdHits = false;
            // Kaçış odanın ortasında başlar (hedef kırılınca, kasa açılınca): giriş kapısı ÇIKIŞ'a döner (Ek 4 · E5 B4 düzeltmesi)
            if (builtExits != null && EntryDoorPrefab(B) != entryDoorPrefab) PlaceEntryDoor(B);
            ShowDoorState(B);
            labelRules.Clear(); wokeUnits.Clear();
            foreach (var label in hpLabels.Values) label.SetVisible(false);
            foreach (var label in orderLabels.Values) label.SetVisible(false);
            foreach (var label in stateLabels.Values) label.SetVisible(false);
            foreach (var mark in downMarks.Values) mark.gameObject.SetActive(false);
            shownIntents.Clear();
            intentArrowByUnit.Clear();
            activeIntentHighlight.gameObject.SetActive(false);
            bool steel = SteelLabels;
            intentOverlay.Clear(); cutOverlay.Clear();
            if (intentLayer != null) { intentLayer.Bind(cam); intentLayer.Clear(); }
            // Niyetler Core'un görünüm API'sinden (Baskin.Intents) okunur.
            foreach (var intent in Baskin.Intents(B)) shownIntents[intent.Unit] = intent;
            // Karolar: yıkılan duvar zemine döner, geri alınan duvar yeniden kurulur; yıkık duvarın yerinde alçak moloz. Değişen
            // karonun 3 × 3 komşuluğu yeniden giydirilir (köprü 4 komşuya, ayrık blok 8 komşuya bakar)
            List<int> rebuilt = null;
            for (int k = 0; k < 64; k++)
            {
                string kind = TileKind(B, k % Baskin.N, k / Baskin.N);
                if (tileKinds[k] != kind) { BuildTile(k % Baskin.N, k / Baskin.N, kind); (rebuilt ??= new List<int>()).Add(k); }
            }
            if (rebuilt != null) foreach (var k in rebuilt) SkinAround(B, k);
            // Duvar hasarı (SonSalter_DuvarHasari §2): darbesi değişen duvar (canlandırmasız: Geri al, kayıttan dönüş) ve komşuları yeniden
            // giydirilir (köprü yalnız iki sağlam duvar arasında)
            List<int> restated = null;
            for (int k = 0; k < 64; k++)
                if (tileSkins[k] != null && tileKinds[k] == "wall" && tileSkins[k].AppliedState != CoreWallState(B, k)) (restated ??= new List<int>()).Add(k);
            if (restated != null) foreach (var k in restated) SkinAround(B, k);
            // Ek5-G8a: kartın duvar giydirmesi verildiyse ya da kartın turu geçtiyse (giydirme kalkar, karolar kurala döner) bütün karolar
            // bir kez yeniden giydirilir
            if ((cardTiles.Count > 0 || cardModels.Count > 0) && B.Turn != cardTilesTurn) { cardTiles.Clear(); cardModels.Clear(); cardTilesDirty = true; }
            bool reskinned = rebuilt != null || restated != null || cardTilesDirty;
            if (cardTilesDirty) { cardTilesDirty = false; for (int k = 0; k < 64; k++) SkinTile(B, k); }
            SyncCardModels(B);
            // Çelik pafta: kanal karesi değiştiyse plakalar ve gövde yeniden (aynı kümede bir şey yapmaz)
            if (rebuilt != null) BuildSteelBoard(B);
            if (rebuilt != null) BuildChannels(B);
            // Kural nesneleri (Ek5-G2a): işaretlerden önce, konteynerin asılı olup olmadığı işaretin yüksekliğini belirler
            rules?.Sync(B, m.Hazards);
            var broken = new HashSet<int>(B.Rubble.Select(p => Key(p.X, p.Y)));
            foreach (var k in breaches.Keys.Where(k => !broken.Contains(k) || walls[k]).ToList()) { if (breaches[k] != null) Kill(breaches[k]); breaches.Remove(k); }
            // Yıkık duvar (SonSalter_DuvarHasari §1): kurulumdaki türün kendi _yikik modeli, dönmeden, taş zeminde. Yıkığı olmayan kitte (varsayılan)
            // ve raf duvarında gedik molozu kitin malzemesinden (alçak, karenin içinde, süs); kitin molozu yoksa kırık dolap enkazı basık
            var breachRubble = lib.BreachRubble(Kit, out var breachScale);
            foreach (var k in broken)
                if (!walls[k] && !breaches.ContainsKey(k))
                {
                    var debris = BrokenWall(B, k);
                    if (debris == null && breachRubble != null)
                    {
                        debris = Instantiate(breachRubble, W(k % Baskin.N, k / Baskin.N), Quaternion.Euler(0, lib.BreachRubbleYaw(Kit,k), 0), piecesRoot);
                        debris.name = "Breach rubble"; debris.transform.localScale = breachScale;
                        foreach (var col in debris.GetComponentsInChildren<Collider>()) Kill(col);
                    }
                    if (debris != null) breaches[k] = debris;
                }
            // Çatlak duvarlar (itilen makinenin vuruşu): çizgiler durumdan; yıkılan ve geri alınan duvar bırakır
            SyncCracks(B, reskinned);
            SyncClamps(B);
            // Sis bulutları: canlı sis koyu, önizlemedeki sis soluk
            int smokeLabelsUsed = 0;
            for (int k = 0; k < 64; k++)
            {
                bool live = m.Smoke.Contains(k), ghost = !live && m.SmokePreview.Contains(k);
                SyncFog(k, live, ghost);
                if (!live) continue;
                if (smokeLabelsUsed == smokeLabels.Count) smokeLabels.Add(NewPaperLabel("Smoke tag", 14));
                var tag = smokeLabels[smokeLabelsUsed++];
                tag.SetAnchor(W(k % Baskin.N, k / Baskin.N) + Vector3.up * 0.75f);
                tag.Show(Loc.T("SİS"), graphiteColor, graphiteColor);
                RulePlace(tag, k);
            }
            for (int i = smokeLabelsUsed; i < smokeLabels.Count; i++) smokeLabels[i].SetVisible(false);
            // Tesis odasının kâğıt etiketleri (menfez, kepenk, yük…): örnek tahtada Notes boş, havuz hiç kurulmaz. Kapının etiketi yok,
            // GİRİŞ / ÇIKIŞ kapının kendi tabelasında (Ek5-C5, Ek5-D1b)
            int notesUsed = 0;
            foreach (var (key, text) in m.Notes)
            {
                if (key < 0 || key >= 64 || string.IsNullOrEmpty(text)) continue;
                if (notesUsed == noteLabels.Count) noteLabels.Add(NewPaperLabel("Note tag", 14));
                var note = noteLabels[notesUsed++];
                note.SetAnchor(W(key % Baskin.N, key / Baskin.N) + Vector3.up * (Roof(key) + 0.75f));
                note.Show(text, graphiteColor, graphiteColor);
                RulePlace(note, key);
            }
            for (int i = notesUsed; i < noteLabels.Count; i++) noteLabels[i].SetVisible(false);
            // Dolaplar ve enkaz; yağma görevinin hedefi ikmal sandığı (açılınca açık sandık kalır, kırılırsa enkaz)
            bool loot = Baskin.IsLoot(B);
            for (int y = 0; y < Baskin.N; y++)
            for (int x = 0; x < Baskin.N; x++)
            {
                int k = Key(x, y);
                var o = Baskin.CellAt(B, x, y).O;
                objects.TryGetValue(k, out var piece);
                if (o != null)
                {
                    var look = LookOf(B, o, x, y);
                    if (piece == null || piece.Kind != o.K || piece.Look != look)
                    {
                        if (piece != null) Kill(piece.gameObject);
                        piece = NewObjectPiece(o.K, x, y, loot, look);
                        piece.Kind = o.K; piece.Look = look; piece.X = x; piece.Y = y; piece.name = $"{o.K} {x},{y}";
                        objects[k] = piece;
                    }
                    // Uçuş canlandırması tüpü gizler; durum tüpü hâlâ tutuyorsa yerine döner
                    if (!piece.gameObject.activeSelf) { piece.transform.SetPositionAndRotation(W(x, y), Quaternion.Euler(0, ObjectYaw(o.K, x), 0)); piece.gameObject.SetActive(true); }
                    // Senaryo kartı (Ek5-C4): nesnenin toplam yönü durum dosyasının r'si; prefab'ın kendi gövde yaw'ı düşülür
                    if (cardObjectYaw.Count > 0 && piece.Body != piece.transform && cardObjectYaw.TryGetValue(k, out float cardYaw))
                        piece.transform.rotation = Quaternion.Euler(0, cardYaw - piece.Body.localEulerAngles.y, 0);
                    piece.SetHp(o.Hp, o.Max);
                    // Telsiz istasyonu (22 Aralık 2026): canı modelde (direk ve lambalar), Core'un canından canlandırmasız
                    if (piece.TryGetComponent(out RaidStationLook station)) station.Show(o.Hp, o.Max);
                    piece.SetWorldLabelsVisible(false);
                    // Basınçlı tüp ve kaynak kolu hasar almaz: can etiketi yok. Soğutma ünitesinin etiketi yalnız çelikte (Ek5-D5)
                    if (Tagged(B, o) && (steel || screenLabelPrefab == null || o.K != "cool"))
                    {
                        var tag = PieceLabel(hpLabels, -k - 1, "Object HP");
                        // Revizyon 2 · S6: nesnenin etiketi tepe noktasının 28 px üstünde (Ek 5 çelikte modelin tepesi + 16 px). Telsiz istasyonu sabit
                        // yükseklikte (tepe lambasının üstü; kopan direk etiketi oynatmaz; 22 Aralık 2026)
                        float top = o.K == Baskin.StationKind ? labelPlacement.civilHeight : piece.VisualHeight;
                        if (steel) { tag.SetAnchor(W(x, y) + Vector3.up * top); tag.SetScreenOffset(labelPlacement.building); }
                        else tag.SetAnchor(W(x, y) + Vector3.up * top + cam.transform.up * (PixelWorld * 28));
                        // İkmal sandığı tehdit değil, açılacak şey: etiketi koyu mürekkep; EMP ona da işlemez (zırh işareti kalır)
                        bool crate = loot && Baskin.IsTarget(o.K) && lib.lootCrate != null;
                        var ink = crate ? graphiteColor : Baskin.IsTarget(o.K) || o.K == "spawner" ? lib.threat : graphiteColor;
                        // Telsiz istasyonu etiketinde adını taşır; öbür nesnelerde null
                        string device = o.K == Baskin.StationKind ? Loc.T("İSTASYON") : null;
                        // Ek 4 · E5 B5: telsiz istasyonu rölenin yer etiketi (yeşil simge + pipler), sandık KASA
                        if (steel && device != null) tag.ShowBuilding(device, RaidScreenLabel.Kind.Relay, ink, o.Hp, o.Max);
                        else if (steel && crate) tag.ShowBuilding(Loc.T("KASA"), RaidScreenLabel.Kind.Crate, ink, o.Hp, o.Max);
                        // Ek 5 · Ek5-D5: soğutma ünitesi yalnız adıyla (canı inceleme kartında); kopya dolabı kahverengi, pipli
                        else if (steel && o.K == "cool") tag.ShowBuilding(BuildingTag(o.K), RaidScreenLabel.Kind.Plain, ink);
                        else if (steel && o.K == "spawner") tag.ShowBuilding(BuildingTag(o.K), RaidScreenLabel.Kind.Copy, ink, o.Hp, o.Max);
                        // Sunucu sektörünün hedef dolabı (düğüm, çekirdek) da bina etiketiyle: YZ kırmızısı, pipli; EMP'ye zırhı inceleme kartında
                        else if (steel && Baskin.IsTarget(o.K)) tag.ShowBuilding(BuildingTag(o.K), RaidScreenLabel.Kind.Ai, ink, o.Hp, o.Max);
                        // Ek5-D7a: engel (tel, kalas), hurda, enkaz, koku yayıcı ve kendi odası dışındaki varil ile kereste de adıyla, nötr, pipli
                        else if (steel) tag.ShowBuilding(BuildingTag(o.K), RaidScreenLabel.Kind.Plain, ink, o.Hp, o.Max);
                        else if (screenLabelPrefab != null) tag.ShowHealth(o.Hp, o.Max, ink, Baskin.IsTarget(o.K), o.K == "node" || o.K == "core", null, crate ? graphiteColor : lib.threat, device, machine: true);
                        else tag.Show(device == null ? Loc.F("{0}/{1}", o.Hp, o.Max) : Loc.F("{0} {1}/{2}", device, o.Hp, o.Max), ink, ink);
                        RulePlace(tag, k);
                    }
                    if (rubble.TryGetValue(k, out var rb)) { Kill(rb); rubble.Remove(k); }
                    if (ashes.TryGetValue(k, out var burnt)) { Kill(burnt); ashes.Remove(k); }
                }
                else if (piece != null)
                {
                    Kill(piece.gameObject); objects.Remove(k);
                    // Açılan ikmal sandığı (Teknisyen aldı) açık sandık olarak kalır; uçan (ya da çarpılıp kırılan) basınçlı tüp yerinde
                    // enkaz bırakmaz; kırılan tavan enkazı zaten molozdu, dağılır (yerine dolap enkazı konmaz)
                    if (loot && (B.Carrier != 0 || B.CargoX >= 0) && Baskin.IsTarget(piece.Kind) && lib.lootCrateOpen != null && !rubble.ContainsKey(k))
                        rubble[k] = Instantiate(lib.lootCrateOpen, W(x, y), Quaternion.identity, piecesRoot);
                    // Ek5-G2a: yanan yığının yerinde kül izi, düşen çekirdeğin yerinde sönük kabuğu kalır
                    else if (piece.Kind == "kereste" && lib.rules.ash != null && !ashes.ContainsKey(k))
                        ashes[k] = Instantiate(lib.rules.ash, W(x, y), Quaternion.identity, piecesRoot);
                    else if (piece.Kind == "core" && lib.rules.coreFallen != null && !rubble.ContainsKey(k))
                        rubble[k] = Instantiate(lib.rules.coreFallen, W(x, y), Quaternion.identity, piecesRoot);
                    // Tesis aşama 9: kırılan engel (tel, kalas, hurda) yok olur; yerine dolap enkazı konmaz. Telsiz istasyonunun enkazı yıkılma
                    // efektiyle kalkar: kare yürünebilir (22 Aralık 2026, SonSalter_TelsizIstasyonu §2; Wreck)
                    else if (piece.Kind != "tup" && piece.Kind != "varil" && piece.Kind != "kereste" && piece.Kind != "enkaz" && piece.Kind != Baskin.StationKind && !Baskin.IsBarrier(piece.Kind) && lib.rubble != null && !rubble.ContainsKey(k))
                        rubble[k] = Instantiate(lib.rubble, W(x, y), Quaternion.Euler(0, (x * 37 + y * 53) % 360, 0), piecesRoot);
                }
                else if (m.Rubble.Contains(k) && lib.rubble != null && !rubble.ContainsKey(k))
                    rubble[k] = Instantiate(lib.rubble, W(x, y), Quaternion.identity, piecesRoot);
            }
            // Birimler
            var alive = new HashSet<int>();
            machineOrder.Clear();
            carriers.Clear();
            KillRope();
            foreach (var u in B.Units)
            {
                // Düşen ekip kartları yerinde kalır; Core.UnitAt onları yürüyüş ve atıştan zaten çıkarır. Kaçışta tahliye
                // edilen uzman tahtadan kalkar. Son nefes (Unit.Breath; oda biterken ekiple giden gövde, yalnız tesiste) de kalkar.
                // Tesis aşama 9: düşen köpek, kırılan aygıt ve düşen tutsak da kalkar (yalnız uzmanın gövdesi yatar; örnek tahtada aynı)
                // Tesis aşama 12: Katar'ın kenarından düşen ekip üyesi (Overboard) tahtada yatmaz (gövde değil); geri alınınca parça yeniden kurulur
                // Ek5-Y7a: baskın biterken sedyenin çıkardığı gövde (Marks.Gone) de son nefes gibi kalkar
                if (u.Out || u.Breath || u.Overboard || m.Gone.Contains(u.Id) || (u.Dead && !Baskin.IsSpecialist(u))) continue;
                alive.Add(u.Id);
                var look = LookOf(B, u);
                if (!units.TryGetValue(u.Id, out var p) || p == null || p.Look != look)
                {
                    if (p != null) Kill(p.gameObject);
                    p = NewUnitPiece(u, look);
                    units[u.Id] = p;
                }
                // Taraf değiştiren kişi (sızmacı) baskının ortasında da geçebilir: ceketi ve tabanı eşitlemede
                p.SetTurned(Baskin.IsTurncoat(u));
                // Aygıtın yönü (Dir), makinenin niyet yönü ve tutsağın ekip yönü her eşitlemede (kurulumdan sonra değişebilir)
                FaceUnit(u, p, B.Turn);
                // Yük asansörünün kabinindeki birim tahtada değil: parçası havuzda gizli bekler (kabin inince yeniden görünür),
                // etiketleri yukarıda zaten gizlendi
                if (u.Cab) { p.gameObject.SetActive(false); continue; }
                p.X = u.X; p.Y = u.Y;
                p.gameObject.SetActive(true);
                p.transform.position = W(u.X, u.Y);
                p.SetHp(u.Hp, u.Max);
                p.SetSelected(false);
                // Taraf değiştirenin Acted'ı ekipteki son turundan kalır: o artık makinedir, halkası sırasında yanar
                p.SetSpent(m.Spent.Contains(u.Id) && !Baskin.IsTurncoat(u));
                // Ek 5 (Ek5-C3): makinenin halkası eşitlemede normale döner; sırası makine evresinde verilir (ShowExecuting, FinishExecuting)
                p.SetMachineTurn(RaidPieceState.Turn.Waiting);
                if (u.Side == 'e' && !u.Dead && u.Order > 0) machineOrder[u.Id] = u.Order;
                p.SetDown(u.Dead);
                // İnsan figürü (25 Aralık 2026): yük, yara, sırtta olma ve yön durumdan okunur
                if (p.Figure != null) p.Figure.Read(B, u, m.Carrier);
                p.SetWorldLabelsVisible(false);
                // 25 Aralık 2026: sırtta taşınan kişinin etiketi ve çarpısı yok; parçası taşıyanla gider (FollowCarriedBodies)
                if (u.Dead && Baskin.CarrierOf(B, u) is Baskin.Unit by) { carriers[u.Id] = by.Id; continue; }
                string letter = u.Type switch { "tek" => "T", "emp" => "E", "ana" => "A", "dron" => "D", _ => "B" };
                var hpTag = PieceLabel(hpLabels, u.Id, "Unit HP");
                // Ek 5 · Ek5-D2b (çelik; tasarımın TOP'u ve tag()'i): etiket birimin tepesinde; sıra kutusu ve durum yazısı aynı çapada
                // (ArrangeUnitLabels). Kâğıtta (Revizyon 2 · S6) altlığın önünde (u − 0,24, v + 0,24)
                bool captive = Baskin.IsCaptive(u), dogUnit = Baskin.IsDog(u);
                var unitTop = W(u.X, u.Y) + Vector3.up * UnitTop(u, p);
                Vector2 tagOffset = u.Side == 'e' ? labelPlacement.machine : labelPlacement.pawn;
                if (steel) { hpTag.SetAnchor(unitTop); hpTag.SetScreenOffset(tagOffset); }
                else hpTag.SetAnchor(W(u.X, u.Y) + new Vector3(-0.24f, 0.02f, -0.24f));
                // Tesis aşama 9: uzman olmayan ekip biriminin etiketi köprünün adıyla (aygıtta kalan tur, tutsakta kalan tur; son turda
                // kırmızı); tutsak makinenin tür işaretini korur
                bool tagged = m.Tags.TryGetValue(u.Id, out var unitTag) && !string.IsNullOrEmpty(unitTag.text);
                var hpInk = u.Side == 'e' || u.Dead || tagged && unitTag.urgent ? lib.threat : graphiteColor;
                int hpNow = u.Dead ? 0 : u.Hp; bool plated = !u.Dead && u.Armor > 0;
                if (steel)
                {
                    // Yazı yok (SonSalter_BaskinYenileme PROMPT §5); yalnız aygıtın ve tutsağın kalan turu, cıvatalı makine
                    if (u.Side == 'e' || captive) hpTag.ShowMachine(hpNow, u.Max, plated, tagged ? unitTag.text : null, captive);
                    else hpTag.ShowPawn(hpNow, u.Max, plated, u.Id == m.Carrier, tagged && !dogUnit ? unitTag.text : null);
                }
                else if (screenLabelPrefab != null)
                {
                    hpTag.ShowHealth(hpNow, u.Max, hpInk, false, plated, u.Side == 'e' || captive ? lib.Glyph(u.Type) : null, lib.threat,
                        tagged ? unitTag.text : u.Side == 'p' ? u.PersonName : null, machine: u.Side == 'e' || captive);
                }
                else hpTag.Show(Loc.F("{0} {1}/{2}", letter, hpNow, u.Max), hpInk, hpInk);
                // Ek 5 (Ek5-D1b): ekip birimi (uzman, köpek, aygıt, tutsak) seçiliyken ya da üstündeyken, makine üstündeyken ve sırasında; durum
                // yazısı (DÜŞTÜ, KİLİTLİ, UYANDI…) biriminin etiketiyle birlikte
                var unitRule = u.Side == 'e' ? LabelRule.Machine : LabelRule.Pawn;
                RuleUnit(hpTag, unitRule, u);
                bool justWoke = u.Side == 'e' && !u.Dead && JustWoke(B, u.Id);
                if (justWoke)
                {
                    // UYANDI: kırmızı kenarlı kutu; çelikte sıra kutusunun (yoksa etiketin) solunda (ArrangeUnitLabels; tasarımda yok)
                    var wokeLabel = PieceLabel(stateLabels, u.Id, "Unit state", 14);
                    if (steel)
                    {
                        wokeUnits.Add(u.Id);
                        wokeLabel.SetAnchor(unitTop);
                        wokeLabel.ShowBuilding(Baskin.IsDefense(B) ? Loc.T("GELDİ") : Loc.T("UYANDI"), RaidScreenLabel.Kind.Ai, lib.threat);
                    }
                    else wokeLabel.SetAnchor(W(u.X, u.Y) + Vector3.up * p.VisualHeight + cam.transform.up * (PixelWorld * 22));
                    // Tesis aşama 11: savunmada makine uyanmaz, dalgayla ya da terk edilen odadan gelir: GELDİ
                    if (!steel) wokeLabel.Show(Baskin.IsDefense(B) ? Loc.T("GELDİ") : Loc.T("UYANDI"), lib.threat, lib.threat);
                    RuleUnit(wokeLabel, unitRule, u);
                }
                // Ek 4 · E5 B5: çelikte TUR BİTTİ yok (tasarımın harcanmış uzmanında yazı yok) ve yük etiketin çantası (YÜKLÜ yazısı yok)
                else if (steel ? (u.Dead || u.Locked || u.Frozen) : (u.Dead || m.Spent.Contains(u.Id) || u.Locked || u.Frozen || u.Id == m.Carrier))
                {
                    var state = PieceLabel(stateLabels, u.Id, "Unit state", 14);
                    // Çelikte etiketin üstünde (altı modele gelirdi; tasarımda yok)
                    if (steel) { state.SetAnchor(unitTop); state.SetScreenOffset(tagOffset + new Vector2(0, (screenLabelPrefab.Style.unitHeight + screenLabelPrefab.Style.height) / 2 + screenLabelPrefab.Style.labelGap)); }
                    else state.SetAnchor(hpTag.transform.position - cam.transform.up * 0.30f);
                    // Kriyo hattında donan birim yürüyemez (kilit gibi); kenarı buz renginde
                    bool frozen = !u.Dead && !u.Locked && u.Frozen;
                    state.Show(u.Dead ? Loc.T("DÜŞTÜ") : u.Locked ? Loc.T("KİLİTLİ") : frozen ? Loc.T("DONDU") : u.Id == m.Carrier ? Loc.T("YÜKLÜ") : Loc.T("TUR BİTTİ"), hpInk, frozen ? lib.hazardFreeze : hpInk);
                    RuleUnit(state, unitRule, u);
                }
                // Yatan figür ve DÜŞTÜ yazısı yeter: çarpı yalnız yedek harf taşında
                if (u.Dead && p.Figure == null)
                {
                    if (!downMarks.TryGetValue(u.Id, out var mark)) { mark = Mark("Down graphite cross", W(u.X, u.Y), 0.10f); downMarks[u.Id] = mark; }
                    mark.transform.position = W(u.X, u.Y) + Vector3.up * 0.11f;
                    mark.SetLines(new List<(Vector3, Vector3)> { (new Vector3(-0.25f, 0, -0.25f), new Vector3(0.25f, 0, 0.25f)), (new Vector3(-0.25f, 0, 0.25f), new Vector3(0.25f, 0, -0.25f)) }, lib.threat, PixelWorld * 2.8f);
                    mark.gameObject.SetActive(true);
                }
                if (shownIntents.TryGetValue(u.Id, out var intent))
                {
                    var order = PieceLabel(orderLabels, u.Id, "Order flag", 20);
                    // Çelikte sıra kutusu (Ek 5; tasarımın orderBox'ı) makinenin etiketiyle aynı çapada: etiketi açıkken soluna bitişik, değilse
                    // tepenin 24 px üstünde (ArrangeUnitLabels). Kâğıtta tepe noktasının 48 px üstünde, 15 px sağda
                    if (steel) order.SetAnchor(unitTop);
                    else order.SetAnchor(W(u.X, u.Y) + Vector3.up * p.VisualHeight + cam.transform.up * (PixelWorld * (34 + 14)) + cam.transform.right * (PixelWorld * 15));
                    string kind = intent.Kind == "repair" ? Loc.T("ONARIM") : intent.Kind == "shoot" ? Loc.T("ATEŞ") : Loc.T("VURUŞ");
                    Color border = lib.threat;
                    border.a = 1;
                    order.SetOpacity(1);
                    order.SetPaperColor(paperColor);
                    if (steel) order.ShowOrder(intent.Order.ToString(), RaidScreenLabel.Order.Normal);
                    else if (screenLabelPrefab != null) order.ShowFlag(intent.Order.ToString(), lib.threat, border);
                    else order.Show(Loc.F("{0} {1}", intent.Order, kind), lib.threat, border, false);
                    RuleUnit(order, LabelRule.Order, u);
                }
            }
            foreach (var id in units.Keys.Where(id => !alive.Contains(id)).ToList()) { if (units[id] != null) Kill(units[id].gameObject); units.Remove(id); }
            FollowCarriedBodies();

            // Karo vurguları. Ek 4 · E5 B3b: tasarımın işaretleri hazırsa (design) yürüyüş, hedef, yetenek hedefi, çıkış, menfez, savunmanın
            // GELİYOR ve GELDİ kareleri ile seçim onlarla çizilir (RefreshDesign); karşılığı olmayanlar (onarımın soluk örtüsü, kopya,
            // örnek tahtanın uyanma iğneleri) bugünkü çizimiyle kalır.
            bool dz = design != null, defense = Baskin.IsDefense(B);
            dWalk.Clear(); dTarget.Clear(); dBrackets.Clear(); dGate.Clear(); dIncoming.Clear(); dRings.Clear(); dSolid.Clear(); dVent.Clear(); dArea.Clear(); dCut.Clear(); dDone.Clear();
            dGhost.Clear(); dWake.Clear();
            for (int k = 0; k < 64; k++)
            {
                Color c = default; bool on = false;
                if (m.Moves.Contains(k) && !dz) { c = lib.move; on = true; }
                // Tehlike onarımdan önce gelir: tasarım işaretleri açıkken karede tasarımın hedefi çizilir, onarım örtüsüne düşülmez
                if (m.Danger.Contains(k)) { if (!dz) { c = Alpha(lib.threat, 0.12f); on = true; } }
                else if (m.Heal.Contains(k)) { c = lib.heal; on = true; }
                else if (m.Targets.Contains(k) && !on && !dz) { c = Alpha(lib.target, 0.10f); on = true; }
                tint[k].enabled = on;
                if (on) SetColor(tint[k], c);
                frames[k].SetActive(m.Targets.Contains(k) && !dz);
                // Duvar karesindeki hedef (Madenci'nin dinamiti) bloğun üstünde çizilir
                var tile = W(k % Baskin.N, k / Baskin.N);
                frames[k].transform.position = tile + Vector3.up * (Roof(k) > 0 ? WallTop + 0.01f : 0.03f);
                tint[k].transform.position = tile + Vector3.up * (Roof(k) > 0 ? WallTop : 0.02f);
                moveFrames[k].gameObject.SetActive(m.Moves.Contains(k) && !dz);
                moveHatches[k].gameObject.SetActive(modelMoves[k] == null && m.Moves.Contains(k) && !m.Danger.Contains(k) && !dz);
                if (modelMoves[k] != null) modelMoves[k].SetActive(m.Moves.Contains(k) && !m.Danger.Contains(k) && !dz);
                bool hit = m.Danger.Contains(k) && !dz;
                dangerFrames[k].gameObject.SetActive(hit);
                dangerHatches[k].gameObject.SetActive(hit && modelHits[k] == null);
                if (modelHits[k] != null) modelHits[k].SetActive(hit);
                if (hit)
                {
                    dangerFrames[k].SetFrame(0.90f, 0.023f, Alpha(lib.threat, 0.9f), false);
                    dangerHatches[k].SetHatch(0.98f, Alpha(lib.threat, 0.5f), 0.019f, false);
                }
                // Ek5-I8 (Ek5-V445): kalkan ve onarım hedefinin kesik çerçevesi yalnız tasarım işaretleri yokken; tasarımın karesinde (A5) hedefi ok söyler
                repairFrames[k].gameObject.SetActive(m.Heal.Contains(k) && !dz);
                // Savunmada (tasarımın R10'u) gelecek turun kareleri GELİYOR, GELDİ makinesinin karesi halka. Ek5-H2 (Ek5-S167 a; aboard8.js
                // :148 hl.rings): saldırıda uyanma karesi de tasarımın düz kırmızı halkası; nişangâh (spawnMarker) ve eski halka yalnız tasarım
                // işaretleri yokken
                bool designSpawn = dz && m.Spawns.Contains(k);
                // Ek5-H2 (Ek5-S163 a; aboard8.js :150 hl.ghost): kopya niyetinin hedefi tasarımın hayaleti; eski kesik halka ve GhostRing yalnız
                // tasarım işaretleri yokken
                bool designClone = dz && m.Clones.Contains(k) && !m.Spawns.Contains(k);
                wakeRings[k].gameObject.SetActive(m.Spawns.Contains(k) && !designSpawn);
                ghostRings[k].gameObject.SetActive(!dz && modelClones[k] == null && m.Clones.Contains(k) && !m.Spawns.Contains(k));
                if (modelClones[k] != null) modelClones[k].SetActive(!dz && m.Clones.Contains(k) && !m.Spawns.Contains(k));
                exitFrames[k].gameObject.SetActive(m.Exits.Contains(k) && !dz);
                if (spawnMarks[k] != null) spawnMarks[k].SetActive(m.Spawns.Contains(k) && !designSpawn);
                if (!dz) continue;
                if (m.Moves.Contains(k)) dWalk.Add(k);
                if (m.Danger.Contains(k)) dTarget.Add(k);
                if (m.Targets.Contains(k)) dBrackets.Add(k);
                if (m.Area.Contains(k)) dArea.Add(k);
                if (m.Exits.Contains(k)) dGate.Add(k);
                var cell = Baskin.CellAt(B, k % Baskin.N, k / Baskin.N);
                if (cell.T == "wall" || cell.O != null) dSolid.Add(k);
                if (cell.Vent > 0 && cell.T != "wall") dVent.Add(k);
                if (designSpawn && defense)
                {
                    int sx = k % Baskin.N, sy = k / Baskin.N;
                    if (B.Units.Any(u => u.Side == 'e' && !u.Dead && Baskin.OnBoard(u) && u.X == sx && u.Y == sy)) dRings.Add(k); else dIncoming.Add(k);
                }
                else if (designSpawn)
                {
                    dRings.Add(k);
                    // 22 Aralık 2026: halka yuvanın arkasında kalıyordu; boş uyanma karesinde doğacak robotun hayaleti de durur (karede biri ya
                    // da nesne varsa uyanma olmaz ya da engellenir: hayalet yok)
                    // Hayalet oyuncu ve makine evresinde (bitmiş tahtada uyanma olmaz)
                    if (cell.O == null && Baskin.UnitAt(B, k % Baskin.N, k / Baskin.N) == null && (B.Phase == "player" || B.Phase == "enemy")) dWake.Add(k);
                }
                if (designClone) dGhost.Add(k);
            }
            var selected = B.Units.FirstOrDefault(u => u.Id == m.Selected && Baskin.OnBoard(u));
            selectionFrame.gameObject.SetActive(selected != null && !dz);
            selectionFill.enabled = selected != null && !dz;
            if (selected != null)
            {
                selectionFrame.transform.position = W(selected.X, selected.Y) + Vector3.up * 0.045f;
                selectionFill.transform.position = W(selected.X, selected.Y) + Vector3.up * 0.021f;
            }
            if (dz)
            {
                // Kaçışta kapı kareleri ÇIKIŞ (tesisin batı geçidi ya da örnek tahtanın girişi); değilse işaretsiz (Ek 5)
                dExit = B.Escape;
                dSel = selected != null ? Key(selected.X, selected.Y) : -1;
                dHover = m.Hover >= 0 && m.Hover < 64 ? m.Hover : -1;
                dNoHover = dNoSel = false;
                if (hoverFrame != null) hoverFrame.SetActive(false);
                RefreshDesign();
            }
            SyncCloneGhosts(m);
            SyncWakeGhosts();
            pickable.Clear(); pickable.UnionWith(m.Moves); pickable.UnionWith(m.Targets);
            // Niyet okları (Revizyon 2 · S9-C/C2): türe göre kalınlık, yay ve rozet; gölge (1,5; 2) α .28; her zaman üstte
            int shadowsUsed = 0, extrasUsed = 0, badgesUsed = 0;
            foreach (var badge in badgeLabels) badge.gameObject.SetActive(false);
            for (int i = 0; i < m.Arrows.Count; i++)
            {
                if (i == arrows.Count) arrows.Add(NewArrow("Intent"));
                var a = m.Arrows[i];
                arrows[i].gameObject.SetActive(true);
                var intent = shownIntents.Values.FirstOrDefault(j => j.FromX == a.fx && j.FromY == a.fy && j.TargetX == a.tx && j.TargetY == a.ty);
                if (intent != null) intentArrowByUnit[intent.Unit] = arrows[i];
                string arrowKind = intent?.Kind ?? (m.ArrowKinds.TryGetValue(a, out var markedKind) ? markedKind : "shoot");
                // Ek 4 · E5 B5, Ek5-D3: saldırı, kalkan, kopya ve kurma çelikte ekran katmanında (3B ok ve gölgesi kurulur ama çizilmez)
                bool overlay = steel && intentLayer != null && OverlayKind(arrowKind);
                DrawIntent(arrows[i], arrowKind, a.fx, a.fy, a.tx, a.ty, overlay, ref shadowsUsed, ref extrasUsed, ref badgesUsed);
                arrows[i].GetComponent<MeshRenderer>().enabled = !overlay;
                if (shadowsUsed > 0) arrowShadows[shadowsUsed - 1].GetComponent<MeshRenderer>().enabled = !overlay;
                if (overlay)
                {
                    // Telsiz istasyonu kare değil nokta hedef (tasarımın rölesi, R10): ok istasyonun gövdesinde biter. Dron komşu kareye düz atar (Ek5-S110)
                    bool neighbour = Mathf.Max(Mathf.Abs(a.tx - a.fx), Mathf.Abs(a.ty - a.fy)) == 1;
                    int index = intentLayer.Add(new RaidIntentLayer.Arrow
                    {
                        Kind = RaidIntentLayer.KindOf(arrowKind), From = W(a.fx, a.fy), To = W(a.tx, a.ty), Curve = intentLayer.Style.CurveFor(arrowKind, neighbour),
                        Point = Baskin.CellAt(B, a.tx, a.ty).O?.K == Baskin.StationKind, OnUnit = Baskin.UnitAt(B, a.tx, a.ty) != null,
                        Faded = intent != null && m.FadedUnits.Contains(intent.Unit),
                    });
                    if (intent != null) intentOverlay[intent.Unit] = index;
                }
            }
            // Patlama: ok yok; dört komşuya kısa çıkış okları (0,30 → 0,66 birim, uç 12 px)
            foreach (var blast in shownIntents.Values.Where(ShowsBlast))
            {
                var center = W(blast.FromX, blast.FromY) + Vector3.up * 0.16f;
                foreach (var d in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                {
                    var arrow = Extra(extrasUsed++);
                    arrow.Set(center + d * 0.30f, center + d * 0.66f, lib.intent, false, PixelWorld * 2.4f, 0, 0, true, PixelWorld * 12);
                    Shadow(shadowsUsed++, center + d * 0.30f, center + d * 0.66f, false, PixelWorld * 2.4f, 0, true, PixelWorld * 12);
                }
            }
            // Sise kesilen niyet: gri kesik çizgi sisli kareye kadar, ucu yok. Söndürme bulutuna kesilen (niyetin kendi işareti; aynı
            // karede sis ve bulut varsa motorun seçtiği) aynı çizgi bulutun renginde (sis gri, bulut beyaz)
            // Rev6: buluta kesilen okun rengi rules.bulut'un mürekkebi (stil yoksa eski soğuk gri)
            var cloudCut = RuleStyleFor(RuleStyles, B.Ev?.Id, "cloud")?.Ink ?? lib.hazardCloudEdge;
            foreach (var cut in m.SmokedArrows)
            {
                // Ek5-G6 (D3 devri; PROMPT :1237, astates8.js :142 faded): çelikte uçsuz 3B kesik çizgi yerine ekran katmanında soluk ok, hedef
                // kareye kadar, uçlu. Sise kesilen niyet de aynı kural (planın varsayımı)
                if (steel && intentLayer != null && OverlayKind(cut.kind))
                {
                    bool near = Mathf.Max(Mathf.Abs(cut.tx - cut.fx), Mathf.Abs(cut.ty - cut.fy)) == 1;
                    cutOverlay[Key(cut.fx, cut.fy)] = intentLayer.Add(new RaidIntentLayer.Arrow
                    {
                        Kind = RaidIntentLayer.KindOf(cut.kind), From = W(cut.fx, cut.fy), To = W(cut.tx, cut.ty), Curve = intentLayer.Style.CurveFor(cut.kind, near),
                        Faded = true, OnUnit = Baskin.UnitAt(B, cut.tx, cut.ty) != null,
                    });
                    continue;
                }
                var arrow = Extra(extrasUsed++);
                var from = W(cut.fx, cut.fy) + Vector3.up * (cut.kind == "lob" ? 0.8f : 0.30f);
                var to = W(cut.tx, cut.ty) + Vector3.up * 0.30f;
                var dir = (to - from).normalized;
                float rise = cut.kind == "lob" ? RisePx(Mathf.Max(0.4f * Vector3.Distance(from, to) / PixelWorld, 90)) : cut.kind == "shoot" ? 0 : RisePx(20);
                arrow.Set(from + dir * 0.24f, to - dir * 0.18f, Alpha(cut.cloud ? cloudCut : graphiteColor, cut.cloud ? 0.85f : 0.7f), true, PixelWorld * 3.4f, rise, 0, false);
            }
            for (int i = m.Arrows.Count; i < arrows.Count; i++) arrows[i].gameObject.SetActive(false);
            for (int i = shadowsUsed; i < arrowShadows.Count; i++) arrowShadows[i].gameObject.SetActive(false);
            for (int i = extrasUsed; i < extraArrows.Count; i++) extraArrows[i].gameObject.SetActive(false);
            SyncIntentPushes(B);
            SyncFacility(m);
            SyncGear(B, m);
            SyncHazards(B, m.Hazards);
            SyncRuleDamage(B, m);
            SyncGuideTab();
            ApplyLabelFocus();
            SyncLiftCover();
            SyncHalos();
        }

        // ------------------------------------------------------------------ tesis hamleleri (aşama 7)
        /// <summary>
        /// Tesis odasının durum işaretleri (<see cref="Marks.Ambush"/>, <see cref="Marks.Cargo"/>, <see cref="Marks.Focus"/>): pusunun kareleri
        /// yeşil karo boyası, yerdeki yük küçük bir sandık parçası (karenin köşesinde; ayakta
        /// birimle üst üste binmez), odak grafit çerçeve. Boya makine evresi boyunca kalır (evrede Sync yok); Core sildikten sonraki Sync'te
        /// kaybolur. Örnek tahtada alanlar boş: hiçbir şey kurulmaz.
        /// </summary>
        void SyncFacility(Marks m)
        {
            PaintArea(ambushFills, m.Ambush, "Ambush", 0.02f, lib.areaPaint);
            if (m.Cargo >= 0 && m.Cargo < 64) ShowCargo(m.Cargo);
            else if (cargoPiece != null) cargoPiece.SetActive(false);
            ShowCarried(m.Carrier);
            if (focusFrame != null)
            {
                bool focus = m.Focus >= 0 && m.Focus < 64;
                focusFrame.SetActive(focus);
                if (focus) focusFrame.transform.position = W(m.Focus % Baskin.N, m.Focus / Baskin.N) + Vector3.up * (Roof(m.Focus) > 0 ? WallTop + 0.02f : 0.05f);
            }
        }

        /// <summary>Yerdeki yükün parçası (tembel): ikmal sandığı × 0,45, çarpıştırıcısız; sandık parçası yoksa küçük grafit kare.</summary>
        void ShowCargo(int k)
        {
            if (cargoPiece == null)
            {
                if (lib.lootCrate != null)
                {
                    var crate = Instantiate(lib.lootCrate, piecesRoot);
                    crate.name = "Floor cargo";
                    crate.SetWorldLabelsVisible(false);
                    foreach (var col in crate.GetComponentsInChildren<Collider>(true)) Kill(col);
                    crate.transform.localScale = crate.transform.localScale * 0.45f;
                    cargoPiece = crate.gameObject;
                }
                else cargoPiece = Frame("Floor cargo", Vector3.zero, graphiteColor, 0.34f, PixelWorld * 3);
            }
            // Karenin güney-doğu köşesi (kameraya yakın sağ): karede ayakta duran ya da yatan birimle üst üste binmez
            cargoPiece.transform.position = W(k % Baskin.N, k / Baskin.N) + new Vector3(0.27f, 0.03f, -0.27f);
            cargoPiece.SetActive(true);
        }

        /// <summary>
        /// Taşınan yük (Ek 5 · Ek5-C7): taşıyan birimin kök düğümüne bağlı, onunla yürür; taşıyan yoksa gizli. Parça taşıyanla birlikte
        /// silinirse (çıkan birim) sonraki taşıyanda yeniden kurulur. Tıklanmaz: çarpıştırıcısı yok.
        /// </summary>
        void ShowCarried(int carrier)
        {
            if (lib.carriedLoad == null) return;
            if (!units.TryGetValue(carrier, out var p) || p == null) { HideCarried(); return; }
            if (carriedPiece == null)
            {
                carriedPiece = Instantiate(lib.carriedLoad, piecesRoot);
                carriedPiece.name = "Carried load";
                foreach (var col in carriedPiece.GetComponentsInChildren<Collider>(true)) Kill(col);
            }
            // Figürün kucağında; köpekte (ve yedek harf taşında) sağ önünde
            if (p.Figure != null) p.Figure.Hold(carriedPiece.transform, CarriedLoadYaw);
            else
            {
                carriedPiece.transform.SetParent(p.transform, true);
                carriedPiece.transform.SetPositionAndRotation(p.transform.position + CarriedLoadAt, Quaternion.Euler(0, CarriedLoadYaw, 0));
            }
            carriedPiece.SetActive(true);
        }

        void HideCarried() { if (carriedPiece != null) carriedPiece.SetActive(false); }

        // ------------------------------------------------------------------ tesis ekipmanı (aşama 9)
        /// <summary>Birimin parçası: kütüphanenin türü (aygıt ve köpek atanmamışsa yedek piyon ölçekli); yönü <see cref="UnitYaw"/>,
        /// makineyi ardından <see cref="FaceUnit"/> niyetine çevirir. Kızgın görünüşte (<see cref="LookOf(Baskin.BState, Baskin.Unit)"/>)
        /// yalnız gövde iner, taban ve halka yüzeyde kalır.</summary>
        RaidPiece NewUnitPiece(Baskin.Unit u, RaidPieceLibrary.Look look = RaidPieceLibrary.Look.Normal)
        {
            var p = Instantiate(lib.Unit(u, look), W(u.X, u.Y), Quaternion.Euler(0, UnitYaw(u, null), 0), piecesRoot);
            p.Look = look; p.Sink(lib.rules.troughSink);
            if (p.Figure != null) { p.Figure.Dress(u); p.Rebind(); }
            else if (!lib.HasOwnPiece(u.Type)) p.transform.localScale = lib.FallbackScale(u.Type);
            p.Kind = u.Type; p.name = $"{u.Type} #{u.Id}";
            p.SetStateStyle(lib.pieceState);
            return p;
        }

        /// <summary>Duran parçayı öteki görünüşüyle yerinde yeniden kurar (robot yürürken oluktan çıkar ya da oluğa varır): yeri, yönü,
        /// canı ve halkasının hâli aynı kalır. Görünüş aynıysa parça da aynıdır.</summary>
        RaidPiece Relook(RaidPiece p, Baskin.Unit u, RaidPieceLibrary.Look look)
        {
            if (p.Look == look) return p;
            var fresh = NewUnitPiece(u, look);
            fresh.transform.SetPositionAndRotation(p.transform.position, p.transform.rotation);
            fresh.X = p.X; fresh.Y = p.Y;
            fresh.SetHp(u.Hp, u.Max);
            fresh.SetSelected(false);
            fresh.SetMachineTurn(p.MachineTurn);
            fresh.SetWorldLabelsVisible(false);
            units[u.Id] = fresh;
            Kill(p.gameObject);
            return fresh;
        }

        /// <summary>Aygıtın dünya yönü: parçanın burnu (−Z) <see cref="Baskin.Dirs"/> yönüne (0 kuzey +Z, 1 doğu +X, 2 güney, 3 batı).</summary>
        public static float GadgetYaw(int dir) => 180 + 90 * dir;

        /// <summary>Yönlü niyeti olmayan makinenin yaw'ı (Ek 5 · Ek5-C4: tasarımın three −135°'si, states7.js <c>face()</c>).</summary>
        public const float DefaultMachineYaw = 135;

        /// <summary>Piyonun ve köpeğin kök yaw'ı: prefab'ın gövdesi −45°, toplam 0 (Ek5-V18; harf GLB'de kameraya dönük).</summary>
        const float TeamYaw = 45;

        /// <summary>Ele geçirilen makine: YZ makinelerinin dinlenme yönünün tam tersi (ekibin tarafı).</summary>
        public const float CaptiveYaw = DefaultMachineYaw + 180;

        /// <summary>Üreticinin kurduğu odada doğu kenarındaki (x = 7) kopya dolabı yüzünü odaya, batıya döner (Ek5-S19).</summary>
        const float EastCabinetYaw = 90;

        /// <summary>Taşınan yükün yeri (karenin ortasından) ve yaw'ı (Ek 5 · Ek5-C7: PROMPT_rev6_ek5.md §5.2 ortak/yuk, three (0,22; 0,1; 0,24) ve −45°).
        /// −45° Unity'de 45'tir; GLB içe aktarımı modeli yarım tur döndürdüğünden (kapı, vana gibi) 180 eklenir: lamba piyonun uzağında, sağda.</summary>
        public static readonly Vector3 CarriedLoadAt = new Vector3(0.22f, 0.1f, -0.24f);
        public const float CarriedLoadYaw = 45 + 180;

        /// <summary>
        /// Makinenin yönü niyetinden (Ek 5 · Ek5-C4): modelin önü (−Z) hedef kareye, −atan2(Δu; Δv). Hedefi olmayan ya da kendi karesine
        /// düşen (su basmış kare) niyette niyetin yönü (<see cref="Baskin.Dirs"/>). Yönsüz niyette (patlama makinenin çevresini vurur) ve
        /// niyet yokken null.
        /// </summary>
        public static float? IntentYaw(Baskin.IntentView intent)
        {
            if (intent == null || intent.Kind == "blast") return null;
            int du = intent.HasTarget ? intent.TargetX - intent.FromX : 0, dv = intent.HasTarget ? intent.TargetY - intent.FromY : 0;
            if (du == 0 && dv == 0)
            {
                if (intent.Dir < 0 || intent.Dir >= Baskin.Dirs.Length) return null;
                du = Baskin.Dirs[intent.Dir][0]; dv = Baskin.Dirs[intent.Dir][1];
            }
            return FacingYaw(du, dv);
        }

        /// <summary>Önü −Z olan modelin (Δu; Δv) karesine baktığı Unity yaw'ı (v güneye, −Z'ye artar).</summary>
        public static float FacingYaw(float du, float dv) => -Mathf.Atan2(du, dv) * Mathf.Rad2Deg;

        /// <summary>
        /// Birimin kök yaw'ı: piyon, köpek ve taraf değiştiren uzman <see cref="TeamYaw"/> (toplam 0), aygıt <see cref="GadgetYaw"/>,
        /// tutsak <see cref="CaptiveYaw"/>, makine niyetine (<see cref="IntentYaw"/>), niyetsiz <see cref="DefaultMachineYaw"/>.
        /// </summary>
        public static float UnitYaw(Baskin.Unit u, Baskin.IntentView intent)
        {
            if (Baskin.IsGadget(u)) return u.Dir >= 0 && u.Dir < 4 ? GadgetYaw(u.Dir) : TeamYaw;
            if (Baskin.IsCaptive(u)) return CaptiveYaw;
            return IsMachine(u) ? IntentYaw(intent) ?? DefaultMachineYaw : TeamYaw;
        }

        /// <summary>YZ'nin makinesi (tutsak değil; taraf değiştiren uzman piyon kalır).</summary>
        static bool IsMachine(Baskin.Unit u) => u.Side == 'e' && !Baskin.IsTurncoat(u);

        /// <summary>Nesnenin kök yaw'ı: kopya dolabı doğu kenarında (x = 7) 90, öteki yerlerde ve öteki nesnelerde 0 (yön prefab'ın
        /// gövdesinde: kasa −90, vana 180).</summary>
        public static float ObjectYaw(string kind, int x) => kind == "spawner" && x == Baskin.N - 1 ? EastCabinetYaw : 0;

        /// <summary>
        /// Aygıtın, tutsağın ve makinenin yönü her eşitlemede (<see cref="UnitYaw"/>); piyona ve köpeğe dokunmaz. Senaryo kartında yönlü
        /// niyeti olmayan makine, kartın turunda durum dosyasının yönünde (<see cref="SetCardYaws"/>).
        /// </summary>
        void FaceUnit(Baskin.Unit u, RaidPiece p, int turn)
        {
            if (!IsMachine(u) && !Baskin.IsGadget(u) && !Baskin.IsCaptive(u)) return;
            shownIntents.TryGetValue(u.Id, out var intent);
            float yaw = UnitYaw(u, intent);
            if (cardMachineYaw.Count > 0 && turn == cardTurn && IsMachine(u) && (IntentYaw(intent) == null || cardMachineForced.Contains(u.Id))
                && cardMachineYaw.TryGetValue(u.Id, out float card)) yaw = card;
            p.transform.rotation = Quaternion.Euler(0, yaw, 0);
        }

        /// <summary>
        /// Senaryo kartlarının yönleri (durum dosyasının r'si; Unity Y = −r × 180/π, PROMPT §7.0): nesneler kare anahtarıyla (y × 8 + x),
        /// makineler kimlikle. Makinenin yönü yalnız Core'da yönlü niyeti yokken kullanılır (tasarımın yürüyen ya da niyeti iptal edilen
        /// makinesi); <paramref name="forced"/>'daki makinelerde niyeti olsa da (Ek5-G8a, C4 devri: durum dosyasında açık <c>r</c>'si olan
        /// makine). Yeni kurulumda (<see cref="Build"/>) silinir; sonraki <see cref="Sync"/>'te uygulanır. Oyun çağırmaz.
        /// </summary>
        public void SetCardYaws(IReadOnlyDictionary<int, float> objectYaws, IReadOnlyDictionary<int, float> machineYaws, int turn, IEnumerable<int> forced = null)
        {
            cardObjectYaw.Clear(); cardMachineYaw.Clear(); cardMachineForced.Clear();
            foreach (var kv in objectYaws) cardObjectYaw[kv.Key] = kv.Value;
            foreach (var kv in machineYaws) cardMachineYaw[kv.Key] = kv.Value;
            if (forced != null) cardMachineForced.UnionWith(forced);
            cardTurn = turn;
        }

        /// <summary>
        /// Ek5-G8a: senaryo kartının duvar giydirmesi (tasarımın durum dosyasından: duvar, duvar2 ve açık köprüler; kare anahtarı y × 8 + x).
        /// Kartın turunda ve karo duvarken <see cref="RaidTileMask.For(Baskin.BState,int,int)"/>'in yerine geçer; anahtarı olmayan karo kuralla
        /// giydirilir. Sonraki <see cref="Sync"/>'te bütün karolar bir kez yeniden giydirilir; kartın turu geçince ve yeni kurulumda
        /// (<see cref="Build"/>) silinir.
        /// null ya da boş: kart giydirmesi yok. Oyun çağırmaz.
        /// </summary>
        public void SetCardTiles(IReadOnlyDictionary<int, RaidTileMask.Dress> tiles, int turn)
        {
            cardTiles.Clear();
            if (tiles != null) foreach (var kv in tiles) cardTiles[kv.Key] = kv.Value;
            cardTilesTurn = turn;
            cardTilesDirty = true;
        }

        /// <summary>
        /// Ek5-G8b: senaryo kartının duvar modelleri (kare anahtarı y × 8 + x → prefab ve Unity Y açısı): kitte karşılığı olmayan blok (tasarımın
        /// EDDY <c>duvar3</c>'ü, <c>Rev3Raid/Wall3_sea</c>; G2b devri). Kartın turunda ve karo duvarken karonun gövdesi ve köprüleri gizlenir,
        /// prefab karenin ortasına kurulur (<see cref="SetCardTiles"/> ile aynı tur; kartın turu geçince ya da yeni kurulumda kalkar, karo
        /// kurala döner). Sonraki <see cref="Sync"/>'te uygulanır. null ya da boş: model yok. Oyun çağırmaz.
        /// </summary>
        public void SetCardModels(IReadOnlyDictionary<int, (GameObject Prefab, float Yaw)> models, int turn)
        {
            cardModels.Clear();
            if (models != null) foreach (var kv in models) if (kv.Value.Prefab != null) cardModels[kv.Key] = kv.Value;
            cardTilesTurn = turn;
            cardTilesDirty = true;
        }

        /// <summary>
        /// Ek5-G8b: ekran etiketi tuvalindeki sahipsiz kutuları (hiçbir <see cref="RaidWorldLabel"/>'ın <see cref="RaidWorldLabel.Box"/>'ı olmayan)
        /// kaldırır. Kutuyu etiketin <c>OnDestroy</c>'u siler; düzenleme modunda (yükleyici, EditMode testleri) <see cref="Kill"/>'ın
        /// DestroyImmediate'i bu geri çağrıyı çalıştırmaz, aynı açılışta kurulan ikinci tahtada önceki tahtanın kutuları kalırdı. Yalnız
        /// düzenleme modunda çağrılır; kutuları yalnız bu tahta kurar (<see cref="NewPaperLabel"/>).
        /// </summary>
        void SweepScreenLabels()
        {
            if (screenLabelCanvas == null) return;
            var owned = new HashSet<RaidScreenLabel>();
            foreach (var root in screenLabelCanvas.gameObject.scene.GetRootGameObjects())
                foreach (var l in root.GetComponentsInChildren<RaidWorldLabel>(true)) if (l.Box != null) owned.Add(l.Box);
            foreach (var box in screenLabelCanvas.GetComponentsInChildren<RaidScreenLabel>(true))
                if (!owned.Contains(box)) DestroyImmediate(box.gameObject);
        }

        /// <summary>Test erişimcisi: karenin kart modeli (yoksa null).</summary>
        public GameObject CardModel(int x, int y) => InBoard(x, y) && cardModelObjects.TryGetValue(Key(x, y), out var go) && go != null ? go : null;

        /// <summary>Kartın duvar modellerini durumla eşitler: geçerli (kartın turu, karo duvar) olanı kurar, öbürlerini kaldırır.</summary>
        void SyncCardModels(Baskin.BState B)
        {
            if (cardModels.Count == 0 && cardModelObjects.Count == 0) return;
            foreach (var k in cardModelObjects.Keys.ToList())
                if (!CardModelOn(B, k)) { if (cardModelObjects[k] != null) Kill(cardModelObjects[k]); cardModelObjects.Remove(k); }
            foreach (var kv in cardModels)
            {
                if (!CardModelOn(B, kv.Key) || cardModelObjects.TryGetValue(kv.Key, out var have) && have != null) continue;
                int x = kv.Key % Baskin.N, y = kv.Key / Baskin.N;
                var go = Instantiate(kv.Value.Prefab, W(x, y), Quaternion.Euler(0, kv.Value.Yaw, 0), tilesRoot);
                go.name = $"Kart modeli {x},{y}";
                cardModelObjects[kv.Key] = go;
                SkinTile(B, kv.Key);
            }
        }

        /// <summary>Karenin kart modeli geçerli mi: kartın turu, karo duvar.</summary>
        bool CardModelOn(Baskin.BState B, int k) => B != null && cardModels.ContainsKey(k) && B.Turn == cardTilesTurn
            && Baskin.CellAt(B, k % Baskin.N, k / Baskin.N).T == "wall";

        /// <summary>Test erişimcisi: karonun giydirmesi (tahta dışında ya da kurulmamışsa null).</summary>
        public RaidTileSkin TileSkin(int x, int y) => InBoard(x, y) ? tileSkins[Key(x, y)] : null;

        /// <summary>
        /// Tesis ekipmanının durum işaretleri (<see cref="Marks.Devices"/>, <see cref="Marks.DecoyPaths"/>, <see cref="Marks.Bark"/>) ve
        /// karo süsleri: taret hattı düz yeşil kalem; vinç hattı aynı, çekilecek kare varsa ok ucu vince bakar; yemin yolu kesik, ok uçlu,
        /// soluk; havlama erimi yeşil karo boyası. Süsler: kapalı kepenk (oluklu sac kılıf), kalkık kepenk (rulo), sandık nişi (kapalı ya
        /// da açık), tutuş krikosu. Örnek tahtada alanlar boş, kepenk ve niş hücresi yok: hiçbir şey kurulmaz.
        /// </summary>
        void SyncGear(Baskin.BState B, Marks m)
        {
            int used = 0;
            float width = PixelWorld * Mathf.Max(1, lib.gearLinePx);
            foreach (var d in m.Devices)
            {
                if (!InBoard(d.fx, d.fy) || !InBoard(d.tx, d.ty) || d.fx == d.tx && d.fy == d.ty) continue;
                if (used == deviceLines.Count) deviceLines.Add(NewArrow("Device line", lib.tileMarks));
                var line = deviceLines[used++];
                var dir = W(d.tx, d.ty) - W(d.fx, d.fy); dir.y = 0; dir.Normalize();
                var from = W(d.fx, d.fy) + dir * 0.3f + Vector3.up * 0.05f;
                line.gameObject.SetActive(true);
                if (d.kind == "vinc" && d.hit >= 0 && d.hit < 64)
                    line.Set(W(d.hit % Baskin.N, d.hit / Baskin.N) + Vector3.up * 0.05f, from, Alpha(lib.good, 0.95f), false, width, 0, 0, true, PixelWorld * 12);
                else line.Set(from, W(d.tx, d.ty) + dir * 0.42f + Vector3.up * 0.05f, Alpha(lib.good, 0.95f), false, width, 0, 0, false);
            }
            for (int i = used; i < deviceLines.Count; i++) deviceLines[i].gameObject.SetActive(false);
            used = 0;
            foreach (var path in m.DecoyPaths)
            {
                if (path == null || path.Length < 2) continue;
                for (int i = 1; i < path.Length; i++)
                {
                    if (used == decoyLines.Count) decoyLines.Add(NewArrow("Decoy path", lib.tileMarks));
                    var seg = decoyLines[used++];
                    seg.gameObject.SetActive(true);
                    var a = W(path[i - 1] % Baskin.N, path[i - 1] / Baskin.N) + Vector3.up * 0.05f;
                    var b = W(path[i] % Baskin.N, path[i] / Baskin.N) + Vector3.up * 0.05f;
                    seg.Set(a, b, Alpha(lib.good, lib.decoyPathAlpha), true, width, 0, 0, i == path.Length - 1, PixelWorld * 12);
                }
            }
            for (int i = used; i < decoyLines.Count; i++) decoyLines[i].gameObject.SetActive(false);
            PaintArea(barkFills, m.Bark, "Bark range", 0.022f, lib.areaPaint);
            SyncDecor(B);
        }

        /// <summary>Karo boyası (pusunun menzili, havlama erimi, önizlemenin alanı): <see cref="RaidPieceLibrary.areaPaint"/>; tembel havuz.</summary>
        void PaintArea(Renderer[] pool, ICollection<int> keys, string name, float height, Color paint)
        {
            for (int k = 0; k < 64; k++)
            {
                bool on = keys != null && keys.Contains(k);
                if (!on) { if (pool[k] != null) pool[k].enabled = false; continue; }
                if (pool[k] == null) pool[k] = Flat($"{name} {k % Baskin.N},{k / Baskin.N}", Vector3.zero, 0.94f, lib.highlight).GetComponent<Renderer>();
                pool[k].transform.position = W(k % Baskin.N, k / Baskin.N) + Vector3.up * (Roof(k) + height);
                SetColor(pool[k], paint);
                pool[k].enabled = true;
            }
        }

        GameObject holdPiece;

        /// <summary>
        /// Tesis odasının karo süsleri (yalnız Room != null; örnek tahtada kepenk ve tutuş yok): kapalı kepenk duvar bloğunu saran
        /// kılıf, kalkık kepenk geçişe dik rulo (duvar hattının yönünden), tutuş krikosu tutulan karenin tutan uzmana bakan kenarında. Süsler çarpıştırıcısızdır (tıklama karoya düşer).
        /// </summary>
        void SyncDecor(Baskin.BState B)
        {
            var want = new Dictionary<int, (string kind, GameObject prefab, float yaw)>();
            if (B.Room != null)
                for (int y = 0; y < Baskin.N; y++)
                    for (int x = 0; x < Baskin.N; x++)
                    {
                        var c = Baskin.CellAt(B, x, y);
                        int k = Key(x, y);
                        if (c.Shutter && c.T == "wall") { if (lib.shutter != null) want[k] = ("shutter", lib.shutter, 0); }
                        else if (c.Shutter) { if (lib.shutterOpen != null) want[k] = ("shutterOpen", lib.shutterOpen, WallRun(B, x, y) ? 0 : 90); }
                    }
            foreach (var k in decor.Keys.Where(k => !want.ContainsKey(k) || want[k].kind != decor[k].kind).ToList())
            {
                if (decor[k].go != null) Kill(decor[k].go);
                decor.Remove(k);
            }
            foreach (var pair in want)
            {
                if (decor.ContainsKey(pair.Key)) continue;
                var go = Instantiate(pair.Value.prefab, W(pair.Key % Baskin.N, pair.Key / Baskin.N), Quaternion.Euler(0, pair.Value.yaw, 0), piecesRoot);
                go.name = $"{pair.Value.kind} {pair.Key % Baskin.N},{pair.Key / Baskin.N}";
                foreach (var col in go.GetComponentsInChildren<Collider>(true)) Kill(col);
                foreach (var piece in go.GetComponentsInChildren<RaidPiece>(true)) piece.SetWorldLabelsVisible(false);
                decor[pair.Key] = (pair.Value.kind, go);
            }
            // Tutuş krikosu: tutulan karenin (duvar) tutan uzmana bakan kenarı; tutuş yoksa kalkar
            var holder = B.Room != null && B.HoldId != 0 ? B.Units.FirstOrDefault(u => u.Id == B.HoldId) : null;
            if (holder == null || lib.holdJack == null || !InBoard(B.HoldX, B.HoldY)) { if (holdPiece != null) holdPiece.SetActive(false); return; }
            if (holdPiece == null)
            {
                holdPiece = Instantiate(lib.holdJack, piecesRoot);
                holdPiece.name = "Hold jack";
                foreach (var col in holdPiece.GetComponentsInChildren<Collider>(true)) Kill(col);
            }
            var toward = new Vector3(Mathf.Clamp(holder.X - B.HoldX, -1, 1), 0, -Mathf.Clamp(holder.Y - B.HoldY, -1, 1));
            if (toward.sqrMagnitude < 1e-4f) toward = Vector3.back;
            toward.Normalize();
            holdPiece.transform.SetPositionAndRotation(W(B.HoldX, B.HoldY) + toward * 0.56f, Quaternion.LookRotation(-toward, Vector3.up));
            holdPiece.SetActive(true);
        }

        /// <summary>Kalkık kepengin duvar hattı doğu-batı mı (iki yatay komşusundan duvar olanlar dikeydekilerden az değil).</summary>
        static bool WallRun(Baskin.BState B, int x, int y)
        {
            int Wall(int tx, int ty) => !InBoard(tx, ty) || Baskin.CellAt(B, tx, ty).T == "wall" ? 1 : 0;
            return Wall(x - 1, y) + Wall(x + 1, y) >= Wall(x, y - 1) + Wall(x, y + 1);
        }

        /// <summary>Önizlemenin erimi (havla): <see cref="SetPreview"/>'dan sonra; <see cref="ClearPreview"/> siler.</summary>
        public void AddPreviewArea(IEnumerable<int> keys) => PaintArea(previewAreaFills, keys == null ? null : new HashSet<int>(keys), "Preview area", 0.025f, lib.areaPaint);

        /// <summary>Test erişimcisi: çizili aygıt hattı sayısı.</summary>
        public int DeviceLineCount => deviceLines.Count(a => a != null && a.gameObject.activeSelf);
        /// <summary>Olay katmanında duran bu türden çizim sayısı (aşama 12 testleri: "brink", "tilt", "slide"…; işaret, çizgi ve etiket; etiket
        /// yalnız üstüne gelinince açılır ama kaydı durduğu sürece sayılır).</summary>
        public int HazardShownCount(string kind) => hazardShown.Count(s => s.kind == kind && HazardOn(s.go));
        /// <summary>Test erişimcisi: çizili yem yolu parça sayısı.</summary>
        public int DecoyPathSegments => decoyLines.Count(a => a != null && a.gameObject.activeSelf);
        /// <summary>Test erişimcisi: boyalı havlama erimi karesi sayısı.</summary>
        public int BarkTiles => barkFills.Count(r => r != null && r.enabled);
        /// <summary>Test erişimcisi: boyalı önizleme erimi karesi sayısı.</summary>
        public int PreviewAreaTiles => previewAreaFills.Count(r => r != null && r.enabled);
        /// <summary>Test erişimcisi: karedeki süsün türü (shutter, shutterOpen); yoksa null.</summary>
        public string DecorAt(int x, int y) => decor.TryGetValue(Key(x, y), out var d) && d.go != null ? d.kind : null;
        /// <summary>Test erişimcisi: tutuş krikosu görünüyor.</summary>
        public bool HoldJackShown => holdPiece != null && holdPiece.activeSelf;
        /// <summary>Test erişimcisi: birimin parçası (kimlikle); yoksa null.</summary>
        public RaidPiece UnitPiece(int id) => units.TryGetValue(id, out var p) ? p : null;
        /// <summary>Test erişimcisi: karedeki nesnenin parçası; yoksa null.</summary>
        public RaidPiece ObjectPiece(int x, int y) => objects.TryGetValue(Key(x, y), out var p) ? p : null;
        /// <summary>Test erişimcisi: karede dolap enkazı (ya da açık sandık) var mı.</summary>
        public bool RubbleAt(int x, int y) => rubble.TryGetValue(Key(x, y), out var r) && r != null;
        /// <summary>Test erişimcisi: karede yanan yığının kül izi var mı.</summary>
        public bool AshAt(int x, int y) => ashes.TryGetValue(Key(x, y), out var a) && a != null;

        /// <summary>Test erişimcisi: boyalı pusu karesi sayısı.</summary>
        public int AmbushTileCount => ambushFills.Count(r => r != null && r.enabled);
        /// <summary>Test erişimcisi: yerdeki yükün parçası görünüyor.</summary>
        public bool CargoShown => cargoPiece != null && cargoPiece.activeSelf;
        /// <summary>Test erişimcisi: taşınan yükün görünen parçası; yoksa null.</summary>
        public Transform CarriedShown => carriedPiece != null && carriedPiece.activeInHierarchy ? carriedPiece.transform : null;
        /// <summary>Test erişimcisi: hamle kipinin odak çerçevesi görünüyor.</summary>
        public bool FocusShown => focusFrame != null && focusFrame.activeSelf;
        /// <summary>Test erişimcisi: birimin parçasının bulunduğu kare (canlandırma ortasında da); parça yoksa ya da gizliyse null.</summary>
        public (int x, int y)? PieceTile(int id) => units.TryGetValue(id, out var p) && p != null && p.gameObject.activeSelf ? TileOf(p.transform.position) : ((int, int)?)null;

        /// <summary>Önizleme çizgisinin anlam rengi: good oyuncu mürekkebi (yeşil), threat tehdit, graphite soluk grafit, öbürü grafit.</summary>
        Color Tone(string tone) => tone switch { "good" => lib.good, "threat" => lib.threat, "graphite" => Alpha(graphiteColor, 0.7f), _ => graphiteColor };

        /// <summary>
        /// Hamle önizlemesinin çizgisi (aşama 7; <see cref="SetPreview"/>'dan sonra çağrılır, <see cref="ClearPreview"/> siler): kare
        /// noktaları boyunca parça parça; uç yalnız son parçada; iki noktalı çizgi kavisli olabilir (<paramref name="arc"/> kare
        /// birimi). Renk anlamı <see cref="Tone"/>.
        /// </summary>
        public void AddPreviewStroke(IList<(int x, int y)> points, string tone, bool dashed, float arc = 0, bool tip = false)
        {
            if (points == null || points.Count < 2) return;
            var color = Tone(tone);
            for (int i = 1; i < points.Count; i++)
            {
                if (previewStrokesUsed == previewStrokes.Count) previewStrokes.Add(NewArrow("Preview stroke"));
                var stroke = previewStrokes[previewStrokesUsed++];
                stroke.gameObject.SetActive(true);
                var a = W(points[i - 1].x, points[i - 1].y) + Vector3.up * 0.06f;
                var b = W(points[i].x, points[i].y) + Vector3.up * 0.06f;
                bool last = i == points.Count - 1;
                stroke.Set(a, b, color, dashed, PixelWorld * 3, points.Count == 2 ? arc : 0, 0, tip && last, PixelWorld * 12);
            }
        }

        /// <summary>Hamle önizlemesinin hayaleti: birimin parçası (kimlikle; aynı karede uzman ve gövde üst üste durabilir) (x, y)'de soluk.</summary>
        public void AddPreviewGhost(int unitId, int x, int y)
        {
            if (!units.TryGetValue(unitId, out var source) || source == null || !source.gameObject.activeSelf) return;
            var ghost = Ghost(source, LookOf(lastState, source.Kind, x, y));
            ghost.name = "Move preview ghost";
            ghost.transform.position = W(x, y);
            ghost.SetActive(true);
            previewGhosts.Add(ghost);
        }

        /// <summary>Tesis aşama 12: hayalet dünya karesinin kesirli konumunda (kenardan düşecek birim: kenarın dışında yarım kare).</summary>
        public void AddPreviewGhostAt(int unitId, float x, float y)
        {
            if (!units.TryGetValue(unitId, out var source) || source == null || !source.gameObject.activeSelf) return;
            var ghost = Ghost(source, RaidPieceLibrary.Look.Normal);
            ghost.name = "Fall preview ghost";
            ghost.transform.position = W(x, y) + Vector3.down * 0.12f;
            ghost.SetActive(true);
            previewGhosts.Add(ghost);
        }

        // ------------------------------------------------------------------ bölge olayları
        /// <summary>
        /// Bölge olayının katmanı (<see cref="Baskin.Hazards"/>; Docs/BOLGE-OLAYLARI.md): kare işaretleri, turnike kenarları, tüp
        /// ve süzgeç hatları, kısa etiketler (Core çevirmiş gelir). Görsel dil (Okunurluk): bulut beyaz, sis gri, gaz sarı, kriyo
        /// camgöbeği, kaynak turuncu, yağ parlak siyah, asansör sarı çerçeve; kesik çizgi "bu tur sonunda olacak", titreyen
        /// çerçeve "bu tur sonunda vurur". Yalnız okur; olay yoksa (null ya da boş) her şey gizlenir.
        /// </summary>
        void SyncHazards(Baskin.BState B, Baskin.HazardView hv)
        {
            hazardFillsUsed = hazardMarksUsed = hazardStrokesUsed = hazardLabelsUsed = 0;
            hazardPulse.Clear(); hazardShown.Clear(); ruleTags.Clear();
            hazardEvent = hv?.Event;
            if (intentLayer != null) intentLayer.ClearRules(RuleGroupHazard);
            tiltEdges.Clear();
            ruleLayer?.Begin();
            floorLayer?.Begin();
            // Ek5-G5: zemin örtüleri (vinç, buz, açık kenar, kartın hattı); örtüsü konan (tür, kare) vektör çizilmez
            var floored = DrawFloorOverlays(hv);
            if (hv != null)
            {
                float px = PixelWorld;
                var rails = new HashSet<int>(hv.Marks.Where(h => h.Kind != null && h.Kind.StartsWith("rail", StringComparison.Ordinal)).Select(h => Key(h.X, h.Y)));
                bool lit = hv.Marks.Any(h => h.Kind == "gas_lit");
                // Ek5-G4b: şartın kare işaretleri dokulu düzlemlerle; düzlemi konan (ya da düzlemsiz olan) tür ve kare vektör çizilmez
                var planed = DrawRulePlanes(B, hv);
                foreach (var h in hv.Marks)
                {
                    if (h.Kind == null || h.X < 0 || h.Y < 0 || h.X >= Baskin.N || h.Y >= Baskin.N) continue;
                    int k = Key(h.X, h.Y);
                    if ((planed == null || !planed.Contains((h.Kind, k))) && (floored == null || !floored.Contains((h.Kind, k)))) DrawHazard(B, h.Kind, k, px, rails);
                    if (!string.IsNullOrEmpty(h.Label)) HzLabel(k, RaidRulePlacement.TagTile(B, hv, h), h.Kind, CabinLabel(B, hv, h) ?? h.Label, lit);
                }
                foreach (var e in hv.Edges)
                    if (floored == null || !floored.Contains((e.Kind, Key(e.X, e.Y)))) DrawGate(e, px);
                foreach (var l in hv.Lines) DrawHazardLine(l, px);
                DrawRuleCurves(B, hv);
            }
            ruleLayer?.End();
            floorLayer?.End();
            for (int i = hazardFillsUsed; i < hazardFills.Count; i++) hazardFills[i].gameObject.SetActive(false);
            for (int i = hazardMarksUsed; i < hazardMarks.Count; i++) hazardMarks[i].gameObject.SetActive(false);
            for (int i = hazardStrokesUsed; i < hazardStrokes.Count; i++) hazardStrokes[i].gameObject.SetActive(false);
            for (int i = hazardLabelsUsed; i < hazardLabels.Count; i++) hazardLabels[i].SetVisible(false);
        }

        // ------------------------------------------------------------------ Ek5-G6 · kural okları, kavis, kural hasarı, dokuların ısıtılması
        /// <summary>Kural okları ve hasarı ekran katmanında mı: çelik etiketler ve niyet katmanı var (yoksa eski 3B çizim).</summary>
        bool ScreenRules => SteelLabels && intentLayer != null;
        /// <summary>Kural oklarının grupları (<see cref="RaidIntentLayer.RuleArrow.Group"/>): olayın katmanı (SyncHazards), önizleme
        /// (yeteneğin düşürmesi), niyetin itmesi (Tampon'un açık kenara itişi).</summary>
        const int RuleGroupHazard = 0, RuleGroupPreview = 1, RuleGroupIntent = 2;
        /// <summary>Yalpa'nın bu Sync'te ekran katmanına giden kenarları (DrawGate toplar, DrawRuleCurves çizer).</summary>
        readonly List<Baskin.HazardEdge> tiltEdges = new List<Baskin.HazardEdge>();
        readonly List<RaidWorldLabel> ruleDamageLabels = new List<RaidWorldLabel>();
        readonly List<int> ruleDamageUnits = new List<int>();
        readonly List<RaidRulePlacement.Place> ruleDamagePlaces = new List<RaidRulePlacement.Place>();
        int ruleDamageUsed;
        /// <summary>Tahminde kural hasarı alacak birimler (Core'un uyarısı, Damage &gt; 0), kutularının yeri ve kareleri: makine evresinde olay
        /// adımının darbesi şeridin renginde (Animate) ve tahminin yerinde (Ek5-I4a).</summary>
        readonly Dictionary<int, (RaidRulePlacement.Place place, int x, int y)> ruleDamageForecast = new Dictionary<int, (RaidRulePlacement.Place place, int x, int y)>();
        /// <summary>Tahminin olay görünüşü: evrede yeri değişen birimin kutusu yeni karesinden, aynı nesnelerle yeniden yerleşir.</summary>
        Baskin.HazardView ruleDamageHazards;
        /// <summary>Açık kural darbelerinin yeri (<see cref="damageBoxes"/>'ın anahtarıyla); makinenin kutusu burada yok.</summary>
        readonly Dictionary<int, RaidRulePlacement.Place> damagePlaces = new Dictionary<int, RaidRulePlacement.Place>();
        readonly List<Rect> labelRects = new List<Rect>();
        /// <summary>Kutunun ortasının kaymanın noktasından yüksekliği (rules.damage.liftPx; bütün kurallarda aynı).</summary>
        float ruleDamageLift;

        /// <summary>Ekran katmanındaki kural okları (testler): olayın katmanı, önizleme ve niyetin itmesi.</summary>
        public IEnumerable<RaidIntentLayer.RuleArrow> RuleArrows
        {
            get { if (intentLayer != null) for (int i = 0; i < intentLayer.RuleCount; i++) yield return intentLayer.Rule(i); }
        }

        /// <summary>Görünen kural hasarı kutuları (testler): birim ve kutu.</summary>
        public IEnumerable<(int unit, RaidWorldLabel label)> RuleDamageBoxes
        {
            get
            {
                for (int i = 0; i < ruleDamageUsed && i < ruleDamageLabels.Count; i++)
                    if (ruleDamageLabels[i] != null && ruleDamageLabels[i].gameObject.activeSelf) yield return (ruleDamageUnits[i], ruleDamageLabels[i]);
            }
        }

        /// <summary>
        /// Kavis ve yaylar, kenar okları (Ek5-G6; PROMPT §7.2): kabinin kalkış turunda kabin durağından varış durağına kavis (sa8.js arc; A5),
        /// robot kolun kaynak karesinden sıradaki karesine saat yönünde yay (astates8.js A12), Yalpa'nın yokuş aşağı kenarının (Core'un
        /// HazardEdge'i verir) her satırının dışında köşeli ok, duvar satırında da (A11; gelecek turda soluk). Kalkışı Core söyler (<see cref="CabinLeaves"/>;
        /// Ek5-G7 düzeltmesi): Core kabin durağına "KABİN BEKLER" yazdıysa (varış durağı öngörüde dolu ya da geçilemez) o tur kavis yok. Stil ya da
        /// ekran katmanı yoksa bir şey yapmaz (eski 3B işaretler kalır).
        /// </summary>
        void DrawRuleCurves(Baskin.BState B, Baskin.HazardView hv)
        {
            if (!ScreenRules || hv == null) return;
            if (hv.Event == "kabin" && RuleOf("stop_cab") is RaidRuleStyle cab && cab.Arc != null
                && hv.Marks.FirstOrDefault(h => h.Kind == "stop_cab") is Baskin.HazardMark from && CabinLeaves(hv, from)
                && hv.Marks.FirstOrDefault(h => h.Kind == "stop") is Baskin.HazardMark to)
                intentLayer.AddRule(new RaidIntentLayer.RuleArrow { Shape = RaidIntentLayer.RuleShape.Arc, Group = RuleGroupHazard, From = W(from.X, from.Y), To = W(to.X, to.Y), Mark = cab.Mark, Path = cab.Arc });
            if (hv.Event == "robotkol" && B?.Ev != null && RuleOf("weld") is RaidRuleStyle arm && arm.Turn != null
                && hv.Marks.FirstOrDefault(h => h.Kind == "weld") is Baskin.HazardMark weld && hv.Marks.FirstOrDefault(h => h.Kind == "weld_next") is Baskin.HazardMark next)
                intentLayer.AddRule(new RaidIntentLayer.RuleArrow
                {
                    Shape = RaidIntentLayer.RuleShape.Turn, Group = RuleGroupHazard, From = W(weld.X, weld.Y), To = W(next.X, next.Y), Center = W(B.Ev.P.X, B.Ev.P.Y),
                    Mark = arm.Mark, Path = arm.Turn,
                });
            // Tasarımın A11'i (astates8.js:174 post, v 0–7): yokuş aşağı kenarın dışında HER satırda bir ok, duvar satırında da (Ek5-G6
            // düzeltmesi: Ek5-V351'in "yalnız Core'un kenarları" kuralı kalktı, A11'de 5 değil 8 ok). Kenarın yeri, yönü ve türü (tilt / tilt_next)
            // Core'un kenarlarından; Core o tur kenar vermezse ok yok. Ok kenarın Offset dışında, Length boyunca
            foreach (var side in tiltEdges.Select(e => (e.Kind, Dx: e.X2 - e.X, Dy: e.Y2 - e.Y, Line: e.X2 != e.X ? e.X : e.Y)).Distinct())
            {
                if ((side.Dx == 0 && side.Dy == 0) || !(RuleOf(side.Kind) is RaidRuleStyle tilt) || tilt.EdgeArrow == null) continue;
                var dir = new Vector2(side.Dx, side.Dy).normalized;
                for (int i = 0; i < Baskin.N; i++)
                {
                    // Doğu / batı kenarında satırlar, kuzey / güney kenarında sütunlar boyunca
                    var mid = side.Dx != 0 ? new Vector2(side.Line + side.Dx * 0.5f, i) : new Vector2(i, side.Line + side.Dy * 0.5f);
                    Vector2 start = mid + dir * tilt.EdgeArrow.Offset, end = mid + dir * (tilt.EdgeArrow.Offset + tilt.EdgeArrow.Length);
                    intentLayer.AddRule(new RaidIntentLayer.RuleArrow
                    {
                        Shape = RaidIntentLayer.RuleShape.Edge, Group = RuleGroupHazard, From = W(start.x, start.y), To = W(end.x, end.y),
                        Mark = tilt.Mark, Edge = tilt.EdgeArrow, Faded = side.Kind == "tilt_next",
                    });
                }
            }
        }

        /// <summary>
        /// Ek5-S153 (a): bu tur kalkan kabinin etiketi "KABİN 1 · A → B" (tasarımın A5'i, astates8.js): Core'un kalkış etiketi ("KABİN 1"; 1 Core'un
        /// sayısı, VİNÇ 1 gibi bu tur sonu) kalkış ve varış durağının harfiyle (Core'un durak adları A / B: <c>Ev.P</c> / <c>Ev.Q</c>). Kalkışı
        /// Core söyler (<see cref="CabinLeaves"/>); öteki hâllerde (durağın harfi, KABİN BEKLER) null, Core'un etiketi kalır. Core değişmez.
        /// </summary>
        static string CabinLabel(Baskin.BState B, Baskin.HazardView hv, Baskin.HazardMark h)
        {
            if (!CabinLeaves(hv, h) || B?.Ev == null) return null;
            var to = hv.Marks.FirstOrDefault(m => m.Kind == "stop");
            if (to == null) return null;
            string from = StopLetter(B, h.X, h.Y), dest = StopLetter(B, to.X, to.Y);
            return from != null && dest != null ? Loc.F("KABİN {0} · {1} → {2}", CabinNumber, from, dest) : null;
        }

        /// <summary>Core'un kalkış etiketindeki sayı (<c>Baskin.Hazards</c>, "kabin": <c>Loc.F("KABİN {0}", 1)</c>, bu tur sonu). Kopya değil
        /// ölçüt: <see cref="CabinLeaves"/> Core'un etiketini bununla karşılaştırır; tutmazsa Core'un etiketi kalır.</summary>
        const int CabinNumber = 1;

        /// <summary>
        /// Ek5-G7 düzeltmesi: kabin bu tur kalkıyor mu, Core'un kararıyla. Core kalkış turunda kabin durağına varış durağını kendi öngörüsünde
        /// (makinelerin niyetleri uygulanmış, uyanma karelerine dron konmuş hâl) boş bulduysa "KABİN 1", doluysa "KABİN BEKLER" yazar; sunum
        /// doluluğu şimdiki durumdan yeniden hesaplamaz, Core'un etiketini okur.
        /// </summary>
        static bool CabinLeaves(Baskin.HazardView hv, Baskin.HazardMark h)
            => hv != null && hv.Event == "kabin" && h != null && h.Kind == "stop_cab" && h.Label == Loc.F("KABİN {0}", CabinNumber);

        /// <summary>Kabin durağının Core'daki adı: <c>Ev.P</c> "A", <c>Ev.Q</c> "B" (çevrilmez); durak değilse null.</summary>
        static string StopLetter(Baskin.BState B, int x, int y) => B.Ev.P.X == x && B.Ev.P.Y == y ? "A" : B.Ev.Q.X == x && B.Ev.Q.Y == y ? "B" : null;

        /// <summary>
        /// Makinenin itme niyeti açık kenara (Ek5-G6; astates8.js A10B): Katar'da Tampon'un hedefi kenar satırındaysa ve itiş yönü tahtanın
        /// dışına çıkıyorsa itilenin karesinden tahta dışına kesik kural oku (rules.arrow.dashPx; Katar'ın şeridi). Yalnız ilk adım (itme
        /// gücü 2 olsa da düşüş ilk adımda). Öteki itmeler kural değildir, ok çizilmez.
        /// </summary>
        void SyncIntentPushes(Baskin.BState B)
        {
            if (intentLayer == null) return;
            intentLayer.ClearRules(RuleGroupIntent);
            if (!ScreenRules || B?.Ev == null || RuleStyleFor(RuleStyles, B.Ev.Id, "brink") is not RaidRuleStyle r || r.Arrow == null) return;
            foreach (var j in shownIntents.Values)
            {
                if (j.Kind != "ram" || !j.HasTarget || j.TargetNone || j.Dir < 0 || j.Dir >= Baskin.Dirs.Length) continue;
                if (!(Baskin.UnitAt(B, j.TargetX, j.TargetY) is Baskin.Unit victim) || victim.Id == j.Unit) continue;
                var d = Baskin.Dirs[j.Dir];
                int nx = j.TargetX + d[0], ny = j.TargetY + d[1];
                bool off = nx < 0 || ny < 0 || nx >= Baskin.N || ny >= Baskin.N;
                if (!off || !Baskin.IsOpenEdge(B, j.TargetX, j.TargetY)) continue;
                intentLayer.AddRule(new RaidIntentLayer.RuleArrow
                {
                    Shape = RaidIntentLayer.RuleShape.Arrow, Group = RuleGroupIntent, From = W(j.TargetX, j.TargetY), To = W(nx, ny), Mark = r.Mark, Path = r.Arrow, Dashed = true,
                });
            }
        }

        /// <summary>
        /// Kural hasarı (Ek5-G6; PROMPT §7.2, sa8.js rdmg; A1, A4, A11, A12): oyuncunun turunda Core'un uyarısındaki hasar (bu tur sonunda
        /// kuralın vereceği) birimin yanında şeridin renginde kutu, her zaman görünür (etiket değil). SOĞUK'ta nişan alınan birime +1. Kutunun
        /// yeri <see cref="RaidRulePlacement"/>'ın kuralı (Ek5-I4a; makine evresinin darbesi aynı yerde). Makinenin kırmızı hasarı değişmez.
        /// </summary>
        void SyncRuleDamage(Baskin.BState B, Marks m)
        {
            ruleDamageUsed = 0; ruleDamageForecast.Clear();
            var hv = ruleDamageHazards = m.Hazards;
            var r = hv != null ? EventRule(hv.Event) : null;
            if (hv != null && r?.Damage != null && SteelLabels && B.Phase == "player")
            {
                var d = r.Damage;
                ruleDamageLift = d.Lift;
                foreach (var w in hv.Warnings)
                {
                    var u = B.Units.FirstOrDefault(v => v.Id == w.Unit && Baskin.OnBoard(v));
                    if (u == null) continue;
                    string text = w.Damage > 0 ? Loc.F("−{0}", w.Damage) : hv.Event == "koridor" && !w.Down && m.Danger.Contains(Key(u.X, u.Y)) ? Loc.T("+1") : null;
                    if (text == null) continue;
                    // Ek5-Y3: birim niyetle çekilip sonra kayıp çarpacaksa kutu çarpacağı engelin yanında (hattı o kareden), yoksa birimin yanında
                    var (strikeX, strikeY) = RaidRulePlacement.StrikeTile(hv, u);
                    var place = RaidRulePlacement.Box(B, hv, r, strikeX, strikeY, UnitTop(u, units.TryGetValue(u.Id, out var piece) ? piece : null), u.Id);
                    if (w.Damage > 0) ruleDamageForecast[u.Id] = (place, strikeX, strikeY);
                    if (ruleDamageUsed == ruleDamageLabels.Count)
                    {
                        var added = NewPaperLabel("Rule damage", 16);
                        // Ek5-G6 düzeltmesi: tasarım rdmg'yi künye ve etiketlerden önce çizer (sa8.js:61, :82); kutu öteki etiketlerin altında,
                        // rehber sekmesinin hemen üstünde
                        if (added.Box != null) added.Box.transform.SetSiblingIndex(guideTab != null && guideTab.Box != null ? guideTab.Box.transform.GetSiblingIndex() + 1 : 0);
                        ruleDamageLabels.Add(added); ruleDamageUnits.Add(0); ruleDamagePlaces.Add(default);
                    }
                    var box = ruleDamageLabels[ruleDamageUsed];
                    ruleDamagePlaces[ruleDamageUsed] = place; ruleDamageUnits[ruleDamageUsed++] = u.Id;
                    var at = W(strikeX, strikeY) + place.Lift;
                    box.SetAnchor(at);
                    box.ShowRuleDamage(text, r, DamageGroundAt(at, place.Offset, d), place.Offset, r.DamageText);
                    box.SetOpacity(1);
                }
            }
            for (int i = ruleDamageUsed; i < ruleDamageLabels.Count; i++) if (ruleDamageLabels[i] != null) ruleDamageLabels[i].SetVisible(false);
        }

        /// <summary>Birimin tepesi (<see cref="labelPlacement"/>, kare biriminde): etiketi ve kural hasarının künye sırası buradan.</summary>
        float UnitTop(Baskin.Unit u, RaidPiece p) => Baskin.IsTurncoat(u) ? labelPlacement.pawnHeight : u.Side == 'e' || Baskin.IsCaptive(u) ? labelPlacement.MachineTop(u.Type) : Baskin.IsDog(u) ? labelPlacement.dogHeight
            : Baskin.IsSpecialist(u) || p == null ? labelPlacement.pawnHeight : p.VisualHeight;

        /// <summary>Kural hasarı kutusunu çapasına oturtur (Ek5-I4a): birimin etiketini kesiyorsa kendi yanına itilir
        /// (<see cref="RaidRulePlacement.Push"/>), sonra etiketler gibi ekranın içine çekilir. Sayılan etiketler görünenler ve, gizliyken de,
        /// ekibin etiketi: o darbeyle açılır (<see cref="RaidLabelFocus.PawnLabel"/>), yeri baştan ayrılır ki kutu tahminden evreye kaymasın.
        /// Makinenin etiketi vurulunca açılmaz. Dönen: itilmiş yer.</summary>
        RaidRulePlacement.Place PlaceRuleBox(int unit, RaidWorldLabel box, RaidRulePlacement.Place place, float lift)
        {
            var offset = new Vector2(place.Offset.x, lift - place.Offset.y);
            box.ResetAnchor();
            box.SetScreenOffset(offset);
            labelRects.Clear();
            foreach (var l in labelRules) if (l.unit == unit && l.label != null && (l.rule == LabelRule.Pawn || l.label.gameObject.activeSelf)) labelRects.Add(l.label.ScreenBounds);
            float px = screenLabelCanvas != null ? screenLabelCanvas.scaleFactor : 1;
            float push = labelRects.Count > 0 && box.Style != null ? RaidRulePlacement.Push(box.ScreenBounds, labelRects, place.Right, box.Style.labelGap * px) : 0;
            if (push != 0)
            {
                box.SetScreenOffset(offset + new Vector2(push / px, 0));
                place = new RaidRulePlacement.Place(place.Row, place.Right, place.Lift, place.Offset + new Vector2(push / px, 0));
            }
            clampGroup.Clear(); clampGroup.Add(box); ClampToScreen();
            return place;
        }

        /// <summary>Olay adımının darbesinin yeri (Ek5-I4a): birim tahminin karesindeyse, ya da oradan yatışla kayıp vurulduysa (kablo), tahminin
        /// kutusunun yeri; makinelerin sırasında yer değiştirdiyse aynı kural yeni karesinden (çarpma, adımın kendi kayma efektinden).</summary>
        RaidRulePlacement.Place RuleBlowPlace(Baskin.BState after, List<Baskin.Fx> fx, int at, RaidRuleStyle rule, (RaidRulePlacement.Place place, int x, int y) told)
        {
            var f = fx[at];
            if (ruleDamageHazards == null || told.x == f.X && told.y == f.Y) return told.place;
            var slide = fx.Take(at).LastOrDefault(v => v.K == "slide" && v.Unit == f.Unit);
            // Ek5-Y3: niyetle çekilip sonra kabloya kayanda da (tahmin birimin yanında, yan yatışın yönünden: kareden bağımsız)
            if (slide != null && slide.N != 0 && (slide.X == told.x && slide.Y == told.y || told.place.Row is RaidRulePlacement.Row.Body or RaidRulePlacement.Row.Top)) return told.place;
            var hv = new Baskin.HazardView { Event = ruleDamageHazards.Event, Marks = ruleDamageHazards.Marks, Warnings = ruleDamageHazards.Warnings };
            if (slide != null && slide.N == 0 && slide.X == f.X && slide.Y == f.Y)
                hv.Lines.Add(new Baskin.HazardLine { X = f.X, Y = f.Y, X2 = f.X + slide.Dx, Y2 = f.Y + slide.Dy, Kind = "slide", Hit = true, Unit = f.Unit });
            var u = after.Units.FirstOrDefault(v => v.Id == f.Unit);
            return u == null ? told.place : RaidRulePlacement.Box(after, hv, rule, f.X, f.Y, UnitTop(u, units.TryGetValue(f.Unit, out var piece) ? piece : null), f.Unit);
        }

        /// <summary>Vincin darbesi mi (Ek5-I4a; A1): Core iniş yerindekini vincin "ev" efektinden önce vurur (<c>EndStack</c>), olay adımı onunla
        /// başlar. Sıradaki "ev" vincin bu karedeki inişi ya da beklemesi.</summary>
        static bool CraneBlow(List<Baskin.Fx> fx, int at) =>
            fx[at].K == "dmg" && fx.Skip(at + 1).FirstOrDefault(v => v.K == "ev") is { Obj: "istif" or "istif_bekle" } crane && crane.X == fx[at].X && crane.Y == fx[at].Y;

        /// <summary>
        /// Kural hasarı kutusunun altındaki zeminin sınıfı (parıltının doğrusal karışım üssü ve dokusu; rules.damage.glowLinearK, Ek5-G1'in
        /// aralıkları, Ek5-G7'nin üç sınıfı, Ek5-S152 (a)): kutunun ortasından tahtanın düzlemine inen ışın tahtadaki boş, açık bir zemin karesine
        /// düşüyorsa açık; duvar, nesne, birim, döküm ve su orta (L* ≈ 50–70; G6'nın A4 varili 65, A11 kablo makarası 54–55); tahtanın dışı,
        /// kanal ve ana dolgusu L* &lt; 30 olan nesneler (rules.damage.darkObjects; Rev9 kapısının ölçüsü, kereste yığını 16,5; Ek5-G7 düzeltmesi)
        /// çok koyu (L* &lt; 30).
        /// </summary>
        RaidRuleStyle.DamageGround DamageGroundAt(Vector3 anchor, Vector2 offset, RaidRuleStyle.DamageStyle d)
        {
            var (x, y, inside) = DamageGroundCell(anchor, offset, d);
            return DamageGroundOf(lastState, x, y, inside, d);
        }

        /// <summary>Kural hasarı kutusunun altındaki karenin zemin sınıfı (<see cref="DamageGroundAt"/>'in kare kuralı; sahnesiz test edilir).</summary>
        public static RaidRuleStyle.DamageGround DamageGroundOf(Baskin.BState B, int x, int y, bool inside, RaidRuleStyle.DamageStyle d)
        {
            if (!inside || B == null) return RaidRuleStyle.DamageGround.Dark;
            var c = Baskin.CellAt(B, x, y);
            if (c.T == "cable") return RaidRuleStyle.DamageGround.Dark;
            if (c.O != null && d?.DarkObjects != null && Array.IndexOf(d.DarkObjects, c.O.K) >= 0) return RaidRuleStyle.DamageGround.Dark;
            bool light = c.T != "wall" && c.O == null && !c.Melt && !c.Flood && Baskin.UnitAt(B, x, y) == null;
            return light ? RaidRuleStyle.DamageGround.Light : RaidRuleStyle.DamageGround.Mid;
        }

        /// <summary>Kural hasarı kutusunun ortasından tahtanın düzlemine inen ışının karesi (tahtanın içinde mi).</summary>
        (int x, int y, bool inside) DamageGroundCell(Vector3 anchor, Vector2 offset, RaidRuleStyle.DamageStyle d)
        {
            if (cam == null) return (-1, -1, false);
            float px = screenLabelCanvas != null ? screenLabelCanvas.scaleFactor : 1;
            var s = cam.WorldToScreenPoint(anchor);
            var ray = cam.ScreenPointToRay(new Vector3(s.x + offset.x * px, s.y + (-offset.y + d.Lift) * px, 0));
            if (!new Plane(Vector3.up, new Vector3(0, TileTop, 0)).Raycast(ray, out var t)) return (-1, -1, false);
            var p = ray.GetPoint(t);
            int x = Mathf.RoundToInt(p.x + 3.5f), y = Mathf.RoundToInt(3.5f - p.z);
            return (x, y, x >= 0 && y >= 0 && x < Baskin.N && y < Baskin.N);
        }

        /// <summary>Son ısıtmanın süresi (ms) ve ürettiği doku sayısı (ölçüm ve testler).</summary>
        public static double LastWarmMs { get; private set; }
        public static int LastWarmCount { get; private set; }

        /// <summary>
        /// Ek5-G6 (S146 a): tahta kurulurken odanın kuralının çizebileceği bütün işaret dokuları üretilir (<see cref="RaidRuleMarkLayout.AllPlanes"/>):
        /// bugünkü kalıcı alanlar (oluk, su, soğuk, bant) kendi ölçüleriyle, kare türleri her hâliyle ve harfiyle, türetilenler (asılı konteyner,
        /// itme ucu, çapa). İlk turun Sync'i ve tur geçişleri önbellekten okur (yeni doku 0). Döner: üretilen doku sayısı.
        /// </summary>
        public int WarmRuleMarks(Baskin.BState B)
        {
            LastWarmMs = 0; LastWarmCount = 0;
            if (ruleMarks == null || !ruleMarks.Ready || RuleStyles == null || B?.Ev == null) return 0;
            var key = RaidRuleStyle.RuleKeyForEvent(B.Ev.Id);
            if (key == null) return 0;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int before = RaidRuleMarkTexture.Misses;
            var hv = Baskin.Hazards(B);
            var marks = hv.Marks.Where(h => RaidRuleMarkLayout.Handles(h.Kind)).Select(h => (h.Kind, h.X, h.Y)).ToList();
            var ctx = new RaidRuleMarkLayout.Context
            {
                P = (B.Ev.P.X, B.Ev.P.Y), Q = (B.Ev.Q.X, B.Ev.Q.Y),
                HangingFrom = rules != null && rules.HangingFrom >= 0 ? ((int, int)?)(rules.HangingFrom % Baskin.N, rules.HangingFrom / Baskin.N) : null,
                Anchors = hv.Event == "yalpa" ? B.Units.Where(u => u.Type == "capa" && Baskin.OnBoard(u)).Select(u => (u.X, u.Y)).ToList() : null,
            };
            foreach (var p in RaidRuleMarkLayout.AllPlanes(key, marks, hv.Lines, ctx))
                if (RuleStyleFor(RuleStyles, B.Ev.Id, p.StyleKind) is RaidRuleStyle style && style.MarkTexture != null)
                    RaidRuleMarkTexture.Get(style, p.Spec, ruleMarks.letters);
            LastWarmCount = RaidRuleMarkTexture.Misses - before;
            LastWarmMs = watch.Elapsed.TotalMilliseconds;
            return LastWarmCount;
        }

        /// <summary>
        /// Ek5-G5 · zemin örtüleri (<see cref="RaidFloorOverlays"/>; tasarımın <c>astates8.js</c> :51–57): Kırağı'nın buzu (<c>frost</c>
        /// kareleri), Katar'ın açık kenarının şeridi (<c>brink</c>), konteyner vinçte asılıyken (<see cref="RaidRuleModels.HangingOver"/>) vincin
        /// gölgesi ve rayları, kart durumunun hatları (<see cref="SetCardFloor"/>). Her örtü olay katmanına türüyle ve kareleriyle kaydolur (vinç
        /// örtüsü <c>crane_rail</c>, asılı konteynerin karesi). Döner: örtüsü konan (tür, kare) çiftleri; örtü katmanı yoksa null (vektör çizim).
        /// </summary>
        HashSet<(string kind, int key)> DrawFloorOverlays(Baskin.HazardView hv)
        {
            if (floorLayer == null) return null;
            var done = new HashSet<(string, int)>();
            var spec = lib.floorOverlays;
            var frost = hv?.Marks.Where(h => h.Kind == RaidFloorOverlays.FrostKind).Select(h => (h.X, h.Y)).ToList();
            // Oyunda buzu efekt takımı çizer (artı biçiminde kristal); artıya uymayan kare eski örtüyle
            if (Fx) frost = SyncIce(frost ?? new List<(int X, int Y)>(), done);
            var brink = hv?.Edges.Select(RaidFloorOverlays.BrinkOf).Where(e => e != null).Select(e => e.Value).ToList();
            int hang = hv != null && rules != null ? rules.HangingOver : -1;
            foreach (var o in spec.Layout(frost, brink, hang >= 0 ? hang % Baskin.N : -1, hang, cardFloor))
            {
                var go = floorLayer.Put(o);
                if (go == null) continue;
                foreach (int k in o.Keys) { hazardShown.Add((o.Kind, k, go)); done.Add((o.Kind, k)); }
            }
            return done;
        }

        /// <summary>
        /// Ek5-G4b · şartın kare işaretleri dokulu düzlemlerle (<see cref="RaidRuleMarkLayout"/>, <see cref="RaidRuleMarkTexture"/>; tasarımın
        /// <c>aboard8.js</c> :152): aynı türün komşu kareleri tek düzlemde, y ve sıra <c>rules.marks</c>'tan. Düzlemi konan her kare olay
        /// katmanına türüyle kaydolur (aynı düzlemi paylaşır); olay hâli titrer. Döner: düzlem yolunun üstlendiği (tür, kare) çiftleri (düzlemsiz
        /// türler dahil); düzlem katmanı, stil kaynağı ya da türün doku ölçüleri yoksa o tür üstlenilmez (vektör çizim, yedek). Katman yoksa null.
        /// </summary>
        HashSet<(string kind, int key)> DrawRulePlanes(Baskin.BState B, Baskin.HazardView hv)
        {
            if (ruleLayer == null || RuleStyles == null) return null;
            var done = new HashSet<(string, int)>();
            var marks = new List<(string kind, int x, int y)>();
            foreach (var h in hv.Marks)
                if (RaidRuleMarkLayout.Handles(h.Kind) && RuleOf(h.Kind)?.MarkTexture != null) marks.Add((h.Kind, h.X, h.Y));
            if (marks.Count == 0 && hv.Event != "yalpa" && !hv.Lines.Any(l => l.Kind == "shove")) return done;
            var ev = B?.Ev;
            var ctx = new RaidRuleMarkLayout.Context
            {
                P = ev != null ? ((int, int)?)(ev.P.X, ev.P.Y) : null,
                Q = ev != null ? ((int, int)?)(ev.Q.X, ev.Q.Y) : null,
                HangingFrom = rules != null && rules.HangingFrom >= 0 ? ((int, int)?)(rules.HangingFrom % Baskin.N, rules.HangingFrom / Baskin.N) : null,
                Anchors = hv.Event == "yalpa" && B != null ? B.Units.Where(u => u.Type == "capa" && Baskin.OnBoard(u)).Select(u => (u.X, u.Y)).ToList() : null,
            };
            foreach (var p in RaidRuleMarkLayout.Planes(marks, hv.Lines, ctx))
            {
                var style = RuleOf(p.StyleKind);
                var tex = style != null ? RaidRuleMarkTexture.Get(style, p.Spec, ruleMarks.letters) : null;
                int k0 = Key(p.X, p.Y);
                var go = ruleLayer.Put(p, tex, HazardBase(k0));
                if (go == null) continue;
                if (p.Pulse) hazardPulse.Add(go.transform);
                foreach (var (x, y) in p.Cells()) { hazardShown.Add((p.Kind, Key(x, y), go)); done.Add((p.Kind, Key(x, y))); }
                if (p.Kind == "weld") AimArm(B, k0);
            }
            // Düzlemsiz türler (meme, yerdeki konteyner, yalpa okunun taşıyıcısı, kabinin yolcusu) düzlem yolunda çizimsiz; dokusu
            // üretilemeyen düzlemin kareleri üstlenilmez (vektör)
            // (memenin zemindeki halkası vektördür: tavan modeli 25 Aralık 2026'da kalktı)
            foreach (var (kind, x, y) in marks) if (kind != "nozzle" && !RaidRuleMarkLayout.HasPlane(kind)) done.Add((kind, Key(x, y)));
            return done;
        }

        /// <summary>
        /// İşaret türünün şart stili (Rev6 Aşama 1; testler de okur): stil kaynağı verilmiş, olay tesis şartı
        /// (<see cref="RaidRuleStyle.RuleKeyForEvent"/>) ve tür bir kuralın işaretiyse (<see cref="RaidRuleStyle.RuleKeyForKind"/>; Kırağı'nın
        /// "frost"u değil) kuralın stili; değilse null (eski renkler).
        /// </summary>
        public static RaidRuleStyle RuleStyleFor(IRaidRuleStyles styles, string eventId, string kind)
        {
            if (styles == null || RaidRuleStyle.RuleKeyForEvent(eventId) == null) return null;
            var key = RaidRuleStyle.RuleKeyForKind(kind);
            return key != null ? styles.For(key) : null;
        }

        /// <summary>Çizilen olay katmanında türün şart stili (yoksa null).</summary>
        RaidRuleStyle RuleOf(string kind) => RuleStyleFor(RuleStyles, hazardEvent, kind);

        /// <summary>Olayın kendi kuralının stili (efektler); örnek tahtanın eski olayında ya da stil yokken null.</summary>
        RaidRuleStyle EventRule(string eventId) =>
            RuleStyles != null && RaidRuleStyle.RuleKeyForEvent(eventId) is string key ? RuleStyles.For(key) : null;

        /// <summary>Olay efektinin mürekkebi: olayın şart stili varsa onun ink'i, yoksa <paramref name="legacy"/> (eski renk).</summary>
        Color EventInk(Baskin.BState after, Color legacy) => EventRule(after?.Ev?.Id ?? lastState?.Ev?.Id)?.Ink ?? legacy;

        /// <summary>
        /// Şartın kare işareti, renkleri yalnız stilden (rules.family ve rules.state; C-sart): dolgu aile dolgu rengi hâlin saydamlığıyla,
        /// çerçeve, halka, tarama ve çizgiler aile mürekkebiyle; olay hâlinin titreyen çerçevesi öneri açıkken mürekkep, kapalıyken kırmızı
        /// (rules.state.event.flicker). Geometri bugünkü çizimin aynısı (desenler Aşama 5). Bilinmeyen türde false (eski yol).
        /// </summary>
        bool DrawRuleHazard(Baskin.BState B, RaidRuleStyle r, string kind, int k, float px)
        {
            var ink = r.Ink;
            var pulse = r.EventPulse(lib.threat);
            switch (kind)
            {
                case "cloud":
                    HzFill(k, kind, r.FillAt("flat"));
                    HzMark(k, kind).SetFrame(0.9f, px * 2, ink);
                    return true;
                case "cloud_next":
                    HzFill(k, kind, r.FillAt("next"));
                    HzMark(k, kind).SetFrame(0.9f, px * 2.6f, ink, true);
                    return true;
                case "nozzle":
                    // Tavandaki memenin modeli yok (25 Aralık 2026); yerdeki ince halkası durur, etiketi taşır
                    HzMark(k, kind, 0.034f).SetCircle(0.3f, ink, px * 2.4f);
                    return true;
                case "stop":
                    HzFill(k, kind, r.FillAt("land"));
                    HzMark(k, kind).SetFrame(0.88f, px * 2.6f, ink, false, true);
                    return true;
                case "stop_cab":
                {
                    // Kabinin bulunduğu durak: kalıcı hâl (dolgu ve ince tarama) ve durağın çift çerçevesi
                    var perm = r.State("perm");
                    HzFill(k, kind, r.FillAt("perm"));
                    HzMark(k, kind, 0.024f).SetHatch(0.86f, Alpha(ink, perm.HatchAlpha > 0 ? perm.HatchAlpha : 0.3f), px * 2, true, 0.12f);
                    HzMark(k, kind).SetFrame(0.88f, px * 2.6f, ink, false, true);
                    return true;
                }
                case "ghost":
                    HzMark(k, kind, 0.04f).SetCircle(0.3275f, Alpha(ink, 0.95f), 0.035f, true, true);
                    return true;
                case "melt":
                    // Döküm: solid (kalın koyu kenar; titremez)
                    HzFill(k, kind, r.FillAt("solid"));
                    HzMark(k, kind).SetFrame(0.94f, px * 2, ink);
                    return true;
                case "flood":
                    HzFill(k, kind, r.FillAt("flat"));
                    HzMark(k, kind, 0.026f).SetLines(WaveStrokes, Alpha(ink, 0.85f), px * 2.6f);
                    return true;
                case "lumber":
                    // Kereste yığını: thin (ince kesik çerçeve). thin dolgusu (%5) Aşama 5'te desenle gelir; şimdilik bugünkü gibi
                    // yalnız çerçeve (karede tek işaret: FacilityConditionPlayTests sayar)
                    HzMark(k, kind).SetFrame(0.9f, px * 2, ink, true);
                    return true;
                case "lumber_lit":
                    HzFill(k, kind, r.FillAt("event"));
                    Pulse(HzMark(k, kind, 0.034f)).SetCircle(0.36f, pulse, px * 3);
                    return true;
                case "cold":
                    HzFill(k, kind, r.FillAt("flat"));
                    HzMark(k, kind, 0.026f).SetLines(ColdStrokes, Alpha(ink, 0.85f), px * 2.4f);
                    return true;
                case "crane_spot":
                    HzFill(k, kind, r.FillAt("land"));
                    HzMark(k, kind).SetFrame(0.88f, px * 2.6f, ink, false, true);
                    return true;
                case "crane_land":
                    // VİNÇ 1: olay hâli; titreme öneri açıkken şerit mürekkebiyle (S-kararlar), kapalıyken kırmızı
                    HzFill(k, kind, r.FillAt("event"));
                    Pulse(HzMark(k, kind)).SetFrame(0.84f, px * 3, pulse);
                    return true;
                case "crane_wait":
                    HzFill(k, kind, r.FillAt("next"));
                    HzMark(k, kind).SetFrame(0.88f, px * 2.4f, ink, true);
                    return true;
                case "container":
                    // Konteyner kendi modeliyle görünür; karede işaret yok
                    return true;
                case "shelter":
                    HzFill(k, kind, r.FillAt("land"));
                    HzMark(k, kind).SetFrame(0.88f, px * 2.6f, ink, false, true);
                    return true;
                case "belt_n": case "belt_e": case "belt_s": case "belt_w":
                    HzFill(k, kind, r.FillAt("perm"));
                    HzMark(k, kind, 0.026f).SetLines(BeltStrokes(kind), ink, px * 3.4f);
                    return true;
                case "weld":
                    HzFill(k, kind, r.FillAt("event"));
                    HzMark(k, kind).SetFrame(0.88f, px * 2.6f, ink);
                    Pulse(HzMark(k, kind, 0.034f)).SetCircle(0.2f, pulse, px * 2.2f, false, true);
                    AimArm(B, k);
                    return true;
                case "weld_next":
                    // Robot kolun sıradaki karesi: gelecek hâli, kuralın "faded" görünümü (soluk kesik çerçeve)
                    HzFill(k, kind, r.FillAt("next"));
                    HzMark(k, kind).SetFrame(0.88f, px * 2, Alpha(ink, 0.55f), true);
                    return true;
                case "barrel_hot":
                    Pulse(HzMark(k, kind, 0.034f)).SetCircle(0.36f, pulse, px * 3);
                    return true;
                case "barrel_blast":
                    HzFill(k, kind, r.FillAt("event"));
                    HzMark(k, kind).SetFrame(0.9f, px * 2.2f, Alpha(ink, 0.85f));
                    return true;
                case "tilt":
                case "tilt_next":
                    // Yalpa: yalnız etiketin taşıyıcısı (oklar kenarda: DrawGate)
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Tek kare işareti: dolgu, çerçeve, tarama, halka ya da çizgiler (birden çok işaret aynı karede üst üste). Tesis şartının türü
        /// stil varken <see cref="DrawRuleHazard"/>'la (renkler rules.*'tan); aşağıdaki switch örnek tahtanın olayları, Kırağı'nın buzu ve
        /// stilsiz çizim (eski renkler, yedek) içindir.
        /// </summary>
        void DrawHazard(Baskin.BState B, string kind, int k, float px, HashSet<int> rails)
        {
            if (RuleOf(kind) is RaidRuleStyle rule && DrawRuleHazard(B, rule, kind, k, px)) return;
            switch (kind)
            {
                case "cloud":
                    HzFill(k, kind, Alpha(lib.hazardCloud, 0.78f));
                    HzMark(k, kind).SetFrame(0.9f, px * 2, lib.hazardCloudEdge);
                    break;
                case "cloud_next":
                    HzFill(k, kind, Alpha(lib.hazardCloud, 0.35f));
                    HzMark(k, kind).SetFrame(0.9f, px * 2.6f, lib.hazardCloudEdge, true);
                    break;
                case "nozzle":
                    HzMark(k, kind, 0.034f).SetCircle(0.15f, lib.hazardCloudEdge, px * 2.4f, false, true);
                    break;
                case "rail":
                case "rail_gap":
                case "rail_close":
                case "rail_open":
                    HzRail(k, kind, px, rails);
                    // Geçit yeşil; kayma turunda kapanacak geçit kırmızı titrer, açılacak uç kesik yeşil
                    if (kind == "rail_gap") HzMark(k, kind).SetFrame(0.84f, px * 2.4f, lib.good);
                    else if (kind == "rail_open") HzMark(k, kind).SetFrame(0.84f, px * 2.6f, lib.good, true);
                    else if (kind == "rail_close") Pulse(HzMark(k, kind)).SetFrame(0.84f, px * 3, lib.threat);
                    break;
                case "gas":
                    HzFill(k, kind, Alpha(lib.hazardGas, 0.22f));
                    HzMark(k, kind, 0.024f).SetHatch(0.94f, Alpha(lib.hazardGas, 0.6f), px * 2, false, 0.1f);
                    break;
                case "gas_next":
                    HzFill(k, kind, Alpha(lib.hazardGas, 0.1f));
                    HzMark(k, kind).SetFrame(0.9f, px * 2.4f, lib.hazardGas, true);
                    break;
                case "gas_lit":
                    HzFill(k, kind, Alpha(lib.hazardFlame, 0.3f));
                    HzMark(k, kind, 0.024f).SetHatch(0.94f, Alpha(lib.hazardFlame, 0.6f), px * 2, false, 0.1f);
                    Pulse(HzMark(k, kind)).SetFrame(0.9f, px * 2.6f, lib.hazardFlame);
                    break;
                case "leak":
                    HzMark(k, kind, 0.034f).SetCircle(0.15f, lib.hazardGas, px * 2.4f, false, true);
                    break;
                case "crack":
                case "crack_due":
                    HzMark(k, kind, 0.026f).SetLines(CrackStrokes, Alpha(lib.hazardCrack, 0.9f), px * 2.6f);
                    if (kind == "crack_due") Pulse(HzMark(k, kind)).SetFrame(0.9f, px * 2.8f, lib.threat, true);
                    break;
                case "stop":
                case "stop_cab":
                    // Durak sarı çift çerçeve; kabinin bulunduğu durak dolu ve taralı
                    if (kind == "stop_cab")
                    {
                        HzFill(k, kind, Alpha(lib.hazardLift, 0.28f));
                        HzMark(k, kind, 0.024f).SetHatch(0.86f, Alpha(lib.hazardLift, 0.55f), px * 2, true, 0.12f);
                    }
                    HzMark(k, kind).SetFrame(0.88f, px * 2.6f, lib.hazardLift, false, true);
                    break;
                case "ghost":
                    // Kabinle inecek birimin yeri: kopyalama hayaletinin kesik halkası, asansör renginde
                    HzMark(k, kind, 0.04f).SetCircle(0.3275f, Alpha(lib.hazardLift, 0.95f), 0.035f, true, true);
                    break;
                case "frost":
                case "freeze":
                case "freeze_next":
                    // Buz dokusu: iki yönlü ince tarama; boşalma turunda kesik çerçeve titrer
                    HzFill(k, kind, Alpha(lib.hazardFreeze, kind == "freeze_next" ? 0.22f : 0.14f));
                    HzMark(k, kind, 0.024f).SetHatch(0.94f, Alpha(lib.hazardFreeze, 0.45f), px * 1.6f, true, 0.12f);
                    HzMark(k, kind, 0.025f).SetHatch(0.94f, Alpha(lib.hazardFreeze, 0.45f), px * 1.6f, false, 0.12f);
                    if (kind == "freeze_next") Pulse(HzMark(k, kind)).SetFrame(0.9f, px * 2.6f, lib.hazardFreeze, true);
                    break;
                case "hol":
                    HzFill(k, kind, Alpha(lib.hazardHall, 0.1f));
                    break;
                case "melt":
                    // §B.9 döküm oluğu: erimiş bakır dolgusu ve koyu kenar (kalıcı; titremez, emisyon yok)
                    HzFill(k, kind, Alpha(lib.hazardMelt, 0.55f));
                    HzMark(k, kind).SetFrame(0.94f, px * 2, Color.Lerp(lib.hazardMelt, Color.black, 0.35f));
                    break;
                case "flood":
                    // §B.9 su basmış bölme: deniz suyu dolgusu ve iki dalga çizgisi
                    HzFill(k, kind, Alpha(lib.hazardFlood, 0.42f));
                    HzMark(k, kind, 0.026f).SetLines(WaveStrokes, Alpha(paperColor, 0.6f), px * 2.6f);
                    break;
                case "lumber":
                    // §B.9 kereste: yanıcı yığın, alev renginde ince kesik çerçeve (kalıcı)
                    HzMark(k, kind).SetFrame(0.9f, px * 2, Alpha(lib.hazardFlame, 0.55f), true);
                    break;
                case "lumber_lit":
                    // Tutuşmuş yığın: alev dolgusu, titreyen halka
                    HzFill(k, kind, Alpha(lib.hazardFlame, 0.3f));
                    Pulse(HzMark(k, kind, 0.034f)).SetCircle(0.36f, lib.hazardFlame, px * 3);
                    break;
                case "cold":
                    // §B.9 soğuk koridor: çelik mavisi düz dolgu ve üç yatay çizgi (Kırağı'nın çift taramalı buzundan ayrı; titremez)
                    HzFill(k, kind, Alpha(lib.hazardCold, 0.45f));
                    HzMark(k, kind, 0.026f).SetLines(ColdStrokes, Color.Lerp(lib.hazardCold, Color.black, 0.4f), px * 2.4f);
                    break;
                case "crane_spot":
                    // §B.9 istif: boş iniş yeri, vinç renginde çift çerçeve (durağın kalıbı)
                    HzMark(k, kind).SetFrame(0.88f, px * 2.6f, lib.hazardCrane, false, true);
                    break;
                case "crane_land":
                    // Bu tur sonunda konteyner iner: dolgu ve titreyen kırmızı çerçeve (rafın kapanış kalıbı)
                    HzFill(k, kind, Alpha(lib.hazardCrane, 0.25f));
                    Pulse(HzMark(k, kind)).SetFrame(0.84f, px * 3, lib.threat);
                    break;
                case "crane_wait":
                    HzMark(k, kind).SetFrame(0.88f, px * 2.4f, lib.hazardCrane, true);
                    break;
                case "container":
                    // Konteyner kendi modeliyle görünür (Shelf duvarı); karede işaret yok
                    break;
                case "shelter":
                    // Mars finali: radyasyon siperi, fırtına turuncusu çift çerçeve ve soluk dolgu (kalıcı; fırtına turunda etiket taşır)
                    HzFill(k, kind, Alpha(lib.hazardStorm, 0.18f));
                    HzMark(k, kind).SetFrame(0.88f, px * 2.6f, lib.hazardStorm, false, true);
                    break;
                case "belt_n": case "belt_e": case "belt_s": case "belt_w":
                    // §B.9 yürüyen yol: soluk dolgu, iki kenar şeridi ve okun yönünde iki ok başı (kalıcı işaret)
                    HzFill(k, kind, Alpha(lib.hazardHall, 0.2f));
                    HzMark(k, kind, 0.026f).SetLines(BeltStrokes(kind), Color.Lerp(lib.hazardHall, Color.black, 0.35f), px * 3.4f);
                    break;
                case "weld":
                    // Kaynak karesi: dolu turuncu, kıvılcım halkası titrer; kaideden kareye kol
                    HzFill(k, kind, Alpha(lib.hazardWeld, 0.32f));
                    HzMark(k, kind).SetFrame(0.88f, px * 2.6f, lib.hazardWeld);
                    Pulse(HzMark(k, kind, 0.034f)).SetCircle(0.2f, lib.hazardWeld, px * 2.2f, false, true);
                    AimArm(B, k);
                    break;
                case "weld_next":
                    HzMark(k, kind).SetFrame(0.88f, px * 2, Alpha(lib.hazardWeld, 0.55f), true);
                    break;
                case "live":
                    HzFill(k, kind, Alpha(lib.hazardLive, 0.38f));
                    HzMark(k, kind).SetFrame(0.9f, px * 2, lib.hazardLive);
                    break;
                case "dead":
                    HzFill(k, kind, Alpha(lib.hazardDead, 0.22f));
                    break;
                case "drain":
                case "drain_next":
                {
                    HzFill(k, kind, Alpha(lib.hazardDrain, 0.18f));
                    var ring = HzMark(k, kind, 0.032f);
                    ring.SetCircle(0.3f, lib.hazardDrain, px * 3);
                    if (kind == "drain_next") Pulse(ring);
                    HzMark(k, kind, 0.032f).SetCircle(0.15f, lib.hazardDrain, px * 2);
                    break;
                }
                case "tube_hot":
                    Pulse(HzMark(k, kind, 0.034f)).SetCircle(0.36f, lib.threat, px * 3);
                    break;
                case "barrel_hot":
                    // §B.9 varil: tutuşmuş varilin halkası titrer
                    Pulse(HzMark(k, kind, 0.034f)).SetCircle(0.36f, lib.hazardFlame, px * 3);
                    break;
                case "barrel_blast":
                    // Patlamanın değeceği dört komşu
                    HzFill(k, kind, Alpha(lib.hazardFlame, 0.22f));
                    HzMark(k, kind).SetFrame(0.9f, px * 2.2f, Alpha(lib.hazardFlame, 0.85f));
                    break;
                case "oil":
                    // Parlak siyah: koyu dolgu ve iki kâğıt rengi parıltı çizgisi
                    HzFill(k, kind, Alpha(lib.hazardOil, 0.62f));
                    HzMark(k, kind, 0.026f).SetLines(OilGloss, Alpha(paperColor, 0.5f), px * 3);
                    break;
                case "oil_next":
                    HzFill(k, kind, Alpha(lib.hazardOil, 0.1f));
                    HzMark(k, kind).SetFrame(0.9f, px * 2.4f, Alpha(lib.hazardOil, 0.85f), true);
                    break;
                case "hose":
                    HzMark(k, kind, 0.032f).SetCircle(0.2f, lib.hazardOil, px * 3);
                    HzMark(k, kind, 0.032f).SetCircle(0.1f, lib.hazardOil, px * 2);
                    break;
                case "tilt":
                case "tilt_next":
                    // Tesis aşama 12 (Yalpa): yalnız "YALPA n" etiketinin taşıyıcısı (oklar kenarda: DrawGate); karede işaret yok
                    break;
                default:
                    // Bilinmeyen tür: kesik grafit çerçeve (yeni işaret türü eklenince kare boş kalmasın)
                    HzMark(k, kind).SetFrame(0.9f, px * 2, graphiteColor, true);
                    break;
            }
        }

        /// <summary>Tavan çatlağı: karenin köşegeninde kırık çizgi ve bir dal (yerel, kare merkezine göre).</summary>
        static readonly List<(Vector3, Vector3)> CrackStrokes = new List<(Vector3, Vector3)>
        {
            (new Vector3(-0.32f, 0, -0.22f), new Vector3(-0.12f, 0, -0.04f)), (new Vector3(-0.12f, 0, -0.04f), new Vector3(-0.02f, 0, -0.16f)),
            (new Vector3(-0.02f, 0, -0.16f), new Vector3(0.14f, 0, 0.06f)), (new Vector3(0.14f, 0, 0.06f), new Vector3(0.3f, 0, 0.02f)),
            (new Vector3(0.14f, 0, 0.06f), new Vector3(0.08f, 0, 0.27f)),
        };
        /// <summary>Yağın parıltısı: iki kısa çapraz çizgi.</summary>
        /// <summary>Yürüyen yolun çizgileri: okun yönüne iki kenar şeridi ve iki ok başı (kare yerel, Baskin.Dirs: y+ = −z).</summary>
        static List<(Vector3, Vector3)> BeltStrokes(string kind)
        {
            int dir = kind == "belt_n" ? 0 : kind == "belt_e" ? 1 : kind == "belt_s" ? 2 : 3;
            var along = new Vector3(Baskin.Dirs[dir][0], 0, -Baskin.Dirs[dir][1]);
            var side = new Vector3(-along.z, 0, along.x);
            var o = new List<(Vector3, Vector3)>
            {
                (-along * 0.47f + side * 0.36f, along * 0.47f + side * 0.36f),
                (-along * 0.47f - side * 0.36f, along * 0.47f - side * 0.36f),
            };
            foreach (float at in new[] { -0.12f, 0.24f })
            {
                var tip = along * at;
                o.Add((tip - along * 0.16f + side * 0.2f, tip));
                o.Add((tip - along * 0.16f - side * 0.2f, tip));
            }
            return o;
        }

        /// <summary>Su basmış karenin iki kısa dalga çizgisi (kare yerel).</summary>
        static readonly List<(Vector3, Vector3)> WaveStrokes = new List<(Vector3, Vector3)>
        {
            (new Vector3(-0.3f, 0, 0.12f), new Vector3(-0.1f, 0, 0.2f)), (new Vector3(-0.1f, 0, 0.2f), new Vector3(0.1f, 0, 0.12f)),
            (new Vector3(-0.1f, 0, -0.12f), new Vector3(0.1f, 0, -0.04f)), (new Vector3(0.1f, 0, -0.04f), new Vector3(0.3f, 0, -0.12f)),
        };

        /// <summary>Soğuk koridorun üç kısa yatay çizgisi (kare yerel).</summary>
        static readonly List<(Vector3, Vector3)> ColdStrokes = new List<(Vector3, Vector3)>
        {
            (new Vector3(-0.28f, 0, 0.16f), new Vector3(0.28f, 0, 0.16f)), (new Vector3(-0.28f, 0, 0f), new Vector3(0.28f, 0, 0f)),
            (new Vector3(-0.28f, 0, -0.16f), new Vector3(0.28f, 0, -0.16f)),
        };

        static readonly List<(Vector3, Vector3)> OilGloss = new List<(Vector3, Vector3)>
        {
            (new Vector3(-0.27f, 0, 0.1f), new Vector3(-0.08f, 0, 0.27f)), (new Vector3(0.06f, 0, -0.22f), new Vector3(0.2f, 0, -0.09f)),
        };

        /// <summary>Olay işaretinin konumu: duvar karesinde (arşiv rafının bloğu) bloğun üstünde.</summary>
        Vector3 HazardAt(int k, float height) => W(k % Baskin.N, k / Baskin.N) + Vector3.up * (HazardBase(k) + height);

        /// <summary>Olay işaretinin karede oturduğu yüzey: duvar karesinde bloğun üstü, değilse zemin (0).</summary>
        float HazardBase(int k) => Roof(k) > 0 ? WallTop - 0.012f : 0;

        void HzFill(int k, string kind, Color color)
        {
            if (hazardFillsUsed == hazardFills.Count) hazardFills.Add(Flat("Hazard fill", Vector3.zero, 0.94f, lib.highlight).GetComponent<Renderer>());
            var fill = hazardFills[hazardFillsUsed++];
            // Karo vurgusunun (0,02) altında: yürüme ve isabet taraması olayın üstünde okunur
            fill.transform.position = HazardAt(k, 0.017f);
            fill.gameObject.SetActive(true);
            SetColor(fill, color);
            hazardShown.Add((kind, k, fill.gameObject));
        }

        RaidArrow HzMark(int k, string kind, float height = 0.03f)
        {
            if (hazardMarksUsed == hazardMarks.Count) hazardMarks.Add(Mark("Hazard mark", Vector3.zero, 0));
            var mark = hazardMarks[hazardMarksUsed++];
            mark.transform.position = HazardAt(k, height);
            mark.transform.localScale = Vector3.one;
            mark.gameObject.SetActive(true);
            hazardShown.Add((kind, k, mark.gameObject));
            return mark;
        }

        /// <summary>Dünya uçlarıyla çizilen ok ya da şerit (turnike, tüp hattı, süzgeç çekişi, kaynak kolu).</summary>
        RaidArrow HzStroke(string kind, int k)
        {
            if (hazardStrokesUsed == hazardStrokes.Count) hazardStrokes.Add(NewArrow("Hazard stroke", lib.tileMarks));
            var stroke = hazardStrokes[hazardStrokesUsed++];
            stroke.gameObject.SetActive(true);
            hazardShown.Add((kind, k, stroke.gameObject));
            return stroke;
        }

        RaidArrow Pulse(RaidArrow mark) { hazardPulse.Add(mark.transform); return mark; }

        /// <summary>Arşiv rafının rayı: rayın yönünde iki grafit şerit (komşu ray karesinden yön bulunur).</summary>
        void HzRail(int k, string kind, float px, HashSet<int> rails)
        {
            int x = k % Baskin.N;
            bool across = (x > 0 && rails.Contains(k - 1)) || (x < Baskin.N - 1 && rails.Contains(k + 1));
            var along = (across ? Vector3.right : Vector3.forward) * 0.47f;
            var side = (across ? Vector3.forward : Vector3.right) * 0.16f;
            HzMark(k, kind, 0.026f).SetLines(new List<(Vector3, Vector3)> { (-along + side, along + side), (-along - side, along - side) }, Alpha(lib.hazardRail, 0.85f), px * 2.4f);
        }

        /// <summary>Robot kolu (kaynak karesinin komşusundaki "kol") kareye döndürür: modelin torcu oraya uzanır.</summary>
        void AimArm(Baskin.BState B, int k)
        {
            int x = k % Baskin.N, y = k / Baskin.N;
            foreach (var d in Baskin.Dirs)
            {
                int bx = x + d[0], by = y + d[1];
                if (bx < 0 || by < 0 || bx >= Baskin.N || by >= Baskin.N || Baskin.CellAt(B, bx, by).O?.K != "kol") continue;
                if (objects.TryGetValue(Key(bx, by), out var model) && model != null) model.AimAt(W(x, y));
                return;
            }
        }

        /// <summary>Turnike kenarı: kenar boyunca soluk kol ve izinli yönde kısa ok (iki yöne açık geçitte çift uçlu); bu tur
        /// sonunda dönecekse kesik.</summary>
        void DrawGate(Baskin.HazardEdge e, float px)
        {
            int k = Key(e.X, e.Y);
            var inside = W(e.X, e.Y); var outside = W(e.X2, e.Y2);
            var mid = (inside + outside) * 0.5f + Vector3.up * 0.05f;
            var outward = (outside - inside).normalized;
            var along = Vector3.Cross(Vector3.up, outward);
            const float reach = 0.24f;
            // Tesis aşama 12 · Katar'ın açık kenarı: kare kenarı boyunca kesik uyarı çizgisi (~3 px) ve dışa bakan tek kısa tırnak; titremez.
            // Tırnak karenin içinde kalır (güney kenarında sütun harflerinin üstüne binmez)
            // Rev6: renk rules.katar'ın mürekkebi (stil yoksa eski hazardBrink)
            if (e.Kind == "brink")
            {
                var brink = RuleOf(e.Kind)?.Ink ?? lib.hazardBrink;
                HzStroke(e.Kind, k).Set(mid - along * 0.46f, mid + along * 0.46f, brink, true, px * 3, 0, 0, false);
                HzStroke(e.Kind, k).Set(mid - outward * 0.22f, mid - outward * 0.03f, brink, false, px * 2.6f, 0, 0, true, px * 9);
                return;
            }
            // Yalpa: yokuş aşağı kenarda dışa bakan ok; bir tur önceden soluk ve kesik (tilt_next), yatış turunda koyu (tilt)
            if (e.Kind == "tilt" || e.Kind == "tilt_next")
            {
                // Ek5-G6: çelikte kenar okları ekran katmanında, kenarın her satırında (DrawRuleCurves; yön Core'un kenarlarından)
                if (ScreenRules && RuleOf(e.Kind)?.EdgeArrow != null) { tiltEdges.Add(e); return; }
                bool soon = e.Kind == "tilt_next";
                // Rev6: renk rules.yalpa'nın mürekkebi (stil yoksa eski hazardTilt)
                var tilt = RuleOf(e.Kind)?.Ink ?? lib.hazardTilt;
                HzStroke(e.Kind, k).Set(mid - outward * 0.42f, mid - outward * 0.04f, soon ? Alpha(tilt, 0.5f) : tilt, soon, px * (soon ? 3f : 3.6f), 0, 0, true, px * 12);
                return;
            }
            HzStroke("edge", k).Set(mid - along * 0.3f, mid + along * 0.3f, Alpha(lib.hazardGate, 0.45f), false, px * 2, 0, 0, false);
            if (e.Kind == "both")
            {
                HzStroke("edge", k).Set(mid, mid + outward * reach, lib.hazardGate, e.Soon, px * 3, 0, 0, true, px * 10);
                HzStroke("edge", k).Set(mid, mid - outward * reach, lib.hazardGate, e.Soon, px * 3, 0, 0, true, px * 10);
                return;
            }
            // in: dışarıdan içeri (X2, Y2 → X, Y); out: içeriden dışarı
            var sign = e.Kind == "in" ? -1f : 1f;
            HzStroke("edge", k).Set(mid - outward * (reach * sign), mid + outward * (reach * sign), lib.hazardGate, e.Soon, px * 3.2f, 0, 0, true, px * 12);
        }

        /// <summary>Hat: tüpün uçuş hattı (tube soluk, tube_hot parlak) ya da süzgecin çekişi (pull); Hit: ucu kırmızı.</summary>
        void DrawHazardLine(Baskin.HazardLine l, float px)
        {
            int k = Key(l.X, l.Y);
            if (l.X == l.X2 && l.Y == l.Y2) return;
            var a = W(l.X, l.Y); var b = W(l.X2, l.Y2);
            var dir = (b - a).normalized;
            if (l.Kind == "pull")
            {
                var from = a + Vector3.up * 0.08f + dir * 0.22f; var to = b + Vector3.up * 0.08f - dir * 0.18f;
                if (!l.Hit) { HzStroke(l.Kind, k).Set(from, to, lib.hazardDrain, false, px * 3.4f, 0, 0, true, px * 13); return; }
                HzStroke(l.Kind, k).Set(from, to - dir * 0.12f, lib.hazardDrain, false, px * 3.4f, 0, 0, false);
                HzStroke(l.Kind, k).Set(to - dir * 0.18f, to, lib.threat, false, px * 3.4f, 0, 0, true, px * 13);
                return;
            }
            // Tesis aşama 12 · Yalpa'nın kayması: kayacak şeyden varışa kısa hat (deniz yeşili); çarpacaksa (Hit) hat kare kenarında
            // biter, ucu kırmızı (süzgecin çekişi kalıbı)
            // §B.9 istif'in itme oku (shove) aynı kalıp, vinç renginde
            if (l.Kind == "slide" || l.Kind == "shove")
            {
                // Ek5-G6 (sa8.js rArrow; A1, A11): çelikte ekran katmanında şeridin renginde. Kayma çarpsa da ok varış karesine kadar (çarpmanın
                // −1'i kural hasarı kutusunda, SyncRuleDamage); vinç bekleyecekse (shove Hit) itilmez, ok karenin kenarında biter
                if (ScreenRules && RuleOf(l.Kind) is RaidRuleStyle rs && rs.Arrow != null)
                {
                    intentLayer.AddRule(new RaidIntentLayer.RuleArrow
                    {
                        Shape = RaidIntentLayer.RuleShape.Arrow, Group = RuleGroupHazard, From = a, To = l.Kind == "shove" && l.Hit ? (a + b) * 0.5f : b,
                        Mark = rs.Mark, Path = rs.Arrow,
                    });
                    return;
                }
                // Rev6: rules.vinc / rules.yalpa mürekkebi (stil yoksa eski renkler); çarpan ucun kırmızısı hasardır, kalır
                var ink = RuleOf(l.Kind)?.Ink ?? (l.Kind == "shove" ? lib.hazardCrane : lib.hazardTilt);
                var from = a + Vector3.up * 0.07f + dir * 0.2f;
                if (!l.Hit) { HzStroke(l.Kind, k).Set(from, b + Vector3.up * 0.07f - dir * 0.28f, ink, false, px * 3.2f, 0, 0, true, px * 12); return; }
                var stop = a + Vector3.up * 0.07f + dir * 0.47f;
                HzStroke(l.Kind, k).Set(from, stop - dir * 0.13f, ink, false, px * 3.2f, 0, 0, false);
                HzStroke(l.Kind, k).Set(stop - dir * 0.15f, stop, lib.threat, false, px * 3.2f, 0, 0, true, px * 12);
                return;
            }
            bool hot = l.Kind == "tube_hot";
            var start = a + Vector3.up * 0.035f + dir * 0.3f;
            var end = b + Vector3.up * 0.035f + dir * (l.Hit ? -0.2f : 0.4f);
            HzStroke(l.Kind, k).Set(start, end, Alpha(lib.hazardTube, hot ? 1 : 0.42f), false, px * (hot ? 6 : 5), 0, 0, false);
            // Hattaki ilk birim: ucu kırmızı (soğuk tüpte soluk)
            if (l.Hit) HzStroke(l.Kind, k).Set(end - dir * 0.08f, end + dir * 0.14f, Alpha(lib.threat, hot ? 1 : 0.5f), false, px * (hot ? 4 : 3.4f), 0, 0, true, px * 13);
        }

        /// <summary>Kural etiketinin bağlandığı nokta: karede kendi modeli olan nesne varsa onun tepesi (kartların yüksekliği), yoksa ortak 0,75.</summary>
        Vector3 HazardLabelAt(int k)
        {
            float top = Mathf.Max(rules != null ? rules.LabelTop(k) : 0, objects.TryGetValue(k, out var piece) && piece != null ? piece.RuleLabelTop : 0);
            return top > 0 ? W(k % Baskin.N, k / Baskin.N) + Vector3.up * top : HazardAt(k, 0.75f);
        }

        /// <summary>Çizili kural etiketleri (Ek5-I4b): çapadan kayması (itilmeden önce; px, y yukarı) ve işaretinin karesi. Etiket nesnesinin
        /// karesinde durur, işaretinkinde de açılır (KAYNAK: kolun karesi ve vuracağı kare).</summary>
        readonly Dictionary<RaidWorldLabel, (Vector2 offset, int mark)> ruleTags = new Dictionary<RaidWorldLabel, (Vector2, int)>();

        /// <summary>İşaretin kısa etiketi (Core çevirmiş gelir): "SİS" kâğıdı gibi karenin üstünde; tehlikede kırmızı, gelecekte kesik kenar.
        /// <paramref name="at"/>: etiketin karesi (<see cref="RaidRulePlacement.TagTile"/>); <paramref name="k"/>: işaretin karesi.</summary>
        void HzLabel(int k, (int x, int y) at, string kind, string text, bool lit)
        {
            int stand = Key(at.x, at.y);
            if (hazardLabelsUsed == hazardLabels.Count) hazardLabels.Add(NewPaperLabel("Hazard tag", 14));
            var tag = hazardLabels[hazardLabelsUsed++];
            // Aşama 12: "YALPA 1" (bu tur sonunda yatış) tehlike; "YALPA 2" geleceğin kesik kenarıyla
            bool danger = kind == "rail_close" || kind == "gas_lit" || kind == "crack_due" || kind == "tube_hot" || kind == "barrel_hot" || kind == "weld" || kind == "drain_next" || kind == "tilt" || kind == "crane_land" || (kind == "leak" && lit);
            tag.SetAnchor(HazardLabelAt(stand));
            bool dashed = kind.EndsWith("_next", StringComparison.Ordinal);
            // Rev6 Aşama 1 · şartın etiketi renklerini stilden alır: olay hâli (VİNÇ 1, VARİL n, KAYNAK, YALPA 1 …) çip rengiyle
            // (rules.family.*.chip; öneri kapalıyken kırmızı), gelecek hâli kesik kenar chipStroke'la, öteki hâller grafit yazı ve
            // aile mürekkebi kenar. Kâğıt etiket olarak kalır; dolu çip (chip zemin, chipText) Aşama 5'in çizimidir
            if (RuleOf(kind) is RaidRuleStyle r)
            {
                bool ev = RaidRuleStyle.StateForKind(kind) == "event";
                var chip = r.EventFlickerInk ? r.Chip : lib.threat;
                // Ek5-G6 (PROMPT §7.2, sa8.js label kind 'rule'): çelikte kural etiketi (chipBg zemin, chipStroke kenar, ▲ ui, chipText yazı);
                // kâğıt görünüşte bugünkü renkler. Düzeltme: kutu çapanın rules.label.offsetPx kadar üstünde (tasarımın d'si; A4 −22, A5 −18,
                // A12 −16; kayma gösterilmeden önce, ilk Refresh'te yerinde)
                var offset = r.Label != null ? new Vector2(r.Label.Offset.x, -r.Label.Offset.y) : Vector2.zero;
                if (tag.Box != null) { tag.Box.SetScreenOffset(offset); ruleTags[tag] = (offset, k); }
                tag.ShowRule(text, r, ev ? chip : graphiteColor, ev ? chip : dashed ? r.ChipStroke : r.Ink, dashed);
            }
            else
            {
                // Havuzdaki etiket önce kural etiketi olduysa kayması kalmasın
                if (tag.Box != null) tag.Box.SetScreenOffset(Vector2.zero);
                tag.Show(text, danger ? lib.threat : graphiteColor, danger ? lib.threat : HazardInk(kind), dashed);
            }
            // §7.2: kural etiketi yalnız üstüne gelince
            RulePlace(tag, stand);
            hazardShown.Add((kind, k, tag.gameObject));
        }

        /// <summary>Kural etiketini yerine oturtur (Ek5-I4b): görünen bir künyeyi ya da yer etiketini kesiyorsa onun satırında yanına geçer
        /// (<see cref="RaidRulePlacement.TagPush"/>), sonra etiketler gibi ekranın içine çekilir. Künyeler yerleştikten sonra çağrılır.</summary>
        void PlaceRuleTag(RaidWorldLabel tag, Vector2 offset)
        {
            tag.ResetAnchor();
            tag.SetScreenOffset(offset);
            labelRects.Clear();
            foreach (var l in labelRules)
                if (l.label != null && l.rule != LabelRule.Guide && l.label.gameObject.activeSelf && !ruleTags.ContainsKey(l.label)) labelRects.Add(l.label.ScreenBounds);
            if (tag.Style != null && labelRects.Count > 0)
            {
                float px = screenLabelCanvas != null ? screenLabelCanvas.scaleFactor : 1;
                var push = RaidRulePlacement.TagPush(tag.ScreenBounds, labelRects, tag.Style.labelGap * px, cam.pixelRect);
                if (push != Vector2.zero) tag.SetScreenOffset(offset + push / px);
            }
            clampGroup.Clear(); clampGroup.Add(tag); ClampToScreen();
        }

        /// <summary>Olay türünün mürekkebi (etiket kenarı, patlama halkası): tesis şartında stilin mürekkebi (rules.*), değilse eski renk.</summary>
        Color HazardInk(string kind) => RuleOf(kind) is RaidRuleStyle r ? r.Ink : LegacyHazardInk(kind);

        /// <summary>Stil yokken (örnek tahta, editör önizlemesi, içe aktarılmamış tema) türün eski mürekkebi.</summary>
        Color LegacyHazardInk(string kind) => kind switch
        {
            "cloud" or "cloud_next" or "nozzle" => lib.hazardCloudEdge,
            "rail" or "rail_gap" or "rail_close" or "rail_open" => lib.hazardRail,
            "gas" or "gas_next" or "leak" => lib.hazardGas,
            "gas_lit" => lib.hazardFlame,
            "crack" or "crack_due" => lib.hazardCrack,
            "stop" or "stop_cab" or "ghost" => lib.hazardLift,
            "freeze" or "freeze_next" => lib.hazardFreeze,
            "hol" => lib.hazardHall,
            "weld" or "weld_next" => lib.hazardWeld,
            "live" => lib.hazardLive,
            "dead" => lib.hazardDead,
            "drain" or "drain_next" => lib.hazardDrain,
            "tube_hot" => lib.hazardTube,
            "barrel_hot" or "barrel_blast" => lib.hazardFlame,
            "melt" => lib.hazardMelt,
            "flood" => lib.hazardFlood,
            "lumber" or "lumber_lit" => lib.hazardFlame,
            "cold" => lib.hazardCold,
            "container" or "crane_spot" or "crane_land" or "crane_wait" or "shove" => lib.hazardCrane,
            "shelter" => lib.hazardStorm,
            "oil" or "oil_next" or "hose" => lib.hazardOil,
            "tilt" or "tilt_next" => lib.hazardTilt,
            _ => graphiteColor,
        };

        /// <summary>Çizilen olay katmanından bu türleri gizler (key &lt; 0: bütün kareler); sonraki Sync yeniden çizer.</summary>
        void HideHazards(int key, params string[] kinds)
        {
            foreach (var (kind, k, go) in hazardShown)
                if (go != null && (key < 0 || k == key) && Array.IndexOf(kinds, kind) >= 0) { go.SetActive(false); DropLabels(l => l.label.gameObject == go); }
        }

        /// <summary>Olay çizimi duruyor mu: görünen işaret ya da kaydı duran etiket (üstüne gelinmeyen kuralın etiketi gizlidir, söndürülmüş
        /// değildir).</summary>
        bool HazardOn(GameObject go)
        {
            if (go == null) return false;
            if (go.activeSelf) return true;
            foreach (var l in labelRules) if (l.label != null && l.label.gameObject == go) return true;
            return false;
        }

        /// <summary>Bu türlerin görünen işaretlerinin kareleri (canlandırmada her kareye kısa patlama).</summary>
        List<int> HazardKeys(params string[] kinds) =>
            hazardShown.Where(s => HazardOn(s.go) && Array.IndexOf(kinds, s.kind) >= 0).Select(s => s.key).Distinct().ToList();

        /// <summary>Nesnenin görünüşü (Ek5-G2a): bu baskında patlayacak ya da yanacak varil ve yığın tutuşmuş (etiketiyle aynı koşul), canı yarıya
        /// inmiş çekirdek hasarlı.</summary>
        public static RaidPieceLibrary.Look LookOf(Baskin.BState B, Baskin.Obj o, int x, int y)
        {
            if ((o.K == "varil" || o.K == "kereste") && B.Ev != null && B.Ev.Fuses.Any(f => f.X == x && f.Y == y && f.Due != 0)) return RaidPieceLibrary.Look.Burning;
            return o.K == "core" && o.Hp * 2 <= o.Max ? RaidPieceLibrary.Look.Damaged : RaidPieceLibrary.Look.Normal;
        }

        /// <summary>Birimin görünüşü: döküm oluğunda duran bakım robotu kızgın (tasarımın A3'ü, <c>hotRobot</c>; Ek5-S199). Öbür birimler
        /// olukta da olağan görünür ve yüzeyde durur.</summary>
        public static RaidPieceLibrary.Look LookOf(Baskin.BState B, Baskin.Unit u) => LookOf(B, u.Type, u.X, u.Y);

        /// <summary>Bu türden birimin (x, y)'de duracağı görünüş (önizlemenin hayaleti gideceği karenin görünüşünü alır).</summary>
        static RaidPieceLibrary.Look LookOf(Baskin.BState B, string unitType, int x, int y) =>
            unitType == "bakim" && B != null && InBoard(x, y) && Baskin.CellAt(B, x, y).Melt ? RaidPieceLibrary.Look.Burning : RaidPieceLibrary.Look.Normal;

        /// <summary>
        /// Nesnenin prefab'ı: kopya dolabı (<see cref="RaidRoomKit.spawnerModel"/>, Ek5-H2, Ek5-S162 a) kitte varsa kitten, yoksa kütüphaneden (<see cref="RaidPieceLibrary.Object(string, RaidPieceLibrary.Look)"/>).
        /// Kit önizlemesi de bunu okur.
        /// </summary>
        public static RaidPiece ObjectPrefab(RaidPieceLibrary lib, RaidRoomKit kit, string kind, RaidPieceLibrary.Look look = RaidPieceLibrary.Look.Normal) =>
            kind == "spawner" && kit != null && kit.spawnerModel != null ? kit.spawnerModel
            : lib.Object(kind, look);

        /// <summary>
        /// Nesnenin parçası: yağma görevinde hedef ikmal sandığı; yedek parçayla olay nesnesi (tüp ve kol kaidesi ölçeklenir; enkaz
        /// yığını kırık dolap enkazından kurulur).
        /// </summary>
        RaidPiece NewObjectPiece(string kind, int x, int y, bool loot, RaidPieceLibrary.Look look = RaidPieceLibrary.Look.Normal)
        {
            if (loot && Baskin.IsTarget(kind) && lib.lootCrate != null) return Instantiate(lib.lootCrate, W(x, y), Quaternion.identity, piecesRoot);
            if (kind == "enkaz" && !lib.HasOwnPiece(kind) && lib.rubble != null)
            {
                var go = Instantiate(lib.rubble, W(x, y), Quaternion.Euler(0, (x * 37 + y * 53) % 360, 0), piecesRoot);
                go.transform.localScale = lib.FallbackScale(kind);
                // Tıklama (çarpıştırıcı → parça) ve kırılma canlandırması için parça bileşeni; gövdesi kökün kendisi
                return go.AddComponent<RaidPiece>();
            }
            var prefab = ObjectPrefab(lib, Kit, kind, look);
            var piece = Instantiate(prefab, W(x, y), Quaternion.Euler(0, ObjectYaw(kind, x), 0), piecesRoot);
            if (!lib.HasOwnPiece(kind)) piece.transform.localScale = lib.FallbackScale(kind);
            // Durum alt ağı olan nesne (telsiz istasyonunun lambaları, 22 Aralık 2026) durum renklerini alır
            if (piece.State != null) piece.SetStateStyle(lib.pieceState);
            return piece;
        }

        readonly List<RaidArrow> arrowShadows = new List<RaidArrow>(), extraArrows = new List<RaidArrow>();
        /// <summary>Son eşitlenen tahta (havan ve kalkan oku hedefin tepe noktasını bulur).</summary>
        Baskin.BState lastState;
        /// <summary>Uyanan robotun kimliği → uyanmasından sonraki tur (o tur boyunca UYANDI etiketi taşır).</summary>
        readonly Dictionary<int, int> woke = new Dictionary<int, int>();
        /// <summary>Makine bu tur mu uyandı (savunmada: geldi). İnceleme kartının "yeni geldi" satırı etiketle aynı veriyi okur (Ek5-E6b).</summary>
        public bool JustWoke(int unit) => lastState != null && JustWoke(lastState, unit);
        bool JustWoke(Baskin.BState B, int unit) => woke.TryGetValue(unit, out int turn) && B.Turn == turn;
        readonly List<RaidWorldLabel> badgeLabels = new List<RaidWorldLabel>();

        /// <summary>Ekranda istenen yükseliş (referans px) → dikey dünya birimi: yay yüksekliği pikselden. Dikey birim ekranda kameranın
        /// yukarı ekseninin düşeyi kadar kısalır: 45°'de 1/√2 (81,25 / 114,905), yani oran 1,4142 (Ek5-B1).</summary>
        float RisePx(float px) => PixelWorld * px / (cam != null ? Mathf.Max(0.1f, cam.transform.up.y) : Mathf.Sqrt(0.5f));

        RaidArrow Extra(int i)
        {
            if (i == extraArrows.Count) extraArrows.Add(NewArrow("Intent extra"));
            extraArrows[i].gameObject.SetActive(true);
            return extraArrows[i];
        }

        void Shadow(int i, Vector3 from, Vector3 to, bool dashed, float width, float arc, bool tip, float head)
        {
            if (i == arrowShadows.Count)
            {
                var s = NewArrow("Intent shadow");
                s.GetComponent<MeshRenderer>().sortingOrder = -1;
                arrowShadows.Add(s);
            }
            var shadow = arrowShadows[i];
            shadow.gameObject.SetActive(true);
            shadow.GetComponent<MeshRenderer>().enabled = true;
            var offset = cam.transform.right * (PixelWorld * 1.5f) - cam.transform.up * (PixelWorld * 2);
            shadow.Set(from + offset, to + offset, new Color(0, 0, 0, 0.28f), dashed, width, arc, 0, tip, head);
        }

        void Badge(ref int used, Sprite icon, Vector3 world, float size)
        {
            if (icon == null) return;
            if (used == badgeLabels.Count) badgeLabels.Add(NewPaperLabel("Intent badge", 12, false));
            var badge = badgeLabels[used++];
            badge.SetAnchor(world);
            badge.ShowIcon(icon, size, Color.white);
        }

        /// <summary>
        /// Bir niyetin oku (S9-C/C2): ateş düz 3,4 px; yakın dövüş ve kilit yay 4,6 px (kilitte kıskaç rozeti); onarım kesik
        /// 2,6 px + anahtar; havan yüksek yay (kirişin 0,4'ü, en az 90 px) namludan; kalkan çift şerit, ucu yok, kalkan rozeti;
        /// kopyalama kesik + uç 11 px, dron rozeti. Zarar vermeyenler #854005. <paramref name="overlay"/>: ok ekran katmanında çizilir, 3B
        /// yayın ikinci çizgisi ve rozeti kurulmaz (tasarımın okunda rozet yok).
        /// </summary>
        void DrawIntent(RaidArrow arrow, string kind, int fx, int fy, int tx, int ty, bool overlay, ref int shadows, ref int extras, ref int badges)
        {
            var start = W(fx, fy) + Vector3.up * 0.30f;
            var end = W(tx, ty) + Vector3.up * 0.16f;
            var direction = (end - start).normalized;
            float px = PixelWorld;
            bool quiet = kind == "shield" || kind == "clone" || kind == "build" || kind == "seal";
            var color = quiet ? lib.intentQuiet : lib.intent;
            float width = 3.4f, arc = 0, head = 16;
            bool dashed = false, tip = true;
            switch (kind)
            {
                case "flame":
                case "ram":
                case "pull":
                case "frost":
                case "thrust":
                case "shoot":
                    start += direction * 0.24f; end -= direction * 0.40f;
                    break;
                case "lob":
                {
                    start = W(fx, fy) + Vector3.up * 0.8f;
                    var target = Baskin.UnitAt(lastState, tx, ty);
                    end = W(tx, ty) + Vector3.up * (target != null && units.TryGetValue(target.Id, out var tp) && tp != null ? tp.VisualHeight : 0.16f) + cam.transform.up * (px * 10);
                    float chord = Vector3.Distance(start, end) / px;
                    arc = RisePx(Mathf.Max(0.4f * chord, 90));
                    break;
                }
                case "repair":
                    width = 2.6f; arc = RisePx(26); dashed = true; head = 11; start += direction * 0.24f; end -= direction * 0.30f;
                    break;
                case "shield":
                    width = 1.6f; arc = RisePx(20); tip = false; start += direction * 0.24f; end -= direction * 0.30f;
                    break;
                case "build":
                case "seal":
                case "clone":
                    width = 2.6f; dashed = true; head = 11; start += direction * 0.24f; end -= direction * 0.30f;
                    break;
                default:
                    // Yakın dövüş ve kilit: yay 4,6 px (yükselme 14–26 px), uç 15 px
                    width = 4.6f; arc = RisePx(20); head = 15; start += direction * 0.24f; end -= direction * 0.30f;
                    break;
            }
            Shadow(shadows++, start, end, dashed, px * width, arc, tip, px * head);
            arrow.Set(start, end, color, dashed, px * width, arc, 0, tip, px * head);
            if (overlay) return;
            Vector3 mid = (start + end) * 0.5f + Vector3.up * arc;
            switch (kind)
            {
                case "shield":
                {
                    // Çift şerit: ikinci çizgi 3,2 px yanda
                    var across = Vector3.Cross(Vector3.up, (end - start).normalized) * (px * 3.2f);
                    var twin = Extra(extras++);
                    twin.Set(start + across, end + across, color, false, px * width, arc, 0, false);
                    var shielded = Baskin.UnitAt(lastState, tx, ty);
                    float top = shielded != null && units.TryGetValue(shielded.Id, out var sp) && sp != null ? sp.VisualHeight : 0.5f;
                    Badge(ref badges, lib.badgeShield, W(tx, ty) + Vector3.up * top + cam.transform.up * (px * 22), 28);
                    break;
                }
                case "lock": Badge(ref badges, lib.badgeClamp, mid, 26); break;
                case "repair": Badge(ref badges, lib.badgeWrench, mid, 22); break;
                case "clone": Badge(ref badges, lib.badgeClone, W(tx, ty) + Vector3.up * 0.2f, 24); break;
            }
        }

        // ------------------------------------------------------------------ etiketlerin görünürlüğü (Ek 5 · Ek5-D1b)
        void RulePlace(RaidWorldLabel label, int key) => labelRules.Add((label, LabelRule.Place, 0, key % Baskin.N, key / Baskin.N, Vector3.zero));

        /// <summary>Rehber sekmesi (Ek 5 · Ek5-D6; tasarımın <c>sr7.js</c>'i, R01): bağlantı noktası gösterilen karenin ekrandaki sağ köşesi, zeminde;
        /// öteki etiketlerin altında çizilir. Görünürlüğü <see cref="RaidLabelFocus.GuideTab"/>.</summary>
        void SyncGuideTab()
        {
            if (!(guideTile is (int x, int y)) || string.IsNullOrEmpty(guideText)) { if (guideTab != null) guideTab.SetVisible(false); return; }
            if (guideTab == null)
            {
                guideTab = NewPaperLabel("Guide tab", 16);
                if (guideTab.Box != null) guideTab.Box.transform.SetAsFirstSibling();
            }
            guideTab.SetAnchor(W(x + 0.5f, y + 0.5f));
            guideTab.ShowGuideTab(guideText, graphiteColor);
            labelRules.Add((guideTab, LabelRule.Guide, 0, x, y, Vector3.zero));
        }

        /// <summary>Birimin etiketi; çapası yazılmış olmalı (parçasına göre yeri saklanır).</summary>
        void RuleUnit(RaidWorldLabel label, LabelRule rule, Baskin.Unit u) => labelRules.Add((label, rule, u.Id, u.X, u.Y, label.Anchor - W(u.X, u.Y)));

        bool IsRuled(RaidWorldLabel label) { foreach (var l in labelRules) if (l.label == label) return true; return false; }

        /// <summary>Etiketleri kaldırır: gizlenir ve kaydı silinir, odak değişse de sonraki <see cref="Sync"/>'e dek açılmaz.</summary>
        void DropLabels(Predicate<(RaidWorldLabel label, LabelRule rule, int unit, int x, int y, Vector3 lift)> match)
        {
            for (int i = labelRules.Count - 1; i >= 0; i--)
            {
                if (labelRules[i].label == null || !match(labelRules[i])) continue;
                labelRules[i].label.SetVisible(false);
                labelRules.RemoveAt(i);
            }
        }

        /// <summary>Etiket bu odakta görünür mü (<see cref="RaidLabelFocus"/>'un kuralları). Sıra kutusu etikete bitişikken yalnız etiketiyle
        /// birlikte çizilir: etiketi düşüşle kalkan makinenin kutusu Alt'a kalır.</summary>
        bool LabelShown((RaidWorldLabel label, LabelRule rule, int unit, int x, int y, Vector3 lift) l)
        {
            switch (l.rule)
            {
                case LabelRule.Pawn: return LabelFocus.PawnLabel(l.unit, l.x, l.y);
                case LabelRule.Machine: return LabelFocus.MachineLabel(l.unit, l.x, l.y);
                case LabelRule.Order:
                    var box = LabelFocus.MachineOrder(l.unit, l.x, l.y);
                    return box == RaidLabelFocus.OrderBox.Bare || box == RaidLabelFocus.OrderBox.Attached && (LabelFocus.ShowAllOrders || HasUnitLabel(l.unit));
                case LabelRule.Guide: return LabelFocus.GuideTab;
                default:
                    return LabelFocus.PlaceLabel(l.x, l.y) || ruleTags.TryGetValue(l.label, out var tag) && LabelFocus.PlaceLabel(tag.mark % Baskin.N, tag.mark / Baskin.N);
            }
        }

        bool HasUnitLabel(int unit) { foreach (var l in labelRules) if (l.unit == unit && l.rule != LabelRule.Order) return true; return false; }

        /// <summary>
        /// Kayıtlı etiketlerin görünürlüğünü odaktan okur. Görünen etiket kendi çapasında durur (Ek5-V21): birbirinden ve HUD panellerinden
        /// kaçmaz, yalnız ekranın kenarından taşan içeri çekilir; kural etiketi künyelerin yanına geçer (Ek5-I4b). Bir birimin etiketleri birlikte kayar, önizleme yazıları tek tek.
        /// </summary>
        void ApplyLabelFocus()
        {
            foreach (var l in labelRules) if (l.label != null) l.label.SetVisible(LabelShown(l));
            if (cam == null) return;
            for (int i = 0; i < labelRules.Count;)
            {
                int unit = labelRules[i].unit;
                clampGroup.Clear();
                do clampGroup.Add(labelRules[i++].label); while (unit != 0 && i < labelRules.Count && labelRules[i].unit == unit);
                if (unit != 0) ArrangeUnitLabels(unit);
                ClampToScreen();
            }
            foreach (var t in ruleTags) if (t.Key != null && t.Key.gameObject.activeSelf) PlaceRuleTag(t.Key, t.Value.offset);
            PlacePreviewTexts();
            foreach (var preview in paperLabels) { clampGroup.Clear(); clampGroup.Add(preview); ClampToScreen(); }
            for (int i = 0; i < ruleDamageUsed && i < ruleDamageLabels.Count; i++)
                if (ruleDamageLabels[i] != null && ruleDamageLabels[i].gameObject.activeSelf) PlaceRuleBox(ruleDamageUnits[i], ruleDamageLabels[i], ruleDamagePlaces[i], ruleDamageLift);
            layoutWidth = Screen.width; layoutHeight = Screen.height;
            layoutCameraPosition = cam.transform.position; layoutCameraRotation = cam.transform.rotation; layoutCameraSize = cam.orthographicSize;
        }

        readonly List<RaidWorldLabel> clampGroup = new List<RaidWorldLabel>();

        static RaidWorldLabel ShownLabel(Dictionary<int, RaidWorldLabel> pool, int unit) =>
            pool.TryGetValue(unit, out var label) && label != null && label.gameObject.activeSelf ? label : null;

        /// <summary>Çelikte birimin sıra kutusu ve UYANDI yazısı (Ek 5 · Ek5-D2b; tasarımın <c>sr7.js</c>'i): etiketi görünüyorsa kutu soluna
        /// bitişir, değilse (Alt) tepenin üstünde tek başına; UYANDI en solda.</summary>
        void ArrangeUnitLabels(int unit)
        {
            if (!SteelLabels) return;
            RaidWorldLabel tag = ShownLabel(hpLabels, unit), order = ShownLabel(orderLabels, unit);
            // Sıra kutusuyla etiket birlikte ortalanır: etiket kutunun yarısı kadar sağa
            if (tag != null && machineOrder.ContainsKey(unit) && order != null) tag.SetScreenOffset(labelPlacement.machine + new Vector2(tag.Style.orderBox / 2, 0));
            else if (tag != null && machineOrder.ContainsKey(unit)) tag.SetScreenOffset(labelPlacement.machine);
            if (order != null) order.Box.PlaceOrder(tag != null ? tag.Box : null);
            if (wokeUnits.Contains(unit) && ShownLabel(stateLabels, unit) is RaidWorldLabel state && (order ?? tag) is RaidWorldLabel beside) state.Box.PlaceBefore(beside.Box);
        }

        /// <summary>Etiketler birimleriyle gider (Ek 5 · Ek5-D2b): yürüyen, itilen, hamle yapan birimin etiketleri parçasının yerini izler
        /// (sıçramasını değil). Gizli etiket de taşınır; odak yolda değişirse yerinde açılır.</summary>
        void FollowUnits()
        {
            bool moved = false;
            foreach (var l in labelRules)
            {
                if (l.unit == 0 || l.label == null || !units.TryGetValue(l.unit, out var piece) || piece == null || !piece.gameObject.activeSelf) continue;
                var at = piece.transform.position; at.y = TileTop; at += l.lift;
                if (l.label.Anchor == at) continue;
                l.label.SetAnchor(at);
                moved = true;
            }
            if (moved) { ApplyLabelFocus(); SyncLiftCover(); }
            foreach (var box in damageBoxes)
            {
                // Hasar kutusu da vurulanla gider (Ek5-D4); ekranın kenarında etiketlerin kuralıyla içeri çekilir. Her kutu kendi yüksekliğinde
                // (Ek5-I4a: kuralın kutusu makineninkinin yerine çıkmaz)
                if (box.Value == null) continue;
                bool rule = damagePlaces.TryGetValue(box.Key, out var place);
                if (units.TryGetValue(box.Key, out var piece) && piece != null && piece.gameObject.activeSelf)
                {
                    var at = piece.transform.position; at.y = TileTop;
                    box.Value.SetAnchor(at + (rule ? place.Lift : Vector3.up * labelPlacement.damageHeight));
                }
                // İtilmiş yer saklanır: düşen birimin etiketi kalkınca kutu geri kaymaz
                if (rule) damagePlaces[box.Key] = PlaceRuleBox(box.Key, box.Value, place, ruleDamageLift);
                else { clampGroup.Clear(); clampGroup.Add(box.Value); ClampToScreen(); }
            }
        }

        /// <summary><see cref="clampGroup"/>'un görünen etiketlerini çapalarına oturtur; kutuları ekrandan taşıyorsa birlikte içeri çeker.</summary>
        void ClampToScreen()
        {
            bool any = false;
            Rect bounds = default;
            foreach (var label in clampGroup)
            {
                if (label == null || !label.gameObject.activeSelf) continue;
                label.ResetAnchor();
                var rect = label.ScreenBounds;
                bounds = any ? Rect.MinMaxRect(Mathf.Min(bounds.xMin, rect.xMin), Mathf.Min(bounds.yMin, rect.yMin), Mathf.Max(bounds.xMax, rect.xMax), Mathf.Max(bounds.yMax, rect.yMax)) : rect;
                any = true;
            }
            if (!any) return;
            var screen = cam.pixelRect;
            var shift = new Vector2(Inward(bounds.xMin, bounds.xMax, screen.xMin, screen.xMax), Inward(bounds.yMin, bounds.yMax, screen.yMin, screen.yMax));
            if (shift == Vector2.zero) return;
            foreach (var label in clampGroup)
                if (label != null && label.gameObject.activeSelf) label.OffsetPixels(shift);
        }

        /// <summary>[min, max]'ı [from, to]'nun içine çeken kayma; sığmıyorsa başı görünür.</summary>
        static float Inward(float min, float max, float from, float to) => min < from ? from - min : max > to ? Mathf.Max(to - max, from - min) : 0;

        void LateUpdate()
        {
            FollowCarriedBodies();
            FollowRope();
            FollowParts();
            FollowUnits();
            SyncHalos();
            SettleShake();
            if (cam != null && (layoutWidth != Screen.width || layoutHeight != Screen.height || layoutCameraPosition != cam.transform.position || layoutCameraRotation != cam.transform.rotation || !Mathf.Approximately(layoutCameraSize, cam.orthographicSize))) ApplyLabelFocus();
        }

        void SetColor(Renderer r, Color c)
        {
            r.GetPropertyBlock(mpb);
            mpb.SetColor(MainColor, c); mpb.SetColor(BaseColor, c);
            r.SetPropertyBlock(mpb);
        }

        RaidArrow movePathArrow;
        readonly List<(int x, int y)> movePathShown = new List<(int x, int y)>();

        /// <summary>Tahtada çizili yürüyüş yolu (kareler, başlangıç dahil; testler). Çizili değilse boş.</summary>
        public IReadOnlyList<(int x, int y)> MovePathShown => movePathShown;

        /// <summary>
        /// Hareket emrinde fare altındaki yürüyüş karesine yol (geliştirici, 2026-11-24): kare merkezlerinden geçen kırık çizgi, birimin
        /// tabanının biraz dışından başlar, varışta uçla biter; renk yürüyüş karelerinin mavisi (<c>lib.move</c>, koyu). Her zaman üstte
        /// (<c>lib.overlay</c>). <see cref="SetPreview"/>'dan sonra çağrılır; <see cref="ClearPreview"/> siler. Ek5-S156 (a): <paramref name="free"/>
        /// adım başına bantta bedava adım (tasarımın ince açık mavi parçası; <see cref="RaidDesignMarkLayer.SetPath"/>); px'li eski çizgi okumaz.
        /// </summary>
        public void SetMovePath(IList<(int x, int y)> path, IList<bool> free = null)
        {
            ClearMovePath();
            if (path == null || path.Count < 2) return;
            // Ek 4 · E5 B3b: tasarımın kesik yolu (birim; marks.path), bugünkü px'li çizginin yerine
            if (design != null)
            {
                // Noktalı yol zemin işaretlerinde; bantta bedava adımın ince parçası altında kalır (oyuncu bedelini oradan okur)
                bool belt = free != null && free.Any(f => f);
                if (floorMarks != null) { floorMarks.SetPath(path.ToList()); floorMarks.Apply(); if (belt) design.SetPath(path, free, true); }
                else design.SetPath(path, free);
                movePathShown.AddRange(path);
                return;
            }
            if (movePathArrow == null) movePathArrow = NewArrow("Move path");
            var points = new List<Vector3>(path.Count);
            for (int i = 0; i < path.Count; i++) points.Add(W(path[i].x, path[i].y) + Vector3.up * 0.07f);
            // Birimin tabanını örtmesin: ilk nokta ilk parça boyunca içeri
            var first = (points[1] - points[0]).normalized;
            points[0] += first * 0.3f;
            movePathArrow.gameObject.SetActive(true);
            movePathArrow.SetPath(points, Alpha(lib.move, 0.95f), PixelWorld * 5, PixelWorld * 16);
            movePathShown.AddRange(path);
        }

        void ClearMovePath()
        {
            movePathShown.Clear();
            if (movePathArrow != null) movePathArrow.gameObject.SetActive(false);
            design?.ClearPath();
            if (floorMarks != null) { floorMarks.SetPath(null); floorMarks.Apply(); }
        }

        RaidArrow NewArrow(string name, Material material = null)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(RaidArrow));
            go.transform.SetParent(marksRoot, false);
            go.GetComponent<MeshRenderer>().sharedMaterial = material != null ? material : lib.overlay;
            return go.GetComponent<RaidArrow>();
        }

        // ------------------------------------------------------------------ önizleme
        /// <summary>Açık kenardan düşenin hayaletinin (ve DÜŞER'in yeri stilde yoksa yazısının) kenar karesinden uzaklığı (kare).</summary>
        public const float FallGhostOut = 0.8f;

        /// <param name="falls">Açık kenardan düşecekler (Katar'ın DÜŞER'i; tasarımın label kind 'rule'): düşenin son karesi, itişin yönü, yazı ve
        /// stil yokken rengi. Yeri düşüş okunun ucunun dışında (Ek5-I4b; <see cref="RaidRulePlacement.Fall"/>); oyuncunun önizlemesi ve
        /// makinenin itişi aynı yoldan. Kural stili yoksa düz yazı, hayaletin karesinde.</param>
        public void SetPreview(IList<(float x, float y, string text, Color color)> texts, IList<(int fx, int fy, int tx, int ty)> moves, ISet<int> blockedMoves = null,
            IList<(int x, int y, int dx, int dy, string text, Color color)> falls = null)
        {
            ClearPreview();
            for (int i = 0; i < moves.Count; i++)
            {
                var mv = moves[i];
                if (i == previewArrows.Count) previewArrows.Add(NewArrow("Preview"));
                // İtme oku çelikte ekran katmanında mavi şerit
                bool ribbon = SteelLabels && intentLayer != null;
                if (ribbon) intentLayer.AddRule(new RaidIntentLayer.RuleArrow { Shape = RaidIntentLayer.RuleShape.Push, Group = RuleGroupPreview, From = W(mv.fx, mv.fy), To = W(mv.tx, mv.ty) });
                previewArrows[i].gameObject.SetActive(!ribbon);
                previewArrows[i].Set(W(mv.fx, mv.fy) + Vector3.up * 0.06f, W(mv.tx, mv.ty) + Vector3.up * 0.06f, graphiteColor, false, PixelWorld * 3);
                var source = units.Values.FirstOrDefault(p => p.X == mv.fx && p.Y == mv.fy && p.gameObject.activeSelf);
                if (i == ghosts.Count) ghosts.Add(null);
                if (ghosts[i] != null) Kill(ghosts[i]);
                if (blockedMoves != null && blockedMoves.Contains(i)) { ghosts[i] = null; continue; }
                ghosts[i] = source != null ? Ghost(source, LookOf(lastState, source.Kind, mv.tx, mv.ty)) : Frame("Ghost position", Vector3.zero, graphiteColor, 0.7f, PixelWorld * 2);
                ghosts[i].transform.position = W(mv.tx, mv.ty);
                ghosts[i].SetActive(true);
            }
            for (int i = 0; i < texts.Count; i++)
            {
                var (x, y, text, color) = texts[i];
                var l = PreviewText(i, x, y, texts.Take(i).Count(t => t.x == x && t.y == y));
                l.Show(text, color, color);
            }
            var brink = falls != null ? RuleStyleFor(RuleStyles, lastState?.Ev?.Id, "brink") : null;
            for (int i = 0; falls != null && i < falls.Count; i++)
            {
                var (x, y, dx, dy, text, color) = falls[i];
                RaidWorldLabel l;
                if (brink?.Label?.Fall is { } style && (l = PaperLabel(texts.Count + i)).Steel)
                {
                    var (anchor, offset) = RaidRulePlacement.Fall(x, y, dx, dy, style);
                    l.SetAnchor(anchor);
                    l.SetScreenOffset(new Vector2(offset.x, -offset.y));
                }
                else l = PreviewText(texts.Count + i, x + dx * FallGhostOut, y + dy * FallGhostOut, 0);
                if (brink != null) l.ShowRule(text, brink, color, color);
                else l.Show(text, color, color);
            }
            ApplyLabelFocus();
        }

        /// <summary>Önizleme yazılarının havuzundan <paramref name="i"/>. etiket.</summary>
        RaidWorldLabel PaperLabel(int i)
        {
            while (paperLabels.Count <= i) paperLabels.Add(NewPaperLabel("Ability preview", 16));
            return paperLabels[i];
        }

        /// <summary>Karesindeki önizleme yazısının etiketi: çelikte yeri <see cref="PlacePreviewTexts"/>'te, kâğıtta karenin üstünde.</summary>
        RaidWorldLabel PreviewText(int i, float x, float y, int row)
        {
            var l = PaperLabel(i);
            if (l.Steel) previewTexts.Add((l, x, y, row));
            else l.SetAnchor(W(x, y) + Vector3.up * 1.25f + cam.transform.right * (i % 2 == 0 ? -0.18f : 0.18f));
            return l;
        }

        /// <summary>Çizili önizleme yazıları: karesi ve o karedeki sırası (aynı karenin yazıları üst üste).</summary>
        readonly List<(RaidWorldLabel label, float x, float y, int row)> previewTexts = new List<(RaidWorldLabel, float, float, int)>();

        /// <summary>Çelikte önizleme yazısının yeri: karede etiket görünüyorsa onun sağında, aynı satırda (karedeki bütün etiketlerin sağ kenarından
        /// sonra); yoksa hasar kutusunun yerinde. Etiketlere değmez (Ek 5 · Ek5-D2b).</summary>
        void PlacePreviewTexts()
        {
            if (previewTexts.Count == 0) return;
            var st = screenLabelPrefab.Style;
            foreach (var (label, x, y, row) in previewTexts)
            {
                // Karenin etiketi: nesneninki ya da biriminki (Alt'ta yalnız sıra kutusu); not ve olay yazıları yalnız sağ kenarı belirler
                var tag = ShownLabel(hpLabels, -Key((int)x, (int)y) - 1);
                float right = float.NegativeInfinity;
                foreach (var l in labelRules)
                {
                    // Rehber sekmesinin bağlantı noktası başka (karenin köşesi): yazılar ona göre dizilmez
                    if (l.x != x || l.y != y || l.label == null || l.rule == LabelRule.Guide || !l.label.gameObject.activeSelf) continue;
                    right = Mathf.Max(right, l.label.Box.Right);
                    if (tag == null && l.unit != 0) tag = l.label;
                }
                float rise = row * (st.height + st.labelGap);
                label.SetAnchor(tag != null ? tag.transform.position : W(x, y) + Vector3.up * labelPlacement.damageHeight);
                label.SetScreenOffset(tag != null ? new Vector2(right + st.labelGap, tag.Box.ScreenOffset.y + rise)
                    : new Vector2(Mathf.Max(st.damageOffset.x - st.damageBox.x / 2, right + st.labelGap), st.damageOffset.y + rise), new Vector2(0, .5f));
            }
        }

        /// <summary>Parçanın soluk kopyası. <paramref name="look"/> kaynağınkinden farklıysa (oluktaki robot dışarı, dışarıdaki oluğa itiliyor)
        /// kopya o görünüşün prefab'ından kurulur; yönü kaynağınki.</summary>
        GameObject Ghost(RaidPiece source, RaidPieceLibrary.Look look)
        {
            bool same = source.Look == look;
            var go = Instantiate(same ? source.gameObject : lib.Unit(source.Kind, look).gameObject, marksRoot);
            go.name = "Preview ghost";
            var p = go.GetComponent<RaidPiece>();
            if (p != null) p.Look = look;
            // Çenesi ya da çapası hedefinde olan robotun soluk kopyası bütündür
            if (same && p != null)
                foreach (var part in loose.Where(l => l.Owner == source))
                {
                    var node = part.Node == source.Jaw ? p.Jaw : part.Node == source.Anchor ? p.Anchor : null;
                    if (node != null) node.SetLocalPositionAndRotation(part.Home, part.Turn);
                }
            if (!same) { go.transform.rotation = source.transform.rotation; if (p != null) p.Sink(lib.rules.troughSink); }
            if (p != null) { p.SetWorldLabelsVisible(false); p.SetSelected(false); }
            foreach (var behaviour in go.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
            foreach (var collider in go.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            var material = ghostMaterial != null ? ghostMaterial : lib.highlight;
            foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.GetComponent<TMP_Text>() != null || renderer.GetComponent<TMP_SubMesh>() != null) { renderer.enabled = false; continue; }
                var sourceMaterials = renderer.sharedMaterials;
                var copies = Enumerable.Repeat(material, sourceMaterials.Length).ToArray();
                renderer.sharedMaterials = copies;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                for (int j = 0; j < copies.Length; j++)
                {
                    var from = sourceMaterials[j];
                    var color = from != null && from.HasProperty(BaseColor) ? from.GetColor(BaseColor) : paperColor;
                    if (source.State != null && source.State.Turned && p != null && p.State.Front.Is(renderer, j)) color = lib.pieceState.pawnTurnedFront;
                    mpb.Clear(); mpb.SetColor(BaseColor, Alpha(color, 0.42f)); mpb.SetColor(MainColor, Alpha(color, 0.42f));
                    // Rengini dokudan alan yüzey (figürün başı, pantolonu) bembeyaz çıkmasın
                    if (from != null && from.HasProperty(BaseMap) && from.GetTexture(BaseMap) is Texture map && map != null)
                    {
                        mpb.SetTexture(BaseMap, map);
                        Vector2 scale = from.GetTextureScale(BaseMap), offset = from.GetTextureOffset(BaseMap);
                        mpb.SetVector(BaseMapST, new Vector4(scale.x, scale.y, offset.x, offset.y));
                    }
                    renderer.SetPropertyBlock(mpb, j);
                }
            }
            return go;
        }

        /// <summary>
        /// Ek5-G6 (sa8.js rArrow; A10): önizlenen hamlenin birimi açık kenardan düşürmesi: düşenin karesinden tahta dışındaki kareye kural
        /// oku, Katar'ın şeridinde. <see cref="SetPreview"/>'den sonra verilir (o önizlemeyi temizler). Stil ya da ekran katmanı yoksa bir şey yapmaz.
        /// </summary>
        public void AddPreviewFall(int x, int y, int dx, int dy)
        {
            if (!ScreenRules || (dx == 0 && dy == 0) || RuleStyleFor(RuleStyles, lastState?.Ev?.Id, "brink") is not RaidRuleStyle r || r.Arrow == null) return;
            intentLayer.AddRule(new RaidIntentLayer.RuleArrow
            {
                Shape = RaidIntentLayer.RuleShape.Arrow, Group = RuleGroupPreview, From = W(x, y), To = W(x + dx, y + dy), Mark = r.Mark, Path = r.Arrow,
            });
        }

        public void ClearPreview()
        {
            ClearMovePath();
            if (intentLayer != null) intentLayer.ClearRules(RuleGroupPreview);
            foreach (var a in previewArrows) a.gameObject.SetActive(false);
            foreach (var a in previewStrokes) if (a != null) a.gameObject.SetActive(false);
            previewStrokesUsed = 0;
            foreach (var g in previewGhosts) if (g != null) Kill(g);
            previewGhosts.Clear();
            foreach (var g in ghosts) if (g != null) g.SetActive(false);
            foreach (var r in previewAreaFills) if (r != null) r.enabled = false;
            foreach (var l in paperLabels) l.gameObject.SetActive(false);
            previewTexts.Clear();
        }

        // ------------------------------------------------------------------ girdi
        void Update()
        {
            // Bu tur sonunda vuracak olay işaretleri titrer (alev almış gaz, çökecek tavan, kapanacak geçit, kaynak, emme, tüp)
            if (hazardPulse.Count > 0)
            {
                var beat = Vector3.one * (1 + 0.05f * Mathf.Sin(Time.unscaledTime * 7));
                foreach (var t in hazardPulse) if (t != null && t.gameObject.activeSelf) t.localScale = beat;
            }
            if (cam == null || hoverFrame == null || Mouse.current == null) return;
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            // Giriş geçişi sürerken kare vurgulanmaz ve tıklanmaz (SonSalter_BaskinGecisi §7)
            bool live = InputEnabled && !Busy && !RaidIntro.Playing;
            PointerTile = live && !overUi ? Pick(cam.ScreenPointToRay(Mouse.current.position.ReadValue())) : null;
            (int x, int y)? h = PointerTile ?? (live ? externalHover : null);
            if (h != hover)
            {
                hover = h;
                hoverFrame.SetActive(h != null && design == null);
                if (h != null) hoverFrame.transform.position = W(h.Value.x, h.Value.y) + Vector3.up * 0.035f;
                HoverChanged?.Invoke(h);
                RefreshDesign();
            }
            if (h != null && !overUi && Mouse.current.leftButton.wasPressedThisFrame) TileClicked?.Invoke(h.Value.x, h.Value.y);
        }

        /// <summary>
        /// Işının ilk çarptığı kare ya da parça. Duvar bloğu yarım kare yüksekliğindedir ve arkasındaki karenin yarısını örter:
        /// vurgusuz bir duvar, arkasındaki vurgulu kareyi (yürüme, hedef) bırakır. Işın zemine değince tarama biter (zeminin altındaki çarpışmalar sayılmaz).
        /// Önde duran birimin kutusu arkasında görünen birimi örtmez (<see cref="SeenUnit"/>).
        /// </summary>
        (int x, int y)? Pick(Ray ray)
        {
            int n = Physics.RaycastNonAlloc(ray, hits, 200f);
            Array.Sort(hits, 0, n, ByDistance);
            if (SeenUnit(ray, n) is RaidPiece seen) return (seen.X, seen.Y);
            (int x, int y)? first = null;
            bool throughWall = false;
            for (int i = 0; i < n; i++)
            {
                var cell = hits[i].collider.GetComponentInParent<RaidCell>();
                // Ek5-G2a: karesinde duran yüksek kural nesnesi (konteyner, asansör, meme) duvar bloğu gibi arkasını bırakır
                bool model = cell != null && cell.Model;
                var piece = cell == null ? hits[i].collider.GetComponentInParent<RaidPiece>() : null;
                if (cell == null && piece == null) continue;
                var t = cell != null ? (cell.X, cell.Y) : (piece.X, piece.Y);
                int k = Key(t.Item1, t.Item2);
                if (first == null) { first = t; throughWall = cell != null && (walls[k] || model) && !pickable.Contains(k); }
                else if (throughWall && pickable.Contains(k)) return t;
                if (cell != null && !walls[k] && !model) break;
            }
            return first;
        }

        readonly List<RaidPiece> pickUnits = new List<RaidPiece>();
        /// <summary>Birimin modelini kaba saran kutu (parçanın tabanına göre): yan ±0,75, yükseklik −0,2…1,8. Dışında kalan parça
        /// <see cref="SeenUnit"/>'te aranmaz; kutusu eski kuralla seçilir.</summary>
        static readonly Vector3 UnitReachCenter = new Vector3(0, 0.8f, 0), UnitReachSize = new Vector3(1.5f, 2f, 1.5f);

        /// <summary>
        /// Birimlerin seçim kutusu modelinden geniştir (boşlukta birime tıklamak kolay olsun). Önde duran birimin kutusu ise arkasında görünen
        /// birimi örtüyordu (22 Aralık 2026, geliştiricinin raporu: önündeki bakım robotu yüzünden H'ye tıklanmıyordu). Işın önce bir birimin
        /// kutusuna çarparsa, zemine ya da başka bir şeye varmadan görünen modeline ilk çarptığı birim seçilir (arkadaki birimin kutusundan
        /// geniş taban diski de); hiçbir birimin modeline çarpmazsa eski kural (ilk kutu) geçer. Uyanma hayaleti (tıklanır, dron kutulu) birim
        /// gibi sayılır: önündeki hayaletin kutusu da arkadaki birimi örtmez, yarı saydam gövdesine tıklayan uyanma karesini seçer. Işın önce
        /// zemine ya da bir nesneye çarparsa hiçbir şey değişmez: kutuların arkadaki boş kareyi örtmesi (Ek4-V198) eskisi gibi.
        /// </summary>
        RaidPiece SeenUnit(Ray ray, int n)
        {
            RaidPiece front = null;
            float hard = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var collider = hits[i].collider;
                var cell = collider.GetComponentInParent<RaidCell>();
                var piece = cell == null ? collider.GetComponentInParent<RaidPiece>() : null;
                if (cell == null && piece == null) continue;
                if (piece == null || !units.ContainsValue(piece) && !wakeGhosts.ContainsValue(piece.gameObject)) { hard = hits[i].distance; break; }
                front ??= piece;
            }
            if (front == null) return null;
            pickUnits.Clear();
            foreach (var piece in units.Values) Reach(piece);
            foreach (var ghost in wakeGhosts.Values) if (ghost != null) Reach(ghost.GetComponent<RaidPiece>());
            void Reach(RaidPiece piece)
            {
                if (piece != null && piece.gameObject.activeInHierarchy
                    && new Bounds(piece.transform.position + UnitReachCenter, UnitReachSize).IntersectRay(ray, out float enter) && enter < hard)
                    pickUnits.Add(piece);
            }
            // Yalnız öndeki birim varsa sonuç eski kuralla aynıdır: model aranmaz
            if (pickUnits.Count < 2) return null;
            RaidPiece seen = null;
            float near = hard;
            foreach (var piece in pickUnits)
                if (piece.RaycastModel(ray, near, out float d)) { near = d; seen = piece; }
            return seen;
        }

        /// <summary>Kare tıklanmış gibi davranır (test ve klavye için).</summary>
        public void Click(int x, int y) => TileClicked?.Invoke(x, y);
        public void Hover(int x, int y) { hover = (x, y); HoverChanged?.Invoke(hover); RefreshDesign(); }

        // ------------------------------------------------------------------ canlandırma
        /// <summary>Birimi kayarak (küçük bir sıçramayla) yeni karesine taşır.</summary>
        public IEnumerator AnimateMove(int unitId, int x, int y)
        {
            if (!units.TryGetValue(unitId, out var p)) yield break;
            int version = buildVersion;
            Busy = true;
            var a = p.transform.position; var b = W(x, y);
            Sfx.Play(Cue.RaidStep, 1, Pan(b));
            float d = Mathf.Max(machineStepSeconds, Vector3.Distance(a, b) * machineStepSeconds);
            for (float t = 0; t < 1; t += Time.deltaTime / d)
            {
                if (version != buildVersion || p == null) yield break;
                p.transform.position = Vector3.Lerp(a, b, Ease(t)) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.35f;
                yield return null;
            }
            if (version != buildVersion || p == null) yield break;
            p.transform.position = b; p.X = x; p.Y = y;
            Busy = false;
        }

        /// <summary>
        /// Kaçışta çıkışa yürüyen uzman tahtayı terk eder (yürüyüşten sonra; Sync onu kaldırır); yazısı TAHLİYE.
        /// </summary>
        public IEnumerator AnimateLeave(int unitId)
        {
            // Taşıyanıyla çıkan gövde onunla kalktı (parçası gizli)
            FollowCarriedBodies();
            if (!units.TryGetValue(unitId, out var p) || p == null || !p.gameObject.activeSelf) yield break;
            Busy = true;
            yield return Leave(p, p.X, p.Y);
            Busy = false;
        }

        static readonly CultureInfo TurkishCase = new CultureInfo("tr-TR");
        /// <summary>Binanın etiketteki adı: inceleme kartındaki adı, büyük harfle (SİVİL SUNUCU; Türkçede i → İ).</summary>
        static string BuildingTag(string k) => Loc.T(Baskin.ObjNames[k]).ToUpper(Loc.IsSource ? TurkishCase : CultureInfo.InvariantCulture);

        /// <summary>
        /// Bir eylemin ya da düşman turunun efektlerini sırayla oynatır. Görsel, çağrıdan önceki durumdadır; sonra Sync gerekir.
        /// <paramref name="indexBase"/>: liste tam efekt listesinin bir parçasıysa (makine evresi pusuda bölünür; aşama 7) parçanın ilk
        /// efektinin tam listedeki sırası; <paramref name="total"/>: tam listenin uzunluğu (verilmezse, −1, parçanın sonu:
        /// indexBase + fx.Count). <see cref="EffectPlaying"/> sırayı ve uzunluğu tam listeye göre bildirir.
        /// </summary>
        public IEnumerator Animate(Baskin.BState after, List<Baskin.Fx> fx, bool enemyTurn, int indexBase = 0, int total = -1)
        {
            int version = buildVersion;
            Busy = true; machinesPlaying = enemyTurn;
            // Duvar hasarı (SonSalter_DuvarHasari §3): vuruşu gelmemiş duvar gösterdiği hâlde kalır; vuruş oynayınca ilerler
            holdHits = true;
            for (int k = 0; k < 64; k++) heldHits[k] = tileSkins[k] != null ? tileSkins[k].AppliedState : 0;
            hoverFrame.SetActive(false);
            ClearPreview();
            selectionFrame.gameObject.SetActive(false);
            dNoHover = dNoSel = true; RefreshDesign();
            // Ek5-G6: tahminin kural hasarı kutuları evre oynarken söner (olay adımının darbesi kendi kutusunu açar)
            foreach (var l in ruleDamageLabels) if (l != null) l.SetVisible(false);
            // Makine evresinde ekip oynamamış görünür (Ek 5 · Ek5-C3; tasarımın R04'ü: turunu bitiren piyonlar yine yeşil). "Oynadı" yalnız
            // oyuncunun evresinde, Core'un Acted'ından (Marks.Spent)
            if (enemyTurn) foreach (var pair in units)
                if (after.Units.Any(u => u.Id == pair.Key && u.Side == 'p')) pair.Value.SetSpent(false);
            int popups = 0;
            int fxIndex = 0;
            int finishAfter = 0;
            (int, int)? ramAt = null;
            // Makinelerin son sırası; ondan sonra bekleyen makine kalmaz (niyeti silinmiş olana Core efekt yazmaz)
            int lastTurn = enemyTurn ? fx.FindLastIndex(f => f.K == "attack" || f.K == "flooded") : -1;
            // Ek5-G6: olay adımı makinelerin son sırasından sonra, olayın "ev" efektiyle başlar (Core EventEnd); darbesi kuralındır
            int fxAt = -1;
            bool eventStep = false;
            foreach (var f in fx)
            {
                fxAt++;
                if (enemyTurn && fxAt > lastTurn && (f.K == "ev" || CraneBlow(fx, fxAt))) eventStep = true;
                if (version != buildVersion) yield break;
                if (enemyTurn && finishAfter == 0 && fxIndex > lastTurn) EndMachineTurns();
                // Çapanın halatı kendi çekişinden sonra gelen adımlarda takılı kalmaz
                if (enemyTurn && (eventStep || f.K is "flooded" or "turret-hit" or "winch-pull" or "decoy-step" or "scrap" or "spawn" or "wave")) DropRope();
                if(enemyTurn&&(f.K=="attack"||f.K=="flooded")&&fxIndex>0&&MachineDelay>0)yield return new WaitForSecondsRealtime(MachineDelay);
                EffectPlaying?.Invoke(f, indexBase + fxIndex++, total >= 0 ? total : indexBase + fx.Count);
                // Ek 5 (B5 devri, Ek5-D1b): tahtadan kalkan birimin etiketi düşüş başlarken kalkar; evrenin sonundaki Sync'i beklemez
                if (RaidLabelFocus.LeavesBoard(f)) DropUnitLabels(f.Unit);
                ShowBlow(after, fx, f);
                switch (f.K)
                {
                    case "attack":
                        DropRope();
                        if (units.TryGetValue(f.Unit, out var atk))
                        {
                            var u = after.Units.FirstOrDefault(z => z.Id == f.Unit);
                            // Uzaktan vuranlar (dron, havan, kilitleyici, kalkan dronu) atış; ötekiler hamle
                            bool drone = u != null && Baskin.UnitTypes.TryGetValue(u.Type, out var ut) && ut.Ranged;
                            if (enemyTurn)
                            {
                                ShowExecuting(f.Unit, f.X, f.Y);
                                float aim = AimSeconds(u?.Type);
                                if (!(shownIntents.TryGetValue(f.Unit, out var helps) && helps.Kind == "shield")) Prepare(atk, u?.Type, f.X, f.Y, false, aim);
                                yield return new WaitForSeconds(aim);
                                if (version != buildVersion) yield break;
                                HideIntent(f.Unit, true);
                            }
                            lastAttacker = atk; lastAttackerOurs = false;
                            Sfx.Play(drone ? Cue.RaidDroneShot : Cue.RaidMelee, 1, Pan(atk.transform.position));
                            bool hits = Lands(fx, fxIndex, f, enemyTurn && shownIntents.TryGetValue(f.Unit, out var plan) ? plan.Kind : null, out bool friendly);
                            if (u?.Type == "alev") yield return Flame(atk, f.X, f.Y, hits);
                            // Tampon hedefe koşar: darbe koşunun sonunda iner ("ram-step" dalı)
                            else if (fxIndex < fx.Count && fx[fxIndex].K == "ram-step" && fx[fxIndex].Unit == f.Unit) ramAt = (f.X, f.Y);
                            else yield return drone ? Shot(atk, f.X, f.Y, u.Type, false, hits, friendly) : KitStrike(atk, f, u, hits);
                            if (version != buildVersion) yield break;
                            // Koşan tamponun oku koşu bitince geri gelir ("ram-step" dalı)
                            if (enemyTurn && ramAt == null) HideIntent(f.Unit, false);
                            // Ek 4 · E5 B5: ekran katmanındaki niyetin ışını ve sıra kutusu darbe oynadıkça durur (tasarımın R04'ü: ışın ve −1
                            // birlikte; Ek5-D7a: plakanın ve buzun karşıladığı darbede de)
                            if (enemyTurn && intentOverlay.ContainsKey(f.Unit) && fxIndex < fx.Count && IsBlow(fx[fxIndex])) finishAfter = f.Unit;
                            else if (enemyTurn) FinishExecuting(f.Unit);
                        }
                        break;
                    case "dmg":
                    {
                        RaidPiece p = f.Unit > 0 && units.TryGetValue(f.Unit, out var up) ? up : objects.TryGetValue(Key(f.X, f.Y), out var op) ? op : null;
                        p?.Flash(lib.threat);
                        // Telsiz istasyonu (22 Aralık 2026): canın satırı değişirse direğin kopan bölümü düşer; darbe düşüş bitene kadar sürer.
                        // Düşüş PROMPT'un süresidir (0,35 s), yalnız hızlı makine evresinde kısalır; Wait tahtanın hız ayarıyla çarptığından
                        // bekleme o çarpana bölünür
                        float blow = enemyTurn ? BlowSeconds : 0.35f;
                        if (f.Unit <= 0 && p != null && p.TryGetComponent(out RaidStationLook hitStation))
                        {
                            float fast = FastMachines ? 1 / 3.125f : 1;
                            hitStation.Hit(hitStation.Hp - f.N, fast);
                            if (hitStation.Falling) blow = Mathf.Max(blow, hitStation.Seconds * fast / TimeScale);
                        }
                        Sfx.Play(f.Unit > 0 ? Cue.RaidHit : Cue.RaidHitObject, 1, Pan(W(f.X, f.Y)));
                        // Ek5-G6: olay adımının darbesi (makinelerin son sırasından sonra, tahminde kural hasarı alacak birime) şeridin renginde
                        (RaidRulePlacement.Place place, int x, int y) told = default;
                        var ruleBlow = eventStep && f.Unit > 0 && ruleDamageForecast.Remove(f.Unit, out told) ? EventRule(after?.Ev?.Id) : null;
                        StartCoroutine(SteelLabels ? DamageBox(f, ruleBlow, ruleBlow?.Damage != null ? RuleBlowPlace(after, fx, fxAt, ruleBlow, told) : default) : Popup(W(f.X, f.Y), Loc.F("−{0}", f.N), lib.threat, popups++ * 0.04f));
                        yield return Wait(blow);
                        break;
                    }
                    case "armor":
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("ZIRH"), graphiteColor, 0));
                        Sfx.Play(Cue.RaidArmor, 1, Pan(W(f.X, f.Y)));
                        break;
                    case "shield":
                        // Kalkan dronu yanındaki makineye zırh verdi
                        if (units.TryGetValue(f.Unit, out var shielded)) shielded.Flash(verifiedColor);
                        if (Fx && lastAttacker != null) Efx.Shield(MuzzleOf(lastAttacker), W(f.X, f.Y), Side(lastAttackerOurs));
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("ZIRHLANDI"), lib.threat, popups++ * 0.04f));
                        Sfx.Play(Cue.RaidArmor, 1, Pan(W(f.X, f.Y)));
                        yield return Wait(0.3f);
                        break;
                    case "lock":
                        if (units.TryGetValue(f.Unit, out var locked)) locked.Flash(lib.threat);
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("KİLİTLENDİ"), lib.threat, popups++ * 0.04f));
                        Sfx.Play(Cue.RaidHit, 1, Pan(W(f.X, f.Y)));
                        yield return Wait(0.35f);
                        break;
                    case "blast":
                        Sfx.Play(Cue.RaidExplosion, 1, Pan(W(f.X, f.Y)));
                        blownUp = true;
                        if (Fx) { Efx.BlastCross(W(f.X, f.Y), Five(f.X, f.Y)); Shake(7, 0.34f); }
                        if (units.TryGetValue(f.Unit, out var bomb) && bomb != null) { blown.Add(f.Unit); DropUnitLabels(f.Unit, true); StartCoroutine(HideSoon(bomb, 0.1f)); }
                        yield return Wait(0.2f);
                        break;
                    case "plate":
                        // Uzmanın zırh plakası darbeyi karşıladı ve kırıldı
                        if (units.TryGetValue(f.Unit, out var plated)) plated.Flash(graphiteColor);
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("PLAKA KIRILDI"), graphiteColor, popups++ * 0.04f, blow: true));
                        Sfx.Play(Cue.RaidArmor, 1, Pan(W(f.X, f.Y)));
                        yield return Wait(enemyTurn ? BlowSeconds : 0.25f);
                        break;
                    case "heal":
                        if (objects.TryGetValue(Key(f.X, f.Y), out var hp)) hp.Flash(lib.good);
                        Sfx.Play(Cue.RaidRepair, 1, Pan(W(f.X, f.Y)));
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("+1"), lib.good, 0));
                        yield return Wait(0.6f);
                        break;
                    case "evac":
                        // Kaçış: uzman çıkıştan tahtayı terk eder (itilen ya da kaçış başlarken çıkışta duran)
                        // Taşıyanıyla çıkan gövde onunla kalkar (kendi çıkışı oynamaz)
                        FollowCarriedBodies();
                        if (units.TryGetValue(f.Unit, out var leaving) && leaving != null && leaving.gameObject.activeSelf) yield return Leave(leaving, f.X, f.Y);
                        break;
                    case "loot":
                        if (objects.TryGetValue(Key(f.X, f.Y), out var cargo)) cargo.Flash(lib.good);
                        Sfx.Play(Cue.RaidRepair, 1, Pan(W(f.X, f.Y)));
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("İKMAL ALINDI"), lib.good, 0));
                        yield return Wait(0.45f);
                        break;
                    case "push":
                    case "pull":
                        if (units.TryGetValue(f.Unit, out var pu))
                        {
                            // Zincirli itme (yağda kayma, süzgeç, tüp): birimin sonraki itmesinin başladığı kare bu adımın sonu;
                            // sonraki itme yoksa son durumdaki yeri. Adım adım kayar.
                            var chained = fx.Skip(fxIndex).FirstOrDefault(n => n.K == "push" && n.Unit == f.Unit);
                            // Pusular tek tek oynar: sonraki pusunun aynı makineye dokunduğu kare bu itmenin sonudur ("pull"un karesi yok)
                            var u = after.Units.FirstOrDefault(z => z.Id == f.Unit);
                            // Yürüyüşten önce itilen makine: son durumdaki yeri yürüdüğü kare, itmenin sonu değil
                            bool beforeWalk = enemyTurn && f.K == "push" && u != null && u.Side == 'e' && !fx.Any(n => n.K == "ambush-hit");
                            if (chained == null && !beforeWalk && total > indexBase + fx.Count)
                                chained = after.FxList.Skip(indexBase + fx.Count).FirstOrDefault(n => n.Unit == f.Unit && n.K is "ambush-hit" or "push" or "fall" or "ice" or "plate" or "dmg" or "die");
                            if (chained != null || u != null)
                            {
                                var end = beforeWalk ? PushEnd(after, f, fxIndex < fx.Count ? fx[fxIndex] : null) : u != null ? (u.X, u.Y) : (f.X, f.Y);
                                var to = chained != null ? W(chained.X, chained.Y) : W(end.Item1, end.Item2);
                                Sfx.Play(Cue.RaidPush, chained != null ? 0.7f : 1, Pan(to));
                                // Kancayla çekilen kare kare izlenir (halat onunla kısalır)
                                yield return Slide(pu, to, f.K == "pull" ? Mathf.Max(0.25f, Shots.reelPerTile * Tiles(pu.transform.position, to)) : 0.18f);
                            }
                        }
                        break;
                    case "ev":
                        // Bölge olayı (Obj: alt tür). Aşama 12: Yalpa'nın yatışı ardından gelen kaymaları birlikte oynatır (liste ve sıra)
                        yield return EventFx(after, f, popups++ * 0.04f, fx, fxIndex);
                        break;
                    // ---------- Tesis aşama 12 (Katar ve Yalpa; örnek tahtada bu efektler hiç gelmez) ----------
                    case "fall":
                        if (units.TryGetValue(f.Unit, out var faller) && faller != null && faller.gameObject.activeSelf)
                        {
                            var fu = after.Units.FirstOrDefault(z => z.Id == f.Unit);
                            yield return FallOffEdge(faller, f, fu != null && Baskin.IsSpecialist(fu), popups++ * 0.04f);
                            if (version != buildVersion) yield break;
                        }
                        break;
                    case "slide":
                        // Yatışın kayması toplu oynar (EventFx "yalpa"); tek başına gelen (olmamalı) kendi karesinden kayar
                        if (!playedSlides.Remove(f)) yield return SlideFx(f, 0.2f);
                        break;
                    case "clouded":
                        // Söndürme bulutuna kesilen niyet ("smoked"un beyaz eşi)
                        Sfx.Play(Cue.RaidSmoked, 1, Pan(W(f.X, f.Y)));
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("BULUTA KESİLDİ"), graphiteColor, popups++ * 0.04f, EventInk(after, lib.hazardCloudEdge)));
                        yield return Wait(0.35f);
                        break;
                    case "brittle":
                        // §B.9 soğuk koridor: darbe 1 fazla
                        var coldInk = EventInk(after, lib.hazardCold);
                        if (units.TryGetValue(f.Unit, out var brittle)) brittle.Flash(coldInk);
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("SOĞUK +1"), graphiteColor, popups++ * 0.04f, coldInk, true));
                        Sfx.Play(Cue.EvIce, 0.7f, Pan(W(f.X, f.Y)));
                        yield return Wait(enemyTurn ? 0.2f : 0.15f);
                        break;
                    case "ice":
                        // Buz kabuğu darbeyi karşıladı ("plate"in kriyo eşi)
                        if (units.TryGetValue(f.Unit, out var iced)) iced.Flash(lib.hazardFreeze);
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("BUZ KIRILDI"), graphiteColor, popups++ * 0.04f, lib.hazardFreeze, true));
                        Sfx.Play(Cue.RaidArmor, 1, Pan(W(f.X, f.Y)));
                        yield return Wait(enemyTurn ? BlowSeconds : 0.25f);
                        break;
                    case "hook":
                        // Halat köprünün AnimateUse'undan (kancalı dönek makine evresinde: kendi atışından)
                        if (!RopeShown) yield return Burst(W(f.X, f.Y), lib.ink, 0.4f, 0.2f);
                        break;
                    case "emp":
                        Sfx.Play(Cue.RaidEmpBlast, 1, Pan(W(f.X, f.Y)));
                        EmpAt(f.X, f.Y);
                        yield return Wait(0.25f);
                        break;
                    case "die":
                        if (units.TryGetValue(f.Unit, out var dp))
                        {
                            var du = after.Units.FirstOrDefault(z => z.Id == f.Unit);
                            // Düşen tutsak makine gibi kalkar (aşama 9; örnek tahtada IsSpecialist = Side 'p')
                            bool specialist = du != null && Baskin.IsSpecialist(du);
                            Sfx.Play(specialist ? Cue.RaidUnitDown : Cue.RaidRobotDown, 1, Pan(dp.transform.position));
                            if (specialist) yield return Fall(dp);
                            // Sızmacı insandır: düşer ve tahtadan kalkar, makine gibi patlamaz
                            else if (du != null && Baskin.IsTurncoat(du)) { yield return Fall(dp); if (version == buildVersion && dp != null) dp.gameObject.SetActive(false); }
                            else yield return Shatter(dp, f.Unit);
                            if (version != buildVersion) yield break;
                            if (CutIntent(f.Unit)) CancelOrder(f.Unit);
                        }
                        break;
                    case "break":
                    {
                        Sfx.Play(f.Obj == Baskin.StationKind ? Cue.RaidCivilianBreak : f.Obj == "cool" ? Cue.RaidExplosion : Baskin.IsTarget(f.Obj) ? Cue.RaidCoreBreak : Cue.RaidBreak, 1, Pan(W(f.X, f.Y)));
                        // Yazının gecikmesi enkaza da geçer: enkaz yazıyla birlikte söner
                        float wreckDelay = 0;
                        if (f.Obj == Baskin.StationKind) StartCoroutine(Popup(W(f.X, f.Y) + Vector3.up * 0.25f, Loc.T("İSTASYON YIKILDI"), lib.threat, wreckDelay = popups++ * 0.04f));
                        if (f.Obj == "cool") blownUp = true;
                        if (Fx && f.Obj == "cool") { Efx.BlastCross(W(f.X, f.Y), Five(f.X, f.Y)); Shake(7, 0.34f); }
                        else if (Fx && Baskin.IsTarget(f.Obj)) { Efx.BlastOne(W(f.X, f.Y), 1.25f, pieces: 14); Shake(4, 0.24f); }
                        if (objects.TryGetValue(Key(f.X, f.Y), out var bp))
                            yield return bp.TryGetComponent(out RaidStationLook fallen) ? Wreck(bp, fallen, wreckDelay) : Collapse(bp);
                        break;
                    }
                    case "dynamite":
                        Sfx.Play(Cue.RaidDynamite, 1, Pan(W(f.X, f.Y)));
                        blownUp = true;
                        if (Fx) { Efx.BlastOne(W(f.X, f.Y), 1.1f); Shake(4, 0.24f); }
                        yield return Wait(0.15f);
                        break;
                    // 21 Aralık 2026 (Baskin.WallHits.cs): itilen makinenin vuruşu düz duvarı çatlatır; can çubuğu yok. Duvar hasarı (23 Aralık 2026,
                    // SonSalter_DuvarHasari §3): model vuruş anında hasarlıya döner (komşunun köprüsü kalkar), duvar darbe yönünde itilip yerine
                    // oturur, yıkılmanın yarısı kadar toz ve parça çıkar. Hasarlı modeli olmayan kitte (varsayılan) modelde kırık çizgiler
                    case "wall-crack":
                    {
                        int ck = Key(f.X, f.Y);
                        Sfx.Play(Cue.EvCeilingCrack, 1, Pan(W(f.X, f.Y)));
                        if (tileObjects[ck] != null && walls[ck])
                        {
                            heldHits[ck] = Mathf.Max(1, f.N);
                            SkinAround(after, ck);
                            if (!DamagedModelAt(after, ck)) ShowCrack(after, ck);
                            StartCoroutine(Nudge(ck, f.Dx, f.Dy));
                            StartCoroutine(WallDust(ck, CrackDust, CrackDustPeak / (FastMachines ? 3.125f : 1), FastMachines));
                        }
                        StartCoroutine(Popup(W(f.X, f.Y) + Vector3.up * 0.25f, Loc.T("ÇATLADI"), graphiteColor, popups++ * 0.04f));
                        yield return Wait(0.2f);
                        break;
                    }
                    // İkinci vuruş yıkar: gedik gibi çöker; çatlak çizgileri blokla birlikte batar. Duvar hasarı (SonSalter_DuvarHasari §3): bugünkü
                    // çöküş aynen, üstüne toz ve parça bulutu; model tozun en yoğun karesinde türün yıkığına döner (yıkığı olmayan kitte ve rafta
                    // moloz Sync'te)
                    case "wall-break":
                    case "breach":
                    {
                        int bk = Key(f.X, f.Y);
                        if (f.K == "wall-break") Sfx.Play(Cue.RaidBreak, 1, Pan(W(f.X, f.Y)));
                        if (tileObjects[bk] != null)
                        {
                            // Çöken blok köprüsüz; komşuların ona uzanan köprüsü kalkar (karo durumda zaten zemin)
                            if (tileSkins[bk] != null) tileSkins[bk].HideBridges();
                            SkinAround(after, bk, false);
                            StartCoroutine(WallDust(bk, 1f, stepTime * SinkSeconds * DustPeak, false));
                            yield return SinkWall(tileObjects[bk], DustPeak, () => SwapToBroken(after, bk));
                        }
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("YIKILDI"), graphiteColor, 0));
                        break;
                    }
                    case "debris":
                        yield return Wait(0.1f);
                        break;
                    case "smoke":
                        Sfx.Play(Cue.RaidSmoke, 1, Pan(W(f.X, f.Y)));
                        if (Fx) { fxKit.ClearFog(PreviewFog + Key(f.X, f.Y)); Efx.Fog(W(f.X, f.Y), Key(f.X, f.Y), true); }
                        yield return Wait(0.3f);
                        break;
                    // §B.9 su basmış bölme: sudaki makinenin niyeti söner
                    case "flooded":
                        // Sırası gelen sudaki makinenin bayrağı söner (saldırı yok)
                        if (enemyTurn) { SetIntentPresentation(f.Unit, "cancel"); BeginMachineTurn(f.Unit); }
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("SUDA SÖNDÜ"), lib != null ? EventInk(after, lib.hazardFlood) : graphiteColor, popups++ * 0.04f));
                        yield return Wait(0.3f);
                        if (version != buildVersion) yield break;
                        if (enemyTurn) EndMachineTurn(f.Unit);
                        break;
                    case "smoked":
                        Sfx.Play(Cue.RaidSmoked, 1, Pan(W(f.X, f.Y)));
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("SİSE KESİLDİ"), graphiteColor, popups++ * 0.04f));
                        yield return Wait(0.35f);
                        break;
                    // ---------- Tesis hamleleri (aşama 7; örnek tahtada bu efektler hiç gelmez) ----------
                    case "ambush":
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("PUSU"), lib.good, popups++ * 0.04f));
                        Sfx.Play(Cue.RaidStep, 0.6f, Pan(W(f.X, f.Y)));
                        yield return Wait(0.2f);
                        break;
                    case "ambush-hit":
                        // Pusu makinenin yeni karesinde tetiklenir (köprü makine yürüyüşünden ve kitin canlandırmasından, AnimateUse, sonra oynatır);
                        // kitin hasarı, itmesi ve çekişi ardından gelir
                        if (units.TryGetValue(f.Unit, out var ambushed)) ambushed.Flash(lib.threat);
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("PUSU"), lib.good, popups++ * 0.04f));
                        yield return Wait(0.15f);
                        break;
                    case "thrust":
                        // Mars finali: İtki dronu hattındaki ilk birimi iter (X/Y dron, Dx/Dy hedefe fark); itme ve geri tepme ardından push dalında
                        if (units.TryGetValue(f.Unit, out var thruster) && thruster != null) thruster.Flash(lib.threat, 0.4f);
                        // Hava huzmesi atışta çizildi (Shot "itki"); kayma beklemeden başlar
                        StartCoroutine(Popup(W(f.X + f.Dx, f.Y + f.Dy), Loc.T("İTKİ"), lib.threat, popups++ * 0.04f));
                        Sfx.Play(Cue.RaidPush, 1, Pan(W(f.X + f.Dx, f.Y + f.Dy)));
                        break;
                    case "rush":
                        // Koşucu durduğu kareye (X + Dx, Y + Dy) koşar; itme ardından bugünkü push dalında
                        if (units.TryGetValue(f.Unit, out var runner))
                        {
                            Sfx.Play(Cue.RaidStep, 1, Pan(W(f.X + f.Dx, f.Y + f.Dy)));
                            yield return Slide(runner, W(f.X + f.Dx, f.Y + f.Dy), 0.08f * Mathf.Max(1, Mathf.Abs(f.Dx) + Mathf.Abs(f.Dy)));
                            if (version != buildVersion) yield break;
                            if (runner != null) { runner.X = f.X + f.Dx; runner.Y = f.Y + f.Dy; }
                        }
                        break;
                    case "carry":
                        yield return PickBody(f, popups++ * 0.04f);
                        break;
                    case "carry-drop":
                        yield return DropBody(f, popups++ * 0.04f);
                        break;
                    case "throw":
                        yield return Throw(f, popups++ * 0.04f);
                        break;
                    case "hold":
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("TUTUYOR"), graphiteColor, popups++ * 0.04f));
                        Sfx.Play(Cue.RaidRepair, 0.6f, Pan(W(f.X, f.Y)));
                        yield return Wait(0.3f);
                        break;
                    case "open":
                    {
                        int ok = Key(f.X, f.Y);
                        // Ağır kepenk kalkar: gedik dalının aynısı (blok çöker; Sync karoyu zemine çevirir)
                        Sfx.Play(Cue.RaidBreak, 1, Pan(W(f.X, f.Y)));
                        if (tileObjects[ok] != null && walls[ok])
                        {
                            if (tileSkins[ok] != null) tileSkins[ok].HideBridges();
                            SkinAround(after, ok, false);
                            yield return SinkWall(tileObjects[ok]);
                        }
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("KEPENK KALKTI"), graphiteColor, popups++ * 0.04f));
                        break;
                    }
                    case "vent":
                        yield return Vent(f);
                        break;
                    case "cargo-pick":
                        yield return CargoPicked(f.X, f.Y);
                        break;
                    case "cargo-drop":
                        // Taşıyıcı düştü: yük düştüğü karede belirir (makine evresinde Sync yok; evre sonunda Marks.Cargo aynı yeri çizer)
                        HideCarried();
                        ShowCargo(Key(f.X, f.Y));
                        Sfx.Play(Cue.RaidHitObject, 1, Pan(W(f.X, f.Y)));
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("YÜK DÜŞTÜ"), lib.threat, popups++ * 0.04f));
                        yield return Wait(enemyTurn ? 0.45f : 0.3f);
                        break;
                    // ---------- Tesis ekipmanı ve birimleri (aşama 9; örnek tahtada bu efektler hiç gelmez) ----------
                    case "build":
                    case "gadget":
                    case "turret-hit":
                    case "ram-step":
                    case "decoy-step":
                    case "winch-pull":
                    case "scrap":
                    case "device-break":
                    case "capture":
                    case "release":
                    case "command":
                    case "plate-give":
                    case "bark":
                    case "fetch":
                    case "dog-down":
                    case "charge":
                        yield return GearFx(after, f, fx, fxIndex, enemyTurn, popups++ * 0.04f);
                        if (f.K == "ram-step" && version == buildVersion && ramAt is (int ramX, int ramY) && !(fxIndex < fx.Count && fx[fxIndex].Unit == f.Unit && fx[fxIndex].K is "ram-step" or "dmg" or "plate"))
                        {
                            ramAt = null;
                            if (enemyTurn) HideIntent(f.Unit, false);
                            if (Math.Abs(ramX - f.X - f.Dx) + Math.Abs(ramY - f.Y - f.Dy) == 1 && units.TryGetValue(f.Unit, out var ram) && ram != null)
                            {
                                Struck(ram, ramX, ramY);
                                if (Fx) Efx.Hit(Contact(ram, ramX, ramY), Toward(ram, ramX, ramY), RaidFxKit.Palette.Fire);
                            }
                        }
                        break;
                    // ---------- Önlem defteri (aşama 10; eski ve önlemsiz tahtada bu efektler hiç gelmez). Yeni ses yok ----------
                    case "bolted":
                        // Cıvatalı makine itmeye ya da çekişe direndi: yerinde kısa sarsıntı (itmenin hareketsiz hâli), kırmızı etiket
                        if (units.TryGetValue(f.Unit, out var held) && held != null)
                        {
                            held.Flash(lib.threat);
                            Sfx.Play(Cue.RaidArmor, 1, Pan(held.transform.position));
                            StartCoroutine(Popup(W(f.X, f.Y), Loc.T("CIVATALI"), lib.threat, popups++ * 0.04f));
                            yield return Jolt(held.transform, 0.18f);
                        }
                        break;
                    case "unbolt":
                        if (units.TryGetValue(f.Unit, out var loose) && loose != null) loose.Flash(lib.good);
                        Sfx.Play(Cue.RaidRepair, 1, Pan(W(f.X, f.Y)));
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("CIVATA SÖKÜLDÜ"), lib.good, popups++ * 0.04f));
                        yield return Wait(0.25f);
                        break;
                    case "dwall":
                        // Çift cidar yıkıldı (gedik dalı ardından gelir): kısa not
                        StartCoroutine(Popup(W(f.X, f.Y) + Vector3.up * 0.25f, Loc.T("ÇİFT CİDAR"), lib.threat, popups++ * 0.04f));
                        yield return Wait(0.12f);
                        break;
                    case "cut":
                        // Kesici kol: makinenin vuruşu engele fazladan hasar verir
                        if (objects.TryGetValue(Key(f.X, f.Y), out var cutPiece) && cutPiece != null) cutPiece.Flash(lib.threat);
                        StartCoroutine(Popup(W(f.X, f.Y) + Vector3.up * 0.25f, Loc.F("KESİCİ KOL +{0}", f.N), lib.threat, popups++ * 0.04f, blow: true));
                        yield return Wait(0.2f);
                        break;
                    case "jam":
                        // Parazit: kurulan aygıt kısa çalışır (N: tur)
                        StartCoroutine(Popup(W(f.X, f.Y) + Vector3.up * 0.25f, Loc.F("PARAZİT · {0} TUR", f.N), lib.threat, popups++ * 0.04f));
                        yield return Wait(0.2f);
                        break;
                    case "wave":
                        // Tesis aşama 11: savunmanın dalgası batı girişinden geldi (N dalga); makinelerin kendi "spawn"ları ayrıca oynar
                        StartCoroutine(Popup(W(f.X, f.Y) + Vector3.up * 0.25f, Loc.F("DALGA {0}", f.N), lib.threat, popups++ * 0.04f));
                        break;
                    case "spawn":
                        // Yeni robot: uyandığı makine evresinden sonraki tur boyunca üstünde UYANDI (S6b). Uyanan robot
                        // aynı adımda planlanıp yürüyebildiği için kareyle değil kimlikle bulunur: uyanmalar kimlik sırasıyla gelir. Önceki
                        // evrelerde düşmüş makinenin de parçası yoktur; bu evrede efekti olmayan ölü o yüzden atlanır.
                        var born = after.Units.Where(n => n.Side == 'e' && !units.ContainsKey(n.Id) && !woke.ContainsKey(n.Id) && (!n.Dead || after.FxList.Any(x => x.K != "wave" && x.Unit == n.Id))).OrderBy(n => n.Id).FirstOrDefault();
                        if (born != null)
                        {
                            woke[born.Id] = after.Turn;
                            // Aynı evrede pusuya giren yeni makine ("wave"in Unit'i kimlik değil adet): parçası Sync'i beklemez, vuruş boş kareye oynamasın
                            if (after.FxList.Any(n => n.K is not ("spawn" or "wave") && n.Unit == born.Id))
                            {
                                var fresh = NewUnitPiece(born);
                                fresh.X = f.X; fresh.Y = f.Y; fresh.transform.position = W(f.X, f.Y);
                                units[born.Id] = fresh;
                            }
                        }
                        Sfx.Play(Cue.RaidSpawn, 1, Pan(W(f.X, f.Y)));
                        StartCoroutine(Burst(W(f.X, f.Y), lib.threat, 1.0f, 0.3f));
                        yield return Wait(0.2f);
                        break;
                }
                if (version != buildVersion) yield break;
                // Hamlenin darbesi bitti: ışın ve sıra kutusu söner (plakadan sonra hasar da gelecekse onu bekler)
                if (finishAfter != 0 && IsBlow(f) && (f.K == "dmg" || fxIndex == fx.Count || !IsBlow(fx[fxIndex]))) { FinishExecuting(finishAfter); finishAfter = 0; }
            }
            // Kancanın halatını oyuncunun hamlesinde AnimateUseEnd toplar
            if (enemyTurn) { EndMachineTurns(); DropRope(); }
            yield return Wait(0.15f);
            if (version != buildVersion) yield break;
            activeIntentHighlight.gameObject.SetActive(false);
            Busy = false;
        }

        /// <summary>
        /// Tesis ekipmanının ve birimlerinin efektleri (aşama 9; belge §5, tasarım §6): engel kurulur (yükselir), aygıt iner ve yönüne
        /// döner, taret atışı ve vinç halatı kısa çizgi, yem adımı ve çekiş bir kare kayar, süresi biten ya da kırılan aygıt çöker,
        /// ele geçirilen makine ekip yönüne döner (bırakılınca geri), tutsağın komutu atış ya da hamle, havlama halkası,
        /// düşen köpek kayarak çekilir. Yeni ses yok (var olan Cue'lar). Kalıcı sonuç (hurda, etiket, yön) sonraki Sync'te.
        /// </summary>
        IEnumerator GearFx(Baskin.BState after, Baskin.Fx f, List<Baskin.Fx> fx, int fxIndex, bool enemyTurn, float delay)
        {
            int version = buildVersion;
            var at = W(f.X, f.Y);
            switch (f.K)
            {
                case "build":
                {
                    // Engel karede yükselir (durumda zaten var; Sync aynı parçayı korur)
                    int k = Key(f.X, f.Y);
                    if (objects.TryGetValue(k, out var old) && old != null && old.Kind != f.Obj) { Kill(old.gameObject); objects.Remove(k); }
                    if (!objects.TryGetValue(k, out var piece) || piece == null)
                    {
                        piece = NewObjectPiece(f.Obj, f.X, f.Y, false);
                        piece.Kind = f.Obj; piece.X = f.X; piece.Y = f.Y; piece.name = $"{f.Obj} {f.X},{f.Y}";
                        piece.SetWorldLabelsVisible(false);
                        objects[k] = piece;
                    }
                    Sfx.Play(Cue.RaidRepair, 1, Pan(at));
                    StartCoroutine(Popup(at, f.Obj == "kalas" ? Loc.T("KALAS") : Loc.T("TEL"), lib.good, delay));
                    yield return Grow(piece.Body, 0.25f);
                    break;
                }
                case "charge":
                {
                    // Lokum: uzmanın önünde kısa parlama; duvarın yıkılışı ardından gelen gedik dalında
                    var actor = units.TryGetValue(f.Unit, out var ap) && ap != null ? ap.transform.position : at;
                    Sfx.Play(Cue.RaidDynamite, 1, Pan(at));
                    if (ap != null) yield return Toss(ap, "dinamit", f.X, f.Y);
                    else yield return Toss(actor, "dinamit", f.X, f.Y);
                    if (version != buildVersion) yield break;
                    StartCoroutine(Burst(Vector3.Lerp(actor, at, 0.6f) + Vector3.up * 0.3f, lib.good, 0.8f, 0.2f));
                    yield return Wait(0.12f);
                    break;
                }
                case "gadget":
                {
                    // Aygıt +0,6 yukarıdan iner ve Dir'e döner (parça durumdan kurulur; Sync aynısını korur)
                    var u = after.Units.FirstOrDefault(z => z.Id == f.Unit);
                    if (u == null) break;
                    if (!units.TryGetValue(u.Id, out var p) || p == null) { p = NewUnitPiece(u); units[u.Id] = p; }
                    p.X = u.X; p.Y = u.Y;
                    p.gameObject.SetActive(true);
                    int dir = Array.FindIndex(Baskin.Dirs, d => d[0] == f.Dx && d[1] == f.Dy);
                    var to = Quaternion.Euler(0, GadgetYaw(dir < 0 ? 0 : dir), 0);
                    var from = to * Quaternion.Euler(0, 90, 0);
                    Sfx.Play(Cue.RaidRepair, 1, Pan(at));
                    StartCoroutine(Popup(at, Loc.T("KURULDU"), lib.good, delay));
                    for (float t = 0; t < 1; t += Time.deltaTime / 0.25f)
                    {
                        if (version != buildVersion || p == null) yield break;
                        p.transform.SetPositionAndRotation(at + Vector3.up * (0.6f * (1 - Ease(t))), Quaternion.Slerp(from, to, Ease(t)));
                        yield return null;
                    }
                    if (version != buildVersion || p == null) yield break;
                    p.transform.SetPositionAndRotation(at, to);
                    break;
                }
                case "turret-hit":
                {
                    // Taretten hedefe yeşil mermi, hedefte parlama; hasar ve düşüş ardından gelen dallarda
                    Sfx.Play(Cue.RaidDroneShot, 1, Pan(at));
                    if (units.TryGetValue(f.N, out var tp) && tp != null) yield return Shot(tp, f.X, f.Y, null, true);
                    if (version != buildVersion) yield break;
                    if (units.TryGetValue(f.Unit, out var hit)) hit.Flash(lib.good);
                    break;
                }
                case "ram-step":
                case "decoy-step":
                    if (units.TryGetValue(f.Unit, out var decoy) && decoy != null)
                    {
                        Sfx.Play(Cue.RaidStep, 0.8f, Pan(at));
                        yield return Slide(decoy, W(f.X + f.Dx, f.Y + f.Dy), 0.16f);
                        if (version != buildVersion) yield break;
                        if (decoy != null) { decoy.X = f.X + f.Dx; decoy.Y = f.Y + f.Dy; }
                    }
                    break;
                case "winch-pull":
                {
                    // Vinçten hedefe halat (kısa çizgi), hedef bir kare kayar: ayaktaki birim, yatan gövde ya da yerdeki yük. Zincirin ilk
                    // adımında ÇEKTİ (aynı vinç ve aynı hedefin ardışık adımları tek yazı)
                    var to = W(f.X + f.Dx, f.Y + f.Dy);
                    var winch = units.TryGetValue(f.N, out var wp) && wp != null ? wp.transform.position : to;
                    bool first = fxIndex < 2 || !(fx[fxIndex - 2].K == "winch-pull" && fx[fxIndex - 2].N == f.N && fx[fxIndex - 2].Unit == f.Unit && fx[fxIndex - 2].Obj == f.Obj);
                    if (first) StartCoroutine(Popup(at, Loc.T("ÇEKTİ"), lib.good, delay));
                    Sfx.Play(Cue.RaidPush, first ? 1 : 0.7f, Pan(to));
                    StartCoroutine(Streak(winch + Vector3.up * 0.15f, at + Vector3.up * 0.15f, Shots.rope, 0.24f));
                    if (f.Obj == "cargo")
                    {
                        if (cargoPiece != null && cargoPiece.activeSelf)
                        {
                            var corner = new Vector3(0.27f, 0.03f, -0.27f);
                            for (float t = 0; t < 1; t += Time.deltaTime / 0.18f)
                            {
                                if (version != buildVersion || cargoPiece == null) yield break;
                                cargoPiece.transform.position = Vector3.Lerp(at, to, Ease(t)) + corner;
                                yield return null;
                            }
                            if (cargoPiece != null) cargoPiece.transform.position = to + corner;
                        }
                        else yield return Wait(0.18f);
                    }
                    else if (units.TryGetValue(f.Unit, out var pulled) && pulled != null)
                    {
                        yield return Slide(pulled, to, 0.24f);
                        if (version != buildVersion) yield break;
                        if (pulled != null) { pulled.X = f.X + f.Dx; pulled.Y = f.Y + f.Dy; }
                    }
                    break;
                }
                case "scrap":
                case "device-break":
                    // Aygıt çöker ve kalkar (hurda nesnesi Sync'te); kırılan önce parlar
                    if (units.TryGetValue(f.Unit, out var gadget) && gadget != null)
                    {
                        if (f.K == "device-break") gadget.Flash(lib.threat);
                        Sfx.Play(Cue.RaidBreak, 1, Pan(at));
                        StartCoroutine(Popup(at, f.K == "scrap" ? Loc.T("HURDA") : Loc.T("KIRILDI"), graphiteColor, delay));
                        yield return Crumple(gadget, 0.3f);
                    }
                    break;
                case "capture":
                    // Kelepçe halkası, makine ekip yönüne döner; etiket ekip renginde Sync'te
                    if (units.TryGetValue(f.Unit, out var caught) && caught != null)
                    {
                        if (units.TryGetValue(f.N, out var catcher) && catcher != null) yield return Lunge(catcher, f.X, f.Y, false, false);
                        if (version != buildVersion || caught == null) yield break;
                        Sfx.Play(Cue.RaidRepair, 1, Pan(at));
                        StartCoroutine(Popup(at, Loc.T("ELE GEÇİRİLDİ"), lib.good, delay));
                        StartCoroutine(Burst(at + Vector3.up * 0.05f, lib.good, 0.9f, 0.25f));
                        yield return Turn(caught, CaptiveYaw, 0.25f);
                    }
                    break;
                case "release":
                    if (units.TryGetValue(f.Unit, out var freed) && freed != null)
                    {
                        Sfx.Play(Cue.RaidPush, 1, Pan(at));
                        StartCoroutine(Popup(at, Loc.T("SERBEST"), lib.threat, delay));
                        yield return Turn(freed, IntentYaw(Baskin.Intents(after).FirstOrDefault(i => i.Unit == f.Unit)) ?? DefaultMachineYaw, 0.25f);
                    }
                    break;
                case "command":
                    // Tutsağın komutu: uzaktan vuranlar atış, ötekiler hamle (bugünkü attack dalının kaynağı tutsak); patlama, düşüş,
                    // hasar, kilit ve plaka ardından gelen dallarda
                    if (units.TryGetValue(f.Unit, out var captive)) { lastAttacker = captive; lastAttackerOurs = true; }
                    if (captive != null && f.Obj is "bomba" or "havan")
                    {
                        // Havan çömelir, patlayan robot uyarır (ekibin renginde)
                        float aim = AimSeconds(f.Obj);
                        Prepare(captive, f.Obj, f.X, f.Y, true, aim);
                        yield return new WaitForSeconds(aim);
                        if (version != buildVersion || captive == null) yield break;
                    }
                    if (captive != null && f.Obj != "bomba")
                    {
                        bool ranged = Baskin.UnitTypes.TryGetValue(f.Obj ?? "", out var ct) && ct.Ranged;
                        Sfx.Play(ranged ? Cue.RaidDroneShot : Cue.RaidMelee, 1, Pan(captive.transform.position));
                        bool hits = Lands(fx, fxIndex, f, null, out bool friendly);
                        if (f.Obj == "alev") yield return Flame(captive, f.X, f.Y, hits);
                        else yield return ranged ? Shot(captive, f.X, f.Y, f.Obj, true, hits, friendly) : Lunge(captive, f.X, f.Y, false, hits);
                    }
                    break;
                case "plate-give":
                    if (units.TryGetValue(f.Unit, out var given) && given != null) given.Flash(lib.good);
                    StartCoroutine(Popup(at, Loc.T("+PLAKA"), lib.good, delay));
                    Sfx.Play(Cue.RaidRepair, 1, Pan(at));
                    yield return Wait(0.25f);
                    break;
                case "bark":
                {
                    // Köpekten erim ölçüsünde büyüyen yeşil halka
                    int range = after.Moves?.BarkRange ?? 2;
                    Sfx.Play(Cue.RadioReport, 1, Pan(at));
                    StartCoroutine(Popup(at, Loc.T("HAV!"), lib.good, delay));
                    yield return Burst(at + Vector3.up * 0.05f, lib.good, 2 * range + 1, 0.4f);
                    break;
                }
                case "fetch":
                    yield return CargoPicked(f.X, f.Y);
                    break;
                case "dog-down":
                    // Köpek kayarak küçülür ve tahtadan çekilir (gövde değildir)
                    if (units.TryGetValue(f.Unit, out var dog) && dog != null)
                    {
                        Sfx.Play(Cue.RaidUnitDown, 1, Pan(at));
                        StartCoroutine(Popup(at, Loc.T("ÇEKİLDİ"), graphiteColor, delay));
                        yield return Withdraw(dog, 0.35f);
                    }
                    break;
            }
        }

        /// <summary>Gövde yerinde 0'dan boyuna yükselir (kurulan engel).</summary>
        IEnumerator Grow(Transform body, float time)
        {
            int version = buildVersion;
            if (body == null) yield break;
            var s = body.localScale;
            for (float t = 0; t < 1; t += Time.deltaTime / time)
            {
                if (version != buildVersion || body == null) yield break;
                body.localScale = new Vector3(s.x, s.y * Mathf.Max(0.02f, Ease(t)), s.z);
                yield return null;
            }
            if (version == buildVersion && body != null) body.localScale = s;
        }

        /// <summary>Aygıt çöker (y ölçeği 1 → 0,3) ve gizlenir; Sync onu kaldırır.</summary>
        IEnumerator Crumple(RaidPiece p, float time)
        {
            int version = buildVersion;
            var s = p.Body.localScale;
            for (float t = 0; t < 1; t += Time.deltaTime / time)
            {
                if (version != buildVersion || p == null) yield break;
                p.Body.localScale = new Vector3(s.x * (1 + t * 0.1f), s.y * (1 - Ease(t) * 0.7f), s.z * (1 + t * 0.1f));
                yield return null;
            }
            if (version != buildVersion || p == null) yield break;
            p.Body.localScale = s;
            p.gameObject.SetActive(false);
        }

        /// <summary>Düşen köpek: hafif kayar, küçülür ve gizlenir.</summary>
        IEnumerator Withdraw(RaidPiece p, float time)
        {
            int version = buildVersion;
            var a = p.transform.position; var s = p.Body.localScale;
            var away = p.transform.forward; away.y = 0; away = away.sqrMagnitude > 1e-4f ? away.normalized * 0.35f : Vector3.zero;
            for (float t = 0; t < 1; t += Time.deltaTime / time)
            {
                if (version != buildVersion || p == null) yield break;
                p.transform.position = a + away * Ease(t);
                p.Body.localScale = s * (1 - Ease(t) * 0.8f);
                yield return null;
            }
            if (version != buildVersion || p == null) yield break;
            p.Body.localScale = s;
            p.gameObject.SetActive(false);
        }

        /// <summary>Parça yerinde verilen dünya yönüne döner.</summary>
        IEnumerator Turn(RaidPiece p, float yaw, float time)
        {
            int version = buildVersion;
            var a = p.transform.rotation; var b = Quaternion.Euler(0, yaw, 0);
            for (float t = 0; t < 1; t += Time.deltaTime / time)
            {
                if (version != buildVersion || p == null) yield break;
                p.transform.rotation = Quaternion.Slerp(a, b, Ease(t));
                yield return null;
            }
            if (version == buildVersion && p != null) p.transform.rotation = b;
        }

        /// <summary>İki nokta arasında kısa ömürlü düz çizgi (taret atışı, vinç halatı); sonra gizlenir.</summary>
        IEnumerator Streak(Vector3 from, Vector3 to, Color color, float time)
        {
            int version = buildVersion;
            var line = NewArrow("Gear streak");
            line.Set(from, to, color, false, PixelWorld * Mathf.Max(1, lib.gearLinePx), 0, 0, false);
            line.gameObject.SetActive(true);
            for (float t = 0; t < 1; t += Time.deltaTime / time)
            {
                if (version != buildVersion || line == null) yield break;
                yield return null;
            }
            if (line != null) Kill(line.gameObject);
        }

        /// <summary>
        /// Bölge olayının efekti (Fx "ev", alt tür Obj; Baskin.Events.cs). Kısa yazı, patlama halkası ve bir ses; kabin birimi
        /// gizler ya da indirir, tüp hattında uçar, raf duvarı kaldırır. Olayın kalıcı sonucu (bulut, gaz, enkaz, karo) Sync'te
        /// çizilir. Tüp uçuşunda, rafta ve istifte Dx, Dy yön değil, son karedir.
        /// </summary>
        IEnumerator EventFx(Baskin.BState after, Baskin.Fx f, float delay, List<Baskin.Fx> fx = null, int next = 0)
        {
            int version = buildVersion;
            var at = W(f.X, f.Y);
            float pan = Pan(at);
            switch (f.Obj)
            {
                case "bulut":
                    Sfx.Play(Cue.EvCo2Burst, 1, pan);
                    StartCoroutine(Burst(at, EventInk(after, lib.hazardCloudEdge), 1.8f, 0.4f));
                    StartCoroutine(Popup(at, Loc.T("BULUT"), graphiteColor, delay, EventInk(after, lib.hazardCloudEdge)));
                    yield return Wait(0.3f);
                    break;
                case "bulut_dagil":
                    // Karesi yok: çizili bulut hemen söner, modeli dağılırken incelir (sonraki Sync'te kalkar)
                    HideHazards(-1, "cloud");
                    rules?.ThinCloud();
                    Sfx.Play(Cue.EvCloudFade, 0.4f);
                    yield return Wait(0.15f);
                    break;
                case "raf":
                {
                    // (X, Y) geçit duvara döner, (Dx, Dy) duvar geçide: blok yükselir, öbür uç çöker (Sync karoları oturtur)
                    int close = Key(f.X, f.Y), open = Key(f.Dx, f.Dy);
                    Sfx.Play(Cue.EvShelfRoll, 1, pan);
                    StartCoroutine(Popup(at, Loc.T("RAF"), graphiteColor, delay, lib.hazardRail));
                    bool sinking = InBoard(f.Dx, f.Dy) && walls[open] && tileObjects[open] != null, rising = InBoard(f.X, f.Y) && !walls[close];
                    // Kayan bloklar köprüsüz canlanır (kök ölçeği köprüleri komşuya taşırırdı); yükselen blok el çarkıyla gelir
                    if (rising) { BuildTile(f.X, f.Y, "wall"); SkinTile(after, close); }
                    if (sinking && tileSkins[open] != null) tileSkins[open].HideBridges();
                    if (rising && tileSkins[close] != null) tileSkins[close].HideBridges();
                    if (sinking) StartCoroutine(SinkWall(tileObjects[open]));
                    if (rising) yield return RaiseWall(tileObjects[close]);
                    else yield return Wait(0.3f);
                    if (version != buildVersion) yield break;
                    // Canlandırmadan sonra iki ucun komşulukları son durumdan (Sync açılan geçidi zemine çevirir)
                    if (InBoard(f.X, f.Y)) SkinAround(after, close);
                    if (InBoard(f.Dx, f.Dy)) SkinAround(after, open);
                    break;
                }
                case "raf_sikisti":
                    Sfx.Play(Cue.EvShelfJam, 1, pan);
                    StartCoroutine(Popup(at, Loc.T("RAF SIKIŞTI"), graphiteColor, delay, lib.hazardRail));
                    yield return Wait(0.3f);
                    break;
                case "istif":
                {
                    // §B.9 istif: (X, Y) iniş yeri, (Dx, Dy) kalkılan yer. Konteyner iniş yerinin üstünde asılıdır, halatıyla iner; inince
                    // iki karo son durumdan (Ek5-G2a). İtilen birim ve kayan gövde bu efektten önce oynar
                    int landK = Key(f.X, f.Y), fromK = Key(f.Dx, f.Dy);
                    Sfx.Play(Cue.EvLiftMotor, 0.8f, pan);
                    StartCoroutine(Popup(at, Loc.T("VİNÇ"), graphiteColor, delay, EventInk(after, lib.hazardCrane)));
                    HideHazards(landK, "crane_land", "crane_wait", "crane_spot");
                    if (rules != null && rules.Hanging != null) yield return LowerContainer(rules.Hanging.transform);
                    else yield return Wait(0.3f);
                    if (version != buildVersion) yield break;
                    // Ek5-G5: konteyner indi, vincin gölgesi ve rayları kalkar (sonraki eşitleme de çizmez)
                    HideHazards(-1, RaidFloorOverlays.CraneKind);
                    foreach (int k in new[] { fromK, landK }) if (InBoard(k % Baskin.N, k / Baskin.N)) BuildTile(k % Baskin.N, k / Baskin.N, TileKind(after, k % Baskin.N, k / Baskin.N));
                    rules?.Sync(after, null);
                    Sfx.Play(Cue.EvArmClank, 1, pan);
                    StartCoroutine(Burst(at, EventInk(after, lib.hazardCrane), 1f, 0.25f));
                    if (InBoard(f.X, f.Y)) SkinAround(after, landK);
                    if (InBoard(f.Dx, f.Dy)) SkinAround(after, fromK);
                    break;
                }
                case "istif_bekle":
                    Sfx.Play(Cue.EvPhase, 0.7f, pan);
                    StartCoroutine(Popup(at, Loc.T("VİNÇ BEKLİYOR"), graphiteColor, delay, EventInk(after, lib.hazardCrane)));
                    yield return Wait(0.3f);
                    break;
                case "istif_sikisti":
                    Sfx.Play(Cue.EvShelfJam, 1, pan);
                    StartCoroutine(Popup(at, Loc.T("VİNÇ SIKIŞTI"), graphiteColor, delay, EventInk(after, lib.hazardCrane)));
                    yield return Wait(0.3f);
                    break;
                case "gaz_dol":
                    Sfx.Play(Cue.EvGasFill, 1, pan);
                    StartCoroutine(Burst(at, lib.hazardGas, 2f, 0.4f));
                    StartCoroutine(Popup(at, Loc.T("DOLUM"), graphiteColor, delay, lib.hazardGas));
                    yield return Wait(0.3f);
                    break;
                case "gaz_bosal":
                    HideHazards(-1, "gas", "gas_lit");
                    Sfx.Play(Cue.EvGasVent, 0.6f, pan);
                    StartCoroutine(Popup(at, Loc.T("BOŞALDI"), graphiteColor, delay, lib.hazardGas));
                    yield return Wait(0.25f);
                    break;
                case "gaz_alev":
                    // Ateş buluta değdi: bir tur sonra parlar
                    Sfx.Play(Cue.EvGasFlash, 0.6f, pan);
                    StartCoroutine(Burst(at, lib.hazardFlame, 1.2f, 0.3f));
                    StartCoroutine(Popup(at, Loc.T("ALEV ALDI"), lib.threat, delay));
                    yield return Wait(0.3f);
                    break;
                case "gaz_parla":
                    Sfx.Play(Cue.EvGasFlash, 1, pan);
                    foreach (var key in HazardKeys("gas", "gas_lit")) StartCoroutine(Burst(W(key % Baskin.N, key / Baskin.N), lib.hazardFlame, 1.3f, 0.35f));
                    StartCoroutine(Burst(at, lib.hazardFlame, 2.4f, 0.4f));
                    StartCoroutine(Popup(at, Loc.T("PARLAMA"), lib.threat, delay));
                    HideHazards(-1, "gas", "gas_lit");
                    yield return Wait(0.45f);
                    break;
                case "catlak":
                    // Darbe çatlağı tetikledi: bir tur sonra çöker
                    Sfx.Play(Cue.EvCeilingCrack, 0.8f, pan);
                    StartCoroutine(Burst(at, lib.hazardCrack, 0.9f, 0.25f));
                    StartCoroutine(Popup(at, Loc.F("ÇÖKECEK {0}", 1), lib.threat, delay));
                    yield return Wait(0.25f);
                    break;
                case "tavan":
                    HideHazards(Key(f.X, f.Y), "crack", "crack_due");
                    Sfx.Play(Cue.EvCeilingFall, 1, pan);
                    StartCoroutine(Burst(at, lib.hazardCrack, 1.5f, 0.35f));
                    StartCoroutine(Burst(at + Vector3.up * 0.4f, graphiteColor, 0.8f, 0.25f));
                    StartCoroutine(Popup(at, Loc.T("ÇÖKME"), lib.threat, delay));
                    yield return Wait(0.35f);
                    break;
                case "toz":
                    HideHazards(Key(f.X, f.Y), "crack", "crack_due");
                    Sfx.Play(Cue.EvCeilingFall, 0.5f, pan);
                    StartCoroutine(Burst(at, graphiteColor, 1.1f, 0.3f));
                    StartCoroutine(Popup(at, Loc.T("TOZ"), graphiteColor, delay, lib.hazardCrack));
                    yield return Wait(0.25f);
                    break;
                case "kabin_kalk":
                    Sfx.Play(Cue.EvLiftMotor, 1, pan);
                    StartCoroutine(Burst(at, EventInk(after, lib.hazardLift), 1f, 0.3f));
                    StartCoroutine(Popup(at, Loc.T("KALKIŞ"), graphiteColor, delay, EventInk(after, lib.hazardLift)));
                    // Duraktaki birim kabine bindi: parçası yükselip gizlenir (havuzda kalır), etiketleri kalkar
                    if (f.Unit != 0 && units.TryGetValue(f.Unit, out var rider) && rider != null && rider.gameObject.activeSelf)
                    {
                        DropUnitLabels(f.Unit, true);
                        yield return Ride(rider, at, true);
                    }
                    else yield return Wait(0.3f);
                    // Kabin yolda: kalktığı durağın kapıları kapanır
                    if (version == buildVersion) rules?.ShowCabin(null, -1);
                    break;
                case "kabin_in":
                    Sfx.Play(Cue.EvLiftDing, 1, pan);
                    // Kabin durakta: kapılar açılır, yolcu içinde görünür
                    rules?.ShowCabin(after, after?.Ev?.Id == "kabin" ? after.Ev.Mode : -1);
                    StartCoroutine(Burst(at, EventInk(after, lib.hazardLift), 1f, 0.3f));
                    StartCoroutine(Popup(at, Loc.T("İNİŞ"), graphiteColor, delay, EventInk(after, lib.hazardLift)));
                    // Yolcu (X, Y)'de iner (dolu durakta yanına)
                    if (f.Unit != 0 && units.TryGetValue(f.Unit, out var landed) && landed != null)
                    {
                        landed.X = f.X; landed.Y = f.Y;
                        yield return Ride(landed, at, false);
                    }
                    else yield return Wait(0.3f);
                    break;
                case "kabin_bekle":
                    Sfx.Play(Cue.EvPhase, 0.7f, pan);
                    StartCoroutine(Popup(at, Loc.T("KABİN BEKLİYOR"), graphiteColor, delay, EventInk(after, lib.hazardLift)));
                    yield return Wait(0.3f);
                    break;
                case "donma":
                    Sfx.Play(Cue.EvFreeze, 1, pan);
                    foreach (var key in HazardKeys("freeze", "freeze_next")) StartCoroutine(Burst(W(key % Baskin.N, key / Baskin.N), lib.hazardFreeze, 1f, 0.3f));
                    StartCoroutine(Popup(at, Loc.T("DONDURMA"), graphiteColor, delay, lib.hazardFreeze));
                    yield return Wait(0.3f);
                    break;
                case "buz":
                    if (f.Unit != 0 && units.TryGetValue(f.Unit, out var frozen) && frozen != null) frozen.Flash(lib.hazardFreeze, 0.6f);
                    Sfx.Play(Cue.EvIce, 0.7f, pan);
                    StartCoroutine(Popup(at, Loc.T("DONDU"), graphiteColor, delay, lib.hazardFreeze));
                    yield return Wait(0.2f);
                    break;
                case "turnike":
                    // Vardiya ya da tahliye (son iki tur hep dışarı): oklar sonraki Sync'te döner
                    Sfx.Play(Cue.EvTurnstile, 0.8f, pan);
                    StartCoroutine(Popup(at, after.Ev != null && after.Ev.Stop ? Loc.T("TAHLİYE MODU") : Loc.T("VARDİYA"), graphiteColor, delay, lib.hazardGate));
                    yield return Wait(0.3f);
                    break;
                case "kaynak":
                    Sfx.Play(Cue.EvWeldArc, 0.8f, pan);
                    StartCoroutine(Burst(at, EventInk(after, lib.hazardWeld), 0.9f, 0.2f));
                    StartCoroutine(Burst(at, EventInk(after, lib.hazardWeld), 1.4f, 0.35f));
                    StartCoroutine(Popup(at, Loc.T("KAYNAK"), lib.threat, delay, EventInk(after, lib.hazardWeld)));
                    yield return Wait(0.3f);
                    break;
                case "kol":
                    // Kola gelen darbe dönüşe bir adım ekler (kol hasar almaz)
                    if (objects.TryGetValue(Key(f.X, f.Y), out var arm) && arm != null) arm.Flash(EventInk(after, lib.hazardWeld));
                    Sfx.Play(Cue.EvArmClank, 1, pan);
                    StartCoroutine(Popup(at, Loc.T("KOL SARSILDI"), graphiteColor, delay, EventInk(after, lib.hazardWeld)));
                    yield return Wait(0.25f);
                    break;
                case "faz":
                    // Karesi yok: kanallar kısa bir kıvılcımla el değiştirir
                    Sfx.Play(Cue.EvPhase, 0.7f);
                    foreach (var key in HazardKeys("live", "dead")) StartCoroutine(Burst(W(key % Baskin.N, key / Baskin.N), lib.hazardLive, 0.7f, 0.25f));
                    yield return Wait(0.3f);
                    break;
                case "emme":
                    Sfx.Play(Cue.EvDrain, 1, pan);
                    StartCoroutine(Burst(at, lib.hazardDrain, 1.6f, 0.35f));
                    StartCoroutine(Popup(at, Loc.T("EMME"), graphiteColor, delay, lib.hazardDrain));
                    yield return Wait(0.3f);
                    break;
                case "oluk":
                    // §B.9 döküm oluğu: oluktaki birim yandı
                    Sfx.Play(Cue.EvWeldArc, 0.8f, pan);
                    StartCoroutine(Burst(at, EventInk(after, lib.hazardMelt), 1.1f, 0.3f));
                    StartCoroutine(Popup(at, Loc.T("DÖKÜM"), lib.threat, delay, EventInk(after, lib.hazardMelt)));
                    yield return Wait(0.25f);
                    break;
                case "varil_fitil":
                    // §B.9: darbe alan varil tutuştu; bir tur sonra patlar
                    if (objects.TryGetValue(Key(f.X, f.Y), out var lit) && lit != null) lit.Flash(lib.threat, 0.6f);
                    Sfx.Play(Cue.EvGasFlash, 0.6f, pan);
                    StartCoroutine(Popup(at, Loc.T("TUTUŞTU"), lib.threat, delay));
                    yield return Wait(0.3f);
                    break;
                case "kereste_tutus":
                    // §B.9 kereste: ateş değen yığın tutuştu; bir tur sonra yanar
                    if (objects.TryGetValue(Key(f.X, f.Y), out var pile) && pile != null) pile.Flash(EventInk(after, lib.hazardFlame), 0.6f);
                    Sfx.Play(Cue.EvGasFlash, 0.6f, pan);
                    StartCoroutine(Popup(at, Loc.T("TUTUŞTU"), lib.threat, delay));
                    yield return Wait(0.3f);
                    break;
                case "kereste_yan":
                {
                    // Yığın yandı: kalkar, yol açılır
                    HideHazards(Key(f.X, f.Y), "lumber", "lumber_lit");
                    Sfx.Play(Cue.EvCeilingFall, 0.6f, pan);
                    StartCoroutine(Burst(at, EventInk(after, lib.hazardFlame), 1.2f, 0.35f));
                    StartCoroutine(Popup(at, Loc.T("YANDI"), lib.threat, delay));
                    if (objects.TryGetValue(Key(f.X, f.Y), out var burnt) && burnt != null) burnt.gameObject.SetActive(false);
                    yield return Wait(0.3f);
                    break;
                }
                case "varil_patla":
                {
                    // Varil patladı: kendisi kalkar, dört komşuya kıvılcım
                    HideHazards(Key(f.X, f.Y), "barrel_hot");
                    HideHazards(-1, "barrel_blast");
                    Sfx.Play(Cue.EvGasFlash, 1, pan);
                    blownUp = true;
                    if (Fx) { Efx.BlastCross(W(f.X, f.Y), Five(f.X, f.Y)); Shake(7, 0.34f); }
                    StartCoroutine(Popup(at, Loc.T("PATLAMA"), lib.threat, delay));
                    if (objects.TryGetValue(Key(f.X, f.Y), out var barrel) && barrel != null) barrel.gameObject.SetActive(false);
                    yield return Wait(0.35f);
                    break;
                }
                case "islik":
                    // Vurulan tüp ıslık çalıyor: bir tur sonra uçar
                    if (objects.TryGetValue(Key(f.X, f.Y), out var hissing) && hissing != null) hissing.Flash(lib.threat, 0.6f);
                    Sfx.Play(Cue.EvValveWhistle, 0.8f, pan);
                    StartCoroutine(Popup(at, Loc.T("ISLIK"), lib.threat, delay));
                    yield return Wait(0.3f);
                    break;
                case "tup_uc":
                {
                    // Tüp (X, Y)'den (Dx, Dy)'ye uçar ve tahtadan kalkar (Sync yerinde enkaz bırakmaz)
                    var end = W(f.Dx, f.Dy);
                    HideHazards(Key(f.X, f.Y), "tube", "tube_hot");
                    Sfx.Play(Cue.EvTubeLaunch, 1, pan);
                    if (objects.TryGetValue(Key(f.X, f.Y), out var tube) && tube != null && tube.gameObject.activeSelf)
                        yield return Fly(tube, end + Vector3.up * 0.2f, Mathf.Max(0.18f, Vector3.Distance(at, end) * 0.07f));
                    if (version != buildVersion) yield break;
                    Sfx.Play(Cue.EvTubeLand, 1, Pan(end));
                    StartCoroutine(Burst(end, lib.hazardTube, 1f, 0.25f));
                    yield return Wait(0.1f);
                    break;
                }
                case "yag":
                    Sfx.Play(Cue.EvOilSlide, 0.7f, pan);
                    StartCoroutine(Burst(at, lib.hazardOil, 1.6f, 0.4f));
                    StartCoroutine(Popup(at, Loc.T("YAĞ"), graphiteColor, delay, lib.hazardOil));
                    yield return Wait(0.35f);
                    break;
                case "yalpa":
                    // Tesis aşama 12: platform yatar (karesi yok, Dx yön): tahta kökü eğilir ve döner, sonra kaymalar birlikte (TiltRoll)
                    Sfx.Play(Cue.EvShelfRoll, 0.8f);
                    yield return TiltRoll(f, fx, next, delay);
                    break;
                case "firtina":
                {
                    // Mars finali: güneş fırtınası istasyonu döver (karesi yok): tahtanın ortasında dalga, siper dışındakiler ardından yanar
                    var mid = (W(3, 3) + W(4, 4)) * 0.5f;
                    Sfx.Play(Cue.EvPhase, 1);
                    StartCoroutine(Burst(mid, EventInk(after, lib.hazardStorm), 4.2f, 0.45f));
                    StartCoroutine(Popup(mid, Loc.T("FIRTINA"), lib.threat, delay, EventInk(after, lib.hazardStorm)));
                    yield return Wait(0.35f);
                    break;
                }
                case "firtina_vur":
                    // Siperde durmayan birim radyasyon aldı
                    if (units.TryGetValue(f.Unit, out var stormed) && stormed != null) stormed.Flash(EventInk(after, lib.hazardStorm), 0.5f);
                    Sfx.Play(Cue.EvWeldArc, 0.6f, pan);
                    StartCoroutine(Burst(at, EventInk(after, lib.hazardStorm), 1.1f, 0.3f));
                    yield return Wait(0.12f);
                    break;
            }
        }

        /// <summary>Yatışın toplu oynattığı "slide" efektleri (Animate'in sırası gelince atlanır).</summary>
        readonly HashSet<Baskin.Fx> playedSlides = new HashSet<Baskin.Fx>();

        /// <summary>
        /// Tesis aşama 12 (Yalpa; tasarım K40): popup "YALPA" ortada; tahta kökleri (karolar, parçalar, işaretler) yatış yönüne ~2,5° eğilir ve
        /// döner (0,35 s), ardından olayın "slide" efektleri aynı anda oynar (birim, gövde, aygıt; yük; hurda nesnesi). Varış karesi Fx'ten:
        /// itmenin kısayolu (son durumdaki yer) kullanılmaz; sonraki makine yürüyüşü parçanın o anki karesinden başlar. Toplam ≤ 0,6 s.
        /// </summary>
        IEnumerator TiltRoll(Baskin.Fx f, List<Baskin.Fx> fx, int next, float delay)
        {
            int version = buildVersion;
            var slides = new List<Baskin.Fx>();
            if (fx != null)
                for (int i = Mathf.Max(0, next); i < fx.Count && fx[i].K != "ev"; i++)
                    if (fx[i].K == "slide") slides.Add(fx[i]);
            foreach (var sl in slides) playedSlides.Add(sl);
            StartCoroutine(Popup(W(3.5f, 3.5f), Loc.T("YALPA"), graphiteColor, delay, EventInk(null, lib.hazardTilt)));
            float scale = FastMachines ? 1 / 3.125f : 1;
            var roots = BoardRoots.Where(r => r != null).ToArray();
            var saved = roots.Select(r => (r.position, r.rotation)).ToArray();
            var pivot = W(3.5f, 3.5f);
            float sign = f.Dx < 0 ? 1 : -1;
            for (float t = 0; t < 1; t += Time.deltaTime / (0.35f * scale))
            {
                if (version != buildVersion) break;
                float angle = Mathf.Sin(Mathf.PI * Ease(t)) * 2.5f * sign;
                for (int i = 0; i < roots.Length; i++)
                {
                    if (roots[i] == null) continue;
                    roots[i].SetPositionAndRotation(saved[i].position, saved[i].rotation);
                    roots[i].RotateAround(pivot, Vector3.forward, angle);
                }
                if (Fx) fxKit.Board = Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(Quaternion.AngleAxis(angle, Vector3.forward)) * Matrix4x4.Translate(-pivot);
                yield return null;
            }
            for (int i = 0; i < roots.Length; i++) if (roots[i] != null) roots[i].SetPositionAndRotation(saved[i].position, saved[i].rotation);
            if (Fx) fxKit.Board = Matrix4x4.identity;
            if (version != buildVersion) yield break;
            float time = 0.22f * scale;
            foreach (var sl in slides) StartCoroutine(SlideFx(sl, time));
            if (slides.Count > 0) yield return new WaitForSeconds(time + 0.02f);
        }

        /// <summary>
        /// Tek kayma (aşama 12, Fx "slide": X/Y başlangıç, Dx/Dy yön, N 1 kaydı / 0 çarptı): hurda nesne parçası yeni kareye geçer (anahtar
        /// yeniden yazılır), yerdeki yük parçası kayar, birim ya da gövde parçası kayar (yere yatmış çarpısı da); çarpan kısa sarsılır.
        /// </summary>
        IEnumerator SlideFx(Baskin.Fx s, float time)
        {
            int version = buildVersion;
            int nx = s.X + s.Dx, ny = s.Y + s.Dy;
            var to = W(nx, ny);
            if (s.Obj == "hurda")
            {
                int k0 = Key(s.X, s.Y), k1 = Key(nx, ny);
                if (!objects.TryGetValue(k0, out var scrap) || scrap == null || !InBoard(nx, ny)) yield break;
                objects.Remove(k0);
                objects[k1] = scrap;
                scrap.X = nx; scrap.Y = ny; scrap.name = $"{scrap.Kind} {nx},{ny}";
                yield return Slide(scrap, to, time);
                yield break;
            }
            if (s.Obj == "cargo")
            {
                if (cargoPiece == null || !cargoPiece.activeSelf) yield break;
                var corner = new Vector3(0.27f, 0.03f, -0.27f);
                var from = W(s.X, s.Y);
                for (float t = 0; t < 1; t += Time.deltaTime / time)
                {
                    if (version != buildVersion || cargoPiece == null) yield break;
                    cargoPiece.transform.position = Vector3.Lerp(from, to, Ease(t)) + corner;
                    yield return null;
                }
                if (cargoPiece != null) cargoPiece.transform.position = to + corner;
                yield break;
            }
            if (!units.TryGetValue(s.Unit, out var p) || p == null || !p.gameObject.activeSelf) yield break;
            if (s.N == 0) { yield return Jolt(p.transform, time); yield break; }
            p.X = nx; p.Y = ny;
            if (downMarks.TryGetValue(s.Unit, out var cross) && cross != null && cross.gameObject.activeSelf) cross.transform.position = to + Vector3.up * 0.11f;
            yield return Slide(p, to, time);
        }

        /// <summary>
        /// Tesis aşama 12 (Katar): birim açık kenardan düşer: parça kenara kayar (0,18 s), 0,5 birim düşerek eğilir ve söner; etiketleri
        /// düşüşten önce kalkmıştır (<see cref="DropUnitLabels"/>), uygulanmamış niyetinin sıra kutusu iptal edilir.
        /// Makinede "DÜŞTÜ" (itme ve robot düşüşü sesi), ekip üyesinde "VAGONDAN DÜŞTÜ" (ekip düşüşü sesi). Parçanın gövdesi yerine döner ve
        /// gizlenir (sonraki Sync kaldırır; geri alınırsa yeniden kurar).
        /// </summary>
        IEnumerator FallOffEdge(RaidPiece p, Baskin.Fx f, bool member, float delay)
        {
            int version = buildVersion;
            var at = W(f.X, f.Y);
            var edge = W(f.X + f.Dx * 0.5f, f.Y + f.Dy * 0.5f);
            if (member) Sfx.Play(Cue.RaidUnitDown, 1, Pan(at));
            else { Sfx.Play(Cue.RaidPush, 1, Pan(at)); Sfx.Play(Cue.RaidRobotDown, 1, Pan(at)); }
            StartCoroutine(Popup(at, member ? Loc.T("VAGONDAN DÜŞTÜ") : Loc.T("DÜŞTÜ"), lib.threat, delay));
            // Niyetini uygulamış makinenin kutusu olduğu gibi kalır; uygulamamışınki iptal edilir
            if (!member && CutIntent(f.Unit)) CancelOrder(f.Unit);
            yield return Slide(p, edge, 0.18f);
            if (version != buildVersion || p == null) yield break;
            var body = p.Body;
            var rotation = body.localRotation; var position = body.localPosition; var scale = body.localScale;
            var axis = Vector3.Cross(Vector3.up, new Vector3(f.Dx, 0, -f.Dy)).normalized;
            for (float t = 0; t < 1; t += Time.deltaTime / 0.3f)
            {
                if (version != buildVersion || p == null) break;
                float e = Ease(t);
                p.transform.position = edge + new Vector3(f.Dx, 0, -f.Dy) * (0.25f * e) + Vector3.down * (0.5f * e * e);
                body.localRotation = Quaternion.AngleAxis(-60 * e, p.transform.InverseTransformDirection(axis)) * rotation;
                body.localScale = scale * (1 - 0.6f * e);
                yield return null;
            }
            if (p == null) yield break;
            body.localRotation = rotation; body.localPosition = position; body.localScale = scale;
            if (version == buildVersion) p.gameObject.SetActive(false);
        }

        static bool InBoard(int x, int y) => x >= 0 && y >= 0 && x < Baskin.N && y < Baskin.N;

        /// <summary>Tahtadan kalkan birimin can ve durum etiketlerini kaldırır. Sıra kutusu yerinde durur (Alt basılıyken makinenin kutusu
        /// evrenin sonuna dek görünür); <paramref name="order"/> onu da kaldırır (kabine binen birim).</summary>
        void DropUnitLabels(int id, bool order = false)
        {
            DropLabels(l => l.unit == id && (order || l.rule != LabelRule.Order));
            ApplyLabelFocus();
        }

        /// <summary>Yük asansörü: binen birim yükselip küçülerek kaybolur; inen birim yukarıdan durağa iner.</summary>
        IEnumerator Ride(RaidPiece p, Vector3 at, bool leaving)
        {
            int version = buildVersion;
            var high = at + Vector3.up * 0.9f;
            if (!leaving) { p.transform.position = high; p.gameObject.SetActive(true); }
            var s = p.Body.localScale;
            float time = stepTime * 1.1f / (FastMachines ? 3.125f : 1);
            for (float t = 0; t < 1; t += Time.deltaTime / time)
            {
                if (version != buildVersion || p == null) yield break;
                float e = Ease(t);
                p.transform.position = leaving ? Vector3.Lerp(at, high, e) : Vector3.Lerp(high, at, e);
                p.Body.localScale = s * (leaving ? 1 - e * 0.5f : 0.5f + e * 0.5f);
                yield return null;
            }
            if (version != buildVersion || p == null) yield break;
            p.Body.localScale = s;
            p.transform.position = at;
            if (leaving) p.gameObject.SetActive(false);
        }

        /// <summary>Uçan basınçlı tüp: uçuş yönüne yatar, hattında süzülür ve gizlenir.</summary>
        IEnumerator Fly(RaidPiece p, Vector3 to, float time)
        {
            int version = buildVersion;
            var a = p.transform.position; var r = p.transform.rotation;
            var flat = to - a; flat.y = 0;
            // Silindirin boyu (yerel yukarı) uçuş yönüne
            var lie = flat.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(flat.normalized) * Quaternion.Euler(90, 0, 0) : r;
            time /= FastMachines ? 3.125f : 1;
            for (float t = 0; t < 1; t += Time.deltaTime / time)
            {
                if (version != buildVersion || p == null) yield break;
                p.transform.position = Vector3.Lerp(a, to, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.15f);
                p.transform.rotation = Quaternion.Slerp(r, lie, Ease(Mathf.Min(1, t * 3)));
                yield return null;
            }
            if (version != buildVersion || p == null) yield break;
            p.gameObject.SetActive(false);
        }

        // ---------- Tesis hamlelerinin canlandırma yardımcıları (aşama 7) ----------
        /// <summary>
        /// Yürüyüş yolu boyunca kare kare (yürüyüş ve menfezin yakın ucu; aşama 7): <paramref name="path"/> başlangıç hariç kareler. Düşen birini
        /// taşıyan daha ağır adım atar. Yalnız sunum; sonra Sync.
        /// </summary>
        public IEnumerator AnimateWalk(int unitId, IList<(int x, int y)> path)
        {
            if (path == null || path.Count == 0 || !units.TryGetValue(unitId, out var p) || p == null) yield break;
            int version = buildVersion;
            Busy = true;
            bool laden = carriers.ContainsValue(unitId);
            float step = laden ? LadenStep : WalkStep, hop = laden ? 0.08f : 0.2f;
            for (int i = 0; i < path.Count; i++)
            {
                var a = p.transform.position; var b = W(path[i].x, path[i].y);
                Sfx.Play(Cue.RaidStep, laden ? 1 : 0.8f, Pan(b));
                for (float t = 0; t < 1; t += Time.deltaTime / step)
                {
                    if (version != buildVersion || p == null) yield break;
                    p.transform.position = Vector3.Lerp(a, b, Mathf.SmoothStep(0, 1, t)) + Vector3.up * Mathf.Sin(t * Mathf.PI) * hop;
                    yield return null;
                }
                if (version != buildVersion || p == null) yield break;
                p.transform.position = b; p.X = path[i].x; p.Y = path[i].y;
            }
            Busy = false;
        }

        /// <summary>Ekibin adım süresi ve düşen birini taşıyanınki (saniye).</summary>
        const float WalkStep = 0.16f, LadenStep = 0.34f;

        /// <summary>Yürüyüşte yerdeki yük alındı (köprünün yürüyüş canlandırmasından sonra; aşama 7): parça kalkar, YÜK ALINDI.</summary>
        public IEnumerator PickCargo(int x, int y)
        {
            int version = buildVersion;
            Busy = true;
            yield return CargoPicked(x, y);
            if (version == buildVersion) Busy = false;
        }

        IEnumerator CargoPicked(int x, int y)
        {
            if (cargoPiece != null) cargoPiece.SetActive(false);
            Sfx.Play(Cue.RaidRepair, 0.5f, Pan(W(x, y)));
            StartCoroutine(Popup(W(x, y), Loc.T("YÜK ALINDI"), lib.good, 0));
            yield return Wait(0.3f);
        }

        /// <summary>Fırlatma: küçük sandık atandan alıcıya kavis çizer, sonra silinir; sandık parçası yoksa alıcıda halka ve YÜK.</summary>
        IEnumerator Throw(Baskin.Fx f, float delay)
        {
            int version = buildVersion;
            var at = W(f.X, f.Y);
            Sfx.Play(Cue.RaidStep, 1, Pan(at));
            if (lib.lootCrate == null || !units.TryGetValue(f.Unit, out var thrower) || thrower == null)
            {
                StartCoroutine(Burst(at, lib.good, 0.8f, 0.25f));
                StartCoroutine(Popup(at, Loc.T("YÜK"), lib.good, delay));
                yield return Wait(0.3f);
                yield break;
            }
            HideCarried();
            if (thrower.Figure != null) { thrower.Figure.SetLoad(RaidFigure.Load.None); thrower.Figure.Face(at - thrower.transform.position); }
            var box = Instantiate(lib.lootCrate, marksRoot);
            box.name = "Thrown cargo";
            box.SetWorldLabelsVisible(false);
            foreach (var col in box.GetComponentsInChildren<Collider>(true)) Kill(col);
            box.transform.localScale = box.transform.localScale * 0.35f;
            yield return Arc(box.gameObject, thrower.transform.position + Vector3.up * 0.5f, at + Vector3.up * 0.5f, 0.8f, stepTime * 1.4f);
            if (box != null) Kill(box.gameObject);
            if (version != buildVersion) yield break;
            FaceCamera(thrower);
            Sfx.Play(Cue.RaidStep, 0.6f, Pan(at));
        }

        /// <summary>Nesneyi a'dan b'ye <paramref name="height"/> yüksekliğinde kavisle taşır (fırlatma).</summary>
        IEnumerator Arc(GameObject go, Vector3 a, Vector3 b, float height, float time)
        {
            int version = buildVersion;
            for (float t = 0; t < 1; t += Time.deltaTime / time)
            {
                if (version != buildVersion || go == null) yield break;
                go.transform.position = Vector3.Lerp(a, b, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * height);
                yield return null;
            }
            if (version == buildVersion && go != null) go.transform.position = b;
        }

        /// <summary>Menfez: Analist yakın uçta (X, Y) yere batar, öbür uçta (X + Dx, Y + Dy) çıkar; çıkışta grafit halka.</summary>
        IEnumerator Vent(Baskin.Fx f)
        {
            if (!units.TryGetValue(f.Unit, out var p) || p == null) yield break;
            int version = buildVersion;
            var near = W(f.X, f.Y); var far = W(f.X + f.Dx, f.Y + f.Dy);
            var s = p.Body.localScale;
            Sfx.Play(Cue.RaidStep, 1, Pan(near));
            for (float t = 0; t < 1; t += Time.deltaTime / 0.2f)
            {
                if (version != buildVersion || p == null) yield break;
                float e = Ease(t);
                p.transform.position = near + Vector3.down * (0.4f * e);
                p.Body.localScale = s * (1 - 0.4f * e);
                yield return null;
            }
            if (version != buildVersion || p == null) yield break;
            Sfx.Play(Cue.RaidStep, 1, Pan(far));
            for (float t = 0; t < 1; t += Time.deltaTime / 0.2f)
            {
                if (version != buildVersion || p == null) yield break;
                float e = Ease(t);
                p.transform.position = far + Vector3.down * (0.4f * (1 - e));
                p.Body.localScale = s * (0.6f + 0.4f * e);
                yield return null;
            }
            if (version != buildVersion || p == null) yield break;
            p.Body.localScale = s; p.transform.position = far; p.X = f.X + f.Dx; p.Y = f.Y + f.Dy;
            StartCoroutine(Burst(far, graphiteColor, 0.8f, 0.25f));
        }

        /// <summary>
        /// Makine evresinden sonra robotlar yeni yerlerine kare kare yürür. Core yeni planı kurarken robotu doğrudan taşır
        /// (yol yok); yol burada Core.Reachable'ın kuralıyla bulunur: duvar ve nesne kapalı, ekip üyesi geçilmez, robot geçilir.
        /// Robotlar yeni sıra numaralarıyla tek tek, aralarında kısa duraklamayla yürür. Uygulanan niyetlerin okları ve
        /// kutuları yürüyüşten önce kalkar; can etiketi robotla gider (<see cref="FollowUnits"/>). Sonra Sync her şeyi yerine oturtur. Hızlı kipte
        /// süreler makine evresi gibi kısalır. Yalnız sunum: durum okunur, yazılmaz.
        /// </summary>
        /// <param name="stops">Pusunun dokunacağı makineler ve pusudan önceki kareleri: önce oraya yürür; itilme, çekilme ve düşüş orada oynar.</param>
        public IEnumerator AnimateMachineMoves(Baskin.BState after, IReadOnlyDictionary<int, (int x, int y)> stops = null)
        {
            var walkers = MachineWalks(after, stops);
            if (walkers.Count == 0) yield break;
            int version = buildVersion;
            Busy = true;
            HideExecutedIntents();
            // Süre üst sınırı: çok robot uzun yürüyorsa adımlar kısalır (en az machineMinStepSeconds)
            float speed = FastMachines ? 3.125f : 1;
            float step = machineStepSeconds / speed, pause = machinePauseSeconds / speed;
            int steps = walkers.Sum(w => w.path.Count);
            float total = steps * step + (walkers.Count - 1) * pause, limit = machineMovesMaxSeconds / speed;
            if (total > limit)
            {
                float k = limit / total;
                step = Mathf.Max(machineMinStepSeconds / speed, step * k);
                pause *= k;
            }
            for (int i = 0; i < walkers.Count; i++)
            {
                if (i > 0 && pause > 0) yield return new WaitForSeconds(pause);
                if (version != buildVersion) yield break;
                var (piece, id, path) = walkers[i];
                if (piece == null) continue;
                // Oluktan çıkan robot ilk adımda olağan modeline döner, oluğa varan orada kızar (Ek5-S199): Sync evrenin sonunu bekler
                var walker = after.Units.First(u => u.Id == id);
                piece = Relook(piece, walker, RaidPieceLibrary.Look.Normal);
                foreach (var tile in path)
                {
                    var a = piece.transform.position; var b = W(tile.x, tile.y);
                    Sfx.Play(Cue.RaidStep, 0.6f, Pan(b));
                    for (float t = 0; t < 1; t += Time.deltaTime / step)
                    {
                        if (version != buildVersion || piece == null) yield break;
                        piece.transform.position = Vector3.Lerp(a, b, Mathf.SmoothStep(0, 1, t)) + Vector3.up * Mathf.Sin(t * Mathf.PI) * machineStepHop;
                        yield return null;
                    }
                    if (version != buildVersion || piece == null) yield break;
                    piece.transform.position = b;
                }
                piece.X = path[path.Count - 1].x; piece.Y = path[path.Count - 1].y;
                Relook(piece, walker, LookOf(after, walker));
            }
            Busy = false;
        }

        /// <summary>Tahtada gösterildiği kareden yeni karesine yürüyecek robot var mı (yeni oluşanlar Sync'te yerinde belirir)?</summary>
        public bool MachinesWillMove(Baskin.BState after, IReadOnlyDictionary<int, (int x, int y)> stops = null) => MachineWalks(after, stops).Count > 0;

        List<(RaidPiece piece, int id, List<(int x, int y)> path)> MachineWalks(Baskin.BState after, IReadOnlyDictionary<int, (int x, int y)> stops = null)
        {
            var walkers = new List<(RaidPiece piece, int id, List<(int x, int y)> path)>();
            // Asansör kabinindeki makine tahtada değil (parçası gizli): yürümez. Pusunun dokunacağı makine (stops) pusudan önceki karesine yürür
            foreach (var u in after.Units.Where(u => u.Side == 'e' && (!u.Dead || stops != null && stops.ContainsKey(u.Id)) && !u.Cab).OrderBy(u => u.Order))
            {
                if (!units.TryGetValue(u.Id, out var p) || p == null || !p.gameObject.activeSelf) continue;
                var from = TileOf(p.transform.position);
                var to = stops != null && stops.TryGetValue(u.Id, out var stop) ? stop : (x: u.X, y: u.Y);
                if (from == to) continue;
                walkers.Add((p, u.Id, MachinePath(after, from, to)));
            }
            return walkers;
        }

        /// <summary>Tek bir itmenin bittiği kare: bir ileri; önü kapalıysa ya da itilen hemen yerinde hasar aldıysa (çarptı) kendi karesi.</summary>
        public static (int x, int y) PushEnd(Baskin.BState B, Baskin.Fx push, Baskin.Fx next)
        {
            int nx = push.X + push.Dx, ny = push.Y + push.Dy;
            bool struck = next != null && next.Unit == push.Unit && next.K is "dmg" or "plate" or "ice" or "brittle" && next.X == push.X && next.Y == push.Y;
            bool shut = nx < 0 || ny < 0 || nx >= Baskin.N || ny >= Baskin.N || Baskin.CellAt(B, nx, ny).T == "wall" || Baskin.CellAt(B, nx, ny).O != null;
            return struck || shut ? (push.X, push.Y) : (nx, ny);
        }

        static (int x, int y) TileOf(Vector3 world) => (Mathf.RoundToInt(world.x + 3.5f), Mathf.RoundToInt(3.5f - world.z));

        /// <summary>Robotun en kısa yürüyüş yolu (başlangıç hariç, hedef dahil); yol bulunamazsa doğrudan hedef. Turnikenin
        /// kapalı yönü Core'daki gibi geçilmez (<see cref="Baskin.CanStep"/>).</summary>
        public static List<(int x, int y)> MachinePath(Baskin.BState B, (int x, int y) from, (int x, int y) to)
        {
            int start = Key(from.x, from.y), goal = Key(to.x, to.y);
            // §B.9 yürüyen yol odası: Core'un BeltWalk bedeliyle (banttaki aynı yönlü adım 0) en ucuz yol; öbür tahtalar aşağıda aynen
            if (B?.Ev?.Id == "yuruyenyol") return BeltMachinePath(B, start, goal, to);
            var previous = new Dictionary<int, int> { [start] = -1 };
            var queue = new Queue<int>();
            queue.Enqueue(start);
            while (queue.Count > 0 && !previous.ContainsKey(goal))
            {
                int k = queue.Dequeue();
                foreach (var d in Baskin.Dirs)
                {
                    int nx = k % Baskin.N + d[0], ny = k / Baskin.N + d[1];
                    if (nx < 0 || ny < 0 || nx >= Baskin.N || ny >= Baskin.N || previous.ContainsKey(Key(nx, ny))) continue;
                    var cell = Baskin.CellAt(B, nx, ny);
                    if (cell.T == "wall" || cell.O != null || !Baskin.CanStep(B, k % Baskin.N, k / Baskin.N, nx, ny)) continue;
                    var other = Baskin.UnitAt(B, nx, ny);
                    if (other != null && other.Side == 'p') continue;
                    previous[Key(nx, ny)] = k;
                    queue.Enqueue(Key(nx, ny));
                }
            }
            if (!previous.ContainsKey(goal)) return new List<(int x, int y)> { to };
            var path = new List<(int x, int y)>();
            for (int k = goal; k != start; k = previous[k]) path.Add((k % Baskin.N, k / Baskin.N));
            path.Reverse();
            return path;
        }

        /// <summary>Yürüyen yol odasında robotun yolu: 0-1 BFS (bant karesinden okun yönündeki aynı yönlü bant karesine adım 0),
        /// <see cref="MachinePath"/>'in geçiş kurallarıyla; yol bulunamazsa doğrudan hedef.</summary>
        static List<(int x, int y)> BeltMachinePath(Baskin.BState B, int start, int goal, (int x, int y) to)
        {
            var cost = new Dictionary<int, int> { [start] = 0 };
            var previous = new Dictionary<int, int> { [start] = -1 };
            var deque = new LinkedList<int>();
            deque.AddFirst(start);
            while (deque.Count > 0)
            {
                int k = deque.First.Value;
                deque.RemoveFirst();
                int kx = k % Baskin.N, ky = k / Baskin.N;
                if (k != start && Baskin.Frosted(B, kx, ky)) continue;
                for (int i = 0; i < Baskin.Dirs.Length; i++)
                {
                    int nx = kx + Baskin.Dirs[i][0], ny = ky + Baskin.Dirs[i][1];
                    if (nx < 0 || ny < 0 || nx >= Baskin.N || ny >= Baskin.N) continue;
                    var cell = Baskin.CellAt(B, nx, ny);
                    if (cell.T == "wall" || cell.O != null || !Baskin.CanStep(B, kx, ky, nx, ny)) continue;
                    var other = Baskin.UnitAt(B, nx, ny);
                    if (other != null && other.Side == 'p') continue;
                    int belt = Baskin.CellAt(B, kx, ky).Belt;
                    int w = belt == i + 1 && cell.Belt == belt ? 0 : 1;
                    int nk = Key(nx, ny), nc = cost[k] + w;
                    if (cost.TryGetValue(nk, out int oc) && oc <= nc) continue;
                    cost[nk] = nc;
                    previous[nk] = k;
                    if (w == 0) deque.AddFirst(nk); else deque.AddLast(nk);
                }
            }
            if (!previous.ContainsKey(goal)) return new List<(int x, int y)> { to };
            var path = new List<(int x, int y)>();
            for (int k = goal; k != start; k = previous[k]) path.Add((k % Baskin.N, k / Baskin.N));
            path.Reverse();
            return path;
        }

        /// <summary>Uygulanan (ya da iptal edilen) niyetlerin okları, gölgeleri, rozetleri ve sıra kutuları.</summary>
        void HideExecutedIntents()
        {
            activeIntentHighlight.gameObject.SetActive(false);
            foreach (var arrow in arrows) arrow.gameObject.SetActive(false);
            if (intentLayer != null) intentLayer.Clear();
            intentOverlay.Clear(); cutOverlay.Clear();
            foreach (var arrow in arrowShadows) arrow.gameObject.SetActive(false);
            foreach (var arrow in extraArrows) arrow.gameObject.SetActive(false);
            foreach (var badge in badgeLabels) badge.gameObject.SetActive(false);
            DropLabels(l => l.rule == LabelRule.Order);
        }

        /// <summary>Ek 5 (Ek5-C3, Ek5-V16): sırası gelen makinenin taban halkası parlar; niyet sırasında ondan önce gelenler (niyeti silinip
        /// hiç efekt üretmeyen dahil; tasarımın R04'ündeki EMP'li robot) oynamış sayılır, halkaları söner.</summary>
        void BeginMachineTurn(int id)
        {
            if (machineOrder.TryGetValue(id, out int order))
                foreach (var pair in machineOrder) if (pair.Value < order) EndMachineTurn(pair.Key);
            if (units.TryGetValue(id, out var p) && p != null) p.SetMachineTurn(RaidPieceState.Turn.Active);
            // Etiketinin kenarı da kırmızı (Ek5-D2b; tasarımın stroke'u)
        }

        /// <summary>Makine bu evrede oynadı: halkası sonraki eşitlemeye dek sönük.</summary>
        void EndMachineTurn(int id)
        {
            if (units.TryGetValue(id, out var p) && p != null) p.SetMachineTurn(RaidPieceState.Turn.Done);
        }

        /// <summary>Atışlar bitti: sıranın sonunda kalan niyetsiz makinelerin de sırası geçti (Ek5-V115), halkaları söner.</summary>
        void EndMachineTurns() { foreach (int id in machineOrder.Keys) EndMachineTurn(id); }

        void ShowExecuting(int id, int x, int y)
        {
            if (!units.TryGetValue(id, out var actor)) return;
            BeginMachineTurn(id);
            // Yalnız başlamış efektin hedefi açılır; gelecekteki gizli yön hâlâ okunmaz.
            var from = actor.transform.position + Vector3.up * 0.30f;
            var to = W(x, y) + Vector3.up * 0.16f;
            var direction = (to - from).normalized;
            // Ek 4 · E5 B5: ekran katmanındaki okta etkin niyetin sarı ışını (tasarımın beam'i); 3B vurgu yalnız 3B okta
            if (intentLayer != null && intentOverlay.TryGetValue(id, out int beam)) { var ar = intentLayer[beam]; ar.Beam = true; intentLayer.Set(beam, ar); }
            else
            {
                activeIntentHighlight.gameObject.SetActive(true);
                activeIntentHighlight.Set(from + direction * 0.24f, to - direction * 0.30f, highlighterColor, false, PixelWorld * 12, 0);
            }
            if (OrderFlag(id, out var flag, out var intent))
            {
                flag.SetPaperColor(lib.threat);
                if (flag.Steel) { flag.SetOpacity(1); flag.ShowOrder(intent.Order.ToString(), RaidScreenLabel.Order.Active); }
                else if (screenLabelPrefab != null) flag.ShowFlag(intent.Order.ToString(), paperColor, lib.threat);
                else flag.Show(Loc.F("{0} ŞİMDİ", intent.Order), paperColor, lib.threat);
                ApplyLabelFocus();
            }
        }

        void FinishExecuting(int id)
        {
            dDone.Add(id);
            EndMachineTurn(id);
            activeIntentHighlight.gameObject.SetActive(false);
            if (intentArrowByUnit.TryGetValue(id, out var arrow)) arrow.SetOpacity(0.35f);
            // Biten niyetin oku soluk (tasarımın faded'i; intents.ek5 fadedAlpha), çarpısız; atış şeridi söner
            if (intentLayer != null && intentOverlay.TryGetValue(id, out int done)) { var ar = intentLayer[done]; ar.Beam = false; ar.Faded = true; intentLayer.Set(done, ar); }
            if (OrderFlag(id, out var flag, out var intent))
            {
                flag.SetPaperColor(paperColor); flag.SetOpacity(0.55f);
                // Biten niyet: sıra kutusu soluk, rakam çizik (çelikte tasarımın oynamış kutusu: α .55 kutu, gri çerçeve ve çizgi)
                if (flag.Steel) { flag.SetOpacity(1); flag.ShowOrder(intent.Order.ToString(), RaidScreenLabel.Order.Done); }
                else if (screenLabelPrefab != null) flag.ShowFlag(Loc.F("<s>{0}</s>", intent.Order), lib.threat, lib.threat);
                else flag.Show(Loc.F("<s>{0}</s> UYGULANDI", intent.Order), lib.threat, lib.threat);
                ApplyLabelFocus();
            }
        }

        /// <summary>Makinenin duran sıra kutusu ve niyeti (kaydı silinmişse false: yazmak kutuyu yeniden açardı). Yazan,
        /// <see cref="ApplyLabelFocus"/> ile bitirir: <c>Show…</c> etiketi görünür yapar, görünürlüğü odak bilir.</summary>
        bool OrderFlag(int id, out RaidWorldLabel flag, out Baskin.IntentView intent)
        {
            intent = null;
            return orderLabels.TryGetValue(id, out flag) && IsRuled(flag) && shownIntents.TryGetValue(id, out intent);
        }

        /// <summary>Düşen makinenin uygulanmamış niyeti: kutusu soluk ve çizik, oku çarpılı.</summary>
        void CancelOrder(int id)
        {
            if (!OrderFlag(id, out var flag, out var intent)) return;
            flag.SetOpacity(0.55f); flag.SetPaperColor(paperColor);
            if (flag.Steel) CancelledSteel(flag, id, intent);
            else flag.Show(Loc.F("<s>{0}</s> İPTAL", intent.Order), lib.threat, graphiteColor);
            ApplyLabelFocus();
        }

        /// <summary>Örnek tahta ya da sunum köprüsü: komut yürütmeden mevcut niyetin görsel evresini seçer.</summary>
        public void SetIntentPresentation(int id, string state)
        {
            if (!shownIntents.TryGetValue(id, out var intent)) return;
            if (state == "cancel" && !CutIntent(id)) return;
            if (state == "done") FinishExecuting(id);
            else if (state == "now") ShowExecuting(id, intent.TargetX, intent.TargetY);
            else if (state == "cancel" && intentLayer != null && intentOverlay.TryGetValue(id, out int cut) && orderLabels.TryGetValue(id, out var steelFlag) && steelFlag.Steel)
            {
                // Ek 4 · E5 B5: iptal edilecek niyetin okunda mavi kesik çarpı; sıra kutusu olduğu gibi (tasarımın R03'ü)
                var ar = intentLayer[cut]; ar.Cancel = true; intentLayer.Set(cut, ar);
            }
            else if (state == "cancel" && OrderFlag(id, out var cancelled, out _))
            {
                cancelled.SetOpacity(0.55f);
                if (screenLabelPrefab != null) cancelled.ShowFlag(Loc.F("<s>{0}</s>", intent.Order), lib.threat, graphiteColor);
                else cancelled.Show(Loc.F("<s>{0}</s> İPTAL", intent.Order), lib.threat, graphiteColor);
                ApplyLabelFocus();
            }
        }

        public float Pan(Vector3 world) => Sfx.PanOf(cam, world);

        /// <summary>Ek 4 · E5 B5: düşen ya da düşürülen makinenin niyeti: sıra kutusu oynamış olur, ok soluk ve çarpılı.</summary>
        void CancelledSteel(RaidWorldLabel flag, int id, Baskin.IntentView intent)
        {
            flag.SetOpacity(1);
            flag.ShowOrder(intent.Order.ToString(), RaidScreenLabel.Order.Done);
            if (intentLayer != null && intentOverlay.TryGetValue(id, out int i)) { var ar = intentLayer[i]; ar.Beam = false; ar.Faded = true; ar.Cancel = true; intentLayer.Set(i, ar); }
        }

        IEnumerator Wait(float s) { yield return new WaitForSeconds(s * TimeScale); }

        /// <summary>Canlandırma süresinin çarpanı: adım süresi (<see cref="stepTime"/>) ve hızlı makine evresi (<see cref="Wait"/> ile aynı).</summary>
        float TimeScale => stepTime / 0.32f / (FastMachines ? 3.125f : 1);

        /// <summary>Aşama 10 (cıvatalı ayak): yerinde kısa sarsıntı; parça sonunda yerine döner (itme yok).</summary>
        IEnumerator Jolt(Transform t, float seconds)
        {
            if (t == null) yield break;
            var home = t.localPosition;
            float time = seconds * stepTime / 0.32f / (FastMachines ? 3.125f : 1);
            for (float e = 0; e < time && t != null; e += Time.deltaTime)
            {
                float k = 1 - e / time;
                t.localPosition = home + new Vector3(Mathf.Sin(e * 90f) * 0.04f * k, 0, 0);
                yield return null;
            }
            if (t != null) t.localPosition = home;
        }
        static float Ease(float t) => 1 - (1 - t) * (1 - t);

        IEnumerator Slide(RaidPiece p, Vector3 to, float time)
        {
            int version = buildVersion;
            var a = p.transform.position;
            for (float t = 0; t < 1; t += Time.deltaTime / time) { if (version != buildVersion || p == null) yield break; p.transform.position = Vector3.Lerp(a, to, Ease(t)); yield return null; }
            if (version != buildVersion || p == null) yield break;
            p.transform.position = to;
        }

        /// <summary>Tahliye: uzman kapının kenarına (kare bir geçitteyse o geçidin yönü, tesis sürüm 10: köşe karede
        /// de geçidin kenarı; değilse en yakın tahta kenarı) doğru kayarak küçülür ve kaybolur; üstünde yeşil TAHLİYE.</summary>
        IEnumerator Leave(RaidPiece p, int x, int y)
        {
            int version = buildVersion;
            var away = LeaveDirection(x, y);
            Sfx.Play(Cue.RaidStep, 1, Pan(p.transform.position));
            StartCoroutine(Popup(W(x, y), Loc.T("TAHLİYE"), lib.good, 0));
            var a = p.transform.position; var s = p.Body.localScale;
            for (float t = 0; t < 1; t += Time.deltaTime / (stepTime * 1.4f))
            {
                if (version != buildVersion || p == null) yield break;
                p.transform.position = a + away * (Ease(t) * 0.7f) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.2f;
                p.Body.localScale = s * (1 - t * 0.6f);
                yield return null;
            }
            if (version != buildVersion || p == null) yield break;
            p.Body.localScale = s;
            p.gameObject.SetActive(false);
        }

        /// <summary>Kurulan tahtanın çıkış kareleri (tek kapı); <see cref="LeaveDirection"/> okur.</summary>
        List<Baskin.Pt> builtExits;

        /// <summary>Tahtayı terk eden uzmanın kayma yönü: kare bir geçitteyse geçidin yönü (<see cref="GateDirection"/>; köşe karede
        /// komşu kenar değil), değilse en yakın tahta kenarı.</summary>
        Vector3 LeaveDirection(int x, int y)
        {
            if (builtExits != null && builtExits.Any(t => t.X == x && t.Y == y) && GateDirection(builtExits) is Vector3 d && d != Vector3.zero) return d;
            int edge = Mathf.Min(Mathf.Min(x, Baskin.N - 1 - x), Mathf.Min(y, Baskin.N - 1 - y));
            return x == edge ? new Vector3(-1, 0, 0) : Baskin.N - 1 - x == edge ? new Vector3(1, 0, 0) : y == edge ? new Vector3(0, 0, 1) : new Vector3(0, 0, -1);
        }

        IEnumerator Fall(RaidPiece p)
        {
            int version = buildVersion;
            if (p.Figure != null) { yield return p.Figure.Fall(p, () => version == buildVersion && p != null, () => { if (carriedPiece != null && carriedPiece.transform.IsChildOf(p.transform)) HideCarried(); }); yield break; }
            var rotation = p.FallBody.localRotation;
            var fallen = p.DownRotation;
            // Tur sonu dönüşü düşme canlandırmasıyla yarışmasın; harf yüzü yukarı kalır.
            p.SetDown(true); p.FallBody.localRotation = rotation;
            for (float t = 0; t < 1; t += Time.deltaTime / 0.30f)
            {
                if (version != buildVersion || p == null) yield break;
                p.FallBody.localRotation = Quaternion.Slerp(rotation, fallen, Ease(t));
                yield return null;
            }
            if (version == buildVersion && p != null) p.FallBody.localRotation = fallen;
        }

        /// <summary>Duvar bloğunun üst yüzü (hedef çerçevesi ve vurgu duvar karesinde onun üstünde).</summary>
        const float WallTop = 0.56f;

        /// <summary>Karoyu türüne göre kurar (zemin, duvar, kablo); eski karo varsa yerine geçer.</summary>
        void BuildTile(int x, int y, string kind)
        {
            int k = Key(x, y);
            if (tileObjects[k] != null) Kill(tileObjects[k]);
            var prefab = kind == "wall" ? lib.wall : kind == "cable" ? lib.cable : lib.floor;
            var go = Instantiate(prefab, W(x, y), Quaternion.identity, tilesRoot);
            go.name = $"Tile {x},{y}";
            var cell = go.GetComponent<RaidCell>() ?? go.AddComponent<RaidCell>();
            cell.X = x; cell.Y = y;
            tileObjects[k] = go; tileKinds[k] = kind; tileHome[k] = go.transform.localPosition;
            tileSkins[k] = go.GetComponent<RaidTileSkin>();
            walls[k] = kind == "wall" || kind == ContainerTile;
            // Ek 4 · E5 B3a: çelik paftada zemin karosunun görüntüsü kapanır (yüzey paftanın plakası); çarpıştırıcı kalır (Pick). Duvar ve
            // kanal karoları bugünkü modeliyle (B4 değiştirir)
            if (steelBoard != null && kind != "wall" && kind != "cable")
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }

        /// <summary>Kanalın düz dizileri (Ek5-G2b): <see cref="BuildChannels"/>'ın kurduğu nesneler ve kurulduğu küme.</summary>
        readonly List<GameObject> channelRuns = new List<GameObject>();
        string builtChannelKey;
        public IReadOnlyList<GameObject> ChannelRuns => channelRuns;

        /// <summary>
        /// Ek5-G2b: kanal karelerinin düz dizileri tek parça, tesisin kendi kanalıyla (<see cref="RaidChannelMesh"/>; tasarım kanalı karo karo
        /// değil dizinin boyunca kurar, kablolar karo sınırında kırılmaz). Köşe ve kavşakta uzun dizi köşe karesini alır (Ek5-S141). Kitin
        /// kanal malzemeleri yoksa karo karo eski kanal kalır. Kanal karolarının kendi görüntüsü kapanır; karo (RaidCell) yerinde kalır.
        /// Aynı kümede bir şey yapmaz.
        /// </summary>
        void BuildChannels(Baskin.BState B)
        {
            var cells = new List<(int x, int y)>();
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                    if (tileKinds[Key(x, y)] == "cable") cells.Add((x, y));
            var kit = Kit;
            var mats = kit != null ? kit.channelMaterials : null;
            bool on = mats != null && mats.Length >= RaidChannelMesh.SlotCount(kit.channelStyle) && mats.All(m => m != null);
            string key = (on ? kit.channelStyle.ToString() : "-") + ":" + string.Join(";", cells);
            if (key == builtChannelKey && channelRuns.All(r => r != null)) return;
            builtChannelKey = key;
            foreach (var r in channelRuns) Kill(r);
            channelRuns.Clear();
            if (!on) return;
            foreach (var (x, y) in cells)
                if (tileObjects[Key(x, y)] != null)
                    foreach (var r in tileObjects[Key(x, y)].GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (var (x, y, len, south) in RaidChannelMesh.Runs(cells))
            {
                var go = new GameObject($"Kanal {x},{y} · {len}");
                go.transform.SetParent(tilesRoot, false);
                go.transform.SetPositionAndRotation(W(x + (south ? 0 : (len - 1) / 2f), y + (south ? (len - 1) / 2f : 0)), Quaternion.Euler(0, south ? -90 : 0, 0));
                foreach (var part in RaidChannelMesh.Build(kit.channelStyle, len))
                {
                    var child = new GameObject(part.Name, typeof(MeshFilter), typeof(MeshRenderer));
                    child.transform.SetParent(go.transform, false);
                    child.GetComponent<MeshFilter>().sharedMesh = part.Mesh;
                    var renderer = child.GetComponent<MeshRenderer>();
                    renderer.sharedMaterials = part.Slots.Select(i => mats[i]).ToArray();
                    renderer.shadowCastingMode = part.Casts ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                channelRuns.Add(go);
            }
        }

        /// <summary>Karoyu durumdan giydirir: komşu maskesi, ayrık blok, raf yönü (<see cref="RaidTileMask.For(Baskin.BState,int,int)"/>)
        /// ve tahtanın kiti; kartın turunda duvar karosu kartın giydirmesiyle (<see cref="SetCardTiles"/>, Ek5-G8a). Zemin karosunda giydirme yok.</summary>
        void SkinTile(Baskin.BState B, int k)
        {
            if (B == null || tileSkins[k] == null) return;
            int x = k % Baskin.N, y = k / Baskin.N;
            var cell = Baskin.CellAt(B, x, y);
            RaidTileMask.Dress dress;
            if (cardTiles.Count > 0 && B.Turn == cardTilesTurn && cell.T == "wall" && cardTiles.TryGetValue(k, out var card))
                dress = ShownHits(B, x, y) > 0 && card.ShelfAxis == RaidTileMask.AxisNone
                    ? new RaidTileMask.Dress(0, card.Isolated, RaidTileMask.AxisNone, RaidTileMask.PairNone, RaidRoomKit.Damaged) : card;
            else if (tileKinds[k] == "wall" && cell.T != "wall")
            {
                // Canlanan duvar, durumda zaten yıkık (aynı evrede önce çatlayıp sonra yıkılan): kurulumdaki türüyle, köprüsüz
                var t = SetupOf(B, k);
                // Raf bloğu durumda yerinden kalkmış (kayması ya da yıkılması sonra canlanır): giydirmesi komşulardan bağımsız, olduğu gibi kalır
                if (t.Shelf) return;
                dress = new RaidTileMask.Dress(0, t.Isolated, RaidTileMask.AxisNone, RaidTileMask.PairNone, ShownHits(B, x, y) > 0 ? RaidRoomKit.Damaged : RaidRoomKit.Intact);
            }
            else dress = RaidTileMask.For(B, x, y, (cx, cy) => ShownHits(B, cx, cy), (cx, cy) =>
            {
                if (Baskin.CellAt(B, cx, cy).T != "wall") return null;
                var t = SetupOf(B, Key(cx, cy));
                return (t.Isolated, t.Pair);
            });
            tileSkins[k].Apply(dress, Kit, (x, y));
            // Ek5-G8b: kartın modeli karonun yerine (gövde ve köprüler gizli; sonraki Apply açar)
            if (CardModelOn(B, k))
            {
                if (tileSkins[k].Body != null) tileSkins[k].Body.gameObject.SetActive(false);
                tileSkins[k].HideBridges();
            }
        }

        // ------------------------------------------------------------------ duvar hasarı (23 Aralık 2026, SonSalter_DuvarHasari)
        /// <summary>Tahtanın gösterdiği darbe: canlandırmada tutulan (<see cref="heldHits"/>), değilse Core'unki.</summary>
        int ShownHits(Baskin.BState B, int x, int y) => holdHits ? heldHits[Key(x, y)] : Baskin.CellAt(B, x, y).WallHits;

        /// <summary>Core'a göre duvar karosunun hâli: darbe almış düz duvar hasarlı (raf darbe almaz).</summary>
        static int CoreWallState(Baskin.BState B, int k)
        {
            var c = B.Cells[k / Baskin.N, k % Baskin.N];
            return c.T == "wall" && !c.Shelf && c.WallHits > 0 ? RaidRoomKit.Damaged : RaidRoomKit.Intact;
        }

        /// <summary>Karenin kurulumdaki duvar türü (<see cref="setupTypes"/>); ilk sorulduğunda durumdan hesaplanıp saklanır
        /// (<see cref="RaidTileMask.SetupType(Baskin.BState,int,int)"/>: yıkılmış duvar duvar sayılır; raf, Core'un düşürdüğü bayraktan değil
        /// rayından: <see cref="RaidTileMask.ShelfCell"/>).</summary>
        (bool Isolated, int Pair, bool Shelf) SetupOf(Baskin.BState B, int k)
        {
            if (setupTypes[k] is { } have) return have;
            int x = k % Baskin.N, y = k / Baskin.N;
            var (isolated, pair) = RaidTileMask.SetupType(B, x, y);
            var t = (isolated, pair, RaidTileMask.ShelfCell(B, x, y));
            setupTypes[k] = t;
            return t;
        }

        /// <summary>Karenin duvar türünün hasarlı modeli var mı (yoksa ilk darbe modelin üstüne kırık çizgi çizer).</summary>
        bool DamagedModelAt(Baskin.BState B, int k)
        {
            var kit = Kit;
            if (kit == null) return false;
            var t = SetupOf(B, k);
            return !t.Shelf && kit.HasDamaged(t.Isolated);
        }

        /// <summary>Yıkık duvarın modeli (<see cref="RaidRoomKit.SpawnBroken"/>; kurulumdaki türüyle, dönmeden, taş zeminde, kare başına rengiyle);
        /// rafta ya da yıkığı olmayan kitte null.</summary>
        GameObject BrokenWall(Baskin.BState B, int k)
        {
            var kit = Kit;
            if (kit == null) return null;
            var t = SetupOf(B, k);
            if (t.Shelf) return null;
            int x = k % Baskin.N, y = k / Baskin.N;
            var template = lib.wall != null && lib.wall.TryGetComponent(out RaidTileSkin skin) ? skin.Body : null;
            return kit.SpawnBroken(t.Isolated, x, y, piecesRoot, W(x, y), template);
        }

        /// <summary>Tozun en yoğun karesi (SonSalter_DuvarHasari §3): çöken blok gizlenir, yerine yıkık model (gedik molozu listesine girer;
        /// evrenin sonundaki Sync onu yerinde bırakır). Yıkığı yoksa çöküş sürer, moloz Sync'te.</summary>
        void SwapToBroken(Baskin.BState after, int k)
        {
            if (breaches.ContainsKey(k) || tileObjects[k] == null) return;
            var go = BrokenWall(after, k);
            if (go == null) return;
            breaches[k] = go;
            foreach (var r in tileObjects[k].GetComponentsInChildren<Renderer>()) r.enabled = false;
        }

        /// <summary>İlk darbenin itmesi (SonSalter_DuvarHasari §3): 0,03 birim darbe yönünde, 0,12 saniyede yerine oturur.</summary>
        const float NudgeDistance = 0.03f, NudgeSeconds = 0.12f;
        /// <summary>İlk darbenin tozu yıkılmanınkinin yarısı (§3); en yoğun anı vuruştan bu kadar sonra.</summary>
        const float CrackDust = 0.5f, CrackDustPeak = 0.08f;
        /// <summary>Yıkılmada tozun en yoğun anı, çöküşün kesri: model burada yıkığa döner.</summary>
        const float DustPeak = 0.55f;
        /// <summary>Yıkılmanın tam bulutu: toz topağı ve uçan parça sayısı; tozun en yoğun andan sonra sönme süresi.</summary>
        const int DustPuffs = 6, DustChips = 8;
        const float DustFade = 0.5f;
        /// <summary>Uçan parçanın yerçekimi (birim/s²; fizik ayarından bağımsız).</summary>
        const float ChipGravity = 9.81f;

        /// <summary>
        /// İlk darbenin itmesi: karo darbe yönünde (<paramref name="dx"/>, <paramref name="dy"/>: Core'un yönü; dünyada (dx, 0, −dy)) 0,03 birim
        /// itilir, 0,12 saniyede yavaşlayarak yerine oturur. Yalnız hızlı makine evresinde 3,125 kat kısalır (öteki tahta canlandırmaları gibi).
        /// </summary>
        IEnumerator Nudge(int k, int dx, int dy)
        {
            int version = buildVersion;
            var t = tileObjects[k] != null ? tileObjects[k].transform : null;
            var dir = new Vector3(dx, 0, -dy);
            if (t == null || dir.sqrMagnitude < 1e-4f) yield break;
            var home = tileHome[k];
            var local = (t.parent != null ? t.parent.InverseTransformDirection(dir) : dir).normalized * NudgeDistance;
            float time = NudgeSeconds / (FastMachines ? 3.125f : 1);
            for (float e = 0; e < time; e += Time.deltaTime)
            {
                if (version != buildVersion || t == null) yield break;
                t.localPosition = home + local * (1 - Ease(e / time));
                yield return null;
            }
            if (version == buildVersion && t != null) t.localPosition = home;
        }

        /// <summary>
        /// Duvarın toz bulutu ve uçan parçaları (SonSalter_DuvarHasari §3; geliştiricinin seçimi "Yeni toz ve parça efekti ekle"): karenin
        /// üstünde soluk toz topakları en yoğun ana (<paramref name="peak"/> saniye) kadar büyüyüp koyulaşır, sonra yayılarak söner; duvarın
        /// kendi malzemelerinden küçük parçalar dışa ve yukarı fırlar, zemine düşüp küçülür. <paramref name="amount"/> 1 yıkılma, 0,5 ilk darbe.
        /// Saçılım karenin anahtarından (aynı kare her seferinde aynı); durum ve <c>S.Rng</c> okunmaz.
        /// </summary>
        IEnumerator WallDust(int k, float amount, float peak, bool fast)
        {
            int version = buildVersion;
            int x = k % Baskin.N, y = k / Baskin.N;
            var root = new GameObject($"Wall dust {x},{y}");
            root.transform.SetParent(marksRoot, false);
            root.transform.position = W(x, y);
            uint s = unchecked((uint)(k + 1) * 2654435761u);
            float R() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s / 4294967296f; }
            var chipBody = tileObjects[k] != null && tileSkins[k] != null ? tileSkins[k].Body : null;
            var chipMaterials = chipBody != null ? chipBody.sharedMaterials : Array.Empty<Material>();
            var chipSlots = Enumerable.Range(0, chipMaterials.Length).Where(i => chipMaterials[i] != null).ToArray();
            int puffs = Mathf.Max(1, Mathf.RoundToInt(DustPuffs * amount)), chips = Mathf.Max(1, Mathf.RoundToInt(DustChips * amount));
            var puff = new (Transform t, Renderer r, Vector3 from, Vector3 to, float size)[puffs];
            for (int i = 0; i < puffs; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Kill(go.GetComponent<Collider>());
                go.name = "Dust";
                go.transform.SetParent(root.transform, false);
                float a = (i + R() * 0.6f) / puffs * Mathf.PI * 2, r = 0.12f + R() * 0.2f;
                var from = new Vector3(Mathf.Cos(a) * r, 0.12f + R() * 0.3f, Mathf.Sin(a) * r);
                var to = new Vector3(from.x * 1.8f, from.y + 0.12f + R() * 0.1f, from.z * 1.8f);
                var rend = go.GetComponent<Renderer>();
                rend.sharedMaterial = lib.highlight;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                puff[i] = (go.transform, rend, from, to, (0.26f + R() * 0.16f) * Mathf.Lerp(0.75f, 1f, amount));
            }
            var chip = new (Transform t, Vector3 p, Vector3 v, float size, float land)[chips];
            for (int i = 0; i < chips; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Kill(go.GetComponent<Collider>());
                go.name = "Chip";
                go.transform.SetParent(root.transform, false);
                if (chipSlots.Length > 0)
                {
                    int slot = chipSlots[(int)(R() * chipSlots.Length) % chipSlots.Length];
                    var chipRenderer = go.GetComponent<Renderer>();
                    chipRenderer.sharedMaterial = chipMaterials[slot];
                    // Parça duvarın çarpılmış rengini de alır (RaidWallTint)
                    chipBody.GetPropertyBlock(mpb, slot);
                    chipRenderer.SetPropertyBlock(mpb);
                }
                else { go.GetComponent<Renderer>().sharedMaterial = lib.highlight; SetColor(go.GetComponent<Renderer>(), graphiteColor); }
                float a = (i + R()) / chips * Mathf.PI * 2, speed = 0.7f + R() * 0.8f;
                var p = new Vector3(Mathf.Cos(a) * 0.25f, 0.2f + R() * 0.3f, Mathf.Sin(a) * 0.25f);
                var v = new Vector3(Mathf.Cos(a) * speed, 1.2f + R() * 1.1f, Mathf.Sin(a) * speed);
                go.transform.localRotation = Quaternion.Euler(R() * 360, R() * 360, R() * 360);
                float size = 0.035f + R() * 0.04f;
                // Zemine iniş anı: p.y + v.y·t − g·t²/2 = boyun yarısı; parça orada durur
                float land = (v.y + Mathf.Sqrt(v.y * v.y + 2 * ChipGravity * Mathf.Max(0, p.y - size * 0.5f))) / ChipGravity;
                chip[i] = (go.transform, p, v, size, land);
            }
            float fade = DustFade / (fast ? 3.125f : 1), total = peak + fade;
            var dust = lib.smoke;
            for (float e = 0; e <= total; e += Time.deltaTime)
            {
                if (version != buildVersion || root == null) yield break;
                float grow = peak > 0 ? Mathf.Clamp01(e / peak) : 1, after = fade > 0 ? Mathf.Clamp01((e - peak) / fade) : 1;
                float alpha = e < peak ? Ease(grow) : 1 - after;
                foreach (var p in puff)
                {
                    p.t.localPosition = Vector3.Lerp(p.from, p.to, Ease(e / total));
                    p.t.localScale = Vector3.one * (p.size * (0.45f + 0.55f * Ease(grow)) * (1 + 0.35f * after));
                    SetColor(p.r, Alpha(dust, dust.a * alpha));
                }
                foreach (var c in chip)
                {
                    float fly = Mathf.Min(e, c.land);
                    var at = c.p + c.v * fly + 0.5f * ChipGravity * fly * fly * Vector3.down;
                    at.y = Mathf.Max(c.size * 0.5f, at.y);
                    c.t.localPosition = at;
                    c.t.localScale = Vector3.one * (c.size * (1 - after * 0.8f));
                }
                yield return null;
            }
            Kill(root);
        }

        /// <summary>Karonun 3 × 3 komşuluğunu giydirir; <paramref name="centre"/> false ise yalnız 8 komşu (canlanan karo kendi hâlinde kalır).</summary>
        void SkinAround(Baskin.BState B, int k, bool centre = true)
        {
            int x = k % Baskin.N, y = k / Baskin.N;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if ((centre || dx != 0 || dy != 0) && InBoard(x + dx, y + dy)) SkinTile(B, Key(x + dx, y + dy));
        }

        // ------------------------------------------------------------------ çatlak duvar
        /// <summary>Çatlak duvarların çizgileri durumdan (21 Aralık 2026): çatlayan düz duvar (<see cref="Baskin.Cell.WallHits"/> &gt; 0) çizgi
        /// alır, yıkılan ya da geri alınan bırakır. Duvar hasarından beri (23 Aralık 2026) yalnız hasarlı modeli olmayan kitte (varsayılan kit):
        /// öbürlerinde hasar modelin kendisi. Zemine bakan yüzler değişince (komşu duvar yıkıldı) yeniden çizilir.</summary>
        /// <param name="reskinned">Karolar yeniden kuruldu ya da giydirildi (komşu duvar yıkıldı, kartın giydirmesi değişti): duvarın modeli
        /// değişmiş olabilir, çatlaklar yeniden ölçülür.</param>
        void SyncCracks(Baskin.BState B, bool reskinned = false)
        {
            for (int k = 0; k < 64; k++)
            {
                var c = B.Cells[k / Baskin.N, k % Baskin.N];
                bool on = walls[k] && c.T == "wall" && c.WallHits > 0 && tileObjects[k] != null && !DamagedModelAt(B, k);
                if (!on || reskinned) DropCrack(k);
                if (on) ShowCrack(B, k);
            }
        }

        void DropCrack(int k)
        {
            if (!cracks.TryGetValue(k, out var c)) return;
            if (c.Root != null) Kill(c.Root);
            cracks.Remove(k);
        }

        /// <summary>Duvarın açık yüzleri: komşusu tahtada ve duvar değil (bit sırası <see cref="Baskin.Dirs"/>: K, D, G, B).</summary>
        static int OpenFaces(Baskin.BState B, int k)
        {
            int x = k % Baskin.N, y = k / Baskin.N, mask = 0;
            for (int d = 0; d < 4; d++)
            {
                int nx = x + Baskin.Dirs[d][0], ny = y + Baskin.Dirs[d][1];
                if (nx >= 0 && ny >= 0 && nx < Baskin.N && ny < Baskin.N && B.Cells[ny, nx].T != "wall") mask |= 1 << d;
            }
            return mask;
        }

        /// <summary>Çatlağın üst yüzdeki kırık çizgisi ve dalları (yüzün 0–1 koordinatı; v kuzeye).</summary>
        static readonly (float u, float v)[][] CrackTop =
        {
            new[] { (0.06f, 0.6f), (0.28f, 0.5f), (0.4f, 0.6f), (0.58f, 0.4f), (0.8f, 0.46f), (0.95f, 0.38f) },
            new[] { (0.58f, 0.4f), (0.64f, 0.18f) },
            new[] { (0.28f, 0.5f), (0.22f, 0.3f) },
            new[] { (0.4f, 0.6f), (0.46f, 0.8f) },
        };

        /// <summary>Çatlağın yan yüzdeki kırık çizgisi: üst kenardan aşağı (v yukarı), iki dal.</summary>
        static readonly (float u, float v)[][] CrackSide =
        {
            new[] { (0.4f, 1f), (0.47f, 0.8f), (0.4f, 0.62f), (0.53f, 0.44f), (0.47f, 0.24f), (0.52f, 0.08f) },
            new[] { (0.4f, 0.62f), (0.24f, 0.52f) },
            new[] { (0.53f, 0.44f), (0.7f, 0.36f) },
        };

        /// <summary>
        /// Çatlağı kurar (kuruluysa ve açık yüzleri aynıysa dokunmaz): duvar modelinin karedeki kutusundan (köprüler komşu kareye taşar,
        /// kareye kırpılır) üst yüz ve zemine bakan yan yüzler; grafit kırık çizgiler yüzün biraz önünde. Kök karo nesnesinin çocuğu (blok
        /// çökerken çatlak da batar). Çizgiler karenin konumuna göre aynalanır: komşu iki çatlak aynı görünmez.
        /// </summary>
        void ShowCrack(Baskin.BState B, int k)
        {
            int faces = OpenFaces(B, k);
            if (cracks.TryGetValue(k, out var had) && had.Root != null && had.Faces == faces) return;
            DropCrack(k);
            var tile = tileObjects[k];
            if (tile == null) return;
            int x = k % Baskin.N, y = k / Baskin.N;
            var center = W(x, y);
            float sx0 = center.x - 0.5f, sx1 = center.x + 0.5f, sz0 = center.z - 0.5f, sz1 = center.z + 0.5f;
            // Modelin bu karedeki kutusu: karonun ve komşu karoların açık ağları kareye kırpılır (çift duvarın doğu karesini batıdaki eşi
            // çizer, kendi gövdesi kapalı; köprüler sınırın iki yanına taşar). Kareye 0,2'den az giren ağ (komşu zemin, kenara değen) sayılmaz.
            // Ağ bulunmazsa kit duvarının ölçüsü
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue, top = 0;
            for (int n = -1; n < 4; n++)
            {
                int nx = n < 0 ? x : x + Baskin.Dirs[n][0], ny = n < 0 ? y : y + Baskin.Dirs[n][1];
                if (nx < 0 || ny < 0 || nx >= Baskin.N || ny >= Baskin.N || tileObjects[Key(nx, ny)] == null) continue;
                foreach (var r in tileObjects[Key(nx, ny)].GetComponentsInChildren<MeshRenderer>())
                {
                    if (!r.enabled || r.GetComponent<RaidArrow>() != null) continue;
                    var b = r.bounds;
                    float ix0 = Mathf.Max(b.min.x, sx0), ix1 = Mathf.Min(b.max.x, sx1), iz0 = Mathf.Max(b.min.z, sz0), iz1 = Mathf.Min(b.max.z, sz1);
                    if (ix1 - ix0 < 0.2f || iz1 - iz0 < 0.2f || b.max.y < TileTop + 0.05f) continue;
                    x0 = Mathf.Min(x0, ix0); x1 = Mathf.Max(x1, ix1); z0 = Mathf.Min(z0, iz0); z1 = Mathf.Max(z1, iz1); top = Mathf.Max(top, b.max.y);
                }
            }
            if (x0 > x1) { x0 = center.x - 0.4825f; x1 = center.x + 0.4825f; z0 = center.z - 0.4825f; z1 = center.z + 0.4825f; top = TileTop + 0.568f; }
            var root = new GameObject("Wall crack");
            root.transform.SetParent(tile.transform, false);
            const float lift = 0.006f;
            bool mirror = ((x * 37 + y * 53) & 1) == 1;
            float height = top - TileTop;
            var middle = new Vector3((x0 + x1) / 2, TileTop + height / 2, (z0 + z1) / 2);
            CrackFace(root, new Vector3(middle.x, top + lift, middle.z), Quaternion.identity, x1 - x0, z1 - z0, CrackTop, mirror, 0.034f);
            var side = Quaternion.Euler(-90, 0, 0);
            if ((faces & 4) != 0) CrackFace(root, new Vector3(middle.x, middle.y, z0 - lift), side, x1 - x0, height, CrackSide, mirror, 0.03f);
            if ((faces & 1) != 0) CrackFace(root, new Vector3(middle.x, middle.y, z1 + lift), Quaternion.Euler(0, 180, 0) * side, x1 - x0, height, CrackSide, !mirror, 0.03f);
            if ((faces & 8) != 0) CrackFace(root, new Vector3(x0 - lift, middle.y, middle.z), Quaternion.Euler(0, 90, 0) * side, z1 - z0, height, CrackSide, mirror, 0.03f);
            if ((faces & 2) != 0) CrackFace(root, new Vector3(x1 + lift, middle.y, middle.z), Quaternion.Euler(0, -90, 0) * side, z1 - z0, height, CrackSide, !mirror, 0.03f);
            cracks[k] = (root, faces);
        }

        /// <summary>Bir yüzün kırık çizgileri: yüzün ortasında, yüze dönük çizgi (yerel XZ; yan yüzde yerel z yukarı).</summary>
        void CrackFace(GameObject root, Vector3 at, Quaternion pose, float width, float height, (float u, float v)[][] lines, bool mirror, float stroke)
        {
            var mark = NewArrow("Crack face", lib.tileMarks);
            mark.transform.SetPositionAndRotation(at, pose);
            mark.transform.SetParent(root.transform, true);
            var strokes = new List<(Vector3, Vector3)>();
            Vector3 P((float u, float v) q) => new Vector3(((mirror ? 1 - q.u : q.u) - 0.5f) * width, 0, (q.v - 0.5f) * height);
            foreach (var line in lines)
                for (int i = 1; i < line.Length; i++) strokes.Add((P(line[i - 1]), P(line[i])));
            // Kalem gölgelendiricisi köşe rengini olduğu gibi yazar (doğrusal uzay): grafitin ekranda koyu görünmesi için doğrusal karşılığı
            mark.SetLines(strokes, graphiteColor.linear, stroke);
            mark.gameObject.SetActive(true);
        }

        /// <summary>Çöken bloğun süresi, adım süresi (<see cref="stepTime"/>) cinsinden.</summary>
        const float SinkSeconds = 1.1f;

        /// <summary>Yıkılan duvar: blok çöker (Sync ardından karoyu zemine çevirir). <paramref name="peak"/> çöküşün <paramref name="peakAt"/>
        /// kesrinde bir kez çağrılır (duvar hasarı: tozun en yoğun karesi, model yıkığa döner); çöküş kısa sürerse sonda.</summary>
        IEnumerator SinkWall(GameObject wall, float peakAt = 1f, Action peak = null)
        {
            int version = buildVersion;
            var s = wall.transform.localScale;
            for (float t = 0; t < 1; t += Time.deltaTime / (stepTime * SinkSeconds))
            {
                if (version != buildVersion || wall == null) yield break;
                if (peak != null && t >= peakAt) { peak(); peak = null; }
                wall.transform.localScale = new Vector3(s.x * (1 + t * 0.1f), s.y * (1 - Ease(t) * 0.92f), s.z * (1 + t * 0.1f));
                yield return null;
            }
            if (version == buildVersion) peak?.Invoke();
        }

        /// <summary>Kayan arşiv rafı: geçide gelen blok zeminden yükselir (karo zaten duvar olarak kuruldu).</summary>
        IEnumerator RaiseWall(GameObject wall)
        {
            int version = buildVersion;
            if (wall == null) yield break;
            var s = wall.transform.localScale;
            for (float t = 0; t < 1; t += Time.deltaTime / (stepTime * 1.1f))
            {
                if (version != buildVersion || wall == null) yield break;
                wall.transform.localScale = new Vector3(s.x, s.y * Mathf.Max(0.05f, Ease(t)), s.z);
                yield return null;
            }
            if (version == buildVersion && wall != null) wall.transform.localScale = s;
        }

        /// <summary>Asılı konteyner halatıyla iniş yerine iner (köküne göre <see cref="RaidRuleParts.containerHang"/> kadar).</summary>
        IEnumerator LowerContainer(Transform hung)
        {
            int version = buildVersion;
            var high = hung.position;
            for (float t = 0; t < 1; t += Time.deltaTime / (stepTime * 1.1f))
            {
                if (version != buildVersion || hung == null) yield break;
                hung.position = high + Vector3.down * (Ease(t) * lib.rules.containerHang);
                yield return null;
            }
            if (version == buildVersion && hung != null) hung.position = high + Vector3.down * lib.rules.containerHang;
        }

        IEnumerator Collapse(RaidPiece p)
        {
            int version = buildVersion;
            var s = p.Body.localScale;
            p.Flash(Color.white, 0.4f);
            for (float t = 0; t < 1; t += Time.deltaTime / (stepTime * 1.2f)) { if (version != buildVersion || p == null) yield break; p.Body.localScale = new Vector3(s.x * (1 + t * 0.15f), s.y * (1 - t * 0.85f), s.z * (1 + t * 0.15f)); yield return null; }
        }

        /// <summary>
        /// Yıkılan telsiz istasyonu (22 Aralık 2026; SonSalter_TelsizIstasyonu PROMPT §2): bugünkü yıkılma efekti (<see cref="Collapse"/>) aynen,
        /// ardından enkaz. Kare yıkımdan sonra yürünebilir: enkaz "İSTASYON YIKILDI" yazısı solmaya başlayana kadar durur, yazıyla birlikte batıp
        /// söner (yazının gecikmesi <paramref name="delay"/> dahil); eşitleme parçayı kaldırır, yerine moloz konmaz.
        /// </summary>
        IEnumerator Wreck(RaidPiece p, RaidStationLook look, float delay)
        {
            int version = buildVersion;
            float started = Time.time;
            var s = p.Body.localScale; var a = p.Body.localPosition;
            yield return Collapse(p);
            if (version != buildVersion || p == null) yield break;
            p.Body.localScale = s;
            look.Show(0, 1);
            float hold = delay + PopupSeconds * (1 - PopupFade) - (Time.time - started);
            if (hold > 0) yield return new WaitForSeconds(hold);
            for (float t = 0; t < 1; t += Time.deltaTime / (PopupSeconds * PopupFade))
            {
                if (version != buildVersion || p == null) yield break;
                p.Body.localPosition = a + Vector3.down * (Ease(t) * 0.3f);
                p.Body.localScale = s * (1 - Ease(t) * 0.7f);
                yield return null;
            }
            if (version == buildVersion && p != null) p.gameObject.SetActive(false);
        }

        IEnumerator Burst(Vector3 at, Color color, float size, float time)
        {
            int version = buildVersion;
            var ring = Frame("Burst", at, color, 0.3f, 0.06f);
            for (float t = 0; t < 1; t += Time.deltaTime / time)
            {
                if (version != buildVersion || ring == null) yield break;
                ring.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, size, Ease(t)) / 0.3f;
                yield return null;
            }
            Kill(ring);
        }

        /// <summary>
        /// Darbe oynadığı an vurulanın etiketi yeni canı ve plakayı gösterir (Ek 5 · Ek5-D4; tasarımın R04'ü: "−1" ile eksik pip
        /// birlikte); evrenin sonundaki <see cref="Sync"/>'i beklemez. Nesnede can, kalkanda ve verilen plakada zırh da. Değerler etikette
        /// yazılı olandan ve efektten yürür; durum yalnız okunur.
        /// </summary>
        void ShowBlow(Baskin.BState after, List<Baskin.Fx> fx, Baskin.Fx f)
        {
            if (!(f.K is "dmg" or "heal" or "plate" or "shield" or "plate-give") || !hpLabels.TryGetValue(TagKey(f), out var tag) || tag == null || tag.Box == null) return;
            int hp = Mathf.Max(0, tag.Health + (f.K == "dmg" ? -f.N : f.K == "heal" ? 1 : 0));
            bool plated = f.K switch { "plate" => PlateLeft(after, fx, f), "shield" or "plate-give" => true, _ => tag.Plated };
            tag.SetHealth(hp, plated);
            var unit = f.Unit > 0 ? after.Units.FirstOrDefault(u => u.Id == f.Unit) : null;
            if (unit != null && units.TryGetValue(f.Unit, out var piece) && piece != null) piece.SetHp(hp, unit.Max);
            // Eni değişen etiketin sıra kutusu ve durum yazısı yerine oturur
            ApplyLabelFocus();
        }

        /// <summary>Makinenin darbesi bu kadar görünür: plakanın ve buzun karşıladığı da hasarla aynı süre (Ek5-D7a).</summary>
        const float BlowSeconds = 0.6f;

        /// <summary>Saldırının kendi darbesi (Core'un sırası: soğuğun fazlası ya da kesici kol, buz, plaka, hasar).</summary>
        static bool IsBlow(Baskin.Fx f) => f.K is "dmg" or "plate" or "ice" or "brittle" or "cut" or "wall-crack" or "wall-break";

        /// <summary>Darbenin <see cref="hpLabels"/>'taki anahtarı: birimin kimliği ya da nesnenin −kare − 1'i.</summary>
        static int TagKey(Baskin.Fx f) => f.Unit > 0 ? f.Unit : -Key(f.X, f.Y) - 1;

        /// <summary>Kırılan plakadan sonra birimde plaka kaldı mı. Core'un efekti kalanı yazmaz: araya yeni plaka girmeden bir plaka daha
        /// kırılacaksa kaldı, plaka verilecekse kalmadı (yalnız plakasıza verilir), başka efekti yoksa son durumdaki zırhı. Bölünmüş evrede
        /// (pusu) sonraki efektler durumun tam listesindedir. Kişi kartının sunum kopyası da bu kuralla ilerler (Ek5-E5a).</summary>
        public static bool PlateLeft(Baskin.BState after, List<Baskin.Fx> fx, Baskin.Fx f)
        {
            var all = after.FxList != null && after.FxList.Contains(f) ? after.FxList : fx;
            for (int i = all.IndexOf(f) + 1; i < all.Count; i++)
            {
                if (all[i].Unit != f.Unit) continue;
                if (all[i].K == "plate") return true;
                if (all[i].K is "shield" or "plate-give") return false;
            }
            return after.Units.Any(u => u.Id == f.Unit && !u.Dead && u.Armor > 0);
        }

        /// <summary>
        /// Hasar damgası (Ek 5 · Ek5-D4; görünüşü SonSalter_BaskinYenileme veri/hud_olculer.json › hasar): darbeyle aynı anda açılır, vurulanın
        /// üstünde büyüyerek çarpar, oturur ve yükselerek söner (<see cref="RaidScreenLabel.StampAt"/>); kuralın kutusu yükselmez. Birim itilirse etiketiyle birlikte gider (<see cref="FollowUnits"/>), sonunda söner. Aynı hedefe yeni darbe eski kutuyu
        /// kapatır: iki kutu üst üste binmez.
        /// </summary>
        /// <param name="rule">Ek5-G6: kuralın darbesi (olay adımı): kutu şeridin renginde (rules.damage); null: makinenin kırmızısı.</param>
        /// <param name="place">Ek5-I4a: kuralın kutusunun yeri (<see cref="RaidRulePlacement"/>; tahminin kutusuyla aynı).</param>
        IEnumerator DamageBox(Baskin.Fx f, RaidRuleStyle rule = null, RaidRulePlacement.Place place = default)
        {
            int version = buildVersion, key = TagKey(f);
            if (damageBoxes.TryGetValue(key, out var old) && old != null) Kill(old.gameObject);
            var box = damageBoxes[key] = NewPaperLabel(rule?.Damage != null ? "Rule damage box" : "Damage box", 16);
            if (rule?.Damage != null)
            {
                var at = W(f.X, f.Y) + place.Lift;
                ruleDamageLift = rule.Damage.Lift;
                box.SetAnchor(at);
                box.ShowRuleDamage(Loc.F("−{0}", f.N), rule, DamageGroundAt(at, place.Offset, rule.Damage), place.Offset, rule.DamageText);
                damagePlaces[key] = PlaceRuleBox(key, box, place, ruleDamageLift);
            }
            else
            {
                damagePlaces.Remove(key);
                box.SetAnchor(W(f.X, f.Y) + Vector3.up * labelPlacement.damageHeight);
                box.ShowDamage(Loc.F("−{0}", f.N), lib.threat);
                for (float t = 0; box.StampAt(t); t += Time.deltaTime)
                {
                    yield return null;
                    if (version != buildVersion || box == null) yield break;
                }
            }
            for (float k = rule?.Damage != null ? 0 : 1; k < 1; k += Time.deltaTime / PopupSeconds)
            {
                if (version != buildVersion || box == null) yield break;
                box.SetOpacity(PopupOpacity(k));
                yield return null;
            }
            if (box == null) yield break;
            if (damageBoxes.TryGetValue(key, out var open) && open == box) { damageBoxes.Remove(key); damagePlaces.Remove(key); }
            Kill(box.gameObject);
        }

        /// <summary>Efekt yazısının ve hasar kutusunun ömrü ve son bölümünde sönmesi (raid_tokens motion.popup: 0,08 + 0,6 + 0,25 s).</summary>
        const float PopupSeconds = 0.93f;
        /// <summary>Yazının solduğu son pay (yıkılan istasyonun enkazı da bu payda söner).</summary>
        const float PopupFade = 0.27f;
        static float PopupOpacity(float k) => 1 - Mathf.Max(0, k - (1 - PopupFade)) / PopupFade;

        /// <summary>
        /// Efekt yazısının yeri (tasarımda efekt yazısı yok): karenin 1,3 yüksekliği; karede açık bir etiket varsa onun üstünde (Ek5-D4:
        /// darbeyle açılan etiketin yeni canı ve kırılan plakası okunsun), darbenin kendi yazısı (<paramref name="blow"/>) ardından gelecek
        /// hasar kutusunun da üstünde.
        /// </summary>
        Vector3 PopupPlace(RaidWorldLabel text, Vector3 at, bool blow)
        {
            var a = at + Vector3.up * 1.3f;
            if (!text.Steel) return a;
            var s = text.Style;
            float px = screenLabelCanvas.scaleFactor, top = float.NegativeInfinity;
            if (blow) top = cam.WorldToScreenPoint(at + Vector3.up * labelPlacement.damageHeight).y + (s.damageOffset.y + s.damageRise + s.damageBox.y / 2) * px;
            foreach (var l in labelRules)
                if (l.label != null && l.label.gameObject.activeSelf && Mathf.Abs(l.label.Anchor.x - at.x) < 0.5f && Mathf.Abs(l.label.Anchor.z - at.z) < 0.5f)
                    top = Mathf.Max(top, l.label.ScreenBounds.yMax);
            float lift = top + (s.labelGap + s.height / 2) * px - cam.WorldToScreenPoint(a).y;
            return lift > 0 ? a + cam.transform.up * (lift * 2 * cam.orthographicSize / Mathf.Max(1, cam.pixelHeight)) : a;
        }

        /// <param name="edge">Kâğıdın kenarı (verilmezse yazı rengi): olay yazıları grafit mürekkep, olayın renginde kenar.</param>
        /// <param name="blow">Darbenin yazısı (plaka, buz, soğuk, kesici kol): yeri hasar kutusunun da üstünde (<see cref="PopupPlace"/>).</param>
        IEnumerator Popup(Vector3 at, string text, Color color, float delay, Color? edge = null, bool blow = false)
        {
            int version = buildVersion;
            if (delay > 0) yield return new WaitForSeconds(delay);
            if (version != buildVersion) yield break;
            var label = NewPaperLabel("Effect popup", 16);
            label.Show(text, color, edge ?? color);
            var a = PopupPlace(label, at, blow);
            for (float k = 0; k < 1; k += Time.deltaTime / PopupSeconds)
            {
                if (version != buildVersion || label == null) yield break;
                label.transform.position = a + cam.transform.up * (k * PixelWorld * 12);
                label.SetOpacity(PopupOpacity(k));
                yield return null;
            }
            Kill(label.gameObject);
        }
    }
}
