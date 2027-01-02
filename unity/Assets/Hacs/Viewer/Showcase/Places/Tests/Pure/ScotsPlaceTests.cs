using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    /// <summary>The Scottish masonry kit on Dunnottar's top of the rock (12-25): the whole file is drawn, whole and finite, whichever way north lies.</summary>
    public sealed class ScotsPlaceTests
    {
        private static DataNode File([CallerFilePath] string here = null)
        {
            string unity = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..", "..", "..", "..", "..", ".."));
            string path = Path.Combine(unity, "Assets", "StreamingAssets", "Content", "stories", "dunnottar", "place-top.json");
            return Data.ParseJson(System.IO.File.ReadAllText(path), "place-top.json");
        }

        private static TownMesh Built(Func<double, double> north)
        {
            var mesh = new TownMesh();
            ScotsPlace.Build(mesh, File(), north, new ScotsStyle { Mass = true }, -16);   // (as the story draws it: the living rock is ScotsCrag)
            return mesh;
        }

        [Test]
        public void TheWholePlaceIsDrawnFiniteAndWithinItsVertices()
        {
            TownMesh mesh = Built(z => z);
            foreach (KeyValuePair<string, TownMesh.Part> part in mesh.Parts)
                foreach (P3 p in part.Value.Positions)
                    Assert.That(double.IsFinite(p.X) && double.IsFinite(p.Y) && double.IsFinite(p.Z) && Math.Abs(p.X) < 400 && Math.Abs(p.Z) < 400 && p.Y > -17 && p.Y < 80, part.Key + " at " + p.X + ", " + p.Y + ", " + p.Z);
            Assert.That(mesh.Vertices, Is.InRange(20000, 180000));
            foreach (string surface in new[] { "dun-rock", "dun-turf", "dun-wall", "dun-dressed", "dun-brick", "dun-flags", "dun-slate", "darkwood", "dun-soil" })
                Assert.That(mesh.Parts.ContainsKey(surface) && mesh.Parts[surface].Indices.Count > 0, surface + " is laid");
            Dump(mesh);
        }

        [Test]
        public void AMirroredNorthDrawsTheSamePlaceFacingOut()
        {
            // (the story's space may lie either way; every face must look out of its solid in both: the sum of each part's face normals against its
            // vertex normals says whether the winding went with the facing)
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
                    // (the coastal fort's ledges give their undercut sides a normal turned down for the light, and a flat lump's rim is smoothed past
                    // its faces: a few of those lie against their winding. A mirrored part would have every triangle against)
                    int all = q.Indices.Count / 3;
                    Assert.That(against, Is.LessThanOrEqualTo(part.Key == "dun-rock" ? all / 10 : all / 50), part.Key + ": " + against + " of " + all + " triangles wound against their own normals");
                }
            }
        }

        [Test]
        public void TheHillsDressIsWholeEitherWayNorth()
        {
            const string text = @"{ ""ground"": [ { ""kind"": ""slab"", ""at"": [0, 0], ""size"": [60, 40], ""top"": 48, ""bottom"": 0, ""id"": ""hill"", ""stone"": ""turf"" } ], ""dress"": [
                { ""kind"": ""tussocks"", ""at"": [0, 0], ""size"": [60, 40], ""y"": 48, ""points"": [[-30, 0], [30, 0]], ""width"": 1.5 },
                { ""kind"": ""gorse"", ""at"": [10, 12], ""size"": [6, 4], ""y"": 48 },
                { ""kind"": ""bank"", ""points"": [[-20, -10], [-8, -12], [2, -9]], ""width"": 2.2, ""high"": 1.1, ""stone"": ""earth"" },
                { ""kind"": ""gabions"", ""points"": [[-20, -8.6], [-8, -10.6]], ""y"": 48 },
                { ""kind"": ""tent"", ""at"": [-14, 10], ""size"": [3, 2.4], ""y"": 48, ""high"": 1.9 },
                { ""kind"": ""tent"", ""at"": [-8, 12], ""size"": [2.4, 3], ""y"": 48, ""axis"": ""z"" },
                { ""kind"": ""deadfire"", ""at"": [-11, 6], ""y"": 48 },
                { ""kind"": ""moor"", ""at"": [0, 0], ""size"": [60, 40], ""y"": 48, ""points"": [[-30, 0], [0, 1], [30, 0]], ""width"": 1.5 },
                { ""kind"": ""campfire"", ""at"": [-4, 6], ""y"": 48, ""lit"": 1 },
                { ""kind"": ""path"", ""points"": [[-30, 0], [0, 1], [30, 0]], ""width"": 1.5 },
                { ""kind"": ""rockface"", ""points"": [[-30, -20], [-10, -20]], ""y"": [40, 48] },
                { ""kind"": ""rockwrap"", ""at"": [0, 0], ""size"": [60, 40], ""y"": [40, 48], ""sides"": ""ws"", ""out"": 0.3 },
                { ""kind"": ""rockwrap"", ""at"": [0, 0], ""size"": [60, 40], ""y"": [44, 48], ""stone"": ""turf"" },
                { ""kind"": ""scarp"", ""points"": [[-30, -20], [30, -20]], ""y"": [48, 30], ""eave"": 2, ""out"": 20 } ] }";
            DataNode file = Data.ParseJson(text, "hill");
            foreach (double sign in new[] { 1.0, -1.0 })
            {
                var mesh = new TownMesh();
                ScotsPlace.Build(mesh, file, z => sign * z, new ScotsStyle(), -8);
                foreach (string surface in new[] { "dun-turf", "dun-gorse", "dun-puddle", "dun-ember", "dun-rock", "dun-soil", "dun-wicker", "dun-canvas", "charred" }) Assert.That(mesh.Parts.ContainsKey(surface), surface + " laid");
                foreach (KeyValuePair<string, TownMesh.Part> part in mesh.Parts)
                {
                    TownMesh.Part q = part.Value;
                    int against = 0;
                    for (int i = 0; i + 2 < q.Indices.Count; i += 3)
                    {
                        P3 a = q.Positions[q.Indices[i]], b = q.Positions[q.Indices[i + 1]], c = q.Positions[q.Indices[i + 2]];
                        Assert.That(double.IsNaN(a.X + a.Y + a.Z + b.X + c.X) , Is.False, part.Key);
                        P3 n = P3.Cross(b - a, c - a);
                        if (n.Length < 1e-12) continue;
                        if (P3.Dot(n, q.Normals[q.Indices[i]]) < 0) against++;
                    }
                    Assert.That(against, Is.LessThanOrEqualTo(q.Indices.Count / 3 / 20), part.Key + " wound against its normals, north " + sign);
                }
            }
        }

        [Test]
        public void AMoorsPlantsKeepOffTheWayAndCrowdBesideIt()
        {
            const string text = @"{ ""ground"": [], ""dress"": [
                { ""kind"": ""moor"", ""at"": [0, 0], ""size"": [80, 60], ""y"": 48, ""points"": [[-40, 0], [40, 0]], ""width"": 1.5 } ] }";
            List<ScotsPlant> plants = ScotsPlace.Plants(Data.ParseJson(text, "moor"));
            int beside = 0, open = 0;
            foreach (ScotsPlant p in plants)
            {
                Assert.That(Math.Abs(p.Z), Is.GreaterThan(1.5), "a plant on the trodden way");
                Assert.That(p.X, Is.InRange(-40.0, 40.0));
                Assert.That(p.Z, Is.InRange(-30.0, 30.0));
                Assert.That(p.Y, Is.InRange(47.97, 48.11), "a plant off the heaved ground");
                if (Math.Abs(p.Z) < 5.5) beside++; else if (Math.Abs(p.Z) > 8 && Math.Abs(p.Z) < 22 && Math.Abs(p.X) < 32) open++;
            }
            // a strip 4 m wide either side against open ground 14 m wide either side: per square metre the strip holds over twice as many
            Assert.That(beside / (80.0 * 8), Is.GreaterThan(2 * open / (64.0 * 28)), beside + " beside the way, " + open + " in the open");
            Assert.That(plants.Count, Is.InRange(1000, 6000));
            Assert.That(ScotsPlace.Plants(Data.ParseJson(text, "moor")).Count, Is.EqualTo(plants.Count));
        }

        [Test]
        public void TheLivingRockStaysWithinAHandAndAHalfOfItsSolids()
        {
            // two tops, a step of six metres between them, the sea beyond
            const string text = @"{ ""ground"": [
                { ""kind"": ""slab"", ""at"": [0, 0], ""size"": [20, 12], ""top"": 18, ""bottom"": 0, ""id"": ""low"", ""stone"": ""crag"" },
                { ""kind"": ""slab"", ""at"": [16, 0], ""size"": [12, 12], ""top"": 24, ""bottom"": 0, ""id"": ""high"", ""stone"": ""crag"" } ] }";
            foreach (bool turned in new[] { false, true })
            {
                var mesh = new TownMesh();
                ScotsPlace.Build(mesh, Data.ParseJson(text, "crag"), z => turned ? -z : z, new ScotsStyle(), -8);
                int points = 0;
                foreach (KeyValuePair<string, TownMesh.Part> part in mesh.Parts)
                    foreach (P3 p in part.Value.Positions)
                    {
                        points++;
                        double x = p.X, z = turned ? -p.Z : p.Z, y = p.Y;
                        // how far the point is from the nearer solid's skin (outside it: its distance; inside: its depth)
                        double best = double.MaxValue;
                        foreach (double[] b in new[] { new double[] { -10, 10, -6, 6, 18 }, new double[] { 10, 22, -6, 6, 24 } })
                        {
                            double dx = Math.Max(Math.Max(b[0] - x, x - b[1]), 0), dz = Math.Max(Math.Max(b[2] - z, z - b[3]), 0), dy = Math.Max(y - b[4], 0);
                            double outside = Math.Sqrt(dx * dx + dz * dz + dy * dy);
                            double inside = Math.Min(Math.Min(Math.Min(x - b[0], b[1] - x), Math.Min(z - b[2], b[3] - z)), b[4] - y);
                            best = Math.Min(best, outside > 0 ? outside : Math.Max(0, inside));
                        }
                        // (over a man's head a face may stand out to 0.55 m: from 2.3 m over the lower top, on the step between the two)
                        // or on a side that falls to the sea, whose face is drawn for its top three metres, from 2.3 m up that)
                        bool overhead = (y >= 18 + 2.3 && y <= 24) || (y >= 15 + 2.3 && y <= 18);
                        Assert.That(best, Is.LessThanOrEqualTo((overhead ? 0.6 : 0.2) + 1e-6), "a point of the crag " + best.ToString("0.00") + " m off the solids at " + x.ToString("0.0") + ", " + y.ToString("0.0") + ", " + z.ToString("0.0"));
                    }
                Assert.That(points, Is.GreaterThan(1000));
            }
        }

        // SCOTS_FILE=<place file> with SCOTS_DUMP: any place file's mesh for a look outside Unity (no check: a tool).
        [Test]
        public void ALookAtAnyPlaceFile()
        {
            string from = Environment.GetEnvironmentVariable("SCOTS_FILE");
            if (string.IsNullOrEmpty(from)) Assert.Ignore("no SCOTS_FILE");
            var mesh = new TownMesh();
            ScotsPlace.Build(mesh, Data.ParseJson(System.IO.File.ReadAllText(from), from), z => z, new ScotsStyle(), -8);
            Dump(mesh);
        }

        // SCOTS_DUMP=<file>: the mesh as text for a look outside Unity (surface, then its triangles' corners and shades).
        private static void Dump(TownMesh mesh)
        {
            string to = Environment.GetEnvironmentVariable("SCOTS_DUMP");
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
