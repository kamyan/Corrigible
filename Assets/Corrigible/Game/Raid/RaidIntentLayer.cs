using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Ek 4 · E5 B5, Ek 5 · Ek5-D3: makinelerin niyet okları ekran katmanında (PROMPT_rev6_ek5.md §3.6; tasarımın <c>sr7.js</c> ve <c>sa8.js</c>
    /// intent()). Üç tür çizilir (<see cref="Kind"/>): <b>saldırı</b> hedefe kalınlaşan krem kenarlı kırmızı şerit, içinde hedefe akan çentikler
    /// (SonSalter_BaskinYenileme, 26 Aralık 2026; <c>RaidIntentFlow.shader</c>); <b>kalkan</b> beyaz altlık, kahverengi çizgi ve uç;
    /// <b>kopya</b> (çoğaltıcı ve montajcı) havada duran noktalar (beyaz halka, kahverengi iç) ve iki renkli uç. Yürüme (<see cref="Kind.Move"/>) çizilmez (Ek5-S23: oyunda
    /// bekleyen yürüyüş yok). Eğri ikinci dereceden Bezier, kontrol noktası ortanın kavis × 80 px üstü; ok baştan ve sondan kısalır; oynamış
    /// niyet soluk, sırası gelenin altında sarı şerit, iptalde mavi kesik çarpı. Uçlar dünya noktalarından
    /// (<see cref="Camera.WorldToScreenPoint"/>) her karede yeniden izdüşürülür; katman Screen Space Overlay (sıra 9: karartmanın üstü, etiketlerin
    /// altı), son işlemden geçmez (renkler tasarımın ham değeri). Niyet verisi ve tahtanın 3B okları değişmez; tahta bu katmanda çizilen türlerin
    /// 3B okunu gizler (<see cref="RaidBoard3D.OverlayKind"/>). Değerler raid_tokens <c>intents.ek5</c>'ten (sahne betiği yazar, test karşılaştırır).
    /// Ek5-G6: kuralın okları da bu katmanda, niyetlerden sonra (<see cref="RuleArrow"/>; itme ve kayma oku, kabinin kavisi, robot kolun
    /// yayı, Yalpa'nın kenar okları); ölçüleri şart stilinden (<c>rules.arrow</c>, <c>rules.arc</c>, <c>rules.turn</c>, <c>rules.edgeArrow</c>),
    /// ucun açısı <see cref="Look.headAngle"/>.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RaidIntentLayer : MaskableGraphic
    {
        /// <summary>Okun türü (tasarımın <c>kind</c>'ı).</summary>
        public enum Kind { Attack, Copy, Shield, Move }

        /// <summary>Niyetin (Core'un türü) ok türü: <c>clone</c> ve montajcının <c>build</c>'i kopya (Ek5-S111), <c>shield</c> kalkan, ötekiler saldırı.</summary>
        public static Kind KindOf(string intent) => intent == "clone" || intent == "build" ? Kind.Copy : intent == "shield" ? Kind.Shield : Kind.Attack;

        /// <summary>Şerit ok (saldırı ve itme): yarı kalınlık baştan sona açılır, uç üçgen; kenar krem.</summary>
        [Serializable]
        public sealed class Ribbon
        {
            public Color color = new Color32(0xE8, 0x40, 0x2E, 0xFF), edge = new Color32(0xF4, 0xEA, 0xD8, 0xFF);
            [Tooltip("Yarı kalınlık (px): x başta, y uçta.")] public Vector2 halfPixels = new Vector2(5.4f, 12);
            [Tooltip("Ucun boyu, tabanının yarısı ve krem kenarının kalınlığı (px).")] public float headPixels = 28, headHalf = 17.5f, headEdge = 4;
            [Tooltip("Kare ortasından başlangıca ve ucun hedef karenin ortasına uzaklığı (px).")] public float trimStart = 50, trimEnd = 50;
            [Tooltip("Düz ok zemine yatıktır: gövdesinin ve ucunun genişliği bununla çarpılır (x gövde, y uç). Havadan inen ok tam genişlikte.")] public Vector2 flatScale = new Vector2(0.68f, 0.8f);
            [Tooltip("Havadan inen ok telsiz istasyonunun gövdesinde, bu yükseklikte biter (birim).")] public float pointHeight = 0.61f;
            [Tooltip("Komşu karede kısaltmalar birlikte küçülür: okun en az boyu (px).")] public float minLength = 40;
        }

        /// <summary>Düz çizgili ok (kalkan): altlık, çizgi ve üçgen uç.</summary>
        [Serializable]
        public sealed class Line
        {
            [Tooltip("Altlığın ve çizginin kalınlığı (px).")] public float underPixels = 10, linePixels = 5.5f;
            public Color under = new Color(1, 1, 1, 0.92f), line = new Color32(0xEF, 0x4B, 0x3C, 0xFF);
            [Tooltip("Ucun boyu ve çizginin sonundan ileri kayması (px).")] public float headPixels = 22, headLead = 11;
        }

        /// <summary>Noktalı ok (kopya): önce bütün beyaz halkalar, sonra kahverengi içler; uç iki katlı.</summary>
        [Serializable]
        public sealed class Dots
        {
            [Tooltip("Noktaların adımı ve yarıçapları (px): dış halka, iç.")] public float step = 14, outer = 6, inner = 3.8f;
            public Color under = Color.white, color = new Color32(0x85, 0x40, 0x05, 0xFF);
            [Tooltip("Ucun boyu ve ileri kayması (px): x dış (beyaz), y iç.")] public Vector2 headPixels = new Vector2(27, 20), headLead = new Vector2(12, 10);
        }

        [Serializable]
        public sealed class Look
        {
            public Ribbon attack = new Ribbon();
            [Tooltip("Yeteneğin iteceği makinenin yolu (önizleme).")] public Ribbon push = new Ribbon { color = new Color32(0x2F, 0x8F, 0xE0, 0xFF), halfPixels = new Vector2(6, 14), trimStart = 24, trimEnd = 20, minLength = 52 };
            public Line shield = new Line { line = new Color32(0x85, 0x40, 0x05, 0xFF) };
            public Dots copy = new Dots();
            [Tooltip("Ucun yarı açısı (radyan).")] public float headAngle = 0.42f;
            [Tooltip("Baştan ve sondan kısaltma (px).")] public float trimStart = 30, trimEnd = 14;
            [Tooltip("Başlangıç (makine), bitiş (kare) ve nokta hedefin (saha rölesi) yüksekliği (birim).")] public float startHeight = 0.34f, endHeight = 0.06f, pointHeight = 0.3f;
            [Tooltip("Eğrinin yükselmesi: kavis × bu (px); Bezier parça sayısı.")] public float curvePixels = 80; public int segments = 24;
            [Tooltip("Kavis: kalkan dronu (hedef komşu değilken), havan, öteki (düz).")] public float curveDrone = 0.5f, curveMortar = 2.4f, curveOther = 0;
            [Tooltip("Oynamış niyetin saydamlığı.")] [Range(0, 1)] public float fadedAlpha = 0.36f;
            [Tooltip("Soluk okun doğrusal karışımdaki üssü: α' = 1 − (1 − α × fadedAlpha)^k (tasarımın tuvali sRGB'de karıştırır). Çizgi, iç nokta ve uç; altlık ve dış halka. İkisi açık ve koyu zeminin ortak çözümü: beyaz koyu zeminde doğrusal karışımda fazla açılır, üssü 1'in altında.")]
            [Min(0.1f)] public float fadedLinearK = 1.1f; [Min(0.1f)] public float fadedUnderLinearK = 0.35f;
            [Tooltip("Soluk ucun üssü, hedef karede birim duruyorsa: uç altlıksızdır ve taşın koyu tabanına düşer.")] [Min(0.1f)] public float fadedUnitHeadLinearK = 0.5f;
            [Tooltip("Sırası gelenin atış şeridi: kalınlık, parıltının bulanıklığı (px) ve renkleri.")] public float beamPixels = 20, beamGlowPixels = 16;
            public Color beam = new Color32(0xF5, 0xD6, 0x46, 0x8C), beamGlow = new Color32(0xF5, 0xD6, 0x46, 0xCC);
            [Tooltip("Parıltının doğrusal karışımdaki üssü (açık ve koyu zeminin ortak çözümü; şerit onun üstünde).")] [Min(0.1f)] public float beamGlowLinearK = 0.5f;
            [Tooltip("İptal çarpısı: renk, kalınlık, kolun yarı boyu, kesik / boşluk (px).")] public Color cancel = new Color32(0x6F, 0xA6, 0xFF, 0xFF);
            public float cancelPixels = 4, cancelHalf = 13, cancelDash = 5, cancelGap = 3;
            [Tooltip("Kenar yumuşatma (px).")] public float feather = 1;

            /// <summary>Niyetin kavisi: saldırı oku düz, yalnız havan (lob) aşırtır (SonSalter_BaskinYenileme hedef/ekran_1); kalkan dronunun
            /// yardımı (shield) kavisli, hedef komşu karedeyse (<paramref name="neighbour"/>) düz (Ek5-S110).</summary>
            public float CurveFor(string intent, bool neighbour) => intent == "shield" ? (neighbour ? 0 : curveDrone) : intent == "lob" ? curveMortar : curveOther;
        }

        [SerializeField] Look look = new Look();
        public Look Style => look;

        public struct Arrow
        {
            public Kind Kind;
            /// <summary>Makinenin ve hedefin kare ortası (zemin).</summary>
            public Vector3 From, To;
            public float Curve;
            /// <summary>Hedef bir kare değil, karenin üstündeki yapı (saha rölesi): ok daha yüksekte biter.</summary>
            public bool Point;
            /// <summary>Hedef karede birim duruyor: ok onun koyu tabanında biter (<see cref="Look.fadedUnitHeadLinearK"/>).</summary>
            public bool OnUnit;
            public bool Faded, Beam, Cancel;
            /// <summary>Saldırı havadayken ok çizilmez: atılan mermi ve atılan robot onun altında kalmasın.</summary>
            public bool Hide;
        }

        /// <summary>Ek5-G6 · kural okunun biçimi: düz ok (itme, kayma, tahta dışına düşme), kavis (kabin), dönüş yayı (robot kol), kenar oku (Yalpa);
        /// yeteneğin itmesi (mavi şerit, <see cref="Look.push"/>; Path ve Mark okunmaz).</summary>
        public enum RuleShape { Arrow, Arc, Turn, Edge, Push }

        /// <summary>
        /// Ek5-G6 · ekran katmanında kural oku (sa8.js rArrow ve arc, astates8.js A11 ve A12 post). Uçlar dünya noktası (zemin; yükseklik
        /// stilden), her karede yeniden izdüşürülür. Niyetlerden sonra çizilir (tasarımın sırası). <see cref="Group"/>: 0 tahtanın kuralı
        /// (<see cref="RaidBoard3D"/> SyncHazards ve niyetin itmesi), 1 önizleme (yeteneğin düşürmesi).
        /// </summary>
        public struct RuleArrow
        {
            public RuleShape Shape;
            public int Group;
            /// <summary>Ok ve kavis: baş ve uç; kenar oku: okun noktası ve yönünü veren nokta. Yay: Center merkez, From ilk yönün, To son yönün
            /// karesi (saat yönünde döner).</summary>
            public Vector3 From, To, Center;
            /// <summary>Şerit rengi (rules.family.*.mark).</summary>
            public Color Mark;
            /// <summary>Kesik çizgi (makinenin itme niyeti; rules.arrow.dashPx).</summary>
            public bool Dashed;
            /// <summary>Gelecek turun oku (tilt_next): niyetin soluk kuralıyla (<see cref="Look.fadedAlpha"/>).</summary>
            public bool Faded;
            public RaidRuleStyle.PathStyle Path;
            public RaidRuleStyle.EdgeArrowStyle Edge;
        }

        readonly List<Arrow> arrows = new List<Arrow>();
        readonly List<RuleArrow> rules = new List<RuleArrow>();
        Camera view;
        Matrix4x4 lastMatrix;
        Vector2 lastPixels;
        bool hidden;

        /// <summary>Çizilen okların sayısı (testler).</summary>
        public int Count => arrows.Count;
        public Arrow this[int i] => arrows[i];

        public void Bind(Camera camera) { view = camera; SetVerticesDirty(); }
        public void Clear() { if (arrows.Count == 0) return; arrows.Clear(); SetVerticesDirty(); }
        public int Add(Arrow a) { arrows.Add(a); SetVerticesDirty(); return arrows.Count - 1; }
        public void Set(int i, Arrow a) { if (i < 0 || i >= arrows.Count) return; arrows[i] = a; SetVerticesDirty(); }
        /// <summary>Sonuç kartında oklar gizli (etiketlerle birlikte).</summary>
        public bool Hidden { get => hidden; set { if (hidden == value) return; hidden = value; SetVerticesDirty(); } }

        /// <summary>Ek5-G6 · kural oklarının sayısı (bütün gruplar) ve kendileri (testler).</summary>
        public int RuleCount => rules.Count;
        public RuleArrow Rule(int i) => rules[i];
        public int AddRule(RuleArrow a) { rules.Add(a); SetVerticesDirty(); return rules.Count - 1; }
        /// <summary>Grubun kural oklarını siler (tahtada 0 olayın katmanı, 1 önizleme, 2 niyetin itmesi).</summary>
        public void ClearRules(int group)
        {
            if (rules.RemoveAll(r => r.Group == group) > 0) SetVerticesDirty();
        }

        protected override void Awake() { base.Awake(); raycastTarget = false; }

        void LateUpdate()
        {
            if (view == null || arrows.Count + rules.Count == 0) return;
            var m = view.projectionMatrix * view.worldToCameraMatrix;
            var px = new Vector2(view.pixelWidth, view.pixelHeight);
            if (m != lastMatrix || px != lastPixels) { lastMatrix = m; lastPixels = px; SetVerticesDirty(); }
        }

        Vector2 Project(Vector3 world)
        {
            var s = view.WorldToScreenPoint(world);
            var c = canvas;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, s, c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null, out var p);
            return p;
        }

        /// <summary>Okun ekran yolu (kısaltılmış; canvas birimi, y yukarı). Testler okur.</summary>
        public List<Vector2> Path(int i)
        {
            var a = arrows[i];
            bool ribbon = a.Kind == Kind.Attack;
            var p0 = Project(a.From + Vector3.up * (ribbon ? look.endHeight : look.startHeight));
            bool lands = ribbon && a.Point && a.Curve != 0;
            var p1 = Project(a.To + Vector3.up * (lands ? look.attack.pointHeight : a.Point && !ribbon ? look.pointHeight : look.endHeight));
            var pts = new List<Vector2>();
            if (a.Curve != 0)
            {
                var m = (p0 + p1) * 0.5f + Vector2.up * (a.Curve * look.curvePixels);
                int n = Mathf.Max(2, look.segments);
                for (int k = 0; k <= n; k++) { float t = k / (float)n; pts.Add((1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * m + t * t * p1); }
            }
            else { pts.Add(p0); pts.Add(p1); }
            if (ribbon) return Shorten(pts, look.attack, lands ? 0 : look.attack.trimEnd);
            Trim(pts, look.trimStart);
            pts.Reverse(); Trim(pts, look.trimEnd); pts.Reverse();
            return pts;
        }

        static float Length(List<Vector2> pts) { float d = 0; for (int i = 1; i < pts.Count; i++) d += (pts[i] - pts[i - 1]).magnitude; return d; }

        /// <summary>Şerit okun yolu: baştan ve sondan kısalır, son nokta ucun tepesidir. Kısa yolda kısaltmalar birlikte küçülür.</summary>
        static List<Vector2> Shorten(List<Vector2> pts, Ribbon r, float end)
        {
            float k = Mathf.Clamp01((Length(pts) - r.minLength) / Mathf.Max(1, r.trimStart + end));
            Trim(pts, r.trimStart * k);
            pts.Reverse(); Trim(pts, end * k); pts.Reverse();
            return pts;
        }

        static void Trim(List<Vector2> r, float d)
        {
            while (r.Count > 2 && (r[1] - r[0]).magnitude < d) { d -= (r[1] - r[0]).magnitude; r.RemoveAt(0); }
            var L = (r[1] - r[0]).magnitude;
            if (L > 1e-4f) r[0] = r[0] + (r[1] - r[0]) * (d / L);
        }

        /// <summary>Kopya okunun nokta merkezleri: yolun başından eşit adımla (yol boyu).</summary>
        public List<Vector2> DotCentres(List<Vector2> path)
        {
            var dots = new List<Vector2>();
            float step = Mathf.Max(1, look.copy.step), at = 0;
            for (int i = 1; i < path.Count; i++)
            {
                float length = (path[i] - path[i - 1]).magnitude;
                for (; at <= length; at += step) dots.Add(length > 0 ? Vector2.Lerp(path[i - 1], path[i], at / length) : path[i]);
                at -= length;
            }
            return dots;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (view == null || hidden) return;
            for (int i = 0; i < arrows.Count; i++)
            {
                var a = arrows[i];
                if (a.Kind == Kind.Move || a.Hide) continue;
                var pts = Path(i);
                if (pts.Count < 2) continue;
                // Soluk okun beyazı ve mürekkebi ayrı üsle
                Color Under(Color c) => a.Faded ? Faded(c, look.fadedUnderLinearK) : c;
                Color Ink(Color c) => a.Faded ? Faded(c, look.fadedLinearK) : c;
                int n = pts.Count;
                if (a.Beam)
                {
                    // Tuvalin gölgesi: şeridin şekli (α çarpımı) bulanık; üstünde şerit
                    var glow = look.beamGlow; glow.a *= look.beam.a;
                    Blur(look.beamPixels, look.beamGlowPixels, out var radii, out var alphas);
                    for (int k = 0; k < alphas.Length; k++) alphas[k] = 1 - Mathf.Pow(1 - glow.a * alphas[k], look.beamGlowLinearK);
                    glow.a = 1;
                    Stroke(vh, pts, radii, alphas, glow);
                    Stroke(vh, pts, Edge(look.beamPixels), Solid, look.beam);
                }
                var end = pts[n - 1];
                var dir = (end - pts[n - 2]).normalized;
                if (a.Kind == Kind.Copy)
                {
                    var c = look.copy;
                    var dots = DotCentres(pts);
                    foreach (var d in dots) Disc(vh, d, c.outer, Under(c.under));
                    foreach (var d in dots) Disc(vh, d, c.inner, Ink(c.color));
                    Head(vh, end + dir * c.headLead.x, dir, c.headPixels.x, Under(c.under));
                    Head(vh, end + dir * c.headLead.y, dir, c.headPixels.y, Ink(c.color));
                }
                else if (a.Kind == Kind.Attack) DrawRibbon(vh, pts, look.attack, a.Faded, a.Curve == 0);
                else
                {
                    var l = look.shield;
                    Stroke(vh, pts, Edge(l.underPixels), Solid, Under(l.under));
                    Stroke(vh, pts, Edge(l.linePixels), Solid, Ink(l.line));
                    Head(vh, end + dir * l.headLead, dir, l.headPixels, a.Faded && a.OnUnit ? Faded(l.line, look.fadedUnitHeadLinearK) : Ink(l.line));
                }
                if (a.Cancel)
                {
                    var mp = pts[n / 2];
                    float s = look.cancelHalf;
                    Dashed(vh, mp + new Vector2(-s, s), mp + new Vector2(s, -s));
                    Dashed(vh, mp + new Vector2(s, s), mp + new Vector2(-s, -s));
                }
            }
            // Ek5-G6 · kural okları niyetlerden sonra (sa8.js: intent() sonra rArrow, arc, post)
            for (int i = 0; i < rules.Count; i++) DrawRule(vh, i);
        }

        // ------------------------------------------------------------------ Ek5-G6 · kural okları
        /// <summary>
        /// Kural okunun ekran yolu (canvas birimi, y yukarı; testler okur). Düz ok: uçlar yükseklikte izdüşürülür, baştan TrimStart sondan
        /// TrimEnd kısalır (sa8.js rArrow). Kavis: ikinci derece Bezier, kontrol noktası iki ucun ortasının x'inde, yukarıdaki uçtan CurvePixels
        /// yukarıda (sa8.js arc). Yay: merkezden Radius uzakta, ilk yönden son yöne saat yönünde (Core'un kolu gibi), iki uçtan Inset radyan
        /// bırakılır (astates8.js A12). Kenar okunda iki nokta (okun yeri ve yönü).
        /// </summary>
        public List<Vector2> RulePath(int i)
        {
            var r = rules[i];
            var pts = new List<Vector2>();
            if (r.Shape == RuleShape.Edge)
            {
                if (r.Edge == null) return pts;
                pts.Add(Project(r.From + Vector3.up * r.Edge.Height)); pts.Add(Project(r.To + Vector3.up * r.Edge.Height));
                return pts;
            }
            if (r.Shape == RuleShape.Push)
            {
                pts.Add(Project(r.From + Vector3.up * look.endHeight)); pts.Add(Project(r.To + Vector3.up * look.endHeight));
                return (pts[1] - pts[0]).sqrMagnitude < 1 ? new List<Vector2>() : Shorten(pts, look.push, look.push.trimEnd);
            }
            var s = r.Path;
            if (s == null) return pts;
            var up = Vector3.up * s.Height;
            switch (r.Shape)
            {
                case RuleShape.Arrow:
                {
                    var a = Project(r.From + up); var e = Project(r.To + up);
                    var d = e - a; float length = d.magnitude;
                    if (length < 1e-3f) return pts;
                    d /= length;
                    pts.Add(a + d * s.TrimStart); pts.Add(e - d * s.TrimEnd);
                    break;
                }
                case RuleShape.Arc:
                {
                    var a = Project(r.From + up); var e = Project(r.To + up);
                    var m = new Vector2((a.x + e.x) / 2, Mathf.Max(a.y, e.y) + s.CurvePixels);
                    int n = Mathf.Max(2, s.Segments);
                    for (int k = 0; k <= n; k++) { float t = k / (float)n; pts.Add((1 - t) * (1 - t) * a + 2 * (1 - t) * t * m + t * t * e); }
                    break;
                }
                case RuleShape.Turn:
                {
                    // Kare düzleminde açı (x doğu, y güney; dünya z'si kuzey): saat yönü açının artışı (Core Dirs: K, D, G, B)
                    float Angle(Vector3 v) => Mathf.Atan2(-(v.z - r.Center.z), v.x - r.Center.x);
                    float a0 = Angle(r.From), sweep = Mathf.Repeat(Angle(r.To) - a0, 2 * Mathf.PI);
                    if (sweep < 1e-3f) return pts;
                    int n = Mathf.Max(2, s.Segments);
                    float t0 = a0 + s.Inset, t1 = a0 + sweep - s.Inset;
                    for (int k = 0; k <= n; k++)
                    {
                        float t = Mathf.Lerp(t0, t1, k / (float)n);
                        pts.Add(Project(r.Center + new Vector3(Mathf.Cos(t) * s.Radius, s.Height, -Mathf.Sin(t) * s.Radius)));
                    }
                    break;
                }
            }
            return pts;
        }

        void DrawRule(VertexHelper vh, int i)
        {
            var r = rules[i];
            var pts = RulePath(i);
            int n = pts.Count;
            if (n < 2) return;
            if (r.Shape == RuleShape.Push) { DrawRibbon(vh, pts, look.push, r.Faded, true); return; }
            Color Ink(Color c) => r.Faded ? Faded(c, look.fadedLinearK) : c;
            Color Under(Color c) => r.Faded ? Faded(c, look.fadedUnderLinearK) : c;
            if (r.Shape == RuleShape.Edge)
            {
                var e = r.Edge;
                var dir = (pts[1] - pts[0]).normalized;
                var side = new Vector2(-dir.y, dir.x);
                Vector2 P(float x, float y) => pts[0] + dir * x + side * y;
                float hw = e.HalfWidth, hh = e.HalfHeight, th = e.Thickness;
                var shape = new[] { P(-hw, -hh), P(hw, 0), P(-hw, hh), P(-hw - th, hh), P(hw - th, 0), P(-hw - th, -hh) };
                // Kontur yuvarlak birleşimli (her kenar yuvarlak uçlu), dolgu üstünde (tuvalin stroke sonra fill'i)
                for (int k = 0; k < shape.Length; k++)
                    Stroke(vh, new List<Vector2> { shape[k], shape[(k + 1) % shape.Length] }, Edge(e.OutlinePixels), Solid, Under(e.Outline));
                Star(vh, shape, P(hw - th / 2, 0), Ink(r.Mark));
                return;
            }
            var s = r.Path;
            Stroke(vh, pts, Edge(s.UnderPixels), Solid, Under(s.Under));
            if (s.DashOn > 0 && (r.Shape == RuleShape.Arc || r.Dashed)) Dash(vh, pts, s.DashOn, s.DashOff, s.LinePixels, Ink(r.Mark));
            else Stroke(vh, pts, Edge(s.LinePixels), Solid, Ink(r.Mark));
            var end = pts[n - 1];
            var dirEnd = (end - pts[Mathf.Max(0, n - 1 - s.HeadBack)]).normalized;
            // Beyaz uç tam opak (tasarımın arrowHead'i alfasız), altlık alfalı
            Head(vh, end + dirEnd * s.HeadLead.x, dirEnd, s.HeadPixels.x, Under(new Color(s.Under.r, s.Under.g, s.Under.b, 1)));
            Head(vh, end + dirEnd * s.HeadLead.y, dirEnd, s.HeadPixels.y, Ink(r.Mark));
        }

        /// <summary>
        /// Şerit ok: gövde ucun tabanına kadar, köşelerinde uv0 = (baştan px, kesitte −1..1, boy, 1); çentikleri ve krem kenarı gölgelendirici
        /// çizer. Uç uv0'sız iki çokgen: krem kenar, içinde rengi.
        /// </summary>
        void DrawRibbon(VertexHelper vh, List<Vector2> pts, Ribbon r, bool faded, bool flat)
        {
            float wide = flat ? r.flatScale.x : 1, headHalf = r.headHalf * (flat ? r.flatScale.y : 1);
            Color Ink(Color c) => faded ? Faded(c, look.fadedLinearK) : c;
            var tip = pts[pts.Count - 1];
            var body = new List<Vector2>(pts);
            body.Reverse(); Trim(body, Mathf.Min(r.headPixels, Length(body) * 0.9f)); body.Reverse();
            var at = body[body.Count - 1]; var dir = (tip - at).normalized; var side = new Vector2(-dir.y, dir.x);
            float total = Length(body), along = 0;
            int start = vh.currentVertCount;
            var color = Ink(r.color); var normals = Normals(body);
            for (int i = 0; i < body.Count; i++)
            {
                if (i > 0) along += (body[i] - body[i - 1]).magnitude;
                // Son kesit ucun tabanıyla aynı doğrultuda
                var n = i == body.Count - 1 ? side : normals[i];
                float half = Mathf.Lerp(r.halfPixels.x, r.halfPixels.y, total > 0 ? along / total : 0) * wide + look.feather / 2;
                vh.AddVert(body[i] - n * half, color, new Vector4(along, -1, total, 1));
                vh.AddVert(body[i] + n * half, color, new Vector4(along, 1, total, 1));
            }
            for (int i = 0; i < body.Count - 1; i++)
            {
                int a = start + 2 * i;
                vh.AddTriangle(a, a + 2, a + 3); vh.AddTriangle(a, a + 3, a + 1);
            }
            Vector2[] Triangle(float grow)
            {
                // Kenarları grow kadar dışarı kayan üçgen: tepe ve taban köşeleri kayan kenarların kesişimi
                float slant = Mathf.Sqrt(headHalf * headHalf + r.headPixels * r.headPixels), up = grow * slant / headHalf, half = headHalf * (r.headPixels + up + grow) / r.headPixels;
                var foot = at - dir * grow;
                return new[] { tip + dir * up, foot - side * half, foot + side * half };
            }
            Polygon(vh, Triangle(r.headEdge / 2), Ink(r.edge));
            Polygon(vh, Triangle(-r.headEdge / 2), Ink(r.color));
        }

        /// <summary>Kesik çizgi (tuvalin setLineDash'i, yuvarlak uçlu): yol boyunca on çizgi, off boşluk, baştan.</summary>
        void Dash(VertexHelper vh, List<Vector2> pts, float on, float off, float width, Color color)
        {
            var at = new float[pts.Count];
            for (int i = 1; i < pts.Count; i++) at[i] = at[i - 1] + (pts[i] - pts[i - 1]).magnitude;
            float total = at[pts.Count - 1], period = Mathf.Max(0.5f, on + Mathf.Max(0, off));
            for (float d0 = 0; d0 < total; d0 += period)
            {
                var piece = SubPath(pts, at, d0, Mathf.Min(total, d0 + on));
                if (piece.Count >= 2 && (piece[piece.Count - 1] - piece[0]).sqrMagnitude > 1e-6f) Stroke(vh, piece, Edge(width), Solid, color);
                else if (piece.Count > 0) Disc(vh, piece[0], width / 2, color);
            }
        }

        /// <summary>Yolun <paramref name="d0"/> ile <paramref name="d1"/> uzaklıkları arasındaki parçası (<paramref name="at"/>: noktaların birikimli uzaklığı).</summary>
        static List<Vector2> SubPath(List<Vector2> pts, float[] at, float d0, float d1)
        {
            var piece = new List<Vector2>();
            Vector2 Point(float d)
            {
                for (int i = 1; i < pts.Count; i++)
                    if (d <= at[i] || i == pts.Count - 1)
                    {
                        float l = at[i] - at[i - 1];
                        return l > 1e-6f ? Vector2.Lerp(pts[i - 1], pts[i], Mathf.Clamp01((d - at[i - 1]) / l)) : pts[i];
                    }
                return pts[0];
            }
            piece.Add(Point(d0));
            for (int i = 1; i < pts.Count - 1; i++) if (at[i] > d0 && at[i] < d1) piece.Add(pts[i]);
            piece.Add(Point(d1));
            return piece;
        }

        /// <summary>Yıldız biçimli çokgen (köşeli ok): içindeki bir noktadan yelpaze, kenarda yarım piksel yumuşatma.</summary>
        void Star(VertexHelper vh, Vector2[] p, Vector2 centre, Color color)
        {
            int n = p.Length; float f = look.feather / 2;
            int c = vh.currentVertCount;
            vh.AddVert(centre, color, Vector4.zero);
            int start = vh.currentVertCount;
            for (int i = 0; i < n; i++)
            {
                var d = (p[i] - centre).normalized;
                vh.AddVert(p[i] - d * f, color, Vector4.zero);
                vh.AddVert(p[i] + d * f, Alpha(color, 0), Vector4.zero);
            }
            for (int i = 0; i < n; i++)
            {
                int a = start + 2 * i, b = start + 2 * ((i + 1) % n);
                vh.AddTriangle(c, a, b);
                vh.AddTriangle(a, a + 1, b + 1); vh.AddTriangle(a, b + 1, b);
            }
        }

        /// <summary>Üçgen uç: tepe noktası, yön (birim) ve kenar boyu (px).</summary>
        void Head(VertexHelper vh, Vector2 tip, Vector2 dir, float size, Color color)
        {
            float an = Mathf.Atan2(dir.y, dir.x);
            Vector2 Back(float turn) => tip - new Vector2(Mathf.Cos(an + turn), Mathf.Sin(an + turn)) * size;
            Polygon(vh, new[] { tip, Back(-look.headAngle), Back(look.headAngle) }, color);
        }

        static readonly float[] Solid = { 1f, 1f, 0f };

        /// <summary>Bulanık şeridin kesiti (tuvalin shadowBlur'u: Gauss, σ = bulanıklık / 2): yarıçaplar ve kapsamaları.</summary>
        static void Blur(float width, float blur, out float[] radii, out float[] alphas)
        {
            const int steps = 8;
            float half = width / 2, sigma = Mathf.Max(0.01f, blur / 2);
            radii = new float[steps + 1]; alphas = new float[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                radii[i] = (half + 3 * sigma) * i / steps;
                alphas[i] = i == steps ? 0 : Gauss((half - radii[i]) / sigma) - Gauss((-half - radii[i]) / sigma);
            }
        }

        /// <summary>Normal dağılımın birikimli değeri (lojistik yaklaşım; sapma en çok 0,01).</summary>
        static float Gauss(float z) => 1 / (1 + Mathf.Exp(-1.702f * z));

        float[] Edge(float width)
        {
            float h = width / 2, f = look.feather / 2;
            return new[] { 0, Mathf.Max(0.01f, h - f), h + f };
        }

        static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);
        Color Faded(Color c, float k) => new Color(c.r, c.g, c.b, 1 - Mathf.Pow(1 - c.a * look.fadedAlpha, k));

        void Dashed(VertexHelper vh, Vector2 a, Vector2 b)
        {
            float len = (b - a).magnitude; var d = (b - a) / len;
            for (float t = 0; t < len; t += look.cancelDash + look.cancelGap)
            {
                var seg = new List<Vector2> { a + d * t, a + d * Mathf.Min(len, t + look.cancelDash) };
                Stroke(vh, seg, Edge(look.cancelPixels), Solid, look.cancel);
            }
        }

        /// <summary>Yolun köşelerindeki kesit yönleri (kırıkta uzar, en çok iki kat).</summary>
        static Vector2[] Normals(List<Vector2> pts)
        {
            int n = pts.Count;
            var normals = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 dPrev = i > 0 ? (pts[i] - pts[i - 1]).normalized : (pts[1] - pts[0]).normalized;
                Vector2 dNext = i < n - 1 ? (pts[i + 1] - pts[i]).normalized : dPrev;
                var t = (dPrev + dNext); if (t.sqrMagnitude < 1e-6f) t = dNext;
                t.Normalize();
                var nn = new Vector2(-t.y, t.x);
                float miter = Mathf.Clamp(1f / Mathf.Max(0.3f, Vector2.Dot(nn, new Vector2(-dNext.y, dNext.x))), 1, 2);
                normals[i] = nn * miter;
            }
            return normals;
        }

        /// <summary>
        /// Yuvarlak uçlu, yuvarlak birleşimli kalın çizgi: kesit profili (yarıçap → α çarpanı, içten dışa) şeridin sütunları ve uç
        /// yarım daireleri olur (kenar yumuşatma ve parıltı aynı yoldan).
        /// </summary>
        void Stroke(VertexHelper vh, List<Vector2> pts, float[] radii, float[] alphas, Color color)
        {
            int n = pts.Count, k = radii.Length;
            if (n < 2) return;
            var normals = Normals(pts);
            // Şerit: her noktada −r(k−1) … 0 … +r(k−1) sütunları
            int cols = 2 * k - 1;
            int start = vh.currentVertCount;
            for (int i = 0; i < n; i++)
                for (int c = 0; c < cols; c++)
                {
                    int j = c < k ? k - 1 - c : c - (k - 1);
                    float side = c < k - 1 ? -1 : c == k - 1 ? 0 : 1;
                    vh.AddVert(pts[i] + normals[i] * (side * radii[j]), Alpha(color, alphas[j]), Vector4.zero);
                }
            for (int i = 0; i < n - 1; i++)
                for (int c = 0; c < cols - 1; c++)
                {
                    int a = start + i * cols + c, b = a + cols;
                    vh.AddTriangle(a, b, b + 1); vh.AddTriangle(a, b + 1, a + 1);
                }
            Cap(vh, pts[0], (pts[0] - pts[1]).normalized, radii, alphas, color);
            Cap(vh, pts[n - 1], (pts[n - 1] - pts[n - 2]).normalized, radii, alphas, color);
        }

        void Disc(VertexHelper vh, Vector2 c, float radius, Color color)
        {
            Cap(vh, c, Vector2.up, Edge(radius * 2), Solid, color);
            Cap(vh, c, Vector2.down, Edge(radius * 2), Solid, color);
        }

        static void Cap(VertexHelper vh, Vector2 c, Vector2 outward, float[] radii, float[] alphas, Color color)
        {
            const int steps = 10;
            int k = radii.Length;
            var nrm = new Vector2(-outward.y, outward.x);
            int center = vh.currentVertCount;
            vh.AddVert(c, Alpha(color, alphas[0]), Vector4.zero);
            int ringStart = vh.currentVertCount;
            for (int r = 1; r < k; r++)
                for (int s = 0; s <= steps; s++)
                {
                    float a = Mathf.PI * s / steps;
                    var d = nrm * Mathf.Cos(a) + outward * Mathf.Sin(a);
                    vh.AddVert(c + d * radii[r], Alpha(color, alphas[r]), Vector4.zero);
                }
            for (int s = 0; s < steps; s++) vh.AddTriangle(center, ringStart + s, ringStart + s + 1);
            for (int r = 1; r < k - 1; r++)
            {
                int inner = ringStart + (r - 1) * (steps + 1), outer = inner + steps + 1;
                for (int s = 0; s < steps; s++) { vh.AddTriangle(inner + s, outer + s, outer + s + 1); vh.AddTriangle(inner + s, outer + s + 1, inner + s + 1); }
            }
        }

        void Polygon(VertexHelper vh, Vector2[] p, Color color)
        {
            // Dışbükey çokgen: içi tam, kenarda yarım piksel yumuşatma
            int n = p.Length; float f = look.feather / 2;
            var center = Vector2.zero; foreach (var q in p) center += q; center /= n;
            int start = vh.currentVertCount;
            for (int i = 0; i < n; i++)
            {
                var d = (p[i] - center).normalized;
                vh.AddVert(p[i] - d * f, color, Vector4.zero);
                vh.AddVert(p[i] + d * f, Alpha(color, 0), Vector4.zero);
            }
            for (int i = 1; i < n - 1; i++) vh.AddTriangle(start, start + 2 * i, start + 2 * (i + 1));
            for (int i = 0; i < n; i++)
            {
                int a = start + 2 * i, b = start + 2 * ((i + 1) % n);
                vh.AddTriangle(a, a + 1, b + 1); vh.AddTriangle(a, b + 1, b);
            }
        }
    }
}
