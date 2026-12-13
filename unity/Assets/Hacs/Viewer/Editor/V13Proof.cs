using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer.Editor
{
    /// <summary>
    /// (v13 proof) The mounted pilot fight's rider from the side, his horse with its stirrups and then remade without them (HorseInfo.Stirrups false, through
    /// <see cref="FighterRebuilder.RebuildFighter"/>, the v14 rebuild path):
    ///   Unity -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.V13Proof.Stirrups -captureOut DIR [-man 0] [-frame 300]
    /// Needs graphics (no -nographics). Writes stirrups-with.png and stirrups-without.png.
    /// </summary>
    public static class V13Proof
    {
        private const int Width = 1200, Height = 900;

        public static void Stirrups()
        {
            string outDir = Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            int man = int.Parse(Argument("-man") ?? "0"), frame = int.Parse(Argument("-frame") ?? "300");
            Directory.CreateDirectory(outDir);
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ViewerSceneBuilder.ScenePath);
            var viewer = UnityEngine.Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no BattleViewer");
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            int tick = 0;
            void Shoot(string name)
            {
                if (!viewer.Bodies.HeadFrame(man, out BoneFrame f)) throw new InvalidOperationException("fighter " + man + " has no lofted body");
                var forward = new Vector2((float)f.X.X, (float)f.X.Z);
                viewer.Rig.Follow = false;
                viewer.Rig.Target = new Vector3((float)f.Origin.X, (float)f.Origin.Y - 1.2f, (float)f.Origin.Z);
                // from his left side, a little ahead
                viewer.Rig.Yaw = Mathf.Atan2(forward.y, forward.x) + Mathf.Deg2Rad * float.Parse(Argument("-yaw") ?? "70");
                viewer.Rig.Pitch = 0.12f;
                viewer.Rig.Distance = float.Parse(Argument("-distance") ?? "2.6");
                viewer.Rig.Zoom = 1f;
                viewer.DrawFrame();
                viewer.ViewCamera.Render();
                var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                RenderTexture.active = null;
                string path = Path.Combine(outDir, name + ".png");
                File.WriteAllBytes(path, image.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(image);
                Debug.Log("[v13proof] " + path + ": " + viewer.Source.Fighter(man).Name + ", stirrups " + viewer.Source.Fighter(man).Horse?.Stirrups);
            }
            void Tick()
            {
                try
                {
                    switch (tick++)
                    {
                        case 0:
                            int index = -1;
                            for (int i = 0; i < viewer.ReplayCount; i++) if (viewer.ReplayName(i) == "mounted") index = i;
                            if (index < 0) throw new InvalidOperationException("no mounted replay");
                            viewer.Open(index);
                            viewer.Playback.Playing = false;
                            viewer.Playback.SeekFrame(frame);
                            viewer.Rig.Follow = true;
                            viewer.SnapCamera();
                            viewer.DrawFrame();
                            return;
                        case 1:
                            Shoot("stirrups-with");
                            for (int i = 0; i < viewer.Source.FighterCount; i++)
                                if (viewer.Source.Fighter(i).Horse != null) viewer.Source.Fighter(i).Horse.Stirrups = false;
                            viewer.Rebuilder.RebuildFighter(viewer.Source, man);
                            viewer.DrawFrame();
                            return;
                        case 2:
                            viewer.DrawFrame();
                            return;
                        default:
                            Shoot("stirrups-without");
                            EditorApplication.update -= Tick;
                            viewer.ViewCamera.targetTexture = null;
                            target.Release();
                            EditorApplication.Exit(0);
                            return;
                    }
                }
                catch (Exception e)
                {
                    EditorApplication.update -= Tick;
                    Debug.LogError("[v13proof] " + e);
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
