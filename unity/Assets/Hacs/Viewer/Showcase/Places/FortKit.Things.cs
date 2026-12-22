using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>What stands in a coast's fort and about it: flat-roofed stone houses, a church, roofless ruins, guns and gabions, ships and small boats, huts, a pier, palms and cypresses, shore rocks.</summary>
    public static partial class FortKit
    {
        // ---- houses

        /// <summary>
        /// A flat-roofed stone town house, its front local +z: storeys marked by a string course, tall windows with shutters, a door under a lintel, a parapet round the roof, a rooftop room on
        /// some.
        /// </summary>
        public static void House(TownMesh m, TownFrame f, double w, double d, int floors, FortStyle st, int detail, int seed, double under)
        {
            const double storey = 3.3;
            double high = storey * floors + 0.3;
            m.Box(st.Wall, f, -w / 2, w / 2, -under, high + 0.7, -d / 2, d / 2, 0.6, false, false);
            m.Box(st.Walk, f, -w / 2 + 0.3, w / 2 - 0.3, high - 0.1, high, -d / 2 + 0.3, d / 2 - 0.3, 0.7);
            // (the parapet's top and inner faces)
            foreach (int s in Sides)
            {
                m.Box(st.Trim, f, -w / 2 - 0.06, w / 2 + 0.06, high + 0.7, high + 0.82, s > 0 ? d / 2 - 0.32 : -d / 2 - 0.06, s > 0 ? d / 2 + 0.06 : -d / 2 + 0.32, 0.9);
                m.Box(st.Trim, f, s > 0 ? w / 2 - 0.32 : -w / 2 - 0.06, s > 0 ? w / 2 + 0.06 : -w / 2 + 0.32, high + 0.7, high + 0.82, -d / 2 + 0.32, d / 2 - 0.32, 0.9);
            }
            if (TownMesh.Hash(seed, 1, 71) < 0.45)
            {
                double rx = (TownMesh.Hash(seed, 2, 71) - 0.5) * w * 0.3, rw = w * 0.4;
                m.Box(st.Wall, f, rx - rw / 2, rx + rw / 2, high, high + 2.7, -d * 0.42, -d * 0.05, 0.85);
            }
            if (detail == 0) return;
            for (int k = 1; k < floors; k++) m.Box(st.Trim, f, -w / 2 - 0.05, w / 2 + 0.05, storey * k, storey * k + 0.18, d / 2, d / 2 + 0.08, 0.9, true);
            int bays = Math.Max(2, (int)Math.Round(w / 2.7));
            for (int side = 0; side < 4; side++)
            {
                TownFrame g = f.Child(0, 0, 0, 90 * side);
                double z = side % 2 == 0 ? d / 2 : w / 2, run = side % 2 == 0 ? w : d;
                int n = side == 0 ? bays : Math.Max(1, (int)Math.Round(run / 4));
                for (int k = 0; k < n; k++)
                    for (int level = 0; level < floors; level++)
                    {
                        double x = -run / 2 + run * (k + 0.5) / n, y = storey * level + 1.0, h = level == 0 ? 1.1 : 1.7, hw = 0.42;
                        if (side != 0 && TownMesh.Hash(seed + side, k * 5 + level, 72) < 0.45) continue;
                        if (side == 0 && level == 0 && k == bays - 2)
                        {
                            m.Box("darkwood", g, x - 0.6, x + 0.6, 0, 2.3, z, z + 0.04, 0.6);
                            m.Box(st.Trim, g, x - 0.85, x + 0.85, 2.3, 2.6, z, z + 0.12, 0.9, true);
                            continue;
                        }
                        m.Box(TownMesh.Hash(seed, k * 7 + level, 73) < st.Lit ? "shoji" : "dark", g, x - hw, x + hw, y, y + h, z, z + 0.012, 1, false, false);
                        m.Box(st.Trim, g, x - hw - 0.12, x + hw + 0.12, y - 0.16, y, z, z + 0.12, 0.9, true);
                        if (detail < 2) continue;
                        m.Box(st.Trim, g, x - hw - 0.1, x + hw + 0.1, y + h, y + h + 0.16, z, z + 0.07, 0.95, true);
                        string shutter = TownMesh.Hash(seed, 3, 74) < 0.5 ? "shutter-green" : "shutter-brown";
                        if (TownMesh.Hash(seed, k * 3 + level, 75) < 0.6) foreach (int s in Sides) m.Box(shutter, g, s > 0 ? x + hw : x - 2 * hw, s > 0 ? x + 2 * hw : x - hw, y, y + h, z, z + 0.05, 0.9);
                    }
            }
        }

        /// <summary>A small conventual church, its front local +z: a pedimented front between two square belfries, a dome on its drum behind.</summary>
        public static void Church(TownMesh m, TownFrame f, FortStyle st, int detail)
        {
            m.Box(st.Wall, f, -6, 6, -1, 11, -22, 0, 0.65);
            m.Box(st.Wall, f, -4.2, 4.2, 11, 12.4, -0.8, 0.4, 0.9, true);
            foreach (int s in Sides) m.Beam(st.Trim, f, s > 0 ? 0 : -4.6, s > 0 ? 4.6 : 0, 12.4, 12.4, s > 0 ? 14.6 : 12.5, s > 0 ? 12.5 : 14.6, -0.8, 0.5, 0.9, true);
            foreach (int s in Sides)
            {
                double x = s * 7;
                m.Box(st.Wall, f, x - 1.9, x + 1.9, -1, 15, -3.4, 0.4, 0.65);
                m.Box(st.Trim, f, x - 2.1, x + 2.1, 11, 11.3, -3.6, 0.6, 0.9, true);
                m.Box(st.Trim, f, x - 2.2, x + 2.2, 15, 15.4, -3.7, 0.7, 0.9, true);
                m.Pole(st.Wall, f.P(x, 15.4, -1.5), f.P(x, 19, -1.5), 1.9, 0.15, 8);
                if (detail > 0) for (int k = 0; k < 4; k++) m.Box("dark", new TownFrame(f.P(x, 0, -1.5), f.Yaw + 90 * k), -0.55, 0.55, 12, 14.2, 1.9, 1.92, 1, false, false);
            }
            for (int k = 1; k < 4; k++) m.Box(st.Trim, f, -6.1, 6.1, 11 * k / 3.0 - 0.15, 11 * k / 3.0 + 0.1, 0, 0.25, 0.9, true);
            if (detail > 0)
            {
                m.Box("darkwood", f, -1.2, 1.2, 0, 3.6, 0, 0.05, 0.6);
                m.Box(st.Trim, f, -1.7, 1.7, 3.6, 4.1, 0, 0.35, 0.9, true);
                m.Box("dark", f, -0.9, 0.9, 5.2, 7.6, 0, 0.03, 1, false, false);
                for (int k = 0; k < 4; k++) foreach (int s in Sides) m.Box("dark", f, s > 0 ? 6 : -6.02, s > 0 ? 6.02 : -6, 5.5, 8, -5 - 4 * k, -3.8 - 4 * k, 1, false, false);
            }
            // the dome on its drum
            m.Pole(st.Wall, f.P(0, 11, -15), f.P(0, 15.5, -15), 4.6, 4.6, 12);
            m.Pole(st.Trim, f.P(0, 15.5, -15), f.P(0, 15.9, -15), 5, 5, 12, true);
            double r0 = 4.5, y0 = 15.9;
            for (int k = 1; k <= 5; k++)
            {
                double q = Math.PI / 2 * k / 5, r1 = 4.5 * Math.Cos(q) + 0.35, y1 = 15.9 + 4.8 * Math.Sin(q);
                m.Pole(st.Trim, f.P(0, y0, -15), f.P(0, y1, -15), r0, r1, 12);
                r0 = r1; y0 = y1;
            }
            m.Pole(st.Wall, f.P(0, 20.6, -15), f.P(0, 22.4, -15), 0.7, 0.6, 8);
            m.Pole(st.Trim, f.P(0, 22.4, -15), f.P(0, 23.6, -15), 0.8, 0.05, 8);
        }

        /// <summary>
        /// A roofless range: four walls <paramref name="thick"/> m thick round <paramref name="w"/> by <paramref name="d"/>, their heads broken, rows of empty windows; <paramref name="gables"/>:
        /// its two ends rise to gables, one with its chimney.
        /// </summary>
        public static void Ruin(TownMesh m, TownFrame f, double w, double d, double high, double thick, int floors, bool gables, FortStyle st, int detail, int seed)
        {
            for (int side = 0; side < 4; side++)
            {
                TownFrame g = f.Child(0, 0, 0, 90 * side);
                double run = side % 2 == 0 ? w : d, z = side % 2 == 0 ? d / 2 : w / 2;
                bool gable = gables && (side % 2 == 1) == (w >= d);
                int n = Math.Max(3, (int)Math.Round(run / (detail >= 2 ? 0.9 : 1.6)));
                double Head(int k)
                {
                    double t = 2.0 * k / n - 1, broken = 1.3 * (TownMesh.Hash((int)Math.Floor(k / 2.0), seed + side, 81) - 0.6) + 0.35 * TownMesh.Hash(k, seed + side, 82);
                    return high + broken + (gable ? run * 0.52 * (1 - Math.Abs(t)) : 0);
                }
                for (int k = 0; k < n; k++)
                {
                    // (stepped, as rubble breaks: each length its own level head)
                    double x0 = -run / 2 + run * k / n, x1 = -run / 2 + run * (k + 1) / n, top = (Head(k) + Head(k + 1)) / 2;
                    m.Box(st.Wall, g, x0, x1, -1.5, top, z - thick, z, 0.7);
                }
                if (gable && side < 2) m.Box(st.Wall, g, -0.8, 0.8, high + run * 0.4, high + run * 0.52 + 2, z - thick - 0.1, z + 0.02, 0.9);
                int bays = Math.Max(1, (int)Math.Round(run / 4));
                for (int k = 0; k < bays; k++)
                    for (int level = 0; level < floors; level++)
                    {
                        double x = -run / 2 + run * (k + 0.5) / bays, y = 1.3 + high / floors * level;
                        if (y + 1.6 > high) continue;
                        m.Box("dark", g, x - 0.45, x + 0.45, y, y + 1.5, z, z + 0.02, 1, false, false);
                        if (detail > 0) m.Box(st.Trim, g, x - 0.65, x + 0.65, y + 1.5, y + 1.75, z, z + 0.06, 0.9, true);
                    }
            }
        }

        /// <summary>A brick house of the Company's: a steep pantiled roof along local x between crow-stepped gables, cross windows with green shutters, a chimney.</summary>
        public static void DutchHouse(TownMesh m, TownFrame f, double w, double d, double high, FortStyle st, int detail)
        {
            m.Box("fortbrick", f, -w / 2, w / 2, -0.5, high, -d / 2, d / 2, 0.7, false, false);
            double rise = d * 0.62;
            foreach (int s in Sides) m.Quad("redtiles", f.P(-w / 2, high - 0.15, s * (d / 2 + 0.35)), f.P(w / 2, high - 0.15, s * (d / 2 + 0.35)), f.P(w / 2, high + rise, 0), f.P(-w / 2, high + rise, 0), f.Way(0, 1, s), 0.9, 1);
            for (int e = -1; e <= 1; e += 2)
                for (int k = 0; k < 6; k++)
                {
                    double half = d / 2 * (1 - k / 6.0) + 0.1, y = high + rise * k / 6.0;
                    m.Box("fortbrick", f, e * w / 2 - 0.2, e * w / 2 + 0.2, y - (k == 0 ? 0.4 : 0), y + rise / 6 + 0.35, -half, half, 0.95);
                    m.Box("coralstone", f, e * w / 2 - 0.25, e * w / 2 + 0.25, y + rise / 6 + 0.35, y + rise / 6 + 0.43, -half - 0.05, half + 0.05);
                }
            m.Box("fortbrick", f, w * 0.2, w * 0.2 + 0.8, high + rise * 0.6, high + rise + 1.3, -0.5, 0.5);
            if (detail == 0) return;
            int bays = Math.Max(2, (int)Math.Round(w / 2.4));
            for (int k = 0; k < bays; k++)
            {
                double x = -w / 2 + w * (k + 0.5) / bays;
                m.Box(k * 2 + 1 == bays ? "darkwood" : TownMesh.Hash(k, 3, 91) < st.Lit ? "shoji" : "dark", f, x - 0.5, x + 0.5, k * 2 + 1 == bays ? 0 : 1, 2.5, d / 2, d / 2 + 0.03, 1, false, false);
                m.Box("coralstone", f, x - 0.65, x + 0.65, 2.5, 2.7, d / 2, d / 2 + 0.08, 0.9, true);
                foreach (int s in Sides) if (k * 2 + 1 != bays) m.Box("shutter-green", f, s > 0 ? x + 0.5 : x - 0.95, s > 0 ? x + 0.95 : x - 0.5, 1, 2.5, d / 2, d / 2 + 0.05);
            }
        }

        /// <summary>A fisher's hut, its front local +z: plastered rubble or boards under a thick low roof of thatch or tile along local x.</summary>
        public static void Hut(TownMesh m, TownFrame f, double w, double d, bool tiled, FortStyle st, int detail, int seed)
        {
            const double high = 2.3;
            string wall = tiled ? "limewash" : TownMesh.Hash(seed, 1, 92) < 0.5 ? "mud" : "greyplanks";
            m.Box("rubble", f, -w / 2 - 0.1, w / 2 + 0.1, -0.8, 0.35, -d / 2 - 0.1, d / 2 + 0.1, 0.6);
            m.Box(wall, f, -w / 2, w / 2, 0.35, high, -d / 2, d / 2, 0.7, false, false);
            double o = tiled ? 0.45 : 0.7, rise = d * (tiled ? 0.3 : 0.45), thick = tiled ? 0.1 : 0.32, hw = w / 2 + (tiled ? 0.25 : 0.5);
            string roof = tiled ? "wa" : "thatch";
            foreach (int s in Sides)
            {
                double z = s * (d / 2 + o), y = high - rise * o / (d / 2);
                m.Quad(roof, f.P(-hw, y + thick, z), f.P(hw, y + thick, z), f.P(hw, high + rise + thick, 0), f.P(-hw, high + rise + thick, 0), f.Way(0, 1, s), 0.85, 1);
                m.Quad(roof, f.P(-hw, y, z), f.P(hw, y, z), f.P(hw, y + thick, z), f.P(-hw, y + thick, z), f.Way(0, 0, s), 0.6, 0.75);
                m.Tri(wall, f.P(s * w / 2, high, -d / 2), f.P(s * w / 2, high, d / 2), f.P(s * w / 2, high + rise, 0), f.Way(s, 0, 0), 0.85);
                foreach (int e in Sides) m.Quad(roof, f.P(s * hw, y, e * (d / 2 + o)), f.P(s * hw, high + rise, 0), f.P(s * hw, high + rise + thick, 0), f.P(s * hw, y + thick, e * (d / 2 + o)), f.Way(s, 0, 0), 0.7, 0.8);
                int rows = detail >= 2 && tiled ? (int)Math.Round(2 * hw / 0.3) : 0;
                for (int k = 0; k <= rows && rows > 0; k++) m.Pole(roof, f.P(-hw + 2 * hw * k / rows, y + thick, z), f.P(-hw + 2 * hw * k / rows, high + rise + thick, 0), 0.06, 0.06, 4);
            }
            m.Pole(roof, f.P(-hw, high + rise + thick, 0), f.P(hw, high + rise + thick, 0), tiled ? 0.12 : 0.24, tiled ? 0.12 : 0.24, 6, true);
            if (detail == 0) return;
            m.Box("darkwood", f, -0.5, 0.5, 0.2, 2.0, d / 2, d / 2 + 0.05, 0.7);
            foreach (int s in Sides) m.Box(TownMesh.Hash(seed, s + 4, 93) < st.Lit ? "shoji" : "dark", f, s * w * 0.32 - 0.35, s * w * 0.32 + 0.35, 1.1, 1.8, d / 2, d / 2 + 0.03, 1, false, false);
        }

        // ---- war's things

        /// <summary>An iron gun on its wooden carriage, its muzzle local +z, <paramref name="length"/> m long.</summary>
        public static void Cannon(TownMesh m, TownFrame f, double length, int detail)
        {
            int n = detail >= 2 ? 9 : 6;
            m.Pole("gunmetal", f.P(0, 0.75, -length * 0.42), f.P(0, 0.9, length * 0.58), 0.19, 0.12, n, true);
            m.Pole("gunmetal", f.P(0, 0.9, length * 0.55), f.P(0, 0.905, length * 0.59), 0.16, 0.16, n, true);
            foreach (int s in Sides)
            {
                m.Beam("darkwood", f, s * 0.26 - 0.06, s * 0.26 + 0.06, 0.22, 0.22, 0.72, 0.72, -length * 0.5, length * 0.18, 0.8, true);
                foreach (int e in Sides) m.Pole("darkwood", f.P(s * 0.33, 0.26, e * length * 0.16 - length * 0.12), f.P(s * 0.45, 0.26, e * length * 0.16 - length * 0.12), 0.26, 0.26, n, true);
            }
        }

        /// <summary>A gabion: a wicker basket rammed with earth.</summary>
        public static void Gabion(TownMesh m, double x, double y, double z, double size, int detail)
        {
            int n = detail >= 2 ? 10 : 6;
            m.Pole("wicker", new P3(x, y - 0.2, z), new P3(x, y + size * 1.3, z), size * 0.5, size * 0.54, n);
            m.Pole("earth", new P3(x, y + size * 1.2, z), new P3(x, y + size * 1.36, z), size * 0.5, size * 0.3, n, true);
        }

        /// <summary>A flag on its staff, streaming along local +x: a field with a cross of a finger's depth on both faces, or plain.</summary>
        public static void Flag(TownMesh m, TownFrame f, double high, double w, double h, string field, string cross)
        {
            m.Pole("darkwood", f.P(0, -0.5, 0), f.P(0, high, 0), 0.09, 0.05, 6, true);
            int n = 8;
            for (int k = 0; k < n; k++)
            {
                double t0 = k / (double)n, t1 = (k + 1) / (double)n, z0 = 0.3 * t0 * Math.Sin(t0 * 7), z1 = 0.3 * t1 * Math.Sin(t1 * 7), d0 = 0.35 * t0 * t0, d1 = 0.35 * t1 * t1;
                foreach (int s in Sides)
                {
                    m.Quad(field, f.P(w * t0, high - 0.1 - h - d0, z0 + s * 0.01), f.P(w * t1, high - 0.1 - h - d1, z1 + s * 0.01), f.P(w * t1, high - 0.1 - d1, z1 + s * 0.01), f.P(w * t0, high - 0.1 - d0, z0 + s * 0.01), f.Way(0, 0, s), 0.9 - 0.1 * (k % 2), 0.95);
                    if (cross == null) continue;
                    m.Quad(cross, f.P(w * t0, high - 0.1 - h * 0.58 - d0, z0 + s * 0.02), f.P(w * t1, high - 0.1 - h * 0.58 - d1, z1 + s * 0.02), f.P(w * t1, high - 0.1 - h * 0.42 - d1, z1 + s * 0.02), f.P(w * t0, high - 0.1 - h * 0.42 - d0, z0 + s * 0.02), f.Way(0, 0, s));
                    if (k == 3) m.Quad(cross, f.P(w * t0, high - 0.1 - h - d0, z0 + s * 0.02), f.P(w * t1, high - 0.1 - h - d1, z1 + s * 0.02), f.P(w * t1, high - 0.1 - d1, z1 + s * 0.02), f.P(w * t0, high - 0.1 - d0, z0 + s * 0.02), f.Way(0, 0, s));
                }
            }
        }

        // ---- on the water

        /// <summary>
        /// A vessel at its moorings, <paramref name="length"/> m long, its bow local +z, the frame's foot the water: a hull swept up at bow and stern, a deck, a castle aft,
        /// <paramref name="masts"/> masts with their sails furled on lateen yards (or, <paramref name="square"/>, square ones with tops), a galley's bank of <paramref name="oars"/> oars a side.
        /// </summary>
        public static void Ship(TownMesh m, TownFrame f, double length, double beam, double board, int masts, bool square, int oars, int detail)
        {
            int n = detail > 0 ? 10 : 6;
            double Half(double t) => beam / 2 * Math.Sqrt(Math.Max(0.02, 1 - Math.Pow(Math.Abs(t), t > 0 ? 2.4 : 4)));
            double Sheer(double t) => board * (1 + 0.55 * t * t + (t < 0 ? 0.35 * t * t : 0));
            for (int k = 0; k < n; k++)
            {
                double t0 = 2.0 * k / n - 1, t1 = 2.0 * (k + 1) / n - 1, z0 = t0 * length / 2, z1 = t1 * length / 2;
                foreach (int s in Sides)
                {
                    m.Quad("hulltar", f.P(s * Half(t0) * 0.72, -0.8, z0 * 0.95), f.P(s * Half(t1) * 0.72, -0.8, z1 * 0.95), f.P(s * Half(t1), Sheer(t1) * 0.55, z1), f.P(s * Half(t0), Sheer(t0) * 0.55, z0), f.Way(s, 0, 0), 0.55, 0.8, k);
                    m.Quad("hullwood", f.P(s * Half(t0), Sheer(t0) * 0.55, z0), f.P(s * Half(t1), Sheer(t1) * 0.55, z1), f.P(s * Half(t1) * 0.97, Sheer(t1), z1), f.P(s * Half(t0) * 0.97, Sheer(t0), z0), f.Way(s, 0.1, 0), 0.85, 1, k);
                    m.Quad("hullwood", f.P(s * Half(t0) * 0.9, Sheer(t0) * 0.7, z0), f.P(s * Half(t1) * 0.9, Sheer(t1) * 0.7, z1), f.P(s * Half(t1) * 0.9, Sheer(t1), z1), f.P(s * Half(t0) * 0.9, Sheer(t0), z0), f.Way(-s, 0, 0), 0.6, 0.8, k);
                }
                m.Quad("hullwood", f.P(-Half(t0) * 0.95, Sheer(t0) * 0.72, z0), f.P(Half(t0) * 0.95, Sheer(t0) * 0.72, z0), f.P(Half(t1) * 0.95, Sheer(t1) * 0.72, z1), f.P(-Half(t1) * 0.95, Sheer(t1) * 0.72, z1), P3.Up, 0.7, 0.7, k);
            }
            m.Box("hullwood", f, -beam * 0.36, beam * 0.36, board * 0.9, board * 2.3, -length * 0.5, -length * 0.36, 0.8);
            m.Box("dark", f, -beam * 0.28, beam * 0.28, board * 1.6, board * 2.0, -length * 0.503, -length * 0.5, 1, false, false);
            for (int k = 0; k < masts; k++)
            {
                double z = length * (masts == 1 ? 0.05 : 0.3 - 0.52 * k / (masts - 1)), tall = length * (square ? 0.78 : 0.5) * (k == 1 || masts == 1 ? 1 : 0.8);
                m.Pole("darkwood", f.P(0, 0, z), f.P(0, tall, z), length * 0.009 + 0.05, length * 0.004 + 0.03, 6);
                if (square)
                    for (int y = 0; y < 2; y++)
                    {
                        double at = tall * (y == 0 ? 0.5 : 0.82), hw = beam * (y == 0 ? 1.15 : 0.75);
                        m.Pole("darkwood", f.P(-hw, at, z + 0.3), f.P(hw, at, z + 0.3), 0.1, 0.1, 4);
                        m.Pole("sailcloth", f.P(-hw * 0.94, at + 0.2, z + 0.32), f.P(hw * 0.94, at + 0.2, z + 0.32), 0.26, 0.26, 6, true, 0.9);
                    }
                else
                {
                    double yl = length * 0.36;
                    m.Pole("darkwood", f.P(0.2, tall * 0.55, z + yl * 0.55), f.P(0.2, tall * 1.18, z - yl * 0.75), 0.1, 0.05, 5);
                    m.Pole("sailcloth", f.P(0.2, tall * 0.56, z + yl * 0.5), f.P(0.2, tall * 1.12, z - yl * 0.65), 0.3, 0.12, 6, true, 0.9);
                }
                if (detail > 0) foreach (int s in Sides) for (int e = -1; e <= 1; e++) m.Pole("rope", f.P(s * beam * 0.46, board, z + e * 0.9), f.P(0, tall * 0.8, z), 0.018, 0.018, 3);
            }
            for (int k = 0; k < oars; k++)
                foreach (int s in Sides)
                {
                    double z = length * (0.3 - 0.58 * k / Math.Max(1, oars - 1));
                    m.Pole("hullwood", f.P(s * beam * 0.44, board * 0.95, z), f.P(s * beam * 1.5, 0.25, z + 0.7), 0.05, 0.07, 3);
                }
        }

        /// <summary>A small open boat, drawn up or afloat, its bow local +z: a sheered clinker hull, thwarts.</summary>
        public static void Skiff(TownMesh m, TownFrame f, double length, string paint, int detail)
        {
            int n = detail >= 2 ? 8 : 5;
            double Half(double t) => length * 0.15 * Math.Sqrt(Math.Max(0.015, 1 - Math.Pow(Math.Abs(t), 2.5)));
            double Sheer(double t) => length * 0.1 * (1 + 0.7 * t * t);
            for (int k = 0; k < n; k++)
            {
                double t0 = 2.0 * k / n - 1, t1 = 2.0 * (k + 1) / n - 1, z0 = t0 * length / 2, z1 = t1 * length / 2;
                foreach (int s in Sides)
                {
                    m.Quad("boatwood", f.P(s * Half(t0) * 0.5, 0, z0 * 0.9), f.P(s * Half(t1) * 0.5, 0, z1 * 0.9), f.P(s * Half(t1), Sheer(t1) * 0.8, z1), f.P(s * Half(t0), Sheer(t0) * 0.8, z0), f.Way(s, -0.2, 0), 0.6, 0.9, k);
                    m.Quad(paint, f.P(s * Half(t0), Sheer(t0) * 0.8, z0), f.P(s * Half(t1), Sheer(t1) * 0.8, z1), f.P(s * Half(t1), Sheer(t1), z1), f.P(s * Half(t0), Sheer(t0), z0), f.Way(s, 0, 0));
                    m.Quad("boatwood", f.P(s * Half(t0) * 0.45, 0.06, z0 * 0.88), f.P(s * Half(t1) * 0.45, 0.06, z1 * 0.88), f.P(s * Half(t1) * 0.94, Sheer(t1), z1), f.P(s * Half(t0) * 0.94, Sheer(t0), z0), f.Way(-s, 0.2, 0), 0.5, 0.8, k);
                }
                m.Quad("boatwood", f.P(-Half(t0) * 0.5, 0.07, z0 * 0.9), f.P(Half(t0) * 0.5, 0.07, z0 * 0.9), f.P(Half(t1) * 0.5, 0.07, z1 * 0.9), f.P(-Half(t1) * 0.5, 0.07, z1 * 0.9), P3.Up, 0.6, 0.6, k);
            }
            for (int k = -1; k <= 1 && detail > 0; k++) m.Box("boatwood", f, -length * 0.13, length * 0.13, length * 0.07, length * 0.07 + 0.05, k * length * 0.2 - 0.1, k * length * 0.2 + 0.1, 0.9, true);
        }

        /// <summary>A pier of planks on piles running out along local +z from 0 to <paramref name="length"/> m, its deck at the frame's foot, the bed <paramref name="under"/> m below.</summary>
        public static void Pier(TownMesh m, TownFrame f, double length, double wide, double under, int detail)
        {
            m.Box("greyplanks", f, -wide / 2, wide / 2, -0.12, 0, 0, length, 0.8, true);
            int rows = Math.Max(2, (int)Math.Round(length / 3.2));
            for (int k = 0; k <= rows; k++)
                foreach (int s in Sides) m.Pole("log", f.P(s * wide * 0.44, -under, length * k / rows), f.P(s * wide * 0.44, k % 2 == 0 ? 0.8 : 0, length * k / rows), 0.13, 0.11, detail >= 2 ? 7 : 5, true, 0.8);
        }

        /// <summary>Nets hung to dry on a rack of poles along local x.</summary>
        public static void Nets(TownMesh m, TownFrame f, double length, int detail)
        {
            int n = Math.Max(2, (int)Math.Round(length / 2.2));
            for (int k = 0; k <= n; k++) m.Pole("log", f.P(-length / 2 + length * k / n, -0.3, 0), f.P(-length / 2 + length * k / n, 1.9, 0), 0.05, 0.04, 5);
            m.Pole("log", f.P(-length / 2 - 0.2, 1.85, 0), f.P(length / 2 + 0.2, 1.85, 0), 0.04, 0.04, 5);
            for (int k = 0; k < n; k++)
            {
                double x0 = -length / 2 + length * k / n, x1 = -length / 2 + length * (k + 1) / n, sag = 0.7 + 0.4 * TownMesh.Hash(k, 1, 94);
                m.Quad("netting", f.P(x0, 1.85 - sag, 0.1), f.P(x1, 1.85 - sag * 0.8, 0.12), f.P(x1, 1.85, 0), f.P(x0, 1.85, 0), f.Way(0, 0, 1), 0.7, 0.9);
            }
        }

        // ---- plants and rocks

        /// <summary>A date palm: a ringed trunk leaning a little, a crown of long arched fronds, the dead ones hanging under it.</summary>
        public static void Palm(TownMesh m, double x, double y, double z, double high, int detail, int seed)
        {
            double lean = (TownMesh.Hash(seed, 1, 95) - 0.5) * 0.18, way = 2 * Math.PI * TownMesh.Hash(seed, 2, 95), tx = x + Math.Cos(way) * lean * high, tz = z + Math.Sin(way) * lean * high;
            int parts = detail >= 2 ? 5 : 2;
            for (int k = 0; k < parts; k++)
            {
                double a = k / (double)parts, b = (k + 1) / (double)parts;
                m.Pole("palmtrunk", new P3(x + (tx - x) * a * a, y + high * a - (k == 0 ? 0.3 : 0), z + (tz - z) * a * a), new P3(x + (tx - x) * b * b, y + high * b, z + (tz - z) * b * b), 0.26 - 0.03 * a, 0.24 - 0.03 * b, detail >= 2 ? 8 : 5, false, 0.85);
            }
            int fronds = detail >= 2 ? 26 : detail == 1 ? 16 : 9, bits = detail >= 2 ? 5 : 3;
            TownMesh.Part leaf = m.Of("palmleaf");
            for (int k = 0; k < fronds; k++)
            {
                double turn = 2.399963 * k, dead = k > fronds * 0.82 ? 1 : 0, rise = dead > 0 ? -0.9 : 1.15 - 1.5 * k / fronds, reach = high * 0.12 + 2.0, wx = Math.Cos(turn), wz = Math.Sin(turn);
                int before = -1;
                for (int q = 0; q <= bits; q++)
                {
                    double t = q / (double)bits, wide = 0.42 * Math.Sin(Math.PI * Math.Min(1, 0.12 + t * 0.9)) + 0.03, out_ = reach * t * (1 - 0.12 * t), up = reach * (rise * t * 0.75 - 0.85 * t * t);
                    double cx = tx + wx * out_, cy = y + high + up, cz = tz + wz * out_;
                    var normal = new P3(wx * 0.3, 0.95, wz * 0.3);
                    double shade = dead > 0 ? 0.55 : 0.75 + 0.25 * t;
                    // (a shallow roof of leaflets either side of the rib)
                    int i = leaf.Add(new P3(cx - wz * wide, cy - wide * 0.55, cz + wx * wide), new P3(normal.X - wz * 0.4, normal.Y, normal.Z + wx * 0.4).Unit, 0, reach * t, shade);
                    leaf.Add(new P3(cx, cy, cz), normal.Unit, wide, reach * t, shade * 0.85);
                    leaf.Add(new P3(cx + wz * wide, cy - wide * 0.55, cz - wx * wide), new P3(normal.X + wz * 0.4, normal.Y, normal.Z - wx * 0.4).Unit, 2 * wide, reach * t, shade);
                    for (int e = 0; e < 2 && before >= 0; e++) { leaf.Face(before + e, before + e + 1, i + e + 1, P3.Up); leaf.Face(before + e, i + e + 1, i + e, P3.Up); }
                    before = i;
                }
            }
        }

        /// <summary>A Mediterranean cypress: a dark flame on a short stem.</summary>
        public static void Cypress(TownMesh m, double x, double y, double z, double high, int detail, int seed)
        {
            m.Pole("bark", new P3(x, y - 0.3, z), new P3(x, y + high * 0.2, z), 0.16, 0.12, 5);
            int around = detail >= 2 ? 9 : 6, up = detail >= 2 ? 8 : 5;
            m.Lump("cypressleaf", new P3(x, y + high * 0.42, z), new P3(high * 0.095, high * 0.58, high * 0.095), 360 * TownMesh.Hash(seed, 1, 96), 0.22, 0, seed, 0.55, around, up);
        }

        /// <summary>A shore rock: a bedded slab or a boulder, wet and weedy at its foot where the sea reaches it.</summary>
        public static void ShoreRock(TownMesh m, double x, double y, double z, double size, double sea, string surface, int detail, int seed)
        {
            double flat = 0.24 + 0.34 * TownMesh.Hash(seed, 1, 97), turn = 360 * TownMesh.Hash(seed, 2, 97);
            if (size > 1.1 && surface == "shorerock")
            {
                // (limestone breaks in its beds: two or three slabs one on another, each a little askew, dipping the same way)
                double under = y - size * 0.3, dip = 0.12 * (TownMesh.Hash(seed, 4, 97) - 0.3);
                for (int k = 0; k < 3; k++)
                {
                    if (k == 2 && TownMesh.Hash(seed, 5, 97) < 0.45) break;
                    var f = new TownFrame(new P3(x + 0.25 * size * (TownMesh.Hash(seed, k, 98) - 0.5), under, z + 0.25 * size * (TownMesh.Hash(seed, k, 99) - 0.5)), turn + 26 * (TownMesh.Hash(seed, k, 100) - 0.5));
                    double w = size * (1.05 - 0.22 * k), d = w * (0.55 + 0.3 * TownMesh.Hash(seed, k, 101)), h = size * (0.26 + 0.12 * TownMesh.Hash(seed, k, 102));
                    m.Beam(surface, f, -w, w * 0.2, -0.2, 0, h - dip * w, h, -d, d, 0.6);
                    m.Beam(surface, f, w * 0.2, w, 0, 0, h, h + dip * w - 0.1 * size, -d * 0.8, d * 0.9, 0.6);
                    under += h * 0.92;
                }
                if (y - size * 0.3 < sea + 0.4) m.Lump("weedrock", new P3(x, sea - 0.1, z), new P3(size * 1.08, 0.42, size * 0.8), turn, 0.12, 4, seed + 1, 0.9, detail >= 2 ? 9 : 6, 2);
                return;
            }
            int around = detail >= 2 ? 9 : 6, up = detail >= 2 ? 4 : 3;
            m.Lump(surface, new P3(x, y, z), new P3(size, size * flat, size * (0.6 + 0.35 * TownMesh.Hash(seed, 3, 97))), turn, 0.18, 9, seed, 0.9, around, up);
            // (the weed's dark skirt)
            if (y - size * flat * 0.4 < sea + 0.3) m.Lump("weedrock", new P3(x, sea - 0.1, z), new P3(size * 1.02, 0.42, size * 0.95), turn, 0.12, 4, seed + 1, 0.9, around, 2);
        }
    }
}
