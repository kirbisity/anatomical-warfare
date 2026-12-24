using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A body as handling.js, stancefit.js and moves.js read it (IHandlingBody, IStanceBody, IMoveBody). Made from the golden's `view` of a real or made-up
    /// JS body (the numbers the JS functions read, as the JS read them: undefined is null or NaN as each seam says). A body without `lengths` throws where
    /// the JS reads `body.lengths.thigh` (a TypeError).
    /// </summary>
    internal sealed class StanceBodyFake : IHandlingBody, IStanceBody, IMoveBody
    {
        public double[] StrikeForce { get; set; }
        public double[] MuscleForce { get; set; }
        public double MassKg { get; set; }
        public double? Joints { get; set; }
        public double? Training { get; set; }
        public double? UpperArmMass { get; set; }
        public double? ForearmMass { get; set; }
        public double Reach { get; set; }
        public double ArmourInertia => 0;
        public double HeightM { get; set; }
        public double HeadRadius { get; set; }
        public StanceFitValue StanceFitMemo { get; set; }
        public bool HasLengths = true;
        private double _ankle, _shank, _thigh;
        public double Ankle { get => HasLengths ? _ankle : throw new InvalidOperationException("body.lengths is undefined"); set => _ankle = value; }
        public double Shank { get => HasLengths ? _shank : throw new InvalidOperationException("body.lengths is undefined"); set => _shank = value; }
        public double Thigh { get => HasLengths ? _thigh : throw new InvalidOperationException("body.lengths is undefined"); set => _thigh = value; }

        private static bool IsU(DataNode n) => n.IsNull || (n.IsString && n.Text() == "u");

        private static double[] Row(DataNode n)
        {
            if (IsU(n)) return null;
            var row = new double[n.Count];
            for (int i = 0; i < row.Length; i++) row[i] = SimFiles.Double(n[i]);
            return row;
        }

        private static double? Opt(DataNode n) => IsU(n) ? (double?)null : SimFiles.Double(n);

        private static double Num(DataNode n) => IsU(n) ? double.NaN : SimFiles.Double(n);

        /// <summary>A body from the golden's view of it.</summary>
        public static StanceBodyFake From(DataNode view) => new StanceBodyFake
        {
            MuscleForce = Row(view["muscleForce"]),
            StrikeForce = Row(view["strikeForce"]),
            MassKg = Num(view["massKg"]),
            Joints = Opt(view["joints"]),
            Training = Opt(view["training"]),
            UpperArmMass = Opt(view["upperArm"]),
            ForearmMass = Opt(view["forearm"]),
            HasLengths = view["hasLengths"].Bool(),
            Ankle = Num(view["ankle"]),
            Shank = Num(view["shank"]),
            Thigh = Num(view["thigh"]),
            HeadRadius = Num(view["headRadius"]),
            Reach = Num(view["reach"]),
            HeightM = Num(view["heightM"]),
        };
    }

    /// <summary>A man as the crowd grid reads him: `{ id, x }`.</summary>
    internal sealed class CrowdMan : ICrowdFighter
    {
        public int Id;
        public double[] X { get; set; }
    }

    /// <summary>A world as crowdgrid.js reads it: `{ fighters }`, with its own grids (the engine's module state, per world) and CROWD_GRID.</summary>
    internal sealed class CrowdWorld : ICrowdWorld
    {
        public readonly List<ICrowdFighter> Men;
        public IReadOnlyList<ICrowdFighter> Fighters => Men;
        public ICrowdGridState CrowdGridState { get; set; } = new CrowdGridHost();
        public CrowdGridTable CrowdGridTable { get; } = new CrowdGridTable();

        public CrowdWorld() { Men = new List<ICrowdFighter>(); }

        /// <summary>Another world over the same men: the source's `{ fighters: world.fighters }`.</summary>
        public CrowdWorld(CrowdWorld sameMen) { Men = sameMen.Men; }

        /// <summary>A man at the hips (x, z), as the JS test and golden make him: a row long enough for the pelvis, or a short one (no hips at all).</summary>
        public static CrowdMan Man(int id, double x, double z, bool shortRow = false)
        {
            var row = new double[shortRow ? 3 : P.Pelvis * 3 + 3];
            if (!shortRow)
            {
                row[P.Pelvis * 3] = x;
                row[P.Pelvis * 3 + 2] = z;
            }
            return new CrowdMan { Id = id, X = row };
        }

        public CrowdMan Add(double x, double z)
        {
            CrowdMan man = Man(Men.Count, x, z);
            Men.Add(man);
            return man;
        }
    }
}
