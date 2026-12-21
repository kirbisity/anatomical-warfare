using System;
using System.Collections.Generic;
using System.Globalization;

namespace Hacs.Viewer
{
    /// <summary>
    /// What stands in the camera's way, as the page's arm sees it (cameraarm.js: the `world` object). Positions are [x, y, z], in the JS's own axes.
    /// </summary>
    public interface ICameraWorld
    {
        /// <summary>How far a ball of <paramref name="radius"/>, set going from <paramref name="from"/> along the unit <paramref name="dir"/>, gets before it touches anything (up to <paramref name="length"/>).</summary>
        double Reach(double[] from, double[] dir, double length, double radius);

        /// <summary>Moves the start of the arm out of anything it is inside (a man against a wall); null when the world has no such thing (the JS's optional `world.pivot`).</summary>
        double[] Pivot(double[] point, double radius);

        /// <summary>Whether the world can say if a ball is free (the JS's optional `world.free`).</summary>
        bool HasFree { get; }

        /// <summary>Whether a ball of <paramref name="radius"/> at <paramref name="point"/> is free (only if <see cref="HasFree"/>).</summary>
        bool Free(double[] point, double radius);
    }

    /// <summary>
    /// The page's camera spring arm (src/cameraarm.js createArm), line for line, in doubles and the JS's operation order (doubles, yaw, pitch in radians; the
    /// camera stands at target + (cos pitch cos yaw, sin pitch, cos pitch sin yaw) * distance). A ball is swept from the man to the wanted camera and the
    /// camera stands short of what it touches; other directions are tried under `comfort`; every motion is a critically damped spring (FollowCam.Spring).
    /// Tests/Golden/cameraarm.json (unity/Tools~/golden/cameraarm.mjs) holds what the JS makes of scripted runs; CameraArmTests checks this against it.
    /// </summary>
    public sealed class CameraArm
    {
        // ---- ARM (cameraarm.js 31-70)
        public const double HardRadius = 0.3, Radius = 0.42, Held = 0.58;
        public const double Nearest = 0.45, Closest = 0.12;
        public const double Comfort = 3.2, TooClose = 1.3, CloseCost = 3;
        public static readonly double[] YawSteps = { 0.3, -0.3, 0.6, -0.6, 1.0, -1.0, 1.6, -1.6 };
        public static readonly double[] PitchSteps = { 0, 0.25, 0.5, -0.15, -0.3, -0.5 };
        public const double YawCost = 1.6, PitchUpCost = 2.5, PitchDownCost = 1.4;
        public const double Sticky = 0.6, Hold = 0.5;
        public const double PitchMin = -0.3, PitchMax = 1.0;
        public const double PullIn = 11, LetOut = 3, OutSpeed = 3, Quiet = 0.3;
        public const double TurnRate = 7, TurnSpeed = 3.5, TurnGuard = 0.3;
        public const double BlockRate = 18, BlockMost = 0.3;

        /// <summary>The wanted camera: <see cref="Distance"/> m from <see cref="Target"/> along yaw and pitch; <see cref="Subject"/> (null: the target) is what the arm is kept clear from.</summary>
        public struct Input
        {
            public double[] Target, Subject;
            public double Yaw, Pitch, Distance;
        }

        /// <summary>The camera that is clear: <see cref="Pulled"/> m shorter than wanted.</summary>
        public struct Result
        {
            public double[] Position;
            public double Yaw, Pitch, Distance, Pulled;
        }

        private sealed class Way
        {
            public double Dy, Dp, Low, High, Value;
            public string Key;
        }

        private const string Base = "0:0";

        // ---- the arm's state (the JS's `arm`)
        public bool Ready { get; private set; }
        public double Wanted { get; private set; }
        public double Deficit { get; private set; }
        public double DeficitV { get; private set; }
        public double Yaw { get; private set; }
        public double Pitch { get; private set; }
        public double YawV { get; private set; }
        public double PitchV { get; private set; }
        public double Slack { get; private set; }
        public string Key { get; private set; } = Base;
        public double Kept { get; private set; }
        public double Blocked { get; private set; }

        /// <summary>The next solve starts at once where the arm should be (a new place, a cut).</summary>
        public void Reset() => Ready = false;

        private static double Between(double value, double low, double high) => Math.Max(low, Math.Min(high, value));

        /// <summary>The unit vector from the look point to the camera.</summary>
        public static double[] Direction(double yaw, double pitch) => new[] { Math.Cos(pitch) * Math.Cos(yaw), Math.Sin(pitch), Math.Cos(pitch) * Math.Sin(yaw) };

        /// <summary>Where the camera stands at <paramref name="distance"/> from <paramref name="target"/> along yaw and pitch.</summary>
        public static double[] Position(double[] target, double yaw, double pitch, double distance)
        {
            double[] d = Direction(yaw, pitch);
            return new[] { target[0] + d[0] * distance, target[1] + d[1] * distance, target[2] + d[2] * distance };
        }

        /// <summary>V8's Math.hypot for three numbers (scaled by the largest, Kahan sum), so that it is the JS's bits.</summary>
        internal static double Hypot(double a, double b, double c)
        {
            double x = Math.Abs(a), y = Math.Abs(b), z = Math.Abs(c);
            double max = Math.Max(x, Math.Max(y, z));
            if (max == 0) return 0;
            double sum = 0, compensation = 0;
            foreach (double v in new[] { x, y, z })
            {
                double n = v / max;
                double summand = n * n - compensation;
                double preliminary = sum + summand;
                compensation = (preliminary - sum) - summand;
                sum = preliminary;
            }
            return Math.Sqrt(sum) * max;
        }

        private static string KeyOf(double dy, double dp) => dy.ToString("R", CultureInfo.InvariantCulture) + ":" + dp.ToString("R", CultureInfo.InvariantCulture);

        /// <summary>The score of a direction: the arm's length (up to `comfort`) less what it costs to turn away from the wanted view, the one kept favoured.</summary>
        private double Score(double length, double dy, double dp, string key, double comfort)
        {
            double useful = Math.Min(length, comfort);
            double shortBy = length < TooClose ? (TooClose - length) * CloseCost : 0;
            double turned = Math.Abs(dy) * YawCost + (dp > 0 ? dp * PitchUpCost : -dp * PitchDownCost);
            return useful - shortBy - turned + (key == Key ? Sticky : 0);
        }

        private delegate double ReachFn(double dy, double dp, double length, double radius);

        /// <summary>The best direction when the wanted one leaves less than `comfort`.</summary>
        private Way ChooseWay(ReachFn reach, double wanted, double lowAhead, double highAhead)
        {
            double comfort = Math.Min(wanted, Comfort);
            var best = new Way { Dy = 0, Dp = 0, Low = lowAhead, High = highAhead, Key = Base, Value = Score(lowAhead, 0, 0, Base, comfort) };
            Way kept = best.Key == Key ? best : null;
            foreach (double dp in PitchSteps)
            {
                for (int s = -1; s < YawSteps.Length; s++)
                {
                    double dy = s < 0 ? 0 : YawSteps[s];
                    if (dy == 0 && dp == 0) continue;
                    double length = Math.Min(wanted, reach(dy, dp, wanted, Radius));
                    string key = KeyOf(dy, dp);
                    var way = new Way { Dy = dy, Dp = dp, Low = length, High = length, Key = key, Value = Score(length, dy, dp, key, comfort) };
                    if (key == Key) kept = way;
                    if (way.Value > best.Value) best = way;
                }
            }
            if (kept != null && kept != best && Kept < Hold && kept.Low >= TooClose) best = kept;
            if (best.Key != Base) best.High = Math.Min(wanted, reach(best.Dy, best.Dp, wanted, Held));
            return best;
        }

        /// <summary>
        /// The camera that is clear of the world. <paramref name="free"/>: the player has the view in his hand (he is turning it): the arm only shortens, it does not choose another direction.
        /// <paramref name="world"/> null: nothing is in the way.
        /// </summary>
        public Result Solve(Input input, ICameraWorld world, double dt, bool free = false)
        {
            dt = Between(dt, 0, 0.1);
            double[] target = input.Target;
            double[] open = Position(target, input.Yaw, input.Pitch, input.Distance);
            if (world == null || !(input.Distance > 0)) return new Result { Position = open, Yaw = input.Yaw, Pitch = input.Pitch, Distance = input.Distance, Pulled = 0 };
            // The arm runs from the subject (the man: his chest) to the wanted camera, whatever the camera is looking at.
            double[] subject = input.Subject ?? target;
            double wanted = Hypot(open[0] - subject[0], open[1] - subject[1], open[2] - subject[2]);
            if (!(wanted > 1e-6)) return new Result { Position = open, Yaw = input.Yaw, Pitch = input.Pitch, Distance = input.Distance, Pulled = 0 };
            double yaw = Math.Atan2(open[2] - subject[2], open[0] - subject[0]);
            double pitch = Math.Asin(Between((open[1] - subject[1]) / wanted, -1, 1));
            double[] pivot = world.Pivot(subject, HardRadius) ?? subject;
            double PitchOf(double dp) => Between(pitch + dp, PitchMin, PitchMax);
            double Reach(double ddy, double ddp, double armLen, double ballRadius) => world.Reach(pivot, Direction(yaw + ddy, PitchOf(ddp)), armLen, ballRadius);

            // The wanted direction first: what is in the way of a ball just bigger than the arm's, and of the arm's own.
            var goal = new Way { Dy = 0, Dp = 0, Low = wanted, High = wanted, Key = Base };
            double held = Reach(0, 0, wanted, Held);
            if (held < wanted)
            {
                double low = Reach(0, 0, wanted, Radius);
                goal = new Way { Dy = 0, Dp = 0, Low = low, High = held, Key = Base };
                if (!free && (low < Math.Min(wanted, Comfort) || (Key != Base && Kept < Hold))) goal = ChooseWay(Reach, wanted, low, held);
            }

            // Smooth it. The arm's length is kept as how much shorter than wanted it is.
            double mustDeficit = Math.Max(0, wanted - goal.Low);
            double mayDeficit = Math.Max(0, wanted - goal.High);
            if (!Ready)
            {
                Ready = true; Wanted = wanted; Deficit = mustDeficit; DeficitV = 0; Yaw = goal.Dy; Pitch = goal.Dp; YawV = 0; PitchV = 0; Slack = 0; Key = goal.Key; Kept = 0; Blocked = 0;
            }
            else
            {
                Deficit = Math.Min(Deficit, Math.Max(0, wanted - Nearest));
                double growth = wanted - Wanted;
                if (growth > 0 && (Deficit > 1e-4 || goal.Low < wanted - 1e-4)) Deficit += growth;
                Kept = goal.Key == Key ? Kept + dt : 0;
                Key = goal.Key;
                bool inward = Deficit < mustDeficit - 1e-4;
                bool roomy = Deficit > mayDeficit + 1e-4;
                Slack = roomy && !inward ? Slack + dt : 0;
                if (inward)
                {
                    (Deficit, DeficitV) = FollowCam.Spring(Deficit, Math.Max(0, DeficitV), mustDeficit, PullIn, dt);
                }
                else if (Slack >= Quiet)
                {
                    (Deficit, DeficitV) = FollowCam.Spring(Deficit, Math.Min(0, DeficitV), mayDeficit, LetOut, dt);
                    DeficitV = Math.Max(DeficitV, -OutSpeed);
                }
                else if (Blocked == 0) DeficitV = 0;
                // The turn: towards the direction chosen, sprung, no faster than `turnSpeed`; a step that would cut the arm short is not taken.
                var (yawNext, yawV) = FollowCam.Spring(Yaw, YawV, goal.Dy, TurnRate, dt);
                var (pitchNext, pitchV) = FollowCam.Spring(Pitch, PitchV, goal.Dp, TurnRate, dt);
                double most = TurnSpeed * dt;
                double turnedYaw = Yaw + Between(yawNext - Yaw, -most, most);
                double turnedPitch = Pitch + Between(pitchNext - Pitch, -most, most);
                double len = Math.Max(Nearest, wanted - Deficit);
                double now = Reach(Yaw, Pitch, len, HardRadius);
                double next = Reach(turnedYaw, turnedPitch, len, HardRadius);
                if (next >= Math.Min(now, len) - TurnGuard || free)
                {
                    YawV = Between(yawV, -TurnSpeed, TurnSpeed);
                    PitchV = Between(pitchV, -TurnSpeed, TurnSpeed);
                    Yaw = turnedYaw;
                    Pitch = turnedPitch;
                }
                else
                {
                    YawV = 0;
                    PitchV = 0;
                }
            }

            // The last check: never in anything.
            double dy2 = Yaw;
            double dp2 = Pitch;
            double finalPitch = PitchOf(dp2);
            double[] direction = Direction(yaw + dy2, finalPitch);
            double[] At(double l) => new[] { pivot[0] + direction[0] * l, pivot[1] + direction[1] * l, pivot[2] + direction[2] * l };
            double length = Math.Max(Nearest, wanted - Deficit);
            double sight = Math.Max(Closest, Reach(dy2, dp2, length, HardRadius));
            if (sight < length - 1e-4)
            {
                Blocked += dt;
                if (world.HasFree && Blocked <= BlockMost)
                {
                    (Deficit, DeficitV) = FollowCam.Spring(Deficit, Math.Max(0, DeficitV), wanted - sight, BlockRate, dt);
                    length = Math.Max(Nearest, wanted - Deficit);
                }
                if (length > sight + 1e-4 && !(world.HasFree && world.Free(At(length), HardRadius) && Blocked <= BlockMost))
                {
                    length = sight;
                    Deficit = Math.Max(Deficit, wanted - length);
                    DeficitV = 0;
                }
            }
            else Blocked = 0;
            Wanted = wanted;
            return new Result { Position = At(length), Yaw = yaw + dy2, Pitch = finalPitch, Distance = length, Pulled = wanted - length };
        }
    }

    /// <summary>cameraarm.js roomWorld: a world from a test of where the camera may stand (the Colosseum's oval): the arm is walked out along its line and bisected where it leaves.</summary>
    public sealed class RoomWorld : ICameraWorld
    {
        private readonly Func<double, double, double, bool> room;

        /// <param name="room">room(x, z, y): true inside.</param>
        public RoomWorld(Func<double, double, double, bool> room) { this.room = room; }

        public bool HasFree => true;
        public bool Free(double[] point, double radius) => room(point[0], point[2], point[1]);
        public double[] Pivot(double[] point, double radius) => null;

        public double Reach(double[] from, double[] dir, double length, double radius)
        {
            bool At(double d) => room(from[0] + dir[0] * d, from[2] + dir[2] * d, from[1] + dir[1] * d);
            if (At(length)) return length;
            double inside = 0;
            double outside = length;
            for (int pass = 0; pass < 10; pass++)
            {
                double middle = (inside + outside) / 2;
                if (At(middle)) inside = middle;
                else outside = middle;
            }
            return inside;
        }
    }

    /// <summary>cameraarm.js joinWorlds: several worlds as one: the arm is as short as the shortest says, the look point moved out by each in turn; `free` only if each can say.</summary>
    public sealed class JoinedWorld : ICameraWorld
    {
        private readonly List<ICameraWorld> list = new List<ICameraWorld>();

        public JoinedWorld(params ICameraWorld[] worlds)
        {
            foreach (ICameraWorld world in worlds) if (world != null) list.Add(world);
        }

        public bool HasFree
        {
            get { foreach (ICameraWorld world in list) if (!world.HasFree) return false; return true; }
        }

        public bool Free(double[] point, double radius)
        {
            foreach (ICameraWorld world in list) if (!world.Free(point, radius)) return false;
            return true;
        }

        public double[] Pivot(double[] point, double radius)
        {
            double[] at = point;
            foreach (ICameraWorld world in list) at = world.Pivot(at, radius) ?? at;
            return at;
        }

        public double Reach(double[] from, double[] dir, double length, double radius)
        {
            double reach = length;
            foreach (ICameraWorld world in list) reach = Math.Min(reach, world.Reach(from, dir, reach, radius));
            return reach;
        }
    }

    /// <summary>
    /// occluders.js createVoxels: what stands in a place as a sparse grid of voxels (a triangle adds its area to the voxels it passes through; a voxel
    /// with enough surface in it is occupied) and posts (trees: one cylinder each). The caller feeds it <see cref="AddTriangle(double,double,double,double,double,double,double,double,double)"/>
    /// and <see cref="AddPost"/> (voxelsOfPlace reads a THREE scene and has no C# twin); the arm sweeps its ball through it. It knows no `free`.
    /// </summary>
    public sealed class OccluderGrid : ICameraWorld
    {
        // ---- OCCLUDERS (occluders.js 14-34)
        public const double Cell = 0.5, AreaMin = 0.06, Step = 0.2, Skip = 0.5;
        private const int Coarse = 4;
        private const double PostCell = 4;

        private readonly Dictionary<long, double> area = new Dictionary<long, double>();
        private readonly HashSet<long> coarse = new HashSet<long>();
        private readonly Dictionary<long, List<double[]>> posts = new Dictionary<long, List<double[]>>();
        private const double Inverse = 1 / Cell;

        public int Occupied { get; private set; }
        public int Posts { get; private set; }

        public bool HasFree => false;
        public bool Free(double[] point, double radius) => false;
        public double[] Pivot(double[] point, double radius) => null;

        private static long Key(long ix, long iy, long iz) => ((ix + 4096) * 8192 + (iz + 4096)) * 2048 + (iy + 1024);

        private void AddAt(double x, double y, double z, double amount)
        {
            long ix = (long)Math.Floor(x * Inverse);
            long iy = (long)Math.Floor(y * Inverse);
            long iz = (long)Math.Floor(z * Inverse);
            long k = Key(ix, iy, iz);
            area.TryGetValue(k, out double before);
            double total = before + amount;
            area[k] = total;
            if (total >= AreaMin && before < AreaMin)
            {
                Occupied++;
                long cx = (long)Math.Floor((double)ix / Coarse);
                long cy = (long)Math.Floor((double)iy / Coarse);
                long cz = (long)Math.Floor((double)iz / Coarse);
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) for (int c = -1; c <= 1; c++) coarse.Add(Key(cx + a, cy + b, cz + c));
            }
        }

        /// <summary>A triangle (three points), its area spread over the voxels it covers.</summary>
        public void AddTriangle(double[] t) => AddTriangle(t[0], t[1], t[2], t[3], t[4], t[5], t[6], t[7], t[8]);

        public void AddTriangle(double ax, double ay, double az, double bx, double by, double bz, double cx, double cy, double cz)
        {
            double ux = bx - ax, uy = by - ay, uz = bz - az;
            double vx = cx - ax, vy = cy - ay, vz = cz - az;
            double nx = uy * vz - uz * vy;
            double ny = uz * vx - ux * vz;
            double nz = ux * vy - uy * vx;
            double size = CameraArm.Hypot(nx, ny, nz) / 2;
            if (size < 1e-9) return;
            double longest2 = Math.Max(ux * ux + uy * uy + uz * uz, Math.Max(vx * vx + vy * vy + vz * vz, (cx - bx) * (cx - bx) + (cy - by) * (cy - by) + (cz - bz) * (cz - bz)));
            // Samples 0.6 of a voxel apart over the triangle (no voxel it crosses is missed), each with its share of the area.
            double gap = Cell * 0.6;
            double n = longest2 < gap * gap ? 1 : Math.Ceiling(Math.Sqrt(longest2) / gap);
            if (n == 1)
            {
                AddAt((ax + bx + cx) / 3, (ay + by + cy) / 3, (az + bz + cz) / 3, size);
                return;
            }
            double share = size / (n * n);
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n - i; j++)
                {
                    double s = (i + 1.0 / 3) / n;
                    double t = (j + 1.0 / 3) / n;
                    AddAt(ax + ux * s + vx * t, ay + uy * s + vy * t, az + uz * s + vz * t, share);
                    if (i + j < n - 1)
                    {
                        double s2 = (i + 2.0 / 3) / n;
                        double t2 = (j + 2.0 / 3) / n;
                        AddAt(ax + ux * s2 + vx * t2, ay + uy * s2 + vy * t2, az + uz * s2 + vz * t2, share);
                    }
                }
            }
        }

        /// <summary>A post: a vertical cylinder of <paramref name="radius"/> at (x, z) from height <paramref name="low"/> to <paramref name="high"/>.</summary>
        public void AddPost(double x, double z, double radius, double low, double high)
        {
            double reachOut = radius + 0.7;
            var post = new[] { x, z, radius, low, high };
            Posts++;
            long ix1 = (long)Math.Floor((x + reachOut) / PostCell), iz1 = (long)Math.Floor((z + reachOut) / PostCell);
            for (long ix = (long)Math.Floor((x - reachOut) / PostCell); ix <= ix1; ix++)
            {
                for (long iz = (long)Math.Floor((z - reachOut) / PostCell); iz <= iz1; iz++)
                {
                    long k = Key(ix, 0, iz);
                    if (posts.TryGetValue(k, out List<double[]> list)) list.Add(post);
                    else posts[k] = new List<double[]> { post };
                }
            }
        }

        /// <summary>A post's trunk, as a share of the post (the crown's 0.3 of its width), within these (m): what is solid of a tree whose crown a man stands under.</summary>
        public const double TrunkShare = 0.5, TrunkLeast = 0.15, TrunkMost = 0.6;

        /// <summary>The radius a post keeps against an arm that starts at (<paramref name="fromX"/>, <paramref name="fromZ"/>): its own, or, for a man standing under its crown (inside
        /// the post), its trunk's; 0 (nothing) for a man against the trunk itself.</summary>
        public static double PostRadius(double[] p, double fromX, double fromZ)
        {
            double dx = fromX - p[0], dz = fromZ - p[1], apart2 = dx * dx + dz * dz;
            if (apart2 >= p[2] * p[2]) return p[2];
            double trunk = Math.Min(p[2], Math.Max(TrunkLeast, Math.Min(TrunkMost, p[2] * TrunkShare)));
            return apart2 >= trunk * trunk ? trunk : 0;
        }

        /// <summary>Whether a ball of <paramref name="radius"/> at (x, y, z) touches an occupied voxel or a post.</summary>
        public bool Touches(double x, double y, double z, double radius) => Touches(x, y, z, radius, double.NaN, double.NaN);

        /// <summary>
        /// <see cref="Touches(double,double,double,double)"/> for an arm that starts at (<paramref name="fromX"/>, <paramref name="fromZ"/>) (NaN: nowhere): a post the start stands
        /// inside is a crown over the man, open, and only its trunk is in the way (<see cref="PostRadius"/>). (12-21: the page's battles keep their trees off the floor, so its
        /// arm never starts inside a post; the wood's stand on it, and a man under a pine's 1.6 m post had every way out blocked at the arm's first half metre: the camera
        /// sat in his back, Shiroyama's hand-off to Tokunaga a view of the grass. occluders.js's own rule for the start of the arm, OCCLUDERS.skip: the look point is by
        /// the man and may stand against a wall, so nothing counts there.)
        /// </summary>
        public bool Touches(double x, double y, double z, double radius, double fromX, double fromZ)
        {
            if (posts.TryGetValue(Key((long)Math.Floor(x / PostCell), 0, (long)Math.Floor(z / PostCell)), out List<double[]> found))
            {
                foreach (double[] p in found)
                {
                    double pr = double.IsNaN(fromX) ? p[2] : PostRadius(p, fromX, fromZ);
                    if (pr <= 0) continue;
                    double dx0 = x - p[0], dz0 = z - p[1], reachSum = pr + radius;
                    if (y > p[3] - radius && y < p[4] + radius && dx0 * dx0 + dz0 * dz0 < reachSum * reachSum) return true;
                }
            }
            long fx = (long)Math.Floor(x * Inverse);
            long fy = (long)Math.Floor(y * Inverse);
            long fz = (long)Math.Floor(z * Inverse);
            if (!coarse.Contains(Key((long)Math.Floor((double)fx / Coarse), (long)Math.Floor((double)fy / Coarse), (long)Math.Floor((double)fz / Coarse)))) return false;
            long x1 = (long)Math.Floor((x + radius) * Inverse);
            long y1 = (long)Math.Floor((y + radius) * Inverse);
            long z1 = (long)Math.Floor((z + radius) * Inverse);
            double r2 = radius * radius;
            for (long ix = (long)Math.Floor((x - radius) * Inverse); ix <= x1; ix++)
            {
                double dx = Math.Max(ix * Cell - x, Math.Max(0, x - (ix + 1) * Cell));
                for (long iy = (long)Math.Floor((y - radius) * Inverse); iy <= y1; iy++)
                {
                    double dy = Math.Max(iy * Cell - y, Math.Max(0, y - (iy + 1) * Cell));
                    for (long iz = (long)Math.Floor((z - radius) * Inverse); iz <= z1; iz++)
                    {
                        double dz = Math.Max(iz * Cell - z, Math.Max(0, z - (iz + 1) * Cell));
                        if (dx * dx + dy * dy + dz * dz < r2 && area.TryGetValue(Key(ix, iy, iz), out double a) && a >= AreaMin) return true;
                    }
                }
            }
            return false;
        }

        /// <summary>How far a ball goes along <paramref name="dir"/> from <paramref name="from"/> before it touches the scenery (<paramref name="length"/> if never).</summary>
        public double Reach(double[] from, double[] dir, double length, double radius)
        {
            double clear = Math.Min(Skip, length);
            double hit;
            for (double along = clear + Step; ; along += Step)
            {
                double s = Math.Min(along, length);
                if (Touches(from[0] + dir[0] * s, from[1] + dir[1] * s, from[2] + dir[2] * s, radius, from[0], from[2]))
                {
                    hit = s;
                    break;
                }
                clear = s;
                if (s >= length) return length;
            }
            // Between the last clear sample and the one that touched: bisected.
            double high = hit;
            for (int pass = 0; pass < 5; pass++)
            {
                double middle = (clear + high) / 2;
                if (Touches(from[0] + dir[0] * middle, from[1] + dir[1] * middle, from[2] + dir[2] * middle, radius, from[0], from[2])) high = middle;
                else clear = middle;
            }
            return clear;
        }
    }
}
