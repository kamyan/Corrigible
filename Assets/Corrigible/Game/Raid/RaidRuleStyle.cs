using System.Collections.Generic;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Rev6 şart (baskın yeri kuralı) stili (Docs/UI_Rev6 › PROMPT.md §7 Aşama 1 ve Aşama 5 “Şart işaretleri”, C-sart): kuralın renk
    /// ailesi (<c>rules.family.&lt;aile&gt;.*</c>), desen ve glif adı (<c>rules.&lt;kural&gt;.*</c>) ve hâllerin ölçüleri
    /// (<c>rules.state.*</c>). Game assembly'si temayı (Corrigible.Desk) göremez: köprü (<c>Corrigible.Desk.Bridge.RaidRuleStyles</c>)
    /// RaidTheme'den kurar ve tahtaya <see cref="IRaidRuleStyles"/> olarak verir. Aşama 1'de tahta yalnız renkleri okur; desen, glif ve
    /// hâl ölçüleri Aşama 5'in çizimi için taşınır. Oyun metni (etiket, kart adı) burada yok: metinler Core'dan Loc ile gelir.
    /// </summary>
    public sealed class RaidRuleStyle
    {
        /// <summary>Bir hâlin ölçüleri (<c>rules.state.&lt;hâl&gt;</c>): kalıcı, gelecek, olay ve ek türler.</summary>
        public sealed class StateStyle
        {
            /// <summary>Çerçeve: single (tek), dash (kesik), double (çift), thick (kalın koyu kenar).</summary>
            public string Frame = "single";
            /// <summary>Dolgunun saydamlığı (aile dolgu rengiyle).</summary>
            public float Fill;
            /// <summary>Çerçeve kalınlığı ve çift çerçevenin iç boşluğu (kare = 1).</summary>
            public float FrameUnits, InnerInsetUnits;
            /// <summary>Kesik çerçevenin çizgi ve boşluk uzunluğu (kare = 1); kesik değilse 0.</summary>
            public float DashOn, DashOff;
            /// <summary>Tarama: kalıcı hâlde ince taramanın saydamlığı (HatchAlpha), olayda desen adı (Hatch = "cross").</summary>
            public float HatchAlpha;
            public string Hatch;
            /// <summary>Tahta çipinin biçimi: solid (dolu) ya da dash (kesik çerçeve); boşsa düz çerçeveli.</summary>
            public string Chip;
            /// <summary>Hâl titrer mi (solid: titremez).</summary>
            public bool Flicker = true;
            /// <summary>Çerçevenin renk rolü: ink (çizgi) ya da mark (işaret rengi; önizleme). Renk: <see cref="LineAt"/>.</summary>
            public string Line = "ink";
            /// <summary>Yürüyen yolun okları (belt; durmuş yol beltStop aynı biçimi kendi rengiyle) ve yan şeritleri (yalnız belt); öteki hâllerde null.</summary>
            public ChevronStyle Chevron;
            public StripeStyle Stripe;
        }

        /// <summary>Yürüyen yolun köşeli oku (<c>rules.state.belt.chevron</c>; kare = 1): At okun ortaları (akış yönünde), kontur ink.</summary>
        public sealed class ChevronStyle
        {
            public float[] At = new float[0];
            public float HalfWidth, HalfHeight, Thickness, Outline, Alpha;
            /// <summary>Okun kendi rengi (durmuş yol: rules.state.beltStop.arrow, alfasıyla); null: ailenin dolgusu, Alpha ile.</summary>
            public Color? Tint;
        }

        /// <summary>Yürüyen yolun iki yan şeridi (<c>rules.state.belt.stripe</c>; kare = 1), renkleri işaret rengi: Inset kenardan, End uçlardan pay.</summary>
        public sealed class StripeStyle { public float Alpha, Inset, End, Height; }

        /// <summary>
        /// Şart işareti dokusunun tuval ölçüleri (<c>rules.marks.texture</c>, Ek5-G4a; <c>aboard8.js</c> ruleTex / rulePat / ruleIcon):
        /// px'ler karenin <see cref="PxPerUnit"/> px'lik tuvalinde, OfTile karenin, OfIcon simge boyunun payı. Bütün kurallar için ortak
        /// (renkler stilin ailesinden). <see cref="RaidRuleMarkTexture"/> okur.
        /// </summary>
        public sealed class MarkTextureStyle
        {
            /// <summary>Karenin piksel sayısı (rules.marks.texturePxPerUnit) ve kenar piksellerinde eksen başına örnek (supersample). Kodda
            /// varsayılan yok: değerleri yalnız <c>RaidRuleStyles</c> tokendan yazar.</summary>
            public int PxPerUnit, Supersample;
            /// <summary>Çerçevenin kalınlığı hâle göre (lineWidthPx); listede olmayan hâlde DefaultLineWidthPx.</summary>
            public Dictionary<string, float> LineWidthPx = new Dictionary<string, float>();
            public float DefaultLineWidthPx;
            /// <summary>Çerçevenin kenar payı; çift çerçeveli hâlin iç çerçevesinin ek payı ve kalınlığı.</summary>
            public float InsetPx, InnerInsetPx, InnerWidthPx;
            /// <summary>Taramanın aralığı ve kırpma payı; hâle göre kalınlık ve alfa (hatch.&lt;hâl&gt;; alfa yoksa rules.state.&lt;hâl&gt;.hatch).</summary>
            public float HatchSpacingPx, HatchClipPx;
            public Dictionary<string, float> HatchWidthPx = new Dictionary<string, float>(), HatchAlpha = new Dictionary<string, float>();
            /// <summary>Simgenin boyu (kare payı) ve çizgisi (simge payı); arkasındaki yuvarlak (yarıçap, renk alfasıyla, opaklık).</summary>
            public float IconSizeOfTile, IconStrokeOfIcon, DiscRadiusOfTile, DiscOpacity;
            public Color DiscColor;
            /// <summary>Harf simgesi: punto (simge payı), dikey kayma (simge payı), tuvalin 'middle' taban çizgisinin em payı.</summary>
            public float LetterSizeOfIcon, LetterDyOfIcon, LetterMiddleEm;
            /// <summary>Desenler (rulePat): kenar payı, alfa (gelecek hâlde NextAlpha), çizgi kalınlığı (kare payı).</summary>
            public float PatternMarginOfTile, PatternAlpha, PatternNextAlpha, PatternLineOfTile;
            /// <summary>wave2: satırlar (kare payı), genlik (kare payı), karede tam dalga sayısı, nokta aralığı (px); lines3: satırlar.</summary>
            public float[] WaveRows = new float[0], LineRows = new float[0];
            public float WaveAmplitudeOfTile, WaveCyclesPerTile, WaveStepPx;
            /// <summary>dots: aralık ve yarıçap (kare payı).</summary>
            public float DotSpacingOfTile, DotRadiusOfTile;

            /// <summary>Hâlin çerçeve kalınlığı (px).</summary>
            public float LineWidth(string state) => state != null && LineWidthPx.TryGetValue(state, out var w) ? w : DefaultLineWidthPx;
        }

        /// <summary>
        /// Ek5-G6 · ekran katmanındaki kural okunun ölçüleri (1080p px; <see cref="RaidIntentLayer"/> çizer): itme / kayma oku
        /// (<c>rules.arrow</c>, sa8.js rArrow), kavis (<c>rules.arc</c>, sa8.js arc) ve robot kolun dönüş yayı (<c>rules.turn</c>, astates8.js A12).
        /// Beyaz altlık (Under, alfasıyla), şerit renginde çizgi (kesikse DashOn / DashOff), iki katlı uç: x beyaz, y şerit rengi.
        /// </summary>
        public sealed class PathStyle
        {
            /// <summary>Uçların zeminden yüksekliği (birim).</summary>
            public float Height;
            /// <summary>Düz okun baştan ve sondan kısalması (px; kavis ve yay kısalmaz).</summary>
            public float TrimStart, TrimEnd;
            public float UnderPixels, LinePixels;
            /// <summary>Altlığın rengi, tasarımın alfasıyla (k = 1: Ek5-G1'in ölçüsü, beyaz altlıkta üs gerekmez).</summary>
            public Color Under = Color.white;
            /// <summary>Çizginin kesiği (px); kesik değilse 0.</summary>
            public float DashOn, DashOff;
            /// <summary>Ucun boyu ve çizginin sonundan ileri kayması (px): x beyaz, y şerit rengi.</summary>
            public Vector2 HeadPixels, HeadLead;
            /// <summary>Kavisin kontrol noktası yukarıdaki uçtan bu kadar yukarıda (px) ve parça sayısı (kavis ve yay).</summary>
            public float CurvePixels;
            public int Segments;
            /// <summary>Yay: yarıçap (birim) ve iki uçtan bırakılan açı (radyan).</summary>
            public float Radius, Inset;
            /// <summary>Uç yönü son noktadan bu kadar geride ölçülür (sa8.js: kavis ve yay pts[n − 3]).</summary>
            public int HeadBack = 1;
        }

        /// <summary>
        /// Ek5-G6 · Yalpa'nın kenar okları (<c>rules.edgeArrow</c>; astates8.js A11 post): tahtanın yokuş aşağı kenarının dışında, her satırda
        /// bir köşeli ok. Offset kenardan uzaklık, Length okun ekrandaki yönünü veren ikinci noktanın uzaklığı (birim); köşeli okun yarı eni,
        /// yarı boyu ve kalınlığı, beyaz konturu (px); gelecek turun (tilt_next) okları soluk.
        /// </summary>
        public sealed class EdgeArrowStyle
        {
            public float Offset, Length, Height;
            public float HalfWidth, HalfHeight, Thickness, OutlinePixels;
            public Color Outline = Color.white;
        }

        /// <summary>Ek5-G7 (Ek5-S152 (a)): kural hasarı kutusunun durduğu zeminin sınıfı (parıltının üssü ve dokusu): açık plaka, orta (L* ≈ 50–70:
        /// duvar, nesne, birim, döküm ve su), çok koyu (L* &lt; 30: tahtanın dışı, kanal).</summary>
        public enum DamageGround { Light, Mid, Dark }

        /// <summary>
        /// Ek5-G6 · kural hasarı kutusu (<c>rules.damage</c>; sa8.js rdmg): en = yazı + Pad, boy Height; kenar EdgePixels (yolu EdgeInset
        /// içeride), yazı FontPixels, tabanı ortadan Baseline aşağıda, kutunun ortası bağlantı noktasından Lift yukarıda; parıltının
        /// bulanıklığı GlowBlur. Parıltının doğrusal karışım üssü kutunun durduğu zemine göre (açık plaka, orta, çok koyu; Ek5-G7). Bağlantı: birimin karesi
        /// AnchorHeight yüksekliğinde, Offset kadar kayık (tasarımın d'si, y aşağı; x sağ yanın değeri, solda terslenir); patlamada
        /// (TopRules) birimin tepesinden TopOffset; kaymanın çarptığı engelin üstünde HitHeight ve HitOffset, altında HitBelowOffset. Hangisi
        /// ve hangi yan: <see cref="RaidRulePlacement"/> (Ek5-I4a).
        /// </summary>
        public sealed class DamageStyle
        {
            public float Height, Pad, EdgePixels, EdgeInset, FontPixels, Baseline, Lift, GlowBlur;
            public float GlowLinearKLight = 1, GlowLinearKMid = 1, GlowLinearKDark = 1;
            /// <summary>Zeminin sınıfına göre parıltının üssü (rules.damage.glowLinearK.light / mid / dark).</summary>
            public float GlowLinearK(DamageGround ground) => ground == DamageGround.Light ? GlowLinearKLight : ground == DamageGround.Mid ? GlowLinearKMid : GlowLinearKDark;
            /// <summary>Ek5-G7 düzeltmesi: ana dolgusu L* &lt; 30 olan nesne türleri (Core'un <c>Obj.K</c>'si; rules.damage.darkObjects, Rev9 kapısının
            /// ölçüsü): karesindeki kutu çok koyu zeminde. Token yoksa boş.</summary>
            public string[] DarkObjects = System.Array.Empty<string>();
            public float AnchorHeight, HitHeight;
            public Vector2 Offset, TopOffset, HitOffset, HitBelowOffset;
            /// <summary>Ek5-I4a: kutusu künye sırasında duran kurallar (kural anahtarı; rules.damage.topRules). Yoksa boş: hepsi gövde sırasında.</summary>
            public string[] TopRules = System.Array.Empty<string>();
        }

        /// <summary>Ek5-G6 · kural etiketi (<c>rules.label</c>; sa8.js label kind 'rule'): kenarın kalınlığı ve yolu, gölgenin alfası. Boy, köşe,
        /// yazı ve simge payı çelik etiketin (labels.ek5.tag ve place) ölçüleri.</summary>
        public sealed class LabelStyle
        {
            public float EdgePixels, EdgeInset, ShadowAlpha;
            /// <summary>Ek5-G6 düzeltmesi: kutunun ortasının çapadan kayması (px, tasarımın d'si: x sağa, y aşağı; rules.label.offsetPx, yoksa 0).</summary>
            public Vector2 Offset;
            /// <summary>Ek5-I4b · DÜŞER'in yeri (rules.label.fall); yapraklarından biri yoksa null: yazı düşenin hayaletinin karesinde kalır.</summary>
            public FallStyle Fall;
        }

        /// <summary>Ek5-I4b · DÜŞER'in ölçüleri (<c>rules.label.fall</c>; tasarımın A10'u): çapanın kenar karesinden uzaklığı ve yüksekliği (kare),
        /// kutunun ortasının çapadan kayması (px, y aşağı; güneye düşüşün değeri, öteki yönlerde <see cref="RaidRulePlacement.Fall"/> tersler).</summary>
        public sealed class FallStyle
        {
            public float Out, Height;
            public Vector2 Offset;
        }

        /// <summary>Ek5-G6 · ekran katmanının ölçüleri (ortak; bütün kurallar). Biri yoksa o çizim 3B'de kalır (eski yol).</summary>
        public PathStyle Arrow, Arc, Turn;
        public EdgeArrowStyle EdgeArrow;
        public DamageStyle Damage;
        public LabelStyle Label;

        /// <summary>Kural anahtarı (rules.&lt;kural&gt;; vinc, kabin … bulut) ve okunan aile (move, heat, env).</summary>
        public string Key, Family;
        /// <summary>Desen ve tur şeridi glifinin adı (Aşama 5; glifi olmayan kuralda boş).</summary>
        public string Pattern, Glyph;
        /// <summary>Gelecek hâlin kurala özgü görünümü (kaynak: "faded"); yoksa boş.</summary>
        public string Next;
        /// <summary>Aile renkleri: ink (çizgi, çerçeve, desen), mark (şerit), fill (dolgu); tahta çipleri; şart kartı ve tur şeridi.</summary>
        public Color Ink, Mark, Fill, Chip, ChipBg, ChipStroke, ChipText, Ui, UiMark, UiBg;
        /// <summary>Kural hasarının ("−1") yazısı (rules.family.*.text) ve kutusunun parıltısı (rules.family.*.sh; alfa tasarım tuvalinin,
        /// sRGB'de karışır). Zemini <see cref="ChipBg"/>, çerçevesi <see cref="ChipStroke"/>; ölçüleri rules.damage.</summary>
        public Color DamageText, Glow;
        /// <summary>Kuralın olay hâli titrer mi (döküm: hep açık, titremez).</summary>
        public bool Flicker = true;
        /// <summary>Ek5-G7: kural her turun sonunda işler (rules.&lt;kural&gt;.everyTurn; Robot kol): tur şeridinin her turunda çubuk.</summary>
        public bool EveryTurn;
        /// <summary>Olay hâlinin titremesi şerit mürekkebiyle mi (rules.state.event.flicker = "ink"; öneri, VİNÇ 1); false: kırmızı ("red").</summary>
        public bool EventFlickerInk = true;
        /// <summary>Fırtınanın süzülme alt stili (rules.firtina.float: aile, yol, varış, çarpma işareti); öteki kurallarda null.</summary>
        public RaidRuleStyle Float;
        public string FloatPath, FloatLand, FloatHit;
        /// <summary>Hâllerin ölçüleri (ortak; adla: perm, next, event, land, flat, thin, solid, preview, belt, beltStop, edge).</summary>
        public Dictionary<string, StateStyle> States = new Dictionary<string, StateStyle>();
        /// <summary>Şart işareti dokusunun ölçüleri (ortak; rules.marks.texture). Gerekli yapraklardan biri bile yoksa null (kodda yedek değer
        /// yok): doku üretilmez, tahta vektör çizime düşer.</summary>
        public MarkTextureStyle MarkTexture;

        /// <summary>Hâlin ölçüleri; hâlsiz türde (null: nesnesi anlatır) boş ölçü (dolgusuz), bilinmeyen hâlde kalıcı, o da yoksa boş.</summary>
        public StateStyle State(string state) =>
            state == null ? new StateStyle() : States.TryGetValue(state, out var s) ? s : States.TryGetValue("perm", out var p) ? p : new StateStyle();

        /// <summary>Hâlin dolgusu: aile dolgu rengi, hâlin saydamlığıyla.</summary>
        public Color FillAt(string state) => new Color(Fill.r, Fill.g, Fill.b, State(state).Fill);

        /// <summary>Hâlin çerçeve rengi: çizgi (ink); önizlemede işaret rengi (mark).</summary>
        public Color LineAt(string state) => State(state).Line == "mark" ? Mark : Ink;

        /// <summary>Hâlin okunun rengi, alfasıyla: kendi rengi (durmuş yol) ya da ailenin dolgusu; oku olmayan hâlde saydam.</summary>
        public Color ChevronAt(string state) => State(state).Chevron is not { } c ? Color.clear : c.Tint ?? new Color(Fill.r, Fill.g, Fill.b, c.Alpha);

        /// <summary>Olay hâlinin titreyen çerçevesinin rengi: öneri açıkken şerit mürekkebi, kapalıyken <paramref name="threat"/> (kırmızı).</summary>
        public Color EventPulse(Color threat) => EventFlickerInk ? Ink : threat;

        // ------------------------------------------------------------------ eşlemeler (Core kimlikleri → rules.*)
        /// <summary>On üç kuralın anahtarı (rules.&lt;kural&gt;).</summary>
        public static readonly string[] RuleKeys =
            { "vinc", "kabin", "bant", "yalpa", "katar", "yangin", "dokum", "varil", "kaynak", "firtina", "su", "soguk", "bulut" };

        /// <summary>
        /// Core olay kimliğinin kuralı (<see cref="Corrigible.Core.Baskin.RegionEvents"/>). Eşleme Core kimliğiyle: örnek tahtanın eski
        /// olayları (raf, gaz, tavan, asansor, kriyo, turnike, kaynak, faz, suzgec, tup, yag) kural değildir, null döner. Eski "kaynak"
        /// (kaynak robotu, örnek tahta) ile rules.kaynak (robot kol, "robotkol") yalnız adda çakışır.
        /// </summary>
        public static string RuleKeyForEvent(string eventId) => eventId switch
        {
            "istif" => "vinc",
            "kabin" => "kabin",
            "yuruyenyol" => "bant",
            "yalpa" => "yalpa",
            "katar" => "katar",
            "kereste" => "yangin",
            "oluk" => "dokum",
            "varil" => "varil",
            "robotkol" => "kaynak",
            "yorunge" => "firtina",
            "bolme" => "su",
            "koridor" => "soguk",
            "bulut" => "bulut",
            _ => null,
        };

        /// <summary>
        /// Tahta işaretinin (kare işareti, kenar ya da hat türü) kuralı. Kırağı'nın buzu ("frost") imzanındır, kural işareti değil:
        /// BOREALIS'te soğuk koridorla aynı odada olsa da kendi rengini korur (null). Örnek tahtanın türleri de null.
        /// </summary>
        public static string RuleKeyForKind(string kind) => kind switch
        {
            "container" or "crane_spot" or "crane_land" or "crane_wait" or "shove" => "vinc",
            "stop" or "stop_cab" or "ghost" => "kabin",
            "belt_n" or "belt_e" or "belt_s" or "belt_w" => "bant",
            "tilt" or "tilt_next" or "slide" => "yalpa",
            "brink" => "katar",
            "lumber" or "lumber_lit" => "yangin",
            "melt" => "dokum",
            "barrel_hot" or "barrel_blast" => "varil",
            "weld" or "weld_next" => "kaynak",
            "shelter" => "firtina",
            "flood" => "su",
            "cold" => "soguk",
            "cloud" or "cloud_next" or "nozzle" => "bulut",
            _ => null,
        };

        /// <summary>
        /// İşaret türünün hâli (rules.state.*; PROMPT_rev6_ek5.md §7.3 tür tablosu): event (olay karesi: iniş, kalkan kabin, yanan yığın …),
        /// next (olaydan bir tur önce), land (iniş yeri, siper), preview (kabinin varış durağı), flat (su, soğuk, bulut alanı), thin (kereste
        /// yığını), solid (döküm), belt (yürüyen yol), edge (açık kenar; kareye değil zemine çizilir). Nesnesi anlattığı için işareti olmayan
        /// türde (vinçteki konteyner, CO₂ memesi) ve kural türü olmayanda null: kural olup olmadığını <see cref="RuleKeyForKind"/> söyler.
        /// Core'un türünden çıkmayan iki işaret: itilenin varacağı kare (preview, "shove" hattının ucu) ve çapa robotunun karesi (perm, birimin türü).
        /// </summary>
        public static string StateForKind(string kind) => kind switch
        {
            "crane_spot" or "shelter" => "land",
            "crane_land" or "shove" or "stop_cab" or "tilt" or "slide" or "lumber_lit" or "barrel_hot" or "barrel_blast" or "weld" => "event",
            "crane_wait" or "ghost" or "tilt_next" or "weld_next" or "cloud_next" => "next",
            "stop" => "preview",
            "cloud" or "flood" or "cold" => "flat",
            "lumber" => "thin",
            "melt" => "solid",
            "belt_n" or "belt_e" or "belt_s" or "belt_w" => "belt",
            "brink" => "edge",
            _ => null,
        };

        /// <summary>Tahtanın çizdiği bütün kural türleri (testler ve belgeler; frost yok).</summary>
        public static readonly string[] RuleKinds =
        {
            "container", "crane_spot", "crane_land", "crane_wait", "shove",
            "stop", "stop_cab", "ghost",
            "belt_n", "belt_e", "belt_s", "belt_w",
            "tilt", "tilt_next", "slide",
            "brink",
            "lumber", "lumber_lit",
            "melt",
            "barrel_hot", "barrel_blast",
            "weld", "weld_next",
            "shelter",
            "flood",
            "cold",
            "cloud", "cloud_next", "nozzle",
        };

        /// <summary>Kuralın Core olay kimliği (<see cref="RuleKeyForEvent"/>'in tersi); bilinmeyen kuralda null.</summary>
        public static string EventForRuleKey(string ruleKey)
        {
            foreach (var id in EventIds) if (RuleKeyForEvent(id) == ruleKey) return id;
            return null;
        }

        /// <summary>Kural olan Core olay kimlikleri (<see cref="RuleKeyForEvent"/> sırasıyla).</summary>
        public static readonly string[] EventIds =
            { "istif", "kabin", "yuruyenyol", "yalpa", "katar", "kereste", "oluk", "varil", "robotkol", "yorunge", "bolme", "koridor", "bulut" };
    }
}
