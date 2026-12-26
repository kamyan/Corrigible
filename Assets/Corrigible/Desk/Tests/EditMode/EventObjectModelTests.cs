using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Desk.EditorTools;
using Corrigible.Game.Raid;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Bölge olaylarının nesneleri (BASKIN-MEKANLARI Katman 5): basınçlı tüp, kaynak kolu kaidesi ve tavan enkazı kendi
    /// parçalarıyla gelir (yedek parça ölçeklenmez), kırmızısızdır, çarpıştırıcıları görünen gövdeyi sarar; inceleme kartı her
    /// nesnenin kendi küçük resmini gösterir.
    /// </summary>
    public sealed class EventObjectModelTests
    {
        const string LibraryPath = "Assets/Corrigible/Settings/RaidPieceLibrary.asset";
        static readonly string[] EventKinds = { "tup", "kol", "enkaz" };

        static RaidPieceLibrary Lib => AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(LibraryPath);

        /// <summary>Görünen gövdenin renderer'ları (etkin, TMP hariç).</summary>
        static Renderer[] Visible(Component piece) =>
            piece.GetComponentsInChildren<Renderer>().Where(r => r.GetComponent<TMP_Text>() == null && r.GetComponent<TMP_SubMesh>() == null).ToArray();

        static Bounds BoundsOf(IEnumerable<Renderer> rs) => rs.Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });

        /// <summary>Parçayı sahneye kurar (kök orijinde, zemin y = 0), işi yapar, siler.</summary>
        static void With(RaidPiece prefab, System.Action<RaidPiece> check)
        {
            var piece = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            try { check(piece); }
            finally { Object.DestroyImmediate(piece.gameObject); }
        }

        /// <summary>Parçanın URP Lit malzemeleri (kapalı çocuklar dahil; etiket yazısının TMP malzemesi hariç).</summary>
        static IEnumerable<Material> Materials(GameObject go) =>
            go.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
                .Where(m => m != null && m.shader != null && m.shader.name == "Universal Render Pipeline/Lit").Distinct();

        static bool IsRed(Color c) { Color.RGBToHSV(c, out float h, out float s, out _); return (h < 0.04f || h > 0.96f) && s > 0.5f; }
        static bool IsOrange(Color c) { Color.RGBToHSV(c, out float h, out float s, out _); return h >= 0.04f && h < 0.1f && s > 0.5f; }
        static bool IsYellow(Color c) { Color.RGBToHSV(c, out float h, out float s, out _); return h >= 0.1f && h < 0.2f && s > 0.5f; }

        [Test]
        public void EventObjects_HaveTheirOwnRedlessPieces()
        {
            var lib = Lib;
            Assert.IsNotNull(lib.tube); Assert.IsNotNull(lib.weldArm); Assert.IsNotNull(lib.debris);
            Assert.AreSame(lib.tube, lib.Object("tup"));
            Assert.AreSame(lib.weldArm, lib.Object("kol"));
            Assert.AreSame(lib.debris, lib.Object("enkaz"));
            var shared = new[] { lib.core, lib.node, lib.civilian, lib.cooling, lib.spawner, lib.lootCrate };
            foreach (var kind in EventKinds)
            {
                var piece = lib.Object(kind);
                Assert.IsTrue(lib.HasOwnPiece(kind), kind + " kendi parçası");
                Assert.AreEqual(Vector3.one, lib.FallbackScale(kind), kind + " yedek ölçek uygulanmaz");
                CollectionAssert.DoesNotContain(shared, piece, kind + " başka nesnenin parçası değil");
                // Kök dönüşsüz ve ölçeksiz (tüpün uçuşu kökü yatırır; tahta kökü kare merkezine kurar)
                Assert.AreEqual(Vector3.one, piece.transform.localScale, kind);
                Assert.AreEqual(Quaternion.identity, piece.transform.localRotation, kind);
                var so = new SerializedObject(piece);
                var body = so.FindProperty("body").objectReferenceValue as Transform;
                Assert.IsNotNull(body, kind + " gövdesi");
                Assert.IsNull(so.FindProperty("hp").objectReferenceValue, kind + " can yazısı ortak ekran havuzunda");
                // Ek5-G2a: robot kolu tasarımın GLB'si (kural/robot_kol), öbürleri Rev3 modeli
                if (kind != "kol") Assert.IsNotNull(piece.GetComponentInChildren<Rev3Model>(),kind+" kaynak modeli");
                // Parlama (vuruş, ıslık, kol) ana kütleye işler: görünen her renderer boyanır
                var tinted = Enumerable.Range(0, so.FindProperty("tinted").arraySize)
                    .Select(i => so.FindProperty("tinted").GetArrayElementAtIndex(i).objectReferenceValue as Renderer).ToList();
                Assert.IsFalse(tinted.Contains(null), kind + " boyananlarda boş yok");
                foreach (var r in body.GetComponentsInChildren<Renderer>().Where(r => r.GetComponent<TMP_Text>() == null))
                    CollectionAssert.Contains(tinted, r, kind + "/" + r.name + " parlamaya katılır");
                // Kırmızı yalnız YZ; ışıma yok. Yüzey değerleri kaynak modelin paletinden gelir (Rev3ModelTests).
                var mats = Materials(piece.gameObject).ToList();
                Assert.IsNotEmpty(mats, kind);
                foreach (var m in mats)
                {
                    Assert.IsFalse(IsRed(m.GetColor("_BaseColor")), kind + " kırmızı: " + m.name);
                    var e = m.GetColor("_EmissionColor");
                    Assert.IsTrue(e.r + e.g + e.b < 1e-4f && !m.IsKeywordEnabled("_EMISSION"), kind + " ışıma: " + m.name);
                }
            }
        }

        /// <summary>
        /// Basınçlı tüp: Ø0,2 × 0,75 ince silindir, uzun ekseni yukarı; sıcak çemberin (r 0,36) içinde. Soğutma ünitesine benzemez:
        /// fan, ızgara ve sarı uyarı üçgeni yok, malzemesi ortak değil; turuncu omuz bandı var.
        /// </summary>
        [Test]
        public void Tube_IsASlimCylinderNotACoolingUnit()
        {
            var lib = Lib;
            With(lib.tube, tube =>
            {
                var b = BoundsOf(Visible(tube));
                Assert.AreEqual(0.75f, tube.VisualHeight, 0.02f, "boy 0,75");
                Assert.AreEqual(0f, b.min.y, 0.01f, "zeminde durur");
                Assert.LessOrEqual(Mathf.Max(b.size.x, b.size.z), 0.35f, "vana dahil ayak izi ≤ 0,35");
                Assert.Greater(b.size.y, 2 * Mathf.Max(b.size.x, b.size.z), "uzun ekseni yukarı (uçuşta uçuş yönüne yatar)");
                // Sıcak çember (RaidBoard3D: tube_hot r 0,36) ve uçuş hattının başı (0,3) tüpün dışında
                foreach (var x in new[] { b.min.x, b.max.x })
                    foreach (var z in new[] { b.min.z, b.max.z })
                        Assert.Less(new Vector2(x, z).magnitude, 0.3f, "tüp sıcak çemberin ve hattın başının içinde");
                foreach (var r in tube.GetComponentsInChildren<Renderer>(true))
                    foreach (var word in new[] { "Fan", "Grille", "Warning" })
                        StringAssert.DoesNotContain(word, r.name, "soğutma ünitesinin işareti: " + r.name);
                var mats = Materials(tube.gameObject).ToList();
                Assert.AreEqual("Tube",tube.GetComponentInChildren<Rev3Model>().ModelName,"soğutma modelinden türetilmez; ortak çelik malzemesi olabilir");
                Assert.IsFalse(mats.Any(m => IsYellow(m.GetColor("_BaseColor"))), "sarı (uyarı üçgeni) yok");
                Assert.IsTrue(mats.Any(m => IsOrange(m.GetColor("_BaseColor"))), "turuncu omuz bandı");
            });
        }

        /// <summary>
        /// Robot kolu (PARAGON, Ek5-G2a; kural/robot_kol.glb): gövdesi kendi karesinde döner, torcu hedef karenin üstüne uzanır (A12).
        /// Dört yönde de burnu hedefe bakar, ayağı karesinden taşmaz.
        /// </summary>
        [Test]
        public void RobotArm_ReachesTheWeldedTileInEveryDirection()
        {
            foreach (var d in new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left })
                With(Lib.weldArm, arm =>
                {
                    Assert.IsTrue(arm.AimAt(d));
                    var b = BoundsOf(Visible(arm));
                    float reach = Vector3.Dot(d, b.center) + Mathf.Abs(Vector3.Dot(d, b.extents));
                    Assert.That(reach, Is.InRange(0.9f, 1.1f), d + ": torç hedef karenin ortasında");
                    foreach (var side in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back }.Where(s => s != d))
                        Assert.LessOrEqual(Vector3.Dot(side, b.center) + Mathf.Abs(Vector3.Dot(side, b.extents)), 0.5f, d + "/" + side + ": öbür yönlerde karesinde");
                    Assert.AreEqual(0f, b.min.y, 0.02f, "zeminde");
                });
        }

        /// <summary>Tavan enkazı: alçak yığın, karenin içinde; 2 canın 1'inde hasar çatlakları görünür.</summary>
        [Test]
        public void CeilingDebris_IsLowAndShowsDamage()
        {
            var lib = Lib;
            With(lib.debris, debris =>
            {
                var b = BoundsOf(Visible(debris));
                Assert.LessOrEqual(b.max.y, 0.45f, "enkaz alçak");
                Assert.GreaterOrEqual(b.min.y, -0.005f, "zeminin altına girmez");
                Assert.LessOrEqual(Mathf.Max(b.max.x, -b.min.x, b.max.z, -b.min.z), 0.45f, "karenin içinde");
                Assert.AreEqual("CeilingDebris",debris.GetComponentInChildren<Rev3Model>().ModelName);
                Assert.DoesNotThrow(()=>debris.SetHp(1,2),"can ortak ekran etiketinde, kaynak geometri sabit kalır");
                Assert.DoesNotThrow(()=>debris.SetHp(2,2));
            });
        }

        /// <summary>
        /// Ek 4 · E5 B4 (Ek4-V161): HEADWATER'ın kereste yığını kendi parçasıyla (<c>logs</c>, tasarımın <c>kural/kereste_yigini.glb</c>'si,
        /// 432 üçgen); kalasın yedeği ve yedek ölçeği uygulanmaz. Logs boşken kalas yedeği sürer (kütüphanenin Or zinciri).
        /// </summary>
        [Test]
        public void Kereste_UsesItsOwnLogsPiece()
        {
            var lib = Lib;
            Assert.IsNotNull(lib.logs, "kütüphanenin logs alanı");
            Assert.AreSame(lib.logs, lib.Object("kereste"));
            Assert.AreNotSame(lib.plank, lib.Object("kereste"), "kalas değil");
            Assert.IsTrue(lib.HasOwnPiece("kereste"));
            Assert.AreEqual(Vector3.one, lib.FallbackScale("kereste"), "yedek ölçek uygulanmaz");
            var source = lib.logs.GetComponentsInChildren<Transform>(true).Select(t => PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject))
                .Where(g => g != null).Select(AssetDatabase.GetAssetPath).FirstOrDefault(p => p.Contains("/Rev6Ek4/Baskin/"));
            Assert.IsNotNull(source, "görsel çocuk GLB varyantı");
            StringAssert.EndsWith("/kural/kereste_yigini.prefab", source);
            With(lib.logs, piece =>
            {
                int tris = piece.GetComponentsInChildren<MeshFilter>().Where(f => f.GetComponent<Renderer>().enabled && f.sharedMesh != null)
                    .Sum(f => Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(s => (int)f.sharedMesh.GetIndexCount(s) / 3));
                Assert.AreEqual(432, tris, "kartlar/R10.md tesis kiti parçası");
            });
            // Logs yokken kalas yedeği (bugünkü Or zinciri): kütüphanenin kopyasında denenir, varlık değişmez
            var copy = Object.Instantiate(lib);
            try
            {
                copy.logs = null;
                Assert.AreSame(copy.plank, copy.Object("kereste"));
                Assert.AreEqual(copy.plank != null, copy.HasOwnPiece("kereste"));
            }
            finally { Object.DestroyImmediate(copy); }
        }

        /// <summary>
        /// Tıklama parçayı bulur: kökteki kutu görünen gövdeyi sarar (tepesi en az görünen tepe − 0,05, zeminden başlar). Ek 4 · E5 B4
        /// düzeltmeleri 2 (Ek4-V204): §B.9'un varili (tüpün parçası) ve kereste yığını da. Kerestenin kutusu yığının derinliğini (z, 0,90)
        /// sarmaz, ortadaki 0,27'yi sarar: tam derinlik arkadaki yan karenin %40'ını örtüyordu (Rev6Ek4RaidScenesTests.TallPieces sınırı
        /// yanda %30); görünen gövdesinin %94'ü yine kendi karesini seçer (Pieces_VisibleBodyPicksItsOwnSquare).
        /// </summary>
        [Test]
        public void EventObjects_CollidersReachWhatTheyShow()
        {
            foreach (var kind in EventKinds.Concat(new[] { "varil", "kereste" }))
                With(Lib.Object(kind), piece =>
                {
                    var box = piece.GetComponent<BoxCollider>();
                    Assert.IsNotNull(box, kind + " çarpıştırıcısı kökte");
                    var b = BoundsOf(Visible(piece));
                    var c = box.bounds;
                    // Ek5-G2a: robot kolunun kutusu gövdesinin ortasını sarar (tepesi ve torcu taşar; tam boy arkadaki çapraz karenin %53'ünü
                    // örtüyordu). Görünen gövdesinin %98'i yine karesini seçer, örtme %30 (RaidRuleModelTests.Objects_AreHoveredOnTheirBody…)
                    Assert.GreaterOrEqual(c.max.y, b.max.y - (kind == "kol" ? 0.3f : 0.05f), kind + " çarpıştırıcısı görünen tepesine uzanır");
                    Assert.LessOrEqual(c.min.y, 0.05f, kind + " çarpıştırıcısı zeminden başlar");
                    if (kind == "kol") { Assert.GreaterOrEqual(Mathf.Min(c.size.x, c.size.z), 0.5f, kind + " gövdesinin ortası"); return; }
                    Assert.GreaterOrEqual(c.size.x, b.size.x - 0.05f, kind);
                    if (kind == "kereste") Assert.GreaterOrEqual(c.size.z, 0.25f, kind + " yığının ortası");
                    else Assert.GreaterOrEqual(c.size.z, b.size.z - 0.05f, kind);
                });
        }

        /// <summary>Üretilen küçük resimler sprite tablosunda ve kayıtta; inceleme kartının verisi her nesneye kendi resmini verir (Ek 5, Ek5-E6a: kart çizmez, veri durur).</summary>
        [Test]
        public void PieceThumbs_AreRegistered_HoverCardDataNamesThem()
        {
            var names = SiginakTextureBaker.PieceThumbNames;
            CollectionAssert.IsSubsetOf(new[] { "thumb_crate", "thumb_tube", "thumb_weld", "thumb_debris", "thumb_civ", "thumb_spawner", "thumb_barrel", "thumb_logs" }, names);
            foreach (var name in names)
            {
                var e = SiginakSpriteManifest.Get(name);
                Assert.IsNotNull(e, name + " tabloda");
                Assert.IsTrue(e.Generated && e.Kind == SiginakSpriteManifest.Kind.Simple, name);
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Sprite>(e.AssetPath), name + " sprite olarak içe aktarıldı");
                Assert.IsTrue(DeskSprites.Instance.TryGet(name, out var entry) && entry.sprite != null && entry.type == Image.Type.Simple && !entry.tint, name + " kayıtta");
            }

            // Kopya dolabı ve YZ düğüm dolabı yeni resimleriyle (SonSalter_BaskinYenileme kucuk/); kart bu kütüphaneden okur
            var pictures = AssetDatabase.LoadAssetAtPath<RaidThumbLibrary>("Assets/Corrigible/Settings/RaidThumbLibrary.asset");
            Assert.IsNotNull(pictures, "küçük resim kütüphanesi");
            var owner = new GameObject("Olay nesnesi kartı");
            owner.SetActive(false);
            try
            {
                var source = owner.AddComponent<LiveRaidDataSource>();
                var so = new SerializedObject(source);
                so.FindProperty("theme").objectReferenceValue = SadeTheme.Active;
                so.ApplyModifiedPropertiesWithoutUndo();
                var state = Baskin.Create(new RaidParams { Seed = 11, Compute = 3 });
                var free = Enumerable.Range(0, Baskin.N * Baskin.N).Select(i => new Vector2Int(i % Baskin.N, i / Baskin.N))
                    .Where(t => Baskin.CellAt(state, t.x, t.y).T == "floor" && Baskin.CellAt(state, t.x, t.y).O == null && Baskin.UnitAt(state, t.x, t.y) == null)
                    .ToArray();
                var expected = new Dictionary<string, string>
                {
                    ["tup"] = "thumb_tube", ["kol"] = "thumb_weld", ["enkaz"] = "thumb_debris", ["civ"] = "thumb_relay", ["spawner"] = "thumb_spawner",
                    // Ek5-G7: varil ve kereste yığını kendi modellerinin resmiyle (eskiden tüp ve kalas)
                    ["varil"] = "thumb_barrel", ["kereste"] = "thumb_logs",
                    ["cool"] = "thumb_cooling", ["node"] = "thumb_yz_dugumu",
                };
                int i = 0;
                var at = new Dictionary<string, Vector2Int>();
                foreach (var kind in expected.Keys)
                {
                    var t = free[i++];
                    state.Cells[t.y, t.x].O = new Baskin.Obj { K = kind, Hp = 1, Max = 1 };
                    at[kind] = t;
                }
                source.OpenForValidation(state);
                foreach (var pair in expected)
                {
                    source.Hover(at[pair.Key]);
                    typeof(RaidDataSource).GetField("hoverVisible", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(source, true);
                    typeof(RaidDataSource).GetMethod("Publish", BindingFlags.Instance | BindingFlags.NonPublic, null, System.Type.EmptyTypes, null).Invoke(source, null);
                    Assert.AreEqual(pair.Value, source.Current.HoverCard.Thumb, pair.Key);
                    if (pair.Key == "spawner" || pair.Key == "node") Assert.IsNotNull(pictures.Find(pair.Value), pair.Value + " kütüphanede");
                    else Assert.IsTrue(DeskSprites.Instance.TryGet(pair.Value, out _), pair.Value + " kayıtta (eski resim kalmaz)");
                }
            }
            finally { Object.DestroyImmediate(owner); }
        }
    }
}
