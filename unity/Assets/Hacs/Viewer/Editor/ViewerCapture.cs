using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer.Editor
{
    /// <summary>
    /// Renders fights of the Battle scene to PNGs, and times the drawing, in the editor with no Game view:
    ///   Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.ViewerCapture.Capture -captureOut DIR
    ///   Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.ViewerCapture.Bench -replay FILE [-benchFrames N]
    /// The pattern of Hacs.Menu.Editor.MenuCapture: the scene's own objects, a camera drawing into a RenderTexture, ReadPixels, EncodeToPNG; and it needs a graphics device
    /// (do not pass -nographics). Both run a step a editor tick and exit the editor themselves (no -quit). A capture that comes out one colour (nothing drawn) fails.
    /// </summary>
    public static class ViewerCapture
    {
        private const int Width = 1600, Height = 900;

        /// <summary>The fights and the frames to capture: the JS camera's start, and the fight a few seconds in.</summary>
        private static readonly (string Fight, int[] Frames)[] Shots =
        {
            ("duel", new[] { 0, 150, 420 }),
            ("staff", new[] { 40 }),
            ("2v2", new[] { 300 }),
            ("mounted", new[] { 0, 300 }),
            ("sarhu60", new[] { 0, 420, 900 }),
        };

        public static void Capture()
        {
            string outDir = Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            Directory.CreateDirectory(outDir);
            BattleViewer viewer = OpenScene();
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            string[] catalogue = FightKeys(viewer);
            // one shot per editor tick: Graphics.DrawMeshInstanced queues until the end of the tick, and a second DrawFrame in the same tick would show both
            var shots = new System.Collections.Generic.Queue<(string Fight, int Frame)>();
            foreach (var (fight, frames) in Shots)
            {
                if (Array.IndexOf(catalogue, fight) < 0) { Debug.LogWarning("[capture] no replay " + fight); continue; }
                foreach (int frame in frames) shots.Enqueue((fight, frame));
            }
            string open = null;
            RunPerTick(() =>
            {
                if (shots.Count == 0) { viewer.ViewCamera.targetTexture = null; target.Release(); return false; }
                var (fight, frame) = shots.Dequeue();
                if (open != fight) { viewer.Open(Array.IndexOf(catalogue, fight)); viewer.Playback.Playing = false; open = fight; }
                // as if played to it: the camera has eased along; here, put on the fight at once (a scrub's)
                viewer.Playback.SeekFrame(frame);
                viewer.SnapCamera();
                Texture2D shot = Render(viewer, target);
                string path = Path.Combine(outDir, fight + "-f" + frame + "-" + Width + "x" + Height + ".png");
                File.WriteAllBytes(path, shot.EncodeToPNG());
                Debug.Log("[capture] " + path + " (" + viewer.Figures.Instances + " instances in " + viewer.Figures.Calls + " calls)");
                UnityEngine.Object.DestroyImmediate(shot);
                return true;
            });
        }

        /// <summary>Run <paramref name="step"/> once each editor tick until it returns false (then exit the editor), or throws (then exit 1).</summary>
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
                    Debug.LogError("[viewer] " + e);
                    EditorApplication.Exit(1);
                }
            }
            EditorApplication.update += Tick;
        }

        /// <summary>
        /// Milliseconds a frame of a replay takes to draw and render at 1600x900 (the camera into a RenderTexture, one pixel read back to wait for the GPU):
        /// the replay played from its start for -benchFrames frames (300), one frame each editor tick, the first ten not counted.
        /// </summary>
        public static void Bench()
        {
            string file = Argument("-replay") ?? throw new ArgumentException("-replay <file> is required");
            int frames = int.Parse(Argument("-benchFrames") ?? "300");
            BattleViewer viewer = OpenScene();
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            var timer = Stopwatch.StartNew();
            var source = RecordedJsFrames.FromFile(file);
            double loadMs = timer.Elapsed.TotalMilliseconds;
            viewer.Open(source);
            viewer.Playback.Playing = false;
            var read = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            double drawMs = 0, renderMs = 0;
            int i = 0, counted = 0;
            RunPerTick(() =>
            {
                if (i >= frames)
                {
                    Debug.Log(string.Format("[bench] {0}: {1} fighters, {2} frames, loaded in {3:0} ms; per frame over {4}: figures {5:0.00} ms (CPU: poses, matrices, submit), camera render {6:0.00} ms more, {7:0.0} ms in all = {8:0} fps at {9}x{10} ({11} instances in {12} calls)",
                        Path.GetFileName(file), source.FighterCount, source.FrameCount, loadMs, counted, drawMs / counted, renderMs / counted, (drawMs + renderMs) / counted, 1000.0 / ((drawMs + renderMs) / counted), Width, Height, viewer.Figures.Instances, viewer.Figures.Calls));
                    viewer.ViewCamera.targetTexture = null;
                    target.Release();
                    return false;
                }
                // the playhead moves a frame a tick
                viewer.Playback.SeekFrame(i % source.FrameCount);
                var one = Stopwatch.StartNew();
                viewer.DrawFrame();
                double draw = one.Elapsed.TotalMilliseconds;
                viewer.ViewCamera.Render();
                RenderTexture.active = target;
                read.ReadPixels(new Rect(Width / 2, Height / 2, 1, 1), 0, 0);
                RenderTexture.active = null;
                double total = one.Elapsed.TotalMilliseconds;
                if (i >= 10) { drawMs += draw; renderMs += total - draw; counted++; }
                i++;
                return true;
            });
        }

        private static BattleViewer OpenScene()
        {
            EditorSceneManager.OpenScene(ViewerSceneBuilder.ScenePath);
            var viewer = UnityEngine.Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no BattleViewer in " + ViewerSceneBuilder.ScenePath);
            return viewer;
        }

        private static string[] FightKeys(BattleViewer viewer)
        {
            var keys = new string[viewer.ReplayCount];
            for (int i = 0; i < keys.Length; i++) keys[i] = viewer.ReplayName(i);
            return keys;
        }

        private static Texture2D Render(BattleViewer viewer, RenderTexture target)
        {
            viewer.DrawFrame();
            viewer.ViewCamera.Render();
            var shot = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            RenderTexture.active = target;
            shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = null;
            Color32[] pixels = shot.GetPixels32();
            bool varied = false;
            for (int i = 1; i < pixels.Length && !varied; i++) varied = !pixels[i].Equals(pixels[0]);
            if (!varied) throw new InvalidOperationException("the capture is one colour: nothing was drawn");
            return shot;
        }

        private static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
