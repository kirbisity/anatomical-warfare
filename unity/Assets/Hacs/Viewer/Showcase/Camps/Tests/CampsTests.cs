using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Camps.Tests
{
    /// <summary>
    /// Slice P1, Sekigahara's camps: the layout against Tests/Golden/camps.json (unity/Tools~/golden/camps.mjs), which ran the page's props/rural.js ruralSengokuCamps as render.js buildSengoku
    /// calls it for the duel-sengoku arena (11 by 7 m): the curtains' cloth grids, the banners' cloth grids, every rod (poles, rope links, palisade canes and rails, banner poles and crossbars)
    /// and every box (the loops, the cord lashings), in the page's order. The golden's rods and boxes are read back off float32 geometry, so they are held to 2e-5 m; the grids to 1e-5.
    /// </summary>
    public class CampsTests
    {
        [Serializable] private class GridG { public int side, index, count, columns, rows; public double x, z, turn; public string sha, positions; }
        [Serializable] private class Golden
        {
            public double halfX, halfZ, curtainX, curtainLength, palisadeSpan;
            public double[] palisadeZ;
            public int poleGaps, rodCount, boxCount, noborisPerSide;
            public GridG[] curtains, noboris;
            public string rods, boxes;
        }

        private static readonly Golden G = JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Tests", "Golden", "camps.json")));

        private static float[] F32(string b64)
        {
            byte[] bytes = Convert.FromBase64String(b64);
            var values = new float[bytes.Length / 4];
            Buffer.BlockCopy(bytes, 0, values, 0, bytes.Length);
            return values;
        }

        private static double[] F64(string b64)
        {
            byte[] bytes = Convert.FromBase64String(b64);
            var values = new double[bytes.Length / 8];
            Buffer.BlockCopy(bytes, 0, values, 0, bytes.Length);
            return values;
        }

        private static double Worst(float[] want, double[] got, string what)
        {
            Assert.AreEqual(want.Length, got.Length, what + ": count");
            double worst = 0;
            for (int i = 0; i < want.Length; i++) worst = Math.Max(worst, Math.Abs(want[i] - got[i]));
            return worst;
        }

        /// <summary>The worst difference of the rods (12 numbers each) and the boxes (18) with the golden's; the sequences' lengths must agree.</summary>
        private static double WorstParts(CampsLayout layout, out double worstRod, out double worstBox)
        {
            double[] rods = F64(G.rods), boxes = F64(G.boxes);
            Assert.AreEqual(G.rodCount, layout.Rods.Count, "rods");
            Assert.AreEqual(G.boxCount, layout.Boxes.Count, "boxes");
            worstRod = 0;
            for (int i = 0; i < layout.Rods.Count; i++)
            {
                CampRod r = layout.Rods[i];
                double[] got = { r.Ax, r.Ay, r.Az, r.Bx, r.By, r.Bz, r.RadiusTop, r.RadiusBottom, r.Sides, r.R, r.G, r.B };
                for (int k = 0; k < 12; k++) worstRod = Math.Max(worstRod, Math.Abs(rods[i * 12 + k] - got[k]));
            }
            worstBox = 0;
            for (int i = 0; i < layout.Boxes.Count; i++)
            {
                CampBox b = layout.Boxes[i];
                var got = new double[18];
                got[0] = b.Sx; got[1] = b.Sy; got[2] = b.Sz; got[3] = b.Cx; got[4] = b.Cy; got[5] = b.Cz;
                Array.Copy(b.Axes, 0, got, 6, 9);
                got[15] = b.R; got[16] = b.G; got[17] = b.B;
                for (int k = 0; k < 18; k++) worstBox = Math.Max(worstBox, Math.Abs(boxes[i * 18 + k] - got[k]));
            }
            return Math.Max(worstRod, worstBox);
        }

        [Test]
        public void TheCurtainsAreThePagesCloth()
        {
            CampsLayout layout = CampsLayout.Of(G.halfX, G.halfZ);
            Assert.AreEqual(G.curtainX, layout.CurtainX);
            Assert.AreEqual(G.curtainLength, layout.CurtainLength);
            Assert.AreEqual(G.poleGaps, layout.PoleGaps);
            Assert.AreEqual(G.curtains.Length, layout.Curtains.Count);
            for (int c = 0; c < G.curtains.Length; c++)
            {
                GridG want = G.curtains[c];
                CampCurtain got = layout.Curtains[c];
                Assert.AreEqual(want.side, got.Side);
                Assert.AreEqual(want.x, got.X, 1e-12, "x");
                Assert.AreEqual(want.turn, got.Turn, 1e-12, "turn");
                Assert.AreEqual(want.columns, got.Grid.Columns);
                Assert.AreEqual(want.rows, got.Grid.Rows);
                Assert.AreEqual(want.count, (got.Grid.Columns + 1) * (got.Grid.Rows + 1));
                double worst = Worst(F32(want.positions), got.Grid.Positions, "curtain " + c);
                Debug.Log("[camps] curtain " + c + " grid: worst " + worst.ToString("g3"));
                Assert.LessOrEqual(worst, 1e-5, "curtain " + c + " grid");
            }
        }

        [Test]
        public void TheBannersAreThePagesCloth()
        {
            CampsLayout layout = CampsLayout.Of(G.halfX, G.halfZ);
            Assert.AreEqual(G.noboris.Length, layout.Noboris.Count);
            Assert.AreEqual(G.noborisPerSide * 2, G.noboris.Length);
            double most = 0;
            for (int n = 0; n < G.noboris.Length; n++)
            {
                GridG want = G.noboris[n];
                CampNobori got = layout.Noboris[n];
                Assert.AreEqual(want.side, got.Side);
                Assert.AreEqual(want.index, got.Index);
                Assert.AreEqual(want.x, got.X, 1e-12, "banner x");
                Assert.AreEqual(want.z, got.Z, 1e-12, "banner z");
                Assert.AreEqual(want.turn, got.Turn, 1e-12, "banner turn");
                Assert.AreEqual(want.columns, got.Grid.Columns);
                Assert.AreEqual(want.rows, got.Grid.Rows);
                most = Math.Max(most, Worst(F32(want.positions), got.Grid.Positions, "banner " + n));
            }
            Debug.Log("[camps] banner grids: worst " + most.ToString("g3"));
            Assert.LessOrEqual(most, 1e-5, "banner grids");
        }

        [Test]
        public void ThePolesRopesCanesRailsAndLashingsAreThePages()
        {
            CampsLayout layout = CampsLayout.Of(G.halfX, G.halfZ);
            WorstParts(layout, out double rod, out double box);
            Debug.Log("[camps] " + layout.Rods.Count + " rods: worst " + rod.ToString("g3") + ", " + layout.Boxes.Count + " boxes: worst " + box.ToString("g3"));
            Assert.LessOrEqual(rod, 2e-5, "rods");
            Assert.LessOrEqual(box, 2e-5, "boxes");
            // the counts the page's code gives: five poles and four gaps' links (6 each) a side, a banner's pole and crossbar, the palisade's canes and rails
            Assert.AreEqual(254, layout.Rods.Count);
            Assert.AreEqual(380, layout.Boxes.Count);
        }

        [Test]
        public void TheGoldenCatchesAWrongSeed()
        {
            // the palisade's seed (the page's 77, here 78) puts the canes elsewhere: the check has teeth
            CampsLayout wrong = CampsLayout.Of(G.halfX, G.halfZ, 78);
            WorstParts(wrong, out double rod, out double box);
            Assert.Greater(Math.Max(rod, box), 1e-3, "a mutated seed must fail the golden");
        }
    }
}
