using System.Collections.Generic;
using Hacs.Game.Tutorial;
using Hacs.Viewer.Guides;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>The battle tutorial's ground guides (Viewer/Guides): the ring's placement, the flank road and its arrow, the range line's ends, the field read from the men, which guide a card calls for.</summary>
    public class TutorialGuidesTests
    {
        private const float Close = 1e-3f;

        // A hill: the guides must follow it.
        private static float Hill(float x, float z) => 0.05f * x + 0.02f * z * z * 0.01f + 3f;

        [Test]
        public void RingPointsLieAtTheRadiusRoundTheCentre()
        {
            var centre = new Vector2(10, -4);
            Vector2[] ring = GuideGeometry.Ring(centre, 14f);
            Assert.AreEqual(GuideLook.RingSegments, ring.Length);
            foreach (Vector2 p in ring) Assert.AreEqual(14f, Vector2.Distance(centre, p), Close);
            Assert.AreEqual(new Vector2(24, -4).x, ring[0].x, Close);
        }

        [Test]
        public void RingMeshIsClosedOnTheGroundAndLifted()
        {
            var mesh = new GuideMeshData();
            var centre = new Vector2(-20, 30);
            GuideGeometry.RingMesh(mesh, centre, 14f, Hill);
            Assert.Greater(mesh.Triangles.Count, 0);
            Assert.AreEqual(0, mesh.Triangles.Count % 3);
            float inner = 14f - GuideLook.RingWidth * 0.5f - Close, outer = 14f + GuideLook.RingWidth * 0.5f + 0.05f;
            foreach (Vector3 v in mesh.Vertices)
            {
                float r = Vector2.Distance(centre, new Vector2(v.x, v.z));
                Assert.That(r, Is.InRange(inner - 0.05f, outer), "a ring vertex off the band");
                Assert.AreEqual(Hill(v.x, v.z) + GuideLook.Lift, v.y, Close, "a ring vertex not on the ground");
            }
            // (closed: the first sample's vertices and the last's at the same places)
            Assert.AreEqual(0f, Vector3.Distance(mesh.Vertices[0], mesh.Vertices[mesh.Vertices.Count - 6]), 0.05f);
            Assert.AreEqual(mesh.Vertices.Count, mesh.Colours.Count);
            Assert.Contains(GuideLook.Gold, mesh.Colours);
        }

        [Test]
        public void RangeLineRunsFromTheGunsToTheRingTowardTheEnemy()
        {
            (Vector2 start, Vector2 end) = GuideGeometry.RangeLine(new Vector2(1, 2), new Vector2(0, 5), 14f);
            Assert.AreEqual(new Vector2(1, 2), start);
            Assert.AreEqual(1f, end.x, Close);
            Assert.AreEqual(16f, end.y, Close);
            var mesh = new GuideMeshData();
            GuideGeometry.RangeLineMesh(mesh, start, end, null);
            float far = 0;
            foreach (Vector3 v in mesh.Vertices) far = Mathf.Max(far, v.z);
            Assert.AreEqual(16f, far, GuideLook.LineWidth);
            foreach (Vector3 v in mesh.Vertices) Assert.AreEqual(GuideLook.Lift, v.y, Close);
        }

        [Test]
        public void FlankRoadGoesRoundTheNearEndAndIntoTheirBacks()
        {
            // Spearmen at the origin facing -x (toward his men at x < 0), their line 10 m wide along z; he rides at (-15, 6): the +z end is his.
            var centre = Vector2.zero;
            var facing = new Vector2(-1, 0);
            var from = new Vector2(-15, 6);
            Vector2[] road = GuideGeometry.FlankRoad(from, centre, facing, 5f);
            Assert.AreEqual(6, road.Length);
            Assert.AreEqual(from.x, road[0].x, Close);
            Assert.AreEqual(from.y, road[0].y, Close);
            // out past the end of their line, clear of it (half 5 + clear 5)...
            Assert.AreEqual(10f, Mathf.Abs(road[1].y), Close);
            Assert.Greater(road[1].y, 0f, "the road keeps to his side of their line");
            Assert.AreEqual(10f, road[2].y, Close);
            Assert.AreEqual(0f, road[2].x, Close);
            // ...on behind them (their back is +x)...
            Assert.AreEqual(7f, road[3].x, Close);
            // ...and in to their backs, 2.5 m behind their middle.
            Assert.AreEqual(2.5f, road[5].x, Close);
            Assert.AreEqual(0f, road[5].y, Close);
            Vector2 tip = GuideGeometry.ArrowTip(road);
            Assert.Less(tip.x, road[5].x, "the arrow points into their backs, toward their middle");

            Vector2[] other = GuideGeometry.FlankRoad(new Vector2(-15, -6), centre, facing, 5f);
            Assert.AreEqual(-10f, other[1].y, Close, "from the other side, round the other end");
        }

        [Test]
        public void RoadMeshFollowsTheGroundWithChevronsAndAGoldArrow()
        {
            Vector2[] road = GuideGeometry.FlankRoad(new Vector2(-15, 6), Vector2.zero, new Vector2(-1, 0), 5f);
            var mesh = new GuideMeshData();
            GuideGeometry.RoadMesh(mesh, road, Hill, 0.3f);
            int gold = 0;
            for (int i = 0; i < mesh.Vertices.Count; i++)
            {
                Vector3 v = mesh.Vertices[i];
                Assert.That(v.y - Hill(v.x, v.z), Is.InRange(GuideLook.Lift - Close, GuideLook.Lift + 0.03f), "off the ground");
                if (mesh.Colours[i].Equals(GuideLook.Gold)) gold++;
            }
            // (chevrons every 1.4 m of a road some 40 m long, six vertices each, and the arrowhead's four)
            Assert.Greater(gold, 6 * 20);
            // the arrow's point: the gold vertex furthest along the road's last way
            Vector2 tip = GuideGeometry.ArrowTip(road);
            bool found = false;
            foreach (Vector3 v in mesh.Vertices) if (Vector2.Distance(new Vector2(v.x, v.z), tip) < Close) found = true;
            Assert.IsTrue(found, "the arrowhead's point at the road's end");
        }

        [Test]
        public void ResampleKeepsTheEndsAndTheLength()
        {
            List<PathSample> path = GuideGeometry.Resample(new[] { Vector2.zero, new Vector2(3, 0), new Vector2(3, 4) }, 0.5f, false);
            Assert.AreEqual(Vector2.zero, path[0].At);
            Assert.AreEqual(new Vector2(3, 4), path[path.Count - 1].At);
            Assert.AreEqual(7f, path[path.Count - 1].Along, Close);
            Vector2 mid = GuideGeometry.PointAlong(path, 5f, out Vector2 way);
            Assert.AreEqual(3f, mid.x, Close);
            Assert.AreEqual(2f, mid.y, Close);
            Assert.AreEqual(1f, way.y, Close);
        }

        private static GuideMan Man(float x, float z, int corner, bool mounted = false, int state = FrameFlags.Up) =>
            new GuideMan { At = new Vector2(x, z), Corner = corner, Mounted = mounted, State = state };

        [Test]
        public void FieldIsReadFromTheMen()
        {
            var men = new List<GuideMan>
            {
                Man(-20, 0, GuideScene.Red, mounted: true), // the general
                Man(-10, -2, GuideScene.Red), Man(-10, 2, GuideScene.Red),
                Man(-10, 40, GuideScene.Red, state: FrameFlags.Out), // out: not counted
                Man(-22, 1, GuideScene.Red, mounted: true), // a retainer: not a gunner
                Man(20, -6, GuideScene.Blue), Man(20, 6, GuideScene.Blue), Man(20, 0, GuideScene.Blue),
                Man(30, 30, GuideScene.Blue, state: FrameFlags.Down), // down: not in their line
            };
            GuideField field = GuideScene.Read(men, 0);
            Assert.IsTrue(field.HasShot && field.HasEnemy && field.HasGeneral);
            Assert.AreEqual(new Vector2(-10, 0), field.ShotCentre);
            Assert.AreEqual(new Vector2(20, 0), field.EnemyCentre);
            Assert.AreEqual(-1f, field.EnemyFacing.x, Close);
            Assert.AreEqual(6f, field.Half, Close);
            Assert.AreEqual(1f, field.TowardEnemy.x, Close);
            // (no man played: the first mounted man of his side is taken for the general)
            Assert.AreEqual(new Vector2(-20, 0), GuideScene.Read(men, -1).General);
        }

        [Test]
        public void RangeGuideIsLaidRoundTheGunsAndFlankFromTheGeneral()
        {
            var go = new GameObject("guides test");
            try
            {
                var guides = go.AddComponent<TutorialGuides>();
                var field = new GuideField { HasShot = true, HasEnemy = true, HasGeneral = true, ShotCentre = new Vector2(-10, 0), EnemyCentre = new Vector2(20, 0), General = new Vector2(-20, 5), EnemyFacing = new Vector2(-1, 0), Half = 6 };
                Assert.IsTrue(guides.LayFrom(GuidePlan.Range, field, 14f));
                Assert.AreEqual(new Vector2(-10, 0), guides.RingCentre);
                Assert.AreEqual(14f, guides.RingRadius);
                Assert.AreEqual(new Vector2(-10, 0), guides.LineStart);
                Assert.AreEqual(4f, guides.LineEnd.x, Close);
                Assert.IsTrue(guides.LayFrom(GuidePlan.Flank, field, 14f));
                Assert.AreEqual(new Vector2(-20, 5), guides.Road[0]);
                Assert.AreEqual(11f, guides.Road[1].y, Close);
                Assert.IsFalse(guides.LayFrom(GuidePlan.Flank, new GuideField(), 14f), "no spearmen, no road");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void MistakesCallTheirGuidesAndTheGuideLingers()
        {
            Assert.AreEqual(GuidePlan.Range, GuidePlan.GuideOf("earlyFire"));
            Assert.AreEqual(GuidePlan.Range, GuidePlan.GuideOf("lateFire"));
            Assert.AreEqual(GuidePlan.Flank, GuidePlan.GuideOf("earlyCharge"));
            Assert.AreEqual(GuidePlan.Flank, GuidePlan.GuideOf("frontCharge"));
            Assert.IsNull(GuidePlan.GuideOf((string)null));
            string last = null;
            double until = double.NegativeInfinity;
            var held = new TutorialView { Part = TutorialGuide.Battle, Mistake = "frontCharge" };
            var clear = new TutorialView { Part = TutorialGuide.Battle };
            Assert.IsNull(GuidePlan.Now(clear, 0, ref last, ref until));
            Assert.AreEqual(GuidePlan.Flank, GuidePlan.Now(held, 1, ref last, ref until));
            Assert.AreEqual(GuidePlan.Flank, GuidePlan.Now(clear, 1 + GuidePlan.LingerSeconds - 0.1, ref last, ref until), "still drawn a while after");
            Assert.IsNull(GuidePlan.Now(clear, 1 + GuidePlan.LingerSeconds + 0.1, ref last, ref until));
            Assert.IsNull(GuidePlan.Now(new TutorialView { Part = TutorialGuide.Yard, Mistake = "frontCharge" }, 2, ref last, ref until), "the yard draws none");
        }

        [Test]
        public void CardsOwnGuideIsUsedAndTheMistakeTableOnlyWhenItIsNull()
        {
            Assert.AreEqual(GuidePlan.Flank, GuidePlan.GuideOf(new TutorialView { Part = TutorialGuide.Battle, Mistake = "earlyFire", Guide = GuidePlan.Flank }), "the card's Guide wins");
            Assert.AreEqual(GuidePlan.Range, GuidePlan.GuideOf(new TutorialView { Part = TutorialGuide.Battle, Mistake = "earlyFire", Guide = null }), "no Guide: the mistake's");
            Assert.IsNull(GuidePlan.GuideOf(new TutorialView { Part = TutorialGuide.Battle, Mistake = null, Guide = null }));
            Assert.IsNull(GuidePlan.GuideOf((TutorialView)null));
        }

        [Test]
        public void RangeIsTheCardsWhenAboveZeroElseTheFallback()
        {
            Assert.AreEqual(17.5f, GuidePlan.RangeOf(new TutorialView { GuideRange = 17.5 }, 14f), Close);
            Assert.AreEqual(14f, GuidePlan.RangeOf(new TutorialView { GuideRange = 0 }, 14f), "0: none said");
            Assert.AreEqual(14f, GuidePlan.RangeOf(new TutorialView { GuideRange = -3 }, 14f));
            Assert.AreEqual(14f, GuidePlan.RangeOf(new TutorialView { GuideRange = double.NaN }, 14f));
            Assert.AreEqual(14f, GuidePlan.RangeOf(null, 14f));
        }

        [Test]
        public void SnapshotCentresAndFacingWinWithZNegatedAndNullsFallBackToTheDrawn()
        {
            var drawn = new GuideField { HasShot = true, HasEnemy = true, HasGeneral = true, ShotCentre = new Vector2(1, 1), EnemyCentre = new Vector2(9, 9), General = new Vector2(-5, 0), EnemyFacing = new Vector2(0, 1), Half = 4 };
            var held = new TutorialView { GuideShotCentre = new[] { -10.0, 3.0 }, GuideEnemyCentre = new[] { 20.0, -4.0 }, GuideEnemyFacing = new[] { -1.0, 0.0 } };
            GuideField merged = GuidePlan.Merge(drawn, held);
            Assert.AreEqual(new Vector2(-10, Hacs.Sim.SimSpace.Z(3f)), merged.ShotCentre, "as the simulation's z is drawn");
            Assert.AreEqual(new Vector2(20, Hacs.Sim.SimSpace.Z(-4f)), merged.EnemyCentre);
            Assert.AreEqual(-1f, merged.EnemyFacing.x, Close);
            Assert.AreEqual(0f, merged.EnemyFacing.y, Close);
            Assert.AreEqual(new Vector2(-5, 0), merged.General, "the general is always the live one");

            // every spearman out: the card's enemy centre null, the drawn one kept (and the facing, null too)
            GuideField partial = GuidePlan.Merge(drawn, new TutorialView { GuideShotCentre = new[] { -10.0, 3.0 } });
            Assert.AreEqual(new Vector2(-10, Hacs.Sim.SimSpace.Z(3f)), partial.ShotCentre);
            Assert.AreEqual(new Vector2(9, 9), partial.EnemyCentre);
            Assert.AreEqual(new Vector2(0, 1), partial.EnemyFacing);

            // nothing drawn, the snapshot alone
            GuideField alone = GuidePlan.Merge(new GuideField(), held);
            Assert.IsTrue(alone.HasShot && alone.HasEnemy);
            Assert.IsFalse(alone.HasGeneral);

            // no card, an empty card, a short or zero-length entry: the drawn field as it was
            Assert.AreEqual(drawn.ShotCentre, GuidePlan.Merge(drawn, null).ShotCentre);
            GuideField empty = GuidePlan.Merge(drawn, new TutorialView { GuideShotCentre = new double[1], GuideEnemyFacing = new[] { 0.0, 0.0 } });
            Assert.AreEqual(drawn.ShotCentre, empty.ShotCentre);
            Assert.AreEqual(drawn.EnemyFacing, empty.EnemyFacing);
        }

        [Test]
        public void TheHeldCardIsKeptWhileTheGuideLingersAndDroppedAfter()
        {
            string last = null;
            double until = double.NegativeInfinity;
            TutorialView kept = null;
            var mistake = new TutorialView { Part = TutorialGuide.Battle, Mistake = "earlyFire", Guide = GuidePlan.Range, GuideRange = 15, GuideShotCentre = new[] { 1.0, 2.0 } };
            var clear = new TutorialView { Part = TutorialGuide.Battle };
            Assert.AreEqual(GuidePlan.Range, GuidePlan.Now(mistake, 0, ref last, ref until, ref kept));
            Assert.AreSame(mistake, kept);
            Assert.AreEqual(GuidePlan.Range, GuidePlan.Now(clear, 5, ref last, ref until, ref kept));
            Assert.AreSame(mistake, kept, "the snapshot kept while the ring lingers");
            Assert.IsNull(GuidePlan.Now(clear, GuidePlan.LingerSeconds + 1, ref last, ref until, ref kept));
            Assert.IsNull(kept);
        }

        [Test]
        public void RangeRingIsLaidAtTheSnapshotWithTheCardsRange()
        {
            var go = new GameObject("guides test");
            try
            {
                var guides = go.AddComponent<TutorialGuides>();
                var drawn = new GuideField { HasShot = true, HasEnemy = true, ShotCentre = new Vector2(0, 0), EnemyCentre = new Vector2(30, 0), EnemyFacing = new Vector2(-1, 0), Half = 2 };
                var held = new TutorialView { GuideRange = 16, GuideShotCentre = new[] { -10.0, 0.0 } };
                Assert.IsTrue(guides.LayFrom(GuidePlan.Range, GuidePlan.Merge(drawn, held), GuidePlan.RangeOf(held, TutorialGuides.FallbackRange)));
                Assert.AreEqual(new Vector2(-10, 0), guides.RingCentre);
                Assert.AreEqual(16f, guides.RingRadius);
                Assert.AreEqual(6f, guides.LineEnd.x, Close);
                // a card with no range and no centres: the drawn field and 14 m
                var bare = new TutorialView { GuideRange = 0 };
                Assert.IsTrue(guides.LayFrom(GuidePlan.Range, GuidePlan.Merge(drawn, bare), GuidePlan.RangeOf(bare, TutorialGuides.FallbackRange)));
                Assert.AreEqual(Vector2.zero, guides.RingCentre);
                Assert.AreEqual(14f, guides.RingRadius);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
