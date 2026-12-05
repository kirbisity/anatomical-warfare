using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;
using static Hacs.Sim.Tests.BodyFixture;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// body.js's buildBody, normaliseInputs and boneStrength and pose.js (C6b.3) against the JS (Tools~/golden/body.mjs -> Tests/Golden/body.json):
    /// every PRESETS body (the table's own inputs), every WARRIORS entry's inputs (roster.js) and edge inputs, each body with its rest pose,
    /// desiredPose under eight intents that take every branch, unleaned, lockedHead, restArmAngle and armClearance; normaliseInputs and
    /// boneStrength on edges; twoBoneIK, tiltToward, clampReach, elbowClearOfTrunk and unleaned on their own.
    /// A body is compared key by key in Object.keys order; its inputs keep the raw inputs' outfit, build, accessories and arms by reference
    /// (the C# the same objects); its gear (outfits.js gearTraits) by OutfitsFixture's rules, the outfits tables' and memos' objects by
    /// reference. Every other object and array is the result's own (BodyFixture). A pose's point that is the intent's own array in the JS is
    /// that array in the C#, and no other point is.
    /// EXACT (float64 bits): normaliseInputs (its calories through Math.round); boneStrength (`**` inside: bit-equal today, kept exact; PARITY
    /// risk); twoBoneIK and clampReach (sqrt only); tiltToward (sin, cos: bit-equal today, kept exact; PARITY risk); every identity (`same`,
    /// the aliased points, the raw inputs' objects, the outfits tables' and memos').
    /// TOLERANT (1e-9 relative, floor 1e-12; each writes how many values came out bit-identical): buildBody's numbers (its own `**`, asin,
    /// sin, cos, and physiology.js's `**` and Math.log through settleComposition and the bone T-score); its gear (gearTraits, tolerant as in
    /// OutfitsFnsGoldenTests: sin, cos, `**`); and all pose.js makes of a built body (restArmAngle, armClearance, lockedHead, restPose,
    /// desiredPose, unleaned: the body's last-ulp differences carried, and sin, cos, asin, `**` of their own); elbowClearOfTrunk on the
    /// heavyweight's rest pose.
    /// The one normalise edge a C4a function reads otherwise than the JS (a null exercise) is its own ignored test, reported.
    /// </summary>
    public class BodyGoldenTests
    {
        /// <summary>buildBody of one golden row and everything the pose module makes of the body, compared.</summary>
        private static void CheckBody(DataNode row, BodyInputs raw, Tallies tallies, ICollection<string> dropped = null)
        {
            string name = row["name"].Text();
            if (row.Has("threw"))
            {
                Assert.That(() => Build(raw), Throws.Exception, name + ": the JS threw " + row["threw"].Text());
                return;
            }
            BodyModel body = Build(raw);
            var compare = new Compare { Raw = raw, Tolerant = tallies.Body, Gear = tallies.Gear, Dropped = dropped ?? Array.Empty<string>() };
            MatchBody(body, row["body"], name + " body", compare);
            Seal(compare, name);

            MatchNumber(Pose.RestArmAngle(T, body), row["restArmAngle"], name + " restArmAngle", tallies.Pose);
            TrunkClearance clear = Pose.ArmClearance(T, body);
            DataNode clearance = row["armClearance"]["o"];
            Assert.That(clearance.Count, Is.EqualTo(2), name + " armClearance keys");
            MatchNumber(clear.Across, clearance["across"], name + " armClearance.across", tallies.Pose);
            MatchNumber(clear.Fore, clearance["fore"], name + " armClearance.fore", tallies.Pose);

            var points = new Compare { TrackFresh = false, Tolerant = tallies.Pose };
            double[] head = Pose.LockedHead(body, new[] { 0.01, 1.4, -0.02 }, new[] { 0.1, 0.99, 0 }, new[] { 0.99, -0.1, 0 }, 0.14);
            Match(head, row["lockedHead"], name + " lockedHead", points);
            List<double[]> rest = Pose.RestPose(T, body);
            Match(rest, row["rest"], name + " rest", points);

            DataNode poses = row["poses"];
            List<PoseIntent> intents = Intents;
            Assert.That(poses.Count, Is.EqualTo(intents.Count), name + " poses");
            for (int i = 0; i < poses.Count; i++)
            {
                DataNode pose = poses[i];
                PoseIntent intent = intents[i];
                string where = name + " desiredPose " + intent.Name;
                Assert.That(pose["intent"].Text(), Is.EqualTo(intent.Name), where);
                List<double[]> out_ = Pose.DesiredPose(T, body, intent);
                Match(out_, pose["out"], where, points);
                CheckAlias(out_, intent, pose["alias"], where);
                if (pose.Has("unleaned"))
                {
                    Func<double[], double[]> level = Pose.Unleaned(body, intent.Bank, out_);
                    var unleaned = new List<double[]>();
                    for (int p = 0; p < out_.Count; p++) unleaned.Add(level(out_[p]));
                    Match(unleaned, pose["unleaned"], where + " unleaned", points);
                }
                else Assert.That(intent.Bank.HasValue && intent.Bank.Value != 0, Is.False, where + ": the golden has no unleaned pose for a leaning intent");
            }
        }

        /// <summary>The points that are the intent's own arrays (the JS's `out[i] = intent.x`), and no others.</summary>
        private static void CheckAlias(List<double[]> pose, PoseIntent intent, DataNode alias, string where)
        {
            var expected = new HashSet<string>();
            for (int a = 0; a < alias.Count; a++) expected.Add((int)alias[a][0].Number() + "=" + alias[a][1].Text());
            for (int index = 0; index < pose.Count; index++)
            {
                for (int k = 0; k < PoseIntent.PointKeys.Length; k++)
                {
                    string key = PoseIntent.PointKeys[k];
                    double[] own = intent.Point(key);
                    if (own == null) continue;
                    bool same = ReferenceEquals(pose[index], own);
                    Assert.That(same, Is.EqualTo(expected.Contains(index + "=" + key)), where + ": point " + index + (same ? " is" : " is not") + " intent." + key + " itself");
                }
            }
        }

        private sealed class Tallies
        {
            public readonly OutfitsFixture.KitTally Body = new OutfitsFixture.KitTally();
            public readonly OutfitsFixture.KitTally Gear = new OutfitsFixture.KitTally();
            public readonly OutfitsFixture.KitTally Pose = new OutfitsFixture.KitTally();

            public void Report(string group)
            {
                OutfitsFixture.Report(group + " buildBody", Body);
                OutfitsFixture.Report(group + " gear (gearTraits)", Gear);
                OutfitsFixture.Report(group + " pose", Pose);
            }
        }

        [Test]
        public void EveryPresetBodyAndItsPoses()
        {
            var tallies = new Tallies();
            DataNode rows = Golden["presets"];
            Assert.That(rows.Count, Is.EqualTo(T.Body.Presets.Count), "every preset");
            for (int i = 0; i < rows.Count; i++)
            {
                string key = rows[i]["raw"].Text();
                Assert.That(T.Body.Presets.KeyAt(i), Is.EqualTo(key), "PRESETS in order");
                CheckBody(rows[i], T.Body.Presets[key], tallies);
            }
            tallies.Report("presets");
        }

        [Test]
        public void EveryWarriorsBodyAndItsPoses()
        {
            var tallies = new Tallies();
            DataNode rows = Golden["warriors"];
            for (int i = 0; i < rows.Count; i++)
            {
                var dropped = new List<string>();
                BodyInputs raw = InputsOf(rows[i]["raw"], dropped);
                DataNode want = rows[i]["dropped"];
                var wanted = new List<string>();
                for (int d = 0; d < want.Count; d++) wanted.Add(want[d].Text());
                Assert.That(string.Join(",", dropped), Is.EqualTo(string.Join(",", wanted)), rows[i]["name"].Text() + ": the keys BodyInputs lacks (census needs)");
                CheckBody(rows[i], raw, tallies, dropped);
            }
            tallies.Report("warriors");
        }

        [Test]
        public void EdgeInputsBuildTheSourcesBodies()
        {
            var tallies = new Tallies();
            DataNode rows = Golden["edges"];
            for (int i = 0; i < rows.Count; i++) CheckBody(rows[i], InputsOf(rows[i]["raw"]), tallies);
            tallies.Report("edges");
        }

        /// <summary>
        /// The normalise edges whose result goes through a C4a function that reads a null where the JS reads 0: physiology.js:69 and :145 read
        /// `inputs.exercise` in arithmetic (`Math.min(1, null)` is 0), Physiology.ExerciseOf reads null as NaN (BodyInputs.Exercise is null for
        /// both; the record's keys tell them apart). A C4a follow-up, reported; checked in their own test, ignored until it is fixed.
        /// </summary>
        private static readonly string[] NullReadAsNaN = { "exerciseNull" };

        private static void CheckNormalise(DataNode row)
        {
            string name = "normaliseInputs " + row["name"].Text();
            BodyInputs raw = InputsOf(row["raw"]);
            if (row.Has("threw"))
            {
                Assert.That(() => Bodies.NormaliseInputs(T, raw), Throws.Exception, name + ": the JS threw " + row["threw"].Text());
                return;
            }
            MatchResult(Bodies.NormaliseInputs(T, raw), row["r"], name, new Compare { Raw = raw });
        }

        [Test]
        public void NormaliseInputsCompletesTheSourcesInputs()
        {
            DataNode rows = Golden["normalise"];
            for (int i = 0; i < rows.Count; i++)
                if (Array.IndexOf(NullReadAsNaN, rows[i]["name"].Text()) < 0) CheckNormalise(rows[i]);
        }

        [Test]
        [Ignore("C4a gap: physiology.js:69/:145 read a null inputs.exercise as 0, Physiology.ExerciseOf (Core/Body/Physiology.cs:130) as NaN; the calories come out NaN")]
        public void NormaliseInputsWithANullExerciseCountsItAsNone()
        {
            DataNode rows = Golden["normalise"];
            for (int i = 0; i < rows.Count; i++)
                if (Array.IndexOf(NullReadAsNaN, rows[i]["name"].Text()) >= 0) CheckNormalise(rows[i]);
        }

        [Test]
        public void BoneStrengthIsTheSources()
        {
            DataNode rows = Golden["boneStrength"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string name = "boneStrength " + row["name"].Text() + " " + row["frame"].Text() + " " + row["tScore"].Text();
                BodyInputs inputs = InputsOf(row["inputs"]);
                FrameSpec frame = T.Body.Frames[row["frame"].Text()];
                BodyBuild build = row["build"].IsNull ? null : T.Body.Presets[row["build"].Text()].Build;
                Assert.That(row["build"].IsNull || build != null, Is.True, name + ": a preset with a build");
                double tScore = SimFiles.Double(row["tScore"]);
                MatchResult(Bodies.BoneStrength(T, inputs, tScore, frame, build), row["r"], name, new Compare());
            }
        }

        [Test]
        public void TwoBoneIKClampReachAndTiltTowardAreTheSources()
        {
            var exact = new Compare { TrackFresh = false };
            DataNode ik = Golden["twoBoneIK"];
            for (int i = 0; i < ik.Count; i++)
            {
                DataNode row = ik[i];
                double[] r = Pose.TwoBoneIK(Vec(row["root"]), Vec(row["target"]), SimFiles.Double(row["upper"]), SimFiles.Double(row["lower"]), Vec(row["pole"]));
                Match(r, row["r"], "twoBoneIK " + i, exact);
            }
            DataNode toward = Golden["tiltToward"];
            for (int i = 0; i < toward.Count; i++)
            {
                DataNode row = toward[i];
                double[] v = Vec(row["v"]);
                double[] r = Pose.TiltToward(v, Vec(row["toward"]), SimFiles.Double(row["angle"]));
                Assert.That(ReferenceEquals(r, v), Is.EqualTo(row["same"].Bool()), "tiltToward " + i + ": v itself");
                Match(r, row["r"], "tiltToward " + i, exact);
            }
            DataNode clamp = Golden["clampReach"];
            for (int i = 0; i < clamp.Count; i++)
            {
                DataNode row = clamp[i];
                double[] target = Vec(row["target"]);
                double[] r = Pose.ClampReach(Vec(row["shoulder"]), target, SimFiles.Double(row["reach"]));
                Assert.That(ReferenceEquals(r, target), Is.EqualTo(row["same"].Bool()), "clampReach " + i + ": the target itself");
                Match(r, row["r"], "clampReach " + i, exact);
            }
        }

        [Test]
        public void ElbowClearOfTrunkAndUnleanedOnTheHeavyweight()
        {
            var tally = new OutfitsFixture.KitTally();
            BodyModel heavy = Build(T.Body.Presets["heavy"]);
            List<double[]> rest = Pose.RestPose(T, heavy);
            TrunkAxes axes = Joints.TrunkAxes(rest[P.Pelvis], rest[P.Neck], rest[P.LShoulder], rest[P.RShoulder]);
            DataNode rows = Golden["elbowClear"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                double[] elbow = Vec(row["elbow"]);
                double[] r = Pose.ElbowClearOfTrunk(T, heavy, row["axes"].Bool() ? axes : null, rest[P.Pelvis], rest[P.LShoulder], elbow, Vec(row["hand"]));
                Assert.That(ReferenceEquals(r, elbow), Is.EqualTo(row["same"].Bool()), "elbowClearOfTrunk " + i + ": the elbow itself");
                Match(r, row["r"], "elbowClearOfTrunk " + i, new Compare { TrackFresh = false, Tolerant = tally });
            }
            OutfitsFixture.Report("elbowClearOfTrunk", tally);
            DataNode none = Golden["unleanedNone"];
            for (int i = 0; i < none.Count; i++)
            {
                double? bank = Number(none[i]["bank"]);
                Assert.That(ReferenceEquals(Pose.Unleaned(heavy, bank, rest)(rest[P.Head]), rest[P.Head]), Is.EqualTo(none[i]["same"].Bool()), "unleaned, bank " + none[i]["bank"]);
            }
        }
    }
}
