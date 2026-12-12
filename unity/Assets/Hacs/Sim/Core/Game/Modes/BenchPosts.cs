// Where the men of a bench stand (src/sim.js:93 standPosts, lane E-MODES) and the standing Hold its blue side may keep (src/command.js:359
// standingHold): the rosters' Test armour bench (testbench.js armourBench) sets the player in the middle and the gauntlet at their posts.
// createSim (Game/SimSetup.cs) reads a setup's posts: no standard among them (sim.js:80 `{ noStandards: true }`), each man at his post.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Modes
{
    /// <summary>A standing Hold's figures (command.js standingHold's `{ shootWithin, engage, leash }`): null where not given.</summary>
    public sealed class HoldSpec
    {
        public double? ShootWithin;
        public double? Engage;
        public double? Leash;

        /// <summary>`{ ...hold }`: a copy.</summary>
        public HoldSpec Copy() => new HoldSpec { ShootWithin = ShootWithin, Engage = Engage, Leash = Leash };
    }

    /// <summary>sim.js standPosts' `{ red, blue, hold }`: the red lead's post [x, z] (or null), the blue men's in their order, the Hold (or null).</summary>
    public sealed class StandPosts
    {
        public double[] Red;
        public List<double[]> Blue = new List<double[]>();
        public HoldSpec Hold;
    }

    public static class BenchPosts
    {
        /// <summary>
        /// sim.js:100 standPosts(world, { red, blue, hold }): each man stood at his post ([x, z]): the red lead at `red`, the blue side's men at
        /// `blue` in their order; with `hold`, the blue side under a standing Hold (each keeping his post).
        /// </summary>
        public static void Stand(World world, StandPosts posts)
        {
            Fighter lead = null;
            for (int i = 0; i < world.Fighters.Count && lead == null; i++) if (world.Fighters[i].Corner == "red") lead = world.Fighters[i];
            if (lead != null && posts.Red != null) Hacs.Sim.Engine.Sim.PlaceFighter(lead, posts.Red[0], posts.Red[1]);
            int index = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Corner != "blue") continue;
                double[] post = index < posts.Blue.Count ? posts.Blue[index] : null;
                if (post != null) Hacs.Sim.Engine.Sim.PlaceFighter(fighter, post[0], post[1]);
                index += 1;
            }
            if (posts.Hold != null) StandingHold(world, "blue", posts.Hold);
        }

        /// <summary>
        /// command.js:359 standingHold(world, corner, { shootWithin, engage, leash }): a Hold nobody gave (`by: null`), the setup's, to the whole
        /// side: each man keeps his post, steps out to a man `engage` m past both their reaches, after him no further than `leash` m, and a
        /// shooter looses only at one within `shootWithin` m. clearOrders keeps it (only orders someone gave are taken back).
        /// </summary>
        public static void StandingHold(World world, string corner, HoldSpec hold)
        {
            if (world.Commands == null) world.Commands = new OrderedMap<string, Command>(jsObjectKeys: true);
            world.OrderCount = (world.OrderCount ?? 0) + 1;
            world.Commands[corner] = new Command
            {
                Kind = "hold", By = null, At = new double[] { 0, 0 }, Dir = new double[] { 1, 0 }, Since = world.Time, Serial = world.OrderCount.Value, Group = "all",
                ShootWithin = hold?.ShootWithin, Engage = hold?.Engage, Leash = hold?.Leash,
            };
        }
    }
}
