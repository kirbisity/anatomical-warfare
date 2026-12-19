using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hacs.Viewer.Editor
{
    /// <summary>
    /// mac/figure-export: one man of a replay as a printed figure's mesh: everything the viewer draws for him in one frame (the lofted body and armour, skinned
    /// here on the CPU as Hacs/Skinned skins them on the GPU; the helmet, head, hair, hands and feet, sabatons, weapon and shield at their matrices), caught
    /// as it is submitted (<see cref="DrawTap"/>), in millimetres, Y up, his feet on y = 0, one OBJ group a part (and a binary STL of it all), with a front
    /// and a three-quarter preview of the frame from the game and a README.
    ///   Unity -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.FigureExport.Run -figureOut DIR
    ///       [-figureFight duel | -figureSeed S (a sallet knight versus fought here)] [-figureKind knight] [-figureFrame N] [-figureName sallet-knight] [-figurePair]
    /// The frame, unless given, is the one the rules below like best: he is up (not down or out), his pelvis near its highest, both feet on the ground,
    /// both hands well above his pelvis (the weapon held up), the foe at least 2.4 m off, the pelvis still. Needs a graphics device (no -nographics);
    /// exits the editor itself. -figureList logs every replay's men and their outfits.
    /// </summary>
    public static partial class FigureExport
    {
        private const int Width = 1200, Height = 1600;
        /// <summary>Editor ticks a newly opened fight is drawn before its previews.</summary>
        private const int WarmTicks = 60;

        public static void List()
        {
            BattleViewer viewer = OpenScene();
            for (int r = 0; r < viewer.ReplayCount; r++)
            {
                viewer.Open(r);
                IFrameSource s = viewer.Source;
                for (int i = 0; i < s.FighterCount; i++)
                {
                    FighterInfo f = s.Fighter(i);
                    Debug.Log("[figurelist] " + viewer.ReplayName(r) + " #" + i + " " + f.Name + " style " + f.Style + " kind " + (f.Dress != null ? f.Dress.Kind + " design " + f.Dress.Design : "-") + " frames " + s.FrameCount);
                }
            }
            global::Hacs.Prefs.EditorArgs.Exit(0);
        }

        public static void Run()
        {
            string outDir = Argument("-figureOut") ?? throw new ArgumentException("-figureOut <dir> is required");
            string fight = Argument("-figureFight") ?? "duel";
            string kind = Argument("-figureKind") ?? "knight";
            string name = Argument("-figureName") ?? "sallet-knight";
            Directory.CreateDirectory(outDir);
            BattleViewer viewer = OpenScene();
            if (Argument("-figureSeed") != null)
            {
                // (a versus fought here: sallet knight against sallet knight at that seed, FigureHalfSword)
                int seed = int.Parse(Argument("-figureSeed"), CultureInfo.InvariantCulture);
                fight = "versus-" + seed;
                viewer.Open(FigureHalfSword.Fight(seed).Frames);
            }
            else
            {
                int replay = Replay(viewer, fight);
                if (replay < 0) throw new InvalidOperationException("no replay " + fight);
                viewer.Open(replay);
            }
            viewer.Playback.Playing = false;
            viewer.Official = true;
            IFrameSource source = viewer.Source;
            int man = -1, foe = -1;
            for (int i = 0; i < source.FighterCount; i++)
                if (man < 0 && source.Fighter(i).Dress != null && source.Fighter(i).Dress.Kind == kind) man = i;
            if (man < 0) throw new InvalidOperationException("no " + kind + " in " + fight);
            for (int i = 0; i < source.FighterCount; i++) if (i != man && source.Fighter(i).Corner != source.Fighter(man).Corner) { foe = i; break; }
            FighterInfo info = source.Fighter(man);
            int frame = Argument("-figureFrame") != null ? int.Parse(Argument("-figureFrame")) : PickFrame(source, man, foe, out _);
            string because = Argument("-figureFrame") != null ? "asked" : PickWhy;
            Debug.Log("[figure] " + fight + " #" + man + " " + info.Name + " (" + info.Dress?.Kind + " design " + info.Dress?.Design + "), frame " + frame + ": " + because);

            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            FrameBuffer at = source.CreateBuffer();
            source.ReadFrame(frame, at);
            Vector3 pelvis = at.Particle(man, P.Pelvis);
            Vector3 facing = foe >= 0 ? Flat(at.Particle(foe, P.Pelvis) - pelvis) : Vector3.forward;
            if (facing.sqrMagnitude < 1e-4f) facing = Vector3.forward;
            facing.Normalize();
            float ground = Mathf.Min(at.Particle(man, P.LFoot).y, at.Particle(man, P.RFoot).y) - 0.08f;
            // the views: from his front a little off the foe's line (the foe stands on it), and three-quarter; close enough that the foe is behind the lens
            var views = new Queue<(string Name, float Turn)>(new[] { ("tap", 0f), ("front", 12f), ("threequarter", 45f) });
            (string Name, float Turn) now = default;
            viewer.AfterCameraPlaced = v =>
            {
                Vector3 way = Quaternion.Euler(0f, now.Turn, 0f) * facing;
                Vector3 look = new Vector3(pelvis.x, ground + 0.95f, pelvis.z);
                Transform t = v.ViewCamera.transform;
                t.position = look + way * 2.1f + Vector3.up * 0.25f;
                t.LookAt(look);
                v.ViewCamera.fieldOfView = 58f;
            };
            bool pairOut = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-figurePair") >= 0;
            var sink = new Sink(man * Rig.BoneCount, pairOut && foe >= 0 ? foe * Rig.BoneCount : -1);
            int warm = WarmTicks;
            RunPerTick(() =>
            {
                if (warm > 0)
                {
                    // (drawn for a while first, so the men's own skins, armour and helmets, made off the main thread, are in before the tap)
                    warm--;
                    viewer.Playback.SeekFrame(frame);
                    viewer.DrawFrame();
                    System.Threading.Thread.Sleep(20);
                    return true;
                }
                if (views.Count == 0)
                {
                    viewer.AfterCameraPlaced = null;
                    viewer.ViewCamera.targetTexture = null;
                    target.Release();
                    Write(outDir, name, sink, at, man, pairOut ? foe : -1, foe, ground, frame, fight, info, because);
                    return false;
                }
                now = views.Dequeue();
                viewer.Playback.SeekFrame(frame);
                viewer.SnapCamera();
                if (now.Name == "tap")
                {
                    DrawTap.Sink = sink;
                    try { viewer.DrawFrame(); } finally { DrawTap.Sink = null; }
                    return true;
                }
                viewer.DrawFrame();
                viewer.ViewCamera.Render();
                var shot = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                RenderTexture.active = target;
                shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                RenderTexture.active = null;
                string path = Path.Combine(outDir, name + "-" + now.Name + ".png");
                File.WriteAllBytes(path, shot.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(shot);
                Debug.Log("[figure] " + path);
                return true;
            });
        }

        // ---- pose options (previews only)

        private sealed class Pose
        {
            public string Fight, Kind, Why;
            public int Frame, Man, Foe = -1;
            public float Score = float.MinValue;
            public Vector3 Pelvis, Facing;
            public float Sole;
            public string Reach = "?";
            /// <summary>The fight drawn, where it is not one of the viewer's replays (a versus fought here); a side view too; the previews' file name.</summary>
            public IFrameSource Source;
            public bool Side;
            public string FilePrefix;
            public string FileName => FilePrefix ?? (Foe >= 0 ? "duel-" : "") + Fight + "-frame" + Frame;
        }

        /// <summary>
        /// -figurePoses: up to four guards of the man (the given frame, a high guard over or beside the shoulder, a half-sword grip, a lunge or strike) scanned
        /// over the fights of -figureFights (default duel,staff,2v2), each rendered front and three-quarter into -figureOut with a README line: no mesh written.
        ///   -executeMethod Hacs.Viewer.Editor.FigureExport.Poses -figureOut DIR [-figureFights duel,staff,2v2] [-figureKind knight] [-figureGuard duel:34]
        /// </summary>
        public static void Poses()
        {
            string outDir = Argument("-figureOut") ?? throw new ArgumentException("-figureOut <dir> is required");
            string kind = Argument("-figureKind") ?? "knight";
            string[] fights = (Argument("-figureFights") ?? "duel,staff,2v2").Split(',');
            string[] guard = (Argument("-figureGuard") ?? "duel:34").Split(':');
            Directory.CreateDirectory(outDir);
            BattleViewer viewer = OpenScene();
            var best = new Dictionary<string, Pose>();
            foreach (string fight in fights)
            {
                int replay = Replay(viewer, fight);
                if (replay < 0) { Debug.LogWarning("[figure] no replay " + fight); continue; }
                viewer.Open(replay);
                IFrameSource source = viewer.Source;
                int man = -1;
                for (int i = 0; i < source.FighterCount && man < 0; i++) if (source.Fighter(i).Dress != null && source.Fighter(i).Dress.Kind == kind) man = i;
                if (man < 0) continue;
                ScanPoses(source, fight, man, best, fight == guard[0] ? int.Parse(guard[1]) : -1);
                ScanPairs(source, fight, man, best);
            }
            var poses = new List<Pose>();
            foreach (string k in new[] { "guard", "high", "halfsword", "lunge", "pair:bind", "pair:parry", "pair:guards" })
            {
                if (best.TryGetValue(k, out Pose pose)) poses.Add(pose);
                else Debug.Log("[figure] no " + k + " pose in " + string.Join(",", fights));
            }
            RenderPoses(viewer, poses, outDir, done: _ =>
            {
                var readme = new StringBuilder();
                readme.AppendLine("# Sallet knight pose options");
                readme.AppendLine();
                readme.AppendLine("Previews only (no mesh): front and three-quarter of each pose, from the game's viewer, by Hacs.Viewer.Editor.FigureExport.Poses (mac/figure-export).");
                readme.AppendLine("Reach: the sword's farthest point from the vertical line through his pelvis, flat (mm); the smaller, the easier it prints.");
                readme.AppendLine("Two-figure options (duel-*.png): the knight and his foe, the camera across the line between them; -figurePair keeps both men in the export, each part's group named knight-* or foe-*.");
                readme.AppendLine("Re-export: aw-unity <aw-figure worktree> <log> -executeMethod Hacs.Viewer.Editor.FigureExport.Run -figureOut ~/Documents/unix_workspace/aw-logs/figure -figureFight F -figureFrame N (needs graphics, no -nographics).");
                readme.AppendLine();
                foreach (Pose pose in poses)
                    if (pose.Foe >= 0)
                        readme.AppendLine("- duel-" + pose.Fight + "-frame" + pose.Frame + "-front.png / -threequarter.png: TWO FIGURES, " + pose.Kind + "; fight '" + pose.Fight + "', frame " + pose.Frame + "; " + pose.Why
                            + ". Re-export: `-figureFight " + pose.Fight + " -figureFrame " + pose.Frame + " -figurePair`");
                    else
                    readme.AppendLine("- " + pose.Fight + "-frame" + pose.Frame + "-front.png / -threequarter.png" + (pose.Kind.StartsWith("lunge") ? " / -side.png" : "") + ": " + pose.Kind + "; fight '" + pose.Fight + "', frame " + pose.Frame + "; sword reach " + pose.Reach + " mm; " + pose.Why
                        + ". Re-export: `-figureFight " + pose.Fight + " -figureFrame " + pose.Frame + "`");
                File.WriteAllText(Path.Combine(outDir, "README.md"), readme.ToString());
            });
        }

        /// <summary>
        /// -figureHalfSword: sallet knight against sallet knight (versus, "plate" both sides) fought on the C# sim at each seed of -figureSeeds (default
        /// 1-8; <see cref="FigureHalfSword"/>), every frame where the sim has one or both men at the half-sword (his weapon gripped at the half, or his
        /// AI's half-sword hold) weighed: both up, 0.6 to 1.3 m apart, both gripped at the half best, the blades touching, a point at the other's visor
        /// or armpit; the best -figureTake (3) frames, 60 frames apart or more, rendered front, three-quarter and side as halfsword-SEED-frameN-*.png,
        /// with README lines added (or replaced) under "Half-sword pairs" in -figureOut's README.md.
        /// </summary>
        public static void HalfSwordPoses()
        {
            string outDir = Argument("-figureOut") ?? throw new ArgumentException("-figureOut <dir> is required");
            int take = int.Parse(Argument("-figureTake") ?? "3", CultureInfo.InvariantCulture);
            var seeds = new List<int>();
            foreach (string part in (Argument("-figureSeeds") ?? "1-8").Split(','))
            {
                string[] r = part.Split('-');
                for (int k = int.Parse(r[0]); k <= int.Parse(r[r.Length - 1]); k++) seeds.Add(k);
            }
            Directory.CreateDirectory(outDir);
            BattleViewer viewer = OpenScene();
            var found = new List<Pose>();
            var log = new StringBuilder();
            foreach (int seed in seeds)
            {
                FigureHalfSword.Fought fought = FigureHalfSword.Fight(seed);
                int gripped = 0, held = 0;
                foreach (byte[] h in fought.Half) foreach (byte b in h) { if ((b & 2) != 0) gripped++; if ((b & 1) != 0) held++; }
                string line = "seed " + seed + ": " + fought.Frames.FrameCount + " frames, half-sword taken " + fought.Takes + " times, man-frames gripped at the half " + gripped + ", held by the AI " + held;
                Debug.Log("[figure] " + line);
                log.AppendLine(line);
                ScanHalfSword(fought, found);
            }
            found.Sort((x, y) => y.Score.CompareTo(x.Score));
            var poses = new List<Pose>();
            foreach (Pose p in found)
            {
                if (poses.Count >= take) break;
                bool near = false;
                foreach (Pose q in poses) if (q.Fight == p.Fight && Mathf.Abs(q.Frame - p.Frame) < 60) near = true;
                if (!near) poses.Add(p);
            }
            File.WriteAllText(Path.Combine(outDir, "halfsword-scan.txt"), log.ToString() + found.Count + " frames passed the rules\n");
            if (poses.Count == 0) { Debug.Log("[figure] no half-sword pair frame in seeds " + string.Join(",", seeds)); global::Hacs.Prefs.EditorArgs.Exit(0); return; }
            RenderPoses(viewer, poses, outDir, done: _ =>
            {
                string path = Path.Combine(outDir, "README.md");
                string text = File.Exists(path) ? File.ReadAllText(path) : "# Sallet knight pose options\n";
                int cut = text.IndexOf("\n## Half-sword pairs", StringComparison.Ordinal);
                if (cut >= 0) text = text.Substring(0, cut + 1);
                var o = new StringBuilder(text.TrimEnd('\n')).Append("\n\n## Half-sword pairs (sallet knight against sallet knight)\n\n");
                o.Append("Fought fresh on the C# sim: the versus entry, Noble Knight (roster key plate: Gothic plate, sallet, longsword) on both sides, the AI on both, one fight a seed. ");
                o.Append("Half-sword is the sim's own state, read from the world each step (the weapon gripped at the half: the off hand on the blade; and the AI's half-sword hold), not guessed from the hands. ");
                o.Append("Previews front, three-quarter (45 degrees) and side (90: along the line between them).\n");
                o.Append("Re-export: aw-unity <aw-figure worktree> <log> -executeMethod Hacs.Viewer.Editor.FigureExport.Run -figureOut ~/Documents/unix_workspace/aw-logs/figure -figureSeed S -figureFrame N -figurePair (needs graphics).\n\n");
                foreach (Pose p in poses)
                    o.Append("- ").Append(p.FileName).Append("-front.png / -threequarter.png / -side.png: seed ").Append(p.Fight.Substring("versus-".Length)).Append(", frame ").Append(p.Frame)
                        .Append("; ").Append(p.Kind).Append("; ").Append(p.Why).Append(". Re-export: `-figureSeed ").Append(p.Fight.Substring("versus-".Length)).Append(" -figureFrame ").Append(p.Frame).Append(" -figurePair`\n");
                File.WriteAllText(path, o.ToString());
            });
        }

        private static void ScanHalfSword(FigureHalfSword.Fought fought, List<Pose> into)
        {
            IFrameSource source = fought.Frames;
            FrameBuffer f = source.CreateBuffer();
            int a = 0, b = -1;
            for (int i = 1; i < source.FighterCount && b < 0; i++) if (source.Fighter(i).Corner != source.Fighter(a).Corner) b = i;
            if (b < 0) return;
            float sole = float.MaxValue;
            for (int i = 0; i < source.FrameCount; i++)
            {
                source.ReadFrame(i, f);
                sole = Mathf.Min(sole, Mathf.Min(Mathf.Min(f.Particle(a, P.LFoot).y, f.Particle(a, P.RFoot).y), Mathf.Min(f.Particle(b, P.LFoot).y, f.Particle(b, P.RFoot).y)));
            }
            string fight = "versus-" + fought.Seed;
            for (int i = 10; i < source.FrameCount && i < fought.Half.Count; i++)
            {
                byte[] h = fought.Half[i];
                bool gripA = (h[a] & 2) != 0, gripB = (h[b] & 2) != 0, holdA = (h[a] & 1) != 0, holdB = (h[b] & 1) != 0;
                if (!gripA && !gripB) continue;
                source.ReadFrame(i, f);
                if (FrameFlags.State(f.Flags[a]) != FrameFlags.Up || FrameFlags.State(f.Flags[b]) != FrameFlags.Up) continue;
                Vector3 pa = f.Particle(a, P.Pelvis), pb = f.Particle(b, P.Pelvis);
                float gap = Flat(pb - pa).magnitude;
                if (gap < 0.6f || gap > 1.3f) continue;
                if (!WeaponPlacement.Weapon(f.MainArms, a * 9, out Matrix4x4 wa) || !WeaponPlacement.Weapon(f.MainArms, b * 9, out Matrix4x4 wb)) continue;
                Vector3 ga = wa.GetColumn(3), gb = wb.GetColumn(3), da = ((Vector3)wa.GetColumn(1)).normalized, db = ((Vector3)wb.GetColumn(1)).normalized;
                float blades = SegmentGap(ga + da * 0.25f, ga + da * 1.1f, gb + db * 0.25f, gb + db * 1.1f);
                // (where each point goes: the nearest of the other's visor (head), throat (neck) and armpits (shoulders))
                float Aim(Vector3 tip, int other) => Mathf.Min((tip - f.Particle(other, P.Head)).magnitude, Mathf.Min((tip - f.Particle(other, P.Neck)).magnitude,
                    Mathf.Min((tip - f.Particle(other, P.LShoulder)).magnitude, (tip - f.Particle(other, P.RShoulder)).magnitude)));
                float aimA = Aim(ga + da * 1.1f, b), aimB = Aim(gb + db * 1.1f, a);
                float feet = Mathf.Max(Mathf.Max(f.Particle(a, P.LFoot).y, f.Particle(a, P.RFoot).y), Mathf.Max(f.Particle(b, P.LFoot).y, f.Particle(b, P.RFoot).y)) - sole;
                bool planted = feet < 0.08f;
                int both = (gripA ? 1 : 0) + (gripB ? 1 : 0);
                float aim = Mathf.Min(gripA ? aimA : 9f, gripB ? aimB : 9f);
                float score = both * 2f + (blades < 0.05f ? 1f : blades < 0.15f ? 0.4f : 0f) - aim * 1.5f - Mathf.Abs(gap - 0.9f) + (planted ? 0.8f : 0f);
                Vector3 mid = (pa + pb) * 0.5f;
                Vector3 across = Vector3.Cross(Vector3.up, Flat(pb - pa)).normalized;
                if (Vector3.Dot(across, -Flat(mid)) < 0f) across = -across;
                string why = string.Format(CultureInfo.InvariantCulture,
                    "{0:0.00} m apart (pelvis to pelvis); blades {1:0.00} m apart at the nearest{2}; points {3:0.00} m (red) and {4:0.00} m (blue) from the other's visor, throat or armpit; feet {5}",
                    gap, blades, blades < 0.05f ? " (TOUCHING)" : "", aimA, aimB, planted ? "all down" : "not all down (" + feet.ToString("0.00", CultureInfo.InvariantCulture) + " m)");
                string what = both == 2 ? "both at the half-sword" : (gripA ? "red" : "blue") + " at the half-sword, the other " + ((gripA ? holdB : holdA) ? "taking it" : "with his whole sword");
                into.Add(new Pose { Fight = fight, Frame = i, Man = a, Foe = b, Kind = what, Score = score, Pelvis = mid, Facing = across, Sole = sole, Why = why, Source = source, Side = true,
                    FilePrefix = "halfsword-" + fought.Seed + "-frame" + i });
            }
        }

        /// <summary>Each pose's previews (front, three-quarter; a side where asked), the tap first for his sword's reach; <paramref name="done"/> then, and the editor left.</summary>
        private static void RenderPoses(BattleViewer viewer, List<Pose> poses, string outDir, Action<List<Pose>> done)
        {
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            var steps = new Queue<(Pose Pose, string View, float Turn)>();
            foreach (Pose pose in poses)
            {
                steps.Enqueue((pose, "tap", 0f)); steps.Enqueue((pose, "front", pose.Foe >= 0 ? 0f : 12f)); steps.Enqueue((pose, "threequarter", 45f));
                // (a thrust points at the front lens: from the side too, where it reads; a pair asked for its side)
                if (pose.Kind.StartsWith("lunge") || pose.Side) steps.Enqueue((pose, "side", 90f));
            }
            (Pose Pose, string View, float Turn) now = default;
            viewer.AfterCameraPlaced = v =>
            {
                // (the others moved 500 m off for the previews, so nobody stands in front of him)
                Alone(v.Drawn, now.Pose.Man, now.Pose.Foe);
                bool pair = now.Pose.Foe >= 0;
                Vector3 look = new Vector3(now.Pose.Pelvis.x, now.Pose.Sole + 0.95f, now.Pose.Pelvis.z);
                float far = pair ? 3.6f : 2.7f, half = pair ? 1.7f : 1.3f;
                // (the lens kept inside the ring's ropes: along each bearing within 40 degrees of the view's, as far as 2.7 m or to 0.25 m short of the
                // ropes; the bearing that lets it stand farthest, the view's own when ties; the angle opened to fit him nearer)
                ArenaInfo arena = v.Source.Arena;
                Vector3 way = Quaternion.Euler(0f, now.Turn, 0f) * now.Pose.Facing;
                float room = 0f, bestScore = float.MinValue;
                // (a side view may come from either side: the one with room)
                for (int side = 0; side < (now.View == "side" ? 2 : 1); side++)
                for (float d = -40f; d <= 40f; d += 5f)
                {
                    Vector3 w = Quaternion.Euler(0f, (side == 0 ? now.Turn : -now.Turn) + d, 0f) * now.Pose.Facing;
                    float r = far;
                    if (arena != null && arena.HalfX > 0f && arena.HalfZ > 0f)
                    {
                        float tx = Mathf.Abs(w.x) > 1e-4f ? ((w.x > 0 ? arena.HalfX : -arena.HalfX) - look.x) / w.x : 99f;
                        float tz = Mathf.Abs(w.z) > 1e-4f ? ((w.z > 0 ? arena.HalfZ : -arena.HalfZ) - look.z) / w.z : 99f;
                        r = Mathf.Clamp(Mathf.Min(tx, tz) - 0.25f, 1.4f, far);
                    }
                    float score = r - Mathf.Abs(d) * 0.006f;
                    if (score > bestScore) { bestScore = score; way = w; room = r; }
                }
                Transform t = v.ViewCamera.transform;
                t.position = look + way * room + Vector3.up * 0.25f;
                v.ViewCamera.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(half / room) * Mathf.Rad2Deg, 55f, 85f);
                t.LookAt(look);
            };
            Sink sink = null;
            string open = null;
            int warm = 0;
            RunPerTick(() =>
            {
                if (steps.Count == 0)
                {
                    viewer.AfterCameraPlaced = null;
                    viewer.ViewCamera.targetTexture = null;
                    target.Release();
                    done(poses);
                    return false;
                }
                now = steps.Peek();
                if (open != now.Pose.Fight)
                {
                    if (now.Pose.Source != null) viewer.Open(now.Pose.Source); else viewer.Open(Replay(viewer, now.Pose.Fight));
                    viewer.Playback.Playing = false; viewer.Official = true; open = now.Pose.Fight;
                    warm = WarmTicks;
                }
                if (warm > 0)
                {
                    // (a fight just opened: drawn for a while first, so the men's own skins, armour and helmets, made off the main thread, are in)
                    warm--;
                    viewer.Playback.SeekFrame(now.Pose.Frame);
                    viewer.DrawFrame();
                    System.Threading.Thread.Sleep(20);
                    return true;
                }
                steps.Dequeue();
                viewer.Playback.SeekFrame(now.Pose.Frame);
                viewer.SnapCamera();
                if (now.View == "tap")
                {
                    sink = new Sink(now.Pose.Man * Rig.BoneCount);
                    DrawTap.Sink = sink;
                    try { viewer.DrawFrame(); } finally { DrawTap.Sink = null; }
                    now.Pose.Reach = Reach(sink, viewer.Source, now.Pose);
                    return true;
                }
                viewer.DrawFrame();
                viewer.ViewCamera.Render();
                var shot = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                RenderTexture.active = target;
                shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                RenderTexture.active = null;
                string path = Path.Combine(outDir, now.Pose.FileName + "-" + now.View + ".png");
                File.WriteAllBytes(path, shot.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(shot);
                Debug.Log("[figure] " + now.Pose.Kind + " " + path + " reach " + now.Pose.Reach + " mm; " + now.Pose.Why);
                return true;
            });
        }

        /// <summary>Every man but <paramref name="man"/> moved 500 m along x in the frame about to be drawn (his particles, weapons and shields).</summary>
        private static void Alone(FrameBuffer f, int man, int also = -1)
        {
            const float Away = 500f;
            for (int o = 0; o < f.FighterCount; o++)
            {
                if (o == man || o == also) continue;
                for (int p = 0; p < P.Count; p++) f.Particles[o * P.Count * 3 + p * 3] += Away;
                f.Main[o * 6] += Away; f.Main[o * 6 + 3] += Away;
                f.Off[o * 6] += Away; f.Off[o * 6 + 3] += Away;
                f.ShieldCentre[o * 3] += Away;
                f.MainArms[o * 9] += Away;
                f.OffArms[o * 9] += Away;
            }
        }

        private static int Replay(BattleViewer viewer, string fight)
        {
            for (int r = 0; r < viewer.ReplayCount; r++) if (viewer.ReplayName(r) == fight) return r;
            return -1;
        }

        /// <summary>The sword's farthest drawn point from the vertical through his pelvis, flat, in mm (his weapon pieces: the kit nearest him, within 1.8 m).</summary>
        private static string Reach(Sink sink, IFrameSource source, Pose pose)
        {
            FrameBuffer at = source.CreateBuffer();
            source.ReadFrame(pose.Frame, at);
            float far = 0f;
            foreach (Part p in sink.Parts)
            {
                if (p.Skinned || GroupOf(p) != "weapon" || p.Triangles == null || p.Triangles.Length == 0) continue;
                Vector3 centre = Vector3.zero;
                foreach (int i in p.Triangles) centre += p.Vertices[i];
                centre /= p.Triangles.Length;
                float mine = Flat(centre - pose.Pelvis).magnitude;
                bool his = mine < 1.8f;
                for (int o = 0; o < source.FighterCount && his; o++) if (o != pose.Man && Flat(centre - at.Particle(o, P.Pelvis)).magnitude < mine) his = false;
                if (!his) continue;
                foreach (int i in p.Triangles) far = Mathf.Max(far, Flat(p.Vertices[i] - pose.Pelvis).magnitude);
            }
            return far > 0f ? (far * 1000f).ToString("0", CultureInfo.InvariantCulture) : "?";
        }

        /// <summary>
        /// Two-figure moments of the man and his nearest foe: a bind (the blades within 4 cm of each other, no harm done near), a strike meeting a parry (a
        /// steel-on-steel meeting between them, no harm), both on guard facing each other close (1.2 to 2.2 m, blades up, feet down). Both up, at most 2.5 m
        /// apart, nobody hurt within 8 frames. The pose's pelvis and facing are the pair's middle and the way across their line.
        /// </summary>
        private static void ScanPairs(IFrameSource source, string fight, int man, Dictionary<string, Pose> best)
        {
            FrameBuffer f = source.CreateBuffer();
            int corner = source.Fighter(man).Corner;
            var hurt = new HashSet<int>();
            var steel = new Dictionary<int, int>();
            foreach (FightEvent e in source.Events)
            {
                if (e.Harm > 0f) for (int d = -8; d <= 8; d++) hurt.Add(e.Frame + d);
                if ((e.Impact & FightEvent.SteelOnSteel) != 0 && (e.A == man || e.B == man)) steel[e.Frame] = e.A == man ? e.B : e.A;
            }
            float sole = float.MaxValue;
            for (int i = 0; i < source.FrameCount; i++)
            {
                source.ReadFrame(i, f);
                sole = Mathf.Min(sole, Mathf.Min(f.Particle(man, P.LFoot).y, f.Particle(man, P.RFoot).y));
            }
            for (int i = 30; i < source.FrameCount - 1; i++)
            {
                if (hurt.Contains(i)) continue;
                source.ReadFrame(i, f);
                if (FrameFlags.State(f.Flags[man]) != FrameFlags.Up) continue;
                Vector3 pelvis = f.Particle(man, P.Pelvis);
                int foe = -1; float gap = 99f;
                for (int o = 0; o < source.FighterCount; o++)
                {
                    if (o == man || source.Fighter(o).Corner == corner || FrameFlags.State(f.Flags[o]) != FrameFlags.Up) continue;
                    float d = Flat(f.Particle(o, P.Pelvis) - pelvis).magnitude;
                    if (d < gap) { gap = d; foe = o; }
                }
                if (foe < 0 || gap > 2.5f || gap < 0.9f) continue;
                // (nobody else within 1.5 m of either: a third man would be cut out of the print and stand in the picture's way)
                bool crowded = false;
                for (int o = 0; o < source.FighterCount; o++)
                    if (o != man && o != foe && FrameFlags.State(f.Flags[o]) != FrameFlags.Out
                        && Mathf.Min(Flat(f.Particle(o, P.Pelvis) - pelvis).magnitude, Flat(f.Particle(o, P.Pelvis) - f.Particle(foe, P.Pelvis)).magnitude) < 1.5f) crowded = true;
                if (crowded) continue;
                if (!WeaponPlacement.Weapon(f.MainArms, man * 9, out Matrix4x4 a) || !WeaponPlacement.Weapon(f.MainArms, foe * 9, out Matrix4x4 b)) continue;
                Vector3 ga = a.GetColumn(3), gb = b.GetColumn(3), da = ((Vector3)a.GetColumn(1)).normalized, db = ((Vector3)b.GetColumn(1)).normalized;
                float blades = SegmentGap(ga + da * 0.2f, ga + da * 0.95f, gb + db * 0.2f, gb + db * 0.8f);
                float feet = Mathf.Max(f.Particle(man, P.LFoot).y, f.Particle(man, P.RFoot).y) - sole;
                float footFoe = Mathf.Max(f.Particle(foe, P.LFoot).y, f.Particle(foe, P.RFoot).y) - sole;
                bool planted = feet < 0.08f && footFoe < 0.08f;
                float riseA = Mathf.Asin(Mathf.Clamp(da.y, -1f, 1f)) * Mathf.Rad2Deg, riseB = Mathf.Asin(Mathf.Clamp(db.y, -1f, 1f)) * Mathf.Rad2Deg;
                Vector3 mid = (pelvis + f.Particle(foe, P.Pelvis)) * 0.5f;
                Vector3 across = Vector3.Cross(Vector3.up, Flat(f.Particle(foe, P.Pelvis) - pelvis)).normalized;
                // (across: the side of the line the arena's middle is on, so the lens stands inside the ring)
                if (Vector3.Dot(across, -Flat(mid)) < 0f) across = -across;
                string why = string.Format(CultureInfo.InvariantCulture, "{0:0.00} m apart (pelvis to pelvis); blades {1:0.00} m apart at the nearest{2}; blades rising {3:0} and {4:0} deg; feet {5}",
                    gap, blades, blades < 0.04f ? " (TOUCHING)" : "", riseA, riseB, planted ? "all down" : "not all down");
                void Offer(string k, float score, string what)
                {
                    foreach (var kv in best)
                        if (kv.Key != k && kv.Key.StartsWith("pair:") && kv.Value.Fight == fight && Mathf.Abs(kv.Value.Frame - i) < 40) return;
                    if (best.TryGetValue(k, out Pose had) && had.Score >= score) return;
                    best[k] = new Pose { Fight = fight, Frame = i, Man = man, Foe = foe, Kind = what + " (with " + source.Fighter(foe).Name + ")", Score = score, Pelvis = mid, Facing = across, Sole = sole, Why = why };
                }
                if (blades < 0.04f && riseA > -10f && riseB > -10f)
                    Offer("pair:bind", (planted ? 1f : 0f) - gap * 0.5f - blades * 5f, "bind: blades crossed");
                if (steel.TryGetValue(i, out int other) && other == foe)
                    Offer("pair:parry", (planted ? 1f : 0f) - gap * 0.5f, "a strike meeting a parry (steel on steel this frame)");
                if (planted && gap > 1.2f && gap < 2.2f && riseA > 15f && riseB > 15f && blades > 0.1f)
                    Offer("pair:guards", -Mathf.Abs(gap - 1.6f) + (riseA + riseB) / 180f, "both on guard, facing each other");
            }
        }

        /// <summary>The nearest two segments come (sampled: 24 steps each way).</summary>
        private static float SegmentGap(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1)
        {
            float best = float.MaxValue;
            for (int i = 0; i <= 24; i++)
            {
                Vector3 p = Vector3.Lerp(a0, a1, i / 24f), d = b1 - b0;
                float t = Mathf.Clamp01(Vector3.Dot(p - b0, d) / Mathf.Max(1e-6f, d.sqrMagnitude));
                best = Mathf.Min(best, (p - (b0 + d * t)).magnitude);
            }
            return best;
        }

        private static void ScanPoses(IFrameSource source, string fight, int man, Dictionary<string, Pose> best, int guardFrame)
        {
            FrameBuffer f = source.CreateBuffer(), next = source.CreateBuffer();
            float sole = float.MaxValue, top = 0f;
            for (int i = 0; i < source.FrameCount; i++)
            {
                source.ReadFrame(i, f);
                sole = Mathf.Min(sole, Mathf.Min(f.Particle(man, P.LFoot).y, f.Particle(man, P.RFoot).y));
                top = Mathf.Max(top, f.Particle(man, P.Pelvis).y);
            }
            top -= sole;
            // (frames he strikes or is struck: none within 8 frames of a meeting he is in, so nothing mid-hit)
            var hit = new HashSet<int>();
            foreach (FightEvent e in source.Events)
                if (e.B == man && e.Harm > 0f) for (int d = -8; d <= 8; d++) hit.Add(e.Frame + d);
            int corner = source.Fighter(man).Corner;
            for (int i = 30; i < source.FrameCount - 1; i++)
            {
                source.ReadFrame(i, f);
                source.ReadFrame(i + 1, next);
                if (FrameFlags.State(f.Flags[man]) != FrameFlags.Up || hit.Contains(i)) continue;
                if (!FrameFlags.HasMain(f.Flags[man]) || !WeaponPlacement.Weapon(f.MainArms, man * 9, out Matrix4x4 sword)) continue;
                Vector3 pelvis = f.Particle(man, P.Pelvis);
                float hip = pelvis.y - sole;
                Vector3 lf = f.Particle(man, P.LFoot), rf = f.Particle(man, P.RFoot);
                float footL = lf.y - sole, footR = rf.y - sole, apart = Flat(lf - rf).magnitude;
                float nearest = 99f; Vector3 toFoe = Vector3.forward; float foeOff = 99f;
                for (int o = 0; o < source.FighterCount; o++)
                {
                    if (o == man || FrameFlags.State(f.Flags[o]) == FrameFlags.Out) continue;
                    float d = Flat(f.Particle(o, P.Pelvis) - pelvis).magnitude;
                    nearest = Mathf.Min(nearest, d);
                    if (source.Fighter(o).Corner != corner && d < foeOff) { foeOff = d; toFoe = Flat(f.Particle(o, P.Pelvis) - pelvis).normalized; }
                }
                if (nearest < 1.3f) continue;
                float moving = (next.Particle(man, P.Pelvis) - pelvis).magnitude / source.FrameSeconds;
                Vector3 blade = ((Vector3)sword.GetColumn(1)).normalized, grip = sword.GetColumn(3);
                Vector3 tip = grip + blade * 0.95f;
                float rise = Mathf.Asin(Mathf.Clamp(blade.y, -1f, 1f)) * Mathf.Rad2Deg;
                float shoulder = (f.Particle(man, P.LShoulder).y + f.Particle(man, P.RShoulder).y) * 0.5f;
                float reach = Flat(tip - pelvis).magnitude;
                Vector3 lh = f.Particle(man, P.LHand), rh = f.Particle(man, P.RHand);
                // (the hand farther up the blade: how far along it from the grip, and how far off its line)
                Vector3 up = Vector3.Dot(lh - grip, blade) > Vector3.Dot(rh - grip, blade) ? lh : rh;
                float along = Vector3.Dot(up - grip, blade), off = (up - grip - blade * along).magnitude;
                bool planted = Mathf.Max(footL, footR) < 0.06f;
                string common = string.Format(CultureInfo.InvariantCulture, "feet {0:0.00}/{1:0.00} m up, {2:0.00} m apart; pelvis {3:0.00} m (highest {4:0.00}); blade rising {5:0} deg; grip {6:0.00} m vs shoulders {7:0.00} m; nearest man {8:0.00} m; pelvis moving {9:0.00} m/s",
                    footL, footR, apart, hip, top, rise, grip.y - sole, shoulder - sole, nearest, moving);
                void Offer(string k, float score, string what)
                {
                    if (best.TryGetValue(k, out Pose had) && had.Score >= score) return;
                    best[k] = new Pose { Fight = fight, Frame = i, Man = man, Kind = what, Score = score, Pelvis = pelvis, Facing = toFoe, Sole = sole, Why = common };
                }
                if (i == guardFrame) Offer("guard", float.MaxValue, "low guard, blade raised diagonally (the first export's frame)");
                if (planted && moving < 1.2f && grip.y > shoulder - 0.08f && rise > 40f)
                    Offer("high", (grip.y - shoulder) * 2f + rise / 90f - reach * 0.8f - moving * 0.2f, "high guard (vom Tag): grip at or over the shoulder, blade up");
                if (along > 0.28f && off < 0.07f && Mathf.Max(footL, footR) < 0.1f)
                    Offer("halfsword", along - off * 3f - reach * 0.3f, "half-sword: a hand " + (along * 100f).ToString("0", CultureInfo.InvariantCulture) + " cm up the blade");
                if (apart > 0.7f && Mathf.Min(footL, footR) < 0.05f && Vector3.Dot(Flat(blade).normalized, toFoe) > 0.7f && Mathf.Abs(rise) < 35f && Vector3.Dot(Flat(tip - pelvis), toFoe) > 0.6f)
                    Offer("lunge", apart + Vector3.Dot(Flat(tip - pelvis), toFoe) * 0.5f - (hip > top * 0.97f ? 0.2f : 0f), "lunge / thrust: wide stance, the point driven at the foe");
            }
        }

        // ---- the frame

        private static string PickWhy = "";
        private static int _failed;

        private static int PickFrame(IFrameSource source, int man, int foe, out string why)
        {
            FrameBuffer f = source.CreateBuffer(), next = source.CreateBuffer();
            float ground = source.Arena != null ? source.Arena.GroundY : 0f;
            float top = 0f;
            float sole = float.MaxValue, nearest = float.MaxValue, farthest = 0f;
            for (int i = 0; i < source.FrameCount; i++)
            {
                source.ReadFrame(i, f);
                top = Mathf.Max(top, f.Particle(man, P.Pelvis).y - ground);
                sole = Mathf.Min(sole, Mathf.Min(f.Particle(man, P.LFoot).y, f.Particle(man, P.RFoot).y) - ground);
                if (foe >= 0) { float d = Flat(f.Particle(foe, P.Pelvis) - f.Particle(man, P.Pelvis)).magnitude; nearest = Mathf.Min(nearest, d); farthest = Mathf.Max(farthest, d); }
            }
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "[figure] the fight: pelvis highest {0:0.00} m, a foot's lowest {1:0.00} m, the foe {2:0.00} to {3:0.00} m off", top, sole, nearest, farthest));
            int best = -1; float bestScore = float.MinValue; string bestWhy = "";
            for (int i = 30; i < source.FrameCount - 1; i++)
            {
                source.ReadFrame(i, f);
                source.ReadFrame(i + 1, next);
                if (FrameFlags.State(f.Flags[man]) != FrameFlags.Up) continue;
                Vector3 pelvis = f.Particle(man, P.Pelvis);
                float hip = pelvis.y - ground;
                float footL = f.Particle(man, P.LFoot).y - ground - sole, footR = f.Particle(man, P.RFoot).y - ground - sole;
                float handL = f.Particle(man, P.LHand).y - pelvis.y, handR = f.Particle(man, P.RHand).y - pelvis.y;
                float apart = Flat(f.Particle(man, P.LFoot) - f.Particle(man, P.RFoot)).magnitude;
                float foeOff = foe >= 0 ? Flat(f.Particle(foe, P.Pelvis) - pelvis).magnitude : 99f;
                float moving = (next.Particle(man, P.Pelvis) - pelvis).magnitude / source.FrameSeconds;
                // (the weapon held up: its blade's way (the placement's y) rising, its grip not below the pelvis)
                if (!FrameFlags.HasMain(f.Flags[man]) || !WeaponPlacement.Weapon(f.MainArms, man * 9, out Matrix4x4 sword)) { _failed++; continue; }
                Vector3 blade = ((Vector3)sword.GetColumn(1)).normalized, grip = sword.GetColumn(3);
                float rise = blade.y, gripUp = grip.y - pelvis.y;
                // (the hard rules: up, both feet down, the foe off; the rest a score: hands high, the pelvis high, the stance, still)
                if (Mathf.Max(footL, footR) > 0.06f || foeOff < Mathf.Min(1.8f, farthest * 0.8f) || rise < 0.35f || gripUp < -0.15f) { _failed++; continue; }
                float score = rise * 1.5f + gripUp + hip / Mathf.Max(0.1f, top) - moving * 0.3f - Mathf.Abs(apart - 0.45f) + Mathf.Min(foeOff, 3f) * 0.2f;
                if (score > bestScore)
                {
                    bestScore = score; best = i;
                    bestWhy = string.Format(CultureInfo.InvariantCulture, "pelvis {0:0.00} m over the soles' lowest (its highest {1:0.00}), feet {2:0.00} and {3:0.00} m up and {4:0.00} m apart, the grip {5:0.00} m over the pelvis and the blade rising {6:0} degrees, the foe {7:0.00} m off, the pelvis moving {8:0.00} m/s",
                        hip - sole, top - sole, footL, footR, apart, gripUp, Mathf.Asin(Mathf.Clamp(rise, -1f, 1f)) * Mathf.Rad2Deg, foeOff, moving);
                }
            }
            if (best < 0) throw new InvalidOperationException("no frame of the fight passes the rules (" + _failed + " failed the feet, the foe's distance or the weapon)");
            why = bestWhy;
            PickWhy = bestWhy;
            return best;
        }

        // ---- what is drawn for him

        private sealed class Part
        {
            public string What, Mesh;
            public int Submesh;
            public Vector3[] Vertices;
            public int[] Triangles;
            public bool Skinned;
            public int FirstBone;
            /// <summary>A skinned part's vertices' bones of most weight.</summary>
            public int[] Bone;
        }

        private sealed class Sink : DrawTap.ISink
        {
            public readonly List<Part> Parts = new List<Part>();
            private readonly int _firstBone, _foeBone;
            private readonly List<Vector4> _bones = new List<Vector4>(), _weights = new List<Vector4>();
            public Sink(int firstBone, int foeBone = -1) { _firstBone = firstBone; _foeBone = foeBone; }

            public void Rigid(Mesh mesh, int submesh, Matrix4x4 matrix, string what)
            {
                if (mesh == null || submesh >= mesh.subMeshCount) return;
                Vector3[] v = Read(mesh, what);
                if (v == null) return;
                for (int i = 0; i < v.Length; i++) v[i] = matrix.MultiplyPoint3x4(v[i]);
                Parts.Add(new Part { What = what, Mesh = mesh.name, Submesh = submesh, Vertices = v, Triangles = mesh.GetTriangles(submesh) });
            }

            public void Skinned(Mesh mesh, int submesh, float[] rows, int firstBone, string what)
            {
                // (only his own: every other man of the call is someone else)
                if ((_firstBone >= 0 && firstBone != _firstBone && firstBone != _foeBone) || mesh == null || submesh >= mesh.subMeshCount) return;
                Vector3[] v = Read(mesh, what);
                if (v == null) return;
                mesh.GetUVs(2, _bones);
                mesh.GetUVs(3, _weights);
                if (_bones.Count != v.Length || _weights.Count != v.Length) { Debug.LogWarning("[figure] " + what + " " + mesh.name + ": no bones in uv2 and uv3"); return; }
                var dominant = new int[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    Vector4 b = _bones[i], w = _weights[i];
                    int most = 0;
                    for (int k = 1; k < 4; k++) if (w[k] > w[most]) most = k;
                    dominant[i] = (int)(b[most] + 0.5f);
                    Vector3 p = v[i], sum = Vector3.zero;
                    for (int k = 0; k < 4; k++)
                    {
                        float weight = w[k];
                        if (weight == 0f) continue;
                        int at = ((firstBone + (int)(b[k] + 0.5f)) * 3) * 4;
                        sum.x += weight * (rows[at] * p.x + rows[at + 1] * p.y + rows[at + 2] * p.z + rows[at + 3]);
                        sum.y += weight * (rows[at + 4] * p.x + rows[at + 5] * p.y + rows[at + 6] * p.z + rows[at + 7]);
                        sum.z += weight * (rows[at + 8] * p.x + rows[at + 9] * p.y + rows[at + 10] * p.z + rows[at + 11]);
                    }
                    v[i] = sum;
                }
                Parts.Add(new Part { What = what, Mesh = mesh.name, Submesh = submesh, Vertices = v, Triangles = mesh.GetTriangles(submesh), Skinned = true, FirstBone = firstBone, Bone = dominant });
            }

            private static Vector3[] Read(Mesh mesh, string what)
            {
                try { return mesh.vertices; }
                catch (Exception e) { Debug.LogWarning("[figure] " + what + " " + mesh.name + " not read: " + e.Message); return null; }
            }
        }

        // ---- the files

        private static void Write(string dir, string name, Sink sink, FrameBuffer at, int man, int pair, int foe, float ground, int frame, string fight, FighterInfo info, string because)
        {
            Vector3 pelvis = at.Particle(man, P.Pelvis), foePelvis = foe >= 0 ? at.Particle(foe, P.Pelvis) : new Vector3(1e6f, 0, 0);
            // (a pair: both men's, each part named for its man; the third and other men's left by distance as before)
            var kept = new List<(string Group, Part Part)>();
            var log = new StringBuilder();
            foreach (Part p in sink.Parts)
            {
                if (p.Triangles == null || p.Triangles.Length == 0) continue;
                Vector3 centre = Vector3.zero;
                // (his by where it is: a rigid part's used vertices' middle nearer him than the foe, within 1.6 m; a skinned one is his by its bones)
                var used = new HashSet<int>(p.Triangles);
                foreach (int i in used) centre += p.Vertices[i];
                centre /= used.Count;
                float mine = Flat(centre - pelvis).magnitude, theirs = Flat(centre - foePelvis).magnitude;
                bool foes = pair >= 0 && (p.Skinned ? p.FirstBone == pair * Rig.BoneCount : theirs < mine && theirs < 1.6f);
                bool his = foes || (p.Skinned ? p.FirstBone == man * Rig.BoneCount : mine < 1.6f && mine < theirs);
                if (his && !p.Skinned)
                    for (int o = 0; o < at.FighterCount; o++)
                        if (o != man && o != pair && Flat(centre - at.Particle(o, P.Pelvis)).magnitude < Mathf.Min(mine, theirs)) his = false;
                log.AppendFormat(CultureInfo.InvariantCulture, "{0} {1} [{2}] sub {3}: {4} tris, centre {5:0.00} m from him, {6:0.00} from the foe{7}\n", his ? "kept" : "left", p.What, p.Mesh, p.Submesh, p.Triangles.Length / 3, mine, theirs, p.Skinned ? " (skinned)" : "");
                if (his) foreach (var split in Split(p, at, foes ? pair : man)) kept.Add(pair >= 0 ? ((foes ? "foe-" : "knight-") + split.Group, split.Part) : split);
            }
            File.WriteAllText(Path.Combine(dir, name + "-parts.txt"), log.ToString());
            if (kept.Count == 0) throw new InvalidOperationException("nothing of his was drawn");
            // millimetres, his pelvis over the origin, the lowest point on y = 0; OBJ's right-handed axes: Unity's z turned about (the winding turned with it)
            float lowest = float.MaxValue;
            foreach (var (_, p) in kept) foreach (int i in p.Triangles) lowest = Mathf.Min(lowest, p.Vertices[i].y);
            Vector3 centreOf = pair >= 0 ? (pelvis + foePelvis) * 0.5f : pelvis;
            Vector3 origin = new Vector3(centreOf.x, lowest, centreOf.z);
            Vector3 Out(Vector3 v) { v -= origin; return new Vector3(v.x * 1000f, v.y * 1000f, -v.z * 1000f); }
            kept.Sort((x, y) => string.CompareOrdinal(x.Group, y.Group));
            var obj = new StringBuilder();
            obj.AppendLine("# " + name + ": " + info.Name + " of the replay '" + fight + "', frame " + frame + "; millimetres, Y up, feet on y = 0, his pelvis over x = z = 0");
            obj.AppendLine("# one group (o and g) a part; not watertight");
            int based = 1, triangles = 0;
            var stl = new List<Vector3>();
            var counts = new SortedDictionary<string, int>();
            Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
            string open = null;
            int piece = 0;
            foreach (var (group, p) in kept)
            {
                if (group != open) { obj.AppendLine("o " + group).AppendLine("g " + group); open = group; piece = 0; }
                obj.AppendLine("# " + p.What + " [" + p.Mesh + "] submesh " + p.Submesh + " (piece " + (piece++) + ")");
                // only the vertices its triangles use, renumbered
                var map = new Dictionary<int, int>();
                foreach (int i in p.Triangles)
                {
                    if (map.ContainsKey(i)) continue;
                    map[i] = based + map.Count;
                    Vector3 v = Out(p.Vertices[i]);
                    min = Vector3.Min(min, v); max = Vector3.Max(max, v);
                    obj.Append("v ").Append(F(v.x)).Append(' ').Append(F(v.y)).Append(' ').Append(F(v.z)).Append('\n');
                }
                for (int t = 0; t + 2 < p.Triangles.Length; t += 3)
                {
                    int a = p.Triangles[t], b = p.Triangles[t + 1], c = p.Triangles[t + 2];
                    obj.Append("f ").Append(map[a]).Append(' ').Append(map[c]).Append(' ').Append(map[b]).Append('\n');
                    stl.Add(Out(p.Vertices[a])); stl.Add(Out(p.Vertices[c])); stl.Add(Out(p.Vertices[b]));
                }
                based += map.Count;
                triangles += p.Triangles.Length / 3;
                counts[group] = (counts.TryGetValue(group, out int n) ? n : 0) + p.Triangles.Length / 3;
            }
            File.WriteAllText(Path.Combine(dir, name + ".obj"), obj.ToString());
            WriteStl(Path.Combine(dir, name + ".stl"), name, stl);
            var readme = new StringBuilder();
            readme.AppendLine("# " + name);
            readme.AppendLine();
            readme.AppendLine("A printed figure's mesh of " + info.Name + " (outfit '" + info.Dress?.Kind + "', design " + info.Dress?.Design + ": Gothic plate with a sallet, the knight/sallet set), exported from the game's own viewer");
            readme.AppendLine("by Hacs.Viewer.Editor.FigureExport (branch mac/figure-export): every mesh the viewer drew for him in one frame, skinned and placed as drawn.");
            readme.AppendLine();
            readme.AppendLine("- Fight: the replay '" + fight + "', frame " + frame + ".");
            readme.AppendLine("- Why this frame: " + because + ".");
            readme.AppendLine("- Units: millimetres, at real scale. Y up, the lowest point (the sabatons' soles) on y = 0, " + (pair >= 0 ? "the middle between the two men's pelvises" : "his pelvis") + " over x = z = 0. Right-handed (Unity's z turned about)." + (pair >= 0 ? " Two men: groups knight-* (the first knight) and foe-* (his opponent)." : ""));
            readme.AppendLine(string.Format(CultureInfo.InvariantCulture, "- Size: {0:0} mm wide (x), {1:0} mm tall (y), {2:0} mm deep (z); {3} triangles.", max.x - min.x, max.y - min.y, max.z - min.z, triangles));
            readme.AppendLine("- Files: " + name + ".obj (one object and group a part), " + name + ".stl (binary, all parts in one), " + name + "-front.png and " + name + "-threequarter.png (the frame in the game), " + name + "-parts.txt (every mesh drawn that frame, kept or left).");
            readme.AppendLine("- Not watertight: the parts are the game's open shells (plates, cloth, the loft), overlapping where they are worn. Repair and thicken before printing.");
            readme.AppendLine("- Parts: armour (the lofted plate, mail, edges and cloth), body (the loft's skin layer under it), feet (the sabatons), hands (the gauntlets), helmet (sallet, its pieces and plume), sidearm (the belt dagger and its sheath), weapon. No head or hands group of skin: the viewer draws no head mesh or bare hands for a man in a closed sallet and gauntlets, so none is drawn here.");
            readme.AppendLine("- Not in it: the cloth's sway the shader adds to a skirt or a tabard (a few centimetres at most), and the face's live expression.");
            readme.AppendLine();
            readme.AppendLine("Parts (OBJ groups), triangles:");
            foreach (var kv in counts) readme.AppendLine("- " + kv.Key + ": " + kv.Value);
            File.WriteAllText(Path.Combine(dir, "README.md"), readme.ToString());
            Debug.Log("[figure] wrote " + Path.Combine(dir, name + ".obj") + ": " + triangles + " triangles in " + counts.Count + " parts; " + string.Join(", ", counts.Keys));
        }

        /// <summary>
        /// A drawn piece as its parts: the lofted armour's triangles by their bones and places (the sabatons the feet's, or within 20 cm of a foot particle and
        /// below 8 cm over it; the gauntlets the forearms' within 14 cm of the hand), its body layer the body; anything else whole, by <see cref="GroupOf"/>.
        /// </summary>
        private static IEnumerable<(string Group, Part Part)> Split(Part p, FrameBuffer at, int man)
        {
            string whole = GroupOf(p);
            if (!p.Skinned || p.Bone == null) { yield return (whole, p); yield break; }
            Vector3 handL = at.Particle(man, P.LHand), handR = at.Particle(man, P.RHand), footL = at.Particle(man, P.LFoot), footR = at.Particle(man, P.RFoot);
            bool NearFoot(Vector3 m, Vector3 foot) => (m - foot).magnitude < 0.2f && m.y < foot.y + 0.08f;
            var lists = new Dictionary<string, List<int>>();
            for (int t = 0; t + 2 < p.Triangles.Length; t += 3)
            {
                int a = p.Triangles[t], b = p.Triangles[t + 1], c = p.Triangles[t + 2];
                int bone = p.Bone[a];
                Vector3 mid = (p.Vertices[a] + p.Vertices[b] + p.Vertices[c]) / 3f;
                string g = whole;
                if (bone == Rig.LFoot || bone == Rig.RFoot || NearFoot(mid, footL) || NearFoot(mid, footR)) g = whole == "body" ? "body" : "feet";
                else if ((bone == Rig.LForearm && (mid - handL).magnitude < 0.14f) || (bone == Rig.RForearm && (mid - handR).magnitude < 0.14f)) g = whole == "body" ? "body" : "hands";
                if (!lists.TryGetValue(g, out List<int> list)) lists[g] = list = new List<int>();
                list.Add(a); list.Add(b); list.Add(c);
            }
            foreach (var kv in lists)
                yield return (kv.Key, new Part { What = p.What, Mesh = p.Mesh, Submesh = p.Submesh, Vertices = p.Vertices, Triangles = kv.Value.ToArray(), Skinned = true, FirstBone = p.FirstBone, Bone = p.Bone });
        }

        /// <summary>The part a drawn piece is: by what drew it and its mesh's and material's names.</summary>
        private static string GroupOf(Part p)
        {
            string w = (p.What + " " + p.Mesh).ToLowerInvariant();
            if (w.StartsWith("armour:") || w.StartsWith("dress")) return w.StartsWith("armour:armour body") ? "body" : "armour";
            if (w.StartsWith("body")) return "body";
            if (w.StartsWith("head") || w.StartsWith("hair")) return "head";
            if (w.StartsWith("feet")) return "feet";
            if (w.StartsWith("handsfeet")) return "hands-feet";
            if (w.StartsWith("kit:"))
            {
                // (the helmet renderer's kit: its headgear and props the helmet, the sheathed sidearm on the belt its own)
                if (w.Contains(":sheath") || w.Contains(":hilt")) return "sidearm";
                if (w.Contains(":headgear") || w.Contains(":prop") || w.Contains("helm")) return "helmet";
                if (w.Contains("shield")) return "shield";
                return "weapon";
            }
            return "other";
        }

        private static void WriteStl(string path, string name, List<Vector3> corners)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                byte[] header = new byte[80];
                byte[] text = Encoding.ASCII.GetBytes((name + " mm, Y up").PadRight(80).Substring(0, 80));
                Array.Copy(text, header, 80);
                w.Write(header);
                w.Write((uint)(corners.Count / 3));
                for (int i = 0; i + 2 < corners.Count; i += 3)
                {
                    Vector3 a = corners[i], b = corners[i + 1], c = corners[i + 2];
                    Vector3 n = Vector3.Cross(b - a, c - a);
                    n = n.sqrMagnitude > 0 ? n.normalized : Vector3.zero;
                    foreach (Vector3 v in new[] { n, a, b, c }) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
                    w.Write((ushort)0);
                }
            }
        }

        private static string F(float x) => x.ToString("0.###", CultureInfo.InvariantCulture);

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        private static BattleViewer OpenScene()
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ViewerSceneBuilder.ScenePath);
            return UnityEngine.Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no BattleViewer in " + ViewerSceneBuilder.ScenePath);
        }

        private static void RunPerTick(Func<bool> step)
        {
            void Tick()
            {
                try
                {
                    if (step()) return;
                    EditorApplication.update -= Tick;
                    global::Hacs.Prefs.EditorArgs.Exit(0);
                }
                catch (Exception e)
                {
                    EditorApplication.update -= Tick;
                    Debug.LogError("[figure] " + e);
                    global::Hacs.Prefs.EditorArgs.Exit(1);
                }
            }
            EditorApplication.update += Tick;
        }

        private static string Argument(string name)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
