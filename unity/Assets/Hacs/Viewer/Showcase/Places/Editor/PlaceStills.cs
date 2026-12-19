using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Viewer.Showcase.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places.Editor
{
    /// <summary>
    /// Slice L0's Unity proofs (batch; UNITY-RUN.md has the command lines):
    /// <see cref="Flagships"/>, the three flagships (the wood, the Colosseum, the field) drawn before the place families (PlaceLookApplier.Bypass: ShowcaseLooks.Spec and
    /// the old rules) twice and through them once, each pair's pixels compared: through the families must differ from before no more than before differs from itself;
    /// <see cref="ContactSheet"/>, the 29 places' first light at the tier the command line names (-placeTier phone, else the PC's), one wide shot each, in a 6 x 5 sheet.
    /// </summary>
    public static class PlaceStills
    {
        private static string Rgb(Color c) => c.r.ToString("0.00") + "/" + c.g.ToString("0.00") + "/" + c.b.ToString("0.00");

        private static int Width = 960, Height = 540;
        private const int Settle = 4, Columns = 6, ThumbWidth = 400, ThumbHeight = 225;

        // ---- the flagships before and after

        /// <summary>-placeOut DIR [-placeFrame 150] [-size WxH] [-off ...] [-set ...]: PNGs, flagships.txt with each comparison, exit 1 if any after differs beyond its before's own noise.</summary>
        public static void Flagships()
        {
            string outDir = Argument("-placeOut") ?? throw new ArgumentException("-placeOut <dir> is required");
            Directory.CreateDirectory(outDir);
            int frame = int.Parse(Argument("-placeFrame") ?? "150");
            ShowcaseDirector director = Open();
            BattleViewer viewer = director.Viewer;
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            string baseline = Argument("-placeBaseline");
            var jobs = new Queue<(string fight, int look, ShotKind shot, string pass)>();
            foreach ((string fight, int look) in new[] { ("duel-sengoku", ShowcaseLooks.Mist), ("duel-colosseum", ShowcaseLooks.Dust), ("duel-field", ShowcaseLooks.GoldenHour) })
                foreach (ShotKind shot in new[] { ShotKind.LowClose, ShotKind.Wide })
                    foreach (string pass in new[] { "warm", "before", "before-again", "after" }) jobs.Enqueue((fight, look, shot, pass));
            var report = new StringBuilder("# L0 flagships: before the place families (twice) and through them" + (baseline != null ? "; and through them against " + baseline + "'s before" : "") + "\n");
            var shots = new Dictionary<string, Color32[]>();
            var rootLights = new Dictionary<string, float>();
            bool failed = false;
            string open = null;
            int stage = 0;
            (string fight, int look, ShotKind shot, string pass) job = default;
            bool have = false;
            RunPerTick(() =>
            {
                if (!have)
                {
                    if (jobs.Count == 0)
                    {
                        // (each root's measured light into its family asset: PlaceFamily.RootLight, which PlaceLookApplier.KeyFor exposes the family's places against)
                        foreach (KeyValuePair<string, float> root in rootLights)
                        {
                            var family = AssetDatabase.LoadAssetAtPath<PlaceFamily>(PlaceLookBuilder.FamiliesPath + "/" + root.Key + ".asset");
                            report.Append("- the root light of ").Append(root.Key).Append(": ").Append(root.Value.ToString("0.0000")).Append(family != null ? " (was " + family.RootLight.ToString("0.0000") + ")" : " (no family asset)").Append('\n');
                            if (family == null || Mathf.Abs(family.RootLight - root.Value) < 1e-4f) continue;
                            family.RootLight = root.Value;
                            EditorUtility.SetDirty(family);
                        }
                        AssetDatabase.SaveAssets();
                        PlaceLookApplier.Reload();
                        File.WriteAllText(Path.Combine(outDir, "flagships.txt"), report.ToString());
                        viewer.ViewCamera.targetTexture = null; target.Release(); director.End();
                        PlaceLookApplier.Bypass = false;
                        ShowcaseVolumetric.Held = null; NoGrain(false);
                        Debug.Log("[places] flagships " + (failed ? "DIFFER" : "unchanged") + ": " + Path.Combine(outDir, "flagships.txt"));
                        if (failed) throw new InvalidOperationException("a flagship differs through the place families beyond its own noise (flagships.txt)");
                        return false;
                    }
                    job = jobs.Dequeue(); have = true; stage = 0;
                }
                if (stage == 0)
                {
                    PlaceLookApplier.Bypass = job.pass != "after";
                    // (every pass of a shot from the same start: the fight opened again, the particles cleared and seeded alike, the probe taken whole and not eased in,
                    // the march's noise held; the first pass of each shot is a warm-up, not kept, so that what loads or compiles on first sight is in for all three)
                    Hold(director);
                    if (open != job.fight || job.pass == "warm") { viewer.Open(Replay(job.fight)); viewer.Playback.Playing = false; open = job.fight; }
                    director.Retune();
                    director.SetLook(job.look);
                    director.SetShot(job.shot);
                    director.Dust?.Clear();
                    director.Leaves?.Clear();
                    viewer.Playback.SeekFrame(frame);
                    viewer.SnapCamera();
                    stage++;
                    return true;
                }
                if (stage <= Settle) { viewer.SnapCamera(); viewer.DrawFrame(); director.Tick(); stage++; return true; }
                string name = job.fight + "-" + job.shot.ToString().ToLowerInvariant();
                UnityEngine.Random.InitState(Seed);
                Color32[] pixels = Shoot(viewer, target, job.pass == "warm" ? null : Path.Combine(outDir, name + "-" + job.pass + ".png"));
                shots[name + "|" + job.pass] = pixels;
                if (job.pass != "warm") Debug.Log("[places] " + name + " " + job.pass + ": the open air " + (ShowcaseDirector.OpenAir ? "on" : "off") + ", sun " + RenderSettings.sun.transform.eulerAngles.ToString("F3"));
                if (job.pass == "after" && job.shot == ShotKind.Wide)
                {
                    // (the root's light on level ground through its family, as the director meters it: what each place of the family is exposed against)
                    ResolvedLook at = PlaceLookApplier.Resolve(ShowcaseLooks.PlaceOf(viewer.Source));
                    if (at.IsRoot) rootLights[at.Family] = director.LevelLight;
                }
                if (job.pass == "after")
                {
                    Diff(shots[name + "|before"], shots[name + "|before-again"], out int noiseMax, out int noiseCount);
                    Diff(shots[name + "|before"], pixels, out int max, out int count);
                    bool same = max <= noiseMax && count <= noiseCount;
                    failed |= !same;
                    report.Append("- ").Append(name).Append(" (look ").Append(job.look).Append("): before vs before again: max ").Append(noiseMax).Append(", ").Append(noiseCount)
                        .Append(" pixels differ; before vs after: max ").Append(max).Append(", ").Append(count).Append(" pixels differ: ").Append(same ? "unchanged" : "DIFFERS");
                    if (baseline != null)
                    {
                        // (another run's before: the flagships before a change of the code itself, which the bypass does not undo)
                        Color32[] was = Read(Path.Combine(baseline, name + "-before.png"));
                        Diff(was, pixels, out int baseMax, out int baseCount);
                        bool kept = baseMax <= noiseMax && baseCount <= noiseCount;
                        failed |= !kept;
                        report.Append("; the baseline's before vs after: max ").Append(baseMax).Append(", ").Append(baseCount).Append(" pixels differ: ").Append(kept ? "unchanged" : "DIFFERS");
                    }
                    report.Append('\n');
                }
                have = false;
                return true;
            });
        }

        // the largest channel difference (0..255) and how many pixels differ at all
        private static void Diff(Color32[] a, Color32[] b, out int max, out int count)
        {
            max = 0; count = 0;
            for (int i = 0; i < a.Length; i++)
            {
                int d = Math.Max(Math.Abs(a[i].r - b[i].r), Math.Max(Math.Abs(a[i].g - b[i].g), Math.Abs(a[i].b - b[i].b)));
                if (d > 0) count++;
                if (d > max) max = d;
            }
        }

        // ---- the contact sheet

        /// <summary>
        /// -placeOut DIR [-placeTier phone] [-placeKeys a,b,...] [-placeFight duel-field] [-placeFrame 150 | -placeFrames 150,240] [-placeLevel key] [-placeShots Tracking,Wide]
        /// [-placePasses bare,before,after] [-placeWeathers k1,k2|all] [-size WxH] [-off ...] [-set ...]: each place's still from each shot (place-KEY-TIER-SHOT.png), a sheet a shot
        /// (contact-TIER-SHOT.png, the keys in render.js's order, six to a row) and the legend with each frame's cost (contact-TIER.txt); a folder a pass.
        /// </summary>
        public static void ContactSheet()
        {
            string outDir = Argument("-placeOut") ?? throw new ArgumentException("-placeOut <dir> is required");
            ShowcaseForest.ImpostorDump = Argument("-impostorDump");   // (round 14: the impostors' bakes written out, a check)
            // (-placePasses bare,before,after: each pass into its own folder, in one editor session; default: the game as it stands)
            string[] passes = (Argument("-placePasses") ?? (Argument("-placeBare") == "1" ? "bare" : "after")).Split(',');
            // (-placeFrames 150,240,330: each pass at each frame, a folder a frame (f150, ...): blows looked for without a session a frame)
            string[] frames = (Argument("-placeFrames") ?? Argument("-placeFrame") ?? "150").Split(',');
            // (-placeWeathers snow,dawn,...: each pass and frame under each weather key, a folder a key (w-KEY): a custom battle's pick of the one weather's presets,
            // PlaceLookApplier.WeatherKey; "all": the keys of the first place's presets; none: each place under its own weather)
            string weatherList = Argument("-placeWeathers");
            string[] weathers = weatherList == "all" ? new List<string>(WeatherPresets.Keys((Argument("-placeKeys") ?? "").Split(',')[0])).ToArray() : weatherList?.Split(',') ?? new string[] { null };
            int at = 0, total = passes.Length * frames.Length * weathers.Length;
            void Next()
            {
                if (at >= total) { PlaceLookApplier.WeatherKey = null; global::Hacs.Prefs.EditorArgs.Exit(0); return; }
                string weather = weathers[at % weathers.Length];
                int run = at / weathers.Length;
                string pass = passes[run / frames.Length], frame = frames[run % frames.Length];
                at++;
                string dir = passes.Length > 1 ? Path.Combine(outDir, pass) : outDir;
                if (frames.Length > 1) dir = Path.Combine(dir, "f" + frame);
                if (weather != null) dir = Path.Combine(dir, "w-" + weather);
                PlaceLookApplier.WeatherKey = weather;
                ContactSheetPass(dir, pass, int.Parse(frame), Next);
            }
            Next();
        }

        private static void ContactSheetPass(string outDir, string pass, int frame, Action done)
        {
            Directory.CreateDirectory(outDir);
            string fight = Argument("-placeFight") ?? "duel-field";
            string[] keys = Argument("-placeKeys")?.Split(',') ?? PlaceLevels.Keys;
            // (-placeShots Tracking,Wide: each place from each shot, one sheet a shot; -placeBare 1: the place as the game drew it before the director stood the stage)
            string[] shotNames = (Argument("-placeShots") ?? "Wide").Split(',');
            var shots = new ShotKind[shotNames.Length];
            for (int s = 0; s < shots.Length; s++) shots[s] = (ShotKind)Enum.Parse(typeof(ShotKind), shotNames[s], true);
            bool bare = pass == "bare";
            // (the passes: "bare", the viewer's slab, as the game drew a staged place before the director stood it; "before", the stage as slice L0 left it (no
            // dressing); "after", the stage dressed (lane 4))
            PlaceDress.Enabled = pass != "before" && pass != "bare";
            PlaceLookApplier.Level = Argument("-placeLevel");
            string tier = PlaceLookApplier.Tier == PlaceTier.Phone ? "phone" : "pc";
            ShowcaseDirector director = Open();
            if (bare) director.StagePlaces = false;
            if (pass.EndsWith("-ev0")) director.StageExposure = 0f;  // (a pass "after-ev0": the stood place at the root's exposure)
            BattleViewer viewer = director.Viewer;
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            IFrameSource fought = Replay(fight);
            int rows = (keys.Length + Columns - 1) / Columns;
            var sheets = new Texture2D[shots.Length];
            for (int s = 0; s < shots.Length; s++)
            {
                sheets[s] = new Texture2D(Columns * ThumbWidth, rows * ThumbHeight, TextureFormat.RGBA32, false);
                sheets[s].SetPixels32(new Color32[sheets[s].width * sheets[s].height]);
            }
            var legend = new StringBuilder("# contact sheet, " + tier + " tier" + (bare ? " (bare: no stage)" : "") + ": " + fight + " frame " + frame + " in each place, shots " + string.Join(",", shotNames) + "; left to right, top to bottom\n");
            int at = -1, shotAt = shots.Length - 1, stage = 0;
            RunPerTick(() =>
            {
                if (stage == 0)
                {
                    if (++shotAt >= shots.Length) { shotAt = 0; at++; }
                    if (at >= keys.Length)
                    {
                        for (int s = 0; s < shots.Length; s++)
                        {
                            sheets[s].Apply();
                            File.WriteAllBytes(Path.Combine(outDir, "contact-" + tier + "-" + shotNames[s].ToLowerInvariant() + ".png"), sheets[s].EncodeToPNG());
                        }
                        File.WriteAllText(Path.Combine(outDir, "contact-" + tier + ".txt"), legend.ToString());
                        viewer.ViewCamera.targetTexture = null; target.Release(); director.End();
                        PlaceLookApplier.Level = null;
                        ShowcaseVolumetric.Held = null; NoGrain(false);
                        Debug.Log("[places] contact sheet: " + outDir);
                        PlaceDress.Enabled = true;
                        done();
                        return false;
                    }
                    string key = keys[at];
                    Hold(director);
                    if (shotAt == 0)
                    {
                        // (the director stands the place as it opens: PlaceStage for a place the parity look does not draw, unless bare)
                        viewer.Open(new PlaceOver(fought, key));
                        viewer.Playback.Playing = false;
                        director.SetLook(ShowcaseLooks.ForPlace(key));
                    }
                    director.SetShot(shots[shotAt]);
                    director.Dust?.Clear();
                    director.Leaves?.Clear();
                    viewer.Playback.SeekFrame(frame);
                    viewer.SnapCamera();
                    stage = 1;
                    return true;
                }
                if (stage <= Settle) { viewer.SnapCamera(); viewer.DrawFrame(); director.Tick(); stage++; return true; }
                string place = keys[at];
                UnityEngine.Random.InitState(Seed);
                Shoot(viewer, target, Path.Combine(outDir, "place-" + place + "-" + tier + "-" + shotNames[shotAt].ToLowerInvariant() + ".png"));
                int column = at % Columns, row = at / Columns;
                RenderTexture small = RenderTexture.GetTemporary(ThumbWidth, ThumbHeight, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(target, small);
                RenderTexture.active = small;
                sheets[shotAt].ReadPixels(new Rect(0, 0, ThumbWidth, ThumbHeight), column * ThumbWidth, (rows - 1 - row) * ThumbHeight);
                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(small);
                if (shotAt == 0)
                {
                    PlaceStage standing = director.Stage;
                    ResolvedLook r = PlaceLookApplier.Resolve(place);
                    legend.Append(row + 1).Append('.').Append(column + 1).Append(' ').Append(place).Append(": ").Append(r.Family).Append(r.Interim ? " (standing in for " + r.Planned + ")" : "")
                        .Append(r.IsRoot ? ", the root" : "").Append(", look ").Append(r.RootLook).Append(", ").Append(r.Data.Source).Append(r.Data.Open ? " " + r.Data.WeatherName : "").Append(r.Preset != null ? " (preset " + r.Preset.Key + ")" : "")
                        .Append(", sun ").Append(r.Data.SunElevation.ToString("0.#")).Append(" deg, visibility ").Append(r.Data.Visibility.ToString("0")).Append(" m")
                        .Append(standing != null ? (standing.Land != null ? ", its land (the lie, then the source's relief to its reach)" : ", a level floor and the " + standing.Family + " family's hills")
                            + (standing.Terrain != null ? ", near and far Terrains, " + standing.Terrain.terrainData.terrainLayers.Length + " layers in " + PlaceGround.LandOf(place, standing.Family).Name + "'s colours" : "")
                            + (standing.Plants != null ? ", its planting in the wood's models: " + standing.Plants.Trees + " trees, " + standing.Plants.Plants + " plants, " + standing.Plants.Rocks
                                + " rocks, " + standing.Plants.Tufts + " tufts of its grass (" + (standing.Plants.Triangles / 1e6).ToString("0.0") + "M triangles)" : "")
                            + (standing.Dressing != null ? ", dressed: " + standing.Dressing.Summary : "")
                            + (standing.OpenAir ? ", the open air" : "") : ", the viewer's own")
                        .Append("; the light on the level ").Append(director.LevelLight.ToString("0.000")).Append(" (the sky's from above ").Append(Luma(director.AmbientSeen.up).ToString("0.000"))
                        .Append("), exposed ").Append(PlaceLookApplier.KeyFor(r.RootLook, place, director.LevelLight).ToString("+0.00;-0.00;0")).Append(" EV against the root's ")
                        .Append(PlaceLookApplier.Family(r.Family).RootLight.ToString("0.000"))
                        // (the ambient's colour, up, down and sunward, linear rgb: a cast on the walls is read here)
                        .Append("; ambient up ").Append(Rgb(director.AmbientSeen.up)).Append(" down ").Append(Rgb(director.AmbientSeen.down)).Append(" sunward ").Append(Rgb(director.AmbientSeen.sunward))
                        .Append('\n');
                }
                // (the frame's cost, from the frame just drawn: the draw calls and triangles the place adds, for the phone budget)
                legend.Append("   ").Append(shotNames[shotAt]).Append(": ").Append(FrameStats()).Append('\n');
                stage = 0;
                return true;
            }, exit: false);
        }

        // the editor's render stats of the last frame drawn (batches, triangles), where UnityStats gives them
        private static string FrameStats()
        {
            try { return "draw calls " + UnityEditor.UnityStats.drawCalls + ", triangles " + UnityEditor.UnityStats.triangles + ", set-pass " + UnityEditor.UnityStats.setPassCalls; }
            catch (Exception) { return "stats n/a"; }
        }

        // ---- the shared parts (ShowcaseCapture's own, which its assembly keeps to itself)

        private static ShowcaseDirector Open()
        {
            string size = Argument("-size");
            if (size != null) { string[] wh = size.Split('x'); Width = int.Parse(wh[0]); Height = int.Parse(wh[1]); }
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ShowcaseBuilder.ScenePath);
            var director = UnityEngine.Object.FindAnyObjectByType<ShowcaseDirector>() ?? throw new InvalidOperationException("no ShowcaseDirector in " + ShowcaseBuilder.ScenePath);
            director.Profile = ShowcaseProfile.Off(Argument("-off")).With(Argument("-set"));
            director.Begin();
            return director;
        }

        private static RecordedJsFrames Replay(string name)
        {
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Hacs/Viewer/Replays/" + name + ".bytes") ?? throw new ArgumentException("no replay " + name);
            return RecordedJsFrames.FromBytes(file.bytes);
        }

        private const int Seed = 1234;

        /// <summary>A still made the same each time: Unity's random numbers seeded (the particles' and the post's grain), the probe taken whole and its light not eased
        /// in (ShowcaseDirector.ProbeSync, as the clip's), the march's noise held.</summary>
        private static void Hold(ShowcaseDirector director)
        {
            UnityEngine.Random.InitState(Seed);
            director.ProbeSync = true;
            ShowcaseVolumetric.Held = 0;
            NoGrain(true);
        }

        private static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        private static GameObject _noGrain;

        /// <summary>
        /// URP seeds the film grain's offset with Time.frameCount (PostProcessUtils.GetRandomOffset2D), which no still can hold: the stills are drawn without the grain,
        /// before and after alike (a global volume above the director's, its grain's intensity 0). The grain's own numbers are proved apart, value for value
        /// (PlaceLookApplierTests.TheOneStackIsEachLooksProfile).
        /// </summary>
        private static void NoGrain(bool on)
        {
            if (on && _noGrain == null)
            {
                _noGrain = new GameObject("L0 stills: no grain") { hideFlags = HideFlags.DontSave };
                var volume = _noGrain.AddComponent<UnityEngine.Rendering.Volume>();
                volume.isGlobal = true;
                volume.priority = 1e6f;
                volume.sharedProfile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
                volume.sharedProfile.Add<UnityEngine.Rendering.Universal.FilmGrain>(true).intensity.Override(0f);
            }
            else if (!on && _noGrain != null)
            {
                UnityEngine.Rendering.VolumeProfile profile = _noGrain.GetComponent<UnityEngine.Rendering.Volume>().sharedProfile;
                foreach (UnityEngine.Rendering.VolumeComponent c in profile.components) UnityEngine.Object.DestroyImmediate(c);
                UnityEngine.Object.DestroyImmediate(profile);
                UnityEngine.Object.DestroyImmediate(_noGrain);
                _noGrain = null;
            }
        }

        private static Color32[] Read(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!t.LoadImage(File.ReadAllBytes(path))) throw new InvalidOperationException("not a picture: " + path);
            if (t.width != Width || t.height != Height) throw new InvalidOperationException(path + " is " + t.width + "x" + t.height + ", not " + Width + "x" + Height);
            Color32[] pixels = t.GetPixels32();
            UnityEngine.Object.DestroyImmediate(t);
            return pixels;
        }

        private static Color32[] Shoot(BattleViewer viewer, RenderTexture target, string path)
        {
            viewer.SnapCamera();
            viewer.DrawFrame();
            viewer.ViewCamera.Render();
            var shot = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            RenderTexture.active = target;
            shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = null;
            Color32[] pixels = shot.GetPixels32();
            bool varied = false;
            for (int i = 1; i < pixels.Length && !varied; i++) varied = !pixels[i].Equals(pixels[0]);
            if (!varied) throw new InvalidOperationException("the still is one colour: nothing was drawn (" + path + ")");
            if (path != null) File.WriteAllBytes(path, shot.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(shot);
            if (path != null) Debug.Log("[places] " + path + " pipeline " + UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline);
            return pixels;
        }

        private static void RunPerTick(Func<bool> step, bool exit = true)
        {
            void Tick()
            {
                try
                {
                    if (step()) return;
                    EditorApplication.update -= Tick;
                    if (exit) global::Hacs.Prefs.EditorArgs.Exit(0);
                }
                catch (Exception e)
                {
                    EditorApplication.update -= Tick;
                    Debug.LogError("[places] " + e);
                    global::Hacs.Prefs.EditorArgs.Exit(1);
                }
            }
            EditorApplication.update += Tick;
        }

        private static string Argument(string name)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        /// <summary>A recorded fight shown in another place: the fighters and their frames the record's, the floor the place's (PLACE_ARENAS) and its key.</summary>
        private sealed class PlaceOver : IFrameSource
        {
            private readonly IFrameSource _in;
            private readonly ArenaInfo _arena;

            public PlaceOver(IFrameSource fought, string place)
            {
                _in = fought;
                PlaceArenaEntry a = PlaceLevels.Arena(place) ?? throw new ArgumentException("no floor for " + place);
                ArenaInfo own = fought.Arena;
                _arena = new ArenaInfo { HalfX = (float)a.HalfX, HalfZ = (float)a.HalfZ, Ring = a.Ring, GroundY = own != null ? own.GroundY : 0f, Ground = own != null ? own.Ground : default, Sky = own != null ? own.Sky : default, Features = Array.Empty<ArenaFeature>(), Place = place };
                Key = "place-" + place;
            }

            public string Title => _in.Title + " (" + _arena.Place + ")";
            public string Key { get; }
            public int FrameCount => _in.FrameCount;
            public bool Live => false;
            public int FighterCount => _in.FighterCount;
            public float FrameSeconds => _in.FrameSeconds;
            public ArenaInfo Arena => _arena;
            public FighterInfo Fighter(int index) => _in.Fighter(index);
            public IReadOnlyList<WeaponInfo> Weapons => _in.Weapons;
            public IReadOnlyList<FightEvent> Events => _in.Events;
            public bool HasArms => _in.HasArms;
            public bool HasExprFor(int fighter) => _in.HasExprFor(fighter);
            public bool ReadExpr(int frame, int fighter, FaceExprFrame into) => _in.ReadExpr(frame, fighter, into);
            public IReadOnlyList<ShieldInfo> Shields => _in.Shields;
            public double DrawAt => _in.DrawAt;
            public FrameBuffer CreateBuffer() => _in.CreateBuffer();
            public void ReadFrame(int frame, FrameBuffer into) => _in.ReadFrame(frame, into);
        }
    }
}
