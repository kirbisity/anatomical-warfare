using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// (round 15, review B#9) Close-ups of where a man's head meets his neck, in the showcase's looks (day and night), from his right front:
    ///   Unity -batchmode -projectPath unity -executeMethod Hacs.Viewer.Showcase.Editor.NeckCapture.Capture -captureOut DIR
    ///       [-necks duel:0:150,2v2:1:300 (fight:man:frame, a replay's name or path)] [-looks -1,3 (-1: the fight's own)] [-distance 0.55] [-yaw 35] [-drop 0.14 (m under the head's origin)]
    /// Writes neck-FIGHT-mMAN-lookL.png and logs each man's cast skin, the skin his body is drawn in and how he is drawn. Needs graphics.
    /// </summary>
    public static class NeckCapture
    {
        private const string Defaults = "duel:0:150,duel:1:150,2v2:1:300,2v2:3:300,staff:0:40,staff:1:40,mounted:0:300,sarhu60:0:420";

        public static void Capture()
        {
            string outDir = ShowcaseCapture.Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            Directory.CreateDirectory(outDir);
            ShowcaseDirector director = ShowcaseCapture.OpenScene();
            BattleViewer viewer = director.Viewer;
            int width = ShowcaseCapture.Width, height = ShowcaseCapture.Height;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = width / (float)height;
            float distance = float.Parse(ShowcaseCapture.Argument("-distance") ?? "0.55", System.Globalization.CultureInfo.InvariantCulture);
            float drop = float.Parse(ShowcaseCapture.Argument("-drop") ?? "0.14", System.Globalization.CultureInfo.InvariantCulture);
            float yaw = float.Parse(ShowcaseCapture.Argument("-yaw") ?? "35", System.Globalization.CultureInfo.InvariantCulture);
            var looks = new List<int>();
            foreach (string l in (ShowcaseCapture.Argument("-looks") ?? "-1,3").Split(',')) looks.Add(int.Parse(l));
            var shots = new Queue<(string Fight, int Man, int Frame, int Look)>();
            foreach (string spec in (ShowcaseCapture.Argument("-necks") ?? Defaults).Split(','))
            {
                string[] p = spec.Split(':');
                foreach (int look in looks) shots.Enqueue((p[0], int.Parse(p[1]), int.Parse(p[2]), look));
            }
            string open = null;
            IFrameSource source = null;
            (string Fight, int Man, int Frame, int Look) shot = default;
            int stage = -1;
            ShowcaseCapture.RunPerTick(() =>
            {
                if (stage < 0)
                {
                    if (shots.Count == 0) { viewer.ViewCamera.targetTexture = null; target.Release(); director.End(); return false; }
                    shot = shots.Dequeue();
                    if (open != shot.Fight)
                    {
                        source = RecordedJsFrames.FromFile(FxBench.ReplayPath(shot.Fight));
                        viewer.Open(source);
                        viewer.Playback.Playing = false;
                        open = shot.Fight;
                    }
                    director.SetLook(shot.Look < 0 ? ShowcaseLooks.For(source) : shot.Look);
                    viewer.Playback.SeekFrame(shot.Frame < 0 ? source.FrameCount - 1 : shot.Frame); // (-1: the last)
                    viewer.Rig.Follow = true;
                    viewer.SnapCamera();
                    viewer.DrawFrame();
                    stage = 0;
                    return true;
                }
                if (!viewer.Bodies.HeadFrame(shot.Man, out BoneFrame f)) throw new InvalidOperationException(shot.Fight + " fighter " + shot.Man + " has no lofted body");
                // his right front, a little below his chin: where the head's skin meets the neck's
                var forward = new Vector2((float)f.X.X, (float)f.X.Z);
                viewer.Rig.Follow = false;
                viewer.Rig.Target = new Vector3((float)(f.Origin.X - f.Y.X * drop), (float)(f.Origin.Y - f.Y.Y * drop), (float)(f.Origin.Z - f.Y.Z * drop));
                viewer.Rig.Yaw = Mathf.Atan2(forward.y, forward.x) + Mathf.Deg2Rad * yaw;
                viewer.Rig.Pitch = 0.08f;
                viewer.Rig.Distance = distance;
                viewer.Rig.Zoom = 1f;
                viewer.DrawFrame();
                director.Tick();
                // (a few frames for the probe and the camera's smoothing, as ShowcaseCapture settles)
                if (stage++ < 3) return true;
                viewer.ViewCamera.Render();
                var image = new Texture2D(width, height, TextureFormat.RGB24, false);
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                RenderTexture.active = null;
                string name = "neck-" + Path.GetFileNameWithoutExtension(shot.Fight) + "-m" + shot.Man + "-look" + shot.Look + ".png";
                File.WriteAllBytes(Path.Combine(outDir, name), image.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(image);
                FighterInfo info = source.Fighter(shot.Man);
                FaceCast cast = info.Body?.Face?.Cast;
                Color32 body = Hacs.Viewer.MachineLook.SkinOf(info);
                Debug.Log($"[neck] {name}: {info.Name}, cast skin {(cast != null ? Hex(cast.Tone) : "none")}, body skin {Hex(body)}, info skin {Hex(info.Skin)}, face colour {info.FaceColor:x}, crowd {viewer.Bodies.CrowdMan(shot.Man)}, armour {viewer.Bodies.ArmourOf(shot.Man) != null}, helm '{info.Body?.Face?.HelmKind}'");
                stage = -1;
                return true;
            });
        }

        private static string Hex(Color32 c) => "#" + c.r.ToString("x2") + c.g.ToString("x2") + c.b.ToString("x2");
    }
}
