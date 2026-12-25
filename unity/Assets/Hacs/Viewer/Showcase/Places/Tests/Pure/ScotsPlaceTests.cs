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
            ScotsPlace.Build(mesh, File(), north, new ScotsStyle(), -16);
            return mesh;
        }

        [Test]
        public void TheWholePlaceIsDrawnFiniteAndWithinItsVertices()
        {
            TownMesh mesh = Built(z => z);
            foreach (KeyValuePair<string, TownMesh.Part> part in mesh.Parts)
                foreach (P3 p in part.Value.Positions)
                    Assert.That(double.IsFinite(p.X) && double.IsFinite(p.Y) && double.IsFinite(p.Z) && Math.Abs(p.X) < 400 && Math.Abs(p.Z) < 400 && p.Y > -17 && p.Y < 80, part.Key + " at " + p.X + ", " + p.Y + ", " + p.Z);
            Assert.That(mesh.Vertices, Is.InRange(20000, 150000));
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
