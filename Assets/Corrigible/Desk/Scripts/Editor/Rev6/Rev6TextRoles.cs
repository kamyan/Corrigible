using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Rev6 okunurluk rolleri (PROMPT §3 › Okunurluk): gövde 18, ikincil 14, kart adı 18, kart değeri 14, Kalam 15 px (1920×1080, okunduğu
    /// pozda). TMP bileşeni token tür anahtarını saklamadığı için rol sırayla çözülür (sıra önemli):
    /// <list type="number">
    /// <item><b>tablo</b>: <see cref="Table"/> (yol parçası → rol + gerekçe); sezgiselin yanıldığı yerler buraya eklenir;</item>
    /// <item><b>bileşen</b>: Rev3 taramasının bileşenden verdiği eşik (kart yüzü alanları, fiş, defter ve aday adları 18; kart değeri 14);</item>
    /// <item><b>font</b>: Kalam (el yazısı; varlık adı “Kalam-” ile başlar, Dyn yedeği dahil) → Kalam 15, gövdeye üstün gelir;</item>
    /// <item><b>sezgisel</b>: Libre Franklin Regular/Medium ya da Courier Prime Regular, satır kırma açık ve (en az 2 satır ya da kutu en az
    /// 2 satır ya da düz metin ≥ 40 karakter) → gövde 18; tek satırlık LF Regular/Medium 14–18 px arası → <b>belirsiz</b> (ayrı listelenir,
    /// ihlal sayımında ikincil eşiğiyle); geri kalan her şey (CP Bold etiketler, plakalar, damgalar, kodlar) → ikincil 14.</item>
    /// </list>
    /// Eşikler <c>tokens_siginak.json › readability.minPx.{body, secondary, cardName, cardValue, kalam}</c>'dan okunur (yoksa yedek).
    /// Saf kısım (<see cref="Classify(Input)"/>) TMP'siz test edilir; <see cref="InputOf"/> TMP'den girdiyi kurar.
    /// </summary>
    public static class Rev6TextRoles
    {
        public enum Role { Body, Secondary, CardName, CardValue, Kalam, Unclear }

        public const float DefaultBody = 18, DefaultSecondary = 14, DefaultCardName = 18, DefaultCardValue = 14, DefaultKalam = 15;

        /// <summary>Rolün eşiği (px): tokendan, yoksa yedek.</summary>
        public static float Minimum(Role role)
        {
            switch (role)
            {
                case Role.Body: return Token("body", DefaultBody);
                case Role.CardName: return Token("cardName", DefaultCardName);
                case Role.CardValue: return Token("cardValue", DefaultCardValue);
                case Role.Kalam: return Token("kalam", DefaultKalam);
                default: return Token("secondary", DefaultSecondary);
            }
        }

        static float Token(string key, float fallback)
        {
            var theme = SiginakTheme.Active;
            return theme != null ? theme.NumberOf("readability.minPx." + key, fallback) : fallback;
        }

        /// <summary>Raporda rolün Türkçe adı.</summary>
        public static string Name(Role role)
        {
            switch (role)
            {
                case Role.Body: return "gövde";
                case Role.CardName: return "kart adı";
                case Role.CardValue: return "kart değeri";
                case Role.Kalam: return "Kalam";
                case Role.Unclear: return "belirsiz";
                default: return "ikincil";
            }
        }

        /// <summary>Rol kaynağı (rapor sütunu).</summary>
        public const string SourceTable = "tablo", SourceComponent = "bileşen", SourceFont = "font", SourceHeuristic = "sezgisel", SourceUnresolved = "nesne yok";

        /// <summary>
        /// Açık eşleme tablosu: yol parçası → rol ve gerekçe. Sezgiselden önce gelir. Belirsiz listesindeki yazılar geliştiricinin
        /// kararıyla buraya eklenir.
        /// </summary>
        public static readonly (string part, Role role, string why)[] Table =
        {
            ("TelexPaper/Body/TXT_Message", Role.Body, "teleks kâğıdının ileti satırı (okunan metin)"),
            ("TelexPaper/Body/TXT_Code", Role.Secondary, "teleks kodu (büyük harf kod)"),
            ("TelexPaper/Body/TXT_Prev", Role.Secondary, "teleksin önceki satırı (ayraç altı, geçmiş)"),
            ("/Stamp/", Role.Secondary, "damga yazısı"),
            ("TXT_Plate", Role.Secondary, "pirinç plaka"),
            ("SiginakHud/Facility plan/", Role.Secondary, "bina planı paftası (Rev6 3.11, K23): oda adı, lejant, şart/donanım notu ve durum plan etiketi; antet sütunu dar (113 px), en çok iki satır, ≥ 14 px"),
        };

        /// <summary>Sınıflandırmanın girdisi (TMP'den ya da tarama satırından).</summary>
        public sealed class Input
        {
            public string Path = "", Text = "";
            /// <summary>Ekrandaki punto (px).</summary>
            public float Px;
            /// <summary>Rev3 taramasının bileşenden verdiği eşik (0: yok; 18: ad; 14: değer ya da genel).</summary>
            public float ComponentMinimum;
            /// <summary>Bileşenin sınıfı (<c>SiginakTextScan.CardField.Class</c>: “ad”, “değer”, “küçük” …); null: bileşen yok.</summary>
            public string ComponentClass;
            /// <summary>Font varlığının adı (“LF-Regular SDF”, “Kalam-Bold Dyn SDF” …); null: bilinmiyor.</summary>
            public string FontName;
            public bool Wrapping;
            public int LineCount;
            /// <summary>Kutunun yüksekliği / satır yüksekliği (≥ 2 ise çok satırlık kutu).</summary>
            public float BoxLines;
            /// <summary>Nesne çözülemedi (tarama satırı yalnız yol ve puntoyla).</summary>
            public bool Unresolved;
        }

        public struct Result
        {
            public Role Role;
            public float Minimum;
            public string Source, Why;
            public bool Unclear => Role == Role.Unclear;
        }

        /// <summary>Rolü çözer (tablo → bileşen → font → sezgisel).</summary>
        public static Result Classify(Input x) => Classify(x, Minimum);

        /// <summary>Eşik işlevi verilen sınıflandırma (testler tokensuz yedeklerle çağırır).</summary>
        public static Result Classify(Input x, Func<Role, float> minimum)
        {
            string path = x.Path ?? "";
            foreach (var (part, role, why) in Table)
                if (path.Contains(part)) return Make(role, SourceTable, why, minimum);

            if (!string.IsNullOrEmpty(x.ComponentClass) || x.ComponentMinimum > 0)
            {
                string cls = (x.ComponentClass ?? "").ToLowerInvariant();
                if (x.ComponentMinimum >= DefaultCardName || cls == "ad") return Make(Role.CardName, SourceComponent, "bileşenin ad alanı", minimum);
                if (cls == "değer" || cls == "deger") return Make(Role.CardValue, SourceComponent, "kart değeri", minimum);
                if (!string.IsNullOrEmpty(x.ComponentClass)) return Make(Role.Secondary, SourceComponent, "bileşenin " + x.ComponentClass + " alanı", minimum);
            }

            if (IsKalam(x.FontName)) return Make(Role.Kalam, SourceFont, "el yazısı (Kalam)", minimum);

            if (x.Unresolved && x.FontName == null)
                return Make(Role.Secondary, SourceUnresolved, "nesne çözülemedi: Rev3 eşiği (gövdeyse canlı ölçüm gerekir)", minimum);

            bool bodyFamily = IsBodyFamily(x.FontName);
            int plain = PlainLength(x.Text);
            if (bodyFamily && x.Wrapping && (x.LineCount >= 2 || x.BoxLines >= 2 || plain >= 40))
                return Make(Role.Body, SourceHeuristic, "gövde ailesi, satır kırma, çok satır ya da uzun metin", minimum);
            if (bodyFamily && IsSansBody(x.FontName) && x.Px >= minimum(Role.Secondary) && x.Px < minimum(Role.Body))
                return Make(Role.Unclear, SourceHeuristic, "tek satır Libre Franklin, 14–18 px: gövde mi ikincil mi tabloya eklenmeli", minimum);
            return Make(Role.Secondary, SourceHeuristic, "etiket, plaka, kod ya da tek satır", minimum);
        }

        static Result Make(Role role, string source, string why, Func<Role, float> minimum) =>
            new Result { Role = role, Minimum = role == Role.Unclear ? minimum(Role.Secondary) : minimum(role), Source = source, Why = why };

        /// <summary>Kalam ya da onun Dyn yedeği.</summary>
        public static bool IsKalam(string font) => font != null && font.StartsWith("Kalam-", StringComparison.OrdinalIgnoreCase);

        /// <summary>Gövde aileleri: Libre Franklin Regular/Medium, Courier Prime Regular (Dyn yedekleri dahil).</summary>
        public static bool IsBodyFamily(string font) =>
            font != null && (font.StartsWith("LF-Regular", StringComparison.OrdinalIgnoreCase) || font.StartsWith("LF-Medium", StringComparison.OrdinalIgnoreCase)
                             || font.StartsWith("CP-Regular", StringComparison.OrdinalIgnoreCase));

        static bool IsSansBody(string font) => font != null && font.StartsWith("LF-", StringComparison.OrdinalIgnoreCase);

        /// <summary>Zengin metin etiketleri ve satır sonu işaretleri düşülmüş uzunluk.</summary>
        public static int PlainLength(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int n = 0;
            bool tag = false;
            foreach (char c in text)
            {
                if (c == '<') { tag = true; continue; }
                if (c == '>') { tag = false; continue; }
                if (!tag && c != '\n' && c != '\r' && c != '⏎') n++;
            }
            return n;
        }

        /// <summary>TMP yazısından girdi (font adı, satır kırma, satır sayısı, kutunun satır yüksekliği cinsinden boyu).</summary>
        public static Input InputOf(TMP_Text t, string path, float px, float componentMinimum = 0, string componentClass = null)
        {
            var x = new Input { Path = path ?? "", Px = px, ComponentMinimum = componentMinimum, ComponentClass = componentClass };
            if (t == null) { x.Unresolved = true; return x; }
            x.Text = t.text ?? "";
            x.FontName = t.font != null ? t.font.name : null;
            x.Wrapping = t.textWrappingMode != TextWrappingModes.NoWrap;
            var info = t.textInfo;
            x.LineCount = info != null ? info.lineCount : 0;
            float lineHeight = t.fontSize * 1.2f;
            var rect = t.rectTransform.rect;
            x.BoxLines = lineHeight > 0 ? rect.height / lineHeight : 0;
            return x;
        }

        /// <summary>Yoldaki tabloyu ve sıra kuralını özetler (rapor üst bilgisi).</summary>
        public static IEnumerable<string> Describe(Func<Role, float> minimum)
        {
            foreach (Role r in Enum.GetValues(typeof(Role)))
                if (r != Role.Unclear) yield return $"{Name(r)} {minimum(r):0.#} px";
        }

        /// <summary>Tablo satırları (rapor).</summary>
        public static IEnumerable<string> TableLines() => Table.Select(t => $"`{t.part}` → {Name(t.role)} ({t.why})");
    }
}
