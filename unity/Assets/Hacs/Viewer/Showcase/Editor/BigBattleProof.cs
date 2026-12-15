using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// Lane 5, round 11: the player's large-battle proof (PlayerProof's <c>-hacsProof DIR -hacsBattle custom500 [-hacsSeconds n]</c>) run in the batch editor:
    /// the menu scene opened and Play entered, PlayerProof (which reads the same command line) does the rest and writes battle.txt; this quits the editor
    /// when it writes proof.ok or proof.failed, or battle.txt (or after <c>-proofTimeout</c> seconds, 900). A batch editor has no game view, so the cameras that draw to
    /// the screen draw into a <c>-proofSize</c> (1600x900) target instead: the frame times hold the render, as a player's do.
    /// <c>Unity -batchmode -projectPath unity -executeMethod Hacs.Viewer.Showcase.Editor.BigBattleProof.Run -hacsProof DIR -hacsBattle custom500 -hacsSeconds 30 -lookQuality low</c>
    /// </summary>
    [InitializeOnLoad]
    public static class BigBattleProof
    {
        private const string Flag = "hacs.bigbattle.proof", StartedKey = "hacs.bigbattle.proof.started";
        private const string MenuScene = "Assets/Hacs/Menu/Scenes/Menu.unity";
        private static RenderTexture _target;

        static BigBattleProof()
        {
            if (SessionState.GetBool(Flag, false)) { SlowFrameProbe.Configure(); HudShots.Configure(); EditorApplication.update += Tick; }
        }

        public static void Run()
        {
            string dir = ShowcaseCapture.Argument("-hacsProof") ?? throw new ArgumentException("-hacsProof <dir> is required");
            if (ShowcaseCapture.Argument("-hacsBattle") == null) throw new ArgumentException("-hacsBattle <key> is required");
            Directory.CreateDirectory(dir);
            foreach (string old in new[] { "proof.ok", "proof.failed", "battle.txt" }) File.Delete(Path.Combine(dir, old));
            ShaderUtil.allowAsyncCompilation = false;
            // (round 26: -slowProbeDeep, the profiler's deep profile for the call sites under the live watch: times inflated, shares kept)
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-slowProbeDeep") >= 0) UnityEditorInternal.ProfilerDriver.deepProfiling = true;
            EditorSceneManager.OpenScene(MenuScene);
            SessionState.SetBool(Flag, true);
            SessionState.SetFloat(StartedKey, (float)EditorApplication.timeSinceStartup);
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            try
            {
                string dir = ShowcaseCapture.Argument("-hacsProof");
                double timeout = double.Parse(ShowcaseCapture.Argument("-proofTimeout") ?? "900", System.Globalization.CultureInfo.InvariantCulture);
                if (EditorApplication.timeSinceStartup - SessionState.GetFloat(StartedKey, 0f) > timeout) { Debug.LogError("[bigproof] timed out"); Finish(1); return; }
                if (!Application.isPlaying) return;
                Aim();
                Stills(dir);
                SlowFrameProbe.Tick();
                // (round 31, -hudShots DIR: the HUD's and the menu's stills; the proof's end waits for them, and they end it)
                if (HudShots.On) { HudShots.Tick(_target); if (HudShots.Done) Finish(0); return; }
                if (File.Exists(Path.Combine(dir, "proof.ok"))) Finish(0);
                else if (File.Exists(Path.Combine(dir, "proof.failed"))) Finish(1);
                // (the proof's last still waits for the end of a frame a batch editor never draws to a screen: battle.txt written 10 s ago is the end)
                else if (File.Exists(Path.Combine(dir, "battle.txt")) && (DateTime.Now - File.GetLastWriteTime(Path.Combine(dir, "battle.txt"))).TotalSeconds > 10) Finish(0);
            }
            catch (Exception e)
            {
                Debug.LogError("[bigproof] " + e);
                Finish(1);
            }
        }

        /// <summary>Every camera that draws to the screen draws into the target (a new camera of the live scene's is taken up as it comes).</summary>
        private static void Aim()
        {
            if (_target == null)
            {
                string[] size = (ShowcaseCapture.Argument("-proofSize") ?? "1600x900").Split('x');
                _target = new RenderTexture(int.Parse(size[0]), int.Parse(size[1]), 24) { name = "big battle proof target" };
            }
            foreach (Camera camera in Camera.allCameras)
                if (camera.targetTexture == null && camera.cameraType == CameraType.Game
                    && (!camera.TryGetComponent(out UnityEngine.Rendering.Universal.UniversalAdditionalCameraData data) || data.renderType == UnityEngine.Rendering.Universal.CameraRenderType.Base))
                    camera.targetTexture = _target;
        }

        // ---- (mac/crowdlooks) -proofStills 20,34: the target saved as a jpg so many seconds after the battle opened, with a line a man of how he is drawn
        private static double _opened = -1;
        private static int _still;

        private static void Stills(string dir)
        {
            string asked = ShowcaseCapture.Argument("-proofStills");
            if (asked == null || _target == null) return;
            var watch = UnityEngine.Object.FindAnyObjectByType<Hacs.Viewer.LiveWatch>();
            BattleViewer viewer = watch != null ? watch.Viewer : null;
            if (viewer == null || viewer.Source == null || viewer.Bodies == null) return;
            if (_opened < 0) _opened = EditorApplication.timeSinceStartup;
            string[] at = asked.Split(',');
            if (_still >= at.Length) return;
            double due = double.Parse(at[_still], System.Globalization.CultureInfo.InvariantCulture);
            if (EditorApplication.timeSinceStartup - _opened < due) return;
            string name = "still-" + at[_still].Trim() + "s";
            _still++;
            RenderTexture was = RenderTexture.active;
            RenderTexture.active = _target;
            var picture = new Texture2D(_target.width, _target.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
            picture.Apply();
            RenderTexture.active = was;
            File.WriteAllBytes(Path.Combine(dir, name + ".jpg"), picture.EncodeToJPG(90));
            UnityEngine.Object.DestroyImmediate(picture);
            File.WriteAllText(Path.Combine(dir, name + ".men.txt"), CrowdLog(viewer));
            Debug.Log("[bigproof] still " + name);
        }

        /// <summary>Each man: his side, distance, whether he is a crowd man, how he was drawn (culled, far, tiny, near), whether he wears his lofted dress, and his outfit.</summary>
        private static string CrowdLog(BattleViewer viewer)
        {
            var o = new System.Text.StringBuilder();
            IFrameSource source = viewer.Source;
            BodyRenderer bodies = viewer.Bodies;
            Vector3 eye = viewer.ViewCamera != null ? viewer.ViewCamera.transform.position : Vector3.zero;
            FrameBuffer frame = viewer.Drawn;
            o.Append(bodies.CrowdDressSummary()).Append('\n');
            var watch = UnityEngine.Object.FindAnyObjectByType<Hacs.Viewer.LiveWatch>();
            if (watch != null && watch.Sim is CSharpSim cs) lock (cs.Census) if (cs.Census.Count > 0) o.Append("sim census (the AI's detail tiers; the viewer does not read them): ").Append(cs.Census[cs.Census.Count - 1]).Append('\n');
            o.Append("man\tname\tcorner\tdist_m\tcrowd\tdrawn\tdressed\tnote\toutfit\n");
            var rows = new System.Collections.Generic.List<(double, string)>();
            for (int i = 0; i < source.FighterCount; i++)
            {
                FighterInfo info = source.Fighter(i);
                double d = frame != null ? (frame.Particle(i, Hacs.Sim.P.Pelvis) - eye).magnitude : -1;
                string drawn = !bodies.Lofted(i) ? "figure" : bodies.Culled(i) ? "culled" : bodies.DrawsTiny(i) ? "tiny" : bodies.Far(i) ? "far" : "near";
                bool dressed = bodies.ArmourOf(i) != null || bodies.CrowdDressOf(i);
                rows.Add((d, i + "\t" + info.Name + "\t" + info.Corner + "\t" + d.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "\t" + bodies.CrowdMan(i) + "\t" + drawn + "\t" + dressed
                    + "\t" + (bodies.ArmourNote(i) ?? "") + "\t" + (info.Dress != null ? info.Dress.Kind + "/" + info.Dress.Design + "/" + info.Dress.Faction : "none")));
            }
            rows.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            foreach ((double, string) r in rows) o.Append(r.Item2).Append('\n');
            return o.ToString();
        }

        private static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            SessionState.EraseBool(Flag);
            SlowFrameProbe.Finish();
            if (_target != null) { _target.Release(); _target = null; }
            EditorApplication.Exit(code);
        }
    }
}
