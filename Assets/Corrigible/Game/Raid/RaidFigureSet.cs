using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Corrigible.Core;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// İnsan figürlerinin takımı (SonSalter_InsanFigurleri): gövdeler (yapı × duruş), başlar, gövdeye asılan kitler, malzemeler ve kadro
    /// tablosu. Editör aracı (RaidFigureSetBuilder) GLB'lerden ve kadro.json'dan doldurur. Kural değil, yalnız görünüş.
    /// </summary>
    [CreateAssetMenu(menuName = "Corrigible/Raid Figure Set", fileName = "RaidFigureSet")]
    public sealed class RaidFigureSet : ScriptableObject
    {
        /// <summary>GLB'deki boş düğüm, gövdenin ekseninde: bas, sirt, kalca_sag, kalca_sol, yuk, cikis, sirtta.</summary>
        [Serializable]
        public struct Anchor { public string name; public Vector3 position; public Quaternion rotation; }

        /// <summary>Yapı: K kadın, E erkek. Gövde ağının alt ağları sırayla 0 ceket, 1 ten, 2 eşya, 3 metal.</summary>
        [Serializable]
        public sealed class Build
        {
            public string id;
            public Material jacket, gear, metal;
            [Tooltip("Ten 1–7 (kadro.json › ten).")]
            public Material[] skins = new Material[7];
        }

        [Serializable]
        public sealed class Body
        {
            [Tooltip("K_levye_hazir, E_dustu…")]
            public string id;
            public Mesh mesh, armBandage;
            public Anchor[] anchors = Array.Empty<Anchor>();

            public bool Find(string name, out Anchor anchor)
            {
                foreach (var a in anchors) if (a.name == name) { anchor = a; return true; }
                anchor = new Anchor { rotation = Quaternion.identity };
                return false;
            }
        }

        [Serializable]
        public sealed class Head { public string id; public Mesh mesh, bandage; }

        /// <summary>Elde değilken gövdede duran kit ve asıldığı çapa. Alt ağları 0 eşya, 1 metal.</summary>
        [Serializable]
        public sealed class Kit { public string id, anchor; public Mesh mesh; }

        [Serializable]
        public sealed class Person
        {
            [Tooltip("Portre anahtarı (hazel) ya da adsız birimin türü (tek).")]
            public string id;
            public string head, build;
            [Range(1, 7)] public int skin = 3;
        }

        public Build[] builds = Array.Empty<Build>();
        public Body[] bodies = Array.Empty<Body>();
        public Head[] heads = Array.Empty<Head>();
        public Kit[] kits = Array.Empty<Kit>();
        [Tooltip("Kadro: 74 kişi (kadro.json › kisiler).")]
        public Person[] people = Array.Empty<Person>();
        [Tooltip("Adsız birimler: tek, emp, ana, maden, duman (kadro.json › birim).")]
        public Person[] units = Array.Empty<Person>();
        [Tooltip("Listede olmayan ad (kadro.json › bilinmeyen).")]
        public Person unknown;

        Dictionary<string, Body> bodyIndex;
        Dictionary<string, Head> headIndex;
        Dictionary<string, Kit> kitIndex;
        Dictionary<string, Person> peopleIndex, unitIndex;

        void OnEnable() => bodyIndex = null;
        void OnValidate() => bodyIndex = null;

        void Index()
        {
            if (bodyIndex != null) return;
            bodyIndex = Map(bodies, b => b.id);
            headIndex = Map(heads, h => h.id);
            kitIndex = Map(kits, k => k.id);
            peopleIndex = Map(people, p => p.id);
            unitIndex = Map(units, p => p.id);
        }

        static Dictionary<string, T> Map<T>(T[] list, Func<T, string> key)
        {
            var d = new Dictionary<string, T>(StringComparer.Ordinal);
            if (list != null) foreach (var x in list) if (x != null && !string.IsNullOrEmpty(key(x))) d[key(x)] = x;
            return d;
        }

        /// <summary>Yapının duruşu (K, levye_hazir); yoksa kitsizi; o da yoksa null.</summary>
        public Body BodyOf(string build, string pose, bool spent = false)
        {
            Index();
            if (bodyIndex.TryGetValue(build + "_" + pose, out var b)) return b;
            return bodyIndex.TryGetValue(build + (spent ? "_kitsiz_sakin" : "_kitsiz_hazir"), out b) ? b : null;
        }

        public Head HeadOf(string id) { Index(); return id != null && headIndex.TryGetValue(id, out var h) ? h : null; }
        public Kit KitOf(string id) { Index(); return id != null && kitIndex.TryGetValue(id, out var k) ? k : null; }

        public Build BuildOf(string id)
        {
            foreach (var b in builds) if (b.id == id) return b;
            return null;
        }

        /// <summary>Birimin kişisi: kadroda adından, adsız birimde türünden; bilinmeyen ad <see cref="unknown"/>.</summary>
        public Person PersonOf(Baskin.Unit u)
        {
            Index();
            if (u.Type != Baskin.FieldType) return unitIndex.TryGetValue(u.Type, out var t) ? t : unknown;
            return peopleIndex.TryGetValue(KeyOf(u.PersonName), out var p) ? p : unknown;
        }

        /// <summary>Gövdenin malzemeleri, alt ağ sırasıyla.</summary>
        public Material[] MaterialsOf(string build, int skin)
        {
            var b = BuildOf(build);
            return b == null ? Array.Empty<Material>() : new[] { b.jacket, b.skins[Mathf.Clamp(skin, 1, b.skins.Length) - 1], b.gear, b.metal };
        }

        /// <summary>Adın portre anahtarı (PortraitLibrary.KeyOf'un kuralı; o sınıf Desk derlemesinde): küçük harf, sondaki sayı eki düşer.</summary>
        public static string KeyOf(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string s = name.Trim();
            int digits = s.Length;
            while (digits > 0 && char.IsDigit(s[digits - 1])) digits--;
            if (digits < s.Length && digits > 0 && char.IsWhiteSpace(s[digits - 1])) s = s.Substring(0, digits - 1);
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                char f = c >= 'A' && c <= 'Z' ? (char)(c + 32) : c;
                if (f >= 'a' && f <= 'z' || f >= '0' && f <= '9') sb.Append(f);
            }
            return sb.ToString();
        }
    }
}
