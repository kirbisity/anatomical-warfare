using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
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
        private static readonly string[] Own = { "shadow1024", "noshadows", "nopost", "noland", "nograss", "nobodies", "noarmour", "noheads", "nohorses", "nokit", "nofx", "nomen", "noarena" };
        private static readonly List<Renderer> _off = new List<Renderer>();
        private static bool? _plantsWere;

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
            var rest = new List<string>();
            foreach (string w in words) if (Array.IndexOf(Own, w) < 0) rest.Add(w);
            if (Has("nograss")) { rest.Add("forest"); rest.Add("leaves"); }
            switches = string.Join(",", rest);
        }

        public static void Run()
        {
            string file = ShowcaseCapture.Argument("-replay") ?? throw new ArgumentException("-replay <file> is required");
            int frames = int.Parse(ShowcaseCapture.Argument("-benchFrames") ?? "160");
            int look = int.Parse(ShowcaseCapture.Argument("-look") ?? "4");
            var variants = new Queue<string>((ShowcaseCapture.Argument("-variants") ?? "none").Split(';'));
            ShowcaseDirector director = ShowcaseCapture.OpenScene();
            BattleViewer viewer = director.Viewer;
            int width = ShowcaseCapture.Width, height = ShowcaseCapture.Height;
            // (round 3: "-benchSize 2532x1170", the frame of an iPhone held sideways, for the Phone bench)
            string size = ShowcaseCapture.Argument("-benchSize");
            if (size != null) { string[] wh = size.Split('x'); width = int.Parse(wh[0]); height = int.Parse(wh[1]); }
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = width / (float)height;
            var source = RecordedJsFrames.FromFile(file);
            viewer.Open(source);
            if (look < 0) look = ShowcaseLooks.For(source); // (-look -1: the fight's own look, as the game shows it)
            director.SetLook(look);
            viewer.Playback.Playing = false;
            var read = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            string variant = null;
            double drawMs = 0, renderMs = 0;
            int i = 0, counted = 0, shadowWas = -1;
            bool first = true;
            ShowcaseCapture.RunPerTick(() =>
            {
                if (variant == null)
                {
                    if (variants.Count == 0)
                    {
                        Parts(director, viewer, "none", out _);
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
                    if (variant.Contains("shadow1024") && urp != null) { shadowWas = urp.mainLightShadowmapResolution; urp.mainLightShadowmapResolution = 1024; }
                    drawMs = renderMs = 0; i = counted = 0;
                    FrameCost.On = first;
                    FrameCost.Reset();
                }
                if (i >= frames)
                {
                    Debug.Log(string.Format("[fxbench] {0} look {1} {2} variant '{3}': draw {4:0.00} ms + render {5:0.00} ms = {6:0.0} ms = {7:0} fps at {8}x{9}, scale {10:0.00}",
                        ShowcaseQuality.Choice.Quality, look, Path.GetFileName(file), variant, drawMs / counted, renderMs / counted, (drawMs + renderMs) / counted, 1000.0 / ((drawMs + renderMs) / counted), width, height,
                        director.Quality != null ? director.Quality.Scale : -1f));
                    if (first) Debug.Log("[fxbench] laps after them " + FrameCost.Summary());
                    first = false;
                    FrameCost.On = false;
                    variant = null;
                    return true;
                }
                // (round 3: the laps of the first ten frames (the replay's opening: plans built, systems made) apart from the steady ones counted after)
                if (i == 10 && first) { Debug.Log("[fxbench] laps of the first 10 frames " + FrameCost.Summary()); FrameCost.Reset(); }
                viewer.Playback.SeekFrame((i * 2) % source.FrameCount);
                var one = Stopwatch.StartNew();
                FrameCost.Begin();
                viewer.DrawFrame();
                double draw = one.Elapsed.TotalMilliseconds;
                viewer.ViewCamera.Render();
                RenderTexture.active = target;
                read.ReadPixels(new Rect(width / 2, height / 2, 1, 1), 0, 0);
                RenderTexture.active = null;
                double total = one.Elapsed.TotalMilliseconds;
                if (i >= 10) { drawMs += draw; renderMs += total - draw; counted++; }
                i++;
                return true;
            });
        }
    }
}
