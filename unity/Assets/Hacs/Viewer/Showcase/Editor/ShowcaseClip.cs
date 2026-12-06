using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// The flagship clip (slice F1): the knight and the samurai on the open field at golden hour, cut by <see cref="ShowcaseCut"/> from the fight's own key moments, rendered
    /// frame by frame in the showcase look and written as an H.264 MP4 by the editor's own encoder (UnityEditor.Media.MediaEncoder: no package), with a still of six of its shots
    /// (PNG, the clip's own frames) and the same six in the parity official look (the Battle scene, the same fight time and the same camera) for comparison. A graphics device is
    /// needed (no -nographics); it exits the editor itself.
    ///   Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Showcase.Editor.ShowcaseClip.Record -clipOut DIR
    ///       [-fight duel-field] [-size 1920x1080] [-fps 30] [-mbps 24] [-name flagship] [-seconds 21] [-off name,name] [-set name=value,name=value] [-noParity 1] [-noStills 1] [-stillsOnly 1]
    /// A phone's copy (under 25 MB): -size 1280x720 -mbps 8 -name flagship-phone -noStills 1.
    /// The bench of the same scene, live (no recording): ShowcaseClip.Bench [-benchFrames N] (draw and render ms a frame, the cut's cameras, at -size).
    /// </summary>
    public static class ShowcaseClip
    {
        private const string Replays = "Assets/Hacs/Viewer/Replays/";
        private const string BattleScene = "Assets/Hacs/Viewer/Battle.unity";

        internal struct Still { public string Name; public float Time; }

        public static void Record()
        {
            string outDir = ShowcaseCapture.Argument("-clipOut") ?? throw new ArgumentException("-clipOut <dir> is required");
            Directory.CreateDirectory(outDir);
            (int width, int height) = Size();
            int fps = int.Parse(ShowcaseCapture.Argument("-fps") ?? "30");
            float seconds = float.Parse(ShowcaseCapture.Argument("-seconds") ?? "21", System.Globalization.CultureInfo.InvariantCulture);
            bool stillsOnly = ShowcaseCapture.Argument("-stillsOnly") != null;
            bool parity = ShowcaseCapture.Argument("-noParity") == null;
            bool withStills = ShowcaseCapture.Argument("-noStills") == null;
            string name = ShowcaseCapture.Argument("-name") ?? "flagship";
            // the H.264 target rate (megabits a second): 24 for the 1080p master; a phone's copy (1280x720 at 8) comes to under 20 MB for the 18 s cut
            float mbps = float.Parse(ShowcaseCapture.Argument("-mbps") ?? "24", System.Globalization.CultureInfo.InvariantCulture);

            ShowcaseDirector director = ShowcaseCapture.OpenScene();
            BattleViewer viewer = director.Viewer;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = width / (float)height;
            UnityEngine.Random.InitState(1234);
            viewer.Open(Source());
            viewer.Playback.Playing = false;
            director.SetLook(ShowcaseLooks.ForPlace(ShowcaseLooks.PlaceOf(viewer.Source)));
            director.ProbeSync = true;
            ShowcaseCut cut = director.BeginCut(seconds);
            Debug.Log("[clip] " + cut.Describe());
            List<Still> stills = withStills ? StillsOf(cut) : new List<Still>();
            if (stills.Count == 0) parity = false;

            int total = Mathf.RoundToInt(cut.ClipSeconds * fps);
            var frame = new Texture2D(width, height, TextureFormat.RGBA32, false);
            MediaEncoder encoder = null;
            string clipPath = Path.Combine(outDir, name + ".mp4");
            if (!stillsOnly)
            {
                var h264 = new H264EncoderAttributes { gopSize = (uint)fps, numConsecutiveBFrames = 2, profile = VideoEncodingProfile.H264High };
                var video = new VideoTrackEncoderAttributes(h264) { frameRate = new MediaRational(fps), width = (uint)width, height = (uint)height, includeAlpha = false, bitRateMode = VideoBitrateMode.High, targetBitRate = (uint)(mbps * 1e6f) };
                if (File.Exists(clipPath)) File.Delete(clipPath);
                encoder = new MediaEncoder(clipPath, video);
            }
            int k = -3, still = 0;
            var shotsJson = new List<string>();
            var watch = Stopwatch.StartNew();
            int stage = 0;
            ShowcaseCapture.RunPerTick(() =>
            {
                if (stage == 0)
                {
                    // the warm up: the reflection probe's sky, the shaders' first draws, at the clip's first moment
                    float t = Mathf.Max(0, k) / (float)fps;
                    if (k < 0)
                    {
                        Draw(viewer, director, cut, 0f);
                        director.Tick();
                        k++;
                        if (k == 0) { director.Dust?.Clear(); director.Sparks?.Clear(); director.Leaves?.Clear(); }
                        return true;
                    }
                    if (k >= total || (stillsOnly && still >= stills.Count))
                    {
                        encoder?.Dispose();
                        Debug.Log("[clip] " + (stillsOnly ? "stills only" : clipPath + ": " + total + " frames at " + fps + " fps, " + (total / (float)fps).ToString("0.00") + " s, " + width + "x" + height) + " in " + watch.Elapsed.TotalSeconds.ToString("0") + " s; sparks struck " + (director.Sparks?.Struck ?? 0) + ", dust " + (director.Dust?.Emitted ?? 0) + ", leaves and motes " + (director.Leaves?.Emitted ?? 0));
                        viewer.ViewCamera.targetTexture = null;
                        director.SetCut(null);
                        director.End();
                        stage = parity ? 1 : 2;
                        return stage == 1;
                    }
                    Draw(viewer, director, cut, t);
                    director.Tick();
                    viewer.ViewCamera.Render();
                    RenderTexture.active = target;
                    frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    frame.Apply(false);
                    RenderTexture.active = null;
                    encoder?.AddFrame(frame);
                    if (still < stills.Count && t + 0.5f / fps >= stills[still].Time)
                    {
                        string path = Path.Combine(outDir, stills[still].Name + ".png");
                        File.WriteAllBytes(path, frame.EncodeToPNG());
                        CutCamera c = cut.Camera(t, 1f / fps);
                        Debug.Log("[clip] still " + path + " at clip " + t.ToString("0.00") + " s, fight " + cut.FightAt(t).ToString("0.00") + " s, " + c.Kind + " eye " + c.Eye + " aim " + c.Aim);
                        shotsJson.Add(ShotJson(stills[still].Name, t, cut.FightAt(t), c));
                        var seen = director.AmbientSeen;
                        Debug.Log("[clip] ambient from the probe: up " + seen.up + " down " + seen.down + " sunward " + seen.sunward);
                        if (still == stills.Count - 1) File.WriteAllText(Path.Combine(outDir, "shots.json"), "[\n " + string.Join(",\n ", shotsJson) + "\n]\n");
                        still++;
                    }
                    k++;
                    return true;
                }
                if (stage == 1)
                {
                    // the same stills in the parity official look: the Battle scene, the same fight time, the same camera (no depth of field, no fill light, no dust or
                    // sparks), one a tick as the clip's frames (the renderers' draws are queued for the editor's frame: two in one tick would both be drawn)
                    target.Release();
                    parityRun = new Parity(outDir, cut, stills, width, height);
                    stage = 2;
                    return true;
                }
                if (stage == 2 && parityRun != null && parityRun.Step()) return true;
                return false;
            });
        }

        private static Parity parityRun;

        private static IFrameSource Source()
        {
            string fight = ShowcaseCapture.Argument("-fight") ?? "duel-field";
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(Replays + fight + ".bytes") ?? throw new FileNotFoundException("no replay " + fight);
            return RecordedJsFrames.FromBytes(asset.bytes);
        }

        /// <summary>A still's camera as the web reference reads it (Tools~/webshots.mjs --shots): its name, clip and fight seconds, eye and aim (Unity axes), vertical lens.</summary>
        private static string ShotJson(string name, float clip, float fight, CutCamera c)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string V(Vector3 v) => "[" + v.x.ToString("R", inv) + "," + v.y.ToString("R", inv) + "," + v.z.ToString("R", inv) + "]";
            return "{\"name\":\"" + name + "\",\"clip\":" + clip.ToString("R", inv) + ",\"fight\":" + fight.ToString("R", inv) + ",\"kind\":\"" + c.Kind + "\",\"eye\":" + V(c.Eye) + ",\"aim\":" + V(c.Aim) + ",\"fov\":" + c.Fov.ToString("R", inv) + "}";
        }

        private static (int, int) Size()
        {
            string size = ShowcaseCapture.Argument("-size") ?? "1920x1080";
            string[] wh = size.Split('x');
            return (int.Parse(wh[0]), int.Parse(wh[1]));
        }

        /// <summary>The clip's frame at <paramref name="t"/> s: the playhead at the cut's fight time, the cut's camera, the frame drawn.</summary>
        private static void Draw(BattleViewer viewer, ShowcaseDirector director, ShowcaseCut cut, float t)
        {
            viewer.Playback.Seek(cut.FightAt(t));
            director.CutTime = t;
            viewer.DrawFrame();
        }

        /// <summary>Six stills of the clip: a frame of each shot but the second over-the-shoulder, at its moment (a tenth of a second after it: the sparks out) or its middle.</summary>
        internal static List<Still> StillsOf(ShowcaseCut cut)
        {
            var stills = new List<Still>();
            int n = 0;
            foreach (ShowcaseCut.Shot s in cut.Shots)
            {
                if (s.Kind == CutKind.ShoulderB && cut.Shots.Count > 6) continue;
                float t = s.Moment >= 0 ? s.ClipFrom + (s.Moment - s.FightFrom) / s.Speed + 0.1f * (s.Kind == CutKind.SlowBlow ? 1f / s.Speed * 0.5f : 1f) : (s.ClipFrom + s.ClipTo) * 0.5f;
                if (s.Kind == CutKind.Crane) t = s.ClipFrom + (s.ClipTo - s.ClipFrom) * 0.35f;
                t = Mathf.Clamp(t, s.ClipFrom, s.ClipTo - 0.05f);
                stills.Add(new Still { Name = "still" + (++n) + "-" + s.Kind.ToString().ToLowerInvariant(), Time = t });
                if (stills.Count == 6) break;
            }
            stills.Sort((a, b) => a.Time.CompareTo(b.Time));
            return stills;
        }

        /// <summary>The parity look's stills, a tick each (after three ticks of warming up at the first still's moment).</summary>
        private sealed class Parity
        {
            private readonly string _outDir;
            private readonly ShowcaseCut _cut;
            private readonly List<Still> _stills;
            private readonly int _width, _height;
            private readonly BattleViewer _viewer;
            private readonly RenderTexture _target;
            private readonly Texture2D _shot;
            private int _k = -3;
            private float _at;

            public Parity(string outDir, ShowcaseCut cut, List<Still> stills, int width, int height)
            {
                _outDir = outDir; _cut = cut; _stills = stills; _width = width; _height = height;
                EditorSceneManager.OpenScene(BattleScene);
                _viewer = UnityEngine.Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no BattleViewer in " + BattleScene);
                _target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                _viewer.ViewCamera.targetTexture = _target;
                _viewer.ViewCamera.aspect = width / (float)height;
                _viewer.Open(Source());
                _viewer.Playback.Playing = false;
                _viewer.Official = true;
                _viewer.AfterCameraPlaced = v =>
                {
                    CutCamera c = _cut.Camera(_at, 1f / 30f);
                    v.ViewCamera.transform.SetPositionAndRotation(c.Eye, Quaternion.LookRotation(c.Aim - c.Eye, Vector3.up));
                    v.ViewCamera.fieldOfView = c.Fov;
                };
                _shot = new Texture2D(width, height, TextureFormat.RGBA32, false);
            }

            /// <summary>One still (or a warm-up frame); false when all are written.</summary>
            public bool Step()
            {
                if (_k >= _stills.Count)
                {
                    _viewer.AfterCameraPlaced = null;
                    _viewer.ViewCamera.targetTexture = null;
                    _target.Release();
                    return false;
                }
                Still s = _stills[Mathf.Max(0, _k)];
                _at = s.Time;
                _viewer.Playback.Seek(_cut.FightAt(s.Time));
                _viewer.DrawFrame();
                _viewer.ViewCamera.Render();
                if (_k >= 0)
                {
                    RenderTexture.active = _target;
                    _shot.ReadPixels(new Rect(0, 0, _width, _height), 0, 0);
                    RenderTexture.active = null;
                    string path = Path.Combine(_outDir, "parity-" + s.Name + ".png");
                    File.WriteAllBytes(path, _shot.EncodeToPNG());
                    Debug.Log("[clip] parity still " + path);
                }
                _k++;
                return true;
            }
        }

        /// <summary>The flagship scene's cost, live (not recording): the cut played at the clip's frame rate, each frame drawn and rendered and timed as ShowcaseCapture.Bench does.</summary>
        public static void Bench()
        {
            int frames = int.Parse(ShowcaseCapture.Argument("-benchFrames") ?? "400");
            (int width, int height) = Size();
            ShowcaseDirector director = ShowcaseCapture.OpenScene();
            BattleViewer viewer = director.Viewer;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = width / (float)height;
            viewer.Open(Source());
            viewer.Playback.Playing = false;
            director.SetLook(ShowcaseLooks.GoldenHour);
            ShowcaseCut cut = director.BeginCut(21f);
            var read = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            double drawMs = 0, renderMs = 0, most = 0;
            int i = 0, counted = 0;
            ShowcaseCapture.RunPerTick(() =>
            {
                if (i >= frames)
                {
                    Debug.Log(string.Format("[bench] flagship (golden hour, the cut's cameras, every switch on but those -off'd): per frame over {0}: draw {1:0.00} ms, camera render {2:0.00} ms more, {3:0.0} ms in all = {4:0} fps at {5}x{6}; the slowest frame {7:0.0} ms",
                        counted, drawMs / counted, renderMs / counted, (drawMs + renderMs) / counted, 1000.0 / ((drawMs + renderMs) / counted), width, height, most));
                    viewer.ViewCamera.targetTexture = null;
                    target.Release();
                    director.End();
                    return false;
                }
                float t = (i % Mathf.Max(1, Mathf.RoundToInt(cut.ClipSeconds * 30))) / 30f;
                var one = Stopwatch.StartNew();
                Draw(viewer, director, cut, t);
                double draw = one.Elapsed.TotalMilliseconds;
                viewer.ViewCamera.Render();
                RenderTexture.active = target;
                read.ReadPixels(new Rect(width / 2, height / 2, 1, 1), 0, 0);
                RenderTexture.active = null;
                double total = one.Elapsed.TotalMilliseconds;
                if (i >= 10) { drawMs += draw; renderMs += total - draw; counted++; most = Math.Max(most, total); }
                i++;
                return true;
            });
        }
    }
}
