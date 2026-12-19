using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Sim;
using Hacs.Sim.Engine;
using UnityEditor;
using UnityEngine;

namespace Hacs.Viewer.Editor
{
    public static partial class FigureExport
    {
        /// <summary>-figureCavalryProbe: which spearmen brace against the Iron Pagoda (seed 1 each, 40 s): the most of his brace, whether the rider rides.</summary>
        public static void CavalryProbe()
        {
            string[] keys = (Argument("-figureSpears") ?? "hanLancer,bannerSpear,mingSpear,footSpear,azapSpear,mingBrigSpear").Split(',');
            foreach (string key in keys)
            {
                double most = 0; int mounted = 0, frames = 0; string horseStates = "";
                var seen = new HashSet<string>();
                try
                {
                    FigureHalfSword.Fight(1, CavalryEntry(key), 2400, (world, frame) =>
                    {
                        frames++;
                        foreach (Fighter f in world.Fighters)
                        {
                            if (f.Mount != null) { mounted++; if (seen.Add(f.Mount.State ?? "null")) horseStates += f.Mount.State + " "; }
                            else if (f.Brace != null) most = Math.Max(most, f.Brace.Share);
                        }
                    });
                    Debug.Log("[figure] probe " + key + ": " + frames + " frames, rider mounted " + mounted + " frames, horse states " + horseStates + ", spearman's brace at most " + most.ToString("0.00", CultureInfo.InvariantCulture));
                }
                catch (Exception e) { Debug.Log("[figure] probe " + key + ": " + e.Message); }
            }
            global::Hacs.Prefs.EditorArgs.Exit(0);
        }

        /// <summary>-figureArmourList: every armour set a versus kit may put a man in (kind, key, name, faction).</summary>
        public static void ArmourList()
        {
            var t = CSharpSim.Data.T;
            foreach (var set in Hacs.Sim.Outfits.PickableSets(t, new MemoTables()))
                Debug.Log("[figure] armour " + set.Kind + " | " + set.Key + " | " + set.Name + " | " + set.Faction);
            global::Hacs.Prefs.EditorArgs.Exit(0);
        }

        public const string Spearman = "mingBrigSpear";

        /// <summary>
        /// The versus: the Iron Pagoda (roster ironPagoda, Jin heavy armour, on his barded horse) against one spearman (roster mingBrigSpear, the Ming
        /// spearman, put in the Ming iron lamellar set: kit armour mingBrigandine/lamellar, on foot). The spearman's spear sets for horse (the brace).
        /// </summary>
        public static string CavalryEntry(string spear, bool lamellar = true) =>
            "{\"mode\":\"versus\",\"red\":[\"ironPagoda\"],\"blue\":[\"" + spear + "\"],\"kits\":{\"red\":{\"mounted\":true},\"blue\":{\"mounted\":false"
            + (lamellar ? ",\"armour\":{\"kind\":\"mingBrigandine\",\"key\":\"lamellar\"}" : "") + "}}}";

        private sealed class Charge
        {
            public int Seed, Frame, Rider, Spear, Hooves;
            public float Tip, Brace, Level, Aim, Speed, Score;
            public string Target;
            public LiveJsFrames Frames;
        }

        /// <summary>
        /// -figureCavalry: the Iron Pagoda charging a braced lamellar spearman, fought at each seed of -figureSeeds (default 1-8; 60 s each), every
        /// step weighed from the sim's world: the horse with 2 or more hooves down (under 6 cm: the ground is y = 0), the spearman braced
        /// (his brace in at least 0.8), his spear within 35 degrees of level (a set spear rises to a horse's chest) and pointing at the horse or the rider (within 20 degrees), its point 3 to 30 cm from the
        /// horse's body (its capsules) or the rider (his particles), all three up. The best -figureTake (3) frames, 30 frames apart or more, each
        /// exported as pagoda-SEED-frameN.obj and .stl into -figureOut (groups rider-*, horse-*, spearman-*), with the game's front and three-quarter
        /// view and README lines (pagoda-README.md).
        /// </summary>
        public static void CavalryPoses()
        {
            string outDir = Argument("-figureOut") ?? throw new ArgumentException("-figureOut <dir> is required");
            int take = int.Parse(Argument("-figureTake") ?? "3", CultureInfo.InvariantCulture);
            string spear = Argument("-figureSpear") ?? Spearman;
            var seeds = new List<int>();
            foreach (string part in (Argument("-figureSeeds") ?? "1-8").Split(','))
            {
                string[] r = part.Split('-');
                for (int k = int.Parse(r[0]); k <= int.Parse(r[r.Length - 1]); k++) seeds.Add(k);
            }
            Directory.CreateDirectory(outDir);
            BattleViewer viewer = OpenScene();
            var found = new List<Charge>();
            var log = new StringBuilder();
            foreach (int seed in seeds)
            {
                var steps = new List<Charge>();
                float lowestHoof = float.MaxValue;
                int braced = 0;
                FigureHalfSword.Fought fought = FigureHalfSword.Fight(seed, CavalryEntry(spear), 3600, (world, frame) =>
                {
                    Fighter rider = null, man = null;
                    foreach (Fighter f in world.Fighters) { if (f.Mount != null) rider = f; else man = f; }
                    if (rider == null || man == null) return;
                    Horse horse = rider.Mount;
                    var c = new Charge { Seed = seed, Frame = frame, Rider = world.Fighters.IndexOf(rider), Spear = world.Fighters.IndexOf(man), Brace = (float)(man.Brace?.Share ?? 0), Speed = (float)horse.Speed };
                    float[] hooves = new float[4];
                    int h = 0;
                    if (horse.Legs != null) foreach (var kv in horse.Legs) if (h < 4 && kv.Value?.Hoof != null) { hooves[h++] = (float)kv.Value.Hoof[1]; lowestHoof = Mathf.Min(lowestHoof, (float)kv.Value.Hoof[1]); }
                    c.Hooves = h; // (counted down after the fight, against the fight's lowest hoof)
                    steps.Add(c);
                    _hoofY[(seed, frame)] = hooves;
                    bool up = man.State == "up" && rider.State == "up" && horse.State == "up";
                    if (!up || man.Weapon?.Tip == null || man.Weapon.Dir == null) { c.Tip = float.NaN; return; }
                    if (c.Brace >= 0.8f) braced++;
                    Vector3 tip = V(man.Weapon.Tip), dir = V(man.Weapon.Dir).normalized;
                    c.Level = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;
                    float best = float.MaxValue; string what = "";
                    Vector3 nearest = Vector3.zero;
                    if (horse.Capsules != null)
                        foreach (Capsule cap in horse.Capsules)
                        {
                            Vector3 a = V(cap.A), b = V(cap.B), q = Closest(a, b, tip);
                            float d = (tip - q).magnitude - (float)cap.Radius;
                            if (d < best) { best = d; what = "horse " + (cap.Part ?? cap.Key); nearest = q; }
                        }
                    for (int p = 0; p < rider.X.Length / 3; p++)
                    {
                        Vector3 q = new Vector3((float)rider.X[p * 3], (float)rider.X[p * 3 + 1], (float)rider.X[p * 3 + 2]);
                        float d = (tip - q).magnitude - (float)rider.Radius[p];
                        if (d < best) { best = d; what = "rider " + PName(p); nearest = q; }
                    }
                    c.Tip = best; c.Target = what;
                    Vector3 to = nearest - tip;
                    c.Aim = to.sqrMagnitude > 1e-6f ? Vector3.Angle(dir, (nearest - (tip - dir * 1.5f)).normalized) : 0f;
                });
                int passed = 0, failHooves = 0, failLevel = 0, failAim = 0, failIn = 0, failFar = 0;
                float nearestTip = float.MaxValue; string nearestAt = "";
                foreach (Charge c in steps)
                {
                    if (float.IsNaN(c.Tip)) continue;
                    float[] hy = _hoofY[(seed, c.Frame)];
                    int down = 0;
                    for (int k = 0; k < c.Hooves; k++) if (hy[k] < 0.06f) down++;
                    c.Hooves = down;
                    if (c.Brace >= 0.8f)
                    {
                        // (why braced frames fail: each rule's count, and the nearest point of the fight)
                        if (down < 2) failHooves++;
                        if (Mathf.Abs(c.Level) > 35f) failLevel++;
                        if (c.Aim > 20f) failAim++;
                        if (c.Tip < 0.03f) failIn++;
                        if (c.Tip > 0.30f) failFar++;
                        if (c.Tip < nearestTip) { nearestTip = c.Tip; nearestAt = c.Frame + " (hooves at " + string.Join("/", Array.ConvertAll(hy, x => x.ToString("0.00", CultureInfo.InvariantCulture))) + " vs lowest " + lowestHoof.ToString("0.00", CultureInfo.InvariantCulture) + "; " + c.Target + ", level " + c.Level.ToString("0") + ", aim " + c.Aim.ToString("0") + ", hooves " + down + ")"; }
                    }
                    if (down < 2 || c.Brace < 0.8f || Mathf.Abs(c.Level) > 35f || c.Aim > 20f || c.Tip < 0.03f || c.Tip > 0.30f) continue;
                    passed++;
                    c.Frames = fought.Frames;
                    c.Score = down * 0.3f - Mathf.Abs(c.Tip - 0.12f) * 4f + Mathf.Min(c.Speed, 8f) * 0.15f - c.Aim * 0.02f - Mathf.Abs(c.Level) * 0.01f;
                    found.Add(c);
                }
                string line = "seed " + seed + ": " + fought.Frames.FrameCount + " frames; spearman braced (0.8+) " + braced + " frames; " + passed + " frames pass the rules; of the braced: hooves " + failHooves + ", level " + failLevel + ", aim " + failAim + ", through " + failIn + ", far " + failFar
                    + " fail; nearest point " + nearestTip.ToString("0.00", CultureInfo.InvariantCulture) + " m at frame " + nearestAt;
                Debug.Log("[figure] " + line);
                log.AppendLine(line);
            }
            found.Sort((x, y) => y.Score.CompareTo(x.Score));
            var picks = new List<Charge>();
            foreach (Charge c in found)
            {
                if (picks.Count >= take) break;
                bool near = false;
                foreach (Charge q in picks) if (q.Seed == c.Seed && Mathf.Abs(q.Frame - c.Frame) < 30) near = true;
                if (!near) picks.Add(c);
            }
            File.WriteAllText(Path.Combine(outDir, "pagoda-scan.txt"), log.ToString());
            if (picks.Count == 0) { Debug.Log("[figure] no cavalry frame passes"); global::Hacs.Prefs.EditorArgs.Exit(0); return; }
            ExportCharges(viewer, picks, outDir);
        }

        private static readonly Dictionary<(int, int), float[]> _hoofY = new Dictionary<(int, int), float[]>();

        private static Vector3 V(double[] a) => new Vector3((float)a[0], (float)a[1], (float)a[2]);

        private static Vector3 Closest(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 d = b - a;
            float t = d.sqrMagnitude > 1e-9f ? Mathf.Clamp01(Vector3.Dot(p - a, d) / d.sqrMagnitude) : 0f;
            return a + d * t;
        }

        private static string PName(int p) => p switch
        {
            Hacs.Sim.P.Head => "head", Hacs.Sim.P.Neck => "neck", Hacs.Sim.P.Pelvis => "pelvis", Hacs.Sim.P.LShoulder or Hacs.Sim.P.RShoulder => "shoulder",
            Hacs.Sim.P.LElbow or Hacs.Sim.P.RElbow => "elbow", Hacs.Sim.P.LHand or Hacs.Sim.P.RHand => "hand", Hacs.Sim.P.LHip or Hacs.Sim.P.RHip => "hip",
            Hacs.Sim.P.LKnee or Hacs.Sim.P.RKnee => "knee", _ => "foot",
        };

        /// <summary>Each pick: opened, drawn a while, the tap, the three men's (rider, horse, spearman) meshes written, the game's two views; then the README.</summary>
        private static void ExportCharges(BattleViewer viewer, List<Charge> picks, string outDir)
        {
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            var readme = new StringBuilder("# Iron Pagoda charging a braced lamellar spearman\n\n");
            readme.Append("Fought fresh on the C# sim: the versus entry, the Iron Pagoda (roster ironPagoda: Jin heavy armour, heavy spear, on his barded horse) against the Ming Spearman (roster mingBrigSpear) put in the Ming iron lamellar set (kit mingBrigandine/lamellar), the AI on both. ");
            readme.Append("Frames picked from the sim's own state each step: the horse's hooves, the spearman's brace (setpoint: the spear set for horse), his spear's tip and way, the horse's body capsules and the rider's particles.\n");
            readme.Append("Each OBJ: millimetres, Y up, the lowest point (hooves and soles) on y = 0, the middle between the horse and the spearman over x = z = 0; groups rider-*, horse-*, spearman-*; not watertight. The STL is all of it in one.\n");
            readme.Append("Re-export: -executeMethod Hacs.Viewer.Editor.FigureExport.CavalryPoses -figureOut DIR -figureSeeds S (needs graphics); the picks are the rules' best of those seeds.\n\n");
            int at = 0, warm = 0, phase = 0;
            string open = null;
            Sink sink = null;
            Charge now = null;
            FrameBuffer frame = null;
            viewer.AfterCameraPlaced = v =>
            {
                if (now == null) return;
                Alone(v.Drawn, now.Rider, now.Spear);
                Vector3 a = v.Drawn.Particle(now.Rider, P.Pelvis), b = v.Drawn.Particle(now.Spear, P.Pelvis);
                Vector3 mid = (a + b) * 0.5f;
                Vector3 across = Vector3.Cross(Vector3.up, Flat(b - a)).normalized;
                if (across.sqrMagnitude < 0.5f) across = Vector3.forward;
                Vector3 way = phase == 1 ? across : Quaternion.Euler(0f, 45f, 0f) * across;
                Vector3 look = new Vector3(mid.x, 1.1f, mid.z);
                Transform t = v.ViewCamera.transform;
                t.position = look + way * 6f + Vector3.up * 0.6f;
                t.LookAt(look);
                v.ViewCamera.fieldOfView = 40f;
            };
            RunPerTick(() =>
            {
                if (at >= picks.Count)
                {
                    viewer.AfterCameraPlaced = null;
                    viewer.ViewCamera.targetTexture = null;
                    target.Release();
                    File.WriteAllText(Path.Combine(outDir, "pagoda-README.md"), readme.ToString());
                    return false;
                }
                now = picks[at];
                string key = now.Seed.ToString(CultureInfo.InvariantCulture);
                if (open != key)
                {
                    viewer.Open(now.Frames);
                    viewer.Playback.Playing = false; viewer.Official = true;
                    open = key; warm = WarmTicks; phase = 0;
                    frame = now.Frames.CreateBuffer();
                }
                if (warm > 0)
                {
                    warm--;
                    viewer.Playback.SeekFrame(now.Frame);
                    viewer.DrawFrame();
                    System.Threading.Thread.Sleep(20);
                    return true;
                }
                viewer.Playback.SeekFrame(now.Frame);
                viewer.SnapCamera();
                string name = "pagoda-" + now.Seed + "-frame" + now.Frame;
                if (phase == 0)
                {
                    sink = new Sink(-1);
                    DrawTap.Sink = sink;
                    try { viewer.DrawFrame(); } finally { DrawTap.Sink = null; }
                    now.Frames.ReadFrame(now.Frame, frame);
                    readme.Append(WriteCharge(outDir, name, sink, frame, now));
                    phase = 1;
                    return true;
                }
                viewer.DrawFrame();
                viewer.ViewCamera.Render();
                var shot = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                RenderTexture.active = target;
                shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(outDir, name + "-game-" + (phase == 1 ? "front" : "threequarter") + ".png"), shot.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(shot);
                if (phase == 1) { phase = 2; return true; }
                phase = 0; at++;
                return true;
            });
        }

        /// <summary>The three men's parts as groups: rider-*, horse-* (body, barding, tack), spearman-*; written as OBJ and STL; the README's lines back.</summary>
        private static string WriteCharge(string dir, string name, Sink sink, FrameBuffer at, Charge c)
        {
            var kept = new List<(string Group, Part Part)>();
            var log = new StringBuilder();
            int[] men = { c.Rider, c.Spear };
            string[] who = { "rider", "spearman" };
            foreach (Part p in sink.Parts)
            {
                if (p.Triangles == null || p.Triangles.Length == 0) continue;
                string w = p.What;
                string group = null;
                if (w.StartsWith("horse"))
                {
                    if (p.FirstBone == c.Rider * HorseTackRenderer.BonesPerHorse)
                    {
                        // (the tack's submeshes by their material: armour's the barding, leather, cloth and the rest the tack; the mane and tail the body's, the reins the tack's)
                        string n = w.ToLowerInvariant();
                        string material = n.StartsWith("horsetack:") ? n.Substring("horsetack:".Length).Split(':')[0] : "";
                        group = w == "horse" ? "horse-body"
                            : n.StartsWith("horsehair") ? (n.Contains("rein") ? "horse-tack" : "horse-body")
                            : (material.Contains("armour") || material.Contains("steel") || material.Contains("lamell") || material.Contains("plate") || material.Contains("mail")) ? "horse-barding" : "horse-tack";
                        kept.Add((group, p));
                    }
                }
                else if (p.Skinned)
                {
                    for (int m = 0; m < 2; m++)
                        if (p.FirstBone == men[m] * Rig.BoneCount)
                        {
                            group = who[m];
                            foreach (var split in Split(p, at, men[m])) kept.Add((who[m] + "-" + split.Group, split.Part));
                        }
                }
                else
                {
                    // (a rigid part is the man's whose particles it comes nearest: a weapon by his hands, else by any of his)
                    bool weapon = GroupOf(p) == "weapon" || GroupOf(p) == "shield";
                    float best = float.MaxValue; int owner = -1;
                    var used = new HashSet<int>(p.Triangles);
                    for (int m = 0; m < 2; m++)
                    {
                        float d = float.MaxValue;
                        if (weapon)
                        {
                            // (a long shaft's few vertices are far from the hands on it: the nearest point of its triangles' edges)
                            Vector3 lh = at.Particle(men[m], P.LHand), rh = at.Particle(men[m], P.RHand);
                            for (int t = 0; t + 2 < p.Triangles.Length; t += 3)
                                for (int e = 0; e < 3; e++)
                                {
                                    Vector3 a = p.Vertices[p.Triangles[t + e]], b = p.Vertices[p.Triangles[t + (e + 1) % 3]];
                                    d = Mathf.Min(d, Mathf.Min((Closest(a, b, lh) - lh).magnitude, (Closest(a, b, rh) - rh).magnitude));
                                }
                        }
                        else foreach (int i in used) for (int q = 0; q < P.Count; q++) d = Mathf.Min(d, (p.Vertices[i] - at.Particle(men[m], q)).magnitude);
                        if (d < best) { best = d; owner = m; }
                    }
                    if (owner >= 0 && best < (weapon ? 0.3f : 0.5f))
                    {
                        string g = GroupOf(p);
                        // (the bare hands and feet drawn as one kind: each by its mesh's name)
                        if (g == "hands-feet") g = p.Mesh.ToLowerInvariant().Contains("hand") ? "hands" : "feet";
                        group = who[owner] + "-" + g;
                        kept.Add((group, p));
                    }
                }
                log.AppendLine((group ?? "left") + ": " + p.What + " [" + p.Mesh + "] sub " + p.Submesh + ", " + p.Triangles.Length / 3 + " tris" + (p.Skinned ? ", bones from " + p.FirstBone : ""));
            }
            File.WriteAllText(Path.Combine(dir, name + "-parts.txt"), log.ToString());
            float lowest = float.MaxValue;
            foreach (var (_, p) in kept) foreach (int i in p.Triangles) lowest = Mathf.Min(lowest, p.Vertices[i].y);
            Vector3 mid = (at.Particle(c.Rider, P.Pelvis) + at.Particle(c.Spear, P.Pelvis)) * 0.5f;
            Vector3 origin = new Vector3(mid.x, lowest, mid.z);
            Vector3 Out(Vector3 v) { v -= origin; return new Vector3(v.x * 1000f, v.y * 1000f, -v.z * 1000f); }
            kept.Sort((x, y) => string.CompareOrdinal(x.Group, y.Group));
            var obj = new StringBuilder();
            obj.AppendLine("# " + name + ": the Iron Pagoda charging a braced lamellar spearman, versus seed " + c.Seed + ", frame " + c.Frame + "; millimetres, Y up, hooves and soles on y = 0");
            obj.AppendLine("# groups rider-*, horse-*, spearman-*; not watertight");
            int based = 1, triangles = 0;
            var stl = new List<Vector3>();
            var counts = new SortedDictionary<string, int>();
            Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
            string open = null;
            foreach (var (group, p) in kept)
            {
                if (group != open) { obj.AppendLine("o " + group).AppendLine("g " + group); open = group; }
                obj.AppendLine("# " + p.What + " [" + p.Mesh + "] submesh " + p.Submesh);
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
                    int a = p.Triangles[t], b = p.Triangles[t + 1], cc = p.Triangles[t + 2];
                    obj.Append("f ").Append(map[a]).Append(' ').Append(map[cc]).Append(' ').Append(map[b]).Append('\n');
                    stl.Add(Out(p.Vertices[a])); stl.Add(Out(p.Vertices[cc])); stl.Add(Out(p.Vertices[b]));
                }
                based += map.Count;
                triangles += p.Triangles.Length / 3;
                counts[group] = (counts.TryGetValue(group, out int n) ? n : 0) + p.Triangles.Length / 3;
            }
            File.WriteAllText(Path.Combine(dir, name + ".obj"), obj.ToString());
            WriteStl(Path.Combine(dir, name + ".stl"), name, stl);
            Debug.Log("[figure] wrote " + Path.Combine(dir, name + ".obj") + ": " + triangles + " triangles; " + string.Join(", ", counts.Keys));
            var o = new StringBuilder();
            o.Append("## ").Append(name).Append("\n\n");
            o.AppendFormat(CultureInfo.InvariantCulture, "- Seed {0}, frame {1}. Hooves down: {2} of 4. The spearman braced ({3:0.00} of the stance in), his spear {4:0} degrees from level, its point {5:0} mm from the {6} (and {7:0} degrees off the line to it). The horse at {8:0.0} m/s.\n",
                c.Seed, c.Frame, c.Hooves, c.Brace, c.Level, c.Tip * 1000f, c.Target, c.Aim, c.Speed);
            o.AppendFormat(CultureInfo.InvariantCulture, "- Size: {0:0} mm wide (x), {1:0} mm tall (y), {2:0} mm deep (z); {3} triangles.\n", max.x - min.x, max.y - min.y, max.z - min.z, triangles);
            o.Append("- Files: ").Append(name).Append(".obj, .stl, -mesh-front.png, -mesh-threequarter.png (the exported mesh), -game-front.png, -game-threequarter.png (the game at that frame), -parts.txt.\n");
            o.Append("- Groups, triangles: ");
            bool first = true;
            foreach (var kv in counts) { o.Append(first ? "" : ", ").Append(kv.Key).Append(' ').Append(kv.Value); first = false; }
            o.Append(".\n\n");
            return o.ToString();
        }
    }
}
