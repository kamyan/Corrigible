using UnityEngine;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Baskın kamerasının kadrajı (dik izdüşüm): açı, ölçek, uzaklık ve tahta merkezi raid_tokens.json › <c>camera</c>'dan
    /// (<see cref="RaidTheme"/>; Ek 5 · Ek5-B1: PROMPT_rev6_ek5.md §3.2, board7.js). Euler <c>camera.eulerDeg</c> (45; 45; 0),
    /// 1080p'de <c>camera.pixelsPerUnitAt1080</c> (114,905 px/birim), kamera hedeften <c>camera.distance</c> (20) birim geride, tahtanın
    /// (4,4) merkezi ekranda <c>camera.framing.boardCenterAt1080</c>'de (960; 532). Dik izdüşümde uzaklık görüntüyü değiştirmez; 20,
    /// tasarımın 40'ı yerine ana ışığın gölge kademesi için (Ek4-V156, Ek5-V10). Ekran ölçeği CanvasScaler'ın Expand'ı gibi (referans 1920×1080):
    /// 16:10'da dikey, 21:9'da yatay keçe genişler. Ekran ↔ kare dönüşümü (tıklama, etiketler, önizleme) bu kameradan türer.
    /// DeskGame'in CRT dalış ızgarası tokens_sade.json › raid.camera'da pişmiş kalır (Ek4-S147).
    /// Ek5-H2 (Ek5-S40 a): Yalpa'nın yatış turunda kamera kendi bakış ekseni çevresinde yuvarlanır (<see cref="RollDeg"/>, sunum yazar);
    /// tahtanın merkezi ekranda yerinde kalır, HUD ekran tuvalinde düz.
    /// </summary>
    [ExecuteAlways, DefaultExecutionOrder(-100)]
    public sealed class SadeRaidCameraFraming : MonoBehaviour
    {
        [SerializeField] Camera targetCamera;
        [SerializeField] Canvas referenceCanvas;
        [SerializeField] RaidTheme theme;
        [SerializeField] Vector3 boardCenter;

        /// <summary>Tokenın yokluğunda kullanılan değerler (raid_tokens.json › camera, Ek5-B1).</summary>
        public const float DefaultPixelsPerUnit = 114.905f, DefaultDistance = 20f, ReferenceWidth = 1920f, ReferenceHeight = 1080f;

        public Camera Camera => targetCamera;
        public Canvas ReferenceCanvas => referenceCanvas;
        public RaidTheme Theme => theme;
        public float PixelsPerUnit => PixelsPerUnitOf(theme);

        /// <summary>
        /// Ek5-H2 (Ek5-S40 a; YER-7): kameranın kendi bakış ekseni çevresindeki yuvarlanması, derece (Unity Euler z'sine eklenir; artı
        /// görüntüyü saat yönünde döndürür: tahtanın doğu köşesi aşağı, batı köşesi yukarı). Sunum yazar (<see cref="RaidDataSource"/>: Yalpa'nın yatış turunda <see cref="TiltRoll"/>,
        /// öbür turlarda 0); yazılınca kadraj hemen yenilenir. Serileştirilmez: sahne açılışında düz.
        /// </summary>
        public float RollDeg
        {
            get => rollDeg;
            set { if (rollDeg == value) return; rollDeg = value; Refresh(); }
        }
        float rollDeg;

        void OnEnable() => Refresh();
        void LateUpdate() => Refresh();

        public void Refresh()
        {
            if (targetCamera == null || referenceCanvas == null || theme == null) return;
            Frame(targetCamera, theme, boardCenter, rollDeg);
        }

        /// <summary>
        /// Yatış turunun yuvarlanması (Unity Euler z'si, derece): raid_tokens <c>rules.yalpa.rollDeg</c> (tasarımın A11'i: SC.roll 0,0436 rad,
        /// <c>cam.rotateZ</c>; doğuya yatışta görüntü saat yönünde döner). <paramref name="tiltDir"/> Core'un yönü (doğu +1, batı −1;
        /// <c>Baskin.TiltDir</c>); batıya yatışta görüntü ters yöne döner (Ek5-V389). Unity'de artı Euler z görüntüyü saat yönünde döndürür
        /// (ekran izdüşümüyle doğrulandı): z = yön × rollDeg. Token yoksa 0.
        /// </summary>
        public static float TiltRoll(RaidTheme theme, int tiltDir) => Mathf.Sign(tiltDir) * Number(theme, "rules.yalpa.rollDeg", 0);

        /// <summary>
        /// Kamerayı tokenlarla kadrajlar (bileşenin ve testin ortak yolu): dik izdüşüm, boy, açı ve konum. Değer değişmedikçe yazmaz
        /// (her karede kirli işaret üretmesin). <paramref name="rollDeg"/> (Ek5-H2) bakış ekseni çevresinde yuvarlanma: sağ ve yukarı
        /// eksenler yuvarlanmış kameradan, tahtanın merkezi ekranda aynı yerde kalır.
        /// </summary>
        public static void Frame(Camera camera, RaidTheme theme, Vector3 boardCenter, float rollDeg = 0)
        {
            float ppu = PixelsPerUnitOf(theme);
            float scale = ScreenScale(camera);
            if (!camera.orthographic) camera.orthographic = true;
            float size = Size(camera.pixelHeight, scale, ppu);
            if (camera.orthographicSize != size) camera.orthographicSize = size;
            var t = camera.transform;
            // Euler(x, y, z + roll) = Euler(x, y, z) · Rz(roll): kameranın kendi z'si (bakış ekseni) çevresinde
            var rotation = Quaternion.Euler(Number(theme, "camera.eulerDeg[0]", 45), Number(theme, "camera.eulerDeg[1]", 45),
                Number(theme, "camera.eulerDeg[2]", 0) + rollDeg);
            if (t.rotation != rotation) t.rotation = rotation;
            // Tahta merkezinin ekrandaki yeri (1080p referans px): ekranın ortasından sağa dx, yukarı dy kayar
            float dx = Number(theme, "camera.framing.boardCenterAt1080[0]", ReferenceWidth / 2) - ReferenceWidth / 2;
            float dy = ReferenceHeight / 2 - Number(theme, "camera.framing.boardCenterAt1080[1]", 532);
            float distance = Number(theme, "camera.distance", DefaultDistance);
            var position = boardCenter - t.forward * distance - t.right * (dx / ppu) - t.up * (dy / ppu);
            if (t.position != position) t.position = position;
        }

        /// <summary>Çizilen karenin ölçeği, CanvasScaler'ın Expand'ı gibi: 1920×1080'de 1, 3840×2160'ta 2 (kameranın dokusu varsa dokunun boyundan).</summary>
        public static float ScreenScale(Camera camera) => Mathf.Min(camera.pixelWidth / ReferenceWidth, camera.pixelHeight / ReferenceHeight);

        /// <summary>1080p ölçeği: <c>camera.pixelsPerUnitAt1080</c> (tema yoksa varsayılan).</summary>
        public static float PixelsPerUnitOf(RaidTheme theme) => Number(theme, "camera.pixelsPerUnitAt1080", DefaultPixelsPerUnit);

        static float Number(RaidTheme theme, string key, float fallback) => theme != null ? theme.Number(key, fallback) : fallback;

        public static float Size(float pixelHeight, float canvasScale, float pixelsPerUnit) =>
            pixelHeight / Mathf.Max(.001f, canvasScale) / (2 * pixelsPerUnit);
    }
}
