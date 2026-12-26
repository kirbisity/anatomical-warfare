// The tables of slice C7.4b's satellites: physics/blunt.js:9 BLUNT, physics/lodge.js:46 LODGE and physics/armourwear.js:26 ARMOUR_WEAR, module
// constants of the source written out here (no generator reads those files), as Tables.Mounted.cs writes mounted.js's. None is a census kind:
// nothing in a world holds them by reference (a construction's name, a stage's name are copied out as strings), so these are plain types,
// made with a Tables and never written (field initializers: Load and With need no step).
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Engine
{
    public sealed partial class Tables
    {
        /// <summary>blunt.js:9 BLUNT: what lies between a blunt blow and the bone, and how a guard gives.</summary>
        public readonly BluntTable Blunt = new BluntTable();

        /// <summary>lodge.js:46 LODGE: how deep a blade goes in and what holds it there.</summary>
        public readonly LodgeTable Lodge = new LodgeTable();

        /// <summary>armourwear.js:26 ARMOUR_WEAR: armour that wears out where it is struck.</summary>
        public readonly ArmourWearTable ArmourWear = new ArmourWearTable();
    }

    /// <summary>BLUNT.cover[kind]: the soft tissue over the bone, as shares of the part's layers.</summary>
    public sealed class BluntCover
    {
        public double Skin;
        public double Fat;
        public double Muscle;
    }

    /// <summary>blunt.js:9 BLUNT.</summary>
    public sealed class BluntTable
    {
        /// <summary>`cover`, by a segment's kind (blunt.js:22).</summary>
        public readonly OrderedMap<string, BluntCover> Cover = new OrderedMap<string, BluntCover>
        {
            ["head"] = new BluntCover { Skin = 0.005, Fat = 0.5, Muscle = 0 },
            ["trunk"] = new BluntCover { Skin = 0.002, Fat = 1, Muscle = 0.6 },
            ["upperArm"] = new BluntCover { Skin = 0.002, Fat = 1, Muscle = 0.7 },
            ["forearm"] = new BluntCover { Skin = 0.002, Fat = 1, Muscle = 0.25 },
            ["thigh"] = new BluntCover { Skin = 0.002, Fat = 1, Muscle = 1 },
            ["shank"] = new BluntCover { Skin = 0.002, Fat = 0.6, Muscle = 0.3 },
        };
        public readonly double Give = 0.03;
        public readonly double Muscle = 0.6;
        /// <summary>`bony`, by a segment's kind (blunt.js:42).</summary>
        public readonly OrderedMap<string, double> Bony = new OrderedMap<string, double>
        {
            ["head"] = 0.5, ["trunk"] = 0.5, ["upperArm"] = 1, ["forearm"] = 1, ["thigh"] = 1, ["shank"] = 1,
        };
        /// <summary>`bend: { broad, thigh }` (blunt.js:49).</summary>
        public readonly double BendBroad = 0.065;
        public readonly double BendThigh = 0.43;
        /// <summary>`toll: [least, most]` (blunt.js:51).</summary>
        public readonly double[] Toll = { 0.25, 4 };
        /// <summary>`reference` (blunt.js:54): the reference man the game's capacities were set on.</summary>
        public readonly string ReferenceSex = "male";
        public readonly double ReferenceHeightCm = 175;
        public readonly string ReferenceFrame = "medium";
        public readonly double ReferenceAge = 27;
        public readonly double ReferenceExercise = 0.4;
        public readonly double ReferenceKg = 75;
        /// <summary>`guard` (blunt.js:69).</summary>
        public readonly double GuardHold = 1.8;
        public readonly double GuardUnset = 0.6;
        public readonly double GuardLeast = 0.04;
        public readonly double GuardUpperArm = 0.5;
        public readonly double GuardShown = 0.25;
        public readonly double GuardBeaten = 0.25;
        /// <summary>`meets` (blunt.js:85).</summary>
        public readonly double MeetsCuff = 0.03;
        public readonly double MeetsFist = 0.005;
        public readonly double MeetsEdge = 0.1;
        public readonly double MeetsFlat = 0.8;
        /// <summary>`rebound` (blunt.js:91): a kick's or a knee's own flesh where it lands (physics.js kickRebound).</summary>
        public readonly double ReboundInstep = 0.005;
        public readonly double ReboundSole = 0.012;
        public readonly double ReboundKneecap = 0.004;
    }

    /// <summary>lodge.js:46 LODGE.</summary>
    public sealed class LodgeTable
    {
        /// <summary>`least: { cut, thrust }`.</summary>
        public readonly double LeastCut = 0.045;
        public readonly double LeastThrust = 0.05;
        public readonly double AtOnce = 0.35;
        public readonly double ThrustN = 260;
        public readonly double Flesh = 5000;
        public readonly double BoneGrip = 1.1e6;
        public readonly double BoneMost = 1500;
        public readonly double Pinch = 120;
        public readonly double Barbs = 2.5;
        public readonly double SkullWall = 0.0065;
        public readonly double Bevel = 0.025;
        public readonly double Slip = 0.35;
        public readonly double PullSpeed = 1.2;
        public readonly double Stick = 0.55;
        public readonly double Skull = 8;
        public readonly double Executed = 0.09;
    }

    /// <summary>ARMOUR_WEAR.constructions[name].stages[]: what a spot has come to at `at` of wear.</summary>
    public sealed class WearStage
    {
        public double At;
        public string Name;
        public double Keep;
        /// <summary>null: undefined (`stage.gape ?? 0`).</summary>
        public double? Gape;
        public bool Loose;
        public bool Gone;
    }

    /// <summary>ARMOUR_WEAR.constructions[name].</summary>
    public sealed class WearConstruction
    {
        public double Threshold;
        public double Strength;
        public double Cap;
        /// <summary>`exposure: { cut, pierce, blunt }`.</summary>
        public double ExposureCut;
        public double ExposurePierce;
        public double ExposureBlunt;
        public double Below;
        public double Max;
        /// <summary>padding's `layers`; null: undefined.</summary>
        public double? Layers;
        public List<WearStage> Stages;
    }

    /// <summary>ARMOUR_WEAR.helmets: a helmet's neck guard.</summary>
    public sealed class NeckGuardSpec
    {
        public string Construction;
        public double Rise;
        public double Round;
        public double Rows;
        public double Span;
    }

    /// <summary>armourwear.js:26 ARMOUR_WEAR.</summary>
    public sealed class ArmourWearTable
    {
        public readonly double Spot = 0.12;

        public readonly OrderedMap<string, WearConstruction> Constructions = new OrderedMap<string, WearConstruction>
        {
            ["kebiki"] = new WearConstruction
            {
                Threshold = 30, Strength = 200, Cap = 0.4, ExposureCut = 1, ExposurePierce = 0.35, ExposureBlunt = 0.25, Below = 1, Max = 2,
                Stages = new List<WearStage>
                {
                    new WearStage { At = 0.5, Name = "gaping", Keep = 0.8, Gape = 0.25 },
                    new WearStage { At = 1, Name = "loose", Keep = 0.55, Gape = 0.5, Loose = true },
                    new WearStage { At = 2, Name = "gone", Keep = 0, Gone = true },
                },
            },
            ["lamellar"] = new WearConstruction
            {
                Threshold = 40, Strength = 450, Cap = 0.14, ExposureCut = 0.75, ExposurePierce = 0.3, ExposureBlunt = 0.1, Below = 1, Max = 2,
                Stages = new List<WearStage>
                {
                    new WearStage { At = 0.5, Name = "gaping", Keep = 0.85, Gape = 0.2 },
                    new WearStage { At = 1, Name = "loose", Keep = 0.6, Gape = 0.4, Loose = true },
                    new WearStage { At = 2, Name = "gone", Keep = 0, Gone = true },
                },
            },
            ["brigandine"] = new WearConstruction
            {
                Threshold = 50, Strength = 800, Cap = 0.09, ExposureCut = 0.7, ExposurePierce = 0.4, ExposureBlunt = 0.15, Below = 1, Max = 1,
                Stages = new List<WearStage>
                {
                    new WearStage { At = 0.5, Name = "shifted", Keep = 0.85, Gape = 0.12 },
                    new WearStage { At = 1, Name = "open", Keep = 0.65, Gape = 0.3 },
                },
            },
            ["mail"] = new WearConstruction
            {
                Threshold = 70, Strength = 500, Cap = 0.15, ExposureCut = 0.8, ExposurePierce = 1, ExposureBlunt = 0.25, Below = 1, Max = 1,
                Stages = new List<WearStage> { new WearStage { At = 1, Name = "holed", Keep = 0.8 } },
            },
            ["buttedMail"] = new WearConstruction
            {
                Threshold = 40, Strength = 280, Cap = 0.2, ExposureCut = 0.8, ExposurePierce = 1, ExposureBlunt = 0.25, Below = 1, Max = 1,
                Stages = new List<WearStage> { new WearStage { At = 1, Name = "holed", Keep = 0.75 } },
            },
            ["scale"] = new WearConstruction
            {
                Threshold = 55, Strength = 420, Cap = 0.2, ExposureCut = 0.6, ExposurePierce = 0.8, ExposureBlunt = 0.2, Below = 2.5, Max = 1,
                Stages = new List<WearStage> { new WearStage { At = 1, Name = "lifted", Keep = 0.78 } },
            },
            ["padded"] = new WearConstruction
            {
                Threshold = 15, Strength = 300, Cap = 0.3, ExposureCut = 1, ExposurePierce = 0.7, ExposureBlunt = 0.05, Below = 1, Max = 1, Layers = 0.35,
                Stages = new List<WearStage> { new WearStage { At = 1, Name = "cut through", Keep = 0.35 } },
            },
        };

        public readonly OrderedMap<string, string> ByStuff = new OrderedMap<string, string>
        {
            ["kozane"] = "kebiki", ["lamellae"] = "lamellar", ["scales"] = "scale", ["mail"] = "mail", ["studded"] = "brigandine",
        };

        public readonly OrderedMap<string, OrderedMap<string, string>> Kits = new OrderedMap<string, OrderedMap<string, string>>
        {
            ["oyoroi"] = new OrderedMap<string, string> { ["mail"] = "buttedMail" },
            ["doMaru"] = new OrderedMap<string, string> { ["mail"] = "buttedMail" },
            ["doMaruSode"] = new OrderedMap<string, string> { ["mail"] = "buttedMail" },
            ["toseiDo"] = new OrderedMap<string, string> { ["mail"] = "buttedMail" },
            ["nanbanDo"] = new OrderedMap<string, string> { ["mail"] = "buttedMail" },
            ["okegawa"] = new OrderedMap<string, string> { ["mail"] = "buttedMail" },
            ["lamellar"] = new OrderedMap<string, string> { ["all"] = "kebiki" },
            ["hanLamellar"] = new OrderedMap<string, string> { ["scales"] = "lamellar" },
            ["ironPagoda"] = new OrderedMap<string, string> { ["lamellae"] = "scale" },
            ["cataphract"] = new OrderedMap<string, string> { ["lamellae"] = "scale" },
            ["ironManScale"] = new OrderedMap<string, string> { ["kozane"] = "scale" },
            ["escaupil"] = new OrderedMap<string, string> { ["cloth"] = "padded" },
            ["jack"] = new OrderedMap<string, string> { ["cloth"] = "padded" },
            ["jackArcher"] = new OrderedMap<string, string> { ["cloth"] = "padded" },
            ["jackCape"] = new OrderedMap<string, string> { ["cloth"] = "padded" },
            ["ichcahuipilli"] = new OrderedMap<string, string> { ["cloth"] = "padded" },
            ["jaguarSuit"] = new OrderedMap<string, string> { ["cloth"] = "padded" },
            ["featherSuit"] = new OrderedMap<string, string> { ["cloth"] = "padded" },
            ["kazaghand"] = new OrderedMap<string, string> { ["cloth"] = "padded" },
        };

        public readonly OrderedMap<string, string> Hanging = new OrderedMap<string, string> { ["upperArm"] = "shoulder", ["skirt"] = "skirt" };

        /// <summary>`helmets` by the helmet's kind (kabuto); `helmets.aventail` by the aventail.</summary>
        public readonly OrderedMap<string, NeckGuardSpec> Helmets = new OrderedMap<string, NeckGuardSpec>
        {
            ["kabuto"] = new NeckGuardSpec { Construction = "kebiki", Rise = 0.15, Round = 55, Rows = 5, Span = 1.1 },
        };
        public readonly OrderedMap<string, NeckGuardSpec> Aventails = new OrderedMap<string, NeckGuardSpec>
        {
            ["lamellar"] = new NeckGuardSpec { Construction = "lamellar", Rise = 0.1, Round = 60, Rows = 4, Span = 1.1 },
            ["mail"] = new NeckGuardSpec { Construction = "mail", Rise = 0.1, Round = 60, Rows = 1, Span = 1.1 },
        };

        public readonly double Throw = 0.8;
    }
}
