using System;

namespace Hacs.Viewer
{
    /// <summary>What a flag is made of: what a square metre weighs dry (kg), how hard it is to fold and to skew (N/m between points of it: silk folds at a breath, painted cloth stands like card), how much of its own weight it takes up in water.</summary>
    public readonly struct FlagStuff
    {
        public FlagStuff(float weight, float fold, float skew, float soak) { Weight = weight; Fold = fold; Skew = skew; Soak = soak; }
        public float Weight { get; }
        public float Fold { get; }
        public float Skew { get; }
        public float Soak { get; }

        /// <summary>Habotai-weight silk: the nobori, the sashimono, a knight's pennon, Chinese command flags.</summary>
        public static readonly FlagStuff Silk = new FlagStuff(0.07f, 0.4f, 4f, 0.9f);
        /// <summary>Plain linen: most painted banners' ground before the paint, a vexillum.</summary>
        public static readonly FlagStuff Linen = new FlagStuff(0.19f, 2.5f, 18f, 1.1f);
        /// <summary>Worsted bunting: ships' and forts' ensigns, regimental colours' plainer kin.</summary>
        public static readonly FlagStuff Wool = new FlagStuff(0.16f, 1.2f, 10f, 1.5f);
        /// <summary>Cloth sized and painted in oil on both faces: a great heraldic banner.</summary>
        public static readonly FlagStuff Painted = new FlagStuff(0.36f, 25f, 90f, 0.35f);

        /// <summary>The stuff of that name (the armies' flags' table), linen for any other.</summary>
        public static FlagStuff Named(string name) => name == "silk" ? Silk : name == "wool" ? Wool : name == "painted" ? Painted : Linen;
    }

    /// <summary>How the cloth is held: along its staff; or along its staff and along a bar at its top (the nobori, the vexillum hung from its bar has <see cref="Bar"/> alone).</summary>
    public enum FlagHold { Staff, StaffAndBar, Bar }

    /// <summary>
    /// Where the cloth is held this frame, in the world (m, y up): its top corner at the staff, the unit way down the staff from there, and the unit way the
    /// top edge leaves the staff (the bar's way where there is a bar; elsewhere only where the cloth is laid when it is made).
    /// </summary>
    public struct FlagPose
    {
        public float X, Y, Z, DownX, DownY, DownZ, OutX, OutY, OutZ;
    }

    /// <summary>The air at the flag: its speed (m/s, the place's wind with its gusts as the shared wind gives it), how wet the cloth is (0..1), how frozen (0..1), the fight's time (s).</summary>
    public struct FlagAir
    {
        public float X, Y, Z, Wet, Frost, Time;
    }

    /// <summary>What the cloth may not pass: the ground under it, the staff, and round bodies (a man's trunk and limbs as capsules: ax ay az bx by bz r, seven floats each).</summary>
    public sealed class FlagBodies
    {
        public float Ground;
        public float StaffRadius = 0.016f;
        public float[] Capsules = new float[0];
        public int Count;
    }

    /// <summary>
    /// A flag as a piece of cloth: a small grid of points held where the flag is held, moved by its weight, by the air against its face (the wind, and the
    /// air it is carried and swung through: there is no other source of its motion than the difference between the air's speed and its own), by its own
    /// stiffness, and stopped by the ground, the staff and bodies. Drawing only: nothing of the fight reads it. Plain arrays and arithmetic (no engine
    /// types), so one flag is stepped on any thread; nothing is allocated after it is made.
    /// The grid is `Across` points from the staff to the fly and `Down` points from the top edge to the bottom; a pennon narrows to the fly by `taper`.
    /// </summary>
    public sealed class FlagCloth
    {
        public readonly int Across, Down;
        public readonly float Width, Height, Taper;
        public readonly FlagHold Hold;
        public readonly FlagStuff Stuff;
        /// <summary>The points now (x y z each), row by row from the top, each row from the staff out.</summary>
        public readonly float[] At;
        /// <summary>The points' unit normals (as of the last step).</summary>
        public readonly float[] Normal;
        private readonly float[] _before, _was, _rest, _share, _load;
        /// <summary>How much shorter than the cloth the hold is (0..0.15): a cloth tied on by loops has play along staff and bar, and bellies.</summary>
        public readonly float Slack;
        private readonly bool[] _held;
        private readonly float[] _phase = new float[8];
        private FlagPose _pose;
        private bool _laid;
        private float _still;
        private bool[] _through = new bool[0];
        /// <summary>The fastest point's speed over the last frame stepped (m/s, its three axes summed).</summary>
        public float Creep { get; private set; }

        /// <summary>The air's weight (kg/m³), the push of air square on cloth and its rub along it (coefficients).</summary>
        public const float AirWeight = 1.2f, Square = 1.25f, Along = 0.04f;
        /// <summary>How unsteady the air is behind a staff and along a flying cloth, as a share of its speed (a flag's own flutter: the cloth and the air throw each other, from a light wind up); how fast its eddies travel, as a share of its speed (no faster than the cloth can follow).</summary>
        public const float Eddy = 0.9f, EddyPace = 0.65f;
        /// <summary>Cloth lies this far (m) off the ground and off bodies; how much of its slide the ground takes a second.</summary>
        public const float Thick = 0.012f, GroundRub = 9f;

        /// <summary><paramref name="hem"/>: the weight of its lower edge (kg a metre: a fringe, a weighted hem, a bar), over the cloth's own.</summary>
        public FlagCloth(float width, float height, float taper, FlagHold hold, FlagStuff stuff, int across, int down, int seed, float hem = 0, float slack = 0)
        {
            Width = width; Height = height; Taper = Math.Min(0.94f, Math.Max(0f, taper)); Hold = hold; Stuff = stuff;
            Across = Math.Max(2, across); Down = Math.Max(2, down); Slack = Math.Min(0.15f, Math.Max(0f, slack));
            int n = Across * Down;
            At = new float[n * 3]; Normal = new float[n * 3]; _before = new float[n * 3]; _was = new float[n * 3]; _rest = new float[n * 2]; _share = new float[n]; _load = new float[n]; _held = new bool[n];
            for (int j = 0; j < Down; j++)
                for (int i = 0; i < Across; i++)
                {
                    int p = j * Across + i;
                    float fx = i / (float)(Across - 1), fy = j / (float)(Down - 1), narrow = 1 - Taper * fx;
                    _rest[p * 2] = fx * Width;
                    _rest[p * 2 + 1] = (0.5f + (fy - 0.5f) * narrow) * Height;
                    // its share of the cloth's area (an edge point half, a corner a quarter)
                    _share[p] = Width / (Across - 1) * (Height * narrow / (Down - 1)) * (i == 0 || i == Across - 1 ? 0.5f : 1) * (j == 0 || j == Down - 1 ? 0.5f : 1);
                    _held[p] = (i == 0 && hold != FlagHold.Bar) || (j == 0 && hold != FlagHold.Staff);
                    // (how many times the bare cloth's weight this point carries: the hem's on the lowest row)
                    _load[p] = 1 + (j == Down - 1 ? hem * (Width / (Across - 1)) * (i == 0 || i == Across - 1 ? 0.5f : 1) / (_share[p] * stuff.Weight) : 0);
                }
            // (each flag its own eddies: no two in step)
            uint s = (uint)seed * 2654435761u + 12345u;
            for (int k = 0; k < _phase.Length; k++) { s = s * 1664525u + 1013904223u; _phase[k] = (s >> 8) / 16777216f * 6.2831853f; }
        }

        public int Points => Across * Down;

        /// <summary>The cloth laid anew, hanging flat in its own plane from where it is held.</summary>
        public void Lay(in FlagPose pose)
        {
            _pose = pose;
            for (int p = 0; p < Points; p++)
            {
                Place(pose, p, out float x, out float y, out float z);
                // (no cloth is a perfect plane: a few millimetres off it, each flag its own way, or a sheet edge-on to its weight would stand like a board)
                float off = _held[p] ? 0 : 0.004f * (float)Math.Sin(_phase[7] + 5.1f * _rest[p * 2] / Width + 3.3f * _rest[p * 2 + 1] / Height);
                x += (pose.OutY * pose.DownZ - pose.OutZ * pose.DownY) * off; y += (pose.OutZ * pose.DownX - pose.OutX * pose.DownZ) * off; z += (pose.OutX * pose.DownY - pose.OutY * pose.DownX) * off;
                At[p * 3] = _before[p * 3] = x; At[p * 3 + 1] = _before[p * 3 + 1] = y; At[p * 3 + 2] = _before[p * 3 + 2] = z;
            }
            _laid = true;
            _still = 0;
        }

        /// <summary>The whole cloth carried, as it hangs, to where <paramref name="pose"/> now holds it (a flag that was out of view and has gone on meanwhile):
        /// moved by the hold's shift, turned by nothing; the next step swings it round if the staff has turned.</summary>
        public void Carry(in FlagPose pose)
        {
            if (!_laid) return;
            float dx = pose.X - _pose.X, dy = pose.Y - _pose.Y, dz = pose.Z - _pose.Z;
            for (int p = 0; p < Points; p++)
            {
                At[p * 3] += dx; At[p * 3 + 1] += dy; At[p * 3 + 2] += dz;
                _before[p * 3] += dx; _before[p * 3 + 1] += dy; _before[p * 3 + 2] += dz;
            }
            _pose.X = pose.X; _pose.Y = pose.Y; _pose.Z = pose.Z;
            _still = 0;
        }

        private void Place(in FlagPose pose, int p, out float x, out float y, out float z)
        {
            float u = _rest[p * 2] * (1 - Slack), v = _rest[p * 2 + 1] * (1 - Slack);
            x = pose.X + pose.OutX * u + pose.DownX * v; y = pose.Y + pose.OutY * u + pose.DownY * v; z = pose.Z + pose.OutZ * u + pose.DownZ * v;
        }

        /// <summary>
        /// The cloth moved on by <paramref name="seconds"/> in <paramref name="steps"/> steps, held at <paramref name="pose"/> by the end (the hold moves evenly there from where it was:
        /// the staff's swing and the bearer's run reach the cloth through it). False: it lay still and was left so (nothing held moved, no air to speak of).
        /// </summary>
        public bool Step(float seconds, int steps, in FlagPose pose, in FlagAir air, FlagBodies bodies)
        {
            if (!_laid) Lay(pose);
            if (!(seconds > 0)) return false;
            float moved = Math.Abs(pose.X - _pose.X) + Math.Abs(pose.Y - _pose.Y) + Math.Abs(pose.Z - _pose.Z) + Math.Abs(pose.DownX - _pose.DownX) + Math.Abs(pose.DownY - _pose.DownY) + Math.Abs(pose.DownZ - _pose.DownZ)
                + Math.Abs(pose.OutX - _pose.OutX) + Math.Abs(pose.OutY - _pose.OutY) + Math.Abs(pose.OutZ - _pose.OutZ);
            float wind = (float)Math.Sqrt(air.X * air.X + air.Y * air.Y + air.Z * air.Z);
            // (asleep: a second and more with no point faster than a slow creep, held still, in dead air)
            if (moved < 1e-5f && wind < 0.15f && _still > 1f) return false;
            steps = Math.Max(1, steps);
            float h = seconds / steps;
            FlagPose from = _pose;
            float fastest = 0;
            Array.Copy(At, _was, At.Length);
            for (int step = 0; step < steps; step++)
            {
                float t = (step + 1f) / steps;
                FlagPose now = Between(from, pose, t);
                Move(h, now, air, wind, air.Time + seconds * (t - 1));
                Hold_(now);
                Bind(h, air);
                Stop(h, now, bodies);
            }
            // (how far it in fact came over the whole frame: a point trembling in place under its own weight has gone nowhere)
            for (int q = 0; q < At.Length; q += 3)
                fastest = Math.Max(fastest, (Math.Abs(At[q] - _was[q]) + Math.Abs(At[q + 1] - _was[q + 1]) + Math.Abs(At[q + 2] - _was[q + 2])) / seconds);
            _pose = pose;
            Creep = fastest;
            _still = fastest < 0.03f ? _still + seconds : 0;
            return true;
        }

        private static FlagPose Between(in FlagPose a, in FlagPose b, float t)
        {
            FlagPose p;
            p.X = a.X + (b.X - a.X) * t; p.Y = a.Y + (b.Y - a.Y) * t; p.Z = a.Z + (b.Z - a.Z) * t;
            p.DownX = a.DownX + (b.DownX - a.DownX) * t; p.DownY = a.DownY + (b.DownY - a.DownY) * t; p.DownZ = a.DownZ + (b.DownZ - a.DownZ) * t;
            p.OutX = a.OutX + (b.OutX - a.OutX) * t; p.OutY = a.OutY + (b.OutY - a.OutY) * t; p.OutZ = a.OutZ + (b.OutZ - a.OutZ) * t;
            float d = (float)Math.Sqrt(p.DownX * p.DownX + p.DownY * p.DownY + p.DownZ * p.DownZ), o = (float)Math.Sqrt(p.OutX * p.OutX + p.OutY * p.OutY + p.OutZ * p.OutZ);
            if (d > 1e-6f) { p.DownX /= d; p.DownY /= d; p.DownZ /= d; }
            if (o > 1e-6f) { p.OutX /= o; p.OutY /= o; p.OutZ /= o; }
            return p;
        }

        /// <summary>Weight and air on every free point, then its move; the fastest point's speed.</summary>
        private float Move(float h, in FlagPose pose, in FlagAir air, float wind, float time)
        {
            Normals();
            // a square metre's weight now: wet cloth carries water, frozen cloth its ice
            float weight = Stuff.Weight * (1 + Stuff.Soak * air.Wet) * (1 + 0.25f * air.Frost);
            float square0 = 0.5f * AirWeight * Square / weight, along0 = 0.5f * AirWeight * Along / weight;
            // the eddies' way: across the wind, level, and a part up and down
            float cx = -air.Z, cz = air.X, level = (float)Math.Sqrt(cx * cx + cz * cz);
            if (level > 1e-4f) { cx /= level; cz /= level; } else { cx = pose.OutZ; cz = -pose.OutX; }
            float pace = Math.Min(wind * EddyPace, 2.2f + 0.25f * wind), fastest = 0, flutter = Eddy * Math.Min(1f, Math.Max(0f, (wind - 1.5f) / 3.5f));
            for (int j = 0; j < Down; j++)
                for (int i = 0; i < Across; i++)
                {
                    int p = j * Across + i, q = p * 3;
                    if (_held[p]) continue;
                    float square = square0 / _load[p], along = along0 / _load[p];
                    float vx = (At[q] - _before[q]) / h, vy = (At[q + 1] - _before[q + 1]) / h, vz = (At[q + 2] - _before[q + 2]) / h;
                    vy -= 9.81f * h;
                    // the air here: the wind, and its eddies shed at the staff and carried down the cloth at their own pace (three sizes, none a multiple of another, slowly swelling and dying)
                    float s = _rest[q / 3 * 2] , e = 0;
                    if (wind > 0.05f)
                    {
                        float out_ = s / Math.Max(0.2f, Width), down = _rest[p * 2 + 1] / Math.Max(0.2f, Height);
                        e = (float)(Math.Sin(6.2831853f * (s - pace * time) / (0.75f * Width + 0.2f) + _phase[0] + 0.9f * down) * (0.6f + 0.4f * Math.Sin(0.37f * time + _phase[3]))
                            + 0.7f * Math.Sin(6.2831853f * (s - pace * time) / (0.42f * Width + 0.12f) + _phase[1] - 1.7f * down) * (0.55f + 0.45f * Math.Sin(0.61f * time + _phase[4]))
                            + 0.45f * Math.Sin(6.2831853f * (s - pace * time) / (0.27f * Width + 0.1f) + _phase[2] + 2.9f * down) * (0.5f + 0.5f * Math.Sin(1.13f * time + _phase[5])));
                        // (in a strong wind the free edge cracks: a fine, fast ripple that is nothing at the staff and all at the fly; only a fine cloth can show it)
                        if (Across >= 15 && wind > 6f)
                            e += Math.Min(1f, (wind - 6f) / 8f) * 1.1f * out_ * out_ * (float)(Math.Sin(6.2831853f * (s - 0.9f * pace * time) / (0.18f * Width + 0.08f) + _phase[7] + 4.3f * down) * (0.5f + 0.5f * Math.Sin(2.3f * time + _phase[6])));
                        e *= flutter * wind * (0.15f + 0.85f * out_);
                    }
                    float rise = 0.35f * e * (float)Math.Sin(0.83f * time + _phase[6] + 2.1f * s);
                    float ux = air.X + cx * e - vx, uy = air.Y + rise - vy, uz = air.Z + cz * e - vz;
                    float nx = Normal[q], ny = Normal[q + 1], nz = Normal[q + 2];
                    // square on the cloth: the air's push grows with the square of the speed between them; taken so that a step never passes the air's own speed
                    float across = ux * nx + uy * ny + uz * nz, k = square * Math.Abs(across) * h, take = across * k / (1 + k);
                    float tx = ux - nx * across, ty = uy - ny * across, tz = uz - nz * across, slide = (float)Math.Sqrt(tx * tx + ty * ty + tz * tz), r = along * slide * h, rub = r / (1 + r);
                    vx += nx * take + tx * rub; vy += ny * take + ty * rub; vz += nz * take + tz * rub;
                    float speed = (float)Math.Sqrt(vx * vx + vy * vy + vz * vz);
                    if (speed > 30f) { float c = 30f / speed; vx *= c; vy *= c; vz *= c; speed = 30f; }
                    if (speed > fastest) fastest = speed;
                    _before[q] = At[q]; _before[q + 1] = At[q + 1]; _before[q + 2] = At[q + 2];
                    At[q] += vx * h; At[q + 1] += vy * h; At[q + 2] += vz * h;
                }
            return fastest;
        }

        /// <summary>The points' normals made anew from where they now are (a step makes them as it begins: after it, or for a cloth just laid, they are a step old or none).</summary>
        public void Renormal() => Normals();

        private void Normals()
        {
            for (int j = 0; j < Down; j++)
                for (int i = 0; i < Across; i++)
                {
                    int a = (j * Across + Math.Max(0, i - 1)) * 3, b = (j * Across + Math.Min(Across - 1, i + 1)) * 3, c = (Math.Max(0, j - 1) * Across + i) * 3, d = (Math.Min(Down - 1, j + 1) * Across + i) * 3;
                    float ox = At[b] - At[a], oy = At[b + 1] - At[a + 1], oz = At[b + 2] - At[a + 2], dx = At[d] - At[c], dy = At[d + 1] - At[c + 1], dz = At[d + 2] - At[c + 2];
                    float nx = oy * dz - oz * dy, ny = oz * dx - ox * dz, nz = ox * dy - oy * dx, l = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    int q = (j * Across + i) * 3;
                    if (l > 1e-9f) { Normal[q] = nx / l; Normal[q + 1] = ny / l; Normal[q + 2] = nz / l; }
                }
        }

        private void Hold_(in FlagPose pose)
        {
            for (int p = 0; p < Points; p++)
            {
                if (!_held[p]) continue;
                Place(pose, p, out float x, out float y, out float z);
                At[p * 3] = _before[p * 3] = x; At[p * 3 + 1] = _before[p * 3 + 1] = y; At[p * 3 + 2] = _before[p * 3 + 2] = z;
            }
        }

        /// <summary>The cloth's own shape: its threads do not stretch, it skews and folds as easily as its stuff does, and no point is further from where it is held than the cloth is long.</summary>
        private void Bind(float h, in FlagAir air)
        {
            float weight = Stuff.Weight * (1 + Stuff.Soak * air.Wet) * (1 + 0.25f * air.Frost);
            // (a spring of k N/m between two points gives way by 1 / (k h²) beside their own lightness: frozen cloth folds like card, wet cloth a little easier than dry)
            float skew = 1 / (Stuff.Skew * (1 + 6 * air.Frost) * h * h), fold = 1 / (Stuff.Fold * (1 + 40 * air.Frost) * (1 - 0.3f * air.Wet) * h * h);
            for (int pass = 0, passes = Across >= 15 ? 5 : 3; pass < passes; pass++)
            {
                if (pass == 0)
                    for (int j = 0; j < Down; j++)
                        for (int i = 0; i < Across; i++)
                        {
                            int p = j * Across + i;
                            if (i + 1 < Across && j + 1 < Down) { Tie(p, p + Across + 1, weight, skew, false); Tie(p + 1, p + Across, weight, skew, false); }
                            if (i + 2 < Across) Tie(p, p + 2, weight, fold, false);
                            if (j + 2 < Down) Tie(p, p + 2 * Across, weight, fold, false);
                        }
                for (int j = 0; j < Down; j++)
                    for (int i = 0; i < Across; i++)
                    {
                        int p = j * Across + i;
                        if (i + 1 < Across) Tie(p, p + 1, weight, 0, false);
                        if (j + 1 < Down) Tie(p, p + Across, weight, 0, false);
                    }
                Reach(weight);
            }
        }

        /// <summary>Held to its length from the hold, whatever else was asked of it: cloth is not rubber.</summary>
        private void Reach(float weight)
        {
            for (int j = 0; j < Down; j++)
                for (int i = 0; i < Across; i++)
                {
                    int p = j * Across + i;
                    if (_held[p]) continue;
                    if (Hold != FlagHold.Bar) Tie(j * Across, p, weight, 0, true);
                    if (Hold != FlagHold.Staff) Tie(i, p, weight, 0, true);
                }
        }

        /// <summary>Two points drawn to their distance in the cloth, as far as `give` lets them (0: wholly; `most`: only when further apart than that).</summary>
        private void Tie(int a, int b, float weight, float give, bool most)
        {
            float ru = _rest[b * 2] - _rest[a * 2], rv = _rest[b * 2 + 1] - _rest[a * 2 + 1], rest = (float)Math.Sqrt(ru * ru + rv * rv);
            int qa = a * 3, qb = b * 3;
            float dx = At[qb] - At[qa], dy = At[qb + 1] - At[qa + 1], dz = At[qb + 2] - At[qa + 2], d = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (d < 1e-9f || (most && d <= rest)) return;
            float wa = _held[a] ? 0 : 1 / (_share[a] * weight * _load[a]), wb = _held[b] ? 0 : 1 / (_share[b] * weight * _load[b]), w = wa + wb;
            if (w <= 0) return;
            float c = (d - rest) / (d * (w + give));
            At[qa] += dx * c * wa; At[qa + 1] += dy * c * wa; At[qa + 2] += dz * c * wa;
            At[qb] -= dx * c * wb; At[qb + 1] -= dy * c * wb; At[qb + 2] -= dz * c * wb;
        }

        /// <summary>The ground, the staff and the bodies: a point in one is put on its surface, and on the ground loses its slide.</summary>
        private void Stop(float h, in FlagPose pose, FlagBodies bodies)
        {
            if (bodies == null) return;
            float floor = bodies.Ground + Thick, rub = Math.Min(1f, GroundRub * h);
            // the staff: from a little above the cloth's top to well below it
            float reach = Height + 1.2f;
            float sax = pose.X - pose.DownX * 0.1f, say = pose.Y - pose.DownY * 0.1f, saz = pose.Z - pose.DownZ * 0.1f;
            float sbx = pose.X + pose.DownX * reach, sby = pose.Y + pose.DownY * reach, sbz = pose.Z + pose.DownZ * reach;
            // (a body the staff lies through holds the cloth's own edge inside it: that body stops none of this cloth, which would be torn between the two)
            if (_through.Length < bodies.Count) _through = new bool[bodies.Count];
            for (int c = 0; c < bodies.Count; c++)
            {
                int k = c * 7;
                _through[c] = false;
                for (int p = 0; p < Points && !_through[c]; p++)
                    if (_held[p]) _through[c] = In(p * 3, bodies.Capsules[k], bodies.Capsules[k + 1], bodies.Capsules[k + 2], bodies.Capsules[k + 3], bodies.Capsules[k + 4], bodies.Capsules[k + 5], bodies.Capsules[k + 6]);
            }
            for (int p = 0; p < Points; p++)
            {
                if (_held[p]) continue;
                int q = p * 3;
                if (bodies.StaffRadius > 0) Out(q, sax, say, saz, sbx, sby, sbz, bodies.StaffRadius + Thick * 0.5f);
                for (int c = 0; c < bodies.Count; c++)
                {
                    int k = c * 7;
                    if (_through[c]) continue;
                    // (on a body it loses its slide as on the ground: cloth does not run off a man like water)
                    if (Out(q, bodies.Capsules[k], bodies.Capsules[k + 1], bodies.Capsules[k + 2], bodies.Capsules[k + 3], bodies.Capsules[k + 4], bodies.Capsules[k + 5], bodies.Capsules[k + 6] + Thick))
                    {
                        _before[q] += (At[q] - _before[q]) * rub; _before[q + 1] += (At[q + 1] - _before[q + 1]) * rub; _before[q + 2] += (At[q + 2] - _before[q + 2]) * rub;
                    }
                }
                if (At[q + 1] < floor)
                {
                    At[q + 1] = floor;
                    if (_before[q + 1] < floor) _before[q + 1] = floor;
                    _before[q] += (At[q] - _before[q]) * rub; _before[q + 2] += (At[q + 2] - _before[q + 2]) * rub;
                }
            }
        }

        private bool In(int q, float ax, float ay, float az, float bx, float by, float bz, float radius)
        {
            float ex = bx - ax, ey = by - ay, ez = bz - az, ee = ex * ex + ey * ey + ez * ez;
            float px = At[q] - ax, py = At[q + 1] - ay, pz = At[q + 2] - az;
            float t = ee > 1e-9f ? Math.Max(0f, Math.Min(1f, (px * ex + py * ey + pz * ez) / ee)) : 0;
            float dx = px - ex * t, dy = py - ey * t, dz = pz - ez * t;
            return dx * dx + dy * dy + dz * dz < radius * radius;
        }

        private bool Out(int q, float ax, float ay, float az, float bx, float by, float bz, float radius)
        {
            float ex = bx - ax, ey = by - ay, ez = bz - az, ee = ex * ex + ey * ey + ez * ez;
            float px = At[q] - ax, py = At[q + 1] - ay, pz = At[q + 2] - az;
            float t = ee > 1e-9f ? Math.Max(0f, Math.Min(1f, (px * ex + py * ey + pz * ez) / ee)) : 0;
            float dx = px - ex * t, dy = py - ey * t, dz = pz - ez * t, d2 = dx * dx + dy * dy + dz * dz;
            if (d2 >= radius * radius) return false;
            float d = (float)Math.Sqrt(d2);
            // (at the very middle: up and out)
            if (d < 1e-6f) { dx = 0; dy = 1; dz = 0; d = 1; }
            float push = (radius - d) / d;
            At[q] += dx * push; At[q + 1] += dy * push; At[q + 2] += dz * push;
            return true;
        }

        /// <summary>This cloth's shape and motion given to another of a different fineness (the same flag drawn nearer or farther): each of its points placed in this one's grid.</summary>
        public void GiveTo(FlagCloth other)
        {
            for (int j = 0; j < other.Down; j++)
                for (int i = 0; i < other.Across; i++)
                {
                    float fi = i / (float)(other.Across - 1) * (Across - 1), fj = j / (float)(other.Down - 1) * (Down - 1);
                    int i0 = Math.Min(Across - 2, (int)fi), j0 = Math.Min(Down - 2, (int)fj);
                    float a = fi - i0, b = fj - j0;
                    int p = (j * other.Across + i) * 3, p00 = (j0 * Across + i0) * 3, p10 = p00 + 3, p01 = p00 + Across * 3, p11 = p01 + 3;
                    for (int axis = 0; axis < 3; axis++)
                    {
                        other.At[p + axis] = (At[p00 + axis] * (1 - a) + At[p10 + axis] * a) * (1 - b) + (At[p01 + axis] * (1 - a) + At[p11 + axis] * a) * b;
                        other._before[p + axis] = (_before[p00 + axis] * (1 - a) + _before[p10 + axis] * a) * (1 - b) + (_before[p01 + axis] * (1 - a) + _before[p11 + axis] * a) * b;
                    }
                }
            other._pose = _pose;
            other._laid = true;
            other._still = 0;
        }

        /// <summary>The longest any thread of the cloth is now, over its own length (1: unstretched).</summary>
        public float Stretch()
        {
            float most = 0;
            for (int j = 0; j < Down; j++)
                for (int i = 0; i < Across; i++)
                {
                    int p = j * Across + i;
                    if (i + 1 < Across) most = Math.Max(most, Ratio(p, p + 1));
                    if (j + 1 < Down) most = Math.Max(most, Ratio(p, p + Across));
                }
            return most;
        }

        private float Ratio(int a, int b)
        {
            float ru = _rest[b * 2] - _rest[a * 2], rv = _rest[b * 2 + 1] - _rest[a * 2 + 1], rest = (float)Math.Sqrt(ru * ru + rv * rv);
            float dx = At[b * 3] - At[a * 3], dy = At[b * 3 + 1] - At[a * 3 + 1], dz = At[b * 3 + 2] - At[a * 3 + 2];
            return rest > 0.02f ? (float)Math.Sqrt(dx * dx + dy * dy + dz * dz) / rest : 1;
        }
    }
}
