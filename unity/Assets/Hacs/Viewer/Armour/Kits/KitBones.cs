using System;
using System.Collections.Generic;
using System.IO;

namespace Hacs.Viewer
{
    /// <summary>
    /// A kit's own bones and the arithmetic that poses them, once each time a man is posed, from his rig's posed frames. A mix takes its share of the
    /// turn across its joint, rigid, so nothing it carries shrinks as a blended matrix does. A hinge falls by its weight and is stopped by the limbs: a limb is a
    /// one-sided limit on its angle, in closed form, so a hung piece is outside the limb whatever the pose; the spring of a man seen near adds
    /// outward of that, and a limb that strikes a piece is a moment before it (<see cref="Struck"/>).
    /// <list type="number">
    /// <item><b>Fall.</b> theta is the angle about the hinge's line, zero at rest, growing away from the body (<c>axis × rest</c>). It goes by how far the pull has
    /// turned from where it was in the bind pose (so a flared hem keeps its flare), the pull being down, less the hinge's own acceleration (sprung only, at most
    /// <see cref="MostPull"/> g), plus the wind; times <c>hang</c>, within <c>limit</c> each way. On a man lying down his pieces keep to their rest, a skirt's panels (<c>ground</c>) on the thigh each hangs over: they lie as his legs lie. Sprung,
    /// theta follows that on a damped spring.</item>
    /// <item><b>Slide.</b> Where a limb's sphere has the hinge's line itself inside it, the hinge first moves out along <c>axis × rest</c>, at most <c>slide</c>.</item>
    /// <item><b>Ground.</b> A tip under the ground is turned to the nearer angle at which it touches it.</item>
    /// <item><b>Stops</b>, last, so always outward of the rest. Across the hinge's line a sphere of radius R lies at (rho, phi) from
    /// it: the least angle that clears it is <c>phi + asin(R / rho)</c> along the piece, or where its foot alone touches, the angle at which it does. A capsule is
    /// cleared by its two ends, by where it passes the piece's edges, and by its side where the foot comes on it (<see cref="TipOn"/>). A limb the piece hangs along holds
    /// it out no further than the most turned of them has turned since the bind pose (and <see cref="Ease"/>): cloth on a leg lies as the leg lies. (Each segment by its own angle alone was thrown over by a
    /// runner's heel, the next one added its own to that, and let go at once where the knee came over its hinge.) Over the last
    /// <see cref="LetGo"/> of its radius past the tip or the edge the sphere's push fades out. None pushes past <c>pushed</c>.</item>
    /// </list>
    /// </summary>
    public sealed class KitBones
    {
        /// <summary>The spring: its rate a hanging rod's, sqrt(1.5 g / length), its damping, its step (s).</summary>
        public const double Gravity = 9.81, Rod = 1.5, Damping = 0.35, Step = 1.0 / 120;
        /// <summary>The most a hinge's own acceleration counts (g); a jump (m) or a gap in time (s) past which the springs start again.</summary>
        public const double MostPull = 2, Jump = 0.7, Gap = 0.25;
        /// <summary>Over how long (s) a hinge's speed is taken, so that its acceleration is the same however often he is drawn; and how long a piece a limb strikes takes to come up to
        /// its full speed (<see cref="SwingMost"/>).</summary>
        public const double Smooth = 1.0 / 30, Gather = 0.025;
        /// <summary>How upright the hips stand (the pelvis bone's rise) where his pieces hang freely, and where they no longer do.</summary>
        public const double HangsAt = 0.6, LiesAt = 0.25;
        /// <summary>How far over the ground a tip is held (m).</summary>
        public const double GroundGap = 0.006;
        /// <summary>The share of a sphere's radius past the piece's tip, or its edge, over which it lets the piece go.</summary>
        public const double LetGo = 0.25;
        /// <summary>How far round (rad) a limb can lift a piece: what lies further round is behind its hinge, on the body's side (the thigh, to the panel below the knee), and past
        /// <see cref="BehindFrom"/> its push fades out.</summary>
        public const double Behind = 155 * Math.PI / 180, BehindFrom = 135 * Math.PI / 180;

        /// <summary>How far (rad) from a piece's own way a limb may lie in the bind pose and be one it hangs along; how far past the limb's own turn such a limb can hold it out, all of it from
        /// <see cref="EasedAt"/> on: its flesh and cloth swell from the joint to the calf.</summary>
        public const double AlongMost = 50 * Math.PI / 180, Ease = 0.45, EasedAt = 0.3;

        private struct Sphere
        {
            public int Bone;
            public D3 At;
            public double R;
        }

        public readonly BoneFrame[] Bind;
        public readonly KitBone[] Bones;
        public readonly int Hinges;
        /// <summary>All the bones a man wearing this has: the rig's 17 and these.</summary>
        public int Count => Rig.BoneCount + Bones.Length;

        // each hinge's capsules (its two ends, indices into _spheres), the last sphere of them, and whether his horse stops it
        private readonly Sphere[] _spheres, _posed;
        private readonly int[][] _own;
        // how each of its capsules lies about its line in the bind pose (rad), a limb it hangs along (not a number: one across it, a shoulder under a neck curtain)
        private readonly double[][] _lies;
        private readonly int[] _last;
        private readonly bool[] _mounted;
        // a skirt's panels: on which of his thighs each lies when he is down (1 the left, 2 the right, 3 both), and all that hang from one
        private readonly int[] _over;
        private readonly bool[] _skirt;
        // from each hinge to the foot of all that hangs below it: they swing as one
        private readonly double[] _hangs;
        // a free hinge's first line across its rest, and how far it leans (by both its lines) in the bind pose
        private readonly D3[] _across;
        private readonly double[] _leans;

        /// <param name="bind">The bind frames of the body the bones are given on.</param>
        /// <param name="bones">In order: a parent, and a stop's bone, before what needs it. Their unit vectors are made so.</param>
        public KitBones(BoneFrame[] bind, KitBone[] bones, string name = "kit")
        {
            Bind = bind;
            Bones = bones;
            _own = new int[bones.Length][];
            _lies = new double[bones.Length][];
            _last = new int[bones.Length];
            _mounted = new bool[bones.Length];
            _over = new int[bones.Length];
            _skirt = new bool[bones.Length];
            _hangs = new double[bones.Length];
            _across = new D3[bones.Length];
            _leans = new double[bones.Length * 2];
            var spheres = new List<Sphere>();
            var own = new List<int>();
            for (int k = 0; k < bones.Length; k++)
            {
                KitBone bone = bones[k];
                InvalidDataException Wrong(string why) => new InvalidDataException(name + ": bone " + (Rig.BoneCount + k) + " '" + bone.Name + "': " + why);
                _own[k] = Array.Empty<int>();
                _last[k] = -1;
                if (!bone.Hinge)
                {
                    if (bone.A < 0 || bone.A >= Rig.BoneCount || bone.B < 0 || bone.B >= Rig.BoneCount) throw Wrong("a mix joins two of the rig's bones");
                    continue;
                }
                Hinges++;
                if (bone.Parent < 0 || bone.Parent >= Rig.BoneCount + k) throw Wrong("its parent must come before it");
                if (!(bone.Length > 1e-4)) throw Wrong("a hinge needs a length");
                if (!(D3.Length(bone.Rest) > 1e-6)) throw Wrong("a hinge needs its rest");
                bone.Rest = D3.Normalize(bone.Rest);
                if (bone.Free)
                {
                    _across[k] = D3.Normalize(D3.Cross(bone.Rest, Math.Abs(bone.Rest.Y) < 0.9 ? D3.UnitY : D3.UnitX));
                    Lean(bone.Rest, _across[k], D3.Cross(bone.Rest, _across[k]), Down, out _leans[k * 2], out _leans[k * 2 + 1]);
                    continue;
                }
                D3 axis = D3.Sub(bone.Axis, D3.Scale(bone.Rest, D3.Dot(bone.Axis, bone.Rest)));
                if (!(D3.Length(axis) > 0.5)) throw Wrong("its axis must be a unit vector across its rest");
                bone.Axis = D3.Normalize(axis);
                own.Clear();
                foreach (KitStop stop in bone.Stops)
                {
                    if (stop.Bone == KitStop.Mount) { _mounted[k] = true; continue; }
                    if (bone.Ground && bone.Parent == Rig.Pelvis) _over[k] |= stop.Bone == Rig.LThigh ? 1 : stop.Bone == Rig.RThigh ? 2 : 0;
                    if (stop.Bone < 0 || stop.Bone >= Rig.BoneCount + k) throw Wrong("a stop on a bone that does not come before it");
                    for (int end = 0; end < 2; end++)
                    {
                        Sphere sphere = EndOf(stop, end);
                        // (a skirt's panels share the legs, and two capsules of one leg their ends: each posed once)
                        int same = spheres.FindIndex(o => o.Bone == sphere.Bone && o.R == sphere.R && D3.Length(D3.Sub(o.At, sphere.At)) < 1e-9);
                        if (same < 0) { same = spheres.Count; spheres.Add(sphere); }
                        own.Add(same);
                        _last[k] = Math.Max(_last[k], same);
                    }
                }
                _own[k] = own.ToArray();
                _lies[k] = new double[own.Count / 2];
                for (int i = 0; i < _lies[k].Length; i++)
                    if (!LiesAlong(spheres[own[i * 2]].At, spheres[own[i * 2 + 1]].At, bone.Rest, D3.Cross(bone.Axis, bone.Rest), out _lies[k][i], out double beside) || beside < 0.5 || Math.Abs(_lies[k][i]) > AlongMost)
                        _lies[k][i] = double.NaN;
                _skirt[k] = _over[k] != 0 || bone.Parent >= Rig.BoneCount && _skirt[bone.Parent - Rig.BoneCount];
            }
            for (int k = bones.Length - 1; k >= 0; k--)
            {
                _hangs[k] += bones[k].Length;
                int on = bones[k].Parent - Rig.BoneCount;
                // (a lift and a turn about one line of a panel are one length of it)
                if (bones[k].Hinge && !bones[k].Free && on >= 0) _hangs[on] = Math.Max(_hangs[on], Math.Max(0, _hangs[k] + D3.Length(D3.Sub(bones[k].Joint, bones[on].Joint)) - bones[on].Length));
            }
            _spheres = spheres.ToArray();
            _posed = new Sphere[_spheres.Length];
        }

        private static Sphere EndOf(in KitStop stop, int end) => new Sphere { Bone = stop.Bone, At = end == 0 ? stop.A : stop.B, R = end == 0 ? stop.Ra : stop.Rb };

        /// <summary>The rig's 17 bones of a posed man carrying the kit's bind pose (fitted to <paramref name="wearer"/>), into the first of <paramref name="into"/>.</summary>
        public static void RigInto(KitWearer wearer, BoneFrame[] frames, Affine[] into)
        {
            for (int bone = 0; bone < Rig.BoneCount; bone++)
                into[bone] = Affine.Multiply(new Affine { X = frames[bone].X, Y = frames[bone].Y, Z = frames[bone].Z, T = frames[bone].Origin }, wearer.Inverses[bone]);
        }

        /// <summary>
        /// The kit's bones of a posed man, after the rig's 17 already in <paramref name="into"/> (<see cref="Count"/> long). Not for two threads at once (the stops are posed once a man).
        /// </summary>
        /// <param name="frames">His rig's frames as posed.</param>
        /// <param name="girth">Each rig bone's girth against the kit's body, for the stops on it (null: the same), and his size for the slides.</param>
        /// <param name="swing">His pieces: sprung, they move on by <paramref name="dt"/> s; else each is laid where it hangs.</param>
        /// <param name="hold">Keep each piece as it is (a crowd man past the frame's share of solves): his bones still follow him.</param>
        public void Pose(BoneFrame[] frames, double[] girth, double size, in KitAir air, KitSwing swing, double dt, bool hold, Affine[] into)
        {
            hold &= !swing.Fresh;
            bool fresh = swing.Fresh || !swing.Sprung || dt > Gap;
            double hangs = Upright(frames[Rig.Pelvis].Y.Y);
            int posed = 0;
            for (int k = 0, h = 0; k < Bones.Length; k++)
            {
                KitBone bone = Bones[k];
                if (!bone.Hinge)
                {
                    into[Rig.BoneCount + k] = Mix(bone, frames, into);
                    continue;
                }
                // (a stop may ride a kit bone before this one: the spheres lie in the order of the hinges that first need them)
                for (; !hold && posed <= _last[k]; posed++)
                {
                    _posed[posed].At = into[_spheres[posed].Bone].Point(_spheres[posed].At);
                    _posed[posed].R = _spheres[posed].R * (girth != null && _spheres[posed].Bone < Rig.BoneCount ? girth[_spheres[posed].Bone] : 1);
                }
                into[Rig.BoneCount + k] = bone.Free
                    ? Loose(k, h, into[bone.Parent], air, hangs, swing, dt, fresh, hold)
                    : Hung(k, h, _over[k] != 0 && hangs < 1 ? OnThighs(k, 1 - hangs, frames, into) : into[bone.Parent], air, hangs, size, swing, dt, fresh, hold);
                h++;
            }
            swing.Fresh = false;
        }

        /// <summary>How freely a man's pieces hang by how upright his hips are (<see cref="HangsAt"/>, <see cref="LiesAt"/>).</summary>
        internal static double Upright(double rise) => Math.Max(0, Math.Min(1, (rise - LiesAt) / (HangsAt - LiesAt)));

        /// <summary>
        /// The pelvis' map for a skirt's panel, turned by <paramref name="share"/> as the thigh under it is turned (between the two for one before both). His weight lies on his skirt then and
        /// his legs under it, and no fall about a hinge at the belt describes that: a leg drawn across, or hips on their side, left a panel standing in the air behind a dead man.
        /// </summary>
        private Affine OnThighs(int k, double share, BoneFrame[] frames, Affine[] into)
        {
            int thigh = _over[k] == 2 ? Rig.RThigh : Rig.LThigh;
            Affine at = into[Rig.Pelvis], turn = Affine.TurnOf(frames[thigh], Bind[thigh]);
            D3 pivot = Bind[thigh].Origin, held = into[thigh].Point(pivot);
            if (_over[k] == 3)
            {
                if (Affine.TurnBetween(turn, Affine.TurnOf(frames[Rig.RThigh], Bind[Rig.RThigh]), out D3 half, out double apart)) turn = Affine.Multiply(Affine.Turn(D3.Zero, half, apart * 0.5), turn);
                pivot = D3.Scale(D3.Add(pivot, Bind[Rig.RThigh].Origin), 0.5);
                held = D3.Scale(D3.Add(held, into[Rig.RThigh].Point(Bind[Rig.RThigh].Origin)), 0.5);
            }
            D3 was = at.Point(pivot);
            if (Affine.TurnBetween(Affine.TurnOf(frames[Rig.Pelvis], Bind[Rig.Pelvis]), turn, out D3 axis, out double angle)) at = Affine.Multiply(Affine.Turn(D3.Zero, axis, angle * share), at);
            at.T = D3.Zero;
            at.T = D3.Sub(D3.Add(was, D3.Scale(D3.Sub(held, was), share)), at.Vector(pivot));
            return at;
        }

        /// <summary>The first bone's map turned by the share about the joint, the joint kept on the second bone's (a shoulder moves on its chest).</summary>
        private Affine Mix(KitBone bone, BoneFrame[] frames, Affine[] into)
        {
            Affine a = Affine.TurnOf(frames[bone.A], Bind[bone.A]), b = Affine.TurnOf(frames[bone.B], Bind[bone.B]), at = into[bone.A];
            if (Affine.TurnBetween(a, b, out D3 axis, out double angle)) at = Affine.Multiply(Affine.Turn(D3.Zero, axis, angle * bone.Share), at);
            D3 pivot = Bind[bone.B].Origin;
            at.T = D3.Sub(into[bone.B].Point(pivot), at.Vector(pivot));
            return at;
        }

        /// <summary>The pull on a hinge (g's): down and the wind, less its own acceleration where it is sprung; <paramref name="still"/> set where it has jumped.</summary>
        internal static D3 PullOn(in KitAir air, KitSwing swing, int h, in D3 joint, double dt, ref bool still)
        {
            var pull = new D3(air.Wind.X, air.Wind.Y - 1, air.Wind.Z);
            if (!swing.Sprung || !(dt > 0 || still)) return pull;
            D3 moved = D3.Sub(joint, swing.At[h]), pace = new D3(double.NaN, 0, 0);
            still |= !(D3.Length(moved) <= Jump);
            if (!still)
            {
                // (his first step after a start has a speed and no acceleration yet)
                D3 was = swing.Pace[h];
                pace = D3.Scale(moved, 1 / dt);
                if (double.IsNaN(was.X)) was = pace;
                pace = D3.Add(was, D3.Scale(D3.Sub(pace, was), 1 - Math.Exp(-dt / Smooth)));
                D3 push = D3.Scale(D3.Sub(pace, was), 1 / (dt * Gravity));
                double most = D3.Length(push);
                pull = D3.Sub(pull, most > MostPull ? D3.Scale(push, MostPull / most) : push);
            }
            swing.At[h] = joint;
            swing.Pace[h] = pace;
            return pull;
        }

        private Affine Hung(int k, int h, in Affine parent, in KitAir air, double hangs, double size, KitSwing swing, double dt, bool still, bool hold)
        {
            KitBone bone = Bones[k];
            D3 joint = parent.Point(bone.Joint), line = parent.Vector(bone.Axis), axis = Unit(line, D3.UnitX);
            D3 reach = parent.Vector(D3.Scale(bone.Rest, bone.Length));
            reach = D3.Sub(reach, D3.Scale(axis, D3.Dot(reach, axis)));
            double length = Math.Max(1e-6, D3.Length(reach));
            D3 rest = D3.Scale(reach, 1 / length), outward = D3.Cross(axis, rest);
            if (!hold)
            {
                D3 pull = PullOn(air, swing, h, joint, dt, ref still);
                D3 plumb = parent.Vector(Down);
                double along = D3.Dot(pull, plumb), off = D3.Dot(pull, D3.Cross(axis, plumb)), fall = 0;
                if (along * along + off * off > 1e-12) fall = Math.Max(-bone.Limit, Math.Min(bone.Limit, bone.Hang * hangs * Math.Atan2(off, along)));

                double half = bone.HalfWidth * D3.Length(line);
                double slid = bone.Slide > 0 ? Math.Min(bone.Slide * size, SlideOf(k, joint, axis, rest, outward, half, air)) : 0;
                D3 at = D3.Add(joint, D3.Scale(outward, slid));
                double theta = fall, speed = 0;
                if (!still)
                {
                    theta = swing.Angle[h * 2];
                    speed = swing.Speed[h * 2];
                    Spring(ref theta, ref speed, fall, length * _hangs[k] / bone.Length, dt);
                    // (one lifted by a limb falls back freely from where it was left)
                    if (theta > bone.Limit && speed > 0) speed = 0;
                    if (theta < -bone.Limit) { theta = -bone.Limit; if (speed < 0) speed = 0; }
                }
                double held = theta;
                if (bone.Ground && !double.IsNegativeInfinity(air.GroundY)) held = OverGround(held, at, rest, outward, length, air.GroundY + GroundGap);
                held = Stopped(k, held, at, axis, rest, outward, length, half, air, out int by, out double limb);
                if (swing.Sprung) held = still || held <= theta ? Rested(swing, h, held) : Struck(swing, h, theta, held, length * _hangs[k] / bone.Length, by >= 0 && by == swing.By[h] ? Math.Abs(Math.IEEERemainder(limb - swing.Limb[h], 2 * Math.PI)) / dt : 0, dt);
                if (swing.Sprung)
                {
                    swing.By[h] = by;
                    swing.Limb[h] = limb;
                }
                if ((held > theta && speed < 0) || (held < theta && speed > 0)) speed = 0;
                swing.Angle[h * 2] = held;
                swing.Slid[h] = slid;
                if (swing.Sprung) swing.Speed[h * 2] = speed;
            }
            // (lying down it is as it was modelled over that thigh: OnThighs)
            double free = _skirt[k] ? hangs : 1;
            D3 shift = D3.Scale(outward, swing.Slid[h] * free);
            Affine moved = parent;
            moved.T = D3.Add(moved.T, shift);
            return Affine.Multiply(Affine.Turn(D3.Add(joint, shift), axis, swing.Angle[h * 2] * free), moved);
        }

        private static double Rested(KitSwing swing, int h, double held)
        {
            swing.Pushed[h] = 0;
            return held;
        }

        /// <summary>The fastest (rad/s) a piece moves of itself: swung down from level by its own weight. Struck by a limb it goes up no faster than that, or than the limb itself turns.</summary>
        internal static double SwingMost(double length) => Math.Sqrt(2 * Rod * Gravity / Math.Max(0.03, length));

        /// <summary>A piece struck by a limb, on its way from where it was to where it is clear (<paramref name="clear"/>): it gathers speed and never passes that place.</summary>
        private static double Struck(KitSwing swing, int h, double theta, double clear, double length, double turns, double dt)
        {
            double most = Math.Max(SwingMost(length), turns), speed = swing.Pushed[h], x = Math.Max(theta, swing.Angle[h * 2]), from = x;
            if (!(dt > 0)) return Math.Min(x, clear);
            if (x >= clear) return Rested(swing, h, clear);
            // (its speed grows evenly to the most: the way it makes in the time)
            double grows = most / Gather, full = Math.Min(dt, Math.Max(0, (most - speed) / grows));
            x += speed * full + grows * full * full / 2 + most * (dt - full);
            if (x > clear) x = clear;
            swing.Pushed[h] = Math.Min(Math.Min(most, speed + grows * full), (x - from) / dt * 2);
            return x;
        }

        /// <summary>
        /// A plume, a tassel: free about both lines across its rest, no stops. Its pull past a right angle from its rest (a plume that stands) weakens again
        /// to none straight against it, as a leaning rod's does, so it leans over the way it is tipped and never jumps from side to side.
        /// </summary>
        private Affine Loose(int k, int h, in Affine parent, in KitAir air, double hangs, KitSwing swing, double dt, bool still, bool hold)
        {
            KitBone bone = Bones[k];
            D3 joint = parent.Point(bone.Joint), reach = parent.Vector(bone.Rest), rest = Unit(reach, D3.UnitY);
            D3 across = parent.Vector(_across[k]);
            across = Unit(D3.Sub(across, D3.Scale(rest, D3.Dot(across, rest))), D3.Normalize(D3.Cross(rest, Math.Abs(rest.Y) < 0.9 ? D3.UnitY : D3.UnitX)));
            D3 beside = D3.Cross(rest, across);
            if (!hold)
            {
                D3 pull = PullOn(air, swing, h, joint, dt, ref still);
                Lean(rest, across, beside, pull, out double x, out double y);
                x = (x - _leans[k * 2]) * bone.Hang * hangs;
                y = (y - _leans[k * 2 + 1]) * bone.Hang * hangs;
                double far = Math.Sqrt(x * x + y * y), vx = 0, vy = 0;
                if (far > bone.Limit) { x *= bone.Limit / far; y *= bone.Limit / far; }
                if (!still)
                {
                    double goalX = x, goalY = y, length = bone.Length * D3.Length(reach);
                    x = swing.Angle[h * 2];
                    y = swing.Angle[h * 2 + 1];
                    vx = swing.Speed[h * 2];
                    vy = swing.Speed[h * 2 + 1];
                    Spring(ref x, ref vx, goalX, length, dt);
                    Spring(ref y, ref vy, goalY, length, dt);
                    far = Math.Sqrt(x * x + y * y);
                    if (far > bone.Limit)
                    {
                        x *= bone.Limit / far;
                        y *= bone.Limit / far;
                        vx = vy = 0;
                    }
                }
                swing.Angle[h * 2] = x;
                swing.Angle[h * 2 + 1] = y;
                if (swing.Sprung)
                {
                    swing.Speed[h * 2] = vx;
                    swing.Speed[h * 2 + 1] = vy;
                }
            }
            double p = swing.Angle[h * 2], q = swing.Angle[h * 2 + 1], angle = Math.Sqrt(p * p + q * q);
            if (angle < 1e-9) return parent;
            return Affine.Multiply(Affine.Turn(joint, D3.Scale(D3.Add(D3.Scale(across, p), D3.Scale(beside, q)), 1 / angle), angle), parent);
        }

        /// <summary>How far, by its two lines, the pull would turn a free piece: to it, but past a right angle from the rest less again, to none straight against it.</summary>
        private static void Lean(in D3 rest, in D3 across, in D3 beside, in D3 pull, out double x, out double y)
        {
            D3 tip = D3.Cross(rest, pull);
            double s = D3.Length(tip), from = Math.Atan2(s, D3.Dot(rest, pull)), lean = s > 1e-9 ? Math.Min(from, Math.PI - from) / s : 0;
            x = D3.Dot(tip, across) * lean;
            y = D3.Dot(tip, beside) * lean;
        }

        private static readonly D3 Down = new D3(0, -1, 0);

        internal static void Spring(ref double x, ref double speed, double goal, double length, double dt)
        {
            if (!(dt > 0)) return;
            double rate = Rod * Gravity / Math.Max(0.03, length), drag = 2 * Damping * Math.Sqrt(rate);
            int steps = Math.Max(1, (int)Math.Ceiling(dt / Step - 1e-9));
            double t = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                speed += (rate * (goal - x) - drag * speed) * t;
                x += speed * t;
            }
        }

        private static D3 Unit(in D3 v, in D3 otherwise)
        {
            double length = D3.Length(v);
            return length > 1e-9 ? D3.Scale(v, 1 / length) : otherwise;
        }

        private static double Ahead(double phi) => Math.Max(0, Math.Min(1, (Behind - phi) / (Behind - BehindFrom)));

        /// <summary>How much of a sphere beside the piece counts, its middle <paramref name="past"/> its edge (m).</summary>
        private static double Beside(double past, double radius) => Math.Max(0, Math.Min(1, 1 - past / (LetGo * radius)));

        private static Sphere Between(in Sphere a, in Sphere b, double t) => new Sphere { At = D3.Add(a.At, D3.Scale(D3.Sub(b.At, a.At), t)), R = a.R + (b.R - a.R) * t };

        private double SlideOf(int k, in D3 joint, in D3 axis, in D3 rest, in D3 outward, double half, in KitAir air)
        {
            double most = 0;
            int[] own = _own[k];
            for (int i = 0; i < own.Length; i += 2) most = Math.Max(most, SlideOff(_posed[own[i]], _posed[own[i + 1]], joint, axis, rest, outward, half));
            for (int m = 0; _mounted[k] && m < air.MountCount; m++) most = Math.Max(most, SlideOff(EndOf(air.Mounts[m], 0), EndOf(air.Mounts[m], 1), joint, axis, rest, outward, half));
            return most;
        }

        /// <summary>How far out the hinge must come to be clear of a capsule: of its ends, and of the place on it the hinge's line passes nearest.</summary>
        private static double SlideOff(in Sphere a, in Sphere b, in D3 joint, in D3 axis, in D3 rest, in D3 outward, double half)
        {
            double ax = D3.Dot(D3.Sub(a.At, joint), rest), ay = D3.Dot(D3.Sub(a.At, joint), outward), ux = D3.Dot(D3.Sub(b.At, a.At), rest), uy = D3.Dot(D3.Sub(b.At, a.At), outward), square = ux * ux + uy * uy;
            double near = square > 1e-12 ? Math.Max(0, Math.Min(1, -(ax * ux + ay * uy) / square)) : 0;
            return Math.Max(SlideOff(Between(a, b, near), joint, axis, rest, outward, half), Math.Max(SlideOff(a, joint, axis, rest, outward, half), SlideOff(b, joint, axis, rest, outward, half)));
        }

        private static double SlideOff(in Sphere s, in D3 joint, in D3 axis, in D3 rest, in D3 outward, double half)
        {
            D3 to = D3.Sub(s.At, joint);
            double x = D3.Dot(to, rest), y = D3.Dot(to, outward);
            if (x * x + y * y >= s.R * s.R) return 0;
            return Beside(Math.Abs(D3.Dot(to, axis)) - half, s.R) * (y + Math.Sqrt(s.R * s.R - x * x));
        }

        private double Stopped(int k, double free, in D3 joint, in D3 axis, in D3 rest, in D3 outward, double length, double half, in KitAir air, out int by, out double limb)
        {
            by = -1;
            limb = 0;
            double most = free, c = Math.Cos(free), s = Math.Sin(free), far = double.NegativeInfinity;
            int[] own = _own[k];
            // (as far as the most turned of the limbs it hangs along: the shin's upper end goes with the thigh)
            for (int i = 0; i < own.Length; i += 2)
            {
                if (double.IsNaN(_lies[k][i / 2])) continue;
                LiesAlong(_posed[own[i]].At, _posed[own[i + 1]].At, rest, outward, out double lies, out double beside);
                double turned = Math.IEEERemainder(lies - _lies[k][i / 2], 2 * Math.PI);
                // (one that points along the hinge's line has no turn about it)
                double at = (turned + Ease * Math.Max(0, Math.Min(1, turned / EasedAt))) * Math.Max(0, Math.Min(1, beside * 2));
                if (at <= far) continue;
                far = at;
                by = i;
                limb = turned;
            }
            for (int i = 0; i < own.Length; i += 2)
                Stop(_posed[own[i]], _posed[own[i + 1]], free, joint, axis, rest, outward, length, half, double.IsNaN(_lies[k][i / 2]) ? double.PositiveInfinity : far, ref most, ref c, ref s);
            for (int m = 0; _mounted[k] && m < air.MountCount; m++)
                Stop(EndOf(air.Mounts[m], 0), EndOf(air.Mounts[m], 1), free, joint, axis, rest, outward, length, half, double.PositiveInfinity, ref most, ref c, ref s);
            return Math.Min(Math.Max(free, Bones[k].Pushed), most);
        }

        /// <summary>The angle about a hinge's line at which a limb lies, from the piece's rest outward, and the share of its length across that line.</summary>
        private static bool LiesAlong(in D3 a, in D3 b, in D3 rest, in D3 outward, out double angle, out double beside)
        {
            D3 way = D3.Sub(b, a);
            double x = D3.Dot(way, rest), y = D3.Dot(way, outward), length = D3.Length(way);
            angle = x * x + y * y > 1e-18 ? Math.Atan2(y, x) : 0;
            beside = length > 1e-9 ? Math.Sqrt(x * x + y * y) / length : 0;
            return length > 1e-9;
        }

        /// <summary>One capsule's stop, no further than <paramref name="far"/>, over the most so far (<paramref name="c"/> and <paramref name="s"/> its cosine and sine).</summary>
        private static void Stop(in Sphere a, in Sphere b, double free, in D3 joint, in D3 axis, in D3 rest, in D3 outward, double length, double half, double far, ref double most, ref double c, ref double s)
        {
            // (a capsule whose ends are clear of the piece's flat on the body's side is clear of it whole, and is passed over: nearly all of them)
            if (Clear(a, joint, rest, outward, c, s) && Clear(b, joint, rest, outward, c, s)) return;
            bool along = !double.IsPositiveInfinity(far);
            double stop = Math.Max(TipOn(a, b, free, joint, axis, rest, outward, length, half), Math.Max(StopAt(a, free, joint, axis, rest, outward, length, half, along), StopAt(b, free, joint, axis, rest, outward, length, half, along)));
            double from = D3.Dot(D3.Sub(a.At, joint), axis), to = D3.Dot(D3.Sub(b.At, joint), axis);
            for (int edge = -1; edge <= 1; edge += 2)
                if ((from - edge * half) * (to - edge * half) < 0) stop = Math.Max(stop, StopAt(Between(a, b, (edge * half - from) / (to - from)), free, joint, axis, rest, outward, length, half, along));
            stop = Math.Min(stop, far);
            if (stop <= most) return;
            most = stop;
            c = Math.Cos(most);
            s = Math.Sin(most);
        }

        private static bool Clear(in Sphere o, in D3 joint, in D3 rest, in D3 outward, double c, double s)
        {
            D3 to = D3.Sub(o.At, joint);
            double x = D3.Dot(to, rest), y = D3.Dot(to, outward);
            return y * c - x * s < -o.R && !(y > 0 && x < 0);
        }

        /// <summary>
        /// The angle at which the foot of the piece comes clear of a capsule's side, between its ends: across the hinge's line the side is a straight one,
        /// q . m = k, and the foot, a length out at theta, leaves it at psi less the angle whose cosine is k / (length |m|), psi the way m points. (Spheres at places
        /// along the capsule, three as the kit's contract first had it, let the foot in between two of them: 19 mm on a thigh.)
        /// </summary>
        private static double TipOn(in Sphere a, in Sphere b, double free, in D3 joint, in D3 axis, in D3 rest, in D3 outward, double length, double half)
        {
            D3 to = D3.Sub(a.At, joint), along = D3.Sub(b.At, a.At);
            double ax = D3.Dot(to, rest), ay = D3.Dot(to, outward), ux = D3.Dot(along, rest), uy = D3.Dot(along, outward), l = Math.Sqrt(ux * ux + uy * uy);
            if (l < 1e-6) return free;
            double most = free, taper = (b.R - a.R) / (l * l);
            for (int side = -1; side <= 1; side += 2)
            {
                double mx = -uy / l * side - ux * taper, my = ux / l * side - uy * taper, size = Math.Sqrt(mx * mx + my * my), k = a.R + ax * mx + ay * my;
                if (Math.Abs(k) >= length * size) continue;
                double angle = Math.IEEERemainder(Math.Atan2(my, mx) - Math.Acos(k / (length * size)), 2 * Math.PI);
                if (angle <= most) continue;
                double t = ((length * Math.Cos(angle) - ax) * ux + (length * Math.Sin(angle) - ay) * uy) / (l * l);
                if (t <= 0 || t >= 1) continue;
                double share = Ahead(Math.Atan2(ay + t * uy, ax + t * ux)) * Beside(Math.Abs(D3.Dot(to, axis) + t * D3.Dot(along, axis)) - half, a.R + (b.R - a.R) * t);
                most = Math.Max(most, free + share * (angle - free));
            }
            return most;
        }

        private static double StopAt(in Sphere s, double free, in D3 joint, in D3 axis, in D3 rest, in D3 outward, double length, double half, bool along)
        {
            D3 to = D3.Sub(s.At, joint);
            double share = Beside(Math.Abs(D3.Dot(to, axis)) - half, s.R);
            if (share <= 0) return free;
            double x = D3.Dot(to, rest), y = D3.Dot(to, outward), square = x * x + y * y, rho = Math.Sqrt(square);
            share *= Math.Min(1, (length + s.R - rho) / (LetGo * s.R));
            if (share <= 0 || rho < 1e-6) return free;
            // (one that still has the hinge in it, from outside the piece, no turn clears: a limb it hangs along takes it as far as it may)
            if (rho < s.R && y > 0) return along ? free + share * (Math.PI - free) : free;
            double lean = square <= length * length + s.R * s.R
                ? Math.Asin(Math.Min(1, s.R / rho))
                : Math.Acos(Math.Max(-1, Math.Min(1, (square + length * length - s.R * s.R) / (2 * rho * length))));
            double phi = Math.Atan2(y, x), angle = Math.Min(Math.PI, phi + lean);
            share *= Ahead(phi);
            return angle > free ? free + share * (angle - free) : free;
        }

        /// <summary>
        /// The angle, nearest <paramref name="theta"/>, at which the tip is not under the ground: its depth below the joint is length × flat × cos(theta - plumb), plumb the
        /// angle at which the piece hangs straight down.
        /// </summary>
        private static double OverGround(double theta, in D3 joint, in D3 rest, in D3 outward, double length, double ground)
        {
            double c = Math.Cos(theta), s = Math.Sin(theta);
            if (joint.Y + length * (rest.Y * c + outward.Y * s) >= ground) return theta;
            double flat = Math.Sqrt(rest.Y * rest.Y + outward.Y * outward.Y);
            if (flat * length < 1e-4) return theta;
            double plumb = Math.Atan2(-outward.Y, -rest.Y), apart = Math.Acos(Math.Max(-1, Math.Min(1, (joint.Y - ground) / (flat * length))));
            double off = Math.IEEERemainder(theta - plumb, 2 * Math.PI);
            return theta - off + (off >= 0 ? apart : -apart);
        }
    }
}
