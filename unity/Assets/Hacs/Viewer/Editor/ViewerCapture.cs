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
            // (slice L1: each shot in both looks, -look official|classic for one; and a close shot of the mounted fight and of Sarhu, the camera's zoom 0.35)
            string only = Argument("-look");
            var shots = new System.Collections.Generic.Queue<(string Fight, int Frame, bool Official, float Zoom, bool Low)>();
            foreach (var (fight, frames) in Shots)
            {
                if (Array.IndexOf(catalogue, fight) < 0) { Debug.LogWarning("[capture] no replay " + fight); continue; }
                if (Argument("-fight") != null && Argument("-fight") != fight) continue;
                foreach (bool official in new[] { true, false })
                {
                    if (only != null && (only == "official") != official) continue;
                    foreach (int frame in frames) shots.Enqueue((fight, frame, official, 1f, false));
                    if (fight == "mounted") { shots.Enqueue((fight, frames[frames.Length - 1], official, 0.35f, false)); shots.Enqueue((fight, frames[frames.Length - 1], official, 1f, true)); }
                    if (fight == "sarhu60") { shots.Enqueue((fight, 420, official, 0.35f, false)); shots.Enqueue((fight, 420, official, 1f, true)); }
                    if (Argument("-low") != null && (fight == "mounted" || fight == "sarhu60")) shots.Enqueue((fight, fight == "mounted" ? 300 : 420, official, -1f, false));
                }
            }
            string open = null;
            bool? looked = null;
            RunPerTick(() =>
            {
                if (shots.Count == 0) { viewer.ViewCamera.targetTexture = null; target.Release(); return false; }
                var (fight, frame, official, zoom, low) = shots.Dequeue();
                if (open != fight) { viewer.Open(Array.IndexOf(catalogue, fight)); viewer.Playback.Playing = false; open = fight; looked = viewer.Official; }
                if (looked != official) { viewer.Official = official; looked = official; }
                // as if played to it: the camera has eased along; here, put on the fight at once (a scrub's)
                viewer.Playback.SeekFrame(frame);
                viewer.Rig.Reset();
                if (zoom < 0) { viewer.Rig.Pitch = 0.03f; viewer.Rig.ZoomBy(0.5f); }
                else if (zoom != 1f) viewer.Rig.ZoomBy(zoom);
                viewer.SnapCamera();
                // (slice L3: a grass-level shot: the same camera, dropped to 0.4 m and level, the ground the grass stands on)
                viewer.AfterCameraPlaced = low ? v => { Transform t = v.ViewCamera.transform; Vector3 f = t.forward; f.y = 0.04f; t.position = new Vector3(t.position.x, 0.4f, t.position.z); t.rotation = Quaternion.LookRotation(f.normalized); } : (System.Action<BattleViewer>)null;
                Texture2D shot = Render(viewer, target);
                string path = Path.Combine(outDir, fight + "-f" + frame + (zoom < 0 ? "-low" : zoom != 1f ? "-close" : "") + (low ? "-grass" : "") + "-" + (official ? "official" : "classic") + "-" + Width + "x" + Height + ".png");
                File.WriteAllBytes(path, shot.EncodeToPNG());
                Debug.Log("[capture] exposure " + Hacs.Viewer.Env.EnvRig.LastExposure + " " + path + " (" + viewer.Bodies.Instances + " bodies in " + viewer.Bodies.Calls + " calls, " + viewer.Figures.Instances + " pieces in " + viewer.Figures.Calls + " calls)");
                UnityEngine.Object.DestroyImmediate(shot);
                return true;
            });
        }

        /// <summary>
        /// Slice P1: duel-sengoku in the official look from the page's two cameras: the fight's default (frame 0 and 150) and looksbench.js 'sengoku-vista' (centre, 1.6 m up, yaw 1.7,
        /// pitch 0.05, 9 m, fov 50; frame 40). -captureTime T gives the clip's time in seconds for the drift and the mist (default the frame's).
        /// </summary>
        public static void CaptureSengoku()
        {
            string outDir = Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            Directory.CreateDirectory(outDir);
            BattleViewer viewer = OpenScene();
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            int index = Array.IndexOf(FightKeys(viewer), "duel-sengoku");
            if (index < 0) throw new InvalidOperationException("no replay duel-sengoku");
            var shots = new System.Collections.Generic.Queue<(string Name, int Frame, bool Vista)>(new[] { ("default-f0", 0, false), ("default-f150", 150, false), ("vista-f40", 40, true) });
            bool opened = false;
            RunPerTick(() =>
            {
                if (shots.Count == 0) { viewer.ViewCamera.targetTexture = null; target.Release(); return false; }
                var (name, frame, vista) = shots.Dequeue();
                if (!opened) { viewer.Open(index); viewer.Playback.Playing = false; viewer.Official = true; opened = true; }
                viewer.Playback.SeekFrame(frame);
                viewer.Rig.Reset();
                viewer.SnapCamera();
                viewer.ViewCamera.fieldOfView = OrbitRig.FieldOfView;
                viewer.AfterCameraPlaced = vista ? v =>
                {
                    Vector3 centre = new Vector3(v.Rig.Target.x, 1.6f, -v.Rig.Target.z);
                    float yaw = 1.7f, pitch = 0.05f, d = 9f;
                    var js = new Vector3(Mathf.Cos(pitch) * Mathf.Cos(yaw) * d, Mathf.Sin(pitch) * d, Mathf.Cos(pitch) * Mathf.Sin(yaw) * d);
                    Vector3 at = centre + new Vector3(js.x, js.y, -js.z);
                    v.ViewCamera.transform.SetPositionAndRotation(at, Quaternion.LookRotation(centre - at, Vector3.up));
                    v.ViewCamera.fieldOfView = 50f;
                } : (System.Action<BattleViewer>)null;
                Texture2D shot = Render(viewer, target);
                string path = Path.Combine(outDir, "unity-" + name + ".png");
                File.WriteAllBytes(path, shot.EncodeToPNG());
                Debug.Log("[capture] exposure " + Hacs.Viewer.Env.EnvRig.LastExposure + " " + path);
                UnityEngine.Object.DestroyImmediate(shot);
                return true;
            });
        }

        /// <summary>
        /// Slice G7b: the first horse of -captureFight (mounted), at each of -captureFrames (0,150,300), from three cameras laid on it:
        /// three-quarter, side, and close on the head and saddle. Written as fight-horse-f{frame}-{view}-1600x900.png.
        /// </summary>
        public static void CaptureHorse()
        {
            string outDir = Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            string fight = Argument("-captureFight") ?? "mounted";
            int rider = int.Parse(Argument("-captureRider") ?? "-1");
            int[] frames = Array.ConvertAll((Argument("-captureFrames") ?? "0,150,300").Split(','), int.Parse);
            Directory.CreateDirectory(outDir);
            BattleViewer viewer = OpenScene();
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            viewer.Open(Array.IndexOf(FightKeys(viewer), fight));
            viewer.Playback.Playing = false;
            if (rider < 0)
                for (int i = 0; i < viewer.Source.FighterCount && rider < 0; i++)
                    if (HorseRenderer.CanDraw(viewer.Source.Fighter(i))) rider = i;
            string[] views = { "threequarter", "side", "head" };
            var shots = new System.Collections.Generic.Queue<(int Frame, int View)>();
            foreach (int frame in frames) for (int v = 0; v < views.Length; v++) shots.Enqueue((frame, v));
            (int Frame, int View) now = default;
            viewer.AfterCameraPlaced = v =>
            {
                FrameBuffer buffer = v.Drawn;
                HorseInfo horse = v.Source.Fighter(rider).Horse;
                int p = buffer.HorseOffset[rider] + horse.PoseAt;
                float x = buffer.Horse[p], z = -buffer.Horse[p + 1];
                float yaw = Mathf.Atan2(buffer.Horse[p + 3], buffer.Horse[p + 2]);
                var forward = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
                var side = new Vector3(forward.z, 0, -forward.x);
                float w = horse.Withers;
                Vector3 centre = new Vector3(x, w * 0.7f, z);
                Vector3 at, from;
                switch (now.View)
                {
                    case 0: from = centre + (forward * 0.9f + side * 1.1f) * (w * 1.9f) + Vector3.up * w * 0.35f; at = centre; break;
                    case 1: from = centre + side * (w * 3.2f); at = centre; break;
                    default: at = centre + forward * (w * 0.55f) + Vector3.up * (w * 0.25f); from = at + (forward * 0.7f + side * 0.7f) * (w * 1.5f) + Vector3.up * w * 0.15f; break;
                }
                Transform t = v.ViewCamera.transform;
                t.position = from;
                t.LookAt(at);
            };
            RunPerTick(() =>
            {
                if (shots.Count == 0) { viewer.AfterCameraPlaced = null; viewer.ViewCamera.targetTexture = null; target.Release(); return false; }
                now = shots.Dequeue();
                viewer.Playback.SeekFrame(now.Frame);
                viewer.SnapCamera();
                Texture2D shot = Render(viewer, target);
                string path = Path.Combine(outDir, fight + "-horse-f" + now.Frame + "-" + views[now.View] + "-" + Width + "x" + Height + ".png");
                File.WriteAllBytes(path, shot.EncodeToPNG());
                Debug.Log("[capture] " + path);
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
                    global::Hacs.Prefs.EditorArgs.Exit(0);
                }
                catch (Exception e)
                {
                    EditorApplication.update -= Tick;
                    Debug.LogError("[viewer] " + e);
                    global::Hacs.Prefs.EditorArgs.Exit(1);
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
            ArenaView.NoPlants = Argument("-noplants") != null;
            var timer = Stopwatch.StartNew();
            var source = RecordedJsFrames.FromFile(file);
            double loadMs = timer.Elapsed.TotalMilliseconds;
            timer.Restart();
            if (Argument("-look") != null) viewer.Official = Argument("-look") == "official";
            viewer.Open(source);
            double buildMs = timer.Elapsed.TotalMilliseconds;
            viewer.Playback.Playing = false;
            var read = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            double drawMs = 0, renderMs = 0;
            int i = 0, counted = 0;
            long bodies = 0, bodyCalls = 0, posed = 0, pieces = 0, pieceCalls = 0, horseDrawn = 0, horseCalls = 0;
            RunPerTick(() =>
            {
                if (i >= frames)
                {
                    Debug.Log(string.Format("[bench] {0}: {1} fighters, {2} frames, loaded in {3:0} ms, {4} skins ({5} vertices) built in {6:0} ms; per frame over {7}: draw {8:0.00} ms (CPU: poses, bones, submit), camera render {9:0.00} ms more, {10:0.0} ms in all = {11:0} fps at {12}x{13}; a frame's mean: {14:0} bodies in {15:0} calls ({16:0} men posed), {17:0} pieces in {18:0} calls",
                        Path.GetFileName(file), source.FighterCount, source.FrameCount, loadMs, viewer.Bodies.SkinCount, viewer.Bodies.Vertices, buildMs, counted, drawMs / counted, renderMs / counted, (drawMs + renderMs) / counted, 1000.0 / ((drawMs + renderMs) / counted), Width, Height,
                        bodies / (double)counted, bodyCalls / (double)counted, posed / (double)counted, pieces / (double)counted, pieceCalls / (double)counted));
                    Debug.Log(string.Format("[bench] horses: a frame's mean {0:0.0} drawn in {1:0.0} calls", horseDrawn / (double)counted, horseCalls / (double)counted));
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
                if (i >= 10)
                {
                    drawMs += draw; renderMs += total - draw; counted++;
                    bodies += viewer.Bodies.Instances; bodyCalls += viewer.Bodies.Calls; posed += viewer.Bodies.PosedMen;
                    pieces += viewer.Figures.Instances; pieceCalls += viewer.Figures.Calls;
                    horseDrawn += viewer.Horses.Instances; horseCalls += viewer.Horses.Calls;
                }
                i++;
                return true;
            });
        }

        private static BattleViewer OpenScene()
        {
            // a shader variant not yet compiled is drawn as nothing (or a placeholder) while the editor compiles it in the background: here,
            // compile it before the draw, so every capture and every timed frame is drawn with the real shader
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ViewerSceneBuilder.ScenePath);
            var viewer = UnityEngine.Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no BattleViewer in " + ViewerSceneBuilder.ScenePath);
            foreach (string name in new[] { BattleViewer.InstancedShader, BattleViewer.SkinnedShader, "Hacs/SkyEnv", "Hacs/EnvPost", "Hacs/SteelCube", "Hacs/Grass", "Hacs/Crowns", "Hacs/Trunks", "Hacs/Rocks", "Hacs/Land" })
            {
                Shader shader = Shader.Find(name) ?? throw new InvalidOperationException("shader " + name + " is missing");
                if (!ShaderUtil.ShaderHasError(shader)) continue;
                var errors = new System.Text.StringBuilder("shader " + name + " does not compile:");
                foreach (ShaderMessage message in ShaderUtil.GetShaderMessages(shader)) errors.Append("\n  ").Append(message.platform).Append(" line ").Append(message.line).Append(": ").Append(message.message).Append(' ').Append(message.messageDetails);
                throw new InvalidOperationException(errors.ToString());
            }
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
            if (Argument("-faceSun") != null && RenderSettings.sun != null && RenderSettings.sun.enabled)
            {
                // (the look at the sun: its disc and glare, the shafts; the camera turned after the rig placed it)
                Vector3 toSun = -RenderSettings.sun.transform.forward;
                viewer.ViewCamera.transform.rotation = Quaternion.LookRotation(toSun, Vector3.up) * Quaternion.Euler(8f, 0f, 0f);
            }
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
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
