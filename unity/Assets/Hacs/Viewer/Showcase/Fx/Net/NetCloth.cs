using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>A man as a net falls on him (netcloth.js nearbyBodies): his points (15 of P, x y z each, JS axes) and his capsules (physics.js capsules, from the look packet's bodies).</summary>
    public sealed class NetMan
    {
        public int Id;
        public readonly double[] X = new double[45];
        public LookCapsule[] Capsules = Array.Empty<LookCapsule>();
        public bool Out;

        public LookCapsule ByKey(string key)
        {
            foreach (LookCapsule c in Capsules) if (c.key == key) return c;
            return null;
        }
    }

    /// <summary>
    /// The retiarius's net as a soft body: src/netcloth.js, line for line (slice V3b). Knots joined by cords that pull taut but never push, a heavier rim, air drag, the bodies
    /// it falls over, the sand. Drawn only: whether a man is caught is the physics' (physics/net.js, in the sidecar). All in doubles and JS axes, with the page's own
    /// arithmetic (JsMath), so the golden's knots are met (Tests/Golden/duel-colosseum-nets.json, unity/Tools~/live/nets.mjs).
    /// </summary>
    public sealed class NetCloth
    {
        private const double Gravity = 9.81;
        // (netcloth.js ROPE_NET: a coarse square mesh of thick hemp cut round)
        public const int Cells = 10;
        public const double Cord = 0.0065, Knot = 0.032, Rim = 0.06, Drag = 0.5;
        public const uint Colour = 0x9a7d50;
        // (weapons.js NET.radius)
        public const double Radius = 0.75;
        // (netcloth.js SOLVER)
        private const double Rate = 240, GroundGrip = 0.85, SkinGrip = 0.5, TangleReach = 0.02, TangleHold = 0.25, TangleShare = 0.15, Settle = 0.02;
        private const int MaxSubsteps = 12, Passes = 6;
        private const double KnotMass = 1;

        // (netcloth.js DRAWN: drawn bodies are fuller than the physics capsules)
        private static double Drawn(string key) => key == "head" ? 1.35 : key == "trunk" ? 1.45 : 1.2;

        public struct Hold { public int Knot; public string Key; public double T, Nx, Ny, Nz; }
        private struct Body { public NetMan Man; public string Key; public double Ax, Ay, Az, Bx, By, Bz, Radius; }

        // ---- the weave
        public readonly double[] RestU, RestV;
        public readonly int[] RimKnots;
        public readonly int[] CordA, CordB;
        public readonly int Count;
        /// <summary>The weave's radius (m).</summary>
        public readonly double Reach;
        // ---- the body
        public readonly double[] X, Last, InverseMass, RestLength;
        public bool Pinned;
        public int PinKnot = -1;
        public readonly double[] PinAt = new double[3];
        /// <summary>The man it is caught on (null: none), and the knots fouled on him, in the order they caught.</summary>
        public NetMan Tangled;
        public readonly List<Hold> Fouled = new List<Hold>();
        private readonly bool[] _fouled;
        public NetMan ShedFrom;
        public double ShedLeft;
        public double Still;
        private readonly List<Body> _bodies = new List<Body>();

        /// <summary>netcloth.js weave and makeCloth: a square grid cut round, knots at rest in the horizontal plane, cords between them, the rim heavier.</summary>
        public NetCloth(double radius = Radius)
        {
            Reach = radius;
            var restU = new List<double>(); var restV = new List<double>();
            var index = new Dictionary<int, int>();
            var keys = new List<int>();
            double step = (radius * 2) / Cells;
            for (int row = 0; row <= Cells; row++)
                for (int column = 0; column <= Cells; column++)
                {
                    double x = -radius + column * step, z = -radius + row * step;
                    if (JsMath.Hypot(x, z) > radius + 1e-9) continue;
                    index[row * 100 + column] = restU.Count;
                    keys.Add(row * 100 + column);
                    restU.Add(x); restV.Add(z);
                }
            var cordA = new List<int>(); var cordB = new List<int>(); var rim = new List<int>();
            foreach (int key in keys)
            {
                int a = index[key], row = key / 100, column = key % 100;
                bool hasRight = index.TryGetValue(row * 100 + column + 1, out int right);
                bool hasDown = index.TryGetValue((row + 1) * 100 + column, out int down);
                if (hasRight) { cordA.Add(a); cordB.Add(right); }
                if (hasDown) { cordA.Add(a); cordB.Add(down); }
                // (the rim: a knot missing a neighbour on some side)
                bool hasLeft = column > 0 && index.ContainsKey(row * 100 + column - 1), hasUp = row > 0 && index.ContainsKey((row - 1) * 100 + column);
                if (!hasLeft || !hasRight || !hasUp || !hasDown) rim.Add(a);
            }
            RestU = restU.ToArray(); RestV = restV.ToArray(); RimKnots = rim.ToArray(); CordA = cordA.ToArray(); CordB = cordB.ToArray();
            Count = RestU.Length;
            X = new double[Count * 3]; Last = new double[Count * 3]; InverseMass = new double[Count]; RestLength = new double[CordA.Length];
            _fouled = new bool[Count];
            for (int i = 0; i < Count; i++) InverseMass[i] = 1 / KnotMass;
            // (the rim's knots are bound into a heavier edge rope: `rim` kg each against a knot's notional 0.012)
            double rimWeight = Math.Max(Rim / 0.012, 1);
            foreach (int i in RimKnots) InverseMass[i] = 1 / (KnotMass * rimWeight);
            for (int c = 0; c < CordA.Length; c++) RestLength[c] = JsMath.Hypot(RestU[CordA[c]] - RestU[CordB[c]], RestV[CordA[c]] - RestV[CordB[c]]);
        }

        /// <summary>netcloth.js layCloth: the rest shape gathered by <paramref name="gather"/>, hung from its middle or flat, moving at the velocity with an outward spread at the rim.</summary>
        public void Lay(double[] centre, double gather = 1, bool hang = false, double[] velocity = null, double spread = 0, double yaw = 0, double dt = 1.0 / 60)
        {
            double cos = JsMath.Cos(yaw), sin = JsMath.Sin(yaw);
            for (int index = 0; index < Count; index++)
            {
                double u = RestU[index], v = RestV[index];
                double distance = JsMath.Hypot(u, v);
                double ox, oy, oz;
                if (hang)
                {
                    // (hung by its middle: each knot below the hand by its distance out, fanned a little)
                    double angle = JsMath.Atan2(v, u);
                    ox = JsMath.Cos(angle) * distance * 0.12; oy = -distance * 0.9; oz = JsMath.Sin(angle) * distance * 0.12;
                }
                else
                {
                    double along = u * gather, across = v * gather;
                    ox = along * cos - across * sin; oy = -distance * gather * 0.15; oz = along * sin + across * cos;
                }
                double outX = 0, outZ = 0;
                if (distance > 1e-9)
                {
                    outX = ox / Math.Max(1e-6, JsMath.Hypot(ox, oz));
                    outZ = oz / Math.Max(1e-6, JsMath.Hypot(ox, oz));
                }
                double rimShare = distance / Reach;
                for (int axis = 0; axis < 3; axis++)
                {
                    double outward = axis == 0 ? outX : axis == 2 ? outZ : 0, offset = axis == 0 ? ox : axis == 1 ? oy : oz;
                    double moving = (velocity != null ? velocity[axis] : 0) + (hang ? 0 : outward * spread * rimShare);
                    X[index * 3 + axis] = centre[axis] + offset;
                    Last[index * 3 + axis] = X[index * 3 + axis] - moving * dt;
                }
            }
            Still = 0;
        }

        /// <summary>netcloth.js middleKnot: the knot a hand holds the net by (the first nearest the centre).</summary>
        public int MiddleKnot()
        {
            int best = 0;
            for (int index = 0; index < Count; index++)
                if (RestU[index] * RestU[index] + RestV[index] * RestV[index] < RestU[best] * RestU[best] + RestV[best] * RestV[best]) best = index;
            return best;
        }

        /// <summary>netcloth.js pinCloth: held by its middle knot at <paramref name="at"/> (null lets go; the knot once chosen is kept, as the page keeps it).</summary>
        public void Pin(double[] at)
        {
            if (at == null) { Pinned = false; PinKnot = -1; return; }
            if (!Pinned || PinKnot < 0) PinKnot = MiddleKnot();
            Pinned = true;
            PinAt[0] = at[0]; PinAt[1] = at[1]; PinAt[2] = at[2];
            Still = 0;
        }

        /// <summary>netcloth.js tangleCloth: fouled on the man (the knots touching him catch as they touch), or freed.</summary>
        public void Tangle(NetMan man)
        {
            Tangled = man;
            Fouled.Clear();
            Array.Clear(_fouled, 0, Count);
            Still = 0;
        }

        /// <summary>netcloth.js stepCloth: <paramref name="dt"/> seconds among the men.</summary>
        public void Step(double dt, IReadOnlyList<NetMan> men)
        {
            if (dt <= 0) return;
            // (a net lying still in the sand stays as it lies)
            if (Still > 1 && !Pinned && Tangled == null) return;
            int substeps = Math.Min(MaxSubsteps, Math.Max(1, (int)Math.Ceiling(dt * Rate)));
            double h = dt / substeps;
            double keep = JsMath.Exp(-Drag * h);
            NearbyBodies(men);
            double fastest = 0;
            for (int substep = 0; substep < substeps; substep++)
            {
                for (int index = 0; index < Count; index++)
                {
                    int i = index * 3;
                    for (int axis = 0; axis < 3; axis++)
                    {
                        double moving = (X[i + axis] - Last[i + axis]) * keep;
                        Last[i + axis] = X[i + axis];
                        X[i + axis] += moving - (axis == 1 ? Gravity * h * h : 0);
                    }
                }
                for (int pass = 0; pass < Passes; pass++) { PullCords(); HoldPin(); }
                Collide();
                HoldTangles();
                HoldPin();
                if (substep == substeps - 1)
                    for (int i = 0; i < Count * 3; i++) fastest = Math.Max(fastest, Math.Abs(X[i] - Last[i]) / h);
            }
            Still = fastest < Settle ? Still + dt : 0;
            if (ShedFrom != null && (ShedLeft -= dt) <= 0) ShedFrom = null;
        }

        /// <summary>Cords only pull: a cord longer than its length is drawn back, shared by the knots' inverse masses.</summary>
        private void PullCords()
        {
            for (int cord = 0; cord < CordA.Length; cord++)
            {
                int a = CordA[cord] * 3, b = CordB[cord] * 3;
                double dx = X[b] - X[a], dy = X[b + 1] - X[a + 1], dz = X[b + 2] - X[a + 2];
                double length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (length <= RestLength[cord] || length < 1e-9) continue;
                double wa = InverseMass[a / 3], wb = InverseMass[b / 3];
                double share = (length - RestLength[cord]) / length / (wa + wb);
                X[a] += dx * share * wa; X[a + 1] += dy * share * wa; X[a + 2] += dz * share * wa;
                X[b] -= dx * share * wb; X[b + 1] -= dy * share * wb; X[b + 2] -= dz * share * wb;
            }
        }

        private void HoldPin()
        {
            if (!Pinned) return;
            for (int axis = 0; axis < 3; axis++) X[PinKnot * 3 + axis] = PinAt[axis];
        }

        /// <summary>physics.js capsuleEnds: a capsule's two ends on the man now.</summary>
        private static void Ends(NetMan man, LookCapsule capsule, out double ax, out double ay, out double az, out double bx, out double by, out double bz)
        {
            ax = man.X[capsule.a * 3]; ay = man.X[capsule.a * 3 + 1]; az = man.X[capsule.a * 3 + 2];
            bx = man.X[capsule.b * 3]; by = man.X[capsule.b * 3 + 1]; bz = man.X[capsule.b * 3 + 2];
            if (capsule.share != 0) { bx = ax + (bx - ax) * capsule.share; by = ay + (by - ay) * capsule.share; bz = az + (bz - az) * capsule.share; }
        }

        /// <summary>The drawn capsules of every man near the net (a man far off cannot be touched).</summary>
        private void NearbyBodies(IReadOnlyList<NetMan> men)
        {
            double cx = 0, cz = 0;
            for (int index = 0; index < Count; index++) { cx += X[index * 3]; cz += X[index * 3 + 2]; }
            cx /= Count; cz /= Count;
            double reach = Reach * 1.6 + 1.2;
            _bodies.Clear();
            foreach (NetMan man in men)
            {
                if (ShedFrom == man) continue;
                if (JsMath.Hypot(man.X[P.Pelvis * 3] - cx, man.X[P.Pelvis * 3 + 2] - cz) > reach) continue;
                foreach (LookCapsule capsule in man.Capsules)
                {
                    var body = new Body { Man = man, Key = capsule.key, Radius = capsule.radius * Drawn(capsule.key) + Cord + 0.004 };
                    Ends(man, capsule, out body.Ax, out body.Ay, out body.Az, out body.Bx, out body.By, out body.Bz);
                    _bodies.Add(body);
                }
            }
        }

        /// <summary>Knots out of skin and sand; the sand holds a knot, skin a little; a caught man's skin catches it.</summary>
        private void Collide()
        {
            for (int index = 0; index < Count; index++)
            {
                int i = index * 3;
                foreach (Body body in _bodies)
                {
                    double abx = body.Bx - body.Ax, aby = body.By - body.Ay, abz = body.Bz - body.Az;
                    double lengthSquared = abx * abx + aby * aby + abz * abz;
                    double t = lengthSquared < 1e-12 ? 0 : ((X[i] - body.Ax) * abx + (X[i + 1] - body.Ay) * aby + (X[i + 2] - body.Az) * abz) / lengthSquared;
                    t = Math.Max(0, Math.Min(1, t));
                    double px = body.Ax + abx * t, py = body.Ay + aby * t, pz = body.Az + abz * t;
                    double dx = X[i] - px, dy = X[i + 1] - py, dz = X[i + 2] - pz;
                    double distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    bool on = Tangled != null && body.Man == Tangled;
                    if (distance >= body.Radius + (on ? TangleReach : 0)) continue;
                    if (on && !_fouled[index] && Fouled.Count < Count * TangleShare)
                    {
                        // (caught: this knot is fouled on him where it touched; the first few to touch, the rest drape)
                        var hold = new Hold { Knot = index, Key = body.Key, T = t, Nx = 0, Ny = 1, Nz = 0 };
                        if (distance > 1e-9) { hold.Nx = dx / distance; hold.Ny = dy / distance; hold.Nz = dz / distance; }
                        Fouled.Add(hold);
                        _fouled[index] = true;
                    }
                    if (distance >= body.Radius) continue;
                    double scale = distance > 1e-9 ? body.Radius / distance : 0;
                    X[i] = px + (scale != 0 ? dx * scale : 0);
                    X[i + 1] = py + (scale != 0 ? dy * scale : body.Radius);
                    X[i + 2] = pz + (scale != 0 ? dz * scale : 0);
                    for (int axis = 0; axis < 3; axis++) Last[i + axis] += (X[i + axis] - Last[i + axis]) * SkinGrip * 0.5;
                }
                double floor = Cord + 0.003;
                if (X[i + 1] < floor)
                {
                    X[i + 1] = floor;
                    Last[i] += (X[i] - Last[i]) * GroundGrip;
                    Last[i + 2] += (X[i + 2] - Last[i + 2]) * GroundGrip;
                    Last[i + 1] = Math.Min(Last[i + 1], floor);
                }
            }
        }

        /// <summary>Fouled knots follow the man they are caught on: drawn toward where they caught on his body.</summary>
        private void HoldTangles()
        {
            if (Tangled == null) return;
            foreach (Hold hold in Fouled)
            {
                LookCapsule capsule = Tangled.ByKey(hold.Key);
                if (capsule == null) continue;
                Ends(Tangled, capsule, out double ax, out double ay, out double az, out double bx, out double by, out double bz);
                double radius = capsule.radius * Drawn(hold.Key) + Cord + 0.004;
                int i = hold.Knot * 3;
                X[i] += (ax + (bx - ax) * hold.T + hold.Nx * radius - X[i]) * TangleHold;
                X[i + 1] += (ay + (by - ay) * hold.T + hold.Ny * radius - X[i + 1]) * TangleHold;
                X[i + 2] += (az + (bz - az) * hold.T + hold.Nz * radius - X[i + 2]) * TangleHold;
            }
        }

        /// <summary>netcloth.js steerCloth: the whole net carried toward <paramref name="aim"/>, the knots' motion relative to each other untouched.</summary>
        public void Steer(double[] aim, double dt, double ease = 0.08)
        {
            if (dt <= 0) return;
            double share = Math.Min(1, dt / ease);
            for (int axis = 0; axis < 3; axis++)
            {
                double mean = 0;
                for (int index = 0; index < Count; index++) mean += X[index * 3 + axis] / Count;
                double shift = (aim[axis] - mean) * share;
                for (int index = 0; index < Count; index++) { X[index * 3 + axis] += shift; Last[index * 3 + axis] += shift; }
            }
            Still = 0;
        }

        /// <summary>netcloth.js clothCentre: the mean place of the knots.</summary>
        public double[] Centre()
        {
            var mean = new double[3];
            for (int index = 0; index < Count; index++) for (int axis = 0; axis < 3; axis++) mean[axis] += X[index * 3 + axis] / Count;
            return mean;
        }

        /// <summary>netcloth.js shedCloth: a man throws the net off: flung out from him, and for a while falling clear of his body.</summary>
        public void Shed(NetMan man, double fling = 1.4, double seconds = 0.5)
        {
            Tangle(null);
            double cx = man.X[P.Pelvis * 3], cz = man.X[P.Pelvis * 3 + 2];
            const double h = 1.0 / 60;
            for (int index = 0; index < Count; index++)
            {
                double dx = X[index * 3] - cx, dz = X[index * 3 + 2] - cz;
                double away = JsMath.Hypot(dx, dz);
                if (away == 0) away = 1;
                Last[index * 3] = X[index * 3] - (dx / away) * fling * h;
                Last[index * 3 + 2] = X[index * 3 + 2] - (dz / away) * fling * h;
            }
            ShedFrom = man; ShedLeft = seconds;
            Still = 0;
        }
    }
}
