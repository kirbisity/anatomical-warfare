using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;
using SimArena = Hacs.Sim.Engine.Arena;
using SimWorld = Hacs.Sim.Engine.World;

namespace Hacs.Viewer.Editor
{
    /// <summary>
    /// Contact sheets of every unit the custom battle offers (GV-UNITS), drawn by the viewer as a battle draws them, so a unit that draws wrong is seen
    /// before the placement screen is built on it:
    ///   Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.UnitSheets.Render -captureOut DIR [-ffmpeg EXE]
    ///       [-only england,ming,themes,riot (factions, groups, unit ids)] [-limit N] [-perWorld 8] [-steps 24] [-cell 400x500] [-turn 40] [-lift 0.2] [-design N] [-perSheet 24] [-budgetMin 11] [-place field] [-floorGb 5.5] [-waitSec 120]
    /// The units are custombattle.js customUnitsOf's (Content/Setups CustomBattles: each faction's period-army ranks in each style, then its roster cards
    /// on foot and on horse where they ride), each man made as the battle makes the unit's first man (MakeAt(0)) and dressed in his faction's colours as
    /// the red side (armythemes.js factionThemes, themedMan). After them, every ARMY_THEMES theme on a unit of a kit it dresses ("themes"). Up to 8 men
    /// a world (so each is drawn in full: CrowdLod), all red, laid out in a line far apart (a formation `layout`), stepped a few frames by the replay
    /// driver, recorded (BattleRecorder) and opened in the Battle scene in its official look with no plants (the feet show). Each man gets a front cell
    /// and a three-quarter cell (from his right front), framed on his body and horse; cells go to DIR/cells, a line a man to DIR/units.tsv (what the
    /// viewer draws him with: lofted armour or why not, a baked helmet or G1's ellipsoid, the weapons' and shield's meshes, hands, feet, head, horse and
    /// tack), and ffmpeg puts the cells into labelled sheets, DIR/sheets/*.png (each sheet's arguments beside it, to run again). A world that fails to
    /// make is split into single men; a man that still fails gets a red cell naming the error. New worlds stop after -budgetMin minutes, so a sitting
    /// ends in time, or while the machine's free memory (RAM or commit) is under -floorGb, so the memory watchdog never has to stop it; what was drawn is
    /// kept, and units.tsv, cells.tsv and each cell's label (cNNNN.txt) are written as it goes, so a stopped run's cells can still be made into sheets.
    /// Needs a graphics device (no -nographics); exits the editor itself.
    /// </summary>
    public static class UnitSheets
    {
        private const float VerticalFov = 26f;
        // (-turn: the three-quarter cell's angle from his front, degrees, 40 by default; 150 looks from behind his right. -lift: the camera's height over the
        // frame's centre, metres, 0.2 by default; below zero it looks up under the hems, at the insides of a coat's panels)
        private static float ThreeQuarter = 40f, Lift = 0.2f;
        private const double Dt = 1.0 / 60;
        private const int LabelHeight = 58;

        private sealed class Subject
        {
            public string Group, Id, Label, Kind, Style, Note = "";
            public bool Mounted, Standards;
            public BodyInputs Inputs;
            public Func<BodyInputs> Raw;
        }

        private sealed class Cell
        {
            public string Group, File, Label;
        }

        /// <summary>The arguments to read in place of the command line's (a live editor's script run sets them; null: the command line).</summary>
        public static string[] ArgsOverride;

        private static string Argument(string name)
        {
            string[] args = ArgsOverride ?? global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        private static int IntArg(string name, int or) => int.TryParse(Argument(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : or;

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatus
        {
            public uint Length, Load;
            public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

        /// <summary>The machine's free memory in GB, the less of free RAM and free commit (what the watchdog reads), or +inf where it cannot be read.</summary>
        private static double FreeGb()
        {
            var m = new MemoryStatus { Length = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
            try { return GlobalMemoryStatusEx(ref m) ? Math.Min(m.AvailPhys, m.AvailPageFile) / 1073741824.0 : double.PositiveInfinity; }
            catch (Exception) { return double.PositiveInfinity; }
        }

        public static void Render()
        {
            string outDir = Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            string ffmpeg = Argument("-ffmpeg");
            string[] only = Argument("-only")?.Split(',');
            int limit = IntArg("-limit", int.MaxValue), perWorld = Math.Max(1, Math.Min(8, IntArg("-perWorld", 8))), steps = Math.Max(0, IntArg("-steps", 24));
            int perSheet = Math.Max(1, IntArg("-perSheet", 24)), columns = Math.Max(1, IntArg("-columns", 8));
            double budgetMs = IntArg("-budgetMin", 11) * 60000.0;
            string place = Argument("-place") ?? "field";
            double floorGb = double.TryParse(Argument("-floorGb"), NumberStyles.Float, CultureInfo.InvariantCulture, out double fg) ? fg : 5.5;
            int waitSec = IntArg("-waitSec", 120);
            var waited = new Stopwatch();
            string stoppedBy = null;
            int width = 400, height = 500;
            string cellArg = Argument("-cell");
            if (cellArg != null) { string[] wh = cellArg.Split('x'); width = int.Parse(wh[0], CultureInfo.InvariantCulture); height = int.Parse(wh[1], CultureInfo.InvariantCulture); }
            // (each cell drawn at -supersample times its size and kept so, for a close look; the sheets scale it down, the edges smoothed)
            int ss = Math.Max(1, Math.Min(3, IntArg("-supersample", 2)));
            ThreeQuarter = IntArg("-turn", 40);
            int design = IntArg("-design", -1);
            Lift = float.TryParse(Argument("-lift"), NumberStyles.Float, CultureInfo.InvariantCulture, out float lift) ? lift : 0.2f;
            string cellsDir = Path.Combine(outDir, "cells"), sheetsDir = Path.Combine(outDir, "sheets");
            Directory.CreateDirectory(cellsDir);
            Directory.CreateDirectory(sheetsDir);
            File.Delete(Path.Combine(outDir, "cells.tsv"));
            var clock = Stopwatch.StartNew();

            // ---- the units
            var data = CSharpSim.Data;
            Tables t = data.T;
            var factions = new FactionBook(t, FactionsTables.Load());
            var roster = new RosterCards(t, factions, RosterCardsTables.Load(), data.ReadData);
            var themesTables = ArmyThemesTables.Load();
            var themes = new ArmyThemes(t, themesTables);
            var cast = new CastMakers(t, CastTables.Load());
            var scenarios = new Scenarios(t, cast, ScenariosTables.Load(), themes);
            var cost = new ArmyCost(t, ArmyCostTables.Load());
            var muster = new Muster(t, factions, scenarios, themes, MusterTables.Load());
            var armies = new RandomArmy(t, factions, roster, scenarios, cost, themes, muster, RandomArmyTables.Load());
            var editor = new UnitEditor(t, cost, cast, UnitEditTables.Load());
            var custom = new CustomBattles(t, factions, roster, scenarios, cost, themes, muster, armies, editor, CustomBattleTables.Load());
            var content = new WorldContent(PlaceLieTables.Load(), cost);

            bool Wanted(string group, string key) => only == null || Array.IndexOf(only, key) >= 0 || Array.IndexOf(only, group) >= 0;
            var subjects = new List<Subject>();
            var seen = new HashSet<string>();
            List<CustomFaction> list = custom.CustomFactions();
            for (int f = 0; f < list.Count; f++)
            {
                CustomFaction faction = list[f];
                string group = "kit-" + f.ToString("00", CultureInfo.InvariantCulture) + "-" + faction.Key;
                LevelPlain red = themes.FactionThemes(new[] { faction.Key }, new[] { faction.Key }, factions.PolityKey)["red"];
                foreach (SetupUnit unit in custom.CustomUnitsOf(faction.Key)) // js-for-of
                {
                    if (!seen.Add(unit.Id)) continue;
                    var s = new Subject { Group = group, Id = unit.Id, Label = unit.Label, Mounted = unit.Mounted };
                    SetupUnit made = unit;
                    s.Raw = () => made.MakeAt(0);
                    try
                    {
                        BodyInputs raw = s.Raw();
                        // (-design N: every kit unit in its outfit's design N, where it has one, to see one design across a faction)
                        if (design >= 0 && raw.Outfit != null && t.Outfits.Outfits[raw.Outfit.Kind] is OutfitSpec spec && design < spec.Designs.Length) raw.Outfit.Design = design;
                        s.Kind = raw.Outfit?.Kind ?? "";
                        s.Style = raw.Style ?? "";
                        try { s.Inputs = themes.ThemedMan(raw, red); }
                        catch (Exception e) { s.Inputs = raw; s.Note = "unthemed: " + e.GetType().Name + " " + e.Message; }
                    }
                    catch (Exception e) { s.Note = "not made: " + e.GetType().Name + " " + e.Message; }
                    if (Wanted(group, faction.Key) || (only != null && Array.IndexOf(only, unit.Id) >= 0)) subjects.Add(s);
                }
            }
            // every ARMY_THEMES theme on the first man on foot of each of (up to two of) the kits it dresses, as its side's leader would wear it (a standard)
            var kitSubjects = new List<Subject>(subjects.Count);
            foreach (Subject s in subjects) if (s.Inputs != null) kitSubjects.Add(s); // js-for-of
            if (only == null || Array.IndexOf(only, "themes") >= 0)
            {
                // (the kinds are looked for over every faction's units, whatever -only kept)
                var allByKind = new Dictionary<string, Func<BodyInputs>>();
                var labelByKind = new Dictionary<string, string>();
                for (int f = 0; f < list.Count; f++)
                    foreach (SetupUnit unit in custom.CustomUnitsOf(list[f].Key)) // js-for-of
                    {
                        if (unit.Mounted) continue;
                        SetupUnit made = unit;
                        try
                        {
                            string kind = made.MakeAt(0).Outfit?.Kind;
                            if (kind != null && !allByKind.ContainsKey(kind)) { allByKind[kind] = () => made.MakeAt(0); labelByKind[kind] = made.Label; }
                        }
                        catch (Exception) { }
                    }
                foreach (KeyValuePair<string, DataNode> theme in themesTables.Tables["ARMY_THEMES"].Members) // js-for-of
                {
                    int taken = 0;
                    if (!theme.Value.Has("kinds")) continue;
                    foreach (KeyValuePair<string, DataNode> kind in theme.Value["kinds"].Members) // js-for-of
                    {
                        if (taken >= 2 || !allByKind.TryGetValue(kind.Key, out Func<BodyInputs> make)) continue;
                        taken++;
                        var s = new Subject { Group = "themes", Id = theme.Key + "/" + kind.Key, Label = theme.Key + " on " + labelByKind[kind.Key], Kind = kind.Key, Raw = make, Standards = true };
                        try
                        {
                            BodyInputs raw = make();
                            s.Style = raw.Style ?? "";
                            s.Inputs = themes.ThemedMan(raw, LevelPlain.Array(new List<LevelPlain> { LevelPlain.Of(theme.Key) }));
                        }
                        catch (Exception e) { s.Note = "not themed: " + e.GetType().Name + " " + e.Message; }
                        subjects.Add(s);
                    }
                }
            }
            if (subjects.Count > limit) subjects.RemoveRange(limit, subjects.Count - limit);
            Debug.Log("[units] " + subjects.Count + " subjects (" + kitSubjects.Count + " units) in " + clock.ElapsedMilliseconds + " ms");

            // ---- the worlds: up to perWorld men each, one group at a time
            var worlds = new List<List<Subject>>();
            for (int i = 0; i < subjects.Count;)
            {
                var w = new List<Subject>();
                string group = subjects[i].Group;
                while (i < subjects.Count && w.Count < perWorld && subjects[i].Group == group) w.Add(subjects[i++]);
                worlds.Add(w);
            }

            // ---- the scene
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ViewerSceneBuilder.ScenePath);
            BattleViewer viewer = UnityEngine.Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no BattleViewer in the scene");
            ArenaView.NoPlants = true;
            // (capture only: the paddock rail no longer crosses a figure; Fable review 1, B #12)
            PlaceView.NoRail = true;
            viewer.Official = true;
            int drawW = width * ss, drawH = height * ss;
            var target = new RenderTexture(drawW, drawH, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = width / (float)height;
            var shot = new Texture2D(drawW, drawH, TextureFormat.RGBA32, false);
            // (a weapon renderer of the viewer's own meshes, to say which of a man's weapons and shield are drawn as meshes and which as G1's rods and discs)
            WeaponRenderer meshCheck = null;
            TextAsset weaponBytes = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Hacs/Viewer/Weapons/weaponmeshes.bytes");
            if (weaponBytes != null) meshCheck = new WeaponRenderer(new WeaponMeshes(WeaponMeshFile.FromBytes(weaponBytes.bytes)), new Material(Shader.Find(BattleViewer.PropShader)));

            var cells = new List<Cell>();
            var tsv = new StringBuilder("cell\tgroup\tid\tlabel\tmounted\tkind\tstyle\tdress\tarmour\thelmet\thead\thands\tfeet\tmain\toff\tshield\thorse\ttack\tstate\tnote\n");
            var work = new Queue<Action>();
            int next = 0, worldsDone = 0;
            var none = new OrderedSet<double>();

            string CellPath(int index) => Path.Combine(cellsDir, "c" + index.ToString("0000", CultureInfo.InvariantCulture) + ".png");

            void SaveShot(Subject s, string view)
            {
                RenderTexture.active = target;
                shot.ReadPixels(new Rect(0, 0, drawW, drawH), 0, 0);
                RenderTexture.active = null;
                string file = CellPath(cells.Count);
                File.WriteAllBytes(file, shot.EncodeToPNG());
                Keep(new Cell { Group = s.Group, File = file, Label = LabelOf(s, view) });
            }

            // (each cell's label beside it, and the manifest's line, as soon as it is drawn)
            void Keep(Cell c)
            {
                cells.Add(c);
                File.WriteAllText(Path.ChangeExtension(c.File, ".txt"), c.Label, new UTF8Encoding(false));
                File.AppendAllText(Path.Combine(outDir, "cells.tsv"), Path.GetFileName(c.File) + "\t" + c.Group + "\t" + c.Label.Replace("\n", " | ") + "\n", new UTF8Encoding(false));
            }

            void Failed(Subject s, string why)
            {
                var red = new Color32[drawW * drawH];
                for (int p = 0; p < red.Length; p++) red[p] = new Color32(90, 16, 16, 255);
                shot.SetPixels32(red);
                shot.Apply();
                foreach (string view in new[] { "front", "3/4" }) // js-for-of
                {
                    string file = CellPath(cells.Count);
                    File.WriteAllBytes(file, shot.EncodeToPNG());
                    Keep(new Cell { Group = s.Group, File = file, Label = s.Label + " FAILED\n" + s.Id + "\n" + Trim(why, 60) });
                }
                tsv.Append(cells.Count - 2).Append('\t').Append(s.Group).Append('\t').Append(s.Id).Append('\t').Append(s.Label).Append('\t').Append(s.Mounted).Append('\t').Append(s.Kind).Append('\t').Append(s.Style)
                    .Append("\t\t\t\t\t\t\t\t\t\t\t\tFAILED\t").Append(Tsv(why)).Append('\n');
                Debug.LogWarning("[units] " + s.Id + " failed: " + why);
            }

            void OpenWorld(List<Subject> group)
            {
                var timer = Stopwatch.StartNew();
                foreach (Subject s in group.ToArray()) // js-for-of
                    if (s.Inputs == null) { Failed(s, s.Note); group.Remove(s); }
                if (group.Count == 0) return;
                // (a world or a viewer that fails with several men in it is made again a man at a time, so the one at fault is named)
                bool Split(string why)
                {
                    if (group.Count == 1) { Failed(group[0], why); return false; }
                    Debug.LogWarning("[units] a world of " + group.Count + " failed (" + why + "): each alone");
                    var singles = new List<List<Subject>>();
                    foreach (Subject s in group) singles.Add(new List<Subject> { s }); // js-for-of
                    worlds.InsertRange(next, singles);
                    return true;
                }
                SimWorld world;
                byte[] bytes;
                BattleResult result;
                double madeMs;
                try
                {
                    world = MakeWorld(t, content, group, place);
                    madeMs = timer.Elapsed.TotalMilliseconds;
                    SimWorld made = world;
                    var start = new BattleStart
                    {
                        Key = "gv-units-" + worldsDone, Title = "GV-UNITS " + group[0].Group, Place = place, Made = "createWorld", Driver = "replay",
                        Make = () => made,
                        Step = w =>
                        {
                            Hacs.Game.SimStep.ThinkAll(data.Ai, w, Dt, none);
                            Stepping.Step(w, Dt);
                        },
                    };
                    bytes = BattleRecorder.RecordBytes(t, data.Faces, start, new BattleRun { Steps = steps, Stride = 1 }, out result);
                }
                catch (Exception e)
                {
                    Split("createWorld: " + e.GetType().Name + ": " + e.Message);
                    return;
                }
                // (round 15: -saveReplays DIR, each world's recording kept, for the showcase's close captures: NeckCapture -necks PATH:man:frame)
                if (Argument("-saveReplays") is string keep) { Directory.CreateDirectory(keep); File.WriteAllBytes(Path.Combine(keep, group[0].Group + "-" + (worldsDone + 1) + ".bytes"), bytes); }
                string stop = result.Stop != null ? "stopped at step " + result.StopStep + ": " + result.Stop.GetType().Name + " " + result.Stop.Message : "";
                if (stop.Length > 0) Debug.LogWarning("[units] " + group[0].Group + ": " + stop);
                double recordMs = timer.Elapsed.TotalMilliseconds - madeMs;
                RecordedJsFrames record;
                try
                {
                    record = RecordedJsFrames.FromBytes(bytes);
                    viewer.Open(record);
                    viewer.Playback.Playing = false;
                    viewer.Figures.HandsFeet.Background = false;
                    viewer.AfterCameraPlaced = null;
                    viewer.Playback.SeekFrame(record.FrameCount - 1);
                    viewer.SnapCamera();
                    viewer.DrawFrame();
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[units] viewer: " + e);
                    Split("viewer: " + e.GetType().Name + ": " + e.Message);
                    return;
                }
                worldsDone++;
                Debug.Log("[units] world " + worldsDone + " (" + group[0].Group + ", " + group.Count + " men): made " + madeMs.ToString("0") + " ms, " + result.Frames + " frames recorded in "
                    + recordMs.ToString("0") + " ms, opened in " + (timer.Elapsed.TotalMilliseconds - madeMs - recordMs).ToString("0") + " ms; " + (clock.ElapsedMilliseconds / 1000) + " s in all");
                if (record.FighterCount != group.Count) Debug.LogWarning("[units] the record holds " + record.FighterCount + " men for " + group.Count + " subjects");
                meshCheck?.Bind(record);
                for (int i = 0; i < group.Count && i < record.FighterCount; i++)
                {
                    int man = i;
                    Subject s = group[i];
                    work.Enqueue(() =>
                    {
                        Diagnose(viewer, record, meshCheck, man, s, cells.Count, tsv, stop);
                        Shoot(viewer, man, false);
                        SaveShot(s, "front");
                    });
                    work.Enqueue(() =>
                    {
                        Shoot(viewer, man, true);
                        SaveShot(s, "3/4");
                    });
                }
            }

            void Finish()
            {
                EditorApplication.update -= Tick;
                viewer.ViewCamera.targetTexture = null;
                target.Release();
                File.WriteAllText(Path.Combine(outDir, "units.tsv"), tsv.ToString(), new UTF8Encoding(false));
                int sheets = Sheets(ffmpeg, cells, cellsDir, sheetsDir, width, height, perSheet, columns);
                var undrawn = new List<string>();
                for (int w = next; w < worlds.Count; w++) if (!undrawn.Contains(worlds[w][0].Group)) undrawn.Add(worlds[w][0].Group);
                Debug.Log("[units] " + worldsDone + " worlds, " + cells.Count + " cells, " + sheets + " sheets, " + (next < worlds.Count ? (worlds.Count - next) + " worlds left undrawn (" + stoppedBy + "): -only " + string.Join(",", undrawn) : "every world drawn")
                    + "; " + (clock.ElapsedMilliseconds / 1000) + " s");
                // (a live editor's run, args given by ArgsOverride, keeps the editor open)
                if (ArgsOverride == null) global::Hacs.Prefs.EditorArgs.Exit(0);
                ArgsOverride = null;
                PlaceView.NoRail = false;
            }

            void Tick()
            {
                try
                {
                    if (work.Count > 0) { work.Dequeue()(); return; }
                    if (next < worlds.Count && worldsDone > 0)
                    {
                        // (between worlds: units.tsv as far as it goes, the last world's meshes let go, and the machine's memory read)
                        File.WriteAllText(Path.Combine(outDir, "units.tsv"), tsv.ToString(), new UTF8Encoding(false));
                        EditorUtility.UnloadUnusedAssetsImmediate();
                        GC.Collect();
                    }
                    double free = FreeGb();
                    // (under the floor, the next world waits for the memory to come back, as the compilers and import workers of the editor's start let go
                    // of theirs, up to -waitSec in all; past that the run stops and keeps what it drew)
                    if (free < floorGb && waited.Elapsed.TotalSeconds < waitSec && clock.Elapsed.TotalMilliseconds <= budgetMs)
                    {
                        if (!waited.IsRunning) Debug.Log("[units] free memory " + free.ToString("0.0", CultureInfo.InvariantCulture) + " GB, under the floor: waiting");
                        waited.Start();
                        return;
                    }
                    if (waited.IsRunning) { waited.Stop(); Debug.Log("[units] free memory " + free.ToString("0.0", CultureInfo.InvariantCulture) + " GB after " + waited.Elapsed.TotalSeconds.ToString("0") + " s of waiting in all"); }
                    if (clock.Elapsed.TotalMilliseconds > budgetMs) stoppedBy = "the budget";
                    else if (free < floorGb) stoppedBy = "free memory " + free.ToString("0.0", CultureInfo.InvariantCulture) + " GB, under the floor";
                    if (next >= worlds.Count || stoppedBy != null) { Finish(); return; }
                    Debug.Log("[units] free memory " + free.ToString("0.0", CultureInfo.InvariantCulture) + " GB, this editor " + (Process.GetCurrentProcess().PrivateMemorySize64 >> 20) + " MB");
                    OpenWorld(worlds[next++]);
                }
                catch (Exception e)
                {
                    Debug.LogError("[units] " + e);
                    try { Finish(); }
                    catch (Exception again) { Debug.LogError("[units] " + again); global::Hacs.Prefs.EditorArgs.Exit(1); }
                }
            }
            EditorApplication.update += Tick;
        }

        /// <summary>The men of a world laid out in a line across the field, far apart, all red, facing the same way; no standards but for a theme's men.</summary>
        private static SimWorld MakeWorld(Tables t, WorldContent content, List<Subject> group, string place)
        {
            const double spacing = 7;
            var entries = new List<WorldEntry>(group.Count);
            var layout = new double[group.Count][];
            for (int i = 0; i < group.Count; i++)
            {
                entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(group[i].Inputs), Corner = "red" });
                layout[i] = new[] { 0.0, (i - (group.Count - 1) / 2.0) * spacing };
            }
            var arena = new SimArena { HalfX = 24, HalfZ = Math.Max(14, group.Count * spacing / 2 + 8) };
            arena.JsKeysFrom("halfX", "halfZ");
            var rules = new Rules();
            if (!group[0].Standards) rules.NoStandards = true;
            var formation = new OrderedMap<string, SideOrder>();
            formation["red"] = new SideOrder { Layout = layout, Front = 0 };
            var options = new WorldOptions { Seed = 1, Arena = arena, Rules = rules, Place = place == "none" ? null : place, Formation = formation };
            SimWorld world = global::Hacs.Sim.Engine.Sim.CreateWorld(t, entries, content.Given(options));
            world.LargeBattle = false;
            world.SimQuality = "high";
            return world;
        }

        /// <summary>The camera on man <paramref name="man"/> as last posed: before him or from his right front, his body and horse filling the cell.</summary>
        private static void Shoot(BattleViewer viewer, int man, bool threeQuarter)
        {
            viewer.AfterCameraPlaced = v => Place(v, man, threeQuarter);
            viewer.DrawFrame();
            viewer.ViewCamera.Render();
        }

        private static void Place(BattleViewer viewer, int man, bool threeQuarter)
        {
            FrameBuffer f = viewer.Bodies.Posed ?? viewer.Drawn;
            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), max = -min;
            void Take(Vector3 p) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
            for (int p = 0; p < FrameBuffer.ParticleFloats / 3; p++) Take(f.Particle(man, p));
            FighterInfo info = viewer.Source.Fighter(man);
            if (info.Horse != null)
            {
                int at = f.HorseOffset[man];
                for (int c = 0; c < info.Horse.Capsules * 2; c++) Take(new Vector3(f.Horse[at + c * 3], f.Horse[at + c * 3 + 1], f.Horse[at + c * 3 + 2]));
                int legs = at + info.Horse.Capsules * 6;
                for (int l = 0; l < info.Horse.Legs * 3; l++) Take(new Vector3(f.Horse[legs + l * 3], f.Horse[legs + l * 3 + 1], f.Horse[legs + l * 3 + 2]));
            }
            // (room over the head for a helmet's crest or plume, and under the feet)
            max.y += 0.38f;
            min.y -= 0.06f;
            Vector3 lHip = f.Particle(man, P.LHip), rHip = f.Particle(man, P.RHip);
            Vector3 face = SimDrawn.Cross(lHip - rHip, Vector3.up);
            face.y = 0;
            face = face.sqrMagnitude > 1e-6f ? face.normalized : Vector3.right;
            Vector3 way = threeQuarter ? Quaternion.AngleAxis(ThreeQuarter, Vector3.up) * face : face;
            Vector3 centre = (min + max) * 0.5f;
            Vector3 right = Vector3.Cross(Vector3.up, -way).normalized;
            float halfW = 0, halfH = 0, near = 0;
            for (int k = 0; k < 8; k++)
            {
                Vector3 corner = new Vector3((k & 1) == 0 ? min.x : max.x, (k & 2) == 0 ? min.y : max.y, (k & 4) == 0 ? min.z : max.z) - centre;
                halfW = Mathf.Max(halfW, Mathf.Abs(Vector3.Dot(corner, right)));
                halfH = Mathf.Max(halfH, Mathf.Abs(corner.y));
                near = Mathf.Max(near, Vector3.Dot(corner, way));
            }
            Camera camera = viewer.ViewCamera;
            camera.fieldOfView = VerticalFov;
            float tanV = Mathf.Tan(VerticalFov * 0.5f * Mathf.Deg2Rad), tanH = tanV * camera.aspect;
            float distance = Mathf.Max(halfH / tanV, halfW / tanH) * 1.06f + near;
            camera.transform.position = centre + way * distance + Vector3.up * Lift;
            camera.transform.LookAt(centre);
        }

        /// <summary>What the viewer draws man <paramref name="man"/> with, a line of units.tsv.</summary>
        private static void Diagnose(BattleViewer viewer, IFrameSource source, WeaponRenderer meshes, int man, Subject s, int cell, StringBuilder tsv, string stop)
        {
            FrameBuffer f = viewer.Bodies.Posed ?? viewer.Drawn;
            FighterInfo info = source.Fighter(man);
            byte flags = f.Flags[man];
            string Weapon(bool has, int kind)
            {
                if (!has) return "";
                string name = kind < source.Weapons.Count ? source.Weapons[kind].Kind : "?" + kind;
                return name + (meshes != null && meshes.HasWeaponMesh(kind) ? "" : " (rod)");
            }
            string shield = "";
            if (FrameFlags.HasShield(flags))
            {
                byte k = f.ShieldKind[man];
                shield = (k > 0 && k <= source.Shields.Count ? source.Shields[k - 1].Kind : "?") + (meshes != null && meshes.DrawsShield(k) ? "" : " (disc)");
            }
            BodyRenderer bodies = viewer.Bodies;
            MachineKind machine = bodies.Machine(man);
            string armour = !bodies.Lofted(man) ? "not lofted" : machine == MachineKind.Robot ? "machine shells" : machine == MachineKind.Dog ? "robot dog's load (not drawn)"
                : BodyRenderer.ApeOf(info) != null ? "ape body" : bodies.ArmourOf(man) != null ? (machine == MachineKind.Exo ? "lofted armour + exoframe" : "lofted armour") : "bare: " + bodies.ArmourNote(man);
            bool baked = viewer.Helmets != null && viewer.Helmets.Draws(source, man, bodies);
            string helmet = baked ? (viewer.Helmets.LookPiecesOf(source, man) != null ? "baked look" : "baked") : info.Helm.a > 0 ? "G1 ellipsoid" : "none";
            string horse = "", tack = "";
            if (info.Horse != null)
            {
                horse = (viewer.Horses.Draws(man) ? "drawn " : viewer.Machines != null && viewer.Machines.KindOf(man) == MachineKind.Dog ? "robot dog " : "G1 capsules ") + info.Horse.Breed + "/" + info.Horse.Barding + (info.Horse.Robot ? " robot" : "");
                tack = viewer.Horses.Tack == null ? "no tack file" : viewer.Horses.Tack.ModelOf(info.Horse) != null ? "baked" : "not baked";
            }
            string dress = info.Dress == null ? "" : info.Dress.Kind + "/" + info.Dress.Design.ToString(CultureInfo.InvariantCulture) + (info.Dress.BareHead ? " bareHead" : "") + (info.Dress.Second.Length > 0 ? " belt:" + info.Dress.Second : "");
            string state = (FrameFlags.State(flags) == FrameFlags.Up ? "up" : FrameFlags.State(flags) == FrameFlags.Down ? "down" : "out") + (FrameFlags.Mounted(flags) ? " mounted" : "");
            tsv.Append(cell).Append('\t').Append(s.Group).Append('\t').Append(s.Id).Append('\t').Append(Tsv(s.Label)).Append('\t').Append(s.Mounted).Append('\t').Append(s.Kind).Append('\t').Append(s.Style).Append('\t')
                .Append(dress).Append('\t').Append(Tsv(armour)).Append('\t').Append(helmet).Append('\t').Append(viewer.Heads != null && viewer.Heads.Draws(man) ? "photo" : "G1 ball").Append('\t')
                .Append(viewer.Figures.HandsFeet.DrawsHands(man) ? "drawn" : "balls").Append('\t').Append(viewer.Figures.HandsFeet.DrawsFeet(man) ? "drawn" : "G1 boots").Append('\t')
                .Append(Weapon(FrameFlags.HasMain(flags), f.MainKind[man])).Append('\t').Append(Weapon(FrameFlags.HasOff(flags), f.OffKind[man])).Append('\t').Append(shield).Append('\t')
                .Append(horse).Append('\t').Append(tack).Append('\t').Append(state).Append('\t').Append(Tsv((s.Note + " " + stop).Trim())).Append('\n');
        }

        private static string LabelOf(Subject s, string view) =>
            Trim(s.Label + (s.Mounted ? " (horse)" : "") + "  [" + view + "]", 48) + "\n" + Trim(s.Id, 48) + "\n" + Trim(s.Kind + " · " + s.Style, 48);

        private static string Trim(string text, int most) => text == null ? "" : text.Length <= most ? text : text.Substring(0, most - 1) + "…";

        private static string Tsv(string text) => (text ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');

        /// <summary>The cells, a group's at a time, as sheets of <paramref name="perSheet"/> cells with their labels under them (ffmpeg); the number written.</summary>
        private static int Sheets(string ffmpeg, List<Cell> cells, string cellsDir, string sheetsDir, int width, int height, int perSheet, int columns)
        {
            var groups = new List<string>();
            foreach (Cell c in cells) if (!groups.Contains(c.Group)) groups.Add(c.Group); // js-for-of
            int written = 0;
            foreach (string group in groups) // js-for-of
            {
                var mine = cells.FindAll(c => c.Group == group);
                for (int part = 0; part * perSheet < mine.Count; part++)
                {
                    var page = mine.GetRange(part * perSheet, Math.Min(perSheet, mine.Count - part * perSheet));
                    string name = group + "-" + (part + 1) + ".png";
                    var args = new StringBuilder("-loglevel error -y");
                    var graph = new StringBuilder();
                    var layout = new StringBuilder();
                    for (int i = 0; i < page.Count; i++)
                    {
                        string file = Path.GetFileName(page[i].File);
                        string label = Path.ChangeExtension(file, ".txt");
                        File.WriteAllText(Path.Combine(cellsDir, label), page[i].Label, new UTF8Encoding(false));
                        args.Append(" -i ").Append(file);
                        graph.Append('[').Append(i).Append(":v]scale=").Append(width).Append(':').Append(height).Append(":flags=area,pad=iw:ih+").Append(LabelHeight).Append(":0:0:color=0x1c1c1c,drawtext=fontfile='C\\:/Windows/Fonts/arial.ttf':textfile='").Append(label)
                            .Append("':expansion=none:fontsize=15:fontcolor=0xf0f0f0:line_spacing=3:x=6:y=h-").Append(LabelHeight - 4).Append("[v").Append(i).Append("];");
                        if (i > 0) layout.Append('|');
                        layout.Append((i % columns) * width).Append('_').Append((i / columns) * (height + LabelHeight));
                    }
                    for (int i = 0; i < page.Count; i++) graph.Append("[v").Append(i).Append(']');
                    graph.Append(page.Count > 1 ? "xstack=inputs=" + page.Count + ":layout=" + layout + ":fill=0x1c1c1c" : "null").Append("[out]");
                    string output = Path.Combine(sheetsDir, name);
                    args.Append(" -filter_complex \"").Append(graph).Append("\" -map \"[out]\" -frames:v 1 \"").Append(output).Append('"');
                    File.WriteAllText(Path.Combine(sheetsDir, Path.ChangeExtension(name, ".ffargs.txt")), args.ToString(), new UTF8Encoding(false));
                    if (string.IsNullOrEmpty(ffmpeg)) continue;
                    try
                    {
                        var info = new ProcessStartInfo(ffmpeg, args.ToString()) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, WorkingDirectory = cellsDir };
                        using Process process = Process.Start(info);
                        string errors = process.StandardError.ReadToEnd();
                        process.WaitForExit();
                        if (process.ExitCode != 0) Debug.LogWarning("[units] ffmpeg (" + name + ") exited " + process.ExitCode + ": " + errors);
                        else written++;
                    }
                    catch (Exception e) { Debug.LogWarning("[units] ffmpeg (" + name + "): " + e.Message); }
                }
            }
            return written;
        }
    }
}
