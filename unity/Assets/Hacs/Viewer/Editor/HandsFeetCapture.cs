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
    /// Close captures of the duel's two men's hands and feet (slice G4-W3), at frames 0, 150 and 420 (and -handsFrames a,b,c to name others):
    ///   Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.HandsFeetCapture.Capture -captureOut DIR
    /// A shot takes two editor ticks (the first poses the man at the frame, the second places the camera on his hands or feet from that pose and draws),
    /// because the camera is placed from where the man was posed. Needs a graphics device (no -nographics); exits by itself.
    /// </summary>
    public static class HandsFeetCapture
    {
        private const int Width = 1600, Height = 900;

        public static void Capture()
        {
            string outDir = Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            Directory.CreateDirectory(outDir);
            string[] frameArgs = (Argument("-handsFrames") ?? "0,150,420").Split(',');
            var frames = new int[frameArgs.Length];
            for (int i = 0; i < frames.Length; i++) frames[i] = int.Parse(frameArgs[i]);
            string fight = Argument("-handsFight") ?? "duel";

            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ViewerSceneBuilder.ScenePath);
            var viewer = UnityEngine.Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no BattleViewer in the scene");
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            int catalogue = -1;
            for (int i = 0; i < viewer.ReplayCount; i++) if (viewer.ReplayName(i) == fight) catalogue = i;
            if (catalogue < 0) throw new InvalidOperationException("no replay " + fight);
            viewer.Open(catalogue);
            viewer.Playback.Playing = false;
            viewer.Figures.HandsFeet.Background = false;

            // (frame, man, what: 0 both hands, 1 both feet, 2 the whole man), each two ticks
            var shots = new System.Collections.Generic.Queue<(int Frame, int Man, int What)>();
            foreach (int frame in frames)
                for (int man = 0; man < viewer.Bodies.Posed.FighterCount; man++)
                    for (int what = 0; what < 3; what++) shots.Enqueue((frame, man, what));
            (int Frame, int Man, int What) now = default;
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
                        viewer.Playback.SeekFrame(now.Frame);
                        viewer.SnapCamera();
                        viewer.DrawFrame();
                        posed = true;
                        return;
                    }
                    posed = false;
                    viewer.AfterCameraPlaced = v => PlaceOn(v, now.Man, now.What);
                    viewer.DrawFrame();
                    viewer.ViewCamera.Render();
                    var shot = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                    RenderTexture.active = target;
                    shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    RenderTexture.active = null;
                    string path = Path.Combine(outDir, fight + "-f" + now.Frame + "-man" + now.Man + "-" + new[] { "hands", "feet", "whole" }[now.What] + ".png");
                    File.WriteAllBytes(path, shot.EncodeToPNG());
                    Debug.Log("[handsfeet] " + path + " (" + viewer.Figures.HandsFeet.Instances + " hand and foot meshes, " + viewer.Figures.HandsFeet.Cached + " kept)");
                    UnityEngine.Object.DestroyImmediate(shot);
                }
                catch (Exception e)
                {
                    EditorApplication.update -= Tick;
                    Debug.LogError("[handsfeet] " + e);
                    global::Hacs.Prefs.EditorArgs.Exit(1);
                }
            }
            EditorApplication.update += Tick;
        }

        /// <summary>The camera on a man's hands or feet (or all of him), from the front: where he faces is up x (left hip - right hip) of the JS body, in Unity axes (lHip - rHip) x up.</summary>
        private static void PlaceOn(BattleViewer viewer, int man, int what)
        {
            FrameBuffer f = viewer.Bodies.Posed;
            Vector3 lHip = f.Particle(man, P.LHip), rHip = f.Particle(man, P.RHip);
            Vector3 face = SimDrawn.Cross(lHip - rHip, Vector3.up);
            face.y = 0;
            face = face.sqrMagnitude > 1e-6f ? face.normalized : Vector3.forward;
            Vector3 at, from;
            if (what == 0)
            {
                at = (f.Particle(man, P.LHand) + f.Particle(man, P.RHand)) * 0.5f;
                from = at + face * 0.75f + Vector3.up * 0.25f;
            }
            else if (what == 1)
            {
                at = (f.Particle(man, P.LFoot) + f.Particle(man, P.RFoot)) * 0.5f + Vector3.up * 0.05f;
                from = at + (face + Vector3.Cross(Vector3.up, face) * 0.7f).normalized * 0.95f + Vector3.up * 0.35f;
            }
            else
            {
                at = f.Particle(man, P.Pelvis);
                from = at + face * 3.4f + Vector3.up * 0.6f;
            }
            Transform camera = viewer.ViewCamera.transform;
            camera.position = from;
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
