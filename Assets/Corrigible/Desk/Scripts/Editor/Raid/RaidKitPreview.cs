using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Bina kiti önizlemesi (BASKIN-MEKANLARI Katman 3–4, görsel kontrol): baskının tahtasını Play'e girmeden, Edit modunda çizer.
    /// Karolar gerçek prefab'larla kurulur ve tahtanın kullandığı <see cref="RaidTileMask"/> + <see cref="RaidTileSkin"/> ile
    /// giydirilir (tahta ile önizleme ayrışmaz); nesneler <see cref="RaidPieceLibrary"/>'den (yağma hedefi ikmal sandığı), Madenci'nin
    /// açtığı gediklerde kitin molozu (<see cref="RaidPieceLibrary.BreachRubble"/>), birimler
    /// kendi parçalarıyla. Ozalit kâğıt ve kontrplak taban sahnenin malzemeleriyle; kamera kilitli ortografik, açısı oyunun kamerasıyla aynı
    /// token (<c>camera.eulerDeg</c>, 45°/45°; Ek5-B1), ışık Baskin sahnesinin masa lambası (yumuşak gölge) ve soğuk dolgusu, üç
    /// renkli ortam. Ek 4 · E5 B4k (DURUM'un PageKits 8 bit devri): HDR hedef, son işlem açık, baskın renderer'ı (<c>post.rendererIndex</c>,
    /// PC_Renderer_Baskin) ve baskının Volume profili (<c>post.profile</c>), Rev6Son "raidKit" pozu (<see cref="KitPose"/>; vinyet 0,25, gren
    /// 0,02). Her şey HideAndDontSave, 31. katmanda kurulur; sahnedeki ışıklar çizim boyunca kapanır, ışık ve ortam ayarları finally'de geri
    /// yüklenir. Açık sahne kirlenmez.
    /// Olay katmanı, işaretler ve etiketler çizilmez (tahtanın kendisi değil, maketi).
    /// Menü: Corrigible › Baskın › Kit önizleme sayfası. Kodla: <see cref="Render"/>, <see cref="RenderState"/>, <see cref="Page"/>; oyundaki gibi tesis odası <see cref="RoomSample"/>.
    /// </summary>
    public static class RaidKitPreview
    {
        public const string LibraryPath = "Assets/Corrigible/Settings/RaidPieceLibrary.asset";
        const string Mats = "Assets/Corrigible/Art/Raid/Analyst/Materials/";
        const string Meshes = "Assets/Corrigible/Art/Raid/Analyst/Meshes/";
        /// <summary>
        /// Baskın kamerasının 1080p ölçeği: oyunun kamerasıyla aynı token (raid_tokens.json › camera.pixelsPerUnitAt1080, 114,905; Ek5-B1,
        /// <see cref="SadeRaidCameraFraming.PixelsPerUnitOf"/>). Eskiden tokens_sade.json › raid.camera'nın 132,58'i (Soru 7).
        /// </summary>
        public static float GamePixelsPerUnit => SadeRaidCameraFraming.PixelsPerUnitOf(RaidTheme.Active);
        const int Layer = 31;
        /// <summary>Kit önizlemesinin Rev6Son pozu (tokens_siginak.json › post.rev6Son.poses.raidKit: vinyet 0,25, gren 0,02).</summary>
        public const string KitPose = "raidKit";

        /// <summary>Çizim ayarları. Varsayılan: bütün tahta, oyunun 1080p ölçeğinde (1600 × 1000).</summary>
        public sealed class Options
        {
            public int Width = 1600, Height = 1000;
            /// <summary>Ekran pikseli / dünya birimi (oyunda 114,905, <see cref="GamePixelsPerUnit"/>; yakın çekim için büyüt).</summary>
            public float PixelsPerUnit = GamePixelsPerUnit;
            /// <summary>Kadrajın ortası, kare koordinatında (x, y; ör. (3.5, 3.5) tahtanın ortası). Null: tahtanın ortası.</summary>
            public Vector2? Focus;
            /// <summary>Kadraj ortasının yüksekliği (dünya birimi).</summary>
            public float FocusHeight = 0.2f;
            public bool Objects = true, Units = true, Shadows = true;
            /// <summary>Kenar yumuşatma: ss × ss örnekle çizilip küçültülür (ayrıca MSAA 4).</summary>
            public int Supersample = 2;
            /// <summary>Kâğıdın dışındaki zemin (keçe, raid_tokens.json › felt).</summary>
            public Color Background = new Color32(0x1C, 0x37, 0x2C, 0xFF);
        }

        /// <summary>
        /// Oyundaki gibi bir tesis odası (kit ve tür önizlemesi): <paramref name="planSeed"/> harekât tohumuyla kurulan tesis planında
        /// (<see cref="FacilityMaps.For"/>) saldırı odası (<see cref="FacilityMaps.AttackIndex"/>; Ek 5, Ek5-A7b: kanadın tek odası)
        /// <paramref name="kind"/> türünde (<see cref="RaidMaps.Kinds"/>; null ya da planda yoksa herhangi bir tür) olan ilk kanadın emri;
        /// tahtası raporsuz ilk oda (<see cref="RaidChain.Open"/>). MapSeed = harekât tohumu: kit oyundaki gibi bölgeden seçilir
        /// (<see cref="RaidPieceLibrary.KitFor"/>). Aynı tohum ve tür hep aynı odayı verir. Sürüm 15'te giriş odasını gösterirdi.
        /// </summary>
        public static Baskin.BState RoomSample(uint planSeed, string kind = null, Balance balance = null)
        {
            var plan = FacilityMaps.For(planSeed);
            var attacks = plan.Rooms.Where(r => r.Index == FacilityMaps.AttackIndex).ToList();
            var room = attacks.FirstOrDefault(r => kind == null || r.MapKind == kind) ?? attacks.FirstOrDefault()
                ?? throw new InvalidOperationException("tesis planında saldırı odası yok");
            var def = GameData.Region(room.Region);
            var p = new RaidParams
            {
                Seed = 1000 + room.Wing, Region = room.Region, RegionName = SampleMap.RegionName(null, room.Region), SectorId = room.SectorId,
                Compute = 4, RaidNumber = room.Wing, Tier = 2, MissionKind = room.Mission, Traits = new List<string> { def.Trait }, Signature = def.Enemy,
                MapSeed = planSeed, Rooms = plan.Wing(room.SectorId).Select(r => r.Id).ToList(),
            };
            return RaidChain.Open(balance ?? new Balance(), plan, p, new List<RoomReport>());
        }

        /// <summary>Örnek tahtayı kurar (<see cref="Baskin.Create"/>: elle çizilmiş haritalar) ve çizer. <paramref name="kitId"/> boşsa kit oyundaki gibi seçilir
        /// (<see cref="RaidPieceLibrary.KitFor"/>: MapSeed 0 → varsayılan); doluysa o kimlik zorlanır (kitOverride gibi).
        /// Yazılan PNG'nin tam yolunu döndürür.</summary>
        public static string Render(RaidParams p, string kitId = null, string path = "Temp/raid_kit.png", Options options = null)
            => RenderState(Baskin.Create(p), kitId, path, options);

        /// <summary>Verilen durumu çizer (karolar, raf bayrakları, nesneler, birimler); <see cref="Render"/> gibi.</summary>
        public static string RenderState(Baskin.BState B, string kitId = null, string path = "Temp/raid_kit.png", Options options = null)
            => RenderKit(B, ResolveKit(B, kitId), path, options);

        /// <summary>Durumu verilen kit nesnesiyle çizer (kütüphaneye bağlanmamış, yeni kurulan bir kit de olabilir; null: karoların
        /// kendi varsayılanı). Yazılan PNG'nin tam yolunu döndürür.</summary>
        public static string RenderKit(Baskin.BState B, RaidRoomKit kit, string path = "Temp/raid_kit.png", Options options = null)
        {
            var o = options ?? new Options();
            var px = Draw(B, kit, o);
            Write(path, px, o.Width, o.Height);
            return Path.GetFullPath(path);
        }

        /// <summary>
        /// Kit sayfası: aynı harita (aynı durum) her kitle çizilir, ızgarada yan yana (soldan sağa, yukarıdan aşağı <paramref name="kitIds"/>
        /// sırası); ayrıca gri tonlu kopyası (<c>…_gray.png</c>): hedef, tehdit, sivil ve kanal renksiz de ayrılabilmeli.
        /// <paramref name="columns"/> ≤ 0: kareköke yakın. Hücre boyu <paramref name="options"/>'tan (varsayılan 1200 × 760, 100 px/birim).
        /// Renkli sayfanın tam yolunu ve kit sırasını döndürür.
        /// </summary>
        public static string Page(RaidParams p, IList<string> kitIds, string path = "Temp/raid_kit_page.png", int columns = 0, Options options = null)
        {
            var B = Baskin.Create(p);
            return PageKits(B, kitIds.Select(id => ResolveKit(B, id)).ToList(), path, columns, options) + " · " + string.Join(", ", kitIds);
        }

        /// <summary><see cref="Page"/> verilen durum ve kit nesneleriyle (kütüphaneye bağlanmamış kitler de); sıra listedeki gibi.</summary>
        public static string PageKits(Baskin.BState B, IList<RaidRoomKit> kits, string path = "Temp/raid_kit_page.png", int columns = 0, Options options = null)
        {
            var o = options ?? new Options { Width = 1200, Height = 760, PixelsPerUnit = 100 };
            int n = kits.Count, cols = columns > 0 ? columns : Mathf.CeilToInt(Mathf.Sqrt(n)), rows = Mathf.CeilToInt(n / (float)cols);
            const int gap = 8;
            int pw = cols * o.Width + (cols + 1) * gap, ph = rows * o.Height + (rows + 1) * gap;
            var page = new Color[pw * ph];
            var paper = new Color(0.12f, 0.12f, 0.12f, 1);
            for (int i = 0; i < page.Length; i++) page[i] = paper;
            for (int i = 0; i < n; i++)
            {
                var px = Draw(B, kits[i], o);
                int cx = gap + (i % cols) * (o.Width + gap), cy = gap + (i / cols) * (o.Height + gap);
                // Hücreler yukarıdan aşağı: sayfa satırı (alttan) = ph − 1 − (cy + y)
                for (int y = 0; y < o.Height; y++)
                    Array.Copy(px, (o.Height - 1 - y) * o.Width, page, (ph - 1 - (cy + y)) * pw + cx, o.Width);
            }
            Write(path, page, pw, ph);
            var gray = page.Select(c => { float g = c.grayscale; return new Color(g, g, g, 1); }).ToArray();
            string grayPath = Path.Combine(Path.GetDirectoryName(path) ?? "", Path.GetFileNameWithoutExtension(path) + "_gray.png");
            Write(grayPath, gray, pw, ph);
            return Path.GetFullPath(path) + " · " + Path.GetFullPath(grayPath) + " · " + B.Layout;
        }

        /// <summary>Menü: tesis planının şebeke türü giriş odası (<see cref="RoomSample"/>), varsayılan kit ve kütüphanedeki bütün
        /// kitlerle (Temp/raid_kit_page.png).</summary>
        [MenuItem("Corrigible/Baskın/Kit önizleme sayfası")]
        public static string MenuPage()
        {
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(LibraryPath);
            var ids = new List<string> { "default" };
            if (lib != null && lib.kits != null) ids.AddRange(lib.kits.Where(k => k != null).Select(k => k.id));
            var B = RoomSample(20261102, RaidMaps.Grid);
            var result = PageKits(B, ids.Select(id => ResolveKit(B, id)).ToList()) + " · " + string.Join(", ", ids);
            Debug.Log("Kit önizleme sayfası: " + result);
            return result;
        }

        static RaidRoomKit ResolveKit(Baskin.BState B, string kitId)
        {
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(LibraryPath);
            if (lib == null) return null;
            return string.IsNullOrEmpty(kitId) ? lib.KitFor(B.Params?.Region, B.Params?.MapSeed ?? 0) : lib.KitById(kitId);
        }

        /// <summary>Maketi kurar ve çizer; pikseller alttan üste (Texture2D sırası), boyut o.Width × o.Height.</summary>
        static Color[] Draw(Baskin.BState B, RaidRoomKit kit, Options o)
        {
            var lib = AssetDatabase.LoadAssetAtPath<RaidPieceLibrary>(LibraryPath);
            if (lib == null) throw new InvalidOperationException("parça kütüphanesi yok: " + LibraryPath);
            var root = new GameObject("Raid kit preview") { hideFlags = HideFlags.HideAndDontSave };
            root.transform.position = new Vector3(0, -500, 0);
            var origin = root.transform.position;
            var lights = new List<Light>();
            var saved = (RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor,
                RenderSettings.ambientIntensity, RenderSettings.sun, RenderSettings.fog);
            RenderTexture rt = null, ldr = null;
            Texture2D read = null;
            Rev6SonDriver driver = null;
            var son = Rev6Son.Current;
            try
            {
                Board(root.transform, lib);
                // Karolar: tahtanın BuildTile'ı gibi (zemin karosu yalnız çarpıştırıcı, çizilmez), giydirme RaidTileMask + RaidTileSkin
                for (int y = 0; y < Baskin.N; y++)
                    for (int x = 0; x < Baskin.N; x++)
                    {
                        string t = Baskin.CellAt(B, x, y).T;
                        var prefab = t == "wall" ? lib.wall : t == "cable" ? lib.cable : null;
                        // Konteyner karo değil, kural nesnesi (aşağıda)
                        if (prefab == null || Baskin.IsContainer(B, x, y)) continue;
                        var tile = UnityEngine.Object.Instantiate(prefab, origin + RaidBoard3D.W(x, y), Quaternion.identity, root.transform);
                        tile.name = $"Tile {x},{y}";
                        var skin = tile.GetComponent<RaidTileSkin>();
                        if (skin != null) skin.Apply(RaidTileMask.For(B, x, y), kit, (x, y));
                    }
                if (o.Objects)
                {
                    // Oluk, havuz, bant, bulut, meme, asansör, konteyner (Ek5-G2a); kamera aşağıdaki açıyla bakar
                    var t = RaidTheme.Active;
                    var toCamera = Quaternion.Euler(t != null ? t.Number("camera.eulerDeg[0]", 45) : 45, t != null ? t.Number("camera.eulerDeg[1]", 45) : 45, 0) * Vector3.back;
                    new RaidRuleModels(lib.rules, root.transform, (x, y) => origin + RaidBoard3D.W(x, y), toCamera).Sync(B, null);
                    Objects(B, lib, kit, root.transform, origin);
                    Breaches(B, lib, kit, root.transform, origin);
                }
                if (o.Units) Units(B, lib, root.transform, origin);

                var cam = new GameObject("Camera").AddComponent<Camera>();
                cam.transform.SetParent(root.transform, false);
                cam.orthographic = true;
                // Oyunun baskın kamerasıyla aynı açı ve uzaklık (raid_tokens.json › camera; Ek 4 · E5 B2'nin devri, B4k)
                var theme = RaidTheme.Active;
                float T(string key, float fallback) => theme != null ? theme.Number(key, fallback) : fallback;
                cam.transform.rotation = Quaternion.Euler(T("camera.eulerDeg[0]", 45), T("camera.eulerDeg[1]", 45), T("camera.eulerDeg[2]", 0));
                var focus = o.Focus ?? new Vector2(3.5f, 3.5f);
                var look = origin + RaidBoard3D.W(focus.x, focus.y) + Vector3.up * o.FocusHeight;
                cam.transform.position = look - cam.transform.forward * T("camera.distance", 20);
                cam.orthographicSize = o.Height / 2f / o.PixelsPerUnit;
                cam.nearClipPlane = 0.1f; cam.farClipPlane = 60;
                cam.cullingMask = 1 << Layer;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = o.Background;
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderShadows = o.Shadows;
                // Ek 4 · E5 B4k: baskının son işlemi (ACES, pozlama, bloom, SSAO) ve Rev6Son; Volume yalnız maketin katmanında
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.None;
                data.SetRenderer(Mathf.RoundToInt(T("post.rendererIndex", 4)));
                data.volumeLayerMask = 1 << Layer;
                data.volumeTrigger = cam.transform;
                var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(theme != null ? theme.Text("post.profile") ?? "" : "");
                if (profile != null)
                {
                    var volumeObject = new GameObject("Raid volume") { layer = Layer, hideFlags = HideFlags.HideAndDontSave };
                    volumeObject.transform.SetParent(root.transform, false);
                    var volume = volumeObject.AddComponent<Volume>();
                    volume.isGlobal = true;
                    volume.priority = 1000;
                    volume.sharedProfile = profile;
                }
                driver = Rev6Ek4PreviewPost.Drive(cam, KitPose);

                // Baskin sahnesinin ışığı (Desk Lamp, Cool Fill: sahnedeki dönüşler), lambada yumuşak gölge
                Light Lamp(string name, Color c, float intensity, Quaternion rotation, bool shadows)
                {
                    var l = new GameObject(name).AddComponent<Light>();
                    l.transform.SetParent(root.transform, false);
                    l.gameObject.layer = Layer;
                    l.type = LightType.Directional; l.color = c; l.intensity = intensity; l.transform.rotation = rotation;
                    l.cullingMask = 1 << Layer;
                    l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
                    l.shadowStrength = 0.55f; l.shadowBias = 0.05f; l.shadowNormalBias = 0.4f;
                    return l;
                }
                var lamp = Lamp("Desk Lamp", new Color(1f, 0.8901961f, 0.6901961f), 1.15f, new Quaternion(0.3904484f, 0.34682903f, -0.16172904f, 0.8373192f), o.Shadows);
                Lamp("Cool Fill", new Color(0.62352943f, 0.7058824f, 0.78431374f), 0.35f, new Quaternion(-0.13088542f, 0.8681628f, -0.3159854f, -0.35960478f), false);
                lights.AddRange(UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.transform.root != root.transform && l.enabled));
                foreach (var l in lights) l.enabled = false;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.2182353f, 0.24705882f, 0.27450982f);
                RenderSettings.ambientEquatorColor = new Color(0.114f, 0.125f, 0.133f);
                RenderSettings.ambientGroundColor = new Color(0.047f, 0.043f, 0.035f);
                RenderSettings.ambientIntensity = 1;
                RenderSettings.sun = lamp;
                RenderSettings.fog = false;
                // Maketin bütün parçaları yalıtılmış katmanda ve sahneye kaydedilmez
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) { t.gameObject.layer = Layer; t.gameObject.hideFlags = HideFlags.HideAndDontSave; }

                // Ek 4 · E5 B4k: HDR hedef (ekranın biçimi; bloom eşiği 1,0 ve ACES HDR değer ister), sonra 8 bit sRGB'ye
                int ss = Mathf.Max(1, o.Supersample), w = o.Width * ss, h = o.Height * ss;
                rt = new RenderTexture(w, h, 24, Corrigible.EditorTools.CorrigibleDebug.ScreenColorFormat(cam)) { antiAliasing = 4 };
                ldr = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = null;
                Graphics.Blit(rt, ldr);
                read = new Texture2D(w, h, TextureFormat.RGBA32, false);
                var prev = RenderTexture.active;
                RenderTexture.active = ldr;
                read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                read.Apply();
                RenderTexture.active = prev;
                var src = read.GetPixels();
                var px = new Color[o.Width * o.Height];
                for (int y = 0; y < o.Height; y++)
                    for (int x = 0; x < o.Width; x++)
                    {
                        var c = Color.clear;
                        for (int j = 0; j < ss; j++)
                            for (int i = 0; i < ss; i++) c += src[(y * ss + j) * w + x * ss + i];
                        c /= ss * ss;
                        c.a = 1;
                        px[y * o.Width + x] = c;
                    }
                return px;
            }
            finally
            {
                Rev6Ek4PreviewPost.Release(driver, son);
                if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
                if (ldr != null) RenderTexture.ReleaseTemporary(ldr);
                if (read != null) UnityEngine.Object.DestroyImmediate(read);
                UnityEngine.Object.DestroyImmediate(root);
                foreach (var l in lights) if (l != null) l.enabled = true;
                (RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor,
                    RenderSettings.ambientIntensity, RenderSettings.sun, RenderSettings.fog) = saved;
            }
        }

        /// <summary>Masa: kontrplak taban ve ozalit kâğıt (Baskin.unity › BoardBase'in konum ve ölçüleri).</summary>
        static void Board(Transform root, RaidPieceLibrary lib)
        {
            var box = AssetDatabase.LoadAssetAtPath<Mesh>(Meshes + "UnitBox.asset");
            Material M(string name) => AssetDatabase.LoadAssetAtPath<Material>(Mats + name + ".mat");
            var plyWest = M("PlywoodWest"); var plySouth = M("PlywoodSouth");
            Part(root, "Plywood", box, new Vector3(0, -0.125f, 0), new Vector3(8.6f, 0.25f, 8.6f), plyWest, plySouth, plyWest, plySouth, M("PlywoodTop"), plySouth);
            Part(root, "Ozalit", AssetDatabase.LoadAssetAtPath<Mesh>(Meshes + "PaperPlane.asset"), new Vector3(0, 0.001f, 0), new Vector3(8.5f, 1, 8.5f), M("Ozalit"));
        }

        static void Part(Transform root, string name, Mesh mesh, Vector3 position, Vector3 scale, params Material[] materials)
        {
            if (mesh == null) return;
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterials = materials;
        }

        /// <summary>Nesneler tahtanın NewObjectPiece'i gibi: yağma görevinde hedef ikmal sandığı, olay nesnesinin yedeği ölçekli.</summary>
        static void Objects(Baskin.BState B, RaidPieceLibrary lib, RaidRoomKit kit, Transform root, Vector3 origin)
        {
            bool loot = Baskin.IsLoot(B);
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                {
                    var o = Baskin.CellAt(B, x, y).O;
                    if (o == null) continue;
                    GameObject go;
                    if (loot && Baskin.IsTarget(o.K) && lib.lootCrate != null) go = UnityEngine.Object.Instantiate(lib.lootCrate.gameObject, origin + RaidBoard3D.W(x, y), Quaternion.identity, root);
                    else if (o.K == "enkaz" && !lib.HasOwnPiece(o.K) && lib.rubble != null)
                    {
                        go = UnityEngine.Object.Instantiate(lib.rubble, origin + RaidBoard3D.W(x, y), Quaternion.Euler(0, (x * 37 + y * 53) % 360, 0), root);
                        go.transform.localScale = lib.FallbackScale(o.K);
                    }
                    else
                    {
                        // Kitin sivil sunucusu ve kopya dolabı (Ek5-S162 a) tahtanın kuralıyla
                        var piece = RaidBoard3D.ObjectPrefab(lib, kit, o.K, RaidBoard3D.LookOf(B, o, x, y));
                        if (piece == null) continue;
                        go = UnityEngine.Object.Instantiate(piece.gameObject, origin + RaidBoard3D.W(x, y), Quaternion.Euler(0, RaidBoard3D.ObjectYaw(o.K, x), 0), root);
                        if (!lib.HasOwnPiece(o.K)) go.transform.localScale = lib.FallbackScale(o.K);
                    }
                    go.name = $"{o.K} {x},{y}";
                    HideLabels(go);
                }
        }

        /// <summary>Gedik molozu tahtanın Sync'i gibi: yıkılan ve hâlâ zemin olan her karede duvar türünün yıkık modeli
        /// (<see cref="RaidRoomKit.SpawnBroken"/>; tür <see cref="RaidTileMask.SetupType(Baskin.BState,int,int)"/>, dönmeden), yıkığı olmayan kitte ve
        /// raf duvarında kitin molozu (<see cref="RaidPieceLibrary.BreachRubble"/>, yaw <see cref="RaidPieceLibrary.BreachRubbleYaw"/>); kitsiz
        /// çizimde varsayılan kitin yedeği.</summary>
        static void Breaches(Baskin.BState B, RaidPieceLibrary lib, RaidRoomKit kit, Transform root, Vector3 origin)
        {
            var useKit = kit != null ? kit : lib.defaultKit;
            var prefab = lib.BreachRubble(useKit, out var scale);
            if (B.Rubble == null) return;
            var template = lib.wall != null && lib.wall.TryGetComponent(out RaidTileSkin skin) ? skin.Body : null;
            foreach (var p in B.Rubble)
            {
                var cell = Baskin.CellAt(B, p.X, p.Y);
                if (cell.T == "wall") continue;
                int k = p.Y * Baskin.N + p.X;
                var go = !RaidTileMask.ShelfCell(B, p.X, p.Y) && useKit != null
                    ? useKit.SpawnBroken(RaidTileMask.SetupType(B, p.X, p.Y).Isolated, p.X, p.Y, root, origin + RaidBoard3D.W(p.X, p.Y), template) : null;
                if (go == null)
                {
                    if (prefab == null) continue;
                    go = UnityEngine.Object.Instantiate(prefab, origin + RaidBoard3D.W(p.X, p.Y), Quaternion.Euler(0, lib.BreachRubbleYaw(kit,k), 0), root);
                    go.transform.localScale = scale;
                    foreach (var c in go.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
                }
                go.name = $"Breach rubble {p.X},{p.Y}";
            }
        }

        /// <summary>Birimler tahtanın Sync'i gibi: yön <see cref="RaidBoard3D.UnitYaw"/> (makine niyetine); kabindeki ve tahtadan çıkan
        /// çizilmez.</summary>
        static void Units(Baskin.BState B, RaidPieceLibrary lib, Transform root, Vector3 origin)
        {
            var intents = Baskin.Intents(B).ToDictionary(i => i.Unit);
            foreach (var u in B.Units)
            {
                if (u.Out || u.Cab || (u.Dead && u.Side != 'p')) continue;
                var piece = lib.Unit(u.Type);
                if (piece == null) continue;
                var go = UnityEngine.Object.Instantiate(piece.gameObject, origin + RaidBoard3D.W(u.X, u.Y), Quaternion.Euler(0, RaidBoard3D.UnitYaw(u, intents.TryGetValue(u.Id, out var intent) ? intent : null), 0), root);
                go.name = $"{u.Type} #{u.Id}";
                HideLabels(go);
            }
        }

        static void HideLabels(GameObject go)
        {
            var labels = go.transform.Find("Labels");
            if (labels != null) labels.gameObject.SetActive(false);
        }

        static void Write(string path, Color[] px, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                tex.SetPixels(px);
                tex.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }
    }
}
