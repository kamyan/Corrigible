using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// ÜRETİM · İŞ EMRİ (R15a, R15e, R18c; PROMPT §5): boş basılı formun dinamik yazıları (numara, durum satırı, Aşama 5'te DURDU
    /// damgası), TARİF kutusundaki tarif kartı (<see cref="LayoutRecipe"/>) ve hazırlanan hammadde fişleri. Sabit form yazıları
    /// ("İŞ EMRİ · ÜRETİM", "TARİF", "KAPANIŞTA: …") sahnede DeskLocText ile durur.
    /// <para>Rev6 A3 · K4: form tarifin girdileri kadar (en çok dört) yuva açar (<see cref="OrderData.Slots"/>; kesik çerçeve, tür ve
    /// ipucu), sağda çıktı kutusu (ad ve "n/m hazır · TÜR bekliyor") ve serbesti 0 olan girdi varken EKSİK damgası. Fiş yuvasına oturur
    /// (<see cref="SetSeats"/>, <see cref="BoardLayout.ChipSeat"/>; sabit, okunur açı); serbest poz (sunum dosyasındaki kayıtlı poz ya da
    /// <see cref="BoardLayout.ChipSpot"/>, girdi alanına kırpılmış) yalnız yuvasız eski fiş için. Hammadde kartı sürüklenirken türünün ilk
    /// boş yuvası yeşil kesik yanar (<see cref="HighlightKind"/>). Yeni fiş stok kartından 0,1 s'de çıkar.</para>
    /// <para>Ek 4 · E3 11.8 (k4b birebir, K4-S7): yuvalar, çıktı kutusu ve ok girdi sayısına göre yerleşir (üç girdiye kadar 102 × 62 mm, dört
    /// girdide adım 92 mm; <see cref="BoardLayout.OrderSlot(int, int)"/>); kesik çizgilerin kalınlığı ve deseni duruma göre
    /// (<c>board.k4.order.slot.*</c>); tarif kartı formda şerit (<see cref="BoardCardView.SetFormMode"/>); alt satırda "ÜRETİM EKİBİ: ad"
    /// (<see cref="SetCrew"/>).</para>
    /// </summary>
    public sealed class WorkOrderView : MonoBehaviour
    {
        [Tooltip("Formun numara satırı (\"No 001\"; sunucu biçimler).")]
        [SerializeField] TMP_Text numberText;
        [Tooltip("Formun tarif / durum satırı (Kalam, mavi; boş olabilir).")]
        [SerializeField] TMP_Text recipeText;
        [Tooltip("Aşama 5: DURDU damgası (CP 700, kırmızı, −6°; boşsa damga yok).")]
        [SerializeField] TMP_Text stampText;
        [Tooltip("Aşama 10 (D-F, R18c): girdi alanının üstündeki ipucu; yalnız hammadde bekleyen taslakta yazılı.")]
        [SerializeField] TMP_Text dropHintText;
        [Tooltip("Aşama 5: TARİF kutusunun çapası (Order_Recipe); tarif kartı buraya oturur.")]
        [SerializeField] Transform recipeHome;

        [Header("Rev6 · İŞ EMRİ yuvaları (K4)")]
        [Tooltip("Girdi yuvalarının çerçeveleri (Yuvalar tuvali; her biri kendi dikdörtgeninin kenarını çizer). Yuva yoksa kapanır.")]
        [SerializeField] UILineGraphic[] slotFrames = new UILineGraphic[BoardLayout.OrderSlotCount];
        [Tooltip("Yuvanın hammadde türü (\"METAL\"); fiş otururken gizli.")]
        [SerializeField] TMP_Text[] slotKinds = new TMP_Text[BoardLayout.OrderSlotCount];
        [Tooltip("Yuvanın el yazısı ipucu (\"depodan\", \"depoda 0\", \"ödendi\").")]
        [SerializeField] TMP_Text[] slotHints = new TMP_Text[BoardLayout.OrderSlotCount];
        [Tooltip("Çıktı kutusunun ve EKSİK damgasının çerçeveleri.")]
        [SerializeField] UILineGraphic outputFrame, missingFrame;
        [Tooltip("Çıktı kutusunun adı ve satırı, EKSİK damgası ve TARİF kutusunun yanındaki \"← defterden\" notu (hepsi dinamik).")]
        [SerializeField] TMP_Text outputName, outputLine, missingStamp, bookNote;

        [Header("Ek 4 · E3 11.8 (k4b)")]
        [Tooltip("Yuva çerçevelerinin dünya tuvali (Yuvalar; 1 birim = 1 mm, kökü pano mm'sinde): çerçeveler girdi sayısına göre yerleşir.")]
        [SerializeField] RectTransform slotCanvas;
        [Tooltip("Girdi yuvalarıyla çıktı kutusu arasındaki ok ve ucu (Yuvalar tuvalinde).")]
        [SerializeField] UILineGraphic arrow, arrowHead;
        [Tooltip("\"ÜRETİM EKİBİ: ad\" satırı (sunucu yazar; ÜRETİM EKİBİ cebindeki kişi).")]
        [SerializeField] TMP_Text crewText;

        /// <summary>Bu görünümün daha önce dizdiği fiş kartları (yeniden numaralanan fiş yeni sayılmaz).</summary>
        readonly HashSet<BoardCardView> laidOut = new HashSet<BoardCardView>();
        /// <summary>Yuvaya oturan fişler: fiş kimliği → yuva dizini (<see cref="SetSeats"/>).</summary>
        readonly Dictionary<string, int> seats = new Dictionary<string, int>();
        /// <summary>Son çizilen form (vurgu değişince yuvalar yeniden boyanır).</summary>
        OrderData lastOrder;
        string highlightKind;
        /// <summary>Yuvaların düzeni (<see cref="SetSeats"/>'te öğrenilir): 3 = üç girdiye kadar, 4 = dört girdi.</summary>
        int slotLayout = 3;
        readonly float[] emptyDash = { 3.5f, 3.5f }, targetDash = { 6.2f, 3.5f }, missingDash = { 6.2f, 3.5f }, outputDash = { 4.4f, 3.5f }, stampDash = { 5.3f, 3.5f };

        /// <summary>
        /// Fişleri dizer. Listede null öğe (sürükleme denetleyicisinin tuttuğu fiş) atlanır ama sırası korunur, böylece
        /// öteki fişlerin kendiliğinden yeri kaymaz. <paramref name="savedChipPose"/>: fiş kimliği → (mm.x, mm.y, açı) ya da null.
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
                float angle, level;
                if (seats.TryGetValue(id, out int slot))
                {
                    // Rev6 A3 · K4: yuvasındaki fiş sabit yerinde; kayıtlı serbest poz yok sayılır (E3 11.8: yuvaların düzeni girdi sayısına göre)
                    mm = SeatMm(slot, out angle);
                    level = 0.5f;
                }
                else
                {
                    mm = BoardLayout.ChipSpot(i, out angle, out level);
                    Vector3? saved = savedChipPose != null ? savedChipPose(id) : null;
                    if (saved.HasValue) { mm = new Vector2(saved.Value.x, saved.Value.y); angle = saved.Value.z; }
                    mm = ClampToInputs(mm);
                }
                var target = BoardLayout.MmToLocal(mm, BoardLayout.CardZ(level));

                // Yeni fiş = havuzdan yeni çıkan (gizliydi) ya da hiç dizilmemiş kart. Kimliği değişen görünür kart (tür içi yeniden
                // numaralama, BoardView3D) yerinden süzülür, stok kartından yeniden çıkmaz.
                bool isNew = !c.gameObject.activeSelf || !laidOut.Contains(c);
                laidOut.Add(c);
                c.SetMagnetVisible(false);
                if (isNew && animate && TrySource(id, level, out var from))
                {
                    c.Place(from, 0);
                    c.SetVisible(true);
                    c.MoveTo(target, angle, chipOut, CardEase.EaseOut);
                    continue;
                }
                c.SetVisible(true);
                BoardViewUtil.Pose(c, target, angle, animate && !isNew, settle, CardEase.EaseOut);
            }
        }

        /// <summary>Yuvadaki fişin merkezi ve açısı, formun o anki yuva düzeninde (<see cref="SlotLayout"/>).</summary>
        public Vector2 SeatMm(int slot, out float angle) => BoardLayout.ChipSeat(slot, slotLayout, out angle);

        /// <summary>Yuvaların düzeni: 3 (üç girdiye kadar) ya da 4 (dört girdi).</summary>
        public int SlotLayout => slotLayout;

        /// <summary>"ÜRETİM EKİBİ: ad" satırı (sahnede bağlıysa).</summary>
        public TMP_Text CrewText => crewText;
        public UILineGraphic Arrow => arrow;
        public UILineGraphic ArrowHead => arrowHead;

        /// <summary>Alt satır: ÜRETİM EKİBİ cebindeki kişi (sunucu "ÜRETİM EKİBİ: {0}" biçiminde çevirip verir).</summary>
        public void SetCrew(string line) => BoardViewUtil.SetText(crewText, line);

        /// <summary>Fişin merkezini girdi alanına kırpar (kenardaki fiş içeri itilir, içtekine dokunulmaz).</summary>
        public static Vector2 ClampToInputs(Vector2 mm)
        {
            var r = BoardLayout.Inputs;
            return new Vector2(Mathf.Clamp(mm.x, r.xMin, r.xMax), Mathf.Clamp(mm.y, r.yMin, r.yMax));
        }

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

        /// <summary>Formun numarası ("No 001") ve tarif / durum satırı; sunucu yerelleştirip biçimler.</summary>
        public void SetSheet(string number, string recipeLine)
        {
            BoardViewUtil.SetText(numberText, number);
            BoardViewUtil.SetText(recipeText, recipeLine);
        }

        // ------------------------------------------------------------------ Aşama 5 (R18c; PLAN §1.7)

        /// <summary>Tarif kartının seviyesi (<see cref="BoardLayout.RecipeLevel"/>; sürükleme denetleyicisiyle tek kaynak).</summary>
        public const float RecipeLevel = BoardLayout.RecipeLevel;

        /// <summary>Bu görünümün daha önce yerleştirdiği tarif kartları (gizliden gelen kart anında konur, süzülmez).</summary>
        readonly HashSet<BoardCardView> recipeLaid = new HashSet<BoardCardView>();

        /// <summary>DURDU damgası (sahnede bağlıysa).</summary>
        public TMP_Text StampText => stampText;
        public TMP_Text NumberText => numberText;
        public TMP_Text StatusText => recipeText;
        /// <summary>Girdi alanı ipucu (sahnede bağlıysa).</summary>
        public TMP_Text DropHintText => dropHintText;
        /// <summary>Damganın kenar çerçevesi (isteğe bağlı; damgayla birlikte görünür).</summary>
        public GameObject StampFrame => stampFrame;

        [Tooltip("Aşama 5: DURDU damgasının kenar çerçevesi (isteğe bağlı nesne; damga yazısıyla birlikte açılır).")]
        [SerializeField] GameObject stampFrame;

        /// <summary>
        /// Formun bütün dinamik yazıları: numara, durum satırı (mavi kalem; sahnedeki renk) ve damga. Damga yalnız sözcük doluyken
        /// görünür ("DURDU" / "STOPPED"; kurucu yalnız <see cref="OrderState.Stopped"/>'ta verir), rengi temanın <c>stamp.stopped</c>'ı
        /// (#8A4A12, S22 amber): durum renk + sözcük + damga ile okunur, yalnız renkle değil. Rev6 A3 · K4: sonra yuvalar, çıktı kutusu,
        /// EKSİK damgası ve "← defterden" notu.
        /// </summary>
        public void SetSheet(OrderData d)
        {
            if (d == null) return;
            lastOrder = d;
            SetSheet(d.Number, d.Status);
            BoardViewUtil.SetText(dropHintText, d.DropHint);
            bool stamped = !string.IsNullOrEmpty(d.Stamp);
            var ink = BoardViewUtil.Col("stamp.stopped", new Color32(0x8A, 0x4A, 0x12, 0xFF));
            if (stampText != null)
            {
                BoardViewUtil.SetText(stampText, stamped ? d.Stamp : "");
                if (stamped && stampText.color != ink) stampText.color = ink;
            }
            if (stampFrame != null)
            {
                if (stampFrame.activeSelf != stamped) stampFrame.SetActive(stamped);
                // çerçeve damgayla aynı mürekkep (temadan; sahnede renk tutulmaz)
                if (stamped && stampFrame.TryGetComponent<UnityEngine.UI.Graphic>(out var g) && g.color != ink) g.color = ink;
            }
            ApplySlots(d);
            ApplyOutput(d);
            ApplyMissing(d);
            BoardViewUtil.SetText(bookNote, d.BookNote);
        }

        // ------------------------------------------------------------------ Rev6 A3 · K4: yuvalar, çıktı kutusu, EKSİK

        /// <summary>Girdi yuvalarının çerçeveleri, tür ve ipucu yazıları (sahnede bağlıysa; testler okur).</summary>
        public IReadOnlyList<UILineGraphic> SlotFrames => slotFrames;
        public IReadOnlyList<TMP_Text> SlotKinds => slotKinds;
        public IReadOnlyList<TMP_Text> SlotHints => slotHints;
        public UILineGraphic OutputFrame => outputFrame;
        public UILineGraphic MissingFrame => missingFrame;
        public TMP_Text OutputNameText => outputName;
        public TMP_Text OutputLineText => outputLine;
        public TMP_Text MissingStampText => missingStamp;
        public TMP_Text BookNoteText => bookNote;
        /// <summary>Şu anda vurgulanan hammadde türü (sürüklenen stok kartı); yoksa null.</summary>
        public string HighlightedKind => highlightKind;

        /// <summary>
        /// Yuvaya oturan fişleri öğrenir (<see cref="OrderData.Slots"/>'un <see cref="OrderSlotData.ChipId"/>'leri). <see cref="BoardView3D"/>
        /// fişleri dizmeden (<see cref="Layout"/>) önce çağırır.
        /// </summary>
        public void SetSeats(OrderData d)
        {
            seats.Clear();
            slotLayout = d != null && d.Slots.Count >= BoardLayout.OrderSlotCount ? BoardLayout.OrderSlotCount : 3;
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
            int n = d.Slots.Count;
            slotLayout = n >= BoardLayout.OrderSlotCount ? BoardLayout.OrderSlotCount : 3;
            var empty = BoardViewUtil.Col("board.colors.orderSlot.empty", new Color32(0xB9, 0xAE, 0x98, 0xFF));
            var filled = BoardViewUtil.Col("board.colors.orderSlot.filled", new Color32(0x3B, 0x36, 0x30, 0xFF));
            var missing = BoardViewUtil.Col("board.colors.orderSlot.missing", new Color32(0xC8, 0x57, 0x2B, 0xFF));
            var target = BoardViewUtil.Col("board.colors.orderSlot.target", new Color32(0x3F, 0x8A, 0x4E, 0xFF));
            Dash(emptyDash, "board.k4.order.slot.emptyDashMm");
            Dash(targetDash, "board.k4.order.slot.targetDashMm");
            Dash(missingDash, "board.k4.order.slot.missingDashMm");
            float emptyLine = BoardViewUtil.Num("board.k4.order.slot.emptyLineMm", 1.4f);
            float targetLine = BoardViewUtil.Num("board.k4.order.slot.targetLineMm", 2.1f);
            float missingLine = BoardViewUtil.Num("board.k4.order.slot.missingLineMm", 1.9f);
            float kindDy = BoardViewUtil.Num("board.k4.order.slot.kind.dyMm", 27.4f);
            float hintDy = BoardViewUtil.Num("board.k4.order.slot.hint.dyMm", 46.8f);
            bool lit = false;
            for (int i = 0; i < BoardLayout.OrderSlotCount; i++)
            {
                var frame = At(slotFrames, i);
                var kindText = At(slotKinds, i);
                var hintText = At(slotHints, i);
                var slot = i < n ? d.Slots[i] : null;
                var rect = BoardLayout.OrderSlot(i, slotLayout);
                PlaceFrame(frame, rect);
                PlaceText(kindText, rect.center.x, rect.y + kindDy);
                PlaceText(hintText, rect.center.x, rect.y + hintDy);
                if (slot == null)
                {
                    SetFrame(frame, false, null, empty, emptyLine);
                    BoardViewUtil.SetText(kindText, "");
                    BoardViewUtil.SetText(hintText, "");
                    continue;
                }
                bool seated = slot.State == OrderSlotState.Filled && !string.IsNullOrEmpty(slot.ChipId);
                bool target0 = !lit && highlightKind != null && slot.State == OrderSlotState.Empty && slot.Kind == highlightKind;
                if (target0) lit = true;
                Color line, ink;
                float[] dash;
                float width;
                switch (slot.State)
                {
                    case OrderSlotState.Missing: line = missing; ink = missing; dash = missingDash; width = missingLine; break;
                    case OrderSlotState.Filled:
                        // Fiş oturunca çerçeve tasarımdaki gibi boş yuvanın soluk kesiği (fişin gölgesi altında kalır)
                        dash = emptyDash;
                        width = emptyLine;
                        ink = filled;
                        line = seated ? empty : filled;
                        break;
                    default: line = target0 ? target : empty; ink = filled; dash = target0 ? targetDash : emptyDash; width = target0 ? targetLine : emptyLine; break;
                }
                SetFrame(frame, true, dash, line, width);
                // Fiş otururken tür ve ipucu fişin altında kalır: gizli
                BoardViewUtil.SetText(kindText, seated ? "" : slot.KindLabel);
                BoardViewUtil.SetText(hintText, seated ? "" : slot.Hint);
                SetColor(kindText, ink);
                SetColor(hintText, slot.State == OrderSlotState.Missing ? missing : slot.State == OrderSlotState.Filled ? filled : empty);
            }
        }

        void ApplyOutput(OrderData d)
        {
            bool on = !string.IsNullOrEmpty(d.OutputName);
            var rect = BoardLayout.OrderOutputFor(slotLayout);
            Dash(outputDash, "board.k4.order.output.dashMm");
            PlaceFrame(outputFrame, rect);
            SetFrame(outputFrame, on, outputDash, BoardViewUtil.Col("board.colors.orderSlot.empty", new Color32(0xB9, 0xAE, 0x98, 0xFF)),
                BoardViewUtil.Num("board.k4.order.output.lineMm", 1.4f));
            PlaceText(outputName, rect.center.x, rect.y + BoardViewUtil.Num("board.k4.order.output.name.dyMm", 27.4f));
            PlaceText(outputLine, rect.center.x, rect.y + BoardViewUtil.Num("board.k4.order.output.line.dyMm", 47.7f));
            BoardViewUtil.SetText(outputName, on ? d.OutputName : "");
            BoardViewUtil.SetText(outputLine, on ? d.OutputLine : "");
            PlaceArrow(on);
        }

        void ApplyMissing(OrderData d)
        {
            bool on = !string.IsNullOrEmpty(d.MissingStamp);
            var ink = BoardViewUtil.Col("board.colors.orderSlot.missing", new Color32(0xC8, 0x57, 0x2B, 0xFF));
            Dash(stampDash, "board.k4.order.missing.dashMm");
            SetFrame(missingFrame, on, stampDash, ink, BoardViewUtil.Num("board.k4.order.missing.lineMm", 2.1f));
            BoardViewUtil.SetText(missingStamp, on ? d.MissingStamp : "");
            SetColor(missingStamp, ink);
        }

        /// <summary>Ok: girdi yuvalarıyla çıktı kutusu arasında (<c>board.k4.order.arrow</c>; dört girdide <c>x4Mm</c>); çıktı yokken gizli.</summary>
        void PlaceArrow(bool on)
        {
            if (arrow != null && arrow.gameObject.activeSelf != on) arrow.gameObject.SetActive(on);
            if (arrowHead != null && arrowHead.gameObject.activeSelf != on) arrowHead.gameObject.SetActive(on);
            if (!on || slotCanvas == null) return;
            string xs = slotLayout >= BoardLayout.OrderSlotCount ? "board.k4.order.arrow.x4Mm" : "board.k4.order.arrow.xMm";
            float x0 = BoardViewUtil.Num(xs + "[0]", slotLayout >= BoardLayout.OrderSlotCount ? 781.5f : 762.2f);
            float x1 = BoardViewUtil.Num(xs + "[1]", slotLayout >= BoardLayout.OrderSlotCount ? 822.2f : 802.9f);
            float y = BoardViewUtil.Num("board.k4.order.arrow.yMm", 427f);
            float line = BoardViewUtil.Num("board.k4.order.arrow.lineMm", 2.3f);
            float headLen = BoardViewUtil.Num("board.k4.order.arrow.headMm[0]", 12.4f), headW = BoardViewUtil.Num("board.k4.order.arrow.headMm[1]", 14.1f);
            var ink = BoardViewUtil.Col("board.k4.order.arrow.ink", new Color32(0x2B, 0x27, 0x22, 0xFF));
            var o = CanvasOriginMm;
            Vector2 C(float x, float yy) => new Vector2(x - o.x, -(yy - o.y));
            // Noktalar grafiğin yerelinde: ok tuvalin sol üstüne (0, 0) çapalı, boyu 0 (yerel köken = tuvalin sol üstü)
            foreach (var g in new[] { arrow, arrowHead })
            {
                if (g == null) continue;
                var rt = g.rectTransform;
                var tl = new Vector2(0f, 1f);
                if (rt.anchorMin != tl) rt.anchorMin = tl;
                if (rt.anchorMax != tl) rt.anchorMax = tl;
                if (rt.pivot != tl) rt.pivot = tl;
                if (rt.anchoredPosition != Vector2.zero) rt.anchoredPosition = Vector2.zero;
                if (rt.sizeDelta != Vector2.zero) rt.sizeDelta = Vector2.zero;
            }
            if (arrow != null)
            {
                SetColor(arrow, ink);
                arrow.Thickness = line;
                arrow.SetDash(null);
                arrow.SetPoints(new List<Vector2> { C(x0, y), C(x1 - headLen * 0.5f, y) });
            }
            if (arrowHead != null)
            {
                SetColor(arrowHead, ink);
                arrowHead.Thickness = line;
                arrowHead.SetDash(null);
                arrowHead.SetPoints(new List<Vector2> { C(x1 - headLen, y - headW / 2f), C(x1, y), C(x1 - headLen, y + headW / 2f) });
            }
        }

        /// <summary>Yuvalar tuvalinin sol üstünün pano mm'si (tuval İş emri'nin çocuğu; İş emri pano kökünde birim dönüşümle).</summary>
        Vector2 CanvasOriginMm => slotCanvas != null ? BoardLayout.LocalToMm(slotCanvas.localPosition) : Vector2.zero;

        /// <summary>Çerçeveyi mm dikdörtgenine oturtur (tuval birimi mm, sol üst pivot); tuval bağlı değilse dokunmaz.</summary>
        void PlaceFrame(UILineGraphic g, Rect mm)
        {
            if (g == null || slotCanvas == null) return;
            var rt = g.rectTransform;
            var tl = new Vector2(0f, 1f);
            if (rt.anchorMin != tl) rt.anchorMin = tl;
            if (rt.anchorMax != tl) rt.anchorMax = tl;
            if (rt.pivot != tl) rt.pivot = tl;
            var o = CanvasOriginMm;
            var pos = new Vector2(mm.x - o.x, -(mm.y - o.y));
            if ((rt.anchoredPosition - pos).sqrMagnitude > 1e-6f) rt.anchoredPosition = pos;
            if ((rt.sizeDelta - mm.size).sqrMagnitude > 1e-6f) rt.sizeDelta = mm.size;
        }

        /// <summary>Formun yazısını pano mm'sine koyar (x merkez ya da sol, taban; z korunur). Yazı İş emri'nin çocuğu (model yereli).</summary>
        static void PlaceText(TMP_Text t, float xMm, float baselineMm)
        {
            if (t == null) return;
            var tr = t.transform;
            var want = BoardLayout.MmToLocal(new Vector2(xMm, baselineMm), tr.localPosition.z);
            if ((tr.localPosition - want).sqrMagnitude > 1e-10f) tr.localPosition = want;
        }

        /// <summary>Kesik desenini tokendan (mm) diziye yazar (dizi bir kez ayrılır).</summary>
        static void Dash(float[] into, string key)
        {
            into[0] = BoardViewUtil.Num(key + "[0]", into[0]);
            into[1] = BoardViewUtil.Num(key + "[1]", into[1]);
        }

        static T At<T>(T[] list, int i) where T : class => list != null && i < list.Length ? list[i] : null;

        static void SetColor(Graphic g, Color c)
        {
            if (g != null && g.color != c) g.color = c;
        }

        /// <summary>
        /// Çerçeveyi açar/kapar, rengini ve kesiğini kurar; noktaları kendi dikdörtgeninin kenarıdır (tek seferlik sahne script'i
        /// RectTransform'u yuvanın mm dikdörtgenine oturtur; tuval birimi mm). Noktalar yalnız değiştiyse yazılır.
        /// </summary>
        static void SetFrame(UILineGraphic g, bool on, float[] dash, Color color, float thicknessMm)
        {
            if (g == null) return;
            if (g.gameObject.activeSelf != on) g.gameObject.SetActive(on);
            if (!on) return;
            if (g.color != color) g.color = color;
            if (!Mathf.Approximately(g.Thickness, thicknessMm)) g.Thickness = thicknessMm;
            g.SetDash(dash);
            BoxOutline(g);
        }

        static readonly List<Vector2> box = new List<Vector2>(5);

        /// <summary>Kapalı dikdörtgen (ilk nokta sona eklenir: kesik desen kapanışta da sürer).</summary>
        public static void BoxOutline(UILineGraphic g)
        {
            if (g == null) return;
            var r = g.rectTransform.rect;
            box.Clear();
            box.Add(new Vector2(r.xMin, r.yMax));
            box.Add(new Vector2(r.xMax, r.yMax));
            box.Add(new Vector2(r.xMax, r.yMin));
            box.Add(new Vector2(r.xMin, r.yMin));
            box.Add(new Vector2(r.xMin, r.yMax));
            var pts = g.Points;
            bool same = pts.Count == box.Count;
            for (int i = 0; same && i < box.Count; i++) same = (pts[i] - box[i]).sqrMagnitude < 1e-6f;
            if (!same) g.SetPoints(box);
        }

        /// <summary>Damga şu anda görünüyor mu (sözcük dolu).</summary>
        public bool Stamped => stampText != null && !string.IsNullOrEmpty(stampText.text);

        /// <summary>
        /// Tarif kartını TARİF kutusuna yerleştirir: kayıtlı poz (pano mm.x, mm.y, açı; [B] oyuncunun bıraktığı serbest yer) ya da
        /// kutunun çapası (<see cref="recipeHome"/>, yoksa <see cref="BoardLayout.Recipe"/> (625; 360,5)). Şeridin merkezi formun TARİF satırına
        /// (<see cref="BoardLayout.RecipeOnOrder"/>; Ek 4 · E3 11b) kırpılır: yuvaları ve çıktıyı örtmez. Mıknatıs panoda görünür. Gizliden gelen
        /// kart anında konur; görünen kart <c>motion.board.itemTuckS</c> ile süzülür.
        /// </summary>
        public void LayoutRecipe(BoardCardView card, Vector3? savedPose, bool animate)
        {
            if (card == null) return;
            Vector2 mm;
            float angle = 0f;
            if (savedPose.HasValue) { mm = new Vector2(savedPose.Value.x, savedPose.Value.y); angle = savedPose.Value.z; }
            else { mm = RecipeHomeMm(card.transform.parent); angle = BoardViewUtil.Num("board.k4.order.strip.angleDeg", -0.8f); }
            mm = ClampToOrder(mm);
            var target = BoardLayout.MmToLocal(mm, BoardLayout.CardZ(RecipeLevel));
            bool isNew = !card.gameObject.activeSelf || !recipeLaid.Contains(card);
            recipeLaid.Add(card);
            // Ek 4 · E3 11.8 (K4-S7): formdaki kart şerittir (kendi raptiyesi; mıknatıs gizli)
            card.SetFormMode(true);
            card.SetMagnetVisible(true);
            card.SetVisible(true);
            BoardViewUtil.Pose(card, target, angle, animate && !isNew, BoardViewUtil.Num("motion.board.itemTuckS", 0.15f), CardEase.EaseOut);
        }

        /// <summary>
        /// Tarif şeridinin merkezini formun TARİF satırına kırpar (şerit yuvaları ve çıktıyı örtmez; içteki poza dokunulmaz). Kural
        /// <see cref="BoardLayout.ClampRecipe"/>'tedir: sürükleme denetleyicisinin bırakma pozu ile aynı.
        /// </summary>
        public static Vector2 ClampToOrder(Vector2 mm) => BoardLayout.ClampRecipe(mm);

        /// <summary>
        /// TARİF kutusunun pano mm'si: çapa bağlıysa onun dünya konumu <paramref name="space"/>'in (kartların ebeveyni; model yereli)
        /// yereline çevrilir; değilse token (322, 340).
        /// </summary>
        public Vector2 RecipeHomeMm(Transform space)
        {
            if (recipeHome == null) return BoardLayout.Recipe;
            var frame = space != null ? space : transform.parent;
            var local = frame != null ? frame.InverseTransformPoint(recipeHome.position) : recipeHome.position;
            return BoardLayout.LocalToMm(local);
        }

        /// <summary>TARİF kutusu çapasının model yereli konumu (kart seviyesinin z'siyle; çapa yoksa tokenın (322, 340) mm'si).</summary>
        public Vector3 RecipeHomeLocal => BoardLayout.MmToLocal(RecipeHomeMm(null), BoardLayout.CardZ(RecipeLevel));
    }
}
