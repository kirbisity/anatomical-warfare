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
        public static void Run()
        {
            string file = ShowcaseCapture.Argument("-replay") ?? throw new ArgumentException("-replay <file> is required");
            int frames = int.Parse(ShowcaseCapture.Argument("-benchFrames") ?? "160");
            int look = int.Parse(ShowcaseCapture.Argument("-look") ?? "4");
            var variants = new Queue<string>((ShowcaseCapture.Argument("-variants") ?? "none").Split(';'));
            ShowcaseDirector director = ShowcaseCapture.OpenScene();
            BattleViewer viewer = director.Viewer;
            int width = ShowcaseCapture.Width, height = ShowcaseCapture.Height;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = width / (float)height;
            var source = RecordedJsFrames.FromFile(file);
            viewer.Open(source);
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
                        viewer.ViewCamera.targetTexture = null; target.Release(); director.End();
                        return false;
                    }
                    variant = variants.Dequeue().Trim();
                    var urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
                    if (urp != null && shadowWas >= 0) urp.mainLightShadowmapResolution = shadowWas;
                    string switches = variant.Replace("shadow1024", "").Replace(",,", ",").Trim(',');
                    director.Profile = ShowcaseProfile.Off(switches.Length == 0 ? "none" : switches);
                    director.ApplyProfile();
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
                    if (first) Debug.Log("[fxbench] laps " + FrameCost.Summary());
                    first = false;
                    FrameCost.On = false;
                    variant = null;
                    return true;
                }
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
