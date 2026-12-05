using System;
using System.Diagnostics;
using System.IO;
using Hacs.Viewer.Land;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer.Editor
{
    /// <summary>
    /// Renders the land of the pilot places (slice L2) on its own, in an empty scene, to PNGs, in the editor with a graphics device (no -nographics):
    ///   Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.LandCapture.Capture -captureOut DIR
    /// Phase 1: the air is neutral (a plain sun and sky, no haze, no sky dome, no grass or trees: those are L1 and L3), so the shots show the ground's own colour, its lie, its
    /// near map (the worn track, the sun past the hills), the hills and ridges far out. A shot that comes out one colour fails.
    /// </summary>
    public static class LandCapture
    {
        private const int Width = 1600, Height = 900;

        // place, the fought floor, the camera (JS axes: x, z; height over the ground), where it looks, a name
        private static readonly (string Place, double HalfX, double HalfZ, Vector3 From, Vector3 To, string Name)[] Shots =
        {
            ("field", 40, 24, new Vector3(-30f, 1.7f, 4f), new Vector3(60f, 1.2f, -20f), "field-eye"),
            ("field", 40, 24, new Vector3(0f, 55f, 70f), new Vector3(0f, 0f, 0f), "field-high"),
            ("field", 40, 24, new Vector3(-170f, 3f, 20f), new Vector3(0f, 6f, 0f), "field-track"),
            ("field", 40, 24, new Vector3(0f, 600f, 900f), new Vector3(0f, 0f, 0f), "field-far"),
            ("sarhu", 34.25, 15, new Vector3(-26f, 1.7f, 3f), new Vector3(60f, 4f, -30f), "sarhu-eye"),
            ("sarhu", 34.25, 15, new Vector3(0f, 80f, 120f), new Vector3(0f, 0f, 0f), "sarhu-high"),
        };

        public static void Capture()
        {
            string outDir = Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            Directory.CreateDirectory(outDir);
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Shader shader = Shader.Find("Hacs/Land") ?? throw new InvalidOperationException("shader Hacs/Land is missing");
            if (ShaderUtil.ShaderHasError(shader))
            {
                var errors = new System.Text.StringBuilder("shader Hacs/Land does not compile:");
                foreach (ShaderMessage message in ShaderUtil.GetShaderMessages(shader)) errors.Append("\n  ").Append(message.platform).Append(" line ").Append(message.line).Append(": ").Append(message.message).Append(' ').Append(message.messageDetails);
                throw new InvalidOperationException(errors.ToString());
            }
            var cameraObject = new GameObject("Camera");
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.55f, 0.65f, 0.78f);
            camera.fieldOfView = 40f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 12000f;
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = target;
            camera.aspect = Width / (float)Height;

            bool done = false;
            void Tick()
            {
                if (done) return;
                done = true;
                EditorApplication.update -= Tick;
                try
                {
                    LandView view = null;
                    string current = null;
                    foreach (var shot in Shots)
                    {
                        if (shot.Place != current)
                        {
                            view?.Dispose();
                            var clock = Stopwatch.StartNew();
                            view = new LandView(shot.Place, LieArena.Of(shot.HalfX, shot.HalfZ), shader, null);
                            Debug.Log("[land capture] " + shot.Place + " made in " + clock.ElapsedMilliseconds + " ms");
                            double[] sun = LandView.SunWay(view.Place);
                            // L1 STUB: a plain evening: the place's sun, a warm light and a blue sky (the air state is L1's)
                            LandGlobals.Neutral(new Vector3((float)sun[0], (float)sun[1], -(float)sun[2]), new Color(1.0f, 0.82f, 0.62f), new Color(0.5f, 0.6f, 0.7f), new Color(0.1f, 0.1f, 0.08f));
                            current = shot.Place;
                        }
                        Transform t = camera.transform;
                        // JS axes in, Unity's out (z mirrored); the camera stands on the ground it is over
                        t.position = At(view, shot.From);
                        t.LookAt(At(view, shot.To), Vector3.up);
                        camera.Render();
                        var image = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                        RenderTexture.active = target;
                        image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                        RenderTexture.active = null;
                        Color32[] pixels = image.GetPixels32();
                        bool varied = false;
                        for (int i = 1; i < pixels.Length && !varied; i++) varied = !pixels[i].Equals(pixels[0]);
                        if (!varied) throw new InvalidOperationException("the capture " + shot.Name + " is one colour: nothing was drawn");
                        string path = Path.Combine(outDir, shot.Name + "-" + Width + "x" + Height + ".png");
                        File.WriteAllBytes(path, image.EncodeToPNG());
                        Debug.Log("[land capture] " + path);
                        UnityEngine.Object.DestroyImmediate(image);
                    }
                    view?.Dispose();
                    camera.targetTexture = null;
                    target.Release();
                    EditorApplication.Exit(0);
                }
                catch (Exception e)
                {
                    Debug.LogError("[land capture] " + e);
                    EditorApplication.Exit(1);
                }
            }
            EditorApplication.update += Tick;
        }

        /// <summary>A point of the JS's axes (x, height over the ground, z) as Unity's world point: the ground under it added to the height, z negated.</summary>
        private static Vector3 At(LandView view, Vector3 js) => new Vector3(js.x, (float)view.GroundAt(js.x, js.z) + js.y, -js.z);

        private static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
