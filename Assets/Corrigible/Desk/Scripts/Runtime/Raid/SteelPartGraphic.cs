using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Çelik HUD'un küçük parçaları (Ek5-E2b, E3, E4, E5a, E5b, E6a, E7, E8a, E11, E12b; PROMPT_rev6_ek4.md §6.4, PROMPT_rev6_ek5.md §3.7; tasarımın <c>th_celik.js</c> key / cell / chip / go
    /// çizimi ve <c>ui7.js</c>'in TUR paneli ile sağ üst düğmeleri): tuş başlığı, tur hücresinin durumları, kural turunun çubuğu, evre çipi, yeşil EMRİ İLET
    /// düğmesi, TELSİZ'in rozeti, SIRA'nın karesi, seçili kişi kartının diski, can kareleri, satırları ve damgası, rehberin alt çizgisi ve sekmesi, sonuç kartının damgası. Yalnız zemini çizer, yazı ayrı nesnedir (malzemesini <see cref="RaidTheme.steelText"/> seçer). Ölçü ve renkler <see cref="RaidTheme"/>'den:
    /// <c>hud.ek5.key</c>, <c>hud.ek5.cell</c>, <c>hud.ek5.chip</c>, <c>hud.ek5.go</c>, <c>hud.ek5.badge</c>, <c>hud.ek5.order</c>, <c>hud.ek5.card</c>, <c>hud.ek5.inspect</c>, <c>hud.ek5.guide</c>, <c>hud.ek5.result</c>, <c>labels.ek5</c> (sekme). Yarı saydam dolgulu parçalar (çip, kartın satırları) çelik panelin doğrudan çocuğudur: zeminleri belli olduğundan karışmış renkleriyle, opak yazılır. Panelle aynı malzeme, birlikte çizilir (<see cref="SteelGraphic"/>).
    /// </summary>
    public sealed class SteelPartGraphic : SteelGraphic
    {
        /// <summary>Serileştirilir: yeni tür yalnız sona eklenir.</summary>
        public enum PartKind
        {
            /// <summary>Tuş başlığı (L, ?, Alt, Esc…).</summary>
            Key,
            /// <summary>Yeşil düğme: EMRİ İLET, RAPORA GEÇ.</summary>
            Go,
            /// <summary>Geçmiş tur: ince gri, keskin köşeli çerçeve.</summary>
            CellPast,
            /// <summary>Şimdiki tur: açık dolu kare.</summary>
            CellCurrent,
            /// <summary>Mavi dolu kare (tasarımın here'ü: bulunulan yer).</summary>
            CellHere,
            /// <summary>Gelecek tur: mavi çerçeve.</summary>
            CellNext,
            /// <summary>Son turlar: kırmızı kesik çerçeve.</summary>
            CellLast,
            /// <summary>Son tur oynanırken: kırmızı dolu, keskin köşeli kare.</summary>
            CellCurrentLast,
            /// <summary>Evre çipi SIRA SENDE: yeşil, daire işaretli. Çipler çelik panelin doğrudan çocuğudur (dolgu panelin geçişine karışır).</summary>
            ChipYours,
            /// <summary>Evre çipi MAKİNELER: kırmızı, baklava işaretli.</summary>
            ChipMachines,
            /// <summary>Evre çipi SON TUR: kırmızı, baklava işaretli, dolgusu daha güçlü.</summary>
            ChipLast,
            /// <summary>Evre çipi BASKIN BİTTİ: gri, kare işaretli.</summary>
            ChipOver,
            /// <summary>Kuralın işlediği turun hücre altındaki çubuğu; rengi ve saydamlığı <see cref="Graphic.color"/>'dan.</summary>
            TurnMark,
            /// <summary>Okunmamış satırların rozeti: kutuyu dolduran kırmızı daire.</summary>
            Badge,
            /// <summary>SIRA düğmesinin küçük karesi: kırmızı, keskin köşeli.</summary>
            Order,
            /// <summary>SIRA'nın karesi Alt ya da düğme basılıyken: sarı.</summary>
            OrderHeld,
            /// <summary>Seçili kişinin harf diski: yeşil daire, gri çerçevesi dairenin üstünde.</summary>
            Disc,
            /// <summary>Dolu can karesi.</summary>
            Pip,
            /// <summary>Kaybedilen can karesi: kırmızı, keskin köşeli çerçeve.</summary>
            PipLost,
            /// <summary>Kaybedilen ilk can karesi: içi %35 kırmızı (tahta etiketindeki gibi). Çelik panelin doğrudan çocuğudur.</summary>
            PipWound,
            /// <summary>Kartın ayırıcı çizgisi. Çelik panelin doğrudan çocuğudur.</summary>
            Rule,
            /// <summary>Yetenek satırı; kullanılmışı da (yazısı üstü çizili). Satırlar çelik panelin doğrudan çocuğudur.</summary>
            Row,
            /// <summary>Açık kipin satırı: yeşil çerçeve ve dolgu.</summary>
            RowOn,
            /// <summary>Kullanılamayan satır: kesik çerçeve, zemin yok.</summary>
            RowOff,
            /// <summary>Kullanılmış satırın adının üstündeki çizgi.</summary>
            Strike,
            /// <summary>Kişi kartının damgası (YETİŞEMEZ, KİLİTLİ): koyu dolgu, kırmızı kesik çerçeve. Çelik panelin doğrudan çocuğudur, kendisi döner.</summary>
            Stamp,
            /// <summary>İnceleme kartında makinenin ve nesnenin dolu can karesi: kırmızı (Ek5-E6a).</summary>
            PipAi,
            /// <summary>Yeşil düğmenin üstünde Enter'in keskin köşeli çerçevesi (Ek5-E7). <see cref="Go"/> parçasının doğrudan çocuğudur.</summary>
            GoKey,
            /// <summary>Rehber notunun eylemlerinin alt çizgisi; rengi <see cref="Graphic.color"/>'dan (Ek5-E8a).</summary>
            Underline,
            /// <summary>Rehberin HUD hedefindeki sarı sekmesi: keskin köşeli, gölgeli; tahtanın sekmesinin aynısı (Ek5-E8a).</summary>
            GuideTab,
            /// <summary>Olay şeridinin baklavası: kutusunun karesi ortasında 45° döner; rengi <see cref="Graphic.color"/>'dan (Ek5-E11).</summary>
            EventMark,
            /// <summary>Sonuç kartının damgası: iç içe iki düz çerçeve, dolgusuz; rengi <see cref="Graphic.color"/>'dan (Ek5-E12b).</summary>
            ResultStamp,
            /// <summary>Sıradaki işin satırı (SonSalter_IlkSaatler §2): amber dolgu, çerçeve ve soldaki şerit; alfası <see cref="Graphic.color"/>'dan.</summary>
            CueRow,
            /// <summary>Sıradaki iş EMRİ İLET: düğmenin dışında amber çerçeve ve hale, dolgu yok; alfası <see cref="Graphic.color"/>'dan.</summary>
            CueEnd,
        }

        const string KeyCap = "hud.ek5.key.", Cell = "hud.ek5.cell.", Chip = "hud.ek5.chip.", Button = "hud.ek5.go.", Round = "hud.ek5.badge.", Square = "hud.ek5.order.", Panel = "hud.ek5.panel.", Card = "hud.ek5.card.", Result = "hud.ek5.result.stamp.", Cue = "hud.ek5.cue.";

        [SerializeField] PartKind kind;

        public PartKind Kind { get => kind; set { if (kind == value) return; kind = value; SetVerticesDirty(); } }

        protected override void Draw(VertexHelper vh, RaidTheme t, Rect box)
        {
            switch (kind)
            {
                case PartKind.Key:
                    var cap = t.Get(KeyCap + "fill");
                    Framed(vh, t, box, KeyCap, cap, cap);
                    break;
                case PartKind.Go:
                    // Parıltı gölgenin şekli, başka renkte ve zeminden açık (shader'da ayrı karışım)
                    var glow = t.Get(Button + "glow"); float sigma = t.Number(Button + "glowBlurPx") / 2;
                    Add(vh, box, 3 * sigma, new Vector4(t.Number(Button + "radiusPx"), sigma, 1, Shade), glow, glow, glow, t.Number(Button + "glowLinearK"), glow.a);
                    Framed(vh, t, box, Button, t.Get(Button + "fill.top"), t.Get(Button + "fill.bottom"));
                    AddScrews(vh, t, box, t.Get(Button + "screw.color"), t.Number(Button + "screw.linearK"));
                    break;
                case PartKind.GoKey:
                    var dark = Ground(t, Button, box.center.y, t.Get(Button + "enter.edge")); float pen = t.Number(Button + "enter.edgeWidthPx");
                    Add(vh, box, EdgeMargin(pen, 0), new Vector4(0, pen, 0, Outline), dark, dark, dark, t.Number(Button + "enter.linearK"), 1);
                    break;
                case PartKind.CellPast: Line(vh, t, box, "past", 0, default); break;
                case PartKind.CellNext: Line(vh, t, box, "next", t.Number(Cell + "radiusPx"), default); break;
                case PartKind.CellLast: Line(vh, t, box, "last", t.Number(Cell + "radiusPx"), new Vector4(0, t.Number(Cell + "dashPx[0]"), t.Number(Cell + "dashPx[1]"), 0)); break;
                case PartKind.CellCurrent: Fill(vh, t, box, "current", t.Number(Cell + "radiusPx")); break;
                case PartKind.CellHere: Fill(vh, t, box, "here", t.Number(Cell + "radiusPx")); break;
                case PartKind.CellCurrentLast: Fill(vh, t, box, "currentLast", 0); break;
                case PartKind.ChipYours: Phase(vh, t, box, "yours", 0.5f, 0); break;
                case PartKind.ChipMachines: Phase(vh, t, box, "machines", 0, 45); break;
                case PartKind.ChipLast: Phase(vh, t, box, "last", 0, 45); break;
                case PartKind.ChipOver: Phase(vh, t, box, "over", 0, 0); break;
                case PartKind.TurnMark: Solid(vh, box, Color.white, 0, t.Number(Cell + "markLinearK")); break;
                case PartKind.Badge: Solid(vh, box, t.Get(Round + "fill"), box.height / 2, t.Number(Round + "linearK")); break;
                case PartKind.Order: Solid(vh, box, t.Get(Square + "fill"), 0, t.Number(Cell + "linearK")); break;
                case PartKind.OrderHeld: Solid(vh, box, t.Get(Square + "held"), 0, t.Number(Cell + "linearK")); break;
                case PartKind.Disc:
                    var disc = t.Get(Card + "disc.fill"); float ring = t.Number(Card + "disc.edge.width");
                    Add(vh, box, EdgeMargin(ring, 0), new Vector4(box.height / 2, ring, 0, Body), disc, disc, t.Get(Card + "disc.edge"), t.Number(Card + "disc.linearK"), 1);
                    break;
                case PartKind.Pip: Solid(vh, box, t.Get(Card + "pips.full"), 0, t.Number(Card + "pips.linearK")); break;
                case PartKind.PipAi: Solid(vh, box, t.Get("hud.ek5.inspect.health.pips.full"), 0, t.Number(Card + "pips.linearK")); break;
                case PartKind.PipLost: Lost(vh, t, box); break;
                case PartKind.PipWound: Solid(vh, box, Ground(t, box.center.y, t.Get(Card + "pips.wound")), 0, 1); Lost(vh, t, box); break;
                case PartKind.Rule: Solid(vh, box, Ground(t, box.center.y, t.Get(Card + "rule.color")), 0, t.Number(Card + "rule.linearK")); break;
                case PartKind.Row: Filled(vh, t, box, Card + "row.", t.Number(Card + "row.edgeWidthPx"), Ground(t, box.center.y, t.Get(Card + "row.fill"), t.Get(Card + "row.edge"))); break;
                case PartKind.RowOn: Filled(vh, t, box, Card + "row.on.", t.Number(Card + "row.on.edge.width"), t.Get(Card + "row.on.edge")); break;
                case PartKind.RowOff:
                    var dashes = Ground(t, box.center.y, t.Get(Card + "row.off.edge"));
                    Add(vh, box, Feather, new Vector4(t.Number(Card + "row.radiusPx"), t.Number(Card + "row.off.edgeWidthPx"), t.Number(Card + "row.off.edgePathInsetPx"), Outline), dashes, dashes, dashes,
                        t.Number(Card + "row.off.edgeLinearK"), 1, new Vector4(0, t.Number(Card + "row.off.dashPx[0]"), t.Number(Card + "row.off.dashPx[1]"), 0));
                    break;
                case PartKind.Strike: Solid(vh, box, t.Get("hud.ek5.ink.off"), 0, t.Number(Card + "row.strike.linearK")); break;
                case PartKind.Underline: Solid(vh, box, Color.white, 0, t.Number("hud.ek5.guide.action.line.linearK")); break;
                case PartKind.EventMark: Add(vh, box, Feather, new Vector4(0, 0, 0, Body), Color.white, Color.white, Color.white, t.Number(Chip + "markLinearK"), 1, default, 45); break;
                case PartKind.ResultStamp:
                    float outer = t.Number(Result + "edgeWidthPx"), inner = t.Number(Result + "innerEdgeWidthPx"), gap = t.Number(Result + "innerInsetPx"), cover = t.Number(Result + "linearK");
                    Add(vh, box, EdgeMargin(outer, 0), new Vector4(0, outer, 0, Outline), Color.white, Color.white, Color.white, cover, 1);
                    Add(vh, new Rect(box.xMin + gap, box.yMin + gap, box.width - 2 * gap, box.height - 2 * gap), EdgeMargin(inner, 0), new Vector4(0, inner, 0, Outline), Color.white, Color.white, Color.white, cover, 1);
                    break;
                case PartKind.CueRow:
                {
                    Color fill = t.Get(Cue + "color"), edge = t.Get(Cue + "edgeColor");
                    float w = t.Number(Cue + "rowFramePx"), bar = t.Number(Cue + "rowBarPx"), r = t.Number(Card + "row.radiusPx"), k = t.Number(Cue + "linearK");
                    Add(vh, box, Feather, new Vector4(r, 0, 0, Body), fill, fill, fill, k, t.Number(Cue + "fillAlpha"));
                    Add(vh, box, Feather, new Vector4(r, w, w / 2, Outline), edge, edge, edge, k, 1);
                    // Şerit çerçevenin bittiği yerden başlar: üst üste binip iki kat koyulaşmasın
                    Solid(vh, new Rect(box.xMin + w, box.yMin + w, bar - w, box.height - 2 * w), edge, 0, k);
                    break;
                }
                case PartKind.CueEnd:
                {
                    var edge = t.Get(Cue + "edgeColor");
                    float w = t.Number(Cue + "endFramePx"), soft = t.Number(Cue + "endHaloPx"), r = t.Number(Button + "radiusPx"), k = t.Number(Cue + "linearK");
                    var rim = new Rect(box.xMin - w, box.yMin - w, box.width + 2 * w, box.height + 2 * w);
                    Add(vh, rim, 2.5f * soft, new Vector4(r + w, soft, 2, Shade), edge, edge, edge, k, t.Number(Cue + "endHaloAlpha"));
                    Add(vh, box, EdgeMargin(w, -w / 2), new Vector4(r + w / 2, w, -w / 2, Outline), edge, edge, edge, k, 1);
                    break;
                }
                case PartKind.GuideTab:
                    var fall = t.Get("labels.ek5.tag.shadow"); float blur = t.Number("labels.ek5.tag.shadowBlurPx") / 2;
                    Add(vh, box, 3 * blur, new Vector4(0, blur, 0, Shade), fall, fall, fall, t.Number("labels.ek5.tag.shadowLinearK"), fall.a);
                    Solid(vh, box, t.Get("labels.ek5.guide.fill"), 0, 1);
                    break;
                case PartKind.Stamp:
                    Solid(vh, box, Ground(t, box.center.y, t.Get(Card + "stamp.fill")), 0, 1);
                    var red = t.Get(Card + "stamp.edge"); float line = t.Number(Card + "stamp.edge.width");
                    Add(vh, box, EdgeMargin(line, 0), new Vector4(0, line, 0, Outline), red, red, red, t.Number(Card + "stamp.linearK"), 1,
                        new Vector4(0, t.Number(Card + "stamp.dashPx[0]"), t.Number(Card + "stamp.dashPx[1]"), 0));
                    break;
            }
        }

        /// <summary>Altındaki çelik panelin (üst nesne) <paramref name="y"/> yerel yerindeki rengi, sırayla yarı saydam renklerle karışmış.</summary>
        Color Ground(RaidTheme t, float y, params Color[] over) => Ground(t, Panel, y, over);

        /// <summary>Üst nesnenin geçişi <paramref name="key"/>'in dolgusuysa (yeşil düğme).</summary>
        Color Ground(RaidTheme t, string key, float y, params Color[] over)
        {
            Color c = t.Get(key + "fill.top");
            if (rectTransform.parent is RectTransform panel && panel.rect.height > 0)
                c = Color.Lerp(c, t.Get(key + "fill.bottom"), (panel.rect.yMax - rectTransform.localPosition.y - y) / panel.rect.height);
            foreach (var ink in over) c = Over(c, ink);
            return c;
        }

        /// <summary>Kartın satırı: yarı saydam dolgu ve çerçevesi (yolu kutunun içinde).</summary>
        void Filled(VertexHelper vh, RaidTheme t, Rect box, string key, float edge, Color ink)
        {
            float inset = t.Number(key + "edgePathInsetPx"); var fill = t.Get(key + "fill");
            Add(vh, box, EdgeMargin(edge, inset), new Vector4(t.Number(Card + "row.radiusPx"), edge, inset, Body), Ground(t, box.yMax, fill), Ground(t, box.yMin, fill), ink, t.Number(key + "edgeLinearK"), 1);
        }

        /// <summary>Kaybedilen can karesinin çerçevesi karenin içinde (hud.js rect: yolu yarım çizgi içeride).</summary>
        void Lost(VertexHelper vh, RaidTheme t, Rect box)
        {
            var red = t.Get(Card + "pips.lost"); float width = t.Number(Card + "pips.lost.width");
            Add(vh, box, Feather, new Vector4(0, width, width / 2, Outline), red, red, red, t.Number(Card + "pips.linearK"), 1);
        }

        /// <summary>Dolgu ve çerçevesi (tuş başlığı, düğme): çerçevenin yolu kutunun <c>edgePathInsetPx</c> içinde.</summary>
        void Framed(VertexHelper vh, RaidTheme t, Rect box, string key, Color top, Color bottom)
        {
            float edge = t.Number(key + "edge.width"), inset = t.Number(key + "edgePathInsetPx");
            Add(vh, box, EdgeMargin(edge, inset), new Vector4(t.Number(key + "radiusPx"), edge, inset, Body), top, bottom, t.Get(key + "edge"), t.Number(key + "edgeLinearK"), 1);
        }

        /// <summary>
        /// Evre çipi: yarı saydam dolgu, çerçeve ve solda işaret (<paramref name="round"/>: köşe yarıçapı ÷ boy, ,5 daire). Dolgunun zemini belli
        /// olduğundan (üst nesnenin çelik geçişi) karışmış rengiyle, opak yazılır.
        /// </summary>
        void Phase(VertexHelper vh, RaidTheme t, Rect box, string state, float round, float turnDeg)
        {
            Color ink = t.Get(Chip + state + ".ink"), fill = t.Get(Chip + state + ".fill");
            float edge = t.Number(Chip + "edgeWidthPx"), inset = t.Number(Chip + "edgePathInsetPx");
            Add(vh, box, EdgeMargin(edge, inset), new Vector4(t.Number(Chip + "radiusPx"), edge, inset, Body), Ground(t, box.yMax, fill), Ground(t, box.yMin, fill), ink, t.Number(Chip + "edgeLinearK"), 1);
            float size = t.Number(Chip + "markPx");
            var mark = new Rect(box.xMin + t.Number(Chip + "markXPx") - size / 2, box.yMax - t.Number(Chip + "markYPx") - size / 2, size, size);
            Add(vh, mark, Feather, new Vector4(round * size, 0, 0, Body), ink, ink, ink, t.Number(Chip + "markLinearK"), 1, default, turnDeg);
        }

        /// <summary>Çerçevesiz dolu hücre.</summary>
        void Fill(VertexHelper vh, RaidTheme t, Rect box, string state, float radius) => Solid(vh, box, t.Get(Cell + state), radius, t.Number(Cell + "linearK"));

        void Solid(VertexHelper vh, Rect box, Color c, float radius, float linearK) => Add(vh, box, Feather, new Vector4(radius, 0, 0, Body), c, c, c, linearK, 1);

        /// <summary>Dolgusuz hücre: çizginin dışı kutunun kenarında. <paramref name="dash"/> boşsa düz çizgi.</summary>
        void Line(VertexHelper vh, RaidTheme t, Rect box, string state, float radius, Vector4 dash)
        {
            float width = t.Number(Cell + state + ".width"); var c = t.Get(Cell + state);
            Add(vh, box, Feather, new Vector4(radius, width, width / 2, Outline), c, c, c, t.Number(Cell + "linearK"), 1, dash);
        }
    }
}
