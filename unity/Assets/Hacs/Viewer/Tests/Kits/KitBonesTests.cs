using System;
using Hacs.Sim;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>The kit bones' solver (<see cref="KitBones"/>) on the rig's own posed frames. No UnityEngine here (unity/dotnet-kits runs it too).</summary>
    public sealed class KitBonesTests
    {
        private static readonly double[] Lengths = { 0.0679536, 0.4286304, 0.426888, 0.470448, 0.21030768, 0.1864368, 0.36804488688, 0.309276, 0.32739696, 0.095832 };
        private const double Rad = Math.PI / 180;

        private static BodyRecord Body(double size = 1)
        {
            var body = new BodyRecord { HeightM = 1.7424 * size };
            for (int i = 0; i < Lengths.Length; i++) body.Lengths[i] = Lengths[i] * size;
            return body;
        }

        /// <summary>A man standing, his thighs and shins turned (degrees forward, out, and the knee's bend), his trunk leant forward and to the left.</summary>
        private sealed class Man
        {
            public double LThigh, LOut, LShin, RThigh, ROut, RShin, Lean, Roll, Height = 0.92, Elbow;
            public D3 At;

            public BoneFrame[] Frames()
            {
                BodyRecord body = Body();
                D3[] p = Rig.BindPoints(body);
                D3 Way(double forward, double outward, double side) => new D3(Math.Sin(forward * Rad) * Math.Cos(outward * Rad), -Math.Cos(forward * Rad) * Math.Cos(outward * Rad), side * Math.Sin(outward * Rad));
                D3 pelvis = D3.Add(At, new D3(0, Height, 0));
                var up = D3.Normalize(new D3(Math.Tan(Lean * Rad), 1, Math.Tan(Roll * Rad)));
                D3 across = D3.Normalize(D3.Sub(new D3(0, 0, 1), D3.Scale(up, up.Z)));
                p[P.Pelvis] = pelvis;
                p[P.Neck] = D3.Add(pelvis, D3.Scale(up, Lengths[BodyRecord.Trunk]));
                p[P.Head] = D3.Add(p[P.Neck], D3.Scale(up, Lengths[BodyRecord.NeckToHead]));
                foreach (int side in new[] { 1, -1 })
                {
                    bool l = side > 0;
                    D3 hip = D3.Add(pelvis, D3.Scale(across, side * Lengths[BodyRecord.HipSpan] / 2));
                    double forward = l ? LThigh : RThigh, outward = l ? LOut : ROut, bend = l ? LShin : RShin;
                    p[l ? P.LHip : P.RHip] = hip;
                    D3 knee = p[l ? P.LKnee : P.RKnee] = D3.Add(hip, D3.Scale(Way(forward, outward, side), Lengths[BodyRecord.Thigh]));
                    p[l ? P.LFoot : P.RFoot] = D3.Add(knee, D3.Scale(Way(forward - bend, outward, side), Lengths[BodyRecord.Shank]));
                    D3 shoulder = p[l ? P.LShoulder : P.RShoulder] = D3.Add(p[P.Neck], D3.Add(D3.Scale(up, -0.04), D3.Scale(across, side * Lengths[BodyRecord.ShoulderSpan] / 2)));
                    D3 elbow = p[l ? P.LElbow : P.RElbow] = D3.Add(shoulder, new D3(0, -Lengths[BodyRecord.UpperArm], 0));
                    p[l ? P.LHand : P.RHand] = D3.Add(elbow, D3.Scale(Way(Elbow, 0, 1), Lengths[BodyRecord.ForearmToFist]));
                }
                var frames = new BoneFrame[Rig.BoneCount];
                new Rig(body).BoneFrames(p, frames);
                return frames;
            }
        }

        private static BoneFrame[] Bind(double size = 1)
        {
            var frames = new BoneFrame[Rig.BoneCount];
            BodyRecord body = Body(size);
            new Rig(body).BoneFrames(Rig.BindPoints(body), frames);
            return frames;
        }

        private static KitStop Capsule(BoneFrame[] bind, int bone, double from, double to, double ra, double rb) =>
            new KitStop { Bone = bone, A = D3.Add(bind[bone].Origin, D3.Scale(bind[bone].Y, from)), B = D3.Add(bind[bone].Origin, D3.Scale(bind[bone].Y, to)), Ra = ra, Rb = rb };

        /// <summary>A chain of <paramref name="segments"/> down a skirt's front (or back) over one leg, stopped by it.</summary>
        private static KitBone[] Panel(BoneFrame[] bind, int side, bool front, int segments)
        {
            int thigh = side > 0 ? Rig.LThigh : Rig.RThigh, shin = side > 0 ? Rig.LShin : Rig.RShin;
            KitStop[] leg = { Capsule(bind, thigh, 0.04, 0.22, 0.09, 0.08), Capsule(bind, thigh, 0.22, 0.42, 0.08, 0.065), Capsule(bind, shin, 0, 0.2, 0.065, 0.06), Capsule(bind, shin, 0.2, 0.4, 0.06, 0.05) };
            var bones = new KitBone[segments];
            D3 outward = new D3(front ? 1 : -1, 0, 0), rest = new D3(0, -1, 0);
            double length = 0.6 / segments;
            for (int k = 0; k < segments; k++)
                bones[k] = new KitBone
                {
                    Name = "panel" + k, Hinge = true, Parent = k == 0 ? Rig.Pelvis : Rig.BoneCount + k - 1, Joint = new D3(outward.X * 0.12, bind[Rig.Pelvis].Origin.Y + 0.03 - k * length, side * 0.09), Rest = rest, Axis = D3.Cross(rest, outward),
                    Length = length, HalfWidth = 0.12, Limit = (k == 0 ? 20 : 75) * Rad, Pushed = 150 * Rad, Slide = k == 0 ? 0.05 : 0, Stops = leg,
                };
            return bones;
        }

        private static readonly KitAir Air = new KitAir { GroundY = double.NegativeInfinity };

        private static Affine[] Posed(KitBones kit, BoneFrame[] frames, KitSwing swing = null, double dt = 0, KitAir? air = null, bool hold = false)
        {
            var into = new Affine[kit.Count];
            KitBones.RigInto(KitWearer.Fit(kit.Bind, kit.Bind, null, 1), frames, into);
            kit.Pose(frames, null, 1, air ?? Air, swing ?? new KitSwing(kit.Hinges, false), dt, hold, into);
            return into;
        }

        /// <summary>How far (m) the leg's capsules stand out through a posed segment, over its own width and length. Where the leg has the
        /// hinge itself inside it past what the slide can clear (a thigh raised level over a hinge at the hip), no angle would do, and it is not counted.</summary>
        private static double Through(KitBones kit, int k, Affine[] posed)
        {
            KitBone bone = kit.Bones[k];
            Affine m = posed[Rig.BoneCount + k];
            D3 joint = m.Point(bone.Joint), rest = m.Vector(bone.Rest), axis = m.Vector(bone.Axis), outward = D3.Cross(axis, rest);
            double worst = 0;
            foreach (KitStop stop in bone.Stops)
            {
                double own = 0;
                bool holds = false;
                for (int s = 0; s <= 40; s++)
                {
                    double t = s / 40.0, r = stop.Ra + (stop.Rb - stop.Ra) * t;
                    D3 to = D3.Sub(posed[stop.Bone].Point(D3.Add(stop.A, D3.Scale(D3.Sub(stop.B, stop.A), t))), joint);
                    double x = D3.Dot(to, rest), y = D3.Dot(to, outward);
                    holds |= x * x + y * y < r * r;
                    if (Math.Abs(D3.Dot(to, axis)) <= bone.HalfWidth && x >= 0 && x <= bone.Length) own = Math.Max(own, y + r);
                }
                if (!holds) worst = Math.Max(worst, own);
            }
            return worst;
        }

        /// <summary>
        /// How far a leg may stand out through a piece it stops (m). The stop is exact but for a capsule's taper: its surface leans by the taper, the distances here are taken
        /// square to its bone (0.2 mm at most on these legs).
        /// </summary>
        private const double Bulge = 0.001;

        [Test]
        public void ALegSweptThroughItsRangeNeverComesThroughThePanel()
        {
            BoneFrame[] bind = Bind();
            double worst = 0;
            string where = "";
            foreach (int segments in new[] { 1, 2, 3 })
                foreach (bool front in new[] { true, false })
                {
                    var kit = new KitBones(bind, Panel(bind, 1, front, segments));
                    for (int thigh = -40; thigh <= 100; thigh += 2)
                        for (int outward = 0; outward <= 30; outward += 10)
                            for (int bend = 0; bend <= 120; bend += 20)
                            {
                                // (a heel drawn up past level behind him is over the panel, not under it: nothing a hinge's stop can lift)
                                if (bend - thigh > 110) continue;
                                Affine[] posed = Posed(kit, new Man { LThigh = thigh, LOut = outward, LShin = bend, Lean = 5 }.Frames());
                                for (int k = 0; k < segments; k++)
                                {
                                    double through = Through(kit, k, posed);
                                    if (through <= worst) continue;
                                    worst = through;
                                    where = (front ? "front" : "back") + " segment " + k + " of " + segments + ", thigh " + thigh + " out " + outward + " bend " + bend;
                                }
                            }
                }
            TestContext.Out.WriteLine("worst " + (worst * 1000).ToString("F2") + " mm: " + where);
            Assert.That(worst, Is.LessThan(Bulge), where);
        }

        /// <summary>A piece modelled close on a leg, as a pleated skirt is, is lifted clear of it before the leg has turned at all, and where it turns away and out.</summary>
        [Test]
        public void APieceModelledCloseOnTheLegIsClearOfItAtRest()
        {
            BoneFrame[] bind = Bind();
            foreach (bool front in new[] { true, false })
            {
                KitBone[] bones = Panel(bind, 1, front, 2);
                foreach (KitBone bone in bones) bone.Joint.X -= (front ? 1 : -1) * 0.04;
                var kit = new KitBones(bind, bones);
                foreach ((int thigh, int outward, int bend) in new[] { (0, 0, 0), (0, 20, 0), (10, 10, 20), (-15, 0, 10), (90, 30, 90), (60, 30, 60) })
                {
                    Affine[] posed = Posed(kit, new Man { LThigh = thigh, LOut = outward, LShin = bend }.Frames());
                    for (int k = 0; k < 2; k++) Assert.That(Through(kit, k, posed), Is.LessThan(Bulge), (front ? "front " : "back ") + k + ", thigh " + thigh + " out " + outward + " bend " + bend);
                }
            }
        }

        [Test]
        public void AStandingManIsAsHeWasModelled()
        {
            KitFile file = KitFile.Read(KitSample.Make());
            BoneFrame[] bind = KitBodies.Bind(file.Body, out _);
            var kit = new KitBones(bind, file.Bones);
            Affine[] posed = Posed(kit, bind);
            var p = new D3(0.1, 0.9, 0.05);
            for (int k = 0; k < kit.Count; k++) Assert.That(D3.Length(D3.Sub(posed[k].Point(p), p)), Is.LessThan(1e-5), "bone " + k);
        }

        [Test]
        public void AMixTakesItsShareAndStaysRigid()
        {
            BoneFrame[] bind = Bind();
            KitBone Mix(double share) => new KitBone { Name = "mix" + share, A = Rig.LUpperArm, B = Rig.LForearm, Share = share };
            var kit = new KitBones(bind, new[] { Mix(0), Mix(0.25), Mix(0.5), Mix(1) });
            foreach (double bend in new[] { 0.0, 40, 90, 130 })
            {
                BoneFrame[] frames = new Man { Elbow = bend }.Frames();
                Affine[] posed = Posed(kit, frames);
                Affine a = Affine.TurnOf(frames[Rig.LUpperArm], bind[Rig.LUpperArm]), b = Affine.TurnOf(frames[Rig.LForearm], bind[Rig.LForearm]);
                Affine.TurnBetween(a, b, out _, out double whole);
                for (int k = 0; k < 4; k++)
                {
                    Affine m = posed[Rig.BoneCount + k];
                    Assert.That(D3.Dot(m.X, D3.Cross(m.Y, m.Z)), Is.EqualTo(1).Within(1e-9), "rigid");
                    Affine.TurnBetween(a, m, out _, out double turned);
                    Assert.That(turned, Is.EqualTo(whole * kit.Bones[k].Share).Within(1e-6), "share " + kit.Bones[k].Share + " at " + bend);
                    Assert.That(D3.Length(D3.Sub(m.Point(bind[Rig.LForearm].Origin), frames[Rig.LForearm].Origin)), Is.LessThan(1e-9), "on the joint");
                }
            }
        }

        [Test]
        public void LeftAndRightMirror()
        {
            BoneFrame[] bind = Bind();
            KitBones left = new KitBones(bind, Panel(bind, 1, true, 2)), right = new KitBones(bind, Panel(bind, -1, true, 2));
            for (int thigh = -30; thigh <= 90; thigh += 15)
            {
                Affine[] l = Posed(left, new Man { LThigh = thigh, LOut = 12, LShin = 40 }.Frames()), r = Posed(right, new Man { RThigh = thigh, ROut = 12, RShin = 40 }.Frames());
                for (int k = 0; k < 2; k++)
                {
                    D3 p = l[Rig.BoneCount + k].Point(new D3(0.12, 0.5, 0.1)), q = r[Rig.BoneCount + k].Point(new D3(0.12, 0.5, -0.1));
                    Assert.That(D3.Length(D3.Sub(p, new D3(q.X, q.Y, -q.Z))), Is.LessThan(1e-9), "segment " + k + " at " + thigh);
                }
            }
        }

        [Test]
        public void APlumeLeansTheWayItIsTippedAndNeverJumps()
        {
            BoneFrame[] bind = Bind();
            var kit = new KitBones(bind, new[]
            {
                new KitBone { Name = "plume", Hinge = true, Free = true, Parent = Rig.Pelvis, Joint = new D3(0, 1.8, 0), Rest = new D3(0, 1, 0), Length = 0.15, Limit = 0.6, Hang = 0.6 },
            });
            D3 before = default;
            for (int step = 0; step <= 720; step++)
            {
                double a = step * Math.PI / 360;
                Affine[] posed = Posed(kit, new Man { Lean = 14 * Math.Cos(a), Roll = 14 * Math.Sin(a) }.Frames());
                D3 rest = posed[Rig.Pelvis].Vector(D3.UnitY), now = posed[Rig.BoneCount].Vector(D3.UnitY);
                double tipped = Math.Acos(rest.Y), leans = Math.Acos(Math.Min(1, D3.Dot(rest, now)));
                Assert.That(now.Y, Is.LessThan(rest.Y), "it leans on down");
                Assert.That(leans, Is.EqualTo(tipped * 0.6).Within(0.002), "by its share");
                if (step > 0) Assert.That(D3.Length(D3.Sub(now, before)), Is.LessThan(0.01), "no jump at " + step);
                before = now;
            }
        }

        [Test]
        public void TheGroundStopsTheTip()
        {
            BoneFrame[] bind = Bind();
            KitBone[] bones = Panel(bind, 1, false, 2);
            foreach (KitBone bone in bones) { bone.Ground = true; bone.Stops = Array.Empty<KitStop>(); }
            var kit = new KitBones(bind, bones);
            for (double height = 0.9; height > 0.3; height -= 0.02)
            {
                Affine[] posed = Posed(kit, new Man { Height = height, LThigh = 60, LShin = 100 }.Frames(), air: new KitAir { GroundY = 0 });
                for (int k = 0; k < 2; k++)
                    Assert.That(posed[Rig.BoneCount + k].Point(D3.Add(bones[k].Joint, D3.Scale(bones[k].Rest, bones[k].Length))).Y, Is.GreaterThan(0.0), "segment " + k + " at " + height);
            }
        }

        [Test]
        public void AManLyingDownKeepsHisPiecesAtRest()
        {
            BoneFrame[] bind = Bind();
            KitBone[] bones = Panel(bind, 1, true, 1);
            bones[0].Stops = Array.Empty<KitStop>();
            var kit = new KitBones(bind, bones);
            var swing = new KitSwing(1, false);
            Posed(kit, new Man { Lean = 88 }.Frames(), swing);
            Assert.That(swing.Angle[0], Is.EqualTo(0).Within(1e-9));
            Posed(kit, new Man { Lean = 10 }.Frames(), swing);
            Assert.That(swing.Angle[0] / Rad, Is.EqualTo(10).Within(0.5), "leaning, it hangs plumb");
        }

        /// <summary>His skirt lies with his legs: once down, however he fell, no panel of the Ming officer's stands up from its belt or from the segment over it.</summary>
        [Test]
        public void ASkirtLiesWithTheLegsOfAManDown([Values("face", "hips high", "side", "other side", "back")] string how)
        {
            string root = TestContext.CurrentContext.TestDirectory;
            while (!System.IO.Directory.Exists(System.IO.Path.Combine(root, "Assets"))) root = System.IO.Path.GetDirectoryName(root);
            KitFile file = KitFile.Read(System.IO.File.ReadAllBytes(System.IO.Path.Combine(root, "Assets/Hacs/Viewer/Resources/Armour/Kits/BrigandineFamily.near.kit.bytes"))).Only("MingOfficer", KitRecipes.All["MingOfficer"].Parts);
            BoneFrame[] bind = Bind();
            var kit = new KitBones(bind, file.Bones);
            Man end = how == "face" ? new Man { Lean = 86, LThigh = -84, RThigh = -86, Height = 0.16 }
                : how == "hips high" ? new Man { Lean = 88, LThigh = -60, RThigh = -62, LShin = 20, RShin = 20, Height = 0.35 }
                : how == "side" ? new Man { Lean = 80, Roll = 84, LThigh = -80, RThigh = -50, LShin = 20, RShin = 40, Height = 0.18 }
                : how == "other side" ? new Man { Lean = 80, Roll = -84, LThigh = -80, RThigh = -50, LShin = 20, RShin = 40, Height = 0.18 }
                : new Man { Lean = -86, LThigh = 80, RThigh = 84, Height = 0.16 };
            var swing = new KitSwing(kit.Hinges, true);
            var into = new Affine[kit.Count];
            for (int f = 0; f <= 120; f++)
            {
                double t = Math.Min(1, f / 60.0);
                t *= t;
                BoneFrame[] frames = new Man
                {
                    Lean = end.Lean * t, Roll = end.Roll * t, LThigh = end.LThigh * t, RThigh = end.RThigh * t, LShin = end.LShin * t, RShin = end.RShin * t, Height = 0.92 + (end.Height - 0.92) * t,
                }.Frames();
                KitBones.RigInto(KitWearer.Fit(bind, bind, null, 1), frames, into);
                kit.Pose(frames, null, 1, new KitAir { GroundY = 0 }, swing, 1 / 60.0, false, into);
            }
            for (int k = 0; k < kit.Bones.Length; k++)
            {
                KitBone bone = kit.Bones[k];
                if (!bone.Hinge || !bone.Name.StartsWith("skirt", StringComparison.Ordinal)) continue;
                Affine at = into[Rig.BoneCount + k];
                Assert.That(at.Point(D3.Add(bone.Joint, D3.Scale(bone.Rest, bone.Length))).Y, Is.LessThan(at.Point(bone.Joint).Y + 0.05), bone.Name);
            }
        }

        [Test]
        public void TheSpringSwingsOnSettlesAndIsNoMoreThanAMomentBehindTheLeg()
        {
            BoneFrame[] bind = Bind();
            var kit = new KitBones(bind, Panel(bind, 1, true, 2));
            var swing = new KitSwing(kit.Hinges, true);
            const double dt = 1.0 / 60;
            double most = 0, behind = 0;
            // (a run of 5 m/s, stopped in a quarter of a second, then standing)
            double at = 0;
            for (int frame = 0; frame < 260; frame++)
            {
                at += 5 * dt * Math.Max(0, Math.Min(1, 1 - (frame - 60) / 15.0));
                double stride = frame < 60 ? 35 * Math.Sin(frame * 0.3) : 0;
                BoneFrame[] frames = new Man { At = new D3(at, 0, 0), LThigh = stride, LShin = Math.Max(0, -stride) }.Frames();
                var stateless = new KitSwing(kit.Hinges, false);
                Posed(kit, frames, stateless);
                Affine[] posed = Posed(kit, frames, swing, dt);
                // (struck, it gathers speed: a moment behind a leg that starts at once, and never so at rest)
                if (frame < 90) behind = Math.Max(behind, Through(kit, 0, posed));
                else Assert.That(Through(kit, 0, posed), Is.LessThan(Bulge), "frame " + frame);
                if (frame > 62 && frame < 90) most = Math.Max(most, swing.Angle[0]);
                if (frame > 200) Assert.That(swing.Angle[0], Is.EqualTo(stateless.Angle[0]).Within(0.02), "settled, frame " + frame);
            }
            Assert.That(most, Is.GreaterThan(0.1), "it swings on when he stops");
            Assert.That(behind, Is.LessThan(0.03), "behind the leg");
        }

        /// <summary>The Bayara's own skirt (every kit's of the family), its panels and the lines of its curtain.</summary>
        private static KitBones Bayara(BoneFrame[] bind)
        {
            string root = TestContext.CurrentContext.TestDirectory;
            while (!System.IO.Directory.Exists(System.IO.Path.Combine(root, "Assets"))) root = System.IO.Path.GetDirectoryName(root);
            return new KitBones(bind, KitFile.Read(System.IO.File.ReadAllBytes(System.IO.Path.Combine(root, "Assets/Hacs/Viewer/Resources/Armour/Kits/BrigandineFamily.near.kit.bytes"))).Only("Bayara", KitRecipes.All["Bayara"].Parts).Bones);
        }

        /// <summary>A man at <paramref name="t"/> s who stands a second and then runs at <paramref name="speed"/> m/s; <paramref name="legs"/>: his legs go, else he is carried along as he stands.</summary>
        private static BoneFrame[] Runner(double t, double speed, bool legs)
        {
            double run = Math.Max(0, t - 1), up = Math.Min(1, run / 0.4), x = speed * (run < 0.4 ? run * run / 0.8 : run - 0.2), a = legs ? up : 0, p = run * 2 * Math.PI * 1.45;
            return new Man
            {
                At = new D3(x, 0, 0), Lean = 8 * a, LThigh = a * (18 + 38 * Math.Sin(p)), RThigh = a * (18 - 38 * Math.Sin(p)), LShin = a * (50 + 40 * Math.Cos(p)), RShin = a * (50 - 40 * Math.Cos(p)),
                Height = 0.92 + 0.03 * a * Math.Cos(2 * p),
            }.Frames();
        }

        /// <summary>The seconds from one drawn frame to the next: even, or as an uneven machine draws them.</summary>
        private static double Drawn(int rate, System.Random rnd) => rate > 0 ? 1.0 / rate : 1 / (30 + 15 * rnd.NextDouble());

        /// <summary>12-26, the owner: a running Bayara "glitches". The heel threw the panels over at up to 2300 degrees a second; a flap may lift, it may not snap, nor go past where the leg is.</summary>
        [Test]
        public void ARunLiftsThePanelsAndNeverSnapsThem([Values(30, 60, 120, 0)] int rate)
        {
            BoneFrame[] bind = Bind();
            KitBones kit = Bayara(bind);
            var swing = new KitSwing(kit.Hinges, true);
            var into = new Affine[kit.Count];
            var rnd = new System.Random(3);
            var before = new double[kit.Hinges];
            double legWas = 0, legMost = 0, fastest = 0;
            for (double t = 0, dt = 0; t < 5; t += dt)
            {
                BoneFrame[] frames = Runner(t, 5.5, true);
                KitBones.RigInto(KitWearer.Fit(bind, bind, null, 1), frames, into);
                kit.Pose(frames, null, 1, new KitAir { GroundY = 0 }, swing, dt, false, into);
                double leg = Math.Atan2(-frames[Rig.LShin].Y.X, -frames[Rig.LShin].Y.Y);
                if (dt > 0 && t > 1) legMost = Math.Max(legMost, Math.Abs(Math.IEEERemainder(leg - legWas, 2 * Math.PI)) / dt);
                legWas = leg;
                for (int k = 0, h = 0; k < kit.Bones.Length; k++)
                {
                    KitBone bone = kit.Bones[k];
                    if (!bone.Hinge) continue;
                    if (dt > 0 && t > 1 && bone.Name.StartsWith("skirt", StringComparison.Ordinal))
                    {
                        fastest = Math.Max(fastest, Math.Abs(swing.Angle[h * 2] - before[h]) / dt);
                        Assert.That(swing.Angle[h * 2] / Rad, Is.LessThan(100), bone.Name + " past level at " + t);
                        // (from plumb it leans no more than the most raised part of a leg, and the ease a leg has)
                        double raised = 0;
                        foreach (int limb in new[] { Rig.LThigh, Rig.RThigh, Rig.LShin, Rig.RShin }) raised = Math.Max(raised, Math.Acos(Math.Max(-1, Math.Min(1, -frames[limb].Y.Y))));
                        double leans = Math.Acos(Math.Max(-1, Math.Min(1, -D3.Normalize(into[Rig.BoneCount + k].Vector(bone.Rest)).Y)));
                        Assert.That(leans / Rad, Is.LessThan(raised / Rad + 35), bone.Name + " past the leg at " + t);
                    }
                    before[h] = swing.Angle[h * 2];
                    h++;
                }
                dt = Drawn(rate, rnd);
            }
            Assert.That(fastest / Rad, Is.LessThan(Math.Max(legMost / Rad, 900) * 1.05), "no panel faster than it swings of itself, or than the leg (" + legMost / Rad + " degrees a second)");
        }

        /// <summary>The same run is the same picture however often it is drawn.</summary>
        [Test]
        public void ARunLooksTheSameAtEveryFrameRate()
        {
            BoneFrame[] bind = Bind();
            KitBones kit = Bayara(bind);
            double[] Mean(int rate)
            {
                var swing = new KitSwing(kit.Hinges, true);
                var into = new Affine[kit.Count];
                var rnd = new System.Random(3);
                var sum = new double[kit.Hinges];
                double all = 0;
                for (double t = 0, dt = 0; t < 7; t += dt)
                {
                    BoneFrame[] frames = Runner(t, 5.5, true);
                    KitBones.RigInto(KitWearer.Fit(bind, bind, null, 1), frames, into);
                    kit.Pose(frames, null, 1, new KitAir { GroundY = 0 }, swing, dt, false, into);
                    if (t > 2) all += dt;
                    for (int h = 0; t > 2 && h < kit.Hinges; h++) sum[h] += swing.Angle[h * 2] * dt;
                    dt = Drawn(rate, rnd);
                }
                for (int h = 0; h < sum.Length; h++) sum[h] /= all;
                return sum;
            }
            double[] fine = Mean(120);
            foreach (int rate in new[] { 60, 30, 0 })
            {
                double[] now = Mean(rate);
                for (int h = 0; h < now.Length; h++) Assert.That(now[h] / Rad, Is.EqualTo(fine[h] / Rad).Within(6), "hinge " + h + " at " + rate);
            }
        }

        /// <summary>A man carried along evenly as he stands, drawn between the fight's frames: by the drawn clock nothing shakes on him.</summary>
        [Test]
        public void WhatHangsOnAManCarriedEvenlyIsStill([Values(1.4, 5.5)] double speed, [Values(37, 45, 60, 0)] int rate)
        {
            BoneFrame[] bind = Bind();
            KitBones kit = Bayara(bind);
            var swing = new KitSwing(kit.Hinges, true);
            var into = new Affine[kit.Count];
            var rnd = new System.Random(3);
            var before = new double[kit.Hinges * 2];
            double last = double.NaN;
            for (double t = 0; t < 8; t += Drawn(rate, rnd))
            {
                BoneFrame[] frames = Runner(t, speed, false);
                double dt = DrawnClock.Since(ref last, DrawnClock.At((int)Math.Floor(t * 60 + 1e-9), 1 / 60.0, t));
                KitBones.RigInto(KitWearer.Fit(bind, bind, null, 1), frames, into);
                kit.Pose(frames, null, 1, new KitAir { GroundY = 0 }, swing, dt, false, into);
                for (int h = 0; h < before.Length; h++)
                {
                    if (t > 6) Assert.That(Math.Abs(swing.Angle[h] - before[h]) / Rad, Is.LessThan(0.05), "line " + h + " at " + t);
                    before[h] = swing.Angle[h];
                }
            }
        }

        [Test]
        public void TheDrawnClockGoesByTheMomentToldForItsOwnFrame()
        {
            Assert.That(DrawnClock.At(30, 1 / 60.0, 30.4 / 60), Is.EqualTo(30.4 / 60));
            Assert.That(DrawnClock.At(30, 1 / 60.0, double.NaN), Is.EqualTo(0.5));
            Assert.That(DrawnClock.At(30, 1 / 60.0, 12), Is.EqualTo(0.5), "told for another frame");
            double last = double.NaN;
            Assert.That(DrawnClock.Since(ref last, 2), Is.EqualTo(0));
            Assert.That(DrawnClock.Since(ref last, 2.25), Is.EqualTo(0.25));
            Assert.That(DrawnClock.Since(ref last, 1), Is.EqualTo(0), "a seek back");
        }

        [Test]
        public void ASeekLaysThePiecesWhereTheyHang()
        {
            BoneFrame[] bind = Bind();
            var kit = new KitBones(bind, Panel(bind, 1, true, 2));
            KitSwing sprung = new KitSwing(kit.Hinges, true), still = new KitSwing(kit.Hinges, false);
            for (int frame = 0; frame < 30; frame++) Posed(kit, new Man { At = new D3(frame * 0.1, 0, 0), LThigh = frame }.Frames(), sprung, 1.0 / 60);
            BoneFrame[] there = new Man { At = new D3(9, 0, 3), LThigh = 40, LShin = 60 }.Frames();
            Posed(kit, there, still);
            sprung.Reset();
            Posed(kit, there, sprung, 1.0 / 60);
            Assert.That(sprung.Angle, Is.EqualTo(still.Angle), "reset");
            // (and a man who has jumped, unsaid)
            Posed(kit, new Man().Frames(), sprung, 1.0 / 60);
            Posed(kit, there, sprung, 1.0 / 60);
            Assert.That(sprung.Angle, Is.EqualTo(still.Angle), "a jump");
        }

        [Test]
        public void AHeldManKeepsHisAnglesAndHisBonesFollowHim()
        {
            BoneFrame[] bind = Bind();
            var kit = new KitBones(bind, Panel(bind, 1, true, 2));
            var swing = new KitSwing(kit.Hinges, false);
            Affine[] first = Posed(kit, new Man { LThigh = 50 }.Frames(), swing);
            var angles = (double[])swing.Angle.Clone();
            Affine[] then = Posed(kit, new Man { At = new D3(1, 0, 2), LThigh = -20 }.Frames(), swing, hold: true);
            Assert.That(swing.Angle, Is.EqualTo(angles));
            for (int k = 0; k < 2; k++) Assert.That(D3.Length(D3.Sub(D3.Sub(then[Rig.BoneCount + k].T, first[Rig.BoneCount + k].T), new D3(1, 0, 2))), Is.LessThan(1e-9));
        }

        [Test]
        public void AHorseStopsThePanels()
        {
            BoneFrame[] bind = Bind();
            KitBone[] bones = Panel(bind, 1, false, 1);
            bones[0].Stops = new[] { new KitStop { Bone = KitStop.Mount } };
            var kit = new KitBones(bind, bones);
            BoneFrame[] frames = new Man { LThigh = 60, LOut = 35, LShin = 60 }.Frames();
            var barrel = new KitStop { A = new D3(0.4, 0.6, 0), B = new D3(-0.6, 0.6, 0), Ra = 0.26, Rb = 0.26 };
            KitSwing free = new KitSwing(1, false), ridden = new KitSwing(1, false);
            Posed(kit, frames, free);
            Posed(kit, frames, ridden, air: new KitAir { GroundY = 0, Mounts = new[] { barrel }, MountCount = 1 });
            Assert.That(free.Angle[0], Is.EqualTo(0).Within(1e-6));
            Assert.That(ridden.Angle[0], Is.GreaterThan(0.5), "laid over the croup");
        }

        [Test]
        public void NoPoseGivesNotANumber()
        {
            KitFile file = KitFile.Read(KitSample.Make());
            var kit = new KitBones(KitBodies.Bind(file.Body, out _), file.Bones);
            var random = new Random(7);
            var rig = new Rig(Body());
            foreach (bool sprung in new[] { false, true })
            {
                var swing = new KitSwing(kit.Hinges, sprung);
                for (int trial = 0; trial < 400; trial++)
                {
                    // (all in one point, nearly, on one line, or anywhere)
                    double spread = trial % 4 == 0 ? 0 : trial % 4 == 1 ? 1e-9 : 1;
                    var points = new D3[P.Count];
                    for (int p = 0; p < points.Length; p++)
                        points[p] = trial % 4 == 2 ? new D3(0, random.NextDouble(), 0) : new D3(random.NextDouble() * spread, random.NextDouble() * spread, random.NextDouble() * spread);
                    var frames = new BoneFrame[Rig.BoneCount];
                    rig.BoneFrames(points, frames);
                    foreach (Affine m in Posed(kit, frames, swing, trial % 5 == 0 ? 0 : 0.02, new KitAir { GroundY = 0.5, Wind = new D3(0, trial % 7 == 0 ? 1 : 0, 0.2) }))
                        Assert.That(double.IsNaN(m.X.X + m.X.Y + m.X.Z + m.Y.X + m.Y.Y + m.Y.Z + m.Z.X + m.Z.Y + m.Z.Z + m.T.X + m.T.Y + m.T.Z), Is.False, "trial " + trial);
                }
            }
        }

        [Test]
        public void ACoatIsNoWiderThanHisRestingArmsLeaveIt()
        {
            BoneFrame[] bind = KitBodies.Bind("standard", out _);
            double[] Girth(double trunk, double arm)
            {
                var girth = new double[Rig.BoneCount];
                for (int i = 0; i < girth.Length; i++) girth[i] = 1;
                girth[Rig.Pelvis] = girth[Rig.Spine] = girth[Rig.Chest] = trunk;
                girth[Rig.LUpperArm] = girth[Rig.RUpperArm] = arm;
                return girth;
            }
            // (how wide, and how deep, a point 10 cm out from the spine is drawn)
            (double Side, double Deep) Of(BoneFrame[] own, double[] girth, int bone)
            {
                Affine map = KitWearer.Fit(bind, own, girth, 1).Inverses[bone];
                D3 at = bind[bone].Origin;
                return (D3.Length(D3.Sub(map.Point(D3.Add(at, D3.Scale(bind[bone].Z, 0.1))), map.Point(at))) / 0.1, D3.Length(D3.Sub(map.Point(D3.Add(at, D3.Scale(bind[bone].X, 0.1))), map.Point(at))) / 0.1);
            }
            Assert.That(Of(bind, Girth(1, 1), Rig.Spine).Side, Is.EqualTo(1).Within(1e-6), "the kit's own body");
            // (a slim man: narrower shoulders on a trunk no narrower)
            var slim = (BoneFrame[])bind.Clone();
            foreach (int arm in new[] { Rig.LUpperArm, Rig.RUpperArm })
            {
                double away = -0.026 * Math.Sign(slim[arm].Origin.Z);
                slim[arm].Origin = D3.Add(slim[arm].Origin, new D3(0, 0, away));
                slim[arm].End = D3.Add(slim[arm].End, new D3(0, 0, away));
            }
            Assert.That(Of(slim, Girth(1.02, 0.85), Rig.Spine).Side, Is.InRange(0.86, 0.94));
            Assert.That(Of(slim, Girth(1.02, 0.85), Rig.Spine).Deep, Is.EqualTo(1.02).Within(1e-6), "as deep as he is");
            // (a heavy man: thick arms on shoulders no wider; his coat keeps most of his girth, its skirt his hips)
            Assert.That(Of(bind, Girth(1.2, 1.2), Rig.Spine).Side, Is.EqualTo(1.2 * KitWearer.SideLeast).Within(1e-6));
            double[] big = Girth(1.2, 1.2);
            big[Rig.LThigh] = big[Rig.RThigh] = 1.3;
            Assert.That(Of(bind, big, Rig.Pelvis).Side, Is.InRange(1.1, 1.2), "over his own hips");
            Assert.That(Of(bind, Girth(1.2, 1.2), Rig.Spine).Deep, Is.EqualTo(1.2).Within(1e-6));
        }

        [Test]
        public void AWearerIsFittedToHisLengthsAndGirth()
        {
            BoneFrame[] bind = KitBodies.Bind("standard", out _), own = Bind(1.1);
            var girth = new double[Rig.BoneCount];
            for (int i = 0; i < girth.Length; i++) girth[i] = 1.5;
            KitWearer wearer = KitWearer.Fit(bind, own, girth, 1.05);
            var into = new Affine[Rig.BoneCount];
            KitBones.RigInto(wearer, own, into);
            Assert.That(D3.Length(D3.Sub(into[Rig.LThigh].Point(bind[Rig.LThigh].End), own[Rig.LThigh].End)), Is.LessThan(1e-6), "to his knee");
            D3 side = D3.Add(bind[Rig.LThigh].Origin, D3.Scale(bind[Rig.LThigh].X, 0.1));
            Assert.That(D3.Length(D3.Sub(into[Rig.LThigh].Point(side), own[Rig.LThigh].Origin)), Is.EqualTo(0.1 * KitWearer.GirthMost).Within(1e-6), "his girth, at most so much");
            Assert.That(D3.Length(into[Rig.Head].X), Is.EqualTo(1.05).Within(1e-6), "the head whole");
            Assert.That(wearer.Size, Is.EqualTo(1.1).Within(2e-3));
        }
    }
}
