using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Desk.EditorTools;
using Corrigible.EditorTools;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Ek 4 · E2 (oda kabuğu, K1) yerleşim bekçisi, kaydedilmiş <c>DeskGame</c> (adım 1'den; sonraki adımlar kendi nesnelerini ekler):
    /// <list type="bullet">
    /// <item>sahne ↔ token: planlama panosu (<c>board.place</c>), K4 yakın düzlemi (<c>cameras.K4.nearM</c>), son şalter
    /// (<c>layout3d.lastSwitch.pos</c>), ayarlar dolabı (<c>layout3d.settingsCabinet.pos</c>), KLS çapası (<c>cameras.KLS</c>), tebeşir
    /// çetelesi (<c>layout3d.tally</c>), çocuk resmi (<c>layout3d.childDrawing</c>) ve kampanya yıpranması (<c>layout3d.campaignWear</c>),
    /// ±1 mm ve ±0,1°;</item>
    /// <item>K1'de görünmemesi gerekenler (<c>layout3d.k1.hidden</c>): pano kadrajın dışında (E2'nin kapattığı Shell kökleri ve fincan
    /// Ek 4 · E3 1a'da silindi);</item>
    /// <item>Ek 4 · E3 1a (Ek4-S33/S40): ölü CRTMonitor alt ağacı ve kapalı eski nesneler sahnede yok; İFŞA örneğinin eski şerit hücreleri
    /// ve lambası kaldırılmış-GameObject geçersiz kılmasıyla gitti, örnekte eksik başvuru yok, YZ ALARMI'nın aynı prefab'ı değişmedi;</item>
    /// <item>Ek 4 · E3 1c (Ek4-S38): sol duvar <c>layout3d.shell.leftWallX</c>'te; zemin, tavan ve ön duvar odanın z açıklığı boyunca duvarın
    /// dış yüzüne dek; KURTARILAN BÖLGELER çerçevesinin dış sol kenarı K1'de tasarımın u 35'inde (± 3 px);</item>
    /// <item>Ek 4 · E3 1d (Q2 ve teyidi; K17, K77): sayaç rafı haritanın arkasında (ön-alt kenar tuvalin arka kenarının ≥ 9 mm gerisinde,
    /// lamba rafıyla kesişmez, K1'de ve harita pozunda haritanın hiçbir noktasını örtmez); YZ ALARMI ve İFŞA E2 yerlerinden
    /// <c>layout3d.k1.wallBoxLiftM</c> kadar yukarıda ve K1'de raftan ≥ 4 px açık; 2B'nin K1 kutu hedefleri "tasarım − kaldırma", 4b/4c'nin
    /// plaka hedefleri yeni K1 izdüşümü (1 tuval birimi ≈ 0,87 px);</item>
    /// <item>K4 frustumunda yakın düzlemden panoya dek pano dışı renderer yok (kapalılar dahil); bakış sınırlarıyla genişlemiş frustumun
    /// kameraya yakın 0,30 m'sinde de (açık defter ≈ 0,3 m);</item>
    /// <item>sol duvardaki çetele ve çocuk resmi duvarın önünde, odaya dönük, K1 dışında, birbiriyle ve panoyla kesişmez;</item>
    /// <item>kampanya yıpranması masa nesneleriyle kesişmez (yönlü kutular, LODGroup'larda yalnız LOD0), ikinci kupa K1 dışında;</item>
    /// <item>son şalter ile dolap arası ≥ 2 cm, dolap sağ duvarın iç yüzünden ≥ 5 mm içeride, şalter CRT masasıyla kesişmez;</item>
    /// <item>adım 2A: oda malzemeleri (<c>materials.room.e2</c>), duvar şablonu (<c>layout3d.wallStencil</c>), doktrin afişi
    /// (<c>layout3d.doctrinePoster</c>), KURTARILAN BÖLGELER panosu (<c>layout3d.freedBoard</c>) ve pano lambası
    /// (<c>lights.freedBoardLamp</c>);</item>
    /// <item>adım 2B: YZ ALARMI (<c>layout3d.alarmBoard</c>: kök, eş ölçek, malzeme geçersiz kılmaları, dünya puntoları) ve İFŞA kutusu
    /// (<c>layout3d.exposureBoard</c>, <c>exposure.cellCap</c>/<c>cellLens</c>/<c>window</c>, <c>layout3d.exposureBeacon</c>): yan yana,
    /// derin kutu, altı hücre (mercek + kapak + siper + rakam), sayı penceresi, alt yuva, tepe lambası ve ışığı, kapanan eski parçalar;
    /// K1'de tasarımın px kutularında ±6 px.</item>
    /// <item>adım 3A: sayaç rafı (<c>layout3d.counterBank</c>), anahtar rayı ve yazıları (<c>layout3d.keyRail</c>, <c>stationKey</c>), teleks
    /// daktilosu ve kâğıt yolu (<c>layout3d.teleprinter</c>, <c>shiftClose.slip.typewriterLocal*</c>), EVRAK tepsisi ve dik levha
    /// (<c>layout3d.paperTray</c>), vardiya şalterinin malzemeleri (<c>layout3d.shiftSwitch</c>); K1'de kapaklar, yazılar ve levha ±6 px;
    /// K1'de EVRAK'ın görünen yeri tepsiye tıklanır (şalterin çarpıştırıcısı gövde ve kapak kutusu).</item>
    /// <item>adım 3B: masa lambası duvar rafında (<c>layout3d.deskLamp</c>: kök, yaw, düzgün ölçek, siyah emaye; raf, dirsek, priz ve kablo
    /// çarpıştırıcısız; ışık abajur ağzının önünde, hedefe bakar, tarifin poz 0 şiddeti sahneyle aynı); K1'de raf kenarları ±2–3 px, lamba
    /// tabanı ve abajur ağzı ±6 px; damga rafı ve kalem (<c>layout3d.deskSmall</c>), kalemin silgi ucu K1'de ±4 px.</item>
    /// <item>adım 4b/4c: sayaç plakaları (<c>space.counterPlate.k1</c>, <c>colors.counterPlate.lightFactor</c>): K1'de tasarımın px kutusu ±1,
    /// TR ve EN tabanları ±0,5, PostWorld katmanı, yumuşak gölge.</item>
    /// <item>adım 7 (K1 ışık ve renk): ışık renkleri tokendan (<c>lights.bulb.color</c>, <c>lights.deskLamp.color</c>,
    /// <c>lights.freedBoardLamp</c>), poz 0'ın şiddetleri sahnedekiyle aynı (BulbFlicker tabanı sahneden), pano lambası çerezi yeni yerde;
    /// masadaki fişin PostWorld kâğıdı (K45, <c>shiftClose.slip.postWorld</c>), EVRAK levhası PostWorld'de, rafın üst yüzü ve İFŞA gövdesi
    /// kendi oda malzemelerinde, afiş yazısının rengi.</item>
    /// <item>adım 8b (token tutarlılık turu): PROMPT §5.1'in K1 tablosundaki her nesnenin ve E2'nin taşıdığı duvar ve masa süslerinin kök
    /// pozu tek tabloda kendi tokenunda (<see cref="Scene_Section51_RootPosesMatchTokens"/>); tablo satırlarının tasarım kaydı
    /// <c>layout3d.k1.design</c>'da (belge). Masadaki CRT'nin satırları <c>colors.crt.deskPhosphorDim</c>, baskın geçişinin sönük öğeleri
    /// <c>colors.crt.phosphorDim</c> (tasarım K5b).</item>
    /// <item>Ek 4 · E3 2 (Ek4-S44, cevap (c) ve Q4): ölçer cihazı × 0,6 CRT'nin ayağı, CRT ayağın üstünde ve CRT masasının üst yüzünde,
    /// telsiz arka yükseltide; tıklama kutuları (K1'den ekrana giden ışın CRT'ye, telsiz kutusu yalnız telsizi sarar), ekran yerelindeki
    /// pozlar (K5a, CrtDive), ekran camı (<c>colors.crt.screenBase</c>); K1'de gövdenin sol kenarı tasarımda.</item>
    /// <item>Ek 4 · E3 düzen (geliştiricinin 3 Aralık 2026 talimatı): harita anahtar rayına yaklaştı (<c>layout3d.mapMount</c>; ön kenarı
    /// rayın arka kenarının <c>railClearM</c> gerisinde), sayaç rafı aynı Δz ile (harita payı aynı), duvar kutuları kaldırmasız
    /// (<c>wallBoxLiftM</c> 0), harita pozu yeni yere ortalı; CRT E2 yerinde (CrtSpot, ölçek 1) ayağın üstünde, telsiz ve ikinci kupa CRT
    /// masasının üst yüzünde, masanın telsiz yükseltisi yok; silgi ve talaş kâğıdın üstünde.</item>
    /// <item>Ek 4 · E3 crtmesh: yükselti Rev3 OBJ'sinden değil, CRT masasının oda mesh'inden (<c>e3_crt_masasi_govde</c>,
    /// <c>layout3d.crt.bodyMesh</c>) silinir; Rev3 mesh'i manifestteki hâlinde (<see cref="Scene_E3Duzen_CrtTableWithoutShelf"/>).</item>
    /// </list>
    /// Kullanıcının açık sahnesi varsa atlanır; sahne kaydedilmeden kapanır.
    /// </summary>
    public sealed class Rev6Ek4RoomLayoutTests
    {
        const string Path = "Assets/Corrigible/Desk/Scenes/DeskGame.unity";
        const string RoomName = "SiginakRoom";
        const float PosTol = 0.001f, DegTol = 0.1f;

        /// <summary>Kampanya yıpranmasının çarpışmaması gereken masa ve oda nesneleri (SiginakRoom yereli).</summary>
        static readonly string[] DeskThings =
        {
            "Desk/Teleprinter", "Desk/Paper tray", "Desk/Shift switch", "Desk/Counter bank", "Desk/Desk lamp", "Desk/Stamp rack", "Desk/Key rail",
            "Desk/MapMount", "Desk/Pencil", "Desk/Shavings", "Desk/Eraser", "Desk/DeskModel", "CRT desk/CRT", "CRT desk/CrtTable",
            "CRT desk/Radio", "CRT desk/Radio log", "CRT desk/Microphone", "Shell/Last switch", "Settings cabinet", "Planning board",
            "Shell/Lamp shelf", "Shell/Lamp socket", "Shell/Lamp cable",
        };

        /// <summary>Token anahtarı (layout3d.campaignWear.*) → nesne yolu.</summary>
        static readonly (string key, string path)[] Wear =
        {
            ("secondMug", "Campaign wear/Second mug"), ("coffeeRing", "Campaign wear/Coffee ring"),
            ("paperPile", "Campaign wear/Paper pile"), ("telexRoll", "Campaign wear/Telex roll"),
        };

        Scene scene, previous;
        bool userScene, opened;
        JObject tokens;

        [OneTimeSetUp]
        public void Prepare()
        {
            var existing = SceneManager.GetSceneByPath(Path);
            userScene = existing.IsValid() && existing.isLoaded;
            previous = SceneManager.GetActiveScene();
            tokens = JObject.Parse(File.ReadAllText(SiginakThemeSetup.TokensPath));
        }

        [OneTimeTearDown]
        public void CloseWithoutSaving()
        {
            if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }

        void RequireScene()
        {
            if (userScene) Assert.Ignore("Sahne doğrulaması boş sahne açıkken çalıştırılmalı; kullanıcının açık sahnesine dokunulmadı.");
            if (opened) return;
            scene = EditorSceneManager.OpenScene(Path, OpenSceneMode.Additive);
            opened = true;
        }

        // ================================================================== token ve sahne

        JToken At(string path) => path.Split('.').Aggregate((JToken)tokens, (n, k) => n?[k]);

        Vector3 V3(string path)
        {
            var a = At(path) as JArray;
            Assert.IsNotNull(a, "token " + path);
            return new Vector3((float)a[0], (float)a[1], (float)a[2]);
        }

        Transform Room() => scene.GetRootGameObjects().Single(g => g.name == RoomName).transform;

        Transform T(string path)
        {
            var t = Room().Find(path);
            Assert.IsNotNull(t, RoomName + "/" + path);
            return t;
        }

        SiginakCameraRig Rig() => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SiginakCameraRig>(true)).Single();

        SiginakCameraRig.PoseSlot Slot(SiginakPose pose)
        {
            Assert.IsTrue(Rig().TryGetPose(pose, out var s), "poz " + pose);
            return s;
        }

        static float Near(SiginakCameraRig.PoseSlot s) => s.nearClip > 0 ? s.nearClip : 0.03f;

        static void AssertPos(Vector3 want, Transform t, string what) =>
            Assert.Less(Vector3.Distance(want, t.position), PosTol, what + ": " + t.position.ToString("F4") + " ≠ " + want.ToString("F4"));

        static void AssertYaw(float want, Transform t, string what) =>
            Assert.AreEqual(0f, Mathf.DeltaAngle(t.eulerAngles.y, want), DegTol, what + " yaw " + t.eulerAngles.y.ToString("0.00"));

        // ================================================================== geometri

        static readonly Vector3[] Signs = Enumerable.Range(0, 8)
            .Select(i => new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)).ToArray();

        static IEnumerable<Vector3> Corners(Bounds b) => Signs.Select(s => b.center + Vector3.Scale(b.extents, s));

        /// <summary>İki kutunun yönlü ayrılığı (m): üç eksendeki boşluğun en büyüğü; kesişiyorlarsa ≤ 0.</summary>
        static float Separation(Bounds a, Bounds b) => Mathf.Max(Mathf.Max(b.min.x - a.max.x, a.min.x - b.max.x),
            Mathf.Max(Mathf.Max(b.min.y - a.max.y, a.min.y - b.max.y), Mathf.Max(b.min.z - a.max.z, a.min.z - b.max.z)));

        static Bounds Aabb(IEnumerable<Vector3> pts)
        {
            bool first = true; var b = new Bounds();
            foreach (var p in pts) { if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p); }
            return b;
        }

        /// <summary>Alt ağacın renderer (yerel sınır) ve isteğe bağlı çarpıştırıcı parçaları, dünya köşeleriyle (kapalılar dahil).</summary>
        static List<(string name, Vector3[] corners)> Parts(Transform root, bool colliders)
        {
            var list = new List<(string, Vector3[])>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r.localBounds.size.sqrMagnitude < 1e-12f) continue;
                list.Add((r.name, Corners(r.localBounds).Select(c => r.transform.TransformPoint(c)).ToArray()));
            }
            if (colliders)
                foreach (var c in root.GetComponentsInChildren<Collider>(true))
                {
                    Bounds b;
                    switch (c)
                    {
                        case BoxCollider bc: b = new Bounds(bc.center, bc.size); break;
                        case MeshCollider mc when mc.sharedMesh != null: b = mc.sharedMesh.bounds; break;
                        case SphereCollider sc: b = new Bounds(sc.center, Vector3.one * 2 * sc.radius); break;
                        case CapsuleCollider cc: b = new Bounds(cc.center, Vector3.one * Mathf.Max(cc.height, 2 * cc.radius)); break;
                        default: continue;
                    }
                    list.Add(("çarpıştırıcı " + c.name, Corners(b).Select(p => c.transform.TransformPoint(p)).ToArray()));
                }
            return list;
        }

        /// <summary>
        /// K1'de (± <paramref name="pad"/> px) görünen ilk parça; yoksa null. Parçanın kameranın önündeki bir köşesi kadrajdaysa ya da
        /// sekiz köşesi önde ve kutusu kadrajı aşıyorsa görünür sayılır.
        /// </summary>
        static string VisibleInK1(Camera k1, Transform root, bool colliders, float pad = 8)
        {
            const float w = Rev6K1Camera.Width, h = Rev6K1Camera.Height;
            foreach (var part in Parts(root, colliders))
            {
                var ps = part.corners.Select(c => Rev6K1Camera.ToScreen(k1, c)).Where(p => p.z > 0.05f).ToList();
                if (ps.Count == 0) continue;
                var inside = ps.Where(p => p.x > -pad && p.x < w + pad && p.y > -pad && p.y < h + pad).ToList();
                if (inside.Count > 0) return part.name + " " + inside[0].ToString("F0");
                if (ps.Count == 8 && ps.Min(p => p.x) < w && ps.Max(p => p.x) > 0 && ps.Min(p => p.y) < h && ps.Max(p => p.y) > 0)
                    return part.name + " (kadrajı aşıyor)";
            }
            return null;
        }

        /// <summary>Renderer'ın yerel sınırının dünyadaki yönlü kutusu: merkez ve üç yarı kenar vektörü.</summary>
        struct Obb { public Vector3 c, a0, a1, a2; public string name; }

        /// <summary>Alt ağacın renderer kutuları; LODGroup'larda yalnız LOD0 (uzak LOD'ların kaba ağları yakın masada yanlış kesişme verir).</summary>
        static List<Obb> Obbs(Transform root)
        {
            var far = new HashSet<Renderer>();
            foreach (var g in root.GetComponentsInChildren<LODGroup>(true))
            {
                var lods = g.GetLODs();
                var lod0 = lods.Length > 0 ? new HashSet<Renderer>(lods[0].renderers.Where(x => x != null)) : new HashSet<Renderer>();
                for (int i = 1; i < lods.Length; i++) foreach (var x in lods[i].renderers) if (x != null && !lod0.Contains(x)) far.Add(x);
            }
            var list = new List<Obb>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || far.Contains(r) || r.localBounds.size.sqrMagnitude < 1e-12f) continue;
                var b = r.localBounds; var t = r.transform;
                list.Add(new Obb
                {
                    c = t.TransformPoint(b.center), name = r.name,
                    a0 = t.TransformVector(new Vector3(Mathf.Max(b.extents.x, 1e-5f), 0, 0)),
                    a1 = t.TransformVector(new Vector3(0, Mathf.Max(b.extents.y, 1e-5f), 0)),
                    a2 = t.TransformVector(new Vector3(0, 0, Mathf.Max(b.extents.z, 1e-5f))),
                });
            }
            return list;
        }

        /// <summary>İki yönlü kutu <paramref name="tol"/>'dan derin kesişiyor mu (ayırıcı eksen sınaması; dokunma sayılmaz).</summary>
        static bool Overlap(Obb p, Obb q, float tol)
        {
            var pa = new[] { p.a0, p.a1, p.a2 }; var qa = new[] { q.a0, q.a1, q.a2 };
            var axes = new List<Vector3>();
            axes.AddRange(pa.Select(a => a.normalized)); axes.AddRange(qa.Select(a => a.normalized));
            foreach (var a in pa) foreach (var b in qa) { var x = Vector3.Cross(a, b); if (x.sqrMagnitude > 1e-10f) axes.Add(x.normalized); }
            var d = q.c - p.c;
            foreach (var l in axes)
            {
                float rp = pa.Sum(a => Mathf.Abs(Vector3.Dot(a, l))), rq = qa.Sum(a => Mathf.Abs(Vector3.Dot(a, l)));
                if (Mathf.Abs(Vector3.Dot(d, l)) > rp + rq - tol) return false;
            }
            return true;
        }

        static string Clash(Transform a, Transform b, float tol = 0.002f)
        {
            var qb = Obbs(b);
            foreach (var p in Obbs(a)) foreach (var q in qb) if (Overlap(p, q, tol)) return p.name + " ↔ " + q.name;
            return null;
        }

        /// <summary>Frustum ↔ kutu: düzlem sınaması belirsizse kutu ikiye bölünür (2 cm'ye dek).</summary>
        static bool InFrustum(Plane[] planes, Bounds b, int depth = 0)
        {
            bool inside = true;
            foreach (var pl in planes)
            {
                int pos = 0;
                foreach (var c in Corners(b)) if (pl.GetDistanceToPoint(c) >= 0) pos++;
                if (pos == 0) return false;
                if (pos < 8) inside = false;
            }
            if (inside || depth > 14 || b.size.x < 0.02f && b.size.y < 0.02f && b.size.z < 0.02f) return true;
            var s = b.size; var h = b.extents;
            Vector3 off = s.x >= s.y && s.x >= s.z ? new Vector3(h.x / 2, 0, 0) : s.y >= s.z ? new Vector3(0, h.y / 2, 0) : new Vector3(0, 0, h.z / 2);
            var half = new Vector3(off.x != 0 ? h.x : s.x, off.y != 0 ? h.y : s.y, off.z != 0 ? h.z : s.z);
            return InFrustum(planes, new Bounds(b.center - off, half), depth + 1) || InFrustum(planes, new Bounds(b.center + off, half), depth + 1);
        }

        /// <summary>Kameradan (konum, dönüş) bakan 16:9 frustumda, <paramref name="skip"/> dışındaki renderer'lar (kapalılar dahil).</summary>
        List<string> Intruders(Vector3 pos, Quaternion rot, float fovV, float near, float far, Transform skip)
        {
            var proj = Matrix4x4.Perspective(fovV, 16f / 9f, near, far);
            var view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.TRS(pos, rot, Vector3.one).inverse;
            var planes = GeometryUtility.CalculateFrustumPlanes(proj * view);
            var found = new List<string>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is ParticleSystemRenderer || r.transform.IsChildOf(skip) || r.localBounds.size.sqrMagnitude < 1e-12f) continue;
                    var wb = Aabb(Corners(r.localBounds).Select(c => r.transform.TransformPoint(c)));
                    if (GeometryUtility.TestPlanesAABB(planes, wb) && InFrustum(planes, wb)) found.Add(r.name + " " + wb.min.ToString("F3") + "…" + wb.max.ToString("F3"));
                }
            return found;
        }

        float LeftWallX()
        {
            var xs = T("Shell").Cast<Transform>().Where(t => t.name.StartsWith("SM_Wall4x4")).Select(t => Aabb(Parts(t, false).SelectMany(p => p.corners)))
                .Where(b => b.max.x < 0 && b.size.z > 1 && b.size.x < 0.5f).Select(b => b.max.x).ToList();
            Assert.IsNotEmpty(xs, "sol duvar");
            return xs.Max();
        }

        float RightWallX(float zMin, float zMax)
        {
            var xs = T("Shell").Cast<Transform>().Where(t => t.name.StartsWith("SM_Wall")).Select(t => Aabb(Parts(t, false).SelectMany(p => p.corners)))
                .Where(b => b.min.x > 0 && b.size.x < 0.5f && b.max.z >= zMin && b.min.z <= zMax).Select(b => b.min.x).ToList();
            Assert.IsNotEmpty(xs, "sağ duvar");
            return xs.Min();
        }

        // ================================================================== testler

        /// <summary>Sahne ↔ token: adım 1'in taşıdığı ya da yerini yazdığı nesneler (±1 mm, ±0,1°).</summary>
        [Test]
        public void Scene_Step1_MatchesTokens()
        {
            RequireScene();
            var board = T("Planning board");
            AssertPos(V3("board.place.pos"), board, "Planning board");
            AssertYaw((float)At("board.place.yawDeg"), board, "Planning board");
            // 1a: panonun (ağlar ve çarpıştırıcılar) sol ucu sol duvarın iç yüzünden 5 mm (± 1) içeride
            float gap = Aabb(Parts(board, true).SelectMany(p => p.corners)).min.x - LeftWallX();
            Assert.AreEqual(0.005f, gap, 0.001f, "pano sol duvara yaslı: sol uç − x_w = " + (gap * 1000).ToString("0.0") + " mm");
            Assert.AreEqual((float)At("cameras.K4.nearM"), Slot(SiginakPose.Shelf).nearClip, 1e-4f, "K4 nearClip = cameras.K4.nearM");
            AssertPos(V3("layout3d.lastSwitch.pos"), T("Shell/Last switch"), "Shell/Last switch");
            AssertPos(V3("layout3d.settingsCabinet.pos"), T("Settings cabinet"), "Settings cabinet");
            var kls = T("Poses/KLS");
            AssertPos(V3("cameras.KLS.pos"), kls, "Poses/KLS");
            Assert.Less(Vector3.Angle(kls.forward, V3("cameras.KLS.target") - kls.position), DegTol, "KLS cameras.KLS.target'a bakar");
            Assert.AreSame(kls, Slot(SiginakPose.LastSwitch).anchor, "rig'in KLS yuvası Poses/KLS");
            var tally = T("Shell/Chalk tally");
            AssertPos(V3("layout3d.tally.pos"), tally, "Shell/Chalk tally");
            AssertYaw((float)At("layout3d.tally.yawDeg"), tally, "Shell/Chalk tally");
            var drawing = T("Hope marks/Child drawing");
            AssertPos(V3("layout3d.childDrawing.pos"), drawing, "Hope marks/Child drawing");
            Assert.Less(Quaternion.Angle(Quaternion.Euler(V3("layout3d.childDrawing.euler")), drawing.rotation), DegTol, "Child drawing euler");
            foreach (var (key, path) in Wear)
            {
                var t = T(path);
                AssertPos(V3("layout3d.campaignWear." + key + ".pos"), t, path);
                var yaw = At("layout3d.campaignWear." + key + ".yawDeg");
                if (yaw != null) AssertYaw((float)yaw, t, path);
            }
        }

        /// <summary>
        /// Yerleşim bekçisinin tablosu (8b): nesne yolu (SiginakRoom yereli), konum tokenu (dünya; Ek 4 · E3 12a: "local " önekli yol yerel
        /// konum, "x " önekli sayı tokenu yalnız dünya x'i), dönüş (yaw tokenu; "euler " önekli yol tam Euler; "local0": yerel dönüş yok; null:
        /// duvar nesnesi, dönüşsüz), ölçek (null: 1; yol: eş ölçek; "|xy" sonekli yol: yalnız x ve y, afişin kalınlığı
        /// ayrı) ve <c>layout3d.k1.design</c>'daki tasarım kaydının anahtarı (null: §5.1'de yok, E2/E3 taşıdı ya da ekledi).
        /// </summary>
        static readonly (string path, string pos, string rot, string scale, string design)[] Section51 =
        {
            ("Shell/Wall stencil", "layout3d.wallStencil.pos", null, null, "wallStencil"),
            ("Shell/Freed board", "layout3d.freedBoard.rootPos", null, null, "freedBoard"),
            ("Shell/Doctrine poster", "layout3d.doctrinePoster.pos", null, "layout3d.doctrinePoster.scale|xy", "doctrinePoster"),
            ("Shell/Alarm panel", "layout3d.alarmBoard.pos", null, "layout3d.alarmBoard.scale", "alarmPanel"),
            ("Shell/Exposure panel", "layout3d.exposureBoard.pos", null, null, "exposurePanel"),
            ("Shell/Exposure panel/ExposureBoard/Frame/Tepe lambası", "layout3d.exposureBeacon.pos", null, null, "exposureBeacon"),
            ("Shell/Last switch", "layout3d.lastSwitch.pos", null, null, "lastSwitch"),
            ("Settings cabinet", "layout3d.settingsCabinet.pos", null, null, "settingsCabinetAxisX"),
            ("Desk/Desk lamp", "layout3d.deskLamp.pos", "layout3d.deskLamp.yawDeg", "layout3d.deskLamp.scale", "deskLamp"),
            ("Desk/Counter bank", "layout3d.counterBank.pos", null, "layout3d.counterBank.scale", "counterBank"),
            ("Desk/Key rail", "layout3d.keyRail.pos", null, "layout3d.keyRail.scale", "keyRail"),
            ("Desk/Teleprinter", "layout3d.teleprinter.pos", "layout3d.teleprinter.yawDeg", null, "teleprinter"),
            ("Desk/Paper tray", "layout3d.paperTray.pos", "layout3d.paperTray.yawDeg", null, "paperTray"),
            ("Desk/Shift switch", "layout3d.shiftSwitch.pos", "layout3d.shiftSwitch.yawDeg", null, "shiftSwitch"),
            ("CRT desk/CRT", "layout3d.crt.pos", "layout3d.crt.yawDeg", null, "crt"),
            // Ek 4 · E3 2 (Ek4-S44): ölçer cihazı CRT'nin ayağı, dünya ölçeği 0,6 (CRT modelinin ölçeği Scene_Step2_CrtOnStand'da)
            ("CRT desk/CRT/Ayak", "layout3d.crt.device.pos", "layout3d.crt.device.yawDeg", "layout3d.crt.device.scale", null),
            ("Planning board", "board.place.pos", "board.place.yawDeg", null, "planningBoard"),
            ("Shell/Chalk tally", "layout3d.tally.pos", "layout3d.tally.yawDeg", null, null),
            ("Hope marks/Child drawing", "layout3d.childDrawing.pos", "euler layout3d.childDrawing.euler", null, null),
            ("Desk/Stamp rack", "layout3d.deskSmall.stampRack.pos", "layout3d.deskSmall.stampRack.yawDeg", null, null),
            ("Desk/Pencil", "layout3d.deskSmall.pencil.pos", "layout3d.deskSmall.pencil.yawDeg", null, null),
            // Ek 4 · E3 düzen: harita rayına yaklaştı (kökün kaydı artık var); silgi ve talaş kâğıdın üstünde
            ("Desk/MapMount", "layout3d.mapMount.pos", null, null, "mapMount"),
            ("Desk/Eraser", "layout3d.deskSmall.eraser.pos", "layout3d.deskSmall.eraser.yawDeg", null, null),
            ("Desk/Shavings", "layout3d.deskSmall.shavings.pos", "layout3d.deskSmall.shavings.yawDeg", null, null),
            ("Shell/Lamp socket", "layout3d.deskLamp.socket.center", null, null, null),
            // Ek 4 · E3 12a (plan §13 12a'nın bekçi satırları): telsiz (CRT masasının yerelinde, masanın üst yüzünde; Q4 ve düzen talimatı),
            // sol duvarın iki parçası (yalnız x: Ek4-S38), KABUL levhası (istasyonun yerelinde; 10a), belge çekmecesi (8c). Harita satırı
            // yukarıda (düzen adımı; harita geliştiricinin talimatıyla taşındı).
            ("CRT desk/Radio", "local layout3d.crt.radio.localPos", "local0", null, null),
            ("Shell/SM_Wall4x4 (4)", "x layout3d.shell.wallLocalX", "layout3d.shell.wallYawDeg", null, null),
            ("Shell/SM_Wall4x4 (5)", "x layout3d.shell.wallLocalX", "layout3d.shell.wallYawDeg", null, null),
            ("Admission station/KABUL levhası", "local admission.sign.local", "local0", null, null),
            // Ek 4 · E4 S74 (6c): çekmece kökü × 0,93 (admission.docDrawer.scale)
            ("Belge çekmecesi", "admission.docDrawer.rootPos", "admission.docDrawer.yawDeg", "admission.docDrawer.scale", null),
        };

        /// <summary>
        /// Ek 4 · E2 8b (K48) yerleşim bekçisi: PROMPT §5.1'in K1 tablosundaki her nesnenin ve E2'nin taşıdığı duvar ve masa süslerinin
        /// kök pozu kendi tokenunda (<see cref="Section51"/>): dünya konumu ±1 mm, dönüş ±0,1°, ölçek ±1e-4. Bekçi uygulanan değere bakar;
        /// tablonun tasarım ölçümü <c>layout3d.k1.design</c>'da belge kaydıdır (her satırın kaydı var; E3 adım 4'e dek kaydı olup satırı
        /// olmayan yalnız haritaydı; Ek 4 · E3 düzende harita taşındı, satırı <c>layout3d.mapMount.pos</c>, kilidi ayrıca <c>SiginakRoomTests</c>'te). Bütün sapmalar tek iletide yazılır. PlanningBoardSceneTests'in eski raf
        /// alanı kilidi ve Rev3KosStage6SceneTests'in "alarmın altında" kilidi 1. ve 2B adımlarında bu tokenlara çevrildi.
        /// </summary>
        [Test]
        public void Scene_Section51_RootPosesMatchTokens()
        {
            RequireScene();
            var bad = new List<string>();
            var design = (JObject)At("layout3d.k1.design");
            Assert.IsNotNull(design, "layout3d.k1.design (PROMPT §8.1 belge kaydı)");
            foreach (var (path, pos, rot, scale, key) in Section51)
            {
                var t = Room().Find(path);
                if (t == null) { bad.Add(path + ": sahnede yok"); continue; }
                // Ek 4 · E3 12a: "local <yol>" yerel konum (ebeveyniyle giden nesne), "x <yol>" yalnız dünya x'i (sayı tokenu)
                if (pos.StartsWith("x "))
                {
                    float wx = (float)At(pos.Substring(2));
                    if (Mathf.Abs(wx - t.position.x) >= PosTol) bad.Add(path + ": x " + t.position.x.ToString("F4") + " ≠ " + pos + " " + wx.ToString("F4"));
                }
                else
                {
                    bool local = pos.StartsWith("local ");
                    var want = V3(local ? pos.Substring(6) : pos);
                    var have = local ? t.localPosition : t.position;
                    float d = Vector3.Distance(want, have);
                    if (d >= PosTol) bad.Add(path + ": " + (local ? "yerel " : "") + "konum " + have.ToString("F4") + " ≠ " + pos + " " + want.ToString("F4") + " (" + (d * 1000).ToString("0.0") + " mm)");
                }
                // "local0": yerel dönüş yok (ebeveyninin yönünde)
                var q = rot == null || rot == "local0" ? Quaternion.identity
                    : rot.StartsWith("euler ") ? Quaternion.Euler(V3(rot.Substring(6)))
                    : Quaternion.Euler(0, (float)At(rot), 0);
                float a = Quaternion.Angle(q, rot == "local0" ? t.localRotation : t.rotation);
                if (a > DegTol) bad.Add(path + ": dönüş " + t.eulerAngles.ToString("F2") + " ≠ " + (rot ?? "dönüşsüz (duvar nesnesi)") + " " + q.eulerAngles.ToString("F2") + " (" + a.ToString("0.00") + "°)");
                bool xy = scale != null && scale.EndsWith("|xy");
                float s = scale == null ? 1 : (float)At(xy ? scale.Substring(0, scale.Length - 3) : scale);
                var ls = t.lossyScale;
                if (Mathf.Abs(ls.x - s) > 1e-4f || Mathf.Abs(ls.y - s) > 1e-4f || !xy && Mathf.Abs(ls.z - s) > 1e-4f)
                    bad.Add(path + ": ölçek " + ls.ToString("F4") + " ≠ " + (scale ?? "1") + " " + s.ToString("0.####"));
                if (key != null && design[key] == null) bad.Add(path + ": layout3d.k1.design." + key + " yok");
            }
            var covered = new HashSet<string>(Section51.Where(r => r.design != null).Select(r => r.design));
            var rest = design.Properties().Select(p => p.Name).Where(n => !n.StartsWith("_") && !covered.Contains(n)).ToList();
            CollectionAssert.IsEmpty(rest, "tasarım kaydında bekçinin satırı olmayan nesne yok (E3 düzen: harita taşındı, satırı layout3d.mapMount.pos)");
            Assert.IsEmpty(bad, "sahne ↔ token yerleşim farkları (" + bad.Count + "):\n" + string.Join("\n", bad));
        }

        /// <summary>
        /// <c>layout3d.k1.hidden</c>: " (kadraj dışı)" ile bitenlerin bütün parça ve çarpıştırıcı köşeleri K1'in dışında; ötekiler kapalı
        /// (etkin değil ya da bütün renderer'ları kapalı). Ek 4 · E3 1a: E2'nin kapattığı Shell/Pipe run, Shell/Junction box ve Desk/Mug
        /// silindi, listeden çıktı (yoklukları <see cref="Scene_E3_1a_DeadObjectsDeleted"/>'ta).
        /// </summary>
        [Test]
        public void K1Hidden_NotDrawnInK1()
        {
            RequireScene();
            var hidden = ((JArray)At("layout3d.k1.hidden")).Select(x => (string)x).ToList();
            CollectionAssert.Contains(hidden, "Planning board (kadraj dışı)", "adım 1'in listesi");
            CollectionAssert.IsEmpty(hidden.Intersect(new[] { "Shell/Pipe run", "Shell/Junction box", "Desk/Mug" }), "E3 1a: silinen nesneler listede değil");
            var k1 = Rev6K1Camera.Make(Rig());
            Assert.IsNotNull(k1, "K1 yuvası");
            try
            {
                const string OffFrame = " (kadraj dışı)";
                foreach (var entry in hidden)
                {
                    if (entry.EndsWith(OffFrame))
                    {
                        var t = T(entry.Substring(0, entry.Length - OffFrame.Length));
                        var seen = VisibleInK1(k1, t, true);
                        Assert.IsNull(seen, entry + ": K1'de görünüyor: " + seen);
                        continue;
                    }
                    var go = T(entry).gameObject;
                    if (!go.activeSelf) continue;
                    var on = go.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).Select(r => r.name).ToList();
                    Assert.IsEmpty(on, entry + ": etkin ve renderer'ı açık");
                }
            }
            finally { Rev6K1Camera.Release(k1); }
        }

        /// <summary>
        /// K4 (Shelf): yakın düzlemden panonun kameradan en uzak noktasına dek frustumda pano dışı renderer yok (kapalılar dahil; K4'te
        /// tekerlek görüş açısını 1'in üstüne çıkarmaz). Sağ tık bakışının sınırlarıyla (yaw ±, pitch ±) döndürülmüş frustumların kameraya
        /// yakın 0,30 m'si de boş: yakın düzlem 0,05'e indi, kameranın dibindeki bir nesne artık kesilmez.
        /// </summary>
        [Test]
        public void K4Frustum_NothingButTheBoard()
        {
            RequireScene();
            var k4 = Slot(SiginakPose.Shelf);
            var board = T("Planning board");
            var cam = k4.anchor;
            Assert.IsTrue(cam.IsChildOf(board), "Cam_K4 panonun çocuğu");
            float far = Parts(board, true).SelectMany(p => p.corners).Max(c => Vector3.Dot(c - cam.position, cam.forward));
            var list = Intruders(cam.position, cam.rotation, k4.fieldOfView, Near(k4), far, board);
            Assert.IsEmpty(list, "K4 frustumunda (yakın " + Near(k4) + ", uzak " + far.ToString("0.000") + ") pano dışı renderer:\n" + string.Join("\n", list));
            var rig = new UnityEditor.SerializedObject(Rig());
            var yawLimit = rig.FindProperty("yawLimit").vector2Value;
            var pitchLimit = rig.FindProperty("pitchLimit").vector2Value;
            foreach (float yaw in new[] { yawLimit.x, 0, yawLimit.y })
                foreach (float pitch in new[] { pitchLimit.x, 0, pitchLimit.y })
                {
                    var rot = Quaternion.AngleAxis(yaw, Vector3.up) * cam.rotation * Quaternion.Euler(pitch, 0, 0);
                    var near = Intruders(cam.position, rot, k4.fieldOfView, Near(k4), 0.30f, board);
                    Assert.IsEmpty(near, "K4 bakış (yaw " + yaw + ", pitch " + pitch + "): kameraya 0,30 m'den yakın pano dışı renderer:\n" + string.Join("\n", near));
                }
        }

        /// <summary>
        /// Sol duvardaki tebeşir çetelesi ve çocuk resmi: duvarın iç yüzünün 2–10 mm önünde, yüzleri odaya (+x) dönük, K1'de görünmez,
        /// birbiriyle ve panoyla kesişmez; bağları (SiginakDesk.tally, HopeMarks) <c>SiginakDeskTests</c>'te.
        /// </summary>
        [Test]
        public void WallDecor_OnLeftWall_OutOfK1()
        {
            RequireScene();
            float xw = LeftWallX();
            var tally = T("Shell/Chalk tally");
            var drawing = T("Hope marks/Child drawing");
            var k1 = Rev6K1Camera.Make(Rig());
            try
            {
                foreach (var t in new[] { tally, drawing })
                {
                    var b = Aabb(Parts(t, false).SelectMany(p => p.corners));
                    Assert.That(b.min.x - xw, Is.InRange(0.002f, 0.010f), t.name + ": duvarın önünde (x_w " + xw.ToString("0.000") + ", sınır " + b.min.x.ToString("0.000") + ")");
                    Assert.Less(b.max.x - xw, 0.03f, t.name + ": duvara yaslı");
                    var mf = t.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.sharedMesh != null && f.sharedMesh.normals.Length > 0);
                    Assert.IsNotNull(mf, t.name + " ağı");
                    var n = mf.transform.TransformDirection(mf.sharedMesh.normals[0]).normalized;
                    Assert.Greater(n.x, 0.99f, t.name + ": yüz odaya (+x) dönük: " + n.ToString("F3"));
                    var seen = VisibleInK1(k1, t, false);
                    Assert.IsNull(seen, t.name + ": K1'de görünüyor: " + seen);
                }
            }
            finally { Rev6K1Camera.Release(k1); }
            Assert.IsNull(Clash(tally, drawing), "çetele ↔ çocuk resmi");
            Assert.IsNull(Clash(tally, T("Planning board")), "çetele ↔ pano");
            Assert.IsNull(Clash(drawing, T("Planning board")), "çocuk resmi ↔ pano");
        }

        /// <summary>Kampanya yıpranması (V.016'dan) masa nesneleriyle ve birbiriyle kesişmez (2 mm'den derin); ikinci kupa K1'de görünmez.</summary>
        [Test]
        public void CampaignWear_NoClash_SecondMugOutOfK1()
        {
            RequireScene();
            var problems = new List<string>();
            foreach (var (_, path) in Wear)
            {
                var t = T(path);
                foreach (var other in DeskThings.Concat(Wear.Select(w => w.path).Where(p => p != path)))
                {
                    // Ek 4 · E3 düzen: ikinci kupa CRT masasının üst yüzünde; masanın tek renderer'ının kutusu (y 0–0,765) masaya oturan her
                    // şeyi sarar, kupa aşağıda masanın üst yüzüyle sınanır
                    if (path == "Campaign wear/Second mug" && other == "CRT desk/CrtTable") continue;
                    var c = Clash(t, T(other));
                    if (c != null) problems.Add(path + " ↔ " + other + ": " + c);
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
            // İkinci kupa masada (yükselti silindi): tabanı 0,76 ± 2 mm; tabanının ortasının ve masa yerelindeki dört köşesinin altı CRT
            // masasının üst yüzü (linolyum 0,76 ya da arka kenardaki çelik tabla 0,758)
            var mug = T("Campaign wear/Second mug"); var crtDesk = T("CRT desk");
            var table = T("CRT desk/CrtTable/Body").GetComponent<MeshFilter>();
            var mv = mug.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).SelectMany(WorldVerts).ToList();
            float mugBase = mv.Min(p => p.y);
            Assert.AreEqual(0.76f, mugBase, 0.002f, "ikinci kupanın tabanı CRT masasının üst yüzünde (E3 düzen)");
            var ml = Aabb(mv.Select(crtDesk.InverseTransformPoint));
            foreach (var q in new[] { ml.center, new Vector3(ml.min.x, 0, ml.min.z), new Vector3(ml.min.x, 0, ml.max.z), new Vector3(ml.max.x, 0, ml.min.z), new Vector3(ml.max.x, 0, ml.max.z) })
            {
                var w = crtDesk.TransformPoint(new Vector3(q.x, 0, q.z)); w.y = mugBase;
                float top = TableTopAt(table, w);
                Assert.IsFalse(float.IsNaN(top), "kupanın altı " + w.ToString("F3") + " masanın dışında");
                Assert.AreEqual(0.76f, top, 0.0025f, "kupanın altı " + w.ToString("F3") + " CRT masasının üst yüzü (yükselti yok)");
            }
            var k1 = Rev6K1Camera.Make(Rig());
            try
            {
                var seen = VisibleInK1(k1, T("Campaign wear/Second mug"), false);
                Assert.IsNull(seen, "ikinci kupa K1'de görünüyor: " + seen);
            }
            finally { Rev6K1Camera.Release(k1); }
        }

        /// <summary>
        /// Son şalter ile ayarlar dolabı (E4'e dek geçici yer): şalter dolabın solunda, aralık ≥ 2 cm; dolap sağ duvarın iç yüzünden ≥ 5 mm
        /// içeride; şalter CRT masasıyla kesişmez.
        /// </summary>
        [Test]
        public void LastSwitchAndCabinet_FitBetweenWallAndCrt()
        {
            RequireScene();
            var sw = T("Shell/Last switch");
            var cab = T("Settings cabinet");
            Bounds Visible(Transform t) => Aabb(t.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled && !(r is ParticleSystemRenderer) && r.localBounds.size.sqrMagnitude > 1e-12f)
                .SelectMany(r => Corners(r.localBounds).Select(c => r.transform.TransformPoint(c))));
            var swB = Visible(sw); var cabB = Visible(cab);
            Assert.GreaterOrEqual(cabB.min.x - swB.max.x, 0.02f, "şalter ↔ dolap aralığı (şalter " + swB.max.x.ToString("0.000") + ", dolap " + cabB.min.x.ToString("0.000") + ")");
            float wall = RightWallX(cabB.min.z, cabB.max.z);
            Assert.GreaterOrEqual(wall - cabB.max.x, 0.005f, "dolap sağ duvarın iç yüzünden ≥ 5 mm içeride (duvar " + wall.ToString("0.0000") + ", dolap " + cabB.max.x.ToString("0.0000") + ")");
            Assert.IsNull(Clash(sw, T("CRT desk")), "şalter ↔ CRT masası");
        }

        // ================================================================== Ek 4 · E4 adım 2 (K9 dolabı I)

        static readonly string[] K9PanelLabels = { "GENEL", "MÜZİK", "ORTAM", "EFEKT", "SES", "MENÜYE DÖN", "DİL · LANGUAGE", "KAPALI", "AÇIK", "TÜRKÇE", "ENGLISH" };

        /// <summary>
        /// Ek 4 · E4 2d: K9 okunurluğu (E1 <c>Rev6Ek4MenuTests.Cabinet_M1Labels_ReadAtLeast16Px</c> eşi). Rig'in Cabinet yuvasından (dikey FOV,
        /// 1920×1080) dolabın etiketlerinin ekrandaki puntosu (em, punto taramasının ölçüsü) ≥ <c>k9.cabinet.labelMinPx</c> (16); AYAR KARTI
        /// ve satırları kapak açıkken (<c>leafOpenDeg</c>). KİLİTLİ bandı S94 istisnası (yalnız düğme devre dışıyken; nedeni üzerine gelme
        /// satırında). Sürgü ölçeğinin 0/5/10'u GLB dokusunda basılı (TMP değil).
        /// </summary>
        [Test]
        public void Scene_E4_K9_Labels_ReadAtLeast16Px()
        {
            RequireScene();
            float min = (float)At("k9.cabinet.labelMinPx");
            Assert.AreEqual(16f, min);
            var cab = T("Settings cabinet").GetComponent<SettingsCabinet>();
            var slot = Slot(SiginakPose.Cabinet);
            var so = new UnityEditor.SerializedObject(cab);
            var interior = ((GameObject)so.FindProperty("interior").objectReferenceValue).transform;
            var hinge = (Transform)so.FindProperty("leafHinge").objectReferenceValue;
            var go = new GameObject("K9 ölçü") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.targetTexture = new RenderTexture(1920, 1080, 0) { hideFlags = HideFlags.HideAndDontSave };
            cam.fieldOfView = slot.fieldOfView;
            cam.nearClipPlane = Near(slot);
            go.transform.SetPositionAndRotation(slot.anchor.position, slot.anchor.rotation);
            var keep = hinge.localRotation;
            try
            {
                foreach (var n in K9PanelLabels)
                {
                    var t = interior.Find("Etiketler/TXT_" + n);
                    Assert.IsNotNull(t, "Interior/Etiketler/TXT_" + n);
                    var (px, _) = SiginakTextScan.MeasureWorld(t.GetComponent<TMPro.TMP_Text>(), new[] { ("K9", cam) }, true, false);
                    Assert.GreaterOrEqual(px, min - 0.01f, n + " K9'da (px)");
                }
                hinge.localRotation = Quaternion.Euler(0, so.FindProperty("leafOpenDeg").floatValue, 0);
                foreach (var n in new[] { "TXT_AYAR KARTI", "TXT_Satır1", "TXT_Satır2", "TXT_Satır3", "TXT_Satır4", "TXT_Satır5" })
                {
                    var t = hinge.Find(n);
                    Assert.IsNotNull(t, "Pivot_kapak/" + n);
                    var (px, _) = SiginakTextScan.MeasureWorld(t.GetComponent<TMPro.TMP_Text>(), new[] { ("K9", cam) }, true, false);
                    Assert.GreaterOrEqual(px, min, n + " kapak açıkken K9'da (px)");
                }
            }
            finally
            {
                hinge.localRotation = keep;
                var rt = cam.targetTexture; cam.targetTexture = null;
                if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// Ek 4 · E4 2d: SES levhası 104 mm kalır, DİL levhası yeşil gösterge lambasına (düğüm 103, Ø46) 0,5 mm kalana dek genişler (≤ 146 mm);
        /// iki levha da lambanın çerçevesiyle çakışmaz. KAPALI/AÇIK ve TÜRKÇE/ENGLISH yazıları kendi levhalarının içinde (0,5 mm pay).
        /// </summary>
        [Test]
        public void Scene_E4_K9_Plates_ClearOfIndicatorLamp()
        {
            RequireScene();
            var cab = T("Settings cabinet");
            var body = cab.Find("Rev6_K9_kok/GLB_kok");
            Assert.IsNotNull(body, "Rev6_K9_kok/GLB_kok");
            Bounds Node(int i) => Aabb(MeshCorners(body.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name == "Node-" + i)));
            Bounds ses = Node(98), dil = Node(105), bezel = Node(103);
            Assert.AreEqual(0.104f, ses.size.x, 0.0005f, "SES levhası 104 mm (2d)");
            Assert.Greater(dil.size.x, 0.13f, "DİL levhası genişledi (E1'in geniş dokusu)");
            Assert.LessOrEqual(dil.size.x, 0.1465f, "DİL levhası ≤ 146 mm");
            Assert.GreaterOrEqual(bezel.min.x - ses.max.x, 0.0005f - 1e-5f, "SES levhası ↔ lamba çerçevesi (" + ((bezel.min.x - ses.max.x) * 1000).ToString("0.0") + " mm)");
            Assert.GreaterOrEqual(dil.min.x - bezel.max.x, 0.0005f - 1e-5f, "DİL levhası ↔ lamba çerçevesi (" + ((dil.min.x - bezel.max.x) * 1000).ToString("0.0") + " mm)");
            // iç kısım düzenleyicide kapalı (dolap açılınca görünür); kapalı TMP'nin textBounds'u boş döner, ölçüm için geçici açılır
            var interior = (GameObject)new UnityEditor.SerializedObject(cab.GetComponent<SettingsCabinet>()).FindProperty("interior").objectReferenceValue;
            bool wasActive = interior.activeSelf;
            try
            {
                interior.SetActive(true);
                var labels = interior.GetComponentsInChildren<TMPro.TMP_Text>(true);
                foreach (var (n, plate) in new[] { ("KAPALI", ses), ("AÇIK", ses), ("TÜRKÇE", dil), ("ENGLISH", dil) })
                {
                    var t = labels.Single(l => l.name == "TXT_" + n);
                    t.ForceMeshUpdate(true, true);
                    var tb = t.textBounds;
                    float x0 = t.transform.TransformPoint(tb.min).x, x1 = t.transform.TransformPoint(tb.max).x;
                    Assert.GreaterOrEqual(Mathf.Min(x0, x1), plate.min.x + 0.0005f, n + " levhanın solundan taşar (" + (Mathf.Min(x0, x1) * 1000).ToString("0.0") + " mm)");
                    Assert.LessOrEqual(Mathf.Max(x0, x1), plate.max.x - 0.0005f, n + " levhanın sağından taşar (" + (Mathf.Max(x0, x1) * 1000).ToString("0.0") + " mm)");
                }
            }
            finally
            {
                interior.SetActive(wasActive);
            }
        }

        /// <summary>
        /// Ek 4 · E4 2d (doğrulayıcı düzeltmesi): kapak dış levhası EN'de genişlemez, LocVariant girdisi yok. Tasarımın kapak etiketi iki dilde aynı
        /// boyda (rk9 <c>label(…, 0.17, 0.032)</c>); PROMPT §2.8 yüzeyi yalnız EN yazı sığmazsa genişletir. "AYARLAR / ses · dil · menü" ve çeviri
        /// tablosundaki EN'i ("SETTINGS / sound · language · menu") kendi puntosunda (0,130) levhanın yazı yüzünün (düğüm 22, 168 mm) içinde, iki
        /// yanda ≥ 4 mm pay. Glif sınırı <c>GetTextInfo</c> ile, TMP'nin kayıtlı metni değişmeden ölçülür.
        /// </summary>
        [Test]
        public void Scene_E4_K9_CoverPlate_EnglishFitsWithoutWidening()
        {
            RequireScene();
            var cab = T("Settings cabinet").GetComponent<SettingsCabinet>();
            var hinge = (Transform)new UnityEditor.SerializedObject(cab).FindProperty("leafHinge").objectReferenceValue;
            var face = Aabb(MeshCorners(hinge.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name == "Node-22")));
            Assert.AreEqual(0.168f, face.size.x, 0.0005f, "kapak levhasının yazı yüzü 168 mm (düğüm 22)");
            var english = Corrigible.Core.Loc.ParseTable(File.ReadAllText("Assets/Corrigible/Resources/Localization/strings.txt"))[Corrigible.Core.Loc.English];
            const float pad = 0.004f;
            foreach (var name in new[] { "TXT_AYARLAR", "TXT_ses · dil · menü" })
            {
                var t = hinge.Find(name)?.GetComponent<TMPro.TMP_Text>();
                Assert.IsNotNull(t, "Pivot_kapak/" + name);
                Assert.IsFalse(t.enableAutoSizing, name + ": punto sabit (EN'de küçülmez)");
                var loc = t.GetComponent<DeskLocText>();
                Assert.IsNotNull(loc, name + ": DeskLocText");
                Assert.IsTrue(english.TryGetValue(loc.Source, out var en), loc.Source + ": çeviri tablosunda EN yok");
                try
                {
                    foreach (var (lang, text) in new[] { ("TR", t.text), ("EN", en) })
                    {
                        var info = t.GetTextInfo(text);
                        float x0 = float.MaxValue, x1 = float.MinValue;
                        for (int i = 0; i < info.characterCount; i++)
                        {
                            var ci = info.characterInfo[i];
                            if (!ci.isVisible) continue;
                            foreach (var p in new[] { ci.bottomLeft, ci.topRight })
                            {
                                float x = t.transform.TransformPoint(p).x;
                                x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x);
                            }
                        }
                        Assert.Less(x0, x1, name + " " + lang + ": görünen glif yok");
                        string w = " (" + ((x1 - x0) * 1000).ToString("0.0") + " mm; yüz " + (face.min.x * 1000).ToString("0.0") + "…" + (face.max.x * 1000).ToString("0.0") + ")";
                        Assert.GreaterOrEqual(x0, face.min.x + pad, name + " " + lang + " levhanın solundan taşar" + w);
                        Assert.LessOrEqual(x1, face.max.x - pad, name + " " + lang + " levhanın sağından taşar" + w);
                    }
                }
                finally { t.ForceMeshUpdate(); }
            }
        }

        /// <summary>24 Aralık 2026'da ses bankasından düşen yer tutucular (hışırtı, bina uğultusu, bölge yatakları).</summary>
        static readonly string[] DroppedMenuAudio =
        {
            "BedArchive", "BedCrowd", "BedFactory", "BedHangar", "BedLogistics", "BedRefinery", "BedServer", "BedTransformer", "BedWater",
            "LoopRadioHiss", "LoopRaidAmbience",
        };

        /// <summary>
        /// Ek 4 · E4 (plan §0.2): Giris'in görünüşü değişmez. Giris'in yineli bağımlılık listesi adım 0'daki listeyle aynı
        /// (<c>raporlar/E4/0/giris_deps_once.txt</c>, 554 girdi): K9'un malzemeleri, prefab'ları ve dokuları Giris'e girmez; oda kopyaları
        /// (<c>e4k9_*</c>, <c>Oda/K9/*</c>) kullanılır. 24 Aralık 2026 (geliştiricinin isteği): baskının arka plan sesleri kalktı; ses bankası
        /// telsiz hışırtısını, bina uğultusunu ve dokuz bölge yatağını artık tutmadığı için bu 11 dosya Giris'in bağımlılığı değildir
        /// (<see cref="DroppedMenuAudio"/>; dosyalar diskte durur, görünüş değişmedi). Adım 0 listesi belge olarak aynen kalır, beklenen
        /// liste ondan düşülür: 543 girdi. Biri geri bağlanırsa "eklenen bağımlılık" olarak kırılır.
        /// </summary>
        [Test]
        public void Giris_Dependencies_Unchanged()
        {
            const string list = DocsPaths.Root + "/UI_Rev6/uygulama_ek4/raporlar/E4/0/giris_deps_once.txt";
            var dropped = DroppedMenuAudio.Select(n => "Assets/Corrigible/Audio/Placeholder/" + n + ".wav").ToList();
            var listed = File.ReadAllLines(list).Where(l => l.Length > 0).ToList();
            CollectionAssert.IsSubsetOf(dropped, listed, "düşen ses dosyaları adım 0 listesindeydi");
            // 25 Aralık 2026 (geliştiricinin isteği): ses bankası baskının dokuz telsiz kaydını tutar
            var voices = Enumerable.Range(1, 9).Select(i => "Assets/RadioSounds/sideband-am-voice_0" + i + ".wav").ToList();
            // Müzik parçası Inspector'dan seçilir (SoundBank.gameMusic); parça değişince görünüş değişmez, listeden çıkar
            var music = UnityEditor.AssetDatabase.GetAssetPath(UnityEditor.AssetDatabase.LoadAssetAtPath<Corrigible.Game.Audio.SoundBank>("Assets/Corrigible/Settings/SoundBank.asset").gameMusic);
            var before = listed.Except(dropped).Concat(voices).Where(l => !l.Contains("/Total Music Collection/")).ToList();
            var now = UnityEditor.AssetDatabase.GetDependencies("Assets/Corrigible/Desk/Scenes/Giris.unity", true).Where(l => l != music && !l.Contains("/Total Music Collection/")).ToList();
            var added = now.Except(before).OrderBy(s => s, System.StringComparer.Ordinal).ToList();
            var gone = before.Except(now).OrderBy(s => s, System.StringComparer.Ordinal).ToList();
            Assert.IsEmpty(added, "Giris'e eklenen bağımlılık:\n" + string.Join("\n", added));
            Assert.IsEmpty(gone, "Giris'ten düşen bağımlılık:\n" + string.Join("\n", gone));
            Assert.AreEqual(before.Count, now.Count, "girdi sayısı");
        }

        // ================================================================== Ek 4 · E4 adım 3 (K9 dolabı II)

        const string K9RendererPath = "Assets/Settings/PC_Renderer_Oda_K9.asset";
        const string RoomRendererAsset = "Assets/Settings/PC_Renderer_Oda.asset";
        const string MenuRendererAsset = "Assets/Settings/PC_Renderer_Menu.asset";
        const string RaidRendererAsset = "Assets/Settings/PC_Renderer_Baskin.asset";
        const string Ek4Dir = "Assets/Corrigible/Desk/Art/Rev6/Ek4";
        // Ek 4 · E4C C4 düzeltmesi (K9d, plan §12/7): gölgesiz kapsamlı dolgu k9InnerFill de yalnız poz 6'da açık
        // (k9.cabinet.lights.innerFill; ayrıntı Scene_E4C_K9d_InnerFill_OnlyGaugeFaces).
        static readonly string[] K9LightIds = { "k9Ceiling", "k9Fill", "k9InnerFill" };

        /// <summary>Kökün görünen (etkin nesne, açık renderer) renderer'ları; LODGroup'larda yalnız LOD0.</summary>
        static List<Renderer> VisibleRenderers(Transform root)
        {
            var far = new HashSet<Renderer>();
            foreach (var g in root.GetComponentsInChildren<LODGroup>(true))
            {
                var lods = g.GetLODs();
                var lod0 = lods.Length > 0 ? new HashSet<Renderer>(lods[0].renderers.Where(x => x != null)) : new HashSet<Renderer>();
                for (int i = 1; i < lods.Length; i++) foreach (var x in lods[i].renderers) if (x != null && !lod0.Contains(x)) far.Add(x);
            }
            return root.GetComponentsInChildren<Renderer>(false)
                .Where(r => r.enabled && !(r is ParticleSystemRenderer) && !far.Contains(r) && r.localBounds.size.sqrMagnitude > 1e-12f).ToList();
        }

        /// <summary>Noktanın renderer'ın yerel kutusuna dünyadaki uzaklığı (içindeyse 0).</summary>
        static float PointToBox(Vector3 p, Renderer r)
        {
            var b = r.localBounds; var t = r.transform;
            var l = t.InverseTransformPoint(p) - b.center; var e = b.extents;
            var d = new Vector3(Mathf.Max(0, Mathf.Abs(l.x) - e.x), Mathf.Max(0, Mathf.Abs(l.y) - e.y), Mathf.Max(0, Mathf.Abs(l.z) - e.z));
            return t.TransformVector(d).magnitude;
        }

        /// <summary>Renderer'ın yerel kutusunun dünyadaki yönlü kutusu.</summary>
        static Obb ObbOf(Renderer r)
        {
            var b = r.localBounds; var t = r.transform;
            return new Obb
            {
                c = t.TransformPoint(b.center), name = r.name,
                a0 = t.TransformVector(new Vector3(Mathf.Max(b.extents.x, 1e-5f), 0, 0)),
                a1 = t.TransformVector(new Vector3(0, Mathf.Max(b.extents.y, 1e-5f), 0)),
                a2 = t.TransformVector(new Vector3(0, 0, Mathf.Max(b.extents.z, 1e-5f))),
            };
        }

        /// <summary>İki yönlü kutunun ayırıcı eksenlerdeki en büyük boşluğu (m): gerçek uzaklığın alt sınırı; kesişiyorlarsa ≤ 0.</summary>
        static float Gap(Obb p, Obb q)
        {
            var pa = new[] { p.a0, p.a1, p.a2 }; var qa = new[] { q.a0, q.a1, q.a2 };
            var axes = new List<Vector3>();
            axes.AddRange(pa.Select(a => a.normalized)); axes.AddRange(qa.Select(a => a.normalized));
            foreach (var a in pa) foreach (var b in qa) { var x = Vector3.Cross(a, b); if (x.sqrMagnitude > 1e-10f) axes.Add(x.normalized); }
            var d = q.c - p.c;
            return axes.Max(l => Mathf.Abs(Vector3.Dot(d, l)) - pa.Sum(a => Mathf.Abs(Vector3.Dot(a, l))) - qa.Sum(a => Mathf.Abs(Vector3.Dot(a, l))));
        }

        static (float gap, string what) MinGap(IEnumerable<Renderer> a, IEnumerable<Renderer> b)
        {
            var qs = b.Select(ObbOf).ToList();
            float best = float.MaxValue; string what = "";
            foreach (var p in a.Select(ObbOf)) foreach (var q in qs) { float g = Gap(p, q); if (g < best) { best = g; what = p.name + " ↔ " + q.name; } }
            return (best, what);
        }

        /// <summary>Görünen renderer'ların mesh köşeleri (dünya; LOD0).</summary>
        static List<Vector3> MeshPoints(IEnumerable<Renderer> rs) =>
            rs.Select(r => r.GetComponent<MeshFilter>()).Where(f => f != null && f.sharedMesh != null)
                .SelectMany(f => f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v))).ToList();

        /// <summary>Noktaların renderer kutularına en küçük uzaklığı (m) ve en yakın çift.</summary>
        static (float d, string what) MinPointToBoxes(IList<Vector3> pts, IEnumerable<Renderer> boxes, float within = float.MaxValue)
        {
            float best = float.MaxValue; string what = "";
            foreach (var r in boxes)
            {
                var wb = Aabb(MeshCorners(r));
                wb.Expand(2 * Mathf.Min(within, 10f));
                foreach (var p in pts)
                {
                    if (within < float.MaxValue && !wb.Contains(p)) continue;
                    float d = PointToBox(p, r);
                    if (d < best) { best = d; what = r.name + " ↔ " + p.ToString("F3"); }
                }
            }
            return (best, what);
        }

        float BackWallZ(float xMin, float xMax)
        {
            var zs = T("Shell").Cast<Transform>().Where(t => t.name.StartsWith("SM_Wall")).Select(t => Aabb(Parts(t, false).SelectMany(p => p.corners)))
                .Where(b => b.min.z > 0 && b.size.z < 0.5f && b.size.x > 1 && b.max.x >= xMin && b.min.x <= xMax).Select(b => b.min.z).ToList();
            Assert.IsNotEmpty(zs, "arka duvar");
            return zs.Min();
        }

        /// <summary>Son şalter grubu: bugün Shell/Last switch (Ek 3 modeli ve tabelası 4a'da aynı kökte), ANA HAT 4d'de (adında "Main line" ya da
        /// "ANA HAT" olan Shell çocuğu; yoksa boş).</summary>
        List<Renderer> SwitchGroup(out List<Renderer> mainLine)
        {
            mainLine = T("Shell").Cast<Transform>().Where(t => t.name.Contains("Main line") || t.name.Contains("ANA HAT")).SelectMany(VisibleRenderers).ToList();
            return VisibleRenderers(T("Shell/Last switch")).Concat(mainLine).ToList();
        }

        /// <summary>
        /// Ek 4 · E4 3a bekçisi (§15.1 (d): dolap kökü x 1,666, şalter grubu x −0,245, kapak tasarımın −118°'si; niş yok): (1) gövde (GLB_kok'un
        /// görünen renderer'ları) ↔ <see cref="RightWallX"/> ≥ 10 mm; (2) kapak <c>leafOpenDeg</c>'de ↔ duvar ≥ 10 mm; (3) gövde ↔ şalter grubu
        /// (bugün Shell/Last switch; Ek 3 kutusu, arka levha ve tabela 4a'da aynı kökte) ≥ 20 mm (yönlü kutu boşluğu); (4) gövde ↔ ANA HAT ≥ 10 mm
        /// (4d'de gelir; yoksa atlanır); (5) köşe borusu ve çarkı (3f; zemin flanşının üstü) ↔ sağ ve arka duvar ≥ 10 mm (adım 3 düzeltmesi: eksen
        /// 1 mm içeride, ≈ 10,9 mm; zemin flanşı bu şartın dışında, yalnız duvara girmez ≥ 1 mm: SORU-3-K), ↔ gövde ve kapağın 0…<c>leafOpenDeg</c>
        /// süpürmesi ≥ 30 mm (borunun mesh köşeleri ↔ kutular, 1° adım);
        /// (6) şalter grubu ↔ CRT ve ölçer ayağı, CRT masası, masa lambası, lamba rafı, priz ve İFŞA panosu ≥ 20 mm (komşunun LOD0 mesh köşeleri ↔
        /// grubun kutuları; lambanın kutusu kolu ve abajuru sardığı için köşelerle); (7) <see cref="RightWallX"/> 2,1999 ± 1 mm (duvar aynı).
        /// </summary>
        [Test]
        public void K9Cabinet_ClearOfWallSwitchMainLine()
        {
            RequireScene();
            var cab = T("Settings cabinet");
            var so = new UnityEditor.SerializedObject(cab.GetComponent<SettingsCabinet>());
            var hinge = (Transform)so.FindProperty("leafHinge").objectReferenceValue;
            float open = so.FindProperty("leafOpenDeg").floatValue;
            Assert.AreEqual(-118f, open, 1e-4f, "leafOpenDeg tasarımın −118°'si (§15.1 d)");
            var body = VisibleRenderers(cab.Find("Rev6_K9_kok/GLB_kok"));
            Assert.Greater(body.Count, 50, "gövdenin görünen renderer'ları");
            var bodyB = Aabb(body.SelectMany(MeshCorners));
            float wall = RightWallX(1.4f, 2.3f);
            var log = new List<string>();
            // (7)
            Assert.AreEqual(2.1999f, wall, 0.001f, "(7) sağ duvarın iç yüzü aynı kalır");
            // (1)
            Assert.GreaterOrEqual(wall - bodyB.max.x, 0.010f, "(1) gövde ↔ sağ duvar (gövde " + bodyB.max.x.ToString("0.0000") + ")");
            log.Add("(1) " + ((wall - bodyB.max.x) * 1000).ToString("0.0") + " mm");
            // (2)
            var keep = hinge.localRotation;
            Bounds leafOpen;
            try
            {
                hinge.localRotation = Quaternion.Euler(0, open, 0);
                leafOpen = Aabb(VisibleRenderers(hinge).SelectMany(MeshCorners));
            }
            finally { hinge.localRotation = keep; }
            Assert.GreaterOrEqual(wall - leafOpen.max.x, 0.010f, "(2) açık kapak ↔ sağ duvar (kapak " + leafOpen.max.x.ToString("0.0000") + ")");
            log.Add("(2) " + ((wall - leafOpen.max.x) * 1000).ToString("0.0") + " mm");
            // (3), (4)
            var group = SwitchGroup(out var mainLine);
            Assert.IsNotEmpty(group, "şalter grubu");
            var g3 = MinGap(body, group.Except(mainLine));
            Assert.GreaterOrEqual(g3.gap, 0.020f, "(3) gövde ↔ şalter grubu: " + g3.what);
            log.Add("(3) " + (g3.gap * 1000).ToString("0.0") + " mm");
            if (mainLine.Count > 0)
            {
                var g4 = MinGap(body, mainLine);
                Assert.GreaterOrEqual(g4.gap, 0.010f, "(4) gövde ↔ ANA HAT: " + g4.what);
                log.Add("(4) " + (g4.gap * 1000).ToString("0.0") + " mm");
            }
            else log.Add("(4) ANA HAT yok (4d)");
            // (5)
            var pipe = T("Shell/Corner pipe").GetComponent<MeshRenderer>();
            float flangeTop = (float)At("layout3d.cornerPipe.flange.heightM") + 0.001f;
            var pipePts = MeshPoints(new[] { pipe });
            var above = pipePts.Where(p => p.y > flangeTop).ToList();
            float back = BackWallZ(2.0f, 2.2f);
            float toRight = wall - above.Max(p => p.x), toBack = back - above.Max(p => p.z);
            Assert.GreaterOrEqual(toRight, 0.010f, "(5) köşe borusu ↔ sağ duvar");
            Assert.GreaterOrEqual(toBack, 0.010f, "(5) köşe borusu ↔ arka duvar (" + back.ToString("0.0000") + ")");
            float flangeRight = wall - pipePts.Max(p => p.x), flangeBack = back - pipePts.Max(p => p.z);
            Assert.GreaterOrEqual(flangeRight, 0.001f, "(5) zemin flanşı sağ duvara girmez (SORU-3-K)");
            Assert.GreaterOrEqual(flangeBack, 0.001f, "(5) zemin flanşı arka duvara girmez (SORU-3-K)");
            log.Add("(5) duvarlar " + (toRight * 1000).ToString("0.0") + " / " + (toBack * 1000).ToString("0.0") + " mm, flanş " +
                    (flangeRight * 1000).ToString("0.0") + " / " + (flangeBack * 1000).ToString("0.0") + " mm");
            var nearCab = pipePts.Where(p => p.y > 1.0f && p.y < 1.95f).ToList();
            var toBody = MinPointToBoxes(nearCab, body, 0.1f);
            Assert.GreaterOrEqual(toBody.d, 0.030f, "(5) köşe borusu ↔ gövde: " + toBody.what);
            float sweep = float.MaxValue; string sweepAt = "";
            var leaf = VisibleRenderers(hinge);
            try
            {
                for (float a = 0; ; a = Mathf.Max(open, a - 1f))
                {
                    hinge.localRotation = Quaternion.Euler(0, a, 0);
                    var m = MinPointToBoxes(nearCab, leaf, 0.1f);
                    if (m.d < sweep) { sweep = m.d; sweepAt = a + "°: " + m.what; }
                    if (a <= open) break;
                }
            }
            finally { hinge.localRotation = keep; }
            Assert.GreaterOrEqual(sweep, 0.030f, "(5) köşe borusu ↔ kapak süpürmesi: " + sweepAt);
            log.Add("(5) gövde " + (toBody.d * 1000).ToString("0.0") + " mm, süpürme " + (sweep * 1000).ToString("0.0") + " mm");
            // (6) E4 4a: Ek 3 modelinin sağlam mührü (son_salter_muhur; kapağın sol alt köşesinden sarkan kurşun) masa lambasının abajuruna
            // 18,4 mm (planın 23,1 mm'si mührü saymamış, kapak kenarı Node-35). Mühür sarkan küçük bir süs; değmiyor. Geliştirici kararına dek
            // (adim_4.md SORU-4-C) mühre ayrı ve gevşek bekçi: ≥ 15 mm; grubun kalanı ≥ 20 mm kalır.
            var seal = group.Where(r => r.transform.GetComponentsInParent<Transform>(true).Any(t => t.name == "son_salter_muhur")).ToList();
            var rest = group.Except(seal).ToList();
            foreach (var n in new[] { "CRT desk/CRT", "CRT desk/CrtTable", "Desk/Desk lamp", "Shell/Lamp shelf", "Shell/Lamp socket", "Shell/Exposure panel" })
            {
                var pts = MeshPoints(VisibleRenderers(T(n)));
                var m = MinPointToBoxes(pts, rest);
                Assert.GreaterOrEqual(m.d, 0.020f, "(6) şalter grubu ↔ " + n + ": " + m.what);
                log.Add("(6) " + n + " " + (m.d * 1000).ToString("0.0") + " mm");
                if (seal.Count == 0) continue;
                var s = MinPointToBoxes(pts, seal);
                Assert.GreaterOrEqual(s.d, 0.015f, "(6) mühür ↔ " + n + ": " + s.what);
                if (s.d < 0.020f) log.Add("(6) mühür ↔ " + n + " " + (s.d * 1000).ToString("0.0") + " mm");
            }
            Debug.Log("[E4 3a bekçi] " + string.Join(" · ", log));
        }

        /// <summary>
        /// Ek 4 · E4 3g: kapak 0…<c>leafOpenDeg</c> (1° adım ve son açı; planın 5°'sinden sık) dönerken kapağın görünen renderer'larının kutuları
        /// (1 mm şişirilmiş) CRT'nin (ekran kutusu, ölçer ayağı, cam) ve telsizin LOD0 ağlarına (üçgen; dışbükey zarf değil) girmez
        /// (<c>Physics.ComputePenetration</c>, geçici önizleme sahnesinde). Unity'de ölçülen en dar yer ≈ −20…−23°'de kapak levhasının (düğüm 0)
        /// alt serbest köşesi ↔ CRT'nin sağ üst arka köşesi, 3–4 mm (planın ön hesabı 126 mm idi; adim_3.md SORU). Ek bilgi: kapağın −118°'deki
        /// sağ kenarı sağ duvardaki ziyaretçi çetelesinin düzlemini geçmez (R23).
        /// </summary>
        [Test]
        public void Cabinet_LeafSweep_ClearsCrtAndRadio()
        {
            RequireScene();
            var so = new UnityEditor.SerializedObject(T("Settings cabinet").GetComponent<SettingsCabinet>());
            var hinge = (Transform)so.FindProperty("leafHinge").objectReferenceValue;
            float open = so.FindProperty("leafOpenDeg").floatValue;
            var leaf = VisibleRenderers(hinge);
            var obstacles = VisibleRenderers(T("CRT desk/CRT")).Concat(VisibleRenderers(T("CRT desk/Radio")))
                .Select(r => r.GetComponent<MeshFilter>()).Where(f => f != null && f.sharedMesh != null).ToList();
            Assert.GreaterOrEqual(obstacles.Count, 3, "CRT, ayak ve telsiz ağları");
            const float pad = 0.001f;
            var hits = new List<string>();
            int checks = 0;
            var keep = hinge.localRotation;
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var cols = new List<(MeshCollider c, Bounds b)>();
                foreach (var f in obstacles)
                {
                    var go = new GameObject(f.name);
                    SceneManager.MoveGameObjectToScene(go, preview);
                    go.transform.SetPositionAndRotation(f.transform.position, f.transform.rotation);
                    go.transform.localScale = f.transform.lossyScale;
                    var mc = go.AddComponent<MeshCollider>();
                    mc.sharedMesh = f.sharedMesh;
                    cols.Add((mc, Aabb(MeshCorners(f.GetComponent<Renderer>()))));
                }
                var boxGo = new GameObject("kapak kutusu");
                SceneManager.MoveGameObjectToScene(boxGo, preview);
                var box = boxGo.AddComponent<BoxCollider>();
                for (float a = 0; ; a = Mathf.Max(open, a - 1f))
                {
                    hinge.localRotation = Quaternion.Euler(0, a, 0);
                    foreach (var r in leaf)
                    {
                        var wb = Aabb(MeshCorners(r));
                        wb.Expand(0.02f);
                        var t = r.transform; var lb = r.localBounds;
                        box.center = Vector3.zero;
                        var s = t.lossyScale;
                        box.size = new Vector3(Mathf.Abs(lb.size.x * s.x), Mathf.Abs(lb.size.y * s.y), Mathf.Abs(lb.size.z * s.z)) + Vector3.one * (2 * pad);
                        var center = t.TransformPoint(lb.center);
                        foreach (var (c, b) in cols)
                        {
                            if (!wb.Intersects(b)) continue;
                            checks++;
                            if (Physics.ComputePenetration(box, center, t.rotation, c, c.transform.position, c.transform.rotation, out _, out var depth))
                                hits.Add(a + "° " + r.name + " ↔ " + c.name + " " + (depth * 1000).ToString("0.0") + " mm");
                        }
                    }
                    if (a <= open) break;
                }
                // Ek bilgi (R23): −118°'de kapağın sağ kenarı ↔ ziyaretçi çetelesinin düzlemi (çıkartma duvara yapışık, kalınlıksız)
                hinge.localRotation = Quaternion.Euler(0, open, 0);
                float edge = Aabb(VisibleRenderers(hinge).SelectMany(MeshCorners)).max.x;
                float tally = T("Bunker door/Visitor tally").position.x;
                Assert.Less(edge, tally, "kapak −118°'de ziyaretçi çetelesinin düzlemini geçmez (" + ((tally - edge) * 1000).ToString("0.0") + " mm)");
                Debug.Log("[E4 3g] kapak ↔ çetele düzlemi " + ((tally - edge) * 1000).ToString("0.0") + " mm · sınanan çift " + checks);
            }
            finally
            {
                hinge.localRotation = keep;
                EditorSceneManager.ClosePreviewScene(preview);
            }
            Assert.Greater(checks, 0, "süpürme CRT'ye yaklaşır (sınama boş değil)");
            Assert.IsEmpty(hits, "kapak süpürmesi CRT'ye ya da telsize değiyor (1 mm pay):\n" + string.Join("\n", hits.Take(12)));
        }

        /// <summary>
        /// Ek 4 · E4 3b: K9 ışıkları (<c>k9.cabinet.lights</c>; PROMPT §5.9): <c>PoseLightRecipe</c>'in 13 pozunda <c>k9Ceiling</c> ve <c>k9Fill</c>
        /// birer kez; yalnız poz 6'da (Cabinet) açık, gölgeli ve tokenın URP şiddetinde; poz 6'da öbür bütün kimlikler (<see cref="K9LightIds"/> dışında:
        /// E4C C4'ün gölgesiz <c>k9InnerFill</c>'i de poz 6'da açık, kendi testinde) açıkça kapalı, 2 gölgeli.
        /// <c>PoseLighting</c> ikisini bağlar. Işıklar SiginakRoom'un çocukları, kayıtlı hâli kapalı: spot, renk, konum, hedef (± 0,1°), dış açı,
        /// iç açı = dış − <c>innerGapDeg</c>, menzil, çerez, Soft gölge, Custom kademe ve çözünürlük, sapma ve yakın düzlem ışıktan; Custom Shadow
        /// Layers = katman <c>shadowLayer</c> (3) — gölgeyi yalnız katman 3'teki renderer'lar atar (tavan ve sağ duvar ışığı kesmez). Katman 3
        /// yalnız dolabın (Settings cabinet alt ağacı: gövde, kapak, iç düzen, duvar borusu) ve Shell/Last switch'in renderer'larında; köşe borusu
        /// katman 3'te değil.
        /// </summary>
        [Test]
        public void K9_LightRecipe_OnlyInPose6()
        {
            RequireScene();
            const string L = "k9.cabinet.lights.";
            var recipe = UnityEditor.AssetDatabase.LoadAssetAtPath<PoseLightRecipe>("Assets/Corrigible/Desk/Data/Rev3/PoseLightRecipe.asset");
            Assert.AreEqual(13, recipe.Entries.Count(), "13 poz");
            var allIds = recipe.Entries.SelectMany(e => e.lights).Select(l => l.id).Distinct().ToList();
            foreach (var e in recipe.Entries)
            {
                bool k9 = e.pose == SiginakPose.Cabinet;
                foreach (var (id, key) in new[] { ("k9Ceiling", "key"), ("k9Fill", "fill") })
                {
                    var s = e.lights.Where(l => l.id == id).ToList();
                    Assert.AreEqual(1, s.Count, id + " bir kez: " + e.pose);
                    Assert.AreEqual(k9, s[0].on, id + " yalnız K9'da açık: " + e.pose);
                    if (!k9) continue;
                    Assert.IsTrue(s[0].shadows, id + " gölgeli");
                    Assert.AreEqual((float)At(L + key + ".urpI"), s[0].intensity, 1e-4f, id + " URP şiddeti");
                    Assert.AreEqual(id, (string)At(L + key + ".id"));
                }
                if (!k9) continue;
                foreach (var id in allIds.Except(K9LightIds))
                    Assert.IsFalse(e.lights.Single(l => l.id == id).on, "K9'da " + id + " açıkça kapalı");
                Assert.AreEqual(2, PoseLightRecipe.ShadowedCount(e), "K9: 2 gölgeli (+ kabin lambası SettingsCabinet'te)");
            }
            var lighting = Room().GetComponentsInChildren<PoseLighting>(true).Single();
            var bound = Enumerable.Range(0, lighting.BindingCount).Select(lighting.BindingAt).ToList();
            int layer = (int)At(L + "shadowLayer");
            Assert.AreEqual(3, layer);
            float gap = (float)At(L + "innerGapDeg");
            foreach (var (id, key) in new[] { ("k9Ceiling", "key"), ("k9Fill", "fill") })
            {
                var l = bound.Single(b => b.id == id).light;
                string what = id + " (" + l.name + ")";
                Assert.AreEqual(Room(), l.transform.parent, what + ": SiginakRoom'un çocuğu");
                Assert.AreEqual((string)At(L + key + ".object"), l.name);
                Assert.IsFalse(l.enabled, what + ": kayıtlı hâli kapalı (tarif poz 6'da açar)");
                Assert.AreEqual(LightType.Spot, l.type, what);
                Assert.AreEqual((string)At(L + key + ".color"), "#" + ColorUtility.ToHtmlStringRGB(l.color), what + " renk");
                Assert.IsFalse(l.useColorTemperature, what);
                Assert.Less(Vector3.Distance(V3(L + key + ".pos"), l.transform.position), PosTol, what + " konum");
                Assert.Less(Vector3.Angle(l.transform.forward, V3(L + key + ".target") - l.transform.position), DegTol, what + " hedefe bakar");
                Assert.AreEqual((float)At(L + key + ".outer"), l.spotAngle, 1e-3f, what + " dış açı");
                Assert.AreEqual(l.spotAngle - gap, l.innerSpotAngle, 1e-3f, what + " iç açı = dış − innerGapDeg");
                Assert.AreEqual((float)At(L + "rangeM"), l.range, 1e-4f, what + " menzil");
                Assert.AreEqual(System.IO.Path.GetFileNameWithoutExtension((string)At(L + key + ".cookie")), l.cookie != null ? l.cookie.name : null, what + " çerez");
                Assert.AreEqual(LightShadows.Soft, l.shadows, what + " gölge");
                Assert.AreEqual((int)At(L + key + ".shadow"), (int)l.shadowResolution, what + " Custom çözünürlük");
                var bias = At(L + "shadowBias");
                Assert.AreEqual((float)bias[0], l.shadowBias, 1e-6f, what + " derinlik sapması");
                Assert.AreEqual((float)bias[1], l.shadowNormalBias, 1e-6f, what + " normal sapması");
                Assert.AreEqual((float)At(L + "shadowNearM"), l.shadowNearPlane, 1e-6f, what + " yakın düzlem");
                var u = l.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
                Assert.IsNotNull(u, what);
                Assert.IsFalse(u.usePipelineSettings, what + ": sapma ışıktan");
                Assert.AreEqual(UnityEngine.Rendering.Universal.UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierCustom, u.additionalLightsShadowResolutionTier, what + " Custom kademe");
                Assert.IsTrue(u.customShadowLayers, what + ": Custom Shadow Layers");
                Assert.AreEqual(1u << layer, (uint)u.shadowRenderingLayers, what + ": gölgeyi yalnız katman 3 atar");
                // E4 adım 6 düzeltmesi (SORU-3-B (iii)): Default'a ek olarak köşe borusunun ışık katmanı (layout3d.cornerPipe.lightLayer); boru
                // yalnız o katmanda, kafes lambası o biti taşımaz
                Assert.AreEqual(1u | (1u << (int)At("layout3d.cornerPipe.lightLayer")), (uint)u.renderingLayers, what + ": aydınlattığı katman varsayılan (bütün oda) + köşe borusu");
            }
            uint bit = 1u << layer;
            var cab = T("Settings cabinet"); var sw = T("Shell/Last switch");
            var wrong = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true))
                .Where(r => (r.renderingLayerMask & bit) != 0 && !r.transform.IsChildOf(cab) && !r.transform.IsChildOf(sw))
                .Select(r => Rev3SceneRefAudit.PathOf(r.transform)).ToList();
            Assert.IsEmpty(wrong, "katman 3 yalnız dolap ve şalter: " + string.Join(", ", wrong.Take(8)));
            var missing = new[] { "Rev6_K9_kok/GLB_kok", "Rev6_K9_kok/Pivot_kapak", "Rev6_K9_kok/GLB_kok_boru", "Interior" }
                .SelectMany(p => { var t = cab.Find(p); Assert.IsNotNull(t, "Settings cabinet/" + p); return t.GetComponentsInChildren<Renderer>(true); })
                .Concat(sw.GetComponentsInChildren<Renderer>(true))
                .Where(r => !(r is ParticleSystemRenderer) && r.GetComponent<TMPro.TMP_Text>() == null && (r.renderingLayerMask & bit) == 0)
                .Select(r => Rev3SceneRefAudit.PathOf(r.transform)).ToList();
            Assert.IsEmpty(missing, "katman 3'te olmayan dolap/şalter renderer'ı: " + string.Join(", ", missing.Take(8)));
            Assert.AreEqual(0u, T("Shell/Corner pipe").GetComponent<Renderer>().renderingLayerMask & bit, "köşe borusu katman 3'te değil");
        }

        /// <summary>
        /// Ek 4 · E4 3d (PROMPT §2.6 K9 sütunu): <c>PC_Renderer_Oda_K9</c> URP varlığının renderer listesinde 3. sırada; ardından yalnız baskınınki
        /// (4, Ek 4 · E5 B3d) gelir, öbür kameraların indeksi kaymaz (Ek5-S92). Oda renderer'ının kopyası: renderer ayarları, feature sayısı, sırası, türü, adı, açıklığı ve serileştirilmiş ayarları aynı,
        /// yalnız SSAO'nun ayarı farklı: <c>k9.post.ssao</c> (0,08 / 1,0 / 0,9, After Opaque, High) = menü renderer'ının SSAO'su.
        /// </summary>
        [Test]
        public void K9Renderer_SameFeaturesAsRoom()
        {
            var renderers = Rev6Ek4Assets.PipelineRenderers();
            Assert.AreEqual(5, renderers.Count);
            var k9 = renderers[3];
            Assert.AreEqual(K9RendererPath, UnityEditor.AssetDatabase.GetAssetPath(k9), "K9 renderer'ı indeks 3'te");
            Assert.AreEqual(RaidRendererAsset, UnityEditor.AssetDatabase.GetAssetPath(renderers[4]), "baskın renderer'ı sonda, indeks 4");
            Assert.AreEqual(K9RendererPath, "Assets/Settings/" + System.IO.Path.GetFileName((string)At("k9.post.renderer")));
            var room = renderers.Single(r => UnityEditor.AssetDatabase.GetAssetPath(r) == RoomRendererAsset);
            Assert.AreEqual(2, renderers.IndexOf(room), "oda renderer'ı indeks 2'de kalır");
            // renderer ayarları (feature listesi dışında) aynı
            var a = new UnityEditor.SerializedObject(room); var b = new UnityEditor.SerializedObject(k9);
            var it = a.GetIterator();
            var skip = new HashSet<string> { "m_Name", "m_RendererFeatures", "m_RendererFeatureMap" };
            for (bool enter = true; it.NextVisible(enter); enter = false)
            {
                if (skip.Contains(it.propertyPath)) continue;
                var other = b.FindProperty(it.propertyPath);
                Assert.IsNotNull(other, it.propertyPath);
                Assert.IsTrue(UnityEditor.SerializedProperty.DataEquals(it, other), "renderer ayarı farklı: " + it.propertyPath);
            }
            Assert.AreEqual(room.rendererFeatures.Count, k9.rendererFeatures.Count, "feature sayısı");
            UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion ssao = null;
            for (int i = 0; i < room.rendererFeatures.Count; i++)
            {
                var fa = room.rendererFeatures[i]; var fb = k9.rendererFeatures[i];
                Assert.AreEqual(fa.GetType(), fb.GetType(), "feature " + i + " türü");
                Assert.AreEqual(fa.name, fb.name, "feature " + i + " adı");
                Assert.AreEqual(fa.isActive, fb.isActive, fa.name + " açıklığı");
                Assert.AreNotSame(fa, fb, fa.name + ": kopyanın kendi alt varlığı");
                var sa = new UnityEditor.SerializedObject(fa); var sb = new UnityEditor.SerializedObject(fb);
                var p = sa.GetIterator();
                for (bool enter = true; p.NextVisible(enter); enter = false)
                {
                    if (p.propertyPath == "m_Name") continue;
                    if (fa is UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion && p.propertyPath == "m_Settings") continue;
                    Assert.IsTrue(UnityEditor.SerializedProperty.DataEquals(p, sb.FindProperty(p.propertyPath)), fa.name + "." + p.propertyPath + " farklı");
                }
                if (fb is UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion s) ssao = s;
            }
            Assert.IsNotNull(ssao, "SSAO");
            var menu = renderers.Single(r => UnityEditor.AssetDatabase.GetAssetPath(r) == MenuRendererAsset);
            var menuSsao = menu.rendererFeatures.OfType<UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion>().Single();
            var ks = new UnityEditor.SerializedObject(ssao).FindProperty("m_Settings");
            var ms = new UnityEditor.SerializedObject(menuSsao).FindProperty("m_Settings");
            Assert.IsTrue(UnityEditor.SerializedProperty.DataEquals(ks, ms), "K9 SSAO'su menününkiyle aynı (PROMPT §2.6 \"aynı\")");
            Assert.AreEqual((float)At("k9.post.ssao.radiusM"), ks.FindPropertyRelative("Radius").floatValue, 1e-5f);
            Assert.AreEqual((float)At("k9.post.ssao.intensity"), ks.FindPropertyRelative("Intensity").floatValue, 1e-5f);
            Assert.AreEqual((float)At("k9.post.ssao.directLighting"), ks.FindPropertyRelative("DirectLightingStrength").floatValue, 1e-5f);
            Assert.IsTrue(ks.FindPropertyRelative("AfterOpaque").boolValue);
            Assert.AreEqual(0, ks.FindPropertyRelative("Samples").intValue, "High");
            var roomS = new UnityEditor.SerializedObject(room.rendererFeatures.OfType<UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion>().Single()).FindProperty("m_Settings");
            Assert.AreEqual(0.3f, roomS.FindPropertyRelative("Radius").floatValue, 1e-5f, "oda renderer'ının SSAO'su değişmedi");
        }

        /// <summary>Test düzeneği: SiginakPosePost ve bağlı bileşenleri (sahnesiz; OnEnable koşmaz, poz işleyicisi yansımayla).</summary>
        sealed class PostRig : System.IDisposable
        {
            public readonly List<Object> Made = new List<Object>();
            public SiginakPosePost Post; public UnityEngine.Rendering.Volume Volume; public Rev6SonDriver Son; public TelexStrip Telex;
            public Camera Camera; public ReflectionProbe Probe; public Rev6AmbientSh Sh; public Cubemap Cube; public MeshRenderer Wall;
            public UnityEngine.Rendering.Universal.UniversalAdditionalCameraData Data;
            public const float WallEnvK = 0.12f;
            readonly System.Reflection.MethodInfo apply = typeof(SiginakPosePost).GetMethod("Apply", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

            public PostRig()
            {
                var camGo = new GameObject("Main Camera (test)"); Made.Add(camGo);
                Camera = camGo.AddComponent<Camera>();
                Data = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                Son = camGo.AddComponent<Rev6SonDriver>();
                var volGo = new GameObject("K9 post (test)"); Made.Add(volGo);
                Volume = volGo.AddComponent<UnityEngine.Rendering.Volume>();
                Volume.isGlobal = true; Volume.priority = 10; Volume.weight = 0;
                var hud = new GameObject("Telex (test)", typeof(RectTransform)); Made.Add(hud);
                var label = new GameObject("Text", typeof(RectTransform)); label.transform.SetParent(hud.transform, false);
                var tmp = label.AddComponent<TMPro.TextMeshProUGUI>();
                Telex = hud.AddComponent<TelexStrip>();
                Telex.Configure((RectTransform)hud.transform, tmp);
                var probeGo = new GameObject("K9 probe (test)"); Made.Add(probeGo);
                Probe = probeGo.AddComponent<ReflectionProbe>(); Probe.enabled = false;
                Sh = ScriptableObject.CreateInstance<Rev6AmbientSh>(); Made.Add(Sh);
                var sh = new UnityEngine.Rendering.SphericalHarmonicsL2();
                sh.AddAmbientLight(new Color(0.21f, 0.23f, 0.19f));
                Sh.Set(sh, "test");
                Cube = new Cubemap(4, TextureFormat.RGBA32, false); Made.Add(Cube);
                Post = volGo.AddComponent<SiginakPosePost>();
                var renderers = Rev6Ek4Assets.PipelineRenderers();
                Post.Configure(null, Son, Volume, Telex, Sh, Cube, Probe, Camera,
                    renderers.Single(r => UnityEditor.AssetDatabase.GetAssetPath(r) == RoomRendererAsset),
                    renderers.Single(r => UnityEditor.AssetDatabase.GetAssetPath(r) == K9RendererPath));
                var wallGo = new GameObject("Wall (test)"); Made.Add(wallGo);
                wallGo.AddComponent<MeshFilter>();
                Wall = wallGo.AddComponent<MeshRenderer>();
                Wall.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                Post.ConfigureWalls(new Renderer[] { Wall }, WallEnvK);
                Assert.IsNotNull(apply, "SiginakPosePost.Apply(SiginakPose, bool)");
            }

            public void Apply(SiginakPose pose, bool instant) => apply.Invoke(Post, new object[] { pose, instant });

            /// <summary>Duvar renderer'ı K1 hâlinde mi: sonda kipi BlendProbes, özellik bloğu yok.</summary>
            public void AssertWallRestored(string what)
            {
                Assert.AreEqual(UnityEngine.Rendering.LightProbeUsage.BlendProbes, Wall.lightProbeUsage, what + ": duvarın sonda kipi geri");
                Assert.IsFalse(Wall.HasPropertyBlock(), what + ": duvarın özellik bloğu kaldırıldı");
            }

            /// <summary>Duvarın kendi SH'ı <paramref name="want"/> mı (CustomProvided ve bloğun yedi SH dizisi).</summary>
            public void AssertWallSh(UnityEngine.Rendering.SphericalHarmonicsL2 want, string what)
            {
                Assert.AreEqual(UnityEngine.Rendering.LightProbeUsage.CustomProvided, Wall.lightProbeUsage, what + ": duvar CustomProvided");
                var got = new MaterialPropertyBlock(); Wall.GetPropertyBlock(got);
                var exp = new MaterialPropertyBlock(); exp.CopySHCoefficientArraysFrom(new[] { want });
                foreach (var n in new[] { "unity_SHAr", "unity_SHAg", "unity_SHAb", "unity_SHBr", "unity_SHBg", "unity_SHBb", "unity_SHC" })
                {
                    var g = got.GetVectorArray(n); var e = exp.GetVectorArray(n);
                    Assert.IsNotNull(g, what + ": " + n);
                    Assert.Less((g[0] - e[0]).magnitude, 1e-6f, what + ": " + n);
                }
            }
            public int RendererIndex => new UnityEditor.SerializedObject(Data).FindProperty("m_RendererIndex").intValue;

            public void Dispose()
            {
                foreach (var o in Made) if (o != null) Object.DestroyImmediate(o);
            }
        }

        /// <summary>RenderSettings'in SiginakPosePost'un değiştirdiği alanları (karşılaştırma için bayt bayt).</summary>
        static string AmbientState()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(RenderSettings.ambientMode).Append('|').Append(RenderSettings.ambientSkyColor.ToString("R")).Append('|')
                .Append(RenderSettings.ambientEquatorColor.ToString("R")).Append('|').Append(RenderSettings.ambientGroundColor.ToString("R")).Append('|')
                .Append(RenderSettings.ambientIntensity.ToString("R")).Append('|').Append(RenderSettings.defaultReflectionMode).Append('|')
                .Append(RenderSettings.customReflectionTexture != null ? RenderSettings.customReflectionTexture.GetInstanceID().ToString() : "-").Append('|')
                .Append(RenderSettings.reflectionIntensity.ToString("R")).Append('|');
            var p = RenderSettings.ambientProbe;
            for (int c = 0; c < 3; c++) for (int i = 0; i < 9; i++) sb.Append(System.BitConverter.SingleToInt32Bits(p[c, i])).Append(',');
            return sb.ToString();
        }

        sealed class AmbientKeep : System.IDisposable
        {
            readonly UnityEngine.Rendering.AmbientMode mode = RenderSettings.ambientMode;
            readonly Color sky = RenderSettings.ambientSkyColor, eq = RenderSettings.ambientEquatorColor, gr = RenderSettings.ambientGroundColor;
            readonly float ai = RenderSettings.ambientIntensity, ri = RenderSettings.reflectionIntensity;
            readonly UnityEngine.Rendering.SphericalHarmonicsL2 probe = RenderSettings.ambientProbe;
            readonly UnityEngine.Rendering.DefaultReflectionMode rm = RenderSettings.defaultReflectionMode;
            readonly Texture cube = RenderSettings.customReflectionTexture;

            public void Dispose()
            {
                RenderSettings.ambientMode = mode; RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = eq;
                RenderSettings.ambientGroundColor = gr; RenderSettings.ambientIntensity = ai; RenderSettings.ambientProbe = probe;
                RenderSettings.defaultReflectionMode = rm; RenderSettings.customReflectionTexture = cube; RenderSettings.reflectionIntensity = ri;
            }
        }

        /// <summary>
        /// Ek 4 · E4 3d (EditMode; poz işleyicisi yansımayla, <c>Rev3AdmissionFlowTests</c> kalıbı): K9'da (Cabinet) hacim ağırlığı 1, Rev6Son
        /// <c>post.rev6Son.poses.K9</c>, teleks kalın, kamera K9 renderer'ında, ortam Custom roomenv SH'ı, yansıma Custom küp × 1, yerel sonda açık;
        /// öbür bütün pozlarda ağırlık 0, Rev6Son <c>roomOther</c> (sıfır), teleks ince, oda renderer'ı (indeks 2), sonda kapalı. Duvar renderer'ı
        /// (adım 3 düzeltmesi) K9'da CustomProvided, SH'ı roomenv × envK; öbür pozlarda BlendProbes ve bloksuz. E4C C4 K9b: <c>probeIntensity</c>
        /// varsayılanı 1 (sonda × 1, eski davranış); tokenın değeriyle sonda = <c>reflectionIntensity</c> × <c>k9.env.probe.intensity</c>, genel yansıma × 1.
        /// </summary>
        [Test]
        public void SiginakPosePost_WeightsByPose()
        {
            using var keep = new AmbientKeep();
            using var rig = new PostRig();
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            var renderers = Rev6Ek4Assets.PipelineRenderers();
            int roomIndex = renderers.FindIndex(r => UnityEditor.AssetDatabase.GetAssetPath(r) == RoomRendererAsset);
            int k9Index = renderers.FindIndex(r => UnityEditor.AssetDatabase.GetAssetPath(r) == K9RendererPath);
            Assert.AreEqual(2, roomIndex); Assert.AreEqual(3, k9Index);
            Assert.IsTrue(Rev6Son.TryFromTheme(SiginakTheme.Active, "K9", out var k9Son));
            // E4C C4 K9b: yardımcı SiginakPosePost'u probeIntensity'nin varsayılanıyla (1, eski davranış) kurar; sahnenin değeri tokendan
            var pso = new UnityEditor.SerializedObject(rig.Post);
            Assert.AreEqual(1f, pso.FindProperty("probeIntensity").floatValue, 1e-6f, "probeIntensity varsayılanı 1");
            rig.Apply(SiginakPose.Cabinet, true);
            Assert.AreEqual(1f, rig.Probe.intensity, 1e-6f, "K9: varsayılanla sonda × 1 (eski davranış)");
            rig.Apply(SiginakPose.Desk, true);
            float probeK = (float)At("k9.env.probe.intensity");
            pso.FindProperty("probeIntensity").floatValue = probeK;
            pso.ApplyModifiedPropertiesWithoutUndo();
            foreach (SiginakPose pose in System.Enum.GetValues(typeof(SiginakPose)))
            {
                rig.Apply(SiginakPose.Cabinet, true);
                Assert.AreEqual(1f, rig.Volume.weight, 1e-6f, "K9: hacim ağırlığı 1");
                Assert.AreEqual("K9", rig.Son.Pose);
                Assert.AreEqual(k9Son, rig.Son.Now, "K9: Rev6Son değerleri");
                Assert.IsTrue(rig.Telex.BoldMessage, "K9: teleks CP 700");
                Assert.AreEqual(k9Index, rig.RendererIndex, "K9: K9 renderer'ı");
                Assert.AreEqual(UnityEngine.Rendering.AmbientMode.Custom, RenderSettings.ambientMode, "K9: ortam Custom");
                Assert.AreEqual(rig.Sh.Probe, RenderSettings.ambientProbe, "K9: roomenv SH");
                Assert.AreEqual(UnityEngine.Rendering.DefaultReflectionMode.Custom, RenderSettings.defaultReflectionMode);
                Assert.AreSame(rig.Cube, RenderSettings.customReflectionTexture);
                Assert.AreEqual(1f, RenderSettings.reflectionIntensity, 1e-6f, "K9: yansıma × 1 (genel yansıma probeIntensity'den etkilenmez)");
                Assert.IsTrue(rig.Probe.enabled, "K9: yerel sonda açık");
                Assert.AreEqual(1f * probeK, rig.Probe.intensity, 1e-6f, "K9: sonda = reflectionIntensity × k9.env.probe.intensity");
                rig.AssertWallSh(rig.Sh.Probe * PostRig.WallEnvK, "K9: duvar roomenv × envK");
                rig.Apply(pose, true);
                bool k9 = pose == SiginakPose.Cabinet;
                Assert.AreEqual(k9 ? 1f : 0f, rig.Volume.weight, 1e-6f, pose + ": hacim ağırlığı");
                Assert.AreEqual(k9 ? "K9" : "roomOther", rig.Son.Pose, pose + ": Rev6Son pozu");
                if (!k9) Assert.IsTrue(rig.Son.Now.IsIdentity, pose + ": Rev6Son sıfır");
                Assert.AreEqual(k9, rig.Telex.BoldMessage, pose + ": teleks");
                Assert.AreEqual(k9 ? k9Index : roomIndex, rig.RendererIndex, pose + ": renderer");
                Assert.AreEqual(k9, rig.Probe.enabled, pose + ": yerel sonda");
                Assert.AreEqual(k9 ? UnityEngine.Rendering.AmbientMode.Custom : UnityEngine.Rendering.AmbientMode.Trilight, RenderSettings.ambientMode, pose + ": ortam kipi");
                if (k9) rig.AssertWallSh(rig.Sh.Probe * PostRig.WallEnvK, pose + ": duvar");
                else rig.AssertWallRestored(pose.ToString());
            }
        }

        /// <summary>
        /// Ek 4 · E4 3c: poz 6'dan çıkınca <c>RenderSettings</c> (ortam kipi, üç renk, şiddet, SH'ın 27 katsayısı, yansıma kipi, küpü ve şiddeti)
        /// girişteki anlık görüntüyle bayt bayt aynı: hemen geçişte de, karışımın ortasında geri dönüşte de (süre 0,25 s; tek karede t = 0).
        /// Duvar renderer'larının sonda kipi ve özellik bloğu da girişteki gibi; karışımın ilk karesinde (w 0) duvarın SH'ı Trilight'ınki (sıçrama yok).
        /// </summary>
        [Test]
        public void SiginakPosePost_RestoresAmbient()
        {
            using var keep = new AmbientKeep();
            using var rig = new PostRig();
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.345f, 0.403f, 0.479f);
            RenderSettings.ambientEquatorColor = new Color(0.331f, 0.382f, 0.440f);
            RenderSettings.ambientGroundColor = new Color(0.033f, 0.029f, 0.020f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.reflectionIntensity = 0.15f;
            string before = AmbientState();
            var tri = RenderSettings.ambientProbe;
            rig.Apply(SiginakPose.Desk, true);
            Assert.AreEqual(before, AmbientState(), "K1'de ortama dokunulmaz");
            rig.AssertWallRestored("K1");
            rig.Apply(SiginakPose.Cabinet, true);
            Assert.AreNotEqual(before, AmbientState(), "K9'da ortam değişir");
            rig.Apply(SiginakPose.Desk, true);
            Assert.AreEqual(before, AmbientState(), "hemen dönüş: girişteki anlık görüntü");
            rig.AssertWallRestored("hemen dönüş");
            rig.Apply(SiginakPose.Cabinet, false);
            Assert.AreEqual(UnityEngine.Rendering.AmbientMode.Custom, RenderSettings.ambientMode, "karışım başladı");
            rig.AssertWallSh(tri, "karışımın ilk karesi (w 0): duvar Trilight'ta, sıçrama yok");
            rig.Apply(SiginakPose.Map, false);
            Assert.AreEqual(before, AmbientState(), "karışımın ortasında dönüş: anlık görüntü");
            rig.AssertWallRestored("karışımın ortasında dönüş");
            Assert.IsFalse(rig.Probe.enabled);
        }

        /// <summary>
        /// Ek 4 · E4 3c–3d sahnesi: Main Camera'da <c>Rev6SonDriver</c> (hedef kendisi, açılış pozu roomOther; renderer indeksi 2 kalır);
        /// SiginakRoom/<c>k9.post.object</c>'te global hacim (öncelik <c>volumePriority</c> &gt; 0, ağırlık 0, profil <c>volumeProfile</c>: ACES,
        /// Post Exposure, Bloom, URP vinyet/grain/mercek/renk saçılması override açık ve 0) ve <c>SiginakPosePost</c> (bütün bağları dolu: rig,
        /// sürücü, hacim, teleks, roomenv SH'ı, Cube küp, yerel sonda, kamera, oda ve K9 renderer'ları); yerel yansıma sondası
        /// (<c>k9.env.probe</c>: kapalı kayıtlı, Custom, aynı küp, kutu ve karışım tokendan); SH varlığı sıfır değil ve kaynağı roomenv; duvarların
        /// envK'sı (adım 3 düzeltmesi): <c>walls</c> = <c>k9.env.wallRoot</c> altındaki <c>wallMaterial</c>'lı renderer'lar, <c>wallEnvK</c> tokendan,
        /// kayıtlı hâlleri BlendProbes ve bloksuz.
        /// </summary>
        [Test]
        public void Scene_E4_K9_PostAndEnvWiring()
        {
            RequireScene();
            var cam = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).Single();
            Assert.AreEqual(2, new UnityEditor.SerializedObject(cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>()).FindProperty("m_RendererIndex").intValue, "kayıtlı renderer oda (2)");
            var son = cam.GetComponent<Rev6SonDriver>();
            Assert.IsNotNull(son, "Main Camera'da Rev6SonDriver");
            var sso = new UnityEditor.SerializedObject(son);
            Assert.AreSame(cam, sso.FindProperty("targetCamera").objectReferenceValue);
            Assert.AreEqual("roomOther", sso.FindProperty("initialPose").stringValue);
            var postT = T((string)At("k9.post.object"));
            var vol = postT.GetComponent<UnityEngine.Rendering.Volume>();
            Assert.IsNotNull(vol, "K9 hacmi");
            Assert.IsTrue(vol.isGlobal);
            Assert.AreEqual((float)At("k9.post.volumePriority"), vol.priority, 1e-6f);
            Assert.Greater(vol.priority, 0f);
            Assert.AreEqual(0f, vol.weight, "kayıtlı ağırlık 0 (K1 aynı)");
            Assert.AreEqual("Assets/" + (string)At("k9.post.volumeProfile"), UnityEditor.AssetDatabase.GetAssetPath(vol.sharedProfile));
            var prof = vol.sharedProfile;
            Assert.IsTrue(prof.TryGet<UnityEngine.Rendering.Universal.Tonemapping>(out var tone) && tone.active && tone.mode.overrideState);
            Assert.AreEqual(UnityEngine.Rendering.Universal.TonemappingMode.ACES, tone.mode.value);
            Assert.IsTrue(prof.TryGet<UnityEngine.Rendering.Universal.ColorAdjustments>(out var color) && color.postExposure.overrideState);
            Assert.AreEqual((float)At("k9.post.postExposure"), color.postExposure.value, 1e-5f);
            Assert.IsTrue(prof.TryGet<UnityEngine.Rendering.Universal.Bloom>(out var bloom) && bloom.threshold.overrideState && bloom.intensity.overrideState && bloom.scatter.overrideState);
            Assert.AreEqual((float)At("k9.post.bloom.threshold"), bloom.threshold.value, 1e-5f);
            Assert.AreEqual((float)At("k9.post.bloom.intensity"), bloom.intensity.value, 1e-5f);
            Assert.AreEqual((float)At("k9.post.bloom.scatter"), bloom.scatter.value, 1e-5f);
            Assert.IsTrue(prof.TryGet<UnityEngine.Rendering.Universal.Vignette>(out var vig) && vig.intensity.overrideState && vig.intensity.value == 0f, "URP vinyeti 0");
            Assert.IsTrue(prof.TryGet<UnityEngine.Rendering.Universal.FilmGrain>(out var grain) && grain.intensity.overrideState && grain.intensity.value == 0f, "URP greni 0");
            Assert.IsTrue(prof.TryGet<UnityEngine.Rendering.Universal.LensDistortion>(out var lens) && lens.intensity.overrideState && lens.intensity.value == 0f, "URP merceği 0");
            Assert.IsTrue(prof.TryGet<UnityEngine.Rendering.Universal.ChromaticAberration>(out var ca) && ca.intensity.overrideState && ca.intensity.value == 0f, "URP renk saçılması 0");
            var post = postT.GetComponent<SiginakPosePost>();
            Assert.IsNotNull(post, "SiginakPosePost");
            var pso = new UnityEditor.SerializedObject(post);
            Object Ref(string n) { var o = pso.FindProperty(n).objectReferenceValue; Assert.IsNotNull(o, "SiginakPosePost." + n); return o; }
            Assert.AreSame(cam.GetComponent<SiginakCameraRig>(), Ref("rig"));
            Assert.AreSame(son, Ref("son"));
            Assert.AreSame(vol, Ref("volume"));
            Assert.AreSame(T("SiginakHud").GetComponent<TelexStrip>(), Ref("telex"));
            Assert.AreSame(cam, Ref("targetCamera"));
            Assert.AreEqual(RoomRendererAsset, UnityEditor.AssetDatabase.GetAssetPath(Ref("roomRenderer")));
            Assert.AreEqual(K9RendererPath, UnityEditor.AssetDatabase.GetAssetPath(Ref("poseRenderer")));
            Assert.AreEqual((int)SiginakPose.Cabinet, pso.FindProperty("pose").enumValueIndex);
            Assert.AreEqual("K9", pso.FindProperty("sonPose").stringValue);
            Assert.AreEqual((float)At("k9.env.reflectionIntensity"), pso.FindProperty("reflectionIntensity").floatValue, 1e-6f);
            Assert.AreEqual((float)At("k9.env.probe.intensity"), pso.FindProperty("probeIntensity").floatValue, 1e-6f, "sondanın şiddet çarpanı (E4C C4 K9b)");
            // Adım 3 düzeltmesi: duvarın envK'sı (k9.env.wallEnvK) ve wallRoot altındaki bütün wallMaterial'lı renderer'lar
            Assert.AreEqual((float)At("k9.env.wallEnvK"), pso.FindProperty("wallEnvK").floatValue, 1e-6f, "duvarın envK'sı");
            var wallsProp = pso.FindProperty("walls");
            var walls = Enumerable.Range(0, wallsProp.arraySize).Select(i => wallsProp.GetArrayElementAtIndex(i).objectReferenceValue as Renderer).ToList();
            CollectionAssert.AllItemsAreNotNull(walls, "SiginakPosePost.walls");
            var wantWalls = T((string)At("k9.env.wallRoot")).GetComponentsInChildren<Renderer>(true)
                .Where(r => r.sharedMaterials.Any(m => m != null && m.name == (string)At("k9.env.wallMaterial"))).ToList();
            Assert.GreaterOrEqual(wantWalls.Count, 2, "arka ve sağ duvar");
            CollectionAssert.AreEquivalent(wantWalls, walls, "walls = wallRoot altındaki wallMaterial'lı renderer'lar");
            foreach (var w in walls)
            {
                Assert.AreEqual(UnityEngine.Rendering.LightProbeUsage.BlendProbes, w.lightProbeUsage, w.name + ": kayıtlı sonda kipi BlendProbes (K1)");
                Assert.IsFalse(w.HasPropertyBlock(), w.name + ": kayıtlı özellik bloğu yok");
            }
            var sh = (Rev6AmbientSh)Ref("ambient");
            Assert.AreEqual(Ek4Dir + "/Env/" + System.IO.Path.GetFileName((string)At("k9.env.ambientSh")), UnityEditor.AssetDatabase.GetAssetPath(sh));
            StringAssert.Contains((string)At("k9.env.sky"), sh.Source, "SH roomenv gökyüzünden");
            float sum = 0; var probeSh = sh.Probe;
            for (int c = 0; c < 3; c++) sum += Mathf.Abs(probeSh[c, 0]);
            Assert.Greater(sum, 0.01f, "SH sıfır değil");
            var cube = (Texture)Ref("reflection");
            Assert.AreEqual(Ek4Dir + "/Env/" + System.IO.Path.GetFileName((string)At("k9.env.reflectionCube")), UnityEditor.AssetDatabase.GetAssetPath(cube));
            Assert.IsInstanceOf<Cubemap>(cube, "küp olarak içe aktarıldı");
            var probe = (ReflectionProbe)Ref("probe");
            Assert.AreEqual((string)At("k9.env.probe.object"), probe.name);
            Assert.IsFalse(probe.enabled, "sonda kayıtlı hâli kapalı (yalnız K9 karışımında açık)");
            Assert.AreEqual(UnityEngine.Rendering.ReflectionProbeMode.Custom, probe.mode);
            Assert.AreSame(cube, probe.customBakedTexture);
            Assert.Less(Vector3.Distance(V3("k9.env.probe.center"), probe.transform.TransformPoint(probe.center)), PosTol, "sonda kutusunun merkezi");
            Assert.Less(Vector3.Distance(V3("k9.env.probe.size"), probe.size), PosTol, "sonda kutusu");
            Assert.AreEqual((float)At("k9.env.probe.blendM"), probe.blendDistance, 1e-5f);
            Assert.AreEqual((int)At("k9.env.probe.importance"), probe.importance);
            Assert.AreEqual(1f, probe.intensity, 1e-6f);
        }

        /// <summary>
        /// Ek 4 · E4C C4 K9c (cevap 4 (iv); plan §4.3 yeni test): iç gösterge camlarının oda kopyası (<c>k9.materials.olcerCami</c>)
        /// yalnız gövdenin dört dB camında (<c>usedBy</c>: k9_dolap_govde düğüm 24, 43, 62, 81); α ve pürüzsüzlük tokendan, öbür bütün
        /// özellikler (shader, anahtar sözcükler, kuyruk, dokular, sayılar, renkler) kaynağın (<c>from</c>, MAT20) aynısı. Kapağın V/A/Hz camları
        /// (k9_dolap_kapak düğüm 10, 13, 16) kaynakta kalır; kopyayı DeskGame'de başka renderer kullanmaz. K9e'nin kopyası yok
        /// (arka levha kutusunun çoğunluğu MAT32, envK zaten 0,5).
        /// </summary>
        [Test]
        public void Scene_E4C_K9_OlcerCami_OnlyInnerGauges()
        {
            RequireScene();
            const string P = "k9.materials.olcerCami.";
            var src = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>((string)At(P + "from"));
            Assert.IsNotNull(src, "kaynak " + (string)At(P + "from"));
            string path = Ek4Dir + "/Oda/K9/Materials/" + (string)At(P + "file") + ".mat";
            var copy = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
            Assert.IsNotNull(copy, path);
            Assert.AreNotSame(src, copy);
            Assert.AreEqual((float)At(P + "alpha"), copy.GetColor("_BaseColor").a, 1e-5f, "α tokendan");
            Assert.AreEqual((float)At(P + "smoothness"), copy.GetFloat("_Smoothness"), 1e-5f, "pürüzsüzlük tokendan");
            Assert.AreEqual(src.shader, copy.shader);
            CollectionAssert.AreEquivalent(src.shaderKeywords, copy.shaderKeywords, "anahtar sözcükler");
            Assert.AreEqual(src.renderQueue, copy.renderQueue);
            Assert.AreEqual(src.GetTag("RenderType", false), copy.GetTag("RenderType", false));
            var sc = src.GetColor("_BaseColor"); var cc = copy.GetColor("_BaseColor");
            Assert.AreEqual(new Color(sc.r, sc.g, sc.b), new Color(cc.r, cc.g, cc.b), "taban rengi (α dışında)");
            foreach (var n in src.GetPropertyNames(MaterialPropertyType.Float))
                if (n != "_Smoothness") Assert.AreEqual(src.GetFloat(n), copy.GetFloat(n), 1e-6f, n);
            foreach (var n in src.GetPropertyNames(MaterialPropertyType.Int)) Assert.AreEqual(src.GetInteger(n), copy.GetInteger(n), n);
            foreach (var n in src.GetPropertyNames(MaterialPropertyType.Vector))
                if (n != "_BaseColor" && n != "_Color") Assert.AreEqual(src.GetVector(n), copy.GetVector(n), n);
            foreach (var n in src.GetTexturePropertyNames()) Assert.AreSame(src.GetTexture(n), copy.GetTexture(n), n);
            var cab = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SettingsCabinet>(true)).Single();
            var rs = cab.GetComponentsInChildren<Renderer>(true);
            var want = ((JArray)At(P + "usedBy")).Select(t => (string)t).ToList();
            CollectionAssert.AreEquivalent(new[] { "Node-24", "Node-43", "Node-62", "Node-81" }, want, "usedBy");
            var users = rs.Where(r => r.sharedMaterials.Contains(copy)).ToList();
            CollectionAssert.AreEquivalent(want, users.Select(r => r.name), "kopya yalnız iç dB camlarında");
            foreach (var r in users)
            {
                Assert.AreEqual("k9_dolap_govde", r.transform.parent.name, r.name + ": gövdenin düğümü");
                Assert.AreEqual(1, r.sharedMaterials.Length, r.name);
            }
            var lid = rs.Where(r => r.transform.parent != null && r.transform.parent.name == "k9_dolap_kapak" && new[] { "Node-10", "Node-13", "Node-16" }.Contains(r.name)).ToList();
            Assert.AreEqual(3, lid.Count, "kapağın V/A/Hz camları");
            foreach (var r in lid) Assert.AreSame(src, r.sharedMaterial, r.name + ": kapağın camı kaynakta (MAT20)");
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true));
            Assert.AreEqual(4, all.Count(r => r.sharedMaterials.Contains(copy)), "DeskGame'de kopyanın kullanımı");
        }

        /// <summary>
        /// Ek 4 · E4C C4 düzeltmesi · K9d (plan §4.2 madde 5 ve §12/7; denetçinin bulgusu): gölgesiz kapsamlı dolgu
        /// (<c>k9.cabinet.lights.innerFill</c>). <c>PoseLightRecipe</c>'in 13 girişinde kimlik birer kez, yalnız poz 6'da (Cabinet) açık ve
        /// <c>urpI</c>'de, hiçbir girişte gölgeli değil; poz 6 yine 2 gölgeli. <c>PoseLighting</c> bağlar. Işık SiginakRoom'un çocuğu, adı
        /// <c>object</c>, kayıtlı hâli kapalı, spot, renk, dış ve iç açı, menzil, konum ve hedef tokendan, çerezsiz, gölgesiz; ışık katmanı yalnız
        /// <c>renderingLayer</c> (7), Custom Shadow Layers kapalı. Katman sahnede yalnız <c>renderers</c>'taki dört gösterge yüzünde (MAT19,
        /// k9_dolap_govde), başka renderer ve başka ışık o biti taşımaz. Paylaşılan prefab'da yüzlerin maskesi bitsiz (geçersiz kılma DeskGame'de).
        /// </summary>
        [Test]
        public void Scene_E4C_K9d_InnerFill_OnlyGaugeFaces()
        {
            RequireScene();
            const string L = "k9.cabinet.lights.innerFill.";
            string id = (string)At(L + "id");
            Assert.AreEqual("k9InnerFill", id);
            CollectionAssert.Contains(K9LightIds, id, "K9_LightRecipe_OnlyInPose6 bu kimliği poz 6'da açık sayar");
            float urp = (float)At(L + "urpI");
            var recipe = UnityEditor.AssetDatabase.LoadAssetAtPath<PoseLightRecipe>("Assets/Corrigible/Desk/Data/Rev3/PoseLightRecipe.asset");
            Assert.AreEqual(13, recipe.Entries.Count(), "13 poz");
            foreach (var e in recipe.Entries)
            {
                bool k9 = e.pose == SiginakPose.Cabinet;
                var s = e.lights.Where(l => l.id == id).ToList();
                Assert.AreEqual(1, s.Count, id + " bir kez: " + e.pose);
                Assert.AreEqual(k9, s[0].on, id + " yalnız K9'da açık: " + e.pose);
                Assert.IsFalse(s[0].shadows, id + " gölgesiz: " + e.pose);
                Assert.AreEqual(k9 ? urp : 0f, s[0].intensity, 1e-4f, id + " şiddeti: " + e.pose);
                if (k9) Assert.AreEqual(2, PoseLightRecipe.ShadowedCount(e), "K9 yine 2 gölgeli");
            }
            var room = Room();
            var lighting = room.GetComponentsInChildren<PoseLighting>(true).Single();
            var light = Enumerable.Range(0, lighting.BindingCount).Select(lighting.BindingAt).Single(b => b.id == id).light;
            Assert.IsNotNull(light, id + " PoseLighting.bindings'te");
            Assert.AreEqual(room, light.transform.parent, "SiginakRoom'un çocuğu");
            Assert.AreEqual((string)At(L + "object"), light.name);
            Assert.IsFalse(light.enabled, "kayıtlı hâli kapalı (tarif poz 6'da açar)");
            Assert.AreEqual(LightType.Spot, light.type);
            Assert.AreEqual((string)At(L + "color"), "#" + ColorUtility.ToHtmlStringRGB(light.color), "renk");
            Assert.IsFalse(light.useColorTemperature);
            Assert.AreEqual((float)At(L + "outer"), light.spotAngle, 1e-3f, "dış açı");
            Assert.AreEqual((float)At(L + "inner"), light.innerSpotAngle, 1e-3f, "iç açı");
            Assert.AreEqual((float)At(L + "rangeM"), light.range, 1e-4f, "menzil");
            Assert.Less(Vector3.Distance(V3(L + "pos"), light.transform.position), PosTol, "konum");
            Assert.Less(Vector3.Angle(light.transform.forward, V3(L + "target") - light.transform.position), DegTol, "hedefe bakar");
            Assert.IsNull(light.cookie, "çerezsiz");
            Assert.AreEqual(LightShadows.None, light.shadows, "gölgesiz");
            Assert.AreEqual(urp, light.intensity, 1e-4f, "sahne şiddeti = poz 6");
            var u = light.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            Assert.IsNotNull(u, "ek veri sahnede");
            uint bit = 1u << (int)At(L + "renderingLayer");
            Assert.AreEqual(1u << 7, bit, "Light Layer 7 (bit 6 C5b'nin)");
            Assert.AreEqual(bit, (uint)u.renderingLayers, "ışık yalnız katman 7'yi aydınlatır");
            Assert.IsFalse(u.customShadowLayers);
            var paths = ((JArray)At(L + "renderers")).Select(t => (string)t).ToList();
            Assert.AreEqual(4, paths.Count, "dört gösterge yüzü");
            var faces = paths.Select(p => room.Find(p)).ToList();
            var mat19 = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(Ek4Dir + "/Oda/K9/Materials/e4k9_MAT19_dolap_olcer_dB_ibresiz.mat");
            Assert.IsNotNull(mat19, "MAT19");
            for (int i = 0; i < faces.Count; i++)
            {
                Assert.IsNotNull(faces[i], paths[i]);
                var r = faces[i].GetComponent<MeshRenderer>();
                Assert.AreEqual("k9_dolap_govde", faces[i].parent.name, paths[i]);
                Assert.AreSame(mat19, r.sharedMaterial, paths[i] + ": gösterge yüzü (MAT19)");
                Assert.AreNotEqual(0u, r.renderingLayerMask & bit, paths[i] + ": katman 7'de");
                Assert.AreEqual(r.renderingLayerMask & ~bit, (uint)9, paths[i] + ": öbür bitler aynı (Default + katman 3)");
            }
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).ToList();
            var withBit = all.Where(r => (r.renderingLayerMask & bit) != 0).Select(r => r.transform).ToList();
            CollectionAssert.AreEquivalent(faces, withBit, "katman 7 yalnız dört gösterge yüzünde");
            var lights = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Light>(true))
                .Where(l => l != light && l.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>() is var x && x != null && ((uint)x.renderingLayers & bit) != 0).Select(l => l.name).ToList();
            Assert.IsEmpty(lights, "katman 7'yi başka ışık aydınlatmaz");
            foreach (var p in paths)
            {
                var src = (MeshRenderer)UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(room.Find(p).GetComponent<MeshRenderer>());
                Assert.IsNotNull(src, p + ": prefab kaynağı");
                Assert.AreEqual(0u, src.renderingLayerMask & bit, p + ": paylaşılan kaynakta bit yok (geçersiz kılma DeskGame'de)");
            }
        }

        /// <summary>
        /// Ek 4 · E4D (E4C plan §14 G4, adım D1): üstteki dört dB göstergesinin kasaları (MAT07; düğüm 22, 41, 60, 79), bant kabloları
        /// (MAT36–39; düğüm 39, 40, 58, 59, 77, 78, 96, 97) ve havalandırma ızgarasının çubuğu (MAT33, düğüm 19) DeskGame'deki dolap örneğinde
        /// gölge düşürmez (<c>k9.cabinet.noShadowCasters.renderers</c>); paylaşılan prefab'da kaynakları gölge düşürür (geçersiz kılma
        /// DeskGame'de, Giris'in menü dolabı aynı). Gövdenin (k9_dolap_govde) öbür renderer'larının gölge kipi kaynaklarınınkiyle aynı.
        /// </summary>
        [Test]
        public void Scene_E4D_K9_GaugeBand_NoShadowCasters()
        {
            RequireScene();
            var paths = ((JArray)At("k9.cabinet.noShadowCasters.renderers")).Select(t => (string)t).ToList();
            CollectionAssert.AllItemsAreUnique(paths);
            var nodes = new[] { 22, 41, 60, 79, 39, 40, 58, 59, 77, 78, 96, 97, 19 };
            CollectionAssert.AreEquivalent(nodes.Select(n => "Settings cabinet/Rev6_K9_kok/GLB_kok/k9_dolap_govde/Node-" + n), paths, "kasa, kablo ve ızgara");
            var room = Room();
            var listed = new System.Collections.Generic.HashSet<MeshRenderer>();
            foreach (var p in paths)
            {
                var t = room.Find(p);
                Assert.IsNotNull(t, p);
                Assert.AreEqual("k9_dolap_govde", t.parent.name, p);
                var r = t.GetComponent<MeshRenderer>();
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, p + ": örnekte gölge düşürmez");
                var src = (MeshRenderer)UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(r);
                Assert.IsNotNull(src, p + ": prefab kaynağı");
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.On, src.shadowCastingMode, p + ": paylaşılan kaynak gölge düşürür (geçersiz kılma DeskGame'de)");
                listed.Add(r);
            }
            var body = room.Find("Settings cabinet/Rev6_K9_kok/GLB_kok/k9_dolap_govde");
            foreach (var r in body.GetComponentsInChildren<MeshRenderer>(true).Where(x => !listed.Contains(x)))
            {
                var src = (MeshRenderer)UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(r);
                Assert.IsNotNull(src, r.name + ": prefab kaynağı");
                Assert.AreEqual(src.shadowCastingMode, r.shadowCastingMode, r.name + ": listede olmayan düğümün gölge kipi kaynağınki");
            }
        }

        /// <summary>
        /// Ek 4 · E4 adım 12ab (adim_4 Bulgu 4 ve Düzeltmeler 2'nin devri; plan §13 12a "tokenlar ↔ sahne eşitlik testleri"): son şalter
        /// (<c>Shell/Last switch</c>) ve ANA HAT (<c>Shell/Main line</c>) tokenlarıyla aynı. Uzunluklar ± 1 mm, katsayılar ± 1e-4:
        /// <c>ShiftSwitch</c> (kapak ölçeği = <c>coverOpenDeg</c> / 115, kayma, kapak yarıçapı, kolun dinlenme ve kayma y'si = <c>leverYM</c>),
        /// çarpıştırıcı, Hover, lamba ışığı (gölgesiz), tabela (merkez, ön yüz, boy) ve <c>LastSwitchPlate</c>'in punto/rect oranları,
        /// ANA HAT etiketi, kelepçe y'si, kanalın düşey ekseni ve mesh'i (tokendaki noktalardan kurulan boruyla köşe köşe aynı, ≤ 0,1 mm),
        /// GLB'nin kanal ağzı (Node-32) kapalı, kanalın ilk noktası contanın (Node-31) y aralığında ve ilk teğeti düşey, tabelanın x aralığında
        /// kanalın üst yüzü tabelanın alt kenarının altında.
        /// </summary>
        [Test]
        public void Scene_E4_LastSwitchAndMainLine_MatchTokens()
        {
            RequireScene();
            const float Coef = 1e-4f;
            const string M = "lastSwitch.model.";
            var ls = T("Shell/Last switch");
            var sw = ls.GetComponent<ShiftSwitch>();
            Assert.IsNotNull(sw, "ShiftSwitch");
            var so = new UnityEditor.SerializedObject(sw);
            Assert.AreEqual((float)At(M + "coverOpenDeg") / 115f, sw.CoverModelScale, Coef, "kapak ölçeği = coverOpenDeg / 115");
            Assert.AreEqual((float)At(M + "leverSlideM"), sw.LeverSlideM, PosTol, "leverSlideM");
            Assert.AreEqual((float)At(M + "coverRadiusM"), so.FindProperty("coverRadiusM").floatValue, PosTol, "coverRadiusM");
            var leverY = At(M + "leverYM");
            var rest = so.FindProperty("leverRestLocal").vector3Value;
            var axis = so.FindProperty("leverSlideAxis").vector3Value.normalized;
            Assert.AreEqual((float)leverY[0], rest.y, PosTol, "kolun dinlenme y'si");
            Assert.AreEqual((float)leverY[1], (rest + axis * sw.LeverSlideM).y, PosTol, "kolun kayma sonu y'si");

            var bc = ls.GetComponent<BoxCollider>();
            Assert.Less(Vector3.Distance(V3(M + "collider.center"), bc.center), PosTol, "çarpıştırıcı merkezi");
            Assert.Less(Vector3.Distance(V3(M + "collider.size"), bc.size), PosTol, "çarpıştırıcı boyu");
            Assert.Less(Vector3.Distance(V3(M + "hoverLocal"), ls.InverseTransformPoint(ls.Find("LastSwitchEk3/Hover").position)), PosTol, "Hover");

            var lamp = ls.Find("LastSwitchEk3/Lamba ışığı").GetComponent<Light>();
            Assert.AreEqual((float)At(M + "lampLight.urpIntensity"), lamp.intensity, Coef, "lamba ışığı intensity");
            Assert.AreEqual((float)At(M + "lampLight.rangeM"), lamp.range, PosTol, "lamba ışığı range");
            Assert.Less(Vector3.Distance(V3(M + "lampLight.localPos"), ls.InverseTransformPoint(lamp.transform.position)), PosTol, "lamba ışığı yeri");
            Assert.IsFalse((bool)At(M + "lampLight.shadows"));
            Assert.AreEqual(LightShadows.None, lamp.shadows, "lamba ışığı gölgesiz");

            var tabela = ls.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name == "tabela");
            var tb = Aabb(tabela.GetComponent<MeshFilter>().sharedMesh.vertices.Select(v => ls.InverseTransformPoint(tabela.transform.TransformPoint(v))));
            var tc = V3(M + "tabela.centerLocal");
            Assert.AreEqual(tc.x, tb.center.x, PosTol, "tabela merkez x");
            Assert.AreEqual(tc.y, tb.center.y, PosTol, "tabela merkez y");
            Assert.AreEqual(tc.z, tb.min.z, PosTol, "tabelanın ön yüzü");
            Assert.AreEqual((float)At(M + "tabela.sizeM")[0], tb.size.x, PosTol, "tabela eni");
            Assert.AreEqual((float)At(M + "tabela.sizeM")[1], tb.size.y, PosTol, "tabela boyu");
            var plate = ls.GetComponent<LastSwitchPlate>();
            Assert.AreEqual((float)At(M + "tabela.fontPerPx"), plate.FontPerPx, 1e-6f, "fontPerPx");
            Assert.AreEqual((float)At(M + "tabela.rectPerPx"), plate.RectPerPx, 1e-7f, "rectPerPx");

            const string H = "layout3d.anaHat.";
            var main = T("Shell/Main line");
            var label = main.Find("Etiket");
            Assert.Less(Vector3.Distance(V3(H + "label.center"), label.position), PosTol, "ANA HAT etiketinin merkezi");
            Assert.Less(Vector3.Distance(V3(H + "label.sizeM"), Vector3.Scale(label.GetComponent<MeshFilter>().sharedMesh.bounds.size, label.lossyScale)), PosTol, "etiketin boyu");
            Assert.AreEqual((float)At(H + "clamp.y"), main.Find("Kelepçe").GetComponent<MeshRenderer>().bounds.center.y, PosTol, "kelepçe y");

            var conduit = main.Find("Kanal");
            var cm = conduit.GetComponent<MeshFilter>().sharedMesh;
            var world = cm.vertices.Select(conduit.TransformPoint).ToArray();
            var pts = ((JArray)At(H + "conduit.points")).Select(p => new Vector3((float)p[0], (float)p[1], (float)p[2])).ToList();
            float axisX = (float)At(H + "conduit.axisX");
            var vertical = world.Where(w => w.y > pts[9].y).ToArray();
            Assert.Greater(vertical.Length, 0);
            Assert.AreEqual(axisX, vertical.Average(w => w.x), 0.003f, "kanalın düşey kısmı x = axisX");
            var tube = ConduitTube(pts, (float)At(H + "conduit.radiusM"), (float)At(H + "conduit.ringPitchM"));
            try
            {
                Assert.AreEqual(tube.vertexCount, cm.vertexCount, "kanal köşe sayısı tokendan kurulanla aynı");
                Assert.AreEqual(tube.triangles.Length, cm.triangles.Length, "kanal üçgen sayısı");
                var tv = tube.vertices;
                float worst = 0;
                for (int i = 0; i < tv.Length; i++) worst = Mathf.Max(worst, (tv[i] - world[i]).magnitude);
                Assert.LessOrEqual(worst, 0.0001f, "kanal mesh'i tokendaki noktalardan kurulan boruyla aynı (en büyük fark ≤ 0,1 mm)");
                var tu = tube.uv; var cu = cm.uv;
                float uvWorst = 0;
                for (int i = 0; i < tu.Length; i++) uvWorst = Mathf.Max(uvWorst, (tu[i] - cu[i]).magnitude);
                Assert.LessOrEqual(uvWorst, 1e-3f, "kanalın halka aralığı (UV) ringPitchM'den");
            }
            finally { Object.DestroyImmediate(tube); }

            var glb = ls.Find("LastSwitchEk3/GLB_kok/son_salter/Node-51/kutu");
            Assert.IsNotNull(glb, "GLB kutusu");
            Assert.IsFalse(glb.Find("Node-32").gameObject.activeSelf, "GLB'nin kanal ağzı (Node-32) kapalı (lastSwitch.model._conduitStub)");
            var seal = glb.Find("Node-31").GetComponent<Renderer>().bounds;
            Assert.That(pts[0].y, Is.InRange(seal.min.y, seal.max.y), "kanalın ilk noktası contanın (Node-31) y aralığında");
            Assert.GreaterOrEqual(Mathf.Abs((pts[1] - pts[0]).normalized.y), 0.99f, "kanalın ilk teğeti düşey");
            var plateBounds = tabela.bounds;
            float top = world.Where(w => w.x >= plateBounds.min.x && w.x <= plateBounds.max.x && w.y < plateBounds.max.y).Max(w => w.y);
            Assert.Less(top, plateBounds.min.y, "tabelanın x aralığında kanalın üstü tabelanın alt kenarının altında");
        }

        /// <summary>Ek 4 · E4 adım 12ab (plan §13 12a, adım 6a'nın kaydı): kafes lambasının ışığı (<c>DoorProp.lampIntensity</c>) =
        /// <c>layout3d.door.knockLampIntensity</c> (0,28).</summary>
        [Test]
        public void Scene_E4_KnockLampIntensity_MatchesToken()
        {
            RequireScene();
            var doors = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DoorProp>(true)).ToArray();
            Assert.AreEqual(1, doors.Length, "tek DoorProp");
            var so = new UnityEditor.SerializedObject(doors[0]);
            Assert.AreEqual((float)At("layout3d.door.knockLampIntensity"), so.FindProperty("lampIntensity").floatValue, 1e-4f, "kafes lambası");
        }

        /// <summary>ANA HAT kanalının borusu: noktalardan Catmull-Rom yolu (parça başına 16 örnek), 16 kenarlı halka, v = yol boyu / ringPitch, alt kapak
        /// (adım 4'ün <c>E4_4fix.Tube</c>'u ile aynı kurulum; sahnedeki mesh onunla üretildi).</summary>
        static Mesh ConduitTube(List<Vector3> pts, float r, float ringPitch)
        {
            const int samples = 16, sides = 16;
            var path = new List<Vector3>();
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector3 p0 = pts[Mathf.Max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(pts.Count - 1, i + 2)];
                for (int k = 0; k < samples; k++)
                {
                    float t = k / (float)samples, t2 = t * t, t3 = t2 * t;
                    path.Add(0.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3));
                }
            }
            path.Add(pts[pts.Count - 1]);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            Vector3 normal = Vector3.zero;
            float along = 0, vPerM = 1f / ringPitch;
            for (int i = 0; i < path.Count; i++)
            {
                var tan = (i == 0 ? path[1] - path[0] : i == path.Count - 1 ? path[i] - path[i - 1] : path[i + 1] - path[i - 1]).normalized;
                if (i == 0) normal = Vector3.Cross(tan, Mathf.Abs(tan.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                else { along += Vector3.Distance(path[i], path[i - 1]); normal = Vector3.ProjectOnPlane(normal, tan).normalized; }
                var bin = Vector3.Cross(tan, normal);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2;
                    v.Add(path[i] + (normal * Mathf.Cos(a) + bin * Mathf.Sin(a)) * r);
                    uv.Add(new Vector2(s / (float)sides, along * vPerM));
                }
            }
            int row = sides + 1;
            for (int i = 0; i < path.Count - 1; i++)
            for (int s = 0; s < sides; s++)
            {
                int a = i * row + s, b = a + row;
                tri.Add(a); tri.Add(a + 1); tri.Add(b + 1);
                tri.Add(a); tri.Add(b + 1); tri.Add(b);
            }
            int c = v.Count;
            v.Add(path[0]); uv.Add(new Vector2(0.5f, 0));
            int capStart = v.Count;
            for (int s = 0; s <= sides; s++) { v.Add(v[s]); uv.Add(new Vector2(s / (float)sides, 0)); }
            for (int s = 0; s < sides; s++) { tri.Add(c); tri.Add(capStart + s + 1); tri.Add(capStart + s); }
            var mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            return mesh;
        }

        /// <summary>
        /// Ek 4 · E4 3f: duvar borusu (<c>k9.wallPipe</c>) dolabın kökünde GLB_kok_boru'nun altında (yerel 0, Y180; k9_duvar_ve_boru varyantının
        /// örneği): düğüm 0 kapalı, kelepçeler y 2,12 ve 2,45 (üst kelepçe 11–16), boru dünyada x 1,534…1,558 ve K9 karesinde x ≈ 905 ± 6 px;
        /// köşe borusu (<c>layout3d.cornerPipe</c>) Shell/Corner pipe: adı SM_Wall değil, kökeni eksende ve zeminde, birim dönüşüm, mesh ve
        /// malzemeler (boru = e4k8_kose_boru, çark = kırmızı boya), ağın sınırı flanş, boru boyu ve çark merkezi tokendan. Ek 4 · E4 adım 12ab
        /// (SORU-3-B kalanı): borunun malzemesi e4k9_MAT29_boru'nun oda kopyası; özellikleri kaynağınkiyle aynı, yalnız taban rengi
        /// <c>layout3d.cornerPipe.pipeMaterial.color</c>.
        /// </summary>
        [Test]
        public void Scene_E4_WallPipeAndCornerPipe_MatchTokens()
        {
            RequireScene();
            var kok = T("Settings cabinet/Rev6_K9_kok/GLB_kok_boru");
            Assert.Less(kok.localPosition.magnitude, 1e-5f, "GLB_kok_boru yerel 0");
            Assert.Less(Quaternion.Angle(Quaternion.Euler(0, 180, 0), kok.localRotation), 0.01f, "GLB_kok_boru Y180");
            Assert.AreEqual(1, kok.childCount);
            var inst = kok.GetChild(0);
            Assert.AreEqual("Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Oda/k9_duvar_ve_boru.prefab", UnityEditor.PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(inst.gameObject));
            Assert.Less(inst.localPosition.magnitude + Quaternion.Angle(Quaternion.identity, inst.localRotation), 1e-4f, "örnek yerel 0");
            Assert.IsFalse(inst.Find("Node-0").gameObject.activeSelf, "düğüm 0 (duvar düzlemi) alınmaz");
            var clampY = At("k9.wallPipe.clampY");
            for (int i = 5; i <= 16; i++)
            {
                float want = i <= 10 ? (float)clampY[0] : (float)clampY[1];
                Assert.AreEqual(want, inst.Find("Node-" + i).position.y, PosTol, "kelepçe düğümü " + i);
            }
            var pipe = inst.Find("Node-1").GetComponent<Renderer>();
            var pb = Aabb(MeshCorners(pipe));
            Assert.AreEqual(1.534f, pb.min.x, 0.002f, "boru x (dolapla −304 mm)");
            Assert.AreEqual(1.558f, pb.max.x, 0.002f);
            var slot = Slot(SiginakPose.Cabinet);
            var go = new GameObject("K9 iz") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.enabled = false;
                cam.targetTexture = new RenderTexture(1920, 1080, 0) { hideFlags = HideFlags.HideAndDontSave };
                cam.fieldOfView = slot.fieldOfView;
                cam.nearClipPlane = Near(slot);
                go.transform.SetPositionAndRotation(slot.anchor.position, slot.anchor.rotation);
                var top = cam.WorldToScreenPoint(new Vector3(pb.center.x, 2.0f, pb.center.z));
                Assert.AreEqual((float)At("k9.wallPipe.k9Px"), top.x, (float)At("k9.wallPipe.k9PxTol"), "K9'da boru x ≈ 905 px");
                cam.targetTexture.Release();
                Object.DestroyImmediate(cam.targetTexture);
            }
            finally { Object.DestroyImmediate(go); }

            var cp = T("Shell/Corner pipe");
            StringAssert.DoesNotStartWith("SM_Wall", cp.name);
            var axis = At("layout3d.cornerPipe.axis");
            Assert.Less(Vector3.Distance(new Vector3((float)axis[0], 0, (float)axis[1]), cp.position), PosTol, "köken eksende, zeminde");
            Assert.Less(Quaternion.Angle(Quaternion.identity, cp.rotation), DegTol);
            Assert.Less((cp.lossyScale - Vector3.one).magnitude, 1e-5f);
            var mf = cp.GetComponent<MeshFilter>(); var mr = cp.GetComponent<MeshRenderer>();
            Assert.AreSame(Rev6Ek4RoomMeshes.LoadCornerPipe(), mf.sharedMesh);
            Assert.AreEqual(2, mf.sharedMesh.subMeshCount);
            CollectionAssert.AreEqual(new[] { Rev6Ek4RoomMeshes.CornerPipeMaterialPath, Rev6Ek4RoomMeshes.CornerPipeRedMaterialPath },
                mr.sharedMaterials.Select(UnityEditor.AssetDatabase.GetAssetPath).ToArray(), "malzemeler");
            Assert.AreEqual((string)At("layout3d.cornerPipe.wheel.color"), "#" + ColorUtility.ToHtmlStringRGB(mr.sharedMaterials[1].GetColor("_BaseColor")));
            var pm = mr.sharedMaterials[0];
            var src = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(Rev6Ek4RoomMeshes.CornerPipeSourceMaterialPath);
            Assert.AreEqual((string)At("layout3d.cornerPipe.pipeMaterial.color"), "#" + ColorUtility.ToHtmlStringRGB(pm.GetColor("_BaseColor")), "boru rengi tokendan");
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(pm.GetColor("_BaseColor")), ColorUtility.ToHtmlStringRGB(pm.GetColor("_Color")), "_Color = _BaseColor");
            Assert.AreSame(src.shader, pm.shader, "boru: kaynağın shader'ı");
            foreach (var f in new[] { "_Metallic", "_Smoothness", "_OcclusionStrength", "_EnvironmentReflections", "_SpecularHighlights" })
                Assert.AreEqual(src.GetFloat(f), pm.GetFloat(f), 1e-6f, "boru " + f + " kaynağınki");
            Assert.AreSame(src.GetTexture("_OcclusionMap"), pm.GetTexture("_OcclusionMap"), "boru örtme haritası kaynağınki");
            CollectionAssert.AreEquivalent(src.shaderKeywords, pm.shaderKeywords, "boru anahtar sözcükleri kaynağınki");
            var b = mf.sharedMesh.bounds;
            var yr = At("layout3d.cornerPipe.yRange");
            Assert.AreEqual((float)yr[0], b.min.y, 1e-4f, "zeminden");
            Assert.AreEqual((float)yr[1], b.max.y, 1e-4f, "kanalın alt yüzüne");
            float fr = (float)At("layout3d.cornerPipe.flange.diameter") / 2;
            Assert.AreEqual(fr, b.max.x, 1e-3f, "+x flanş");
            Assert.AreEqual(fr, b.max.z, 1e-3f, "+z flanş");
            var wheel = V3("layout3d.cornerPipe.wheel.pos") - cp.position;
            float wr = (float)At("layout3d.cornerPipe.wheel.diameter") / 2;
            Assert.Less(b.min.x, wheel.x - wr * 0.7f + 0.002f, "çark −x'e uzanır");
            Assert.Less(b.min.z, wheel.z - wr * 0.7f + 0.002f, "çark −z'ye uzanır");
        }

        // ================================================================== Ek 4 · E3 adım 1a ve 1c

        static readonly string[] DeletedE3_1a =
        {
            "CRT desk/CRT/CRT/CRTMonitor", "Shell/Pipe run", "Shell/Junction box", "Desk/Mug", "Shell/Freed board/CorkBoard/SM_Board",
            "Shell/Exposure panel/ExposureBoard/Frame/Beacon plate", "Desk/Teleprinter/Telex plate",
        };

        /// <summary>
        /// İFŞA örneğinden kaldırılan AlarmBoard çocukları: on hücreli eski şeridin hepsi (Step_0…5 E2'de renderer düzeyinde, Step_6…9
        /// Ek 4'ten önce GameObject düzeyinde kapalıydı; Ek4-S40 "ExposureBoard'un eski şerit hücreleri", 1abc düzeltmesi) ve gövde lambası.
        /// </summary>
        static readonly string[] OldExposureCells =
            { "Step_0", "Step_1", "Step_2", "Step_3", "Step_4", "Step_5", "Step_6", "Step_7", "Step_8", "Step_9", "Lamp" };

        /// <summary>Alt ağaçta kayıp (silinmiş nesneye giden; değeri null, örnek kimliği dolu) serileştirilmiş başvurular ve eksik betikler.</summary>
        static List<string> MissingRefs(Transform root)
        {
            var found = new List<string>();
            foreach (var c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null) { found.Add("eksik betik"); continue; }
                var p = new UnityEditor.SerializedObject(c).GetIterator();
                while (p.Next(true))
                    if (p.propertyType == UnityEditor.SerializedPropertyType.ObjectReference && p.objectReferenceValue == null && p.objectReferenceInstanceIDValue != 0)
                        found.Add(c.name + " · " + c.GetType().Name + " · " + p.propertyPath);
            }
            return found;
        }

        /// <summary>
        /// Ek 4 · E3 1a (Ek4-S33/S40): ölü CRTMonitor alt ağacı (Pekdata monitörü; cam kırıklarının mesh'leri paketle silinmişti, SiginakRoomTests'i
        /// kırıyordu) ve E2'de kapatılan eski nesneler sahnede yok. İFŞA (AlarmBoard.prefab örneği) eski şerit hücrelerini ve gövde lambasını
        /// kaldırılmış-GameObject geçersiz kılmasıyla bırakır; örneğin Rev3Model listeleri onlara gitmez (geçersiz kılmayla düşüldü) ve örnekte
        /// eksik başvuru yoktur. YZ ALARMI aynı prefab'ın örneği: listeleri ve hücreleri yerinde; prefab varlığı değişmedi.
        /// </summary>
        [Test]
        public void Scene_E3_1a_DeadObjectsDeleted()
        {
            RequireScene();
            foreach (var path in DeletedE3_1a) Assert.IsNull(Room().Find(path), path + " silindi");
            var leftovers = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .Where(t => t.name == "CRTMonitor" || t.name.StartsWith("screenShards") || t.name == "screenOFF" || t.name == "screenON").Select(t => t.name).ToList();
            Assert.IsEmpty(leftovers, "Pekdata monitörünün parçası kalmadı");
            var board = T("Shell/Exposure panel/ExposureBoard");
            foreach (var n in OldExposureCells) Assert.IsNull(board.Find("Body/" + n), "İFŞA Body/" + n + " kaldırıldı");
            var removed = UnityEditor.PrefabUtility.GetRemovedGameObjects(board.gameObject);
            CollectionAssert.AreEquivalent(OldExposureCells, removed.Select(r => r.assetGameObject.name), "İFŞA'nın kaldırılmış GameObject geçersiz kılmaları");
            var model = board.GetComponent<Rev3Model>();
            Assert.IsTrue(model.Parts.All(p => p != null) && model.Lights.All(l => l != null), "İFŞA Rev3Model listelerinde boş giriş yok");
            CollectionAssert.AreEquivalent(new[] { "Wheel0", "Wheel1" }, model.Parts.Select(p => p.name),
                "İFŞA parts: eski hücreler ve lamba geçersiz kılmayla düşüldü (kalan iki çark kapalı)");
            Assert.IsEmpty(model.Lights, "İFŞA lights: AlarmGlow lambayla gitti");
            var missing = MissingRefs(T("Shell/Exposure panel"));
            Assert.IsEmpty(missing, "İFŞA örneğinde eksik başvuru:\n" + string.Join("\n", missing));

            var alarm = T("Shell/Alarm panel/AlarmBoard");
            Assert.IsEmpty(UnityEditor.PrefabUtility.GetRemovedGameObjects(alarm.gameObject), "YZ ALARMI'nda kaldırılan nesne yok");
            var am = alarm.GetComponent<Rev3Model>();
            Assert.AreEqual(13, am.Parts.Length, "YZ ALARMI parts");
            Assert.IsTrue(am.Parts.All(p => p != null), "YZ ALARMI parts dolu");
            Assert.AreEqual(1, am.Lights.Length, "YZ ALARMI lights");
            Assert.IsNotNull(am.Lights[0], "YZ ALARMI AlarmGlow");
            foreach (var n in OldExposureCells) Assert.IsNotNull(alarm.Find("Body/" + n), "YZ ALARMI Body/" + n + " yerinde");
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(UnityEditor.PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(board.gameObject));
            foreach (var n in OldExposureCells) Assert.IsNotNull(asset.transform.Find("Body/" + n), "AlarmBoard.prefab'ın " + n + "'ı yerinde (prefab değişmedi)");
            Assert.AreEqual(13, asset.GetComponent<Rev3Model>().Parts.Length, "AlarmBoard.prefab parts 13");
        }

        /// <summary>
        /// Ek 4 · E3 1c (Ek4-S38): sol duvarın iç yüzü <c>layout3d.shell.leftWallX</c>'te (±1 mm; E2'de −2,196, en az 16 cm solda). Zemin ve tavan
        /// parçaları odanın z açıklığı (<c>layout3d.shell.stripZ</c>: ön duvar → arka duvar) boyunca x'te sol duvarın dış yüzünden
        /// (leftWallX − wallThicknessM) sağ duvarın iç yüzüne dek boşluksuz; ön duvar da öyle. KURTARILAN BÖLGELER çerçevesinin dış sol kenarı
        /// K1'de tasarımın u 35'inde (± 3 px; E2'de duvar yüzünden dolayı 54).
        /// </summary>
        [Test]
        public void Scene_E3_1c_LeftWallShellAndFreedFrame()
        {
            RequireScene();
            float xw = (float)At("layout3d.shell.leftWallX"), thick = (float)At("layout3d.shell.wallThicknessM");
            Assert.AreEqual(xw, LeftWallX(), 0.001f, "sol duvarın iç yüzü layout3d.shell.leftWallX");
            Assert.LessOrEqual(xw, -2.196f - 0.16f + 1e-4f, "Ek4-S38: E2'nin duvarından (−2,196) en az 16 cm solda");
            var sz = At("layout3d.shell.stripZ");
            float z0 = (float)sz[0], z1 = (float)sz[1], right = RightWallX(z0, z1);
            foreach (var (prefix, y, isWall) in new[] { ("Floor", 0f, false), ("Ceiling", 2.5f, false), ("Front wall", 0f, true) })
            {
                var parts = T("Shell").Cast<Transform>().Where(t => t.name.StartsWith(prefix)).Select(t => t.GetComponent<Renderer>())
                    .Where(r => r != null && r.enabled && r.gameObject.activeInHierarchy).Select(r => r.bounds)
                    .Where(b => isWall ? b.size.z < 0.01f : Mathf.Abs(b.center.y - y) < 0.01f && b.size.y < 0.01f).ToList();
                Assert.IsNotEmpty(parts, prefix);
                var samples = isWall ? new[] { 0.05f, 1.25f, 2.45f } : Enumerable.Range(0, 40).Select(i => z0 + 0.005f + i * (z1 - z0 - 0.01f) / 39).ToArray();
                foreach (var s in samples)
                {
                    float reach = xw - thick;
                    var spans = parts.Where(b => isWall ? b.min.y <= s && b.max.y >= s : b.min.z <= s && b.max.z >= s).Select(b => (lo: b.min.x, hi: b.max.x)).OrderBy(v => v.lo).ToList();
                    float covered = reach;
                    foreach (var (lo, hi) in spans) { if (lo > covered + 1e-3f) break; covered = Mathf.Max(covered, hi); }
                    bool ok = spans.Count > 0 && spans[0].lo <= reach + 1e-3f && covered >= right - 1e-3f;
                    Assert.IsTrue(ok, prefix + (isWall ? " y " : " z ") + s.ToString("0.000") + ": x " + reach.ToString("0.000") + "…" + right.ToString("0.000") +
                        " örtülmeli (örtülen " + (spans.Count > 0 ? spans[0].lo.ToString("0.000") : "-") + "…" + covered.ToString("0.000") + ")");
                }
            }
            var k1 = Rev6K1Camera.Make(Rig());
            Assert.IsNotNull(k1, "K1 yuvası");
            try
            {
                var box = PxBox(k1, MeshCorners(T("Shell/Freed board/Pano gövdesi").GetComponent<Renderer>()));
                Assert.AreEqual(35f, box.x0, 3f, "KURTARILAN BÖLGELER çerçevesinin dış sol kenarı K1'de u 35 ± 3 (tasarım; E2'de 54)");
            }
            finally { Rev6K1Camera.Release(k1); }
        }

        /// <summary>
        /// Ek 4 · E3 4b/4c (cevap Q2, Q3): harita pozu K23'e uydurulmuş <c>cameras.map</c> (tavanın altında; E3 düzende yeni yerdeki
        /// haritaya ortalandı, ek talimatlarla (10:46, 11:08) sayaç rafını ve tuş rayını da alacak kadar genişledi); harita pozunda sayaç plakaları kadrajın üst bandında
        /// (≥ 8 px içeride), Delta fişleri haritanın arka kenarının üstünde; rafın masadan taşan alt izi (1d D4) harita pozundan ve K1'den
        /// görünmez (180 nokta, raf ve masa renderer sınırlarıyla ışın). Harita tuvali, ön fiş, yaralı etiketi, seçim halkası ve taşıma gölgesi
        /// PostWorld katmanında (<c>map.paper.layer</c>); <see cref="MapPaperShade"/> haritanın bağında: üç örtü kendi tuvallerinin son çocuğu,
        /// düşüş haritada örtünün hemen altında, raycast kapalı, sahnede saydam; poz kazançları tokendan.
        /// </summary>
        [Test]
        public void Scene_E3Step4bc_MapPoseAndPostWorldPaper()
        {
            RequireScene();
            var slot = Slot(SiginakPose.Map);
            var pos = V3("cameras.map.pos");
            Assert.Less(Vector3.Distance(pos, slot.anchor.position), 1e-3f, "harita pozu konumu tokendan");
            Assert.Less(Vector3.Angle(slot.anchor.forward, V3("cameras.map.target") - pos), 0.05f, "harita pozu bakışı tokendan");
            Assert.AreEqual((float)At("cameras.map.fovV"), slot.fieldOfView, 1e-4f, "fovV tokendan");
            Assert.Less(pos.y, 2.5f, "kamera tavanın (y 2,5) altında");
            var cam = PoseCamera(SiginakPose.Map);
            var k1 = Rev6K1Camera.Make(Rig());
            var extra = new List<Camera>();
            try
            {
                // Plakalar harita pozunda: E3 4b'de kadrajın üstündeydi (tasarımın K23'ü); Ek 4 · E3 düzen ek talimatları (3 Aralık 10:46: “üst
                // raftaki sayaçlar ve adları gözükecek kadar harita kamerasını genişlet”; 11:08: “harita kamerasında hem sayaç plakası hem tuşların
                // olduğu plaka gözüksün”) ile kadrajın üst bandında, dört köşesi kadrajın ≥ 8 px içinde (Scene_E3Duzen_MapAndRacksCloser tuş
                // rayını ve okunurluğu da sınar)
                var bank = T("Desk/Counter bank").GetComponent<CounterBank>();
                var corners = new Vector3[4];
                for (int i = 0; i < bank.PlateCount; i++)
                {
                    bank.Plate((CounterBank.Slot)i).Plate.GetWorldCorners(corners);
                    foreach (var c in corners)
                    {
                        var q = cam.WorldToScreenPoint(c);
                        Assert.IsTrue(q.z > 0 && q.x >= 8 && q.x <= Rev6K1Camera.Width - 8 && q.y >= 8 && q.y <= Rev6K1Camera.Height - 8, "plaka " + i + " harita pozunda kadrajda: " + q.ToString("F1"));
                    }
                }
                // Delta fişleri (yalnız sayaç değişen vardiyada açık). E3 4b'de harita pozunda üst kenardaydılar (yazının merkezi ≤ 12 px
                // içeride; ölçek 1,65). Ek 4 · E3 düzen: raf öne geldi ve kâğıt ortalandı: fişler üst bantta, yazının merkezi kadrajda,
                // kâğıtları haritanın arka kenarının üstünde (haritayı örtmez). E3 4r: en iyi pozları yine harita pozu, ölçek 1,65 → 1,0695
                // (fişin dünyadaki ölçüsü 1.4'ünki; yazı ≈ 17 px, SiginakTextScan ≥ 14)
                var mapCanvas = T("Desk/MapMount").GetComponentsInChildren<Canvas>(true).Single(c => c.name == "SadeMapCanvas");
                var mcs = new Vector3[4];
                ((RectTransform)mapCanvas.transform).GetWorldCorners(mcs);
                float mapBackY = cam.WorldToScreenPoint((mcs[1] + mcs[2]) / 2).y;
                foreach (var d in T("Desk/Counter bank").GetComponentsInChildren<DeltaSlip>(true))
                    foreach (var r in d.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r.name == "Text") Assert.Less(cam.WorldToScreenPoint(r.bounds.center).y, Rev6K1Camera.Height, d.name + " yazısının merkezi harita pozunda kadrajda");
                        else foreach (var c in Corners(r.bounds)) Assert.Greater(cam.WorldToScreenPoint(c).y, mapBackY, d.name + "/" + r.name + " harita pozunda haritanın arka kenarının üstünde");
                    }
                // 1d D4 bekçisi: rafın masadan taşan izinin altı görünmez
                var blockers = new List<Bounds>();
                foreach (var r in T("Desk/Counter bank").GetComponentsInChildren<Renderer>(true)) if (!(r is ParticleSystemRenderer) && r.bounds.size.sqrMagnitude > 1e-12f) blockers.Add(r.bounds);
                foreach (var r in T("Desk/DeskModel").GetComponentsInChildren<Renderer>(true)) if (r.bounds.size.sqrMagnitude > 1e-12f) blockers.Add(r.bounds);
                // Ek 4 · E4 5f (Ek4-V56): harita (K23) ve K1'e K9 (poz 6), KLS (11), K6 (7) ve K8 (5) görünümleri eklendi
                foreach (var pose in new[] { SiginakPose.Cabinet, SiginakPose.LastSwitch, SiginakPose.ShiftClose, SiginakPose.Door }) { var pc = PoseCamera(pose); pc.name = pose.ToString(); extra.Add(pc); }
                foreach (var view in new[] { cam, k1 }.Concat(extra))
                {
                    int seen = 0; string first = null;
                    for (int i = 0; i < 15; i++)
                        for (int j = 0; j < 6; j++)
                            foreach (float y in new[] { 0.70f, 0.74f })
                            {
                                var p = new Vector3(Mathf.Lerp(-0.74f, 0.75f, i / 14f), y, Mathf.Lerp(1.69f, 1.86f, j / 5f));
                                if (!Rev6K1Camera.InFrame(view, p)) continue;
                                var from = view.transform.position; var ray = new Ray(from, (p - from).normalized); float dist = Vector3.Distance(from, p);
                                bool hidden = blockers.Any(b => b.IntersectRay(ray, out float h) && h < dist - 1e-3f);
                                if (!hidden) { seen++; first ??= p.ToString("F3"); }
                            }
                    Assert.AreEqual(0, seen, view.name + ": rafın masadan taşan alt izi görünüyor (" + first + ")");
                }
            }
            finally { Rev6K1Camera.Release(cam); Rev6K1Camera.Release(k1); foreach (var c in extra) Rev6K1Camera.Release(c); }

            // 4c: PostWorld katmanı ve örtüler
            int layer = (int)At("map.paper.layer");
            var mount = T("Desk/MapMount");
            foreach (var path in new[] { "SadeMapCanvas", "Front slip", "Team figure/Injured tag" })
                foreach (var t in mount.Find(path).GetComponentsInChildren<Transform>(true)) Assert.AreEqual(layer, t.gameObject.layer, path + "/" + t.name + " PostWorld");
            foreach (var path in new[] { "Team figure/Select ring", "Team figure/Carry shadow" }) Assert.AreEqual(layer, mount.Find(path).gameObject.layer, path);
            var shade = mount.GetComponent<MapPaperShade>();
            Assert.IsNotNull(shade, "MapPaperShade haritanın bağında");
            Assert.AreSame(Rig(), new UnityEditor.SerializedObject(shade).FindProperty("rig").objectReferenceValue, "rig bağlı");
            Assert.AreEqual(3, shade.Shades.Length, "harita, ön fiş, yaralı etiketi");
            foreach (var img in shade.Shades)
            {
                Assert.IsNotNull(img);
                Assert.AreEqual(img.transform.parent.childCount - 1, img.transform.GetSiblingIndex(), img.transform.parent.name + ": örtü son çocuk");
                Assert.IsFalse(img.raycastTarget, "örtü ışın almaz");
                Assert.AreEqual(0f, img.color.a, 1e-4f, "sahnede saydam (Edit modunda çalışmaz)");
                var rt = img.rectTransform;
                Assert.AreEqual(Vector2.zero, rt.anchorMin); Assert.AreEqual(Vector2.one, rt.anchorMax);
            }
            Assert.AreSame(mount.Find("SadeMapCanvas"), shade.Shades[0].transform.parent, "ilk örtü harita tuvalinde");
            Assert.IsNotNull(shade.FalloffImage, "düşük frekanslı düşüş");
            Assert.AreEqual(shade.Shades[0].transform.GetSiblingIndex() - 1, shade.FalloffImage.transform.GetSiblingIndex(), "düşüş örtünün hemen altında");
            Assert.AreEqual((string)At("map.paper.falloffSprite"), shade.FalloffImage.sprite.name);
            Assert.IsFalse(shade.FalloffImage.raycastTarget);
            foreach (SiginakPose pose in System.Enum.GetValues(typeof(SiginakPose)))
            {
                var tok = At("map.paper.poseShade." + pose) ?? At("map.paper.poseShade.default");
                var v = MapPaperShade.Of(pose);
                Assert.AreEqual((float)tok["gain"], v.x, 1e-4f, pose + " kazanç");
                Assert.AreEqual((float)tok["falloff"], v.y, 1e-4f, pose + " düşüş");
            }
        }

        /// <summary>
        /// Ek 4 · E4C C2b (Ek4-S122, cevap 2 (b)): haritanın lamba dairesi katmanı (<c>SadeMapCanvas/MapRoot/Liberation marks/Lamp</c>,
        /// RawImage) haritanın <see cref="MapPaperShade"/>'inin <c>lamp</c> alanında; sahnedeki kayıtlı alfası <c>map.paper.lampAlpha</c>
        /// (± 1e-3), <see cref="MapPaperShade.LampAlpha"/> da aynı değeri temadan okur (düzenleme kareleri ile Play aynı). Öbür örneklerde
        /// (olay tutanağı) bağ yok.
        /// </summary>
        [Test]
        public void Scene_E4CStepC2b_MapLampAlphaFromToken()
        {
            RequireScene();
            var mount = T("Desk/MapMount");
            var shade = mount.GetComponent<MapPaperShade>();
            Assert.IsNotNull(shade, "MapPaperShade haritanın bağında");
            var lamp = new UnityEditor.SerializedObject(shade).FindProperty("lamp").objectReferenceValue as UnityEngine.UI.RawImage;
            Assert.IsNotNull(lamp, "MapPaperShade.lamp bağlı");
            Assert.AreSame(mount.Find("SadeMapCanvas/MapRoot/Liberation marks/Lamp"), lamp.transform, "yol SadeMapCanvas/MapRoot/Liberation marks/Lamp");
            Assert.AreSame(lamp, shade.Lamp);
            var tok = At("map.paper.lampAlpha");
            Assert.IsNotNull(tok, "token map.paper.lampAlpha");
            Assert.AreEqual((float)tok, lamp.color.a, 1e-3f, "sahnedeki Lamp α = map.paper.lampAlpha");
            Assert.AreEqual((float)tok, MapPaperShade.LampAlpha, 1e-3f, "MapPaperShade.LampAlpha temadan");
            foreach (var other in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MapPaperShade>(true)).Where(m => m != shade))
                Assert.IsNull(other.Lamp, other.name + ": lamba bağı yalnız haritada");
        }

        /// <summary>Rig yuvasının ölçüm kamerası (<see cref="Rev6K1Camera.Make"/>'in herhangi bir poz için kopyası); <see cref="Rev6K1Camera.Release"/> siler.</summary>
        Camera PoseCamera(SiginakPose pose)
        {
            var s = Slot(pose);
            var sensor = new UnityEditor.SerializedObject(Rig()).FindProperty("sensorSizeMm").vector2Value;
            var go = new GameObject("E3 1d poz kamerası") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.targetTexture = new RenderTexture(Rev6K1Camera.Width, Rev6K1Camera.Height, 0) { hideFlags = HideFlags.HideAndDontSave };
            cam.usePhysicalProperties = true;
            cam.sensorSize = sensor;
            cam.gateFit = Camera.GateFitMode.Vertical;
            cam.focalLength = Camera.FieldOfViewToFocalLength(s.fieldOfView, sensor.y);
            cam.lensShift = new Vector2(0, s.lensShiftY);
            cam.nearClipPlane = Near(s);
            go.transform.SetPositionAndRotation(s.anchor.position, s.anchor.rotation);
            return cam;
        }

        /// <summary>K1'de sayaç rafının (CounterRack renderer sınırları ve altı plakanın köşeleri) en üst noktası, sol üst kökenli v (px).</summary>
        float RackTopV(Camera k1)
        {
            var bank = T("Desk/Counter bank");
            var pts = new List<Vector3>();
            foreach (var r in bank.Find("CounterRack").GetComponentsInChildren<Renderer>(false))
                if (r.enabled && r.bounds.size.sqrMagnitude > 1e-10f) pts.AddRange(Corners(r.bounds));
            var cb = bank.GetComponent<CounterBank>();
            var corners = new Vector3[4];
            for (int i = 0; i < cb.PlateCount; i++) { cb.Plate((CounterBank.Slot)i).Plate.GetWorldCorners(corners); pts.AddRange(corners); }
            return Rev6K1Camera.Height - pts.Max(p => Rev6K1Camera.ToScreen(k1, p).y);
        }

        /// <summary>
        /// Ek 4 · E3 1d (Q2 ve teyidi; K17, K77): sayaç rafı haritanın arkasında, harita yerinde ve boyunda. Rafın ön-alt kenarı
        /// <c>SadeMapCanvas</c>'ın arka kenarının ≥ 9 mm gerisinde (<c>layout3d.counterBank.mapClearM</c> 10 mm); rafın (ve plakaların)
        /// renderer sınırı lamba rafıyla kesişmez; K1'den ve harita pozundan tuvalin hiçbir noktasına (41 × 21 ızgara) giden ışın rafa
        /// değmez. Duvar kutuları: YZ ALARMI ve İFŞA kökleri E2 yerlerinden (1,078; 1,0565) <c>layout3d.k1.wallBoxLiftM</c> kadar yukarıda,
        /// tepe lambası İFŞA'yla birlikte (1,3155 + kaldırma); K1'de YZ ALARMI'nın ön yüzünün alt kenarı rafın en üst noktasının ≥ 4 px üstünde
        /// (İFŞA'nınki <c>Rev6ExposureWindowSceneTests.Board_K1_ClearOfRack_Step3a</c>'da). Ek 4 · E3 düzen: harita ve raf 7,92 cm öne geldi
        /// (pay aynı); kaldırma 0 (kutular kaldırmasız ≥ 4 px açık).
        /// </summary>
        [Test]
        public void Scene_Step1d_CounterBankBehindMap()
        {
            RequireScene();
            var bank = T("Desk/Counter bank");
            var body = bank.Find("CounterRack/Body").GetComponent<MeshFilter>();
            var lb = body.sharedMesh.bounds;
            var front = body.transform.TransformPoint(new Vector3(lb.center.x, lb.min.y, lb.min.z));
            var canvas = T("Desk/MapMount").GetComponentsInChildren<Canvas>(true).Single(c => c.name == "SadeMapCanvas");
            var mc = new Vector3[4];
            ((RectTransform)canvas.transform).GetWorldCorners(mc);
            float mapBack = mc.Max(c => c.z);
            Assert.GreaterOrEqual(front.z - mapBack, 0.009f, "rafın ön-alt kenarı (z " + front.z.ToString("F4") + ") harita tuvalinin arka kenarının (z " + mapBack.ToString("F4") + ") ≥ 9 mm gerisinde");
            Assert.AreEqual((float)At("layout3d.counterBank.mapClearM"), front.z - mapBack, 0.001f, "pay mapClearM (±1 mm)");

            var rackB = new List<Bounds>();
            foreach (var r in bank.GetComponentsInChildren<Renderer>(true))
                if (!(r is ParticleSystemRenderer) && r.bounds.size.sqrMagnitude > 1e-12f) rackB.Add(r.bounds);
            var cb = bank.GetComponent<CounterBank>();
            var pc = new Vector3[4];
            for (int i = 0; i < cb.PlateCount; i++) { cb.Plate((CounterBank.Slot)i).Plate.GetWorldCorners(pc); rackB.Add(Aabb(pc)); }
            var all = rackB.Aggregate((a, b) => { a.Encapsulate(b); return a; });
            var shelf = Aabb(Parts(T("Shell/Lamp shelf"), true).SelectMany(p => p.corners));
            Assert.IsFalse(all.Intersects(shelf), "raf " + all.min.ToString("F3") + "…" + all.max.ToString("F3") + " lamba rafıyla " + shelf.min.ToString("F3") + "…" + shelf.max.ToString("F3") + " kesişmez");
            Assert.IsNull(Clash(bank, T("Shell/Lamp shelf")), "raf ↔ lamba rafı (yönlü kutular)");

            // Haritanın hiçbir noktası raf tarafından örtülmez (K1 ve harita pozu)
            foreach (var pose in new[] { SiginakPose.Desk, SiginakPose.Map })
            {
                var cam = PoseCamera(pose);
                try
                {
                    var from = cam.transform.position;
                    int hidden = 0; string first = null;
                    for (int i = 0; i <= 40; i++)
                        for (int j = 0; j <= 20; j++)
                        {
                            var p = Vector3.Lerp(Vector3.Lerp(mc[0], mc[3], i / 40f), Vector3.Lerp(mc[1], mc[2], i / 40f), j / 20f);
                            var ray = new Ray(from, (p - from).normalized);
                            float dist = Vector3.Distance(from, p);
                            foreach (var b in rackB)
                                if (b.IntersectRay(ray, out float hit) && hit < dist - 1e-4f) { hidden++; first ??= p.ToString("F3"); break; }
                        }
                    Assert.AreEqual(0, hidden, pose + ": raf haritanın " + hidden + " noktasını örtüyor (ilki " + first + ")");
                }
                finally { Rev6K1Camera.Release(cam); }
            }

            // Duvar kutuları: E2 yeri + kaldırma. Ek 4 · E3 düzen: raf öne gelince kaldırmasız da ≥ 4 px kalıyor, kutular tasarım
            // yüksekliğinde (1d'de 22 mm)
            float lift = (float)At("layout3d.k1.wallBoxLiftM");
            Assert.AreEqual(0f, lift, 1e-4f, "E3 düzen: kutular tasarım yüksekliğinde (kaldırma 0)");
            Assert.AreEqual(1.078f + lift, T("Shell/Alarm panel").position.y, 1e-4f, "YZ ALARMI kökü y = E2 + kaldırma");
            Assert.AreEqual(1.0565f + lift, T("Shell/Exposure panel").position.y, 1e-4f, "İFŞA kökü y = E2 + kaldırma");
            Assert.AreEqual(1.3155f + lift, T("Shell/Exposure panel/ExposureBoard/Frame/Tepe lambası").position.y, 1e-4f, "tepe lambası İFŞA'yla birlikte");
            var k1 = Rev6K1Camera.Make(Rig());
            try
            {
                var ab = T("Shell/Alarm panel/AlarmBoard/Body").GetComponent<MeshRenderer>();
                float alarmLow = PxBox(k1, FaceCorners(ab, -0.0475f)).y1, rackTop = RackTopV(k1);
                Debug.Log($"[Rev6Ek4RoomLayoutTests] E3 1d: YZ ALARMI'nın alt kenarı v {alarmLow:0.0}, rafın üstü v {rackTop:0.0}, boşluk {rackTop - alarmLow:0.0} px");
                Assert.GreaterOrEqual(rackTop - alarmLow, 4f, "K1'de YZ ALARMI'nın alt kenarı (v " + alarmLow.ToString("0.0") + ") rafın üstünün (v " + rackTop.ToString("0.0") + ") ≥ 4 px üstünde");
            }
            finally { Rev6K1Camera.Release(k1); }
        }

        // ================================================================== Ek 4 · E3 adım 2 (CRT ayağın üstünde)

        /// <summary>Dünya ışını ↔ yönlü çarpıştırıcı kutusu (slab yöntemi); çarpmazsa +∞.</summary>
        static float RayBox(Ray ray, BoxCollider box)
        {
            var t = box.transform;
            Vector3 o = t.InverseTransformPoint(ray.origin), d = t.InverseTransformDirection(ray.direction);
            Vector3 lo = box.center - box.size / 2, hi = box.center + box.size / 2;
            float near = float.NegativeInfinity, far = float.PositiveInfinity;
            for (int i = 0; i < 3; i++)
            {
                if (Mathf.Abs(d[i]) < 1e-9f) { if (o[i] < lo[i] || o[i] > hi[i]) return float.PositiveInfinity; continue; }
                float a = (lo[i] - o[i]) / d[i], b = (hi[i] - o[i]) / d[i];
                near = Mathf.Max(near, Mathf.Min(a, b)); far = Mathf.Min(far, Mathf.Max(a, b));
            }
            if (near > far || far < 0) return float.PositiveInfinity;
            // yerel parametre dünya uzunluğuna (ölçekli dönüşümde yön boyu)
            var hit = t.TransformPoint(o + d * Mathf.Max(near, 0));
            return Vector3.Distance(ray.origin, hit);
        }

        /// <summary>Sahnedeki etkin bütün BoxCollider'lardan ışının ilk çarptığı (gerçek tıkın PhysicsRaycaster'ı gibi en yakın).</summary>
        BoxCollider FirstBox(Ray ray)
        {
            BoxCollider best = null; float bestD = float.PositiveInfinity;
            foreach (var b in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BoxCollider>(false)))
            {
                if (!b.enabled) continue;
                float d = RayBox(ray, b);
                if (d < bestD) { bestD = d; best = b; }
            }
            return best;
        }

        /// <summary>Yukarıdan aşağı ışının CRT masası ağına ilk değdiği yükseklik; değmezse NaN (Möller–Trumbore).</summary>
        static float TableTopAt(MeshFilter table, Vector3 world)
        {
            var m = table.sharedMesh; var v = m.vertices; var tri = m.triangles; var tf = table.transform;
            var o = world + Vector3.up * 0.5f; var dir = Vector3.down; float best = float.PositiveInfinity;
            for (int i = 0; i < tri.Length; i += 3)
            {
                Vector3 a = tf.TransformPoint(v[tri[i]]), b = tf.TransformPoint(v[tri[i + 1]]), c = tf.TransformPoint(v[tri[i + 2]]);
                Vector3 e1 = b - a, e2 = c - a, pv = Vector3.Cross(dir, e2); float det = Vector3.Dot(e1, pv);
                if (Mathf.Abs(det) < 1e-12f) continue;
                float inv = 1 / det; var tv = o - a; float u = Vector3.Dot(tv, pv) * inv; if (u < 0 || u > 1) continue;
                var qv = Vector3.Cross(tv, e1); float w = Vector3.Dot(dir, qv) * inv; if (w < 0 || u + w > 1) continue;
                float t = Vector3.Dot(e2, qv) * inv; if (t > 0 && t < best) best = t;
            }
            return float.IsPositiveInfinity(best) ? float.NaN : o.y - best;
        }

        static List<Vector3> WorldVerts(MeshFilter f) => f.sharedMesh.vertices.Select(x => f.transform.TransformPoint(x)).ToList();

        /// <summary>
        /// Ek 4 · E3 2 (Ek4-S44, geliştiricinin (c) cevabı; Q4, K35, K36, K39, K64–K66): ölçer cihazı (eski <c>Radio/SM_Device_1</c>)
        /// <c>CRT desk/CRT/Ayak</c>, dünya ölçeği <c>layout3d.crt.device.scale</c> (0,6); CRT modeli (<c>CRT desk/CRT/CRT</c>) dünya ölçeği
        /// <c>layout3d.crt.scale</c>, kök 1. Ayağın tabanının dört köşesi CRT masasının üst yüzünde (0,76 ± 2 mm; yükseltiye ya da boşluğa
        /// değil); telsiz tabanı arka yükseltinin üstünde (0,87 ± 2 mm). Tıklama: K1 kamerasından CRT ekranının ortasına ve camın dört köşesine
        /// (içeriden) ve ayağın önüne giden ışının ilk kutusu CRT kökününkü (<see cref="DeskTarget"/>), telsizinki değil; K5a'dan telsizin görünen
        /// yüzüne giden ışın telsizin kutusuna çarpar; telsiz kutusu telsizin bütün köşelerini sarar ve CRT grubunun (CRT + ayak) hiçbir
        /// köşesini içine almaz; CRT kökünün iki kutusu (CRT, ayak) ikisinin köşelerini sarar. Pozlar: K5a ve CrtDive
        /// ekranın yerelinde E2'deki yerlerinde (K5a <c>cameras.K5a.screenLocalPos</c>, z işareti ters; CrtDive ekranın 0,2 birim önünde),
        /// bakışları ekranın normaline paralel. Cam: <c>crtScreen.mat</c> taban siyah, pürüzsüzlük 0, parlama ve yansıma kapalı, ışıma
        /// <c>colors.crt.screenBase</c> (doğrusal saklanır). K1: telsizin sol ucu gövdenin sol kenarından ≥ 2 px sağda.
        /// <para>Ek 4 · E3 düzen (geliştiricinin 3 Aralık talimatı “CRT eski yerinde, yalnız altına cihaz gelince yükselsin”; “telsiz yalnız
        /// aşağı insin”; “masanın yükseltisini sil”): kök CRT masası yerelinde CrtSpot (−0,24; 0,76; 0,07), dönüşsüz (yaw masa); CRT modeli yerel
        /// (−0,007 × s; ayağın üstü; −0,095 × s), ölçek <c>layout3d.crt.scale</c> (1); ayağın gövde önü CRT'nin önüyle aynı düzlemde, yanal
        /// ortası CRT'nin ortasında (± 1 mm); telsizin tabanı ve ortasının altı CRT masasının üst yüzünde (0,76 ± 2 mm; yükselti yok).
        /// 2. adımın "K1'de gövdenin sol kenarı tasarımın u 1682'sinde" savı kalktı (CRT E2 yerinde, geliştirici kararı).</para>
        /// </summary>
        [Test]
        public void Scene_Step2_CrtOnStand()
        {
            RequireScene();
            var root = T("CRT desk/CRT"); var model = T("CRT desk/CRT/CRT"); var stand = T("CRT desk/CRT/Ayak"); var radio = T("CRT desk/Radio");
            float s = (float)At("layout3d.crt.scale"), ds = (float)At("layout3d.crt.device.scale");
            Assert.That(ds, Is.InRange(0.55f, 0.65f), "K64: ayak × 0,6 ± 0,05");
            Assert.AreEqual(1f, s, 1e-6f, "E3 düzen: CRT E2'deki boyunda (ölçek 1; 2. adımda 0,8975)");
            // E3 düzen: kök E2 yerinde (CrtSpot), model E2'deki x, z'sinde ve ayağın üstünde
            Assert.Less(Vector3.Distance(new Vector3(-0.24f, 0.76f, 0.07f), root.localPosition), 0.001f, "CRT kökü CrtSpot'ta: " + root.localPosition.ToString("F4"));
            Assert.Less(Quaternion.Angle(Quaternion.identity, root.localRotation), 0.1f, "CRT kökü masayla aynı yaw'da");
            Assert.AreEqual(-0.007f * s, model.localPosition.x, 0.001f, "CRT modeli yerel x (E2)");
            Assert.AreEqual(-0.095f * s, model.localPosition.z, 0.001f, "CRT modeli yerel z (E2)");
            Assert.AreEqual(1f, root.lossyScale.x, 1e-4f, "kök ölçeği 1 (DeskTarget kutusu metre)");
            foreach (var (t, want, what) in new[] { (model, s, "CRT modeli"), (stand, ds, "ayak") })
                for (int i = 0; i < 3; i++) Assert.AreEqual(want, t.lossyScale[i], 1e-4f, what + " dünya ölçeği " + t.lossyScale.ToString("F4"));
            Assert.IsNull(radio.Find("SM_Device_1"), "ölçer cihazı telsiz kökünde değil");

            // ayak CRT masasının üst yüzünde, telsiz yükseltide
            var table = T("CRT desk/CrtTable/Body").GetComponent<MeshFilter>();
            var standMesh = stand.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == "SM_Device_1_LOD0");
            // gövde kutusu: ön yüz yerel x −0,124 (öndeki fiş ve düğmeler hariç), arka 0,169, genişlik ± 0,333
            foreach (var c in new[] { new Vector3(-0.124f, 0, -0.333f), new Vector3(-0.124f, 0, 0.333f), new Vector3(0.169f, 0, -0.333f), new Vector3(0.169f, 0, 0.333f) })
            {
                var w = standMesh.transform.TransformPoint(c);
                float top = TableTopAt(table, w);
                Assert.IsFalse(float.IsNaN(top), "ayağın köşesi " + w.ToString("F3") + " masanın üstünde değil");
                Assert.AreEqual(0.76f, top, 0.002f, "ayağın köşesi " + w.ToString("F3") + " CRT masasının üst yüzünde (yükselti değil)");
                Assert.AreEqual(top, w.y, 0.002f, "ayağın tabanı masaya oturuyor");
            }
            var radioMesh = radio.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == "SM_Radio_LOD0");
            var rv = WorldVerts(radioMesh);
            float radioBase = rv.Min(p => p.y);
            var rb = Aabb(rv); var under = new Vector3(rb.center.x, radioBase, rb.center.z);
            // E3 düzen: yükselti silindi, telsiz masaya indi (2. adımda yükseltinin üstünde, 0,87)
            Assert.AreEqual(0.76f, TableTopAt(table, under), 0.002f, "telsizin ortasının altı CRT masasının üst yüzü (yükselti yok)");
            Assert.AreEqual(0.76f, radioBase, 0.002f, "telsizin tabanı CRT masasının üst yüzünde");
            // ayak CRT'nin altında: gövde önü CRT'nin önüyle aynı düzlemde, yanal ortası CRT'nin ortasında; CRT'nin tabanı ayağın üstünde
            var tvLocal = Aabb(model.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == "SM_TV_2_LOD0").sharedMesh.vertices
                .Select(v => root.InverseTransformPoint(model.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == "SM_TV_2_LOD0").transform.TransformPoint(v))));
            Assert.AreEqual(tvLocal.min.z, stand.localPosition.z - 0.124f * ds, 0.001f, "ayağın gövde önü CRT'nin önüyle aynı düzlemde");
            Assert.AreEqual(tvLocal.center.x, stand.localPosition.x, 0.001f, "ayak CRT'nin ortasında");
            Assert.AreEqual(standMesh.sharedMesh.bounds.max.y * ds, tvLocal.min.y, 0.002f, "CRT tabanı ayağın üstünde");

            // tıklama kutuları
            var crtBoxes = root.GetComponents<BoxCollider>(); var radioBox = radio.GetComponent<BoxCollider>();
            Assert.AreEqual(2, crtBoxes.Length, "CRT kökünde iki kutu: CRT ve ayak (tek kutu telsizin görünen yüzünü örtüyordu)"); Assert.IsNotNull(radioBox);
            Assert.IsNotNull(root.GetComponent<DeskTarget>()); Assert.IsNotNull(radio.GetComponent<DeskTarget>());
            var k1 = Slot(SiginakPose.Desk).anchor.position;
            var center = T("CRT desk/CRT/CRT/Body/ScreenCenter");
            var screen = T("CRT desk/CRT/CRT/Body/Screen").GetComponent<MeshFilter>();
            var sb = screen.sharedMesh.bounds;
            var aims = new List<Vector3> { center.position };
            foreach (var sx in new[] { -1f, 1f }) foreach (var sy in new[] { -1f, 1f })
                aims.Add(screen.transform.TransformPoint(sb.center + new Vector3(sx * (sb.extents.x - 0.02f), sy * (sb.extents.y - 0.02f), -sb.extents.z)));
            aims.Add(standMesh.transform.TransformPoint(new Vector3(-0.124f, 0.09f, 0.2f)));   // ayağın önü (A ölçeri)
            foreach (var aim in aims)
            {
                var hit = FirstBox(new Ray(k1, (aim - k1).normalized));
                Assert.IsTrue(hit != null && hit.gameObject == root.gameObject, "K1'den " + aim.ToString("F3") + "'e giden ışının ilk kutusu " + (hit != null ? hit.name : "yok") + " (CRT olmalı)");
            }
            // K5a'da (telsiz CRT'nin sağ arkasında görünür) telsizin ön yüzünün sağ üst kısmına giden ışın telsizin kutusuna çarpar
            var k5Pos = T("Poses/K5a").position;
            var radioAim = radio.TransformPoint(radioBox.center + Vector3.Scale(radioBox.size, new Vector3(0.35f, 0.2f, -0.5f)));
            var radioHit = FirstBox(new Ray(k5Pos, (radioAim - k5Pos).normalized));
            Assert.AreSame(radioBox, radioHit, "K5a'dan telsizin görünen yüzüne giden ışının ilk kutusu " + (radioHit != null ? radioHit.name : "yok") + " (telsiz olmalı)");
            bool Inside(BoxCollider b, Vector3 w, float pad)
            {
                var l = b.transform.InverseTransformPoint(w); var lo = b.center - b.size / 2 - Vector3.one * pad; var hi = b.center + b.size / 2 + Vector3.one * pad;
                return l.x >= lo.x && l.y >= lo.y && l.z >= lo.z && l.x <= hi.x && l.y <= hi.y && l.z <= hi.z;
            }
            Assert.AreEqual(0, rv.Count(p => !Inside(radioBox, p, 0.001f)), "telsiz kutusu telsizi sarar");
            var tvMesh = model.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == "SM_TV_2_LOD0");
            var group = WorldVerts(tvMesh).Concat(WorldVerts(standMesh)).ToList();
            Assert.AreEqual(0, group.Count(p => Inside(radioBox, p, 0)), "telsiz kutusunda CRT ya da ayak köşesi yok");
            Assert.AreEqual(0, group.Count(p => !crtBoxes.Any(b => Inside(b, p, 0.001f))), "CRT kökünün kutuları CRT'yi ve ayağı sarar");
            var rs = radioBox.size; var rbl = Aabb(rv.Select(p => radio.InverseTransformPoint(p))).size;
            Assert.Less((rs - rbl).magnitude, 0.02f, "telsiz kutusu telsize uydurulmuş (fazlası ≤ 2 cm): " + rs.ToString("F3") + " ↔ " + rbl.ToString("F3"));

            // ekran yerelindeki pozlar (E2'deki yerleri; uzaklık × ölçek dünyada)
            var k5 = (JArray)At("cameras.K5a.screenLocalPos");
            var k5a = T("Poses/K5a"); var dive = T("Poses/CrtDive");
            var lk5 = center.InverseTransformPoint(k5a.position);
            Assert.Less(Vector3.Distance(new Vector3((float)k5[0], (float)k5[1], -(float)k5[2]), lk5), 0.001f, "K5a ekran yerelinde " + lk5.ToString("F4"));
            var ldv = center.InverseTransformPoint(dive.position);
            Assert.Less(Vector3.Distance(new Vector3(0, 0, -0.2f), ldv), 0.001f, "CrtDive ekranın 0,2 birim önünde: " + ldv.ToString("F4"));
            Assert.Less(Vector3.Angle(center.forward, dive.forward), 0.1f, "CrtDive ekrana dik bakar");
            Assert.Less(Vector3.Angle(Vector3.ProjectOnPlane(center.forward, Vector3.up), Vector3.ProjectOnPlane(k5a.forward, Vector3.up)), 0.1f, "K5a ekranın normaline paralel");
            Assert.AreEqual(s, Vector3.Distance(center.position, dive.position) / 0.2f, 1e-3f, "CrtDive'ın uzaklığı × ölçek");

            // ekran camı
            var glass = screen.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.AreEqual("crtScreen", glass.name);
            Assert.IsTrue(ColorUtility.TryParseHtmlString((string)At("colors.crt.screenBase"), out var em));
            // HDR ışıma doğrusal saklanır (malzeme olduğu gibi okur): #011208'in doğrusal karşılığı ≈ (0,0003; 0,0060; 0,0024)
            var got = glass.GetColor("_EmissionColor"); var lin = em.linear;
            Assert.Less(Mathf.Abs(got.r - lin.r) + Mathf.Abs(got.g - lin.g) + Mathf.Abs(got.b - lin.b), 2e-4f, "ışıma colors.crt.screenBase (doğrusal): " + got);
            Assert.IsTrue(glass.IsKeywordEnabled("_EMISSION"), "ışıma açık");
            var baseColor = glass.GetColor("_BaseColor");
            Assert.Less(baseColor.r + baseColor.g + baseColor.b, 1e-4f, "taban siyah");
            Assert.AreEqual(0f, glass.GetFloat("_Smoothness"), 1e-5f);
            Assert.AreEqual(0f, glass.GetFloat("_SpecularHighlights"), 1e-5f);
            Assert.AreEqual(0f, glass.GetFloat("_EnvironmentReflections"), 1e-5f);
            Assert.IsTrue(glass.IsKeywordEnabled("_SPECULARHIGHLIGHTS_OFF") && glass.IsKeywordEnabled("_ENVIRONMENTREFLECTIONS_OFF"), "parlama ve yansıma anahtarları");

            // K1: 2. adımın "gövdenin sol kenarı tasarımın u 1682'sinde" savı E3 düzende kalktı (CRT E2 yerinde; ölçüm günlükte)
            var cam = Rev6K1Camera.Make(Rig());
            try
            {
                float left = WorldVerts(tvMesh).Min(p => Rev6K1Camera.ToScreen(cam, p).x);
                Debug.Log("[Rev6Ek4RoomLayoutTests] E3 düzen: K1'de CRT gövdesinin sol kenarı u " + left.ToString("0.0") + " (tasarım 1682)");
                // Düzeltme (doğrulayıcının 2. bulgusu): telsiz CRT'nin arkasında; sol ucu K1'de gövdenin solundan görünmez (x 0,108'de u −4 px,
                // ≈ 3 × 95 px'lik açık şeritti; x 0,128'de +8 px)
                float radioLeft = rv.Min(p => Rev6K1Camera.ToScreen(cam, p).x);
                Assert.GreaterOrEqual(radioLeft, left + 2f, "K1'de telsizin sol ucu (u " + radioLeft.ToString("0.0") + ") CRT gövdesinin (u " + left.ToString("0.0") + ") solundan görünüyor");
            }
            finally { Rev6K1Camera.Release(cam); }
        }

        // ================================================================== Ek 4 · E3 düzen (geliştiricinin 3 Aralık 2026 talimatı)

        /// <summary>
        /// Ek 4 · E3 düzen (“haritayı alt rafa yaklaştır, üst rafı da aynı şekilde haritaya yaklaştır, harita kamerasını ona göre harita
        /// ortalanacak şekilde düzenle”): haritanın (<c>SadeMapCanvas</c>) ön kenarı anahtar rayının (renderer sınırı) arka kenarının
        /// <c>layout3d.mapMount.railClearM</c> gerisinde (± 1 mm), boyu aynı (1,2 × 0,675 m); sayaç rafı haritayla aynı Δz kadar öne geldi
        /// (adım 4'e dek harita z 1,3175, raf 0,1025). Harita pozu: kamera tavanın altında, x 0, yaw 0; kâğıdın yan payları eşit (± 1 px),
        /// dört köşesi kadrajın içinde. Ek talimatlar (10:46 “üst raftaki sayaçlar ve adları gözükecek kadar harita kamerasını genişlet”;
        /// 11:08 “harita kamerasında hem sayaç plakası hem tuşların olduğu plaka gözüksün”): eğim düzenin (4b'nin) 54,047°'si, yalnız fovV
        /// büyüdü; altı plaka kadrajın üstten ve yanlardan ≥ 15 px içinde ve kâğıdın üstünde, tuş rayının bütün renderer'ları yanlardan
        /// ≥ 15 px, alttan ≥ 71 px (HUD şeridinin üstü) içinde; plaka, sayaç ve tuş yazıları harita pozunda ≥ 14 px (SiginakTextScan).
        /// "Kâğıt dikeyde ortalı" savı ek talimatla kalktı. Silgi ve talaş kâğıdın
        /// önündeki masada (rayın sağında, şalterin solunda); haritanın örtücüleri (daktilo, kalem) yeni yerde. duzen2 düzeltmesi: rayın
        /// harita pozundan örttüğü ön bant (ışın taraması) <c>space.mapGen.occluderRail</c>'in içinde ve ondan en çok 8 px dar.
        /// </summary>
        [Test]
        public void Scene_E3Duzen_MapAndRacksCloser()
        {
            RequireScene();
            var mount = T("Desk/MapMount");
            var canvas = mount.GetComponentsInChildren<Canvas>(true).Single(c => c.name == "SadeMapCanvas");
            var mc = new Vector3[4];
            ((RectTransform)canvas.transform).GetWorldCorners(mc);
            float front = mc.Min(c => c.z), back = mc.Max(c => c.z), paperY = mc[0].y;
            Assert.AreEqual(0.675f, back - front, 1e-4f, "haritanın derinliği aynı");
            Assert.AreEqual(1.2f, mc.Max(c => c.x) - mc.Min(c => c.x), 1e-4f, "haritanın genişliği aynı");
            Bounds rail = default; bool any = false;
            foreach (var r in T("Desk/Key rail").GetComponentsInChildren<Renderer>(false))
                if (r.enabled) { if (!any) { rail = r.bounds; any = true; } else rail.Encapsulate(r.bounds); }
            Assert.AreEqual((float)At("layout3d.mapMount.railClearM"), front - rail.max.z, 0.001f,
                "haritanın ön kenarı (z " + front.ToString("F4") + ") rayın arka kenarının (z " + rail.max.z.ToString("F4") + ") railClearM gerisinde");
            float dMap = mount.position.z - 1.3175f, dBank = T("Desk/Counter bank").position.z - 0.1025f;
            Assert.AreEqual(dMap, dBank, 1e-4f, "sayaç rafı haritayla aynı Δz kadar öne geldi (harita " + dMap.ToString("F4") + ", raf " + dBank.ToString("F4") + ")");
            Assert.Less(dMap, -0.05f, "harita öne geldi");

            var slot = Slot(SiginakPose.Map);
            // Ek talimat 3 (11:08): kamera düzenin konumunda ve bakışında (eğim 4b'nin 54,047°'si; ek talimatın ara çözümleri 51,13° / 51,02°
            // kalktı), yalnız fovV büyür; x 0, yaw 0 (harita yatayda ortada)
            Assert.AreEqual(54.047f, slot.anchor.eulerAngles.x, 0.05f, "harita pozunun eğimi (4b)");
            Assert.AreEqual(0f, slot.anchor.position.x, 1e-4f, "kamera ortada (x 0)");
            Assert.AreEqual(0f, Mathf.DeltaAngle(0, slot.anchor.eulerAngles.y), 0.01f, "yaw 0");
            Assert.Less(slot.anchor.position.y, 2.5f, "kamera tavanın altında");
            var cam = PoseCamera(SiginakPose.Map);
            try
            {
                float H = Rev6K1Camera.Height, W = Rev6K1Camera.Width;
                float vBack = H - cam.WorldToScreenPoint((mc[1] + mc[2]) / 2).y, vFront = H - cam.WorldToScreenPoint((mc[0] + mc[3]) / 2).y;
                var px = mc.Select(c => cam.WorldToScreenPoint(c)).ToArray();
                float left = px.Min(p => p.x), right = px.Max(p => p.x);
                Assert.AreEqual(left, W - right, 1f, "kâğıdın yan payları eşit: " + left.ToString("0.0") + " / " + (W - right).ToString("0.0"));
                foreach (var p in px) Assert.IsTrue(p.x >= 15 && p.x <= W - 15 && p.y >= 0 && p.y <= H && p.z > 0, "kâğıdın köşesi kadrajda: " + p.ToString("F1"));
                // Üstte sayaç rafının altı plakası (sayaç pencereleriyle): dört köşesi kadrajın üstten ve yanlardan ≥ 15 px içinde, kâğıdın
                // arka kenarının üstünde; plaka ve sayaç yazıları ≥ 14 px (SiginakTextScan)
                var bank = T("Desk/Counter bank").GetComponent<CounterBank>();
                var cams = new List<(string, Camera)> { ("Map", cam) };
                var pc = new Vector3[4]; float plateTop = float.MaxValue, plateBottom = float.MinValue;
                for (int i = 0; i < bank.PlateCount; i++)
                {
                    var plate = bank.Plate((CounterBank.Slot)i);
                    plate.Plate.GetWorldCorners(pc);
                    foreach (var c in pc)
                    {
                        var q = cam.WorldToScreenPoint(c);
                        Assert.IsTrue(q.z > 0 && q.x >= 15 && q.x <= W - 15 && H - q.y >= 15, plate.name + " kadrajın üstten ve yanlardan ≥ 15 px içinde: " + q.ToString("F1"));
                        plateTop = Mathf.Min(plateTop, H - q.y); plateBottom = Mathf.Max(plateBottom, H - q.y);
                    }
                    plate.Label.ForceMeshUpdate();
                    float labelPx = SiginakTextScan.MeasureWorld(plate.Label, cams, true, true).px;
                    Assert.GreaterOrEqual(labelPx, SiginakTextScan.Minimum, plate.name + " yazısı harita pozunda " + labelPx.ToString("0.0") + " px");
                }
                Assert.Less(plateBottom, vBack, "plakalar kâğıdın arka kenarının üstünde");
                foreach (var tmp in T("Desk/Counter bank/Face").GetComponentsInChildren<TMPro.TMP_Text>(false))
                {
                    tmp.ForceMeshUpdate();
                    float tpx = SiginakTextScan.MeasureWorld(tmp, cams, false, true).px;
                    Assert.GreaterOrEqual(tpx, SiginakTextScan.Minimum, tmp.transform.parent.name + "/" + tmp.name + " harita pozunda " + tpx.ToString("0.0") + " px");
                }
                // Altta tuş rayının plakası (SIĞINAK · KAPI · MASA tuşları ve yazıları): bütün renderer'larının köşeleri yanlardan ≥ 15 px,
                // alttan ≥ 71 px içinde (alt HUD şeridinin, 1021–1065, üstünde), kâğıdın ön kenarının altında; tuş yazıları ≥ 14 px
                float railTop = float.MaxValue;
                foreach (var r in T("Desk/Key rail").GetComponentsInChildren<Renderer>(false))
                {
                    if (!r.enabled) continue;
                    foreach (var c in Corners(r.bounds))
                    {
                        var q = cam.WorldToScreenPoint(c);
                        Assert.IsTrue(q.z > 0 && q.x >= 15 && q.x <= W - 15 && H - q.y <= H - 71, r.name + " (tuş rayı) kadrajda, HUD şeridinin üstünde: " + q.ToString("F1"));
                        railTop = Mathf.Min(railTop, H - q.y);
                    }
                }
                Assert.Greater(railTop, vFront - 40, "tuş rayı kâğıdın ön kenarının önünde (ray üstü v " + railTop.ToString("0.0") + ", kâğıt ön kenarı v " + vFront.ToString("0.0") + ")");
                int keys = 0;
                foreach (var tmp in T("Desk/Key rail").GetComponentsInChildren<TMPro.TMP_Text>(false))
                {
                    if (string.IsNullOrEmpty(tmp.text)) continue;
                    tmp.ForceMeshUpdate();
                    float tpx = SiginakTextScan.MeasureWorld(tmp, cams, true, true).px;
                    Assert.GreaterOrEqual(tpx, SiginakTextScan.Minimum, tmp.name + " '" + tmp.text + "' harita pozunda " + tpx.ToString("0.0") + " px");
                    keys++;
                }
                Assert.AreEqual(3, keys, "SIĞINAK · KAPI · MASA");
            }
            finally { Rev6K1Camera.Release(cam); }

            // Silgi ve talaş kâğıdın önündeki masada (kâğıdın içine düşüyorlardı; kâğıtta lejantın üstünde kalıyorlardı): ön kenarın önünde,
            // rayın sağında, vardiya şalterinin solunda, birbirine değmeden; kökleri masada (y 0,76)
            Bounds switchB = Aabb(Parts(T("Desk/Shift switch"), false).SelectMany(p => p.corners));
            var props = new List<Bounds>();
            foreach (var path in new[] { "Desk/Eraser", "Desk/Shavings" })
            {
                var b = Aabb(T(path).GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).SelectMany(WorldVerts));
                props.Add(b);
                Assert.AreEqual(0.76f, T(path).position.y, 1e-4f, path + " masada");
                Assert.LessOrEqual(b.max.z, front - 0.001f, path + " kâğıdın ön kenarının önünde (z " + b.max.z.ToString("F4") + ")");
                Assert.GreaterOrEqual(b.min.x, rail.max.x + 0.005f, path + " rayın sağında (x " + b.min.x.ToString("F4") + ")");
                Assert.LessOrEqual(b.max.x, switchB.min.x - 0.005f, path + " vardiya şalterinin solunda (x " + b.max.x.ToString("F4") + ")");
            }
            Assert.IsTrue(props[0].min.x > props[1].max.x + 0.005f || props[1].min.x > props[0].max.x + 0.005f, "silgi ile talaş arasında ≥ 5 mm");

            // Haritanın örtücüleri (space.mapGen.occluderTypewriter / occluderPencil; harita pikseli, y arkadan) yeni yerde: daktilonun izi
            // 1.4 değerinin (y 480) Δz kadar kaymışı, kâğıdın ön kenarına dek; kalemin kâğıt üstündeki iki ucu kalem örtücüsünün içinde
            float mapPx = 1920f / 1.2f, dy = (mount.position.z - 1.3175f) * mapPx;
            Assert.AreEqual(480 + dy, (float)At("space.mapGen.occluderTypewriter")[1] , 1f, "daktilo örtücüsünün üst kenarı haritayla kaydı");
            Assert.AreEqual(1080f, (float)At("space.mapGen.occluderTypewriter")[1] + (float)At("space.mapGen.occluderTypewriter")[3], 0.5f, "daktilo örtücüsü kâğıdın ön kenarına dek");
            var occ = new Rect((float)At("space.mapGen.occluderPencil")[0], (float)At("space.mapGen.occluderPencil")[1], (float)At("space.mapGen.occluderPencil")[2], (float)At("space.mapGen.occluderPencil")[3]);
            var pencil = T("Desk/Pencil").GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).SelectMany(WorldVerts).ToList();
            var tip = pencil.OrderBy(p => p.z).First(); var end = pencil.OrderBy(p => p.z).Last();
            foreach (float k in new[] { Mathf.InverseLerp(tip.z, end.z, front + 0.002f), 1f })
            {
                var w = Vector3.Lerp(tip, end, k);
                var uv = new Vector2((w.x + 0.6f) * mapPx, (back - w.z) * mapPx);
                Assert.IsTrue(occ.Contains(uv), "kalemin kâğıt üstündeki noktası (harita px " + uv.ToString("F0") + ") kalem örtücüsünde " + occ);
            }

            // duzen2 düzeltmesi (doğrulayıcı bulgusu 1): harita raya yaklaşınca anahtar rayı harita pozundan kâğıdın ön bandını örter (lejantın
            // son satırı rayın arkasında kalıyordu). space.mapGen.occluderRail bu bandı içine alır: rayın görünen üçgenlerine harita pozunun
            // konumundan ışın taraması (x 8 px adım, y ikili arama 0,5 px); her sütunun gizli bandı örtücünün içinde, örtücü bandı en çok 8 px
            // (yanlarda 8 + 8 px) aşar, kâğıdın ön kenarına dek iner. Kamera harita pozunda yalnız döner ve fov değiştirir: bant hep aynı.
            var railTris = new List<Vector3>();
            foreach (var f in T("Desk/Key rail").GetComponentsInChildren<MeshFilter>(false))
            {
                var mr = f.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled || f.sharedMesh == null) continue;
                var v = f.sharedMesh.vertices;
                foreach (int i in f.sharedMesh.triangles) railTris.Add(f.transform.TransformPoint(v[i]));
            }
            var eye = slot.anchor.position;
            float paperX0 = mc.Min(c => c.x);
            bool Hidden(float x, float y)
            {
                var d = new Vector3(paperX0 + x / mapPx, paperY, back - y / mapPx) - eye;
                return MeshHit(railTris, new Ray(eye, d.normalized)) < d.magnitude - 1e-4f;
            }
            var railOccT = At("space.mapGen.occluderRail");
            var railOcc = new Rect((float)railOccT[0], (float)railOccT[1], (float)railOccT[2], (float)railOccT[3]);
            Assert.AreEqual(1080f, railOcc.yMax, 0.5f, "ray örtücüsü kâğıdın ön kenarına dek");
            float bandTop = 1080, bandX0 = float.MaxValue, bandX1 = float.MinValue;
            for (float x = 0; x <= 1920; x += 8)
            {
                if (!Hidden(x, 1079.5f)) continue;
                float lo = 800, hi = 1079.5f;
                Assert.IsFalse(Hidden(x, lo), "rayın örttüğü bant x " + x + "'de 280 harita pikselinden dar");
                while (hi - lo > 0.5f) { float mid = (lo + hi) * 0.5f; if (Hidden(x, mid)) hi = mid; else lo = mid; }
                bandTop = Mathf.Min(bandTop, lo); bandX0 = Mathf.Min(bandX0, x); bandX1 = Mathf.Max(bandX1, x);
                Assert.IsTrue(x >= railOcc.xMin && x <= railOcc.xMax && lo >= railOcc.yMin,
                    "rayın harita pozunda örttüğü nokta (x " + x + ", y " + lo.ToString("0.0") + "–1080) ray örtücüsünün " + railOcc + " içinde");
            }
            Assert.Less(bandX0, bandX1, "ray harita pozundan kâğıdın ön bandını örtüyor (tarama çalıştı)");
            Assert.LessOrEqual(bandTop - railOcc.yMin, 8f, "ray örtücüsü bandın üstünü en çok 8 px aşar (bant üstü y " + bandTop.ToString("0.0") + ")");
            Assert.LessOrEqual(bandX0 - railOcc.xMin, 16f, "ray örtücüsü bandın solunu en çok 16 px aşar (bant x " + bandX0 + "–" + bandX1 + ")");
            Assert.LessOrEqual(railOcc.xMax - bandX1, 16f, "ray örtücüsü bandın sağını en çok 16 px aşar (bant x " + bandX0 + "–" + bandX1 + ")");
        }

        /// <summary>
        /// Ek 4 · E3 düzen (“masanın yükseltisini sil”): CRT masasının sağ arkasındaki telsiz yükseltisi yok: masanın ağında linolyumun
        /// (0,76) ve kablo deliğinin (≤ 0,766) üstünde köşe yok; yükseltinin yerinde (masa yereli (0,235; 0,155)) üst yüz 0,76; kablo deliği
        /// yerinde (masa yereli (−0,02; 0,215), r ≤ 4 cm).
        /// <para>Ek 4 · E3 crtmesh: yükselti Rev3 OBJ'sinden değil (düzen adımı <c>CrtTable.obj</c>'yi düzenlemişti;
        /// <c>Rev3ModelTests.TrisAndBoundsMatchManifest</c> kırılmıştı), oda mesh'inden silinir. Sahnedeki gövde <c>e3_crt_masasi_govde</c>
        /// (<see cref="Rev6Ek4RoomMeshes.SaveCrtTableBody"/>, <c>layout3d.crt.bodyMesh</c>; MeshFilter geçersiz kılması), üreticinin bugünkü
        /// çıktısıyla aynı. Prefab'ın Rev3 mesh'i manifestteki hâlinde (üçgen = <c>Rev3Model.ManifestTris</c>, yükselti yerinde). Alt mesh
        /// sayısı, köşe düzeni (uv0 × 2) ve malzemeler aynı; her yuvanın üçgen kümesi (konum) Rev3 mesh'ininkiyle aynı, yalnız slot yuvasından
        /// (paintOlive) üç köşesi de yükselti kutusunda (<see cref="Rev6Ek4RoomMeshes.CrtTableShelfBox"/>) olan 220 üçgen (düzen: üst 52, iki
        /// yan 46 + 46, arka 38, ön dudak 38) çıktı; öbür yuvaların kutudaki üçgenleri (kablo deliği) yerinde.</para>
        /// </summary>
        [Test]
        public void Scene_E3Duzen_CrtTableWithoutShelf()
        {
            RequireScene();
            var crtDesk = T("CRT desk");
            var table = T("CRT desk/CrtTable/Body").GetComponent<MeshFilter>();
            // E3 crtmesh: sahnedeki gövde oda mesh'i; prefab'ın Rev3 mesh'i (CrtTable.obj) manifestteki hâlinde
            var mesh = table.sharedMesh;
            Assert.AreEqual(Rev6Ek4RoomMeshes.CrtTableBodyMesh, mesh.name, "CRT masasının gövdesi yükseltisiz oda mesh'i (E3 crtmesh)");
            Assert.AreEqual(Rev6Ek4RoomMeshes.CrtTableBodyMeshPath, UnityEditor.AssetDatabase.GetAssetPath(mesh), "oda mesh'inin varlığı");
            Assert.AreEqual(Rev6Ek4RoomMeshes.CrtTableBodyMesh, (string)At("layout3d.crt.bodyMesh.mesh"), "layout3d.crt.bodyMesh.mesh");
            var src = (MeshFilter)UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(table);
            Assert.IsNotNull(src, "Body prefab örneği");
            var srcMesh = src.sharedMesh;
            Assert.AreEqual(T("CRT desk/CrtTable").GetComponent<Rev3Model>().ManifestTris, srcMesh.triangles.Length / 3, "Rev3 mesh'i manifestteki hâlinde (CrtTable.obj)");
            Assert.Greater(srcMesh.vertices.Max(p => p.y), 0.869f, "Rev3 mesh'inde yükselti yerinde (üst yüzü 0,87)");
            var mats = src.GetComponent<MeshRenderer>().sharedMaterials;
            CollectionAssert.AreEqual(mats, table.GetComponent<MeshRenderer>().sharedMaterials, "malzemeler prefab'ınki (geçersiz kılma yok)");
            Assert.AreEqual(srcMesh.subMeshCount, mesh.subMeshCount, "alt mesh sayısı aynı (malzeme yuvaları değişmez)");
            // Köşe düzeni Rev3 mesh'ininki (uv0 × 2). crtmesh ölçümü: uv0 × 4 iken K1'de sayaç rafının üç pikseli 1–3 düzey değişiyordu
            // (yol büyük olasılıkla statik yığın: iki gövde de BatchingStatic ve malzeme paylaşır); × 2 ile K1 bire bir aynı
            CollectionAssert.AreEqual(srcMesh.GetVertexAttributes(), mesh.GetVertexAttributes(), "köşe düzeni Rev3 mesh'ininki (uv0 × 2)");
            string slot = (string)At("layout3d.crt.bodyMesh.slot");
            Assert.AreEqual("paintOlive", slot, "yükseltinin yuvası");
            var built = Rev6Ek4RoomMeshes.BuildCrtTableBody(null, out _);
            try
            {
                CollectionAssert.AreEqual(built.vertices, mesh.vertices, "oda mesh'i üreticinin bugünkü çıktısı (köşeler)");
                CollectionAssert.AreEqual(built.normals, mesh.normals, "oda mesh'i üreticinin bugünkü çıktısı (normaller)");
                CollectionAssert.AreEqual(built.uv, mesh.uv, "oda mesh'i üreticinin bugünkü çıktısı (uv0)");
                CollectionAssert.AreEqual(built.GetVertexAttributes(), mesh.GetVertexAttributes(), "oda mesh'i üreticinin bugünkü çıktısı (köşe düzeni)");
                for (int s = 0; s < built.subMeshCount; s++)
                    CollectionAssert.AreEqual(built.GetTriangles(s), mesh.GetTriangles(s), "oda mesh'i üreticinin bugünkü çıktısı (yuva " + s + ")");
            }
            finally { Object.DestroyImmediate(built); }
            var box = Rev6Ek4RoomMeshes.CrtTableShelfBox();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string Corner(Vector3 p) => p.x.ToString("F5", inv) + "," + p.y.ToString("F5", inv) + "," + p.z.ToString("F5", inv);
            string Key(Vector3 a, Vector3 b, Vector3 c)
            {
                var k = new[] { Corner(a), Corner(b), Corner(c) };
                int r = 0;
                for (int j = 1; j < 3; j++) if (string.CompareOrdinal(k[j], k[r]) < 0) r = j;
                return k[r] + ";" + k[(r + 1) % 3] + ";" + k[(r + 2) % 3];
            }
            var sv = srcMesh.vertices; var mv = mesh.vertices;
            int removed = 0, keptInBox = 0;
            for (int s = 0; s < srcMesh.subMeshCount; s++)
            {
                var st = srcMesh.GetTriangles(s); var mt = mesh.GetTriangles(s);
                var want = new List<string>(); var got = new List<string>();
                for (int i = 0; i < st.Length; i += 3)
                {
                    bool inBox = box.Contains(sv[st[i]]) && box.Contains(sv[st[i + 1]]) && box.Contains(sv[st[i + 2]]);
                    if (inBox && mats[s].name == slot) { removed++; continue; }
                    if (inBox) keptInBox++;
                    want.Add(Key(sv[st[i]], sv[st[i + 1]], sv[st[i + 2]]));
                }
                for (int i = 0; i < mt.Length; i += 3) got.Add(Key(mv[mt[i]], mv[mt[i + 1]], mv[mt[i + 2]]));
                want.Sort(System.StringComparer.Ordinal); got.Sort(System.StringComparer.Ordinal);
                Assert.IsTrue(want.SequenceEqual(got), "yuva " + s + " (" + mats[s].name + "): üçgen kümesi Rev3 mesh'ininki" + (mats[s].name == slot ? " − yükselti" : "") +
                    " değil (" + got.Count + " ≠ " + want.Count + ")");
            }
            Assert.AreEqual(220, removed, "yükseltinin 220 üçgeni çıktı (düzen: üst 52, iki yan 46 + 46, arka 38, ön dudak 38)");
            Debug.Log("[Rev6Ek4RoomLayoutTests] E3 crtmesh: yükselti " + removed + "△ çıktı; kutudaki öbür yuvaların " + keptInBox + "△'si yerinde; köşe " +
                      srcMesh.vertexCount + " → " + mesh.vertexCount);
            var tv = WorldVerts(table);
            Assert.LessOrEqual(tv.Max(p => p.y), 0.766f, "CRT masasında yükselti yok (en yüksek köşe y " + tv.Max(p => p.y).ToString("F4") + ")");
            Assert.AreEqual(0.76f, TableTopAt(table, crtDesk.TransformPoint(new Vector3(0.235f, 0.76f, 0.155f))), 0.002f, "yükseltinin yerinde üst yüz linolyum");
            int grommet = tv.Select(crtDesk.InverseTransformPoint).Count(p => p.y > 0.7605f && new Vector2(p.x + 0.02f, p.z - 0.215f).magnitude < 0.04f);
            Assert.Greater(grommet, 20, "kablo deliği yerinde");
        }

        // ================================================================== Ek 4 · E3 4r (adım 4'ün yeni düzende doğrulaması)

        /// <summary>
        /// Ek 4 · E3 4r (geliştiricinin 3 Aralık 11:08 talimatı “harita kamerasında hem sayaç plakası hem tuşların olduğu plaka gözüksün”;
        /// duzen2 doğrulayıcısının bulgusu 4): harita pozunda HUD'un görev fişi (1920 × 1080; <c>space.slipAt</c>, <c>space.slipW.tr/en</c>,
        /// <c>space.slipH</c>, kâğıdın sahnedeki dönüşü üst orta pivotun çevresinde, sağda yer aynası) ve paftaları
        /// (<see cref="FacilityPlanBandLayout.Solve"/>; <c>space.planBand.*</c>, <c>space.planSheet.size</c>) iki yanda da sayaç rafının altı
        /// plakasını en çok % 2 örter; paftalar ayrıca altı sayaç penceresini örtmez (≤ % 2). Fiş 944 px boyunda: yanındaki iki pencereyi ve
        /// rayın o ucunu örter (solda Key 2 ve SIĞINAK, sağda MASA yazısı; SORU), ölçülüp günlüğe yazılır. Üç tuşun çarpıştırıcı merkezine
        /// harita pozundan giden fizik ışını önce o tuşa çarpar (fiş ve paftalar kapalıyken tuş böyle tıklanır); Key 4'ün ve Key Home'un
        /// merkezi iki yanda da fişin dışında.
        /// Ek 4 · E3 4s (geliştiricinin 3 Aralık 17:25 cevabı 1: paftalar aşağıda, tasarımdaki yerde, <c>at[1]</c> 148): fiş açıkken paftalar
        /// tuş rayını, kendi yanlarındaki tuşları ve yazılarını örter (geliştirici kabul etti; fiş kapanınca paftalar da kapanır,
        /// <c>FacilityPlanPlayTests</c> o zaman tuşlara gerçek ışın atar). Örtülen paylar günlüğe yazılır; bandın tasarımdaki yerde olduğunun
        /// bekçisi: iki yanda da tuş rayının ekran kutusunun en az % 20'si paftaların altında, plakalar ve pencereler açık.
        /// </summary>
        [Test]
        public void Scene_E3Step4r_MapPoseSlipAndPlansClearPlatesAndKeys()
        {
            RequireScene();
            const float W = 1920, H = 1080;
            float N(string p) => (float)At(p);
            var slipComp = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<OperationSlip>(true)).Single();
            var paper = (RectTransform)new UnityEditor.SerializedObject(slipComp).FindProperty("paper").objectReferenceValue;
            var turn = Quaternion.Euler(0, 0, paper.localEulerAngles.z);
            float slipH = N("space.slipH"), mx = (float)At("space.slipAt")[0], my = (float)At("space.slipAt")[1];
            var sheet = new Vector2((float)At("space.planSheet.size")[0], (float)At("space.planSheet.size")[1]);
            var spec = new FacilityPlanBandLayout.Spec
            {
                Sheet = sheet, Gap = N("space.planBand.gap"), Stagger = N("space.planBand.stagger"),
                Edge = (float)At("space.planBand.at")[0], Bottom = (float)At("space.planBand.at")[1], SlipGap = 14,
                Tilt = Enumerable.Range(0, 3).Select(i => (float)At("space.planBand.tilt")[i]).ToArray(),
            };
            // HUD (sol alt orijin) → ekran (sol üst orijin)
            Vector2 HudToScreen(Vector2 hud) => new Vector2(hud.x, H - hud.y);
            Vector2[] Turned(Vector2 pivot, Quaternion q, params Vector2[] local) => local.Select(c => HudToScreen(pivot + (Vector2)(q * c))).ToArray();
            var overlays = new List<(string name, bool right, bool slip, Vector2[] poly)>();
            foreach (var w in new[] { N("space.slipW.tr"), N("space.slipW.en") })
                foreach (bool right in new[] { false, true })
                {
                    var pivot = new Vector2(right ? W - mx - w / 2 : mx + w / 2, H - my);
                    var quad = Turned(pivot, turn, new Vector2(-w / 2, 0), new Vector2(w / 2, 0), new Vector2(w / 2, -slipH), new Vector2(-w / 2, -slipH));
                    overlays.Add(("fiş " + w, right, true, quad));
                    var hudBox = Rect.MinMaxRect(quad.Min(p => p.x), H - quad.Max(p => p.y), quad.Max(p => p.x), H - quad.Min(p => p.y));
                    var res = FacilityPlanBandLayout.Solve(new Vector2(W, H), hudBox, right, null, spec);
                    Assert.IsTrue(res.Fits && !res.Fanned, "1920'de paftalar düz dizilir");
                    for (int i = 0; i < 3; i++)
                        overlays.Add(("pafta " + (i + 1), right, false, Turned(res.Centers[i], Quaternion.Euler(0, 0, res.Tilt[i]),
                            new Vector2(-sheet.x / 2, -sheet.y / 2), new Vector2(sheet.x / 2, -sheet.y / 2), new Vector2(sheet.x / 2, sheet.y / 2), new Vector2(-sheet.x / 2, sheet.y / 2))));
                }
            bool Inside(Vector2[] poly, Vector2 p)
            {
                bool inside = false;
                for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                    if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
                return inside;
            }
            // Nesnenin ekran kutusunun (ya da dörtgeninin) 1 px ızgarasında örtücülerin birleşiminin altında kalan payı
            float Covered(Rect box, Vector2[] shape, bool right, bool? slip)
            {
                int all = 0, hit = 0;
                for (float y = box.yMin + 0.5f; y < box.yMax; y++)
                    for (float x = box.xMin + 0.5f; x < box.xMax; x++)
                    {
                        var p = new Vector2(x, y);
                        if (shape != null && !Inside(shape, p)) continue;
                        all++;
                        if (overlays.Any(o => o.right == right && (slip == null || o.slip == slip) && Inside(o.poly, p))) hit++;
                    }
                return all == 0 ? 0 : hit / (float)all;
            }
            var cam = PoseCamera(SiginakPose.Map);
            try
            {
                Vector2 Px(Vector3 world) { var q = cam.WorldToScreenPoint(world); return new Vector2(q.x, H - q.y); }
                Rect Box(IEnumerable<Vector3> pts) { var s = pts.Select(Px).ToList(); return Rect.MinMaxRect(s.Min(p => p.x), s.Min(p => p.y), s.Max(p => p.x), s.Max(p => p.y)); }
                var log = new System.Text.StringBuilder("E3 4s harita pozu örtüşmeleri (paftalar at[1] " + spec.Bottom + "):");
                // plansMayCover: E3 4s'te paftalar tasarımdaki yerde; fiş açıkken tuş rayını, tuşları ve yazılarını örtebilir (günlüğe)
                var things = new List<(string name, Rect box, Vector2[] shape, bool slipMayCover, bool plansMayCover)>();
                var bank = T("Desk/Counter bank").GetComponent<CounterBank>();
                var pc = new Vector3[4];
                for (int i = 0; i < bank.PlateCount; i++)
                {
                    var plate = bank.Plate((CounterBank.Slot)i);
                    plate.Plate.GetWorldCorners(pc);
                    things.Add(("plaka " + plate.name, Box(pc), pc.Select(Px).ToArray(), false, false));
                    // Sayaç penceresi: gövdenin pirinç (alt ağ 2) üçgenlerinden plakanın x aralığındakiler
                    var body = T("Desk/Counter bank/CounterRack/Body");
                    var mesh = body.GetComponent<MeshFilter>().sharedMesh;
                    var v = mesh.vertices;
                    float x0 = Mathf.Min(pc[0].x, pc[1].x), x1 = Mathf.Max(pc[2].x, pc[3].x);
                    var win = mesh.GetTriangles(2).Select(k => body.TransformPoint(v[k])).Where(p => p.x >= x0 && p.x <= x1).ToList();
                    Assert.Greater(win.Count, 0, "pencere " + i);
                    things.Add(("pencere " + i, Box(win), null, true, false));
                }
                var rail = T("Desk/Key rail");
                things.Add(("tuş rayı", Box(rail.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).SelectMany(r => Corners(r.bounds))), null, true, true));
                var keys = rail.GetComponent<StationKeyRail>();
                for (int i = 0; i < keys.Count; i++)
                    things.Add(("tuş " + keys[i].name, Box(keys[i].GetComponentsInChildren<Renderer>(false).SelectMany(r => Corners(r.bounds))), null, true, true));
                var tc = new Vector3[4];
                foreach (var tmp in rail.GetComponentsInChildren<TMPro.TMP_Text>(false).Where(x => !string.IsNullOrEmpty(x.text)))
                {
                    tmp.rectTransform.GetWorldCorners(tc);
                    things.Add(("tuş yazısı " + tmp.text, Box(tc), tc.Select(Px).ToArray(), true, true));
                }
                var railUnderPlans = new float[2];
                foreach (var (name, box, shape, slipMayCover, plansMayCover) in things)
                    foreach (bool right in new[] { false, true })
                    {
                        float plans = Covered(box, shape, right, false), slip = Covered(box, shape, right, true);
                        if (!plansMayCover) Assert.LessOrEqual(plans, 0.02f, name + (right ? " (fiş sağda)" : " (fiş solda)") + ": paftalar örtmez (%" + (plans * 100).ToString("0.0") + ")");
                        else if (plans > 0) log.Append(" · ").Append(name).Append(right ? " paftalar (fiş sağda) %" : " paftalar (fiş solda) %").Append((plans * 100).ToString("0.0"));
                        if (name == "tuş rayı") railUnderPlans[right ? 1 : 0] = plans;
                        if (!slipMayCover) Assert.LessOrEqual(slip, 0.02f, name + (right ? " (fiş sağda)" : " (fiş solda)") + ": fiş örtmez (%" + (slip * 100).ToString("0.0") + ")");
                        else if (slip > 0) log.Append(" · ").Append(name).Append(right ? " fiş sağda %" : " fiş solda %").Append((slip * 100).ToString("0.0"));
                    }
                // Bandın tasarımdaki yerde (E3 4s) olduğunun bekçisi: 4r'nin tuş rayının üstündeki bandında bu pay 0'dı
                Assert.Greater(railUnderPlans[0], 0.2f, "fiş solda: paftalar tasarımdaki yerde, tuş rayının üstünde değil (%" + (railUnderPlans[0] * 100).ToString("0.0") + ")");
                Assert.Greater(railUnderPlans[1], 0.2f, "fiş sağda: paftalar tasarımdaki yerde (%" + (railUnderPlans[1] * 100).ToString("0.0") + ")");
                // Üç tuşa harita pozundan fizik ışını: önce o tuş (fiş ve paftalar kapalıyken tuş böyle tıklanır); Key 4 ve Key Home fişin
                // dışında. E3 4s: fiş açıkken paftaların altında kalan tuş merkezi günlüğe (geliştirici kabul etti)
                Physics.SyncTransforms();
                var caster = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<UnityEngine.EventSystems.PhysicsRaycaster>(true)).First();
                int mask = caster.eventMask & caster.GetComponent<Camera>().cullingMask;
                for (int i = 0; i < keys.Count; i++)
                {
                    var key = keys[i].transform;
                    var col = key.GetComponentInChildren<Collider>();
                    var ray = new Ray(cam.transform.position, (col.bounds.center - cam.transform.position).normalized);
                    var first = Physics.RaycastAll(ray, 10f, mask).OrderBy(h => h.distance).First();
                    Assert.IsTrue(first.collider.transform.IsChildOf(key), key.name + ": harita pozundan ışın önce tuşa çarpar (" + first.collider.name + ")");
                    var at = Px(col.bounds.center);
                    foreach (bool right in new[] { false, true })
                    {
                        if (overlays.Any(o => o.right == right && !o.slip && Inside(o.poly, at)))
                            log.Append(" · ").Append(key.name).Append(" merkezi paftaların altında (fiş ").Append(right ? "sağda)" : "solda)");
                        bool underSlip = overlays.Any(o => o.right == right && o.slip && Inside(o.poly, at));
                        if (i != StationKeyRail.Shelter || right) Assert.IsFalse(underSlip, key.name + (right ? " (fiş sağda)" : " (fiş solda)") + ": tuşun merkezi fişin altında değil");
                        else if (underSlip) log.Append(" · ").Append(key.name).Append(" merkezi fişin altında (fiş solda)");
                    }
                }
                Debug.Log(log.ToString());
            }
            finally { Rev6K1Camera.Release(cam); }
        }

        // ================================================================== Ek 4 · E3 4s (haritanın küçük yazıları)

        /// <summary>
        /// Ek 4 · E3 4s (geliştiricinin 3 Aralık 17:25 cevabı 3: haritanın küçük yazıları harita pozunda ≥ 14 px; SiginakTextScan'in
        /// 11,5 px istisnası kalktı). Sahnedeki punto ve ölçekler <c>map.smallText</c>'le aynı (punto taraması kaydedilmiş sahneyi okur): on
        /// iki bölgenin yüzdesi, ADAY ve YENİDEN İŞGAL yazısı, lejant ve S-07 fişinin ölçeği, ön fişin başlığı ve sektör satırları, yaralı
        /// etiketinin üç yazısı. Harita pozunun kamerasıyla, taramanın ölçüsüyle (yazının em'i kâğıt boyunca; yazının kendi yeri ya da
        /// harita tuvalinin ortası, büyüğü) hepsi ≥ 14 px: yüzde, cephe yüzdesi, ADAY, YENİDEN İŞGAL ve S-07 tuvalin ortasında (üretilmiş
        /// haritada yerleri tohuma bağlı); lejant, ön fiş ve yaralı etiketi sahnedeki yerlerinde.
        /// Kâğıdın arka kenarındaki (y 30) ve K1'deki karşılıkları günlüğe (arka kenarda ≥ 14 px için gereken punto yerleşimi bozuyor: SORU).
        /// 4s düzeltmesi: bu sav VEKİL ölçüdür (yeri tohuma bağlı yazılar tuvalin ortasında); gerçek yerler
        /// <see cref="Scene_E4_MapSmallText_RealPlaces"/>'te (Ek 4 · E4 1; önce E3 4s düzeltmesinin bekçisi).
        /// </summary>
        [Test]
        public void Scene_E3Step4s_MapSmallTextFromTokens()
        {
            RequireScene();
            float N(string p) { var v = At(p); Assert.IsNotNull(v, "token " + p); return (float)v; }
            float percent = N("map.smallText.percentPx"), frontPercent = N("map.smallText.frontPercentPx"), candidate = N("map.smallText.candidatePx"),
                reoccupied = N("map.smallText.reoccupiedPx"), shelterText = N("map.smallText.shelterTextPx"), legendScale = N("map.smallText.legendScale"),
                injured = N("map.smallText.injuredPx"), slipHead = N("map.smallText.frontSlipHeadPx"), slipSector = N("map.smallText.frontSlipSectorPx");
            const float Tol = 1e-4f;
            var mount = T("Desk/MapMount");
            var layer = mount.GetComponentInChildren<LiberationMapLayer>(true);
            Assert.IsNotNull(layer, "LiberationMapLayer");
            var marks = layer.Regions.Where(r => r != null).ToList();
            Assert.AreEqual(12, marks.Count, "on iki bölge");
            // Harita tuvalinin yeri tohuma bağlı yazıları (tuvalin ortasında ölçülür) ve sahnedeki yerinde ölçülenler
            var mapTexts = new List<(string name, TMPro.TMP_Text text, float size)>();
            var placedTexts = new List<(string name, TMPro.TMP_Text text)>();
            foreach (var m in marks)
            {
                var so = new UnityEditor.SerializedObject(m);
                TMPro.TMP_Text Ref(string f) => (TMPro.TMP_Text)so.FindProperty(f).objectReferenceValue;
                Assert.AreEqual(percent, Ref("sub").fontSize, Tol, m.RegionId + ": yüzdenin sahnedeki puntosu");
                Assert.AreEqual(candidate, Ref("candidateWord").fontSize, Tol, m.RegionId + ": ADAY");
                Assert.AreEqual(reoccupied, Ref("reoccWord").fontSize, Tol, m.RegionId + ": YENİDEN İŞGAL");
                mapTexts.Add((m.RegionId + " yüzde", Ref("sub"), percent));
                mapTexts.Add((m.RegionId + " cephe yüzdesi", Ref("sub"), frontPercent));
                mapTexts.Add((m.RegionId + " ADAY", Ref("candidateWord"), candidate));
                mapTexts.Add((m.RegionId + " YENİDEN İŞGAL", Ref("reoccWord"), reoccupied));
            }
            var lso = new UnityEditor.SerializedObject(layer);
            var legend = (RectTransform)lso.FindProperty("legend").objectReferenceValue;
            var shelterSlip = (RectTransform)lso.FindProperty("shelterSlip").objectReferenceValue;
            Assert.IsNotNull(legend, "lejant");
            Assert.AreEqual(legendScale, legend.localScale.x, Tol, "lejant: ölçek x");
            Assert.AreEqual(legendScale, legend.localScale.y, Tol, "lejant: ölçek y");
            foreach (var x in legend.GetComponentsInChildren<TMPro.TMP_Text>(true)) placedTexts.Add(("lejant " + x.name, x));
            // S-07: kutu aynı (ölçek 1; yerleşimin karargâh kutusu değişmez), yazı büyür ve kutuya sığar
            Assert.IsNotNull(shelterSlip, "S-07");
            Assert.AreEqual(Vector3.one, shelterSlip.localScale, "S-07 fişinin kutusu ölçeksiz");
            var shelterTexts = shelterSlip.GetComponentsInChildren<TMPro.TMP_Text>(true);
            Assert.AreEqual(1, shelterTexts.Length, "S-07 yazısı");
            foreach (var x in shelterTexts)
            {
                Assert.AreEqual(shelterText, x.fontSize, Tol, "S-07 yazısının puntosu");
                var pref = x.GetPreferredValues("S-07");
                Assert.LessOrEqual(pref.x, shelterSlip.rect.width + 0.5f, "S-07 yazısı kutuya sığar (genişlik " + pref.x.ToString("0.0") + ")");
                mapTexts.Add(("S-07 " + x.name, x, x.fontSize));
            }
            var fso = new UnityEditor.SerializedObject(mount.GetComponentInChildren<FrontSlip>(true));
            var head = (TMPro.TMP_Text)fso.FindProperty("head").objectReferenceValue;
            Assert.AreEqual(slipHead, head.fontSize, Tol, "ön fişin başlığı");
            var sectors = fso.FindProperty("sectors");
            Assert.AreEqual(3, sectors.arraySize, "ön fişin üç sektör satırı");
            var slipTexts = new List<TMPro.TMP_Text> { head };
            for (int i = 0; i < sectors.arraySize; i++)
            {
                var x = (TMPro.TMP_Text)sectors.GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.AreEqual(slipSector, x.fontSize, Tol, "ön fişin sektör satırı " + (i + 1));
                slipTexts.Add(x);
            }
            var figure = mount.GetComponentInChildren<TeamFigure>(true);
            var tag = (GameObject)new UnityEditor.SerializedObject(figure).FindProperty("injuredTag").objectReferenceValue;
            var tagTexts = tag.GetComponentsInChildren<TMPro.TMP_Text>(true);
            Assert.AreEqual(3, tagTexts.Length, "yaralı etiketinin üç yazısı (ad, YARALI, gün)");
            foreach (var x in tagTexts) Assert.AreEqual(injured, x.fontSize, Tol, "yaralı etiketi " + x.name);

            placedTexts.AddRange(slipTexts.Select(x => ("ön fiş " + x.name, x)));
            placedTexts.AddRange(tagTexts.Select(x => ("yaralı etiketi " + x.name, x)));

            // Yazının em'i (dünya m) → harita pikseli; harita pozunda kâğıt boyunca 1 harita pikselinin ekran boyu
            float EmMapPx(TMPro.TMP_Text x, float size) => size * Mathf.Abs(x.transform.lossyScale.y) * layer.PixelsPerMeter;
            var cam = PoseCamera(SiginakPose.Map);
            var k1 = PoseCamera(SiginakPose.Desk);
            try
            {
                float RatioAt(Camera c, Vector2 p) => Vector2.Distance(c.WorldToScreenPoint(layer.MapToWorld(p)), c.WorldToScreenPoint(layer.MapToWorld(p - new Vector2(0, 10)))) / 10f;
                float Ratio(Camera c, float y) => RatioAt(c, new Vector2(960, y));
                float back = Ratio(cam, 30), figureBack = Ratio(cam, 40), middle = Ratio(cam, 540), k1Back = Ratio(k1, 30), k1Front = Ratio(k1, 1020);
                var log = new System.Text.StringBuilder("E3 4s haritanın küçük yazıları: harita pozunda px / harita px arka (y 30) " + back.ToString("0.000")
                    + ", orta " + middle.ToString("0.000") + "; K1 " + k1Back.ToString("0.000") + "–" + k1Front.ToString("0.000"));
                float worstMiddle = float.MaxValue, worstBack = float.MaxValue;
                string worstName = null;
                foreach (var (name, text, size) in mapTexts)
                {
                    float px = EmMapPx(text, size) * middle;
                    Assert.GreaterOrEqual(px, 14f, name + ": harita pozunda tuvalin ortasında " + px.ToString("0.0") + " px");
                    if (px < worstMiddle) { worstMiddle = px; worstName = name; }
                    worstBack = Mathf.Min(worstBack, EmMapPx(text, size) * back);
                }
                log.Append(" · yeri tohuma bağlı yazılar: ortada en küçük ").Append(worstMiddle.ToString("0.0")).Append(" px (").Append(worstName)
                    .Append("), arka kenarda en küçük ").Append(worstBack.ToString("0.0")).Append(" px");
                foreach (var (name, x) in placedTexts)
                {
                    // Sahnedeki yerinde (taramanın "kendi yeri" ölçüsü): yazının merkezinin harita noktasında
                    var at = layer.WorldToMap(SiginakTextScan.Centre(x));
                    float px = EmMapPx(x, x.fontSize) * RatioAt(cam, at), pxBack = EmMapPx(x, x.fontSize) * back;
                    Assert.GreaterOrEqual(px, 14f, name + ": harita pozunda sahnedeki yerinde " + px.ToString("0.0") + " px");
                    log.Append(" · ").Append(name).Append(" ").Append(px.ToString("0.0")).Append(" / arka ").Append(pxBack.ToString("0.0")).Append(" px");
                }
                foreach (var x in tagTexts)
                    log.Append(" · yaralı etiketi ").Append(x.name).Append(" figürün en arka yerinde (y 40) ").Append((EmMapPx(x, x.fontSize) * figureBack).ToString("0.0")).Append(" px");
                log.Append(" · K1'de yüzde ").Append((percent * k1Back).ToString("0.0")).Append("–").Append((percent * k1Front).ToString("0.0")).Append(" px");
                Debug.Log(log.ToString());
            }
            finally { Rev6K1Camera.Release(cam); Rev6K1Camera.Release(k1); }
        }

        // ================================================================== Ek 4 · E4 1 (harita yerleşimi ve küçük yazılar; S62, S63)

        /// <summary>Harita pozunda kâğıt boyunca 1 harita pikselinin ekran boyu, harita noktasında (10 px'lik dikey adım).</summary>
        static float MapRatio(Camera cam, LiberationMapLayer layer, Vector2 p) =>
            Vector2.Distance(cam.WorldToScreenPoint(layer.MapToWorld(p)), cam.WorldToScreenPoint(layer.MapToWorld(p - new Vector2(0, 10)))) / 10f;

        /// <summary>
        /// Ek 4 · E4 1 (T2; eski <c>Scene_E3Step4sFix_MapSmallText_RealPlaces</c>'in yerine): haritanın küçük yazıları üretilmiş haritadaki GERÇEK
        /// yerlerinde, harita pozu kamerasıyla, 200 tohumda (iki yarı), oyunun ölçüleriyle (<c>SetMap</c>'ten: lejantın em'i ve köşe ölçeği
        /// dahil): işgal/aday yüzdesi, ADAY, YENİDEN İŞGAL ve lejantın en küçük sözcüğü hepsi ≥ 14 px (E3'ün gerileme tabanları 12,5 / 11,7
        /// / 10,3 kalktı). Ölçü yazının em'i × yerindeki kâğıt boyunca oran; lejant için em × <see cref="GeneratedMapLayout.LegendScale"/> /
        /// taban × R(lejantın ortası x, üst kenarı + 12). Yerleşimin kutuları iki dilin büyüğüyle kurulduğundan yazıların yeri ve puntosu iki
        /// dilde aynıdır: ölçü dilden bağımsız (EN'de CANDIDATE ve REOCCUPIED aynı kutuda, aynı merkezde). Ek 4 · E4 1H (SORU-H1 (b)): ADAY ve
        /// YENİDEN İŞGAL yerleşimin satır puntosuyla (<see cref="GeneratedMapLayout.Placement.CandidatePx"/>, <c>ReoccupiedPx</c>) ölçülür.
        /// Ek 4 · E4 1H düzeltmesi (doğrulayıcı bulgusu 2): ADAY ve YENİDEN İŞGAL en küçükleri ≥ 14,3 px (0,01 payla; cevap 15'in hedefi).
        /// </summary>
        [Category("Uzun")]
        [TestCase(1u, 100u)]
        [TestCase(101u, 200u)]
        public void Scene_E4_MapSmallText_RealPlaces(uint from, uint to)
        {
            RequireScene();
            float N(string p) { var v = At(p); Assert.IsNotNull(v, "token " + p); return (float)v; }
            float percent = N("map.smallText.percentPx"), legendScale = N("map.smallText.legendScale");
            var layer = T("Desk/MapMount").GetComponentInChildren<LiberationMapLayer>(true);
            var sub = (TMPro.TMP_Text)new UnityEditor.SerializedObject(layer.Regions.First(r => r != null)).FindProperty("sub").objectReferenceValue;
            var legend = (RectTransform)new UnityEditor.SerializedObject(layer).FindProperty("legend").objectReferenceValue;
            float em = Mathf.Abs(sub.transform.lossyScale.y) * layer.PixelsPerMeter;
            var cam = PoseCamera(SiginakPose.Map);
            try
            {
                layer.SetMap(Corrigible.Core.WorldMap.Generate(79));
                var m = layer.Layout.Sizes;
                var measure = GeneratedMapRenderer.MeasureWith(layer.Regions);
                // Lejantın en küçük sözcüğü (harita pikseli em, taban ölçekte); yerleşim aynı ölçüyü kullanır
                float legendEm = legend.GetComponentsInChildren<TMPro.TMP_Text>(true).Min(x => x.fontSize * Mathf.Abs(x.transform.lossyScale.y))
                    * layer.PixelsPerMeter / Mathf.Abs(legend.localScale.y) * legendScale;
                Assert.AreEqual(legendEm, m.LegendWordEm, 0.01f, "yerleşimin lejant em'i");
                Assert.AreEqual(legendScale, m.LegendBaseScale, 1e-4f, "taban ölçek");
                float R(Vector2 p) => MapRatio(cam, layer, p);
                int n = 0, nr = 0, back = 0;
                float pMin = float.MaxValue, cMin = float.MaxValue, rMin = float.MaxValue, lMin = float.MaxValue;
                string pAt = null, cAt = null, rAt = null, lAt = null;
                var failures = new List<string>();
                for (uint seed = from; seed <= to; seed++)
                {
                    var map = Corrigible.Core.WorldMap.Generate(seed);
                    var layout = GeneratedMapLayout.Compute(map, GeneratedMapRenderer.BuildGeometry(map), GeneratedMapRenderer.Names(map), measure, m);
                    float lpx = legendEm * layout.LegendScale / legendScale * R(new Vector2(layout.Legend.center.x, layout.Legend.yMin + 12));
                    if (layout.Legend.yMin < 540) back++;
                    if (lpx < lMin) { lMin = lpx; lAt = $"tohum {seed} ({layout.Legend.xMin:0}, {layout.Legend.yMin:0}) ×{layout.LegendScale:0.000}"; }
                    if (lpx < 14) failures.Add($"tohum {seed}: lejant {lpx:0.0} px ({layout.Legend}, ×{layout.LegendScale:0.000})");
                    foreach (var p in layout.Placements.Values)
                    {
                        GeneratedMapLayout.FrontRects(p.Label, p.LabelBox, p.StripSide, p.StripOffset, p.ReoccupiedOffset, p.PinRight, m, out _, out _, out var reocc, out _);
                        float rpx = p.ReoccupiedPx * em * R(reocc.center);
                        nr++;
                        if (rpx < rMin) { rMin = rpx; rAt = $"tohum {seed} {p.Id}"; }
                        if (rpx < 14) failures.Add($"tohum {seed} {p.Id}: YENİDEN İŞGAL {rpx:0.0} px");
                        if (p.Id == map.Hq) continue; // karargâhın yüzdesi ve ADAY'ı hiç görünmez
                        n++;
                        GeneratedMapLayout.UnderRects(p.Label, p.LabelBox, m, out var pr, out var cr, out _);
                        float ppx = percent * em * R(pr.center), cpx = p.CandidatePx * em * R(cr.center);
                        if (ppx < pMin) { pMin = ppx; pAt = $"tohum {seed} {p.Id}"; }
                        if (cpx < cMin) { cMin = cpx; cAt = $"tohum {seed} {p.Id}"; }
                        if (ppx < 14) failures.Add($"tohum {seed} {p.Id}: yüzde {ppx:0.0} px");
                        if (cpx < 14) failures.Add($"tohum {seed} {p.Id}: ADAY {cpx:0.0} px");
                    }
                }
                Debug.Log($"E4 1 · gerçek yerler (harita pozu, tohum {from}–{to}): yüzde en küçük {pMin:0.00} px ({pAt}; {n} yazı) · ADAY en küçük {cMin:0.00} px ({cAt})"
                    + $" · YENİDEN İŞGAL en küçük {rMin:0.00} px ({rAt}; {nr} yazı) · lejant en küçük sözcük {lMin:0.00} px ({lAt}; arka köşede {back}/{to - from + 1})");
                // Ek 4 · E4 1H düzeltmesi (doğrulayıcı bulgusu 2): satır puntosunun hedefi (cevap 15: 14,3 / R(y)) gerçek yerde de tutar
                // (oran tablosunun ara değeri perspektif biçiminde; önce doğrusal ara değerle 14,23 px)
                if (cMin < 14.3f - 0.01f) failures.Add($"ADAY en küçük {cMin:0.00} px < 14,3 (cevap 15)");
                if (rMin < 14.3f - 0.01f) failures.Add($"YENİDEN İŞGAL en küçük {rMin:0.00} px < 14,3 (cevap 15)");
                Assert.IsEmpty(failures, string.Join("\n", failures.Take(30)) + (failures.Count > 30 ? $"\n… {failures.Count}" : ""));
            }
            finally { layer.SetMap(null); Rev6K1Camera.Release(cam); }
        }

        /// <summary>
        /// Ek 4 · E4 1d (T3): lejantın beş aday köşesinin (<see cref="GeneratedMapLayout.LegendCorners"/>) her birinde ölçek taban ile
        /// <c>map.smallText.legendMaxScale</c> arasında ve en küçük sözcük harita pozunda ≥ 14 px (kullanılmayan köşeler de: hangisi seçilse
        /// okunur). Tohum 79 ve 86 (K1, K23) ile ilk 20 tohum. Sahnedeki lejant yerleşimin köşesinde, köşenin ölçeğinde ve boyu yerleşimin
        /// kutusunu aşmıyor; dünya haritasına dönünce taban ölçeğe ve sahnedeki yerine iner.
        /// </summary>
        [Test]
        public void Legend_SlotScale_MeetsFloor()
        {
            RequireScene();
            float N(string p) { var v = At(p); Assert.IsNotNull(v, "token " + p); return (float)v; }
            float legendScale = N("map.smallText.legendScale"), maxScale = N("map.smallText.legendMaxScale");
            var layer = T("Desk/MapMount").GetComponentInChildren<LiberationMapLayer>(true);
            var legend = (RectTransform)new UnityEditor.SerializedObject(layer).FindProperty("legend").objectReferenceValue;
            var cam = PoseCamera(SiginakPose.Map);
            var log = new System.Text.StringBuilder("E4 1d köşe ölçekleri:");
            try
            {
                layer.SetMap(null);
                var sceneRect = layer.LegendRect;
                var seeds = new List<uint> { 79, 86 };
                for (uint s = 1; s <= 20; s++) seeds.Add(s);
                foreach (var seed in seeds)
                {
                    layer.SetMap(Corrigible.Core.WorldMap.Generate(seed));
                    var layout = layer.Layout;
                    float em = layout.Sizes.LegendWordEm;
                    Assert.Greater(em, 0, "lejant em'i");
                    Assert.AreEqual(5, layout.LegendCorners.Count, "beş köşe");
                    foreach (var c in layout.LegendCorners)
                    {
                        Assert.GreaterOrEqual(c.Scale, legendScale - 1e-4f, $"tohum {seed}: {c} taban altında");
                        Assert.LessOrEqual(c.Scale, maxScale + 1e-4f, $"tohum {seed}: {c} üst sınırı aşıyor");
                        float px = em * c.Scale / legendScale * MapRatio(cam, layer, new Vector2(c.Rect.center.x, c.Rect.yMin + 12));
                        Assert.GreaterOrEqual(px, 14f, $"tohum {seed}: {c} en küçük sözcük {px:0.0} px");
                        if (seed == 79) log.Append($" [{c.Rect.xMin:0},{c.Rect.yMin:0} {c.Rect.width:0}×{c.Rect.height:0} ×{c.Scale:0.000} {px:0.0} px{(c.Usable ? "" : " atlandı")}]");
                    }
                    Assert.IsTrue(layout.LegendCorners.Any(c => c.Rect == layout.Legend) || layout.LegendCorners.All(c => !c.Usable), $"tohum {seed}: seçilen köşe beşinden biri");
                    Assert.AreEqual(layout.LegendScale, legend.localScale.x, 1e-4f, $"tohum {seed}: sahnedeki lejant köşenin ölçeğinde");
                    var now = layer.LegendRect;
                    Assert.AreEqual(layout.Legend.yMin, now.yMin, 0.5f, $"tohum {seed}: lejantın üst kenarı");
                    Assert.LessOrEqual(now.width, layout.Legend.width + 0.5f, $"tohum {seed}: lejant yerleşimin kutusunda (genişlik)");
                    Assert.LessOrEqual(now.height, layout.Legend.height + 0.5f, $"tohum {seed}: lejant yerleşimin kutusunda (yükseklik)");
                    if (seed == 79) log.Append($" · seçilen {layout.Legend} ×{layout.LegendScale:0.000}");
                }
                layer.SetMap(null);
                Assert.AreEqual(legendScale, legend.localScale.x, 1e-4f, "dünya haritasında taban ölçek");
                Assert.AreEqual(sceneRect.position, layer.LegendRect.position, "dünya haritasında sahnedeki yer");
                Debug.Log(log.ToString());
            }
            finally { layer.SetMap(null); Rev6K1Camera.Release(cam); }
        }

        /// <summary>
        /// Ek 4 · E4 1d (T4): <c>space.mapGen.mapPoseRatio</c>'nun her noktası harita pozu kamerasının (rig yuvası) x 960'taki kâğıt boyunca
        /// oranıyla %2 içinde. Kamera ya da harita taşınırsa tokenın eskidiğini yakalar (köşe ölçeği bu tabloyla hesaplanır).
        /// </summary>
        [Test]
        public void PoseRatioToken_MatchesCamera()
        {
            RequireScene();
            var table = At("space.mapGen.mapPoseRatio") as JArray;
            Assert.IsNotNull(table, "space.mapGen.mapPoseRatio");
            Assert.GreaterOrEqual(table.Count, 3, "en az üç nokta");
            var layer = T("Desk/MapMount").GetComponentInChildren<LiberationMapLayer>(true);
            var cam = PoseCamera(SiginakPose.Map);
            var log = new System.Text.StringBuilder("E4 1d harita pozu oranı (token / kamera):");
            try
            {
                float lastY = float.MinValue;
                foreach (JArray pt in table)
                {
                    float y = (float)pt[0], token = (float)pt[1];
                    Assert.Greater(y, lastY, "y artan");
                    lastY = y;
                    float measured = MapRatio(cam, layer, new Vector2(960, y));
                    log.Append($" y {y:0}: {token:0.000} / {measured:0.0000}");
                    Assert.AreEqual(measured, token, measured * 0.02f, $"y {y}: token {token} kamera {measured:0.0000}");
                }
                Debug.Log(log.ToString());
            }
            finally { Rev6K1Camera.Release(cam); }
        }

        // ================================================================== Ek 4 · E3 4s düzeltmesi (doğrulayıcı bulguları)

        /// <summary>
        /// Ek 4 · E3 4s düzeltmesi (doğrulayıcı bulgusu 1): ön fişin (K3) sektör satırları 18 pt'de kâğıda sığar. Satırlar <c>Normal</c>
        /// sarmalı, kâğıt dikeyde içeriğe göre uzar (ContentSizeFitter), dikey düzen satıra kâğıdın iç genişliğini verir. 12 bölge × 3 sektör,
        /// TR ve EN (72 satır; <see cref="FrontSlip.SectorLine"/>): hiçbir görünür harf iç genişliği aşmaz, satır en çok iki satıra
        /// sarar ve sararsa ikinci satır yalnız türdür (YAĞMA / SUNUCU YIKIMI bölünmez).
        /// </summary>
        [Test]
        public void Scene_E3Step4sFix_FrontSlipSectorLinesFit()
        {
            RequireScene();
            var fs = T("Desk/MapMount").GetComponentInChildren<FrontSlip>(true);
            var so = new UnityEditor.SerializedObject(fs);
            var paper = (RectTransform)so.FindProperty("paper").objectReferenceValue;
            var group = paper.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            var fitter = paper.GetComponent<UnityEngine.UI.ContentSizeFitter>();
            Assert.IsTrue(group.childControlWidth && group.childForceExpandWidth, "dikey düzen satıra kâğıdın iç genişliğini verir");
            Assert.AreEqual(UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize, fitter.verticalFit, "kâğıt içeriğe göre uzar");
            float inner = paper.rect.width - group.padding.left - group.padding.right;
            var sectors = so.FindProperty("sectors");
            var lines = Enumerable.Range(0, sectors.arraySize).Select(i => (TMPro.TMP_Text)sectors.GetArrayElementAtIndex(i).objectReferenceValue).ToList();
            foreach (var x in lines) Assert.AreEqual(TMPro.TextWrappingModes.Normal, x.textWrappingMode, x.name + ": sarar");
            var line = lines[0];
            var rt = line.rectTransform;
            var savedSize = rt.sizeDelta;
            string savedText = line.text;
            int wrapped = 0, total = 0;
            float widest = 0;
            bool wasActive = fs.gameObject.activeSelf;
            try
            {
                // Fiş sahnede kapalı: ölçüm için geçici olarak açılır (sahne kaydedilmeden kapanır)
                fs.gameObject.SetActive(true);
                rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, inner);
                foreach (var lang in Corrigible.Core.Loc.Languages)
                    foreach (var r in Corrigible.Core.GameData.Regions)
                        for (int i = 0; i < 3; i++)
                        {
                            string kind = DeskLoc.Instance.In(i < 2 ? "YAĞMA" : "SUNUCU YIKIMI", lang);
                            var s = new SlipSector { No = (i + 1).ToString("00"), Name = DeskLoc.Instance.In(r.SourceSector(i), lang), Kind = kind };
                            line.text = FrontSlip.SectorLine(s, Color.gray);
                            line.ForceMeshUpdate(true, true);
                            var info = line.textInfo;
                            Assert.Greater(info.characterCount, 0, $"{lang} {r.Id} {s.No}: satır ölçüldü");
                            total++;
                            float right = rt.rect.xMax;
                            for (int k = 0; k < info.characterCount; k++)
                            {
                                var c = info.characterInfo[k];
                                if (!c.isVisible) continue;
                                widest = Mathf.Max(widest, c.topRight.x - rt.rect.xMin);
                                Assert.LessOrEqual(c.topRight.x, right + 0.5f, $"{lang} {r.Id} {s.No} '{s.Name} · {kind}': harf {k} kâğıdın iç genişliğini ({inner:0}) aşar");
                            }
                            Assert.LessOrEqual(info.lineCount, 2, $"{lang} {r.Id} {s.No}: en çok iki satır");
                            if (info.lineCount == 2)
                            {
                                wrapped++;
                                var second = info.lineInfo[1];
                                string tail = new string(Enumerable.Range(second.firstCharacterIndex, second.lastCharacterIndex - second.firstCharacterIndex + 1)
                                    .Select(k => info.characterInfo[k].character).ToArray()).Trim();
                                Assert.AreEqual(kind, tail, $"{lang} {r.Id} {s.No}: ikinci satır yalnız tür");
                            }
                        }
            }
            finally { line.text = savedText; rt.sizeDelta = savedSize; line.ForceMeshUpdate(true, true); fs.gameObject.SetActive(wasActive); }
            Debug.Log($"E3 4s düzeltmesi · ön fişin sektör satırları: {total} satır, iç genişlik {inner:0}, en geniş satır {widest:0}, sarılan {wrapped} (ikinci satır yalnız tür)");
        }

        // ================================================================== adım 2A (duvar nesneleri)

        /// <summary>Oda malzemesinin token kökü: anahtar önce <c>materials.room.e2</c>'de, yoksa E3'ün <c>materials.room.e3</c>'ünde, yoksa E4'ün
        /// <c>materials.room.e4</c>'ünde.</summary>
        string RoomMatRoot(string key) => At("materials.room.e2." + key) != null ? "materials.room.e2"
            : At("materials.room.e3." + key) != null ? "materials.room.e3" : "materials.room.e4";

        Material RoomMat(string key)
        {
            var file = (string)At(RoomMatRoot(key) + "." + key + ".file");
            Assert.IsNotNull(file, "oda malzemesi tokenda yok: " + key);
            var m = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(Rev6Ek4RoomMaterials.Dir + "/" + file + ".mat");
            Assert.IsNotNull(m, "oda malzemesi " + file);
            return m;
        }

        Color Hex(string path)
        {
            Assert.IsTrue(ColorUtility.TryParseHtmlString((string)At(path), out var c), path);
            return c;
        }

        /// <summary>
        /// 2.0 (K36): <c>materials.room.e2.*</c>'ın her malzemesi Ek4/Oda/Materials'ta, rengi ve pürüzsüzlüğü tokendan; e4m_* kopyası
        /// Occlusion'sız; paylaşımlı kaynak malzemeler (paintOliveDark, wood, cork, bakeliteBlack) değişmedi. Ek 4 · E3: aynı kurallar
        /// <c>materials.room.e3.*</c> için (anahtarlar e2'ninkilerle çakışmaz); <c>emission</c> verilmişse ışıma doğrusal değerinde ve açık.
        /// </summary>
        [Test]
        public void RoomMaterials_FromTokens_SourcesUntouched()
        {
            var e2Keys = ((JObject)At("materials.room.e2")).Properties().Where(p => !p.Name.StartsWith("_")).Select(p => p.Name).ToList();
            var e3 = At("materials.room.e3") as JObject;
            Assert.IsNotNull(e3, "E3: materials.room.e3");
            // Kaldırıldı işaretli kaydın malzemesi yoktur (Ek5-F10: Ek 4'ün K4 pano giysisi)
            var e3Keys = e3.Properties().Where(p => !p.Name.StartsWith("_") && !SiginakThemeSetup.IsRemoved(p.Value)).Select(p => p.Name).ToList();
            foreach (var gone in e3.Properties().Where(p => SiginakThemeSetup.IsRemoved(p.Value)))
                Assert.IsFalse(Rev6Ek4RoomMaterials.Paths().ContainsKey(gone.Name), gone.Name + " kurucunun listesinde");
            CollectionAssert.IsEmpty(e2Keys.Intersect(e3Keys), "e2 ve e3 anahtarları çakışmaz");
            foreach (var (root, keys) in new[] { ("materials.room.e2", e2Keys), ("materials.room.e3", e3Keys) })
            foreach (var key in keys)
            {
                string P = root + "." + key;
                var m = RoomMat(key);
                if (m.HasProperty("_BaseColor_Value"))
                {
                    var tint = Hex(P + ".tint"); var got = m.GetColor("_BaseColor_Value");
                    Assert.Less(Mathf.Abs(tint.r - got.r) + Mathf.Abs(tint.g - got.g) + Mathf.Abs(tint.b - got.b), 1e-3f, key + " renk çarpanı");
                    continue;
                }
                var want = Hex(P + ".hex");
                var have = m.GetColor("_BaseColor");
                Assert.Less(Mathf.Abs(want.r - have.r) + Mathf.Abs(want.g - have.g) + Mathf.Abs(want.b - have.b), 1e-3f, key + " rengi");
                if (At(P + ".shader") != null)
                    Assert.AreEqual((string)At(P + ".shader"), m.shader.name, key + " shader (7. adım: PostWorld levhası ışıksız)");
                if (m.HasProperty("_Smoothness"))
                    Assert.AreEqual((float)At(P + ".smoothness"), m.GetFloat("_Smoothness"), 1e-4f, key + " pürüzsüzlük");
                if (At(P + ".occlusion") != null)
                    Assert.IsNull(m.GetTexture("_OcclusionMap"), key + ": Occlusion'sız oda kopyası");
                if (At(P + ".emission") is JArray em)
                {
                    var e = m.GetColor("_EmissionColor");
                    Assert.Less(Mathf.Abs((float)em[0] - e.r) + Mathf.Abs((float)em[1] - e.g) + Mathf.Abs((float)em[2] - e.b), 1e-3f, key + " ışıma (doğrusal)");
                    Assert.IsTrue(m.IsKeywordEnabled("_EMISSION"), key + " ışıma açık");
                }
            }
            // Kaynaklar değişmez (Giris ve öbür prefab'lar paylaşıyor)
            var olive = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Corrigible/Desk/Art/Rev3/Materials/paintOliveDark.mat");
            Assert.AreEqual("353B30", ColorUtility.ToHtmlStringRGB(olive.GetColor("_BaseColor")), "paintOliveDark.mat değişmedi");
            var krem = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Corrigible/Desk/Art/Rev6/Ek4/Menu/Materials/e4m_MAT05_krem.mat");
            Assert.IsNotNull(krem.GetTexture("_OcclusionMap"), "menünün kremi envK Occlusion'unu taşır");
        }

        /// <summary>
        /// 2a (K24) ve 2b (K27): duvar şablonu ve doktrin afişi tokendaki yerde ve ölçüde. Şablon ışıksız TMP (Distance Field), gövdesi
        /// (akıntı düzlemi) kapalı; afiş x ve y'de düzgün ölçekli, dört yazı satırının puntosu ve harf aralığı tokendan.
        /// </summary>
        [Test]
        public void Scene_Step2A_StencilAndPoster()
        {
            RequireScene();
            var stencil = T("Shell/Wall stencil");
            AssertPos(V3("layout3d.wallStencil.pos"), stencil, "Wall stencil");
            var text = stencil.Find("Body/TXT_Stencil").GetComponent<TMPro.TextMeshPro>();
            Assert.AreEqual((float)At("layout3d.wallStencil.fontSize"), text.fontSize, 1e-3f, "şablon punto");
            Assert.AreEqual((float)At("layout3d.wallStencil.cs"), text.characterSpacing, 1e-2f, "şablon harf aralığı");
            Assert.AreEqual((float)At("layout3d.wallStencil.rectH"), text.rectTransform.sizeDelta.y, 1e-4f, "şablon rect yüksekliği");
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(Hex("layout3d.wallStencil.colorFace")), ColorUtility.ToHtmlStringRGB(text.color), "şablon yüz rengi");
            Assert.IsFalse((bool)At("layout3d.wallStencil.lit"));
            StringAssert.DoesNotContain("Lit", text.fontSharedMaterial.shader.name, "şablon ışıksız TMP (K24, S-E2-6)");
            Assert.IsFalse(stencil.Find("Body").GetComponent<MeshRenderer>().enabled, "şablon gövdesi (stencilDrips) kapalı");
            // 6b: EN'de yazı düğümü x'te layout3d.wallStencil.enScaleX (LocVariant; TR 1): "KYGA / SHELTER 07" tasarımın genişliğinde
            var variant = stencil.GetComponent<LocVariant>();
            Assert.IsNotNull(variant, "şablonda LocVariant");
            var entry = Enumerable.Range(0, variant.Count).Select(variant.At).Single(e => e.target == text.transform);
            Assert.AreEqual(Vector3.one, entry.trScale, "TR ölçeği 1");
            Assert.AreEqual((float)At("layout3d.wallStencil.enScaleX"), entry.enScale.x, 1e-4f, "EN x ölçeği");
            Assert.AreEqual(1f, entry.enScale.y, 1e-6f); Assert.AreEqual(1f, entry.enScale.z, 1e-6f);
            Assert.AreEqual(Vector3.one, text.transform.localScale, "kayıtlı hâl TR");

            var poster = T("Shell/Doctrine poster");
            AssertPos(V3("layout3d.doctrinePoster.pos"), poster, "Doctrine poster");
            float s = (float)At("layout3d.doctrinePoster.scale");
            Assert.AreEqual(s, poster.localScale.x, 1e-4f, "afiş ölçeği x");
            Assert.AreEqual(s, poster.localScale.y, 1e-4f, "afiş ölçeği y (düzgün, K27)");
            // 2A düzeltmesi: afiş yazılarının puntosu ve harf aralığı DeskGame örneğinin geçersiz kılması (layout3d.doctrinePoster.text)
            var sizes = At("layout3d.doctrinePoster.text.fontSize");
            float cs = (float)At("layout3d.doctrinePoster.text.cs");
            for (int i = 0; i < 4; i++)
            {
                var line = poster.Find("Poster/Body/TXT_L" + (i + 1)).GetComponent<TMPro.TextMeshPro>();
                Assert.AreEqual((float)sizes[i], line.fontSize, 1e-4f, "afiş satırı " + (i + 1) + " punto");
                Assert.AreEqual(cs, line.characterSpacing, 1e-3f, "afiş satırı " + (i + 1) + " harf aralığı");
            }
        }

        /// <summary>
        /// 2c (K25, K26): KURTARILAN BÖLGELER panosu. Kök, gövde mesh'i (ceviz çerçeve + koyu mantar zemin), eski SM_Board yok (Ek 4 · E3 1a'da
        /// silindi; E2'de renderer'ları kapalıydı), çarpıştırıcı, şerit, 01/12 kutusu ve on iki yuva tokendan; her yuvada fiş (krem, regionCard ölçüsü) ve bağları; özgür kart
        /// düzgün ölçekli; çerçevenin sol ucu sol duvarın iç yüzünün en az 4 mm önünde. Pano lambası: çerezli spot, gölgesiz, tokendaki yerde,
        /// PoseLighting'e freedBoardLamp olarak bağlı, tarifte yalnız K1'de açık.
        /// </summary>
        [Test]
        public void Scene_Step2A_FreedBoardAndLamp()
        {
            RequireScene();
            var root = T("Shell/Freed board");
            AssertPos(V3("layout3d.freedBoard.rootPos"), root, "Freed board kökü");
            var gov = root.Find("Pano gövdesi");
            Assert.IsNotNull(gov, "Pano gövdesi");
            var gr = gov.GetComponent<MeshRenderer>();
            Assert.AreEqual(Rev6Ek4RoomMeshes.BoardMesh, gov.GetComponent<MeshFilter>().sharedMesh.name);
            // Ek 4 · E4 adım 10 R5 (oda_k1 §2.1 P1): sol, sağ ve üst iç pah koyu iç cevizde (üçüncü alt mesh), alt pah cevizde
            Assert.AreEqual(3, gov.GetComponent<MeshFilter>().sharedMesh.subMeshCount, "üç alt mesh: çerçeve, zemin, koyu iç pah");
            CollectionAssert.AreEqual(new[] { "ceviz", "mantarKoyu", "cevizIc" }, Rev6Ek4RoomMeshes.BoardSlotKeys(), "alt mesh sırası");
            CollectionAssert.AreEqual(new[] { RoomMat("ceviz"), RoomMat("mantarKoyu"), RoomMat("cevizIc") }, gr.sharedMaterials, "çerçeve ceviz, zemin koyu mantar, iç pah koyu ceviz");
            Assert.IsTrue(gr.enabled);
            Assert.IsNull(root.Find("CorkBoard/SM_Board"), "eski SM_Board silindi (Ek 4 · E3 1a; E2'de renderer'ları kapalıydı)");
            var gb = Aabb(Corners(gr.localBounds).Select(c => gov.TransformPoint(c)));
            var ox = At("layout3d.freedBoard.frame.outerX"); var oy = At("layout3d.freedBoard.frame.outerY");
            Assert.AreEqual((float)ox[0], gb.min.x, 1e-3f, "çerçeve sol"); Assert.AreEqual((float)ox[1], gb.max.x, 1e-3f, "çerçeve sağ");
            Assert.AreEqual((float)oy[0], gb.min.y, 1e-3f, "çerçeve alt"); Assert.AreEqual((float)oy[1], gb.max.y, 1e-3f, "çerçeve üst");
            Assert.GreaterOrEqual(gb.min.x - LeftWallX(), 0.004f, "çerçeve sol duvarın iç yüzünün önünde");
            Assert.AreEqual((float)At("layout3d.freedBoard.size")[0], gb.size.x, 1e-3f, "size = görünen çerçeve");
            var box = root.GetComponent<BoxCollider>();
            Assert.Less(Vector3.Distance(V3("layout3d.freedBoard.frame.collider.center"), box.center), PosTol, "çarpıştırıcı merkezi");
            Assert.Less(Vector3.Distance(V3("layout3d.freedBoard.frame.collider.size"), box.size), PosTol, "çarpıştırıcı ölçüsü");
            Assert.Less(Vector3.Distance(V3("layout3d.freedBoard.headerLocal"), root.Find("Başlık şeridi").localPosition), PosTol, "başlık şeridi");
            Assert.Less(Vector3.Distance(V3("layout3d.freedBoard.countBox.local"), root.Find("Sayı kutusu").localPosition), PosTol, "01/12 kutusu");
            Assert.AreEqual(RoomMat("kapakSiyah"), root.Find("Sayı kutusu/Body").GetComponent<MeshRenderer>().sharedMaterial);

            var board = root.GetComponent<FreedRegionsBoard>();
            var slots = new UnityEditor.SerializedObject(board).FindProperty("slots");
            var xs = ((JArray)At("layout3d.freedBoard.slotsLocal.x")).Select(v => (float)v).ToArray();
            var ys = ((JArray)At("layout3d.freedBoard.slotsLocal.y")).Select(v => (float)v).ToArray();
            float z = (float)At("layout3d.freedBoard.slotsLocal.z"), scale = (float)At("layout3d.freedBoard.freeCard.scale");
            var rc = At("layout3d.freedBoard.regionCard");
            Assert.AreEqual(xs.Length * ys.Length, slots.arraySize);
            for (int i = 0; i < slots.arraySize; i++)
            {
                var slot = root.Find("Slot " + (i + 1));
                Assert.Less(Vector3.Distance(new Vector3(xs[i % xs.Length], ys[i / xs.Length], z), slot.localPosition), PosTol, slot.name);
                var e = slots.GetArrayElementAtIndex(i);
                var strip = e.FindPropertyRelative("strip").objectReferenceValue as GameObject;
                Assert.IsNotNull(strip, slot.name + " fiş");
                Assert.IsTrue(strip.transform.IsChildOf(slot), slot.name + " fiş yuvada");
                var sb = strip.transform.Find("Body");
                Assert.AreEqual((float)rc[0], sb.localScale.x, 1e-4f); Assert.AreEqual((float)rc[1], sb.localScale.y, 1e-4f);
                Assert.IsNotNull(e.FindPropertyRelative("stripName").objectReferenceValue, slot.name + " fişin adı");
                Assert.IsNull(strip.GetComponentInChildren<Collider>(true), "fişte çarpıştırıcı yok (panonun kutusu üzerine gelmeyi alır)");
                var card = (Transform)e.FindPropertyRelative("card").objectReferenceValue;
                Assert.AreEqual(scale, card.Find("CorkCard").localScale.x, 1e-4f, slot.name + " özgür kart ölçeği");
                Assert.AreEqual(Rev6Ek4RoomMeshes.FreeCardMesh, card.Find("CorkCard/Body").GetComponent<MeshFilter>().sharedMesh.name, slot.name + " raptiyesiz özgür kart");
                CollectionAssert.Contains(card.Find("CorkCard/Body").GetComponent<MeshRenderer>().sharedMaterials, RoomMat("damgaHalka"), slot.name + " halka damga");
                Assert.Less(Vector3.Distance(slot.TransformPoint(new Vector3(0, (float)rc[1], 0)), card.position), PosTol, slot.name + " kart raptiyede döner");
                var pin = (GameObject)e.FindPropertyRelative("emptyPin").objectReferenceValue;
                Assert.AreEqual(RoomMat("raptiyeSiyah"), pin.GetComponent<MeshRenderer>().sharedMaterial, slot.name + " raptiye siyah");
                Assert.AreEqual(slot.TransformPoint(new Vector3(0, (float)rc[1], 0)).y, pin.transform.position.y, PosTol, slot.name + " raptiye fişin üst ortasında");
            }

            var lamp = T("Freed board lamp").GetComponent<Light>();
            AssertPos(V3("lights.freedBoardLamp.pos"), lamp.transform, "Freed board lamp");
            Assert.AreEqual(LightType.Spot, lamp.type);
            Assert.IsNotNull(lamp.cookie, "çerezli spot");
            Assert.AreEqual(LightShadows.None, lamp.shadows, "gölgesiz");
            Assert.AreEqual(Rev6Ek4RoomMeshes.FreedLampSpotAngle(), lamp.spotAngle, 0.01f, "koni çerezle aynı");
            var lighting = Room().GetComponentInChildren<PoseLighting>(true);
            Assert.IsTrue(Enumerable.Range(0, lighting.BindingCount).Select(lighting.BindingAt).Any(b => b.id == "freedBoardLamp" && b.light == lamp), "PoseLighting bağı");
            foreach (var entry in lighting.Recipe.Entries)
            {
                var st = entry.lights.Single(l => l.id == "freedBoardLamp");
                Assert.AreEqual(entry.pose == SiginakPose.Desk, st.on, "pano lambası yalnız K1'de: " + entry.pose);
                Assert.IsFalse(st.shadows, "pano lambası gölgesiz: " + entry.pose);
            }
        }

        // ================================================================== adım 2B

        static Material MatAt(string v) => v.Contains("/") ? UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(v)
            : UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(Rev6Ek4RoomMaterials.Dir + "/" + v + ".mat");

        /// <summary>Yerel köşelerin K1 piksel kutusu (sol üst köken): xMin, xMax, yMin, yMax.</summary>
        static (float x0, float x1, float y0, float y1) PxBox(Camera k1, IEnumerable<Vector3> world)
        {
            var p = world.Select(w => Rev6K1Camera.ToScreen(k1, w)).ToList();
            return (p.Min(q => q.x), p.Max(q => q.x), Rev6K1Camera.Height - p.Max(q => q.y), Rev6K1Camera.Height - p.Min(q => q.y));
        }

        static IEnumerable<Vector3> MeshCorners(Renderer r)
        {
            var b = r.localBounds;
            return Signs.Select(s => r.transform.TransformPoint(b.center + Vector3.Scale(b.extents, s))).ToList();
        }

        /// <summary>Yerel sınırın ön düzlemdeki dört köşesi (yerel z = <paramref name="localZ"/>): derin modelin görünen dış çizgisi.</summary>
        static IEnumerable<Vector3> FaceCorners(Renderer r, float localZ)
        {
            var b = r.localBounds;
            return new[] { -1f, 1f }.SelectMany(sx => new[] { -1f, 1f }.Select(sy =>
                r.transform.TransformPoint(new Vector3(b.center.x + sx * b.extents.x, b.center.y + sy * b.extents.y, localZ)))).ToList();
        }

        static void AssertPx(Camera k1, Renderer r, float x0, float x1, float y0, float y1, string what, float tol = 6) =>
            AssertPx(k1, MeshCorners(r), x0, x1, y0, y1, what, tol);

        /// <summary>
        /// Ek 4 · E3 1d (Q2 teyidi): duvar kutularının <c>layout3d.k1.wallBoxLiftM</c> kadar kaldırılmasının K1'deki karşılığı (px; köşelerin
        /// kaldırmadan önceki yerlerine göre v kaymasının ortalaması, o düzlemin derinliğinde ≈ 9,2 px). Tasarımın y hedefleri bu kadar yukarıda sınanır.
        /// </summary>
        float LiftPx(Camera k1, IEnumerable<Vector3> corners)
        {
            float lift = (float)At("layout3d.k1.wallBoxLiftM");
            return corners.Average(p => Rev6K1Camera.ToScreen(k1, p).y - Rev6K1Camera.ToScreen(k1, p - Vector3.up * lift).y);
        }

        /// <summary>Tasarımın K1 kutusu, y'de kaldırma kadar yukarıda (x aynı): "tasarım − kaldırma (Q2 teyidi)".</summary>
        void AssertLiftedPx(Camera k1, IEnumerable<Vector3> corners, float x0, float x1, float y0, float y1, string what)
        {
            var c = corners.ToList();
            float up = LiftPx(k1, c);
            AssertPx(k1, c, x0, x1, y0 - up, y1 - up, what + " (tasarım − kaldırma " + up.ToString("0.0") + " px, Q2 teyidi)");
        }

        static void AssertPx(Camera k1, IEnumerable<Vector3> corners, float x0, float x1, float y0, float y1, string what, float tol = 6)
        {
            var b = PxBox(k1, corners);
            string got = $"{b.x0:0.0}–{b.x1:0.0} × {b.y0:0.0}–{b.y1:0.0} (tasarım {x0}–{x1} × {y0}–{y1})";
            Assert.AreEqual(x0, b.x0, tol, what + " sol: " + got);
            Assert.AreEqual(x1, b.x1, tol, what + " sağ: " + got);
            Assert.AreEqual(y0, b.y0, tol, what + " üst: " + got);
            Assert.AreEqual(y1, b.y1, tol, what + " alt: " + got);
        }

        /// <summary>
        /// 2d (K28): YZ ALARMI kökü <c>layout3d.alarmBoard.pos</c>, eş ölçek <c>scale</c>; AlarmBoard gövdesinin yuvaları
        /// <c>layout3d.alarmBoard.materials</c> (DeskGame örneğinin geçersiz kılması; prefab varlığı değişmez); başlık ve not panoyla büyümez
        /// (dünya punto token); K1'de kutu tasarımın 625–915 × 278–476 px'inde, ±6 px; Ek 4 · E3 1d'den beri y'de kaldırma kadar
        /// (<c>layout3d.k1.wallBoxLiftM</c>, ≈ 9,2 px) yukarıda (Q2 teyidi: kutular tasarımdan bilerek yukarıda).
        /// </summary>
        [Test]
        public void Scene_Step2B_AlarmBoard()
        {
            RequireScene();
            var root = T("Shell/Alarm panel");
            AssertPos(V3("layout3d.alarmBoard.pos"), root, "Alarm panel");
            float s = (float)At("layout3d.alarmBoard.scale");
            Assert.Less(Vector3.Distance(Vector3.one * s, root.localScale), 1e-4f, "eş ölçek " + root.localScale.ToString("F4"));
            var body = root.Find("AlarmBoard/Body").GetComponent<MeshRenderer>();
            var src = UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(body);
            Assert.IsNotNull(src, "AlarmBoard örneği");
            var map = (JObject)At("layout3d.alarmBoard.materials");
            for (int i = 0; i < src.sharedMaterials.Length; i++)
            {
                var want = map.TryGetValue(src.sharedMaterials[i].name, out var v) ? MatAt((string)v) : src.sharedMaterials[i];
                Assert.AreSame(want, body.sharedMaterials[i], "yuva " + i + " (" + src.sharedMaterials[i].name + ")");
            }
            Assert.AreEqual("bakelite", src.sharedMaterials[0].name, "prefab varlığı değişmedi");
            foreach (var (n, key) in new[] { ("TXT_Title", "title"), ("TXT_Note", "note") })
            {
                var t = root.Find("AlarmBoard/Body/" + n).GetComponent<TMPro.TMP_Text>();
                Assert.AreEqual((float)At("layout3d.alarmBoard." + key + ".fontSize"), t.fontSize * t.transform.lossyScale.y, 1e-4f, n + " dünya punto");
                Assert.AreEqual((float)At("layout3d.alarmBoard." + key + ".cs"), t.characterSpacing, 1e-3f, n + " harf aralığı");
                Assert.IsNotNull(t.GetComponent<DeskLocText>(), n + " DeskLocText");
            }
            var k1 = Rev6K1Camera.Make(Rig());
            // Görünen dış çizgi: pirinç kenarın ön düzlemi (AlarmBoard yereli z −0,0475; sayaç modülü ve lamba önde çıkıntı)
            try { AssertLiftedPx(k1, FaceCorners(body, -0.0475f), 625, 915, 278, 476, "YZ ALARMI"); }
            finally { Rev6K1Camera.Release(k1); }
        }

        /// <summary>
        /// 2e (K29–K32): İFŞA kökü <c>layout3d.exposureBoard.pos</c>; çerçeve ve yüz token ölçüsünde, kutu derin (Frame z <c>frameZ</c>, Gövde
        /// <c>depthM</c>, duvara dayalı); altı hücre: CabLamp (halka <c>cellLens.ringMaterial</c>, ölçek <c>cellLens.scale</c>), kare amber kapak
        /// (<c>cellCap</c>), siper, rakam (DeskLocText'siz); sayı penceresi ve başlık; alt yuva (<c>exposure.window.sizeM</c>); tepe lambası
        /// (<c>layout3d.exposureBeacon</c>, mesh'ler Rev6Ek4RoomMeshes); eski KONUM lambası, levhası ve şerit hücreleri yok (Ek 4 · E3 1a); K1'de tasarımın
        /// px kutuları ±6 px; Ek 4 · E3 1d'den beri y hedefleri kaldırma kadar (<c>layout3d.k1.wallBoxLiftM</c>, her düzlemin derinliğinde
        /// ≈ 9,1–9,2 px) yukarıda, x hedefleri aynı (Q2 teyidi).
        /// </summary>
        [Test]
        public void Scene_Step2B_ExposureBoxAndBeacon()
        {
            RequireScene();
            var root = T("Shell/Exposure panel");
            AssertPos(V3("layout3d.exposureBoard.pos"), root, "Exposure panel");
            var panel = root.GetComponent<ExposurePanel>();
            var frame = root.Find("ExposureBoard/Frame");
            Assert.AreEqual((float)At("layout3d.exposureBoard.frameZ"), frame.localPosition.z, 1e-4f, "Frame z (kutunun ön yüzü)");
            var rim = (JArray)At("layout3d.exposureBoard.rim");
            var rimB = frame.Find("Rim/Body").GetComponent<Renderer>().bounds;
            Assert.AreEqual((float)rim[0], rimB.size.x, 0.002f, "çerçeve genişliği");
            Assert.AreEqual((float)rim[1], rimB.size.y, 0.002f, "çerçeve boyu");
            var gov = frame.Find("Gövde").GetComponent<Renderer>().bounds;
            Assert.AreEqual((float)At("layout3d.exposureBoard.depthM"), gov.size.z, 1e-3f, "gövde derinliği");
            Assert.AreEqual(2.30f, gov.max.z, 0.002f, "gövde duvara dayalı");
            Assert.AreEqual(gov.min.z, rimB.max.z, 0.002f, "çerçeve gövdenin önünde");
            // 7. adım (tur 9f): İFŞA gövdesi zeytinin koyu kopyasında (e2_ifsa_govde); YZ ALARMI zeytinde kalır
            var govde = RoomMat("ifsaGovde");
            foreach (var n in new[] { "Gövde", "Rim/Body", "Face/Body" })
                Assert.IsTrue(frame.Find(n).GetComponent<Renderer>().sharedMaterials.All(m => m == govde), n + ": e2_ifsa_govde");

            var so = new UnityEditor.SerializedObject(panel);
            var xs = ((JArray)At("layout3d.exposureBoard.inner.cellsX")).Select(x => (float)x).ToArray();
            Assert.AreEqual(xs.Length, panel.CellCount, "hücre sayısı");
            var lensScale = V3("exposure.cellLens.scale");
            var ring = MatAt((string)At("exposure.cellLens.ringMaterial"));
            var amber = RoomMat("ifsaKapakAmber");
            for (int i = 0; i < xs.Length; i++)
            {
                var cell = frame.Find("Hücreler/Hücre " + (i + 1));
                Assert.IsNotNull(cell, "Hücre " + (i + 1));
                Assert.AreEqual(xs[i], cell.localPosition.x, 1e-4f);
                var lens = (Renderer)so.FindProperty("cells").GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.AreSame(cell.Find("Lamba/Body/Lens").GetComponent<Renderer>(), lens, "mercek " + (i + 1));
                Assert.Less(Vector3.Distance(lensScale, cell.Find("Lamba").localScale), 1e-4f, "mercek ölçeği");
                Assert.AreSame(ring, cell.Find("Lamba/Body").GetComponent<Renderer>().sharedMaterial, "siyah halka");
                Assert.AreSame(panel.Cap(i), cell.Find("Kapak").GetComponent<Renderer>(), "kapak " + (i + 1));
                Assert.AreSame(amber, panel.Cap(i).sharedMaterial, "kapak amber");
                Assert.IsNull(panel.Cap(i).GetComponent<Collider>(), "kapakta çarpıştırıcı yok");
                Assert.IsNotNull(cell.Find("Siper"), "siper");
                var no = cell.Find("TXT_No").GetComponent<TMPro.TMP_Text>();
                Assert.AreEqual((i + 1).ToString(), no.text);
                Assert.IsNull(no.GetComponent<DeskLocText>(), "rakam çevrilmez");
                Assert.AreEqual((float)At("layout3d.exposureBoard.inner.numbers.fontSize"), no.fontSize * no.transform.lossyScale.y, 1e-4f, "rakam punto (K31, 14 px)");
            }
            Assert.AreSame(so.FindProperty("cellHigh").objectReferenceValue, so.FindProperty("cellLow").objectReferenceValue, "yanık mercek hep kırmızı (tasarım)");
            var count = panel.Count;
            Assert.AreEqual("TXT_Count", count.name);
            Assert.IsTrue(string.IsNullOrEmpty(count.text), "sayı penceresi sahnede boş (köprü yazar)");
            var title = frame.Find("Title plate/Body/TXT").GetComponent<TMPro.TMP_Text>();
            Assert.AreEqual("İFŞA", title.GetComponent<DeskLocText>().Source);
            Assert.AreSame(title, panel.Title, "başlık bağlı (dile göre harf aralığı)");
            Assert.AreEqual((float)At("layout3d.exposureBoard.inner.titlePlate.cs"), title.characterSpacing, 1e-3f, "kayıtlı (TR) harf aralığı");
            Assert.AreEqual(1f, title.transform.lossyScale.x, 1e-3f, "başlık yazısı ezilmez");
            Assert.AreEqual(1f, title.transform.lossyScale.y, 1e-3f, "başlık yazısı ezilmez");
            var ws = (JArray)At("exposure.window.sizeM");
            var glass = frame.Find("Window/Window glass/Body").GetComponent<Renderer>().bounds;
            Assert.AreEqual((float)ws[0], glass.size.x, 0.002f, "alt yuva genişliği");
            Assert.AreEqual((float)ws[1], glass.size.y, 0.002f, "alt yuva boyu");

            var beacon = (Renderer)so.FindProperty("beacon").objectReferenceValue;
            Assert.AreEqual(Rev6Ek4RoomMeshes.BeaconDomeMesh, beacon.GetComponent<MeshFilter>().sharedMesh.name, "kubbe mesh'i");
            Assert.AreEqual(Rev6Ek4RoomMeshes.BeaconBaseMesh, beacon.transform.parent.Find("Taban").GetComponent<MeshFilter>().sharedMesh.name, "taban mesh'i");
            Assert.AreSame(so.FindProperty("lampOff").objectReferenceValue, beacon.sharedMaterial, "kubbe sönük");
            AssertPos(V3("layout3d.exposureBeacon.pos"), beacon.transform.parent, "Tepe lambası");
            var glow = (Light)so.FindProperty("glow").objectReferenceValue;
            Assert.AreSame(beacon.transform, glow.transform.parent, "ışık kubbede");
            Assert.AreEqual((float)At("layout3d.exposureBeacon.glowRangeM"), glow.range, 1e-4f);
            Assert.AreEqual(LightShadows.None, glow.shadows);

            // Ek 4 · E3 1a (Ek4-S33/S40): çizilmeyen eski şerit hücreleri (on hücrenin hepsi), KONUM lambası ve levhası silindi
            for (int i = 0; i < 10; i++)
                Assert.IsNull(root.Find("ExposureBoard/Body/Step_" + i), "eski şerit hücresi " + i + " silindi (E3 1a)");
            Assert.IsNull(root.Find("ExposureBoard/Body/Lamp"), "eski KONUM lambası silindi (E3 1a)");
            Assert.IsNull(frame.Find("Beacon plate"), "KONUM levhası silindi (K32; E3 1a)");

            var k1 = Rev6K1Camera.Make(Rig());
            try
            {
                AssertLiftedPx(k1, MeshCorners(frame.Find("Rim/Body").GetComponent<Renderer>()), 977, 1228, 276, 477, "İFŞA kutusu");
                AssertLiftedPx(k1, MeshCorners(frame.Find("Title plate/Body").GetComponent<Renderer>()), 996, 1112, 289, 315, "başlık plakası");
                AssertLiftedPx(k1, MeshCorners(frame.Find("Sayı penceresi/Cam").GetComponent<Renderer>()), 1146, 1211, 290, 315, "sayı penceresi");
                AssertLiftedPx(k1, MeshCorners(frame.Find("Window/Window glass/Body").GetComponent<Renderer>()), 1000, 1205, 420, 452, "alt yuva");
                AssertLiftedPx(k1, MeshCorners(beacon), 1085, 1115, 238, 266, "tepe lambası camı");
                float[] lampX = { 1003, 1043, 1082, 1121, 1160, 1199 };
                for (int i = 0; i < 6; i++)
                {
                    var c = Rev6K1Camera.ToScreen(k1, panel.Cap(i).bounds.center);
                    var lc = ((Renderer)so.FindProperty("cells").GetArrayElementAtIndex(i).objectReferenceValue).bounds.center;
                    var l = Rev6K1Camera.ToScreen(k1, lc);
                    float up = LiftPx(k1, new[] { lc });
                    Assert.AreEqual(lampX[i], l.x, 6, "lamba " + (i + 1) + " x");
                    Assert.AreEqual(373 - up, Rev6K1Camera.Height - l.y, 6, "lamba " + (i + 1) + " y (tasarım − kaldırma " + up.ToString("0.0") + " px, Q2 teyidi)");
                    Assert.AreEqual(l.x, c.x, 2, "kapak merceğin önünde " + (i + 1));
                }

                // 2B düzeltmesi: EN'de "EXPOSURE" tasarımdaki gibi plakaya iki yanda ≈ 5 px payla basılı (harf aralığı csEn, punto aynı);
                // TR'ye dönünce kayıtlı aralık geri gelir
                var plate = PxBox(k1, MeshCorners(frame.Find("Title plate/Body").GetComponent<Renderer>()));
                var inkEn = (JArray)At("layout3d.exposureBoard.inner.titlePlate.inkPxEn");
                string trText = title.text;
                try
                {
                    var tr = InkPx(k1, title);
                    title.text = DeskLoc.Instance.In("İFŞA", Corrigible.Core.Loc.English);
                    panel.ApplyLanguage(true);
                    Assert.AreEqual((float)At("layout3d.exposureBoard.inner.titlePlate.csEn"), title.characterSpacing, 1e-3f, "EN harf aralığı");
                    var en = InkPx(k1, title);
                    Debug.Log($"[Rev6Ek4RoomLayoutTests] başlık mürekkebi K1: TR {tr.x0:0.0}–{tr.x1:0.0} · EN {en.x0:0.0}–{en.x1:0.0} ({en.x1 - en.x0 + 1:0.0} px) × {en.y0:0.0}–{en.y1:0.0}; plaka {plate.x0:0.0}–{plate.x1:0.0}");
                    Assert.AreEqual((float)inkEn[0], en.x0, 2, "EXPOSURE sol kenarı (tasarım K1-EN)");
                    Assert.AreEqual((float)inkEn[1], en.x1, 2, "EXPOSURE sağ kenarı (tasarım K1-EN)");
                    Assert.GreaterOrEqual(en.x0 - plate.x0, 3f, "EXPOSURE plakanın solunda pay bırakır");
                    Assert.GreaterOrEqual(plate.x1 - en.x1, 3f, "EXPOSURE plakanın sağında pay bırakır");
                    Assert.AreEqual((float)At("layout3d.exposureBoard.inner.titlePlate.capPx"), en.y1 - en.y0, 1.5f, "EN büyük harf TR puntosuyla (capPx)");
                    panel.ApplyLanguage(false);
                    Assert.AreEqual((float)At("layout3d.exposureBoard.inner.titlePlate.cs"), title.characterSpacing, 1e-3f, "TR'ye dönünce harf aralığı");
                }
                finally
                {
                    title.text = trText;
                    panel.ApplyLanguage(false);
                    title.ForceMeshUpdate();
                }
            }
            finally { Rev6K1Camera.Release(k1); }
        }

        // ================================================================== adım 3A

        /// <summary>Prefab örneğindeki renderer'ın yuvaları: prefab kaynağının malzeme adı token haritasındaysa oda malzemesi, değilse kaynağınki.</summary>
        static void AssertSlots(MeshRenderer r, JObject map, string what, JObject bySlot = null)
        {
            var src = UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(r);
            Assert.IsNotNull(src, what + ": prefab örneği");
            for (int i = 0; i < src.sharedMaterials.Length; i++)
            {
                var want = bySlot != null && bySlot.TryGetValue(i.ToString(), out var sv) ? MatAt((string)sv)
                    : map.TryGetValue(src.sharedMaterials[i].name, out var v) ? MatAt((string)v) : src.sharedMaterials[i];
                Assert.IsNotNull(want, what + " yuva " + i);
                Assert.AreSame(want, r.sharedMaterials[i], what + " yuva " + i + " (" + src.sharedMaterials[i].name + ")");
            }
            foreach (var p in map.Properties())
                Assert.IsTrue(src.sharedMaterials.Any(m => m.name == p.Name), what + ": prefab varlığında " + p.Name + " yuvası (varlık değişmedi)");
        }

        /// <summary>
        /// 3a (K16): sayaç rafının kökü <c>layout3d.counterBank</c> (yer, eş ölçek, ön-alt kenar ±2 mm, CounterRack yuvaları). 3b (K15, K34): anahtar
        /// rayı <c>layout3d.keyRail</c> (yer, eş ölçek, yuvalar, üç tuş eşit adımla); yazılar otomatik boyutsuz, dünya puntosu ve harf aralığı
        /// token; K1'de kapak merkezleri uygulanan değerin ±2 px'inde (analizin tahmininin ±10 px'inde), büyük harf capPx ± 1, taban ± 1,5, mürekkep ortası ± 3 px; etkin tuşun
        /// mücevheri tokenla sönük (<c>stationKey.activeJewelLit</c>).
        /// </summary>
        [Test]
        public void Scene_Step3A_CounterBankAndKeyRail()
        {
            RequireScene();
            var bank = T("Desk/Counter bank");
            AssertPos(V3("layout3d.counterBank.pos"), bank, "Counter bank");
            float s = (float)At("layout3d.counterBank.scale");
            Assert.Less(Vector3.Distance(Vector3.one * s, bank.localScale), 1e-4f, "sayaç rafı eş ölçek " + bank.localScale.ToString("F4"));
            var rackBody = bank.Find("CounterRack/Body").GetComponent<MeshRenderer>();
            AssertSlots(rackBody, (JObject)At("layout3d.counterBank.materials"), "CounterRack", At("layout3d.counterBank.materialSlots") as JObject);
            var lb = rackBody.GetComponent<MeshFilter>().sharedMesh.bounds;
            var front = rackBody.transform.TransformPoint(new Vector3(lb.center.x, lb.min.y, lb.min.z));
            Assert.Less(Vector3.Distance(V3("layout3d.counterBank.frontBottomEdge"), front), 0.002f, "rafın ön-alt kenarı " + front.ToString("F4"));
            var slips = bank.GetComponentsInChildren<DeltaSlip>(true);
            Assert.AreEqual(5, slips.Length, "beş Delta fişi (sayaç rayı: FON'unki kalktı)");
            foreach (var d in slips)
                Assert.AreEqual((float)At("layout3d.counterBank.deltaSlip.scale"), d.transform.localScale.x, 1e-5f, d.transform.parent.name + " Delta fişi yerel ölçeği");

            const string P = "layout3d.keyRail.";
            var rail = T("Desk/Key rail");
            AssertPos(V3(P + "pos"), rail, "Key rail");
            float rs = (float)At(P + "scale");
            Assert.Less(Vector3.Distance(Vector3.one * rs, rail.localScale), 1e-4f, "ray eş ölçek " + rail.localScale.ToString("F4"));
            var railBody = rail.Find("KeyRail/Body").GetComponent<MeshRenderer>();
            AssertSlots(railBody, (JObject)At(P + "materials"), "KeyRail");
            var keys = rail.GetComponent<StationKeyRail>();
            Assert.AreEqual((int)At(P + "keys"), keys.Count, "tuş sayısı");
            for (int i = 1; i < keys.Count; i++)
                Assert.AreEqual((float)At(P + "pitch"), keys[i].transform.position.x - keys[i - 1].transform.position.x, 0.001f, "tuş adımı (dünya)");
            Assert.AreSame(keys[(int)At(P + "doorKeyIndex")], keys[StationKeyRail.Door], "doorKeyIndex = KAPI");
            var theme = SiginakTheme.Active;
            Assert.IsFalse(StationKey.ActiveJewelLit(theme), "K34: etkin tuşun mücevheri sönük (stationKey.activeJewelLit)");

            var labels = new[] { "TXT_Key_0", "TXT_Key_2", "TXT_Key_3" }.Select(n => railBody.transform.Find(n).GetComponent<TMPro.TMP_Text>()).ToList();
            foreach (var t in labels)
            {
                Assert.IsFalse(t.enableAutoSizing, t.name + ": otomatik boyut kapalı (§2.8)");
                Assert.AreEqual((float)At(P + "labels.fontSize"), t.fontSize * t.transform.lossyScale.y, 1e-4f, t.name + " dünya punto");
                Assert.AreEqual((float)At(P + "labels.cs"), t.characterSpacing, 1e-3f, t.name + " harf aralığı");
                Assert.IsNotNull(t.GetComponent<DeskLocText>(), t.name + " DeskLocText");
            }
            var k1 = Rev6K1Camera.Make(Rig());
            try
            {
                // uygulanan kapak merkezleri ±2 px (çapa 6 ve 9'a göre ayarlı); analizin tahmini ±10 px
                var caps = (JArray)At(P + "capCentersPx");
                var plan = (JArray)At(P + "capCentersPxAnaliz");
                var names = new[] { "Key 2", "Key 4", "Key Home" };
                for (int i = 0; i < names.Length; i++)
                {
                    var cap = rail.Find(names[i] + "/KeyKey/Body/Cap").GetComponent<MeshRenderer>();
                    var p = Rev6K1Camera.ToScreen(k1, cap.bounds.center);
                    Assert.AreEqual((float)caps[i][0], p.x, 2, names[i] + " kapak merkezi x");
                    Assert.AreEqual((float)caps[i][1], Rev6K1Camera.Height - p.y, 2, names[i] + " kapak merkezi y");
                    Assert.AreEqual((float)plan[i][0], p.x, 10, names[i] + " kapak merkezi x (analiz)");
                    Assert.AreEqual((float)plan[i][1], Rev6K1Camera.Height - p.y, 10, names[i] + " kapak merkezi y (analiz)");
                }
                foreach (var t in labels)
                {
                    var b = InkPx(k1, t);
                    var ink = (JArray)At(P + "labels.inkPx")[t.text];
                    Assert.IsNotNull(ink, "inkPx " + t.text);
                    Assert.AreEqual(((float)ink[0] + (float)ink[1]) / 2, (b.x0 + b.x1) / 2, 3, t.text + " mürekkep ortası " + b.x0.ToString("0.0") + "–" + b.x1.ToString("0.0"));
                    Assert.AreEqual((float)At(P + "labels.baselinePx"), b.y1, 1.5f, t.text + " taban");
                    if (t.text == "KAPI") Assert.AreEqual((float)At(P + "labels.capPx"), b.y1 - b.y0, 1f, "KAPI büyük harf");
                }
            }
            finally { Rev6K1Camera.Release(k1); }
        }

        /// <summary>
        /// 3c (K14, K38): teleks kökü <c>layout3d.teleprinter</c> (yer, yaw), model × <c>modelScale</c> (yer 1.4 × ölçek), kâğıt yolu 1.4 + <c>paperShift</c>
        /// + <c>paperX</c> (silindirde x), rulo masada (x, z × ölçek), kutu × ölçek, TELEKS levhası silindi (E3 1a; ölçekli kayıtlarda da yok), fiş dil pozunda; fiş çapaları token. 3d (K13, K39): tepsi
        /// <c>layout3d.paperTray</c> (yer, yaw 356, ölçek 1, yuvalar), dik levha (krem, çarpıştırıcısız, iki ayak), yazı CP-Regular, punto ve harf
        /// aralığı token, DeskLocText "EVRAK"; K1'de levha boxPx ± 6, yazının büyük harfi capPx ± 1, genişliği inkPx ± 3. 3e (K12, K33): şalterin
        /// yeri değişmedi, kapak ve plaka yuvaları <c>layout3d.shiftSwitch.materials</c>.
        /// </summary>
        [Test]
        public void Scene_Step3A_TeleprinterTrayAndSwitch()
        {
            RequireScene();
            const string P = "layout3d.teleprinter.";
            var tp = T("Desk/Teleprinter");
            AssertPos(V3(P + "pos"), tp, "Teleprinter");
            AssertYaw((float)At(P + "yawDeg"), tp, "Teleprinter");
            float s = (float)At(P + "modelScale");
            var model = tp.Find("Typewriter_FBX_Unity");
            Assert.Less(Vector3.Distance(Vector3.one * s, model.localScale), 1e-5f, "model ölçeği");
            Assert.Less(Vector3.Distance(V3(P + "modelLocal1_4") * s, model.localPosition), 1e-4f, "model yeri 1.4 × ölçek");
            var shift = V3(P + "paperShift");
            var platen = V3(P + "platenLocal1_4");
            Assert.Less(Vector3.Distance(platen * (s - 1), shift), 1e-5f, "paperShift = (ölçek − 1) × silindir");
            var pl = model.Find("component_005_low").GetComponent<MeshFilter>();
            Assert.Less(Vector3.Distance(platen * s, tp.InverseTransformPoint(pl.transform.TransformPoint(pl.sharedMesh.bounds.center))), 0.0005f, "silindirin merkezi ölçekle kaydı");
            // kâğıt yolu silindirde tasarımın yerine kayar (paperX, Teleprinter yereli x)
            var along = Vector3.right * (float)At(P + "paperX");
            foreach (var p in ((JObject)At(P + "childrenLocal1_4")).Properties())
                Assert.Less(Vector3.Distance(new Vector3((float)p.Value[0], (float)p.Value[1], (float)p.Value[2]) + shift + along, tp.Find(p.Name).localPosition), 1e-4f, p.Name + ": 1.4 + kayma + paperX");
            // Ek 4 · E3 1abc düzeltmesi: ölçekli kayıtların her biri daktilonun var olan bir çocuğu (silinen TELEKS levhasının kaydı kalmaz)
            foreach (var p in ((JObject)At(P + "scaledLocal1_4")).Properties())
                Assert.IsNotNull(tp.Find(p.Name), P + "scaledLocal1_4: " + p.Name + " daktilonun çocuğu");
            var roll = (JArray)At(P + "scaledLocal1_4")["Paper roll"];
            Assert.Less(Vector3.Distance(new Vector3((float)roll[0] * s, (float)roll[1], (float)roll[2] * s) + along, tp.Find("Paper roll").localPosition), 1e-4f, "rulo masada (x, z × ölçek; + paperX)");
            var exitLocal = SiginakTheme.Active.Vector("shiftClose.slip.typewriterLocalExit");
            Assert.AreEqual((float)At("_was_1_5")["shiftClose.slip.typewriterLocalExit"][0] + shift.x + along.x, exitLocal.x, 1e-5f, "fiş çapası = 1.4 + kayma + paperX");
            var box = tp.GetComponent<BoxCollider>();
            Assert.Less(Vector3.Distance(V3(P + "collider1_4.center") * s, box.center), 1e-4f, "kutu merkezi × ölçek");
            Assert.Less(Vector3.Distance(V3(P + "collider1_4.size") * s, box.size), 1e-4f, "kutu ölçüsü × ölçek");
            foreach (var n in ((JArray)At(P + "hidden")).Select(x => (string)x))
                Assert.IsFalse(tp.Find(n).gameObject.activeSelf, n + " kapalı (K38)");
            var theme = SiginakTheme.Active;
            Assert.Less(Vector3.Distance(theme.Vector("shiftClose.slip.typewriterLocalExit"), tp.InverseTransformPoint(tp.Find("Slip feed/SlipExit").position)), 0.0005f, "SlipExit token");
            var paper = Room().GetComponentsInChildren<ShiftReceiptPaper>(true).Single();
            Assert.Less(Vector3.Distance(paper.TongueTarget.position, paper.transform.position), 1e-4f, "fiş dil pozunda");

            const string Q = "layout3d.paperTray.";
            var tray = T("Desk/Paper tray");
            AssertPos(V3(Q + "pos"), tray, "Paper tray");
            AssertYaw((float)At(Q + "yawDeg"), tray, "Paper tray (döndürülmedi, K13)");
            Assert.Less(Vector3.Distance(Vector3.one, tray.localScale), 1e-5f, "tepsi ölçek 1");
            AssertSlots(tray.Find("PaperTray/Body").GetComponent<MeshRenderer>(), (JObject)At(Q + "materials"), "PaperTray");
            var sign = tray.Find("EVRAK levhası");
            Assert.IsNotNull(sign, "dik levha (K39)");
            Assert.IsEmpty(sign.GetComponentsInChildren<Collider>(true), "levha çarpıştırıcısız (tepsi tıkını bozmaz)");
            Assert.AreSame(MatAt((string)At(Q + "sign.material")), sign.Find("Levha").GetComponent<MeshRenderer>().sharedMaterial, "levha krem emaye");
            Assert.IsNotNull(sign.Find("Ayak sol"), "sol ayak");
            Assert.IsNotNull(sign.Find("Ayak sağ"), "sağ ayak");
            Assert.AreEqual((float)At(Q + "sign.tiltDeg"), Mathf.DeltaAngle(0, sign.eulerAngles.x), 0.1f, "geriye yatık");
            Assert.AreEqual((float)At(Q + "sign.worldYawDeg"), Mathf.DeltaAngle(0, sign.eulerAngles.y), 0.1f, "dünyada eksene paralel");
            var text = sign.Find("TXT_Levha").GetComponent<TMPro.TMP_Text>();
            Assert.AreEqual((string)At(Q + "sign.text.font"), text.font.name, "CP 400 (K39)");
            Assert.AreEqual((float)At(Q + "sign.text.fontSize"), text.fontSize * text.transform.lossyScale.y, 1e-4f, "levha punto");
            Assert.AreEqual((float)At(Q + "sign.text.cs"), text.characterSpacing, 1e-3f, "levha harf aralığı");
            Assert.AreEqual("EVRAK", text.GetComponent<DeskLocText>().Source, "DeskLocText EVRAK (EN PAPERS tabloda)");
            var k1 = Rev6K1Camera.Make(Rig());
            try
            {
                var bp = (JArray)At(Q + "sign.boxPx");
                AssertPx(k1, sign.Find("Levha").GetComponent<MeshRenderer>(), (float)bp[0], (float)bp[1], (float)bp[2], (float)bp[3], "EVRAK levhası");
                var b = InkPx(k1, text);
                var ink = (JArray)At(Q + "sign.text.inkPx");
                Assert.AreEqual((float)At(Q + "sign.text.capPx"), b.y1 - b.y0, 1f, "EVRAK büyük harf");
                Assert.AreEqual((float)ink[1] - (float)ink[0], b.x1 - b.x0, 3f, "EVRAK genişlik " + b.x0.ToString("0.0") + "–" + b.x1.ToString("0.0"));
                Assert.AreEqual((float)At(Q + "sign.text.baselinePx"), b.y1, 1.5f, "EVRAK taban");
            }
            finally { Rev6K1Camera.Release(k1); }

            var sw = T("Desk/Shift switch");
            // K12: yer değişmez (8b'de 1.4 değeri tokena yazıldı: layout3d.shiftSwitch.pos / yawDeg)
            AssertPos(V3("layout3d.shiftSwitch.pos"), sw, "Shift switch (K12: yer değişmez)");
            AssertYaw((float)At("layout3d.shiftSwitch.yawDeg"), sw, "Shift switch");
            foreach (var p in ((JObject)At("layout3d.shiftSwitch.materials")).Properties())
                AssertSlots(sw.Find("ShiftSwitch/" + p.Name).GetComponent<MeshRenderer>(), (JObject)p.Value, "ShiftSwitch/" + p.Name);
            Assert.IsFalse(theme.Bool("shiftClose.states.ready.plate2Shown", true), "K33: hazırda ikinci satır plakada görünmez");
        }

        /// <summary>
        /// 3A düzeltmesi (doğrulayıcı bulgusu 1): K1'de EVRAK tepsisinin görünen yeri tepsiye tıklanır. Vardiya şalterinin çarpıştırıcısı
        /// iki kutu (gövde, üst yüzü y 0,09; kapak ve kol), kapağın üstündeki boşluğu kapsamaz (eskiden tek kutu y 0,20'ye dek tepsinin sağ
        /// yarısını örtüyordu). Tepsi kutusunun ızgarası (21 × 11, kutunun orta yüksekliği): şalterin ağları ışını noktadan önce kesmiyorsa
        /// ilk çarpan tepsi (≥ %97), kesiyorsa şalter (hepsi); tepsinin ortası ve sağ yarısı tepsiye, kapak, plaka, kol ve hazır lambası
        /// şaltere düşer. Düzenleme kipi fiziği (<see cref="Physics.SyncTransforms"/>).
        /// </summary>
        [Test]
        public void Scene_Step3A_TrayClickableBesideSwitchInK1()
        {
            RequireScene();
            var tray = T("Desk/Paper tray");
            var sw = T("Desk/Shift switch");
            var trayBox = tray.GetComponent<BoxCollider>();
            Assert.IsNotNull(trayBox, "tepsinin çarpıştırıcısı");
            var boxes = sw.GetComponents<BoxCollider>();
            Assert.AreEqual(2, boxes.Length, "şalter: gövde ve kapak kutusu");
            // 8b: iki kutu layout3d.shiftSwitch.colliders'ta (gövde, kapak; Shift switch yereli)
            foreach (var (box, key) in new[] { (boxes[0], "body"), (boxes[1], "cover") })
            {
                Assert.Less(Vector3.Distance(V3("layout3d.shiftSwitch.colliders." + key + ".center"), box.center), 1e-4f, key + " kutusunun merkezi " + box.center.ToString("F4"));
                Assert.Less(Vector3.Distance(V3("layout3d.shiftSwitch.colliders." + key + ".size"), box.size), 1e-4f, key + " kutusunun ölçüsü " + box.size.ToString("F4"));
            }
            var tris = new List<Vector3>();
            foreach (var mr in sw.GetComponentsInChildren<MeshRenderer>(false))
            {
                var mf = mr.GetComponent<MeshFilter>();
                if (!mr.enabled || mf == null || mf.sharedMesh == null) continue;
                var v = mf.sharedMesh.vertices;
                tris.AddRange(mf.sharedMesh.triangles.Select(i => mr.transform.TransformPoint(v[i])));
            }
            Assert.Greater(tris.Count, 0, "şalterin ağları");
            Physics.SyncTransforms();
            var k1 = Rev6K1Camera.Make(Rig());
            try
            {
                Ray RayTo(Vector3 world) => k1.ScreenPointToRay(k1.WorldToScreenPoint(world));
                Collider FirstHit(Ray ray)
                {
                    var hits = Physics.RaycastAll(ray, 10f);
                    return hits.Length == 0 ? null : hits.OrderBy(h => h.distance).First().collider;
                }
                string ScreenPx(Vector3 world)
                {
                    var p = k1.WorldToScreenPoint(world);
                    return "(" + p.x.ToString("0") + ", " + (Rev6K1Camera.Height - p.y).ToString("0") + ")";
                }
                int free = 0, freeTray = 0, covered = 0;
                var through = new List<string>();
                for (int i = 0; i <= 20; i++)
                    for (int k = 0; k <= 10; k++)
                    {
                        var local = trayBox.center + Vector3.Scale(trayBox.size, new Vector3(i / 20f - 0.5f, 0, k / 10f - 0.5f));
                        var world = tray.TransformPoint(local);
                        var ray = RayTo(world);
                        var first = FirstHit(ray);
                        if (MeshHit(tris, ray) < Vector3.Distance(ray.origin, world))
                        {
                            covered++;
                            if (first == null || first.transform != sw) through.Add(ScreenPx(world) + " → " + (first != null ? first.name : "yok"));
                        }
                        else
                        {
                            free++;
                            if (first == trayBox) freeTray++;
                        }
                    }
                Assert.IsEmpty(through, "görünen şalterden ışın geçmez");
                Assert.Greater(free, 150, "tepsinin görünen noktaları (" + free + ", şalterin arkasında " + covered + ")");
                Assert.GreaterOrEqual(freeTray, Mathf.CeilToInt(0.97f * free),
                    "tepsinin görünen noktalarının ≥ %97'si tepsiye tıklanır: " + freeTray + " / " + free);
                foreach (var lx in new[] { 0f, 0.08f })
                {
                    var world = tray.TransformPoint(new Vector3(lx, trayBox.center.y, 0));
                    var first = FirstHit(RayTo(world));
                    Assert.AreSame(trayBox, first, "tepsi yerel x " + lx + " " + ScreenPx(world) + " → " + (first != null ? first.name : "yok"));
                }
                foreach (var name in new[] { "ShiftSwitch/Body/Cover", "ShiftSwitch/Body/TXT_Plate", "ShiftSwitch/Body/Lever", "ShiftSwitch/Body/ReadyLamp" })
                {
                    var b = sw.Find(name).GetComponent<Renderer>().bounds;
                    var world = name.EndsWith("Cover") ? new Vector3(b.center.x, b.max.y - 0.005f, b.center.z) : b.center;
                    var first = FirstHit(RayTo(world));
                    Assert.IsTrue(first != null && first.transform == sw, name + " " + ScreenPx(world) + " şaltere tıklanır → " + (first != null ? first.name : "yok"));
                }
            }
            finally { Rev6K1Camera.Release(k1); }
        }

        // ================================================================== Ek 4 · E3 adım 7

        /// <summary>
        /// E3 7b (geliştiricinin (e) cevabı, Ek4-S42/S43; cevap Q5: K1 öncelikli): alçak EVRAK tepsisi. PaperTray örneğinin Body'si
        /// <c>e3_evrak_tepsi</c> (boy <c>layout3d.paperTray.model.size</c>, ≈ 45 mm; PaperTray.obj ve prefab değişmez), kök
        /// <c>layout3d.paperTray.pos</c>, ölçek 1, yaw 356; kutu <c>model.collider</c>; kâğıt bloğunun yuvaları <c>e3_evrak_kagit</c>; ön EVRAK
        /// etiketi (TXT_Label) ve sol öndeki amber lamba tokendan; tepsiye konan kâğıtlar ve çapaları bloğun üstüne <c>topDelta</c> kadar
        /// kalktı; arka dik levha yeni arka kenarda, ayakları dudağa iner. K1'de ön sol üst/alt ve arka sol üst köşe fitPx ±6; ön etiketin
        /// kutusu x'te tasarımın 1545–1616'sına ±6 ve şalterin örtmediği kesri ≥ hedefin kesrinin (0,435) yarısı (adım 0 SORU'sunun
        /// varsayılanı; şalterin gövdesi K1'de tasarımdan ≈ 10 px yukarıda, K12).
        /// </summary>
        [Test]
        public void Scene_E3Step7_LowEvrakTray()
        {
            RequireScene();
            const string Q = "layout3d.paperTray.";
            var tray = T("Desk/Paper tray");
            AssertPos(V3(Q + "pos"), tray, "Paper tray");
            AssertYaw((float)At(Q + "yawDeg"), tray, "Paper tray");
            Assert.Less(Vector3.Distance(Vector3.one, tray.localScale), 1e-5f, "ölçek 1");
            var body = tray.Find("PaperTray/Body");
            var mesh = body.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreSame(Rev6Ek4RoomMeshes.LoadEvrakTray(), mesh, "Body mesh'i e3_evrak_tepsi (örneğin geçersiz kılması)");
            var size = V3(Q + "model.size");
            Assert.AreEqual(0.045f, size.y, 1e-4f, "≈ 45 mm");
            Assert.AreEqual(size.x, mesh.bounds.size.x, 1e-3f, "genişlik");
            Assert.AreEqual(size.y, mesh.bounds.size.y, 1e-4f, "yükseklik");
            Assert.AreEqual(5, mesh.subMeshCount, "Rev3 gövdesinin yuva sırası");
            var src = UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(body.GetComponent<MeshFilter>());
            Assert.AreNotSame(mesh, src.sharedMesh, "prefab varlığı Rev3 mesh'inde kaldı");
            AssertSlots(body.GetComponent<MeshRenderer>(), (JObject)At(Q + "materials"), "PaperTray");
            var box = tray.GetComponent<BoxCollider>();
            Assert.Less(Vector3.Distance(V3(Q + "model.collider.center"), box.center), 1e-5f, "kutu merkezi");
            Assert.Less(Vector3.Distance(V3(Q + "model.collider.size"), box.size), 1e-5f, "kutu ölçüsü");
            var lamp = tray.Find("EVRAK lamp");
            Assert.Less(Vector3.Distance(V3("shiftClose.evrakLamp.localPos"), lamp.localPosition), 1e-5f, "lamba yeri");
            Assert.AreEqual((float)At("shiftClose.evrakLamp.scale"), lamp.localScale.x, 1e-5f, "lamba ölçeği");
            Assert.Less(lamp.localPosition.z, -size.z / 2, "lamba ön yüzün önünde");
            var label = body.Find("TXT_Label").GetComponent<TMPro.TMP_Text>();
            Assert.Less(Vector3.Distance(V3(Q + "model.frontLabel.text.pos"), label.transform.localPosition), 1e-5f, "ön etiketin yazısı");
            Assert.AreEqual((float)At(Q + "model.frontLabel.text.fontSize"), label.fontSize, 1e-5f);
            Assert.Less(label.transform.localPosition.z, -size.z / 2, "yazı ön yüzün önünde");
            // tepsiye konan kâğıtlar bloğun üstünde (Rev3 değerleri + topDelta)
            float dy = (float)At(Q + "model.block.topDelta"), top = (float)At(Q + "model.block.top");
            foreach (var (name, y0) in new[] { ("Report sheet", 0.0285f), ("Filed slip", 0.03f), ("Olay tutanağı dinlenme", 0.034f), ("Olay tutanağı", 0.034f),
                         ("Sunucu ödülü çapası", 0.0355f), ("Sunucu ödülü", 0.0355f) })
            {
                var c = tray.Find(name);
                Assert.AreEqual(y0 + dy, c.localPosition.y, 1e-5f, name + " bloğun üstüne kalktı");
                Assert.Greater(c.localPosition.y, top - 1e-4f, name + " bloğun üstünde");
            }
            // arka dik levha yeni arka kenarda, ayakları dudağa iner (± 1 mm)
            var sign = tray.Find("EVRAK levhası");
            Assert.Less(Vector3.Distance(V3(Q + "sign.local.pos"), sign.localPosition), 1e-5f, "levha yeri");
            Assert.Greater(sign.localPosition.z, size.z / 2 - (float)At(Q + "model.wall") - 1e-4f, "levha arka duvarın üstünde");
            foreach (var ln in new[] { "Ayak sol", "Ayak sağ" })
            {
                var leg = sign.Find(ln);
                var bottom = leg.TransformPoint(new Vector3(0, -0.5f, 0));
                Assert.AreEqual(tray.position.y + size.y, bottom.y, 0.001f, ln + " dudağa iner");
            }

            var tris = new List<Vector3>();
            foreach (var mr in T("Desk/Shift switch").GetComponentsInChildren<MeshRenderer>(false))
            {
                var mf = mr.GetComponent<MeshFilter>();
                if (!mr.enabled || mf == null || mf.sharedMesh == null) continue;
                var v = mf.sharedMesh.vertices;
                tris.AddRange(mf.sharedMesh.triangles.Select(i => mr.transform.TransformPoint(v[i])));
            }
            var k1 = Rev6K1Camera.Make(Rig());
            try
            {
                Vector2 Px(Vector3 local)
                {
                    var p = k1.WorldToScreenPoint(body.TransformPoint(local));
                    return new Vector2(p.x, Rev6K1Camera.Height - p.y);
                }
                float W = size.x, H = size.y, D = size.z;
                foreach (var (what, local, key) in new[] { ("ön sol üst", new Vector3(-W / 2, H, -D / 2), "frontLeftTop"), ("ön sol alt", new Vector3(-W / 2, 0, -D / 2), "frontLeftBottom"),
                             ("arka sol üst", new Vector3(-W / 2, H, D / 2), "backLeftTop") })
                {
                    var want = (JArray)At(Q + "fitPx." + key);
                    var got = Px(local);
                    Assert.AreEqual((float)want[0], got.x, 6f, what + " x " + got.ToString("0.0"));
                    Assert.AreEqual((float)want[1], got.y, 6f, what + " y " + got.ToString("0.0"));
                }
                var lc = (JArray)At(Q + "model.frontLabel.center"); var lsz = (JArray)At(Q + "model.frontLabel.size");
                float lz = -D / 2 - (float)At(Q + "model.frontLabel.lift") - 0.0006f;
                float x0 = 1e9f, x1 = -1e9f; int vis = 0, all = 0;
                for (int i = 0; i <= 20; i++)
                    for (int j = 0; j <= 6; j++)
                    {
                        var local = new Vector3((float)lc[0] - (float)lsz[0] / 2 + (float)lsz[0] * i / 20f, (float)lc[1] - (float)lsz[1] / 2 + (float)lsz[1] * j / 6f, lz);
                        var px = Px(local);
                        x0 = Mathf.Min(x0, px.x); x1 = Mathf.Max(x1, px.x);
                        var world = body.TransformPoint(local);
                        var ray = new Ray(k1.transform.position, (world - k1.transform.position).normalized);
                        all++;
                        if (MeshHit(tris, ray) >= Vector3.Distance(ray.origin, world) - 1e-4f) vis++;
                    }
                TestContext.WriteLine("ön EVRAK etiketi K1: x " + x0.ToString("0.0") + "–" + x1.ToString("0.0") + ", görünen " + vis + "/" + all);
                Assert.AreEqual(1545f, x0, 6f, "ön etiketin sol kenarı (tasarım K1 1545)");
                Assert.AreEqual(1616f, x1, 6f, "ön etiketin sağ kenarı (tasarım K1 1616)");
                Assert.GreaterOrEqual(vis / (float)all, 0.5f * 0.435f, "ön etiketin şalterin örtmediği kesri ≥ hedefin kesrinin yarısı");
            }
            finally { Rev6K1Camera.Release(k1); }
        }

        /// <summary>
        /// E3 7 düzeltmesi (doğrulayıcı bulgusu 1): alçak tepside oyun içi yükseklikler bloğun üstünde. CampaignWear üst kâğıdı (Report
        /// sheet) alçak yığında <c>traySheetLow</c>'a, geç yığın (StackLate, V.016'dan) görünürken <c>traySheetHigh</c>'a koyar: ikisi de Rev3
        /// değeri + <c>model.block.topDelta</c>, kaydedilmiş yükseklik alçak yığınınki. Geç yığın bloğun üstüne oturur (±1 mm) ve iç
        /// duvarların içinde kalır (|x| ≤ W/2 − wall); üstündeki kâğıt yığının ≤ 2 mm üstünde. Bırakma pozu (<c>EvrakTray.SlipDropPose</c>,
        /// dosyalanan fişin kopyası) üst kâğıdın 1,5 mm üstünde, yani bloğun ve geç yığının üstünde. <c>Show</c> sahne nesnelerini
        /// değiştirir: aşama nesnelerinin görünürlüğü ve kâğıdın yeri geri konur (sahne kaydedilmez).
        /// </summary>
        [Test]
        public void Scene_E3Step7_RuntimeTrayHeightsOnBlock()
        {
            RequireScene();
            const string Q = "layout3d.paperTray.";
            var wear = Room().GetComponentsInChildren<CampaignWear>(true).Single();
            var tray = T("Desk/Paper tray");
            var evrak = tray.GetComponent<EvrakTray>();
            var sheet = tray.Find("Report sheet");
            var body = tray.Find("PaperTray/Body");
            var stack = body.Find("StackLate");
            var so = new UnityEditor.SerializedObject(wear);
            Assert.AreSame(sheet, so.FindProperty("traySheet").objectReferenceValue, "CampaignWear tepsinin üst kâğıdını yazar");
            Assert.AreSame(stack.gameObject, so.FindProperty("trayLateStack").objectReferenceValue, "geç yığın");
            Assert.AreSame(sheet.gameObject, new UnityEditor.SerializedObject(evrak).FindProperty("sheet").objectReferenceValue, "bırakma pozu aynı kâğıdı izler");
            float top = (float)At(Q + "model.block.top"), dy = (float)At(Q + "model.block.topDelta");
            float W = V3(Q + "model.size").x, wall = (float)At(Q + "model.wall");
            var bm = body.GetComponent<MeshFilter>().sharedMesh; var bv = bm.vertices;
            Assert.AreEqual(top, bm.GetTriangles(2).Max(i => tray.InverseTransformPoint(body.TransformPoint(bv[i])).y), 1e-4f, "bloğun üstü (alt mesh 2) tokendaki");
            float low = so.FindProperty("traySheetLow").floatValue, high = so.FindProperty("traySheetHigh").floatValue;
            Assert.AreEqual(0.0285f + dy, low, 1e-5f, "traySheetLow = Rev3 + topDelta");
            Assert.AreEqual(0.0582f + dy, high, 1e-5f, "traySheetHigh = Rev3 + topDelta");
            Assert.AreEqual(low, sheet.localPosition.y, 1e-5f, "kaydedilmiş yükseklik alçak yığınınki");
            var sv = WorldVerts(stack.GetComponent<MeshFilter>()).Select(tray.InverseTransformPoint).ToList();
            float stackTop = sv.Max(p => p.y);
            Assert.AreEqual(top, sv.Min(p => p.y), 0.001f, "geç yığın bloğun üstüne oturur");
            Assert.LessOrEqual(sv.Max(p => Mathf.Abs(p.x)), W / 2 - wall + 1e-4f, "geç yığın iç duvarların içinde");
            Assert.Greater(high, stackTop, "geç yığındaki üst kâğıt yığının üstünde");
            Assert.Less(high - stackTop, 0.002f, "… ve yığına yakın (havada değil)");

            // Oyun içi: V.000 alçak yığın, V.018 geç yığın (Show sahnedeki aşama nesnelerini açar/kapar; sonra geri konur)
            var touched = new List<(GameObject go, bool active)>();
            var stages = so.FindProperty("stages");
            for (int i = 0; i < stages.arraySize; i++)
            {
                var objs = stages.GetArrayElementAtIndex(i).FindPropertyRelative("objects");
                for (int j = 0; j < objs.arraySize; j++)
                    if (objs.GetArrayElementAtIndex(j).objectReferenceValue is GameObject g) touched.Add((g, g.activeSelf));
            }
            var torn = so.FindProperty("tornSheets");
            for (int j = 0; j < torn.arraySize; j++)
                if (torn.GetArrayElementAtIndex(j).objectReferenceValue is GameObject g) touched.Add((g, g.activeSelf));
            var sheetPos = sheet.localPosition;
            try
            {
                foreach (var (shift, late) in new[] { (0, false), (18, true) })
                {
                    wear.Show(shift, true);
                    Assert.AreEqual(late, stack.gameObject.activeSelf, "V." + shift + ": geç yığın");
                    float y = sheet.localPosition.y, floor = late ? stackTop : top;
                    Assert.AreEqual(late ? high : low, y, 1e-5f, "V." + shift + ": üst kâğıdın yüksekliği");
                    Assert.Greater(y, floor, "V." + shift + ": üst kâğıt bloğun/yığının üstünde (gömülmez)");
                    float drop = tray.InverseTransformPoint(evrak.SlipDropPose.position).y;
                    Assert.AreEqual(y + 0.0015f, drop, 1e-5f, "V." + shift + ": bırakma pozu üst kâğıdın 1,5 mm üstünde");
                    Assert.Greater(drop, floor, "V." + shift + ": dosyalanan fiş bloğun/yığının üstünde");
                }
            }
            finally
            {
                foreach (var (g, active) in touched) g.SetActive(active);
                sheet.localPosition = sheetPos;
            }
        }

        // ================================================================== Ek 4 · E3 adım 8

        /// <summary>
        /// E3 8 (K8-amber, K8-yeşil; kapi_kabul §2): kapı pozu <c>Poses/K8</c> belge kaydı <c>cameras.door</c>'la aynı (konum, bakış ±0,05°,
        /// rig yuvasının fovV'si; 8b, K30); belge çekmecesi <c>admission.docDrawer.rootPos</c>'ta ve spotu dünyada aynı yükseklikte (8c, K31);
        /// kafes lambası <c>layout3d.door.knockLampLocal</c>'da, camı hazard başlığının ortasında (<c>knockLampY</c> ±2 mm), arkası başlığın
        /// ön yüzünde ve başlığın içine girmez; interkom ve buğu camı yok; KABUL şablonu <c>admission.counterStencil.fontSize</c>'da (8d);
        /// tezgâh ve çekmece spotlarının rengi tokendan ve ikisi de poz 0'da kapalı (8e: K1'e değmez).
        /// </summary>
        [Test]
        public void Scene_E3Step8_DoorPose()
        {
            RequireScene();
            var k8 = Slot(SiginakPose.Door);
            Assert.AreEqual("K8", k8.anchor.name);
            Assert.Less(Vector3.Distance(V3("cameras.door.pos"), k8.anchor.position), PosTol, "K8 konumu (aynı)");
            Assert.Less(Vector3.Angle(k8.anchor.forward, V3("cameras.door.target") - V3("cameras.door.pos")), 0.05f, "K8 bakışı cameras.door");
            Assert.AreEqual(0f, Mathf.DeltaAngle(k8.anchor.eulerAngles.z, 0f), 0.01f, "yuvarlanma yok");
            Assert.AreEqual((float)At("cameras.door.fovV"), k8.fieldOfView, 1e-4f, "rig poses[5].fieldOfView");
            Assert.AreEqual(0f, k8.lensShiftY, 1e-6f);

            var drawer = T("Belge çekmecesi");
            AssertPos(V3("admission.docDrawer.rootPos"), drawer, "Belge çekmecesi");
            var spot = drawer.Find("drawerSpot");
            Assert.Less(Vector3.Distance(V3("lights.drawerSpot.drawerLocalPos"), spot.localPosition), 1e-5f, "spot yereli tokendan");
            Assert.AreEqual(2.32f, spot.position.y, PosTol, "spot dünyada 1.4'teki yükseklikte (0,97 + 1,35)");
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(Hex("lights.drawerSpot.color")), ColorUtility.ToHtmlStringRGB(spot.GetComponent<Light>().color), "8e: çekmece spotu");
            var k8d = Slot(SiginakPose.DocRead).anchor;
            var lp = V3("cameras.K8D.drawerLocalPos");
            Assert.Less(Vector3.Distance(drawer.position + drawer.rotation * lp, k8d.position), 0.01f, "K8D çapası çekmeceyle gitti");

            var door = T("Bunker door");
            var lamp = door.Find("KnockLamp");
            Assert.Less(Vector3.Distance(V3("layout3d.door.knockLampLocal"), lamp.localPosition), 1e-5f, "KnockLamp yereli");
            var cage = lamp.Find("SM_SmallLight/SM_SmallLight_LOD0").GetComponent<Renderer>().bounds;
            var header = door.Find("HazardHeader/Body").GetComponent<Renderer>().bounds;
            Assert.AreEqual((float)At("layout3d.door.knockLampY"), cage.center.y, 0.002f, "cam merkezi knockLampY");
            Assert.AreEqual(header.center.y, cage.center.y, 0.01f, "kafes lambası başlığın ortasında");
            Assert.LessOrEqual(cage.max.x, header.min.x + 0.0005f, "lambanın arkası başlığın ön yüzünde (içine girmez)");
            Assert.Greater(cage.max.x, header.min.x - 0.003f, "lamba başlığa oturur (≤ 3 mm boşluk)");
            Assert.IsFalse(door.GetComponentsInChildren<Rev3Model>(true).Any(m => m.ModelName == "IntercomBox" || m.ModelName == "ColdGlass"), "8d: interkom ve buğu camı silindi");

            var under = T("Admission station/AdmissionCounter/Body/Top/TXT_Under").GetComponent<TMPro.TMP_Text>();
            Assert.AreEqual((float)At("admission.counterStencil.fontSize"), under.fontSize, 1e-5f, "KABUL şablonu");
            Assert.AreEqual("KABUL", under.text);
            var counterSpot = T("Admission station/CounterLamp/Body/CounterSpot").GetComponent<Light>();
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(Hex("admission.counterSpot.color")), ColorUtility.ToHtmlStringRGB(counterSpot.color), "8e: tezgâh spotu");
            var recipe = UnityEditor.AssetDatabase.LoadAssetAtPath<PoseLightRecipe>("Assets/Corrigible/Desk/Data/Rev3/PoseLightRecipe.asset");
            Assert.IsTrue(recipe.TryGet(SiginakPose.Desk, out var k1));
            foreach (var id in new[] { "counterSpot", "drawerSpot" })
                Assert.IsFalse(k1.lights.Single(l => l.id == id).on, id + " poz 0'da kapalı (8e K1'e değmez)");
        }

        /// <summary>
        /// Ek 4 · E3 adım 10 (K8A; kapi_kabul §3): 10a KABUL levhası istasyonun çocuğu (<c>admission.sign.local</c>; gövde, krem yüz, TR/EN vida
        /// takımları, LocVariant'ın EN ölçeği; iki ışıklı TMP + DeskLocText, tabanlar dünya y 1,176 / 1,129 ±1 mm; çarpıştırıcı yok); 10b panelin
        /// gövdesi, çekmecesi ve EVRAK yazısı görünmez, çekmece sürücüsü bağlı, kâğıtlar pirinç ağız çapasına (tezgâhın brassWorn alt mesh'inin
        /// ortası); 10d kalem (Pencil.prefab örneği 'Kalem', Top'un çocuğu, silgi eraserLocal'da, yaw, çarpıştırıcısız, gevşek araç); 10e raf
        /// (yer, yaw, ahşap ped, krem plaka (adım 10 SORU 2), sap yazıları kapalı, KABUL plakası damga bağlamında); 10f MASA yazısı × 0,65; 10h tezgâh lambasının
        /// konisi tokendan, KABUL levhası dolgusu gölgesiz spot, PoseLighting'e "signFill" ile bağlı, kapalı kaydedilmiş.
        /// </summary>
        [Test]
        public void Scene_E3Step10_AdmissionCounter()
        {
            RequireScene();
            var station = T("Admission station");
            var admission = station.GetComponent<AdmissionStation>();
            Assert.IsNotNull(admission);
            var so = new UnityEditor.SerializedObject(admission);

            // 10a · KABUL levhası
            var sign = T("Admission station/KABUL levhası");
            Assert.AreSame(station, sign.parent, "AdmissionCounter'ın kardeşi");
            Assert.Less(Vector3.Distance(V3("admission.sign.local"), sign.localPosition), 1e-5f, "levha yereli");
            Assert.Less(Quaternion.Angle(Quaternion.identity, sign.localRotation), 0.01f, "istasyonla aynı yön (ön yüz odaya)");
            Assert.Less(Vector3.Distance(V3("admission.sign.worldCenter"), sign.position), 0.002f, "dünya merkez (2,19; 1,167; −0,86)");
            Assert.IsEmpty(sign.GetComponentsInChildren<Collider>(true), "levhada çarpıştırıcı yok");
            var body = sign.Find("Levha");
            Assert.AreEqual((string)At("admission.sign.mesh"), body.GetComponent<MeshFilter>().sharedMesh.name);
            CollectionAssert.AreEqual(new[] { (string)At("admission.sign.materials.frame"), (string)At("admission.sign.materials.face") },
                body.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m != null ? m.name : "-").ToArray(), "koyu kenar, krem yüz");
            var screwsTr = sign.Find("Vidalar TR"); var screwsEn = sign.Find("Vidalar EN");
            Assert.AreEqual((string)At("admission.sign.meshScrews"), screwsTr.GetComponent<MeshFilter>().sharedMesh.name);
            Assert.AreEqual((string)At("admission.sign.meshScrewsEn"), screwsEn.GetComponent<MeshFilter>().sharedMesh.name);
            Assert.IsTrue(screwsTr.gameObject.activeSelf, "TR vidaları kayıtlı");
            Assert.IsFalse(screwsEn.gameObject.activeSelf, "EN vidaları kapalı kaydedilir");
            var variant = sign.GetComponent<LocVariant>();
            Assert.IsNotNull(variant, "LocVariant (EN levha genişler)");
            Assert.AreEqual(1, variant.Count);
            var e = variant.At(0);
            Assert.AreSame(body, e.target);
            Assert.AreEqual(Vector3.one, e.trScale);
            Assert.AreEqual(new Vector3((float)At("admission.sign.en.scaleX"), 1f, 1f), e.enScale);
            Assert.AreSame(screwsEn.gameObject, e.enOnly);
            Assert.AreSame(screwsTr.gameObject, e.trOnly);
            var texts = sign.GetComponentsInChildren<TMPro.TextMeshPro>(true);
            Assert.AreEqual(2, texts.Length, "iki yazı");
            foreach (var (key, src) in new[] { ("title", "KABUL"), ("line", "karta KABUL · fişe GERİ ÇEVİR") })
            {
                var t = texts.Single(x => x.GetComponent<DeskLocText>() != null && x.GetComponent<DeskLocText>().Source == src);
                Assert.AreEqual((string)At("admission.sign." + key + ".font"), t.font.name, key + " font");
                Assert.AreEqual((float)At("admission.sign." + key + ".fontSize"), t.fontSize, 1e-5f, key + " punto");
                Assert.AreEqual((float)At("admission.sign." + key + ".spacing"), t.characterSpacing, 1e-4f, key + " harf aralığı");
                Assert.AreEqual((string)At("admission.sign." + key + ".material"), t.fontSharedMaterial.name, key + " ışıklı TMP malzemesi");
                Assert.IsFalse(t.enableAutoSizing, key);
                t.ForceMeshUpdate();
                float baseLocal = t.textInfo.lineInfo[0].baseline;
                float baseWorld = t.transform.TransformPoint(new Vector3(0f, baseLocal, 0f)).y;
                Assert.AreEqual((float)At("admission.sign." + key + ".baselineY"), baseWorld, 0.001f, key + " taban (dünya y)");
                Assert.Less(t.transform.position.z, sign.position.z + 0.0005f, key + " ön yüzün önünde");
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, t.GetComponent<MeshRenderer>().shadowCastingMode, key + " gölge düşürmez");
            }

            // 10b · panel görünmez, pirinç ağız
            var panel = station.Find("AdmissionPanel");
            Assert.IsFalse(panel.Find("Body").GetComponent<MeshRenderer>().enabled, "panelin gövdesi görünmez");
            var drawer = panel.Find("Body/Drawer");
            Assert.IsFalse(drawer.GetComponent<MeshRenderer>().enabled, "panelin çekmecesi görünmez");
            var txtDrawer = drawer.Find("TXT_Drawer");
            Assert.IsFalse(txtDrawer.gameObject.activeSelf && txtDrawer.GetComponent<MeshRenderer>().enabled, "EVRAK yazısı görünmez");
            Assert.AreSame(drawer.GetComponent<PartDriver>(), so.FindProperty("drawer").objectReferenceValue, "çekmece sürücüsü bağlı (null değil)");
            var mouth = T("Admission station/Pirinç ağız");
            Assert.Less(Vector3.Distance(V3("admission.mouth.local"), mouth.localPosition), 1e-5f, "ağız çapası");
            var view = station.GetComponentInChildren<CandidateGroupView>(true);
            Assert.AreSame(mouth, new UnityEditor.SerializedObject(view).FindProperty("stowFrame").objectReferenceValue, "kâğıtlar ağza");
            var counterBody = station.Find("AdmissionCounter/Body");
            var mesh = counterBody.GetComponent<MeshFilter>().sharedMesh;
            int brass = System.Array.FindIndex(counterBody.GetComponent<MeshRenderer>().sharedMaterials, m => m != null && m.name == "brassWorn");
            Assert.GreaterOrEqual(brass, 0, "tezgâhın pirinç ağzı (brassWorn alt mesh'i) yerinde");
            var verts = mesh.vertices; var tris = mesh.GetTriangles(brass);
            var bb = new Bounds(verts[tris[0]], Vector3.zero); foreach (int i in tris) bb.Encapsulate(verts[i]);
            var mouthInBody = counterBody.InverseTransformPoint(mouth.position);
            Assert.Less(Vector3.Distance(bb.center, mouthInBody), 0.002f, "çapa ağzın ortasında");
            var stow = mouth.TransformPoint(CandidateGroupView.StowLocal);
            Assert.Less(counterBody.InverseTransformPoint(stow).y, 0f, "kâğıt tezgâhın sırtının içine iner (görünmez)");
            // 10b düzeltmesi (doğrulayıcının bulgusu 1): kâğıtlar ağzın önündeki giriş noktasına keçenin üstünden kayar, orada ağza girip gizlenir.
            // Giriş noktası kâğıdın dinlenme yüksekliğinde; oradaki kartın (ağızdaki dönüşüyle) ağız tarafındaki kenarı pirincin önünde; kartın
            // kayarken üstünden geçtiği şeritte (kanat inik, 0°) tezgâhın ve kanadın hiçbir köşesi kâğıdın yüksekliğine çıkmaz.
            Assert.Greater(CandidateGroupView.LipAt, 0f, "admission.mouth.lipAt");
            Assert.Less(CandidateGroupView.LipAt, 1f);
            var lipBody = counterBody.InverseTransformPoint(mouth.TransformPoint(CandidateGroupView.LipLocal));
            Assert.AreEqual(CandidateGroupView.SurfaceY, lipBody.y, 1e-4f, "giriş noktası kâğıdın dinlenme yüksekliğinde");
            float lipRot = AdmissionStation.DocInDrawerRot * Mathf.Deg2Rad;
            float lipHalfDepth = (CandidateCardFace.HeightMm * Mathf.Cos(lipRot) + CandidateCardFace.WidthMm * Mathf.Sin(lipRot)) * CandidateGroupView.CardScale / 2000f;
            Assert.Less(lipBody.z + lipHalfDepth, bb.min.z, "giriş noktasındaki kartın arka kenarı pirinç ağzın önünde");
            var flap = counterBody.Find("Top");
            var lowered = Matrix4x4.TRS(flap.localPosition, Quaternion.identity, flap.localScale);
            var counterVerts = verts.Concat(flap.GetComponent<MeshFilter>().sharedMesh.vertices.Select(v => lowered.MultiplyPoint3x4(v)));
            float highest = counterVerts.Where(v => v.z <= lipBody.z + lipHalfDepth).Max(v => v.y);
            Assert.Less(highest, CandidateGroupView.SurfaceY - 0.001f, "kâğıdın kaydığı şeritte tezgâh kâğıdın 1 mm altında (keçe, ray)");

            // 10d · kalem
            var pen = T("Admission station/AdmissionCounter/Body/Top/Kalem");
            Assert.AreEqual("Pencil", UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(pen.gameObject)?.name, "Rev3/desk/Pencil.prefab örneği");
            Assert.IsEmpty(pen.GetComponentsInChildren<Collider>(true), "kalem çarpıştırıcısız");
            var eraserTip = pen.parent.InverseTransformPoint(pen.TransformPoint(new Vector3(-0.076f, 0f, 0f)));
            var want = V3("admission.pencil.eraserLocal");
            Assert.Less(Vector2.Distance(new Vector2(want.x, want.z), new Vector2(eraserTip.x, eraserTip.z)), 0.001f, "silgi eraserLocal'da");
            Assert.AreEqual(want.y, pen.localPosition.y, 1e-5f, "kalem keçenin üstünde");
            Assert.AreEqual(0f, Mathf.DeltaAngle(pen.localEulerAngles.y, (float)At("admission.pencil.yawDeg")), 0.01f, "kalem ön-sağa");
            var loose = so.FindProperty("looseTools");
            Assert.IsTrue(Enumerable.Range(0, loose.arraySize).Any(i => loose.GetArrayElementAtIndex(i).objectReferenceValue == pen.gameObject), "kalem gevşek araç");

            // 10e · damga rafı
            var rack = T("Admission station/AdmissionCounter/Body/Top/DecisionStampRack");
            Assert.Less(Vector3.Distance(V3("admission.stampRack.localPos"), rack.localPosition), 1e-5f, "raf yeri");
            Assert.AreEqual(0f, Mathf.DeltaAngle(rack.localEulerAngles.y, (float)At("admission.stampRack.yawDeg")), 0.01f, "raf düz");
            foreach (var cap in rack.GetComponentsInChildren<TMPro.TextMeshPro>(true).Where(x => x.name == "TXT_Cap"))
                Assert.IsFalse(cap.GetComponent<MeshRenderer>().enabled, "sap yazısı gizli: " + cap.transform.parent.parent.name);
            var admitPlate = rack.Find("TXT_Admit").GetComponent<TMPro.TMP_Text>();
            Assert.AreEqual("KABUL", admitPlate.text);
            Assert.AreEqual("KABUL@@stamp", admitPlate.GetComponent<DeskLocText>().Source, "damga bağlamı (EN ADMIT)");
            // Ek 4 · E3 12ab (adım 10'un devri): kullanılmış damga keçeye oturur: damga gövdesinin en alt noktası (kökün yerelinde) +
            // admission.stamp.usedLocal y = kullanılmış pozun altındaki keçenin üstü (Top mesh'inin feltBlotter alt mesh'i, Top yereli) ±0,2 mm
            var stampT = rack.GetComponentsInChildren<StampDecision>(true).First().transform;
            float stampBottom = stampT.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null)
                .SelectMany(f => f.sharedMesh.vertices.Select(v => stampT.InverseTransformPoint(f.transform.TransformPoint(v)).y)).Min();
            var topT = T("Admission station/AdmissionCounter/Body/Top");
            var topFilter = topT.GetComponent<MeshFilter>(); var topRenderer = topT.GetComponent<MeshRenderer>();
            // Ek 4 · E4C C5a (cevap 11 (b)): DeskGame'de keçe yuvası feltBlotter'ın oda kopyası e4_kece (materials.room.e4.kece); prefab
            // feltBlotter'da kalır. Alt mesh'i ikisinden biriyle bulur, sahnede oda kopyası beklenir
            int feltSub = System.Array.FindIndex(topRenderer.sharedMaterials, m => m != null && (m.name == "e4_kece" || m.name == "feltBlotter"));
            Assert.GreaterOrEqual(feltSub, 0, "Top'un keçe alt mesh'i (e4_kece / feltBlotter)");
            Assert.AreEqual("e4_kece", topRenderer.sharedMaterials[feltSub].name, "C5a: keçe yuvası oda kopyası");
            var usedLocal = StampDecision.UsedLocal;
            var topVerts = topFilter.sharedMesh.vertices; var feltTris = topFilter.sharedMesh.GetTriangles(feltSub);
            float feltY = float.NegativeInfinity;
            for (int i = 0; i < feltTris.Length; i += 3)
            {
                Vector3 a = topVerts[feltTris[i]], b2 = topVerts[feltTris[i + 1]], c = topVerts[feltTris[i + 2]];
                float det = (b2.z - c.z) * (a.x - c.x) + (c.x - b2.x) * (a.z - c.z);
                if (Mathf.Abs(det) < 1e-9f) continue;
                float l1 = ((b2.z - c.z) * (usedLocal.x - c.x) + (c.x - b2.x) * (usedLocal.z - c.z)) / det;
                float l2 = ((c.z - a.z) * (usedLocal.x - c.x) + (a.x - c.x) * (usedLocal.z - c.z)) / det;
                if (l1 < -1e-4f || l2 < -1e-4f || 1f - l1 - l2 < -1e-4f) continue;
                feltY = Mathf.Max(feltY, l1 * a.y + l2 * b2.y + (1f - l1 - l2) * c.y);
            }
            Assert.IsFalse(float.IsNegativeInfinity(feltY), "kullanılmış pozun altında keçe var");
            Assert.AreEqual(feltY, usedLocal.y + stampBottom, 2e-4f, "12ab: kullanılmış damganın lastik yüzü keçenin üstünde (havada değil, içine girmez)");

            // 10f · MASA yazısı
            var masa = T("Admission station/AdmissionCounter/Body/Top/MASA plakası/MASA").GetComponent<TMPro.TMP_Text>();
            Assert.AreEqual((float)At("admission.deskKey.labelFontSize14") * (float)At("admission.deskKey.labelScale"), masa.fontSize, 1e-4f, "MASA punto × 0,65");

            // 10h · ışıklar
            var counterSpot = T("Admission station/CounterLamp/Body/CounterSpot").GetComponent<Light>();
            Assert.AreEqual((float)At("admission.counterSpot.spotAngle"), counterSpot.spotAngle, 0.01f, "tezgâh lambasının konisi");
            if (At("admission.counterSpot.innerSpotAngle") != null)
                Assert.AreEqual((float)At("admission.counterSpot.innerSpotAngle"), counterSpot.innerSpotAngle, 0.01f, "iç koni");
            var fill = T("Admission station/KABUL levhası dolgusu").GetComponent<Light>();
            Assert.AreEqual(LightType.Spot, fill.type);
            Assert.AreEqual(LightShadows.None, fill.shadows, "gölgesiz (S48 emsali)");
            Assert.IsFalse(fill.enabled, "kapalı kaydedilir (PoseLighting pozla açar)");
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(Hex("admission.signFill.color")), ColorUtility.ToHtmlStringRGB(fill.color));
            Assert.AreEqual((float)At("admission.signFill.spotAngle"), fill.spotAngle, 0.01f);
            Assert.AreEqual((float)At("admission.signFill.range"), fill.range, 0.001f);
            Assert.Less(Vector3.Distance(V3("admission.signFill.local"), fill.transform.localPosition), 1e-5f, "dolgunun yeri");
            Assert.Less(Vector3.Angle(fill.transform.forward, station.TransformPoint(V3("admission.signFill.target")) - fill.transform.position), 0.05f, "levhaya bakar");
            var lighting = Room().GetComponentsInChildren<PoseLighting>(true).Single();
            Assert.IsTrue(Enumerable.Range(0, lighting.BindingCount).Select(lighting.BindingAt).Any(b => b.id == (string)At("admission.signFill.recipeId") && b.light == fill),
                "PoseLighting bağı signFill");
        }

        // ================================================================== adım 3B

        /// <summary>
        /// 3f (K21–K23): masa lambası duvar rafında. Lamba kökü <c>layout3d.deskLamp.pos</c>/<c>yawDeg</c>/<c>scale</c> (SM_Lamp aynı model,
        /// düzgün ölçek ≤ 1,3), LOD0–4 siyah emaye; tabanı rafın üst yüzünde ve içinde. Raf (Plaka + L dirsek), priz ve kablo yeni,
        /// çarpıştırıcısız; rafın sağ ucu x ≤ 1,105 (E4 şalter kutusu); kablo rafın içine girmez. Işık abajur ağzının <c>lightAheadM</c>
        /// önünde (abajurun içinde değil), <c>lights.deskLamp.target</c>'a bakar; şiddet, menzil, koni ve gölge tokendan; tarifin poz 0
        /// deskLamp şiddeti sahneyle aynı (<c>OpeningSequence.Awake</c> sahneden okur). K1'de rafın ön-üst kenarı v 511, ön yüzün altı
        /// 528,5, uçları u 1304 / 1490 (±2–3 px); lamba tabanı tasarımın 1295–1430'unda (±6), abajur ağzı uydurmanın pikselinde (±6), priz
        /// (1243, 428) ±3.
        /// </summary>
        [Test]
        public void Scene_Step3B_DeskLampShelfSocketCable()
        {
            RequireScene();
            const string P = "layout3d.deskLamp.";
            var lamp = T("Desk/Desk lamp");
            AssertPos(V3(P + "pos"), lamp, "Desk lamp");
            AssertYaw((float)At(P + "yawDeg"), lamp, "Desk lamp");
            float s = (float)At(P + "scale");
            Assert.LessOrEqual(s, 1.3f, "K21: ölçek 1,3'ü aşarsa yeni model (SORU)");
            Assert.Less(Vector3.Distance(Vector3.one * s, lamp.lossyScale), 1e-4f, "lamba düzgün ölçek");
            var black = RoomMat((string)At(P + "material"));
            foreach (var r in lamp.GetComponentsInChildren<MeshRenderer>(true))
                Assert.IsTrue(r.sharedMaterials.All(m => m == black), r.name + ": siyah emaye (M_Office değişmez)");
            Assert.AreEqual((float)At("materials.room.e2." + (string)At(P + "material") + ".emissivePower"), black.GetFloat("_Emissive_Power"), 1e-4f,
                "ampulün ışıması tokendan (K22: hâlesiz ampul diski)");

            float top = (float)At(P + "shelf.topY"), fz = (float)At(P + "shelf.frontZ"), bz = (float)At(P + "shelf.backZ"), th = (float)At(P + "shelf.thicknessM");
            var xr = (JArray)At(P + "shelf.x");
            var shelf = T((string)At(P + "shelf.name"));
            var plate = shelf.Find("Plaka").GetComponent<MeshRenderer>();
            var pb = Aabb(MeshCorners(plate));
            Assert.AreEqual(top, pb.max.y, 0.001f, "raf üst yüzü");
            Assert.AreEqual(top - th, pb.min.y, 0.001f, "raf kalınlığı");
            Assert.AreEqual(fz, pb.min.z, 0.001f, "raf ön kenarı");
            Assert.AreEqual(bz, pb.max.z, 0.001f, "raf arka kenarı shelf.backZ'de (Ek 4 · E4 2b, §15.2 (a): 2,30 → 2,205)");
            Assert.AreEqual((float)xr[0], pb.min.x, 0.001f, "raf sol ucu");
            Assert.AreEqual((float)xr[1], pb.max.x, 0.001f, "raf sağ ucu");
            // Ek 4 · E4 2b (§15.2 (a)): raf, şalter grubunun her görünür parçasından ≥ 20 mm (yönlü kutular: üç eksendeki ayrılığın en büyüğü)
            foreach (var r in T("Shell/Last switch").GetComponentsInChildren<Renderer>(false).Where(r => r.enabled && r.localBounds.size.sqrMagnitude > 1e-12f))
            {
                var rb = Aabb(Corners(r.localBounds).Select(c => r.transform.TransformPoint(c)));
                Assert.GreaterOrEqual(Separation(pb, rb), 0.02f, "raf ↔ şalter " + r.name + " (" + (Separation(pb, rb) * 1000).ToString("0.0") + " mm)");
            }
            Assert.AreSame(RoomMat((string)At(P + "shelf.material")), plate.sharedMaterial, "raf koyu zeytin");
            var steel = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>((string)At(P + "shelf.bracket.material"));
            foreach (var n in new[] { "Dirsek yatay", "Dirsek dikey" })
                Assert.AreSame(steel, shelf.Find(n).GetComponent<MeshRenderer>().sharedMaterial, n);
            // taban rafın üstünde ve içinde (LOD0)
            var lod0 = lamp.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name.EndsWith("_LOD0"));
            var pts = lod0.sharedMesh.vertices.Select(v => lod0.transform.TransformPoint(v)).ToList();
            float yMin = pts.Min(p => p.y);
            Assert.AreEqual(top, yMin, 0.001f, "lamba tabanı rafın üst yüzünde");
            var foot = pts.Where(p => p.y < yMin + 0.035f * s).ToList();
            Assert.Greater(foot.Min(p => p.x), pb.min.x, "taban rafın solunda taşmaz");
            Assert.Less(foot.Max(p => p.x), pb.max.x, "taban rafın sağında taşmaz");
            Assert.Greater(foot.Min(p => p.z), pb.min.z, "taban rafın önünden taşmaz");
            Assert.Less(foot.Max(p => p.z), bz, "taban duvara girmez");

            var socket = T((string)At(P + "socket.name"));
            AssertPos(V3(P + "socket.center"), socket, "priz");
            var sm = socket.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(Rev6Ek4RoomMeshes.LampSocketMesh, sm.name, "priz ağı");
            Assert.AreEqual(2, sm.subMeshCount, "porselen + fiş");
            var smr = socket.GetComponent<MeshRenderer>();
            Assert.AreSame(RoomMat((string)At(P + "socket.material")), smr.sharedMaterials[0], "priz krem emaye");
            Assert.AreSame(RoomMat((string)At(P + "socket.plug.material")), smr.sharedMaterials[1], "fiş siyah (Occlusion'sız kopya)");
            var cable = T((string)At(P + "cable.name"));
            var cm = cable.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(Rev6Ek4RoomMeshes.LampCableMesh, cm.name, "kablo ağı");
            Assert.AreSame(RoomMat((string)At(P + "cable.material")), cable.GetComponent<MeshRenderer>().sharedMaterial, "kablo kauçuk");
            var inside = cm.vertices.Select(v => cable.TransformPoint(v))
                .Count(p => p.x > pb.min.x + 0.001f && p.x < pb.max.x - 0.001f && p.z > pb.min.z + 0.001f && p.z < pb.max.z - 0.001f && p.y < top - 0.0005f && p.y > top - th);
            Assert.AreEqual(0, inside, "kablo rafın içine girmez");
            foreach (var t in new[] { shelf, socket, cable })
                Assert.IsEmpty(t.GetComponentsInChildren<Collider>(true), t.name + ": dekor çarpıştırıcısız");

            var light = T("Desk lamp light").GetComponent<Light>();
            var mouth = lamp.TransformPoint(V3(P + "mouthLocal"));
            var axis = lamp.TransformDirection(V3(P + "axisLocal")).normalized;
            var want = mouth - axis * (float)At(P + "lightAheadM");
            Assert.Less(Vector3.Distance(want, light.transform.position), 0.001f, "ışık abajur ağzının önünde: " + light.transform.position.ToString("F4"));
            Assert.Less(Vector3.Distance(V3(P + "lightPos"), light.transform.position), 0.001f, "ışık token lightPos");
            Assert.Greater(Vector3.Dot(light.transform.position - mouth, -axis), 0.02f, "ışık abajurun dışında (K22: içte iç yüz patlar)");
            Assert.Greater(Vector3.Dot(light.transform.forward, (V3("lights.deskLamp.target") - light.transform.position).normalized), 0.9999f, "ışık hedefe bakar");
            Assert.AreEqual(LightType.Spot, light.type);
            Assert.AreEqual((float)At(P + "light.intensity"), light.intensity, 1e-4f, "şiddet");
            Assert.AreEqual((float)At(P + "light.range"), light.range, 1e-4f, "menzil");
            Assert.AreEqual((float)At(P + "light.spotAngle"), light.spotAngle, 1e-3f, "koni");
            Assert.AreEqual((float)At(P + "light.innerSpotAngle"), light.innerSpotAngle, 1e-3f, "iç koni");
            Assert.AreEqual((float)At(P + "light.shadowNear"), light.shadowNearPlane, 1e-4f, "gölge yakın düzlemi");
            Assert.AreEqual(LightShadows.Soft, light.shadows);
            Assert.AreEqual((int)At(P + "light.shadowResolution"), light.shadowCustomResolution, "gölge 2048");
            var recipe = UnityEditor.AssetDatabase.LoadAssetAtPath<PoseLightRecipe>("Assets/Corrigible/Desk/Data/Rev3/PoseLightRecipe.asset");
            Assert.IsTrue(recipe.TryGet(SiginakPose.Desk, out var k1e));
            Assert.AreEqual(light.intensity, k1e.lights.Single(l => l.id == "deskLamp").intensity, 1e-4f, "tarifin poz 0 şiddeti sahneyle aynı (Ek 4 · E3 3a: OpeningSequence tabanı açılış başında ışığın o anki değerinden okur)");

            var k1 = Rev6K1Camera.Make(Rig());
            try
            {
                Vector2 Px(Vector3 w) { var q = Rev6K1Camera.ToScreen(k1, w); return new Vector2(q.x, Rev6K1Camera.Height - q.y); }
                var fl = Px(new Vector3(pb.min.x, top, fz)); var fr = Px(new Vector3(pb.max.x, top, fz)); var fb = Px(new Vector3(pb.center.x, top - th, fz));
                var spx = (JObject)At(P + "shelf.px"); var fu = (JArray)spx["frontU"];
                Assert.AreEqual((float)spx["frontTopV"], fl.y, 2f, "rafın ön-üst kenarı v");
                Assert.AreEqual((float)spx["frontBottomV"], fb.y, 2f, "rafın ön yüzünün altı v");
                Assert.AreEqual((float)fu[0], fl.x, 3f, "rafın sol ucu u");
                Assert.AreEqual((float)fu[1], fr.x, 3f, "rafın sağ ucu u");
                var fp = foot.Select(Px).ToList();
                // Ek 4 · E4 2b: lamba 0,10 m sola (§15.2 (a)); tasarımın 1295–1430'u KALDI, piksel yeni yerden (fit.basePx)
                var bp = (JArray)At(P + "fit.basePx");
                Assert.AreEqual((float)bp[0], fp.Min(p => p.x), 6f, "taban sol u (fit.basePx; tasarım 1295)");
                Assert.AreEqual((float)bp[1], fp.Max(p => p.x), 6f, "taban sağ u (fit.basePx; tasarım 1430)");
                Assert.Less(fp.Max(p => p.y), fl.y, "tabanın alt kenarı rafın ön kenarının üstünde");
                var mp = (JArray)At(P + "fit.mouthPx");
                Assert.Less(Vector2.Distance(new Vector2((float)mp[0], (float)mp[1]), Px(mouth)), 6f, "abajur ağzı " + Px(mouth).ToString("F1"));
                Assert.Less(Vector2.Distance(new Vector2(1243, 428), Px(socket.position + Vector3.back * 0.0125f)), 3f, "priz (1243, 428)");
            }
            finally { Rev6K1Camera.Release(k1); }
        }

        /// <summary>
        /// 3g: damga rafı ve kalem tokendaki yerde (<c>layout3d.deskSmall</c>). Damga rafı daktiloyla kesişmez. Kalem haritanın kâğıdının
        /// üstünde (kök y = MapMount y + kalemin yerel en alt y'si + 0,2 mm); silgi ucunun tepesi K1'de tasarımın (954, 843)'ünde ±4 px ve
        /// görünen kalem haritanın veri maskesinde (470–1445 × 690–865).
        /// </summary>
        [Test]
        public void Scene_Step3B_StampRackAndPencil()
        {
            RequireScene();
            const string P = "layout3d.deskSmall.";
            var stamp = T("Desk/Stamp rack");
            AssertPos(V3(P + "stampRack.pos"), stamp, "Stamp rack");
            AssertYaw((float)At(P + "stampRack.yawDeg"), stamp, "Stamp rack");
            Assert.IsNull(Clash(stamp, T("Desk/Teleprinter")), "damga rafı ↔ daktilo");
            var pen = T("Desk/Pencil");
            AssertPos(V3(P + "pencil.pos"), pen, "Pencil");
            AssertYaw((float)At(P + "pencil.yawDeg"), pen, "Pencil");
            var body = pen.Find("Pencil/Body").GetComponent<MeshFilter>();
            var local = body.sharedMesh.vertices.Select(v => pen.InverseTransformPoint(body.transform.TransformPoint(v))).ToList();
            Assert.AreEqual(T("Desk/MapMount").position.y + 0.0002f, pen.position.y + local.Min(p => p.y), 0.0005f, "kalem kâğıdın üstünde");
            var k1 = Rev6K1Camera.Make(Rig());
            try
            {
                float xe = local.Min(p => p.x), yTop = local.Max(p => p.y);
                var e = Rev6K1Camera.ToScreen(k1, pen.TransformPoint(new Vector3(xe, yTop, 0)));
                var ep = (JArray)At(P + "pencil.eraserPx");
                Assert.Less(Vector2.Distance(new Vector2((float)ep[0], (float)ep[1]), new Vector2(e.x, Rev6K1Camera.Height - e.y)), 4f, "silgi ucu " + e.ToString("F1"));
                var b = PxBox(k1, MeshCorners(body.GetComponent<MeshRenderer>()));
                Assert.GreaterOrEqual(b.x0, 470f - 1); Assert.LessOrEqual(b.x1, 1445f + 1);
                Assert.GreaterOrEqual(b.y0, 690f - 1, "kalem harita veri maskesinin içinde (üst)");
            }
            finally { Rev6K1Camera.Release(k1); }
        }

        /// <summary>Işının üçgen listesine en yakın çarpma uzaklığı (Möller–Trumbore); yoksa +∞.</summary>
        static float MeshHit(List<Vector3> tris, Ray ray)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                Vector3 a = tris[i], e1 = tris[i + 1] - a, e2 = tris[i + 2] - a;
                var p = Vector3.Cross(ray.direction, e2);
                float det = Vector3.Dot(e1, p);
                if (Mathf.Abs(det) < 1e-10f) continue;
                float inv = 1 / det;
                var tv = ray.origin - a;
                float u = Vector3.Dot(tv, p) * inv;
                if (u < 0 || u > 1) continue;
                var q = Vector3.Cross(tv, e1);
                float w = Vector3.Dot(ray.direction, q) * inv;
                if (w < 0 || u + w > 1) continue;
                float t = Vector3.Dot(e2, q) * inv;
                if (t > 0 && t < best) best = t;
            }
            return best;
        }

        /// <summary>
        /// <b>Güncel hâl sayaç rayından (22 Aralık 2026; son paragraf):</b> beş plaka, EN de tek satır 26 birim, <c>enLiftM</c> ve satır adımı
        /// yok, eksenler Rev3 gövdesinin kesir levhalarından. Aşağıdaki altı plakalı, EN 40 birimli anlatım tarihçedir.
        /// Adım 4b/4c (K16–K18, S4) ve Ek 4 · E3 düzen ek talimat 2 (geliştirici, 3 Aralık 11:00: "üst raftaki isim plakaları rafa yapışık
        /// olsun, önceki gibi"): altı sayaç plakası (Counter bank'ın çocuğu) rafın 45° eğik ön yüzüne yaslı (<c>space.counterPlate.k1.rackMount</c>;
        /// E2'den düzene dek K1 kamerasına dik dikey düzlemdeydi, <c>plateZ</c>; yüksek kameradan raftan kopuk görünüyordu). Kökün dönüşü
        /// Euler (tiltDeg; 0; 0); üst kenarın ortası rafın Body yerelinde (u = (y + z)/√2, d = (y − z)/√2) u <c>topU</c>, d <c>plateD</c>
        /// (± 0,2 mm); kök ölçeği <c>rootScale</c>. Yaslılık (E3 plakadan beri; aşağıda): TR'de pay her noktada <c>gapM</c>, EN'de (40 birim)
        /// görünen parçalar normal boyunca <c>enLiftM</c> önde ve pencerelerin pirinç çerçevelerine en dar payla <c>gapM</c> yaslı (düzende ayak
        /// izinin köşeleri, vidalar, 0,5–1 mm). K1'de üst kenarın iki köşesi: sol xPx ± 1, sağ xPx + genişlik × r ± 1, üst screenY ± 1. r (K1 px /
        /// tuval birimi) plakalardan bağımsız: tokenın uç sol kenarları arası (xPx[5] − xPx[0]) bölü plaka 0 ile 5'in modül eksenleri arası (tuval
        /// birimi); K1 kamerası dönüşsüz (yalnız lens kaydırması), rafın x'e paralel kenarları doğrusal izdüşer (düzende sabit 0,908688, dikey
        /// düzlem). TR'de genişlik = wPx (yazı sığar), taban <c>baseline</c> ± 0,5. EN'de sol/sağ ± 2,5 (görünen parçalar <c>enLiftM</c> öne kalkık:
        /// dış plakalarda ≈ 2 px perspektif kayması; düzende ± 1,5), kutu TR'ninkinden aşağı uzar, iki satırlıların satır adımı 14 birimin
        /// K1 izdüşümü (± 0,5). Yazı em'i K1'de iki dilde ≥ 14 px (SiginakTextScan). lightFactor = token; pivot üstte; PostWorld katmanı; gölge
        /// 9 dilim <c>ui_soft_r4</c>, plakadan <c>shadow.pad</c> taşar, <c>shadow.dy</c> aşağıda (tuval birimi). Post sonrası geçiş derinlik
        /// testli (LessEqual): K1'de altı plakanın içindeki her pikselde (TR ve EN) ışının plaka düzlemine (EN'de kaldırılmış) çarptığı noktadan
        /// önde ya da 0,2 mm'den yakın sahne yüzeyi yok (yazılımla tarama; plaka rafın yüzünün yalnız <c>gapM</c> önünde, ışın boyunca ≈ 0,33 mm;
        /// düzende pay 0,5 mm). Dil denendikten sonra TR'ye döner.
        /// <para>Ek 4 · E3 plaka (geliştiricinin 3 Aralık 13:56 talimatı "sayaçtaki isim etiketlerinin yerini değiştirdim, biraz daha yaklaştırdım
        /// rafa, sarı eski isim etiketlerini sil, bu yenileri simetrik ve aynı boyda etiketler olarak rafa tam yapıştır"): rafın gövdesi
        /// <c>e3_sayac_rafi_govde</c> (eski pirinç ad şeritleri ve vidaları yok; prefab'ın Rev3 mesh'i değişmedi), Body'nin altındaki eski
        /// yazı yuvaları <c>TXT_Label_0–5</c> DeskGame örneğinden kaldırıldı. Plakalar kendi modüllerinin ekseninde (eski şeritlerin ortası,
        /// ± 0,2 mm) ve rafın orta çizgisine göre ayna simetrik (± 0,1 mm); altısının genişliği aynı (<c>wPx</c>, iki dilde), yükseklikleri
        /// dil başına aynı, ortak harf aralığı (<c>type.counterPlateLabel</c>) hiçbirinde daralmıyor; komşular arası ≥ 2 birim. Yaslılık artık
        /// ayak izinin köşelerinden değil, plakanın 21 × 9 noktasından rafın gövdesine normal boyunca atılan ışınla: TR'de her noktada pay
        /// <c>gapM</c> (0,2–0,5 mm) ± 0,1 mm (pay 0; derinlik testi için ε; kenar havada değil, plaka rafın düz yüzünün içinde), EN'de en dar pay
        /// (pencerelerin pirinç çerçeveleri) <c>gapM</c> ± 0,1 mm. Derinlik taramasının payı 0,5 → 0,2 mm (TR'de ışın boyunca ≈ 0,33 mm). K1'de
        /// sağ kenar xPx + genişlik × r ± 1 (EN ± 2,5); r yukarıdaki gibi tokenlardan ve modül eksenlerinden (bugün 0,90711), hiçbir plakanın
        /// ölçülen genişliğinden değil.</para>
        /// <para>Sayaç rayı (22 Aralık 2026, SonSalter_SayacRayi): FON kalktı, CounterRack modeli değişti (beş modül 1,2 kat; ad şeridi, vida,
        /// <c>TXT_Label</c> yuvası, onda bir çarkı ve virgül modelde hiç yok; pencerelerin arkası tam koyu levha). Gövde kopyasında boşaltılan
        /// yuva kalmadı (<c>emptySlots</c> boş), kesir levhaları yine ayrı renderer'da. Modül eksenleri koyu levhaların ortası (−0,6304 · −0,3152 ·
        /// 0 · 0,3152 · 0,6304; her modülün <c>Wheel_i_1</c>'i de orada). Beş plaka 169 birim, EN de 26 birim ve tek satır: EN kaldırması
        /// (<c>enLiftM</c>) kalktı, plaka pencereyi örtmez, iki dilde her noktada pay <c>gapM</c>, köşeler iki dilde ± 1 px; EN punto
        /// <c>type.counterPlateLabelEn</c>. r = (xPx[4] − xPx[0]) / eksen 0–4 arası.</para>
        /// </summary>
        [Test]
        public void Scene_Step4_CounterPlatesOnK1()
        {
            RequireScene();
            const string P = "space.counterPlate.", M = P + "k1.rackMount.";
            var bank = T("Desk/Counter bank").GetComponent<CounterBank>();
            var body = T("Desk/Counter bank/CounterRack/Body");
            var bodyMesh = body.GetComponent<MeshFilter>().sharedMesh;
            float s2 = Mathf.Sqrt(0.5f), bs = body.lossyScale.y;
            // Ek 4 · E3 plaka: eski pirinç ad şeritleri ve vidaları sahnedeki gövdede yok; prefab'ın Rev3 mesh'i yerinde
            Assert.AreEqual(Rev6Ek4RoomMeshes.CounterRackBodyMesh, bodyMesh.name, "sayaç rafı gövdesi şeritsiz kopya");
            var srcBody = (MeshFilter)UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(body.GetComponent<MeshFilter>());
            Assert.IsNotNull(srcBody, "Body prefab örneği");
            var srcMesh = srcBody.sharedMesh;
            var srcMats = srcBody.GetComponent<MeshRenderer>().sharedMaterials;
            Assert.AreEqual(srcMesh.subMeshCount, bodyMesh.subMeshCount, "alt mesh sayısı aynı (malzeme yuvaları değişmez)");
            var emptySlots = ((JArray)At("layout3d.counterBank.bodyMesh.emptySlots")).Select(x => (string)x).ToArray();
            CollectionAssert.IsEmpty(emptySlots, "sayaç rayı: modelde ad şeridi ve vida yok, gövde kopyasında boşaltılan yuva kalmadı");
            // Ek 4 · E4 adım 10 düzeltmesi: kesir karoları gövdeden ayrı renderer'a taşındı (K1_ScopedFills_LayersAndPoses), gövdede boş
            var splitSlots = ((JArray)At("layout3d.counterBank.bodyMesh.splitSlots")).Select(x => (string)x).ToArray();
            CollectionAssert.AreEquivalent(new[] { "counterFraction" }, splitSlots, "ayrı renderer'a taşınan yuvalar: kesir karoları");
            int fractionSlot = -1;
            CollectionAssert.AreEqual(new[] { "bakelite", "brassDark", "brass", "counterFraction" }, srcMats.Select(m => m.name).ToArray(),
                "sayaç rayı: Rev3 gövdesinin alt ağları (0 bakelite, 1 brassDark, 2 brass, 3 counterFraction)");
            for (int s = 0; s < srcMats.Length; s++)
            {
                bool gone = emptySlots.Contains(srcMats[s].name) || splitSlots.Contains(srcMats[s].name);
                if (srcMats[s].name == "counterFraction") fractionSlot = s;
                if (gone) Assert.Greater(srcMesh.GetTriangles(s).Length, 0, "Rev3 mesh'inde " + srcMats[s].name + " yerinde (prefab değişmedi)");
                Assert.AreEqual(gone ? 0 : srcMesh.GetTriangles(s).Length, bodyMesh.GetTriangles(s).Length, "yuva " + s + " (" + srcMats[s].name + ")");
            }
            Assert.AreEqual(srcMesh.bounds.center, bodyMesh.bounds.center, "gövdenin sınırı aynı");
            Assert.AreEqual(srcMesh.bounds.size, bodyMesh.bounds.size, "gövdenin sınırı aynı");
            for (int i = 0; i < 6; i++)
                Assert.IsNull(body.Find("TXT_Label_" + i), "eski yazı yuvası TXT_Label_" + i + " yok");
            Assert.AreEqual(0, UnityEditor.PrefabUtility.GetRemovedGameObjects(T("Desk/Counter bank/CounterRack").gameObject).Count,
                "CounterRack örneğinde kaldırılmış nesne yok (sayaç rayı: modelde yazı yuvası kalmadı)");
            // Modül eksenleri: pencerelerin arkasındaki beş koyu levhanın (Rev3 mesh'inin counterFraction alt ağı) ortası
            Assert.GreaterOrEqual(fractionSlot, 0, "counterFraction alt ağı");
            var sv = srcMesh.vertices;
            // Levhalar üçgen merkezlerine göre kümelenir (levha 0,1496 m genişlikte, aradaki boşluk 0,1656 m: köşe x'leriyle kümelemek
            // her levhanın iki kenarını ayrı sayardı); levhanın ekseni köşelerinin en küçük ve en büyük x'inin ortası
            var fti = srcMesh.GetTriangles(fractionSlot);
            var ends = new List<(float c, float min, float max)>();
            foreach (var tri in Enumerable.Range(0, fti.Length / 3).Select(t => new[] { sv[fti[3 * t]].x, sv[fti[3 * t + 1]].x, sv[fti[3 * t + 2]].x }).OrderBy(t => t.Average()))
            {
                float c = tri.Average();
                if (ends.Count == 0 || c - ends[ends.Count - 1].c > 0.1f) ends.Add((c, tri.Min(), tri.Max()));
                else ends[ends.Count - 1] = (c, Mathf.Min(ends[ends.Count - 1].min, tri.Min()), Mathf.Max(ends[ends.Count - 1].max, tri.Max()));
            }
            Assert.AreEqual(5, ends.Count, "beş levha");
            var axis = ends.Select(e => (e.min + e.max) / 2).ToArray();
            var want = new[] { -0.6304f, -0.3152f, 0, 0.3152f, 0.6304f };
            for (int i = 0; i < 5; i++)
            {
                Assert.AreEqual(want[i], axis[i], 0.0002f, "modül " + i + " ekseni (PROMPT §2)");
                var mid = body.Find("Wheel_" + i + "_1");
                Assert.IsNotNull(mid, "Wheel_" + i + "_1");
                Assert.AreEqual(axis[i], mid.localPosition.x, 0.0002f, "Wheel_" + i + "_1 modülün ekseninde");
            }
            for (int i = 0; i < 2; i++) Assert.AreEqual(0, axis[i] + axis[4 - i], 0.0001f, "modül eksenleri rafın ortasına göre simetrik");
            for (int i = 0; i < 3; i++) Assert.AreEqual(axis[1] - axis[0], axis[i + 2] - axis[i + 1], 0.0001f, "modül eksenleri eşit aralıklı");
            var tris = new List<Vector3>();
            var bv = bodyMesh.vertices;
            foreach (int k in bodyMesh.triangles) tris.Add(bv[k]);
            var nrm = new Vector3(0, s2, -s2);
            var xs = (JArray)At(P + "k1.xPx");
            var ws = (JArray)At(P + "k1.wPx");
            float top = (float)At(P + "k1.screenY"), baseline = (float)At(P + "k1.baseline");
            float tilt = (float)At(M + "tiltDeg"), topU = (float)At(M + "topU"), plateD = (float)At(M + "plateD");
            float gapM = (float)At(M + "gapM"), rootScale = (float)At(M + "rootScale");
            float pad = (float)At(P + "shadow.pad"), dy = (float)At(P + "shadow.dy");
            Assert.IsNull(At(P + "k1.plateZ"), "dikey düzlem (plateZ) kalktı");
            Assert.IsTrue((bool)At(P + "k1.pivotTop"), "pivotTop");
            Assert.AreEqual(45f, tilt, 1e-4f, "rafın eğik yüzü 45°");
            Assert.That(gapM, Is.InRange(0.0002f, 0.0005f), "pay 0 (E3 plaka 'rafa tam yapıştır'; yalnız derinlik testi için ε)");
            var lf = (JArray)At("colors.counterPlate.lightFactor");
            var sprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(SiginakSpriteManifest.SpritesDir + "/ui_soft_r4.png");
            Assert.IsNotNull(sprite, "ui_soft_r4 (Tools/ek4/plaka_golge.py)");
            int postWorld = LayerMask.NameToLayer("PostWorld");
            Assert.AreEqual(8, postWorld, "PostWorld katmanı");
            Assert.AreEqual(5, bank.PlateCount);
            Assert.AreEqual(5, xs.Count, "xPx beş plaka");
            Assert.AreEqual(5, ws.Count, "wPx beş plaka");
            Assert.AreEqual(5, lf.Count, "lightFactor beş plaka");
            (float u, float d) Ud(Vector3 world) { var l = body.InverseTransformPoint(world); return ((l.y + l.z) * s2, (l.y - l.z) * s2); }
            // E3 plaka: plakanın (dolgu dörtgeni, GetWorldCorners sırası) 21 × 9 noktasından, plaka düzleminin 5 cm önünden gövdeye normal
            // boyunca ışın; her noktada plaka ile ilk raf yüzeyi arası (dünya m; önde yüzey varsa negatif, altında yüzey yoksa +∞)
            float[] Gaps(Vector3[] quad)
            {
                var l = quad.Select(c => body.InverseTransformPoint(c)).ToArray();
                var res = new List<float>();
                for (int a = 0; a <= 20; a++)
                    for (int b = 0; b <= 8; b++)
                    {
                        var q = Vector3.Lerp(Vector3.Lerp(l[0], l[3], a / 20f), Vector3.Lerp(l[1], l[2], a / 20f), b / 8f);
                        float t = MeshHit(tris, new Ray(q + nrm * 0.05f, -nrm));
                        res.Add(float.IsPositiveInfinity(t) ? t : (t - 0.05f) * bs);
                    }
                return res.ToArray();
            }
            // K1 px / tuval birimi, hiçbir plakanın ölçülen genişliğinden bağımsız: tokenın uç sol kenarları arası (xPx[4] − xPx[0]) bölü
            // plaka 0 ile 4'ün modül eksenleri arası (sayaç rayından beri Rev3 gövdesinin kesir levhalarından; önce ad şeritlerinden; tuval
            // birimi). K1 kamerası dönüşsüz, rafın x'e paralel kenarları doğrusal izdüşer: TR'de plakaların ölçülen değeri bununla aynı
            // (E3 plaka: 0,90711, altı plakayla). Düzende sabit 0,908688 (dikey
            // düzlem); E3 plakanın ilk sürümü bunu plaka 0'ın kendi ölçüsünden alıyordu (plaka 0'ın sağ kenar savı kendini doğruluyordu).
            float rK1 = ((float)xs[4] - (float)xs[0]) / ((axis[4] - axis[0]) * body.lossyScale.x / bank.Plate(0).transform.lossyScale.x);
            var lang = DeskLoc.Instance.Lang;
            var k1 = Rev6K1Camera.Make(Rig());
            try
            {
                for (int i = 0; i < 5; i++)
                {
                    var p = bank.Plate((CounterBank.Slot)i);
                    string what = "plaka " + i;
                    Assert.AreEqual((float)lf[i], p.LightFactor, 1e-4f, what + " lightFactor = token");
                    Assert.AreEqual((float)ws[i], p.ColumnPx, 1e-3f, what + " genişlik = token");
                    Assert.Less(Quaternion.Angle(Quaternion.Euler(tilt, 0, 0), p.transform.rotation), 0.05f, what + " rafın eğik yüzüne paralel");
                    Assert.AreEqual(rootScale, p.transform.localScale.x, 1e-6f, what + " kök ölçeği");
                    var c4 = new Vector3[4];
                    p.Plate.GetWorldCorners(c4);
                    var (ut, dt) = Ud((c4[1] + c4[2]) / 2);
                    Assert.AreEqual(topU, ut, 0.0002f, what + " üst kenar eğimde (u)");
                    Assert.AreEqual(plateD, dt, 0.0002f, what + " plaka düzlemi (d)");
                    // E3 plaka: kendi modülünün ekseninde ve simetrik
                    float px = body.InverseTransformPoint(p.transform.position).x;
                    Assert.AreEqual(axis[i], px, 0.0002f, what + " modülünün ekseninde (" + axis[i].ToString("F5") + ")");
                    if (i < 2) Assert.AreEqual(0, px + body.InverseTransformPoint(bank.Plate((CounterBank.Slot)(4 - i)).transform.position).x, 0.0001f, what + " ↔ plaka " + (4 - i) + " ayna simetrik");
                    Assert.AreEqual((float)ws[0], (float)ws[i], 1e-4f, what + " genişliği beşinde aynı (wPx)");
                    Assert.AreEqual(169, (float)ws[i], 1e-4f, what + " 169 birim (sayaç rayı)");
                    Assert.AreEqual(new Vector2(0.5f, 1), p.Plate.pivot, what + " pivot üstte");
                    Assert.IsTrue(p.GetComponentsInChildren<Transform>(true).All(t => t.gameObject.layer == postWorld), what + " PostWorld katmanında");
                    Assert.AreSame(sprite, p.Shadow.sprite, what + " gölge sprite'ı");
                    Assert.AreEqual(UnityEngine.UI.Image.Type.Sliced, p.Shadow.type, what + " gölge 9 dilim");
                }
                foreach (var l in new[] { DeskLang.Tr, DeskLang.En })
                {
                    DeskLoc.Instance.SetLanguage(l);
                    bool en = l == DeskLang.En;
                    var spans = new (float x0, float x1)[5];
                    for (int i = 0; i < 5; i++)
                    {
                        var p = bank.Plate((CounterBank.Slot)i);
                        p.Label.text = Corrigible.Core.Loc.T(p.Label.GetComponent<DeskLocText>().Source);
                        p.Layout();
                        p.Label.ForceMeshUpdate();
                        string what = l + " " + p.Label.text;
                        // Görünen kâğıt (dolgu) ve yaslılık; sayaç rayından beri EN'de de kaldırma yok
                        var fill = new Vector3[4];
                        ((RectTransform)p.Plate.Find("Fill")).GetWorldCorners(fill);
                        float lift = Ud(fill[1]).d - Ud(p.Plate.TransformPoint(p.Plate.rect.center)).d;
                        Assert.AreEqual(0, lift * bs, 0.0002f, what + " görünen parçalar plaka düzleminde (enLiftM kalktı)");
                        var gaps = Gaps(fill);
                        float gMin = gaps.Min(), gMax = gaps.Max();
                        Debug.Log($"[Rev6Ek4RoomLayoutTests] sayaç rayı: {what} rafa pay {gMin * 1000:0.000}–{gMax * 1000:0.000} mm (21 × 9 nokta)");
                        Assert.AreEqual(gapM, gMin, 0.0001f, what + " rafa yaslı: en dar pay " + (gMin * 1000).ToString("0.000") + " mm");
                        Assert.AreEqual(gapM, gMax, 0.0001f, what + " rafa tam yapışık: her noktada pay gapM (en geniş " + (gMax * 1000).ToString("0.000") + " mm; kenar havada değil, pencereyi örtmez)");
                        // Aynı boy: beşinde genişlik ve yükseklik aynı (iki dilde 26), ortak harf aralığı daralmadı
                        Assert.AreEqual((float)ws[i], p.WidthPx, 1e-3f, what + " genişlik = wPx (plaka genişlemez)");
                        Assert.AreEqual(26, p.HeightPx, 1e-3f, what + " yükseklik 26 (iki dilde)");
                        Assert.IsTrue(SiginakTheme.Active.TryType(en ? "counterPlateLabelEn" : "counterPlateLabel", out var plateType), "plaka yazı rolü");
                        Assert.AreEqual(plateType.letterSpacingEm * 100f, p.Label.characterSpacing, 1e-3f, what + " ortak harf aralığı (yazı sığar, daralmadı)");
                        Assert.AreEqual(plateType.size, p.Label.fontSize, 1e-3f, what + " punto küçülmez");
                        var lx = fill.Select(c => body.InverseTransformPoint(c).x).ToArray();
                        spans[i] = (lx.Min(), lx.Max());
                        var c4 = new Vector3[4];
                        p.Plate.GetWorldCorners(c4);
                        var tl = Rev6K1Camera.ToScreen(k1, fill[1]); var tr = Rev6K1Camera.ToScreen(k1, fill[2]);
                        float yTop = Rev6K1Camera.Height - (tl.y + tr.y) / 2, yBottom = Rev6K1Camera.Height - (Rev6K1Camera.ToScreen(k1, fill[0]).y + Rev6K1Camera.ToScreen(k1, fill[3]).y) / 2;
                        string got = $"üst kenar {tl.x:0.0}–{tr.x:0.0} × {yTop:0.0}, alt {yBottom:0.0}";
                        // Sayaç rayı: EN kaldırması kalktı, köşeler iki dilde ± 1 px (önce EN ± 2,5). K1 px / tuval birimi rK1 (yukarıda)
                        Debug.Log($"[Rev6Ek4RoomLayoutTests] sayaç rayı: {what} K1 {got}");
                        Assert.AreEqual((float)xs[i], tl.x, 1f, what + " sol: " + got);
                        Assert.AreEqual((float)xs[i] + p.WidthPx * rK1, tr.x, 1f, what + " sağ (genişlik × " + rK1.ToString("0.00000") + "): " + got);
                        Assert.AreEqual(top, yTop, 1f, what + " üst: " + got);
                        if (i > 0)
                            Assert.GreaterOrEqual((spans[i].x0 - spans[i - 1].x1) / p.transform.lossyScale.x * bs, 2f,
                                what + " soldakine değmez (≥ 2 birim; " + ((spans[i].x0 - spans[i - 1].x1) * bs * 1000).ToString("0.0") + " mm)");
                        var sh = p.Shadow.rectTransform;
                        Assert.AreEqual(new Vector2(-pad, -pad - dy), sh.offsetMin, what + " gölge sol/alt (tuval birimi)");
                        Assert.AreEqual(new Vector2(pad, pad - dy), sh.offsetMax, what + " gölge sağ/üst (tuval birimi)");
                        var info = p.Label.textInfo;
                        var bases = Enumerable.Range(0, info.lineCount).Select(k =>
                            Rev6K1Camera.Height - Rev6K1Camera.ToScreen(k1, p.Label.transform.TransformPoint(new Vector3(0, info.lineInfo[k].baseline, 0))).y).ToArray();
                        string bs2 = string.Join(" / ", bases.Select(v => v.ToString("0.00")));
                        Debug.Log($"[Rev6Ek4RoomLayoutTests] sayaç rayı: {what} taban {bs2}");
                        Assert.AreEqual(1, info.lineCount, what + " tek satır");
                        // Taban tokenı TR'nin; EN'in puntosu 1,5 küçük, Middle hizada tabanı ≈ 0,3 px yukarıda
                        Assert.AreEqual(baseline, bases[0], en ? 1f : 0.5f, what + " taban: " + bs2);
                        float em = SiginakTextScan.MeasureWorld(p.Label, new List<(string, Camera)> { ("K1", k1) }, true, true).px;
                        Assert.GreaterOrEqual(em, SiginakTextScan.Minimum, what + " yazısı K1'de " + em.ToString("0.00") + " px");
                    }
                    // Derinlik: plakanın içindeki her pikselde ışının plaka düzlemine çarptığı nokta en öndeki yüzey (pay 0,2 mm; E3 plakadan önce
                    // 0,5 mm: plaka artık rafın yüzünün yalnız gapM önünde, ışın boyunca ≈ 0,33 mm)
                    var boxes = new List<Vector3[]>();
                    for (int i = 0; i < 5; i++) { var f4 = new Vector3[4]; ((RectTransform)bank.Plate((CounterBank.Slot)i).Plate.Find("Fill")).GetWorldCorners(f4); boxes.Add(f4); }
                    var all = PxBox(k1, boxes.SelectMany(b => b));
                    int bx0 = Mathf.FloorToInt(all.x0), by0 = Mathf.FloorToInt(all.y0), bw = Mathf.CeilToInt(all.x1) - bx0 + 1, bh = Mathf.CeilToInt(all.y1) - by0 + 1;
                    var depth = SceneDepthPx(k1, bx0, by0, bw, bh, postWorld);
                    for (int i = 0; i < 5; i++)
                    {
                        var f4 = boxes[i];
                        var plane = new Plane(f4[0], f4[1], f4[2]);
                        Vector3 ex = f4[2] - f4[1], ey = f4[0] - f4[1];
                        int front = 0, inside = 0; float nearest = float.PositiveInfinity; string who = "";
                        for (int x = 0; x < bw; x++)
                            for (int y = 0; y < bh; y++)
                            {
                                var ray = k1.ScreenPointToRay(new Vector3(bx0 + x + 0.5f, Rev6K1Camera.Height - (by0 + y + 0.5f), 0));
                                if (!plane.Raycast(ray, out float t)) continue;
                                var w = ray.GetPoint(t) - f4[1];
                                float a = Vector3.Dot(w, ex) / ex.sqrMagnitude, b = Vector3.Dot(w, ey) / ey.sqrMagnitude;
                                if (a < 0 || a > 1 || b < 0 || b > 1) continue;
                                inside++;
                                float pd = Rev6K1Camera.ToScreen(k1, ray.GetPoint(t)).z;
                                var (d, name) = depth[x, y];
                                if (d >= pd + 0.0002f) continue;
                                front++;
                                if (d < nearest) { nearest = d; who = name + " (plaka " + pd.ToString("0.0000") + ")"; }
                            }
                        Assert.Greater(inside, 1000, l + " plaka " + i + " kutusu taranmadı");
                        Assert.AreEqual(0, front, l + " plaka " + i + ": K1'de " + inside + " pikselin " + front + "'inde plakadan önde (ya da 0,2 mm'den yakın) sahne yüzeyi; en yakını " + who + " d " + nearest.ToString("0.0000"));
                    }
                }
            }
            finally
            {
                DeskLoc.Instance.SetLanguage(lang);
                for (int i = 0; i < bank.PlateCount; i++)
                {
                    var p = bank.Plate((CounterBank.Slot)i);
                    p.Label.text = Corrigible.Core.Loc.T(p.Label.GetComponent<DeskLocText>().Source);
                    p.Layout();
                }
                Rev6K1Camera.Release(k1);
            }
        }

        /// <summary>
        /// K1'de (sol üst köken) <paramref name="x0"/>, <paramref name="y0"/>'dan başlayan w × h piksel kutusunda piksel merkezlerinden görülen en
        /// yakın sahne yüzeyinin kamera derinliği (m) ve nesnesi; yüzey yoksa +∞. Yazılımla tarama: açık sahnedeki etkin MeshRenderer'ların
        /// üçgenleri (<paramref name="skipLayer"/> katmanı hariç), derinlik perspektif doğru (1/z doğrusal); kutuya düşmeyen renderer atlanır.
        /// </summary>
        (float d, string name)[,] SceneDepthPx(Camera k1, int x0, int y0, int w, int h, int skipLayer)
        {
            var zb = new (float d, string name)[w, h];
            for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) zb[x, y] = (float.PositiveInfinity, null);
            Vector3 Px(Vector3 world) { var q = Rev6K1Camera.ToScreen(k1, world); return new Vector3(q.x, Rev6K1Camera.Height - q.y, q.z); }
            float near = k1.nearClipPlane;
            foreach (var mr in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(false)))
            {
                if (!mr.enabled || mr.gameObject.layer == skipLayer) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var bb = mr.bounds;
                var corners = Enumerable.Range(0, 8).Select(k => Px(new Vector3((k & 1) == 0 ? bb.min.x : bb.max.x, (k & 2) == 0 ? bb.min.y : bb.max.y,
                    (k & 4) == 0 ? bb.min.z : bb.max.z))).ToList();
                if (corners.All(c => c.z > near) && (corners.Max(c => c.x) < x0 || corners.Min(c => c.x) > x0 + w ||
                                                     corners.Max(c => c.y) < y0 || corners.Min(c => c.y) > y0 + h)) continue;
                if (corners.All(c => c.z <= near)) continue;
                var mesh = mf.sharedMesh;
                var sp = mesh.vertices.Select(v => Px(mr.transform.TransformPoint(v))).ToArray();
                var tris = mesh.triangles;
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 a = sp[tris[t]], b = sp[tris[t + 1]], c = sp[tris[t + 2]];
                    if (a.z <= near || b.z <= near || c.z <= near) continue;
                    int ix0 = Mathf.Max(x0, Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x))), ix1 = Mathf.Min(x0 + w - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x, c.x)));
                    int iy0 = Mathf.Max(y0, Mathf.FloorToInt(Mathf.Min(a.y, b.y, c.y))), iy1 = Mathf.Min(y0 + h - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y, c.y)));
                    if (ix0 > ix1 || iy0 > iy1) continue;
                    float den = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
                    if (Mathf.Abs(den) < 1e-9f) continue;
                    for (int y = iy0; y <= iy1; y++)
                        for (int x = ix0; x <= ix1; x++)
                        {
                            float px = x + 0.5f, py = y + 0.5f;
                            float l1 = ((b.y - c.y) * (px - c.x) + (c.x - b.x) * (py - c.y)) / den;
                            float l2 = ((c.y - a.y) * (px - c.x) + (a.x - c.x) * (py - c.y)) / den;
                            float l3 = 1 - l1 - l2;
                            if (l1 < 0 || l2 < 0 || l3 < 0) continue;
                            float d = 1 / (l1 / a.z + l2 / b.z + l3 / c.z);
                            if (d < zb[x - x0, y - y0].d) zb[x - x0, y - y0] = (d, mr.name);
                        }
                }
            }
            return zb;
        }

        // ================================================================== adım 7 (K1 ışık ve renk kalibrasyonu)

        /// <summary>
        /// Ek 4 · E4 adım 10 (oda_k1 §2.3–2.4, plan §11): K1'in iki kapsamlı dolgusu. <c>wallWash</c> ampulün arka duvardaki sekmesi, <c>rackFill</c>
        /// sayaç rafının ön yüzü için. İkisi gölgesiz spot, yeri, konisi, rengi ve poz 0 şiddeti tokendan (<c>lights.wallWash</c>,
        /// <c>lights.rackFill</c>); her biri yalnız kendi Rendering Layer bitini aydınlatır (<c>lightLayer</c>: 2 ve 1) ve o biti yalnız tokenın
        /// <c>renderers</c> listesi taşır (Default biti de kalır: öbür ışıklar değişmez). PoseLighting'e bağlı, sahnede kapalı kaydedilir, tarifin
        /// 13 girişinde, yalnız poz 0'da (Desk) yanık. wallWash ampulle birlikte kırpışır: BulbFlicker.fills[1], PoseLighting.bulbFillIds[0].
        /// Adım 10 düzeltmesi: rafın kesir karoları (<c>layout3d.counterBank.bodyMesh.splitSlots</c>) gövdede boş, Body'nin birim dönüşümlü
        /// çocuğunda (<c>splitObject</c>, mesh <c>splitMesh</c>) aynı malzemeyle ve yalnız Default katmanında: rackFill onları aydınlatmaz.
        /// </summary>
        [Test]
        public void K1_ScopedFills_LayersAndPoses()
        {
            RequireScene();
            var lighting = Room().GetComponentInChildren<PoseLighting>(true);
            var bound = Enumerable.Range(0, lighting.BindingCount).Select(lighting.BindingAt).ToList();
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).ToList();
            Assert.IsTrue(lighting.Recipe.TryGet(SiginakPose.Desk, out var k1));
            // Ek 4 · E4C C5b W2 (cevap 3 (b)): üçüncü kapsamlı dolgu wallPatch (Light Layer 6, yalnız arka duvar; duvarın maskesi 5 → 69)
            foreach (var (id, key) in new[] { ("wallWash", "lights.wallWash"), ("rackFill", "lights.rackFill"), ("wallPatch", "lights.wallPatch") })
            {
                var light = bound.Single(b => b.id == id).light;
                Assert.IsNotNull(light, id + " PoseLighting.bindings'te");
                Assert.AreEqual((string)At(key + ".recipeId"), id);
                Assert.AreEqual((string)At(key + ".object"), light.name, id + " nesnesi");
                Assert.AreEqual(LightType.Spot, light.type);
                Assert.AreEqual(LightShadows.None, light.shadows, id + " gölgesiz");
                Assert.IsFalse(light.enabled, id + " sahnede kapalı kayıtlı (tarif yakar)");
                var col = Hex(key + ".color");
                Assert.Less(Mathf.Abs(col.r - light.color.r) + Mathf.Abs(col.g - light.color.g) + Mathf.Abs(col.b - light.color.b), 2e-3f, id + " rengi");
                Assert.AreEqual((float)At(key + ".unitySpotAngle"), light.spotAngle, 0.01f, id + " konisi");
                Assert.AreEqual((float)At(key + ".unityInnerSpotAngle"), light.innerSpotAngle, 0.01f, id + " iç konisi");
                Assert.AreEqual((float)At(key + ".rangeM"), light.range, 1e-4f, id + " menzili");
                Assert.Less(Vector3.Distance(V3(key + ".pos"), light.transform.position), PosTol, id + " yeri");
                Assert.Less(Vector3.Angle(light.transform.forward, V3(key + ".target") - light.transform.position), DegTol, id + " hedefe bakar");
                uint bit = 1u << (int)At(key + ".lightLayer");
                var u = light.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
                Assert.IsNotNull(u, id + " URP ışık verisi");
                Assert.AreEqual(bit, (uint)u.renderingLayers, id + " yalnız kendi katmanını aydınlatır");
                var users = all.Where(r => (r.renderingLayerMask & bit) != 0).Select(r => r.transform).ToList();
                var want = ((JArray)At(key + ".renderers")).Select(x => T((string)x)).ToList();
                CollectionAssert.AreEquivalent(want, users, id + ": katman biti " + bit + " yalnız " + string.Join(", ", want.Select(w => w.name)) + "'de");
                foreach (var r in users) Assert.AreNotEqual(0u, r.GetComponent<Renderer>().renderingLayerMask & 1u, r.name + ": Default biti kalır");
                foreach (var e in lighting.Recipe.Entries)
                {
                    var st = e.lights.Where(l => l.id == id).ToList();
                    Assert.AreEqual(1, st.Count, id + " tarifte: " + e.pose);
                    Assert.IsFalse(st[0].shadows, id + " gölgesiz: " + e.pose);
                    Assert.AreEqual(e.pose == SiginakPose.Desk, st[0].on, id + " yalnız poz 0'da: " + e.pose);
                }
                Assert.AreEqual((float)At(key + ".intensity"), k1.lights.Single(l => l.id == id).intensity, 1e-4f, id + ": poz 0 şiddeti tokendan");
            }
            var so = new UnityEditor.SerializedObject(lighting);
            var ids = so.FindProperty("bulbFillIds");
            Assert.AreEqual(2, ids.arraySize, "ampulle kırpışan ek dolgular: wallWash ve wallPatch (E4C C5b)");
            Assert.AreEqual("wallWash", ids.GetArrayElementAtIndex(0).stringValue);
            Assert.AreEqual("wallPatch", ids.GetArrayElementAtIndex(1).stringValue);
            var fills = new UnityEditor.SerializedObject(so.FindProperty("bulb").objectReferenceValue).FindProperty("fills");
            Assert.AreEqual(3, fills.arraySize, "BulbFlicker: ampulün dolgusu, duvar sekmesi ve duvar yaması");
            Assert.AreSame(bound.Single(b => b.id == "bulbFill").light, fills.GetArrayElementAtIndex(0).objectReferenceValue, "fills[0] = bulbFill");
            Assert.AreSame(bound.Single(b => b.id == "wallWash").light, fills.GetArrayElementAtIndex(1).objectReferenceValue, "fills[1] = wallWash");
            Assert.AreSame(bound.Single(b => b.id == "wallPatch").light, fills.GetArrayElementAtIndex(2).objectReferenceValue, "fills[2] = wallPatch");

            // Ek 4 · E4C C5b: wallPatch'in çerezi (iki yumuşak leke: K1 bölge 2 ve 5), duvarın maskesi 69 (bit 0, 2, 6); W1: tavan dolgusu poz 0'da
            // lights.wallPatch.bulbFillK1 (sahnedeki şiddet tarifin poz 0 değeriyle aynı)
            var patch = bound.Single(b => b.id == "wallPatch").light;
            Assert.IsNotNull(patch.cookie, "wallPatch çerezli");
            Assert.AreEqual((string)At("lights.wallPatch.cookie"), patch.cookie.name, "wallPatch çerezi tokendan");
            Assert.AreEqual(69u, T((string)((JArray)At("lights.wallPatch.renderers"))[0]).GetComponent<Renderer>().renderingLayerMask, "arka duvarın maskesi 5 → 69");
            var bulbFillLight = bound.Single(b => b.id == "bulbFill").light;
            Assert.AreEqual((float)At("lights.wallPatch.bulbFillK1"), k1.lights.Single(l => l.id == "bulbFill").intensity, 1e-4f, "W1: tavan dolgusu poz 0'da tokendan");
            Assert.AreEqual((float)At("lights.wallPatch.bulbFillK1"), bulbFillLight.intensity, 1e-4f, "W1: sahnedeki tavan dolgusu tarifle aynı");

            // Adım 10 düzeltmesi (doğrulayıcının bulgusu, "/60" karosu): rafın kesir karoları (Body'nin splitSlots yuvaları) gövdede boş,
            // Body'nin birim dönüşümlü çocuğunda aynı malzemeyle ve yalnız Default katmanında: rackFill (Light Layer 1) onları aydınlatmaz
            var body = T("Desk/Counter bank/CounterRack/Body");
            var bodyR = body.GetComponent<MeshRenderer>();
            var bodyMesh = body.GetComponent<MeshFilter>().sharedMesh;
            var split = body.Find((string)At("layout3d.counterBank.bodyMesh.splitObject"));
            Assert.IsNotNull(split, "kesir karoları Body'nin çocuğu");
            Assert.IsTrue(split.gameObject.activeSelf, "kesir karoları açık");
            Assert.AreEqual(Vector3.zero, split.localPosition, "birim dönüşüm (yer)");
            Assert.AreEqual(Quaternion.identity, split.localRotation, "birim dönüşüm (dönüş)");
            Assert.AreEqual(Vector3.one, split.localScale, "birim dönüşüm (ölçek)");
            Assert.AreEqual(body.gameObject.layer, split.gameObject.layer, "Body'nin katmanı");
            var splitMesh = split.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsNotNull(splitMesh, "kesir karolarının mesh'i");
            Assert.AreEqual(Rev6Ek4RoomMeshes.CounterRackSplitMesh, splitMesh.name);
            Assert.AreEqual((string)At("layout3d.counterBank.bodyMesh.splitMesh"), splitMesh.name, "mesh tokendaki");
            var splitR = split.GetComponent<MeshRenderer>();
            Assert.IsTrue(splitR.enabled, "kesir karolarının renderer'ı açık");
            Assert.AreEqual(1u, splitR.renderingLayerMask, "kesir karoları yalnız Default katmanında (rackFill'i almaz)");
            Assert.AreEqual(bodyR.shadowCastingMode, splitR.shadowCastingMode, "gölge atar (Body gibi)");
            Assert.AreEqual(bodyR.receiveShadows, splitR.receiveShadows, "gölge alır (Body gibi)");
            Assert.AreEqual(bodyR.lightProbeUsage, splitR.lightProbeUsage, "ışık probu (Body gibi)");
            Assert.AreEqual(bodyR.reflectionProbeUsage, splitR.reflectionProbeUsage, "yansıma probu (Body gibi)");
            var splitSlots = ((JArray)At("layout3d.counterBank.bodyMesh.splitSlots")).Select(x => (string)x).ToArray();
            Assert.AreEqual(splitSlots.Length, splitMesh.subMeshCount, "alt mesh sırası splitSlots'unki");
            Assert.AreEqual(splitSlots.Length, splitR.sharedMaterials.Length, "malzeme sayısı");
            for (int i = 0; i < splitSlots.Length; i++)
            {
                int s = System.Array.FindIndex(bodyR.sharedMaterials, m => m != null && m.name == splitSlots[i]);
                Assert.GreaterOrEqual(s, 0, splitSlots[i] + " Body'nin yuvalarında");
                Assert.AreEqual(0, bodyMesh.GetTriangles(s).Length, splitSlots[i] + " gövdede boş");
                Assert.AreSame(bodyR.sharedMaterials[s], splitR.sharedMaterials[i], splitSlots[i] + " aynı malzeme");
                Assert.Greater(splitMesh.GetTriangles(i).Length, 0, splitSlots[i] + " ayrı mesh'te");
            }
        }

        /// <summary>
        /// 7. adım: ışık renkleri sahnede tokendaki gibi (ampulün spotu ve dolgusu <c>lights.bulb.color</c>, masa lambası
        /// <c>lights.deskLamp.color</c>, pano lambası <c>lights.freedBoardLamp.color</c>); poz 0'ın (K1) tarif şiddetleri sahnedeki
        /// <c>Light.intensity</c> ile aynı (BulbFlicker tabanı ve OpeningSequence'in masa lambası sahneden okur), pano lambasınınki tokendaki;
        /// K45: masadaki fişin yüz tuvalinin ilk çocuğu <c>shiftClose.slip.postWorld.paper</c> renkli, ışın almayan kâğıt Image'ı, gövdenin
        /// kıvrımının önünde (curlMm + liftMm + frontMm), SlipPostWorldPaper bağlı (fiş, tuval, kâğıt, daktilonun çıkış çapası, belowExitMm);
        /// EVRAK dik levhası ışıksız PostWorld malzemesinde ve gölgesiz; sayaç rafının üst yüzü (Body alt ağ 1) <c>rafUstKoyu</c>, pencere
        /// çerçeveleri (alt ağ 2) brassDark; İFŞA kutusunun gövde yuvaları <c>ifsaGovde</c>, YZ ALARMI zeytinde; afişin dört yazı satırı
        /// <c>layout3d.doctrinePoster.text.color</c>. Düzeltmeler: fişin kâğıdı ve EVRAK levhası (malzeme + yazı) <see cref="PostWorldRoomLight"/>
        /// ile oda ışığına bağlı; tepe lambasının sönük camı <c>tepeCam</c> (kubbe ve <c>ExposurePanel.lampOff</c>); CRT'nin altı satırı
        /// <c>colors.crt.deskPhosphorDim</c> (8b'de ayrıldı), baskın geçişinin sönük öğeleri <c>colors.crt.phosphorDim</c> (K5b).
        /// </summary>
        [Test]
        public void Scene_Step7_LightColorsRecipeAndPostWorldSlip()
        {
            RequireScene();
            var lighting = Room().GetComponentInChildren<PoseLighting>(true);
            Light L(string id) => Enumerable.Range(0, lighting.BindingCount).Select(lighting.BindingAt).Single(b => b.id == id).light;
            void Col(string path, Color have, string what)
            {
                var want = Hex(path);
                Assert.Less(Mathf.Abs(want.r - have.r) + Mathf.Abs(want.g - have.g) + Mathf.Abs(want.b - have.b), 2e-3f, what + " rengi " + path);
            }
            Col("lights.bulb.color", L("bulbSpot").color, "ampul spotu");
            Col("lights.bulb.color", L("bulbFill").color, "ampul dolgusu");
            Col("lights.deskLamp.color", L("deskLamp").color, "masa lambası");
            Col("lights.freedBoardLamp.color", L("freedBoardLamp").color, "pano lambası");
            Assert.AreEqual((float)At("lights.freedBoardLamp.intensity"), L("freedBoardLamp").intensity, 1e-4f, "pano lambası şiddeti tokendan");
            Assert.IsTrue(lighting.Recipe.TryGet(SiginakPose.Desk, out var k1));
            foreach (var id in new[] { "bulbSpot", "bulbFill", "deskLamp", "envFill", "freedBoardLamp" })
                Assert.AreEqual(L(id).intensity, k1.lights.Single(l => l.id == id).intensity, 1e-4f, id + ": poz 0 tarif şiddeti sahnedekiyle aynı");
            Assert.AreEqual(Rev6Ek4RoomMeshes.FreedLampSpotAngle(), L("freedBoardLamp").spotAngle, 0.01f, "pano lambasının konisi çerezle aynı (yeni yer)");

            // K45: masadaki fişin PostWorld kâğıdı
            var receipt = T("Desk/Physical receipt").GetComponent<ShiftReceiptPaper>();
            var face = (RectTransform)T("Desk/Physical receipt/HandoverSlipView/Face");
            var paper = (RectTransform)face.GetChild(0);
            Assert.AreEqual("Kâğıt (PostWorld)", paper.name, "kâğıt tuvalin ilk çocuğu (yazılar üstünde)");
            var img = paper.GetComponent<UnityEngine.UI.Image>();
            Col("shiftClose.slip.postWorld.paper", img.color, "fiş kâğıdı");
            Assert.IsFalse(img.raycastTarget, "kâğıt ışın almaz (tıklama fişin çarpıştırıcısında)");
            Assert.AreEqual(Vector2.zero, paper.anchorMin); Assert.AreEqual(Vector2.one, paper.anchorMax);
            var metrics = new UnityEditor.SerializedObject(face.parent.GetComponent<HandoverSlipFace>());
            float z = -(metrics.FindProperty("layout.curlMm").floatValue + metrics.FindProperty("layout.liftMm").floatValue + (float)At("shiftClose.slip.postWorld.frontMm"));
            Assert.AreEqual(z, paper.anchoredPosition3D.z, 1e-4f, "kâğıt gövdenin kıvrımının önünde");
            foreach (var t in face.GetComponentsInChildren<Transform>(true))
                Assert.AreEqual(LayerMask.NameToLayer("PostWorld"), t.gameObject.layer, t.name + ": fişin yüzü PostWorld'de");
            var clip = new UnityEditor.SerializedObject(paper.GetComponent<SlipPostWorldPaper>());
            Assert.AreSame(receipt, clip.FindProperty("receipt").objectReferenceValue, "kesici fişe bağlı");
            Assert.AreSame(face, clip.FindProperty("face").objectReferenceValue, "kesici tuvale bağlı");
            Assert.AreSame(paper, clip.FindProperty("paper").objectReferenceValue, "kesici kâğıda bağlı");
            Assert.AreSame(new UnityEditor.SerializedObject(receipt).FindProperty("output").objectReferenceValue, clip.FindProperty("exit").objectReferenceValue,
                "kesim daktilonun çıkış çapasından");
            Assert.AreEqual((float)At("shiftClose.slip.postWorld.belowExitMm"), clip.FindProperty("belowExitMm").floatValue, 1e-4f, "belowExitMm tokendan");

            // EVRAK levhası, rafın üst yüzü, İFŞA gövdesi, afiş yazısı
            var sign = T("Desk/Paper tray/EVRAK levhası");
            var plate = sign.Find("Levha").GetComponent<MeshRenderer>();
            Assert.AreSame(RoomMat("evrakLevhaPw"), plate.sharedMaterial, "levha ışıksız PostWorld malzemesi");
            Assert.AreEqual((string)At("materials.room.e2.evrakLevhaPw.shader"), plate.sharedMaterial.shader.name);
            Assert.AreEqual((int)At("materials.room.e2.evrakLevhaPw.queue"), plate.sharedMaterial.renderQueue, "yazının (3000) altında, saydam kuyrukta");
            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, plate.shadowCastingMode, "levha gölgesiz");
            Assert.AreEqual(LayerMask.NameToLayer("PostWorld"), plate.gameObject.layer, "levha PostWorld'de");
            Assert.AreEqual(LayerMask.NameToLayer("PostWorld"), sign.Find("TXT_Levha").gameObject.layer, "levha yazısı PostWorld'de");
            var rack = T("Desk/Counter bank/CounterRack/Body").GetComponent<MeshRenderer>().sharedMaterials;
            Assert.AreSame(RoomMat("rafUstKoyu"), rack[1], "rafın üst yüzü koyu (çapa 8)");
            Assert.AreEqual("brassDark", rack[2].name, "pencere çerçeveleri pirinç kalır");
            Assert.AreSame(RoomMat("zeytinHaki"), rack[0], "rafın gövdesi zeytin");
            var ifsa = T("Shell/Exposure panel").GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials).ToList();
            Assert.AreEqual(5, ifsa.Count(m => m == RoomMat("ifsaGovde")), "İFŞA gövdesinin beş yuvası");
            Assert.IsFalse(ifsa.Contains(RoomMat("zeytinHaki")), "İFŞA'da zeytin kalmadı");
            Assert.IsTrue(T("Shell/Alarm panel").GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials).Contains(RoomMat("zeytinHaki")),
                "YZ ALARMI zeytinde");
            // E4 adım 10 R10 (oda_k1 §2.7): afiş yazısı kendi TMP malzemesinde; köşe rengi beyaz, renk HDR _FaceColor'da (doğrusal, tokendan)
            var posterMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(Rev6Ek4RoomMaterials.Dir + "/" + (string)At("layout3d.doctrinePoster.text.material") + ".mat");
            Assert.IsNotNull(posterMat, "afiş yazısının malzemesi");
            var fontMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Corrigible/Desk/Art/Siginak/Materials/Text/CP-Bold SDF URP Lit.mat");
            Assert.AreSame(fontMat.shader, posterMat.shader, "afiş malzemesi fontun ışıklı malzemesinin kopyası");
            Assert.AreSame(fontMat.GetTexture("_MainTex"), posterMat.GetTexture("_MainTex"), "aynı atlas");
            Assert.AreEqual(Color.white, fontMat.GetColor("_FaceColor"), "fontun ortak malzemesi değişmedi");
            var posterFace = posterMat.GetColor("_FaceColor").linear;
            var faceWant = (JArray)At("layout3d.doctrinePoster.text.faceColorLinear");
            for (int c = 0; c < 3; c++) Assert.AreEqual((float)faceWant[c], posterFace[c], 2e-3f, "afiş _FaceColor (doğrusal) kanal " + c);
            int posterLines = 0;
            foreach (var t in T("Shell/Doctrine poster").GetComponentsInChildren<TMPro.TMP_Text>(true).Where(x => x.name.StartsWith("TXT_L")))
            {
                Col("layout3d.doctrinePoster.text.color", t.color, t.name);
                Assert.AreSame(posterMat, t.fontSharedMaterial, t.name + ": afişe özel malzeme");
                posterLines++;
            }
            Assert.AreEqual(4, posterLines, "afişin dört yazı satırı");

            // 7. adım düzeltmeleri: PostWorld kâğıdı ve levha oda ışığıyla söner; tepe lambasının sönük camı; CRT satırları
            var paperDim = paper.GetComponent<PostWorldRoomLight>();
            Assert.IsNotNull(paperDim, "fişin kâğıdı oda ışığıyla söner");
            CollectionAssert.AreEqual(new UnityEngine.UI.Graphic[] { img }, paperDim.Graphics, "yalnız kâğıt (yazıların rengini fişin verisi yazar)");
            Assert.IsEmpty(paperDim.Renderers);
            var signDim = sign.GetComponent<PostWorldRoomLight>();
            Assert.IsNotNull(signDim, "EVRAK levhası oda ışığıyla söner");
            CollectionAssert.AreEqual(new Renderer[] { plate }, signDim.Renderers, "levhanın ışıksız malzemesi");
            CollectionAssert.AreEqual(new UnityEngine.UI.Graphic[] { sign.Find("TXT_Levha").GetComponent<TMPro.TMP_Text>() }, signDim.Graphics, "levhanın yazısı");
            var beacon = T("Shell/Exposure panel/ExposureBoard/Frame/Tepe lambası/Kubbe").GetComponent<MeshRenderer>();
            Assert.AreSame(RoomMat("tepeCam"), beacon.sharedMaterial, "tepe lambasının sönük camı (alarmLampOff'un oda kopyası)");
            Assert.AreSame(RoomMat("tepeCam"), new UnityEditor.SerializedObject(T("Shell/Exposure panel").GetComponentInChildren<ExposurePanel>(true))
                .FindProperty("lampOff").objectReferenceValue, "ExposurePanel.lampOff");
            // 8b: masadaki monitörün sönük fosforu kendi anahtarında (7. adımın d15 değeri); baskın geçişinin sönük öğeleri (kod, kamera ve
            // alt satırı, boş senkron kutularının kenarı) genel crt.phosphorDim'de: tasarım K5b'nin #5E9C73'ü (Ek 4 paketinde geçişin karesi yok)
            var crt = new UnityEditor.SerializedObject(Room().GetComponentInChildren<CrtScreen>(true));
            foreach (var f in new[] { "channel", "title", "sub", "team", "front", "hint" })
                Col("colors.crt.deskPhosphorDim", ((TMPro.TMP_Text)crt.FindProperty(f).objectReferenceValue).color, "CRT " + f);
            Assert.AreEqual("#5E9C73", (string)At("colors.crt.phosphorDim"), "geçişin sönük fosforu 1.4 değerinde (K5b)");
            var transition = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CrtTransition>(true)).Single();
            var tso = new UnityEditor.SerializedObject(transition);
            foreach (var f in new[] { "code", "cameraLine", "footer" })
                Col("colors.crt.phosphorDim", ((TMPro.TMP_Text)tso.FindProperty(f).objectReferenceValue).color, "geçiş " + f);
            var boxes = tso.FindProperty("boxes");
            Assert.AreEqual(10, boxes.arraySize, "senkron kutuları");
            for (int i = 0; i < boxes.arraySize; i++)
            {
                var box = (UnityEngine.UI.Image)boxes.GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.Greater(box.transform.childCount, 0, "kutu " + (i + 1) + " kenarı");
                Col("colors.crt.phosphorDim", box.transform.GetChild(0).GetComponent<UnityEngine.UI.Image>().color, "geçiş kutu " + (i + 1) + " kenarı");
            }
        }

        /// <summary>
        /// 7. adım düzeltmesi (K45): <see cref="PostWorldRoomLight"/> Graphic rengini ve renderer'ın <c>_BaseColor</c>'ını oda ışığıyla
        /// çarpar (saydamlık aynı); ışık tamken renderer'ın bloğu kalkar, renk tabana döner.
        /// </summary>
        [Test]
        public void PostWorldRoomLight_ScalesColorsWithRoomLight()
        {
            var go = new GameObject("pw", typeof(RectTransform), typeof(Canvas));
            var cube = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            try
            {
                var img = new GameObject("img", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
                img.transform.SetParent(go.transform, false);
                img.color = new Color(0.8f, 0.6f, 0.4f, 0.9f);
                mat.SetColor("_BaseColor", new Color(0.9f, 0.8f, 0.7f, 1));
                var r = cube.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                var dim = go.AddComponent<PostWorldRoomLight>();
                dim.Configure(new UnityEngine.UI.Graphic[] { img }, new Renderer[] { r });
                dim.Apply(0.5f);
                Assert.AreEqual(0.4f, img.color.r, 1e-5f); Assert.AreEqual(0.3f, img.color.g, 1e-5f); Assert.AreEqual(0.2f, img.color.b, 1e-5f);
                Assert.AreEqual(0.9f, img.color.a, 1e-5f, "saydamlık aynı");
                var block = new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                Assert.AreEqual(0.45f, block.GetColor("_BaseColor").r, 1e-5f, "levhanın rengi × ışık");
                Assert.AreEqual(0.35f, block.GetColor("_BaseColor").b, 1e-5f);
                Assert.AreEqual(0.9f, mat.GetColor("_BaseColor").r, 1e-6f, "paylaşımlı malzeme değişmez");
                dim.Apply(1);
                Assert.AreEqual(0.8f, img.color.r, 1e-5f, "ışık tamken taban renk");
                Assert.IsFalse(r.HasPropertyBlock(), "ışık tamken blok kalkar");
                Assert.AreEqual(1f, dim.Applied);
            }
            finally
            {
                Object.DestroyImmediate(go); Object.DestroyImmediate(cube); Object.DestroyImmediate(mat);
            }
        }

        // ================================================================== Ek 4 · E3 adım 3

        /// <summary>
        /// E3 3a (geliştirici (b), Q6): <c>OpeningSequence.deskLamp</c> sahnede <c>SiginakRoom/Desk lamp light</c>'a bağlı (lambanın
        /// çocuğu değil, E2 3f); vardiya dizisi (<c>ShiftSequence.deskLamp</c>) ve poz tarifi (<c>PoseLighting</c>'in <c>deskLamp</c> bağı)
        /// aynı ışığa yazar. Tarifin poz 0 şiddeti sahnenin değeri (açılış K1'de ondan başlar); yeni harekâtın gecikmesi tokendan (0,15 s).
        /// </summary>
        [Test]
        public void Scene_E3Step3a_OpeningDeskLampBound()
        {
            RequireScene();
            var light = T("Desk lamp light").GetComponent<Light>();
            Assert.IsNotNull(light, "Desk lamp light");
            var seq = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<OpeningSequence>(true)).Single();
            Assert.AreSame(light, new UnityEditor.SerializedObject(seq).FindProperty("deskLamp").objectReferenceValue, "OpeningSequence.deskLamp → Desk lamp light");
            var shift = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ShiftSequence>(true)).Single();
            Assert.AreSame(light, new UnityEditor.SerializedObject(shift).FindProperty("deskLamp").objectReferenceValue, "vardiya dizisi aynı ışığa yazar");
            var pl = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PoseLighting>(true)).Single();
            Assert.AreSame(light, Enumerable.Range(0, pl.BindingCount).Select(pl.BindingAt).Single(b => b.id == "deskLamp").light, "poz tarifi aynı ışığa yazar");
            Assert.IsTrue(pl.Recipe.TryGet(SiginakPose.Desk, out var k1));
            Assert.AreEqual(light.intensity, k1.lights.Single(l => l.id == "deskLamp").intensity, 1e-4f, "açılışın K1 tabanı tarifin poz 0 şiddeti");
            Assert.AreEqual(0.15f, (float)At("motion.opening.deskLampDelayS"), 1e-5f, "yeni harekâtta lamba ampulden 0,15 s sonra (Q6)");
            Assert.AreEqual(1.2f, (float)At("motion.entrance.m3.deskLampAtS"), 1e-5f, "menüden dönüşte lamba damgadan 1,2 s sonra (E1 K37)");
        }

        /// <summary>
        /// E3 3b (Ek4-S41, geliştirici Q14): İFŞA'nın yanık merceği kendi ışımalı malzemesi (<c>e3_ifsa_mercek</c>; <c>cellLow</c> = <c>cellHigh</c>),
        /// boş mercek koyu cam (<c>e3_ifsa_mercek_bos</c>; <c>cellEmpty</c> = <c>cellEmptyHigh</c>: kırmızı kenarlı boş mercek kesik kenarla yer
        /// değiştirdi, iki kırmızı işaret üst üste çizilmez); YZ ALARMI'nın malzemeleri değişmez. Hücre başına kesik kenar (<c>alarmRims</c>):
        /// "Kesik kenar" hücrenin çocuğu, mesh <c>e3_ifsa_kesik_kenar</c> (iç kenarı kapağın dış çizgisi, genişliği tokendan), ışıksız
        /// <c>e3_ifsa_halka</c> (renk <c>alarmRims.color</c>), PostWorld (8), gölgesiz, sahnede kapalı; kapağın ön yüzünün önünde
        /// (<c>zFrontMm</c>); oda ışığıyla <see cref="PostWorldRoomLight"/> söndürür. Bayrak sahnede tokenın değeri (açık). Davranış (Show):
        /// eşikten (alarmAt'ın hücresi) öncekiler hiç yanmaz, sonrakiler boşken yanar, doluyken söner; bayrak kapalıysa hiçbiri. K1'de kenarın
        /// iç kenarı kapağın kenarında (±1 px), genişliği tokendan.
        /// </summary>
        [Test]
        public void Scene_E3Step3b_ExposureLensAndAlarmRims()
        {
            RequireScene();
            var root = T("Shell/Exposure panel");
            var panel = root.GetComponent<ExposurePanel>();
            var so = new UnityEditor.SerializedObject(panel);
            Object Ref(string n) => so.FindProperty(n).objectReferenceValue;
            const string L = "exposure.cellLens.";
            var lens = RoomMat((string)At(L + "material"));
            var empty = RoomMat((string)At(L + "emptyMaterial"));
            Assert.AreEqual("e3_ifsa_mercek", lens.name);
            Assert.AreSame(lens, Ref("cellLow"), "cellLow → e3_ifsa_mercek");
            Assert.AreSame(lens, Ref("cellHigh"), "cellHigh → e3_ifsa_mercek (yanık hep kırmızı)");
            Assert.AreSame(empty, Ref("cellEmpty"), "boş mercek koyu cam");
            Assert.AreSame(empty, Ref("cellEmptyHigh"), "Q14: kırmızı kenarlı boş mercek yerine kesik kenar");
            Assert.AreEqual("Universal Render Pipeline/Lit", lens.shader.name, "mercek URP/Lit");
            Assert.IsTrue(lens.IsKeywordEnabled("_EMISSION"), "mercek ışımalı");
            var e = lens.GetColor("_EmissionColor");
            Assert.Greater(e.r, 8 * Mathf.Max(e.g, e.b), "ışıma kırmızı (R ≫ G, B)");
            var alarm = T("Shell/Alarm panel").GetComponent<AlarmPanel>();
            var aso = new UnityEditor.SerializedObject(alarm);
            Assert.AreEqual("alarmStepRed", aso.FindProperty("cellHigh").objectReferenceValue.name, "YZ ALARMI'nın ortak malzemesi değişmez");

            const string R = L + "alarmRims.";
            Assert.AreEqual(true, (bool)At(R + "enabled"), "Q14: bayrak açık");
            Assert.AreEqual((bool)At(R + "enabled"), so.FindProperty("alarmRimsEnabled").boolValue, "sahnedeki bayrak tokenın değeri");
            var halka = RoomMat((string)At(R + "material"));
            Assert.AreEqual("e3_ifsa_halka", halka.name);
            Assert.AreEqual("Universal Render Pipeline/Unlit", halka.shader.name, "kenar ışıksız");
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(Hex(R + "color")), ColorUtility.ToHtmlStringRGB(halka.GetColor("_BaseColor")), "kenar rengi tokendan");
            var mesh = Rev6Ek4RoomMeshes.LoadExposureRim();
            Assert.IsNotNull(mesh, "kesik kenar mesh'i");
            var cap = (JArray)At("exposure.cellCap.size");
            float w = (float)At(R + "widthMm") / 1000f, zFront = (float)At(R + "zFrontMm") / 1000f;
            Assert.AreEqual((float)cap[0] + 2 * w, mesh.bounds.size.x, 1e-4f, "kenarın dış genişliği = kapak + 2 × genişlik");
            Assert.AreEqual((float)cap[1] + 2 * w, mesh.bounds.size.y, 1e-4f, "kenarın dış boyu = kapak + 2 × genişlik");
            Assert.AreEqual(6, panel.AlarmRimCount, "altı kesik kenar");
            var dim = root.GetComponentsInChildren<PostWorldRoomLight>(true).Single();
            Assert.AreEqual(6, dim.Renderers.Length, "oda ışığıyla sönen altı kenar");
            var k1 = Rev6K1Camera.Make(Rig());
            try
            {
                for (int i = 0; i < 6; i++)
                {
                    var rim = panel.AlarmRim(i);
                    var c = panel.Cap(i);
                    Assert.IsNotNull(rim, "kenar " + i);
                    Assert.AreEqual("Kesik kenar", rim.name);
                    Assert.AreSame(c.transform.parent, rim.transform.parent, "kenar kapağın hücresinde " + i);
                    Assert.AreSame(mesh, rim.GetComponent<MeshFilter>().sharedMesh);
                    Assert.AreSame(halka, rim.sharedMaterial);
                    Assert.AreEqual(8, rim.gameObject.layer, "PostWorld");
                    Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, rim.shadowCastingMode);
                    Assert.IsFalse(rim.enabled, "sahnede kapalı (Paint açar)");
                    Assert.IsTrue(dim.Renderers.Contains(rim), "PostWorldRoomLight bağı " + i);
                    var cb = c.bounds;
                    Assert.AreEqual(cb.min.z - zFront, rim.transform.position.z, 1e-4f, "kenar kapağın ön yüzünün zFrontMm önünde " + i);
                    Assert.AreEqual(cb.center.x, rim.bounds.center.x, 1e-4f); Assert.AreEqual(cb.center.y, rim.bounds.center.y, 1e-4f);
                    // K1: kenarın iç kenarı kapağın kenarında (±1 px)
                    var capPx = PxBox(k1, new[] { new Vector3(cb.min.x, cb.min.y, cb.min.z), new Vector3(cb.max.x, cb.max.y, cb.min.z) });
                    var rb = rim.bounds;
                    var rimPx = PxBox(k1, new[] { new Vector3(rb.min.x + w, rb.min.y + w, rb.center.z), new Vector3(rb.max.x - w, rb.max.y - w, rb.center.z) });
                    Assert.AreEqual(capPx.x0, rimPx.x0, 1f); Assert.AreEqual(capPx.x1, rimPx.x1, 1f);
                    Assert.AreEqual(capPx.y0, rimPx.y0, 1f); Assert.AreEqual(capPx.y1, rimPx.y1, 1f);
                }
            }
            finally { Rev6K1Camera.Release(k1); }

            // Davranış: eşik 6, alarmAt 3 (Balance; değişmez) → highFrom = 3. hücre
            var b = new Corrigible.Core.Balance();
            int th = b.exposureThreshold, at = b.exposureAlarmAt;
            int from = Mathf.Max(1, ExposurePanel.CellsFor(at, th, 6)) - 1;
            bool[] On() => Enumerable.Range(0, 6).Select(i => panel.AlarmRim(i).enabled).ToArray();
            // Sahnenin kayıtlı hâli test sonunda geri yazılır (sınıfın öbür testleri aynı açık sahneyi okur)
            var cellsProp = so.FindProperty("cells");
            var lenses = Enumerable.Range(0, 6).Select(i => (Renderer)cellsProp.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
            var lensMats = lenses.Select(r => r.sharedMaterial).ToArray();
            var beaconR = (Renderer)Ref("beacon");
            var beaconMat = beaconR.sharedMaterial;
            try
            {
                foreach (int ex in new[] { 0, 2, 4, 6 })
                {
                    panel.Show(ex, th, at, false, false, "");
                    int lit = ExposurePanel.CellsFor(ex, th, 6);
                    var want = Enumerable.Range(0, 6).Select(i => i >= from && i >= lit).ToArray();
                    CollectionAssert.AreEqual(want, On(), "ifşa " + ex + ": eşikten öncekiler kapalı, alarm bölgesinde boşken açık, doluyken kapalı");
                    for (int i = 0; i < 6; i++) Assert.AreEqual(i >= lit, panel.Cap(i).enabled, "kapak " + i + " (ifşa " + ex + ")");
                }
                panel.Show(0, th, 0, false, false, "");
                CollectionAssert.AreEqual(new bool[6], On(), "alarmAt 0: alarm bölgesi yok");
                panel.Show(0, th, at, false, false, "");
                panel.AlarmRimsEnabled = false;
                CollectionAssert.AreEqual(new bool[6], On(), "bayrak kapalı: hiçbiri yanmaz");
            }
            finally
            {
                panel.AlarmRimsEnabled = true;
                panel.Show(0, th, at, false, false, "");
                for (int i = 0; i < 6; i++) { lenses[i].sharedMaterial = lensMats[i]; panel.AlarmRim(i).enabled = false; panel.Cap(i).enabled = true; }
                beaconR.sharedMaterial = beaconMat;
            }
        }

        /// <summary>
        /// E3 3d (K43, K45): YZ ALARMI'nın başlık yuvası (AlarmBoard örneğinin <c>Body</c> 3. yuvası) kendi kopyasında (<c>e3_krem_alarm</c>;
        /// örneğin geçersiz kılması, prefab varlığı <c>e2_krem_emaye</c>'de); İFŞA başlığı, priz ve EVRAK etiketi <c>e2_krem_emaye</c>'de kalır.
        /// KURTARILAN BÖLGELER'in başlık şeridi <c>corkCard</c>'ın oda kopyasında (<c>e3_mantar_serit</c>); on iki fiş <c>corkCard</c>'da kalır.
        /// </summary>
        [Test]
        public void Scene_E3Step3d_AlarmTitleAndFreedStrip()
        {
            RequireScene();
            var body = T("Shell/Alarm panel/AlarmBoard/Body").GetComponent<MeshRenderer>();
            Assert.AreSame(RoomMat("kremAlarm"), body.sharedMaterials[3], "YZ ALARMI başlığı e3_krem_alarm");
            var prefab = UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(body);
            Assert.IsNotNull(prefab, "AlarmBoard örneği");
            Assert.AreEqual("plate", prefab.sharedMaterials[3].name, "prefab varlığı değişmez (Rev3 plate; e2 ve e3 kopyaları örneğin geçersiz kılması)");
            var krem = RoomMat("kremEmaye");
            foreach (var n in new[] { "Shell/Exposure panel/ExposureBoard/Frame/Title plate/Body", "Shell/Lamp socket" })
                Assert.AreSame(krem, T(n).GetComponent<Renderer>().sharedMaterials[0], n + ": e2_krem_emaye'de kalır (0. yuva; prizin 1. yuvası fiş)");
            Assert.AreSame(RoomMat("mantarSerit"), T("Shell/Freed board/Başlık şeridi/Body").GetComponent<Renderer>().sharedMaterial, "şerit e3_mantar_serit");
            var cork = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Corrigible/Desk/Art/Rev3/Materials/corkCard.mat");
            for (int i = 1; i <= 12; i++)
                Assert.AreSame(cork, T("Shell/Freed board/Slot " + i + "/Fiş/Body").GetComponent<Renderer>().sharedMaterial, "fiş " + i + " corkCard'da");
        }

        /// <summary>Görünür harflerin mürekkep kutusu K1 pikselinde (glif ölçüleri; SDF dolgusu hariç), sol üst köken.</summary>
        static (float x0, float x1, float y0, float y1) InkPx(Camera k1, TMPro.TMP_Text t)
        {
            t.ForceMeshUpdate();
            var pts = new List<Vector3>();
            var info = t.textInfo;
            for (int i = 0; i < info.characterCount; i++)
            {
                var c = info.characterInfo[i];
                if (!c.isVisible) continue;
                var m = c.textElement.glyph.metrics;
                float x0 = c.origin + m.horizontalBearingX * c.scale, x1 = x0 + m.width * c.scale;
                float y1 = c.baseLine + m.horizontalBearingY * c.scale, y0 = y1 - m.height * c.scale;
                pts.Add(t.transform.TransformPoint(new Vector3(x0, y0, 0)));
                pts.Add(t.transform.TransformPoint(new Vector3(x1, y1, 0)));
            }
            Assert.IsNotEmpty(pts, t.name + ": görünür harf");
            return PxBox(k1, pts);
        }
    }
}
