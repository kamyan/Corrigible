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
    /// <para>Okunan anahtarlar: <c>rules.family.&lt;aile&gt;.{ink, mark, fill, chip, chipBg, chipStroke, chipText, ui, uiMark, uiBg}</c>,
    /// <c>rules.&lt;kural&gt;.{family, pattern, glyph, next, flicker}</c>, <c>rules.firtina.float.{family, path, land, hit}</c>,
    /// <c>rules.state.&lt;hâl&gt;.*</c> ve iki öneri anahtarı (yerel, <c>_local_rev6a1</c>): <c>rules.options.family</c> ("families":
    /// üç şerit; "move": bütün kurallar hareket moru) ve <c>rules.state.event.flicker</c> ("ink": olay şerit mürekkebiyle titrer;
    /// "red": kırmızı). Oyun metinleri (label, card, wait, countdown …) okunmaz: metin Core'dan Loc ile gelir.</para>
    /// <para>Kuralın aile mürekkebi temada yoksa (içe aktarılmamış tema) stil null'dur ve tahta eski renklere düşer.</para>
    /// </summary>
    public sealed class RaidRuleStyles : IRaidRuleStyles
    {
        /// <summary>Hâllerin adları (rules.state.*; turnStrip HUD'undur, burada yok).</summary>
        public static readonly string[] StateNames = { "perm", "next", "event", "land", "flat", "thin", "solid" };
        /// <summary>Ailenin renk rolleri (rules.family.&lt;aile&gt;.*).</summary>
        public static readonly string[] ColorRoles = { "ink", "mark", "fill", "chip", "chipBg", "chipStroke", "chipText", "ui", "uiMark", "uiBg" };
        /// <summary>Öneri kapalıyken (rules.options.family = "move") bütün kuralların okuduğu aile.</summary>
        public const string MoveFamily = "move";

        readonly Func<string, Color?> color;
        readonly Func<string, float?> number;
        readonly Func<string, string> text;
        readonly Dictionary<string, RaidRuleStyle> cache = new Dictionary<string, RaidRuleStyle>();
        Dictionary<string, RaidRuleStyle.StateStyle> states;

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
        public void Invalidate() { cache.Clear(); states = null; }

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
                EventFlickerInk = EventFlickerInk,
                States = States(),
            };
        }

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
                };
            }
            return states;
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
