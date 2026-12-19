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
    /// Renders the horses of the `mounted` fight close up (slice G7), to PNGs, in the editor with a graphics device (no -nographics):
    ///   Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.HorseCapture.Capture -captureOut DIR
    /// A shot a tick (Graphics.DrawMeshInstanced queues until the end of the tick); the camera is put by the shot, a few metres from the rider's horse, side on and
    /// three quarters from the front; a shot that comes out one colour fails.
    /// </summary>
    public static class HorseCapture
    {
        private const int Width = 1600, Height = 900;

        // frame, which fighter's horse, the camera's bearing from the horse (radians about it, 0 behind its left side), distance (m), height over the horse's middle
        private static readonly (int Frame, int Fighter, float Bearing, float Distance, float Height, string Name)[] Shots =
        {
            (0, 0, 1.57f, 4.2f, 0.4f, "side"),
            (0, 1, 0.6f, 3.6f, 0.5f, "three-quarter"),
            (120, 0, 1.57f, 4.5f, 0.4f, "walk"),
            (300, 1, 1.0f, 4.5f, 0.5f, "trot"),
            (520, 0, 1.57f, 6.0f, 0.8f, "gallop"),
            (800, 1, 2.2f, 5.0f, 0.6f, "late"),
        };

        public static void Capture()
        {
            string outDir = Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            Directory.CreateDirectory(outDir);
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ViewerSceneBuilder.ScenePath);
            var viewer = UnityEngine.Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no BattleViewer in " + ViewerSceneBuilder.ScenePath);
            Shader shader = Shader.Find(BattleViewer.HorseShader) ?? throw new InvalidOperationException("shader " + BattleViewer.HorseShader + " is missing");
            if (ShaderUtil.ShaderHasError(shader))
            {
                var errors = new System.Text.StringBuilder("shader " + BattleViewer.HorseShader + " does not compile:");
                foreach (ShaderMessage message in ShaderUtil.GetShaderMessages(shader)) errors.Append("\n  ").Append(message.platform).Append(" line ").Append(message.line).Append(": ").Append(message.message).Append(' ').Append(message.messageDetails);
                throw new InvalidOperationException(errors.ToString());
            }
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            int mounted = -1;
            for (int i = 0; i < viewer.ReplayCount; i++) if (viewer.ReplayName(i) == "mounted") mounted = i;
            if (mounted < 0) throw new InvalidOperationException("no mounted replay");
            var queue = new Queue<(int Frame, int Fighter, float Bearing, float Distance, float Height, string Name)>(Shots);
            bool opened = false;
            void Tick()
            {
                try
                {
                    if (queue.Count == 0)
                    {
                        viewer.ViewCamera.targetTexture = null;
                        target.Release();
                        EditorApplication.update -= Tick;
                        global::Hacs.Prefs.EditorArgs.Exit(0);
                        return;
                    }
                    var shot = queue.Dequeue();
                    if (!opened) { viewer.Open(mounted); viewer.Playback.Playing = false; opened = true; }
                    viewer.Playback.SeekFrame(shot.Frame);
                    viewer.SnapCamera();
                    viewer.DrawFrame();
                    // the camera on the horse: its barrel's middle is the trunk capsule's middle, or the rider's pelvis
                    Vector3 middle = viewer.Drawn.Particle(shot.Fighter, Hacs.Sim.P.Pelvis) + Vector3.down * 0.5f;
                    Vector3 yawDir = Vector3.right;
                    Transform t = viewer.ViewCamera.transform;
                    t.position = middle + new Vector3(Mathf.Cos(shot.Bearing), 0, Mathf.Sin(shot.Bearing)) * shot.Distance + Vector3.up * shot.Height;
                    t.LookAt(middle, Vector3.up);
                    viewer.ViewCamera.Render();
                    var image = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    RenderTexture.active = null;
                    Color32[] pixels = image.GetPixels32();
                    bool varied = false;
                    for (int i = 1; i < pixels.Length && !varied; i++) varied = !pixels[i].Equals(pixels[0]);
                    if (!varied) throw new InvalidOperationException("the capture is one colour: nothing was drawn");
                    string path = Path.Combine(outDir, "mounted-" + shot.Name + "-f" + shot.Frame + "-" + Width + "x" + Height + ".png");
                    File.WriteAllBytes(path, image.EncodeToPNG());
                    Debug.Log("[horse capture] " + path + " (" + viewer.Horses.Instances + " horses in " + viewer.Horses.Calls + " calls, " + viewer.Horses.LookCount + " looks)");
                    UnityEngine.Object.DestroyImmediate(image);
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

        private static string Argument(string name)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
