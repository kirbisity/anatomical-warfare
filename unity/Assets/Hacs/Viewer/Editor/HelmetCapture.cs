using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer.Editor
{
    /// <summary>
    /// Close captures of the duel's two heads and hips (slice G4-W2): front, side and back of each man, and his hip with the scabbard, at the frames given, 1600x900:
    ///   Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.HelmetCapture.Capture -captureOut DIR
    /// One shot a editor tick (Graphics.DrawMeshInstanced queues until the end of the tick). Needs a graphics device (no -nographics).
    /// </summary>
    public static class HelmetCapture
    {
        private const int Width = 1600, Height = 900;
        private static readonly int[] Frames = { 0, 150, 420, 600 };
        private static readonly string[] Views = { "front", "side", "back", "hip" };

        public static void Capture()
        {
            string outDir = Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            Directory.CreateDirectory(outDir);
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ViewerSceneBuilder.ScenePath);
            var viewer = UnityEngine.Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no BattleViewer in the scene");
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            int duel = -1;
            for (int i = 0; i < viewer.ReplayCount; i++) if (viewer.ReplayName(i) == "duel") duel = i;
            if (duel < 0) throw new InvalidOperationException("no duel replay");
            var shots = new Queue<(int Frame, int Man, string View)>();
            foreach (int frame in Frames) for (int man = 0; man < 2; man++) foreach (string view in Views) shots.Enqueue((frame, man, view));
            bool opened = false;
            void Tick()
            {
                try
                {
                    if (shots.Count == 0)
                    {
                        viewer.ViewCamera.targetTexture = null;
                        target.Release();
                        EditorApplication.update -= Tick;
                        global::Hacs.Prefs.EditorArgs.Exit(0);
                        return;
                    }
                    var (frame, man, view) = shots.Dequeue();
                    if (!opened) { viewer.Open(duel); viewer.Playback.Playing = false; opened = true; }
                    viewer.Playback.SeekFrame(frame);
                    viewer.SnapCamera();
                    viewer.DrawFrame();
                    BoneFrame[] frames = viewer.Bodies.FramesOf(man) ?? throw new InvalidOperationException("man " + man + " is not posed");
                    BoneFrame head = frames[Rig.Head], pelvis = frames[Rig.Pelvis];
                    // JS vectors into Unity's axes: z negated
                    Vector3 J(D3 v) => new Vector3((float)v.X, (float)v.Y, -(float)v.Z);
                    Camera camera = viewer.ViewCamera;
                    Vector3 at, from;
                    if (view == "hip")
                    {
                        at = J(pelvis.Origin);
                        from = at + J(pelvis.Z) * -1.3f + Vector3.up * 0.2f;
                        // the scabbards hang at the hips' sides: look at the left, the knight's dagger on his right
                        from = at + J(pelvis.Z) * (man == 0 ? -1.3f : 1.3f) + Vector3.up * 0.15f;
                    }
                    else
                    {
                        at = J(head.Origin) + J(head.Y) * 0.04f;
                        Vector3 forward = J(head.X), left = J(head.Z);
                        from = at + (view == "front" ? forward : view == "back" ? -forward : left) * 0.8f;
                    }
                    camera.transform.position = from;
                    camera.transform.LookAt(at);
                    camera.fieldOfView = 35f;
                    camera.Render();
                    var shot = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                    RenderTexture.active = target;
                    shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    RenderTexture.active = null;
                    string path = Path.Combine(outDir, "duel-m" + man + "-" + view + "-f" + frame + ".png");
                    File.WriteAllBytes(path, shot.EncodeToPNG());
                    Debug.Log("[helmets] " + path + " (helmet pieces " + viewer.Helmets.Instances + " in " + viewer.Helmets.Calls + " calls)");
                    UnityEngine.Object.DestroyImmediate(shot);
                }
                catch (Exception e)
                {
                    EditorApplication.update -= Tick;
                    Debug.LogError("[helmets] " + e);
                    global::Hacs.Prefs.EditorArgs.Exit(1);
                }
            }
            EditorApplication.update += Tick;
        }

        private static string Argument(string name)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
