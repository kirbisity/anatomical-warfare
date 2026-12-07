// src/command.js's part of `decide` (slice C8k, B5's that a foot fight reaches): orderedFocus (command.js:1034), obeyOrder (:1076) and
// shootFromPlace (:1160), line for line in the source's order. orderKeepsPlace (:1108) is C8b6's (CommandFns.Keep.cs), withinReach (:1014)
// and goToPlace (:1130) C8b part 1's (CommandFns.World.cs).
// The order itself lives in keys the census never saw: world.commands' and world.groupCommands' entries (kind, by, at, dir, serial, final,
// places, offset, engage, leash, shootWithin) and his record of it, fighter.order (serial, spot, ranks, target, retargetAt, halted, joined).
// orderFor (C8b6) reads both maps as absent (D19) and finds no order; so each function here returns on its first line, as the source does
// with no order, and past it throws NotPorted naming the gap (needs/c8k.md). placeFor (:1114) takes the order as its argument: no type holds
// it, so it is not written (c8k LIST.md). shootFromPlace takes no order and is written whole; only obeyOrder past an order calls it.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class CommandFns
    {
        private static double N(double? x) => x ?? double.NaN;

        /// <summary>The order past orderFor: the keys the census never saw (D19).</summary>
        private static NotPortedException NoOrder(string site) =>
            new NotPortedException(site + ": the order (world.commands' or world.groupCommands' entry) and his record of it (fighter.order), keys the census never saw (needs/c8k.md)");

        // ---- command.js:1034 orderedFocus ------------------------------------------------------------------------------------------------

        /// <summary>
        /// command.js:1034 orderedFocus(world, fighter, chosen): the man to fight under the order, after his own choice `chosen`: on a charge,
        /// the man already on him if one is, else the nearest enemy in the way given (fewest of his side on him first); otherwise `chosen`.
        /// </summary>
        public static Fighter OrderedFocus(AiData d, World world, Fighter fighter, Fighter chosen)
        {
            bool command = OrderFor(world, fighter);
            // (`!command || command.kind !== 'charge' || !chosen`: with no order, his own choice.)
            if (!command) return chosen;
            throw NoOrder("command.js:1035 orderedFocus");
        }

        // ---- command.js:1076 obeyOrder ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// command.js:1076 obeyOrder(world, fighter, opponent, style, dt): what the order has him do this tick: 'obeyed' (it has set his
        /// footwork), 'fight' (fight the man before him, out of the ranks) or null (no order he hears, or one that leaves him to his ranks).
        /// </summary>
        public static string ObeyOrder(AiData d, World world, Fighter fighter, Fighter opponent, StyleSpec style, double dt)
        {
            bool command = OrderFor(world, fighter);
            if (!command || opponent == null) return null;
            throw NoOrder("command.js:1078 obeyOrder");
        }

        // ---- command.js:1160 shootFromPlace ----------------------------------------------------------------------------------------------

        /// <summary>
        /// command.js:1160 shootFromPlace(world, fighter, opponent, style, within = Infinity): a shooter at his place shoots from it (or spans
        /// again), as a man in the ranks does; not at a man further than `within` m.
        /// </summary>
        public static void ShootFromPlace(AiData d, World world, Fighter fighter, Fighter opponent, StyleSpec style, double within = double.PositiveInfinity)
        {
            Weapon weapon = fighter.Weapon;
            StyleRanged gun = style.Ranged != null && weapon != null && weapon.Held && weapon.Spec.Ranged == true && weapon.Spent != true ? style.Ranged : null;
            if (gun == null || opponent.State != "up" || CommandApart(CommandAt(fighter), CommandAt(opponent)) > within) return;
            if (weapon.Spec.Shot != null && !weapon.Loaded)
            {
                fighter.Reloading = true;
                fighter.JsSet("reloading");
                return;
            }
            fighter.Reloading = false;
            fighter.JsSet("reloading");
            if (fighter.Punch != null || fighter.Cooldown > 0) return;
            fighter.AimAt = opponent.Id;
            fighter.JsSet("aimAt");
            string zone = world.Rng.Next() < N(gun.HeadShare) ? "head" : "body";
            if (IntentFns.ThrowPunch(world, fighter, gun.Move ?? "shoot", zone))
            {
                fighter.Punch.Quick = true;
                fighter.Cooldown = gun.Between[0] + world.Rng.Next() * gun.Between[1];
                fighter.JsSet("cooldown");
            }
        }
    }
}
