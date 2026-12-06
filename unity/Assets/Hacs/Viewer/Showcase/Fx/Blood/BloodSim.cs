using System;
using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Showcase.Blood
{
    /// <summary>
    /// The page's blood, ported line for line (src/bloodview.js and weaponview.js's woundBlood, spawnBlood, the stump's beats of updateBlood):
    /// drops in the air (a Float32 store, seven numbers a drop), the stains they leave (a Float32 matrix and info a stain, recycled in turn), the
    /// pools a bleeding body lies in (72, recycled smallest first), and each body's blood as the record lost it laid down where it leaves him. In
    /// the JS's axes (z not mirrored), every number as the JS has it (double, or float where the page keeps a Float32Array), the page's
    /// Math.random replaced by <see cref="BloodRandom"/> drawn in the same order. Nothing is allocated on a frame.
    /// </summary>
    public sealed class BloodSim
    {
        // ---- bloodview.js BLOOD_VIEW (the high tier's budgets) and weaponview.js GORE
        public const int MostDrops = 1400, MostStains = 1600, MostPools = 72, Drips = 16;
        public const double Far = 45;
        public const double SpreadHard = 0.9, SpreadSoak = 0.3;
        public const int Spokes = 28;
        public const double Most = 1.7, Grown = 1.03;
        public const int PerFrame = 6;
        public const double Joins = 1.2, Keeps = 250, PoolFrom = 5, DropMl = 1.2, MostLost = 0.7, DripAbove = 0.22;
        public const double SpurtFrom = 25, Beat = 2.2, Spurt = 3.2, Lift = 0.006;
        public const double StumpBeatsPerSecond = 2.2, PieceSeconds = 1.1, HeadSeconds = 2.6;
        public const int Drop = 7;
        public static readonly double[] Rings = { 0, 0.45, 0.75, 0.9, 1 };

        /// <summary>The ground under (x, z) near height y (physics.js floorUnder(arena, z, x, y)), JS axes.</summary>
        public delegate double GroundFn(double x, double z, double y);
        /// <summary>Whether blood lies on the ground at (x, y, z) (bloodview.js bloodHard: stone, wood, tile) rather than sinking in.</summary>
        public delegate bool HardFn(double x, double y, double z);

        public sealed class Pool
        {
            public int Slot;
            public bool Active, Dirty;
            public double X, Y, Z, Ml, Drawn, Radius, FedAt, Seed;
            public int Soak = 1;
            /// <summary>Bumped when its numbers are redrawn or it is given up (the drawing follows); when it was begun (clock).</summary>
            public int Version;
            public double Born;
            public readonly float[] Weights = new float[Spokes];
        }

        public sealed class Emitter
        {
            public bool Live;
            public WoundRecord.Piece Piece;
            /// <summary>The piece's debris as the physics moves it (x y z, q x y z w), kept up by the caller every frame.</summary>
            public double[] Debris;
            public double Start, Seconds, Strength;
        }

        public readonly float[] Drops = new float[MostDrops * Drop];
        public int DropCount;
        /// <summary>Each stain's matrix (three's column-major, JS axes) and its info (cell x, cell y, soak, clock laid).</summary>
        public readonly float[] StainMatrix = new float[MostStains * 16], StainInfo = new float[MostStains * 4];
        public int StainCount, StainNext;
        public readonly Pool[] Pools = new Pool[MostPools];
        public int PoolTurn;
        public double Clock;
        public float[] Lost = new float[64], Owed = new float[64];
        public sbyte[] Site = new sbyte[64], Inward = new sbyte[64];
        public readonly Emitter[] Emitters = new Emitter[16];
        public int EmitterCount;

        /// <summary>Bumped whenever a stain is laid (the drawing re-reads them only then).</summary>
        public int StainsVersion;

        public BloodRandom Random;
        public GroundFn Ground = (x, z, y) => 0;
        public HardFn Hard = (x, y, z) => false;
        /// <summary>Whether the ground has a lie to it (works or terrain): else its normal is straight up, as bloodGroundNormal's.</summary>
        public bool Relief;
        /// <summary>The camera, JS axes (drops are thrown only within <see cref="Far"/> of it).</summary>
        public double CameraX, CameraZ;

        private readonly double[] _normal = new double[3];

        public BloodSim(BloodRandom random)
        {
            Random = random;
            for (int slot = 0; slot < MostPools; slot++) Pools[slot] = new Pool { Slot = slot };
            for (int i = 0; i < Emitters.Length; i++) Emitters[i] = new Emitter();
            Array.Fill(Site, (sbyte)-1);
            Array.Fill(Inward, (sbyte)-1);
        }

        /// <summary>bloodClear: all of it gone (a new bout, or a seek back).</summary>
        public void Clear()
        {
            DropCount = 0;
            Array.Clear(Owed, 0, Owed.Length);
            Array.Clear(Lost, 0, Lost.Length);
            Array.Fill(Site, (sbyte)-1);
            Array.Fill(Inward, (sbyte)-1);
            StainNext = 0;
            StainCount = 0;
            StainsVersion++;
            foreach (Pool pool in Pools)
            {
                pool.Active = false;
                pool.Ml = 0;
                pool.Dirty = false;
            }
            EmitterCount = 0;
            PoolTurn = 0;
            Clock = 0;
        }

        private double R() => Random.Next();

        /// <summary>bloodDrop: a drop of <paramref name="ml"/> thrown from (x, y, z) at (vx, vy, vz). False when the air holds all it may.</summary>
        public bool AddDrop(double x, double y, double z, double vx, double vy, double vz, double ml)
        {
            if (DropCount >= MostDrops) return false;
            int at = DropCount * Drop;
            Drops[at] = (float)x;
            Drops[at + 1] = (float)y;
            Drops[at + 2] = (float)z;
            Drops[at + 3] = (float)vx;
            Drops[at + 4] = (float)vy;
            Drops[at + 5] = (float)vz;
            Drops[at + 6] = (float)ml;
            DropCount++;
            return true;
        }

        /// <summary>bloodSpray: a cut's sheet of drops along the blade's path, from along the wound's line.</summary>
        public void Spray(double[] at, double[] travel, double[] normal, double[] edge, double half, int count, double ml)
        {
            double speed = JsMath.Hypot(travel[0], travel[1], travel[2]);
            double each = ml / Math.Max(1, count);
            for (int drop = 0; drop < count; drop++)
            {
                double along = (R() * 2 - 1) * half;
                double share = 0.04 + 0.5 * JsMath.Pow(R(), 1.5);
                double @out = 0.3 + 1.3 * R();
                double scatter = 0.12 * speed * share + 0.3;
                double x = at[0] + edge[0] * along, y = at[1] + edge[1] * along, z = at[2] + edge[2] * along;
                double vx = travel[0] * share + normal[0] * @out + (R() - 0.5) * scatter;
                double vy = travel[1] * share + normal[1] * @out + (R() - 0.2) * scatter + 0.6;
                double vz = travel[2] * share + normal[2] * @out + (R() - 0.5) * scatter;
                double m = each * (0.15 + 3.4 * JsMath.Pow(R(), 3));
                if (!AddDrop(x, y, z, vx, vy, vz, m)) return;
            }
        }

        /// <summary>weaponview.js spawnBlood: <paramref name="count"/> drops from a point, roughly along <paramref name="direction"/>.</summary>
        public void Spawn(double ax, double ay, double az, double dx, double dy, double dz, int count, double speed = 2.2, double ml = 0.8)
        {
            double length = JsMath.Hypot(dx, dy, dz);
            if (length == 0 || double.IsNaN(length)) length = 1;
            for (int index = 0; index < count; index++)
            {
                double x = dx / length + (R() - 0.5) * 0.9;
                double y = dy / length + (R() - 0.3) * 0.9;
                double z = dz / length + (R() - 0.5) * 0.9;
                double across = JsMath.Hypot(x, y, z);
                if (across == 0 || double.IsNaN(across)) across = 1;
                double pace = speed * (0.4 + R() * 0.8) / across;
                x *= pace; y *= pace; z *= pace;
                if (!AddDrop(ax, ay, az, x, y, z, ml * (0.5 + R()))) return;
            }
        }

        /// <summary>bloodSite: where fighter <paramref name="id"/>'s blood leaves him from now on (a particle), thrown away from <paramref name="inward"/>.</summary>
        public void SetSite(int id, int site, int inward = -1)
        {
            Room(id);
            Site[id] = (sbyte)site;
            Inward[id] = (sbyte)inward;
        }

        private void Room(int id)
        {
            if (id < Lost.Length) return;
            int size = Math.Max(id + 1, Lost.Length * 2);
            Array.Resize(ref Lost, size);
            Array.Resize(ref Owed, size);
            int old = Site.Length;
            Array.Resize(ref Site, size);
            Array.Resize(ref Inward, size);
            for (int i = old; i < size; i++) Site[i] = Inward[i] = -1;
        }

        // weaponview.js WOUND_SITE: the far end of the part a wound is in
        private static int WoundSite(string target)
        {
            switch (target)
            {
                case "lUpperArm": return P.LElbow;
                case "rUpperArm": return P.RElbow;
                case "lForearm": return P.LHand;
                case "rForearm": return P.RHand;
                case "lThigh": return P.LKnee;
                case "rThigh": return P.RKnee;
                case "lShank": return P.LFoot;
                case "rShank": return P.RFoot;
                case "head": return P.Head;
                default: return -1;
            }
        }

        /// <summary>markview.js gashHalf: half the length (m) of the wound an edge leaves with <paramref name="joules"/> of cut.</summary>
        public static double GashHalf(double joules) => Math.Min(0.13, 0.015 + 0.0011 * joules);

        /// <summary>JS Math.round for the counts here (non-negative).</summary>
        public static double Round(double x) => Math.Floor(x + 0.5);

        /// <summary>weaponview.js woundBlood: a cut or a stab, blood from the wound out against the blade.</summary>
        public void Wound(WoundRecord.Wound e)
        {
            double cut = WoundRecord.Wound.Or0(e.Cut), pierce = WoundRecord.Wound.Or0(e.Pierce);
            double amount = cut + pierce;
            if (amount < 1) return;
            int defender = e.B;
            bool stump = defender < Inward.Length && Inward[defender] >= 0;
            if (e.Has(WoundRecord.FlagBleeds) && defender >= 0 && !e.Has(WoundRecord.FlagSevered) && !stump) SetSite(defender, WoundSite(e.Target));
            if (e.Travel != null && e.Edge != null && cut > 1)
            {
                double deep = e.Has(WoundRecord.FlagBleeds) ? 1 : 0.3;
                Spray(e.Point, e.Travel, e.Normal, e.Edge, GashHalf(cut), (int)Round(Math.Min(90, 5 + cut / 2.2) * deep), Math.Min(60, 0.25 * cut) * deep);
                return;
            }
            double[] n = e.Normal ?? Up;
            Spawn(e.Point[0], e.Point[1], e.Point[2], n[0], n[1], n[2], (int)Math.Min(30, 4 + Round(amount / 4)), 1.4 + Math.Min(2.5, amount / 40));
        }

        private static readonly double[] Up = { 0, 1, 0 };

        /// <summary>severView's stump emitter: the piece's cut end beats out blood for <paramref name="seconds"/>.</summary>
        public void AddPieceEmitter(WoundRecord.Piece piece, double[] debris, double seconds, double strength)
        {
            if (EmitterCount == Emitters.Length) return;
            Emitter emitter = Emitters[EmitterCount++];
            emitter.Live = true;
            emitter.Piece = piece;
            emitter.Debris = debris;
            emitter.Start = Clock;
            emitter.Seconds = seconds;
            emitter.Strength = strength;
        }

        /// <summary>
        /// weaponview.js updateBlood's part of the blood (a frame of <paramref name="dt"/>): the stumps' beats, then bloodUpdate (the bodies'
        /// blood laid down, the drops flown and landed, the pools that grew redrawn). <paramref name="world"/>: each man's particles and
        /// velocity (JS axes, 45 each) and blood lost, as the page's fighters.
        /// </summary>
        public void Step(BloodWorld world, double dt)
        {
            double now = Clock + dt;
            int kept = 0;
            for (int i = 0; i < EmitterCount; i++)
            {
                Emitter emitter = Emitters[i];
                double age = now - emitter.Start;
                if (age > emitter.Seconds) continue;
                Emitters[i] = Emitters[kept];
                Emitters[kept++] = emitter;
                double beat = Math.Max(0, V8Math.Sin(age * StumpBeatsPerSecond * Math.PI * 2)) * (1 - age / emitter.Seconds);
                int count = (int)Round(beat * 60 * dt * 1.5 * emitter.Strength);
                if (count < 1) continue;
                // physics.js quatRotate(q, cut)
                double[] d = emitter.Debris;
                double[] v = emitter.Piece.Cut;
                double ux = d[3], uy = d[4], uz = d[5], w = d[6];
                double tx = (uy * v[2] - uz * v[1]) * 2, ty = (uz * v[0] - ux * v[2]) * 2, tz = (ux * v[1] - uy * v[0]) * 2;
                double cx = v[0] + tx * w + (uy * tz - uz * ty);
                double cy = v[1] + ty * w + (uz * tx - ux * tz);
                double cz = v[2] + tz * w + (ux * ty - uy * tx);
                Spawn(d[0] + cx, d[1] + cy, d[2] + cz, cx, cy, cz, count, 1.2);
            }
            EmitterCount = kept;
            Update(world, dt);
        }

        /// <summary>bloodUpdate.</summary>
        private void Update(BloodWorld world, double dt)
        {
            Clock += dt;
            if (dt > 0 && world != null) Bodies(world, dt);
            float[] drops = Drops;
            int count = DropCount;
            for (int drop = 0; drop < count; drop++)
            {
                int at = drop * Drop;
                drops[at + 4] = (float)(drops[at + 4] - 9.81 * dt);
                double drag = 1 - 0.35 * dt;
                drops[at + 3] = (float)(drops[at + 3] * drag);
                drops[at + 5] = (float)(drops[at + 5] * drag);
                drops[at] = (float)(drops[at] + drops[at + 3] * dt);
                drops[at + 1] = (float)(drops[at + 1] + drops[at + 4] * dt);
                drops[at + 2] = (float)(drops[at + 2] + drops[at + 5] * dt);
                double ground = Ground(drops[at], drops[at + 2], drops[at + 1]);
                if (drops[at + 1] <= ground + 0.004)
                {
                    Land(drops[at], ground, drops[at + 2], drops[at + 3], drops[at + 4], drops[at + 5], drops[at + 6]);
                    count--;
                    Array.Copy(drops, count * Drop, drops, at, Drop);
                    drop--;
                }
            }
            DropCount = count;
            int drawn = 0;
            for (int step = 0; step < Pools.Length && drawn < PerFrame; step++)
            {
                Pool pool = Pools[(PoolTurn + step) % Pools.Length];
                if (!pool.Active || !pool.Dirty) continue;
                if (pool.Drawn > 0 && pool.Ml < pool.Drawn * Grown && Clock - pool.FedAt < 1) continue;
                PoolDraw(pool);
                drawn++;
            }
            PoolTurn = (PoolTurn + 1) % Pools.Length;
        }

        /// <summary>bloodPoolDraw's numbers (its fan is drawn by <see cref="BloodView"/> from them).</summary>
        private void PoolDraw(Pool pool)
        {
            double spread = pool.Soak != 0 ? SpreadSoak : SpreadHard;
            pool.Radius = Math.Min(Most, Math.Sqrt(pool.Ml / 1000 * spread / Math.PI));
            pool.Drawn = pool.Ml;
            pool.Dirty = false;
            pool.Version++;
        }

        /// <summary>bloodGroundNormal into <see cref="_normal"/>.</summary>
        private double[] GroundNormal(double x, double y, double z)
        {
            double[] normal = _normal;
            normal[0] = 0; normal[1] = 1; normal[2] = 0;
            if (!Relief) return normal;
            const double d = 0.08;
            double sx = Ground(x + d, z, y) - Ground(x - d, z, y);
            double sz = Ground(x, z + d, y) - Ground(x, z - d, y);
            if (Math.Abs(sx) > d * 1.6 || Math.Abs(sz) > d * 1.6) return normal;
            double length = JsMath.Hypot(sx, 2 * d, sz);
            normal[0] = -sx / length;
            normal[1] = 2 * d / length;
            normal[2] = -sz / length;
            return normal;
        }

        /// <summary>bloodFeed: <paramref name="ml"/> of blood come to the ground at (x, z): into the pool it reaches, else a new one.</summary>
        public void Feed(double x, double y, double z, double ml)
        {
            Pool found = null, smallest = null, neighbour = null;
            double nearest = double.PositiveInfinity, apart = double.PositiveInfinity;
            for (int slot = 0; slot < MostPools; slot++)
            {
                Pool pool = Pools[slot];
                if (!pool.Active)
                {
                    smallest = pool;
                    continue;
                }
                double gap = JsMath.Hypot(pool.X - x, pool.Z - z) - pool.Radius;
                if (gap < 0.1 && gap < nearest && Math.Abs(pool.Y - y) < 0.6)
                {
                    nearest = gap;
                    found = pool;
                }
                if (gap < apart && Math.Abs(pool.Y - y) < 0.6)
                {
                    apart = gap;
                    neighbour = pool;
                }
                if (smallest == null || (smallest.Active && pool.Ml < smallest.Ml)) smallest = pool;
            }
            if (found == null)
            {
                found = smallest;
                if (found.Active)
                {
                    if (neighbour != null && apart < Joins)
                    {
                        neighbour.Ml += ml;
                        neighbour.FedAt = Clock;
                        neighbour.Dirty = true;
                        return;
                    }
                    if (found.Ml > Keeps) return;
                    found.Version++;
                }
                found.Active = true;
                found.X = x;
                found.Z = z;
                found.Y = Ground(x, z, y);
                found.Ml = 0;
                found.Drawn = 0;
                found.Seed = R() * 40;
                found.Soak = Hard(x, y, z) ? 0 : 1;
                double a = R() * 6.28, b = R() * 6.28, c = R() * 6.28;
                for (int spoke = 0; spoke < Spokes; spoke++)
                {
                    double angle = (double)spoke / Spokes * Math.PI * 2;
                    found.Weights[spoke] = (float)(1 + 0.2 * V8Math.Sin(angle * 2 + a) + 0.13 * V8Math.Sin(angle * 3 + b) + 0.08 * V8Math.Sin(angle * 5 + c) + 0.05 * (R() - 0.5));
                }
                found.Born = Clock;
            }
            else if (found.Ml > 0)
            {
                double share = 0.5 * ml / (found.Ml + ml);
                found.X += (x - found.X) * share;
                found.Z += (z - found.Z) * share;
            }
            found.Ml += ml;
            found.FedAt = Clock;
            found.Dirty = true;
        }

        /// <summary>bloodStain: a blot where a drop of <paramref name="ml"/> came down, drawn out along its way the flatter it came in.</summary>
        private void Stain(double x, double y, double z, double vx, double vy, double vz, double ml, int soak)
        {
            int slot = StainNext % MostStains;
            StainNext++;
            double spread = soak != 0 ? SpreadSoak : SpreadHard;
            double size = Math.Min(0.16, Math.Max(0.01, Math.Sqrt(ml / 1000 * spread * 5 / Math.PI)));
            double flat = JsMath.Hypot(vx, vz);
            double draw = 1 + Math.Min(2.2, flat / Math.Max(1.5, Math.Abs(vy)));
            double heading = flat > 0.05 ? V8Math.Atan2(vz, vx) : R() * Math.PI * 2;
            double[] normal = GroundNormal(x, y, z);
            double ax = V8Math.Cos(heading), az = V8Math.Sin(heading);
            double ay = -(normal[0] * ax + normal[2] * az) / normal[1];
            double length = JsMath.Hypot(ax, ay, az);
            ax /= length; ay /= length; az /= length;
            double bx = ay * normal[2] - az * normal[1];
            double by = az * normal[0] - ax * normal[2];
            double bz = ax * normal[1] - ay * normal[0];
            float[] m = StainMatrix;
            int at = slot * 16;
            double @long = size * draw, wide = size;
            m[at] = (float)(ax * @long); m[at + 1] = (float)(ay * @long); m[at + 2] = (float)(az * @long); m[at + 3] = 0;
            m[at + 4] = (float)normal[0]; m[at + 5] = (float)normal[1]; m[at + 6] = (float)normal[2]; m[at + 7] = 0;
            m[at + 8] = (float)(bx * wide); m[at + 9] = (float)(by * wide); m[at + 10] = (float)(bz * wide); m[at + 11] = 0;
            m[at + 12] = (float)(x + ax * size * (draw - 1));
            m[at + 13] = (float)(y + Lift * 0.6 + slot % 9 * 0.00015);
            m[at + 14] = (float)(z + az * size * (draw - 1));
            m[at + 15] = 1;
            int cell = (int)Math.Floor(R() * 8) * 2 + (draw > 1.5 ? 1 : 0);
            StainInfo[slot * 4] = cell % 4;
            StainInfo[slot * 4 + 1] = cell / 4;
            StainInfo[slot * 4 + 2] = soak;
            StainInfo[slot * 4 + 3] = (float)Clock;
            StainCount = Math.Min(MostStains, Math.Max(StainCount, slot + 1));
            StainsVersion++;
        }

        /// <summary>bloodLand: a drop come down, into the pool it lands in, a pool of its own if it is a gout, else a stain (no water here: blooddye.js is not drawn).</summary>
        private void Land(double x, double y, double z, double vx, double vy, double vz, double ml)
        {
            for (int slot = 0; slot < MostPools; slot++)
            {
                Pool pool = Pools[slot];
                if (pool.Active && JsMath.Hypot(pool.X - x, pool.Z - z) < pool.Radius + 0.06 && Math.Abs(pool.Y - y) < 0.6)
                {
                    pool.Ml += ml;
                    pool.FedAt = Clock;
                    pool.Dirty = true;
                    return;
                }
            }
            if (ml >= PoolFrom) Feed(x, y, z, ml);
            else Stain(x, y, z, vx, vy, vz, ml, Hard(x, y, z) ? 0 : 1);
        }

        /// <summary>bloodShed: one place blood leaves a body, <paramref name="ml"/> of it this frame.</summary>
        private void Shed(int id, double ml, double perSecond, double x, double y, double z, double vx, double vy, double vz, double dx, double dy, double dz, bool near)
        {
            double ground = Ground(x, z, y);
            if (!near || y - ground < DripAbove)
            {
                Feed(x, y, z, ml);
                return;
            }
            Owed[id] = (float)(Owed[id] + ml);
            double each = Math.Max(DropMl, perSecond / Drips);
            bool spurting = perSecond > SpurtFrom;
            double beat = spurting ? Math.Max(0, V8Math.Sin(Clock * Beat * Math.PI * 2 + id)) : 0;
            double throwSpeed = Spurt * beat * Math.Min(1, perSecond / 200 + 0.4);
            int guard = 0;
            while (Owed[id] >= each && guard < 12)
            {
                guard++;
                Owed[id] = (float)(Owed[id] - each);
                double push = throwSpeed * (0.5 + 0.7 * R());
                double spray = 0.25 + 0.25 * push;
                double ox = vx * 0.6 + dx * push + (R() - 0.5) * spray;
                double oy = vy * 0.6 + dy * push + (R() - 0.3) * spray;
                double oz = vz * 0.6 + dz * push + (R() - 0.5) * spray;
                if (!AddDrop(x, y, z, ox, oy, oz, each)) Feed(x, y, z, each);
            }
        }

        /// <summary>bloodBodies: each body's blood, as the record lost it since the last frame, laid down where it leaves him.</summary>
        private void Bodies(BloodWorld world, double dt)
        {
            const double far = Far * Far;
            Room(world.Count);
            for (int id = 0; id < world.Count; id++)
            {
                double lost = Math.Min(MostLost, world.BloodLost[id]);
                double gone = lost - Lost[id];
                if (gone < 0) Lost[id] = (float)lost;
                if (gone <= 0) continue;
                Lost[id] = (float)lost;
                double ml = gone * world.BloodMl[id];
                double perSecond = ml / dt;
                double[] x = world.X[id], v = world.V[id];
                const int hips = P.Pelvis * 3;
                double ex = x[hips] - CameraX, ez = x[hips + 2] - CameraZ;
                bool near = ex * ex + ez * ez < far;
                int site = (Site[id] >= 0 ? Site[id] : P.Pelvis) * 3;
                int inward = Inward[id] * 3;
                double dx = 0, dy = 0, dz = 0;
                if (inward >= 0)
                {
                    dx = x[site] - x[inward]; dy = x[site + 1] - x[inward + 1]; dz = x[site + 2] - x[inward + 2];
                    double length = JsMath.Hypot(dx, dy, dz);
                    if (length == 0 || double.IsNaN(length)) length = 1;
                    dx /= length; dy /= length; dz /= length;
                }
                double lift = Site[id] < 0 ? 0.5 * (x[P.Neck * 3 + 1] - x[hips + 1]) : 0;
                Shed(id, ml, perSecond, x[site], x[site + 1] + lift, x[site + 2], v[site], v[site + 1], v[site + 2], dx, dy, dz, near);
            }
        }
    }

    /// <summary>What the blood reads of the men each frame (the page's world.fighters): particles and velocities (JS axes) and blood lost.</summary>
    public sealed class BloodWorld
    {
        public readonly int Count;
        public readonly double[][] X, V;
        public readonly double[] BloodLost, BloodMl;

        public BloodWorld(int count, double[] bloodMl)
        {
            Count = count;
            X = new double[count][];
            V = new double[count][];
            for (int i = 0; i < count; i++) { X[i] = new double[45]; V[i] = new double[45]; }
            BloodLost = new double[count];
            BloodMl = bloodMl;
        }
    }

    /// <summary>mulberry32 (the golden's scatter: unity/Tools~/golden/blood.mjs mulberry), the page's Math.random seeded.</summary>
    public sealed class BloodRandom
    {
        private uint _a;
        public BloodRandom(uint seed) { _a = seed; }
        public void Reset(uint seed) { _a = seed; }

        public double Next()
        {
            unchecked
            {
                _a += 0x6d2b79f5;
                uint t = _a;
                t = (t ^ (t >> 15)) * (t | 1);
                t ^= t + (t ^ (t >> 7)) * (t | 61);
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }
    }
}
