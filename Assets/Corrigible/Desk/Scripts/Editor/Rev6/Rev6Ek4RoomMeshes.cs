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
    /// <item><c>e2_kurtarilan_pano</c> (2c, K25): KURTARILAN BÖLGELER panosunun gövdesi. Üç alt mesh: 0 çerçeve (ön yüz, alt iç pah, dış yanlar;
    /// <c>materials.room.e2.ceviz</c>), 1 zemin (geri çekilmiş mantar; <c>mantarKoyu</c>), 2 sol/sağ/üst iç pah (koyu iç ceviz;
    /// <c>materials.room.e4.cevizIc</c>, Ek 4 · E4 adım 10). Ölçüler <c>layout3d.freedBoard.frame</c>: dış kutu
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
    /// gövdesinin (<c>CounterRack.prefab</c> Body) eski pirinç ad şeritleri ve vidaları olmadan kopyası (<see cref="SaveCounterRackBody"/>).
    /// Ek 4 · E4 adım 10 düzeltmesinden beri kesir karoları (counterFraction yuvası) da gövdede boş; onlar <c>e4_sayac_rafi_kesir</c>'de
    /// (<see cref="SaveCounterRackSplit"/>), Body'nin yalnız Default katmanındaki çocuğunda. Sayaç rayından (22 Aralık 2026) beri yeni modelde
    /// ad şeridi ve vida yok (<c>emptySlots</c> boş); kopyadan yalnız counterFraction (beş pencerenin koyu levhası) çıkar.</item>
    /// <item><c>e3_crt_masasi_govde</c> (Ek 4 · E3 crtmesh; düzen adımının "masanın yükseltisini sil"i): CRT masası gövdesinin
    /// (<c>CrtTable.prefab</c> Body) sağ arkadaki telsiz yükseltisi olmadan kopyası (<see cref="SaveCrtTableBody"/>); Rev3 OBJ'si manifestteki
    /// hâlinde kalır.</item>
    /// <item><c>e3_evrak_tepsi</c> (Ek 4 · E3 7b; geliştiricinin (e) cevabı, Ek4-S42/S43): alçak (≈ 45 mm), eksene paralel EVRAK tepsisi
    /// (<see cref="SaveEvrakTray"/>): duvarlar, kâğıt bloğu, ön EVRAK etiketi ve sol öndeki lamba yuvası; DeskGame'deki PaperTray örneğinin
    /// Body MeshFilter'ı bu mesh'i gösterir.</item>
    /// <item><c>e4_kose_borusu</c> (Ek 4 · E4 3f; §15 cevap 10, K9-S6): sağ duvar ↔ arka duvar köşesindeki boydan boya boru, zemin flanşı,
    /// mil ve kırmızı el çarkı (<see cref="CornerPipeKit"/>; ölçüler <c>layout3d.cornerPipe</c>; varlıklar <c>Oda/K8/</c>).</item>
    /// <item><c>e4_belge_levha_cerezi.png</c> (Ek 4 · E4 6g düzeltmesi): BELGE levhası dolgusunun (<c>lights.belgeFill</c>) çerezi, levha yüzünün
    /// ışıktan görünen dörtgeni (<see cref="BuildBelgeCookie"/>; koni <see cref="BelgeFillSpotAngle"/>).</item>
    /// <item><c>e4_k4_pano_govde</c> (Ek 4 · E4 8e; §15 cevap 8): K4 panosunun ince profilli gövdesi (<see cref="SaveBoardK4Frame"/>): alt mesh 0
    /// çerçeve (ön yüz, iç ve dış pah, dış yanlar), 1 mantar; <c>SM_Board (1)</c> örneğinin LOD0–4 MeshFilter'ı bu mesh'i gösterir.</item>
    /// <item><c>e3_pano_ekleri_11a</c> ve <c>e3_k4_defter_govde</c> (<see cref="SaveBoardK4"/>): K4 panosunun boşaltılmış eski ekleri ve tarif
    /// defterinin ipsiz gövdesi. Ek 4'ün öbür pano mesh'leri (levha, kapak, sürüm şeridi, raptiye, KAYIPLAR, HURDA, defter giysisi) ve malzemeleri
    /// Ek5-F2–F9b'de yerini <see cref="Rev6Ek5BoardParts"/> ve <see cref="Rev6Ek5BoardProps"/>'a bıraktı, Ek5-F10'da silindi.</item>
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
            log.Add(BuildBelgeCookie(t));
            log.Add(BuildRing(t));
            log.Add(BuildBeacon(t));
            log.Add(BuildLampSocketAndCable(t));
            log.Add(BuildExposureRim(t));
            log.Add(SaveCounterRackBody(t));
            log.Add(SaveCounterRackSplit(t));
            log.Add(SaveCrtTableBody(t));
            log.Add(SaveEvrakTray(t));
            log.Add(SaveDocDrawerParts(t));
            log.Add(SaveAdmissionSign(t));
            log.Add(SaveBoardK4());
            log.Add(SaveBoardK4Frame(t));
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
            // Ek 4 · E4 adım 10 R5 (oda_k1 §2.1 P1): sol, sağ ve üst iç pah koyu iç ceviz (cevizIc, materials.room.e4), alt pah cevizde. Alt mesh
            // sırası [ceviz, mantarKoyu, cevizIc] (eski iki yuva yerinde kalır, koyu pah üçüncü yuva): koyu pahlar zeminden sonra eklenir.
            const string frame = "ceviz", field = "mantarKoyu", inner = "cevizIc";
            // Köşeler: dış (o), ön yüz iç (f), zemin (c); BL, BR, TR, TL
            Vector3 P(Rect r, int i, float z) => new Vector3(i == 0 || i == 3 ? r.xMin : r.xMax, i < 2 ? r.yMin : r.yMax, z);
            var darkBevels = new List<(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)>();
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                // ön yüz (yamuk), iç pah, dış yan; i: 0 alt, 1 sağ, 2 üst, 3 sol
                Quad(kit, frame, P(o, i, zf), P(o, j, zf), P(f, j, zf), P(f, i, zf), Vector3.back);
                var mid = (P(f, i, zf) + P(f, j, zf) + P(c, i, zc) + P(c, j, zc)) / 4;
                var inward = new Vector3(-mid.x, -mid.y, 0).normalized;
                var bevelNormal = Vector3.Cross(P(f, j, zf) - P(f, i, zf), P(c, i, zc) - P(f, i, zf)).normalized;
                if (Vector3.Dot(bevelNormal, Vector3.back + inward) < 0) bevelNormal = -bevelNormal;
                if (i == 0) Quad(kit, frame, P(f, i, zf), P(f, j, zf), P(c, j, zc), P(c, i, zc), bevelNormal);
                else darkBevels.Add((P(f, i, zf), P(f, j, zf), P(c, j, zc), P(c, i, zc), bevelNormal));
                var outward = Vector3.Cross(P(o, j, zf) - P(o, i, zf), Vector3.forward).normalized;
                if (Vector3.Dot(outward, (P(o, i, zf) + P(o, j, zf)) / 2) < 0) outward = -outward;
                Quad(kit, frame, P(o, i, zf), P(o, j, zf), P(o, j, 0), P(o, i, 0), outward);
            }
            Quad(kit, field, P(c, 0, zc), P(c, 1, zc), P(c, 2, zc), P(c, 3, zc), Vector3.back);
            foreach (var q in darkBevels) Quad(kit, inner, q.a, q.b, q.c, q.d, q.n);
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

        /// <summary>Mesh'in alt mesh sırasıyla malzeme anahtarları (<c>materials.room.e2.*</c>; Ek 4 · E4 adım 10'dan üçüncüsü <c>materials.room.e4.cevizIc</c>).</summary>
        public static string[] BoardSlotKeys() => BoardKit(Tokens()).Materials.ToArray();

        /// <summary>Yalnız pano gövdesinin mesh'ini tokendan yeniden kaydeder (<see cref="Build"/> bütün kökü yeniden yazar).</summary>
        public static string SaveBoardMesh() => SaveMesh(BoardKit(Tokens()), BoardMesh);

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
                // SaveMeshAsset'in notu (E3 11c): CopySerialized yüklü mesh'in çizim tamponlarını yenilemez; köşeleri yeniden atamak yükler
                if (old.isReadable) old.vertices = old.vertices;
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
        /// <summary>Borunun, flanşın ve milin malzemesinin kaynağı: K9 duvar borusunun malzemesi (salt okunur; K9 GLB setinin).</summary>
        public const string CornerPipeSourceMaterialPath = Rev6Paths.Ek4AssetsDir + "/Oda/K9/Materials/e4k9_MAT29_boru.mat";
        /// <summary>Ek 4 · E4 adım 12ab (SORU-3-B kalanı, seçenek (ii)): borunun, flanşın ve milin malzemesi; kaynağın
        /// (<see cref="CornerPipeSourceMaterialPath"/>) oda kopyası, yalnız taban rengi <c>layout3d.cornerPipe.pipeMaterial.color</c>
        /// (<see cref="BuildCornerPipeMaterial"/>).</summary>
        public const string CornerPipeMaterialPath = CornerPipeDir + "/e4k8_kose_boru.mat";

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
                   mesh.bounds.max.ToString("F4") + " · " + Path.GetFileName(CornerPipeRedMaterialPath) + (made ? " (kuruldu)" : " (güncellendi)") +
                   " · " + BuildCornerPipeMaterial(t);
        }

        /// <summary>Ek 4 · E4 adım 12ab: borunun malzemesi (<see cref="CornerPipeMaterialPath"/>). Kaynağın
        /// (<see cref="CornerPipeSourceMaterialPath"/>) bütün özellikleri kopyalanır (shader, metal, pürüzsüzlük, örtme haritası ve gücü),
        /// üstüne yalnız taban rengi <c>layout3d.cornerPipe.pipeMaterial.color</c> yazılır; varsa üstüne yazılır, GUID korunur.</summary>
        public static string BuildCornerPipeMaterial(JObject t = null)
        {
            t ??= Tokens();
            var src = AssetDatabase.LoadAssetAtPath<Material>(CornerPipeSourceMaterialPath);
            if (src == null) throw new InvalidOperationException("Köşe borusunun kaynak malzemesi yok: " + CornerPipeSourceMaterialPath);
            ColorUtility.TryParseHtmlString((string)At(t, "layout3d.cornerPipe.pipeMaterial.color"), out var tint);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(CornerPipeMaterialPath);
            bool made = mat == null;
            if (made) mat = new Material(src) { name = Path.GetFileNameWithoutExtension(CornerPipeMaterialPath) };
            else { mat.shader = src.shader; mat.CopyPropertiesFromMaterial(src); }
            mat.SetColor("_BaseColor", tint);
            mat.SetColor("_Color", tint);
            if (made) AssetDatabase.CreateAsset(mat, CornerPipeMaterialPath);
            else { EditorUtility.SetDirty(mat); AssetDatabase.SaveAssetIfDirty(mat); }
            return Path.GetFileName(CornerPipeMaterialPath) + (made ? " (kuruldu)" : " (güncellendi)");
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
        /// <para>
        /// Sayaç rayı (22 Aralık 2026): CounterRack modeli değişti (FON kalktı, beş sayaç; alt ağlar 0 bakelite, 1 brassDark, 2 brass,
        /// 3 counterFraction). Ad şeridi ve vida modelde yok, <c>emptySlots</c> boş: kopyadan yalnız <c>splitSlots</c> (counterFraction) çıkar.
        /// Listeye artık olmayan bir malzeme adı yazılırsa (<c>plate</c>, <c>brassWorn</c>) kurulum "yuvaları bulunamadı" diye durur.
        /// </para>
        /// </summary>
        public static string SaveCounterRackBody(JObject t = null)
        {
            var mesh = SaveMeshAsset(BuildCounterRackBody(t, out string log), CounterRackBodyMesh);
            return log + " · sınır " + mesh.bounds.size.ToString("F4");
        }

        /// <summary><see cref="SaveCounterRackBody"/>'nin mesh'i, kaydedilmeden (karşılaştırma için; çağıran yok eder). Boş yuvalar
        /// <c>emptySlots</c> (silinen parçalar) ve <c>splitSlots</c> (<see cref="SaveCounterRackSplit"/>'in ayrı mesh'ine taşınan parçalar).</summary>
        public static Mesh BuildCounterRackBody(JObject t, out string log)
        {
            t ??= Tokens();
            var (src, mats) = CounterRackSource();
            var emptyNames = At(t, "layout3d.counterBank.bodyMesh.emptySlots").Select(x => (string)x)
                .Concat(At(t, "layout3d.counterBank.bodyMesh.splitSlots").Select(x => (string)x)).ToArray();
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
            // uv kanalları kaynağın boyutunda (Rev3 gövdesi uv0 × 2). E3 plaka'nın varlığı uv0 × 4 ile kaydedilmişti; Ek 4 · E4 adım 10 R0'da
            // × 2'ye döndü ve K1/K23 yeniden ölçüldü (adim_10.md; E3 crtmesh günlüğünün açık işi).
            var mesh = SubsetMesh(src, tris, CounterRackBodyMesh);
            log = CounterRackBodyMesh + ": " + (src.triangles.Length / 3 - removed) + "△ (" + string.Join(", ", drop.OrderBy(s => s).Select(s => mats[s].name + " " + src.GetTriangles(s).Length / 3 + "△")) +
                  " çıkarıldı) · köşe " + src.vertexCount + " → " + mesh.vertexCount + " · alt mesh " + mesh.subMeshCount;
            return mesh;
        }

        public static Mesh LoadCounterRackBody() => AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/" + CounterRackBodyMesh + ".asset");

        /// <summary>CounterRack.prefab Body'sinin Rev3 mesh'i ve malzeme yuvaları (prefab değişmez).</summary>
        static (Mesh src, Material[] mats) CounterRackSource()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CounterRackPrefab) ?? throw new InvalidOperationException("prefab yok: " + CounterRackPrefab);
            var body = prefab.transform.Find("Body");
            return (body.GetComponent<MeshFilter>().sharedMesh, body.GetComponent<MeshRenderer>().sharedMaterials);
        }

        public const string CounterRackSplitMesh = "e4_sayac_rafi_kesir";

        /// <summary>
        /// Ek 4 · E4 adım 10 düzeltmesi (doğrulayıcının bulgusu: R8'in kapsamlı dolgusu <c>lights.rackFill</c> Light Layer 1'i taşıyan Body'nin
        /// her alt mesh'ini aydınlatıyordu; ERZAK'ın "/60" karosunun zemini L* 40,5 → 56,7, yazıyla karşıtlığı 25,8 → 10,3): Body'nin
        /// <c>layout3d.counterBank.bodyMesh.splitSlots</c>'taki alt mesh'leri (bugün counterFraction; sayaç rayından beri beş pencerenin
        /// arkasını dolduran koyu levha, 10 üçgen; önce üç sayacın kesir karosuydu) ayrı mesh
        /// <c>e4_sayac_rafi_kesir</c>'e alınır. Alt mesh sırası splitSlots'unki; köşeler kaynağın konumu, normali ve uv'si (uv0 × 2), yerel
        /// uzay Body'ninki. DeskGame'de Body'nin birim dönüşümlü çocuğu <c>splitObject</c> bu mesh'i aynı malzemeyle, yalnız Default katmanında
        /// çizer (gövdede o yuvalar <see cref="BuildCounterRackBody"/> ile boş); öbür pozlarda görünüş aynı.
        /// </summary>
        public static string SaveCounterRackSplit(JObject t = null)
        {
            var mesh = SaveMeshAsset(BuildCounterRackSplit(t, out string log), CounterRackSplitMesh);
            return log + " · sınır " + mesh.bounds.center.ToString("F4") + " ± " + mesh.bounds.extents.ToString("F4");
        }

        /// <summary><see cref="SaveCounterRackSplit"/>'in mesh'i, kaydedilmeden (çağıran yok eder).</summary>
        public static Mesh BuildCounterRackSplit(JObject t, out string log)
        {
            t ??= Tokens();
            var (src, mats) = CounterRackSource();
            var names = At(t, "layout3d.counterBank.bodyMesh.splitSlots").Select(x => (string)x).ToArray();
            var tris = new List<int[]>();
            foreach (var n in names)
            {
                int s = Array.FindIndex(mats, m => m != null && m.name == n);
                if (s < 0 || s >= src.subMeshCount) throw new InvalidOperationException("CounterRack Body yuvası bulunamadı: " + n);
                tris.Add(src.GetTriangles(s));
            }
            var mesh = SubsetMesh(src, tris, CounterRackSplitMesh);
            log = CounterRackSplitMesh + ": " + string.Join(", ", names.Select((n, i) => n + " " + tris[i].Length / 3 + "△")) + " · köşe " + mesh.vertexCount + " · alt mesh " + mesh.subMeshCount;
            return mesh;
        }

        public static Mesh LoadCounterRackSplit() => AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/" + CounterRackSplitMesh + ".asset");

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

        // ------------------------------------------------------------------ BELGE levhasının dolgu çerezi (Ek 4 · E4 6g düzeltmesi)

        /// <summary>BELGE levhası dolgusunun çerezi (<c>lights.belgeFill.cookie</c>).</summary>
        public static string BelgeCookiePath(JObject t = null) => CookieDir + "/" + (string)At(t ?? Tokens(), "lights.belgeFill.cookie") + ".png";

        /// <summary>BELGE levhası dolgusunun çekmece yerelindeki dönüşü: <c>drawerLocalPos</c>'tan <c>drawerLocalTarget</c>'a bakar, yukarı +y
        /// (kök yalnız yaw'lı ve düzgün ölçekli: yerel dönüş yeter).</summary>
        public static Quaternion BelgeFillLocalRotation(JObject t = null)
        {
            t ??= Tokens();
            return Quaternion.LookRotation(V3(t, "lights.belgeFill.drawerLocalTarget") - V3(t, "lights.belgeFill.drawerLocalPos"), Vector3.up);
        }

        /// <summary>Levha yüzünün (paylı) dört köşesi ışık uzayında tanjant olarak: (x/z, y/z); saat yönünün tersine (u sağ, v yukarı).
        /// Hepsi çekmece yerelinde: düzgün ölçek tanjantları değiştirmez.</summary>
        static Vector2[] BelgeCornerTangents(JObject t)
        {
            var c = V3(t, "lights.belgeFill.plateLocalCenter");
            var size = At(t, "lights.belgeFill.plateSizeM");
            float m = (float)At(t, "lights.belgeFill.marginM");
            float hw = F(size, 0) / 2f + m, hh = F(size, 1) / 2f + m;
            var pos = V3(t, "lights.belgeFill.drawerLocalPos");
            var inv = Quaternion.Inverse(BelgeFillLocalRotation(t));
            var local = new[] { c + new Vector3(-hw, -hh, 0), c + new Vector3(hw, -hh, 0), c + new Vector3(hw, hh, 0), c + new Vector3(-hw, hh, 0) };
            var q = local.Select(w => { var l = inv * (w - pos); return new Vector2(l.x / l.z, l.y / l.z); }).ToArray();
            float area = 0;
            for (int k = 0; k < 4; k++) area += q[k].x * q[(k + 1) % 4].y - q[(k + 1) % 4].x * q[k].y;
            if (area < 0) Array.Reverse(q);
            return q;
        }

        static float BelgeHalfTan(JObject t) => BelgeCornerTangents(t).Max(p => Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y))) * (float)At(t, "lights.belgeFill.spotScale");

        /// <summary>Unity spot açısı (tam koni, derece): çerezin kare dokusu bu koniyi kaplar.</summary>
        public static float BelgeFillSpotAngle(JObject t = null) => 2f * Mathf.Atan(BelgeHalfTan(t ?? Tokens())) * Mathf.Rad2Deg;

        /// <summary>İç koni (derece): dörtgenin en uzak köşesi + %2 (çerez kenarı koninin yumuşak düşüşüne girmesin).</summary>
        public static float BelgeFillInnerSpotAngle(JObject t = null)
        {
            t ??= Tokens();
            float r = BelgeCornerTangents(t).Max(p => p.magnitude) * 1.02f;
            return Mathf.Min(2f * Mathf.Atan(r) * Mathf.Rad2Deg, BelgeFillSpotAngle(t) - 0.5f);
        }

        /// <summary>
        /// Ek 4 · E4 6g düzeltmesi (adım 6 denetiminin 1. bulgusu): BELGE levhası dolgusunun çerezi (<see cref="BuildCookie"/>'nin aynısı): levha
        /// yüzünün ışıktan görünen dörtgeni, <c>marginM</c> payı ve <c>softM</c> yumuşak kenarla; 512², gri RGB, doğrusal, Clamp. İdempotent.
        /// </summary>
        public static string BuildBelgeCookie(JObject t = null)
        {
            t ??= Tokens();
            Directory.CreateDirectory(CookieDir);
            var quad = BelgeCornerTangents(t);
            float half = BelgeHalfTan(t);
            var pos = V3(t, "lights.belgeFill.drawerLocalPos");
            float dist = Vector3.Distance(pos, V3(t, "lights.belgeFill.plateLocalCenter"));
            float soft = Mathf.Max(1e-4f, (float)At(t, "lights.belgeFill.softM") / dist);
            int n = CookieSize;
            var px = new Color32[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    var p = new Vector2(((i + 0.5f) / n * 2 - 1) * half, ((j + 0.5f) / n * 2 - 1) * half);
                    float inside = float.MaxValue;
                    for (int k = 0; k < 4; k++)
                    {
                        var a = quad[k]; var b = quad[(k + 1) % 4];
                        var e = (b - a).normalized;
                        inside = Mathf.Min(inside, Vector2.Dot(p - a, new Vector2(-e.y, e.x)));
                    }
                    float v = Mathf.Clamp01((inside + soft / 2) / soft);
                    v = v * v * (3 - 2 * v);
                    byte g = (byte)Mathf.RoundToInt(v * 255);
                    px[j * n + i] = new Color32(g, g, g, 255);
                }
            var tex = new Texture2D(n, n, TextureFormat.RGB24, false, true);
            tex.SetPixels32(px);
            tex.Apply();
            var png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            string path = BelgeCookiePath(t);
            bool same = File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(png);
            if (!same) { File.WriteAllBytes(path, png); AssetDatabase.ImportAsset(path); }
            ConfigureCookie(path);
            return Path.GetFileName(path) + (same ? " (değişmedi)" : " (yazıldı)") + " · koni " + BelgeFillSpotAngle(t).ToString("0.00") + "° / iç " +
                   BelgeFillInnerSpotAngle(t).ToString("0.00") + "° · köşeler (tan) " + string.Join(" ", quad.Select(q => "(" + q.x.ToString("0.000") + "; " + q.y.ToString("0.000") + ")")) +
                   " · yumuşak " + soft.ToString("0.0000");
        }

        public static Texture2D LoadBelgeCookie() => AssetDatabase.LoadAssetAtPath<Texture2D>(BelgeCookiePath());
        // ------------------------------------------------------------------ K4 panosunun gövdesi ve kopyaları (Ek 4 · E3 11a, E4 8e)

        public const string K4InsertsMesh = "e3_pano_ekleri_11a", K4BookBodyMesh = "e3_k4_defter_govde";
        const string RecipeBookPrefab = "Assets/Corrigible/Desk/Prefabs/Rev3/board/RecipeBook.prefab";
        const string InsertsSource = "Assets/Corrigible/Desk/Art/Rev6/SceneMeshes/Board/PlanningBoardInserts6_SM.asset";
        const string K4 = "board.k4.";

        /// <summary>Ek 4 · E4 8e: K4 panosunun ince profilli gövdesi (token <c>board.k4.frame.mesh</c>).</summary>
        public const string K4BoardMesh = "e4_k4_pano_govde";

        /// <summary>
        /// Ek 4 · E4 8e (§15 cevap 8, Ek4-S83; k4.md §3): <see cref="K4BoardMesh"/>'i kurar ve kaydeder. Alt mesh sırası
        /// <see cref="K4BoardSlotKeys"/> (<c>materials.room.e4</c> anahtarları: 0 çerçeve, 1 mantar).
        /// </summary>
        public static string SaveBoardK4Frame(JObject t = null)
        {
            t ??= Tokens();
            var kit = K4BoardFrameKit(t);
            var mesh = SaveMeshAsset(kit.Build(K4BoardMesh), K4BoardMesh);
            return K4BoardMesh + ": " + kit.TriangleCount + "△ · alt mesh " + string.Join(", ", kit.Materials) + " · sınır " + mesh.bounds.size.ToString("F4");
        }

        /// <summary>Gövdenin alt mesh sırasıyla malzeme anahtarları (<c>materials.room.e4.*</c>).</summary>
        public static string[] K4BoardSlotKeys() => K4BoardFrameKit(Tokens()).Materials.ToArray();

        /// <summary>
        /// Model yerelinden (PlanningBoard kökü; ön −z) <c>SM_Board (1)</c>'in mesh uzayına: <c>board.k4.frame</c>'in smBoardLocalPos,
        /// smBoardEulerY ve smBoardScale'iyle kurulan dönüşümün tersi.
        /// </summary>
        public static Matrix4x4 K4BoardModelToMesh(JObject t = null)
        {
            t ??= Tokens();
            return Matrix4x4.TRS(V3(t, K4 + "frame.smBoardLocalPos"), Quaternion.Euler(0, N(t, K4 + "frame.smBoardEulerY"), 0), V3(t, K4 + "frame.smBoardScale")).inverse;
        }

        /// <summary>Çerçevenin dört bandı bir haritada alt alta: 0 alt, 1 sağ, 2 üst, 3 sol. Bandın boyunca u (soldan sağa, alttan üste), kesitinde v
        /// (0 dış kenar, 1 mantarın kenarı); satırın altında ve üstünde <see cref="K4FrameStripPad"/> boşluk.</summary>
        public const float K4FrameStripPad = 0.125f;
        public static Vector2 K4FrameStripUv(int band, float along, float across) =>
            new Vector2(along, (band + K4FrameStripPad + across * (1 - 2 * K4FrameStripPad)) / 4f);

        /// <summary>Çerçevenin dış kutusu ve mantarın dikdörtgeni (model yereli, metre).</summary>
        public static (Rect outer, Rect cork) K4FrameRects(JObject t = null)
        {
            t ??= Tokens();
            var c = At(t, K4 + "frame.accessCenter"); var s = At(t, K4 + "frame.accessSizeM"); var band = At(t, K4 + "frame.bandMm");
            var o = Rect.MinMaxRect(F(c, 0) - F(s, 0) / 2, F(c, 1) - F(s, 1) / 2, F(c, 0) + F(s, 0) / 2, F(c, 1) + F(s, 1) / 2);
            return (o, Shrink(o, F(band, 0) / 1000f, F(band, 1) / 1000f, F(band, 2) / 1000f, F(band, 3) / 1000f));
        }

        /// <summary>
        /// İnce profil (model yerelinde kurulur, mesh uzayına taşınır): dış kutu <c>accessCenter</c> ± <c>accessSizeM</c>/2; bantlar
        /// <c>bandMm</c> (sol, sağ, üst, alt). Çerçevenin ön yüzü FaceZ − <c>raiseMm</c>; iç pah (<c>bevelMm</c>) ön yüzün iç kenarından mantarın
        /// kenarına (FaceZ) iner, dış pah (<c>outerBevelMm</c>, 45°) dış kutuya, dış yanlar <c>backZ</c>'ye. Mantar FaceZ'de tek dörtgen; UV eski
        /// SM_Board LOD0'ın mantar dikdörtgeni (<c>corkUv</c>) iç kenara gerilir. Normaller mesh uzayına ters-devrikle (ölçek eş değil).
        /// Ek 5 · Ek5-F9c: çerçevenin UV0'ı bant şeridi (<see cref="K4FrameStripUv"/>; kesiti taşıyan pay haritası panonun boş ortasını taşımaz), pahların
        /// normali ön yüzünki (kesitin ışığı haritada; gerçek pah K4'te bir piksellik koyu ve parlak çizgi bırakıyordu, tasarımda yok).
        /// </summary>
        static Rev6MeshKit K4BoardFrameKit(JObject t)
        {
            string fr = K4 + "frame.";
            var c = At(t, fr + "accessCenter"); var s = At(t, fr + "accessSizeM"); var band = At(t, fr + "bandMm"); var uv = At(t, fr + "corkUv");
            float bevel = N(t, fr + "bevelMm") / 1000f, ob = N(t, fr + "outerBevelMm") / 1000f, raise = N(t, fr + "raiseMm") / 1000f, back = N(t, fr + "backZ");
            var m = K4BoardModelToMesh(t);
            var nm = m.inverse.transpose;
            var o = Rect.MinMaxRect(F(c, 0) - F(s, 0) / 2, F(c, 1) - F(s, 1) / 2, F(c, 0) + F(s, 0) / 2, F(c, 1) + F(s, 1) / 2);
            float bl = F(band, 0) / 1000f, br = F(band, 1) / 1000f, bt = F(band, 2) / 1000f, bb = F(band, 3) / 1000f;
            var fo = Shrink(o, ob, ob, ob, ob);                                   // ön yüzün dış kenarı
            var fi = Shrink(o, bl - bevel, br - bevel, bt - bevel, bb - bevel);   // ön yüzün iç kenarı
            var ci = Shrink(o, bl, br, bt, bb);                                   // mantarın kenarı
            float zc = BoardLayout.FaceZ, zf = zc - raise, zo = zf + ob;
            var kit = new Rev6MeshKit();
            const string frame = "k4Cerceve", cork = "k4Pano";
            Vector3 P(Rect r, int i, float z) => new Vector3(i == 0 || i == 3 ? r.xMin : r.xMax, i < 2 ? r.yMin : r.yMax, z);
            Vector2 Cuv(Vector3 p) => new Vector2(Mathf.LerpUnclamped(F(uv, 0), F(uv, 2), (p.x - ci.xMin) / ci.width), Mathf.LerpUnclamped(F(uv, 1), F(uv, 3), (p.y - ci.yMin) / ci.height));
            void Q(string mat, Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector3 normal, int strip = -1)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, cc - a), normal) < 0) (b, d) = (d, b);
                Vector2 U(Vector3 p) => strip < 0 ? Cuv(p) : K4FrameStripUv(strip, strip % 2 == 0 ? Mathf.InverseLerp(o.xMin, o.xMax, p.x) : Mathf.InverseLerp(o.yMin, o.yMax, p.y),
                    strip == 0 ? Mathf.InverseLerp(o.yMin, ci.yMin, p.y) : strip == 1 ? Mathf.InverseLerp(o.xMax, ci.xMax, p.x) : strip == 2 ? Mathf.InverseLerp(o.yMax, ci.yMax, p.y) : Mathf.InverseLerp(o.xMin, ci.xMin, p.x));
                kit.Quad(mat, Matrix4x4.identity, m.MultiplyPoint3x4(a), m.MultiplyPoint3x4(b), m.MultiplyPoint3x4(cc), m.MultiplyPoint3x4(d),
                    nm.MultiplyVector(Mathf.Abs(normal.z) > 0.1f ? Vector3.back : normal).normalized, U(a), U(b), U(cc), U(d));
            }
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                var mid = (P(o, i, 0) + P(o, j, 0)) / 2 - new Vector3(o.center.x, o.center.y, 0);
                var outward = Mathf.Abs(mid.x) > Mathf.Abs(mid.y) ? new Vector3(Mathf.Sign(mid.x), 0, 0) : new Vector3(0, Mathf.Sign(mid.y), 0);
                // ön yüz (yamuk), iç pah (mantara iner), dış pah (45°), dış yan
                Q(frame, P(fo, i, zf), P(fo, j, zf), P(fi, j, zf), P(fi, i, zf), Vector3.back, i);
                Q(frame, P(fi, i, zf), P(fi, j, zf), P(ci, j, zc), P(ci, i, zc), (Vector3.back * bevel - outward * raise).normalized, i);
                Q(frame, P(fo, i, zf), P(fo, j, zf), P(o, j, zo), P(o, i, zo), (Vector3.back + outward).normalized, i);
                Q(frame, P(o, i, zo), P(o, j, zo), P(o, j, back), P(o, i, back), outward, i);
            }
            Q(cork, P(ci, 0, zc), P(ci, 1, zc), P(ci, 2, zc), P(ci, 3, zc), Vector3.back);
            return kit;
        }

        /// <summary>K4 panosunun Rev3 / Rev6 mesh'lerinden türeyen iki kopyası: <see cref="K4InsertsMesh"/> ve <see cref="K4BookBodyMesh"/>. İdempotent
        /// (var olan varlığın üstüne yazar, GUID korunur).</summary>
        public static string SaveBoardK4()
        {
            var inserts = SaveMeshAsset(BuildK4Inserts(out string il), K4InsertsMesh);
            var book = SaveMeshAsset(BuildBookBody(out string bl), K4BookBodyMesh);
            return il + " · sınır " + inserts.bounds.size.ToString("F4") + "\n" + bl + " · sınır " + book.bounds.size.ToString("F4");
        }

        static float N(JObject t, string path) => (float)At(t, path);

        const string HurdaK = K4 + "hurda.";

        /// <summary>HURDA gövdesinin kutusu (model yereli): x0, x1, y0, y1, ön yüz z'si (küçük), arka yüz z'si.</summary>
        public static (float x0, float x1, float y0, float y1, float zf, float zb) HurdaBody(JObject t = null)
        {
            t ??= Tokens();
            var x = At(t, HurdaK + "body.x");
            var y = At(t, HurdaK + "body.y");
            var z = At(t, HurdaK + "body.z");
            return (F(x, 0), F(x, 1), F(y, 0), F(y, 1), F(z, 0), F(z, 1));
        }

        /// <summary>HURDA kapağının menteşesi (model yereli): gövdenin arka üst kenarının ortası (HurdaLid'in yeri ve PartDriver.pivotLocal'ı).</summary>
        public static Vector3 HurdaLidPivot(JObject t = null)
        {
            var (x0, x1, _, y1, _, zb) = HurdaBody(t);
            return new Vector3((x0 + x1) / 2f, y1, zb);
        }

        /// <summary>11.11: Rev3 defter gövdesinin (<c>RecipeBook.prefab</c> Body) ipsiz kopyası: <c>rp_rope</c> yuvası boş (Ek5-F9b'den beri
        /// defterin ipi yok); alt mesh sayısı ve sırası aynı. Rev3 OBJ'si ve prefab değişmez; DeskGame'deki örneğin MeshFilter'ı bunu gösterir.</summary>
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
        /// Eski "Pano ekleri"nin (PlanningBoardInserts6_SM; Rev6 A3) 11a'da yerini yeni giysiye bırakan parçaları çıkarılmış kopyası: alt mesh 0
        /// (slate, kara tahta) ve 1 (woodRaw, tahta pervazı) boş; brass ve steelBare'de beş uzman/üretim cebinin ve BOŞTA'nın pirinç bantları ve
        /// perçinleri çıkar. Ek 4 · E3 11b: form kâğıdı (alt mesh 2), iş emri ve dosya bantları, depo bantları ve kit sayaç plakaları da çıkar (alt
        /// mesh 2, 4 ve 5 boş). Ek 4 · E3 11c: hurda gövdesi (galv, alt mesh 3) de çıkar; bütün alt
        /// mesh'ler boş (nesne ve malzeme dizisi yerinde kalır; HURDA e5_k4_hurda'da). Kaynak varlık değişmez.
        /// Bölge eski mm'de (Rev6 A3 kökeni: x = (yerel x + 0,580) · 1000, y = (1,593 − yerel y) · 1000). Varlığın adı (GUID) 11a'daki gibi.
        /// </summary>
        public static Mesh BuildK4Inserts(out string log)
        {
            var src = AssetDatabase.LoadAssetAtPath<Mesh>(InsertsSource) ?? throw new InvalidOperationException("mesh yok: " + InsertsSource);
            var tris = new List<int[]>();
            int removed = 0;
            // Ek 4 · E3 11b: 0–2 (kara tahta, pervaz, form kâğıdı) ve 4–5 (pirinç bantlar, plakalar, perçinler) boş; 11c: 3 (galv, eski hurda gövdesi)
            // de boş: HURDA cephane kutusu kendi mesh'inde (e5_k4_hurda). Alt mesh sayısı aynı (örneğin malzeme dizisi geçerli kalır).
            for (int s = 0; s < src.subMeshCount; s++) { removed += src.GetTriangles(s).Length / 3; tris.Add(new int[0]); }
            var mesh = SubsetMesh(src, tris, K4InsertsMesh);
            log = K4InsertsMesh + ": " + (src.triangles.Length / 3 - removed) + "△ (" + removed + " çıkarıldı) · köşe " + src.vertexCount + " → " + mesh.vertexCount +
                  " · alt mesh " + mesh.subMeshCount;
            return mesh;
        }
    }
}
