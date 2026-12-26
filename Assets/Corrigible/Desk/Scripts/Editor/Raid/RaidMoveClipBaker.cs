using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corrigible.Core;
using Corrigible.Desk.Bridge;
using Corrigible.Game.Raid;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Corrigible.Desk.EditorTools
{
    /// <summary>
    /// Hamle penceresinin canlandırmalarını (<see cref="RaidMoveClipLibrary"/>, <see cref="RaidMovePopupView"/>) oyunun kendi tahtasından çeker: her
    /// hamle için küçük bir sahne kurar, hamleyi oyuncunun komutuyla verir ve baskın kamerasının karelerini atlasa dizer. Figür, makine ya da
    /// efekt değişince yeniden çekilir. Yalnız Baskin.unity tek başına Play kipindeyken çalışır; sahneyi ve kaydı değiştirmez.
    /// </summary>
    public static class RaidMoveClipBaker
    {
        public const string Folder = "Assets/Corrigible/Desk/Art/Rev6/Ek5/Baskin/UI/Hamleler", LibraryPath = "Assets/Corrigible/Settings/RaidMoveClips.asset";
        const int Columns = 5, MaxFrames = 40, Supersample = 2, StillRun = 3, GameFps = 24;
        const float StillLimit = 0.0012f;

        sealed class Take
        {
            public string Id;
            /// <summary>Sahneyi kurar; kadrajın ortasındaki iki kareyi ve ölçeği (1080p px / birim) söyler.</summary>
            public Action<Stage> Set;
            /// <summary>Hamle; her adımdan sonra canlandırmanın bitmesi beklenir.</summary>
            public Action<Stage>[] Steps;
            public Vector2 From, To;
            public float Scale = 62;
        }

        /// <summary>Kurulmuş küçük sahne: boş zemin, istenen kişiler ve makineler.</summary>
        sealed class Stage
        {
            public LiveRaidDataSource Src;
            public Baskin.BState B => Src.State;
            public Baskin.Unit U(int slot) => B.Units.First(u => Baskin.IsSpecialist(u) && u.Slot == slot);

            public Baskin.Unit Put(int slot, int x, int y, int dir = -1)
            {
                var u = U(slot);
                u.X = x; u.Y = y; u.Moved = u.Acted = false; u.Dead = false;
                if (dir >= 0) u.Dir = dir;
                return u;
            }

            public Baskin.Unit Foe(string type, int x, int y)
            {
                var T = Baskin.UnitTypes[type];
                var e = new Baskin.Unit { Id = B.NextId++, Type = type, Side = 'e', X = x, Y = y, Hp = T.Hp, Max = T.Hp, Armor = T.Armor };
                B.Units.Add(e);
                return e;
            }

            void Select(Baskin.Unit u) { Src.ClearHover(); if (Baskin.IsSpecialist(u)) Src.Select(Baskin.UnitKey(B, u)); else Src.SelectId(u.Id); }

            public void Ability(int slot, string ability, int x, int y)
            {
                var u = U(slot);
                Select(u);
                Src.ChooseAbility(ability == Baskin.CrateAbility ? Baskin.AbilitiesOf(u).Count : Baskin.AbilitiesOf(u).ToList().IndexOf(ability));
                Src.Use(new Vector2Int(x, y));
            }

            public void Act(Baskin.Unit u, string kind, int x, int y, int other = -1)
            {
                Select(u);
                for (int i = 0; i < 12 && !(Src.ActionArmed && Src.ActionKind == kind && (other < 0 || Src.ActionOther == other)); i++) Src.ArmAction();
                Src.UseAction(new Vector2Int(x, y));
            }

            public void Gear(int slot, string gear, int left, string kind, int x, int y)
            {
                var u = U(slot);
                u.Gear = gear; u.GearLeft = left; u.Acted = false;
                Select(u);
                for (int i = 0; i < 3 && !(Src.GearArmed && Src.GearKind == kind); i++) Src.ArmGear();
                Src.UseAction(new Vector2Int(x, y));
            }

            public void Walk(Baskin.Unit u, int x, int y) { Select(u); Src.Move(new Vector2Int(x, y)); }

            public Baskin.Unit Dog(int x, int y)
            {
                var d = Foe("kopek", x, y);
                d.Side = 'p'; d.Class = Baskin.ClassDog; d.Hp = d.Max = B.Moves.DogHp; d.MoveRange = B.Moves.DogMove;
                return d;
            }

            public Baskin.Unit Captive(string type, int x, int y)
            {
                var e = Foe(type, x, y);
                e.Side = 'p'; e.Class = Baskin.ClassCaptive; e.Turns = 2;
                return e;
            }

            public Baskin.Unit Of(string cls) => B.Units.First(u => u.Class == cls);

            public void EndTurn() { Src.EndTurn(); if (Src.Current.EndConfirm) Src.EndTurn(); }

            public void Wall(int x, int y) => Baskin.CellAt(B, x, y).T = "wall";
        }

        static IEnumerable<Take> Takes()
        {
            Take T(string id, float scale, int fx, int fy, int tx, int ty, Action<Stage> set, params Action<Stage>[] steps) =>
                new Take { Id = id, Scale = scale, From = new Vector2(fx, fy), To = new Vector2(tx, ty), Set = set, Steps = steps };

            yield return T("sabotaj", 74, 2, 3, 4, 3, s => { s.Put(0, 2, 3); s.Foe("dron", 3, 3); }, s => s.Ability(0, "sabotaj", 3, 3));
            yield return T("emp", 58, 1, 3, 4, 3, s => { s.Put(1, 1, 3); s.Foe("bakim", 3, 3); s.Foe("dron", 3, 4); }, s => s.Ability(1, "emp", 3, 3));
            yield return T("kanca", 58, 1, 3, 4, 3, s => { s.Put(2, 1, 3); s.Foe("dron", 4, 3); }, s => s.Ability(2, "kanca", 4, 3));
            yield return T(Baskin.CrateAbility, 74, 0, 0, 0, 0, s => { });   // yeri sahnede (kasanın yanı): Crate

            yield return T(RaidMoveInfoText.Exit, 74, 0, 0, 0, 0, s => { }); // yeri kapıda: Gate

            // Pusu: kişi yerinde bekler, makine menziline girince kiti kendiliğinden vurur; her kitin ayrı canlandırması
            yield return T(RaidMoveInfoText.AmbushClip("sabotaj"), 58, 2, 3, 4, 3, s => { s.Put(0, 2, 3); s.Foe("bakim", 5, 3); }, s => s.Act(s.U(0), Baskin.ActAmbush, 2, 3), s => s.EndTurn());
            yield return T(RaidMoveInfoText.AmbushClip("emp"), 50, 1, 3, 5, 3, s => { s.Put(1, 1, 3); Alone(s, 1); s.Foe("bakim", 6, 3); }, s => s.Act(s.U(1), Baskin.ActAmbush, 1, 3), s => s.EndTurn());
            yield return T(RaidMoveInfoText.AmbushClip("kanca"), 50, 1, 3, 5, 3, s => { s.Put(2, 1, 3); Alone(s, 2); s.Foe("bakim", 6, 3); }, s => s.Act(s.U(2), Baskin.ActAmbush, 1, 3), s => s.EndTurn());
            yield return T(Baskin.ActRush, 50, 3, 1, 3, 6, s => { s.Put(0, 3, 1); s.Foe("bakim", 3, 5); }, s => s.Act(s.U(0), Baskin.ActRush, 3, 5));
            yield return T(Baskin.ActCarry, 62, 2, 3, 5, 3, s => { s.Put(0, 3, 3); Down(s.Put(1, 2, 3)); }, s => s.Act(s.U(0), Baskin.ActCarry, 2, 3, s.U(1).Id), s => s.Walk(s.U(0), 5, 3));
            yield return T(Baskin.ActDrop, 74, 2, 3, 4, 3, s => { var u = s.Put(0, 3, 3); Down(s.Put(1, 3, 3)); u.Carry = s.U(1).Id; }, s => s.Act(s.U(0), Baskin.ActDrop, 3, 3));
            yield return T(Baskin.ActThrow, 62, 2, 3, 5, 3, s => { var u = s.Put(0, 2, 3); s.Put(1, 5, 3); s.B.Carrier = u.Id; s.B.Escape = true; }, s => s.Act(s.U(0), Baskin.ActThrow, 5, 3));
            yield return T(Baskin.ActJoint, 66, 0, 0, 0, 0, s => { });       // Shutter
            yield return T(Baskin.ActVent, 66, 0, 0, 0, 0, s => { });        // Vent

            yield return T(Baskin.ActWire, 74, 2, 3, 4, 3, s => s.Put(0, 2, 3), s => s.Gear(0, FacilityGear.Wire, 2, Baskin.ActWire, 3, 3));
            yield return T(Baskin.ActPlank, 74, 2, 3, 4, 3, s => s.Put(0, 2, 3), s => s.Gear(0, FacilityGear.Wire, 2, Baskin.ActPlank, 3, 3));
            yield return T(Baskin.ActCharge, 74, 2, 3, 4, 3, s => { s.Put(0, 2, 3); s.Wall(3, 3); s.Wall(3, 2); s.Wall(3, 4); }, s => s.Gear(0, FacilityGear.Charge, 2, Baskin.ActCharge, 3, 3));
            yield return T(Baskin.ActTurret, 58, 1, 3, 4, 3, s => { s.Put(0, 1, 3); s.Foe("bakim", 4, 3); }, s => s.Gear(0, FacilityGear.Turret, 1, Baskin.ActTurret, 2, 3), s => s.EndTurn());
            yield return T(Baskin.ActDecoy, 54, 1, 3, 5, 4, s => { s.Put(0, 1, 3); s.Foe("bakim", 4, 5); }, s => s.Gear(0, FacilityGear.Decoy, 1, Baskin.ActDecoy, 2, 3), s => s.EndTurn());
            yield return T(Baskin.ActWinch, 54, 1, 3, 5, 3, s => { s.Put(0, 1, 3); s.Foe("bakim", 5, 3); }, s => s.Gear(0, FacilityGear.Winch, 1, Baskin.ActWinch, 2, 3), s => s.EndTurn());
            yield return T(Baskin.ActClamp, 74, 2, 3, 4, 3, s => { s.Put(0, 2, 3); s.Foe("dron", 3, 3); }, s => s.Gear(0, FacilityGear.Clamp, 1, Baskin.ActClamp, 3, 3));

            yield return T(Baskin.ActBark, 58, 2, 3, 4, 3, s => { s.Dog(2, 3); s.Foe("bakim", 5, 3); }, s => { var d = s.Of(Baskin.ClassDog); s.Act(d, Baskin.ActBark, d.X, d.Y); }, s => s.EndTurn());
            yield return T(Baskin.ActFetch, 74, 2, 3, 4, 3, s => { s.Dog(2, 3); s.B.Escape = true; s.B.Carrier = 0; s.B.CargoX = 3; s.B.CargoY = 3; }, s => s.Act(s.Of(Baskin.ClassDog), Baskin.ActFetch, 3, 3));
            yield return T(Baskin.ActCommand, 62, 1, 3, 4, 3, s => { s.Captive("dron", 1, 3); s.Foe("bakim", 4, 3); }, s => s.Act(s.Of(Baskin.ClassCaptive), Baskin.ActCommand, 4, 3));
        }

        static void Down(Baskin.Unit u) { u.Dead = true; u.Hp = 0; }

        /// <summary>Öbürleri tahtada değil: makine yalnız bu kişiye yürür.</summary>
        static void Alone(Stage s, int slot) { foreach (var u in s.B.Units.Where(u => Baskin.IsSpecialist(u) && u.Slot != slot)) u.Out = true; }

        // ---------------------------------------------------------------- sürücü

        static IEnumerator running;
        public static string Status { get; private set; } = "";

        [MenuItem("Corrigible/Baskın/Hamle canlandırmalarını çek")]
        static void BakeAll() => Debug.Log(Start(null));

        /// <summary>Çekimi başlatır; <paramref name="only"/>: yalnız bu kimlikler (boşsa hepsi). Durumu <see cref="Status"/>'te.</summary>
        public static string Start(string[] only)
        {
            if (!Application.isPlaying || SceneManager.GetActiveScene().name != "Baskin") return "Baskin.unity tek başına Play kipinde olmalı.";
            if (running != null) return "çekim sürüyor: " + Status;
            running = Run(only);
            EditorApplication.update += Tick;
            return "çekim başladı";
        }

        static int lastFrame;

        static void Tick()
        {
            if (Application.isPlaying && Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            bool more = false;
            try { more = Application.isPlaying && running != null && running.MoveNext(); }
            catch (Exception e) { Debug.LogException(e); Status = "HATA: " + e.Message; }
            if (more) return;
            EditorApplication.update -= Tick;
            (running as IDisposable)?.Dispose();
            running = null;
        }

        static IEnumerator Run(string[] only)
        {
            var src = UnityEngine.Object.FindFirstObjectByType<LiveRaidDataSource>();
            var board = UnityEngine.Object.FindFirstObjectByType<RaidBoard3D>();
            var crt = UnityEngine.Object.FindFirstObjectByType<RaidCrtStatic>(FindObjectsInactive.Include);
            var made = new List<(string id, int frames, string path)>();
            bool background = Application.runInBackground;
            Application.runInBackground = true;
            if (crt != null) crt.gameObject.SetActive(false);
            Time.captureFramerate = GameFps;
            try
            {
                var clean = Room();
                foreach (var take in Takes())
                {
                    if (only != null && only.Length > 0 && !only.Contains(take.Id)) continue;
                    Status = take.Id;
                    src.OpenForValidation(clean.Clone());
                    var s = new Stage { Src = src };
                    Prepare(take, s);
                    take.Set(s);
                    UnityEngine.Random.InitState(7);
                    board.MachineDelay = 0;
                    var start = src.State;
                    src.OpenForValidation(start);
                    board.MachineDelay = 0;
                    src.ClearSelection();
                    for (int i = 0; i < 12; i++) yield return null;

                    var shots = new List<Color32[]>();
                    int still = 0;
                    void Shot()
                    {
                        var px = Frame(take);
                        still = shots.Count > 0 && Same(shots[shots.Count - 1], px) ? still + 1 : 0;
                        if (still <= StillRun && shots.Count < MaxFrames) shots.Add(px);
                    }
                    for (int i = 0; i < 4; i++) { Shot(); yield return null; yield return null; }
                    foreach (var step in take.Steps)
                    {
                        step(s);
                        int guard = 0, after = 0;
                        while (guard++ < 600 && after < 5)
                        {
                            yield return null; yield return null;
                            Shot();
                            after = src.Busy || src.Executing ? 0 : after + 1;
                        }
                    }
                    // Her canlandırma çekilir çekilmez kitaplığa girer: yarıda kesilen çekim yarım kare sayısı bırakmaz
                    var done = (take.Id, shots.Count, Write(take.Id, shots));
                    made.Add(done);
                    Import(new List<(string id, int frames, string path)> { done });
                }
            }
            finally
            {
                Time.captureFramerate = 0;
                Application.runInBackground = background;
                if (crt != null) crt.gameObject.SetActive(true);
            }
            Status = "bitti: " + string.Join(", ", made.Select(m => m.id + " " + m.frames));
            Debug.Log("[Hamle canlandırmaları] " + Status);
        }

        // ---------------------------------------------------------------- sahne

        /// <summary>İlk sektörün saldırı odası; makineler, olay ve engeller kalkmış, zemin boş (kasa, kepenk ve menfez yerinde).</summary>
        static Baskin.BState Room()
        {
            var sim = Simulation.NewGame(79, new Balance { shelterEventsEnabled = false });
            sim.StartLiberationRaid(sim.NextLiberationSector(sim.S.Liberation.CurrentRegion).Id);
            var B = new FacilityRaidSession(sim, null).Open();
            B.Ev = null; B.Fog = false; B.Spawns.Clear(); B.SpawnPerTurn = 0;
            B.Units.RemoveAll(u => u.Side == 'e');
            return B;
        }

        /// <summary>Hamlenin sahnesi: istenmeyen her şey kalkar; yeri odadan okunan dört hamlenin kadrajı ve adımları burada kurulur.</summary>
        static void Prepare(Take take, Stage s)
        {
            var B = s.B;
            bool shutter = take.Id == Baskin.ActJoint, vent = take.Id == Baskin.ActVent, crate = take.Id == Baskin.CrateAbility, exit = take.Id == RaidMoveInfoText.Exit;
            var gate = shutter ? B.Room.Shutter.Value : new Baskin.Pt();
            if (shutter) Near(take, B, gate.X, gate.Y);
            if (vent) Near(take, B, B.Room.Vents[0].X, B.Room.Vents[0].Y, B.Room.Vents[1].X, B.Room.Vents[1].Y);
            var box = new Baskin.Pt();
            for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++)
            {
                var c = Baskin.CellAt(B, x, y);
                bool target = c.O != null && Baskin.IsTarget(c.O.K);
                if (target) box = new Baskin.Pt(x, y);
                c.Smoke = false;
                if (shutter || vent) { if (c.O != null && !target) c.O = null; continue; }
                c.T = "floor"; c.Shutter = c.Double = false; c.Vent = c.Belt = c.WallHits = 0; c.O = target && crate ? c.O : null;
            }
            // Kullanılmayan kişiler kadrajın dışında, tahtanın köşesinde
            int k = 0;
            foreach (var u in B.Units.Where(Baskin.IsSpecialist).OrderBy(u => u.Slot)) s.Put(u.Slot, 7, 7 - k++);
            if (crate)
            {
                int side = box.X > 0 ? -1 : 1;
                Near(take, B, box.X, box.Y, box.X + 2 * side, box.Y);
                s.Put(0, box.X + side, box.Y);
                take.Steps = new Action<Stage>[] { st => st.Ability(0, Baskin.CrateAbility, box.X, box.Y) };
            }
            if (exit)
            {
                B.Escape = true;
                var g = Baskin.GateTiles(B)[0];
                Near(take, B, g.X, g.Y);
                s.Put(0, g.X, g.Y);
                take.Steps = new Action<Stage>[] { st => { st.Src.ClearHover(); st.Src.Select(Baskin.UnitKey(st.B, st.U(0))); st.Src.EnterGate(); } };
            }
            if (shutter)
            {
                var w = gate;
                var free = Around(B, w.X, w.Y).Take(2).ToList();
                s.Put(0, free[0].X, free[0].Y); s.Put(1, free[1].X, free[1].Y);
                take.Steps = new Action<Stage>[] { st => st.Act(st.U(0), Baskin.ActJoint, w.X, w.Y), st => st.Act(st.U(1), Baskin.ActJoint, w.X, w.Y) };
            }
            if (vent)
            {
                var a = B.Room.Vents[0]; var b = B.Room.Vents[1];
                s.Put(0, a.X, a.Y);
                take.Steps = new Action<Stage>[] { st => st.Act(st.U(0), Baskin.ActVent, b.X, b.Y) };
            }
        }

        static IEnumerable<Baskin.Pt> Around(Baskin.BState B, int x, int y) =>
            Baskin.Dirs.Select(d => new Baskin.Pt(x + d[0], y + d[1])).Where(p => p.X >= 0 && p.Y >= 0 && p.X < 8 && p.Y < 8 && Baskin.CellAt(B, p.X, p.Y).T == "floor" && Baskin.CellAt(B, p.X, p.Y).O == null);

        static void Near(Take take, Baskin.BState B, int x, int y, int x2 = -1, int y2 = -1)
        {
            take.From = new Vector2(x, y);
            take.To = x2 < 0 ? take.From : new Vector2(x2, y2);
        }

        // ---------------------------------------------------------------- kare

        static RaidMoveClipLibrary Library()
        {
            var lib = AssetDatabase.LoadAssetAtPath<RaidMoveClipLibrary>(LibraryPath);
            if (lib != null) return lib;
            lib = ScriptableObject.CreateInstance<RaidMoveClipLibrary>();
            AssetDatabase.CreateAsset(lib, LibraryPath);
            return lib;
        }

        static Color32[] Frame(Take take)
        {
            var size = new FrameSize();
            int w = size.X, h = size.Y;
            var cam = Camera.main;
            var pos = cam.transform.position; float ortho = cam.orthographicSize; var target = cam.targetTexture; var active = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(w * Supersample, h * Supersample, 24, RenderTextureFormat.DefaultHDR, RenderTextureReadWrite.Default, 4);
            var small = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            rt.filterMode = FilterMode.Bilinear;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                // Pencerenin resmi 264 px enindedir: ölçek 1080p pikseliyle verilir
                cam.orthographicSize = FrameSize.PopupHeight / (2f * take.Scale);
                Vector2 mid = (take.From + take.To) / 2;
                cam.transform.position = new Vector3(mid.x - 3.5f, 0.55f, 3.5f - mid.y) - cam.transform.forward * 20;
                cam.targetTexture = rt;
                cam.Render();
                Graphics.Blit(rt, small);
                RenderTexture.active = small;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                return tex.GetPixels32();
            }
            finally
            {
                RenderTexture.active = active;
                cam.targetTexture = target; cam.orthographicSize = ortho; cam.transform.position = pos;
                RenderTexture.ReleaseTemporary(rt); RenderTexture.ReleaseTemporary(small);
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        /// <summary>Atlasın bir karesi ve pencerede kapladığı yer (raid_tokens <c>hud.ek5.move.picturePx</c>; 1,5 kat).</summary>
        sealed class FrameSize
        {
            public const float PopupHeight = 168;
            public readonly int X = 396, Y = 252;
        }

        static bool Same(Color32[] a, Color32[] b)
        {
            long sum = 0; int n = 0;
            for (int i = 0; i < a.Length; i += 3) { sum += Math.Abs(a[i].r - b[i].r) + Math.Abs(a[i].g - b[i].g) + Math.Abs(a[i].b - b[i].b); n++; }
            return sum / (n * 3f * 255f) < StillLimit;
        }

        static string Write(string id, List<Color32[]> shots)
        {
            var size = new FrameSize();
            int rows = (shots.Count + Columns - 1) / Columns;
            var atlas = new Texture2D(size.X * Columns, size.Y * rows, TextureFormat.RGBA32, false);
            atlas.SetPixels32(Enumerable.Repeat(new Color32(0, 0, 0, 255), atlas.width * atlas.height).ToArray());
            for (int i = 0; i < shots.Count; i++) atlas.SetPixels32(i % Columns * size.X, (rows - 1 - i / Columns) * size.Y, size.X, size.Y, shots[i]);
            atlas.Apply();
            Directory.CreateDirectory(Folder);
            string path = Folder + "/hamle_" + id + ".jpg";
            File.WriteAllBytes(path, atlas.EncodeToJPG(93));
            UnityEngine.Object.DestroyImmediate(atlas);
            return path;
        }

        static void Import(List<(string id, int frames, string path)> made)
        {
            foreach (var m in made)
            {
                AssetDatabase.ImportAsset(m.path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(m.path);
                imp.textureType = TextureImporterType.Default; imp.sRGBTexture = true; imp.mipmapEnabled = false; imp.npotScale = TextureImporterNPOTScale.None;
                imp.alphaSource = TextureImporterAlphaSource.None; imp.wrapMode = TextureWrapMode.Clamp; imp.filterMode = FilterMode.Bilinear;
                imp.maxTextureSize = 2048; imp.textureCompression = TextureImporterCompression.Compressed; imp.isReadable = false;
                imp.SaveAndReimport();
            }
            var lib = Library();
            var all = lib.clips.Where(c => c != null && made.All(m => m.id != c.id)).ToList();
            foreach (var m in made)
                all.Add(new RaidMoveClipLibrary.Clip { id = m.id, atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(m.path), columns = Columns, frames = m.frames });
            lib.clips = all.OrderBy(c => c.id, StringComparer.Ordinal).ToArray();
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssetIfDirty(lib);
        }
    }
}
