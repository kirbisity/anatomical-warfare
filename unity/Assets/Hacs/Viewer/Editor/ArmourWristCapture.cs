using System;
using System.IO;
using Hacs.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer.Editor
{
    /// <summary>
    /// Close captures of a man's hands in his armour (slice G4-W1d, the skin at the wrists and the gauntlets' cuffs), from the front and from the side,
    /// of the duel's -wristMan (0) at frame -wristFrame (0), in the official look:
    ///   Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.ArmourWristCapture.Capture -captureOut DIR
    /// Two editor ticks a shot, as <see cref="ArmourCapture"/>.
    /// </summary>
    public static class ArmourWristCapture
    {
        private const int Width = 1200, Height = 900;

        public static void Capture()
        {
            string outDir = Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            Directory.CreateDirectory(outDir);
            int man = int.Parse(Argument("-wristMan") ?? "0"), frame = int.Parse(Argument("-wristFrame") ?? "0");
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ViewerSceneBuilder.ScenePath);
            var viewer = UnityEngine.Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no BattleViewer in the scene");
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            int catalogue = -1;
            for (int i = 0; i < viewer.ReplayCount; i++) if (viewer.ReplayName(i) == "duel") catalogue = i;
            viewer.Open(catalogue);
            viewer.Playback.Playing = false;
            viewer.Figures.HandsFeet.Background = false;
            var shots = new System.Collections.Generic.Queue<(int Hand, int Side)>();
            foreach (int hand in new[] { P.LHand, P.RHand }) foreach (int side in new[] { 0, 1, 2 }) shots.Enqueue((hand, side));
            (int Hand, int Side) now = default;
            bool posed = false;
            void Tick()
            {
                try
                {
                    if (!posed)
                    {
                        if (shots.Count == 0)
                        {
                            viewer.ViewCamera.targetTexture = null;
                            target.Release();
                            EditorApplication.update -= Tick;
                            global::Hacs.Prefs.EditorArgs.Exit(0);
                            return;
                        }
                        now = shots.Dequeue();
                        viewer.AfterCameraPlaced = null;
                        viewer.Playback.SeekFrame(frame);
                        viewer.SnapCamera();
                        viewer.DrawFrame();
                        posed = true;
                        return;
                    }
                    posed = false;
                    viewer.AfterCameraPlaced = v => PlaceOn(v, man, now.Hand, now.Side);
                    viewer.DrawFrame();
                    viewer.ViewCamera.Render();
                    var shot = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                    RenderTexture.active = target;
                    shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    RenderTexture.active = null;
                    string path = Path.Combine(outDir, "wrist-man" + man + "-" + (now.Hand == P.LHand ? "L" : "R") + "-" + now.Side + "" + ".png");
                    File.WriteAllBytes(path, shot.EncodeToPNG());
                    Debug.Log("[wrist] " + path);
                    UnityEngine.Object.DestroyImmediate(shot);
                }
                catch (Exception e)
                {
                    EditorApplication.update -= Tick;
                    Debug.LogError("[wrist] " + e);
                    global::Hacs.Prefs.EditorArgs.Exit(1);
                }
            }
            EditorApplication.update += Tick;
        }

        private static void PlaceOn(BattleViewer viewer, int man, int hand, int side)
        {
            FrameBuffer f = viewer.Bodies.Posed;
            Vector3 lHip = f.Particle(man, P.LHip), rHip = f.Particle(man, P.RHip);
            Vector3 face = SimDrawn.Cross(lHip - rHip, Vector3.up);
            face.y = 0;
            face = face.sqrMagnitude > 1e-6f ? face.normalized : Vector3.forward;
            Vector3 at = f.Particle(man, hand);
            Vector3 elbow = f.Particle(man, hand == P.LHand ? P.LElbow : P.RElbow);
            at = Vector3.Lerp(at, elbow, 0.2f);
            Vector3 way = side == 0 ? face : side == 1 ? Vector3.Cross(face, Vector3.up) : -face;
            Transform camera = viewer.ViewCamera.transform;
            camera.position = at + way * 0.55f + Vector3.up * 0.1f;
            camera.LookAt(at);
        }

        private static string Argument(string name)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
