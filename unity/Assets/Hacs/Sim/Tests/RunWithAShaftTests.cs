// Unity's own (the motion lane; the owner's fault "Bayara on foot when running glitch out"): a man who runs with what he holds in both hands stays on his feet.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Every long shaft held in two hands (the run's "pole" carry), in the hands of the first preset that has it: alone on flat ground, no enemy within 190 m, from a stand into a run and on for
    /// five seconds. His trunk never goes past level, his hips stay over three tenths of his height, he is never down. Before, each man whose shaft is too long for one hand at a run and whose
    /// other hand holds behind the main one (the heavy spear of the Bayara, of the Han and Jin lancers and of Li Rusong, the wolf brush, a lance afoot) went head over heels every 1.2 s, his
    /// state "up" throughout: the run's carry asked that other hand behind his own back (WeaponIntentFns.CarriedTargets). Measured before: heavy spear hips 0.20 and trunk 1.24 rad, wolf brush
    /// 0.12 and 1.92, lance 0.14 and 0.73; after: 0.40 and 0.42, 0.39 and 0.49, 0.33 and 0.46.
    /// He is set down and stands two seconds first, settling to his ease, and the same holds there. (Seen in a battle of five lancers set down 40 m from the enemy: three tipped over backwards
    /// in the first second as the point went up, both hands still on the shaft. Alone on this floor none falls, before or after; what this test shows of it is the trunk's sway in those two
    /// seconds: heavy spear 0.23 rad before and 0.15 after, wolf brush 0.25 and 0.14, zweihander 0.31 and 0.16, where a man who only stands has 0.14.)
    /// </summary>
    public class RunWithAShaftTests
    {
        private static Tables T => OrdersTool.T;

        [Test]
        public void NobodyWhoRunsWithBothHandsOnALongShaftGoesHeadOverHeels() => Run(true);

        /// <summary>
        /// The same of every weapon held in two hands, the run's other carries too. Before, the kanabo's man went over (hips 0.08 of his height, trunk 2.83 rad): too heavy to slope in one
        /// hand, both hands stay on it, and the lower hand was asked across his own belly to beyond the far shoulder. After: trunk at a steady 0.12 rad at the run.
        /// </summary>
        [Test]
        public void NobodyWhoRunsWithBothHandsOnHisWeaponGoesHeadOverHeels() => Run(false);

        private static void Run(bool shafts)
        {
            var seen = new HashSet<string>();
            var said = new List<string>();
            var bad = new List<string>();
            foreach (string preset in T.Body.Presets.Keys)
            {
                BodyInputs own = BodyInputsClone.Of(T.Body.Presets[preset]);
                var solids = new[] { new SolidSpec { Kind = "slab", At = new[] { 0.0, 0 }, Size = new[] { 800.0, 40 }, Top = 0, Bottom = -2, Style = "grass" } };
                World world;
                try
                {
                    world = Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = own, Corner = "red" }, new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["mingSpear"]), Corner = "blue" } },
                        WorldContent.Load(T).Given(new WorldOptions { Seed = 1, KitLevel = _ => 0, Arena = new Arena { HalfX = 400, HalfZ = 20, Terrain = Terrain.CreateTerrain(T.Config, solids) } }));
                }
                catch (Exception) { continue; }
                Fighter he = world.Fighters[0];
                if (he.Weapon == null || !he.Weapon.Held || he.Weapon.Spec.Hands != "two" || he.Mount != null || he.Body.Gear.Machine || he.Quad != null || (shafts && WeaponIntentFns.CarryKind(T, he.Weapon.Spec) != "pole") || !seen.Add(he.Weapon.Kind)) continue;
                Fighters.PlaceFighter(he, 0.5, 0);
                Fighters.PlaceFighter(world.Fighters[1], -190, 0);
                double H = (double)he.Body.HeightM, lowest = double.PositiveInfinity, most = 0, fastest = 0, lowestStood = double.PositiveInfinity, mostStood = 0;
                double arm = he.Body.Lengths.UpperArm + he.Body.Lengths.ForearmToFist, beyond = 0;
                bool down = false;
                Engine.Sim.Advance(world, 7.5, (w, dt) =>
                {
                    if (w.Time > 2) { he.GoTo = new[] { he.Root[0] + 60, 0.0, 0 }; he.Running = true; he.RunMode = false; he.Walking = false; he.Move = 1; he.Strafe = 0; }
                    double across = Math.Sqrt(Math.Pow(he.X[P.Neck * 3] - he.X[P.Pelvis * 3], 2) + Math.Pow(he.X[P.Neck * 3 + 2] - he.X[P.Pelvis * 3 + 2], 2));
                    most = Math.Max(most, Math.Atan2(across, he.X[P.Neck * 3 + 1] - he.X[P.Pelvis * 3 + 1]));
                    lowest = Math.Min(lowest, he.X[P.Pelvis * 3 + 1] / H);
                    if (w.Time <= 2) { lowestStood = lowest; mostStood = most; }
                    // (Standing, no hand is asked where its arm does not reach from its shoulder as the pose has it.)
                    if (w.Time <= 2 && he.Intent != null && he.Desired != null)
                        foreach (bool leftHand in new[] { true, false })
                        {
                            double[] asked = leftHand ? he.Intent.LHand : he.Intent.RHand, shoulder = he.Desired[leftHand ? P.LShoulder : P.RShoulder];
                            if (asked != null) beyond = Math.Max(beyond, Math.Sqrt(Math.Pow(asked[0] - shoulder[0], 2) + Math.Pow(asked[1] - shoulder[1], 2) + Math.Pow(asked[2] - shoulder[2], 2)) / arm);
                        }
                    fastest = Math.Max(fastest, Math.Sqrt(he.RootVelocity[0] * he.RootVelocity[0] + he.RootVelocity[1] * he.RootVelocity[1]));
                    if (he.State != "up") down = true;
                });
                string line = he.Weapon.Kind + " (" + preset + "): hips no lower than " + lowest.ToString("0.00", CultureInfo.InvariantCulture) + " of his height, trunk at most " + most.ToString("0.00", CultureInfo.InvariantCulture)
                    + " rad from upright (standing, the first 2 s: " + lowestStood.ToString("0.00", CultureInfo.InvariantCulture) + " and " + mostStood.ToString("0.00", CultureInfo.InvariantCulture) + ", a hand asked to " + beyond.ToString("0.00", CultureInfo.InvariantCulture) + " of his arm's length from its shoulder), " + fastest.ToString("0.0", CultureInfo.InvariantCulture) + " m/s" + (down ? ", DOWN" : "");
                said.Add(line);
                if (down || lowest < 0.3 || most > Math.PI / 2 || fastest < 2) bad.Add(line);
            }
            TestContext.Out.WriteLine(string.Join("\n", said));
            Assert.That(said.Count, Is.GreaterThan(shafts ? 8 : 10), "weapons held in two hands");
            Assert.That(bad, Is.Empty, "men who do not run on their feet:\n" + string.Join("\n", bad));
        }
    }
}
