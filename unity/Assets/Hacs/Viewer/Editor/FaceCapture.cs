using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Hacs.Sim;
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
                        if (shots.Count == 0) { viewer.ViewCamera.targetTexture = null; target.Release(); EditorApplication.update -= Tick; global::Hacs.Prefs.EditorArgs.Exit(0); return; }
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
                    global::Hacs.Prefs.EditorArgs.Exit(1);
                }
            }
            EditorApplication.update += Tick;
        }

        private const int CellWidth = 600, CellHeight = 750;

        /// <summary>
        /// The face contact sheets (lane 2): studio heads (<see cref="FaceStudio"/>), each built as a man drawn in full is, under the lit place of a pilot fight,
        /// close up, front and three-quarter. Writes cells/*.png, their labels (*.txt) and cells.tsv (file, group) for a sheet maker:
        ///   Unity -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.FaceCapture.Sheets -captureOut DIR [-sheets neutral,expressions] [-place duel]
        /// The key light comes 35 degrees off the face's front on its right; the three-quarter view turns the camera 40 degrees to its left (the shadow side).
        /// </summary>
        public static void Sheets() =>
            SheetsTo(Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required"), Argument("-sheets") ?? "neutral,expressions", Argument("-place") ?? "duel", true);

        /// <summary>The sheets into <paramref name="outDir"/>; <paramref name="exit"/> false for an editor left open (the live loop: <c>unity command script eval</c>).</summary>
        private static bool _wet;

        public static void SheetsTo(string outDir, string wanted, string place, bool exit)
        {
            _wet = wanted.Contains("wet=on");
            string cells = Path.Combine(outDir, "cells");
            Directory.CreateDirectory(cells);
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ViewerSceneBuilder.ScenePath);
            var viewer = UnityEngine.Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no BattleViewer");
            int ticks = 0;
            void Tick()
            {
                try
                {
                    if (ticks++ == 0)
                    {
                        int index = -1;
                        for (int i = 0; i < viewer.ReplayCount; i++) if (viewer.ReplayName(i) == place) index = i;
                        if (index < 0) throw new InvalidOperationException("no replay " + place);
                        viewer.Open(index);
                        viewer.Playback.Playing = false;
                        viewer.Playback.SeekFrame(0);
                        viewer.DrawFrame();
                        return;
                    }
                    EditorApplication.update -= Tick;
                    RenderSheets(viewer, cells, outDir, wanted);
                    if (exit) global::Hacs.Prefs.EditorArgs.Exit(0);
                }
                catch (Exception e)
                {
                    EditorApplication.update -= Tick;
                    Debug.LogError("[facesheets] " + e);
                    if (exit) global::Hacs.Prefs.EditorArgs.Exit(1);
                }
            }
            EditorApplication.update += Tick;
        }

        private static void RenderSheets(BattleViewer viewer, string cells, string outDir, string wanted)
        {
            HeadRenderer heads = viewer.Heads ?? throw new InvalidOperationException("the viewer draws no photo heads");
            FaceData data = FaceData.Shared();
            Dictionary<string, (Color32 Skin, Color32 Hair)> manifest = Manifest();
            // (one head size whatever the place's first man: day and night sheets at the same scale)
            double radius = StudioRadius;
            Camera camera = viewer.ViewCamera;
            var target = new RenderTexture(CellWidth, CellHeight, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            camera.targetTexture = target;
            camera.aspect = CellWidth / (float)CellHeight;
            float fov = camera.fieldOfView;
            camera.fieldOfView = 30f;
            // the sun, as the place lights it; the head turned so it comes 35 degrees off his face's front, from his right
            Light sun = null;
            foreach (Light light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (light.type == LightType.Directional && (sun == null || light.intensity > sun.intensity)) sun = light;
            Vector3 toSun = sun != null ? -sun.transform.forward : new Vector3(1, 1, 0);
            float sunYaw = Mathf.Atan2(toSun.z, toSun.x) * Mathf.Rad2Deg;
            FighterInfo first = viewer.Source.Fighter(0);
            viewer.Bodies.HeadFrame(0, out BoneFrame f0);
            // (well above the place's men, so nothing of theirs is in the frame or shades him)
            var at = new Vector3((float)f0.Origin.X, (float)f0.Origin.Y + 6f, (float)Hacs.Sim.SimSpace.Z(f0.Origin.Z));
            var table = new System.Text.StringBuilder();
            int shot = 0;
            (string, float)[] views = null;

            void Shoot(FaceStudio.Subject subject, FaceStudio.Pose pose, string group, string name, string label)
            {
                if (manifest.TryGetValue(subject.FaceId, out var tones)) { subject.Skin = tones.Skin; subject.Hair = tones.Hair; }
                FaceRecord record = FaceStudio.Record(data, subject);
                if (record == null) { Debug.LogWarning("[facesheets] no face " + subject.FaceId); return; }
                double r = subject.Female ? radius * 0.95 : radius;
                using (HeadRenderer.StudioHead head = heads.Studio(record, subject.Female, r, 1 + shot))
                {
                    head.Settle(pose.Frame());
                    if (pose.Out) head.Settle(pose.Frame(), 0.5);
                    // his face's front (the JS's x, Unity's x in the head's own frame) turned toward the sun, less 35 degrees
                    float faceYaw = sunYaw + 35f;
                    Quaternion turn = Quaternion.AngleAxis(-faceYaw, Vector3.up);
                    Matrix4x4 matrix = Matrix4x4.TRS(at, turn, Vector3.one);
                    Vector3 front = turn * Vector3.right;
                    // front, three-quarter (pulled back so the whole face and the ear are in), a true profile, and the game view; the neck's top in each
                    // (lane hair 3: with the studio body, a bust from the front quarter and one from behind, so long hair is seen on the shoulders and back)
                    foreach ((string view, float off) in views)
                    {
                        Vector3 look = Quaternion.AngleAxis(off, Vector3.up) * front;
                        bool bust = view == "bust" || view == "back";
                        // (lane hair: aimed higher and further back, so a topknot, a bun and a hang are in the frame)
                        Vector3 aim = at + new Vector3(0, (float)((bust ? -1.4 : -0.2) * r), 0);
                        // (the game view: 4 m off in a lens that gives his head the pixels a 1080-row screen at the game's 40 degrees gives it; the sheet crops and enlarges it)
                        bool game = view == "game";
                        camera.fieldOfView = game ? 2f * Mathf.Atan(Mathf.Tan(20f * Mathf.Deg2Rad) * CellHeight / 1080f) * Mathf.Rad2Deg : 30f;
                        float distance = game ? 4f : (float)(r * (bust ? 11.5 : view == "front" ? 6.4 : 6.8));
                        viewer.DrawFrame();
                        // (lane hair 3: "wet=on" shoots the sheet in rain, the place's own weather overridden, for the wet-hair look)
                        if (_wet) Shader.SetGlobalVector(Hacs.Viewer.Env.EnvGlobals.Wet, new Vector4(1, 0, 0, 0));
                        camera.transform.position = aim + look * distance + new Vector3(0, (float)(0.05 * r), 0);
                        camera.transform.rotation = Quaternion.LookRotation(aim - camera.transform.position, Vector3.up);
                        heads.DrawStudio(head, matrix, camera);
                        camera.Render();
                        var image = new Texture2D(CellWidth, CellHeight, TextureFormat.RGB24, false);
                        RenderTexture.active = target;
                        image.ReadPixels(new Rect(0, 0, CellWidth, CellHeight), 0, 0);
                        RenderTexture.active = null;
                        string file = group + "-" + name + "-" + view + ".png";
                        File.WriteAllBytes(Path.Combine(cells, file), image.EncodeToPNG());
                        File.WriteAllText(Path.Combine(cells, file.Substring(0, file.Length - 4) + ".txt"), label + " (" + (view == "front" ? "front" : game ? "at 4 m, 1080p pixels" : view == "profile" ? "profile" : view == "bust" ? "bust, 3/4" : view == "back" ? "bust, from behind" : "3/4") + ")");
                        table.Append(file).Append('\t').Append(group).Append('\n');
                        UnityEngine.Object.DestroyImmediate(image);
                    }
                }
                shot++;
            }

            // (lane hair 3) A swing strip: the head turned sharply and carried sideways, then stopped; every 4th step of 60 a second, from behind his
            // shoulder, the hair swinging after it (cells swing-<face>-<style>-<step>.png)
            void Strip(FaceStudio.Subject subject)
            {
                if (manifest.TryGetValue(subject.FaceId, out var tones)) { subject.Skin = tones.Skin; subject.Hair = tones.Hair; }
                FaceRecord record = FaceStudio.Record(data, subject);
                if (record == null) return;
                double r = subject.Female ? radius * 0.95 : radius;
                using (HeadRenderer.StudioHead head = heads.Studio(record, subject.Female, r, 1 + shot))
                {
                    head.Settle(FaceStudio.Expressions()[0].Frame());
                    float faceYaw = sunYaw + 35f;
                    Vector3 front0 = Quaternion.AngleAxis(-faceYaw, Vector3.up) * Vector3.right;
                    Vector3 side = Vector3.Cross(Vector3.up, front0).normalized;
                    Vector3 look = Quaternion.AngleAxis(150f, Vector3.up) * front0;
                    Vector3 aim = at + new Vector3(0, (float)(-1.4 * r), 0);
                    camera.fieldOfView = 30f;
                    const int steps = 96;
                    for (int k = 0; k <= steps; k++)
                    {
                        float t = k / 60f;
                        // a quick turn of 60 degrees and a step of 25 cm aside in the first third of a second, then still
                        float u = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / 0.33f));
                        Quaternion turn = Quaternion.AngleAxis(-faceYaw - 60f * u, Vector3.up);
                        Vector3 place = at + side * (0.25f * u);
                        Matrix4x4 matrix = Matrix4x4.TRS(place, turn, Vector3.one);
                        head.Swing(matrix, 1 / 60f);
                        if (k % 8 != 0) continue;
                        viewer.DrawFrame();
                        camera.transform.position = aim + side * 0.12f + look * (float)(r * 11.5) + new Vector3(0, (float)(0.05 * r), 0);
                        camera.transform.rotation = Quaternion.LookRotation(aim + side * 0.12f - camera.transform.position, Vector3.up);
                        heads.DrawStudio(head, matrix, camera);
                        camera.Render();
                        var image = new Texture2D(CellWidth, CellHeight, TextureFormat.RGB24, false);
                        RenderTexture.active = target;
                        image.ReadPixels(new Rect(0, 0, CellWidth, CellHeight), 0, 0);
                        RenderTexture.active = null;
                        string file = "swing-" + subject.FaceId + "-" + subject.HairStyle + "-" + k.ToString("D3") + ".png";
                        File.WriteAllBytes(Path.Combine(cells, file), image.EncodeToPNG());
                        table.Append(file).Append('\t').Append("swing").Append('\n');
                        UnityEngine.Object.DestroyImmediate(image);
                    }
                }
                shot++;
            }

            FaceStudio.Pose calm = FaceStudio.Expressions()[0];
            // (lane hair: "hair=off" draws the painted scalp alone, as before the hair cards, for before-and-after sheets)
            HeadRenderer.HairCardsOn = !wanted.Contains("hair=off");
            // (lane hair 3: the studio body under every head unless "body=off"; "busts" adds the bust and back views)
            HeadRenderer.StudioBodyOn = !wanted.Contains("body=off");
            HeadRenderer.HairSwingOn = false;
            views = wanted.Contains("busts") ? new[] { ("front", 0f), ("34", 40f), ("profile", 90f), ("game", 20f), ("bust", 30f), ("back", 150f) } : new[] { ("front", 0f), ("34", 40f), ("profile", 90f), ("game", 20f) };
            // (a quick look in the live loop: "only=<face ids and pose names, | between>" shoots just those sitters (neutral) and poses (expressions))
            int onlyAt = wanted.IndexOf("only=", StringComparison.Ordinal);
            string[] only = onlyAt >= 0 ? wanted.Substring(onlyAt + 5).Split(',')[0].Split('|') : null;
            if (wanted.Contains("neutral"))
                foreach (FaceStudio.Subject s in FaceStudio.NeutralSpread())
                    if (only == null || Array.IndexOf(only, s.FaceId) >= 0) Shoot(s, calm, "neutral", s.FaceId + "-" + s.Age + "-" + s.Build + (s.HairStyle != null ? "-" + s.HairStyle : ""), s.Label);
            if (wanted.Contains("expressions"))
                foreach (FaceStudio.Subject s in FaceStudio.ExpressionSitters())
                    foreach (FaceStudio.Pose pose in FaceStudio.Expressions())
                        if (only == null || Array.IndexOf(only, pose.Name) >= 0) Shoot(s, pose, "expr-" + s.FaceId, pose.Name, s.FaceId + ": " + pose.Name + "\n" + pose.Why);
            if (wanted.Contains("swing"))
            {
                HeadRenderer.HairSwingOn = true;
                foreach (FaceStudio.Subject s in FaceStudio.NeutralSpread())
                    if (s.HairStyle != null && (only == null || Array.IndexOf(only, s.FaceId) >= 0)) Strip(s);
                HeadRenderer.HairSwingOn = false;
            }
            // (v13 proof: Guan Yu untinted and tinted, a bruise on his left and his right, knocked out and dead)
            if (wanted.Contains("v13"))
            {
                FaceStudio.Pose Named(string n) => Array.Find(FaceStudio.Expressions(), p => p.Name == n);
                Shoot(FaceStudio.GuanYu(0), calm, "v13", "guanyu-plain", FaceStudio.GuanYu(0).Label);
                Shoot(FaceStudio.GuanYu(), calm, "v13", "guanyu-tinted", FaceStudio.GuanYu().Label);
                foreach (string n in new[] { "bruised-left", "bruised-right", "knocked-out", "dead" })
                    Shoot(FaceStudio.GuanYu(), Named(n), "v13", "guanyu-" + n, "Guan Yu: " + n + "\n" + Named(n).Why);
            }
            File.WriteAllText(Path.Combine(outDir, "cells.tsv"), table.ToString());
            HeadRenderer.HairCardsOn = true;
            HeadRenderer.StudioBodyOn = false;
            HeadRenderer.HairSwingOn = true;
            camera.targetTexture = null;
            camera.fieldOfView = fov;
            target.Release();
            Debug.Log("[facesheets] look " + Shader.GetGlobalFloat("uHacsLook") + ", sun " + (sun != null ? sun.color + " x " + sun.intensity + " pitch " + sun.transform.eulerAngles.x : "none") + ", ambient " + RenderSettings.ambientMode + " " + RenderSettings.ambientLight + ", background " + camera.backgroundColor);
            Debug.Log("[facesheets] " + shot + " heads, " + first.Name + "'s head radius " + radius + ", sun yaw " + sunYaw + " into " + outDir);
        }

        /// <summary>The studio heads' radius (a man's, about the pilot's): one size for every sheet and place.</summary>
        public const double StudioRadius = 0.0955;

        /// <summary>Each face's skin and hair from the web's manifest (assets/faces/manifest.json at the repository's root).</summary>
        private static Dictionary<string, (Color32, Color32)> Manifest()
        {
            var tones = new Dictionary<string, (Color32, Color32)>();
            string path = Path.Combine(Application.dataPath, "..", "..", "assets", "faces", "manifest.json");
            if (!File.Exists(path)) return tones;
            string text = File.ReadAllText(path);
            var entry = new System.Text.RegularExpressions.Regex("\"([A-Za-z]+-[mw][0-9]+)\"\\s*:\\s*\\{[^{}]*?\"skin\"\\s*:\\s*\"#([0-9a-fA-F]{6})\"\\s*,\\s*\"hair\"\\s*:\\s*\"#([0-9a-fA-F]{6})\"");
            foreach (System.Text.RegularExpressions.Match m in entry.Matches(text))
                tones[m.Groups[1].Value] = (Hex(m.Groups[2].Value), Hex(m.Groups[3].Value));
            return tones;
        }

        private static Color32 Hex(string h) => new Color32(Convert.ToByte(h.Substring(0, 2), 16), Convert.ToByte(h.Substring(2, 2), 16), Convert.ToByte(h.Substring(4, 2), 16), 255);

        private static string Argument(string name)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
