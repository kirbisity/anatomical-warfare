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
            // (the cloth is cloth: an ensign's bunting is wool; unchecked)
            if (TownMesh.ClothFlags) { m.Flags.Add(new TownMesh.Hung { Top = f.P(0, high - 0.1, 0), Out = f.Way(1, 0, 0), W = w, H = h, Field = field, Cross = cross, Stuff = "wool" }); return; }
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
        /// A vessel at her moorings, <paramref name="length"/> m long, her bow local +z, the frame's foot the water. (pass 3: she was a box on a curved plank.) A hull lofted
        /// station by station: tarred below, a strake of plank between two proud wales, the upper works falling home to the rail, a deck inside its bulwarks. Square-rigged
        /// (<paramref name="square"/>): a round bow under a beakhead and bowsprit, a forecastle, a half deck and a poop stepped up aft, a flat raked stern with its windows and
        /// gallery, gunports when she is big enough, masts with tops and topmasts, sails furled in lumps on their yards, a lateen mizzen, shrouds with ratlines, stays.
        /// Otherwise a galley: a long low hull fine at both ends, a spur, the rowing frame and <paramref name="oars"/> oars a side, an awning aft, lateen yards.
        /// </summary>
        public static void Ship(TownMesh m, TownFrame f, double length, double beam, double board, int masts, bool square, int oars, int detail, bool sailing = false, string flag = null)
        {
            int n = detail > 0 ? 14 : 8;
            double hl = length / 2, wl0 = 0.3 * board, wl1 = 0.68 * board, bul = Math.Min(1.1, board * 0.42);
            string upper = square ? "hullochre" : "hullwood";
            double Step(double t) => (square ? (t > 0.6 ? 0.32 : t < -0.66 ? 0.95 : t < -0.3 ? 0.45 : 0) : (t < -0.74 ? 0.4 : 0)) * board;
            double Half(double t) => beam / 2 * (square ? (t > 0 ? Math.Pow(Math.Max(0.004, 1 - Math.Pow(t, 3.2)), 0.55) : 1 - 0.42 * Math.Pow(-t, 3))
                : Math.Sqrt(Math.Max(0.02, 1 - Math.Pow(Math.Abs(t), t > 0 ? 2.4 : 4))));
            double Sheer(double t) => board * (1 + (square ? 0.22 : 0.45) * t * t + (t < 0 ? 0.2 * t * t : 0));
            // (the stem rakes forward and the stern aft as they rise)
            double Zat(double t, double y) => t * hl + Math.Max(0, y) * (t > 0.7 ? (square ? 0.5 : 0.9) * (t - 0.7) / 0.3 : t < -0.8 ? -(square ? 0.22 : 0.5) * (-t - 0.8) / 0.2 : 0);
            double Home(double top) => square ? Math.Max(0.62, 0.95 - 0.13 * (top - wl1) / board) : 0.97;
            P3 At(int s, double t, int j, double top)
            {
                // (seen: a hull carried under the water drew a pale band of shallows round her and she hung over it: she ends a hand under the surface)
                double x = Half(t) * (j == 0 ? 0.9 : j == 1 ? 1 : j == 2 ? 0.95 : Home(top)), y = j == 0 ? -0.1 : j == 1 ? wl0 : j == 2 ? wl1 : top;
                return f.P(s * x, y, Zat(t, y));
            }
            P3 Out(int s, double t, int j, double dy) { double x = Half(t) * (j == 1 ? 1 : 0.95) + 0.07, y = (j == 1 ? wl0 : wl1) + dy; return f.P(s * x, y, Zat(t, y)); }
            double Deck(double t, double mid) => Sheer(t) + Step(mid) - bul;
            double last = 0;
            for (int k = 0; k < n; k++)
            {
                double t0 = 2.0 * k / n - 1, t1 = 2.0 * (k + 1) / n - 1, mid = (t0 + t1) / 2, top0 = Sheer(t0) + Step(mid), top1 = Sheer(t1) + Step(mid), u = k * length / n;
                foreach (int s in Sides)
                {
                    m.Quad("hulltar", At(s, t0, 0, top0), At(s, t1, 0, top1), At(s, t1, 1, top1), At(s, t0, 1, top0), f.Way(s, -0.4, 0), 0.5, 0.8, u);
                    m.Quad("hullwood", At(s, t0, 1, top0), At(s, t1, 1, top1), At(s, t1, 2, top1), At(s, t0, 2, top0), f.Way(s, 0, 0), 0.8, 0.95, u);
                    m.Quad(upper, At(s, t0, 2, top0), At(s, t1, 2, top1), At(s, t1, 3, top1), At(s, t0, 3, top0), f.Way(s, 0.2, 0), 0.9, 1, u);
                    double in0 = Half(t0) * Home(top0) * 0.93, in1 = Half(t1) * Home(top1) * 0.93;
                    m.Quad("hullwood", f.P(s * in0, top0 - bul, Zat(t0, top0 - bul)), f.P(s * in1, top1 - bul, Zat(t1, top1 - bul)), f.P(s * in1, top1, Zat(t1, top1)), f.P(s * in0, top0, Zat(t0, top0)), f.Way(-s, 0, 0), 0.6, 0.85, u);
                    if (detail > 0)
                    {
                        for (int j = 1; j <= 2; j++) m.Quad("hulltar", Out(s, t0, j, -0.13), Out(s, t1, j, -0.13), Out(s, t1, j, 0.13), Out(s, t0, j, 0.13), f.Way(s, 0, 0), 0.9, 1.1, u);
                        // (a gunport, its lid triced up over it)
                        if (square && length >= 30 && Math.Abs(mid) < 0.62 && k % 2 == 0)
                        {
                            double x = Half(mid) * 0.975 + 0.05, y = (wl0 + wl1) / 2, z = mid * hl;
                            m.Quad("dark", f.P(s * x, y - 0.24, z - 0.3), f.P(s * x, y - 0.24, z + 0.3), f.P(s * x, y + 0.24, z + 0.3), f.P(s * x, y + 0.24, z - 0.3), f.Way(s, 0, 0));
                            m.Quad("ordercloth", f.P(s * x, y + 0.26, z - 0.32), f.P(s * x, y + 0.26, z + 0.32), f.P(s * (x + 0.45), y + 0.5, z + 0.32), f.P(s * (x + 0.45), y + 0.5, z - 0.32), f.Way(s * 0.4, -1, 0), 0.7, 0.9);
                        }
                    }
                }
                double d0 = Deck(t0, mid), d1 = Deck(t1, mid), h0 = Half(t0) * Home(top0) * 0.93, h1 = Half(t1) * Home(top1) * 0.93;
                m.Quad("greyplanks", f.P(-h0, d0, Zat(t0, d0)), f.P(h0, d0, Zat(t0, d0)), f.P(h1, d1, Zat(t1, d1)), f.P(-h1, d1, Zat(t1, d1)), P3.Up, 0.75, 0.75, u);
                // (where the deck steps up: the bulkhead across her, a door's dark in it)
                if (k > 0 && Math.Abs(d0 - last) > 0.05)
                {
                    double lo = Math.Min(d0, last), hi = Math.Max(d0, last), z = Zat(t0, lo);
                    m.Quad("hullwood", f.P(-h0, lo, z), f.P(h0, lo, z), f.P(h0, hi + bul, z), f.P(-h0, hi + bul, z), f.Way(0, 0, d0 > last ? -1 : 1), 0.7, 0.9);
                    if (detail > 0 && hi - lo > 1.2) m.Quad("dark", f.P(-0.4, lo, z + (d0 > last ? -0.03 : 0.03)), f.P(0.4, lo, z + (d0 > last ? -0.03 : 0.03)), f.P(0.4, lo + 1.3, z + (d0 > last ? -0.03 : 0.03)), f.P(-0.4, lo + 1.3, z + (d0 > last ? -0.03 : 0.03)), f.Way(0, 0, d0 > last ? -1 : 1));
                }
                last = d1;
            }
            double topAft = Sheer(-1) + Step(-1), topFore = Sheer(1) + Step(1);
            // (the stem, and a galley's sternpost: the timber the planking ends on)
            m.Pole("hullwood", f.P(0, -0.1, Zat(1, -0.1)), f.P(0, topFore + 0.4, Zat(1, topFore + 0.4)), Half(1) + 0.06, Half(1) * 0.7 + 0.05, 5, true, 0.8);
            if (!square) m.Pole("hullwood", f.P(0, -0.1, Zat(-1, -0.1)), f.P(0, topAft + 0.9, Zat(-1, topAft + 0.9)), Half(-1) + 0.06, Half(-1) * 0.6 + 0.05, 5, true, 0.8);
            if (square)
            {
                // the stern: flat and raked, its windows in a row, the gallery under them, the lantern on the taffrail
                for (int j = 0; j < 3; j++)
                    m.Quad(j == 0 ? "hulltar" : j == 1 ? "hullwood" : upper, At(-1, -1, j, topAft), At(1, -1, j, topAft), At(1, -1, j + 1, topAft), At(-1, -1, j + 1, topAft), f.Way(0, 0.2, -1), 0.7, 1);
                double wy = wl1 + (topAft - wl1) * 0.45, wh = Math.Min(0.9, (topAft - wl1) * 0.25), ww = Half(-1) * Home(wy) * 0.8, wz = Zat(-1, wy + wh / 2) - 0.04;
                int lights = detail > 0 ? 5 : 3;
                for (int k = 0; k < lights; k++)
                {
                    double x0 = -ww + 2 * ww * (k + 0.12) / lights, x1 = -ww + 2 * ww * (k + 0.88) / lights;
                    m.Quad("dark", f.P(x0, wy, wz), f.P(x1, wy, wz), f.P(x1, wy + wh, wz - 0.22 * wh), f.P(x0, wy + wh, wz - 0.22 * wh), f.Way(0, 0, -1));
                }
                double gy = wy - 0.35, gz = Zat(-1, gy), gw = Half(-1) * 0.95;
                m.Box("hullwood", f, -gw, gw, gy - 0.14, gy, gz - 0.8, gz, 0.8, true);
                if (detail > 0)
                {
                    for (int k = 0; k <= 6; k++) m.Pole("hullochre", f.P(-gw + 2 * gw * k / 6, gy, gz - 0.74), f.P(-gw + 2 * gw * k / 6, gy + 0.75, gz - 0.74), 0.045, 0.045, 4);
                    m.Pole("hullochre", f.P(-gw, gy + 0.75, gz - 0.74), f.P(gw, gy + 0.75, gz - 0.74), 0.05, 0.05, 4);
                    m.Pole("darkwood", f.P(0, topAft, Zat(-1, topAft)), f.P(0, topAft + 1.3, Zat(-1, topAft) - 0.5), 0.04, 0.04, 4);
                    m.Pole("gunmetal", f.P(0, topAft + 1.3, Zat(-1, topAft) - 0.5), f.P(0, topAft + 1.85, Zat(-1, topAft) - 0.5), 0.2, 0.14, 6, true);
                }
                // the beakhead: a pointed grating before the stem on its knee, railed; the bowsprit over it with the spritsail yard
                double by = wl1, bz = Zat(0.84, by), bw = Half(0.84) * 0.7, reach = length * 0.13;
                P3 tip = f.P(0, by + 0.3 * board, Zat(1, by) + reach);
                foreach (int s in Sides)
                {
                    m.Tri("greyplanks", f.P(s * bw, by, bz), f.P(0, by, bz), tip, P3.Up, 0.8);
                    m.Tri("hullwood", f.P(s * bw, by, bz), tip, f.P(0, wl0 * 0.5, Zat(1, wl0 * 0.5)), f.Way(s, -0.3, 0.3), 0.7);
                    if (detail > 0) m.Pole("hullochre", f.P(s * bw, by + 0.8, bz), tip + new P3(0, 0.5, 0), 0.05, 0.04, 4);
                }
                P3 heel = f.P(0, Deck(0.78, 0.78) + 0.4, 0.78 * hl), nose = f.P(0, topFore + length * 0.1, hl + length * 0.2);
                m.Pole("darkwood", heel, nose, length * 0.007 + 0.05, length * 0.004 + 0.03, 6, true);
                P3 sy = P3.Lerp(heel, nose, 0.72);
                Yard(m, sy, f.Way(1, 0, 0), beam * 0.62, detail);
            }
            else
            {
                // the galley: her spur, the rowing frame outboard of the hull, the awning over the poop
                m.Pole("hullwood", f.P(0, wl1, Zat(1, wl1) - 0.5), f.P(0, wl1 + 0.25 * board, Zat(1, wl1) + length * 0.09), 0.16, 0.05, 5, true);
                foreach (int s in Sides) m.Box("hullwood", f, s > 0 ? beam * 0.5 : -beam * 0.62, s > 0 ? beam * 0.62 : -beam * 0.5, board * 0.92, board * 1.02, -length * 0.3, length * 0.33, 0.8, true);
                double ay = Sheer(-0.85) + Step(-0.85), az0 = -length * 0.47, az1 = -length * 0.34, aw = Half(-0.8) * 0.95;
                foreach (int s in Sides) m.Quad("ordercloth", f.P(s * aw, ay + 1.5, az0), f.P(s * aw, ay + 1.5, az1), f.P(0, ay + 2.3, az1), f.P(0, ay + 2.3, az0), f.Way(s, 1, 0), 0.8, 1);
                if (detail > 0) foreach (int s in Sides) foreach (double z in new[] { az0, az1 }) m.Pole("darkwood", f.P(s * aw, ay - bul, z), f.P(s * aw, ay + 1.5, z), 0.04, 0.04, 4);
            }
            if (flag != null) Flag(m, new TownFrame(f.P(0, topAft, Zat(-1, topAft) + 0.3), f.Yaw + 90), Math.Max(3, length * 0.12), Math.Max(2, length * 0.09), Math.Max(1.2, length * 0.055), flag, null);

            for (int k = 0; k < masts; k++)
            {
                bool lateen = !square || (masts > 1 && k == masts - 1);
                double z = !square ? length * (masts == 1 ? 0.05 : 0.3 - 0.52 * k / (masts - 1)) : length * (masts == 1 ? 0.05 : masts == 2 ? 0.12 - 0.44 * k : 0.29 - 0.315 * k);
                double tall = !square ? length * 0.5 * (k == 1 || masts == 1 ? 1 : 0.8) : length * (lateen ? 0.5 : k == 1 || masts < 3 ? 0.8 : 0.64);
                double tz = z / hl, rail = Sheer(tz) + Step(tz), wide = Half(tz) * Home(rail), r = length * 0.009 + 0.05;
                if (lateen)
                {
                    double yl = length * (square ? 0.2 : 0.36);
                    m.Pole("darkwood", f.P(0, 0, z), f.P(0, tall, z), r, r * 0.55, 6, true);
                    P3 lo = f.P(0.2, tall * 0.55, z + yl * 0.55), hi = f.P(0.2, tall * 1.18, z - yl * 0.75);
                    m.Pole("darkwood", lo, hi, 0.1, 0.05, 5, true);
                    if (sailing)
                    {
                        // (12-23: the lateen sail set: a triangle from the yard, its clew sheeted aft, bellied to leeward)
                        P3 tack = f.P(0.2, tall * 0.56, z + yl * 0.52), peak = f.P(0.2, tall * 1.16, z - yl * 0.72), clew = f.P(beam * 0.3, board * 1.7, z - yl * 0.5), belly = f.P(beam * 0.5, tall * 0.66, z - yl * 0.18);
                        m.Tri("sailcloth", tack, peak, belly, f.Way(1, 0, 0), 0.95);
                        m.Tri("sailcloth", peak, clew, belly, f.Way(1, 0, 0), 0.85);
                        m.Tri("sailcloth", clew, tack, belly, f.Way(1, 0, 0), 0.9);
                    }
                    else Furl(m, P3.Lerp(lo, hi, 0.04) + new P3(0, -0.18, 0), P3.Lerp(lo, hi, 0.94) + new P3(0, -0.18, 0), 0.24, detail);
                    if (detail > 0)
                        foreach (int s in Sides)
                        {
                            for (int e = 0; e < 3; e++) m.Pole("rope", f.P(s * wide, rail, z - 0.3 - e * 0.8), f.P(0, tall * 0.8, z), 0.03, 0.03, 3);
                        }
                    continue;
                }
                // a square-rigged mast: the lower mast to its top, the topmast above; the course and the topsail furled on their yards; shrouds, ratlines, stays
                double top = tall * 0.55;
                m.Pole("darkwood", f.P(0, 0, z), f.P(0, top + 0.6, z), r, r * 0.8, 6);
                m.Pole("darkwood", f.P(0, top, z), f.P(0, top + 0.14, z), beam * 0.15, beam * 0.19, detail > 0 ? 8 : 6, true);
                m.Pole("darkwood", f.P(0, top - 0.3, z + r), f.P(0, tall, z + r), r * 0.6, r * 0.35, 5, true);
                Yard(m, f.P(0, tall * 0.42, z + r + 0.1), f.Way(1, 0, 0), beam * 1.2, detail);
                Yard(m, f.P(0, tall * 0.8, z + 2 * r), f.Way(1, 0, 0), beam * 0.72, detail);
                m.Pole("rope", f.P(0, top, z), f.P(0, Deck(tz, tz) + 0.3, Math.Min(z + tall * 0.42, hl * 1.1)), 0.035, 0.035, 3);
                m.Pole("rope", f.P(0, tall, z + r), f.P(0, top * 0.75, Math.Min(z + tall * 0.5, hl * 1.3)), 0.03, 0.03, 3);
                if (detail == 0) { foreach (int s in Sides) m.Pole("rope", f.P(s * wide, rail, z - 1), f.P(0, top, z), 0.04, 0.04, 3); continue; }
                foreach (int s in Sides)
                {
                    P3 head = f.P(s * 0.2, top, z), a = f.P(s * wide, rail, z - 0.35), b = f.P(s * wide, rail, z - 0.35 - beam * 0.32);
                    for (int e = 0; e < 4; e++) m.Pole("rope", P3.Lerp(a, b, e / 3.0), head, 0.03, 0.03, 3);
                    for (int e = 1; e <= 5; e++) m.Pole("rope", P3.Lerp(a, head, e / 6.5), P3.Lerp(b, head, e / 6.5), 0.02, 0.02, 3);
                    for (int e = 0; e < 2; e++) m.Pole("rope", f.P(s * beam * 0.17, top + 0.14, z - 0.25 + 0.5 * e), f.P(0, tall * 0.9, z + r), 0.025, 0.025, 3);
                    m.Pole("rope", f.P(0, tall * 0.95, z + r), f.P(s * wide, rail, z - tall * 0.2), 0.025, 0.025, 3);
                    foreach (double at in new[] { 0.42, 0.8 }) m.Pole("rope", f.P(s * beam * (at < 0.5 ? 1.15 : 0.68), tall * at + 0.1, z + r + 0.1), f.P(0, tall * (at < 0.5 ? 0.55 : 0.97), z + r), 0.02, 0.02, 3);
                }
            }
            for (int k = 0; k < oars; k++)
                foreach (int s in Sides)
                {
                    double z = length * (0.3 - 0.58 * k / Math.Max(1, oars - 1));
                    m.Pole("hullwood", f.P(s * beam * 0.58, board * 1.02, z), f.P(s * beam * 1.7, 0.15, z + 0.7), 0.05, 0.07, 3);
                }
        }

        /// <summary>A yard across <paramref name="along"/>, <paramref name="half"/> m each way from its sling, thick at the middle, its sail furled on it.</summary>
        private static void Yard(TownMesh m, P3 at, P3 along, double half, int detail)
        {
            foreach (int s in Sides) m.Pole("darkwood", at, at + along * (s * half), 0.13, 0.06, 5, true);
            Furl(m, at + along * (-half * 0.93) + new P3(0, 0.2, 0), at + along * (half * 0.93) + new P3(0, 0.2, 0), 0.25, detail);
        }

        /// <summary>A sail furled along its spar: a roll of cloth pinched in at each gasket, fat between them.</summary>
        private static void Furl(TownMesh m, P3 a, P3 b, double r, int detail)
        {
            int n = detail > 0 ? Math.Max(3, (int)Math.Round((b - a).Length / 1.6)) : 1;
            for (int k = 0; k < n; k++)
            {
                P3 p = P3.Lerp(a, b, k / (double)n), q = P3.Lerp(a, b, (k + 0.5) / n), e = P3.Lerp(a, b, (k + 1.0) / n);
                double fat = r * (0.85 + 0.3 * TownMesh.Hash(k, n, 171));
                if (n == 1) { m.Pole("sailcloth", p, e, r, r, 5, true, 0.9); break; }
                m.Pole("sailcloth", p, q + new P3(0, -0.06, 0), r * 0.55, fat, 5, true, 0.9);
                m.Pole("sailcloth", q + new P3(0, -0.06, 0), e, fat, r * 0.55, 5, true, 0.95);
            }
        }

        /// <summary>
        /// A Fujian war junk at her moorings (Koxinga's fleet; the wokou's and a canal town's later), <paramref name="length"/> m long, her bow local +z, the frame's
        /// foot the water: the same lofted hull made her way: flat-bottomed, a narrow flat transom at the bow with its eyes, the sheer rising to a broad high stern over a
        /// hung rudder, a red strake under the rail; two or three unstayed masts, each a battened lug sail of matting hoisted <paramref name="set"/> of its height (0: furled),
        /// the panels not hoisted lying stacked on the boom. No leeboards: a sea-going Fujian ship's deep rudder and keel did their work.
        /// </summary>
        public static void Junk(TownMesh m, TownFrame f, double length, double beam, double board, int masts, int detail, double set = 0.5, int seed = 0)
        {
            int n = detail > 0 ? 10 : 6;
            double hl = length / 2, wl = 0.35 * board, bul = Math.Min(0.9, board * 0.4);
            double Step(double t) => t < -0.55 ? 0.55 * board : 0;
            double Half(double t) => beam / 2 * (t > 0 ? 1 - 0.62 * Math.Pow(t, 2.2) : 1 - 0.25 * Math.Pow(-t, 3));
            double Sheer(double t) => board * (1 + 0.3 * t * t + (t < 0 ? 0.75 * t * t : 0));
            double Zat(double t, double y) => t * hl + Math.Max(0, y) * (t > 0.75 ? 0.7 * (t - 0.75) / 0.25 : t < -0.8 ? -0.3 * (-t - 0.8) / 0.2 : 0);
            P3 At(int s, double t, int j, double top)
            {
                double x = Half(t) * (j == 0 ? 0.9 : j == 1 ? 1 : 0.98), y = j == 0 ? -0.1 : j == 1 ? wl : top;
                return f.P(s * x, y, Zat(t, y));
            }
            double last = 0;
            for (int k = 0; k < n; k++)
            {
                double t0 = 2.0 * k / n - 1, t1 = 2.0 * (k + 1) / n - 1, mid = (t0 + t1) / 2, top0 = Sheer(t0) + Step(mid), top1 = Sheer(t1) + Step(mid), u = k * length / n;
                foreach (int s in Sides)
                {
                    m.Quad("hulltar", At(s, t0, 0, top0), At(s, t1, 0, top1), At(s, t1, 1, top1), At(s, t0, 1, top0), f.Way(s, -0.4, 0), 0.5, 0.8, u);
                    m.Quad("hullwood", At(s, t0, 1, top0), At(s, t1, 1, top1), At(s, t1, 2, top1), At(s, t0, 2, top0), f.Way(s, 0, 0), 0.8, 1, u);
                    double in0 = Half(t0) * 0.92, in1 = Half(t1) * 0.92;
                    m.Quad("hullwood", f.P(s * in0, top0 - bul, Zat(t0, top0 - bul)), f.P(s * in1, top1 - bul, Zat(t1, top1 - bul)), f.P(s * in1, top1, Zat(t1, top1)), f.P(s * in0, top0, Zat(t0, top0)), f.Way(-s, 0, 0), 0.6, 0.85, u);
                    if (detail == 0) continue;
                    double o0 = Half(t0) + 0.06, o1 = Half(t1) + 0.06;
                    m.Quad("darkwood", f.P(s * o0, wl - 0.12, Zat(t0, wl)), f.P(s * o1, wl - 0.12, Zat(t1, wl)), f.P(s * o1, wl + 0.12, Zat(t1, wl)), f.P(s * o0, wl + 0.12, Zat(t0, wl)), f.Way(s, 0, 0), 0.8, 1, u);
                    m.Quad("ordercloth", f.P(s * (o0 - 0.03), top0 - 0.42, Zat(t0, top0 - 0.42)), f.P(s * (o1 - 0.03), top1 - 0.42, Zat(t1, top1 - 0.42)), f.P(s * (o1 - 0.04), top1 - 0.14, Zat(t1, top1 - 0.14)), f.P(s * (o0 - 0.04), top0 - 0.14, Zat(t0, top0 - 0.14)), f.Way(s, 0, 0), 0.7, 0.85, u);
                }
                double d0 = top0 - bul, d1 = top1 - bul, h0 = Half(t0) * 0.92, h1 = Half(t1) * 0.92;
                m.Quad("greyplanks", f.P(-h0, d0, Zat(t0, d0)), f.P(h0, d0, Zat(t0, d0)), f.P(h1, d1, Zat(t1, d1)), f.P(-h1, d1, Zat(t1, d1)), P3.Up, 0.75, 0.75, u);
                if (k > 0 && Math.Abs(d0 - last) > 0.05)
                {
                    double lo = Math.Min(d0, last), hi = Math.Max(d0, last), z = Zat(t0, lo);
                    m.Quad("hullwood", f.P(-h0, lo, z), f.P(h0, lo, z), f.P(h0, hi + bul, z), f.P(-h0, hi + bul, z), f.Way(0, 0, d0 > last ? -1 : 1), 0.7, 0.9);
                }
                last = d1;
            }
            // the two flat ends: the bow's narrow transom, the stern's broad one with its painted panel; the rudder hung under it
            double topAft = Sheer(-1) + Step(-1), topFore = Sheer(1) + Step(1);
            for (int j = 0; j < 2; j++)
            {
                m.Quad(j == 0 ? "hulltar" : "hullwood", At(-1, 1, j, topFore), At(1, 1, j, topFore), At(1, 1, j + 1, topFore), At(-1, 1, j + 1, topFore), f.Way(0, 0.3, 1), 0.7, 1);
                m.Quad(j == 0 ? "hulltar" : "hullwood", At(-1, -1, j, topAft), At(1, -1, j, topAft), At(1, -1, j + 1, topAft), At(-1, -1, j + 1, topAft), f.Way(0, 0.2, -1), 0.7, 1);
            }
            m.Box("hullwood", f, -0.1, 0.1, -0.1, board * 0.9, Zat(-1, 0) - 1.5, Zat(-1, 0) - 0.05, 0.6, true);
            if (detail > 0)
            {
                double py = wl + (topAft - wl) * 0.45, ph = (topAft - wl) * 0.4, pw = Half(-1) * 0.7, pz = Zat(-1, py + ph / 2) - 0.05;
                m.Quad("ordercloth", f.P(-pw, py, pz), f.P(pw, py, pz), f.P(pw, py + ph, pz - 0.3 * ph), f.P(-pw, py + ph, pz - 0.3 * ph), f.Way(0, 0, -1), 0.8, 0.95);
                // (her eyes, to see her way: white, the pupil looking forward and down)
                foreach (int s in Sides)
                {
                    double te = 0.8, ey = wl + (Sheer(te) - wl) * 0.55, ex = Half(te) + 0.05, ez = Zat(te, ey);
                    m.Quad("linen", f.P(s * ex, ey - 0.22, ez - 0.36), f.P(s * (ex - 0.06), ey - 0.22, ez + 0.36), f.P(s * (ex - 0.06), ey + 0.22, ez + 0.36), f.P(s * ex, ey + 0.22, ez - 0.36), f.Way(s, 0, 0.1));
                    m.Quad("dark", f.P(s * (ex + 0.01), ey - 0.16, ez + 0.02), f.P(s * (ex - 0.03), ey - 0.16, ez + 0.28), f.P(s * (ex - 0.03), ey + 0.08, ez + 0.28), f.P(s * (ex + 0.01), ey + 0.08, ez + 0.02), f.Way(s, 0, 0.1));
                }
            }
            for (int k = 0; k < masts; k++)
            {
                bool main = masts < 3 ? k == 1 : k == 1;
                double z = length * (masts >= 3 ? 0.3 - 0.33 * k : masts == 2 ? 0.24 - 0.3 * k : 0), tall = length * (main || masts == 1 ? 0.7 : k == 0 ? 0.48 : 0.36);
                double tz = z / hl, deck = Sheer(tz) + Step(tz) - bul, lean = k == 0 && masts > 1 ? 0.06 : 0, r = length * 0.008 + 0.05;
                m.Pole("darkwood", f.P(0, 0, z), f.P(0, tall, z + lean * tall), r, r * 0.5, 6, true);
                // the battened lug: panels of matting between battens, more of it abaft the mast than before it, its leech rounded
                int panels = detail > 0 ? 6 : 3, up = (int)Math.Max(0, Math.Min(panels, Math.Round(panels * set * (0.7 + 0.6 * TownMesh.Hash(k, 1, seed + 181)))));
                double wide = tall * 0.62, boom = deck + 1.5, each = (tall * 0.92 - boom) / panels, x = 0.22;
                double Fore(double y) => z + lean * y + wide * 0.26;
                double Aft(int i) => z - wide * (0.62 + 0.14 * Math.Sin(Math.PI * (i + 0.5) / (panels + 1)));
                m.Pole("darkwood", f.P(x, boom, Fore(boom)), f.P(x, boom, Aft(-1)), 0.07, 0.07, 4, true);
                for (int i = 0; i < up; i++)
                {
                    double y0 = boom + 0.25 + each * i, y1 = y0 + each;
                    // (seen: one face only, and from her other side a junk had no sails)
                    foreach (int s in Sides) m.Quad("wicker", f.P(x + s * 0.01, y0, Aft(i - 1)), f.P(x + s * 0.01, y0, Fore(y0)), f.P(x + s * 0.01, y1, Fore(y1)), f.P(x + s * 0.01, y1, Aft(i)), f.Way(s, 0, 0), 0.75 + 0.08 * (i % 2), 0.95);
                    m.Pole("darkwood", f.P(x + 0.03, y1, Fore(y1)), f.P(x + 0.03, y1, Aft(i)), 0.05, 0.05, 4, true);
                    if (detail > 0) m.Pole("rope", f.P(x, y1, Aft(i)), f.P(0, deck + 0.9, z - wide * 0.95), 0.02, 0.02, 3);
                }
                // (what is not hoisted lies on the boom, batten on batten)
                if (up < panels) m.Box("wicker", f.Child(x, 0, 0), -0.14, 0.14, boom + 0.06, boom + 0.1 + 0.11 * (panels - up), Aft(-1) + 0.2, Fore(boom) - 0.1, 0.8, true);
                if (detail > 0 && up > 0) m.Pole("rope", f.P(x, boom + 0.25 + each * up, Fore(boom) - wide * 0.3), f.P(0, tall * 0.98, z + lean * tall), 0.02, 0.02, 3);
                if (detail > 0 && main) Flag(m, new TownFrame(f.P(0, tall, z + lean * tall), f.Yaw + 90), 1.8, 2.4, 0.7, "ordercloth", null);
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

        /// <summary>
        /// A shore rock: on a limestone shore (<paramref name="surface"/> "shorerock", 12-23: the owner's sunny fort over its rocks) low flat beds one over another, each broader than the one
        /// under it, the lowest worn back into a notch where the sea works at it, black-green with weed there and dark and wet over it; else a boulder, wet and weedy at its foot where the sea
        /// reaches it. (x, y, z): its foot.
        /// </summary>
        public static void ShoreRock(TownMesh m, double x, double y, double z, double size, double sea, string surface, int detail, int seed)
        {
            double flat = 0.24 + 0.34 * TownMesh.Hash(seed, 1, 97), turn = 360 * TownMesh.Hash(seed, 2, 97);
            if (surface == "shorerock")
            {
                // (pass 2: the beds one over another were stacked pancakes. Fractured ledges: few corners and sharp, each head a little broader than its foot so its edge
                // overhangs in shadow, the beds dipping one way the shore along, sizes far apart; cream as the wall over it, dark and weedy only where the sea reaches)
                double big = 0.55 + 1.5 * Math.Pow(TownMesh.Hash(seed, 3, 97), 2.2);
                double r = size * big * (1.0 + 0.3 * TownMesh.Hash(seed, 5, 97)), d = r * (0.45 + 0.4 * TownMesh.Hash(seed, 4, 97)), bed = y - 0.35;
                if (bed < sea + 0.3)
                {
                    // (the notch the sea has cut, weedy; the wet lip over it standing out past it)
                    Ledge(m, surface, x, z, Math.Min(bed, sea - 0.7), sea + 0.12, r * 0.72, d * 0.72, turn, 5, seed, -0.12, 0, 0.5, FortKit.WeedTone);
                    if (detail == 0) { Ledge(m, surface, x, z, sea + 0.08, sea + 0.2 + size * 0.3, r, d, turn + 9, 5, seed + 1, 0.22, 1, 0.5); return; }
                    Ledge(m, surface, x, z, sea + 0.08, sea + 0.32, r * 1.02, d * 1.02, turn + 9, 5, seed + 1, 0.2, 0, 0.45, FortKit.WetTone);
                    bed = sea + 0.3;
                }
                else if (bed < sea + 0.8 && detail > 0)
                {
                    Ledge(m, surface, x, z, bed - 0.3, bed + 0.12, r, d, turn, 5, seed + 1, 0.1, 0, 0.5, 0.75);
                    bed += 0.1;
                }
                // (the ledges over it, stepping back to one side, each of its own thickness)
                int beds = detail == 0 ? 1 : 1 + (int)Math.Floor(2.4 * TownMesh.Hash(seed, 6, 97) + (big > 1.2 ? 0.8 : 0));
                double way = 2 * Math.PI * TownMesh.Hash(seed, 7, 97), sx = 1, sz = 1, ox = 0, oz = 0;
                for (int k = 0; k < beds; k++)
                {
                    double h = size * big * (0.1 + 0.32 * Math.Pow(TownMesh.Hash(seed, k, 102), 1.6));
                    Ledge(m, surface, x + ox, z + oz, bed - 0.06, bed + h, r * sx, d * sz, turn + 22 * (TownMesh.Hash(seed, k, 100) - 0.5), 4 + (seed + k) % 2, seed + 2 + k, 0.12 + 0.2 * TownMesh.Hash(seed, k, 101), 1, 0.5);
                    bed += h * 0.96;
                    double back = 0.2 + 0.3 * TownMesh.Hash(seed, k, 98);
                    ox += Math.Cos(way) * r * sx * back; oz += Math.Sin(way) * d * sz * back;
                    sx *= 0.6 + 0.25 * TownMesh.Hash(seed, k, 99); sz *= 0.65 + 0.25 * TownMesh.Hash(seed, k, 103);
                }
                // (a block broken off and fallen beside it)
                if (detail > 0 && TownMesh.Hash(seed, 8, 97) < 0.45)
                {
                    double a = way + 2.2 + 1.5 * TownMesh.Hash(seed, 9, 97), br = size * (0.22 + 0.3 * TownMesh.Hash(seed, 10, 97)), bx = x + Math.Cos(a) * (r + br * 0.7), bz = z + Math.Sin(a) * (d + br * 0.7);
                    bool wet = y - 0.35 < sea + 0.3;
                    Ledge(m, surface, bx, bz, (wet ? sea : y) - 0.5, (wet ? sea : y - 0.35) + br * (0.5 + 0.6 * TownMesh.Hash(seed, 11, 97)), br, br * 0.7, turn + 40, 4, seed + 9, 0.05, 1, 0.5, wet ? 0.7 : 1);
                }
                return;
            }
            int around = detail >= 2 ? 9 : 6, up = detail >= 2 ? 4 : 3;
            m.Lump(surface, new P3(x, y, z), new P3(size, size * flat, size * (0.6 + 0.35 * TownMesh.Hash(seed, 3, 97))), turn, 0.18, 9, seed, 0.9, around, up);
            // (the weed's dark skirt)
            if (y - size * flat * 0.4 < sea + 0.3) m.Lump("weedrock", new P3(x, sea - 0.1, z), new P3(size * 1.02, 0.42, size * 0.95), turn, 0.12, 4, seed + 1, 0.9, around, 2);
        }

        /// <summary>
        /// A bed of rock: an uneven outline of <paramref name="sides"/> corners about (x, z) (half sizes <paramref name="rx"/>, <paramref name="rz"/>, turned <paramref name="turn"/> degrees),
        /// standing from <paramref name="y0"/> to <paramref name="y1"/>, the edge of its head worn round; <paramref name="low"/> its sides' light at the foot.
        /// (final) <paramref name="tone"/>: its whole light (the wet and the weedy beds are the dry rock's own surface, dark: its damp tints them olive, and a shore's cell is one piece
        /// to draw where three surfaces made it three).
        /// </summary>
        /// <summary>(final) The light of the weedy and the wet beds of a shore's rock, on its own surface.</summary>
        public const double WeedTone = 0.2, WetTone = 0.48;

        /// <summary>(pass 2) The dip of a shore's beds: every ledge's head and foot fall this much a metre along one way, the whole shore along.</summary>
        public const double DipX = 0.055, DipZ = -0.03;

        /// <summary>
        /// (pass 2) A fractured ledge of bedded rock: a sharp outline of <paramref name="sides"/> corners far from regular about (x, z), its head flat and hard-edged, its foot drawn
        /// in by <paramref name="under"/> of its size (the undercut: the head overhangs and its side lies in its own shade; negative: the foot spreads), head and foot dipping with the
        /// shore's beds times <paramref name="dip"/>. <paramref name="low"/>: its sides' light at the foot; <paramref name="tone"/>: its whole light (the weedy and the wet).
        /// </summary>
        public static void Ledge(TownMesh m, string surface, double x, double z, double y0, double y1, double rx, double rz, double turn, int sides, int seed, double under, double dip, double low, double tone = 1)
        {
            if (y1 - y0 < 0.02 || sides < 3) return;
            var f = new TownFrame(new P3(x, 0, z), turn);
            var head = new P3[sides];
            var foot = new P3[sides];
            for (int k = 0; k < sides; k++)
            {
                double a = 2 * Math.PI * (k + 0.7 * (TownMesh.Hash(seed, k, 191) - 0.5)) / sides, s = 0.62 + 0.55 * TownMesh.Hash(seed, k, 192);
                double cx = Math.Cos(a) * rx * s, cz = Math.Sin(a) * rz * s, inset = 1 - under * (0.5 + TownMesh.Hash(seed, k, 193));
                P3 h = f.P(cx, 0, cz), g = f.P(cx * inset, 0, cz * inset);
                head[k] = new P3(h.X, y1 + dip * (DipX * (h.X - x) + DipZ * (h.Z - z)), h.Z);
                foot[k] = new P3(g.X, y0 + dip * (DipX * (g.X - x) + DipZ * (g.Z - z)), g.Z);
            }
            var top = new P3(x, y1, z);
            var up = new P3(-DipX * dip, 1, -DipZ * dip);
            for (int k = 0; k < sides; k++)
            {
                int j = (k + 1) % sides;
                double wx = (head[k].X + head[j].X) / 2 - x, wz = (head[k].Z + head[j].Z) / 2 - z, wl = Math.Sqrt(wx * wx + wz * wz) + 1e-6;
                // (an undercut side faces a little down: the shader's light leaves it in shade)
                m.Quad(surface, foot[k], foot[j], head[j], head[k], new P3(wx / wl, -under * 1.5, wz / wl), low * tone, (under > 0.05 ? 0.78 : 0.9) * tone, k * 1.7 + seed % 5, y0);
                m.Tri(surface, head[k], head[j], top, up, tone);
            }
        }

        public static void Slab(TownMesh m, string surface, double x, double z, double y0, double y1, double rx, double rz, double turn, int sides, int seed, double low, double tone = 1)
        {
            if (y1 - y0 < 0.02 || sides < 3) return;
            var f = new TownFrame(new P3(x, 0, z), turn);
            var edge = new double[sides][];
            var head = new double[sides][];
            double bevel = Math.Min(0.35 * (y1 - y0), 0.16 * Math.Min(rx, rz)), yb = y1 - bevel;
            for (int k = 0; k < sides; k++)
            {
                double a = 2 * Math.PI * (k + 0.35 * (TownMesh.Hash(seed, k, 171) - 0.5)) / sides, s = 0.78 + 0.3 * TownMesh.Hash(seed, k, 172);
                double cx = Math.Cos(a) * rx * s, cz = Math.Sin(a) * rz * s, inset = Math.Max(0.3, 1 - bevel / Math.Max(0.1, Math.Min(rx, rz) * s));
                P3 e = f.P(cx, 0, cz), h = f.P(cx * inset, 0, cz * inset);
                edge[k] = new double[] { e.X, e.Z };
                head[k] = new double[] { h.X, h.Z };
            }
            var top = new P3(x, y1, z);
            for (int k = 0; k < sides; k++)
            {
                int j = (k + 1) % sides;
                P3 e0 = new P3(edge[k][0], 0, edge[k][1]), e1 = new P3(edge[j][0], 0, edge[j][1]), h0 = new P3(head[k][0], 0, head[k][1]), h1 = new P3(head[j][0], 0, head[j][1]);
                double wx = (e0.X + e1.X) / 2 - x, wz = (e0.Z + e1.Z) / 2 - z;
                m.Quad(surface, new P3(e0.X, y0, e0.Z), new P3(e1.X, y0, e1.Z), new P3(e1.X, yb, e1.Z), new P3(e0.X, yb, e0.Z), new P3(wx, 0, wz), low * tone, 0.9 * tone, k * 1.3, y0);
                m.Quad(surface, new P3(e0.X, yb, e0.Z), new P3(e1.X, yb, e1.Z), new P3(h1.X, y1, h1.Z), new P3(h0.X, y1, h0.Z), new P3(wx, 0.8, wz), 0.9 * tone, tone, k * 1.3, yb);
                m.Tri(surface, new P3(h0.X, y1, h0.Z), new P3(h1.X, y1, h1.Z), top, P3.Up, tone);
            }
        }

        // ---- the country about the fort (12-23)

        /// <summary>
        /// A modest church of the sixteenth century, its front local +z, <paramref name="d"/> m deep behind it: a plain nave under a flat roof and its cornice, a raised head over the front,
        /// a door and a round window; a bell-cot pierced for two bells on the front's head, or (<paramref name="tower"/>) a low square bell tower beside the nave under a low stone pyramid.
        /// </summary>
        public static void Chapel(TownMesh m, TownFrame f, double w, double d, double high, bool tower, FortStyle st, int detail)
        {
            m.Box(st.Wall, f, -w / 2, w / 2, -1.5, high, -d, 0, 0.65);
            m.Box(st.Trim, f, -w / 2 - 0.18, w / 2 + 0.18, high, high + 0.4, -d - 0.18, 0.18, 0.9, true);
            m.Box(st.Wall, f, -w * 0.32, w * 0.32, high + 0.4, high + 1.7, -0.7, 0, 0.9);
            m.Box(st.Trim, f, -w * 0.34, w * 0.34, high + 1.7, high + 1.95, -0.8, 0.1, 0.9, true);
            if (tower)
            {
                double tx = w / 2 + 2.1, tz = -d * 0.62, th = high + 5.2;
                m.Box(st.Wall, f, tx - 2, tx + 2, -1.5, th, tz - 2, tz + 2, 0.65);
                m.Box(st.Trim, f, tx - 2.2, tx + 2.2, th, th + 0.3, tz - 2.2, tz + 2.2, 0.9, true);
                P3 apex = f.P(tx, th + 2.4, tz);
                double[] px = new double[] { -2.2, 2.2, 2.2, -2.2 }, pz = new double[] { -2.2, -2.2, 2.2, 2.2 };
                for (int k = 0; k < 4; k++)
                {
                    int q = (k + 1) % 4;
                    m.Tri(st.Trim, f.P(tx + px[k], th + 0.3, tz + pz[k]), f.P(tx + px[q], th + 0.3, tz + pz[q]), apex, f.Way((px[k] + px[q]) / 2, 1, (pz[k] + pz[q]) / 2), 0.9);
                }
                for (int k = 0; k < 4 && detail > 0; k++) m.Box("dark", new TownFrame(f.P(tx, 0, tz), f.Yaw + 90 * k), -0.55, 0.55, th - 2.6, th - 0.7, 2, 2.02, 1, false, false);
            }
            else
            {
                m.Box(st.Wall, f, -1.7, 1.7, high + 1.95, high + 4.3, -0.55, -0.05, 0.9);
                m.Box(st.Trim, f, -1.85, 1.85, high + 4.3, high + 4.5, -0.65, 0.05, 0.9, true);
                if (detail > 0) foreach (int s in Sides) m.Box("dark", f, s * 0.8 - 0.42, s * 0.8 + 0.42, high + 2.4, high + 3.9, -0.05, -0.03, 1, false, false);
            }
            if (detail == 0) return;
            m.Box("darkwood", f, -1.1, 1.1, 0, 3.3, 0, 0.05, 0.6);
            m.Box(st.Trim, f, -1.6, 1.6, 3.3, 3.75, 0, 0.3, 0.9, true);
            m.Disc("dark", f.P(0, high * 0.68, 0.03), f.Way(0, 0, 1), 0.75, 8);
            for (int k = 0; k < 3; k++) foreach (int s in Sides) m.Box("dark", f, s > 0 ? w / 2 : -w / 2 - 0.02, s > 0 ? w / 2 + 0.02 : -w / 2, high * 0.55, high * 0.85, -3.5 - 5 * k, -2.5 - 5 * k, 1, false, false);
        }

        /// <summary>
        /// A windmill of the islands: a round stone tower, a conical wooden cap, and six spars from the hub at its face (local +z), a lateen triangle of sail on each, sheeted to the next.
        /// The frame's foot: the ground.
        /// </summary>
        public static void Windmill(TownMesh m, TownFrame f, double high, FortStyle st, int detail)
        {
            int n = detail > 0 ? 10 : 7;
            m.Pole(st.Wall, f.P(0, -1.2, 0), f.P(0, high, 0), 2.7, 2.35, n);
            m.Pole(st.Trim, f.P(0, high, 0), f.P(0, high + 0.25, 0), 2.5, 2.5, n);
            m.Pole("darkwood", f.P(0, high + 0.25, 0), f.P(0, high + 2.7, 0), 2.55, 0.08, n);
            double y = high - 0.3, reach = Math.Min(high * 0.7, 6.5);
            P3 hub = f.P(0, y, 3.0);
            m.Pole("darkwood", f.P(0, y, 1.6), hub, 0.2, 0.16, 5, true);
            for (int k = 0; k < 6; k++)
            {
                double a = Math.PI * 2 * k / 6 + 0.35, b = a + 0.62;
                P3 tip = f.P(Math.Cos(a) * reach, y + Math.Sin(a) * reach, 3.05);
                m.Pole("darkwood", hub, tip, 0.07, 0.04, 4);
                m.Tri("sailcloth", f.P(Math.Cos(a) * reach * 0.16, y + Math.Sin(a) * reach * 0.16, 3.08), tip, f.P(Math.Cos(b) * reach * 0.66, y + Math.Sin(b) * reach * 0.66, 3.08), f.Way(0, 0, 1), 0.92);
            }
            if (detail == 0) return;
            // (deep enough to stand out of the many-sided drum wherever its corners fall)
            m.Box("darkwood", f, -0.55, 0.55, 0, 2.1, 2.4, 2.7, 0.6);
            m.Box("dark", f, -0.35, 0.35, high * 0.55, high * 0.55 + 0.8, 2.2, 2.52, 1, false, false);
        }

        /// <summary>An Ottoman tent of plain cloth: a low round wall and a tall cone over it to a finial; <paramref name="radius"/> m about its pole.</summary>
        public static void Tent(TownMesh m, double x, double y, double z, double radius, double high, int detail)
        {
            int n = detail >= 2 ? 12 : 8;
            double wall = high * 0.32;
            m.Pole("tentcloth", new P3(x, y - 0.3, z), new P3(x, y + wall, z), radius, radius, n, false, 0.85);
            m.Pole("tentcloth", new P3(x, y + wall, z), new P3(x, y + high, z), radius * 1.06, 0.06, n);
            m.Pole("darkwood", new P3(x, y + high - 0.1, z), new P3(x, y + high + 0.7, z), 0.05, 0.03, 4);
            if (detail > 0) m.Box("dark", new TownFrame(new P3(x, y, z), 360 * TownMesh.Hash((int)Math.Floor(x), (int)Math.Floor(z), 181)), -0.5, 0.5, 0, wall + 0.3, radius * 0.86, radius * 0.99, 1, false, false);
        }

        /// <summary>An awning: a cloth on four poles, sloping to local +z, <paramref name="w"/> by <paramref name="d"/> m.</summary>
        public static void Awning(TownMesh m, TownFrame f, double w, double d, double high)
        {
            P3 a = f.P(-w / 2, high, -d / 2), b = f.P(w / 2, high, -d / 2), c = f.P(w / 2, high - 0.6, d / 2), e = f.P(-w / 2, high - 0.6, d / 2);
            m.Quad("tentcloth", a, b, c, e, P3.Up, 0.9, 1);
            foreach (int s in Sides) foreach (int t in Sides) m.Pole("log", f.P(s * w / 2, -0.3, t * d / 2), f.P(s * w / 2, t > 0 ? high - 0.6 : high, t * d / 2), 0.06, 0.05, 4);
        }

        /// <summary>A mantlet: a screen of planks the gunners worked behind, leaning back from local +z on two props.</summary>
        public static void Mantlet(TownMesh m, TownFrame f, double w, double high, int detail)
        {
            P3 a = f.P(-w / 2, -0.2, 0), b = f.P(w / 2, -0.2, 0), c = f.P(w / 2, high, -0.55), e = f.P(-w / 2, high, -0.55);
            m.Quad("darkwood", a, b, c, e, f.Way(0, 0.4, 1), 0.7, 0.95);
            m.Quad("darkwood", f.P(w / 2, -0.2, -0.06), f.P(-w / 2, -0.2, -0.06), f.P(-w / 2, high, -0.61), f.P(w / 2, high, -0.61), f.Way(0, -0.4, -1), 0.5, 0.7);
            foreach (int s in Sides) m.Pole("log", f.P(s * w * 0.3, -0.2, -1.4), f.P(s * w * 0.3, high * 0.75, -0.48), 0.06, 0.05, detail >= 2 ? 5 : 4);
        }

        /// <summary>Round shot stacked in a pyramid by a gun.</summary>
        public static void ShotPile(TownMesh m, double x, double y, double z, double ball, int detail)
        {
            int around = detail >= 2 ? 6 : 4;
            for (int layer = 0; layer < 3; layer++)
            {
                int row = 3 - layer;
                for (int i = 0; i < row; i++)
                    for (int j = 0; j < row; j++)
                    {
                        double bx = x + (i - (row - 1) / 2.0) * ball * 2, bz = z + (j - (row - 1) / 2.0) * ball * 2;
                        m.Lump("gunmetal", new P3(bx, y + ball + layer * ball * 1.42, bz), new P3(ball, ball, ball), 0, 0, 0, layer * 9 + i * 3 + j, 0.8, around, 2);
                    }
            }
        }

        /// <summary>A sharpened stake driven in aslant, its point out along (ox, oz) and up.</summary>
        public static void Stake(TownMesh m, double x, double y, double z, double ox, double oz, double length)
        {
            m.Pole("log", new P3(x, y - 0.3, z), new P3(x + ox * length * 0.6, y + length * 0.8, z + oz * length * 0.6), 0.07, 0.015, 4);
        }

        /// <summary>A fascine: a long bundle of brushwood bound, lying from <paramref name="a"/> to <paramref name="b"/>.</summary>
        public static void Fascine(TownMesh m, P3 a, P3 b, int detail) => m.Pole("wicker", a, b, 0.22, 0.22, detail >= 2 ? 6 : 4, true, 0.8);

        /// <summary>A low clump of scrub (or of dry stalks), its foot at (x, y, z).</summary>
        public static void Bush(TownMesh m, double x, double y, double z, double size, string surface, int detail, int seed)
        {
            // (pass 2: a five-cornered lump read as a flat dark shard on the pale ground. A low round cushion, and near the eye dry stems standing out of it)
            // (seen: a lump on the leaf's surface drew black from every side; a clump of dry stems alone)
            int clumps = detail >= 2 ? 4 : detail == 1 ? 3 : 2;
            for (int k = 0; k < clumps; k++)
            {
                double a = 2 * Math.PI * (k + TownMesh.Hash(seed, k, 182)) / clumps, r = size * 0.28 * (k == 0 ? 0 : 1);
                Tuft(m, x + Math.Cos(a) * r, y - 0.03, z + Math.Sin(a) * r, 0, 0, size * (1.0 + 0.5 * TownMesh.Hash(seed, k, 184)), surface, seed + 5 + k);
            }
        }

        /// <summary>An olive or a carob in a field: a short crooked trunk and a broad low crown.</summary>
        public static void FieldTree(TownMesh m, double x, double y, double z, double high, int detail, int seed)
        {
            double lean = 0.4 * (TownMesh.Hash(seed, 1, 183) - 0.5) * high, way = 2 * Math.PI * TownMesh.Hash(seed, 2, 183), tx = x + Math.Cos(way) * lean, tz = z + Math.Sin(way) * lean;
            m.Pole("bark", new P3(x, y - 0.3, z), new P3(tx, y + high * 0.45, tz), 0.22, 0.15, 5);
            m.Lump("oliveleaf", new P3(tx, y + high * 0.66, tz), new P3(high * 0.48, high * 0.3, high * 0.42), 360 * TownMesh.Hash(seed, 3, 183), 0.28, 0, seed, 0.7, detail > 0 ? 7 : 5, detail > 0 ? 3 : 2);
        }
    }
}
