// src/riding.js's man on foot against a rider (slice B5): standToRider (riding.js:1145), line for line. Tables: d.Riding (RIDING), world.Tables
// (MOVES, moves.js moveRange).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class RidingFns
    {
        /// <summary>A WeaponSpec as moves.js's IMoveWeapon (the fields moveRange reads), read through (AiFns.World.cs's, private there).</summary>
        private sealed class MoveWeaponOf : IMoveWeapon
        {
            private readonly WeaponSpec _spec;
            public MoveWeaponOf(WeaponSpec spec) { _spec = spec; }
            public bool Ranged => _spec.Ranged == true;
            public double? StrikeFrom => _spec.StrikeFrom;
            public double? Reach => _spec.Reach;
            public double? Length => _spec.Length;
            public bool HasHalfSword => _spec.HalfSword != null;
            public double? HalfSwordAlong => _spec.HalfSword?.Along;
        }

        // ---- riding.js:1145 standToRider ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// riding.js:1145 standToRider(world, fighter, opponent, style, dt): a man on foot against a rider: a long weapon is braced at the horse's
        /// chest as it comes; anyone else gets off its line at a run, and strikes at what passes in reach (the horse, or the rider's body). When
        /// the horse is not coming at him he goes after the rider. Always handles the turn (true).
        /// </summary>
        public static bool StandToRider(AiData d, World world, Fighter fighter, Fighter opponent, StyleSpec style, double dt)
        {
            Tables t = world.Tables;
            var riding = d.Riding.Riding;
            Horse horse = opponent.Mount;
            double[] me = Fighters.Point(fighter.X, P.Pelvis);
            double[] chest = Arms.AimPoint(t, world.Memo, opponent, "horse");
            double[] toMe = { me[0] - chest[0], 0, me[2] - chest[2] };
            double distance = JsMath.Hypot(toMe[0], toMe[2]);
            double[] towardMe = distance > 1e-6 ? new[] { toMe[0] / distance, 0, toMe[2] / distance } : new double[] { 1, 0, 0 };
            double[] velocity = horse.Velocity ?? new double[] { 0, 0, 0 };
            double closing = V3.Dot(V3.Sub(velocity, GroundVelocity(fighter)), towardMe);
            bool charging = closing > riding.Charging && distance < riding.Within;
            bool @long = fighter.Weapon != null && fighter.Weapon.Held && fighter.Weapon.Spec.Ranged != true && N(fighter.Weapon.Spec.Length) >= riding.Brace.Length;
            fighter.Running = false;
            fighter.JsSet("running");
            fighter.GoTo = null;
            fighter.JsSet("goTo");
            if (charging && @long)
            {
                // Braced: he stands to it and lets it come onto the point.
                fighter.Move = 0;
                fighter.JsSet("move");
                fighter.Strafe = 0;
                fighter.JsSet("strafe");
            }
            else if (charging)
            {
                // Off its line: the way he is already to one side of it, at a run.
                double[] line = V3.Normalize(new[] { velocity[0], 0, velocity[2] });
                double[] side = V3.Sub(toMe, V3.Scale(line, V3.Dot(toMe, line)));
                if (V3.Length(side) < 0.2) side = new[] { -line[2], 0, line[0] };
                side = V3.Normalize(side);
                double[] facing = AheadOf(fighter.Yaw);
                double[] left = LeftwardOf(fighter.Yaw);
                fighter.Move = Js.Max(-1, Js.Min(1, V3.Dot(side, facing)));
                fighter.JsSet("move");
                fighter.Strafe = Js.Max(-1, Js.Min(1, V3.Dot(side, left) * 2));
                fighter.JsSet("strafe");
                fighter.Running = true;
                fighter.JsSet("running");
            }
            else
            {
                // It is not coming: go to the rider, his near side.
                double[] rider = Fighters.Point(opponent.X, P.Pelvis);
                double gap = JsMath.Hypot(rider[0] - me[0], rider[2] - me[2]);
                double reach = double.NegativeInfinity;
                foreach (KeyValuePair<string, double> entry in style.Attacks) // js-for-of (Object.keys)
                {
                    MoveSpec spec = MoveOf(t, entry.Key);
                    reach = Js.Max(reach, spec?.Kind == "strike" ? Moves.MoveRange(spec, fighter.Body, fighter.Weapon != null && fighter.Weapon.Held ? new MoveWeaponOf(fighter.Weapon.Spec) : null) : 0);
                }
                reach = Js.Max(reach, N(fighter.Body.Reach));
                fighter.Move = gap > reach * 0.8 ? 1 : gap < reach * 0.4 ? -0.5 : 0;
                fighter.JsSet("move");
                fighter.Strafe = 0;
                fighter.JsSet("strafe");
            }
            // The blow: at whichever comes first in reach, the horse's chest or the rider.
            double[] MarkOf(Fighter who)
            {
                double[] riderBody = Arms.AimPoint(t, world.Memo, who, "body");
                double[] horseChest = Arms.AimPoint(t, world.Memo, who, "horse");
                double[] shoulder = Fighters.Point(fighter.X, P.RShoulder);
                return @long || V3.Length(V3.Sub(horseChest, shoulder)) < V3.Length(V3.Sub(riderBody, shoulder)) ? horseChest : riderBody;
            }
            OrderedMap<string, double> attacks = style.Attacks;
            if (@long && charging)
            {
                attacks = new OrderedMap<string, double>();
                foreach (KeyValuePair<string, double> entry in style.Attacks) // js-for-of (Object.entries, filtered: Object.fromEntries)
                    if (MoveOf(t, entry.Key)?.Mode == "thrust") attacks[entry.Key] = entry.Value;
            }
            StrikeInPassing(d, world, fighter, opponent, attacks.Count > 0 ? attacks : style.Attacks, MarkOf,
                spec => System.Array.IndexOf(spec.Zones, "body") >= 0 ? "body" : spec.Zones[0], null);
            return true;
        }
    }
}
