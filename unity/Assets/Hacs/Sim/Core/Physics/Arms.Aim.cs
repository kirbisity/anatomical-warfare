// Slice C7.1 part 3: where a blow goes and with what (src/physics.js BLOCKING :111, alongPart :1124, fistsOf :2288, opponentFor :2828, aimPoint
// :2856). nearestOpponent (:2835) is A2's (RiderReach.cs); inFight (:3982) and hostile (:3991) are C7.3b's (IntentFns, Intent.Poses.cs): each
// called where it is (A8b-0).
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>fistsOf's result (physics.js:2288): WORLD.fists.gloved or WORLD.fists.bare, read off the config (two classes of one shape).</summary>
    public readonly struct FistSpec
    {
        public readonly bool Gloved;
        public readonly double Radius;
        public readonly double ContactSeconds;
        public readonly double HandFracture;
        public readonly double CutForce;

        public FistSpec(bool gloved, double radius, double contactSeconds, double handFracture, double cutForce)
        {
            Gloved = gloved;
            Radius = radius;
            ContactSeconds = contactSeconds;
            HandFracture = handFracture;
            CutForce = cutForce;
        }
    }

    public static partial class Arms
    {
        /// <summary>physics.js:111 BLOCKING: the parts a man blocks with (his forearms and upper arms), in the set's order; a new array, no static state.</summary>
        public static string[] BlockingParts() => new[] { "lForearm", "rForearm", "lUpperArm", "rUpperArm" };

        /// <summary>`BLOCKING.has(key)` (physics.js:111).</summary>
        public static bool Blocking(string key) => key == "lForearm" || key == "rForearm" || key == "lUpperArm" || key == "rUpperArm";

        /// <summary>
        /// alongPart(fighter, key, at) (physics.js:1124): how far along a struck part (0 at its a, 1 at its b) a point on him is; null for a part
        /// he has not (or one of no length).
        /// </summary>
        public static double? AlongPart(Tables t, Fighter fighter, string key, double[] at)
        {
            List<CapsuleCacheList> capsules = Capsules.Of(t, fighter);
            CapsuleCacheList capsule = null;
            for (int i = 0; i < capsules.Count && capsule == null; i++) if (capsules[i].Key == key) capsule = capsules[i];
            if (capsule == null || capsule.A == capsule.B) return null;
            double[] a = Fighters.Point(fighter.X, (int)capsule.A);
            double[] run = V3.Sub(Fighters.Point(fighter.X, (int)capsule.B), a);
            double length = V3.Dot(run, run);
            return length != 0 && !double.IsNaN(length) ? Js.Max(0, Js.Min(1, V3.Dot(V3.Sub(at, a), run) / length)) : (double?)null;
        }

        /// <summary>fistsOf(body) (physics.js:2288): gloved unless his inputs say otherwise (outfits.js glovedFists).</summary>
        public static FistSpec FistsOf(Tables t, MemoTables memo, BodyModel body)
        {
            CfgWorldFists fists = t.Config.World.Fists;
            return Outfits.GlovedFists(t, memo, body.Inputs)
                ? new FistSpec(true, fists.Gloved.Radius, fists.Gloved.ContactSeconds, fists.Gloved.HandFracture, fists.Gloved.CutForce)
                : new FistSpec(false, fists.Bare.Radius, fists.Bare.ContactSeconds, fists.Bare.HandFracture, fists.Bare.CutForce);
        }

        /// <summary>
        /// opponentFor(world, fighter) (physics.js:2828): who he is fighting: the man he has chosen (`focus`), if an enemy (or `focusAny`) still in
        /// the fight, else the nearest opponent still in it (nearestOpponent, A2's).
        /// </summary>
        public static Fighter OpponentFor(World world, Fighter fighter)
        {
            Fighter focus = null;
            if (fighter.Focus.HasValue)
            {
                double at = fighter.Focus.Value;
                if (at >= 0 && at < world.Fighters.Count && at == System.Math.Floor(at)) focus = world.Fighters[(int)at];
            }
            // (The player locked on a man who is no enemy, a civilian or an ally: `focusAny`, control.js.)
            if (focus != null && (IntentFns.Hostile(focus, fighter) || fighter.FocusAny == true) && IntentFns.InFight(focus)) return focus;
            return RiderReach.NearestOpponent(world, fighter);
        }

        /// <summary>
        /// aimPoint(target, zone, spec = null) (physics.js:2856): where on the target a strike aims: his head, his horse's chest, his blade's
        /// middle, his lead thigh, the places a weapon art is laid on, or his body (at the move's `bodyAt`, or a level cut's waist).
        /// </summary>
        public static double[] AimPoint(Tables t, MemoTables memo, Fighter target, string zone, MoveSpec spec = null, V3Pool v = null)
        {
            double[] x = target.X;
            if (zone == "head") return V3In.Point(v, x, P.Head);
            // His horse: its chest (the part that comes first), if he is mounted.
            if (zone == "horse" && target.Mount != null) return V3In.Lerp(v, target.Mount.Capsules[0].A, target.Mount.Capsules[0].B, 0.6);
            // His blade (a beat at it, to knock it off the line): its middle; empty-handed, his body.
            if (zone == "blade" && Held(target.Weapon) && target.Weapon.Spec.Mounted != true)
                return V3In.Add(v, V3In.Point(v, x, HandOf(t, target.Weapon.Main)), V3In.Scale(v, target.Weapon.Dir, (target.Weapon.Spec.Length ?? double.NaN) * 0.5));
            if (zone == "legs") return V3In.Lerp(v, V3In.Point(v, x, P.LHip), V3In.Point(v, x, P.LKnee), 0.55);
            if (zone == "throat") return V3In.Lerp(v, V3In.Point(v, x, P.Neck), V3In.Point(v, x, P.Head), 0.35);
            // (His sights: the front of his head at his eyes.)
            if (zone == "sights") return V3In.Add(v, V3In.Point(v, x, P.Head), V3In.Scale(v, Yaw.Rotate(V3In.Of(v, 1, 0, 0), target.Yaw), target.Body.Lengths.HeadRadius * 0.8));
            if (zone == "hand") return V3In.Point(v, x, HandOf(t, Held(target.Weapon) ? target.Weapon.Main : "r"));
            // (His groin: between his hips at their height and out at the front of his belly.)
            if (zone == "groin")
                return V3In.Add(v, V3In.Lerp(v, V3In.Point(v, x, P.LHip), V3In.Point(v, x, P.RHip), 0.5), V3In.Scale(v, Yaw.Rotate(V3In.Of(v, 1, 0, 0), target.Yaw), target.Body.Segments["trunk"].SkinRadius * 0.7));
            if (zone == "thigh")
            {
                double[] high = V3In.Lerp(v, V3In.Point(v, x, P.LHip), V3In.Point(v, x, P.LKnee), 0.15);
                double[] inward = V3In.Sub(v, V3In.Point(v, x, P.RHip), V3In.Point(v, x, P.LHip));
                double width = V3.Length(inward);
                return width > 1e-6 ? V3In.Add(v, high, V3In.Scale(v, inward, target.Body.Segments["lThigh"].SkinRadius * 0.9 / width)) : high;
            }
            if (zone == "armpit")
            {
                double[] side = V3In.Sub(v, V3In.Point(v, x, P.LShoulder), V3In.Point(v, x, P.RShoulder));
                double width = V3.Length(side);
                double[] chest = V3In.Lerp(v, V3In.Point(v, x, P.Pelvis), V3In.Point(v, x, P.Neck), 0.8);
                return width > 1e-6 ? V3In.Add(v, chest, V3In.Scale(v, side, target.Body.Segments["trunk"].SkinRadius * 0.85 / width)) : chest;
            }
            if (zone == "shield") return target.Shield != null ? WeaponPose.ShieldDisc(t, target).Centre : AimPoint(t, memo, target, "legs", null, v);
            if (zone == "shins") return V3In.Lerp(v, V3In.Point(v, x, P.LKnee), V3In.Point(v, x, P.LFoot), 0.45);
            // (The body: the chest, `bodyAt` of the way from his hips to his neck, unless the move cuts lower: a level cut's waist.)
            BladesTrunkCut waist = t.Weapons.Blades.TrunkCut;
            double at = spec?.BodyAt ?? (Weapons.LevelCut(memo.Weapons, spec) ? (waist.WaistLow + waist.WaistHigh) / 2 : 0.6);
            return V3In.Lerp(v, V3In.Point(v, x, P.Pelvis), V3In.Point(v, x, P.Neck), at);
        }
    }
}
