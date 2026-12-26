using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Corrigible.Desk
{
    /// <summary>
    /// Teleks daktilosundan basılan devir fişi (gerçek dünya kâğıdı).
    /// <para>
    /// Revizyon 3 · R19b (devir fişi, PLAN §1.5–§1.6); teleks modeli değişimi (daktilo): kol inince fiş beklemeye girer, makine
    /// izin verince (<see cref="ShiftReceiptMachine.FeedHold"/>: önce teleks satırı biter, kamera masaya varır) daktilonun
    /// silindirinden, teleks kâğıdının yerinden yazılarak çıkar (tek kâğıt akışı: o anki teleks kâğıdı düşer, <see cref="HoldsPlaten"/>;
    /// <see cref="BeginFeed"/>, <c>motion.shiftClose.slipTypeS</c>, <c>shiftClose.slip.typeLines</c> satır adımı, <see cref="TypedFeed"/>;
    /// çıkış SlipStart'ın 40 mm içinden başlar, yol 260 mm) ve teleks kâğıdının dinlenme pozunda dik durur (dil pozu; fiş teleks
    /// kâğıdıyla aynı boyda, 260 × 225 mm). Tıkla ele gelir (<see cref="TakeToHand"/>; kameranın önünde ekran yüksekliğinin %67'si, canlı kamerayı izler), tık / Esc /
    /// sağ tık daktiloya döndürür (<see cref="PutBack"/>; tık ve tuşları köprü okur, kâğıt yalnız <see cref="Clicked"/> yayar), EVRAK
    /// üstüne bırakılınca tepsinin üst kâğıdına iner (<see cref="FileToTray"/>), EVRAK dışına ya da reddedilen bırakışta 0,25 s kavisle
    /// daktiloya döner (<see cref="ReturnToTongue"/>; bulgu 17: hiçbir bırakış fişi askıda bırakmaz). Arşivdeki fiş elde salt okunur
    /// gösterilir (<see cref="ReadArchived"/>, Karar D7-A). Yüzü <see cref="HandoverSlipFace"/> yazar. Adlardaki "dil" (Tongue)
    /// fişin çıkış yerindeki duruşudur: eski şalter ağzının dili, şimdi daktilonun silindiri.
    /// </para>
    /// <para>
    /// Zaman <see cref="Advance"/> ile ilerler: oyunda <c>LateUpdate</c> gerçek zamanla (kamera rig'inden sonra, el pozu o karenin
    /// kamerasına oturur), EditMode testlerinde doğrudan. Kökün çerçevesi HandoverSlip modelinin çerçevesidir (yüz −z, üst +y).
    /// Sunum kararı vermez: bırakışın kabulüne <see cref="ShiftReceiptMachine"/>, tıkın anlamına köprü karar verir.
    /// </para>
    /// <para>
    /// Rev6 K6: <c>held</c> (<see cref="HeldSlipOverlay"/>) bağlıyken elde (Hand, okuma varışta, sürükleme) dünya kâğıdı gizlenir, ekran
    /// kâğıdı gösterilir (<see cref="OnScreen"/>); dünya kâğıdı gizliyken de el çapasında, ekran kâğıdının altında ve onun genişliğine
    /// eşit uzaklıkta durur (<see cref="HandTarget"/>), dosyalama ve dönüş hareketleri oradan başlar. Katman tık ve sürüklemeyi kâğıdın
    /// işleyicilerine iletir; durum makinesi değişmez. <c>held</c> boşken eski el pozu (dünya kâğıdı, %67).
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class ShiftReceiptPaper : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        /// <summary>Fişin yeri ve hareketi.</summary>
        public enum Where { Hidden, Feeding, Tongue, ToHand, Hand, Dragging, ToTray, Tray, Returning, Reading }

        /// <summary>Fişin görünüşü: <see cref="Instant"/> dilde anında (yükleme, dil, aynı kimlik), <see cref="AfterLever"/> kol inince çıkar.</summary>
        public enum Entry { Instant, AfterLever }

        enum Goal { Fixed, Tongue, Hand }

        [SerializeField] Transform output, dragSurface;
        [SerializeField] Collider hitArea;
        [SerializeField] TMP_Text heading, body;
        [SerializeField] Camera view;
        [Header("Revizyon 3 · R19 devir fişi")]
        [Tooltip("Daktilonun içindeki çapa (Teleprinter/Slip feed/SlipStart): çıkışın başı. Dil pozu output'tan (SlipExit, silindirin önü).")]
        [SerializeField] Transform start;
        [SerializeField] HandoverSlipFace face;
        [SerializeField] EvrakTray tray;
        [Tooltip("Dil pozu: çıkış çapasından ofset (çapa yereli, m; daktiloda fiş merkezi 20 mm yukarıda, token shiftClose.slip.tongueOffsetMm) ve dönüş (çapa yereli).")]
        [SerializeField] Vector3 tongueOffset = new Vector3(0, 0.02f, 0), tongueEuler = Vector3.zero;
        [Tooltip("Çıkışın başında fişin SlipStart'tan daktilonun içine doğru kalan payı (m; Karar D12, ilk karede görünmez).")]
        [SerializeField] float feedHiddenM = 0.04f;
        [Tooltip("El pozu: fişin ekran yüksekliğindeki payı (R19b #3: %67).")]
        [SerializeField, Range(0.3f, 0.9f)] float handHeightFraction = 0.67f;
        [Tooltip("El pozu: kamera eksenlerinde ofset (m; sağ, yukarı). Kamera eksenleri bilinçli: el canlı kamerayı izler.")]
        [SerializeField] Vector2 handOffset = new Vector2(0.02f, -0.004f);
        [Tooltip("El pozu: kameraya göre eğim (derece; Karar D5: x 0°, z −2,9° 100 mm'lik fişte; tek kâğıt akışında 260 mm'lik fişte aynı köşe düşüşü için −1,1°).")]
        [SerializeField] Vector3 handEuler = new Vector3(0, 0, -1.1f);
        [Header("Rev6 · K6 ekran kâğıdı")]
        [Tooltip("Elde (Hand, Reading, Dragging) fişi gösteren ekran katmanı; boşsa eski el pozu (dünya kâğıdı, %67).")]
        [SerializeField] HeldSlipOverlay held;
        [Tooltip("Ekran kâğıdı gösterilirken gizlenen dünya görünüşü (HandoverSlipView örneği); boşsa face'in nesnesi.")]
        [SerializeField] GameObject worldVisual;

        /// <summary>El pozunun varsayılan ofseti (kamera sağ/yukarı, m) ve eğimi (Karar D5).</summary>
        public static readonly Vector2 DefaultHandOffset = new Vector2(0.02f, -0.004f);
        public static readonly Vector3 DefaultHandEuler = new Vector3(0, 0, -1.1f);

        Where where = Where.Hidden;
        bool feedPending, readOnly, dragActive, onScreen;
        HandoverSlipFacts liveFacts, archivedFacts;

        // hareket (o anki pozdan hedefe)
        bool moving;
        Goal goal;
        Pose moveFrom, moveTo;
        float moveElapsed, moveSeconds, moveArcM;
        int moveLines;
        CardEase moveEase;
        Where arriveAs;
        bool arriveSound;
        ShiftSound arriveCue;

        // sürükleme
        Vector2 dragScreen;
        Pose dragFrom;
        float dragElapsed;

        // arşiv okuma
        Pose readFrom;

        public string ReceiptId { get; private set; }
        /// <summary>Kullanıcı fişi sürüklüyor (bırakış kararı verilene dek <see cref="State"/> <see cref="Where.Dragging"/> kalır).</summary>
        public bool IsDragging => dragActive;
        /// <summary>Tık ve sürükleme alınır (köprü her karede yazar: dosyalama sürmüyor, masa kilitli değil).</summary>
        public bool Interactable { get; set; } = true;
        /// <summary>Sürükleme başladı (true) / bitti (false). Bitişte <see cref="Released"/>'tan önce gelir.</summary>
        public event Action<bool> DragChanged;
        /// <summary>Sürükleme bırakıldı (ekran konumu); dinleyen dosyalar ya da dile döndürür, dinleyen yoksa fiş dile döner.</summary>
        public event Action<Vector2> Released;
        /// <summary>R19: sürüklemesiz sol tık (ele al / dile döndür; anlamını köprü verir).</summary>
        public event Action Clicked;
        /// <summary>R19: sürüklerken işaretçinin ekran konumu (EVRAK hedef ışığı için).</summary>
        public event Action<Vector2> Dragged;
        /// <summary>R19: ses olayı (köprü <c>Sfx</c>'e çevirir).</summary>
        public event Action<ShiftSound> Sound;
        /// <summary>R19: <see cref="State"/> değişti (makine isteğe bağlı lambasını buna göre yakar).</summary>
        public event Action<Where> StateChanged;

        /// <summary>Fişin yeri.</summary>
        public Where State => where;
        /// <summary>Arşivden okunan fiş (sürüklenmez, dosyalanmaz; <see cref="PutBack"/> tepsiye döndürüp gizler).</summary>
        public bool ReadOnly => readOnly;
        /// <summary>Basılan fiş kol aşağıya varmayı bekliyor (<see cref="Present(string, HandoverSlipFacts, Entry)"/> AfterLever).</summary>
        public bool FeedPending => feedPending;
        /// <summary>Canlı fiş daktilonun silindirinde (çıkıyor ya da duruyor; teleks kâğıdının yerinde, o anki teleks kâğıdı düşer).</summary>
        public bool InPrinter => !readOnly && !string.IsNullOrEmpty(ReceiptId) && (where == Where.Feeding || where == Where.Tongue);
        /// <summary>
        /// Canlı fiş masada ve EVRAK'a girmedi (daktilodan çıkıyor ya da orada duruyor, elde, sürükleniyor ya da daktiloya dönüyor).
        /// Bekleyen besleme, tepsiye iniş, tepside duruş ve arşiv okuma sayılmaz.
        /// </summary>
        public bool LiveSlipOut => !readOnly && !string.IsNullOrEmpty(ReceiptId)
            && where != Where.Hidden && where != Where.ToTray && where != Where.Tray;
        /// <summary>
        /// Canlı fiş silindiri tutuyor (tek kâğıt akışı): basıldı, görünür ve EVRAK'a dosyalanmadı (beslenirken, dilde, ele giderken,
        /// elde, sürüklenirken, dönerken, tepsiye inerken ve tepside ret beklerken). Bekleyen besleme ve arşiv okuma tutmaz. Tutarken
        /// teleks kâğıdı silindirde yoktur, yeni teleks satırları kâğıda basılmaz.
        /// </summary>
        public bool HoldsPlaten => !readOnly && !string.IsNullOrEmpty(ReceiptId) && where != Where.Hidden;
        /// <summary>Yüzde yazan veri (arşiv okunurken arşivdeki fiş).</summary>
        public HandoverSlipFacts Facts => readOnly ? archivedFacts : liveFacts;
        public Camera View => view;
        /// <summary>Son başlayan hareketin süresi (s; testler ve sunum ölçümü).</summary>
        public float MoveSeconds => moveSeconds;

        /// <summary>Dil pozu: daktilonun silindirindeki duruş (çıkış çapası + ofset, dönüş çapanınki · <c>tongueEuler</c>).</summary>
        public Pose TongueTarget => TonguePose(output, tongueOffset, tongueEuler);
        /// <summary>
        /// El pozu o anki kameradan (kamera yoksa şimdiki poz). Rev6 K6: ekran kâğıdı bağlıyken ekran kâğıdının dinlenme dikdörtgeninin
        /// altında (<see cref="HeldSlipOverlay.AnchorPose"/>), yoksa eski %67 pozu.
        /// </summary>
        public Pose HandTarget => view == null ? Current
            : held != null
                ? HeldSlipOverlay.AnchorPose(view.transform.position, view.transform.rotation, view.fieldOfView, view.pixelWidth, view.pixelHeight,
                    held.RestRectPx(view.pixelWidth, view.pixelHeight), SlipWidthM, HeldSlipOverlay.RotationDeg)
                : HandPose(view.transform.position, view.transform.rotation, view.fieldOfView, handHeightFraction, SlipHeightM, handOffset, handEuler);
        /// <summary>Rev6 K6: elde gösteren ekran katmanı (boşsa eski el pozu).</summary>
        public HeldSlipOverlay Held => held;
        /// <summary>Rev6 K6: ekran kâğıdı gösteriliyor (dünya kâğıdı ve çarpıştırıcısı gizli).</summary>
        public bool OnScreen => onScreen;
        /// <summary>Sürüklemenin son ekran noktası (ekran kâğıdı imleci izler).</summary>
        public Vector2 DragScreen => dragScreen;
        /// <summary>
        /// Çıkışın başladığı nokta: SlipStart çapası + daktilonun içine <c>feedHiddenM</c> (Karar D12). SlipStart yoksa çıkışın ekseninde
        /// (<c>output.right</c>) <c>shiftClose.slip.travelMm</c> + pay. Dönüş dil dönüşüdür.
        /// </summary>
        public Vector3 FeedFrom
        {
            get
            {
                if (output == null) return transform.position;
                var exit = output.position;
                var anchor = start != null ? start.position : exit + output.right * TravelM;
                var inward = anchor - exit;
                inward = inward.sqrMagnitude > 1e-10f ? inward.normalized : output.right;
                return anchor + inward * Mathf.Max(0, feedHiddenM);
            }
        }
        /// <summary>Çıkış yolunun uzunluğu (m; çıkış başından dil pozuna). D12 ile ≈ 0,26 (40 + 200 + 20 mm).</summary>
        public float FeedPathM => Vector3.Distance(FeedFrom, TongueTarget.position);

        Pose Current => new Pose(transform.position, transform.rotation);

        // ------------------------------------------------------------------ tema

        static float Num(string key, float fallback)
        {
            var t = SiginakTheme.Active;
            return t != null ? t.NumberOf(key, fallback) : fallback;
        }

        static float ExitS => Num("motion.shiftClose.slipExitS", 0.35f);
        /// <summary>Daktilodan yazılarak çıkışın süresi (yoksa eski ağız çıkışı <c>slipExitS</c>).</summary>
        static float TypeS => Num("motion.shiftClose.slipTypeS", ExitS);
        /// <summary>Çıkışın satır adımı sayısı (0: tek ease-out kayış).</summary>
        static int TypeLines => Mathf.Max(0, Mathf.RoundToInt(Num("shiftClose.slip.typeLines", 0)));
        /// <summary>Satır adımının kayış payı (kalanı duruş: harfler basılıyor; <c>motion.shiftClose.slipLineSlideFraction</c>).</summary>
        public static float LineSlideFraction => Mathf.Clamp01(Num("motion.shiftClose.slipLineSlideFraction", 0.35f));
        static float ToHandS => Num("motion.shiftClose.slipToHandS", 0.25f);
        /// <summary>Daktiloya uzun dönüşün hızı (m/s) ve süre üst sınırı (s): masanın öbür ucundan dönüş yola göre uzar.</summary>
        static float ReturnMps => Num("motion.shiftClose.slipReturnMps", 3f);
        static float ReturnMaxS => Num("motion.shiftClose.slipReturnMaxS", 0.45f);
        static float ToTrayS => Num("motion.shiftClose.slipToTrayS", 0.2f);
        static float ReturnArcS => Num("motion.board.returnArcS", 0.25f);
        /// <summary>Dönüş kavsinin tepe yüksekliği: panonun geri kavsiyle aynı (<c>cards.heldLiftMm</c>; tasarımda kavis yok).</summary>
        static float ReturnArcM => Num("cards.heldLiftMm", 10f) * 0.001f;
        /// <summary>Sürükleme başında fişin EVRAK üstü dönüşüne geçişi (temada yok; yedek 0,1 s, PLAN §1.5).</summary>
        static float PickS => Num("motion.shiftClose.slipPickS", 0.1f);
        static float TravelM => Num("shiftClose.slip.travelMm", 120f) * 0.001f;
        static float SlipHeightM => Num("shiftClose.slip.sizeMm[1]", 225f) * 0.001f;
        static float SlipWidthM => Num("shiftClose.slip.sizeMm[0]", 260f) * 0.001f;

        // ------------------------------------------------------------------ kurulum

        public void Configure(Transform origin, Transform surface, Collider hit, TMP_Text title, TMP_Text text, Camera camera)
        { output = origin; dragSurface = surface; hitArea = hit; heading = title; body = text; view = camera; }

        /// <summary>R19 bağları (tek seferlik sahne script'i ve testler).</summary>
        public void ConfigureSlip(Transform startAnchor, HandoverSlipFace slipFace, EvrakTray inbox)
        { start = startAnchor; face = slipFace; tray = inbox; }

        /// <summary>Rev6 K6 bağları (tek seferlik sahne script'i ve testler): ekran katmanı ve gizlenecek dünya görünüşü.</summary>
        public void ConfigureHeld(HeldSlipOverlay overlay, GameObject visual)
        {
            held = overlay; worldVisual = visual;
            ApplyHeld();
        }

        /// <summary>İki yüzü (dünya ve ekran kâğıdı) aynı veriyle bağlar.</summary>
        void BindFaces(HandoverSlipFacts f)
        {
            if (face) face.Bind(f);
            if (held) held.Bind(f);
        }

        /// <summary>Revizyon 2 kâğıdı: başlık ve gövde metniyle (veri yok, kol inince çıkar).</summary>
        public void Present(string id, string title, string text)
        {
            if (heading) heading.text = title;
            if (body) body.text = text;
            Present(id, null, Entry.AfterLever);
        }

        /// <summary>
        /// Fişi gösterir ya da (<paramref name="id"/> boşsa) gizler. Kimlik değiştiyse (ya da fiş gizlenmişse)
        /// <paramref name="entry"/>'ye göre kol inişini bekler ya da dilde belirir; aynı kimlik yalnız yüzü yeniler (dil değişimi,
        /// tazeleme) ve fişi bulunduğu yerde bırakır. Arşiv okunurken boş kimlik okumayı bozmaz.
        /// </summary>
        public void Present(string id, HandoverSlipFacts facts, Entry entry)
        {
            bool has = !string.IsNullOrEmpty(id);
            if (readOnly)
            {
                ReceiptId = id; liveFacts = facts;
                if (!has) return;
                EndReading();
                BindFaces(facts);
                ShowLive(entry);
                return;
            }
            bool changed = ReceiptId != id || (has && where == Where.Hidden && !feedPending);
            ReceiptId = id; liveFacts = facts;
            BindFaces(facts);
            if (!has) { HideNow(); return; }
            if (changed) ShowLive(entry);
        }

        void ShowLive(Entry entry)
        {
            CancelDrag();
            moving = false;
            if (entry == Entry.Instant)
            {
                feedPending = false;
                Show();
                Place(TongueTarget);
                SetWhere(Where.Tongue);
                return;
            }
            feedPending = true;
            SetWhere(Where.Hidden);
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        /// <summary>
        /// Besleme izni geldi (kol aşağıda, teleks satırı bitti, kamera masada): bekleyen fiş daktilodan satır satır yazılarak
        /// silindirde dik duruşuna çıkar (başta yazıcı, sonda kopma sesi). Bekleyen fiş yoksa yok sayılır.
        /// </summary>
        public void BeginFeed()
        {
            if (!feedPending || readOnly || string.IsNullOrEmpty(ReceiptId)) return;
            feedPending = false;
            Show();
            var to = TongueTarget;
            var from = new Pose(FeedFrom, to.rotation);
            Place(from);
            SetWhere(Where.Feeding);
            Emit(ShiftSound.SlipPrint);
            StartMove(from, Goal.Tongue, default, TypeS, CardEase.EaseOut, 0, Where.Tongue, true, ShiftSound.SlipTear, TypeLines);
        }

        /// <summary>
        /// Fiş ele gelir (0,25 s, ease-in-out; hedef her karede canlı kameradan, kamera K6'ya giderken izler). Çıkarken, dildeyken ya
        /// da dile dönerken geçerli; çıkış kesilirse kopma sesi gelir.
        /// </summary>
        public void TakeToHand()
        {
            if (readOnly || string.IsNullOrEmpty(ReceiptId) || view == null) return;
            if (where != Where.Feeding && where != Where.Tongue && where != Where.Returning) return;
            if (where == Where.Feeding) Emit(ShiftSound.SlipTear);
            var from = Current;
            SetWhere(Where.ToHand);
            Emit(ShiftSound.SlipLift);
            StartMove(from, Goal.Hand, default, ToHandS, CardEase.EaseInOut, 0, Where.Hand, false, default);
        }

        /// <summary>
        /// Eldeki fiş daktiloya döner (<c>slipToHandS</c> 0,25 s; uzun yolda <see cref="ReturnSeconds"/>); arşivden okunuyorsa tepsiye
        /// döner ve gizlenir. Başka yerde yok sayılır.
        /// </summary>
        public void PutBack()
        {
            if (readOnly)
            {
                if (where != Where.Reading) return;
                var back = Current;
                SetWhere(Where.Returning);
                Emit(ShiftSound.SlipReturn);
                StartMove(back, Goal.Fixed, readFrom, ToHandS, CardEase.EaseInOut, 0, Where.Hidden, false, default);
                return;
            }
            if (where != Where.Hand && where != Where.ToHand) return;
            var from = Current;
            SetWhere(Where.Returning);
            Emit(ShiftSound.SlipReturn);
            StartMove(from, Goal.Tongue, default, ReturnSeconds(Vector3.Distance(from.position, TongueTarget.position), ToHandS),
                CardEase.EaseInOut, 0, Where.Tongue, false, default);
        }

        /// <summary>Kabul edilen bırakış: fiş EVRAK tepsisinin üst kâğıdına iner (0,2 s, ease-out; varınca “şap”).</summary>
        public void FileToTray()
        {
            if (readOnly || string.IsNullOrEmpty(ReceiptId)) return;
            if (where == Where.Hidden || where == Where.ToTray || where == Where.Tray) return;
            FinishDragState();
            var from = Current;
            var to = tray != null ? tray.SlipDropPose : from;
            SetWhere(Where.ToTray);
            StartMove(from, Goal.Fixed, to, ToTrayS, CardEase.EaseOut, 0, Where.Tray, true, ShiftSound.SlipFile);
        }

        /// <summary>
        /// Reddedilen bırakış ya da dosyalama reddi (bulgu 17): fiş bulunduğu yerden daktiloya döner (<c>motion.board.returnArcS</c>;
        /// uzun yolda <see cref="ReturnSeconds"/>; ortada <c>cards.heldLiftMm</c> kavis). Gizlenmiş canlı fiş daktiloda belirir; çıkan
        /// fiş çıkışını bitirir; arşiv fişi tepsiye döner.
        /// </summary>
        public void ReturnToTongue()
        {
            if (readOnly) { PutBack(); return; }
            if (string.IsNullOrEmpty(ReceiptId)) return;
            switch (where)
            {
                case Where.Feeding:
                    return;
                case Where.Hidden:
                    if (feedPending) return;
                    Show(); Place(TongueTarget); SetWhere(Where.Tongue);
                    return;
                case Where.Tongue:
                    if (!moving) return;
                    break;
                case Where.Returning:
                    if (moving && goal == Goal.Tongue) return;
                    break;
            }
            FinishDragState();
            var from = Current;
            SetWhere(Where.Returning);
            Emit(ShiftSound.SlipReturn);
            StartMove(from, Goal.Tongue, default, ReturnSeconds(Vector3.Distance(from.position, TongueTarget.position), ReturnArcS),
                CardEase.EaseInOut, ReturnArcM, Where.Tongue, false, default);
        }

        /// <summary>
        /// Fiş gizlenir (dosyalama başarısında tam karanlıkta): canlı fiş kâğıttan düşer (kimlik boşalır; Core fişi zaten tüketti),
        /// böylece EVRAK'tan arşiv okuması hemen açılabilir. Okunan arşiv fişi de kapanır, tepsideki kopya geri gelir.
        /// </summary>
        public void Hide()
        {
            bool wasReading = readOnly;
            readOnly = false;
            ReceiptId = null;
            liveFacts = null;
            HideNow();
            if (wasReading && tray) tray.SetFiledHidden(false);
            ApplyHeld();
        }

        /// <summary>
        /// Arşivdeki fişi <paramref name="from"/> pozundan (tepsideki kopya) ele getirir; salt okunur, sürüklenmez. Okunurken
        /// tepsideki kopya gizlenir. Canlı (basılı) fiş varken yok sayılır.
        /// </summary>
        public void ReadArchived(HandoverSlipFacts facts, Pose from)
        {
            if (facts == null || view == null || !string.IsNullOrEmpty(ReceiptId)) return;
            CancelDrag();
            feedPending = false;
            readOnly = true;
            archivedFacts = facts;
            readFrom = from;
            BindFaces(facts);
            if (tray) tray.SetFiledHidden(true);
            Show();
            Place(from);
            moving = true;   // Rev6 K6: ekran kâğıdı yalnız varışta (SetWhere'in ApplyHeld'i hareketi görsün)
            SetWhere(Where.Reading);
            Emit(ShiftSound.SlipLift);
            StartMove(from, Goal.Hand, default, ToHandS, CardEase.EaseInOut, 0, Where.Reading, false, default);
        }

        // ------------------------------------------------------------------ pozlar (saf)

        /// <summary>
        /// Daktiloya dönüşün süresi (saf): yol / <c>motion.shiftClose.slipReturnMps</c> (3 m/s), en az <paramref name="baseS"/> (kısa
        /// yolun eski süresi, 0,25 s), en çok <c>motion.shiftClose.slipReturnMaxS</c> (0,45 s = kameranın K6 → K1 geçişi). Fiş masanın
        /// öbür ucundaki EVRAK'tan ya da K6'daki elden ~1,4 m döner; 0,25 s'de saniyede 6 m'yle kayboluyordu.
        /// </summary>
        public static float ReturnSeconds(float distanceM, float baseS) => ReturnSeconds(distanceM, baseS, ReturnMps, ReturnMaxS);

        /// <summary><see cref="ReturnSeconds(float, float)"/>; hız (m/s) ve üst sınır (s) verilir.</summary>
        public static float ReturnSeconds(float distanceM, float baseS, float speedMps, float maxS) =>
            Mathf.Clamp(Mathf.Max(0, distanceM) / Mathf.Max(0.01f, speedMps), baseS, Mathf.Max(baseS, maxS));

        /// <summary>
        /// El pozu: fiş kameranın önünde, yüksekliği ekranın <paramref name="heightFraction"/> kesri olacak uzaklıkta
        /// (<c>d = slipHeightM / (heightFraction · 2 · tan(fov / 2))</c>; 225 mm'lik fişle K6'da ≈ 0,44 m), kamera eksenlerinde hafif sağda ve
        /// aşağıda (<see cref="DefaultHandOffset"/>), yüzü kameraya dönük, düzlem içinde −1,1° (<see cref="DefaultHandEuler"/>; Karar D5'in −2,9°'si 100 mm'lik fişin köşe düşüşüydü, 260 mm'de
        /// sağa yaslı değerleri satırların altına kaydırıyordu).
        /// Saf: yalnız verilen kameradan hesaplanır.
        /// </summary>
        public static Pose HandPose(Vector3 camPos, Quaternion camRot, float fovDeg, float heightFraction = 0.67f, float slipHeightM = 0.225f)
            => HandPose(camPos, camRot, fovDeg, heightFraction, slipHeightM, DefaultHandOffset, DefaultHandEuler);

        /// <summary><see cref="HandPose(Vector3, Quaternion, float, float, float)"/>; ofset (m, kamera sağ/yukarı) ve eğim (derece) verilir.</summary>
        public static Pose HandPose(Vector3 camPos, Quaternion camRot, float fovDeg, float heightFraction, float slipHeightM,
            Vector2 offsetM, Vector3 tiltEuler)
        {
            float d = slipHeightM / (Mathf.Max(0.01f, heightFraction) * 2 * Mathf.Tan(Mathf.Clamp(fovDeg, 1, 179) * 0.5f * Mathf.Deg2Rad));
            // Kökün +z'si kameranın ileri ekseni: fişin yüzü (−z) kameraya bakar, üstü (+y) kameranın yukarısı.
            return new Pose(camPos + camRot * new Vector3(offsetM.x, offsetM.y, d), camRot * Quaternion.Euler(tiltEuler));
        }

        /// <summary>Dil pozu: çıkış çapası + <paramref name="offset"/> (çapa yereli), dönüş çapanın dönüşü · <paramref name="euler"/>.</summary>
        public static Pose TonguePose(Transform output, Vector3 offset, Vector3 euler)
        {
            if (output == null) return Pose.identity;
            return new Pose(output.position + output.rotation * offset, output.rotation * Quaternion.Euler(euler));
        }

        /// <summary>
        /// Daktilodan yazılarak çıkışın yol kesri (saf): <paramref name="t"/> ∈ [0, 1] süresince <paramref name="lines"/> satır adımı;
        /// her adımın ilk <paramref name="slide"/> kesrinde fiş bir satır ease-out kayar, kalanında durur (harfler basılıyor).
        /// <paramref name="lines"/> 0 ise tek ease-out kayış. Monoton, 0'da 0, 1'de 1.
        /// </summary>
        public static float TypedFeed(float t, int lines) => PlatenFeed.TypedFeed(t, lines, LineSlideFraction);

        /// <summary><see cref="TypedFeed(float, int)"/>; satır adımının kayış payı verilir (<see cref="PlatenFeed.TypedFeed"/>).</summary>
        public static float TypedFeed(float t, int lines, float slide) => PlatenFeed.TypedFeed(t, lines, slide);

        // ------------------------------------------------------------------ zaman

        void LateUpdate()
        {
            Advance(Time.unscaledDeltaTime);
            StepRattle();
        }

        float rattleAt = -1;
        Quaternion rattleRest;

        /// <summary>
        /// Daktilodaki fiş titrer (odanın tek işaretinin 20 saniyelik hatırlatması; ilk saatler planı, aşama 1). Yalnız dünya görünüşü döner;
        /// fişin yeri ve durumu değişmez, fiş daktiloda durmuyorsa yok sayılır.
        /// </summary>
        public void Rattle()
        {
            if (where != Where.Tongue || moving || worldVisual == null || rattleAt >= 0) return;
            rattleRest = worldVisual.transform.localRotation;
            rattleAt = Time.unscaledTime;
        }

        void StepRattle()
        {
            if (rattleAt < 0) return;
            float w = CueShake.Wave(Time.unscaledTime - rattleAt, out bool done);
            if (where != Where.Tongue || moving) done = true;
            worldVisual.transform.localRotation = done ? rattleRest
                : rattleRest * Quaternion.Euler(0, 0, w * SiginakTheme.Active.NumberOf("deskCue.paperDeg", 1.5f));
            if (done) rattleAt = -1;
        }

        /// <summary>Fiş hareketini <paramref name="dt"/> saniye ilerletir (oyunda <c>LateUpdate</c> gerçek zamanla; EditMode testleri doğrudan).</summary>
        public void Advance(float dt)
        {
            if (dt < 0) dt = 0;
            if (moving) StepMove(dt);
            else if (where == Where.Dragging) StepDrag(dt);
            else if (where == Where.Hand || where == Where.Reading) Place(HandTarget);
            ApplyHeld();   // okumada hareket bitince Arrive aynı durumu yazar (olay çıkmaz)
        }

        void StartMove(Pose from, Goal g, Pose fixedTo, float seconds, CardEase ease, float arcM, Where arrive, bool sound, ShiftSound cue, int lines = 0)
        {
            moving = true;
            moveLines = lines;
            goal = g;
            moveFrom = from;
            moveTo = fixedTo;
            moveElapsed = 0;
            moveSeconds = Mathf.Max(0, seconds);
            moveEase = ease;
            moveArcM = arcM;
            arriveAs = arrive;
            arriveSound = sound;
            arriveCue = cue;
            if (moveSeconds <= 0) StepMove(0);
        }

        Pose GoalPose => goal == Goal.Tongue ? TongueTarget : goal == Goal.Hand ? HandTarget : moveTo;

        void StepMove(float dt)
        {
            moveElapsed += dt;
            float t = moveSeconds > 0 ? Mathf.Clamp01(moveElapsed / moveSeconds) : 1;
            var to = GoalPose;
            if (t >= 1)
            {
                moving = false;
                Place(to);
                Arrive();
                return;
            }
            float e = moveLines > 0 ? TypedFeed(t, moveLines) : CardEasing.Evaluate(moveEase, t);
            var p = Vector3.LerpUnclamped(moveFrom.position, to.position, e) + Vector3.up * (moveArcM * Mathf.Sin(Mathf.PI * t));
            Place(new Pose(p, Quaternion.SlerpUnclamped(moveFrom.rotation, to.rotation, e)));
        }

        void Arrive()
        {
            var arrived = arriveAs;
            bool sound = arriveSound;
            var cue = arriveCue;
            if (readOnly && arrived == Where.Hidden) { FinishReading(); return; }
            SetWhere(arrived);
            if (sound) Emit(cue);
        }

        void StepDrag(float dt)
        {
            dragElapsed += dt;
            var to = DragPose(dragScreen, out bool hit);
            if (!hit) return;
            float t = PickS > 0 ? Mathf.Clamp01(dragElapsed / PickS) : 1;
            float e = CardEasing.Evaluate(CardEase.EaseOut, t);
            Place(new Pose(Vector3.LerpUnclamped(dragFrom.position, to.position, e), Quaternion.SlerpUnclamped(dragFrom.rotation, to.rotation, e)));
        }

        /// <summary>Sürükleme pozu: işaretçi ışını ∩ EVRAK üstü çapasından (<c>Slip over</c>) geçen yatay düzlem; dönüş çapanınki.</summary>
        Pose DragPose(Vector2 screen, out bool hit)
        {
            hit = false;
            Pose anchor = dragSurface != null ? new Pose(dragSurface.position, dragSurface.rotation)
                : tray != null ? tray.SlipOverPose : Current;
            if (view == null) return Current;
            var plane = new Plane(Vector3.up, anchor.position);
            var ray = view.ScreenPointToRay(screen);
            if (!plane.Raycast(ray, out float distance)) return Current;
            hit = true;
            return new Pose(ray.GetPoint(distance), anchor.rotation);
        }

        // ------------------------------------------------------------------ durum yardımcıları

        void Place(Pose p)
        {
            var t = transform;
            if (t.position != p.position || t.rotation != p.rotation) t.SetPositionAndRotation(p.position, p.rotation);
        }

        void Show() { if (!gameObject.activeSelf) gameObject.SetActive(true); }

        void HideNow()
        {
            CancelDrag();
            moving = false;
            feedPending = false;
            SetWhere(Where.Hidden);
            if (gameObject.activeSelf) gameObject.SetActive(false);
            ApplyHeld();
        }

        void SetWhere(Where w)
        {
            if (where == w) return;
            where = w;
            ApplyHeld();
            StateChanged?.Invoke(w);
        }

        /// <summary>Rev6 K6: ekran kâğıdı elde (Hand, okuma varışta, sürükleme; hareket sürmüyor) gösterilir.</summary>
        bool ScreenState => held != null && !moving && (readOnly || !string.IsNullOrEmpty(ReceiptId))
            && (where == Where.Hand || where == Where.Reading || where == Where.Dragging);

        /// <summary>Ekran kâğıdını, dünya görünüşünü ve çarpıştırıcıyı durumla eşler (değişmediyse dokunmaz).</summary>
        void ApplyHeld()
        {
            if (held == null && !onScreen) return;
            bool screen = ScreenState && enabled && gameObject.activeInHierarchy;   // Edit modda da (testler) aynı sonuç
            if (screen != onScreen) { onScreen = screen; if (held) held.SetShown(screen); }
            var visual = worldVisual != null ? worldVisual : face != null ? face.gameObject : null;
            if (visual != null && visual != gameObject && visual.activeSelf == screen) visual.SetActive(!screen);
            if (hitArea) hitArea.enabled = !screen && !dragActive;
        }

        void Emit(ShiftSound s) => Sound?.Invoke(s);

        void EndReading()
        {
            readOnly = false;
            moving = false;
            if (tray) tray.SetFiledHidden(false);
        }

        void FinishReading()
        {
            EndReading();
            BindFaces(liveFacts);
            if (!string.IsNullOrEmpty(ReceiptId) && !feedPending) { Place(TongueTarget); SetWhere(Where.Tongue); ApplyHeld(); return; }
            SetWhere(Where.Hidden);
            if (gameObject.activeSelf) gameObject.SetActive(false);
            ApplyHeld();
        }

        /// <summary>Sürükleme bitti ama bırakış kararı henüz verilmedi (Dragging durumu): poz o anki hâliyle kalır, hareket başlar.</summary>
        void FinishDragState()
        {
            if (dragActive) CancelDrag();
        }

        /// <summary>Süren sürüklemeyi bırakış olayı olmadan bitirir (gizleme, yeniden sunma, devre dışı kalma).</summary>
        void CancelDrag()
        {
            if (!dragActive) return;
            dragActive = false;
            if (hitArea) hitArea.enabled = true;
            ApplyHeld();
            DragChanged?.Invoke(false);
        }

        // ------------------------------------------------------------------ girdi

        bool CanDrag(PointerEventData e)
        {
            if (!Interactable || readOnly || e == null || e.button != PointerEventData.InputButton.Left || string.IsNullOrEmpty(ReceiptId)) return false;
            return where == Where.Feeding || where == Where.Tongue || where == Where.ToHand || where == Where.Hand || where == Where.Returning;
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (!CanDrag(e)) return;
            if (where == Where.Feeding) Emit(ShiftSound.SlipTear);
            moving = false;
            dragActive = true;
            dragFrom = Current;
            dragElapsed = 0;
            dragScreen = e.position;
            SetWhere(Where.Dragging);
            if (hitArea) hitArea.enabled = false;
            DragChanged?.Invoke(true);
            Dragged?.Invoke(e.position);
        }

        public void OnDrag(PointerEventData e)
        {
            if (!dragActive || e == null) return;
            dragScreen = e.position;
            Dragged?.Invoke(e.position);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!dragActive) return;
            if (e != null) dragScreen = e.position;
            dragActive = false;
            if (hitArea) hitArea.enabled = true;
            ApplyHeld();
            // Sıra bilerek: önce DragChanged(false) (köprünün sürükleme bayrağı iner, CanFile masa kilidini görmez), sonra Released.
            DragChanged?.Invoke(false);
            Released?.Invoke(dragScreen);
            if (where == Where.Dragging) ReturnToTongue();   // kimse karar vermediyse fiş askıda kalmaz (bulgu 17)
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (!Interactable || e == null || e.button != PointerEventData.InputButton.Left || e.dragging) return;
            if (where == Where.Hidden || where == Where.Dragging || where == Where.ToTray || where == Where.Tray) return;
            Clicked?.Invoke();
        }

        /// <summary>Eski adıyla: fiş dil pozuna anında oturur (sürükleme ve hareket kesilir).</summary>
        public void ReturnToOutput()
        {
            if (readOnly) return;
            CancelDrag();
            moving = false;
            Place(TongueTarget);
            if (!string.IsNullOrEmpty(ReceiptId) && where != Where.Hidden) SetWhere(Where.Tongue);
        }

        void OnDisable()
        {
            bool wasDragging = dragActive;
            CancelDrag();
            if (hitArea) hitArea.enabled = true;
            if (wasDragging || where == Where.Dragging) { moving = false; Place(TongueTarget); SetWhere(Where.Tongue); }
            // Rev6 K6: kâğıt kapanınca ekran kâğıdı da kapanır, dünya görünüşü açık bırakılır (sonraki açılış için)
            if (onScreen && held) held.SetShown(false);
            onScreen = false;
            var visual = worldVisual != null ? worldVisual : face != null ? face.gameObject : null;
            if (visual != null && visual != gameObject && !visual.activeSelf) visual.SetActive(true);
        }
    }
}
