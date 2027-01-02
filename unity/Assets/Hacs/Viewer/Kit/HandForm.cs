using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// The hand and what is worn on it, as geometry: src/handform.js ported in the source's order of operations (slice G4-W3). One builder for
    /// every hand and every posture: a palm lofted from cross-sections, four fingers of three segments and a thumb of two swept along their
    /// joints, and what is worn laid on the same joints (gauntlet lames, tekko plates, mail). Modelled for a man <see cref="HandStature"/> tall,
    /// in the forearm's frame at the hand point (x the forearm's front, y along it, z across); the wearer's own size is the caller's scale.
    /// Pure numbers and no UnityEngine, so a console harness can link it. Vectors are double[3], as the JS's arrays are; the geometry is built
    /// once per posture and kept (the JS's own HAND_GEOMETRY cache), so nothing here runs per frame.
    /// </summary>
    public static class HandForm
    {
        public const double HandStature = 1.8;
        public const double HandLength = 0.109, HandBreadth = 0.44;
        private const double HandLong = HandLength * HandStature;

        private class Finger { public double[] Root, Bones; public double Half, Splay; }

        private static readonly Finger[] Fingers =
        {
            new Finger { Root = new[] { 0.455, 0.016, 0.142 }, Bones = new[] { 0.245, 0.143, 0.097 }, Half = 0.055, Splay = 0.07 },
            new Finger { Root = new[] { 0.446, 0.022, 0.038 }, Bones = new[] { 0.266, 0.17, 0.108 }, Half = 0.056, Splay = 0.015 },
            new Finger { Root = new[] { 0.418, 0.017, -0.066 }, Bones = new[] { 0.244, 0.165, 0.107 }, Half = 0.052, Splay = -0.045 },
            new Finger { Root = new[] { 0.38, 0.006, -0.164 }, Bones = new[] { 0.204, 0.117, 0.093 }, Half = 0.046, Splay = -0.11 },
        };
        private static readonly Finger Thumb = new Finger { Root = new[] { 0.105, -0.045, 0.118 }, Bones = new[] { 0.251, 0.196, 0.158 }, Half = 0.066 };

        private const double SectionBack = 0.84, SectionPad = 0.92, SectionCrease = 0.12;
        private static readonly double[] FingerLimits = { 1.5, 1.98, 1.3 };
        private static readonly double[] ThumbLimits = { 1.0, 1.35 };
        private const double GripWrist = 0.004;
        private const double SlantMost = 0.4;
        private const double WristSunk = 0.125, WristFar = 0.1, WristNear = 0.035;
        private const double PalmBackKnuckle = 0.056, PalmFaceKnuckle = 0.07, PalmThickWrist = 0.092, PalmWristHalf = 0.148, PalmWeb = 0.085;

        // ---- small maths, the JS's own (handform.js :50-72)

        private static double Clamp(double x, double low = 0, double high = 1) => Math.Min(high, Math.Max(low, x));
        private static double Lerp(double a, double b, double t) => a + (b - a) * t;
        private static double Ease(double a, double b, double x) { double t = Clamp((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        private static double Bump(double x) => JsMath.Exp(-x * x);
        private static double[] Add(double[] a, double[] b, double s = 1) => V(a[0] + b[0] * s, a[1] + b[1] * s, a[2] + b[2] * s);
        private static double[] Sub(double[] a, double[] b) => V(a[0] - b[0], a[1] - b[1], a[2] - b[2]);
        private static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        private static double[] Cross(double[] a, double[] b) => V(a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]);
        private static double[] Scaled(double[] a, double s) => V(a[0] * s, a[1] * s, a[2] * s);

        private static double[] Unit(double[] a)
        {
            double length = JsMath.Hypot(a[0], a[1], a[2]);
            if (length == 0 || double.IsNaN(length)) length = 1;
            return V(a[0] / length, a[1] / length, a[2] / length);
        }

        /// <summary>Math.sign: 0, -0 and NaN come back as they are.</summary>
        private static double Sign(double x) => x > 0 ? 1 : x < 0 ? -1 : x;

        /// <summary>Math.round: halves go up.</summary>
        internal static double Round(double x)
        {
            double f = Math.Floor(x);
            return x - f >= 0.5 ? f + 1 : f;
        }

        private static double[] Turn(double[] v, double[] axis, double angle)
        {
            double c = JsMath.Cos(angle), s = JsMath.Sin(angle);
            double[] cross = Cross(axis, v);
            double along = Dot(axis, v) * (1 - c);
            return V(v[0] * c + cross[0] * s + axis[0] * along, v[1] * c + cross[1] * s + axis[1] * along, v[2] * c + cross[2] * s + axis[2] * along);
        }

        // ---- sizes, chains, rings

        // (round 25: a girth's sizes made once: they are only read)
        private static readonly Dictionary<double, Sizes> SizesMade = new Dictionary<double, Sizes>();

        private sealed class Sizes
        {
            public double L, Girth, PalmHalf;
            public Finger[] Fingers;
            public Finger Thumb;
        }

        private static Sizes SizesOf(double girth)
        {
            lock (SizesMade)
            {
                if (SizesMade.TryGetValue(girth, out Sizes made)) return made;
                return SizesMade[girth] = MakeSizes(girth);
            }
        }

        private static Sizes MakeSizes(double girth)
        {
            double L = HandLong;
            var sizes = new Sizes { L = L, Girth = girth, Fingers = new Finger[4], PalmHalf = PalmFaceKnuckle * L * girth };
            for (int i = 0; i < 4; i++) sizes.Fingers[i] = Scale(Fingers[i], L, girth);
            sizes.Thumb = Scale(Thumb, L, girth);
            return sizes;
        }

        private static Finger Scale(Finger f, double L, double girth)
        {
            var o = new Finger { Root = new double[3], Bones = new double[3], Half = f.Half * L * girth, Splay = f.Splay };
            for (int k = 0; k < 3; k++) { o.Root[k] = f.Root[k] * L; o.Bones[k] = f.Bones[k] * L; }
            return o;
        }

        private sealed class Segment : IFresh
        {
            public double[] From, To, Fwd, Up, Side, Hinge, InFwd, InUp;
            public double Turn, Length;
            public void Fresh() { From = To = Fwd = Up = Side = Hinge = InFwd = InUp = null; Turn = Length = 0; }
        }

        /// <summary>handChain: a digit's joints for its angles (`bends` may be shorter than `bones`: a missing angle is 0).</summary>
        private static Segment[] Chain(double[] root, double[] frameFwd, double[] frameUp, double[] bones, double[] bends, int bendsFrom, double half)
        {
            double[] at = root, fwd = frameFwd, up = frameUp;
            double[] side = Cross(fwd, up);
            double depth = SectionCrease * SectionPad * half;
            Segment[] segments = KeptArray<Segment>.Take(bones.Length);
            for (int joint = 0; joint < bones.Length; joint++)
            {
                int b = joint - bendsFrom;
                double turn = bends != null && b >= 0 && b < bends.Length ? bends[b] : 0;
                double[] hinge = Add(at, up, -depth);
                double[] inFwd = fwd, inUp = up;
                fwd = Turn(fwd, side, -turn);
                up = Turn(up, side, -turn);
                double[] from = Add(hinge, up, depth);
                double[] to = Add(from, fwd, bones[joint]);
                Segment made = Kept<Segment>.Take();
                made.From = from; made.To = to; made.Fwd = fwd; made.Up = up; made.Side = side; made.Hinge = hinge; made.Turn = turn; made.InFwd = inFwd; made.InUp = inUp; made.Length = bones[joint];
                segments[joint] = made;
                at = to;
            }
            return segments;
        }

        private static void FingerFrame(Finger finger, double spread, out double[] fwd, out double[] up)
        {
            double angle = finger.Splay + spread;
            fwd = V(JsMath.Cos(angle), 0, JsMath.Sin(angle));
            up = V(0.0, 1, 0);
        }

        private static void ThumbFrame(double outer, double fore, double roll, out double[] fwd, out double[] up)
        {
            fwd = Unit(V(JsMath.Cos(outer) * JsMath.Cos(fore), -JsMath.Sin(fore), JsMath.Sin(outer) * JsMath.Cos(fore)));
            double[] wanted = V(0, JsMath.Sin(roll), JsMath.Cos(roll));
            up = Unit(Sub(wanted, Scaled(fwd, Dot(wanted, fwd))));
        }

        private static double LineGap(double[] a, double[] b, double[] point, double[] dir)
        {
            double[] Flat(double[] v) => Sub(v, new[] { dir[0] * Dot(v, dir), dir[1] * Dot(v, dir), dir[2] * Dot(v, dir) });
            double[] start = Flat(Sub(a, point));
            double[] run = Flat(Sub(b, a));
            double length = Dot(run, run);
            double t = length > 1e-12 ? Clamp(-Dot(start, run) / length) : 0;
            double[] m = Add(start, run, t);
            return JsMath.Hypot(m[0], m[1], m[2]);
        }

        private static double SegmentGap(double[] p, double[] a, double[] b)
        {
            double[] run = Sub(b, a);
            double length = Dot(run, run);
            double t = length > 1e-12 ? Clamp(Dot(Sub(p, a), run) / length) : 0;
            double[] m = Sub(p, Add(a, run, t));
            return JsMath.Hypot(m[0], m[1], m[2]);
        }

        // ---- postures

        private sealed class Posture
        {
            public bool Wrap;                // fingers: 'wrap'
            public double[][] FingerShares;  // else [first, last] per joint
            public double Spread;
            public double[] Thumb;
            public bool ThumbWrap;
            public double[] ThumbBend;
            public bool HoldPalm;
            public double Cup, Drop;
        }

        private static readonly Dictionary<string, Posture> Postures = new Dictionary<string, Posture>
        {
            ["fist"] = new Posture { Wrap = true, Spread = -0.02, Thumb = new[] { 0.4, 0.72, 0.05 }, ThumbWrap = true, Cup = 0.6 },
            ["grip"] = new Posture { Wrap = true, Spread = -0.02, Thumb = new[] { 0.42, 0.78, 0.05 }, ThumbWrap = true, HoldPalm = true, Cup = 0.7 },
            ["slant"] = new Posture { Wrap = true, Spread = 0.02, Thumb = new[] { 0.12, 0.72, 0.3 }, ThumbBend = new[] { 0.25, 0.2 }, HoldPalm = true, Cup = 0.6 },
            ["hook"] = new Posture { FingerShares = Shares(0.1, 0.5, 0.72, 0.85, 0.55, 0.6), Spread = -0.03, Thumb = new[] { 0.3, 0.5, 0.5 }, ThumbBend = new[] { 0.3, 0.4 }, Cup = 0.3 },
            ["rest"] = new Posture { FingerShares = Shares(0.22, 0.34, 0.3, 0.48, 0.22, 0.4), Spread = 0.03, Thumb = new[] { 0.38, 0.5, 0.6 }, ThumbBend = new[] { 0.2, 0.25 }, Cup = 0.35 },
            ["limp"] = new Posture { FingerShares = Shares(0.14, 0.26, 0.24, 0.4, 0.16, 0.3), Spread = 0.05, Thumb = new[] { 0.45, 0.38, 0.75 }, ThumbBend = new[] { 0.12, 0.2 }, Cup = 0.2, Drop = 0.3 },
            ["open"] = new Posture { FingerShares = Shares(0.06, 0.1, 0.06, 0.1, 0.04, 0.06), Spread = 0.11, Thumb = new[] { 0.55, 0.25, 0.9 }, ThumbBend = new[] { 0.05, 0.08 }, Cup = 0.1 },
        };

        private static double[][] Shares(params double[] v) => new[] { new[] { v[0], v[1] }, new[] { v[2], v[3] }, new[] { v[4], v[5] } };

        /// <summary>What a hand is asked to do (handview.js handHold's { hold, radius, slant }): a posture's name, what it holds and how it lies.</summary>
        public struct Hold
        {
            public string Name;
            /// <summary>The held thing's half thickness (m, at the builder's size); NaN: not given (0.015 for a closed hand).</summary>
            public double Radius;
            /// <summary>The handle's lean from square across the palm (rad); NaN: not given (0).</summary>
            public double Slant;

            public Hold(string name, double radius = double.NaN, double slant = double.NaN) { Name = name; Radius = radius; Slant = slant; }
        }

        /// <summary>A posture's joint angles (handform.js handPose's result): { fingers: 4 × [spread, knuckle, middle, end], thumb: [out, fore, roll, joint, end], cup, drop, lean, at }.</summary>
        public sealed class Pose
        {
            public double[][] Fingers;
            public double[] Thumb;
            public double Cup, Drop, Lean;
            public double[] At;
        }

        /// <summary>handform.js handPose. `heel`: the wrist behind the hand point; `face`: the knuckles' face ahead of it (m, at HandStature).</summary>
        public static Pose HandPose(Hold spec, double heel = 0.0637, double face = 0.042, double girth = 1)
        {
            Posture posture = Postures.TryGetValue(spec.Name ?? "", out Posture p) ? p : Postures["rest"];
            Sizes sizes = SizesOf(girth);
            double radius = posture.HoldPalm ? Math.Max(0.002, double.IsNaN(spec.Radius) ? 0.015 : spec.Radius) : 0;
            double slant = posture.HoldPalm ? Math.Min(SlantMost, double.IsNaN(spec.Slant) ? 0 : spec.Slant) : 0;
            double[] held = null;
            double[] heldDir = { JsMath.Sin(slant), 0, JsMath.Cos(slant) };
            if (posture.HoldPalm)
            {
                double deep = sizes.PalmHalf + radius;
                double reach = heel + GripWrist;
                held = new[] { Math.Sqrt(Math.Max(JsMath.Pow(0.03, 2), reach * reach - deep * deep)), -deep, 0 };
            }
            double palmFace = -(sizes.PalmHalf * 1.05);
            var fingers = new double[4][];
            for (int index = 0; index < 4; index++)
            {
                Finger finger = sizes.Fingers[index];
                double graded = index / 3.0;
                double spread = posture.Spread * (1.5 - index);
                double pad = SectionPad * finger.Half;
                FingerFrame(finger, spread, out double[] ffwd, out double[] fup);
                if (!posture.Wrap)
                {
                    var row = new double[4];
                    row[0] = spread;
                    for (int joint = 0; joint < 3; joint++) row[1 + joint] = Lerp(posture.FingerShares[joint][0], posture.FingerShares[joint][1], graded) * FingerLimits[joint];
                    fingers[index] = row;
                    continue;
                }
                var bends = new double[3];
                for (int joint = 0; joint < 3; joint++)
                {
                    double limit = FingerLimits[joint];
                    for (double bend = 0; bend <= limit; bend += 0.03)
                    {
                        bends[joint] = bend;
                        Segment segment = Chain(finger.Root, ffwd, fup, finger.Bones, bends, 0, finger.Half)[joint];
                        if (held != null && LineGap(segment.From, segment.To, held, heldDir) < radius + pad) break;
                        if (joint > 0 && segment.To[0] < finger.Root[0] - 0.2 * finger.Bones[0] && segment.To[1] + pad * 0.9 > palmFace) break;
                    }
                }
                fingers[index] = new[] { spread, bends[0], bends[1], bends[2] };
            }
            double outer = posture.Thumb[0], roll = posture.Thumb[2];
            double fore = posture.Thumb[1];
            if (held != null)
            {
                for (; fore < posture.Thumb[1] + 0.6; fore += 0.05)
                {
                    ThumbFrame(outer, fore, roll, out double[] tf, out double[] tu);
                    Segment bone = Chain(sizes.Thumb.Root, tf, tu, sizes.Thumb.Bones, new double[] { 0, 0, 0 }, 0, sizes.Thumb.Half)[0];
                    if (LineGap(Add(bone.From, bone.Fwd, bone.Length * 0.5), bone.To, held, heldDir) >= radius + 0.7 * sizes.Thumb.Half) break;
                }
            }
            double[] thumbBends;
            if (posture.ThumbWrap)
            {
                var chains = new Segment[3][];
                var halves = new double[3];
                for (int index = 0; index < 3; index++)
                {
                    Finger finger = sizes.Fingers[index];
                    double[] angles = fingers[index];
                    FingerFrame(finger, angles[0], out double[] f, out double[] u);
                    chains[index] = Chain(finger.Root, f, u, finger.Bones, new[] { angles[1], angles[2], angles[3] }, 0, finger.Half);
                    halves[index] = finger.Half;
                }
                double pad = SectionPad * sizes.Thumb.Half;
                ThumbFrame(outer, fore, roll, out double[] frameFwd, out double[] frameUp);
                var tb = new double[3];
                for (int joint = 1; joint < 3; joint++)
                {
                    double limit = ThumbLimits[joint - 1];
                    for (double bend = 0; bend <= limit; bend += 0.03)
                    {
                        tb[joint] = bend;
                        Segment segment = Chain(sizes.Thumb.Root, frameFwd, frameUp, sizes.Thumb.Bones, tb, 0, sizes.Thumb.Half)[joint];
                        if (held != null && LineGap(Add(segment.From, segment.Fwd, segment.Length * 0.5), segment.To, held, heldDir) < 0.85 * (radius + pad)) break;
                        bool met = false;
                        for (int s = 0; s < 2; s++)
                        {
                            double share = s == 0 ? 0.6 : 1;
                            double[] point = Add(segment.From, segment.Fwd, segment.Length * share);
                            for (int c = 0; c < 3; c++)
                                foreach (Segment other in chains[c])
                                    if (SegmentGap(point, other.From, other.To) < 0.82 * (SectionBack * halves[c] + pad)) met = true;
                        }
                        if (met) break;
                    }
                }
                thumbBends = new[] { tb[1], tb[2] };
            }
            else thumbBends = new[] { posture.ThumbBend[0] * ThumbLimits[0], posture.ThumbBend[1] * ThumbLimits[1] };
            var pose = new Pose { Fingers = fingers, Thumb = new[] { outer, fore, roll, thumbBends[0], thumbBends[1] }, Cup = posture.Cup, Drop = posture.Drop, Lean = 0, At = new[] { 0, -heel, 0 } };
            if (held != null)
            {
                pose.Lean = JsMath.Atan2(-held[1], held[0]);
                pose.At = new[] { 0, -JsMath.Hypot(held[0], held[1]), 0 };
            }
            else
            {
                bool isFist = spec.Name == "fist";
                Pose fist = isFist ? pose : HandPose(new Hold("fist"), heel, face, girth);
                pose.At = isFist ? new[] { 0, face - Reach(pose, sizes), 0 } : (double[])fist.At.Clone();
            }
            return pose;
        }

        private static double Reach(Pose pose, Sizes sizes)
        {
            double reach = 0;
            for (int index = 0; index < 4; index++)
            {
                Finger finger = sizes.Fingers[index];
                FingerFrame(finger, pose.Fingers[index][0], out double[] f, out double[] u);
                Digit rings = DigitRings(finger, f, u, new[] { pose.Fingers[index][1], pose.Fingers[index][2], pose.Fingers[index][3] }, 6, 2, false, 0, 0.3, false);
                foreach (Ring ring in rings)
                    if (ring.Points != null) foreach (double[] point in ring.Points) reach = Math.Max(reach, point[0]);
            }
            return reach;
        }

        /// <summary>Two postures' angles blended (`t` 0 to 1): handform.js handBlend.</summary>
        public static Pose HandBlend(Pose a, Pose b, double t)
        {
            var fingers = new double[a.Fingers.Length][];
            for (int i = 0; i < fingers.Length; i++)
            {
                fingers[i] = new double[a.Fingers[i].Length];
                for (int k = 0; k < fingers[i].Length; k++) fingers[i][k] = Lerp(a.Fingers[i][k], b.Fingers[i][k], t);
            }
            var thumb = new double[a.Thumb.Length];
            for (int k = 0; k < thumb.Length; k++) thumb[k] = Lerp(a.Thumb[k], b.Thumb[k], t);
            var at = new double[a.At.Length];
            for (int k = 0; k < at.Length; k++) at[k] = Lerp(a.At[k], b.At[k], t);
            return new Pose { Fingers = fingers, Thumb = thumb, Cup = Lerp(a.Cup, b.Cup, t), Drop = Lerp(a.Drop, b.Drop, t), Lean = Lerp(a.Lean, b.Lean, t), At = at };
        }

        // ---- a digit's rings

        /// <summary>A section of a digit: a ring of points, or (the tip) an apex. `At` is the section's point at a turn round it, `over` m outside its surface.</summary>
        private sealed class Ring : IFresh
        {
            public List<double[]> Points;   // null for an apex
            public double[] Apex;
            public double Along, Station;
            private double[] _centre, _up, _side;
            private double _wide, _back, _pad, _squash, _lift;

            public void Fresh() { Points = null; Apex = null; Along = Station = 0; _centre = _up = _side = null; _wide = _back = _pad = _squash = _lift = 0; }

            public static Ring Section(double[] centre, double[] up, double[] side, double wide, double back, double pad, double squash, double lift, double station, double along)
            {
                Ring r = Kept<Ring>.Take();
                r._centre = centre; r._up = up; r._side = side; r._wide = wide; r._back = back; r._pad = pad; r._squash = squash; r._lift = lift; r.Station = station; r.Along = along;
                return r;
            }

            private static double Rounded(double x) => Sign(x) * JsMath.Pow(Math.Abs(x), 0.82);

            public double[] At(double angle, double over = 0)
            {
                double c = JsMath.Cos(angle), s = JsMath.Sin(angle);
                double high = c > 0 ? (_back * _squash + over) * Rounded(c) : (_pad + over) * Rounded(c);
                // (round 24: one array, not two: the same sums in the same order as Add(Add(centre, up, h), side, w))
                double h = high + _lift, w = (_wide + over) * Rounded(s);
                return V(_centre[0] + _up[0] * h + _side[0] * w, _centre[1] + _up[1] * h + _side[1] * w, _centre[2] + _up[2] * h + _side[2] * w);
            }
        }

        // ---- (round 25) a hand's scratch: kept by each worker, reused by its next hand

        /// <summary>
        /// (round 25, the per-frame garbage) While a hand is built (<see cref="HandParts"/>, open from its start to its end), its small vectors, rows,
        /// rings, segments and lists come from this thread's kept ones, reused by the thread's next hand: none outlives the build (the meshes copy their
        /// numbers, the parts' arrays are <see cref="Rent{T}"/>'s). Closed (HandPose, a test's own calls), every one is new, as before. The numbers are
        /// made by the same operations in the same order: the goldens hold bit for bit.
        /// </summary>
        private static class Scratch
        {
            [ThreadStatic] private static int _gen, _count;
            /// <summary>The open build's number on this thread (0: closed).</summary>
            public static int Gen => _gen;
            public static void Open() { if (++_count == 0) _count = 1; _gen = _count; }
            public static void Close() => _gen = 0;
        }

        /// <summary>An object a kept one can be made fresh again (its initial values, as `new` gives them).</summary>
        private interface IFresh { void Fresh(); }

        private static class Kept<T> where T : class, IFresh, new()
        {
            [ThreadStatic] private static List<T> _kept;
            [ThreadStatic] private static int _used, _gen;
            public static T Take()
            {
                int gen = Scratch.Gen;
                if (gen == 0) return new T();
                if (_gen != gen) { _gen = gen; _used = 0; }
                List<T> kept = _kept ??= new List<T>();
                T item;
                if (_used == kept.Count) { item = new T(); kept.Add(item); }
                else { item = kept[_used]; item.Fresh(); }
                _used++;
                return item;
            }
        }

        private static class KeptList<T>
        {
            [ThreadStatic] private static List<List<T>> _kept;
            [ThreadStatic] private static int _used, _gen;
            public static List<T> Take()
            {
                int gen = Scratch.Gen;
                if (gen == 0) return new List<T>();
                if (_gen != gen) { _gen = gen; _used = 0; }
                List<List<T>> kept = _kept ??= new List<List<T>>();
                List<T> list;
                if (_used == kept.Count) { list = new List<T>(); kept.Add(list); }
                else { list = kept[_used]; list.Clear(); }
                _used++;
                return list;
            }
        }

        /// <summary>Arrays by length (zeroed, as `new T[n]` is), kept for lengths up to 512.</summary>
        private static class KeptArray<T>
        {
            private const int Longest = 512;
            [ThreadStatic] private static List<T[]>[] _kept;
            [ThreadStatic] private static int[] _used, _gen;
            public static T[] Take(int n)
            {
                int gen = Scratch.Gen;
                if (gen == 0 || n > Longest) return new T[n];
                if (_kept == null) { _kept = new List<T[]>[Longest + 1]; _used = new int[Longest + 1]; _gen = new int[Longest + 1]; }
                if (_gen[n] != gen) { _gen[n] = gen; _used[n] = 0; }
                List<T[]> kept = _kept[n] ??= new List<T[]>();
                T[] a;
                if (_used[n] == kept.Count) { a = new T[n]; kept.Add(a); }
                else { a = kept[_used[n]]; Array.Clear(a, 0, n); }
                _used[n]++;
                return a;
            }
        }

        private static double[] V(double x, double y, double z) { double[] v = KeptArray<double>.Take(3); v[0] = x; v[1] = y; v[2] = z; return v; }
        private static double[] V2(double x, double y) { double[] v = KeptArray<double>.Take(2); v[0] = x; v[1] = y; return v; }
        private static int[] Ints(int n) => KeptArray<int>.Take(n);
        private static int[] Int1(int x) { int[] v = KeptArray<int>.Take(1); v[0] = x; return v; }

        /// <summary>
        /// (round 25) The parts' arrays by exact length, shared by every thread: a hand's part arrays come back (<see cref="Recycle"/>) once its mesh
        /// has copied them, and a posture of the same hand reuses them. Every element is written by its maker.
        /// </summary>
        private static class Rented<T>
        {
            private const int Most = 24;
            private static readonly Dictionary<int, Stack<T[]>> Free = new Dictionary<int, Stack<T[]>>();
            public static T[] Take(int n)
            {
                lock (Free) if (Free.TryGetValue(n, out Stack<T[]> free) && free.Count > 0) return free.Pop();
                return new T[n];
            }
            public static void Give(T[] a)
            {
                if (a == null) return;
                lock (Free)
                {
                    if (!Free.TryGetValue(a.Length, out Stack<T[]> free)) Free[a.Length] = free = new Stack<T[]>();
                    if (free.Count < Most) free.Push(a);
                }
            }
        }

        private static T[] Rent<T>(int n) => Rented<T>.Take(n);

        /// <summary>(round 25) A hand's parts given back once they are copied (HandsFeetRenderer, after its accumulator): their arrays serve the next hand. Not to be read after.</summary>
        public static void Recycle(Parts parts)
        {
            if (parts == null) return;
            foreach (Part p in parts.List)
            {
                Rented<float>.Give(p.Positions); Rented<float>.Give(p.Normals); Rented<float>.Give(p.Uvs); Rented<int>.Give(p.Indices);
                p.Positions = p.Normals = p.Uvs = null; p.Indices = null;
            }
            parts.List.Clear();
        }

        private sealed class Digit : List<Ring>, IFresh
        {
            public Segment[] Segments;
            public void Fresh() { Clear(); Segments = null; }
        }

        private static Digit DigitRings(Finger digit, double[] frameFwd, double[] frameUp, double[] bends, int around, int fans, bool thumb, double grow, double bury, bool coarse)
        {
            double half = digit.Half;
            Segment[] segments = Chain(digit.Root, frameFwd, frameUp, digit.Bones, bends, thumb ? 1 : 0, half);
            Digit rings = Kept<Digit>.Take();
            int count = segments.Length;
            double Taper(double station) => Lerp(thumb ? 1.12 : 1.1, thumb ? 0.86 : 0.8, Clamp(station / count));
            void AddRing(double[] centre, double[] up, double[] side, double station, double swell = 0, double pinch = 0, double squash = 1, double shrink = 1, double lift = 0)
            {
                double wide = half * Taper(station) * shrink + grow;
                double back = SectionBack * half * Taper(station) * shrink * (1 + swell) + grow;
                double pad = SectionPad * half * Taper(station) * shrink * (1 - pinch) + grow;
                Ring ring = Ring.Section(centre, up, side, wide, back, pad, squash, lift, station, Clamp(station / count));
                ring.Points = KeptList<double[]>.Take();
                for (int k = 0; k <= around; k++) ring.Points.Add(ring.At(-Math.PI + (double)k / around * 2 * Math.PI));
                rings.Add(ring);
            }
            for (int index = 0; index < segments.Length; index++)
            {
                Segment segment = segments[index];
                double[] side = segment.Side;
                if (index == 0)
                {
                    if (!thumb) AddRing(Add(segment.From, segment.InFwd, -bury * segment.Length), segment.InUp, side, -0.25, shrink: 0.96);
                    else AddRing(Add(segment.From, segment.Fwd, -0.12 * segment.Length), segment.Up, side, -0.1, shrink: 1.5);
                }
                if (!(thumb && index == 0))
                {
                    double bent = JsMath.Sin(Math.Min(Math.PI / 2, Math.Abs(segment.Turn) / 1.2));
                    double knuckle = (index == 0 || (thumb && index == 1) ? 0.13 : 0.13) * bent + (index == 0 ? 0.04 : 0.07);
                    double depth = SectionCrease * SectionPad * half;
                    for (int k = 0; k <= fans; k++)
                    {
                        double share = (double)k / fans;
                        double[] up = Turn(segment.InUp, side, -segment.Turn * share);
                        double middle = JsMath.Sin(share * Math.PI);
                        AddRing(Add(segment.Hinge, up, depth), up, side, index + 0.02 * (share - 0.5), swell: knuckle * (0.55 + 0.45 * middle), pinch: (0.1 + 0.5 * bent) * middle);
                    }
                }
                bool last = index == count - 1;
                if (!last && coarse && !(thumb && index == 0)) continue;
                if (!last)
                {
                    double[] mid = Add(segment.From, segment.Fwd, segment.Length * 0.5);
                    if (thumb && index == 0) AddRing(mid, segment.Up, side, index + 0.5, pinch: -0.35, shrink: 1.3);
                    else AddRing(mid, segment.Up, side, index + 0.5, pinch: -0.06 - 0.1 * JsMath.Sin(Math.Min(Math.PI / 2, segments[index + 1].Turn)), swell: -0.06);
                }
                else
                {
                    double tip = half * Taper(count) * 0.95;
                    if (!coarse) AddRing(Add(segment.From, segment.Fwd, segment.Length * 0.42), segment.Up, side, index + 0.42, pinch: -0.1, swell: -0.08);
                    AddRing(Add(segment.From, segment.Fwd, segment.Length - tip * 0.95), segment.Up, side, index + 0.74, pinch: -0.04, squash: 0.82);
                    AddRing(Add(segment.From, segment.Fwd, segment.Length - tip * 0.4), segment.Up, side, index + 0.9, shrink: 0.8, squash: 0.72, lift: -0.06 * half);
                    if (!coarse) AddRing(Add(segment.From, segment.Fwd, segment.Length - tip * 0.08), segment.Up, side, index + 0.98, shrink: 0.42, squash: 0.7, lift: -0.1 * half);
                    Ring apex = Kept<Ring>.Take();
                    apex.Apex = Add(Add(segment.From, segment.Fwd, segment.Length + grow), segment.Up, -0.12 * half);
                    apex.Along = 1;
                    rings.Add(apex);
                }
            }
            rings.Segments = segments;
            return rings;
        }

        // ---- the sheet, the mesh

        /// <summary>Where each surface lies on the hand's sheet (handmaps.js draws it): [x0, x1] of its width.</summary>
        private static readonly double[] SheetBack = { 0, 0.375 }, SheetPalm = { 0.375, 0.75 }, SheetDigit = { 0.75, 1 };

        private sealed class HandMesh
        {
            public readonly List<double> Positions = new List<double>(), Uvs = new List<double>();
            public readonly List<int> Indices = new List<int>();

            // (round 24, the per-frame garbage: a worker's meshes kept for its next hand, their lists cleared, so a hand built grows none of them again)
            // (one pool for every worker, so a mesh grown by one serves the next hand whichever worker builds it)
            private static readonly Stack<HandMesh> Pool = new Stack<HandMesh>();
            public static HandMesh Take() { lock (Pool) return Pool.Count > 0 ? Pool.Pop() : new HandMesh(); }
            public void Give() { Positions.Clear(); Uvs.Clear(); Indices.Clear(); lock (Pool) Pool.Push(this); }

            public int Point(double[] point, double u, double v)
            {
                Positions.Add(point[0]); Positions.Add(point[1]); Positions.Add(point[2]);
                Uvs.Add(u); Uvs.Add(v);
                return Positions.Count / 3 - 1;
            }
        }

        private static void Skin(HandMesh mesh, List<int[]> rows)
        {
            for (int row = 0; row + 1 < rows.Count; row++)
            {
                int[] a = rows[row], b = rows[row + 1];
                if (a.Length == 1)
                {
                    for (int k = 0; k + 1 < b.Length; k++) { mesh.Indices.Add(a[0]); mesh.Indices.Add(b[k + 1]); mesh.Indices.Add(b[k]); }
                    continue;
                }
                if (b.Length == 1)
                {
                    for (int k = 0; k + 1 < a.Length; k++) { mesh.Indices.Add(a[k]); mesh.Indices.Add(a[k + 1]); mesh.Indices.Add(b[0]); }
                    continue;
                }
                for (int k = 0; k + 1 < a.Length; k++)
                {
                    mesh.Indices.Add(a[k]); mesh.Indices.Add(a[k + 1]); mesh.Indices.Add(b[k + 1]);
                    mesh.Indices.Add(a[k]); mesh.Indices.Add(b[k + 1]); mesh.Indices.Add(b[k]);
                }
            }
        }

        private static void DigitSkin(HandMesh mesh, Digit rings)
        {
            double x0 = SheetDigit[0], x1 = SheetDigit[1];
            List<int[]> rows = KeptList<int[]>.Take();
            foreach (Ring ring in rings)
            {
                double y = Lerp(0, 1, ring.Along);
                if (ring.Apex != null) { rows.Add(Int1(mesh.Point(ring.Apex, (x0 + x1) / 2, y))); continue; }
                int[] row = Ints(ring.Points.Count);
                for (int k = 0; k < row.Length; k++) row[k] = mesh.Point(ring.Points[k], Lerp(x0, x1, (double)k / (ring.Points.Count - 1)), y);
                rows.Add(row);
            }
            Skin(mesh, rows);
        }

        private static double KnuckleLine(Sizes sizes, double w)
        {
            // (round 25: the roots read where they are, not gathered into a new array a call)
            Finger[] fingers = sizes.Fingers;
            if (w >= fingers[0].Root[2]) return fingers[0].Root[0] - 0.25 * (w - fingers[0].Root[2]);
            for (int index = 0; index < 3; index++)
            {
                double[] here = fingers[index].Root, next = fingers[index + 1].Root;
                if (w >= next[2]) return Lerp(next[0], here[0], (w - next[2]) / (here[2] - next[2]));
            }
            return fingers[3].Root[0] - 0.35 * (fingers[3].Root[2] - w);
        }

        private static readonly double[] PalmStationsFull = { 0.0, 0.1, 0.22, 0.36, 0.5, 0.64, 0.78, 0.9, 1.0, 1.07, 1.13 };
        private static readonly double[] PalmStationsLow = { 0.0, 0.3, 0.65, 1.0, 1.12 };

        private static void PalmSpan(double inside, double L, out double middle, out double breadth)
        {
            double thumbEdge = Lerp(PalmWristHalf, Fingers[0].Root[2] + Fingers[0].Half * 1.12, Ease(0, 1, inside) * 0.55 + inside * 0.45) * L;
            double littleEdge = -Lerp(PalmWristHalf, -Fingers[3].Root[2] + Fingers[3].Half * 1.2, Ease(0, 0.9, inside) * 0.6 + inside * 0.4) * L;
            middle = (thumbEdge + littleEdge) / 2;
            breadth = (thumbEdge - littleEdge) / 2;
        }

        private static double PalmPower(double inside) => 2 / Lerp(2.2, 2.9, Ease(0, 0.6, inside));
        private static double SheetAcross(double share) => 0.04 + 0.92 * share;
        private static double SheetAlong(double s) => Lerp(0.02, 0.98, (s + 0.3) / 1.43);

        /// <summary>handform.js handSheetAt: where a place on the back of the hand or the palm lies on the sheet (0 to 1 each way): `s` from the wrist (0) to the knuckles (1), `w` across in hand lengths, to the thumb's side.</summary>
        public static (double X, double Y) SheetAt(bool palm, double s, double w)
        {
            double inside = Clamp(s);
            PalmSpan(inside, 1, out double middle, out double breadth);
            double across = Clamp((w - middle) / breadth, -1, 1), turn = Math.Asin(Sign(across) * JsMath.Pow(Math.Abs(across), 1 / PalmPower(inside)));
            double share = palm ? (Math.PI / 2 - turn) / Math.PI : (turn + Math.PI / 2) / Math.PI;
            double[] sheet = palm ? SheetPalm : SheetBack;
            return (Lerp(sheet[0], sheet[1], SheetAcross(share)), SheetAlong(s));
        }

        /// <summary>A knuckle's place across the hand (hand lengths; 0 the first finger's).</summary>
        public static double KnuckleAt(int finger) => Fingers[finger].Root[2];

        private static double[] PalmPoint(Sizes sizes, Pose pose, double s, double angle, double grow = 0)
        {
            double L = sizes.L;
            double inside = Clamp(s);
            double c = JsMath.Cos(angle), sn = JsMath.Sin(angle);
            double power = PalmPower(inside);
            double across = Sign(sn) * JsMath.Pow(Math.Abs(sn), power);
            double high = Sign(c) * JsMath.Pow(Math.Abs(c), power);
            PalmSpan(inside, L, out double middle, out double halfBreadth);
            double breadth = halfBreadth * (1 + (sizes.Girth - 1) * 0.5) + grow;
            double w = middle + breadth * across;
            double line = KnuckleLine(sizes, w);
            double bend = (((0 + pose.Fingers[0][1]) + pose.Fingers[1][1]) + pose.Fingers[2][1] + pose.Fingers[3][1]) / 4;
            double u = inside * line;
            double drop = 0;
            if (s > 1)
            {
                double past = (s - 1) / 0.13 * PalmWeb * L;
                u += past * JsMath.Cos(bend * 0.8);
                drop = past * JsMath.Sin(bend * 0.8);
            }
            double thick = Lerp(PalmThickWrist, high >= 0 ? PalmBackKnuckle : PalmFaceKnuckle, Ease(0, 0.75, inside)) * L * sizes.Girth * (s > 1 ? Lerp(1, 0.62, Clamp((s - 1) / 0.13)) : 1);
            double arch = 0.012 * L * inside * (1 - JsMath.Pow((w - 0.03 * L) / (0.2 * L), 2));
            double v;
            if (high >= 0) v = arch + (thick + grow) * high;
            else
            {
                double share = u / L;
                double side = w / L;
                double thenar = 0.05 * Bump((share - 0.2) / 0.15) * Bump((side - 0.1) / 0.085);
                double heel = 0.03 * Bump((share - 0.16) / 0.16) * Bump((side + 0.105) / 0.07);
                double pads = 0.018 * Bump((inside - 0.93) / 0.12);
                double hollow = 0.022 * Bump((share - 0.27) / 0.11) * Bump((side + 0.005) / 0.07);
                v = arch * 0.4 + (thick + grow + (thenar + heel + pads - hollow) * L * sizes.Girth) * high;
            }
            v -= pose.Cup * 0.05 * L * inside * (across < 0 ? across * across * 1.2 : across * across * 0.5) + drop;
            return V(u, v, w);
        }

        // ---- what is worn

        /// <summary>One thing laid on the hand (HAND_PIECES): its kind's own figures, defaults as the JS destructures them.</summary>
        internal sealed class Piece
        {
            public string Kind, Role = "metal";
            public double[][] Spans, ThumbSpans;
            public double From = 0.12, To = 1.02, Arc = 1.75, Lift = 0.0015, Lap = 0.0015, Swell0 = double.NaN, Swell1;
            public int[] Which = { 0, 1, 2, 3, 4 };
            public int Lames = 1;
            public double Lobes, Ridge, Gadlings, Cusps, Cusp, ThumbArc = double.NaN;
            public double[] Flutes;
            public bool Closed;
            public double[][] Profile;
            public double Point, FluteCount;
            /// <summary>A cuff's rolled lip: from which row of its profile it is drawn as the harness's border (role "edge"); 0: no border.</summary>
            public int LipFrom;
        }

        /// <summary>What a hand wears (HAND_WEAR): `Role` what the hand itself is drawn in, `Thick` over the skin, `Mitten`, `Pieces`, and each role's `Finish`.</summary>
        public sealed class Wear
        {
            public string Role;
            public double Thick;
            public bool Mitten;
            internal Piece[] Pieces = Array.Empty<Piece>();
            public KeyValuePair<string, double>[] Finish = Array.Empty<KeyValuePair<string, double>>();
        }

        private static readonly double[][] FingerSpans = { new[] { -0.011, 0.011 }, new[] { 0.009, 0.991 }, new[] { 0.989, 1.011 }, new[] { 1.009, 1.991 }, new[] { 1.989, 2.011 }, new[] { 2.009, 2.8 } };
        private static readonly double[][] ThumbSpans = { new[] { 0.45, 0.991 }, new[] { 0.989, 1.011 }, new[] { 1.009, 1.991 }, new[] { 1.989, 2.011 }, new[] { 2.009, 2.8 } };

        private static double[][] Pairs(params double[] v) { var o = new double[v.Length / 2][]; for (int i = 0; i < o.Length; i++) o[i] = new[] { v[i * 2], v[i * 2 + 1] }; return o; }
        private static KeyValuePair<string, double>[] Finishes(params object[] v) { var o = new KeyValuePair<string, double>[v.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = new KeyValuePair<string, double>((string)v[i * 2], Convert.ToDouble(v[i * 2 + 1])); return o; }

        private static Piece Cuff(string role, double[][] profile, double point = 0, double flutes = 0, int lip = 0) => new Piece { Kind = "cuff", Role = role, Profile = profile, Point = point, FluteCount = flutes, LipFrom = lip };

        /// <summary>HAND_WEAR, in the source's order.</summary>
        public static readonly Dictionary<string, Wear> HandWear = new Dictionary<string, Wear>
        {
            ["bare"] = new Wear { Role = "skin" },
            ["kid"] = new Wear { Role = "glove", Thick = 0.0008, Finish = Finishes("glove", 0.4), Pieces = new[] { Cuff("glove", Pairs(-0.004, 0.0012, 0.02, 0.0016, 0.045, 0.0024)) } },
            ["tactical"] = new Wear
            {
                Role = "glove", Thick = 0.002, Finish = Finishes("glove", 0.12, "guard", 0.35),
                Pieces = new[]
                {
                    new Piece { Kind = "backPlate", Role = "guard", From = 0.86, To = 1.06, Arc = 1.35, Lift = 0.0025, Ridge = 0.002 },
                    Cuff("glove", Pairs(-0.006, 0.003, 0.012, 0.0035, 0.04, 0.0045)),
                },
            },
            ["mma"] = new Wear
            {
                Role = "skin", Finish = Finishes("glove", 0.3),
                Pieces = new[]
                {
                    new Piece { Kind = "backPlate", Role = "glove", From = 0.0, To = 1.07, Arc = 1.95, Lift = 0.009, Ridge = 0.002 },
                    Cuff("glove", Pairs(-0.006, 0.004, 0.025, 0.0065, 0.07, 0.007)),
                },
            },
            ["proximity"] = new Wear { Role = "foil", Thick = 0.004, Pieces = new[] { Cuff("foil", Pairs(-0.008, 0.005, 0.02, 0.008, 0.07, 0.016, 0.12, 0.02)) } },
            ["steel"] = new Wear { Role = "metal", Thick = 0.0015 },
            ["tekko"] = new Wear
            {
                Role = "skin", Finish = Finishes("lacquer", 0.85, "cloth", 0),
                Pieces = new[]
                {
                    new Piece { Kind = "backPlate", Role = "cloth", From = 0.0, To = 0.97, Arc = 1.95, Lift = 0.0012 },
                    new Piece { Kind = "backPlate", Role = "lacquer", From = 0.1, To = 0.99, Arc = 1.5, Lift = 0.0028, Lobes = 0.15, Ridge = 0.0015 },
                    new Piece { Kind = "lames", Role = "lacquer", Which = new[] { 4 }, Spans = Pairs(0.45, 0.991), Arc = 1.5, Lift = 0.0026, Lap = 0 },
                    Cuff("cloth", Pairs(-0.004, 0.0015, 0.02, 0.002, 0.05, 0.003)),
                },
            },
            ["mailMitten"] = new Wear
            {
                Role = "mail", Thick = 0.003, Mitten = true,
                Pieces = new[]
                {
                    new Piece { Kind = "mittenLames", Role = "mail", Spans = Pairs(-0.3, 2.99), Lift = 0.001, Lap = 0, Closed = true },
                    Cuff("mail", Pairs(-0.006, 0.003, 0.02, 0.004, 0.06, 0.006)),
                },
            },
            ["hourglass"] = new Wear
            {
                Role = "leather", Thick = 0.0015, Finish = Finishes("leather", 0.15),
                Pieces = new[]
                {
                    Cuff("metal", Pairs(-0.034, 0.012, -0.012, 0.006, 0.01, 0.0035, 0.03, 0.009, 0.055, 0.021, 0.072, 0.031)),
                    new Piece { Kind = "backPlate", From = 0.26, To = 1.1, Arc = 1.7, Lift = 0.003, Ridge = 0.003 },
                    new Piece { Kind = "lames", Spans = FingerSpans, ThumbSpans = ThumbSpans, Arc = 1.7, Lift = 0.0012, Lap = 0.0016, Swell0 = 0, Swell1 = 0.002 },
                },
            },
            ["gothic"] = new Wear
            {
                Role = "leather", Thick = 0.0015, Finish = Finishes("leather", 0.15),
                Pieces = new[]
                {
                    Cuff("metal", Pairs(-0.032, 0.009, -0.012, 0.0055, 0.004, 0.0045, 0.04, 0.01, 0.08, 0.017, 0.106, 0.022, 0.11, 0.0255, 0.114, 0.022), 0.06, 12, 5),
                    new Piece { Kind = "backPlate", From = 0.06, To = 0.6, Arc = 1.7, Lift = 0.0032, Flutes = new[] { 5, 0.0014 } },
                    new Piece { Kind = "backPlate", From = 0.56, To = 0.9, Arc = 1.68, Lift = 0.0026, Lames = 3, Lap = 0.0012 },
                    new Piece { Kind = "backPlate", From = 0.86, To = 1.05, Arc = 1.62, Lift = 0.0036, Ridge = 0.0015, Gadlings = 0.0032, Cusps = 0.08 },
                    new Piece
                    {
                        Kind = "scales", Arc = 1.45, Cusp = 0.07, Lift = 0.0011, Lap = 0.0013,
                        Spans = Pairs(-0.2, 0.12, 0.06, 0.38, 0.32, 0.66, 0.6, 0.96, 0.88, 1.14, 1.08, 1.56, 1.5, 1.96, 1.88, 2.13, 2.07, 2.5, 2.44, 2.98),
                        ThumbSpans = Pairs(1.1, 1.34, 1.28, 1.58, 1.5, 1.96, 1.88, 2.13, 2.07, 2.5, 2.44, 2.98), ThumbArc = 0.85,
                    },
                },
            },
            ["mitten"] = new Wear
            {
                Role = "leather", Thick = 0.0015, Mitten = true, Finish = Finishes("leather", 0.15),
                Pieces = new[]
                {
                    Cuff("metal", Pairs(-0.032, 0.009, 0.0, 0.005, 0.04, 0.012, 0.07, 0.019, 0.095, 0.023)),
                    new Piece { Kind = "backPlate", From = 0.26, To = 1.08, Arc = 1.7, Lift = 0.003, Lames = 4, Ridge = 0.0025 },
                    new Piece { Kind = "mittenLames", Spans = Pairs(-0.02, 0.5, 0.5, 1.011, 0.989, 1.5, 1.5, 2.011, 1.989, 2.9), Lift = 0.0016, Lap = 0.002 },
                    new Piece { Kind = "lames", Which = new[] { 4 }, Spans = ThumbSpans, Arc = 1.7, Lift = 0.0012, Lap = 0.0016 },
                },
            },
        };

        private static readonly double[] HandPlain = { 0.19, 0.5 };

        private sealed class Context : IFresh
        {
            public void Fresh() { Sizes = null; Pose = null; Digits = null; Mesh = PlacedMesh = null; Low = false; Grow = Mirror = 0; Ring = null; }
            public Sizes Sizes;
            public Pose Pose;
            public List<Digit> Digits;
            public Func<string, HandMesh> Mesh, PlacedMesh;
            public bool Low;
            public double Grow, Mirror;
            public WristRing Ring;
        }

        private sealed class Section : IFresh
        {
            public double A, B, X, Z;
            public void Fresh() { A = B = X = Z = 0; }
            public static Section Of(double a, double b, double x = 0, double z = 0) { Section s = Kept<Section>.Take(); s.A = a; s.B = b; s.X = x; s.Z = z; return s; }
        }

        private sealed class WristRing : IFresh
        {
            public double Heel;
            public Section Far, Near;
            public bool Sleeved;
            public double A, B, X, Z;
            public double OuterA = double.NaN, OuterB = double.NaN;
            public void Fresh() { Heel = 0; Far = Near = null; Sleeved = false; A = B = X = Z = 0; OuterA = OuterB = double.NaN; }
        }

        private static double[] Between(double[] p, double[] q, double t) => V(Lerp(p[0], q[0], t), Lerp(p[1], q[1], t), Lerp(p[2], q[2], t));

        private static void Lames(Context ctx, Piece piece)
        {
            HandMesh outMesh = ctx.Mesh(piece.Role);
            int steps = ctx.Low ? 2 : 5;
            foreach (int index in piece.Which)
            {
                List<Ring> rings = KeptList<Ring>.Take();
                foreach (Ring r in ctx.Digits[index]) if (r.Apex == null) rings.Add(r);
                foreach (double[] span in index == 4 ? (piece.ThumbSpans ?? piece.Spans) : piece.Spans)
                {
                    double from = span[0], to = span[1];
                    List<Ring> run = KeptList<Ring>.Take();
                    foreach (Ring r in rings) if (r.Station >= from - 1e-6 && r.Station <= to + 1e-6) run.Add(r);
                    if (run.Count < 2) continue;
                    List<int[]> rows = KeptList<int[]>.Take();
                    for (int row = 0; row < run.Count; row++)
                    {
                        Ring ring = run[row];
                        double share = (double)row / (run.Count - 1);
                        double raised = !double.IsNaN(piece.Swell0) && Math.Abs(ring.Station - piece.Swell0) < 0.05 ? piece.Swell1 * JsMath.Sin(share * Math.PI) : 0;
                        double over = piece.Lift + piece.Lap * share + raised;
                        int[] points = Ints(steps + 1);
                        for (int k = 0; k <= steps; k++) points[k] = outMesh.Point(ring.At(-piece.Arc + (double)k / steps * 2 * piece.Arc, over), HandPlain[0], HandPlain[1]);
                        rows.Add(points);
                    }
                    Skin(outMesh, rows);
                }
            }
        }

        private static double[] DigitAt(List<Ring> rings, double station, double angle, double over)
        {
            // (round 25: FindIndex's first ring at or past the station, by a loop, not a lambda a call)
            int next = -1;
            for (int i = 0; i < rings.Count; i++) if (rings[i].Station >= station) { next = i; break; }
            if (next <= 0) return rings[next == 0 ? 0 : rings.Count - 1].At(angle, over);
            Ring a = rings[next - 1], b = rings[next];
            double t = (station - a.Station) / (b.Station - a.Station == 0 ? 1 : b.Station - a.Station);
            return Between(a.At(angle, over), b.At(angle, over), t);
        }

        private static void Scales(Context ctx, Piece piece)
        {
            HandMesh outMesh = ctx.Mesh(piece.Role);
            int steps = ctx.Low ? 2 : 6;
            double fingerArc = piece.Arc;
            foreach (int index in piece.Which)
            {
                List<Ring> rings = KeptList<Ring>.Take();
                foreach (Ring r in ctx.Digits[index]) if (r.Apex == null) rings.Add(r);
                double arc = index == 4 ? (double.IsNaN(piece.ThumbArc) ? fingerArc : piece.ThumbArc) : fingerArc;
                foreach (double[] span in index == 4 ? (piece.ThumbSpans ?? piece.Spans) : piece.Spans)
                {
                    double from = span[0], to = span[1];
                    List<double> stations = KeptList<double>.Take();
                    stations.Add(from);
                    foreach (Ring r in rings) if (r.Station > from + 0.02 && r.Station < to - 0.02) stations.Add(r.Station);
                    stations.Add(to);
                    List<int[]> rows = KeptList<int[]>.Take();
                    for (int row = 0; row < stations.Count; row++)
                    {
                        double station = stations[row];
                        double share = (station - from) / (to - from);
                        int[] points = Ints(steps + 1);
                        for (int k = 0; k <= steps; k++)
                        {
                            double angle = -arc + (double)k / steps * 2 * arc;
                            double over = piece.Lift + piece.Lap * share;
                            double[] point = DigitAt(rings, station, angle, over);
                            double pointed = row == stations.Count - 1 ? piece.Cusp * (1 - Math.Abs(angle) / arc) : 0;
                            double[] before = pointed != 0 ? DigitAt(rings, station - 0.04, angle, over) : point;
                            points[k] = outMesh.Point(Add(point, Sub(point, before), pointed / 0.04), HandPlain[0], HandPlain[1]);
                        }
                        rows.Add(points);
                    }
                    Skin(outMesh, rows);
                }
            }
        }

        private static readonly double[] MittenTurnsLow = { 1.7, 0.6 }, MittenTurns = { 2.0, 1.4, 0.7 };
        private static readonly int[] LittleFirst = { 3, 2, 1, 0 }, IndexFirst = { 0, 1, 2, 3 };

        private static void MittenLames(Context ctx, Piece piece)
        {
            HandMesh outMesh = ctx.Mesh(piece.Role);
            foreach (double[] span in piece.Spans)
            {
                double from = span[0], to = span[1];
                List<Ring>[] runs = KeptArray<List<Ring>>.Take(4);
                int count = int.MaxValue;
                for (int i = 0; i < 4; i++)
                {
                    runs[i] = KeptList<Ring>.Take();
                    foreach (Ring r in ctx.Digits[i]) if (r.Apex == null && r.Station >= from - 1e-6 && r.Station <= to + 1e-6) runs[i].Add(r);
                    count = Math.Min(count, runs[i].Count);
                }
                if (count < 2) continue;
                List<int[]> rows = KeptList<int[]>.Take();
                for (int row = 0; row < count; row++)
                {
                    double over = piece.Lift + piece.Lap * ((double)row / (count - 1));
                    double[] turns = ctx.Low ? MittenTurnsLow : MittenTurns;
                    List<int> points = KeptList<int>.Take();
                    foreach (double turn in turns) points.Add(outMesh.Point(runs[3][row].At(-turn, over), HandPlain[0], HandPlain[1]));
                    foreach (int index in LittleFirst) points.Add(outMesh.Point(runs[index][row].At(0, over + 0.0006), HandPlain[0], HandPlain[1]));
                    for (int t = turns.Length - 1; t >= 0; t--) points.Add(outMesh.Point(runs[0][row].At(turns[t], over), HandPlain[0], HandPlain[1]));
                    if (piece.Closed)
                    {
                        foreach (int index in IndexFirst) points.Add(outMesh.Point(runs[index][row].At(Math.PI, over), HandPlain[0], HandPlain[1]));
                        points.Add(outMesh.Point(runs[3][row].At(-turns[0], over), HandPlain[0], HandPlain[1]));
                    }
                    int[] made = Ints(points.Count);
                    points.CopyTo(made);
                    rows.Add(made);
                }
                Skin(outMesh, rows);
            }
        }

        private static void BackPlate(Context ctx, Piece piece)
        {
            HandMesh outMesh = ctx.Mesh(piece.Role);
            bool low = ctx.Low;
            int across = low ? 4 : piece.Lobes != 0 || piece.Cusps != 0 || piece.Gadlings != 0 ? 24 : piece.Flutes != null ? 20 : 10;
            int rowCount = low ? 2 : 4;
            double[] knuckles = KeptArray<double>.Take(4);
            for (int i = 0; i < 4; i++) knuckles[i] = Fingers[i].Root[2] * ctx.Sizes.L;
            double NearKnuckle(double w, double width)
            {
                double most = double.NegativeInfinity;
                foreach (double k in knuckles) most = Math.Max(most, Bump((w - k) / width));
                return most;
            }
            int lames = piece.Lames;
            for (int lame = 0; lame < lames; lame++)
            {
                double start = Lerp(piece.From, piece.To, (double)lame / lames);
                double end = Lerp(piece.From, piece.To, (double)(lame + 1) / lames) + (lame + 1 < lames ? 0.02 : 0);
                List<int[]> made = KeptList<int[]>.Take();
                for (int row = 0; row <= rowCount; row++)
                {
                    double share = (double)row / rowCount;
                    int[] points = Ints(across + 1);
                    for (int k = 0; k <= across; k++)
                    {
                        double angle = -piece.Arc + (double)k / across * 2 * piece.Arc;
                        double scallop = piece.Lobes != 0 && lame == lames - 1 ? piece.Lobes * share * (0.3 + 0.7 * JsMath.Pow(Math.Abs(JsMath.Sin((double)k / across * 4 * Math.PI)), 0.8)) : 0;
                        double w = piece.Cusps != 0 || piece.Gadlings != 0 ? PalmPoint(ctx.Sizes, ctx.Pose, 1, angle, ctx.Grow)[2] : 0;
                        double pointed = piece.Cusps != 0 && lame == lames - 1 ? piece.Cusps * share * NearKnuckle(w, 0.006) : 0;
                        double s = Math.Min(Lerp(start, end, share) + scallop + pointed, Math.Max(end, 1.12));
                        double raised = piece.Ridge * Bump((s - 0.99) / 0.07) * (Math.Abs(angle) < 1.3 ? 1 : 0.4) + piece.Gadlings * Bump((s - 0.99) / 0.06) * NearKnuckle(w, 0.0038);
                        double fluted = piece.Flutes != null ? piece.Flutes[1] * JsMath.Pow(Math.Max(0, JsMath.Cos(angle * piece.Flutes[0])), 2) * JsMath.Sin(share * Math.PI) : 0;
                        points[k] = outMesh.Point(PalmPoint(ctx.Sizes, ctx.Pose, s, angle, ctx.Grow + piece.Lift + piece.Lap * (lames > 1 ? share : 0) + raised + fluted), HandPlain[0], HandPlain[1]);
                    }
                    made.Add(points);
                }
                Skin(outMesh, made);
            }
        }

        private static void CuffPiece(Context ctx, Piece piece)
        {
            if (piece.LipFrom > 0)
            {
                CuffRows(ctx, piece, piece.Role, 0, piece.LipFrom);
                CuffRows(ctx, piece, "edge", piece.LipFrom, piece.Profile.Length - 1);
            }
            else CuffRows(ctx, piece, piece.Role, 0, piece.Profile.Length - 1);
        }

        private static void CuffRows(Context ctx, Piece piece, string role, int first, int last)
        {
            HandMesh outMesh = ctx.PlacedMesh(role);
            bool low = ctx.Low;
            double flutes = piece.FluteCount;
            int around = low ? 8 : flutes != 0 ? 32 : 18;
            WristRing ring = ctx.Ring;
            double mirror = ctx.Mirror;
            double[][] profile = piece.Profile;
            List<int[]> rows = KeptList<int[]>.Take();
            for (int row = first; row <= last; row++)
            {
                double behind = profile[row][0], outside = profile[row][1];
                int[] points = Ints(around + 1);
                for (int k = 0; k <= around; k++)
                {
                    double angle = (double)k / around * 2 * Math.PI;
                    double back = Math.Max(0, -JsMath.Cos(angle));
                    double fluted = flutes != 0 ? 0.0014 * JsMath.Cos(angle * flutes) * ((double)row / (profile.Length - 1)) : 0;
                    double share = (double)row / (profile.Length - 1);
                    double y = -ring.Heel - behind - piece.Point * back * back * share;
                    double wristA = PalmWristHalf * HandLong;
                    double wristB = PalmThickWrist * HandLong * 0.86;
                    double a = Math.Max(wristA + outside, Lerp(wristA, (double.IsNaN(ring.OuterA) ? wristA : ring.OuterA) + 0.003, share));
                    double b = Math.Max(wristB + outside, Lerp(wristB, (double.IsNaN(ring.OuterB) ? wristB : ring.OuterB) + 0.003, share));
                    points[k] = outMesh.Point(V(ring.X * (0.3 + 0.7 * share) + (a + fluted) * JsMath.Sin(angle), y, ring.Z * (0.3 + 0.7 * share) + (b + fluted) * JsMath.Cos(angle) * mirror), HandPlain[0], HandPlain[1]);
                }
                rows.Add(points);
            }
            if (mirror > 0) for (int r = 0; r < rows.Count; r++) Array.Reverse(rows[r]);
            Skin(outMesh, rows);
        }

        // ---- the parts of a hand

        /// <summary>The forearm's end a wrist runs out of (wristFit's result): each section's half breadths and middle, whether something is worn there, and `heel` (m, at HandStature).</summary>
        public sealed class WristFitResult
        {
            public double FarA, FarB, FarX, FarZ, NearA, NearB, NearX, NearZ;
            public bool Sleeved;
            public double OuterA, OuterB, Heel;

            /// <summary>
            /// A gauntlet's wrist over a modelled vambrace (the armour kits'), which ends 6 cm behind the wrist, 30 by 29 mm in half breadth and 13 mm off the arm's line: the cuff
            /// centred on it, its mouth wide of it.
            /// </summary>
            public static WristFitResult OverVambrace(double heel) =>
                new WristFitResult { FarA = 0.031, FarB = 0.027, FarX = -0.013, NearA = 0.027, NearB = 0.021, NearX = -0.013, Sleeved = true, OuterA = 0.052, OuterB = 0.050, Heel = heel };

            /// <summary>
            /// A bare wrist and the tekko's cuff inside a modelled kote (the armour kits'), whose sleeve ends 3 cm behind the wrist, drawn in to 31 mm in half breadth and 18 mm off the
            /// arm's line, and is half as wide again behind that: the cuff, no more than 30 mm, centred in its mouth and filling it.
            /// </summary>
            public static WristFitResult UnderKote(double heel) =>
                new WristFitResult { FarA = 0.031, FarB = 0.027, FarX = -0.015, NearA = 0.027, NearB = 0.021, NearX = -0.026, Sleeved = true, OuterA = 0.028, OuterB = 0.030, Heel = heel };

            /// <summary>The fit as wardrobe.js buildHand gives it to handParts: every number to 4 mm (`coarse`) and `heel` the builder's own.</summary>
            public WristFitResult Coarse(double heel)
            {
                double C(double v) => Round(v * 250) / 250;
                return new WristFitResult { FarA = C(FarA), FarB = C(FarB), FarX = C(FarX), FarZ = C(FarZ), NearA = C(NearA), NearB = C(NearB), NearX = C(NearX), NearZ = C(NearZ), Sleeved = Sleeved, OuterA = C(OuterA), OuterB = C(OuterB), Heel = heel };
            }
        }

        /// <summary>One part of a hand (or a foot): a role's points, normals, texture coordinates and triangles.</summary>
        public sealed class Part
        {
            public string Role;
            public float[] Positions, Normals, Uvs;
            public int[] Indices;
        }

        public sealed class Parts
        {
            public readonly List<Part> List = new List<Part>();
            public int Triangles;
            public Wear Worn;
        }

        /// <summary>(round 25, a test's switch) False: a hand built with every vector, row and ring new, as before the scratch, to compare with.</summary>
        public static bool ScratchOn = true;

        /// <summary>handform.js handParts: a hand in a posture, in the forearm's frame at the hand point, for a man HandStature tall.</summary>
        /// <param name="side">'l' or 'r'.</param>
        /// <param name="fit">The forearm's end the wrist runs into, as buildHand passes it (null: none).</param>
        /// <param name="cover">HAND_WEAR's name ('bare' where it names none).</param>
        public static Parts HandParts(Pose pose, char side, WristFitResult fit, bool low, double girth, string cover, double turn)
        {
            if (!ScratchOn) return BuildParts(pose, side, fit, low, girth, cover, turn);
            Scratch.Open();
            try { return BuildParts(pose, side, fit, low, girth, cover, turn); }
            finally { Scratch.Close(); }
        }

        private static readonly double[] WebSharesLow = { 0, 0.5, 1 }, WebShares = { 0, 0.33, 0.67, 1 };

        private static Parts BuildParts(Pose pose, char side, WristFitResult fit, bool low, double girth, string cover, double turn)
        {
            Sizes sizes = SizesOf(girth);
            Wear spec = HandWear.TryGetValue(cover ?? "bare", out Wear w) ? w : HandWear["bare"];
            double grow = spec.Thick;
            List<KeyValuePair<string, HandMesh>> meshes = KeptList<KeyValuePair<string, HandMesh>>.Take();
            HandMesh GetMesh(string role)
            {
                foreach (var kv in meshes) if (kv.Key == role) return kv.Value;
                var m = HandMesh.Take();
                meshes.Add(new KeyValuePair<string, HandMesh>(role, m));
                return m;
            }
            HandMesh skin = GetMesh(spec.Role);
            int around = low ? 4 : 10;
            int fans = low ? 1 : 3;
            List<Digit> digits = KeptList<Digit>.Take();
            double[][] fingerAngles = pose.Fingers;
            if (spec.Mitten)
            {
                fingerAngles = new double[pose.Fingers.Length][];
                for (int i = 0; i < fingerAngles.Length; i++) { double[] a = KeptArray<double>.Take(4); a[0] = pose.Fingers[i][0]; a[1] = pose.Fingers[1][1]; a[2] = pose.Fingers[1][2]; a[3] = pose.Fingers[1][3]; fingerAngles[i] = a; }
            }
            for (int index = 0; index < 4; index++)
            {
                Finger finger = sizes.Fingers[index];
                FingerFrame(finger, fingerAngles[index][0], out double[] f, out double[] u);
                Digit rings = DigitRings(finger, f, u, V(fingerAngles[index][1], fingerAngles[index][2], fingerAngles[index][3]), around, fans, false, grow, 0.3, low);
                digits.Add(rings);
                DigitSkin(skin, rings);
            }
            ThumbFrame(pose.Thumb[0], pose.Thumb[1], pose.Thumb[2], out double[] tf, out double[] tu);
            Digit thumbRings = DigitRings(sizes.Thumb, tf, tu, V2(pose.Thumb[3], pose.Thumb[4]), around, fans, true, grow, 0.3, low);
            digits.Add(thumbRings);
            DigitSkin(skin, thumbRings);
            // The palm, back and face as two skins meeting along its edges.
            double[] stations = low ? PalmStationsLow : PalmStationsFull;
            int half = low ? 4 : 8;
            List<int[]> palmBack = KeptList<int[]>.Take(), palmFace = KeptList<int[]>.Take();
            int palmStart = skin.Positions.Count / 3;
            for (int surface = 0; surface < 2; surface++)
            {
                double[] sheet = surface == 0 ? SheetBack : SheetPalm;
                double x0 = sheet[0], x1 = sheet[1];
                double from = surface == 0 ? -Math.PI / 2 : Math.PI / 2;
                List<int[]> rowsHere = surface == 0 ? palmBack : palmFace;
                List<double> ss = KeptList<double>.Take();
                ss.Add(-0.3); ss.Add(-0.2); ss.Add(-0.1);
                foreach (double station in stations) ss.Add(station);
                foreach (double s in ss)
                {
                    int[] row = Ints(half + 1);
                    for (int k = 0; k <= half; k++)
                    {
                        double angle = from + (double)k / half * Math.PI;
                        double[] point = PalmPoint(sizes, pose, Math.Max(0, s), angle, grow);
                        row[k] = skin.Point(point, Lerp(x0, x1, SheetAcross((double)k / half)), SheetAlong(s));
                    }
                    rowsHere.Add(row);
                }
                int[] end = rowsHere[rowsHere.Count - 1];
                double[] middle = PalmPoint(sizes, pose, stations[stations.Length - 1] + 0.02, surface == 0 ? 0 : Math.PI, grow);
                rowsHere.Add(Int1(skin.Point(V(middle[0], (skin.Positions[end[0] * 3 + 1] + skin.Positions[end[half] * 3 + 1]) / 2, middle[2]), (x0 + x1) / 2, 0.99)));
                Skin(skin, rowsHere);
            }
            int palmEnd = skin.Positions.Count / 3;
            // The web between the thumb and the first finger.
            {
                Segment bone = thumbRings.Segments[0];
                double[] onThumb = Add(bone.From, bone.Fwd, bone.Length * 0.82);
                double[] edge = PalmPoint(sizes, pose, 0.74, Math.PI / 2, grow);
                double[] onPalm = V(edge[0], edge[1] - 0.25 * sizes.PalmHalf, edge[2] - 0.006);
                double[] axis = Unit(Sub(onPalm, onThumb));
                double[] backV = Sub(sizes.Thumb.Root, onThumb);
                double[] near = Unit(Sub(backV, Scaled(axis, Dot(backV, axis))));
                double[] flat = Cross(axis, near);
                double wide = 0.012 + grow;
                int webAround = low ? 6 : 8;
                double x0 = SheetPalm[0], x1 = SheetPalm[1];
                double[] shares = low ? WebSharesLow : WebShares;
                List<int[]> rows = KeptList<int[]>.Take();
                double uvX = Lerp(x0, x1, 0.08), uvY = SheetAlong(0.5);
                // (handform.js :549-561 makes the rows' points first and the two ends' after them: `[end(onThumb), ...rows, end(onPalm)]`.)
                List<int[]> first = KeptList<int[]>.Take();
                foreach (double share in shares)
                {
                    double[] middle = Add(Add(onThumb, Sub(onPalm, onThumb), share), near, wide * (1.1 + 0.25 * JsMath.Sin(share * Math.PI)));
                    double thick = sizes.Thumb.Half * Lerp(0.75, 0.55, share) + grow;
                    int[] row = Ints(webAround + 1);
                    for (int k = 0; k <= webAround; k++)
                    {
                        double angle = (double)k / webAround * 2 * Math.PI;
                        row[k] = skin.Point(Add(Add(middle, near, wide * JsMath.Cos(angle)), flat, thick * JsMath.Sin(angle)), uvX, uvY);
                    }
                    first.Add(row);
                }
                int thumbEnd = skin.Point(onThumb, uvX, uvY);
                rows.Add(Int1(thumbEnd));
                rows.AddRange(first);
                rows.Add(Int1(skin.Point(onPalm, uvX, uvY)));
                Skin(skin, rows);
            }
            // What is worn over it.
            List<KeyValuePair<string, HandMesh>> placed = KeptList<KeyValuePair<string, HandMesh>>.Take();
            HandMesh GetPlaced(string role)
            {
                foreach (var kv in placed) if (kv.Key == role) return kv.Value;
                var m = HandMesh.Take();
                placed.Add(new KeyValuePair<string, HandMesh>(role, m));
                return m;
            }
            double mirror = side == 'l' ? 1 : -1;
            Context ctx = Kept<Context>.Take();
            ctx.Sizes = sizes; ctx.Pose = pose; ctx.Digits = digits; ctx.Mesh = GetMesh; ctx.PlacedMesh = GetPlaced; ctx.Low = low; ctx.Grow = grow; ctx.Mirror = mirror;
            double lean = pose.Lean - pose.Drop;
            double c = JsMath.Cos(lean), s2 = JsMath.Sin(lean);
            double turnC = JsMath.Cos(turn), turnS = JsMath.Sin(turn);
            double[] Turned(double x, double z) => V2(x * turnC + z * turnS, -x * turnS + z * turnC);
            // (round 24: Place's point into three numbers, not two arrays a point: the same sums as Turned(x, z) and Place had)
            void Place(double u, double v, double ww, out double px, out double py, out double pz)
            {
                double x = ww + pose.At[0], z = -(v * c + u * s2) * mirror + pose.At[2] * mirror;
                px = x * turnC + z * turnS;
                pz = -x * turnS + z * turnC;
                py = u * c - v * s2 + pose.At[1];
            }
            WristRing ring = Kept<WristRing>.Take();
            ring.Heel = -pose.At[1]; ring.Far = Section.Of(0.031, 0.027); ring.Near = Section.Of(0.027, 0.021); ring.Sleeved = false;
            if (fit != null)
            {
                ring.Far = Section.Of(fit.FarA, fit.FarB, fit.FarX, fit.FarZ);
                ring.Near = Section.Of(fit.NearA, fit.NearB, fit.NearX, fit.NearZ);
                ring.Sleeved = fit.Sleeved;
                ring.OuterA = fit.OuterA;
                ring.OuterB = fit.OuterB;
                ring.Heel = fit.Heel;
            }
            ring.A = ring.Near.A; ring.B = ring.Near.B; ring.X = ring.Near.X; ring.Z = ring.Near.Z;
            ctx.Ring = ring;
            foreach (Piece piece in spec.Pieces)
            {
                switch (piece.Kind)
                {
                    case "lames": Lames(ctx, piece); break;
                    case "scales": Scales(ctx, piece); break;
                    case "mittenLames": MittenLames(ctx, piece); break;
                    case "backPlate": BackPlate(ctx, piece); break;
                    case "cuff": CuffPiece(ctx, piece); break;
                    default: throw new ArgumentException("no hand piece " + piece.Kind);
                }
            }
            var result = new Parts { Worn = spec };
            foreach (var kv in meshes)
            {
                HandMesh made = kv.Value;
                float[] positions = Rent<float>(made.Positions.Count);
                for (int index = 0; index < positions.Length; index += 3)
                {
                    Place(made.Positions[index], made.Positions[index + 1], made.Positions[index + 2], out double px, out double py, out double pz);
                    positions[index] = (float)px; positions[index + 1] = (float)py; positions[index + 2] = (float)pz;
                }
                if (made == skin)
                {
                    int rowLength = half + 1;
                    Section own = Section.Of(PalmWristHalf * sizes.L * (1 + (girth - 1) * 0.5) + grow, PalmThickWrist * sizes.L * girth * 0.86 + grow);
                    double over = ring.Sleeved ? 0.9 : 1.05;
                    Section Mixed(Section first, Section second, double t) => Section.Of(Lerp(first.A, second.A, t), Lerp(first.B, second.B, t), Lerp(first.X, second.X, t), Lerp(first.Z, second.Z, t));
                    Section Fitted(Section section, double scale) => Section.Of(section.A * scale, section.B * scale, section.X, section.Z);
                    Section far;
                    if (ring.Sleeved)
                    {
                        far = Fitted(ring.Far, over);
                        far.A = Math.Min(own.A, ring.Far.A * over);
                        far.B = Math.Min(own.B, ring.Far.B * over);
                    }
                    else
                    {
                        far = Fitted(ring.Far, over);
                        far.A = Math.Max(own.A * 0.9, ring.Far.A * over);
                        far.B = Math.Max(own.B * 0.9, ring.Far.B * over);
                    }
                    var sections = new[]
                    {
                        (behind: WristSunk, shape: Fitted(far, 0.85), all: true, share: 1.0),
                        (behind: WristFar, shape: far, all: true, share: 1.0),
                        (behind: WristNear, shape: Mixed(far, Section.Of(own.A, own.B, ring.Near.X * 0.6, ring.Near.Z * 0.6), 0.6), all: true, share: 1.0),
                        (behind: 0.0, shape: Section.Of(own.A, own.B, ring.Near.X * 0.3, ring.Near.Z * 0.3), all: false, share: 0.5),
                        (behind: 0.0, shape: Section.Of(own.A, own.B, ring.Near.X * 0.1, ring.Near.Z * 0.1), all: false, share: 0.2),
                    };
                    for (int pass = 0; pass < 2; pass++)
                    {
                        int start = pass == 0 ? palmStart : palmStart + (palmEnd - palmStart) / 2;
                        double first = pass == 0 ? -Math.PI / 2 : Math.PI / 2;
                        for (int row = 0; row < sections.Length; row++)
                        {
                            var sec = sections[row];
                            for (int k = 0; k <= half; k++)
                            {
                                double angle = first + (double)k / half * Math.PI;
                                int at = (start + row * rowLength + k) * 3;
                                double[] face = Turned(JsMath.Sin(angle), -JsMath.Cos(angle) * mirror);
                                if (sec.all)
                                {
                                    positions[at] = (float)(sec.shape.X + sec.shape.A * face[0]);
                                    positions[at + 1] = (float)(-ring.Heel - sec.behind);
                                    positions[at + 2] = (float)(sec.shape.Z + sec.shape.B * face[1]);
                                }
                                else
                                {
                                    positions[at] = (float)(positions[at] + sec.shape.X * sec.share);
                                    positions[at + 2] = (float)(positions[at + 2] + sec.shape.Z * sec.share);
                                }
                            }
                        }
                    }
                }
                int[] indices = Rent<int>(made.Indices.Count);
                made.Indices.CopyTo(indices);
                if (mirror > 0) for (int index = 0; index < indices.Length; index += 3) { int t = indices[index + 1]; indices[index + 1] = indices[index + 2]; indices[index + 2] = t; }
                float[] uvs = Rent<float>(made.Uvs.Count);
                for (int i = 0; i < uvs.Length; i++) uvs[i] = (float)made.Uvs[i];
                result.List.Add(new Part { Role = kv.Key, Positions = positions, Uvs = uvs, Indices = indices, Normals = Normals(positions, indices) });
                result.Triangles += indices.Length / 3;
            }
            foreach (var kv in placed)
            {
                HandMesh made = kv.Value;
                float[] positions = Rent<float>(made.Positions.Count);
                for (int i = 0; i < positions.Length; i++) positions[i] = (float)made.Positions[i];
                float[] uvs = Rent<float>(made.Uvs.Count);
                for (int i = 0; i < uvs.Length; i++) uvs[i] = (float)made.Uvs[i];
                int[] indices = Rent<int>(made.Indices.Count);
                made.Indices.CopyTo(indices);
                var part = new Part { Role = kv.Key, Positions = positions, Uvs = uvs, Indices = indices, Normals = Normals(positions, indices) };
                int existing = -1;
                for (int i = 0; i < result.List.Count; i++) if (result.List[i].Role == kv.Key) { existing = i; break; }
                if (existing >= 0) result.List[existing] = Join(result.List[existing], part);
                else result.List.Add(part);
                result.Triangles += indices.Length / 3;
            }
            // (the meshes' lists back to this worker's pool: their arrays are made)
            foreach (var kv in meshes) kv.Value.Give();
            foreach (var kv in placed) kv.Value.Give();
            return result;
        }

        // (round 24, the per-frame garbage: a worker's scratch for the normals, kept for its next hand)
        [ThreadStatic] private static Dictionary<(long, long, long), int> _seen;
        [ThreadStatic] private static int[] _owner;
        [ThreadStatic] private static float[] _sums;

        /// <summary>handNormals: smooth normals, points at the same place sharing one (the sheet's seams and the palm's edges are not creases).</summary>
        private static float[] Normals(float[] positions, int[] indices)
        {
            int count = positions.Length / 3;
            if (_owner == null || _owner.Length < count) _owner = new int[Math.Max(count, 1024)];
            if (_sums == null || _sums.Length < positions.Length) _sums = new float[Math.Max(positions.Length, 3072)];
            int[] owner = _owner;
            float[] sums = _sums;
            Array.Clear(sums, 0, positions.Length);
            Dictionary<(long, long, long), int> seen = _seen ??= new Dictionary<(long, long, long), int>(1024);
            seen.Clear();
            for (int index = 0; index < count; index++)
            {
                var key = ((long)Round((double)positions[index * 3] * 2e4), (long)Round((double)positions[index * 3 + 1] * 2e4), (long)Round((double)positions[index * 3 + 2] * 2e4));
                if (!seen.TryGetValue(key, out int first)) seen[key] = first = index;
                owner[index] = first;
            }
            for (int index = 0; index < indices.Length; index += 3)
            {
                int a = indices[index] * 3, b = indices[index + 1] * 3, c = indices[index + 2] * 3;
                // (Cross(ab, ac), its terms as Cross has them)
                double ab0 = (double)positions[b] - positions[a], ab1 = (double)positions[b + 1] - positions[a + 1], ab2 = (double)positions[b + 2] - positions[a + 2];
                double ac0 = (double)positions[c] - positions[a], ac1 = (double)positions[c + 1] - positions[a + 1], ac2 = (double)positions[c + 2] - positions[a + 2];
                double n0 = ab1 * ac2 - ab2 * ac1, n1 = ab2 * ac0 - ab0 * ac2, n2 = ab0 * ac1 - ab1 * ac0;
                for (int k = 0; k < 3; k++)
                {
                    int at = owner[indices[index + k]] * 3;
                    sums[at] = (float)((double)sums[at] + n0);
                    sums[at + 1] = (float)((double)sums[at + 1] + n1);
                    sums[at + 2] = (float)((double)sums[at + 2] + n2);
                }
            }
            float[] normals = Rent<float>(positions.Length);
            for (int index = 0; index < count; index++)
            {
                int at = owner[index] * 3;
                double length = JsMath.Hypot(sums[at], sums[at + 1], sums[at + 2]);
                if (length == 0 || double.IsNaN(length)) length = 1;
                normals[index * 3] = (float)(sums[at] / length);
                normals[index * 3 + 1] = (float)(sums[at + 1] / length);
                normals[index * 3 + 2] = (float)(sums[at + 2] / length);
            }
            return normals;
        }

        private static Part Join(Part a, Part b)
        {
            int offset = a.Positions.Length / 3;
            int[] indices = Rent<int>(a.Indices.Length + b.Indices.Length);
            Array.Copy(a.Indices, indices, a.Indices.Length);
            for (int i = 0; i < b.Indices.Length; i++) indices[a.Indices.Length + i] = b.Indices[i] + offset;
            var joined = new Part { Role = a.Role, Positions = Cat(a.Positions, b.Positions), Uvs = Cat(a.Uvs, b.Uvs), Normals = Cat(a.Normals, b.Normals), Indices = indices };
            // (round 25: the two parts joined are no one else's: their arrays back to the pool)
            Rented<float>.Give(a.Positions); Rented<float>.Give(a.Uvs); Rented<float>.Give(a.Normals); Rented<int>.Give(a.Indices);
            Rented<float>.Give(b.Positions); Rented<float>.Give(b.Uvs); Rented<float>.Give(b.Normals); Rented<int>.Give(b.Indices);
            return joined;
        }

        private static float[] Cat(float[] a, float[] b) { float[] o = Rent<float>(a.Length + b.Length); Array.Copy(a, o, a.Length); Array.Copy(b, 0, o, a.Length, b.Length); return o; }

        // ---- the wrist

        private sealed class Box { public double LowX = double.PositiveInfinity, LowZ = double.PositiveInfinity, HighX = double.NegativeInfinity, HighZ = double.NegativeInfinity; public int Count, SkinCount; }

        /// <summary>
        /// handform.js wristFit: the forearm's end, for a hand to run out of, from the body's mesh as built (`positions`, `belongs(vertex)`: whether a
        /// point is the forearm's, `isSkin(vertex)`: whether it is bare skin), its sections `far` and `near` behind the wrist (`heel` m behind the hand
        /// point `at`, in the forearm's bind `frame`). Null where the mesh has nothing there.
        /// </summary>
        public static WristFitResult WristFit(float[] positions, in BoneFrame frame, D3 at, double heel, double scale, Func<int, bool> belongs, Func<int, bool> isSkin)
        {
            var far = new Box();
            var near = new Box();
            double[] fy = { frame.Y.X, frame.Y.Y, frame.Y.Z }, fx = { frame.X.X, frame.X.Y, frame.X.Z }, fz = { frame.Z.X, frame.Z.Y, frame.Z.Z };
            for (int vertex = 0; vertex < positions.Length / 3; vertex++)
            {
                if (belongs != null && !belongs(vertex)) continue;
                double[] d = { positions[vertex * 3] - at.X, positions[vertex * 3 + 1] - at.Y, positions[vertex * 3 + 2] - at.Z };
                double behind = -(Dot(d, fy) + heel) / scale;
                Box into = behind > WristFar - 0.03 && behind < WristFar + 0.03 ? far : behind > -0.005 && behind < WristFar - 0.03 ? near : null;
                if (into == null) continue;
                double x = Dot(d, fx) / scale;
                double z = Dot(d, fz) / scale;
                if (JsMath.Hypot(x, z) > 0.1) continue;
                into.LowX = Math.Min(into.LowX, x); into.LowZ = Math.Min(into.LowZ, z);
                into.HighX = Math.Max(into.HighX, x); into.HighZ = Math.Max(into.HighZ, z);
                into.Count++;
                if (isSkin == null || isSkin(vertex)) into.SkinCount++;
            }
            if (far.Count < 4 || near.Count < 4) return null;
            return new WristFitResult
            {
                FarA = (far.HighX - far.LowX) / 2, FarB = (far.HighZ - far.LowZ) / 2, FarX = (far.HighX + far.LowX) / 2, FarZ = (far.HighZ + far.LowZ) / 2,
                NearA = (near.HighX - near.LowX) / 2, NearB = (near.HighZ - near.LowZ) / 2, NearX = (near.HighX + near.LowX) / 2, NearZ = (near.HighZ + near.LowZ) / 2,
                Sleeved = far.SkinCount < far.Count,
                OuterA = (near.HighX - near.LowX) / 2, OuterB = (near.HighZ - near.LowZ) / 2,
                Heel = heel / scale,
            };
        }
    }
}
