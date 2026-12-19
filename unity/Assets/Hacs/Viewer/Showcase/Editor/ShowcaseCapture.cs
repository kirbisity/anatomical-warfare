using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// Renders the showcase scene to PNGs and times it, as Hacs.Viewer.Editor.ViewerCapture does the Battle scene's (the same frames of the same fights; a graphics device
    /// is needed, do not pass -nographics; both exit the editor themselves):
    ///   Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Showcase.Editor.ShowcaseCapture.Capture -captureOut DIR
    ///   Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Showcase.Editor.ShowcaseCapture.Bench -replay FILE [-benchFrames N] [-look N]
    /// </summary>
    public static class ShowcaseCapture
    {
        internal static int Width = 1600, Height = 900;
        // a job's frames of waiting after it is set up: the reflection probe's capture of the new sky, the camera's smoothing
        private const int Settle = 3;

        private struct Job
        {
            public string Fight; public int Frame, Look; public ShotKind Shot; public string Name; public int Preroll; public float Pan;
        }

        public static void Capture()
        {
            string outDir = Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            Directory.CreateDirectory(outDir);
            global::Hacs.Viewer.Showcase.Fx.ImpactFx.Whole = true; // (a still's frame: the impact plan built whole, round 4)
            ShowcaseDirector director = OpenScene();
            BattleViewer viewer = director.Viewer;
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;

            var jobs = new Queue<Job>();
            void Add(string fight, int frame, int look, ShotKind shot)
            {
                string name = fight + "-f" + frame + "-look" + look + "-" + shot.ToString().ToLowerInvariant();
                jobs.Enqueue(new Job { Fight = fight, Frame = frame, Look = look, Shot = shot, Name = name });
            }
            // the parity captures' own frames, in the first look, from the viewer's own camera
            foreach (var (fight, frames) in new (string, int[])[] { ("duel", new[] { 0, 150, 420 }), ("staff", new[] { 40 }), ("2v2", new[] { 300 }), ("mounted", new[] { 0, 300 }), ("sarhu60", new[] { 0, 420, 900 }) })
                foreach (int frame in frames) Add(fight, frame, 0, ShotKind.Orbit);
            // the other two looks on the two frames of the parity check
            for (int look = 1; look < ShowcaseLooks.Count; look++) { Add("duel", 150, look, ShotKind.Orbit); Add("sarhu60", 420, look, ShotKind.Orbit); }
            // the cinematic shots
            Add("duel", 150, 0, ShotKind.LowClose); Add("duel", 150, 0, ShotKind.OverShoulder); Add("duel", 420, 0, ShotKind.LowClose);
            Add("duel", 150, 2, ShotKind.LowClose); Add("duel", 150, 1, ShotKind.OverShoulder);
            Add("staff", 40, 0, ShotKind.LowClose);
            Add("2v2", 300, 0, ShotKind.Tracking); Add("2v2", 300, 0, ShotKind.LowClose);
            Add("mounted", 300, 0, ShotKind.Tracking); Add("mounted", 300, 0, ShotKind.LowClose); Add("mounted", 300, 2, ShotKind.Tracking);
            Add("sarhu60", 420, 0, ShotKind.Wide); Add("sarhu60", 900, 0, ShotKind.Wide); Add("sarhu60", 420, 2, ShotKind.Wide); Add("sarhu60", 420, 0, ShotKind.Tracking);

            if (Argument("-hero") != null)
            {
                // the hero shots (slice S1 round 2): the armoured duel close, the duel wide at night, the mounted fight at golden hour with dust and the camera's pan blurred, sarhu at dusk
                jobs.Clear();
                void Hero(string name, string fight, int frame, int look, ShotKind shot, int preroll = 0, float pan = 0)
                    => jobs.Enqueue(new Job { Fight = fight, Frame = frame, Look = look, Shot = shot, Name = name, Preroll = preroll, Pan = pan });
                Hero("hero1-duel-close", "duel", 150, 0, ShotKind.OverShoulder);
                Hero("hero1b-duel-close", "duel", 150, 0, ShotKind.LowClose);
                Hero("hero2-duel-night-wide", "duel", 150, 3, ShotKind.Wide);
                Hero("hero3-mounted-golden", "mounted", 300, 0, ShotKind.Tracking, 45, 1.6f);
                Hero("hero4-sarhu-dusk", "sarhu60", 420, 2, ShotKind.Wide, 45);
            }
            string list = Argument("-jobs");
            if (list != null)
            {
                // any shots: fight:frame:look:shot[:preroll],... (shot by its name, e.g. Tracking)
                jobs.Clear();
                foreach (string one in list.Split(','))
                {
                    string[] f = one.Split(':');
                    var shot = (ShotKind)Enum.Parse(typeof(ShotKind), f[3], true);
                    int frame = int.Parse(f[1]), look = int.Parse(f[2]);
                    jobs.Enqueue(new Job { Fight = f[0], Frame = frame, Look = look, Shot = shot, Name = f[0] + "-f" + frame + "-look" + look + "-" + shot.ToString().ToLowerInvariant(), Preroll = f.Length > 4 ? int.Parse(f[4]) : 0 });
                }
            }
            string only = Argument("-only");
            if (only != null) { var kept = new Queue<Job>(); foreach (Job j in jobs) if (j.Name.Contains(only)) kept.Enqueue(j); jobs = kept; }
            if (Argument("-noPost") != null) director.SetPost(false);
            string[] catalogue = new string[viewer.ReplayCount];
            for (int i = 0; i < catalogue.Length; i++) catalogue[i] = viewer.ReplayName(i);
            string open = null;
            bool have = false;
            Job job = default;
            int stage = 0, rolled = 0;
            RunPerTick(() =>
            {
                if (!have)
                {
                    if (jobs.Count == 0) { viewer.ViewCamera.targetTexture = null; target.Release(); director.End(); return false; }
                    job = jobs.Dequeue();
                    have = true;
                    stage = 0;
                }
                if (stage == 0)
                {
                    if (open != job.Fight)
                    {
                        if (Array.IndexOf(catalogue, job.Fight) < 0) { Debug.LogWarning("[showcase] no replay " + job.Fight); have = false; return true; }
                        viewer.Open(Array.IndexOf(catalogue, job.Fight)); viewer.Playback.Playing = false; open = job.Fight;
                    }
                    director.SetLook(job.Look);
                    director.SetShot(job.Shot);
                    director.Dust?.Clear();
                    rolled = job.Frame - job.Preroll;
                    viewer.Playback.SeekFrame(rolled);
                    viewer.SnapCamera();
                    stage++;
                    return true;
                }
                if (rolled < job.Frame)
                {
                    // a run of frames before the one shot: the dust the feet and hooves raise in it is still in the air at the end
                    rolled = Math.Min(job.Frame, rolled + 1);
                    viewer.Playback.SeekFrame(rolled);
                    viewer.DrawFrame();
                    return true;
                }
                if (stage <= Settle)
                {
                    viewer.SnapCamera(); viewer.DrawFrame(); director.Tick(); stage++;
                    if (stage > Settle && job.Pan != 0)
                    {
                        // one frame with the camera panned back (the way a tracking camera moves), so that the final frame's motion blur has a motion to blur
                        Transform t = viewer.ViewCamera.transform;
                        Vector3 at = t.position;
                        t.position = at - t.right * job.Pan;
                        viewer.ViewCamera.Render();
                        t.position = at;
                    }
                    return true;
                }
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
                if (!varied) throw new InvalidOperationException("the capture is one colour: nothing was drawn (" + job.Name + ")");
                string path = Path.Combine(outDir, job.Name + "-" + Width + "x" + Height + ".png");
                File.WriteAllBytes(path, shot.EncodeToPNG());
                var dof = UnityEngine.Rendering.VolumeManager.instance.stack.GetComponent<UnityEngine.Rendering.Universal.DepthOfField>();
                var bloom = UnityEngine.Rendering.VolumeManager.instance.stack.GetComponent<UnityEngine.Rendering.Universal.Bloom>();
                Debug.Log("[showcase] " + path + " (" + viewer.Bodies.Instances + " bodies in " + viewer.Bodies.Calls + " calls) dof " + (dof != null && dof.IsActive()) + " focus " + (dof != null ? dof.focusDistance.value : -1) + " bloom " + (bloom != null && bloom.IsActive()) + " pipeline " + UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline
                    + " draw calls " + UnityEditor.UnityStats.drawCalls + " triangles " + UnityEditor.UnityStats.triangles);
                UnityEngine.Object.DestroyImmediate(shot);
                have = false;
                return true;
            });
        }

        /// <summary>Milliseconds a frame takes to draw and render in the showcase look (the method of ViewerCapture.Bench).</summary>
        public static void Bench()
        {
            string file = Argument("-replay") ?? throw new ArgumentException("-replay <file> is required");
            int frames = int.Parse(Argument("-benchFrames") ?? "300");
            int look = int.Parse(Argument("-look") ?? "0");
            ShowcaseDirector director = OpenScene();
            BattleViewer viewer = director.Viewer;
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            var source = RecordedJsFrames.FromFile(file);
            viewer.Open(source);
            director.SetLook(look);
            if (Argument("-shot") != null) director.SetShot((ShotKind)int.Parse(Argument("-shot")));
            viewer.Playback.Playing = false;
            var read = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            double drawMs = 0, renderMs = 0;
            int i = 0, counted = 0;
            long bodies = 0, calls = 0;
            RunPerTick(() =>
            {
                if (i >= frames)
                {
                    Debug.Log(string.Format("[bench] showcase look {0} {1}: {2} fighters, {3} frames; per frame over {4}: draw {5:0.00} ms, camera render {6:0.00} ms more, {7:0.0} ms in all = {8:0} fps at {9}x{10}; a frame's mean: {11:0} bodies in {12:0} calls",
                        look, Path.GetFileName(file), source.FighterCount, source.FrameCount, counted, drawMs / counted, renderMs / counted, (drawMs + renderMs) / counted, 1000.0 / ((drawMs + renderMs) / counted), Width, Height, bodies / (double)counted, calls / (double)counted));
                    viewer.ViewCamera.targetTexture = null;
                    target.Release();
                    director.End();
                    return false;
                }
                viewer.Playback.SeekFrame(i % source.FrameCount);
                var one = Stopwatch.StartNew();
                viewer.DrawFrame();
                double draw = one.Elapsed.TotalMilliseconds;
                viewer.ViewCamera.Render();
                RenderTexture.active = target;
                read.ReadPixels(new Rect(Width / 2, Height / 2, 1, 1), 0, 0);
                RenderTexture.active = null;
                double total = one.Elapsed.TotalMilliseconds;
                if (i >= 10) { drawMs += draw; renderMs += total - draw; counted++; bodies += viewer.Bodies.Instances; calls += viewer.Bodies.Calls; }
                i++;
                return true;
            });
        }

        internal static ShowcaseDirector OpenScene()
        {
            string size = Argument("-size");
            if (size != null) { string[] wh = size.Split('x'); Width = int.Parse(wh[0]); Height = int.Parse(wh[1]); }
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ShowcaseBuilder.ScenePath);
            var director = UnityEngine.Object.FindAnyObjectByType<ShowcaseDirector>() ?? throw new InvalidOperationException("no ShowcaseDirector in " + ShowcaseBuilder.ScenePath);
            director.Profile = ShowcaseProfile.Off(Argument("-off")).With(Argument("-set"));
            director.Begin();
            foreach (string name in new[] { "Hacs/Showcase/Skinned", "Hacs/Showcase/Horse", "Hacs/Showcase/Instanced", "Hacs/Showcase/Props", "Hacs/Showcase/Ground", "Hacs/Showcase/Overlay", "Hacs/Showcase/Face", "Hacs/Showcase/Helm", "Hacs/Showcase/Armour",
                "Hacs/Showcase/Land", "Hacs/Showcase/Grass", "Hacs/Showcase/Crowns", "Hacs/Showcase/Trunks", "Hacs/Showcase/Rocks" })
            {
                Shader shader = Shader.Find(name) ?? throw new InvalidOperationException("shader " + name + " is missing");
                if (!ShaderUtil.ShaderHasError(shader)) continue;
                var errors = new System.Text.StringBuilder("shader " + name + " does not compile:");
                foreach (ShaderMessage message in ShaderUtil.GetShaderMessages(shader)) errors.Append("\n  ").Append(message.platform).Append(" line ").Append(message.line).Append(": ").Append(message.message).Append(' ').Append(message.messageDetails);
                throw new InvalidOperationException(errors.ToString());
            }
            return director;
        }

        internal static void RunPerTick(Func<bool> step)
        {
            void Tick()
            {
                try
                {
                    if (step()) return;
                    EditorApplication.update -= Tick;
                    global::Hacs.Prefs.EditorArgs.Exit(0);
                }
                catch (Exception e)
                {
                    EditorApplication.update -= Tick;
                    Debug.LogError("[showcase] " + e);
                    global::Hacs.Prefs.EditorArgs.Exit(1);
                }
            }
            EditorApplication.update += Tick;
        }

        internal static string Argument(string name)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
