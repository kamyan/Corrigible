using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Rev6 S28 · K8A-oku: aday kartının ekran kartı (SiginakHud, Overlay; kfix ölçüleri, 1920×1080). Karartma (%58) teleks şeridinin
    /// üstünde biter (alt 59 px açık); kart 700 × 640, karşı saat yönüne 0,7° dönük; sağında KABUL ve GERİ ÇEVİR düğmeleri, altlarında kapı
    /// fişi satırı ve bırakma ipucu. Kartta portre, ad, meslek, beden, üç KADEME kutusu (etkin olan mavi tikli; renk kademeye göre
    /// değişmez, S29) ve NEDEN / GETİRİ / BEDEL satırları, altta not. Satırlar sığmazsa önce sondan başlayarak etkiler (ayrıntı) düşer
    /// (<see cref="Degraded"/>), yine sığmazsa <see cref="Overflowing"/>.
    /// <para>Yalnız çizer ve olay yayar (<see cref="StampClicked"/>, <see cref="Dismissed"/>): komut yazmaz, simülasyonu okumaz, <c>Loc</c>
    /// çağırmaz (metinler <see cref="CandidateReadCardData"/> ile çevrilmiş gelir; sabit iki yazı <c>DeskLocText</c>). Sağ tık (karartma ya
    /// da kart üstünde) <see cref="Dismissed"/>. Hiyerarşi sahnede hazır (tek seferlik Rev6A3K8OkumaOnce); çalışırken nesne yaratmaz.</para>
    /// </summary>
    public sealed class CandidateReadCardView : MonoBehaviour, IPointerClickHandler
    {
        [Serializable] public sealed class TierBox { public RectTransform root; public Image frame, fill; public UILineGraphic tick; public TMP_Text label; }
        [Serializable] public sealed class StampButton { public Button button; public CanvasGroup group; public Image fill, edge; public TMP_Text title, sub; }
        [Serializable] public sealed class Row { public RectTransform root; public TMP_Text label, value, detail; public Image rule; }

        public const int TierCount = 3, RowCount = 3;

        // Kart yereli (px, sol üst köken); kfix taban çizgileri üst kenara çevrildi
        const float Pad = 34f, InnerInset = 14f, ContentW = 632f;
        const float HeadY = 38f, HeadH = 18f, HeadRuleY = 62f;
        const float GroundX = 34f, GroundY = 84f, GroundW = 150f, GroundH = 186f, PortraitInset = 8f, CornerPx = 14f;
        const float NameX = 210f, NameW = 456f, NameH = 46f;
        const float JobX = 212f, JobW = 454f, JobH = 28f, StatsY = 178f, StatsH = 24f;
        const float TierLabelY = 302f, TierY = 326f, TierW = 200f, TierH = 50f, TierStep = 214f, TierFillInset = 3f, TierLabelX = 64f;
        const float TickThickness = 4f;
        const float RowsTop = 414f, RowsLimit = 580f, ValueX = 170f, ValueW = 496f, LabelW = 130f;
        const float ValueRise = 4f, DetailGap = 2f;
        const float FootH = 26f;
        const float ButtonW = 300f, ButtonH = 92f, ButtonEdgeInset = 6f, ButtonTitleH = 40f, ButtonSubH = 24f;
        const float ButtonTextPad = 8f;
        static readonly Vector2 AdmitCentre = new Vector2(440f, 194f), RejectCentre = new Vector2(440f, 74f);
        static readonly Vector2 DismissCentre = new Vector2(440f, -46f);
        const float SlipW = 420f, SlipH = 26f, DismissH = 24f;
        static readonly Vector2 ImpressionCentre = new Vector2(470f, 470f);
        const float ImpressionTiltDeg = 6f, ImpressionPadX = 22f, ImpressionPadY = 12f, ImpressionScaleFrom = 1.25f;
        const float OpenRisePx = 12f, OpenScaleFrom = 0.97f, DimBottomPx = 59f;
        static readonly Vector2[] TickPoints = { new Vector2(18, 26), new Vector2(30, 38), new Vector2(50, 14) };

        [SerializeField] CanvasGroup group;
        [Tooltip("Tam ekran karartma; alt 59 px (teleks şeridi) açık.")]
        [SerializeField] Image dim;
        [Tooltip("700 × 640, pivot orta.")]
        [SerializeField] RectTransform card;
        [SerializeField] Image shadow, paper, innerFrame, headRule;
        [Tooltip("head: sabit künye (DeskLocText \"KYGA · ADAY KARTI\"); shift: geliş vardiyası.")]
        [SerializeField] TMP_Text head, shift;
        [SerializeField] Image portraitGround;
        [SerializeField] RawImage portrait;
        [SerializeField] Image[] portraitCorners = new Image[4];
        [SerializeField] PortraitLibrary portraits;
        [Tooltip("tierLabel: sabit (DeskLocText \"KADEME\").")]
        [SerializeField] TMP_Text nameText, professionText, statsText, tierLabel;
        [SerializeField] TierBox[] tiers = new TierBox[TierCount];
        [SerializeField] Row[] rows = new Row[RowCount];
        [SerializeField] TMP_Text foot;
        [SerializeField] StampButton admit, reject;
        [SerializeField] TMP_Text slipLine, dismissLine;
        [Header("KABUL izi")]
        [SerializeField] RectTransform impression;
        [SerializeField] CanvasGroup impressionGroup;
        [SerializeField] Image impressionFrame;
        [SerializeField] TMP_Text impressionLine1, impressionLine2;

        enum Phase { Hidden, Opening, Open, Impression, Closing }

        Phase phase = Phase.Hidden;
        float openT, impressionT;
        bool wired;

        /// <summary>KABUL ya da GERİ ÇEVİR düğmesine tıklandı.</summary>
        public event Action<StampChoice> StampClicked;
        /// <summary>Sağ tık (karartma ya da kart üstünde): kartı bırak.</summary>
        public event Action Dismissed;

        /// <summary>Kart açık (Show → true; Hide ya da iz → false).</summary>
        public bool IsOpen { get; private set; }
        public bool Visible => group != null && group.alpha > 0.001f;
        public bool Overflowing { get; private set; }
        /// <summary>Bir ya da daha çok satırın etkileri sığmadı (yalnız adlar yazıldı).</summary>
        public bool Degraded { get; private set; }
        public CandidateReadCardData Data { get; private set; }
        public RectTransform Card => card;
        public Image Dim => dim;
        public CanvasGroup Group => group;
        public Button AdmitButton => admit?.button;
        public Button RejectButton => reject?.button;
        public CanvasGroup AdmitGroup => admit?.group;
        public TMP_Text NameText => nameText;
        public TMP_Text Foot => foot;
        public RectTransform Impression => impression;
        public bool ImpressionVisible => impressionGroup != null && impressionGroup.alpha > 0.001f;
        public RawImage Portrait => portrait;
        public TMP_Text RowValue(int i) => rows != null && i >= 0 && i < rows.Length ? rows[i]?.value : null;
        public TMP_Text RowDetail(int i) => rows != null && i >= 0 && i < rows.Length ? rows[i]?.detail : null;
        public TMP_Text TierText(int i) => tiers != null && i >= 0 && i < tiers.Length ? tiers[i]?.label : null;

        /// <summary>Bütün yazılar (testler: punto ve EN harf denetimi).</summary>
        public IEnumerable<TMP_Text> Texts
        {
            get
            {
                foreach (var t in new[] { head, shift, nameText, professionText, statsText, tierLabel, foot, slipLine, dismissLine, impressionLine1, impressionLine2 })
                    if (t != null) yield return t;
                if (tiers != null) foreach (var b in tiers) if (b?.label != null) yield return b.label;
                if (rows != null)
                    foreach (var r in rows)
                    {
                        if (r == null) continue;
                        if (r.label != null) yield return r.label;
                        if (r.value != null) yield return r.value;
                        if (r.detail != null) yield return r.detail;
                    }
                foreach (var s in new[] { admit, reject })
                {
                    if (s == null) continue;
                    if (s.title != null) yield return s.title;
                    if (s.sub != null) yield return s.sub;
                }
            }
        }

        // ------------------------------------------------------------------ tema

        static Color Col(string key, Color fallback) => BoardViewUtil.Col(key, fallback);
        static float Num(string key, float fallback) => BoardViewUtil.Num(key, fallback);
        static float InS => Num("admission.readCard.inS", 0.18f);
        static float OutS => Num("admission.readCard.outS", 0.15f);
        static float HoldS => Num("admission.readCard.impressionHoldS", 0.35f);
        static float PressS => Num("admission.motion.stampPressS", 0.12f);
        static float DimAlpha => Num("admission.readCard.dimAlpha", 0.58f);
        /// <summary>
        /// Karartmanın doğrusal karışım üssü (Ek 4 · E3 10g; Ek4-V41'in formülü): tasarımın tuvali karartmayı gama uzayında karıştırır (arka plan
        /// sRGB'de × (1 − α) ≈ × 0,45), Overlay doğrusal uzayda (× 0,67 görünür); Image alfası 1 − (1 − α)^k. Yedek 1 (1.4'teki hâl).
        /// </summary>
        static float DimK => Num("admission.readCard.dimLinearK", 1f);
        static float DisabledAlpha => Num("admission.readCard.disabledAlpha", 0.45f);
        /// <summary>Kartın dönüşü (token tuval yönünde −0,7°; Unity'de +0,7 = karşı saat yönü).</summary>
        static float RotDeg => Num("admission.readCard.rotDeg", -0.7f);
        static Vector2 SizePx => new Vector2(Num("admission.readCard.sizePx[0]", 700f), Num("admission.readCard.sizePx[1]", 640f));
        static Vector2 AtPx => new Vector2(Num("admission.readCard.atPx[0]", 470f), Num("admission.readCard.atPx[1]", 150f));
        /// <summary>Kartın dinlenme yeri (merkez çapalı, 1920×1080): atPx sol üst köşe → merkez (−140, 70).</summary>
        public static Vector2 RestPosition { get { var s = SizePx; var a = AtPx; return new Vector2(a.x + s.x / 2f - 960f, 540f - (a.y + s.y / 2f)); } }

        static Color Ink => Col("admission.readCard.ink", new Color32(0x2B, 0x27, 0x22, 0xFF));
        static Color HeadInk => Col("admission.readCard.headInk", new Color32(0x6E, 0x66, 0x5A, 0xFF));
        static Color NameInk => Col("admission.readCard.nameInk", new Color32(0x22, 0x20, 0x1C, 0xFF));
        static Color SubInk => Col("admission.readCard.subInk", new Color32(0x3A, 0x35, 0x2C, 0xFF));
        static Color FootInk => Col("admission.readCard.footInk", new Color32(0x5A, 0x53, 0x48, 0xFF));
        static Color RuleInk => Col("admission.readCard.ruleInk", new Color(0x46 / 255f, 0x3E / 255f, 0x30 / 255f, 0.25f));
        static Color FrameInk => Col("admission.readCard.frameInk", new Color(0x46 / 255f, 0x3E / 255f, 0x30 / 255f, 0.35f));
        static Color PaperInk => Col("admission.readCard.paper", new Color32(0xEE, 0xE6, 0xD0, 0xFF));
        static Color GroundInk => Col("admission.readCard.portraitGround", new Color32(0xD8, 0xCD, 0xB2, 0xFF));
        static Color TierFill => Col("admission.readCard.tierFill", new Color(0x26 / 255f, 0x40 / 255f, 0x7A / 255f, 0.16f));
        static Color TierInk => Col("admission.readCard.tierInk", new Color32(0x26, 0x40, 0x7A, 0xFF));
        static Color AdmitInk => Col("admission.readCard.admitInk", new Color32(0x2C, 0x4C, 0x8E, 0xFF));
        static Color RejectInk => Col("admission.readCard.rejectInk", new Color32(0x2B, 0x27, 0x22, 0xFF));
        static Color AdmitTitleInk => Col("admission.readCard.admitTitleInk", new Color32(0xEE, 0xF1, 0xF6, 0xFF));
        static Color RejectTitleInk => Col("admission.readCard.rejectTitleInk", new Color32(0xED, 0xE6, 0xD6, 0xFF));
        static Color StampEdge => Col("admission.readCard.stampEdge", new Color(1f, 1f, 1f, 0.35f));
        static Color SlipInk => Col("admission.readCard.slipInk", new Color32(0xE9, 0xE0, 0xC6, 0xFF));
        static Color HintInk => Col("admission.readCard.hintInk", new Color32(0xCF, 0xC4, 0xAC, 0xFF));
        static Color DimInk => Col("admission.readCard.dimInk", new Color32(0x08, 0x08, 0x06, 0xFF));

        // Ek 4 · E3 10g (kapi_kabul §4; kfix.js:39–64): tasarıma uyan yerleşim sabitleri admission.readCard.layout.*'ta (kural 7); kod değeri
        // yedek (1.4'teki hâl). Satır adımı korunur: değerin altı + ruleGap + 1 + rowGapAfterRule = 54 px.
        static float NameY => Num("admission.readCard.layout.nameY", 91f);
        static float JobY => Num("admission.readCard.layout.jobY", 139f);
        static float RuleGap => Num("admission.readCard.layout.ruleGap", 6f);
        static float RowGapAfterRule => Num("admission.readCard.layout.rowGapAfterRule", 27f);
        static float FootY => Num("admission.readCard.layout.footY", 582f);
        static float ButtonTitleY => Num("admission.readCard.layout.buttonTitleY", 14f);
        static float ButtonSubY => Num("admission.readCard.layout.buttonSubY", 58f);
        static Vector2 SlipCentre => new Vector2(Num("admission.readCard.layout.slipCentre[0]", 440f), Num("admission.readCard.layout.slipCentre[1]", -13f));
        /// <summary>Satır etiketinin (NEDEN, GETİRİ, BEDEL) satırın üstünden aşağı kayması (px; değer kutusu yerinde kalır).</summary>
        static float LabelDrop => Num("admission.readCard.layout.labelDropPx", 0f);
        // Gölge (kfix: rgba(0,0,0,0,6), bulanıklık 30, y +12): 9 dilim önceden bulanıklaştırılmış sprite (e3u_okuma_golge, Tools/ek4/okuma_golge.py)
        // kartın kutusundan padPx taşar, dyPx aşağı kayar; doku doğrusal karışıma pişirilmiş, Image alfası 1 − (1 − α)^k. Yedek (token yoksa): 1.4'ün
        // sert gölgesi (α 0,45, sola 12 px, 24 px büyük).
        static bool ShadowBaked => Num("admission.readCard.shadow.padPx", -1f) >= 0f;
        static float ShadowPad => Num("admission.readCard.shadow.padPx", 0f);
        static float ShadowDy => Num("admission.readCard.shadow.dyPx", 0f);
        static float ShadowAlpha => Num("admission.readCard.shadow.alpha", 0.45f);
        static float ShadowK => Num("admission.readCard.shadow.linearK", 1f);

        // ------------------------------------------------------------------ yaşam döngüsü

        void Awake()
        {
            Wire();
            if (phase == Phase.Hidden) ApplyHidden();
        }

        void Wire()
        {
            if (wired) return;
            wired = true;
            if (admit?.button != null) admit.button.onClick.AddListener(() => Press(StampChoice.Admit));
            if (reject?.button != null) reject.button.onClick.AddListener(() => Press(StampChoice.Reject));
        }

        void Press(StampChoice choice)
        {
            if (IsOpen) StampClicked?.Invoke(choice);
        }

        void Update() => Advance(Time.unscaledDeltaTime);

        public void OnPointerClick(PointerEventData e)
        {
            if (e != null && e.button == PointerEventData.InputButton.Right && IsOpen) Dismissed?.Invoke();
        }

        // ------------------------------------------------------------------ açma, kapama

        /// <summary>Kartı veriyle açar; <paramref name="animate"/> ise karartma ve kart birlikte belirir (<c>admission.readCard.inS</c>).</summary>
        public void Show(CandidateReadCardData d, bool animate)
        {
            Wire();
            Data = d;
            if (d == null) { Hide(false); return; }
            IsOpen = true;
            impressionT = 0f;
            SetImpression(0f, 1f);
            Layout();
            SetInput(true);
            if (animate && InS > 0f) { if (phase == Phase.Hidden) openT = 0f; phase = Phase.Opening; }
            else { openT = 1f; phase = Phase.Open; }
            ApplyOpen();
        }

        /// <summary>Veriyi yeniler (dil, yer durumu); kart açık değilse yalnız saklar.</summary>
        public void Rebind(CandidateReadCardData d)
        {
            if (d == null) return;
            Data = d;
            if (IsOpen) Layout();
        }

        /// <summary>Kartı kapatır; <paramref name="animate"/> ise <c>admission.readCard.outS</c>'de söner. Tıklar hemen geçer.</summary>
        public void Hide(bool animate)
        {
            IsOpen = false;
            SetInput(false);
            if (phase == Phase.Hidden) { ApplyHidden(); return; }
            if (animate && OutS > 0f && openT > 0f) { phase = Phase.Closing; return; }
            ApplyHidden();
        }

        /// <summary>
        /// KABUL izi kartta (<c>admission.motion.stampPressS</c>'de ölçek 1,25 → 1), <c>admission.readCard.impressionHoldS</c> bekler, sonra
        /// kart söner. Düğmeler hemen etkileşimsiz.
        /// </summary>
        public void PlayImpression(string[] lines, Color colour)
        {
            IsOpen = false;
            SetInput(false);
            if (phase == Phase.Hidden || lines == null || lines.Length == 0 || impression == null) { Hide(true); return; }
            LayoutImpression(lines, colour);
            impressionT = 0f;
            openT = 1f;
            phase = Phase.Impression;
            ApplyOpen();
            SetImpression(1f, ImpressionScaleFrom);
        }

        /// <summary>Animasyonu ilerletir (oyunda <c>Update</c>, edit modda testler sürer).</summary>
        public void Advance(float dt)
        {
            dt = Mathf.Max(0f, dt);
            switch (phase)
            {
                case Phase.Opening:
                    openT = Mathf.Min(1f, openT + dt / Mathf.Max(0.0001f, InS));
                    if (openT >= 1f) phase = Phase.Open;
                    ApplyOpen();
                    break;
                case Phase.Closing:
                    openT = Mathf.Max(0f, openT - dt / Mathf.Max(0.0001f, OutS));
                    if (openT <= 0f) ApplyHidden();
                    else ApplyOpen();
                    break;
                case Phase.Impression:
                    impressionT += dt;
                    float press = PressS;
                    float u = press > 0f ? Mathf.Clamp01(impressionT / press) : 1f;
                    SetImpression(1f, Mathf.Lerp(ImpressionScaleFrom, 1f, u));
                    if (impressionT >= press + HoldS) { phase = Phase.Closing; }
                    break;
            }
        }

        void SetInput(bool on)
        {
            if (group == null) return;
            if (group.blocksRaycasts != on) group.blocksRaycasts = on;
            if (group.interactable != on) group.interactable = on;
        }

        void ApplyOpen()
        {
            float e = CardEasing.Evaluate(CardEase.EaseOut, Mathf.Clamp01(openT));
            if (group != null && group.alpha != e) group.alpha = e;
            if (card == null) return;
            var rest = RestPosition;
            var pos = new Vector2(rest.x, rest.y - OpenRisePx * (1f - e));
            if (card.anchoredPosition != pos) card.anchoredPosition = pos;
            float s = Mathf.Lerp(OpenScaleFrom, 1f, e);
            var scale = new Vector3(s, s, 1f);
            if (card.localScale != scale) card.localScale = scale;
        }

        void ApplyHidden()
        {
            phase = Phase.Hidden;
            openT = 0f;
            if (group != null)
            {
                if (group.alpha != 0f) group.alpha = 0f;
                if (group.blocksRaycasts) group.blocksRaycasts = false;
                if (group.interactable) group.interactable = false;
            }
            SetImpression(0f, 1f);
        }

        void SetImpression(float alpha, float scale)
        {
            if (impressionGroup != null && impressionGroup.alpha != alpha) impressionGroup.alpha = alpha;
            if (impression == null) return;
            var s = new Vector3(scale, scale, 1f);
            if (impression.localScale != s) impression.localScale = s;
        }

        // ------------------------------------------------------------------ yerleşim

        void Layout()
        {
            var d = Data;
            if (d == null) return;
            bool over = false;
            Degraded = false;

            if (dim != null)
            {
                Stretch(dim.rectTransform, new Vector2(0f, DimBottomPx), Vector2.zero);
                var c = DimInk;
                Tint(dim, new Color(c.r, c.g, c.b, 1f - Mathf.Pow(1f - DimAlpha, DimK)));
            }
            if (card != null)
            {
                var size = SizePx;
                var centre = new Vector2(0.5f, 0.5f);
                if (card.anchorMin != centre) card.anchorMin = centre;
                if (card.anchorMax != centre) card.anchorMax = centre;
                if (card.pivot != centre) card.pivot = centre;
                if (card.sizeDelta != size) card.sizeDelta = size;
                var rot = Quaternion.Euler(0f, 0f, -RotDeg);
                if (card.localRotation != rot) card.localRotation = rot;
            }
            float cw = SizePx.x, ch = SizePx.y;

            // ---- kâğıt, çerçeve, künye
            if (shadow != null)
            {
                if (ShadowBaked)
                {
                    float sp = ShadowPad;
                    Place(shadow.rectTransform, -sp, -sp + ShadowDy, cw + 2f * sp, ch + 2f * sp);
                    Tint(shadow, new Color(0f, 0f, 0f, 1f - Mathf.Pow(1f - ShadowAlpha, ShadowK)));
                }
                else { Place(shadow.rectTransform, -12f, 0f, cw + 24f, ch + 24f); Tint(shadow, new Color(0f, 0f, 0f, 0.45f)); }
            }
            if (paper != null) { Place(paper.rectTransform, 0f, 0f, cw, ch); Tint(paper, PaperInk); }
            if (innerFrame != null) { Place(innerFrame.rectTransform, InnerInset, InnerInset, cw - 2 * InnerInset, ch - 2 * InnerInset); Tint(innerFrame, FrameInk); }
            Style(head, "readCardHead", DeskFont.CpBold, 15f, 0.13f, HeadInk, false, TextAlignmentOptions.TopLeft);
            Text(head, head != null ? head.text : null, Pad, HeadY, 400f, HeadH);
            // Ek 4 · E3 10g: vardiya satırının kendi rolü (tasarımda künyeden dar aralıklı: 1 px ↔ 2 px)
            Style(shift, "readCardShift", DeskFont.CpBold, 15f, 0.0667f, HeadInk, false, TextAlignmentOptions.TopRight);
            Text(shift, d.Shift, cw - Pad - 300f, HeadY, 300f, HeadH);
            over |= Width(head) + 12f + Width(shift) > ContentW;
            if (headRule != null) { Place(headRule.rectTransform, Pad, HeadRuleY, ContentW, 2f); Tint(headRule, Ink); }

            // ---- portre (dünya kartıyla aynı kural)
            if (portraitGround != null) { Place(portraitGround.rectTransform, GroundX, GroundY, GroundW, GroundH); Tint(portraitGround, GroundInk); }
            PlacePortrait(d);
            if (portraitCorners != null)
                for (int i = 0; i < portraitCorners.Length; i++)
                {
                    var c = portraitCorners[i];
                    if (c == null) continue;
                    float x = i % 2 == 0 ? GroundX : GroundX + GroundW - CornerPx, y = i < 2 ? GroundY : GroundY + GroundH - CornerPx;
                    Place(c.rectTransform, x, y, CornerPx, CornerPx);
                    Tint(c, Ink);
                }

            // ---- ad, meslek, beden
            Style(nameText, "readCardName", DeskFont.CpBold, 40f, 0f, NameInk, false, TextAlignmentOptions.TopLeft);
            Text(nameText, d.Name, NameX, NameY, NameW, NameH);
            over |= Width(nameText) > NameW;
            Style(professionText, "readCardJob", DeskFont.LfSemiBold, 22f, 0f, SubInk, false, TextAlignmentOptions.TopLeft);
            Text(professionText, d.Profession, JobX, JobY, JobW, JobH);
            over |= Width(professionText) > JobW;
            Style(statsText, "readCardStats", DeskFont.CpBold, 18f, 0f, SubInk, false, TextAlignmentOptions.TopLeft);
            Text(statsText, d.Stats, JobX, StatsY, JobW, StatsH);
            over |= Width(statsText) > JobW;

            // ---- KADEME: üç kutu, etkin olan tikli (renk kademeye göre değişmez)
            Style(tierLabel, "readCardLabel", DeskFont.CpBold, 15f, 0.13f, HeadInk, false, TextAlignmentOptions.TopLeft);
            Text(tierLabel, tierLabel != null ? tierLabel.text : null, Pad, TierLabelY, 300f, 18f);
            over |= LayoutTiers(d);

            // ---- satırlar: önce bütün etkilerle, sığmazsa sondan başlayarak etkiler düşer
            int keep = d.Rows.Count;
            float last = LayoutRows(d, keep);
            while (last > RowsLimit && keep > 0)
            {
                keep--;
                Degraded = true;
                last = LayoutRows(d, keep);
            }
            over |= last > RowsLimit;

            // ---- alt not
            Style(foot, "readCardFoot", DeskFont.LfRegular, 18f, 0f, FootInk, false, TextAlignmentOptions.TopLeft);
            Text(foot, d.Foot, Pad, FootY, ContentW, FootH);
            over |= Width(foot) > ContentW;

            // ---- damga düğmeleri, kapı fişi satırı, bırakma ipucu (kartın dışında, kök yereli)
            over |= LayoutButton(admit, AdmitCentre, AdmitInk, AdmitTitleInk, d.AdmitTitle, d.AdmitSub, d.AdmitEnabled);
            over |= LayoutButton(reject, RejectCentre, RejectInk, RejectTitleInk, d.RejectTitle, d.RejectSub, d.RejectEnabled);
            Style(slipLine, "readCardSlip", DeskFont.CpBold, 18f, 0f, SlipInk, false, TextAlignmentOptions.Center);
            Centred(slipLine, d.SlipLine, SlipCentre, SlipW, SlipH);
            over |= Width(slipLine) > SlipW;
            Style(dismissLine, "readCardHint", DeskFont.LfRegular, 17f, 0f, HintInk, false, TextAlignmentOptions.Center);
            Centred(dismissLine, d.DismissLine, DismissCentre, SlipW, DismissH);
            over |= Width(dismissLine) > SlipW;

            Overflowing = over;
        }

        bool LayoutTiers(CandidateReadCardData d)
        {
            bool over = false;
            if (tiers == null) return false;
            for (int i = 0; i < tiers.Length; i++)
            {
                var b = tiers[i];
                if (b == null || b.root == null) continue;
                Place(b.root, Pad + i * TierStep, TierY, TierW, TierH);
                bool on = i == d.Tier;
                if (b.frame != null) { Place(b.frame.rectTransform, 0f, 0f, TierW, TierH); Tint(b.frame, Ink); }
                if (b.fill != null)
                {
                    b.fill.gameObject.SetActive(on);
                    if (on) { Place(b.fill.rectTransform, TierFillInset, TierFillInset, TierW - 2 * TierFillInset, TierH - 2 * TierFillInset); Tint(b.fill, TierFill); }
                }
                string name = i < d.TierNames.Length ? d.TierNames[i] : null;
                if (on) Style(b.label, "readCardTierOn", DeskFont.LfBold, 20f, 0f, TierInk, false, TextAlignmentOptions.Left);
                else Style(b.label, "readCardTier", DeskFont.LfMedium, 20f, 0f, FootInk, false, TextAlignmentOptions.Center);
                float lw = WidthOf(b.label, name);
                if (on)
                {
                    // Ad tikin sağında; uzun adda (EN UNREGISTERED, büyük harf LF 700 20 px ≈ 160 px) tik küçülüp sola yaslanır, ad yer açar
                    // (alt sınır 30: adın yeri 164 px; tik k ≈ 0,41 ile 8–21 px arasında kalır, adla çakışmaz)
                    float x = Mathf.Clamp(TierW - 8f - lw, 30f, TierLabelX);
                    float k = Mathf.Clamp01((x - 6f) / (TickPoints[2].x + 8f));
                    Text(b.label, name, x, 0f, TierW - x - 6f, TierH);
                    over |= lw > TierW - x - 6f;
                    if (b.tick != null)
                    {
                        b.tick.gameObject.SetActive(true);
                        Place(b.tick.rectTransform, 0f, 0f, TierW, TierH);
                        var pts = new Vector2[TickPoints.Length];
                        for (int p = 0; p < pts.Length; p++)
                            pts[p] = new Vector2(TickPoints[p].x * k, TierH / 2f + (TickPoints[p].y - TierH / 2f) * Mathf.Max(0.7f, k));
                        b.tick.SetPointsTopLeft(pts, Vector2.zero);
                        b.tick.Thickness = TickThickness;
                        if (b.tick.color != TierInk) b.tick.color = TierInk;
                        if (b.tick.raycastTarget) b.tick.raycastTarget = false;
                    }
                }
                else
                {
                    Text(b.label, name, 8f, 0f, TierW - 16f, TierH);
                    over |= lw > TierW - 16f;
                    if (b.tick != null) b.tick.gameObject.SetActive(false);
                }
            }
            return over;
        }

        /// <summary>Satırları yerleştirir; ilk <paramref name="details"/> satır etkisini (ayrıntı) yazar. Son çizginin y'si.</summary>
        float LayoutRows(CandidateReadCardData d, int details)
        {
            float top = RowsTop, lastRule = RowsTop;
            for (int i = 0; i < (rows != null ? rows.Length : 0); i++)
            {
                var r = rows[i];
                if (r == null) continue;
                var data = i < d.Rows.Count ? d.Rows[i] : null;
                bool show = data != null;
                if (r.root != null && r.root.gameObject.activeSelf != show) r.root.gameObject.SetActive(show);
                if (!show) continue;
                if (r.root != null) Place(r.root, 0f, 0f, SizePx.x, SizePx.y);
                Style(r.label, "readCardLabel", DeskFont.CpBold, 15f, 0.13f, HeadInk, false, TextAlignmentOptions.TopLeft);
                Text(r.label, data.Label, Pad, top + LabelDrop, LabelW, 18f);
                Style(r.value, "readCardValue", DeskFont.LfMedium, 20f, 0f, Ink, true, TextAlignmentOptions.TopLeft);
                float vh = HeightOf(r.value, data.Value, ValueW);
                Text(r.value, data.Value, ValueX, top - ValueRise, ValueW, vh);
                float bottom = Mathf.Max(top + 18f, top - ValueRise + vh);
                string detail = i < details ? data.Detail : null;
                Style(r.detail, "readCardHint", DeskFont.LfRegular, 17f, 0f, FootInk, true, TextAlignmentOptions.TopLeft);
                if (!string.IsNullOrEmpty(detail))
                {
                    float dh = HeightOf(r.detail, detail, ValueW);
                    Text(r.detail, detail, ValueX, bottom + DetailGap, ValueW, dh);
                    bottom += DetailGap + dh;
                }
                else Text(r.detail, null, 0f, 0f, 0f, 0f);
                lastRule = bottom + RuleGap;
                if (r.rule != null) { Place(r.rule.rectTransform, Pad, lastRule, ContentW, 1f); Tint(r.rule, RuleInk); }
                top = lastRule + 1f + RowGapAfterRule;
            }
            return lastRule;
        }

        bool LayoutButton(StampButton b, Vector2 centre, Color fill, Color ink, string title, string sub, bool enabled)
        {
            if (b == null) return false;
            var rt = b.button != null ? (RectTransform)b.button.transform : b.group != null ? (RectTransform)b.group.transform : null;
            if (rt != null) PlaceCentred(rt, centre, new Vector2(ButtonW, ButtonH));
            if (b.fill != null) { Place(b.fill.rectTransform, 0f, 0f, ButtonW, ButtonH); Tint(b.fill, fill); }
            if (b.edge != null) { Place(b.edge.rectTransform, ButtonEdgeInset, ButtonEdgeInset, ButtonW - 2 * ButtonEdgeInset, ButtonH - 2 * ButtonEdgeInset); Tint(b.edge, StampEdge); }
            Style(b.title, "readCardStamp", DeskFont.CpBold, 30f, 0.1f, ink, false, TextAlignmentOptions.Center);
            Text(b.title, title, 0f, ButtonTitleY, ButtonW, ButtonTitleH);
            Style(b.sub, "readCardStampSub", DeskFont.LfSemiBold, 17f, 0f, ink, false, TextAlignmentOptions.Center);
            Text(b.sub, sub, 0f, ButtonSubY, ButtonW, ButtonSubH);
            // Soluk KABUL de tıklanır: Core reddeder, ret sesi (yer yokken yollanacak kişi seçilmemiş)
            if (b.group != null)
            {
                float a = enabled ? 1f : DisabledAlpha;
                if (b.group.alpha != a) b.group.alpha = a;
            }
            return Width(b.title) > ButtonW - 2 * ButtonTextPad || Width(b.sub) > ButtonW - 2 * ButtonTextPad;
        }

        void LayoutImpression(string[] lines, Color colour)
        {
            string l1 = lines.Length > 0 ? lines[0] : null, l2 = lines.Length > 1 ? lines[1] : null;
            Style(impressionLine1, null, DeskFont.CpBold, 34f, 0.1f, colour, false, TextAlignmentOptions.Center);
            Style(impressionLine2, null, DeskFont.CpBold, 22f, 0.1f, colour, false, TextAlignmentOptions.Center);
            float w = Mathf.Max(WidthOf(impressionLine1, l1), WidthOf(impressionLine2, l2)) + 2 * ImpressionPadX;
            float h1 = 34f * 1.2f, h2 = string.IsNullOrEmpty(l2) ? 0f : 22f * 1.2f;
            float h = h1 + h2 + 2 * ImpressionPadY;
            var corner = new Vector2(0f, 1f);
            if (impression.anchorMin != corner) impression.anchorMin = corner;
            if (impression.anchorMax != corner) impression.anchorMax = corner;
            impression.pivot = new Vector2(0.5f, 0.5f);
            impression.sizeDelta = new Vector2(w, h);
            impression.anchoredPosition = new Vector2(ImpressionCentre.x, -ImpressionCentre.y);
            impression.localRotation = Quaternion.Euler(0f, 0f, ImpressionTiltDeg);
            if (impressionFrame != null) { Place(impressionFrame.rectTransform, 0f, 0f, w, h); Tint(impressionFrame, colour); }
            Text(impressionLine1, l1, 0f, ImpressionPadY, w, h1);
            Text(impressionLine2, l2, 0f, ImpressionPadY + h1, w, h2);
        }

        void PlacePortrait(CandidateReadCardData d)
        {
            if (portrait == null) return;
            Texture tex = null;
            if (portraits != null)
            {
                tex = portraits.TextureFor(PortraitLibrary.KeyOf(d.PortraitKey));
                if (tex == null) tex = portraits.Placeholder;
            }
            if (portrait.gameObject.activeSelf != (tex != null)) portrait.gameObject.SetActive(tex != null);
            if (tex == null) return;
            if (portrait.texture != tex) portrait.texture = tex;
            var uv = d.PortraitFlip ? new Rect(1, 0, -1, 1) : new Rect(0, 0, 1, 1);
            if (portrait.uvRect != uv) portrait.uvRect = uv;
            Place(portrait.rectTransform, GroundX + PortraitInset, GroundY + PortraitInset, GroundW - 2 * PortraitInset, GroundH - 2 * PortraitInset);
            if (portrait.color != Color.white) portrait.color = Color.white;
            if (portrait.raycastTarget) portrait.raycastTarget = false;
        }

        // ------------------------------------------------------------------ küçük yardımcılar

        /// <summary>Yazı rolünü uygular (tema yoksa yedek font, punto ve aralık); rengi, sarmayı ve hizayı yazar.</summary>
        static void Style(TMP_Text t, string role, DeskFont font, float size, float spacingEm, Color colour, bool wrap, TextAlignmentOptions align)
        {
            if (t == null) return;
            var theme = SiginakTheme.Active;
            if (string.IsNullOrEmpty(role) || theme == null || !theme.ApplyType(t, role))
            {
                var f = DeskTheme.Active != null ? DeskTheme.Active.Font(font) : null;
                if (f != null && t.font != f) t.font = f;
                if (!Mathf.Approximately(t.fontSize, size)) t.fontSize = size;
                float spacing = spacingEm * 100f;
                if (!Mathf.Approximately(t.characterSpacing, spacing)) t.characterSpacing = spacing;
            }
            if (t.enableAutoSizing) t.enableAutoSizing = false;
            var mode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            if (t.textWrappingMode != mode) t.textWrappingMode = mode;
            if (t.overflowMode != TextOverflowModes.Overflow) t.overflowMode = TextOverflowModes.Overflow;
            if (t.alignment != align) t.alignment = align;
            if (t.color != colour) t.color = colour;
            if (t.raycastTarget) t.raycastTarget = false;
            if (t.margin != Vector4.zero) t.margin = Vector4.zero;
        }

        /// <summary>Yazıyı (x, y, w, h) kutusuna koyar (kart yereli, sol üst köken); boş metin gizler.</summary>
        static void Text(TMP_Text t, string text, float x, float y, float w, float h)
        {
            if (t == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (t.gameObject.activeSelf != show) t.gameObject.SetActive(show);
            if (!show) return;
            if (t.text != text) t.text = text;
            Place(t.rectTransform, x, y, w, h);
        }

        static void Centred(TMP_Text t, string text, Vector2 centre, float w, float h)
        {
            if (t == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (t.gameObject.activeSelf != show) t.gameObject.SetActive(show);
            if (!show) return;
            if (t.text != text) t.text = text;
            PlaceCentred(t.rectTransform, centre, new Vector2(w, h));
        }

        static float Width(TMP_Text t) => t == null || !t.gameObject.activeSelf ? 0f : WidthOf(t, t.text);

        static float WidthOf(TMP_Text t, string text) =>
            t == null || string.IsNullOrEmpty(text) ? 0f : t.GetPreferredValues(text, float.PositiveInfinity, float.PositiveInfinity).x;

        static float HeightOf(TMP_Text t, string text, float width) =>
            t == null || string.IsNullOrEmpty(text) ? 0f : t.GetPreferredValues(text, width, float.PositiveInfinity).y;

        /// <summary>Sol üst çapalı dikdörtgen: (x, y) ebeveynin sol üstünden px, y aşağı.</summary>
        static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            if (rt == null) return;
            var corner = new Vector2(0f, 1f);
            if (rt.anchorMin != corner) rt.anchorMin = corner;
            if (rt.anchorMax != corner) rt.anchorMax = corner;
            if (rt.pivot != corner) rt.pivot = corner;
            var size = new Vector2(Mathf.Max(0f, w), Mathf.Max(0f, h));
            if (rt.sizeDelta != size) rt.sizeDelta = size;
            var pos = new Vector2(x, -y);
            if (rt.anchoredPosition != pos) rt.anchoredPosition = pos;
        }

        /// <summary>Merkez çapalı dikdörtgen: <paramref name="centre"/> ebeveynin ortasından px, y yukarı.</summary>
        static void PlaceCentred(RectTransform rt, Vector2 centre, Vector2 size)
        {
            if (rt == null) return;
            var mid = new Vector2(0.5f, 0.5f);
            if (rt.anchorMin != mid) rt.anchorMin = mid;
            if (rt.anchorMax != mid) rt.anchorMax = mid;
            if (rt.pivot != mid) rt.pivot = mid;
            if (rt.sizeDelta != size) rt.sizeDelta = size;
            if (rt.anchoredPosition != centre) rt.anchoredPosition = centre;
        }

        static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
        {
            if (rt == null) return;
            if (rt.anchorMin != Vector2.zero) rt.anchorMin = Vector2.zero;
            if (rt.anchorMax != Vector2.one) rt.anchorMax = Vector2.one;
            if (rt.offsetMin != offsetMin) rt.offsetMin = offsetMin;
            if (rt.offsetMax != offsetMax) rt.offsetMax = offsetMax;
        }

        static void Tint(Graphic g, Color c)
        {
            if (g != null && g.color != c) g.color = c;
        }
    }
}
