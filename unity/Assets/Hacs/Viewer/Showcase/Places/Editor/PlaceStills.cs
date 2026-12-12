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
            var jobs = new Queue<(string fight, int look, ShotKind shot, string pass)>();
            foreach ((string fight, int look) in new[] { ("duel-sengoku", ShowcaseLooks.Mist), ("duel-colosseum", ShowcaseLooks.Dust), ("duel-field", ShowcaseLooks.GoldenHour) })
                foreach (ShotKind shot in new[] { ShotKind.LowClose, ShotKind.Wide })
                    foreach (string pass in new[] { "before", "before-again", "after" }) jobs.Enqueue((fight, look, shot, pass));
            var report = new StringBuilder("# L0 flagships: before the place families (twice) and through them\n");
            var shots = new Dictionary<string, Color32[]>();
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
                        File.WriteAllText(Path.Combine(outDir, "flagships.txt"), report.ToString());
                        viewer.ViewCamera.targetTexture = null; target.Release(); director.End();
                        PlaceLookApplier.Bypass = false;
                        Debug.Log("[places] flagships " + (failed ? "DIFFER" : "unchanged") + ": " + Path.Combine(outDir, "flagships.txt"));
                        if (failed) throw new InvalidOperationException("a flagship differs through the place families beyond its own noise (flagships.txt)");
                        return false;
                    }
                    job = jobs.Dequeue(); have = true; stage = 0;
                }
                if (stage == 0)
                {
                    PlaceLookApplier.Bypass = job.pass != "after";
                    if (open != job.fight) { viewer.Open(Replay(job.fight)); viewer.Playback.Playing = false; open = job.fight; }
                    director.Retune();
                    director.SetLook(job.look);
                    director.SetShot(job.shot);
                    director.Dust?.Clear();
                    viewer.Playback.SeekFrame(frame);
                    viewer.SnapCamera();
                    stage++;
                    return true;
                }
                if (stage <= Settle) { viewer.SnapCamera(); viewer.DrawFrame(); director.Tick(); stage++; return true; }
                string name = job.fight + "-" + job.shot.ToString().ToLowerInvariant();
                Color32[] pixels = Shoot(viewer, target, Path.Combine(outDir, name + "-" + job.pass + ".png"));
                shots[name + "|" + job.pass] = pixels;
                if (job.pass == "after")
                {
                    Diff(shots[name + "|before"], shots[name + "|before-again"], out int noiseMax, out int noiseCount);
                    Diff(shots[name + "|before"], pixels, out int max, out int count);
                    bool same = max <= noiseMax && count <= noiseCount;
                    failed |= !same;
                    report.Append("- ").Append(name).Append(" (look ").Append(job.look).Append("): before vs before again: max ").Append(noiseMax).Append(", ").Append(noiseCount)
                        .Append(" pixels differ; before vs after: max ").Append(max).Append(", ").Append(count).Append(" pixels differ: ").Append(same ? "unchanged" : "DIFFERS").Append('\n');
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
        /// -placeOut DIR [-placeTier phone] [-placeKeys a,b,...] [-placeFight duel-field] [-placeFrame 150] [-placeLevel key] [-size WxH] [-off ...] [-set ...]:
        /// each place's still (place-KEY-TIER.png), the sheet (contact-TIER.png, the keys in render.js's order, six to a row) and its legend (contact-TIER.txt).
        /// </summary>
        public static void ContactSheet()
        {
            string outDir = Argument("-placeOut") ?? throw new ArgumentException("-placeOut <dir> is required");
            Directory.CreateDirectory(outDir);
            int frame = int.Parse(Argument("-placeFrame") ?? "150");
            string fight = Argument("-placeFight") ?? "duel-field";
            string[] keys = Argument("-placeKeys")?.Split(',') ?? PlaceLevels.Keys;
            PlaceLookApplier.Level = Argument("-placeLevel");
            string tier = PlaceLookApplier.Tier == PlaceTier.Phone ? "phone" : "pc";
            ShowcaseDirector director = Open();
            BattleViewer viewer = director.Viewer;
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            IFrameSource fought = Replay(fight);
            int rows = (keys.Length + Columns - 1) / Columns;
            var sheet = new Texture2D(Columns * ThumbWidth, rows * ThumbHeight, TextureFormat.RGBA32, false);
            sheet.SetPixels32(new Color32[sheet.width * sheet.height]);
            var legend = new StringBuilder("# L0 contact sheet, " + tier + " tier: " + fight + " frame " + frame + " in each place, a wide shot; left to right, top to bottom\n");
            int at = -1, stage = 0;
            PlaceStage standing = null;
            RunPerTick(() =>
            {
                if (stage == 0)
                {
                    standing?.Dispose(); standing = null;
                    if (++at >= keys.Length)
                    {
                        sheet.Apply();
                        File.WriteAllBytes(Path.Combine(outDir, "contact-" + tier + ".png"), sheet.EncodeToPNG());
                        File.WriteAllText(Path.Combine(outDir, "contact-" + tier + ".txt"), legend.ToString());
                        viewer.ViewCamera.targetTexture = null; target.Release(); director.End();
                        PlaceLookApplier.Level = null;
                        Debug.Log("[places] contact sheet: " + Path.Combine(outDir, "contact-" + tier + ".png"));
                        return false;
                    }
                    string key = keys[at];
                    viewer.Open(new PlaceOver(fought, key));
                    viewer.Playback.Playing = false;
                    // (a place the parity look does not draw: the open air and the land stood by the stage; the look put on again over them)
                    if (!PlaceSpec.Drawn(key) && key != PlaceSpec.Colosseum)
                    {
                        PlaceArenaEntry arena = PlaceLevels.Arena(key);
                        standing = PlaceStage.Stand(key, arena.HalfX, arena.HalfZ, viewer.ViewCamera, RenderSettings.sun, director.transform);
                    }
                    director.SetLook(ShowcaseLooks.ForPlace(key));
                    director.SetShot(ShotKind.Wide);
                    director.Dust?.Clear();
                    viewer.Playback.SeekFrame(frame);
                    viewer.SnapCamera();
                    stage = 1;
                    return true;
                }
                if (stage <= Settle) { viewer.SnapCamera(); viewer.DrawFrame(); director.Tick(); stage++; return true; }
                string place = keys[at];
                Shoot(viewer, target, Path.Combine(outDir, "place-" + place + "-" + tier + ".png"));
                int column = at % Columns, row = at / Columns;
                RenderTexture small = RenderTexture.GetTemporary(ThumbWidth, ThumbHeight, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(target, small);
                RenderTexture.active = small;
                sheet.ReadPixels(new Rect(0, 0, ThumbWidth, ThumbHeight), column * ThumbWidth, (rows - 1 - row) * ThumbHeight);
                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(small);
                ResolvedLook r = PlaceLookApplier.Resolve(place);
                legend.Append(row + 1).Append('.').Append(column + 1).Append(' ').Append(place).Append(": ").Append(r.Family).Append(r.Interim ? " (standing in for " + r.Planned + ")" : "")
                    .Append(r.IsRoot ? ", the root" : "").Append(", look ").Append(r.RootLook).Append(", ").Append(r.Data.Source).Append(r.Data.Open ? " " + r.Data.WeatherName : "")
                    .Append(", sun ").Append(r.Data.SunElevation.ToString("0.#")).Append(" deg, visibility ").Append(r.Data.Visibility.ToString("0")).Append(" m")
                    .Append(standing != null ? (standing.Land != null ? ", its land" : ", a level floor") + (standing.OpenAir ? ", the open air" : "") : ", the viewer's own").Append('\n');
                stage = 0;
                return true;
            });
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
            File.WriteAllBytes(path, shot.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(shot);
            Debug.Log("[places] " + path + " pipeline " + UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline);
            return pixels;
        }

        private static void RunPerTick(Func<bool> step)
        {
            void Tick()
            {
                try
                {
                    if (step()) return;
                    EditorApplication.update -= Tick;
                    EditorApplication.Exit(0);
                }
                catch (Exception e)
                {
                    EditorApplication.update -= Tick;
                    Debug.LogError("[places] " + e);
                    EditorApplication.Exit(1);
                }
            }
            EditorApplication.update += Tick;
        }

        private static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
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
