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
    ///       [-figureFight duel] [-figureKind knight] [-figureFrame N] [-figureName sallet-knight]
    /// The frame, unless given, is the one the rules below like best: he is up (not down or out), his pelvis near its highest, both feet on the ground,
    /// both hands well above his pelvis (the weapon held up), the foe at least 2.4 m off, the pelvis still. Needs a graphics device (no -nographics);
    /// exits the editor itself. -figureList logs every replay's men and their outfits.
    /// </summary>
    public static class FigureExport
    {
        private const int Width = 1200, Height = 1600;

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
            EditorApplication.Exit(0);
        }

        public static void Run()
        {
            string outDir = Argument("-figureOut") ?? throw new ArgumentException("-figureOut <dir> is required");
            string fight = Argument("-figureFight") ?? "duel";
            string kind = Argument("-figureKind") ?? "knight";
            string name = Argument("-figureName") ?? "sallet-knight";
            Directory.CreateDirectory(outDir);
            BattleViewer viewer = OpenScene();
            int replay = -1;
            for (int r = 0; r < viewer.ReplayCount; r++) if (viewer.ReplayName(r) == fight) replay = r;
            if (replay < 0) throw new InvalidOperationException("no replay " + fight);
            viewer.Open(replay);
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
            var sink = new Sink(man * Rig.BoneCount);
            RunPerTick(() =>
            {
                if (views.Count == 0)
                {
                    viewer.AfterCameraPlaced = null;
                    viewer.ViewCamera.targetTexture = null;
                    target.Release();
                    Write(outDir, name, sink, at, man, foe, ground, frame, fight, info, because);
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
            private readonly int _firstBone;
            private readonly List<Vector4> _bones = new List<Vector4>(), _weights = new List<Vector4>();
            public Sink(int firstBone) { _firstBone = firstBone; }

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
                if (firstBone != _firstBone || mesh == null || submesh >= mesh.subMeshCount) return;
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

        private static void Write(string dir, string name, Sink sink, FrameBuffer at, int man, int foe, float ground, int frame, string fight, FighterInfo info, string because)
        {
            Vector3 pelvis = at.Particle(man, P.Pelvis), foePelvis = foe >= 0 ? at.Particle(foe, P.Pelvis) : new Vector3(1e6f, 0, 0);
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
                bool his = p.Skinned || (mine < 1.6f && mine < theirs);
                log.AppendFormat(CultureInfo.InvariantCulture, "{0} {1} [{2}] sub {3}: {4} tris, centre {5:0.00} m from him, {6:0.00} from the foe{7}\n", his ? "kept" : "left", p.What, p.Mesh, p.Submesh, p.Triangles.Length / 3, mine, theirs, p.Skinned ? " (skinned)" : "");
                if (his) foreach (var split in Split(p, at, man)) kept.Add(split);
            }
            File.WriteAllText(Path.Combine(dir, name + "-parts.txt"), log.ToString());
            if (kept.Count == 0) throw new InvalidOperationException("nothing of his was drawn");
            // millimetres, his pelvis over the origin, the lowest point on y = 0; OBJ's right-handed axes: Unity's z turned about (the winding turned with it)
            float lowest = float.MaxValue;
            foreach (var (_, p) in kept) foreach (int i in p.Triangles) lowest = Mathf.Min(lowest, p.Vertices[i].y);
            Vector3 origin = new Vector3(pelvis.x, lowest, pelvis.z);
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
            readme.AppendLine("- Units: millimetres, at real scale. Y up, the lowest point (the sabatons' soles) on y = 0, his pelvis over x = z = 0. Right-handed (Unity's z turned about).");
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
                    EditorApplication.Exit(0);
                }
                catch (Exception e)
                {
                    EditorApplication.update -= Tick;
                    Debug.LogError("[figure] " + e);
                    EditorApplication.Exit(1);
                }
            }
            EditorApplication.update += Tick;
        }

        private static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
