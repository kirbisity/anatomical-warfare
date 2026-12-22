using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// (live1) The live tuner: looks tuned in the one kept editor while a battle is held open in Play (unity/Docs~/lead/live-tune.md). The bridge's queue waits while the
    /// editor plays; this reads its own files, <c>Live/tune/ID.json</c>, in Play, one at a time, and answers <c>Live/tune/res/ID.json</c>. A command (JsonUtility fields):
    ///   "knobs"   : "Type.Field=value,..." as a player's -hacsKnob (<see cref="ShowcaseKnobs.Set"/>: public static numbers, and fields of static objects such as
    ///               Places.PlaceWeatherLook.StormBreak.CloudLit)
    ///   "call"    : "Full.Type.Method" a static parameterless method run after the knobs (any hook a session needs)
    ///   "refresh" : AssetDatabase.Refresh (a shader or a texture changed on disk; a script change needs Play left and the bridge's refresh)
    ///   "restage" : the place stood again and its look put on (<see cref="ShowcaseDirector.Restage"/>); "retune": only the look put on again
    ///   "pose"    : "fixed" | "wide1" | "wide2" (the walk's stills' poses, <see cref="LiveHold"/>), or "eye", "aim" [x,y,z] and "fov"
    ///   "settle"  : seconds waited before the still (default 1.5; the meter and the grass settle)
    ///   "shot"    : a .png path: the cameras rendered at "width" x "height" (default 1920x1080; no UI overlay, as a batch still)
    ///   "get"     : "Type.Field,..." the knobs' values now, added to the report
    ///   "motion"  : the camera's motion blur kept in the still (off by default: a still rendered out of the frame's loop smears); "nodof": the focus blur off
    ///   "end"     : the held battle let go (the walk ends and Play with it)
    /// The answer has "ok", "error", "report" (the director's look report and the camera) and "log" (the editor's lines while it ran).
    /// </summary>
    [InitializeOnLoad]
    public static class LiveTune
    {
        [Serializable]
        private sealed class Cmd
        {
            public string id = "", knobs = "", call = "", pose = "", shot = "", get = "";
            public bool refresh, restage, retune, end, motion, nodof;
            public float[] eye = new float[0], aim = new float[0];
            public float fov, settle = 1.5f, timeout = 120f;
            public int width = 1920, height = 1080;
        }

        private static string Dir => Path.Combine(LiveRefresh.Folder, "tune");
        private static string ResDir => Path.Combine(Dir, "res");

        private static Cmd _cmd;
        private static double _began, _shootAt;
        private static int _frames, _primed, _primedAt;
        private static bool _applied;
        private static readonly List<string> Log = new List<string>();
        private static double _next, _beat;
        private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();

        static LiveTune()
        {
            if (!LiveRefresh.Active) return;
            // (a batch editor in Play runs no EditorApplication.update: the held walk calls the tuner every frame instead)
            LiveHold.Tick = Tick;
            Application.logMessageReceived += (text, stack, type) => { if (_cmd != null && Log.Count < 200) Log.Add((type == LogType.Log ? "" : type + ": ") + (text.Length > 400 ? text.Substring(0, 400) : text)); };
        }

        private static void Tick()
        {
            // (a clock of its own: the editor's timeSinceStartup stands still in a batch editor's Play)
            double now = Clock.Elapsed.TotalSeconds;
            if (now >= _beat)
            {
                _beat = now + 1;
                try { File.WriteAllText(Path.Combine(Dir, "beat.txt"), string.Format(CultureInfo.InvariantCulture, "{0:F1} frame {1} held {2} cmd {3} applied {4}\n", now, Time.frameCount, LiveHold.Held, _cmd?.id ?? "-", _applied)); } catch (IOException) { }
            }
            if (_cmd == null)
            {
                // (a command is taken only while a battle is held: taken before Play, the domain's reload as Play begins would lose it)
                if (now < _next || !EditorApplication.isPlaying || !LiveHold.Held) return;
                _next = now + 0.1;
                if (!Directory.Exists(Dir)) return;
                string file = Oldest();
                if (file == null) return;
                string text;
                try { text = File.ReadAllText(file); File.Delete(file); } catch (IOException) { return; }
                try { _cmd = JsonUtility.FromJson<Cmd>(text); } catch (Exception e) { Answer(Path.GetFileNameWithoutExtension(file), false, "bad json: " + e.Message, ""); return; }
                if (string.IsNullOrEmpty(_cmd.id)) _cmd.id = Path.GetFileNameWithoutExtension(file);
                _began = now; _applied = false; _frames = 0; _primed = 0; _primedAt = -1; Log.Clear();
                return;
            }
            try { Step(now); }
            catch (Exception e) { Done(false, e.GetType().Name + ": " + e.Message); }
        }

        private static string Oldest()
        {
            string best = null; DateTime when = DateTime.MaxValue;
            foreach (string f in Directory.GetFiles(Dir, "*.json"))
            {
                DateTime t = File.GetLastWriteTimeUtc(f);
                if (best == null || t < when) { best = f; when = t; }
            }
            return best;
        }

        private static void Step(double now)
        {
            Cmd c = _cmd;
            if (!_applied)
            {
                if (c.end) { LiveHold.Release = true; Done(true, ""); return; }
                if (c.refresh) AssetDatabase.Refresh();
                if (!string.IsNullOrEmpty(c.knobs)) ShowcaseKnobs.Set(c.knobs);
                if (!string.IsNullOrEmpty(c.call)) Call(c.call);
                ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
                if (director == null) { Done(false, "no director"); return; }
                if (c.restage) director.Restage();
                else if (c.retune) director.Retune(null);
                if (LiveHold.Named(c.pose, out LiveHold.Pose pose)) { director.HoldEye = pose.Eye; director.HoldAim = pose.Aim; director.HoldFov = pose.Fov; director.HoldFirst = true; }
                else if (c.eye.Length == 3 && c.aim.Length == 3)
                {
                    director.HoldEye = new Vector3(c.eye[0], c.eye[1], c.eye[2]);
                    director.HoldAim = new Vector3(c.aim[0], c.aim[1], c.aim[2]);
                    if (c.fov > 0f) director.HoldFov = c.fov;
                    director.HoldFirst = true;
                }
                director.Holding = true;
                _applied = true;
                _shootAt = now + Math.Max(0f, c.settle);
                _frames = Time.frameCount;
                return;
            }
            // (at least a few game frames and the settle's seconds: the meter, the grass's instancing and the probe catch up)
            if (now < _shootAt || Time.frameCount < _frames + 6) return;
            // (a batch editor draws no game view: the camera's history (its last frame's matrices, the motion blur's and the anti-aliasing's) is its last render's, the last
            // still's at another pose. Rendered on a few frames first, at the still's size, the history is this pose's)
            if (!string.IsNullOrEmpty(c.shot) && _primed < 3)
            {
                if (Time.frameCount != _primedAt) { Render(null, Math.Max(64, c.width), Math.Max(64, c.height)); _primed++; _primedAt = Time.frameCount; }
                return;
            }
            if (!string.IsNullOrEmpty(c.shot))
            {
                // (a still rendered out of the frame's loop has the frame before's matrices: the camera's motion blur smeared a held view. Off unless "motion"; "nodof": the focus blur off too)
                var off = new List<UnityEngine.Rendering.VolumeComponent>();
                foreach (UnityEngine.Rendering.Volume v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None))
                {
                    if (v.sharedProfile == null) continue;
                    foreach (UnityEngine.Rendering.VolumeComponent comp in v.sharedProfile.components)
                        if (comp.active && (!c.motion && comp is UnityEngine.Rendering.Universal.MotionBlur || c.nodof && comp is UnityEngine.Rendering.Universal.DepthOfField)) { comp.active = false; off.Add(comp); }
                }
                try { Shoot(c.shot, Math.Max(64, c.width), Math.Max(64, c.height)); }
                finally { foreach (var comp in off) comp.active = true; }
            }
            Done(true, "");
        }

        private static void Call(string method)
        {
            int dot = method.LastIndexOf('.');
            string typeName = method.Substring(0, dot), name = method.Substring(dot + 1);
            foreach (Type t in TypeCache.GetTypesDerivedFrom<object>())
            {
                if (t.FullName != typeName) continue;
                MethodInfo m = t?.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, Type.EmptyTypes, null);
                if (m == null) continue;
                m.Invoke(null, null);
                return;
            }
            throw new MissingMethodException(method);
        }

        /// <summary>The game's cameras rendered into one texture, by depth, and written as a PNG (the UI overlay is not in it).</summary>
        public static void Shoot(string path, int width, int height) => Render(path, width, height);

        // the game's cameras rendered into one texture, by depth; written as a PNG when a path is given
        private static void Render(string path, int width, int height)
        {
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            Camera[] cameras = Camera.allCameras;
            Array.Sort(cameras, (a, b) => a.depth.CompareTo(b.depth));
            foreach (Camera cam in cameras)
            {
                if (!cam.enabled || cam.targetTexture != null) continue;
                cam.targetTexture = target;
                cam.Render();
                cam.targetTexture = null;
            }
            if (path != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                var shot = new Texture2D(width, height, TextureFormat.RGB24, false);
                RenderTexture.active = target;
                shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                RenderTexture.active = null;
                File.WriteAllBytes(path, shot.EncodeToPNG());
                Object.DestroyImmediate(shot);
            }
            RenderTexture.ReleaseTemporary(target);
        }

        private static void Done(bool ok, string error)
        {
            string report = "";
            if (Object.FindAnyObjectByType<ShowcaseDirector>() is ShowcaseDirector d)
            {
                report = d.LookReport();
                Camera eye = d.Viewer != null ? d.Viewer.ViewCamera : null;
                if (eye != null)
                {
                    Vector3 p = eye.transform.position, f = eye.transform.forward;
                    report += string.Format(CultureInfo.InvariantCulture, " | camera at {0:F2} {1:F2} {2:F2} looking {3:F3} {4:F3} {5:F3} fov {6:F1}", p.x, p.y, p.z, f.x, f.y, f.z, eye.fieldOfView);
                }
            }
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && l.enabled && l.intensity > 0f)
                {
                    Vector3 to = -l.transform.forward;
                    report += string.Format(CultureInfo.InvariantCulture, " | sun {0} toward {1:F3} {2:F3} {3:F3} intensity {4:F2} shadows {5} strength {6:F2}", l.name, to.x, to.y, to.z, l.intensity, l.shadows, l.shadowStrength);
                }
            report += " | " + RenderState();
            if (!string.IsNullOrEmpty(_cmd.get)) report += " | " + ShowcaseKnobs.Get(_cmd.get);
            Answer(_cmd.id, ok, error, report);
            _cmd = null;
        }

        // (the HDR and the shading as the frame has them: the pipeline's HDR and shadows, the post stack's resolved tone curve, bloom and grade)
        private static string RenderState()
        {
            var b = new StringBuilder();
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
                b.AppendFormat(CultureInfo.InvariantCulture, "hdr {0} ({1}), shadows {2:F0} m x{3} cascades at {4}, soft {5}, msaa {6}", urp.supportsHDR, urp.hdrColorBufferPrecision, urp.shadowDistance, urp.shadowCascadeCount, urp.mainLightShadowmapResolution, urp.supportsSoftShadows, urp.msaaSampleCount);
            var stack = UnityEngine.Rendering.VolumeManager.instance.stack;
            if (stack != null)
            {
                var tone = stack.GetComponent<UnityEngine.Rendering.Universal.Tonemapping>();
                var bloom = stack.GetComponent<UnityEngine.Rendering.Universal.Bloom>();
                var adjust = stack.GetComponent<UnityEngine.Rendering.Universal.ColorAdjustments>();
                var lgg = stack.GetComponent<UnityEngine.Rendering.Universal.LiftGammaGain>();
                if (tone != null) b.Append(", tone ").Append(tone.mode.value);
                if (bloom != null) b.AppendFormat(CultureInfo.InvariantCulture, ", bloom {0:F2} threshold {1:F2} scatter {2:F2}", bloom.intensity.value, bloom.threshold.value, bloom.scatter.value);
                if (adjust != null) b.AppendFormat(CultureInfo.InvariantCulture, ", exposure {0:F2} contrast {1:F1} saturation {2:F1}", adjust.postExposure.value, adjust.contrast.value, adjust.saturation.value);
                if (lgg != null) b.AppendFormat(CultureInfo.InvariantCulture, ", lgg w {0:F2} {1:F2} {2:F2}", lgg.lift.value.w, lgg.gamma.value.w, lgg.gain.value.w);
            }
            return b.ToString();
        }

        private static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "").Replace("\t", " ");

        private static void Answer(string id, bool ok, string error, string report)
        {
            Directory.CreateDirectory(ResDir);
            var sb = new StringBuilder();
            sb.Append("{\n\"ok\": ").Append(ok ? "true" : "false").Append(",\n\"error\": \"").Append(Esc(error)).Append("\",\n\"report\": \"").Append(Esc(report)).Append("\",\n\"log\": [\n");
            for (int i = 0; i < Log.Count; i++) sb.Append('"').Append(Esc(Log[i])).Append(i + 1 < Log.Count ? "\",\n" : "\"\n");
            sb.Append("]\n}\n");
            string tmp = Path.Combine(ResDir, id + ".tmp");
            File.WriteAllText(tmp, sb.ToString());
            string res = Path.Combine(ResDir, id + ".json");
            if (File.Exists(res)) File.Delete(res);
            File.Move(tmp, res);
        }
    }
}
