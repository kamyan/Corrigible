using System;
using System.Collections.Generic;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Ek 5 · Ek5-G5 (G3a'nın bilgisi): kanal ve kural nesnesi ağlarının ortak önbelleği (<see cref="RaidChannelMesh"/>, <see cref="RaidRuleMesh"/>).
    /// Ağlar <c>DontSave</c>: domain reload'da bellekte kalırlar, statik önbellek ise boşalır; reload'dan sonra ilk kullanan yeni bir takım kurar ve
    /// eskiler birikirdi (editörde 448 ağ, 30 MB). Editörde reload'dan önce önbellekteki ağlar yok edilir; onları kullanan sahne nesneleri (açık
    /// tahta) tarifleriyle (<see cref="Recipe"/>) <c>SessionState</c>'e yazılır ve reload'dan sonra aynı tarifle yeniden kurulan ağı alır. Oyunun
    /// yapısında (player) domain reload yok, bu kancalar yalnız editörde.
    /// </summary>
    public static class RaidMeshCache
    {
        /// <summary>Ağın tarifi: kurucu (<c>kanal</c>, <c>oluk</c>, <c>bant</c>, <c>havuz</c>, <c>bulut</c>) ve sayıları. Reload'dan sonra aynı ağı
        /// yeniden kurmaya yeter (<see cref="Build"/>).</summary>
        [Serializable]
        public struct Recipe
        {
            public string kind;
            public int[] ints;
            public float[] floats;
        }

        static readonly Dictionary<string, (Recipe recipe, RaidRuleMesh.Part[] parts)> Entries = new Dictionary<string, (Recipe, RaidRuleMesh.Part[])>();

        /// <summary>Önbellekteki ağ takımı sayısı.</summary>
        public static int Count => Entries.Count;

        /// <summary>Anahtarın ağları: önbellekte bütün ağları yaşıyorsa onlar, değilse kurulur (eksik takımın kalanı yok edilir).</summary>
        public static RaidRuleMesh.Part[] Get(string key, Recipe recipe, Func<RaidRuleMesh.Part[]> build)
        {
            if (Entries.TryGetValue(key, out var e))
            {
                if (Array.TrueForAll(e.parts, p => p.Mesh != null)) return e.parts;
                Destroy(e.parts);
            }
            var parts = build();
            Entries[key] = (recipe, parts);
            return parts;
        }

        /// <summary>Önbelleği boşaltır ve ağlarını yok eder.</summary>
        public static void Clear()
        {
            foreach (var e in Entries.Values) Destroy(e.parts);
            Entries.Clear();
        }

        /// <summary>Tarifin ağları (önbellekten; yoksa kurulur).</summary>
        public static RaidRuleMesh.Part[] Build(Recipe r)
        {
            var tiling = new List<Vector2>();
            for (int i = 0; r.floats != null && i + 1 < r.floats.Length; i += 2) tiling.Add(new Vector2(r.floats[i], r.floats[i + 1]));
            List<(int x, int y)> Cells(int from)
            {
                var cells = new List<(int x, int y)>();
                for (int i = from; i + 1 < r.ints.Length; i += 2) cells.Add((r.ints[i], r.ints[i + 1]));
                return cells;
            }
            switch (r.kind)
            {
                case "kanal": return RaidChannelMesh.Build((RaidChannelStyle)r.ints[0], r.ints[1]);
                case "oluk": return RaidRuleMesh.Trough(r.ints[0], tiling);
                case "bant": return RaidRuleMesh.Walkway(r.ints[0], r.ints[1], tiling);
                case "havuz": return RaidRuleMesh.Pool(Cells(0), tiling);
                case "bulut": return RaidRuleMesh.Cloud(Cells(1), unchecked((uint)r.ints[0]), new Vector3(r.floats[0], r.floats[1], r.floats[2]));
                default: throw new ArgumentException("ağ tarifi bilinmiyor: " + r.kind);
            }
        }

        /// <summary>Doku ölçeklerinin düz listesi (tarifin sayıları).</summary>
        public static float[] Flat(IEnumerable<Vector2> tiling)
        {
            var list = new List<float>();
            foreach (var t in tiling) { list.Add(t.x); list.Add(t.y); }
            return list.ToArray();
        }

        static void Destroy(RaidRuleMesh.Part[] parts)
        {
            if (parts == null) return;
            foreach (var p in parts)
                if (p != null && p.Mesh != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(p.Mesh);
                    else UnityEngine.Object.DestroyImmediate(p.Mesh);
                }
        }

#if UNITY_EDITOR
        const string SessionKey = "Corrigible.RaidMeshCache.Users";

        [Serializable]
        sealed class User
        {
            public int filter;
            public int part;
            public Recipe recipe;
        }

        [Serializable]
        sealed class Users
        {
            public List<User> list = new List<User>();
        }

        [UnityEditor.InitializeOnLoadMethod]
        static void HookReload()
        {
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
            // Yükleme anında (delayCall'a bırakılan iş bu kancadan çağrılınca koşmuyor; Ek5-G5 denemesi)
            RestoreUsers();
        }

        /// <summary>Reload'dan önce: önbellekteki ağları kullanan sahne nesneleri tarifleriyle yazılır, ağlar yok edilir.</summary>
        static void BeforeReload()
        {
            var byMesh = new Dictionary<Mesh, (int part, Recipe recipe)>();
            foreach (var e in Entries.Values)
                for (int i = 0; i < e.parts.Length; i++)
                    if (e.parts[i]?.Mesh != null) byMesh[e.parts[i].Mesh] = (i, e.recipe);
            var users = new Users();
            if (byMesh.Count > 0)
                foreach (var f in Resources.FindObjectsOfTypeAll<MeshFilter>())
                    if (f != null && f.sharedMesh != null && byMesh.TryGetValue(f.sharedMesh, out var u) && !UnityEditor.EditorUtility.IsPersistent(f))
                        users.list.Add(new User { filter = f.GetInstanceID(), part = u.part, recipe = u.recipe });
            if (users.list.Count > 0) UnityEditor.SessionState.SetString(SessionKey, JsonUtility.ToJson(users));
            else UnityEditor.SessionState.EraseString(SessionKey);
            Clear();
        }

        /// <summary>Reload'dan sonra: yazılan sahne nesneleri (ağı boş kalan) aynı tarifle kurulan ağı alır.</summary>
        static void RestoreUsers()
        {
            string json = UnityEditor.SessionState.GetString(SessionKey, "");
            UnityEditor.SessionState.EraseString(SessionKey);
            if (string.IsNullOrEmpty(json)) return;
            foreach (var u in JsonUtility.FromJson<Users>(json).list)
            {
                if (!(UnityEditor.EditorUtility.EntityIdToObject(u.filter) is MeshFilter f) || f.sharedMesh != null) continue;
                var parts = Build(u.recipe);
                if (u.part < parts.Length) f.sharedMesh = parts[u.part].Mesh;
            }
        }
#endif
    }
}
