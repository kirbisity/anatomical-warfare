// The tables of physics/mounted.js (slice C7.5b): HORSE_SHAPE (:39) and GAITS (:67), module constants of the source written out here (no generator
// reads mounted.js). They are the census' own kinds (Engine.Shape, Engine.Gait: a horse's `shape` and `gaits` hold these objects by reference, createHorse
// :136), so a Tables holds one of each, made with it and never written (a field initializer: Load and With need no step).
using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    public sealed partial class Tables
    {
        /// <summary>mounted.js:39 HORSE_SHAPE: a horse's shape in units of its withers (x forward, y up, z to its left).</summary>
        public readonly Shape HorseShape = MountedTables.HorseShape();

        /// <summary>mounted.js:67 GAITS: by speed (m/s, up to), strides a second, each hoof's share of the stride down, when each leg comes down.</summary>
        public readonly List<Gait> Gaits = MountedTables.Gaits();
    }

    /// <summary>The literals of mounted.js:39-73, built once per Tables.</summary>
    internal static class MountedTables
    {
        internal static Shape HorseShape() => new Shape
        {
            Parts = new List<Part>
            {
                new Part { Key = "chest", PartValue = "chest", A = new[] { 0.02, 0.75, 0 }, B = new[] { 0.36, 0.77, 0 }, Radius = 0.2, Mass = 0.33 },
                new Part { Key = "body", PartValue = "body", A = new[] { -0.42, 0.77, 0 }, B = new[] { 0.02, 0.75, 0 }, Radius = 0.21, Mass = 0.37 },
                new Part { Key = "neck", PartValue = "neck", A = new[] { 0.36, 0.84, 0 }, B = new[] { 0.6, 1.08, 0 }, Radius = 0.11, Mass = 0.07 },
                new Part { Key = "head", PartValue = "head", A = new[] { 0.62, 1.12, 0 }, B = new[] { 0.84, 0.92, 0 }, Radius = 0.075, Mass = 0.04 },
            },
            Legs = new List<Leg>
            {
                new Leg { Key = "lFore", Fore = true, Root = new[] { 0.3, 0.66, 0.1 }, Mass = 0.0475 },
                new Leg { Key = "rFore", Fore = true, Root = new[] { 0.3, 0.66, -0.1 }, Mass = 0.0475 },
                new Leg { Key = "lHind", Fore = false, Root = new[] { -0.36, 0.7, 0.1 }, Mass = 0.0475 },
                new Leg { Key = "rHind", Fore = false, Root = new[] { -0.36, 0.7, -0.1 }, Mass = 0.0475 },
            },
            LegRadius = 0.035,
            Brain = new ShapeBrain { At = new[] { 0.663, 1.108, 0 }, Radius = 0.035 },
            UpperLeg = 0.33,
            LowerLeg = 0.37,
            Seat = new[] { -0.08, 0.99, 0 },
        };

        // (A gait's `phase` keys are in the source's own order per gait (walk: lHind, lFore, rHind, rFore); Engine.Phase holds them by name, so a
        // new horse's gaits written by the codec would have the declaration's order: an E4 key-log item, not read by the mechanics.)
        internal static List<Gait> Gaits() => new List<Gait>
        {
            new Gait { Name = "stand", UpTo = 0.3, Hz = 0, Duty = 1, Phase = new Phase { LFore = 0, RFore = 0, LHind = 0, RHind = 0 } },
            new Gait { Name = "walk", UpTo = 2.4, Hz = 0.95, Duty = 0.62, Phase = new Phase { LHind = 0, LFore = 0.25, RHind = 0.5, RFore = 0.75 } },
            new Gait { Name = "trot", UpTo = 4.6, Hz = 1.35, Duty = 0.45, Phase = new Phase { LFore = 0, RHind = 0, RFore = 0.5, LHind = 0.5 } },
            new Gait { Name = "canter", UpTo = 7.5, Hz = 1.7, Duty = 0.4, Phase = new Phase { LHind = 0, RHind = 0.3, LFore = 0.3, RFore = 0.6 } },
            new Gait { Name = "gallop", UpTo = double.PositiveInfinity, Hz = 2.2, Duty = 0.3, Phase = new Phase { LHind = 0, RHind = 0.12, LFore = 0.5, RFore = 0.62 } },
        };
    }
}
