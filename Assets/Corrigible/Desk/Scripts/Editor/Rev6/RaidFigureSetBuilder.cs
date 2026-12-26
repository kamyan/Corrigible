using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using Corrigible.Game.Raid;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Figür takımını kurar (SonSalter_InsanFigurleri): hattın GLB'lerden ürettiği prefab'lardaki ağları, malzemeleri ve boş düğümleri
    /// (çapalar), kadro.json'daki kişileri <see cref="RaidFigureSet"/>'e yazar; yapı başına yedi ten malzemesi üretir. Tekrar koşmak
    /// güvenlidir. İnceleme kartının resimlerini de <see cref="RaidThumbLibrary"/>'ye yazar. Yollar projedekiyle aynı değilse aşağıdaki sabitleri
    /// düzelt.
    /// </summary>
    public static class RaidFigureSetBuilder
    {
        const string Prefabs = "Assets/Corrigible/Desk/Prefabs/Rev6Ek4/Baskin/figur/";
        const string SkinMaterials = "Assets/Corrigible/Desk/Art/Rev6/Ek4/Baskin/Materials/";
        const string CastPath = "Assets/Corrigible/Desk/Data/Sade/kadro_figur.json";
        const string Output = "Assets/Corrigible/Settings/RaidFigureSet.asset";
        const string Pictures = "Assets/Corrigible/Desk/Art/Rev6/InsanFigurleri";
        /// <summary>Makinelerin küçük resimleri (SonSalter_BaskinYenileme kucuk/): aynı kitaplığa girer, <c>thumb_&lt;tür&gt;</c>.</summary>
        const string MachinePictures = "Assets/Corrigible/Desk/Art/Rev6/BaskinYenileme/Kucuk";
        const string PicturesOutput = "Assets/Corrigible/Settings/RaidThumbLibrary.asset";

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        sealed class Cast { public Dictionary<string, string> ten; public Dictionary<string, Row> kisiler, birim; public Row bilinmeyen; }
        sealed class Row { public string bas, govde; public int ten; }

        [MenuItem("Corrigible/Rev6/Figür takımını kur")]
        public static void Build()
        {
            var cast = JsonConvert.DeserializeObject<Cast>(File.ReadAllText(CastPath));
            var set = AssetDatabase.LoadAssetAtPath<RaidFigureSet>(Output);
            bool fresh = set == null;
            if (fresh) set = ScriptableObject.CreateInstance<RaidFigureSet>();

            var bodies = new List<RaidFigureSet.Body>();
            var builds = new List<RaidFigureSet.Build>();
            foreach (string id in new[] { "K", "E" })
            {
                var nodes = Nodes("figur_govde_" + id, n => n.StartsWith(id + "_", StringComparison.Ordinal));
                foreach (var t in nodes) bodies.Add(Body(t));
                var m = nodes[0].GetComponent<MeshRenderer>().sharedMaterials; // ceket, ten, eşya, metal
                builds.Add(new RaidFigureSet.Build { id = id, jacket = m[0], gear = m[2], metal = m[3], skins = Skins(id, m[1], cast.ten) });
            }
            set.bodies = bodies.ToArray();
            set.builds = builds.ToArray();
            set.heads = Nodes("figur_bas", n => n.StartsWith("bas_", StringComparison.Ordinal))
                .Select(t => new RaidFigureSet.Head { id = t.name.Substring(4), mesh = MeshOf(t, 1), bandage = MeshOf(Child(t, "sargi"), 1) }).ToArray();
            set.kits = Nodes("figur_kit", n => n.StartsWith("asili_", StringComparison.Ordinal))
                .Select(t => { string kit = t.name.Substring(6); return new RaidFigureSet.Kit { id = kit, anchor = kit == "levye" ? "sirt" : kit == "emp" ? "kalca_sag" : "kalca_sol", mesh = MeshOf(t, 2) }; }).ToArray();
            set.people = cast.kisiler.Select(p => Person(p.Key, p.Value)).ToArray();
            set.units = cast.birim.Select(p => Person(p.Key, p.Value)).ToArray();
            set.unknown = Person("bilinmeyen", cast.bilinmeyen);

            foreach (var p in set.people.Concat(set.units))
                if (set.heads.All(h => h.id != p.head)) throw new InvalidOperationException("başı yok: " + p.id);
            if (fresh) AssetDatabase.CreateAsset(set, Output);
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssetIfDirty(set);
            BuildPictures();
            Debug.Log($"[Figür] {set.bodies.Length} gövde, {set.heads.Length} baş, {set.kits.Length} kit, {set.people.Length} kişi");
        }

        static void BuildPictures()
        {
            var library = AssetDatabase.LoadAssetAtPath<RaidThumbLibrary>(PicturesOutput);
            if (library == null) { library = ScriptableObject.CreateInstance<RaidThumbLibrary>(); AssetDatabase.CreateAsset(library, PicturesOutput); }
            var paths = AssetDatabase.FindAssets("t:Texture2D", new[] { Pictures, MachinePictures }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal).ToList();
            foreach (string path in paths)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer.textureType == TextureImporterType.Sprite && importer.mipmapEnabled) continue;
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                // 224 px yüksekliğindeki resim kartta 56 px: ara boylar mip ile
                importer.mipmapEnabled = true; importer.alphaIsTransparency = true; importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            library.sprites = paths.Select(AssetDatabase.LoadAssetAtPath<Sprite>).ToArray();
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);
        }

        static RaidFigureSet.Person Person(string id, Row r) => new RaidFigureSet.Person { id = id, head = r.bas, build = r.govde, skin = r.ten };

        static RaidFigureSet.Body Body(Transform t)
        {
            var body = new RaidFigureSet.Body { id = t.name, mesh = MeshOf(t, 4), armBandage = MeshOf(Child(t, "sargi"), 1) };
            var anchors = new List<RaidFigureSet.Anchor>();
            foreach (Transform c in t)
                if (c.GetComponent<MeshFilter>() == null) anchors.Add(new RaidFigureSet.Anchor { name = c.name, position = c.localPosition, rotation = c.localRotation });
            body.anchors = anchors.ToArray();
            if (!body.Find("bas", out _)) throw new InvalidOperationException("çapası yok: " + t.name + "/bas");
            return body;
        }

        /// <summary>Prefab'ın adı kurala uyan düğümleri; içe aktarıcı araya sahne düğümü koysa da bulunur.</summary>
        static List<Transform> Nodes(string prefab, Func<string, bool> match)
        {
            string path = Prefabs + prefab + ".prefab";
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (root == null) throw new FileNotFoundException(path);
            var list = root.GetComponentsInChildren<Transform>(true).Where(t => t != root.transform && match(t.name)).ToList();
            if (list.Count == 0) throw new InvalidOperationException("düğüm bulunamadı: " + path);
            return list;
        }

        static Transform Child(Transform t, string name)
        {
            foreach (Transform c in t) if (c.name == name) return c;
            throw new InvalidOperationException("düğüm yok: " + t.name + "/" + name);
        }

        static Mesh MeshOf(Transform t, int subMeshes)
        {
            var mesh = t.GetComponent<MeshFilter>() != null ? t.GetComponent<MeshFilter>().sharedMesh : null;
            if (mesh == null) throw new InvalidOperationException("ağ yok: " + t.name);
            if (mesh.subMeshCount != subMeshes) throw new InvalidOperationException($"{t.name}: {mesh.subMeshCount} alt ağ, beklenen {subMeshes}");
            if (!mesh.isReadable) throw new InvalidOperationException(t.name + ": ağ okunur değil (RaidPiece.RaycastModel okur)");
            return mesh;
        }

        /// <summary>Ten malzemeleri: GLB'nin tenli malzemesinin eşi, rengi kadro.json'dan.</summary>
        static Material[] Skins(string build, Material source, Dictionary<string, string> colours)
        {
            var skins = new Material[7];
            for (int i = 0; i < skins.Length; i++)
            {
                string path = SkinMaterials + $"figur_{build}_ten_{i + 1}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(source); AssetDatabase.CreateAsset(m, path); }
                else m.CopyPropertiesFromMaterial(source);
                ColorUtility.TryParseHtmlString(colours[(i + 1).ToString()], out var c);
                m.SetColor(BaseColor, c);
                EditorUtility.SetDirty(m);
                AssetDatabase.SaveAssetIfDirty(m);
                skins[i] = m;
            }
            return skins;
        }
    }
}
