// Unity's own (the motion lane; Dunnottar's first minute, two men waiting on the hill "crouched with fists before them"): he who waits stands up, he who is in his guard keeps his bent knees.
using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A man alone on a floor, no enemy within 190 m, told nothing: after six seconds he is at ease and stands on straight legs (the one he rests on over 165 degrees, the other, a little let go, over 155). Then an enemy is 3 m before him:
    /// within a second he is out of his ease and his hips are lower again. Before, the floor's rule held every stance 6 cm under the floor his feet stand on (WORLD.terrain.sag, the give of
    /// bent knees over uneven ground), at ease too: his pose asked knees at 174 degrees and he stood at 137, hips 3.5 % of his height low. Measured after: knees 169 to 175 degrees.
    /// And a hand with nothing in it hangs: before, both fists were asked by the belt with the elbows square (95 degrees), a runner's place; after, the fist is under its shoulder by 0.97 of
    /// the arm, the elbow at 153 to 161 degrees.
    /// </summary>
    public class WaitingStandsUpTests
    {
        private static Tables T => OrdersTool.T;

        private static double Knee(Fighter he, int hip, int knee, int foot)
        {
            double[] x = he.X;
            double ux = x[hip * 3] - x[knee * 3], uy = x[hip * 3 + 1] - x[knee * 3 + 1], uz = x[hip * 3 + 2] - x[knee * 3 + 2];
            double vx = x[foot * 3] - x[knee * 3], vy = x[foot * 3 + 1] - x[knee * 3 + 1], vz = x[foot * 3 + 2] - x[knee * 3 + 2];
            return Math.Acos((ux * vx + uy * vy + uz * vz) / Math.Sqrt((ux * ux + uy * uy + uz * uz) * (vx * vx + vy * vy + vz * vz))) * 180 / Math.PI;
        }

        [Test]
        public void HeWhoWaitsStandsOnStraightLegsAndIsInHisGuardAtOnceWhenSomeoneComes()
        {
            var said = new List<string>();
            var bad = new List<string>();
            foreach (string preset in new[] { "amateur", "mingSpear", "swordSaint", "pike", "veteran" })
            {
                if (!T.Body.Presets.ContainsKey(preset)) continue;
                var solids = new[] { new SolidSpec { Kind = "slab", At = new[] { 0.0, 0 }, Size = new[] { 800.0, 40 }, Top = 0, Bottom = -2, Style = "grass" } };
                World world = Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[preset]), Corner = "red" }, new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["mingSpear"]), Corner = "blue" } },
                    WorldContent.Load(T).Given(new WorldOptions { Seed = 1, KitLevel = _ => 0, Arena = new Arena { HalfX = 400, HalfZ = 20, Terrain = Terrain.CreateTerrain(T.Config, solids) } }));
                Fighter he = world.Fighters[0], foe = world.Fighters[1];
                Fighters.PlaceFighter(he, 0.5, 0);
                Fighters.PlaceFighter(foe, -190, 0);
                Engine.Sim.Advance(world, 6, (w, dt) => { });
                double H = (double)he.Body.HeightM;
                double left = Knee(he, P.LHip, P.LKnee, P.LFoot), right = Knee(he, P.RHip, P.RKnee, P.RFoot), rest = (double)RunAsSeenTests.Inner(he, "Rest"), hips = he.X[P.Pelvis * 3 + 1] / H;
                // (A hand with nothing in it hangs: no higher over the floor than its shoulder less nine tenths of the arm, the elbow nearly straight.)
                double armLength = he.Body.Lengths.UpperArm + he.Body.Lengths.ForearmToFist;
                string hands = "";
                bool hung = true;
                foreach (bool leftHand in new[] { true, false })
                {
                    if (he.Intent?.WeaponArms != null && he.Intent.WeaponArms.Contains(leftHand ? "l" : "r") || he.Shield != null && leftHand) continue;
                    int shoulder = leftHand ? P.LShoulder : P.RShoulder, elbow = leftHand ? P.LElbow : P.RElbow, hand = leftHand ? P.LHand : P.RHand;
                    double drop = (he.X[shoulder * 3 + 1] - he.X[hand * 3 + 1]) / armLength, bend = Knee(he, shoulder, elbow, hand);
                    hands += string.Format(CultureInfo.InvariantCulture, ", a free hand {0:0.00} of his arm under its shoulder, elbow {1:0} degrees", drop, bend);
                    if (drop < 0.9 || bend < 150) hung = false;
                }
                Fighters.PlaceFighter(foe, he.Root[0] - 3, 0);
                Engine.Sim.Advance(world, 1, (w, dt) => { });
                double after = he.X[P.Pelvis * 3 + 1] / H, restAfter = (double)RunAsSeenTests.Inner(he, "Rest");
                string line = string.Format(CultureInfo.InvariantCulture, "{0}: at ease {1:0.00}, knees {2:0} and {3:0} degrees, hips {4:0.000} of his height; a second after an enemy is at 3 m: at ease {5:0.00}, hips {6:0.000}",
                    preset, rest, left, right, hips, restAfter, after) + hands;
                said.Add(line);
                if (!hung || rest < 0.9 || Math.Max(left, right) < 165 || Math.Min(left, right) < 155 || restAfter > 0.2 || after > hips - 0.01 || he.State != "up") bad.Add(line);
            }
            TestContext.Out.WriteLine(string.Join("\n", said));
            Assert.That(said.Count, Is.GreaterThan(2), "men tried");
            Assert.That(bad, Is.Empty, "men who do not stand up to wait, or do not come back to their guard:\n" + string.Join("\n", bad));
        }
    }
}
