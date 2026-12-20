using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Tesis kurallarının nesneleri tahtada (Ek 5 · Ek5-G2a): döküm oluğu, su havuzu, yürüyen yol, söndürme bulutu ve memeleri, asansör
    /// durakları, konteyner. Durumdan okur (kare bayrakları, olayın yerleri, olay işaretleri), bir şey yazmaz. Tahta (<see cref="RaidBoard3D"/>)
    /// ve kit önizlemesi aynı sınıfı kullanır. Dolu kareli nesneler (varil, kereste, robot kol, kalas, hurda, çekirdek) burada değil:
    /// onlar Core nesnesidir, <see cref="RaidPieceLibrary.Object(string)"/>'ten gelir.
    /// <para>Savunmada olay durumu yoktur, kare bayrakları kalır: oluk, havuz, (durmuş) bant ve yerdeki konteyner çizilir; duraklar ve memeler
    /// çizilmez, yerleri durumda yok.</para>
    /// </summary>
    public sealed class RaidRuleModels
    {
        /// <summary>Bulutun kare sırası: meme karesi, doğu, batı, güney, kuzey (tasarımın <c>plus</c>'ı; üretecin sayıları bu sırayla gider).</summary>
        static readonly (int dx, int dy)[] CloudOrder = { (0, 0), (1, 0), (-1, 0), (0, 1), (0, -1) };

        readonly RaidRuleParts parts;
        readonly Transform root;
        readonly Func<float, float, Vector3> at;
        readonly Vector3 toCamera;
        readonly List<GameObject> ground = new List<GameObject>();
        readonly RaidRuleObject[] lifts = new RaidRuleObject[2], nozzles = new RaidRuleObject[2];
        string groundKey, cloudKey;
        GameObject cloud;
        RaidRuleObject container, hanging;

        /// <param name="parts">Malzemeler ve prefab'lar (<see cref="RaidPieceLibrary.rules"/>).</param>
        /// <param name="root">Nesnelerin kökü (tahtada parçalar kökü).</param>
        /// <param name="at">Karenin merkezi (Core x, y → dünya; <see cref="RaidBoard3D.W"/>).</param>
        /// <param name="toCamera">Tahtadan kameraya yön: bulutun küreleri uzaktan yakına dizilir.</param>
        public RaidRuleModels(RaidRuleParts parts, Transform root, Func<float, float, Vector3> at, Vector3 toCamera)
        {
            this.parts = parts; this.root = root; this.at = at; this.toCamera = toCamera.normalized;
        }

        /// <summary>Konteynerin asılı durduğu iniş karesi (kare anahtarı) ve kalktığı kare; yerdeyse −1.</summary>
        public int HangingOver { get; private set; } = -1;
        public int HangingFrom { get; private set; } = -1;
        public RaidRuleObject Container => container;
        public RaidRuleObject Hanging => hanging;
        public IReadOnlyList<RaidRuleObject> Lifts => lifts;
        public IReadOnlyList<RaidRuleObject> Nozzles => nozzles;
        public GameObject Cloud => cloud;
        /// <summary>Karedeki nesnenin kural etiketi yüksekliği (meme, durak, konteyner); nesne yoksa 0.</summary>
        public float LabelTop(int key) =>
            lifts.Concat(nozzles).Append(container).Append(hanging).Where(o => o != null && o.Cell != null && o.Cell.Y * Baskin.N + o.Cell.X == key).Select(o => o.RuleLabelTop).DefaultIfEmpty(0).Max();
        /// <summary>Oluk, havuz ve bantların kökleri.</summary>
        public IReadOnlyList<GameObject> Ground => ground;

        /// <summary>Nesneleri duruma eşitler; değişmeyen nesne yeniden kurulmaz. <paramref name="hazards"/> olay işaretleri: vincin bu tur taşıyıp
        /// taşımayacağı (null olabilir).</summary>
        public void Sync(Baskin.BState B, Baskin.HazardView hazards)
        {
            if (parts == null || root == null || B == null) return;
            SyncGround(B);
            SyncCloud(B);
            SyncStops(B, nozzles, parts.nozzle, "bulut", _ => 0);
            SyncStops(B, lifts, parts.lift, "kabin", k => LiftYaw(B, k));
            ShowCabin(B, B.Ev?.Id == "kabin" ? B.Ev.Mode : -1);
            SyncContainer(B, hazards);
        }

        // ------------------------------------------------------------------ oluk, havuz, bant
        void SyncGround(Baskin.BState B)
        {
            var key = new System.Text.StringBuilder(64);
            for (int k = 0; k < Baskin.N * Baskin.N; k++)
            {
                var c = Baskin.CellAt(B, k % Baskin.N, k / Baskin.N);
                key.Append(c.Melt ? 'm' : c.Flood ? 'f' : c.Belt != 0 ? (char)('0' + c.Belt) : '.');
            }
            if (groundKey == key.ToString()) return;
            groundKey = key.ToString();
            foreach (var g in ground) Kill(g);
            ground.Clear();
            foreach (var (x, y, len, south) in Troughs(B))
                // three: oluk z boyunca π/2 döner (Unity −90); kök, oluğun ortasında
                Add($"Oluk {x},{y}", RaidRuleMesh.Trough(len, Tiling(parts.trough)), parts.trough, at(x + (south ? 0 : (len - 1) / 2f), y + (south ? (len - 1) / 2f : 0)), south ? -90 : 0);
            foreach (var cells in Pools(B))
                Add($"Havuz {cells.Min(c => c.x)},{cells.Min(c => c.y)}", RaidRuleMesh.Pool(cells, Tiling(parts.pool)), parts.pool, at(cells.Min(c => c.x), cells.Min(c => c.y)), 0);
            foreach (var (x, y, len, south, flow) in Belts(B))
                // three: bant z boyunca −π/2 döner (Unity 90); kök ilk karede
                Add($"Bant {x},{y}", RaidRuleMesh.Walkway(len, flow, Tiling(parts.belt)), parts.belt, at(x, y), south ? 90 : 0);
        }

        void Add(string name, RaidRuleMesh.Part[] mesh, Material[] materials, Vector3 position, float yaw)
        {
            if (Build(name, mesh, materials, position, yaw) is GameObject go) ground.Add(go);
        }

        /// <summary>Ağ parçalarından nesne: parça başına bir renderer; malzeme listesi eksikse null.</summary>
        GameObject Build(string name, RaidRuleMesh.Part[] mesh, Material[] materials, Vector3 position, float yaw)
        {
            if (mesh.Any(p => p.Slots.Any(s => s >= materials.Length || materials[s] == null))) return null;
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            foreach (var p in mesh)
            {
                var part = new GameObject(p.Name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(go.transform, false);
                part.GetComponent<MeshFilter>().sharedMesh = p.Mesh;
                var r = part.GetComponent<MeshRenderer>();
                r.sharedMaterials = p.Slots.Select(s => materials[s]).ToArray();
                r.shadowCastingMode = p.Casts ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            return go;
        }

        /// <summary>Malzemelerin doku ölçekleri (ağın UV'si buna bölünür).</summary>
        public static Vector2[] Tiling(IEnumerable<Material> materials) =>
            materials.Select(m => m != null && m.HasProperty(BaseMap) ? m.GetTextureScale(BaseMap) : Vector2.one).ToArray();
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        /// <summary>Oluklar: erimiş karelerin düz dizileri (ilk kare, boy, güneye mi). Core düz dizi kurar; köşede uzun dizi önce alınır.</summary>
        public static List<(int x, int y, int len, bool south)> Troughs(Baskin.BState B)
        {
            var left = Cells(B, c => c.Melt);
            var list = new List<(int, int, int, bool)>();
            while (left.Count > 0)
            {
                (int x, int y, int len, bool south) best = (0, 0, 0, false);
                foreach (var (x, y) in left.OrderBy(c => c.y).ThenBy(c => c.x))
                    foreach (bool south in new[] { false, true })
                    {
                        int len = 0;
                        while (left.Contains(south ? (x, y + len) : (x + len, y))) len++;
                        if (len > best.len) best = (x, y, len, south);
                    }
                for (int i = 0; i < best.len; i++) left.Remove(best.south ? (best.x, best.y + i) : (best.x + i, best.y));
                list.Add(best);
            }
            return list;
        }

        /// <summary>Havuzlar: su karelerinin bitişik (4 komşu) kümeleri.</summary>
        public static List<List<(int x, int y)>> Pools(Baskin.BState B)
        {
            var left = Cells(B, c => c.Flood);
            var list = new List<List<(int, int)>>();
            while (left.Count > 0)
            {
                var pool = new List<(int x, int y)> { left.OrderBy(c => c.y).ThenBy(c => c.x).First() };
                left.Remove(pool[0]);
                for (int i = 0; i < pool.Count; i++)
                    foreach (var d in Baskin.Dirs) { var n = (pool[i].x + d[0], pool[i].y + d[1]); if (left.Remove(n)) pool.Add(n); }
                list.Add(pool);
            }
            return list;
        }

        /// <summary>Bantlar: aynı yöne akan karelerin akış boyunca dizileri (en küçük x ya da y karesi, boy, güneye mi uzanır, akış: 1 doğu ya da
        /// güney, −1 batı ya da kuzey).</summary>
        public static List<(int x, int y, int len, bool south, int flow)> Belts(Baskin.BState B)
        {
            var list = new List<(int, int, int, bool, int)>();
            for (int y = 0; y < Baskin.N; y++)
                for (int x = 0; x < Baskin.N; x++)
                {
                    int belt = Baskin.CellAt(B, x, y).Belt;
                    if (belt == 0) continue;
                    var d = Baskin.Dirs[belt - 1];
                    bool south = d[1] != 0;
                    bool Same(int i) { int cx = south ? x : x + i, cy = south ? y + i : y; return cx >= 0 && cy >= 0 && cx < Baskin.N && cy < Baskin.N && Baskin.CellAt(B, cx, cy).Belt == belt; }
                    if (Same(-1)) continue;
                    int len = 1;
                    while (Same(len)) len++;
                    list.Add((x, y, len, south, d[0] + d[1]));
                }
            return list;
        }

        static HashSet<(int x, int y)> Cells(Baskin.BState B, Func<Baskin.Cell, bool> on)
        {
            var set = new HashSet<(int, int)>();
            for (int y = 0; y < Baskin.N; y++) for (int x = 0; x < Baskin.N; x++) if (on(Baskin.CellAt(B, x, y))) set.Add((x, y));
            return set;
        }

        // ------------------------------------------------------------------ bulut ve memeler
        /// <summary>Dolu bulutun kareleri, meme karesinden başlayarak (<see cref="CloudOrder"/>); bulut yoksa boş.</summary>
        public static List<(int x, int y)> CloudCells(Baskin.BState B)
        {
            var on = Cells(B, c => c.Cloud);
            var list = new List<(int x, int y)>();
            if (on.Count == 0) return list;
            var centre = B.Ev != null && B.Ev.Id == "bulut" ? new[] { (B.Ev.P.X, B.Ev.P.Y), (B.Ev.Q.X, B.Ev.Q.Y) }.FirstOrDefault(on.Contains) : on.OrderBy(c => c.y).ThenBy(c => c.x).First();
            if (!on.Contains(centre)) centre = on.OrderBy(c => c.y).ThenBy(c => c.x).First();
            foreach (var (dx, dy) in CloudOrder) if (on.Remove((centre.Item1 + dx, centre.Item2 + dy))) list.Add((centre.Item1 + dx, centre.Item2 + dy));
            list.AddRange(on.OrderBy(c => c.y).ThenBy(c => c.x));
            return list;
        }

        void SyncCloud(Baskin.BState B)
        {
            var cells = CloudCells(B);
            string key = string.Join(" ", cells);
            if (cloudKey == key && (cells.Count == 0 || cloud != null && cloud.activeSelf)) return;
            cloudKey = key;
            Kill(cloud);
            cloud = cells.Count == 0 ? null
                : Build("Bulut", RaidRuleMesh.Cloud(cells, (uint)parts.cloudSeed, toCamera), new[] { parts.cloud }, at(cells[0].x, cells[0].y), 0);
        }

        /// <summary>Bulut dağılıyor: küreler ince hâline geçer (sonraki eşitlemede kalkar).</summary>
        public void ThinCloud()
        {
            cloudKey = null;
            if (cloud != null && parts.cloudThin != null) foreach (var r in cloud.GetComponentsInChildren<Renderer>()) r.sharedMaterial = parts.cloudThin;
        }

        /// <summary>Olayın iki yeri (A ve B): prefab bir kez kurulur; olay başkaysa kalkar. İki yer aynı kareyse tek nesne. Yön, nesne karesine
        /// konurken bir kez seçilir: kapının önündeki nesne kırılınca ya da oraya kalas konunca bina dönmez.</summary>
        void SyncStops(Baskin.BState B, RaidRuleObject[] pool, RaidRuleObject prefab, string eventId, Func<int, float> yaw)
        {
            for (int i = 0; i < 2; i++)
            {
                bool on = prefab != null && B.Ev != null && B.Ev.Id == eventId && (i == 0 || B.Ev.P.X != B.Ev.Q.X || B.Ev.P.Y != B.Ev.Q.Y);
                if (!on) { if (pool[i] != null) { Kill(pool[i].gameObject); pool[i] = null; } continue; }
                var p = i == 0 ? B.Ev.P : B.Ev.Q;
                bool placed = pool[i] != null && pool[i].Cell.X == p.X && pool[i].Cell.Y == p.Y;
                if (pool[i] == null) { pool[i] = UnityEngine.Object.Instantiate(prefab, root); pool[i].name = $"{prefab.name} {(i == 0 ? "A" : "B")}"; }
                if (!placed) pool[i].transform.SetPositionAndRotation(at(p.X, p.Y), Quaternion.Euler(0, yaw(i), 0));
                pool[i].Place(p.X, p.Y, i);
            }
        }

        // ------------------------------------------------------------------ asansör
        /// <summary>
        /// Durağın kapısının yönü (Unity Y): tasarımın A5'inde A güneye (0), B batıya (three −π/2, Unity 90) bakar; kameradan görünen iki yüz
        /// bunlar. Kapının önü duvar, nesne ya da tahta dışıysa öbür yüz; ikisi de kapalıysa kendi yüzü. Tahta kurulurken bir kez sorulur
        /// (<see cref="SyncStops"/>), baskın boyunca değişmez.
        /// </summary>
        public static float LiftYaw(Baskin.BState B, int stop)
        {
            var p = stop == 0 ? B.Ev.P : B.Ev.Q;
            bool Open(int x, int y) => x >= 0 && y >= 0 && x < Baskin.N && y < Baskin.N && Baskin.CellAt(B, x, y).T != "wall" && Baskin.CellAt(B, x, y).O == null;
            bool south = Open(p.X, p.Y + 1), west = Open(p.X - 1, p.Y);
            return stop == 0 ? south || !west ? 0 : 90 : west || !south ? 90 : 0;
        }

        /// <summary>Kabinin durağını gösterir (0 A, 1 B, −1 yolda): canlandırma kalkışta ve inişte, eşitleme duruma göre çağırır.</summary>
        public void ShowCabin(Baskin.BState B, int stop)
        {
            for (int i = 0; i < 2; i++)
                if (lifts[i] != null) lifts[i].SetCabin(i == stop, B != null && Occupied(B, lifts[i].Cell.X, lifts[i].Cell.Y));
        }

        /// <summary>Asansörün kameradan örttüğü üç kare (kuzey, doğu, kuzeydoğu): kamera tahtaya güneybatıdan bakar.</summary>
        static readonly (int dx, int dy)[] BehindLift = { (0, -1), (1, 0), (1, -1) };

        /// <summary>
        /// (x, y)'deki asansör görülecek bir şeyi örtüyor mu (Ek5-S140 b): arkasındaki üç kareden birinde ayakta birim, künyesi olan nesne (hedef,
        /// sandık, donanım, yerdeki yük) ya da tasarımın yer işareti var. Saymadıkları (Ek5-V416): kabindeki ve düşmüş birim, duvar, künyesiz
        /// dekor, durağan menfez işareti ve kuralın her tur duran kare işaretleri (onlar <paramref name="marks"/>'ta değildir).
        /// </summary>
        /// <param name="units">Ayaktaki birimlerin kareleri (y * 8 + x): yürüyen birimde parçasının o anki karesi.</param>
        /// <param name="marks">Çizili yer işaretleri (<see cref="RaidDesignMarkLayer.Shown"/>); yoksa null.</param>
        public static bool LiftHides(Baskin.BState B, int x, int y, ICollection<int> units, IEnumerable<(RaidDesignMarkLayer.Kind kind, int x, int y)> marks)
        {
            foreach (var (dx, dy) in BehindLift)
            {
                int bx = x + dx, by = y + dy;
                if (bx < 0 || by < 0 || bx >= Baskin.N || by >= Baskin.N) continue;
                var c = Baskin.CellAt(B, bx, by);
                if (units.Contains(by * Baskin.N + bx) || RaidBoard3D.Tagged(B, c.O) || c.Crate && !B.CrateOpen || B.CargoX == bx && B.CargoY == by) return true;
                if (marks != null) foreach (var m in marks) if (m.x == bx && m.y == by && m.kind != RaidDesignMarkLayer.Kind.Vent) return true;
            }
            return false;
        }

        /// <summary>Durakların saydam hâlini eşitler (<see cref="LiftHides"/>; durak başına).</summary>
        public void SyncLiftCover(Baskin.BState B, ICollection<int> units, IEnumerable<(RaidDesignMarkLayer.Kind kind, int x, int y)> marks)
        {
            foreach (var l in lifts) if (l != null) l.SetSeeThrough(LiftHides(B, l.Cell.X, l.Cell.Y, units, marks));
        }

        static bool Occupied(Baskin.BState B, int x, int y) => Baskin.UnitAt(B, x, y) != null || B.CargoX == x && B.CargoY == y;

        // ------------------------------------------------------------------ konteyner
        /// <summary>Konteyner yerde ya da (vinç bu turun sonunda taşıyacaksa; olay işareti <c>crane_land</c>) iniş yerinin üstünde asılı. Asılıyken
        /// kalktığı kare boş görünür (Ek5-V296, tasarımın A1'i); kural değişmez: o kare tur sonuna dek geçilmez.</summary>
        void SyncContainer(Baskin.BState B, Baskin.HazardView hazards)
        {
            int from = -1;
            for (int k = 0; k < Baskin.N * Baskin.N && from < 0; k++) if (Baskin.IsContainer(B, k % Baskin.N, k / Baskin.N)) from = k;
            int over = -1;
            if (from >= 0 && hazards != null && parts.containerHanging != null)
                foreach (var h in hazards.Marks) if (h.Kind == "crane_land") over = h.Y * Baskin.N + h.X;
            HangingOver = over; HangingFrom = over >= 0 ? from : -1;
            Put(ref container, parts.container, over >= 0 ? -1 : from);
            Put(ref hanging, parts.containerHanging, over);
        }

        void Put(ref RaidRuleObject slot, RaidRuleObject prefab, int key)
        {
            if (key < 0 || prefab == null) { if (slot != null) Kill(slot.gameObject); slot = null; return; }
            int x = key % Baskin.N, y = key / Baskin.N;
            if (slot == null) { slot = UnityEngine.Object.Instantiate(prefab, root); slot.name = prefab.name; }
            // Tasarım konteyneri hep batı–doğu boyunca çizer (A1, TK), taşıma yönünden bağımsız
            slot.transform.SetPositionAndRotation(at(x, y), Quaternion.identity);
            slot.Place(x, y, -1);
        }

        static void Kill(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(go); else UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
