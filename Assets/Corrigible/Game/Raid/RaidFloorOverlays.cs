using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Ek5-G5 · zemin örtüleri (PROMPT_rev6_ek5.md §7.3 <c>zemin</c>; tasarımın <c>astates8.js</c> :51–57 ve <c>aboard8.js</c> :134): tahtanın
    /// zeminine yatan dokulu düzlemler. Oyunda veriden üç tür:
    /// <list type="bullet">
    /// <item>vincin gölgesi ve iki rayı: konteyner vinçte asılıyken (<see cref="RaidRuleModels.HangingOver"/>; tasarımın A1'i, yerdeki konteynerli
    /// TK'de yok), gölge asılı konteynerin sütununda;</item>
    /// <item>Katar'ın açık kenarının şeridi (<c>brink</c> kenarları; kuzey ve güney satırı, bitişik kareler tek şeritte; A10, AK1);</item>
    /// <item>Kırağı'nın buzu (<c>frost</c> kareleri; A8).</item>
    /// </list>
    /// Sarı-siyah hat yalnız kart durumunda (Ek5-S39 (a), YER-6): yükleyici <see cref="Card"/>'la verir, oyunun verisinde yok.
    /// Dokular paketin <c>dokular/yerler/*_zemin_*.png</c>'leri (<c>Art/Rev6/Ek5/Baskin/Yerler</c>; sekiz karelik kenar şeridi daha kısa koşuya
    /// ucu ayrı kesilerek uyar, <see cref="EdgeQuads"/>). Malzeme sıra başına URP Unlit Transparent, ZWrite kapalı, gölgesiz, kuyruk 3000 + sıra
    /// (<c>e5_zemin_ortu_&lt;sıra&gt;</c>); doku, kırpım ve saydamlık düzlem başına MaterialPropertyBlock'la (<see cref="RaidFloorOverlayLayer"/>).
    /// y, sıra ve ölçüler <c>rules.marks.{floor, ice, rail, edge}</c>'den (tek seferlik betik yazar). Malzeme ya da doku eksikse
    /// (<see cref="Ready"/> false) tahta bugünkü vektör çizimi kullanır (buz ve kenar), vinç örtüsü çizilmez.
    /// Koordinatlar tasarımın tahta düzlemindedir (three): x doğuya, z güneye, tahta [0, N] × [0, N]; Core karesi (x, y) = [x, x + 1] × [y, y + 1].
    /// </summary>
    [Serializable]
    public sealed class RaidFloorOverlays
    {
        [Header("Malzemeler (Unlit Transparent, ZWrite kapalı; kuyruk 3000 + rules.marks.*.order)")]
        [Tooltip("Vincin gölgesi ve sarı-siyah hat (rules.marks.floor.order).")] public Material floor;
        [Tooltip("Buz (rules.marks.ice.order).")] public Material ice;
        [Tooltip("Vincin rayları (rules.marks.rail.order).")] public Material rail;
        [Tooltip("Açık kenarın şeridi (rules.marks.edge.order).")] public Material edge;

        [Header("Dokular (paketin dokular/yerler'i)")]
        [Tooltip("A1_zemin_01: vincin gölgesi (en shadowWidth, boy N + 2 × railDepth).")] public Texture2D craneShadow;
        [Tooltip("A1_zemin_02: vincin kuzey rayı.")] public Texture2D railNorth;
        [Tooltip("A1_zemin_03: vincin güney rayı.")] public Texture2D railSouth;
        [Tooltip("A8_zemin_01: buzlu kare (kırmızı kesik çerçeve, mavi tarama).")] public Texture2D iceTile;
        [Tooltip("A10_zemin_01: kuzey kenarının şeridi, N kare boyu (tırnaklar dışa, kuzeye).")] public Texture2D edgeNorth;
        [Tooltip("A10_zemin_02: güney kenarının şeridi, N kare boyu (tırnaklar dışa, güneye).")] public Texture2D edgeSouth;

        [Header("Yükseklik (rules.marks.*.y)")]
        [Tooltip("rules.marks.floor.y")] public float yFloor = 0.004f;
        [Tooltip("rules.marks.ice.y")] public float yIce = 0.004f;
        [Tooltip("rules.marks.rail.y")] public float yRail = 0.05f;
        [Tooltip("rules.marks.edge.y")] public float yEdge = 0.05f;

        [Header("Ölçüler (birim; rules.marks)")]
        [Tooltip("Rayın eni, tahtanın iki yanından taşar (rail.depthUnits).")] [Min(0)] public float railDepth = 0.42f;
        [Tooltip("Vincin gölgesinin eni (floor.shadowWidthUnits).")] [Min(0)] public float shadowWidth = 0.6f;
        [Tooltip("Kenar şeridinin eni (edge.depthUnits).")] [Min(0)] public float edgeDepth = 0.44f;
        [Tooltip("Şeridin dış kenarından tahta kenarındaki çizgiye (edge.lineUnits).")] [Min(0)] public float edgeLine = 0.32f;
        [Tooltip("Şeridin ucunda kesiğin bittiği, tırnaksız pay (edge.capUnits).")] [Min(0)] public float edgeCap = 0.12f;

        /// <summary>Örtüler çizilebilir mi (dört malzeme ve altı doku bağlı).</summary>
        public bool Ready => floor != null && ice != null && rail != null && edge != null && craneShadow != null && railNorth != null &&
                             railSouth != null && iceTile != null && edgeNorth != null && edgeSouth != null;

        /// <summary>Örtünün malzemesi (sırası).</summary>
        public enum Slot { Floor, Ice, Rail, Edge }

        /// <summary>Düzlemin bir parçası: tasarımın tahta düzleminde dikdörtgen (x, z sol üst; w doğuya, d güneye) ve dokunun kırpımı
        /// (UV; v = 1 kuzeyde, dokunun üstü).</summary>
        public struct Quad
        {
            public float X, Z, W, D;
            public Rect Uv;
            public Quad(float x, float z, float w, float d, Rect uv) { X = x; Z = z; W = w; D = d; Uv = uv; }
            public override string ToString() => FormattableString.Invariant($"({X:0.###}, {Z:0.###}, {W:0.###} × {D:0.###}; uv {Uv.x:0.####}–{Uv.xMax:0.####})");
        }

        /// <summary>Bir örtü: türü (tahtanın olay katmanındaki adı), malzemesi, dokusu, yüksekliği, saydamlığı, parçaları ve çizdiği kareler
        /// (Core x + y × N; olay katmanı sayar ve söndürür).</summary>
        public sealed class Overlay
        {
            /// <summary>"crane_rail" (gölge ve raylar), "frost", "brink" ya da "card".</summary>
            public string Kind;
            public Slot Slot;
            public Texture2D Texture;
            public float Y, Opacity = 1;
            public readonly List<Quad> Quads = new List<Quad>();
            public readonly List<int> Keys = new List<int>();
        }

        /// <summary>Kart durumunun örtüsü (sarı-siyah hat; tasarımın <c>dizin.json</c> <c>zemin</c> satırı): doku, tasarımın tahta düzleminde yer,
        /// saydamlık. Sırası ve yüksekliği floor'unki.</summary>
        public sealed class Card
        {
            public Texture2D Texture;
            public float X, Z, W, D, Opacity = 1;
        }

        public const string CraneKind = "crane_rail";
        public const string FrostKind = "frost";
        public const string BrinkKind = "brink";
        public const string CardKind = "card";

        static readonly Rect Full = new Rect(0, 0, 1, 1);

        /// <summary>
        /// Bir eşitlemenin örtüleri: <paramref name="frost"/> buzlu kareler, <paramref name="brink"/> açık kenarlar (kare ve yan: kuzey ya da
        /// güney), <paramref name="craneColumn"/> asılı konteynerin sütunu (yoksa −1; asılıyken anahtarı <paramref name="craneKey"/>),
        /// <paramref name="cards"/> kart durumunun hatları. Sıra: vinç, buz, kenar, kart.
        /// </summary>
        public List<Overlay> Layout(IEnumerable<(int x, int y)> frost, IEnumerable<(int x, int y, bool north)> brink, int craneColumn, int craneKey = -1,
            IEnumerable<Card> cards = null)
        {
            var list = new List<Overlay>();
            int n = Baskin.N;
            if (craneColumn >= 0 && craneColumn < n)
            {
                list.Add(One(CraneKind, Slot.Floor, craneShadow, yFloor, new Quad(craneColumn + 0.5f - shadowWidth / 2, -railDepth, shadowWidth, n + 2 * railDepth, Full), craneKey));
                list.Add(One(CraneKind, Slot.Rail, railNorth, yRail, new Quad(-railDepth, -railDepth, n + 2 * railDepth, railDepth, Full), craneKey));
                list.Add(One(CraneKind, Slot.Rail, railSouth, yRail, new Quad(-railDepth, n, n + 2 * railDepth, railDepth, Full), craneKey));
            }
            if (frost != null)
                foreach (var (x, y) in frost.Distinct().OrderBy(p => p.y).ThenBy(p => p.x))
                    if (x >= 0 && y >= 0 && x < n && y < n) list.Add(One(FrostKind, Slot.Ice, iceTile, yIce, new Quad(x, y, 1, 1, Full), y * n + x));
            if (brink != null)
                foreach (var (north, x0, x1) in Runs(brink))
                {
                    var o = new Overlay { Kind = BrinkKind, Slot = Slot.Edge, Texture = north ? edgeNorth : edgeSouth, Y = yEdge };
                    o.Quads.AddRange(EdgeQuads(x0, x1, north, edgeDepth, edgeLine, edgeCap, n));
                    for (int x = x0; x < x1; x++) o.Keys.Add((north ? 0 : n - 1) * n + x);
                    list.Add(o);
                }
            if (cards != null)
                foreach (var c in cards)
                    if (c?.Texture != null)
                    {
                        var o = One(CardKind, Slot.Floor, c.Texture, yFloor, new Quad(c.X, c.Z, c.W, c.D, Full), -1);
                        o.Opacity = c.Opacity;
                        list.Add(o);
                    }
            return list;
        }

        static Overlay One(string kind, Slot slot, Texture2D tex, float y, Quad q, int key)
        {
            var o = new Overlay { Kind = kind, Slot = slot, Texture = tex, Y = y };
            o.Quads.Add(q);
            if (key >= 0) o.Keys.Add(key);
            return o;
        }

        /// <summary>
        /// Açık kenarların koşuları: aynı yandaki (kuzey satırı y = 0, güney satırı y = N − 1) bitişik kareler tek şerit [x0, x1). Sıra:
        /// kuzey sonra güney, batıdan doğuya. Başka satırdaki kenar yok sayılır.
        /// </summary>
        public static List<(bool north, int x0, int x1)> Runs(IEnumerable<(int x, int y, bool north)> edges)
        {
            var runs = new List<(bool, int, int)>();
            int n = Baskin.N;
            foreach (bool north in new[] { true, false })
            {
                var xs = edges.Where(e => e.north == north && e.y == (north ? 0 : n - 1) && e.x >= 0 && e.x < n).Select(e => e.x).Distinct().OrderBy(x => x).ToList();
                for (int i = 0; i < xs.Count;)
                {
                    int j = i;
                    while (j + 1 < xs.Count && xs[j + 1] == xs[j] + 1) j++;
                    runs.Add((north, xs[i], xs[j] + 1));
                    i = j + 1;
                }
            }
            return runs;
        }

        /// <summary>
        /// Kenar şeridinin parçaları (tasarımın <c>edgeStrip(side, u0, u1)</c>'i; doku <paramref name="n"/> kare boyu, kesiği baştan başlar,
        /// tırnakları her yarım karede, uçtan <paramref name="cap"/> içeride biter). Kuzeyde şerit z −<paramref name="line"/>'dan, güneyde
        /// N − (<paramref name="depth"/> − <paramref name="line"/>)'den <paramref name="depth"/> boyunca. Koşu tam boyda tek parça; kısa koşuda
        /// dokunun başı [0, L − cap] ve ucu [N − cap, N] iki parça (L kare koşunun boyu): kesik aynı yerden başlar, uçta tırnak yarım kalmaz.
        /// </summary>
        public static List<Quad> EdgeQuads(int x0, int x1, bool north, float depth, float line, float cap, int n)
        {
            var quads = new List<Quad>();
            int length = x1 - x0;
            if (length <= 0) return quads;
            float z = north ? -line : n - (depth - line);
            if (length >= n || cap <= 0 || cap >= length)
            {
                quads.Add(new Quad(x0, z, length, depth, new Rect(0, 0, Mathf.Min(1f, (float)length / n), 1)));
                return quads;
            }
            float body = length - cap;
            quads.Add(new Quad(x0, z, body, depth, new Rect(0, 0, body / n, 1)));
            quads.Add(new Quad(x0 + body, z, cap, depth, new Rect((n - cap) / n, 0, cap / n, 1)));
            return quads;
        }

        /// <summary>Core'un açık kenarı (<see cref="Baskin.HazardEdge"/>, <c>brink</c>): komşu tahta dışında kuzeyde (Y2 = −1) ya da güneyde
        /// (Y2 = N); başka kenar null.</summary>
        public static (int x, int y, bool north)? BrinkOf(Baskin.HazardEdge e)
        {
            if (e == null || e.Kind != BrinkKind) return null;
            if (e.Y == 0 && e.Y2 < 0) return (e.X, e.Y, true);
            if (e.Y == Baskin.N - 1 && e.Y2 >= Baskin.N) return (e.X, e.Y, false);
            return null;
        }

        /// <summary>Örtünün malzemesi.</summary>
        public Material MaterialOf(Slot slot) => slot switch
        {
            Slot.Ice => ice,
            Slot.Rail => rail,
            Slot.Edge => edge,
            _ => floor,
        };
    }
}
