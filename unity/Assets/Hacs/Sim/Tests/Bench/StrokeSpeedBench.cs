// How fast each weapon's strokes go in the air: the tip's peak speed, when, the main hand's, and for how much of the stroke both hands were on it. By name; HACS_BENCH_OUT.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    [Explicit("a measurement: run by name")]
    public class StrokeSpeedBench
    {
        [Test]
        public void EveryStrokeOfEveryWeaponInTheAir()
        {
            Tables t = OrdersTool.T;
            var said = new List<string>();
            foreach (KeyValuePair<string, StyleSpec> style in t.Moves.Styles)
            {
                if (style.Value.Attacks == null) continue;
                foreach (string move in style.Value.Attacks.Select(a => a.Key))
                {
                    if (!t.Moves.All.TryGetValue(move, out MoveSpec spec) || spec.Path != "blade" || spec.Couched != null) continue;
                    foreach (bool heavy in new[] { false, true })
                    {
                        BodyInputs one = BodyInputsClone.Of(t.Body.Presets["odachi"]);
                        one.Style = style.Key; one.Outfit = null;
                        World world = Engine.Sim.CreateWorld(t, new List<WorldEntry> { new WorldEntry { Inputs = one, Corner = "red" }, new WorldEntry { Inputs = BodyInputsClone.Of(t.Body.Presets["contender"]), Corner = "blue" } },
                            WorldContent.Load(t).Given(new WorldOptions { Seed = 7, KitLevel = _ => 0 }));
                        Fighter he = world.Fighters[0], foe = world.Fighters[1];
                        if (he.Weapon == null || he.Mount != null || he.Weapon.Spec.Hands == "one") break;
                        string kind = he.Weapon.Kind;
                        Fighters.PlaceFighter(he, 0, 0); Fighters.PlaceFighter(foe, 6, 0);
                        Engine.Sim.Advance(world, 0.8);
                        if (!IntentFns.ThrowPunch(world, he, move, null, heavy: heavy, man: foe)) continue;
                        double tip = 0, at = 0, hand = 0, from = world.Time; int steps = 0, both = 0;
                        Engine.Sim.Advance(world, (spec.ExtendUntil ?? 0.3) + (heavy ? 0.5 : 0.05), (w, dt) =>
                        {
                            if (he.Punch == null || he.Weapon == null) return;
                            steps++; if (he.Weapon.TwoHanded) both++;
                            double v = Length(he.Weapon.TipVelocity), h = Length(new[] { he.V[P.RHand * 3], he.V[P.RHand * 3 + 1], he.V[P.RHand * 3 + 2] });
                            if (v > tip) { tip = v; at = w.Time - from; }
                            hand = Math.Max(hand, h);
                        });
                        said.Add(string.Format(CultureInfo.InvariantCulture, "{0}\t{1}\t{2}\t{3}\t{4:0.0}\t{5:0.00}\t{6:0.0}\t{7:0}", kind, style.Key, move, heavy ? "heavy" : "quick", tip, at, hand, 100.0 * both / Math.Max(1, steps)));
                    }
                }
            }
            File.WriteAllLines(Environment.GetEnvironmentVariable("HACS_BENCH_OUT"), said);
        }

        private static double Length(double[] v) => v == null ? 0 : Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]);
    }
}
