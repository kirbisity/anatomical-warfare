// physics.js:9698-10410 (slice C7.4b): blades and points. What comes off at each joint (SEVER_PARTS), the section a cut goes through and
// what is left of it to give (jointAt, limbResistance, tissueSection, neckSection, severThreshold, limbSection, trunkSection,
// trunkResistance), what an edge leaves behind (cutIntoLimb, cutIntoTrunk), a point on a bone (pointOnBone), a man cut in two (trunkSides,
// severTrunk, stepHalves), wounds and vessels (vital, wound, openVessel), a part cut off (sever, cutOff), and what a blade strikes with
// (finisherPress, bladeStrike, thrustBodyShare, armsPaced, bodyPace, strikeLiveUntil, edgeAlongPart, edgeSlant).
//
// A man cut in two: fighter.trunkCut (a TrunkCut) and fighter.halves (trunkHalf's `Object.create(defender)`, a prototype the snapshot cannot
// write: simsnapshot.js throws on it, so no JS record holds one: each half is a Fighter.AsHalf copy of him, its own arrays and its HalfPart,
// reading the rest of him live) are typed from shape-overrides (B10b: severTrunk, trunkHalf and stepHalves ported; B10d: halfPoints, the
// view's drawing of a part, which trunkcut.test.js asserts on).
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>physics.js:9704 SEVER_PARTS[joint]: what comes off when a limb is cut through there.</summary>
    public sealed class SeverPart
    {
        public string Base;
        public string[] Particles;
        public string[] Bones;
        public string[] Capsules;
        public string Attach;
        public string Label;
        public bool Trunk;
    }

    /// <summary>
    /// Where a cut goes through: jointAt's and limbSection's `{ joint, side }`, or trunkSection's and trunkLevelAt's
    /// `{ joint, side: '', along, cos, lo, hi, normal }` (Along non-null: the trunk's).
    /// </summary>
    public sealed class CutWhere
    {
        public string Joint;
        public string Side;
        public double? Along;
        public double Cos;
        public double Lo;
        public double Hi;
        /// <summary>trunkSection's plane normal in the trunk's frame ([forward, up, left]); null for a level section (trunkLevelAt).</summary>
        public double[] Normal;
        /// <summary>cutOff's `where.travel`: the blade's travel for a cut made for the tools and tests (null: [0, -1, -3]).</summary>
        public double[] Travel;
    }

    /// <summary>limbResistance's and trunkResistance's `{ flesh, bone, boneWhole, notched, broken }` (skullLeft's: flesh and bone).</summary>
    public sealed class SectionLeft
    {
        public double Flesh;
        public double Bone;
        public double BoneWhole;
        public double Notched;
        public bool Broken;
    }

    /// <summary>tissueSection's and neckSection's `{ flesh, bone, boneArea, material }`.</summary>
    public sealed class TissueSection
    {
        public double Flesh;
        public double Bone;
        public double BoneArea;
        public double Material;
    }

    /// <summary>trunkFrameOf's `{ pelvis, up, left, forward, length }`.</summary>
    public sealed class TrunkFrame
    {
        public double[] Pelvis;
        public double[] Up;
        public double[] Left;
        public double[] Forward;
        public double Length;
    }

    /// <summary>trunkSides' `{ upper, origin, normal, frame }`.</summary>
    public sealed class TrunkSides
    {
        public bool[] Upper;
        public double[] Origin;
        public double[] Normal;
        public TrunkFrame Frame;
    }

    /// <summary>pointOnBone's `{ stop, holds }`.</summary>
    public sealed class BoneMet
    {
        public double Stop;
        public double Holds;
    }

    /// <summary>bladeStrike's `{ strikeMass, rigidMass, along }`.</summary>
    public sealed class BladeStrikeResult
    {
        public double StrikeMass;
        public double RigidMass;
        public double Along;
    }

    public static partial class Wounding
    {
        /// <summary>physics.js:9704 SEVER_PARTS[joint], or null (undefined).</summary>
        public static SeverPart SeverPartOf(string joint)
        {
            switch (joint)
            {
                case "shoulder": return new SeverPart { Base = "Shoulder", Particles = new[] { "Elbow", "Hand" }, Bones = new[] { "UpperArm", "Forearm" }, Capsules = new[] { "UpperArm", "Forearm" }, Attach = "hand", Label = "arm cut off at the shoulder" };
                case "elbow": return new SeverPart { Base = "Elbow", Particles = new[] { "Hand" }, Bones = new[] { "Forearm" }, Capsules = new[] { "Forearm" }, Attach = "hand", Label = "forearm cut off" };
                case "wrist": return new SeverPart { Base = "Hand", Particles = new string[0], Bones = new string[0], Capsules = new string[0], Attach = "hand", Label = "hand cut off" };
                case "hip": return new SeverPart { Base = "Hip", Particles = new[] { "Knee", "Foot" }, Bones = new[] { "Thigh", "Shin", "Foot" }, Capsules = new[] { "Thigh", "Shank" }, Attach = "foot", Label = "leg cut off at the hip" };
                case "knee": return new SeverPart { Base = "Knee", Particles = new[] { "Foot" }, Bones = new[] { "Shin", "Foot" }, Capsules = new[] { "Shank" }, Attach = "foot", Label = "leg cut off at the knee" };
                case "ankle": return new SeverPart { Base = "Foot", Particles = new string[0], Bones = new[] { "Foot" }, Capsules = new string[0], Attach = "foot", Label = "foot cut off" };
                case "neck": return new SeverPart { Base = "neck", Particles = new[] { "head" }, Bones = new[] { "head" }, Capsules = new[] { "head" }, Attach = "head", Label = "beheaded" };
                case "waist": return new SeverPart { Trunk = true, Base = "pelvis", Particles = new string[0], Bones = new string[0], Capsules = new string[0], Attach = null, Label = "cut in two at the waist" };
                case "chest": return new SeverPart { Trunk = true, Base = "pelvis", Particles = new string[0], Bones = new string[0], Capsules = new string[0], Attach = null, Label = "cut in two through the chest" };
                default: return null;
            }
        }

        /// <summary>physics.js:9717 JOINT_AT_START.</summary>
        internal static string JointAtStart(string segment) => segment == "UpperArm" ? "shoulder" : segment == "Forearm" ? "elbow" : segment == "Thigh" ? "hip" : segment == "Shank" ? "knee" : null;

        /// <summary>physics.js:9718 JOINT_AT_END.</summary>
        internal static string JointAtEnd(string segment) => segment == "UpperArm" ? "elbow" : segment == "Forearm" ? "wrist" : segment == "Thigh" ? "knee" : segment == "Shank" ? "ankle" : null;

        /// <summary>physics.js:9721 STUMP_OF: the segment left on him that ends at a joint cut through.</summary>
        internal static string StumpOf(string joint) => joint == "elbow" ? "UpperArm" : joint == "wrist" ? "Forearm" : joint == "knee" ? "Thigh" : joint == "ankle" ? "Shank" : null;

        private static double[] PointAt(Tables t, double[] array, string name) => RootsFeetPlaceholders.Point(array, ArmourWearFns.Particle(t, name));

        /// <summary>physics.js:9724 jointAt(defender, capsule, t, contactPoint): the joint a cut lands at, if it is near one, or null.</summary>
        internal static CutWhere JointAt(Tables tables, Fighter defender, CapsuleCacheList capsule, double t, double[] contactPoint)
        {
            // (The neck's own column, bladeCapsules: a cut on it is at the neck wherever it lands.)
            if (capsule.Neck == true) return new CutWhere { Joint = "neck", Side = "" };
            if (capsule.Key == "head")
            {
                double[] head = RootsFeetPlaceholders.Point(defender.X, P.Head);
                return contactPoint[1] < head[1] - 0.25 * defender.Body.Lengths.HeadRadius ? new CutWhere { Joint = "neck", Side = "" } : null;
            }
            string segment = capsule.Key.Substring(1);
            double zone = tables.Weapons.Blades.Zone;
            if (t < zone && JointAtStart(segment) != null) return new CutWhere { Joint = JointAtStart(segment), Side = capsule.Key.Substring(0, 1) };
            if (t > 1 - zone && JointAtEnd(segment) != null) return new CutWhere { Joint = JointAtEnd(segment), Side = capsule.Key.Substring(0, 1) };
            return null;
        }

        /// <summary>physics.js:9744 limbResistance(defender, where, key = null): what is left of a limb to cut through at a joint, in J.</summary>
        public static SectionLeft LimbResistance(Tables t, Fighter defender, CutWhere where, string key = null)
        {
            // (The trunk: a section, not a joint. trunkResistance.)
            if (where.Along.HasValue) return TrunkResistance(t, defender, where);
            string joint = where.Joint, side = where.Side;
            JsValue[] row = t.Weapons.Blades.Limbs[joint];
            string segment = row[0].Text;
            double fleshThere = row[1].Number, boneThere = row[2].Number;
            var spec = t.Weapons.Blades.LimbCut;
            TissueSection section = TissueSectionOf(t, defender.Body, segment == "neck" ? "neck" : side + segment);
            LimbCut done = defender.LimbCuts != null && defender.LimbCuts.TryGetValue(key ?? (segment == "neck" ? "neck" : side + segment), out LimbCut found) ? found : null;
            double fleshWhole = section.Flesh * fleshThere;
            double boneWhole = section.Bone * boneThere;
            double notched = spec.Reopen * (done?.Bone ?? 0);
            bool broken = defender.Fractured != null && defender.Fractured.Contains(key ?? side + segment);
            return new SectionLeft
            {
                Flesh = Js.Max(0, fleshWhole - spec.Reopen * (done?.Flesh ?? 0)), Bone = boneWhole * (broken ? spec.Fractured : 1 - notched), BoneWhole = boneWhole, Notched = notched, Broken = broken,
            };
        }

        /// <summary>physics.js:9764 tissueSection(body, key, muscleThere = 1): what a segment's mean section takes to cut through on this body, J.</summary>
        public static TissueSection TissueSectionOf(Tables t, BodyModel body, string key, double muscleThere = 1)
        {
            var spec = t.Weapons.Blades.TissueCut;
            if (key == "neck") return NeckSection(t, body);
            Segment segment = body.Segments[key];
            double boneArea = System.Math.PI * JsMath.Pow(segment.BoneRadius, 2);
            double lean = System.Math.PI * Js.Max(0, JsMath.Pow(segment.MuscleRadius, 2) - JsMath.Pow(segment.BoneRadius, 2));
            double fat = System.Math.PI * Js.Max(0, JsMath.Pow(segment.SkinRadius, 2) - JsMath.Pow(segment.MuscleRadius, 2));
            double muscle = segment.Tissue.Muscle / Js.Max(1e-9, segment.Tissue.Muscle + segment.Tissue.Other);
            double material = body.Bone != null ? Js.Max(spec.MaterialFloor, body.Bone.Toughness / Js.Max(1e-6, body.Bone.Section)) : 1;
            return new TissueSection
            {
                Flesh = spec.FleshJ * (lean * muscle * muscleThere + spec.Soft * (lean * (1 - muscle) + fat)), Bone = spec.BoneJ * boneArea * material, BoneArea = boneArea, Material = material,
            };
        }

        /// <summary>physics.js:9781 neckSection(body): the neck's section on this body (BLADES.neckCut).</summary>
        private static TissueSection NeckSection(Tables t, BodyModel body)
        {
            var spec = t.Weapons.Blades.TissueCut;
            var neck = t.Weapons.Blades.NeckCut;
            Segment head = body.Segments["head"];
            double heightM = N(body.Inputs.HeightCm) / 100;
            double length = neck.Length * heightM;
            double scale = JsMath.Pow(heightM / 1.75, 2);
            double muscle = (head.Tissue.Muscle * neck.Muscle) / 1060 / length;
            double fat = (head.Tissue.Fat * neck.Fat) / 900 / length;
            double material = body.Bone != null ? Js.Max(spec.MaterialFloor, body.Bone.Toughness) : 1;
            // (A vertebra cuts as the trunk's spine does, by its cortical bone: BLADES.trunkCut `cortical`.)
            return new TissueSection
            {
                Flesh = spec.FleshJ * (muscle + spec.Soft * (fat + neck.Viscera * scale)),
                Bone = spec.BoneJ * neck.Bone * t.Weapons.Blades.TrunkCut.Cortical * material * (body.Bone != null ? 1 : scale), BoneArea = neck.Bone, Material = material,
            };
        }

        /// <summary>physics.js:9797 severThreshold(defender, where, key = null, across = 1): joules of cut it takes to go through this joint now.</summary>
        internal static double SeverThreshold(Tables t, Fighter defender, CutWhere where, string key = null, double across = 1)
        {
            SectionLeft left = LimbResistance(t, defender, where, key);
            return left.Flesh + left.Bone / Js.Max(1e-3, across);
        }

        /// <summary>physics.js:9803 limbSection(capsule, t): the joint whose section a cut along a limb's segment goes through.</summary>
        internal static CutWhere LimbSection(CapsuleCacheList capsule, double t)
        {
            string segment = capsule.Key.Substring(1);
            return new CutWhere { Joint = t < 0.5 ? JointAtStart(segment) : JointAtEnd(segment), Side = capsule.Key.Substring(0, 1) };
        }

        private static LimbCut CutsAt(Fighter fighter, string key)
        {
            if (fighter.LimbCuts == null) fighter.LimbCuts = new OrderedMap<string, LimbCut>(true);
            if (!fighter.LimbCuts.TryGetValue(key, out LimbCut done) || done == null)
            {
                done = new LimbCut { Flesh = 0, Bone = 0 };
                fighter.LimbCuts[key] = done;
            }
            return done;
        }

        /// <summary>physics.js:9814 cutIntoLimb(world, defender, capsule, t, cleaving, square, event): an edge into a limb that did not take it off. Whether it broke the bone.</summary>
        public static bool CutIntoLimb(World world, Fighter defender, CapsuleCacheList capsule, double t, double cleaving, double square, SimEvent simEvent)
        {
            Tables tables = world.Tables;
            var spec = tables.Weapons.Blades.LimbCut;
            string key = capsule.Key;
            SectionLeft left = LimbResistance(tables, defender, LimbSection(capsule, t), key);
            LimbCut done = CutsAt(defender, key);
            done.Flesh += Js.Min(cleaving, left.Flesh);
            if (left.Broken || left.BoneWhole <= 0) return false;
            // (Reaching the bone through the near half of the flesh: as much of the edge's energy as came square across the limb.)
            double grazeShare = tables.Weapons.Blades.Bone.GrazeShare;
            double reach = grazeShare + (1 - grazeShare) * square;
            double notch = left.Notched + Js.Max(0, cleaving * reach - left.Flesh / 2) / left.BoneWhole;
            done.Bone = Js.Max(done.Bone, notch);
            if (notch < spec.Splits) return false;
            simEvent.Effects.Add("the bone cut into");
            string joint = key.Substring(0, 1) + BreaksAt(key.Substring(1));
            if (defender.Broken.Contains(joint))
            {
                if (defender.Fractured == null) defender.Fractured = new OrderedSet<string>();
                defender.Fractured.Add(key);
            }
            else Solver.BreakJoint(world, defender, joint, key);
            return true;
        }

        /// <summary>physics.js:9835 trunkFrameOf(x): the trunk's own frame from a body's particles.</summary>
        public static TrunkFrame TrunkFrameOf(double[] x)
        {
            double[] pelvis = RootsFeetPlaceholders.Point(x, P.Pelvis);
            double[] span = V3.Sub(RootsFeetPlaceholders.Point(x, P.Neck), pelvis);
            double length = Js.Or(V3.Length(span), 1e-9);
            double[] up = V3.Scale(span, 1 / length);
            double[] across = V3.Sub(RootsFeetPlaceholders.Point(x, P.LShoulder), RootsFeetPlaceholders.Point(x, P.RShoulder));
            double[] flat = V3.Sub(across, V3.Scale(up, V3.Dot(across, up)));
            double[] left = V3.Length(flat) > 1e-6 ? V3.Normalize(flat) : V3.Normalize(V3.Cross(System.Math.Abs(up[1]) < 0.9 ? new double[] { 0, 1, 0 } : new double[] { 1, 0, 0 }, up));
            return new TrunkFrame { Pelvis = pelvis, Up = up, Left = left, Forward = V3.Cross(up, left), Length = length };
        }

        /// <summary>physics.js:9854 trunkSection(defender, contactPoint, bladeDir, travel, edgeLength = Infinity): the section an edge takes through the trunk, or null.</summary>
        public static CutWhere TrunkSection(Tables t, Fighter defender, double[] contactPoint, double[] bladeDir, double[] travel, double edgeLength = double.PositiveInfinity)
        {
            if (defender.TrunkCut != null) return null;
            var spec = t.Weapons.Blades.TrunkCut;
            TrunkFrame frame = TrunkFrameOf(defender.X);
            double[] normal = V3.Cross(bladeDir, travel);
            double size = V3.Length(normal);
            if (size < 0.5 * V3.Length(travel) * V3.Length(bladeDir) || size < 1e-9) return null;
            normal = V3.Scale(normal, 1 / size);
            double lean = V3.Dot(normal, frame.Up);
            if (lean < 0)
            {
                normal = V3.Scale(normal, -1);
                lean = -lean;
            }
            if (lean < spec.Steepest) return null;
            double along = V3.Dot(V3.Sub(contactPoint, frame.Pelvis), normal) / (lean * frame.Length);
            if (along < spec.From || along > spec.To) return null;
            double radius = defender.Body.Segments["trunk"].SkinRadius;
            if (edgeLength < spec.Edge * 2 * radius / lean) return null;
            double reach = (radius * JsMath.Sqrt(1 - lean * lean)) / lean / frame.Length;
            return new CutWhere
            {
                Joint = along < spec.Cage[0] ? "waist" : "chest", Side = "", Along = along, Cos = lean, Lo = along - reach, Hi = along + reach,
                Normal = new[] { V3.Dot(normal, frame.Forward), lean, V3.Dot(normal, frame.Left) },
            };
        }

        private static bool Truthy(JsValue value) => !value.IsNullish && !(value.Kind == JsKind.Bool && !value.Bool) && !(value.Kind == JsKind.Number && (value.Number == 0 || double.IsNaN(value.Number))) && !(value.Kind == JsKind.String && value.Text.Length == 0);

        /// <summary>physics.js:9880 trunkLevelAt(defender, contactPoint): the level section of the trunk at the height a blow met it.</summary>
        internal static CutWhere TrunkLevelAt(Tables t, Fighter defender, double[] contactPoint)
        {
            TrunkFrame frame = TrunkFrameOf(defender.X);
            double along = Js.Min(1, Js.Max(0, V3.Dot(V3.Sub(contactPoint, frame.Pelvis), frame.Up) / frame.Length));
            return new CutWhere { Joint = along < t.Weapons.Blades.TrunkCut.Cage[0] ? "waist" : "chest", Side = "", Along = along, Cos = 1, Lo = along, Hi = along };
        }

        /// <summary>physics.js:9897 pointOnBone(defender, capsule, at, normal, dir): the bone a point driven along `dir` is stopped on, or null.</summary>
        internal static BoneMet PointOnBone(World world, Fighter defender, CapsuleCacheList capsule, double[] at, double[] normal, double[] dir)
        {
            Tables t = world.Tables;
            BodyModel body = defender.Body;
            Segment segment = body.Segments.TryGetValue(capsule.Key, out Segment own) ? own : null;
            if (segment == null || body.Inputs?.Build?.Rigid == true || System.Math.Abs(V3.Dot(dir, normal)) < t.Weapons.Blades.Bite) return null;
            var wear = t.Config.World.Wear;
            double stop = Blunt.BluntPart(world, body, capsule.Key).Depth + wear.Stop.Bone;
            if (segment.Kind == "head") return new BoneMet { Stop = stop, Holds = wear.Bones.Skull };
            if (segment.Kind == "trunk")
            {
                CutWhere level = TrunkLevelAt(t, defender, at);
                double low = t.Weapons.Blades.TrunkCut.Cage[0], high = t.Weapons.Blades.TrunkCut.Cage[1];
                if (level.Along.Value < low || level.Along.Value > high) return null;
                var ribs = wear.Ribs;
                double height = level.Along.Value * TrunkFrameOf(defender.X).Length;
                return height - System.Math.Floor(height / ribs.Pitch) * ribs.Pitch < ribs.Broad ? new BoneMet { Stop = stop, Holds = wear.Bones.Rib } : null;
            }
            double[][] ends = Capsules.CapsuleEnds(defender, capsule);
            double[] axis = V3.Sub(ends[1], ends[0]);
            double[] across = V3.Cross(dir, axis);
            double[] off = V3.Sub(at, ends[0]);
            // (The line's nearest pass by the axis; a point driven along the limb's own length runs down it at its distance.)
            double miss = V3.Length(across) > 1e-6 * V3.Length(axis)
                ? System.Math.Abs(V3.Dot(off, across)) / V3.Length(across)
                : V3.Length(V3.Sub(off, V3.Scale(axis, V3.Dot(off, axis) / Js.Max(1e-9, V3.Dot(axis, axis)))));
            return miss < segment.BoneRadius * wear.Crown ? new BoneMet { Stop = stop, Holds = wear.Bones.Long } : null;
        }

        /// <summary>physics.js:9924 trunkCutKey(section): which half of the trunk a section's wounds are kept by.</summary>
        internal static string TrunkCutKey(Tables t, CutWhere section) => section.Along.Value < t.Weapons.Blades.TrunkCut.Cage[0] ? "trunkLow" : "trunkHigh";

        /// <summary>physics.js:9932 trunkResistance(defender, section): what is left of the trunk to cut through at a section, in J.</summary>
        public static SectionLeft TrunkResistance(Tables t, Fighter defender, CutWhere section)
        {
            var spec = t.Weapons.Blades.TrunkCut;
            double along = section.Along.Value;
            // (The muscle at that level: less at the waist, BLADES.trunkCut `waist`.)
            double waisted = 1 - (1 - spec.Waist) * Js.Min(Ramp(along, spec.WaistFrom, spec.WaistLow), 1 - Ramp(along, spec.WaistHigh, spec.WaistTo));
            TissueSection tissue = TissueSectionOf(t, defender.Body, "trunk", waisted);
            double fleshWhole = tissue.Flesh / section.Cos;
            double cageFrom = spec.Cage[0], cageTo = spec.Cage[1];
            double crossed = Js.Max(0, Js.Min(section.Hi, cageTo) - Js.Max(section.Lo, cageFrom));
            double inCage = along >= cageFrom && along <= cageTo ? 1 : 0;
            double share = spec.Spine / section.Cos
                + (inCage != 0 || crossed > 0 ? spec.Ribs * (inCage + crossed / spec.RibsPer) : 0)
                + spec.Girdle * ((section.Hi > spec.GirdleFrom ? 1 : 0) + (section.Lo > spec.GirdleFrom ? 1 : 0))
                + spec.Pelvis * (Wing(spec, section.Lo) + Wing(spec, section.Hi));
            // (Notched `splits` of the way, the rest cracks across: BLADES.trunkCut `cracks`.)
            var limbCut = t.Weapons.Blades.LimbCut;
            double boneWhole = tissue.Bone * share * spec.Cortical * (limbCut.Splits + (1 - limbCut.Splits) * spec.Cracks);
            LimbCut done = defender.LimbCuts != null && defender.LimbCuts.TryGetValue(TrunkCutKey(t, section), out LimbCut found) ? found : null;
            double notched = Js.Min(1, limbCut.Reopen * (done?.Bone ?? 0));
            return new SectionLeft { Flesh = Js.Max(0, fleshWhole - limbCut.Reopen * (done?.Flesh ?? 0)), Bone = boneWhole * (1 - notched), BoneWhole = boneWhole, Notched = notched, Broken = false };
        }

        private static double Ramp(double along, double from, double to) => Js.Min(1, Js.Max(0, (along - from) / (to - from)));

        // (An iliac wing by how far below its crest the section meets it: BLADES.trunkCut `pelvisFull`.)
        private static double Wing(BladesTrunkCut spec, double height) => Js.Min(1, Js.Max(0, (spec.PelvisTo - height) / (spec.PelvisTo - spec.PelvisFull)));

        /// <summary>physics.js:9956 cutIntoTrunk(defender, section, cleaving): an edge into the trunk that did not part it; what it parted stays.</summary>
        internal static void CutIntoTrunk(Tables t, Fighter defender, CutWhere section, double cleaving)
        {
            SectionLeft left = TrunkResistance(t, defender, section);
            LimbCut done = CutsAt(defender, TrunkCutKey(t, section));
            done.Flesh += Js.Min(cleaving, left.Flesh);
            if (left.BoneWhole > 0) done.Bone = Js.Max(done.Bone, Js.Min(1, done.Bone + Js.Max(0, cleaving - left.Flesh) / left.BoneWhole));
        }

        /// <summary>physics.js:9964 TRUNK_ROOT: each particle's root on the trunk.</summary>
        internal static string TrunkRoot(string name)
        {
            switch (name)
            {
                case "head": case "neck": return "neck";
                case "lShoulder": case "lElbow": case "lHand": return "lShoulder";
                case "rShoulder": case "rElbow": case "rHand": return "rShoulder";
                case "pelvis": return "pelvis";
                case "lHip": case "lKnee": case "lFoot": return "lHip";
                case "rHip": case "rKnee": case "rFoot": return "rHip";
                default: return null;
            }
        }

        /// <summary>physics.js:9980 trunkSides(x, section): which side of a trunk cut's plane each particle is on (true: the upper part).</summary>
        public static TrunkSides TrunkSidesOf(Tables t, double[] x, CutWhere section)
        {
            TrunkFrame frame = TrunkFrameOf(x);
            double[] origin = V3.Add(frame.Pelvis, V3.Scale(frame.Up, section.Along.Value * frame.Length));
            double f = section.Normal[0], u = section.Normal[1], l = section.Normal[2];
            double[] normal = V3.Add(V3.Add(V3.Scale(frame.Forward, f), V3.Scale(frame.Up, u)), V3.Scale(frame.Left, l));
            string[] particles = t.Body.Particles;
            var upper = new bool[particles.Length];
            for (int index = 0; index < particles.Length; index++)
            {
                string name = TrunkRoot(particles[index]);
                upper[index] = name == "pelvis" ? false : name == "neck" ? true : V3.Dot(V3.Sub(PointAt(t, x, name), origin), normal) > 0;
            }
            return new TrunkSides { Upper = upper, Origin = origin, Normal = normal, Frame = frame };
        }

        /// <summary>
        /// physics.js:10065 severTrunk(world, defender, section, event, bladeVelocity): cut through the trunk. He is dead at once; what is above
        /// the cut (with the arms and head on that side, and all they wear) and what is below become two limp bodies that fall as bodies fall
        /// (fighter.halves: TrunkHalf, StepHalves), still his own particles. The great vessels of the trunk empty him in `bleedSeconds`.
        /// </summary>
        internal static void SeverTrunk(World world, Fighter defender, CutWhere section, SimEvent simEvent, double[] bladeVelocity)
        {
            Tables t = world.Tables;
            SeverPart part = SeverPartOf(section.Joint);
            if (defender.Severed == null) defender.Severed = new List<Severed>();
            defender.Severed.Add(new Severed { Joint = section.Joint, Side = "", Trunk = true });
            // Out of the saddle first: a part of him is no rider (physics/mounted.js).
            if (defender.Mount != null) Mounted.Unhorse(world, defender, "cut from the saddle", false);
            TrunkSides sides = TrunkSidesOf(t, defender.X, section);
            defender.TrunkCut = new TrunkCut { Joint = section.Joint, Along = section.Along.Value, Cos = section.Cos, Normal = section.Normal, Upper = sides.Upper, Time = world.Time };
            if (defender.SeveredCapsules == null) defender.SeveredCapsules = new OrderedSet<string>();
            List<CapsuleCacheList> built = Capsules.BuildCapsules(t, defender);
            for (int i = 0; i < built.Count; i++) defender.SeveredCapsules.Add(built[i].Key);
            Fighter attacker = FighterAt(world, simEvent.Attacker) ?? defender;
            simEvent.Severed = section.Joint;
            simEvent.JsSet("severed");
            var severed = new SimEvent
            {
                Time = world.Time, Kind = "severed", Fighter = defender.Id, Attacker = simEvent.Attacker, Joint = section.Joint, Side = "", Trunk = true,
                Along = JsValue.Of(section.Along.Value), Normal = sides.Normal, Travel = V3.Normalize(bladeVelocity), Point = sides.Origin,
                Effects = new List<string> { part.Label },
            };
            severed.JsKeysFrom("time", "kind", "fighter", "attacker", "joint", "side", "trunk", "along", "normal", "travel", "point", "effects");
            world.Events.Add(severed);
            if (RootsFeetPlaceholders.Ear(world)) SoundLog.SoundWound(world, defender, "cut", 1, sides.Origin);
            if (!defender.DiedAt.HasValue) defender.DiedAt = world.Time;
            defender.Damage["trunk"] = 1;
            defender.DamageVersion += 1;
            // A machine (gear.machine) has no blood.
            if (!defender.Body.Gear.Machine) OpenVessel(t, defender, t.Weapons.Blades.TrunkCut.BleedSeconds, attacker);
            KnockOut(world, defender, simEvent, part.Label + ": dead", "killed");
            defender.Clinch = null;
            defender.Climbing = null;
            defender.Halves = new List<Fighter> { TrunkHalf(t, defender, sides, false), TrunkHalf(t, defender, sides, true) };
            // The blade's push goes on into the part it drove before it: the upper, with what of the blade's motion its mass takes.
            Fighter upper = defender.Halves[1];
            double mass = 0;
            for (int i = 0; i < upper.Part.Real.Length; i++) mass += 1 / upper.InvMass[upper.Part.Real[i]];
            double[] push = V3.Scale(bladeVelocity, Js.Min(0.2, (t.Weapons.Blades.TrunkCut.Carry * (simEvent.StrikeMass ?? 1)) / Js.Max(1, mass)));
            for (int i = 0; i < upper.Part.Real.Length; i++) for (int axis = 0; axis < 3; axis += 1) defender.V[upper.Part.Real[i] * 3 + axis] += push[axis];
        }

        // physics.js:10040-10052: the particles that go with the neck's end of the trunk, the six the trunk's mass is in, and TRUNK_HALF.
        private static bool NeckEnd(int index) =>
            index == P.Head || index == P.Neck || index == P.LShoulder || index == P.RShoulder || index == P.LElbow || index == P.RElbow || index == P.LHand || index == P.RHand;

        private static bool TrunkParticle(int index) =>
            index == P.Pelvis || index == P.Neck || index == P.LShoulder || index == P.RShoulder || index == P.LHip || index == P.RHip;

        // TRUNK_PARTICLES_ALL's `at`th, in its order (the pelvis first): trunkHalf sums a part's trunk mass in it. (By index, as Solver's
        // OffRibs: no static array in Hacs.Sim, ArchitectureTests.NoMutableStaticStateInHacsSim.)
        private const int TrunkParticlesAll = 6;

        private static int TrunkParticleAll(int at)
        {
            switch (at)
            {
                case 0: return P.Pelvis;
                case 1: return P.Neck;
                case 2: return P.LShoulder;
                case 3: return P.RShoulder;
                case 4: return P.LHip;
                default: return P.RHip;
            }
        }

        private const double HalfPhantom = 0.004, HalfStubMass = 0.25, HalfStubRadius = 0.6, HalfNoFloor = -1e3;

        private static double Gap(double[] x, int i, int j) =>
            JsMath.Hypot(x[i * 3] - x[j * 3], x[i * 3 + 1] - x[j * 3 + 1], x[i * 3 + 2] - x[j * 3 + 2]);

        /// <summary>
        /// physics.js:10069 trunkHalf(defender, sides, upper): one part of a man cut through the trunk, as a limp body of its own: his whole
        /// skeleton again (so every joint's limit keeps its frame), the particles of the other part made phantoms and the cut end's particle
        /// (`stub`) brought to the cut. The JS's `Object.create(defender)` is a Fighter.AsHalf copy: his own arrays here, the rest his, read
        /// live each step (Fighter.ReadLive).
        /// </summary>
        internal static Fighter TrunkHalf(Tables t, Fighter defender, TrunkSides sides, bool upper)
        {
            int count = t.Body.Particles.Length;
            Fighter half = defender.AsHalf();
            half.X = (double[])defender.X.Clone();
            half.V = (double[])defender.V.Clone();
            half.Prev = (double[])defender.Prev.Clone();
            half.InvMass = (double[])defender.InvMass.Clone();
            half.Radius = (double[])defender.Radius.Clone();
            half.Limp = new OrderedSet<double>();
            for (int index = 0; index < count; index++) half.Limp.Add(index);
            half.MotorScale = 0;
            half.StillFor = 0;
            half.AtLimits = new List<JointAtLimit>();
            half.Strain = new OrderedMap<string, double>(jsObjectKeys: true);
            half.LimbCache = null;
            var real = new List<int>();
            for (int index = 0; index < count; index++) if (sides.Upper[index] == upper) real.Add(index);
            var mine = new OrderedSet<int>();
            for (int r = 0; r < real.Count; r++) mine.Add(real[r]);
            int stub = upper ? P.Pelvis : P.Neck;
            int anchor = upper ? P.Neck : P.Pelvis;
            // The other end's phantoms go with the stub to the cut; a phantom at this part's own end (the other shoulder of a shoulder-to-hip
            // cut) stays where it is.
            double[] shift = V3.Sub(sides.Origin, RootsFeetPlaceholders.Point(defender.X, stub));
            var moved = new List<int>();
            for (int index = 0; index < count; index++) if (!mine.Contains(index) && NeckEnd(index) == NeckEnd(stub)) moved.Add(index);
            double[] before = defender.X;
            for (int m = 0; m < moved.Count; m++)
                for (int axis = 0; axis < 3; axis += 1)
                {
                    half.X[moved[m] * 3 + axis] += shift[axis];
                    half.Prev[moved[m] * 3 + axis] += shift[axis];
                }
            // The bones and braces as they were, those between a moved particle and one that stayed as long as they are now.
            var isMoved = new OrderedSet<int>();
            for (int r = 0; r < moved.Count; r++) isMoved.Add(moved[r]);
            half.Constraints = new List<Constraint>(defender.Constraints.Count);
            for (int c = 0; c < defender.Constraints.Count; c++)
            {
                Constraint constraint = defender.Constraints[c];
                if (isMoved.Contains((int)constraint.I) == isMoved.Contains((int)constraint.J)) { half.Constraints.Add(constraint); continue; }
                double was = Gap(before, (int)constraint.I, (int)constraint.J);
                half.Constraints.Add(new Constraint { I = constraint.I, J = constraint.J, Rest = was > 1e-6 ? (constraint.Rest * Gap(half.X, (int)constraint.I, (int)constraint.J)) / was : constraint.Rest, Compliance = constraint.Compliance });
            }
            double trunkMass = 0;
            for (int k = 0; k < TrunkParticlesAll; k++)
            {
                int index = TrunkParticleAll(k);
                if (mine.Contains(index)) trunkMass += 1 / defender.InvMass[index];
            }
            for (int index = 0; index < count; index += 1)
            {
                if (mine.Contains(index))
                {
                    if (TrunkParticle(index)) half.InvMass[index] /= 1 - HalfStubMass;
                    continue;
                }
                half.InvMass[index] /= HalfPhantom;
                half.Radius[index] = HalfNoFloor;
            }
            half.InvMass[stub] = 1 / Js.Max(1e-3, HalfStubMass * trunkMass);
            half.Radius[stub] = defender.Body.Segments["trunk"].SkinRadius * HalfStubRadius;
            double whole = upper ? 1 - defender.TrunkCut.Along : defender.TrunkCut.Along;
            half.Part = new HalfPart { Upper = upper, Real = real.ToArray(), Stub = stub, Anchor = anchor, Scale = 1 / whole, Moved = moved.ToArray() };
            return half;
        }

        /// <summary>
        /// physics.js:10101 stepHalves(world, fighter, h, time): the two parts of a man cut through the trunk, each stepped as any limp body is
        /// (its muscles let go, its bones and joint limits, the floor), on its own skeleton; what is really his in each is read from him first
        /// (so a push on him is felt) and written back after, and a part lying still is left so.
        /// </summary>
        public static void StepHalves(World world, Fighter fighter, double h, double time)
        {
            Tables t = world.Tables;
            for (int p = 0; p < fighter.Halves.Count; p++)
            {
                Fighter half = fighter.Halves[p];
                int[] real = half.Part.Real;
                bool pushed = false;
                for (int r = 0; r < real.Length; r++)
                    for (int axis = 0; axis < 3; axis += 1)
                    {
                        int at = real[r] * 3 + axis;
                        if (half.V[at] != fighter.V[at]) pushed = true;
                        half.V[at] = fighter.V[at];
                    }
                if (pushed) half.StillFor = 0;
                if ((half.StillFor ?? 0) > t.Config.World.Ragdoll.SleepSeconds)
                {
                    for (int r = 0; r < real.Length; r++)
                        for (int axis = 0; axis < 3; axis += 1)
                        {
                            int at = real[r] * 3 + axis;
                            fighter.V[at] = half.V[at] = 0;
                        }
                    System.Array.Copy(half.X, half.Prev, half.X.Length);
                    continue;
                }
                // (What the part does not own it reads of him as he is now: `Object.create(defender)`.)
                half.ReadLive(fighter);
                Solver.RelaxedTone(t, half, h);
                Motors.Integrate(world, half, h, time);
                Solver.SolveConstraints(half, h);
                Solver.SolveJointLimits(world, half, h);
                GroundContact.CollideGround(world, half, h, world.Arena);
                for (int index = 0; index < half.V.Length; index += 1) half.V[index] = (half.X[index] - half.Prev[index]) / h;
                Solver.StopAtLimits(t, half);
                half.KeepOwnWrites(fighter);
                // (Still by its own parts: a phantom swinging under the floor does not keep it awake.)
                double fastest = 0;
                for (int r = 0; r < real.Length; r++)
                {
                    int at = real[r] * 3;
                    fastest = Js.Max(fastest, JsMath.Hypot(half.V[at], half.V[at + 1], half.V[at + 2]));
                }
                half.StillFor = fastest < t.Config.World.Ragdoll.SleepSpeed ? (half.StillFor ?? 0) + h : 0;
                for (int r = 0; r < real.Length; r++)
                    for (int axis = 0; axis < 3; axis += 1)
                    {
                        int at = real[r] * 3 + axis;
                        fighter.X[at] = half.X[at];
                        fighter.V[at] = half.V[at];
                        fighter.Prev[at] = half.Prev[at];
                    }
            }
        }

        /// <summary>
        /// physics.js:10125 halfPoints(half): a part's particles as it is drawn, each a whole skeleton again: its trunk's line told on from the
        /// anchor through the cut end (`stub`) to its whole length (`rebuild.scale`), the other end's phantoms (`moved`) carried out with it.
        /// Fresh points.
        /// </summary>
        public static double[][] HalfPoints(Fighter half)
        {
            HalfPart rebuild = half.Part;
            var points = new double[P.Count][];
            for (int index = 0; index < P.Count; index++) points[index] = RootsFeetPlaceholders.Point(half.X, index);
            double[] @out = V3.Scale(V3.Sub(points[rebuild.Stub], points[rebuild.Anchor]), rebuild.Scale - 1);
            for (int m = 0; m < rebuild.Moved.Length; m++) points[rebuild.Moved[m]] = V3.Add(points[rebuild.Moved[m]], @out);
            return points;
        }

        /// <summary>physics.js:10140 vital(defender, capsule, contactPoint): into the chest or the head, where a deep stab kills.</summary>
        internal static bool Vital(Fighter defender, CapsuleCacheList capsule, double[] contactPoint)
        {
            if (capsule.Key == "head") return true;
            if (capsule.Key != "trunk") return false;
            double[] pelvis = RootsFeetPlaceholders.Point(defender.X, P.Pelvis);
            double[] neck = RootsFeetPlaceholders.Point(defender.X, P.Neck);
            double along = V3.Dot(V3.Sub(contactPoint, pelvis), V3.Normalize(V3.Sub(neck, pelvis))) / V3.Length(V3.Sub(neck, pelvis));
            return along > 0.45;
        }

        /// <summary>physics.js:10154 wound(defender, kind, joules, key, attacker): an edge or a point in the flesh; the bleeding it opened.</summary>
        public static double Wound(Tables t, Fighter defender, string kind, double joules, string key, Fighter attacker)
        {
            double rate = Weapons.BleedRate(t, kind, joules, key == "head" ? "head" : key == "trunk" ? "trunk" : "limb");
            if (rate <= 0) return 0;
            defender.Bleed = (defender.Bleed ?? 0) + rate;
            defender.LastWoundedBy = attacker.Id;
            return rate;
        }

        /// <summary>physics.js:10163 ARTERY_SEGMENTS.</summary>
        internal static bool ArterySegment(string segment) => segment == "Thigh" || segment == "UpperArm";

        /// <summary>physics.js:10166 openVessel(defender, seconds, attacker): a great vessel opened, to collapse him in `seconds`.</summary>
        public static void OpenVessel(Tables t, Fighter defender, double seconds, Fighter attacker)
        {
            defender.Bleed = (defender.Bleed ?? 0) + Weapons.BleedToLose(t, CollapseAt(t) - (defender.BloodLost ?? 0), seconds);
            defender.LastWoundedBy = attacker.Id;
        }

        private static bool ArmJoint(string joint) => joint == "wrist" || joint == "elbow" || joint == "shoulder";

        /// <summary>maiming.js:98 LEG_CUTS.</summary>
        private static bool LegCut(string joint) => joint == "ankle" || joint == "knee" || joint == "hip";

        /// <summary>physics.js:10179 sever(world, defender, where, event, bladeVelocity): cut through at a joint, the part beyond a loose piece.</summary>
        internal static void Sever(World world, Fighter defender, CutWhere where, SimEvent simEvent, double[] bladeVelocity)
        {
            Tables t = world.Tables;
            SeverPart part = SeverPartOf(where.Joint);
            string Name(string piece) => where.Joint == "neck" ? piece : where.Side + piece;
            if (defender.Severed == null) defender.Severed = new List<Severed>();
            for (int i = 0; i < defender.Severed.Count; i++) if (defender.Severed[i].Side == where.Side && defender.Severed[i].Joint == where.Joint) return;
            defender.Severed.Add(new Severed { Joint = where.Joint, Side = where.Side });
            if (where.Side == "l" && ArmJoint(where.Joint)) Arms.DropShield(world, defender, "dropped");
            // The hand that held the off blade gone: the blade with it.
            if (defender.OffWeapon != null && defender.OffWeapon.Held && where.Side == defender.OffWeapon.Main && ArmJoint(where.Joint)) Arms.DropOffWeapon(world, defender, "dropped");
            if (defender.SeveredCapsules == null) defender.SeveredCapsules = new OrderedSet<string>();
            for (int i = 0; i < part.Capsules.Length; i++) defender.SeveredCapsules.Add(Name(part.Capsules[i]));
            var members = new List<int>();
            if (part.Particles.Length > 0) for (int i = 0; i < part.Particles.Length; i++) members.Add(ArmourWearFns.Particle(t, Name(part.Particles[i])));
            else members.Add(ArmourWearFns.Particle(t, Name(part.Base)));
            for (int i = 0; i < part.Particles.Length; i++) defender.Limp.Add(ArmourWearFns.Particle(t, Name(part.Particles[i])));
            double[] baseAt = PointAt(t, defender.X, Name(part.Base));
            var memberPoints = new List<double[]>();
            for (int i = 0; i < members.Count; i++) memberPoints.Add(RootsFeetPlaceholders.Point(defender.X, members[i]));
            double[] sum = part.Particles.Length > 0 ? baseAt : new double[] { 0, 0, 0 };
            for (int i = 0; i < memberPoints.Count; i++) sum = V3.Add(sum, memberPoints[i]);
            double[] centre = V3.Scale(sum, 1.0 / (memberPoints.Count + (part.Particles.Length > 0 ? 1 : 0)));
            double[] far = memberPoints[memberPoints.Count - 1];
            double[] axis = V3.Length(V3.Sub(far, baseAt)) > 1e-4 ? V3.Normalize(V3.Sub(far, baseAt)) : new double[] { 0, -1, 0 };
            double[] moving = { 0, 0, 0 };
            for (int i = 0; i < members.Count; i++) moving = V3.Add(moving, RootsFeetPlaceholders.Point(defender.V, members[i]));
            double[] velocity = V3.Add(V3.Scale(moving, 1.0 / members.Count), V3.Scale(bladeVelocity, 0.3));
            string segmentKey = part.Capsules.Length > 0 ? Name(part.Capsules[0]) : null;
            double radius = where.Joint == "neck" ? defender.Body.Lengths.HeadRadius : segmentKey != null ? defender.Body.Segments[segmentKey].SkinRadius : 0.04;
            double[] turning = V3.Scale(V3.Cross(V3.Normalize(bladeVelocity), axis), 6 + world.Rng.Next() * 6);
            double r0 = world.Rng.Next() - 0.5, r1 = world.Rng.Next() - 0.5, r2 = world.Rng.Next() - 0.5;
            double[] spin = V3.Add(turning, new[] { r0, r1, r2 });
            var debris = new Debris
            {
                Id = world.Debris.Count, Kind = "piece", Owner = defender.Id, Joint = where.Joint, Side = where.Side, X = centre, V = velocity,
                Q = new double[] { 0, 0, 0, 1 }, Spin = spin, Radius = radius, Axis = axis, Half = Js.Max(radius, V3.Length(V3.Sub(far, baseAt)) / 2), Cut = V3.Sub(baseAt, centre), Origin = centre,
                Resting = false,
            };
            world.Debris.Add(debris);
            Fighter attacker = FighterAt(world, simEvent.Attacker) ?? defender;
            simEvent.Severed = where.Joint;
            var severed = new SimEvent
            {
                Time = world.Time, Kind = "severed", Fighter = defender.Id, Attacker = simEvent.Attacker, Joint = where.Joint, Side = where.Side, Debris = debris.Id, Point = baseAt,
                Travel = V3.Normalize(bladeVelocity), Effects = new List<string> { part.Label },
            };
            world.Events.Add(severed);
            // (Heard: the worst cut there is, through the bone. world.ear: never on a world the census saw.)
            if (RootsFeetPlaceholders.Ear(world)) SoundLog.SoundWound(world, defender, "cut", 1, baseAt);
            if (where.Joint == "neck")
            {
                // Dead on the instant, as a man cut in two is: logged as a kill.
                if (!defender.DiedAt.HasValue) defender.DiedAt = world.Time;
                defender.Damage["head"] = 1;
                defender.DamageVersion += 1;
                OpenVessel(t, defender, t.Weapons.Blades.TrunkCut.BleedSeconds, attacker);
                KnockOut(world, defender, simEvent, part.Label + ": dead", "killed");
                return;
            }
            SolverPending.FitToHands(world, defender);
            if (LegCut(where.Joint)) Solver.FallMaimed(t, defender);
            // A machine (gear.machine) has no blood and no fear: it goes on with what is left of it.
            if (defender.Body.Gear.Machine || defender.State == "out") return;
            bool clamped = Maiming.OpenArtery(t, defender, where.Joint, world.Rng.Next).Clamped;
            defender.LastWoundedBy = attacker.Id;
            if (clamped) severed.Effects.Add("the artery clamps");
            Solver.MaimShock(world, defender, SolverPending.ShockOf(t, defender, where.Joint, false));
        }

        /// <summary>
        /// physics.js:10240 cutOff(world, fighter, where, attacker, joules = 0): a limb (or the head) cut off as a blade's blow does it, for the
        /// tools and the tests. The trunk's (`where.joint` waist or chest) goes to severTrunk. Returns the severed event.
        /// </summary>
        public static SimEvent CutOff(World world, Fighter fighter, CutWhere where, Fighter attacker, double joules = 0)
        {
            Tables t = world.Tables;
            var simEvent = new SimEvent { Time = world.Time, Kind = "landed", Attacker = attacker.Id, Defender = fighter.Id, Effects = new List<string>() };
            simEvent.JsKeysFrom("time", "kind", "attacker", "defender", "effects");
            if (SeverPartOf(where.Joint).Trunk)
            {
                if (fighter.TrunkCut != null) return null;
                // (`where.along` up the pelvis-to-neck line, by a plane of `where.normal` in the trunk's frame, level unless given.)
                double[] normal = V3.Normalize(where.Normal ?? new double[] { 0, 1, 0 });
                double along = where.Along ?? (where.Joint == "waist" ? 0.3 : 0.6);
                double reach = (fighter.Body.Segments["trunk"].SkinRadius * JsMath.Sqrt(1 - normal[1] * normal[1])) / normal[1] / fighter.Body.Lengths.Trunk;
                SeverTrunk(world, fighter, new CutWhere { Joint = where.Joint, Side = "", Along = along, Cos = normal[1], Lo = along - reach, Hi = along + reach, Normal = normal }, simEvent, where.Travel ?? new double[] { 0, -1, -3 });
                for (int at = world.Events.Count - 1; at >= 0; at--) if (world.Events[at].Kind == "severed") return world.Events[at];
                return null;
            }
            if (joules > 0) Wound(t, fighter, "cut", joules, where.Joint == "neck" ? "head" : "limb", attacker);
            Sever(world, fighter, where, simEvent, new double[] { 0, -1, -3 });
            return world.Events[world.Events.Count - 1];
        }

        /// <summary>physics.js:10268 finisherPress(attacker, weapon, finisher): the work (J) a finisher's point is driven in with past the blow itself.</summary>
        internal static double FinisherPress(Tables t, Fighter attacker, Weapon weapon, double lean, double depth)
        {
            double push = lean * N(attacker.Body.MassKg) * t.Config.World.Gravity + attacker.Body.StrikeForce[weapon.Main == "l" ? P.LHand : P.RHand];
            return push * depth;
        }

        /// <summary>physics.js:10281 bladeStrike(attacker, weapon, punch, relative, distance, at = null): the effective mass a blade strikes with.</summary>
        public static BladeStrikeResult BladeStrike(World world, Fighter attacker, Weapon weapon, Punch punch, double[] relative, double distance, double? at = null)
        {
            Tables t = world.Tables;
            var cfg = t.Config.World;
            MoveSpec spec = punch.Spec;
            WeaponSpec wspec = weapon.Spec;
            double arms = LimbKg(attacker.Body, weapon.Main + "Arm") + (weapon.TwoHanded ? LimbKg(attacker.Body, weapon.Off + "Arm") : 0);
            // (A finisher's thrust is driven down with the whole weight of the kneeling man behind the dagger: finisher.js.)
            double share = N(attacker.Body.Technique) * (punch.Heavy == true ? cfg.Heavy.MassFactor : 1) * Knocks.StaggerShare(attacker, cfg.Stagger.Harm) * (punch.Weak ?? 1) * (punch.Beaten ?? 1);
            // (On a thrust, no more than his arms' segments bring at their own speeds: armsPaced.)
            double armsKg = Js.Min((spec.Mass.Arm ?? 0) * arms, ArmsPaced(t, attacker, weapon, spec, relative)) * share;
            // (His own body's mass, not what he wears. On a thrust, only as fast as his trunk comes on with the point: bodyPace.)
            double bodyShare = punch.Finisher?.Body ?? ThrustBodyShare(t, attacker, weapon, spec) * BodyPace(attacker, spec, relative);
            double bodyKg = bodyShare * (attacker.Body.BodyMassKg ?? N(attacker.Body.MassKg)) * share;
            double speed = V3.Length(relative);
            double along = speed > 1e-6 ? System.Math.Abs(V3.Dot(relative, weapon.Dir)) / speed : 0;
            double armLength = attacker.Body.Lengths.UpperArm + attacker.Body.Lengths.ForearmToFist;
            // (Whichever way the blade turns about the grip, what the weapon is coupled to goes with the point.)
            double carried = attacker.Mount != null ? Mounted.MountedBehind(t, attacker, spec, relative) * Knocks.StaggerShare(attacker, cfg.Stagger.Harm) : 0;
            // A thrust's point that goes in is held there (weapons.js effectiveMassAt `held`). (From the saddle, what is behind the point is mounted.js's.)
            bool held = spec.Mode == "thrust" && at.HasValue && attacker.Mount == null && Weapons.PointFirst(t, wspec, along, at.Value);
            double struck = Weapons.EffectiveMassAt(t, world.Memo.Weapons, wspec, armsKg + bodyKg, distance, armLength, along, held);
            // (A weapon art turning the whole body through the blow, `turn`: physics/arts.js.)
            double turned = WoundsPending.TurnsWithBlow(spec) ? WoundsPending.TurningMass(wspec, armsKg, bodyKg, distance, armLength, attacker.Body.Lengths.ShoulderSpan / 2, along) : 0;
            // What strikes rigidly: the weapon alone; the arms, the body and the horse behind it join through joints that give (blowPeak).
            double total = (Js.Max(struck, turned) + carried) * (punch.Pulled ?? 1);
            return new BladeStrikeResult { StrikeMass = total, RigidMass = Js.Min(Weapons.EffectiveMassAt(t, world.Memo.Weapons, wspec, 0, distance, armLength, along, held), total), Along = along };
        }

        /// <summary>physics.js:10318 thrustBodyShare(attacker, weapon, spec): the share of his body's mass behind a blow along the weapon.</summary>
        private static double ThrustBodyShare(Tables t, Fighter attacker, Weapon weapon, MoveSpec spec)
        {
            double own = spec.Mass.Body ?? 0;
            if (spec.Mode != "thrust" || attacker.Mount != null) return own;
            var body = t.Config.World.ThrustBody;
            double step = Js.Min(1, (spec.Step ?? 0) / body.FullStep);
            return Js.Max(own, (weapon.TwoHanded ? body.TwoHands : body.OneHand) * step);
        }

        /// <summary>physics.js:10349 armsPaced(attacker, weapon, spec, relative): what a thrust's arms bring to the point (kg); a swing: Infinity.</summary>
        private static double ArmsPaced(Tables t, Fighter attacker, Weapon weapon, MoveSpec spec, double[] relative)
        {
            double speed = V3.Length(relative);
            if (spec.Mode != "thrust" || speed < 1e-6) return double.PositiveInfinity;
            double arm = ArmPaced(t, attacker, weapon.Main, relative, speed);
            return arm + (weapon.TwoHanded ? ArmPaced(t, attacker, weapon.Off, relative, speed) : 0);
        }

        private static double Pace(Tables t, Fighter attacker, string name, double[] relative, double speed) =>
            Js.Min(1, Js.Max(0, V3.Dot(PointAt(t, attacker.V, name), relative) / (speed * speed)));

        private static double ArmPaced(Tables t, Fighter attacker, string side, double[] relative, double speed)
        {
            double shoulder = Pace(t, attacker, side + "Shoulder", relative, speed);
            double elbow = Pace(t, attacker, side + "Elbow", relative, speed);
            double hand = Pace(t, attacker, side + "Hand", relative, speed);
            return attacker.Body.Segments[side + "UpperArm"].Mass * JsMath.Pow((shoulder + elbow) / 2, 2) + attacker.Body.Segments[side + "Forearm"].Mass * JsMath.Pow((elbow + hand) / 2, 2);
        }

        /// <summary>physics.js:10360 bodyPace(attacker, spec, relative): of the body's share behind a thrust, what strikes as if it moved with the point.</summary>
        private static double BodyPace(Fighter attacker, MoveSpec spec, double[] relative)
        {
            double speed = V3.Length(relative);
            if (spec.Mode != "thrust" || speed < 1e-6) return 1;
            double[] trunk = V3.Scale(V3.Add(RootsFeetPlaceholders.Point(attacker.V, P.Pelvis), RootsFeetPlaceholders.Point(attacker.V, P.Neck)), 0.5);
            return JsMath.Pow(Js.Min(1, Js.Max(0, V3.Dot(trunk, relative) / (speed * speed))), 2);
        }

        /// <summary>physics.js:10367 strikeLiveUntil(spec): until when (the move's time) a weapon's blow can land.</summary>
        public static double StrikeLiveUntil(MoveSpec spec) => spec.Couched != null ? N(spec.Duration) : N(spec.ExtendUntil) + 0.06;

        /// <summary>physics.js:10388 edgeAlongPart(defender, capsule, relative, dir, normal): how much more an edge brings to its cut than its closing alone.</summary>
        internal static double EdgeAlongPart(Tables t, Fighter defender, CapsuleCacheList capsule, double[] relative, double[] dir, double[] normal)
        {
            double gain = EdgeSlant(defender, capsule, relative, dir, normal);
            // (Steeper than the steepest slant that still parts a trunk, the blade runs down along the part and out of it.)
            return gain <= 1 / JsMath.Pow(t.Weapons.Blades.TrunkCut.Steepest, 2) ? gain : 1;
        }

        /// <summary>physics.js:10396 edgeSlant(defender, capsule, relative, dir, normal): 1 / cos^2 of the slant an edge comes in at along a part.</summary>
        internal static double EdgeSlant(Fighter defender, CapsuleCacheList capsule, double[] relative, double[] dir, double[] normal)
        {
            if (capsule.A == capsule.B) return 1;
            double[][] ends = Capsules.CapsuleEnds(defender, capsule);
            double[] span = V3.Sub(ends[1], ends[0]);
            if (V3.Length(span) < 1e-6) return 1;
            // (Along the part's length as it runs past the surface met: at an end's cap the length goes into the surface, and is the closing.)
            double[] lengthwise = V3.Sub(span, V3.Scale(normal, V3.Dot(span, normal)));
            if (V3.Length(lengthwise) < 1e-6) return 1;
            double[] along = V3.Normalize(lengthwise);
            double[] square = V3.Sub(relative, V3.Scale(dir, V3.Dot(relative, dir)));
            double closing = -V3.Dot(square, normal);
            if (closing <= 1e-6) return double.PositiveInfinity;
            double slide = V3.Dot(square, along);
            return 1 + (slide * slide) / (closing * closing);
        }
    }
}
