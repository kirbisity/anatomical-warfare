// T2: the generated field of the proof place (Tools~/gen-land.mjs, Tools~/land/agincourt.json -> Core/Content/Land/agincourt.hland). What the
// generator promises is read back here from the checked-in file by C# alone: the file is whole and round-trips, its sidecar hash is its own, the
// floor lies inside it with the zone's mean at 0, the outer ring meets the flat beyond, the fought rectangle's grades are inside the validated
// envelope (median <= 5%, p95 <= 15%, max <= 30%: DESIGN-TERRAIN section 4), the ground falls to the north, and the sim stands on it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class LandAgincourtTests
    {
        private static string LandDir => Path.Combine(SimFiles.Root, "Core", "Content", "Land");
        private static readonly PlaceLandTables Table = new PlaceLandTables(file => File.ReadAllBytes(Path.Combine(LandDir, file)));
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static LandField Land() => Table.Of("agincourt");
        private static PlaceLandRow Row() => PlaceLandTables.RowOf("agincourt");

        /// <summary>The first "key": value after the start of <paramref name="json"/> (the sidecar is written by gen-land.mjs, one key a line).</summary>
        private static string Value(string json, string key) => Regex.Match(json, "\"" + key + "\": \"?([^\",\n]+)").Groups[1].Value;

        private static double Number(string json, string key) => double.Parse(Value(json, key), System.Globalization.CultureInfo.InvariantCulture);

        [Test]
        public void TheFileIsWholeAndRoundTripsByteForByte()
        {
            byte[] bytes = File.ReadAllBytes(Path.Combine(LandDir, Row().File));
            LandField land = LandField.Read(bytes);
            Assert.That(land.Write(), Is.EqualTo(bytes));
            Assert.That(land.Nu, Is.EqualTo(512));
            Assert.That(land.Nv, Is.EqualTo(512));
            Assert.That(land.Cell, Is.EqualTo(1.0));
            Assert.That(Land(), Is.SameAs(Land()), "one object a place");
        }

        [Test]
        public void TheSidecarsHashIsTheFilesOwn()
        {
            byte[] bytes = File.ReadAllBytes(Path.Combine(LandDir, Row().File));
            string side = File.ReadAllText(Path.Combine(LandDir, Row().File + ".json"));
            string sha;
            using (SHA256 hash = SHA256.Create()) sha = BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
            Assert.That(Value(side, "sha256"), Is.EqualTo(sha));
            Assert.That(double.Parse(Value(side, "bytes"), System.Globalization.CultureInfo.InvariantCulture), Is.EqualTo(bytes.Length));
        }

        [Test]
        public void TheFloorLiesInsideTheFieldWithItsMarginAndTheZonesMeanIsZero()
        {
            LandField land = Land();
            PlaceLandRow row = Row();
            Assert.That(land.Covers(row.HalfX, row.HalfZ, 2), Is.True);
            double sum = 0;
            int n = 0;
            for (int j = 0; j <= land.Nv; j++)
                for (int i = 0; i <= land.Nu; i++)
                {
                    double x = land.OriginX + i * land.Cell, z = land.OriginZ + j * land.Cell;
                    if (Math.Abs(x) <= row.HalfX && Math.Abs(z) <= row.HalfZ) { sum += land.HeightAt(i, j); n++; }
                }
            Assert.That(n, Is.EqualTo(201 * 121));
            Assert.That(Math.Abs(sum / n), Is.LessThan(0.001), "the zone's mean height, metres");
        }

        [Test]
        public void TheOuterRingMeetsTheFlatBeyondIt()
        {
            LandField land = Land();
            double worst = 0;
            for (int k = 0; k <= land.Nu; k++) worst = Math.Max(worst, Math.Max(Math.Abs(land.HeightAt(k, 0)), Math.Abs(land.HeightAt(k, land.Nv))));
            for (int k = 0; k <= land.Nv; k++) worst = Math.Max(worst, Math.Max(Math.Abs(land.HeightAt(0, k)), Math.Abs(land.HeightAt(land.Nu, k))));
            Assert.That(worst, Is.LessThan(0.005), "metres: the step to ReliefAt's 0 outside the box");
        }

        [Test]
        public void TheFoughtGroundsGradesAreInsideTheValidatedEnvelope_AndTheSidecarsAreTheTestsOwn()
        {
            LandField land = Land();
            PlaceLandRow row = Row();
            var grades = new List<double>();
            for (int j = 0; j < land.Nv; j++)
                for (int i = 0; i < land.Nu; i++)
                {
                    double cx = land.OriginX + (i + 0.5) * land.Cell, cz = land.OriginZ + (j + 0.5) * land.Cell;
                    if (Math.Abs(cx) > row.HalfX || Math.Abs(cz) > row.HalfZ) continue;
                    double h00 = land.HeightAt(i, j), h10 = land.HeightAt(i + 1, j), h01 = land.HeightAt(i, j + 1), h11 = land.HeightAt(i + 1, j + 1);
                    double lower = Math.Sqrt((h10 - h00) * (h10 - h00) + (h11 - h10) * (h11 - h10)) / land.Cell;
                    double upper = Math.Sqrt((h11 - h01) * (h11 - h01) + (h01 - h00) * (h01 - h00)) / land.Cell;
                    grades.Add(Math.Max(lower, upper));
                }
            grades.Sort();
            double p50 = grades[grades.Count / 2], p95 = grades[(int)(grades.Count * 0.95)], max = grades[grades.Count - 1];
            Assert.That(p50, Is.LessThanOrEqualTo(0.05), "median");
            Assert.That(p95, Is.LessThanOrEqualTo(0.15), "p95");
            Assert.That(max, Is.LessThanOrEqualTo(0.30), "max");
            string fought = File.ReadAllText(Path.Combine(LandDir, Row().File + ".json"));
            fought = fought.Substring(fought.IndexOf("\"fought\"", StringComparison.Ordinal));
            Assert.That(Number(fought, "max"), Is.EqualTo(max).Within(1e-5));
            Assert.That(Number(fought, "p95"), Is.EqualTo(p95).Within(1e-5));
            Assert.That(Number(fought, "cells"), Is.EqualTo(grades.Count));
        }

        [Test]
        public void TheGroundFallsToTheNorth_AndIsNotFlat()
        {
            LandField land = Land();
            double north = 0, south = 0, rough = 0;
            int n = 0;
            for (double x = -90; x <= 90; x += 2)
                for (double z = 20; z <= 55; z += 1)
                {
                    south += land.Sample(x, z);
                    north += land.Sample(x, -z);
                    n++;
                }
            Assert.That((south - north) / n, Is.GreaterThan(0.5), "metres lower to the north (-z) than to the south, across the floor");
            for (double x = -90; x <= 90; x += 3) rough = Math.Max(rough, Math.Abs(land.Sample(x, 10.5) - land.Sample(x, 7.5)));
            Assert.That(rough, Is.GreaterThan(0.01), "the plough's rigs and furrows: not a plane");
        }

        [Test]
        public void TheFloorIsStillTheWebs_TheEnlargementIsTheTablesUntilT4OptsIn()
        {
            // The sim's arena of agincourt is PLACE_ARENAS' (50 x 11.5); the land row is the intended 100 x 60 and the seam does not enforce it.
            var arenas = new PlaceArenas(ArenaSizeTables.Load(name => SimFiles.Read("Data", name)));
            Arena web = arenas.Of("agincourt");
            Assert.That(web.HalfX, Is.EqualTo(50.0));
            Assert.That(web.HalfZ, Is.EqualTo(11.5));
            Assert.That(Row().HalfX, Is.EqualTo(100.0));
            Assert.That(Row().HalfZ, Is.EqualTo(60.0));
            // With PlaceLand null the world's arena is that 50 one (and keeps the lie's route: agincourt has no near layer, so no ground).
            BodyInputs man = BodyInputsClone.Of(BodyInputs.JsLiteral(("sex", "male"), ("heightCm", 182.0), ("frame", "medium"), ("age", 24.0), ("exercise", 0.9), ("bodyFat", 0.1), ("style", "boxing")));
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(man), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(man), Corner = "blue" },
            };
            World world = Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = 1, KitLevel = _ => 0, Place = "agincourt", Arena = web, PlaceLie = PlaceLieTables.Load().Of });
            Assert.That(world.Arena.HalfX, Is.EqualTo(50.0));
            Assert.That(world.Arena.HalfZ, Is.EqualTo(11.5));
            // The web's floor lies inside the land: opting in at 50 x 11.5 would work, at 100 x 60 too.
            Assert.That(Land().Covers(web.HalfX, web.HalfZ, 2), Is.True);
        }

        [Test]
        public void TheSimStandsOnIt()
        {
            LandField land = Land();
            PlaceLandRow row = Row();
            var memo = new MemoTables();
            BodyInputs man = BodyInputsClone.Of(BodyInputs.JsLiteral(("sex", "male"), ("heightCm", 182.0), ("frame", "medium"), ("age", 24.0), ("exercise", 0.9), ("bodyFat", 0.1), ("style", "boxing")));
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(man), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(man), Corner = "blue" },
            };
            World world = Engine.Sim.CreateWorld(T, entries, new WorldOptions
            {
                Seed = 1, KitLevel = _ => 0, Place = "agincourt", Memo = memo, Arena = new Arena { HalfX = row.HalfX, HalfZ = row.HalfZ },
                PlaceLie = _ => null, PlaceLand = Table.Of,
            });
            GridWorks works = FieldWorks.WorksOf(memo, world.Arena);
            var rng = new System.Random(12);
            for (int k = 0; k < 400; k++)
            {
                double x = (rng.NextDouble() * 2 - 1) * row.HalfX, z = (rng.NextDouble() * 2 - 1) * row.HalfZ;
                Assert.That(FieldWorks.ReliefAt(works, x, z), Is.EqualTo(land.Sample(x, z)), "(" + x + ", " + z + ")");
            }
        }
    }
}
