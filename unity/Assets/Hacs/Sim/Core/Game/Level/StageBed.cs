// A man asleep on his bed in a stage, and his getting up. No new state and no animation: he is a man who is down (his muscles let go, the simulation's own limp body, which costs
// nothing once it lies still), laid out on his back or on his side where he is made, with his time on the ground not running out until he is woken; then he rises as any man does
// (Physics/Rising.cs). A level calls it; no battle does.
using System;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game
{
    public static class StageBed
    {
        /// <summary>His time on the ground while he sleeps (s): it does not run out.</summary>
        public const double Never = 1e9;

        /// <summary>
        /// Lay him down: his hips over `at` ([x, floor, z], the bed's top), his head the way `head` points on the floor ([x, z]); `side` 0 on his back, 1 on his left side, -1 on his right,
        /// curled a little. What he held lies beside him, on the side away from his face (`beside`, m from his hips).
        /// </summary>
        public static void Lay(World world, Fighter fighter, double[] at, double[] head, int side, double beside = 0.55)
        {
            Fighters.PlaceOnFloor(fighter, at[0], at[2], at[1], fighter.Yaw);
            double[] up = { 0, 1, 0 }, along = V3.Normalize(new[] { head[0], 0, head[1] }), across = V3.Cross(along, up);
            // (his front, up on his back or over to a side; his left follows)
            double turn = side * 1.35;
            double[] front = V3.Add(V3.Scale(up, JsMath.Cos(turn)), V3.Scale(across, JsMath.Sin(turn))), left = V3.Cross(front, along);
            // (as his trunk faces, not his stance: a man on guard stands bladed)
            double[] stood = V3.Add(V3.Sub(Fighters.Point(fighter.X, P.LHip), Fighters.Point(fighter.X, P.RHip)), V3.Sub(Fighters.Point(fighter.X, P.LShoulder), Fighters.Point(fighter.X, P.RShoulder)));
            double faces = JsMath.Atan2(stood[0], stood[2]), c = JsMath.Cos(faces), s = JsMath.Sin(faces);
            double[] hips = Fighters.Point(fighter.X, P.Pelvis);
            var to = new double[P.Count][];
            int[] trunk = { P.Pelvis, P.LHip, P.RHip, P.Neck, P.Head, P.LShoulder, P.RShoulder };
            for (int n = 0; n < trunk.Length; n++)
            {
                int part = trunk[n];
                double[] d = V3.Sub(Fighters.Point(fighter.X, part), hips);
                to[part] = Sum(along, d[1], front, c * d[0] - s * d[2], left, s * d[0] + c * d[2]);
            }
            // (on a side his head sinks toward the bed, and the upper leg rests on the lower)
            if (side != 0) to[P.Head] = V3.Add(to[P.Neck], V3.Scale(V3.Normalize(V3.Add(V3.Sub(to[P.Head], to[P.Neck]), V3.Scale(up, -0.1))), V3.Length(V3.Sub(to[P.Head], to[P.Neck]))));
            Lengths l = fighter.Body.Lengths;
            for (int k = 0; k < 2; k++)
            {
                double o = k == 0 ? 1 : -1;
                double[] arm = side == 0 ? Way(along, -1, front, 0.05, left, 0.25 * o) : Way(along, -0.45, front, 0.8, left, 0.05 * o);
                double[] fore = side == 0 ? Way(along, -0.75, front, 0.25, left, -0.45 * o) : Way(along, 0.75, front, 0.5, left, 0.05 * o);
                double[] thigh = side == 0 ? Way(along, -1, front, 0.04, left, 0.1 * o) : Way(along, -0.75, front, 0.55 + 0.1 * o, left, 0.02 * o);
                double[] shank = side == 0 ? Way(along, -1, front, 0, left, 0.04 * o) : Way(along, -0.75, front, -0.5, left, 0.02 * o);
                if (side == (int)o) { thigh = V3.Normalize(V3.Add(thigh, V3.Scale(up, -0.2))); shank = V3.Normalize(V3.Add(shank, V3.Scale(up, -0.15))); }
                int shoulder = k == 0 ? P.LShoulder : P.RShoulder, elbow = k == 0 ? P.LElbow : P.RElbow, hip = k == 0 ? P.LHip : P.RHip, knee = k == 0 ? P.LKnee : P.RKnee;
                to[elbow] = V3.Add(to[shoulder], V3.Scale(arm, l.UpperArm));
                to[k == 0 ? P.LHand : P.RHand] = V3.Add(to[elbow], V3.Scale(fore, l.ForearmToFist));
                to[knee] = V3.Add(to[hip], V3.Scale(thigh, l.Thigh));
                to[k == 0 ? P.LFoot : P.RFoot] = V3.Add(to[knee], V3.Scale(shank, l.Shank));
            }
            // (his lowest part just on the bed)
            double lift = double.NegativeInfinity;
            for (int i = 0; i < P.Count; i++) lift = Js.Max(lift, fighter.Radius[i] - to[i][1]);
            for (int i = 0; i < P.Count; i++)
            {
                double[] p = { at[0] + to[i][0], at[1] + to[i][1] + lift + 0.005, at[2] + to[i][2] };
                Fighters.SetPoint(fighter.X, i, p);
                Fighters.SetPoint(fighter.Prev, i, p);
            }
            Array.Clear(fighter.V, 0, fighter.V.Length);
            fighter.RootVelocity = new double[] { 0, 0 };
            fighter.State = FighterStates.Down;
            fighter.DownTimer = Never;
            fighter.MotorScale = 0;
            // (he has not been knocked down: he gets up unhurt)
            fighter.TriedRise = true;
            // (on a side he would roll off it, limp: he is held as he is laid. On his back he sinks into it first: Settle.)
            if (side != 0) Settle(fighter);
            Beside(world, fighter, at, along, V3.Scale(across, side > 0 ? -beside : beside));
        }

        // What he has in his hands laid along the bed; nothing is let fall, so nothing is heard.
        private static void Beside(World world, Fighter fighter, double[] at, double[] along, double[] off)
        {
            int events = world.Events.Count;
            if (fighter.OffWeapon != null && fighter.OffWeapon.Held) Arms.DropOffWeapon(world, fighter, "dropped");
            if (fighter.Weapon != null && fighter.Weapon.Held && fighter.Weapon.Spec.Mounted != true)
            {
                Hands.ReleaseWeapon(world, fighter, "dropped", new double[] { 0, 0, 0 }, fighter.Weapon);
                Debris it = world.Debris[world.Debris.Count - 1];
                double floor = Terrain.FloorAt(world.Arena.Terrain, at[0] + off[0], at[2] + off[2], at[1] + 0.1);
                it.X = new[] { at[0] + off[0], (double.IsInfinity(floor) ? at[1] : floor) + it.Radius, at[2] + off[2] };
                it.V = new double[] { 0, 0, 0 };
                it.Spin = new double[] { 0, 0, 0 };
                it.Q = WeaponPose.QuatFromTo(new double[] { 0, 1, 0 }, along);
                it.Resting = true;
            }
            if (world.Events.Count > events) world.Events.RemoveRange(events, world.Events.Count - events);
        }

        /// <summary>He lies still now, as a limp man who has come to rest does: his body is held as it lies and costs nothing (Solver.Asleep) until he gets up.</summary>
        public static void Settle(Fighter fighter)
        {
            if (fighter.State != FighterStates.Down) return;
            Array.Clear(fighter.V, 0, fighter.V.Length);
            Array.Copy(fighter.X, fighter.Prev, fighter.X.Length);
            fighter.StillFor = 1;
        }

        /// <summary>He is woken: he lies `after` s more, then gets up as his body does.</summary>
        public static void Wake(Fighter fighter, double after)
        {
            if (fighter.State == FighterStates.Down && fighter.DownTimer > after) fighter.DownTimer = after;
        }

        /// <summary>The weapon that lies by him, his own, for him to take up again; null for none within `reach` (m).</summary>
        public static Debris Own(World world, Fighter fighter, double reach = 1.6)
        {
            if (fighter.Weapon != null && fighter.Weapon.Held) return null;
            for (int i = 0; i < world.Debris.Count; i++)
            {
                Debris it = world.Debris[i];
                if (it.Kind != "weapon" || it.Owner != fighter.Id || it.Taken == true || it.X == null) continue;
                double dx = it.X[0] - fighter.X[P.Pelvis * 3], dz = it.X[2] - fighter.X[P.Pelvis * 3 + 2];
                if (dx * dx + dz * dz <= reach * reach) return it;
            }
            return null;
        }

        private static double[] Sum(double[] a, double x, double[] b, double y, double[] c, double z) => new[] { a[0] * x + b[0] * y + c[0] * z, a[1] * x + b[1] * y + c[1] * z, a[2] * x + b[2] * y + c[2] * z };

        private static double[] Way(double[] a, double x, double[] b, double y, double[] c, double z) => V3.Normalize(Sum(a, x, b, y, c, z));
    }
}
