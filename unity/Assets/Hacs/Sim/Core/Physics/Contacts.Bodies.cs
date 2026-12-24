// src/physics.js:8578-8752 (slice C7.4a): bodies meet. Trunks, shoulders and heads pushed apart (pushApart), a small animal
// run under a man's legs (leapOn), and a man walking into one on the floor (trodOver).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class Contacts
    {
        // physics.js:8589 PUSH_PAIRS, :8594 UNDER_LEG_PAIRS, :8604 PUSH_AND_LEG_PAIRS: the pairs of parts pushed apart, in the
        // source's order (static tables may hold no arrays here: the pairs are worked out from their index).
        private const int PushPairCount = 7;
        private const int PushAndLegPairCount = PushPairCount + 16;

        // PUSH_PAIRS: trunk-trunk, head-head, head-trunk, trunk-head, shoulders-trunk, trunk-shoulders, shoulders-shoulders.
        // UNDER_LEG_PAIRS: ['trunk', 'head'].flatMap(part => UNDER_LEGS.flatMap(leg => [[part, leg], [leg, part]])).
        private static string PairKey(int pair, bool second)
        {
            switch (pair)
            {
                case 0: return "trunk";
                case 1: return "head";
                case 2: return second ? "trunk" : "head";
                case 3: return second ? "head" : "trunk";
                case 4: return second ? "trunk" : "shoulders";
                case 5: return second ? "shoulders" : "trunk";
                case 6: return "shoulders";
            }
            int under = pair - PushPairCount;
            string part = under < 8 ? "trunk" : "head";
            string leg = UnderLeg((under % 8) / 2);
            bool legFirst = under % 2 == 1;
            return second == legFirst ? part : leg;
        }

        /// <summary>physics.js:8593 UNDER_LEGS: an animal small enough to run under a man's trunk meets his legs (pushed apart only; no crash).</summary>
        private static string UnderLeg(int k) => k == 0 ? "lThigh" : k == 1 ? "rThigh" : k == 2 ? "lShank" : "rShank";

        /// <summary>physics.js:8595 UNDER_LEG_KEYS.has.</summary>
        private static bool UnderLegKey(string key) => key == "lThigh" || key == "rThigh" || key == "lShank" || key == "rShank";

        /// <summary>physics.js:8590 BODY_PARTS.has.</summary>
        private static bool BodyPart(string key) => key == "trunk" || key == "shoulders";

        // physics.js:8605 UNDER_LEG_EASE: UnderLegEase, generated (Tools~/gen-physicsconsts.mjs, Physics/PhysicsConsts.g.cs).

        /// <summary>
        /// physics.js:8597 runsUnder: whether his style's bite goes low (a small animal). Asked of every pair pushed apart, every
        /// substep: kept on the fighter, for the style it was read for (a style changes with a weapon).
        /// </summary>
        private static bool RunsUnder(World world, Fighter fighter)
        {
            if (fighter.UnderStyle != fighter.Style)
            {
                fighter.UnderStyle = fighter.Style;
                StyleSpec style = Arms.StyleOf(world.Tables, fighter.Style);
                fighter.RunsUnder = style != null && style.Bite != null && style.Bite.Low == true;
            }
            return fighter.RunsUnder == true;
        }

        /// <summary>physics.js:8608 leapOn: a small animal's charge that runs into a man's legs ends there: it takes hold of him (a clinch, grappling.js clinchGrip).</summary>
        private static void LeapOn(World world, Fighter animal, Fighter man)
        {
            if (animal.Rush == null || !RunsUnder(world, animal) || animal.Clinch != null || animal.State != "up" || !Hostile(animal, man)) return;
            animal.Rush = null;
            animal.JsSet("rush");
            Perform(world, animal, "clinch");
        }

        /// <summary>physics.js:8615 shoulderCapsule: the breadth of a man's shoulders as a capsule, joint to joint, as thick as the deltoid over them (kept with his capsules).</summary>
        private static CapsuleCacheList ShoulderCapsule(Fighter fighter)
        {
            CapsuleCache cache = fighter.CapsuleCache;
            if (cache.Shoulders == null) cache.Shoulders = new CapsuleCacheList { Key = "shoulders", A = P.LShoulder, B = P.RShoulder, Radius = fighter.Body.Segments["lUpperArm"].SkinRadius };
            return cache.Shoulders;
        }

        /// <summary>
        /// A part pushApart meets: one of his capsules, or his shoulders' (the same kind, CapsuleCacheList, `{ key, a, b, radius }` without the
        /// optional keys: E4a). The source reads both alike.
        /// </summary>
        private readonly struct BodyCapsule
        {
            public readonly CapsuleCacheList Capsule;
            public BodyCapsule(CapsuleCacheList capsule) { Capsule = capsule; }
            public bool Missing => Capsule == null;
            public int A => (int)Capsule.A;
            public int B => (int)Capsule.B;
            public double Radius => Capsule.Radius;
        }

        /// <summary>
        /// The trunk's and the head's capsules of the map a push read them from, each looked up (by its string) once a push, not once a pair: the map
        /// is built once and never changed, so what a second lookup finds is what the first did.
        /// </summary>
        private struct PartsMemo
        {
            public CapsuleCacheList Trunk, Head;
            public bool HasTrunk, HasHead;
        }

        private static BodyCapsule PartOf(Fighter fighter, OrderedMap<string, CapsuleCacheList> byKey, string key, ref PartsMemo memo)
        {
            if (Js.SameText(key, "shoulders")) return new BodyCapsule(ShoulderCapsule(fighter));
            if (Js.SameText(key, "trunk"))
            {
                if (!memo.HasTrunk)
                {
                    memo.Trunk = ReferenceEquals(fighter.CapsuleCache.ByKey, byKey) ? fighter.CapsuleCache.TrunkCapsule() : byKey.TryGetValue(key, out CapsuleCacheList trunk) ? trunk : null;
                    memo.HasTrunk = true;
                }
                return new BodyCapsule(memo.Trunk);
            }
            if (Js.SameText(key, "head"))
            {
                if (!memo.HasHead)
                {
                    memo.Head = ReferenceEquals(fighter.CapsuleCache.ByKey, byKey) ? fighter.CapsuleCache.HeadCapsule() : byKey.TryGetValue(key, out CapsuleCacheList head) ? head : null;
                    memo.HasHead = true;
                }
                return new BodyCapsule(memo.Head);
            }
            return new BodyCapsule(byKey.TryGetValue(key, out CapsuleCacheList capsule) ? capsule : null);
        }

        private static void WriteCapsuleEnds(double[] into, int at, Fighter fighter, in BodyCapsule part) => WriteCapsuleEnds(into, at, fighter, part.Capsule);

        private static double[][] CapsuleEnds(Fighter fighter, in BodyCapsule part) => Capsules.CapsuleEnds(fighter, part.Capsule);

        // The room a bound keeps over the reach it clears (m): far over the rounding of a few dozen additions, far under anything that touches.
        private const double BodiesClearRoom = 1e-6;

        /// <summary>
        /// Whether every part PUSH_PAIRS pairs (the trunk, the head, the shoulders) of one body is clear of every one of the other's: each is within
        /// a ball (round its pelvis, as far as its furthest end of those parts) and the balls are further apart than the parts' reaches
        /// together, by BodiesClearRoom. Then no pair's gap is under its reach (the gap is at least the balls' gap), and pushApart's pair loop
        /// would pass every pair by without a write. False if a part is missing (the loop says what that means).
        /// </summary>
        private static bool BodiesClear(Fighter first, Fighter second, OrderedMap<string, CapsuleCacheList> firstCapsules, OrderedMap<string, CapsuleCacheList> secondCapsules, ref PartsMemo firstParts, ref PartsMemo secondParts)
        {
            BodyCapsule trunk1 = PartOf(first, firstCapsules, "trunk", ref firstParts);
            BodyCapsule head1 = PartOf(first, firstCapsules, "head", ref firstParts);
            BodyCapsule trunk2 = PartOf(second, secondCapsules, "trunk", ref secondParts);
            BodyCapsule head2 = PartOf(second, secondCapsules, "head", ref secondParts);
            if (trunk1.Missing || head1.Missing || trunk2.Missing || head2.Missing) return false;
            BodyCapsule shoulders1 = new BodyCapsule(ShoulderCapsule(first));
            BodyCapsule shoulders2 = new BodyCapsule(ShoulderCapsule(second));
            double[] x1 = first.X;
            double[] x2 = second.X;
            int pelvis = P.Pelvis * 3;
            double ball1 = BallRound(x1, pelvis, trunk1, head1, shoulders1);
            double ball2 = BallRound(x2, pelvis, trunk2, head2, shoulders2);
            double reach1 = Js.Max(Js.Max(trunk1.Radius, head1.Radius * first.Body.Gear.HeadBulk), shoulders1.Radius);
            double reach2 = Js.Max(Js.Max(trunk2.Radius, head2.Radius * second.Body.Gear.HeadBulk), shoulders2.Radius);
            double dx = x1[pelvis] - x2[pelvis];
            double dy = x1[pelvis + 1] - x2[pelvis + 1];
            double dz = x1[pelvis + 2] - x2[pelvis + 2];
            double apart = JsMath.Sqrt(dx * dx + dy * dy + dz * dz);
            // (NaN anywhere: the comparison is false, the loop runs.)
            return apart - ball1 - ball2 >= reach1 + reach2 + BodiesClearRoom;
        }

        /// <summary>
        /// Which of PUSH_PAIRS' seven pairs of parts (bit k for pair k) are clear of each other by their balls: each part's axis (its two ends, as WriteCapsuleEnds
        /// has them) lies in a ball at its middle, and two parts further apart than their balls and their reach together, by BodiesClearRoom, are further
        /// apart than their reach, so pushApart's loop would pass the pair by with no write. 0 (none told clear) if a part is missing.
        /// </summary>
        private static int PartsClear(Fighter first, Fighter second, OrderedMap<string, CapsuleCacheList> firstCapsules, OrderedMap<string, CapsuleCacheList> secondCapsules, ref PartsMemo firstParts, ref PartsMemo secondParts)
        {
            BodyCapsule trunk1 = PartOf(first, firstCapsules, "trunk", ref firstParts);
            BodyCapsule head1 = PartOf(first, firstCapsules, "head", ref firstParts);
            BodyCapsule trunk2 = PartOf(second, secondCapsules, "trunk", ref secondParts);
            BodyCapsule head2 = PartOf(second, secondCapsules, "head", ref secondParts);
            if (trunk1.Missing || head1.Missing || trunk2.Missing || head2.Missing) return 0;
            BodyCapsule shoulders1 = new BodyCapsule(ShoulderCapsule(first));
            BodyCapsule shoulders2 = new BodyCapsule(ShoulderCapsule(second));
            PartBall t1 = BallOf(first, trunk1), h1 = BallOf(first, head1), s1 = BallOf(first, shoulders1);
            PartBall t2 = BallOf(second, trunk2), h2 = BallOf(second, head2), s2 = BallOf(second, shoulders2);
            // (The radius a pair meets at: the head's in the gear it wears, as the loop has it.)
            double headReach1 = head1.Radius * first.Body.Gear.HeadBulk;
            double headReach2 = head2.Radius * second.Body.Gear.HeadBulk;
            int clear = 0;
            // PUSH_PAIRS: trunk-trunk, head-head, head-trunk, trunk-head, shoulders-trunk, trunk-shoulders, shoulders-shoulders.
            if (BallsClear(t1, t2, trunk1.Radius + trunk2.Radius)) clear |= 1;
            if (BallsClear(h1, h2, headReach1 + headReach2)) clear |= 2;
            if (BallsClear(h1, t2, headReach1 + trunk2.Radius)) clear |= 4;
            if (BallsClear(t1, h2, trunk1.Radius + headReach2)) clear |= 8;
            if (BallsClear(s1, t2, shoulders1.Radius + trunk2.Radius)) clear |= 16;
            if (BallsClear(t1, s2, trunk1.Radius + shoulders2.Radius)) clear |= 32;
            if (BallsClear(s1, s2, shoulders1.Radius + shoulders2.Radius)) clear |= 64;
            return clear;
        }

        private struct PartBall
        {
            public double X, Y, Z, Half;
        }

        // A part's axis as WriteCapsuleEnds writes it (its a end, and its b end, scaled by bLength where that is set), the ball round the axis's middle.
        private static PartBall BallOf(Fighter fighter, in BodyCapsule part)
        {
            double[] x = fighter.X;
            int aAt = part.A * 3;
            int bAt = part.B * 3;
            double ax = x[aAt], ay = x[aAt + 1], az = x[aAt + 2];
            double bx, by, bz;
            double? bLength = part.Capsule.BLength;
            if (bLength.HasValue && bLength.Value != 0 && !double.IsNaN(bLength.Value))
            {
                double along = bLength.Value;
                bx = ax + (x[bAt] - ax) * along;
                by = ay + (x[bAt + 1] - ay) * along;
                bz = az + (x[bAt + 2] - az) * along;
            }
            else
            {
                bx = x[bAt];
                by = x[bAt + 1];
                bz = x[bAt + 2];
            }
            double lx = bx - ax, ly = by - ay, lz = bz - az;
            return new PartBall { X = (ax + bx) / 2, Y = (ay + by) / 2, Z = (az + bz) / 2, Half = JsMath.Sqrt(lx * lx + ly * ly + lz * lz) / 2 };
        }

        // (NaN anywhere: the comparison is false, the pair is not told clear.)
        private static bool BallsClear(in PartBall one, in PartBall two, double reach)
        {
            double dx = one.X - two.X, dy = one.Y - two.Y, dz = one.Z - two.Z;
            double apart = JsMath.Sqrt(dx * dx + dy * dy + dz * dz);
            return apart - one.Half - two.Half >= reach + BodiesClearRoom;
        }

        // The furthest any end of the three parts' axes is from the pelvis (m).
        private static double BallRound(double[] x, int pelvis, in BodyCapsule trunk, in BodyCapsule head, in BodyCapsule shoulders)
        {
            double far = 0;
            for (int part = 0; part < 3; part += 1)
            {
                BodyCapsule capsule = part == 0 ? trunk : part == 1 ? head : shoulders;
                for (int end = 0; end < 2; end += 1)
                {
                    int at = (end == 0 ? capsule.A : capsule.B) * 3;
                    double dx = x[at] - x[pelvis];
                    double dy = x[at + 1] - x[pelvis + 1];
                    double dz = x[at + 2] - x[pelvis + 2];
                    double gap = JsMath.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (gap > far || double.IsNaN(gap)) far = gap;
                }
            }
            return far;
        }

        /// <summary>
        /// physics.js:8621 pushApart. Bodies meet: trunks, shoulders and heads cannot overlap. The push is shared by inverse mass,
        /// so a heavy fighter moves a light one; and a charge that arrives fast hands its momentum over in a collision. The body
        /// is its trunk (pelvis to collarbones, as deep as the chest) and the breadth of its shoulders (joint to joint, as thick
        /// as the deltoid over them). Whichever of them touch, a pair's bodies are one crash (at the deepest touch): a shoulder
        /// and a chest meeting together are not two.
        /// </summary>
        private static void PushApart(World world, Fighter first, Fighter second)
        {
            CfgWorld cfg = W(world);
            Capsules.Of(world.Tables, first);
            Capsules.Of(world.Tables, second);
            OrderedMap<string, CapsuleCacheList> firstCapsules = first.CapsuleCache.ByKey;
            OrderedMap<string, CapsuleCacheList> secondCapsules = second.CapsuleCache.ByKey;
            bool body = false;
            double bodyDepth = 0;
            double[] bodyNormal = null;
            // One of them just back from a pose (chooseDetail), which touched no one: the overlap it was left in is undone as a
            // placement (prev moved with x), not turned into a speed. Two trunks 0.2 m into each other, put apart in one substep, met
            // at 30 m/s and knocked each other cold.
            bool placed = first.UnposedAt == world.Steps || second.UnposedAt == world.Steps;
            // A man asleep is held still, whole (SolverPhases.Finish): he gives no way, and the other is put out of him by all the depth, as off the ground.
            bool firstHeld = !placed && Solver.Asleep(world.Tables, first);
            bool secondHeld = !placed && Solver.Asleep(world.Tables, second);
            int pairs = RunsUnder(world, first) || RunsUnder(world, second) ? PushAndLegPairCount : PushPairCount;
            double[] segmentPair = world.Engine.Physics.SegmentPair;
            PartsMemo firstParts = default, secondParts = default;
            // Bodies whose trunks, heads and shoulders cannot reach each other (told by a bound with room to spare) touch in no pair: the loop is skipped.
            int clearPairs = 0;
            if (pairs == PushPairCount)
            {
                if (BodiesClear(first, second, firstCapsules, secondCapsules, ref firstParts, ref secondParts)) pairs = 0;
                else clearPairs = PartsClear(first, second, firstCapsules, secondCapsules, ref firstParts, ref secondParts);
            }
            // (A pair that touched pushed particles about: the balls were drawn before it, and tell nothing of the pairs after.)
            bool pushed = false;
            for (int pair = 0; pair < pairs; pair += 1) // js-for-of
            {
                // (A pair of parts told clear by their balls, with nothing moved since they were drawn: the loop would pass it by with no write.)
                if (!pushed && ((clearPairs >> pair) & 1) != 0) continue;
                string firstKey = PairKey(pair, false);
                string secondKey = PairKey(pair, true);
                BodyCapsule one = PartOf(first, firstCapsules, firstKey, ref firstParts);
                BodyCapsule two = PartOf(second, secondCapsules, secondKey, ref secondParts);
                // A part cut off no longer meets anything.
                if (one.Missing || two.Missing) continue;
                // Clear of each other is told in numbers; the vectors are made only for parts that touch.
                WriteCapsuleEnds(segmentPair, 0, first, one);
                WriteCapsuleEnds(segmentPair, 6, second, two);
                double distance = SegmentsGap(segmentPair);
                // A head meets another in whatever it wears (a great helm is a can well wider than the head).
                double reach = one.Radius * (firstKey == "head" ? first.Body.Gear.HeadBulk : 1) + two.Radius * (secondKey == "head" ? second.Body.Gear.HeadBulk : 1);
                if (distance >= reach || distance < 1e-9) continue;
                pushed = true;
                if (placed)
                {
                    if (first.UnposedAt == world.Steps) first.PoseOverlapAt = world.Steps;
                    if (second.UnposedAt == world.Steps) second.PoseOverlapAt = world.Steps;
                }
                // (CapsuleEnds' ends, in the world's pool and given back once the closest points are made; the offset between them in numbers.)
                V3Pool endsVec = world.Engine.Physics.Vec;
                int endsMark = endsVec.Mark();
                double[] firstA = endsVec.Point(first.X, (int)one.A);
                double[] firstB = endsVec.Point(first.X, (int)one.B);
                double firstLength = one.Capsule.BLength ?? 0;
                if (firstLength != 0 && !double.IsNaN(firstLength)) firstB = endsVec.Lerp(firstA, firstB, firstLength);
                double[] secondA = endsVec.Point(second.X, (int)two.A);
                double[] secondB = endsVec.Point(second.X, (int)two.B);
                double secondLength = two.Capsule.BLength ?? 0;
                if (secondLength != 0 && !double.IsNaN(secondLength)) secondB = endsVec.Lerp(secondA, secondB, secondLength);
                Closest closest = ClosestBetweenInto(world.Engine.Physics.PushClosest, firstA, firstB, secondA, secondB);
                endsVec.Release(endsMark);
                double nearX = closest.OnFirst[0] - closest.OnSecond[0];
                double nearY = closest.OnFirst[1] - closest.OnSecond[1];
                double nearZ = closest.OnFirst[2] - closest.OnSecond[2];
                double[] normal = { nearX * (1 / distance), nearY * (1 / distance), nearZ * (1 / distance) };
                // A limp man awake with another's body under his (the push on him has a part upward) lies on it: noted, for when he sleeps (Solver.SupportAwake).
                if (!placed)
                {
                    if (normal[1] > 0 && !firstHeld && Solver.IsLimp(first)) Solver.NoteRest(first, second);
                    else if (normal[1] < 0 && !secondHeld && Solver.IsLimp(second)) Solver.NoteRest(second, first);
                }
                // Body against body (trunk or shoulders, the trunk's mass either way): the deepest touch is the crash, after the loop.
                if (BodyPart(firstKey) && BodyPart(secondKey))
                {
                    if (!body || reach - distance > bodyDepth)
                    {
                        body = true;
                        bodyDepth = reach - distance;
                        bodyNormal = normal;
                    }
                }
                else if (!UnderLegKey(firstKey) && !UnderLegKey(secondKey)) CrashBodies(world, first, second, firstKey, secondKey, normal);
                else LeapOn(world, UnderLegKey(firstKey) ? second : first, UnderLegKey(firstKey) ? first : second);
                // (`[[first, one.a, ...], [first, one.b, ...], [second, two.a, ...], [second, two.b, ...]].filter(share > 0)`.)
                double shareA = firstHeld ? 0 : one.A == one.B ? 1 : 1 - closest.S;
                double shareB = firstHeld || one.A == one.B ? 0 : closest.S;
                double shareC = secondHeld ? 0 : two.A == two.B ? 1 : 1 - closest.T;
                double shareD = secondHeld || two.A == two.B ? 0 : closest.T;
                double total = 0;
                if (shareA > 0) total += first.InvMass[one.A] * shareA;
                if (shareB > 0) total += first.InvMass[one.B] * shareB;
                if (shareC > 0) total += second.InvMass[two.A] * shareC;
                if (shareD > 0) total += second.InvMass[two.B] * shareD;
                // (A small body against a leg is eased out, no faster than UNDER_LEG_EASE m/s: put out of a deep overlap in one substep it would fly.)
                double depth = UnderLegKey(firstKey) || UnderLegKey(secondKey) ? Js.Min(reach - distance, UnderLegEase * world.LastDt / cfg.Substeps) : reach - distance;
                if (shareA > 0) Ease(first, one.A, shareA, 1, depth, total, normal, placed);
                if (shareB > 0) Ease(first, one.B, shareB, 1, depth, total, normal, placed);
                if (shareC > 0) Ease(second, two.A, shareC, -1, depth, total, normal, placed);
                if (shareD > 0) Ease(second, two.B, shareD, -1, depth, total, normal, placed);
            }
            if (body)
            {
                CrashBodies(world, first, second, "trunk", "trunk", bodyNormal);
                // (Kept for the step's press: physics/press.js.)
                Press.RecordContact(world, first, second, bodyNormal, bodyDepth);
            }
            // A shield held in front is what a body running into the man meets first.
            CrashIntoShield(world, first, second);
            CrashIntoShield(world, second, first);
            // A man on his feet walking into one on the floor.
            TrodOver(world, first, second);
            TrodOver(world, second, first);
        }

        // physics.js:8665-8671, one share: the particle put out by its part of the depth (as a placement too, `placed`).
        private static void Ease(Fighter fighter, int index, double share, double sign, double depth, double total, double[] normal, bool placed)
        {
            double amount = (depth * fighter.InvMass[index] * share) / total;
            for (int axis = 0; axis < 3; axis += 1)
            {
                fighter.X[index * 3 + axis] += sign * normal[axis] * amount;
                if (placed) fighter.Prev[index * 3 + axis] += sign * normal[axis] * amount;
            }
        }

        // physics.js:8686 TROD_LEGS: [legKey, top, bottom] for each leg capsule, in the source's order.
        private const int TrodLegCount = 4;
        private static string TrodLegKey(int k) => k == 0 ? "lShank" : k == 1 ? "rShank" : k == 2 ? "lThigh" : "rThigh";
        private static int TrodLegTop(int k) => k == 0 ? P.LKnee : k == 1 ? P.RKnee : k == 2 ? P.LHip : P.RHip;
        private static int TrodLegBottom(int k) => k == 0 ? P.LFoot : k == 1 ? P.RFoot : k == 2 ? P.LKnee : P.RKnee;

        // physics.js:8687 TROD_BODY.
        private const int TrodBodyCount = 2;
        private static string TrodBodyKey(int k) => k == 0 ? "trunk" : "head";

        /// <summary>
        /// physics.js:8697 trodOver. A man on his feet whose leg runs into one on the floor (WORLD.trod): the leg, with `legDrive`
        /// of his weight behind it, meets the body there at the speed they close (a collision of the two, `restitution`); the man
        /// on the floor holds by the grip of his weight on the ground (WORLD.crash.brace). Past that hold he is shoved, and one on
        /// his knees shoved `flatFrom` m/s or more is knocked flat; the leg stopped by `tripFrom` m/s or more trips the walker over
        /// him. Reckoned in a small fight (WORLD.tiers.full fighters or fewer) and, in a big one, only where the player is one of the two.
        /// </summary>
        private static void TrodOver(World world, Fighter walker, Fighter lying)
        {
            CfgWorld cfg = W(world);
            CfgWorldTrod spec = cfg.Trod;
            if (walker.State != "up" || walker.Crawling == true || walker.Mount != null || walker.Air == true || !Footing.LyingLow(world.Tables.Config, world.Memo, lying) || lying.Mount != null) return;
            if (world.Fighters.Count > cfg.Tiers.Full && walker.Player != true && lying.Player != true) return;
            if (RunsUnder(world, walker) || RunsUnder(world, lying)) return;
            string key = "trod:" + world.Engine.Ai.Scratch.IdTexts.Of(walker.Id) + ":" + world.Engine.Ai.Scratch.IdTexts.Of(lying.Id);
            if (world.Bumps == null) { world.Bumps = new OrderedMap<string, double>(); }
            if (world.Time - (world.Bumps.TryGetValue(key, out double last) ? last : double.NegativeInfinity) < cfg.Crash.Cooldown) return;
            OrderedMap<string, CapsuleCacheList> legs = walker.CapsuleCache.ByKey;
            OrderedMap<string, CapsuleCacheList> body = lying.CapsuleCache.ByKey;
            for (int l = 0; l < TrodLegCount; l += 1) // js-for-of
            {
                string legKey = TrodLegKey(l);
                int top = TrodLegTop(l);
                int bottom = TrodLegBottom(l);
                if (!legs.TryGetValue(legKey, out CapsuleCacheList leg) || leg == null) continue;
                for (int b = 0; b < TrodBodyCount; b += 1) // js-for-of
                {
                    if (!body.TryGetValue(TrodBodyKey(b), out CapsuleCacheList part) || part == null) continue;
                    double[][] legEnds = Capsules.CapsuleEnds(walker, leg);
                    double[][] partEnds = Capsules.CapsuleEnds(lying, part);
                    Closest closest = ClosestBetween(legEnds[0], legEnds[1], partEnds[0], partEnds[1]);
                    double[] offset = V3.Sub(closest.OnSecond, closest.OnFirst);
                    double distance = V3.Length(offset);
                    if (distance >= leg.Radius + part.Radius || distance < 1e-9) continue;
                    // (Level: what the leg drives into him along the ground.)
                    double[] along = { offset[0], 0, offset[2] };
                    double flat = V3.Length(along);
                    if (flat < 1e-6) continue;
                    double[] direction = V3.Scale(along, 1 / flat);
                    double[] legVelocity = V3.Lerp(Fighters.Point(walker.V, top), Fighters.Point(walker.V, bottom), closest.S);
                    double closing = V3.Dot(V3.Sub(legVelocity, CrashVelocity(lying, "trunk")), direction);
                    if (closing < spec.From) continue;
                    world.Bumps[key] = world.Time;
                    double legMass = (legKey[0] == 'l' ? walker.Body.LimbKg.LLeg : walker.Body.LimbKg.RLeg) + spec.LegDrive * N(walker.Body.MassKg);
                    double floorMass = N(lying.Body.MassKg);
                    double exchanged = ((legMass * floorMass) / (legMass + floorMass)) * closing * (1 + spec.Restitution);
                    double hold = cfg.Crash.Brace.Grip * floorMass * cfg.Gravity * cfg.Crash.Brace.Seconds;
                    // Held, he is as a wall to the leg: it is stopped against him as far as his hold goes.
                    double onLeg = exchanged > hold ? exchanged : Js.Min(legMass * closing * (1 + spec.Restitution), hold);
                    double shoved = Js.Max(0, exchanged - hold);
                    double shovedSpeed = shoved / floorMass;
                    double legStopped = onLeg / legMass;
                    if (shoved > 0) world.PendingImpulses.Add(new Impulse { Fighter = lying, Shares = TrunkShares(), Direction = direction, ImpulseValue = shoved });
                    world.PendingImpulses.Add(new Impulse { Fighter = walker, Shares = new List<double[]> { new double[] { bottom, 1 }, new double[] { top, 0.5 } }, Direction = V3.Scale(direction, -1), ImpulseValue = onLeg });
                    var effects = new List<string>();
                    if (lying.Crawling == true && lying.State == "up" && shovedSpeed >= spec.FlatFrom)
                    {
                        Balance.Fall(world, lying, "knocked flat by a man walking into him");
                        effects.Add("knocked flat");
                    }
                    if (legStopped >= spec.TripFrom)
                    {
                        Balance.Fall(world, walker, "tripped over a man on the floor");
                        effects.Add("tripped");
                    }
                    world.Events.Add(new SimEvent { Time = world.Time, Kind = "trod", Attacker = walker.Id, Defender = lying.Id, Speed = closing, Impulse = onLeg, Shoved = shovedSpeed, LegStopped = legStopped, Point = closest.OnSecond, Effects = effects.Count != 0 ? effects : new List<string> { "walks into a man on the floor" } });
                    return;
                }
            }
        }

        // physics.js:109 TRUNK_PARTICLES (pelvis, lHip, rHip, neck, lShoulder, rShoulder), C7.1's constant: its count and members.
        private const int TrunkParticleCount = 6;
        private static int TrunkParticle(int k) => k == 0 ? P.Pelvis : k == 1 ? P.LHip : k == 2 ? P.RHip : k == 3 ? P.Neck : k == 4 ? P.LShoulder : P.RShoulder;

        // `TRUNK_PARTICLES.map((index) => [index, 1])`.
        private static List<double[]> TrunkShares()
        {
            var shares = new List<double[]>(TrunkParticleCount);
            for (int k = 0; k < TrunkParticleCount; k += 1) shares.Add(new double[] { TrunkParticle(k), 1 });
            return shares;
        }
    }
}
