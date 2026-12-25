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
    /// Close captures of the duel's two men in their lofted armour (slice G4-W1 wire), front and back, in both looks, at frame 0 (-armourFrames a,b,c for others):
    ///   Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.ArmourCapture.Capture -captureOut DIR
    /// As <see cref="HandsFeetCapture"/>: a shot takes two editor ticks (the first poses the man at the frame, the second places the camera from that pose
    /// and draws). Needs a graphics device (no -nographics); exits by itself.
    /// </summary>
    public static class ArmourCapture
    {
        private const int Width = 1600, Height = 900;

        public static void Capture()
        {
            string outDir = Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            Directory.CreateDirectory(outDir);
            string[] frameArgs = (Argument("-armourFrames") ?? "0").Split(',');
            string fight = Argument("-armourFight") ?? "duel";

            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ViewerSceneBuilder.ScenePath);
            var viewer = UnityEngine.Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no BattleViewer in the scene");
            Shader armour = Shader.Find(BattleViewer.ArmourShader) ?? throw new InvalidOperationException("no Hacs/Armour");
            if (ShaderUtil.ShaderHasError(armour))
            {
                var errors = new System.Text.StringBuilder("Hacs/Armour does not compile:");
                foreach (ShaderMessage message in ShaderUtil.GetShaderMessages(armour)) errors.Append("\n  ").Append(message.platform).Append(" line ").Append(message.line).Append(": ").Append(message.message).Append(' ').Append(message.messageDetails);
                throw new InvalidOperationException(errors.ToString());
            }
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            int catalogue = -1;
            for (int i = 0; i < viewer.ReplayCount; i++) if (viewer.ReplayName(i) == fight) catalogue = i;
            if (catalogue < 0) throw new InvalidOperationException("no replay " + fight);
            viewer.Open(catalogue);
            viewer.Playback.Playing = false;
            viewer.Figures.HandsFeet.Background = false;
            for (int man = 0; man < viewer.Bodies.Posed.FighterCount; man++)
                Debug.Log("[armour] " + fight + "/" + man + ": " + (viewer.Bodies.ArmourOf(man) != null ? "armour, " + viewer.Bodies.ArmourOf(man).Vertices + " vertices" : "bare skin: " + viewer.Bodies.ArmourNote(man)));

            // (look, frame, man, front or back), each two ticks
            var shots = new System.Collections.Generic.Queue<(bool Official, int Frame, int Man, bool Back)>();
            foreach (bool official in new[] { true, false })
                foreach (string f in frameArgs)
                    for (int man = 0; man < viewer.Bodies.Posed.FighterCount; man++)
                        foreach (bool back in new[] { false, true }) shots.Enqueue((official, int.Parse(f), man, back));
            (bool Official, int Frame, int Man, bool Back) now = default;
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
                        if (viewer.Official != now.Official) viewer.Official = now.Official;
                        viewer.AfterCameraPlaced = null;
                        viewer.Playback.SeekFrame(now.Frame);
                        viewer.SnapCamera();
                        viewer.DrawFrame();
                        posed = true;
                        return;
                    }
                    posed = false;
                    viewer.AfterCameraPlaced = v => PlaceOn(v, now.Man, now.Back);
                    viewer.DrawFrame();
                    viewer.ViewCamera.Render();
                    var shot = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                    RenderTexture.active = target;
                    shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    RenderTexture.active = null;
                    string path = Path.Combine(outDir, fight + "-f" + now.Frame + "-man" + now.Man + "-" + (now.Back ? "back" : "front") + "-" + (now.Official ? "official" : "classic") + ".png");
                    File.WriteAllBytes(path, shot.EncodeToPNG());
                    Debug.Log("[armour] " + path + " (" + viewer.Bodies.Instances + " bodies in " + viewer.Bodies.Calls + " calls)");
                    UnityEngine.Object.DestroyImmediate(shot);
                }
                catch (Exception e)
                {
                    EditorApplication.update -= Tick;
                    Debug.LogError("[armour] " + e);
                    global::Hacs.Prefs.EditorArgs.Exit(1);
                }
            }
            EditorApplication.update += Tick;
        }

        /// <summary>The camera on the whole of a man, before him or behind him (his facing as <see cref="HandsFeetCapture"/> takes it: (lHip - rHip) x up).</summary>
        private static void PlaceOn(BattleViewer viewer, int man, bool back)
        {
            FrameBuffer f = viewer.Bodies.Posed;
            Vector3 lHip = f.Particle(man, P.LHip), rHip = f.Particle(man, P.RHip);
            Vector3 face = SimDrawn.Cross(lHip - rHip, Vector3.up);
            face.y = 0;
            face = face.sqrMagnitude > 1e-6f ? face.normalized : Vector3.forward;
            if (back) face = -face;
            Vector3 at = f.Particle(man, P.Pelvis) + Vector3.up * 0.25f;
            Transform camera = viewer.ViewCamera.transform;
            camera.position = at + face * 2.6f + Vector3.up * 0.35f;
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
