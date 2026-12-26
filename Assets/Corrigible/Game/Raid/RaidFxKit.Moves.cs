using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Hamlelerin tamamı. Süreler <c>hedef/efektler.mp4</c>'teki kliplerin süreleridir. Her biri çağrıldığı anda başlar ve kendi kendine biter;
    /// değer döndürenler darbenin indiği anı (sn) söyler, bekleyen koda o kadar bekletilir. Kare listeleri dünya noktasıdır (karenin ortası, zemin).
    /// <c>side</c>: hamleyi yapan taraf. Tutsağın komutu <see cref="Palette.Team"/>, sızmacının vuruşu <see cref="Palette.Machine"/> olur; kırmızı yalnız YZ'nindir.
    /// </summary>
    public sealed partial class RaidFxKit
    {
        /// <summary>Merminin hızı, birim/sn.</summary>
        public const float BulletSpeed = 24;
        const float Shot = BulletSpeed;
        static Color32 Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        static Color Tint(Palette side) => side == Palette.Team ? new Color(0.107f, 1, 0.323f) : new Color(1, 0.102f, 0.023f);
        static readonly Color ShellRed = Hex(0xA8261C), Brass = Hex(0xC8923E), CaseDark = Hex(0x2A3036), FogGreen = Hex(0x3E6B52);

        // ---------- Atış (dron, zırhlı dron, taret, tutsağın komutu) ----------
        /// <summary>
        /// Namludan hedefe <paramref name="rounds"/> izli mermi: namlu alevi, kovan, isabette kıvılcım ve toz. <paramref name="twin"/>: iki namlu sırayla.
        /// İlk merminin değdiği anı döndürür. Nişan ışını için önce <see cref="Laser"/>. <paramref name="hits"/> değilse (sis yuttu) isabet çizilmez.
        /// </summary>
        public float Gun(Vector3 muzzle, Vector3 target, Palette palette, int rounds = 3, float gap = 0.075f, bool twin = false, float power = 1, Smoke smoke = Smoke.Powder, int seed = 1, bool hits = true)
        {
            var d = target - muzzle; float length = d.magnitude; if (length < 0.05f) return 0; var n = d / length; var side = new Vector3(-n.z, 0, n.x); float fly = length / Shot;
            for (int i = 0; i < rounds; i++)
            {
                float at = i * gap, off = twin ? (i % 2 == 1 ? 0.078f : -0.078f) : 0; var a = muzzle + side * off; var b = target + side * (off * 0.5f) + Vector3.up * ((i - 1) * 0.035f);
                Muzzle(a, n, 0.62f * power, palette, i * 3 + seed, at);
                Glow(a + n * 0.08f, 0.55f * power, palette, 0.07f, t => new Shine(1.5f * (1 - t / 0.07f), 0.3f), at);
                Streak(palette, fly + 0.035f, t => { float head = Mathf.Min(length, Shot * (t + 0.012f)), tail = Mathf.Max(0, head - 1); return new Line(a + n * tail, a + n * head, 0.085f * power, head >= length ? 0.6f : 1.15f); }, at);
                if (hits) Sparks(b, new SparkLook { Count = 11, Speed = new Vector2(1.4f, 4.6f), Axis = Vector3.up * 0.7f - n, Spread = 1, Life = new Vector2(0.14f, 0.42f), Seed = seed * 10 + i, Width = 0.010f * power, Palette = palette == Palette.Machine ? Palette.Fire : palette, Power = 3 }, at + fly);
                if (hits) Glow(b, 0.40f * power, palette, 0.10f, t => new Shine(1.7f * Mathf.Pow(1 - t / 0.1f, 1.5f), 0.45f * (1 - t / 0.1f)), at + fly);
                Casing(a - n * 0.22f, i + seed * 9, at);
            }
            if (hits) Sheet("toz", new Vector3(target.x, target.y * 0.45f, target.z), new SheetLook { Size = 0.55f, Smoke = smoke, Cover = t => 0.55f, Speed = 1.1f }, fly);
            float end = (rounds - 1) * gap + fly + 0.12f; var tint = Tint(palette);
            Add(0, end, (t, k) => Lamp(2, t < fly || !hits ? muzzle : target, tint, 2.2f * power * (0.5f + 0.5f * Mathf.Sin(t / gap * Mathf.PI * 2))));
            return fly;
        }

        void Casing(Vector3 from, int seed, float delay)
        {
            var r = new System.Random(seed); var v = new Vector3(0.9f * ((float)r.NextDouble() - 0.5f), 1.6f + (float)r.NextDouble(), 0.9f * ((float)r.NextDouble() - 0.5f));
            Flying(tube, Brass, new Vector3(0.016f, 0.014f, 0.016f), 1.2f, t => { float x = Mathf.Min(t, 0.52f); return new Vector3(from.x + v.x * x, Mathf.Max(0.012f, from.y + v.y * t - 4.9f * t * t), from.z + v.z * x); }, t => { float x = Mathf.Min(t, 0.52f); return Quaternion.Euler(x * 1200, x * 745, 57); }, delay);
        }

        /// <summary>Küçük isabet: levye dışındaki yakın vuruşta ve halatın takılmasında.</summary>
        public void Hit(Vector3 at, Vector3 direction, Palette palette, float power = 1)
        {
            Sparks(at, new SparkLook { Count = 16, Speed = new Vector2(1.4f, 4.2f), Axis = Vector3.up * 0.7f - direction, Spread = 1, Life = new Vector2(0.15f, 0.45f), Seed = 5, Width = 0.010f * power, Palette = palette });
            Glow(at, 0.55f * power, palette, 0.10f, t => new Shine(1.6f * (1 - t / 0.1f), 0.4f));
            Sheet("toz", new Vector3(at.x, 0, at.z), new SheetLook { Size = 0.6f, Smoke = Smoke.Dust, Cover = t => 0.6f });
        }

        // ---------- Patlama ----------
        /// <summary>
        /// Artı biçiminde patlama: patlayan robot, kırılan soğutma ünitesi, varil. Duman beş kareye kollanır; <paramref name="struck"/> merkez ve
        /// tahtadaki dört komşu (kareleri parlar).
        /// </summary>
        public void BlastCross(Vector3 tile, IReadOnlyList<Vector3> struck)
        {
            Sheet("patlama_arti", tile, new SheetLook { Towards = 0.9f, Fire = t => 0.9f - 0.30f * S(0.02f, 0.07f, t) + 0.25f * S(0.15f, 0.5f, t), Heat = t => 1 - 0.42f * S(0.02f, 0.08f, t) + 0.30f * S(0.12f, 0.5f, t) });
            SheetLight("patlama_arti", tile, 0, 20);
            Glow(tile + Vector3.up * 0.4f, 2.2f, Palette.Fire, 0.16f, t => new Shine(1.6f * Sq(1 - t / 0.16f), 0.4f * (1 - t / 0.16f)));
            Shock(tile, Palette.Fire, 0.30f, true);
            foreach (var s in struck) Tile(s, Palette.Fire, 0.55f, t => new Shine(1.7f * Sq(1 - t / 0.55f), 0.6f * (1 - t / 0.55f), 0.95f - t * 0.9f), (s - tile).sqrMagnitude > 0.1f ? 0.05f : 0);
            Sparks(tile + Vector3.up * 0.35f, new SparkLook { Count = 46, Speed = new Vector2(3, 8.5f), Spread = 1.45f, Life = new Vector2(0.35f, 1), Seed = 3, Width = 0.014f });
            Debris(tile + Vector3.up * 0.35f, 14, 2);
            Scorch("iz_arti", tile, 3.6f, 0, 1, 0.62f, 2.4f, 0.03f);
        }

        /// <summary>Tek karelik patlama: havan mermisi, dinamit, yıkılan makine.</summary>
        public void BlastOne(Vector3 tile, float size = 1, int seed = 4, int pieces = 9, bool mark = true, float delay = 0, Color[] colors = null)
        {
            Sheet("patlama_tek", tile, new SheetLook { Size = size, Towards = 0.6f, Fire = t => 0.95f - 0.25f * S(0.02f, 0.06f, t) + 0.2f * S(0.1f, 0.4f, t), Heat = t => 1 - 0.40f * S(0.015f, 0.06f, t) + 0.32f * S(0.08f, 0.35f, t) }, delay);
            SheetLight("patlama_tek", tile, 1, 11, delay);
            Glow(tile + Vector3.up * 0.25f, 1.3f * size, Palette.Fire, 0.12f, t => new Shine(1.5f * Sq(1 - t / 0.12f), 0.4f * (1 - t / 0.12f)), delay);
            Tile(tile, Palette.Fire, 0.45f, t => new Shine(1.6f * Sq(1 - t / 0.45f), 0.6f * (1 - t / 0.45f), 0.95f - t), delay);
            Sparks(tile + Vector3.up * 0.2f, new SparkLook { Count = 28, Speed = new Vector2(2.4f, 6.5f), Spread = 1.3f, Life = new Vector2(0.25f, 0.75f), Seed = seed }, delay);
            Debris(tile + Vector3.up * 0.2f, pieces, seed, colors, delay);
            if (mark) Scorch("iz_tek", tile, 1.45f, seed * 57, 0.95f, 0.55f, 1.6f, delay + 0.02f);
        }

        /// <summary>Patlayan robotun uyarısı boyunca atma: 0-1 (üç vuruş, gittikçe hızlanır). Robotun boyu 1 + 0,07·u + 0,05·atma, halkası atmayla parlar.</summary>
        public static float WarnBeat(float u) => Sq(Mathf.Max(0, Mathf.Sin((u * u * 3 + 0.02f) * Mathf.PI * 2)));

        /// <summary>Patlamadan önce: beş karenin içi üç kez atar, çekirdek parlar.</summary>
        public void Warn(Vector3 tile, IReadOnlyList<Vector3> struck, float seconds = 0.9f, Palette side = Palette.Machine)
        {
            foreach (var s in struck) Tile(s, side, seconds, t => { float b = WarnBeat(t / seconds); return new Shine(0.16f + 0.75f * b, 0.10f + 0.25f * b, 0.55f); });
            Glow(tile + Vector3.up * 0.42f, 0.9f, Palette.Fire, seconds, t => { float u = t / seconds, b = WarnBeat(u); return new Shine(1.1f * b * (0.4f + u), 0.15f * b); });
        }

        // ---------- Havan ----------
        /// <summary>
        /// Havan: namludan duman ve alev, mermi izle yükselir, hedef karede halka kapanır, inince tek karelik patlama. Uçuşun süresini döndürür.
        /// Robotun gövdesi atıştan önce 0,3 sn'de %5 çömelir, atışta %10 ezilip salınır; <c>namlu</c> düğümü 0,11 birim geri teper (üs −9).
        /// </summary>
        public float Mortar(Vector3 muzzle, Vector3 target, float flight = 0.95f, float height = 1.75f, bool blast = true, Vector3 shooter = default)
        {
            Sheet("namlu_dumani", muzzle + Vector3.down * 0.62f, new SheetLook { Size = 0.95f, Smoke = Smoke.Powder, Fire = t => 0.9f, Heat = t => 0.8f });
            Glow(muzzle, 1, Palette.Fire, 0.12f, t => new Shine(1.7f * (1 - t / 0.12f), 0.35f));
            Add(0, 0.22f, (t, k) => Lamp(2, muzzle + Vector3.up * 0.15f, new Color(1, 0.323f, 0.069f), 6 * Sq(1 - t / 0.22f)));
            Sheet("toz", new Vector3(shooter == default ? muzzle.x : shooter.x, 0, shooter == default ? muzzle.z : shooter.z), new SheetLook { Size = 0.8f, Smoke = Smoke.Dust, Cover = t => 0.7f });
            Vector3 P(float k) => Vector3.Lerp(muzzle, target, k) + Vector3.up * (4 * height * k * (1 - k));
            Quaternion Look(float t) { float k = t / flight; return Quaternion.FromToRotation(Vector3.up, P(Mathf.Min(1, k + 0.02f)) - P(Mathf.Max(0, k - 0.02f))); }
            Flying(ball, ShellRed, new Vector3(0.15f, 0.255f, 0.15f), flight, t => P(t / flight), Look);
            Streak(Palette.Fire, flight, t => { float k = t / flight; return new Line(P(Mathf.Max(0, k - 0.13f)), P(k), 0.045f, 0.8f); }, 0.03f);
            for (int i = 1; i <= 15; i++) Puff(P(i / 16f), 0.20f + 0.05f * ((i - 1) % 3), Smoke.Powder, 0.55f, 0.75f, i / 16f * flight);
            var ground = new Vector3(target.x, 0, target.z); AimRing(ground, flight); Shade(t => P(t / flight), flight);
            if (blast) BlastOne(ground, 1, 4, 9, true, flight);
            return flight;
        }

        // ---------- Alev ----------
        /// <summary>
        /// Alev robotu: <paramref name="nozzle"/> memenin ucu, <paramref name="direction"/> tahta ekseni, <paramref name="tiles"/> vurulan kareler (en çok iki).
        /// Alev yaprağı kameradan uzağa ve yakına giden iki yön için ayrıdır, öteki ikisi aynası. Alevin ilk kareye değdiği anı döndürür.
        /// </summary>
        public float Flame(Vector3 nozzle, Vector3 direction, IReadOnlyList<Vector3> tiles)
        {
            bool away = Vector3.Dot(direction, view.transform.up) > 0, left = Vector3.Dot(direction, view.transform.right) < 0;
            Sheet(away ? "alev_yukari" : "alev_asagi", new Vector3(nozzle.x, 0, nozzle.z) - direction * 0.06f, new SheetLook { Mirror = left, Fire = t => 1.7f, Heat = t => 0.86f, Towards = 0.75f });
            Add(0, 1.25f, (t, k) => { float g = S(0, 0.25f, t) * (1 - S(0.45f, 1.25f, t)); var at = nozzle + direction * (0.35f + S(0, 0.25f, t)); at.y = 0.62f; Lamp(0, at, new Color(1, 0.46f, 0.14f), 5.5f * g * (1 + 0.22f * Mathf.Sin(t * 57) * Mathf.Sin(t * 31))); });
            for (int i = 0; i < tiles.Count; i++)
            {
                float life = 1.5f - i * 0.1f; Tile(tiles[i], Palette.Fire, 1.4f - i * 0.08f, t => { float g = 1 - S(0.35f, 1.3f, t); return new Shine(0.55f * g, 0.30f * g, 0.60f); }, 0.10f + i * 0.08f);
                Scorch("iz_tek", tiles[i], 1.40f, 57 * (1 + i), 0.85f, 0.60f, 2.6f, 0.15f + i * 0.1f);
                Sheet("ates_dongu", tiles[i], new SheetLook { Seconds = life, Size = 0.62f, Towards = 0.45f, Speed = 1.1f, Fire = t => 1.25f * S(0, 0.2f, t) * (1 - S(0.9f, 1.4f, t)) }, 0.42f + i * 0.1f);
            }
            if (tiles.Count > 0) Sparks(tiles[0] + Vector3.up * 0.3f, new SparkLook { Count = 22, Speed = new Vector2(1.5f, 4), Axis = direction + Vector3.up * 0.9f, Spread = 0.8f, Life = new Vector2(0.4f, 0.9f), Gravity = 3, Seed = 8, Width = 0.009f }, 0.1f);
            return 0.22f;
        }

        // ---------- Kırağı ----------
        /// <summary>
        /// Kırağı dronu: buzlu üfleme, hedefte artı biçiminde buz bulutu, zeminde büyüyen kristal. Buz <see cref="Thaw"/>'a kadar durur (iki tur).
        /// Değdiği anı döndürür.
        /// </summary>
        public float Frost(Vector3 muzzle, Vector3 tile, int key, bool hits = true)
        {
            const float fly = 0.20f; var b = tile + Vector3.up * 0.28f;
            for (int i = 0; i < 10; i++) { float k = i / 10f; var p = Vector3.Lerp(muzzle, b, k); p.y -= 0.14f; Puff(p, 0.26f + 0.34f * k, Smoke.Ice, 0.75f, 0.62f, k * fly); }
            for (int i = 0; i < 3; i++) { float w = 0.05f - 0.012f * i; Streak(Palette.Emp, fly + 0.02f, t => { float k = Mathf.Min(1, t / fly); return new Line(Vector3.Lerp(muzzle, b, Mathf.Max(0, k - 0.28f)), Vector3.Lerp(muzzle, b, k), w, 1); }, i * 0.035f); }
            if (!hits) return fly;
            Sheet("buz_arti", tile, new SheetLook { Smoke = Smoke.Ice, Towards = 0.8f, SmokeLight = 1.05f, Speed = 1.15f, Cover = t => 0.84f * (1 - 0.55f * S(0.35f, 1, t)) }, fly);
            Glow(tile + Vector3.up * 0.3f, 1.3f, Palette.Emp, 0.2f, t => new Shine(1.3f * Sq(1 - t / 0.2f), 0.3f * (1 - t / 0.2f)), fly);
            Sparks(tile + Vector3.up * 0.25f, new SparkLook { Count = 34, Speed = new Vector2(2, 5.4f), Spread = 1.4f, Life = new Vector2(0.3f, 0.8f), Palette = Palette.Emp, Seed = 6, Width = 0.010f, Power = 2 }, fly);
            Add(fly, 0.5f, (t, k) => Lamp(1, tile + Vector3.up * 0.7f, new Color(0.212f, 0.658f, 1), 7 * Sq(1 - t / 0.5f)));
            Freeze(tile, key, fly + 0.02f); return fly;
        }

        readonly Dictionary<int, Effect> ices = new Dictionary<int, Effect>();
        /// <summary>Zemindeki buz. Kayıttan yüklenen tahtada <paramref name="grown"/> ile büyümesi atlanır.</summary>
        public void Freeze(Vector3 tile, int key, float delay = 0, bool grown = false)
        {
            if (ices.TryGetValue(key, out var old) && old.Alive && old.FadeAt < 0) return;
            var s = NewShape(Mode.Ice, 1, Palette.Emp, assets.Texture("iz_buz")); var place = Ground(tile, 3, 0.0065f);
            ices[key] = Add(delay, float.PositiveInfinity, (t, k) => { s.P0((grown ? 1.05f : Mathf.Pow(Mathf.Clamp01(t / 0.62f), 0.8f) * 1.05f) * 1.1f, k); s.Matrix = Board * place; Draw(s); });
        }
        /// <summary>Buz çözülür.</summary>
        public void Thaw(int key) { if (ices.TryGetValue(key, out var e)) { Fade(e, 0.8f); ices.Remove(key); } }

        // ---------- EMP ----------
        /// <summary>
        /// EMP kapsülü ya da sis bombası elden hedefe: katı kapsül döne döne gider, ardında ışık izi. Uçuşun süresi <paramref name="seconds"/>.
        /// </summary>
        public void Throw(Vector3 hand, Vector3 target, float seconds, bool emp, float height = 0.75f)
        {
            Vector3 P(float k) => Vector3.Lerp(hand, target, k) + Vector3.up * (4 * height * k * (1 - k)); Quaternion Turn(float t) => Quaternion.Euler(t * 917, 0, t * 630);
            Flying(tube, emp ? CaseDark : FogGreen, new Vector3(0.09f, 0.08f, 0.09f), seconds, t => P(t / seconds), Turn);
            if (emp) Flying(tube, Hex(0x0A2A44), new Vector3(0.096f, 0.025f, 0.096f), seconds, t => P(t / seconds), Turn, 0, new Color(0.120f, 1.42f, 3));
            Shade(t => P(t / seconds), seconds);
            if (emp) Streak(Palette.Emp, seconds, t => { float k = t / seconds; return new Line(P(Mathf.Max(0, k - 0.22f)), P(k), 0.035f, 0.8f); });
            else for (int i = 0; i < 6; i++) { float k = 0.11f + i * 0.145f; Puff(P(k), 0.17f, Smoke.Fog, 0.6f, 0.6f, k * seconds); }
        }

        /// <summary>
        /// EMP'nin darbesi: ortada mavi parlama, artı biçiminde halka, <paramref name="struck"/> karelerinin çelik derzlerinde yürüyen şimşek.
        /// <paramref name="bodies"/> vurulan makinelerin gövdesi (küçük arklar onlarla gider; null olabilir).
        /// </summary>
        public void Emp(Vector3 tile, IReadOnlyList<Vector3> struck, IReadOnlyList<Transform> bodies = null)
        {
            Glow(tile + Vector3.up * 0.35f, 1.55f, Palette.Emp, 0.20f, t => new Shine(1.7f * Sq(1 - t / 0.20f), 0.4f * (1 - t / 0.20f)));
            Shock(tile, Palette.Emp, 0.38f, true, 0, 2.4f, 0.22f);
            Add(0, 0.75f, (t, k) => { var r = new System.Random((int)(t * 26) + 3); Lamp(0, tile + Vector3.up * 0.55f, new Color(0.089f, 0.479f, 1), 15 * Mathf.Pow(1 - t / 0.75f, 1.6f) * (0.45f + 0.85f * (float)r.NextDouble())); });
            foreach (var s in struck) Tile(s, Palette.Emp, 0.6f, t => new Shine(1.3f * Sq(1 - t / 0.6f), 0.45f * (1 - t / 0.6f), 0.8f), (s - tile).sqrMagnitude > 0.1f ? 0.06f : 0);
            int i = 0; foreach (var (a, b) in Seams(struck))
            {
                Arc(0.15f, 0.76f, (t, r) => new Line(a, b, 0, (r.NextDouble() < 0.26 ? 0.15f : 1.25f) * (1 - S(0.35f, 0.74f, t))), t => S(0, 0.12f, t) * 1.05f, i + 1, 0.02f + i % 4 * 0.02f); i++;
            }
            if (bodies != null) for (int j = 0; j < bodies.Count; j++) for (int n = 0; n < 4; n++)
            {
                var body = bodies[j]; if (body == null) continue;
                Arc(0.085f, 0.91f, (t, r) =>
                {
                    float N() => (float)r.NextDouble() - 0.5f; var c = body != null ? body.position : tile; Vector3 P() => new Vector3(c.x + N() * 0.52f, 0.42f + N() * 0.40f, c.z + N() * 0.52f);
                    return new Line(P(), P(), 0, (r.NextDouble() < 0.35 ? 0 : 1.2f) * (1 - S(0.5f, 0.9f, t)));
                }, null, j * 10 + n + 20, 0.04f + n * 0.03f);
            }
            Sparks(tile + Vector3.up * 0.3f, new SparkLook { Count = 26, Speed = new Vector2(1.5f, 5), Spread = 1.4f, Life = new Vector2(0.2f, 0.6f), Palette = Palette.Emp, Seed = 12, Width = 0.010f });
        }

        /// <summary>Karelerin kenarları, aynı doğruda art arda gelenler birleşik: şimşek plakaların arasındaki derzde yürür.</summary>
        static List<(Vector3, Vector3)> Seams(IReadOnlyList<Vector3> tiles)
        {
            // Kenarın iki katı alınınca kare ortaları tek, köşeler çift sayıya düşer
            var flat = new HashSet<(int, int)>(); var tall = new HashSet<(int, int)>(); if (tiles.Count == 0) return new List<(Vector3, Vector3)>();
            var o = tiles[0]; foreach (var t in tiles) { int x = Mathf.RoundToInt(t.x - o.x), z = Mathf.RoundToInt(t.z - o.z); flat.Add((x, z)); flat.Add((x, z + 1)); tall.Add((x, z)); tall.Add((x + 1, z)); }
            var lines = new List<(Vector3, Vector3)>(); Vector3 P(int x, int z) => new Vector3(o.x - 0.5f + x, 0.02f, o.z - 0.5f + z);
            foreach (var (x, z) in flat) { if (flat.Contains((x - 1, z))) continue; int e = x + 1; while (flat.Contains((e, z))) e++; lines.Add((P(x, z), P(e, z))); }
            foreach (var (x, z) in tall) { if (tall.Contains((x, z - 1))) continue; int e = z + 1; while (tall.Contains((x, e))) e++; lines.Add((P(x, z), P(x, e))); }
            return lines;
        }

        // ---------- Sis ----------
        readonly Dictionary<int, Effect> clouds = new Dictionary<int, Effect>(), openings = new Dictionary<int, Effect>();
        /// <summary>Karenin sis bulutu: açılır, sonra <see cref="ClearFog"/>'a kadar döner. <paramref name="open"/> değilse (önizleme, kayıttan yükleme) açılışı atlar.</summary>
        public void Fog(Vector3 tile, int key, bool open, float cover = 1)
        {
            if (clouds.TryGetValue(key, out var old) && old.Alive && old.FadeAt < 0) return;
            float wait = 0; if (open) { openings[key] = Sheet("sis_acilis", tile, new SheetLook { Size = 1.05f, Smoke = Smoke.Fog, Towards = 0.6f, Speed = 1.5f, OnBoard = true, Cover = t => cover }); wait = 24 / 15f / 1.5f - 0.02f; }
            var cloud = Sheet("sis_dongu", tile, new SheetLook { Size = 1.05f, Smoke = Smoke.Fog, Towards = 0.6f, OnBoard = true, Cover = t => cover }, wait);
            if (cloud != null) clouds[key] = cloud;
        }
        public bool HasFog(int key) => clouds.TryGetValue(key, out var e) && e.Alive && e.FadeAt < 0;
        public void ClearFog(int key)
        {
            if (clouds.TryGetValue(key, out var e)) { Fade(e, 0.5f); clouds.Remove(key); }
            if (openings.TryGetValue(key, out var o)) { Fade(o, 0.5f); openings.Remove(key); }
        }

        // ---------- Levye ----------
        /// <summary>Levyenin darbesi: omuzdan hedefe savruluş, değdiği yerde yıldız gibi altı çizgi ve kıvılcım. Darbe anında çağrılır.</summary>
        public void Crowbar(Vector3 shoulder, Vector3 hit, Palette side = Palette.Team)
        {
            var dir = hit - shoulder; dir.y = 0; dir.Normalize(); var s = NewShape(Mode.Swipe, 21, side, null, null, fan);
            s.Block.SetVector(TintId, side == Palette.Team ? new Vector4(0.35f, 1, 0.62f, 1) : new Vector4(1, 0.16f, 0.07f, 1));
            s.Matrix = Matrix4x4.TRS(shoulder - dir * 0.05f - Vector3.up * 0.12f, Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up), Vector3.up) * Quaternion.Euler(14, 9, -26), Vector3.one);
            Add(0, 0.20f, (t, k) => { s.P0(1.75f * Mathf.Pow(t / 0.20f, 0.8f)); Draw(s); });
            Glow(hit, 0.42f, Palette.Fire, 0.10f, t => new Shine(2.2f * Sq(1 - t / 0.10f), 0.5f * (1 - t / 0.10f)), 0.05f);
            for (int i = 0; i < 6; i++) { float a = i * 1.047f + 0.3f; var d = view.transform.right * Mathf.Cos(a) + view.transform.up * Mathf.Sin(a); Streak(Palette.Fire, 0.08f, t => { float k = t / 0.08f; return new Line(hit + d * (0.06f + 0.16f * k), hit + d * (0.14f + 0.34f * k), 0.03f * (1 - k * 0.6f), 1.3f * (1 - k)); }, 0.05f); }
            Sparks(hit, new SparkLook { Count = 24, Speed = new Vector2(2, 6), Axis = dir + Vector3.up * 0.8f, Spread = 1, Life = new Vector2(0.2f, 0.6f), Seed = 9 }, 0.05f);
            Add(0.05f, 0.14f, (t, k) => Lamp(2, hit + Vector3.up * 0.2f - dir * 0.1f, new Color(1, 0.871f, 0.631f), 7 * Sq(1 - t / 0.14f)));
        }

        // ---------- Zincir (kilitleyici, çapa) ----------
        /// <summary>
        /// İki uç arasında çelik zincir; uçlar her karede okunur. İlk <paramref name="flight"/> saniyede gergin gider, sonra sarkıp salınır. Ucundaki çene ya da
        /// çapa modelin kendi düğümüdür (<c>cene</c>, <c>capa</c>): tahta onu b'nin yerinde taşır.
        /// </summary>
        public Effect Chain(Func<Vector3> a, Func<Vector3> b, float seconds, float flight)
        {
            const int max = 128; const float pitch = 0.072f; var place = new Matrix4x4[max]; var paint = Paint(Hex(0x9AA2A6));
            return Add(0, seconds, (t, k) =>
            {
                var p = a(); var q = b(); float length = Vector3.Distance(p, q); int n = Mathf.Min(max, Mathf.FloorToInt(length / pitch)); if (n < 1) return;
                var along = Quaternion.FromToRotation(Vector3.right, (q - p) / length); float sag = t < flight ? 0 : 0.10f * Mathf.Exp(-(t - flight) * 5) * Mathf.Cos((t - flight) * 26) + 0.015f;
                for (int i = 0; i < n; i++) { float s = (i + 0.5f) / n; place[i] = Matrix4x4.TRS(Vector3.Lerp(p, q, s) + Vector3.down * (sag * 4 * s * (1 - s)), i % 2 == 1 ? along * Quaternion.Euler(90, 0, 0) : along, Vector3.one * k); }
                var rp = new RenderParams(assets.solid) { camera = view, matProps = paint, worldBounds = Everywhere, layer = gameObject.layer, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true };
                Graphics.RenderMeshInstanced(rp, link, 0, place, n);
            });
        }

        /// <summary>Kilidin kapanması: çenenin indiği karede kıvılcım, toz ve kare parlaması.</summary>
        public void Clamp(Vector3 tile, Palette side = Palette.Machine)
        {
            Glow(tile + Vector3.up * 0.16f, 0.55f, side, 0.12f, t => new Shine(1.5f * (1 - t / 0.12f), 0.4f));
            Sparks(tile + Vector3.up * 0.14f, new SparkLook { Count = 22, Speed = new Vector2(1.6f, 4.6f), Spread = 1.5f, Life = new Vector2(0.15f, 0.5f), Seed = 7, Width = 0.010f });
            Sheet("toz", tile, new SheetLook { Size = 0.85f, Smoke = Smoke.Dust, Cover = t => 0.8f });
            Tile(tile, side, 0.5f, t => new Shine(1.2f * Sq(1 - t / 0.5f), 0.4f * (1 - t / 0.5f), 0.6f));
        }

        // ---------- Kalkan ----------
        /// <summary>Kalkan dronu: üç kısa ark hedefe gider, üstünde altıgen örgülü kubbe açılıp söner.</summary>
        public void Shield(Vector3 from, Vector3 tile, Palette side = Palette.Machine, float seconds = 1.65f)
        {
            var to = tile + Vector3.up * 0.55f;
            for (int i = 0; i < 3; i++) Arc(0.10f, 0.42f, (t, r) => new Line(from, to, 0, (r.NextDouble() < 0.25 ? 0.3f : 1) * (1 - S(0.25f, 0.4f, t))), null, 40 + i, i * 0.02f, side);
            var s = NewShape(Mode.Dome, 21, side, null, null, dome); s.Block.SetVector(TintId, side == Palette.Team ? new Vector4(0.107f, 1, 0.323f, 1) : new Vector4(1, 0.16f, 0.07f, 1)); s.Matrix = Matrix4x4.TRS(tile + Vector3.up * 0.20f, Quaternion.identity, new Vector3(0.52f, 0.52f * 1.32f, 0.52f));
            Add(0.10f, seconds, (t, k) => { s.P0((1 + 1.5f * Mathf.Exp(-t * 9)) * (1 - S(seconds - 0.5f, seconds, t)), Mathf.Clamp01(t / 0.32f) * 1.6f); Draw(s); });
            Add(0, 0.6f, (t, k) => Lamp(1, tile + Vector3.up * 0.8f, Tint(side), 5 * Mathf.Sin(Mathf.Min(1, t / 0.6f) * Mathf.PI)));
            Tile(tile, side, 0.6f, t => new Shine(0.9f * (1 - t / 0.6f), 0.3f * (1 - t / 0.6f), 0.6f), 0.1f);
        }

        // ---------- İtki ----------
        /// <summary>İtki dronu: hava huzmesi ve yerden kalkan toz; <paramref name="reach"/> hedefe uzaklık. Hedefe değdiği anı döndürür (kayma o anda başlar).</summary>
        public float Thrust(Vector3 fan, Vector3 direction, float reach)
        {
            var r = new System.Random(77); float R() => (float)r.NextDouble(); var side = new Vector3(-direction.z, 0, direction.x); float length = reach + 0.1f;
            for (int i = 0; i < 26; i++)
            {
                float a = R() * Mathf.PI * 2, r0 = 0.08f + 0.13f * R(), r1 = r0 + 0.10f + 0.10f * R(), at = R() * 0.22f, speed = 14 + 6 * R(), tail = 0.5f + 0.5f * R();
                Vector3 P(float x) => fan + direction * x + (Vector3.up * Mathf.Sin(a) + side * Mathf.Cos(a)) * Mathf.Lerp(r0, r1, x / length);
                Streak(Palette.Weld, length / speed, t => { float x = Mathf.Min(length, speed * t); return new Line(P(Mathf.Max(0, x - tail)), P(x), 0.016f, 0.55f); }, at);
            }
            int puffs = Mathf.CeilToInt(reach / 0.3f); for (int i = 0; i < puffs; i++) Puff(new Vector3(fan.x, 0.02f, fan.z) + direction * (0.2f + i * 0.27f) + side * (i % 2 == 1 ? 0.12f : -0.12f), 0.26f + 0.02f * i, Smoke.Dust, 0.55f, 0.7f, 0.02f + i * 0.018f);
            Glow(fan, 0.7f, Palette.Weld, 0.2f, t => new Shine(1 - t / 0.2f, 0.2f)); return 0.12f;
        }

        // ---------- Yıkılış ----------
        /// <summary>
        /// Makinenin yıkılışı: gövde patlamada kaybolur, modelin alt parçaları (<c>rotor1-4, namlu, kol, kalkan, cene, capa, kurek, kol1-3, yavru, goz</c>) kopup
        /// yere düşer ve kararır; karede yanık izi ve küçük alev kalır, kare boştur. Gövdeyi çağıran gizler (0,1 sn sonra).
        /// </summary>
        public void Break(Transform body, Vector3 tile, bool sparks = true, float size = 1)
        {
            float at = sparks ? 0.30f : 0;
            if (sparks) for (int i = 0; i < 2; i++) { var p = tile + new Vector3(i == 1 ? -0.12f : 0.12f, 0.45f + 0.15f * i, 0.1f); Sparks(p, new SparkLook { Count = 9, Speed = new Vector2(1.2f, 3.4f), Life = new Vector2(0.12f, 0.3f), Seed = 31 + i, Width = 0.009f, Palette = Palette.Weld }, i * 0.13f); Glow(p, 0.5f, Palette.Weld, 0.08f, t => new Shine(1.6f * (1 - t / 0.08f), 0.3f), i * 0.13f); }
            BlastOne(tile, size, 6, 9, true, at);
            Sheet("ates_dongu", tile + Vector3.up * 0.02f, new SheetLook { Seconds = 2.1f, Size = 0.42f, Fire = t => 1.05f * (1 - S(0.5f, 1.8f, t)), Cover = t => 1 - S(1.3f, 2.0f, t) }, at + 0.30f);
            if (body != null) foreach (var part in body.GetComponentsInChildren<MeshFilter>()) if (part.transform != body && part.sharedMesh != null && part.TryGetComponent(out MeshRenderer skin)) Part(part, skin, at);
        }

        void Part(MeshFilter part, MeshRenderer skin, float delay)
        {
            var mesh = part.sharedMesh; var mats = skin.sharedMaterials; var world = part.transform.localToWorldMatrix; var centre = world.MultiplyPoint3x4(mesh.bounds.center); var turn = part.transform.rotation; var scale = part.transform.lossyScale; var off = Vector3.Scale(mesh.bounds.center, scale);
            var r = new System.Random(mesh.name.GetHashCode()); float R() => (float)r.NextDouble(); float a = R() * Mathf.PI * 2, rest = Mathf.Min(mesh.bounds.extents.x * scale.x, Mathf.Min(mesh.bounds.extents.y * scale.y, mesh.bounds.extents.z * scale.z)); const float g = 9.8f;
            var v = new Vector3(Mathf.Cos(a) * (0.5f + 0.5f * R()), 3 + 1.4f * R(), Mathf.Sin(a) * (0.5f + 0.5f * R())); var axis = new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f).normalized; float spin = (6 + 8 * R()) * Mathf.Rad2Deg, land = (v.y + Mathf.Sqrt(v.y * v.y + 2 * g * Mathf.Max(0, centre.y - rest))) / g;
            var block = new MaterialPropertyBlock(); block.SetVector(BaseColorId, new Vector4(0.42f, 0.42f, 0.42f, 1)); block.SetVector(EmissionId, new Vector4(0, 0, 0, 1)); // doğrusal: is karası, ışık sönük
            // Parçalar iki tur sonra değil, yenileri sırayı doldurunca kalkar
            parts.Enqueue(Add(delay, float.PositiveInfinity, (t, k) =>
            {
                float fall = Mathf.Min(t, land), s = Mathf.Max(0, t - land), x = fall + 0.10f * (1 - Mathf.Exp(-6 * s)); float y = t < land ? centre.y + v.y * t - g * t * t / 2 : rest + Mathf.Max(0, 0.9f * s - g * s * s / 2);
                var q = Quaternion.AngleAxis(spin * x, axis) * turn; var m = Matrix4x4.TRS(new Vector3(centre.x + v.x * x, y, centre.z + v.z * x) - q * off * k, q, scale * k);
                for (int i = 0; i < mesh.subMeshCount && i < mats.Length; i++) Graphics.RenderMesh(new RenderParams(mats[i]) { camera = view, matProps = block, worldBounds = Everywhere, layer = gameObject.layer, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true }, mesh, i, Board * m);
            }));
            while (parts.Count > PartLimit) Fade(parts.Dequeue(), 0.8f);
        }
    }
}
