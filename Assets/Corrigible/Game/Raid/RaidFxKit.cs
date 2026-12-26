using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Baskın efektlerinin çizicisi (SonSalter_BaskinYenileme). Efekt başına nesne kurmaz: her efekt kendi saatinde yürüyen bir adım, her karede
    /// <see cref="Graphics.RenderMesh"/> ile çizilir. Bu dosyada tek tek biçimler, <c>RaidFxKit.Moves.cs</c>'te hamlelerin tamamı var. Yalnız sunum:
    /// durumu bilmez, dünya noktası alır. Hesap <c>RaidFxCore.hlsl</c>'de; önizleme de aynı dosyayla çizildi.
    /// </summary>
    [DisallowMultipleComponent]
    // Tahta bu karede parçaları (zincirin uçları, gövdeler) yerine koyduktan sonra çizer
    [DefaultExecutionOrder(100)]
    public sealed partial class RaidFxKit : MonoBehaviour
    {
        public enum Palette { Fire, Emp, Team, Machine, Weld }
        public enum Smoke { Soot, Powder, Dust, Ice, Fog, Steam }
        enum Mode { Sheet, Glow, Streak, Arc, Spark, Decal, Ice, Tile, Shock, Muzzle, Laser, AimRing, Shadow, Dome, Swipe }

        [SerializeField] RaidFxAssets assets;
        [Tooltip("Tahtanın kamerası: yapraklar ona dönük çizilir.")]
        [SerializeField] Camera view;
        [Tooltip("Saydam kuyruğunun başı; efektin sırası buna eklenir. Zemin işaretlerinin üstünde kalmalı.")]
        [SerializeField] int queue = 3050;

        /// <summary>Bundan sonra başlayan efektlerin hızı. Hızlı makine evresinde 1,6: uçuş süreleri zaten kısalır, duman yetişsin diye bu kadarı yeter.</summary>
        public float Rate { get; set; } = 1;

        // ---------- Renkler (doğrusal) ----------
        static readonly Vector4[][] Ramps =
        {
            new[] { C(.55f, .03f, .005f), C(1, .13f, .012f), C(1, .36f, .04f), C(1, .68f, .20f), C(1, .93f, .70f) },
            new[] { C(.02f, .10f, .45f), C(.04f, .30f, .95f), C(.12f, .62f, 1), C(.45f, .88f, 1), C(.92f, 1, 1) },
            new[] { C(.01f, .22f, .05f), C(.03f, .62f, .16f), C(.12f, .95f, .34f), C(.50f, 1, .60f), C(.93f, 1, .92f) },
            new[] { C(.45f, .01f, .005f), C(1, .05f, .02f), C(1, .16f, .05f), C(1, .50f, .22f), C(1, .93f, .80f) },
            new[] { C(.05f, .12f, .5f), C(.25f, .45f, 1), C(.75f, .85f, 1), C(1, .95f, .85f), C(1, 1, 1) },
        };
        static readonly Vector4[] Smokes = { C(.150f, .135f, .125f), C(.30f, .285f, .27f), C(.46f, .415f, .36f), C(.56f, .74f, .86f), C(.40f, .455f, .43f), C(.72f, .78f, .80f) };
        static Vector4 C(float r, float g, float b) => new Vector4(r, g, b, 1);

        static readonly int ModeId = Shader.PropertyToID("_Mode"), MainId = Shader.PropertyToID("_MainTex"), SecondId = Shader.PropertyToID("_SecTex"),
            RectAId = Shader.PropertyToID("_RectA"), RectBId = Shader.PropertyToID("_RectB"), P0Id = Shader.PropertyToID("_P0"), P1Id = Shader.PropertyToID("_P1"),
            TintId = Shader.PropertyToID("_Tint"), RampId = Shader.PropertyToID("_Ramp"), BaseColorId = Shader.PropertyToID("_BaseColor"), EmissionId = Shader.PropertyToID("_EmissionColor");

        // ---------- Saat ----------
        /// <summary>Yaşayan efekt. Süresi dolunca kendisi kalkar; kalıcı olanı (iz, sis, buz) <see cref="Fade"/> söndürür.</summary>
        public sealed class Effect
        {
            internal float Start, Seconds, Rate, FadeAt = -1, FadeSeconds;
            /// <summary>Efektin saatindeki an ve sönme çarpanı (1 açık, 0 bitti).</summary>
            internal Action<float, float> Step;
            internal Action Done;
            internal bool Dead;
            public bool Alive => !Dead;
        }

        readonly List<Effect> live = new List<Effect>();
        readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();
        readonly Light[] lamps = new Light[3];
        Mesh quad, ball, tube, box, shard, nut, dome, fan, link;
        Vector3 right, up, forward;

        /// <summary>Yaşayan efekt sayısı (testler okur; <see cref="Clear"/>'dan sonra 0).</summary>
        public int Live => live.Count;
        public RaidFxAssets Assets => assets;
        public Camera View => view;

        Effect Add(float delay, float seconds, Action<float, float> step, Action done = null)
        {
            var e = new Effect { Start = Time.time + delay / Rate, Seconds = seconds, Rate = Rate, Step = step, Done = done };
            live.Add(e);
            return e;
        }

        /// <summary>Verilen süre sonra çalışır (efektin saatinde).</summary>
        public void After(float delay, Action run) { bool ran = false; Add(delay, 0.05f, (t, k) => { if (!ran) { ran = true; run(); } }); }

        /// <summary>Kalıcı efekti söndürür.</summary>
        public void Fade(Effect e, float seconds) { if (e == null || e.Dead || e.FadeAt >= 0) return; e.FadeAt = Time.time; e.FadeSeconds = Mathf.Max(0.01f, seconds); }

        /// <summary>Tahtanın yatışı (Yalpa): zemindeki izler, buz, sis ve yerdeki parçalar tahtayla birlikte eğilir.</summary>
        public Matrix4x4 Board = Matrix4x4.identity;

        /// <summary>Tahta yeniden kurulunca (buildVersion değişince) ve hamle geri alınınca çağrılır.</summary>
        public void Clear()
        {
            foreach (var e in live) { e.Dead = true; e.Done?.Invoke(); }
            live.Clear(); marks.Clear(); parts.Clear(); clouds.Clear(); openings.Clear(); ices.Clear();
            foreach (var l in lamps) if (l != null) l.enabled = false;
        }

        void Awake() { BuildMeshes(); for (int i = 0; i < lamps.Length; i++) lamps[i] = NewLamp(i); }

        void OnDestroy()
        {
            Clear();
            foreach (var m in materials.Values) Destroy(m);
            foreach (var m in new[] { quad, ball, tube, box, shard, nut, dome, fan, link }) if (m != null) Destroy(m);
        }

        /// <summary>Canlandırmalar bu karede parçaları yerine koyduktan sonra.</summary>
        void LateUpdate()
        {
            if (view == null || assets == null) return;
            var q = view.transform; right = q.right; up = q.up; forward = q.forward;
            foreach (var l in lamps) { l.intensity = 0; }
            float now = Time.time;
            // Adım yeni efekt ekleyebilir: yalnız başlangıçtakiler gezilir
            for (int i = 0, n = live.Count; i < n; i++)
            {
                var e = live[i];
                float t = (now - e.Start) * e.Rate;
                if (t < 0) continue;
                float k = e.FadeAt < 0 ? 1 : 1 - Mathf.Clamp01((now - e.FadeAt) / e.FadeSeconds);
                if (t >= e.Seconds || k <= 0) { e.Dead = true; continue; }
                e.Step(t, k);
            }
            for (int i = live.Count - 1; i >= 0; i--) if (live[i].Dead) { var e = live[i]; live.RemoveAt(i); e.Done?.Invoke(); }
            foreach (var l in lamps) l.enabled = l.intensity > 0.005f;
        }

        // ---------- Çizim ----------
        static readonly Bounds Everywhere = new Bounds(Vector3.zero, Vector3.one * 200);

        /// <summary>Tek çizim: biçim, sıra ve özellik bloğu. Dört köşelerde birim kare matrisle açılır.</summary>
        sealed class Shape
        {
            public readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
            public int Order; public Mesh Mesh; public Matrix4x4 Matrix = Matrix4x4.identity;
            public void P0(float x, float y = 0, float z = 0, float w = 0) => Block.SetVector(P0Id, new Vector4(x, y, z, w));
            public void P1(float x, float y = 0) => Block.SetVector(P1Id, new Vector4(x, y, 0, 0));
        }

        Shape NewShape(Mode mode, int order, Palette palette = Palette.Fire, Texture main = null, Texture second = null, Mesh mesh = null)
        {
            var s = new Shape { Order = order, Mesh = mesh != null ? mesh : quad };
            s.Block.SetFloat(ModeId, (float)mode);
            s.Block.SetVectorArray(RampId, Ramps[(int)palette]);
            if (main != null) s.Block.SetTexture(MainId, main);
            if (second != null) s.Block.SetTexture(SecondId, second);
            return s;
        }

        void Draw(Shape s)
        {
            if (!materials.TryGetValue(s.Order, out var m) || m == null) materials[s.Order] = m = new Material(assets.shader) { name = "RaidFx " + s.Order, renderQueue = queue + s.Order, hideFlags = HideFlags.DontSave };
            var rp = new RenderParams(m) { camera = view, matProps = s.Block, worldBounds = Everywhere, layer = gameObject.layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
            Graphics.RenderMesh(rp, s.Mesh, 0, s.Matrix);
        }

        /// <summary>Birim karenin (0-1) köşesi, eni ve boyu dünyada.</summary>
        static Matrix4x4 Frame(Vector3 corner, Vector3 x, Vector3 y)
        {
            var z = Vector3.Cross(x, y); if (z.sqrMagnitude < 1e-12f) z = Vector3.forward;
            return new Matrix4x4(x, y, z.normalized, new Vector4(corner.x, corner.y, corner.z, 1));
        }
        Matrix4x4 Facing(Vector3 at, float size, float towards) => Frame(at - forward * towards - (right + up) * size, right * (2 * size), up * (2 * size));
        static Matrix4x4 Ground(Vector3 centre, float size, float height, float turn = 0)
        {
            var q = Quaternion.Euler(0, turn, 0); var x = q * Vector3.right * size; var y = q * Vector3.forward * size;
            return Frame(new Vector3(centre.x, centre.y + height, centre.z) - (x + y) / 2, x, y);
        }
        /// <summary>A'dan B'ye, kameraya dönük; w yarı kalınlık.</summary>
        Matrix4x4 Along(Vector3 a, Vector3 b, float w, float towards)
        {
            var d = b - a; float x = Vector3.Dot(d, right), y = Vector3.Dot(d, up), l = Mathf.Sqrt(x * x + y * y); if (l < 1e-4f) l = 1;
            var n = right * (-y / l * w) + up * (x / l * w);
            return Frame(a - n - forward * towards, d, n * 2);
        }

        /// <summary>Katı parça: mermi, kapsül, kovan, enkaz. Sahnenin ışığını ve gölgesini alır.</summary>
        void DrawSolid(Mesh mesh, Matrix4x4 matrix, MaterialPropertyBlock block, bool shadow = true)
        {
            var rp = new RenderParams(assets.solid) { camera = view, matProps = block, worldBounds = Everywhere, layer = gameObject.layer, shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true };
            Graphics.RenderMesh(rp, mesh, 0, matrix);
        }
        static MaterialPropertyBlock Paint(Color color, Color emission = default)
        {
            // SetColor değeri sRGB'den çevirir; ışıma zaten doğrusal, o yüzden SetVector
            var b = new MaterialPropertyBlock(); b.SetColor(BaseColorId, color); b.SetVector(EmissionId, new Vector4(emission.r, emission.g, emission.b, 1)); return b;
        }

        // ---------- Biçimler ----------
        static float S(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        static float Sq(float x) => x * x;

        public sealed class SheetLook
        {
            public float Size = 1, Towards = 0.5f, Speed = 1, SmokeLight = 1, Seconds, From;
            public Smoke Smoke = Smoke.Soot; public Palette Palette = Palette.Fire; public bool Mirror; public int Order = 20;
            /// <summary>Tahtayla birlikte eğilir (<see cref="Board"/>).</summary>
            public bool OnBoard;
            /// <summary>Işıma, ısı ve opaklık çarpanı, yaprağın saatinde.</summary>
            public Func<float, float> Fire = One, Heat = One, Cover = One;
            static float One(float t) => 1;
        }

        /// <summary>Doku yaprağı: kameraya dönük; <paramref name="at"/> yaprağın çapa pikseline oturur. Kareler arası çapraz geçişle akar.</summary>
        public Effect Sheet(string name, Vector3 at, SheetLook look = null, float delay = 0)
        {
            look ??= new SheetLook(); var y = assets.Find(name); if (y == null) return null;
            var s = NewShape(Mode.Sheet, look.Order, look.Palette, assets.Texture(name));
            s.Block.SetVector(TintId, Smokes[(int)look.Smoke]);
            float w = y.framePixels.x / y.pixelsPerUnit * look.Size, h = y.framePixels.y / y.pixelsPerUnit * look.Size;
            float px = y.pivotPixels.x / y.pixelsPerUnit * look.Size, py = (y.framePixels.y - y.pivotPixels.y) / y.pixelsPerUnit * look.Size;
            float seconds = look.Seconds > 0 ? look.Seconds : y.loop ? float.PositiveInfinity : (y.frames - look.From) / y.fps / look.Speed;
            return Add(delay, seconds, (t, k) =>
            {
                float f = look.From + t * y.fps * look.Speed; int a, b;
                if (y.loop) { f %= y.frames; a = (int)f; b = (a + 1) % y.frames; }
                else { f = Mathf.Min(f, y.frames - 1.001f); a = (int)f; b = Mathf.Min(a + 1, y.frames - 1); }
                s.Block.SetVector(RectAId, Cell(y, a)); s.Block.SetVector(RectBId, Cell(y, b));
                s.P0(f - a, y.emission * look.Fire(t), look.Cover(t) * k, look.SmokeLight); s.P1(look.Heat(t));
                var x = right * (look.Mirror ? -1 : 1);
                s.Matrix = Frame((look.OnBoard ? Board.MultiplyPoint3x4(at) : at) - forward * look.Towards - x * px - up * py, x * w, up * h);
                Draw(s);
            });
        }
        static Vector4 Cell(RaidFxAssets.Sheet y, int i) => new Vector4(i % y.columns / (float)y.columns, 1 - (i / y.columns + 1) / (float)y.rows, 1f / y.columns, 1f / y.rows);

        /// <summary>İz bırakan küçük duman topu.</summary>
        public void Puff(Vector3 at, float size, Smoke smoke, float cover = 0.6f, float seconds = 0.7f, float delay = 0) =>
            Sheet("sis_acilis", at, new SheetLook { Size = size * 0.82f, Smoke = smoke, From = 9, Seconds = seconds, Speed = 14f / 15 / seconds, Towards = 0.3f, Cover = t => cover * Mathf.Min(1, t * 24) * Mathf.Pow(1 - Mathf.Min(1, t / seconds), 1.4f) }, delay);

        /// <summary>Yaprağın ışığı: gücü ve yüksekliği tablodan, rengi güçle birlikte kızarır.</summary>
        public void SheetLight(string name, Vector3 at, int lamp, float power, float delay = 0)
        {
            var y = assets.Find(name); if (y == null || y.lightPower == null || y.lightPower.Length == 0) return;
            Add(delay, y.Seconds, (t, k) =>
            {
                float f = Mathf.Clamp(t * y.fps, 0, y.frames - 1.001f); int a = (int)f; float e = Mathf.Lerp(y.lightPower[a], y.lightPower[a + 1], f - a), s = Mathf.Pow(e, 0.35f);
                Lamp(lamp, at + Vector3.up * (0.25f + y.lightHeight[a] * 0.8f), new Color(1, 0.55f * (0.45f + 0.55f * s), 0.22f * (0.25f + 0.75f * s)), power * Mathf.Pow(e, 0.75f) * (1 + 0.10f * Mathf.Sin(t * 71) * Mathf.Sin(t * 43)));
            });
        }

        public struct Shine { public float Power, Heat, Cover, Size; public Shine(float power, float cover, float heat = 1, float size = 1) { Power = power; Cover = cover; Heat = heat; Size = size; } }

        /// <summary>Yumuşak parlama, kameraya dönük.</summary>
        public void Glow(Vector3 at, float size, Palette palette, float seconds, Func<float, Shine> look, float delay = 0, float towards = 0.7f)
        {
            var s = NewShape(Mode.Glow, 22, palette, assets.Texture("parilti"));
            Add(delay, seconds, (t, k) => { var g = look(t); s.P0(g.Power * k, g.Heat, g.Cover * k); s.Matrix = Facing(at, size * g.Size, towards); Draw(s); });
        }

        public struct Line { public Vector3 A, B; public float Width, Power; public Line(Vector3 a, Vector3 b, float width, float power) { A = a; B = b; Width = width; Power = power; } }

        /// <summary>Uçan iz: A kuyruk, B uç.</summary>
        public void Streak(Palette palette, float seconds, Func<float, Line> look, float delay = 0)
        {
            var s = NewShape(Mode.Streak, 23, palette);
            Add(delay, seconds, (t, k) => { var l = look(t); s.P0(l.Power * k, 0.85f); s.Matrix = Along(l.A, l.B, l.Width, 0.4f); Draw(s); });
        }

        /// <summary>Şimşek: saniyede 20 kez biçim değiştirir. <paramref name="look"/> uçları ve gücü verir; <paramref name="open"/> A'dan B'ye açılma (0-1,05).</summary>
        public void Arc(float width, float seconds, Func<float, System.Random, Line> look, Func<float, float> open, int seed, float delay = 0, Palette palette = Palette.Emp)
        {
            var s = NewShape(Mode.Arc, 23, palette, assets.Texture("ark"));
            Add(delay, seconds, (t, k) =>
            {
                var r = new System.Random((int)((t + delay) * 20 + seed * 3.7f) * 97 + seed * 131);
                int row = r.Next(8); var l = look(t, r); float length = Mathf.Min(0.94f, Vector3.Distance(l.A, l.B) * 0.55f);
                s.P0(l.Power * k, row, 0.03f + (float)r.NextDouble() * Mathf.Max(0, 0.94f - length), length); s.P1(0, open != null ? open(t) : 1.05f);
                s.Matrix = Along(l.A, l.B, width, 0.3f); Draw(s);
            });
        }

        public sealed class SparkLook
        {
            public int Count = 24, Seed = 1; public Vector2 Speed = new Vector2(2.5f, 6), Life = new Vector2(0.25f, 0.7f);
            /// <summary>Koninin yarı açısı (radyan) ve ekseni.</summary>
            public float Spread = 1.2f; public Vector3 Axis = Vector3.up;
            public float Width = 0.012f, Gravity = 9, Power = 2.6f, Drag = 1.6f, Tail = 0.045f; public Palette Palette = Palette.Fire;
        }

        /// <summary>Kıvılcım: yerçekimli, yere değince seker, hızı yönünde uzar. Bütün demet tek ağdır.</summary>
        public void Sparks(Vector3 at, SparkLook look, float delay = 0)
        {
            int n = look.Count; var r = new System.Random(look.Seed * 7919); float R() => (float)r.NextDouble();
            var v = new Vector3[n]; var life = new float[n]; var wide = new float[n]; var phase = new float[n]; float longest = 0;
            var turn = Quaternion.FromToRotation(Vector3.up, look.Axis.normalized);
            for (int i = 0; i < n; i++)
            {
                float a = R() * 2 * Mathf.PI, c = 1 - R() * (1 - Mathf.Cos(look.Spread)), s = Mathf.Sqrt(1 - c * c);
                v[i] = turn * new Vector3(s * Mathf.Cos(a), c, s * Mathf.Sin(a)) * Mathf.Lerp(look.Speed.x, look.Speed.y, R());
                life[i] = Mathf.Lerp(look.Life.x, look.Life.y, R()); wide[i] = look.Width * (0.6f + 0.8f * R()); phase[i] = R(); longest = Mathf.Max(longest, life[i]);
            }
            var points = new List<Vector3>(n * 4); var uv = new List<Vector3>(n * 4); var index = new int[n * 6];
            for (int i = 0; i < n; i++) { int o = i * 4, q = i * 6; index[q] = o; index[q + 1] = o + 1; index[q + 2] = o + 2; index[q + 3] = o; index[q + 4] = o + 2; index[q + 5] = o + 3; }
            var mesh = new Mesh { name = "RaidFx sparks", hideFlags = HideFlags.DontSave }; mesh.MarkDynamic();
            var shape = NewShape(Mode.Spark, 24, look.Palette, null, null, mesh); shape.P0(look.Power);
            Vector3 Place(int i, float t)
            {
                float e = (1 - Mathf.Exp(-look.Drag * t)) / look.Drag, y = at.y + v[i].y * e - look.Gravity * t * t / 2;
                if (y < 0.012f) { float c = -y; y = 0.012f + Mathf.Min(0.05f, c * 0.22f) * Mathf.Max(0, 1 - c * 1.2f); }
                return new Vector3(at.x + v[i].x * e, y, at.z + v[i].z * e);
            }
            Add(delay, longest, (t, k) =>
            {
                points.Clear(); uv.Clear();
                for (int i = 0; i < n; i++)
                {
                    float u = t / life[i], heat = u >= 1 ? 0 : Mathf.Pow(1 - u, 0.8f) * (0.85f + 0.15f * Mathf.Sin(t * 90 + phase[i] * 40));
                    var b = Place(i, t); var a = Place(i, Mathf.Max(0, t - look.Tail * (1 - 0.5f * u))); var d = b - a;
                    float x = Vector3.Dot(d, right), y = Vector3.Dot(d, up), l = Mathf.Max(1e-3f, Mathf.Sqrt(x * x + y * y)), w = u >= 1 ? 0 : wide[i] * (1 - 0.45f * u);
                    var n1 = right * (-y / l * w) + up * (x / l * w);
                    if (l < w * 2.2f) { var grow = (right * (x / l) + up * (y / l)) * ((w * 2.2f - l) / 2); b += grow; a -= grow; }
                    var near = forward * 0.5f; if (u >= 1) a = b;
                    points.Add(a - n1 - near); points.Add(b - n1 - near); points.Add(b + n1 - near); points.Add(a + n1 - near);
                    uv.Add(new Vector3(0, 0, heat)); uv.Add(new Vector3(1, 0, heat)); uv.Add(new Vector3(1, 1, heat)); uv.Add(new Vector3(0, 1, heat));
                }
                mesh.Clear(); mesh.SetVertices(points); mesh.SetUVs(0, uv); mesh.SetTriangles(index, 0, false); mesh.bounds = Everywhere;
                Draw(shape);
            }, () => Destroy(mesh));
        }

        static readonly Color[] Scrap = { new Color32(0x2A, 0x30, 0x36, 255), new Color32(0xA8, 0x26, 0x1C, 255), new Color32(0x7A, 0x18, 0x12, 255), new Color32(0x8B, 0x97, 0x9D, 255) };

        /// <summary>Enkaz: küçük kırık parçalar düşer, bir kez seker, sonunda küçülüp kalkar.</summary>
        public void Debris(Vector3 at, int count, int seed, Color[] colors = null, float delay = 0, float seconds = 6)
        {
            colors ??= Scrap; var r = new System.Random(seed * 1301 + 5); float R() => (float)r.NextDouble(); const float g = 9.8f;
            for (int i = 0; i < count; i++)
            {
                float a = R() * 2 * Mathf.PI, e = 0.35f + R() * 0.75f, speed = 1.6f + 2 * R(), size = 0.03f + 0.045f * R();
                var v = new Vector3(Mathf.Cos(a) * Mathf.Sin(e), Mathf.Cos(e), Mathf.Sin(a) * Mathf.Sin(e)) * speed;
                var mesh = r.Next(4) switch { 0 => box, 1 => shard, 2 => box, _ => nut }; var stretch = mesh == box ? new Vector3(1, 0.28f + 0.3f * R(), 0.7f) : Vector3.one;
                var spin = new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f) * 1490; var start = new Vector3(R(), R(), R()) * 360; var paint = Paint(colors[r.Next(colors.Length)]);
                float land = (v.y + Mathf.Sqrt(v.y * v.y + 2 * g * Mathf.Max(0, at.y - size * 0.3f))) / g, hop = v.y * 0.28f + 0.5f, hopTime = 2 * hop / g;
                Add(delay, seconds, (t, k) =>
                {
                    float x, y, turn;
                    if (t < land) { x = t; y = at.y + v.y * t - g * t * t / 2; turn = t; }
                    else { float s = t - land, q = Mathf.Min(s, hopTime); y = size * 0.3f + Mathf.Max(0, hop * q - g * q * q / 2); x = land + (1 - Mathf.Exp(-3.2f * s)) / 3.2f * 0.5f; turn = land + q * 0.6f; }
                    DrawSolid(mesh, Matrix4x4.TRS(new Vector3(at.x + v.x * x, y, at.z + v.z * x), Quaternion.Euler(start + spin * turn), stretch * (size * (1 - S(seconds - 0.35f, seconds, t)) + 1e-4f)), paint);
                });
            }
        }

        readonly Queue<Effect> marks = new Queue<Effect>();
        const int MarkLimit = 12;
        /// <summary>Kopan parçalar ayrı kuyrukta: iki dronun rotorları yanık izlerini silmesin.</summary>
        readonly Queue<Effect> parts = new Queue<Effect>();
        const int PartLimit = 28;

        /// <summary>Yanık izi: baskın boyunca durur; <see cref="MarkLimit"/>'i aşınca en eskisi söner. <paramref name="ember"/> korun gücü.</summary>
        public void Scorch(string name, Vector3 tile, float size, float turn, float cover, float ember, float cool, float delay = 0)
        {
            var glow = assets.Texture(name + "_kor"); var s = NewShape(Mode.Decal, 0, Palette.Fire, assets.Texture(name), glow); var place = Ground(tile, size, 0.004f, turn);
            marks.Enqueue(Add(delay, float.PositiveInfinity, (t, k) => { s.P0(cover * S(0, 0.12f, t) * k, ember * (1 - S(cool * 0.08f, cool, t)), glow != null ? 1 : 0); s.Matrix = Board * place; Draw(s); }));
            while (marks.Count > MarkLimit) Fade(marks.Dequeue(), 0.8f);
        }

        /// <summary>Etkilenen karenin içi parlar.</summary>
        public void Tile(Vector3 tile, Palette palette, float seconds, Func<float, Shine> look, float delay = 0)
        {
            var s = NewShape(Mode.Tile, 2, palette); s.Matrix = Ground(tile, 0.96f, 0.008f);
            Add(delay, seconds, (t, k) => { var g = look(t); s.P0(g.Power * k, g.Heat, g.Cover * k); Draw(s); });
        }

        /// <summary>Yere yayılan halka; <paramref name="cross"/> yalnız artı biçimindeki beş karede görünür.</summary>
        public void Shock(Vector3 tile, Palette palette, float seconds, bool cross, float delay = 0, float power = 2.2f, float width = 0.16f, float reach = 1.75f)
        {
            var s = NewShape(Mode.Shock, 3, palette); s.Matrix = Ground(tile, 4, 0.0095f);
            Add(delay, seconds, (t, k) => { float u = t / seconds; s.P0(reach * (1 - Mathf.Pow(1 - u, 2.2f)), power * (1 - u * u), width * (1 + u * 1.2f), cross ? 1 : 0); Draw(s); });
        }

        /// <summary>Namlu alevi.</summary>
        public void Muzzle(Vector3 at, Vector3 direction, float size, Palette palette, int kind, float delay = 0, float seconds = 0.055f)
        {
            var s = NewShape(Mode.Muzzle, 23, palette, assets.Texture("namlu_alevi")); kind = (kind % 8 + 8) % 8;
            Add(delay, seconds, (t, k) =>
            {
                float u = t / seconds, dx = Vector3.Dot(direction, right), dy = Vector3.Dot(direction, up), l = Mathf.Sqrt(dx * dx + dy * dy); if (l < 1e-4f) { dx = 1; dy = 0; l = 1; }
                var x = (right * dx + up * dy) / l; var y = (right * -dy + up * dx) / l; float w = size * Mathf.Max(0.62f, l) * (0.75f + 0.4f * u), h = size * (0.85f + 0.25f * u);
                s.P0(3.6f * (1 - 0.75f * u), kind % 4 / 4f, 1 - (kind / 4 + 1) / 2f); s.Matrix = Frame(at - forward * 0.35f - x * (w * 56 / 256) - y * (h / 2), x * w, y * h); Draw(s);
            });
        }

        /// <summary>Nişan ışını: atıştan önce ince kırmızı çizgi, son 0,12 saniyede titrer.</summary>
        public void Laser(Vector3 a, Vector3 b, float seconds, float delay = 0)
        {
            var s = NewShape(Mode.Laser, 23);
            Add(delay, seconds, (t, k) => { s.P0(seconds - t < 0.12f ? ((int)(t * 40) % 2 == 1 ? 1 : 0.35f) : 0.75f); s.Matrix = Along(a, Vector3.Lerp(a, b, S(0, 0.10f, t)), 0.011f, 0.4f); Draw(s); });
            Glow(b, 0.22f, Palette.Machine, seconds, t => new Shine(1.3f * S(0.06f, 0.12f, t), 0.5f), delay);
        }

        /// <summary>Havanın düşeceği kare: kapanan halka.</summary>
        public void AimRing(Vector3 tile, float seconds, float delay = 0)
        {
            var s = NewShape(Mode.AimRing, 4);
            Add(delay, seconds, (t, k) => { s.P0(t / seconds); s.Matrix = Ground(tile, 1.2f, 0.010f, t * -126); Draw(s); });
        }

        /// <summary>Havadaki şeyin yerdeki gölgesi.</summary>
        void Shade(Func<float, Vector3> place, float seconds, float delay = 0)
        {
            var s = NewShape(Mode.Shadow, 1);
            Add(delay, seconds, (t, k) => { var p = place(t); s.P0(0.55f / (1 + p.y * 0.9f)); s.Matrix = Ground(new Vector3(p.x, 0, p.z), 0.55f * (0.6f + 0.5f * p.y), 0.011f); Draw(s); });
        }

        void Flying(Mesh mesh, Color color, Vector3 scale, float seconds, Func<float, Vector3> place, Func<float, Quaternion> turn, float delay = 0, Color emission = default)
        {
            var paint = Paint(color, emission);
            Add(delay, seconds, (t, k) => DrawSolid(mesh, Matrix4x4.TRS(place(t), turn(t), scale), paint));
        }

        // ---------- Işık ----------
        Light NewLamp(int i)
        {
            var go = new GameObject("RaidFx lamp " + i); go.transform.SetParent(transform, false);
            var l = go.AddComponent<Light>(); l.type = LightType.Point; l.range = 9; l.intensity = 0; l.enabled = false; l.shadows = LightShadows.None; // gölge üç patlamada kareye 3,2 ms ekliyordu (sınır 2 ms, PROMPT kabul listesi)
            return l;
        }
        /// <summary>Üç lambadan biri bu kare yanar; aynı lambayı iki efekt isterse güçlü olan kalır. Güç three.js birimi (URP'de π'ye bölünür), renk doğrusal (Light.color sRGB ister).</summary>
        void Lamp(int i, Vector3 at, Color color, float power)
        {
            var l = lamps[i]; power /= Mathf.PI; if (power <= l.intensity) return;
            l.intensity = power; l.color = color.gamma; l.transform.position = at;
        }

        // ---------- Ağlar ----------
        void BuildMeshes()
        {
            quad = Build("quad", new[] { new Vector3(0, 0), new Vector3(1, 0), new Vector3(1, 1), new Vector3(0, 1) }, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }, new[] { 0, 1, 2, 0, 2, 3 });
            box = Primitive(PrimitiveType.Cube); ball = Primitive(PrimitiveType.Sphere); tube = Primitive(PrimitiveType.Cylinder);
            var p = new[] { new Vector3(0.4f, 0.4f, 0.4f), new Vector3(-0.4f, -0.4f, 0.4f), new Vector3(-0.4f, 0.4f, -0.4f), new Vector3(0.4f, -0.4f, -0.4f) };
            shard = Build("shard", new[] { p[2], p[0], p[1], p[0], p[2], p[3], p[1], p[3], p[2], p[0], p[3], p[1] }, null, new[] { 0, 2, 1, 3, 5, 4, 6, 8, 7, 9, 11, 10 }, true);
            nut = Turned("nut", 6, new[] { new Vector2(0, -0.15f), new Vector2(0.35f, -0.15f), new Vector2(0.35f, 0.15f), new Vector2(0, 0.15f) });
            // Kubbe: birim kürenin üst 0,58π'si; Dome gölgelendiricisi yönü köşenin kendisinden okur
            const int around = 48, down = 20; var v = new List<Vector3>(); var ix = new List<int>();
            for (int j = 0; j <= down; j++) for (int i = 0; i <= around; i++) { float a = Mathf.PI * 2 * i / around, b = Mathf.PI * 0.58f * j / down; v.Add(new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b))); }
            for (int j = 0; j < down; j++) for (int i = 0; i < around; i++) { int o = j * (around + 1) + i; ix.AddRange(new[] { o, o + around + 1, o + 1, o + 1, o + around + 1, o + around + 2 }); }
            dome = Build("dome", v.ToArray(), null, ix.ToArray()); dome.SetNormals(v);
            // Savruluş: 2,3 radyanlık halka dilimi, x hedefin yönü, y yukarı
            var fv = new List<Vector3>(); var fu = new List<Vector2>(); var fi = new List<int>(); const int cuts = 48;
            for (int i = 0; i <= cuts; i++) { float a = 2.3f * i / cuts; foreach (float r in new[] { 0.40f, 0.86f }) { fv.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0)); fu.Add(new Vector2(1 - a / 2.3f, (r - 0.40f) / 0.46f)); } }
            for (int i = 0; i < cuts; i++) { int o = i * 2; fi.AddRange(new[] { o, o + 1, o + 2, o + 2, o + 1, o + 3 }); }
            fan = Build("fan", fv.ToArray(), fu.ToArray(), fi.ToArray());
            // Zincir halkası: x yönünde uzun
            var lv = new List<Vector3>(); var ln = new List<Vector3>(); var li = new List<int>(); const int ring = 14, thick = 8;
            for (int i = 0; i <= ring; i++) for (int j = 0; j <= thick; j++) { float a = Mathf.PI * 2 * i / ring, b = Mathf.PI * 2 * j / thick; var c = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); var n = c * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b); var q = c * 0.032f + n * 0.0105f; lv.Add(new Vector3(q.x * 1.45f, q.y, q.z)); ln.Add(n); }
            for (int i = 0; i < ring; i++) for (int j = 0; j < thick; j++) { int o = i * (thick + 1) + j; li.AddRange(new[] { o, o + thick + 1, o + 1, o + 1, o + thick + 1, o + thick + 2 }); }
            link = Build("link", lv.ToArray(), null, li.ToArray()); link.SetNormals(ln);
        }
        static Mesh Build(string name, Vector3[] v, Vector2[] uv, int[] index, bool normals = false)
        {
            var m = new Mesh { name = "RaidFx " + name, hideFlags = HideFlags.DontSave }; m.SetVertices(v); if (uv != null) m.SetUVs(0, uv); m.SetTriangles(index, 0); if (normals) m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        static Mesh Turned(string name, int sides, Vector2[] profile)
        {
            var v = new List<Vector3>(); var ix = new List<int>();
            for (int s = 0; s < sides; s++) for (int p = 0; p + 1 < profile.Length; p++)
            {
                float a = Mathf.PI * 2 * s / sides, b = Mathf.PI * 2 * (s + 1) / sides; int o = v.Count; Vector3 P(float t, Vector2 q) => new Vector3(Mathf.Cos(t) * q.x, q.y, Mathf.Sin(t) * q.x);
                v.Add(P(a, profile[p])); v.Add(P(a, profile[p + 1])); v.Add(P(b, profile[p + 1])); v.Add(P(b, profile[p])); ix.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 });
            }
            return Build(name, v.ToArray(), null, ix.ToArray(), true);
        }
        static Mesh Primitive(PrimitiveType kind) { var go = GameObject.CreatePrimitive(kind); var m = Instantiate(go.GetComponent<MeshFilter>().sharedMesh); m.hideFlags = HideFlags.DontSave; if (Application.isPlaying) Destroy(go); else DestroyImmediate(go); return m; }
    }
}
