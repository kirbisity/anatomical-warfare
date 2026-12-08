// SRC-MOVE-3 (night-r2 515af919, D38): src/ai.js's merciless man past `merciless` (AiFns.Shock.cs): cutDown (ai.js:3977), strikeHeld (:3986),
// runStrikeMove (:3998), strikeOnRun (:4011) and runStrikeReach (:4023), line for line in the source's order. The draws are the world's
// generator (world.Rng; world.random in the source), drawn where and as often as the source draws: cutDown's pickWeighted over his style's
// strikes once it is past its early return, then restAfterAttack only if startLowStrike began. lowstrike.js's startLowStrike is
// LowStrikeFns' (Core/AI since D38a). runStrikeMove, strikeOnRun and runStrikeReach are exported by the source for levelmode/awareness.js
// (b3, not ported): public here, nothing in the port calls them yet. strikeHeld has no `world` in the source; the C# reads the tables
// (MOVES) and IntentFns.LimbGone through it, so it takes the world, as do runStrikeReach and runStrikeMove's callers.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    /// <summary>ai.js:3986 strikeHeld's `{ spec, held }`: the move, and the blade or weapon it is made with (null: none held).</summary>
    public sealed class HeldStrike
    {
        public MoveSpec Spec;
        public WeaponSpec Held;
    }

    public static partial class AiFns
    {
        // ---- ai.js:3977 cutDown ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:3977 cutDown: a merciless man's blow at his man low before him: the player's own low strike (lowstrike.js), begun within
        /// WORLD.lowStrike `within` of him, his rest after it (restAfterAttack, his plan's tempo); farther off he closes, and between blows he
        /// stands over him.
        /// </summary>
        internal static void CutDown(AiData d, World world, Fighter fighter, Fighter opponent, StyleSpec style, StrategySpec plan, double distance)
        {
            Tables t = world.Tables;
            fighter.Strafe = 0;
            fighter.JsSet("strafe");
            fighter.Move = distance > t.Config.World.LowStrike.Within ? 1 : 0;
            if (fighter.Move > 0 || fighter.Punch != null || fighter.Cooldown > 0) return;
            // `Object.fromEntries(Object.entries(style.attacks ?? {}).filter(([name]) => MOVES[name]?.kind === 'strike'))`
            var strikes = new OrderedMap<string, double>(jsObjectKeys: true);
            if (style.Attacks != null)
                foreach (KeyValuePair<string, double> entry in style.Attacks) // js-for-of (Object.entries: a copy, then filtered)
                    if (MoveAt(t, entry.Key)?.Kind == "strike") strikes[entry.Key] = entry.Value;
            string wanted = PickWeighted(strikes, world.Rng);
            if (!string.IsNullOrEmpty(wanted) && LowStrikeFns.StartLowStrike(world, fighter, opponent, wanted)) fighter.Cooldown = RestAfterAttack(d, fighter, style, world.Rng) * N(plan.Tempo);
        }

        // ---- ai.js:3986 strikeHeld ------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:3986 strikeHeld: the blade or weapon a strike is made with, if he holds it and the limb is whole (strikeOnRun, runStrikeMove,
        /// groundFight); null if he cannot make it.
        /// </summary>
        internal static HeldStrike StrikeHeld(World world, Fighter fighter, string name)
        {
            MoveSpec spec = MoveAt(world.Tables, name);
            if (spec?.Kind != "strike" || spec.Path == "aim" || IntentFns.LimbGone(world, fighter, spec.Limb)) return null;
            Weapon blade = spec.Path == "blade" ? Arms.BladeFor(fighter, spec) : fighter.Weapon;
            WeaponSpec held = blade != null && blade.Held ? blade.Spec : null;
            return spec.Reach == "weapon" && held == null ? null : new HeldStrike { Spec = spec, Held = held };
        }

        // ---- ai.js:3998 runStrikeMove ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:3998 runStrikeMove: the blow a merciless chaser readies in his run (strikeOnRun): by his style's weights among the strikes he can
        /// make now; null if he has none (and then nothing is drawn).
        /// </summary>
        public static string RunStrikeMove(World world, Fighter fighter)
        {
            var choices = new OrderedMap<string, double>(jsObjectKeys: true);
            OrderedMap<string, double> attacks = StyleAt(world.Tables, fighter.Style)?.Attacks;
            if (attacks != null)
                foreach (KeyValuePair<string, double> entry in attacks) // js-for-of (Object.entries: a copy, then filtered)
                    if (StrikeHeld(world, fighter, entry.Key) != null) choices[entry.Key] = entry.Value;
            return choices.Count > 0 ? PickWeighted(choices, world.Rng) : null;
        }

        // ---- ai.js:4011 strikeOnRun -----------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:4011 strikeOnRun: a blow in his run at the man he chases (levelmode/awareness.js payChases), made once his man will be within its
        /// reach as it comes out (the speed they close at over the move's extendUntil, AI.press `timing` of it). True if thrown; false while it
        /// waits; null if he cannot make it now (his weapon gone, the limb). (As the source: a null `man` with a move he can make is read for
        /// his head's radius before `!man` is tested, a TypeError there and a NullReferenceException here.)
        /// </summary>
        public static bool? StrikeOnRun(AiData d, World world, Fighter fighter, Fighter man, string move)
        {
            double? reach = RunStrikeReach(world, fighter, man, move);
            if (reach == null) return null;
            // (`fighter.lowStrike`: an object or null in the census, LowStrikeState behind a JsValue: truthy when it holds one.)
            if (fighter.Punch != null || fighter.State != "up" || !fighter.LowStrike.IsNullish || man == null || man.State != "up") return false;
            double apart = JsMath.Hypot(man.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]);
            double closing = ClosingSpeed(fighter, man, apart) * d.Ai.Ai.Press.Timing;
            MoveSpec spec = MoveAt(world.Tables, move);
            if (apart > reach.Value + closing * N(spec.ExtendUntil)) return false;
            fighter.Focus = man.Id;
            fighter.JsSet("focus");
            // `MOVES[move].zones?.[0] ?? 'body'`
            string zone = spec.Zones != null && spec.Zones.Length > 0 && spec.Zones[0] != null ? spec.Zones[0] : "body";
            return IntentFns.ThrowPunch(world, fighter, move, zone, man: man);
        }

        // ---- ai.js:4023 runStrikeReach --------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:4023 runStrikeReach: how far (m, hips to hips) a blow reaches `man` (the move's range and his head, as the fight AI's choice of
        /// blows); null if he cannot make it.
        /// </summary>
        public static double? RunStrikeReach(World world, Fighter fighter, Fighter man, string move)
        {
            HeldStrike making = StrikeHeld(world, fighter, move);
            return making != null ? Moves.MoveRange(making.Spec, fighter.Body, making.Held != null ? new MoveWeaponOf(making.Held) : null) + man.Body.Lengths.HeadRadius : (double?)null;
        }
    }
}
