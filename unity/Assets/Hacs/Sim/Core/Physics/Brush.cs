// src/physics/brush.js (slice C7.5d): the wolf-brush's catch (BRUSH), the langxian of Qi Jiguang's mandarin-duck squads. A blade that
// touches the brush's branches is caught a share of the time (brushTouch, from physics.js clashWeapons, C7.4a's); the caught man works it
// free (holdBrushes, the Brushes phase), is kept off (brushKeepsOff, moveRoot's), has his hand dragged to the tangle (pinnedByBrush,
// updateIntent's); a brush between a man's eyes and his striker screens the blow (brushScreens, ai.js's). The hold is `fighter.caught`
// (BrushHold) and `bearer.holding` (the caught man's id); the world's touches tried once each are `world.brushTouches` (a Set of keys).
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>brush.js:34 BRUSH (every figure as the source has it; see the source for its grounds).</summary>
    public static class BrushSpec
    {
        public const double Catches = 0.6;
        public const double Straight = 0.15;
        public const double Slow = 0.5;
        public const double FreeRate = 0.35;
        public const double CutFree = 1.4;
        public const double PullFree = 3;
        public const double Keep = 1;
        public const double Hand = 0.35;
        public const double Step = 0.15;
        public const double Slip = 0.6;
        public const double Screen = 0.67;
    }

    /// <summary>
    /// `fighter.caught` (brush.js:95): `{ by, blade: 'off' | 'main', along, t, stroke }`, the bearer's id, which of his blades is caught, how
    /// far out on the brush, how long, and the bearer's own blow that caught it (or null). Held in Fighter.Caught, which the census types
    /// JsValue (E4).
    /// </summary>
    [JsKeys("by,blade,along,t,stroke")]
    public sealed class BrushHold
    {
        public double By;
        public string Blade;
        public double Along;
        public double T;
        public Punch Stroke;
    }

    public static class Brush
    {
        // ---- Placeholders: other slices' code ----

        private static double[] Point(double[] array, int index) => throw new NotPortedException("physics.js:2801 point (C7.1)");

        private static double[] ToLocal(Fighter fighter, double[] at) => throw new NotPortedException("physics.js:2820 toLocal (C7.1)");

        private static void ClosestBetween(double[] p1, double[] q1, double[] p2, double[] q2, out double[] onFirst, out double[] onSecond) => throw new NotPortedException("physics.js:8279 closestBetween (C7.4a)");

        // ---- State the census has not typed ----

        /// <summary>
        /// `world.brushTouches` (touchesOf, :69): no field on the census's World (E4), so no world that loads has one: null (the Brushes phase's
        /// guard, physics.js:5233, is false).
        /// </summary>
        public static OrderedSet<string> BrushTouchesOf(World world) => null;

        /// <summary>touchesOf (:69): `world.brushTouches ??= new Set()`: the write needs the field (E4).</summary>
        private static OrderedSet<string> TouchesOf(World world) => BrushTouchesOf(world) ?? throw FieldJs.Census("world.brushTouches");

        /// <summary>`fighter.caught` (null where falsy).</summary>
        public static BrushHold CaughtOf(Fighter fighter) =>
            !FieldJs.Truthy(fighter.Caught) ? null : fighter.Caught.Object as BrushHold ?? throw FieldJs.Census("world.fighters[].caught");

        private static void SetCaught(Fighter fighter, BrushHold hold) => fighter.Caught = hold == null ? JsValue.Null : JsValue.OfObject(hold);

        /// <summary>P[`${side}Hand`].</summary>
        private static int HandOf(string side) => side == "l" ? P.LHand : side == "r" ? P.RHand : throw new System.ArgumentException("no hand on side " + side);

        /// <summary>P[`${side}Shoulder`].</summary>
        private static int ShoulderOf(string side) => side == "l" ? P.LShoulder : side == "r" ? P.RShoulder : throw new System.ArgumentException("no shoulder on side " + side);

        /// <summary>
        /// brushTouch (:79): two weapons in contact (physics.js clashWeapons) or apart (`touching` false): if one is a brush and the other a
        /// blade of the other side, its touch is tried for a catch the first time it comes. `along` is how far out on each weapon they meet.
        /// </summary>
        public static void BrushTouch(World world, Fighter first, Fighter second, Weapon a, Weapon b, double alongA, double alongB, bool touching, double[] velocityA = null, double[] velocityB = null)
        {
            TouchOne(world, first, a, alongA, second, b, velocityA, velocityB, touching);
            TouchOne(world, second, b, alongB, first, a, velocityB, velocityA, touching);
        }

        /// <summary>One of brushTouch's `pairs` (:81): `bearer`'s `brush` against `man`'s `blade`.</summary>
        private static void TouchOne(World world, Fighter bearer, Weapon brush, double along, Fighter man, Weapon blade, double[] brushVelocity, double[] bladeVelocity, bool touching)
        {
            WeaponBrush spec = brush.Spec.Brush;
            if (spec == null || blade.Spec.Brush != null) return;
            string key = Js.NumberToString(bearer.Id) + ":" + Js.NumberToString(man.Id) + ":" + (blade == man.OffWeapon ? "o" : "m");
            OrderedSet<string> touches = TouchesOf(world);
            if (!touching || along < spec.From || along > spec.To)
            {
                touches.Remove(key);
                return;
            }
            if (touches.Contains(key)) return;
            touches.Add(key);
            if (FieldJs.Truthy(man.Caught) || bearer.Holding.Kind != JsKind.Undefined || man.State != FighterStates.Up || bearer.State != FighterStates.Up) return;
            if (world.Rng.Next() >= BrushSpec.Catches * SweepShare(blade, bladeVelocity, brushVelocity)) return;
            // (`stroke`: the bearer's own blow that caught it, if it was one: it runs out in the tangle; a new one would free it.)
            SetCaught(man, new BrushHold { By = bearer.Id, Blade = blade == man.OffWeapon ? "off" : "main", Along = along, T = 0, Stroke = bearer.Punch });
            bearer.Holding = JsValue.Of(man.Id);
            // Whatever blow he had going is stopped in the branches.
            man.Punch = null;
            man.Defence = null;
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "caught", Fighter = man.Id, Attacker = bearer.Id, Effects = new List<string> { "his " + blade.Spec.Label.ToLowerInvariant() + " caught in the wolf-brush" } });
        }

        /// <summary>
        /// sweepShare (:108): how much of a catch a blade meeting the brush with this motion gets (BRUSH.straight to 1): by the share of its
        /// velocity against the brush's that lies across its own length.
        /// </summary>
        public static double SweepShare(Weapon blade, double[] bladeVelocity, double[] brushVelocity)
        {
            double across = 0.5;
            if (bladeVelocity != null)
            {
                double[] v = brushVelocity != null ? V3.Sub(bladeVelocity, brushVelocity) : bladeVelocity;
                double speed = V3.Length(v);
                if (speed > BrushSpec.Slow)
                {
                    double along = V3.Dot(v, blade.Dir) / speed;
                    across = JsMath.Sqrt(Js.Max(0, 1 - along * along));
                }
            }
            return BrushSpec.Straight + (1 - BrushSpec.Straight) * across;
        }

        /// <summary>tangled (:125): whether these two weapons are a brush and the blade caught in it (physics.js clashWeapons leaves them be).</summary>
        public static bool Tangled(Fighter first, Fighter second, Weapon a, Weapon b) => CaughtIn(second, b, first) || CaughtIn(first, a, second);

        /// <summary>tangled's caughtIn (:126).</summary>
        private static bool CaughtIn(Fighter man, Weapon blade, Fighter bearer)
        {
            BrushHold caught = CaughtOf(man);
            return caught != null && caught.By == bearer.Id && CaughtBlade(man) == blade;
        }

        /// <summary>caughtBlade (:131): the blade of his that is caught, or null.</summary>
        public static Weapon CaughtBlade(Fighter fighter)
        {
            BrushHold caught = CaughtOf(fighter);
            if (caught == null) return null;
            return caught.Blade == "off" ? fighter.OffWeapon : fighter.Weapon;
        }

        /// <summary>holdBrushes (:137): each step, every caught man works at his blade; the hold is lost as BRUSH says.</summary>
        public static void HoldBrushes(World world, double dt)
        {
            List<Fighter> fighters = world.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                Fighter man = fighters[i];
                BrushHold caught = CaughtOf(man);
                if (caught == null) continue;
                Fighter bearer = fighters[(int)caught.By];
                caught.T += dt;
                Weapon blade = CaughtBlade(man);
                WeaponBrush brush = bearer.Weapon != null && bearer.Weapon.Held ? bearer.Weapon.Spec.Brush : null;
                double apart = JsMath.Hypot(man.X[P.Pelvis * 3] - bearer.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2] - bearer.X[P.Pelvis * 3 + 2]);
                // (Object.values(harm).some(...): a weapon held without `harm` throws in the source, as here.)
                bool edged = blade != null && blade.Held && (Edged(blade.Spec.Harm.Swing.Cut) || Edged(blade.Spec.Harm.Thrust.Cut));
                WeaponHarm harm = blade?.Spec.Harm;
                bool pointed = (harm?.Thrust?.Pierce ?? 0) > (harm?.Swing?.Cut ?? 0);
                double rate = BrushSpec.FreeRate * (edged ? BrushSpec.CutFree : 1) * (pointed ? BrushSpec.PullFree : 1);
                string how = null;
                if (man.State != FighterStates.Up || !(blade != null && blade.Held)) how = man.State == FighterStates.Out ? "" : "free of the brush";
                else if (bearer.State != FighterStates.Up || brush == null || (bearer.Punch != null && bearer.Punch != caught.Stroke)) how = "free of the brush";
                else if (apart > FieldJs.Num(bearer.Weapon.Spec.Length) + BrushSpec.Slip) how = "tears his blade out of the brush";
                else if (world.Rng.Next() < rate * dt) how = edged ? "cuts his blade free of the brush" : "wrenches his weapon free of the brush";
                if (how == null) continue;
                SetCaught(man, null);
                bearer.Holding = JsValue.Undefined;
                if (how.Length > 0) world.Events.Add(new SimEvent { Time = world.Time, Kind = "freed", Fighter = man.Id, Attacker = bearer.Id, Effects = new List<string> { how } });
            }
        }

        /// <summary>holdBrushes' `(mix.cut ?? 0) &gt; 0.5`.</summary>
        private static bool Edged(double? cut) => (cut ?? 0) > 0.5;

        /// <summary>heldOffAt (:162): how far (m, middle to middle) the bearer's brush keeps a caught man off him: out to where his blade is caught.</summary>
        public static double HeldOffAt(Fighter man) => BrushSpec.Hand + CaughtOf(man).Along * BrushSpec.Keep;

        /// <summary>
        /// brushKeepsOff (:170): a caught man's step (`wanted`, m/s on the floor): what of it goes toward the bearer, inside the brush's hold,
        /// is mostly taken off. Returns the step to take (`wanted` itself where nothing is taken).
        /// </summary>
        public static double[] BrushKeepsOff(World world, Fighter man, double[] wanted)
        {
            Fighter bearer = world.Fighters[(int)CaughtOf(man).By];
            double to0 = bearer.Root[0] - man.Root[0];
            double to1 = bearer.Root[1] - man.Root[1];
            double apart = JsMath.Hypot(to0, to1);
            if (apart < 1e-6 || apart > HeldOffAt(man)) return wanted;
            double u0 = to0 / apart;
            double u1 = to1 / apart;
            double into = wanted[0] * u0 + wanted[1] * u1;
            if (into <= 0) return wanted;
            double taken = into * (1 - BrushSpec.Step);
            return new[] { wanted[0] - u0 * taken, wanted[1] - u1 * taken };
        }

        /// <summary>
        /// pinnedByBrush (:186): a caught man's weapon hand dragged to where his blade is held in the brush, as far as his arm reaches toward
        /// it (his pose's `intent`, in his own frame).
        /// </summary>
        public static void PinnedByBrush(World world, Fighter man, Intent intent)
        {
            BrushHold caught = CaughtOf(man);
            Fighter bearer = world.Fighters[(int)caught.By];
            Weapon brush = bearer.Weapon;
            Weapon blade = CaughtBlade(man);
            if (!(brush != null && brush.Held) || !(blade != null && blade.Held)) return;
            double[] hand = Point(bearer.X, HandOf(brush.Main));
            double[] caughtAt = V3.Add(hand, V3.Scale(brush.Dir, caught.Along));
            // The hilt sits short of the tangle by as much of the blade as went in (half its length).
            string side = blade.Main;
            double[] shoulder = Point(man.X, ShoulderOf(side));
            double reach = (man.Body.Lengths.UpperArm + man.Body.Lengths.ForearmToFist) * 0.95;
            double[] toward = V3.Sub(caughtAt, shoulder);
            double length = V3.Length(toward);
            double outward = Js.Min(reach, Js.Max(0, length - FieldJs.Num(blade.Spec.Length) * 0.5));
            double[] at = length > 1e-6 ? V3.Add(shoulder, V3.Scale(toward, outward / length)) : shoulder;
            if (side == "l") intent.LHand = ToLocal(man, at);
            else intent.RHand = ToLocal(man, at);
        }

        /// <summary>
        /// brushScreens (:208): whether an enemy's wolf-brush stands between `fighter`'s eyes and `striker`'s (BRUSH.screen): its branches
        /// cross the line of sight from his head to the striker's, within the brush's radius.
        /// </summary>
        public static bool BrushScreens(World world, Fighter fighter, Fighter striker)
        {
            double[] eye = Point(fighter.X, P.Head);
            double[] them = Point(striker.X, P.Head);
            List<Fighter> fighters = world.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                Fighter other = fighters[i];
                Weapon brush = other.Weapon;
                if (other.Corner == fighter.Corner || !(brush != null && brush.Held) || brush.Spec.Brush == null || other.State != FighterStates.Up) continue;
                double[] hand = Point(other.X, HandOf(brush.Main));
                double[] from = V3.Add(hand, V3.Scale(brush.Dir, brush.Spec.Brush.From));
                ClosestBetween(eye, them, from, brush.Tip, out double[] onFirst, out double[] onSecond);
                if (V3.Length(V3.Sub(onFirst, onSecond)) < FieldJs.Num(brush.Spec.Radius)) return true;
            }
            return false;
        }
    }
}
