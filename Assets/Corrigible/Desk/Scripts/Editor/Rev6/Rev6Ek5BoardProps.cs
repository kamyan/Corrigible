using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Ek 5 · Ek5-F9b: K4'teki kancada asılı TARİF DEFTERİ ile HURDA kutusunun mesh'leri, dokuları ve malzemeleri, token <c>board.k4v8.book</c> ve
    /// <c>board.k4v8.scrap</c>'ten (→ <see cref="Rev6Ek5BoardParts.MeshDir"/>, <see cref="Rev6Ek5BoardPapers.TexturesDir"/>, <see cref="Rev6Ek5BoardPapers.MaterialsDir"/>).
    /// <list type="bullet">
    /// <item><b>Biçim:</b> her yüz bir yama (<see cref="Patch"/>). Yeri token'da K4 karesinin pikseli ve derinliğidir; model yereline K4 kamerasıyla taşınır.</item>
    /// <item><b>Boya:</b> her nesnenin bir dokusu var; dokunun her noktası kendi K4 pikselinde token'ın boya katmanlarından hesaplanır (<see cref="Layer"/>:
    /// ızgara, çokgen, çizgi, oval, halka, aşınma, gren; sRGB'de karışır). Hedef karenin pikseli dokuya girmez, yalnız ölçülmüş değerler.</item>
    /// <item><b>Işık:</b> <c>Corrigible/K4/BoardLit</c>; albedo = T⁻¹(boya) · gain, ışık payı haritası 1 / (gain · bizim ışığımız) (ölçümün ürünü, EXR;
    /// F2b'nin yolu, ağırlığı <c>_K4BoardLight</c>: K4 dışında 0). Normaller kâğıtlarınki gibi −z: pay yalnız yere bağlı, küçük parçada da düzgün.</item>
    /// <item><b>Gölge:</b> nesneler gerçek zamanlı gölge atmaz; mantara, çerçeveye düşen yumuşak gölge <c>BoardTint</c> mesh'i (<c>*.shadow</c>).</item>
    /// </list>
    /// Ek5-F9c: üst sıranın levhaları ve başlık kâğıdı (<c>top</c>; aynı yol) ile panonun iki yanındaki çelik dikmeler (<c>posts</c>, <see cref="BuildPosts"/>).
    /// İdempotent; sahneye dokunmaz.
    /// </summary>
    public static class Rev6Ek5BoardProps
    {
        public const string ScrapMesh = "e5_k4_hurda", ScrapLidMesh = "e5_k4_hurda_kapak", ScrapPiecesMesh = "e5_k4_hurda_parca", ScrapShadowMesh = "e5_k4_hurda_golge",
            BookCoverMesh = "e5_k4_defter_kapak", BookPapersMesh = "e5_k4_defter_kagit", BookRingMesh = "e5_k4_defter_halka", BookSpineMesh = "e5_k4_defter_sirt",
            BookEdgeMesh = "e5_k4_defter_kenar", BookHookMesh = "e5_k4_defter_ip", BookShadowMesh = "e5_k4_defter_golge";
        public static string BookTabMesh(int i) => "e5_k4_defter_sekme_" + (i + 1);
        public const string BackMesh = "e5_k4_masaya_don", TitleMesh = "e5_k4_baslik_kagit", SlateMesh = "e5_k4_ust_levha", FlapMesh = "e5_k4_plan_kapak", PostsMesh = "e5_k4_dikme";

        /// <summary>Alt mesh sırası (HURDA gövdesi): 0 kutu, 1 duvar levhası ve plaka, 2 kalemlik. Üçü de aynı malzemede.</summary>
        public const int ScrapSubMeshes = 3;

        static JObject Tokens() => Rev6Ek5BoardPapers.Tokens();
        static JObject Root() => JObject.Parse(File.ReadAllText(SiginakThemeSetup.TokensPath));
        static Material Load(string node, string key = "file") =>
            AssetDatabase.LoadAssetAtPath<Material>(Rev6Ek5BoardPapers.MaterialsDir + "/" + (string)Tokens()[node][key] + ".mat");
        public static Material Book => Load("book");
        public static Material Scrap => Load("scrap");
        public static Material Top => Load("top");
        public static Material Posts => Load("posts");

        [MenuItem("Corrigible/Rev6/Ek 5/K4 defteri ve HURDA")]
        static void Menu() => Debug.Log("[Ek5] " + Build());

        public static string Build() => Build(null);

        /// <param name="dump">Verilirse yamaların köşeleri ve UV'leri buraya JSON yazılır (ışık payının ölçümü).</param>
        public static string Build(string dump)
        {
            var root = Root();
            var t = (JObject)root.SelectToken(Rev6Ek5BoardPapers.Node);
            Directory.CreateDirectory(Rev6Ek5BoardParts.MeshDir);
            var view = new View(root);
            var log = new List<string>();
            foreach (var atlas in new[] { BookAtlas(root, t, view), ScrapAtlas(root, t, view), TopAtlas(root, t, view) }) log.Add(atlas.Build(dump));
            foreach (string node in new[] { "book", "scrap" })
            {
                string name = node == "book" ? BookShadowMesh : ScrapShadowMesh;
                var mesh = Rev6Ek5BoardParts.SoftShapes(t, t[node]["shadow"], view.At);
                log.Add(name + " " + mesh.vertexCount);
                Rev6Ek5BoardParts.Save(mesh, name);
            }
            log.Add(BuildWear(t));
            log.Add(BuildPosts(root, t["posts"], view, dump));
            return string.Join("\n", log);
        }

        // ---------------------------------------------------------------- K4 görünüşü

        /// <summary>K4 kamerası (token <c>cameras.K4</c>; 1920 × 1080) ile model yereli arasında.</summary>
        public sealed class View
        {
            readonly Vector3 eye;
            readonly float focal;

            public View(JObject root)
            {
                var c = root["cameras"]["K4"];
                eye = new Vector3((float)c["localPos"][0], (float)c["localPos"][1], (float)c["localPos"][2]);
                focal = 540f / Mathf.Tan((float)c["fovV"] * 0.5f * Mathf.Deg2Rad);
            }

            /// <summary>K4 pikselinin <paramref name="z"/> derinliğindeki (model yereli) noktası.</summary>
            public Vector3 At(Vector2 px, float z)
            {
                float k = (z - eye.z) / focal;
                return new Vector3(eye.x + (px.x - 960f) * k, eye.y - (px.y - 540f) * k, z);
            }

            public Vector3 At(float x, float y, float z) => At(new Vector2(x, y), z);

            public Vector2 Px(Vector3 p)
            {
                float k = focal / (p.z - eye.z);
                return new Vector2(960f + (p.x - eye.x) * k, 540f - (p.y - eye.y) * k);
            }
        }

        // ---------------------------------------------------------------- defter

        static Atlas BookAtlas(JObject root, JObject t, View view)
        {
            var b = t["book"];
            var a = new Atlas(t, b, view);
            var pose = root.SelectToken("board.k4.book.hook.pos");
            float scale = (float)root.SelectToken("recipeBook.hookScale"), coverZ = (float)b["coverZ"];
            var at = new Vector3((float)pose[0], (float)pose[1], (float)pose[2]);
            var book = Matrix4x4.TRS(at, Quaternion.identity, Vector3.one * scale);
            var cover = book * Matrix4x4.Translate(new Vector3(0, 0, coverZ));
            float Z(JToken mm) => at.z + (float)mm * 0.001f * scale;   // defter yereli mm → model yereli z

            var front = b["cover"];
            float zf = Z(front["zMm"]);
            a.Mesh(BookCoverMesh, cover);
            a.Quad("cover", Rect(front["px"]), zf);

            a.Mesh(BookPapersMesh, cover);
            foreach (var p in b["papers"])
            {
                var c = p["px"].Select(Px).ToArray();
                float z = Z(p["zMm"]);
                a.Face((string)p["paint"], view.At(c[0], z), view.At(c[1], z), view.At(c[2], z), view.At(c[3], z), 1, 1, false);
                a.Back("paperBack", view.At(c[0], z), view.At(c[1], z), view.At(c[2], z), view.At(c[3], z));   // kapak açılınca görünen yüz
            }

            var ring = b["ring"];
            a.Mesh(BookRingMesh, cover);
            a.Tube("ring", Circle(view, ring, Z(ring["zMm"])), (float)ring["tubeMm"] / 1000f, 8, true);

            // Yuvarlak sırt: kapağın sol kenarından geriye kıvrılır; köke bağlı (açık defterde sol kapağın arkasında kalır)
            var spine = b["spine"];
            float r = (float)spine["radiusMm"] / 1000f, turn = (float)spine["turnDeg"] * Mathf.Deg2Rad;
            Vector3 top = view.At((float)front["px"][0], (float)front["px"][1], zf), bottom = view.At((float)front["px"][0], (float)front["px"][3], zf);
            a.Mesh(BookSpineMesh, book);
            a.Surface("spine", (u, v) =>
            {
                float phi = turn * (1 - u);
                return Vector3.Lerp(top, bottom, v) + new Vector3(-r * Mathf.Sin(phi), 0, r * (1 - Mathf.Cos(phi)));
            }, 8, 1, new Vector2(Mathf.Abs(r * turn) * 1150f, (float)front["px"][3] - (float)front["px"][1]), false);

            a.Mesh(BookEdgeMesh, book);
            var rim = b["rim"];
            a.Quad("rim", Rect(rim["px"]), Z(rim["zMm"]));
            a.Strip("ribbon", b["ribbon"]["left"], b["ribbon"]["right"], Z(b["ribbon"]["zMm"]), false);   // açık defterde yok, bu yüzden kapakta değil
            var pages = b["pages"];
            var q = pages["px"].Select(Px).ToArray();   // sol üst, sağ üst, sağ alt, sol alt
            float near = Z(pages["zMm"][0]), far = Z(pages["zMm"][1]);
            a.Face("pages", view.At(q[0], near), view.At(q[1], far), view.At(q[2], far), view.At(q[3], near), 1, 1, false);

            var hook = b["hook"];
            a.Mesh(BookHookMesh, Matrix4x4.identity);
            foreach (var part in hook["tubes"])
                a.Tube((string)part["paint"], part["path"].Select(p => view.At((float)p[0], (float)p[1], (float)p[2])).ToArray(), (float)part["px"] / 2 / 1130f, 10, (bool?)part["closed"] ?? false);
            foreach (var part in hook["discs"])
                a.Disc((string)part["paint"], view.At((float)part["at"][0], (float)part["at"][1], (float)part["at"][2]), (float)part["px"] / 2 / 1130f);

            var tabs = b["tabs"];
            for (int i = 0; i < tabs["px"].Count(); i++)
            {
                a.Mesh(BookTabMesh(i), Matrix4x4.Translate(TabCentre(root, t, view, i)) * Matrix4x4.Scale(Vector3.one * scale));
                a.Quad("tab", Rect(tabs["px"][i]), Z(tabs["zMm"]), true);
            }
            return a;
        }

        static Vector3 TabCentre(JObject root, JObject t, View view, int i)
        {
            float scale = (float)root.SelectToken("recipeBook.hookScale"), z = (float)root.SelectToken("board.k4.book.hook.pos[2]") + (float)t["book"]["tabs"]["zMm"] * 0.001f * scale;
            return view.At(Rect(t["book"]["tabs"]["px"][i]).center, z);
        }

        /// <summary>i. sekmenin ortası, defterin kök yerelinde (ölçeksiz).</summary>
        public static Vector3 TabLocal(int i)
        {
            var root = Root();
            var p = root.SelectToken("board.k4.book.hook.pos");
            return (TabCentre(root, (JObject)root.SelectToken(Rev6Ek5BoardPapers.Node), new View(root), i) - new Vector3((float)p[0], (float)p[1], (float)p[2])) / (float)root.SelectToken("recipeBook.hookScale");
        }

        static Vector3[] Circle(View view, JToken ring, float z)
        {
            const int n = 28;
            var c = Px(ring["at"]);
            float r = (float)ring["r"];
            return Enumerable.Range(0, n).Select(i => view.At(c + r * new Vector2(Mathf.Cos(Mathf.PI * 2 * i / n), Mathf.Sin(Mathf.PI * 2 * i / n)), z)).ToArray();
        }

        // ---------------------------------------------------------------- HURDA

        static Atlas ScrapAtlas(JObject root, JObject t, View view)
        {
            var s = t["scrap"];
            var a = new Atlas(t, s, view);
            var (x0, x1, y0, y1, zf, zb) = Rev6Ek4RoomMeshes.HurdaBody(root);
            a.Mesh(ScrapMesh, Matrix4x4.identity);
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
            a.Face("front", P(x0, y1, zf), P(x1, y1, zf), P(x1, y0, zf), P(x0, y0, zf), 1, 1, false);
            a.Face("side", P(x0, y1, zb), P(x0, y1, zf), P(x0, y0, zf), P(x0, y0, zb), 1, 1, false);
            a.Face("dark", P(x1, y1, zf), P(x1, y1, zb), P(x1, y0, zb), P(x1, y0, zf), 1, 1, false);
            a.Face("dark", P(x0, y0, zf), P(x1, y0, zf), P(x1, y0, zb), P(x0, y0, zb), 1, 1, false);
            // Kapak açılınca görünen üst yüz: ince kenar ve karanlık ağız (yutulan kart ağızdan iner)
            float rim = (float)s["mouth"]["rimMm"] / 1000f, lip = y1 + (float)s["mouth"]["liftMm"] / 1000f;
            a.Face("dark", P(x0, y1, zb), P(x1, y1, zb), P(x1, y1, zf), P(x0, y1, zf), 1, 1, false);
            a.Face("mouth", P(x0 + rim, lip, zb - rim), P(x1 - rim, lip, zb - rim), P(x1 - rim, lip, zf + rim), P(x0 + rim, lip, zf + rim), 1, 1, false);
            a.SubMesh();
            var back = s["back"];
            float zback = (float)back["z"];
            var br = Rect(back["px"]);
            // Görünen iki parçası: kutunun üstünde kalan bant ve solundaki şerit
            float below = (float)back["split"][1];
            a.Quad("back", UnityEngine.Rect.MinMaxRect(br.xMin, br.yMin, br.xMax, below), zback);
            a.Quad("back", UnityEngine.Rect.MinMaxRect(br.xMin, below, (float)back["split"][0], br.yMax), zback);
            Vector3 bl = view.At(br.xMin, br.yMin, zback), bh = view.At(br.xMax, br.yMax, zback);
            float wall = BoardLayout.FaceZ;
            a.Face("backSide", P(bl.x, bl.y, wall), P(bl.x, bl.y, zback), P(bl.x, bh.y, zback), P(bl.x, bh.y, wall), 1, 1, false);
            a.Face("dark", P(bh.x, bl.y, zback), P(bh.x, bl.y, wall), P(bh.x, bh.y, wall), P(bh.x, bh.y, zback), 1, 1, false);
            a.Face("backTop", P(bl.x, bl.y, wall), P(bh.x, bl.y, wall), P(bh.x, bl.y, zback), P(bl.x, bl.y, zback), 1, 1, false);
            foreach (var c in back["screws"]) a.Dome("screw", view.At((float)c[0], (float)c[1], zback), (float)back["screwPx"] / 2 / 1137f, 0.4f);
            var plate = s["plate"];
            a.Quad("plate", Rect(plate["px"]), zf - (float)plate["liftMm"] / 1000f);
            a.SubMesh();

            // Kalemlik: eliptik silindir, ağzı açık; dışı, içi ve ağzının kenarı
            var cup = s["cup"];
            var centre = new Vector3((float)cup["centre"][0], (float)cup["centre"][1], (float)cup["centre"][2]);
            float rx = (float)cup["radiusMm"][0] / 1000f, rz = (float)cup["radiusMm"][1] / 1000f, h = (float)cup["heightMm"] / 1000f, wallT = (float)cup["wallMm"] / 1000f;
            Vector3 Round(float angle, float y, float inset) => centre + new Vector3((rx - inset) * Mathf.Cos(angle), y, (rz - inset) * Mathf.Sin(angle));
            float Turn(float u) => Mathf.PI * (1 + u);   // ön yarı: −x'ten −z üzerinden +x'e
            var outer = new Vector2(80, 75);
            a.Surface("cup", (u, v) => Round(Mathf.Lerp(-Mathf.PI * 1.15f, Mathf.PI * 0.15f, u), h / 2 - v * h, 0), 24, 1, outer, false);
            a.Surface("cupIn", (u, v) => Round(Mathf.Lerp(Mathf.PI * 1.1f, -Mathf.PI * 0.1f, u), h / 2 - v * h * 0.9f, wallT), 24, 1, outer, false);
            a.Tube("cupRim", Enumerable.Range(0, 40).Select(i => Round(Turn(2 * i / 40f), h / 2, 0)).ToArray(), (float)cup["rimPx"] / 2 / 1210f, 6, true);
            a.Face("cupFloor", Round(Mathf.PI * 0.75f, -h * 0.4f, 0), Round(Mathf.PI * 0.25f, -h * 0.4f, 0), Round(-Mathf.PI * 0.25f, -h * 0.4f, 0), Round(-Mathf.PI * 0.75f, -h * 0.4f, 0), 1, 1, false);
            var clip = cup["clip"];
            a.Quad("clip", Rect(clip["px"]), (float)clip["z"]);
            foreach (var bolt in cup["bolts"])
            {
                Vector3 head = view.At((float)bolt["head"][0], (float)bolt["head"][1], (float)bolt["head"][2]), foot = view.At((float)bolt["foot"][0], (float)bolt["foot"][1], (float)bolt["foot"][2]);
                var up = (head - foot).normalized;
                float shaft = (float)bolt["shaftPx"] / 2 / 1200f, cap = (float)bolt["headPx"] / 2 / 1200f, thick = (float)bolt["capPx"] / 1200f;
                a.Tube((string)bolt["paint"], new[] { foot, head }, shaft, 10, false);
                a.Cap((string)bolt["paint"], head - up * thick, head, cap, 16);
            }
            var loop = cup["ring"];
            a.Tube("cupRing", Enumerable.Range(0, 32).Select(i =>
            {
                float g = Mathf.PI * 2 * i / 32;
                return view.At((float)loop["at"][0] + (float)loop["r"][0] * Mathf.Cos(g), (float)loop["at"][1] + (float)loop["r"][1] * Mathf.Sin(g), (float)loop["z"] - (float)loop["leanMm"] / 1000f * Mathf.Sin(g));
            }).ToArray(), (float)loop["px"] / 2 / 1210f, 8, true);

            // Kapak (köken menteşe)
            var hinge = Rev6Ek4RoomMeshes.HurdaLidPivot(root);
            float thickLid = (float)root.SelectToken("board.k4.hurda.lid.thickMm") / 1000f, over = (float)root.SelectToken("board.k4.hurda.lid.overhangMm") / 1000f;
            float l0 = x0 - over, l1 = x1 + over, ly = y1 + thickLid, lz = zf - over;
            a.Mesh(ScrapLidMesh, Matrix4x4.Translate(hinge));
            a.Face("lidTop", P(l0, ly, zb), P(l1, ly, zb), P(l1, ly, lz), P(l0, ly, lz), 1, 1, false);
            a.Face("lidFront", P(l0, ly, lz), P(l1, ly, lz), P(l1, y1, lz), P(l0, y1, lz), 1, 1, false);
            a.Face("side", P(l0, ly, zb), P(l0, ly, lz), P(l0, y1, lz), P(l0, y1, zb), 1, 1, false);
            a.Face("dark", P(l1, ly, lz), P(l1, ly, zb), P(l1, y1, zb), P(l1, y1, lz), 1, 1, false);
            a.Face("dark", P(l0, y1, lz), P(l1, y1, lz), P(l1, y1, zb), P(l0, y1, zb), 1, 1, false);

            // Kapağın üstündeki hurda: kapağın yerelinde, kapakla döner
            float eyeY = view.At(960, 540, 0).y;
            Vector3 OnLid(JToken p, float lift)   // kapağın üst yüzünden lift metre yukarıdaki nokta, K4 pikselinden
            {
                float drop = eyeY - (ly + lift), ky = (float)p[1] - 540f;
                var ray = view.At((float)p[0], (float)p[1], 0) - view.At(960, 540, 0);
                float k = -drop / ray.y;
                var eye = new Vector3((float)root.SelectToken("cameras.K4.localPos[0]"), eyeY, (float)root.SelectToken("cameras.K4.localPos[2]"));
                return eye + k * (view.At((float)p[0], (float)p[1], 0) - eye);
            }
            a.Mesh(ScrapPiecesMesh, Matrix4x4.Translate(hinge));
            foreach (var piece in s["pieces"])
            {
                string paint = (string)piece["paint"];
                float lift = (float)piece["heightMm"] / 1000f;
                if (piece["path"] != null) { a.Tube(paint, piece["path"].Select(p => OnLid(p, (float)piece["liftMm"] / 1000f)).ToArray(), lift, 8, false); continue; }
                var corners = piece["outline"].Select(p => OnLid(p, lift)).ToArray();   // üst yüzün köşeleri
                a.Slab(paint, corners, (float)piece["thickMm"] / 1000f);
            }
            return a;
        }

        // ---------------------------------------------------------------- üst sıra (Ek5-F9c)

        /// <summary>
        /// Panonun üst sırası (token <c>top</c>): MASAYA DÖN levhası, başlık kâğıdı, sürüm levhası ve PLAN kapağı. Dış çizgileri hedef karenin pikseli,
        /// vidaları, çıtaları ve kenar çizgileri boyada. Mesh'ler sahnedeki nesnelerin yerelinde: levhanın öne kayması (BackSign) ve kapağın dönmesi (Flap)
        /// aynı kalır. Kapağın arka yüzü (PLAN KİLİTLİ) menteşede dönmüş hâlinin yerinde boyanır ve ölçülür.
        /// </summary>
        static Atlas TopAtlas(JObject root, JObject t, View view)
        {
            var s = t["top"];
            var a = new Atlas(t, s, view);
            float face = BoardLayout.FaceZ;

            var mm = BoardLayout.Back;
            var back = BoardLayout.MmToLocal(mm.center, (float)root.SelectToken("board.k4.back.z"));
            a.Mesh(BackMesh, Matrix4x4.Translate(back));
            a.Plate("back", Rect(s["back"]["px"]), (float)s["back"]["z"], face);

            // Başlık kâğıdı: alt kenarı hafif kıvrık, sol alt köşesi dışarı; sahnedeki nesnesi birim kâğıttı (merkez, boy)
            var title = s["title"];
            var paper = root.SelectToken("board.layoutMm.header.title");
            var size = new Vector3((float)paper[2] / 1000f, (float)paper[3] / 1000f, 1);
            float z = BoardLayout.PaperZ;
            var centre = BoardLayout.MmToLocal(new Vector2((float)paper[0] + (float)paper[2] / 2, (float)paper[1] + (float)paper[3] / 2), z);
            Vector2[] left = title["left"].Select(Px).ToArray(), bottom = title["bottom"].Select(Px).ToArray();
            float top = left[0].y, right = bottom[bottom.Length - 1].x;
            a.Mesh(TitleMesh, Matrix4x4.TRS(centre, Quaternion.identity, size));
            a.Surface("title", (u, v) =>
            {
                float x = Mathf.Lerp(Along(left, v * (left[left.Length - 1].y - top) + top, true), right, u);
                return view.At(x, Mathf.Lerp(top, Along(bottom, x, false), v), z);
            }, 24, 8, new Vector2(right - left[0].x, bottom.Max(p => p.y) - top), false);

            a.Mesh(SlateMesh, Matrix4x4.identity);
            a.Plate("slate", Rect(s["slate"]["px"]), (float)s["slate"]["z"], face);

            var flap = BoardLayout.Flap;
            float depth = (float)root.SelectToken("board.k4.flap.depthMm") / 1000f;
            var hinge = BoardLayout.MmToLocal(new Vector2(flap.center.x, flap.y), (float)s["flap"]["hingeZ"]);
            float near = hinge.z - depth / 2, far = hinge.z + depth / 2;
            a.Mesh(FlapMesh, Matrix4x4.Translate(hinge));
            var open = Rect(s["flap"]["px"]);
            a.Plate("plan", open, near, far);
            foreach (var pin in s["flap"]["pins"])
                a.Dome((string)pin["paint"], view.At((float)pin["at"][0], (float)pin["at"][1], near), (float)pin["d"] / 2 / 1138f, 0.45f);
            Vector3 c0 = view.At(open.xMin, open.yMin, near), c1 = view.At(open.xMax, open.yMax, near);
            a.Back("planLocked", new Vector3(c0.x, c0.y, far), new Vector3(c1.x, c0.y, far), new Vector3(c1.x, c1.y, far), new Vector3(c0.x, c1.y, far));
            a.Pose(p => new Vector3(p.x, 2 * hinge.y - p.y, 2 * hinge.z - p.z));
            return a;
        }

        /// <summary>Kırık çizginin verilen y'deki x'i (<paramref name="byY"/>) ya da x'teki y'si.</summary>
        static float Along(Vector2[] line, float at, bool byY)
        {
            float K(Vector2 p) => byY ? p.y : p.x;
            float V(Vector2 p) => byY ? p.x : p.y;
            for (int i = 0; i + 1 < line.Length; i++)
                if (at <= K(line[i + 1]) || i + 2 == line.Length) return Mathf.Lerp(V(line[i]), V(line[i + 1]), Mathf.InverseLerp(K(line[i]), K(line[i + 1]), at));
            return V(line[0]);
        }

        // ---------------------------------------------------------------- dikmeler (Ek5-F9c)

        /// <summary>
        /// Panonun iki yanındaki zeytin çelik dikmeler (token <c>posts</c>): tabandan tavana, duvarın 5 mm önünde iki saç profil (dış yüz, kabartma, iç yüz).
        /// Yerleri K4 karesinin pikseli; iç yüzleri çerçevenin <c>gapMm</c> yanında (çerçevenin üstündeki açıklıkta duvarın başladığı piksel). Kesitte doku
        /// yeri K4'ün gördüğü genişlik: dış kenardan iç yüzün dibine. Doğal boya
        /// (<c>paint</c>) profilin boyunca tekrarlanan karoda, öbür pozlarda odanın ışığını alır. Tasarımın K4 karesindeki ışık ve çerçevenin gölgesi
        /// (<c>look</c>) ışık payı haritasında (<c>share</c>; ölçümün ürünü), yalnız K4'te.
        /// </summary>
        static string BuildPosts(JObject root, JToken s, View view, string dump)
        {
            var (o, _) = Rev6Ek4RoomMeshes.K4FrameRects(root);
            float zf = (float)s["z"]["face"], zb = (float)s["z"]["bead"], zw = (float)s["z"]["wall"], gap = (float)s["gapMm"] / 1000f;
            float y0 = (float)s["y"][0], y1 = (float)s["y"][1], tile = (float)s["tileM"];
            int tw = (int)s["tile"][0], th = (int)s["tile"][1], mw = (int)s["map"]["size"][0], mh = (int)s["map"]["size"][1];
            float m0 = (float)s["map"]["y"][0], m1 = (float)s["map"]["y"][1];
            const float pad = 0.04f;   // karonun her yarısında boşluk (u)
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var normals = new List<Vector3>();
            var tri = new List<int>();
            var spans = new (float outer, float inner, float from, float front, float to)[2];   // x (m); K4 pikselinde dış kenar, iç yüzün önü ve dibi
            for (int side = 0; side < 2; side++)
            {
                var px = s[side == 0 ? "left" : "right"];   // dış kenar, kabartmanın iki kenarı (K4 px)
                float outer = view.At((float)px[0], 540, zf).x, b0 = view.At((float)px[1], 540, zb).x, b1 = view.At((float)px[2], 540, zb).x;
                float inner = side == 0 ? o.xMin - gap : o.xMax + gap;
                float Sx(float x, float z) => view.Px(new Vector3(x, 1, z)).x;
                var span = spans[side] = (outer, inner, Sx(outer, zf), Sx(inner, zf), Sx(inner, zw));
                int half = side;
                float U(float x, float z) => (half + pad + Mathf.InverseLerp(span.from, span.to, Sx(x, z)) * (1 - 2 * pad)) / 2;
                void Q(float xa, float za, float xb, float zbb, Vector3 n)
                {
                    int f = v.Count;
                    foreach (var (x, z, y) in new[] { (xa, za, y0), (xa, za, y1), (xb, zbb, y1), (xb, zbb, y0) })
                    {
                        v.Add(new Vector3(x, y, z));
                        uv.Add(new Vector2(U(x, z), y / tile));
                        normals.Add(n);
                    }
                    bool turn = Vector3.Dot(Vector3.Cross(v[f + 1] - v[f], v[f + 2] - v[f]), n) < 0;
                    tri.AddRange(turn ? new[] { f, f + 2, f + 1, f, f + 3, f + 2 } : new[] { f, f + 1, f + 2, f, f + 2, f + 3 });
                }
                var away = side == 0 ? Vector3.left : Vector3.right;
                Q(outer, zw, outer, zf, away);
                Q(outer, zf, b0, zf, Vector3.back);
                Q(b0, zf, b0, zb, away);
                Q(b0, zb, b1, zb, Vector3.back);
                Q(b1, zb, b1, zf, -away);
                Q(b1, zf, inner, zf, Vector3.back);
                Q(inner, zf, inner, zw, -away);
            }
            var mesh = new Mesh();
            mesh.SetVertices(v);
            mesh.SetNormals(normals);
            mesh.SetTangents(v.Select(_ => new Vector4(1, 0, 0, -1)).ToList());
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            Rev6Ek5BoardParts.Save(mesh, PostsMesh);

            // Karo: x dış kenardan içe K4 pikseli, y karonun boyunca (iki dikmenin tohumu ayrı)
            float metre = 540f / Mathf.Tan((float)root["cameras"]["K4"]["fovV"] * 0.5f * Mathf.Deg2Rad) / (zf - (float)root["cameras"]["K4"]["localPos"][2]);   // px / m
            var pixels = new Color[tw * th];
            for (int side = 0; side < 2; side++)
            {
                var layers = s["paint"][side == 0 ? "left" : "right"].OfType<JObject>().Where(l => !l.ContainsKey("_")).Select(Layer.Of).ToArray();
                float width = Mathf.Abs(spans[side].to - spans[side].from);
                for (int j = 0; j < th; j++)
                    for (int i = 0; i < tw / 2; i++)
                    {
                        float a = Mathf.Clamp01(((i + 0.5f) / (tw / 2) - pad) / (1 - 2 * pad));
                        var at = new Vector2(a * width, (j + 0.5f) / th * tile * metre);
                        var c = Color.black;
                        foreach (var l in layers) c = l.Over(at, c);
                        pixels[(th - 1 - j) * tw + side * (tw / 2) + i] = c;
                    }
            }
            var tex = new Texture2D(tw, th, TextureFormat.RGB24, false, false);
            tex.SetPixels(pixels);
            string path = Rev6Ek5BoardPapers.TexturesDir + "/" + (string)s["texture"];
            Write(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            var albedo = Rev6Ek5BoardParts.Import(path, compress: true);
            var im = (TextureImporter)AssetImporter.GetAtPath(path);
            if (im.wrapMode != TextureWrapMode.Repeat || im.anisoLevel != 8) { im.wrapMode = TextureWrapMode.Repeat; im.anisoLevel = 8; im.SaveAndReimport(); }

            if (dump != null)
                Rev6Ek5BoardSurface.Dump(dump, (string)s["file"], mw, mh, s["look"], (i, j) =>
                {
                    float u = (i + 0.5f) / mw * 2;
                    int side = u < 1 ? 0 : 1;
                    float a = Mathf.Clamp01((u - side - pad) / (1 - 2 * pad));
                    var c = spans[side];
                    float x = Mathf.Lerp(c.from, c.to, a), depth = Mathf.Lerp(zf, zw, Mathf.InverseLerp(c.front, c.to, x));
                    return new Vector2(x, view.Px(new Vector3(c.inner, Mathf.Lerp(m1, m0, (j + 0.5f) / mh), depth)).y);
                });

            var m = Rev6Ek5BoardPapers.Open(Rev6Ek5BoardPapers.MaterialsDir + "/" + (string)s["file"] + ".mat", Shader.Find("Corrigible/K4/BoardLit"), null);
            m.SetTexture("_BaseMap", albedo);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Roughness", 1);
            m.SetFloat("_Metallic", 0);
            Rev6Ek5BoardSurface.Matte(m);
            string share = Rev6Ek5BoardPapers.TexturesDir + "/" + (string)s["share"];
            m.SetTexture("_ShareMap", File.Exists(share) ? Rev6Ek5BoardSurface.Import(share) : null);
            m.SetTextureScale("_ShareMap", new Vector2(1, tile / (m1 - m0)));   // UV0.y karo sayısı → haritanın 0–1'i; dışı kenarda sabit (K4 kadrajı dışı)
            m.SetTextureOffset("_ShareMap", new Vector2(0, -m0 / (m1 - m0)));
            Rev6Ek5BoardPapers.Save(m);
            return PostsMesh + " " + v.Count + " köşe; " + (string)s["texture"] + " " + tw + " × " + th;
        }

        /// <summary>Şablonun aşınması (token <c>scrap.stencilWear</c>): yüz dokusu; alfa = kalan boya. TMP yazının bütününe yayılır.</summary>
        static string BuildWear(JObject t)
        {
            var w = t["scrap"]["stencilWear"];
            int nx = (int)w["size"][0], ny = (int)w["size"][1];
            var layers = w["layers"].Select(l => Layer.Of((JObject)l)).ToArray();
            var tex = new Texture2D(nx, ny, TextureFormat.RGBA32, false, false);
            var px = new Color[nx * ny];
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    var c = Color.white;
                    foreach (var l in layers) c = l.Over(new Vector2(i + 0.5f, j + 0.5f), c);
                    px[(ny - 1 - j) * nx + i] = new Color(1, 1, 1, c.g);
                }
            tex.SetPixels(px);
            string path = Rev6Ek5BoardPapers.TexturesDir + "/" + (string)w["texture"];
            Write(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var im = (TextureImporter)AssetImporter.GetAtPath(path);
            im.sRGBTexture = true;
            im.alphaSource = TextureImporterAlphaSource.FromInput;
            im.alphaIsTransparency = true;
            im.wrapMode = TextureWrapMode.Repeat;   // TMP'nin paragraf eşlemesi son harfte 1'i aşıyor
            im.mipmapEnabled = true;
            im.npotScale = TextureImporterNPOTScale.None;
            im.textureCompression = TextureImporterCompression.Uncompressed;
            im.SaveAndReimport();
            return Path.GetFileName(path);
        }

        internal static void Write(string path, byte[] bytes)
        {
            if (File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(bytes)) return;
            File.WriteAllBytes(path, bytes);
        }

        static Vector2 Px(JToken p) => new Vector2((float)p[0], (float)p[1]);
        /// <summary>[x0, y0, x1, y1] (K4 px).</summary>
        static Rect Rect(JToken r) => UnityEngine.Rect.MinMaxRect((float)r[0], (float)r[1], (float)r[2], (float)r[3]);

        // ---------------------------------------------------------------- yamalar ve doku

        sealed class Patch
        {
            public string mesh, paint;
            public int sub, nu, nv;
            public Func<float, float, Vector3> at;   // u sağa, v aşağı; model yereli
            public Vector2 px;                       // K4'teki boyu
            public bool twoSided, flip, back;        // back: normali +z
            public Func<Vector3, Vector3> pose;      // boyanın okunduğu duruş (kilitli planın yüzü menteşede 180° dönünce görünür)
            public RectInt island;
        }

        /// <summary>Bir nesnenin yamaları: raf raf yerleşen doku adaları, boya, pay haritası ve mesh'ler.</summary>
        sealed class Atlas
        {
            const int Pad = 4;
            /// <summary>K4'te görünmeyen yüzlerin düz boyaları (küçük ada yeter).</summary>
            static readonly string[] Hidden = { "dark", "mouth" };
            readonly JObject t;
            readonly JToken node;
            readonly View view;
            readonly List<Patch> patches = new List<Patch>();
            readonly List<(string name, Matrix4x4 toModel)> meshes = new List<(string, Matrix4x4)>();
            readonly Dictionary<string, Layer[]> paints = new Dictionary<string, Layer[]>();
            int sub;

            public Atlas(JObject t, JToken node, View view) { this.t = t; this.node = node; this.view = view; }

            public void Mesh(string name, Matrix4x4 toModel) { meshes.Add((name, toModel)); sub = 0; }
            public void SubMesh() => sub++;

            void Add(string paint, Func<float, float, Vector3> at, int nu, int nv, Vector2 px, bool twoSided, bool flip = false) =>
                patches.Add(new Patch { mesh = meshes[meshes.Count - 1].name, sub = sub, paint = paint, at = at, nu = nu, nv = nv, px = px, twoSided = twoSided, flip = flip });

            public void Surface(string paint, Func<float, float, Vector3> at, int nu, int nv, Vector2 px, bool twoSided, bool flip = false) => Add(paint, at, nu, nv, px, twoSided, flip);

            public void Face(string paint, Vector3 a, Vector3 b, Vector3 c, Vector3 d, int nu, int nv, bool twoSided)
            {
                Vector2 pa = view.Px(a), pb = view.Px(b), pc = view.Px(c), pd = view.Px(d);
                var size = new Vector2(Mathf.Max((pb - pa).magnitude, (pc - pd).magnitude), Mathf.Max((pd - pa).magnitude, (pc - pb).magnitude));
                if (Hidden.Contains(paint)) size = Vector2.one * 4;
                Add(paint, (u, v) => Vector3.Lerp(Vector3.LerpUnclamped(a, b, u), Vector3.LerpUnclamped(d, c, u), v), nu, nv, size, twoSided);
            }

            /// <summary>Yüzü +z'ye bakan dörtgen (kapakla dönünce öne gelir): normali ve adası kendinin.</summary>
            public void Back(string paint, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Face(paint, a, b, c, d, 1, 1, false);
                var p = patches[patches.Count - 1];
                p.flip = p.back = true;
            }

            /// <summary>Son yama bu duruşta boyanır (model yereli → model yereli).</summary>
            public void Pose(Func<Vector3, Vector3> pose) => patches[patches.Count - 1].pose = pose;

            /// <summary>Levha: ön yüzü ve dört kenarı aynı boyada. <paramref name="px"/> levhanın K4'teki dış çizgisi; kameranın gördüğü kenar (kadrajın
            /// ortasına bakan) çizginin içinde kalır, yoksa levha kalınlığı kadar büyük görünürdü.</summary>
            public void Plate(string paint, Rect px, float front, float back)
            {
                float At(float v, float centre, bool low) => low == v < centre ? front : back;   // ortaya bakan kenar arka yüzden ölçülür
                float x0 = view.At(px.xMin, 540, At(px.xMin, 960, true)).x, x1 = view.At(px.xMax, 540, At(px.xMax, 960, false)).x;
                float y0 = view.At(960, px.yMin, At(px.yMin, 540, true)).y, y1 = view.At(960, px.yMax, At(px.yMax, 540, false)).y;
                Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
                Face(paint, P(x0, y0, front), P(x1, y0, front), P(x1, y1, front), P(x0, y1, front), 1, 1, false);
                Face(paint, P(x0, y0, back), P(x0, y0, front), P(x0, y1, front), P(x0, y1, back), 1, 1, false);
                Face(paint, P(x1, y0, front), P(x1, y0, back), P(x1, y1, back), P(x1, y1, front), 1, 1, false);
                Face(paint, P(x0, y0, back), P(x1, y0, back), P(x1, y0, front), P(x0, y0, front), 1, 1, false);
                Face(paint, P(x0, y1, front), P(x1, y1, front), P(x1, y1, back), P(x0, y1, back), 1, 1, false);
            }

            public void Quad(string paint, Rect px, float z, bool twoSided = false) =>
                Face(paint, view.At(px.xMin, px.yMin, z), view.At(px.xMax, px.yMin, z), view.At(px.xMax, px.yMax, z), view.At(px.xMin, px.yMax, z), 1, 1, twoSided);

            /// <summary>İki kenar çizgisi (aynı sayıda K4 noktası) arasında şerit.</summary>
            public void Strip(string paint, JToken left, JToken right, float z, bool twoSided)
            {
                Vector3[] a = left.Select(p => view.At((float)p[0], (float)p[1], z)).ToArray(), b = right.Select(p => view.At((float)p[0], (float)p[1], z)).ToArray();
                int n = a.Length - 1;
                Vector3 On(Vector3[] l, float v) { float s = Mathf.Clamp(v * n, 0, n); int i = Mathf.Min((int)s, n - 1); return Vector3.Lerp(l[i], l[i + 1], s - i); }
                Vector2 p0 = view.Px(a[0]), p1 = view.Px(a[n]);
                Add(paint, (u, v) => Vector3.Lerp(On(a, v), On(b, v), u), 1, n, new Vector2(Enumerable.Range(0, n + 1).Max(i => (view.Px(b[i]) - view.Px(a[i])).magnitude), (p1 - p0).magnitude), twoSided);
            }

            /// <summary>Kırık çizgi boyunca boru; doku boyunca u, çevresinde v.</summary>
            public void Tube(string paint, Vector3[] path, float radius, int sides, bool closed)
            {
                int n = closed ? path.Length : path.Length - 1;
                Vector3 Point(int i) => closed ? path[(i % path.Length + path.Length) % path.Length] : path[Mathf.Clamp(i, 0, path.Length - 1)];
                Vector3 Along(int i) => (Point(i + 1) - Point(i - 1)).normalized;
                Vector3 Ring(int i, float angle)
                {
                    var dir = Along(i);
                    var side = Vector3.Cross(dir, Vector3.back).normalized;
                    var front = Vector3.Cross(side, dir).normalized;
                    if (front.z > 0) { front = -front; }
                    return Point(i) + radius * (Mathf.Cos(angle) * front + Mathf.Sin(angle) * side);
                }
                float length = Enumerable.Range(0, n).Sum(i => (view.Px(Point(i + 1)) - view.Px(Point(i))).magnitude);
                Add(paint, (u, v) =>
                {
                    float s = u * n;
                    int i = Mathf.Min(Mathf.FloorToInt(s), n - 1);
                    float angle = Mathf.PI * 2 * v;
                    return Vector3.LerpUnclamped(Ring(i, angle), Ring(i + 1, angle), s - i);
                }, n, sides, new Vector2(length, Mathf.Max(4, radius * 2 * Mathf.PI * 1150f)), false, true);
            }

            /// <summary>Vida başı: alt kenarından üstüne kısa silindir ve üst kapak.</summary>
            public void Cap(string paint, Vector3 from, Vector3 to, float radius, int sides)
            {
                var up = (to - from).normalized;
                var x = Vector3.Cross(up, Vector3.forward).normalized;
                var z = Vector3.Cross(x, up).normalized;
                Vector3 Rim(float a) => radius * (Mathf.Cos(a) * x + Mathf.Sin(a) * z);
                Add(paint, (u, v) => Vector3.Lerp(to, from, v) + Rim(Mathf.PI * 2 * u), sides, 1, new Vector2(radius * 2 * Mathf.PI * 1200f, Mathf.Max(3, (to - from).magnitude * 1200f)), true);
                Add(paint, (u, v) => to + Rim(Mathf.PI * 2 * u) * (1 - v), sides, 1, new Vector2(radius * 2 * Mathf.PI * 1200f, radius * 1200f), true);
            }

            /// <summary>Yüzü −z'ye bakan daire.</summary>
            public void Disc(string paint, Vector3 centre, float radius) =>
                Add(paint, (u, v) => centre + radius * (1 - v) * new Vector3(-Mathf.Cos(Mathf.PI * 2 * u), Mathf.Sin(Mathf.PI * 2 * u), 0), 20, 1, new Vector2(radius * 2 * Mathf.PI * 1140f, radius * 1140f), false);

            /// <summary>Yassı kubbe (vida başı, −z'ye).</summary>
            public void Dome(string paint, Vector3 centre, float radius, float squash) =>
                Add(paint, (u, v) =>
                {
                    float e = Mathf.PI / 2 * v;
                    return centre + new Vector3(-Mathf.Cos(Mathf.PI * 2 * u) * Mathf.Cos(e) * radius, Mathf.Sin(Mathf.PI * 2 * u) * Mathf.Cos(e) * radius, -radius * squash * Mathf.Sin(e));
                }, 18, 4, new Vector2(radius * 2 * Mathf.PI * 1140f, radius * 1.2f * 1140f), false);

            /// <summary>Üst yüzü verilen (kapağa paralel) ince parça: üst yüz yelpaze, yanları aşağı iner.</summary>
            public void Slab(string paint, Vector3[] top, float height)
            {
                var mid = top.Aggregate(Vector3.zero, (s, p) => s + p) / top.Length;
                int n = top.Length;
                Vector3 On(float u) { float s = Mathf.Clamp(u * n, 0, n); int i = Mathf.Min((int)s, n - 1); return Vector3.Lerp(top[i], top[(i + 1) % n], s - i); }
                float round = Enumerable.Range(0, n).Sum(i => (view.Px(top[(i + 1) % n]) - view.Px(top[i])).magnitude);
                Add(paint, (u, v) => Vector3.Lerp(On(u), mid, v), n, 1, new Vector2(round, 14), true);
                Add(paint, (u, v) => On(u) - new Vector3(0, height * v, 0), n, 1, new Vector2(round, 8), true);
            }

            Layer[] Paint(string key)
            {
                if (paints.TryGetValue(key, out var l)) return l;
                var spec = node["paint"][key] ?? throw new InvalidOperationException("boya yok: " + key);
                return paints[key] = spec.Where(x => x is JObject o && !o.ContainsKey("_")).Select(x => Layer.Of((JObject)x)).ToArray();
            }

            /// <summary>Boyanın albedo çarpanı: <c>gains</c>'te kendi satırı (siyah levha 8 bitte ezilmesin, parlak kâğıt 1'i aşmasın), yoksa <c>gain</c>.</summary>
            float Gain(string paint) => (float)(node["gains"]?[paint] ?? node["gain"]);

            /// <summary>Yüzeyin düz rengi (<c>flat.&lt;boya&gt;</c>): karedeki ışığın yumuşak dağılımı boyadan ayrılır ve ışık payına kalır; albedoda yalnız ayrıntı
            /// durur, öbür pozlarda kâğıt kâğıt renginde görünür. Her noktanın albedo / boya oranı; satırı olmayan boyada null.</summary>
            Color[] Even(string paint, Color[] painted, int w, int h, float density)
            {
                if (node["flat"]?[paint] is not JObject flat) return null;
                Color even = Rev6Ek5BoardParts.Hex(flat["albedo"]).linear;
                float sigma = (float)flat["px"] * density;
                float[] Smooth(float[] a) => Rev6Ek5BoardSurface.Blur(a, w, h, sigma, sigma);
                var level = painted.Select(c => Mathf.Log(Mathf.Max(1e-5f, c.maxColorComponent))).ToArray();
                var near = Smooth(level);
                var weight = level.Select((v, i) => v > near[i] - 0.35f ? 1f : 1e-3f).ToArray();   // kenar çizgisi ve vida ortalamayı aşağı çekmesin
                var sum = Smooth(weight);
                var gain = new Color[painted.Length];
                for (int k = 0; k < 3; k++)
                {
                    int channel = k;
                    var low = Smooth(painted.Select((c, i) => Mathf.Log(Mathf.Max(1e-5f, c[channel], 0.25f * c.maxColorComponent)) * weight[i]).ToArray());
                    for (int i = 0; i < gain.Length; i++) gain[i][channel] = even[channel] / Mathf.Exp(low[i] / sum[i]);
                }
                return gain;
            }

            void Pack(int w, int h, float density)
            {
                foreach (var p in patches) p.island = new RectInt(0, 0, Mathf.Max(4, Mathf.CeilToInt(p.px.x * density)), Mathf.Max(4, Mathf.CeilToInt(p.px.y * density)));
                int x = Pad, y = Pad, row = 0;
                foreach (var p in patches.OrderByDescending(p => p.island.height).ThenByDescending(p => p.island.width))
                {
                    if (x + p.island.width + Pad > w) { x = Pad; y += row + 2 * Pad; row = 0; }
                    p.island.position = new Vector2Int(x, y);
                    x += p.island.width + 2 * Pad;
                    row = Mathf.Max(row, p.island.height);
                    if (y + row + Pad > h) throw new InvalidOperationException((string)node["file"] + ": yamalar dokuya sığmıyor (" + (y + row + Pad) + " > " + h + ")");
                }
            }

            public string Build(string dump)
            {
                int w = (int)node["atlas"][0], h = (int)node["atlas"][1];
                float density = (float)node["texelsPerPx"];
                Pack(w, h, density);
                float scale = BoardPaperLight.Scale;
                var pixels = new Color32[w * h];
                var place = dump == null ? null : new float[w * h * 3];   // her noktanın K4 pikseli ve yamasının sırası + 1
                var gain = dump == null ? null : new float[w * h * 3];    // albedo / T⁻¹(boya)
                for (int n = 0; n < patches.Count; n++)
                {
                    var p = patches[n];
                    var layers = Paint(p.paint);
                    float own = Gain(p.paint);
                    var r = p.island;
                    int iw = r.width + 2 * Pad, ih = r.height + 2 * Pad;
                    var painted = new Color[iw * ih];
                    for (int j = -Pad; j < r.height + Pad; j++)
                        for (int i = -Pad; i < r.width + Pad; i++)
                        {
                            var local = p.at(Mathf.Clamp01((i + 0.5f) / r.width), Mathf.Clamp01((j + 0.5f) / r.height));
                            var at = view.Px(p.pose != null ? p.pose(local) : local);
                            if (place != null) { int k = ((r.y + j) * w + r.x + i) * 3; place[k] = at.x; place[k + 1] = at.y; place[k + 2] = n + 1; }
                            var c = new Color(0.1f, 0.1f, 0.1f);
                            foreach (var l in layers) c = l.Over(at, c);
                            painted[(j + Pad) * iw + i + Pad] = BoardPaperLight.BaseLinear(c) * scale;
                        }
                    var even = Even(p.paint, painted, iw, ih, density);
                    for (int j = 0; j < ih; j++)
                        for (int i = 0; i < iw; i++)
                        {
                            int from = j * iw + i, x = r.x + i - Pad, y = r.y + j - Pad;
                            var g = even != null ? even[from] : Color.white * own;
                            var lin = painted[from] * g;
                            lin.a = 1;
                            pixels[(h - 1 - y) * w + x] = lin.gamma;
                            if (gain != null) for (int k = 0; k < 3; k++) gain[(y * w + x) * 3 + k] = g[k];
                        }
                }
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false, false);
                tex.SetPixels32(pixels);
                string path = Rev6Ek5BoardPapers.TexturesDir + "/" + (string)node["texture"];
                Write(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                var albedo = Rev6Ek5BoardParts.Import(path, mips: false);   // K4'te 2 piksel = 1 ekran pikseli; küçük kopya kenarları yumuşatır
                Materials(albedo);

                var log = new List<string>();
                var dumped = new JArray();
                foreach (var (name, toModel) in meshes)
                {
                    var toLocal = toModel.inverse;
                    var v = new List<Vector3>();
                    var uv = new List<Vector2>();
                    var normals = new List<Vector3>();
                    var subs = new List<List<int>>();
                    foreach (var p in patches.Where(p => p.mesh == name))
                    {
                        while (subs.Count <= p.sub) subs.Add(new List<int>());
                        int first = v.Count;
                        for (int j = 0; j <= p.nv; j++)
                            for (int i = 0; i <= p.nu; i++)
                            {
                                float fu = i / (float)p.nu, fv = j / (float)p.nv;
                                v.Add(p.at(fu, fv));
                                normals.Add(toLocal.MultiplyVector(p.back ? Vector3.forward : Vector3.back).normalized);
                                uv.Add(new Vector2((p.island.x + fu * p.island.width) / w, 1 - (p.island.y + fv * p.island.height) / h));
                            }
                        for (int j = 0; j < p.nv; j++)
                            for (int i = 0; i < p.nu; i++)
                            {
                                int a = first + j * (p.nu + 1) + i, b = a + 1, d = a + p.nu + 1, c = d + 1;
                                void Tri(int k, int l, int m)
                                {
                                    if (Vector3.Cross(v[l] - v[k], v[m] - v[k]).sqrMagnitude < 1e-16f) return;
                                    if (!p.flip || p.twoSided) subs[p.sub].AddRange(new[] { k, l, m });
                                    if (p.flip || p.twoSided) subs[p.sub].AddRange(new[] { k, m, l });
                                }
                                Tri(a, b, c);
                                Tri(a, c, d);
                            }
                        if (dump != null)
                            dumped.Add(new JObject
                            {
                                ["mesh"] = name, ["paint"] = p.paint, ["gain"] = Gain(p.paint), ["nu"] = p.nu, ["nv"] = p.nv, ["two"] = p.twoSided, ["flip"] = p.flip,
                                ["island"] = new JArray(p.island.x, p.island.y, p.island.width, p.island.height),
                                ["v"] = new JArray(v.Skip(first).SelectMany(q => new[] { (JToken)q.x, q.y, q.z }))
                            });
                    }
                    var mesh = new Mesh();
                    mesh.SetVertices(v.Select(q => toLocal.MultiplyPoint3x4(q)).ToList());
                    mesh.SetNormals(normals);
                    mesh.SetTangents(v.Select(_ => new Vector4(1, 0, 0, -1)).ToList());
                    mesh.SetUVs(0, uv);
                    mesh.subMeshCount = subs.Count;
                    for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
                    log.Add(name + " " + v.Count + " köşe " + subs.Sum(s => s.Count) / 3 + "△");
                    Rev6Ek5BoardParts.Save(mesh, name);
                }
                if (place != null)
                {
                    var bytes = new byte[place.Length * 4];
                    Buffer.BlockCopy(place, 0, bytes, 0, bytes.Length);
                    File.WriteAllBytes(dump + "/" + (string)node["file"] + "_yer.bin", bytes);
                    Buffer.BlockCopy(gain, 0, bytes, 0, bytes.Length);
                    File.WriteAllBytes(dump + "/" + (string)node["file"] + "_kazanc.bin", bytes);
                }
                if (dump != null) File.WriteAllText(dump + "/" + (string)node["file"] + ".json", new JObject { ["atlas"] = new JArray(w, h), ["gain"] = node["gain"], ["patches"] = dumped }.ToString(Newtonsoft.Json.Formatting.None));
                return (string)node["texture"] + " " + w + " × " + h + ": " + string.Join(", ", log);
            }

            void Materials(Texture2D albedo)
            {
                string share = Rev6Ek5BoardPapers.TexturesDir + "/" + (string)node["share"];
                var map = File.Exists(share) ? Rev6Ek5BoardSurface.Import(share) : null;
                Lit((string)node["file"], albedo, Color.white, map);
                var kinds = node.SelectToken("tabs.kinds");
                if (kinds == null) return;
                // Sekmenin dokusu beyaza göre boyanır; rengi malzemede (görünüm malzemeyi açılıma göre değiştirir, yeri mesh'te)
                foreach (var k in kinds) Lit((string)k["file"], albedo, Tint(k), map);
            }

            static Color Tint(JToken kind)
            {
                Color c = BoardPaperLight.BaseLinear(Rev6Ek5BoardParts.Hex(kind["color"])), white = BoardPaperLight.BaseLinear(Rev6Ek5BoardParts.Hex(kind["over"]));
                return new Color(c.r / white.r, c.g / white.g, c.b / white.b).gamma;
            }

            static void Lit(string file, Texture2D albedo, Color tint, Texture2D share)
            {
                var m = Rev6Ek5BoardPapers.Open(Rev6Ek5BoardPapers.MaterialsDir + "/" + file + ".mat", Shader.Find("Corrigible/K4/BoardLit"), null);
                m.SetTexture("_BaseMap", albedo);
                m.SetColor("_BaseColor", tint);
                m.SetTexture("_ShareMap", share);
                m.SetFloat("_Roughness", 1);
                m.SetFloat("_Metallic", 0);
                m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                Rev6Ek5BoardPapers.Save(m);
            }
        }

        // ---------------------------------------------------------------- boya

        /// <summary>Bir boya katmanı: K4 pikselinde örtme oranı ve renk, altındakinin üstüne sRGB'de biner (token <c>paint.*</c>).</summary>
        internal sealed class Layer
        {
            Func<Vector2, Color, Color> over;
            public Color Over(Vector2 p, Color under) => over(p, under);

            public static Layer Of(JObject l)
            {
                var layer = new Layer();
                if (l["grid"] != null) { layer.over = Grid(l); return layer; }
                if (l["grain"] != null)
                {
                    float cell = (float)l["grain"][0], amount = (float)l["grain"][1];
                    int seed = (int)l["seed"];
                    layer.over = (p, c) => { float k = 1 + amount * (Noise(p.x / cell, p.y / cell, seed) * 2 - 1); return new Color(c.r * k, c.g * k, c.b * k, c.a); };
                    return layer;
                }
                var hex = Rev6Ek5BoardParts.Hex(l["hex"]);
                float alpha = (float?)l["a"] ?? 1, soft = Mathf.Max(0.05f, (float?)l["soft"] ?? 0.35f);
                var cover = Cover(l, soft);
                layer.over = (p, c) => Color.Lerp(c, hex, alpha * cover(p));
                return layer;
            }

            /// <summary>Noktaya göre örtme (0–1).</summary>
            internal static Func<Vector2, float> Cover(JObject l, float soft)
            {
                float Edge(float inside) => 0.5f * (1 + Rev6Ek5PersonSlip.Erf(inside / (soft * 1.41421356f)));
                if (l["poly"] != null)
                {
                    var pts = l["poly"].Select(Px).ToArray();
                    return p => Edge(Inside(pts, p) ? Distance(pts, p, true) : -Distance(pts, p, true));
                }
                if (l["line"] != null)
                {
                    var pts = l["line"].Select(Px).ToArray();
                    float half = (float)l["w"] / 2;
                    return p => Edge(half - Distance(pts, p, false)) * Mathf.Clamp01(2 * half / (soft * 2.5f) + 0.3f);
                }
                if (l["oval"] != null)
                {
                    var o = l["oval"];
                    float cx = (float)o[0], cy = (float)o[1], rx = (float)o[2], ry = (float)o[3];
                    return p => Edge((1 - new Vector2((p.x - cx) / rx, (p.y - cy) / ry).magnitude) * Mathf.Min(rx, ry));
                }
                if (l["ring"] != null)
                {
                    var o = l["ring"];
                    float cx = (float)o[0], cy = (float)o[1], rx = (float)o[2], ry = (float)o[3], half = (float)l["w"] / 2;
                    float a0 = l["arc"] != null ? (float)l["arc"][0] : 0, a1 = l["arc"] != null ? (float)l["arc"][1] : 360;
                    return p =>
                    {
                        var q = new Vector2((p.x - cx) / rx, (p.y - cy) / ry);
                        float a = Mathf.Repeat(Mathf.Atan2(q.y, q.x) * Mathf.Rad2Deg - a0, 360);   // saat yönü, 0 = sağ
                        float span = a1 - a0, end = span >= 360 ? 1 : Mathf.Clamp01(Mathf.Min(a, span - a) / 12f + 0.5f) * (a <= span + 6 || a >= 354 ? 1 : 0);
                        return end * Edge(half - Mathf.Abs(q.magnitude - 1) * Mathf.Min(rx, ry));
                    };
                }
                if (l["wear"] != null)
                {
                    // Kenar boyunca kalkan boya: çizgiye yakınlık ile iki ölçekli gürültünün eşiği
                    var pts = l["wear"].Select(Px).ToArray();
                    float width = (float)l["w"], share = (float)l["cover"], cx = (float)l["cell"][0], cy = (float)l["cell"][1];
                    int seed = (int)l["seed"];
                    return p =>
                    {
                        float d = Distance(pts, p, false) / width;
                        if (d >= 1) return 0;
                        float n = 0.65f * Noise(p.x / cx, p.y / cy, seed) + 0.35f * Noise(p.x / cx * 2.7f, p.y / cy * 2.7f, seed + 17);
                        return Mathf.Clamp01((share * (1 - d * d) - n) / (0.12f * Mathf.Max(0.3f, soft)) + 0.5f);
                    };
                }
                if (l["specks"] != null)
                {
                    var rect = Rect(l["rect"]);
                    var rnd = new Hash((int)l["seed"]);
                    float r0 = (float)l["r"][0], r1 = (float)l["r"][1], stretch = (float?)l["stretch"] ?? 1;
                    var dots = Enumerable.Range(0, (int)l["specks"]).Select(_ =>
                        (at: new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, rnd.Next()), Mathf.Lerp(rect.yMin, rect.yMax, rnd.Next())), r: Mathf.Lerp(r0, r1, Mathf.Pow(rnd.Next(), 2.2f)), turn: rnd.Next() * Mathf.PI, k: Mathf.Lerp(1, stretch, rnd.Next()))).ToArray();
                    return p =>
                    {
                        float best = 0;
                        foreach (var s in dots)
                        {
                            var q = p - s.at;
                            if (q.sqrMagnitude > s.r * s.r * s.k * s.k * 6 + 4) continue;
                            q = new Vector2(q.x * Mathf.Cos(s.turn) + q.y * Mathf.Sin(s.turn), -q.x * Mathf.Sin(s.turn) + q.y * Mathf.Cos(s.turn));
                            float jag = 0.75f + 0.5f * Noise(p.x * 0.9f, p.y * 0.9f, 91);
                            best = Mathf.Max(best, Edge((1 - new Vector2(q.x / (s.r * s.k), q.y / s.r).magnitude) * s.r * jag));
                        }
                        return best;
                    };
                }
                throw new InvalidOperationException("boya katmanı tanınmadı: " + l.ToString(Newtonsoft.Json.Formatting.None));
            }

            static Func<Vector2, Color, Color> Grid(JObject l)
            {
                var r = Rect(l["grid"]);
                var rows = l["rows"].Select(x => x.Select(Rev6Ek5BoardParts.Hex).ToArray()).ToArray();
                int ny = rows.Length, nx = rows[0].Length;
                var clip = l["in"] == null ? null : Cover(new JObject { ["poly"] = l["in"] }, Mathf.Max(0.05f, (float?)l["soft"] ?? 0.35f));
                return (p, under) =>
                {
                    float x = Mathf.Clamp01(Mathf.InverseLerp(r.xMin, r.xMax, p.x)) * (nx - 1), y = Mathf.Clamp01(Mathf.InverseLerp(r.yMin, r.yMax, p.y)) * (ny - 1);
                    int i = Mathf.Min((int)x, Mathf.Max(0, nx - 2)), j = Mathf.Min((int)y, Mathf.Max(0, ny - 2)), i1 = Mathf.Min(i + 1, nx - 1), j1 = Mathf.Min(j + 1, ny - 1);
                    var c = Color.Lerp(Color.Lerp(rows[j][i], rows[j][i1], x - i), Color.Lerp(rows[j1][i], rows[j1][i1], x - i), y - j);
                    return clip == null ? c : Color.Lerp(under, c, clip(p));
                };
            }

            static bool Inside(Vector2[] p, Vector2 at)
            {
                bool odd = false;
                for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                    if (p[i].y > at.y != p[j].y > at.y && at.x < p[i].x + (at.y - p[i].y) / (p[j].y - p[i].y) * (p[j].x - p[i].x)) odd = !odd;
                return odd;
            }

            static float Distance(Vector2[] p, Vector2 at, bool closed)
            {
                float best = float.MaxValue;
                for (int i = 0; i + (closed ? 0 : 1) < p.Length; i++)
                {
                    Vector2 a = p[i], d = p[(i + 1) % p.Length] - a;
                    float s = d.sqrMagnitude < 1e-9f ? 0 : Mathf.Clamp01(Vector2.Dot(at - a, d) / d.sqrMagnitude);
                    best = Mathf.Min(best, (at - a - s * d).sqrMagnitude);
                }
                return Mathf.Sqrt(best);
            }

            static float Cell(int x, int y, int seed)
            {
                unchecked
                {
                    uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                    h = (h ^ (h >> 13)) * 1274126177;
                    return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
                }
            }

            static float Noise(float x, float y, int seed)
            {
                int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
                float u = x - i, v = y - j;
                u = u * u * (3 - 2 * u);
                v = v * v * (3 - 2 * v);
                return Mathf.Lerp(Mathf.Lerp(Cell(i, j, seed), Cell(i + 1, j, seed), u), Mathf.Lerp(Cell(i, j + 1, seed), Cell(i + 1, j + 1, seed), u), v);
            }

            sealed class Hash
            {
                readonly int seed;
                int n;
                public Hash(int seed) => this.seed = seed;
                public float Next() => Cell(n++, seed, 7);
            }
        }
    }
}
