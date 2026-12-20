using System;
using System.Collections.Generic;
using Corrigible.Game.Raid;
using UnityEngine;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Şart stillerini RaidTheme'in <c>rules.*</c> dalından kurar (Rev6 Aşama 1; PROMPT.md: “Kodda şart renkleri ve desenleri yalnız
    /// rules.*'tan okunur”) ve tahtaya verir (<see cref="RaidBoard3D.RuleStyles"/>; <see cref="RaidDataSource"/> bağlar). Game
    /// assembly'si temayı göremediği için stil düz veridir (<see cref="RaidRuleStyle"/>).
    /// <para>Okunan anahtarlar: <c>rules.family.&lt;aile&gt;.{ink, mark, fill, chip, chipBg, chipStroke, chipText, ui, uiMark, uiBg,
    /// text, sh}</c>, <c>rules.&lt;kural&gt;.{family, pattern, glyph, next, flicker}</c>, <c>rules.firtina.float.{family, path, land, hit}</c>,
    /// <c>rules.state.&lt;hâl&gt;.*</c>, <c>rules.marks.texture.*</c> (şart işareti dokusu, Ek5-G4a), <c>rules.{arrow, arc, turn, edgeArrow, damage, label}</c> (ekran katmanı, Ek5-G6; <see cref="Screen"/>) ve iki öneri anahtarı (yerel, <c>_local_rev6a1</c>): <c>rules.options.family</c> ("families":
    /// üç şerit; "move": bütün kurallar hareket moru) ve <c>rules.state.event.flicker</c> ("ink": olay şerit mürekkebiyle titrer;
    /// "red": kırmızı). Oyun metinleri (label, card, wait, countdown …) okunmaz: metin Core'dan Loc ile gelir.</para>
    /// <para>Kuralın aile mürekkebi temada yoksa (içe aktarılmamış tema) stil null'dur ve tahta eski renklere düşer.</para>
    /// </summary>
    public sealed class RaidRuleStyles : IRaidRuleStyles
    {
        /// <summary>Hâllerin adları (rules.state.*; turnStrip HUD'undur, burada yok).</summary>
        public static readonly string[] StateNames = { "perm", "next", "event", "land", "flat", "thin", "solid", "preview", "belt", "beltStop", "edge" };
        /// <summary>Ailenin renk rolleri (rules.family.&lt;aile&gt;.*).</summary>
        public static readonly string[] ColorRoles = { "ink", "mark", "fill", "chip", "chipBg", "chipStroke", "chipText", "ui", "uiMark", "uiBg", "text", "sh" };
        /// <summary>Öneri kapalıyken (rules.options.family = "move") bütün kuralların okuduğu aile.</summary>
        public const string MoveFamily = "move";

        readonly Func<string, Color?> color;
        readonly Func<string, float?> number;
        readonly Func<string, string> text;
        readonly Dictionary<string, RaidRuleStyle> cache = new Dictionary<string, RaidRuleStyle>();
        Dictionary<string, RaidRuleStyle.StateStyle> states;
        RaidRuleStyle.MarkTextureStyle markTexture;
        bool markTextureRead;

        /// <summary>Tema okuyucularıyla (testler bir anahtarı değiştirmek için sarar).</summary>
        public RaidRuleStyles(Func<string, Color?> color, Func<string, float?> number, Func<string, string> text)
        {
            this.color = color ?? (_ => null);
            this.number = number ?? (_ => null);
            this.text = text ?? (_ => null);
        }

        /// <summary>Temanın okuyucularıyla; tema yoksa null.</summary>
        public static RaidRuleStyles From(RaidTheme theme) => theme == null ? null : new RaidRuleStyles(
            k => theme.TryGet(k, out var c) ? c : (Color?)null,
            k => theme.TryNumber(k, out var v) ? v : (float?)null,
            k => theme.TryText(k, out var s) ? s : null);

        static RaidTheme activeTheme;
        static RaidRuleStyles active;
        /// <summary>Etkin temanın (<see cref="RaidTheme.Active"/>) stilleri; tema değişince yeniden kurulur. Tema yoksa null.</summary>
        public static RaidRuleStyles Active
        {
            get
            {
                var theme = RaidTheme.Active;
                if (theme != activeTheme || (active == null && theme != null)) { activeTheme = theme; active = From(theme); }
                return active;
            }
        }

        /// <summary>Tahtaya verilen canlı kaynak: her çağrıda etkin temanın stilleri (tema sonradan yüklense de).</summary>
        public static readonly IRaidRuleStyles Live = new LiveSource();

        sealed class LiveSource : IRaidRuleStyles
        {
            public RaidRuleStyle For(string ruleKey) => Active?.For(ruleKey);
        }

        /// <summary>Önbelleği boşaltır (tema yeniden içe aktarılınca).</summary>
        public void Invalidate() { cache.Clear(); states = null; markTexture = null; markTextureRead = false; screen = default; screenRead = false; }

        /// <summary>Etkin temanın önbelleğini boşaltır.</summary>
        public static void InvalidateActive() { active?.Invalidate(); activeTheme = null; active = null; }

        /// <summary>Öneri açık mı: rules.options.family "move" (ya da 0) değilse üç şerit.</summary>
        public bool FamiliesOn
        {
            get
            {
                var v = text("rules.options.family");
                if (!string.IsNullOrEmpty(v)) return v != MoveFamily;
                return number("rules.options.family") is not float n || n != 0;
            }
        }

        /// <summary>Olay hâlinin titremesi şerit mürekkebiyle mi (rules.state.event.flicker; yoksa "ink").</summary>
        public bool EventFlickerInk => text("rules.state.event.flicker") != "red";

        /// <summary>Kuralın okuduğu aile: öneri kapalıyken hep "move".</summary>
        public string FamilyOf(string ruleKey)
        {
            if (!FamiliesOn) return MoveFamily;
            var fam = text("rules." + ruleKey + ".family");
            return string.IsNullOrEmpty(fam) ? MoveFamily : fam;
        }

        /// <summary>Ailenin rengi (rules.family.&lt;aile&gt;.&lt;rol&gt;); yoksa null.</summary>
        public Color? FamilyColor(string family, string role) => color("rules.family." + family + "." + role);

        public RaidRuleStyle For(string ruleKey)
        {
            if (string.IsNullOrEmpty(ruleKey)) return null;
            if (cache.TryGetValue(ruleKey, out var cached)) return cached;
            var style = Build(ruleKey);
            cache[ruleKey] = style;
            return style;
        }

        RaidRuleStyle Build(string ruleKey)
        {
            if (Array.IndexOf(RaidRuleStyle.RuleKeys, ruleKey) < 0) return null;
            var style = Colored(FamilyOf(ruleKey));
            if (style == null) return null;
            string P(string leaf) => "rules." + ruleKey + "." + leaf;
            style.Key = ruleKey;
            style.Pattern = text(P("pattern")) ?? "";
            style.Glyph = text(P("glyph")) ?? "";
            style.Next = text(P("next")) ?? "";
            style.Flicker = Flag(P("flicker"), true);
            style.EveryTurn = Flag(P("everyTurn"), false);
            var floatFamily = text(P("float.family"));
            if (!string.IsNullOrEmpty(floatFamily))
            {
                style.Float = Colored(FamiliesOn ? floatFamily : MoveFamily);
                if (style.Float != null) style.Float.Key = ruleKey + ".float";
                style.FloatPath = text(P("float.path")) ?? "";
                style.FloatLand = text(P("float.land")) ?? "";
                style.FloatHit = text(P("float.hit")) ?? "";
            }
            return style;
        }

        /// <summary>Ailenin renkleri ve ortak hâllerle stil; ailenin mürekkebi yoksa null.</summary>
        RaidRuleStyle Colored(string family)
        {
            if (FamilyColor(family, "ink") is not Color ink) return null;
            Color C(string role, Color fallback) => FamilyColor(family, role) ?? fallback;
            return new RaidRuleStyle
            {
                Family = family,
                Ink = ink,
                Mark = C("mark", ink),
                Fill = C("fill", ink),
                Chip = C("chip", ink),
                ChipBg = C("chipBg", ink),
                ChipStroke = C("chipStroke", ink),
                ChipText = C("chipText", Color.white),
                Ui = C("ui", ink),
                UiMark = C("uiMark", ink),
                UiBg = C("uiBg", ink),
                DamageText = C("text", Color.white),
                Glow = C("sh", Color.clear),
                EventFlickerInk = EventFlickerInk,
                States = States(),
                MarkTexture = MarkTexture(),
                Arrow = Screen().arrow,
                Arc = Screen().arc,
                Turn = Screen().turn,
                EdgeArrow = Screen().edge,
                Damage = Screen().damage,
                Label = Screen().label,
            };
        }

        (RaidRuleStyle.PathStyle arrow, RaidRuleStyle.PathStyle arc, RaidRuleStyle.PathStyle turn, RaidRuleStyle.EdgeArrowStyle edge,
            RaidRuleStyle.DamageStyle damage, RaidRuleStyle.LabelStyle label) screen;
        bool screenRead;

        /// <summary>
        /// Ek5-G6 · ekran katmanının ölçüleri (<c>rules.arrow</c>, <c>rules.arc</c>, <c>rules.turn</c>, <c>rules.edgeArrow</c>,
        /// <c>rules.damage</c>, <c>rules.label</c>; bütün kurallar için ortak). Kodda yedek değer yok (G3a'nın kuralı): bir nesnenin gerekli
        /// yapraklarından biri okunmazsa o nesne null, tahta o çizimi 3B'de bırakır (eski yol). İsteğe bağlı olanlar: kesik (dashPx; yoksa düz),
        /// uç yönünün geriliği (headBack; yoksa 1, düz ok), yayın ölçüleri (yalnız turn).
        /// </summary>
        public (RaidRuleStyle.PathStyle arrow, RaidRuleStyle.PathStyle arc, RaidRuleStyle.PathStyle turn, RaidRuleStyle.EdgeArrowStyle edge,
            RaidRuleStyle.DamageStyle damage, RaidRuleStyle.LabelStyle label) Screen()
        {
            if (screenRead) return screen;
            screenRead = true;
            screen = (Path("arrow"), Path("arc"), Path("turn"), EdgeArrow(), DamageBox(), RuleLabel());
            return screen;
        }

        /// <summary>Ekran katmanının düğümleri (rules.*).</summary>
        public const string ArrowRoot = "rules.arrow.", ArcRoot = "rules.arc.", TurnRoot = "rules.turn.", EdgeArrowRoot = "rules.edgeArrow.",
            DamageRoot = "rules.damage.", LabelRoot = "rules.label.";

        /// <summary>Okun, kavisin ve yayın ortak yaprakları (gerekli): yükseklik, altlık (kalınlık, renk, alfa), çizgi, iki katlı uç.</summary>
        public static readonly string[] RequiredPathLeaves = { "height", "under.width", "underAlpha", "linePx", "headPx[0]", "headPx[1]", "headLeadPx[0]", "headLeadPx[1]" };

        RaidRuleStyle.PathStyle Path(string node)
        {
            string R(string leaf) => "rules." + node + "." + leaf;
            bool missing = false;
            float N(string leaf) { if (number(R(leaf)) is float v) return v; missing = true; return 0; }
            float? Opt(string leaf) => number(R(leaf));
            var under = color(R("under"));
            var p = new RaidRuleStyle.PathStyle
            {
                Height = N("height"),
                UnderPixels = N("under.width"),
                LinePixels = N("linePx"),
                HeadPixels = new Vector2(N("headPx[0]"), N("headPx[1]")),
                HeadLead = new Vector2(N("headLeadPx[0]"), N("headLeadPx[1]")),
                DashOn = Opt("dashPx[0]") ?? 0,
                DashOff = Opt("dashPx[1]") ?? 0,
                HeadBack = Mathf.Max(1, Mathf.RoundToInt(Opt("headBack") ?? 1)),
            };
            float alpha = N("underAlpha");
            if (under is Color u) p.Under = new Color(u.r, u.g, u.b, u.a * alpha); else missing = true;
            switch (node)
            {
                case "arrow": p.TrimStart = N("trimStartPx"); p.TrimEnd = N("trimEndPx"); break;
                case "arc": p.CurvePixels = N("curvePx"); p.Segments = Mathf.RoundToInt(N("segments")); break;
                case "turn": p.Radius = N("radiusUnits"); p.Inset = N("insetRad"); p.Segments = Mathf.RoundToInt(N("segments")); break;
            }
            return missing ? null : p;
        }

        RaidRuleStyle.EdgeArrowStyle EdgeArrow()
        {
            bool missing = false;
            float N(string leaf) { if (number(EdgeArrowRoot + leaf) is float v) return v; missing = true; return 0; }
            var outline = color(EdgeArrowRoot + "outline");
            var e = new RaidRuleStyle.EdgeArrowStyle
            {
                Offset = N("offsetUnits"), Length = N("lengthUnits"), Height = N("height"),
                HalfWidth = N("halfWidthPx"), HalfHeight = N("halfHeightPx"), Thickness = N("thicknessPx"), OutlinePixels = N("outline.width"),
                Outline = outline.GetValueOrDefault(),
            };
            return missing || outline == null ? null : e;
        }

        RaidRuleStyle.DamageStyle DamageBox()
        {
            bool missing = false;
            float N(string leaf) { if (number(DamageRoot + leaf) is float v) return v; missing = true; return 0; }
            var d = new RaidRuleStyle.DamageStyle
            {
                Height = N("heightPx"), Pad = N("padPx"), EdgePixels = N("edgePx"), EdgeInset = N("edgePathInsetPx"), FontPixels = N("fontPx"),
                Baseline = N("baselinePx"), Lift = N("liftPx"), GlowBlur = N("glowBlurPx"),
                GlowLinearKLight = N("glowLinearK.light"), GlowLinearKMid = N("glowLinearK.mid"), GlowLinearKDark = N("glowLinearK.dark"),
                AnchorHeight = N("anchorHeight"), HitHeight = N("hitHeight"),
                Offset = new Vector2(N("offsetPx[0]"), N("offsetPx[1]")), HitOffset = new Vector2(N("hitOffsetPx[0]"), N("hitOffsetPx[1]")),
                TopOffset = new Vector2(N("topOffsetPx[0]"), N("topOffsetPx[1]")), HitBelowOffset = new Vector2(N("hitBelowOffsetPx[0]"), N("hitBelowOffsetPx[1]")),
            };
            // Ek5-G7 düzeltmesi: çok koyu zeminli nesneler (isteğe bağlı liste; yoksa boş, düğüm kapanmaz)
            string[] Names(string leaf)
            {
                var names = new List<string>();
                for (int i = 0; text(DamageRoot + leaf + "[" + i + "]") is string k && k.Length > 0; i++) names.Add(k);
                return names.ToArray();
            }
            d.DarkObjects = Names("darkObjects");
            // Ek5-I4a: kutusu künye sırasında duran kurallar (aynı yolla; yoksa hepsi gövde sırasında)
            d.TopRules = Names("topRules");
            return missing ? null : d;
        }

        RaidRuleStyle.LabelStyle RuleLabel()
        {
            bool missing = false;
            float N(string leaf) { if (number(LabelRoot + leaf) is float v) return v; missing = true; return 0; }
            var l = new RaidRuleStyle.LabelStyle { EdgePixels = N("edgePx"), EdgeInset = N("edgePathInsetPx"), ShadowAlpha = N("shadowAlpha") };
            // Ek5-G6 düzeltmesi: çapadan kayma isteğe bağlı (yoksa ortada)
            l.Offset = new Vector2(number(LabelRoot + "offsetPx[0]") ?? 0, number(LabelRoot + "offsetPx[1]") ?? 0);
            // Ek5-I4b: DÜŞER'in yeri (biri yoksa null, yazı hayaletin karesinde)
            if (number(LabelRoot + "fall.outU") is float far && number(LabelRoot + "fall.heightU") is float high
                && number(LabelRoot + "fall.offsetPx[0]") is float right && number(LabelRoot + "fall.offsetPx[1]") is float down)
                l.Fall = new RaidRuleStyle.FallStyle { Out = far, Height = high, Offset = new Vector2(right, down) };
            return missing ? null : l;
        }

        /// <summary>
        /// Şart işareti dokusunun ölçüleri (<c>rules.marks.texture</c>, Ek5-G4a; bütün kurallar için tek nesne). Kodda yedek değer yok
        /// (G3a'nın kuralı: eksik anahtar özelliği kapatır): <see cref="RequiredMarkTextureKeys"/>'ten biri bile okunmazsa null, doku
        /// üretilmez, tahta vektör çizime düşer. İsteğe bağlı olanlar yalnız tokendan tokena düşer: hâlin çizgisi (lineWidthPx.&lt;hâl&gt;
        /// yoksa lineWidthPx.default), taraması (hatch.&lt;hâl&gt;.widthPx yoksa taranmaz) ve tarama alfası (yoksa rules.state.&lt;hâl&gt;.hatch).
        /// </summary>
        public RaidRuleStyle.MarkTextureStyle MarkTexture()
        {
            if (markTextureRead) return markTexture;
            markTextureRead = true;
            bool missing = false;
            float Num(string key)
            {
                if (number(key) is float v) return v;
                missing = true;
                return 0;
            }
            float N(string leaf) => Num(MarkTextureRoot + leaf);
            float[] Rows(string leaf)
            {
                var rows = new List<float>();
                while (number(MarkTextureRoot + leaf + "[" + rows.Count + "]") is float v) rows.Add(v);
                if (rows.Count == 0) missing = true;
                return rows.ToArray();
            }
            var disc = color(MarkTextureRoot + "icon.disc.color");
            var m = new RaidRuleStyle.MarkTextureStyle
            {
                PxPerUnit = Mathf.RoundToInt(Num(PxPerUnitKey)),
                Supersample = Mathf.Clamp(Mathf.RoundToInt(N("supersample")), 1, 8),
                DefaultLineWidthPx = N("lineWidthPx.default"),
                InsetPx = N("insetPx"),
                InnerInsetPx = N("inner.insetPx"),
                InnerWidthPx = N("inner.widthPx"),
                HatchSpacingPx = N("hatch.spacingPx"),
                HatchClipPx = N("hatch.clipPx"),
                IconSizeOfTile = N("icon.sizeOfTile"),
                IconStrokeOfIcon = N("icon.strokeOfIcon"),
                DiscRadiusOfTile = N("icon.disc.radiusOfTile"),
                DiscOpacity = N("icon.disc.opacity"),
                DiscColor = disc.GetValueOrDefault(),
                LetterSizeOfIcon = N("letter.sizeOfIcon"),
                LetterDyOfIcon = N("letter.dyOfIcon"),
                LetterMiddleEm = N("letter.middleEm"),
                PatternMarginOfTile = N("pattern.marginOfTile"),
                PatternAlpha = N("pattern.alpha"),
                PatternNextAlpha = N("pattern.nextAlpha"),
                PatternLineOfTile = N("pattern.lineOfTile"),
                WaveRows = Rows("pattern.wave.rows"),
                WaveAmplitudeOfTile = N("pattern.wave.amplitudeOfTile"),
                WaveCyclesPerTile = N("pattern.wave.cyclesPerTile"),
                WaveStepPx = N("pattern.wave.stepPx"),
                LineRows = Rows("pattern.lines.rows"),
                DotSpacingOfTile = N("pattern.dots.spacingOfTile"),
                DotRadiusOfTile = N("pattern.dots.radiusOfTile"),
            };
            if (missing || disc == null || m.PxPerUnit <= 0) return markTexture = null;
            var all = States();
            foreach (var name in StateNames)
            {
                if (number(MarkTextureRoot + "lineWidthPx." + name) is float lw) m.LineWidthPx[name] = lw;
                if (number(MarkTextureRoot + "hatch." + name + ".widthPx") is not float hw) continue;
                m.HatchWidthPx[name] = hw;
                m.HatchAlpha[name] = number(MarkTextureRoot + "hatch." + name + ".alpha") ?? all[name].HatchAlpha;
            }
            return markTexture = m;
        }

        /// <summary>Şart işareti dokusunun düğümü ve karenin piksel sayısı (rules.marks).</summary>
        public const string MarkTextureRoot = "rules.marks.texture.", PxPerUnitKey = "rules.marks.texturePxPerUnit";

        /// <summary>
        /// <see cref="MarkTexture"/>'in gerekli anahtarları (tam yol; dizilerde ilk öğe, renkte <c>icon.disc.color</c>): biri yoksa ölçü
        /// nesnesi null. Testler her birini tek tek gizleyerek sınar.
        /// </summary>
        public static readonly string[] RequiredMarkTextureKeys =
        {
            PxPerUnitKey,
            MarkTextureRoot + "supersample", MarkTextureRoot + "lineWidthPx.default", MarkTextureRoot + "insetPx",
            MarkTextureRoot + "inner.insetPx", MarkTextureRoot + "inner.widthPx", MarkTextureRoot + "hatch.spacingPx", MarkTextureRoot + "hatch.clipPx",
            MarkTextureRoot + "icon.sizeOfTile", MarkTextureRoot + "icon.strokeOfIcon", MarkTextureRoot + "icon.disc.radiusOfTile",
            MarkTextureRoot + "icon.disc.opacity", MarkTextureRoot + "icon.disc.color",
            MarkTextureRoot + "letter.sizeOfIcon", MarkTextureRoot + "letter.dyOfIcon", MarkTextureRoot + "letter.middleEm",
            MarkTextureRoot + "pattern.marginOfTile", MarkTextureRoot + "pattern.alpha", MarkTextureRoot + "pattern.nextAlpha",
            MarkTextureRoot + "pattern.lineOfTile", MarkTextureRoot + "pattern.wave.rows[0]", MarkTextureRoot + "pattern.wave.amplitudeOfTile",
            MarkTextureRoot + "pattern.wave.cyclesPerTile", MarkTextureRoot + "pattern.wave.stepPx", MarkTextureRoot + "pattern.lines.rows[0]",
            MarkTextureRoot + "pattern.dots.spacingOfTile", MarkTextureRoot + "pattern.dots.radiusOfTile",
        };

        Dictionary<string, RaidRuleStyle.StateStyle> States()
        {
            if (states != null) return states;
            states = new Dictionary<string, RaidRuleStyle.StateStyle>();
            foreach (var name in StateNames)
            {
                string P(string leaf) => "rules.state." + name + "." + leaf;
                var hatch = text(P("hatch"));
                states[name] = new RaidRuleStyle.StateStyle
                {
                    Frame = text(P("frame")) ?? "single",
                    Fill = number(P("fill")) ?? 0,
                    FrameUnits = number(P("frameUnits")) ?? 0,
                    InnerInsetUnits = number(P("innerInsetUnits")) ?? 0,
                    DashOn = number(P("dashUnits[0]")) ?? 0,
                    DashOff = number(P("dashUnits[1]")) ?? 0,
                    Hatch = hatch ?? "",
                    HatchAlpha = number(P("hatch")) ?? 0,
                    Chip = text(P("chip")) ?? "",
                    Flicker = Flag(P("flicker"), true),
                    Line = text(P("line")) ?? "ink",
                    Chevron = Chevron(name),
                    Stripe = number(P("stripe.alpha")) is not float stripe ? null : new RaidRuleStyle.StripeStyle
                    {
                        Alpha = stripe,
                        Inset = number(P("stripe.insetUnits")) ?? 0,
                        End = number(P("stripe.endUnits")) ?? 0,
                        Height = number(P("stripe.heightUnits")) ?? 0,
                    },
                };
            }
            return states;
        }

        /// <summary>Hâlin köşeli oku: kendi ölçüleri (belt) ya da yalnız kendi rengi varsa (beltStop.arrow) yürüyen yolun biçimi, kontursuz; yoksa null.</summary>
        RaidRuleStyle.ChevronStyle Chevron(string state)
        {
            var tint = color("rules.state." + state + ".arrow");
            string C(string leaf) => "rules.state." + (tint == null ? state : "belt") + ".chevron." + leaf;
            if (number(C("halfWidthUnits")) is not float halfWidth) return null;
            var at = new List<float>();
            while (number(C("atUnits[" + at.Count + "]")) is float v) at.Add(v);
            return new RaidRuleStyle.ChevronStyle
            {
                At = at.ToArray(),
                HalfWidth = halfWidth,
                HalfHeight = number(C("halfHeightUnits")) ?? 0,
                Thickness = number(C("thicknessUnits")) ?? 0,
                Outline = tint == null ? number(C("outlineUnits")) ?? 0 : 0,
                Alpha = tint?.a ?? number(C("alpha")) ?? 1,
                Tint = tint,
            };
        }

        /// <summary>Mantıksal değer: sayı (0 = false) ya da metin ("false"/"true"); yoksa <paramref name="fallback"/>.</summary>
        bool Flag(string key, bool fallback)
        {
            if (number(key) is float n) return n != 0;
            var s = text(key);
            if (s == "false") return false;
            if (s == "true") return true;
            return fallback;
        }
    }
}
