using System;

namespace Hacs.Viewer
{
    /// <summary>
    /// The bones a lofted skirt hangs on (<see cref="LoftSkirts"/>), eight after the rig's 17: a panel before and a panel behind each leg, each from the hip
    /// to the knee and from the knee down (the cloth at a leg's flank rides the leg's own bones). Modelled armour's panels stand off the legs and are stopped by them (<see cref="KitBones"/>); lofted cloth lies close
    /// on them, so here each panel turns about the leg's own joint and is either <b>carried</b>, where its leg pushes out against it, and then goes exactly as the
    /// leg does with the cloth as close over it as it was cut, or <b>hangs</b> plumb. So a stride lifts the front of the skirt and leaves the back hanging
    /// behind the leg, and nothing of it folds in between the two. Angles are in the pelvis' axes: alpha forward, beta to the left, each from straight down.
    /// </summary>
    public sealed class SkirtBones
    {
        /// <summary>Left before, left behind, right before, right behind, each hip then knee.</summary>
        public const int Panels = 4, Count = Panels * 2;

        /// <summary>How far (rad) the cloth at the hips hangs or swings of itself from the pelvis' own line, either way: as far as a man on his hands and knees.</summary>
        public const double Swings = 1.35;
        /// <summary>How much of the other leg's push a panel takes: the cloth is one round both.</summary>
        public const double Other = 0.35;

        /// <summary>How much of the way a knee has pushed its cloth out the hem is drawn back in below it (the cloth is only so wide round), and at the most how steeply (rad).
        /// A little only: at 0.7 a robe on a man standing wide closed round his shins like a sack.</summary>
        public const double Drawn = 0.15, DrawnMost = 0.12;
        /// <summary>From this slope of both shins to this (rad from plumb), the cloth before them goes from standing out over the ground to lying along the shins: a man on both his knees.</summary>
        private const double KneelsAt = 0.9, KneelsFull = 1.3;

        private static readonly D3 Down = new D3(0, -1, 0);

        // each leg's joints and its hem's height, in the skin's bind pose, and its angles there
        private readonly D3[] _hip = new D3[2], _knee = new D3[2], _foot = new D3[2];
        private readonly double[] _alpha = new double[4], _beta = new double[4];
        private readonly double _thigh, _below;

        /// <summary>No skirt's: the wide legs' of long hakama (<see cref="LegCloth"/>), each on the bone of its own leg while he is up.</summary>
        public readonly bool Legs;
        public SkirtBones() { Legs = true; }

        /// <param name="frames">The bones the skin was lofted on.</param>
        /// <param name="hem">The hem's height.</param>
        public SkirtBones(BoneFrame[] frames, double hem)
        {
            for (int leg = 0; leg < 2; leg++)
            {
                BoneFrame thigh = frames[leg == 0 ? Rig.LThigh : Rig.RThigh], shin = frames[leg == 0 ? Rig.LShin : Rig.RShin];
                _hip[leg] = thigh.Origin;
                _knee[leg] = shin.Origin;
                _foot[leg] = shin.End;
                Angles(D3.Normalize(D3.Sub(shin.Origin, thigh.Origin)), D3.UnitX, D3.UnitY, new D3(0, 0, 1), out _alpha[leg * 2], out _beta[leg * 2]);
                Angles(D3.Normalize(D3.Sub(shin.End, shin.Origin)), D3.UnitX, D3.UnitY, new D3(0, 0, 1), out _alpha[leg * 2 + 1], out _beta[leg * 2 + 1]);
            }
            _thigh = D3.Length(D3.Sub(_knee[0], _hip[0]));
            _below = Math.Max(0, _knee[0].Y - hem);
        }

        private static void Angles(in D3 way, in D3 x, in D3 y, in D3 z, out double alpha, out double beta)
        {
            alpha = Math.Atan2(D3.Dot(way, x), -D3.Dot(way, y));
            beta = Math.Asin(Math.Max(-1, Math.Min(1, D3.Dot(way, z))));
        }

        private static D3 Way(double alpha, double beta, in D3 x, in D3 y, in D3 z)
        {
            double c = Math.Cos(beta);
            return D3.Add(D3.Scale(z, Math.Sin(beta)), D3.Add(D3.Scale(x, c * Math.Sin(alpha)), D3.Scale(y, -c * Math.Cos(alpha))));
        }

        /// <summary><paramref name="bone"/>'s map turned the least way that takes <paramref name="from"/> to <paramref name="to"/> (unit), the point <paramref name="joint"/> of the bind pose set at <paramref name="at"/>.</summary>
        private static Affine Swung(in Affine bone, in D3 from, in D3 to, in D3 joint, in D3 at)
        {
            Affine turned = bone;
            D3 axis = D3.Cross(from, to);
            double s = D3.Length(axis), c = D3.Dot(from, to);
            if (s > 1e-7) turned = Affine.Multiply(Affine.Turn(D3.Zero, D3.Scale(axis, 1 / s), Math.Atan2(s, c)), bone);
            turned.T = D3.Zero;
            turned.T = D3.Sub(at, turned.Vector(joint));
            return turned;
        }

        /// <summary>
        /// The skirt's bones of a posed man after the rig's 17 already in <paramref name="into"/>. <paramref name="swing"/> (of <see cref="Count"/>): sprung, the cloth swings on by
        /// <paramref name="dt"/> s; else it hangs where it would rest.
        /// </summary>
        public void Pose(BoneFrame[] frames, in KitAir air, KitSwing swing, double dt, Affine[] into)
        {
            if (Legs) { LegCloth.Pose(frames, into); return; }
            D3 x = frames[Rig.Pelvis].X, y = frames[Rig.Pelvis].Y, z = frames[Rig.Pelvis].Z;
            // how far his shins slope from plumb, by the more upright of them: on both his knees they lie along the ground
            double slope = Math.Min(Slope(into[Rig.LShin], 0), Slope(into[Rig.RShin], 1));
            bool still = swing.Fresh || !swing.Sprung || dt > KitBones.Gap;
            for (int leg = 0; leg < 2; leg++)
            {
                Affine thigh = into[leg == 0 ? Rig.LThigh : Rig.RThigh], shin = into[leg == 0 ? Rig.LShin : Rig.RShin];
                D3 hip = thigh.Point(_hip[leg]), knee = thigh.Point(_knee[leg]), foot = shin.Point(_foot[leg]), along = Unit(D3.Sub(knee, hip), Down), low = Unit(D3.Sub(foot, shin.Point(_knee[leg])), Down);
                Angles(along, x, y, z, out double alpha, out double beta);
                // (it hangs by an upright pelvis, or by a thigh that stands: on his hands and knees his hips lie level over plumb thighs)
                double hangs = KitBones.Upright(Math.Max(y.Y, -along.Y));
                Affine other = into[leg == 0 ? Rig.RThigh : Rig.LThigh];
                Angles(Unit(D3.Sub(other.Point(_knee[1 - leg]), other.Point(_hip[1 - leg])), Down), x, y, z, out double beside, out _);
                double side = leg == 0 ? 1 : -1;
                bool restart = still;
                D3 pull = KitBones.PullOn(air, swing, leg * 4, hip, dt, ref restart);
                Angles(Unit(pull, Down), x, y, z, out double plumb, out double aslant);
                plumb = Math.Max(-Swings, Math.Min(Swings, plumb * hangs));
                aslant = Math.Max(-Swings, Math.Min(Swings, aslant * hangs));
                for (int panel = 0; panel < 2; panel++)
                {
                    int at = leg * 4 + panel * 2;
                    double way = panel == 0 ? 1 : -1;
                    // the hips' cloth: hung, or out where its leg (or a share of the other) carries it
                    // (plumb, though his legs stood apart as it was cut: his leg holds it out from there, no further)
                    double goal = plumb + way * Math.Min(0, way * _alpha[leg * 2]), swungA = Moved(swing, at, 0, goal, _thigh, dt, restart);
                    double a = Outward(swungA, plumb + _alpha[leg * 2] + Other * (beside - _alpha[(1 - leg) * 2] - plumb), way);
                    a = Carried(a, alpha, way, ThighEase);
                    double swungB = Moved(swing, at, 1, aslant + side * Math.Min(0, side * _beta[leg * 2]), _thigh, dt, restart), b = Outward(swungB, beta, side);
                    // (down on the ground his cloth lies with his legs: nothing hangs, and from a knee drawn up it stood on like a tent)
                    a += (alpha - a) * (1 - hangs);
                    b += (beta - b) * (1 - hangs);
                    Settle(swing, at, a, b, swungA, swungB);
                    Affine upper = into[Rig.BoneCount + at] = Swung(thigh, along, Way(a, b, x, y, z), _hip[leg], hip);

                    // below the knee: from where that cloth's own knee has come to
                    D3 bend = upper.Point(_knee[leg]);
                    Angles(Unit(D3.Sub(foot, bend), Down), x, y, z, out double shinAlpha, out double shinBeta);
                    double length = Math.Max(0.1, _below);
                    // (and in again under a knee that has pushed it out: the hem is only so wide)
                    D3 across = D3.Sub(bend, hip);
                    double inA = Draw(way * D3.Dot(across, x) - Ahead(leg, way), length) * hangs, inB = Draw(side * D3.Dot(across, z) - Aside(leg), length) * hangs;
                    swungA = Moved(swing, at + 1, 0, Hang(pull, hangs, x, y) + way * (Math.Min(0, way * _alpha[leg * 2 + 1]) - inA), length, dt, restart);
                    swungB = Moved(swing, at + 1, 1, aslant + side * (Math.Min(0, side * _beta[leg * 2 + 1]) - inB), length, dt, restart);
                    a = Carried(swungA, shinAlpha, way, ShinEase);
                    b = Outward(swungB, shinBeta, side);
                    a += (shinAlpha - a) * (1 - hangs);
                    b += (shinBeta - b) * (1 - hangs);
                    if (hangs > 0.5 && !double.IsNegativeInfinity(air.GroundY))
                    {
                        double lies = way > 0 ? Math.Max(0, Math.Min(1, (slope - KneelsAt) / (KneelsFull - KneelsAt))) : 0;
                        double over = OverGround(a, b, bend, x, y, z, _below, air.GroundY + KitBones.GroundGap, way);
                        a = over == a ? a : over + (shinAlpha - over) * lies;
                    }
                    Settle(swing, at + 1, a, b, swungA, swungB);
                    into[Rig.BoneCount + at + 1] = Swung(shin, low, Way(a, b, x, y, z), _knee[leg], bend);
                }
            }
            swing.Fresh = false;
        }

        private double Slope(in Affine shin, int leg) => Math.Acos(Math.Max(-1, Math.Min(1, -Unit(D3.Sub(shin.Point(_foot[leg]), shin.Point(_knee[leg])), Down).Y)));

        /// <summary>How far before (or behind) his hip, and aside of it, the knee of a leg is as the cloth was cut (m).</summary>
        private double Ahead(int leg, double way) => Math.Max(0, way * (_knee[leg].X - _hip[leg].X));
        private double Aside(int leg) => Math.Max(0, (leg == 0 ? 1 : -1) * (_knee[leg].Z - _hip[leg].Z));

        /// <summary>The slope inward (rad) of the cloth under a knee that has pushed it <paramref name="far"/> m out.</summary>
        private static double Draw(double far, double length) => far <= 0 ? 0 : Math.Min(DrawnMost, Math.Atan(Drawn * far / length));

        /// <summary>Straight down the pull as the cloth from the knee takes it: all of it, however the hips lean.</summary>
        private static double Hang(in D3 pull, double hangs, in D3 x, in D3 y) => hangs * Math.Atan2(D3.Dot(pull, x), -D3.Dot(pull, y));

        private static double Outward(double a, double leg, double way) => way > 0 ? Math.Max(a, leg) : Math.Min(a, leg);

        /// <summary>How far (rad) past the thigh, and past the shin, the cloth stands that they hold out: as cut it lies closer on them than it bends.</summary>
        private const double ThighEase = 0.05, ShinEase = 0.16, EasedAt = 0.3;

        /// <summary>The angle of cloth that hangs at <paramref name="a"/> with a leg at <paramref name="leg"/>: its own, or out where the leg holds it, eased off it the further it is held.</summary>
        private static double Carried(double a, double leg, double way, double ease)
        {
            double held = way * (leg - a);
            return held <= 0 ? a : leg + way * ease * Math.Min(1, held / EasedAt);
        }

        private static double Moved(KitSwing swing, int bone, int line, double goal, double length, double dt, bool still)
        {
            if (still || !swing.Sprung) return goal;
            double angle = swing.Angle[bone * 2 + line];
            KitBones.Spring(ref angle, ref swing.Speed[bone * 2 + line], goal, length, dt);
            return angle;
        }

        /// <summary>The angles kept, and none of the cloth's own speed left where a leg holds it out from where it had swung.</summary>
        private static void Settle(KitSwing swing, int bone, double a, double b, double swungA, double swungB)
        {
            swing.Angle[bone * 2] = a;
            swing.Angle[bone * 2 + 1] = b;
            if (!swing.Sprung) return;
            if (swing.Fresh || (a - swungA) * swing.Speed[bone * 2] < 0) swing.Speed[bone * 2] = 0;
            if (swing.Fresh || (b - swungB) * swing.Speed[bone * 2 + 1] < 0) swing.Speed[bone * 2 + 1] = 0;
        }

        /// <summary>The angle, out from <paramref name="a"/> the panel's own way, at which the hem is over the ground.</summary>
        private static double OverGround(double a, double b, in D3 bend, in D3 x, in D3 y, in D3 z, double length, double ground, double way)
        {
            if (length < 1e-3 || bend.Y + length * Way(a, b, x, y, z).Y >= ground) return a;
            // (its height by alpha: c (x.y sin a - y.y cos a) + z.y sin b)
            double c = Math.Cos(b), flat = c * Math.Sqrt(x.Y * x.Y + y.Y * y.Y);
            if (flat < 1e-4) return a;
            double plumb = Math.Atan2(-x.Y, y.Y), want = (bend.Y - ground + length * z.Y * Math.Sin(b)) / (length * flat);
            return plumb + way * Math.Acos(Math.Max(-1, Math.Min(1, want)));
        }

        private static D3 Unit(in D3 v, in D3 otherwise)
        {
            double length = D3.Length(v);
            return length > 1e-9 ? D3.Scale(v, 1 / length) : otherwise;
        }
    }
}
