// src/physics.js:5304-5417 (slice C7.3a): balance (a man knocked or carried past his feet goes over), the fall, and the player's
// overdraft each step (the faint and the wake). Also the step's Aftermath phase (:5212-5224), whose per-man work is checkBalance's.
// Calls into other slices' code go through RootsFeetPlaceholders until the lead joins them.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class Balance
    {
        private static double N(double? x) => x ?? double.NaN;

        /// <summary>The Aftermath phase (physics.js:5212-5224): per man, his hand speed, the seat or his balance, what comes off him, the sea.</summary>
        public static void Aftermath(World world)
        {
            List<Fighter> fighters = world.Fighters;
            for (int i = 0; i < fighters.Count; i += 1)
            {
                Fighter fighter = fighters[i];
                if (fighter.Dormant == true) continue;
                RootsFeetPlaceholders.TrackHandSpeed(fighter);
                // Heard: a weapon's stroke whooshing through the air, at its fastest.
                if (RootsFeetPlaceholders.Ear(world))
                {
                    List<Weapon> blades = RootsFeetPlaceholders.HeldBlades(fighter);
                    for (int b = 0; b < blades.Count; b += 1) RootsFeetPlaceholders.TrackSwing(world, fighter, blades[b], RootsFeetPlaceholders.StrokeOf(fighter, blades[b]));
                    RootsFeetPlaceholders.TrackPunchSwing(world, fighter);
                }
                if (fighter.Mount != null) RootsFeetPlaceholders.KeepSeat(world, fighter);
                else CheckBalance(world, fighter);
                if (fighter.State != FighterStates.Up && fighter.State != FighterStates.Rising) Props.KnockOff(world, fighter, null);
                if (world.Arena.Terrain != null) RootsFeetPlaceholders.LostToSea(world, fighter);
            }
        }

        /// <summary>
        /// checkBalance(world, fighter) (:5309): a fighter whose hips are knocked moving faster than they meant to move, or are carried too far
        /// outside the feet, goes over: down, not counted, and up again after a moment. Strong legs hold more.
        /// </summary>
        public static void CheckBalance(World world, Fighter fighter)
        {
            // Kneeling over a man held down is a base of its own, not a fall.
            if (fighter.State != FighterStates.Up || JsValueRead.Truthy(fighter.HandsDown) || fighter.Pin != null || fighter.Crawling == true || RootsFeetPlaceholders.OnKnees(fighter)) return;
            // Gathering for a jump or in the air, his feet are no base (the landing is his legs': landJump).
            if (JsValueRead.Truthy(fighter.Jump) && Feet.JumpOf(fighter).Phase != "land") return;
            Config config = world.Tables.Config;
            CfgWorld w = config.World;
            BodyModel body = fighter.Body;
            double legRatio = body.MotorForce[P.Pelvis] / (N(body.MassKg) * w.Gravity);
            // Worn joints step less sharply (aging.js).
            double legs = Js.Max(0.5, Js.Min(1.3, legRatio / w.LegStrengthTypical)) * (w.JointFootwork + (1 - w.JointFootwork) * (body.Joints ?? 1))
                * (1 - w.Balance.LegDamageCost * Js.Min(1, (fighter.LegDamage.L + fighter.LegDamage.R) / (2 * RootsFeetPlaceholders.LegCapacity())));
            double knock = JsMath.Hypot(fighter.Knock[0], fighter.Knock[2]);
            // The legs soak the knock up over a few tenths of a second, stepping.
            double decay = JsMath.Exp(-w.Balance.AbsorbPerSecond * world.LastDt);
            double[] was = fighter.Knock;
            var decayed = new double[was.Length];
            for (int i = 0; i < was.Length; i += 1) decayed[i] = was[i] * decay;
            fighter.Knock = decayed;
            // Carried outside a two-footed base counts too (one foot up is a kick).
            bool planted = fighter.Feet.L.Lifted != true && fighter.Feet.R.Lifted != true;
            // (A runner's hips are never over a base; an animal running on all fours, or a body on its knuckles, has its base to its hands.)
            bool fours = (fighter.Rush != null && RootsFeetPlaceholders.StyleChargeFours(fighter.Style)) || RootsFeetPlaceholders.QuadBearing(fighter);
            double outside = fours
                ? OutsideBase(RootsFeetPlaceholders.Point(fighter.X, P.Pelvis), Between(fighter, P.LFoot, P.RFoot), RootsFeetPlaceholders.HandsBase(fighter))
                : planted && !Feet.Striding(config, fighter) ? OutsideBase(RootsFeetPlaceholders.Point(fighter.X, P.Pelvis), RootsFeetPlaceholders.Point(fighter.X, P.LFoot), RootsFeetPlaceholders.Point(fighter.X, P.RFoot)) : 0;
            double legLength = body.Lengths.Thigh + body.Lengths.Shank;
            // Heels make it easy to go over; riot gear's wide stance and weight, hard. (Wet clay, a ladder's rails, spent legs.)
            double tired = 1 - w.Rise.LegFatigue * (1 - Overdraft.FatigueScale(config, fighter.Stamina) * HeatFns.HeatStrength(config, fighter));
            double footing = legs * tired * body.Gear.Balance * (JsValueRead.Truthy(fighter.Netted) ? world.Tables.Weapons.Net.Footing : 1) * (fighter.Mired != null ? fighter.Mired.Footing : 1)
                * (JsValueRead.Truthy(fighter.Climbing) ? RootsFeetPlaceholders.LaddersClimbHold() : 1);
            // Knocked about in armour: reeling, not falling, unless it is too much.
            double pushed = knock / (w.Balance.Speed * footing);
            double overreached = outside / (w.Balance.Reach * legLength * footing);
            if (pushed > 1 || overreached > 1)
            {
                // Driven past his feet by a blow (not by his own lunge): in armour he stumbles and reels, if it was not too much.
                double latest = double.NegativeInfinity;
                for (int i = 0; i < fighter.HitAt.Length; i += 1) latest = Js.Max(latest, fighter.HitAt[i]);
                bool struck = latest > world.Time - w.Stagger.HitWithin;
                if (world.Time < (fighter.StumbleUntil ?? -1)) return;
                // His poise takes the blow's share of it: in heavy armour a step catches him without his reeling.
                double severity = Js.Max(pushed, overreached) / RootsFeetPlaceholders.PoiseOf(fighter);
                if (struck && severity < w.Stagger.StartAt && RootsFeetPlaceholders.Armoured(fighter))
                {
                    fighter.Knock = new double[] { 0, 0, 0 };
                    fighter.StumbleUntil = world.Time + w.Stagger.CatchSeconds;
                    return;
                }
                if (struck && RootsFeetPlaceholders.StaggerInstead(world, fighter, severity))
                {
                    fighter.Knock = new double[] { 0, 0, 0 };
                    fighter.StumbleUntil = world.Time + w.Stagger.CatchSeconds;
                    return;
                }
            }
            else RootsFeetPlaceholders.Stagger(world, fighter, pushed);
            if (knock > w.Balance.Speed * footing || outside > w.Balance.Reach * legLength * footing)
            {
                fighter.Knock = new double[] { 0, 0, 0 };
                // (Driven by the press this step, physics/press.js: borne down by the men pushing.)
                string reason = knock > w.Balance.Speed * footing ? (fighter.Press != null && fighter.Press.Knock > 0 ? "borne down by the press" : "knocked off balance") : "overreached";
                Fall(world, fighter, reason, !planted);
            }
        }

        /// <summary>`between(a, b)` (:5329): the middle of two particles.</summary>
        private static double[] Between(Fighter fighter, int a, int b) => V3.Scale(V3.Add(RootsFeetPlaceholders.Point(fighter.X, a), RootsFeetPlaceholders.Point(fighter.X, b)), 0.5);

        /// <summary>fall(world, fighter, reason, onOneFoot = false) (:5368): over he goes (not counted as a knockdown): the muscles let go, and up again after a moment.</summary>
        public static void Fall(World world, Fighter fighter, string reason, bool onOneFoot = false)
        {
            fighter.State = FighterStates.Down;
            RootsFeetPlaceholders.ShakenLoose(world, fighter);
            fighter.Punch = null;
            fighter.Rush = null;
            fighter.Clinch = null;
            fighter.DownTimer = world.Tables.Config.World.Balance.FallSeconds;
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "fell", Fighter = fighter.Id, OnOneFoot = onOneFoot, Effects = new List<string> { reason } });
        }

        /// <summary>
        /// overdraftStep(world, fighter, dt) (:5382): the player's overdraft each step: a cost past the floor has made him faint (`faintDue`); the
        /// grace after waking runs down; the screen's black is held while he lies in the faint and clears once he is getting up.
        /// </summary>
        public static void OverdraftStep(World world, Fighter fighter, double dt)
        {
            CfgWorldOverdraft spec = world.Tables.Config.World.Overdraft;
            fighter.FaintGrace = JsValue.Of(Js.Max(0, (JsValueRead.Number(fighter.FaintGrace) ?? 0) - dt));
            if (JsValueRead.Truthy(fighter.FaintDue))
            {
                fighter.FaintDue = JsValue.False;
                // (Not on a horse: the saddle holds him; not already down or getting up.)
                if (fighter.State == FighterStates.Up && fighter.Mount == null) FaintAway(world, fighter);
            }
            if (JsValueRead.Truthy(fighter.Fainted) && fighter.State == FighterStates.Down) fighter.Blackout = JsValue.Of(1);
            else if (JsValueRead.Number(fighter.Blackout) > 0) fighter.Blackout = JsValue.Of(Js.Max(0, JsValueRead.Number(fighter.Blackout).Value - dt / spec.ClearSeconds));
        }

        /// <summary>faintAway(world, fighter) (:5395): out of breath at the floor: down like any fall, for `faintSeconds` at least.</summary>
        private static void FaintAway(World world, Fighter fighter)
        {
            Fall(world, fighter, "fainted");
            fighter.DownTimer = world.Tables.Config.World.Overdraft.FaintSeconds;
            fighter.Fainted = JsValue.True;
            fighter.Blackout = JsValue.Of(1);
        }

        /// <summary>wakeFromFaint(fighter) (:5403): he starts to get up from a faint: breath enough to stand in a daze, and no second faint for a while.</summary>
        public static void WakeFromFaint(Config config, Fighter fighter)
        {
            fighter.Fainted = JsValue.False;
            fighter.Stamina = config.World.Overdraft.WakeStamina;
            fighter.WindDebt = 0;
            fighter.FaintGrace = JsValue.Of(config.World.Overdraft.GraceSeconds);
        }

        /// <summary>outsideBase(at, first, second) (:5411): how far a point is outside the base between two feet (m, on the floor).</summary>
        public static double OutsideBase(double[] at, double[] first, double[] second)
        {
            double across0 = second[0] - first[0], across1 = second[2] - first[2];
            double lengthSquared = across0 * across0 + across1 * across1;
            double share = lengthSquared > 1e-9 ? Js.Max(0, Js.Min(1, ((at[0] - first[0]) * across0 + (at[2] - first[2]) * across1) / lengthSquared)) : 0;
            return JsMath.Hypot(at[0] - (first[0] + across0 * share), at[2] - (first[2] + across1 * share));
        }
    }
}
