using System.Globalization;
using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Alt kenar satırı = teleks şeridi (Rev6 Aşama 3; bütün pozlarda kalıcı): 960 × 44 kâğıt şerit, iki uçta üçer delik, son teleks
    /// satırını gösterir: kod (CP 700 #6E665A), tür etiketi (CP 700, etiketin rengi; tokens › colors.telexKind.*), durum ve ileti
    /// (CP 400 #2B2722; durum " · " ile iletiye bağlanır). YZ/tehdit satırında etiketin yerine kırmızı durum yazılır (CP 700; S27: kırmızı
    /// yalnız YZ ve tehdit). Aralıklar tokendan: kodun sonu + <c>space.telexStrip.gapCodePx</c>, etiketin sonu + <c>gapTagPx</c>
    /// (Ek 4 · E2 5, K40; kfix.js:19–26). Yeni satır <c>motion.telexStripInS</c>'te aşağıdan kayar; yazının dinlenme yeri sahnedeki
    /// y'sidir (taban 1050; <see cref="RestTextY"/>). Art arda gelen satırlar en az <c>motion.telexStripMinHoldS</c> kalır. Şerit oda
    /// ışığıyla kararır (<see cref="RoomLight"/>: açılış ve menüye dönüş karartması, Aşama 7'de ışık sönmesi); modal karartmalar şeride
    /// değmez.
    /// </summary>
    public sealed class TelexStrip : MonoBehaviour
    {
        [SerializeField] RectTransform strip;
        [SerializeField] TMP_Text text;
        [Tooltip("Kâğıdın üstünde siyah örtü: alfası 1 − RoomLight (oda karanlıkken şerit de aynı oranda kararır).")]
        [SerializeField] Image shade;

        /// <summary>Oda ışığı 0–1 (OpeningSequence yazar; 1 tam ışık).</summary>
        public static float RoomLight = 1;

        TelexLine shown, pending;
        bool hasShown, hasPending, boldMessage;
        float since = -10, restY, restTextY;

        /// <summary>Şeritte gösterilen son satır (yoksa default).</summary>
        public TelexLine Shown => shown;
        public bool HasLine => hasShown;
        /// <summary>Eski adı korunur: şerit artık hep görünür.</summary>
        public bool Showing => hasShown;
        /// <summary>Şeridin kâğıdı (testler: bütün pozlarda etkin).</summary>
        public RectTransform StripRect => strip;
        public TMP_Text Text => text;
        public Image Shade => shade;
        /// <summary>Durum ve ileti kalın mı (Ek 4 · E4 3e: K9 pozunda CP 700; <see cref="SetBold"/>).</summary>
        public bool BoldMessage => boldMessage;
        /// <summary>Yazının dinlenme y'si: sahnede kayıtlı anchoredPosition.y (Ek 4 · E2 5: Middle hizada taban şeridin üstünden 29 px).
        /// Kayma bu yerin altından başlar ve burada biter.</summary>
        public float RestTextY => restTextY;

        public void Configure(RectTransform stripRoot, TMP_Text label) { strip = stripRoot; text = label; KeepTextRest(); }

        public void ConfigureShade(Image image) => shade = image;

        void Awake()
        {
            if (strip != null) restY = strip.anchoredPosition.y;
            KeepTextRest();
            if (text != null && !hasShown) text.text = string.Empty;
        }

        void KeepTextRest()
        {
            if (text != null) restTextY = text.rectTransform.anchoredPosition.y;
        }

        /// <summary>Yeni satır: kısa kaymayla gösterilir; önceki satır en az MinHoldS kaldıysa hemen, değilse sırası gelince.</summary>
        public void Show(TelexLine line)
        {
            if (hasShown && Time.unscaledTime - since < MinHold) { pending = line; hasPending = true; return; }
            Fill(line, true);
        }

        /// <summary>Kayıttan devam: son satır animasyonsuz.</summary>
        public void Restore(TelexLine line)
        {
            hasPending = false;
            Fill(line, false);
        }

        /// <summary>Yeni oyun: şerit boş kalır (kâğıt yine görünür).</summary>
        public void Clear()
        {
            hasShown = hasPending = false;
            shown = default;
            if (text != null) text.text = string.Empty;
        }

        /// <summary>Bekleyen satırı hemen, animasyonsuz gösterir (kare çekimi: son satır kayarken görüntüye düşmesin).</summary>
        public void Settle()
        {
            if (hasPending) { hasPending = false; Fill(pending, false); }
            else if (hasShown) since = Time.unscaledTime - 10;
        }

        /// <summary>
        /// Durum · ileti kalın mı (Ek 4 · E4 3e; PROMPT satır 830 "K9'da ileti CP 700"): <c>SiginakPosePost</c> K9 pozunda açar, öbür
        /// pozlarda kapatır. Gösterilen satır varsa animasyonsuz yeniden yazılır (bayrak tek başına ekrandaki satırı yenilemez).
        /// </summary>
        public void SetBold(bool bold)
        {
            if (boldMessage == bold) return;
            boldMessage = bold;
            if (!hasShown) return;
            // Kayma sürüyorsa kesilmez: yalnız metin yenilenir
            float keep = since;
            Fill(shown, false);
            since = keep;
        }

        /// <summary>Eski çağrı (kuyruk kalktı): satırı gösterir.</summary>
        public void Enqueue(TelexLine line) => Show(line);

        static float MinHold => SiginakTheme.Active != null ? SiginakTheme.Active.NumberOf("motion.telexStripMinHoldS", 1.2f) : 1.2f;
        static float InS => SiginakTheme.Active != null ? SiginakTheme.Active.NumberOf("motion.telexStripInS", 0.15f) : 0.15f;

        void Update()
        {
            if (strip != null && !strip.gameObject.activeSelf) strip.gameObject.SetActive(true);
            if (hasPending && Time.unscaledTime - since >= MinHold) { hasPending = false; Fill(pending, true); }
            if (strip != null)
            {
                float age = Time.unscaledTime - since, inS = Mathf.Max(0.01f, InS);
                float k = age >= inS ? 1 : 1 - Mathf.Pow(1 - age / inS, 3);
                // Yeni satır kâğıt ilerler gibi: yazı dinlenme yerinin altından yükselir (şerit yerinde kalır)
                if (text != null)
                {
                    var p = text.rectTransform.anchoredPosition;
                    float y = restTextY - strip.rect.height * 0.5f * (1 - k);
                    if (!Mathf.Approximately(p.y, y)) text.rectTransform.anchoredPosition = new Vector2(p.x, y);
                }
                strip.anchoredPosition = new Vector2(strip.anchoredPosition.x, restY);
            }
            if (shade != null)
            {
                float a = 1 - Mathf.Clamp01(RoomLight);
                var c = shade.color;
                if (!Mathf.Approximately(c.a, a)) { c.a = a; shade.color = c; }
                bool on = a > 0.001f;
                if (shade.enabled != on) shade.enabled = on;
            }
        }

        void Fill(TelexLine l, bool animate)
        {
            shown = l;
            hasShown = true;
            since = animate ? Time.unscaledTime : Time.unscaledTime - 10;
            if (text == null) return;
            text.text = Format(l, boldMessage);
        }

        /// <summary>
        /// Şeridin zengin metni: kod (kalın), etiket (kalın; YZ'de yerine kırmızı kalın durum), durum · ileti (ince). Kalınlık
        /// <c>&lt;b&gt;</c> ile: CP-Regular SDF'in ağırlık tablosunda 700 → CP-Bold SDF (sahte kalın değil).
        /// </summary>
        public static string Format(TelexLine l) => Format(l, false);

        /// <summary>
        /// <paramref name="boldMessage"/> iken (K9 pozu, Ek 4 · E4 3e) durum · ileti <c>&lt;b&gt;</c> içinde (CP 700) ve
        /// <c>&lt;font="CP-Regular SDF"&gt;</c> sarmalı yok; kod ve etiket aynı. Değilken <see cref="Format(TelexLine)"/>'in biçimi.
        /// </summary>
        public static string Format(TelexLine l, bool boldMessage)
        {
            var t = SiginakTheme.Active;
            // ColorOf Sığınak temasında yoksa Sade temasına düşer (status.threat orada); ikisinde de yoksa eflatun → yedek
            string Hex(string key, string fallback)
            {
                if (t == null) return fallback;
                var c = t.ColorOf(key);
                return c == Color.magenta ? fallback : ColorUtility.ToHtmlStringRGB(c);
            }
            string code = Hex("telexStripInk.code", "6E665A"), ink = Hex("telexStripInk.message", "2B2722");
            string gapCode = Space("space.telexStrip.gapCodePx", 22), gapTag = Space("space.telexStrip.gapTagPx", 16);
            var sb = new System.Text.StringBuilder();
            sb.Append("<color=#").Append(code).Append("><b>").Append(l.code).Append("</b></color>").Append(gapCode);
            string status = l.status ?? string.Empty;
            if (l.ai)
            {
                // YZ ve tehdit: etiketin yerinde kırmızı kalın durum (S-ifsa, S5-final, S27)
                sb.Append("<color=#").Append(Hex("status.threat", "9A1E14")).Append("><b>").Append(status).Append("</b></color>").Append(gapTag);
                status = null;
            }
            else if (l.tag != TelexTag.None)
            {
                string word = TagWord(l.tag);
                sb.Append("<color=#").Append(Hex("telexKind." + TagKey(l.tag), ink)).Append("><b>").Append(word).Append("</b></color>").Append(gapTag);
                // Durum etiketle aynıysa tekrar yazılmaz (KAPI, OLAY, KARAR)
                if (string.Equals(status, word, System.StringComparison.Ordinal)) status = null;
            }
            // Durum ileti stilinde (CP 400; kfix: kod ve etiketten sonrası ince), " · " ile iletiye bağlanır
            sb.Append("<color=#").Append(ink).Append('>');
            if (boldMessage) sb.Append("<b>");
            if (!string.IsNullOrEmpty(status))
            {
                sb.Append(status);
                if (!string.IsNullOrEmpty(l.message)) sb.Append(" · ");
            }
            if (boldMessage) sb.Append(l.message ?? string.Empty).Append("</b></color>");
            else sb.Append("<font=\"CP-Regular SDF\">").Append(l.message ?? string.Empty).Append("</font></color>");
            return sb.ToString();
        }

        /// <summary>Tokendaki aralık (1920 × 1080 tuval px'i) TMP boşluk etiketi olarak; sayı kültürden bağımsız yazılır.</summary>
        static string Space(string key, float fallback)
        {
            float px = SiginakTheme.Active != null ? SiginakTheme.Active.NumberOf(key, fallback) : fallback;
            return "<space=" + px.ToString("0.###", CultureInfo.InvariantCulture) + "px>";
        }

        public static string TagKey(TelexTag tag)
        {
            switch (tag)
            {
                case TelexTag.Devir: return "devir";
                case TelexTag.Belge: return "belge";
                case TelexTag.Karar: return "karar";
                case TelexTag.Kapi: return "kapi";
                case TelexTag.Olay: return "olay";
                case TelexTag.Rapor: return "rapor";
                case TelexTag.Harekat: return "harekat";
                default: return null;
            }
        }

        public static string TagWord(TelexTag tag)
        {
            switch (tag)
            {
                case TelexTag.Devir: return Loc.T("DEVİR");
                case TelexTag.Belge: return Loc.T("BELGE");
                case TelexTag.Karar: return Loc.T("KARAR");
                case TelexTag.Kapi: return Loc.T("KAPI");
                case TelexTag.Olay: return Loc.T("OLAY");
                case TelexTag.Rapor: return Loc.T("RAPOR");
                case TelexTag.Harekat: return Loc.T("HAREKÂT");
                default: return string.Empty;
            }
        }
    }
}
