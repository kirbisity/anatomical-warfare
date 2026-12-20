using System;
using System.Collections.Generic;

namespace Hacs.Menu.Setup
{
    /// <summary>One change a slider makes to a bone's patch of skin (src/facecustom/solver.js faceMove / faceTurn / faceGrow).</summary>
    public sealed class BoneChange
    {
        public string Bone;
        /// <summary>0 move, 1 turn, 2 grow.</summary>
        public int Kind;
        public double X, Y, Z;
        /// <summary>For a turn: 'x' (in the face's plane) or 'z' (in profile), and the angle in radians.</summary>
        public char Axis;
        public double Angle;
        /// <summary>The landmark or bone a turn or growth is about (null: the bone's own place).</summary>
        public string About;
        /// <summary>For a paired bone: only this side (L the fighter's left, R the right); none, both.</summary>
        public char Side;
    }

    /// <summary>One facial bone: the landmark it sits on, how far its patch of skin reaches (unit radii along x, y, z), and whether there is one each side.</summary>
    public sealed class FaceBone
    {
        public string At;
        public double[] Reach;
        public bool Paired;
    }

    /// <summary>
    /// The face customiser's solver (src/facecustom/solver.js): a made face's sliders as a change of the head's points. The rig is a set of facial bones, each a place
    /// on the face with a patch of skin that follows it; a slider is a blend shape built on them; sliders talk to their neighbours through a coupling table, and three
    /// macro sliders (age, balance, emphasis) drive many at once. The change is added as a flow of small steps so no step folds the mesh whatever the slider's value.
    /// Plain arrays in the head's unit space (x forward, y up, z to the fighter's left, the head's radius 1), no engine types, so a test reads it as the head will.
    /// The fight's expressions on a made face are in FaceExpressions.cs (the same class, partial).
    /// </summary>
    public static partial class FaceSolver
    {
        // ---- landmarks --------------------------------------------------------------------------------------------------

        /// <summary>The photo atlas's places the landmarks are read at (photoface.js PHOTO_ATLAS).</summary>
        public const double AtlasEyeU = 0.0668, AtlasEyeRow = 0.44, AtlasMouthRow = 0.70;

        /// <summary>The landmarks in the source's order, each its place on the atlas: [share round from the face's middle, row down from the crown] (FACE_LANDMARK_PLACES).</summary>
        public static readonly IReadOnlyList<KeyValuePair<string, double[]>> LandmarkPlaces = new[]
        {
            Place("nasion", 0, 0.42), Place("noseTip", 0, 0.583), Place("subnasale", 0, 0.616), Place("alar", 0.033, 0.596),
            Place("eye", AtlasEyeU, AtlasEyeRow), Place("browMid", AtlasEyeU, 0.385), Place("browIn", 0.03, 0.39), Place("browOut", 0.11, 0.39),
            Place("cheekbone", 0.14, 0.5), Place("cheek", 0.105, 0.64),
            Place("mouth", 0, AtlasMouthRow), Place("mouthCorner", 0.05, AtlasMouthRow), Place("lipUpper", 0, 0.675), Place("lipLower", 0, 0.725),
            Place("fold", 0, 0.77), Place("chin", 0, 0.82), Place("menton", 0, 0.87), Place("jawCorner", 0.22, 0.82), Place("jowl", 0.11, 0.8),
        };

        private static KeyValuePair<string, double[]> Place(string name, double u, double row) => new KeyValuePair<string, double[]>(name, new[] { u, row });

        /// <summary>The head model's landmarks (FACE_LANDMARKS), for a head given without its own: unit space, in the source's order.</summary>
        public static Dictionary<string, double[]> HeadModelLandmarks() => new Dictionary<string, double[]>
        {
            ["nasion"] = new[] { 1.089, 0.02, 0 }, ["noseTip"] = new[] { 1.332, -0.385, 0 }, ["subnasale"] = new[] { 1.12, -0.5, 0 }, ["alar"] = new[] { 1.03, -0.36, 0.21 },
            ["eye"] = new[] { 0.965, -0.07, 0.365 }, ["browMid"] = new[] { 1.061, 0.191, 0.462 }, ["browIn"] = new[] { 1.09, 0.15, 0.24 }, ["browOut"] = new[] { 0.85, 0.16, 0.68 },
            ["cheekbone"] = new[] { 0.7, -0.16, 0.74 }, ["cheek"] = new[] { 0.87, -0.55, 0.58 },
            ["mouth"] = new[] { 1.099, -0.72, 0 }, ["mouthCorner"] = new[] { 1.04, -0.768, 0.294 }, ["lipUpper"] = new[] { 1.15, -0.67, 0 }, ["lipLower"] = new[] { 1.15, -0.8, 0 },
            ["fold"] = new[] { 1.128, -0.904, 0 }, ["chin"] = new[] { 1.166, -1.02, 0 }, ["menton"] = new[] { 1.1, -1.18, 0 }, ["jawCorner"] = new[] { 0.2, -0.6, 0.76 }, ["jowl"] = new[] { 0.8, -0.86, 0.52 },
        };

        /// <summary>
        /// A head's landmarks from its points (faceLandmarks): <paramref name="points"/> flat [x, y, z, ...] in unit space, <paramref name="uvs"/> flat, the atlas's (u 0.5 the
        /// face's middle, v 1 the crown). The left side's (z >= 0); the right's are their mirror. The nose's tip is the point of the middle line standing furthest forward.
        /// </summary>
        public static Dictionary<string, double[]> LandmarksOf(double[] points, double[] uvs)
        {
            var marks = new Dictionary<string, double[]>();
            int count = uvs.Length / 2;
            foreach (KeyValuePair<string, double[]> place in LandmarkPlaces)
            {
                double du = place.Value[0], row = place.Value[1];
                int best = 0;
                double least = double.PositiveInfinity;
                for (int v = 0; v < count; v++)
                {
                    double a = 2 * (uvs[v * 2] - 0.5 - du), b = uvs[v * 2 + 1] - (1 - row);
                    double miss = a * a + b * b;
                    if (miss < least) { best = v; least = miss; }
                }
                marks[place.Key] = new[] { points[best * 3], points[best * 3 + 1], du == 0 ? 0 : Math.Abs(points[best * 3 + 2]) };
            }
            for (int v = 0; v < count; v++)
            {
                double row = 1 - uvs[v * 2 + 1];
                if (Math.Abs(uvs[v * 2] - 0.5) > 1e-4 || row < AtlasEyeRow || row > AtlasMouthRow - 0.04) continue;
                if (points[v * 3] > marks["noseTip"][0]) marks["noseTip"] = new[] { points[v * 3], points[v * 3 + 1], 0 };
            }
            return marks;
        }

        private static double[] Mid(double[] a, double[] b, double share) => new[] { a[0] + (b[0] - a[0]) * share, a[1] + (b[1] - a[1]) * share, a[2] + (b[2] - a[2]) * share };

        /// <summary>The landmarks plus those made of others: the bridge's middle, the nose's, the jaw's hinge and its middle (derivedMarks).</summary>
        public static Dictionary<string, double[]> WithDerived(Dictionary<string, double[]> marks)
        {
            var o = new Dictionary<string, double[]>(marks)
            {
                ["bridge"] = Mid(marks["nasion"], marks["noseTip"], 0.45),
                ["noseMid"] = Mid(marks["nasion"], marks["subnasale"], 0.6),
                ["noseRoot"] = new[] { marks["alar"][0] - 0.05, marks["alar"][1], 0 },
                ["hinge"] = new[] { marks["jawCorner"][0] - 0.05, marks["cheekbone"][1] - 0.05, 0 },
                ["jawMid"] = new[] { marks["chin"][0] - 0.3, marks["chin"][1] + 0.12, 0 },
            };
            return o;
        }

        // ---- the bones --------------------------------------------------------------------------------------------------

        private static FaceBone B(string at, double rx, double ry, double rz, bool paired = false) => new FaceBone { At = at, Reach = new[] { rx, ry, rz }, Paired = paired };

        /// <summary>The facial bones (FACE_BONES).</summary>
        public static readonly IReadOnlyDictionary<string, FaceBone> Bones = new Dictionary<string, FaceBone>
        {
            ["brow"] = B("browMid", 0.3, 0.1, 0.26, true), ["browIn"] = B("browIn", 0.3, 0.09, 0.12, true), ["browOut"] = B("browOut", 0.3, 0.09, 0.15, true),
            ["eye"] = B("eye", 0.22, 0.085, 0.15, true), ["nasion"] = B("nasion", 0.25, 0.1, 0.1), ["bridge"] = B("bridge", 0.22, 0.15, 0.09),
            ["nose"] = B("noseMid", 0.3, 0.2, 0.17), ["tip"] = B("noseTip", 0.14, 0.11, 0.12), ["alar"] = B("alar", 0.12, 0.085, 0.085, true),
            ["cheekbone"] = B("cheekbone", 0.35, 0.2, 0.26, true), ["cheek"] = B("cheek", 0.3, 0.2, 0.2, true),
            ["mouth"] = B("mouth", 0.22, 0.12, 0.3), ["corner"] = B("mouthCorner", 0.15, 0.08, 0.1, true),
            ["lipUpper"] = B("lipUpper", 0.14, 0.05, 0.24), ["lipLower"] = B("lipLower", 0.14, 0.055, 0.22), ["lips"] = B("mouth", 0.16, 0.09, 0.26),
            ["jawSide"] = B("jawCorner", 0.4, 0.3, 0.28, true), ["jaw"] = B("jawMid", 0.5, 0.3, 0.6), ["jowl"] = B("jowl", 0.25, 0.14, 0.16, true),
            ["chin"] = B("chin", 0.2, 0.13, 0.2), ["chinTip"] = B("menton", 0.32, 0.17, 0.32), ["fold"] = B("fold", 0.15, 0.05, 0.18),
        };

        private static BoneChange Move(string bone, double x, double y, double z) => new BoneChange { Bone = bone, Kind = 0, X = x, Y = y, Z = z };
        private static BoneChange Turn(string bone, char axis, double angle, string about = null) => new BoneChange { Bone = bone, Kind = 1, Axis = axis, Angle = angle, About = about };
        private static BoneChange Grow(string bone, double x, double y, double z, string about = null) => new BoneChange { Bone = bone, Kind = 2, X = x, Y = y, Z = z, About = about };

        /// <summary>The blend shapes (FACE_SCULPT): what each slider does at its full throw (255; 0 is the opposite), as bone changes, in the source's order.</summary>
        public static readonly IReadOnlyList<KeyValuePair<string, BoneChange[]>> Sculpt = new[]
        {
            Shape("browHeight", Move("brow", 0.01, 0.085, 0)),
            Shape("browInner", Move("browIn", 0, 0.07, 0)),
            Shape("browOuter", Move("browOut", 0, 0.07, 0)),
            Shape("eyePosition", Move("eye", 0, 0.06, 0)),
            Shape("eyeSize", Grow("eye", 0, 0.55, 0.5)),
            Shape("eyeSlant", Turn("eye", 'x', 0.32)),
            Shape("eyeSpacing", Move("eye", 0, 0, 0.065)),
            Shape("bridgeDepth", Move("bridge", 0.085, 0, 0), Move("nasion", 0.035, 0, 0)),
            Shape("bridgeLength", Move("nasion", 0, 0.07, 0)),
            Shape("nosePosition", Move("nose", 0, 0.07, 0)),
            Shape("noseHeight", Grow("nose", 0, 0.4, 0, "nasion")),
            Shape("noseProtrusion", Move("tip", 0.13, 0, 0), Move("alar", 0.03, 0, 0)),
            Shape("noseSlant", Turn("tip", 'z', 0.45, "noseRoot")),
            Shape("nostrilWidth", Move("alar", 0, 0, 0.065)),
            Shape("nostrilSize", Grow("alar", 0.4, 0.5, 0.5)),
            Shape("nostrilSlant", Turn("alar", 'x', 0.45)),
            Shape("cheekHeight", Move("cheekbone", 0, 0.08, 0)),
            Shape("cheekDepth", Move("cheekbone", 0.06, 0, 0.045)),
            Shape("cheekWidth", Move("cheekbone", -0.01, 0, 0.085)),
            Shape("mouthPosition", Move("mouth", 0, 0.065, 0)),
            Shape("mouthWidth", Grow("mouth", 0, 0, 0.4)),
            Shape("mouthProtrusion", Move("mouth", 0.08, 0, 0)),
            Shape("mouthSlant", Move("corner", 0, 0.055, 0)),
            Shape("lipThickness", Grow("lips", 0, 0.32, 0)),
            Shape("lipFullness", Move("lipUpper", 0.045, 0, 0), Move("lipLower", 0.05, 0, 0)),
            Shape("lipSize", Grow("lips", 0.25, 0.45, 0.35)),
            Shape("jawWidth", Move("jawSide", 0, 0, 0.11)),
            Shape("jawProtrusion", Move("jaw", 0.1, 0, 0)),
            Shape("jawContour", Move("jawSide", 0.02, -0.09, 0.04)),
            Shape("chinLength", Move("chinTip", 0, -0.08, 0)),
            Shape("chinHeight", Move("chin", 0, 0.06, 0)),
            Shape("chinWidth", Grow("chin", 0, 0, 0.7)),
            Shape("chinProtrusion", Move("chin", 0.1, 0, 0)),
            Shape("chinDepth", Move("fold", -0.04, 0, 0), Move("chin", 0.02, 0, 0)),
            Shape("age", Move("jowl", 0, -0.06, 0.02), Move("cheek", -0.025, -0.03, 0), Move("tip", 0.01, -0.03, 0), Move("browOut", 0, -0.025, 0), Grow("eye", 0, -0.15, -0.05)),
            Shape("gender", Move("brow", -0.02, 0.02, 0), Move("cheek", 0.015, 0, 0.01), Move("jawSide", 0, 0.02, -0.05), Grow("chin", 0, 0, -0.3)),
            Shape("emphasis", Move("tip", 0.06, 0, 0), Move("bridge", 0.02, 0, 0), Move("brow", 0.03, 0, 0), Move("eye", -0.02, 0, 0), Move("cheekbone", 0.02, 0, 0.025),
                Move("lipUpper", 0.02, 0, 0), Move("lipLower", 0.02, 0, 0), Move("chin", 0.035, 0, 0), Move("jawSide", 0, 0, 0.03)),
        };

        private static KeyValuePair<string, BoneChange[]> Shape(string id, params BoneChange[] changes) => new KeyValuePair<string, BoneChange[]>(id, changes);

        private static bool IsMacro(string id) => id == "age" || id == "gender" || id == "emphasis";

        // ---- macros, throw and coupling ----------------------------------------------------------------------------------

        /// <summary>The age macro's pull on the other sliders (a share of the macro's own offset added to each: FACE_MACROS.age).</summary>
        public static readonly IReadOnlyDictionary<string, double> AgePulls = new Dictionary<string, double>
        {
            ["lipThickness"] = -0.5, ["lipFullness"] = -0.3, ["noseHeight"] = 0.2, ["mouthSlant"] = -0.3, ["chinDepth"] = 0.3, ["cheekDepth"] = 0.15,
        };

        /// <summary>The balance macro's pull (FACE_MACROS.gender).</summary>
        public static readonly IReadOnlyDictionary<string, double> GenderPulls = new Dictionary<string, double>
        {
            ["lipFullness"] = 0.35, ["noseProtrusion"] = -0.2, ["chinProtrusion"] = -0.25, ["jawContour"] = -0.4, ["eyeSize"] = 0.2, ["bridgeDepth"] = -0.2, ["browHeight"] = 0.2,
        };

        /// <summary>The emphasis also multiplies every other slider's departure from neutral by 2^(gain x its offset).</summary>
        public const double EmphasisGain = 1;

        /// <summary>FACE_THROW.cube and macroCube: a slider's response is its offset plus cube times its cube.</summary>
        public const double ThrowCube = 3, ThrowMacroCube = 1;

        public static double Throw(double offset, double cube = ThrowCube) => offset * (1 + cube * offset * offset);

        /// <summary>One cross-talk: `Weight` of slider `From`'s offset is added to slider `To`'s (and the same the other way where `Mutual`).</summary>
        public sealed class Couple
        {
            public string From, To;
            public double Weight;
            public bool Mutual;
        }

        private static Couple C(string from, string to, double weight, bool mutual = false) => new Couple { From = from, To = to, Weight = weight, Mutual = mutual };

        /// <summary>The cross-talk between neighbouring features (FACE_COUPLING).</summary>
        public static readonly IReadOnlyList<Couple> Coupling = new[]
        {
            C("browHeight", "bridgeDepth", 0.1), C("browInner", "bridgeDepth", 0.06), C("browHeight", "eyePosition", 0.08, true), C("eyeSpacing", "bridgeDepth", -0.06),
            C("eyeSpacing", "nostrilWidth", 0.05), C("cheekHeight", "eyePosition", 0.06), C("cheekDepth", "eyeSize", -0.05), C("noseProtrusion", "bridgeDepth", 0.12),
            C("noseHeight", "mouthPosition", -0.08), C("nostrilWidth", "mouthWidth", 0.06, true), C("mouthProtrusion", "lipFullness", 0.1, true), C("mouthWidth", "cheekDepth", -0.05),
            C("jawWidth", "cheekWidth", 0.12, true), C("jawWidth", "chinWidth", 0.15, true), C("jawProtrusion", "chinProtrusion", 0.15, true), C("jawProtrusion", "mouthProtrusion", 0.1),
            C("chinLength", "jawContour", 0.08),
        };

        /// <summary>The most any one coupling may weigh (FACE_COUPLING_MOST).</summary>
        public const double CouplingMost = 0.2;

        /// <summary>The slider drives a face comes to (faceDrives): each shape slider's own offset, the macros' pulls and the coupling added, times the emphasis. By sculpt id.</summary>
        public static Dictionary<string, double> Drives(FaceSculpt face)
        {
            var offset = new Dictionary<string, double>();
            foreach (string id in FaceSculpt.ShapeIds)
                offset[id] = id == "ethnicity" ? 0 : Throw(FaceSculpt.Offset(face.Sliders[id]), id == "age" || id == "gender" ? ThrowMacroCube : ThrowCube);
            var drives = new Dictionary<string, double>();
            double gain = Math.Pow(2, EmphasisGain * FaceSculpt.Offset(face.Sliders["emphasis"]));
            foreach (KeyValuePair<string, BoneChange[]> s in Sculpt)
            {
                string id = s.Key;
                if (IsMacro(id)) { drives[id] = offset[id]; continue; }
                AgePulls.TryGetValue(id, out double a);
                GenderPulls.TryGetValue(id, out double g);
                drives[id] = offset[id] + a * offset["age"] + g * offset["gender"];
            }
            foreach (Couple c in Coupling)
            {
                drives[c.To] += c.Weight * offset[c.From];
                if (c.Mutual) drives[c.From] += c.Weight * offset[c.To];
            }
            foreach (KeyValuePair<string, BoneChange[]> s in Sculpt) if (!IsMacro(s.Key)) drives[s.Key] *= gain;
            return drives;
        }

        /// <summary>The coupling as a matrix over the shape sliders (rows the slider driven, columns the slider moved): the identity plus the table (couplingMatrix).</summary>
        public static double[][] CouplingMatrix(out List<string> ids)
        {
            ids = new List<string>();
            foreach (KeyValuePair<string, BoneChange[]> s in Sculpt) if (!IsMacro(s.Key)) ids.Add(s.Key);
            var matrix = new double[ids.Count][];
            for (int r = 0; r < ids.Count; r++) { matrix[r] = new double[ids.Count]; matrix[r][r] = 1; }
            foreach (Couple c in Coupling)
            {
                matrix[ids.IndexOf(c.To)][ids.IndexOf(c.From)] += c.Weight;
                if (c.Mutual) matrix[ids.IndexOf(c.From)][ids.IndexOf(c.To)] += c.Weight;
            }
            return matrix;
        }

        // ---- the flow ---------------------------------------------------------------------------------------------------

        /// <summary>FACE_FLOW: the step's steepness, the most steps, where the patches fade out behind the ear, the most strain on a patch, and the weight under which a patch is none.</summary>
        public const double FlowSteep = 0.3, FlowStrain = 9, FlowCut = 9, FrontBehind = -0.25, FrontAhead = 0.3;
        public const int FlowMost = 40;

        internal sealed class Instance
        {
            public double Cx, Cy, Cz, Ix, Iy, Iz, Px, Py, Pz, A, B, C;
            public bool Mirror, Single;
            public int Kind;
            public bool AxisZ;
        }

        private static Instance InstanceOf(BoneChange change, double amount, Dictionary<string, double[]> marks, bool mirror, bool single)
        {
            FaceBone bone = Bones[change.Bone];
            double[] centre = marks[bone.At];
            double[] about = change.About != null ? marks[change.About] : centre;
            var i = new Instance
            {
                Cx = centre[0], Cy = centre[1], Cz = centre[2], Ix = 1 / bone.Reach[0], Iy = 1 / bone.Reach[1], Iz = 1 / bone.Reach[2],
                Px = about[0], Py = about[1], Pz = change.About != null ? about[2] : centre[2], Mirror = mirror, Single = single, Kind = change.Kind,
            };
            if (change.Kind == 1)
            {
                i.AxisZ = change.Axis == 'z';
                i.A = (i.AxisZ ? 1 : -1) * change.Angle * amount;
            }
            else { i.A = change.X * amount; i.B = change.Y * amount; i.C = change.Z * amount; }
            return i;
        }

        private sealed class Driven
        {
            public BoneChange[] Changes;
            public double Amount;
        }

        private static List<Instance> InstancesOf(List<Driven> driven, Dictionary<string, double[]> marks)
        {
            var list = new List<Instance>();
            foreach (Driven d in driven)
                foreach (BoneChange change in d.Changes)
                {
                    if (!Bones[change.Bone].Paired) list.Add(InstanceOf(change, d.Amount, marks, false, false));
                    else
                    {
                        if (change.Side != 'R') list.Add(InstanceOf(change, d.Amount, marks, false, change.Side != '\0'));
                        if (change.Side != 'L') list.Add(InstanceOf(change, d.Amount, marks, true, change.Side != '\0'));
                    }
                }
            return list;
        }

        private static double Smooth(double low, double high, double x)
        {
            double t = Math.Min(1, Math.Max(0, (x - low) / (high - low)));
            return t * t * (3 - 2 * t);
        }

        /// <summary>Adds to out[at..at+2] what the instances move the point (x, y, z) by (addMoves).</summary>
        private static void AddMoves(List<Instance> instances, double x, double y, double z, double[] outp, int at)
        {
            double front = Smooth(FrontBehind, FrontAhead, x);
            if (front <= 0) return;
            double mx = 0, my = 0, mz = 0;
            for (int k = 0; k < instances.Count; k++)
            {
                Instance bone = instances[k];
                double sz = bone.Mirror ? -z : z;
                double dx = (x - bone.Cx) * bone.Ix, dy = (y - bone.Cy) * bone.Iy, dz = (sz - bone.Cz) * bone.Iz;
                double far = dx * dx + dy * dy + dz * dz;
                if (far > FlowCut) continue;
                double weight = Math.Exp(-far);
                double vx, vy, vz;
                if (bone.Kind == 0) { vx = bone.A; vy = bone.B; vz = bone.C; }
                else if (bone.Kind == 1)
                {
                    if (bone.AxisZ) { vx = -bone.A * (y - bone.Py); vy = bone.A * (x - bone.Px); vz = 0; }
                    else { vx = 0; vy = -bone.A * (sz - bone.Pz); vz = bone.A * (y - bone.Py); }
                }
                else { vx = bone.A * (x - bone.Px); vy = bone.B * (y - bone.Py); vz = bone.C * (sz - bone.Pz); }
                mx += weight * vx;
                my += weight * vy;
                mz += weight * (bone.Mirror ? -vz : vz);
            }
            outp[at] += front * mx;
            outp[at + 1] += front * my;
            outp[at + 2] += front * mz;
        }

        private static double Steepness(Instance bone)
        {
            double tight = Math.Max(bone.Ix, Math.Max(bone.Iy, bone.Iz));
            if (bone.Kind == 0) return 0.86 * tight * Math.Sqrt(bone.A * bone.A + bone.B * bone.B + bone.C * bone.C);
            if (bone.Kind == 1) return 2.3 * Math.Abs(bone.A);
            return 2.3 * Math.Max(Math.Abs(bone.A), Math.Max(Math.Abs(bone.B), Math.Abs(bone.C)));
        }

        private static double[] StrainAt(List<Instance> instances)
        {
            var strain = new double[instances.Count];
            for (int h = 0; h < instances.Count; h++)
            {
                Instance here = instances[h];
                double sum = 0;
                foreach (Instance other in instances)
                {
                    double z = here.Mirror == other.Mirror ? here.Cz : -here.Cz;
                    double a = (here.Cx - other.Cx) * other.Ix, b = (here.Cy - other.Cy) * other.Iy, c = (z - other.Cz) * other.Iz;
                    double far = a * a + b * b + c * c;
                    double over = Math.Max(0, Math.Sqrt(far) - 0.7);
                    sum += Steepness(other) * Math.Exp(-(over * over));
                }
                strain[h] = sum;
            }
            return strain;
        }

        private static double[] StrainShares(List<Instance> instances)
        {
            double[] strain = StrainAt(instances);
            var shares = new double[strain.Length];
            for (int i = 0; i < shares.Length; i++) shares[i] = Math.Min(1, FlowStrain / Math.Max(strain[i], 1e-9));
            return shares;
        }

        private static List<Instance> SharedOut(List<Instance> instances, double[] shares)
        {
            for (int i = 0; i < instances.Count; i++) { instances[i].A *= shares[i]; instances[i].B *= shares[i]; instances[i].C *= shares[i]; }
            return instances;
        }

        private static int StepsFor(List<Instance> instances)
        {
            double most = 0;
            foreach (double s in StrainAt(instances)) most = Math.Max(most, s);
            return Math.Min(FlowMost, Math.Max(1, (int)Math.Ceiling(most / FlowSteep)));
        }

        private static List<Driven> Scaled(List<Driven> driven, double share)
        {
            var list = new List<Driven>();
            foreach (Driven d in driven) list.Add(new Driven { Changes = d.Changes, Amount = d.Amount * share });
            return list;
        }

        /// <summary>A face made ready for a head (compileFace): its steps, the landmarks as the face leaves them, and the move of points.</summary>
        public sealed class CompiledFace
        {
            public int Steps;
            /// <summary>True where every slider is neutral: the head is unchanged.</summary>
            public bool Identity;
            /// <summary>The landmarks as the face leaves them (for the expressions).</summary>
            public Dictionary<string, double[]> Marks;
            private List<List<Instance>> _frames = new List<List<Instance>>();

            internal CompiledFace(int steps, bool identity, Dictionary<string, double[]> marks, List<List<Instance>> frames)
            {
                Steps = steps; Identity = identity; Marks = marks; _frames = frames;
            }

            /// <summary>The head's points (flat x, y, z, ...) as the face makes them: a new array, the given ones unchanged.</summary>
            public double[] Apply(double[] points)
            {
                var result = (double[])points.Clone();
                var moved = new double[3];
                for (int at = 0; at < result.Length; at += 3)
                    for (int step = 0; step < Steps; step++)
                    {
                        moved[0] = 0; moved[1] = 0; moved[2] = 0;
                        AddMoves(_frames[step], result[at], result[at + 1], result[at + 2], moved, 0);
                        result[at] += moved[0]; result[at + 1] += moved[1]; result[at + 2] += moved[2];
                    }
                return result;
            }

            /// <summary>One point as the face makes it (a point behind the patches' reach is never moved).</summary>
            public double[] Point(double[] p)
            {
                var moved = new[] { p[0], p[1], p[2] };
                if (p[0] <= FrontBehind - 0.1) return moved;
                var by = new double[3];
                for (int step = 0; step < Steps; step++)
                {
                    by[0] = 0; by[1] = 0; by[2] = 0;
                    AddMoves(_frames[step], moved[0], moved[1], moved[2], by, 0);
                    moved[0] += by[0]; moved[1] += by[1]; moved[2] += by[2];
                }
                return moved;
            }
        }

        /// <summary>
        /// Compiles a face (compileFace): its drives as blend shapes on the bones, added as a flow of small steps with the landmarks carried along with the skin.
        /// <paramref name="landmarks"/>: the head's own (<see cref="LandmarksOf"/>), else the head model's (<see cref="HeadModelLandmarks"/>). A face with every slider
        /// at 128 is the head unchanged.
        /// </summary>
        public static CompiledFace Compile(FaceSculpt face, Dictionary<string, double[]> landmarks = null)
        {
            landmarks = landmarks ?? HeadModelLandmarks();
            Dictionary<string, double> drives = Drives(face);
            var driven = new List<Driven>();
            foreach (KeyValuePair<string, BoneChange[]> s in Sculpt)
                if (Math.Abs(drives[s.Key]) > 1e-6) driven.Add(new Driven { Changes = s.Value, Amount = drives[s.Key] });
            var names = new List<string>(landmarks.Keys);
            Dictionary<string, double[]> marks = WithDerived(landmarks);
            if (driven.Count == 0) return new CompiledFace(0, true, marks, new List<List<Instance>>());
            double[] shares = StrainShares(InstancesOf(driven, marks));
            int steps = StepsFor(SharedOut(InstancesOf(driven, marks), shares));
            List<Driven> perStep = Scaled(driven, 1.0 / steps);
            var frames = new List<List<Instance>>();
            var flat = new double[names.Count * 3];
            for (int i = 0; i < names.Count; i++) { flat[i * 3] = landmarks[names[i]][0]; flat[i * 3 + 1] = landmarks[names[i]][1]; flat[i * 3 + 2] = landmarks[names[i]][2]; }
            for (int step = 0; step < steps; step++)
            {
                List<Instance> frame = SharedOut(InstancesOf(perStep, marks), shares);
                frames.Add(frame);
                var next = (double[])flat.Clone();
                for (int i = 0; i < names.Count; i++) AddMoves(frame, flat[i * 3], flat[i * 3 + 1], flat[i * 3 + 2], next, i * 3);
                for (int i = 0; i < names.Count; i++) if (landmarks[names[i]][2] == 0) next[i * 3 + 2] = 0;
                flat = next;
                var carried = new Dictionary<string, double[]>();
                for (int i = 0; i < names.Count; i++) carried[names[i]] = new[] { flat[i * 3], flat[i * 3 + 1], flat[i * 3 + 2] };
                marks = WithDerived(carried);
            }
            return new CompiledFace(steps, false, marks, frames);
        }

        /// <summary>The head's points as a face makes them (solveFacePoints): a new array; every slider at 128 returns the points as they were.</summary>
        public static double[] Solve(double[] basePoints, FaceSculpt face, Dictionary<string, double[]> landmarks = null) => Compile(face, landmarks).Apply(basePoints);
    }
}
