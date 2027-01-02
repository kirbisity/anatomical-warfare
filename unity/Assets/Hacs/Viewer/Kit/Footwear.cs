using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// The foot and what is worn on it, as geometry: src/footwear.js ported in the source's order of operations (slice G4-W3). One builder for every
    /// kind: a foot-shaped last lofted from cross-sections (heel cup, waist, ball, toe box), a sole, and what is laid on them (lames, laces, ropes,
    /// studs). Modelled for a man <see cref="FootStature"/> tall, in the foot bone's frame (x up from the sole, y along the foot to the toes, z across);
    /// the wearer's own size is the caller's scale. No UnityEngine, so a console harness can link it. Built once per kind, design, side and fit and kept.
    /// </summary>
    public static class Footwear
    {
        public const double FootStature = 1.8;
        public const double FootLength = 0.15, FootBallBreadth = 0.38, FootAnkle = 0.039, FootAnkleAt = 0.24;

        private const double FootLong = FootLength * FootStature;
        private const double FootRise = FootAnkle * FootStature;
        private const double HeelU = -FootAnkleAt * FootLong;
        private const double ToeU = HeelU + FootLong;
        private const double BallU = HeelU + 0.68 * FootLong;
        private const double HalfBall = FootBallBreadth * FootLong / 2;
        private const double Crease = 0.02;
        private const double InstepSlope = 0.5;
        private static readonly double[] BallTop = { 0.04, 0.14 };
        private const double Slant = 0.22;
        private const double HeelRound = 0.034;
        private const double AnkleOver = 0.0015;
        private const double Stub = 0.012;
        private const double BreadthPower = 0.6, BreadthLeast = 0.92, BreadthMost = 1.3;
        private const double HeelBendShare = 1.5, HeelBendMost = 0.6;

        /// <summary>The shank's end a foot meets (footwear.js ankleFit's result): the rim's height over the joint, its front and back, its half breadths (m, at FootStature).</summary>
        public struct Fit
        {
            public double V, Front, Back, Inner, Outer;
        }

        /// <summary>The shank's end where no body was measured (ANKLE_FIT).</summary>
        public static readonly Fit AnkleFitDefault = new Fit { V = 0.012, Front = 0.031, Back = -0.041, Inner = 0.03, Outer = 0.03 };

        private static double Clamp(double x) => Math.Min(1, Math.Max(0, x));
        private static double Lerp(double a, double b, double t) => a + (b - a) * t;
        private static double Ease(double a, double b, double x) { double t = Clamp((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        private static double Sign(double x) => x > 0 ? 1 : x < 0 ? -1 : x;
        private static double Pow(double x, double e) => Sign(x) * JsMath.Pow(Math.Abs(x), e);

        private static double Keyed(double[][] keys, double x)
        {
            if (x <= keys[0][0]) return keys[0][1];
            for (int index = 1; index < keys.Length; index++)
                if (x <= keys[index][0]) return Lerp(keys[index - 1][1], keys[index][1], Ease(keys[index - 1][0], keys[index][0], x));
            return keys[keys.Length - 1][1];
        }

        private static double[] Spline(double[][] points, double t)
        {
            double at = Clamp(t) * (points.Length - 1);
            int index = (int)Math.Min(points.Length - 2, Math.Floor(at));
            double f = at - index;
            double[] P(int k) => points[Math.Min(points.Length - 1, Math.Max(0, k))];
            double[] a = P(index - 1), b = P(index), c = P(index + 1), d = P(index + 2);
            var o = new double[a.Length];
            for (int axis = 0; axis < o.Length; axis++)
                o[axis] = 0.5 * (2 * b[axis] + (c[axis] - a[axis]) * f + (2 * a[axis] - 5 * b[axis] + 4 * c[axis] - d[axis]) * f * f + (3 * b[axis] - a[axis] - 3 * c[axis] + d[axis]) * f * f * f);
            return o;
        }

        // ---- toes, colours, kinds

        private sealed class ToeShape { public double[] Plan, Dome; public double Offset; }

        private static readonly Dictionary<string, ToeShape> ToeShapes = new Dictionary<string, ToeShape>
        {
            ["round"] = new ToeShape { Plan = new[] { 2.6, 2.0 }, Dome = new[] { 2.6, 1.8 }, Offset = 0.008 },
            ["almond"] = new ToeShape { Plan = new[] { 1.9, 1.45 }, Dome = new[] { 2.0, 1.5 }, Offset = 0.01 },
            ["pointed"] = new ToeShape { Plan = new[] { 1.3, 1.12 }, Dome = new[] { 1.5, 1.2 }, Offset = 0.008 },
            ["square"] = new ToeShape { Plan = new[] { 5.5, 3.0 }, Dome = new[] { 4.0, 2.2 }, Offset = 0.004 },
            ["roots"] = new ToeShape { Plan = new[] { 7.0, 4 }, Dome = new[] { 6.0, 3 }, Offset = 0 },
        };

        private static readonly double[][] ToesFive = { new[] { 0.033, 0.031, 0.025, 0.058 }, new[] { 0.0085, 0.0205, 0.021, 0.053 }, new[] { -0.0105, 0.0195, 0.019, 0.047 }, new[] { -0.0275, 0.0185, 0.018, 0.04 }, new[] { -0.043, 0.018, 0.017, 0.033 } };
        private static readonly double[][] ToesSplit = { new[] { 0.033, 0.03, 0.027, 0.059 }, new[] { -0.0165, 0.064, 0.024, 0.052 } };
        private const double ToeRoot = BallU + 0.02;

        /// <summary>How far a place on a bare foot lies forward for how far it is across (the toes' slant), and a bare toe's middle, width, root and length (m, at <see cref="FootStature"/>; 0 the big toe), for what is drawn on it (<see cref="HandSkin"/>).</summary>
        public const double Lean = Slant;
        public static (double Mid, double Wide, double Root, double Long) ToeAt(int toe) => (ToesFive[toe][0], ToesFive[toe][1], ToeRoot - 0.006, ToesFive[toe][3]);

        /// <summary>A colour in a design: a hex number, or a palette's name ('upper', 'upperDark', 'accent', 'skin', 'gold', 'trimLeather', ...).</summary>
        public struct Colour
        {
            public string Name;
            public int Hex;
            public bool IsHex => Name == null;
            public static Colour Of(int hex) => new Colour { Hex = hex };
            public static Colour Named(string name) => new Colour { Name = name };
            public static implicit operator Colour(int hex) => Of(hex);
            public static implicit operator Colour(string name) => Named(name);
        }

        /// <summary>A place on the last a rope runs through: the toe's cleft, or [s, angle, lift].</summary>
        private struct Place { public bool Toe; public double S, A, Lift; }

        private sealed class Piece
        {
            public string Kind, Role;
            public Colour Colour;
            // band
            public double[] At, ArcPair;
            public double Lift, Sweep;
            /// <summary>How far (s) a turn of cloth lies askew: forward on the top of the foot and back under it, `Turn` its way round.</summary>
            public double Lean, Turn;
            public bool Buckle;
            // laces
            public double From, To, Wide = 20;
            public int Count;
            public bool Bar, Bow, HasEyelets;
            // rope and studs
            public double R = double.NaN;
            public Place[][] Paths;
            public double[][] StudAt;
            // lames
            public double LiftLow, LiftHigh, Gap, Inset = 12;
            public bool Ridge, Wall;
            public Colour? Edge;
            public string Rivets;
        }

        private sealed class Toe { public string Shape; public double Ext = double.NaN, Up = double.NaN, Box = double.NaN, Tip = double.NaN, Droop = double.NaN; }

        private sealed class Sole
        {
            public double Th = double.NaN, Heel = double.NaN, Margin = double.NaN, Out = double.NaN, Spring = double.NaN, Bevel = double.NaN, Lugs = double.NaN, Waist = double.NaN, Flare = double.NaN, Rough = double.NaN;
            public bool Wedge;
            public Colour Wall;
            public Colour? Under;
            public string Stuff;

            public Sole Copy() => (Sole)MemberwiseClone();
        }

        private sealed class Kind
        {
            public string Role, Toes, Heel, Cut, Ankle;
            public double Thick = double.NaN, Arch = double.NaN, Bones = double.NaN, Collar = double.NaN, Flare = double.NaN, Bend = double.NaN, Pitch = double.NaN;
            public bool ToePlates;
            public Toe Toe;
            public Sole Sole;
            public KeyValuePair<string, double>[] Finish;
            public Func<double, double, double, Colour> Paint;
            public List<Piece> Pieces = new List<Piece>();

            public Kind Copy()
            {
                var o = (Kind)MemberwiseClone();
                o.Toe = Toe == null ? null : (Toe)new Toe { Shape = Toe.Shape, Ext = Toe.Ext, Up = Toe.Up, Box = Toe.Box, Tip = Toe.Tip, Droop = Toe.Droop };
                o.Sole = Sole?.Copy();
                o.Pieces = new List<Piece>(Pieces);
                return o;
            }
        }

        private const int SoleLeather = 0x2a1d14, SoleRubber = 0x111113, LaceBlack = 0x18181b;

        private static Place[] Path(params object[] steps)
        {
            var o = new Place[steps.Length];
            for (int i = 0; i < steps.Length; i++)
            {
                if (steps[i] is string) o[i] = new Place { Toe = true };
                else { double[] v = (double[])steps[i]; o[i] = new Place { S = v[0], A = v[1], Lift = v[2] }; }
            }
            return o;
        }

        private static double[] V(params double[] v) => v;

        private static Piece Rope(Colour colour, double r, string role, params Place[][] paths) => new Piece { Kind = "rope", Colour = colour, R = r, Role = role, Paths = paths };
        private static Piece Laces(double from, double to, int count, Colour colour, double wide = 20, bool bar = false, bool bow = false, bool eyelets = false) => new Piece { Kind = "laces", From = from, To = to, Count = count, Colour = colour, Wide = wide, Bar = bar, Bow = bow, HasEyelets = eyelets };
        private static Piece Band(Colour colour, double s0, double s1, double a0, double a1, double lift, string role = null, double sweep = 0, bool buckle = false) => new Piece { Kind = "band", Colour = colour, At = V(s0, s1), ArcPair = V(a0, a1), Lift = lift, Role = role, Sweep = sweep, Buckle = buckle };
        private static Piece Wound(Colour colour, double s0, double s1, double lift, double lean, double turn) => new Piece { Kind = "band", Colour = colour, At = V(s0, s1), ArcPair = V(0, 360), Lift = lift, Role = "upper", Lean = lean, Turn = turn };
        private static Piece Lames(string role, double from, double to, int count, double[] arc, double lowLift, double highLift, string rivets = null, double inset = 12, double gap = 0, Colour? edge = null, bool ridge = false, bool wall = false)
            => new Piece { Kind = "lames", Role = role, From = from, To = to, Count = count, ArcPair = arc, LiftLow = lowLift, LiftHigh = highLift, Rivets = rivets, Inset = inset, Gap = gap, Edge = edge, Ridge = ridge, Wall = wall };
        private static KeyValuePair<string, double>[] Fin(params object[] v) { var o = new KeyValuePair<string, double>[v.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = new KeyValuePair<string, double>((string)v[i * 2], Convert.ToDouble(v[i * 2 + 1])); return o; }
        private static Toe T(string shape, double ext, double box, double tip, double up = double.NaN, double droop = double.NaN) => new Toe { Shape = shape, Ext = ext, Box = box, Tip = tip, Up = up, Droop = droop };

        private static Piece[] WarajiTies() => new[]
        {
            Rope(Colour.Of(0xa08e68), 0.0028, "straw",
                Path("toe", V(0.42, 0, 0.004), V(0.62, 0, 0.004)),
                Path(V(0.62, 0, 0.004), V(0.66, 60, 0.004), V(0.7, 112, 0.006)),
                Path(V(0.62, 0, 0.004), V(0.66, -60, 0.004), V(0.7, -112, 0.006)),
                Path(V(0.7, 112, 0.006), V(1.2, 108, 0.005), V(1.62, 150, 0.005), V(1.66, 180, 0.005), V(1.62, 210, 0.005), V(1.2, 252, 0.005), V(0.7, 248, 0.006)),
                Path(V(1.2, 108, 0.005), V(1.02, 40, 0.005), V(1.0, 0, 0.005), V(1.02, -40, 0.005), V(1.2, -108, 0.005)),
                Path(V(1.92, 0, 0.004), V(1.92, 60, 0.004), V(1.92, 120, 0.004), V(1.92, 180, 0.004), V(1.92, 240, 0.004), V(1.92, 300, 0.004), V(1.92, 360, 0.004))),
        };

        private static Sole WarajiSole(double margin = 0.005) => new Sole { Th = 0.012, Margin = margin, Wall = Colour.Of(0x9a8862), Under = Colour.Of(0x80704c), Stuff = "straw", Rough = 0.002 };

        /// <summary>FOOTWEAR: every kind's parameter set, in the source's order (footwear.js :124-290).</summary>
        private static readonly Dictionary<string, Kind> Kinds = MakeKinds();

        public static IEnumerable<string> KindNames => Kinds.Keys;

        private static Dictionary<string, Kind> MakeKinds()
        {
            var k = new Dictionary<string, Kind>();
            k["bare"] = new Kind { Role = "skin", Toes = "five", Arch = 0.02, Bones = 1, Cut = "leg" };
            k["sandal"] = new Kind
            {
                Role = "skin", Toes = "five", Arch = 0.01, Bones = 1, Cut = "leg",
                Sole = new Sole { Th = 0.008, Margin = 0.003, Wall = "upperDark", Under = Colour.Named("upperDark"), Stuff = "leather" },
                Pieces =
                {
                    Band("upper", 0.16, 0.26, -128, 128, 0.002), Band("upper", 0.44, 0.54, -128, 128, 0.002), Band("upper", 0.74, 0.84, -128, 128, 0.002),
                    Band("upper", 1.25, 1.9, 118, 242, 0.002), Band("upper", 1.93, 2.12, 0, 360, 0.002), Band("upper", 0.2, 1.0, -9, 9, 0.0035),
                },
            };
            k["strawSandal"] = new Kind { Role = "skin", Toes = "five", Arch = 0.01, Bones = 1, Cut = "leg", Sole = WarajiSole(), Pieces = { WarajiTies()[0] } };
            k["footRags"] = new Kind
            {
                Role = "skin", Toes = "five", Arch = 0.012, Bones = 0.6, Cut = "leg",
// (strips of coarse cloth wound on by hand: every turn askew its own way and over the last, the toes' ends out; under the foot soaked and dark; two ends that have come loose)
                Pieces =
                {
                    Wound("upperDark", 0.05, 0.40, 0.0032, 0.03, 40), Wound("upper", 0.36, 0.66, 0.0050, 0.05, 200), Wound("upperDark", 0.58, 0.88, 0.0042, 0.06, 75), Wound("upper", 0.80, 1.14, 0.0062, 0.055, 250),
                    Wound("upper", 1.06, 1.55, 0.0045, 0.05, 110), Wound("upperDark", 1.46, 1.84, 0.0062, 0.05, 300), Wound("upper", 1.74, 2.06, 0.0045, 0.05, 20), Wound("upperDark", 1.98, 2.3, 0.0058, 0.045, 160),
                    Band(Colour.Of(0x2b2721), 0.08, 1.52, 116, 244, 0.0074, "upper"),
                    Rope("upper", 0.0036, "upper", Path(V(1.95, 78, 0.006), V(1.62, 92, 0.012), V(1.3, 100, 0.019), V(1.08, 104, 0.022), V(0.92, 108, 0.017))),
                    Rope("upperDark", 0.0030, "upper", Path(V(0.62, -40, 0.005), V(0.5, -66, 0.011), V(0.44, -92, 0.013))),
                },
            };
            var jipsinTies = WarajiTies()[0];
            jipsinTies = new Piece { Kind = "rope", Colour = jipsinTies.Colour, R = jipsinTies.R, Role = jipsinTies.Role, Paths = new[] { jipsinTies.Paths[3], jipsinTies.Paths[4], jipsinTies.Paths[5] } };
            k["jipsin"] = new Kind
            {
                Role = "upper", Thick = 0.003, Toe = T("pointed", 0.012, 0.03, 0.012, up: 0.01), Arch = 0.006, Bones = 0.4, Cut = "ankle", Collar = 0.07, Flare = 0.004,
                Sole = WarajiSole(0.007),
                Pieces =
                {
                    Band(Colour.Of(0x9a8862), 0, 0.3, -150, 150, 0.004, "straw"), Band(Colour.Of(0x9a8862), 1.45, 1.95, 105, 255, 0.004, "straw"), jipsinTies,
                },
            };
            k["tabi"] = new Kind { Role = "upper", Thick = 0.0015, Toes = "split", Arch = 0.006, Bones = 0.5, Cut = "ankle", Collar = 0.05, Flare = 0.001, Sole = WarajiSole(), Pieces = { WarajiTies()[0] } };
            k["kogake"] = new Kind
            {
                Role = "upper", Thick = 0.002, Toes = "split", ToePlates = true, Arch = 0.004, Bones = 0.3, Cut = "ankle", Collar = 0.05, Flare = 0.003, Sole = WarajiSole(), Finish = Fin("lacquer", 0.92, "trim", 0.5),
                Paint = (s, a, down) => s < 1.02 ? Colour.Of(0x2b2b2e) : Colour.Named("upper"),
                Pieces =
                {
                    Lames("lacquer", 0.02, 0.3, 1, V(-118, 118), 0.0035, 0.0035, edge: Colour.Named("gold")),
                    Lames("lacquer", 0.36, 0.98, 2, V(-112, 112), 0.0035, 0.0035, gap: 0.12, edge: Colour.Named("gold"), ridge: true),
                    WarajiTies()[0],
                },
            };
            k["turnshoe"] = new Kind
            {
                Role = "upper", Thick = 0.003, Toe = T("almond", 0.014, 0.03, 0.012), Arch = 0.004, Bones = 0.25, Cut = "shaft", Finish = Fin("upper", 0.3),
                Sole = new Sole { Th = 0.004, Margin = 0.0015, Wall = Colour.Of(SoleLeather), Under = Colour.Of(SoleLeather), Stuff = "leather" },
                Pieces = { Laces(0.6, 1.0, 4, "upperLight", wide: 30, bar: true, bow: true), Rope("upperDark", 0.0012, "trim", Path(V(0.56, 0, 0.0005), V(0.8, 0, 0.0005), V(1.0, 0, 0.0005))) },
            };
            k["clothBoot"] = new Kind
            {
                Role = "upper", Thick = 0.004, Toe = T("round", 0.008, 0.034, 0.012), Bones = 0, Cut = "shaft",
                Sole = new Sole { Th = 0.02, Margin = 0.002, Wall = Colour.Of(0xe9e6dc), Under = Colour.Of(0xcfc9b8), Spring = 0.02, Stuff = "canvas" },
            };
            k["lamellarBoot"] = new Kind
            {
                Role = "upper", Thick = 0.005, Toe = T("round", 0.012, 0.036, 0.02, up: 0.012), Bones = 0, Cut = "shaft", Finish = Fin("upper", 0.12, "trim", 0.2),
                Sole = new Sole { Th = 0.016, Margin = 0.003, Wall = Colour.Of(0x1c1512), Under = Colour.Of(0x1c1512), Spring = 0.014, Stuff = "leather" },
                Pieces =
                {
                    Lames("metal", 0.2, 1.0, 6, V(-62, 62), 0.0015, 0.006, rivets: "brass", inset: 12),
                    Rope(Colour.Of(0xa3231f), 0.002, "trim",
                        Path(V(0.16, 0, 0.004), V(0.2, 50, 0.004), V(0.4, 74, 0.004), V(0.75, 76, 0.004), V(1.02, 70, 0.004)),
                        Path(V(0.16, 0, 0.004), V(0.2, -50, 0.004), V(0.4, -74, 0.004), V(0.75, -76, 0.004), V(1.02, -70, 0.004))),
                    new Piece { Kind = "studs", Role = "brass", R = 0.0032, StudAt = new[] { V(0.14, 0), V(0.22, 62), V(0.45, 86), V(0.75, 88), V(1.0, 82), V(0.22, -62), V(0.45, -86), V(0.75, -88), V(1.0, -82) } },
                },
            };
            k["feltBoot"] = new Kind
            {
                Role = "upper", Thick = 0.007, Toe = T("almond", 0.022, 0.04, 0.018, up: 0.042), Bones = 0, Cut = "shaft", Finish = Fin("upper", 0, "trim", 0.3),
                Sole = new Sole { Th = 0.006, Margin = 0.001, Wall = "trimLeather", Under = Colour.Named("trimLeather"), Stuff = "leather" },
                Paint = (s, a, down) => down > 0.78 && s < 1.9 ? Colour.Named("trimLeather") : Colour.Named("upper"),
                Pieces = { Rope("trimLeather", 0.003, "trim", Path(V(0.14, 0, 0.001), V(0.3, 0, 0.001), V(0.5, 0, 0.001), V(0.75, 0, 0.001), V(1.0, 0, 0.001))) },
            };
            k["ottomanBoot"] = new Kind
            {
                Role = "upper", Thick = 0.003, Toe = T("pointed", 0.016, 0.03, 0.012, up: 0.014), Arch = 0.003, Bones = 0.1, Cut = "shaft", Finish = Fin("upper", 0.05),
                Sole = new Sole { Th = 0.004, Heel = 0.012, Margin = 0.001, Wall = Colour.Of(SoleLeather), Under = Colour.Of(SoleLeather), Stuff = "leather" }, Heel = "stacked",
            };
            k["jinBoot"] = new Kind
            {
                Role = "upper", Thick = 0.004, Toe = T("almond", 0.014, 0.036, 0.018, up: 0.026), Bones = 0, Cut = "shaft", Finish = Fin("upper", 0.25),
                Sole = new Sole { Th = 0.007, Margin = 0.002, Wall = Colour.Of(SoleLeather), Under = Colour.Of(SoleLeather), Stuff = "leather" },
            };
            k["ridingBoot"] = new Kind
            {
                Role = "upper", Thick = 0.0035, Toe = T("almond", 0.012, 0.03, 0.013, up: 0.004), Bones = 0.1, Cut = "shaft", Finish = Fin("upper", 0.25),
                Sole = new Sole { Th = 0.005, Heel = 0.016, Margin = 0.0015, Wall = Colour.Of(SoleLeather), Under = Colour.Of(SoleLeather), Stuff = "leather" }, Heel = "stacked",
            };
            k["compactBoot"] = new Kind
            {
                Role = "upper", Thick = 0.004, Toe = T("round", 0.008, 0.034, 0.016), Bones = 0, Cut = "shaft", Finish = Fin("upper", 0.22),
                Sole = new Sole { Th = 0.007, Heel = 0.012, Margin = 0.002, Wall = Colour.Of(0x17120f), Under = Colour.Of(0x17120f), Stuff = "leather" }, Heel = "stacked",
            };
            k["boxingBoot"] = new Kind
            {
                Role = "upper", Thick = 0.0025, Toe = T("round", 0.006, 0.03, 0.014), Bones = 0.15, Cut = "shaft", Finish = Fin("upper", 0.35),
                Sole = new Sole { Th = 0.005, Margin = 0.001, Wall = Colour.Of(0x17171c), Under = Colour.Of(0x17171c), Spring = 0.004 },
                Pieces = { Laces(0.42, 1.0, 5, Colour.Of(0xe8e8ea)) },
            };
            k["trainer"] = new Kind
            {
                Role = "upper", Thick = 0.0045, Toe = T("round", 0.01, 0.036, 0.018), Bones = 0, Cut = "low", Ankle = "sock", Finish = Fin("upper", 0, "sole", 0.4, "overlay", 0.55),
                Sole = new Sole { Th = 0.02, Heel = 0.032, Wedge = true, Margin = 0.004, Flare = 0.004, Wall = Colour.Of(0xf2f2f4), Under = Colour.Of(0x26262b), Out = 0.3, Spring = 0.014, Bevel = 0.01, Waist = 0.3 },
                Pieces =
                {
                    Laces(0.42, 0.95, 5, Colour.Of(0xf4f4f6), wide: 26, bar: true),
                    Band("upperDark", 0.9, 1.06, -22, 22, 0.006, "upper"),
                    Band("upperDark", 0.03, 0.17, -128, 128, 0.0012, "overlay"),
                    Band("upperDark", 1.38, 1.86, 104, 256, 0.0015, "overlay"),
                },
            };
            foreach (double[] at in new[] { V(0.46, 0.55), V(0.64, 0.73) })
                foreach (double[] arc in new[] { V(34, 124), V(-124, -34) })
                    k["trainer"].Pieces.Add(Band("accent", at[0], at[1], arc[0], arc[1], 0.0012, "overlay", sweep: 0.42));
            k["hikingBoot"] = new Kind
            {
                Role = "upper", Thick = 0.005, Toe = T("round", 0.012, 0.04, 0.022), Bones = 0, Cut = "shaft", Finish = Fin("upper", 0.2),
                Sole = new Sole { Th = 0.018, Heel = 0.03, Wedge = true, Margin = 0.004, Wall = Colour.Of(0x2a2420), Under = Colour.Of(0x17120f), Spring = 0.008, Lugs = 0.006, Waist = 0.4 },
                Paint = (s, a, down) => down > 0.8 || s < 0.16 ? Colour.Named("upperDark") : Colour.Named("upper"),
                Pieces = { Laces(0.4, 1.0, 5, Colour.Of(0xb5482a), wide: 24) },
            };
            k["tacticalBoot"] = new Kind
            {
                Role = "upper", Thick = 0.005, Toe = T("round", 0.012, 0.04, 0.022), Bones = 0, Cut = "shaft",
                Sole = new Sole { Th = 0.016, Heel = 0.03, Wedge = true, Margin = 0.004, Wall = Colour.Of(SoleRubber), Under = Colour.Of(SoleRubber), Spring = 0.006, Lugs = 0.006, Waist = 0.5 },
                Pieces = { Laces(0.42, 1.0, 5, Colour.Of(LaceBlack), wide: 22, bar: true) },
            };
            k["proximityBoot"] = new Kind
            {
                Role = "foil", Thick = 0.008, Toe = T("round", 0.014, 0.046, 0.026), Bones = 0, Cut = "shaft",
                Sole = new Sole { Th = 0.018, Heel = 0.028, Wedge = true, Margin = 0.004, Wall = Colour.Of(SoleRubber), Under = Colour.Of(SoleRubber), Lugs = 0.005, Spring = 0.004 },
            };
            k["dressShoe"] = new Kind
            {
                Role = "upper", Thick = 0.003, Toe = T("almond", 0.016, 0.029, 0.012), Bones = 0, Cut = "low", Ankle = "sock", Finish = Fin("upper", 0.6, "sole", 0.3),
                Sole = new Sole { Th = 0.006, Heel = 0.024, Margin = 0.003, Wall = Colour.Of(0x2a1d14), Under = Colour.Of(0x2a1d14), Stuff = "leather" }, Heel = "stacked",
                Pieces =
                {
                    Laces(0.62, 0.96, 4, Colour.Of(LaceBlack), wide: 20, bar: true),
                    Rope("upperDark", 0.001, "trim", Path(V(0.3, -120, 0.0016), V(0.3, -90, 0.0016), V(0.3, -60, 0.0016), V(0.3, -30, 0.0016), V(0.3, 0, 0.0016), V(0.3, 30, 0.0016), V(0.3, 60, 0.0016), V(0.3, 90, 0.0016), V(0.3, 120, 0.0016))),
                },
            };
            k["heelAnkleBoot"] = new Kind
            {
                Role = "upper", Thick = 0.003, Toe = T("pointed", 0.02, 0.028, 0.01), Bones = 0, Cut = "shaft", Finish = Fin("upper", 0.85, "sole", 0.5),
                Sole = new Sole { Th = 0.005, Margin = 0.001, Wall = Colour.Of(0x0b0b0d), Under = Colour.Of(0x2a1d14), Stuff = "leather" }, Heel = "louis",
                Paint = (s, a, down) => s < 0.27 ? Colour.Named("upperDark") : Colour.Named("upper"),
            };
            k["platformShoe"] = new Kind
            {
                Role = "upper", Thick = 0.003, Toe = T("round", 0.01, 0.036, 0.02), Bones = 0, Cut = "low", Ankle = "skin", Finish = Fin("upper", 0.95, "sole", 0.8),
                Sole = new Sole { Th = 0.006, Margin = 0.002, Wall = "upper", Under = Colour.Of(0x0b0b0d) }, Heel = "block",
            };
            k["lugBoot"] = new Kind
            {
                Role = "upper", Thick = 0.005, Toe = T("round", 0.012, 0.042, 0.024), Bones = 0, Cut = "shaft", Bend = 0.55, Finish = Fin("upper", 0.62, "sole", 0.05),
                Sole = new Sole { Th = 0.03, Heel = 0.045, Wedge = true, Margin = 0.005, Wall = Colour.Of(0x0b0b0d), Under = Colour.Of(0x0b0b0d), Lugs = 0.012, Spring = 0.004, Waist = 0.75 },
                Pieces =
                {
                    new Piece { Kind = "laces", From = 0.45, To = 1.0, Count = 5, Colour = Colour.Of(0x0d0d10), Wide = 22, HasEyelets = true },
                    Rope("upperDark", 0.0014, "trim", Path(V(0.5, -52, 0.001), V(0.28, -64, 0.001), V(0.14, -40, 0.001), V(0.1, 0, 0.001), V(0.14, 40, 0.001), V(0.28, 64, 0.001), V(0.5, 52, 0.001))),
                },
            };
            k["sabaton"] = new Kind
            {
                Role = "metal", Thick = 0.004, Toe = T("pointed", 0.06, 0.03, 0.008, droop: 0.004), Bones = 0, Cut = "shaft",
                Sole = new Sole { Th = 0.004, Margin = 0, Wall = Colour.Of(SoleLeather), Under = Colour.Of(SoleLeather), Stuff = "leather" },
            };
            return k;
        }

        // ---- the design's inputs

        /// <summary>The design's own figures for its feet (outfits.js `feet`): a sabaton's `point`, `lames` and `rivets`; `laced`; `socks`.</summary>
        public sealed class Design
        {
            /// <summary>m past the foot at this stature; NaN: the kind's own (0.06).</summary>
            public double Point = double.NaN;
            /// <summary>Lames between the toe cap and the instep; -1: the kind's own (3).</summary>
            public int Lames = -1;
            public bool Rivets, Laced, Socks;
        }

        /// <summary>A heeled design's heels (outfits.js `heels`).</summary>
        public sealed class Heels
        {
            public double Point, Platform, Pitch;
            public int Straps;
            public bool Round, Block;
        }

        /// <summary>wardrobe.js buildFootwear's palette: hex numbers; -1 where the JS has undefined.</summary>
        public struct Palette
        {
            public int Upper, Accent, Skin, Gold, Trim;
            public static Palette Of(int upper, int accent = -1, int skin = 0xd9a07a, int gold = 0xd6a743, int trim = -1) => new Palette { Upper = upper, Accent = accent, Skin = skin, Gold = gold, Trim = trim };
        }

        private static Kind SpecOf(string kind, Design feet, Heels heels, string stuff)
        {
            string key = kind == "sandal" && stuff == "straw" ? "strawSandal" : kind;
            Kind spec = Kinds.TryGetValue(key, out Kind found) ? found : Kinds["compactBoot"];
            Kind outSpec = spec.Copy();
            if (kind == "sabaton")
            {
                outSpec.Toe.Ext = double.IsNaN(feet.Point) ? 0.06 : feet.Point;
                int count = feet.Lames < 0 ? 3 : feet.Lames;
                outSpec.Pieces.Add(Lames("metal", 0.3 / (1 + outSpec.Toe.Ext * 3), 1.02, count, V(-126, 126), 0.001, 0.0042, rivets: feet.Rivets ? "brass" : null, inset: 14));
                outSpec.Pieces.Add(Lames("metal", 1.2, 1.98, 1, V(104, 256), 0.0035, 0.0035, rivets: feet.Rivets ? "brass" : "metal", inset: 10, wall: true));
            }
            if (heels != null)
            {
                double ext = double.IsNaN(outSpec.Toe.Ext) ? 0 : outSpec.Toe.Ext;
                outSpec.Toe.Ext = Math.Max(ext, (heels.Point - 0.28) * 0.16);
                if (heels.Round) outSpec.Toe.Shape = "round";
                double th = double.IsNaN(outSpec.Sole.Th) ? 0.005 : outSpec.Sole.Th;
                outSpec.Sole.Th = Math.Max(th, heels.Platform + 0.005);
                if (!outSpec.Sole.Wedge) outSpec.Heel = heels.Block ? "block" : outSpec.Heel ?? "spike";
                outSpec.Pitch = Math.Min(HeelBendMost, heels.Pitch * (double.IsNaN(spec.Bend) ? HeelBendShare : spec.Bend));
                for (int strap = 0; strap < heels.Straps && kind == "platformShoe"; strap++)
                {
                    double at = strap == 0 ? 0.86 : strap == 1 ? 1.5 : strap == 2 ? 1.98 : 0.86;
                    var band = Band("upper", at - 0.05, at + 0.05, at > 1.9 ? 0 : -110, at > 1.9 ? 360 : 110, at > 1 ? 0.005 : 0.002, "upper", buckle: true);
                    outSpec.Pieces.Add(band);
                }
            }
            if (feet.Laced && kind == "heelAnkleBoot")
            {
                outSpec.Pieces.Add(Laces(0.46, 1.0, 6, Colour.Of(0x26262b), wide: 14, eyelets: true));
                outSpec.Pieces.Add(Rope(Colour.Of(0x26262b), 0.0011, "trim", Path(V(0.27, -110, 0.0008), V(0.25, -55, 0.0008), V(0.24, 0, 0.0008), V(0.25, 55, 0.0008), V(0.27, 110, 0.0008))));
            }
            return outSpec;
        }

        /// <summary>A kind's finish figures (0 matt .. 1 mirror-bright, by role), as the drawn materials read them.</summary>
        public static KeyValuePair<string, double>[] FinishOf(string kind, string stuff = null) => (Kinds.TryGetValue(kind == "sandal" && stuff == "straw" ? "strawSandal" : kind, out Kind spec) ? spec : Kinds["compactBoot"]).Finish ?? Array.Empty<KeyValuePair<string, double>>();

        // ---- the last

        private sealed class Section
        {
            public double TopU, TopV, BottomU, BottomV, Inn, Out, Mid, Ridge, ETop, EBottom, ESide, Belly, Tail, U;
        }

        private sealed class Last
        {
            public double TipU, CreaseU;
            private readonly Kind _spec;
            private readonly Fit _fit;
            private readonly double _thick, _legTop;
            private readonly ToeShape _toe;
            private readonly double _tipH, _box, _waist, _instep;
            private readonly double[][] _heelLine;

            public Last(Kind spec, Fit fit, double thick, double legTop)
            {
                _spec = spec; _fit = fit; _thick = thick; _legTop = legTop;
                _toe = ToeShapes[spec.Toes != null ? "roots" : spec.Toe?.Shape ?? "round"];
                double ext = spec.Toes != null ? 0 : OrNaN(spec.Toe?.Ext, 0.008);
                TipU = spec.Toes != null ? ToeRoot + 0.012 : ToeU - 0.006 + ext;
                _box = spec.Toes != null ? 0.027 : OrNaN(spec.Toe?.Box, 0.034);
                _tipH = spec.Toes != null ? 0.02 : OrNaN(spec.Toe?.Tip, 0.014);
                CreaseU = fit.Front + Crease * (1 - JsMath.Sin(InstepSlope));
                _instep = FootRise + fit.V - Crease * JsMath.Cos(InstepSlope);
                _waist = spec.Toes != null ? 1 : 1.04;
                var heelLine = new List<double[]> { V(CreaseU, -FootRise), V(HeelU + 0.05, -FootRise) };
                if (thick != 0) { heelLine.Add(V(HeelU + 0.01, -FootRise + 0.0005)); heelLine.Add(V(HeelU + 0.001, -FootRise + 0.008)); }
                else { heelLine.Add(V(HeelU + 0.02, -FootRise + 0.0005)); heelLine.Add(V(HeelU + 0.003, -FootRise + 0.01)); }
                heelLine.Add(V(HeelU, -FootRise + 0.024));
                heelLine.Add(V(HeelU + 0.012, -FootRise + 0.048));
                heelLine.Add(V(fit.Back, fit.V));
                _heelLine = heelLine.ToArray();
            }

            private static double OrNaN(double? value, double fallback) => value.HasValue && !double.IsNaN(value.Value) ? value.Value : fallback;
            private static double OrNaN(double value, double fallback) => double.IsNaN(value) ? fallback : value;

            private double Inner(double u) => u < HeelU + HeelRound ? 0.0335 * Math.Sqrt(Math.Max(0, 1 - JsMath.Pow((HeelU + HeelRound - u) / HeelRound, 2)))
                : Keyed(new[] { V(HeelU + HeelRound, 0.0335), V(0.02, 0.033 * _waist), V(0.075, 0.041), V(BallU, HalfBall * 0.975) }, u);

            private double Outer(double u) => u < HeelU + HeelRound ? 0.0335 * Math.Sqrt(Math.Max(0, 1 - JsMath.Pow((HeelU + HeelRound - u) / HeelRound, 2)))
                : Keyed(new[] { V(HeelU + HeelRound, 0.0335), V(0.02, 0.039), V(0.075, 0.049), V(BallU, HalfBall * 1.025) }, u);

            private static double Taper(double x, double[] nm) => JsMath.Pow(Math.Max(0, 1 - JsMath.Pow(Clamp(x), nm[0])), 1 / nm[1]);

            public double ToeX(double u) => (u - BallU) / (TipU - BallU);

            public void Plan(double u, out double inn, out double outer, out double mid)
            {
                double x = ToeX(u);
                if (x <= 0) { inn = Inner(u) + _thick; outer = Outer(u) + _thick; mid = 0; return; }
                inn = (Inner(BallU) + _thick) * Taper(x, _toe.Plan);
                outer = (Outer(BallU) + _thick) * Taper(x * 1.04, V(Math.Max(1.1, _toe.Plan[0] - 0.35), _toe.Plan[1]));
                mid = _toe.Offset * Ease(0, 1, x);
            }

            private double Dorsal(double u)
            {
                double x = ToeX(u);
                if (x <= 0)
                {
                    double run = BallU - CreaseU;
                    double t = Clamp((BallU - u) / run);
                    double h0 = BallTop[0], m0 = BallTop[1];
                    double m1 = JsMath.Tan(InstepSlope);
                    return (2 * JsMath.Pow(t, 3) - 3 * t * t + 1) * h0 + (JsMath.Pow(t, 3) - 2 * t * t + t) * run * m0 + (-2 * JsMath.Pow(t, 3) + 3 * t * t) * _instep + (JsMath.Pow(t, 3) - t * t) * run * m1 + _thick;
                }
                double high = Lerp(BallTop[0], _box, Clamp(x / 0.5));
                return _tipH + (high - _tipH) * Taper(x, _toe.Dome) + _thick;
            }

            public Section Ring(double s)
            {
                if (s <= 1)
                {
                    double u = Lerp(TipU, CreaseU, s);
                    Plan(u, out double inn, out double outr, out double mid);
                    double x = Clamp(ToeX(u));
                    return new Section { TopU = u, TopV = -FootRise + Dorsal(u), BottomU = u, BottomV = -FootRise, Inn = inn, Out = outr, Mid = mid, Ridge = 0.011 * Ease(BallU + 0.03, 0.06, u), ETop = Lerp(0.95, 0.8, x), EBottom = 0.5, ESide = 0.8, Belly = 0.62, Tail = 0, U = u };
                }
                if (s <= 2)
                {
                    double t = s - 1;
                    double angle = Lerp(InstepSlope, Math.PI / 2, t);
                    double topU = _fit.Front + Crease - (Crease - _thick) * JsMath.Sin(angle);
                    double topV = _fit.V - (Crease - _thick) * JsMath.Cos(angle);
                    double[] raw = Spline(_heelLine, t);
                    double away = JsMath.Hypot(raw[0] - topU, raw[1] - topV);
                    if (away == 0 || double.IsNaN(away)) away = 1;
                    double eased = Ease(0, 0.3, t);
                    double bottomU = raw[0] + (raw[0] - topU) / away * _thick * eased;
                    double bottomV = raw[1] + (raw[1] - topV) / away * _thick * eased;
                    double mid = Lerp(topU, bottomU, 0.6);
                    Plan(CreaseU, out double pin, out double pout, out double pmid);
                    double heelIn = Keyed(new[] { V(0, pin - _thick), V(0.35, 0.0335), V(0.7, 0.0295), V(1, _fit.Inner) }, t) + _thick;
                    double heelOut = Keyed(new[] { V(0, pout - _thick), V(0.35, 0.0345), V(0.7, 0.0295), V(1, _fit.Outer) }, t) + _thick;
                    return new Section
                    {
                        TopU = topU, TopV = topV, BottomU = bottomU, BottomV = bottomV, Inn = heelIn, Out = heelOut, Mid = 0,
                        Ridge = 0.011 * (1 - Ease(0, 0.5, t)) * Ease(BallU + 0.03, 0.06, CreaseU), ETop = 0.95, EBottom = Lerp(0.5, 0.9, Ease(0.2, 0.8, t)), ESide = Lerp(0.8, 1, t),
                        Belly = Lerp(0.62, 1, Ease(0.2, 1, t)), Tail = 0.5 * Ease(0.35, 0.75, t) * (1 - 0.8 * Ease(0.8, 1, t)), U = mid,
                    };
                }
                {
                    double t = s - 2;
                    double v = _fit.V + t * _legTop;
                    double draw = (_spec.Cut ?? "shaft") != "ankle" ? 1 - 0.5 * Ease(_legTop - Stub, _legTop, t * _legTop) : 1;
                    double middle = (_fit.Front + _fit.Back) / 2;
                    return new Section
                    {
                        TopU = middle + (_fit.Front + _thick - middle) * draw, TopV = v, BottomU = middle + (_fit.Back - _thick - middle) * draw, BottomV = v,
                        Inn = (_fit.Inner + _thick) * draw, Out = (_fit.Outer + _thick) * draw, Mid = 0, Ridge = 0, ETop = 0.95, EBottom = 0.9, ESide = 1, Belly = 1, Tail = 0.1, U = 0,
                    };
                }
            }

            /// <summary>The point on a section at angle `a` (degrees: 0 the top, 90 the inner side, 180 the sole or the back), `lift` off the surface: [u, v, w, down].</summary>
            public double[] At(double s, double a, double lift = 0, Section section = null)
            {
                section = section ?? Ring(s);
                double angle = a * Math.PI / 180;
                double c = JsMath.Cos(angle), sn = JsMath.Sin(angle);
                double down = JsMath.Pow(0.5 - 0.5 * Pow(c, c > 0 ? section.ETop : section.EBottom), section.Belly);
                double half = (sn > 0 ? section.Inn : section.Out) * (1 - section.Tail * Ease(0.55, 1, down));
                double u = Lerp(section.TopU, section.BottomU, down);
                double v = Lerp(section.TopV, section.BottomV, down);
                double w = section.Mid + section.Ridge * (1 - Ease(0, 0.6, down)) + half * Pow(sn, section.ESide);
                if (lift != 0)
                {
                    double cu = Lerp(section.TopU, section.BottomU, 0.5), cv = Lerp(section.TopV, section.BottomV, 0.5), cw = section.Mid;
                    double au = u - cu, av = v - cv, aw = (w - cw) * 1.4;
                    double far = JsMath.Hypot(au, av, aw);
                    if (far == 0 || double.IsNaN(far)) far = 1;
                    u += au / far * lift;
                    v += av / far * lift;
                    w += aw / far * lift;
                }
                double arch = double.IsNaN(_spec.Arch) ? 0 : _spec.Arch;
                if (arch != 0) v += arch * JsMath.Pow(JsMath.Sin(Math.PI * Clamp((u - (HeelU + 0.045)) / (BallU - 0.012 - (HeelU + 0.045)))), 1.5) * Ease(-0.016, 0.026, w) * (1 - Ease(-FootRise, -FootRise + 0.034, v));
                double bones = double.IsNaN(_spec.Bones) ? 0 : _spec.Bones;
                if (bones != 0)
                {
                    double Bump(double bu, double bv, double r) => JsMath.Exp(-JsMath.Pow((u - bu) / r, 2) - JsMath.Pow((v - bv) / (r * 1.25), 2));
                    if (w > 0.012) w += bones * 0.011 * Bump(-0.006, 0.002, 0.016) * Ease(_fit.V + 0.006, _fit.V - 0.01, v);
                    else if (w < -0.012) w -= bones * 0.012 * Bump(-0.02, -0.01, 0.015) * Ease(_fit.V + 0.006, _fit.V - 0.01, v);
                }
                return new[] { u + Slant * w * Ease(0, 0.1, u), v, w, down };
            }
        }

        // ---- the parts

        /// <summary>One role's geometry: points (x up from the sole, y along the foot, z across), vertex colours, triangles.</summary>
        public sealed class Part
        {
            public string Role;
            public float[] Positions, Colors;
            public int[] Indices;
        }

        public sealed class Parts
        {
            public readonly List<Part> List = new List<Part>();
            public int Triangles;
            public double Rise;
            public KeyValuePair<string, double>[] Finish;
            /// <summary>The sole's tile (a straw sandal's) as the kind names it.</summary>
            public string SoleStuff;
        }

        private sealed class Acc { public readonly List<double> Positions = new List<double>(), Colors = new List<double>(); public readonly List<int> Indices = new List<int>(); }

        private struct FP { public double X, Y, Z; public double[] Rgb; public FP(double[] p, double[] rgb) { X = p[0]; Y = p[1]; Z = p[2]; Rgb = rgb; } public FP(double x, double y, double z, double[] rgb) { X = x; Y = y; Z = z; Rgb = rgb; } public double[] P => new[] { X, Y, Z }; }

        private static double[] Rgb(int hex) => new[] { ((hex >> 16) & 255) / 255.0, ((hex >> 8) & 255) / 255.0, (hex & 255) / 255.0 };

        private static double[] Cross3(double[] a, double[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };

        private static double[] Unit3(double[] a)
        {
            double size = JsMath.Hypot(a[0], a[1], a[2]);
            if (size == 0 || double.IsNaN(size)) size = 1;
            return new[] { a[0] / size, a[1] / size, a[2] / size };
        }

        /// <summary>footwear.js footwearParts: a foot of `kind`, in the foot bone's frame for a man FootStature tall.</summary>
        /// <param name="fit">The shank's end to meet (ankleFit; null: <see cref="AnkleFitDefault"/>).</param>
        /// <param name="ground">How far the ground lies below the joint (m at FootStature).</param>
        /// <param name="stuff">The upper's cloth (a straw sandal's sole is its `stuff`).</param>
        public static Parts FootwearParts(string kind, Design feet, Heels heels, char side, double ground, Fit? shankFit, bool low, Palette palette, string stuff = null)
        {
            feet = feet ?? new Design();
            Fit shank = shankFit ?? AnkleFitDefault;
            double half = (shank.Inner + shank.Outer) / 2;
            double breadth = Math.Min(BreadthMost, Math.Max(BreadthLeast, JsMath.Pow(half / AnkleFitDefault.Inner, BreadthPower)));
            double[] offset =
            {
                Math.Max(-0.03, Math.Min(0.03, (shank.Front + shank.Back) / 2 - (AnkleFitDefault.Front + AnkleFitDefault.Back) / 2)),
                Math.Max(-0.03, Math.Min(0.03, (shank.Inner - shank.Outer) / 2)),
            };
            var fit = new Fit { V = shank.V, Front = shank.Front - offset[0] + AnkleOver, Back = shank.Back - offset[0] - AnkleOver, Inner = (half + AnkleOver) / breadth, Outer = (half + AnkleOver) / breadth };
            Kind spec = SpecOf(kind, feet, heels, stuff);
            int around = low ? 8 : 14;
            double thick = double.IsNaN(spec.Thick) ? 0 : spec.Thick;
            Sole sole = spec.Sole;
            double th = sole == null || double.IsNaN(sole.Th) ? 0 : sole.Th;
            double mirror = side == 'l' ? 1 : -1;
            var parts = new List<KeyValuePair<string, Acc>>();
            Acc PartOf(string role)
            {
                foreach (var kv in parts) if (kv.Key == role) return kv.Value;
                var a = new Acc();
                parts.Add(new KeyValuePair<string, Acc>(role, a));
                return a;
            }
            int upperHex = palette.Upper;
            double[] Shade(int hex, double by)
            {
                double[] c = Rgb(hex);
                return by < 1 ? new[] { c[0] * by, c[1] * by, c[2] * by } : new[] { Lerp(c[0], 1, by - 1), Lerp(c[1], 1, by - 1), Lerp(c[2], 1, by - 1) };
            }
            var named = new Dictionary<string, double[]>
            {
                ["upper"] = Rgb(upperHex), ["upperDark"] = Shade(upperHex, 0.62), ["upperLight"] = Shade(upperHex, 1.25), ["accent"] = Rgb(palette.Accent >= 0 ? palette.Accent : upperHex),
                ["skin"] = Rgb(palette.Skin), ["gold"] = Rgb(palette.Gold), ["sock"] = Rgb(0xe9e9ec), ["trimLeather"] = Shade(palette.Trim >= 0 ? palette.Trim : 0x5a3a22, 1), ["white"] = new[] { 1.0, 1, 1 },
            };
            double[] Col(Colour value) => value.IsHex ? Rgb(value.Hex) : named.TryGetValue(value.Name, out double[] c) ? c : named["upper"];

            double pitch = !double.IsNaN(spec.Pitch) ? spec.Pitch : sole != null && !double.IsNaN(sole.Heel) && sole.Heel > th ? JsMath.Asin(Math.Min(0.6, (sole.Heel - th) / (BallU - HeelU))) : 0;
            double[] ballAt = { BallU, -FootRise };
            double[] TurnPt(double u, double v, double angle)
            {
                double du = u - ballAt[0], dv = v - ballAt[1];
                return new[] { ballAt[0] + du * JsMath.Cos(angle) + dv * JsMath.Sin(angle), ballAt[1] - du * JsMath.Sin(angle) + dv * JsMath.Cos(angle) };
            }
            double[] joint = TurnPt(0, 0, pitch);
            double rise = joint[1] + FootRise + th - ground;
            double spring = sole == null || double.IsNaN(sole.Spring) ? 0 : sole.Spring;
            double toeUp = spec.Toe == null || double.IsNaN(spec.Toe.Up) ? 0 : spec.Toe.Up;
            double droop = spec.Toe == null || double.IsNaN(spec.Toe.Droop) ? 0 : spec.Toe.Droop;
            double tipU = ToeU;
            double[] Warp(double u, double v, double w)
            {
                double pu = u, pv = v;
                if (pitch != 0)
                {
                    double hind = 1 - Ease(BallU - 0.04, BallU + 0.015, u);
                    double[] tuv = TurnPt(u, v, pitch * hind);
                    double leg = Ease(fit.V - 0.004, fit.V + 0.02, v);
                    pu = Lerp(tuv[0], u + joint[0], leg) - joint[0];
                    pv = Lerp(tuv[1], v + joint[1], leg);
                }
                double x = Clamp((u - BallU) / (tipU - BallU));
                pv += spring * x * x + toeUp * JsMath.Pow(Ease(0.45, 1, x), 1.6) - droop * x;
                return new[] { pv + FootRise + th - ground, pu + offset[0], (w * breadth + offset[1]) * mirror };
            }
            double[] WarpA(double[] p) => Warp(p[0], p[1], p[2]);

            double legTop = Math.Max(Stub, Stub - rise);
            var last = new Last(spec, fit, thick, legTop);
            tipU = last.TipU;
            bool flip = mirror < 0;
            int Push(Acc target, double[] point, double[] rgb)
            {
                target.Positions.Add(point[0]); target.Positions.Add(point[1]); target.Positions.Add(point[2]);
                target.Colors.Add(rgb[0]); target.Colors.Add(rgb[1]); target.Colors.Add(rgb[2]);
                return target.Positions.Count / 3 - 1;
            }
            void Tri(Acc target, int a, int b, int c)
            {
                if (flip) { target.Indices.Add(a); target.Indices.Add(c); target.Indices.Add(b); }
                else { target.Indices.Add(a); target.Indices.Add(b); target.Indices.Add(c); }
            }
            void Quad(Acc target, int a, int b, int c, int d) { Tri(target, a, b, c); Tri(target, a, c, d); }
            int[][] Sheet(Acc target, List<FP[]> rows, bool closed, bool inside = false)
            {
                var index = new int[rows.Count][];
                for (int r = 0; r < rows.Count; r++)
                {
                    index[r] = new int[rows[r].Length];
                    for (int c = 0; c < rows[r].Length; c++) index[r][c] = Push(target, rows[r][c].P, rows[r][c].Rgb);
                }
                for (int r = 0; r + 1 < rows.Count; r++)
                {
                    int n = rows[r].Length;
                    for (int c = 0; c < (closed ? n : n - 1); c++)
                    {
                        int d = (c + 1) % n;
                        if (inside) Quad(target, index[r][c], index[r + 1][c], index[r + 1][d], index[r][d]);
                        else Quad(target, index[r][c], index[r][d], index[r + 1][d], index[r + 1][c]);
                    }
                }
                return index;
            }

            string lastRole = spec.Role;
            Func<double, double, double, Colour> paint = spec.Paint ?? ((s, a, d) => Colour.Named("upper"));
            bool skinned = lastRole == "skin";
            double[] LastColour(double s, double a, double down) => skinned ? named["skin"] : lastRole == "upper" ? Col(paint(s, a, down)) : named["white"];
            double[] foreAt = low ? new[] { 0.07, 0.24, 0.5, 0.78, 1 } : spec.Toes != null ? new[] { 0.1, 0.3, 0.52, 0.76, 1 } : new[] { 0.035, 0.1, 0.2, 0.32, 0.46, 0.62, 0.8, 1 };
            int fanCount = low ? 3 : 5;
            string cut = spec.Cut ?? "shaft";
            double collar = double.IsNaN(spec.Collar) ? 0.04 : spec.Collar;
            double TopAt(double a) => cut == "low" ? 1.5 + 0.36 * JsMath.Pow(Math.Max(0, -JsMath.Cos(a * Math.PI / 180)), 1.5) : 2;
            double AngleOf(int j) => j * 360.0 / around;
            FP[] RowAt(double s, double lift = 0, double[] tint = null)
            {
                Section section = last.Ring(s);
                var row = new FP[around];
                for (int j = 0; j < around; j++)
                {
                    double a = AngleOf(j);
                    double[] p = last.At(s, a, lift, section);
                    row[j] = new FP(Warp(p[0], p[1], p[2]), tint ?? LastColour(s, a, p[3]));
                }
                return row;
            }
            FP[] VariedRow(double t, double lift = 0, double[] tint = null)
            {
                var row = new FP[around];
                for (int j = 0; j < around; j++)
                {
                    double a = AngleOf(j);
                    double s = 1 + (TopAt(a) - 1) * t;
                    double[] p = last.At(s, a, lift);
                    row[j] = new FP(Warp(p[0], p[1], p[2]), tint ?? LastColour(s, a, p[3]));
                }
                return row;
            }
            var rows = new List<FP[]>();
            foreach (double s in foreAt) rows.Add(RowAt(s));
            for (int kk = 1; kk <= fanCount; kk++) rows.Add(VariedRow((double)kk / fanCount));
            if (cut == "low")
            {
                rows.Add(VariedRow(1, -thick * 0.9, named["upperDark"]));
                rows.Add(VariedRow(0.9, -thick * 0.9, named["upperDark"]));
            }
            else if (cut == "ankle")
            {
                double flare = double.IsNaN(spec.Flare) ? 0.004 : spec.Flare;
                FP[] Up(double v, double lift, double[] tint = null) => RowAt(2 + (v - fit.V) / legTop, lift, tint);
                rows.Add(Up(fit.V + collar * 0.5, flare * 0.5));
                rows.Add(Up(fit.V + collar, flare));
                rows.Add(Up(fit.V + collar, flare - Math.Max(0.0025, thick)));
                rows.Add(Up(fit.V + collar * 0.6, -thick));
            }
            else
            {
                if (rise < -0.004) rows.Add(RowAt(2 + -rise / legTop));
                rows.Add(RowAt(3));
            }
            Acc lastPart = PartOf(lastRole == "foil" ? "foil" : lastRole);
            int[][] lastIndex = Sheet(lastPart, rows, true);
            {
                double[] tip = last.At(0, 0);
                double[] tipPoint = Warp(tip[0], Lerp(last.Ring(0).BottomV, tip[1], 0.45), tip[2]);
                int centre = Push(lastPart, tipPoint, LastColour(0, 0, 0.5));
                for (int j = 0; j < around; j++) Tri(lastPart, centre, lastIndex[0][(j + 1) % around], lastIndex[0][j]);
            }
            if (cut == "low")
            {
                double[] tint = spec.Ankle == "sock" || feet.Socks ? named["sock"] : named["skin"];
                var innerSpec = spec.Copy();
                innerSpec.Toes = null;
                innerSpec.Bones = spec.Ankle == "sock" ? 0.5 : 1;
                innerSpec.Arch = 0;
                var inner = new Last(innerSpec, fit, spec.Ankle == "sock" ? 0.0012 : 0, legTop);
                FP[] AnkleRow(double s)
                {
                    Section section = inner.Ring(s);
                    var row = new FP[around];
                    for (int j = 0; j < around; j++) { double[] p = inner.At(s, AngleOf(j), 0, section); row[j] = new FP(Warp(p[0], p[1], p[2]), tint); }
                    return row;
                }
                var stub = new List<FP[]> { AnkleRow(1.3), AnkleRow(1.55), AnkleRow(1.8), AnkleRow(2) };
                if (rise < -0.004) stub.Add(AnkleRow(2 + -rise / legTop));
                stub.Add(AnkleRow(3));
                Sheet(PartOf(ReferenceEquals(tint, named["skin"]) ? "skin" : "upper"), stub, true);
            }
            if (spec.Toes != null)
            {
                double[][] lobes = spec.Toes == "five" ? ToesFive : ToesSplit;
                string lobeRole = spec.ToePlates ? "lacquer" : lastRole;
                int sides = low ? 5 : spec.Toes == "five" ? 7 : 10;
                for (int toeIndex = 0; toeIndex < lobes.Length; toeIndex++)
                {
                    double mid = lobes[toeIndex][0], wide = lobes[toeIndex][1], high = lobes[toeIndex][2], lng = lobes[toeIndex][3];
                    if (low && spec.Toes == "five" && toeIndex > 1)
                    {
                        if (toeIndex > 2) continue;
                        mid = -0.0245; wide = 0.05; high = 0.017; lng = 0.043;
                    }
                    Acc target = PartOf(lobeRole);
                    double[] tint = skinned ? named["skin"] : lobeRole == "lacquer" ? named["white"] : Col(paint(0, 0, 0));
                    double grown = thick + (spec.ToePlates ? 0.002 : 0);
                    FP[] LobeRow(double t, double bre, double height, double raise)
                    {
                        var row = new FP[sides];
                        for (int j = 0; j < sides; j++)
                        {
                            double angle = j * 2 * Math.PI / sides;
                            double c = JsMath.Cos(angle), sn = JsMath.Sin(angle);
                            double w = mid * (1 + 0.06 * t) + (wide / 2 + grown) * bre * Pow(sn, 0.85);
                            double v = -FootRise + raise + (high + grown) * height * (0.5 + 0.5 * Pow(c, c > 0 ? 0.9 : 0.55));
                            double u = ToeRoot - 0.006 + lng * t;
                            row[j] = new FP(Warp(u + Slant * w, v, w), tint);
                        }
                        return row;
                    }
                    var lobeRows = new List<FP[]> { LobeRow(0, 1, 1.12, 0), LobeRow(0.4, 0.96, 1, 0.0005), LobeRow(0.74, 1.04, 0.92, 0), LobeRow(0.93, 0.86, 0.74, 0.0015) };
                    int[][] index = Sheet(target, lobeRows, true, true);
                    int end = Push(target, Warp(ToeRoot - 0.006 + lng + Slant * mid * 1.06, -FootRise + (high + grown) * 0.42, mid * 1.06), tint);
                    int[] lastRow = index[index.Length - 1];
                    for (int j = 0; j < sides; j++) Tri(target, end, lastRow[(j + 1) % sides], lastRow[j]);
                }
            }
            // The sole.
            if (sole != null)
            {
                Acc target = PartOf(sole.Stuff == "straw" ? "straw" : "sole");
                double[] wall = Col(sole.Wall);
                double[] under = Col(sole.Under ?? sole.Wall);
                double margin = double.IsNaN(sole.Margin) ? 0.002 : sole.Margin;
                int stations = low ? 6 : 11;
                var us = new double[stations];
                for (int k = 0; k < stations; k++)
                {
                    double t = (double)k / (stations - 1);
                    us[k] = Lerp(HeelU - thick + 0.006, last.TipU - 0.002, 0.5 - 0.5 * JsMath.Cos(Math.PI * t) * (0.86 + 0.14 * Math.Abs(JsMath.Cos(Math.PI * t))));
                }
                double waist = double.IsNaN(sole.Waist) ? 1 : sole.Waist;
                var edge = new (double u, double inn, double outr, double mid)[stations];
                for (int k = 0; k < stations; k++)
                {
                    double u = us[k];
                    last.Plan(u, out double inn, out double outr, out double mid);
                    double flare = (double.IsNaN(sole.Flare) ? 0 : sole.Flare) * (1 - Ease(HeelU, HeelU + 0.09, u));
                    double rough = !double.IsNaN(sole.Rough) && sole.Rough != 0 ? sole.Rough * JsMath.Sin(k * 2.4) : 0;
                    double fill = (1 - waist) * JsMath.Sin(Math.PI * Clamp((u - HeelU - 0.03) / (BallU - HeelU - 0.03))) * 0.007;
                    double endScale = k == 0 || k == stations - 1 ? 0.35 : 1;
                    edge[k] = (u, (inn + margin + flare + rough + fill) * endScale, (outr + margin + flare - rough + fill * 0.4) * endScale, mid);
                }
                var loop = new List<double[]>();
                for (int k = 0; k < stations; k++) loop.Add(V(edge[k].u + Slant * (edge[k].mid + edge[k].inn) * Ease(0, 0.1, edge[k].u), edge[k].mid + edge[k].inn));
                for (int k = stations - 1; k >= 0; k--) loop.Add(V(edge[k].u - Slant * (edge[k].outr - edge[k].mid) * Ease(0, 0.1, edge[k].u), edge[k].mid - edge[k].outr));
                double bevel = double.IsNaN(sole.Bevel) ? 0 : sole.Bevel;
                double[] TopOf(double[] p) => Warp(p[0], -FootRise, p[1]);
                double[] BottomOf(double[] p)
                {
                    if (!sole.Wedge) return Warp(p[0], -FootRise - th, p[1]);
                    double[] w0 = Warp(p[0], -FootRise - th, p[1]);
                    double[] flat = { -ground, w0[1], w0[2] };
                    double x = Clamp((p[0] - BallU) / (tipU - BallU));
                    return new[] { flat[0] + spring * x * x + bevel * JsMath.Pow(Clamp((HeelU + 0.035 - p[0]) / 0.035), 2), flat[1], flat[2] };
                }
                double lugs = low ? 0 : double.IsNaN(sole.Lugs) ? 0 : sole.Lugs;
                bool hasOut = !double.IsNaN(sole.Out) && sole.Out != 0;
                var topRow = new FP[loop.Count];
                var bottomRow = new FP[loop.Count];
                for (int k = 0; k < loop.Count; k++)
                {
                    topRow[k] = new FP(TopOf(loop[k]), wall);
                    double[] b = BottomOf(loop[k]);
                    bottomRow[k] = new FP(b[0] + lugs, b[1], b[2], hasOut ? under : wall);
                }
                if (hasOut)
                {
                    var midRow = new double[loop.Count][];
                    for (int k = 0; k < loop.Count; k++)
                    {
                        FP t = topRow[k], b = bottomRow[k];
                        midRow[k] = new[] { Lerp(b.X, t.X, sole.Out), Lerp(b.Y, t.Y, sole.Out), Lerp(b.Z, t.Z, sole.Out) };
                    }
                    var m1 = new FP[loop.Count];
                    var m2 = new FP[loop.Count];
                    for (int k = 0; k < loop.Count; k++) { m1[k] = new FP(midRow[k], wall); m2[k] = new FP(midRow[k], under); }
                    Sheet(target, new List<FP[]> { topRow, m1 }, true);
                    Sheet(target, new List<FP[]> { m2, bottomRow }, true);
                }
                else Sheet(target, new List<FP[]> { topRow, bottomRow }, true);
                int count = edge.Length;
                void Face(Func<double[], double[]> rowOf, double[] tint, bool up)
                {
                    var index = new int[loop.Count];
                    for (int k = 0; k < loop.Count; k++) index[k] = Push(target, rowOf(loop[k]), tint);
                    for (int k = 0; k + 1 < count; k++)
                    {
                        int a = index[k], b = index[k + 1], c = index[2 * count - 2 - k], d = index[2 * count - 1 - k];
                        if (up) Quad(target, a, d, c, b);
                        else Quad(target, a, b, c, d);
                    }
                }
                Face(p => { double[] b = BottomOf(p); return new[] { b[0] + lugs, b[1], b[2] }; }, under, false);
                if (margin > 0.0015 || spec.Role == "skin") Face(TopOf, wall, true);
                if (lugs != 0)
                {
                    double inset = 0.022;
                    for (int k = 0; k + 1 < loop.Count; k++)
                    {
                        if (k == count - 1) continue;
                        double[] a = loop[k], b = loop[k + 1];
                        double span = JsMath.Hypot(b[0] - a[0], b[1] - a[1]);
                        double blocks = Math.Max(1, HandForm_Round(span / 0.021));
                        for (int n = 0; n < blocks; n++)
                        {
                            double[] AtF(double f) => new[] { Lerp(a[0], b[0], (n + f) / blocks), Lerp(a[1], b[1], (n + f) / blocks) };
                            double[] p = AtF(0.14), q = AtF(0.86);
                            double[] Inward(double[] point)
                            {
                                last.Plan(point[0], out double inn, out double outr, out double mid);
                                double centre = mid + (inn - outr) / 2;
                                double reach = Math.Min(inset, Math.Abs(point[1] - centre) * 0.8);
                                return new[] { point[0], point[1] + Sign(centre - point[1]) * reach };
                            }
                            double[][] corners = { p, q, Inward(q), Inward(p) };
                            var high = new int[4];
                            var lowIndex = new int[4];
                            for (int e = 0; e < 4; e++) { double[] bt = BottomOf(corners[e]); high[e] = Push(target, new[] { bt[0] + lugs, bt[1], bt[2] }, under); }
                            for (int e = 0; e < 4; e++) lowIndex[e] = Push(target, BottomOf(corners[e]), under);
                            for (int e = 0; e < 4; e++) Quad(target, high[e], high[(e + 1) % 4], lowIndex[(e + 1) % 4], lowIndex[e]);
                            var baseIdx = new int[4];
                            for (int e = 0; e < 4; e++) baseIdx[e] = Push(target, BottomOf(corners[e]), under);
                            Quad(target, baseIdx[0], baseIdx[1], baseIdx[2], baseIdx[3]);
                        }
                    }
                }
                double heelDrop = -ground;
                if (spec.Heel != null && !sole.Wedge)
                {
                    double breast = HeelU + (spec.Heel == "block" ? 0.07 : spec.Heel == "spike" ? 0.04 : 0.062);
                    var seat = new List<double[]>();
                    int steps = low ? 3 : 5;
                    for (int k = 0; k <= steps; k++)
                    {
                        double u = Lerp(breast, HeelU - thick + 0.002, JsMath.Sin((double)k / steps * Math.PI / 2));
                        last.Plan(Math.Max(u, HeelU - thick + 0.004), out double inn, out double outr, out double mid);
                        seat.Add(V(u, (inn + margin) * (k == steps ? 0.45 : 1)));
                    }
                    var ringPlan = new List<double[]>(seat);
                    for (int k = seat.Count - 1; k >= 0; k--) ringPlan.Add(V(seat[k][0], -seat[k][1] * 1.02));
                    var topRing = new List<double[]>();
                    foreach (double[] rp in ringPlan) topRing.Add(Warp(rp[0], -FootRise - th, rp[1]));
                    double[] middle = { 0, 0, 0 };
                    foreach (double[] tp in topRing) { middle = new[] { middle[0] + tp[0] / topRing.Count, middle[1] + tp[1] / topRing.Count, middle[2] + tp[2] / topRing.Count }; }
                    double height = middle[0] - heelDrop;
                    if (height > 0.004)
                    {
                        double[][] shape;
                        switch (spec.Heel)
                        {
                            case "stacked": shape = new[] { V(0, 1, 0), V(1, 0.95, 0) }; break;
                            case "block": shape = new[] { V(0, 1, 0), V(1, 0.9, 0) }; break;
                            case "louis": shape = new[] { V(0, 1, 0), V(0.3, 0.74, 0.004), V(0.65, 0.58, 0.009), V(1, 0.62, 0.012) }; break;
                            default: shape = new[] { V(0, 0.8, 0), V(0.25, 0.4, 0.002), V(1, 0.16, 0.004) }; break;
                        }
                        double[] tint = Col(spec.Heel == "stacked" ? sole.Wall : Colour.Named("upper"));
                        double backMost = double.PositiveInfinity;
                        foreach (double[] tp in topRing) backMost = Math.Min(backMost, tp[1]);
                        var heelRows = new List<FP[]>();
                        foreach (double[] sh in shape)
                        {
                            var row = new FP[topRing.Count];
                            for (int k = 0; k < topRing.Count; k++)
                            {
                                double[] p = topRing[k];
                                double anchorY = Lerp(backMost, middle[1], 0.5);
                                row[k] = new FP(Lerp(p[0], heelDrop, sh[0]), anchorY + (p[1] - anchorY) * sh[1] + sh[2] * (height / 0.06), middle[2] + (p[2] - middle[2]) * sh[1], tint);
                            }
                            heelRows.Add(row);
                        }
                        Acc soleAcc = PartOf("sole");
                        int[][] index = Sheet(soleAcc, heelRows, true);
                        int[] foot = index[index.Length - 1];
                        double sumY = 0;
                        foreach (FP fp in heelRows[heelRows.Count - 1]) sumY += fp.Y;
                        int bottomMid = Push(soleAcc, new[] { heelDrop, sumY / topRing.Count, middle[2] }, Col(sole.Under ?? sole.Wall));
                        for (int j = 0; j < foot.Length; j++) Tri(soleAcc, bottomMid, foot[j], foot[(j + 1) % foot.Length]);
                    }
                }
            }
            // What is laid on the last.
            double[] Surface(double s, double a, double lift) => WarpA(last.At(s, a, lift));
            double[] NormalAt(double s, double a, double lift)
            {
                double[] p = Surface(s, a, lift);
                double[] q = Surface(s, a, lift + 0.004);
                double[] n = { q[0] - p[0], q[1] - p[1], q[2] - p[2] };
                double size = JsMath.Hypot(n[0], n[1], n[2]);
                if (size == 0 || double.IsNaN(size)) size = 1;
                return new[] { n[0] / size, n[1] / size, n[2] / size };
            }
            void Ribbon(Acc target, Place[] places, double wide, double[] tint)
            {
                var points = new double[places.Length][];
                for (int i = 0; i < places.Length; i++) points[i] = Surface(places[i].S, places[i].A, places[i].Lift);
                var rowsOf = new List<FP[]>();
                for (int k = 0; k < points.Length; k++)
                {
                    double[] hi = points[Math.Min(points.Length - 1, k + 1)], lo = points[Math.Max(0, k - 1)];
                    double[] along = Unit3(new[] { hi[0] - lo[0], hi[1] - lo[1], hi[2] - lo[2] });
                    double[] across = Unit3(Cross3(NormalAt(places[k].S, places[k].A, places[k].Lift), along));
                    double[] p = points[k];
                    rowsOf.Add(new[] { new FP(p[0] + across[0] * wide / 2, p[1] + across[1] * wide / 2, p[2] + across[2] * wide / 2, tint), new FP(p[0] - across[0] * wide / 2, p[1] - across[1] * wide / 2, p[2] - across[2] * wide / 2, tint) });
                }
                Sheet(target, rowsOf, false, mirror < 0);
            }
            void Cord(Acc target, double[][] points, double r, double[] tint)
            {
                var rowsOf = new List<FP[]>();
                for (int k = 0; k < points.Length; k++)
                {
                    double[] hi = points[Math.Min(points.Length - 1, k + 1)], lo = points[Math.Max(0, k - 1)];
                    double[] along = Unit3(new[] { hi[0] - lo[0], hi[1] - lo[1], hi[2] - lo[2] });
                    double[] a = Unit3(Cross3(along, Math.Abs(along[0]) < 0.9 ? new[] { 1.0, 0, 0 } : new[] { 0.0, 1, 0 }));
                    double[] b = Cross3(along, a);
                    double[] p = points[k];
                    var row = new FP[3];
                    for (int j = 0; j < 3; j++)
                    {
                        double angle = j * 2 * Math.PI / 3;
                        row[j] = new FP(p[0] + (a[0] * JsMath.Cos(angle) + b[0] * JsMath.Sin(angle)) * r, p[1] + (a[1] * JsMath.Cos(angle) + b[1] * JsMath.Sin(angle)) * r, p[2] + (a[2] * JsMath.Cos(angle) + b[2] * JsMath.Sin(angle)) * r, tint);
                    }
                    rowsOf.Add(row);
                }
                Sheet(target, rowsOf, true, mirror < 0);
            }
            void Stud(Acc target, double s, double a, double r, double[] tint, double lift = 0)
            {
                double[] p = Surface(s, a, lift);
                double[] n = NormalAt(s, a, lift);
                double[] x = Unit3(Cross3(n, Math.Abs(n[1]) < 0.9 ? new[] { 0.0, 1, 0 } : new[] { 1.0, 0, 0 }));
                double[] y = Cross3(n, x);
                int top = Push(target, new[] { p[0] + n[0] * r * 0.9, p[1] + n[1] * r * 0.9, p[2] + n[2] * r * 0.9 }, tint);
                var ringIndex = new int[4];
                for (int j = 0; j < 4; j++)
                {
                    double angle = j * Math.PI / 2;
                    ringIndex[j] = Push(target, new[] { p[0] + (x[0] * JsMath.Cos(angle) + y[0] * JsMath.Sin(angle)) * r, p[1] + (x[1] * JsMath.Cos(angle) + y[1] * JsMath.Sin(angle)) * r, p[2] + (x[2] * JsMath.Cos(angle) + y[2] * JsMath.Sin(angle)) * r }, tint);
                }
                for (int j = 0; j < 4; j++) { if (mirror > 0) Tri(target, top, ringIndex[j], ringIndex[(j + 1) % 4]); else Tri(target, top, ringIndex[(j + 1) % 4], ringIndex[j]); }
            }
            foreach (Piece piece in spec.Pieces)
            {
                if (piece.Kind == "band")
                {
                    Acc target = PartOf(piece.Role ?? "trim");
                    double[] tint = Col(piece.Colour);
                    double from = piece.ArcPair[0], to = piece.ArcPair[1];
                    bool whole = to - from >= 360;
                    int steps = (int)Math.Max(2, HandForm_Round((to - from) / 360 * around));
                    double clear = low ? 0.004 : 0;
                    FP[] BandRow(double s, double lift)
                    {
                        var row = new FP[whole ? steps : steps + 1];
                        for (int j = 0; j < row.Length; j++)
                        {
                            double sweep = piece.Sweep;
                            double skew = piece.Lean == 0 ? 0 : piece.Lean * JsMath.Sin((from + (to - from) * j / steps + piece.Turn) * Math.PI / 180);
                            double sAt = s + skew + sweep * ((double)j / steps) * (from < 0 ? -1 : 1) + (from < 0 ? sweep : 0);
                            row[j] = new FP(Surface(sAt, from + (to - from) * j / steps, lift), tint);
                        }
                        return row;
                    }
                    double s0 = piece.At[0], s1 = piece.At[1];
                    bool wide = s1 - s0 > 0.3 && !low;
                    var list = new List<FP[]> { BandRow(s0, 0), BandRow(s0, piece.Lift + clear) };
                    if (wide) list.Add(BandRow((s0 + s1) / 2, piece.Lift + clear));
                    list.Add(BandRow(s1, piece.Lift + clear));
                    list.Add(BandRow(s1, 0));
                    Sheet(target, list, whole);
                    if (piece.Buckle && !low) Stud(PartOf("metal"), (s0 + s1) / 2, s0 > 1.9 ? -90 : -70, 0.007, named["white"], piece.Lift);
                }
                else if (piece.Kind == "laces" && !low)
                {
                    Acc target = PartOf("trim");
                    double[] tint = Col(piece.Colour);
                    double wide = piece.Wide;
                    double lift = thick * 0.2 + 0.0015;
                    for (int kk = 0; kk < piece.Count; kk++)
                    {
                        double s0 = Lerp(piece.From, piece.To, (double)kk / piece.Count);
                        double s1 = Lerp(piece.From, piece.To, (double)(kk + 1) / piece.Count);
                        if (piece.Bar) Ribbon(target, new[] { PL(s0, -wide, lift), PL(s0, 0, lift + 0.001), PL(s0, wide, lift) }, 0.0035, tint);
                        else
                        {
                            Ribbon(target, new[] { PL(s0, -wide, lift), PL((s0 + s1) / 2, 0, lift + 0.0012), PL(s1, wide, lift) }, 0.003, tint);
                            Ribbon(target, new[] { PL(s0, wide, lift), PL((s0 + s1) / 2, 0, lift + 0.002), PL(s1, -wide, lift) }, 0.003, tint);
                        }
                        if (piece.HasEyelets) foreach (double a in new[] { -wide, wide }) Stud(PartOf("metal"), s0, a, 0.0028, named["white"], lift * 0.5);
                    }
                    if (piece.Bow)
                    {
                        double s = piece.To;
                        Ribbon(target, new[] { PL(s, 0, lift + 0.002), PL(s - 0.07, 26, lift + 0.004), PL(s + 0.02, 44, lift + 0.002) }, 0.003, tint);
                        Ribbon(target, new[] { PL(s, 0, lift + 0.002), PL(s - 0.07, -26, lift + 0.004), PL(s + 0.02, -44, lift + 0.002) }, 0.003, tint);
                    }
                }
                else if (piece.Kind == "rope" && !(low && piece.Role == "trim"))
                {
                    Acc target = PartOf(piece.Role ?? "trim");
                    double[] tint = Col(piece.Colour);
                    double r = double.IsNaN(piece.R) ? 0.002 : piece.R;
                    foreach (Place[] path in piece.Paths)
                    {
                        var points = new double[path.Length][];
                        for (int i = 0; i < path.Length; i++)
                        {
                            Place place = path[i];
                            points[i] = place.Toe ? Warp(ToeRoot + 0.012 + Slant * 0.0185, -FootRise + 0.004, 0.0185) : Surface(place.S, place.A, place.Lift + r);
                        }
                        Cord(target, points, r, tint);
                    }
                }
                else if (piece.Kind == "studs" && !low)
                {
                    foreach (double[] sa in piece.StudAt) Stud(PartOf(piece.Role ?? "brass"), sa[0], sa[1], double.IsNaN(piece.R) ? 0.003 : piece.R, named["white"], 0.004);
                }
                else if (piece.Kind == "lames")
                {
                    Acc target = PartOf(piece.Role ?? "metal");
                    double[] arc = piece.ArcPair;
                    int steps = (int)Math.Max(3, HandForm_Round((arc[1] - arc[0]) / 360 * around * 1.15));
                    double lowLift = piece.LiftLow + (low ? 0.004 : 0), highLift = piece.LiftHigh + (low ? 0.004 : 0);
                    double gap = piece.Gap;
                    double span = (piece.To - piece.From) / piece.Count;
                    for (int kk = 0; kk < piece.Count; kk++)
                    {
                        double toeward = piece.From + span * kk + gap * span / 2;
                        double ankleward = piece.From + span * (kk + 1) - gap * span / 2 + (gap != 0 ? 0 : span * 0.12);
                        FP[] LameRow(double s, double lift)
                        {
                            var row = new FP[steps + 1];
                            for (int j = 0; j <= steps; j++)
                            {
                                double a = Lerp(arc[0], arc[1], (double)j / steps);
                                double ridged = piece.Ridge ? 0.0015 * Math.Max(0, 1 - Math.Abs(a) / 30) : 0;
                                row[j] = new FP(Surface(s, a, lift + ridged), named["white"]);
                            }
                            return row;
                        }
                        double between = low ? 0 : Math.Ceiling((ankleward - toeward) / 0.22) - 1;
                        var rowsOf = new List<FP[]> { LameRow(toeward, 0), LameRow(toeward, highLift) };
                        for (int n = 0; n < between; n++) rowsOf.Add(LameRow(Lerp(toeward, ankleward, (n + 1) / (between + 1)), Lerp(highLift, lowLift, (n + 1) / (between + 1))));
                        rowsOf.Add(LameRow(ankleward, lowLift));
                        if (piece.Wall || gap != 0) rowsOf.Add(LameRow(ankleward, 0));
                        Sheet(target, rowsOf, false);
                        if (piece.Edge.HasValue && !low)
                        {
                            double[] tint = Col(piece.Edge.Value);
                            foreach (double s in new[] { toeward, ankleward })
                            {
                                var points = new double[steps + 1][];
                                for (int j = 0; j <= steps; j++) points[j] = Surface(s, Lerp(arc[0], arc[1], (double)j / steps), (s == toeward ? highLift : lowLift) + 0.0012);
                                Cord(PartOf("trim"), points, 0.0011, tint);
                            }
                        }
                        if (piece.Rivets != null && !low)
                        {
                            double inset = piece.Inset;
                            double s = Lerp(toeward, ankleward, piece.Count == 1 ? 0.5 : 0.3);
                            double lift = Lerp(highLift, lowLift, 0.3);
                            foreach (double a in new[] { arc[0] + inset, arc[1] - inset }) Stud(PartOf(piece.Rivets), s, a, 0.003, named["white"], lift);
                        }
                    }
                }
            }
            var done = new Parts { Rise = rise, Finish = spec.Finish ?? Array.Empty<KeyValuePair<string, double>>(), SoleStuff = spec.Sole?.Stuff };
            foreach (var kv in parts)
            {
                Acc acc = kv.Value;
                if (acc.Indices.Count == 0) continue;
                var positions = new float[acc.Positions.Count];
                for (int i = 0; i < positions.Length; i++) positions[i] = (float)acc.Positions[i];
                var colors = new float[acc.Colors.Count];
                for (int i = 0; i < colors.Length; i++) colors[i] = (float)acc.Colors[i];
                done.List.Add(new Part { Role = kv.Key, Positions = positions, Colors = colors, Indices = acc.Indices.ToArray() });
                done.Triangles += acc.Indices.Count / 3;
            }
            return done;
        }

        private static Place PL(double s, double a, double lift) => new Place { S = s, A = a, Lift = lift };

        private static double HandForm_Round(double x) => HandForm.Round(x);

        /// <summary>three r128 BufferGeometry.computeVertexNormals on an indexed geometry: each face's cross product (area weighted) added to its corners (float32), then normalised.</summary>
        public static float[] ComputeVertexNormals(float[] positions, int[] indices)
        {
            var normals = new float[positions.Length];
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                double ax = positions[a * 3], ay = positions[a * 3 + 1], az = positions[a * 3 + 2];
                double bx = positions[b * 3], by = positions[b * 3 + 1], bz = positions[b * 3 + 2];
                double cx = positions[c * 3], cy = positions[c * 3 + 1], cz = positions[c * 3 + 2];
                double cbx = cx - bx, cby = cy - by, cbz = cz - bz;
                double abx = ax - bx, aby = ay - by, abz = az - bz;
                double nx = cby * abz - cbz * aby, ny = cbz * abx - cbx * abz, nz = cbx * aby - cby * abx;
                for (int k = 0; k < 3; k++)
                {
                    int v = indices[i + k] * 3;
                    normals[v] = (float)(normals[v] + nx);
                    normals[v + 1] = (float)(normals[v + 1] + ny);
                    normals[v + 2] = (float)(normals[v + 2] + nz);
                }
            }
            for (int i = 0; i < normals.Length; i += 3)
            {
                double x = normals[i], y = normals[i + 1], z = normals[i + 2];
                double length = Math.Sqrt(x * x + y * y + z * z);
                double l = 1 / (length == 0 || double.IsNaN(length) ? 1 : length);
                normals[i] = (float)(x * l); normals[i + 1] = (float)(y * l); normals[i + 2] = (float)(z * l);
            }
            return normals;
        }

        // ---- the ankle

        /// <summary>
        /// footwear.js ankleFit: the shank's end, for a foot to meet: from the body's mesh as built (`positions`, and `regions` naming what each point is:
        /// <c>regionIsBoot(vertex)</c> is the 'boot' region), the ring of it just over the ankle joint, in the foot's frame (`frame`) and metres.
        /// `which`: "skin" the innermost surface there, "boot" the boot's leg, "outer" the outermost. Null where the mesh has nothing there.
        /// </summary>
        public static Fit? AnkleFit(float[] positions, Func<int, bool> regionIsBoot, in BoneFrame frame, char side, string which = "skin", double scale = 1)
        {
            double slab0 = 0.004 * scale, slab1 = 0.05 * scale;
            double reach = 0.11 * scale;
            var found = new List<double[]>();
            double lowest = double.PositiveInfinity;
            for (int vertex = 0; vertex < positions.Length / 3; vertex++)
            {
                if (which == "boot" && !(regionIsBoot != null && regionIsBoot(vertex))) continue;
                double dx = positions[vertex * 3] - frame.Origin.X, dy = positions[vertex * 3 + 1] - frame.Origin.Y, dz = positions[vertex * 3 + 2] - frame.Origin.Z;
                double v = dx * frame.X.X + dy * frame.X.Y + dz * frame.X.Z;
                if (v < slab0 || v > slab1) continue;
                double u = dx * frame.Y.X + dy * frame.Y.Y + dz * frame.Y.Z;
                double w = dx * frame.Z.X + dy * frame.Z.Y + dz * frame.Z.Z;
                if (JsMath.Hypot(u, w) > reach) continue;
                found.Add(new[] { v, u, w });
                lowest = Math.Min(lowest, v);
            }
            if (found.Count < 6) return null;
            var band = found.FindAll(f => f[0] < lowest + 0.02 * scale);
            double[] middle = { 0, 0 };
            foreach (double[] f in band) { middle[0] += f[1] / band.Count; middle[1] += f[2] / band.Count; }
            var sectors = new double?[8];
            bool inwards = which == "skin";
            foreach (double[] f in band)
            {
                double angle = JsMath.Atan2(f[2] - middle[1], f[1] - middle[0]);
                int sector = (int)(((HandForm.Round(angle / (2 * Math.PI) * 8) % 8) + 8) % 8);
                double r = JsMath.Hypot(f[1] - middle[0], f[2] - middle[1]);
                if (sectors[sector] == null || (inwards ? r < sectors[sector] : r > sectors[sector])) sectors[sector] = r;
            }
            int known = 0;
            double sum = 0;
            foreach (double? r in sectors) if (r != null) { known++; sum += r.Value; }
            if (known < 4) return null;
            double mean = sum / known;
            double R(int sector) => sectors[sector] ?? mean;
            double mirror = side == 'l' ? 1 : -1;
            double sideways0 = (R(2) * 2 + R(1) + R(3)) / 4, sideways1 = (R(6) * 2 + R(5) + R(7)) / 4;
            return new Fit
            {
                V = Math.Min(0.03, Math.Max(0.006, lowest / scale + 0.002)),
                Front = (middle[0] + (R(0) * 2 + R(1) + R(7)) / 4) / scale,
                Back = (middle[0] - (R(4) * 2 + R(3) + R(5)) / 4) / scale,
                Inner = (mirror > 0 ? sideways0 + middle[1] : sideways1 - middle[1]) / scale,
                Outer = (mirror > 0 ? sideways1 - middle[1] : sideways0 + middle[1]) / scale,
            };
        }

        /// <summary>
        /// footwear.js footFit: the fit a foot of `kind` wants: a boot that runs up into a lofted leg ('shaft') meets that leg (else, under a greave, whatever is
        /// outermost there); every other foot the innermost surface. `measure(which)` is <see cref="AnkleFit"/> of the body's mesh.
        /// </summary>
        public static Fit? FootFit(string kind, Func<string, Fit?> measure)
        {
            string cut = (Kinds.TryGetValue(kind, out Kind spec) ? spec : Kinds["compactBoot"]).Cut ?? "shaft";
            return cut == "shaft" ? measure("boot") ?? measure("outer") : measure("skin");
        }

        /// <summary>wardrobe.js buildFootwear's fit rounding: each number to 2 mm.</summary>
        public static Fit Rounded(Fit fit)
        {
            double R(double v) => HandForm.Round(v * 500) / 500;
            return new Fit { V = R(fit.V), Front = R(fit.Front), Back = R(fit.Back), Inner = R(fit.Inner), Outer = R(fit.Outer) };
        }
    }
}
