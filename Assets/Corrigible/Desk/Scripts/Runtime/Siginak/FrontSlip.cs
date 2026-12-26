using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Yeni cephe onay fişi (K3 notu): 404 px dizin kâğıdı, +1,2° dönük, raptiye sağ üstte. “YENİ CEPHE · ONAY”, bölge,
    /// komşu satırı, bölgenin üç sektörü (baştan kilitli), tek cephe kuralı, “Enter · SEÇİLİ BÖLGEDE CEPHE AÇ” ve
    /// “Esc · Vazgeç”. Yalnız bir aday seçiliyken açılır; kararı bağlayıcı verir.
    /// </summary>
    public sealed class FrontSlip : MonoBehaviour
    {
        [SerializeField] RectTransform paper;
        [SerializeField] CanvasGroup group;
        [SerializeField] TMP_Text head, region, neighbor, occupation, rule, reason;
        [SerializeField] TMP_Text[] sectors = Array.Empty<TMP_Text>();
        [SerializeField] Button action, cancel;
        [SerializeField] Image actionFill;
        [Tooltip("Odanın tek işareti düğmedeyken yanan katman (dinlenirken görünmez).")]
        [SerializeField] CueGlow actionCue;
        [SerializeField] TMP_Text actionLabel, cancelLabel;
        [SerializeField] RectTransform pin;

        float openAt = -1;
        Vector2 rest;

        public event Action ActionClicked, CancelClicked;
        public bool IsOpen => gameObject.activeSelf;
        public CueGlow ActionCue => actionCue;
        public string RegionId { get; private set; }
        public Vector3 PinWorld => pin.position;
        public Vector2 PaperSize => paper.rect.size;

        public void Configure(RectTransform paperRoot, CanvasGroup fade, TMP_Text headText, TMP_Text regionText, TMP_Text neighborText,
            TMP_Text occupationText, TMP_Text ruleText, TMP_Text reasonText, TMP_Text[] sectorLines, Button actionButton, Button cancelButton,
            Image actionBack, TMP_Text actionText, TMP_Text cancelText, RectTransform pinPoint)
        {
            paper = paperRoot; group = fade; head = headText; region = regionText; neighbor = neighborText; occupation = occupationText;
            rule = ruleText; reason = reasonText; sectors = sectorLines; action = actionButton; cancel = cancelButton; actionFill = actionBack;
            actionLabel = actionText; cancelLabel = cancelText; pin = pinPoint;
        }

        void Awake()
        {
            rest = paper.anchoredPosition;
            action.onClick.AddListener(() => ActionClicked?.Invoke());
            cancel.onClick.AddListener(() => CancelClicked?.Invoke());
        }

        public void Show(FrontSlipData d)
        {
            bool reopen = !IsOpen || RegionId != d.RegionId;
            RegionId = d.RegionId;
            var t = SiginakTheme.Active;
            gameObject.SetActive(true);
            ApplySmallTextSizes(t);
            head.text = d.Head;
            region.text = d.Region;
            neighbor.text = d.Neighbor;
            occupation.text = d.Occupation;
            for (int i = 0; i < sectors.Length; i++)
            {
                var s = i < d.Sectors.Count ? d.Sectors[i] : null;
                sectors[i].gameObject.SetActive(s != null);
                if (s != null) sectors[i].text = SectorLine(s, t.ColorOf("ink3"));
            }
            rule.text = d.Rule;
            action.interactable = d.ActionEnabled;
            actionLabel.text = d.Action;
            cancelLabel.text = d.Cancel;
            actionFill.color = t.ColorOf(d.ActionEnabled ? "ui.inkButton" : "ui.disabledFill");
            actionLabel.color = t.ColorOf(d.ActionEnabled ? "ui.inkButtonText" : "ui.disabledText");
            reason.gameObject.SetActive(!d.ActionEnabled && !string.IsNullOrEmpty(d.Reason));
            reason.text = d.Reason ?? "";
            if (reopen) openAt = Time.unscaledTime;
            LayoutRebuilder.ForceRebuildLayoutImmediate(paper);
            Update();
        }

        /// <summary>
        /// Sektör satırının metni: "01  ad  ·  TÜR". Tür ink3 rengiyle (zengin metin); biçim çevrilir, renk etiketi çeviriye girmez.
        /// Ek 4 · E3 4s düzeltmesi (doğrulayıcı bulgusu 1): satır 18 pt'de kâğıda sığmayınca sarar (sahnede sektör satırları
        /// <c>Normal</c> sarmalı; kâğıt ContentSizeFitter'la uzar, tasarımın HTML'i de sarar); tür <c>&lt;nobr&gt;</c> içinde, ikiye
        /// bölünmez ("SUNUCU / YIKIMI" yerine "… · / SUNUCU YIKIMI"). Bekçi <c>Rev6Ek4RoomLayoutTests.Scene_E3Step4sFix_FrontSlipSectorLinesFit</c>.
        /// </summary>
        public static string SectorLine(SlipSector s, Color kindColor) => Corrigible.Core.Loc.F("{0}  {1}  ·  {2}", s.No, s.Name,
            "<nobr><color=#" + ColorUtility.ToHtmlStringRGB(kindColor) + ">" + s.Kind + "</color></nobr>");

        public void Hide()
        {
            RegionId = null;
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Ek 4 · E3 4s (geliştiricinin 3 Aralık 17:25 cevabı 3: haritanın küçük yazıları harita pozunda ≥ 14 px): başlığın ve sektör
        /// satırlarının puntosu <c>map.smallText.frontSlipHeadPx</c> / <c>frontSlipSectorPx</c> (önce 14 / 15; kural ve gerekçe 18).
        /// Sahne aynı değeri taşır; aynı değer yeniden yazılmaz.
        /// </summary>
        void ApplySmallTextSizes(SiginakTheme t)
        {
            float headPx = t.NumberOf("map.smallText.frontSlipHeadPx", 18), sectorPx = t.NumberOf("map.smallText.frontSlipSectorPx", 18);
            if (head != null && !Mathf.Approximately(head.fontSize, headPx)) head.fontSize = headPx;
            foreach (var s in sectors) if (s != null && !Mathf.Approximately(s.fontSize, sectorPx)) s.fontSize = sectorPx;
        }

        void Update()
        {
            if (openAt < 0) return;
            float p = Mathf.Clamp01((Time.unscaledTime - openAt) / Mathf.Max(0.01f, SiginakTheme.Active.NumberOf("motion.slipOpenS", 0.14f)));
            float e = 1 - (1 - p) * (1 - p);
            paper.anchoredPosition = rest + new Vector2(0, 12 * (1 - e));
            group.alpha = e;
            if (p >= 1) openAt = -1;
        }
    }
}
