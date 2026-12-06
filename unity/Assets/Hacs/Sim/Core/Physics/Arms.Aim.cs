// Slice C7.1 part 3: where a blow goes and with what (src/physics.js BLOCKING :111, alongPart :1124, fistsOf :2288, opponentFor :2828, aimPoint
// :2856). nearestOpponent (:2835) is A2's (unity-port/a2-weapon-intent): a placeholder below until it lands. inFight (:3982) and hostile (:3991)
// are C7.3b's one-line readers: verbatim copies here, to be replaced by the owner's on the join (as SolverPending copied bladeFor).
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
            if (focus != null && (Hostile(focus, fighter) || fighter.FocusAny == true) && InFight(focus)) return focus;
            return NearestOpponent(world, fighter);
        }

        /// <summary>physics.js:3982 inFight(fighter) (C7.3b's; a verbatim copy): not out, fled, dormant, floored, nor crawling away.</summary>
        private static bool InFight(Fighter fighter) =>
            fighter.State != "out" && fighter.Fled != true && fighter.Dormant != true && fighter.Floored != true && !(fighter.Crawling == true && fighter.Walking != true && fighter.CrawlChosen != true);

        /// <summary>physics.js:3991 hostile(first, second) (C7.3b's; a verbatim copy): of different corners, neither the neutral one ('grey').</summary>
        private static bool Hostile(Fighter first, Fighter second) => first.Corner != second.Corner && first.Corner != "grey" && second.Corner != "grey";

        /// <summary>physics.js:2835 nearestOpponent(world, fighter) (A2).</summary>
        private static Fighter NearestOpponent(World world, Fighter fighter) => throw new NotPortedException("physics.js:2835 nearestOpponent (A2)");

        /// <summary>
        /// aimPoint(target, zone, spec = null) (physics.js:2856): where on the target a strike aims: his head, his horse's chest, his blade's
        /// middle, his lead thigh, the places a weapon art is laid on, or his body (at the move's `bodyAt`, or a level cut's waist).
        /// </summary>
        public static double[] AimPoint(Tables t, MemoTables memo, Fighter target, string zone, MoveSpec spec = null)
        {
            double[] x = target.X;
            if (zone == "head") return Fighters.Point(x, P.Head);
            // His horse: its chest (the part that comes first), if he is mounted.
            if (zone == "horse" && target.Mount != null) return V3.Lerp(target.Mount.Capsules[0].A, target.Mount.Capsules[0].B, 0.6);
            // His blade (a beat at it, to knock it off the line): its middle; empty-handed, his body.
            if (zone == "blade" && Held(target.Weapon) && target.Weapon.Spec.Mounted != true)
                return V3.Add(Fighters.Point(x, HandOf(t, target.Weapon.Main)), V3.Scale(target.Weapon.Dir, (target.Weapon.Spec.Length ?? double.NaN) * 0.5));
            if (zone == "legs") return V3.Lerp(Fighters.Point(x, P.LHip), Fighters.Point(x, P.LKnee), 0.55);
            if (zone == "throat") return V3.Lerp(Fighters.Point(x, P.Neck), Fighters.Point(x, P.Head), 0.35);
            // (His sights: the front of his head at his eyes.)
            if (zone == "sights") return V3.Add(Fighters.Point(x, P.Head), V3.Scale(Yaw.Rotate(new double[] { 1, 0, 0 }, target.Yaw), target.Body.Lengths.HeadRadius * 0.8));
            if (zone == "hand") return Fighters.Point(x, HandOf(t, Held(target.Weapon) ? target.Weapon.Main : "r"));
            // (His groin: between his hips at their height and out at the front of his belly.)
            if (zone == "groin")
                return V3.Add(V3.Lerp(Fighters.Point(x, P.LHip), Fighters.Point(x, P.RHip), 0.5), V3.Scale(Yaw.Rotate(new double[] { 1, 0, 0 }, target.Yaw), target.Body.Segments["trunk"].SkinRadius * 0.7));
            if (zone == "thigh")
            {
                double[] high = V3.Lerp(Fighters.Point(x, P.LHip), Fighters.Point(x, P.LKnee), 0.15);
                double[] inward = V3.Sub(Fighters.Point(x, P.RHip), Fighters.Point(x, P.LHip));
                double width = V3.Length(inward);
                return width > 1e-6 ? V3.Add(high, V3.Scale(inward, target.Body.Segments["lThigh"].SkinRadius * 0.9 / width)) : high;
            }
            if (zone == "armpit")
            {
                double[] side = V3.Sub(Fighters.Point(x, P.LShoulder), Fighters.Point(x, P.RShoulder));
                double width = V3.Length(side);
                double[] chest = V3.Lerp(Fighters.Point(x, P.Pelvis), Fighters.Point(x, P.Neck), 0.8);
                return width > 1e-6 ? V3.Add(chest, V3.Scale(side, target.Body.Segments["trunk"].SkinRadius * 0.85 / width)) : chest;
            }
            if (zone == "shield") return target.Shield != null ? WeaponPose.ShieldDisc(t, target).Centre : AimPoint(t, memo, target, "legs");
            if (zone == "shins") return V3.Lerp(Fighters.Point(x, P.LKnee), Fighters.Point(x, P.LFoot), 0.45);
            // (The body: the chest, `bodyAt` of the way from his hips to his neck, unless the move cuts lower: a level cut's waist.)
            BladesTrunkCut waist = t.Weapons.Blades.TrunkCut;
            double at = spec?.BodyAt ?? (Weapons.LevelCut(memo.Weapons, spec) ? (waist.WaistLow + waist.WaistHigh) / 2 : 0.6);
            return V3.Lerp(Fighters.Point(x, P.Pelvis), Fighters.Point(x, P.Neck), at);
        }
    }
}
