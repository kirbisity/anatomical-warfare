// Slice C7.3b (intent): src/physics/deflect.js, the deflect (WORLD.deflect): when a man's guard went up and whether it is fresh, the window
// his weapon gives him, how much of the guard is left as he holds it, whether a meeting now is a deflect, and a big one's breaking open.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class Deflect
    {
        private static double N(double? x) => x ?? double.NaN;

        /// <summary>deflect.js:8 GUARDING_DEFENCES.has(name): the guard, a weapon's or a shield's block, a parry.</summary>
        private static bool GuardingDefence(string name) => name == "guard" || name == "weaponBlock" || name == "shieldBlock" || name == "parry";

        /// <summary>deflect.js:11 deflectsWith(fighter): his guard a deflect (a weapon in hand, no shield, not a ranged weapon).</summary>
        public static bool DeflectsWith(Fighter fighter) =>
            fighter?.Weapon != null && fighter.Weapon.Held && fighter.Shield == null && !JsTruth.Of(fighter.Weapon.Spec.Ranged);

        /// <summary>deflect.js:19 guarding(fighter): guarding now (the guard held, or a block or parry under way, and no stroke of his own).</summary>
        public static bool Guarding(Fighter fighter)
        {
            // (A man broken open by a big deflect has no guard at all: bigDeflect.)
            if (fighter.BrokenOpen > 0) return false;
            return (fighter.GuardHeld == true || GuardingDefence(fighter.Defence?.Name)) && fighter.Punch == null;
        }

        /// <summary>deflect.js:29 noteGuard(world, fighter): the moment his guard went up, whether it came up fresh, when it last came down.</summary>
        public static void NoteGuard(World world, Fighter fighter)
        {
            bool up = Guarding(fighter);
            if (up && fighter.GuardUp != true)
            {
                Set(fighter, "guardUp");
                fighter.GuardUp = true;
                Set(fighter, "guardSince");
                fighter.GuardSince = world.Time;
                Set(fighter, "guardFresh");
                fighter.GuardFresh = world.Time - (fighter.GuardDownAt ?? double.NegativeInfinity) >= world.Tables.Config.World.Deflect.Spam;
                Feints.GuardRaised(world, fighter);
            }
            else if (!up && fighter.GuardUp == true)
            {
                fighter.GuardUp = false;
                Set(fighter, "guardDownAt");
                fighter.GuardDownAt = world.Time;
            }
        }

        /// <summary>A key set on him (the key log: a new key goes last).</summary>
        private static void Set(Fighter fighter, string key) => fighter.JsSet(key);

        /// <summary>deflect.js:43 deflectWindow(fighter): the deflect window (s) his weapon gives him.</summary>
        public static double DeflectWindow(World world, Fighter fighter)
        {
            CfgWorldDeflect spec = world.Tables.Config.World.Deflect;
            WeaponSpec weapon = fighter.Weapon != null && fighter.Weapon.Held ? fighter.Weapon.Spec : null;
            if (weapon == null) return 0;
            double reach = N(fighter.Body.Reach);
            double ratio = Effort.WeaponInertia(weapon, reach) / Effort.WeaponInertia(world.Tables.Weapons.Weapons[spec.Ref], reach);
            double own = Js.Min(spec.Most, Js.Max(spec.Least, spec.Window / JsMath.Sqrt(ratio)));
            // (A man the AI plays: `aiShare` of it, WORLD.deflect.)
            return fighter.Player == true ? own : own * spec.AiShare;
        }

        /// <summary>deflect.js:55 deflecting(fighter, time): a meeting of his blade with a blow now is a deflect.</summary>
        public static bool Deflecting(World world, Fighter fighter, double time)
        {
            if (fighter.GuardUp != true || fighter.GuardFresh != true || !DeflectsWith(fighter)) return false;
            // (Unity's own: a guard pressed at a stroke that was only shown is spent on it: Feints.cs.)
            if (Feints.SpentOnAFeint(fighter)) return false;
            return time - N(fighter.GuardSince) <= DeflectWindow(world, fighter);
        }

        /// <summary>deflect.js:64 guardHold(fighter, time): how much of his guard is left as he holds it (0..1).</summary>
        public static double GuardHold(World world, Fighter fighter, double time)
        {
            // (Unity's own: knocked back off his balance he has his feet to see to, and his guard is the less his the nearer he is to going over.)
            double steady = Js.Max(0, 1 - JsMath.Hypot(fighter.Knock[0], fighter.Knock[2]) / world.Tables.Config.World.Balance.Speed);
            if (fighter.GuardUp != true || !DeflectsWith(fighter)) return steady;
            CfgWorldDeflect spec = world.Tables.Config.World.Deflect;
            double held = time - N(fighter.GuardSince);
            double window = DeflectWindow(world, fighter);
            if (held <= window) return steady;
            return steady * Js.Max(0, 1 - (held - window) / Js.Max(1e-6, spec.HoldFor - window));
        }

        /// <summary>deflect.js:77 bigDeflect(fighter, time): the man played's deflect now a big one.</summary>
        public static bool BigDeflect(World world, Fighter fighter, double time)
        {
            if (fighter.Player != true || !Deflecting(world, fighter, time)) return false;
            CfgWorldDeflectBig spec = world.Tables.Config.World.Deflect.Big;
            return time - N(fighter.GuardSince) <= Js.Min(spec.Most, Js.Max(spec.Least, DeflectWindow(world, fighter) * spec.Share));
        }

        /// <summary>
        /// P-DEFLECT (the port's own, the owner 2026-12-18; the web leaves a broken-open man's last footwork as it was, and he walks on into the
        /// man who turned him): a man broken open is held still, his feet planted, and for the first moments of it he is thrown back the one
        /// step a step back is (the stepBack defence's own seconds, moves.js DEFENCES), then stands: the man who deflected him can put the
        /// point through his sights. Everyone, whoever the man and whoever the deflector: the AI thinks nothing for him (Think.cs) so his
        /// last move, strafe and run would otherwise carry on. A man played keeps his own stick.
        /// </summary>
        public static void HoldOpen(World world, Fighter fighter)
        {
            if (fighter.Player == true) return;
            double open = world.Tables.Config.World.Deflect.Big.Open;
            double back = world.Tables.Moves.Defences["stepBack"].Seconds ?? 0;
            double since = open - fighter.BrokenOpen.Value;
            fighter.Move = since < back ? -1 : 0;
            if (fighter.Strafe != null && fighter.Strafe != 0) { fighter.Strafe = 0; fighter.JsSet("strafe"); }
            if (fighter.Running == true) { fighter.Running = false; fighter.JsSet("running"); }
        }

        /// <summary>deflect.js:87 breakOpen(world, fighter, event): the striker of a big deflect broken open (no guard, block or stroke for a while).</summary>
        public static void BreakOpen(World world, Fighter fighter, SimEvent simEvent)
        {
            double seconds = world.Tables.Config.World.Deflect.Big.Open;
            if (fighter.State != FighterStates.Up) return;
            Set(fighter, "brokenOpen");
            fighter.BrokenOpen = seconds;
            fighter.Punch = null;
            fighter.JsSet("punch");
            fighter.Rush = null;
            fighter.JsSet("rush");
            fighter.Defence = null;
            fighter.JsSet("defence");
            fighter.GuardHeld = false;
            // (Not a stagger's length: his arms keep their strength, his blade held off as it was knocked.)
            simEvent.Big = true;
            simEvent.Effects.Add("broken open (" + Js.ToFixed(seconds, 0) + " s)");
        }
    }
}
