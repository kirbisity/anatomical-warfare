// Slice C7.3b (intent): src/physics/display.js, a display before the fight (a style's `display`: an ape's chest-beat, its strut) and
// src/life.js idleMotion, the small offsets of a man alive in his guard (life.js LIFE's numbers: C7.1's LifeTable holds those lifePhases
// reads; the rest, and DISPLAY, are generated from the source: Tools~/gen-intenttables.mjs, Physics/IntentTables.g.cs).
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class DisplayFns
    {
        // display.js:15 DISPLAY: DrawBack .. HeadUp, generated (IntentTables.g.cs).

        private static double N(double? x) => x ?? double.NaN;

        private static double[] DisplayOf(StyleSpec style, string kind, out double seconds)
        {
            seconds = double.NaN;
            StyleDisplay display = style?.Display;
            if (display == null) return null;
            if (kind == "beat" && display.Beat != null) { seconds = N(display.Beat.Seconds); return new double[0]; }
            if (kind == "strut" && display.Strut != null) { seconds = N(display.Strut.Seconds); return new double[0]; }
            return null;
        }

        /// <summary>display.js:14 startDisplay(world, fighter, kind, opponent): begin a display of `kind` ('beat' or 'strut') at his man; false if he cannot now.</summary>
        public static bool StartDisplay(World world, Fighter fighter, string kind, Fighter opponent)
        {
            StyleSpec style = Arms.StyleOf(world.Tables, fighter.Style);
            if (DisplayOf(style, kind, out double seconds) == null || fighter.Display != null || fighter.Punch != null || fighter.Rush != null || fighter.Clinch != null || fighter.State != FighterStates.Up) return false;
            double side = world.Rng.Next() < 0.5 ? 1 : -1;
            fighter.Display = new Display { Kind = kind, T = 0, Seconds = seconds, Side = side, At = opponent.Id, Upright = kind == "beat" };
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "display", Fighter = fighter.Id, Effects = new System.Collections.Generic.List<string> { kind } });
            return true;
        }

        /// <summary>display.js:24 stepDisplay(fighter, dt): a display under way: its clock; ended when it is done or anything else takes him.</summary>
        public static void StepDisplay(Fighter fighter, double dt)
        {
            Display display = fighter.Display;
            if (display == null) return;
            display.T += dt;
            if (display.T >= display.Seconds || fighter.State != FighterStates.Up || fighter.Punch != null || fighter.Clinch != null || fighter.Defence != null || fighter.Rush != null) { fighter.Display = null; fighter.JsSet("display"); }
        }

        /// <summary>display.js:56 displayPose(fighter, intent): the chest-beat's pose: reared up, chest out, the hands brought onto the chest in turn.</summary>
        public static void DisplayPose(World world, Fighter fighter, Intent intent)
        {
            Display display = fighter.Display;
            if (display == null || display.Kind != "beat") return;
            StyleDisplayBeat spec = Arms.StyleOf(world.Tables, fighter.Style).Display.Beat;
            double H = N(fighter.Body.HeightM);
            Lengths L = fighter.Body.Lengths;
            double arm = L.UpperArm + L.ForearmToFist;
            intent.Lean = N(intent.Lean) - ChestOut;
            intent.Twist = 0;
            IntentFns.Key(intent, "twist");
            intent.GuardTight = false;
            IntentFns.Key(intent, "guardTight");
            intent.HeadOffset = fighter.Vec.Add(intent.HeadOffset ?? fighter.Vec.Of(0, 0, 0), fighter.Vec.Of(0, HeadUp * H, 0));
            IntentFns.Key(intent, "headOffset");
            double[] pelvis = Fighters.ToLocal(fighter, Fighters.Point(fighter.X, P.Pelvis));
            double[] neck = Fighters.ToLocal(fighter, Fighters.Point(fighter.X, P.Neck));
            double[] chest = fighter.Vec.Lerp(pelvis, neck, ChestAt);
            double front = N(fighter.Body.Segments["trunk"].SkinRadius) + OnChest;
            double phase = display.T * N(spec.Hz) * System.Math.PI * 2;
            for (int k = 0; k < 2; k++) // js-for-of [['l', 1, 0], ['r', -1, Math.PI]]
            {
                double sign = k == 0 ? 1 : -1;
                double offset = k == 0 ? 0 : System.Math.PI;
                double @out = Js.Max(0, JsMath.Sin(phase + offset));
                IntentFns.SetHand(intent, k == 0 ? "lHand" : "rHand", fighter.Vec.Of(chest[0] + front + @out * DrawBack * arm * 0.5, chest[1] + @out * 0.05 * H, sign * (L.ShoulderSpan * Apart + @out * DrawBack * arm * 0.5)));
            }
        }
    }

    /// <summary>src/life.js idleMotion and its LIFE numbers (the source's values).</summary>
    public static partial class LifeFns
    {
        // life.js:15 LIFE: BounceHzMin .. StunnedSway and Period(index), generated (IntentTables.g.cs).

        private static double N(double? x) => x ?? double.NaN;

        /// <summary>idleMotion's answer: shares of height and radians to layer over the commanded pose.</summary>
        public sealed class Idle
        {
            public double Dip;
            public double Shift;
            public double[] HeadOffset;
            public double Twist;
            public double Lean;
            public double[] GuardL;
            public double[] GuardR;
        }

        private static double Wave(Life life, int index, double time) => JsMath.Sin((time * System.Math.PI * 2) / Period(index) + life.Phases[index]);

        /// <summary>life.js:39 idleMotion(fighter, time): small offsets to layer over the commanded pose.</summary>
        public static Idle IdleMotion(World world, Fighter fighter, double time)
        {
            Tables t = world.Tables;
            Life life = fighter.Life;
            // (A style with no idle of its own moves as boxing's: STYLES.boxing, the fallback style, a role at S1.)
            StyleIdle style = Arms.StyleOf(t, fighter.Style)?.Idle ?? t.Moves.Styles["boxing"].Idle;
            double training = N(fighter.Body.Inputs.Training);
            double freshness = Js.Max(0.05, 0.35 + 0.65 * fighter.Stamina);
            double loose = fighter.Stun > 0 ? StunnedSway : 1;
            double sway = Sway * loose * N(style.Sway);
            double busy = fighter.Punch != null ? 0.3 : 1;
            double springy = StanceFitFns.StanceAbility(IntentFns.StanceFit(world), fighter.Body).Legs;
            double hz = JsValueRead.Truthy(style.Hz) ? (style.Hz.Value * life.BounceHz) / (BounceHzMin + BounceHzRange / 2) : life.BounceHz;
            double bounce = BounceDepth * N(style.Bounce) * (0.15 + 0.85 * training) * springy * freshness * busy * (0.5 - 0.5 * JsMath.Cos(time * System.Math.PI * 2 * hz));
            double rock = RockDepth * N(style.Rock) * busy * JsMath.Sin(time * System.Math.PI * 2 * RockHz + life.Phases[11]);
            double debt = Overdraft.OverdraftDepth(t.Config, fighter.Stamina);
            CfgWorldOverdraftBreath gasp = t.Config.World.Overdraft.Breath;
            double breath = BreathLean * (1.4 - 0.6 * fighter.Stamina) * (1 + gasp.Deepen * debt) * JsMath.Sin(time * System.Math.PI * 2 * BreathHz * (1.6 - 0.6 * fighter.Stamina) * (1 + gasp.Quicken * debt));
            double feintPhase = ((time + life.FeintOffset) % FeintEvery) / 0.18;
            double feint = fighter.Punch == null && feintPhase < 1 ? JsMath.Sin(System.Math.PI * feintPhase) * FeintReach * training : 0;
            // (His room's one, its points slots of it: good while this intent is made.)
            PoseRoom room = fighter.Room;
            Idle idle = room.Idle;
            idle.Dip = bounce + Js.Max(0, rock) * 0.3;
            idle.Shift = rock + WeightShift * Wave(life, 12, time);
            idle.HeadOffset = room.Vec.Of(sway * 0.6 * Wave(life, 0, time), sway * 0.25 * Wave(life, 1, time), sway * Wave(life, 2, time));
            idle.Twist = TrunkTwist * loose * Wave(life, 3, time) + ShoulderRoll * Wave(life, 13, time);
            idle.Lean = 0.025 * loose * Wave(life, 4, time) + breath - rock * 1.5;
            idle.GuardL = room.Vec.Of(HandDrift * Wave(life, 5, time) + feint, HandDrift * 0.8 * Wave(life, 6, time), HandDrift * 0.5 * Wave(life, 7, time));
            idle.GuardR = room.Vec.Of(HandDrift * Wave(life, 8, time), HandDrift * 0.8 * Wave(life, 9, time), HandDrift * 0.5 * Wave(life, 10, time));
            return idle;
        }
    }
}
