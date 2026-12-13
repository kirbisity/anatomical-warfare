using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Lane hair: the hair cards built from the recorded hair (style, facial hair, headgear) on a man's own lattice head. Behaviour: every style
    /// builds, stays outside the head, follows the headgear's rules, fits every build, costs what a crowd can pay, and the far list is the cheaper.
    /// </summary>
    public class HairCardsTests
    {
        private static FaceData _data;
        private static FaceData Data => _data ??= FaceData.Load(File.ReadAllBytes(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Resources", "hacs-faces.bytes")));

        private static (HeadGeometry, FaceRecord) Head(string face = "british-m2", string style = "cleanShort", string facialHair = "none", string build = "N", bool female = false, string helm = "", int flags = 0)
        {
            var s = new FaceStudio.Subject { FaceId = face, Female = female, Build = build, FacialHair = facialHair, HairStyle = style, Label = face };
            FaceRecord record = FaceStudio.Record(Data, s);
            record.HelmKind = helm;
            record.HelmFlags = flags;
            return (HeadGeometries.Build(Data, record, female, 0.0955, false, drawn: true), record);
        }

        private static HairMesh Hair(HeadGeometry g, FaceRecord r) =>
            HairCards.Build(g, r.Cast.HairStyle, r.Cast.HairLength, r.Cast.FacialHair, HairCards.HelmOf(r), 7);

        /// <summary>The share of the hair's points under the head's skin: more than a millimetre behind the nearest lattice point, along its normal.</summary>
        private static double Inside(HeadGeometry g, HairMesh hair)
        {
            LatticeHead l = g.Skull;
            int inside = 0, checkedCount = 0;
            for (int v = 0; v < hair.Count; v += 5)
            {
                Vector3 p = hair.Points[v];
                // (only points over the skull's own extent: a plait's tip far below the head is outside it by any measure)
                if (p.magnitude > g.Radius * 1.6f) continue;
                checkedCount++;
                int nearest = 0;
                double least = double.MaxValue;
                for (int k = 0; k < l.Vertices; k++)
                {
                    double dx = p.x - l.Positions[k * 3], dy = p.y - l.Positions[k * 3 + 1], dz = p.z - l.Positions[k * 3 + 2];
                    double d = dx * dx + dy * dy + dz * dz;
                    if (d < least) { least = d; nearest = k; }
                }
                double along = (p.x - l.Positions[nearest * 3]) * l.Normals[nearest * 3] + (p.y - l.Positions[nearest * 3 + 1]) * l.Normals[nearest * 3 + 1] + (p.z - l.Positions[nearest * 3 + 2]) * l.Normals[nearest * 3 + 2];
                if (along < -0.001) inside++;
            }
            return checkedCount == 0 ? 0 : (double)inside / checkedCount;
        }

        [Test]
        public void EveryStyleBuilds_OutsideTheHead_TheFarListCheaper()
        {
            (HeadGeometry g, FaceRecord r) = Head();
            foreach (string style in HairStyles.Keys)
            {
                HairMesh hair = HairCards.Build(g, style, null, "none", HairCards.Helm.None, 3);
                if (style == "bald") { Assert.IsTrue(hair.Empty, "bald has no cards"); continue; }
                Assert.IsFalse(hair.Empty, style);
                Assert.Less(hair.FarTriangles, hair.NearTriangles, style + ": the far list is the cheaper");
                Assert.Less(hair.NearTriangles, 16000, style + ": near triangles");
                Assert.Less(hair.FarTriangles, 4500, style + ": far triangles");
                Assert.Less(Inside(g, hair), 0.02, style + ": points inside the head");
                Assert.IsTrue(hair.Points.All(p => !float.IsNaN(p.x) && !float.IsNaN(p.y) && !float.IsNaN(p.z)), style + ": NaN");
                Assert.IsTrue(hair.Anchors.All(a => a >= 0 && a < g.Skull.Vertices), style + ": every point moves with a lattice vertex");
            }
        }

        [Test]
        public void AnUnknownStyle_DrawsItsLengthClass()
        {
            Assert.AreEqual("long", HairStyles.Of("nonesuch", "long").Key);
            Assert.AreEqual("buzz", HairStyles.Of("nonesuch", "crop").Key);
            Assert.AreEqual("pageboy", HairStyles.Of("midLong").Key, "the web's alias");
            Assert.AreEqual(HairFamily.Queue, HairStyles.Of("queue").Family);
        }

        [Test]
        public void LongHair_HangsBelowTheJaw_ACropDoesNot()
        {
            (HeadGeometry g, FaceRecord r) = Head(style: "long", female: true, face: "british-w3");
            float low = Hair(g, r).Points.Min(p => p.y);
            Assert.Less(low, -2.0f * (float)g.Radius, "long hair falls to the shoulders and below");
            (HeadGeometry g2, FaceRecord r2) = Head(style: "cleanShort");
            Assert.Greater(Hair(g2, r2).Points.Min(p => p.y), -1.0f * (float)g2.Radius, "a short cut stays on the head");
        }

        [Test]
        public void TheQueue_ShavesTheFront_AndHangsDownTheBack()
        {
            (HeadGeometry g, FaceRecord r) = Head(face: "jurchen-m4", style: "queue");
            HairMesh hair = Hair(g, r);
            Assert.AreEqual("front", r.Cast.HairScalp);
            // no shell over the forehead and the front of the crown
            var shellFront = Enumerable.Range(0, hair.Count).Where(v => hair.Uv2[v].y == HairMesh.ShellStraight && hair.Colours[v].a > 0.1f && hair.Points[v].x > 0.45f * (float)g.Radius && hair.Points[v].y > 0.3f * (float)g.Radius).ToList();
            Assert.AreEqual(0, shellFront.Count, "the front is shaved: no cap there");
            // a plait behind and well below the head
            var plait = Enumerable.Range(0, hair.Count).Where(v => hair.Uv2[v].y == HairMesh.Braid).Select(v => hair.Points[v]).ToList();
            Assert.Greater(plait.Count, 0, "the queue's plait");
            Assert.Less(plait.Min(p => p.y), -3.0f * (float)g.Radius, "it hangs down the back");
            Assert.Less(plait.Average(p => p.x), 0, "behind the head");
        }

        [Test]
        public void Headgear_HidesTheHair_OrKeepsItUnderTheBrim()
        {
            (HeadGeometry g, FaceRecord r) = Head(style: "topknot", facialHair: "beard", helm: "kettleHat", flags: FaceRecord.HelmHidesHair);
            HairMesh hidden = Hair(g, r);
            Assert.AreEqual(HairCards.Helm.Hidden, hidden.Helm);
            Assert.IsTrue(Enumerable.Range(0, hidden.Count).All(v => hidden.Uv2[v].y == HairMesh.BeardShell), "a helmet that hides the hair leaves the beard alone");
            (HeadGeometry g2, FaceRecord r2) = Head(style: "topknot", helm: "jingasa", flags: 0);
            HairMesh hat = Hair(g2, r2);
            Assert.AreEqual(HairCards.Helm.Hat, hat.Helm);
            foreach (Vector3 p in hat.Points)
                Assert.Greater(HeadSurface.PolarOf(p), HairCards.BrimPolar - 0.25, "nothing above a hat's brim (no knot, no crown)");
            (HeadGeometry g3, FaceRecord r3) = Head(style: "topknot", helm: "hachimaki", flags: 0);
            Assert.AreEqual(HairCards.Helm.Band, Hair(g3, r3).Helm);
            Assert.Greater(Hair(g3, r3).Points.Max(p => p.y), 1.25f * (float)g3.Radius, "a headband leaves the topknot");
        }

        [Test]
        public void TheHairFitsEveryBuild()
        {
            foreach (string build in FaceStudio.Builds)
            {
                (HeadGeometry g, FaceRecord r) = Head(face: "french-m3", style: "pageboy", facialHair: "beard", build: build);
                HairMesh hair = Hair(g, r);
                Assert.IsFalse(hair.Empty, build);
                Assert.Less(Inside(g, hair), 0.02, build + ": points inside the head");
            }
        }

        [Test]
        public void Beards_ByKind_ALongBeardHangs()
        {
            (HeadGeometry g, FaceRecord r) = Head(facialHair: "none");
            HairMesh none = Hair(g, r);
            Assert.IsFalse(Enumerable.Range(0, none.Count).Any(v => none.Uv2[v].y == HairMesh.BeardShell), "no facial hair, no beard");
            (HeadGeometry g2, FaceRecord r2) = Head(facialHair: "mustache");
            HairMesh tash = Hair(g2, r2);
            (HeadGeometry g3, FaceRecord r3) = Head(facialHair: "beard");
            HairMesh beard = Hair(g3, r3);
            int Count(HairMesh m) => Enumerable.Range(0, m.Count).Count(v => m.Uv2[v].y == HairMesh.BeardShell);
            Assert.Greater(Count(tash), 0);
            Assert.Greater(Count(beard), Count(tash), "a beard covers more than a moustache");
            (HeadGeometry g4, FaceRecord r4) = Head(facialHair: "longBeard");
            float chin = beard.Points.Min(p => p.y);
            Assert.Less(Hair(g4, r4).Points.Min(p => p.y), chin - 0.4f * (float)g4.Radius, "a long beard hangs below the chin");
            Assert.AreEqual(0, HairCards.BeardArea(0, 0.7, "beard"), 1e-9, "the lips stay bare");
            Assert.Greater(HairCards.BeardArea(0, 0.85, "beard"), 0.9, "the chin is bearded");
        }

        [Test]
        public void TheHairLevels_NearFarAndPainted()
        {
            Assert.AreEqual(0, HeadRenderer.HairLevel(78), "a head at 4 m on a 1080-row screen wears every card");
            Assert.AreEqual(1, HeadRenderer.HairLevel(20));
            Assert.AreEqual(-1, HeadRenderer.HairLevel(8), "at crowd distance the painted scalp alone");
            HeadRenderer.HairCardsOn = false;
            try { Assert.AreEqual(-1, HeadRenderer.HairLevel(500)); }
            finally { HeadRenderer.HairCardsOn = true; }
        }

        [Test]
        public void ThePlaitsThickness_IsTheHairItHolds()
        {
            // a queue of six tenths of the head's hair is about 3 cm across; a single braid of a moran's thirty under 1 cm
            Assert.AreEqual(0.03, 2 * HairCards.BundleRadius(0.6, "plait"), 0.005);
            Assert.Less(2 * HairCards.BundleRadius(0.025, "loc"), 0.01);
        }
    }
}
