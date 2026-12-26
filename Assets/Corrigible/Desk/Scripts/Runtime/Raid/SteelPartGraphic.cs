using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskın HUD'unun kendi biçimi olan küçük parçaları (Ek5-E2b'den beri; SonSalter_BaskinYenileme PROMPT §5): yeşil düğme, rozet, can kareleri,
    /// damgalar, çizgiler, rehberin sekmesi ve sıradaki işin işaretleri. Yalnız zemini çizer, yazı ayrı nesnedir (malzemesini
    /// <see cref="RaidTheme.steelText"/> verir). Düz kutular <see cref="SteelPlateGraphic"/>'te. Değerler <see cref="RaidTheme"/>'den (raid_tokens
    /// <c>hud.ek5</c>: <c>go</c>, <c>pips</c>, <c>badge</c>, <c>divider</c>, <c>strike</c>, <c>mark</c>, <c>card.stamp</c>, <c>guide</c>, <c>result</c>,
    /// <c>cue</c>, <c>key</c>; sekme <c>labels.ek5</c>), kutu RectTransform'dan. Çizim yolu <see cref="SteelGraphic"/>'te.
    /// </summary>
    public sealed class SteelPartGraphic : SteelGraphic
    {
        /// <summary>Serileştirilir: sayılar değişmez, yeni tür yeni sayıyla sona eklenir (eksik sayılar kalkan parçalarındı).</summary>
        public enum PartKind
        {
            /// <summary>Tuş başlığı (gösterilmez: <see cref="RaidKeyCaps"/>).</summary>
            Key = 0,
            /// <summary>Yeşil düğme: EMRİ İLET, onay, RAPORA GEÇ. Basılıyken <see cref="Light"/> ile parlar.</summary>
            Go = 1,
            /// <summary>Okunmamış satırların rozeti: kutuyu dolduran kırmızı daire.</summary>
            Badge = 13,
            /// <summary>Ekibin ve istasyonun dolu can karesi: yeşil.</summary>
            Pip = 17,
            /// <summary>Boş can karesi: soluk iç çerçeve.</summary>
            PipLost = 18,
            /// <summary>Ayırıcı çizgi. Panelin doğrudan üstünde durur.</summary>
            Rule = 20,
            /// <summary>Biten satırın üstündeki çizgi (saha günlüğü).</summary>
            Strike = 24,
            /// <summary>Kişi kartının damgası (KİLİTLİ): koyu dolgu, kırmızı çerçeve; kendisi döner.</summary>
            Stamp = 25,
            /// <summary>Makinenin ve nesnenin dolu can karesi: kırmızı.</summary>
            PipAi = 26,
            /// <summary>Yeşil düğmenin üstünde Enter'in çerçevesi (gösterilmez: <see cref="RaidKeyCaps"/>).</summary>
            GoKey = 27,
            /// <summary>Alt çizgi ve kaydırma çubuğu; rengi <see cref="Graphic.color"/>'dan.</summary>
            Underline = 28,
            /// <summary>Rehberin HUD hedefindeki sarı sekmesi: gölgeli; tahtanın sekmesinin aynısı.</summary>
            GuideTab = 29,
            /// <summary>Olay şeridinin baklavası: kutusunun karesi ortasında 45° döner; rengi <see cref="Graphic.color"/>'dan.</summary>
            EventMark = 30,
            /// <summary>Sonuç kartının damgası: iç içe iki düz çerçeve, dolgusuz; rengi <see cref="Graphic.color"/>'dan.</summary>
            ResultStamp = 31,
            /// <summary>Sıradaki işin kutusu (SonSalter_IlkSaatler §2; kutuda çerçeve ve hale); alfası <see cref="Graphic.color"/>'dan.</summary>
            CueRow = 32,
            /// <summary>Sıradaki iş EMRİ İLET: düğmenin dışında amber çerçeve ve hale; alfası <see cref="Graphic.color"/>'dan.</summary>
            CueEnd = 33,
            /// <summary>Önizlenen vuruşun götüreceği can karesi: çapraz kırmızı şerit.</summary>
            PipGoing = 34,
        }

        const string K = "hud.ek5.", KeyCap = K + "key.", Button = K + "go.", Round = K + "badge.", Pips = K + "pips.", Result = K + "result.stamp.", Cue = K + "cue.";

        [SerializeField] PartKind kind;
        float light = 1;

        public PartKind Kind { get => kind; set { if (kind == value) return; kind = value; SetVerticesDirty(); } }

        /// <summary>Yeşil düğmenin parlaklık çarpanı (basılıyken <c>hud.ek5.end.pressed.light</c>).</summary>
        public float Light { get => light; set { if (light == value) return; light = value; SetVerticesDirty(); } }

        protected override void Draw(VertexHelper vh, RaidTheme t, Rect box)
        {
            switch (kind)
            {
                case PartKind.Key:
                {
                    var cap = t.Get(KeyCap + "fill"); float edge = t.Number(KeyCap + "edge.width"), inset = t.Number(KeyCap + "edgePathInsetPx");
                    Add(vh, box, EdgeMargin(edge, inset), new Vector4(t.Number(KeyCap + "radiusPx"), edge, inset, Body), cap, cap, t.Get(KeyCap + "edge"), t.Number(KeyCap + "edgeLinearK"), 1);
                    break;
                }
                case PartKind.Go:
                {
                    Color top = Lit(t.Get(Button + "fill.top")), bottom = Lit(t.Get(Button + "fill.bottom"));
                    Add(vh, box, Feather, Vector4.zero, top, bottom, top, 1, 1);
                    break;
                }
                case PartKind.GoKey:
                {
                    var dark = Over(t.Get(Button + "fill.bottom"), t.Get(Button + "enter.edge")); float pen = t.Number(Button + "enter.edgeWidthPx");
                    Add(vh, box, EdgeMargin(pen, 0), new Vector4(0, pen, 0, Outline), dark, dark, dark, t.Number(Button + "enter.linearK"), 1);
                    break;
                }
                case PartKind.Badge: Solid(vh, box, t.Get(Round + "fill"), box.height / 2, t.Number(Round + "linearK")); break;
                case PartKind.Pip: Solid(vh, box, t.Get(Pips + "team")); break;
                case PartKind.PipAi: Solid(vh, box, t.Get(Pips + "ai")); break;
                case PartKind.PipLost:
                {
                    var rim = OnPanel(t, t.Get(Pips + "empty")); float w = t.Number(Pips + "emptyPx");
                    Add(vh, box, Feather, new Vector4(0, w, w / 2, Outline), rim, rim, rim, 1, 1);
                    break;
                }
                case PartKind.PipGoing: Going(vh, t, box); break;
                case PartKind.Rule: Solid(vh, box, OnPanel(t, t.Get(K + "divider.color")), 0, t.Number(K + "divider.linearK")); break;
                case PartKind.Strike: Solid(vh, box, t.Get(K + "ink.off"), 0, t.Number(K + "strike.linearK")); break;
                case PartKind.Underline: Solid(vh, box, Color.white, 0, t.Number(K + "guide.action.line.linearK")); break;
                case PartKind.EventMark: Add(vh, box, Feather, Vector4.zero, Color.white, Color.white, Color.white, t.Number(K + "mark.linearK"), 1, default, 45); break;
                case PartKind.ResultStamp:
                {
                    float outer = t.Number(Result + "edgeWidthPx"), inner = t.Number(Result + "innerEdgeWidthPx"), gap = t.Number(Result + "innerInsetPx"), cover = t.Number(Result + "linearK");
                    Add(vh, box, EdgeMargin(outer, 0), new Vector4(0, outer, 0, Outline), Color.white, Color.white, Color.white, cover, 1);
                    Add(vh, new Rect(box.xMin + gap, box.yMin + gap, box.width - 2 * gap, box.height - 2 * gap), EdgeMargin(inner, 0), new Vector4(0, inner, 0, Outline), Color.white, Color.white, Color.white, cover, 1);
                    break;
                }
                case PartKind.CueRow: Marked(vh, t, box, t.Number(Cue + "rowFramePx"), t.Number(Cue + "rowHaloPx"), 0); break;
                case PartKind.CueEnd: Marked(vh, t, box, t.Number(Cue + "endFramePx"), t.Number(Cue + "endHaloPx"), t.Number(Cue + "endFramePx")); break;
                case PartKind.GuideTab:
                {
                    var fall = t.Get("labels.ek5.tag.shadow"); float blur = t.Number("labels.ek5.tag.shadowBlurPx") / 2;
                    Add(vh, box, 3 * blur, new Vector4(0, blur, 0, Shade), fall, fall, fall, t.Number("labels.ek5.tag.shadowLinearK"), fall.a);
                    Solid(vh, box, t.Get("labels.ek5.guide.fill"));
                    break;
                }
                case PartKind.Stamp:
                {
                    var red = t.Get(K + "card.stamp.edge"); float line = t.Number(K + "card.stamp.edge.width");
                    Solid(vh, box, OnPanel(t, t.Get(K + "card.stamp.fill")));
                    Add(vh, box, Feather, new Vector4(0, line, line / 2, Outline), red, red, red, 1, 1);
                    break;
                }
            }
        }

        Color Lit(Color c) => light == 1 ? c : new Color(Mathf.Min(1, c.r * light), Mathf.Min(1, c.g * light), Mathf.Min(1, c.b * light), c.a);

        /// <summary>Sıradaki işin çerçevesi ve dışındaki hale; <paramref name="outside"/>: çerçevenin kutudan taşan kısmı.</summary>
        void Marked(VertexHelper vh, RaidTheme t, Rect box, float width, float soft, float outside)
        {
            var edge = t.Get(Cue + "edgeColor"); float k = t.Number(Cue + "linearK");
            var rim = new Rect(box.xMin - outside, box.yMin - outside, box.width + 2 * outside, box.height + 2 * outside);
            Add(vh, rim, 2.5f * soft, new Vector4(0, soft, 2, Shade), edge, edge, edge, k, t.Number(Cue + "endHaloAlpha"));
            Add(vh, rim, Feather, new Vector4(0, width, width / 2, Outline), edge, edge, edge, 1, 1);
        }

        /// <summary>Gidecek can karesi: koyu zeminde sağ aşağı ilerleyen çapraz şeritler (tasarımın 135°'si), kutunun içinde kesilir.</summary>
        void Going(VertexHelper vh, RaidTheme t, Rect box)
        {
            Solid(vh, box, t.Get(Pips + "goingBack"));
            var stripe = t.Get(Pips + "going"); float width = t.Number(Pips + "going.width"), reach = (box.width + box.height) / Mathf.Sqrt(2);
            var along = new Vector2(1, -1).normalized; var corner = new Vector2(box.xMin, box.yMax);
            for (float d = width / 2; d - width / 2 < reach; d += 2 * width) Window(vh, box, corner + d * along, new Vector2(width / 2, reach), along, stripe);
        }

        /// <summary>Döndürülmüş dörtgenin (<paramref name="centre"/>, yarım boyu <paramref name="half"/>, x ekseni <paramref name="axis"/>) kutunun içinde kalan bölümü.</summary>
        void Window(VertexHelper vh, Rect box, Vector2 centre, Vector2 half, Vector2 axis, Color c)
        {
            var v = UIVertex.simpleVert;
            v.color = color; v.uv1 = Vector4.zero; v.uv2 = new Vector4(Pack(c), Pack(c), Pack(c), 1); v.uv3 = Vector4.zero;
            var side = new Vector2(-axis.y, axis.x); int n = vh.currentVertCount;
            for (int i = 0; i < 4; i++)
            {
                var p = new Vector2(i == 0 || i == 1 ? box.xMin : box.xMax, i == 0 || i == 3 ? box.yMin : box.yMax);
                v.position = p; v.uv0 = new Vector4(Vector2.Dot(p - centre, axis), Vector2.Dot(p - centre, side), half.x, half.y);
                vh.AddVert(v);
            }
            vh.AddTriangle(n, n + 1, n + 2); vh.AddTriangle(n + 2, n + 3, n);
        }

        void Solid(VertexHelper vh, Rect box, Color c, float radius = 0, float linearK = 1) => Add(vh, box, Feather, new Vector4(radius, 0, 0, Body), c, c, c, linearK, 1);
    }
}
