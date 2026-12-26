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
            HairCards.Build(g, r.Cast.HairStyle, r.Cast.HairLength, r.Cast.FacialHair, HairCards.HelmOf(r), 7, helmKind: r.HelmKind);

        /// <summary>The share of the hair's points under the head's skin: more than a millimetre behind the nearest lattice point, along its normal.</summary>
        private static double Inside(HeadGeometry g, HairMesh hair)
        {
            LatticeHead l = g.Skull;
            int inside = 0, checkedCount = 0;
            for (int v = 0; v < hair.Count; v += Math.Max(5, hair.Count / 300))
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
                Assert.Less(hair.NearTriangles, 4000, style + ": near triangles");
                Assert.Less(hair.FarTriangles, 700, style + ": far triangles");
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
        public void ABand_PressesOnlyWhereItsKindWasMeasured()
        {
            // (hair 6) a band kind with no measured place (the llautu: a ring off the temples) presses nothing: its hair is a band's without the press,
            // the same as a band of no kind; the hachimaki's presses the hair under it and its hanging cards come out below its lower edge
            Assert.IsFalse(HairCards.BandPlaceOf("llautu", out _));
            Assert.IsTrue(HairCards.BandPlaceOf("hachimaki", out _));
            (HeadGeometry g, FaceRecord r) = Head(style: "long", helm: "llautu", flags: 0);
            Assert.AreEqual(HairCards.Helm.Band, HairCards.HelmOf(r));
            HairMesh llautu = HairCards.Build(g, "long", null, "none", HairCards.Helm.Band, 7, helmKind: "llautu");
            HairMesh plain = HairCards.Build(g, "long", null, "none", HairCards.Helm.Band, 7);
            HairMesh pressed = HairCards.Build(g, "long", null, "none", HairCards.Helm.Band, 7, helmKind: "hachimaki");
            Assert.AreEqual(plain.Count, llautu.Count);
            Assert.IsTrue(Enumerable.Range(0, plain.Count).All(v => plain.Points[v] == llautu.Points[v]), "no kind's place, no press");
            Assert.IsFalse(Enumerable.Range(0, Math.Min(plain.Count, pressed.Count)).All(v => plain.Points[v] == pressed.Points[v]), "the hachimaki presses");
            // where the hanging cards come out (their roots' highest point): under the hachimaki below its lower edge, under the llautu as before the press
            double RootTop(HairMesh m) => Enumerable.Range(0, m.Count).Where(v => m.Uv2[v].y >= HairMesh.Card && m.Uv2[v].y <= HairMesh.CardWavy && m.Colours[v].a < 0.99f
                && m.Uv[v].y < 0.01f).Min(v => HeadSurface.PolarOf(m.Points[v]));
            Assert.Less(RootTop(llautu), RootTop(pressed) - 0.3, "the unmeasured band's hanging cards root where they did before the press");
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

        /// <summary>His hair is by whether he wears his hat at the frame drawn, whatever was drawn before it: a hat, a wrap or a helmet off, not a plume or a crest.</summary>
        [Test]
        public void HeIsBareheadedByTheFrameDrawn()
        {
            System.Collections.Generic.List<DressEvent> Off(string piece) => DressEvents.Of(new[] { new FightEvent { Frame = 90, Kind = "accessory", A = 1, B = -1, Text = piece } });
            foreach (string piece in new[] { "kasa", "hat", "headWrap", "helmet:Kettle hat" })
                foreach ((int frame, bool bare) in new[] { (0, false), (200, true), (89, false), (90, true), (10, false) }) Assert.AreEqual(bare, DressEvents.Bareheaded(Off(piece), frame), piece + " at " + frame);
            Assert.IsFalse(DressEvents.Bareheaded(Off("plume"), 200));
            Assert.IsFalse(DressEvents.Bareheaded(Off("crest"), 200));
            Assert.IsFalse(DressEvents.Bareheaded(null, 200));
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
            Assert.AreEqual(0, Count(tash), "a moustache alone is painted, no shell over it");
            Assert.Greater(Count(beard), 0);
            double Area(HairMesh m)
            {
                double sum = 0;
                for (int t = 0; t < m.Near.Count; t += 3)
                    if (m.Uv2[m.Near[t]].y == HairMesh.BeardShell) sum += 0.5 * Vector3.Cross(m.Points[m.Near[t + 1]] - m.Points[m.Near[t]], m.Points[m.Near[t + 2]] - m.Points[m.Near[t]]).magnitude;
                return sum;
            }
            Assert.Greater(Area(beard), 0);
            Assert.AreEqual(0, Count(Hair(HeadGeometries.Build(Data, r3, false, 0.0955, true, drawn: true), r3)), "a crowd man's is painted on his face, no shell over it");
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

        [Test]
        public void ACrowdHead_WearsCheapHair()
        {
            var s = new FaceStudio.Subject { FaceId = "british-m2", HairStyle = "long", Label = "crowd" };
            FaceRecord record = FaceStudio.Record(Data, s);
            HeadGeometry coarse = HeadGeometries.Build(Data, record, false, 0.0955, true, drawn: true);
            HairMesh hair = HairCards.Build(coarse, "long", null, "beard", HairCards.Helm.None, 1);
            Assert.IsFalse(hair.Empty);
            Assert.Less(hair.FarTriangles, 900, "a crowd man's far hair");
            Assert.Less(hair.NearTriangles, 5000, "a crowd man's near hair");
        }

        [Test]
        public void AQueue_HangsFromUnderAHelmetThatHidesTheHair()
        {
            (HeadGeometry g, FaceRecord r) = Head(face: "jurchen-m4", style: "queue", helm: "qingHelm", flags: FaceRecord.HelmHidesHair);
            HairMesh hair = Hair(g, r);
            Assert.AreEqual(HairCards.Helm.Hidden, hair.Helm);
            Assert.IsTrue(Enumerable.Range(0, hair.Count).All(v => hair.Uv2[v].y != HairMesh.ShellStraight), "no cap under the helmet");
            var plait = Enumerable.Range(0, hair.Count).Where(v => hair.Uv2[v].y == HairMesh.Braid).Select(v => hair.Points[v]).ToList();
            Assert.Greater(plait.Count, 0, "the plait shows below the helmet");
            Assert.IsTrue(plait.All(p => HeadSurface.PolarOf(p) > 1.7 || p.magnitude > 1.3f * g.Radius), "it starts at the nape");
        }

        [Test]
        public void ASoftHat_FlaggedHidesHair_LetsTheBackHairOut()
        {
            // (the hub's ask: FACE flags the Ming hat hidesHair, but a queue hangs from under it at the nape)
            (HeadGeometry g, FaceRecord r) = Head(face: "jurchen-m4", style: "queue", helm: "mingHat", flags: FaceRecord.HelmHidesHair);
            HairMesh hair = Hair(g, r);
            Assert.AreEqual(HairCards.Helm.Hat, hair.Helm);
            var plait = Enumerable.Range(0, hair.Count).Where(v => hair.Uv2[v].y == HairMesh.Braid).Select(v => hair.Points[v]).ToList();
            Assert.Greater(plait.Count, 0, "a mingHat with a queue draws the queue");
            Assert.Less(plait.Min(p => p.y), -3.0f * (float)g.Radius, "it hangs down the back");
            foreach (Vector3 p in hair.Points)
                Assert.Greater(HeadSurface.PolarOf(p), HairCards.BrimPolar - 0.25, "nothing on the crown under the brim");
            // the cloth wrap is open on top: the topknot shows through it
            (HeadGeometry g2, FaceRecord r2) = Head(style: "topknot", helm: "clothWrap", flags: FaceRecord.HelmHidesHair);
            HairMesh wrap = Hair(g2, r2);
            Assert.AreEqual(HairCards.Helm.OpenHat, wrap.Helm);
            Assert.Greater(wrap.Points.Max(p => p.y), 1.25f * (float)g2.Radius, "the topknot over the wrap");
            // a man with no knot on the crown wears the same cloth closed: nothing of his hair above its brim
            (HeadGeometry g4, FaceRecord r4) = Head(style: "cleanShort", helm: "clothWrap", flags: FaceRecord.HelmHidesHair);
            HairMesh closed = Hair(g4, r4);
            Assert.AreEqual(HairCards.Helm.Hat, closed.Helm);
            foreach (Vector3 p in closed.Points)
                Assert.Greater(HeadSurface.PolarOf(p), HairCards.BrimPolar - 0.25, "nothing on the crown under a closed cloth");
            // a helmet that is not in the table still hides it all
            (HeadGeometry g3, FaceRecord r3) = Head(face: "jurchen-m4", style: "queue", helm: "kettleHat", flags: FaceRecord.HelmHidesHair);
            Assert.AreEqual(HairCards.Helm.Hidden, Hair(g3, r3).Helm);
        }

        [Test]
        public void ABeard_NeverClosesTheMouth()
        {
            (HeadGeometry g, FaceRecord r) = Head(facialHair: "beard");
            HairMesh hair = Hair(g, r);
            LatticeHead l = g.Skull;
            foreach (System.Collections.Generic.List<int> list in new[] { hair.Near, hair.Far })
                for (int t = 0; t < list.Count; t += 3)
                {
                    double lo = 1, hi = 0, du = 0;
                    for (int k = 0; k < 3; k++)
                    {
                        int a = hair.Anchors[list[t + k]];
                        double row = 1 - l.Uvs[a * 2 + 1];
                        lo = Math.Min(lo, row); hi = Math.Max(hi, row); du = Math.Max(du, Math.Abs(l.Uvs[a * 2] - 0.5));
                    }
                    if (hair.Uv2[list[t]].y == HairMesh.BeardShell) Assert.IsFalse(du < 0.085 && lo < 0.69 && hi > 0.705, "a beard triangle across the lips");
                }
        }
    }
}
