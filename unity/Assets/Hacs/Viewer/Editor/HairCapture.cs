using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Hacs.Sim;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer.Editor
{
    /// <summary>
    /// Lane hair's tools in the live editor (<c>unity command script eval</c>): a survey of the hair every replay's men carry (<see cref="Survey"/>), and battle
    /// shots of men's heads, 3/4 from the front at a close and a game distance, with the hair cards on and off (<see cref="Shots"/>).
    /// </summary>
    public static class HairCapture
    {
        private static BattleViewer Viewer()
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ViewerSceneBuilder.ScenePath);
            return UnityEngine.Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no BattleViewer");
        }

        /// <summary>Every replay's men: style, facial hair, length, scalp, headgear and its flags, drawn in full or in a crowd; counts by style into <paramref name="outPath"/>.</summary>
        public static string Survey(string outPath)
        {
            BattleViewer viewer = Viewer();
            var rows = new StringBuilder("replay\tman\tname\tfemale\tcrowd\tstyle\tfacialHair\tlength\tscalp\tstubble\thelm\tflags\thairColour\n");
            var counts = new Dictionary<string, int>();
            for (int r = 0; r < viewer.ReplayCount; r++)
            {
                viewer.Open(r);
                IFrameSource source = viewer.Source;
                for (int i = 0; i < source.FighterCount; i++)
                {
                    FighterInfo info = source.Fighter(i);
                    FaceRecord face = info.Body?.Face;
                    if (face?.Cast == null) continue;
                    FaceCast c = face.Cast;
                    bool crowd = viewer.Bodies.CrowdMan(i);
                    rows.Append(viewer.ReplayName(r)).Append('\t').Append(i).Append('\t').Append(info.Name).Append('\t').Append(info.Body.Has(BodyRecord.Female) ? 1 : 0).Append('\t')
                        .Append(crowd ? 1 : 0).Append('\t').Append(c.HairStyle).Append('\t').Append(c.FacialHair).Append('\t').Append(c.HairLength).Append('\t').Append(c.HairScalp).Append('\t')
                        .Append(c.HairStubble).Append('\t').Append(face.HelmKind).Append('\t').Append(face.HelmFlags).Append('\t').Append(ColorUtility.ToHtmlStringRGB(c.Paint)).Append('\n');
                    string key = c.HairStyle + " | " + c.FacialHair + " | " + (string.IsNullOrEmpty(face.HelmKind) ? "-" : HairCards.HelmOf(face).ToString());
                    counts[key] = counts.TryGetValue(key, out int n) ? n + 1 : 1;
                }
            }
            File.WriteAllText(outPath, rows.ToString());
            string summary = string.Join("\n", counts.OrderByDescending(p => p.Value).Select(p => p.Value + "\t" + p.Key));
            File.WriteAllText(Path.ChangeExtension(outPath, ".counts.txt"), summary);
            return summary;
        }

        /// <summary>
        /// Battle shots: for each "fight:man:frame" the man's head 3/4 from his front at 1.2 m and at 4 m (in the pixels a 1080-row screen at the game's
        /// 40 degrees gives), hair on and off: <paramref name="outDir"/>/&lt;fight&gt;-&lt;man&gt;-&lt;view&gt;-&lt;on|off&gt;.png.
        /// </summary>
        public static string Shots(string outDir, string specs)
        {
            Directory.CreateDirectory(outDir);
            BattleViewer viewer = Viewer();
            Camera camera = viewer.ViewCamera;
            const int W = 900, H = 900;
            var target = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            camera.targetTexture = target;
            camera.aspect = 1;
            float fov = camera.fieldOfView;
            var log = new StringBuilder();
            string open = null;
            foreach (string spec in specs.Split(','))
            {
                string[] p = spec.Split(':');
                int index = -1;
                for (int i = 0; i < viewer.ReplayCount; i++) if (viewer.ReplayName(i) == p[0]) index = i;
                // (pass 4: a flagship duel not in the viewer's list, duel-colosseum, opened from its replay file)
                string file = "Assets/Hacs/Viewer/Replays/" + p[0] + ".bytes";
                TextAsset bytes = index < 0 ? AssetDatabase.LoadAssetAtPath<TextAsset>(file) : null;
                if (index < 0 && bytes == null) { log.Append("no replay ").Append(p[0]).Append('\n'); continue; }
                if (open != p[0])
                {
                    if (index >= 0) viewer.Open(index); else viewer.Open(RecordedJsFrames.FromBytes(bytes.bytes));
                    viewer.Playback.Playing = false;
                    open = p[0];
                }
                int man = int.Parse(p[1]);
                // ("fight:man:frame:bare": his helmet taken off, his head and hair built as a bare head's)
                bool bare = p.Length > 3 && p[3] == "bare";
                FaceRecord record = viewer.Source.Fighter(man).Body?.Face;
                string kind = record?.HelmKind;
                int flags = record?.HelmFlags ?? 0;
                if (bare && record != null)
                {
                    record.HelmKind = "";
                    record.HelmFlags = 0;
                    viewer.Heads.Build(viewer.Source, viewer.Bodies);
                    if (viewer.Helmets != null) viewer.Helmets.Hidden = true;
                }
                viewer.Playback.SeekFrame(int.Parse(p[2]));
                viewer.DrawFrame();
                if (!viewer.Bodies.HeadFrame(man, out BoneFrame f)) { log.Append("no head ").Append(spec).Append('\n'); continue; }
                var head = new Vector3((float)f.Origin.X, (float)f.Origin.Y, (float)Hacs.Sim.SimSpace.Z(f.Origin.Z));
                var front = new Vector3((float)f.X.X, 0, (float)Hacs.Sim.SimSpace.Z(f.X.Z)).normalized;
                FaceRecord face = viewer.Source.Fighter(man).Body?.Face;
                log.Append(spec).Append(": ").Append(viewer.Source.Fighter(man).Name).Append(", ").Append(face?.Cast?.HairStyle).Append(' ').Append(face?.Cast?.FacialHair)
                    .Append(", helm '").Append(face?.HelmKind).Append("' ").Append(HairCards.HelmOf(face)).Append(", crowd ").Append(viewer.Bodies.CrowdMan(man)).Append('\n');
                foreach ((string view, float distance, float yaw) in new[] { ("near", 1.1f, 40f), ("back", 1.3f, 150f), ("game", 4f, 30f), ("track", 6.5f, 90f), ("track34", 6.5f, 35f) })
                {
                    foreach (bool on in new[] { false, true })
                    {
                        HeadRenderer.HairCardsOn = on;
                        // (pass 4: "track", "track34": the showcase's Tracking shot, 6.5 m off in its 38 degree lens, his head given the pixels a 1080-row screen gives it)
                        camera.fieldOfView = view == "game" ? 2f * Mathf.Atan(Mathf.Tan(20f * Mathf.Deg2Rad) * H / 1080f) * Mathf.Rad2Deg
                            : view.StartsWith("track") ? 2f * Mathf.Atan(Mathf.Tan(19f * Mathf.Deg2Rad) * H / 1080f) * Mathf.Rad2Deg : 30f;
                        Vector3 look = Quaternion.AngleAxis(yaw, Vector3.up) * front;
                        void Place(BattleViewer v)
                        {
                            camera.transform.position = head + look * distance + Vector3.up * 0.08f;
                            camera.transform.rotation = Quaternion.LookRotation(head - camera.transform.position + Vector3.down * 0.05f, Vector3.up);
                        }
                        // (the shot's camera set where the rig would put it, so the heads' and the hair's levels are chosen for it)
                        viewer.AfterCameraPlaced += Place;
                        viewer.DrawFrame();
                        viewer.AfterCameraPlaced -= Place;
                        camera.Render();
                        var image = new Texture2D(W, H, TextureFormat.RGB24, false);
                        RenderTexture.active = target;
                        image.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                        RenderTexture.active = null;
                        File.WriteAllBytes(Path.Combine(outDir, p[0] + "-" + man + (bare ? "-bare" : "") + "-" + view + "-" + (on ? "on" : "off") + ".png"), image.EncodeToPNG());
                        UnityEngine.Object.DestroyImmediate(image);
                    }
                }
                if (bare && record != null)
                {
                    record.HelmKind = kind;
                    record.HelmFlags = flags;
                    viewer.Heads.Build(viewer.Source, viewer.Bodies);
                    if (viewer.Helmets != null) viewer.Helmets.Hidden = false;
                }
                log.Append("  hair calls ").Append(viewer.Heads?.HairCalls).Append(", triangles ").Append(viewer.Heads?.HairTriangles).Append('\n');
            }
            HeadRenderer.HairCardsOn = true;
            camera.targetTexture = null;
            camera.fieldOfView = fov;
            target.Release();
            File.WriteAllText(Path.Combine(outDir, "shots.txt"), log.ToString());
            return log.ToString();
        }
    }
}
