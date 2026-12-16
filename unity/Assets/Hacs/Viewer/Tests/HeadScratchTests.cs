using System.Collections.Generic;
using System.IO;
using Hacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// (w4r, the photo heads' garbage) A head built in a scratch another head was built in first is the same head, to the last bit, as one built in
    /// new arrays: every array taken from a scratch is written whole (or cleared) before it is read. Photo heads (the scratch's own arrays too) and
    /// painted ones (this thread's in-between arrays), each built after a different head.
    /// </summary>
    public class HeadScratchTests
    {
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        private static void Same(HeadGeometry fresh, HeadGeometry reused, string what)
        {
            CollectionAssert.AreEqual(fresh.Positions, reused.Positions, what + ": positions");
            CollectionAssert.AreEqual(fresh.Normals, reused.Normals, what + ": normals");
            CollectionAssert.AreEqual(fresh.Tangents, reused.Tangents, what + ": tangents");
            CollectionAssert.AreEqual(fresh.Uvs, reused.Uvs, what + ": uvs");
            CollectionAssert.AreEqual(fresh.Colours, reused.Colours, what + ": colours");
            CollectionAssert.AreEqual(fresh.Near, reused.Near, what + ": near triangles");
            CollectionAssert.AreEqual(fresh.Far, reused.Far, what + ": far triangles");
            CollectionAssert.AreEqual(fresh.Ears, reused.Ears, what + ": ears");
            CollectionAssert.AreEqual(fresh.Skull.Unit, reused.Skull.Unit, what + ": the unit lattice");
            CollectionAssert.AreEqual(fresh.Skull.SkirtShares, reused.Skull.SkirtShares, what + ": the skirt's shares");
            CollectionAssert.AreEqual(fresh.Skull.SkirtNeckNormals, reused.Skull.SkirtNeckNormals, what + ": the skirt's neck normals");
            Assert.AreEqual(fresh.Skull.EarZ, reused.Skull.EarZ, what + ": the ears' place");
        }

        [Test]
        public void AHeadBuiltInAUsedScratchIsTheSameAsOneBuiltNew()
        {
            RecordedJsFrames source = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "sarhu60.bytes"));
            FaceData data = FaceData.Shared();
            Assert.IsNotNull(data, "the face data");
            var casts = new List<FighterInfo>();
            for (int i = 0; i < source.FighterCount && casts.Count < 4; i++)
            {
                FighterInfo info = source.Fighter(i);
                if (info.Body?.Face?.Cast != null) casts.Add(info);
            }
            Assert.GreaterOrEqual(casts.Count, 3, "casts in sarhu60");
            HeadGeometry Fresh(FighterInfo of, bool painted) =>
                HeadGeometries.Build(data, of.Body.Face, of.Body.Has(BodyRecord.Female), of.Body.Lengths[BodyRecord.HeadRadius], painted, drawn: true, scratch: new HeadLattice.Scratch());
            HeadGeometry Reused(FighterInfo of, bool painted, HeadLattice.Scratch scratch) =>
                HeadGeometries.Build(data, of.Body.Face, of.Body.Has(BodyRecord.Female), of.Body.Lengths[BodyRecord.HeadRadius], painted, drawn: true, scratch: scratch);

            // photo heads: one scratch, its outputs too, each head after another
            var photo = new HeadLattice.Scratch { Outputs = true };
            for (int k = 0; k < casts.Count; k++)
            {
                FighterInfo first = casts[(k + 1) % casts.Count], of = casts[k];
                Reused(first, false, photo);
                HeadGeometry reused = Reused(of, false, photo);
                HeadGeometry fresh = Fresh(of, false);
                Same(fresh, reused, "photo head " + of.Name + " after " + first.Name);
            }
            // painted heads: this thread's in-between arrays (no scratch given), each after a photo head and another painted head
            for (int k = 0; k < casts.Count; k++)
            {
                FighterInfo first = casts[(k + 1) % casts.Count], of = casts[k];
                HeadGeometries.Build(data, first.Body.Face, first.Body.Has(BodyRecord.Female), first.Body.Lengths[BodyRecord.HeadRadius], painted: false, drawn: true);
                HeadGeometries.Build(data, first.Body.Face, first.Body.Has(BodyRecord.Female), first.Body.Lengths[BodyRecord.HeadRadius], painted: true, drawn: true);
                HeadGeometry reused = HeadGeometries.Build(data, of.Body.Face, of.Body.Has(BodyRecord.Female), of.Body.Lengths[BodyRecord.HeadRadius], painted: true, drawn: true);
                HeadGeometry fresh = Fresh(of, true);
                Same(fresh, reused, "painted head " + of.Name + " after " + first.Name);
            }
        }
    }
}
