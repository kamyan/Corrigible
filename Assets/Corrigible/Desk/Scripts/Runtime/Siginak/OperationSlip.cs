using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Görev fişi (Revizyon 2 · S2): ekran katmanında kâğıt, sol masa kenarında (Kuzey ya da Güney Amerika seçiliyse sağda), −0,6°
    /// dönük. Başlık (OP kodu · bölge · ilerleme; sağında 01/02/03 sektör kutuları), SAHA satırları (bölge özelliği, imza makinesi,
    /// tehdit: işaret + etiket + değer; değer sarar), görev, BEDEL / ÖDÜL, kadro, BASKIN EMRİ VER (açık · üzerinde · basılı · devre
    /// dışı · yetersiz kaynak). Revizyon 6 · 3.10: 600 × 944 sabit kâğıt (space.slipW, space.slipH; bilgi fişi içerik boyunda), sektör
    /// satırları başlıktaki 01/02/03 kutularına indi; damga sözcüğü, sektörün adı ve türü üzerine gelmede. Eylem bloğunun önündeki esnek
    /// boşluk düğmeyi kâğıdın altında tutar; içerik kâğıda sığmazsa punto küçülmez, <see cref="Overflowing"/> testlere söyler. Cephe
    /// dışındaki bölgede bilgi fişi (eylem yok). İçerik <see cref="OperationSlipData"/> olarak gelir; fiş kararı vermez, düğme olayını
    /// bağlayıcı işler. Açılış ve kapanış dizisini (iğne, iplik) bağlayıcı yürütür; fiş yalnız kendi kayışını canlandırır.
    /// Ek 4 · E3 4d (tasarım K23, cevap Q7): üst satır kod + sağda vardiya, çift siyah başlık çizgisi, 44 px bölge adı, "bina · kanat nn";
    /// sektör kutuları çerçeveli (✓ mavi, ▶ siyah dolu, ■ kilitli); SAHA başlığı, simgesiz etiket/değer satırları (değer sütunu
    /// papers.k23.slip.labelColPx ya da en uzun etiket + 24, en az; satır 40 px, her ek satır 23 px, aralarında ince ayraç), SAHA bloğu
    /// tasarımın kalın çizgisine dek uzar; BEDEL / ÖDÜL iki sütun (ödül öğeleri "FON +10,0 · …", sarar); kadro satırında rol renkli disk,
    /// "ad · meslek", sağda CAN ve HAR · GÜÇ; ANALİST NOTU kutusu (S5: başlık var, alan boş; sabit kâğıda sığmazsa gizlenir); düğme ortalı,
    /// bedelsiz. × düğmesi, ilerleme satırı, GÖREV bloğu ve hazırken HAZIR damgası gizli (veri kurulur; kapatma Esc, harita dışı tık ve
    /// poz değişimiyle).
    /// </summary>
    public sealed class OperationSlip : MonoBehaviour
    {
        [Serializable] public sealed class Field
        {
            public GameObject root;
            public Image glyph;
            public TMP_Text label, value;
            public UiHoverTarget hover;
            [Tooltip("Ek 4 · E3 4d: satırın altındaki ince ayraç (son satırda kapalı; kalın çizgi bloğun altında).")]
            public Image rule;
            [Tooltip("Ek 4 · E3 4d: satırın yüksekliği (40 px, her ek değer satırı 23 px).")]
            public LayoutElement row;
        }

        /// <summary>
        /// Rev6 3.10: başlıktaki sektör kutusu (01/02/03): işaret (✓ alındı, ▶ sırada, kilit; yeniden işgalde ✕), altında no. Sıradaki
        /// sektörün kutusu sarı zeminli (slip.rowSelected); kuşatılan kanadın kutusu stamp.siege renginde çerçeveli. Damga sözcüğü,
        /// sektörün adı ve türü üzerine gelme etiketinde.
        /// </summary>
        [Serializable] public sealed class SectorBox
        {
            public RectTransform root;
            public Image back, mark, frame;
            public TMP_Text no;
            public UiHoverTarget hover;
        }

        [Serializable] public sealed class Reward
        {
            public GameObject root;
            public TMP_Text amount, unit;
        }

        [Serializable] public sealed class Member
        {
            public GameObject root;
            public Image disc;
            public TMP_Text letter, hp;
        }

        /// <summary>
        /// Kadro seçicinin bir uzmanı: tıklanır (Teknisyen ve eğitim baskını kilitli); seçili sarı, üzerinde açık sarı. Üst satırda
        /// disk + can, altında çipin bütün genişliğinde durum (SABİT, YEDEK, n GÜN; CP 700 14).
        /// </summary>
        [Serializable] public sealed class PickChip
        {
            public GameObject root;
            public Button button;
            public UiHoverTarget hover;
            public Image fill, disc;
            public TMP_Text letter, hp, status;
        }

        [Tooltip("Kâğıt: −0,6° dönük, kayar; çocukları dikey dizilir.")]
        [SerializeField] RectTransform paper;
        [SerializeField] CanvasGroup group;
        [SerializeField] TMP_Text code, region, progress;
        [Tooltip("Ek 4 · E3 4d: üst satırın sağındaki vardiya (V.014), sağa dayalı.")]
        [SerializeField] TMP_Text version;
        [Tooltip("Ek 4 · E3 4d: ÖDÜL sütununun değeri (öğeler tek satırda, sarar); eski ızgara gizli.")]
        [SerializeField] TMP_Text rewardLine;
        [Tooltip("Ek 4 · E3 4d (S5): ANALİST NOTU kutusu; başlık var, metin alanı boş. Eylemli kartlı fişte görünür; sığmazsa gizlenir.")]
        [SerializeField] GameObject analystNote;
        [SerializeField] TMP_Text analystText;
        [Tooltip("Bölgenin binası: bölge adının altında (LF 600 18), baskınlar bu binanın odalarında geçer.")]
        [SerializeField] TMP_Text building;
        [Tooltip("Bina satırının üzerine gelme etiketi: binanın notu (bina ne, olay neden orada).")]
        [SerializeField] UiHoverTarget buildingHover;
        [SerializeField] Button close;
        [SerializeField] Image closeEdge;
        [SerializeField] UiHoverTarget closeHover;
        [SerializeField] GameObject fieldBlock;
        [SerializeField] Field[] fields = Array.Empty<Field>();
        [Tooltip("Rev6 3.10: başlığın sağındaki üç sektör kutusu (sektör satırlarının yerine).")]
        [SerializeField] SectorBox[] sectorBoxes = Array.Empty<SectorBox>();
        [Tooltip("Rev6 3.10: bilgi fişinde açık (içerik boyu), eylemli fişte kapalı (sabit yükseklik).")]
        [SerializeField] ContentSizeFitter fitter;
        [Tooltip("Rev6 3.10: Action bloğunun önündeki esnek boşluk (flexibleHeight 1): düğme sabit kâğıdın altında kalır.")]
        [SerializeField] LayoutElement actionSpacer;
        [SerializeField] GameObject taskBlock, costBlock, teamBlock, actionBlock, infoBlock;
        [SerializeField] TMP_Text taskHead, task, cost, info;
        [SerializeField] Reward[] rewards = Array.Empty<Reward>();
        [SerializeField] TMP_Text teamName, teamExtra, teamStamp;
        [SerializeField] RectTransform teamStampRoot;
        [Tooltip("Damganın sütunu: uzun damgada (SONRAKİ VARDİYA, TEKNİSYEN YARALI) genişler, en çok 160 px; sığmazsa iki satır.")]
        [SerializeField] LayoutElement teamStampHolder;
        [SerializeField] Image teamStampFrame;
        [SerializeField] Member[] members = Array.Empty<Member>();
        [SerializeField] GameObject planningTeam;
        [SerializeField] FieldMemberFace[] planningMembers = Array.Empty<FieldMemberFace>();
        [SerializeField] TMP_Text planningStamp;
        [Tooltip("KADRO satırı: Teknisyen sabit, öteki dört uzmandan ikisi seçilir.")]
        [SerializeField] GameObject pickBlock;
        [SerializeField] TMP_Text pickHead;
        [Tooltip("Başlığın üstüne gelince seçimin notu (Teknisyen sabit, eksik seçim, eğitim baskını).")]
        [SerializeField] UiHoverTarget pickHover;
        [SerializeField] PickChip[] pickChips = Array.Empty<PickChip>();
        [SerializeField] Button action;
        [SerializeField] UiHoverTarget actionHover;
        [Tooltip("Düğmenin yüzü (dolgu + yazılar): üzerinde 2 px kalkar, basılıyken 2 px iner; gölge altında kalır.")]
        [SerializeField] RectTransform actionFace;
        [SerializeField] Image actionFill, actionShadow;
        [SerializeField] TMP_Text actionLabel, actionCost, actionNote, shortfall;
        [Tooltip("Tesis aşama 11: kuşatma kipinin ikinci düğmesi BIRAK (actionBlock içinde, asıl düğmenin altında). İlk tık onay sorar, ikinci tık bırakır; yalnız tıkla (Enter asıl eylemdir). Kuşatma yokken gizli.")]
        [SerializeField] Button yieldAction;
        [SerializeField] TMP_Text yieldLabel;
        [SerializeField] UiHoverTarget yieldHover;
        [SerializeField] Image yieldFill;
        [Tooltip("İğne (ipin fiş ucu): solda sağ üst köşede, sağda sol üst köşede.")]
        [SerializeField] RectTransform pin;
        [SerializeField] Sprite markDone, markReady, markLocked, markReoccupied, frameSolid, frameDashed;
        [Tooltip("Tehdit kademesi işaretleri (threat_tier_1…4).")]
        [SerializeField] Sprite[] tierGlyphs = Array.Empty<Sprite>();
        [Tooltip("Ekran kenarından ve üstten uzaklık (1080p referans px; eski fiş). Kartlı oyunda pay space.slipAt'ten.")]
        [SerializeField] Vector2 margin = new Vector2(22, 236);
        bool planning;
        [Tooltip("İğnenin kâğıdın üst köşesinden uzaklığı (px).")]
        [SerializeField] Vector2 pinInset = new Vector2(13, 60);
        [Tooltip("Ek 4 · E3 4d: sektör kutusunun işaretleri (çerçeve kutunun Frame'i, renkler colors.slip.k23.sector.*).")]
        [SerializeField] bool framedSectors;

        enum Phase { Hidden, Opening, Shown, Closing }

        Phase phase = Phase.Hidden;
        float phaseAt, slideDelay, pressAt = -1;
        bool right;
        SlipActionState actionState;
        bool[] chipPicked = Array.Empty<bool>(), chipLocked = Array.Empty<bool>();

        public event Action ActionClicked, CloseClicked;
        /// <summary>Tesis aşama 11: BIRAK düğmesine tıklandı (onay ve komut bağlayıcıda).</summary>
        public event Action YieldClicked;
        public event Action<string> PersonClicked;
        /// <summary>Kadro seçicide bir uzmana tıklandı (rol kimliği).</summary>
        public event Action<string> PickClicked;
        string[] chipRoles = Array.Empty<string>();
        /// <summary>Fiş açık (kapanırken değil).</summary>
        public bool IsOpen => gameObject.activeSelf && phase != Phase.Closing;
        public string RegionId { get; private set; }
        public bool HasAction { get; private set; }
        public bool ActionEnabled => actionState == SlipActionState.Ready;
        public SlipActionState ActionState => actionState;
        /// <summary>Tesis aşama 11: BIRAK düğmesi görünür ve tıklanır.</summary>
        public bool YieldShown => yieldAction != null && yieldAction.gameObject.activeSelf;
        public bool YieldInteractable => YieldShown && yieldAction.interactable;
        /// <summary>BIRAK düğmesinin yazısı (onay bekliyorken "EMİN MİSİN? · güven −1").</summary>
        public string YieldText => yieldLabel != null ? yieldLabel.text : null;
        /// <summary>Testler: BIRAK düğmesi (sahne bağı).</summary>
        public Button YieldButton => yieldAction;
        /// <summary>Kâğıt sağda (Kuzey ya da Güney Amerika).</summary>
        public bool OnRight => right;
        /// <summary>Kâğıdın kendisi (kadro raporu yanına oturur, kayarken onunla gider).</summary>
        public RectTransform Paper => paper;
        /// <summary>Kâğıdın görünürlüğü (açılış gecikmesinde 0); kadro raporu bununla birlikte belirir.</summary>
        public float Alpha => group.alpha;
        /// <summary>Rev6 3.10: eylemli fiş (emir ve kuşatma) sabit yükseklikte (space.slipH); bilgi fişi içerik boyunda.</summary>
        public bool FixedHeight { get; private set; }
        /// <summary>İçeriğin tercih edilen yüksekliği (esnek boşluk 0); Show sonrası düzen kurulmuş olur.</summary>
        public float ContentHeight => LayoutUtility.GetPreferredHeight(paper);
        /// <summary>Rev6 3.10: sabit kâğıda sığmayan içerik (punto küçülmez; testler false bekler).</summary>
        public bool Overflowing => FixedHeight && ContentHeight > paper.rect.height + 0.5f;

        /// <summary>İğnenin ekran noktası, kâğıt yerine oturmuşken (açılırken ip önce oraya çekilir).</summary>
        public Vector2 PinScreenAtRest
        {
            get
            {
                var parent = (RectTransform)paper.parent;
                var offset = parent.TransformVector(paper.anchoredPosition - RestPosition);
                return (Vector2)(pin.position - offset);
            }
        }

        static float SlideSeconds => SiginakTheme.Active.NumberOf("motion.slipSlideS", 0.22f);
        static float CloseSeconds => 0.18f;

        /// <summary>Rev6 3.10: kartlı oyunda fişin ekran kenarından ve üstten uzaklığı (space.slipAt; sağdayken ayna).</summary>
        static Vector2 PlanningMargin => new Vector2(SiginakTheme.Active.NumberOf("space.slipAt[0]", 52), SiginakTheme.Active.NumberOf("space.slipAt[1]", 62));
        Vector2 Margin => planning ? PlanningMargin : margin;
        Vector2 RestPosition => new Vector2(right ? -(Margin.x + paper.rect.width * 0.5f) : Margin.x + paper.rect.width * 0.5f, -Margin.y);

        void Awake()
        {
            // Tıklanan düğme EventSystem'de seçili kalmasın: Enter'ı yalnız masa okur (yoksa Submit de basar, rapor aynı karede onaylanır)
            DeskUi.NoNavigation(action);
            action.onClick.AddListener(() => ActionClicked?.Invoke());
            if (yieldAction != null)
            {
                DeskUi.NoNavigation(yieldAction);
                yieldAction.onClick.AddListener(() => YieldClicked?.Invoke());
            }
            close.onClick.AddListener(() => CloseClicked?.Invoke());
            foreach (var member in planningMembers) if (member) member.Clicked += id => PersonClicked?.Invoke(id);
            chipRoles = new string[pickChips.Length];
            chipPicked = new bool[pickChips.Length];
            chipLocked = new bool[pickChips.Length];
            for (int i = 0; i < pickChips.Length; i++)
            {
                int k = i;
                pickChips[i].button.onClick.AddListener(() => { if (!chipLocked[k] && chipRoles[k] != null) PickClicked?.Invoke(chipRoles[k]); });
            }
        }

        /// <summary>
        /// İçeriği yazar. Kapalıysa açılır: kâğıt <paramref name="slideDelay"/> sonra kenardan kayar (iğne ve iplik önce,
        /// bağlayıcıda). <paramref name="onRight"/> kâğıdın tarafı.
        /// </summary>
        public void Show(OperationSlipData d, bool onRight, float slideAfter = 0)
        {
            bool opening = !IsOpen;
            RegionId = d.RegionId;
            planning = d.Planning;
            HasAction = d.HasAction;
            var t = SiginakTheme.Active;
            gameObject.SetActive(true);
            // Rev6 3.10: genişlik ve (eylemli fişte) yükseklik Place'ten önce: dinlenme yeri ve iğne kâğıdın genişliğini okur
            FixedHeight = d.HasAction; // emir ve kuşatma fişi; bilgi fişi (d.Info) içerik boyunda
            if (fitter) fitter.enabled = !FixedHeight;
            if (actionSpacer) actionSpacer.gameObject.SetActive(FixedHeight);
            paper.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, t.NumberOf(Corrigible.Core.Loc.IsSource ? "space.slipW.tr" : "space.slipW.en", 600));
            if (FixedHeight) paper.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, t.NumberOf("space.slipH", 944));
            if (opening || right != onRight) Place(onRight);

            code.text = d.Code;
            if (version != null)
            {
                version.gameObject.SetActive(!string.IsNullOrEmpty(d.Version));
                version.text = d.Version ?? "";
            }
            region.text = d.Region;
            building.gameObject.SetActive(!string.IsNullOrEmpty(d.Building));
            building.text = d.Building ?? "";
            buildingHover.Title = d.BuildingHoverTitle;
            buildingHover.Line = d.BuildingHoverLine;
            progress.text = d.Progress;
            Fields(d, t);
            Sectors(d, t);

            bool infoOnly = !string.IsNullOrEmpty(d.Info);
            infoBlock.SetActive(infoOnly);
            info.text = d.Info ?? "";
            // Ek 4 · E3 4d (cevap Q7, S-K23-4): kartlı fişte GÖREV bloğu gizli (veri kurulur); eski fişte görünür
            taskBlock.SetActive(!infoOnly && !string.IsNullOrEmpty(d.Task) && !(d.Planning && rewardLine != null));
            taskHead.text = d.TaskHead ?? "";
            task.text = d.Task ?? "";
            costBlock.SetActive(!infoOnly && !string.IsNullOrEmpty(d.Cost));
            cost.text = d.Cost ?? "";
            // Tesis aşama 11 (P4b): kuşatma kipinde ödül yok: ÖDÜL satırı kalkar (fiş 1080'de BIRAK'la birlikte kadraja sığar); öbür
            // kiplerde satır bugünkü gibi
            if (rewards.Length > 0 && rewards[0].root != null && rewards[0].root.transform.parent != null && rewards[0].root.transform.parent.parent != null)
                rewards[0].root.transform.parent.parent.gameObject.SetActive(!d.Siege || d.Rewards.Count > 0);
            for (int i = 0; i < rewards.Length; i++)
            {
                var r = i < d.Rewards.Count ? d.Rewards[i] : null;
                rewards[i].root.SetActive(r != null);
                if (r == null) continue;
                rewards[i].amount.text = r.Amount;
                rewards[i].unit.text = r.Unit;
            }
            if (rewardLine != null) rewardLine.text = RewardLine(d);
            Team(d, t);
            Pick(d, t);
            Action(d, t);
            if (analystNote != null)
            {
                analystNote.SetActive(d.Planning && d.HasAction && !infoOnly);
                if (analystText != null) analystText.text = "";
            }

            if (opening)
            {
                phase = Phase.Opening;
                phaseAt = Time.unscaledTime;
                slideDelay = slideAfter;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(paper);
            // Ek 4 · E3 4d (S5): boş ANALİST NOTU kutusu sabit kâğıda sığmayan içerikte gizlenir (bilgi kaybı yok; en kötü durum testi)
            if (analystNote != null && analystNote.activeSelf && Overflowing && (analystText == null || string.IsNullOrEmpty(analystText.text)))
            {
                analystNote.SetActive(false);
                LayoutRebuilder.ForceRebuildLayoutImmediate(paper);
            }
            Update();
        }

        /// <summary>Ek 4 · E3 4d: ÖDÜL öğeleri "FON +10,0 · ERZAK +4,0 · …" (sıfır tutar yazılmaz; ayraç var olan "{0} · {1}" satırıyla).</summary>
        static string RewardLine(OperationSlipData d)
        {
            string line = null;
            foreach (var r in d.Rewards)
            {
                if (r == null || r.Zero) continue;
                string item = Corrigible.Core.Loc.F("{0} {1}", DeskText.Upper(r.Unit), r.Amount);
                line = line == null ? item : Corrigible.Core.Loc.F("{0} · {1}", line, item);
            }
            return line ?? "";
        }

        /// <summary>Kapanış: kâğıt kenara çekilir (0,18 s), sonra gizlenir. İpi bağlayıcı önce sarar (<paramref name="delay"/>).</summary>
        public void Close(float delay = 0)
        {
            if (!gameObject.activeSelf || phase == Phase.Closing) return;
            phase = Phase.Closing;
            phaseAt = Time.unscaledTime + delay;
        }

        /// <summary>Hemen gizler (yeni oyun, kayıttan devam).</summary>
        public void Hide()
        {
            RegionId = null;
            phase = Phase.Hidden;
            gameObject.SetActive(false);
        }

        /// <summary>Enter ile basış: yüz 0,06 s iner (fareyle basmakla aynı).</summary>
        public void Press() => pressAt = Time.unscaledTime;

        void Place(bool onRight)
        {
            right = onRight;
            paper.anchorMin = paper.anchorMax = new Vector2(right ? 1 : 0, 1);
            paper.pivot = new Vector2(0.5f, 1);
            paper.anchoredPosition = RestPosition;
            float w = paper.rect.width;
            pin.anchorMin = pin.anchorMax = new Vector2(0, 1);
            pin.anchoredPosition = new Vector2(right ? pinInset.x : w - pinInset.x, -pinInset.y);
            MirrorHead(SiginakTheme.Active);
        }

        /// <summary>
        /// Ek 4 · E3 4d: sağdaki fişte iğne sol üst köşede (iplik haritaya o kenardan iner) ve başlık satırına düşer. Tasarım yalnız soldaki fişi
        /// gösterir; sağda başlık satırı aynalanır: vardiya iğnenin yanında (papers.k23.slip.x.versionRight'ın aynası), kod sağa dayalı
        /// (x.code'un aynası). Tokenlar yoksa (eski fiş) dokunulmaz.
        /// </summary>
        void MirrorHead(SiginakTheme t)
        {
            if (t == null || code == null || version == null) return;
            float cx = t.NumberOf("papers.k23.slip.x.code", float.NaN), vr = t.NumberOf("papers.k23.slip.x.versionRight", float.NaN);
            if (float.IsNaN(cx) || float.IsNaN(vr)) return;
            Edge(code.rectTransform, right, cx);
            Edge(version.rectTransform, !right, paper.rect.width - vr);
            code.alignment = right ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
            version.alignment = right ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.TopRight;
        }

        /// <summary>Yazıyı üst kenarda, sol (ya da sağ) kenardan <paramref name="inset"/> içeride çapalar.</summary>
        static void Edge(RectTransform r, bool fromRight, float inset)
        {
            float x = fromRight ? 1 : 0;
            r.anchorMin = new Vector2(x, r.anchorMin.y);
            r.anchorMax = new Vector2(x, r.anchorMax.y);
            r.pivot = new Vector2(x, r.pivot.y);
            r.anchoredPosition = new Vector2(fromRight ? -inset : inset, r.anchoredPosition.y);
        }

        void Fields(OperationSlipData d, SiginakTheme t)
        {
            fieldBlock.SetActive(d.Fields.Count > 0);
            // Ek 4 · E3 4d: değer sütunu = max(papers.k23.slip.labelColPx, en uzun etiket + 24) − bloğun sol payı (iki dilde 153,8)
            float labelEnd = 0;
            for (int i = 0; i < fields.Length && i < d.Fields.Count; i++)
                if (fields[i].label != null && d.Fields[i] != null)
                    labelEnd = Mathf.Max(labelEnd, fields[i].label.GetPreferredValues(d.Fields[i].Label ?? "").x);
            for (int i = 0; i < fields.Length; i++)
            {
                var f = fields[i];
                var data = i < d.Fields.Count ? d.Fields[i] : null;
                f.root.SetActive(data != null);
                if (data == null) continue;
                if (f.row != null)
                {
                    LayoutField(f, data, t, labelEnd, i == d.Fields.Count - 1 || i == fields.Length - 1);
                    continue;
                }
                if (data.Tier > 0 && tierGlyphs.Length > 0)
                {
                    f.glyph.sprite = tierGlyphs[Mathf.Clamp(data.Tier, 1, tierGlyphs.Length) - 1];
                    f.glyph.color = Color.white;
                }
                else
                {
                    DeskSprites.Apply(f.glyph, data.Glyph);
                    f.glyph.color = t.ColorOf("ink");
                }
                f.label.text = data.Label;
                f.value.text = data.Value;
                // Tehdit değeri kırmızı CP 700 20; öteki değerler LF 600 18 mürekkep
                bool tier = data.Tier > 0;
                t.ApplyType(f.value, tier ? "costValue" : "sahaValue");
                // Tesis aşama 10: ÖNLEM satırının değeri (önlem varken) kırmızı, yazı rolü öbür SAHA değerleriyle aynı
                f.value.color = tier || data.Alert ? t.ColorOf("status.threat") : t.ColorOf("ink");
                f.hover.Title = data.HoverTitle;
                f.hover.Line = data.HoverLine;
            }
        }

        /// <summary>
        /// Ek 4 · E3 4d (tasarım K23): simgesiz satır. Etiket CP 700 15 (sahaLabel), değer LF 400 18 (sahaValue) mürekkep, tehditte etiket
        /// kırmızı; değer sütunu kuraldan, sarar (satır adımı 23 px). Satır 40 px, her ek satır 23 px; ayraç son tabanın 12 px altında (son
        /// satırda yok). Taban çizgileri font ölçüsünden hizalanır (etiket değerin ilk satırıyla aynı tabanda).
        /// </summary>
        void LayoutField(Field f, SlipField data, SiginakTheme t, float labelEnd, bool lastRow)
        {
            if (f.glyph != null) f.glyph.gameObject.SetActive(false);
            float pad = t.NumberOf("papers.k23.slip.sahaPadPx", 31), colPx = t.NumberOf("papers.k23.slip.labelColPx", 153.8f);
            float rowPx = t.NumberOf("papers.k23.slip.rowPx", 40), stepPx = t.NumberOf("papers.k23.slip.lineStepPx", 23);
            float ruleBelow = t.NumberOf("papers.k23.slip.ruleBelowBaselinePx", 12);
            float valueX = Mathf.Max(colPx, pad + labelEnd + t.NumberOf("papers.k23.slip.labelGapPx", 24)) - pad;
            f.label.text = data.Label;
            f.value.text = data.Value;
            t.ApplyType(f.label, "sahaLabel");
            t.ApplyType(f.value, "sahaValue");
            f.label.color = data.Tier > 0 ? t.ColorOf("status.threat") : t.ColorOf("slip.k23.labelInk");
            f.value.color = data.Alert ? t.ColorOf("status.threat") : t.ColorOf("slip.k23.valueInk");
            f.value.textWrappingMode = TextWrappingModes.Normal;
            f.value.lineSpacing = (stepPx - LineHeight(f.value)) / f.value.fontSize * 100f;
            // Satırın genişliği kâğıttan ve SAHA bloğunun paylarından (Edit modunda düzen henüz kurulmamış olabilir)
            var group = f.root.transform.parent != null ? f.root.transform.parent.GetComponent<HorizontalOrVerticalLayoutGroup>() : null;
            float width = paper.rect.width - (group != null ? group.padding.left + group.padding.right : 2 * pad);
            var vr = f.value.rectTransform;
            vr.anchorMin = vr.anchorMax = vr.pivot = new Vector2(0, 1);
            vr.sizeDelta = new Vector2(width - valueX, rowPx + stepPx);
            vr.anchoredPosition = new Vector2(valueX, 0);
            f.value.ForceMeshUpdate();
            int lines = Mathf.Max(1, f.value.textInfo.lineCount);
            var lr = f.label.rectTransform;
            lr.anchorMin = lr.anchorMax = lr.pivot = new Vector2(0, 1);
            lr.sizeDelta = new Vector2(valueX - 4, LineHeight(f.label));
            lr.anchoredPosition = new Vector2(0, -(Ascent(f.value) - Ascent(f.label)));
            float h = rowPx + stepPx * (lines - 1);
            f.row.minHeight = rowPx;
            f.row.preferredHeight = h;
            vr.sizeDelta = new Vector2(width - valueX, h);
            if (f.rule != null)
            {
                f.rule.gameObject.SetActive(!lastRow);
                var rr = f.rule.rectTransform;
                rr.anchorMin = new Vector2(0, 1);
                rr.anchorMax = new Vector2(1, 1);
                rr.pivot = new Vector2(0.5f, 1);
                // Yumuşak kenarlı çizgi sprite'ı (ui_line_h_aa): kutu çizginin 1 px üstünden 3 px
                rr.sizeDelta = new Vector2(0, 3);
                rr.anchoredPosition = new Vector2(0, -(Ascent(f.value) + stepPx * (lines - 1) + ruleBelow) + 1);
                f.rule.color = t.ColorOf("slip.k23.fieldRule");
            }
            f.hover.Title = data.HoverTitle;
            f.hover.Line = data.HoverLine;
        }

        /// <summary>İlk satırın tabanı TMP kutusunun üstünden (px): yüz bilgisinin ascentLine'ı × punto / pointSize.</summary>
        static float Ascent(TMP_Text x) => x.font == null ? x.fontSize * 0.8f : x.font.faceInfo.ascentLine / x.font.faceInfo.pointSize * x.fontSize;
        /// <summary>Tek satırın yüksekliği (px): yüz bilgisinin lineHeight'ı × punto / pointSize.</summary>
        static float LineHeight(TMP_Text x) => x.font == null ? x.fontSize * 1.2f : x.font.faceInfo.lineHeight / x.font.faceInfo.pointSize * x.fontSize;

        /// <summary>
        /// Rev6 3.10: sektör kutuları. İşaret sırasına göre (kuşatma ✓, yeniden işgal ✕, alındı ✓, sırada ▶, kilitli); sıradakinin zemini
        /// sarı, kuşatılan kanadın çerçevesi stamp.siege. Üzerine gelme başlığı damga sözcüğü, satırı "no · ad · tür" (kilitlide neden).
        /// </summary>
        void Sectors(OperationSlipData d, SiginakTheme t)
        {
            for (int i = 0; i < sectorBoxes.Length; i++)
            {
                var box = sectorBoxes[i];
                var s = i < d.Sectors.Count ? d.Sectors[i] : null;
                box.root.gameObject.SetActive(s != null);
                if (s == null) continue;
                box.no.text = s.No;
                box.no.color = s.Mark == SectorMark.Locked ? t.ColorOf("ink3") : t.ColorOf("ink2");
                box.mark.sprite = s.Siege ? markDone : s.Reoccupied ? markReoccupied : s.Mark == SectorMark.Retaken ? markDone
                    : s.Mark == SectorMark.Ready ? markReady : markLocked;
                box.back.color = s.Highlight ? t.ColorOf("slip.rowSelected") : Color.clear;
                box.frame.gameObject.SetActive(s.Siege);
                if (s.Siege) box.frame.color = t.ColorOf("stamp.siege");
                if (framedSectors) FramedSector(box, s, t);
                // Tesis aşama 11: kuşatılan kanat "KUŞATMA" (Rev6 S22: kendi anahtarı stamp.siege; BASKINA HAZIR yeşil)
                string word = s.Siege ? Corrigible.Core.Loc.T("KUŞATMA") : s.Mark switch
                {
                    SectorMark.Retaken => Corrigible.Core.Loc.T("GERİ ALINDI"),
                    SectorMark.Ready => Corrigible.Core.Loc.T("BASKINA HAZIR"),
                    _ => Corrigible.Core.Loc.T("KİLİTLİ"),
                };
                string line = Corrigible.Core.Loc.F("{0} · {1}", Corrigible.Core.Loc.F("{0} · {1}", s.No, s.Name), s.Kind);
                box.hover.Title = word;
                box.hover.Line = s.Hover != null ? Corrigible.Core.Loc.F("{0} · {1}", line, s.Hover) : line;
            }
        }

        /// <summary>
        /// Ek 4 · E3 4d (tasarım K23): kutu çerçeveli; alındı ✓ mavi çerçeve, sırada ▶ siyah dolu kutuda açık üçgen, kilitli ■ soluk çerçeve
        /// (sıradakinin sarı zemini kalktı); kuşatılan kanat stamp.siege çerçevesiyle ✓; yeniden işgal eski ✕ işareti (çerçevesiz).
        /// Numaralar mürekkep.
        /// </summary>
        void FramedSector(SectorBox box, SlipSector s, SiginakTheme t)
        {
            bool reoccupied = s.Reoccupied && !s.Siege;
            string key = s.Siege ? "stamp.siege" : s.Mark == SectorMark.Retaken ? "slip.k23.sector.done" : s.Mark == SectorMark.Ready ? "slip.k23.sector.ready" : "slip.k23.sector.locked";
            box.frame.gameObject.SetActive(!reoccupied);
            box.frame.color = t.ColorOf(key);
            box.back.color = !reoccupied && !s.Siege && s.Mark == SectorMark.Ready ? t.ColorOf("slip.k23.sector.ready") : Color.clear;
            box.mark.color = reoccupied ? Color.white : !s.Siege && s.Mark == SectorMark.Ready ? t.ColorOf("slip.k23.sector.readyMark") : t.ColorOf(key);
            box.no.color = t.ColorOf("slip.k23.labelInk");
        }

        void Team(OperationSlipData d, SiginakTheme t)
        {
            bool show = !string.IsNullOrEmpty(d.TeamName) && string.IsNullOrEmpty(d.Info);
            teamBlock.SetActive(show && !d.Planning);
            if (planningTeam) planningTeam.SetActive(show && d.Planning);
            if (!show) return;
            if (d.Planning && planningTeam)
            {
                if (planningStamp)
                {
                    planningStamp.text = d.TeamStamp;
                    // Ek 4 · E3 4d (cevap Q7, S-K23-6): hazırken HAZIR damgası gizli, eksikken ("KADRO EKSİK · PANOYU DÜZENLE") görünür
                    planningStamp.gameObject.SetActive(!(d.TeamReady && rewardLine != null));
                }
                for (int i = 0; i < planningMembers.Length; i++)
                {
                    var member = i < d.Members.Count ? d.Members[i] : null;
                    planningMembers[i].gameObject.SetActive(member != null);
                    if (member == null) continue;
                    planningMembers[i].Bind(member.PersonId, member.Name, member.Profession, member.Stats, member.Equipment,
                        member.Slots, member.Health, member.MaxHealth, member.Hover, member.Letter);
                    if (member.HpLine != null)
                        planningMembers[i].SlipLine(member.HpLine, member.MoveLine,
                            t.ColorOf("slip.k23.roleDisc." + (member.Role ?? "tek")), t.ColorOf("slip.k23.roleLetter"),
                            member.Hurt ? t.ColorOf("slip.k23.hpHurt") : t.ColorOf("slip.k23.hpInk"));
                }
                return;
            }
            teamName.text = d.TeamName;
            for (int i = 0; i < members.Length; i++)
            {
                var m = members[i];
                var data = i < d.Members.Count ? d.Members[i] : null;
                m.root.SetActive(data != null);
                if (data == null) continue;
                m.letter.text = data.Letter;
                m.hp.text = data.Rookie ? Corrigible.Core.Loc.F("{0} yedek", data.Hp) : data.Hp;
                // Eksik rol soluk disk; yedek uzmanın diski aynı, canın yanında “yedek”
                m.disc.color = data.Missing ? t.ColorOf("ui.disabledFill") : t.ColorOf("slip.teamDisc");
                m.hp.color = data.Missing ? t.ColorOf("ink3") : t.ColorOf("ink");
            }
            teamExtra.gameObject.SetActive(!string.IsNullOrEmpty(d.TeamExtra));
            teamExtra.text = d.TeamExtra ?? "";
            Stamp(teamStampRoot, teamStampFrame, teamStamp, d.TeamReady ? "stamp.teamReady" : "stamp.injured",
                d.TeamStamp ?? "", 3, 160);
            teamStampHolder.preferredWidth = teamStampHolder.minWidth = Mathf.Max(80, teamStampRoot.sizeDelta.x + 6);
        }

        /// <summary>KADRO: disk + can (altında durum); seçili sarı dolgu, seçilmemişin diski soluk, kilitli olan tıklanmaz.</summary>
        void Pick(OperationSlipData d, SiginakTheme t)
        {
            bool show = pickBlock != null && d.Pick.Count > 0 && string.IsNullOrEmpty(d.Info);
            if (pickBlock != null) pickBlock.SetActive(show);
            if (!show) return;
            pickHead.text = d.PickHead ?? "";
            for (int i = 0; i < pickChips.Length; i++)
            {
                var c = pickChips[i];
                var p = i < d.Pick.Count ? d.Pick[i] : null;
                c.root.SetActive(p != null);
                chipRoles[i] = p?.Role;
                if (p == null) continue;
                chipPicked[i] = p.Picked;
                chipLocked[i] = p.Locked;
                c.button.interactable = !p.Locked;
                c.letter.text = p.Letter;
                c.hp.text = p.Hp;
                // Durum canın altında değil çipin bütün genişliğinde (dar can sütununa sığmıyordu, yandaki çipe taşıyordu)
                c.status.gameObject.SetActive(!string.IsNullOrEmpty(p.Status));
                c.status.text = p.Status ?? "";
                c.disc.color = p.Picked ? t.ColorOf("slip.teamDisc") : t.ColorOf("ui.disabledFill");
                c.letter.color = p.Picked ? t.ColorOf("ink") : t.ColorOf("ink3");
                c.hp.color = c.status.color = p.Picked ? (p.Down ? t.ColorOf("status.threat") : t.ColorOf("ink")) : t.ColorOf("ink3");
                c.hover.Title = p.HoverTitle;
                c.hover.Line = p.HoverLine;
            }
            if (pickHover != null) { pickHover.Title = d.PickHead; pickHover.Line = d.PickNote; }
        }

        void Action(OperationSlipData d, SiginakTheme t)
        {
            actionBlock.SetActive(d.HasAction);
            actionState = d.ActionState;
            // Yetersiz kaynakta düğme açık kalır (basınca komut çağrılmaz); devre dışında Button kapalı
            action.interactable = d.HasAction && d.ActionState != SlipActionState.Disabled;
            actionLabel.text = d.Action ?? "";
            bool disabled = d.ActionState == SlipActionState.Disabled;
            // Bedel: yetersizse üstü çizik; devre dışında yerine kısa gerekçe. Ek 4 · E3 4d (cevap Q7, S-K23-7): kartlı fişte bedel düğmede
            // yazılmaz (BEDEL sütununda; yetersiz fon satırı kalır)
            actionCost.gameObject.SetActive(!disabled && !(d.Planning && rewardLine != null));
            actionCost.text = d.ActionState == SlipActionState.Shortfall ? "<s>" + d.ActionCost + "</s>" : d.ActionCost ?? "";
            actionNote.gameObject.SetActive(disabled && !string.IsNullOrEmpty(d.ActionNote));
            actionNote.text = d.ActionNote ?? "";
            shortfall.gameObject.SetActive(d.ActionState == SlipActionState.Shortfall);
            shortfall.text = d.Shortfall ?? "";
            actionFill.color = t.ColorOf(disabled ? "slip.buttonDisabled" : "ui.inkButton");
            actionLabel.color = actionNote.color = t.ColorOf(disabled ? "slip.buttonDisabledText" : "ui.inkButtonText");
            actionCost.color = t.ColorOf("slip.buttonKey");
            actionShadow.gameObject.SetActive(!disabled);
            actionHover.Title = d.ActionState == SlipActionState.Ready ? null : disabled ? d.ActionNote : Corrigible.Core.Loc.T("FON YETERSİZ");
            actionHover.Line = d.Reason;
            Yield(d, t);
        }

        /// <summary>
        /// Tesis aşama 11: BIRAK (kuşatma kipinde). Açıkken kâğıt zeminde mürekkep yazı ve bedel ("BIRAK · güven −1"); onay beklerken
        /// tehdit renginde dolgu ve "EMİN MİSİN? · güven −1"; kapalıyken soluk, üzerine gelince gerekçe. Kuşatma yokken gizli (eski fiş).
        /// </summary>
        void Yield(OperationSlipData d, SiginakTheme t)
        {
            if (yieldAction == null) return;
            bool show = d.HasAction && d.HasYield;
            yieldAction.gameObject.SetActive(show);
            if (!show) return;
            yieldAction.interactable = d.YieldEnabled;
            if (yieldLabel != null)
            {
                yieldLabel.text = d.YieldArmed ? d.Yield ?? "" : string.IsNullOrEmpty(d.YieldCost) ? d.Yield ?? "" : Corrigible.Core.Loc.F("{0} · {1}", d.Yield, d.YieldCost);
                yieldLabel.color = t.ColorOf(!d.YieldEnabled ? "slip.buttonDisabledText" : d.YieldArmed ? "ui.inkButtonText" : "ink");
            }
            if (yieldFill != null)
                yieldFill.color = !d.YieldEnabled ? t.ColorOf("slip.buttonDisabled") : d.YieldArmed ? t.ColorOf("status.threat") : t.ColorOf("slip.rowHover");
            if (yieldHover != null)
            {
                yieldHover.Title = d.YieldEnabled ? null : d.Yield;
                yieldHover.Line = d.YieldEnabled ? null : d.YieldReason;
            }
        }

        void Stamp(RectTransform root, Image frame, TMP_Text text, string key, string word, float angle, float maxWidth = 0)
        {
            var t = SiginakTheme.Active;
            var c = t.ColorOf(key);
            bool dashed = t.Text(key + ".edge") == "dashed";
            frame.sprite = dashed ? frameDashed : frameSolid;
            frame.type = dashed ? Image.Type.Tiled : Image.Type.Sliced;
            frame.fillCenter = !dashed;
            frame.color = c;
            text.color = c;
            text.text = word;
            // Damga yazıya göre (CP 700 14, kenar 2 px, iç pay 2/6 px); −2…−4° dönük. Sütuna sığmayan iki satıra kırılır.
            var pad = new Vector2(16, 8);
            var size = text.GetPreferredValues(word);
            bool wrap = maxWidth > 0 && size.x + pad.x > maxWidth;
            text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            if (wrap) size = new Vector2(maxWidth - pad.x, text.GetPreferredValues(word, maxWidth - pad.x, 0).y);
            root.sizeDelta = size + pad;
            root.localRotation = Quaternion.Euler(0, 0, angle);
        }

        void Update()
        {
            var t = SiginakTheme.Active;
            float now = Time.unscaledTime;
            // Kayış: açılırken kenardan oturur, kapanırken kenara çekilir
            float away = (paper.rect.width + Margin.x + 24) * (right ? 1 : -1);
            switch (phase)
            {
                case Phase.Opening:
                {
                    float p = Mathf.Clamp01((now - phaseAt - slideDelay) / SlideSeconds);
                    float e = 1 - (1 - p) * (1 - p);
                    paper.anchoredPosition = RestPosition + new Vector2(away * (1 - e), 0);
                    group.alpha = now - phaseAt < slideDelay ? 0 : 1;
                    if (p >= 1) phase = Phase.Shown;
                    break;
                }
                case Phase.Closing:
                {
                    float p = Mathf.Clamp01((now - phaseAt) / CloseSeconds);
                    paper.anchoredPosition = RestPosition + new Vector2(away * p * p, 0);
                    if (p >= 1) Hide();
                    return;
                }
                case Phase.Shown:
                    paper.anchoredPosition = RestPosition;
                    group.alpha = 1;
                    break;
            }

            // Kadro: seçili sarı %34, üzerinde sarı %18 (kilitli uzman seçilmez)
            for (int i = 0; i < pickChips.Length && i < chipPicked.Length; i++)
            {
                var c = pickChips[i];
                if (!c.root.activeSelf) continue;
                bool chipOver = c.hover.Over && !chipLocked[i];
                var fill = chipPicked[i] ? t.ColorOf("slip.rowSelected") : chipOver ? t.ColorOf("slip.rowHover") : Color.clear;
                c.fill.color = fill;
            }

            // Esc: üzerinde çerçeve koyulaşır
            closeEdge.color = closeHover.Over ? t.ColorOf("ink") : t.ColorOf("ink2");

            // BASKIN EMRİ VER: üzerinde 2 px kalkar (gölge 5), basılı 2 px iner (gölge 0), Enter'da 0,06 s basılı
            bool disabled = actionState == SlipActionState.Disabled;
            bool pressed = !disabled && (actionHover.Pressed || pressAt >= 0 && now - pressAt < 0.06f);
            bool over = !disabled && actionHover.Over && !pressed;
            // Ek 4 · E3 4d (K73): gölge payı tokendan (space.inkButtonDrop: duruşta 5, üzerinde 7, basılı 1; eski 3/5/0)
            float lift = pressed ? -2 : over ? 2 : 0;
            float shadow = pressed ? t.NumberOf("space.inkButtonDrop[2]", 0) : over ? t.NumberOf("space.inkButtonDrop[1]", 5) : t.NumberOf("space.inkButtonDrop[0]", 3);
            actionFace.anchoredPosition = new Vector2(0, lift);
            actionShadow.rectTransform.anchoredPosition = new Vector2(0, lift - shadow);
        }
    }
}
