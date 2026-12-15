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
