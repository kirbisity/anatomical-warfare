using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Bench
{
    /// <summary>
    /// The body cycle's types and leaves (slice C6a): the tables of weapons.js, loadout.js, outfits.js, body.js and pose.js built, vec, and joints.js.
    /// The same as the "body types" section of Tools~/bench/bench.mjs (same names, same inputs, same checksums). bodytypes.load and bodytypes.vec have no
    /// transcendental on them (bit-equal sums); bodytypes.joints goes through acos/asin/atan2/sin/cos, so its checksum is the sum to 6 decimals.
    /// Registered by one line in Program.cs.
    /// </summary>
    internal static class BodyTypesBench
    {
        private const int Loads = 10;
        private const int VecRounds = 2_000_000;
        private const int Limbs = 40_000;

        private static string R(double x) => x.ToString("R", CultureInfo.InvariantCulture);

        // A point of the inputs' own stream (no trig: the same doubles on both sides).
        private static double Wave(int i, int k) => ((i * 7919.0 + k * 104729.0) % 1000) / 1000 - 0.5;

        public static void Register(List<KeyValuePair<string, Func<string>>> workloads, string dataDir)
        {
            Func<string, string> read = name => File.ReadAllText(Path.Combine(dataDir, name));
            Tables t = Tables.Load(read);

            // The five modules' tables built from the data (the JS: the modules evaluated afresh).
            workloads.Add(new KeyValuePair<string, Func<string>>("bodytypes.load", () =>
            {
                double sum = 0;
                for (int i = 0; i < Loads; i++)
                {
                    WeaponsTables weapons = WeaponsTables.Load(read);
                    LoadoutTables loadout = LoadoutTables.Load(read);
                    OutfitsTables outfits = OutfitsTables.Load(read);
                    BodyTables body = BodyTables.Load(read);
                    PoseTables pose = PoseTables.Load(read);
                    sum += weapons.Weapons.Count + outfits.Outfits.Count + body.Presets.Count + loadout.KitArms.Count + weapons.Blades.Bite + pose.Pose.Keys.Count;
                }
                return R(sum);
            }));

            workloads.Add(new KeyValuePair<string, Func<string>>("bodytypes.vec", () =>
            {
                double sum = 0;
                double[] a = { 0.3, -1.2, 0.7 };
                double[] b = { -0.4, 0.9, 1.1 };
                for (int i = 0; i < VecRounds; i++)
                {
                    a[0] = Wave(i, 0); a[1] = Wave(i, 1); b[2] = Wave(i, 2);
                    double[] c = V3.Cross(a, b);
                    double[] n = V3.Normalize(V3.Add(c, V3.Scale(V3.Sub(a, b), 0.5)));
                    sum += V3.Dot(n, a) + V3.Length(c) + V3.Lerp(a, n, 0.25)[1];
                }
                return R(sum);
            }));

            workloads.Add(new KeyValuePair<string, Func<string>>("bodytypes.joints", () =>
            {
                double sum = 0;
                CfgWorldJointShoulder shoulder = Joints.ShoulderRangeOf(t, null);
                double[] blade = { 0.2, 0.1, 1 };
                for (int i = 0; i < Limbs; i++)
                {
                    double[] pelvis = { Wave(i, 3), 0.95, Wave(i, 4) };
                    double[] neck = { pelvis[0] + Wave(i, 5) * 0.3, 1.45, pelvis[2] + Wave(i, 6) * 0.2 };
                    double[] left = { neck[0] + 0.05, 1.4, neck[2] + 0.2 };
                    double[] right = { neck[0] - 0.05, 1.4, neck[2] - 0.2 };
                    TrunkAxes axes = Joints.TrunkAxes(pelvis, neck, left, right);
                    double[] elbow = { left[0] + Wave(i, 7) * 0.6, left[1] - 0.25 + Wave(i, 8) * 0.3, left[2] + Wave(i, 9) * 0.4 };
                    double[] hand = { elbow[0] + Wave(i, 10) * 0.6, elbow[1] + Wave(i, 11) * 0.5, elbow[2] + Wave(i, 12) * 0.5 };
                    LimbTurn turn = Joints.LimbTwist(t, axes, "arm", "l", left, elbow, hand);
                    sum += Joints.TwistExcess(t, "arm", turn, 0.05) + Joints.ShoulderExcess(axes, shoulder, left, elbow) + Joints.WristAngle(elbow, hand, blade);
                    if (turn != null) sum += turn.Twist + turn.Elevation + turn.Bend;
                    if (i % 8 == 0)
                    {
                        double[] middle = Joints.SwivelIntoRange(t, axes, "arm", "l", left, elbow, hand, blade, 0, 24, shoulder);
                        sum += middle[0] + middle[1] + middle[2];
                    }
                }
                return Js.ToFixed(sum, 6);
            }));
        }
    }
}
