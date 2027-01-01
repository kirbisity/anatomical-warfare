// The engine's entry points (unity/ENGINE-DESIGN.md section 2.4), as tools/oracle.js uses the source's
// (tools/oracle.js:127 `advance, boutWinner, placeFighter, throwPunch, step`, :125 `thinkAll`). ThrowPunch is still a stub.
using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    /// <summary>The think a caller passes to Advance (physics.js:5419 `think`): `thinkAll` in a fight, null for none.</summary>
    public delegate void Think(World world, double dt);

    /// <summary>What createWorld takes beside the men (physics.js:2321). Null = the source's default. Fields come with C7.1.</summary>
    public sealed partial class WorldOptions
    {
        /// <summary>`seed = 1`, taken `&gt;&gt;&gt; 0` (:2324).</summary>
        public uint Seed = 1;
        public Arena Arena;
        public string Place;
        public string Climate;
        public double? TimeLimit;
        public string HeldGround;
    }

    public static class Sim
    {
        /// <summary>physics.js:2321 createWorld (C7.1, Physics/Worlds.cs): the fight's world from its men and options, under these tables.</summary>
        public static World CreateWorld(Tables tables, IReadOnlyList<WorldEntry> fighterInputs, WorldOptions options = null) => Hacs.Sim.Physics.Worlds.CreateWorld(tables, fighterInputs, options);

        /// <summary>physics.js:5073 step: `Stepping.Step(world, dt)`.</summary>
        public static void Step(World world, double dt) => Stepping.Step(world, dt);

        /// <summary>
        /// physics.js:5419 advance(world, seconds, think = null, stepSeconds = 1 / 60): the manual test hook. While more than 1e-9 s is left, a
        /// step of `Math.min(stepSeconds, left)`: the think first if one is given, then the step; `left` less that step.
        /// </summary>
        public static void Advance(World world, double seconds, Think think = null, double stepSeconds = 1.0 / 60.0)
        {
            double left = seconds;
            while (left > 1e-9)
            {
                double dt = Hacs.Sim.Foundation.Js.Min(stepSeconds, left);
                if (think != null) think(world, dt);
                Step(world, dt);
                left -= dt;
            }
        }

        /// <summary>physics.js:11932 boutWinner (C7.4b, Physics/Wounds.Clashes.cs): the corner that has won, or null.</summary>
        public static string BoutWinner(World world) => Hacs.Sim.Physics.Wounding.BoutWinner(world);

        /// <summary>physics.js:2109 placeFighter (C7.1, Physics/Fighters.cs; `z = fighter.root[1]` when not given).</summary>
        public static void PlaceFighter(Fighter fighter, double x, double? z = null) => Hacs.Sim.Physics.Fighters.PlaceFighter(fighter, x, z);

        /// <summary>physics.js:2945 throwPunch: the punch begun, or null. Its options come with C7.3b.</summary>
        public static object ThrowPunch(World world, Fighter fighter, string type, string zone = null) => throw new System.NotImplementedException();
    }
}
