using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>How a fort is built: its surfaces (PlaceKit.Surfaces' names), its walls' lean and foot, and what crowns them. A variant is a copy with other numbers.</summary>
    public sealed class FortStyle
    {
        /// <summary>The wall's face, its battered foot, the cordon and copings, the parapet, the walk behind it, the stain run down under the cordon (null: none).</summary>
        public string Wall = "malta-stone", Foot = "malta-foot", Trim = "malta-trim", Parapet = "malta-stone", Walk = "malta-foot", Stain = "wallstain";
        /// <summary>The face's lean (m back a metre up), and the foot's: how far out (m) and how high (m) it stands before the face.</summary>
        public double Batter = 0.09, FootOut = 1.3, FootHigh = 3;
        /// <summary>The parapet: 0 a thick one cut by embrasures, 1 plain merlons, 2 merlons with two horns (Rhodes); its height and thickness, a merlon and its gap (m), the gap's share.</summary>
        public int Crown;
        public double High = 1.7, Thick = 1.5, Every = 4.6, Gap = 0.24;
        /// <summary>The cordon's roll (m; 0: none).</summary>
        public double Cordon = 0.2;
        /// <summary>The share of the windows lit from within.</summary>
        public double Lit;

        /// <summary>The Order's Italian works on Malta, 1565: pale globigerina limestone, a heavy batter under a round cordon, a gun parapet.</summary>
        public static FortStyle Malta() => new FortStyle();

        /// <summary>The Order's older town at Rhodes, 1522: greyer stone, steep walls and tall towers, horned merlons.</summary>
        public static FortStyle Rhodes() => new FortStyle { Wall = "rhodes-stone", Foot = "rhodes-stone", Trim = "malta-trim", Parapet = "rhodes-stone", Batter = 0.03, FootOut = 1.1, FootHigh = 2.4, Crown = 2, High = 1.9, Thick = 0.6, Every = 2.9, Gap = 0.36, Cordon = 0.14 };

        /// <summary>The Company's castle on Formosa, 1661: red brick over a stone foot, lime left on the parapet.</summary>
        public static FortStyle Zeelandia() => new FortStyle { Wall = "fortbrick", Foot = "coralstone", Trim = "coralstone", Parapet = "limedbrick", Walk = "fortbrick", Batter = 0.12, FootOut = 0.5, FootHigh = 1.8, High = 1.5, Thick = 1.3, Every = 5.2, Gap = 0.22, Cordon = 0.1 };

        /// <summary>Dunnottar's red-brown rubble, plain and roofless.</summary>
        public static FortStyle Dunnottar() => new FortStyle { Wall = "dun-rubble", Foot = "dun-rubble", Trim = "dun-rubble", Parapet = "dun-rubble", Walk = "turf", Stain = null, Batter = 0.01, FootOut = 0.3, FootHigh = 1, Crown = 1, High = 1.1, Thick = 0.6, Every = 2.2, Gap = 0.4, Cordon = 0 };

        public FortStyle Copy() => (FortStyle)MemberwiseClone();
    }

    /// <summary>
    /// The fort kit (pure: no Unity; 12-22): one battered body on any outline (a curtain, a bastion, a cavalier, a square or round tower), its cordon and its crown; a gate, a sentry box, a
    /// broken end; and in FortKit.Things.cs what stands in and about it. Judged against aw-reference-images' malta, rhodes, forts-and-bastions and dunnottar photographs. Outlines go round so
    /// that each side's outward face is to the right of the way from its first corner to its second, seen from above with Unity's x to the right and z up the page.
    /// </summary>
    public static partial class FortKit
    {
        /// <summary>An outline moved out by <paramref name="by"/> m on every side, its corners kept (mitred).</summary>
        public static double[][] Outset(double[][] ring, double by)
        {
            int n = ring.Length;
            var made = new double[n][];
            for (int k = 0; k < n; k++)
            {
                double[] a = ring[(k + n - 1) % n], b = ring[k], c = ring[(k + 1) % n];
                double ux = b[0] - a[0], uz = b[1] - a[1], ul = Math.Sqrt(ux * ux + uz * uz), vx = c[0] - b[0], vz = c[1] - b[1], vl = Math.Sqrt(vx * vx + vz * vz);
                // (each side's outward normal: the way turned right)
                double px = uz / ul, pz = -ux / ul, qx = vz / vl, qz = -vx / vl, s = Math.Max(0.25, 1 + px * qx + pz * qz);
                made[k] = new double[] { b[0] + by * (px + qx) / s, b[1] + by * (pz + qz) / s };
            }
            return made;
        }

        /// <summary>An outline each of whose sides k is moved out by its own <paramref name="by"/>[k] m, its corners where the moved sides meet.</summary>
        public static double[][] OutsetSides(double[][] ring, double[] by)
        {
            int n = ring.Length;
            var made = new double[n][];
            for (int k = 0; k < n; k++)
            {
                int e = (k + n - 1) % n;
                double[] a = ring[e], b = ring[k], c = ring[(k + 1) % n];
                double ux = b[0] - a[0], uz = b[1] - a[1], ul = Math.Sqrt(ux * ux + uz * uz), vx = c[0] - b[0], vz = c[1] - b[1], vl = Math.Sqrt(vx * vx + vz * vz);
                double px = uz / ul, pz = -ux / ul, qx = vz / vl, qz = -vx / vl, det = px * qz - pz * qx, x, z;
                if (Math.Abs(det) < 0.12) { double d = Math.Max(by[e], by[k]); x = d * px; z = d * pz; }
                else { x = (by[e] * qz - by[k] * pz) / det; z = (px * by[k] - qx * by[e]) / det; }
                made[k] = new double[] { b[0] + x, b[1] + z };
            }
            return made;
        }

        /// <summary>A round or many-sided outline of <paramref name="sides"/> corners about (x, z).</summary>
        public static double[][] Round(double x, double z, double radius, int sides, double turn)
        {
            var ring = new double[sides][];
            for (int k = 0; k < sides; k++)
            {
                double a = turn + 2 * Math.PI * k / sides;
                ring[k] = new double[] { x + radius * Math.Cos(a), z + radius * Math.Sin(a) };
            }
            return ring;
        }

        /// <summary>A box's outline: its middle, its sizes along its own x and z, turned <paramref name="yaw"/> degrees.</summary>
        public static double[][] Square(double x, double z, double w, double d, double yaw)
        {
            var f = new TownFrame(new P3(x, 0, z), yaw);
            P3 a = f.P(-w / 2, 0, -d / 2), b = f.P(w / 2, 0, -d / 2), c = f.P(w / 2, 0, d / 2), e = f.P(-w / 2, 0, d / 2);
            return new double[][] { new double[] { a.X, a.Z }, new double[] { b.X, b.Z }, new double[] { c.X, c.Z }, new double[] { e.X, e.Z } };
        }

        /// <summary>
        /// A body of masonry: <paramref name="ring"/> its outline at its head, <paramref name="top"/> the world height of its walk, <paramref name="foot"/> the ground's under it (Unity x, z). Its
        /// sides lean out to a battered foot, a cordon runs round its head and a parapet stands on it. <paramref name="bare"/>: a bit for each side that has neither (it stands
        /// against another body), numbered from the ring's first corner. Not <paramref name="crowned"/>: no side has a cordon or a parapet (a wall shot down to that height). Under
        /// <paramref name="wet"/> (m: the sea's reach) nothing grows at its foot.
        /// </summary>
        public static void Body(TownMesh m, double[][] ring, double top, Func<double, double, double> foot, FortStyle st, int detail, int bare = 0, bool crowned = true, double wet = -1e9)
        {
            int n = ring.Length;
            double low = 1e9;
            for (int k = 0; k < n; k++) low = Math.Min(low, foot(ring[k][0], ring[k][1]));
            low -= 0.8;
            double high = top - low, lift = Math.Min(st.FootHigh + 0.8, high * 0.5);
            // (a side that stands against another body stands upright)
            var leanMid = new double[n];
            var leanDown = new double[n];
            for (int k = 0; k < n; k++)
            {
                bool against = (bare >> k & 1) != 0;
                leanMid[k] = against ? 0 : st.Batter * (high - lift);
                leanDown[k] = against ? 0 : st.Batter * high + st.FootOut;
            }
            double[][] mid = OutsetSides(ring, leanMid), down = OutsetSides(ring, leanDown);
            for (int k = 0; k < n; k++)
            {
                int j = (k + 1) % n;
                double[] a = ring[k], b = ring[j];
                double dx = b[0] - a[0], dz = b[1] - a[1], length = Math.Sqrt(dx * dx + dz * dz);
                if (length < 1e-6) continue;
                var out_ = new P3(dz / length, 0.1, -dx / length);
                bool plain = (bare >> k & 1) != 0;
                // (in lengths no longer than the light's own change along a wall, so a long curtain is not one ruled sheet)
                int cuts = plain || detail == 0 ? 1 : Math.Max(1, (int)Math.Round(length / 7));
                for (int c = 0; c < cuts; c++)
                {
                    double t0 = c / (double)cuts, t1 = (c + 1) / (double)cuts, u = length * t0, tone = 0.94 + 0.06 * TownMesh.Hash(c, k, 51);
                    m.Quad(st.Foot, On(down, k, j, t0, low), On(down, k, j, t1, low), On(mid, k, j, t1, low + lift), On(mid, k, j, t0, low + lift), out_, 0.5, 0.82, u, 0);
                    m.Quad(st.Wall, On(mid, k, j, t0, low + lift), On(mid, k, j, t1, low + lift), On(ring, k, j, t1, top), On(ring, k, j, t0, top), out_, 0.84 * tone, tone, u, lift);
                }
                if (plain) continue;
                Weather(m, a, b, length, ring, mid, k, j, top, low + lift, st, detail);
                if (detail >= 2) Growth(m, a, b, length, mid, down, k, j, top, low, low + lift, foot, wet, st);
                if (!crowned) continue;
                if (st.Cordon > 0) Roll(m, ring, k, top, st, detail, bare);
                Crown(m, a, b, top, st, detail, k);
            }
            // the walk
            double cx = 0, cz = 0;
            for (int k = 0; k < n; k++) { cx += ring[k][0] / n; cz += ring[k][1] / n; }
            for (int k = 0; k < n; k++) m.Tri(st.Walk, new P3(cx, top, cz), new P3(ring[k][0], top, ring[k][1]), new P3(ring[(k + 1) % n][0], top, ring[(k + 1) % n][1]), P3.Up, 0.9);
        }

        private static P3 On(double[][] ring, int k, int j, double t, double y) => new P3(ring[k][0] + (ring[j][0] - ring[k][0]) * t, y, ring[k][1] + (ring[j][1] - ring[k][1]) * t);

        /// <summary>The dark runs of rain under the cordon, and single courses' blocks worn darker or paler than the rest, a finger proud of the face.</summary>
        private static void Weather(TownMesh m, double[] a, double[] b, double length, double[][] ring, double[][] mid, int k, int j, double top, double foot, FortStyle st, int detail)
        {
            if (detail == 0 || top - foot < 2) return;
            double nx = (b[1] - a[1]) / length, nz = -(b[0] - a[0]) / length, h = top - foot;
            int seed = (int)Math.Floor(a[0] * 7 + a[1] * 13);
            P3 Face(double u, double y, double proud)
            {
                double t = u / length, s = (y - foot) / h;
                double x0 = mid[k][0] + (mid[j][0] - mid[k][0]) * t, z0 = mid[k][1] + (mid[j][1] - mid[k][1]) * t, x1 = a[0] + (b[0] - a[0]) * t, z1 = a[1] + (b[1] - a[1]) * t;
                return new P3(x0 + (x1 - x0) * s + nx * proud, y, z0 + (z1 - z0) * s + nz * proud);
            }
            var out_ = new P3(nx, 0.1, nz);
            if (st.Stain != null)
            {
                // (12-23: thinned: the wall's shader stains the face itself now, the runs only where the cordon's joints let the water through)
                int runs = (int)Math.Floor(length * (detail >= 2 ? 0.6 : 0.3));
                for (int i = 0; i < runs; i++)
                {
                    // (in clumps along the wall, where the cordon's joints let the water through)
                    double at = length * (i + TownMesh.Hash(i, seed, 52)) / runs;
                    if (PlaceRelief.Noise((a[0] + (b[0] - a[0]) * at / length) / 7, (a[1] + (b[1] - a[1]) * at / length) / 7, 53) < 0.02) continue;
                    double wide = 0.12 + 0.3 * TownMesh.Hash(i, seed, 54), run = h * (0.12 + 0.5 * Math.Pow(TownMesh.Hash(i, seed, 55), 2));
                    double u0 = Math.Max(0.1, at - wide / 2), u1 = Math.Min(length - 0.1, at + wide / 2), slim = (u1 - u0) * 0.28;
                    if (u1 <= u0) continue;
                    // (final: the common stain is the wall's own stone, dark, so a wall's cell is not one more piece to draw for a hundred triangles of run-off)
                    bool own = st.Stain == "wallstain";
                    m.Quad(own ? st.Wall : st.Stain, Face(u0 + slim, top - run, 0.012), Face(u1 - slim, top - run, 0.012), Face(u1, top - st.Cordon, 0.012), Face(u0, top - st.Cordon, 0.012), out_, own ? 0.5 : 0.95, own ? 0.38 : 0.75);
                }
            }
            if (detail < 2) return;
            int blocks = (int)Math.Floor(length * h * 0.16);
            for (int i = 0; i < blocks; i++)
            {
                double w = 0.45 + 0.5 * TownMesh.Hash(i, seed, 56), course = 0.36, u = 0.2 + (length - w - 0.4) * TownMesh.Hash(i, seed, 57), y = foot + course * Math.Floor((h - 0.7) / course * TownMesh.Hash(i, seed, 58));
                if (u < 0) continue;
                double tone = 0.66 + 0.34 * TownMesh.Hash(i, seed, 59);
                m.Quad(st.Wall, Face(u, y, 0.02), Face(u + w, y, 0.02), Face(u + w, y + course, 0.02), Face(u, y + course, 0.02), out_, tone * 0.85, tone, i * 1.7, i * 0.9);
            }
        }

        /// <summary>
        /// The cordon: a half-round course along side <paramref name="k"/>'s head. Its ends are mitred where the next side is dressed too, so a salient corner's two rolls meet and leave
        /// no notch; against a bare side (another body's) it ends square, as the next body's roll begins there.
        /// </summary>
        private static void Roll(TownMesh m, double[][] ring, int k, double top, FortStyle st, int detail, int bare)
        {
            int n = ring.Length, j = (k + 1) % n, e = (k + n - 1) % n, after = (j + 1) % n;
            double[] a = ring[k], b = ring[j];
            double dx = b[0] - a[0], dz = b[1] - a[1], length = Math.Sqrt(dx * dx + dz * dz), nx = dz / length, nz = -dx / length, r = st.Cordon;
            double[] ma = (bare >> e & 1) == 0 ? Mitre(ring[e], a, b) : new double[] { nx, nz }, mb = (bare >> j & 1) == 0 ? Mitre(a, b, ring[after]) : new double[] { nx, nz };
            int arcs = detail >= 2 ? 4 : detail == 1 ? 2 : 1;
            for (int i = 0; i < arcs; i++)
            {
                double q0 = Math.PI * i / arcs - Math.PI / 2, q1 = Math.PI * (i + 1) / arcs - Math.PI / 2, qm = (q0 + q1) / 2;
                double o0 = r * Math.Cos(q0), o1 = r * Math.Cos(q1), y0 = top - 0.05 + r * Math.Sin(q0), y1 = top - 0.05 + r * Math.Sin(q1);
                if (arcs == 1) { o0 = r; o1 = r; }
                m.Quad(st.Trim, new P3(a[0] + ma[0] * o0, y0, a[1] + ma[1] * o0), new P3(b[0] + mb[0] * o0, y0, b[1] + mb[1] * o0), new P3(b[0] + mb[0] * o1, y1, b[1] + mb[1] * o1), new P3(a[0] + ma[0] * o1, y1, a[1] + ma[1] * o1),
                    new P3(nx * Math.Cos(qm), Math.Sin(qm), nz * Math.Cos(qm)), 0.6 + 0.4 * i / arcs, 0.6 + 0.4 * (i + 1) / arcs);
            }
        }

        /// <summary>How far (per metre out) corner <paramref name="b"/> moves when both its sides move out a metre (the mitre Outset makes).</summary>
        private static double[] Mitre(double[] a, double[] b, double[] c)
        {
            double ux = b[0] - a[0], uz = b[1] - a[1], ul = Math.Max(1e-6, Math.Sqrt(ux * ux + uz * uz)), vx = c[0] - b[0], vz = c[1] - b[1], vl = Math.Max(1e-6, Math.Sqrt(vx * vx + vz * vz));
            double px = uz / ul, pz = -ux / ul, qx = vz / vl, qz = -vx / vl, s = Math.Max(0.25, 1 + px * qx + pz * qz);
            return new double[] { (px + qx) / s, (pz + qz) / s };
        }

        /// <summary>
        /// What grows on a near wall and what the weather has taken from it (12-23, the owner's rampart and harbour pictures): tufts of dry plants at its foot, thickest in clumps, on the cordon
        /// and in a few joints of its face; and a few blocks pitted or gone, shallow hollows dark under their heads. <paramref name="down"/>: the foot's outline at <paramref name="low"/>,
        /// <paramref name="mid"/> where the foot meets the face at <paramref name="face"/>.
        /// </summary>
        private static void Growth(TownMesh m, double[] a, double[] b, double length, double[][] mid, double[][] down, int k, int j, double top, double low, double face, Func<double, double, double> foot, double wet, FortStyle st)
        {
            double nx = (b[1] - a[1]) / length, nz = -(b[0] - a[0]) / length, h = top - face, lift = face - low;
            int seed = (int)Math.Floor(a[0] * 11 + a[1] * 17);
            var out_ = new P3(nx, 0.1, nz);
            // the foot: each tuft where the ground meets the battered foot
            int tufts = (int)Math.Floor(length * 0.45);
            for (int i = 0; i < tufts; i++)
            {
                double t = (i + TownMesh.Hash(i, seed, 141)) / tufts;
                double dx0 = down[k][0] + (down[j][0] - down[k][0]) * t, dz0 = down[k][1] + (down[j][1] - down[k][1]) * t, mx = mid[k][0] + (mid[j][0] - mid[k][0]) * t, mz = mid[k][1] + (mid[j][1] - mid[k][1]) * t;
                double g = foot(dx0 + nx * 0.3, dz0 + nz * 0.3);
                if (g < wet || PlaceRelief.Noise(dx0 / 5, dz0 / 5, 142) < -0.15) continue;
                double s = Math.Max(0, Math.Min(1, (g - low) / Math.Max(0.1, lift)));
                double x = dx0 + (mx - dx0) * s + nx * 0.12, z = dz0 + (mz - dz0) * s + nz * 0.12;
                Tuft(m, x, g - 0.05, z, nx, nz, 0.5 + 0.6 * TownMesh.Hash(i, seed, 143), TownMesh.Hash(i, seed, 144) < 0.55 ? "dryscrub" : "scrub", seed + i);
            }
            if (h < 2) return;
            // the cordon's head, and the joints of the face, few
            P3 Face(double u, double y, double proud)
            {
                double tt = u / length, ss = (y - face) / h;
                double x0 = mid[k][0] + (mid[j][0] - mid[k][0]) * tt, z0 = mid[k][1] + (mid[j][1] - mid[k][1]) * tt, x1 = a[0] + (b[0] - a[0]) * tt, z1 = a[1] + (b[1] - a[1]) * tt;
                return new P3(x0 + (x1 - x0) * ss + nx * proud, y, z0 + (z1 - z0) * ss + nz * proud);
            }
            int high = (int)Math.Floor(length * 0.08 + length * h * 0.005);
            for (int i = 0; i < high; i++)
            {
                double u = 0.4 + (length - 0.8) * TownMesh.Hash(i, seed, 145), y = TownMesh.Hash(i, seed, 146) < 0.5 && st.Cordon > 0 ? top - 0.05 + st.Cordon * 0.6 : face + (h - 0.6) * TownMesh.Hash(i, seed, 147);
                P3 p = Face(u, y, st.Cordon > 0 && y > top - 0.2 ? st.Cordon * 0.7 : 0.04);
                Tuft(m, p.X, p.Y, p.Z, nx * 1.6, nz * 1.6, 0.3 + 0.3 * TownMesh.Hash(i, seed, 148), TownMesh.Hash(i, seed, 149) < 0.4 ? "scrub" : "dryscrub", seed + 50 + i);
            }
            // (the hollows: a block's face gone, its head in shadow; proud of the worn blocks and the runs, so none flickers through it)
            int holes = (int)Math.Floor(length * h * 0.014);
            for (int i = 0; i < holes; i++)
            {
                double w = 0.4 + 0.55 * TownMesh.Hash(i, seed, 150), hh = 0.25 + 0.3 * TownMesh.Hash(i, seed, 151), u = 0.3 + (length - w - 0.6) * TownMesh.Hash(i, seed, 152), y = face + 0.3 + (h - hh - 0.9) * Math.Pow(TownMesh.Hash(i, seed, 153), 1.6);
                if (u < 0 || y + hh > top - 0.4) continue;
                double tone = 0.85 + 0.15 * TownMesh.Hash(i, seed, 154);
                m.Quad(st.Wall, Face(u, y, 0.026), Face(u + w, y, 0.026), Face(u + w, y + hh, 0.026), Face(u, y + hh, 0.026), out_, 0.66 * tone, 0.3 * tone, i * 1.3, i * 0.7);
            }
        }

        /// <summary>A tuft of dry plants, three blades fanned from a root at (x, y, z), leaning out along (ox, oz) (a wall's way out; 0: upright).</summary>
        public static void Tuft(TownMesh m, double x, double y, double z, double ox, double oz, double size, string surface, int seed)
        {
            // (pass 2: three broad blades were flat wedges a metre across. Six dry stems, each a thin spike)
            for (int k = 0; k < 6; k++)
            {
                double a = 2 * Math.PI * (k / 6.0 + 0.3 * TownMesh.Hash(seed, k, 155)), ca = Math.Cos(a), sa = Math.Sin(a);
                double w = 0.02 + size * 0.035 * (0.6 + 0.8 * TownMesh.Hash(seed, k, 156)), h = size * (0.3 + 0.45 * TownMesh.Hash(seed, k, 157)), lean = 0.25 + 0.5 * TownMesh.Hash(seed, k, 158);
                double lx = (ox * 0.35 + ca * lean) * h, lz = (oz * 0.35 + sa * lean) * h;
                m.Tri(surface, new P3(x + sa * w, y, z - ca * w), new P3(x - sa * w, y, z + ca * w), new P3(x + lx, y + h, z + lz), new P3(ca, 0.5, sa), 0.9);
            }
        }

        /// <summary>What stands on a side's head, its outer face over the wall's: a gun parapet cut by splayed embrasures, plain merlons, or horned ones. <paramref name="alt"/>: the side's
        /// number, its gun parapet's head a centimetre higher on every other side, so two sides' heads overlapping inside a corner never lie in one plane.</summary>
        public static void Crown(TownMesh m, double[] a, double[] b, double top, FortStyle st, int detail, int alt = 0)
        {
            double dx = b[0] - a[0], dz = b[1] - a[1], length = Math.Sqrt(dx * dx + dz * dz);
            // (local x from b to a: then +z is the way out)
            var f = new TownFrame(new P3((a[0] + b[0]) / 2, top, (a[1] + b[1]) / 2), Math.Atan2(dz, -dx) * 180 / Math.PI);
            int count = Math.Max(1, (int)Math.Round(length / st.Every));
            double pitch = length / count, gap = pitch * st.Gap, t = st.Thick;
            if (st.Crown == 0 || detail > 0) m.Box(st.Parapet, f, -length / 2, length / 2, 0, (st.Crown == 0 ? 0.55 : 0.75) + 0.01 * (alt % 2), -t, 0, 0.8);
            for (int k = 0; k < count; k++)
            {
                double x0 = -length / 2 + pitch * k + gap / 2, x1 = x0 + pitch - gap, low = st.Crown == 0 ? 0.55 : detail > 0 ? 0.75 : 0;
                if (st.Crown == 0)
                {
                    // (the cheeks splay out: the gap wider at the face than at the gun; the top falls away to the front)
                    double s = gap * 0.28;
                    P3 a0 = f.P(x0 - s, low, -t), b0 = f.P(x1 + s, low, -t), c0 = f.P(x1 - s, low, 0), d0 = f.P(x0 + s, low, 0);
                    P3 a1 = f.P(x0 - s, st.High, -t), b1 = f.P(x1 + s, st.High, -t), c1 = f.P(x1 - s, st.High - 0.3, 0), d1 = f.P(x0 + s, st.High - 0.3, 0);
                    m.Quad(st.Parapet, d0, c0, c1, d1, f.Way(0, 0, 1), 0.85, 1, x0);
                    m.Quad(st.Parapet, b0, a0, a1, b1, f.Way(0, 0, -1), 0.8, 0.95, x0);
                    m.Quad(st.Parapet, c0, b0, b1, c1, f.Way(1, 0, 0.2), 0.7, 0.95);
                    m.Quad(st.Parapet, a0, d0, d1, a1, f.Way(-1, 0, 0.2), 0.7, 0.95);
                    m.Quad(st.Trim, d1, c1, b1, a1, P3.Up, 1, 0.95, x0);
                    continue;
                }
                if (st.Crown == 1 || detail == 0) { m.Box(st.Parapet, f, x0, x1, low, st.High, -t, 0, 0.9); continue; }
                double xm = (x0 + x1) / 2;
                m.Beam(st.Parapet, f, x0, xm, low, low, st.High + 0.32, st.High - 0.06, -t, 0, 0.9);
                m.Beam(st.Parapet, f, xm, x1, low, low, st.High - 0.06, st.High + 0.32, -t, 0, 0.9);
                if (detail >= 2) m.Box("dark", f, xm - 0.05, xm + 0.05, low + 0.15, low + 0.75, 0, 0.012, 1, false, false);
            }
        }

        /// <summary>Corbels carrying a tower's crown out past its wall (machicolation), and the band they carry; the crown stands on it. <paramref name="ring"/>: the wall's own outline.</summary>
        public static void Machicolation(TownMesh m, double[][] ring, double top, FortStyle st, int detail, double by = 0.6)
        {
            double[][] wide = Outset(ring, by);
            for (int k = 0; k < ring.Length; k++)
            {
                double[] a = wide[k], b = wide[(k + 1) % ring.Length];
                double dx = b[0] - a[0], dz = b[1] - a[1], length = Math.Sqrt(dx * dx + dz * dz);
                var f = new TownFrame(new P3((a[0] + b[0]) / 2, top, (a[1] + b[1]) / 2), Math.Atan2(dz, -dx) * 180 / Math.PI);
                m.Box(st.Wall, f, -length / 2, length / 2, -0.55, 0, -by - 0.1, 0, 0.9, true);
                int corbels = detail == 0 ? 0 : Math.Max(1, (int)Math.Round(length / 0.85));
                for (int c = 0; c < corbels; c++)
                {
                    double x = -length / 2 + length * (c + 0.5) / corbels;
                    m.Box(st.Trim, f, x - 0.16, x + 0.16, -1.0, -0.55, -by - 0.1, -0.08, 0.7, true, false);
                    m.Box(st.Trim, f, x - 0.16, x + 0.16, -1.45, -1.0, -by - 0.1, -0.3, 0.55, true, false);
                }
                Crown(m, a, b, top, st, detail, k);
            }
        }

        /// <summary>
        /// A blind arcade along side <paramref name="k"/> of a body (as <see cref="Body"/> stands it: the same <paramref name="ring"/>, <paramref name="top"/> and ground): <paramref name="count"/>
        /// round arches on square piers standing out from the battered face above its foot, a plain band over them under the cordon (the owner's sunny fort over its rocks). The piers run
        /// down into the foot and their backs into the face, so nothing shows behind them.
        /// </summary>
        public static void Arcade(TownMesh m, double[][] ring, int k, double top, Func<double, double, double> foot, FortStyle st, int detail, int count)
        {
            int n = ring.Length, j = (k + 1) % n;
            double low = 1e9;
            for (int i = 0; i < n; i++) low = Math.Min(low, foot(ring[i][0], ring[i][1]));
            low -= 0.8;
            double high = top - low, lift = Math.Min(st.FootHigh + 0.8, high * 0.5), lean = st.Batter * (high - lift);
            double[] a = ring[k], b = ring[j];
            double dx = b[0] - a[0], dz = b[1] - a[1], length = Math.Sqrt(dx * dx + dz * dz);
            if (length < 4 || count < 1) return;
            double nx = dz / length, nz = -dx / length, proud = 0.35, deep = proud + lean + 0.4;
            // (local x from b to a, +z out; the frame's foot on the face's foot line, the arcade's front proud of it)
            var f = new TownFrame(new P3((a[0] + b[0]) / 2 + nx * (lean + proud), 0, (a[1] + b[1]) / 2 + nz * (lean + proud)), Math.Atan2(dz, -dx) * 180 / Math.PI);
            double y0 = low + lift - 1.0, y1 = top - 0.3, band = y1 - 0.5, bay = (length - 0.6) / count, pier = Math.Min(1.3, bay * 0.22), r = (bay - pier) / 2, spring = Math.Max(y0 + 1.6, band - 0.35 - r), half = (length - 0.6) / 2;
            if (band - y0 < r + 2.0) return;
            int arc = detail >= 2 ? 8 : 4;
            m.Box(st.Trim, f, -half - 0.1, half + 0.1, band, y1, -deep, 0.12, 0.9);
            for (int i = 0; i <= count; i++)
            {
                double x = -half + bay * i;
                m.Box(st.Wall, f, i == 0 ? x : x - pier / 2, i == count ? x : x + pier / 2, y0, band, -deep, 0, 0.7, false, false);
            }
            for (int i = 0; i < count; i++)
            {
                double c = -half + bay * (i + 0.5);
                for (int q = 0; q < arc; q++)
                {
                    double q0 = Math.PI * q / arc, q1 = Math.PI * (q + 1) / arc, qm = (q0 + q1) / 2, x0 = c - r * Math.Cos(q0), x1 = c - r * Math.Cos(q1), h0 = spring + r * Math.Sin(q0), h1 = spring + r * Math.Sin(q1);
                    // (the spandrel from the arch up to the band, the soffit back into the wall, the arch's ring of voussoirs a finger proud)
                    m.Quad(st.Wall, f.P(x0, h0, 0), f.P(x1, h1, 0), f.P(x1, band, 0), f.P(x0, band, 0), f.Way(0, 0, 1), 0.9, 0.95, x0);
                    m.Quad(st.Wall, f.P(x0, h0, 0), f.P(x1, h1, 0), f.P(x1, h1, -deep), f.P(x0, h0, -deep), f.Way(Math.Cos(qm), -Math.Sin(qm), 0), 0.5, 0.5);
                    if (detail > 0)
                        m.Quad(st.Trim, f.P(x0, h0, 0.03), f.P(x1, h1, 0.03), f.P(c - (r + 0.32) * Math.Cos(q1), spring + (r + 0.32) * Math.Sin(q1), 0.03), f.P(c - (r + 0.32) * Math.Cos(q0), spring + (r + 0.32) * Math.Sin(q0), 0.03),
                            f.Way(0, 0, 1), q % 2 == 0 ? 0.95 : 0.82, q % 2 == 0 ? 0.95 : 0.82);
                }
            }
        }

        /// <summary>
        /// A wall's broken end: the curtain from <paramref name="z0"/> up to its whole height at <paramref name="z1"/> in ragged steps (its face at <paramref name="x"/>, <paramref name="deep"/> m
        /// through toward -x), blocks lying on them and thrown down at its foot.
        /// </summary>
        public static void BrokenEnd(TownMesh m, double x, double deep, double z0, double z1, double low, double high, Func<double, double, double> foot, FortStyle st, int detail, int seed)
        {
            int steps = 4;
            for (int k = 0; k < steps; k++)
            {
                double a = z0 + (z1 - z0) * k / steps, b = z0 + (z1 - z0) * (k + 1) / steps, top = low + (high - low) * (k + 0.15 + 0.5 * TownMesh.Hash(k, seed, 61)) / steps;
                double from = Math.Min(a, b), to = Math.Max(a, b);
                Body(m, new double[][] { new double[] { x - deep, from }, new double[] { x, from }, new double[] { x, to }, new double[] { x - deep, to } }, top, foot, st, Math.Min(detail, 1), 13, false);
                for (int i = 0; i < (detail >= 2 ? 7 : 3); i++)
                    Block(m, x - deep * TownMesh.Hash(i, k, seed), top, a + (b - a) * (0.55 + 0.4 * TownMesh.Hash(k, i, seed + 1)), 0.35 + 0.4 * TownMesh.Hash(i, k, seed + 2), st.Wall, seed + i * 7 + k);
            }
            for (int i = 0; i < (detail >= 2 ? 40 : 14); i++)
            {
                double out_ = 5 * Math.Pow(TownMesh.Hash(i, 1, seed), 1.4), bx = x + 0.6 + out_, bz = z0 + (z1 - z0) * (TownMesh.Hash(i, 2, seed) * 1.15 + 0.14);
                Block(m, bx, foot(bx, bz) + Math.Max(0, 0.9 - out_ * 0.4) * TownMesh.Hash(i, 3, seed), bz, 0.25 + 0.6 * TownMesh.Hash(i, 4, seed), st.Wall, seed + i);
            }
        }

        /// <summary>One squared block of masonry fallen as it lies.</summary>
        public static void Block(TownMesh m, double x, double y, double z, double size, string surface, int seed) =>
            m.Lump(surface, new P3(x, y + size * 0.25, z), new P3(size * 0.75, size * 0.45, size * 0.6), 360 * TownMesh.Hash(seed, 1, 62), 0.05, 5, seed, 0.8, 6, 3);

        /// <summary>
        /// A gate in a wall whose face is local z 0: a stone frontispiece standing <paramref name="proud"/> m out, a round arch <paramref name="way"/> m wide on it, pilasters, a cornice and a
        /// tablet for the arms; its leaves of oak set back in the dark.
        /// </summary>
        public static void Gate(TownMesh m, TownFrame f, double way, double high, double proud, FortStyle st, int detail)
        {
            double a = way / 2, spring = high * 0.42, hw = way * 1.25, t = proud;
            int arc = detail >= 2 ? 12 : 6;
            P3 Arc(double q, double r, double z) => f.P(-(a + r) * Math.Cos(q), spring + (a + r) * Math.Sin(q), z);
            foreach (int s in Sides) m.Box(st.Trim, f, s > 0 ? a : -hw, s > 0 ? hw : -a, -0.6, high, -1, t, 0.65, false, true);
            for (int k = 0; k < arc; k++)
            {
                double q0 = Math.PI * k / arc, q1 = Math.PI * (k + 1) / arc, qm = (q0 + q1) / 2;
                m.Quad(st.Trim, Arc(q0, 0, t), Arc(q1, 0, t), f.P(-a * Math.Cos(q1), high, t), f.P(-a * Math.Cos(q0), high, t), f.Way(0, 0, 1), 0.9, 1, k);
                m.Quad(st.Wall, Arc(q0, 0, t + 0.05), Arc(q1, 0, t + 0.05), Arc(q1, 0.35, t + 0.05), Arc(q0, 0.35, t + 0.05), f.Way(0, 0, 1), k % 2 == 0 ? 0.95 : 0.8, k % 2 == 0 ? 0.95 : 0.8);
                m.Quad(st.Trim, Arc(q0, 0, -1), Arc(q1, 0, -1), Arc(q1, 0, t), Arc(q0, 0, t), f.Way(Math.Cos(qm), -Math.Sin(qm), 0), 0.5, 0.5);
            }
            m.Box(st.Trim, f, -a, a, high - 0.2, high, -1, t, 0.9);
            m.Box("darkwood", f, -a, a, 0, spring + a, -0.9, -0.7, 0.6, false, false);
            foreach (int s in Sides) m.Box(st.Trim, f, s * hw * 0.82 - 0.28, s * hw * 0.82 + 0.28, -0.6, high, t, t + 0.2, 0.7);
            m.Box(st.Trim, f, -hw - 0.25, hw + 0.25, high, high + 0.4, -1, t + 0.4, 0.8, true);
            m.Box(st.Trim, f, -way * 0.4, way * 0.4, high + 0.4, high + 1.9, -0.4, t * 0.5, 0.9);
            m.Box("marble", f, -way * 0.28, way * 0.28, high + 0.6, high + 1.7, t * 0.5, t * 0.5 + 0.05);
        }

        private static readonly int[] Sides = { -1, 1 };

        /// <summary>A sentry box (gardjola) at a bastion's point: a six-sided turret on a moulded stem growing out of the wall's corner, windows, a cornice, a ribbed dome and its knob. The frame's foot: the parapet's foot.</summary>
        public static void Gardjola(TownMesh m, TownFrame f, FortStyle st, int detail)
        {
            int n = 6;
            m.Pole(st.Trim, f.P(0, -2.2, 0), f.P(0, -0.6, 0), 0.25, 1.0, n);
            m.Pole(st.Trim, f.P(0, -0.6, 0), f.P(0, -0.4, 0), 1.2, 1.2, n, true);
            m.Pole(st.Wall, f.P(0, -0.4, 0), f.P(0, 2.7, 0), 1.0, 0.95, n);
            m.Pole(st.Trim, f.P(0, 2.7, 0), f.P(0, 2.95, 0), 1.05, 1.3, n);
            m.Pole(st.Trim, f.P(0, 2.95, 0), f.P(0, 3.1, 0), 1.3, 1.3, n, true);
            double[] up = { 3.1, 3.55, 3.9, 4.1 }, wide = { 1.0, 0.85, 0.5, 0.22 };
            for (int k = 0; k < 3; k++) m.Pole(st.Wall, f.P(0, up[k], 0), f.P(0, up[k + 1], 0), wide[k], wide[k + 1], n);
            m.Pole(st.Trim, f.P(0, 4.1, 0), f.P(0, 4.45, 0), 0.22, 0.14, n);
            m.Pole(st.Trim, f.P(0, 4.45, 0), f.P(0, 4.75, 0), 0.24, 0.05, n, true);
            for (int k = 0; k < n && detail > 0; k++)
            {
                // (a window in each side that looks out)
                TownFrame g = f.Child(0, 0, 0, 60 * k + 30);
                m.Box("dark", g, -0.24, 0.24, 1.25, 2.0, 0.83, 0.87, 1, false, false);
            }
        }
    }
}
