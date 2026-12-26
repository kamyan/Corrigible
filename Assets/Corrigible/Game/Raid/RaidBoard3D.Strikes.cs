using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Corrigible.Core;
using Corrigible.Game.Audio;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Vuruşların ve kitlerin canlandırması (25 Aralık 2026): uçan atış ve kapsül, kancanın halatı, bitişik kareye atılıp dönen vuruş,
    /// vurulanın sarsılması ve sırtta taşınan kişi. Yalnız sunum: durum okunur, yazılmaz. Renk ve süreler
    /// <see cref="RaidPieceLibrary.shots"/>'ta.
    /// </summary>
    public sealed partial class RaidBoard3D
    {
        /// <summary>Oynayan efektler makine evresinin mi (hızlı kip yalnız onu kısaltır, oyuncunun hamlesini değil).</summary>
        bool machinesPlaying;
        /// <summary>Hızlı makine evresinin çarpanı.</summary>
        float Pace => FastMachines && machinesPlaying ? 1 / 3.125f : 1;
        RaidShotStyle Shots => lib.shots;

        /// <summary>Saldıranın nişan hattı gizlenir (saldırı havadayken) ya da geri gelir (darbe inince).</summary>
        void HideIntent(int id, bool hide)
        {
            if (hide) activeIntentHighlight.gameObject.SetActive(false);
            if (intentLayer == null) return;
            if (!intentOverlay.TryGetValue(id, out int i))
            {
                if (!units.TryGetValue(id, out var p) || p == null) return;
                var (x, y) = TileOf(p.transform.position);
                if (!cutOverlay.TryGetValue(Key(x, y), out i)) return;
            }
            var arrow = intentLayer[i];
            arrow.Hide = hide;
            intentLayer.Set(i, arrow);
        }

        // ---------- Atılan ve ateşlenen ----------
        /// <summary>Tek renk küçük gövde (tahtanın üst katman malzemesiyle; çarpıştırıcısız).</summary>
        GameObject Blob(PrimitiveType kind, Transform parent, Vector3 at, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(kind);
            Kill(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at; go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = lib.overlay;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var mesh = go.GetComponent<MeshFilter>().mesh;
            effectMeshes.Add(mesh);
            mesh.SetColors(Enumerable.Repeat(color, mesh.vertexCount).ToList());
            return go;
        }

        GameObject EffectRoot(string name)
        {
            var root = new GameObject(name);
            root.transform.SetParent(marksRoot, false);
            return root;
        }

        void KillEffect(GameObject go)
        {
            if (go == null) return;
            foreach (var f in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = f.sharedMesh;
                if (mesh != null && effectMeshes.Remove(mesh)) Kill(mesh);
            }
            Kill(go);
        }

        /// <summary>Uçan şeyin ardındaki iz.</summary>
        void Trail(GameObject go, Color color, float width, float seconds)
        {
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = lib.overlay;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.time = seconds * Pace; trail.minVertexDistance = 0.03f; trail.numCapVertices = 2;
            trail.startWidth = width; trail.endWidth = 0;
            trail.startColor = Alpha(color, 0.75f); trail.endColor = Alpha(color, 0);
        }

        /// <summary>Nesne a'dan b'ye uçar (<paramref name="height"/> kavis; yönüne bakar); süre saniye, hızlı evrede bölünür. Sonunda silinir.</summary>
        IEnumerator Travel(GameObject go, Vector3 a, Vector3 b, float height, float seconds, bool spin)
        {
            int version = buildVersion;
            seconds = Mathf.Max(0.05f, seconds * Pace);
            go.transform.position = a;
            for (float t = 0; t < 1; t += Time.deltaTime / seconds)
            {
                if (version != buildVersion || go == null) yield break;
                var at = Vector3.Lerp(a, b, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * height);
                var step = at - go.transform.position;
                if (spin) go.transform.Rotate(420 * Time.deltaTime, 0, 260 * Time.deltaTime, Space.Self);
                else if (step.sqrMagnitude > 1e-6f) go.transform.rotation = Quaternion.LookRotation(step);
                go.transform.position = at;
                yield return null;
            }
            KillEffect(go);
        }

        static float Tiles(Vector3 a, Vector3 b) { a.y = b.y = 0; return Vector3.Distance(a, b); }

        /// <summary>
        /// Uzaktan atış: namluda parlama, hedefe izlenebilir hızda giden ışıklı mermi, varınca hedef sarsılır. Havan mermisi yüksek kavisle
        /// iner, çapa robotu halat atar (<see cref="ThrowRope"/>), kırağı dronunun atışı buz renginde.
        /// </summary>
        IEnumerator Shot(RaidPiece p, int x, int y, string type, bool ours = false, bool hits = true, bool friendly = false)
        {
            int version = buildVersion;
            var s = Shots;
            var target = W(x, y) + Vector3.up * 0.35f;
            var muzzle = p.Body.position + Vector3.up * 0.1f; if (muzzle.y < 0.3f) muzzle.y = 0.3f;
            if (p.Figure != null)
            {
                yield return Aim(p, null, x, y);
                if (version != buildVersion || p == null) yield break;
                muzzle = p.Figure.Hand;
            }
            float tiles = Tiles(muzzle, target);
            if (type == "capa") { yield return ThrowRope(p, x, y, hits); yield break; }
            Color color = ours ? s.team : friendly ? verifiedColor : type == "kirag" ? lib.hazardFreeze : s.machine;
            StartCoroutine(Burst(new Vector3(muzzle.x, muzzle.y, muzzle.z), color, 0.7f, 0.16f));
            var go = EffectRoot("Shot");
            if (type == "havan")
            {
                Blob(PrimitiveType.Sphere, go.transform, Vector3.zero, Vector3.one * 0.24f, s.shell);
                Blob(PrimitiveType.Sphere, go.transform, Vector3.back * 0.09f, Vector3.one * 0.13f, color);
                go.transform.position = muzzle;
                Trail(go, color, 0.13f, 0.28f);
                yield return Travel(go, muzzle, target, s.lobHeight, s.lobBase + s.lobPerTile * tiles, false);
            }
            else
            {
                Blob(PrimitiveType.Sphere, go.transform, Vector3.zero, new Vector3(0.24f, 0.24f, 0.56f), color);
                Blob(PrimitiveType.Sphere, go.transform, new Vector3(0, 0.07f, 0.04f), new Vector3(0.13f, 0.13f, 0.38f), Color.Lerp(color, Color.white, 0.75f));
                go.transform.position = muzzle;
                Trail(go, color, 0.20f, 0.26f);
                yield return Travel(go, muzzle, target, 0, s.shotBase + s.shotPerTile * tiles, false);
            }
            if (version == buildVersion) FaceCamera(p);
            if (version != buildVersion || !hits) yield break;
            Struck(p, x, y, color);
        }

        /// <summary>
        /// Saldırının ardından gelen efektten: darbe karedekine iner mi. Sis ve bulut keser; onarım, zırh, plaka, kopya ve engel aynı kareye
        /// verilen yardımdır (<paramref name="friendly"/>): hareket ve atış görünür, kimse sarsılmaz.
        /// </summary>
        static bool Lands(List<Baskin.Fx> fx, int next, Baskin.Fx f, string kind, out bool friendly)
        {
            // Yardım niyeti sonuçsuz da kalabilir (dolap dolmuş, hedef zırhlı): ardından efekt gelmez, yine kimse sarsılmaz
            friendly = kind is "repair" or "shield" or "seal" or "build" or "clone";
            if (friendly) return false;
            if (next >= fx.Count) return true;
            var n = fx[next];
            if (n.K is "smoked" or "clouded") return false;
            friendly = n.K is "heal" or "shield" or "plate-give" or "spawn" or "build" && n.X == f.X && n.Y == f.Y;
            return !friendly;
        }

        /// <summary>Alev robotu: yerinden püskürtür; alev hattın sonuna dek gider, yolundaki her kare vurulur.</summary>
        IEnumerator Flame(RaidPiece p, int x, int y, bool hits)
        {
            int version = buildVersion;
            var s = Shots;
            var from = TileOf(p.transform.position);
            var a = p.transform.position + Vector3.up * 0.45f; var b = W(x, y) + Vector3.up * 0.35f;
            float tiles = Tiles(a, b);
            if (tiles < 0.01f) yield break;
            StartCoroutine(Burst(a, lib.hazardFlame, 0.8f, 0.18f));
            GameObject Puff(float size)
            {
                var go = EffectRoot("Flame");
                Blob(PrimitiveType.Sphere, go.transform, Vector3.zero, Vector3.one * size, Alpha(lib.hazardFlame, 0.55f));
                Blob(PrimitiveType.Sphere, go.transform, Vector3.zero, Vector3.one * (size * 0.5f), Color.Lerp(lib.hazardFlame, Color.white, 0.55f));
                go.transform.position = a;
                Trail(go, lib.hazardFlame, size * 0.9f, 0.24f);
                return go;
            }
            float seconds = s.shotBase + s.shotPerTile * tiles;
            StartCoroutine(Travel(Puff(0.42f), a, b, 0.05f, seconds, false));
            yield return Wait(0.07f);
            if (version != buildVersion) yield break;
            StartCoroutine(Travel(Puff(0.34f), a, b, 0.12f, seconds, false));
            yield return Wait(0.07f);
            if (version != buildVersion) yield break;
            yield return Travel(Puff(0.28f), a, b, 0.02f, seconds, false);
            if (version != buildVersion || !hits) yield break;
            int steps = Mathf.Max(Mathf.Abs(x - from.Item1), Mathf.Abs(y - from.Item2));
            for (int i = 1; i <= steps; i++) Struck(p, from.Item1 + (x - from.Item1) * i / steps, from.Item2 + (y - from.Item2) * i / steps, lib.hazardFlame);
        }

        /// <summary>Figür yeteneğin kitini eline alır ve hedef kareye döner; dönüşü bitene dek (en çok 0,15 sn) beklenir. Figürsüz parçada bir
        /// şey yapmaz.</summary>
        IEnumerator Aim(RaidPiece p, string ability, int x, int y)
        {
            var figure = p.Figure;
            if (figure == null) yield break;
            if (ability != null) figure.Use(ability);
            figure.Face(W(x, y) - p.transform.position);
            for (float t = 0; t < 0.15f && figure != null && !figure.Settled; t += Time.deltaTime) yield return null;
        }

        /// <summary>Hamle bitti: figür kendi duruşuna döner ve kameraya bakar.</summary>
        static void FaceCamera(RaidPiece p)
        {
            if (p == null || p.Figure == null) return;
            p.Figure.SetAct(RaidFigure.Act.None);
            p.Figure.Face(null);
        }

        /// <summary>Kişinin attığı kapsül: figürde yeteneğin kiti ele geçer ve kapsül elden (EMP'de namludan) çıkar.</summary>
        IEnumerator Toss(RaidPiece p, string ability, int x, int y, Color band, float height)
        {
            int version = buildVersion;
            if (p.Figure == null) { yield return Toss(p.transform.position, x, y, band, height); yield break; }
            yield return Aim(p, ability, x, y);
            if (version != buildVersion || p == null) yield break;
            yield return Toss(p.Figure.Hand - Vector3.up * ChestLift, x, y, band, height);
            if (version == buildVersion) FaceCamera(p);
        }

        /// <summary>Figürsüz atanın eli: kökünün bu kadar üstü.</summary>
        const float ChestLift = 0.55f;

        /// <summary>Elden atılan kapsül: gövdesi koyu, kuşağı <paramref name="band"/> renginde; döne döne kavisle iner.</summary>
        IEnumerator Toss(Vector3 from, int x, int y, Color band, float height)
        {
            var s = Shots;
            var a = from + Vector3.up * ChestLift; var b = W(x, y) + Vector3.up * Mathf.Max(0.15f, Roof(Key(x, y)) + 0.1f);
            var go = EffectRoot("Tossed kit");
            Blob(PrimitiveType.Cylinder, go.transform, Vector3.zero, new Vector3(0.17f, 0.13f, 0.17f), s.shell);
            Blob(PrimitiveType.Cylinder, go.transform, Vector3.zero, new Vector3(0.19f, 0.04f, 0.19f), band);
            Blob(PrimitiveType.Sphere, go.transform, Vector3.up * 0.14f, Vector3.one * 0.09f, band);
            go.transform.position = a;
            Trail(go, band, 0.10f, 0.22f);
            yield return Travel(go, a, b, height, s.tossBase + s.tossPerTile * Tiles(a, b), true);
        }

        /// <summary>EMP'nin darbesi: iki halka ve dört yöne kırık şimşek.</summary>
        IEnumerator Pulse(int x, int y)
        {
            int version = buildVersion;
            var at = W(x, y) + Vector3.up * 0.25f; var color = Shots.emp;
            StartCoroutine(Burst(at, color, 2.6f, 0.45f * Pace));
            var zaps = new List<RaidArrow>();
            var core = EffectRoot("EMP core");
            core.transform.position = at;
            Blob(PrimitiveType.Sphere, core.transform, Vector3.zero, Vector3.one, Alpha(color, 0.35f));
            for (int i = 0; i < Baskin.Dirs.Length * 2; i++) zaps.Add(NewArrow("EMP zap"));
            float seconds = 0.45f * Pace, next = 0;
            for (float t = 0; t < 1; t += Time.deltaTime / seconds)
            {
                if (version != buildVersion || core == null) yield break;
                core.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 1.5f, Ease(t)) * (1 - t * t);
                if (t >= next)
                {
                    next = t + 0.12f;
                    for (int i = 0; i < Baskin.Dirs.Length; i++)
                    {
                        var d = new Vector3(Baskin.Dirs[i][0], 0, -Baskin.Dirs[i][1]);
                        var side = new Vector3(-d.z, 0, d.x) * UnityEngine.Random.Range(-0.22f, 0.22f);
                        float reach = Mathf.Lerp(0.45f, 1f, Ease(t));
                        var knee = at + d * (0.5f * reach) + side + Vector3.up * UnityEngine.Random.Range(-0.05f, 0.18f);
                        float width = PixelWorld * 4 * (1 - t);
                        zaps[i * 2].Set(at, knee, color, false, width, 0, 0, false);
                        zaps[i * 2 + 1].Set(knee, at + d * reach, color, false, width, 0, 0, false);
                        zaps[i * 2].gameObject.SetActive(true); zaps[i * 2 + 1].gameObject.SetActive(true);
                    }
                }
                yield return null;
            }
            foreach (var z in zaps) if (z != null) Kill(z.gameObject);
            KillEffect(core);
        }

        // ---------- Kanca ----------
        LineRenderer ropeLine;
        GameObject ropeHead;
        RaidPiece ropeFrom, ropeTo;
        Vector3 ropePoint;
        float ropeReach;
        bool reeling;

        /// <summary>Test erişimcisi: kancanın halatı ekranda.</summary>
        public bool RopeShown => ropeLine != null;

        /// <summary>Halat atandan hedef kareye uzar ve takılı kalır; <see cref="DropRope"/> toplar. Takılan birim çekilirse halat onunla kısalır.</summary>
        IEnumerator ThrowRope(RaidPiece p, int x, int y, bool hits = true)
        {
            int version = buildVersion;
            KillRope();
            var s = Shots;
            if (p.Figure != null)
            {
                p.Figure.SetAct(RaidFigure.Act.Pull);
                yield return Aim(p, "kanca", x, y);
                if (version != buildVersion || p == null) yield break;
            }
            ropeFrom = p; ropeTo = PieceAt(x, y, p); ropeReach = 0;
            ropePoint = W(x, y) + Vector3.up * 0.35f;
            var root = EffectRoot("Hook rope");
            ropeLine = root.AddComponent<LineRenderer>();
            ropeLine.sharedMaterial = lib.overlay;
            ropeLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ropeLine.positionCount = RopePoints; ropeLine.useWorldSpace = true; ropeLine.numCapVertices = 2;
            ropeLine.startWidth = ropeLine.endWidth = s.ropeWidth;
            ropeLine.startColor = ropeLine.endColor = s.rope;
            ropeHead = EffectRoot("Hook head");
            Blob(PrimitiveType.Cube, ropeHead.transform, Vector3.back * 0.03f, new Vector3(0.06f, 0.06f, 0.16f), s.steel);
            for (int i = 0; i < 3; i++)
            {
                var prong = Blob(PrimitiveType.Cube, ropeHead.transform, Vector3.zero, new Vector3(0.035f, 0.035f, 0.13f), s.steel);
                var turn = Quaternion.Euler(0, 0, i * 120);
                prong.transform.localPosition = Vector3.forward * 0.03f + turn * (Vector3.up * 0.06f);
                prong.transform.localRotation = turn * Quaternion.Euler(48, 0, 0);
            }
            FollowRope();
            float seconds = (s.ropeBase + s.ropePerTile * Tiles(p.transform.position, ropePoint)) * Pace;
            for (float t = 0; t < 1; t += Time.deltaTime / Mathf.Max(0.05f, seconds))
            {
                if (version != buildVersion || ropeLine == null) yield break;
                ropeReach = t;
                yield return null;
            }
            if (version != buildVersion) yield break;
            ropeReach = 1;
            if (hits) Struck(p, x, y, s.rope);
        }

        const int RopePoints = 12;

        /// <summary>Halatın iki ucu parçalarla gider (her karede; sarkma uzarken, çekerken gergin).</summary>
        void FollowRope()
        {
            if (ropeLine == null) return;
            // Atan düştüyse (parçası gizlendi) halat boşlukta kalmaz
            if (ropeFrom == null || !ropeFrom.gameObject.activeSelf) { KillRope(); return; }
            if (ropeTo != null && ropeTo.gameObject.activeSelf) ropePoint = ropeTo.transform.position + Vector3.up * 0.35f;
            var a = ropeFrom.Figure != null ? ropeFrom.Figure.Hand : ropeFrom.transform.position + Vector3.up * 0.45f;
            var tip = Vector3.Lerp(a, ropePoint, ropeReach);
            float sag = 0.16f * Mathf.Sin(ropeReach * Mathf.PI);
            for (int i = 0; i < RopePoints; i++)
            {
                float t = i / (float)(RopePoints - 1);
                ropeLine.SetPosition(i, Vector3.Lerp(a, tip, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * sag));
            }
            if (ropeHead == null) return;
            ropeHead.transform.position = tip;
            var dir = ropePoint - a;
            if (dir.sqrMagnitude > 1e-4f) ropeHead.transform.rotation = Quaternion.LookRotation(dir);
        }

        /// <summary>Halat toplanır (beklenmez); halat yoksa bir şey yapmaz.</summary>
        void DropRope() { if (ropeLine != null && !reeling) StartCoroutine(ReelIn(ropeLine)); }

        IEnumerator ReelIn(LineRenderer line)
        {
            int version = buildVersion;
            ropeTo = null; reeling = true;
            for (float t = 0; t < 1; t += Time.deltaTime / Mathf.Max(0.05f, Shots.ropeBack * Pace))
            {
                if (version != buildVersion || ropeLine != line || line == null) yield break;
                ropeReach = 1 - t;
                yield return null;
            }
            if (ropeLine == line) KillRope();
        }

        void KillRope()
        {
            if (ropeLine != null) Kill(ropeLine.gameObject);
            KillEffect(ropeHead);
            FaceCamera(ropeFrom);
            ropeLine = null; ropeHead = null; ropeFrom = ropeTo = null; reeling = false;
        }

        // ---------- Yakın vuruş ve vurulan ----------
        /// <summary>Karede duran (yatan ya da başka birimin sırtında olmayan) parça: önce birim, sonra nesne; yoksa null.</summary>
        RaidPiece PieceAt(int x, int y, RaidPiece except)
        {
            foreach (var pair in units)
                if (pair.Value != null && pair.Value != except && pair.Value.gameObject.activeSelf && !pair.Value.Down && !carriers.ContainsKey(pair.Key) && TileOf(pair.Value.transform.position) == (x, y)) return pair.Value;
            return objects.TryGetValue(Key(x, y), out var o) && o != null && o.gameObject.activeSelf ? o : null;
        }

        /// <summary>Darbe vardı: karedeki parça vuranın yönünde sarsılıp yerine döner, değdiği yerde küçük halka açılır.</summary>
        void Struck(RaidPiece from, int x, int y, Color color)
        {
            var at = W(x, y);
            var dir = from != null ? at - from.transform.position : Vector3.zero; dir.y = 0;
            StartCoroutine(Burst(at + Vector3.up * 0.3f, color, 0.85f, 0.2f * Mathf.Max(0.5f, Pace)));
            var hit = PieceAt(x, y, from);
            if (hit != null && dir.sqrMagnitude > 1e-4f) hit.Knock(dir.normalized, Shots.knockDistance, Shots.knockTilt, Shots.knockTime * Pace);
        }

        /// <summary>
        /// Bitişik kareye vuruş: vuran hafifçe geri çekilir, hedef kareye atılır, darbe orada iner (<see cref="Struck"/>) ve geri döner. Dönüş
        /// beklenmez: hasar darbeyle birlikte görünür. <paramref name="crowbar"/>: Levye sallanır (sabotaj; figür kendi levyesiyle vurur); <paramref name="hits"/> değilse
        /// kimse sarsılmaz (onarım, zırh, sise vuruş). Hedef bitişik değilse kısa bir hamle yapar, aradakinin üstüne çıkmaz.
        /// </summary>
        IEnumerator Lunge(RaidPiece p, int x, int y, bool crowbar = false, bool hits = true)
        {
            int version = buildVersion;
            var s = Shots;
            var a = p.transform.position;
            var dir = W(x, y) - a; dir.y = 0;
            float far = dir.magnitude;
            if (far < 0.01f) yield break;
            dir /= far;
            bool full = PieceAt(x, y, p) != null || Roof(Key(x, y)) > 0;
            float reach = far > 1.5f ? 0.45f : Mathf.Clamp(far - (full ? s.strikeGap : 0.15f), 0.2f, 1.1f);
            var back = a - dir * 0.12f; var b = a + dir * reach;
            var figure = p.Figure;
            if (figure != null) { if (crowbar) figure.Use("sabotaj"); figure.Face(dir); }
            GameObject bar = crowbar && figure == null ? Crowbar(p, dir) : null;
            for (float t = 0; t < 1; t += Time.deltaTime / Mathf.Max(0.03f, s.strikeWind * Pace))
            {
                if (version != buildVersion || p == null) { KillBar(bar); yield break; }
                p.transform.position = Vector3.Lerp(a, back, Ease(t));
                if (bar != null) bar.transform.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(-70, 0, 0), Ease(t));
                yield return null;
            }
            for (float t = 0; t < 1; t += Time.deltaTime / Mathf.Max(0.03f, s.strikeOut * Pace))
            {
                if (version != buildVersion || p == null) { KillBar(bar); yield break; }
                p.transform.position = Vector3.Lerp(back, b, t * t);
                if (bar != null) bar.transform.localRotation = Quaternion.Slerp(Quaternion.Euler(-70, 0, 0), Quaternion.Euler(75, 0, 0), t * t);
                yield return null;
            }
            if (version != buildVersion || p == null) { KillBar(bar); yield break; }
            p.transform.position = b;
            if (figure != null && crowbar) figure.SetAct(RaidFigure.Act.Strike);
            if (hits) Struck(p, x, y, lib.threat);
            StartCoroutine(StepBack(p, b, a, bar));
        }

        IEnumerator StepBack(RaidPiece p, Vector3 from, Vector3 home, GameObject bar)
        {
            int version = buildVersion;
            // Yerel konumla: Yalpa tahtayı eğerken (kök döner) dönüş yarım kalmaz
            if (p == null) { KillBar(bar); yield break; }
            var board = p.transform.parent;
            if (board != null) { from = board.InverseTransformPoint(from); home = board.InverseTransformPoint(home); }
            var last = from;
            for (float t = 0; t < 1; t += Time.deltaTime / Mathf.Max(0.03f, Shots.strikeBack * Pace))
            {
                // Bu sırada başka bir efekt ya da eşitleme parçayı taşıdıysa yer onundur
                if (version != buildVersion || p == null || (p.transform.localPosition - last).sqrMagnitude > 1e-6f) { KillBar(bar); if (version == buildVersion) FaceCamera(p); yield break; }
                p.transform.localPosition = last = Vector3.Lerp(from, home, Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
            KillBar(bar);
            if (version == buildVersion) FaceCamera(p);
            if (version == buildVersion && p != null && (p.transform.localPosition - last).sqrMagnitude <= 1e-6f) p.transform.localPosition = home;
        }

        void KillBar(GameObject bar) { if (bar != null) KillEffect(bar.transform.parent.gameObject); }

        /// <summary>Vuranın elindeki levye: omuz yüksekliğinde menteşe, ucu kıvrık çelik çubuk.</summary>
        GameObject Crowbar(RaidPiece p, Vector3 dir)
        {
            var root = new GameObject("Crowbar");
            root.transform.SetParent(p.transform, false);
            root.transform.SetPositionAndRotation(p.transform.position + Vector3.up * 0.55f + Vector3.Cross(Vector3.up, dir) * 0.16f, Quaternion.LookRotation(dir));
            var hinge = new GameObject("Hinge");
            hinge.transform.SetParent(root.transform, false);
            Blob(PrimitiveType.Cube, hinge.transform, Vector3.up * 0.26f, new Vector3(0.055f, 0.52f, 0.055f), Shots.steel);
            Blob(PrimitiveType.Cube, hinge.transform, new Vector3(0, 0.51f, 0.06f), new Vector3(0.055f, 0.055f, 0.16f), Shots.steel);
            return hinge;
        }

        // ---------- Kitler ----------
        /// <summary>Makine evresinde yakın saldırı; saldıran ekipten biriyse (sızmacı) ilk kitiyle (Core'un dönek niyeti de odur).</summary>
        IEnumerator KitStrike(RaidPiece p, Baskin.Fx f, Baskin.Unit u, bool hits)
        {
            int version = buildVersion;
            string kit = Baskin.IsTurncoat(u) ? Baskin.FirstAbility(u) : null;
            if (kit == "emp")
            {
                yield return Toss(p, kit, f.X, f.Y, Shots.emp, Shots.tossHeight);
                if (version == buildVersion && hits) StartCoroutine(Pulse(f.X, f.Y));
            }
            else if (kit == "kanca") yield return ThrowRope(p, f.X, f.Y, hits);
            else if (kit == "duman") yield return Toss(p, kit, f.X, f.Y, lib.smoke, Shots.tossHeight);
            else if (kit == "dinamit") yield return Toss(p, kit, f.X, f.Y, Shots.machine, 0.35f);
            else yield return Lunge(p, f.X, f.Y, kit == "sabotaj", hits);
        }

        /// <summary>
        /// Oyuncunun yeteneği (Core uyguladı, efektleri henüz oynamadı): levye vurur, EMP kapsülü ve sis bombası uçar, dinamit bırakılır, kancanın
        /// halatı uzar. Ardından <see cref="Animate"/> Core'un efektlerini, sonunda <see cref="AnimateUseEnd"/> kancayla çekilen kişiyi oynatır.
        /// </summary>
        public IEnumerator AnimateUse(Baskin.BState after, int unitId, string ability, int x, int y)
        {
            if (!units.TryGetValue(unitId, out var p) || p == null) yield break;
            int version = buildVersion;
            Busy = true; machinesPlaying = false;
            var hand = p.transform.position;
            switch (ability)
            {
                case "sabotaj":
                    Sfx.Play(Cue.RaidMelee, 1, Pan(hand));
                    yield return Lunge(p, x, y, true);
                    break;
                case "emp":
                    Sfx.Play(Cue.RaidStep, 1, Pan(hand));
                    yield return Toss(p, ability, x, y, Shots.emp, Shots.tossHeight);
                    if (version == buildVersion) StartCoroutine(Pulse(x, y));
                    break;
                case "duman":
                    Sfx.Play(Cue.RaidStep, 1, Pan(hand));
                    yield return Toss(p, ability, x, y, lib.smoke, Shots.tossHeight);
                    break;
                case "dinamit":
                    yield return Toss(p, ability, x, y, Shots.machine, 0.35f);
                    break;
                case "kanca":
                    // Halatın değdiği kare Core'un "hook" efektinden (tık hattın başka karesinde olabilir)
                    var hooks = after?.FxList?.Where(f => f.K == "hook").ToList();
                    var hook = hooks?.FirstOrDefault(f => f.X == x && f.Y == y) ?? hooks?.FirstOrDefault();
                    Sfx.Play(Cue.RaidPush, 0.6f, Pan(hand));
                    yield return ThrowRope(p, hook?.X ?? x, hook?.Y ?? y);
                    break;
            }
            if (version == buildVersion) Busy = false;
        }

        /// <summary>Kanca duvara ya da eşyaya takıldıysa kişi halatla oraya çekilir (Core efekt yazmaz); halat toplanır.</summary>
        public IEnumerator AnimateUseEnd(Baskin.BState after, int unitId)
        {
            if (ropeLine == null) yield break;
            int version = buildVersion;
            Busy = true;
            var u = after?.Units.FirstOrDefault(v => v.Id == unitId);
            if (u != null && !u.Overboard && units.TryGetValue(unitId, out var p) && p != null && p.gameObject.activeSelf && TileOf(p.transform.position) != (u.X, u.Y))
            {
                var to = W(u.X, u.Y);
                Sfx.Play(Cue.RaidPush, 1, Pan(to));
                yield return Slide(p, to, Mathf.Max(0.2f, Shots.reelPerTile * Tiles(p.transform.position, to)));
                if (version != buildVersion) yield break;
                if (p != null) { p.X = u.X; p.Y = u.Y; }
            }
            yield return ReelIn(ropeLine);
            if (version == buildVersion) Busy = false;
        }

        // ---------- Sırtta taşınan kişi ----------
        /// <summary>Gövde → taşıyan (birim kimlikleri): gövdenin parçası taşıyanın sırtında durur ve onunla gider.</summary>
        readonly Dictionary<int, int> carriers = new Dictionary<int, int>();

        /// <summary>Test erişimcisi: gövdeyi tahtada taşıyan birim (0 yok).</summary>
        public int CarrierShown(int body) => carriers.TryGetValue(body, out int id) ? id : 0;

        Vector3 BackOf(RaidPiece carrier) => carrier.Figure != null ? carrier.Figure.BackAt : carrier.transform.position + lib.carriedBodyAt;

        /// <summary>Sırttaki figür yerden bu kadar yukarıda çizilidir: yayın yerdeki ucu o kadar aşağıdadır.</summary>
        static Vector3 CarriedDrop(RaidPiece body) => body.Figure != null ? Vector3.down * RaidFigure.CarriedLift : Vector3.zero;

        /// <summary>Taşınan parçalar taşıyanın sırtına oturur (eşitlemede ve her karede); taşıyan tahtada görünmüyorsa (kabin, çıkış) gizlenir.</summary>
        void FollowCarriedBodies()
        {
            foreach (var pair in carriers)
            {
                if (!units.TryGetValue(pair.Key, out var body) || body == null || !units.TryGetValue(pair.Value, out var by) || by == null) continue;
                bool shown = by.gameObject.activeSelf;
                if (body.gameObject.activeSelf != shown) body.gameObject.SetActive(shown);
                body.transform.position = BackOf(by);
                body.X = by.X; body.Y = by.Y;
            }
        }

        /// <summary>Sırtlama: gövde yerden kalkıp taşıyanın sırtına oturur.</summary>
        IEnumerator PickBody(Baskin.Fx f, float delay)
        {
            int version = buildVersion;
            if (!units.TryGetValue(f.Unit, out var body) || body == null || !units.TryGetValue(f.N, out var by) || by == null) yield break;
            DropUnitLabels(f.Unit);
            if (downMarks.TryGetValue(f.Unit, out var cross) && cross != null) cross.gameObject.SetActive(false);
            Sfx.Play(Cue.RaidRepair, 0.6f, Pan(by.transform.position));
            StartCoroutine(Popup(W(f.X + f.Dx, f.Y + f.Dy), Loc.T("SIRTLADI"), lib.good, delay));
            if (by.Figure != null) by.Figure.SetLoad(RaidFigure.Load.Person);
            if (body.Figure != null) body.Figure.SetCarried(true);
            yield return Arc(body.gameObject, body.transform.position + CarriedDrop(body), BackOf(by), 0.35f, 0.42f * Pace);
            if (version == buildVersion) carriers[f.Unit] = f.N;
        }

        /// <summary>Gövde yere iner (bırakıldı ya da taşıyan düştü).</summary>
        IEnumerator DropBody(Baskin.Fx f, float delay)
        {
            if (carriers.Remove(f.Unit, out int carrier) && units.TryGetValue(carrier, out var by) && by != null && by.Figure != null) by.Figure.SetLoad(RaidFigure.Load.None);
            if (!units.TryGetValue(f.Unit, out var body) || body == null) yield break;
            body.gameObject.SetActive(true);
            Sfx.Play(Cue.RaidStep, 0.8f, Pan(W(f.X, f.Y)));
            StartCoroutine(Popup(W(f.X, f.Y), Loc.T("YERE BIRAKILDI"), graphiteColor, delay));
            int version = buildVersion;
            yield return Arc(body.gameObject, body.transform.position, W(f.X, f.Y) + CarriedDrop(body), 0.15f, 0.3f * Pace);
            if (version != buildVersion) yield break;
            if (body != null && body.Figure != null) { body.Figure.SetCarried(false); body.transform.position = W(f.X, f.Y); }
            if (body != null) { body.X = f.X; body.Y = f.Y; }
        }
    }
}
