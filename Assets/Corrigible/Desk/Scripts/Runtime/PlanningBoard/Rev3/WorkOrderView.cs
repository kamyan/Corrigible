using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Corrigible.Desk
{
    /// <summary>
    /// K4'ün İŞ EMRİ formu (Ek 5 · Ek5-F6; PROMPT_rev6_ek5.md §2.2, kaynak/three/k4v8.js): tarifin girdileri kadar yuva (<see cref="OrderSlotView"/>),
    /// ok, çıktı (tarif kartının kendisi, <see cref="LayoutRecipe"/>) ve damga. Kâğıt, iğneler, çizgi ve başlık sahnede sabittir.
    /// <list type="bullet">
    /// <item>Dolu yuva fişin kendisidir (<see cref="Layout"/>): ayrılan birimin fişi yuvasına eğimsiz oturur. Serbesti olmayan girdi turuncu kesik,
    /// depoda olan boş kesik çerçeve; sürüklenen hammaddenin ilk boş yuvası yeşil (<see cref="HighlightKind"/>). Girdisi ödenmiş emirde yuvalar dolu
    /// kâğıt.</item>
    /// <item>Damga (tasarımın tek yeri): EKSİK ve DURDU turuncu, HAZIR ve ilerleme yeşil; sözcüğü anlık görüntüden.</item>
    /// <item>Tarif yokken üç yazısız kesik yuva ve tarif kartının yeri; tarif formun her yerine bırakılır, kart hep kendi yerinde durur.</item>
    /// <item>Formdan kalkan satırlar (durum, ipucu) üstüne gelince okunur (Ek5-S2): formun <see cref="HoverTag"/>'i.</item>
    /// </list>
    /// Sunum anlık görüntüyü (<see cref="OrderData"/>) okur.
    /// </summary>
    public sealed class WorkOrderView : MonoBehaviour, IHoverSource, IPointerEnterHandler, IPointerExitHandler
    {
        [Tooltip("Tarif kartının yerinin çapası (Order_Recipe).")]
        [SerializeField] Transform recipeHome;
        [SerializeField] OrderSlotView[] slots = new OrderSlotView[BoardLayout.OrderSlotCount];
        [Tooltip("Tarif yokken kartın yerindeki kesik çerçeve.")]
        [SerializeField] GameObject recipePlace;
        [SerializeField] GameObject arrow;

        [Header("Damga")]
        [SerializeField] GameObject stamp;
        [SerializeField] MeshFilter stampFrame;
        [Tooltip("Turuncu (EKSİK, DURDU) ve yeşil (HAZIR, ilerleme) çerçeve.")]
        [SerializeField] Mesh stampShort, stampDone;
        [SerializeField] TMP_Text stampText;

        [Header("Üstüne gelme")]
        [SerializeField] Collider hit;
        [SerializeField] HoverTag hoverTag;
        [Tooltip("Kart elindeyken form etiketini göstermez.")]
        [SerializeField] BoardDragController drag;

        /// <summary>Bu görünümün daha önce dizdiği fiş kartları (yeniden numaralanan fiş yeni sayılmaz).</summary>
        readonly HashSet<BoardCardView> laidOut = new HashSet<BoardCardView>();
        /// <summary>Yuvaya oturan fişler: fiş kimliği → yuva dizini (<see cref="SetSeats"/>).</summary>
        readonly Dictionary<string, int> seats = new Dictionary<string, int>();
        OrderData lastOrder;
        string highlightKind;
        int slotLayout = 3;
        float nameEm = 18;
        bool hovered;

        public IReadOnlyList<OrderSlotView> Slots => slots;
        public GameObject RecipePlace => recipePlace;
        public GameObject Arrow => arrow;
        public GameObject Stamp => stamp;
        public MeshFilter StampFrame => stampFrame;
        public TMP_Text StampText => stampText;
        public Collider Hit => hit;
        /// <summary>Damga görünüyor mu (sözcük dolu).</summary>
        public bool Stamped => stamp != null && stamp.activeSelf;
        /// <summary>Formdaki hammadde adlarının ortak puntosu (px).</summary>
        public float NameEm => nameEm;
        /// <summary>Şu anda vurgulanan hammadde türü (sürüklenen stok kartı); yoksa null.</summary>
        public string HighlightedKind => highlightKind;
        /// <summary>Yuvaların düzeni: 3 (üç girdiye kadar) ya da 4 (dört girdi).</summary>
        public int SlotLayout => slotLayout;

        // ------------------------------------------------------------------ fişler

        /// <summary>
        /// Fişleri dizer. Listede null öğe (sürükleme denetleyicisinin tuttuğu fiş) atlanır ama sırası korunur, böylece
        /// öteki fişlerin kendiliğinden yeri kaymaz. <paramref name="savedChipPose"/>: yuvasız fişin kayıtlı yeri (mm.x, mm.y) ya da null.
        /// </summary>
        public void Layout(IReadOnlyList<BoardCardView> chips, Func<string, Vector3?> savedChipPose, bool animate)
        {
            if (chips == null) return;
            float settle = BoardViewUtil.Num("motion.board.itemTuckS", 0.15f);
            float chipOut = BoardViewUtil.Num("motion.board.chipOutS", 0.1f);
            for (int i = 0; i < chips.Count; i++)
            {
                var c = chips[i];
                if (c == null || string.IsNullOrEmpty(c.Id)) continue;
                string id = c.Id;
                Vector2 mm;
                float level = BoardLayout.ChipLevel;
                if (seats.TryGetValue(id, out int slot)) mm = SeatMm(slot);
                else
                {
                    mm = BoardLayout.ChipSpot(i, out level);
                    Vector3? saved = savedChipPose != null ? savedChipPose(id) : null;
                    if (saved.HasValue) mm = new Vector2(saved.Value.x, saved.Value.y);
                    mm = BoardDragController.ClampToInputs(mm);
                }
                var target = BoardLayout.MmToLocal(mm, BoardLayout.CardZ(level));
                c.FitChip(slotLayout, nameEm);

                // Yeni fiş = havuzdan yeni çıkan (gizliydi) ya da hiç dizilmemiş kart. Kimliği değişen görünür kart (tür içi yeniden
                // numaralama, BoardView3D) yerinden süzülür, stok kartından yeniden çıkmaz.
                bool isNew = !c.gameObject.activeSelf || !laidOut.Contains(c);
                laidOut.Add(c);
                c.SetMagnetVisible(false);
                if (isNew && animate && TrySource(id, level, out var from))
                {
                    c.Place(from, 0);
                    c.SetVisible(true);
                    c.MoveTo(target, 0, chipOut, CardEase.EaseOut);
                    continue;
                }
                c.SetVisible(true);
                BoardViewUtil.Pose(c, target, 0, animate && !isNew, settle, CardEase.EaseOut);
            }
        }

        /// <summary>Yuvadaki fişin merkezi, formun o anki yuva düzeninde (<see cref="SlotLayout"/>).</summary>
        public Vector2 SeatMm(int slot) => BoardLayout.ChipSeat(slot, slotLayout);

        /// <summary>Fişin çıktığı stok kartının merkezi ("chip:&lt;tür&gt;:&lt;i&gt;" kimliğinden).</summary>
        static bool TrySource(string id, float level, out Vector3 local)
        {
            local = default;
            if (!BoardViewUtil.TryParseChip(id, out var kind, out _)) return false;
            int k = Array.IndexOf(BoardLayout.MaterialKinds, kind);
            if (k < 0) return false;
            local = BoardLayout.MmToLocal(BoardLayout.Material(k), BoardLayout.CardZ(level + 1f));
            return true;
        }

        /// <summary>
        /// Yuvaya oturan fişleri öğrenir (<see cref="OrderData.Slots"/>'un <see cref="OrderSlotData.ChipId"/>'leri). <see cref="BoardView3D"/>
        /// fişleri dizmeden (<see cref="Layout"/>) önce çağırır.
        /// </summary>
        public void SetSeats(OrderData d)
        {
            seats.Clear();
            Measure(d);
            if (d == null) return;
            for (int i = 0; i < d.Slots.Count && i < BoardLayout.OrderSlotCount; i++)
            {
                var slot = d.Slots[i];
                if (slot != null && !string.IsNullOrEmpty(slot.ChipId)) seats[slot.ChipId] = i;
            }
        }

        /// <summary>Fişin oturduğu yuva; yuvasız fişte false.</summary>
        public bool TrySeat(string chipId, out int slot)
        {
            slot = -1;
            return !string.IsNullOrEmpty(chipId) && seats.TryGetValue(chipId, out slot);
        }

        /// <summary>Yuva düzeni ve adların ortak puntosu.</summary>
        void Measure(OrderData d)
        {
            slotLayout = d != null && d.Slots.Count >= BoardLayout.OrderSlotCount ? BoardLayout.OrderSlotCount : 3;
            var text = slots.Length > 0 && slots[0] != null ? slots[0].NameText : null;
            nameEm = OrderSlotPaper.NameEm(d != null ? d.Slots.Select(s => s.KindLabel) : Enumerable.Empty<string>(), slotLayout, text != null ? text.font : null);
        }

        // ------------------------------------------------------------------ form

        /// <summary>Formun yuvaları, oku, tarif yeri ve damgası.</summary>
        public void SetSheet(OrderData d)
        {
            if (d == null) return;
            lastOrder = d;
            ApplySlots(d);
            bool ordered = d.State != OrderState.Empty;
            if (arrow != null && arrow.activeSelf != ordered) arrow.SetActive(ordered);
            if (recipePlace != null && recipePlace.activeSelf == ordered) recipePlace.SetActive(!ordered);
            ApplyStamp(d);
        }

        /// <summary>
        /// Sürüklenen hammadde kartının türü (bırakılabilirse; değilse ya da bırakılınca null): türün ilk boş yuvası yeşil kesik yanar.
        /// Değişmediyse dokunmaz.
        /// </summary>
        public void HighlightKind(string kind)
        {
            if (string.IsNullOrEmpty(kind)) kind = null;
            if (highlightKind == kind) return;
            highlightKind = kind;
            if (lastOrder != null) ApplySlots(lastOrder);
        }

        void ApplySlots(OrderData d)
        {
            Measure(d);
            bool lit = false;
            // Tarif yokken tasarımın üç yuvası, yazısız
            int blank = d.State == OrderState.Empty ? BoardLayout.OrderSlotCount - 1 : 0;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                var slot = i < d.Slots.Count ? d.Slots[i] : null;
                var look = slot == null ? i < blank ? OrderSlotView.Look.Empty : OrderSlotView.Look.Hidden
                    : slot.State == OrderSlotState.Missing ? OrderSlotView.Look.Missing
                    : slot.State == OrderSlotState.Filled ? string.IsNullOrEmpty(slot.ChipId) ? OrderSlotView.Look.Paid : OrderSlotView.Look.Seated
                    : !lit && highlightKind != null && slot.Kind == highlightKind ? OrderSlotView.Look.Target : OrderSlotView.Look.Empty;
                lit |= look == OrderSlotView.Look.Target;
                slots[i].Show(look, i, slotLayout, slot != null ? slot.KindLabel : "", nameEm);
            }
        }

        void ApplyStamp(OrderData d)
        {
            if (stamp == null) return;
            bool on = !string.IsNullOrEmpty(d.Stamp), done = d.State == OrderState.Full || d.State == OrderState.Started;
            if (stamp.activeSelf != on) stamp.SetActive(on);
            BoardViewUtil.SetText(stampText, on ? d.Stamp : "");
            var mesh = done ? stampDone : stampShort;
            if (stampFrame != null && mesh != null && stampFrame.sharedMesh != mesh) stampFrame.sharedMesh = mesh;
            if (stampText == null) return;
            var ink = BoardViewUtil.Col(done ? "board.k4v8.colors.ok" : "board.k4v8.colors.missing", stampText.color);
            if (stampText.color != ink) stampText.color = ink;
        }

        // ------------------------------------------------------------------ tarif kartı

        /// <summary>
        /// Tarif kartını çıktının yerine koyar (<see cref="BoardLayout.Recipe"/>): nereye bırakılırsa bırakılsın kart orada durur. Gizliden gelen kart
        /// anında konur; görünen kart <c>motion.board.itemTuckS</c> ile süzülür.
        /// </summary>
        public void LayoutRecipe(BoardCardView card, bool animate)
        {
            if (card == null) return;
            var target = BoardLayout.MmToLocal(RecipeHomeMm(card.transform.parent), BoardLayout.CardZ(BoardLayout.RecipeLevel));
            bool isNew = !card.gameObject.activeSelf;
            card.SetFormMode(true);
            card.SetMagnetVisible(true);
            card.SetVisible(true);
            BoardViewUtil.Pose(card, target, 0, animate && !isNew, BoardViewUtil.Num("motion.board.itemTuckS", 0.15f), CardEase.EaseOut);
        }

        /// <summary>
        /// Tarif kartının yerinin pano mm'si: çapa bağlıysa onun dünya konumu <paramref name="space"/>'in (kartların ebeveyni; model yereli)
        /// yereline çevrilir; değilse token.
        /// </summary>
        public Vector2 RecipeHomeMm(Transform space)
        {
            if (recipeHome == null) return BoardLayout.Recipe;
            var frame = space != null ? space : transform.parent;
            var local = frame != null ? frame.InverseTransformPoint(recipeHome.position) : recipeHome.position;
            return BoardLayout.LocalToMm(local);
        }

        /// <summary>Tarif kartının yerinin model yereli konumu (kart seviyesinin z'siyle).</summary>
        public Vector3 RecipeHomeLocal => BoardLayout.MmToLocal(RecipeHomeMm(null), BoardLayout.CardZ(BoardLayout.RecipeLevel));

        // ------------------------------------------------------------------ üstüne gelme

        public HoverTag Tag { get => hoverTag; set => hoverTag = value; }
        public string HoverTitle => Corrigible.Core.Loc.T("İŞ EMRİ");
        /// <summary>Durum satırı ("eksik: 1 kumaş", "zırh plakası · girdiler ayrıldı · üretici: Suna") ve altında sürükleme ipucu.</summary>
        public string Line
        {
            get
            {
                if (lastOrder == null) return null;
                string status = lastOrder.Status, hint = lastOrder.DropHint;
                return string.IsNullOrEmpty(hint) ? status : string.IsNullOrEmpty(status) ? hint : Corrigible.Core.Loc.F("{0}\n{1}", status, hint);
            }
        }

        bool Busy => drag != null && drag.Held != null || DeskTarget.Blocked != null && DeskTarget.Blocked();

        public void OnPointerEnter(PointerEventData e)
        {
            if (Busy || hit != null && !hit.enabled) return;
            hovered = true;
            if (hoverTag != null) hoverTag.Show(this);
        }

        public void OnPointerExit(PointerEventData e) => EndHover();

        void EndHover()
        {
            if (!hovered) return;
            hovered = false;
            if (hoverTag != null) hoverTag.Hide(this);
        }

        void Update()
        {
            if (hovered && (Busy || hit != null && !hit.enabled)) EndHover();
        }

        void OnDisable() => EndHover();
    }
}
