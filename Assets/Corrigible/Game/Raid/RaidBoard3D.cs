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
    public sealed class RaidBoard3D : MonoBehaviour
    {
        /// <summary>Karoların ve vurguların çizildiği bilgi: baskın veri kaynağı hesaplar, tahta yalnızca gösterir.</summary>
        public sealed class Marks
        {
            public HashSet<int> Moves = new HashSet<int>(), Targets = new HashSet<int>(), Heal = new HashSet<int>(), Spawns = new HashSet<int>();
            /// <summary>Kopyalama niyetinin hedef kareleri: kesikli kahverengi hayalet halka (raid.js ghostWake), iğnesiz.</summary>
            public HashSet<int> Clones = new HashSet<int>();
            /// <summary>Düşman niyetinin ya da önizlenen hamlenin vuracağı kareler.</summary>
            public HashSet<int> Danger = new HashSet<int>();
            public HashSet<int> Spent = new HashSet<int>();
            /// <summary>Salt sunum örneğinde başlangıçta kırık gelen dolaplar; canlı oyunda boş kalır.</summary>
            public HashSet<int> Rubble = new HashSet<int>();
            public int Selected = -1;
            /// <summary>İkmal görevinde kasa alındıysa çıkışlar (giriş kareleri) ve malzemeyi taşıyan birim; yoksa boş / −1.</summary>
            public HashSet<int> Exits = new HashSet<int>();
            public int Carrier = -1;
            public List<(int fx, int fy, int tx, int ty)> Arrows = new List<(int, int, int, int)>();
            /// <summary>Sisli kareler (bu turun makine evresinde nişanlı ateş kesilir) ve önizlemede atılacak sis.</summary>
            public HashSet<int> Smoke = new HashSet<int>(), SmokePreview = new HashSet<int>();
            /// <summary>Sise ya da söndürme bulutuna kesilen niyetler: kesik ok kesildiği karede biter (cloud: buluta kesildi).</summary>
            public List<(int fx, int fy, int tx, int ty, string kind, bool cloud)> SmokedArrows = new List<(int, int, int, int, string, bool)>();
            /// <summary>Bölge olayının katmanı (<see cref="Baskin.Hazards"/>; yetenek önizlemesinde hamleden sonraki hâli); olay yoksa
            /// null ya da boş.</summary>
            public Baskin.HazardView Hazards;
            /// <summary>Tesis odasının kâğıt etiketleri (kare anahtarı, yazı: GEÇİT, KAPIDA 2/3, MENFEZ, KEPENK). Örnek tahtada
            /// (Room null) köprü bunu hiç doldurmaz: boş kalır, etiket kurulmaz.</summary>
            public List<(int key, string text)> Notes = new List<(int, string)>();
            /// <summary>Tesis odası (aşama 7): kurulu pusu hatları, kurulduğu kareden hattın son karesine (hat boşsa yönündeki ilk kare:
            /// kısa saplama); live false: sahibi tahtada değil (ateşlenmez, soluk). Örnek tahtada boş.</summary>
            public List<(int fx, int fy, int tx, int ty, bool live)> Ambush = new List<(int, int, int, int, bool)>();
            /// <summary>Tesis odası: yerdeki yükün karesi (y*8+x); yoksa −1.</summary>
            public int Cargo = -1;
            /// <summary>Hamle kipinde odak karesi (sürüklenecek gövde, iki kişilik iş; y*8+x); yoksa −1.</summary>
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
        [Tooltip("Pafta kayarken karolar, parçalar ve işaretlerle birlikte kayan sahne nesneleri (tahtanın tabanı; tesis sürüm 10). Dünya uzayında, tahtanın yönünde kayar.")]
        [SerializeField] Transform[] slideWith;
        [Header("Masa maketi / dünya etiketleri")]
        [SerializeField] Material ghostMaterial;
        [SerializeField] TMP_FontAsset handFont;
        [SerializeField] Material handLabelMaterial;
        [Tooltip("Dünya kâğıtları için TMP Overlay shader'ı; player build'de shader referansını korur.")]
        [SerializeField] Shader worldLabelShader;
        [Tooltip("Sade tahta: ekran etiket prefab'ı atanırsa can sayıları yerine noktalar çizilir.")]
        [SerializeField] RaidScreenLabel screenLabelPrefab;
        [SerializeField] Canvas screenLabelCanvas;
        /// <summary>Sonuç kartında (S7) tahtanın etiketleri ve bayrakları gizli: karartılmış tahtada yalnız spot.</summary>
        public bool LabelsHidden
        {
            get => screenLabelCanvas != null && !screenLabelCanvas.enabled;
            set { if (screenLabelCanvas != null && screenLabelCanvas.enabled == value) screenLabelCanvas.enabled = !value; }
        }
        [SerializeField] Color spentPaperColor = new Color(.914f, .867f, .776f);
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
        [Header("Pafta kayması (tesis baskınında oda geçişi)")]
        [Tooltip("Biten paftanın çıkışı ya da yeni paftanın gelişi (saniye; ölçeksiz zaman).")]
        [SerializeField, Min(0.05f)] float slideSeconds = 0.45f;
        [Tooltip("Kaymanın en kısa uzaklığı (tahta birimi, kare = 1); pafta kameranın görüşünden çıkana dek uzar.")]
        [SerializeField, Min(0)] float slideDistance = 14f;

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
        /// <summary>Kaynak kolunun çizildiği yükseklik: kaidenin döner tablasının tepesi (WeldArmBase.prefab bu yükseklikte biter).</summary>
        public const float WeldArmHeight = 0.3f;
        public static Vector3 W(float x, float y) => new Vector3(x - 3.5f, TileTop, 3.5f - y);
        static int Key(int x, int y) => y * Baskin.N + x;

        readonly Dictionary<int, RaidPiece> units = new Dictionary<int, RaidPiece>();
        readonly Dictionary<int, RaidPiece> objects = new Dictionary<int, RaidPiece>();
        readonly Dictionary<int, GameObject> rubble = new Dictionary<int, GameObject>();
        readonly Renderer[] tint = new Renderer[64];
        readonly GameObject[] frames = new GameObject[64];
        readonly GameObject[] spawnMarks = new GameObject[64];
        readonly GameObject[] modelMoves = new GameObject[64], modelHits = new GameObject[64], modelClones = new GameObject[64];
        public GameObject EntryDoor { get; private set; }
        /// <summary>Tesis odasının ileri geçidindeki kapı modeli (girişin kapısıyla aynı parça); örnek tahtada ve ileri geçidi
        /// olmayan odada (hedef) null.</summary>
        public GameObject ForwardDoor { get; private set; }
        /// <summary>Duvar kareleri ve vurgulu kareler (yürüme, hedef): tıklamanın hangi kareye düşeceği.</summary>
        readonly bool[] walls = new bool[64];
        /// <summary>Karo nesneleri ve türleri: Madenci duvarı yıkınca (ya da geri alınınca) karo durumdan yeniden kurulur.</summary>
        readonly GameObject[] tileObjects = new GameObject[64];
        readonly string[] tileKinds = new string[64];
        /// <summary>Karoların giydirmesi (duvar ve kanal prefab'larında; zeminde null): komşu maskesi <see cref="RaidTileMask"/>'tan.</summary>
        readonly RaidTileSkin[] tileSkins = new RaidTileSkin[64];
        readonly GameObject[] smokeClouds = new GameObject[64];
        readonly Dictionary<int, GameObject> breaches = new Dictionary<int, GameObject>();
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
        readonly Dictionary<int, RaidWorldLabel> orderLabels = new Dictionary<int, RaidWorldLabel>(), stateLabels = new Dictionary<int, RaidWorldLabel>();
        readonly Dictionary<int, GameObject> flagPins = new Dictionary<int, GameObject>();
        readonly Dictionary<int, RaidArrow> downMarks = new Dictionary<int, RaidArrow>();
        readonly List<RaidWorldLabel> paperLabels = new List<RaidWorldLabel>();
        readonly List<RaidWorldLabel[]> labelGroups = new List<RaidWorldLabel[]>();
        readonly List<Rect> occupiedLabels = new List<Rect>(), labelKeepOuts = new List<Rect>(), keepOutsRead = new List<Rect>();
        /// <summary>HUD panellerinin ekran dikdörtgenlerini (piksel, sol alt köken) listeye ekler; etiketler bu alanların dışına itilir. Boşsa yalnız birbirinden kaçarlar.</summary>
        public Action<List<Rect>> LabelKeepOuts;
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
        RaidArrow selectionFrame;
        Renderer selectionFill;
        RaidArrow activeIntentHighlight;
        GameObject hoverFrame;
        readonly List<RaidArrow> arrows = new List<RaidArrow>();
        readonly List<RaidArrow> previewArrows = new List<RaidArrow>();
        readonly List<GameObject> ghosts = new List<GameObject>();
        // ---------- Tesis hamleleri (aşama 7): pusu hatları, yerdeki yük, odak çerçevesi, hamle önizlemesinin çizgileri ve hayaletleri.
        // Örnek tahtada Marks'ın bu alanları boş: havuzlar hiç kurulmaz, odak gizli kalır.
        readonly List<RaidArrow> ambushLines = new List<RaidArrow>();
        readonly List<RaidArrow> previewStrokes = new List<RaidArrow>();
        readonly List<GameObject> previewGhosts = new List<GameObject>();
        int previewStrokesUsed;
        GameObject cargoPiece, focusFrame;
        // ---------- Tesis ekipmanı (aşama 9): aygıt hatları, yem yolları, havlama erimi ve önizlemenin erimi; karo süsleri (kepenk,
        // sandık nişi, tutuş krikosu). Örnek tahtada alanlar boş, süs hücresi yok: havuzlar hiç kurulmaz.
        readonly List<RaidArrow> deviceLines = new List<RaidArrow>(), decoyLines = new List<RaidArrow>();
        readonly Renderer[] barkFills = new Renderer[64], previewAreaFills = new Renderer[64];
        /// <summary>Karo süsleri: kare anahtarı → (tür, nesne). Tür değişince yeniden kurulur, karo kalkınca silinir.</summary>
        readonly Dictionary<int, (string kind, GameObject go)> decor = new Dictionary<int, (string, GameObject)>();
        /// <summary>Tutsak yönüne çevrilmiş makine parçaları (bırakılınca makine yönüne döner).</summary>
        readonly HashSet<int> capturedYaw = new HashSet<int>();
        MaterialPropertyBlock mpb;
        (int x, int y)? hover;
        int buildVersion;
        int layoutWidth, layoutHeight;
        Vector3 layoutCameraPosition;
        Quaternion layoutCameraRotation;
        float layoutCameraSize;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int MainColor = Shader.PropertyToID("_Color");
        float PixelWorld => (cam != null ? Mathf.Max(0.001f, 2 * cam.orthographicSize / Mathf.Max(1, cam.pixelHeight) * Mathf.Min(cam.pixelWidth / 1920f, cam.pixelHeight / 1080f)) : 0.0113f) * markScale;
        static Color Alpha(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);
        static readonly Vector2[] LabelDirections =
        {
            Vector2.up, Vector2.right, Vector2.left, Vector2.down,
            new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1)
        };

        // ------------------------------------------------------------------ kurulum
        public void Build(Baskin.BState B)
        {
            buildVersion++;
            // Pafta çevrilirken (kökler dönük) kurulan parçalar dünya konumuyla yerleşir: önce kökler dinlenme pozuna döner.
            // Örnek tahtada kökler hiç dönmez; bu çağrı dinlenme pozunu yeniden yazar, hiçbir şeyi değiştirmez.
            ResetPagePose();
            StopAllCoroutines(); Busy = false; hover = null;
            ReleaseEffectMeshes();
            mpb ??= new MaterialPropertyBlock();
            Clear(tilesRoot); Clear(piecesRoot); Clear(marksRoot);
            units.Clear(); objects.Clear(); rubble.Clear(); arrows.Clear(); previewArrows.Clear(); ghosts.Clear(); labelGroups.Clear();
            hpLabels.Clear(); orderLabels.Clear(); stateLabels.Clear(); paperLabels.Clear(); shownIntents.Clear(); intentArrowByUnit.Clear(); flagPins.Clear(); downMarks.Clear();
            arrowShadows.Clear(); extraArrows.Clear(); woke.Clear(); wokeStamped.Clear(); foreach (var b in badgeLabels) if (b != null) Kill(b.gameObject); badgeLabels.Clear();
            breaches.Clear(); foreach (var l in smokeLabels) if (l != null) Kill(l.gameObject); smokeLabels.Clear(); Array.Clear(smokeClouds, 0, 64);
            foreach (var l in noteLabels) if (l != null) Kill(l.gameObject); noteLabels.Clear();
            // Tesis hamlelerinin havuzları marksRoot ve piecesRoot altında: kökler temizlendi, başvurular da sıfırlanır
            ambushLines.Clear(); previewStrokes.Clear(); previewGhosts.Clear(); previewStrokesUsed = 0; cargoPiece = null; movePathArrow = null; movePathShown.Clear();
            deviceLines.Clear(); decoyLines.Clear(); Array.Clear(barkFills, 0, 64); Array.Clear(previewAreaFills, 0, 64); decor.Clear(); capturedYaw.Clear();
            hazardFills.Clear(); hazardMarks.Clear(); hazardStrokes.Clear(); hazardPulse.Clear(); hazardShown.Clear(); holdPiece = null;
            foreach (var l in hazardLabels) if (l != null) Kill(l.gameObject); hazardLabels.Clear();
            for (int y = 0; y < Baskin.N; y++)
            for (int x = 0; x < Baskin.N; x++)
            {
                var c = Baskin.CellAt(B, x, y);
                int k = Key(x, y);
                BuildTile(x, y, c.T);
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
            // Kapı modelleri geçidin kenarında, tahtaya bakar (tesis sürüm 10: oda döndürülebilir, giriş her kenarda olabilir; geçit ile
            // sonraki odanın girişi simetrik). Kenar karelerden; FromToRotation zıt vektörde ters dönebileceği için açık yaw tablosu.
            EntryDoor = null;
            builtGates = new List<IReadOnlyList<Baskin.Pt>> { new List<Baskin.Pt>(B.Exits) };
            if (B.Room != null) builtGates.Add(B.Room.Forward);
            if (Kit != null && Kit.entryDoor != null && B.Exits.Count > 0 && DoorPose(B.Exits) is (Vector3 entryAt, float entryYaw))
                EntryDoor = Instantiate(Kit.entryDoor, entryAt, Quaternion.Euler(0, entryYaw, 0), piecesRoot);
            ForwardDoor = null;
            // Tesis odasının ileri geçidi (yalnız Room != null; örnek tahtada hiç kurulmaz): girişin kapı modeli
            if (B.Room != null && B.Room.Forward.Count > 0 && Kit != null && Kit.entryDoor != null && DoorPose(B.Room.Forward) is (Vector3 at, float yaw))
            {
                ForwardDoor = Instantiate(Kit.entryDoor, at, Quaternion.Euler(0, yaw, 0), piecesRoot);
                ForwardDoor.name = "Forward door";
            }
            // Karo giydirme bütün karolar kurulduktan sonra: maske komşulara bakar (durumdan; lastState ilk kurulumda yok)
            for (int k = 0; k < 64; k++) SkinTile(B, k);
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
            BuildCoordinates();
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

        void OnDisable() { buildVersion++; StopAllCoroutines(); Busy = false; ResetPagePose(); }

        // ------------------------------------------------------------------ pafta kayması (tesis baskını)
        /// <summary>Pafta kayıyor (çıkıyor ya da geliyor): köprü etiketleri gizler. Örnek tahtada hep false.</summary>
        public bool Turning { get; private set; }
        Vector3[] pageRestPositions; Quaternion[] pageRestRotations;
        /// <summary>Tahtayla kayan sahne nesnelerinin dinlenme pozu (dünya; ilk <see cref="SetPagePose"/>'ta okunur).</summary>
        Vector3[] slideRestPositions;
        Transform[] PageRoots => new[] { tilesRoot, piecesRoot, marksRoot };
        /// <summary>Kaymanın o anki kayması (tahta yerel uzayında; dinlenmede sıfır). Testler okur.</summary>
        public Vector3 PageOffset { get; private set; }

        /// <summary>Kenardaki geçidin kapı modelinin yeri ve yaw'ı (batı 0, doğu 180, kuzey 90, güney 270); kenarda değilse null.</summary>
        static (Vector3 at, float yaw)? DoorPose(IReadOnlyList<Baskin.Pt> gate)
        {
            if (gate == null || gate.Count == 0) return null;
            float midX = (float)gate.Average(p => p.X), midY = (float)gate.Average(p => p.Y);
            if (gate.All(g => g.X == 0)) return (W(-.65f, midY), 0f);
            if (gate.All(g => g.X == Baskin.N - 1)) return (W(Baskin.N - 1 + .65f, midY), 180f);
            if (gate.All(g => g.Y == 0)) return (W(midX, -.65f), 90f);
            if (gate.All(g => g.Y == Baskin.N - 1)) return (W(midX, Baskin.N - 1 + .65f), 270f);
            return null;
        }

        /// <summary>
        /// Geçidin yönü, tahta yerel uzayında: doğu sütunu +x, batı sütunu −x, kuzey satırı (y = 0) +z, güney satırı −z; geçit yoksa
        /// sıfır. Oda geçişinde biten pafta bunun tersine gider, yeni pafta bu yönden gelir.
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

        /// <summary>Karolar, parçalar ve işaretler dinlenme pozundan <paramref name="offset"/> kadar kaymış (sıfır: dinlenme pozu).
        /// Dinlenme pozu ilk çağrıda okunur (sahnede kökler birim pozdadır).</summary>
        void SetPagePose(Vector3 offset)
        {
            var roots = PageRoots;
            if (pageRestPositions == null)
            {
                pageRestPositions = new Vector3[roots.Length]; pageRestRotations = new Quaternion[roots.Length];
                for (int i = 0; i < roots.Length; i++)
                    if (roots[i] != null) { pageRestPositions[i] = roots[i].localPosition; pageRestRotations[i] = roots[i].localRotation; }
                    else pageRestRotations[i] = Quaternion.identity;
            }
            PageOffset = offset;
            for (int i = 0; i < roots.Length; i++)
                if (roots[i] != null) roots[i].SetLocalPositionAndRotation(pageRestPositions[i] + offset, pageRestRotations[i]);
            // Tahtanın tabanı da üstündekilerle birlikte gider ve gelir (geliştirici, 2026-11-24)
            if (slideWith == null) return;
            if (slideRestPositions == null || slideRestPositions.Length != slideWith.Length)
            {
                slideRestPositions = new Vector3[slideWith.Length];
                for (int i = 0; i < slideWith.Length; i++) if (slideWith[i] != null) slideRestPositions[i] = slideWith[i].position;
            }
            var world = transform.TransformVector(offset);
            for (int i = 0; i < slideWith.Length; i++)
                if (slideWith[i] != null) slideWith[i].position = slideRestPositions[i] + world;
        }

        /// <summary>Tahtayla kayan sahne nesneleri (testler).</summary>
        public IReadOnlyList<Transform> SlideWith => slideWith ?? System.Array.Empty<Transform>();

        /// <summary>Kökler dinlenme pozunda, kayma bitti (Build ve OnDisable da çağırır; yarıda kalan kayma tahtayı kaymış bırakmaz).</summary>
        public void ResetPagePose() { SetPagePose(Vector3.zero); Turning = false; }

        /// <summary>
        /// Kaymanın uzaklığı (<paramref name="dir"/> yönünde, tahta birimi): ayardaki değerden başlayarak paftanın ve tabanının sınırları
        /// (kapılar ve taban dahil, ±5,5 kare, yükseklik −0,3–1,5) kameranın görüşünden tümüyle çıkana dek büyür. Kamera eğik ve 45° dönük olduğu için bir eksen boyunca
        /// kayma ekranda daha kısa görünür; uzaklık bu yüzden kameradan hesaplanır.
        /// </summary>
        float SlideDistance(Vector3 dir)
        {
            float d = Mathf.Max(1f, slideDistance);
            if (cam == null) return d;
            for (int guard = 0; guard < 60 && Visible(dir * d); guard++) d += 1f;
            return d;
        }

        bool Visible(Vector3 offset)
        {
            for (int i = 0; i < 8; i++)
            {
                var local = new Vector3((i & 1) == 0 ? -5.5f : 5.5f, (i & 2) == 0 ? -0.3f : 1.5f, (i & 4) == 0 ? -5.5f : 5.5f) + offset;
                var v = cam.WorldToViewportPoint(transform.TransformPoint(local));
                if (v.z > 0 && v.x > -0.02f && v.x < 1.02f && v.y > -0.02f && v.y < 1.02f) return true;
            }
            // Köşeler dışarıda ama pafta görüşü kaplıyor olabilir: merkez de dışarıda olmalı
            var c = cam.WorldToViewportPoint(transform.TransformPoint(offset));
            return c.z > 0 && c.x > 0 && c.x < 1 && c.y > 0 && c.y < 1;
        }

        /// <summary>
        /// Biten oda paftası <paramref name="gateDir"/>'in tersine kayarak çıkar (tesis baskınında oda geçişi; yalnız köprünün oda
        /// zinciri çağırır, örnek tahtada hiç çalışmaz). Girdi kilitli kalır (Busy true): sıradaki <see cref="Build"/> sıfırlar,
        /// ardından <see cref="PageIn"/> yeni paftayı geçidin yönünden getirir. Yön sıfırsa batıya kayar.
        /// </summary>
        public IEnumerator PageOut(Vector3 gateDir)
        {
            int version = buildVersion;
            Busy = Turning = true;
            LabelsHidden = true;
            if (hoverFrame != null) hoverFrame.SetActive(false);
            ClearPreview();
            var back = -(gateDir == Vector3.zero ? Vector3.right : gateDir.normalized);
            var to = back * SlideDistance(back);
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / slideSeconds)
            {
                if (version != buildVersion) yield break;
                SetPagePose(to * (t * t));
                yield return null;
            }
            if (version != buildVersion) yield break;
            SetPagePose(to);
        }

        /// <summary>Yeni oda paftası (Build'den hemen sonra) <paramref name="gateDir"/> yönünden kayarak gelir; bitince girdi açılır.</summary>
        public IEnumerator PageIn(Vector3 gateDir)
        {
            int version = buildVersion;
            Busy = Turning = true;
            var dir = gateDir == Vector3.zero ? Vector3.right : gateDir.normalized;
            var from = dir * SlideDistance(dir);
            SetPagePose(from);
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / slideSeconds)
            {
                if (version != buildVersion) yield break;
                SetPagePose(from * (1 - Ease(t)));
                yield return null;
            }
            if (version != buildVersion) yield break;
            ResetPagePose();
            Busy = false;
        }
        void OnDestroy() { ReleaseEffectMeshes(); }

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
            labelGroups.Clear();
            foreach (var label in hpLabels.Values) label.gameObject.SetActive(false);
            foreach (var label in orderLabels.Values) label.gameObject.SetActive(false);
            foreach (var label in stateLabels.Values) label.gameObject.SetActive(false);
            foreach (var pin in flagPins.Values) pin.SetActive(false);
            foreach (var mark in downMarks.Values) mark.gameObject.SetActive(false);
            shownIntents.Clear();
            intentArrowByUnit.Clear();
            activeIntentHighlight.gameObject.SetActive(false);
            // Niyetler Core'un görünüm API'sinden (Baskin.Intents) okunur.
            foreach (var intent in Baskin.Intents(B)) shownIntents[intent.Unit] = intent;
            // Karolar: yıkılan duvar zemine döner, geri alınan duvar yeniden kurulur; yıkık duvarın yerinde alçak moloz. Değişen
            // karonun 3 × 3 komşuluğu yeniden giydirilir (köprü 4 komşuya, ayrık blok 8 komşuya bakar)
            List<int> rebuilt = null;
            for (int k = 0; k < 64; k++)
            {
                string kind = Baskin.CellAt(B, k % Baskin.N, k / Baskin.N).T;
                if (tileKinds[k] != kind) { BuildTile(k % Baskin.N, k / Baskin.N, kind); (rebuilt ??= new List<int>()).Add(k); }
            }
            if (rebuilt != null) foreach (var k in rebuilt) SkinAround(B, k);
            var broken = new HashSet<int>(B.Rubble.Select(p => Key(p.X, p.Y)));
            foreach (var k in breaches.Keys.Where(k => !broken.Contains(k) || walls[k]).ToList()) { if (breaches[k] != null) Kill(breaches[k]); breaches.Remove(k); }
            // Gedik molozu kitin malzemesinden (alçak, karenin içinde, süs); kitin molozu yoksa kırık dolap enkazı basık
            var breachRubble = lib.BreachRubble(Kit, out var breachScale);
            foreach (var k in broken)
                if (!walls[k] && !breaches.ContainsKey(k) && breachRubble != null)
                {
                    var debris = Instantiate(breachRubble, W(k % Baskin.N, k / Baskin.N), Quaternion.Euler(0, lib.BreachRubbleYaw(Kit,k), 0), piecesRoot);
                    debris.name = "Breach rubble"; debris.transform.localScale = breachScale;
                    foreach (var col in debris.GetComponentsInChildren<Collider>()) Kill(col);
                    breaches[k] = debris;
                }
            // Sis bulutları: canlı sis koyu, önizlemedeki sis soluk
            int smokeLabelsUsed = 0;
            for (int k = 0; k < 64; k++)
            {
                bool live = m.Smoke.Contains(k), ghost = !live && m.SmokePreview.Contains(k);
                if (!live && !ghost) { if (smokeClouds[k] != null) smokeClouds[k].SetActive(false); continue; }
                SmokeCloud(k, live ? 1f : 0.5f);
                if (!live) continue;
                if (smokeLabelsUsed == smokeLabels.Count) smokeLabels.Add(NewPaperLabel("Smoke tag", 14));
                var tag = smokeLabels[smokeLabelsUsed++];
                tag.SetAnchor(W(k % Baskin.N, k / Baskin.N) + Vector3.up * 0.75f);
                tag.Show(Loc.T("SİS"), graphiteColor, graphiteColor);
                labelGroups.Add(new[] { tag });
            }
            for (int i = smokeLabelsUsed; i < smokeLabels.Count; i++) smokeLabels[i].gameObject.SetActive(false);
            // Tesis odasının kâğıt etiketleri (geçit, kapıdakiler, menfez, kepenk): örnek tahtada Notes boş, havuz hiç kurulmaz
            int notesUsed = 0;
            foreach (var (key, text) in m.Notes)
            {
                if (key < 0 || key >= 64 || string.IsNullOrEmpty(text)) continue;
                if (notesUsed == noteLabels.Count) noteLabels.Add(NewPaperLabel("Note tag", 14));
                var note = noteLabels[notesUsed++];
                note.SetAnchor(W(key % Baskin.N, key / Baskin.N) + Vector3.up * (walls[key] ? WallTop + 0.75f : 0.75f));
                note.Show(text, graphiteColor, graphiteColor);
                labelGroups.Add(new[] { note });
            }
            for (int i = notesUsed; i < noteLabels.Count; i++) noteLabels[i].gameObject.SetActive(false);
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
                    if (piece == null || piece.Kind != o.K)
                    {
                        if (piece != null) Kill(piece.gameObject);
                        piece = NewObjectPiece(o.K, x, y, loot);
                        piece.Kind = o.K; piece.X = x; piece.Y = y; piece.name = $"{o.K} {x},{y}";
                        objects[k] = piece;
                    }
                    // Uçuş canlandırması tüpü gizler; durum tüpü hâlâ tutuyorsa yerine döner
                    if (!piece.gameObject.activeSelf) { piece.transform.SetPositionAndRotation(W(x, y), Quaternion.identity); piece.gameObject.SetActive(true); }
                    piece.SetHp(o.Hp, o.Max);
                    piece.SetWorldLabelsVisible(false);
                    // Basınçlı tüp ve kaynak kolu hasar almaz: can etiketi yok
                    if (o.K != "tup" && o.K != "kol" && !(o.K == "varil" && B.Ev?.Id == "varil") && !(o.K == "kereste" && B.Ev?.Id == "kereste") && (screenLabelPrefab == null || (o.K != "civ" && o.K != "cool")))
                    {
                        var tag = PieceLabel(hpLabels, -k - 1, "Object HP");
                        // Revizyon 2 · S6: nesnenin etiketi tepe noktasının 28 px üstünde
                        tag.SetAnchor(W(x, y) + Vector3.up * piece.VisualHeight + cam.transform.up * (PixelWorld * 28));
                        // İkmal sandığı tehdit değil, açılacak şey: etiketi koyu mürekkep; EMP ona da işlemez (zırh işareti kalır)
                        bool crate = loot && Baskin.IsTarget(o.K) && lib.lootCrate != null;
                        var ink = crate ? graphiteColor : Baskin.IsTarget(o.K) || o.K == "spawner" ? lib.threat : graphiteColor;
                        // Tesis donanımı (pano, anten, vana; yalnız tesis odalarında) etiketinde adını taşır; öbür nesnelerde null
                        string device = Baskin.IsDevice(o.K) ? DeviceTag(o.K) : o.K == Baskin.RelayKind ? Loc.T("RÖLE") : null;
                        if (screenLabelPrefab != null) tag.ShowHealth(o.Hp, o.Max, ink, Baskin.IsTarget(o.K), o.K == "node" || o.K == "core", null, crate ? graphiteColor : lib.threat, device);
                        else tag.Show(device == null ? Loc.F("{0}/{1}", o.Hp, o.Max) : Loc.F("{0} {1}/{2}", device, o.Hp, o.Max), ink, ink);
                        labelGroups.Add(new[] { tag });
                    }
                    if (rubble.TryGetValue(k, out var rb)) { Kill(rb); rubble.Remove(k); }
                }
                else if (piece != null)
                {
                    Kill(piece.gameObject); objects.Remove(k);
                    // Açılan ikmal sandığı (Teknisyen aldı) açık sandık olarak kalır; uçan (ya da çarpılıp kırılan) basınçlı tüp yerinde
                    // enkaz bırakmaz; kırılan tavan enkazı zaten molozdu, dağılır (yerine dolap enkazı konmaz)
                    if (loot && (B.Carrier != 0 || B.CargoX >= 0) && Baskin.IsTarget(piece.Kind) && lib.lootCrateOpen != null && !rubble.ContainsKey(k))
                        rubble[k] = Instantiate(lib.lootCrateOpen, W(x, y), Quaternion.identity, piecesRoot);
                    // Tesis aşama 9: kırılan engel (tel, kalas, hurda) yok olur; yerine dolap enkazı konmaz
                    else if (piece.Kind != "tup" && piece.Kind != "varil" && piece.Kind != "kereste" && piece.Kind != "enkaz" && !Baskin.IsBarrier(piece.Kind) && lib.rubble != null && !rubble.ContainsKey(k))
                        rubble[k] = Instantiate(lib.rubble, W(x, y), Quaternion.Euler(0, (x * 37 + y * 53) % 360, 0), piecesRoot);
                }
                else if (m.Rubble.Contains(k) && lib.rubble != null && !rubble.ContainsKey(k))
                    rubble[k] = Instantiate(lib.rubble, W(x, y), Quaternion.identity, piecesRoot);
            }
            // Birimler
            var alive = new HashSet<int>();
            foreach (var u in B.Units)
            {
                // Düşen ekip kartları yerinde kalır; Core.UnitAt onları yürüyüş ve atıştan zaten çıkarır. Kaçışta tahliye
                // edilen uzman tahtadan kalkar; tesis odasında kapıya giren de (AtGate yalnız Room != null iken kurulur; geri
                // alınınca parça yeniden kurulur). Son nefes (Unit.Breath; oda biterken ekiple giden gövde, yalnız tesiste) de kalkar.
                // Tesis aşama 9: düşen köpek, kırılan aygıt ve düşen tutsak da kalkar (yalnız uzmanın gövdesi yatar; örnek tahtada aynı)
                // Tesis aşama 12: Katar'ın kenarından düşen ekip üyesi (Overboard) tahtada yatmaz (gövde değil); geri alınınca parça yeniden kurulur
                // Tesis sürüm 10: süre dolarken kapıya varamayıp geri çekilen uzman (Withdrew) da kalkar
                if (u.Out || u.AtGate || u.Breath || u.Overboard || u.Withdrew || (u.Dead && !Baskin.IsSpecialist(u))) continue;
                alive.Add(u.Id);
                if (!units.TryGetValue(u.Id, out var p) || p == null)
                {
                    p = NewUnitPiece(u);
                    units[u.Id] = p;
                }
                // Tesis aşama 9: aygıtın yönü (Dir) ve tutsağın ekip yönü her eşitlemede (kurulumdan sonra değişebilir)
                FaceUnit(u, p);
                // Yük asansörünün kabinindeki birim tahtada değil: parçası havuzda gizli bekler (kabin inince yeniden görünür),
                // etiketleri yukarıda zaten gizlendi
                if (u.Cab) { p.gameObject.SetActive(false); continue; }
                p.X = u.X; p.Y = u.Y;
                p.gameObject.SetActive(true);
                p.transform.position = W(u.X, u.Y);
                p.SetHp(u.Hp, u.Max);
                p.SetSelected(false);
                p.SetSpent(m.Spent.Contains(u.Id));
                p.SetDown(u.Dead);
                p.SetPlate(!u.Dead && u.Armor > 0);
                p.SetWorldLabelsVisible(false);
                string letter = u.Type switch { "tek" => "T", "emp" => "E", "ana" => "A", "dron" => "D", _ => "B" };
                var hpTag = PieceLabel(hpLabels, u.Id, "Unit HP");
                // Revizyon 2 · S6: uzmanın ve robotun etiketi altlığın önünde (u − 0,24, v + 0,24); robotta tür işareti + zırh
                hpTag.SetAnchor(W(u.X, u.Y) + new Vector3(-0.24f, 0.02f, -0.24f));
                // Tesis aşama 9: uzman olmayan ekip biriminin etiketi köprünün adıyla (aygıtta kalan tur, tutsakta kalan tur; son turda
                // kırmızı); tutsak makinenin tür işaretini korur
                bool tagged = m.Tags.TryGetValue(u.Id, out var unitTag) && !string.IsNullOrEmpty(unitTag.text);
                var hpInk = u.Side == 'e' || u.Dead || tagged && unitTag.urgent ? lib.threat : graphiteColor;
                if (screenLabelPrefab != null)
                {
                    hpTag.SetPaperColor(m.Spent.Contains(u.Id) ? spentPaperColor : paperColor);
                    hpTag.ShowHealth(u.Dead ? 0 : u.Hp, u.Max, hpInk, false, !u.Dead && u.Armor > 0, u.Side == 'e' || Baskin.IsCaptive(u) ? lib.Glyph(u.Type) : null, lib.threat,
                        tagged ? unitTag.text : u.Side == 'p' ? u.PersonName : null);
                }
                else hpTag.Show(Loc.F("{0} {1}/{2}", letter, u.Dead ? 0 : u.Hp, u.Max), hpInk, hpInk);
                bool justWoke = u.Side == 'e' && !u.Dead && woke.TryGetValue(u.Id, out int wokeTurn) && B.Turn == wokeTurn;
                RaidWorldLabel wokeLabel = null;
                if (justWoke)
                {
                    // UYANDI: robotun tepesinde, sıra bayrağının hemen altında kırmızı kenarlı kâğıt; bayrakla birlikte yerleşir
                    wokeLabel = PieceLabel(stateLabels, u.Id, "Unit state", 14);
                    wokeLabel.SetAnchor(W(u.X, u.Y) + Vector3.up * p.VisualHeight + cam.transform.up * (PixelWorld * 22));
                    // Tesis aşama 11: savunmada makine uyanmaz, dalgayla ya da terk edilen odadan gelir: GELDİ
                    wokeLabel.Show(Baskin.IsDefense(B) ? Loc.T("GELDİ") : Loc.T("UYANDI"), lib.threat, lib.threat);
                    if (wokeStamped.Add(u.Id)) wokeLabel.Stamp(wakeStampSeconds);
                    labelGroups.Add(new[] { hpTag });
                }
                else if (u.Dead || m.Spent.Contains(u.Id) || u.Locked || u.Frozen || u.Id == m.Carrier)
                {
                    var state = PieceLabel(stateLabels, u.Id, "Unit state", 14);
                    state.SetAnchor(hpTag.transform.position - cam.transform.up * 0.30f);
                    // Kriyo hattında donan birim yürüyemez (kilit gibi); kenarı buz renginde
                    bool frozen = !u.Dead && !u.Locked && u.Frozen;
                    state.Show(u.Left ? Loc.T("ÇIKAMADI") : u.Dead ? Loc.T("DÜŞTÜ") : u.Locked ? Loc.T("KİLİTLİ") : frozen ? Loc.T("DONDU") : u.Id == m.Carrier ? Loc.T("YÜKLÜ") : Loc.T("TUR BİTTİ"), hpInk, frozen ? lib.hazardFreeze : hpInk);
                    labelGroups.Add(new[] { hpTag, state });
                }
                else labelGroups.Add(new[] { hpTag });
                if (u.Dead)
                {
                    if (!downMarks.TryGetValue(u.Id, out var mark)) { mark = Mark("Down graphite cross", W(u.X, u.Y), 0.10f); downMarks[u.Id] = mark; }
                    mark.transform.position = W(u.X, u.Y) + Vector3.up * 0.11f;
                    mark.SetLines(new List<(Vector3, Vector3)> { (new Vector3(-0.25f, 0, -0.25f), new Vector3(0.25f, 0, 0.25f)), (new Vector3(-0.25f, 0, 0.25f), new Vector3(0.25f, 0, -0.25f)) }, lib.threat, PixelWorld * 2.8f);
                    mark.gameObject.SetActive(true);
                }
                if (shownIntents.TryGetValue(u.Id, out var intent))
                {
                    var order = PieceLabel(orderLabels, u.Id, "Order flag", 20);
                    // Bayrak robotun tepe noktasından 34 px iğneyle, sağa açılır (kâğıt 30 × 28)
                    order.SetAnchor(W(u.X, u.Y) + Vector3.up * p.VisualHeight + cam.transform.up * (PixelWorld * (34 + 14)) + cam.transform.right * (PixelWorld * 15));
                    string kind = intent.Kind == "repair" ? Loc.T("ONARIM") : intent.Kind == "shoot" ? Loc.T("ATEŞ") : Loc.T("VURUŞ");
                    Color border = lib.threat;
                    border.a = 1;
                    order.SetOpacity(1);
                    order.SetPaperColor(paperColor);
                    if (screenLabelPrefab != null) order.ShowFlag(intent.Order.ToString(), lib.threat, border);
                    else order.Show(Loc.F("{0} {1}", intent.Order, kind), lib.threat, border, false);
                    labelGroups.Add(wokeLabel != null ? new[] { order, wokeLabel } : new[] { order });
                }
                else if (wokeLabel != null) labelGroups.Add(new[] { wokeLabel });
            }
            foreach (var id in units.Keys.Where(id => !alive.Contains(id)).ToList()) { if (units[id] != null) Kill(units[id].gameObject); units.Remove(id); }

            // Karo vurguları
            for (int k = 0; k < 64; k++)
            {
                Color c = default; bool on = false;
                if (m.Moves.Contains(k)) { c = lib.move; on = true; }
                if (m.Danger.Contains(k)) { c = Alpha(lib.threat, 0.12f); on = true; }
                else if (m.Heal.Contains(k)) { c = lib.heal; on = true; }
                else if (m.Targets.Contains(k) && !on) { c = Alpha(lib.target, 0.10f); on = true; }
                tint[k].enabled = on;
                if (on) SetColor(tint[k], c);
                frames[k].SetActive(m.Targets.Contains(k));
                // Duvar karesindeki hedef (Madenci'nin dinamiti) bloğun üstünde çizilir
                var tile = W(k % Baskin.N, k / Baskin.N);
                frames[k].transform.position = tile + Vector3.up * (walls[k] ? WallTop + 0.01f : 0.03f);
                tint[k].transform.position = tile + Vector3.up * (walls[k] ? WallTop : 0.02f);
                moveFrames[k].gameObject.SetActive(m.Moves.Contains(k));
                moveHatches[k].gameObject.SetActive(modelMoves[k] == null && m.Moves.Contains(k) && !m.Danger.Contains(k));
                if (modelMoves[k] != null) modelMoves[k].SetActive(m.Moves.Contains(k) && !m.Danger.Contains(k));
                bool hit = m.Danger.Contains(k);
                dangerFrames[k].gameObject.SetActive(hit);
                dangerHatches[k].gameObject.SetActive(hit && modelHits[k] == null);
                if (modelHits[k] != null) modelHits[k].SetActive(hit);
                if (hit)
                {
                    dangerFrames[k].SetFrame(0.90f, 0.023f, Alpha(lib.threat, 0.9f), false);
                    dangerHatches[k].SetHatch(0.98f, Alpha(lib.threat, 0.5f), 0.019f, false);
                }
                repairFrames[k].gameObject.SetActive(m.Heal.Contains(k));
                wakeRings[k].gameObject.SetActive(m.Spawns.Contains(k));
                ghostRings[k].gameObject.SetActive(modelClones[k] == null && m.Clones.Contains(k) && !m.Spawns.Contains(k));
                if (modelClones[k] != null) modelClones[k].SetActive(m.Clones.Contains(k) && !m.Spawns.Contains(k));
                exitFrames[k].gameObject.SetActive(m.Exits.Contains(k));
                if (spawnMarks[k] != null) spawnMarks[k].SetActive(m.Spawns.Contains(k));
            }
            var selected = B.Units.FirstOrDefault(u => u.Id == m.Selected && Baskin.OnBoard(u));
            selectionFrame.gameObject.SetActive(selected != null);
            selectionFill.enabled = selected != null;
            if (selected != null)
            {
                selectionFrame.transform.position = W(selected.X, selected.Y) + Vector3.up * 0.045f;
                selectionFill.transform.position = W(selected.X, selected.Y) + Vector3.up * 0.021f;
            }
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
                DrawIntent(arrows[i], intent?.Kind ?? "shoot", a.fx, a.fy, a.tx, a.ty, ref shadowsUsed, ref extrasUsed, ref badgesUsed);
            }
            // Patlama: ok yok; dört komşuya kısa çıkış okları (0,30 → 0,66 birim, uç 12 px)
            foreach (var blast in shownIntents.Values.Where(j => j.Kind == "blast"))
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
            SyncFacility(m);
            SyncGear(B, m);
            // Olay katmanı en son: etiketleri birimlerin ve dolapların etiketlerine yol verir
            SyncHazards(B, m.Hazards);
            LayoutLabels();
        }

        // ------------------------------------------------------------------ tesis hamleleri (aşama 7)
        /// <summary>
        /// Tesis odasının durum işaretleri (<see cref="Marks.Ambush"/>, <see cref="Marks.Cargo"/>, <see cref="Marks.Focus"/>): pusu hatları
        /// yeşil mürekkep kesik kalem (oksuz; sahibi tahtada değilse soluk), yerdeki yük küçük bir sandık parçası (karenin köşesinde; ayakta
        /// birimle üst üste binmez), odak grafit çerçeve. Hat makine evresi boyunca kalır (evrede Sync yok); Core sildikten sonraki Sync'te
        /// kaybolur. Örnek tahtada alanlar boş: hiçbir şey kurulmaz.
        /// </summary>
        void SyncFacility(Marks m)
        {
            int used = 0;
            foreach (var a in m.Ambush)
            {
                if (!InBoard(a.fx, a.fy) || a.fx == a.tx && a.fy == a.ty) continue;
                if (used == ambushLines.Count) ambushLines.Add(NewArrow("Ambush line", lib.tileMarks));
                var line = ambushLines[used++];
                var d = W(a.tx, a.ty) - W(a.fx, a.fy); d.y = 0; d.Normalize();
                line.gameObject.SetActive(true);
                // Kurulduğu karenin yön kenarından hattın son karesinin uzak kenarına
                line.Set(W(a.fx, a.fy) + d * 0.42f + Vector3.up * 0.05f, W(a.tx, a.ty) + d * 0.42f + Vector3.up * 0.05f, Alpha(lib.good, a.live ? 0.95f : 0.35f), true, PixelWorld * 4, 0, 0, false);
            }
            for (int i = used; i < ambushLines.Count; i++) ambushLines[i].gameObject.SetActive(false);
            if (m.Cargo >= 0 && m.Cargo < 64) ShowCargo(m.Cargo);
            else if (cargoPiece != null) cargoPiece.SetActive(false);
            if (focusFrame != null)
            {
                bool focus = m.Focus >= 0 && m.Focus < 64;
                focusFrame.SetActive(focus);
                if (focus) focusFrame.transform.position = W(m.Focus % Baskin.N, m.Focus / Baskin.N) + Vector3.up * (walls[m.Focus] ? WallTop + 0.02f : 0.05f);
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

        // ------------------------------------------------------------------ tesis ekipmanı (aşama 9)
        /// <summary>Birimin parçası: kütüphanenin türü (aygıt ve köpek atanmamışsa yedek piyon ölçekli); ekip 45°, makine −135°.</summary>
        RaidPiece NewUnitPiece(Baskin.Unit u)
        {
            var p = Instantiate(lib.Unit(u.Type), W(u.X, u.Y), Quaternion.Euler(0, u.Side == 'p' ? 45 : -135, 0), piecesRoot);
            if (!lib.HasOwnPiece(u.Type)) p.transform.localScale = lib.FallbackScale(u.Type);
            p.Kind = u.Type; p.name = $"{u.Type} #{u.Id}";
            return p;
        }

        /// <summary>Aygıtın dünya yönü: parçanın burnu (−Z) <see cref="Baskin.Dirs"/> yönüne (0 kuzey +Z, 1 doğu +X, 2 güney, 3 batı).</summary>
        public static float GadgetYaw(int dir) => 180 + 90 * dir;

        /// <summary>
        /// Uzman olmayan ekip biriminin yönü her eşitlemede: aygıt Dir'ine bakar; ele geçirilen makine ekip yönüne (45°) döner, bırakılınca
        /// makine yönüne (−135°) geri döner. Uzmanda ve makinede (örnek tahta dahil) hiçbir şey yapmaz.
        /// </summary>
        void FaceUnit(Baskin.Unit u, RaidPiece p)
        {
            if (Baskin.IsGadget(u)) { if (u.Dir >= 0 && u.Dir < 4) p.transform.rotation = Quaternion.Euler(0, GadgetYaw(u.Dir), 0); return; }
            if (Baskin.IsCaptive(u)) { if (capturedYaw.Add(u.Id)) p.transform.rotation = Quaternion.Euler(0, 45, 0); return; }
            if (capturedYaw.Remove(u.Id)) p.transform.rotation = Quaternion.Euler(0, -135, 0);
        }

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
            PaintArea(barkFills, m.Bark, "Bark range", 0.022f);
            SyncDecor(B);
        }

        /// <summary>Karo boyası (havlama erimi, önizlemenin erimi): yeşil, saydamlık kütüphaneden; tembel havuz.</summary>
        void PaintArea(Renderer[] pool, ICollection<int> keys, string name, float height)
        {
            for (int k = 0; k < 64; k++)
            {
                bool on = keys != null && keys.Contains(k);
                if (!on) { if (pool[k] != null) pool[k].enabled = false; continue; }
                if (pool[k] == null) pool[k] = Flat($"{name} {k % Baskin.N},{k / Baskin.N}", Vector3.zero, 0.94f, lib.highlight).GetComponent<Renderer>();
                pool[k].transform.position = W(k % Baskin.N, k / Baskin.N) + Vector3.up * (walls[k] ? WallTop + height : height);
                SetColor(pool[k], Alpha(lib.good, lib.barkAlpha));
                pool[k].enabled = true;
            }
        }

        GameObject holdPiece;

        /// <summary>
        /// Tesis odasının karo süsleri (yalnız Room != null; örnek tahtada kepenk, niş ve tutuş yok): kapalı kepenk duvar bloğunu saran
        /// kılıf, kalkık kepenk geçişe dik rulo (duvar hattının yönünden), sandık nişi duvarın ilk zemin komşusuna bakan yüzde (Dirs
        /// sırası), tutuş krikosu tutulan karenin tutan uzmana bakan kenarında. Süsler çarpıştırıcısızdır (tıklama karoya düşer).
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
                        else if (c.Crate)
                        {
                            var prefab = B.CrateOpen ? lib.crateNicheOpen : lib.crateNiche;
                            int face = Array.FindIndex(Baskin.Dirs, d => InBoard(x + d[0], y + d[1]) && Baskin.CellAt(B, x + d[0], y + d[1]).T != "wall");
                            if (prefab != null) want[k] = (B.CrateOpen ? "crateNicheOpen" : "crateNiche", prefab, GadgetYaw(face < 0 ? 2 : face));
                        }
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
        public void AddPreviewArea(IEnumerable<int> keys) => PaintArea(previewAreaFills, keys == null ? null : new HashSet<int>(keys), "Preview area", 0.025f);

        /// <summary>Test erişimcisi: çizili aygıt hattı sayısı.</summary>
        public int DeviceLineCount => deviceLines.Count(a => a != null && a.gameObject.activeSelf);
        /// <summary>Olay katmanında görünen bu türden çizim sayısı (aşama 12 testleri: "brink", "tilt", "slide"…; işaret, çizgi ve etiket).</summary>
        public int HazardShownCount(string kind) => hazardShown.Count(s => s.kind == kind && s.go != null && s.go.activeSelf);
        /// <summary>Test erişimcisi: çizili yem yolu parça sayısı.</summary>
        public int DecoyPathSegments => decoyLines.Count(a => a != null && a.gameObject.activeSelf);
        /// <summary>Test erişimcisi: boyalı havlama erimi karesi sayısı.</summary>
        public int BarkTiles => barkFills.Count(r => r != null && r.enabled);
        /// <summary>Test erişimcisi: boyalı önizleme erimi karesi sayısı.</summary>
        public int PreviewAreaTiles => previewAreaFills.Count(r => r != null && r.enabled);
        /// <summary>Test erişimcisi: karedeki süsün türü (shutter, shutterOpen, crateNiche, crateNicheOpen); yoksa null.</summary>
        public string DecorAt(int x, int y) => decor.TryGetValue(Key(x, y), out var d) && d.go != null ? d.kind : null;
        /// <summary>Test erişimcisi: tutuş krikosu görünüyor.</summary>
        public bool HoldJackShown => holdPiece != null && holdPiece.activeSelf;
        /// <summary>Test erişimcisi: birimin parçası (kimlikle); yoksa null.</summary>
        public RaidPiece UnitPiece(int id) => units.TryGetValue(id, out var p) ? p : null;
        /// <summary>Test erişimcisi: karedeki nesnenin parçası; yoksa null.</summary>
        public RaidPiece ObjectPiece(int x, int y) => objects.TryGetValue(Key(x, y), out var p) ? p : null;
        /// <summary>Test erişimcisi: karede dolap enkazı (ya da açık sandık) var mı.</summary>
        public bool RubbleAt(int x, int y) => rubble.TryGetValue(Key(x, y), out var r) && r != null;

        /// <summary>Test erişimcisi: tahtada çizili (etkin) pusu hattı sayısı.</summary>
        public int AmbushLineCount => ambushLines.Count(a => a != null && a.gameObject.activeSelf);
        /// <summary>Test erişimcisi: yerdeki yükün parçası görünüyor.</summary>
        public bool CargoShown => cargoPiece != null && cargoPiece.activeSelf;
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
            var ghost = Ghost(source);
            ghost.name = "Move preview ghost";
            ghost.transform.position = W(x, y);
            ghost.SetActive(true);
            previewGhosts.Add(ghost);
        }

        /// <summary>Tesis aşama 12: hayalet dünya karesinin kesirli konumunda (kenardan düşecek birim: kenarın dışında yarım kare).</summary>
        public void AddPreviewGhostAt(int unitId, float x, float y)
        {
            if (!units.TryGetValue(unitId, out var source) || source == null || !source.gameObject.activeSelf) return;
            var ghost = Ghost(source);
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
            hazardPulse.Clear(); hazardShown.Clear();
            hazardEvent = hv?.Event;
            if (hv != null)
            {
                float px = PixelWorld;
                var rails = new HashSet<int>(hv.Marks.Where(h => h.Kind != null && h.Kind.StartsWith("rail", StringComparison.Ordinal)).Select(h => Key(h.X, h.Y)));
                bool lit = hv.Marks.Any(h => h.Kind == "gas_lit");
                foreach (var h in hv.Marks)
                {
                    if (h.Kind == null || h.X < 0 || h.Y < 0 || h.X >= Baskin.N || h.Y >= Baskin.N) continue;
                    int k = Key(h.X, h.Y);
                    DrawHazard(B, h.Kind, k, px, rails);
                    if (!string.IsNullOrEmpty(h.Label)) HzLabel(k, h.Kind, h.Label, lit);
                }
                foreach (var e in hv.Edges) DrawGate(e, px);
                foreach (var l in hv.Lines) DrawHazardLine(l, px);
            }
            for (int i = hazardFillsUsed; i < hazardFills.Count; i++) hazardFills[i].gameObject.SetActive(false);
            for (int i = hazardMarksUsed; i < hazardMarks.Count; i++) hazardMarks[i].gameObject.SetActive(false);
            for (int i = hazardStrokesUsed; i < hazardStrokes.Count; i++) hazardStrokes[i].gameObject.SetActive(false);
            for (int i = hazardLabelsUsed; i < hazardLabels.Count; i++) hazardLabels[i].gameObject.SetActive(false);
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
                    HzMark(k, kind, 0.034f).SetCircle(0.15f, ink, px * 2.4f, false, true);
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
                    WeldArm(B, k, kind, px, ink);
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
                    WeldArm(B, k, kind, px, lib.hazardWeld);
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
        Vector3 HazardAt(int k, float height) => W(k % Baskin.N, k / Baskin.N) + Vector3.up * ((walls[k] ? WallTop - 0.012f : 0) + height);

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

        /// <summary>Kaynak kolu: kaideden (kaynak karesinin komşusundaki "kol") kareye kalın kol; renk çağırandan (robot kolda şart
        /// mürekkebi, örnek tahtada eski turuncu).</summary>
        void WeldArm(Baskin.BState B, int k, string kind, float px, Color ink)
        {
            int x = k % Baskin.N, y = k / Baskin.N;
            foreach (var d in Baskin.Dirs)
            {
                int bx = x + d[0], by = y + d[1];
                if (bx < 0 || by < 0 || bx >= Baskin.N || by >= Baskin.N || Baskin.CellAt(B, bx, by).O?.K != "kol") continue;
                if (objects.TryGetValue(Key(bx,by),out var model) && model.AimAt(W(x,y))) return;
                HzStroke(kind, k).Set(W(bx, by) + Vector3.up * WeldArmHeight, W(x, y) + Vector3.up * 0.1f, ink, false, px * 6, 0, 0, false);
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

        /// <summary>İşaretin kısa etiketi (Core çevirmiş gelir): "SİS" kâğıdı gibi karenin üstünde; tehlikede kırmızı, gelecekte kesik kenar.</summary>
        void HzLabel(int k, string kind, string text, bool lit)
        {
            if (hazardLabelsUsed == hazardLabels.Count) hazardLabels.Add(NewPaperLabel("Hazard tag", 14));
            var tag = hazardLabels[hazardLabelsUsed++];
            // Aşama 12: "YALPA 1" (bu tur sonunda yatış) tehlike; "YALPA 2" geleceğin kesik kenarıyla
            bool danger = kind == "rail_close" || kind == "gas_lit" || kind == "crack_due" || kind == "tube_hot" || kind == "barrel_hot" || kind == "weld" || kind == "drain_next" || kind == "tilt" || kind == "crane_land" || (kind == "leak" && lit);
            tag.SetAnchor(HazardAt(k, 0.75f));
            bool dashed = kind.EndsWith("_next", StringComparison.Ordinal);
            // Rev6 Aşama 1 · şartın etiketi renklerini stilden alır: olay hâli (VİNÇ 1, VARİL n, KAYNAK, YALPA 1 …) çip rengiyle
            // (rules.family.*.chip; öneri kapalıyken kırmızı), gelecek hâli kesik kenar chipStroke'la, öteki hâller grafit yazı ve
            // aile mürekkebi kenar. Kâğıt etiket olarak kalır; dolu çip (chip zemin, chipText) Aşama 5'in çizimidir
            if (RuleOf(kind) is RaidRuleStyle r)
            {
                bool ev = RaidRuleStyle.StateForKind(kind) == "event";
                var chip = r.EventFlickerInk ? r.Chip : lib.threat;
                tag.Show(text, ev ? chip : graphiteColor, ev ? chip : dashed ? r.ChipStroke : r.Ink, dashed);
            }
            else tag.Show(text, danger ? lib.threat : graphiteColor, danger ? lib.threat : HazardInk(kind), dashed);
            labelGroups.Add(new[] { tag });
            hazardShown.Add((kind, k, tag.gameObject));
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
                if (go != null && (key < 0 || k == key) && Array.IndexOf(kinds, kind) >= 0) go.SetActive(false);
        }

        /// <summary>Bu türlerin görünen işaretlerinin kareleri (canlandırmada her kareye kısa patlama).</summary>
        List<int> HazardKeys(params string[] kinds) =>
            hazardShown.Where(s => s.go != null && s.go.activeSelf && Array.IndexOf(kinds, s.kind) >= 0).Select(s => s.key).Distinct().ToList();

        /// <summary>
        /// Nesnenin parçası: yağma görevinde hedef ikmal sandığı; yedek parçayla olay nesnesi (tüp ve kol kaidesi ölçeklenir; enkaz
        /// yığını kırık dolap enkazından kurulur).
        /// </summary>
        RaidPiece NewObjectPiece(string kind, int x, int y, bool loot)
        {
            if (loot && Baskin.IsTarget(kind) && lib.lootCrate != null) return Instantiate(lib.lootCrate, W(x, y), Quaternion.identity, piecesRoot);
            if (kind == "enkaz" && !lib.HasOwnPiece(kind) && lib.rubble != null)
            {
                var go = Instantiate(lib.rubble, W(x, y), Quaternion.Euler(0, (x * 37 + y * 53) % 360, 0), piecesRoot);
                go.transform.localScale = lib.FallbackScale(kind);
                // Tıklama (çarpıştırıcı → parça) ve kırılma canlandırması için parça bileşeni; gövdesi kökün kendisi
                return go.AddComponent<RaidPiece>();
            }
            var prefab = kind == "civ" && Kit != null && Kit.civilianModel != null ? Kit.civilianModel : lib.Object(kind);
            var piece = Instantiate(prefab, W(x, y), Quaternion.identity, piecesRoot);
            if (!lib.HasOwnPiece(kind)) piece.transform.localScale = lib.FallbackScale(kind);
            return piece;
        }

        readonly List<RaidArrow> arrowShadows = new List<RaidArrow>(), extraArrows = new List<RaidArrow>();
        /// <summary>Son eşitlenen tahta (havan ve kalkan oku hedefin tepe noktasını bulur).</summary>
        Baskin.BState lastState;
        /// <summary>Uyanan robotun kimliği → uyanmasından sonraki tur (o tur boyunca UYANDI etiketi taşır).</summary>
        readonly Dictionary<int, int> woke = new Dictionary<int, int>();
        /// <summary>UYANDI damgası inmiş robotlar (damga bir kez iner).</summary>
        readonly HashSet<int> wokeStamped = new HashSet<int>();
        [Tooltip("UYANDI etiketinin damga gibi inme süresi (S6: 0,12 s).")]
        [SerializeField, Min(0)] float wakeStampSeconds = 0.12f;
        readonly List<RaidWorldLabel> badgeLabels = new List<RaidWorldLabel>();

        /// <summary>Dikey dünya birimi ekranda yatay pikselin ~1/1,22'si (35° eğik kamera): yay yüksekliği pikselden.</summary>
        float RisePx(float px) => PixelWorld * px * 1.22f;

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
        /// kopyalama kesik + uç 11 px, dron rozeti. Zarar vermeyenler #854005.
        /// </summary>
        void DrawIntent(RaidArrow arrow, string kind, int fx, int fy, int tx, int ty, ref int shadows, ref int extras, ref int badges)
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

        void FlagPin(int id, Vector3 from, Vector3 to)
        {
            if (!flagPins.TryGetValue(id, out var pin))
            {
                pin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pin.name = "Order flag needle"; Kill(pin.GetComponent<Collider>());
                pin.transform.SetParent(marksRoot, false);
                pin.GetComponent<Renderer>().sharedMaterial = lib.overlay;
                SetColor(pin.GetComponent<Renderer>(), graphiteColor);
                flagPins[id] = pin;
            }
            pin.SetActive(true);
            pin.transform.position = (from + to) * 0.5f;
            pin.transform.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
            pin.transform.localScale = new Vector3(PixelWorld * 2, Vector3.Distance(from, to) * 0.5f, PixelWorld * 2);
        }

        // Yakın etiketler birlikte taşınır; ilişkileri dil ve çözünürlükte korunur.
        void LayoutLabels()
        {
            if (cam == null) return;
            occupiedLabels.Clear();
            ReadLabelKeepOuts();
            void Place(IEnumerable<RaidWorldLabel> group)
            {
                bool hasLabel = false;
                Rect bounds = default;
                foreach (var label in group)
                {
                    if (label == null || !label.gameObject.activeSelf) continue;
                    label.ResetAnchor();
                    var rect = label.ScreenBounds;
                    bounds = hasLabel ? Rect.MinMaxRect(Mathf.Min(bounds.xMin, rect.xMin), Mathf.Min(bounds.yMin, rect.yMin), Mathf.Max(bounds.xMax, rect.xMax), Mathf.Max(bounds.yMax, rect.yMax)) : rect;
                    hasLabel = true;
                }
                if (!hasLabel) return;
                bounds = Rect.MinMaxRect(bounds.xMin - 2, bounds.yMin - 2, bounds.xMax + 2, bounds.yMax + 2);
                float Overlap(Vector2 offset)
                {
                    var candidate = new Rect(bounds.position + offset, bounds.size);
                    float area = 0;
                    foreach (var rect in occupiedLabels) area += OverlapArea(candidate, rect);
                    foreach (var rect in labelKeepOuts) area += OverlapArea(candidate, rect);
                    return area;
                }
                Vector2 best = Vector2.zero;
                float score = Overlap(best);
                for (float radius = 8; radius <= 64 && score > 0; radius += 8)
                    foreach (var direction in LabelDirections)
                    {
                        var offset = direction * radius;
                        float candidate = Overlap(offset);
                        if (candidate >= score) continue;
                        best = offset; score = candidate;
                        if (score <= 0) break;
                    }
                foreach (var label in group)
                    if (label != null && label.gameObject.activeSelf) label.OffsetPixels(best);
                occupiedLabels.Add(new Rect(bounds.position + best, bounds.size));
            }
            foreach (var group in labelGroups) Place(group);
            foreach (var preview in paperLabels) if (preview.gameObject.activeSelf) Place(new[] { preview });
            foreach (var pair in orderLabels)
            {
                if (!pair.Value.gameObject.activeSelf || !units.TryGetValue(pair.Key, out var actor)) continue;
                // Pafta kayarken bayrak kâğıdının çapası dinlenme pozunda kalır, robot kayar: iğne tahtayı çaprazlamasın (sürüm 10 kayması)
                if (!actor.gameObject.activeSelf || PageOffset != Vector3.zero)
                {
                    if (flagPins.TryGetValue(pair.Key, out var pin)) pin.SetActive(false);
                    continue;
                }
                // İğne tepe noktasından kâğıdın sol alt köşesine
                FlagPin(pair.Key, actor.transform.position + Vector3.up * actor.VisualHeight,
                    pair.Value.transform.position - cam.transform.right * (PixelWorld * 15) - cam.transform.up * (PixelWorld * 14));
            }
            layoutWidth = Screen.width; layoutHeight = Screen.height;
            layoutCameraPosition = cam.transform.position; layoutCameraRotation = cam.transform.rotation; layoutCameraSize = cam.orthographicSize;
        }

        static float OverlapArea(Rect a, Rect b) =>
            Mathf.Max(0, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)) * Mathf.Max(0, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));

        /// <summary>HUD alanlarını okur; önceki okumadan farklıysa (kart açıldı, panel boy değiştirdi) true.</summary>
        bool ReadLabelKeepOuts()
        {
            if (LabelKeepOuts == null) { bool had = labelKeepOuts.Count > 0; labelKeepOuts.Clear(); return had; }
            keepOutsRead.Clear(); LabelKeepOuts(keepOutsRead);
            bool changed = keepOutsRead.Count != labelKeepOuts.Count;
            for (int i = 0; !changed && i < keepOutsRead.Count; i++) changed = keepOutsRead[i] != labelKeepOuts[i];
            if (changed) { labelKeepOuts.Clear(); labelKeepOuts.AddRange(keepOutsRead); }
            return changed;
        }

        void LateUpdate()
        {
            bool panelsMoved = ReadLabelKeepOuts();
            if (cam != null && (panelsMoved || layoutWidth != Screen.width || layoutHeight != Screen.height || layoutCameraPosition != cam.transform.position || layoutCameraRotation != cam.transform.rotation || !Mathf.Approximately(layoutCameraSize, cam.orthographicSize))) LayoutLabels();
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
        /// (<c>lib.overlay</c>). <see cref="SetPreview"/>'dan sonra çağrılır; <see cref="ClearPreview"/> siler.
        /// </summary>
        public void SetMovePath(IList<(int x, int y)> path)
        {
            ClearMovePath();
            if (path == null || path.Count < 2) return;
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
        }

        RaidArrow NewArrow(string name, Material material = null)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(RaidArrow));
            go.transform.SetParent(marksRoot, false);
            go.GetComponent<MeshRenderer>().sharedMaterial = material != null ? material : lib.overlay;
            return go.GetComponent<RaidArrow>();
        }

        // ------------------------------------------------------------------ önizleme
        public void SetPreview(IList<(float x, float y, string text, Color color)> texts, IList<(int fx, int fy, int tx, int ty)> moves, ISet<int> blockedMoves = null)
        {
            ClearPreview();
            for (int i = 0; i < moves.Count; i++)
            {
                var mv = moves[i];
                if (i == previewArrows.Count) previewArrows.Add(NewArrow("Preview"));
                previewArrows[i].gameObject.SetActive(true);
                previewArrows[i].Set(W(mv.fx, mv.fy) + Vector3.up * 0.06f, W(mv.tx, mv.ty) + Vector3.up * 0.06f, graphiteColor, false, PixelWorld * 3);
                var source = units.Values.FirstOrDefault(p => p.X == mv.fx && p.Y == mv.fy && p.gameObject.activeSelf);
                if (i == ghosts.Count) ghosts.Add(null);
                if (ghosts[i] != null) Kill(ghosts[i]);
                if (blockedMoves != null && blockedMoves.Contains(i)) { ghosts[i] = null; continue; }
                ghosts[i] = source != null ? Ghost(source) : Frame("Ghost position", Vector3.zero, graphiteColor, 0.7f, PixelWorld * 2);
                ghosts[i].transform.position = W(mv.tx, mv.ty);
                ghosts[i].SetActive(true);
            }
            for (int i = 0; i < texts.Count; i++)
            {
                var (x, y, text, color) = texts[i];
                while (paperLabels.Count <= i) paperLabels.Add(NewPaperLabel("Ability preview", 16));
                var l = paperLabels[i];
                l.SetAnchor(W(x, y) + Vector3.up * 1.25f + cam.transform.right * (i % 2 == 0 ? -0.18f : 0.18f));
                l.Show(text, color, color);
            }
            LayoutLabels();
        }

        GameObject Ghost(RaidPiece source)
        {
            var go = Instantiate(source.gameObject, marksRoot);
            go.name = "Preview ghost";
            var p = go.GetComponent<RaidPiece>();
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
                    var color = sourceMaterials[j] != null && sourceMaterials[j].HasProperty(BaseColor) ? sourceMaterials[j].GetColor(BaseColor) : paperColor;
                    mpb.Clear(); mpb.SetColor(BaseColor, Alpha(color, 0.42f)); mpb.SetColor(MainColor, Alpha(color, 0.42f));
                    renderer.SetPropertyBlock(mpb, j);
                }
            }
            return go;
        }

        public void ClearPreview()
        {
            ClearMovePath();
            foreach (var a in previewArrows) a.gameObject.SetActive(false);
            foreach (var a in previewStrokes) if (a != null) a.gameObject.SetActive(false);
            previewStrokesUsed = 0;
            foreach (var g in previewGhosts) if (g != null) Kill(g);
            previewGhosts.Clear();
            foreach (var g in ghosts) if (g != null) g.SetActive(false);
            foreach (var r in previewAreaFills) if (r != null) r.enabled = false;
            foreach (var l in paperLabels) l.gameObject.SetActive(false);
            LayoutLabels();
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
            (int x, int y)? h = InputEnabled && !Busy ? externalHover : null;
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (InputEnabled && !Busy && !overUi) h = Pick(cam.ScreenPointToRay(Mouse.current.position.ReadValue())) ?? h;
            if (h != hover)
            {
                hover = h;
                hoverFrame.SetActive(h != null);
                if (h != null) hoverFrame.transform.position = W(h.Value.x, h.Value.y) + Vector3.up * 0.035f;
                HoverChanged?.Invoke(h);
            }
            if (h != null && !overUi && Mouse.current.leftButton.wasPressedThisFrame) TileClicked?.Invoke(h.Value.x, h.Value.y);
        }

        /// <summary>
        /// Işının ilk çarptığı kare ya da parça. Duvar bloğu yarım kare yüksekliğindedir ve arkasındaki karenin yarısını örter:
        /// vurgusuz bir duvar, arkasındaki vurgulu kareyi (yürüme, hedef) bırakır. Işın zemine değince tarama biter (zeminin altındaki çarpışmalar sayılmaz).
        /// </summary>
        (int x, int y)? Pick(Ray ray)
        {
            int n = Physics.RaycastNonAlloc(ray, hits, 200f);
            Array.Sort(hits, 0, n, ByDistance);
            (int x, int y)? first = null;
            bool throughWall = false;
            for (int i = 0; i < n; i++)
            {
                var cell = hits[i].collider.GetComponentInParent<RaidCell>();
                var piece = cell == null ? hits[i].collider.GetComponentInParent<RaidPiece>() : null;
                if (cell == null && piece == null) continue;
                var t = cell != null ? (cell.X, cell.Y) : (piece.X, piece.Y);
                int k = Key(t.Item1, t.Item2);
                if (first == null) { first = t; throughWall = cell != null && walls[k] && !pickable.Contains(k); }
                else if (throughWall && pickable.Contains(k)) return t;
                if (cell != null && !walls[k]) break;
            }
            return first;
        }

        /// <summary>Kare tıklanmış gibi davranır (test ve klavye için).</summary>
        public void Click(int x, int y) => TileClicked?.Invoke(x, y);
        public void Hover(int x, int y) { hover = (x, y); HoverChanged?.Invoke(hover); }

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
        /// Kaçışta çıkışa yürüyen uzman tahtayı terk eder (yürüyüşten sonra; Sync onu kaldırır). <paramref name="gate"/>: tesis
        /// odasında kapıya giren uzman (yazı KAPIDA); eski çağrı (false) bugünkü TAHLİYE'dir.
        /// </summary>
        public IEnumerator AnimateLeave(int unitId, bool gate = false)
        {
            if (!units.TryGetValue(unitId, out var p) || p == null) yield break;
            Busy = true;
            yield return Leave(p, p.X, p.Y, gate ? Loc.T("KAPIDA") : null);
            Busy = false;
        }

        /// <summary>Tesis donanımının tahtadaki kısa adı (etikette canın yanında); donanım değilse null.</summary>
        static string DeviceTag(string k) => k switch { "pano" => Loc.T("PANO"), "anten" => Loc.T("ANTEN"), "vana" => Loc.T("VANA"), _ => null };

        /// <summary>
        /// Bir eylemin ya da düşman turunun efektlerini sırayla oynatır. Görsel, çağrıdan önceki durumdadır; sonra Sync gerekir.
        /// <paramref name="indexBase"/>: liste tam efekt listesinin bir parçasıysa (makine evresi pusuda bölünür; aşama 7) parçanın ilk
        /// efektinin tam listedeki sırası; <paramref name="total"/>: tam listenin uzunluğu (verilmezse, −1, parçanın sonu:
        /// indexBase + fx.Count). <see cref="EffectPlaying"/> sırayı ve uzunluğu tam listeye göre bildirir.
        /// </summary>
        public IEnumerator Animate(Baskin.BState after, List<Baskin.Fx> fx, bool enemyTurn, int indexBase = 0, int total = -1)
        {
            int version = buildVersion;
            Busy = true;
            hoverFrame.SetActive(false);
            ClearPreview();
            selectionFrame.gameObject.SetActive(false);
            // Makine evresinde ekip harcanmış boyanır: uzman, köpek ve tutsak (aygıt boyanmaz; aşama 9)
            if (enemyTurn) foreach (var pair in units)
                if (after.Units.Any(u => u.Id == pair.Key && u.Side == 'p' && !u.Dead && !Baskin.IsGadget(u))) pair.Value.SetSpent(true);
            int popups = 0;
            int fxIndex = 0;
            foreach (var f in fx)
            {
                if (version != buildVersion) yield break;
                if(enemyTurn&&(f.K=="attack"||f.K=="flooded")&&fxIndex>0&&MachineDelay>0)yield return new WaitForSecondsRealtime(MachineDelay);
                EffectPlaying?.Invoke(f, indexBase + fxIndex++, total >= 0 ? total : indexBase + fx.Count);
                switch (f.K)
                {
                    case "attack":
                        if (units.TryGetValue(f.Unit, out var atk))
                        {
                            var u = after.Units.FirstOrDefault(z => z.Id == f.Unit);
                            // Uzaktan vuranlar (dron, havan, kilitleyici, kalkan dronu) atış; ötekiler hamle
                            bool drone = u != null && Baskin.UnitTypes.TryGetValue(u.Type, out var ut) && ut.Ranged;
                            if (enemyTurn) ShowExecuting(f.Unit, f.X, f.Y);
                            Sfx.Play(drone ? Cue.RaidDroneShot : Cue.RaidMelee, 1, Pan(atk.transform.position));
                            yield return drone ? Shot(atk, f.X, f.Y) : Lunge(atk, f.X, f.Y);
                            if (version != buildVersion) yield break;
                            if (enemyTurn) FinishExecuting(f.Unit);
                        }
                        break;
                    case "dmg":
                    {
                        RaidPiece p = f.Unit > 0 && units.TryGetValue(f.Unit, out var up) ? up : objects.TryGetValue(Key(f.X, f.Y), out var op) ? op : null;
                        p?.Flash(lib.threat);
                        Sfx.Play(f.Unit > 0 ? Cue.RaidHit : Cue.RaidHitObject, 1, Pan(W(f.X, f.Y)));
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.F("−{0}", f.N), lib.threat, popups++ * 0.04f));
                        yield return Wait(enemyTurn ? 0.5f : 0.35f);
                        break;
                    }
                    case "armor":
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("ZIRH"), graphiteColor, 0));
                        Sfx.Play(Cue.RaidArmor, 1, Pan(W(f.X, f.Y)));
                        break;
                    case "shield":
                        // Kalkan dronu yanındaki makineye zırh verdi
                        if (units.TryGetValue(f.Unit, out var shielded)) shielded.Flash(verifiedColor);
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
                        StartCoroutine(Burst(W(f.X, f.Y), lib.threat, 2.2f, 0.35f));
                        yield return Wait(0.2f);
                        break;
                    case "plate":
                        // Uzmanın zırh plakası darbeyi karşıladı ve kırıldı
                        if (units.TryGetValue(f.Unit, out var plated)) plated.Flash(graphiteColor);
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("PLAKA KIRILDI"), graphiteColor, popups++ * 0.04f));
                        Sfx.Play(Cue.RaidArmor, 1, Pan(W(f.X, f.Y)));
                        yield return Wait(enemyTurn ? 0.35f : 0.25f);
                        break;
                    case "heal":
                        if (objects.TryGetValue(Key(f.X, f.Y), out var hp)) hp.Flash(lib.good);
                        Sfx.Play(Cue.RaidRepair, 1, Pan(W(f.X, f.Y)));
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("+1"), lib.good, 0));
                        yield return Wait(0.6f);
                        break;
                    case "evac":
                        // Kaçış: uzman çıkıştan tahtayı terk eder (itilen ya da kaçış başlarken çıkışta duran)
                        if (units.TryGetValue(f.Unit, out var leaving)) yield return Leave(leaving, f.X, f.Y);
                        break;
                    case "withdraw":
                        // Tesis sürüm 10: süre dolarken kapıya varamayan uzman geri çekilir; tahtayı yerinde terk eder (kenara kaymaz,
                        // yeşil TAHLİYE değil: tehdit renginde GERİ ÇEKİLDİ)
                        if (units.TryGetValue(f.Unit, out var withdrawing)) yield return Leave(withdrawing, f.X, f.Y, Loc.T("GERİ ÇEKİLDİ"), lib.threat, false);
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
                            var u = after.Units.FirstOrDefault(z => z.Id == f.Unit);
                            if (chained != null || u != null)
                            {
                                var to = chained != null ? W(chained.X, chained.Y) : W(u.X, u.Y);
                                Sfx.Play(Cue.RaidPush, chained != null ? 0.7f : 1, Pan(to));
                                yield return Slide(pu, to, 0.18f);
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
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("SOĞUK +1"), graphiteColor, popups++ * 0.04f, coldInk));
                        Sfx.Play(Cue.EvIce, 0.7f, Pan(W(f.X, f.Y)));
                        yield return Wait(enemyTurn ? 0.2f : 0.15f);
                        break;
                    case "ice":
                        // Buz kabuğu darbeyi karşıladı ("plate"in kriyo eşi)
                        if (units.TryGetValue(f.Unit, out var iced)) iced.Flash(lib.hazardFreeze);
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("BUZ KIRILDI"), graphiteColor, popups++ * 0.04f, lib.hazardFreeze));
                        Sfx.Play(Cue.RaidArmor, 1, Pan(W(f.X, f.Y)));
                        yield return Wait(enemyTurn ? 0.35f : 0.25f);
                        break;
                    case "hook":
                        yield return Burst(W(f.X, f.Y), lib.ink, 0.4f, 0.2f);
                        break;
                    case "emp":
                        Sfx.Play(Cue.RaidEmpBlast, 1, Pan(W(f.X, f.Y)));
                        StartCoroutine(Burst(W(f.X, f.Y), verifiedColor, 1.6f, 0.35f));
                        yield return Wait(0.15f);
                        break;
                    case "die":
                        if (units.TryGetValue(f.Unit, out var dp))
                        {
                            var du = after.Units.FirstOrDefault(z => z.Id == f.Unit);
                            // Düşen tutsak makine gibi kalkar (aşama 9; örnek tahtada IsSpecialist = Side 'p')
                            bool specialist = du != null && Baskin.IsSpecialist(du);
                            Sfx.Play(specialist ? Cue.RaidUnitDown : Cue.RaidRobotDown, 1, Pan(dp.transform.position));
                            if (specialist) yield return Fall(dp);
                            else yield return Sink(dp);
                            if (version != buildVersion) yield break;
                            if (orderLabels.TryGetValue(f.Unit, out var cancelled) && shownIntents.TryGetValue(f.Unit, out var cancelledIntent))
                            {
                                cancelled.SetOpacity(0.55f); cancelled.SetPaperColor(paperColor);
                                cancelled.Show(Loc.F("<s>{0}</s> İPTAL", cancelledIntent.Order), lib.threat, graphiteColor);
                                LayoutLabels();
                            }
                        }
                        break;
                    case "break":
                        Sfx.Play(f.Obj == "civ" ? Cue.RaidCivilianBreak : f.Obj == "cool" ? Cue.RaidExplosion : Baskin.IsTarget(f.Obj) ? Cue.RaidCoreBreak : Cue.RaidBreak, 1, Pan(W(f.X, f.Y)));
                        if (objects.TryGetValue(Key(f.X, f.Y), out var bp)) yield return Collapse(bp);
                        break;
                    case "dynamite":
                        Sfx.Play(Cue.RaidDynamite, 1, Pan(W(f.X, f.Y)));
                        StartCoroutine(Burst(W(f.X, f.Y) + Vector3.up * 0.3f, lib.threat, 1.1f, 0.25f));
                        yield return Wait(0.15f);
                        break;
                    case "breach":
                    {
                        int bk = Key(f.X, f.Y);
                        if (tileObjects[bk] != null)
                        {
                            // Çöken blok köprüsüz; komşuların ona uzanan köprüsü kalkar (karo durumda zaten zemin)
                            if (tileSkins[bk] != null) tileSkins[bk].HideBridges();
                            SkinAround(after, bk, false);
                            yield return SinkWall(tileObjects[bk]);
                        }
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("YIKILDI"), graphiteColor, 0));
                        break;
                    }
                    case "debris":
                        StartCoroutine(Burst(W(f.X, f.Y), graphiteColor, 0.7f, 0.2f));
                        yield return Wait(0.1f);
                        break;
                    case "smoke":
                        Sfx.Play(Cue.RaidSmoke, 1, Pan(W(f.X, f.Y)));
                        SmokeCloud(Key(f.X, f.Y), 1f);
                        StartCoroutine(Burst(W(f.X, f.Y), lib.smoke, 1.3f, 0.4f));
                        yield return Wait(0.3f);
                        break;
                    // §B.9 su basmış bölme: sudaki makinenin niyeti söner
                    case "flooded":
                        // Sırası gelen sudaki makinenin bayrağı söner (saldırı yok)
                        if (enemyTurn) { SetIntentPresentation(f.Unit, "cancel"); LayoutLabels(); }
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("SUDA SÖNDÜ"), lib != null ? EventInk(after, lib.hazardFlood) : graphiteColor, popups++ * 0.04f));
                        yield return Wait(0.3f);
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
                        // Pusu vuruşu makinenin yeni karesinde (köprü makine yürüyüşünden sonra oynatır); hasar ve düşüş ardından gelir
                        if (units.TryGetValue(f.Unit, out var ambushed)) ambushed.Flash(lib.threat);
                        StartCoroutine(Popup(W(f.X, f.Y), Loc.T("PUSU"), lib.threat, popups++ * 0.04f));
                        Sfx.Play(Cue.RaidHit, 1, Pan(W(f.X, f.Y)));
                        yield return Wait(0.3f);
                        break;
                    case "thrust":
                        // Mars finali: İtki dronu hattındaki ilk birimi iter (X/Y dron, Dx/Dy hedefe fark); itme ve geri tepme ardından push dalında
                        if (units.TryGetValue(f.Unit, out var thruster) && thruster != null) thruster.Flash(lib.threat, 0.4f);
                        StartCoroutine(Streak(W(f.X, f.Y) + Vector3.up * 0.3f, W(f.X + f.Dx, f.Y + f.Dy) + Vector3.up * 0.3f, lib.threat, 0.15f));
                        StartCoroutine(Popup(W(f.X + f.Dx, f.Y + f.Dy), Loc.T("İTKİ"), lib.threat, popups++ * 0.04f));
                        Sfx.Play(Cue.RaidPush, 1, Pan(W(f.X + f.Dx, f.Y + f.Dy)));
                        yield return Wait(0.2f);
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
                    case "drag":
                        // Gövde sürükleyenin yürüyüşüyle geldiyse (köprünün AnimateWalk'ı) yerindedir: atlanır; değilse kayar
                        if (units.TryGetValue(f.Unit, out var dragged) && dragged != null)
                        {
                            var to = (f.X + f.Dx, f.Y + f.Dy);
                            if (TileOf(dragged.transform.position) != to)
                            {
                                Sfx.Play(Cue.RaidPush, 0.5f, Pan(W(to.Item1, to.Item2)));
                                yield return Slide(dragged, W(to.Item1, to.Item2), 0.2f);
                                if (version != buildVersion) yield break;
                            }
                            if (dragged != null) { dragged.X = to.Item1; dragged.Y = to.Item2; }
                        }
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
                        if (Baskin.CellAt(after, f.X, f.Y).Crate)
                        {
                            // Büyük sandık nişi (model aşama 9): halka ve yazı
                            Sfx.Play(Cue.RaidRepair, 1, Pan(W(f.X, f.Y)));
                            StartCoroutine(Burst(W(f.X, f.Y) + Vector3.up * 0.3f, lib.good, 1.1f, 0.3f));
                            StartCoroutine(Popup(W(f.X, f.Y), Loc.T("SANDIK AÇILDI"), lib.good, popups++ * 0.04f));
                            yield return Wait(0.35f);
                        }
                        else
                        {
                            // Ağır kepenk kalkar: gedik dalının aynısı (blok çöker; Sync karoyu zemine çevirir)
                            Sfx.Play(Cue.RaidBreak, 1, Pan(W(f.X, f.Y)));
                            if (tileObjects[ok] != null && walls[ok])
                            {
                                if (tileSkins[ok] != null) tileSkins[ok].HideBridges();
                                SkinAround(after, ok, false);
                                yield return SinkWall(tileObjects[ok]);
                            }
                            StartCoroutine(Popup(W(f.X, f.Y), Loc.T("KEPENK KALKTI"), graphiteColor, popups++ * 0.04f));
                        }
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
                    case "sniff":
                    case "dog-down":
                    case "charge":
                        yield return GearFx(after, f, fx, fxIndex, enemyTurn, popups++ * 0.04f);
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
                        StartCoroutine(Popup(W(f.X, f.Y) + Vector3.up * 0.25f, Loc.F("KESİCİ KOL +{0}", f.N), lib.threat, popups++ * 0.04f));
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
                    case "relay-break":
                        // Tesis aşama 11: saha rölesi kırıldı (savunma kaybedildi)
                        StartCoroutine(Popup(W(f.X, f.Y) + Vector3.up * 0.25f, Loc.T("RÖLE KIRILDI"), lib.threat, popups++ * 0.04f));
                        yield return Wait(0.2f);
                        break;
                    case "spawn":
                        // Yeni robot: uyandığı makine evresinden sonraki tur boyunca üstünde UYANDI (S6b). Uyanan robot
                        // aynı adımda planlanıp yürüyebildiği için kareyle değil kimlikle bulunur: uyanmalar kimlik sırasıyla gelir.
                        var born = after.Units.Where(n => n.Side == 'e' && !units.ContainsKey(n.Id) && !woke.ContainsKey(n.Id)).OrderBy(n => n.Id).FirstOrDefault();
                        if (born != null) woke[born.Id] = after.Turn;
                        Sfx.Play(Cue.RaidSpawn, 1, Pan(W(f.X, f.Y)));
                        StartCoroutine(Burst(W(f.X, f.Y), lib.threat, 1.0f, 0.3f));
                        yield return Wait(0.2f);
                        break;
                }
                if (version != buildVersion) yield break;
            }
            yield return Wait(0.15f);
            if (version != buildVersion) yield break;
            activeIntentHighlight.gameObject.SetActive(false);
            Busy = false;
        }

        /// <summary>
        /// Tesis ekipmanının ve birimlerinin efektleri (aşama 9; belge §5, tasarım §6): engel kurulur (yükselir), aygıt iner ve yönüne
        /// döner, taret atışı ve vinç halatı kısa çizgi, yem adımı ve çekiş bir kare kayar, süresi biten ya da kırılan aygıt çöker,
        /// ele geçirilen makine ekip yönüne döner (bırakılınca geri), tutsağın komutu atış ya da hamle, havlama halkası, koklama nabzı,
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
                    // Taretten hedefe kısa yeşil atış çizgisi, hedefte parlama; hasar ve düşüş ardından gelen dallarda
                    var source = units.TryGetValue(f.N, out var tp) && tp != null ? tp.transform.position : at;
                    if (units.TryGetValue(f.Unit, out var hit)) hit.Flash(lib.good);
                    Sfx.Play(Cue.RaidDroneShot, 1, Pan(at));
                    yield return Streak(source + Vector3.up * 0.3f, at + Vector3.up * 0.3f, lib.good, 0.2f);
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
                    StartCoroutine(Streak(winch + Vector3.up * 0.15f, at + Vector3.up * 0.15f, graphiteColor, 0.15f));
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
                        yield return Slide(pulled, to, 0.18f);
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
                        Sfx.Play(Cue.RaidRepair, 1, Pan(at));
                        StartCoroutine(Popup(at, Loc.T("ELE GEÇİRİLDİ"), lib.good, delay));
                        StartCoroutine(Burst(at + Vector3.up * 0.05f, lib.good, 0.9f, 0.25f));
                        capturedYaw.Add(f.Unit);
                        yield return Turn(caught, 45, 0.25f);
                    }
                    break;
                case "release":
                    if (units.TryGetValue(f.Unit, out var freed) && freed != null)
                    {
                        Sfx.Play(Cue.RaidPush, 1, Pan(at));
                        StartCoroutine(Popup(at, Loc.T("SERBEST"), lib.threat, delay));
                        capturedYaw.Remove(f.Unit);
                        yield return Turn(freed, -135, 0.25f);
                    }
                    break;
                case "command":
                    // Tutsağın komutu: uzaktan vuranlar atış, ötekiler hamle (bugünkü attack dalının kaynağı tutsak); patlama, düşüş,
                    // hasar, kilit ve plaka ardından gelen dallarda
                    if (units.TryGetValue(f.Unit, out var captive) && captive != null && f.Obj != "bomba")
                    {
                        bool ranged = Baskin.UnitTypes.TryGetValue(f.Obj ?? "", out var ct) && ct.Ranged;
                        Sfx.Play(ranged ? Cue.RaidDroneShot : Cue.RaidMelee, 1, Pan(captive.transform.position));
                        yield return ranged ? Shot(captive, f.X, f.Y) : Lunge(captive, f.X, f.Y);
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
                case "sniff":
                    Sfx.Play(Cue.RadioReport, 1, Pan(at));
                    StartCoroutine(Popup(at, Loc.T("KOKLADI"), lib.good, delay));
                    yield return Burst(at + Vector3.up * 0.05f, lib.good, 1.2f, 0.3f);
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
                    // Karesi yok: çizili bulut hemen söner
                    HideHazards(-1, "cloud");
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
                    // §B.9 istif (rafın kalıbı): (X, Y) iniş yeri duvara döner, (Dx, Dy) kalkılan yer zemine; halat kalkılan yerden inişe,
                    // blok inişte yükselir, kalkılan yerde çöker (Sync karoları oturtur). İtilen birim ve kayan gövde bu efektten önce oynar
                    int landK = Key(f.X, f.Y), fromK = Key(f.Dx, f.Dy);
                    Sfx.Play(Cue.EvLiftMotor, 0.8f, pan);
                    StartCoroutine(Popup(at, Loc.T("VİNÇ"), graphiteColor, delay, EventInk(after, lib.hazardCrane)));
                    HideHazards(landK, "crane_land", "crane_wait", "crane_spot");
                    bool sinking = InBoard(f.Dx, f.Dy) && walls[fromK] && tileObjects[fromK] != null, rising = InBoard(f.X, f.Y) && !walls[landK];
                    if (InBoard(f.Dx, f.Dy)) StartCoroutine(Streak(W(f.Dx, f.Dy) + Vector3.up * 0.7f, at + Vector3.up * 0.7f, EventInk(after, lib.hazardCrane), stepTime * 1.1f));
                    if (rising) { BuildTile(f.X, f.Y, "wall"); SkinTile(after, landK); }
                    if (sinking && tileSkins[fromK] != null) tileSkins[fromK].HideBridges();
                    if (rising && tileSkins[landK] != null) tileSkins[landK].HideBridges();
                    if (sinking) StartCoroutine(SinkWall(tileObjects[fromK]));
                    if (rising) yield return RaiseWall(tileObjects[landK]);
                    else yield return Wait(0.3f);
                    if (version != buildVersion) yield break;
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
                        HideUnitLabels(f.Unit);
                        yield return Ride(rider, at, true);
                    }
                    else yield return Wait(0.3f);
                    break;
                case "kabin_in":
                    Sfx.Play(Cue.EvLiftDing, 1, pan);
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
                    StartCoroutine(Burst(at, EventInk(after, lib.hazardFlame), 1.4f, 0.35f));
                    foreach (var a in Baskin.BlastArea(f.X, f.Y))
                        if (a.X >= 0 && a.Y >= 0 && a.X < Baskin.N && a.Y < Baskin.N) StartCoroutine(Burst(W(a.X, a.Y), EventInk(after, lib.hazardFlame), 0.9f, 0.3f));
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
            var roots = PageRoots.Where(r => r != null).ToArray();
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
                yield return null;
            }
            for (int i = 0; i < roots.Length; i++) if (roots[i] != null) roots[i].SetPositionAndRotation(saved[i].position, saved[i].rotation);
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
        /// Tesis aşama 12 (Katar): birim açık kenardan düşer: parça kenara kayar (0,18 s), 0,5 birim düşerek eğilir ve söner; etiketleri kalkar.
        /// Makinede "DÜŞTÜ" (itme ve robot düşüşü sesi), ekip üyesinde "VAGONDAN DÜŞTÜ" (ekip düşüşü sesi). Parçanın gövdesi yerine döner ve
        /// gizlenir (sonraki Sync kaldırır; geri alınırsa yeniden kurar).
        /// </summary>
        IEnumerator FallOffEdge(RaidPiece p, Baskin.Fx f, bool member, float delay)
        {
            int version = buildVersion;
            var at = W(f.X, f.Y);
            var edge = W(f.X + f.Dx * 0.5f, f.Y + f.Dy * 0.5f);
            HideUnitLabels(f.Unit);
            if (member) Sfx.Play(Cue.RaidUnitDown, 1, Pan(at));
            else { Sfx.Play(Cue.RaidPush, 1, Pan(at)); Sfx.Play(Cue.RaidRobotDown, 1, Pan(at)); }
            StartCoroutine(Popup(at, member ? Loc.T("VAGONDAN DÜŞTÜ") : Loc.T("DÜŞTÜ"), lib.threat, delay));
            if (!member && orderLabels.TryGetValue(f.Unit, out var cancelled) && shownIntents.TryGetValue(f.Unit, out var cancelledIntent))
            {
                cancelled.gameObject.SetActive(true);
                cancelled.SetOpacity(0.55f); cancelled.SetPaperColor(paperColor);
                cancelled.Show(Loc.F("<s>{0}</s> İPTAL", cancelledIntent.Order), lib.threat, graphiteColor);
            }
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

        /// <summary>Birimin can, durum ve sıra etiketleri ile bayrak iğnesi (kabine binen birim tahtadan kalkar).</summary>
        void HideUnitLabels(int id)
        {
            foreach (var pool in new[] { hpLabels, stateLabels, orderLabels })
                if (pool.TryGetValue(id, out var label) && label != null) label.gameObject.SetActive(false);
            if (flagPins.TryGetValue(id, out var pin) && pin != null) pin.SetActive(false);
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
        /// Yürüyüş yolu boyunca kare kare (sürükleme ve menfezin yakın ucu; aşama 7): <paramref name="path"/> başlangıç hariç kareler.
        /// <paramref name="followerId"/> verilirse (sürüklenen gövde) bir adım arkadan aynı yolu izler: her adımda yürüyenin bir önceki
        /// karesine kayar, <paramref name="followerEnd"/>'e varınca durur; yolda varmadıysa son adımda oraya geçer (kapıya sürüklemede
        /// gövde sürükleyenle aynı karede). Yalnız sunum; sonra Sync.
        /// </summary>
        public IEnumerator AnimateWalk(int unitId, IList<(int x, int y)> path, int followerId = 0, (int x, int y)? followerEnd = null)
        {
            if (path == null || path.Count == 0 || !units.TryGetValue(unitId, out var p) || p == null) yield break;
            RaidPiece follower = null;
            if (followerId != 0 && units.TryGetValue(followerId, out var fp) && fp != null && fp.gameObject.activeSelf) follower = fp;
            var trail = new (int x, int y)?[path.Count];
            if (follower != null)
            {
                var previous = TileOf(p.transform.position);
                bool stopped = followerEnd.HasValue && TileOf(follower.transform.position) == followerEnd.Value;
                for (int i = 0; i < path.Count; i++)
                {
                    if (!stopped) { trail[i] = previous; if (followerEnd.HasValue && previous == followerEnd.Value) stopped = true; }
                    previous = path[i];
                }
                if (followerEnd.HasValue && !stopped) trail[path.Count - 1] = followerEnd.Value;
            }
            int version = buildVersion;
            Busy = true;
            float step = Mathf.Max(machineStepSeconds, 0.14f);
            for (int i = 0; i < path.Count; i++)
            {
                var a = p.transform.position; var b = W(path[i].x, path[i].y);
                var fa = follower != null ? follower.transform.position : Vector3.zero;
                bool drags = follower != null && trail[i].HasValue && TileOf(fa) != trail[i].Value;
                var fb = drags ? W(trail[i].Value.x, trail[i].Value.y) : fa;
                Sfx.Play(Cue.RaidStep, 0.8f, Pan(b));
                if (drags) Sfx.Play(Cue.RaidPush, 0.5f, Pan(fb));
                for (float t = 0; t < 1; t += Time.deltaTime / step)
                {
                    if (version != buildVersion || p == null) yield break;
                    p.transform.position = Vector3.Lerp(a, b, Mathf.SmoothStep(0, 1, t)) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.2f;
                    if (drags && follower != null) follower.transform.position = Vector3.Lerp(fa, fb, Mathf.SmoothStep(0, 1, t));
                    yield return null;
                }
                if (version != buildVersion || p == null) yield break;
                p.transform.position = b; p.X = path[i].x; p.Y = path[i].y;
                if (drags && follower != null) { follower.transform.position = fb; follower.X = trail[i].Value.x; follower.Y = trail[i].Value.y; }
            }
            Busy = false;
        }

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
            var box = Instantiate(lib.lootCrate, marksRoot);
            box.name = "Thrown cargo";
            box.SetWorldLabelsVisible(false);
            foreach (var col in box.GetComponentsInChildren<Collider>(true)) Kill(col);
            box.transform.localScale = box.transform.localScale * 0.35f;
            yield return Arc(box.gameObject, thrower.transform.position + Vector3.up * 0.5f, at + Vector3.up * 0.5f, 0.8f, stepTime * 1.4f);
            if (box != null) Kill(box.gameObject);
            if (version != buildVersion) yield break;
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
        /// bayrakları yürüyüşten önce kalkar; can etiketi robotla gider. Sonra Sync her şeyi yerine oturtur. Hızlı kipte
        /// süreler makine evresi gibi kısalır. Yalnız sunum: durum okunur, yazılmaz.
        /// </summary>
        /// <param name="alsoDead">Evrenin sonraki parçasında düşecek makineler (pusu; aşama 7): önce yeni karelerine yürür, sonra orada batar.</param>
        public IEnumerator AnimateMachineMoves(Baskin.BState after, ICollection<int> alsoDead = null)
        {
            var walkers = MachineWalks(after, alsoDead);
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
                // Can ve UYANDI etiketi robotla kayar (yerleşim ofsetleri korunur)
                var tags = new List<(Transform tag, Vector3 offset)>();
                foreach (var pool in new[] { hpLabels, stateLabels })
                    if (pool.TryGetValue(id, out var tag) && tag != null && tag.gameObject.activeSelf)
                        tags.Add((tag.transform, tag.transform.position - piece.transform.position));
                foreach (var tile in path)
                {
                    var a = piece.transform.position; var b = W(tile.x, tile.y);
                    Sfx.Play(Cue.RaidStep, 0.6f, Pan(b));
                    for (float t = 0; t < 1; t += Time.deltaTime / step)
                    {
                        if (version != buildVersion || piece == null) yield break;
                        var ground = Vector3.Lerp(a, b, Mathf.SmoothStep(0, 1, t));
                        piece.transform.position = ground + Vector3.up * Mathf.Sin(t * Mathf.PI) * machineStepHop;
                        foreach (var (tag, offset) in tags) tag.position = ground + offset;
                        yield return null;
                    }
                    if (version != buildVersion || piece == null) yield break;
                    piece.transform.position = b;
                    foreach (var (tag, offset) in tags) tag.position = b + offset;
                }
                piece.X = path[path.Count - 1].x; piece.Y = path[path.Count - 1].y;
            }
            Busy = false;
        }

        /// <summary>Tahtada gösterildiği kareden yeni karesine yürüyecek robot var mı (yeni oluşanlar Sync'te yerinde belirir)?</summary>
        public bool MachinesWillMove(Baskin.BState after, ICollection<int> alsoDead = null) => MachineWalks(after, alsoDead).Count > 0;

        List<(RaidPiece piece, int id, List<(int x, int y)> path)> MachineWalks(Baskin.BState after, ICollection<int> alsoDead = null)
        {
            var walkers = new List<(RaidPiece piece, int id, List<(int x, int y)> path)>();
            // Asansör kabinindeki makine tahtada değil (parçası gizli): yürümez. Pusuyla düşecek makine (alsoDead) önce yürür
            foreach (var u in after.Units.Where(u => u.Side == 'e' && (!u.Dead || alsoDead != null && alsoDead.Contains(u.Id)) && !u.Cab).OrderBy(u => u.Order))
            {
                if (!units.TryGetValue(u.Id, out var p) || p == null || !p.gameObject.activeSelf) continue;
                var from = TileOf(p.transform.position);
                if (from.x == u.X && from.y == u.Y) continue;
                walkers.Add((p, u.Id, MachinePath(after, from, (u.X, u.Y))));
            }
            return walkers;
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

        /// <summary>Uygulanan (ya da iptal edilen) niyetlerin okları, gölgeleri, rozetleri, bayrakları ve iğneleri.</summary>
        void HideExecutedIntents()
        {
            activeIntentHighlight.gameObject.SetActive(false);
            foreach (var arrow in arrows) arrow.gameObject.SetActive(false);
            foreach (var arrow in arrowShadows) arrow.gameObject.SetActive(false);
            foreach (var arrow in extraArrows) arrow.gameObject.SetActive(false);
            foreach (var badge in badgeLabels) badge.gameObject.SetActive(false);
            foreach (var label in orderLabels.Values) label.gameObject.SetActive(false);
            foreach (var pin in flagPins.Values) pin.SetActive(false);
        }

        void ShowExecuting(int id, int x, int y)
        {
            if (!units.TryGetValue(id, out var actor)) return;
            // Yalnız başlamış efektin hedefi açılır; gelecekteki gizli yön hâlâ okunmaz.
            var from = actor.transform.position + Vector3.up * 0.30f;
            var to = W(x, y) + Vector3.up * 0.16f;
            var direction = (to - from).normalized;
            activeIntentHighlight.gameObject.SetActive(true);
            activeIntentHighlight.Set(from + direction * 0.24f, to - direction * 0.30f, highlighterColor, false, PixelWorld * 12, 0);
            if (orderLabels.TryGetValue(id, out var flag) && shownIntents.TryGetValue(id, out var intent))
            {
                flag.SetPaperColor(lib.threat);
                if (screenLabelPrefab != null) flag.ShowFlag(intent.Order.ToString(), paperColor, lib.threat);
                else flag.Show(Loc.F("{0} ŞİMDİ", intent.Order), paperColor, lib.threat);
                LayoutLabels();
            }
        }

        void FinishExecuting(int id)
        {
            activeIntentHighlight.gameObject.SetActive(false);
            if (intentArrowByUnit.TryGetValue(id, out var arrow)) arrow.SetOpacity(0.35f);
            if (orderLabels.TryGetValue(id, out var flag) && shownIntents.TryGetValue(id, out var intent))
            {
                flag.SetPaperColor(paperColor); flag.SetOpacity(0.55f);
                // Biten niyet: bayrak soluk, rakam çizik
                if (screenLabelPrefab != null) flag.ShowFlag(Loc.F("<s>{0}</s>", intent.Order), lib.threat, lib.threat);
                else flag.Show(Loc.F("<s>{0}</s> UYGULANDI", intent.Order), lib.threat, lib.threat);
                LayoutLabels();
            }
        }

        /// <summary>Örnek tahta ya da sunum köprüsü: komut yürütmeden mevcut niyetin görsel evresini seçer.</summary>
        public void SetIntentPresentation(int id, string state)
        {
            if (!shownIntents.TryGetValue(id, out var intent)) return;
            if (state == "done") FinishExecuting(id);
            else if (state == "now") ShowExecuting(id, intent.TargetX, intent.TargetY);
            else if (state == "cancel" && orderLabels.TryGetValue(id, out var cancelled))
            {
                cancelled.SetOpacity(0.55f);
                if (screenLabelPrefab != null) cancelled.ShowFlag(Loc.F("<s>{0}</s>", intent.Order), lib.threat, graphiteColor);
                else cancelled.Show(Loc.F("<s>{0}</s> İPTAL", intent.Order), lib.threat, graphiteColor);
            }
        }

        public float Pan(Vector3 world) => Sfx.PanOf(cam, world);

        IEnumerator Wait(float s) { yield return new WaitForSeconds(s * stepTime / 0.32f / (FastMachines ? 3.125f : 1)); }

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

        IEnumerator Lunge(RaidPiece p, int x, int y)
        {
            int version = buildVersion;
            var a = p.transform.position;
            var dir = W(x, y) - a; dir.y = 0;
            var b = a + Vector3.ClampMagnitude(dir, 0.45f);
            for (float t = 0; t < 1; t += Time.deltaTime / (stepTime * 0.5f)) { if (version != buildVersion || p == null) yield break; p.transform.position = Vector3.Lerp(a, b, Mathf.Sin(t * Mathf.PI)); yield return null; }
            if (version != buildVersion || p == null) yield break;
            p.transform.position = a;
        }

        IEnumerator Shot(RaidPiece p, int x, int y)
        {
            int version = buildVersion;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Kill(go.GetComponent<Collider>());
            go.transform.SetParent(marksRoot, false);
            go.transform.localScale = Vector3.one * 0.16f;
            go.GetComponent<Renderer>().sharedMaterial = lib.overlay;
            var mf = go.GetComponent<MeshFilter>();
            var mesh = mf.mesh;
            effectMeshes.Add(mesh);
            mesh.SetColors(Enumerable.Repeat(lib.threat, mesh.vertexCount).ToList());
            var a = p.Body.position; var b = W(x, y) + Vector3.up * 0.5f;
            for (float t = 0; t < 1; t += Time.deltaTime / (stepTime * 0.6f)) { if (version != buildVersion || go == null) yield break; go.transform.position = Vector3.Lerp(a, b, t); yield return null; }
            effectMeshes.Remove(mesh); if (mesh != null) Kill(mesh);
            Kill(go);
        }

        IEnumerator Slide(RaidPiece p, Vector3 to, float time)
        {
            int version = buildVersion;
            var a = p.transform.position;
            for (float t = 0; t < 1; t += Time.deltaTime / time) { if (version != buildVersion || p == null) yield break; p.transform.position = Vector3.Lerp(a, to, Ease(t)); yield return null; }
            if (version != buildVersion || p == null) yield break;
            p.transform.position = to;
        }

        IEnumerator Sink(RaidPiece p)
        {
            int version = buildVersion;
            var a = p.Body.localPosition; var s = p.Body.localScale;
            for (float t = 0; t < 1; t += Time.deltaTime / (stepTime * 1.2f))
            {
                if (version != buildVersion || p == null) yield break;
                p.Body.localPosition = a + Vector3.down * (t * 0.6f);
                p.Body.localScale = s * (1 - t * 0.7f);
                yield return null;
            }
            if (version == buildVersion && p != null) p.gameObject.SetActive(false);
        }

        /// <summary>Tahliye (ya da kapıya giriş): uzman kapının kenarına (kare bir geçitteyse o geçidin yönü, tesis sürüm 10: köşe karede
        /// de geçidin kenarı; değilse en yakın tahta kenarı) doğru kayarak küçülür ve kaybolur; üstünde yeşil TAHLİYE (<paramref name="popup"/>
        /// verilirse o: tesis odasında KAPIDA). <paramref name="slide"/> false: yerinde küçülür (geri çekilme).</summary>
        IEnumerator Leave(RaidPiece p, int x, int y, string popup = null, Color? color = null, bool slide = true)
        {
            int version = buildVersion;
            var away = slide ? LeaveDirection(x, y) : Vector3.zero;
            Sfx.Play(Cue.RaidStep, 1, Pan(p.transform.position));
            StartCoroutine(Popup(W(x, y), popup ?? Loc.T("TAHLİYE"), color ?? lib.good, 0));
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

        /// <summary>Kurulan tahtanın geçitleri (çıkışlar ve tesis odasının ileri geçidi); <see cref="LeaveDirection"/> okur.</summary>
        List<IReadOnlyList<Baskin.Pt>> builtGates;

        /// <summary>Tahtayı terk eden uzmanın kayma yönü: kare bir geçitteyse geçidin yönü (<see cref="GateDirection"/>; köşe karede
        /// komşu kenar değil), değilse en yakın tahta kenarı.</summary>
        Vector3 LeaveDirection(int x, int y)
        {
            if (builtGates != null)
                foreach (var g in builtGates)
                    if (g != null && g.Any(t => t.X == x && t.Y == y) && GateDirection(g) is Vector3 d && d != Vector3.zero) return d;
            int edge = Mathf.Min(Mathf.Min(x, Baskin.N - 1 - x), Mathf.Min(y, Baskin.N - 1 - y));
            return x == edge ? new Vector3(-1, 0, 0) : Baskin.N - 1 - x == edge ? new Vector3(1, 0, 0) : y == edge ? new Vector3(0, 0, 1) : new Vector3(0, 0, -1);
        }

        IEnumerator Fall(RaidPiece p)
        {
            int version = buildVersion;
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
            tileObjects[k] = go; tileKinds[k] = kind;
            tileSkins[k] = go.GetComponent<RaidTileSkin>();
            walls[k] = kind == "wall";
        }

        /// <summary>Karoyu durumdan giydirir: komşu maskesi, ayrık blok, raf yönü (<see cref="RaidTileMask.For(Baskin.BState,int,int)"/>)
        /// ve tahtanın kiti. Zemin karosunda giydirme yok.</summary>
        void SkinTile(Baskin.BState B, int k)
        {
            if (B != null && tileSkins[k] != null) tileSkins[k].Apply(RaidTileMask.For(B, k % Baskin.N, k / Baskin.N), Kit);
        }

        /// <summary>Karonun 3 × 3 komşuluğunu giydirir; <paramref name="centre"/> false ise yalnız 8 komşu (canlanan karo kendi hâlinde kalır).</summary>
        void SkinAround(Baskin.BState B, int k, bool centre = true)
        {
            int x = k % Baskin.N, y = k / Baskin.N;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if ((centre || dx != 0 || dy != 0) && InBoard(x + dx, y + dy)) SkinTile(B, Key(x + dx, y + dy));
        }

        /// <summary>Sis bulutu: kareyi örten dört soluk küre (parçaları yarı gizler); <paramref name="strength"/> önizlemede yarım.</summary>
        void SmokeCloud(int k, float strength)
        {
            if (smokeClouds[k] == null)
            {
                var root = new GameObject($"Smoke {k % Baskin.N},{k / Baskin.N}");
                root.transform.SetParent(marksRoot, false);
                root.transform.position = W(k % Baskin.N, k / Baskin.N);
                // Bulut parçaları ve dolapları örtecek yükseklikte (0,3–0,6)
                var offsets = new[] { new Vector3(-0.16f, 0.32f, -0.1f), new Vector3(0.15f, 0.38f, 0.08f), new Vector3(0.02f, 0.6f, -0.02f), new Vector3(-0.05f, 0.3f, 0.18f) };
                for (int i = 0; i < offsets.Length; i++)
                {
                    var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Kill(puff.GetComponent<Collider>());
                    puff.name = "Puff";
                    puff.transform.SetParent(root.transform, false);
                    puff.transform.localPosition = offsets[i];
                    puff.transform.localScale = new Vector3(0.6f, 0.44f, 0.6f) * (i == 2 ? 0.8f : 1f);
                    puff.GetComponent<Renderer>().sharedMaterial = lib.highlight;
                }
                smokeClouds[k] = root;
            }
            var cloud = smokeClouds[k];
            cloud.SetActive(true);
            foreach (var r in cloud.GetComponentsInChildren<Renderer>()) SetColor(r, Alpha(lib.smoke, lib.smoke.a * strength));
        }

        /// <summary>Yıkılan duvar: blok çöker (Sync ardından karoyu zemine çevirir).</summary>
        IEnumerator SinkWall(GameObject wall)
        {
            int version = buildVersion;
            var s = wall.transform.localScale;
            for (float t = 0; t < 1; t += Time.deltaTime / (stepTime * 1.1f))
            {
                if (version != buildVersion || wall == null) yield break;
                wall.transform.localScale = new Vector3(s.x * (1 + t * 0.1f), s.y * (1 - Ease(t) * 0.92f), s.z * (1 + t * 0.1f));
                yield return null;
            }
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

        IEnumerator Collapse(RaidPiece p)
        {
            int version = buildVersion;
            var s = p.Body.localScale;
            p.Flash(Color.white, 0.4f);
            for (float t = 0; t < 1; t += Time.deltaTime / (stepTime * 1.2f)) { if (version != buildVersion || p == null) yield break; p.Body.localScale = new Vector3(s.x * (1 + t * 0.15f), s.y * (1 - t * 0.85f), s.z * (1 + t * 0.15f)); yield return null; }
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

        /// <param name="edge">Kâğıdın kenarı (verilmezse yazı rengi): olay yazıları grafit mürekkep, olayın renginde kenar.</param>
        IEnumerator Popup(Vector3 at, string text, Color color, float delay, Color? edge = null)
        {
            int version = buildVersion;
            if (delay > 0) yield return new WaitForSeconds(delay);
            if (version != buildVersion) yield break;
            var label = NewPaperLabel("Effect popup", 16);
            label.Show(text, color, edge ?? color);
            var a = at + Vector3.up * 1.3f;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.93f)
            {
                if (version != buildVersion || label == null) yield break;
                label.transform.position = a + cam.transform.up * (k * PixelWorld * 12);
                label.SetOpacity(1 - Mathf.Max(0, k - 0.73f) / 0.27f);
                yield return null;
            }
            Kill(label.gameObject);
        }
    }
}
