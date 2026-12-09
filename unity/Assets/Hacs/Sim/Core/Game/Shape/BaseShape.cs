// Slice B2b: the body's base shape (unity/Tools~/bodyrecord.mjs baseRecord, the BASE and CROWD records' base record), each the source's own
// arithmetic in its order:
// - loftbody.js buildLoftBodySteps' ten base parts (:4939-6173 with `base: { measure, parts }`: the lines on the path to baseParts' closures,
//   :4940-5047, :5131, :5137, :5764-5765, :5819-5860, :6033-6050, :6109-6118), ringProfiles (:3212), along (:1194);
// - basebody.js baseBindJoints' loft joints (:824-850) and baseStarvation (:390: facemorph.js faceMorphWeights' gaunt, :42-50);
// - loftbody.js baseWasting (:3264), baseNeckGirth (:3276), baseFrame (:3291), baseFamilyWeights (:3311);
// - bodyrecord.mjs baseRecord's own (:167-211): the relief, the shoulder's keep, the arm's forms, the 65 stops of each part.
// The outfit reaches the rings only through a corset's cinch (ARMOR_KINDS[look.armor.kind].cinch), which the caller reads. rig.js bindPoints and
// boneFrames are the caller's (the producer's HrplRig): the joints and the frames' forward axes come in.
using System;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Shape
{
    /// <summary>A base part as the loft hands it on (baseParts[name]): its depth, width and centre offset at a t along it.</summary>
    public sealed class BasePart
    {
        public string Name;
        public Func<double, double> Depth;
        public Func<double, double> Width;
        public Func<double, double> Offset;
    }

    /// <summary>basebody.js baseFrame's result: how broad the skeleton is drawn (across), the same over the rig's own (apart), the volume it holds (section).</summary>
    public sealed class BaseFrame
    {
        public double Across;
        public double Apart;
        public double Section;
    }

    /// <summary>bodyrecord.mjs baseRecord's result: { apart, across, wristToFist, starve, waste, neckGirth, shoulderKeep, family[7], relief[10], armForms[4], rings[10 * 65 * 3] }.</summary>
    public sealed class BaseShapeRecord
    {
        public double Apart, Across, WristToFist, Starve, Waste, NeckGirth, ShoulderKeep;
        public double[] Family;
        public double[] Relief;
        public double[] ArmForms;
        public double[] Rings;

        /// <summary>bodyrecord.mjs baseScalars: the scalars in the order the BASE block writes them.</summary>
        public double[] Scalars()
        {
            var scalars = new double[7 + Family.Length + Relief.Length + ArmForms.Length];
            double[] first = { Apart, Across, WristToFist, Starve, Waste, NeckGirth, ShoulderKeep };
            Array.Copy(first, 0, scalars, 0, 7);
            Array.Copy(Family, 0, scalars, 7, Family.Length);
            Array.Copy(Relief, 0, scalars, 7 + Family.Length, Relief.Length);
            Array.Copy(ArmForms, 0, scalars, 7 + Family.Length + Relief.Length, ArmForms.Length);
            return scalars;
        }
    }

    public static class BaseShape
    {
        /// <summary>bodyrecord.mjs STOPS: the rings' stops along a part (basebody.js BASE_BODY.stops), 65 with both ends.</summary>
        public const int Stops = 64;

        // ---- pose.js vec, each operation the source's own (normalize divides by `length || 1`) ---------------------------------------------

        private static double[] Add(double[] a, double[] b) => new[] { a[0] + b[0], a[1] + b[1], a[2] + b[2] };
        private static double[] Sub(double[] a, double[] b) => new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
        private static double[] Scale(double[] a, double s) => new[] { a[0] * s, a[1] * s, a[2] * s };
        private static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        private static double Length(double[] a) => JsMath.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]);

        private static double[] Normalize(double[] a)
        {
            double length = Js.Or(JsMath.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]), 1);
            return new[] { a[0] / length, a[1] / length, a[2] / length };
        }

        private static string SexOf(ShapeBody body) => body.Female ? "female" : "male";

        // ---- basebody.js, facemorph.js -----------------------------------------------------------------------------------------------------

        /// <summary>basebody.js baseStarvation: facemorph.js faceMorphWeights(body).gaunt.</summary>
        public static double Starvation(ShapeBody body)
        {
            bool female = body.Female;
            double fat = body.BodyFat;
            double bmi = body.BodyMassKg / JsMath.Pow(body.StatureM, 2);
            double offset = female ? 0.08 : 0;
            return Sculpt.Smooth(18.5, 14, bmi) * Sculpt.Smooth(0.16 + offset, 0.06 + offset, fat);
        }

        /// <summary>The index of a joint in body.js P's order (the rig's points and joints are in it).</summary>
        private static int Joint(string name) => Array.IndexOf(BaseShapeTables.JointNames(), name);

        private static double[] JointOf(double[] flat, int index) => new[] { flat[index * 3], flat[index * 3 + 1], flat[index * 3 + 2] };

        /// <summary>
        /// basebody.js baseBindJoints(rig, joints, height, apart, wristToFist).loft: the joints the loft's rings are built on (the model's own,
        /// moved onto the rig's), in body.js P's order. <paramref name="joints"/>: the rig's bind points (rig.js bindPoints), in P's order.
        /// </summary>
        public static double[][] LoftJoints(BaseShapeRig rig, double[][] joints, double apart)
        {
            string[] names = BaseShapeTables.JointNames();
            var moved = new double[names.Length][];
            for (int j = 0; j < names.Length; j++) moved[j] = Add(JointOf(rig.Joints, j), Sub(joints[j], JointOf(rig.RefJoints, j)));
            var loft = (double[][])moved.Clone();
            void Chain(params string[] chain)
            {
                for (int index = 1; index < chain.Length; index++)
                {
                    int from = Joint(chain[index - 1]), to = Joint(chain[index]);
                    loft[to] = Add(loft[from], Scale(Normalize(Sub(moved[to], moved[from])), Length(Sub(joints[to], joints[from]))));
                }
            }
            foreach (string side in new[] { "l", "r" }) // js-for-of
            {
                int shoulder = Joint(side + "Shoulder"), hip = Joint(side + "Hip");
                loft[shoulder] = new[] { moved[shoulder][0], moved[shoulder][1], joints[shoulder][2] * apart };
                loft[hip] = new[] { moved[hip][0], moved[hip][1], moved[hip][2] * apart };
            }
            Chain("neck", "head");
            foreach (string side in new[] { "l", "r" }) // js-for-of
            {
                Chain(side + "Shoulder", side + "Elbow", side + "Hand");
                Chain(side + "Hip", side + "Knee", side + "Foot");
            }
            int neck = Joint("neck"), head = Joint("head");
            loft[head] = Add(loft[neck], Sub(joints[head], joints[neck]));
            return loft;
        }

        // ---- loftbody.js's base scalars ------------------------------------------------------------------------------------------------------

        /// <summary>loftbody.js baseWasting: how wasted a body is, 0 to 1, for its shoulders; never less than its starvation.</summary>
        public static double Wasting(ShapeBody body)
        {
            double from = BaseShapeTables.WastingBmiFrom, to = BaseShapeTables.WastingBmiTo;
            double bmi = body.MassKg / (body.StatureM * body.StatureM);
            return Js.Max(Starvation(body), Js.Min(1, Js.Max(0, (from - bmi) / (from - to))));
        }

        /// <summary>loftbody.js baseNeckGirth: the body's own neck girth (m round its middle).</summary>
        public static double NeckGirth(ShapeBody body)
        {
            double[] spec = BaseShapeTables.Neck(SexOf(body)); // at22, perBmi, lean, trained, height
            double bmi = body.MassKg / (body.StatureM * body.StatureM);
            double exercise = body.ExerciseNullish ? 0 : body.Exercise;
            return BaseShapeTables.NeckSlim * (spec[0] + (bmi < 22 ? spec[2] : spec[1]) * (bmi - 22) + spec[3] * exercise) * (body.HeightM / spec[4]);
        }

        /// <summary>loftbody.js baseFrame(body, modelHeight).</summary>
        public static BaseFrame Frame(ShapeBody body, double modelHeight)
        {
            double[] ordinary = BaseShapeTables.Family(SexOf(body), "N");
            double bmi = (body.MassKg / (body.StatureM * body.StatureM)) * (modelHeight / body.StatureM);
            double across = (BaseShapeTables.FrameWidth(body.Frame) ?? 1) * JsMath.Pow(Js.Min(1, bmi / (ordinary[0] + ordinary[1])), BaseShapeTables.FrameWeight);
            double apart = across / (BaseShapeTables.FramesWidth(body.Frame) ?? BaseShapeTables.FramesWidth("medium").Value);
            return new BaseFrame { Across = across, Apart = apart, Section = JsMath.Pow(across, BaseShapeTables.FrameSection) };
        }

        /// <summary>loftbody.js baseFamilyWeights(body, modelHeight): the family of builds' weights, in BASE_BODY.family.builds' order.</summary>
        public static double[] FamilyWeights(ShapeBody body, double modelHeight)
        {
            string sex = SexOf(body);
            double[] At(string build) => BaseShapeTables.Family(sex, build);
            double scale = modelHeight / body.StatureM / Frame(body, modelHeight).Section;
            double[] Sub2(double[] a, double[] b) => new[] { a[0] - b[0], a[1] - b[1] };
            double[] point = { (body.FatKg / (body.StatureM * body.StatureM)) * scale, body.Ffmi * scale };
            double[] muscular = Sub2(At("M"), At("N"));
            string[] line = { "E", "N", "F1", "F2", "F3" };
            string from = "N", to = "F1";
            double along = 0, muscle = 0, past = 0, least = BaseShapeTables.FamilyMuscleLeast;
            for (int step = 0; step + 1 < line.Length; step += 1)
            {
                double[] start = At(line[step]);
                double[] run = Sub2(At(line[step + 1]), start);
                double[] off = Sub2(point, start);
                double det = run[0] * muscular[1] - run[1] * muscular[0];
                double u = (off[0] * muscular[1] - off[1] * muscular[0]) / det;
                if (u < 0 && step > 0) break;
                from = line[step];
                to = line[step + 1];
                muscle = (run[0] * off[1] - run[1] * off[0]) / det;
                least = BaseShapeTables.FamilyMuscleLeast;
                along = step + 2 == line.Length ? Js.Min(1, u) : u;
                if (step == 0)
                {
                    // (the emaciated build has no muscle left to take off: the least fades to nothing at it, the lean lacked taken as wasting)
                    double fed = Js.Min(1, Js.Max(0, u));
                    least *= fed;
                    double under = Js.Min(0, muscle + least);
                    along = Js.Max(1 - BaseShapeTables.FamilyWasteMost, u + ((1 - fed) * under * (muscular[0] + muscular[1])) / (run[0] + run[1]));
                }
                if (step + 2 == line.Length && u > 1)
                {
                    // (the volume of the line's point there over F3's, and the share of F4 that holds it)
                    double Volume(double fat, double lean) => ((fat + lean - BaseShapeTables.FamilyRest) / (modelHeight * (fat + lean))) * (fat / BaseShapeTables.FamilyDensityFat + lean / BaseShapeTables.FamilyDensityLean);
                    double[] end = At(line[step + 1]);
                    double more = Volume(start[0] + u * run[0], start[1] + u * run[1]) - Volume(end[0], end[1]);
                    double[] terms = BaseShapeTables.FamilySwell(sex);
                    double low = 0;
                    past = 1;
                    for (int pass = 0; pass < 24; pass += 1)
                    {
                        double share = (low + past) / 2;
                        if (share * (terms[0] + share * (terms[1] + share * terms[2])) < more) low = share;
                        else past = share;
                    }
                }
                if (u <= 1) break;
            }
            muscle = Js.Min(BaseShapeTables.FamilyMuscleMost, Js.Max(-least, muscle));
            string[] builds = BaseShapeTables.Builds();
            var weights = new double[builds.Length];
            int Of(string name)
            {
                int index = Array.IndexOf(builds, name);
                if (index < 0) throw new InvalidOperationException("BASE_BODY.family.builds has no " + name);
                return index;
            }
            weights[Of(from)] += 1 - along;
            weights[Of(to)] += along - past;
            weights[Of("F4")] += past;
            weights[Of("M")] += muscle;
            weights[Of("N")] -= muscle;
            return weights;
        }

        // ---- loftbody.js buildLoftBodySteps' base parts --------------------------------------------------------------------------------------

        /// <summary>loftbody.js along(a, b, forward, [t], t, t, depthAt, widthAt, offsetAt)[0]: one ring at t, its centre and its depth and width.</summary>
        private static (double[] Center, double Depth, double Width) RingAt(double[] a, double[] b, double[] forward, double t, Func<double, double> depthAt, Func<double, double> widthAt, Func<double, double> offsetAt)
        {
            double[] axis = Normalize(Sub(b, a));
            double[] depthAxis = Normalize(Sub(forward, Scale(axis, Dot(forward, axis))));
            double length = Length(Sub(b, a));
            double[] center = Add(Add(a, Scale(axis, t * length)), Scale(depthAxis, offsetAt(t)));
            return (center, depthAt(t), widthAt(t));
        }

        /// <summary>loftbody.js ringProfiles(ringAt, a, b, forward): a part's depth, width and centre offset along it, read from its own ring maker.</summary>
        private static BasePart RingProfiles(string name, double[] a, double[] b, double[] forward, Func<double, double> depthAt, Func<double, double> widthAt, Func<double, double> offsetAt)
        {
            double[] axis = Normalize(Sub(b, a));
            double length = Length(Sub(b, a));
            double[] depthAxis = Normalize(Sub(forward, Scale(axis, Dot(forward, axis))));
            return new BasePart
            {
                Name = name,
                Depth = t => RingAt(a, b, forward, t, depthAt, widthAt, offsetAt).Depth,
                Width = t => RingAt(a, b, forward, t, depthAt, widthAt, offsetAt).Width,
                Offset = t => Dot(Sub(RingAt(a, b, forward, t, depthAt, widthAt, offsetAt).Center, Add(a, Scale(axis, t * length))), depthAxis),
            };
        }

        /// <summary>
        /// loftbody.js buildLoftBodySteps(body, { ...baseLoftOptions(crowd), base: { measure: true, parts: true } }).baseParts, in
        /// <see cref="BaseShapeTables.RigNames"/>' order. <paramref name="points"/>: the loft's joints (<see cref="LoftJoints"/>) in P's order;
        /// <paramref name="forwardOf"/>: a bone's frame's x axis in rig.js boneFrames(points, body), by rig.js BONES' name; <paramref name="corseted"/>:
        /// ARMOR_KINDS[outfitOf(inputs).look.armor?.kind]?.cinch.
        /// </summary>
        public static BasePart[] Parts(ShapeBody body, double[][] points, Func<string, double[]> forwardOf, bool crowd, bool corseted)
        {
            // :4952-4968 a fighter's options (sculpt 'rules') are sculpted and ruled, a crowd's (lowDetail) neither
            bool sculpted = !crowd;
            Func<double[], Func<double, double>> profile = sculpted ? (Func<double[], Func<double, double>>)Sculpt.RulesProfile : Sculpt.StepProfile;
            SculptTraits traits = sculpted ? Sculpt.Traits(body) : null;
            double[] At(string name) => points[Joint(name)];
            double L(string name) => body.Length(name);
            ShapeSegment trunkSegment = body.Segment("trunk");
            // :5006-5014
            double R = trunkSegment.MuscleRadius;
            double fatLayer = Js.Max(0, trunkSegment.SkinRadius - trunkSegment.MuscleRadius);
            bool female = body.Female;
            double[] forward = { 1, 0, 0 };
            double build = trunkSegment.Muscle / (trunkSegment.Muscle + trunkSegment.Fat);
            // :5017-5047 the trunk
            double hipHalf = L("hipSpan") / 2 + body.Segment("lThigh").MuscleRadius * 0.85;
            double neckR = L("headRadius") * (0.44 + 0.12 * body.NeckIndex);
            double hipFat = female ? 1.6 : 1.1;
            double wasting = Js.Min(1, Js.Max(0, (BaseShapeTables.WastingFrom - R) / BaseShapeTables.WastingSpan));
            TrunkProfiles sculptProfiles = sculpted ? Sculpt.TrunkProfilesOf(body, traits, R, neckR, hipHalf, profile) : null;
            Func<double, double> leanWidth = sculptProfiles?.LeanWidth ?? profile(new[]
            {
                -0.12, hipHalf * 0.8, 0.02, hipHalf, 0.3, (L("hipSpan") * 0.42 + R * 0.25) * (1 - 0.3 * wasting), 0.62, (L("shoulderSpan") * 0.42 + 0.02) * (1 - 0.14 * wasting),
                0.84, L("shoulderSpan") * 0.48 * (1 - 0.06 * wasting), 0.94, L("shoulderSpan") * 0.4, 1.04, neckR * (1.7 + 0.5 * body.NeckIndex), 1.12, neckR * 1.15,
            });
            Func<double, double> fatWidth = sculptProfiles?.FatWidth ?? profile(new[] { -0.12, 0.9 * hipFat, 0.05, 1.25 * hipFat, 0.3, 1.55, 0.6, 1.05, 0.86, 0.55, 1.04, 0.45, 1.12, 0.25 });
            Func<double, double> leanDepth = sculptProfiles?.LeanDepth ?? profile(new[]
            {
                -0.12, R * 0.5, 0.02, R * 0.62, 0.3, R * 0.55 * (1 - 0.3 * wasting), 0.62, R * 0.62 * (1 + 0.15 * build) * (1 - 0.1 * wasting), 0.88, R * 0.52, 1.04, neckR * 1.3, 1.12, neckR * 1.05,
            });
            Func<double, double> fatDepth = sculptProfiles?.FatDepth ?? profile(new[] { -0.12, 0.8, 0.1, 1.05, 0.3, 1.45, 0.62, 0.95, 0.88, 0.5, 1.04, 0.6, 1.12, 0.35 });
            Func<double, double> leanOffset = sculptProfiles?.LeanOffset ?? profile(new[] { 0, -0.012, 0.3, 0, 0.65, 0.012, 1, -0.01 });
            Func<double, double> fatOffset = sculptProfiles?.FatOffset ?? profile(new[] { 0, 0.1, 0.25, 0.55, 0.45, 0.35, 0.65, 0.1, 1, 0 });
            double belly = Js.Max(0, fatLayer - BaseShapeTables.BellyFrom);
            Func<double, double> bulge = profile(new[] { -0.12, 0.7, 0.15, 1, 0.4, 0.4, 0.6, 0 });
            double Cinch(double u) => corseted ? 1 - BaseShapeTables.CorsetCinch * JsMath.Exp(-JsMath.Pow((u - BaseShapeTables.CorsetAt) / BaseShapeTables.CorsetSpan, 2)) : 1;
            double BodyWidth(double u) => (leanWidth(u) + fatLayer * fatWidth(u)) * Cinch(u);
            double BodyDepth(double u) => (leanDepth(u) + fatLayer * fatDepth(u) + belly * BaseShapeTables.BellyScale * bulge(u)) * Cinch(u);
            double BodyLean(double u) => leanOffset(u) + fatLayer * fatOffset(u) + belly * BaseShapeTables.BellyScale * 0.8 * bulge(u);
            // :5137 unbulged(shape, bellyPart)
            Func<double, double> Unbulged(Func<double, double> shape, double bellyPart) => u => shape(u) - belly * BaseShapeTables.BellyScale * bellyPart * bulge(u);
            var parts = new System.Collections.Generic.Dictionary<string, BasePart>();
            // :5131 the trunk
            parts["trunk"] = new BasePart { Name = "trunk", Depth = u => Unbulged(BodyDepth, 1)(u), Width = BodyWidth, Offset = u => Unbulged(BodyLean, 0.8)(u) };
            // :5764-5765 the neck
            double neckGirth = sculpted ? 1 + 3.4 * Js.Max(0, traits.Trunk.Fat - 0.03) : 1;
            parts["neck"] = new BasePart { Name = "neck", Depth = _ => neckR * neckGirth, Width = _ => neckR * 1.05 * neckGirth, Offset = _ => 0 };
            Func<double, double> NoOffset = _ => 0;
            foreach (string side in new[] { "l", "r" }) // js-for-of
            {
                // :5819-5852 the arm (limbFatter is 1 on the base mesh)
                double[] elbow = At(side + "Elbow"), hand = At(side + "Hand");
                ShapeSegment upperArm = body.Segment(side + "UpperArm");
                double upperR = upperArm.SkinRadius * 1;
                double foreR = body.Segment(side + "Forearm").SkinRadius * 1;
                double armBuild = upperArm.Muscle / (upperArm.Muscle + upperArm.Fat);
                double[] armForward = forwardOf(side + "UpperArm");
                double[] root = sculpted ? new[] { -0.22, upperR * 0.3, -0.14, upperR * 0.95 } : new[] { -0.3, upperR * 0.08 };
                var depthStops = new System.Collections.Generic.List<double>(root);
                depthStops.AddRange(new[] { -0.06, upperR * 1.22, 0.15, upperR * 1.2, 0.5, upperR * (1 + 0.15 * armBuild), 0.9, upperR * 0.74, 1, upperR * 0.7 });
                var widthStops = new System.Collections.Generic.List<double>();
                for (int i = 0; i < root.Length; i += 2) widthStops.AddRange(new[] { root[i], root[i + 1] * 1.02 });
                widthStops.AddRange(new[] { -0.06, upperR * 1.25, 0.15, upperR * 1.15, 0.5, upperR * 0.92, 1, upperR * 0.72 });
                parts[side + "Upper"] = new BasePart { Name = side + "Upper", Depth = profile(depthStops.ToArray()), Width = profile(widthStops.ToArray()), Offset = _ => 0 };
                // :5856-5860 the forearm's rings, read through ringProfiles
                parts[side + "Fore"] = RingProfiles(side + "Fore", elbow, hand, armForward,
                    profile(new[] { -0.04, upperR * 0.7, 0.2, foreR * 1.05, 0.74, foreR * 0.6, 0.98, foreR * 0.6 }),
                    profile(new[] { -0.04, upperR * 0.72, 0.2, foreR * 1.18, 0.74, foreR * 0.68, 0.98, foreR * 0.7 }), NoOffset);
                // :6033-6050 the thigh
                double[] hip = At(side + "Hip"), knee = At(side + "Knee"), foot = At(side + "Foot");
                double thighR = body.Segment(side + "Thigh").SkinRadius * 1;
                double shankR = body.Segment(side + "Shank").SkinRadius * 1;
                double[] legForward = forwardOf(side + "Thigh");
                parts[side + "Thigh"] = RingProfiles(side + "Thigh", hip, knee, legForward,
                    profile(new[] { -0.14, thighR * 1.0, 0.1, thighR * 1.18, 0.5, thighR * 1.0, 0.92, thighR * 0.66, 1, shankR * 0.92 }),
                    profile(new[] { -0.14, thighR * 1.0, 0.1, thighR * 1.1, 0.5, thighR * 0.95, 1, shankR * 0.9 }),
                    profile(new[] { 0, 0, 0.5, thighR * 0.08, 1, 0 }));
                // :6109-6118 the shin
                double[] shinForward = forwardOf(side + "Shin");
                parts[side + "Shin"] = RingProfiles(side + "Shin", knee, foot, shinForward,
                    profile(new[] { -0.12, shankR * 0.6, 0, shankR * 0.92, 0.28, shankR * 1.1, 0.7, shankR * 0.7, 0.97, shankR * 0.5 }),
                    profile(new[] { -0.12, shankR * 0.6, 0, shankR * 0.9, 0.28, shankR * 0.98, 0.97, shankR * 0.52 }),
                    profile(new[] { 0, 0, 0.28, -shankR * 0.18, 0.7, -shankR * 0.05, 1, 0 }));
            }
            string[] names = BaseShapeTables.RigNames();
            var ordered = new BasePart[names.Length];
            for (int i = 0; i < names.Length; i++) ordered[i] = parts.TryGetValue(names[i], out BasePart part) ? part : throw new InvalidOperationException("the loft made no base part " + names[i]);
            return ordered;
        }

        // ---- bodyrecord.mjs baseRecord -------------------------------------------------------------------------------------------------------

        /// <summary>bodyrecord.mjs TRAIT_OF[name] ?? TRAIT_OF[name.slice(1)]: each skin part's sculpt.js trait.</summary>
        private static string TraitOf(string name)
        {
            string Of(string key)
            {
                switch (key)
                {
                    case "trunk": case "neck": return "trunk";
                    case "Upper": return "arm";
                    case "Fore": return "fore";
                    case "Thigh": return "thigh";
                    case "Shin": return "shank";
                    default: return null;
                }
            }
            return Of(name) ?? Of(name.Substring(1));
        }

        /// <summary>
        /// bodyrecord.mjs baseRecord(B, body, crowd). <paramref name="bindPoints"/>: rig.js bindPoints(body) in P's order; <paramref name="framesOf"/>:
        /// rig.js boneFrames(points, body) for the loft's joints, as a bone's x axis by its name; <paramref name="corseted"/>: as <see cref="Parts"/>.
        /// </summary>
        public static BaseShapeRecord Record(ShapeBody body, bool crowd, bool corseted, double[][] bindPoints, Func<double[][], Func<string, double[]>> framesOf)
        {
            string sex = SexOf(body);
            BaseShapeRig rig = BaseShapeTables.Rig(sex, crowd ? "crowd" : "full");
            // (A crowd's: no family of builds, breadth 1, no rules, no neck girth: loftbody.js :4988 and :6175's arguments for lowDetail.)
            BaseFrame breadth = !crowd && BaseShapeTables.FamilyUse ? Frame(body, rig.Height) : new BaseFrame { Apart = 1, Across = 1 };
            // the loft (buildLoftBodySteps :4987-4994): the rings on the base mesh's joints, the frames on them
            double[][] points = LoftJoints(rig, bindPoints, breadth.Apart);
            BasePart[] parts = Parts(body, points, framesOf(points), crowd, corseted);
            SculptTraits traits = Sculpt.Traits(body);
            SculptTraits refTraits = Sculpt.Traits(rig.Reference);
            double DefinedBy(double fat) => Sculpt.Smooth(BaseShapeTables.SculptDefinedFrom, BaseShapeTables.SculptDefinedTo, fat);
            string[] names = BaseShapeTables.RigNames();
            var relief = new double[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                string key = TraitOf(names[i]);
                double modelled = DefinedBy(refTraits.Of(key).Fat);
                relief[i] = modelled <= 0 ? 1 : Js.Min(1, DefinedBy(traits.Of(key).Fat) / modelled);
            }
            RulesTraits rules = Sculpt.Rules(body);
            double shoulderKeep = crowd ? 0 : Js.Min(1, rules.Dev * rules.Traits.Arm.Lean * Js.Min(1, Js.Max(0, (0.016 - rules.Traits.Arm.Fat) / 0.011)));
            double[] carried = BaseShapeTables.ArmFormsCarried(sex); // muscle, joint
            RulesTraits refRules = Sculpt.Rules(rig.Reference);
            double ShowsMuscle(RulesTraits r, SculptRegion region) => r.Dev * region.Lean * Sculpt.Smooth(0.016, 0.005, region.Fat);
            double[] armForms = crowd ? new double[4] : new[]
            {
                BaseShapeTables.ArmFormsMuscle * (ShowsMuscle(rules, rules.Traits.Arm) - carried[0] * ShowsMuscle(refRules, refRules.Traits.Arm)),
                BaseShapeTables.ArmFormsJoint * (rules.Traits.Arm.Bony - carried[1] * refRules.Traits.Arm.Bony),
                BaseShapeTables.ArmFormsMuscle * (ShowsMuscle(rules, rules.Traits.Fore) - carried[0] * ShowsMuscle(refRules, refRules.Traits.Fore)),
                BaseShapeTables.ArmFormsJoint * (rules.Traits.Fore.Bony - carried[1] * refRules.Traits.Fore.Bony),
            };
            var rings = new double[names.Length * (Stops + 1) * 3];
            int at = 0;
            for (int p = 0; p < names.Length; p++)
            {
                BasePart part = parts[p];
                double from = rig.Spans[p * 2], to = rig.Spans[p * 2 + 1];
                for (int index = 0; index <= Stops; index++)
                {
                    double t = from + ((to - from) * index) / Stops;
                    rings[at++] = part.Depth(t);
                    rings[at++] = part.Width(t);
                    rings[at++] = part.Offset(t);
                }
            }
            return new BaseShapeRecord
            {
                Apart = breadth.Apart,
                Across = breadth.Across,
                WristToFist = body.Length("wristToFist"),
                Starve = Starvation(body),
                Waste = Wasting(body),
                NeckGirth = crowd ? 0 : NeckGirth(body),
                ShoulderKeep = shoulderKeep,
                Family = crowd ? new double[BaseShapeTables.Builds().Length] : FamilyWeights(body, rig.Height),
                Relief = relief,
                ArmForms = armForms,
                Rings = rings,
            };
        }
    }
}
