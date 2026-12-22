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
    /// Ek 5 · Ek5-F2: K4 panosunun yeni parçalarının ortak mesh'leri ve malzemeleri, token <c>board.k4v8</c>'den (§2.2 ölçüleri, §2.3 renkleri) →
    /// <see cref="MeshDir"/> ve <see cref="Rev6Ek5BoardPapers.MaterialsDir"/>.
    /// <list type="bullet">
    /// <item><see cref="PaperMesh"/>: birim kâğıt (1 × 1 m, UV 0–1, yüzü −z); ölçü nesnenin ölçeğinde, ışık <see cref="BoardPaper"/>'da.</item>
    /// <item>Cepler (<see cref="PocketMesh"/>): dolgu, çerçeve ve üst iç gölge tek mesh'te; köşe rengi üçünün sRGB'deki karışımı.</item>
    /// <item>Gölgeler (<see cref="ShadowMesh"/>, <see cref="PinShadowMesh"/>): tuvalin shadowBlur'u, Gauss profili gölgelendiricide; kit kâğıdınınki
    /// kâğıdın üç boyunda (<see cref="KitPaperLayout"/>).</item>
    /// <item>Boş kit yuvası (<see cref="EmptySlotMesh"/>): dolgu ve kesik çerçeve tek mesh'te, 26 ve 22 px; İŞ EMRİ'nin boş yuvası ve boş tarif yeri de.</item>
    /// <item>İŞ EMRİ (Ek5-F6): eksik ve hedef yuvanın, damganın kesik kutuları (<see cref="OrderBoxMesh"/>), çizgisi, oku ve tiki (token <c>order.parts</c>).</item>
    /// <item>KİŞİ DOSYASI (Ek5-F7): kâğıdın ve fotoğrafın gölgesi, çizgisi, damganın kesik kutusu (<see cref="FolderStampMesh"/>), ustalığın üç kutusu
    /// (<see cref="SkillMesh"/>) ve fotoğrafın beyaz payı (token <c>folder.photo</c>).</item>
    /// <item>DEPO (Ek5-F8): hammadde ve kit kartının gölgeleri (<see cref="DepotSizes"/>), kartların altındaki raf ve iki dirseği tek mesh'te
    /// (<see cref="ShelfMesh"/>, <see cref="Shelf"/>): lambayı doğrudan alır, satır satır albedosu dokusunda.</item>
    /// <item>KARAKTER GELİŞTİRME (Ek5-F9, token <c>develop</c>): kâğıdın gölgesi, çizgisi, boş yuvanın kesik kutusu (<see cref="DevelopEmptyMesh"/>),
    /// sayacın boş ve dolu kutusu (<see cref="DevelopBoxMesh"/>, <see cref="DevelopBoxFullMesh"/>), değerler arasındaki ok (<see cref="DevelopArrowMesh"/>).</item>
    /// <item>Başlık kâğıdının iğnesi ışıklı kubbe (<see cref="DomeMesh"/>); kâğıdın kendisi <see cref="Rev6Ek5BoardProps"/>'ta (Ek5-F9c).</item>
    /// <item>Kapalı deste (Ek5-F5): üst kâğıdın ince çerçevesi (<see cref="DeckFrameMesh"/>), kâğıtlarının ve iğnesinin gölgesi. GÖZETİM'in üç kutusu
    /// (<see cref="WatchMesh"/>) tek mesh, ışıklı düz renkte (<see cref="Watch"/>); çizginin yarım pikselleri ayrı (<see cref="WatchEdgeMesh"/>).</item>
    /// <item>Eğik kâğıt (<see cref="EdgedPaperMesh"/>, token <c>edge</c>; Ek5-F12b): kâğıt 1 px içeri çekilmiş, çevresinde sürekli yumuşayan kenar şeridi.
    /// Üst bandın fişe düşen gölgesi ve fişin iğne gölgesi şeridin üstüne çizilir (<see cref="TintOver"/>).</item>
    /// <item>İğne (<see cref="PinMesh"/>): daire; radyal geçiş ayrıntı haritasında, ışık haritası koyu haritadan.</item>
    /// </list>
    /// Cep ve gölge <c>Corrigible/K4/BoardTint</c> ile çizilir (neden: gölgelendiricinin açıklaması). İdempotent; sahneye dokunmaz.
    /// </summary>
    public static class Rev6Ek5BoardParts
    {
        public const string PaperMesh = "e5_k4_kagit", PinMesh = "e5_k4_igne", PinShadowMesh = "e5_k4_igne_golge", DomeMesh = "e5_k4_kubbe",
            DeckFrameMesh = "e5_k4_deste_cerceve", DeckShadowMesh = "e5_k4_golge_deste", DeckPinShadowMesh = "e5_k4_igne_golge_deste", WatchMesh = "e5_k4_gozetim", WatchEdgeMesh = "e5_k4_gozetim_kenar",
            OrderRuleMesh = "e5_k4_emir_cizgi", OrderCheckMesh = "e5_k4_emir_tik", OrderArrowMesh = "e5_k4_emir_ok",
            FolderRuleMesh = "e5_k4_dosya_cizgi", FolderStampMesh = "e5_k4_dosya_damga", ShelfMesh = "e5_k4_raf",
            DevelopRuleMesh = "e5_k4_gelisim_cizgi", DevelopEmptyMesh = "e5_k4_gelisim_bos", DevelopBoxMesh = "e5_k4_gelisim_kutu", DevelopBoxFullMesh = "e5_k4_gelisim_kutu_dolu",
            DevelopArrowMesh = "e5_k4_gelisim_ok";

        public static string MeshDir => Rev6Ek5BoardPapers.Dir + "/Meshes";
        static string TintPath(JObject t) => Rev6Ek5BoardPapers.MaterialsDir + "/" + (string)t["tint"]["file"] + ".mat";
        static string PinPath(JObject t) => Rev6Ek5BoardPapers.MaterialsDir + "/" + (string)t["pin"]["file"] + ".mat";

        static string SlotPath(JObject t) => Rev6Ek5BoardPapers.MaterialsDir + "/" + (string)t["tint"]["slotFile"] + ".mat";
        /// <summary>Boş kit yuvasının malzemesi: saydam katman, cebin dolgusunun üstünden hesaplanır (<c>BoardTint</c>: _Under, _AboveInk).</summary>
        public static Material EmptySlotMaterial => AssetDatabase.LoadAssetAtPath<Material>(SlotPath(Rev6Ek5BoardPapers.Tokens()));
        public static Material Tint => AssetDatabase.LoadAssetAtPath<Material>(TintPath(Rev6Ek5BoardPapers.Tokens()));
        /// <summary><see cref="Tint"/>'in eğik kâğıdın kenar şeridinden sonra çizileni (token <c>edge.overFile</c>).</summary>
        public static Material TintOver => MaterialOf("edge.overFile");
        public static Material Pin => AssetDatabase.LoadAssetAtPath<Material>(PinPath(Rev6Ek5BoardPapers.Tokens()));
        /// <summary>GÖZETİM kutularının çizgisi ve dolgusu.</summary>
        public static Material Watch => MaterialOf("watch.file");
        /// <summary>DEPO'nun rafı ve dirsekleri (token <c>shelf</c>).</summary>
        public static Material Shelf => MaterialOf("shelf.file");
        static Material MaterialOf(string path) =>
            AssetDatabase.LoadAssetAtPath<Material>(Rev6Ek5BoardPapers.MaterialsDir + "/" + (string)Rev6Ek5BoardPapers.Tokens().SelectToken(path) + ".mat");
        /// <summary>Destenin j. kâğıdına (0 = en üstteki) üstündekilerden düşen gölge.</summary>
        public static string DeckShadeMesh(int j) => "e5_k4_deste_golgesi_" + j;
        public static Mesh Load(string mesh) => AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/" + mesh + ".asset");

        /// <summary>Ölçüsü verilen cebin (px) mesh adı.</summary>
        public static string PocketMesh(Vector2 px) => FormattableString.Invariant($"e5_k4_cep_{px.x:0}x{px.y:0}");
        /// <summary><paramref name="kind"/> (token <c>shadow.*</c>) gölgeli, ölçüsü verilen kâğıdın (px) gölge mesh'i; kökü kâğıdın ortası.</summary>
        public static string ShadowMesh(string kind, Vector2 px) => FormattableString.Invariant($"e5_k4_golge_{kind}_{px.x:0}x{px.y:0}");

        /// <summary>Ölçüsü verilen (px) eğik kâğıdın birim mesh'i: 0 kâğıt, 1 kenar şeridi; sınırları ve UV'si <see cref="PaperMesh"/> gibi 0–1.</summary>
        public static string EdgedPaperMesh(Vector2 px) => FormattableString.Invariant($"{PaperMesh}_{px.x:0}x{px.y:0}");

        /// <summary>Boş kit yuvasının (px) mesh adı; kökü yuvanın ortası.</summary>
        public static string EmptySlotMesh(Vector2 px) => FormattableString.Invariant($"e5_k4_bos_yuva_{px.x:0}x{px.y:0}");

        /// <summary>İŞ EMRİ'nin kesik kutusunun (token <c>order.frames</c>: missing, target yuva; short, done damga) mesh adı; kökü kutunun ortası.</summary>
        public static string OrderBoxMesh(string kind, Vector2 px) => FormattableString.Invariant($"e5_k4_emir_{kind}_{px.x:0}x{px.y:0}");

        /// <summary>Ustalığın üç kutusu, soldan <paramref name="full"/>'ü dolu; kökü ilk kutunun sol kenarı, satırın tabanında.</summary>
        public static string SkillMesh(int full) => "e5_k4_dosya_ustalik_" + full;

        /// <summary>KİŞİ DOSYASI'nın boyları (px): kâğıt, beyaz payıyla fotoğraf, damga.</summary>
        public static (Vector2 paper, Vector2 photo, Vector2 stamp) FolderSizes(JObject t)
        {
            var f = t["px"]["folder"];
            return (Size(f["paper"]), Size(f["portrait"]) + 2 * (float)t["folder"]["photo"]["margin"] * Vector2.one, Size(f["stamp"]));
        }

        /// <summary>İŞ EMRİ'nin boyları (px): geniş ve dar yuva, tarif kartı, damga.</summary>
        public static (Vector2 wide, Vector2 narrow, Vector2 recipe, Vector2 stamp) OrderSizes(JObject t)
        {
            var o = t["px"]["order"];
            var wide = Size(o["slot"]);
            return (wide, new Vector2((float)o["slot4"]["width"], wide.y), Size(o["recipe"]), new Vector2((float)o["missing"]["size"][0], (float)o["missing"]["size"][1]));
        }

        /// <summary>DEPO kartlarının boyları (px): hammadde kartı; kit kartı, deponun satır sayısına göre (<see cref="ItemDepotFace"/>: tasarımın sırası,
        /// sonra ızgara; <see cref="BoardLayout.DepotStack"/>, tema güncel olmalı).</summary>
        public static (Vector2 material, Vector2[] kit) DepotSizes(JObject t)
        {
            int most = BoardLayout.KitKinds.Length + BoardLayout.GearKinds.Length;
            return (Size(t["px"]["material"]["card"]), Enumerable.Range(1, most).GroupBy(BoardLayout.DepotShape)
                .Select(g => BoardLayout.DepotStack(0, g.First()).size * BoardLayout.PxPerMm).ToArray());
        }

        /// <summary>Kit kâğıdının mesh boyları (px), <see cref="ItemChipFace.ShadowHeight"/> sırasıyla: tek satır, üç kâğıtlı dizi, iki satır.</summary>
        public static Vector2[] KitSizes(JObject t)
        {
            var one = Size(t["px"]["kitPaper"]["tek0"]);
            return new[] { one, new Vector2(one.x, (float)t["kit"]["lowHeight"]), new Vector2(one.x, (float)t["kit"]["wrapHeight"]) };
        }

        [MenuItem("Corrigible/Rev6/Ek 5/K4 pano parçaları")]
        static void Menu() => Debug.Log("[Ek5] " + Build());

        public static string Build()
        {
            var t = Rev6Ek5BoardPapers.Tokens();
            Directory.CreateDirectory(MeshDir);
            BuildMaterials(t);
            var names = new List<string>();
            void Keep(Mesh m, string name) { Save(m, name); names.Add(name + " " + m.vertexCount); }

            Keep(Plate(), PaperMesh);
            foreach (var size in new[] { Size(t["px"]["slip"]["tek"]), Size(t["px"]["kitPaper"]["tek0"]) })
            {
                Keep(EdgedPlate(t["edge"], size), EdgedPaperMesh(size));
                var saved = Load(EdgedPaperMesh(size));
                saved.bounds = new Bounds(Vector3.zero, new Vector3(1, 1, 0));   // BoardPaper kâğıdın yerini mesh'in sınırından okur
                EditorUtility.SetDirty(saved);
                AssetDatabase.SaveAssetIfDirty(saved);
            }
            foreach (var size in Sizes(t["px"]["pocket"])) Keep(Pocket(t, size), PocketMesh(size));
            foreach (var band in ((JObject)t["px"]["band"]).Properties())
            {
                string kind = band.Name == "field" ? "field" : "band";
                string name = ShadowMesh(kind, Size(band.Value));
                if (names.All(n => !n.StartsWith(name + " "))) Keep(Shadow(t, kind, Size(band.Value)), name);
            }
            var kits = KitSizes(t);
            foreach (var size in kits) Keep(Shadow(t, "kit", size), ShadowMesh("kit", size));
            foreach (var size in kits.Take(2)) Keep(EmptySlot(t, size), EmptySlotMesh(size));
            float r = (float)t["pin"]["bandRadius"];
            Keep(Disc(32), PinMesh);
            Keep(PinShadow(t, r), PinShadowMesh);
            var deck = Size(t["px"]["deck"]["top"]);
            Keep(DeckShadow(t), DeckShadowMesh);
            for (int j = 1; j < (int)t["px"]["deck"]["count"]; j++) Keep(DeckShade(t, j), DeckShadeMesh(j));
            Keep(DeckFrame(t, deck), DeckFrameMesh);
            Keep(PinShadow(t, (float)t["deck"]["pin"]["r"]), DeckPinShadowMesh);
            Keep(WatchBoxes(t), WatchMesh);
            Keep(WatchEdges(t), WatchEdgeMesh);
            var (wide, narrow, recipe, stamp) = OrderSizes(t);
            Keep(Shadow(t, "order", Size(t["px"]["order"]["paper"])), ShadowMesh("order", Size(t["px"]["order"]["paper"])));
            foreach (var size in new[] { wide, narrow, recipe })
            {
                Keep(Shadow(t, "slot", size), ShadowMesh("slot", size));
                Keep(EmptySlot(t, size), EmptySlotMesh(size));
            }
            foreach (var (kind, sizes) in new[] { ("missing", new[] { wide, narrow }), ("target", new[] { wide, narrow }), ("short", new[] { stamp }), ("done", new[] { stamp }) })
                foreach (var size in sizes) Keep(ColouredBox(t, t["order"]["frames"][kind], size), OrderBoxMesh(kind, size));
            Keep(Rule(t, t["order"]["rule"], (float)t["px"]["order"]["rule"][2]), OrderRuleMesh);
            var tick = t["order"]["check"];
            Keep(Strokes(t, (tick["points"], (float)tick["width"])), OrderCheckMesh);
            var arrow = t["order"]["arrow"];
            Keep(Strokes(t, (arrow["shaft"], (float)arrow["width"]), (arrow["head"], (float)arrow["headWidth"])), OrderArrowMesh);
            var folder = FolderSizes(t);
            Keep(Shadow(t, "folder", folder.paper), ShadowMesh("folder", folder.paper));
            Keep(Shadow(t, "photo", folder.photo), ShadowMesh("photo", folder.photo));
            Keep(Rule(t, t["folder"]["rule"], (float)t["px"]["folder"]["rule"][2]), FolderRuleMesh);
            Keep(ColouredBox(t, t["folder"]["stamp"], folder.stamp), FolderStampMesh);
            for (int full = 1; full <= PersonFilePaperView.SkillTiers; full++) Keep(SkillBoxes(t, full), SkillMesh(full));
            var depot = DepotSizes(t);
            foreach (var size in depot.kit.Prepend(depot.material)) Keep(Shadow(t, "depot", size), ShadowMesh("depot", size));
            Keep(ShelfParts(t), ShelfMesh);
            var develop = t["px"]["develop"];
            var sheet = Size(develop["har"]);
            Keep(Shadow(t, "develop", sheet), ShadowMesh("develop", sheet));
            Keep(Rule(t, t["develop"]["rule"], sheet.x - 2 * (float)develop["slot"][0]), DevelopRuleMesh);
            Keep(DashedBox(t, Size(develop["slot"]), Hex(t["develop"]["empty"]["fill"]), Hex(t["develop"]["empty"]["ink"]), t["develop"]["empty"]), DevelopEmptyMesh);
            Keep(CountBox(t, false), DevelopBoxMesh);
            Keep(CountBox(t, true), DevelopBoxFullMesh);
            var step = t["develop"]["arrow"];
            Keep(Filled(t, Hex(t["colors"]["ok"]), step["shaft"], step["head"]), DevelopArrowMesh);
            var dome = new Rev6MeshKit();
            dome.Dome("kubbe", Vector3.zero, 0.5f, Quaternion.FromToRotation(Vector3.up, Vector3.back), 24, 6, (float)JObject.Parse(File.ReadAllText(SiginakThemeSetup.TokensPath)).SelectToken("board.k4.z.pinSquash"));
            Keep(dome.Build(DomeMesh), DomeMesh);
            return string.Join(", ", names) + " → " + MeshDir;
        }

        static Vector2 Size(JToken rect) => new Vector2((float)rect[2], (float)rect[3]);
        static IEnumerable<Vector2> Sizes(JToken rects) => ((JObject)rects).Properties().Select(p => Size(p.Value)).Distinct();

        // ---------------------------------------------------------------- malzemeler

        static void BuildMaterials(JObject t)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>((string)t["tint"]["shader"]);
            Rev6Ek5BoardPapers.Save(Rev6Ek5BoardPapers.Open(TintPath(t), shader, null));
            var over = Rev6Ek5BoardPapers.Open(Rev6Ek5BoardPapers.MaterialsDir + "/" + (string)t["edge"]["overFile"] + ".mat", shader, null);
            over.renderQueue = (int)t["edge"]["overQueue"];
            Rev6Ek5BoardPapers.Save(over);
            var slot = Rev6Ek5BoardPapers.Open(SlotPath(t), shader, null);
            slot.SetVector("_Under", Over(Vector4.zero, Hex(t["colors"]["pocketFill"])));
            slot.SetVector("_AboveInk", (Vector4)Hex(t["colors"]["paperShadow"]));
            Rev6Ek5BoardPapers.Save(slot);

            // İğne: grensiz ışıklı kâğıt malzemesi (koyu harita); üstten alta geçişin yerine radyal geçiş
            Rev6Ek5BoardPapers.Lit(PinPath(t), BoardPaperLight.BaseLinear(Hex(t["colors"]["pinLight"])).gamma,
                AssetDatabase.LoadAssetAtPath<Texture2D>(Rev6Ek5BoardPapers.TexturesDir + "/" + (string)t["light"]["mapDark"]), PinTexture(t));

            string share = Rev6Ek5BoardPapers.TexturesDir + "/" + (string)t["light"][(bool)t["watch"]["dark"] ? "mapDark" : "map"];
            Rev6Ek5BoardPapers.Lit(Rev6Ek5BoardPapers.MaterialsDir + "/" + (string)t["watch"]["file"] + ".mat", BoardPaperLight.BaseLinear(Hex(t["colors"]["watch"])).gamma,
                AssetDatabase.LoadAssetAtPath<Texture2D>(share), null);

            foreach (var part in ((JObject)t["order"]["parts"]).Properties().Select(p => p.Value).Append(t["folder"]["photo"]))
                Rev6Ek5BoardPapers.Lit(Rev6Ek5BoardPapers.MaterialsDir + "/" + (string)part["file"] + ".mat", BoardPaperLight.BaseLinear(Hex(t["colors"][(string)part["color"]] ?? part["color"])).gamma,
                    AssetDatabase.LoadAssetAtPath<Texture2D>(Rev6Ek5BoardPapers.TexturesDir + "/" + (string)t["light"][(bool)part["dark"] ? "mapDark" : "map"]), null);

            // Raf: lambayı doğrudan alan düz Lit, albedo dokusu
            Rev6Ek5BoardPapers.Lit(Rev6Ek5BoardPapers.MaterialsDir + "/" + (string)t["shelf"]["file"] + ".mat", Color.white, ShelfTexture(t), null);

            // Başlığın iğnesi: parlak kubbe
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var head = Rev6Ek5BoardPapers.Open(Rev6Ek5BoardPapers.MaterialsDir + "/" + (string)t["title"]["pinFile"] + ".mat", lit, null);
            head.SetColor("_BaseColor", Hex(t["title"]["pinLight"]));
            head.SetColor("_Color", Hex(t["title"]["pinLight"]));
            head.SetFloat("_Smoothness", 0.3f);
            Rev6Ek5BoardPapers.Save(head);
        }

        /// <summary>İğnenin radyal geçişi (tuval createRadialGradient: odak (−highlight·r, −highlight·r) r₀, dış daire r). Ayrıntı haritası ×2 okunur:
        /// değer = T⁻¹(renk) / T⁻¹(pinLight) / 2.</summary>
        static Texture2D PinTexture(JObject t)
        {
            var pin = t["pin"];
            int n = (int)pin["texturePx"];
            float r = (float)pin["bandRadius"], h = (float)pin["highlight"] * r, r0 = (float)pin["innerRadius"];
            Color a = Hex(t["colors"]["pinLight"]), b = Hex(t["colors"]["pinDark"]);
            var top = BoardPaperLight.BaseLinear(a);
            var tex = new Texture2D(n, n, TextureFormat.RGB24, false, false);
            var px = new Color[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    // y aşağı; merkezleri kayık iki dairenin geçişi: |p − c₀(1 − s)| = r₀ + s (r − r₀), en büyük s
                    float x = ((i + 0.5f) / n * 2 - 1) * r, y = (1 - (j + 0.5f) / n * 2) * r;
                    float dx = x + h, dy = y + h, dr = r - r0;
                    // p − c₀ + s c₀ → d + s·c (c = (−h, −h) tersine: merkez (0,0)'a gider)
                    float A = 2 * h * h - dr * dr, B = -(dx * h + dy * h) - r0 * dr, C = dx * dx + dy * dy - r0 * r0;
                    float disc = Mathf.Max(0, B * B - A * C);
                    float s = Mathf.Abs(A) < 1e-6f ? -C / (2 * B) : (-B - Mathf.Sqrt(disc)) / A;
                    var c = BoardPaperLight.BaseLinear(Color.Lerp(a, b, Mathf.Clamp01(s)));
                    px[j * n + i] = new Color(c.r / top.r * 0.5f, c.g / top.g * 0.5f, c.b / top.b * 0.5f).gamma;
                }
            tex.SetPixels(px);
            string path = Rev6Ek5BoardPapers.TexturesDir + "/" + (string)pin["texture"];
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return Import(path);
        }

        /// <summary>Rafın ve dirseklerinin kuşatan dikdörtgeni (px).</summary>
        public static Rect ShelfRect(JObject t)
        {
            var parts = t["px"]["shelf"]["brackets"].Append(t["px"]["shelf"]["rail"]).Select(RectOf).ToArray();
            return Rect.MinMaxRect(parts.Min(p => p.xMin), parts.Min(p => p.yMin), parts.Max(p => p.xMax), parts.Max(p => p.yMax));
        }

        static Rect RectOf(JToken r) => new Rect((float)r[0], (float)r[1], (float)r[2], (float)r[3]);

        /// <summary>Rafın albedosu, bir ekran pikseline bir doku pikseli: tahtanın satırları, altında dirseklerin soldan sağa geçişi.</summary>
        static Texture2D ShelfTexture(JObject t)
        {
            var px = t["px"]["shelf"];
            var all = ShelfRect(t);
            var rows = t["shelf"]["rows"].Select(Hex).ToArray();
            var brackets = px["brackets"].Select(RectOf).ToArray();
            var ramps = t["shelf"]["brackets"].Select(b => b.Select(Hex).ToArray()).ToArray();
            int w = Mathf.CeilToInt(all.width), h = Mathf.CeilToInt(all.height);
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float at = all.x + (x + 0.5f) * all.width / w;
                    int b = Mathf.Abs(at - brackets[0].center.x) < Mathf.Abs(at - brackets[1].center.x) ? 0 : 1;
                    float s = Mathf.Clamp(Mathf.InverseLerp(brackets[b].xMin, brackets[b].xMax, at) * ramps[b].Length - 0.5f, 0, ramps[b].Length - 1);
                    var c = y < rows.Length ? rows[y] : Color.Lerp(ramps[b][Mathf.FloorToInt(s)], ramps[b][Mathf.CeilToInt(s)], s % 1);
                    tex.SetPixel(x, h - 1 - y, c);
                }
            string path = Rev6Ek5BoardPapers.TexturesDir + "/" + (string)t["shelf"]["texture"];
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return Import(path);
        }

        /// <summary>K4 dokusunun içe aktarımı: sRGB, sıkıştırmasız (portreler yüksek nitelikli sıkıştırılır), kenarda kenetli; küçülen öğe için mip'li.</summary>
        public static Texture2D Import(string path, bool compress = false, bool mips = true)
        {
            AssetDatabase.ImportAsset(path);
            var im = (TextureImporter)AssetImporter.GetAtPath(path);
            im.textureType = TextureImporterType.Default;
            im.sRGBTexture = true;
            im.mipmapEnabled = mips;
            im.wrapMode = TextureWrapMode.Clamp;
            im.filterMode = FilterMode.Trilinear;
            im.npotScale = TextureImporterNPOTScale.None;
            im.alphaSource = TextureImporterAlphaSource.None;
            im.textureCompression = compress ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
            im.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------------------------------------------------------- mesh'ler (metre; px / pxPerMm / 1000)

        internal static float Metre(JObject t) => 0.001f / (float)t["pxPerMm"];

        static Mesh Plate() => new Mesh
        {
            vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) },
            normals = Enumerable.Repeat(Vector3.back, 4).ToArray(),
            tangents = Enumerable.Repeat(new Vector4(1, 0, 0, -1), 4).ToArray(),
            uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };

        /// <summary>
        /// Eğik kâğıt: ortası (alt mesh 0) her yandan <c>insetPx</c> içeride; kenar şeridi (alt mesh 1) ortanın 1 px altına girer, kâğıdın
        /// <c>reachPx</c> dışına taşar ve <c>liftMm</c> önde durur. UV kâğıdın 0–1'i, şeritte dışına uzanır: kapsamı shader oradan hesaplar.
        /// </summary>
        static Mesh EdgedPlate(JToken edge, Vector2 px)
        {
            float inset = (float)edge["insetPx"], reach = (float)edge["reachPx"], lift = (float)edge["liftMm"] / 1000;
            var v = new List<Vector3>();
            void Ring(float outward, float z)
            {
                var h = new Vector2(0.5f + outward / px.x, 0.5f + outward / px.y);
                v.AddRange(new[] { new Vector3(-h.x, -h.y, z), new Vector3(-h.x, h.y, z), new Vector3(h.x, h.y, z), new Vector3(h.x, -h.y, z) });
            }
            Ring(-inset, 0);
            Ring(reach, -lift);
            Ring(-inset - 1, -lift);
            var strip = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                int a = 4 + i, b = 4 + (i + 1) % 4;
                strip.AddRange(new[] { a, b, b + 4, a, b + 4, a + 4 });
            }
            var mesh = new Mesh { subMeshCount = 2 };
            mesh.SetVertices(v);
            mesh.SetUVs(0, v.Select(p => new Vector2(p.x + 0.5f, p.y + 0.5f)).ToList());
            mesh.SetNormals(Enumerable.Repeat(Vector3.back, v.Count).ToList());
            mesh.SetTangents(Enumerable.Repeat(new Vector4(1, 0, 0, -1), v.Count).ToList());
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.SetTriangles(strip, 1);
            return mesh;
        }

        /// <summary>Raf ve dirsekler; kökü kuşatan dikdörtgenin ortası, UV orada 0–1.</summary>
        static Mesh ShelfParts(JObject t)
        {
            var all = ShelfRect(t);
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            foreach (var r in t["px"]["shelf"]["brackets"].Append(t["px"]["shelf"]["rail"]).Select(RectOf))
            {
                int at = v.Count;
                foreach (var p in new[] { new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax) })
                {
                    v.Add(new Vector3(p.x - all.center.x, all.center.y - p.y) * Metre(t));
                    uv.Add(new Vector2((p.x - all.x) / all.width, (all.yMax - p.y) / all.height));
                }
                tri.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
            }
            return new Mesh
            {
                vertices = v.ToArray(), uv = uv.ToArray(), triangles = tri.ToArray(), normals = Enumerable.Repeat(Vector3.back, v.Count).ToArray(),
                tangents = Enumerable.Repeat(new Vector4(1, 0, 0, -1), v.Count).ToArray()
            };
        }

        /// <summary>Birim çaplı daire (yüzü −z), UV kuşatan karede 0–1.</summary>
        static Mesh Disc(int sides)
        {
            var v = new List<Vector3> { Vector3.zero };
            var tri = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float a = Mathf.PI * 2 * i / sides;
                v.Add(new Vector3(Mathf.Sin(a), Mathf.Cos(a)) * 0.5f);
                tri.AddRange(new[] { 0, 1 + i, 1 + (i + 1) % sides });
            }
            return new Mesh
            {
                vertices = v.ToArray(),
                normals = Enumerable.Repeat(Vector3.back, v.Count).ToArray(),
                tangents = Enumerable.Repeat(new Vector4(1, 0, 0, -1), v.Count).ToArray(),
                uv = v.Select(p => new Vector2(p.x + 0.5f, p.y + 0.5f)).ToArray(),
                triangles = tri.ToArray()
            };
        }

        /// <summary>Ön çarpımlı katmanların üst üste binmesi (tuval sırası: önce alttaki).</summary>
        static Vector4 Over(Vector4 under, Color layer, float share = 1)
        {
            float a = layer.a * share;
            return new Vector4(layer.r * a, layer.g * a, layer.b * a, a) + (1 - a) * under;
        }

        static Mesh Pocket(JObject t, Vector2 px)
        {
            var spec = t["pocket"];
            float f = (float)spec["frameWidth"], shade = (float)spec["shadeHeight"];
            Color fill = Hex(t["colors"]["pocketFill"]), frame = Hex(t["colors"]["pocketFrame"]), dark = Hex(t["colors"]["pocketShade"]);
            float[] xs = { 0, f, px.x - f, px.x }, ys = { 0, f, shade, px.y - f, px.y };
            var b = new TintMesh(Metre(t));
            for (int j = 0; j < ys.Length - 1; j++)
                for (int i = 0; i < xs.Length - 1; i++)
                {
                    bool edge = i == 0 || i == xs.Length - 2 || j == 0 || j == ys.Length - 2;
                    Vector4 At(float y)
                    {
                        var c = Over(Vector4.zero, fill);
                        if (edge) c = Over(c, frame);
                        return Over(c, dark, Mathf.Clamp01(1 - y / shade));
                    }
                    b.Quad(xs[i] - px.x / 2, ys[j] - px.y / 2, xs[i + 1] - px.x / 2, ys[j + 1] - px.y / 2, At(ys[j]), At(ys[j + 1]), Vector4.zero, Vector2.zero);
                }
            return b.Build();
        }

        /// <summary>Boş kit yuvası (tuval slipEmpty).</summary>
        static Mesh EmptySlot(JObject t, Vector2 px) => DashedBox(t, px, Hex(t["kit"]["empty"]["fill"]), Hex(t["kit"]["empty"]["ink"]), t["kit"]["empty"]);

        /// <summary>Rengi token <c>colors</c>'tan gelen kesik kutu (<c>order.frames</c>, <c>folder.stamp</c>).</summary>
        static Mesh ColouredBox(JObject t, JToken spec, Vector2 px)
        {
            Color ink = Hex(t["colors"][(string)spec["color"]]), fill = ink;
            fill.a = (float)spec["fillAlpha"];
            return DashedBox(t, px, fill, ink, spec);
        }

        /// <summary>Kesik çerçeveli kutu (tuval dashRect): dolgu ve üstünde kesik çizgi. Çizgi sol üst köşeden saat yönünde yürür, kesikler köşeden döner; aynı
        /// yere iki katman binmesin diye çerçeve şeridi kesik ve ara parçalarına bölünür. Çizginin kutudan taşan yarısında (inset 0) dolgu yoktur.
        /// <c>grid</c> (eğimsiz kutu): ortası piksel sınırına düşen çizgi, tuvalin kenar yumuşatması gibi iki tam satıra eşit payla çizilir; ince çizginin
        /// iki kenarı dört örnekli yumuşatmada farklı koyulukta çıkıyordu (Ek5-F12a).</summary>
        static Mesh DashedBox(JObject t, Vector2 px, Color fill, Color stroke, JToken spec)
        {
            bool grid = (bool?)spec["grid"] ?? false;
            float inset = (float)spec["inset"], half = grid ? 1 : (float)spec["line"] / 2, dash = (float)spec["dash"][0], period = dash + (float)spec["dash"][1];
            if (grid) stroke.a *= (float)spec["line"] / 2;
            float a = inset - half, b = inset + half, w = px.x - 2 * inset, h = px.y - 2 * inset;
            const bool ink = true, bed = false;
            var m = new TintMesh(Metre(t));
            void Cell(float x0, float y0, float x1, float y1, bool dashed)
            {
                float[] Cuts(float from, float to, float size) => new[] { from, to }.Concat(new[] { 0, size }.Where(s => s > from && s < to)).OrderBy(s => s).ToArray();
                float[] xs = Cuts(x0, x1, px.x), ys = Cuts(y0, y1, px.y);
                for (int j = 0; j + 1 < ys.Length; j++)
                    for (int i = 0; i + 1 < xs.Length; i++)
                    {
                        float x = (xs[i] + xs[i + 1]) / 2, y = (ys[j] + ys[j + 1]) / 2;
                        bool inside = x > 0 && x < px.x && y > 0 && y < px.y;
                        if (!inside && !dashed) continue;
                        var c = inside ? Over(Vector4.zero, fill) : Vector4.zero;
                        if (dashed) c = Over(c, stroke);
                        m.Quad(xs[i] - px.x / 2, ys[j] - px.y / 2, xs[i + 1] - px.x / 2, ys[j + 1] - px.y / 2, c, c, Vector4.zero, Vector2.zero);
                    }
            }
            // Kenar: from–to kenar boyunca px, start kenarın yoldaki başı, back yol ters yönde
            void Side(float from, float to, float start, float length, bool back, Action<float, float, bool> cell)
            {
                float Path(float s) => start + Mathf.Clamp(back ? length - (s - inset) : s - inset, 0, length);
                var cuts = new SortedSet<float> { from, to };
                for (float at = Mathf.Ceil(start / period) * period - period; at < start + length; at += period)
                    foreach (float p in new[] { at, at + dash })
                    {
                        float s = inset + (back ? length - (p - start) : p - start);
                        if (p > start && p < start + length && s > from && s < to) cuts.Add(s);
                    }
                var list = cuts.ToList();
                for (int i = 0; i + 1 < list.Count; i++)
                    cell(list[i], list[i + 1], Mathf.Repeat(Path((list[i] + list[i + 1]) / 2), period) < dash ? ink : bed);
            }
            Side(a, px.x - a, 0, w, false, (s, e, c) => Cell(s, a, e, b, c));
            Side(b, px.y - b, w, h, false, (s, e, c) => Cell(px.x - b, s, px.x - a, e, c));
            Side(a, px.x - a, w + h, w, true, (s, e, c) => Cell(s, px.y - b, e, px.y - a, c));
            Side(b, px.y - b, 2 * w + h, h, true, (s, e, c) => Cell(a, s, b, e, c));
            Cell(b, b, px.x - b, px.y - b, bed);
            if (a <= 0) return m.Build();
            Cell(0, 0, px.x, a, bed);
            Cell(0, px.y - a, px.x, px.y, bed);
            Cell(0, a, a, px.y - a, bed);
            Cell(px.x - a, a, px.x, px.y - a, bed);
            return m.Build();
        }

        /// <summary>Başlığın altındaki çizgi (kökü çizginin ortası): tuvalin piksel ızgarasında iki satıra eşit düşen kalınlık.</summary>
        static Mesh Rule(JObject t, JToken spec, float length)
        {
            float half = length / 2;
            var c = Over(Vector4.zero, Hex(spec), (float)spec["width"] / 2);
            var m = new TintMesh(Metre(t));
            m.Quad(-half, -1, half, 1, c, c, Vector4.zero, Vector2.zero);
            return m.Build();
        }

        /// <summary>Ustalığın üç kutusu (token <c>px.folder.skill</c>, <c>folder.skill</c>): ilk <paramref name="full"/>'ü mürekkep dolgu, kalanı ince
        /// çerçeve (tuval strokeRect: çizginin ortası kutunun yarım piksel içinde).</summary>
        static Mesh SkillBoxes(JObject t, int full)
        {
            var px = t["px"]["folder"]["skill"];
            float size = (float)px["box"], step = (float)px["boxStep"], top = -(float)px["boxTop"], half = (float)t["folder"]["skill"]["line"] / 2;
            Vector4 ink = Over(Vector4.zero, Hex(t["colors"]["ink"])), line = Over(Vector4.zero, Hex(t["folder"]["skill"]["ink"]));
            var m = new TintMesh(Metre(t));
            for (int k = 0; k < PersonFilePaperView.SkillTiers; k++)
            {
                float x = k * step;
                void Bar(float x0, float y0, float x1, float y1, Vector4 c) => m.Quad(x + x0, top + y0, x + x1, top + y1, c, c, Vector4.zero, Vector2.zero);
                if (k < full) { Bar(0, 0, size, size, ink); continue; }
                float a = 0.5f - half, b = 0.5f + half, c = size - b, d = size - a;
                Bar(a, a, d, b, line);
                Bar(a, c, d, d, line);
                Bar(a, b, b, c, line);
                Bar(c, b, d, c, line);
            }
            return m.Build();
        }

        /// <summary>Gelişim sayacının bir kutusu (kökü sol üst köşesi): tuval strokeRect, çizginin ortası kutunun yarım piksel içinde. Çizgi piksel
        /// ızgarasında ortada tam, iki yanında yarım örtülü halkadır. Dolu kutunun içinde mürekkep kare (token <c>develop.box</c>).</summary>
        static Mesh CountBox(JObject t, bool full)
        {
            var spec = t["develop"]["box"];
            float size = Size(t["px"]["develop"]["box"]).x, edge = ((float)spec["line"] - 1) / 2;
            Color ink = Hex(t["colors"]["ink"]);
            var m = new TintMesh(Metre(t));
            void Cell(float x, float y, float w, float h, float share)
            {
                var c = Over(Vector4.zero, ink, share);
                m.Quad(x, y, x + w, y + h, c, c, Vector4.zero, Vector2.zero);
            }
            for (int ring = -1; ring <= 1; ring++)   // dış, orta, iç
            {
                float far = size - ring, share = ring == 0 ? 1 : edge, corner = ring == 0 ? 1 : ring < 0 ? edge * edge : 1 - (1 - edge) * (1 - edge);
                foreach (float a in new[] { ring, far })
                {
                    Cell(ring + 1, a, far - ring - 1, 1, share);
                    Cell(a, ring + 1, 1, far - ring - 1, share);
                    Cell(ring, a, 1, 1, corner);
                    Cell(far, a, 1, 1, corner);
                }
            }
            float inset = (float)spec["fill"][0], side = (float)spec["fill"][1];
            if (full) Cell(inset, inset, side, side, 1);
            return m.Build();
        }

        /// <summary>Dolu çokgenler (px, y aşağı, kökten) saydam parça malzemesinde: her pikselin örtülen payı kadar renk, tuvalin kenar yumuşatması gibi
        /// (<see cref="Strokes"/>'un MSAA kenarı ince biçimi soluk çiziyordu). Kök tam pikselde durunca keskin.</summary>
        static Mesh Filled(JObject t, Color c, params JToken[] shapes)
        {
            const int fine = 32;
            var all = shapes.Select(s => s.Select(x => new Vector2((float)x[0], (float)x[1])).ToArray()).ToList();
            bool Covered(Vector2 at) => all.Any(p => Enumerable.Range(0, p.Length).Count(i =>
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Length];
                return a.y > at.y != b.y > at.y && at.x < a.x + (at.y - a.y) / (b.y - a.y) * (b.x - a.x);
            }) % 2 == 1);
            var m = new TintMesh(Metre(t));
            var points = all.SelectMany(p => p).ToList();
            for (int y = Mathf.FloorToInt(points.Min(p => p.y)); y < points.Max(p => p.y); y++)
                for (int x = Mathf.FloorToInt(points.Min(p => p.x)); x < points.Max(p => p.x); x++)
                {
                    int hit = Enumerable.Range(0, fine * fine).Count(k => Covered(new Vector2(x + (k % fine + 0.5f) / fine, y + (k / fine + 0.5f) / fine)));
                    if (hit == 0) continue;
                    var v = Over(Vector4.zero, c, hit / (float)(fine * fine));
                    m.Quad(x, y, x + 1, y + 1, v, v, Vector4.zero, Vector2.zero);
                }
            return m.Build();
        }

        /// <summary>Kırık çizgiler (px, y aşağı, kökten) düz mesh'te; her parça yarım kalınlık uzar, köşeler kapanır. UV kuşatan dikdörtgende 0–1
        /// (<see cref="BoardPaper"/>).</summary>
        static Mesh Strokes(JObject t, params (JToken points, float width)[] lines)
        {
            var v = new List<Vector2>();
            foreach (var (points, width) in lines)
            {
                var p = points.Select(x => new Vector2((float)x[0], -(float)x[1])).ToArray();
                for (int i = 0; i + 1 < p.Length; i++)
                {
                    Vector2 along = (p[i + 1] - p[i]).normalized * (width / 2), side = new Vector2(-along.y, along.x);
                    Vector2 from = i > 0 ? p[i] - along : p[i], to = i + 2 < p.Length ? p[i + 1] + along : p[i + 1];
                    v.AddRange(new[] { from - side, from + side, to + side, to - side });
                }
            }
            Vector2 min = new Vector2(v.Min(p => p.x), v.Min(p => p.y)), span = new Vector2(v.Max(p => p.x), v.Max(p => p.y)) - min;
            float m = Metre(t);
            return new Mesh
            {
                vertices = v.Select(p => new Vector3(p.x * m, p.y * m)).ToArray(),
                normals = Enumerable.Repeat(Vector3.back, v.Count).ToArray(),
                tangents = Enumerable.Repeat(new Vector4(1, 0, 0, -1), v.Count).ToArray(),
                uv = v.Select(p => new Vector2((p.x - min.x) / span.x, (p.y - min.y) / span.y)).ToArray(),
                triangles = Enumerable.Range(0, v.Count / 4).SelectMany(q => new[] { 0, 1, 2, 0, 2, 3 }.Select(n => 4 * q + n)).ToArray()
            };
        }

        /// <summary>Destenin üst kâğıdındaki ince çerçeve (tuval strokeRect; kökü kâğıdın ortası). Köşelerde iki katman binmez.</summary>
        static Mesh DeckFrame(JObject t, Vector2 px)
        {
            float half = (float)t["deck"]["frameWidth"] / 2, inset = (float)t["px"]["deck"]["frameInset"];
            Vector2 a = px / 2 - Vector2.one * (inset - half), b = px / 2 - Vector2.one * (inset + half);
            var c = Over(Vector4.zero, Hex(t["colors"]["deckFrame"]));
            var m = new TintMesh(Metre(t));
            void Bar(float x0, float y0, float x1, float y1) => m.Quad(x0, y0, x1, y1, c, c, Vector4.zero, Vector2.zero);
            Bar(-a.x, -a.y, a.x, -b.y);
            Bar(-a.x, b.y, a.x, a.y);
            Bar(-a.x, -b.y, -b.x, b.y);
            Bar(b.x, -b.y, a.x, b.y);
            return m.Build();
        }

        /// <summary>Destenin üstteki <paramref name="above"/> kâğıdından bir noktaya düşen gölge (tuval sırası); <paramref name="p"/> en üstteki kâğıdın
        /// ortasından px.</summary>
        static Vector4 DeckCast(JObject t, int above, Vector2 p)
        {
            var px = t["px"]["deck"];
            var spec = t["shadow"]["deck"];
            Vector2 half = Size(px["top"]) / 2, step = new Vector2((float)px["step"][0], (float)px["step"][1]), at = new Vector2((float)spec["offset"][0], (float)spec["offset"][1]);
            float sigma = (float)spec["blur"] / 2;
            Color ink = Hex(t["colors"]["paperShadow"]);
            var c = Vector4.zero;
            for (int k = above - 1; k >= 0; k--)
            {
                var q = p - at - step * k;
                c = Over(c, ink, Rev6Ek5PersonSlip.Soft(q.x, half.x, sigma) * Rev6Ek5PersonSlip.Soft(q.y, half.y, sigma));
            }
            return c;
        }

        static float[] Every(float from, float to, float step = 1)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt((to - from) / step));
            return Enumerable.Range(0, n + 1).Select(i => Mathf.Lerp(from, to, i / (float)n)).ToArray();
        }

        /// <summary>
        /// Destenin cebe düşen gölgesi (kökü en alttaki kâğıdın ortası): üç gölgenin toplamı tek mesh'te. <c>BoardTint</c> katmanları lambanın altında
        /// (ton eğrisinin tepesinde) üst üste binince tasarımdan koyu ve mor çıkıyordu. Kâğıdın arkasında kalan orta tek parça, kenarlar 1 px'lik ağ.
        /// </summary>
        static Mesh DeckShadow(JObject t)
        {
            var px = t["px"]["deck"];
            int count = (int)px["count"];
            var spec = t["shadow"]["deck"];
            Vector2 half = Size(px["top"]) / 2, low = new Vector2((float)px["step"][0], (float)px["step"][1]) * (count - 1);
            float reach = (float)spec["blur"] / 2 * (float)t["tint"]["shadowReach"];
            float[] Cuts(int axis)
            {
                float at = (float)spec["offset"][axis], h = half[axis];
                return Every(-h - low[axis] + at - reach, -h + reach).Concat(Every(h - reach, h + at + reach)).ToArray();
            }
            var m = new TintMesh(Metre(t));
            m.Grid(Cuts(0), Cuts(1), p => DeckCast(t, count, p + low), 0);
            return m.Build();
        }

        /// <summary>Destenin j. kâğıdının açıkta kalan sağ ve alt kenarına üsttekilerden düşen gölge (kökü o kâğıdın ortası). Kâğıdın rengi belli:
        /// tasarımın karışımı burada hesaplanır, mesh hazır çarpan taşır.</summary>
        static Mesh DeckShade(JObject t, int j)
        {
            var px = t["px"]["deck"];
            Vector2 half = Size(px["top"]) / 2, step = new Vector2((float)px["step"][0], (float)px["step"][1]), open = half - step;
            Color paper = Hex(t["colors"]["deckUnder"]), bare = BoardPaperLight.BaseLinear(paper);
            Vector4 Share(Vector2 p)
            {
                var c = DeckCast(t, j, p + step * j);
                var lit = BoardPaperLight.BaseLinear(new Color(c.x + (1 - c.w) * paper.r, c.y + (1 - c.w) * paper.g, c.z + (1 - c.w) * paper.b));
                return new Vector4(lit.r / bare.r, lit.g / bare.g, lit.b / bare.b, 1);
            }
            var m = new TintMesh(Metre(t));
            m.Grid(Every(open.x, half.x), Every(-half.y, half.y), Share, 3);
            m.Grid(Every(-half.x, open.x), Every(open.y, half.y), Share, 3);
            return m.Build();
        }

        /// <summary>GÖZETİM'in üç boş kutusunun çizgisi (tuval strokeRect; kökü ortadaki kutunun ortası): tam örttüğü pikseller, UV kuşatan dikdörtgende
        /// 0–1 (<see cref="BoardPaper"/>). Çizginin kalınlığı piksel ızgarasından <see cref="WatchEdges"/> kadar taşar.</summary>
        static Mesh WatchBoxes(JObject t)
        {
            var v = new List<Vector2>();
            WatchRing(t, 0, (r, _) => v.AddRange(new[] { new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMin) }));
            Vector2 half = new Vector2(v.Max(p => p.x), v.Max(p => p.y));
            float m = Metre(t);
            return new Mesh
            {
                vertices = v.Select(p => new Vector3(p.x * m, p.y * m)).ToArray(),
                normals = Enumerable.Repeat(Vector3.back, v.Count).ToArray(),
                tangents = Enumerable.Repeat(new Vector4(1, 0, 0, -1), v.Count).ToArray(),
                uv = v.Select(p => new Vector2(p.x / half.x + 1, p.y / half.y + 1) / 2).ToArray(),
                triangles = Enumerable.Range(0, v.Count / 4).SelectMany(q => new[] { 0, 1, 2, 0, 2, 3 }.Select(n => 4 * q + n)).ToArray()
            };
        }

        /// <summary>Kutu çizgisinin iki yanındaki yarım örtülü pikseller (tuvalin kenar yumuşatması), tasarımın karışımıyla. Işıklı opak çizginin kenarı
        /// burada yumuşamıyordu: lambanın altında mantarın doğrusal parlaklığı 1'in çok üstünde, örnek ortalaması çizgiyi yutuyordu.</summary>
        static Mesh WatchEdges(JObject t)
        {
            var b = new TintMesh(Metre(t));
            Color ink = Hex(t["colors"]["watch"]);
            float gain = (float)t["watch"]["edgeGain"];
            void Cell(Rect r, float share) { var c = Over(Vector4.zero, ink, share * gain); b.Quad(r.xMin, r.yMin, r.xMax, r.yMax, c, c, Vector4.zero, Vector2.zero); }
            WatchRing(t, 1, Cell);
            WatchRing(t, -1, Cell);
            return b.Build();
        }

        /// <summary>Her kutuda çizginin bir piksellik halkası: 0 çizginin ortasındaki, +1 dışındaki, −1 içindeki; hücre ve örtülen payı.</summary>
        static void WatchRing(JObject t, int ring, Action<Rect, float> cell)
        {
            var px = t["px"]["watch"];
            int count = (int)px["count"];
            float step = (float)px["step"], o = (float)px["first"][2] / 2 + ring, i = o - 1;
            float share = ring == 0 ? 1 : ((float)px["border"] - 1) / 2, corner = ring == 0 ? 1 : ring > 0 ? share * share : 1 - (1 - share) * (1 - share);
            for (int k = 0; k < count; k++)
            {
                float x = step * (k - (count - 1) / 2f);
                foreach (int s in new[] { -1, 1 })
                {
                    float a = s < 0 ? -o : i;
                    cell(new Rect(x - i, a, 2 * i, 1), share);
                    cell(new Rect(x + a, -i, 1, 2 * i), share);
                    foreach (float c in new[] { -o, i }) cell(new Rect(x + a, c, 1, 1), corner);
                }
            }
        }

        internal static Mesh Shadow(JObject t, string kind, Vector2 px)
        {
            var spec = t["shadow"][kind];
            float sigma = (float)spec["blur"] / 2, reach = sigma * (float)t["tint"]["shadowReach"];
            var at = new Vector2((float)spec["offset"][0], (float)spec["offset"][1]);
            var half = px / 2;
            var c = Over(Vector4.zero, Hex(spec["color"] ?? t["colors"]["paperShadow"]));
            var b = new TintMesh(Metre(t));
            float x0 = at.x - half.x - reach, x1 = at.x + half.x + reach, y0 = at.y - half.y - reach, y1 = at.y + half.y + reach;
            // Bandın alt kenarından taşan pay öne alınır: bandın altındaki kişi fişinin üst kenarına da düşsün (Ek5-F3). Yanlar arkada kalır,
            // komşu bandı karartmasın
            float over = (float?)spec["overMm"] ?? 0, cut = over > 0 ? half.y : y1;
            var form = new Vector4(half.x, half.y, sigma, 1);
            b.Quad(x0, y0, x1, cut, c, c, form, at);
            if (over > 0) b.Quad(x0, cut, x1, y1, c, c, form, at, -over / 1000);
            return b.Build();
        }

        internal static Mesh PinShadow(JObject t, float r)
        {
            var spec = t["shadow"]["pin"];
            float sigma = (float)spec["blur"] / 2, reach = r + sigma * (float)t["tint"]["shadowReach"];
            var at = new Vector2((float)spec["offset"][0], (float)spec["offset"][1]);
            var c = Over(Vector4.zero, Hex(t["colors"]["pinShadow"]));
            var b = new TintMesh(Metre(t));
            b.Quad(at.x - reach, at.y - reach, at.x + reach, at.y + reach, c, c, new Vector4(r, r, sigma, 2), at);
            return b.Build();
        }

        /// <summary>Nesnenin panoya düşen yumuşak gölgesi (token <c>*.shadow</c>; Ek5-F9b): her biçim (<see cref="Rev6Ek5BoardProps.Layer"/>'in örtmesi: poly, oval,
        /// line) kendi derinliğinde <c>cell</c> px'lik ağ; köşede katman, arası geçiş. Kökü model yereli (<paramref name="at"/>: K4 pikseli ve derinlik).</summary>
        internal static Mesh SoftShapes(JObject t, JToken shapes, Func<float, float, float, Vector3> at)
        {
            var v = new List<Vector3>();
            var c = new List<Color>();
            var tri = new List<int>();
            foreach (JObject s in shapes.OfType<JObject>().Where(x => !x.ContainsKey("_")))
            {
                var r = s["rect"];
                var cover = Rev6Ek5BoardProps.Layer.Cover(s, (float)s["soft"]);
                var ink = Hex(s["hex"] ?? t["colors"]["paperShadow"]);
                float alpha = (float)s["a"], cell = (float)s["cell"], z = (float)s["z"];
                float[] xs = Every((float)r[0], (float)r[2], cell), ys = Every((float)r[1], (float)r[3], cell);
                int n = v.Count;
                foreach (float y in ys)
                    foreach (float x in xs)
                    {
                        v.Add(at(x, y, z));
                        var l = Over(Vector4.zero, new Color(ink.r, ink.g, ink.b, 1), alpha * cover(new Vector2(x, y)));
                        c.Add(new Color(l.x, l.y, l.z, l.w));
                    }
                int w = xs.Length;
                for (int j = 0; j + 1 < ys.Length; j++)
                    for (int i = 0; i + 1 < w; i++)
                    {
                        int a = n + j * w + i;
                        if (c[a].a + c[a + 1].a + c[a + w].a + c[a + w + 1].a < 0.004f) continue;
                        tri.AddRange(new[] { a + w, a, a + 1, a + w, a + 1, a + w + 1 });
                    }
            }
            var m = new Mesh();
            m.SetVertices(v);
            m.SetNormals(v.Select(_ => Vector3.back).ToList());
            m.SetColors(c);
            m.SetUVs(0, v.Select(_ => Vector2.zero).ToList());
            m.SetUVs(1, v.Select(_ => Vector4.zero).ToList());
            m.SetTriangles(tri, 0);
            return m;
        }

        /// <summary><c>BoardTint</c>'in köşe verisi: COLOR ön çarpımlı sRGB katman, UV0 gölgenin ortasından px, UV1 (yarı boy, σ, tür).</summary>
        sealed class TintMesh
        {
            readonly float metre;
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Color> c = new List<Color>();
            readonly List<Vector2> local = new List<Vector2>();
            readonly List<Vector4> form = new List<Vector4>();
            readonly List<int> tri = new List<int>();

            public TintMesh(float metre) => this.metre = metre;

            /// <summary>Dikdörtgen (px, y aşağı, kökten); üst ve alt kenarın katmanı. <paramref name="z"/>: metre, öne doğru eksi.</summary>
            public void Quad(float x0, float y0, float x1, float y1, Vector4 top, Vector4 bottom, Vector4 f, Vector2 centre, float z = 0)
            {
                int n = v.Count;
                foreach (var (x, y, layer) in new[] { (x0, y1, bottom), (x0, y0, top), (x1, y0, top), (x1, y1, bottom) })
                {
                    v.Add(new Vector3(x * metre, -y * metre, z));
                    c.Add(new Color(layer.x, layer.y, layer.z, layer.w));
                    local.Add(new Vector2(x, y) - centre);
                    form.Add(f);
                }
                tri.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }

            /// <summary>Ağ: köşelerinde verilen katman (<paramref name="layer"/>: px → COLOR), hepsi <paramref name="kind"/> türünde.</summary>
            public void Grid(float[] xs, float[] ys, Func<Vector2, Vector4> layer, float kind)
            {
                int n = v.Count;
                foreach (float y in ys)
                    foreach (float x in xs)
                    {
                        var l = layer(new Vector2(x, y));
                        v.Add(new Vector3(x * metre, -y * metre, 0));
                        c.Add(new Color(l.x, l.y, l.z, l.w));
                        local.Add(new Vector2(x, y));
                        form.Add(new Vector4(0, 0, 0, kind));
                    }
                int w = xs.Length;
                for (int j = 0; j + 1 < ys.Length; j++)
                    for (int i = 0; i + 1 < w; i++)
                    {
                        int a = n + j * w + i;
                        tri.AddRange(new[] { a + w, a, a + 1, a + w, a + 1, a + w + 1 });
                    }
            }

            public Mesh Build()
            {
                var m = new Mesh();
                m.SetVertices(v);
                m.SetNormals(v.Select(_ => Vector3.back).ToList());
                m.SetColors(c);
                m.SetUVs(0, local);
                m.SetUVs(1, form);
                m.SetTriangles(tri, 0);
                return m;
            }
        }

        internal static void Save(Mesh mesh, string name)
        {
            mesh.name = name;
            mesh.RecalculateBounds();
            string path = MeshDir + "/" + name + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return;
            }
            EditorUtility.CopySerialized(mesh, old);
            old.name = name;
            if (old.isReadable) old.vertices = old.vertices;   // yüklü mesh'in çizim tamponu (Rev6Ek4RoomMeshes.SaveMeshAsset)
            EditorUtility.SetDirty(old);
            AssetDatabase.SaveAssetIfDirty(old);
        }

        /// <summary>Token rengi: "#RRGGBB" ya da {hex, alpha}.</summary>
        internal static Color Hex(JToken t)
        {
            string hex = t is JObject o ? (string)o["hex"] : (string)t;
            if (!ColorUtility.TryParseHtmlString(hex, out var c)) throw new InvalidOperationException("renk okunamadı: " + hex);
            if (t is JObject x) c.a = (float)x["alpha"];
            return c;
        }
    }
}
