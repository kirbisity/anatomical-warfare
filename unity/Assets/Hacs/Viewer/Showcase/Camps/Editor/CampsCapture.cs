using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Hacs.Viewer.Showcase.Editor;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer.Showcase.Camps.Editor
{
    /// <summary>
    /// Slice P1: stands the sengoku place (duel-sengoku, the Showcase look) with Sekigahara's camps and photographs them, and times the cloth. Unity's Cloth only runs in play mode, so this opens the
    /// Showcase scene, enters play mode and drives the capture from there (the editor's update, one step a frame):
    ///   Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Showcase.Camps.Editor.CampsCapture.Capture -captureOut DIR [-look N]
    /// A graphics device is needed (no -nographics). The scene must have been built with the replay (ShowcaseBuilder.Build). The cloth runs in the player loop, a frame 1/60 s of the clock (Time.captureFramerate).
    /// Shots: camps-wide (from the floor toward the east camp), camps-close (the east banners and curtain), camps-west-close, camps-gale (the wide shot after a long run in six times the wind: the cloth must stay a cloth).
    /// The log carries the cloth's cost: milliseconds a physics step takes with the camps and without, and a camera render.
    /// </summary>
    [InitializeOnLoad]
    public static class CampsCapture
    {
        private const int Width = 1600, Height = 900;
        private const string Flag = "hacs.camps.capture";

        private struct Shot { public string Name; public Vector3 At, To; public float Fov; public float Gain; public int Steps; }

        static CampsCapture()
        {
            if (SessionState.GetBool(Flag, false)) EditorApplication.update += Tick;
        }

        public static void Capture()
        {
            if (Argument("-captureOut") == null) throw new ArgumentException("-captureOut <dir> is required");
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ShowcaseBuilder.ScenePath);
            SessionState.SetBool(Flag, true);
            EditorApplication.EnterPlaymode();
        }

        // ---- the capture, a step a frame in play mode
        private static ShowcaseDirector _director;
        private static BattleViewer _viewer;
        private static RenderTexture _target;
        private static Queue<Shot> _shots;
        private static GameObject _camps;
        private static CampWind _wind;
        private static double _clock;
        private static int _stage, _wait;
        private static Shot _shot;
        private static bool _costed;
        private static Action<BattleViewer> _original;
        private static int _look;
        private static string _outDir;

        private static void Tick()
        {
            try
            {
                if (!Application.isPlaying) return;
                if (_director == null && !Init()) return;
                if (!Step()) Finish(0);
            }
            catch (Exception e)
            {
                Debug.LogError("[camps] " + e);
                Finish(1);
            }
        }

        private static bool Init()
        {
            _director = UnityEngine.Object.FindAnyObjectByType<ShowcaseDirector>();
            if (_director == null || _director.Viewer == null || _director.Viewer.ReplayCount == 0) return false;
            _outDir = Argument("-captureOut");
            Directory.CreateDirectory(_outDir);
            _look = int.Parse(Argument("-look") ?? "1");
            _viewer = _director.Viewer;
            _target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            _viewer.ViewCamera.targetTexture = _target;
            _viewer.ViewCamera.aspect = Width / (float)Height;
            int fight = -1;
            for (int i = 0; i < _viewer.ReplayCount; i++) if (_viewer.ReplayName(i) == "duel-sengoku") fight = i;
            if (fight < 0) throw new InvalidOperationException("no replay duel-sengoku");
            _viewer.Open(fight);
            _viewer.Playback.Playing = false;
            _director.SetLook(_look);
            _director.SetShot(ShotKind.Orbit);
            _viewer.Playback.SeekFrame(150);
            // (a frame is 1/60 s of the fight's clock whatever the machine does; Unity's cloth runs in the player loop, not in Physics.Simulate)
            Time.captureFramerate = 60;
            Vector3 U(float x, float y, float z) => new Vector3(x, y, -z);
            _shots = new Queue<Shot>(new[]
            {
                new Shot { Name = "camps-wide", At = U(-7f, 1.7f, 4f), To = U(13f, 2.2f, -1f), Fov = 55, Gain = 1, Steps = 360 },
                new Shot { Name = "camps-close", At = U(8f, 1.9f, 3.5f), To = U(13f, 2.6f, 0.5f), Fov = 50, Gain = 1, Steps = 360 },
                new Shot { Name = "camps-west-close", At = U(-8f, 1.6f, -3f), To = U(-13.5f, 2.2f, 0f), Fov = 50, Gain = 1, Steps = 360 },
                new Shot { Name = "camps-gale", At = U(-7f, 1.7f, 4f), To = U(13f, 2.2f, -1f), Fov = 55, Gain = 6, Steps = 600 },
            });
            // the viewer's own camera is the director's; the shots' go after it each frame
            _original = _viewer.AfterCameraPlaced;
            _viewer.AfterCameraPlaced = v =>
            {
                _original?.Invoke(v);
                if (_stage >= 1) { Transform t = v.ViewCamera.transform; t.SetPositionAndRotation(_shot.At, Quaternion.LookRotation(_shot.To - _shot.At, Vector3.up)); v.ViewCamera.fieldOfView = _shot.Fov; }
            };
            return true;
        }

        private static bool Step()
        {
            if (!_costed) { Cost(); return true; }
            if (_stage == 0)
            {
                if (_shots.Count == 0) return false;
                _shot = _shots.Dequeue();
                Cleanup();
                _camps = SengokuCamps.Stand(_viewer.transform, 11, 7, null, _shot.Gain);
                _wind = _camps.GetComponent<CampWind>();
                _wind.Own = true;
                _clock = 0;
                _wait = _shot.Steps;
                _stage = 1;
                return true;
            }
            if (_stage == 1)
            {
                // the cloth runs the shot's frames in the gusts of the fight's own clock (CampWind.Update: Time.timeAsDouble, 1/60 s a frame)
                if (--_wait <= 0) _stage = 2;
                return true;
            }
            if (_stage == 2) { _stage = 3; return true; } // (a frame for the camera to be placed and drawn)
            var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            RenderTexture.active = _target;
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = null;
            string path = Path.Combine(_outDir, _shot.Name + "-look" + _look + "-" + Width + "x" + Height + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            // how far the cloth has gone: the extent of each, to see it has not torn away
            string report = "";
            foreach (Cloth c in _camps.GetComponentsInChildren<Cloth>())
            {
                Vector3[] v = c.vertices;
                Vector3 lo = v[0], hi = v[0];
                bool bad = false;
                foreach (Vector3 p in v) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); bad |= float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z); }
                report += " | " + c.name + " " + lo.ToString("0.00") + ".." + hi.ToString("0.00") + (bad ? " NaN!" : "");
            }
            Debug.Log("[camps] " + path + report);
            _stage = 0;
            return true;
        }

        /// <summary>The cloth's cost: a physics step with the camps standing and without, 300 steps each after a warm-up, and a camera render with and without; milliseconds.</summary>
        private static void Cost()
        {
            // frames a second of the editor's loop with the camps standing and without (the cloth simulated by the player loop, skinned, drawn, its shadows cast), 150 frames each after 30 of warm-up
            switch (_costStage)
            {
                case 0: _camps = null; _costFrame = 0; _costStage = 1; return;
                case 1:
                case 3:
                    if (_costFrame == 30) _costWatch = Stopwatch.StartNew();
                    if (++_costFrame < 180) return;
                    if (_costStage == 1)
                    {
                        _msWithout = _costWatch.Elapsed.TotalMilliseconds / 150;
                        var stand = Stopwatch.StartNew();
                        _camps = SengokuCamps.Stand(_viewer.transform, 11, 7);
                        _standMs = stand.Elapsed.TotalMilliseconds;
                        _costFrame = 0; _costStage = 3;
                        return;
                    }
                    double with = _costWatch.Elapsed.TotalMilliseconds / 150;
                    int cloths = 0, verts = 0, parts = 0;
                    foreach (Cloth c in _camps.GetComponentsInChildren<Cloth>()) { cloths++; verts += c.vertices.Length; }
                    foreach (MeshFilter f in _camps.GetComponentsInChildren<MeshFilter>()) parts += f.sharedMesh.vertexCount;
                    Cleanup();
                    Debug.Log(string.Format("[camps] cost: a frame of the editor's loop {0:0.00} ms without the camps, {1:0.00} ms with them: {2:0.00} ms the camps ({3} cloths, {4} cloth vertices simulated; {5} static vertices in bamboo, rope, cord and loops); stand time {6:0} ms",
                        _msWithout, with, with - _msWithout, cloths, verts, parts, _standMs));
                    _costed = true;
                    return;
            }
        }
        private static int _costStage, _costFrame;
        private static Stopwatch _costWatch;
        private static double _msWithout, _standMs;

        private static void Cleanup() { if (_camps != null) SengokuCamps.Destroy(_camps); _camps = null; }

        private static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            SessionState.SetBool(Flag, false);
            Cleanup();
            global::Hacs.Prefs.EditorArgs.Exit(code);
        }

        private static string Argument(string name)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
