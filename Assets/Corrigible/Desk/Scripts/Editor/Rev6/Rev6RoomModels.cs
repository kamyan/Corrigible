using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.EditorTools.Rev6
{
    /// <summary>
    /// Rev6 Aşama 3 · odanın kendi modelleri (3.15, 3.16): belge çekmecesi DocDrawer6 (zeytin boyalı çelik çerçeve, BELGE emaye
    /// levhası, çıplak çelik tabla, ön dudak ve kulp, çerçevenin sol üstünde ayrı tabanlı kafesli lamba, sağında bakalit şalter kutusu
    /// ve kırmızı topuzlu kol) ve iki yuvalı ceviz damga rafı StampRack2 (KABUL mavi lastik, GERİ ÇEVİR siyah lastik, iki krem levha).
    /// Ölçüler Docs/UI_Rev6 TABLOLAR.md (Durum-oda) ve K8-amber / K8-yeşil / K8A karelerinden. Mesh'ler <c>Art/Rev6/SceneMeshes/Room</c>,
    /// malzemeler <c>Art/Rev6/Materials</c> (<c>m6r_</c> öneki), prefab'lar <c>Prefabs/Rev6/oda</c> altına yazılır. Sahne kurmaz:
    /// hareketli parçalar (tabla, ön dudak, kulp, lamba camı, kol) sahnedeki var olan nesnelere tek seferlik script'le takılır,
    /// böylece sahnedeki <c>[SerializeField]</c> bağları korunur. İdempotent: var olan asset'in üzerine yazar.
    /// <para>
    /// Eksen (çekmecenin kökü duvar yüzünde): yerel +x ekranda sağ (tezgâha doğru), +y yukarı, −z duvardan odaya.
    /// </para>
    /// </summary>
    public static class Rev6RoomModels
    {
        public const string MeshDir = "Assets/Corrigible/Desk/Art/Rev6/SceneMeshes/Room";
        public static string MatDir => Rev6MenuModels.MatDir;
        public const string PrefabDir = "Assets/Corrigible/Desk/Prefabs/Rev6/oda";
        public const string DrawerPrefab = PrefabDir + "/DocDrawer6.prefab";
        public const string RackPrefab = PrefabDir + "/StampRack2.prefab";
        /// <summary>Işıklı TMP malzemesi (sahnedeki plaka yazıları; Rev3AdmissionSceneTests.Plates_DeskLocText_TrEn kuralı).</summary>
        public const string LitTextMat = "Assets/Corrigible/Desk/Art/Siginak/Materials/Text/CP-Bold SDF URP Lit.mat";
        const string Fonts = "Assets/Corrigible/Desk/Resources/Fonts & Materials/";

        // ------------------------------------------------------------------ DocDrawer6 ölçüleri (metre; kök duvar yüzünde)

        public const float FrameW = 0.468f, FrameH = 0.195f, FrameD = 0.052f, Rail = 0.022f;
        public const float TrayW = 0.377f, TrayDepth = 0.364f, TrayFront = -0.050f, TrayFloorTop = -0.072f, LipH = 0.045f;
        /// <summary>Tablanın orta noktası (z) ve duvar içindeki tünelin derinliği (tabla dinlenmede sığsın).</summary>
        public const float TrayMidZ = TrayFront + TrayDepth / 2f, TunnelDepth = TrayFront + TrayDepth + 0.006f;
        public const float LampDia = 0.057f;
        public static readonly Vector3 LampAt = new(-0.146f, 0.170f, 0f);
        /// <summary>Lamba camının kökü: lamba tabanının önü (çekmece yerelinde).</summary>
        public static readonly Vector3 LampGlassAt = LampAt + new Vector3(0f, 0f, -0.030f);
        public static readonly Vector3 SwitchAt = new(0.278f, 0.010f, 0f);
        public const float SwitchBoxW = 0.078f, SwitchBoxH = 0.140f, SwitchBoxD = 0.050f;
        public const float LeverLen = 0.156f, KnobDia = 0.049f;
        /// <summary>Kolun pivotu, şalter yerelinde.</summary>
        public static readonly Vector3 LeverPivot = new(0f, 0.035f, -0.050f);
        public const float PlateY = 0.0485f, PlateH = 0.050f, PlateW = 0.404f;
        /// <summary>Çekmecenin sağ ucu (şalter kutusunun sağ kenarı) ve sol ucu (çerçeve), kök yerelinde x.</summary>
        public const float RightEdge = 0.278f + SwitchBoxW / 2f, LeftEdge = -FrameW / 2f;
        /// <summary>Ön dudağın çarpıştırıcısı (Tabla yerelinde): açıkken tabladaki kâğıdın tıkını örtmez (üst kenar y −0,028).</summary>
        public static readonly Vector3 LipHitCenter = new(0f, -0.053f, -0.050f), LipHitSize = new(TrayW, 0.05f, 0.02f);
        /// <summary>Şalterin çarpıştırıcısı (şalter yerelinde): kutu ve kolun +40…−40 arası süpürdüğü alan (topuz dahil).</summary>
        public static readonly Vector3 SwitchHitCenter = new(0f, 0.035f, -0.100f), SwitchHitSize = new(0.09f, 0.27f, 0.22f);

        static readonly Vector3 Out = Vector3.back;   // duvardan odaya (yerel −z)

        // ------------------------------------------------------------------ StampRack2 ölçüleri

        public const float RackW = 0.200f, RackH = 0.050f, RackD = 0.075f;
        public static readonly Vector3 AdmitSlot = new(-0.05f, 0.0515f, 0f), RejectSlot = new(0.05f, 0.0515f, 0f);
        const float RackPlateZ = -0.0378f;

        [MenuItem("Corrigible/Rev6/Oda modellerini üret")]
        static void Menu() => Debug.Log("[Rev6] " + BuildAll());

        /// <summary>Malzemeler, mesh'ler ve iki prefab (var olanın üzerine yazar). Dönen dizgi üçgen sayılarını özetler.</summary>
        public static string BuildAll()
        {
            foreach (var d in new[] { MeshDir, MatDir, PrefabDir }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
            var mats = Materials();
            var log = new List<string>();
            foreach (var kv in Builders) log.Add(Save(kv.Value(), kv.Key));
            foreach (var m in mats.Values) AssetDatabase.SaveAssetIfDirty(m);
            log.Add(BuildDrawerPrefab());
            log.Add(BuildRackPrefab());
            return string.Join("; ", log) + " · malzeme " + mats.Count + " · DocDrawer6 toplam " + DrawerTriangles() + "△";
        }

        // ------------------------------------------------------------------ malzemeler

        static readonly (string name, string hex, float metal, float smooth)[] MatSpec =
        {
            ("m6r_olive", "#6A705A", 0.35f, 0.40f),
            ("m6r_oliveWorn", "#8C9280", 0.60f, 0.45f),
            ("m6r_oliveDark", "#30332B", 0.20f, 0.25f),
            ("m6r_steel", "#A3A6A2", 0.85f, 0.55f),
            ("m6r_enamel", "#E8E0CA", 0.00f, 0.70f),
            ("m6r_castIron", "#2C2A27", 0.40f, 0.30f),
            ("m6r_wire", "#4A4A46", 0.70f, 0.45f),
            ("m6r_bakelite", "#1C1A18", 0.00f, 0.60f),
            ("m6r_knobRed", "#8C1C12", 0.00f, 0.55f),
            ("m6r_docLampOff", "#3A2A12", 0.00f, 0.65f),
            ("m6r_docLampAmber", "#FFB060", 0.00f, 0.65f),
            ("m6r_docLampGreen", "#7FE08F", 0.00f, 0.65f),
            ("m6r_walnut", "#6E4A2C", 0.00f, 0.35f),
            ("m6r_rubberBlue", "#2C4C8E", 0.00f, 0.30f),
            ("m6r_rubberBlack", "#141312", 0.00f, 0.30f),
            ("m6r_plateCream", "#E2D8BD", 0.05f, 0.38f),
        };

        /// <summary>Tokendan okunan renkler (yedekler tokenla aynı): lamba üç durumu ve KABUL lastiği.</summary>
        static readonly Dictionary<string, string> TokenColour = new()
        {
            ["m6r_docLampOff"] = "admission.docDrawer.lamp.off",
            ["m6r_docLampAmber"] = "admission.docDrawer.lamp.amber",
            ["m6r_docLampGreen"] = "admission.docDrawer.lamp.green",
            ["m6r_rubberBlue"] = "admission.stampMarks.admit.color",
        };

        static SiginakTheme Theme => SiginakTheme.Active != null ? SiginakTheme.Active
            : AssetDatabase.LoadAssetAtPath<SiginakTheme>("Assets/Corrigible/Desk/Resources/SiginakTheme.asset");

        public static Dictionary<string, Material> Materials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var theme = Theme;
            var result = new Dictionary<string, Material>();
            foreach (var (name, hex, metal, smooth) in MatSpec)
            {
                string path = MatDir + "/" + name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
                ColorUtility.TryParseHtmlString(hex, out var c);
                if (TokenColour.TryGetValue(name, out var key) && theme != null && theme.TryGet(key, out var tc)) c = tc;
                if (m.shader != lit) m.shader = lit;
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Metallic", metal);
                m.SetFloat("_Smoothness", smooth);
                bool glow = name == "m6r_docLampAmber" || name == "m6r_docLampGreen";
                if (glow)
                {
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    m.SetColor("_EmissionColor", c * 3f);
                }
                else
                {
                    m.DisableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                    m.SetColor("_EmissionColor", Color.black);
                }
                EditorUtility.SetDirty(m);
                result[name] = m;
            }
            return result;
        }

        public static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/" + name + ".mat");

        // ------------------------------------------------------------------ mesh'ler

        /// <summary>Mesh kurucuları (ad → kurucu); sıra kayıt sırasıdır.</summary>
        static readonly Dictionary<string, System.Func<Rev6MeshKit>> Builders = new()
        {
            ["DocDrawer6Body_SM"] = DrawerBody,
            ["DocDrawer6LampHousing_SM"] = LampHousing,
            ["DocDrawer6LampGlass_SM"] = LampGlass,
            ["DocDrawer6Tray_SM"] = Tray,
            ["DocDrawer6Lip_SM"] = Lip,
            ["DocDrawer6Handle_SM"] = Handle,
            ["DocDrawer6SwitchBox_SM"] = SwitchBox,
            ["DocDrawer6Lever_SM"] = Lever,
            ["StampRack2_SM"] = Rack,
        };

        /// <summary>DocDrawer6'nın mesh'leri (üçgen sayısı testi ve raporu).</summary>
        public static readonly string[] DrawerMeshes =
        {
            "DocDrawer6Body_SM", "DocDrawer6LampHousing_SM", "DocDrawer6LampGlass_SM", "DocDrawer6Tray_SM", "DocDrawer6Lip_SM",
            "DocDrawer6Handle_SM", "DocDrawer6SwitchBox_SM", "DocDrawer6Lever_SM",
        };

        /// <summary>Bir mesh'in malzeme anahtarları (alt mesh sırasıyla); kurucuyu kaydetmeden çalıştırıp alır (deterministik).</summary>
        public static string[] SlotKeys(string name) => Builders.TryGetValue(name, out var build) ? build().Materials.ToArray() : new string[0];

        public static Material[] SlotMaterials(string name) => SlotKeys(name).Select(Mat).ToArray();

        public static Mesh LoadMesh(string name) => AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/" + name + ".asset");

        public static int DrawerTriangles()
        {
            int n = 0;
            foreach (var name in DrawerMeshes) { var m = LoadMesh(name); if (m != null) n += m.triangles.Length / 3; }
            return n;
        }

        static string Save(Rev6MeshKit kit, string name)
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
            }
            else AssetDatabase.CreateAsset(mesh, path);
            return $"{name} {mesh.triangles.Length / 3}△ [{string.Join(",", kit.Materials)}]";
        }

        /// <summary>
        /// Çerçeve (üst/alt ray, iki dikme; pahlı zeytin çelik, pahlar aşınmış), dört köşe vidası, BELGE levhasının gövdesi ve emaye ön
        /// yüzü, duvarın içindeki tünel (dört koyu sac) ve arka kör plaka. Çerçeve 468 × 195 mm, duvardan 52 mm taşar.
        /// </summary>
        static Rev6MeshKit DrawerBody()
        {
            var k = new Rev6MeshKit();
            float hw = FrameW / 2f, hh = FrameH / 2f, zc = -FrameD / 2f;
            // Raylar ve dikmeler: düz yüzler zeytin, pahlar aşınmış (iki katman: pahlı gövde + ön yüze aşınmış ince kenar şeritleri)
            k.BevelBox("m6r_olive", new Vector3(0, hh - Rail / 2f, zc), new Vector3(FrameW, Rail, FrameD), 0.003f);
            k.BevelBox("m6r_olive", new Vector3(0, -hh + Rail / 2f, zc), new Vector3(FrameW, Rail, FrameD), 0.003f);
            float postH = FrameH - 2 * Rail;
            k.BevelBox("m6r_olive", new Vector3(-hw + Rail / 2f, 0, zc), new Vector3(Rail, postH, FrameD), 0.003f);
            k.BevelBox("m6r_olive", new Vector3(hw - Rail / 2f, 0, zc), new Vector3(Rail, postH, FrameD), 0.003f);
            // Aşınmış ön kenar şeritleri (çerçevenin dış ön kenarında 2 mm)
            float fz = -FrameD - 0.0004f;
            k.Box("m6r_oliveWorn", new Vector3(0, hh - 0.001f, fz), new Vector3(FrameW - 0.004f, 0.002f, 0.0008f));
            k.Box("m6r_oliveWorn", new Vector3(0, -hh + 0.001f, fz), new Vector3(FrameW - 0.004f, 0.002f, 0.0008f));
            k.Box("m6r_oliveWorn", new Vector3(-hw + 0.001f, 0, fz), new Vector3(0.002f, FrameH - 0.004f, 0.0008f));
            k.Box("m6r_oliveWorn", new Vector3(hw - 0.001f, 0, fz), new Vector3(0.002f, FrameH - 0.004f, 0.0008f));
            // Köşe vidaları
            int i = 0;
            foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
                k.Screw("m6r_castIron", "m6r_oliveDark", new Vector3(sx * (hw - Rail / 2f), sy * (hh - Rail / 2f), -FrameD), Out, 0.004f, 25 + 41 * i++);
            // BELGE levhası: gövde ve emaye ön yüz (iç açıklığın üstünde)
            k.BevelBox("m6r_olive", new Vector3(0, PlateY, -0.049f), new Vector3(PlateW, 0.054f, 0.006f), 0.0015f);
            k.Panel("m6r_enamel", new Vector3(0, PlateY, -0.0525f), new Vector2(0.396f, 0.046f), Out, Vector3.right);
            // Duvarın içindeki tünel (iç açıklık ±0,212 × ±0,0755) ve arka kör plaka
            float ow = FrameW / 2f - Rail, oh = FrameH / 2f - Rail, d = TunnelDepth;
            k.Box("m6r_oliveDark", new Vector3(0, oh + 0.002f, d / 2f), new Vector3(2 * ow, 0.004f, d));
            k.Box("m6r_oliveDark", new Vector3(0, -oh - 0.002f, d / 2f), new Vector3(2 * ow, 0.004f, d));
            k.Box("m6r_oliveDark", new Vector3(-ow - 0.002f, 0, d / 2f), new Vector3(0.004f, 2 * oh, d));
            k.Box("m6r_oliveDark", new Vector3(ow + 0.002f, 0, d / 2f), new Vector3(0.004f, 2 * oh, d));
            k.Box("m6r_oliveDark", new Vector3(0, 0, d + 0.002f), new Vector3(2 * ow, 2 * oh, 0.004f));
            return k;
        }

        /// <summary>Kapalı çember yolu (yerel xy düzleminde, z sabit).</summary>
        static List<Vector3> Ring(float radius, float z, int segments)
        {
            var path = new List<Vector3>();
            for (int s = 0; s <= segments; s++)
            {
                float a = s / (float)segments * Mathf.PI * 2f;
                path.Add(new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, z));
            }
            return path;
        }

        /// <summary>
        /// Kafesli lambanın gövdesi (kök <see cref="LampAt"/>): 88 mm kare dökme taban, Ø 66 mm gövde, odaya bakan üç halka ve dört
        /// boylam teli. Cam ayrı mesh (<see cref="LampGlass"/>; Swap yuvası).
        /// </summary>
        static Rev6MeshKit LampHousing()
        {
            var k = new Rev6MeshKit();
            k.BevelBox("m6r_castIron", new Vector3(0, 0, -0.004f), new Vector3(0.088f, 0.088f, 0.008f), 0.002f);
            k.Cylinder("m6r_castIron", new Vector3(0, 0, -0.019f), 0.033f, 0.026f, 20, Quaternion.Euler(90, 0, 0));
            const float wire = 0.0016f;
            k.Tube("m6r_wire", Ring(0.032f, -0.034f, 16), wire, 4);
            k.Tube("m6r_wire", Ring(0.025f, -0.046f, 16), wire, 4);
            k.Tube("m6r_wire", Ring(0.015f, -0.055f, 12), wire, 4);
            for (int w = 0; w < 4; w++)
            {
                float a = (45f + 90f * w) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                k.Tube("m6r_wire", new List<Vector3>
                {
                    dir * 0.032f + new Vector3(0, 0, -0.030f), dir * 0.032f + new Vector3(0, 0, -0.034f), dir * 0.025f + new Vector3(0, 0, -0.046f),
                    dir * 0.015f + new Vector3(0, 0, -0.055f), dir * 0.004f + new Vector3(0, 0, -0.0585f),
                }, wire, 4);
            }
            return k;
        }

        /// <summary>Lamba camı (kök <see cref="LampGlassAt"/>): odaya bakan basık kubbe; tek alt mesh (Swap yuvası 0).</summary>
        static Rev6MeshKit LampGlass()
        {
            var k = new Rev6MeshKit();
            k.Dome("m6r_docLampOff", Vector3.zero, LampDia / 2f, Quaternion.FromToRotation(Vector3.up, Out), 14, 5, 0.8f);
            return k;
        }

        /// <summary>Çıplak çelik tabla (Tabla yerelinde, dinlenmede): taban, iki yan ve arka dudak.</summary>
        static Rev6MeshKit Tray()
        {
            var k = new Rev6MeshKit();
            k.Box("m6r_steel", new Vector3(0, TrayFloorTop - 0.0015f, TrayMidZ), new Vector3(TrayW, 0.003f, TrayDepth));
            foreach (float s in new[] { -1f, 1f })
                k.Box("m6r_steel", new Vector3(s * (TrayW / 2f - 0.0015f), TrayFloorTop + 0.0175f, TrayMidZ), new Vector3(0.003f, 0.035f, TrayDepth));
            k.Box("m6r_steel", new Vector3(0, TrayFloorTop + 0.0175f, TrayFront + TrayDepth - 0.0015f), new Vector3(TrayW, 0.035f, 0.003f));
            return k;
        }

        /// <summary>Tablanın ön dudağı (zeytin; Ön kapak'ın mesh'i, Tabla yerelinde).</summary>
        static Rev6MeshKit Lip()
        {
            var k = new Rev6MeshKit();
            k.BevelBox("m6r_olive", new Vector3(0, -0.053f, -0.047f), new Vector3(TrayW, LipH, 0.006f), 0.0015f);
            return k;
        }

        /// <summary>Kulp (Tabla yerelinde): Ø 8 mm × 150 mm çubuk ve dudağa inen iki ayak.</summary>
        static Rev6MeshKit Handle()
        {
            var k = new Rev6MeshKit();
            k.Cylinder("m6r_steel", new Vector3(0, -0.053f, -0.062f), 0.004f, 0.15f, 12, Quaternion.Euler(0, 0, 90));
            foreach (float s in new[] { -0.06f, 0.06f })
                k.Cylinder("m6r_steel", new Vector3(s, -0.053f, -0.056f), 0.0035f, 0.012f, 8, Quaternion.Euler(90, 0, 0));
            return k;
        }

        /// <summary>Şalter kutusu (şalter yerelinde, kök <see cref="SwitchAt"/>): bakalit gövde, kolun dökme göbeği, iki vida.</summary>
        static Rev6MeshKit SwitchBox()
        {
            var k = new Rev6MeshKit();
            k.BevelBox("m6r_bakelite", new Vector3(0, 0, -SwitchBoxD / 2f), new Vector3(SwitchBoxW, SwitchBoxH, SwitchBoxD), 0.004f);
            k.Cylinder("m6r_castIron", new Vector3(0, LeverPivot.y, -SwitchBoxD - 0.004f), 0.015f, 0.008f, 16, Quaternion.Euler(90, 0, 0));
            foreach (float s in new[] { -1f, 1f })
                k.Screw("m6r_castIron", "m6r_bakelite", new Vector3(0, s * 0.055f, -SwitchBoxD), Out, 0.0035f, 30 + s * 25);
            return k;
        }

        /// <summary>Kol (pivot orijinde, kol yerelinde): yerel −z boyunca Ø 12 mm çubuk, ucunda Ø 49 mm kırmızı topuz.</summary>
        static Rev6MeshKit Lever()
        {
            var k = new Rev6MeshKit();
            k.Cylinder("m6r_steel", new Vector3(0, 0, -LeverLen / 2f), 0.006f, LeverLen, 12, Quaternion.Euler(90, 0, 0));
            var knob = new Vector3(0, 0, -LeverLen);
            k.Dome("m6r_knobRed", knob, KnobDia / 2f, Quaternion.identity, 16, 6);
            k.Dome("m6r_knobRed", knob, KnobDia / 2f, Quaternion.Euler(180, 0, 0), 16, 6);
            return k;
        }

        /// <summary>
        /// İki yuvalı ceviz damga rafı (kök gövdenin alt orta noktası): gövde 200 × 50 × 75 mm, üstte iki lastik ped (KABUL mavi, GERİ
        /// ÇEVİR siyah), önde iki krem levha (yazılar prefab'da ayrı TMP).
        /// </summary>
        static Rev6MeshKit Rack()
        {
            var k = new Rev6MeshKit();
            k.BevelBox("m6r_walnut", new Vector3(0, RackH / 2f, 0), new Vector3(RackW, RackH, RackD), 0.004f);
            k.Box("m6r_rubberBlue", new Vector3(AdmitSlot.x, RackH + 0.001f, 0), new Vector3(0.060f, 0.002f, 0.060f));
            k.Box("m6r_rubberBlack", new Vector3(RejectSlot.x, RackH + 0.001f, 0), new Vector3(0.060f, 0.002f, 0.060f));
            k.Panel("m6r_plateCream", new Vector3(AdmitSlot.x, RackH / 2f, RackPlateZ), new Vector2(0.088f, 0.034f), Out, Vector3.right);
            k.Panel("m6r_plateCream", new Vector3(RejectSlot.x, RackH / 2f, RackPlateZ), new Vector2(0.088f, 0.034f), Out, Vector3.right);
            return k;
        }

        // ------------------------------------------------------------------ prefab'lar

        static GameObject MeshChild(string name, Transform parent, string mesh, Vector3 localPos, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = LoadMesh(mesh);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = SlotMaterials(mesh);
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static TextMeshPro PlateText(string name, Transform parent, string text, float capMm, Color colour, Vector3 at, Vector2 size, float spacing)
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Fonts + "CP-Bold SDF.asset");
            var t = Rev6MenuModels.WorldText(name, parent, text, "CP-Bold SDF", Rev3ModelImporter.FontSizeForCap(font, capMm), colour, at, size,
                TextAlignmentOptions.Center, spacing);
            var lit = AssetDatabase.LoadAssetAtPath<Material>(LitTextMat);
            if (lit != null) t.fontSharedMaterial = lit;
            return t;
        }

        static Color TokenOr(string key, string hex)
        {
            var theme = Theme;
            if (theme != null && theme.TryGet(key, out var c)) return c;
            return Rev6MenuModels.Hex(hex);
        }

        /// <summary>
        /// DocDrawer6.prefab: çekmecenin hareketsiz gövdesi (çerçeve, levha ve yazısı, lamba gövdesi, şalter kutusu). Çarpıştırıcı yok:
        /// tıklar sahnedeki Ön kapak ve Şalter hedeflerine gider.
        /// </summary>
        static string BuildDrawerPrefab()
        {
            var root = new GameObject("DocDrawer6");
            try
            {
                MeshChild("Gövde", root.transform, "DocDrawer6Body_SM", Vector3.zero);
                // Emaye levhanın mürekkebi: sayaç plakalarıyla aynı aile (krem emaye, koyu mürekkep)
                PlateText("Levha yazısı", root.transform, "BELGE", 28f, TokenOr("colors.counterPlate.ink", "#26221C"),
                    new Vector3(0, PlateY, -0.0535f), new Vector2(0.39f, 0.05f), 8f);
                MeshChild("Lamba gövdesi", root.transform, "DocDrawer6LampHousing_SM", LampAt);
                MeshChild("Şalter kutusu", root.transform, "DocDrawer6SwitchBox_SM", SwitchAt);
                PrefabUtility.SaveAsPrefabAsset(root, DrawerPrefab, out bool ok);
                return ok ? "DocDrawer6.prefab" : "HATA: DocDrawer6.prefab kaydedilmedi";
            }
            finally { Object.DestroyImmediate(root); }
        }

        /// <summary>
        /// StampRack2.prefab: kök "DecisionStampRack" (oda testleri ve SiginakTextScan istisnası bu adla bulur); gövde, iki yuva çapası
        /// (Slot1 KABUL, Slot2 GERİ ÇEVİR) ve iki levha yazısı (TXT_Admit, TXT_Reject; ışıklı TMP, DeskLocText). Ek 4 · E3 10e (K52, cevap Q10:
        /// tasarım): KABUL plakası tek satır "KABUL", damga bağlamında çevrilir (DeskLocText kaynağı "KABUL@@stamp": EN ADMIT;
        /// <c>AdmissionSnapshotBuilder.StampPlate</c> ile aynı metin).
        /// </summary>
        static string BuildRackPrefab()
        {
            var root = new GameObject("DecisionStampRack");
            try
            {
                var body = MeshChild("Body", root.transform, "StampRack2_SM", Vector3.zero);
                var slot1 = new GameObject("Slot1").transform; slot1.SetParent(root.transform, false); slot1.localPosition = AdmitSlot;
                var slot2 = new GameObject("Slot2").transform; slot2.SetParent(root.transform, false); slot2.localPosition = RejectSlot;
                var admitInk = TokenOr("admission.stampMarks.admit.color", "#2C4C8E");
                var rejectInk = TokenOr("admission.stampMarks.reject.color", "#2B2722");
                var admit = PlateText("TXT_Admit", root.transform, "KABUL", 6f, admitInk,
                    new Vector3(AdmitSlot.x, RackH / 2f, RackPlateZ - 0.0007f), new Vector2(0.084f, 0.03f), 0f);
                var reject = PlateText("TXT_Reject", root.transform, "GERİ\nÇEVİR", 6f, rejectInk,
                    new Vector3(RejectSlot.x, RackH / 2f, RackPlateZ - 0.0007f), new Vector2(0.084f, 0.03f), 0f);
                // Eski rafın değerleri: sığdırma açık (0,04 … 0,11)
                foreach (var t in new[] { admit, reject })
                {
                    t.enableAutoSizing = true;
                    t.fontSizeMin = 0.04f;
                    t.fontSizeMax = 0.11f;
                    t.fontSize = 0.11f;
                }
                // Bağlamlı kaynak (DeskLocText "metin@@bağlam"): EN ADMIT (tezgâh şablonunun ADMISSION'ı değil)
                var admitLoc = new SerializedObject(admit.GetComponent<DeskLocText>());
                admitLoc.FindProperty("source").stringValue = "KABUL@@stamp";
                admitLoc.ApplyModifiedPropertiesWithoutUndo();
                var admitSlotText = admit.gameObject.AddComponent<Rev3TextSlot>();
                admitSlotText.Configure("TXT_Admit", "plate", "Courier Prime 700", "KABUL", "ADMIT", 6f, new Vector2(0.084f, 0.03f), false, admit);
                var rejectSlotText = reject.gameObject.AddComponent<Rev3TextSlot>();
                rejectSlotText.Configure("TXT_Reject", "plate", "Courier Prime 700", "GERİ\nÇEVİR", "TURN\nAWAY", 6f, new Vector2(0.084f, 0.03f), false, reject);
                var mesh = LoadMesh("StampRack2_SM");
                var model = root.AddComponent<Rev3Model>();
                model.Configure("DecisionStampRack", "admission", mesh != null ? mesh.triangles.Length / 3 : 0, mesh != null ? mesh.bounds : new Bounds(),
                    new PartDriver[0], new[] { admitSlotText, rejectSlotText }, new[] { slot1, slot2 }, new Light[0]);
                body.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                PrefabUtility.SaveAsPrefabAsset(root, RackPrefab, out bool ok);
                return ok ? "StampRack2.prefab" : "HATA: StampRack2.prefab kaydedilmedi";
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
