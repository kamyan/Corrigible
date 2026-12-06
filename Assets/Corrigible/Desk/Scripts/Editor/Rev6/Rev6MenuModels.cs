using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.EditorTools.Rev6
{
    /// <summary>
    /// Rev6 Aşama 2 · menü sahanlığının kendi modelleri (rmenu2.js ölçüleriyle): kart rafı ve kepengi, emaye levha, buat,
    /// boru ve kablo hattı, ÇIKIŞ kutusunun kolu ve sarı kilit dili, DİKKAT plakası; paketin SM_PowerBox3 gövdesinin kolsuz
    /// türevi (geometri ve UV aynen; yalnız gömülü kol adacıkları ayrılır, S4). Mesh'ler <c>Art/Rev6/SceneMeshes/Menu</c>,
    /// malzemeler <c>Art/Rev6/Materials</c>, prefab'lar <c>Prefabs/Rev6/menu</c> altına yazılır. Sahne kurmaz.
    /// <para>
    /// Eksen: duvar çerçevesi (Giris'teki <c>Menu wall</c> kökü): yerel +x ekranda sağ, +y yukarı, −z duvardan kameraya.
    /// rmenu2'nin (x, y, z) noktası bu çerçevede (x, y, −z)'dir.
    /// </para>
    /// </summary>
    public static class Rev6MenuModels
    {
        public const string MeshDir = "Assets/Corrigible/Desk/Art/Rev6/SceneMeshes/Menu";
        public const string MatDir = "Assets/Corrigible/Desk/Art/Rev6/Materials";
        public const string TexDir = "Assets/Corrigible/Desk/Art/Rev6/Textures";
        public const string PrefabDir = "Assets/Corrigible/Desk/Prefabs/Rev6/menu";
        const string PowerBox3Fbx = "Assets/3rdParty/LeartesStudios/ColdWarUndergroundBunker/Art/Meshes/SM_PowerBox3.fbx";
        const string LightsMat = "Assets/3rdParty/LeartesStudios/ColdWarUndergroundBunker/Art/Materials/M_lights.mat";
        const string Fonts = "Assets/Corrigible/Desk/Resources/Fonts & Materials/";

        /// <summary>Paketin M_lights atlasında kolun kırmızı şeridi (u≈0,949, v 0,008–0,10): "kolun kırmızısı paketindir".</summary>
        static readonly Vector2 PackageRed = new(0.949f, 0.05f);

        // rmenu2 sabitleri (duvar çerçevesi)
        public const float RunY = 2.12f, Pz = 0.017f;
        public static readonly float[] PlateX = { -0.88f, -0.34f, 0.35f, 0.89f };
        public const float PlateY = 0.952f;
        public const float RackL = -1.02f, Clock = -0.59f, RackR = -0.16f, Ayar = 0.37f, Cikis = 0.93f, LampL = -0.59f, LampR = 0.62f;

        /// <summary>ÇIKIŞ gövdesinin ölçeği: paket 44,5 cm → rmenu2'nin 52 cm'lik kutusu (tokens › menu.rev6.exitMS.scale).</summary>
        public const float ExitScale = 1.17f;
        /// <summary>Paket mesh'inde göbek diskinin merkezi (yerel: x duvardan dışarı, y yukarı, z yan).</summary>
        public static readonly Vector3 PackageHub = new(0.115f, 0.2075f, 0.168f);

        [MenuItem("Corrigible/Rev6/Menü modellerini üret")]
        static void Menu() => Debug.Log("[Rev6] " + BuildAll());

        public static string BuildAll()
        {
            foreach (var d in new[] { MeshDir, MatDir, TexDir, PrefabDir }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
            var mats = Materials();
            var log = new List<string>();
            log.Add(Save(Rack(), "MenuCardRack_SM"));
            log.Add(Save(Shutter(), "MenuShutter_SM"));
            log.Add(Save(Plate(), "MenuPlate_SM"));
            log.Add(Save(Junction(), "MenuJunction_SM"));
            log.Add(Save(Pipes(), "MenuPipes_SM"));
            log.Add(Save(Lever(), "MenuExitLever_SM"));
            log.Add(Save(Latch(), "MenuExitLatch_SM"));
            log.Add(Save(Caution(), "MenuCaution_SM"));
            log.Add(SaveMesh(PowerBox3Body(out int removed), "PowerBox3Body_SM") + $" (kol adacıkları: {removed} üçgen ayrıldı)");
            AssetDatabase.SaveAssets();
            return string.Join("; ", log) + " · malzeme " + mats.Count;
        }

        // ------------------------------------------------------------------ malzemeler

        static readonly (string name, string hex, float metal, float smooth)[] MatSpec =
        {
            ("m6_galv", "#9EA2A0", 0.7f, 0.54f),
            ("m6_galvDark", "#7E827F", 0.65f, 0.48f),
            ("m6_cast", "#55595A", 0.4f, 0.38f),
            ("m6_castL", "#7A7F7E", 0.4f, 0.42f),
            ("m6_nickel", "#C9C8C2", 1f, 0.7f),
            ("m6_chrome", "#D2D5D6", 1f, 0.8f),
            ("m6_black", "#141414", 0f, 0.58f),
            ("m6_rubber", "#0F0F0F", 0f, 0.34f),
            ("m6_pipe", "#A9ADAB", 0.62f, 0.48f),
            ("m6_plateBack", "#4F4C45", 0.6f, 0.5f),
            ("m6_yellow", "#D2A118", 0f, 0.55f),
            ("m6_caution", "#D6A51C", 0f, 0.5f),
            ("m6_cautionInk", "#151310", 0f, 0.4f),
            ("m6_plateFace", "#E2D8BD", 0.05f, 0.38f),
            ("m6_lampGlassOn", "#F6ECD8", 0f, 0.65f),
            ("m6_lampGlassOff", "#BEB7A8", 0f, 0.65f),
            ("m6_menuWall", "#8B8881", 0f, 0.12f),
        };

        public static Dictionary<string, Material> Materials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var result = new Dictionary<string, Material>();
            foreach (var (name, hex, metal, smooth) in MatSpec)
            {
                string path = MatDir + "/" + name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
                ColorUtility.TryParseHtmlString(hex, out var c);
                if (m.shader != lit) m.shader = lit;
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Metallic", metal);
                m.SetFloat("_Smoothness", smooth);
                if (name == "m6_lampGlassOn")
                {
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    m.SetColor("_EmissionColor", new Color(1f, 0.87f, 0.667f) * 4.4f);
                }
                EditorUtility.SetDirty(m);
                result[name] = m;
            }
            // Dokulu malzemeler (doku fırınlayıcısı Rev6MenuWallBaker üretir)
            Tex(result["m6_plateFace"], TexDir + "/tx_menuPlate_BC.png", null, Vector2.one);
            Tex(result["m6_menuWall"], TexDir + "/tx_menuWall_BC.png", TexDir + "/tx_menuWall_N.png", Vector2.one);
            result["m6_menuWall"].SetColor("_BaseColor", Color.white);
            result["m6_plateFace"].SetColor("_BaseColor", Color.white);
            return result;
        }

        static void Tex(Material m, string bc, string normal, Vector2 tiling)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(bc);
            if (t != null) { m.SetTexture("_BaseMap", t); m.SetTextureScale("_BaseMap", tiling); }
            if (normal == null) return;
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(normal);
            if (n == null) return;
            m.SetTexture("_BumpMap", n);
            m.SetFloat("_BumpScale", 1);
            m.EnableKeyword("_NORMALMAP");
        }

        public static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/" + name + ".mat");
        public static Material PackageLights => AssetDatabase.LoadAssetAtPath<Material>(LightsMat);

        public static Material[] MatsFor(Mesh mesh, IReadOnlyList<string> keys) =>
            keys.Select(k => k == "M_lights" ? PackageLights : Mat(k)).ToArray();

        static readonly Dictionary<string, System.Func<Rev6MeshKit>> Builders = new()
        {
            ["MenuCardRack_SM"] = Rack, ["MenuShutter_SM"] = Shutter, ["MenuPlate_SM"] = Plate, ["MenuJunction_SM"] = Junction,
            ["MenuPipes_SM"] = Pipes, ["MenuExitLever_SM"] = Lever, ["MenuExitLatch_SM"] = Latch, ["MenuCaution_SM"] = Caution,
            ["MenuWall_SM"] = () => { var k = new Rev6MeshKit(); k.Panel("m6_menuWall", Vector3.zero, Vector2.one, Vector3.back, Vector3.right); return k; },
            ["MenuTransferPipe_SM"] = () => { var k = new Rev6MeshKit(); k.Cylinder("m6_pipe", Vector3.zero, 0.01f, 0.01f, 6); k.Cylinder("m6_castL", Vector3.zero, 0.01f, 0.01f, 6); return k; },
        };

        /// <summary>Bir mesh'in malzeme anahtarları (alt mesh sırasıyla); mesh adının yanında saklanır.</summary>
        public static readonly Dictionary<string, string[]> Slots = new();

        // ------------------------------------------------------------------ mesh'ler

        static string Save(Rev6MeshKit kit, string name)
        {
            Slots[name] = kit.Materials.ToArray();
            return SaveMesh(kit.Build(name), name) + $" [{string.Join(",", kit.Materials)}]";
        }

        static string SaveMesh(Mesh mesh, string name)
        {
            string path = MeshDir + "/" + name + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old != null)
            {
                EditorUtility.CopySerialized(mesh, old);
                old.name = name;
                EditorUtility.SetDirty(old);
            }
            else AssetDatabase.CreateAsset(mesh, path);
            return $"{name} {mesh.triangles.Length / 3}△";
        }

        static readonly Vector3 Out = Vector3.back;   // duvardan kameraya (yerel −z)

        /// <summary>Kart rafı (rmenu2 rack(); kök: rafın alt kenarı, duvar yüzü). Kart ve kıskaç ayrı prefab'lardan gelir.</summary>
        static Rev6MeshKit Rack()
        {
            var k = new Rev6MeshKit();
            k.BevelBox("m6_galv", new Vector3(0, 0.21f, -0.004f), new Vector3(0.22f, 0.42f, 0.008f), 0.002f);
            k.BevelBox("m6_galv", new Vector3(0, 0.388f, -0.024f), new Vector3(0.2f, 0.024f, 0.032f), 0.005f);
            foreach (float s in new[] { -1f, 1f }) k.Screw("m6_nickel", "m6_black", new Vector3(s * 0.085f, 0.388f, -0.0405f), Out, 0.0042f, 30 + s * 20);
            // Cep: ön levha üstü duvara 0,1 rad yatık, yanaklar ve taban
            k.BevelBox("m6_galv", new Vector3(0, 0.065f, -0.062f), new Vector3(0.204f, 0.13f, 0.006f), 0.002f, Quaternion.Euler(0.1f * Mathf.Rad2Deg, 0, 0));
            foreach (float s in new[] { -1f, 1f }) k.Box("m6_galv", new Vector3(s * 0.1f, 0.065f, -0.034f), new Vector3(0.005f, 0.13f, 0.06f));
            k.Box("m6_galv", new Vector3(0, 0.0025f, -0.034f), new Vector3(0.204f, 0.005f, 0.064f));
            foreach (float s in new[] { -1f, 1f }) k.Screw("m6_nickel", "m6_black", new Vector3(s * 0.09f, 0.15f, -0.0085f), Out, 0.0042f, 70 - s * 15);
            return k;
        }

        /// <summary>
        /// DEVAM rafının kepengi (kayıt yokken iner): kartın önünde oluklu galvaniz sac; kök üst kenarda (ray altı), yükseklik
        /// ölçeğiyle (y) iner. Yerel y 0 … −0,30.
        /// </summary>
        static Rev6MeshKit Shutter()
        {
            var k = new Rev6MeshKit();
            const float w = 0.19f, h = 0.3f, z = -0.046f;
            k.Box("m6_galvDark", new Vector3(0, -h / 2, z), new Vector3(w, h, 0.002f));
            for (int i = 0; i < 12; i++)
            {
                float y = -0.0125f - i * 0.025f;
                k.Box("m6_galvDark", new Vector3(0, y, z - 0.0018f), new Vector3(w - 0.004f, 0.006f, 0.0018f));
            }
            // Alt çıta (kilit)
            k.BevelBox("m6_galv", new Vector3(0, -h + 0.006f, z - 0.002f), new Vector3(w + 0.004f, 0.012f, 0.008f), 0.002f);
            return k;
        }

        /// <summary>Emaye levha (0,52 × 0,15 m): koyu sac arka, dokulu krem ön yüz (UV 0–1), dört vida. Kök levha merkezi.</summary>
        static Rev6MeshKit Plate()
        {
            var k = new Rev6MeshKit();
            k.BevelBox("m6_plateBack", new Vector3(0, 0, -0.003f), new Vector3(0.52f, 0.15f, 0.006f), 0.002f);
            k.Panel("m6_plateFace", new Vector3(0, 0, -0.0062f), new Vector2(0.514f, 0.144f), Out, Vector3.right);
            int i = 0;
            foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
                k.Screw("m6_nickel", "m6_black", new Vector3(sx * 0.24f, sy * 0.055f, -0.0064f), Out, 0.0062f, 20 + 37 * i++);
            return k;
        }

        /// <summary>Buat (0,16 × 0,16 × 0,07; kapak ve dört vida). Kök buat merkezi, duvar yüzü.</summary>
        static Rev6MeshKit Junction()
        {
            var k = new Rev6MeshKit();
            k.BevelBox("m6_castL", new Vector3(0, 0, -0.035f), new Vector3(0.16f, 0.16f, 0.07f), 0.012f);
            k.BevelBox("m6_castL", new Vector3(0, 0, -0.072f), new Vector3(0.146f, 0.146f, 0.008f), 0.006f);
            int i = 0;
            foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
                k.Screw("m6_nickel", "m6_black", new Vector3(sx * 0.058f, sy * 0.058f, -0.0765f), Out, 0.005f, 10 + 41 * i++);
            return k;
        }

        static Vector3 W(float x, float y, float z) => new(x, y, -z);

        /// <summary>Kablo rakoru (gland): <paramref name="dir"/> yönünde; s ölçek.</summary>
        static void Gland(Rev6MeshKit k, Vector3 at, Vector3 dir, float s = 1)
        {
            var rot = Quaternion.FromToRotation(Vector3.up, dir);
            k.Cylinder("m6_cast", at + dir * 0.01f * s, 0.0185f * s, 0.02f, 18, rot);
            k.Cylinder("m6_castL", at + dir * 0.0045f, 0.024f * s, 0.009f, 6, rot);
            k.Cylinder("m6_galv", at + dir * 0.024f * s, 0.0152f * s, 0.012f, 14, rot);
        }

        static void Saddle(Rev6MeshKit k, float x, float y, bool horizontal, float r = 0.0125f)
        {
            var rot = horizontal ? Quaternion.Euler(0, 0, 90) : Quaternion.identity;
            var at = W(x, y, 0);
            k.Box("m6_galv", at + new Vector3(0, 0, -0.003f), Abs(rot * new Vector3(r * 2 + 0.013f, 0.014f, 0.006f)));
            k.Box("m6_galv", at + new Vector3(0, 0, -Pz), Abs(rot * new Vector3(r * 2 + 0.006f, 0.014f, r * 2 + 0.006f)));
            foreach (float s in new[] { -1f, 1f }) k.Screw("m6_nickel", "m6_black", at + rot * new Vector3(s * (r + 0.012f), 0, 0) + new Vector3(0, 0, -0.006f), Out, 0.0042f, 15 + s * 30);
        }

        static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>
        /// Boru ve kablo hattı (rmenu2 :318–331; kök duvar ekseni x 0, yer y 0). AYARLAR ↔ ÇIKIŞ geçiş borusu sahnedeki
        /// kutuların gerçek yan yüzlerine göre ayrıca üretilir (<see cref="TransferPipe"/>).
        /// </summary>
        static Rev6MeshKit Pipes()
        {
            var k = new Rev6MeshKit();
            float LR = LampR - 0.175f, LL = LampL + 0.175f, TE = Ayar - 0.12f, CD = Clock - 0.212f;
            const float r = 0.0125f;
            k.Pipe("m6_pipe", new[] { W(LR, RunY, Pz), W(0.08f, RunY, Pz) }, r, 0.045f);
            k.Pipe("m6_pipe", new[] { W(-0.08f, RunY, Pz), W(LL, RunY, Pz) }, r, 0.045f);
            k.Pipe("m6_pipe", new[] { W(LampL - 0.185f, RunY, Pz), W(CD, RunY, Pz), W(CD, 1.84f, Pz) }, r, 0.024f);
            k.Pipe("m6_pipe", new[] { W(TE, RunY, Pz), W(TE, 1.88f, Pz) }, r, 0.045f);
            // T kutusu ve ağızları
            k.BevelBox("m6_castL", W(TE, RunY, Pz), new Vector3(0.048f, 0.048f, 0.036f), 0.004f);
            foreach (float s in new[] { -1f, 1f }) k.Cylinder("m6_castL", W(TE + s * 0.032f, RunY, Pz), 0.016f, 0.02f, 16, Quaternion.Euler(0, 0, 90));
            k.Cylinder("m6_castL", W(TE, RunY - 0.032f, Pz), 0.016f, 0.02f, 16);
            // Rakorlar
            Gland(k, W(0.08f, RunY, Pz), Vector3.right, 0.95f);
            Gland(k, W(-0.08f, RunY, Pz), Vector3.left, 0.95f);
            Gland(k, W(LR - 0.005f, RunY, Pz), Vector3.left, 0.9f);
            Gland(k, W(LL + 0.005f, RunY, Pz), Vector3.right, 0.9f);
            Gland(k, W(LampL - 0.18f, RunY, Pz), Vector3.left, 0.9f);
            Gland(k, W(TE, 1.86f, Pz + 0.012f), Vector3.up);
            Gland(k, W(CD, 1.832f, Pz + 0.012f), Vector3.up);
            // Kelepçeler ve manşon
            Saddle(k, 0.165f, RunY, true);
            Saddle(k, -0.25f, RunY, true);
            Saddle(k, CD, 1.97f, false);
            k.Cylinder("m6_pipe", W(-0.34f, RunY, Pz), r * 1.32f, 0.036f, 20, Quaternion.Euler(0, 0, 90));
            // Tavandan iki zırhlı kablo → ÇIKIŞ üstü
            int ci = 0;
            foreach (float cx in new[] { Cikis - 0.035f, Cikis + 0.045f })
            {
                float z0 = Pz + 0.003f, s = ci++ == 0 ? 1 : -1;
                var pts = new[]
                {
                    W(cx, 3.3f, z0), W(cx + 0.001f * s, 2.92f, z0 + 0.007f), W(cx, 2.74f, z0), W(cx - 0.0012f * s, 2.56f, z0 + 0.006f), W(cx, 2.38f, z0),
                    W(cx + 0.0015f * s, 2.2f, z0 + 0.005f), W(cx, 2.02f, z0), W(cx, 1.9f, z0 + 0.002f), W(cx, 1.785f, z0)
                };
                k.Cable("m6_rubber", pts, 0.0135f, 14, 12);
                foreach (float yy in new[] { 2.02f, 2.38f, 2.74f })
                {
                    k.Box("m6_castL", W(cx, yy, 0.003f), new Vector3(0.044f, 0.016f, 0.006f));
                    k.Box("m6_castL", W(cx, yy, Pz + 0.003f), new Vector3(0.034f, 0.016f, 0.035f));
                    k.Screw("m6_nickel", "m6_black", W(cx - 0.026f, yy, 0.006f), Out, 0.0038f, 40);
                    k.Screw("m6_nickel", "m6_black", W(cx + 0.026f, yy, 0.006f), Out, 0.0038f, 80);
                }
                Gland(k, W(cx, 1.76f, Pz + 0.003f), Vector3.up);
            }
            return k;
        }

        /// <summary>Tek beton duvar (5,2 × 2,6 m; Rev6MenuWallBaker dokusu, UV 0–1); duvar çerçevesinde.</summary>
        public static Mesh WallMesh()
        {
            var k = new Rev6MeshKit();
            k.Panel("m6_menuWall", new Vector3(Rev6MenuWallBaker.WallX0 + Rev6MenuWallBaker.WallW / 2, Rev6MenuWallBaker.WallY0 + Rev6MenuWallBaker.WallH / 2, 0),
                new Vector2(Rev6MenuWallBaker.WallW, Rev6MenuWallBaker.WallH), Out, Vector3.right);
            Slots["MenuWall_SM"] = k.Materials.ToArray();
            SaveMesh(k.Build("MenuWall_SM"), "MenuWall_SM");
            return LoadMesh("MenuWall_SM");
        }

        /// <summary>AYARLAR ↔ ÇIKIŞ geçiş borusu (iki yan yüz arası, altıgen somunlu); duvar çerçevesinde.</summary>
        public static Mesh TransferPipe(float a, float b, float y, float z)
        {
            var k = new Rev6MeshKit();
            k.Cylinder("m6_pipe", W((a + b) / 2, y, z), 0.0125f, b - a + 0.005f, 16, Quaternion.Euler(0, 0, 90));
            foreach (float xx in new[] { a + 0.008f, b - 0.008f }) k.Cylinder("m6_castL", W(xx, y, z), 0.02f, 0.012f, 6, Quaternion.Euler(0, 0, 90));
            Slots["MenuTransferPipe_SM"] = k.Materials.ToArray();
            var mesh = k.Build("MenuTransferPipe_SM");
            SaveMesh(mesh, "MenuTransferPipe_SM");
            return AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/MenuTransferPipe_SM.asset");
        }

        /// <summary>
        /// ÇIKIŞ kolu (bizim modelimiz, S4): göbek, pim, kol ve kırmızı tutamak. Kök göbek merkezi; yerel x göbek ekseni (kutunun
        /// yan yüz normali), kol yukarı ve 12,6° dışarı yatık (rmenu2 arm.rotation.z −0,22); öne yatma ve iniş ShiftSwitch'in x
        /// dönüşüdür. Tutamak paketin M_lights atlasının kırmızı şeridini kullanır.
        /// </summary>
        static Rev6MeshKit Lever()
        {
            var k = new Rev6MeshKit();
            k.Cylinder("m6_cast", Vector3.zero, 0.034f, 0.028f, 28, Quaternion.Euler(0, 0, 90));
            k.Cylinder("m6_chrome", new Vector3(0.004f, 0, 0), 0.012f, 0.034f, 16, Quaternion.Euler(0, 0, 90));
            var tilt = Quaternion.Euler(0, 0, -0.22f * Mathf.Rad2Deg);
            k.BevelBox("m6_cast", tilt * new Vector3(0.012f, 0.12f, 0), new Vector3(0.02f, 0.25f, 0.024f), 0.006f, tilt);
            k.Cylinder("M_lights", tilt * new Vector3(0.012f, 0.27f, 0), 0.019f, 0.085f, 24, tilt);
            k.Dome("M_lights", tilt * new Vector3(0.012f, 0.3125f, 0), 0.019f, tilt, 20, 6);
            k.LockUv("M_lights", PackageRed);
            return k;
        }

        /// <summary>
        /// Sarı kilit dili (bizim modelimiz): pimden aşağı sarkan dil. Kök pim merkezi; yerel x dönme ekseni (duvara doğru),
        /// yerel −z dışarı (kutunun yan yüzünden uzağa). Kalkık hâl x etrafında +68,75° (1,2 rad).
        /// </summary>
        static Rev6MeshKit Latch()
        {
            var k = new Rev6MeshKit();
            k.BevelBox("m6_yellow", new Vector3(0, -0.05f, -0.002f), new Vector3(0.038f, 0.1f, 0.016f), 0.004f);
            k.Cylinder("m6_cast", Vector3.zero, 0.01f, 0.046f, 14, Quaternion.Euler(0, 0, 90));
            return k;
        }

        /// <summary>
        /// DİKKAT plakası (paketin CAUTION çıkartmasını örter, doku değişmez): 75 × 45 × 1,5 mm sarı sac, koyu çerçeve, dört
        /// perçin. Paket mesh'inin çerçevesinde (x dışarı); ön yüz x 0,1712, merkez (y 0,170; z 0,010).
        /// </summary>
        static Rev6MeshKit Caution()
        {
            var k = new Rev6MeshKit();
            var c = new Vector3(0.1709f + 0.00075f, 0.170f, 0.010f);
            var face = Quaternion.Euler(0, -90, 0);   // kutu +x yüzüne bakan: yerel −z → +x
            k.Box("m6_caution", c, new Vector3(0.075f, 0.045f, 0.0015f), face);
            Vector3 front = c + Vector3.right * 0.00076f;
            // Çerçeve: 2,5 mm şerit, 3,5 mm içeride
            float w = 0.075f - 0.007f, h = 0.045f - 0.007f, t = 0.0025f;
            k.Box("m6_cautionInk", front + new Vector3(0, h / 2, 0), new Vector3(0.0003f, t, w), Quaternion.identity);
            k.Box("m6_cautionInk", front + new Vector3(0, -h / 2, 0), new Vector3(0.0003f, t, w), Quaternion.identity);
            k.Box("m6_cautionInk", front + new Vector3(0, 0, w / 2), new Vector3(0.0003f, h, t), Quaternion.identity);
            k.Box("m6_cautionInk", front + new Vector3(0, 0, -w / 2), new Vector3(0.0003f, h, t), Quaternion.identity);
            foreach (var (sy, sz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
                k.Dome("m6_nickel", front + new Vector3(0, sy * 0.0175f, sz * 0.031f), 0.002f, Quaternion.Euler(0, 0, -90), 10, 3, 0.5f);
            return k;
        }

        /// <summary>
        /// SM_PowerBox3 LOD0'ın kolsuz türevi: köşe noktaları kaynaklanarak bağlı bileşenler bulunur; kol, göbek diski ve göbek
        /// başı (kutunun +z yan yüzünün dışında, x &gt; 0,08) ayrılır. Köşe verisi (konum, normal, UV, teğet) aynen kopyalanır.
        /// </summary>
        static Mesh PowerBox3Body(out int removedTris)
        {
            var src = AssetDatabase.LoadAllAssetsAtPath(PowerBox3Fbx).OfType<Mesh>().First(m => m.name == "SM_PowerBox3_LOD0");
            var v = src.vertices;
            var t = src.triangles;
            var key = new Dictionary<Vector3Int, int>();
            var id = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var kk = Vector3Int.RoundToInt(v[i] * 10000);
                if (!key.TryGetValue(kk, out int g)) { g = key.Count; key[kk] = g; }
                id[i] = g;
            }
            var parent = Enumerable.Range(0, key.Count).ToArray();
            int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
            for (int i = 0; i < t.Length; i += 3)
            {
                int a = Find(id[t[i]]), b = Find(id[t[i + 1]]), c = Find(id[t[i + 2]]);
                parent[b] = a;
                parent[Find(c)] = a;
            }
            var bounds = new Dictionary<int, Bounds>();
            for (int i = 0; i < t.Length; i += 3)
            {
                int r = Find(id[t[i]]);
                var bb = bounds.TryGetValue(r, out var e) ? e : new Bounds(v[t[i]], Vector3.zero);
                for (int j = 0; j < 3; j++) bb.Encapsulate(v[t[i + j]]);
                bounds[r] = bb;
            }
            var lever = new HashSet<int>(bounds.Where(kv => kv.Value.min.z >= 0.16f && kv.Value.min.x > 0.08f).Select(kv => kv.Key));
            var kept = new List<int>();
            removedTris = 0;
            for (int i = 0; i < t.Length; i += 3)
            {
                if (lever.Contains(Find(id[t[i]]))) { removedTris++; continue; }
                kept.Add(t[i]); kept.Add(t[i + 1]); kept.Add(t[i + 2]);
            }
            var mesh = new Mesh { name = "PowerBox3Body_SM" };
            mesh.vertices = v;
            mesh.normals = src.normals;
            mesh.tangents = src.tangents;
            mesh.uv = src.uv;
            if (src.uv2 != null && src.uv2.Length == v.Length) mesh.uv2 = src.uv2;
            if (src.colors != null && src.colors.Length == v.Length) mesh.colors = src.colors;
            mesh.SetTriangles(kept, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ yardımcılar (sahne script'i de kullanır)

        public static Mesh LoadMesh(string name) => AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/" + name + ".asset");

        /// <summary>Mesh'i bir GameObject'e bağlar; malzemeler alt mesh anahtarlarından.</summary>
        public static GameObject MeshObject(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 scale, bool shadows = true)
        {
            var go = new GameObject(name.Replace("_SM", ""));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            var mesh = LoadMesh(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = SlotMaterials(name, mesh);
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Kaydedilmiş mesh'in alt mesh malzemeleri (üretimde yazılan anahtarlar; yoksa mesh adına göre bilinen düzen).</summary>
        public static Material[] SlotMaterials(string name, Mesh mesh)
        {
            if (name == "PowerBox3Body_SM") return new[] { PackageLights };
            if (!Slots.TryGetValue(name, out var keys))
            {
                // Domain yeniden yüklendiyse: kurucuyu kaydetmeden çalıştırıp anahtarları al (deterministik)
                keys = Builders.TryGetValue(name, out var build) ? build().Materials.ToArray() : new string[0];
                Slots[name] = keys;
            }
            return keys.Select(k => k == "M_lights" ? PackageLights : Mat(k)).ToArray();
        }

        public static TextMeshPro WorldText(string name, Transform parent, string text, string font, float fontSize, Color color, Vector3 localPos, Vector2 size,
            TextAlignmentOptions align = TextAlignmentOptions.Baseline, float spacing = 0, Quaternion rotation = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Rev6MeshKit.OrIdentity(rotation);
            var t = go.AddComponent<TextMeshPro>();
            t.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Fonts + font + ".asset");
            t.text = text;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = align;
            t.characterSpacing = spacing;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.rectTransform.sizeDelta = size;
            t.enableAutoSizing = false;
            var loc = go.AddComponent<DeskLocText>();
            var so = new SerializedObject(loc);
            so.FindProperty("source").stringValue = text;
            so.ApplyModifiedPropertiesWithoutUndo();
            return t;
        }

        public static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
    }
}
