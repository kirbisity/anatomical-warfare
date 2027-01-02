// The other hand of a weapon held in both, as it is drawn (Unity's own). In the fight that hand is drawn to the handle a little each step while his arms pull the way the weapon is asked to point, and
// counts as holding it from as far as two and a half times their spacing: for a third of a fight it is seen beside its own weapon, by up to a metre. The eye is given the hand where it holds: on the
// haft, his arm bent to reach it, no further than the arm goes. Only what is drawn (IFighterView.Joints): nothing here is read by the fight, whose strokes, guards and winners stay as they are.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class HandsDrawn
    {
        /// <summary>How long a hand takes to be drawn onto its weapon, or off it (s); how near its own end or the head's a hand is drawn (m); the room a palm takes (m); how straight an arm is drawn.</summary>
        private const double Comes = 0.12, End = 0.04, Palm = 0.085, Straight = 0.995;

        /// <summary>Every man's drawn hands, once a step, after the fight's.</summary>
        public static void Step(World world, double dt)
        {
            CfgWorldGrip grip = world.Tables.Config.World.Grip;
            for (int i = 0; i < world.Fighters.Count; i++) Draw(world.Tables, grip, world.Fighters[i], dt);
        }

        private static void Draw(Tables t, CfgWorldGrip grip, Fighter man, double dt)
        {
            Weapon weapon = man.Weapon;
            bool holds = weapon != null && weapon.Held && weapon.TwoHanded && weapon.Dir != null && weapon.Spec.Bow != true && weapon.Spec.Turret == null && weapon.Spec.Mounted != true && !string.IsNullOrEmpty(weapon.Off)
                && (man.State == FighterStates.Up || man.State == FighterStates.Rising) && man.Halves == null && !Arms.ArmGone(t, man, weapon.Off);
            if (!holds)
            {
                // (Let go, dropped or thrown: the hand comes back to where it is, whatever becomes of the weapon. Fallen, cut apart or the arm gone: at once, the body's own points.)
                if (man.HandDrawn > 0 && (man.State == FighterStates.Up || man.State == FighterStates.Rising) && man.Halves == null && !Arms.ArmGone(t, man, man.HandDrawnLeft ? "l" : "r")) Back(man, dt);
                else man.HandDrawn = 0;
                return;
            }
            bool left = weapon.Off == "l";
            if (man.HandDrawn > 0 && man.HandDrawnLeft != left) man.HandDrawn = 0;
            man.HandDrawnLeft = left;
            int s = (left ? P.LShoulder : P.RShoulder) * 3, h = (left ? P.LHand : P.RHand) * 3, m = (left ? P.RHand : P.LHand) * 3;
            double[] x = man.X, d = weapon.Dir;
            double reach = (man.Body.Lengths.UpperArm + man.Body.Lengths.ForearmToFist) * Straight;
            double rx = x[h] - x[m], ry = x[h + 1] - x[m + 1], rz = x[h + 2] - x[m + 2];
            Range(grip, man, weapon, rx * d[0] + ry * d[1] + rz * d[2], out double low, out double high);
            double along = Js.Max(low, Js.Min(high, rx * d[0] + ry * d[1] + rz * d[2]));
            // (Where the arm goes along the weapon's line: the sphere of its reach about the shoulder.)
            double mx = x[m] - x[s], my = x[m + 1] - x[s + 1], mz = x[m + 2] - x[s + 2], b = mx * d[0] + my * d[1] + mz * d[2], inside = b * b - (mx * mx + my * my + mz * mz - reach * reach);
            bool reaches = inside >= 0;
            if (reaches)
            {
                double half = JsMath.Sqrt(inside), from = Js.Max(low, -b - half), to = Js.Min(high, -b + half);
                reaches = from <= to;
                if (reaches) along = Js.Max(from, Js.Min(to, along));
            }
            double want = reaches ? 1 : 0;
            double now = man.HandDrawn < 0 ? want : man.HandDrawn + Js.Max(-dt / Comes, Js.Min(dt / Comes, want - man.HandDrawn));
            man.HandDrawn = now;
            if (!(now > 0)) return;
            double share = now * now * (3 - 2 * now);
            double gx = mx + d[0] * along, gy = my + d[1] * along, gz = mz + d[2] * along, far = JsMath.Sqrt(gx * gx + gy * gy + gz * gz);
            if (far > reach) { gx *= reach / far; gy *= reach / far; gz *= reach / far; }
            // (From the shoulder: the hand as it is, drawn that much of the way to its place.)
            double hx = x[h] - x[s], hy = x[h + 1] - x[s + 1], hz = x[h + 2] - x[s + 2];
            double[] gap = man.HandDrawnBy ?? (man.HandDrawnBy = new double[3]);
            gap[0] = gx - hx; gap[1] = gy - hy; gap[2] = gz - hz;
            Bend(man, left, hx + gap[0] * share, hy + gap[1] * share, hz + gap[2] * share);
        }

        /// <summary>The hand let go: from where it was drawn back to where it is.</summary>
        private static void Back(Fighter man, double dt)
        {
            double now = man.HandDrawn = Js.Max(0, man.HandDrawn - dt / Comes);
            if (!(now > 0)) return;
            bool left = man.HandDrawnLeft;
            int s = (left ? P.LShoulder : P.RShoulder) * 3, h = (left ? P.LHand : P.RHand) * 3;
            double share = now * now * (3 - 2 * now);
            double[] x = man.X, gap = man.HandDrawnBy;
            Bend(man, left, x[h] - x[s] + gap[0] * share, x[h + 1] - x[s + 1] + gap[1] * share, x[h + 2] - x[s + 2] + gap[2] * share);
        }

        /// <summary>His points with that arm's hand at this place from its shoulder (no further than the arm goes), both its bones their own length, bent the way it is bent.</summary>
        private static void Bend(Fighter man, bool left, double hx, double hy, double hz)
        {
            int s = (left ? P.LShoulder : P.RShoulder) * 3, e = (left ? P.LElbow : P.RElbow) * 3, h = (left ? P.LHand : P.RHand) * 3;
            double[] x = man.X;
            double upper = man.Body.Lengths.UpperArm, fore = man.Body.Lengths.ForearmToFist, most = (upper + fore) * Straight;
            double length = JsMath.Sqrt(hx * hx + hy * hy + hz * hz);
            if (length > most) { hx *= most / length; hy *= most / length; hz *= most / length; length = most; }
            double[] drawn = man.DrawnJoints ?? (man.DrawnJoints = new double[x.Length]);
            System.Array.Copy(x, drawn, x.Length);
            drawn[h] = x[s] + hx; drawn[h + 1] = x[s + 1] + hy; drawn[h + 2] = x[s + 2] + hz;
            if (length < 1e-4) return;
            double ax = hx / length, ay = hy / length, az = hz / length;
            double at = Js.Max(-upper, Js.Min(upper, (upper * upper - fore * fore + length * length) / (2 * length))), bow = JsMath.Sqrt(Js.Max(0, upper * upper - at * at));
            double ex = x[e] - x[s], ey = x[e + 1] - x[s + 1], ez = x[e + 2] - x[s + 2], on = ex * ax + ey * ay + ez * az;
            ex -= ax * on; ey -= ay * on; ez -= az * on;
            double bend = JsMath.Sqrt(ex * ex + ey * ey + ez * ez);
            if (bend < 1e-4) { ex = -ay * ax; ey = 1e-6 - 1 + ay * ay; ez = -ay * az; bend = Js.Max(1e-6, JsMath.Sqrt(ex * ex + ey * ey + ez * ez)); }
            drawn[e] = x[s] + ax * at + ex / bend * bow;
            drawn[e + 1] = x[s + 1] + ay * at + ey / bend * bow;
            drawn[e + 2] = x[s + 2] + az * at + ez / bend * bow;
        }

        /// <summary>
        /// Where a place on his body (world) is as he is drawn: a wound on the arm whose hand is drawn onto its weapon goes with that arm, or it would be marked in the air beside it; everywhere else the
        /// place itself. `part`: the part struck, as the blow's event names it.
        /// </summary>
        public static double[] Place(Fighter man, string part, double[] point)
        {
            if (man == null || point == null || part == null || !(man.HandDrawn > 0) || man.DrawnJoints == null) return point;
            bool left = man.HandDrawnLeft, upper = part == (left ? "lUpperArm" : "rUpperArm");
            if (!upper && part != (left ? "lForearm" : "rForearm")) return point;
            int a = (upper ? (left ? P.LShoulder : P.RShoulder) : left ? P.LElbow : P.RElbow) * 3, b = (upper ? (left ? P.LElbow : P.RElbow) : left ? P.LHand : P.RHand) * 3;
            double[] x = man.X, to = man.DrawnJoints;
            double dx = x[b] - x[a], dy = x[b + 1] - x[a + 1], dz = x[b + 2] - x[a + 2], length = dx * dx + dy * dy + dz * dz;
            double along = length < 1e-9 ? 0 : Js.Max(0, Js.Min(1, ((point[0] - x[a]) * dx + (point[1] - x[a + 1]) * dy + (point[2] - x[a + 2]) * dz) / length));
            var at = new double[3];
            for (int k = 0; k < 3; k++) at[k] = point[k] + (to[a + k] - x[a + k]) * (1 - along) + (to[b + k] - x[b + k]) * along;
            return at;
        }

        /// <summary>Between where and where along the weapon the other hand holds it (m from the main hand, + toward the point): its handle behind the main hand, its shaft ahead short of the head, a sliding staff
        /// on the side it is on; on a blade (the half-sword, a ricasso) its one place.</summary>
        private static void Range(CfgWorldGrip grip, Fighter man, Weapon weapon, double reached, out double low, out double high)
        {
            WeaponSpec spec = weapon.Spec;
            double spacing = spec.Spacing ?? 0, near = Js.Min(spacing, Js.Max(Palm, spacing * grip.Shortest)), handle = Js.Max(spacing, (spec.Handle ?? 0) - End);
            if (weapon.GripBase != null)
            {
                double ahead = (spec.Length ?? 0) - grip.HeadClear, behind = (spec.Handle ?? 0) - grip.HeadClear;
                bool front = ahead >= near && (reached > 0 || behind < near);
                low = front ? near : -Js.Max(near, behind); high = front ? Js.Max(near, ahead) : -near;
                return;
            }
            if (spec.LeadAhead == true) { low = near; high = Js.Max(near, (spec.StrikeFrom ?? 0) - grip.HeadClear); return; }
            double own = Weapons.OffHandAlong(spec, weapon.Half == true, Arms.StrokeOf(man, weapon)?.Spec) ?? 0;
            if (own == -spacing) { low = -handle; high = -near; }
            else if (own == spacing) { low = near; high = spacing; }
            else low = high = own;
        }
    }
}
