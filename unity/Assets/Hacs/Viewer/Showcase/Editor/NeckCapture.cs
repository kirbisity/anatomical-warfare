using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// (round 15, review B#9) Close-ups of where a man's head meets his neck, in the showcase's looks (day and night), from his right front:
    ///   Unity -batchmode -projectPath unity -executeMethod Hacs.Viewer.Showcase.Editor.NeckCapture.Capture -captureOut DIR
    ///       [-necks duel:0:150,2v2:1:300 (fight:man:frame, a replay's name or path)] [-looks -1,3 (-1: the fight's own)] [-distance 0.55] [-yaw 35] [-drop 0.14 (m under the head's origin)]
    ///       [-roles (round 16: the lofted armour, the bodies, the kit and the heads left out in turn, and each armour part drawn as chrome, to tell what a piece on the screen is)]
    ///       [-sculpt FILE (a made face's sculpt, the customiser's JSON, worn by every man shot: his head shaped and painted by it, his body toned with it; the made
    ///       face reader, the player's, put in by its name)]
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
            bool roles = global::Hacs.Prefs.EditorArgs.Get().Contains("-roles");
            string sculptFile = ShowcaseCapture.Argument("-sculpt");
            string sculpt = sculptFile != null ? File.ReadAllText(sculptFile).Trim() : null;
            // (the made face's reader is the player's, which this assembly does not reference: put in by its name, as its play-mode hook would)
            if (sculpt != null && MadeFaces.Reader == null)
                Type.GetType("Hacs.Player.FaceMaker.MadeFaceReader, Hacs.Player")?.GetMethod("Install")?.Invoke(null, null);
            if (sculpt != null && MadeFaces.Reader == null) throw new InvalidOperationException("-sculpt: no made face reader (Hacs.Player.FaceMaker.MadeFaceReader)");
            var looks = new List<int>();
            foreach (string l in (ShowcaseCapture.Argument("-looks") ?? "-1,3").Split(',')) looks.Add(int.Parse(l));
            var shots = new Queue<(string Fight, int Man, int Frame, int Look, bool Bare)>();
            foreach (string spec in (ShowcaseCapture.Argument("-necks") ?? Defaults).Split(','))
            {
                string[] p = spec.Split(':');
                foreach (int look in looks) shots.Enqueue((p[0], int.Parse(p[1]), int.Parse(p[2]), look, p.Length > 3 && p[3] == "bare"));
            }
            string open = null;
            IFrameSource source = null;
            (string Fight, int Man, int Frame, int Look, bool Bare) shot = default;
            // (round 20: fight:man:frame:bare, the man's headgear taken off, as HairCapture's bare shots: his hair and beard seen whole)
            string keptKind = null;
            int keptFlags = 0;
            int stage = -1;
            // (-roles: per shot, the lofted armour left out (-4), the bodies (-3: the bare skins, hands and feet), the kit (-2), the heads left out (-1), then each armour part as chrome (0 ...))
            var variants = new Queue<(string Name, ArmourSkin Armour, int Part)>();
            ShowcaseCapture.RunPerTick(() =>
            {
                if (variants.Count > 0)
                {
                    var (baseName, armour, part) = variants.Dequeue();
                    Material kept = null, chrome = null;
                    string suffix;
                    if (part == -4) { DrawParts.Armour = false; suffix = "-noarmour"; }
                    else if (part == -3) { DrawParts.Bodies = false; suffix = "-nobodies"; }
                    else if (part == -2) { DrawParts.Kit = false; suffix = "-nokit"; }
                    else if (part == -1) { DrawParts.Heads = false; suffix = "-noheads"; }
                    else
                    {
                        kept = armour.Materials[part];
                        chrome = new Material(kept);
                        chrome.SetFloat("_Mode", 1f);
                        chrome.SetFloat("_Metallic", 1f);
                        chrome.SetFloat("_Roughness", 0.1f);
                        chrome.SetFloat("_SkinInUv1", 0f);
                        armour.Materials[part] = chrome;
                        SplitPart sp = armour.Split.Parts[part];
                        suffix = "-part" + part + "-" + sp.Role + (sp.Kind != null ? "-" + sp.Kind : "");
                        Debug.Log($"[neck] {baseName}{suffix}: cull {kept.GetFloat("_Cull")}, mode {kept.GetFloat("_Mode")}, metallic {kept.GetFloat("_Metallic")}, roughness {kept.GetFloat("_Roughness")}, skin-lit {kept.GetFloat("_SkinInUv1")}");
                    }
                    viewer.DrawFrame();
                    viewer.ViewCamera.Render();
                    var shotImage = new Texture2D(width, height, TextureFormat.RGB24, false);
                    RenderTexture.active = target;
                    shotImage.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(outDir, baseName + suffix + ".png"), shotImage.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(shotImage);
                    DrawParts.All(true);
                    if (kept != null) { armour.Materials[part] = kept; UnityEngine.Object.DestroyImmediate(chrome); }
                    return true;
                }
                if (stage < 0)
                {
                    if (shots.Count == 0) { viewer.ViewCamera.targetTexture = null; target.Release(); director.End(); return false; }
                    shot = shots.Dequeue();
                    if (open != shot.Fight)
                    {
                        source = RecordedJsFrames.FromFile(FxBench.ReplayPath(shot.Fight));
                        if (sculpt != null)
                            foreach (var s in shots.Append(shot))
                                if (s.Fight == shot.Fight && source.Fighter(s.Man).Body?.Face?.Cast is FaceCast worn) worn.Sculpt = sculpt;
                        viewer.Open(source);
                        viewer.Playback.Playing = false;
                        open = shot.Fight;
                    }
                    director.SetLook(shot.Look < 0 ? ShowcaseLooks.For(source) : shot.Look);
                    FaceRecord record = source.Fighter(shot.Man).Body?.Face;
                    if (shot.Bare && record != null)
                    {
                        keptKind = record.HelmKind; keptFlags = record.HelmFlags;
                        record.HelmKind = ""; record.HelmFlags = 0;
                        viewer.Heads.Build(viewer.Source, viewer.Bodies);
                        if (viewer.Helmets != null) viewer.Helmets.Hidden = true;
                    }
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
                string name = "neck-" + Path.GetFileNameWithoutExtension(shot.Fight) + "-m" + shot.Man + (shot.Bare ? "-bare" : "") + (sculpt != null ? "-made" : "") + "-look" + shot.Look + ".png";
                File.WriteAllBytes(Path.Combine(outDir, name), image.EncodeToPNG());
                if (roles)
                {
                    // (each variant drawn and rendered in a tick of its own: draws queued twice in one tick would all be rendered)
                    ArmourSkin armour = viewer.Bodies.ArmourOf(shot.Man);
                    int parts = armour != null ? armour.Materials.Length : 0;
                    for (int k = 0; k < parts + 4; k++) variants.Enqueue((Path.GetFileNameWithoutExtension(name), armour, k - 4));
                }
                UnityEngine.Object.DestroyImmediate(image);
                FighterInfo info = source.Fighter(shot.Man);
                FaceCast cast = info.Body?.Face?.Cast;
                Color32 body = Hacs.Viewer.MachineLook.SkinOf(info);
                Debug.Log($"[neck] {name}: {info.Name}, cast skin {(cast != null ? Hex(cast.Tone) : "none")}, body skin {Hex(body)}, info skin {Hex(info.Skin)}, face colour {info.FaceColor:x}, crowd {viewer.Bodies.CrowdMan(shot.Man)}, armour {viewer.Bodies.ArmourOf(shot.Man) != null}, helm '{info.Body?.Face?.HelmKind}'");
                if (shot.Bare && info.Body?.Face != null)
                {
                    info.Body.Face.HelmKind = keptKind; info.Body.Face.HelmFlags = keptFlags;
                    viewer.Heads.Build(viewer.Source, viewer.Bodies);
                    if (viewer.Helmets != null) viewer.Helmets.Hidden = false;
                }
                stage = -1;
                return true;
            });
        }

        private static string Hex(Color32 c) => "#" + c.r.ToString("x2") + c.g.ToString("x2") + c.b.ToString("x2");
    }
}
