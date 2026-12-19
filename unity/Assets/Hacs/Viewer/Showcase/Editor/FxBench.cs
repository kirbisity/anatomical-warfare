using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Hacs.Viewer.Showcase.Fx;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// Lane 5's bench of the quality step (round 2: Low at 60 fps): ShowcaseCapture.Bench's method (draw, render, a pixel read back so the GPU is waited on), run
    /// over a list of variants in one editor: each a set of the profile's switches off (<c>-variants "none;dof;leaves,probes"</c>) and optionally a smaller sun
    /// shadow map (<c>shadow1024</c>). Prints a line a variant and the script's laps (FrameCost) of the first.
    /// <c>-executeMethod Hacs.Viewer.Showcase.Editor.FxBench.Run -replay FILE -look 4 -lookQuality low -benchFrames 160 -variants "none;dof;shadow1024"</c>
    /// </summary>
    public static class FxBench
    {
        private static readonly string[] Own = { "shadow1024", "noshadows", "nopost", "noland", "nograss", "nobodies", "noarmour", "noheads", "nohorses", "nokit", "nofx", "nomen", "noarena", "cheappost", "scale1", "ldr", "nostp", "phonelow", "notiny" };
        private static UpscalingFilterSelection? _filterWas;
        // (round 5: what a long frame spent making shaders and pipeline states, by the profiler's markers)
        private static readonly string[] Markers = { "Shader.CreateGPUProgram", "Shader.Parse", "CreateGPUProgram", "Gfx.CreatePipelineState", "WarmupShaderFromCollection" };
        private static Unity.Profiling.ProfilerRecorder[] _markers;
        private static int _gcAtStart, _builtAtStart;
        private static long _blendedAtStart, _skippedAtStart;
        // (the parts' names with their prefix, made once: the hook allocates nothing in the frames it counts)
        private static readonly Dictionary<string, string> PartNames = new Dictionary<string, string>();
        private static void ViewerPart(string name)
        {
            name ??= "camera placed";
            if (!PartNames.TryGetValue(name, out string full)) PartNames[name] = full = "viewer: " + name;
            FxCost.Bytes(full);
        }
        private static bool? _hdrWas;
        private static readonly List<VolumeComponent> _postOff = new List<VolumeComponent>();
        private static float _scaleWas = -1f;

        /// <summary>
        /// Round 4, the iPhone's post question: "cheappost" leaves only the colour grading on (tonemapping, colour adjustments and the other grading
        /// components of every volume; bloom, vignette, grain, depth of field, motion blur, the lens's effects off), "scale1" renders at full scale
        /// (no intermediate target scaled up). Undone at the next variant.
        /// </summary>
        private static void Post(string variant, UniversalRenderPipelineAsset urp)
        {
            foreach (VolumeComponent c in _postOff) if (c != null) c.active = true;
            _postOff.Clear();
            if (urp != null && _scaleWas >= 0f) { urp.renderScale = _scaleWas; _scaleWas = -1f; }
            // ("nostp": the upscale a plain linear filter in the final blit, no STP pass; "phonelow": the iPhone lane's Phone Low, grading only and no STP)
            if (urp != null && _filterWas.HasValue) { urp.upscalingFilter = _filterWas.Value; _filterWas = null; }
            if ((variant.Contains("nostp") || variant.Contains("phonelow")) && urp != null) { _filterWas = urp.upscalingFilter; urp.upscalingFilter = UpscalingFilterSelection.Linear; }
            if (variant.Contains("cheappost") || variant.Contains("phonelow"))
                foreach (Volume v in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
                {
                    VolumeProfile profile = v.HasInstantiatedProfile() ? v.profile : v.sharedProfile;
                    if (profile == null) continue;
                    foreach (VolumeComponent c in profile.components)
                        if (c.active && !(c is Tonemapping || c is ColorAdjustments || c is ColorLookup || c is WhiteBalance || c is ChannelMixer || c is LiftGammaGain
                              || c is ShadowsMidtonesHighlights || c is SplitToning || c is ColorCurves)) { c.active = false; _postOff.Add(c); }
                }
            if (variant.Contains("scale1") && urp != null) { _scaleWas = urp.renderScale; urp.renderScale = 1f; }
            // ("ldr": the frame kept in 8 bits, no HDR target for the post to read)
            if (urp != null && _hdrWas.HasValue) { urp.supportsHDR = _hdrWas.Value; _hdrWas = null; }
            if (variant.Contains("ldr") && urp != null) { _hdrWas = urp.supportsHDR; urp.supportsHDR = false; }
        }
        private static readonly List<Renderer> _off = new List<Renderer>();
        private static bool? _plantsWere;
        private static int _longAt = -1, _longGc;
        private static double _longMs;
        private static long _longBytes;
        private static string _longMarks = "";

        private static string Marks()
        {
            var s = new System.Text.StringBuilder();
            for (int m = 0; m < Markers.Length; m++)
                if (_markers[m].Valid && _markers[m].Count > 0 && _markers[m].LastValue > 0) s.Append("; ").Append(Markers[m]).Append(' ').Append((_markers[m].LastValue / 1e6).ToString("0.0")).Append(" ms");
            return s.ToString();
        }

        /// <summary>The scene's renderers under an object whose name starts with one of <paramref name="names"/>, turned off (and kept to turn back on).</summary>
        private static void HideUnder(params string[] names)
        {
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled) continue;
                for (Transform t = r.transform; t != null; t = t.parent)
                {
                    bool hit = false;
                    foreach (string n in names) if (t.name.StartsWith(n, StringComparison.Ordinal)) { hit = true; break; }
                    if (hit) { r.enabled = false; _off.Add(r); break; }
                }
            }
        }

        /// <summary>
        /// Round 3 (the per-system breakdown): the bench's own switches, the rest of the variant being the profile's. noshadows (the camera renders no shadow maps),
        /// nopost (no post-processing), noland (the land's objects off), nograss (the place's plants and the showcase's forest and leaves), nobodies, noarmour,
        /// noheads, nohorses, nokit, nomen (all five: DrawParts), nofx (every effect: ShowcaseDirector.FxOn).
        /// </summary>
        private static void Parts(ShowcaseDirector director, BattleViewer viewer, string variant, out string switches)
        {
            var words = new List<string>();
            foreach (string w in variant.Split(',')) { string t = w.Trim().ToLowerInvariant(); if (t.Length > 0) words.Add(t); }
            bool Has(string w) => words.Contains(w);
            var data = viewer.ViewCamera.GetUniversalAdditionalCameraData();
            data.renderShadows = !Has("noshadows");
            data.renderPostProcessing = !Has("nopost");
            foreach (Renderer r in _off) if (r != null) r.enabled = true;
            _off.Clear();
            if (Has("noland")) HideUnder("Land", "Mud ");
            if (Has("noarena")) HideUnder("Arena", "Showcase colosseum", "Place dressing", "Placed", "Sekigahara camps");
            bool men = !Has("nomen");
            DrawParts.Bodies = men && !Has("nobodies"); DrawParts.Armour = men && !Has("noarmour"); DrawParts.Heads = men && !Has("noheads");
            DrawParts.Horses = men && !Has("nohorses"); DrawParts.Kit = men && !Has("nokit");
            director.FxOn(!Has("nofx"));
            // (round 12: "notiny", every crowd man on his own skin, none on the shared far body)
            if (viewer.Bodies != null) viewer.Bodies.TinyOn = !Has("notiny");
            var rest = new List<string>();
            foreach (string w in words) if (Array.IndexOf(Own, w) < 0) rest.Add(w);
            if (Has("nograss")) { rest.Add("forest"); rest.Add("leaves"); }
            switches = string.Join(",", rest);
        }

        /// <summary>
        /// (round 11) A replay by its name as well as its path: the pilots (Viewer/Replays), the showcase's own (Fx/Replays) and the bench's, which no scene
        /// carries (Fx/Replays/Bench~: custom500, the proof's 500-man battle, Recorders/Custom500Record).
        /// </summary>
        public static string ReplayPath(string file)
        {
            if (File.Exists(file)) return file;
            foreach (string dir in new[] { "Assets/Hacs/Viewer/Replays", "Assets/Hacs/Viewer/Showcase/Fx/Replays", "Assets/Hacs/Viewer/Showcase/Fx/Replays/Bench~" })
            {
                string path = Path.Combine(dir, file.EndsWith(".bytes", StringComparison.Ordinal) ? file : file + ".bytes");
                if (File.Exists(path)) return path;
            }
            throw new FileNotFoundException("no replay '" + file + "' (a path, or a name in Viewer/Replays, Fx/Replays or Fx/Replays/Bench~)");
        }

        private static void Census(string when, ShowcaseDirector director, BattleViewer viewer, IFrameSource source)
        {
            long live = GC.GetTotalMemory(true);
            var watch = Stopwatch.StartNew();
            HeapCensus.Result r = HeapCensus.Take(int.Parse(ShowcaseCapture.Argument("-censusDepth") ?? "2"), ("viewer", viewer), ("director", director), ("replay", source));
            Debug.Log($"[census] {when}: mono used {UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576.0:0} MB, live {live / 1048576.0:0} MB (the editor's own in it); " +
                $"reached from the viewer, the director, the replay and the Hacs statics ({watch.ElapsedMilliseconds} ms to walk): {r.Report(int.Parse(ShowcaseCapture.Argument("-censusTop") ?? "40"))}");
        }

        public static void Run()
        {
            string file = ShowcaseCapture.Argument("-replay") ?? throw new ArgumentException("-replay <file> is required");
            file = ReplayPath(file);
            int frames = int.Parse(ShowcaseCapture.Argument("-benchFrames") ?? "160");
            int look = int.Parse(ShowcaseCapture.Argument("-look") ?? "4");
            var variants = new Queue<string>((ShowcaseCapture.Argument("-variants") ?? "none").Split(';'));
            // (round 5: "-nowarm" opens the showcase without FxWarm's recorded shaders and states: the before)
            FxWarm.On = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-nowarm") < 0;
            // (round 22: -census, the managed heap: each load lap's growth, and HeapCensus's owners after the open and after the first frames)
            bool census = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-census") >= 0;
            // (round 24: -allocProbe N, N steady frames from frame 100 recorded by the profiler with allocation call stacks: AllocProbe's report)
            int allocProbe = int.Parse(ShowcaseCapture.Argument("-allocProbe") ?? "0");
            LoadLap.MemoryOn = census;
            if (census) Debug.Log($"[census] before the scene: mono used {UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576.0:0} MB, live {GC.GetTotalMemory(true) / 1048576.0:0} MB");
            long sceneAt = LoadLap.Now;
            ShowcaseDirector director = ShowcaseCapture.OpenScene();
            double sceneMs = (LoadLap.Now - sceneAt) * 1000.0 / Stopwatch.Frequency;
            Debug.Log($"[fxbench] warm-up {(FxWarm.On ? "on" : "off")}: {FxWarm.Variants} variants, {FxWarm.States} pipeline states");
            _markers = new Unity.Profiling.ProfilerRecorder[Markers.Length];
            for (int m = 0; m < Markers.Length; m++) _markers[m] = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, Markers[m], 1);
            BattleViewer viewer = director.Viewer;
            int width = ShowcaseCapture.Width, height = ShowcaseCapture.Height;
            // (round 3: "-benchSize 2532x1170", the frame of an iPhone held sideways, for the Phone bench)
            string size = ShowcaseCapture.Argument("-benchSize");
            if (size != null) { string[] wh = size.Split('x'); width = int.Parse(wh[0]); height = int.Parse(wh[1]); }
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = width / (float)height;
            // (the viewer's own setup, at its Awake in play; in the editor its first Open makes it: timed apart here)
            long prepareAt = LoadLap.Now;
            typeof(BattleViewer).GetMethod("Prepare", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(viewer, null);
            LoadLap.Add("bench: BattleViewer.Prepare (its Awake in play: materials, weapons, helmets, tack, the renderers made)", prepareAt);
            long bufferAt = LoadLap.Now;
            long readAt = LoadLap.Now;
            var source = RecordedJsFrames.FromFile(file);
            double readMs = (LoadLap.Now - readAt) * 1000.0 / Stopwatch.Frequency;
            long openAt = LoadLap.Now;
            viewer.Open(source);
            // (the load split: what the bench did before the viewer's open, and the open's whole, with the viewer's own laps (LoadLap))
            LoadLap.AddMs("bench: the showcase scene opened (the editor's scene load and the showcase's begin)", sceneMs);
            LoadLap.AddMs("bench: the replay read (hub: RecordedJsFrames)", readMs);
            LoadLap.Add("bench: BattleViewer.Open, all", openAt);
            bufferAt = LoadLap.Now;
            source.CreateBuffer();
            LoadLap.Add("bench: one more frame buffer made (hub: the open makes three)", bufferAt);
            if (look < 0) look = ShowcaseLooks.For(source); // (-look -1: the fight's own look, as the game shows it)
            using (LoadLap.Time("bench: the look set")) director.SetLook(look);
            viewer.Playback.Playing = false;
            if (census) Census("after the open", director, viewer, source);
            var read = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            string variant = null;
            double drawMs = 0, renderMs = 0;
            // (round 6: what was drawn a frame: the profiler's render counters, the frame before each read)
            double batches = 0, drawCalls = 0, setPasses = 0, tris = 0;
            var stats = new Unity.Profiling.ProfilerRecorder[4];
            string[] statNames = { "Batches Count", "Draw Calls Count", "SetPass Calls Count", "Triangles Count" };
            for (int k = 0; k < stats.Length; k++) stats[k] = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, statNames[k]);
            // (round 7: the managed bytes allocated in each frame, exact, all threads and all work (the profiler's counter, the frame before each read))
            var gcFrame = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
            double gcSum = 0, gcWorst = 0; int gcOver = 0, gcRuns = 0;
            int i = 0, counted = 0, shadowWas = -1;
            bool first = true;
            ShowcaseCapture.RunPerTick(() =>
            {
                if (!FxWarm.Ready) return true; // (the states made before the first frame is timed)
                if (variant == null)
                {
                    if (variants.Count == 0)
                    {
                        // (round 14: a next battle's helmet dresser; round 23: its looks read lazily, nothing kept from this one's)
                        long dresserAt = LoadLap.Now;
                        HelmetMeshes helmetMeshes = HelmetMeshes.FromResources();
                        if (helmetMeshes != null) new HelmetDresser(helmetMeshes);
                        Debug.Log($"[fxbench] a next battle's helmet dresser (lazy looks): {(LoadLap.Now - dresserAt) * 1000.0 / Stopwatch.Frequency:0} ms");
                        LoadLap.Reset();
                        BattleViewer.Lapped = null;
                        Parts(director, viewer, "none", out _);
                        Post("none", QualitySettings.renderPipeline as UniversalRenderPipelineAsset);
                        viewer.ViewCamera.targetTexture = null; target.Release(); director.End();
                        return false;
                    }
                    variant = variants.Dequeue().Trim();
                    var urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
                    if (urp != null && shadowWas >= 0) urp.mainLightShadowmapResolution = shadowWas;
                    Parts(director, viewer, variant, out string switches);
                    director.Profile = ShowcaseProfile.Off(switches.Length == 0 ? "none" : switches);
                    director.ApplyProfile();
                    // (the place's own plants, after the profile (whose look may hide them for the stage's own))
                    if (_plantsWere.HasValue) { Hacs.Viewer.Env.Plants.PlantField.Hidden = _plantsWere.Value; _plantsWere = null; }
                    if (variant.Contains("nograss")) { _plantsWere = Hacs.Viewer.Env.Plants.PlantField.Hidden; Hacs.Viewer.Env.Plants.PlantField.Hidden = true; }
                    Post(variant, urp);
                    if (variant.Contains("shadow1024") && urp != null) { shadowWas = urp.mainLightShadowmapResolution; urp.mainLightShadowmapResolution = 1024; }
                    drawMs = renderMs = 0; i = counted = 0;
                    batches = drawCalls = setPasses = tris = 0;
                    gcSum = gcWorst = 0; gcOver = gcRuns = 0;
                    FrameCost.On = first;
                    FrameCost.Reset();
                    FxCost.On = first; FxCost.Reset();
                    // (round 8: BattleViewer's parts after the showcase's, timed and counted)
                    BattleViewer.Lapped = ViewerPart;
                    _gcAtStart = GC.CollectionCount(0);
                    _builtAtStart = viewer.Figures?.HandsFeet?.Built ?? 0;
                    _blendedAtStart = viewer.Heads?.FacesBlended ?? 0; _skippedAtStart = viewer.Heads?.FacesSkipped ?? 0;
                }
                if (i >= frames)
                {
                    Debug.Log(string.Format("[fxbench] {0} look {1} {2} variant '{3}': draw {4:0.00} ms + render {5:0.00} ms = {6:0.0} ms = {7:0} fps at {8}x{9}, scale {10:0.00}",
                        ShowcaseQuality.Choice.Quality, look, Path.GetFileName(file), variant, drawMs / counted, renderMs / counted, (drawMs + renderMs) / counted, 1000.0 / ((drawMs + renderMs) / counted), width, height,
                        director.Quality != null ? director.Quality.Scale : -1f));
                    int decals = 0, decalsShown = 0;
                    foreach (var dp in Resources.FindObjectsOfTypeAll<DecalProjector>())
                        if (dp.isActiveAndEnabled) { decals++; if (dp.transform.position.y > -1000f) decalsShown++; }
                    Debug.Log(string.Format("[fxbench] drawn a frame '{0}': {1:0} batches, {2:0} draw calls, {3:0} set-pass calls, {4:0.0}k triangles; decal projectors on {5}, shown (not parked) {6}, blood rebound {7} times",
                        variant, batches / counted, drawCalls / counted, setPasses / counted, tris / counted / 1000.0, decals, decalsShown, director.BloodFx != null ? director.BloodFx.Rebinds : -1));
                    Debug.Log(string.Format("[fxbench] GC allocated a frame '{0}' (profiler, all work): mean {1:0} B, worst {2:0} B, {3} of {4} frames over 1 KB, {5} collections",
                        variant, gcSum / Math.Max(1, counted), gcWorst, gcOver, counted, GC.CollectionCount(0) - _gcAtStart));
                    if (first) Debug.Log("[fxbench] the viewer's parts after the fx (ms a frame mean/worst, KB mean/worst) " + FxCost.Parts("viewer: "));
                    var hands = viewer.Figures?.HandsFeet;
                    if (first) Debug.Log("[fxbench] the editor's code is compiled for " + UnityEditor.Compilation.CompilationPipeline.codeOptimization + " (Debug runs C# well slower than a player)");
                    if (viewer.Heads != null) Debug.Log($"[fxbench] faces '{variant}': {viewer.Heads.FacesBlended - _blendedAtStart} blends, {viewer.Heads.FacesSkipped - _skippedAtStart} skipped by the head's size");
                    if (viewer.Bodies != null) Debug.Log($"[fxbench] bodies '{variant}' (the last frame): {viewer.Bodies.PosedMen} posed, {viewer.Bodies.TinyMen} on a shared far body, {viewer.Bodies.Instances} drawn in {viewer.Bodies.Calls} calls");
                    if (hands != null) Debug.Log($"[fxbench] hand and foot meshes '{variant}': {hands.Built - _builtAtStart} built in the run, {hands.Cached} kept, {hands.Late} late");
                    if (first) Debug.Log("[fxbench] laps after them " + FrameCost.Summary());
                    if (first) Debug.Log("[fxbench] bytes allocated a frame (mean/worst) after them (" + FxCost.Collected + " frames with a collection left out) " + FxCost.Summary());
                    first = false;
                    FrameCost.On = false; FxCost.On = false;
                    variant = null;
                    return true;
                }
                // (round 3: the laps of the first ten frames (the replay's opening: plans built, systems made) apart from the steady ones counted after)
                if ((i == 30 || i == frames - 5) && first && census) Census("after " + i + " frames", director, viewer, source);
                if (allocProbe > 0 && first && i == 100) AllocProbe.Start();
                if (allocProbe > 0 && first && i == 100 + allocProbe && AllocProbe.Recording) { AllocProbe.Stop(); Debug.Log(AllocProbe.Report(int.Parse(ShowcaseCapture.Argument("-allocTop") ?? "40"), int.Parse(ShowcaseCapture.Argument("-allocDepth") ?? "6"))); }
                if (i == 10 && first) { Debug.Log("[fxbench] laps of the first 10 frames " + FrameCost.Summary()); FrameCost.Reset(); Debug.Log("[fxbench] bytes of the first 10 frames " + FxCost.Summary()); FxCost.Reset(); }
                viewer.Playback.SeekFrame((i * 2) % source.FrameCount);
                var one = Stopwatch.StartNew();
                FrameCost.Begin();
                FxCost.Begin();
                // (round 4: a long frame's laps, the bytes it allocated and whether a collection ran in it)
                if (_longAt >= 0) { Debug.Log($"[fxbench] long frame {_longAt}: draw {_longMs:0.0} ms, {_longBytes} B allocated, {_longGc} collections; laps {FrameCost.Line()}{_longMarks}"); _longAt = -1; }
                int gcBefore = GC.CollectionCount(0);
                long bytesBefore = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                viewer.DrawFrame();
                // (round 7: the viewer's own work after the showcase's (its arena, bodies, heads, figures), apart from the fx laps)
                FxCost.Lap("viewer after fx");
                double draw = one.Elapsed.TotalMilliseconds;
                if (first && i >= 10 && draw > 6.0 + drawMs / Math.Max(1, counted) * 1.5) { _longAt = i; _longMs = draw; _longBytes = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - bytesBefore; _longGc = GC.CollectionCount(0) - gcBefore; _longMarks = Marks(); }
                long renderAt = LoadLap.Now;
                viewer.ViewCamera.Render();
                if (LoadLap.FramesLeft > 0 || i < 3 && first) LoadLap.Add("first frames: bench render (URP; meshes and shaders first used)", renderAt);
                RenderTexture.active = target;
                read.ReadPixels(new Rect(width / 2, height / 2, 1, 1), 0, 0);
                // (round 12: -benchStill DIR, each variant's last frame saved, to see what a switch changes)
                if (i == frames - 1 && ShowcaseCapture.Argument("-benchStill") is string still)
                {
                    var shot = new Texture2D(width, height, TextureFormat.RGB24, false);
                    shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    Directory.CreateDirectory(still);
                    File.WriteAllBytes(Path.Combine(still, Path.GetFileNameWithoutExtension(file) + "-" + variant.Replace(',', '+') + ".png"), shot.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(shot);
                }
                RenderTexture.active = null;
                FxCost.Lap("render");
                double total = one.Elapsed.TotalMilliseconds;
                if (i >= 10)
                {
                    drawMs += draw; renderMs += total - draw; counted++;
                    long gc = gcFrame.LastValue; gcSum += gc; gcWorst = Math.Max(gcWorst, gc); if (gc > FxCost.OverBytes) gcOver++;
                    batches += stats[0].LastValue; drawCalls += stats[1].LastValue; setPasses += stats[2].LastValue; tris += stats[3].LastValue;
                }
                i++;
                return true;
            });
        }
    }
}
