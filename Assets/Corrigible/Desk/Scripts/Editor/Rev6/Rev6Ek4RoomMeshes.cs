using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Desk.EditorTools.Rev6;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Ek 4 · E2 odanın kendi mesh'leri ve çerezleri (tokenlardan; sahne kurmaz):
    /// <list type="bullet">
    /// <item><c>e2_kurtarilan_pano</c> (2c, K25): KURTARILAN BÖLGELER panosunun gövdesi. İki alt mesh: 0 çerçeve (ön yüz, iç pah, dış yanlar;
    /// <c>materials.room.e2.ceviz</c>), 1 zemin (geri çekilmiş mantar; <c>mantarKoyu</c>). Ölçüler <c>layout3d.freedBoard.frame</c>: dış kutu
    /// dünyada, bantlar sol/sağ/üst/alt ayrı (sol bant sol duvar yüzünden dolayı dar). Köken dış kutunun ortası, duvar düzleminde (z 0);
    /// ön −z. Eski SM_Board tek atlas malzemesi taşıdığı için çerçeve ile zemin ayrı boyanamıyordu.</item>
    /// <item><c>e2_kurtarilan_pano_cerezi.png</c> (2c, K26): pano lambasının çerezi, panonun ışıktan görünen dörtgeni (<c>marginM</c> payı,
    /// <c>softM</c> yumuşak kenar). Işık uzayında u sağ (+x), v yukarı (+y); koni <see cref="FreedLampSpotAngle"/>.</item>
    /// <item><c>e2_ozgur_kart</c> (2c): özgür bölgenin büyük kartı, CorkCard gövdesinin raptiyesiz kopyası (alt mesh 0 kâğıt, 1 damga);
    /// raptiye panonun SlotPin'i (kartın üst ortası; tasarımda raptiye üst kenarda, CorkCard'ınki adın üstüne düşüyordu).</item>
    /// <item><c>e2_damga_halka.png</c> (2c): tasarımın ince mavi halka damgası (beyaz, alfa halka; renk malzemede,
    /// <c>materials.room.e2.damgaHalka</c>). Halka Ø ve kalınlığı <c>layout3d.freedBoard.freeCard.ring*</c>.</item>
    /// <item><c>e2_ifsa_tepe_taban</c> ve <c>e2_ifsa_tepe_kubbe</c> (2e, K32): İFŞA kutusunun tepe lambası (KONUM lambası buraya taşındı):
    /// taban halkası (silindir) ve cam (silindir gövde + basık kapak, tek alt mesh: <c>ExposurePanel.beacon</c> malzemesini değiştirir).
    /// Ölçüler <c>layout3d.exposureBeacon</c>; köken taban halkasının alt ortası, yukarı +y.</item>
    /// <item><c>e2_lamba_prizi</c> ve <c>e2_lamba_kablosu</c> (3f, K23): masa lambasının duvar prizi (alt mesh 0 porselen: silindir +
    /// hafif bombeli ön yüz, 1 fiş) ve fişten rafa inen kablo (Catmull-Rom yolu boyunca kapaklı tüp, <see cref="Rev6MeshKit.Cable"/>).
    /// Ölçüler <c>layout3d.deskLamp.socket</c> ve <c>.cable</c>; prizin kökeni duvar yüzündeki merkez (ön −z), kablo dünya
    /// koordinatında (nesnesi birim dönüşümde).</item>
    /// <item><c>e3_ifsa_kesik_kenar</c> (Ek 4 · E3 3b, Q14): İFŞA hücresinin kapağını çevreleyen kesik kırmızı kenar
    /// (<see cref="ExposureRimKit"/>; ölçüler <c>exposure.cellCap.size</c> ve <c>exposure.cellLens.alarmRims</c>).</item>
    /// <item><c>e3_sayac_rafi_govde</c> (Ek 4 · E3 plaka; geliştiricinin 3 Aralık 13:56 talimatı "sarı eski isim etiketlerini sil"): sayaç rafı
    /// gövdesinin (<c>CounterRack.prefab</c> Body) eski pirinç ad şeritleri ve vidaları olmadan kopyası (<see cref="SaveCounterRackBody"/>).</item>
    /// <item><c>e3_crt_masasi_govde</c> (Ek 4 · E3 crtmesh; düzen adımının "masanın yükseltisini sil"i): CRT masası gövdesinin
    /// (<c>CrtTable.prefab</c> Body) sağ arkadaki telsiz yükseltisi olmadan kopyası (<see cref="SaveCrtTableBody"/>); Rev3 OBJ'si manifestteki
    /// hâlinde kalır.</item>
    /// <item><c>e3_evrak_tepsi</c> (Ek 4 · E3 7b; geliştiricinin (e) cevabı, Ek4-S42/S43): alçak (≈ 45 mm), eksene paralel EVRAK tepsisi
    /// (<see cref="SaveEvrakTray"/>): duvarlar, kâğıt bloğu, ön EVRAK etiketi ve sol öndeki lamba yuvası; DeskGame'deki PaperTray örneğinin
    /// Body MeshFilter'ı bu mesh'i gösterir.</item>
    /// <item><c>e4_kose_borusu</c> (Ek 4 · E4 3f; §15 cevap 10, K9-S6): sağ duvar ↔ arka duvar köşesindeki boydan boya boru, zemin flanşı,
    /// mil ve kırmızı el çarkı (<see cref="CornerPipeKit"/>; ölçüler <c>layout3d.cornerPipe</c>; varlıklar <c>Oda/K8/</c>).</item>
    /// <item><c>e3_k4_*</c> ve <c>e3_pano_ekleri_11a</c> (Ek 4 · E3 11a; k4.md §4.1–§4.5): K4 panosunun üst sırası (<see cref="SaveBoardK4"/>):
    /// MASAYA DÖN levhası, PLAN kapağı, başlık kâğıdı, bakalit sürüm şeridi (degrade dokusu <c>e3_k4_bakalit_degrade.png</c>), uzman ve üretim
    /// ceplerinin bant ve panelleri, SAHA bandı, BOŞTA, boş yuvalar, GÖZETİM ve PAFTA çipi, gelişim hayaleti, eşya çipi ve kişi kartının
    /// raptiyesi; eski "Pano ekleri"nin bu bölümlere ait parçaları çıkarılmış kopyası.</item>
    /// </list>
    /// İdempotent: var olan mesh'in üzerine yazar (GUID korunur), çerez değişmediyse dosyaya dokunmaz.
    /// </summary>
    public static class Rev6Ek4RoomMeshes
    {
        public const string MeshDir = Rev6Paths.Ek4AssetsDir + "/Oda/Meshes";
        public const string CookieDir = Rev6Paths.Ek4AssetsDir + "/Oda/Cookies";
        public const string TextureDir = Rev6Paths.Ek4AssetsDir + "/Oda/Textures";
        public const string BoardMesh = "e2_kurtarilan_pano";
        public const string FreeCardMesh = "e2_ozgur_kart";
        public const string BeaconBaseMesh = "e2_ifsa_tepe_taban";
        public const string BeaconDomeMesh = "e2_ifsa_tepe_kubbe";
        public const string LampSocketMesh = "e2_lamba_prizi";
        public const string LampCableMesh = "e2_lamba_kablosu";
        public const string RingTexture = TextureDir + "/e2_damga_halka.png";
        const string CorkCardPrefab = "Assets/Corrigible/Desk/Prefabs/Rev3/walls/CorkCard.prefab";
        public const int CookieSize = 512;

        [MenuItem("Corrigible/Rev6/Ek 4/Oda mesh'leri ve çerezi")]
        static void Menu() => Debug.Log("[Ek4] " + Build());

        static JObject Tokens() => JObject.Parse(File.ReadAllText(SiginakThemeSetup.TokensPath));
        static JToken At(JObject t, string path) => t.SelectToken(path) ?? throw new InvalidOperationException("token yok: " + path);
        static float F(JToken a, int i) => (float)a[i];
        static Vector3 V3(JObject t, string path) { var a = At(t, path); return new Vector3(F(a, 0), F(a, 1), F(a, 2)); }

        public static string BoardMeshPath => MeshDir + "/" + BoardMesh + ".asset";
        public static string CookiePath(JObject t = null) => CookieDir + "/" + (string)At(t ?? Tokens(), "lights.freedBoardLamp.cookie") + ".png";

        public static string Build()
        {
            Directory.CreateDirectory(MeshDir);
            Directory.CreateDirectory(CookieDir);
            Directory.CreateDirectory(TextureDir);
            AssetDatabase.Refresh();
            var t = Tokens();
            var log = new List<string> { SaveMesh(BoardKit(t), BoardMesh) };
            log.Add(SaveFreeCard());
            log.Add(BuildCookie(t));
            log.Add(BuildRing(t));
            log.Add(BuildBeacon(t));
            log.Add(BuildLampSocketAndCable(t));
            log.Add(BuildExposureRim(t));
            log.Add(SaveCounterRackBody(t));
            log.Add(SaveCrtTableBody(t));
            log.Add(SaveEvrakTray(t));
            log.Add(SaveDocDrawerParts(t));
            log.Add(SaveAdmissionSign(t));
            log.Add(SaveBoardK4(t));
            log.Add(BuildCornerPipe(t));
            return string.Join("\n", log);
        }

        // ------------------------------------------------------------------ pano gövdesi

        /// <summary>Panonun dış kutusu (dünya): x0, x1, y0, y1 ve ön yüzün z'si.</summary>
        public static (float x0, float x1, float y0, float y1, float front) BoardOuter(JObject t = null)
        {
            t ??= Tokens();
            var ox = At(t, "layout3d.freedBoard.frame.outerX"); var oy = At(t, "layout3d.freedBoard.frame.outerY");
            float wall = (float)At(t, "layout3d.freedBoard.frame.wallZ"), depth = (float)At(t, "layout3d.freedBoard.frame.depthM");
            return (F(ox, 0), F(ox, 1), F(oy, 0), F(oy, 1), wall - depth);
        }

        static Rev6MeshKit BoardKit(JObject t)
        {
            var (x0, x1, y0, y1, _) = BoardOuter(t);
            var band = At(t, "layout3d.freedBoard.frame.bandM"); var bevel = At(t, "layout3d.freedBoard.frame.bevelM");
            float d = (float)At(t, "layout3d.freedBoard.frame.depthM"), recess = (float)At(t, "layout3d.freedBoard.frame.fieldRecessM");
            float hw = (x1 - x0) / 2, hh = (y1 - y0) / 2;
            // Sol, sağ, üst, alt: dış kenar → ön yüzün iç kenarı (bant − pah) → zeminin kenarı (bant)
            var o = new Rect(-hw, -hh, 2 * hw, 2 * hh);
            var f = Shrink(o, F(band, 0) - F(bevel, 0), F(band, 1) - F(bevel, 1), F(band, 2) - F(bevel, 2), F(band, 3) - F(bevel, 3));
            var c = Shrink(o, F(band, 0), F(band, 1), F(band, 2), F(band, 3));
            float zf = -d, zc = -d + recess;
            var kit = new Rev6MeshKit();
            const string frame = "ceviz", field = "mantarKoyu";
            // Köşeler: dış (o), ön yüz iç (f), zemin (c); BL, BR, TR, TL
            Vector3 P(Rect r, int i, float z) => new Vector3(i == 0 || i == 3 ? r.xMin : r.xMax, i < 2 ? r.yMin : r.yMax, z);
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                // ön yüz (yamuk), iç pah, dış yan
                Quad(kit, frame, P(o, i, zf), P(o, j, zf), P(f, j, zf), P(f, i, zf), Vector3.back);
                var mid = (P(f, i, zf) + P(f, j, zf) + P(c, i, zc) + P(c, j, zc)) / 4;
                var inward = new Vector3(-mid.x, -mid.y, 0).normalized;
                var bevelNormal = Vector3.Cross(P(f, j, zf) - P(f, i, zf), P(c, i, zc) - P(f, i, zf)).normalized;
                if (Vector3.Dot(bevelNormal, Vector3.back + inward) < 0) bevelNormal = -bevelNormal;
                Quad(kit, frame, P(f, i, zf), P(f, j, zf), P(c, j, zc), P(c, i, zc), bevelNormal);
                var outward = Vector3.Cross(P(o, j, zf) - P(o, i, zf), Vector3.forward).normalized;
                if (Vector3.Dot(outward, (P(o, i, zf) + P(o, j, zf)) / 2) < 0) outward = -outward;
                Quad(kit, frame, P(o, i, zf), P(o, j, zf), P(o, j, 0), P(o, i, 0), outward);
            }
            Quad(kit, field, P(c, 0, zc), P(c, 1, zc), P(c, 2, zc), P(c, 3, zc), Vector3.back);
            return kit;
        }

        static Rect Shrink(Rect r, float left, float right, float top, float bottom) =>
            Rect.MinMaxRect(r.xMin + left, r.yMin + bottom, r.xMax - right, r.yMax - top);

        /// <summary>Düz dörtgen; ön yüzü <paramref name="normal"/>'a bakacak sırayla (Unity: Cross(b − a, c − a) ön yüz normali).</summary>
        static void Quad(Rev6MeshKit kit, string mat, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0) (b, d) = (d, b);
            Vector2 U(Vector3 p) => Mathf.Abs(normal.z) > 0.5f ? new Vector2(p.x, p.y) : Mathf.Abs(normal.x) > Mathf.Abs(normal.y) ? new Vector2(p.z, p.y) : new Vector2(p.x, p.z);
            kit.Quad(mat, Matrix4x4.identity, a, b, c, d, normal.normalized, U(a), U(b), U(c), U(d));
        }

        /// <summary>Mesh'in alt mesh sırasıyla malzeme anahtarları (<c>materials.room.e2.*</c>).</summary>
        public static string[] BoardSlotKeys() => BoardKit(Tokens()).Materials.ToArray();

        public static Mesh LoadBoardMesh() => AssetDatabase.LoadAssetAtPath<Mesh>(BoardMeshPath);

        static string SaveMesh(Rev6MeshKit kit, string name)
        {
            var mesh = kit.Build(name);
            string path = MeshDir + "/" + name + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old != null)
            {
                EditorUtility.CopySerialized(mesh, old);
                old.name = name;
                EditorUtility.SetDirty(old);
                AssetDatabase.SaveAssetIfDirty(old);
                UnityEngine.Object.DestroyImmediate(mesh);
                mesh = old;
            }
            else AssetDatabase.CreateAsset(mesh, path);
            return name + ": " + kit.TriangleCount + "△ · alt mesh " + string.Join(", ", kit.Materials) + " · sınır " + mesh.bounds.size.ToString("F4");
        }

        // ------------------------------------------------------------------ İFŞA tepe lambası

        /// <summary>Taban halkası: Ø base[0] × base[1] silindir, alt yüzü y 0'da.</summary>
        static Rev6MeshKit BeaconBaseKit(JObject t)
        {
            var b = At(t, "layout3d.exposureBeacon.base");
            int seg = (int)At(t, "layout3d.exposureBeacon.segments");
            var kit = new Rev6MeshKit();
            kit.Cylinder("taban", new Vector3(0, F(b, 1) / 2, 0), F(b, 0) / 2, F(b, 1), seg, Quaternion.identity);
            return kit;
        }

        /// <summary>Cam: Ø body[0] × body[1] silindir (taban halkasının üstünde) ve üstünde dome[0] yarıçaplı, dome[1] yüksekliğinde basık kapak.</summary>
        static Rev6MeshKit BeaconDomeKit(JObject t)
        {
            var b = At(t, "layout3d.exposureBeacon.base"); var body = At(t, "layout3d.exposureBeacon.body"); var dome = At(t, "layout3d.exposureBeacon.dome");
            int seg = (int)At(t, "layout3d.exposureBeacon.segments");
            float y0 = F(b, 1), h = F(body, 1), r = F(dome, 0);
            var kit = new Rev6MeshKit();
            kit.Cylinder("kubbe", new Vector3(0, y0 + h / 2, 0), F(body, 0) / 2, h, seg, Quaternion.identity, caps: false);
            kit.Dome("kubbe", new Vector3(0, y0 + h, 0), r, Quaternion.identity, seg, 8, F(dome, 1) / Mathf.Max(1e-4f, r));
            return kit;
        }

        /// <summary>Yalnız tepe lambasının iki mesh'i (öbür mesh ve dokulara dokunmaz).</summary>
        public static string BuildBeacon(JObject t = null)
        {
            Directory.CreateDirectory(MeshDir);
            t ??= Tokens();
            return SaveMesh(BeaconBaseKit(t), BeaconBaseMesh) + "\n" + SaveMesh(BeaconDomeKit(t), BeaconDomeMesh);
        }

        public static Mesh LoadBeaconBase() => AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/" + BeaconBaseMesh + ".asset");
        public static Mesh LoadBeaconDome() => AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/" + BeaconDomeMesh + ".asset");

        // ------------------------------------------------------------------ İFŞA'nın kesik kenarı (Ek 4 · E3 3b, Q14)

        /// <summary>
        /// Kapağın kenarını çevreleyen kesik çerçeve: iç kenarı kapağın dış çizgisi (<c>exposure.cellCap.size</c> genişlik × yükseklik),
        /// genişliği <c>exposure.cellLens.alarmRims.widthMm</c>, çizgi/boşluk <c>dashMm</c>. Üst ve alt bant dış köşeden dış köşeye, iki ucu
        /// çizgiyle biter (köşe kareleri onlarda); yan bantlar aralarında, iki ucu boşlukla başlar. Çizgi sayısı tokenın adımına en yakın
        /// tamsayı, boşluk ona göre eşitlenir. Köken kapağın ön yüzünün ortası, düzlem z 0, ön yüz −z (kameraya). Tek alt mesh
        /// <c>ifsaHalka</c> (<c>materials.room.e3</c>).
        /// </summary>
        public static Rev6MeshKit ExposureRimKit(JObject t = null)
        {
            t ??= Tokens();
            var cap = At(t, "exposure.cellCap.size");
            const string R = "exposure.cellLens.alarmRims.";
            float w = (float)At(t, R + "widthMm") / 1000f;
            var dash = At(t, R + "dashMm");
            float d = F(dash, 0) / 1000f, g = F(dash, 1) / 1000f;
            float hw = F(cap, 0) / 2, hh = F(cap, 1) / 2;
            var kit = new Rev6MeshKit();
            const string mat = "ifsaHalka";
            // Üst ve alt: x −hw − w … hw + w, uçlar çizgi
            float outer = 2 * (hw + w);
            int n = Mathf.Max(2, Mathf.RoundToInt((outer + g) / (d + g)));
            float gap = (outer - n * d) / (n - 1);
            for (int i = 0; i < n; i++)
            {
                float x0 = -hw - w + i * (d + gap), x1 = x0 + d;
                Quad(kit, mat, new Vector3(x0, hh, 0), new Vector3(x1, hh, 0), new Vector3(x1, hh + w, 0), new Vector3(x0, hh + w, 0), Vector3.back);
                Quad(kit, mat, new Vector3(x0, -hh - w, 0), new Vector3(x1, -hh - w, 0), new Vector3(x1, -hh, 0), new Vector3(x0, -hh, 0), Vector3.back);
            }
            // Yanlar: y −hh … hh, uçlar boşluk (köşe kareleri üst/alt bantta)
            float side = 2 * hh;
            int m = Mathf.Max(1, Mathf.RoundToInt((side - g) / (d + g)));
            float sgap = (side - m * d) / (m + 1);
            for (int i = 0; i < m; i++)
            {
                float y0 = -hh + sgap + i * (d + sgap), y1 = y0 + d;
                Quad(kit, mat, new Vector3(-hw - w, y0, 0), new Vector3(-hw, y0, 0), new Vector3(-hw, y1, 0), new Vector3(-hw - w, y1, 0), Vector3.back);
                Quad(kit, mat, new Vector3(hw, y0, 0), new Vector3(hw + w, y0, 0), new Vector3(hw + w, y1, 0), new Vector3(hw, y1, 0), Vector3.back);
            }
            return kit;
        }

        public const string ExposureRimMesh = "e3_ifsa_kesik_kenar";

        /// <summary>Yalnız İFŞA'nın kesik kenar mesh'i (öbür mesh ve dokulara dokunmaz).</summary>
        public static string BuildExposureRim(JObject t = null)
        {
            Directory.CreateDirectory(MeshDir);
            return SaveMesh(ExposureRimKit(t), ExposureRimMesh);
        }

        public static Mesh LoadExposureRim() => AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/" + ExposureRimMesh + ".asset");

        // ------------------------------------------------------------------ masa lambasının prizi ve kablosu (3f, K23)

        /// <summary>
        /// Priz: duvar yüzündeki merkezden odaya (−z) doğru Ø diaM × depthM porselen silindir, önünde bulgeM yüksekliğinde basık kubbe
        /// (alt mesh <c>priz</c>); fiş kubbeye embedM gömülü Ø plug.diaM × plug.lenM silindir (alt mesh <c>fis</c>).
        /// </summary>
        static Rev6MeshKit LampSocketKit(JObject t)
        {
            const string P = "layout3d.deskLamp.socket.";
            float r = (float)At(t, P + "diaM") / 2, depth = (float)At(t, P + "depthM"), bulge = (float)At(t, P + "bulgeM");
            float pr = (float)At(t, P + "plug.diaM") / 2, plen = (float)At(t, P + "plug.lenM"), embed = (float)At(t, P + "plug.embedM");
            var outward = Quaternion.Euler(-90, 0, 0); // yerel +y → −z (duvardan odaya)
            var kit = new Rev6MeshKit();
            kit.Cylinder("priz", new Vector3(0, 0, -depth / 2), r, depth, 32, outward, caps: false);
            kit.Dome("priz", new Vector3(0, 0, -depth), r, outward, 32, 6, bulge / Mathf.Max(1e-4f, r));
            float z0 = depth + bulge - embed;
            kit.Cylinder("fis", new Vector3(0, 0, -(z0 + plen / 2)), pr, plen, 24, outward, caps: true, radiusTop: pr * 0.92f);
            return kit;
        }

        /// <summary>Kablo: <c>layout3d.deskLamp.cable.points</c> (dünya) boyunca Catmull-Rom tüpü.</summary>
        static Rev6MeshKit LampCableKit(JObject t)
        {
            const string P = "layout3d.deskLamp.cable.";
            var pts = ((JArray)At(t, P + "points")).Select(a => new Vector3((float)a[0], (float)a[1], (float)a[2])).ToList();
            var kit = new Rev6MeshKit();
            kit.Cable("kablo", pts, (float)At(t, P + "radiusM"), (int)At(t, P + "samples"), (int)At(t, P + "sides"));
            return kit;
        }

        /// <summary>Yalnız masa lambasının prizi ve kablosu (öbür mesh ve dokulara dokunmaz).</summary>
        public static string BuildLampSocketAndCable(JObject t = null)
        {
            Directory.CreateDirectory(MeshDir);
            t ??= Tokens();
            return SaveMesh(LampSocketKit(t), LampSocketMesh) + "\n" + SaveMesh(LampCableKit(t), LampCableMesh);
        }

        public static Mesh LoadLampSocket() => AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/" + LampSocketMesh + ".asset");
        public static Mesh LoadLampCable() => AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/" + LampCableMesh + ".asset");

        // ------------------------------------------------------------------ köşe borusu ve el çarkı (Ek 4 · E4 3f)

        public const string CornerPipeDir = Rev6Paths.Ek4AssetsDir + "/Oda/K8";
        public const string CornerPipeMesh = "e4_kose_borusu";
        public const string CornerPipeRedMaterialPath = CornerPipeDir + "/e4k8_cark_kirmizi.mat";
        /// <summary>Borunun, flanşın ve milin malzemesi: K9 duvar borusunun oda kopyası (salt okunur).</summary>
        public const string CornerPipeMaterialPath = Rev6Paths.Ek4AssetsDir + "/Oda/K9/Materials/e4k9_MAT29_boru.mat";

        /// <summary>
        /// Köşe borusu (<c>layout3d.cornerPipe</c>; §15 cevap 10, K9-S6): köken borunun ekseninde, zeminde (nesnesi Shell'in altında
        /// <c>(axis[0]; 0; axis[1])</c>'de, birim dönüşüm). Alt mesh 0 <c>boru</c>: Ø <c>diameter</c> boru <c>yRange</c> boyunca (kapaksız; üstü
        /// kanalın içine girer), zeminde basık flanş (<c>flange</c>) ve borunun yüzünün 5 mm gerisinden çark merkezine mil (Ø <c>stemDiameter</c>);
        /// alt mesh 1 <c>cark</c>: kırmızı el çarkı, düzlemi milin doğrultusuna dik: göbek ve tasarımın K8'indeki gibi beş delikli loblu çark
        /// (adım 3 düzeltmesi; eskiden jant + 4 düz kol): her delik bir halka tüpü (merkezi çark merkezinden <c>lobeRadiusM</c>, halka yarıçapı
        /// <c>holeRingRadiusM</c>, tüp Ø <c>rimM</c>); halkalar birbirine ve göbeğe değer, dış kenarı Ø <c>diameter</c>, ilk lob tepede. Milin doğrultusu eksenden
        /// <c>wheel.pos</c>'a (yatay); <c>wheel.stemYaw</c> o doğrultunun −z'den −x'e açısı (45: iki duvara eşit açıyla odaya).
        /// </summary>
        public static Rev6MeshKit CornerPipeKit(JObject t)
        {
            const string P = "layout3d.cornerPipe.", W = P + "wheel.";
            var axis = At(t, P + "axis"); var yr = At(t, P + "yRange"); var fl = At(t, P + "flange");
            float r = (float)At(t, P + "diameter") / 2, y0 = F(yr, 0), y1 = F(yr, 1);
            int seg = (int)At(t, P + "segments");
            float fr = (float)fl["diameter"] / 2, fh = (float)fl["heightM"];
            var c = V3(t, W + "pos") - new Vector3(F(axis, 0), 0, F(axis, 1));
            float wr = (float)At(t, W + "diameter") / 2, rim = (float)At(t, W + "rimM") / 2, hub = (float)At(t, W + "hubDiameter") / 2;
            float hubLen = (float)At(t, W + "hubM"), stem = (float)At(t, W + "stemDiameter") / 2;
            float lobeR = (float)At(t, W + "lobeRadiusM"), holeR = (float)At(t, W + "holeRingRadiusM");
            int lobes = (int)At(t, W + "lobes");
            if (Mathf.Abs(lobeR + holeR + rim - wr) > 0.0005f) throw new InvalidOperationException("çarkın dış kenarı diameter değil: Ø " + ((lobeR + holeR + rim) * 2000).ToString("0.0") + " mm");
            var flat = new Vector3(c.x, 0, c.z);
            float reach = flat.magnitude;
            var dir = flat / reach;
            float yaw = Vector3.SignedAngle(Vector3.back, dir, Vector3.down);
            if (Mathf.Abs(Mathf.Abs(yaw) - (float)At(t, W + "stemYaw")) > 0.5f) throw new InvalidOperationException("çarkın yönü stemYaw değil: " + yaw.ToString("0.0"));
            if (Mathf.Abs(reach - r - (float)At(t, W + "stemM")) > 0.001f) throw new InvalidOperationException("mil boyu stemM değil: " + ((reach - r) * 1000).ToString("0.0") + " mm");
            var along = Quaternion.FromToRotation(Vector3.up, dir);
            var kit = new Rev6MeshKit();
            kit.Cylinder("boru", new Vector3(0, (y0 + y1) / 2, 0), r, y1 - y0, seg, Quaternion.identity, caps: false);
            kit.Cylinder("boru", new Vector3(0, y0 + fh / 2, 0), fr, fh, seg, Quaternion.identity, caps: true);
            float s0 = r - 0.005f, s1 = reach - hubLen / 2;
            kit.Cylinder("boru", new Vector3(0, c.y, 0) + dir * ((s0 + s1) / 2), stem, s1 - s0, 16, along, caps: true);
            kit.Cylinder("cark", c, hub, hubLen, 24, along, caps: true);
            var u = Vector3.up; var v = Vector3.Cross(dir, u).normalized;
            for (int k = 0; k < lobes; k++)
            {
                float a = k / (float)lobes * Mathf.PI * 2;
                var lc = c + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * lobeR;
                var path = new List<Vector3>();
                for (int i = 0; i <= 32; i++)
                {
                    float b = i / 32f * Mathf.PI * 2;
                    path.Add(lc + (u * Mathf.Cos(b) + v * Mathf.Sin(b)) * holeR);
                }
                kit.Tube("cark", path, rim, 10);
            }
            return kit;
        }

        /// <summary>Köşe borusunun mesh'i (<see cref="CornerPipeDir"/>) ve çarkın kırmızı boyası (URP Lit, <c>wheel.color</c>,
        /// <c>wheel.smoothness</c>; varsa üstüne yazılır, GUID korunur).</summary>
        public static string BuildCornerPipe(JObject t = null)
        {
            t ??= Tokens();
            Directory.CreateDirectory(CornerPipeDir);
            var kit = CornerPipeKit(t);
            var mesh = kit.Build(CornerPipeMesh);
            string path = CornerPipeDir + "/" + CornerPipeMesh + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) AssetDatabase.CreateAsset(mesh, path);
            else
            {
                EditorUtility.CopySerialized(mesh, old);
                old.name = CornerPipeMesh;
                if (old.isReadable) old.vertices = old.vertices;
                EditorUtility.SetDirty(old);
                AssetDatabase.SaveAssetIfDirty(old);
                UnityEngine.Object.DestroyImmediate(mesh);
                mesh = old;
            }
            const string W = "layout3d.cornerPipe.wheel.";
            ColorUtility.TryParseHtmlString((string)At(t, W + "color"), out var red);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(CornerPipeRedMaterialPath);
            bool made = mat == null;
            if (made) mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = Path.GetFileNameWithoutExtension(CornerPipeRedMaterialPath) };
            mat.SetColor("_BaseColor", red);
            mat.SetColor("_Color", red);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", (float)At(t, W + "smoothness"));
            if (made) AssetDatabase.CreateAsset(mat, CornerPipeRedMaterialPath);
            else { EditorUtility.SetDirty(mat); AssetDatabase.SaveAssetIfDirty(mat); }
            return CornerPipeMesh + ": " + kit.TriangleCount + "△ · alt mesh " + string.Join(", ", kit.Materials) + " · sınır " + mesh.bounds.min.ToString("F4") + "…" +
                   mesh.bounds.max.ToString("F4") + " · " + Path.GetFileName(CornerPipeRedMaterialPath) + (made ? " (kuruldu)" : " (güncellendi)");
        }

        public static Mesh LoadCornerPipe() => AssetDatabase.LoadAssetAtPath<Mesh>(CornerPipeDir + "/" + CornerPipeMesh + ".asset");

        // ------------------------------------------------------------------ özgür kart ve damga halkası

        /// <summary>CorkCard gövdesinin (alt mesh 0 kâğıt, 1 raptiye, 2 damga) raptiyesiz kopyası: 0 kâğıt, 1 damga.</summary>
        static string SaveFreeCard()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CorkCardPrefab) ?? throw new InvalidOperationException("prefab yok: " + CorkCardPrefab);
            var src = prefab.transform.Find("Body").GetComponent<MeshFilter>().sharedMesh;
            if (src.subMeshCount != 3) throw new InvalidOperationException("CorkCard gövdesi 3 alt mesh değil: " + src.subMeshCount);
            var mesh = UnityEngine.Object.Instantiate(src);
            mesh.name = FreeCardMesh;
            var paper = src.GetTriangles(0); var stamp = src.GetTriangles(2);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(paper, 0);
            mesh.SetTriangles(stamp, 1);
            mesh.RecalculateBounds();
            string path = MeshDir + "/" + FreeCardMesh + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old != null)
            {
                EditorUtility.CopySerialized(mesh, old);
                old.name = FreeCardMesh;
                EditorUtility.SetDirty(old);
                AssetDatabase.SaveAssetIfDirty(old);
                UnityEngine.Object.DestroyImmediate(mesh);
                mesh = old;
            }
            else AssetDatabase.CreateAsset(mesh, path);
            return FreeCardMesh + ": " + (paper.Length + stamp.Length) / 3 + "△ (raptiye " + src.GetTriangles(1).Length / 3 + "△ çıkarıldı) · sınır " + mesh.bounds.size.ToString("F4");
        }

        public static Mesh LoadFreeCardMesh() => AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/" + FreeCardMesh + ".asset");

        // ------------------------------------------------------------------ sayaç rafının gövdesi (E3 plaka)

        public const string CounterRackBodyMesh = "e3_sayac_rafi_govde";
        const string CounterRackPrefab = "Assets/Corrigible/Desk/Prefabs/Rev3/desk/CounterRack.prefab";

        /// <summary>
        /// Ek 4 · E3 plaka (geliştiricinin 3 Aralık 13:56 talimatı: "sarı eski isim etiketlerini sil, bu yenileri simetrik ve aynı boyda
        /// etiketler olarak rafa tam yapıştır"): sayaç rafı gövdesinin (<c>CounterRack.prefab</c> Body, <c>CounterRack.obj</c>) kopyası;
        /// <c>layout3d.counterBank.bodyMesh.emptySlots</c>'taki prefab malzeme adlarının alt mesh'leri boş (plate: modüllerin altı eski pirinç
        /// ad şeridi, brassWorn: şeritlerin on iki vidası). Alt mesh sayısı ve sırası aynı kalır (malzeme yuvaları ve yuva numarasıyla okuyan
        /// testler değişmez); hiçbir üçgenin kullanmadığı köşeler atılır (ayak izi ve derinlik ölçümleri şerit köşelerini görmesin). Rev3
        /// modeli ve prefab varlığı değişmez; DeskGame'deki örneğin MeshFilter'ı bu mesh'i gösterir (geçersiz kılma). Sayaç plakaları
        /// (CounterPlate) şeritlerin yerinde, rafın eğik yüzüne yaslıdır.
        /// </summary>
        public static string SaveCounterRackBody(JObject t = null)
        {
            var mesh = SaveMeshAsset(BuildCounterRackBody(t, out string log), CounterRackBodyMesh);
            return log + " · sınır " + mesh.bounds.size.ToString("F4");
        }

        /// <summary><see cref="SaveCounterRackBody"/>'nin mesh'i, kaydedilmeden (karşılaştırma için; çağıran yok eder).</summary>
        public static Mesh BuildCounterRackBody(JObject t, out string log)
        {
            t ??= Tokens();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CounterRackPrefab) ?? throw new InvalidOperationException("prefab yok: " + CounterRackPrefab);
            var body = prefab.transform.Find("Body");
            var src = body.GetComponent<MeshFilter>().sharedMesh;
            var mats = body.GetComponent<MeshRenderer>().sharedMaterials;
            var emptyNames = At(t, "layout3d.counterBank.bodyMesh.emptySlots").Select(x => (string)x).ToArray();
            var drop = new HashSet<int>();
            for (int s = 0; s < mats.Length && s < src.subMeshCount; s++)
                if (mats[s] != null && emptyNames.Contains(mats[s].name)) drop.Add(s);
            if (drop.Count != emptyNames.Length)
                throw new InvalidOperationException("CounterRack Body yuvaları bulunamadı: " + string.Join(", ", emptyNames) + " (bulunan " + drop.Count + ")");

            var tris = new List<int[]>();
            int removed = 0;
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tri = src.GetTriangles(s);
                if (drop.Contains(s)) { removed += tri.Length / 3; tris.Add(new int[0]); continue; }
                tris.Add(tri);
            }
            // E3 plaka'nın varlığı uv0 × 4 ile kaydedildi (Rev3 gövdesi × 2) ve K1 kareleri o düzenle; yeniden üretim aynı düzeni verir.
            // × 2'ye dönmek K1'i birkaç pikselde değiştirebilir (SubsetMesh'in notu): ancak K1 yeniden ölçülerek (açık iş, E3 crtmesh günlüğü).
            var mesh = SubsetMesh(src, tris, CounterRackBodyMesh, uvDimension: 4);
            log = CounterRackBodyMesh + ": " + (src.triangles.Length / 3 - removed) + "△ (" + string.Join(", ", drop.OrderBy(s => s).Select(s => mats[s].name + " " + src.GetTriangles(s).Length / 3 + "△")) +
                  " çıkarıldı) · köşe " + src.vertexCount + " → " + mesh.vertexCount + " · alt mesh " + mesh.subMeshCount;
            return mesh;
        }

        public static Mesh LoadCounterRackBody() => AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/" + CounterRackBodyMesh + ".asset");

        // ------------------------------------------------------------------ CRT masasının gövdesi (E3 crtmesh)

        public const string CrtTableBodyMesh = "e3_crt_masasi_govde";
        public const string CrtTablePrefab = "Assets/Corrigible/Desk/Prefabs/Rev3/crt/CrtTable.prefab";
        public static string CrtTableBodyMeshPath => MeshDir + "/" + CrtTableBodyMesh + ".asset";

        /// <summary>
        /// Ek 4 · E3 crtmesh (düzen adımının "masanın yükseltisini sil"i, geliştiricinin 3 Aralık talimatı): CRT masası gövdesinin
        /// (<c>CrtTable.prefab</c> Body, <c>CrtTable.obj</c>) telsiz yükseltisi olmadan kopyası. <c>layout3d.crt.bodyMesh.slot</c> yuvasının
        /// (paintOlive) üç köşesi de <see cref="CrtTableShelfBox"/> içinde olan üçgenleri çıkar (crt.js "raised radio shelf at the rear right":
        /// üst, iki yan, arka kutu ve ön dudak); öbür yuvalar kutuya girse de aynen kalır (linolyum, kablo deliği). Alt mesh sayısı, sırası ve
        /// malzemeler aynı; hiçbir üçgenin kullanmadığı köşeler atılır. Rev3 modeli (OBJ, manifest 1482 üçgen) ve prefab varlığı değişmez:
        /// <c>Rev3ModelTests.TrisAndBoundsMatchManifest</c> OBJ'yi manifestle sınar (düzen adımı yükseltiyi OBJ'den silmişti). DeskGame'deki
        /// örneğin Body MeshFilter'ı bu mesh'i gösterir (geçersiz kılma).
        /// </summary>
        public static string SaveCrtTableBody(JObject t = null)
        {
            var mesh = SaveMeshAsset(BuildCrtTableBody(t, out string log), CrtTableBodyMesh);
            return log + " · sınır " + mesh.bounds.size.ToString("F4");
        }

        /// <summary><see cref="SaveCrtTableBody"/>'nin mesh'i, kaydedilmeden (sınama ve karşılaştırma için; çağıran yok eder).</summary>
        public static Mesh BuildCrtTableBody(JObject t, out string log)
        {
            t ??= Tokens();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CrtTablePrefab) ?? throw new InvalidOperationException("prefab yok: " + CrtTablePrefab);
            var body = prefab.transform.Find("Body");
            var src = body.GetComponent<MeshFilter>().sharedMesh;
            var mats = body.GetComponent<MeshRenderer>().sharedMaterials;
            string slotName = (string)At(t, "layout3d.crt.bodyMesh.slot");
            int slot = Array.FindIndex(mats, m => m != null && m.name == slotName);
            if (slot < 0 || slot >= src.subMeshCount) throw new InvalidOperationException("CrtTable Body'de yuva yok: " + slotName);
            var box = CrtTableShelfBox(t);
            var v = src.vertices;
            var tris = new List<int[]>();
            int removed = 0;
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tri = src.GetTriangles(s);
                if (s != slot) { tris.Add(tri); continue; }
                var kept = new List<int>(tri.Length);
                for (int i = 0; i < tri.Length; i += 3)
                {
                    if (box.Contains(v[tri[i]]) && box.Contains(v[tri[i + 1]]) && box.Contains(v[tri[i + 2]])) { removed++; continue; }
                    kept.Add(tri[i]); kept.Add(tri[i + 1]); kept.Add(tri[i + 2]);
                }
                tris.Add(kept.ToArray());
            }
            if (removed == 0)
                throw new InvalidOperationException("CrtTable Body'de yükselti üçgeni yok: Rev3 mesh'i yükseltisiz mi (CrtTable.obj HEAD'deki hâlinde olmalı)?");
            var mesh = SubsetMesh(src, tris, CrtTableBodyMesh);
            log = CrtTableBodyMesh + ": " + (src.triangles.Length / 3 - removed) + "△ (" + slotName + " " + removed + "△ yükselti çıkarıldı) · köşe " +
                  src.vertexCount + " → " + mesh.vertexCount + " · alt mesh " + mesh.subMeshCount;
            return mesh;
        }

        /// <summary>
        /// Telsiz yükseltisinin kutusu, CRT masasının model (Body) yerelinde (Unity x = three.js x): crt.js'in rx ± rw/2, top … top + rh,
        /// rz ± rd/2'si (<c>layout3d.crt.bodyMesh.shelf</c>), her yönde <c>epsM</c> paylı. Beş kutunun (üst, iki yan, arka, ön dudak) birleşimini sarar.
        /// </summary>
        public static Bounds CrtTableShelfBox(JObject t = null)
        {
            t ??= Tokens();
            const string P = "layout3d.crt.bodyMesh.";
            float x = (float)At(t, P + "shelf.x"), w = (float)At(t, P + "shelf.w"), z = (float)At(t, P + "shelf.z"), d = (float)At(t, P + "shelf.d");
            float h = (float)At(t, P + "shelf.h"), top = (float)At(t, P + "shelf.top"), eps = (float)At(t, P + "epsM");
            return new Bounds(new Vector3(x, top + h / 2, z), new Vector3(w + 2 * eps, h + 2 * eps, d + 2 * eps));
        }

        public static Mesh LoadCrtTableBody() => AssetDatabase.LoadAssetAtPath<Mesh>(CrtTableBodyMeshPath);

        // ------------------------------------------------------------------ alçak EVRAK tepsisi (E3 7b)

        public const string EvrakTrayMesh = "e3_evrak_tepsi";
        public static string EvrakTrayMeshPath => MeshDir + "/" + EvrakTrayMesh + ".asset";

        /// <summary>
        /// Ek 4 · E3 7b (geliştiricinin (e) cevabı, Ek4-S42/S43): alçak, eksene paralel EVRAK tepsisi (<c>layout3d.paperTray.model</c>;
        /// <c>PaperTray.prefab</c> Body'sinin yerine, DeskGame örneğinde MeshFilter geçersiz kılması; Rev3 OBJ'si ve prefab değişmez).
        /// Köken tepsinin alt ortası, ön −z, x genişlik. Alt mesh sırası Rev3 gövdesininkiyle aynı (örneğin malzeme dizisi geçerli kalır):
        /// 0 <c>paintOliveDark</c> (dört duvar, taban, sol öndeki lamba yuvası), 1 <c>paper</c> (kâğıt bloğu), 2 <c>paperWhite</c> (bloğun
        /// üstündeki yaprak), 3 <c>brassDark</c> (ön etiketin çerçevesi), 4 <c>cardBlank</c> (ön EVRAK etiketinin kartı; yazısı
        /// <c>TXT_Label</c>). Ölçüler tokendan (m).
        /// </summary>
        public static string SaveEvrakTray(JObject t = null)
        {
            var kit = EvrakTrayKit(t ?? Tokens());
            var mesh = SaveMeshAsset(kit.Build(EvrakTrayMesh), EvrakTrayMesh);
            return EvrakTrayMesh + ": " + kit.TriangleCount + "△ · alt mesh " + string.Join(", ", kit.Materials) + " · sınır " + mesh.bounds.size.ToString("F4");
        }

        public static Rev6MeshKit EvrakTrayKit(JObject t)
        {
            const string P = "layout3d.paperTray.model.";
            var size = V3(t, P + "size");
            float W = size.x, H = size.y, D = size.z;
            float wall = (float)At(t, P + "wall"), floor = (float)At(t, P + "floor"), bevel = (float)At(t, P + "bevel");
            float inset = (float)At(t, P + "block.inset"), top = (float)At(t, P + "block.top"), sheet = (float)At(t, P + "block.sheet");
            var lc = At(t, P + "frontLabel.center"); var ls = At(t, P + "frontLabel.size");
            float frame = (float)At(t, P + "frontLabel.frame"), lift = (float)At(t, P + "frontLabel.lift");
            var hc = At(t, P + "lampHolder.center"); var hs = At(t, P + "lampHolder.size");
            var kit = new Rev6MeshKit();
            const string body = "paintOliveDark", paper = "paper", leaf = "paperWhite", brass = "brassDark", card = "cardBlank";
            // 0 gövde: ön, arka, sol, sağ duvar ve taban (duvarlar pahlı; iç yüzler de çizilir)
            kit.BevelBox(body, new Vector3(0, H / 2, -D / 2 + wall / 2), new Vector3(W, H, wall), bevel);
            kit.BevelBox(body, new Vector3(0, H / 2, D / 2 - wall / 2), new Vector3(W, H, wall), bevel);
            kit.BevelBox(body, new Vector3(-W / 2 + wall / 2, H / 2, 0), new Vector3(wall, H, D - 2 * wall), bevel);
            kit.BevelBox(body, new Vector3(W / 2 - wall / 2, H / 2, 0), new Vector3(wall, H, D - 2 * wall), bevel);
            kit.Box(body, new Vector3(0, floor / 2, 0), new Vector3(W - 2 * wall, floor, D - 2 * wall));
            // sol öndeki lamba yuvası (ön yüzden çıkıntı)
            kit.BevelBox(body, new Vector3(F(hc, 0), F(hc, 1), -D / 2 - F(hs, 2) / 2), new Vector3(F(hs, 0), F(hs, 1), F(hs, 2)), bevel);
            // 1–2 kâğıt bloğu ve üstündeki yaprak
            float bw = W - 2 * wall - 2 * inset, bd = D - 2 * wall - 2 * inset, bh = top - sheet - floor;
            kit.Box(paper, new Vector3(0, floor + bh / 2, 0), new Vector3(bw, bh, bd));
            kit.Box(leaf, new Vector3(0, top - sheet / 2, 0), new Vector3(bw - 0.002f, sheet, bd - 0.002f));
            // 3–4 ön etiket: pirinç çerçeve ve krem kart (ön yüzün önünde)
            float lw = F(ls, 0), lh = F(ls, 1);
            kit.Box(brass, new Vector3(F(lc, 0), F(lc, 1), -D / 2 - lift / 2), new Vector3(lw + 2 * frame, lh + 2 * frame, lift));
            kit.Box(card, new Vector3(F(lc, 0), F(lc, 1), -D / 2 - lift - 0.0003f), new Vector3(lw, lh, 0.0006f));
            return kit;
        }

        public static Mesh LoadEvrakTray() => AssetDatabase.LoadAssetAtPath<Mesh>(EvrakTrayMeshPath);

        // ------------------------------------------------------------------ belge çekmecesinin lambası ve şalteri (E3 8d)

        public const string DrawerLampBaseMesh = "e3_cekmece_lamba_tabla";
        public const string DrawerLampDomeMesh = "e3_cekmece_lamba_kubbe";
        public const string DrawerSwitchBoxMesh = "e3_cekmece_salter_kutu";
        public const string DrawerLatchMesh = "e3_cekmece_salter_mandal";
        const string DrawerModel = "admission.docDrawer.model.";

        /// <summary>
        /// Ek 4 · E3 8d (K32, cevap Q10): belge çekmecesinin buzlu kubbeli lambası (kare tabla + bilezik; kubbe ayrı mesh, Swap camı) ve şalteri
        /// (koyu ahşap kutu + göbek; küçük siyah mandal ayrı mesh, kolun dönen parçası). Ölçüler <c>admission.docDrawer.model</c>'den (m).
        /// DocDrawer6.prefab ve DocDrawer6*_SM değişmez; DeskGame örneğinde MeshFilter geçersiz kılması. Eksenler Rev6RoomModels'inkiyle
        /// aynı: odaya −z, tabla ve kutu duvar yüzünde (z 0), mandal kolun pivotunda (yerel −z boyunca).
        /// </summary>
        public static string SaveDocDrawerParts(JObject t = null)
        {
            t ??= Tokens();
            var log = new List<string>();
            foreach (var (kit, name) in new[] { (DrawerLampBaseKit(t), DrawerLampBaseMesh), (DrawerLampDomeKit(t), DrawerLampDomeMesh),
                         (DrawerSwitchBoxKit(t), DrawerSwitchBoxMesh), (DrawerLatchKit(t), DrawerLatchMesh) })
            {
                var mesh = SaveMeshAsset(kit.Build(name), name);
                log.Add(name + ": " + kit.TriangleCount + "△ · alt mesh " + string.Join(", ", kit.Materials) + " · sınır " + mesh.bounds.size.ToString("F4"));
            }
            return string.Join("\n", log);
        }

        /// <summary>Lambanın tablası ('Lamba gövdesi' yerelinde, duvar yüzünde): 0 kare tabla (pahlı), 1 kubbenin oturduğu bilezik.</summary>
        public static Rev6MeshKit DrawerLampBaseKit(JObject t)
        {
            const string P = DrawerModel + "lamp.";
            var b = V3(t, P + "base"); var c = At(t, P + "collar");
            float bevel = (float)At(t, P + "bevel"); int seg = (int)At(t, P + "segments");
            var kit = new Rev6MeshKit();
            kit.BevelBox("tabla", new Vector3(0, 0, -b.z / 2), b, bevel);
            kit.Cylinder("bilezik", new Vector3(0, 0, -b.z - F(c, 1) / 2), F(c, 0) / 2, F(c, 1), seg, Quaternion.Euler(90, 0, 0));
            return kit;
        }

        /// <summary>Buzlu kubbe ('Lamba' yerelinde; Lamba tablanın <c>glassZ</c> önünde): bilezikten çıkan silindir ve basık yuvarlak uç (tek alt mesh: Swap camı).</summary>
        public static Rev6MeshKit DrawerLampDomeKit(JObject t)
        {
            const string P = DrawerModel + "lamp.";
            var b = V3(t, P + "base"); var c = At(t, P + "collar");
            float glassZ = (float)At(t, P + "glassZ"), dia = (float)At(t, P + "bulb.dia"), len = (float)At(t, P + "bulb.length");
            float squash = (float)At(t, P + "bulb.capSquash"); int seg = (int)At(t, P + "segments");
            float z0 = -b.z - F(c, 1) - glassZ;   // bileziğin ön yüzü, Lamba yerelinde
            var kit = new Rev6MeshKit();
            kit.Cylinder("kubbe", new Vector3(0, 0, z0 - len / 2), dia / 2, len, seg, Quaternion.Euler(90, 0, 0), caps: false);
            kit.Dome("kubbe", new Vector3(0, 0, z0 - len), dia / 2, Quaternion.FromToRotation(Vector3.up, Vector3.back), seg, 8, squash);
            return kit;
        }

        /// <summary>Şalterin kutusu ('Şalter kutusu' yerelinde, duvar yüzünde): 0 koyu ahşap gövde (pahlı), 1 kolun pivotundaki dökme göbek.</summary>
        public static Rev6MeshKit DrawerSwitchBoxKit(JObject t)
        {
            const string P = DrawerModel + "lever.";
            var box = V3(t, P + "box"); var hub = At(t, P + "hub");
            float bevel = (float)At(t, P + "bevel"); int seg = (int)At(t, P + "segments");
            var pivot = Rev6RoomModels.LeverPivot;
            var kit = new Rev6MeshKit();
            kit.BevelBox("kutu", new Vector3(0, 0, -box.z / 2), box, bevel);
            kit.Cylinder("gobek", new Vector3(0, pivot.y, -box.z - F(hub, 1) / 2), F(hub, 0) / 2, F(hub, 1), seg, Quaternion.Euler(90, 0, 0));
            return kit;
        }

        /// <summary>Mandal (kol yerelinde, pivot orijinde): yerel −z boyunca kısa çubuk ve ucunda küçük topuz (tek alt mesh).</summary>
        public static Rev6MeshKit DrawerLatchKit(JObject t)
        {
            const string P = DrawerModel + "lever.latch.";
            float len = (float)At(t, P + "length"), dia = (float)At(t, P + "dia"), knob = (float)At(t, P + "knobDia");
            int seg = (int)At(t, DrawerModel + "lever.segments");
            var kit = new Rev6MeshKit();
            kit.Cylinder("mandal", new Vector3(0, 0, -len / 2), dia / 2, len, seg, Quaternion.Euler(90, 0, 0));
            kit.Dome("mandal", new Vector3(0, 0, -len), knob / 2, Quaternion.identity, seg, 6);
            kit.Dome("mandal", new Vector3(0, 0, -len), knob / 2, Quaternion.Euler(180, 0, 0), seg, 6);
            return kit;
        }

        public static Mesh LoadDrawerPart(string name) => AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/" + name + ".asset");

        // ------------------------------------------------------------------ KABUL levhası (E3 10a)

        public const string SignMesh = "e3_kabul_levha";
        public const string SignScrewMesh = "e3_kabul_levha_vida";
        public const string SignScrewEnMesh = "e3_kabul_levha_vida_en";
        const string SignModel = "admission.sign.";

        /// <summary>
        /// Ek 4 · E3 10a (kapi_kabul §3.1): kabul tezgâhının üstündeki KABUL levhası (<c>admission.sign</c>). Köken ön yüzün ortası, ön −z (oda),
        /// x en. <see cref="AdmissionSignKit"/> gövde ve krem yüz (EN'de sahnedeki LocVariant x'te <c>en.scaleX</c> ile ölçekler);
        /// <see cref="AdmissionSignScrewKit"/> dört kubbe vida (TR ve EN takımı ayrı mesh: vidalar ölçeklenmez, yalnız yeri değişir).
        /// </summary>
        public static string SaveAdmissionSign(JObject t = null)
        {
            t ??= Tokens();
            float en = (float)At(t, SignModel + "en.scaleX");
            var log = new List<string>();
            foreach (var (kit, name) in new[] { (AdmissionSignKit(t), SignMesh), (AdmissionSignScrewKit(t, 1f), SignScrewMesh), (AdmissionSignScrewKit(t, en), SignScrewEnMesh) })
            {
                var mesh = SaveMeshAsset(kit.Build(name), name);
                log.Add(name + ": " + kit.TriangleCount + "△ · alt mesh " + string.Join(", ", kit.Materials) + " · sınır " + mesh.bounds.size.ToString("F4"));
            }
            return string.Join("\n", log);
        }

        /// <summary>Levha ('Levha' yerelinde): 0 'kenar' koyu dökme gövde (pahlı, ön yüzü z 0'da, derinliği duvara doğru), 1 'krem' emaye yüz (0,3 mm önde).</summary>
        public static Rev6MeshKit AdmissionSignKit(JObject t)
        {
            var outer = At(t, SignModel + "outerMm"); var face = At(t, SignModel + "faceMm");
            float W = F(outer, 0) / 1000f, H = F(outer, 1) / 1000f, d = (float)At(t, SignModel + "depthMm") / 1000f, bevel = (float)At(t, SignModel + "bevelMm") / 1000f;
            var kit = new Rev6MeshKit();
            kit.BevelBox("kenar", new Vector3(0f, 0f, d / 2f), new Vector3(W, H, d), bevel);
            kit.Panel("krem", new Vector3(0f, 0f, -0.0003f), new Vector2(F(face, 0) / 1000f, F(face, 1) / 1000f), Vector3.back, Vector3.right);
            return kit;
        }

        /// <summary>Dört kubbe vida (tek alt mesh 'vida'): köşelerden <c>screw.insetMm</c> içeride, levhanın eni × <paramref name="scaleX"/>'e göre.</summary>
        public static Rev6MeshKit AdmissionSignScrewKit(JObject t, float scaleX)
        {
            var outer = At(t, SignModel + "outerMm");
            float W = F(outer, 0) / 1000f * scaleX, H = F(outer, 1) / 1000f;
            float inset = (float)At(t, SignModel + "screw.insetMm") / 1000f, r = (float)At(t, SignModel + "screw.diaMm") / 2000f;
            float squash = (float)At(t, SignModel + "screw.squash");
            var kit = new Rev6MeshKit();
            var outward = Quaternion.FromToRotation(Vector3.up, Vector3.back);
            foreach (int sx in new[] { -1, 1 })
                foreach (int sy in new[] { -1, 1 })
                    kit.Dome("vida", new Vector3(sx * (W / 2f - inset), sy * (H / 2f - inset), -0.0003f), r, outward, 14, 4, squash);
            return kit;
        }

        public static Mesh LoadSignPart(string name) => AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/" + name + ".asset");

        // ------------------------------------------------------------------ Rev3 gövdelerinin alt kümeleri (E3 plaka, crtmesh)

        /// <summary>
        /// Kaynak mesh'in yalnız <paramref name="tris"/>'teki üçgenleriyle (alt mesh başına kaynak köşe numaraları; boş dizi boş alt mesh)
        /// kopyası: köşeler ilk kullanım sırasıyla yeniden numaralanır (konum, normal, teğet, renk, uv0–3 aynen), hiçbir üçgenin kullanmadığı
        /// köşe atılır; alt mesh sayısı <paramref name="tris"/>'inki, sınır yeniden hesaplanır. uv kanallarının boyutu kaynağınki
        /// (<paramref name="uvDimension"/> 0) ya da verilen sabit boyut. Köşe düzeni görünüşü etkileyebilir (E3 crtmesh, ölçüldü: CRT masasında
        /// uv0 × 4 iken K1'de sayaç rafının üç pikseli 1–3 düzey değişiyordu, kaynağın × 2'siyle kare bire bir aynı; yol büyük olasılıkla
        /// statik yığın: iki gövde de BatchingStatic ve malzeme paylaşır).
        /// </summary>
        static Mesh SubsetMesh(Mesh src, List<int[]> tris, string name, int uvDimension = 0)
        {
            var map = new int[src.vertexCount];
            for (int i = 0; i < map.Length; i++) map[i] = -1;
            var order = new List<int>();
            var local = new List<int[]>();
            foreach (var tri in tris)
            {
                foreach (int k in tri) if (map[k] < 0) { map[k] = order.Count; order.Add(k); }
                local.Add(tri.Select(k => map[k]).ToArray());
            }
            var mesh = new Mesh { name = name, indexFormat = src.indexFormat };
            T[] Pick<T>(T[] a) => a != null && a.Length == src.vertexCount ? order.Select(k => a[k]).ToArray() : null;
            mesh.vertices = Pick(src.vertices);
            var normals = Pick(src.normals); if (normals != null) mesh.normals = normals;
            var tangents = Pick(src.tangents); if (tangents != null) mesh.tangents = tangents;
            var colors = Pick(src.colors32); if (colors != null) mesh.colors32 = colors;
            for (int ch = 0; ch < 4; ch++)
            {
                var attr = UnityEngine.Rendering.VertexAttribute.TexCoord0 + ch;
                if (!src.HasVertexAttribute(attr)) continue;
                var uv = new List<Vector4>();
                src.GetUVs(ch, uv);
                if (uv.Count != src.vertexCount) continue;
                var picked = order.Select(k => uv[k]).ToList();
                int dim = uvDimension > 0 ? uvDimension : src.GetVertexAttributeDimension(attr);
                if (dim == 2) mesh.SetUVs(ch, picked.Select(u => (Vector2)u).ToList());
                else if (dim == 3) mesh.SetUVs(ch, picked.Select(u => (Vector3)u).ToList());
                else mesh.SetUVs(ch, picked);
            }
            mesh.subMeshCount = local.Count;
            for (int s = 0; s < local.Count; s++) mesh.SetTriangles(local[s], s);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Mesh'i <c>MeshDir/&lt;name&gt;.asset</c> olarak kaydeder: varlık varsa üstüne yazar (GUID ve sahnedeki başvurular korunur; geçici
        /// mesh yok edilir), yoksa kurar. Kaydedilen varlığı döndürür.
        /// </summary>
        static Mesh SaveMeshAsset(Mesh mesh, string name)
        {
            Directory.CreateDirectory(MeshDir);
            string path = MeshDir + "/" + name + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, old);
            old.name = name;
            // Ek 4 · E3 11c bulgusu: CopySerialized bellekteki (yüklü) mesh'in çizim tamponlarını yenilemiyor; köşe sayısı aynı kalınca sahne ve
            // Play kareleri eski geometriyi çiziyordu (editör yeniden başlayana dek). Köşeleri yeniden atamak tamponu yükler (sınırlar aynı).
            if (old.isReadable) old.vertices = old.vertices;
            EditorUtility.SetDirty(old);
            AssetDatabase.SaveAssetIfDirty(old);
            UnityEngine.Object.DestroyImmediate(mesh);
            return old;
        }

        /// <summary>Damga halkası dokusu: beyaz, alfa ince halka (dış yarıçap ve kalınlık dokunun yarı ölçüsüne oran; kenar 1 px yumuşak).</summary>
        static string BuildRing(JObject t)
        {
            int n = (int)At(t, "layout3d.freedBoard.freeCard.ringTexPx");
            float outer = (float)At(t, "layout3d.freedBoard.freeCard.ringOuter"), width = (float)At(t, "layout3d.freedBoard.freeCard.ringWidth");
            var px = new Color32[n * n];
            float half = n / 2f, r1 = outer * half, r0 = (outer - width) * half;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float r = new Vector2(i + 0.5f - half, j + 0.5f - half).magnitude;
                    float a = Mathf.Clamp01(r1 + 0.5f - r) * Mathf.Clamp01(r - r0 + 0.5f);
                    px[j * n + i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255));
                }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            var png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            bool same = File.Exists(RingTexture) && File.ReadAllBytes(RingTexture).SequenceEqual(png);
            if (!same) { File.WriteAllBytes(RingTexture, png); AssetDatabase.ImportAsset(RingTexture); }
            if (AssetImporter.GetAtPath(RingTexture) is TextureImporter ti && (ti.wrapMode != TextureWrapMode.Clamp || ti.alphaSource != TextureImporterAlphaSource.FromInput || !ti.alphaIsTransparency))
            {
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = true;
                ti.SaveAndReimport();
            }
            return Path.GetFileName(RingTexture) + (same ? " (değişmedi)" : " (yazıldı)") + " · " + n + " px · halka " + r0.ToString("0.0") + "–" + r1.ToString("0.0") + " px";
        }

        // ------------------------------------------------------------------ pano lambasının çerezi

        /// <summary>Pano lambasının dönüşü (hedefe bakar, yukarı +y).</summary>
        public static Quaternion FreedLampRotation(JObject t = null)
        {
            t ??= Tokens();
            return Quaternion.LookRotation(V3(t, "lights.freedBoardLamp.target") - V3(t, "lights.freedBoardLamp.pos"), Vector3.up);
        }

        /// <summary>Panonun (paylı) dört köşesi ışık uzayında tanjant olarak: (x/z, y/z); BL, BR, TR, TL.</summary>
        static Vector2[] CornerTangents(JObject t)
        {
            var (x0, x1, y0, y1, front) = BoardOuter(t);
            float m = (float)At(t, "lights.freedBoardLamp.marginM");
            var pos = V3(t, "lights.freedBoardLamp.pos");
            var inv = Quaternion.Inverse(FreedLampRotation(t));
            var world = new[] { new Vector3(x0 - m, y0 - m, front), new Vector3(x1 + m, y0 - m, front), new Vector3(x1 + m, y1 + m, front), new Vector3(x0 - m, y1 + m, front) };
            return world.Select(w => { var l = inv * (w - pos); return new Vector2(l.x / l.z, l.y / l.z); }).ToArray();
        }

        /// <summary>Koninin yarı açısının tanjantı: en uzak köşe × <c>spotScale</c>.</summary>
        static float HalfTan(JObject t) => CornerTangents(t).Max(p => Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y))) * (float)At(t, "lights.freedBoardLamp.spotScale");

        /// <summary>Unity spot açısı (tam koni, derece): çerezin kare dokusu bu koniyi kaplar.</summary>
        public static float FreedLampSpotAngle(JObject t = null) => 2f * Mathf.Atan(HalfTan(t ?? Tokens())) * Mathf.Rad2Deg;

        static string BuildCookie(JObject t)
        {
            var quad = CornerTangents(t);
            float half = HalfTan(t);
            var pos = V3(t, "lights.freedBoardLamp.pos");
            float dist = Vector3.Distance(pos, V3(t, "lights.freedBoardLamp.target"));
            // Yumuşak kenar: duvardaki softM, ışık-pano uzaklığında tanjanta
            float soft = Mathf.Max(1e-4f, (float)At(t, "lights.freedBoardLamp.softM") / dist);
            int n = CookieSize;
            var bytes = new byte[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    var p = new Vector2(((i + 0.5f) / n * 2 - 1) * half, ((j + 0.5f) / n * 2 - 1) * half);
                    float inside = float.MaxValue;
                    for (int k = 0; k < 4; k++)
                    {
                        var a = quad[k]; var b = quad[(k + 1) % 4];
                        var e = (b - a).normalized;
                        // Saat yönünün tersine (BL, BR, TR, TL): içe dik (-e.y, e.x)
                        inside = Mathf.Min(inside, Vector2.Dot(p - a, new Vector2(-e.y, e.x)));
                    }
                    float v = Mathf.Clamp01((inside + soft / 2) / soft);
                    v = v * v * (3 - 2 * v);
                    bytes[j * n + i] = (byte)Mathf.RoundToInt(v * 255);
                }
            var tex = new Texture2D(n, n, TextureFormat.RGB24, false, true);
            var px = new Color32[n * n];
            for (int k = 0; k < px.Length; k++) px[k] = new Color32(bytes[k], bytes[k], bytes[k], 255);
            tex.SetPixels32(px);
            tex.Apply();
            var png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            string path = CookiePath(t);
            bool same = File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(png);
            if (!same) { File.WriteAllBytes(path, png); AssetDatabase.ImportAsset(path); }
            ConfigureCookie(path);
            return Path.GetFileName(path) + (same ? " (değişmedi)" : " (yazıldı)") + " · koni " + FreedLampSpotAngle(t).ToString("0.00") + "° · köşeler (tan) " +
                   string.Join(" ", quad.Select(q => "(" + q.x.ToString("0.000") + "; " + q.y.ToString("0.000") + ")")) + " · yumuşak " + soft.ToString("0.0000");
        }

        /// <summary>Spot çerezi içe aktarması (Rev6Ek4Assets çerezleriyle aynı): RGB, doğrusal, Clamp, mip yok, sıkıştırmasız.</summary>
        static void ConfigureCookie(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            bool dirty = ti.textureType != TextureImporterType.Default || ti.sRGBTexture || ti.mipmapEnabled ||
                         ti.wrapMode != TextureWrapMode.Clamp || ti.textureCompression != TextureImporterCompression.Uncompressed ||
                         ti.alphaSource != TextureImporterAlphaSource.None || ti.npotScale != TextureImporterNPOTScale.None;
            if (!dirty) return;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.alphaSource = TextureImporterAlphaSource.None;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }

        public static Texture2D LoadCookie() => AssetDatabase.LoadAssetAtPath<Texture2D>(CookiePath());

        /// <summary>
        /// Ek 4 · E3 11.11b: K4 pano lambasının (BoardLamp) çerezi. Dokuyu <c>Tools/ek4/k4_cerez.py cerez</c> üretir (ölçümle kalibre: düz çerezli ve
        /// sönük lamba kareleriyle hedefin mantar haritası; 256², gri RGB); burada yalnız içe aktarma ayarları (E2 çerezleriyle aynı: RGB, doğrusal,
        /// Clamp, mip yok, sıkıştırmasız) yazılır.
        /// </summary>
        public const string K4CookiePath = CookieDir + "/e3_k4_pano_cerezi.png";

        /// <summary><see cref="K4CookiePath"/>'i içe aktarır ve ayarlarını yazar; dokuyu döner (yoksa null).</summary>
        public static Texture2D ImportK4Cookie()
        {
            if (!File.Exists(K4CookiePath)) return null;
            AssetDatabase.ImportAsset(K4CookiePath, ImportAssetOptions.ForceUpdate);
            ConfigureCookie(K4CookiePath);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(K4CookiePath);
        }
            // ------------------------------------------------------------------ K4 panosunun üst sırası (Ek 4 · E3 11a)

        public const string K4BackMesh = "e3_k4_masaya_don", K4FlapMesh = "e3_k4_kapak", K4TopMesh = "e3_k4_pano_ust", K4WatchMesh = "e3_k4_gozetim",
            K4GhostMesh = "e3_k4_hayalet", K4ChipMesh = "e3_k4_cip", K4PinMesh = "e3_k4_raptiye", K4InsertsMesh = "e3_pano_ekleri_11a";
        /// <summary>Ek 4 · E3 11b'nin mesh'leri (k4.md §4.6–§4.9): dosya kâğıdı ve bölüm çizgisi, iş emri formu, depo bantları ve pervaz, gelişim
        /// bandı ve panelleri; kart yüzleri (formdaki tarif şeridi, fiş, hammadde ve kit kartı).</summary>
        public const string K4FolderMesh = "e3_k4_dosya", K4FolderClipMesh = "e3_k4_dosya_atas", K4FolderRuleMesh = "e3_k4_dosya_cizgi", K4OrderMesh = "e3_k4_is_emri", K4DepotMesh = "e3_k4_depo",
            K4DevelopBandMesh = "e3_k4_gelisim_bant", K4DevelopPanelMesh = "e3_k4_gelisim_panel", K4StripMesh = "e3_k4_tarif_serit",
            K4ChipCardMesh = "e3_k4_fis_kart", K4MaterialCardMesh = "e3_k4_hammadde_kart", K4KitCardMesh = "e3_k4_kit_kart";
        /// <summary>Ek 4 · E3 11c'nin mesh'leri (k4.md §4.10–§4.12): KAYIPLAR klasörü ve sekmesi, HURDA cephane kutusu ve kapağı, tarif defterinin
        /// kapak giysisi, sekmesi, çivisi ve ipi, ipsiz defter gövdesi.</summary>
        public const string K4LostMesh = "e3_k4_kayip", K4LostTabMesh = "e3_k4_kayip_sekme", K4HurdaMesh = "e3_k4_hurda", K4HurdaLidMesh = "e3_k4_hurda_kapak",
            K4BookTrimMesh = "e3_k4_defter_kapak", K4BookTabMesh = "e3_k4_defter_sekme", K4BookHookMesh = "e3_k4_defter_ip", K4BookBodyMesh = "e3_k4_defter_govde";
        const string RecipeBookPrefab = "Assets/Corrigible/Desk/Prefabs/Rev3/board/RecipeBook.prefab";
        public const string K4SlateTexture = TextureDir + "/e3_k4_bakalit_degrade.png";
        const string InsertsSource = "Assets/Corrigible/Desk/Art/Rev6/SceneMeshes/Board/PlanningBoardInserts6_SM.asset";
        const string K4 = "board.k4.";

        public static Mesh LoadK4(string name) => AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/" + name + ".asset");

        /// <summary>
        /// Ek 4 · E3 11a (k4.md §4.1–§4.5, token <c>board.k4</c> ve <c>board.layoutMm</c>): K4 panosunun üst sırasının mesh'leri ve dokusu. Alt mesh
        /// adları <c>materials.room.e3</c> anahtarlarıdır (sahne betiği malzemeyi anahtarla bağlar). Model yerelindeki (Body, birim dönüşüm)
        /// mesh'ler pano mm'sinden <see cref="BoardLayout.MmToLocal"/> ile kurulur; hareketli parçalar (levha, kapak), hayalet, çip ve raptiye
        /// kendi yerellerinde. İdempotent (var olan varlığın üstüne yazar, GUID korunur).
        /// </summary>
        public static string SaveBoardK4(JObject t = null)
        {
            t ??= Tokens();
            var log = new List<string> { BuildSlateTexture(t) };
            foreach (var (kit, name) in new[] { (K4BackKit(t), K4BackMesh), (K4FlapKit(t), K4FlapMesh), (K4TopKit(t), K4TopMesh), (K4WatchKit(t), K4WatchMesh),
                         (K4GhostKit(t), K4GhostMesh), (K4ChipKit(t), K4ChipMesh), (K4PinKit(t), K4PinMesh),
                         (K4FolderKit(t), K4FolderMesh), (K4FolderClipKit(t), K4FolderClipMesh), (K4FolderRuleKit(t), K4FolderRuleMesh), (K4OrderKit(t), K4OrderMesh), (K4DepotKit(t), K4DepotMesh),
                         (K4DevelopBandKit(t), K4DevelopBandMesh), (K4DevelopPanelKit(t), K4DevelopPanelMesh), (K4StripKit(t), K4StripMesh),
                         (CardPaperKit(t, "cards.sizesMm.chip", "k4Fis", true), K4ChipCardMesh), (CardPaperKit(t, "cards.sizesMm.material", "k4Hammadde"), K4MaterialCardMesh),
                         (CardPaperKit(t, "cards.sizesMm.itemDepot", "k4KitKart"), K4KitCardMesh),
                         (K4LostKit(t), K4LostMesh), (K4LostTabKit(t), K4LostTabMesh), (K4HurdaKit(t), K4HurdaMesh), (K4HurdaLidKit(t), K4HurdaLidMesh),
                         (K4BookTrimKit(t), K4BookTrimMesh), (K4BookTabKit(t), K4BookTabMesh), (K4BookHookKit(t), K4BookHookMesh) })
            {
                var mesh = SaveMeshAsset(kit.Build(name), name);
                log.Add(name + ": " + kit.TriangleCount + "△ · alt mesh " + string.Join(", ", kit.Materials) + " · sınır " + mesh.bounds.size.ToString("F4"));
            }
            var inserts = SaveMeshAsset(BuildK4Inserts(out string il), K4InsertsMesh);
            log.Add(il + " · sınır " + inserts.bounds.size.ToString("F4"));
            var book = SaveMeshAsset(BuildBookBody(out string bl), K4BookBodyMesh);
            log.Add(bl + " · sınır " + book.bounds.size.ToString("F4"));
            return string.Join("\n", log);
        }

        static float N(JObject t, string path) => (float)At(t, path);
        static Rect RectMm(JObject t, string path) { var a = At(t, path); return new Rect(F(a, 0), F(a, 1), F(a, 2), F(a, 3)); }
        static Vector3 L(float x, float y, float z) => BoardLayout.MmToLocal(new Vector2(x, y), z);
        static readonly Quaternion Outward = Quaternion.FromToRotation(Vector3.up, Vector3.back);

        /// <summary>Pano yüzüne paralel kâğıt (mm dikdörtgeni, model yereli z).</summary>
        static void PaperMm(Rev6MeshKit kit, string mat, Rect r, float z) =>
            kit.Panel(mat, L(r.center.x, r.center.y, z), new Vector2(r.width / 1000f, r.height / 1000f), Vector3.back, Vector3.right);

        /// <summary>İnce bant (kutu, arka yüzü pano yüzünde).</summary>
        static void BandMm(Rev6MeshKit kit, string mat, Rect r, float depthM) =>
            kit.Box(mat, L(r.center.x, r.center.y, BoardLayout.FaceZ - depthM / 2f), new Vector3(r.width / 1000f, r.height / 1000f, depthM));

        static void PinMm(Rev6MeshKit kit, string mat, float x, float y, float z, float diaMm, float squash) =>
            kit.Dome(mat, L(x, y, z), diaMm / 2000f, Outward, 14, 4, squash);

        /// <summary>Kesik dikdörtgen (yerel; merkez, ölçü m, çizgi kalınlığı ve çizgi/boşluk m): kenarlar köşeden köşeye eşit dağıtılır.</summary>
        static void DashedRect(Rev6MeshKit kit, string mat, Vector3 c, Vector2 size, float line, float dash, float gap)
        {
            float hw = size.x / 2f, hh = size.y / 2f;
            void Edge(Vector3 a, Vector3 b)
            {
                float len = Vector3.Distance(a, b);
                int count = Mathf.Max(1, Mathf.RoundToInt((len + gap) / (dash + gap)));
                float d = (len - gap * (count - 1)) / count;
                var dir = (b - a).normalized;
                bool horizontal = Mathf.Abs(dir.x) > 0.5f;
                for (int i = 0; i < count; i++)
                {
                    var mid = a + dir * (i * (d + gap) + d / 2f);
                    kit.Panel(mat, mid, horizontal ? new Vector2(d, line) : new Vector2(line, d), Vector3.back, Vector3.right);
                }
            }
            Edge(c + new Vector3(-hw, hh - line / 2f, 0), c + new Vector3(hw, hh - line / 2f, 0));
            Edge(c + new Vector3(-hw, -hh + line / 2f, 0), c + new Vector3(hw, -hh + line / 2f, 0));
            Edge(c + new Vector3(-hw + line / 2f, hh - line, 0), c + new Vector3(-hw + line / 2f, -hh + line, 0));
            Edge(c + new Vector3(hw - line / 2f, hh - line, 0), c + new Vector3(hw - line / 2f, -hh + line, 0));
        }

        /// <summary>MASAYA DÖN: siyah emaye levha (BackSign yerelinde, merkezde; arka yüzü yerel z +derinlik/2).</summary>
        public static Rev6MeshKit K4BackKit(JObject t)
        {
            var r = RectMm(t, "board.layoutMm.header.back");
            var kit = new Rev6MeshKit();
            kit.BevelBox("k4SiyahEmaye", Vector3.zero, new Vector3(r.width / 1000f, r.height / 1000f, N(t, K4 + "back.depthMm") / 1000f), N(t, K4 + "back.bevelMm") / 1000f);
            return kit;
        }

        /// <summary>PLAN kapağı: menteşesi üst kenarda (köken üst kenarın ortası), ön yüz metal (PLAN AÇIK), arka yüz koyu (PLAN KİLİTLİ), iki vida.</summary>
        public static Rev6MeshKit K4FlapKit(JObject t)
        {
            var r = RectMm(t, "board.layoutMm.header.flap");
            float w = r.width / 1000f, h = r.height / 1000f, d = N(t, K4 + "flap.depthMm") / 1000f;
            var kit = new Rev6MeshKit();
            kit.BevelBox("k4KapakMetal", new Vector3(0, -h / 2f, 0), new Vector3(w, h, d), 0.0006f);
            kit.Panel("k4KapakKilitli", new Vector3(0, -h / 2f, d / 2f + 0.00005f), new Vector2(w - 0.002f, h - 0.002f), Vector3.forward, Vector3.left);
            float sd = N(t, K4 + "flap.screwDiaMm") / 1000f;
            foreach (var sc in At(t, K4 + "flap.screws"))
                kit.Dome("k4Vida", new Vector3(-w / 2f + F(sc, 0) / 1000f, -F(sc, 1) / 1000f, -d / 2f), sd / 2f, Outward, 12, 3, 0.45f);
            return kit;
        }

        /// <summary>Üst sıranın durağan giysisi (Body yereli = model yereli).</summary>
        public static Rev6MeshKit K4TopKit(JObject t)
        {
            var kit = new Rev6MeshKit();
            float zPaper = N(t, K4 + "z.paper"), zPanel = N(t, K4 + "z.panel"), bandD = N(t, K4 + "z.bandDepthMm") / 1000f;
            float pinD = N(t, K4 + "z.pinDiaMm"), pinSq = N(t, K4 + "z.pinSquash");
            float zBand = BoardLayout.FaceZ - bandD;
            // Paneller önce (alt mesh sırası: kraft ilk)
            foreach (var job in new[] { "tek", "emp", "ana" })
            {
                var p = RectMm(t, "board.layoutMm.pockets." + job);
                PaperMm(kit, "k4Kraft", new Rect(p.x, N(t, K4 + "fieldPanel.yMm"), p.width, N(t, K4 + "fieldPanel.heightMm")), zPanel);
            }
            foreach (var job in new[] { "uret", "mutf" })
            {
                var p = RectMm(t, "board.layoutMm.pockets." + job);
                PaperMm(kit, "k4Kraft", new Rect(p.x, N(t, K4 + "prodPanel.yMm"), p.width, N(t, K4 + "prodPanel.heightMm")), zPanel);
            }
            PaperMm(kit, "k4KraftAcik", RectMm(t, K4 + "bosta.panelMm"), zPanel);
            // Başlık kâğıdı (iki ton) ve raptiyeleri
            var title = RectMm(t, "board.layoutMm.header.title");
            float split = N(t, K4 + "title.splitMm");
            PaperMm(kit, "k4BaslikKagit", new Rect(title.x, title.y, title.width, split), zPaper);
            PaperMm(kit, "k4BaslikKagitAlt", new Rect(title.x, title.y + split, title.width, title.height - split), zPaper);
            var pins = At(t, K4 + "title.pins");
            PinMm(kit, "k4Vida", title.x + F(pins[0], 0), title.y + F(pins[0], 1), zPaper, pinD, pinSq);
            PinMm(kit, "k4Pirinc", title.x + F(pins[1], 0), title.y + F(pins[1], 1), zPaper, pinD, pinSq);
            // Bakalit sürüm şeridi: gövde + degrade yüz + iki vida
            var slate = RectMm(t, "board.layoutMm.header.slate");
            float sd = N(t, K4 + "slate.depthMm") / 1000f;
            kit.BevelBox("k4BakalitKenar", L(slate.center.x, slate.center.y, BoardLayout.FaceZ - sd / 2f), new Vector3(slate.width / 1000f, slate.height / 1000f, sd),
                N(t, K4 + "slate.bevelMm") / 1000f);
            float slateFront = BoardLayout.FaceZ - sd - 0.0001f;
            float inset = N(t, K4 + "slate.bevelMm") * 2f;
            kit.Panel("k4Bakalit", L(slate.center.x, slate.center.y, slateFront), new Vector2((slate.width - inset) / 1000f, (slate.height - inset) / 1000f), Vector3.back, Vector3.right);
            foreach (var sc in At(t, K4 + "slate.screws"))
                PinMm(kit, "k4Vida", slate.x + F(sc, 0), slate.y + F(sc, 1), slateFront, N(t, K4 + "slate.screwDiaMm"), 0.45f);
            // Uzman cepleri: zeytin bant + raptiye
            float fbH = N(t, K4 + "fieldBand.heightMm"), pinR = N(t, K4 + "fieldBand.pinFromRightMm");
            foreach (var job in new[] { "tek", "emp", "ana" })
            {
                var p = RectMm(t, "board.layoutMm.pockets." + job);
                var band = new Rect(p.x, p.y, p.width, fbH);
                BandMm(kit, "k4ZeytinBant", band, bandD);
                PinMm(kit, job == "tek" ? "k4Vida" : "k4Pirinc", band.xMax - pinR, band.center.y, zBand, pinD, pinSq);
            }
            // ÜRETİM / MUTFAK: krem bant + raptiye
            float pbY = N(t, K4 + "prodBand.yMm"), pbH = N(t, K4 + "prodBand.heightMm");
            foreach (var job in new[] { "uret", "mutf" })
            {
                var p = RectMm(t, "board.layoutMm.pockets." + job);
                var band = new Rect(p.x, pbY, p.width, pbH);
                BandMm(kit, "k4KremBant", band, bandD);
                PinMm(kit, job == "uret" ? "k4Vida" : "k4Pirinc", band.xMax - N(t, K4 + "prodBand.pinFromRightMm"), band.center.y, zBand, pinD, pinSq);
            }
            // SAHA bandı
            BandMm(kit, "k4Saha", RectMm(t, K4 + "saha.rectMm"), bandD * 0.6f);
            // BOŞTA bandı (beyaz kâğıt) + raptiye
            var bb = RectMm(t, K4 + "bosta.bandMm");
            BandMm(kit, "k4BeyazKagit", bb, bandD * 0.5f);
            PinMm(kit, "k4Pirinc", bb.xMax - N(t, K4 + "bosta.pinFromRightMm"), bb.center.y, BoardLayout.FaceZ - bandD * 0.5f, pinD, pinSq);
            // Boş yuvalar: uzman ceplerinde üç (kit, zırh, yardımcı), üretimde bir (yardımcı); zemin, sekme, kesik çerçeve
            var chip = AtV2(t, "cards.sizesMm.itemChip");
            float tab = N(t, K4 + "chip.tabMm");
            float zSlot = zPanel - 0.00015f;
            var dash = At(t, K4 + "placeholder.dashMm");
            float lineM = N(t, K4 + "placeholder.lineMm") / 1000f;
            foreach (var job in new[] { "tek", "emp", "ana", "uret", "mutf" })
            {
                bool field = job == "tek" || job == "emp" || job == "ana";
                var centre = AtV2(t, "board.layoutMm.cardCentres." + job);
                for (int row = 0; row < (field ? 3 : 1); row++)
                {
                    int slot = field ? row : 2;
                    var at = centre + ItemOffset(t, row);
                    var groundC = L(at.x + tab / 2f, at.y, zSlot);
                    kit.Panel("k4CipZemin", groundC, new Vector2((chip.x - tab) / 1000f, chip.y / 1000f), Vector3.back, Vector3.right);
                    kit.Panel(slot == 0 ? "k4SekmeK" : slot == 1 ? "k4SekmeZ" : "k4SekmeY", L(at.x - chip.x / 2f + tab / 2f, at.y, zSlot - 0.00002f),
                        new Vector2(tab / 1000f, chip.y / 1000f), Vector3.back, Vector3.right);
                    DashedRect(kit, "k4Kesik", groundC + new Vector3(0, 0, -0.00002f), new Vector2((chip.x - tab - 3f) / 1000f, (chip.y - 3f) / 1000f), lineM,
                        F(dash, 0) / 1000f, F(dash, 1) / 1000f);
                }
            }
            return kit;
        }

        static Vector2 AtV2(JObject t, string path) { var a = At(t, path); return new Vector2(F(a, 0), F(a, 1)); }

        /// <summary><see cref="BoardLayout.ItemOffsetMm"/>'in tokendan hesabı (y aşağı).</summary>
        static Vector2 ItemOffset(JObject t, int row)
        {
            var c = At(t, "board.layoutMm.itemColumn");
            return new Vector2(F(c, 0), F(c, 1) + F(c, 2) * row);
        }

        /// <summary>GÖZETİM: mavi kenarlı beyaz bant, kraft panel, PAFTA çipi (beyaz kâğıt, mavi plan çizimi) ve raptiyeler (Body yereli).</summary>
        public static Rev6MeshKit K4WatchKit(JObject t)
        {
            var kit = new Rev6MeshKit();
            float zPanel = N(t, K4 + "z.panel"), bandD = N(t, K4 + "z.bandDepthMm") / 1000f, pinD = N(t, K4 + "z.pinDiaMm"), pinSq = N(t, K4 + "z.pinSquash");
            PaperMm(kit, "k4KraftAcik", RectMm(t, K4 + "gozet.panelMm"), zPanel);
            var band = RectMm(t, K4 + "gozet.bandMm");
            BandMm(kit, "k4BeyazKagit", band, bandD * 0.5f);
            float e = N(t, K4 + "gozet.edgeMm"), zb = BoardLayout.FaceZ - bandD * 0.5f - 0.00005f;
            foreach (var r in new[] { new Rect(band.x, band.y, band.width, e), new Rect(band.x, band.yMax - e, band.width, e),
                         new Rect(band.x, band.y, e, band.height), new Rect(band.xMax - e, band.y, e, band.height) })
                PaperMm(kit, "k4Mavi", r, zb);
            PinMm(kit, "k4Vida", band.xMax - N(t, K4 + "gozet.pinFromRightMm"), band.center.y, zb, pinD, pinSq);
            // PAFTA çipi
            var chip = RectMm(t, K4 + "pafta.rectMm");
            float zc = zPanel - 0.0002f;
            PaperMm(kit, "k4BeyazKagit", chip, zc);
            var sk = RectMm(t, K4 + "pafta.sketchMm");
            float lw = N(t, K4 + "pafta.lineMm"), zs = zc - 0.00003f;
            foreach (var r in new[] { new Rect(sk.x, sk.y, sk.width, lw), new Rect(sk.x, sk.yMax - lw, sk.width, lw), new Rect(sk.x, sk.y, lw, sk.height),
                         new Rect(sk.xMax - lw, sk.y, lw, sk.height), new Rect(sk.x + sk.width / 3f, sk.y, lw, sk.height), new Rect(sk.x + 2f * sk.width / 3f, sk.y, lw, sk.height / 2f),
                         new Rect(sk.x + sk.width / 3f, sk.y + sk.height / 2f, sk.width * 2f / 3f, lw) })
                PaperMm(kit, "k4Mavi", r, zs);
            // Planın bilinen odası (dolu blok): orta sütunun üst yarısı ve altına inen kol
            PaperMm(kit, "k4Mavi", new Rect(sk.x + sk.width / 3f + 3f, sk.y + 6f, sk.width / 3f - 4f, sk.height / 2f - 9f), zs);
            PaperMm(kit, "k4Mavi", new Rect(sk.x + sk.width / 3f + 3f, sk.y + sk.height / 2f - 4f, sk.width / 6f, sk.height / 4f), zs);
            PinMm(kit, "k4Vida", chip.xMax - 6f, chip.y + 6f, zc, pinD * 0.8f, pinSq);
            return kit;
        }

        /// <summary>Gelişim hayaleti (yerel; köken kâğıdın ortası): kâğıt ve kesik çerçeve.</summary>
        public static Rev6MeshKit K4GhostKit(JObject t)
        {
            var r = RectMm(t, K4 + "ghost.rectMm");
            var inset = At(t, K4 + "ghost.frameInsetMm");
            var dash = At(t, K4 + "ghost.dashMm");
            var kit = new Rev6MeshKit();
            kit.Panel("k4Hayalet", Vector3.zero, new Vector2(r.width / 1000f, r.height / 1000f), Vector3.back, Vector3.right);
            DashedRect(kit, "k4Kesik", new Vector3(0, 0, -0.00003f), new Vector2((r.width - 2 * F(inset, 0)) / 1000f, (r.height - 2 * F(inset, 1)) / 1000f),
                N(t, K4 + "ghost.lineMm") / 1000f, F(dash, 0) / 1000f, F(dash, 1) / 1000f);
            return kit;
        }

        /// <summary>Eşya çipi (yerel; köken çipin ortası, ön yüz −z): 0 zemin, 1 sekme (yuvanın malzemesi çalışma anında), 2 pirinç raptiye.</summary>
        public static Rev6MeshKit K4ChipKit(JObject t)
        {
            var size = AtV2(t, "cards.sizesMm.itemChip") / 1000f;
            float tab = N(t, K4 + "chip.tabMm") / 1000f;
            var pin = At(t, K4 + "chip.pinAtMm");
            var kit = new Rev6MeshKit();
            kit.Panel("k4CipZemin", new Vector3(tab / 2f, 0, 0), new Vector2(size.x - tab, size.y), Vector3.back, Vector3.right);
            kit.Panel("k4SekmeK", new Vector3(-size.x / 2f + tab / 2f, 0, -0.00002f), new Vector2(tab, size.y), Vector3.back, Vector3.right);
            kit.Dome("k4Pirinc", new Vector3(F(pin, 0) / 1000f, F(pin, 1) / 1000f, -0.00002f), N(t, K4 + "chip.pinDiaMm") / 2000f, Outward, 12, 3, 0.5f);
            return kit;
        }

        /// <summary>Kişi kartının pirinç raptiyesi (yerel; köken tabanın ortası, kubbe −z).</summary>
        public static Rev6MeshKit K4PinKit(JObject t)
        {
            var kit = new Rev6MeshKit();
            kit.Dome("k4Pirinc", Vector3.zero, N(t, "cards.person.pinMm") / 2000f, Outward, 16, 4, 0.5f);
            return kit;
        }

        // ------------------------------------------------------------------ Ek 4 · E3 11b: K4 panosunun ikinci bölümü

        /// <summary>11.7: KİŞİ DOSYASI kâğıdı (model yereli): kâğıt, DOSYA sekmesi, iki raptiye (alt mesh: k4Dosya, k4DosyaSekme, k4Vida). Portrenin
        /// ataşı ayrı mesh'tir (<see cref="K4FolderClipKit"/>): portreyle birlikte açılıp kapanır (seçim yokken kâğıtta yalnız ataş kalmasın).</summary>
        public static Rev6MeshKit K4FolderKit(JObject t)
        {
            var kit = new Rev6MeshKit();
            float zPaper = N(t, K4 + "z.paper"), pinD = N(t, K4 + "z.pinDiaMm"), pinSq = N(t, K4 + "z.pinSquash");
            PaperMm(kit, "k4Dosya", RectMm(t, "board.layoutMm.folder"), zPaper);
            PaperMm(kit, "k4DosyaSekme", RectMm(t, K4 + "folder.tabMm"), zPaper);
            foreach (var pin in At(t, K4 + "folder.pins")) PinMm(kit, "k4Vida", F(pin, 0), F(pin, 1), zPaper, pinD, pinSq);
            return kit;
        }

        /// <summary>11.7 (11b düzeltmesi): portrenin ataşı (model yereli; alt mesh k4Vida): portrenin üst kenarına takılı ince tel (dikdörtgen halka),
        /// portrenin önünde. <c>Kişi dosyası kâğıdı/Ataş</c>'ta durur; <c>PersonFilePaperView</c> portreyle birlikte gösterir.</summary>
        public static Rev6MeshKit K4FolderClipKit(JObject t)
        {
            var kit = new Rev6MeshKit();
            var clip = RectMm(t, K4 + "folder.clipMm");
            float w = 1.1f, z = N(t, K4 + "z.paper") - 0.0005f;
            foreach (var r in new[] { new Rect(clip.x, clip.y, clip.width, w), new Rect(clip.x, clip.yMax - w, clip.width, w),
                         new Rect(clip.x, clip.y, w, clip.height), new Rect(clip.xMax - w, clip.y, w, clip.height) })
                PaperMm(kit, "k4Vida", r, z);
            return kit;
        }

        /// <summary>11.7: bölüm başlığının altındaki çizgi (yerel; köken çizginin ortası): <c>board.k4.folder.section.ruleWidthMm</c> × <c>ruleMm</c>.</summary>
        public static Rev6MeshKit K4FolderRuleKit(JObject t)
        {
            var kit = new Rev6MeshKit();
            kit.Panel("k4Cizgi", Vector3.zero, new Vector2(N(t, K4 + "folder.section.ruleWidthMm") / 1000f, N(t, K4 + "folder.section.ruleMm") / 1000f), Vector3.back, Vector3.right);
            return kit;
        }

        /// <summary>11.8: İŞ EMRİ formu (model yereli; k4b): kâğıt, iki raptiye, kalın ve ince çizgi (alt mesh: k4IsEmri, k4Vida, k4Cizgi, k4CizgiInce).</summary>
        public static Rev6MeshKit K4OrderKit(JObject t)
        {
            var kit = new Rev6MeshKit();
            float zPaper = N(t, K4 + "z.paper"), pinSq = N(t, K4 + "z.pinSquash");
            PaperMm(kit, "k4IsEmri", RectMm(t, "board.layoutMm.sheet"), zPaper);
            foreach (var pin in At(t, K4 + "order.pins")) PinMm(kit, "k4Vida", F(pin, 0), F(pin, 1), zPaper, N(t, K4 + "order.pinDiaMm"), pinSq);
            PaperMm(kit, "k4Cizgi", RectMm(t, K4 + "order.ruleThick"), zPaper - 0.00003f);
            PaperMm(kit, "k4CizgiInce", RectMm(t, K4 + "order.ruleThin"), zPaper - 0.00003f);
            return kit;
        }

        /// <summary>11.9: DEPO'nun iki krem bandı (raptiye sağda), ahşap pervaz ve iki dirsek (model yereli; alt mesh: k4DepoBant, k4Vida, k4Pervaz, k4Dirsek).</summary>
        public static Rev6MeshKit K4DepotKit(JObject t)
        {
            var kit = new Rev6MeshKit();
            float bandD = N(t, K4 + "z.bandDepthMm") / 1000f, pinD = N(t, K4 + "z.pinDiaMm"), pinSq = N(t, K4 + "z.pinSquash");
            foreach (var key in new[] { "board.layoutMm.materialBand", "board.layoutMm.kitBand" })
            {
                var band = RectMm(t, key);
                BandMm(kit, "k4DepoBant", band, bandD);
                PinMm(kit, "k4Vida", band.xMax - N(t, K4 + "depot.pinFromRightMm"), band.center.y, BoardLayout.FaceZ - bandD, pinD, pinSq);
            }
            BandMm(kit, "k4Pervaz", RectMm(t, K4 + "depot.rail.rectMm"), N(t, K4 + "depot.rail.depthMm") / 1000f);
            var ys = At(t, K4 + "depot.brackets.yMm");
            float bw = N(t, K4 + "depot.brackets.widthMm");
            foreach (var x in At(t, K4 + "depot.brackets.xMm"))
                BandMm(kit, "k4Dirsek", new Rect((float)x - bw / 2f, F(ys, 0), bw, F(ys, 1) - F(ys, 0)), N(t, K4 + "depot.brackets.depthMm") / 1000f);
            return kit;
        }

        /// <summary>11.10: KARAKTER GELİŞTİRME bandı (kâğıt, develop.band) ve raptiyesi (model yereli; alt mesh: k4GelisBant, k4Vida).</summary>
        public static Rev6MeshKit K4DevelopBandKit(JObject t)
        {
            var kit = new Rev6MeshKit();
            float zPaper = N(t, K4 + "z.paper");
            PaperMm(kit, "k4GelisBant", RectMm(t, "board.layoutMm.develop.band"), zPaper);
            var pin = At(t, K4 + "develop.bandPinMm");
            PinMm(kit, "k4Vida", F(pin, 0), F(pin, 1), zPaper, N(t, K4 + "z.pinDiaMm"), N(t, K4 + "z.pinSquash"));
            return kit;
        }

        /// <summary>11.10: HAREKET +1 / CAN +1 panelleri (pockets.gelis_*) ve raptiyeleri (model yereli; alt mesh: k4GelisPanel, k4Vida).</summary>
        public static Rev6MeshKit K4DevelopPanelKit(JObject t)
        {
            var kit = new Rev6MeshKit();
            float zPanel = N(t, K4 + "z.panel");
            foreach (var job in new[] { "gelis_har", "gelis_can" })
            {
                var p = RectMm(t, "board.layoutMm.pockets." + job);
                PaperMm(kit, "k4GelisPanel", p, zPanel);
                PinMm(kit, "k4Vida", p.x + N(t, K4 + "develop.panel.pinDxMm"), N(t, K4 + "develop.panel.pinYMm"), zPanel, N(t, K4 + "z.pinDiaMm"), N(t, K4 + "z.pinSquash"));
            }
            return kit;
        }

        /// <summary>11.8: formdaki tarif şeridi (kart yereli; köken şeridin ortası, ön yüz −z): krem kâğıt, solda yeşil bant, raptiye.</summary>
        public static Rev6MeshKit K4StripKit(JObject t)
        {
            var size = AtV2(t, "cards.sizesMm.recipeStrip") / 1000f;
            float band = N(t, K4 + "order.strip.bandMm") / 1000f;
            var pin = At(t, K4 + "order.strip.pinAtMm");
            var kit = new Rev6MeshKit();
            kit.Panel("k4TarifSerit", new Vector3(0, 0, -0.0008f), size, Vector3.back, Vector3.right);
            kit.Panel("k4TarifYesil", new Vector3(-size.x / 2f + band / 2f, 0, -0.00083f), new Vector2(band, size.y), Vector3.back, Vector3.right);
            kit.Dome("k4Vida", new Vector3(-size.x / 2f + F(pin, 0) / 1000f, size.y / 2f - F(pin, 1) / 1000f, -0.00085f), N(t, K4 + "order.strip.pinDiaMm") / 2000f,
                Outward, 12, 3, 0.5f);
            DropShadow(kit, t, size);   // alt mesh sırası: kâğıt, yeşil bant, raptiye, gölge
            return kit;
        }

        // ------------------------------------------------------------------ Ek 4 · E3 11c: KAYIPLAR, HURDA, TARİF DEFTERİ (k4.md §4.10–§4.12)

        const string LostK = K4 + "lost.", HurdaK = K4 + "hurda.", BookK = K4 + "book.";

        /// <summary>Kapalı defterin (ölçeksiz A6) eni ve boyu (Rev3 RecipeBook modeli; kök sol alt köşede, kapak ön yüzü Cover yerelinde z 0).</summary>
        const float BookW = 0.105f, BookH = 0.148f;

        /// <summary>Önden (−z) bakınca saat yönünde üçgen (a → b → c).</summary>
        static void Tri(Rev6MeshKit kit, string mat, Vector3 a, Vector3 b, Vector3 c) =>
            kit.Quad(mat, Matrix4x4.identity, a, b, c, c, Vector3.back, Vector2.zero, Vector2.right, Vector2.one, Vector2.one);

        /// <summary>11.11: KAYIPLAR klasörü (model yereli): arka kapak, ön cep, etiket kâğıdı ve çapraz yas bandı (alt mesh: k4KayipArka, k4KayipCep,
        /// k4KayipEtiket, k4KayipBant). Sekmeler ayrı mesh'tir (<see cref="K4LostTabKit"/>; kayıp başına bir nesne, yerini görünüm kurar).</summary>
        public static Rev6MeshKit K4LostKit(JObject t)
        {
            var kit = new Rev6MeshKit();
            PaperMm(kit, "k4KayipArka", RectMm(t, LostK + "backMm"), N(t, LostK + "z.back"));
            PaperMm(kit, "k4KayipCep", RectMm(t, LostK + "pocketMm"), N(t, LostK + "z.pocket"));
            PaperMm(kit, "k4KayipEtiket", RectMm(t, LostK + "labelMm"), N(t, LostK + "z.label"));
            var a = AtV2(t, LostK + "band.fromMm");
            var b = AtV2(t, LostK + "band.toMm");
            float z = N(t, LostK + "z.band");
            Vector3 pa = L(a.x, a.y, z), pb = L(b.x, b.y, z);
            kit.Panel("k4KayipBant", (pa + pb) / 2f, new Vector2(Vector3.Distance(pa, pb), N(t, LostK + "band.widthMm") / 1000f), Vector3.back, (pb - pa).normalized);
            return kit;
        }

        /// <summary>11.11: KAYIPLAR sekmesi (yerel; köken kartın sol üst köşesi, x sağa, y yukarı, kart y 0…−boy, ön yüz −z): krem kart ve sağ üstte
        /// siyah yas köşesi (alt mesh: k4KayipSekme, k4KayipBant).</summary>
        public static Rev6MeshKit K4LostTabKit(JObject t)
        {
            var size = AtV2(t, LostK + "tab.sizeMm") / 1000f;
            float c = N(t, LostK + "tab.cornerMm") / 1000f, z = -0.00015f;
            var kit = new Rev6MeshKit();
            kit.Panel("k4KayipSekme", new Vector3(size.x / 2f, -size.y / 2f, 0f), size, Vector3.back, Vector3.right);
            Tri(kit, "k4KayipBant", new Vector3(size.x - c, 0f, z), new Vector3(size.x, 0f, z), new Vector3(size.x, -c, z));
            return kit;
        }

        /// <summary>HURDA gövdesinin kutusu (model yereli): x0, x1, y0, y1, ön yüz z'si (küçük), arka yüz z'si.</summary>
        public static (float x0, float x1, float y0, float y1, float zf, float zb) HurdaBody(JObject t = null)
        {
            t ??= Tokens();
            var x = At(t, HurdaK + "body.x");
            var y = At(t, HurdaK + "body.y");
            var z = At(t, HurdaK + "body.z");
            return (F(x, 0), F(x, 1), F(y, 0), F(y, 1), F(z, 0), F(z, 1));
        }

        /// <summary>
        /// 11.11: HURDA cephane kutusunun durağan parçaları (model yereli; alt mesh: k4HurdaGovde, k4Vida, k4HurdaPlaka, k4HurdaKalemlik,
        /// k4HurdaYarik, k4HurdaCelik): pahlı gövde, pano yüzündeki vidalı duvar dirseği, ön yüzde pirinç plaka, solunda kelepçeli kalemlik ve üç
        /// tornavida. Kapak ayrı mesh'tir (<see cref="K4HurdaLidKit"/>; HurdaLid parçası döndürür).
        /// </summary>
        public static Rev6MeshKit K4HurdaKit(JObject t)
        {
            var kit = new Rev6MeshKit();
            var (x0, x1, y0, y1, zf, zb) = HurdaBody(t);
            kit.BevelBox("k4HurdaGovde", new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (zf + zb) / 2f), new Vector3(x1 - x0, y1 - y0, zb - zf), N(t, HurdaK + "body.bevelMm") / 1000f);
            float bd = N(t, HurdaK + "bracket.depthMm") / 1000f;
            BandMm(kit, "k4HurdaGovde", RectMm(t, HurdaK + "bracket.rectMm"), bd);
            foreach (var s in At(t, HurdaK + "bracket.screwsMm")) PinMm(kit, "k4Vida", F(s, 0), F(s, 1), BoardLayout.FaceZ - bd, N(t, HurdaK + "bracket.screwDiaMm"), 0.45f);
            var px = At(t, HurdaK + "plate.x");
            var py = At(t, HurdaK + "plate.y");
            float pd = N(t, HurdaK + "plate.depthMm") / 1000f;
            kit.Box("k4HurdaPlaka", new Vector3((F(px, 0) + F(px, 1)) / 2f, (F(py, 0) + F(py, 1)) / 2f, zf - pd / 2f), new Vector3(F(px, 1) - F(px, 0), F(py, 1) - F(py, 0), pd));
            foreach (float sx in new[] { F(px, 0) + 0.005f, F(px, 1) - 0.005f })
                kit.Dome("k4Vida", new Vector3(sx, (F(py, 0) + F(py, 1)) / 2f, zf - pd), 0.0018f, Outward, 10, 3, 0.45f);
            // Kalemlik: üstü koyu kapaklı (içi) silindir, gövdenin sol yanına kelepçeyle bağlı; tornavidalar kapağın içinden çıkar
            var cc = V3(t, HurdaK + "cup.centre");
            float r = N(t, HurdaK + "cup.diaMm") / 2000f, ch = N(t, HurdaK + "cup.heightMm") / 1000f;
            kit.Cylinder("k4HurdaKalemlik", cc, r, ch, 22, default, true, -1, "k4HurdaKalemlikIc");
            var clip = AtV2(t, HurdaK + "cup.clipMm") / 1000f;
            float cx0 = cc.x + r * 0.7f;
            if (x0 > cx0) kit.Box("k4HurdaKalemlik", new Vector3((cx0 + x0) / 2f, cc.y, cc.z), new Vector3(x0 - cx0, clip.y, clip.x));
            float top = cc.y + ch / 2f;
            foreach (var dv in At(t, HurdaK + "cup.drivers"))
            {
                float len = F(dv, 2) / 1000f;
                var rot = Quaternion.Euler(0f, 0f, F(dv, 4));
                var up = rot * Vector3.up;
                var basePt = new Vector3(cc.x + F(dv, 0) / 1000f, top - 0.015f, cc.z + F(dv, 1) / 1000f);
                kit.Cylinder("k4HurdaCelik", basePt + up * (len * 0.25f), 0.0022f, len * 0.5f, 8, rot);
                kit.Cylinder("k4HurdaCelik", basePt + up * (len * 0.73f), F(dv, 3) / 2000f, len * 0.46f, 10, rot);
            }
            return kit;
        }

        /// <summary>
        /// 11.11: HURDA kapağı (yerel; köken menteşe = gövdenin arka üst kenarının ortası; kapak −z'ye uzanır, +x dönüşü ön kenarı kaldırır):
        /// pahlı levha (her yanda <c>lid.overhangMm</c> taşar), üstte yarık ve sap (alt mesh: k4HurdaKapak, k4HurdaYarik).
        /// </summary>
        public static Rev6MeshKit K4HurdaLidKit(JObject t)
        {
            var (x0, x1, _, _, zf, zb) = HurdaBody(t);
            float thick = N(t, HurdaK + "lid.thickMm") / 1000f, over = N(t, HurdaK + "lid.overhangMm") / 1000f;
            float w = x1 - x0 + 2f * over, depth = zb - zf + over;
            var kit = new Rev6MeshKit();
            kit.BevelBox("k4HurdaKapak", new Vector3(0f, thick / 2f, -depth / 2f), new Vector3(w, thick, depth), 0.0015f);
            var slot = AtV2(t, HurdaK + "lid.slotMm") / 1000f;
            kit.Panel("k4HurdaYarik", new Vector3(0f, thick + 0.0002f, -(zb - zf) / 2f), slot, Vector3.up, Vector3.right);
            var hd = At(t, HurdaK + "lid.handleMm");
            kit.Box("k4HurdaKapak", new Vector3(0f, thick + F(hd, 2) / 2000f, -depth + N(t, HurdaK + "lid.handleFromFrontMm") / 1000f),
                new Vector3(F(hd, 0) / 1000f, F(hd, 2) / 1000f, F(hd, 1) / 1000f));
            return kit;
        }

        /// <summary>HURDA kapağının menteşesi (model yereli): gövdenin arka üst kenarının ortası (HurdaLid'in yeri ve PartDriver.pivotLocal'ı).</summary>
        public static Vector3 HurdaLidPivot(JObject t = null)
        {
            var (x0, x1, _, y1, _, zb) = HurdaBody(t);
            return new Vector3((x0 + x1) / 2f, y1, zb);
        }

        /// <summary>
        /// 11.11: tarif defterinin kapak giysisi (Cover yereli = ölçeksiz defter yereli; kapak ön yüzü z 0, −z'ye bakar): sol kenarda deri sırt,
        /// sağ üst ve sağ altta kahve köşelik, krem etiket, üstte kuşgözü ve altta kurdele (alt mesh: k4DefterSirt, k4DefterKose, k4DefterEtiket,
        /// k4Vida, k4DefterIp). Kurdele <c>board.k4.book.ribbons</c>: 11c düzeltmesinden beri tasarımın tek, uzun, koyu kurdelesi, malzemesi
        /// <c>ribbons.material</c> (k4DefterKose); k4DefterIp yuvası boş kalsa da ayrılır (sahnedeki beş malzemeyle eşleşir).
        /// </summary>
        public static Rev6MeshKit K4BookTrimKit(JObject t)
        {
            var kit = new Rev6MeshKit();
            float spine = N(t, BookK + "spineMm") / 1000f, corner = N(t, BookK + "cornerMm") / 1000f, z = -0.0002f;
            kit.Panel("k4DefterSirt", new Vector3(spine / 2f, BookH / 2f, z), new Vector2(spine, BookH), Vector3.back, Vector3.right);
            Tri(kit, "k4DefterKose", new Vector3(BookW - corner, BookH, z), new Vector3(BookW, BookH, z), new Vector3(BookW, BookH - corner, z));
            Tri(kit, "k4DefterKose", new Vector3(BookW, corner, z), new Vector3(BookW, 0f, z), new Vector3(BookW - corner, 0f, z));
            var lab = At(t, BookK + "labelMm");
            float lx = F(lab, 0) / 1000f, ly = F(lab, 1) / 1000f, lw = F(lab, 2) / 1000f, lh = F(lab, 3) / 1000f;
            kit.Panel("k4DefterEtiket", new Vector3(lx + lw / 2f, BookH - ly - lh / 2f, -0.0003f), new Vector2(lw, lh), Vector3.back, Vector3.right);
            var eye = AtV2(t, BookK + "eyelet.atMm") / 1000f;
            kit.Dome("k4Vida", new Vector3(eye.x, BookH - eye.y, z), N(t, BookK + "eyelet.diaMm") / 2000f, Outward, 12, 3, 0.4f);
            float rw = N(t, BookK + "ribbons.widthMm") / 1000f, rl = N(t, BookK + "ribbons.lenMm") / 1000f;
            string rm = (string)t.SelectToken(BookK + "ribbons.material") ?? "k4DefterIp";
            foreach (var x in At(t, BookK + "ribbons.xMm"))
                kit.Panel(rm, new Vector3((float)x / 1000f, -rl / 2f + 0.002f, 0.004f), new Vector2(rw, rl), Vector3.back, Vector3.right);
            kit.Reserve("k4DefterIp");
            return kit;
        }

        /// <summary>11.11: defter sekmesi (yerel; köken sekmenin ortası): ince levha, tek alt mesh (malzemesini görünüm açılıma göre değiştirir).</summary>
        public static Rev6MeshKit K4BookTabKit(JObject t)
        {
            var size = AtV2(t, BookK + "tabs.sizeMm") / 1000f;
            var kit = new Rev6MeshKit();
            kit.Box("k4DefterSekme3", Vector3.zero, new Vector3(size.x, size.y, 0.0006f));
            return kit;
        }

        /// <summary>
        /// 11.11: defterin çivisi ve ipi (model yereli; pano Body'sinde durağan): çivi <c>nailLocal</c>'da, iki ip kolu çividen kancadaki defterin üst
        /// kenarına (kanca pozu <c>board.k4.book.hook</c> ve <c>recipeBook.hookScale</c>'den). İp yalnız defter kapalı ve yerindeyken görünür
        /// (RecipeBookView). Alt mesh: k4Vida, k4DefterIp.
        /// </summary>
        public static Rev6MeshKit K4BookHookKit(JObject t)
        {
            var kit = new Rev6MeshKit();
            var nail = AtV2(t, BookK + "nailLocal");
            float nd = N(t, BookK + "nailDiaMm") / 1000f;
            var along = Quaternion.Euler(90f, 0f, 0f);
            kit.Cylinder("k4Vida", new Vector3(nail.x, nail.y, BoardLayout.FaceZ - 0.003f), 0.0012f, 0.006f, 8, along);
            var head = new Vector3(nail.x, nail.y, BoardLayout.FaceZ - 0.006f);
            kit.Cylinder("k4Vida", head, nd / 2f, 0.0015f, 14, along);
            var hook = V3(t, BookK + "hook.pos");
            var rot = Quaternion.Euler(N(t, BookK + "hook.tiltX"), 0f, 0f);
            float s = N(t, "recipeBook.hookScale"), r = N(t, BookK + "string.widthMm") / 2000f;
            foreach (var f in At(t, BookK + "string.fromMm"))
            {
                var end = hook + rot * (s * new Vector3(F(f, 0) / 1000f, BookH - F(f, 1) / 1000f, 0f));
                var start = new Vector3(nail.x, nail.y + nd * 0.15f, head.z + 0.0012f);
                var mid = Vector3.Lerp(start, end, 0.5f) + new Vector3(0f, 0f, -0.002f);
                kit.Cable("k4DefterIp", new[] { start, mid, end }, r, 8, 6);
            }
            return kit;
        }

        /// <summary>11.11: Rev3 defter gövdesinin (<c>RecipeBook.prefab</c> Body) ipsiz kopyası: <c>rp_rope</c> yuvası boş (ip artık panodaki
        /// <see cref="K4BookHookKit"/>'te); alt mesh sayısı ve sırası aynı. Rev3 OBJ'si ve prefab değişmez; DeskGame'deki örneğin MeshFilter'ı bunu gösterir.</summary>
        public static Mesh BuildBookBody(out string log)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RecipeBookPrefab) ?? throw new InvalidOperationException("prefab yok: " + RecipeBookPrefab);
            var body = prefab.transform.Find("Body") ?? throw new InvalidOperationException("RecipeBook'ta Body yok");
            var src = body.GetComponent<MeshFilter>().sharedMesh;
            var mats = body.GetComponent<MeshRenderer>().sharedMaterials;
            int slot = Array.FindIndex(mats, m => m != null && m.name == "rp_rope");
            if (slot < 0 || slot >= src.subMeshCount) throw new InvalidOperationException("RecipeBook Body'de rp_rope yuvası yok");
            var tris = new List<int[]>();
            for (int s = 0; s < src.subMeshCount; s++) tris.Add(s == slot ? new int[0] : src.GetTriangles(s));
            var mesh = SubsetMesh(src, tris, K4BookBodyMesh);
            log = K4BookBodyMesh + ": " + (src.triangles.Length / 3 - src.GetTriangles(slot).Length / 3) + "△ (rp_rope " + src.GetTriangles(slot).Length / 3 +
                  "△ çıkarıldı) · köşe " + src.vertexCount + " → " + mesh.vertexCount + " · alt mesh " + mesh.subMeshCount;
            return mesh;
        }

        /// <summary>
        /// 11.8–11.9: kart kâğıdı (kart yereli; köken kartın ortası, ön yüz −z): fiş, hammadde ve kit kartının düz yüzü. <paramref name="shadow"/>:
        /// kâğıdın arkasında sağ-aşağı kaymış sert gölge şeridi (k4b'nin kâğıt gölgesi; kâğıt formla aynı renkte olduğundan kenarı okutur).
        /// </summary>
        public static Rev6MeshKit CardPaperKit(JObject t, string sizeKey, string mat, bool shadow = false)
        {
            var kit = new Rev6MeshKit();
            var size = AtV2(t, sizeKey) / 1000f;
            kit.Panel(mat, new Vector3(0, 0, -0.0008f), size, Vector3.back, Vector3.right);
            if (shadow) DropShadow(kit, t, size);
            return kit;
        }

        /// <summary>Kâğıdın sert gölgesi (alt mesh k4CizgiInce): <c>board.k4.order.paperShadowMm</c> [sağa, aşağı] kadar kaymış, kâğıdın arkasında.</summary>
        static void DropShadow(Rev6MeshKit kit, JObject t, Vector2 size)
        {
            var off = At(t, K4 + "order.paperShadowMm");
            kit.Panel("k4CizgiInce", new Vector3(F(off, 0) / 1000f, -F(off, 1) / 1000f, -0.0006f), size, Vector3.back, Vector3.right);
        }

        /// <summary>Sürüm şeridinin degrade dokusu (soldan sağa slate.from → slate.to; 256 × 4, sRGB, Clamp).</summary>
        static string BuildSlateTexture(JObject t)
        {
            ColorUtility.TryParseHtmlString((string)At(t, K4 + "slate.from"), out var a);
            ColorUtility.TryParseHtmlString((string)At(t, K4 + "slate.to"), out var b);
            const int w = 256, h = 4;
            var px = new Color32[w * h];
            for (int x = 0; x < w; x++)
            {
                // Doğrusal uzayda ara değer (algıda düzgün geçiş; tasarımın CSS degradesi gama uzayında, fark küçük)
                var c = Color.Lerp(a.linear, b.linear, x / (float)(w - 1)).gamma;
                for (int y = 0; y < h; y++) px[y * w + x] = c;
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            var png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            Directory.CreateDirectory(TextureDir);
            bool same = File.Exists(K4SlateTexture) && File.ReadAllBytes(K4SlateTexture).SequenceEqual(png);
            if (!same) { File.WriteAllBytes(K4SlateTexture, png); AssetDatabase.ImportAsset(K4SlateTexture); }
            if (AssetImporter.GetAtPath(K4SlateTexture) is TextureImporter ti && (ti.wrapMode != TextureWrapMode.Clamp || ti.mipmapEnabled || !ti.sRGBTexture))
            {
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipmapEnabled = false;
                ti.sRGBTexture = true;
                ti.SaveAndReimport();
            }
            return Path.GetFileName(K4SlateTexture) + (same ? " (değişmedi)" : " (yazıldı)") + " · " + w + " × " + h;
        }

        /// <summary>
        /// Eski "Pano ekleri"nin (PlanningBoardInserts6_SM; Rev6 A3) 11a'da yerini yeni giysiye bırakan parçaları çıkarılmış kopyası: alt mesh 0
        /// (slate, kara tahta) ve 1 (woodRaw, tahta pervazı) boş; brass ve steelBare'de beş uzman/üretim cebinin ve BOŞTA'nın pirinç bantları ve
        /// perçinleri çıkar. Ek 4 · E3 11b: form kâğıdı (alt mesh 2), iş emri ve dosya bantları, depo bantları ve kit sayaç plakaları da çıkar (alt
        /// mesh 2, 4 ve 5 boş; yerlerinde e3_k4_is_emri, e3_k4_dosya, e3_k4_depo). Ek 4 · E3 11c: hurda gövdesi (galv, alt mesh 3) de çıkar; bütün alt
        /// mesh'ler boş (nesne ve malzeme dizisi yerinde kalır; HURDA e3_k4_hurda'da). Kaynak varlık değişmez.
        /// Bölge eski mm'de (Rev6 A3 kökeni: x = (yerel x + 0,580) · 1000, y = (1,593 − yerel y) · 1000). Varlığın adı (GUID) 11a'daki gibi.
        /// </summary>
        public static Mesh BuildK4Inserts(out string log)
        {
            var src = AssetDatabase.LoadAssetAtPath<Mesh>(InsertsSource) ?? throw new InvalidOperationException("mesh yok: " + InsertsSource);
            var tris = new List<int[]>();
            int removed = 0;
            // Ek 4 · E3 11b: 0–2 (kara tahta, pervaz, form kâğıdı) ve 4–5 (pirinç bantlar, plakalar, perçinler) boş; 11c: 3 (galv, eski hurda gövdesi)
            // de boş: HURDA cephane kutusu kendi mesh'inde (e3_k4_hurda). Alt mesh sayısı aynı (örneğin malzeme dizisi geçerli kalır).
            for (int s = 0; s < src.subMeshCount; s++) { removed += src.GetTriangles(s).Length / 3; tris.Add(new int[0]); }
            var mesh = SubsetMesh(src, tris, K4InsertsMesh);
            log = K4InsertsMesh + ": " + (src.triangles.Length / 3 - removed) + "△ (" + removed + " çıkarıldı) · köşe " + src.vertexCount + " → " + mesh.vertexCount +
                  " · alt mesh " + mesh.subMeshCount;
            return mesh;
        }
    }
}
