using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using Corrigible.EditorTools;
using Corrigible.Game.Raid;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 4 · E5 B3 (B3a–B3d): baskın tahtasının çelik masası ve paftası, tasarımın yer işaretleri ve yolu, ışık / ortam ve son işlem.
    /// 1. grup: <see cref="RaidSteelBoard"/> ve <see cref="RaidDesignMarkLayer"/> ağları (delikler, sarım, UV, gövde parçaları, kesik yol)
    /// ve Ek5-B2b'nin karma paftası (<c>Pafta_*</c>: ton dizisi ve gövde kutuları paketin GLB'lerine karşı, ekran sınırı, pah şeridi). 2. grup: Baskin sahnesindeki değerler raid_tokens'la (<c>table</c>, <c>board</c>,
    /// <c>marks.rev6</c>, <c>marks.path</c>, <c>light.key</c>, <c>light.top</c>, <c>light.ambient</c>, <c>post</c>): masa, pafta, kapalı
    /// eski taban, ışıklar, ortam, hacim, kamera, malzemeler ve dokular. 3. grup: tesis odası kurulunca tahta (pafta delikleri = kanal
    /// kareleri, zemin karolarının görüntüsü kapalı / çarpıştırıcısı açık, işaretler ve yol tasarımın katmanında). Değerler sahnede tek
    /// seferlik betikle tokenlardan yazıldı; burada tokenla karşılaştırılır (token değişirse sahne de değişmeli).
    /// </summary>
    public class Rev6Ek4RaidBoardTests
    {
        const string RaidScene = "Assets/Corrigible/Scenes/Baskin.unity";
        const string MatDir = "Assets/Corrigible/Desk/Art/Rev6/Ek4/Baskin/Materials/";
        const string TexDir = "Assets/Corrigible/Desk/Art/Rev6/Ek4/Baskin/Textures/";
        // Ek5-B5: hoverObj, targetX ve menfez (vent) Art/Rev6/Ek5'te; gate ve needle Ek5-B6a'da silindi. Ek5-H2: kopyanın hayaleti (ghost)
        const string Ek5Dir = "Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/";
        static readonly string[] Ek5MarkKinds = { "hoverObj", "targetX", "vent", "ghost" };
        static readonly string[] MarkKinds = { "walk", "hover", "hoverObj", "exit", "target", "targetX", "incoming", "brackets", "bracketHot", "guide", "rings", "sel", "vent", "ghost" };

        static float Tok(string key)
        {
            Assert.IsTrue(RaidTheme.Active.TryNumber(key, out var v), "raid tokenı yok: " + key);
            return v;
        }

        static Color TokColor(string key)
        {
            Assert.IsTrue(RaidTheme.Active.TryGet(key, out var c), "raid rengi yok: " + key);
            return c;
        }

        static string TokText(string key)
        {
            Assert.IsTrue(RaidTheme.Active.TryText(key, out var v), "raid metni yok: " + key);
            return v;
        }

        static Vector3 TokVec(string key) => new Vector3(Tok(key + "[0]"), Tok(key + "[1]"), Tok(key + "[2]"));

        static void AreClose(Color expected, Color actual, string what, float tol = 1.5f / 255f)
        {
            Assert.AreEqual(expected.r, actual.r, tol, what + " R");
            Assert.AreEqual(expected.g, actual.g, tol, what + " G");
            Assert.AreEqual(expected.b, actual.b, tol, what + " B");
        }

        static void AreClose(Vector3 expected, Vector3 actual, string what, float tol = 1e-4f)
        {
            Assert.AreEqual(expected.x, actual.x, tol, what + " x");
            Assert.AreEqual(expected.y, actual.y, tol, what + " y");
            Assert.AreEqual(expected.z, actual.z, tol, what + " z");
        }

        static void AreClose(Vector2 expected, Vector2 actual, string what, float tol = 1e-5f)
        {
            Assert.AreEqual(expected.x, actual.x, tol, what + " u");
            Assert.AreEqual(expected.y, actual.y, tol, what + " v");
        }

        /// <summary>Kesiklerin sonu: sboard.js döngüsüyle aynı (s0'dan step arayla, son kesik L − s1'e dek kısalır).</summary>
        static float LastDashEnd(float L, float s0, float s1, float step, float len)
        {
            float last = s0;
            for (float s = s0; s < L - s1; s += step) last = s;
            return Mathf.Min(last + len, L - s1);
        }

        static SerializedProperty P(Object o, string f) => new SerializedObject(o).FindProperty(f);

        static Material Mat(string name)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(MatDir + name + ".mat");
            Assert.IsNotNull(m, "malzeme yok: " + name);
            return m;
        }

        /// <summary>Her üçgenin ön yüzü (Unity: (b − a) × (c − a)) köşe normaliyle aynı yönde; yatay ağlarda yukarı.</summary>
        static void AssertWindingMatchesNormals(Mesh m, string what)
        {
            var v = m.vertices; var n = m.normals; var t = m.triangles;
            Assert.AreEqual(v.Length, n.Length, what + ": her köşede normal");
            for (int i = 0; i < t.Length; i += 3)
            {
                var cross = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                Assert.Greater(Vector3.Dot(cross, n[t[i]]), 0f, what + ": üçgen " + i / 3 + " normalin tersine sarılı");
            }
        }

        static void Kill(params Object[] objects)
        {
            foreach (var o in objects) if (o != null) Object.DestroyImmediate(o);
        }

        /// <summary>Tasarımın yolu ve işaretleri tokenlardan (sahnedeki değerlerle aynı kaynak).</summary>
        static RaidDesignMarks SpecFromTokens() => new RaidDesignMarks
        {
            size = Tok("marks.rev6.sizes.default"), guideSize = Tok("marks.rev6.sizes.guide"), ringsSize = Tok("marks.rev6.sizes.rings"),
            selSize = Tok("marks.rev6.sizes.sel"), hoverObjSize = Tok("marks.rev6.sizes.hoverObj"),
            ventSize = Tok("marks.rev6.vent.size"), yVent = Tok("marks.rev6.vent.y"),
            ghostSize = Tok("marks.rev6.ghost.size"), yGhost = Tok("marks.rev6.ghost.y"), ghostYawRad = Tok("marks.rev6.ghost.model.yawRad"),
            yWalk = Tok("marks.rev6.y.walk"), yExit = Tok("marks.rev6.y.exit"), yHover = Tok("marks.rev6.y.hover"), yHoverObj = Tok("marks.rev6.y.hoverObj"),
            yTarget = Tok("marks.rev6.y.target"), yTargetX = Tok("marks.rev6.y.targetX"), yIncoming = Tok("marks.rev6.y.incoming"),
            yRings = Tok("marks.rev6.y.rings"), yBrackets = Tok("marks.rev6.y.brackets"), ySel = Tok("marks.rev6.y.sel"), yGuide = Tok("marks.rev6.y.guide"),
            pathSegment = new Vector2(Tok("marks.path.segUnits[0]"), Tok("marks.path.segUnits[1]")), pathStep = Tok("marks.path.stepUnits"),
            pathY = Tok("marks.path.y"), pathTrimStart = Tok("marks.path.trimStart"), pathTrimEnd = Tok("marks.path.trimEnd"),
            pathCornerGap = Tok("marks.path.cornerGap"), pathJointRadius = Tok("marks.path.jointR"), pathJointY = Tok("marks.path.jointY"),
            pathJointSegments = (int)Tok("marks.path.jointSegments"),
            pathArrow = Enumerable.Range(0, 3).Select(i => new Vector2(Tok($"marks.path.arrow[{i}][0]"), Tok($"marks.path.arrow[{i}][1]"))).ToArray(),
            pathArrowBack = Tok("marks.path.arrowBack"), pathArrowY = Tok("marks.path.arrowY"),
            pathFreeSegment = new Vector2(Tok("marks.pathFree.segUnits[0]"), Tok("marks.pathFree.segUnits[1]")), pathFreeStep = Tok("marks.pathFree.stepUnits"),
        };

        // ---------------------------------------------------------------------------------------------------------------------
        // 1. grup: ağlar
        // ---------------------------------------------------------------------------------------------------------------------

        /// <summary>Kanal kareleri boş (Ek5-B2b: üst yüz artık GLB'nin plakaları): karenin plakası ve derzi kapalı, gövdesinde boşluk var, öteki
        /// karelerinki açık; kanal yer değiştirince eski karenin plakası ve derzi geri gelir, aynı kümede yeniden kurulmaz.</summary>
        [Test]
        public void SteelTop_ChannelCellsAreHoles()
        {
            WithSteelBoard((scene, steel) =>
            {
                var layouts = new[]
                {
                    new HashSet<(int, int)> { (2, 3), (2, 4), (7, 0) }, new HashSet<(int, int)>(), new HashSet<(int, int)> { (4, 5), (5, 5) },
                    new HashSet<(int, int)> { (0, 2), (0, 3), (0, 4) },
                };
                foreach (var holes in layouts)
                {
                    steel.Build(holes);
                    AssertPafta(steel, holes, "kanal " + string.Join(" ", holes));
                    var mesh = steel.Body.sharedMesh;
                    steel.Build(holes.Reverse().ToList());
                    Assert.AreSame(mesh, steel.Body.sharedMesh, "aynı kareler için yeniden kurulmaz");
                }
                // Tahtanın dışındaki kare yok sayılır
                steel.Build(new[] { (4, 5), (8, 1), (-1, 3) });
                AssertPafta(steel, new HashSet<(int, int)> { (4, 5) }, "tahta dışı kare");
            });
        }

        static bool Inside(Vector2 p, Vector3 a, Vector3 b, Vector3 c)
        {
            float S(Vector2 q, Vector3 u, Vector3 w) => (q.x - w.x) * (u.z - w.z) - (u.x - w.x) * (q.y - w.z);
            float d1 = S(p, a, b), d2 = S(p, b, c), d3 = S(p, c, a);
            bool neg = d1 < -1e-6f || d2 < -1e-6f || d3 < -1e-6f, pos = d1 > 1e-6f || d2 > 1e-6f || d3 > 1e-6f;
            return !(neg && pos);
        }

        /// <summary>board7.js bodyRects: kanalsız tek kutu; tek kanal karesi dört parça (üst, karenin iki yanı, alt); alan delik kadar eksik.
        /// Kutular ağının ön yüzleri normalleriyle aynı yönde, üstü −drop, kalınlık tokenda.</summary>
        [Test]
        public void SteelBody_RectsFollowTheChannel_BoxesFaceOutwards()
        {
            float rim = Tok("board.rimUnits"), lo = -rim, hi = 8 + rim;
            // Ek5-B2b (PROMPT_rev6_ek5 §3.4): dış ölçü 8,92, kalınlık 0,32, y −0,05 … −0,37
            Assert.AreEqual(8.92f, hi - lo, 1e-5f);
            Assert.AreEqual(Tok("board.topSizeUnits"), hi - lo, 1e-5f);
            Assert.AreEqual(0.32f, Tok("board.thickness"), 1e-6f);
            Assert.AreEqual(0.05f, Tok("board.bodyDropUnits"), 1e-6f);
            var none = RaidSteelBoard.BodyRects(new HashSet<(int, int)>(), lo, hi);
            Assert.AreEqual(1, none.Count, "kanalsız tek kutu");
            Assert.AreEqual((lo, hi, lo, hi), none[0]);

            var one = RaidSteelBoard.BodyRects(new HashSet<(int, int)> { (3, 2) }, lo, hi);
            Assert.AreEqual(4, one.Count, "üst blok, karenin solu, sağı, alt blok");
            CollectionAssert.Contains(one, (lo, 3f, 2f, 3f));
            CollectionAssert.Contains(one, (4f, hi, 2f, 3f));
            Assert.AreEqual((hi - lo) * (hi - lo) - 1, one.Sum(r => (r.x1 - r.x0) * (r.z1 - r.z0)), 1e-4f);

            // Kenardaki kanal (x 0) ve dikey kanal: aynı parçalı ardışık satırlar birleşir
            var column = RaidSteelBoard.BodyRects(new HashSet<(int, int)> { (0, 2), (0, 3), (0, 4) }, lo, hi);
            Assert.AreEqual(4, column.Count);
            CollectionAssert.Contains(column, (lo, 0f, 2f, 5f));
            CollectionAssert.Contains(column, (1f, hi, 2f, 5f));

            float depth = Tok("board.thickness"), drop = Tok("board.bodyDropUnits");
            var m = RaidSteelBoard.BoxesMesh(one, depth, drop);
            try
            {
                Assert.AreEqual(one.Count * 6 * 4, m.vertexCount, "kutu başına altı yüz");
                AssertWindingMatchesNormals(m, "gövde");
                Assert.AreEqual(-drop, m.bounds.max.y, 1e-6f, "üstü −drop");
                Assert.AreEqual(-drop - depth, m.bounds.min.y, 1e-6f, "kalınlık");
                Assert.AreEqual(-4 - rim, m.bounds.min.x, 1e-5f);
                Assert.AreEqual(4 + rim, m.bounds.max.z, 1e-5f);
            }
            finally { Kill(m); }
        }

        // ---------------------------------------------------------------- Ek5-B2b: karma pafta (PROMPT_rev6_ek5 §3.4, Ek5-S13 a)

        const string PaftaBos = "pafta/pafta_bos", PaftaTekOda = "pafta/pafta_tek_oda";
        /// <summary>pafta_tek_oda.glb'nin kanalı: E3 ve F3.</summary>
        static readonly HashSet<(int x, int y)> DesignChannel = new HashSet<(int, int)> { (4, 5), (5, 5) };
        /// <summary>Plaka malzemelerinin glTF dizini, ton 0 … 5 sırasıyla (analiz sahne3b §3.4).</summary>
        static readonly int[] ToneMaterialIndex = { 2, 6, 3, 7, 5, 4 };

        /// <summary>Paketin GLB'si tahta dünyasında (kök (−4; 0; 4), 180°; Ek5-V14, V15); düğüm → malzeme girdisi set JSON'undan.</summary>
        static void WithPaftaGlb(string key, Action<List<(MeshRenderer r, Rev6Ek4MenuGlb.Entry e)>> body)
        {
            var set = Rev6Ek4MenuGlb.BaskinSet;
            var byNode = Rev6Ek4MenuGlb.ByNode(Rev6Ek4MenuGlb.Load(set).glbs[key]);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(set.ModelPath(key));
            Assert.IsNotNull(model, set.ModelPath(key));
            var holder = new GameObject("Pafta kâhini") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                holder.transform.SetPositionAndRotation(new Vector3(-4, 0, 4), Quaternion.Euler(0, 180, 0));
                Object.Instantiate(model, holder.transform);
                var parts = new List<(MeshRenderer, Rev6Ek4MenuGlb.Entry)>();
                foreach (var r in holder.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Assert.IsTrue(Rev6Ek4MenuGlb.TryNodeIndex(r.name, out int node), r.name);
                    parts.Add((r, byNode[node]));
                }
                body(parts);
            }
            finally { Kill(holder); }
        }

        static void WithSteelBoard(Action<Scene, RaidSteelBoard> body) => WithRaidScene((scene, root) =>
        {
            var steel = root("SteelBoard").GetComponent<RaidSteelBoard>();
            try { body(scene, steel); }
            finally { KillBody(steel); }
        });

        /// <summary>Düzenleme modunda kurulan gövdenin ağı (DontSave) sahneyle birlikte gitmez.</summary>
        static void KillBody(RaidSteelBoard steel)
        {
            if (steel != null && steel.Body != null && steel.Body.sharedMesh != null && !AssetDatabase.Contains(steel.Body.sharedMesh)) Kill(steel.Body.sharedMesh);
        }

        static HashSet<(int x, int y)> ChannelOf(Baskin.BState B)
        {
            var channel = new HashSet<(int, int)>();
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                    if (Baskin.CellAt(B, x, y).T == "cable") channel.Add((x, y));
            return channel;
        }

        /// <summary>Kurulmuş paftanın bütünü: kanal karelerinde plaka ve derz kapalı, öteki 64 − n karede açık ve tonu diziden; GLB gövdesi ve
        /// gövde kutuları 8,92 / 0,32, üst yüzü kanal kadar eksik, kanal karesinin ortası boş.</summary>
        static void AssertPafta(RaidSteelBoard steel, HashSet<(int x, int y)> channel, string what)
        {
            CollectionAssert.AreEquivalent(channel, steel.Holes, what + ": delikler = kanal kareleri");
            var tone = RaidSteelBoard.ToneSequence(channel, steel.Tones.Count, (uint)steel.ToneSeed);
            for (int k = 0; k < 64; k++)
            {
                bool hole = channel.Contains((k % 8, k / 8));
                string cell = what + " · " + RaidBoard3D.CellName(k % 8, k / 8);
                Assert.AreEqual(!hole, steel.Plates[k].enabled && steel.Plates[k].gameObject.activeInHierarchy, cell + " plakası");
                Assert.AreEqual(!hole, steel.Joints[k].enabled && steel.Joints[k].gameObject.activeInHierarchy, cell + " derzi");
                Assert.AreEqual(hole, tone[k] < 0, cell + " tonu");
                if (!hole) Assert.AreSame(steel.Tones[tone[k]], steel.Plates[k].sharedMaterial, cell + " tonu " + tone[k]);
            }
            Assert.IsFalse(steel.GlbBody.enabled, what + ": GLB'nin deliksiz gövdesi kapalı");

            var m = steel.Body.sharedMesh;
            Assert.IsTrue(steel.Body.gameObject.activeInHierarchy && steel.Body.GetComponent<MeshRenderer>().enabled, what + ": gövde görünür");
            AssertWindingMatchesNormals(m, what + " gövde");
            float half = 4 + Tok("board.rimUnits"), top = -Tok("board.bodyDropUnits"), bottom = top - Tok("board.thickness");
            AreClose(new Vector3(-half, bottom, -half), m.bounds.min, what + " gövde altı", 1e-5f);
            AreClose(new Vector3(half, top, half), m.bounds.max, what + " gövde üstü", 1e-5f);
            var v = m.vertices; var n = m.normals; var t = m.triangles;
            float area = 0; var covered = new bool[64];
            for (int i = 0; i < t.Length; i += 3)
            {
                if (n[t[i]].y < 0.5f) continue;
                area += Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).magnitude * 0.5f;
                for (int k = 0; k < 64; k++)
                {
                    var c = RaidBoard3D.W(k % 8, k / 8);
                    covered[k] |= Inside(new Vector2(c.x, c.z), v[t[i]], v[t[i + 1]], v[t[i + 2]]);
                }
            }
            Assert.AreEqual(4 * half * half - channel.Count, area, 1e-2f, what + ": gövdenin üstü 8,92² − kanal");
            for (int k = 0; k < 64; k++) Assert.AreEqual(!channel.Contains((k % 8, k / 8)), covered[k], what + " · " + RaidBoard3D.CellName(k % 8, k / 8) + " gövdesi");
        }

        /// <summary>
        /// Ton dizisi (board7.js <c>buildPafta</c>: rng(9), satır satır, kanal karesi sayı çekmez) paketin iki GLB'siyle kare kare aynı:
        /// kanalsız 64/64, E3–F3 kanallı 62/62. (u + v) tekse plaka 180° döner. Tokenın ton malzemeleri setin o dizindeki malzemeleri; renkleri
        /// board.base × ton (doğrusal), pürüzleri board.smoothness.
        /// </summary>
        [TestCase(PaftaBos, 64)]
        [TestCase(PaftaTekOda, 62)]
        public void Pafta_ToneSequence_MatchesGlb(string key, int count)
        {
            var channel = key == PaftaTekOda ? DesignChannel : new HashSet<(int, int)>();
            var tone = RaidSteelBoard.ToneSequence(channel, ToneMaterialIndex.Length, (uint)Tok("board.plates.toneSeed"));
            Assert.AreEqual(count, tone.Count(t => t >= 0));
            WithPaftaGlb(key, parts =>
            {
                var seen = new HashSet<int>(); int same = 0;
                foreach (var (r, e) in parts)
                {
                    int t = Array.IndexOf(ToneMaterialIndex, e.materialIndex);
                    if (t < 0) continue;
                    var c = r.bounds.center;
                    int x = Mathf.RoundToInt(c.x + 3.5f), y = Mathf.RoundToInt(3.5f - c.z);
                    AreClose(new Vector3(x - 3.5f, -0.025f, 3.5f - y), c, r.name + " kare merkezinde");
                    Assert.IsTrue(seen.Add(8 * y + x), r.name + " karesinde ikinci plaka");
                    if (tone[8 * y + x] == t) same++;
                    Assert.AreEqual(0, Mathf.DeltaAngle(r.transform.localEulerAngles.y, (x + y) % 2 * 180), 0.01f, RaidBoard3D.CellName(x, y) + " dönüşü");
                    Assert.AreEqual(TokText("board.plates.toneMaterials[" + t + "]"), Rev6Ek4MenuGlb.BaskinSet.MaterialPath(e.unity), "ton " + t + " malzemesi");
                }
                Assert.AreEqual(count, seen.Count, "GLB'nin plakaları");
                Assert.AreEqual(count, same, "ton dizisi GLB ile aynı");
            });
            for (int t = 0; t < ToneMaterialIndex.Length; t++)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(TokText("board.plates.toneMaterials[" + t + "]"));
                AreClose((TokColor("board.base").linear * Tok("board.plates.tones[" + t + "]")).gamma, m.GetColor("_BaseColor"), "ton " + t + " = taban × çarpan");
                Assert.AreEqual(Tok("board.smoothness[" + t % 3 + "]"), m.GetFloat("_Smoothness"), 1e-4f, "ton " + t + " pürüzü");
                Assert.AreEqual(Tok("board.metallic"), m.GetFloat("_Metallic"), 1e-4f, "ton " + t + " metali");
            }
        }

        /// <summary>Gövde kutuları (board7.js <c>bodyRects</c>) paketin GLB'leriyle ±1 mm aynı: E3–F3 kanallı dört kutu, kanalsız tek kutu;
        /// köşe köşe konum, normal ve UV (gövdenin pürüz haritası aynı yere düşer).</summary>
        [TestCase(PaftaTekOda, 4)]
        [TestCase(PaftaBos, 1)]
        public void Pafta_HybridBody_MatchesTekOdaGlb(string key, int boxes)
        {
            var channel = key == PaftaTekOda ? DesignChannel : new HashSet<(int, int)>();
            float rim = Tok("board.rimUnits"), depth = Tok("board.thickness"), drop = Tok("board.bodyDropUnits");
            var rects = RaidSteelBoard.BodyRects(channel, -rim, 8 + rim);
            Assert.AreEqual(boxes, rects.Count);
            WithPaftaGlb(key, parts =>
            {
                var glb = parts.Where(p => p.e.materialIndex == 0).Select(p => p.r).ToList();
                Assert.AreEqual(boxes, glb.Count, "GLB'nin gövde düğümleri");
                foreach (var q in rects)
                {
                    var min = new Vector3(q.x0 - 4, -drop - depth, 4 - q.z1); var max = new Vector3(q.x1 - 4, -drop, 4 - q.z0);
                    var r = glb.SingleOrDefault(g => (g.bounds.min - min).magnitude < 1e-3f && (g.bounds.max - max).magnitude < 1e-3f);
                    Assert.IsNotNull(r, $"kutu {min} … {max}: GLB'de karşılığı yok ({string.Join(" | ", glb.Select(g => g.bounds.min + " … " + g.bounds.max))})");
                    var mine = RaidSteelBoard.BoxesMesh(new List<(float, float, float, float)> { q }, depth, drop);
                    try
                    {
                        var m = r.GetComponent<MeshFilter>().sharedMesh;
                        var v = mine.vertices; var n = mine.normals; var uv = mine.uv;
                        var gv = m.vertices; var gn = m.normals; var guv = m.uv;
                        Assert.AreEqual(gv.Length, v.Length, "kutunun köşe sayısı");
                        for (int i = 0; i < gv.Length; i++)
                        {
                            Vector3 at = r.transform.TransformPoint(gv[i]), up = r.transform.TransformDirection(gn[i]);
                            int j = v.Length - 1;
                            while (j >= 0 && ((v[j] - at).magnitude >= 1e-3f || (n[j] - up).magnitude >= 1e-3f)) j--;
                            Assert.GreaterOrEqual(j, 0, $"köşe {at} normal {up}");
                            AreClose(guv[i], uv[j], $"köşe {at} normal {up} UV", 1e-4f);
                        }
                    }
                    finally { Kill(mine); }
                }
            });
        }

        /// <summary>Paftanın ekrandaki yeri, 1920 × 1080, sahnenin kadrajı: 8,92'lik dış karenin (GLB'nin çerçevesi) y 0'daki izdüşümü x 235–1685,
        /// y 20–1045 (±2 px). Ölçüt plakaların düzlemidir: gövdenin altı ve köşe takozları bu aralığın biraz dışına taşar (günlük Ek5-B2a).</summary>
        [Test]
        public void Pafta_ScreenBounds()
        {
            WithSteelBoard((scene, steel) =>
            {
                steel.Build(DesignChannel);
                // Çerçeve: köşe takozları ve pah şeridi dışında tek 0,08 yüksek dörtlü; malzemesi m8 (board.rim)
                var frame = steel.GetComponentsInChildren<MeshRenderer>().Where(r => r.sharedMaterial != null && r.sharedMaterial.name == "e5b_pafta_pafta_bos_m8").ToList();
                Assert.AreEqual(4, frame.Count, "çerçevenin dört kaydı");
                AreClose(TokColor("board.rim"), frame[0].sharedMaterial.GetColor("_BaseColor"), "çerçeve rengi");
                var b = frame[0].bounds;
                foreach (var r in frame) b.Encapsulate(r.bounds);
                Assert.AreEqual(Tok("board.topSizeUnits"), b.size.x, 1e-3f); Assert.AreEqual(Tok("board.topSizeUnits"), b.size.z, 1e-3f);
                Assert.AreEqual(steel.Body.sharedMesh.bounds.size.x, b.size.x, 1e-3f, "gövde çerçeveyle aynı boyda");

                var framing = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SadeRaidCameraFraming>(true)).Single();
                var cam = framing.Camera;
                var target = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = target;
                try
                {
                    framing.Refresh();
                    var px = new[] { (b.min.x, b.min.z), (b.min.x, b.max.z), (b.max.x, b.min.z), (b.max.x, b.max.z) }
                        .Select(c => cam.WorldToScreenPoint(new Vector3(c.Item1, 0, c.Item2))).Select(p => new Vector2(p.x, 1080 - p.y)).ToList();
                    string seen = $"x {px.Min(p => p.x):0.0}–{px.Max(p => p.x):0.0}, y {px.Min(p => p.y):0.0}–{px.Max(p => p.y):0.0}";
                    TestContext.WriteLine(seen);
                    Assert.AreEqual(235f, px.Min(p => p.x), 2f, seen); Assert.AreEqual(1685f, px.Max(p => p.x), 2f, seen);
                    Assert.AreEqual(20f, px.Min(p => p.y), 2f, seen); Assert.AreEqual(1045f, px.Max(p => p.y), 2f, seen);
                }
                finally
                {
                    cam.targetTexture = null;
                    target.Release();
                    Kill(target);
                }
            });
        }

        /// <summary>envK (Ek5-S15 a): 1'den küçükse siyah Occlusion haritası ve güç 1 − envK; 1 ise harita yok.</summary>
        static void HasEnvK(Material m, float envK)
        {
            Assert.AreEqual(envK, Rev6EnvK.Read(m), 1e-5f, m.name + " envK");
            Assert.AreEqual(envK < 1f, m.IsKeywordEnabled("_OCCLUSIONMAP"), m.name + " _OCCLUSIONMAP");
            Assert.AreEqual(envK < 1f ? Rev6Ek4Assets.BlackOcclusionPath : "", AssetDatabase.GetAssetPath(m.GetTexture("_OcclusionMap")), m.name + " Occlusion haritası");
            Assert.AreEqual(envK < 1f ? 1f - envK : 1f, m.GetFloat("_OcclusionStrength"), 1e-5f, m.name + " Occlusion gücü");
        }

        /// <summary>Paftanın envK'sı (PROMPT_rev6_ek5 §3.3; Ek5-B3): değer Tools/ek4/baskin_glb.py'nin JSON'undan (kaynağı paketin malzeme dökümü)
        /// malzemeye Occlusion olarak yazılı; plakalar <c>board.envK</c>, derz ve pah şeridi kendi tokenları, öteki parçalar gövdeninki. Sahne açmaz.</summary>
        [Test]
        public void Pafta_EnvK_FromGlbTableToOcclusion()
        {
            var set = Rev6Ek4MenuGlb.BaskinSet;
            var data = Rev6Ek4MenuGlb.Load(set);
            var names = data.glbs["pafta/pafta_bos"].materials.Select(e => e.unity).ToList();
            Assert.AreEqual(17, names.Count);
            var tones = Enumerable.Range(0, 6).Select(i => System.IO.Path.GetFileNameWithoutExtension(TokText("board.plates.toneMaterials[" + i + "]"))).ToList();
            foreach (var name in names)
            {
                float want = tones.Contains(name) ? Tok("board.envK") : name.EndsWith("_m1") ? Tok("board.joints.envK")
                    : name.EndsWith("_m9") ? Tok("board.edgeStrip.envK") : Tok("board.side.envK");
                Assert.AreEqual(want, data.unityMaterials.Single(v => v.name == name).envK, 1e-5f, name + " JSON");
                HasEnvK(Mat(name), want);
            }
            Assert.AreEqual(6, names.Count(tones.Contains), "altı plaka tonu");
            // Derz (Ek5-I1b): token tasarımın rengi = GLB'nin kaynağı; malzeme kareye göre koyu (baskin_glb.py COLOR_FIT, Ek5-V431), değeri JSON'da
            var source = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(set.jsonPath))["glbs"]["pafta/pafta_bos"]["materials"].Single(e => (string)e["unity"] == "e5b_pafta_pafta_bos_m1");
            AreClose(TokColor("board.joints.color"), HexColor((string)source["baseHex"]), "m1 derzin kaynağı");
            AreClose(JointColor(), Mat("e5b_pafta_pafta_bos_m1").GetColor("_BaseColor"), "m1 derz");
            AreClose(TokColor("board.edgeStrip.color"), Mat("e5b_pafta_pafta_bos_m9").GetColor("_BaseColor"), "m9 pah şeridi");
        }

        static Color HexColor(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : throw new ArgumentException(hex);

        /// <summary>Derz malzemesinin üretecin yazdığı rengi (JSON; COLOR_FIT'ten sonra).</summary>
        static Color JointColor() => HexColor(Rev6Ek4MenuGlb.Load(Rev6Ek4MenuGlb.BaskinSet).unityMaterials.Single(v => v.name == "e5b_pafta_pafta_bos_m1").baseHex);

        /// <summary>Dış pah şeridi (PROMPT_rev6_ek5 §3.4): dört parça çerçevenin dış üst kenarında, gölge atmaz, alır; kurulum bayrağı yeniden
        /// yazar (glTF taşımaz, GLB seti yeniden kurulursa da kapalı kalır).</summary>
        [Test]
        public void Pafta_BevelStrip_CastsNoShadow()
        {
            WithSteelBoard((scene, steel) =>
            {
                float off = Tok("board.edgeStrip.offsetUnits"), y = Tok("board.edgeStrip.y");
                var size = TokVec("board.edgeStrip.sizeUnits");
                Assert.AreEqual(0f, Tok("board.edgeStrip.castShadows"));
                Assert.AreEqual((int)Tok("board.edgeStrip.count"), steel.EdgeStrip.Count);
                var want = new List<Vector3> { new Vector3(0, y, off), new Vector3(0, y, -off), new Vector3(-off, y, 0), new Vector3(off, y, 0) };
                foreach (var r in steel.EdgeStrip)
                {
                    Assert.IsNotNull(r);
                    Assert.AreEqual(1, want.RemoveAll(c => (c - r.bounds.center).magnitude < 1e-3f), r.name + " yeri " + r.bounds.center);
                    AreClose(Mathf.Abs(r.bounds.center.x) < 1e-3f ? size : new Vector3(size.z, size.y, size.x), r.bounds.size, r.name + " boyu", 1e-3f);
                    Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode, r.name + " gölge atmaz");
                    Assert.IsTrue(r.receiveShadows && r.enabled && r.gameObject.activeInHierarchy, r.name);
                    AreClose(TokColor("board.edgeStrip.color"), r.sharedMaterial.GetColor("_BaseColor"), "pah şeridinin rengi");
                    Assert.AreEqual(Tok("board.edgeStrip.metallic"), r.sharedMaterial.GetFloat("_Metallic"), 1e-4f);
                    Assert.AreEqual(Tok("board.edgeStrip.smoothness"), r.sharedMaterial.GetFloat("_Smoothness"), 1e-4f);
                    r.shadowCastingMode = ShadowCastingMode.On;
                }
                steel.Build(DesignChannel);
                Assert.IsTrue(steel.EdgeStrip.All(r => r.shadowCastingMode == ShadowCastingMode.Off), "kurulum bayrağı yazar");
            });
        }

        /// <summary>İşaret düzlemi: 1 × 1, normal ve ön yüz yukarı, UV (0, 0) −x −z köşesinde.</summary>
        [Test]
        public void DesignMarkQuad_UnitSquareFacingUp()
        {
            var q = RaidDesignMarkLayer.UnitQuad();
            Assert.AreSame(q, RaidDesignMarkLayer.UnitQuad(), "paylaşılan ağ");
            Assert.AreEqual(new Vector3(1, 0, 1), q.bounds.size);
            AssertWindingMatchesNormals(q, "işaret düzlemi");
            Assert.IsTrue(q.normals.All(n => n == Vector3.up));
            var v = q.vertices; var uv = q.uv;
            for (int i = 0; i < 4; i++) Assert.AreEqual(new Vector2(v[i].x + 0.5f, v[i].z + 0.5f), uv[i], "UV köşe " + i);
        }

        /// <summary>
        /// Kesik yol (marks.path, birim): düz iki karelik yolda baştan trimStart, sondan trimEnd kırpılmış, step arayla seg boyunda kesikler
        /// (son kesik kırpıya dek kısalır), eklem yok, ucunda üçgen; L yolda köşede eklem dairesi. Hepsi yukarı bakar, yükseklikler tokenda.
        /// </summary>
        [Test]
        public void DesignPath_DashesJointAndArrow_InUnits()
        {
            var spec = SpecFromTokens();
            var straight = RaidDesignMarkLayer.PathMeshOf(new[] { Vector2.zero, new Vector2(3, 0) }, spec);
            var bent = RaidDesignMarkLayer.PathMeshOf(new[] { Vector2.zero, new Vector2(2, 0), new Vector2(2, 2) }, spec);
            try
            {
                float L = 3, s0 = spec.pathTrimStart, s1 = spec.pathTrimEnd;
                int dashes = 0;
                for (float s = s0; s < L - s1; s += spec.pathStep) dashes++;
                Assert.AreEqual(9, dashes, "3 birimde 9 kesik (0,42 + k·0,26 < 2,62)");
                Assert.AreEqual((dashes * 2 + 1) * 3, straight.vertexCount, "kesik başına iki üçgen + uç");
                AssertWindingMatchesNormals(straight, "düz yol");
                var v = straight.vertices;
                // İlk kesik: x 0,42 … 0,58, z ±seg.y/2, y pathY
                var first = v.Take(6).ToArray();
                Assert.AreEqual(s0, first.Min(p => p.x), 1e-5f, "baş kırpısı");
                Assert.AreEqual(s0 + spec.pathSegment.x, first.Max(p => p.x), 1e-5f, "kesik boyu 0,16");
                Assert.AreEqual(spec.pathSegment.y, first.Max(p => p.z) - first.Min(p => p.z), 1e-5f, "kesik eni 0,08");
                Assert.IsTrue(first.All(p => Mathf.Approximately(p.y, spec.pathY)), "kesik yüksekliği");
                // Son kesik sonda trimEnd'e dek
                var dashVerts = v.Take(dashes * 6).ToArray();
                Assert.AreEqual(LastDashEnd(L, s0, s1, spec.pathStep, spec.pathSegment.x), dashVerts.Max(p => p.x), 1e-4f, "son kesik trimEnd'e dek");
                // Uç: ucu sondan arrowBack − arrow[0].x geride, taban ±0,16
                var tip = v.Skip(dashes * 6).ToArray();
                Assert.AreEqual(3, tip.Length);
                Assert.AreEqual(L - spec.pathArrowBack + spec.pathArrow[0].x, tip.Max(p => p.x), 1e-5f, "uç");
                Assert.AreEqual(2 * spec.pathArrow[1].y, tip.Max(p => p.z) - tip.Min(p => p.z), 1e-5f, "uç tabanı");
                Assert.IsTrue(tip.All(p => Mathf.Approximately(p.y, spec.pathArrowY)));

                // L yol: her kolda köşeden cornerGap kırpı, köşede jointSegments dilimli daire
                AssertWindingMatchesNormals(bent, "L yol");
                var bv = bent.vertices;
                var joint = bv.Where(p => Mathf.Approximately(p.y, spec.pathJointY) && (new Vector2(p.x, p.z) - new Vector2(2, 0)).magnitude <= spec.pathJointRadius + 1e-5f).ToArray();
                Assert.AreEqual(spec.pathJointSegments * 3, joint.Length, "köşede eklem dairesi");
                Assert.AreEqual(spec.pathJointRadius, joint.Max(p => (new Vector2(p.x, p.z) - new Vector2(2, 0)).magnitude), 1e-4f, "eklem yarıçapı");
                var leg1 = bv.Where(p => Mathf.Approximately(p.y, spec.pathY) && Mathf.Abs(p.z) <= spec.pathSegment.y).ToArray();
                Assert.AreEqual(LastDashEnd(2, s0, spec.pathCornerGap, spec.pathStep, spec.pathSegment.x), leg1.Max(p => p.x), 1e-4f, "ilk kol köşeden cornerGap önce kesilir");
                Assert.LessOrEqual(leg1.Max(p => p.x), 2 - spec.pathCornerGap + 1e-5f);
            }
            finally { Kill(straight, bent); }
        }

        /// <summary>
        /// Ek5-H1b (Ek5-S156 a): yolun bantta bedava parçası (marks.pathFree, birim; aboard8.js:156): sayılan ağda yok, kendi ağında ince kesikler
        /// (segUnits boy ve en, stepUnits ara; köşelerden cornerGap kırpı); köşe daireleri (parçanın iki ucunda) ve uç sayılan ağda. Bedava parça
        /// yoksa ince ağ boş, sayılan ağ bugünkü yol.
        /// </summary>
        [Test]
        public void DesignPath_FreeSegment_ThinDashesInItsOwnMesh()
        {
            var spec = SpecFromTokens();
            var pts = new[] { Vector2.zero, new Vector2(1, 0), new Vector2(4, 0), new Vector2(4, 1) };
            var thin = new[] { false, true, false };
            var paid = RaidDesignMarkLayer.PathMeshOf(pts, spec, thin, false);
            var free = RaidDesignMarkLayer.PathMeshOf(pts, spec, thin, true);
            var none = RaidDesignMarkLayer.PathMeshOf(pts, spec, new[] { false, false, false }, true);
            var plain = RaidDesignMarkLayer.PathMeshOf(pts, spec);
            var allPaid = RaidDesignMarkLayer.PathMeshOf(pts, spec, new[] { false, false, false }, false);
            try
            {
                float g = spec.pathCornerGap;
                int dashes = 0;
                for (float s = g; s < 3 - g; s += spec.pathFreeStep) dashes++;
                Assert.AreEqual(dashes * 6, free.vertexCount, "bedava parça: yalnız ince kesikler");
                AssertWindingMatchesNormals(free, "bedava parça");
                var fv = free.vertices;
                Assert.AreEqual(1 + g, fv.Min(p => p.x), 1e-5f, "köşeden cornerGap");
                Assert.AreEqual(1 + LastDashEnd(3, g, g, spec.pathFreeStep, spec.pathFreeSegment.x), fv.Max(p => p.x), 1e-4f, "son ince kesik");
                Assert.AreEqual(spec.pathFreeSegment.x, fv.Take(6).Max(p => p.x) - fv.Take(6).Min(p => p.x), 1e-5f, "ince kesiğin boyu");
                Assert.AreEqual(spec.pathFreeSegment.y, fv.Max(p => p.z) - fv.Min(p => p.z), 1e-5f, "ince kesiğin eni");
                Assert.IsTrue(fv.All(p => Mathf.Approximately(p.y, spec.pathY)), "ince kesiğin yüksekliği");
                var pv = paid.vertices;
                // Bant parçası z = 0 çizgisinde (kesiğin yarı eni içinde); dikey son parçanın kesikleri köşeden cornerGap sonra başlar
                Assert.Greater(g, spec.pathSegment.y / 2, "köşe boşluğu kesiğin yarı eninden büyük");
                Assert.IsFalse(pv.Any(p => Mathf.Approximately(p.y, spec.pathY) && p.x > 1 + 1e-4f && p.x < 4 - 1e-4f && Mathf.Abs(p.z) <= spec.pathSegment.y / 2 + 1e-4f), "sayılan ağda bant parçası yok");
                Assert.IsTrue(pv.Any(p => Mathf.Approximately(p.y, spec.pathY) && p.z > g - 1e-4f), "dikey son parça sayılan ağda");
                foreach (var c in new[] { new Vector2(1, 0), new Vector2(4, 0) })
                    Assert.AreEqual(spec.pathJointSegments * 3, pv.Count(p => Mathf.Approximately(p.y, spec.pathJointY) && (new Vector2(p.x, p.z) - c).magnitude <= spec.pathJointRadius + 1e-5f),
                        "bedava parçanın ucunda köşe dairesi " + c);
                Assert.AreEqual(0, none.vertexCount, "bedava parça yoksa ince ağ boş");
                CollectionAssert.AreEqual(plain.vertices, allPaid.vertices, "bedava parçasız yol bugünkü yol");
            }
            finally { Kill(paid, free, none, plain, allPaid); }
        }

        /// <summary>Gölge kopyası düzenleme modunda bir şey yapmaz: boru hattı aynı kalır (Ek4-S155).</summary>
        [Test]
        public void RaidShadowQuality_DoesNothingInEditMode()
        {
            var before = QualitySettings.renderPipeline;
            var go = new GameObject("Gölge testi");
            try
            {
                var q = go.AddComponent<RaidShadowQuality>();
                go.SetActive(false); go.SetActive(true);
                Assert.IsFalse(q.Applied);
                Assert.AreSame(before, QualitySettings.renderPipeline);
            }
            finally { Object.DestroyImmediate(go); }
            Assert.AreSame(before, QualitySettings.renderPipeline);
        }

        /// <summary>İki kat çözünürlüğün ölçeği (Ek5-I7b, Ek5-V423): min(2; 2880 / yükseklik), en az 1. Sayılar render.raid'de; varlığın kendi ölçeği 1.</summary>
        [TestCase(720, 2f), TestCase(1080, 2f), TestCase(1440, 2f), TestCase(2160, 4 / 3f), TestCase(2880, 1f), TestCase(4320, 1f), TestCase(0, 1f)]
        public void DoubleScale_FollowsTheScreenHeight(int height, float scale)
        {
            Assert.AreEqual((2f, 2880f, 1.5f), (Tok("render.raid.maxScale"), Tok("render.raid.maxHeightPx"), Tok("render.raid.bloomQuarterFromScale")));
            Assert.AreEqual(scale, RaidShadowQuality.ScaleFor(height), 1e-5f);
            Assert.AreEqual(1f, AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset").renderScale);
        }

        // ---------------------------------------------------------------------------------------------------------------------
        // 2. grup: Baskin sahnesi = tokenlar
        // ---------------------------------------------------------------------------------------------------------------------

        static void WithRaidScene(Action<Scene, Func<string, GameObject>> body, bool active = false)
        {
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.OpenScene(RaidScene, OpenSceneMode.Additive);
            try
            {
                if (active) SceneManager.SetActiveScene(scene);
                var roots = scene.GetRootGameObjects();
                body(scene, n =>
                {
                    var found = roots.Where(g => g.name == n).ToList();
                    Assert.AreEqual(1, found.Count, "Baskin kökünde tek " + n);
                    return found[0];
                });
            }
            finally
            {
                if (active && previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>B3a masa ve pafta: SteelTable (60 × 60 düzlem; Ek5-B3: y −0,43, e5_masa #131517 / 0,70 / 0,48, envK 0,22; gölge düşürmez, çarpıştırıcısız);
        /// SteelBoard (Ek5-B2b: RaidSteelBoard değerleri board.*, altında pafta_bos prefab'ı; 64 plaka ve 64 derz kare sırasıyla, GLB gövdesi
        /// kapalı, gövde e5_pafta_govde = GLB gövdesinin malzemesi; Ek 4'ün yordamsal üst yüzü ve cıvataları Ek5-B6a'da silindi); eski taban, keçe
        /// ve 2B gölge kapalı (silinmedi); tahtanın paftası.</summary>
        [Test]
        public void Scene_SteelTableAndPlate_FromTokens_OldBaseOff()
        {
            WithRaidScene((scene, root) =>
            {
                var table = root("SteelTable");
                Assert.IsTrue(table.activeSelf);
                AreClose(TokVec("table.centerBoard"), table.transform.position, "masa konumu");
                Assert.AreEqual(Quaternion.identity, table.transform.rotation);
                AreClose(new Vector3(Tok("table.planeM[0]") / 10f, 1, Tok("table.planeM[1]") / 10f), table.transform.localScale, "60 × 60 (Plane 10 birim)");
                Assert.IsNull(table.GetComponent<Collider>(), "masa tıklamayı yutmaz");
                var tr = table.GetComponent<MeshRenderer>();
                Assert.AreSame(Mat("e5_masa"), tr.sharedMaterial);
                Assert.AreEqual(Tok("table.castShadows") != 0 ? ShadowCastingMode.On : ShadowCastingMode.Off, tr.shadowCastingMode);
                Assert.IsTrue(tr.receiveShadows);
                var tm = Mat("e5_masa");
                Assert.AreEqual("Universal Render Pipeline/Lit", tm.shader.name);
                AreClose(TokColor("table.color"), tm.GetColor("_BaseColor"), "masa rengi");
                Assert.AreEqual(Tok("table.metallic"), tm.GetFloat("_Metallic"), 1e-5f);
                Assert.AreEqual(Tok("table.smoothness"), tm.GetFloat("_Smoothness"), 1e-5f);
                HasEnvK(tm, Tok("table.envK"));

                var steelGo = root("SteelBoard");
                var steel = steelGo.GetComponent<RaidSteelBoard>();
                Assert.IsNotNull(steel);
                Assert.AreEqual(Tok("board.rimUnits"), steel.Rim, 1e-6f);
                Assert.AreEqual(Tok("board.topSizeUnits"), steel.TopSize, 1e-5f);
                Assert.AreEqual(Tok("board.thickness"), steel.Thickness, 1e-6f);
                Assert.AreEqual(Tok("board.bodyDropUnits"), P(steel, "bodyDrop").floatValue, 1e-7f);
                Assert.AreEqual((int)Tok("board.plates.toneSeed"), steel.ToneSeed);

                // GLB parçaları: prefab örneği tahta dünyasında, diziler kare sırasıyla
                var glb = steelGo.transform.Cast<Transform>().Single(t => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) == TokText("board.plates.prefab"));
                AreClose(new Vector3(-4, 0, 4), glb.position, "pafta_bos'un kökü (Ek5-V14)");
                Assert.AreEqual(Quaternion.identity, glb.rotation);
                Assert.AreEqual(64, steel.Plates.Count); Assert.AreEqual(64, steel.Joints.Count);
                Vector3 plate = TokVec("board.plates.sizeUnits"), joint = TokVec("board.joints.sizeUnits");
                var jointColor = JointColor();
                for (int k = 0; k < 64; k++)
                {
                    var w = RaidBoard3D.W(k % 8, k / 8);
                    string cell = RaidBoard3D.CellName(k % 8, k / 8);
                    var p = steel.Plates[k]; var j = steel.Joints[k];
                    Assert.IsTrue(p.transform.IsChildOf(glb) && j.transform.IsChildOf(glb), cell);
                    AreClose(new Vector3(w.x, Tok("board.plates.topY") - plate.y / 2, w.z), p.bounds.center, cell + " plakası", 1e-3f);
                    AreClose(plate, p.bounds.size, cell + " plakasının boyu", 1e-3f);
                    AreClose(new Vector3(w.x, Tok("board.joints.y"), w.z), j.bounds.center, cell + " derzi", 1e-3f);
                    AreClose(joint, j.bounds.size, cell + " derzinin boyu", 1e-3f);
                    Assert.AreEqual(ShadowCastingMode.Off, p.shadowCastingMode, cell + " plakası gölge düşürmez (board7.js cast: false)");
                    Assert.IsTrue(p.receiveShadows, cell);
                    AreClose(jointColor, j.sharedMaterial.GetColor("_BaseColor"), "derz rengi");
                }
                Assert.AreEqual(6, steel.Tones.Count);
                for (int i = 0; i < 6; i++) Assert.AreEqual(TokText("board.plates.toneMaterials[" + i + "]"), AssetDatabase.GetAssetPath(steel.Tones[i]), "ton " + i);
                Assert.IsTrue(steel.GlbBody.transform.IsChildOf(glb));
                AreClose(new Vector3(Tok("board.topSizeUnits"), Tok("board.thickness"), Tok("board.topSizeUnits")), steel.GlbBody.bounds.size, "GLB gövdesi", 1e-3f);
                Assert.IsFalse(steel.GlbBody.enabled, "GLB gövdesi sahnede kapalı (yerine delikli ağ)");
                Assert.AreEqual(0, steelGo.GetComponentsInChildren<Collider>(true).Length, "pafta tıklamayı yutmaz");
                // Ek 4'ün yordamsal üst yüzü ve cıvataları silindi (Ek5-B6a): paftanın çocukları yalnız GLB ve gövde
                CollectionAssert.AreEquivalent(new[] { glb, steel.Body.transform }, steelGo.transform.Cast<Transform>(), "SteelBoard'un çocukları");

                // Masa paftanın kaidesinin altında: aralarında boşluk ya da kesişme yok
                var under = glb.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).Min(r => r.bounds.min.y);
                Assert.AreEqual(Tok("table.y"), under, 1e-3f, "masanın üstü paftanın altı");

                // Gövde: tokendaki renk; görünüşü GLB gövdesinin malzemesiyle aynı (pürüz haritası, döşemesi ve envK'sı dâhil)
                Assert.AreSame(steelGo.transform, steel.Body.transform.parent, "gövde paftanın çocuğu");
                var br = steel.Body.GetComponent<MeshRenderer>();
                var side = Mat("e5_pafta_govde"); var twin = steel.GlbBody.sharedMaterial;
                Assert.AreSame(side, br.sharedMaterial);
                Assert.AreEqual(ShadowCastingMode.On, br.shadowCastingMode); Assert.IsTrue(br.receiveShadows);
                AreClose(TokColor("board.side.color"), side.GetColor("_BaseColor"), "gövde");
                Assert.AreEqual(Tok("board.side.metallic"), side.GetFloat("_Metallic"), 1e-5f);
                Assert.AreEqual(TokText("board.side.smoothnessMap"), AssetDatabase.GetAssetPath(side.GetTexture("_MetallicGlossMap")), "gövdenin pürüz haritası");
                Assert.AreEqual(Vector2.one * Tok("board.side.mapTiling"), side.GetTextureScale("_BaseMap"), "döşeme");
                Assert.AreEqual("e5b_pafta_pafta_bos_m0", twin.name);
                Assert.AreSame(twin.shader, side.shader);
                AreClose(twin.GetColor("_BaseColor"), side.GetColor("_BaseColor"), "gövde = GLB gövdesi", 1e-4f);
                foreach (var f in new[] { "_Metallic", "_Smoothness", "_OcclusionStrength", "_Surface", "_Cull", "_BumpScale" })
                    Assert.AreEqual(twin.GetFloat(f), side.GetFloat(f), 1e-5f, "gövde = GLB gövdesi " + f);
                foreach (var f in new[] { "_BaseMap", "_MetallicGlossMap", "_OcclusionMap", "_BumpMap" })
                {
                    Assert.AreSame(twin.GetTexture(f), side.GetTexture(f), "gövde = GLB gövdesi " + f);
                    Assert.AreEqual(twin.GetTextureScale(f), side.GetTextureScale(f), "gövde = GLB gövdesi " + f + " döşemesi");
                }
                CollectionAssert.AreEquivalent(twin.shaderKeywords, side.shaderKeywords);
                HasEnvK(side, Tok("board.side.envK"));

                // Keçe (BoardBackground: 2B gölge ve keçe) ve eski taban kapalı, silinmedi
                Assert.IsFalse(root("BoardBase").activeSelf, "BoardBase kapalı");
                Assert.IsFalse(root("BoardBackground").activeSelf, "keçe ve 2B gölge kapalı");

                var board = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                Assert.AreSame(steel, board.SteelBoard);
            });
        }

        /// <summary>B3b işaretler ve yol: tahtanın tasarım işaretleri malzemeleri e5_isaret_* ve e5_yol; boyut, yükseklik ve yol değerleri
        /// marks.rev6 / marks.path; malzemeler URP Unlit Transparent, ZWrite kapalı, kuyruk 3000 + renderOrder (seçim bir üstte, yol
        /// path.renderOrder); dokular mip'li (Ek4-V183), saydamlık dokudan.</summary>
        [Test]
        public void Scene_DesignMarks_FromTokens_UnlitTransparentNoZWrite()
        {
            WithRaidScene((scene, root) =>
            {
                var board = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                var dm = board.DesignMarks;
                Assert.IsNotNull(dm);
                Assert.IsTrue(dm.Ready, "işaret malzemeleri tam");
                var spec = SpecFromTokens();
                Assert.AreEqual(spec.size, dm.size, 1e-6f); Assert.AreEqual(spec.guideSize, dm.guideSize, 1e-6f);
                Assert.AreEqual(spec.ringsSize, dm.ringsSize, 1e-6f);
                Assert.AreEqual(spec.selSize, dm.selSize, 1e-6f); Assert.AreEqual(spec.hoverObjSize, dm.hoverObjSize, 1e-6f);
                Assert.AreEqual(spec.ventSize, dm.ventSize, 1e-6f); Assert.AreEqual(spec.yVent, dm.yVent, 1e-7f, "y.vent");
                // Ek5-H2 (Ek5-S163 a; aboard8.js :150): hayaletin halkası ve modeli
                Assert.AreEqual(spec.ghostSize, dm.ghostSize, 1e-6f, "ghost.size"); Assert.AreEqual(spec.yGhost, dm.yGhost, 1e-7f, "ghost.y");
                Assert.AreEqual(spec.ghostYawRad, dm.ghostYawRad, 1e-6f, "ghost.model.yawRad");
                Assert.AreEqual(1f, dm.ghostSize, 1e-6f); Assert.AreEqual(0.0068f, dm.yGhost, 1e-7f); Assert.AreEqual(-0.6f, dm.ghostYawRad, 1e-6f);
                Assert.AreEqual(Ek5Dir + "Materials/e5_hayalet_model.mat", AssetDatabase.GetAssetPath(dm.ghostModel));
                AssertUnlitTransparent(dm.ghostModel, "hayaletin modeli", 3000 + (int)Tok("marks.rev6.ghost.model.renderOrder"));
                var ghostColor = TokColor("marks.rev6.ghost.model.color"); ghostColor.a = Tok("marks.rev6.ghost.model.alpha");
                AreClose(ghostColor, dm.ghostModel.GetColor("_BaseColor"), "hayaletin rengi (#E0B183, %50)");
                Assert.IsNull(dm.ghostModel.GetTexture("_BaseMap"), "hayaletin modeli düz renk");
                foreach (var (value, key) in new[] { (dm.yWalk, "walk"), (dm.yExit, "exit"), (dm.yHover, "hover"), (dm.yTarget, "target"), (dm.yHoverObj, "hoverObj"), (dm.yTargetX, "targetX"),
                             (dm.yIncoming, "incoming"), (dm.yRings, "rings"), (dm.yBrackets, "brackets"), (dm.ySel, "sel"), (dm.yGuide, "guide") })
                    Assert.AreEqual(Tok("marks.rev6.y." + key), value, 1e-7f, "y." + key);
                Assert.AreEqual(spec.pathSegment, dm.pathSegment);
                Assert.AreEqual(spec.pathStep, dm.pathStep, 1e-6f); Assert.AreEqual(spec.pathY, dm.pathY, 1e-7f);
                Assert.AreEqual(spec.pathTrimStart, dm.pathTrimStart, 1e-6f); Assert.AreEqual(spec.pathTrimEnd, dm.pathTrimEnd, 1e-6f);
                Assert.AreEqual(spec.pathCornerGap, dm.pathCornerGap, 1e-6f); Assert.AreEqual(spec.pathJointRadius, dm.pathJointRadius, 1e-6f);
                Assert.AreEqual(spec.pathJointY, dm.pathJointY, 1e-7f); Assert.AreEqual(spec.pathJointSegments, dm.pathJointSegments);
                CollectionAssert.AreEqual(spec.pathArrow, dm.pathArrow);
                Assert.AreEqual(spec.pathArrowBack, dm.pathArrowBack, 1e-6f); Assert.AreEqual(spec.pathArrowY, dm.pathArrowY, 1e-7f);

                int order = (int)Tok("marks.rev6.renderOrder.default"), selOrder = (int)Tok("marks.rev6.renderOrder.sel"), ventOrder = (int)Tok("marks.rev6.vent.renderOrder");
                var byKind = new Dictionary<string, Material>
                {
                    ["walk"] = dm.walk, ["hover"] = dm.hover, ["exit"] = dm.exit, ["target"] = dm.target, ["incoming"] = dm.incoming,
                    ["brackets"] = dm.brackets, ["bracketHot"] = dm.bracketHot, ["guide"] = dm.guide, ["rings"] = dm.rings, ["sel"] = dm.sel,
                    ["hoverObj"] = dm.hoverObj, ["targetX"] = dm.targetX, ["vent"] = dm.vent, ["ghost"] = dm.ghost,
                };
                int ghostOrder = (int)Tok("marks.rev6.ghost.renderOrder");
                CollectionAssert.AreEquivalent(MarkKinds, byKind.Keys);
                foreach (var kv in byKind)
                {
                    var m = kv.Value;
                    bool ek5 = Ek5MarkKinds.Contains(kv.Key);
                    Assert.AreEqual((ek5 ? Ek5Dir + "Materials/" : MatDir) + "e5_isaret_" + kv.Key + ".mat", AssetDatabase.GetAssetPath(m), kv.Key);
                    AssertUnlitTransparent(m, kv.Key, 3000 + (kv.Key == "sel" ? selOrder : kv.Key == "vent" ? ventOrder : kv.Key == "ghost" ? ghostOrder : order));
                    var tex = m.GetTexture("_BaseMap");
                    Assert.AreEqual((ek5 ? Ek5Dir + "Textures/" : TexDir) + "isaret_" + kv.Key + ".png", AssetDatabase.GetAssetPath(tex), kv.Key + " dokusu");
                    AreClose(Color.white, m.GetColor("_BaseColor"), kv.Key + " ham doku (ton eşlemeli dünyada, Ek4-V164)");
                    var ti = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex));
                    Assert.IsTrue(ti.mipmapEnabled, kv.Key + " mip (Ek4-V183)");
                    Assert.IsTrue(ti.alphaIsTransparency, kv.Key);
                    Assert.AreEqual(256, tex.width, kv.Key + " 256²");
                }
                Assert.AreSame(Mat("e5_yol"), dm.path);
                AssertUnlitTransparent(dm.path, "yol", 3000 + (int)Tok("marks.path.renderOrder"));
                AreClose(TokColor("marks.path.color"), dm.path.GetColor("_BaseColor"), "yol rengi");
                Assert.IsNull(dm.path.GetTexture("_BaseMap"), "yol düz renk");
                // Ek5-H1b (Ek5-S156 a): yolun bantta bedava parçası (marks.pathFree): ince kesik, açık mavi, aynı sıra
                Assert.AreEqual(spec.pathFreeSegment, dm.pathFreeSegment); Assert.AreEqual(spec.pathFreeStep, dm.pathFreeStep, 1e-6f);
                Assert.AreEqual(new Vector2(0.07f, 0.034f), dm.pathFreeSegment); Assert.AreEqual(0.15f, dm.pathFreeStep, 1e-6f);
                Assert.AreEqual(Ek5Dir + "Materials/e5_yol_bedava.mat", AssetDatabase.GetAssetPath(dm.pathFree));
                AssertUnlitTransparent(dm.pathFree, "yolun bedava parçası", 3000 + (int)Tok("marks.path.renderOrder"));
                AreClose(TokColor("marks.pathFree.color"), dm.pathFree.GetColor("_BaseColor"), "bedava parçanın rengi");
                Assert.IsNull(dm.pathFree.GetTexture("_BaseMap"), "bedava parça düz renk");
            });
        }

        /// <summary>Ek5-G4b şart işaretleri (<see cref="RaidRuleMarks"/>, tasarımın <c>aboard8.js</c> :152): tahtanın düzlem katmanı bağlı; ölçüler
        /// raid_tokens <c>rules.marks</c>'tan (scale, y, order, heights.belt/flood/stop); malzeme e5_sart_isaret (URP Unlit Transparent, ZWrite
        /// kapalı, kuyruk 3000 + order, ham beyaz; doku işaret başına MaterialPropertyBlock'la), harfler PlexMono-Bold SDF.</summary>
        [Test]
        public void Scene_RuleMarks_FromTokens_UnlitTransparentNoZWrite()
        {
            WithRaidScene((scene, root) =>
            {
                var board = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                var rm = board.RuleMarks;
                Assert.IsNotNull(rm);
                Assert.IsTrue(rm.Ready, "şart işaretinin malzemesi ve harfleri bağlı");
                Assert.AreEqual(Tok("rules.marks.scale"), rm.scale, 1e-6f, "scale");
                Assert.AreEqual(Tok("rules.marks.y"), rm.y, 1e-7f, "y");
                Assert.AreEqual((int)Tok("rules.marks.order"), rm.order, "order");
                Assert.AreEqual(Tok("rules.marks.heights.belt"), rm.yBelt, 1e-7f, "heights.belt");
                Assert.AreEqual(Tok("rules.marks.heights.flood"), rm.yFlood, 1e-7f, "heights.flood");
                Assert.AreEqual(Tok("rules.marks.heights.stop"), rm.yStop, 1e-7f, "heights.stop");
                Assert.AreEqual(Ek5Dir + "Materials/e5_sart_isaret.mat", AssetDatabase.GetAssetPath(rm.material));
                AssertUnlitTransparent(rm.material, "şart işareti", 3000 + rm.order);
                AreClose(Color.white, rm.material.GetColor("_BaseColor"), "şart işareti ham doku");
                Assert.AreEqual("Assets/Corrigible/Desk/Resources/Fonts & Materials/PlexMono-Bold SDF.asset", AssetDatabase.GetAssetPath(rm.letters));
            });
        }

        /// <summary>
        /// Ek5-B5 (PROMPT_rev6_ek5.md §3.5'in tablosu): işaretlerin boyu, yüksekliği ve sırası. Sahnedeki değerlerle katmanın türe göre
        /// okuduğu boy ve yükseklik tablonun kendisi; menfez işareti (Ek5-S72, Ek5-V91) ötekilerin altında, yol en üstte. exit dokusu
        /// paketin yeşil kesiği, hoverObj ve targetX paketin dokuları (bayt bayt); menfezin dokusu 256², kenar çizgisi ötekilerin kalınlığında.
        /// </summary>
        [Test]
        public void Marks_Ek5SizesHeightsAndOrder()
        {
            WithRaidScene((scene, root) =>
            {
                var dm = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RaidBoard3D>(true)).Single().DesignMarks;
                var layer = new RaidDesignMarkLayer(dm, null);
                var table = new (RaidDesignMarkLayer.Kind kind, float size, float y, int order)[]
                {
                    (RaidDesignMarkLayer.Kind.Walk, 0.96f, 0.006f, 2), (RaidDesignMarkLayer.Kind.Hover, 0.96f, 0.007f, 2), (RaidDesignMarkLayer.Kind.HoverObj, 1f, 0.007f, 2),
                    (RaidDesignMarkLayer.Kind.Exit, 0.96f, 0.006f, 2), (RaidDesignMarkLayer.Kind.Target, 0.96f, 0.0065f, 2), (RaidDesignMarkLayer.Kind.TargetX, 0.96f, 0.0065f, 2),
                    (RaidDesignMarkLayer.Kind.Incoming, 0.96f, 0.0065f, 2), (RaidDesignMarkLayer.Kind.Brackets, 0.96f, 0.0075f, 2), (RaidDesignMarkLayer.Kind.BracketHot, 0.96f, 0.0075f, 2),
                    (RaidDesignMarkLayer.Kind.Guide, 1.02f, 0.008f, 2), (RaidDesignMarkLayer.Kind.Rings, 1.04f, 0.007f, 2), (RaidDesignMarkLayer.Kind.Sel, 0.96f, 0.0085f, 3),
                    // Ek5-H2 (Ek5-S163 a; aboard8.js :150): hayaletin halkası
                    (RaidDesignMarkLayer.Kind.Ghost, 1f, 0.0068f, 3),
                };
                foreach (var (kind, size, y, order) in table)
                {
                    Assert.AreEqual(size, layer.SizeOf(kind), 1e-6f, kind + " boyu");
                    Assert.AreEqual(y, layer.HeightOf(kind), 1e-7f, kind + " yüksekliği");
                    Assert.AreEqual(3000 + order, layer.MaterialOf(kind).renderQueue, kind + " sırası");
                    Assert.Less(layer.HeightOf(RaidDesignMarkLayer.Kind.Vent), y, "menfez en altta: " + kind);
                    Assert.Less(layer.MaterialOf(RaidDesignMarkLayer.Kind.Vent).renderQueue, 3000 + order, "menfez önce çizilir: " + kind);
                    Assert.Less(y, dm.pathY, "yol üstte: " + kind);
                }
                Assert.Greater(layer.HeightOf(RaidDesignMarkLayer.Kind.Vent), Tok("board.plates.topY"), "menfez plakanın üstünde");
                Assert.AreEqual(0.96f, layer.SizeOf(RaidDesignMarkLayer.Kind.Vent), 1e-6f, "menfez ötekilerin boyunda");
                // Yol: 0,16 × 0,08, y 0,013; köşe r 0,075 ve uç (0,21; 0), (−0,1; ±0,16) y 0,014; sıra 4
                Assert.AreEqual(new Vector2(0.16f, 0.08f), dm.pathSegment);
                Assert.AreEqual(0.26f, dm.pathStep, 1e-6f); Assert.AreEqual(0.013f, dm.pathY, 1e-7f);
                Assert.AreEqual(0.075f, dm.pathJointRadius, 1e-6f); Assert.AreEqual(0.014f, dm.pathJointY, 1e-7f); Assert.AreEqual(0.014f, dm.pathArrowY, 1e-7f);
                CollectionAssert.AreEqual(new[] { new Vector2(0.21f, 0), new Vector2(-0.1f, 0.16f), new Vector2(-0.1f, -0.16f) }, dm.pathArrow);
                Assert.AreEqual(0.3f, dm.pathArrowBack, 1e-6f);
                Assert.AreEqual(0.42f, dm.pathTrimStart, 1e-6f); Assert.AreEqual(0.38f, dm.pathTrimEnd, 1e-6f); Assert.AreEqual(0.1f, dm.pathCornerGap, 1e-6f);
                Assert.AreEqual(3004, dm.path.renderQueue);
                // Dokular
                const string package = DocsPaths.Root + "/UI_Rev6/uygulama_ek5/SonSalter_Rev6_Ek5/dokular/baskin/isaret_";
                foreach (var (kind, dir) in new[] { ("exit", TexDir), ("hoverObj", Ek5Dir + "Textures/"), ("targetX", Ek5Dir + "Textures/") })
                    CollectionAssert.AreEqual(System.IO.File.ReadAllBytes(package + kind + ".png"), System.IO.File.ReadAllBytes(dir + "isaret_" + kind + ".png"), kind + " dokusu paketinki");
                var t = new Texture2D(2, 2);
                try
                {
                    Assert.IsTrue(t.LoadImage(System.IO.File.ReadAllBytes(Ek5Dir + "Textures/isaret_vent.png")));
                    Assert.AreEqual(256, t.width); Assert.AreEqual(256, t.height);
                    const string v = "marks.rev6.vent.texture.";
                    float fill = Tok(v + "fillAlpha"), stroke = Tok(v + "strokeAlpha"), inset = Tok(v + "insetPx"), half = Tok(v + "lineWidthPx") / 2;
                    AreClose(TokColor(v + "color"), t.GetPixel(128, (int)inset), "menfezin rengi");
                    Assert.AreEqual(fill, t.GetPixel(1, 128).a, 1.5f / 255f, "dolgu"); Assert.AreEqual(fill, t.GetPixel((int)(inset + half) + 1, 128).a, 1.5f / 255f, "çizginin içi");
                    Assert.AreEqual(stroke + fill * (1 - stroke), t.GetPixel((int)inset, 128).a, 1.5f / 255f, "kenar çizgisi");
                    Assert.That(Tok(v + "lineWidthPx"), Is.InRange(6f, 14f), "öteki işaretlerin çizgi kalınlığı");
                }
                finally { Object.DestroyImmediate(t); }
            });
        }

        static void AssertUnlitTransparent(Material m, string what, int queue)
        {
            Assert.AreEqual("Universal Render Pipeline/Unlit", m.shader.name, what);
            Assert.AreEqual(1f, m.GetFloat("_Surface"), what + " Transparent");
            Assert.AreEqual(0f, m.GetFloat("_ZWrite"), what + " ZWrite kapalı");
            Assert.AreEqual((float)BlendMode.SrcAlpha, m.GetFloat("_SrcBlend"), what + " alfa karışımı");
            Assert.AreEqual((float)BlendMode.OneMinusSrcAlpha, m.GetFloat("_DstBlend"), what);
            Assert.AreEqual(queue, m.renderQueue, what + " kuyruğu");
        }

        /// <summary>B3c ışık ve ortam: masa lambası (renk, şiddet, yön, yumuşak gölge, güç, bias), gölge kopyası (light.key.runtimeShadow,
        /// Ek4-S155), soğuk dolgu kapalı, tepe spotu (konum, aşağı bakar, renk, URP şiddeti, açılar, menzil, çerez, gölgesiz); özel yansıma küpü ×
        /// light.ambient.reflectionIntensity (Ek5-B3: 1; envK malzemede). Ek5-I1b (Ek5-S174, Ek5-V408): ortam yönlü (<c>light.ambient.mode</c> "SH" =
        /// <see cref="AmbientMode.Custom"/>), sondası <c>light.ambient.probe</c>; Unity sahneye sonda yazmadığı için <see cref="RaidAmbient"/> yazar. Sonda
        /// <c>light.ambient.probeSource</c>'tan türer ve ÷ <c>light.ambient.gradientEnvK</c> yazılıdır: malzemenin Occlusion'u envK ile çarpar
        /// (Ek5-B7, Ek5-S15 a). Gradient'in üç rengi ışığa girmez; geri dönüş için sahnede token ÷ gradientEnvK durur (doğrusal; Ek4-S159).</summary>
        [Test]
        public void Scene_LightsAndEnvironment_FromTokens()
        {
            WithRaidScene((scene, root) =>
            {
                var lampGo = root("Desk Lamp");
                var lamp = lampGo.GetComponent<Light>();
                Assert.AreEqual(LightType.Directional, lamp.type);
                Assert.IsTrue(lamp.enabled && lampGo.activeSelf);
                AreClose(TokColor("light.key.color"), lamp.color, "anahtar ışık rengi");
                Assert.AreEqual(Tok("light.key.intensity"), lamp.intensity, 1e-5f, "URP şiddeti (2,3 / π)");
                AreClose(TokVec("light.key.dir").normalized, lampGo.transform.forward, "anahtar ışık yönü", 1e-3f);
                Assert.AreEqual(LightShadows.Soft, lamp.shadows);
                Assert.AreEqual(Tok("light.key.shadowStrength"), lamp.shadowStrength, 1e-6f);
                Assert.AreEqual(Tok("light.key.shadowBias"), lamp.shadowBias, 1e-6f);
                Assert.AreEqual(Tok("light.key.shadowNormalBias"), lamp.shadowNormalBias, 1e-6f);
                Assert.IsFalse(lampGo.GetComponent<UniversalAdditionalLightData>().usePipelineSettings, "bias ışığın kendi değeri");
                var q = lampGo.GetComponent<RaidShadowQuality>();
                Assert.IsNotNull(q, "gölge kopyası masa lambasında");
                Assert.IsTrue(q.enabled);
                Assert.AreEqual((int)Tok("light.key.runtimeShadow.resolution"), q.Resolution);
                Assert.AreEqual((int)Tok("light.key.runtimeShadow.cascades"), q.Cascades);
                Assert.AreEqual(Tok("light.key.runtimeShadow.distance"), q.Distance, 1e-5f);
                var source = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                Assert.AreSame(q, new SerializedObject(source).FindProperty("renderQuality").objectReferenceValue, "iki kat çözünürlük aynı kopyaya yazılır (Ek5-I7b)");

                Assert.AreEqual(Tok("light.fill.enabled") != 0, root("Cool Fill").activeSelf, "soğuk dolgu (light.fill.enabled)");
                Assert.IsFalse(root("Cool Fill").activeSelf);

                var spotGo = root("Top Spot");
                var spot = spotGo.GetComponent<Light>();
                Assert.AreEqual(LightType.Spot, spot.type);
                AreClose(TokVec("light.top.posBoard"), spotGo.transform.position, "tepe spotu konumu");
                AreClose(TokVec("light.top.dir"), spotGo.transform.forward, "aşağı bakar", 1e-5f);
                AreClose(TokColor("light.top.color"), spot.color, "tepe spotu rengi");
                Assert.AreEqual(Tok("light.top.urpI"), spot.intensity, 1e-3f, "URP şiddeti (420 / π)");
                Assert.AreEqual(Tok("light.top.outerDeg"), spot.spotAngle, 1e-4f);
                Assert.AreEqual(Tok("light.top.innerDeg"), spot.innerSpotAngle, 1e-4f);
                Assert.AreEqual(Tok("light.top.rangeM"), spot.range, 1e-4f);
                Assert.AreEqual(Tok("light.top.shadows") != 0 ? LightShadows.Soft : LightShadows.None, spot.shadows);
                Assert.AreEqual(TokText("light.top.cookieUnity"), AssetDatabase.GetAssetPath(spot.cookie), "çerez");
                Assert.AreEqual(LightmapBakeType.Realtime, spot.lightmapBakeType);
            });
            WithRaidScene((scene, root) =>
            {
                Assert.AreEqual(scene, SceneManager.GetActiveScene());
                Assert.AreEqual("SH", TokText("light.ambient.mode"));
                Assert.AreEqual(AmbientMode.Custom, RenderSettings.ambientMode);
                // Gradient'in değerleri (SH kipinde ışığa girmez): doğrusal değer sahnede sRGB yazılı (Ek4-S159), token ÷ gradientEnvK (Ek5-B7)
                float envK = Tok("light.ambient.gradientEnvK");
                AreClose(TokVec("light.ambient.sky"), (Vector3)(Vector4)RenderSettings.ambientSkyColor.linear * envK, "gökyüzü (doğrusal, × envK)", 1e-4f);
                AreClose(TokVec("light.ambient.equator"), (Vector3)(Vector4)RenderSettings.ambientEquatorColor.linear * envK, "ekvator (doğrusal, × envK)", 1e-4f);
                AreClose(TokVec("light.ambient.ground"), (Vector3)(Vector4)RenderSettings.ambientGroundColor.linear * envK, "zemin (doğrusal, × envK)", 1e-4f);
                // Ek5-I1b: sonda tokenın varlığı; varlık = roomenv SH'ı + yarımküre (gök ve yer rengi, şiddet ÷ π) ÷ gradientEnvK
                var ambient = root("Raid Ambient").GetComponent<RaidAmbient>();
                Assert.IsNotNull(ambient, "sondayı yazan bileşen");
                Assert.IsTrue(ambient.isActiveAndEnabled);
                Assert.AreEqual(TokText("light.ambient.probe"), AssetDatabase.GetAssetPath(ambient.Ambient), "light.ambient.probe");
                var want = AssetDatabase.LoadAssetAtPath<Rev6AmbientSh>(TokText("light.ambient.probeSource.roomenv")).Probe * Tok("light.ambient.probeSource.roomenvScale");
                Color sky = TokColor("light.ambient.probeSource.hemiSky").linear, ground = TokColor("light.ambient.probeSource.hemiGround").linear;
                float hemi = Tok("light.ambient.probeSource.hemiIntensityThree") / Mathf.PI / envK;
                for (int c = 0; c < 3; c++) { want[c, 0] += (sky[c] + ground[c]) / 2 * hemi; want[c, 1] += (sky[c] - ground[c]) / 2 * hemi; }
                SameProbe(want, ambient.Ambient.Probe, "varlık tokenlardan türer");
                SameProbe(ambient.Ambient.Probe, RenderSettings.ambientProbe, "etkin sahnenin sondası");
                // Yönlü: yukarı > güney (kameraya bakan) > batı; Gradient bütün yanlara aynı ışınımı veriyordu (Ek5-S174)
                var probe = new Color[4];
                RenderSettings.ambientProbe.Evaluate(new[] { Vector3.up, Vector3.back, Vector3.left, Vector3.down }, probe);
                Assert.Greater(probe[0].g, probe[1].g, "SH: yukarı > güney");
                Assert.Greater(probe[1].g, probe[2].g, "SH: güney > batı");
                Assert.Greater(probe[2].g, probe[3].g, "SH: batı > aşağı");
                Assert.AreEqual(Tok("light.ambient.intensity"), RenderSettings.ambientIntensity, 1e-6f);
                Assert.AreEqual(DefaultReflectionMode.Custom, RenderSettings.defaultReflectionMode);
                Assert.AreEqual(TokText("light.ambient.reflectionCube"), AssetDatabase.GetAssetPath(RenderSettings.customReflectionTexture), "roomenv küpü");
                Assert.AreEqual(Tok("light.ambient.reflectionIntensity"), RenderSettings.reflectionIntensity, 1e-6f, "yansıma");
                // envK malzemede (Occlusion; HasEnvK testleri), sonda yok
                Assert.AreEqual(0, scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ReflectionProbe>(true)).Count(), "Baskin'de yansıma sondası yok (küresel küp)");
            }, active: true);
        }

        static void SameProbe(SphericalHarmonicsL2 want, SphericalHarmonicsL2 actual, string what)
        {
            for (int c = 0; c < 3; c++)
                for (int i = 0; i < 9; i++)
                    Assert.AreEqual(want[c, i], actual[c, i], 1e-5f, $"{what}: [{c}, {i}]");
        }

        /// <summary>Ek5-I1b: <see cref="RaidAmbient"/> yalnız kendi sahnesi etkinken yazar. Baskın odanın üstüne yüklenirken, etkinken ve kapandıktan
        /// sonra odanın ortamı (kip, renkler, sonda, yansıma küpü) aynı kalır; baskın her etkinleştiğinde kendi sondasını alır.</summary>
        [Test]
        public void RaidAmbient_WritesOnlyWhileItsSceneIsActive_RoomKeepsItsOwn()
        {
            var room = SceneManager.GetActiveScene();
            var (mode, intensity, probe0) = (RenderSettings.ambientMode, RenderSettings.ambientIntensity, RenderSettings.ambientProbe);
            var marker = new SphericalHarmonicsL2();
            marker.AddAmbientLight(new Color(.11f, .22f, .33f));
            try
            {
                RenderSettings.ambientMode = AmbientMode.Custom;
                RenderSettings.ambientProbe = marker;
                (AmbientMode, Color, Color, Color, float, DefaultReflectionMode, Texture, float) Env() => (RenderSettings.ambientMode, RenderSettings.ambientSkyColor,
                    RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor, RenderSettings.ambientIntensity, RenderSettings.defaultReflectionMode,
                    RenderSettings.customReflectionTexture, RenderSettings.reflectionIntensity);
                var before = Env();
                void RoomIsUntouched(string when)
                {
                    Assert.AreEqual(room, SceneManager.GetActiveScene(), when);
                    Assert.AreEqual(before, Env(), when);
                    SameProbe(marker, RenderSettings.ambientProbe, when);
                }
                WithRaidScene((scene, root) =>
                {
                    var asset = root("Raid Ambient").GetComponent<RaidAmbient>().Ambient.Probe;
                    RoomIsUntouched("baskın yüklü, oda etkin");
                    for (int i = 0; i < 2; i++)
                    {
                        try
                        {
                            Assert.IsTrue(SceneManager.SetActiveScene(scene));
                            SameProbe(asset, RenderSettings.ambientProbe, "baskın etkin " + i);
                        }
                        finally { SceneManager.SetActiveScene(room); }
                        RoomIsUntouched("odaya dönüldü " + i);
                    }
                });
                RoomIsUntouched("baskın kapandı");
            }
            finally { (RenderSettings.ambientMode, RenderSettings.ambientIntensity, RenderSettings.ambientProbe) = (mode, intensity, probe0); }
        }

        /// <summary>E5 B3f L3 (Ek4-V220): baskın GLB setinin ışıyan malzemelerinde <c>_EmissionColor</c> manifestin doğrusal değeri × güç
        /// (<c>.gamma</c> yok: URP/Lit'in [HDR] ışıması shader'a dönüşümsüz gider, tasarımın ışıması doğrusal) ve _EMISSION açık. Doğrusal
        /// yazım bayrağı yalnız baskın setinde; menü, K9 ve şalter setleri <c>.gamma</c>'da kalır (Ek4-S167). Sahne açmaz.
        /// Ek5-B2a: paftanın dış pah şeridi (PROMPT_rev6_ek5 §3.4: ışıma rengi × 0,12; rengi SonSalter_BaskinYenileme'den beri #C3CBCF) sette, dört parçada tek malzeme.</summary>
        [Test]
        public void GlbEmission_LinearTimesStrength_OnlyRaidSet()
        {
            var set = Corrigible.Desk.EditorTools.Rev6Ek4MenuGlb.BaskinSet;
            Assert.IsTrue(set.linearEmission, "baskın seti ışımayı doğrusal yazar (Ek4-V220)");
            Assert.IsFalse(Corrigible.Desk.EditorTools.Rev6Ek4MenuGlb.MenuSet.linearEmission, "menü seti .gamma'da (Ek4-S167)");
            Assert.IsFalse(Corrigible.Desk.EditorTools.Rev6Ek4MenuGlb.K9Set.linearEmission, "K9 seti .gamma'da (Ek4-S167)");
            Assert.IsFalse(Corrigible.Desk.EditorTools.Rev6Ek4MenuGlb.SalterSet.linearEmission, "şalter seti .gamma'da (Ek4-S167)");
            var data = Corrigible.Desk.EditorTools.Rev6Ek4MenuGlb.Load(set);
            int n = 0;
            foreach (var v in data.unityMaterials)
            {
                var e = v.emissionLinear;
                if (e == null || e.Length != 4 || e[3] <= 0f || Mathf.Max(e[0], e[1], e[2]) <= 0f) continue;
                var m = AssetDatabase.LoadAssetAtPath<Material>(set.MaterialPath(v.name));
                Assert.IsNotNull(m, "malzeme yok: " + v.name);
                n++;
                var want = new Vector3(e[0] * e[3], e[1] * e[3], e[2] * e[3]);
                AreClose(want, (Vector3)(Vector4)m.GetColor("_EmissionColor"), v.name + " ışıma = doğrusal × güç", 1e-4f);
                Assert.IsTrue(m.IsKeywordEnabled("_EMISSION"), v.name + " _EMISSION açık");
            }
            Assert.GreaterOrEqual(n, 26, "ışıyan malzemeler (B3f: 25; halkalar, gözler, kapı lambaları …; Ek5-B2a: + pah şeridi)");

            // Pah şeridi: #C3CBCF'nin doğrusalı × 0,12; paftada ışıyan tek malzeme
            var pafta = data.glbs["pafta/pafta_bos"];
            var glowing = pafta.materials.Where(e => data.unityMaterials.Single(v => v.name == e.unity).emissionLinear != null).ToList();
            Assert.AreEqual(1, glowing.Count, "paftada ışıyan malzeme: yalnız pah şeridi");
            Assert.AreEqual(4, glowing[0].nodes.Count, "pah şeridinin dört parçası");
            var strip = AssetDatabase.LoadAssetAtPath<Material>(set.MaterialPath(glowing[0].unity));
            ColorUtility.TryParseHtmlString("#C3CBCF", out var edge);
            AreClose((Vector3)(Vector4)(edge.linear * 0.12f), (Vector3)(Vector4)strip.GetColor("_EmissionColor"), "pah şeridi ışıması", 1e-4f);
            AreClose((Vector3)(Vector4)edge, (Vector3)(Vector4)strip.GetColor("_BaseColor"), "pah şeridi tabanı", 1e-4f);
        }

        /// <summary>B3d son işlem: Raid Volume (global, Default katmanı, öncelik 20, ağırlık 1) → RaidVolumeProfile (Ek5-B4: ACES, +0,648 EV, bloom
        /// 0,32 / 1,0 / 0,55, şiddet Ek5-C7, Ek5-S105; vinyet, hareket bulanıklığı, gren, renk saçılması, mercek 0); Raid Camera düz renk #0C0E0F (Ek5-B1), renderer 4
        /// (PC_Renderer_Baskin: PC_Renderer'ın özellikleri, PostWorld yok), Rev6SonDriver "raid" pozu tokenlarda.</summary>
        [Test]
        public void Scene_PostVolumeCameraAndRenderer_FromTokens()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(TokText("post.profile"));
            Assert.IsNotNull(profile, "RaidVolumeProfile");
            Assert.IsTrue(profile.TryGet<Tonemapping>(out var tm) && tm.active && tm.mode.overrideState);
            Assert.AreEqual("ACES", TokText("post.tonemapping"));
            Assert.AreEqual(TonemappingMode.ACES, tm.mode.value);
            Assert.IsTrue(profile.TryGet<ColorAdjustments>(out var ca) && ca.active && ca.postExposure.overrideState);
            Assert.AreEqual(Tok("post.exposureEV"), ca.postExposure.value, 1e-5f, "pozlama");
            Assert.IsFalse(ca.contrast.overrideState || ca.saturation.overrideState || ca.hueShift.overrideState || ca.colorFilter.overrideState, "renk ayarında yalnız pozlama");
            Assert.IsTrue(profile.TryGet<Bloom>(out var bloom) && bloom.active);
            Assert.AreEqual(Tok("post.bloom.intensity"), bloom.intensity.value, 1e-5f);
            Assert.AreEqual(Tok("post.bloom.threshold"), bloom.threshold.value, 1e-5f);
            Assert.AreEqual(Tok("post.bloom.scatter"), bloom.scatter.value, 1e-5f);
            Assert.IsTrue(bloom.intensity.overrideState && bloom.threshold.overrideState && bloom.scatter.overrideState);
            void Off<T>(Func<T, ClampedFloatParameter> intensity) where T : VolumeComponent
            {
                Assert.IsTrue(profile.TryGet<T>(out var c), typeof(T).Name + " bileşeni (kapalı tutmak için)");
                Assert.IsTrue(intensity(c).overrideState, typeof(T).Name + " ezilmiş");
                Assert.AreEqual(0f, intensity(c).value, typeof(T).Name + " 0");
            }
            Off<Vignette>(c => c.intensity);
            Off<MotionBlur>(c => c.intensity);
            Off<FilmGrain>(c => c.intensity);
            Off<ChromaticAberration>(c => c.intensity);
            Off<LensDistortion>(c => c.intensity);
            Assert.IsFalse(profile.TryGet<DepthOfField>(out _), "alan derinliği yok");

            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(TokText("post.renderer"));
            var src = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            Assert.IsNotNull(rd);
            CollectionAssert.AreEqual(src.rendererFeatures.Select(f => f.GetType().Name + (f.isActive ? "" : " (kapalı)")).ToArray(),
                rd.rendererFeatures.Select(f => f.GetType().Name + (f.isActive ? "" : " (kapalı)")).ToArray(), "PC_Renderer'ın özellikleri (Rev6Son, SSAO), PostWorld yok");
            Assert.AreEqual((int)Tok("post.rendererIndex"), RendererIndexOf(rd), "PC_RPAsset listesinde");

            WithRaidScene((scene, root) =>
            {
                var volGo = root("Raid Volume");
                Assert.AreEqual(0, volGo.layer, "Default katmanı");
                var vol = volGo.GetComponent<Volume>();
                Assert.IsTrue(vol.isGlobal);
                Assert.AreEqual(Tok("post.volumePriority"), vol.priority, 1e-6f);
                Assert.AreEqual(1f, vol.weight, 1e-6f);
                Assert.AreSame(profile, vol.sharedProfile);
                Assert.AreEqual(1, scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Volume>(true)).Count(), "Baskin'de tek hacim");

                var camGo = root("Raid Camera");
                var cam = camGo.GetComponent<Camera>();
                Assert.AreEqual(CameraClearFlags.SolidColor, cam.clearFlags);
                AreClose(TokColor("table.cameraBg"), cam.backgroundColor, "kamera arka planı");
                Assert.AreEqual((int)Tok("post.rendererIndex"), P(cam.GetComponent<UniversalAdditionalCameraData>(), "m_RendererIndex").intValue);
                var drivers = camGo.GetComponents<Rev6SonDriver>();
                Assert.AreEqual(1, drivers.Length, "Raid Camera'da tek Rev6SonDriver");
                Assert.AreSame(cam, P(drivers[0], "targetCamera").objectReferenceValue);
                Assert.AreEqual(TokText("post.rev6SonPose"), P(drivers[0], "initialPose").stringValue);
                Assert.IsTrue(Rev6Son.TryFromTheme(SiginakTheme.Active, TokText("post.rev6SonPose"), out _), "raid pozu tokens_siginak'ta");
            });
        }

        static int RendererIndexOf(ScriptableRendererData rd)
        {
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            var list = P(rp, "m_RendererDataList");
            for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == rd) return i;
            return -1;
        }

        // ---------------------------------------------------------------------------------------------------------------------
        // 3. grup: kurulan tahta
        // ---------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Niyetin vuracağı kareler: EMP, alev, buz ve koçta alan + hedef, patlamada yalnız alan, saldırıda hedef; onarım, kalkan, kopya,
        /// kurma, mühür, çekiş (Ek5-H2: tasarım çekişin hedefini taramaz, A11) ve hedefsiz niyet boş (köprünün Marks.Danger'ı ve tahtanın iptal
        /// edilmiş hedefi bundan).
        /// </summary>
        [Test]
        public void DangerTiles_OnlyHarmfulIntents()
        {
            Baskin.IntentView I(string kind, bool target = true, bool none = false) => new Baskin.IntentView
                { Kind = kind, HasTarget = target, TargetNone = none, TargetX = 3, TargetY = 2, Area = new List<Baskin.Pt> { new Baskin.Pt(4, 2), new Baskin.Pt(3, 3) } };
            foreach (var kind in new[] { "emp", "flame", "frost", "ram" }) CollectionAssert.AreEquivalent(new[] { 20, 27, 19 }, RaidBoard3D.DangerTiles(I(kind)).Distinct(), kind);
            CollectionAssert.AreEquivalent(new[] { 20, 27 }, RaidBoard3D.DangerTiles(I("blast")), "patlama: yalnız alan");
            Assert.IsTrue(RaidBoard3D.ShowsBlast(I("blast"))); Assert.IsFalse(RaidBoard3D.ShowsBlast(I("blast", true, true)), "hedefi kalmayan patlama ok göstermez");
            Assert.IsFalse(RaidBoard3D.ShowsBlast(I("flame")));
            CollectionAssert.AreEquivalent(new[] { 19 }, RaidBoard3D.DangerTiles(I("laser")), "saldırı: hedef");
            foreach (var kind in new[] { "repair", "shield", "clone", "build", "seal", "pull" }) CollectionAssert.IsEmpty(RaidBoard3D.DangerTiles(I(kind)), kind + " zarar vermez");
            CollectionAssert.IsEmpty(RaidBoard3D.DangerTiles(I("emp", target: false))); CollectionAssert.IsEmpty(RaidBoard3D.DangerTiles(I("emp", none: true)));
            CollectionAssert.IsEmpty(RaidBoard3D.DangerTiles(null));
        }

        /// <summary>
        /// Ek5-H2 düzeltmesi (doğrulayıcının 3. bulgusu): kopya hayaletinin makine türü (<see cref="RaidBoard3D.CloneUnitType"/>) Core'un
        /// kuralının sunumdaki karşılığı; burada Core'un gerçekten uyandırdığı türe kilitlenir. FacilitySignatureTests.Board kalıbı (weu_1,
        /// tohum 13, olaysız; düz zemin, tek makine ve bir uzman), niyetin hedefi makinenin doğusundaki kare; Core'un tur sonu
        /// (<see cref="Baskin.EndTurn(Baskin.BState)"/>). Çoğaltıcı boş kareye, montajcı hurdaya bir birim uyandırır: türü
        /// CloneUnitType(kind); mühürleyici birim uyandırmaz (null, yalnız halka). Core uyandırdığı türü değiştirirse bu test kırılır;
        /// hayalet sessizce yanlış modeli göstermez.
        /// </summary>
        [Test]
        public void CloneUnitType_MatchesCoreSpawn()
        {
            var plan = FacilityMaps.For(79);
            var wing = plan.Wing("weu_1");
            var room = wing[0];
            var def = GameData.Region(room.Region);
            foreach (var (signature, kind) in new[] { ("cogalt", "clone"), ("montaj", "build"), ("muhur", "seal") })
            {
                var p = new RaidParams { Seed = 13, Region = room.Region, SectorId = room.SectorId, MissionKind = room.Mission, Traits = new List<string> { def.Trait },
                    Signature = signature, Tier = 1, RaidNumber = 1, Tactics = 1, MapSeed = 79, Rooms = wing.Select(r => r.Id).ToList() };
                var b = RaidChain.Open(FacilityDeskKit.Bal(), plan, p, Array.Empty<RoomReport>());
                foreach (var c in b.Cells) { c.T = "floor"; c.O = null; c.Door = 0; c.Vent = 0; c.Belt = 0; }
                b.Units.Clear(); b.Spawns.Clear(); b.SpawnPerTurn = 0;
                var machine = new Baskin.Unit { Id = b.NextId++, Type = signature, Side = 'e', X = 1, Y = 3, Hp = 2, Max = 2, Order = 1 };
                b.Units.Add(machine);
                b.Units.Add(new Baskin.Unit { Id = b.NextId++, Type = "tek", Side = 'p', X = 5, Y = 6, Hp = 3, Max = 3 });
                if (kind == "build") Baskin.CellAt(b, 2, 3).O = new Baskin.Obj { K = "hurda", Hp = 1, Max = 1 };
                int dir = Enumerable.Range(0, 4).FirstOrDefault(d =>
                {
                    machine.Intent = new Baskin.Intent { Kind = kind, Dir = d, Range = 1 };
                    var i = Baskin.Intents(b).Single();
                    return i.HasTarget && !i.TargetNone && i.TargetX == 2 && i.TargetY == 3;
                });
                machine.Intent = new Baskin.Intent { Kind = kind, Dir = dir, Range = 1 };
                var aim = Baskin.Intents(b).Single();
                Assert.AreEqual((true, false, 2, 3), (aim.HasTarget, aim.TargetNone, aim.TargetX, aim.TargetY), kind + ": niyetin hedefi makinenin doğusu");
                var before = new HashSet<int>(b.Units.Select(u => u.Id));
                b.StillTurns = b.Turn + 1;
                Assert.IsTrue(Baskin.EndTurn(b), kind + ": tur sonu");
                var born = b.Units.Where(u => !before.Contains(u.Id)).ToList();
                if (RaidBoard3D.CloneUnitType(kind) is string type)
                {
                    Assert.IsTrue(b.FxList.Any(f => f.K == "spawn" && f.X == 2 && f.Y == 3), kind + ": Core hedefte birim uyandırdı");
                    Assert.AreEqual(1, born.Count, kind + ": tek yeni birim");
                    Assert.AreEqual(born[0].Type, type, kind + ": hayaletin modeli Core'un uyandırdığı tür");
                }
                else Assert.IsEmpty(born, kind + ": birim uyandırmaz, hayalet yalnız halka");
            }
        }

        /// <summary>Uzmanlardan birini, yeteneği niyetlerin vurmadığı bir makineye hasar verecek boş kareye koyar (uzman, makinenin karesi).</summary>
        static (Baskin.Unit u, int tile) Strike(Baskin.BState B, List<int> free, HashSet<int> danger)
        {
            foreach (var u in B.Units.Where(u => Baskin.IsSpecialist(u) && Baskin.CanAct(B, u)).ToList())
            {
                int x = u.X, y = u.Y;
                foreach (int k in free.Where(k => Baskin.CellAt(B, k % 8, k / 8).Vent == 0))
                {
                    u.X = k % 8; u.Y = k / 8;
                    foreach (var p in Baskin.Targets(B, u))
                        if (!danger.Contains(p.Y * 8 + p.X) && B.Units.Any(m => m.Side == 'e' && !m.Dead && m.X == p.X && m.Y == p.Y)
                            && Baskin.Preview(B, u.Id, p.X, p.Y).Fx.Any(f => f.K == "dmg" && f.X == p.X && f.Y == p.Y)) return (u, p.Y * 8 + p.X);
                }
                u.X = x; u.Y = y;
            }
            Assert.Fail("makineye vuracak uzman yok");
            return default;
        }

        /// <summary>
        /// Ek5-B5 (PROMPT_rev6_ek5.md §3.5, "Ne zaman"): üzerine gelme yalnız yürüyüş karesinde (hover) ve binada / nesnede (hoverObj), boş
        /// karede ve birimde yok; yetenek hedefinde yalnız sıcak parantez (önizleme hasarı kırmızı hedef eklemez; süren niyetin hedefi
        /// kalır). İptal gösterilen niyetin karesi targetX, aynı kareyi süren bir niyet de vuruyorsa hedef kalır, sonraki Sync'te geri
        /// döner. Kapı karesi yalnız kaçışta (ÇIKIŞ). Menfez çiftinin iki ucu her zaman işaretli.
        /// </summary>
        [Test]
        public void BuiltBoard_Ek5Hover_CancelledTarget_Exit_Vent()
        {
            WithRaidScene((scene, root) =>
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                var sim = FacilityDeskKit.New();
                FacilityDeskKit.StartFirst(sim);
                live.OpenFacilityForValidation(sim);
                var B = live.State;
                try
                {
                    var layer = board.DesignLayer;
                    bool Unit(int k) => B.Units.Any(u => !u.Dead && Baskin.OnBoard(u) && u.Y * 8 + u.X == k);
                    Baskin.Cell Cell(int k) => Baskin.CellAt(B, k % 8, k / 8);
                    for (int k = 0; k < 64; k++) Cell(k).Vent = 0;
                    FacilityDeskKit.Arm(B);   // hedefe ulaşamayan makine niyetsizdir (kayıt 27): niyet kurulur
                    var harmful = Baskin.Intents(B).Where(i => RaidBoard3D.DangerTiles(i).Any()).ToList();
                    Assert.Greater(harmful.Count, 0, "odada saldıran makine var");
                    var danger = harmful.SelectMany(RaidBoard3D.DangerTiles).ToHashSet();
                    var free = Enumerable.Range(0, 64).Where(k => Cell(k).T == "floor" && Cell(k).O == null && !Unit(k) && !danger.Contains(k) && !B.Exits.Any(e => e.Y * 8 + e.X == k)).ToList();
                    Assert.GreaterOrEqual(free.Count, 4);
                    int obj = Enumerable.Range(0, 64).First(k => Cell(k).O != null && !danger.Contains(k)), wall = Enumerable.Range(0, 64).First(k => Cell(k).T == "wall"),
                        machine = B.Units.Where(u => u.Side == 'e' && Baskin.OnBoard(u)).Select(u => u.Y * 8 + u.X).First();
                    var gate = B.Exits[0]; int door = gate.Y * 8 + gate.X;
                    Cell(free[2]).Vent = Cell(free[3]).Vent = 1;

                    List<RaidDesignMarkLayer.Kind> At(int k) => layer.Shown.Where(s => s.y * 8 + s.x == k).Select(s => s.kind).ToList();
                    RaidBoard3D.Marks Marks(int hover = -1) { var m = new RaidBoard3D.Marks { Hover = hover }; m.Danger.UnionWith(danger); m.Moves.Add(free[0]); m.Exits.Add(door); return m; }
                    board.SetGuideTile(null);

                    // Üzerine gelme
                    foreach (var (k, kind, what) in new (int, RaidDesignMarkLayer.Kind?, string)[]
                             { (free[0], RaidDesignMarkLayer.Kind.Hover, "yürüyüş karesi"), (obj, RaidDesignMarkLayer.Kind.HoverObj, "nesne"), (wall, RaidDesignMarkLayer.Kind.HoverObj, "duvar"),
                               (free[1], null, "boş kare"), (machine, null, "makine") })
                    {
                        board.Sync(B, Marks(k));
                        var hovers = layer.Shown.Where(s => s.kind == RaidDesignMarkLayer.Kind.Hover || s.kind == RaidDesignMarkLayer.Kind.HoverObj).ToList();
                        if (kind == null) { CollectionAssert.IsEmpty(hovers, what + ": üzerine gelme işareti yok"); continue; }
                        Assert.AreEqual(1, hovers.Count, what);
                        Assert.AreEqual((kind.Value, k % 8, k / 8), (hovers[0].kind, hovers[0].x, hovers[0].y), what);
                        CollectionAssert.DoesNotContain(At(k), RaidDesignMarkLayer.Kind.Walk, what);
                    }

                    // Yetenek hedefinin üstünde: sıcak parantez; süren bir niyet de oraya vuruyorsa hedef de kalır
                    int struck = danger.First();
                    var aim = Marks(struck); aim.Targets.Add(struck);
                    board.Sync(B, aim);
                    CollectionAssert.IsSupersetOf(At(struck), new[] { RaidDesignMarkLayer.Kind.BracketHot, RaidDesignMarkLayer.Kind.Target }, "niyetin hedefi kalır");
                    CollectionAssert.DoesNotContain(At(struck), RaidDesignMarkLayer.Kind.HoverObj);
                    // Köprünün önizlemesi (R03): vurulacak makinenin karesinde yalnız sıcak parantez, önizleme hasarı kırmızı hedef eklemez
                    var homes = B.Units.Where(Baskin.IsSpecialist).Select(u => (u, u.X, u.Y)).ToList();
                    var strike = Strike(B, free, danger);
                    live.Select(Baskin.UnitKey(live.State, strike.u)); live.Arm(); live.Hover(new Vector2Int(strike.tile % 8, strike.tile / 8));
                    Assert.IsTrue(Baskin.Preview(B, strike.u.Id, strike.tile % 8, strike.tile / 8).Fx.Any(f => f.K == "dmg" && f.Y * 8 + f.X == strike.tile), "önizleme hasar verir");
                    CollectionAssert.AreEquivalent(new[] { RaidDesignMarkLayer.Kind.BracketHot }, At(strike.tile), "yalnız sıcak parantez (R03)");
                    live.ClearSelection();
                    // Kurulumun taşıdığı uzman yerine döner: niyetlerin hedefleri baştakiler
                    foreach (var (u, x, y) in homes) { u.X = x; u.Y = y; }

                    // İptal edilen niyet
                    foreach (var i in harmful)
                    {
                        board.Sync(B, Marks());
                        CollectionAssert.AreEquivalent(danger, layer.Shown.Where(s => s.kind == RaidDesignMarkLayer.Kind.Target).Select(s => s.y * 8 + s.x), "niyetlerin hedefleri");
                        Assert.IsFalse(layer.Shown.Any(s => s.kind == RaidDesignMarkLayer.Kind.TargetX));
                        board.SetIntentPresentation(i.Unit, "cancel");
                        var others = harmful.Where(j => j.Unit != i.Unit).SelectMany(RaidBoard3D.DangerTiles).ToHashSet();
                        CollectionAssert.AreEquivalent(RaidBoard3D.DangerTiles(i).Distinct().Where(k => !others.Contains(k)), layer.Shown.Where(s => s.kind == RaidDesignMarkLayer.Kind.TargetX).Select(s => s.y * 8 + s.x), i.Kind + " iptal");
                        CollectionAssert.AreEquivalent(others, layer.Shown.Where(s => s.kind == RaidDesignMarkLayer.Kind.Target).Select(s => s.y * 8 + s.x), "süren niyetlerin hedefleri kalır");
                    }
                    // Aynı kareyi vuran iki niyetten biri iptal: hedef kalır
                    if (harmful.Count > 1)
                    {
                        board.Sync(B, Marks());
                        foreach (var i in harmful) board.SetIntentPresentation(i.Unit, "cancel");
                        Assert.IsFalse(layer.Shown.Any(s => s.kind == RaidDesignMarkLayer.Kind.Target), "bütün niyetler iptal");
                        CollectionAssert.AreEquivalent(danger, layer.Shown.Where(s => s.kind == RaidDesignMarkLayer.Kind.TargetX).Select(s => s.y * 8 + s.x));
                    }

                    // Kapı ve menfez
                    board.Sync(B, Marks());
                    Assert.IsFalse(B.Escape);
                    CollectionAssert.IsEmpty(At(door).Where(k => k == RaidDesignMarkLayer.Kind.Exit), "kaçış yokken kapı işaretsiz");
                    CollectionAssert.AreEquivalent(new[] { free[2], free[3] }, layer.Shown.Where(s => s.kind == RaidDesignMarkLayer.Kind.Vent).Select(s => s.y * 8 + s.x), "menfez çifti");
                    var m2 = Marks(); m2.Moves.Add(free[2]);
                    board.Sync(B, m2);
                    CollectionAssert.AreEquivalent(new[] { RaidDesignMarkLayer.Kind.Vent, RaidDesignMarkLayer.Kind.Walk }, At(free[2]), "yürüyüş menfezin üstünde, menfez kalır");
                    B.Escape = true;
                    board.Sync(B, Marks());
                    CollectionAssert.Contains(At(door), RaidDesignMarkLayer.Kind.Exit, "kaçışta ÇIKIŞ");
                }
                finally
                {
                    board.DesignLayer?.Release();
                    KillBody(board.SteelBoard);
                }
            });
        }

        /// <summary>Tahtanın canlandırmasını sonuna dek yürütür. EditMode'da saat durur (deltaTime 0): iç canlandırmalar birkaç adımda kesilir.</summary>
        static void RunAnimation(System.Collections.IEnumerator routine)
        {
            for (int guard = 0; routine.MoveNext(); guard++)
            {
                Assert.Less(guard, 500, "canlandırma bitmedi");
                if (routine.Current is System.Collections.IEnumerator inner) for (int i = 0; i < 3 && inner.MoveNext(); i++) { }
            }
        }

        /// <summary>
        /// Ek5-B5 düzeltmesi: <c>targetX</c> yalnız uygulanmamış niyetin. Makine evresinde saldırısını yapıp sonra düşen makinenin (ve infilak
        /// eden Patlayan robotun; efektler Core'dan) kareleri kırmızı hedef kalır, oku soluk ama çarpısız; sırası gelmeden düşenin
        /// kareleri targetX, oku çarpılı. Sonraki Sync'te uygulanmışlık da sıfırlanır.
        /// </summary>
        [Test]
        public void MachinePhase_ExecutedIntentStaysTarget_WhenTheMachineFalls()
        {
            WithRaidScene((scene, root) =>
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                var sim = FacilityDeskKit.New();
                FacilityDeskKit.StartFirst(sim);
                live.OpenFacilityForValidation(sim);
                var B = live.State;
                FacilityDeskKit.Arm(B); FacilityMovesTestKit.Republish(live); // kurulum: bekleyen makineler de hedefli
                try
                {
                    var layer = board.DesignLayer;
                    int[] At(RaidDesignMarkLayer.Kind kind) => layer.Shown.Where(s => s.kind == kind).Select(s => s.y * 8 + s.x).OrderBy(k => k).ToArray();
                    void Sync()
                    {
                        var m = new RaidBoard3D.Marks();
                        foreach (var i in Baskin.Intents(B).Where(i => RaidBoard3D.DangerTiles(i).Any())) { m.Danger.UnionWith(RaidBoard3D.DangerTiles(i)); if (i.Kind != "blast") m.Arrows.Add((i.FromX, i.FromY, i.TargetX, i.TargetY)); }
                        board.Sync(B, m);
                    }

                    // Aynı evrede: yakın vuran makine saldırır ve düşer, bir başkası sırası gelmeden düşer
                    var harmful = Baskin.Intents(B).Where(i => RaidBoard3D.DangerTiles(i).Any()).ToList();
                    var struck = harmful.First(i => !Baskin.UnitTypes[B.Units.Single(u => u.Id == i.Unit).Type].Ranged);
                    var early = harmful.First(i => i.Unit != struck.Unit);
                    var cut = RaidBoard3D.DangerTiles(early).Except(harmful.Where(i => i.Unit != early.Unit).SelectMany(RaidBoard3D.DangerTiles)).OrderBy(k => k).ToArray();
                    Assert.Greater(cut.Length, 0, "sırası gelmeden düşenin kendi karesi var");
                    Baskin.Fx Fx(string k, Baskin.IntentView i, bool target = false) => new Baskin.Fx { K = k, Unit = i.Unit, X = target ? i.TargetX : i.FromX, Y = target ? i.TargetY : i.FromY };
                    // "die" yerinde düşer, "fall" vagonun kenarından (Katar)
                    foreach (var down in new[] { "die", "fall" })
                    {
                        Sync();
                        RunAnimation(board.Animate(B, new List<Baskin.Fx> { Fx("attack", struck, true), Fx(down, struck), Fx(down, early) }, true));
                        CollectionAssert.AreEqual(cut, At(RaidDesignMarkLayer.Kind.TargetX), down + ": yalnız sırası gelmeden düşenin kareleri iptal");
                        CollectionAssert.IsSupersetOf(At(RaidDesignMarkLayer.Kind.Target), RaidBoard3D.DangerTiles(struck).ToArray(), down + ": uygulanmış niyetin karesi hedef kalır");
                        foreach (var (i, cancelled) in new[] { (struck, false), (early, true) })
                        {
                            var arrow = board.IntentLayer[board.IntentOverlay[i.Unit]];
                            Assert.AreEqual((true, false, cancelled), (arrow.Faded, arrow.Beam, arrow.Cancel), down + " " + i.Kind + ": ok soluk, ışınsız; çarpı yalnız iptalde");
                        }
                    }

                    // Sonraki Sync uygulanmışlığı da siler: aynı makinenin yeni niyeti iptal edilebilir
                    Sync();
                    CollectionAssert.IsEmpty(At(RaidDesignMarkLayer.Kind.TargetX));
                    board.SetIntentPresentation(struck.Unit, "cancel");
                    Assert.Greater(At(RaidDesignMarkLayer.Kind.TargetX).Length, 0, "Sync'ten sonra iptal yeniden işler");

                    // Patlayan robot: Core efektleri attack, blast, die sırasıyla yazar; vurulan dört kare hedef kalır
                    var bomb = B.Units.Single(u => u.Id == struck.Unit);
                    FacilityDeskKit.Calm(B);
                    bool Free(int x, int y) => x >= 0 && y >= 0 && x < 8 && y < 8 && Baskin.CellAt(B, x, y).T == "floor" && Baskin.CellAt(B, x, y).O == null && !B.Units.Any(u => Baskin.OnBoard(u) && u.X == x && u.Y == y);
                    int at = Enumerable.Range(0, 64).First(k => Free(k % 8, k / 8) && new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.All(d => Free(k % 8 + d.Item1, k / 8 + d.Item2)));
                    bomb.Dead = false; bomb.Type = "bomba"; bomb.Hp = bomb.Max = 1; bomb.X = at % 8; bomb.Y = at / 8; bomb.Intent = new Baskin.Intent { Kind = "blast", Range = 1 };
                    // Çevresinde ekip ya da istasyon yoksa patlamaz (kayıt 27)
                    var near = FacilityDeskKit.Standing(B)[0]; near.X = at % 8 + 1; near.Y = at / 8; near.Max = near.Hp = 3;
                    board.Build(B); Sync();
                    layer = board.DesignLayer;
                    var blast = new[] { at - 8, at - 1, at + 1, at + 8 };
                    CollectionAssert.AreEqual(blast, At(RaidDesignMarkLayer.Kind.Target), "infilakın dört karesi");
                    Assert.IsTrue(Baskin.EndTurn(B));
                    var order = B.FxList.Where(f => f.Unit == bomb.Id && (f.K == "attack" || f.K == "blast" || f.K == "die")).Select(f => f.K);
                    CollectionAssert.AreEqual(new[] { "attack", "blast", "die" }, order, "Core'un efekt sırası");
                    RunAnimation(board.Animate(B, new List<Baskin.Fx>(B.FxList), true));
                    CollectionAssert.IsEmpty(At(RaidDesignMarkLayer.Kind.TargetX), "infilak eden robotun niyeti iptal değil");
                    CollectionAssert.AreEqual(blast, At(RaidDesignMarkLayer.Kind.Target), "vurulan kareler hedef kalır");
                }
                finally
                {
                    board.DesignLayer?.Release();
                    KillBody(board.SteelBoard);
                }
            });
        }

        /// <summary>
        /// Ek5-C3 (Ek5-V16, PROMPT_rev6_ek5.md §4): makine evresinde sırası gelen makinenin halkası "sırada", oynayınca "oynadı"; niyet sırasında
        /// ondan önce olup niyeti silinmiş makine de "oynadı" (tasarımın R04'ü: EMP'li robot sönük, dron parlak, havan normal). Niyetsiz makine
        /// sıranın sonundaysa son atış bitince söner (Core ona efekt yazmaz). Ekip bu evrede oynamamış görünür; "oynadı" oyuncunun
        /// evresinde, yalnız turunu bitirende (R03). Sonraki Sync halkaları normale döndürür.
        /// </summary>
        [Test]
        public void MachinePhase_RingFollowsTheTurn_TeamLooksUnplayed()
        {
            WithRaidScene((scene, root) =>
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                var sim = FacilityDeskKit.New();
                FacilityDeskKit.StartFirst(sim);
                live.OpenFacilityForValidation(sim);
                var B = live.State;
                FacilityDeskKit.Arm(B); FacilityMovesTestKit.Republish(live); // kurulum: bekleyen makineler de hedefli
                try
                {
                    var machines = B.Units.Where(u => u.Side == 'e' && !u.Dead && u.Intent != null).OrderBy(u => u.Order).ToList();
                    Assert.GreaterOrEqual(machines.Count, 3, "üç makine");
                    UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true; // atış çizgisinin meş'i, yalnız EditMode (canlandırma Play içindir)
                    var (muted, acting, waiting) = (machines[0], machines[1], machines[2]);
                    var mutedIntent = muted.Intent; muted.Intent = null;
                    var team = B.Units.Where(Baskin.IsSpecialist).ToList();
                    var played = team[0]; played.Moved = played.Acted = true;

                    Color Drawn(RaidPieceState.Part part)
                    {
                        var block = new MaterialPropertyBlock(); part.renderer.GetPropertyBlock(block, part.index);
                        return block.HasProperty("_BaseColor") ? block.GetColor("_BaseColor") : part.renderer.sharedMaterials[part.index].GetColor("_BaseColor");
                    }
                    float Glow(Baskin.Unit u)
                    {
                        var ring = board.UnitPiece(u.Id).State.Ring;
                        var block = new MaterialPropertyBlock(); ring.renderer.GetPropertyBlock(block, ring.index);
                        Assert.IsTrue(block.HasProperty("_EmissionColor"), u.Type + ": halkanın bloğu");
                        return block.GetVector("_EmissionColor").x;
                    }
                    void Rings(string when, float a, float b, float c)
                    {
                        Assert.AreEqual(a, Glow(muted), 1e-4f, when + " №" + muted.Order); Assert.AreEqual(b, Glow(acting), 1e-4f, when + " №" + acting.Order);
                        Assert.AreEqual(c, Glow(waiting), 1e-4f, when + " №" + waiting.Order);
                    }
                    float normal = Tok("pieceState.machine.normal"), active = Tok("pieceState.machine.active");
                    Color green = board.UnitPiece(played.Id).State.Front.renderer.sharedMaterials[board.UnitPiece(played.Id).State.Front.index].GetColor("_BaseColor");
                    void Team(string when, bool spent)
                    {
                        foreach (var u in team)
                            AreClose(spent && u == played ? TokColor("pieceState.pawn.doneFront") : green, Drawn(board.UnitPiece(u.Id).State.Front), when + " " + u.Type);
                    }

                    board.Sync(B, live.MarksFor(live.Current));
                    Rings("oyuncunun evresi", normal, normal, normal); Team("oyuncunun evresi", true);

                    var view = Baskin.Intents(B).Single(i => i.Unit == acting.Id);
                    // Tek evre, Core'un listesi gibi: ikinci makine atar (sise kesilir), sonra üçüncünün niyeti su basmış bölmede söner
                    var fx = new List<Baskin.Fx>
                    {
                        new Baskin.Fx { K = "attack", Unit = acting.Id, X = view.TargetX, Y = view.TargetY }, new Baskin.Fx { K = "smoked", Unit = acting.Id, X = view.TargetX, Y = view.TargetY },
                        new Baskin.Fx { K = "flooded", Unit = waiting.Id, X = waiting.X, Y = waiting.Y },
                    };
                    bool seen = false, between = false;
                    void OnFx(Baskin.Fx f, int index, int count)
                    {
                        if (f.K == "attack") seen = true;
                        if (f.K == "flooded") { Rings("atıştan sonra", 0, 0, normal); Team("atıştan sonra", false); between = true; }
                    }
                    board.EffectPlaying += OnFx;
                    var run = board.Animate(B, fx, true);
                    try
                    {
                        Assert.IsTrue(run.MoveNext()); Assert.IsTrue(seen, "atış başladı");
                        Rings("atış", 0, active, normal); Team("makine evresi", false);
                        RunAnimation(run);
                    }
                    finally { board.EffectPlaying -= OnFx; }
                    // Su basmış bölmede sırası geçen makine de oynamış sayılır
                    Assert.IsTrue(between, "ikinci makineden sonra üçüncünün sırası geldi");
                    Rings("suda söndü", 0, 0, 0); Team("makine evresinin sonu", false);

                    board.Sync(B, live.MarksFor(live.Current));
                    Rings("sonraki tur", normal, normal, normal); Team("sonraki eşitleme", true);

                    // Listenin sonuna bir efekt daha eklenir (gerçek evrede uyanma ya da olay adımı): halkalar o efektten önce sönmüş olmalı
                    void PhaseEndsDark(string when, List<Baskin.Fx> list, float lastTurn)
                    {
                        int last = list.FindLastIndex(f => f.K == "attack" || f.K == "flooded");
                        list.Add(new Baskin.Fx { K = "debris", X = waiting.X, Y = waiting.Y });
                        bool checkedAfter = false;
                        void OnPhase(Baskin.Fx f, int index, int count)
                        {
                            if (index == last) Assert.AreEqual(lastTurn, Glow(waiting), 1e-4f, when + ": son atışa dek bekler");
                            if (index == list.Count - 1) { Rings(when + ", atışlar bitti", 0, 0, 0); checkedAfter = true; }
                        }
                        board.EffectPlaying += OnPhase;
                        try { RunAnimation(board.Animate(B, list, true)); }
                        finally { board.EffectPlaying -= OnPhase; }
                        Assert.IsTrue(checkedAfter, when);
                        Rings(when + ", evrenin sonu", 0, 0, 0);
                    }

                    // Bütün makineler niyetsiz: evrede hiç atış yok
                    foreach (var u in machines) u.Intent = null;
                    board.Sync(B, live.MarksFor(live.Current));
                    PhaseEndsDark("hepsi niyetsiz", new List<Baskin.Fx>(), normal);
                    board.Sync(B, live.MarksFor(live.Current)); Rings("hepsi niyetsiz, eşitleme", normal, normal, normal);
                    RunAnimation(board.Animate(B, new List<Baskin.Fx>(), true)); Rings("efektsiz evre", 0, 0, 0);

                    // Niyetsiz makine sıranın sonunda; efektler Core'dan: ona atış yazılmaz
                    muted.Intent = mutedIntent;
                    board.Sync(B, live.MarksFor(live.Current)); Rings("niyetsizler sonda, eşitleme", normal, normal, normal);
                    Assert.IsTrue(Baskin.EndTurn(B));
                    var core = new List<Baskin.Fx>(B.FxList);
                    CollectionAssert.AreEqual(new[] { muted.Id }, core.Where(f => f.K == "attack" || f.K == "flooded").Select(f => f.Unit), "Core'un atışları: yalnız niyeti olan");
                    PhaseEndsDark("niyetsizler sonda", core, normal);
                }
                finally
                {
                    board.DesignLayer?.Release();
                    KillBody(board.SteelBoard);
                }
            });
        }

        /// <summary>
        /// Tesis odası Baskin'de kurulur (GameController'sız): pafta delikleri odanın kanal kareleri (<see cref="AssertPafta"/>); zemin
        /// karolarının görüntüsü kapalı, çarpıştırıcısı açık (seçim); kenar yazıları kurulmaz (A–H / 8–1 GLB'nin çerçevesinde). Sync'in kümeleri tasarımın
        /// katmanında: yürüyüş (üzerine gelinende "üzerine gelinen"), hedef, parantez, seçili; kaçış yokken kapı karesi işaretsiz
        /// (Ek5-B5); boyut, yükseklik ve malzeme spec'ten; bugünkü px'li çerçeveler kapalı. Yürüyüş yolu tasarımın kesik yolu; silinince kalkar.
        /// </summary>
        [Test]
        public void BuiltBoard_PlateHoles_TilesHidden_DesignMarksAndPath()
        {
            WithRaidScene((scene, root) =>
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                var sim = FacilityDeskKit.New();
                FacilityDeskKit.StartFirst(sim);
                live.OpenFacilityForValidation(sim);
                var B = live.State;
                var steel = board.SteelBoard;
                try
                {
                    // Pafta
                    var channel = ChannelOf(B);
                    Assert.Greater(channel.Count, 0, "odada kanal var");
                    AssertPafta(steel, channel, "kurulan oda");
                    Assert.AreEqual(0, board.GetComponentsInChildren<TMPro.TextMeshPro>(true).Count(t => t.name.StartsWith("Pafta ")), "kenar yazıları GLB'de");

                    // Karolar
                    // Ek5-G2a: karesinde duran kural nesnesi (bu odada iki meme) de RaidCell taşır, karo değildir
                    var cells = board.GetComponentsInChildren<RaidCell>(true).Where(c => !c.Model).ToArray();
                    Assert.AreEqual(64, cells.Length);
                    int floors = 0;
                    foreach (var cell in cells)
                    {
                        var kind = Baskin.CellAt(B, cell.X, cell.Y).T;
                        var rs = cell.GetComponentsInChildren<Renderer>(true);
                        if (kind == "wall") { Assert.IsTrue(rs.Any(r => r.enabled), $"{kind} ({cell.X},{cell.Y}) bugünkü modeliyle (B4)"); continue; }
                        // Ek5-G2b: kanal dizinin boyunca tek parça (ChannelRuns); kanal karosunun kendi görüntüsü kapalı, seçilir
                        if (kind == "cable")
                        {
                            Assert.IsTrue(rs.All(r => !r.enabled), $"kanal karosu ({cell.X},{cell.Y}) görüntüsü kapalı");
                            Assert.IsTrue(cell.GetComponentsInChildren<Collider>(true).Any(c => c.enabled), $"kanal karosu ({cell.X},{cell.Y}) seçilir");
                            continue;
                        }
                        floors++;
                        Assert.IsTrue(rs.All(r => !r.enabled), $"zemin karosu ({cell.X},{cell.Y}) görünmez");
                        Assert.IsTrue(cell.GetComponentsInChildren<Collider>(true).Any(c => c.enabled), $"zemin karosu ({cell.X},{cell.Y}) seçilir");
                    }
                    Assert.Greater(floors, 0);

                    // İşaretler
                    var layer = board.DesignLayer;
                    Assert.IsNotNull(layer, "tasarımın işaret katmanı");
                    var me = FacilityDeskKit.Standing(B).First();
                    var free = new List<int>();
                    for (int k = 0; k < 64; k++)
                    {
                        int x = k % Baskin.N, y = k / Baskin.N;
                        var c = Baskin.CellAt(B, x, y);
                        if (c.T == "wall" || c.T == "cable" || c.O != null || B.Units.Any(u => Baskin.OnBoard(u) && u.X == x && u.Y == y)) continue;
                        if (B.Exits.Any(e => e.X == x && e.Y == y)) continue;
                        free.Add(k);
                    }
                    Assert.GreaterOrEqual(free.Count, 5);
                    Assert.Greater(B.Exits.Count, 0);
                    Assert.IsFalse(B.Escape);
                    var gate = B.Exits[0];
                    var marks = new RaidBoard3D.Marks { Selected = me.Id, Hover = free[0] };
                    marks.Moves.Add(free[0]); marks.Moves.Add(free[1]);
                    marks.Danger.Add(free[2]);
                    // B3 düzeltmesi: tehlike + onarım karesinde tehlike önce gelir (B3 öncesiyle aynı öncelik); yalnız onarım karesi bugünkü örtüsüyle
                    marks.Heal.Add(free[2]);
                    marks.Targets.Add(free[3]);
                    marks.Area.Add(free[3]);
                    marks.Heal.Add(free[4]);
                    marks.Exits.Add(gate.Y * Baskin.N + gate.X);
                    board.SetGuideTile(null);
                    board.Sync(B, marks);
                    var expected = new HashSet<(RaidDesignMarkLayer.Kind, int, int)>
                    {
                        (RaidDesignMarkLayer.Kind.Hover, free[0] % 8, free[0] / 8),
                        (RaidDesignMarkLayer.Kind.Walk, free[1] % 8, free[1] / 8),
                        (RaidDesignMarkLayer.Kind.Target, free[2] % 8, free[2] / 8),
                        (RaidDesignMarkLayer.Kind.Brackets, free[3] % 8, free[3] / 8),
                        (RaidDesignMarkLayer.Kind.Sel, me.X, me.Y),
                    };
                    for (int k = 0; k < 64; k++)
                        if (Baskin.CellAt(B, k % 8, k / 8).Vent > 0) expected.Add((RaidDesignMarkLayer.Kind.Vent, k % 8, k / 8));
                    CollectionAssert.AreEquivalent(expected, layer.Shown.Select(s => (s.kind, s.x, s.y)), "Sync → tasarımın işaretleri");
                    var quads = board.GetComponentsInChildren<MeshRenderer>(false).Where(r => r.name.StartsWith("Design mark ")).ToList();
                    // SonSalter_BaskinYenileme §4: yürüme, tehdit, hedef, nişan ve seçim tek parça zemin işaretlerinde; menfez düzlem kalır
                    var floorMarks = board.FloorMarks;
                    Assert.IsNotNull(floorMarks, "zemin işaretleri");
                    void HasMark(int k, params RaidMarksLayer.Mark[] want)
                    {
                        foreach (RaidMarksLayer.Mark mark in Enum.GetValues(typeof(RaidMarksLayer.Mark)))
                            Assert.AreEqual(want.Contains(mark), floorMarks.Has(k % 8, k / 8, mark), $"({k % 8},{k / 8}) {mark}");
                    }
                    HasMark(free[0], RaidMarksLayer.Mark.Move, RaidMarksLayer.Mark.Aim); HasMark(free[1], RaidMarksLayer.Mark.Move); HasMark(free[2], RaidMarksLayer.Mark.Threat);
                    HasMark(free[3], RaidMarksLayer.Mark.Target, RaidMarksLayer.Mark.Area); HasMark(free[4]); HasMark(me.Y * 8 + me.X, RaidMarksLayer.Mark.Selected);
                    var flat = expected.Where(e => e.Item1 == RaidDesignMarkLayer.Kind.Vent).ToList();
                    Assert.AreEqual(flat.Count, quads.Count, "görünen işaret düzlemleri");
                    foreach (var (kind, x, y) in flat)
                    {
                        var w = RaidBoard3D.W(x, y);
                        var r = quads.Single(q => q.name == "Design mark " + kind && Mathf.Abs(q.transform.localPosition.x - w.x) < 1e-4f && Mathf.Abs(q.transform.localPosition.z - w.z) < 1e-4f);
                        Assert.AreSame(layer.MaterialOf(kind), r.sharedMaterial, kind.ToString());
                        if (Baskin.CellAt(B, x, y).T != "wall") Assert.AreEqual(layer.HeightOf(kind), r.transform.localPosition.y, 1e-6f, kind + " yüksekliği (zemin karesi)");
                        Assert.AreEqual(new Vector3(layer.SizeOf(kind), 1, layer.SizeOf(kind)), r.transform.localScale, kind + " boyutu");
                        Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode);
                        Assert.IsFalse(r.receiveShadows);
                    }
                    // Ek5-I8 (Ek5-V445): onarım ve kalkan hedefinin kesik çerçevesi ("Repair edge", free[4]) de kapalı; tasarımın A5'inde yok
                    var old = new[] { "Move edge", "Move hatch", "Danger edge", "Danger hatch", "Repair edge", "Exit edge", "Selected double frame", "Hover" };
                    var stale = board.GetComponentsInChildren<Transform>(false).Where(t => old.Contains(t.name) || Regex.IsMatch(t.name, @"^Frame \d,\d$")).Select(t => t.name).ToList();
                    CollectionAssert.IsEmpty(stale, "bugünkü px'li işaretler kapalı");
                    var tints = board.GetComponentsInChildren<Renderer>(false).Where(r => r.name.StartsWith("Tint ") && r.enabled).Select(r => r.name).ToList();
                    CollectionAssert.AreEquivalent(new[] { "Tint " + free[4] % 8 + "," + free[4] / 8 }, tints,
                        "renkli karo örtüsü yalnız onarım karesinde; tehlike + onarım karesinde örtü yok (tasarımın hedefi)");
                    Assert.IsFalse(board.GetComponentsInChildren<Renderer>(false).Any(r => r.name == "Selected fill" && r.enabled), "seçim dolgusu yok");

                    // Yol
                    var walk = new List<(int x, int y)> { (1, 1), (2, 1), (3, 1), (3, 2), (3, 3) };
                    board.SetMovePath(walk);
                    Assert.IsNull(layer.PathMesh, "yol zemin işaretlerinde"); Assert.IsTrue(floorMarks.HasPath(2, 1) && floorMarks.HasPath(3, 2) && !floorMarks.HasPath(2, 3), "noktalı yol karelerinde");
                    Assert.IsFalse(board.GetComponentsInChildren<Transform>(false).Any(t => t.name == "Move path"), "bugünkü px'li yol yok");
                    // Ek5-S156 (a): bantta bedava adımlar tek ince parça, kendi malzemesiyle; köşe yalnız parçanın uçlarında
                    var belt = new List<(int x, int y)> { (1, 1), (1, 2), (1, 3), (1, 4), (1, 5), (2, 5) };
                    board.SetMovePath(belt, new[] { false, true, true, true, false });
                    Assert.IsNotNull(layer.PathFreeMesh, "bedava parça");
                    var beltPts = new[] { (1, 1), (1, 2), (1, 5), (2, 5) }.Select(p => { var w = RaidBoard3D.W(p.Item1, p.Item2); return new Vector2(w.x, w.z); }).ToList();
                    var expectedFree = RaidDesignMarkLayer.PathMeshOf(beltPts, board.DesignMarks, new[] { false, true, false }, true);
                    try
                    {
                        Assert.AreEqual(expectedFree.vertexCount, layer.PathFreeMesh.vertexCount);
                        Assert.AreEqual(expectedFree.bounds, layer.PathFreeMesh.bounds);
                        Assert.IsFalse(board.GetComponentsInChildren<MeshRenderer>(false).Any(r => r.name == "Design move path"), "kalın parça yerine noktalar");
                    }
                    finally { Kill(expectedFree); }
                    var freeRenderer = board.GetComponentsInChildren<MeshRenderer>(false).Single(r => r.name == "Design move path (free)");
                    Assert.AreSame(board.DesignMarks.pathFree, freeRenderer.sharedMaterial);
                    board.SetMovePath(walk);
                    Assert.IsNull(layer.PathFreeMesh, "bedavasız yolda ince parça yok");
                    board.SetMovePath(null);
                    Assert.IsFalse(floorMarks.HasPath(2, 1), "yol silindi");
                }
                finally
                {
                    board.DesignLayer?.Release();
                    KillBody(steel);
                }
            });
        }

        /// <summary>
        /// Ek5-B2b: kanalın yeri oyunda tohumla değişir. Üreticinin odaları (ilk kanat, ardışık tohumlar) aynı tahtada arka arkaya kurulur; en az
        /// üç farklı kanal yerleşiminin hepsinde paftanın plakaları, derzleri, tonları ve gövdesi odanın kanalını izler.
        /// </summary>
        [Test]
        public void Pafta_GeneratedRooms_FollowTheirChannels()
        {
            WithRaidScene((scene, root) =>
            {
                var live = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LiveRaidDataSource>(true)).Single();
                var board = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RaidBoard3D>(true)).Single();
                var seen = new HashSet<string>();
                try
                {
                    for (uint seed = 79; seed < 79 + 12 && seen.Count < 5; seed++)
                    {
                        var sim = FacilityDeskKit.New(seed);
                        FacilityDeskKit.StartFirst(sim);
                        live.OpenFacilityForValidation(sim);
                        var channel = ChannelOf(live.State);
                        string name = "tohum " + seed + " · " + string.Join(" ", channel.Select(c => RaidBoard3D.CellName(c.x, c.y)));
                        AssertPafta(board.SteelBoard, channel, name);
                        if (seen.Add(string.Join(" ", channel.OrderBy(c => c.y).ThenBy(c => c.x)))) TestContext.WriteLine(name);
                    }
                    Assert.GreaterOrEqual(seen.Count, 3, "farklı kanal yerleşimi");
                }
                finally
                {
                    board.DesignLayer?.Release();
                    KillBody(board.SteelBoard);
                }
            });
        }

        // ---------------------------------------------------------------- kapı

        /// <summary>
        /// Ek 4 · E5 B4 düzeltmesi (Ek4-V199): kapının yeri ve yaw'ı kitin kapısına göre. GLB kapılı kitler (<c>designDoorPose</c>: 12 bölge
        /// kiti) batı/doğu 90, kuzey/güney 0, kenardan 0,42 (Ek5-C4; Ek 4'te 0,4); varsayılan kit (örnek tahta, Mars finali; eski
        /// alçak kapı) eski tablo: batı 0, doğu 180, kuzey 90, güney 270, kenardan 0,15. Her kitin her kapısı (giriş, geçit, çıkış) her
        /// kenarda kenara paralel: uzun yatay ekseni kenar boyunca; varsayılan kitin alçak kapısı tahtanın dışında. Ek5-C4: VERITY
        /// kepenginin ön yüzü kuzeyde ızgaranın kenarından 0,23 dışarıda. Ek5-G2b: kit kapıları tasarımın ölçüsünde ve yerinde; derin kapılar
        /// (eeu, oc, in) tasarımdaki gibi ızgaranın kenarına taşar, B4k'nin dışarı kaydırması kalktı (hedef A5, A7, A11).
        /// </summary>
        [Test]
        public void DoorPose_EveryKitsDoorsLieAlongEveryEdge()
        {
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>("Assets/Corrigible/Settings/RaidPieceLibrary.asset");
            var kits = new[] { lib.defaultKit }.Concat(lib.kits).ToArray();
            Assert.AreEqual(13, kits.Length);
            Assert.IsFalse(lib.defaultKit.designDoorPose, "varsayılan kitin alçak kapısı eski tabloyla");
            var edges = new (string name, Baskin.Pt[] gate, Vector3 dir, float designYaw, float legacyYaw)[]
            {
                ("batı", new[] { new Baskin.Pt(0, 3), new Baskin.Pt(0, 4) }, Vector3.left, 90f, 0f),
                ("doğu", new[] { new Baskin.Pt(7, 3), new Baskin.Pt(7, 4) }, Vector3.right, 90f, 180f),
                ("kuzey", new[] { new Baskin.Pt(3, 0), new Baskin.Pt(4, 0) }, Vector3.forward, 0f, 90f),
                ("güney", new[] { new Baskin.Pt(3, 7), new Baskin.Pt(4, 7) }, Vector3.back, 0f, 270f),
            };
            Assert.IsNull(RaidBoard3D.DoorPose(new[] { new Baskin.Pt(3, 3) }, lib.defaultKit), "kenarda olmayan geçit");
            var shifted = new SortedDictionary<string, float>();
            foreach (var kit in kits)
            {
                Assert.AreEqual(kit != lib.defaultKit, kit.designDoorPose, kit.id + ": GLB kapılı kit");
                foreach (var (name, gate, dir, designYaw, legacyYaw) in edges)
                {
                    var edge = RaidBoard3D.W(3.5f, 3.5f) + dir * 4f;
                    var pose0 = RaidBoard3D.DoorPose(gate, kit).Value;
                    Assert.AreEqual(kit.designDoorPose ? 0.42f : 0.15f, Vector3.Dot(pose0.at - edge, dir), 1e-4f, $"{kit.id} {name}: kenardan uzaklık");
                    Assert.AreEqual(0f, Vector3.Cross(pose0.at - edge, dir).magnitude, 1e-4f, $"{kit.id} {name}: geçidin ortası");
                    Assert.AreEqual(kit.designDoorPose ? designYaw : legacyYaw, pose0.yaw, 1e-4f, $"{kit.id} {name}: yaw");
                    foreach (var prefab in new[] { kit.entryDoor, kit.gateDoor, kit.exitDoor }.Where(p => p != null).Distinct())
                    {
                        var door = Object.Instantiate(prefab, pose0.at, Quaternion.Euler(0, pose0.yaw, 0));
                        try
                        {
                            var b = door.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((x, y) => { x.Encapsulate(y); return x; });
                            float along = dir.x != 0 ? b.size.z : b.size.x, across = dir.x != 0 ? b.size.x : b.size.z;
                            Assert.Greater(along, across, $"{kit.id} {name} {prefab.name}: kapı kenara paralel ({along:F3} / {across:F3})");
                            // Eski alçak kapı kenarın dışında kalır (yan dönük kapı tahtadan 0,45–1,35 taşıyordu); GLB kapılarının ön yüzü kameraya
                            // baktığından doğu ve kuzey kenarında ön çıkıntı (saçak, kasa) paftanın kenarına girebilir (tasarımın kapı modeli)
                            float inner = dir.x != 0 ? (dir.x < 0 ? b.max.x : -b.min.x) : (dir.z > 0 ? -b.min.z : b.max.z);
                            if (!kit.designDoorPose) Assert.LessOrEqual(inner, -4f, $"{kit.id} {name} {prefab.name}: alçak kapı tahtanın dışında");
                            else
                            {
                                // Ek5-G2b: kapı kaymaz; taşma = iç sınırın ızgara kenarını (±4) geçtiği kadar, yalnız ölçülür
                                if (kit.id == "weu" && name == "kuzey" && prefab != kit.gateDoor) Assert.AreEqual(-4.23f, inner, 0.005f, $"{prefab.name}: ön yüz kenardan 0,23 dışarıda");
                                if (inner + 4f > 1e-3f) shifted[kit.id] = Mathf.Max(shifted.TryGetValue(kit.id, out var s0) ? s0 : 0f, inner + 4f);
                            }
                        }
                        finally { Object.DestroyImmediate(door); }
                    }
                }
            }
            // Ek5-G2b: tasarımın ölçüsündeki kapılardan ızgaraya taşanlar (kuzeyde kapının ön yüzü; tasarımda da taşar): eeu 0,42 (yuvarlak
            // kapağın kanadı), oc 1,21 (açık kanat), in 0,24 (döner kapının silindiri); ru 0,88 yalnız güney kenarında (kanat arkaya, kuzeyde
            // dışarı açılır; oyunda kapılar kuzeyde ve doğuda). B4k'de eeu 0,335, oc 0,4, ru 0,165, in 0,11 kayıyordu
            foreach (var (id, over) in new[] { ("eeu", 0.416f), ("oc", 1.214f), ("in", 0.24f), ("ru", 0.882f) })
                Assert.AreEqual(over, shifted.TryGetValue(id, out var now) ? now : 0f, 0.01f, id + " taşması");
            CollectionAssert.AreEquivalent(new[] { "eeu", "in", "oc", "ru" }, shifted.Keys,
                "taşan kitler: " + string.Join(", ", shifted.Select(kv => kv.Key + " " + kv.Value.ToString("F2"))));
        }
    }
}
