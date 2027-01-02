// The room a body's own flesh takes, as the solver, the pose and the measure all read it (one truth): the trunk a tube from the pelvis to the neck whose
// section is an ellipse, wider than deep, changing up the spine as the drawn trunk's does (Game/Shape's trunk profiles, here from the body's own numbers:
// BodyVolumeTests holds the two together), with room for what he wears; each limb bone a capsule of its segment's radius. A limb's capsule may not lie in
// the trunk's tube: Deepest finds where it lies deepest, and which way is out. Nothing here knows a man's state: a limp body's flesh is a standing one's.
// No allocation after a body's volume is first made (kept on the body: BodyModel.VolumeMemo).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Body
{
    /// <summary>
    /// The trunk's own frame from four of its particles: the spine's line from the pelvis to the neck, and the way to his left at the hips and at the
    /// shoulders (each square to the spine; between them the trunk turns evenly, as it is drawn). A value: made on the stack, nothing allocated.
    /// </summary>
    public struct SpineFrame
    {
        public double Px, Py, Pz;
        public double Ux, Uy, Uz;
        public double Length;
        public double Hx, Hy, Hz;
        public double Sx, Sy, Sz;
        /// <summary>The hips and the shoulders are turned against each other enough to matter (else the shoulders' left serves the whole trunk).</summary>
        public bool Twisted;

        /// <summary>The frame of the particles in <paramref name="x"/> (a fighter's X or Prev); false where the trunk has no length or no width.</summary>
        public static bool From(double[] x, out SpineFrame f) => From(
            x[P.Pelvis * 3], x[P.Pelvis * 3 + 1], x[P.Pelvis * 3 + 2], x[P.Neck * 3], x[P.Neck * 3 + 1], x[P.Neck * 3 + 2],
            x[P.LHip * 3] - x[P.RHip * 3], x[P.LHip * 3 + 1] - x[P.RHip * 3 + 1], x[P.LHip * 3 + 2] - x[P.RHip * 3 + 2],
            x[P.LShoulder * 3] - x[P.RShoulder * 3], x[P.LShoulder * 3 + 1] - x[P.RShoulder * 3 + 1], x[P.LShoulder * 3 + 2] - x[P.RShoulder * 3 + 2], out f);

        /// <summary>The frame of a pose (its 15 points).</summary>
        public static bool From(IReadOnlyList<double[]> pose, out SpineFrame f)
        {
            double[] pelvis = pose[P.Pelvis], neck = pose[P.Neck], lh = pose[P.LHip], rh = pose[P.RHip], ls = pose[P.LShoulder], rs = pose[P.RShoulder];
            return From(pelvis[0], pelvis[1], pelvis[2], neck[0], neck[1], neck[2], lh[0] - rh[0], lh[1] - rh[1], lh[2] - rh[2], ls[0] - rs[0], ls[1] - rs[1], ls[2] - rs[2], out f);
        }

        private static bool From(double px, double py, double pz, double nx, double ny, double nz, double hx, double hy, double hz, double sx, double sy, double sz, out SpineFrame f)
        {
            f = default;
            double ax = nx - px, ay = ny - py, az = nz - pz;
            double length = JsMath.Sqrt(ax * ax + ay * ay + az * az);
            if (length < 1e-6) return false;
            double ux = ax / length, uy = ay / length, uz = az / length;
            double along = sx * ux + sy * uy + sz * uz;
            sx -= ux * along; sy -= uy * along; sz -= uz * along;
            double size = JsMath.Sqrt(sx * sx + sy * sy + sz * sz);
            if (size < 1e-6) return false;
            sx /= size; sy /= size; sz /= size;
            along = hx * ux + hy * uy + hz * uz;
            hx -= ux * along; hy -= uy * along; hz -= uz * along;
            size = JsMath.Sqrt(hx * hx + hy * hy + hz * hz);
            // (hips edge-on to the spine: the shoulders' left for the whole of it)
            if (size < 1e-6) { hx = sx; hy = sy; hz = sz; }
            else { hx /= size; hy /= size; hz /= size; }
            f.Px = px; f.Py = py; f.Pz = pz;
            f.Ux = ux; f.Uy = uy; f.Uz = uz;
            f.Length = length;
            f.Hx = hx; f.Hy = hy; f.Hz = hz;
            f.Sx = sx; f.Sy = sy; f.Sz = sz;
            f.Twisted = hx * sx + hy * sy + hz * sz < 0.995;
            return true;
        }

        /// <summary>His left at <paramref name="u"/> of the way up the spine (a unit vector square to it).</summary>
        public void LeftAt(double u, out double lx, out double ly, out double lz)
        {
            if (!Twisted) { lx = Sx; ly = Sy; lz = Sz; return; }
            double w = u <= 0 ? 0 : u >= BodyVolume.ShouldersAt ? 1 : u / BodyVolume.ShouldersAt;
            lx = Hx + (Sx - Hx) * w; ly = Hy + (Sy - Hy) * w; lz = Hz + (Sz - Hz) * w;
            double size = JsMath.Sqrt(lx * lx + ly * ly + lz * lz);
            if (size < 1e-6) { lx = Sx; ly = Sy; lz = Sz; return; }
            lx /= size; ly /= size; lz /= size;
        }

        /// <summary>A point in the trunk's own measure: how far up the spine (0 the pelvis, 1 the neck), how far to his left of it, how far before it (m).</summary>
        public void Local(double x, double y, double z, out double u, out double across, out double fore)
        {
            double rx = x - Px, ry = y - Py, rz = z - Pz;
            u = (rx * Ux + ry * Uy + rz * Uz) / Length;
            LeftAt(u, out double lx, out double ly, out double lz);
            across = rx * lx + ry * ly + rz * lz;
            // forward = up x left
            fore = rx * (Uy * lz - Uz * ly) + ry * (Uz * lx - Ux * lz) + rz * (Ux * ly - Uy * lx);
        }

        /// <summary>The direction in the world of <paramref name="across"/> to his left and <paramref name="fore"/> before him, at <paramref name="u"/> up the spine.</summary>
        public void Outward(double u, double across, double fore, out double x, out double y, out double z)
        {
            LeftAt(u, out double lx, out double ly, out double lz);
            x = lx * across + (Uy * lz - Uz * ly) * fore;
            y = ly * across + (Uz * lx - Ux * lz) * fore;
            z = lz * across + (Ux * ly - Uy * lx) * fore;
        }
    }

    /// <summary>Where a limb's capsule lies deepest in the trunk: the place on the bone, in the trunk's measure, and the section there (the limb's own radius added).</summary>
    public struct TrunkContact
    {
        /// <summary>The share of the way along the bone (0 its root, 1 its end).</summary>
        public double S;
        public double U, Across, Fore;
        /// <summary>The section's half width and half depth there, the limb's radius and what he wears added.</summary>
        public double Wide, Deep;
        /// <summary>Under 1 inside: the place's distance from the spine as a share of the section's reach that way.</summary>
        public double Rho;

        /// <summary>The way out of the section at the place (a unit, across and fore): square to the ellipse through it; straight ahead on the spine's own line.</summary>
        public void Normal(out double across, out double fore)
        {
            double gx = Across / (Wide * Wide), gz = Fore / (Deep * Deep);
            double size = JsMath.Sqrt(gx * gx + gz * gz);
            if (size < 1e-9) { across = 0; fore = 1; return; }
            across = gx / size; fore = gz / size;
        }

        /// <summary>How far (m) the place must go the way (<paramref name="across"/>, <paramref name="fore"/>), a unit, to be out of the section; 0 where it is out.</summary>
        public double Exit(double across, double fore)
        {
            double px = Across / Wide, pz = Fore / Deep, nx = across / Wide, nz = fore / Deep;
            double inside = 1 - (px * px + pz * pz);
            if (inside <= 0) return 0;
            double along = px * nx + pz * nz, size = nx * nx + nz * nz;
            return (-along + JsMath.Sqrt(along * along + size * inside)) / size;
        }
    }

    public sealed class BodyVolume
    {
        /// <summary>The share of the way up the spine by which the trunk has turned from the hips' way to the shoulders'.</summary>
        public const double ShouldersAt = 0.8;
        /// <summary>The spine's span a limb is kept out of: an arm from just under the pelvis, a leg from over the hips (below, the thighs' own roots), to under the neck.</summary>
        public const double ArmFrom = -0.08, LegFrom = 0.12, Top = 0.92;
        /// <summary>From where along it an upper bone is held out: nearer its root it is the trunk's own (the shoulder's and the hip's muscle).</summary>
        public const double UpperArmFrom = 0.35, ThighFrom = 0.5;
        /// <summary>Room (m) for what is worn over the trunk: cloth and padding under any armour, and a rigid plate's own stand-off.</summary>
        public const double WornArmour = 0.012, WornPlate = 0.008;

        public const int Stations = 6;
        /// <summary>The trunk's greatest reach from its spine (m, a bound): nearer the floor than this, the trunk may be lying on it.</summary>
        public const double Reach = 0.3;
        /// <summary>Where up the spine the section is given: the hips, the waist, under the chest, the chest, the shoulders' line, the neck's root.</summary>
        public static double StationAt(int i) => i == 0 ? 0.02 : i == 1 ? 0.3 : i == 2 ? 0.52 : i == 3 ? 0.66 : i == 4 ? 0.8 : 0.92;

        private readonly double[] _wide = new double[Stations];
        private readonly double[] _deep = new double[Stations];
        // (the half width an arm is held out of: the ribs', never wider than the shoulder joint less the arm itself, where an arm hangs)
        private readonly double[] _ribs = new double[Stations];
        // (the widest half of any section: nothing further from the spine's line than this and its own radius touches the trunk)
        private readonly double _reach;

        /// <summary>The limbs' radii (m): each segment's own skin.</summary>
        public readonly double UpperArm, Forearm, Thigh, Shank;
        /// <summary>The head's radius (m): a ball about its particle, for his own hands and forearms.</summary>
        public readonly double Head;
        /// <summary>What he wears on his head, for the same (Body/HeadPiece.cs); null: bare-headed, nothing measured for it, or the world does not ask (WorldOptions.HeadPieceRoom). Given by the world as he is made (Engine/World.Helmets.cs), taken with the helmet.</summary>
        public HeadPiece Piece;
        /// <summary>What he wears over the trunk (m), already in the sections.</summary>
        public readonly double Worn;

        /// <summary>A body's volume, made once and kept on it; null for a body with no segments (a machine's, a beast's).</summary>
        public static BodyVolume Of(BodyModel body)
        {
            if (body == null) return null;
            BodyVolume kept = body.VolumeMemo;
            if (kept != null) return kept;
            if (body.Segments == null || body.Lengths == null || !body.Segments.ContainsKey("trunk") || !body.Segments.ContainsKey("lUpperArm") || !body.Segments.ContainsKey("lThigh")) return null;
            return body.VolumeMemo = new BodyVolume(body);
        }

        private BodyVolume(BodyModel body)
        {
            OrderedMap<string, Segment> s = body.Segments;
            Lengths L = body.Lengths;
            Segment trunk = s["trunk"];
            bool female = body.Inputs != null && body.Inputs.Sex == "female";
            // What he wears takes room over his flesh, place by place (Gear/ArmourBuild.cs RoomAt: its plates, what is behind them, mail under them).
            ArmourBuild build = body.WornBuild;
            UpperArm = s["lUpperArm"].SkinRadius + (build?.RoomAt(ArmourPlace.UpperArm) ?? 0);
            Forearm = s["lForearm"].SkinRadius + (build?.RoomAt(ArmourPlace.Forearm) ?? 0);
            Thigh = s["lThigh"].SkinRadius + (build?.RoomAt(ArmourPlace.Thigh) ?? 0);
            Shank = s["lShank"].SkinRadius + (build?.RoomAt(ArmourPlace.Shank) ?? 0);
            Head = L.HeadRadius;
            GearTraits gear = body.Gear;
            // (A kit whose kind is not written place by place: the room of a padded coat, and a plate's over it.)
            Worn = build != null ? build.RoomAt(ArmourPlace.Trunk) : gear?.Cover?.Armor != null ? WornArmour + (gear.Breastplate > 0 ? WornPlate : 0) : 0;
            // The drawn trunk's lean profile (Game/Shape Sculpt.TrunkProfilesOf) at an even build, and its fat over it.
            double R = trunk.MuscleRadius;
            double fat = Js.Max(0, trunk.SkinRadius - R);
            double hipHalf = L.HipSpan / 2 + s["lThigh"].MuscleRadius * 0.85;
            double chest = L.ShoulderSpan * 0.4;
            double waist = Js.Min(hipHalf * (female ? 0.8 : 0.9), chest);
            double hips = hipHalf * (female ? 1.07 : 1);
            double depth = R * (female ? 0.68 : 0.72);
            double ribs = L.ShoulderSpan / 2 - UpperArm;
            for (int i = 0; i < Stations; i++)
            {
                double wide, deep, fatWide, fatDeep;
                switch (i)
                {
                    case 0: wide = hips; deep = depth * 0.84; fatWide = 1.25 * (female ? 1.55 : 1.05); fatDeep = 1; break;
                    case 1: wide = waist; deep = depth * 0.8; fatWide = female ? 1.15 : 1.65; fatDeep = female ? 1.2 : 1.5; break;
                    case 2: wide = chest * 0.96; deep = depth * 1; fatWide = female ? 0.95 : 1.25; fatDeep = 1.15; break;
                    case 3: wide = chest * 1.02; deep = depth * 1.06; fatWide = female ? 0.8 : 1; fatDeep = 0.95; break;
                    case 4: wide = L.ShoulderSpan * 0.455; deep = depth * 0.86; fatWide = 0.6; fatDeep = 0.6; break;
                    default: wide = L.ShoulderSpan * 0.34; deep = depth * 0.7; fatWide = 0.47; fatDeep = 0.52; break;
                }
                _wide[i] = wide + fat * fatWide + Worn;
                _deep[i] = deep + fat * fatDeep + Worn;
                // (the ribs from under the chest up; below, the waist and the hips as they are: an arm hangs beside them)
                _ribs[i] = i >= 2 ? Js.Min(_wide[i], ribs + Worn) : _wide[i];
                _reach = Js.Max(_reach, Js.Max(_wide[i], _deep[i]));
            }
        }

        /// <summary>The trunk's section at <paramref name="u"/> of the way up the spine: its half width (for an arm, the ribs') and half depth (m).</summary>
        public void Section(double u, bool arm, out double wide, out double deep)
        {
            double[] widths = arm ? _ribs : _wide;
            if (u <= 0.02) { wide = widths[0]; deep = _deep[0]; return; }
            if (u >= 0.92) { wide = widths[Stations - 1]; deep = _deep[Stations - 1]; return; }
            int i = u < 0.3 ? 0 : u < 0.52 ? 1 : u < 0.66 ? 2 : u < 0.8 ? 3 : 4;
            double from = StationAt(i);
            double share = (u - from) / (StationAt(i + 1) - from);
            wide = widths[i] + (widths[i + 1] - widths[i]) * share;
            deep = _deep[i] + (_deep[i + 1] - _deep[i]) * share;
        }

        /// <summary>
        /// Where the capsule from (ax, ay, az) to (bx, by, bz) of radius <paramref name="r"/>, from <paramref name="from"/> of the way along it, comes nearest
        /// the spine as the trunk's section measures it (the section's reach each way counted as 1). True if it lies inside there (Rho under 1).
        /// <paramref name="arm"/>: held out of the ribs over an arm's span of the spine, else out of the whole trunk over a leg's.
        /// <paramref name="always"/>: the place is given however far out it is (Rho left infinite only where the bone is not beside the trunk at all).
        /// </summary>
        public bool Deepest(in SpineFrame f, bool arm, double r, double ax, double ay, double az, double bx, double by, double bz, double from, out TrunkContact c, bool always = false)
        {
            c = default;
            c.Rho = double.PositiveInfinity;
            // (A bone that passes the spine's line further off than the trunk's widest half and its own radius is clear: most are, and nothing more is worked out.)
            if (!always)
            {
                double pax = ax - f.Px, pay = ay - f.Py, paz = az - f.Pz, pbx = bx - f.Px, pby = by - f.Py, pbz = bz - f.Pz;
                double ha = pax * f.Ux + pay * f.Uy + paz * f.Uz, hb = pbx * f.Ux + pby * f.Uy + pbz * f.Uz;
                pax -= f.Ux * ha; pay -= f.Uy * ha; paz -= f.Uz * ha; pbx -= f.Ux * hb; pby -= f.Uy * hb; pbz -= f.Uz * hb;
                double ex = pbx - pax, ey = pby - pay, ez = pbz - paz, ee = ex * ex + ey * ey + ez * ez;
                double sn = ee < 1e-12 ? 0 : -(pax * ex + pay * ey + paz * ez) / ee;
                if (sn < 0) sn = 0; else if (sn > 1) sn = 1;
                double nx = pax + ex * sn, ny = pay + ey * sn, nz = paz + ez * sn, far = (_reach + r) * 1.15;
                if (nx * nx + ny * ny + nz * nz > far * far) return false;
            }
            f.Local(ax, ay, az, out double ua, out double xa, out double za);
            f.Local(bx, by, bz, out double ub, out double xb, out double zb);
            // The stretch of the bone within the spine's span.
            double lo = arm ? ArmFrom : LegFrom, s0 = from, s1 = 1, du = ub - ua;
            if (System.Math.Abs(du) < 1e-9) { if (ua < lo || ua > Top) return false; }
            else
            {
                double sLo = (lo - ua) / du, sTop = (Top - ua) / du;
                if (sLo > sTop) { double swap = sLo; sLo = sTop; sTop = swap; }
                if (sLo > s0) s0 = sLo;
                if (sTop < s1) s1 = sTop;
                if (s0 > s1) return false;
            }
            // Nearest the spine in the section's own measure, the section taken at each end (it changes little along one bone).
            Section(ua, arm, out double wa, out double da);
            Section(ub, arm, out double wb, out double db);
            double p0x = xa / (wa + r), p0z = za / (da + r), dx = xb / (wb + r) - p0x, dz = zb / (db + r) - p0z;
            double dd = dx * dx + dz * dz;
            double s = dd < 1e-12 ? s0 : -(p0x * dx + p0z * dz) / dd;
            if (s < s0) s = s0; else if (s > s1) s = s1;
            double qx = p0x + dx * s, qz = p0z + dz * s;
            // (well clear by the ends' sections: clear)
            if (!always && qx * qx + qz * qz >= 1.3) return false;
            double u = ua + du * s;
            Section(u, arm, out double wide, out double deep);
            // (the place itself in the frame at its own height: the trunk's turn between the bone's ends is in it)
            f.Local(ax + (bx - ax) * s, ay + (by - ay) * s, az + (bz - az) * s, out u, out double across, out double fore);
            c.S = s; c.U = u; c.Across = across; c.Fore = fore; c.Wide = wide + r; c.Deep = deep + r;
            c.Rho = JsMath.Sqrt(across * across / (c.Wide * c.Wide) + fore * fore / (c.Deep * c.Deep));
            return c.Rho < 1;
        }
    }
}
