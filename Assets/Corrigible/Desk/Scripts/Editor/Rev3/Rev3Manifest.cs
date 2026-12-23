using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.EditorTools;
using Newtonsoft.Json;
using UnityEngine;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Revizyon 3 model manifesti (Docs/UI_Siginak_Rev3/modeller/manifest/&lt;Model&gt;.json; README: modeller/README.md).
    /// Koordinatlar Unity: metre, x sağ, y yukarı, ön yüz −z. Parça pivotu model uzayında (<see cref="Part.pivotModel"/>) ve
    /// ebeveyne göre (<see cref="Part.pivotLocal"/>); yazı, çapa ve ışık konumları sıfır pozda model uzayında.
    /// <see cref="ProjectSources"/>'taki modellerin OBJ, MTL ve manifesti Docs'ta değil projede (git'te) durur.
    /// </summary>
    public sealed class Rev3Manifest
    {
        public const string Dir = DocsPaths.Root + "/UI_Siginak_Rev3/modeller";

        public string name, family, budget, origin, note;
        public Part[] parts = new Part[0];
        public Text[] texts = new Text[0];
        public Anchor[] anchors = new Anchor[0];
        public LightPoint[] lights = new LightPoint[0];
        public Place[] place = new Place[0];
        public int tris;
        public Box bbox;
        public Mat[] materials = new Mat[0];

        public sealed class Part
        {
            public string name, parent, kind, axis, note;
            public float[] pivotModel, pivotLocal, range;
            public float? rest;
        }

        public sealed class Text
        {
            public string name, part, role, font, align, sample, sampleEn, note;
            public float[] center, size, normal, up;
            public float? capMm;
        }

        public sealed class Anchor { public string name, part, note; public float[] pos; }

        public sealed class LightPoint { public string name, part, type, color, note; public float[] pos; public bool shadows; }

        public sealed class Place { public float[] pos, euler; public float? yaw; public string note; }

        public sealed class Box { public float[] min, max, size; }

        public sealed class Mat
        {
            public string key, hex, note, tex, emissive;
            public float rough, metal;
            public float? alpha, ei;
            public int tris;
        }

        public static Vector3 V(float[] a) => a == null || a.Length < 3 ? Vector3.zero : new Vector3(a[0], a[1], a[2]);
        public static Vector2 V2(float[] a) => a == null || a.Length < 2 ? Vector2.zero : new Vector2(a[0], a[1]);

        public Bounds Bounds => new Bounds((V(bbox.min) + V(bbox.max)) / 2, V(bbox.max) - V(bbox.min));

        /// <summary>
        /// Kaynağı projede duran modeller: model → OBJ, MTL ve manifestin (<c>&lt;Model&gt;.json</c>) klasörü. Sayaç rayı (22 Aralık 2026,
        /// SonSalter_SayacRayi; geliştiricinin kararı "Docs'a dokunma"): CounterRack bilerek değişti (FON kalktı, beş sayaç 1,2 kat); paketin
        /// yeni dosyaları projedeki OBJ'nin yanına kondu, <c>Docs/UI_Siginak_Rev3/modeller</c>'deki altı sayaçlı eski hâli tarih olarak kaldı.
        /// İçe aktarıcının kopyası kaynağın kendisi olduğundan <c>CopySource</c> dokunmaz; listede (<see cref="AllNames"/>) ad Docs'tan gelir.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> ProjectSources = new Dictionary<string, string>
        {
            ["CounterRack"] = "Assets/Corrigible/Desk/Art/Rev3/Models/desk",
        };

        static string SourceDir(string modelName, string docsSub) =>
            ProjectSources.TryGetValue(modelName, out var dir) ? dir : Dir + "/" + docsSub;

        public string ObjSource => SourceDir(name, "obj") + "/" + name + ".obj";
        public string MtlSource => SourceDir(name, "obj") + "/" + name + ".mtl";
        public string SheetPath => Dir + "/sayfa/" + name + ".jpg";
        public string ManifestSource => SourceDir(name, "manifest") + "/" + name + ".json";

        public static Rev3Manifest Load(string modelName) =>
            JsonConvert.DeserializeObject<Rev3Manifest>(File.ReadAllText(SourceDir(modelName, "manifest") + "/" + modelName + ".json"));

        public static IEnumerable<string> AllNames() =>
            Directory.GetFiles(Dir + "/manifest", "*.json").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n, StringComparer.Ordinal);

        public static List<Rev3Manifest> LoadAll() => AllNames().Select(Load).ToList();

        /// <summary>Baskının eski üç ailesi (Ek 4 · E6): Ek 4 ve Ek 5'in modelleri yerlerini aldı.</summary>
        static readonly HashSet<string> RetiredFamilies = new HashSet<string> { "raidkit", "raidpieces", "raidcivil" };

        /// <summary>O ailelerden prefab'ı ya da OBJ'si bugünkü baskında kullanılanlar.</summary>
        static readonly HashSet<string> KeptRaidModels = new HashSet<string>
        {
            "BoardBase", "SlidingShelf", "Tile", "WallBlock",
            "CeilingDebris", "GhostRing", "HitQuad", "MoveQuad", "NodeCabinet", "Tube", "WakePin",
            "EntryDoor_default",
        };

        /// <summary>Ek 4 · E6: projeden silinen model. Kaynağı pakette durur; içe aktarıcı bir daha kurmaz (malzeme kitaplığı etkilenmez).</summary>
        public bool Retired => RetiredFamilies.Contains(family) && !KeptRaidModels.Contains(name);

        /// <summary>Projede prefab'ı olan modeller (<see cref="Retired"/> olmayanlar).</summary>
        public static List<Rev3Manifest> LoadActive() => LoadAll().Where(m => !m.Retired).ToList();
    }
}
