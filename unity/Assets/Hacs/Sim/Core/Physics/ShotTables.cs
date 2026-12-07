// The module tables of the shot modules (slice C7.5c), in each module's order: suppression.js NEAR_MISS, VOLLEY_SHOCK, MISSILE_HIT; cover.js
// COVER; ranged.js SUPPORT_GRIP, SADDLE_SPREAD, LONG_GUN, CYLINDER_LOAD, MAGAZINE_CHANGE, TUBE_LOAD, FAR_OFF_LINE, NEAR_OFF_LINE, ARROW_PATH,
// FIRE_LANE, BULLET_JOINT; net.js CATCHES; throwable.js WHOLE_BODY, THROW_KEYS; beltpistol.js DRAWN_FROM, POINTED. Reached as
// `world.Tables.Shot` (Engine/Tables.Shot.cs): one per Tables, immutable after it is made. The numbers are generated from the live modules
// (Tools~/gen-shottables.mjs, Physics/ShotTables.g.cs, slice GT3); here is what the modules make with code: WHOLE_BODY, made at load from
// PARTICLES, and the shapes of a staged load. throwable.js THROW_KEYS' `at` are made from weapons.js THROW: ThrowableFns.ThrowKeyAt reads
// its times there. Bound to the live modules bit for bit by Tests/ShotGoldenTests.cs.
using System.Collections.Generic;

namespace Hacs.Sim.Physics
{
    public sealed partial class ShotTables
    {
        /// <summary>throwable.js:37 WHOLE_BODY: every particle, an equal share `[index, 1]`. One list, pushed by reference with each blast.</summary>
        public readonly List<double[]> WholeBody = new List<double[]>();

        public ShotTables()
        {
            for (int index = 0; index < P.Count; index += 1) WholeBody.Add(new double[] { index, 1 });
        }
    }

    /// <summary>A staged load (MAGAZINE_CHANGE, TUBE_LOAD): the gun as held, the pouch, the support hand's stops, and its own shares.</summary>
    public sealed class StagedLoad
    {
        public readonly double[] Hand;
        public readonly double[] Dir;
        public readonly double[] Pouch;
        public readonly LoadStop[] Stops;
        /// <summary>MAGAZINE_CHANGE's drop, take, seat; NaN (undefined) on TUBE_LOAD, which has none.</summary>
        public readonly double Drop, Take, Seat;
        /// <summary>TUBE_LOAD's pushed; NaN (undefined) on MAGAZINE_CHANGE.</summary>
        public readonly double Pushed;

        public StagedLoad(double[] hand, double[] dir, double[] pouch, LoadStop[] stops, double drop = double.NaN, double take = double.NaN, double seat = double.NaN, double pushed = double.NaN)
        {
            Hand = hand;
            Dir = dir;
            Pouch = pouch;
            Stops = stops;
            Drop = drop;
            Take = take;
            Seat = seat;
            Pushed = pushed;
        }

        /// <summary>`load[stop.body]`: the only body place a stop names is the pouch.</summary>
        public double[] BodyPlace(string name) => name == "pouch" ? Pouch : throw new System.InvalidOperationException("a staged load has no " + name);
    }

    /// <summary>A stop of a staged load: `{ at, gun: [along, up] }` or `{ at, body: 'pouch' }`.</summary>
    public sealed class LoadStop
    {
        public readonly double At;
        public readonly double[] Gun;
        public readonly string Body;

        private LoadStop(double at, double[] gun, string body)
        {
            At = at;
            Gun = gun;
            Body = body;
        }

        public static LoadStop OnGun(double at, double along, double up) => new LoadStop(at, new[] { along, up }, null);

        public static LoadStop OnBody(double at, string body) => new LoadStop(at, null, body);
    }
}
