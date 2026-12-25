// How a horse keeps out of another's way (Unity's own: the web's horse swerved only from the horses of its own side, though the comment over that rule has it that a horse runs into no other
// if it can help it. In twenty battles of Hattin half the horses brought down in a collision ran, ridden, into an enemy's horse they were never shown).
//
// What it does: a tenth of a second at a time it looks at every horse near enough to matter, whichever side it is on, up, falling or lying; reckons where each will be if it runs on as it was
// seen to run a moment ago; and takes the least turn off the way it is asked to go that lets both bodies by, as long and as broad as they are, with the room it likes to keep. It reckons
// with how fast it can come round at its pace. What no turn clears, it pulls up for.
//
// - The man its rider is charging is let as near as two horses can pass (PassRoom), no nearer: his weapon must reach him.
// - Bolted, it does the same and looks half as far ahead: it swerves late. It also swerves from men on foot, whom a ridden horse leaves to its rider.
// - Two that meet head on each go to their left, as riders do who pass weapon hand to weapon hand (RidingFns.Ride).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class Mounted
    {
        /// <summary>A horse's steering clear. Its look ahead (s) and how often it looks are WORLD.mount.avoid's `ahead` and `every`.</summary>
        internal static class Clear
        {
            // (WORLD.mount.avoid's `nearest`, `swerve` and `gain` are no longer read; `clear` still spaces the wings: Worlds.cs.)
            /// <summary>From another's turning or slowing to its answering it (s): "a horse sees and answers in a few tenths" (WORLD.mount.avoid). An ESTIMATE.</summary>
            public const double Sees = 0.3;

            /// <summary>The room it keeps for itself between the two bodies (m), a knee's room, from a man on foot less, and what is left between two that mean to pass close: ESTIMATES.</summary>
            public const double Room = 0.5, FromMen = 0.2, Passing = 0.1;

            /// <summary>What a rider's leg and boot stand out beyond the barrel (m): his stirrup's own place (StirrupOff) and half a boot.</summary>
            public const double Leg = StirrupOff + 0.05;

            /// <summary>A man's half breadth (m); how broad a horse lies, for its height at the withers: its barrel one way and its legs the other.</summary>
            public const double Man = 0.25, Lying = 0.45;

            /// <summary>How near straight behind (the cosine) it does not see: a horse's sight is all round but a few degrees over its own quarters.</summary>
            public const double Blind = -0.98;

            /// <summary>What a turn costs against leaving a body in its way (rad a m of the overlap), and against changing from the side it has begun to go round (rad).</summary>
            public const double PerMetre = 10, Change = 0.1;

            /// <summary>The most bodies it reckons with at once: the nearest.</summary>
            public const int Most = 24;

            /// <summary>What it keeps of each: place, way it goes, its line, half its length and breadth, the room wanted, how far off.</summary>
            public const int Kept = 10;
        }

        /// <summary>The turns tried, off the way it is asked to go (rad, positive to the right), the least first and the left before the right.</summary>
        private static double TurnTried(int k)
        {
            switch (k)
            {
                case 0: return 0;
                case 1: return -0.03;
                case 2: return 0.03;
                case 3: return -0.08;
                case 4: return 0.08;
                case 5: return -0.17;
                case 6: return 0.17;
                case 7: return -0.27;
                case 8: return 0.27;
                case 9: return -0.4;
                case 10: return 0.4;
                case 11: return -0.6;
                case 12: return 0.6;
                case 13: return -0.85;
                case 14: return 0.85;
                default: return double.NaN;
            }
        }

        private const int TurnsTried = 15;

        /// <summary>Half a horse's breadth as it goes (m): its barrel, and its rider's leg beside it.</summary>
        private static double HalfBroad(Horse horse)
        {
            double side = 0;
            DogPart[] parts = horse.Shape.Parts;
            for (int i = 0; i < parts.Length; i++) side = Js.Max(side, Js.Max(Math.Abs(parts[i].A[2]), Math.Abs(parts[i].B[2])) + parts[i].Radius);
            return side * horse.Withers + (horse.Rider != null && !SpecRobot(horse) ? Clear.Leg : 0);
        }

        /// <summary>How far apart (m, middle to middle) two horses' lines must be for them and their riders' legs to go by each other: what a lancer or a swordsman can ride at.</summary>
        public static double PassRoom(Horse one, Horse other) => HalfBroad(one) + HalfBroad(other) + Clear.Passing;

        /// <summary>
        /// The turn (rad) off its asked way (`heading`) that keeps it clear of the others, and the pace (m/s) it will go no faster than for what no turn clears. Looked again every `every` s.
        /// </summary>
        private static Avoid SteersClear(World world, Horse horse, double heading)
        {
            CfgWorldMountAvoid spec = Cfg(world).Mount.Avoid;
            if (horse.Avoid != null && world.Time - horse.Avoid.At < spec.Every && world.Time >= horse.Avoid.At) return horse.Avoid;
            double held = horse.Avoid?.Turn ?? 0;
            double pace = Math.Abs(horse.Speed);
            // (Standing, or a step back: nothing to swerve from.)
            if (pace < 0.5 || horse.Speed < 0) return horse.Avoid = new Avoid { At = world.Time, Turn = 0, Speed = double.PositiveInfinity };
            bool bolting = Bolting(world, horse);
            double look = spec.Ahead * (bolting ? Temper.Terror : 1);
            Fighter rider = horse.Rider == null ? null : FighterAt(world, horse.Rider.Value);
            // Whom he rides at: his man's horse, let near.
            Horse mark = bolting || rider?.Mount != horse || rider.State != "up" ? null : Arms.OpponentFor(world, rider)?.Mount;
            double cos = JsMath.Cos(horse.Yaw), sin = -JsMath.Sin(horse.Yaw);
            BodyOf(horse, out double halfLong, out double middle);
            double halfBroad = HalfBroad(horse), x = horse.At[0] + cos * middle, z = horse.At[1] + sin * middle;
            Span<double> near = stackalloc double[Clear.Most * Clear.Kept];
            int count = 0;
            for (int i = 0; i < world.Horses.Count; i++)
            {
                Horse other = world.Horses[i];
                if (ReferenceEquals(other, horse)) continue;
                // As it was seen to go a moment ago: the turn and the change of pace it has made since are not yet taken in.
                bool lies = other.State != "up";
                double goes = lies ? other.Speed : other.SeenSpeed ?? other.Speed;
                // (Far past where Keep would drop it, whatever its shape, each body within two of its heights of its own middle: not reckoned out.)
                double dx = other.At[0] - horse.At[0], dz = other.At[1] - horse.At[1], far = (pace + Math.Abs(goes)) * look + Clear.Room + 4 * (horse.Withers + other.Withers);
                if (dx * dx + dz * dz > far * far) continue;
                double yaw = lies ? other.Yaw : other.SeenYaw ?? other.Yaw;
                double ox = JsMath.Cos(yaw), oz = -JsMath.Sin(yaw);
                BodyOf(other, out double longOther, out double middleOther);
                double rx = other.At[0] + JsMath.Cos(other.Yaw) * middleOther - x, rz = other.At[1] - JsMath.Sin(other.Yaw) * middleOther - z;
                double broad = lies ? Clear.Lying * other.Withers : HalfBroad(other);
                Keep(near, ref count, rx, rz, ox * goes, oz * goes, ox, oz, longOther, broad, ReferenceEquals(other, mark) ? Clear.Passing : Clear.Room, (pace + Math.Abs(goes)) * look + halfLong + longOther + Clear.Room, cos, sin);
            }
            if (bolting)
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter man = world.Fighters[i];
                    if (man.Mount != null || man.Dormant == true || man.Hidden == true) continue;
                    double rx = man.X[P.Pelvis * 3] - x, rz = man.X[P.Pelvis * 3 + 2] - z;
                    Keep(near, ref count, rx, rz, man.RootVelocity[0], man.RootVelocity[1], 1, 0, Clear.Man, Clear.Man, Clear.FromMen, (pace + 2) * look + halfLong + 1, cos, sin);
                }
            if (count == 0) return horse.Avoid = new Avoid { At = world.Time, Turn = 0, Speed = double.PositiveInfinity };
            double comesRound = TurnRateAt(horse, horse.Speed) * look;
            double best = double.PositiveInfinity, turn = 0;
            for (int k = 0; k < TurnsTried; k++)
            {
                double tried = TurnTried(k);
                // (A turn costs its own size at the least, and the rest are wider: none of them can be better.)
                if (Math.Abs(tried) >= best) break;
                double cost = Clear.PerMetre * InTheWay(near, count, pace, MeanWay(horse.Yaw, heading + tried, comesRound), halfLong, halfBroad, look, out _, out _) + Math.Abs(tried) + (tried * held < 0 ? Clear.Change : 0);
                if (cost < best - 1e-9)
                {
                    best = cost;
                    turn = tried;
                }
            }
            // What is still in its way then, body against body: it goes no faster than lets it pull up behind it, or before it.
            double most = double.PositiveInfinity;
            GridWorks works = world.Arena.Works != null ? FieldWorks.WorksOf(world.Memo, world.Arena) : null;
            double grip = works != null ? FieldWorks.GripAt(works, horse) : 1;
            InTheWay(near, count, pace, MeanWay(horse.Yaw, heading + turn, comesRound), halfLong, halfBroad, look, out double gap, out double along);
            if (gap < double.PositiveInfinity) most = Js.Max(0, along) + JsMath.Sqrt(2 * horse.Accel * FieldWorksSpec.Horses.Brake * grip * Js.Max(0, gap));
            return horse.Avoid = new Avoid { At = world.Time, Turn = turn, Speed = most };
        }

        /// <summary>What the others see of its way and its pace follows what it does, most of it within `Sees`.</summary>
        private static void SeenLater(Horse horse, double h)
        {
            double share = Js.Min(1, h / Clear.Sees), yaw = horse.SeenYaw ?? horse.Yaw, goes = horse.SeenSpeed ?? horse.Speed;
            horse.SeenYaw = yaw + share * JsMath.Atan2(JsMath.Sin(horse.Yaw - yaw), JsMath.Cos(horse.Yaw - yaw));
            horse.SeenSpeed = goes + share * (horse.Speed - goes);
        }

        /// <summary>Half a horse's length, nose to tail (m), and how far before its own middle that length's middle is.</summary>
        private static void BodyOf(Horse horse, out double half, out double middle)
        {
            double fore = double.NegativeInfinity, aft = double.PositiveInfinity;
            DogPart[] parts = horse.Shape.Parts;
            for (int i = 0; i < parts.Length; i++)
            {
                fore = Js.Max(fore, Js.Max(parts[i].A[0], parts[i].B[0]) + parts[i].Radius);
                aft = Js.Min(aft, Js.Min(parts[i].A[0], parts[i].B[0]) - parts[i].Radius);
            }
            half = (fore - aft) / 2 * horse.Withers;
            middle = (fore + aft) / 2 * horse.Withers;
        }

        /// <summary>Puts a body among those it reckons with, if it is near enough and in its sight; the list full, over the farthest if it is nearer.</summary>
        private static void Keep(Span<double> near, ref int count, double rx, double rz, double vx, double vz, double ox, double oz, double halfLong, double halfBroad, double room, double within, double cos, double sin)
        {
            double off = JsMath.Hypot(rx, rz);
            if (off > within || rx * cos + rz * sin < Clear.Blind * off) return;
            int at = count;
            if (count == Clear.Most)
            {
                double farthest = off;
                at = -1;
                for (int i = 0; i < count; i++)
                    if (near[i * Clear.Kept + 9] > farthest)
                    {
                        farthest = near[i * Clear.Kept + 9];
                        at = i;
                    }
                if (at < 0) return;
            }
            else count++;
            Span<double> kept = near.Slice(at * Clear.Kept, Clear.Kept);
            kept[0] = rx; kept[1] = rz; kept[2] = vx; kept[3] = vz; kept[4] = ox; kept[5] = oz; kept[6] = halfLong; kept[7] = halfBroad; kept[8] = room; kept[9] = off;
        }

        /// <summary>The way it goes on the whole while it looks ahead, if it turns now from `yaw` toward `to` and can come round `round` rad in that time: turning evenly, then straight on.</summary>
        private static double MeanWay(double yaw, double to, double round)
        {
            double off = JsMath.Atan2(JsMath.Sin(to - yaw), JsMath.Cos(to - yaw)), size = Math.Abs(off);
            return yaw + (size <= round ? off * (1 - size / Js.Max(1e-6, 2 * round)) : Js.Sign(off) * round / 2);
        }

        /// <summary>
        /// Going on along `way` at `pace`: by how much (m) the worst placed of the others comes nearer than the two bodies and the room between them ask, the later the less; and of those the bodies
        /// themselves would meet, how far (m) is left before the nearest and how fast (m/s) that one goes the same way.
        /// </summary>
        private static double InTheWay(Span<double> near, int count, double pace, double way, double halfLong, double halfBroad, double look, out double gap, out double along)
        {
            double cos = JsMath.Cos(way), sin = -JsMath.Sin(way), worst = 0;
            gap = double.PositiveInfinity;
            along = 0;
            for (int i = 0; i < count; i++)
            {
                Span<double> o = near.Slice(i * Clear.Kept, Clear.Kept);
                double ux = o[2] - cos * pace, uz = o[3] - sin * pace, squared = ux * ux + uz * uz;
                double nearing = -(o[0] * ux + o[1] * uz);
                // (Drawing apart: nothing to do about it.)
                if (nearing <= 0) continue;
                // (Reckoned to when they are nearest, though that be past its look, there counting for less and less: cut off at the look, a wide turn would seem to help by merely putting it off.)
                double when = Js.Min(2 * look, nearing / Js.Max(1e-9, squared));
                double mx = o[0] + ux * when, mz = o[1] + uz * when, miss = JsMath.Hypot(mx, mz);
                // How far each body reaches toward the other as they pass: along the line between their middles; the two on one line, across the way they close.
                double nx, nz;
                if (miss > 1e-3) { nx = mx / miss; nz = mz / miss; }
                else { double u = Js.Max(1e-9, JsMath.Sqrt(squared)); nx = -uz / u; nz = ux / u; }
                double bodies = Reaches(nx, nz, cos, sin, halfLong, halfBroad) + Reaches(nx, nz, o[4], o[5], o[6], o[7]);
                double nearer = bodies + o[8] - miss;
                if (nearer <= 0) continue;
                worst = Js.Max(worst, nearer * (1 - 0.5 * when / look));
                if (bodies <= miss) continue;
                double left = Js.Max(0, o[9] - Reaches(o[0] / Js.Max(1e-6, o[9]), o[1] / Js.Max(1e-6, o[9]), cos, sin, halfLong, halfBroad) - Reaches(o[0] / Js.Max(1e-6, o[9]), o[1] / Js.Max(1e-6, o[9]), o[4], o[5], o[6], o[7]));
                if (left >= gap) continue;
                gap = left;
                along = o[2] * cos + o[3] * sin;
            }
            return worst;
        }

        /// <summary>How far a body `halfLong` by `halfBroad` lying along (ox, oz) reaches the way (nx, nz).</summary>
        private static double Reaches(double nx, double nz, double ox, double oz, double halfLong, double halfBroad) =>
            halfLong * Math.Abs(nx * ox + nz * oz) + halfBroad * Math.Abs(nx * oz - nz * ox);
    }
}
