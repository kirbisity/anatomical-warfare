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
    /// desiredPose under nine intents that take every branch, unleaned, lockedHead, restArmAngle and armClearance; normaliseInputs and
    /// boneStrength on edges; twoBoneIK, tiltToward, clampReach, elbowClearOfTrunk (on several builds) and unleaned on their own; every key
    /// the source's tables' raw inputs carry, against BodyInputs.
    /// A body is compared key by key in Object.keys order; its inputs keep the raw inputs' outfit, build, accessories and arms by reference
    /// (the C# the same objects); its gear (outfits.js gearTraits) by OutfitsFixture's rules, the outfits tables' and memos' objects by
    /// reference. Every other object and array is the result's own (BodyFixture). A pose's point that is the intent's own array in the JS is
    /// that array in the C#, and no other point is.
    /// Field by field: a number whose chain in the source has a transcendental (Math.sin, cos, asin, log, `**`: V8's last ulp and .NET's may
    /// differ, and do: BodyFixture) within 1e-9 (relative, floor 1e-12; each group writes how many came out bit-identical); every other by
    /// its float64 bits.
    /// EXACT: normaliseInputs (its calories through Math.round); boneStrength's mineral; twoBoneIK and clampReach (sqrt only); of a built
    /// body heightM, statureM, the lengths but the ankle's, a segment's kind and length, the gear's numbers but heelLift, technique, skill,
    /// reach, reachScale and the inputs but bodyFat (BodyFixture.TolerantInBody); the pelvis and the feet of an unleaned pose of a body not
    /// in heels (BodyFixture.PoseCompare); every identity (`same`, the aliased points, the raw inputs' objects, the outfits tables' and memos').
    /// TOLERANT: the settled composition and the masses it gives, the T-score and the bone, boneKg, ageing, the allometric forces, the
    /// pennation's top speeds, a segment's tissue, mass, radii and firmness, the ankle and heelLift (the heels' sin and cos: BodyFixture);
    /// boneStrength's section and what it gives (`**`); tiltToward (sin, cos); restArmAngle, armClearance and elbowClearOfTrunk (the skin
    /// radii; asin, `**`); lockedHead and every other pose point (the blade's yaw, the trunk's lean, a bank's roll: sin, cos; the radii).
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
            var compare = new Compare { Raw = raw, Tolerant = tallies.Body, Dropped = dropped ?? Array.Empty<string>() };
            MatchBody(body, row["body"], name + " body", compare);
            Seal(compare, name);

            // The trunk's and the arm's skin radii (the settled tissue); restArmAngle through asin.
            MatchNumber(Pose.RestArmAngle(T, body), row["restArmAngle"], name + " restArmAngle", tallies.Pose);
            TrunkClearance clear = Pose.ArmClearance(T, body);
            DataNode clearance = row["armClearance"]["o"];
            Assert.That(clearance.Count, Is.EqualTo(2), name + " armClearance keys");
            MatchNumber(clear.Across, clearance["across"], name + " armClearance.across", tallies.Pose);
            MatchNumber(clear.Fore, clearance["fore"], name + " armClearance.fore", tallies.Pose);

            // lockedHead: the body's lengths and height, and the sin and cos of the lean.
            double[] head = Pose.LockedHead(body, new[] { 0.01, 1.4, -0.02 }, new[] { 0.1, 0.99, 0 }, new[] { 0.99, -0.1, 0 }, 0.14);
            Match(head, row["lockedHead"], name + " lockedHead", new Compare { TrackFresh = false, Tolerant = tallies.Pose });
            List<double[]> rest = Pose.RestPose(T, body);
            Match(rest, row["rest"], name + " rest", PoseCompare(body, null, name + " rest", tallies.Pose));

            DataNode poses = row["poses"];
            List<PoseIntent> intents = Intents;
            Assert.That(poses.Count, Is.EqualTo(intents.Count), name + " poses");
            bool headLocked = body.Gear?.HeadLocked == true;
            for (int i = 0; i < poses.Count; i++)
            {
                DataNode pose = poses[i];
                PoseIntent intent = intents[i];
                string where = name + " desiredPose " + intent.Name;
                Assert.That(pose["intent"].Text(), Is.EqualTo(intent.Name), where);
                List<double[]> out_ = Pose.DesiredPose(T, body, intent);
                Match(out_, pose["out"], where, PoseCompare(body, intent, where, tallies.Pose));
                CheckAlias(out_, intent, pose["alias"], where);
                if (pose.Has("unleaned"))
                {
                    Func<double[], double[]> level = Pose.Unleaned(body, intent.Bank, out_);
                    var unleaned = new List<double[]>();
                    for (int p = 0; p < out_.Count; p++) unleaned.Add(level(out_[p]));
                    Match(unleaned, pose["unleaned"], where + " unleaned", PoseCompare(body, intent, where + " unleaned", tallies.Pose));
                    if (headLocked) tallies.HeadLockedLeaning++;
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
            public readonly OutfitsFixture.KitTally Pose = new OutfitsFixture.KitTally();
            /// <summary>Poses of a head-locked body (gear.headLocked) under a leaning intent: pose.js:315 and :328's locked branch.</summary>
            public int HeadLockedLeaning;

            public void Report(string group)
            {
                OutfitsFixture.Report(group + " buildBody (its transcendentals' chains)", Body);
                OutfitsFixture.Report(group + " pose (its transcendentals' chains: every point but an unleaned pelvis and feet; restArmAngle, armClearance, lockedHead)", Pose);
                TestContext.Out.WriteLine(group + ": " + HeadLockedLeaning + " leaning poses of a head-locked body");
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
            Assert.That(tallies.HeadLockedLeaning, Is.GreaterThan(0), "a head-locked preset (maximilian's tournament harness) posed leaning");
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
            Assert.That(tallies.HeadLockedLeaning, Is.GreaterThan(0), "a head-locked edge (the jousting woman) posed leaning");
        }

        [Test]
        public void NormaliseInputsCompletesTheSourcesInputs()
        {
            DataNode rows = Golden["normalise"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string name = "normaliseInputs " + row["name"].Text();
                BodyInputs raw = InputsOf(row["raw"]);
                if (row.Has("threw"))
                {
                    Assert.That(() => Bodies.NormaliseInputs(T, raw), Throws.Exception, name + ": the JS threw " + row["threw"].Text());
                    continue;
                }
                MatchResult(Bodies.NormaliseInputs(T, raw), row["r"], name, new Compare { Raw = raw });
            }
        }

        [Test]
        public void BoneStrengthIsTheSources()
        {
            // (A man's section and what it gives, through `**`, within the tolerance; his mineral, of the T-score given, exact.)
            var tally = new OutfitsFixture.KitTally();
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
                var compare = new Compare { Tolerant = tally, Root = name + ".", Tolerates = path => path != "mineral" };
                MatchResult(Bodies.BoneStrength(T, inputs, tScore, frame, build), row["r"], name, compare);
            }
            OutfitsFixture.Report("boneStrength (section, strength, toughness, impact: `**`)", tally);
        }

        [Test]
        public void TwoBoneIKClampReachAndTiltTowardAreTheSources()
        {
            var exact = new Compare { TrackFresh = false };
            var tally = new OutfitsFixture.KitTally();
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
                Match(r, row["r"], "tiltToward " + i, new Compare { TrackFresh = false, Tolerant = tally });
            }
            OutfitsFixture.Report("tiltToward (sin, cos)", tally);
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

        /// <summary>elbowClearOfTrunk on six builds' rest poses (the golden's `body`: a PRESETS key), the elbow in and out of each one's trunk.</summary>
        [Test]
        public void ElbowClearOfTrunkOnSeveralBuilds()
        {
            var tally = new OutfitsFixture.KitTally();
            var built = new Dictionary<string, RestBody>(StringComparer.Ordinal);
            var moved = new Dictionary<string, int>(StringComparer.Ordinal);
            DataNode rows = Golden["elbowClear"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string key = row["body"].Text();
                if (!built.TryGetValue(key, out RestBody each))
                {
                    built[key] = each = new RestBody(Build(T.Body.Presets[key]));
                    moved[key] = 0;
                }
                string where = "elbowClearOfTrunk " + key + " " + i;
                double[] elbow = Vec(row["elbow"]);
                double[] r = Pose.ElbowClearOfTrunk(T, each.Body, row["axes"].Bool() ? each.Axes : null, each.Rest[P.Pelvis], each.Rest[P.LShoulder], elbow, Vec(row["hand"]));
                Assert.That(ReferenceEquals(r, elbow), Is.EqualTo(row["same"].Bool()), where + ": the elbow itself");
                if (!row["same"].Bool()) moved[key]++;
                Match(r, row["r"], where, new Compare { TrackFresh = false, Tolerant = tally });
            }
            Assert.That(built.Count, Is.GreaterThan(1), "elbowClearOfTrunk on more than one build");
            foreach (KeyValuePair<string, int> each in moved) Assert.That(each.Value, Is.GreaterThan(0), each.Key + ": an elbow moved clear of the trunk"); // js-for-of
            OutfitsFixture.Report("elbowClearOfTrunk (" + string.Join(", ", built.Keys) + ")", tally);
        }

        /// <summary>A built body, its rest pose and that pose's shoulders' axes.</summary>
        private sealed class RestBody
        {
            public readonly BodyModel Body;
            public readonly List<double[]> Rest;
            public readonly TrunkAxes Axes;

            public RestBody(BodyModel body)
            {
                Body = body;
                Rest = Pose.RestPose(T, body);
                Axes = Joints.TrunkAxes(Rest[P.Pelvis], Rest[P.Neck], Rest[P.LShoulder], Rest[P.RShoulder]);
            }
        }

        [Test]
        public void UnleanedWithNoLeanIsThePointItself()
        {
            BodyModel heavy = Build(T.Body.Presets["heavy"]);
            List<double[]> rest = Pose.RestPose(T, heavy);
            DataNode none = Golden["unleanedNone"];
            for (int i = 0; i < none.Count; i++)
            {
                double? bank = Number(none[i]["bank"]);
                Assert.That(ReferenceEquals(Pose.Unleaned(heavy, bank, rest)(rest[P.Head]), rest[P.Head]), Is.EqualTo(none[i]["same"].Bool()), "unleaned, bank " + none[i]["bank"]);
            }
        }

        // ---- the raw inputs' keys ----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The keys a raw input in the source's tables (the golden's `inputKeys`), or a caller's, carries that BodyInputs has no field for
        /// (gen-body's census lacks them), each with what reads it: where to wire it when the census adds the key. body.js keeps each
        /// through normaliseInputs's and buildBody's spread of the raw inputs; the C# cannot carry it.
        /// </summary>
        private static readonly Dictionary<string, string> LackedKeys = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["clothing"] = "body.js:1106-1110 normaliseInputs: an old fighter file's `clothing` ({ top, topColor, bottomColor }) made the casual outfit "
                + "(design 2 for a hoodie, else 1, in its colours) where it has no outfit, then deleted. Body.cs:151-152 cannot be given it: port the branch",
            ["faction"] = "outfits.js:3746 factionOf (gearTraits) through IOutfitInputs.Faction: BodyInputs.Seams.cs reads null (by what he wears)",
            ["rideWith"] = "loadout.js:205 through ILoadoutInputs.RideWith: BodyInputs.Seams.cs reads null (Loadout.cs:16)",
            ["throwable"] = "outfits.js:4516 (`!== undefined`) through IOutfitInputs.Throwable: BodyInputs.Seams.cs reads undefined (the kit's)",
            ["endlessAmmo"] = "outfits.js:4531 through IOutfitInputs.EndlessAmmo: BodyInputs.Seams.cs reads false",
            ["gloves"] = "outfits.js:4544 (`!== undefined`) through IOutfitInputs.Gloves: BodyInputs.Seams.cs reads undefined (the kit's)",
        };

        /// <summary>A key the source's tables' raw inputs carry is one BodyInputs has, or a known gap (LackedKeys): a new one fails here.</summary>
        [Test]
        public void EveryKeyOfTheSourcesRawInputsIsBodyInputsOrAKnownGap()
        {
            DataNode keys = Golden["inputKeys"];
            Assert.That(keys.Count, Is.GreaterThan(0), "the golden's raw input keys");
            foreach (KeyValuePair<string, DataNode> member in keys.Members) // js-for-of
            {
                var tables = new List<string>();
                for (int i = 0; i < member.Value.Count; i++) tables.Add(member.Value[i].Text());
                Assert.That(Holds(member.Key) || LackedKeys.ContainsKey(member.Key), Is.True,
                    "a raw input (" + string.Join(", ", tables) + ") carries `" + member.Key + "`, which BodyInputs lacks: a census need. body.js keeps it by its "
                    + "spread; list it in LackedKeys with what reads it");
            }
        }

        /// <summary>Each known gap is still one: when the census gives BodyInputs the key, this fails until its reader is wired (and the key unlisted).</summary>
        [Test]
        public void TheKnownGapsInBodyInputsAreStillGaps()
        {
            foreach (KeyValuePair<string, string> gap in LackedKeys) // js-for-of
                Assert.That(Holds(gap.Key), Is.False, "BodyInputs now has `" + gap.Key + "`: wire it (" + gap.Value + "), then take it off LackedKeys");
        }

        /// <summary>
        /// The keys BodyInputs (or its look: "look.&lt;key&gt;") carries that no C# code reads yet: the source reads each where the port has not
        /// reached, or through a seam that answers as if the key were absent. Each with what reads it and the lane that takes it off this list
        /// when it wires the reader (REVIEW-2 3.1, condition 2: a key leaves LackedKeys with its note). body.js keeps each through its spread,
        /// and so does the C#: a world's record holds it.
        /// </summary>
        private static readonly Dictionary<string, string> CarriedUnread = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["pod"] = "doctrine.js:136 podOf (`inputs.pod`: cast.js:1149 ORDER_PODS, roster.js:301-306 the order's warriors), not ported; "
                + "doctrineOfInputs (:145) is wired, DoctrineFns.InputsPodOf. The AI lane (C8b, doctrine) ports podOf",
            ["helmetOffOnDeath"] = "levelmode/level.js:314 dropHelmets (`!inputs.helmetOffOnDeath`: levelmode/presets.js:184 noname, his helmet off as he dies): "
                + "level mode, unported. The level-mode lane wires it",
            ["temperament"] = "levelmode/level.js:297 giveTemper (`fighter.temperament = { work: 1, move: 1, burst: 1, mobility: 1, ...own }`: presets.js:185 noname): "
                + "level mode, unported (AiFns.World.cs CadenceOf then finds his set and draws none). The level-mode lane wires it",
            ["look.hairNatural"] = "main.js:3352-3353, :3689, :3970, the builder's greying (a colour: levelmode/presets.js:24 the forger): the view's, "
                + "no reader in the simulation. The Unity builder lane (the menu's character builder) wires it",
            ["look.faceId"] = "photoface.js:264, a photographed face by its facecatalog id (levelmode/presets.js:239 pyFather, :246 pyDaughter): the view's, "
                + "no reader in the simulation. The faces lane wires it (B8's two torch fights wait on it)",
            ["saved"] = "custombattleview.js:176 (`inputs.saved ? { inputs: own } : {}`: a man loaded from a saved setup keeps his own inputs in the battle) "
                + "and savedsetups.js:161 fighterCode (left out of a fighter's code): the page's and savedsetups.js, unported. U-CB and E-MODES wire it",
        };

        /// <summary>Whether BodyInputs, or for "look.&lt;key&gt;" its BodyLook, has a field for this key (gen-body's census of the inputs).</summary>
        private static bool Carries(string key)
        {
            if (!key.StartsWith("look.", StringComparison.Ordinal)) return Holds(key);
            try
            {
                BodyLook.JsLiteral((key.Substring(5), JsValue.Undefined));
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        /// <summary>Each carried-and-unread key is carried, and on one list only: its reader's lane takes it off when it wires the reader.</summary>
        [Test]
        public void TheCarriedKeysAreCarriedUntilTheirReadersAreWired()
        {
            foreach (KeyValuePair<string, string> entry in CarriedUnread) // js-for-of
            {
                Assert.That(Carries(entry.Key), Is.True, "`" + entry.Key + "` is listed as carried and unread (" + entry.Value + "), but gen-body no longer declares it");
                Assert.That(LackedKeys.ContainsKey(entry.Key), Is.False, "`" + entry.Key + "` is on both lists");
            }
        }
    }
}
