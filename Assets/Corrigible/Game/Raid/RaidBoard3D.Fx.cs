using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Corrigible.Core;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Tahtanın efekt takımıyla (<see cref="RaidFxKit"/>) bağı (26 Aralık 2026, SonSalter_BaskinYenileme): namlu uçları, sis ve buzun durumla
    /// uzlaşması, makinenin ayrılan çenesi ve çapası, çömelme, şişme, ışıkların sönmesi ve kameranın sarsılması. Yalnız sunum. Takım yalnız
    /// oyunda çizer (<see cref="Fx"/>); beklemeler onsuz da aynıdır, düzenleme kipindeki testlerin zamanı değişmez.
    /// </summary>
    public sealed partial class RaidBoard3D
    {
        [Header("Efekt takımı (SonSalter_BaskinYenileme)")]
        [SerializeField] RaidFxKit fxKit;

        bool Fx => fxKit != null && Application.isPlaying;
        /// <summary>Efektin saati: hızlı makine evresinde 1,6. Kitin süresi gerçek saniyeye bununla bölünür.</summary>
        float FxRate => Pace < 1 ? 1.6f : 1;
        RaidFxKit Efx { get { fxKit.Rate = FxRate; return fxKit; } }
        /// <summary>Test erişimcisi: efekt takımı.</summary>
        public RaidFxKit FxKit => fxKit;

        static RaidFxKit.Palette Side(bool ours) => ours ? RaidFxKit.Palette.Team : RaidFxKit.Palette.Machine;
        /// <summary>Kitin süresi kadar bekler.</summary>
        WaitForSeconds FxWait(float seconds) => new WaitForSeconds(seconds / FxRate);

        /// <summary>Kare ve tahtadaki dört komşusu (patlama, EMP): karelerin ortası, zemin.</summary>
        static List<Vector3> Five(int x, int y)
        {
            var list = new List<Vector3> { W(x, y) };
            foreach (var a in Baskin.BlastArea(x, y)) list.Add(W(a.X, a.Y));
            return list;
        }

        /// <summary>Atışın çıktığı yer: modelin namlu ucu, figürün eli, yoksa gövdenin biraz üstü.</summary>
        static Vector3 MuzzleOf(RaidPiece p)
        {
            if (p.Muzzle != null) return p.Muzzle.position;
            if (p.Figure != null) return p.Figure.Hand;
            var at = p.Body.position + Vector3.up * 0.1f; if (at.y < 0.3f) at.y = 0.3f;
            return at;
        }

        /// <summary>Darbenin değdiği nokta: karedeki şeyin vurana bakan yüzü (gövde yüksekliğinde).</summary>
        Vector3 Contact(RaidPiece from, int x, int y)
        {
            var at = W(x, y);
            var dir = from != null ? at - from.transform.position : Vector3.zero; dir.y = 0;
            float inset = Roof(Key(x, y)) > 0 || objects.TryGetValue(Key(x, y), out var o) && o != null && o.gameObject.activeSelf ? 0.44f : 0.14f;
            return at + Vector3.up * 0.38f - (dir.sqrMagnitude > 1e-4f ? dir.normalized * inset : Vector3.zero);
        }

        // ---------- Son saldıran ve patlayanlar ----------
        /// <summary>Az önce saldıran makine (kalkanın kubbesi ondan çıkar) ve ekibin emrinde olduğu.</summary>
        RaidPiece lastAttacker;
        bool lastAttackerOurs;
        /// <summary>Son darbe havan ya da patlama: düşen makine ayrıca kıvılcım saçmaz.</summary>
        bool blownUp;
        /// <summary>Kendi patlamasında kaybolan robotlar: ardından gelen "die" ikinci kez patlatmaz.</summary>
        readonly HashSet<int> blown = new HashSet<int>();

        void ClearFx()
        {
            StopShake();
            lastAttacker = null; lastAttackerOurs = blownUp = false; blown.Clear(); iceKeys.Clear();
            ReturnParts();
            if (Fx) fxKit.Clear();
        }

        /// <summary>Artınca sönük kalan makinelerin ışığı hemen açılır (<see cref="DimLights"/>).</summary>
        int dimVersion;

        /// <summary>Hamle geri alındı: süren efekt, yanık izi ve parçalar tahtada kalmaz; sisi ve buzu ardından gelen <see cref="Sync"/> durumdan kurar.</summary>
        public void ForgetWrecks()
        {
            if (!Fx) return;
            fxKit.Clear(); iceKeys.Clear(); StopShake(); dimVersion++;
            foreach (var p in units.Values) if (p != null) p.SetLights(1);
        }

        // ---------- Sis ----------
        /// <summary>Önizleme bulutunun anahtarı canlınınkinden ayrıdır: yarı soluk bulut atılınca yerini açılana bırakır.</summary>
        const int PreviewFog = 64;

        void SyncFog(int k, bool live, bool ghost)
        {
            if (!Fx) return;
            var at = W(k % Baskin.N, k / Baskin.N);
            if (live) Efx.Fog(at, k, false); else fxKit.ClearFog(k);
            if (ghost) Efx.Fog(at, PreviewFog + k, false, 0.5f); else fxKit.ClearFog(PreviewFog + k);
        }

        // ---------- Buz ----------
        /// <summary>Tahtada çizili buz artılarının merkezleri. Durum yalnız buzlu kareleri tutar; merkez atıştan, yüklenen ve geri alınan
        /// tahtada karelerin biçiminden bulunur.</summary>
        readonly HashSet<int> iceKeys = new HashSet<int>();

        /// <summary>Artının duvarsız kareleri.</summary>
        IEnumerable<int> IceTiles(int centre)
        {
            int x = centre % Baskin.N, y = centre / Baskin.N;
            yield return centre;
            foreach (var a in Baskin.BlastArea(x, y)) if (!walls[Key(a.X, a.Y)]) yield return Key(a.X, a.Y);
        }

        /// <summary>Buz durumla uzlaşır; artıya uymayan kareler geri döner (zemin örtüsüyle çizilir).</summary>
        List<(int X, int Y)> SyncIce(IEnumerable<(int X, int Y)> frosted, HashSet<(string kind, int key)> done)
        {
            var tiles = new HashSet<int>(frosted.Select(t => Key(t.X, t.Y)));
            // Kolu çözülen artı da kalkar: merkezi komşu artının koluyla buzlu kalabilir; kalan buzlu kareler aşağıda yeniden örtülür
            foreach (int k in iceKeys.Where(k => !IceTiles(k).All(tiles.Contains)).ToList()) { fxKit.Thaw(k); iceKeys.Remove(k); }
            var rest = new HashSet<int>(tiles);
            foreach (int k in iceKeys) rest.ExceptWith(IceTiles(k));
            while (rest.Count > 0)
            {
                int best = -1, most = 0;
                foreach (int k in tiles)
                {
                    if (iceKeys.Contains(k) || !IceTiles(k).All(tiles.Contains)) continue;
                    int fresh = IceTiles(k).Count(rest.Contains);
                    if (fresh > most) { most = fresh; best = k; }
                }
                if (best < 0) break;
                Efx.Freeze(W(best % Baskin.N, best / Baskin.N), best, 0, true);
                iceKeys.Add(best); rest.ExceptWith(IceTiles(best));
            }
            foreach (int k in tiles) if (!rest.Contains(k)) done.Add((RaidFloorOverlays.FrostKind, k));
            return rest.Select(k => (k % Baskin.N, k / Baskin.N)).ToList();
        }

        // ---------- Gövdeden ayrılan parça: kilitleyicinin çenesi, çapa robotunun çapası, havanın namlusu ----------
        sealed class LoosePart { public RaidPiece Owner; public Transform Node; public Vector3 Home; public Quaternion Turn; public RaidPiece Target; public Vector3 Point; public float Reach; public RaidFxKit.Effect Chain; public bool Reeling; }
        readonly List<LoosePart> loose = new List<LoosePart>();
        /// <summary>Kapanan çene kilidin sürdüğü kadar hedefin ayağında kalır: kilitlenen birim → çene.</summary>
        readonly Dictionary<int, LoosePart> clamps = new Dictionary<int, LoosePart>();
        LoosePart anchorOut;

        LoosePart Loosen(RaidPiece owner, Transform node, RaidPiece target, Vector3 point)
        {
            var old = loose.FirstOrDefault(l => l.Node == node);
            if (old != null) Return(old);
            var part = new LoosePart { Owner = owner, Node = node, Home = node.localPosition, Turn = node.localRotation, Target = target, Point = point };
            loose.Add(part);
            return part;
        }

        /// <summary>Parça yuvasına döner; zinciri söner.</summary>
        void Return(LoosePart part)
        {
            loose.Remove(part);
            if (anchorOut == part) anchorOut = null;
            foreach (int id in clamps.Where(c => c.Value == part).Select(c => c.Key).ToList()) clamps.Remove(id);
            if (part.Chain != null && fxKit != null) fxKit.Fade(part.Chain, 0.12f);
            if (part.Node != null) { part.Node.localPosition = part.Home; part.Node.localRotation = part.Turn; }
        }

        void ReturnParts() { while (loose.Count > 0) Return(loose[loose.Count - 1]); }

        /// <summary>Ayrılan parça yolunda ya da hedefindedir (LateUpdate; efekt takımından önce).</summary>
        void FollowParts()
        {
            for (int i = loose.Count - 1; i >= 0; i--)
            {
                var part = loose[i];
                if (part.Node == null || part.Owner == null || !part.Owner.gameObject.activeSelf) { Return(part); continue; }
                if (part.Target != null && part.Target.gameObject.activeSelf) part.Point = new Vector3(part.Target.transform.position.x, part.Point.y, part.Target.transform.position.z);
                part.Node.position = Vector3.Lerp(part.Node.parent.TransformPoint(part.Home), part.Point, part.Reach);
            }
        }

        IEnumerator Send(LoosePart part, float seconds, bool home = false)
        {
            int version = buildVersion;
            for (float t = 0; t < 1; t += Time.deltaTime / Mathf.Max(0.02f, seconds))
            {
                if (version != buildVersion || !loose.Contains(part)) yield break;
                part.Reach = home ? 1 - t : t;
                yield return null;
            }
            if (version != buildVersion || !loose.Contains(part)) yield break;
            part.Reach = home ? 0 : 1;
            if (home) Return(part);
        }

        /// <summary>Kilitleyici: çene zincirle hedefin ayağına gider ve kapanır; zincir kalkınca çene kilit bitene dek orada durur.</summary>
        IEnumerator Clamped(RaidPiece p, int x, int y, bool ours, bool hits)
        {
            int version = buildVersion;
            const float fly = 0.20f, hold = 1.55f;
            if (p.Jaw != null && Fx)
            {
                var target = PieceAt(x, y, p);
                var part = Loosen(p, p.Jaw, target, W(x, y) + Vector3.up * 0.16f);
                var from = p.Muzzle != null ? p.Muzzle : p.Torso; var jaw = p.Jaw;
                part.Chain = Efx.Chain(() => from != null ? from.position : jaw.position, () => jaw != null ? jaw.position : from.position, hold, fly);
                int id = target != null ? units.FirstOrDefault(u => u.Value == target).Key : 0;
                if (hits && id > 0) { if (clamps.TryGetValue(id, out var before)) Return(before); clamps[id] = part; }
                else StartCoroutine(SendHome(part, hold - 0.25f));
                yield return Send(part, fly / FxRate);
            }
            else yield return FxWait(fly);
            if (version != buildVersion || !hits) yield break;
            if (Fx) { Efx.Clamp(W(x, y), Side(ours)); Shake(3, 0.16f); }
        }

        IEnumerator SendHome(LoosePart part, float delay)
        {
            yield return FxWait(delay);
            yield return Send(part, 0.2f / FxRate, true);
        }

        /// <summary>Kilidi çözülen, düşen ya da tahtadan çıkan birimin çenesi sahibine döner.</summary>
        void SyncClamps(Baskin.BState B)
        {
            if (clamps.Count == 0) return;
            foreach (int id in clamps.Keys.ToList())
            {
                var u = B.Units.FirstOrDefault(v => v.Id == id);
                // Tutsak kilitleyicinin kilitlediği makinede kilit Idle'dır (Core Baskin.Gear)
                if (u == null || !(u.Locked || u.Idle) || u.Dead || u.Out) Return(clamps[id]);
            }
        }

        /// <summary>Çapa robotu: çapa zinciriyle hedefe gider ve takılır; hedef çekilirken onunla gelir (<see cref="DropRope"/> toplar).</summary>
        IEnumerator ThrowAnchor(RaidPiece p, int x, int y, bool hits)
        {
            int version = buildVersion;
            const float fly = 0.18f;
            if (p.Anchor != null && Fx)
            {
                var part = anchorOut = Loosen(p, p.Anchor, PieceAt(x, y, p), Contact(p, x, y));
                var from = p.Barrel != null ? p.Barrel : p.Torso; var anchor = p.Anchor;
                part.Chain = Efx.Chain(() => from != null ? from.position : anchor.position, () => anchor != null ? anchor.position : from.position, 60, fly);
                yield return Send(part, fly / FxRate);
            }
            else yield return FxWait(fly);
            if (version != buildVersion || !hits) yield break;
            Struck(p, x, y);
            if (Fx) Efx.Hit(Contact(p, x, y), Toward(p, x, y), RaidFxKit.Palette.Fire);
        }

        void DropAnchor()
        {
            if (anchorOut == null || anchorOut.Reeling) return;
            anchorOut.Reeling = true; anchorOut.Target = null;
            StartCoroutine(Send(anchorOut, Shots.ropeBack * Pace, true));
        }

        Vector3 Toward(RaidPiece p, int x, int y)
        {
            var dir = p != null ? W(x, y) - p.transform.position : Vector3.zero; dir.y = 0;
            return dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
        }

        // ---------- Gövdenin hazırlığı ----------
        /// <summary>Saldırıdan önceki gerçek süre: dronun nişan ışını, havanın çömelmesi, patlayan robotun uyarısı; ötekilerde niyetin görünme payı.</summary>
        float AimSeconds(string type) => type switch { "dron" or "zdron" => Shots.laserTime * Pace, "havan" => Shots.crouchTime * Pace, "bomba" => Shots.warnTime * Pace, _ => Shots.aimTime * TimeScale };

        /// <summary>Saldırı beklemesi boyunca makine hedefini belli eder. Süreyi (<see cref="AimSeconds"/>) çağıran bekler.</summary>
        void Prepare(RaidPiece p, string type, int x, int y, bool ours, float seconds)
        {
            if (!Fx || p == null) return;
            if (type is "dron" or "zdron") Efx.Laser(MuzzleOf(p), Contact(p, x, y), seconds * FxRate);
            else if (type == "havan") StartCoroutine(Crouch(p, seconds));
            else if (type == "bomba")
            {
                var (tx, ty) = TileOf(p.transform.position);
                Efx.Warn(W(tx, ty), Five(tx, ty), seconds * FxRate, Side(ours));
                StartCoroutine(Swell(p, seconds));
            }
        }

        /// <summary>Ölçeği ve halkayı süre boyunca <paramref name="pose"/> verir, sonunda geri koyar.</summary>
        IEnumerator Pose(RaidPiece p, float seconds, System.Action<float> pose, bool restore = true)
        {
            int version = buildVersion;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                if (version != buildVersion || p == null) yield break;
                pose(t);
                yield return null;
            }
            if (restore && version == buildVersion && p != null) { p.Squash(Vector3.one); p.SetRingBoost(0); }
        }

        IEnumerator Crouch(RaidPiece p, float seconds) => Pose(p, seconds, t => { float k = 0.05f * Mathf.SmoothStep(0, 1, t / seconds); p.Squash(new Vector3(1 + k * 0.4f, 1 - k, 1 + k * 0.4f)); }, false);
        IEnumerator Swell(RaidPiece p, float seconds) => Pose(p, seconds, t => { float u = t / seconds, beat = RaidFxKit.WarnBeat(u); p.Squash(Vector3.one * (1 + 0.07f * u + 0.05f * beat)); p.SetRingBoost(beat * 1.6f); });

        /// <summary>Havanın ateşi: gövde %10 ezilip salınır, namlu 0,11 birim teper.</summary>
        IEnumerator Recoil(RaidPiece p)
        {
            var barrel = p.Barrel; var home = barrel != null ? barrel.localPosition : Vector3.zero;
            var back = barrel != null && p.Muzzle != null ? barrel.parent.InverseTransformDirection((barrel.position - p.Muzzle.position).normalized) : Vector3.zero;
            yield return Pose(p, 0.6f / FxRate, t =>
            {
                t *= FxRate;
                float k = 0.10f * Mathf.Exp(-6 * t) * Mathf.Cos(20 * t);
                p.Squash(new Vector3(1 + k * 0.4f, 1 - k, 1 + k * 0.4f));
                if (barrel != null) barrel.localPosition = home + back * (0.11f * Mathf.Exp(-9 * t));
            });
            if (barrel != null) barrel.localPosition = home;
        }

        /// <summary>EMP yiyen makinenin ışıkları 0,5 sn titrer, 1,6 sn sönük kalır.</summary>
        IEnumerator DimLights(RaidPiece p)
        {
            float rate = FxRate; int version = buildVersion, dim = dimVersion;
            for (float t = 0; t < 2.1f; t += Time.deltaTime * rate)
            {
                if (version != buildVersion || dim != dimVersion || p == null) yield break;
                p.SetLights(t < 0.5f ? Mathf.PerlinNoise(t * 34, p.X * 3.7f) > 0.5f ? 1 : 0.15f : 0.06f);
                yield return null;
            }
            if (p != null) p.SetLights(1);
        }

        void EmpAt(int x, int y)
        {
            if (!Fx) return;
            var bodies = new List<Transform>();
            foreach (var pair in units)
            {
                var p = pair.Value;
                if (p == null || p.Torso == p.Body || !p.gameObject.activeSelf) continue;
                var (px, py) = TileOf(p.transform.position);
                if (Mathf.Abs(px - x) + Mathf.Abs(py - y) > 1) continue;
                bodies.Add(p.Torso); StartCoroutine(DimLights(p));
            }
            Efx.Emp(W(x, y), Five(x, y), bodies);
            Shake(3, 0.16f);
        }

        // ---------- Yıkılış ----------
        /// <summary>Makinenin düşüşü: kıvılcım (havan ve patlama dışında), patlama, kopan parçalar; parça patlamadan 0,1 sn sonra gizlenir.</summary>
        IEnumerator Shatter(RaidPiece p, int id)
        {
            int version = buildVersion;
            if (blown.Remove(id)) { if (p != null) p.gameObject.SetActive(false); yield break; }
            bool sparks = !blownUp;
            float at = sparks ? 0.30f : 0;
            var tile = p.transform.position; tile.y = 0;
            if (Fx) { Efx.Break(p.Torso != p.Body ? p.Torso : null, tile, sparks); Shake(4, 0.24f, at / FxRate); }
            yield return FxWait(at + 0.10f);
            if (version == buildVersion && p != null) p.gameObject.SetActive(false);
        }

        IEnumerator HideSoon(RaidPiece p, float seconds)
        {
            int version = buildVersion;
            yield return FxWait(seconds);
            if (version == buildVersion && p != null) p.gameObject.SetActive(false);
        }

        // ---------- Kamera ----------
        float shakePixels, shakeStart, shakeSeconds;
        bool shaking;
        Vector3 shakeOffset;

        /// <summary>
        /// Patlama kamerayı sarsar (1080p pikseli; karesel söner). Yalnız çizim sırasında: çerçeveleme ve etiketler kameranın yerini her karede
        /// okur, yerinden oynamış görmez; ekran panelleri sarsılmaz. Katsayısı <see cref="RaidShotStyle.shakeScale"/>, 0 kapatır.
        /// </summary>
        void Shake(float pixels, float seconds, float delay = 0)
        {
            pixels *= Shots.shakeScale;
            if (!Fx || cam == null || pixels <= 0) return;
            float start = Time.time + delay;
            // Süren daha güçlü sarsıntıyı zayıfı kesmez
            if (shaking && start <= shakeStart + shakeSeconds) { float t = Mathf.Clamp01((start - shakeStart) / shakeSeconds); if (shakePixels * (1 - t) * (1 - t) > pixels) return; }
            shakePixels = pixels; shakeSeconds = seconds / FxRate; shakeStart = start;
            if (shaking) return;
            shaking = true;
            RenderPipelineManager.beginCameraRendering += ShakeIn;
            RenderPipelineManager.endCameraRendering += ShakeOut;
        }

        void StopShake()
        {
            if (!shaking) return;
            shaking = false; shakeOffset = Vector3.zero;
            RenderPipelineManager.beginCameraRendering -= ShakeIn;
            RenderPipelineManager.endCameraRendering -= ShakeOut;
        }

        void ShakeIn(ScriptableRenderContext _, Camera c)
        {
            if (c != cam) return;
            float t = (Time.time - shakeStart) / shakeSeconds;
            if (t < 0 || t >= 1) return;
            float world = 2 * cam.orthographicSize / 1080f * shakePixels * (1 - t) * (1 - t), n = Time.time;
            shakeOffset = (cam.transform.right * Mathf.Sin(n * 91) + cam.transform.up * Mathf.Cos(n * 73)) * world;
            cam.transform.position += shakeOffset;
        }

        void ShakeOut(ScriptableRenderContext _, Camera c)
        {
            if (c != cam) return;
            if (shakeOffset != Vector3.zero) { cam.transform.position -= shakeOffset; shakeOffset = Vector3.zero; }
        }

        /// <summary>Biten sarsıntı kancalarını bırakır (LateUpdate; çizim sırasında çıkılmaz).</summary>
        void SettleShake() { if (shaking && Time.time > shakeStart + shakeSeconds) StopShake(); }
    }
}
