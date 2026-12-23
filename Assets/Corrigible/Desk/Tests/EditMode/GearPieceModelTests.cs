using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using Corrigible.Game.Raid;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Tesis ekipmanının parçaları (aşama 9; tasarım §5.4, yol E): yaylı taret, yürüyen yem, makaralı vinç, köpek, tel örgü, kalas duvar,
    /// hurda ve karo süsleri (kapalı/kalkık kepenk, sandık nişi kapalı/açık, tutuş krikosu) var olan mesh asset'lerinden ve Rev3 malzeme
    /// kütüphanesinden kurulmuş prefab'lar. Sözleşme: kütüphane alanları dolu; kök ölçeksiz ve dönüşsüz; birim ve engelde gövde dolu,
    /// görünen her renderer parlamaya katılır, çarpıştırıcı var; süslerde RaidPiece ve çarpıştırıcı yok (iç içe sandık hariç, tahta
    /// kaldırır); mesh'ler asset (çalışma anında geometri üretilmez); her alt meshin malzemesi var; kırmızı ve ışıma yok; üçgen bütçesi
    /// (engel ve süs ≤ 400, birim ≤ 1500); Unit/Object dalları kendi alanını döndürür, yedek ölçek uygulanmaz. Telsiz istasyonu: ortak/telsiz_istasyonu
    /// (<c>relay</c>, RadioStation; nesne) aynı sözleşmeyle.
    /// </summary>
    public sealed class GearPieceModelTests
    {
        const string LibraryPath = "Assets/Corrigible/Settings/RaidPieceLibrary.asset";
        static RaidPieceLibrary Lib => AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(LibraryPath);

        [Test]
        public void NewSignatureMachines_UseSixDistinctPrefabParts()
        {
            var names = new[] { "alev", "muhur", "tampon", "montaj", "kirag", "capa" };
            foreach (var name in names)
            {
                Assert.IsTrue(Lib.HasOwnPiece(name), name);
                // Ek 4 · E5 B4: altı imza makinesi tasarımın GLB'leriyle (makine/alev_robotu … capa_robotu)
                GlbCommon(name, Lib.Unit(name).gameObject, teamSide: false);
                Assert.IsNotNull(Lib.Unit(name).GetComponent<BoxCollider>(), name);
            }
            CollectionAssert.AllItemsAreUnique(names.Select(Lib.Unit));
        }

        /// <summary>
        /// Ek5-I2 (Ek5-S172 (b), S178 (b)): beş imza makinesinin iç modeli tasarımın boyunda, yani GLB'nin kök ölçeğinde (parça ölçeği
        /// ezmez; B4'ün kurucusu 1'e eziyordu, parça ~%9 büyüktü). Çarpıştırıcı ve etiket yüksekliği modelden gelmez, aynı kaldı.
        /// </summary>
        [Test]
        public void SignatureMachines_InnerModel_KeepsTheGlbScale()
        {
            var glbs = new Dictionary<string, string>
            {
                ["tampon"] = "tampon", ["capa"] = "capa_robotu", ["montaj"] = "montajci", ["muhur"] = "muhurleyici", ["alev"] = "alev_robotu",
            };
            foreach (var (kind, glb) in glbs.Select(p => (p.Key, p.Value)))
            {
                var piece = Lib.Unit(kind);
                var inner = piece.GetComponentsInChildren<Transform>(true).Single(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) && t != piece.transform);
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(GlbMeshDir + "makine/" + glb + ".glb").transform;
                Assert.AreEqual(GlbVariantDir + "makine/" + glb + ".prefab", AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(inner)), kind + " iç modeli");
                Assert.AreNotEqual(Vector3.one, source.localScale, glb + ": tasarımın kendi ölçeği (g.scale.setScalar)");
                Assert.AreEqual(source.localScale, inner.localScale, kind + ": iç model GLB'nin ölçeğinde");
                Assert.IsFalse(new SerializedObject(inner).FindProperty("m_LocalScale").prefabOverride, kind + ": ölçek ezilmez");
                // Aradaki düğümler (Visual, GLB_kok) ölçeksiz: modelin boyu yalnız GLB'den
                for (var t = inner.parent; t != null; t = t.parent) Assert.AreEqual(Vector3.one, t.localScale, kind + "/" + t.name + " ölçeksiz");
            }
        }

        static bool IsRed(Color c) { Color.RGBToHSV(c, out float h, out float s, out _); return (h < 0.04f || h > 0.96f) && s > 0.5f; }

        /// <summary>Parçanın kendi mesh'leri (iç içe Rev3 sandığı hariç: o kendi paketinin testinde).</summary>
        static IEnumerable<MeshFilter> OwnMeshes(GameObject go) =>
            go.GetComponentsInChildren<MeshFilter>(true).Where(f => PrefabUtility.GetNearestPrefabInstanceRoot(f.gameObject) == null);

        static int Triangles(IEnumerable<MeshFilter> filters) => filters.Sum(f => f.sharedMesh.triangles.Length / 3);

        static void Common(string name, GameObject go, int budget, bool teamSide = true)
        {
            Assert.IsNotNull(go, name + " atanmış");
            Assert.AreEqual(Vector3.one, go.transform.localScale, name + " kök ölçeksiz");
            Assert.AreEqual(Quaternion.identity, go.transform.localRotation, name + " kök dönüşsüz");
            var own = OwnMeshes(go).ToList();
            Assert.IsNotEmpty(own, name + " parçaları");
            foreach (var f in own)
            {
                Assert.IsNotNull(f.sharedMesh, name + "/" + f.name + " mesh");
                Assert.IsTrue(AssetDatabase.Contains(f.sharedMesh), name + "/" + f.name + ": mesh asset (çalışma anında üretilmez)");
                var r = f.GetComponent<MeshRenderer>();
                Assert.AreEqual(f.sharedMesh.subMeshCount, r.sharedMaterials.Length, name + "/" + f.name + ": her alt meshin malzemesi");
                foreach (var m in r.sharedMaterials)
                {
                    Assert.IsNotNull(m, name + "/" + f.name + " malzeme");
                    // Ek5-C2 (Ek5-V105): komuta odasıyla ortak Rev3 malzemesinin yerine envK'lı baskın kopyası (e5_<ad>)
                    string path = AssetDatabase.GetAssetPath(m);
                    bool rev3 = path.StartsWith(Rev3MaterialDir);
                    bool copy = path.StartsWith(RaidCopyPrefix) && AssetDatabase.LoadAssetAtPath<Material>(Rev3MaterialDir + path.Substring(RaidCopyPrefix.Length)) != null;
                    Assert.IsTrue(rev3 || copy, name + "/" + f.name + ": Rev3 malzeme kütüphanesinden ya da onun baskın kopyası: " + path);
                    if (teamSide) Assert.IsFalse(IsRed(m.GetColor("_BaseColor")), name + " kırmızı yok (ekip tarafı): " + m.name);
                    var e = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
                    Assert.IsTrue(e.r + e.g + e.b < 1e-4f, name + " ışıma yok: " + m.name);
                }
            }
            Assert.LessOrEqual(Triangles(own), budget, name + " üçgen bütçesi");
        }

        const string Rev3MaterialDir = "Assets/Corrigible/Desk/Art/Rev3/Materials/";
        const string RaidCopyPrefix = "Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/Materials/e5_";
        const string GlbVariantDir = "Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Baskin/";
        const string GlbMaterialDir = "Assets/Corrigible/Desk/Art/Rev6/Ek4/Baskin/Materials/";
        const string GlbMeshDir = "Assets/Corrigible/Desk/Art/Rev6/Ek4/Baskin/Glb/";

        /// <summary>
        /// Ek 4 · E5 B4: görüntüsü tasarımın GLB'si olan parça. Kök ölçeksiz ve dönüşsüz; görsel çocuk, Baskın GLB setinin varyantı
        /// (Prefabs/Rev6Ek4/Baskin, kaynağı Art/Rev6/Ek4/Baskin/Glb); mesh'ler asset, her alt meshin malzemesi var ve malzemeler setin
        /// (değerleri baskin_glb_malzeme.json'dan, Rev6Ek4MenuGlb'nin denetimi); üçgen ve ışıma tasarımın (manifest) değeri.
        /// </summary>
        static void GlbCommon(string name, GameObject go, bool teamSide = true)
        {
            Assert.IsNotNull(go, name + " atanmış");
            Assert.AreEqual(Vector3.one, go.transform.localScale, name + " kök ölçeksiz");
            Assert.AreEqual(Quaternion.identity, go.transform.localRotation, name + " kök dönüşsüz");
            var variants = go.GetComponentsInChildren<Transform>(true).Select(t => PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject))
                .Where(src => src != null).Select(AssetDatabase.GetAssetPath).Distinct().ToList();
            Assert.IsTrue(variants.Any(v => v.StartsWith(GlbVariantDir)), name + ": görsel çocuk Baskın GLB varyantı (" + string.Join(", ", variants) + ")");
            var filters = go.GetComponentsInChildren<MeshFilter>(true).ToList();
            Assert.IsNotEmpty(filters, name + " parçaları");
            foreach (var f in filters)
            {
                Assert.IsNotNull(f.sharedMesh, name + "/" + f.name + " mesh");
                Assert.IsTrue(AssetDatabase.GetAssetPath(f.sharedMesh).StartsWith(GlbMeshDir), name + "/" + f.name + ": mesh GLB setinden");
                var r = f.GetComponent<MeshRenderer>();
                Assert.AreEqual(f.sharedMesh.subMeshCount, r.sharedMaterials.Length, name + "/" + f.name + ": her alt meshin malzemesi");
                foreach (var m in r.sharedMaterials)
                {
                    Assert.IsNotNull(m, name + "/" + f.name + " malzeme");
                    string path = AssetDatabase.GetAssetPath(m);
                    Assert.IsTrue(path.StartsWith(GlbMaterialDir) || path.StartsWith(RaidCopyPrefix + name + "_"), name + "/" + f.name + ": GLB setinin malzemesi ya da parçanın kendi baskın malzemesi: " + path);
                    if (teamSide) Assert.IsFalse(IsRed(m.GetColor("_BaseColor")), name + " kırmızı yok (ekip tarafı): " + m.name);
                }
            }
        }

        [Test]
        public void UnitsAndBarriers_OwnPieces_Contract()
        {
            var lib = Lib;
            var pieces = new (string kind, RaidPiece piece, bool unit)[]
            {
                ("taret", lib.turret, true), ("yem", lib.decoy, true), ("vinc", lib.winch, true), ("kopek", lib.dog, true),
                ("tel", lib.wire, false), ("kalas", lib.plank, false), ("hurda", lib.scrap, false),
                // Telsiz istasyonu (kayıt 27; 22 Aralık 2026'dan beri ortak/telsiz_istasyonu): nesne, ekip tarafı, kırmızı yok
                (Baskin.StationKind, lib.relay, false),
            };
            foreach (var (kind, piece, unit) in pieces)
            {
                Assert.IsNotNull(piece, kind + " parçası atanmış");
                // Ek 4 · E5 B4: köpek (ortak/kopek) ve telsiz istasyonu (ortak/telsiz_istasyonu, ölçeksiz, enkazı gizli; SonSalter_TelsizIstasyonu) tasarımın GLB'leri
                if (kind == "kopek" || kind == Baskin.StationKind) GlbCommon(kind, piece.gameObject);
                // Ek 5 · G2a: kalas ve hurda tasarımın GLB'leri (kural/kalas, kural/hurda); hurdanın kırığı sönük makine gözü: koyu kırmızı tasarımın
                else if (kind == "kalas" || kind == "hurda") GlbCommon(kind, piece.gameObject, kind != "hurda");
                else Common(kind, piece.gameObject, unit ? 1500 : 400);
                Assert.IsTrue(lib.HasOwnPiece(kind), kind);
                Assert.AreEqual(Vector3.one, lib.FallbackScale(kind), kind + ": yedek ölçek uygulanmaz");
                Assert.AreSame(piece, unit ? lib.Unit(kind) : lib.Object(kind), kind + ": dal kendi alanını döndürür");
                var so = new SerializedObject(piece);
                var body = so.FindProperty("body").objectReferenceValue as Transform;
                Assert.IsNotNull(body, kind + " gövdesi");
                var tinted = Enumerable.Range(0, so.FindProperty("tinted").arraySize)
                    .Select(i => so.FindProperty("tinted").GetArrayElementAtIndex(i).objectReferenceValue as Renderer).ToList();
                Assert.IsFalse(tinted.Contains(null), kind + " boyananlarda boş yok");
                foreach (var r in body.GetComponentsInChildren<Renderer>().Where(r => r.GetComponent<TMP_Text>() == null))
                    CollectionAssert.Contains(tinted, r, kind + "/" + r.name + " parlamaya katılır");
                Assert.IsNotNull(piece.GetComponent<Collider>(), kind + ": tıklama için çarpıştırıcı");
                Assert.IsNull(so.FindProperty("hp").objectReferenceValue, kind + " can yazısı ortak ekran havuzunda");
            }
            // Ayırt edilebilirlik: kalas atışı keser (yüksek), tel ve hurda alçak; köpek piyondan alçak; birimler ve engeller ayrı parçalar
            float H(RaidPiece p) { var i = Object.Instantiate(p); try { return i.VisualHeight; } finally { Object.DestroyImmediate(i.gameObject); } }
            Assert.Greater(H(lib.plank), H(lib.wire), "kalas telden yüksek");
            Assert.Greater(H(lib.plank), H(lib.scrap), "kalas hurdadan yüksek");
            Assert.Less(H(lib.dog), H(lib.technician), "köpek piyondan alçak");
            Assert.AreEqual(8, pieces.Select(p => p.piece).Distinct().Count(), "her tür kendi parçası");
            Assert.Greater(H(lib.relay), H(lib.scrap), "istasyon (anten direği) hurdadan yüksek");
            CollectionAssert.DoesNotContain(new Object[] { lib.drone, lib.civilian, lib.technician, lib.cooling }, lib.Unit("taret"), "dron, sivil ya da yedek değil");
        }

        [Test]
        public void Decor_NoPieceNoCollider_Contract()
        {
            var lib = Lib;
            foreach (var (name, go) in new[] { ("shutter", lib.shutter), ("shutterOpen", lib.shutterOpen), ("crateNiche", lib.crateNiche), ("crateNicheOpen", lib.crateNicheOpen), ("holdJack", lib.holdJack) })
            {
                Common(name, go, 400);
                Assert.IsNull(go.GetComponent<RaidPiece>(), name + ": süs parça değil (seçilmez, etiketsiz)");
                foreach (var f in OwnMeshes(go)) Assert.IsNull(f.GetComponent<Collider>(), name + "/" + f.name + ": süs çarpıştırıcısız");
            }
            // Sandık nişi iç içe ikmal sandığını taşır (kapalı: kapaklı sandık; açık: boş tepsi)
            Assert.IsNotNull(lib.crateNiche.GetComponentInChildren<RaidPiece>(true), "kapalı nişte sandık");
            Assert.AreNotSame(lib.crateNiche, lib.crateNicheOpen);
        }

        /// <summary>Yedek kalıbı: parça atanmamışsa aygıt ve köpek Teknisyen piyonu ölçekli (dron değil), engel kırık dolap enkazından
        /// kurulur (sivil sunucu değil). Kütüphane kopyasında alanlar boşaltılır; asset değişmez.</summary>
        [Test]
        public void Fallbacks_TechnicianScaled_NotDrone()
        {
            var lib = Object.Instantiate(Lib);
            try
            {
                lib.turret = lib.decoy = lib.winch = lib.dog = null;
                lib.wire = lib.plank = lib.scrap = null;
                foreach (var kind in new[] { "taret", "yem", "vinc", "kopek" })
                {
                    Assert.IsFalse(lib.HasOwnPiece(kind), kind);
                    Assert.AreSame(lib.technician, lib.Unit(kind), kind + ": yedek ekip piyonu");
                    Assert.AreEqual(lib.gearUnitFallbackScale, lib.FallbackScale(kind), kind);
                }
                foreach (var kind in new[] { "tel", "kalas", "hurda" })
                {
                    Assert.IsFalse(lib.HasOwnPiece(kind), kind);
                    Assert.AreEqual(lib.barrierFallbackScale, lib.FallbackScale(kind), kind);
                }
                Assert.AreSame(lib.drone, lib.Unit("dron"), "eski türler aynı");
                Assert.AreSame(lib.relay, lib.Object(Baskin.StationKind), "telsiz istasyonu");
                Assert.AreEqual(Vector3.one, lib.FallbackScale(Baskin.StationKind));
            }
            finally { Object.DestroyImmediate(lib); }
        }
    }
}
