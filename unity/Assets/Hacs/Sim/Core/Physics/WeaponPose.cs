// physics.js:1888-2106 (slice C7.2): the weapon in the hands, each substep (updateWeapon), and what it is made of: turnLimit (one
// function moved here from Arms: updateWeapon is its only caller in physics.js), handVelocityOf, the turn helpers (rotateAbout,
// quatFromTo, quatMultiply, quatRotate) and shieldDisc. vec's arithmetic as V3's, in the source's order. A function that reads WORLD
// takes `Tables t` first; updateWeapon takes the world (stepPoleGrip, at integration, needs its memo).
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class WeaponPose
    {
        // `spec.x` where the source reads a number the spec may lack: undefined is NaN in the arithmetic.
        private static double N(double? x) => x ?? double.NaN;

        // P[`${side}Hand`], P[`${side}Elbow`]: a weapon's hand is "l" or "r".
        private static int Hand(string side) => side == "l" ? P.LHand : side == "r" ? P.RHand : throw new System.ArgumentException("no hand " + side);
        private static int Elbow(string side) => side == "l" ? P.LElbow : side == "r" ? P.RElbow : throw new System.ArgumentException("no elbow " + side);

        /// <summary>
        /// physics.js:1894 turnLimit(spec): the fastest a weapon turns about the hand (rad/s), WORLD.weaponTurnLimit, less the greater its
        /// moment of inertia there (a rod of its whole reach, its balance out from the hand), by WORLD.weaponTurn's power law.
        /// </summary>
        public static double TurnLimit(Tables t, WeaponSpec spec)
        {
            double reach = N(spec.Length) + N(spec.Handle);
            double inertia = N(spec.Mass) * ((reach * reach) / 12 + N(spec.Balance) * N(spec.Balance));
            CfgWorldWeaponTurn turn = t.Config.World.WeaponTurn;
            return Js.Min(t.Config.World.WeaponTurnLimit, turn.Rate * JsMath.Pow(turn.Inertia / Js.Max(1e-6, inertia), turn.Power));
        }

        /// <summary>
        /// physics.js:1907 updateWeapon(fighter, h, weapon = fighter.weapon): the wrists turn it towards where the move points it, a
        /// spring as fast as its inertia allows (stiffer in two hands), its weight pulling the point down; in two hands the off hand is
        /// held to the handle a grip behind the main one. The caller passes the weapon (fighter.Weapon or fighter.OffWeapon).
        /// </summary>
        /// <summary>A weapon is turned off its bearer's own body about the hand by what of it lies further than this from the hand (m): nearer, the hand is the body's own.</summary>
        private const double OwnClear = 0.1;

        /// <summary>
        /// A weapon carried in one hand does not lie through the man who carries it: where its line from the hand (past OwnClear) to
        /// the point comes inside his own trunk or a thigh (their capsules, with its own radius), the hand and wrist turn it about the
        /// hand by the least that brings it to the surface, the way out square to the weapon, and the spin that was carrying it in is
        /// taken off. `dir` is turned where it lies. Not in its own stroke (where a blow goes is the stroke's), nor in two hands.
        /// </summary>
        private static void KeepOffOwnBody(Tables t, Fighter fighter, Weapon weapon, int main, double[] dir)
        {
            WeaponSpec spec = weapon.Spec;
            double length = N(spec.Length);
            if (!(length > OwnClear)) return;
            double[] x = fighter.X;
            double hx = x[main * 3], hy = x[main * 3 + 1], hz = x[main * 3 + 2];
            System.Collections.Generic.List<CapsuleCacheList> list = Capsules.Of(t, fighter);
            for (int at = 0; at < list.Count; at += 1)
            {
                CapsuleCacheList capsule = list[at];
                // (His trunk and his thighs, "trunk", "lThigh", "rThigh": told by a letter, this being asked of every man every substep.)
                string key = capsule.Key;
                if (!(key.Length == 5 && key[0] == 't') && !(key.Length == 6 && key[1] == 'T')) continue;
                int a = (int)capsule.A * 3, b = (int)capsule.B * 3;
                // (The part's far end as Capsules.CapsuleEnds has it.)
                double share = capsule.BLength ?? 0;
                if (share == 0 || double.IsNaN(share)) share = 1;
                double ax = x[a], ay = x[a + 1], az = x[a + 2];
                double ex = (x[b] - ax) * share, ey = (x[b + 1] - ay) * share, ez = (x[b + 2] - az) * share;
                // (The nearest points of the two lines, each kept to its own span: the weapon's from OwnClear to its point, the part's.)
                double rx = hx - ax, ry = hy - ay, rz = hz - az;
                double ee = ex * ex + ey * ey + ez * ez, de = dir[0] * ex + dir[1] * ey + dir[2] * ez;
                double dr = dir[0] * rx + dir[1] * ry + dir[2] * rz, er = ex * rx + ey * ry + ez * rz;
                double denominator = ee - de * de;
                double s = denominator > 1e-9 ? (de * er - dr * ee) / denominator : OwnClear;
                s = Js.Max(OwnClear, Js.Min(length, s));
                double u = ee > 1e-9 ? Js.Max(0, Js.Min(1, (er + s * de) / ee)) : 0;
                s = Js.Max(OwnClear, Js.Min(length, u * de - dr));
                double nx = rx + dir[0] * s - ex * u, ny = ry + dir[1] * s - ey * u, nz = rz + dir[2] * s - ez * u;
                double apart = JsMath.Sqrt(nx * nx + ny * ny + nz * nz);
                double inside = capsule.Radius + N(spec.Radius) - apart;
                if (!(inside > 0)) continue;
                // (The way out, square to the weapon; through the part's very middle, the way he faces.)
                if (!(apart > 1e-6)) { nx = JsMath.Sin(fighter.Yaw); ny = 0; nz = JsMath.Cos(fighter.Yaw); }
                double along = nx * dir[0] + ny * dir[1] + nz * dir[2];
                double ox = nx - dir[0] * along, oy = ny - dir[1] * along, oz = nz - dir[2] * along;
                double square = JsMath.Sqrt(ox * ox + oy * oy + oz * oz);
                if (!(square > 1e-6)) continue;
                ox /= square; oy /= square; oz /= square;
                double angle = Js.Min(1, inside / s);
                double cos = JsMath.Cos(angle), sin = JsMath.Sin(angle);
                dir[0] = dir[0] * cos + ox * sin;
                dir[1] = dir[1] * cos + oy * sin;
                dir[2] = dir[2] * cos + oz * sin;
                double[] spin = weapon.Spin;
                if (spin != null)
                {
                    double tx = dir[1] * oz - dir[2] * oy, ty = dir[2] * ox - dir[0] * oz, tz = dir[0] * oy - dir[1] * ox;
                    double going = spin[0] * tx + spin[1] * ty + spin[2] * tz;
                    if (going < 0) { spin[0] -= tx * going; spin[1] -= ty * going; spin[2] -= tz * going; }
                }
            }
        }

        /// <summary>A hand coming to a weapon has hold of it from this near its place on it (m: a fist's width); one that holds it is torn off this far from it.</summary>
        private const double TakesHold = 0.16, TornOff = 0.2;
        /// <summary>How fast a hand that has come to it closes on it (m a substep).</summary>
        private const double ClosesBy = 0.012;
        /// <summary>How far short of a handle's end a hand holds it (m).</summary>
        private const double HandleEnd = 0.04;
        /// <summary>The room a hand takes on a handle (m): two on it are no nearer, middle to middle.</summary>
        private const double PalmWide = 0.085;

        /// <summary>
        /// Where on the weapon the other hand holds it (m from the main hand, + toward the point), that hand now <paramref name="reached"/> along it: anywhere along a handle no nearer the main
        /// hand than `shortest` of their spacing, or along a shaft short of its head; its own place where a stroke or the half-sword has the hand on the blade. (A staff is all shaft, both ends free: the front hand on whichever side of the other it is, short of either end.)
        /// </summary>
        public static double OtherHandAlong(CfgWorldGrip grip, Fighter fighter, Weapon weapon, double reached)
        {
            WeaponSpec spec = weapon.Spec;
            if (spec.LeadAhead != true)
            {
                double own = N(Weapons.OffHandAlong(spec, weapon.Half == true, Arms.StrokeOf(fighter, weapon)?.Spec)), spacing = N(spec.Spacing), nearest = Js.Min(spacing, Js.Max(PalmWide, spacing * grip.Shortest));
                if (own == -spacing) return Js.Max(-Js.Max(spacing, N(spec.Handle) - HandleEnd), Js.Min(-nearest, reached));
                return own == spacing ? Js.Min(spacing, Js.Max(nearest, reached)) : own;
            }
            return weapon.GripBase != null
                ? PoleGrip.SlidingHandAlong(weapon, reached, N(spec.Spacing) * grip.Shortest, grip.HeadClear)
                : Js.Min(N(spec.StrikeFrom) - grip.HeadClear, Js.Max(N(spec.Spacing) * grip.Shortest, reached));
        }

        /// <summary>
        /// A weapon carried, in one hand or two, kept out of what its bearer wears on his head (Body/HeadPiece.cs: the helmet's own size; a bare head asks
        /// nothing here): where its line from OwnClear past the hand to its point lies in the piece it is turned about the hand by the least that brings it
        /// to the surface, the way out square to the weapon, and the spin that was carrying it in is taken off (in two hands the off hand then follows the
        /// handle as it always does). Looked at only where the line is within the piece's furthest reach. Not in its own stroke.
        /// </summary>
        private static void KeepOffOwnHead(Fighter fighter, Weapon weapon, int main, double[] dir)
        {
            HeadPiece piece = BodyVolume.Of(fighter.Body)?.Piece;
            if (piece == null) return;
            WeaponSpec spec = weapon.Spec;
            double length = N(spec.Length), radius = N(spec.Radius);
            if (!(length > OwnClear)) return;
            piece.Looks += 1;
            double[] x = fighter.X;
            const int h3 = P.Head * 3;
            double hx = x[main * 3], hy = x[main * 3 + 1], hz = x[main * 3 + 2];
            double along = (x[h3] - hx) * dir[0] + (x[h3 + 1] - hy) * dir[1] + (x[h3 + 2] - hz) * dir[2];
            along = Js.Max(OwnClear, Js.Min(length, along));
            double cx = hx + dir[0] * along - x[h3], cy = hy + dir[1] * along - x[h3 + 1], cz = hz + dir[2] * along - x[h3 + 2];
            double far = piece.Reach + radius;
            if (cx * cx + cy * cy + cz * cz >= far * far) return;
            if (!HeadFrame.From(x, out HeadFrame head)) return;
            if (!piece.Deepest(head, hx + dir[0] * OwnClear, hy + dir[1] * OwnClear, hz + dir[2] * OwnClear, hx + dir[0] * length, hy + dir[1] * length, hz + dir[2] * length, radius,
                out double s, out double nx, out double ny, out double nz, out double inside)) return;
            s = OwnClear + (length - OwnClear) * s;
            double lies = nx * dir[0] + ny * dir[1] + nz * dir[2];
            double ox = nx - dir[0] * lies, oy = ny - dir[1] * lies, oz = nz - dir[2] * lies;
            double square = JsMath.Sqrt(ox * ox + oy * oy + oz * oz);
            if (!(square > 1e-6)) return;
            ox /= square; oy /= square; oz /= square;
            // (the way out leans along the weapon: further across it to come as far out)
            double angle = Js.Min(1, inside / (s * Js.Max(0.3, square)));
            double cos = JsMath.Cos(angle), sin = JsMath.Sin(angle);
            dir[0] = dir[0] * cos + ox * sin;
            dir[1] = dir[1] * cos + oy * sin;
            dir[2] = dir[2] * cos + oz * sin;
            double[] spin = weapon.Spin;
            if (spin != null)
            {
                double tx = dir[1] * oz - dir[2] * oy, ty = dir[2] * ox - dir[0] * oz, tz = dir[0] * oy - dir[1] * ox;
                double going = spin[0] * tx + spin[1] * ty + spin[2] * tz;
                if (going < 0) { spin[0] -= tx * going; spin[1] -= ty * going; spin[2] -= tz * going; }
            }
        }

        public static void UpdateWeapon(World world, Fighter fighter, double h, Weapon weapon)
        {
            Tables t = world.Tables;
            CfgWorld W = t.Config.World;
            // (Temporaries live in the world's pool; what the weapon keeps (spin, dir, tip, tip velocity) is a new array, as it was.)
            V3Pool v = world.Engine.Physics.Vec;
            int mark = v.Mark();
            // (A staff's hands slide along it and either end strikes: physics/polegrip.js.)
            if (weapon.Spec.Slides == true || weapon.GripBase != null || weapon.BraceLead != null || weapon.ChokeLead != null) PoleGrip.StepPoleGrip(world.Memo.PoleSpecs, fighter, weapon, Arms.StrokeOf(fighter, weapon), Arms.StyleOf(t, fighter.Style), h);
            WeaponSpec spec = weapon.Spec;
            if (spec.Turret != null && fighter.Mount != null)
            {
                Mounted.StepTurret(world, fighter, weapon, SolverPending.TurretMark(weapon), h);
                v.Release(mark);
                return;
            }
            int main = Hand(weapon.Main);
            int off = Hand(weapon.Off);
            double[] previous = weapon.Dir;
            bool able = fighter.State == FighterStates.Up || fighter.State == FighterStates.Rising;
            // The off hand's blade (two blades) turns as its own intent says, in its one hand.
            bool second = weapon == fighter.OffWeapon;
            double[] bladeDir = second ? fighter.Intent.OffBladeDir : fighter.Intent.BladeDir;
            bool twoHands = false;
            if (fighter.Intent.TwoHanded == true && able && !second)
            {
                // (Unity's own.) A hand holds the weapon once it has come to it, and has hold till it lets go or is torn off: where on the weapon it is now, and how far from that. Before, both
                // hands counted as on it with the other anywhere within 2.5 times their spacing (0.9 m for an odachi), drawn to it at 3 m/s while the arms pulled the way the weapon was
                // asked to point: a third of a fight a hand hung beside its own weapon.
                double[] apart = v.Sub(v.Point(fighter.X, off), v.Point(fighter.X, main));
                double place = OtherHandAlong(W.Grip, fighter, weapon, V3.Dot(apart, previous));
                double from = V3.Length(v.Sub(apart, v.Scale(previous, place)));
                twoHands = from < (weapon.Gripped ? TornOff : TakesHold);
                // (A hand changing its hold, to the half-sword or back off it: on the weapon again only once it has come to its new place; till then the sword is in the one hand.)
                if (spec.HalfSword != null)
                {
                    double? wanted = Weapons.OffHandAlong(spec, weapon.Half == true);
                    if ((weapon.GripAlong ?? Weapons.OffHandAlong(spec)) != wanted) twoHands = from < TakesHold;
                    if (twoHands)
                    {
                        weapon.GripAlong = wanted;
                        weapon.JsSet("gripAlong");
                    }
                }
            }
            if (!twoHands) weapon.Gripped = false;
            double[] want = bladeDir != null && able ? v.YawRotate(bladeDir[0], bladeDir[1], bladeDir[2], fighter.Yaw) : previous;
            double[] axis = v.Cross(previous, want);
            double sin = V3.Length(axis);
            double angle = JsMath.Atan2(sin, V3.Dot(previous, want));
            double[] unit = sin > 1e-6 ? v.Scale(axis, 1 / sin) : v.Of(0, 0, 0);
            // As fast as his arms turn it (handling.js: a heavy weapon slowly in weak hands).
            double omega = spec.Wrist.Omega * (twoHands ? W.TwoHandWrist : 1) * (weapon.Handling != null ? weapon.Handling.Speed : 1);
            double zeta = spec.Wrist.Zeta;
            double strength = Js.Max(0, fighter.MotorScale);
            double reach = N(spec.Length) + N(spec.Handle);
            double gyration = (reach * reach) / 12 + N(spec.Balance) * N(spec.Balance);
            double[] sag = v.Scale(v.Cross(previous, v.Of(0, -1, 0)), (W.Gravity * N(spec.Balance)) / gyration);
            double[] drive = v.Scale(unit, omega * omega * strength * angle);
            double[] brake = v.Scale(weapon.Spin, 2 * zeta * omega * Js.Max(0.3, strength));
            weapon.Spin = SumInto(weapon.NextSpin(), weapon.Spin, v.Scale(v.Add(v.Sub(drive, brake), sag), h));
            // Wrists turn a weapon no faster than this (rad/s), and a weapon heavier in the swing slower (turnLimit).
            double turnRate = V3.Length(weapon.Spin);
            double limit = TurnLimit(t, spec);
            if (turnRate > limit)
            {
                // (The spin just made above is this call's own: scaled where it lies, the same products.)
                double[] spun = weapon.Spin;
                double shrink = limit / turnRate;
                spun[0] = spun[0] * shrink;
                spun[1] = spun[1] * shrink;
                spun[2] = spun[2] * shrink;
            }
            // Held to its limit, the stroke takes as long as the turn does: its pace is the limit over the turn the wrists would give it.
            weapon.TurnPace = turnRate > limit ? Js.Min(1, Js.Max(W.WeaponTurn.Slowest, limit / Js.Max(1e-6, omega * angle))) : 1;
            double[] dir = RotateAbout(v, previous, weapon.Spin, h);
            if (able)
            {
                // The wrist bends only so far: a blade cannot point back into the forearm holding it.
                double[] forearm = v.Normalize(v.Sub(v.Point(fighter.X, main), v.Point(fighter.X, Elbow(weapon.Main))));
                double back = JsMath.Acos(Js.Max(-1, Js.Min(1, V3.Dot(dir, forearm))));
                double[] across = v.Cross(forearm, dir);
                if (back > W.LimbTwist.WristBack && V3.Length(across) > 1e-6)
                {
                    double[] axisBack = v.Normalize(across);
                    dir = v.TurnAbout(forearm, axisBack, W.LimbTwist.WristBack);
                    double further = V3.Dot(weapon.Spin, axisBack);
                    if (further > 0) weapon.Spin = DifferenceInto(weapon.NextSpin(), weapon.Spin, v.Scale(axisBack, further));
                }
            }
            // (Carried in one hand, not striking: the hand and wrist keep it off his own trunk and thighs.)
            if (able && !twoHands && Arms.StrokeOf(fighter, weapon) == null) KeepOffOwnBody(t, fighter, weapon, main, dir);
            // (Carried, in one hand or two: out of what he wears on his head.)
            if (able && Arms.StrokeOf(fighter, weapon) == null) KeepOffOwnHead(fighter, weapon, main, dir);
            if (twoHands)
            {
                // The off hand on the handle, shared by the hands' inverse masses; on a polearm the shaft slides through the front hand.
                // (A move with the off hand up on the ricasso keeps it there while it lasts: weapons.js offHandAlong.)
                double along = OtherHandAlong(W.Grip, fighter, weapon, V3.Dot(v.Sub(v.Point(fighter.X, off), v.Point(fighter.X, main)), dir));
                double[] handle = v.Add(v.Point(fighter.X, main), v.Scale(dir, along));
                double[] offset = v.Sub(v.Point(fighter.X, off), handle);
                // The hand closes on it a little each substep, never snapped; closed, it goes where the weapon goes (along a handle it still slides at that pace, from one place to another).
                double gap = V3.Length(offset);
                if (gap <= ClosesBy) weapon.Gripped = true;
                else if (!weapon.Gripped) offset = v.Scale(offset, ClosesBy / gap);
                else
                {
                    double slid = V3.Dot(offset, dir);
                    offset = v.Sub(offset, v.Scale(dir, slid - Js.Max(-W.GripStep, Js.Min(W.GripStep, slid))));
                }
                double wMain = fighter.InvMass[main];
                double wOff = fighter.InvMass[off];
                // (In a swing the main hand drives it, and the wrist's turn is already both hands' (WORLD.twoHandWrist): the other goes with it and holds nothing back. A thrust is pushed by both
                // arms: each draws the other on.)
                if (weapon.Gripped && Arms.StrokeOf(fighter, weapon)?.Spec.Mode is string mode && mode != "thrust") wMain = 0;
                // (As far as his other arm goes: past that the weapon comes no further than it lets it, or it would be torn off.)
                if (weapon.Gripped && able)
                {
                    int shoulder = weapon.Off == "l" ? P.LShoulder : P.RShoulder;
                    double[] arm = v.Sub(v.Sub(v.Point(fighter.X, off), v.Scale(offset, wOff / (wMain + wOff))), v.Point(fighter.X, shoulder));
                    double far = V3.Length(arm), most = fighter.Body.Lengths.UpperArm + fighter.Body.Lengths.ForearmToFist;
                    if (far > most)
                    {
                        double[] back = v.Scale(arm, (far - most) / far);
                        for (int index = 0; index < 3; index += 1)
                        {
                            fighter.X[main * 3 + index] -= back[index];
                            fighter.Prev[main * 3 + index] -= back[index];
                            fighter.X[off * 3 + index] -= back[index];
                            fighter.Prev[off * 3 + index] -= back[index];
                        }
                    }
                }
                // Moved, not pushed: the previous positions move too, so a grip held against the arms adds no speed.
                for (int index = 0; index < 3; index += 1)
                {
                    double offShift = -offset[index] * (wOff / (wMain + wOff));
                    double mainShift = offset[index] * (wMain / (wMain + wOff));
                    fighter.X[off * 3 + index] += offShift;
                    fighter.Prev[off * 3 + index] += offShift;
                    fighter.X[main * 3 + index] += mainShift;
                    fighter.Prev[main * 3 + index] += mainShift;
                }
            }
            // (The hands drawn together moved the main one: its weapon is kept out of his helmet from where the hand is now.)
            if (twoHands && able && Arms.StrokeOf(fighter, weapon) == null && !ReferenceEquals(dir, previous)) KeepOffOwnHead(fighter, weapon, main, dir);
            weapon.TwoHanded = twoHands && weapon.Gripped;
            // (`dir` is the weapon's own array still when it did not turn; else the pool's, which the weapon is given a copy of.)
            weapon.Dir = ReferenceEquals(dir, previous) ? dir : CopyInto(weapon.NextDir(), dir);
            double[] tip = SumInto(weapon.NextTip(), v.Point(fighter.X, main), v.Scale(dir, N(spec.Length)));
            // The hand's speed plus the blade turning about it (not a difference of positions).
            weapon.TipVelocity = SumInto(weapon.NextTipVelocity(), HandVelocityOf(v, fighter, main), v.Cross(weapon.Spin, v.Scale(dir, N(spec.Length))));
            weapon.Tip = tip;
            v.Release(mark);
        }

        // (V3's sums written in the weapon's own next array: Engine/Weapon.Own.cs)
        private static double[] SumInto(double[] into, double[] a, double[] b)
        {
            into[0] = a[0] + b[0];
            into[1] = a[1] + b[1];
            into[2] = a[2] + b[2];
            return into;
        }

        private static double[] DifferenceInto(double[] into, double[] a, double[] b)
        {
            into[0] = a[0] - b[0];
            into[1] = a[1] - b[1];
            into[2] = a[2] - b[2];
            return into;
        }

        private static double[] CopyInto(double[] into, double[] a)
        {
            into[0] = a[0];
            into[1] = a[1];
            into[2] = a[2];
            return into;
        }

        /// <summary>HandVelocityOf's arithmetic over the pool's slots (no new array; the result is the pool's, or the hand's own point).</summary>
        public static double[] HandVelocityOf(V3Pool v, Fighter fighter, int index)
        {
            double[] velocity = v.Point(fighter.V, index);
            double limit = fighter.Body.TopSpeed[index] * 1.15;
            double[] carrier = fighter.Carrier ?? (fighter.RootVelocity != null ? v.Of(fighter.RootVelocity[0], 0, fighter.RootVelocity[1]) : null);
            if (carrier != null)
            {
                double[] own = v.Sub(velocity, carrier);
                double ownSpeed = V3.Length(own);
                return v.Add(carrier, ownSpeed > limit ? v.Scale(own, limit / ownSpeed) : own);
            }
            double speed = V3.Length(velocity);
            return speed > limit ? v.Scale(velocity, limit / speed) : velocity;
        }

        /// <summary>RotateAbout's arithmetic over the pool's slots: `v` itself under 1e-9 rad, else a slot.</summary>
        public static double[] RotateAbout(V3Pool pool, double[] v, double[] angular, double time)
        {
            double rate = V3.Length(angular);
            double angle = rate * time;
            if (angle < 1e-9) return v;
            double[] k = pool.Scale(angular, 1 / rate);
            double cos = JsMath.Cos(angle);
            double sin = JsMath.Sin(angle);
            double[] turned = pool.Add(pool.Add(pool.Scale(v, cos), pool.Scale(pool.Cross(k, v), sin)), pool.Scale(k, V3.Dot(k, v) * (1 - cos)));
            return pool.Normalize(turned);
        }

        /// <summary>
        /// physics.js:2026 handVelocityOf(fighter, index): the hand's own speed for a weapon contact, no faster than its muscles drive
        /// it (topSpeed x 1.15), over what carries it (a horse, or his own run).
        /// </summary>
        public static double[] HandVelocityOf(Fighter fighter, int index)
        {
            double[] velocity = SolverPending.Point(fighter.V, index);
            double limit = fighter.Body.TopSpeed[index] * 1.15;
            double[] carrier = fighter.Carrier ?? (fighter.RootVelocity != null ? new[] { fighter.RootVelocity[0], 0, fighter.RootVelocity[1] } : null);
            if (carrier != null)
            {
                double[] own = V3.Sub(velocity, carrier);
                double ownSpeed = V3.Length(own);
                return V3.Add(carrier, ownSpeed > limit ? V3.Scale(own, limit / ownSpeed) : own);
            }
            double speed = V3.Length(velocity);
            return speed > limit ? V3.Scale(velocity, limit / speed) : velocity;
        }

        /// <summary>physics.js:2041 rotateAbout(v, angular, time): a unit vector turned by angular velocity x time (Rodrigues); `v` itself under 1e-9 rad.</summary>
        public static double[] RotateAbout(double[] v, double[] angular, double time)
        {
            double rate = V3.Length(angular);
            double angle = rate * time;
            if (angle < 1e-9) return v;
            double[] k = V3.Scale(angular, 1 / rate);
            double cos = JsMath.Cos(angle);
            double sin = JsMath.Sin(angle);
            double[] turned = V3.Add(V3.Add(V3.Scale(v, cos), V3.Scale(V3.Cross(k, v), sin)), V3.Scale(k, V3.Dot(k, v) * (1 - cos)));
            return V3.Normalize(turned);
        }

        /// <summary>physics.js:2053 quatFromTo(a, b): the quaternion [x, y, z, w] turning unit vector a onto b.</summary>
        public static double[] QuatFromTo(double[] a, double[] b)
        {
            double d = V3.Dot(a, b);
            if (d < -0.999999)
            {
                double[] axis = V3.Normalize(System.Math.Abs(a[0]) < 0.9 ? V3.Cross(new double[] { 1, 0, 0 }, a) : V3.Cross(new double[] { 0, 1, 0 }, a));
                return new[] { axis[0], axis[1], axis[2], 0 };
            }
            double[] c = V3.Cross(a, b);
            double[] q = { c[0], c[1], c[2], 1 + d };
            double length = JsMath.Hypot(q[0], q[1], q[2], q[3]);
            return new[] { q[0] / length, q[1] / length, q[2] / length, q[3] / length };
        }

        /// <summary>physics.js:2065 quatMultiply(a, b).</summary>
        public static double[] QuatMultiply(double[] a, double[] b)
        {
            return new[]
            {
                a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1],
                a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0],
                a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3],
                a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2],
            };
        }

        /// <summary>physics.js:2074 quatRotate(q, v).</summary>
        public static double[] QuatRotate(double[] q, double[] v)
        {
            double[] u = { q[0], q[1], q[2] };
            double[] t = V3.Scale(V3.Cross(u, v), 2);
            return V3.Add(V3.Add(v, V3.Scale(t, q[3])), V3.Cross(u, t));
        }

        /// <summary>QuatRotate in slots of <paramref name="pool"/>.</summary>
        internal static double[] QuatRotate(V3Pool pool, double[] q, double[] v)
        {
            double[] u = pool.Of(q[0], q[1], q[2]);
            double[] t = pool.Scale(pool.Cross(u, v), 2);
            return pool.Add(pool.Add(v, pool.Scale(t, q[3])), pool.Cross(u, t));
        }

        /// <summary>
        /// <see cref="ShieldDisc(Tables, Fighter)"/> with its temporaries (the elbow and hand points, the forearm, each product and difference) in
        /// <paramref name="pool"/>'s slots, released before it returns. The same operations in the same order, so the same bits; the disc's own arrays
        /// (Centre, Normal, Up, Across) are new, as a disc is kept (a contact's Away is its Normal).
        /// </summary>
        public static ShieldDisc ShieldDisc(Tables t, Fighter fighter, V3Pool pool)
        {
            int mark = pool.Mark();
            ShieldSpec spec = fighter.Shield.Spec;
            double[] elbow = pool.Point(fighter.X, P.LElbow);
            double[] hand = pool.Point(fighter.X, P.LHand);
            double[] forearm = pool.Normalize(pool.Sub(hand, elbow));
            double[] forward = Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw);
            double[] normal = pool.Sub(forward, pool.Scale(forearm, V3.Dot(forward, forearm)));
            normal = V3.Length(normal) > 1e-6 ? V3.Normalize(normal) : forward;
            double[] up = pool.Sub(new double[] { 0, 1, 0 }, pool.Scale(normal, normal[1]));
            up = V3.Length(up) > 1e-6 ? V3.Normalize(up) : new double[] { 0, 1, 0 };
            if (fighter.ShieldPose == "wall" && fighter.Defence?.Name != "shieldBlock")
            {
                normal = forward;
                up = new double[] { 0, 1, 0 };
            }
            if (fighter.ShieldPose == "roof" && fighter.Defence?.Name != "shieldBlock")
            {
                normal = V3.Normalize(V3.Add(new double[] { 0, 1, 0 }, V3.Scale(forward, t.Config.World.Shield.RoofTilt)));
                up = V3.Normalize(V3.Sub(forward, V3.Scale(normal, V3.Dot(forward, normal))));
            }
            double[] across = V3.Cross(up, normal);
            double[] centre = !string.IsNullOrEmpty(spec.Shape) ? V3.Add(hand, pool.Scale(normal, spec.Offset)) : V3.Add(pool.Lerp(elbow, hand, 0.55), pool.Scale(normal, spec.Offset));
            pool.Release(mark);
            return new ShieldDisc { Centre = centre, Normal = normal, Up = up, Across = across, Radius = Weapons.ShieldReach(spec), Spec = spec };
        }

        /// <summary>physics.js:2081 shieldDisc(fighter): the shield's disc now, off the forearm towards where he faces (a wall's or a roof's when locked so).</summary>
        public static ShieldDisc ShieldDisc(Tables t, Fighter fighter)
        {
            ShieldSpec spec = fighter.Shield.Spec;
            double[] elbow = SolverPending.Point(fighter.X, P.LElbow);
            double[] hand = SolverPending.Point(fighter.X, P.LHand);
            double[] forearm = V3.Normalize(V3.Sub(hand, elbow));
            double[] forward = Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw);
            double[] normal = V3.Sub(forward, V3.Scale(forearm, V3.Dot(forward, forearm)));
            normal = V3.Length(normal) > 1e-6 ? V3.Normalize(normal) : forward;
            // Upright (a shaped shield is held so), and across it: the frame it is drawn and struck in.
            double[] up = V3.Sub(new double[] { 0, 1, 0 }, V3.Scale(normal, normal[1]));
            up = V3.Length(up) > 1e-6 ? V3.Normalize(up) : new double[] { 0, 1, 0 };
            // Locked in a wall (a testudo's front): square to the front, upright.
            if (fighter.ShieldPose == "wall" && fighter.Defence?.Name != "shieldBlock")
            {
                normal = forward;
                up = new double[] { 0, 1, 0 };
            }
            // Raised as a roof (a testudo): facing up, leaning forward; its length runs forward.
            if (fighter.ShieldPose == "roof" && fighter.Defence?.Name != "shieldBlock")
            {
                normal = V3.Normalize(V3.Add(new double[] { 0, 1, 0 }, V3.Scale(forward, t.Config.World.Shield.RoofTilt)));
                up = V3.Normalize(V3.Sub(forward, V3.Scale(normal, V3.Dot(forward, normal))));
            }
            double[] across = V3.Cross(up, normal);
            // A shaped shield is gripped at its middle; a round one rides the forearm.
            double[] centre = !string.IsNullOrEmpty(spec.Shape) ? V3.Add(hand, V3.Scale(normal, spec.Offset)) : V3.Add(V3.Lerp(elbow, hand, 0.55), V3.Scale(normal, spec.Offset));
            return new ShieldDisc { Centre = centre, Normal = normal, Up = up, Across = across, Radius = Weapons.ShieldReach(spec), Spec = spec };
        }
    }
}
