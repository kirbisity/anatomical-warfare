// T0 (DESIGN-TERRAIN.md sections 2 and 5): the height field per place. Sampling against hand-computed values (cell corners, edges, centres, both sides
// of the diagonal), the .hland reader and writer byte for byte, the world as it was with PlaceLand null, and the sim's ground equal to the field
// with one given. New ground has no JS twin, so these are the mechanism's pins (D47); the opt-out is also held by every existing pin.
using System;
using System.Collections.Generic;
using System.IO;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class LandFieldTests
    {
        private static Func<string, string> ReadData => name => SimFiles.Read("Data", name);
        private static readonly Tables T = Tables.Load(ReadData);

        /// <summary>
        /// 2 x 2 cells of 2 m, minimum corner (-2, -2); a unit is 0.001 m (range 65.535) and zero is 1 m. Heights in metres (rows are z, columns x):
        /// z=-2: 0 1 2 / z=0: 0.5 2 3 / z=2: 1 2 4. The middle one (2) makes cell (0, 0) two different planes either side of its diagonal.
        /// </summary>
        private static LandField Small() => new LandField
        {
            Nu = 2, Nv = 2, Cell = 2, OriginX = -2, OriginZ = -2, Range = 65.535, Zero = 1,
            Samples = new ushort[] { 1000, 2000, 3000, 1500, 3000, 4000, 2000, 3000, 5000 },
        };

        [TestCase(-2, -2, 0.0, TestName = "corner (0,0)")]
        [TestCase(0, -2, 1.0, TestName = "corner (1,0)")]
        [TestCase(2, -2, 2.0, TestName = "corner (2,0)")]
        [TestCase(-2, 0, 0.5, TestName = "corner (0,1)")]
        [TestCase(0, 0, 2.0, TestName = "corner (1,1)")]
        [TestCase(2, 0, 3.0, TestName = "corner (2,1)")]
        [TestCase(-2, 2, 1.0, TestName = "corner (0,2)")]
        [TestCase(0, 2, 2.0, TestName = "corner (1,2)")]
        [TestCase(2, 2, 4.0, TestName = "corner (2,2)")]
        [TestCase(-1, -2, 0.5, TestName = "edge: half way along the south side of cell (0,0)")]
        [TestCase(-2, -1, 0.25, TestName = "edge: half way up the west side of cell (0,0)")]
        [TestCase(1, 2, 3.0, TestName = "edge: half way along the far side of cell (1,1)")]
        [TestCase(1, 1, 3.0, TestName = "centre of cell (1,1): on its diagonal")]
        [TestCase(1, -1, 2.0, TestName = "centre of cell (1,0): on its diagonal")]
        [TestCase(-1, 1, 1.25, TestName = "centre of cell (0,1): 0.5 + 0.5 x 1.5 + 0.5 x 0 (h00 0.5, h10 2, h11 2)")]
        [TestCase(-1.5, -0.5, 0.75, TestName = "cell (0,0), a=0.25 b=0.75: the upper triangle, 1.5a+0.5b")]
        [TestCase(-0.5, -1.5, 1.0, TestName = "cell (0,0), a=0.75 b=0.25: the lower triangle, a+b")]
        [TestCase(5, 0, 0.0, TestName = "outside the box: 0 (ReliefAt's)")]
        [TestCase(0, -2.001, 0.0, TestName = "just outside the box: 0")]
        public void SamplingIsTheHandComputedHeight(double x, double z, double want)
        {
            Assert.That(Small().Sample(x, z), Is.EqualTo(want).Within(1e-12));
        }

        [Test]
        public void TheHeightsAreTheSamplesTimesTheStepLessZero_Exactly()
        {
            LandField land = Small();
            double[] heights = land.Heights();
            for (int k = 0; k < heights.Length; k++) Assert.That(heights[k], Is.EqualTo(land.Samples[k] * (65.535 / 65535.0) - 1.0), "sample " + k);
            Assert.That(land.HeightAt(1, 1), Is.EqualTo(heights[4]));
        }

        [Test]
        public void TheGroundIsTheFieldAboutItsCentre()
        {
            Ground ground = Small().ToGround();
            Assert.That(ground.At, Is.EqualTo(new[] { 0.0, 0.0 }));
            Assert.That(ground.Size, Is.EqualTo(new[] { 4.0, 4.0 }));
            Assert.That(ground.Cells, Is.EqualTo(new double[] { 2, 2 }));
            Assert.That(ground.Heights, Is.EqualTo(Small().Heights()));
        }

        private static LandField Noise(int nu, int nv, int seed)
        {
            var rng = new System.Random(seed);
            var samples = new ushort[(nu + 1) * (nv + 1)];
            for (int k = 0; k < samples.Length; k++) samples[k] = (ushort)rng.Next(0, 65536);
            return new LandField { Nu = nu, Nv = nv, Cell = 1.5, OriginX = -7.25, OriginZ = -3.5, Range = 41.2, Zero = 19.875, Samples = samples };
        }

        [TestCase(1, 1, 1)]
        [TestCase(7, 5, 2)]
        [TestCase(64, 48, 3)]
        public void TheFileRoundTripsByteForByte(int nu, int nv, int seed)
        {
            LandField land = Noise(nu, nv, seed);
            byte[] bytes = land.Write();
            Assert.That(bytes.Length, Is.EqualTo(LandField.HeaderBytes + 2 * (nu + 1) * (nv + 1)));
            LandField back = LandField.Read(bytes);
            Assert.That(back.Nu, Is.EqualTo(nu));
            Assert.That(back.Nv, Is.EqualTo(nv));
            Assert.That(back.Cell, Is.EqualTo(land.Cell));
            Assert.That(back.OriginX, Is.EqualTo(land.OriginX));
            Assert.That(back.OriginZ, Is.EqualTo(land.OriginZ));
            Assert.That(back.Range, Is.EqualTo(land.Range));
            Assert.That(back.Zero, Is.EqualTo(land.Zero));
            Assert.That(back.Samples, Is.EqualTo(land.Samples));
            Assert.That(back.Write(), Is.EqualTo(bytes));
        }

        [Test]
        public void TheFileLayoutIsTheDocumentedOne()
        {
            byte[] bytes = Small().Write();
            Assert.That(System.Text.Encoding.ASCII.GetString(bytes, 0, 4), Is.EqualTo("HLND"));
            Assert.That(BitConverter.ToUInt32(bytes, 4), Is.EqualTo(1u));
            Assert.That(BitConverter.ToUInt32(bytes, 8), Is.EqualTo(2u));
            Assert.That(BitConverter.ToUInt32(bytes, 12), Is.EqualTo(2u));
            Assert.That(BitConverter.ToDouble(bytes, 16), Is.EqualTo(2.0));
            Assert.That(BitConverter.ToDouble(bytes, 24), Is.EqualTo(-2.0));
            Assert.That(BitConverter.ToDouble(bytes, 32), Is.EqualTo(-2.0));
            Assert.That(BitConverter.ToDouble(bytes, 40), Is.EqualTo(65.535));
            Assert.That(BitConverter.ToDouble(bytes, 48), Is.EqualTo(1.0));
            // Little-endian ushorts from byte 56, row-major: the sample at (1, 1) is the fifth.
            Assert.That(BitConverter.ToUInt16(bytes, 56 + 2 * 4), Is.EqualTo((ushort)3000));
            Assert.That(bytes[56], Is.EqualTo((byte)(1000 & 255)));
            Assert.That(bytes[57], Is.EqualTo((byte)(1000 >> 8)));
        }

        [Test]
        public void AFileThatIsNotWholeIsRefused()
        {
            byte[] bytes = Small().Write();
            Assert.Throws<InvalidDataException>(() => LandField.Read(new byte[10]));
            Assert.Throws<InvalidDataException>(() => LandField.Read(Cut(bytes)));
            byte[] magic = (byte[])bytes.Clone();
            magic[0] = (byte)'X';
            Assert.Throws<InvalidDataException>(() => LandField.Read(magic));
            byte[] version = (byte[])bytes.Clone();
            version[4] = 2;
            Assert.Throws<InvalidDataException>(() => LandField.Read(version));
        }

        private static byte[] Cut(byte[] bytes) { var shorter = new byte[bytes.Length - 1]; Array.Copy(bytes, shorter, shorter.Length); return shorter; }

        // ---- the seam: Worlds.ArenaOnItsGround ----------------------------------------------------------------------------------------------

        private static World Make(string place, Arena arena, Func<string, LandField> land, MemoTables memo)
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = Man(), Corner = "red" },
                new WorldEntry { Inputs = Man(), Corner = "blue" },
            };
            return Engine.Sim.CreateWorld(T, entries, new WorldOptions
            {
                Seed = 1, KitLevel = _ => 0, Place = place, Arena = arena, Memo = memo,
                PlaceLie = PlaceLieTables.Load().Of, PlaceLand = land,
            });
        }

        private static BodyInputs Man() =>
            BodyInputsClone.Of(BodyInputs.JsLiteral(("sex", "male"), ("heightCm", 182.0), ("frame", "medium"), ("age", 24.0), ("exercise", 0.9), ("bodyFat", 0.1), ("style", "boxing")));

        private static void SameBits(double[] a, double[] b)
        {
            Assert.That(b.Length, Is.EqualTo(a.Length));
            for (int k = 0; k < a.Length; k++) Assert.That(BitConverter.DoubleToInt64Bits(b[k]), Is.EqualTo(BitConverter.DoubleToInt64Bits(a[k])), "height " + k);
        }

        [Test]
        public void WithPlaceLandNull_TheWorldsGroundIsTheLiesAsItWas_BitForBit()
        {
            var arena = new Arena { HalfX = 45, HalfZ = 30 };
            Ground lie = EnvLie.Of(T, PlaceLieTables.Load().Of("field"), arena);
            Assert.That(lie, Is.Not.Null, "(the field's lie has near rolls: it is not flat)");
            World none = Make("field", new Arena { HalfX = 45, HalfZ = 30 }, null, new MemoTables());
            World nobody = Make("field", new Arena { HalfX = 45, HalfZ = 30 }, place => null, new MemoTables());
            foreach (World world in new[] { none, nobody })
            {
                Ground got = world.Arena.Works.Ground[0];
                Assert.That(world.Arena.Works.Ground.Count, Is.EqualTo(1));
                SameBits(lie.Heights, got.Heights);
                Assert.That(got.Size, Is.EqualTo(lie.Size));
                Assert.That(got.Cells, Is.EqualTo(lie.Cells));
                Assert.That(got.At, Is.EqualTo(lie.At));
            }
        }

        [Test]
        public void WithAField_TheSimsGroundIsTheField()
        {
            LandField land = Noise(60, 40, 9);
            land.OriginX = -30; land.OriginZ = -20; land.Cell = 1; land.Range = 6; land.Zero = 3;
            var memo = new MemoTables();
            World world = Make("field", new Arena { HalfX = 25, HalfZ = 15 }, place => place == "field" ? land : null, memo);
            Ground ground = world.Arena.Works.Ground[0];
            Assert.That(world.Arena.Works.Ground.Count, Is.EqualTo(1));
            SameBits(land.Heights(), ground.Heights);
            GridWorks works = FieldWorks.WorksOf(memo, world.Arena);
            var rng = new System.Random(4);
            for (int n = 0; n < 500; n++)
            {
                double x = -25 + rng.NextDouble() * 50;
                double z = -15 + rng.NextDouble() * 30;
                Assert.That(FieldWorks.ReliefAt(works, x, z), Is.EqualTo(land.Sample(x, z)), "(" + x + ", " + z + ")");
            }
            // Corner samples, to the metre.
            Assert.That(FieldWorks.ReliefAt(works, -30, -20), Is.EqualTo(land.HeightAt(0, 0)));
            Assert.That(FieldWorks.ReliefAt(works, 30, 20), Is.EqualTo(land.HeightAt(60, 40)));
            Assert.That(FieldWorks.ReliefAt(works, 3, 2), Is.EqualTo(land.HeightAt(33, 22)));
        }

        [Test]
        public void AFieldThatDoesNotHoldTheFloorIsRefused()
        {
            LandField land = Small();
            Assert.Throws<ArgumentException>(() => Make("field", new Arena { HalfX = 45, HalfZ = 30 }, place => land, new MemoTables()));
        }

        [Test]
        public void ThePlaceLandTable_HasNoRowForAPlaceThatHasNone()
        {
            var table = new PlaceLandTables(file => throw new InvalidOperationException("read " + file));
            Assert.That(table.Of("sengoku"), Is.Null);
            Assert.That(table.Has("sengoku"), Is.False);
        }
    }
}
