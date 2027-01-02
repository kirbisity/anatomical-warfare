using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    /// <summary>The Korean town's story kit on The Last Night's ground (12-25): the whole file is drawn, whole and finite, whichever way north lies, within a budget.</summary>
    public sealed class GiwaPlaceTests
    {
        private static DataNode File([CallerFilePath] string here = null)
        {
            string unity = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..", "..", "..", "..", "..", ".."));
            string path = Path.Combine(unity, "Assets", "StreamingAssets", "Content", "stories", "lastnight", "place-ground.json");
            return Data.ParseJson(System.IO.File.ReadAllText(path), "place-ground.json");
        }

        private static TownMesh Built(Func<double, double> north)
        {
            var mesh = new TownMesh();
            GiwaPlace.Build(mesh, File(), north, GiwaPlace.Burnt(), -1);
            return mesh;
        }

        [Test]
        public void TheYardsHaveTroddenPathsAndTheWallsBannersAreDark()
        {
            // (from each gate and breach to the doors of its yard: trodden there, and clean snow beside it; nothing left behind for the town's battles)
            List<double[]> paths = GiwaPlace.Paths(File());
            Assert.That(paths.Count, Is.InRange(20, 120));
            foreach (double[] v in paths) Assert.That(Math.Sqrt((v[2] - v[0]) * (v[2] - v[0]) + (v[3] - v[1]) * (v[3] - v[1])), Is.InRange(1, 30), "a path from " + v[0] + ", " + v[1]);
            KoreaTown town = KoreaTown.For("pyongyangtown");
            double[] one = paths.OrderByDescending(v => (v[2] - v[0]) * (v[2] - v[0]) + (v[3] - v[1]) * (v[3] - v[1])).First();
            double mx = (one[0] + one[2]) / 2, mz = (one[1] + one[3]) / 2;
            double before = town.Trodden(mx - town.Shift, -mz);
            TownPlan.Settings.Paths = paths;
            try { Assert.That(town.Trodden(mx - town.Shift, -mz), Is.GreaterThan(Math.Max(0.6, before)), "trodden on the path"); }
            finally { TownPlan.Settings.Paths = null; }
            Assert.That(town.Trodden(mx - town.Shift, -mz), Is.EqualTo(before), "and as it was once the story is over");

            // (the banners: by day and in the siege's night the pale and the red cloth; after the fire none of either, dark cloth, and some of it burnt to a black hem)
            int Laid(List<TownPlan.Block> blocks, string surface) => blocks.Sum(b => b.Mesh.Parts.TryGetValue(surface, out TownMesh.Part part) ? part.Indices.Count : 0)
                + 12 * blocks.Sum(b => b.Mesh.Flags.Count(f => f.Field == surface));   // (a hung cloth as the two faces it was before it hung)
            List<TownPlan.Block> day = town.Build(new TownPlan.Settings { Full = 400, Middle = 400 }), night = town.Build(new TownPlan.Settings { Full = 400, Middle = 400, Sooted = true });
            Assert.That(Laid(day, "sailcloth"), Is.GreaterThan(0));
            Assert.That(Laid(day, "sootcloth"), Is.EqualTo(0));
            Assert.That(Laid(night, "sailcloth"), Is.EqualTo(0));
            Assert.That(Laid(night, "ordercloth"), Is.EqualTo(0));
            Assert.That(Laid(night, "sootcloth"), Is.InRange(1, Laid(day, "sailcloth") * 2));
            Assert.That(Laid(night, "sootred"), Is.GreaterThan(0));
        }

        [Test]
        public void TheWholeQuarterIsDrawnFiniteAndWithinItsBudget()
        {
            TownMesh mesh = Built(z => -z);
            foreach (KeyValuePair<string, TownMesh.Part> part in mesh.Parts)
                foreach (P3 p in part.Value.Positions)
                    Assert.That(double.IsFinite(p.X) && double.IsFinite(p.Y) && double.IsFinite(p.Z) && p.X > 0 && p.X < 100 && p.Z < 0 && p.Z > -135 && p.Y > -1.5 && p.Y < 12, part.Key + " at " + p.X + ", " + p.Y + ", " + p.Z);
            // (the quarter is one stretch of a town seen a house or two at a time: what it may cost in all)
            Assert.That(mesh.Triangles, Is.InRange(60000, 700000));
            foreach (string surface in new[] { "hanokwall", "giwa", "eavewood", "charred", "coldrubble", "greyplanks", "hanji", "onggi", GiwaPlace.Ash, GiwaPlace.Soot, GiwaPlace.Dying, "ember-a", "ember-b", "ember-c", GiwaPlace.Ice })
                Assert.That(mesh.Parts.ContainsKey(surface) && mesh.Parts[surface].Indices.Count > 0, surface + " is laid");
            Dump(mesh);
        }

        [Test]
        public void AMirroredNorthDrawsTheSamePlaceFacingOut()
        {
            foreach (Func<double, double> north in new Func<double, double>[] { z => z, z => -z })
            {
                TownMesh mesh = Built(north);
                foreach (KeyValuePair<string, TownMesh.Part> part in mesh.Parts)
                {
                    TownMesh.Part q = part.Value;
                    int against = 0;
                    for (int i = 0; i + 2 < q.Indices.Count; i += 3)
                    {
                        P3 a = q.Positions[q.Indices[i]], b = q.Positions[q.Indices[i + 1]], c = q.Positions[q.Indices[i + 2]];
                        P3 n = P3.Cross(b - a, c - a);
                        if (n.Length < 1e-12) continue;
                        if (P3.Dot(n, q.Normals[q.Indices[i]]) < 0) against++;
                    }
                    int all = q.Indices.Count / 3;
                    Assert.That(against, Is.LessThanOrEqualTo(all / 20), part.Key + ": " + against + " of " + all + " triangles wound against their own normals");
                }
            }
        }

        /// <summary>
        /// Seen in lastnight-5: a rafter of the slid roof drawn through the body of who crouches in its corner. Nothing is drawn in the room a man has there by the solids (the roof's slab
        /// is 2.05 up over x 22.4-23.5, z 24.9-26.6): from a hand over the floor he can be on, the veranda's 0.85, to under the slab.
        /// </summary>
        [Test]
        public void NothingIsDrawnThroughAManUnderTheSlidRoof()
        {
            TownMesh mesh = Built(z => -z);
            var through = new List<string>();
            foreach (KeyValuePair<string, TownMesh.Part> part in mesh.Parts)
                for (int i = 0; i + 2 < part.Value.Indices.Count; i += 3)
                {
                    P3 a = part.Value.Positions[part.Value.Indices[i]], b = part.Value.Positions[part.Value.Indices[i + 1]], c = part.Value.Positions[part.Value.Indices[i + 2]];
                    for (int u = 0; u <= 8; u++)
                        for (int v = 0; v <= 8 - u; v++)
                        {
                            P3 p = a + (b - a) * (u / 8.0) + (c - a) * (v / 8.0);
                            if (p.X < 22.45 || p.X > 23.4 || -p.Z < 25.45 || -p.Z > 26.5 || p.Y < 1.0 || p.Y > 2.0) continue;
                            through.Add(part.Key + " " + p.X.ToString("0.00") + "," + (-p.Z).ToString("0.00") + "/" + p.Y.ToString("0.00"));
                            u = 9; break;
                        }
                }
            Assert.That(through, Is.Empty, string.Join(" | ", through.Take(20)));
        }

        [Test]
        public void TheWallsALightIsToComeThroughHaveGaps()
        {
            // a plank wall's boards and a wattle's stakes are each their own box, apart: between two neighbours along the wall there is air
            const string text = @"{ ""ground"": [ { ""kind"": ""wall"", ""id"": ""h-store0-back-0"", ""at"": [5, 5], ""size"": [3, 0.2], ""yaw"": 0, ""bottom"": 0, ""top"": 3 },
                { ""kind"": ""wall"", ""id"": ""h-room1-front-0"", ""at"": [5, 9], ""size"": [3, 0.2], ""yaw"": 0, ""bottom"": 0.85, ""top"": 3, ""style"": ""paper"" } ] }";
            var mesh = new TownMesh();
            GiwaPlace.Build(mesh, Data.ParseJson(text, "gaps"), z => z, GiwaPlace.Burnt(), -1);
            var spans = new List<double[]>();
            TownMesh.Part planks = mesh.Parts["greyplanks"];
            for (int i = 0; i + 2 < planks.Indices.Count; i += 3)
            {
                double lo = double.MaxValue, hi = double.MinValue, y = 0;
                for (int k = 0; k < 3; k++) { P3 p = planks.Positions[planks.Indices[i + k]]; lo = Math.Min(lo, p.X); hi = Math.Max(hi, p.X); y += p.Y / 3; }
                if (y > 1 && y < 2 && hi - lo > 0.05) spans.Add(new[] { lo, hi });
            }
            spans.Sort((a, b) => a[0].CompareTo(b[0]));
            int gaps = 0; double reach = spans[0][1];
            foreach (double[] s in spans) { if (s[0] > reach + 0.02) gaps++; reach = Math.Max(reach, s[1]); }
            Assert.That(gaps, Is.GreaterThanOrEqualTo(2), "a 3 m plank wall has boards a finger apart");
            Assert.That(mesh.Parts["hanji"].Indices.Count / 6, Is.InRange(40, 2 * 21 * 14 - 20), "the paper is on in places and off in others");
        }

        [Test]
        public void CutByTheGroundTheQuarterKeepsEveryTriangle()
        {
            var mesh = new TownMesh();
            GiwaPlace.Build(mesh, File(), z => -z, GiwaPlace.Burnt(), 2);
            List<TownMesh> pieces = mesh.Cut(9);
            int triangles = 0;
            foreach (TownMesh piece in pieces)
            {
                triangles += piece.Triangles;
                foreach (TownMesh.Part part in piece.Parts.Values)
                {
                    double x0 = double.MaxValue, x1 = double.MinValue;
                    foreach (int i in part.Indices) { x0 = Math.Min(x0, part.Positions[i].X); x1 = Math.Max(x1, part.Positions[i].X); }
                    Assert.That(part.Indices.Count % 3, Is.EqualTo(0));
                    // (a piece is a square of the ground and what reaches out of it: no piece spans the quarter)
                    Assert.That(x1 - x0, Is.LessThan(60));
                }
            }
            Assert.That(triangles, Is.EqualTo(mesh.Triangles));
            Assert.That(pieces.Count, Is.GreaterThan(20));
        }

        [Test]
        public void TheTownLeavesTheStorysYardsToItAndKeepsTheRest()
        {
            KoreaTown town = KoreaTown.For("pyongyangtown");
            Func<TownSolid, bool> leave = GiwaPlace.Replaced(File());
            int left = 0, kept = 0;
            foreach (KoreaTown.Item item in town.Items) { if (item.First < 0) continue; if (leave(town.Solids[item.First])) left++; else kept++; }
            Assert.That(left, Is.GreaterThan(40), "the quarter's own houses, walls and jars are left to the story");
            Assert.That(kept, Is.GreaterThan(left), "the town round the quarter stands");
            int whole = town.Build(new KoreaTown.Settings { Lit = 0, Lanterns = false }).Sum(b => b.Mesh.Triangles), burnt = town.Build(new KoreaTown.Settings { Lit = 0, Lanterns = false, Leave = leave }).Sum(b => b.Mesh.Triangles);
            Assert.That(burnt, Is.LessThan(whole));
            // (the story's houses stand where the town's own stood: drawn with the town's shift and its plan's -z, the family's house is inside the yard the town left out)
            var houses = new TownMesh();
            GiwaPlace.Build(houses, Data.ParseJson(@"{ ""ground"": [ { ""kind"": ""slab"", ""id"": ""n1-room-floor"", ""at"": [21.85, 28.4], ""size"": [3.3, 3.6], ""yaw"": 0, ""bottom"": 0, ""top"": 0.85, ""style"": ""ondol"" } ] }", "one"), z => -z, GiwaPlace.Burnt(), -1, null, town.Shift);
            foreach (TownMesh.Part part in houses.Parts.Values) foreach (P3 p in part.Positions) { Assert.That(p.X, Is.InRange(20.19 - town.Shift, 23.51 - town.Shift)); Assert.That(p.Z, Is.InRange(-30.21, -26.59)); }
            // (the story's form of the detail range: the town in full round the whole walked quarter, where the battle has it in full round its own square only)
            double[] w = GiwaPlace.Walked(File());
            Assert.That(File()["plan"]["east"].Number(), Is.EqualTo(town.Shift), "the story's plan is the town's as the town fight draws it");
            Assert.That(File()["plan"]["second"].Text(), Is.EqualTo("south"));
            var story = new KoreaTown.Settings { Lit = 0, Lanterns = false, Leave = leave, Full = 14, Middle = 45, Shadows = 12, Walk = new[] { w[0] - town.Shift, w[1] - town.Shift, -w[3], -w[2] } };
            int walked = town.Build(story).Sum(b => b.Mesh.Triangles);
            Assert.That(w[0], Is.InRange(5, 20)); Assert.That(w[3], Is.InRange(115, 135));
            Assert.That(walked, Is.InRange(200000, 1100000));
            Assert.That(town.Build(new KoreaTown.Settings { Lit = 0, Lanterns = false }).Sum(b => b.Mesh.Triangles), Is.EqualTo(whole), "the battle's town is as it was after a story's");
            TestContext.WriteLine("the story's town " + walked + " triangles");
            TestContext.WriteLine("left " + left + " of " + (left + kept) + " things; town " + whole + " -> " + burnt + " triangles");
        }

        // GIWA_FILE=<place file> with GIWA_DUMP: any place file's mesh for a look outside Unity (no check: a tool).
        [Test]
        public void ALookAtAnyPlaceFile()
        {
            string from = Environment.GetEnvironmentVariable("GIWA_FILE");
            if (string.IsNullOrEmpty(from)) Assert.Ignore("no GIWA_FILE");
            var mesh = new TownMesh();
            GiwaPlace.Build(mesh, Data.ParseJson(System.IO.File.ReadAllText(from), from), z => -z, GiwaPlace.Burnt(), -1);
            Dump(mesh);
        }

        // GIWA_DUMP=<file>: the mesh as text for a look outside Unity (surface, then its vertices and triangles).
        private static void Dump(TownMesh mesh)
        {
            string to = Environment.GetEnvironmentVariable("GIWA_DUMP");
            if (string.IsNullOrEmpty(to)) return;
            var text = new StringBuilder();
            foreach (KeyValuePair<string, TownMesh.Part> part in mesh.Parts)
            {
                TownMesh.Part q = part.Value;
                text.Append("s ").Append(part.Key).Append(' ').Append(q.Positions.Count).Append(' ').Append(q.Indices.Count / 3).Append('\n');
                for (int i = 0; i < q.Positions.Count; i++)
                    text.Append(string.Format(CultureInfo.InvariantCulture, "{0:0.###} {1:0.###} {2:0.###} {3:0.##} {4:0.##} {5:0.##} {6:0.##}\n", q.Positions[i].X, q.Positions[i].Y, q.Positions[i].Z, q.Normals[i].X, q.Normals[i].Y, q.Normals[i].Z, q.Shade[i]));
                for (int i = 0; i + 2 < q.Indices.Count; i += 3) text.Append(q.Indices[i]).Append(' ').Append(q.Indices[i + 1]).Append(' ').Append(q.Indices[i + 2]).Append('\n');
            }
            System.IO.File.WriteAllText(to, text.ToString());
        }
    }
}
