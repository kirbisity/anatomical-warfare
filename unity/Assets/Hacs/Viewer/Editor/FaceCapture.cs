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
    /// Close-ups of the photo heads (slice G5a), each man's head from the front at about 0.7 m, 1600x900, in the editor with no Game view:
    ///   Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.FaceCapture.Capture -captureOut DIR [-faces duel:1:150,staff:0:40]
    /// (fight:fighter:frame, comma apart; the default is the duel's samurai, the staff monk, a Sarhu man, a crowd man and the others of the pilot fights).
    /// Needs a graphics device (no -nographics). Two editor ticks a shot: the first poses the men, the second puts the camera on the head and renders.
    /// </summary>
    public static class FaceCapture
    {
        private const int Width = 1600, Height = 900;
        private const string Defaults = "duel:1:150,duel:0:150,staff:0:40,staff:1:40,sarhu60:0:420,sarhu60:30:420,sarhu60:5:900,mounted:0:300,2v2:1:300,2v2:3:300";

        public static void Capture()
        {
            string outDir = Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            Directory.CreateDirectory(outDir);
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ViewerSceneBuilder.ScenePath);
            var viewer = UnityEngine.Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no BattleViewer");
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            var shots = new Queue<(string Fight, int Man, int Frame)>();
            foreach (string spec in (Argument("-faces") ?? Defaults).Split(','))
            {
                string[] p = spec.Split(':');
                shots.Enqueue((p[0], int.Parse(p[1]), int.Parse(p[2])));
            }
            string open = null;
            (string Fight, int Man, int Frame)? current = null;
            void Tick()
            {
                try
                {
                    if (current == null)
                    {
                        if (shots.Count == 0) { viewer.ViewCamera.targetTexture = null; target.Release(); EditorApplication.update -= Tick; EditorApplication.Exit(0); return; }
                        var shot = shots.Dequeue();
                        int index = -1;
                        for (int i = 0; i < viewer.ReplayCount; i++) if (viewer.ReplayName(i) == shot.Fight) index = i;
                        if (index < 0) { Debug.LogWarning("[faces] no replay " + shot.Fight); return; }
                        if (open != shot.Fight) { viewer.Open(index); viewer.Playback.Playing = false; open = shot.Fight; }
                        viewer.Playback.SeekFrame(shot.Frame);
                        viewer.Rig.Follow = true;
                        viewer.SnapCamera();
                        viewer.DrawFrame();
                        current = shot;
                        return;
                    }
                    var now = current.Value;
                    current = null;
                    if (!viewer.Bodies.HeadFrame(now.Man, out BoneFrame f)) throw new InvalidOperationException(now.Fight + " fighter " + now.Man + " has no lofted body");
                    // in front of his face: the JS's x is where he looks; the rig's yaw is the angle of the camera's offset from the target in the x-z plane
                    var forward = new Vector2((float)f.X.X, (float)f.X.Z);
                    viewer.Rig.Follow = false;
                    viewer.Rig.Target = new Vector3((float)f.Origin.X, (float)f.Origin.Y - 0.02f, (float)f.Origin.Z);
                    viewer.Rig.Yaw = Mathf.Atan2(forward.y, forward.x) + Mathf.Deg2Rad * float.Parse(Argument("-yaw") ?? "0");
                    viewer.Rig.Pitch = 0.05f;
                    viewer.Rig.Distance = float.Parse(Argument("-distance") ?? "0.7");
                    viewer.Rig.Zoom = 1f;
                    viewer.DrawFrame();
                    viewer.ViewCamera.Render();
                    var image = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    RenderTexture.active = null;
                    FighterInfo info = viewer.Source.Fighter(now.Man);
                    string path = Path.Combine(outDir, "face-" + now.Fight + "-m" + now.Man + "-f" + now.Frame + ".png");
                    File.WriteAllBytes(path, image.EncodeToPNG());
                    FaceRecord face = info.Body?.Face;
                    Debug.Log("[faces] " + path + ": " + info.Name + ", helm '" + face?.HelmKind + "' flags " + face?.HelmFlags + ", face " + (face?.Cast != null ? viewer.Source.Fighter(now.Man).Body.Face.Cast.Face + "" : "none") + ", crowd " + viewer.Bodies.CrowdMan(now.Man) + ", heads drawn " + viewer.Heads?.Instances + " in " + viewer.Heads?.Calls + " calls, helmet pieces " + viewer.Helmets?.Instances + " in " + viewer.Helmets?.Calls + " calls, man draws " + viewer.Helmets?.Draws(viewer.Source, now.Man, viewer.Bodies));
                    UnityEngine.Object.DestroyImmediate(image);
                }
                catch (Exception e)
                {
                    EditorApplication.update -= Tick;
                    Debug.LogError("[faces] " + e);
                    EditorApplication.Exit(1);
                }
            }
            EditorApplication.update += Tick;
        }

        private static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
