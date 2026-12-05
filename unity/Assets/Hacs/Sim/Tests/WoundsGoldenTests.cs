using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice C7.4b's pure functions against the JS (Tools~/golden/wounds.mjs -> Tests/Golden/wounds.json): lodge.js lodgeDepth, lodgeHold,
    /// skullLeft; blunt.js fleshStretch, faceThrough, guardGives; wear.js keenness, bluntEdge, armourHardness, stopIn; armourwear.js
    /// armourStageAt, wearWork, wearFrom over every construction; physics.js boneShare, collapseAt, deathAt, strikeLiveUntil over every move.
    /// Every result compared by its float64 bits (only the square root and Math.pow by 2 are on these paths: all exact).
    /// </summary>
    public class WoundsGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("wounds");
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));
        private static readonly Moves Table = Moves.Load(Data.Parse(SimFiles.Read("Data", "moves.json"), "moves.json")["tables"]);

        private static double D(DataNode n) => SimFiles.Double(n);

        // "u" is undefined, "n" null: both absent here.
        private static double? U(DataNode n) => n.IsString && (n.Text() == "u" || n.Text() == "n") ? (double?)null : SimFiles.Double(n);

        private static void Same(double got, DataNode want, string where) =>
            Assert.That(SimFiles.Canonical(got), Is.EqualTo(SimFiles.Canonical(D(want))), where + ": " + got.ToString("R") + " is not " + want.Text());

        private static void Same(double? got, DataNode want, string where)
        {
            if (U(want) == null) Assert.That(got, Is.Null, where + ": absent");
            else Same(got ?? double.NaN, want, where);
        }

        private static double[] Vec(DataNode n)
        {
            if (n.IsString) return null;
            var v = new double[n.Count];
            for (int i = 0; i < v.Length; i++) v[i] = D(n[i]);
            return v;
        }

        [Test]
        public void LodgeDepthHoldAndTheSkull()
        {
            DataNode rows = Golden["lodgeDepth"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode input = rows[i]["in"];
                var left = new SectionLeft { Flesh = D(input[0]), Bone = D(input[1]) };
                LodgeDepthResult got = Lodge.LodgeDepth(T, left, D(input[2]), D(input[3]), D(input[4]), D(input[5]), U(input[6]) ?? double.PositiveInfinity);
                Same(got.Depth, rows[i]["depth"], "lodgeDepth[" + i + "].depth");
                Same(got.Bone, rows[i]["bone"], "lodgeDepth[" + i + "].bone");
                Assert.That(got.Thrust, Is.EqualTo(rows[i]["thrust"].Bool()), "lodgeDepth[" + i + "].thrust");
            }
            rows = Golden["lodgeHold"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode input = rows[i]["in"];
                double hold = Lodge.LodgeHold(T, D(input[0]), D(input[1]), D(input[2]), input[3].Bool(), input[4].Bool(), U(input[5]) ?? double.PositiveInfinity, U(input[6]) ?? 1);
                Same(hold, rows[i]["hold"], "lodgeHold[" + i + "]");
            }
            rows = Golden["skullLeft"];
            for (int i = 0; i < rows.Count; i++)
            {
                SectionLeft skull = Lodge.SkullLeft(T, D(rows[i]["in"]));
                Same(skull.Flesh, rows[i]["flesh"], "skullLeft[" + i + "].flesh");
                Same(skull.Bone, rows[i]["bone"], "skullLeft[" + i + "].bone");
            }
        }

        [Test]
        public void FleshStretchFaceThroughAndGuardGives()
        {
            DataNode rows = Golden["fleshStretch"];
            for (int i = 0; i < rows.Count; i++) Same(Blunt.FleshStretch(T, D(rows[i]["in"])), rows[i]["out"], "fleshStretch[" + i + "]");
            rows = Golden["faceThrough"];
            for (int i = 0; i < rows.Count; i++) Same(Blunt.FaceThrough(U(rows[i]["in"][0]), D(rows[i]["in"][1])), rows[i]["out"], "faceThrough[" + i + "]");
            rows = Golden["guardGives"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode input = rows[i]["in"];
                GuardGiven got = Blunt.GuardGives(T, D(input[0]), D(input[1]), D(input[2]), D(input[3]));
                Same(got.Through, rows[i]["through"], "guardGives[" + i + "].through");
                Same(got.Holds, rows[i]["holds"], "guardGives[" + i + "].holds");
                Same(got.Taken, rows[i]["taken"], "guardGives[" + i + "].taken");
            }
        }

        [Test]
        public void KeennessBluntEdgeHardnessAndStop()
        {
            DataNode rows = Golden["keenness"];
            for (int i = 0; i < rows.Count; i++)
            {
                double? edge = U(rows[i]["in"]);
                var weapon = new Weapon { Wear = edge.HasValue ? new Wear { Edge = edge } : null };
                Same(WearFns.Keenness(T, weapon), rows[i]["out"], "keenness[" + i + "]");
            }
            rows = Golden["bluntEdge"];
            Assert.That(rows.Count, Is.GreaterThan(100));
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                double? edge = U(row["edge"]);
                var weapon = new Weapon { Spec = T.Weapons.Weapons[row["weapon"].Text()], Wear = edge.HasValue ? new Wear { Edge = edge } : null };
                var mix = new HarmMixResult(D(row["in"][0]), D(row["in"][1]), D(row["in"][2]));
                HarmMixResult got = WearFns.BluntEdge(T, weapon, mix);
                string where = "bluntEdge[" + i + "] " + row["weapon"].Text();
                Assert.That(got, Is.SameAs(mix), where + ": in place");
                Same(got.Blunt, row["blunt"], where + ".blunt");
                Same(got.Cut, row["cut"], where + ".cut");
                Same(got.Pierce, row["pierce"], where + ".pierce");
            }
            rows = Golden["armourHardness"];
            for (int i = 0; i < rows.Count; i++) Same(WearFns.ArmourHardness(T, U(rows[i]["in"])), rows[i]["out"], "armourHardness[" + i + "]");
            rows = Golden["stopIn"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode deflects = rows[i]["in"][0];
                bool? flag = deflects.IsString ? (bool?)null : deflects.Bool();
                Same(WearFns.StopIn(T, flag, U(rows[i]["in"][1])), rows[i]["out"], "stopIn[" + i + "]");
            }
        }

        [Test]
        public void ArmourStagesWorkAndWearOfEveryConstruction()
        {
            DataNode rows = Golden["armourStageAt"];
            for (int i = 0; i < rows.Count; i++)
            {
                WearStage stage = ArmourWearFns.ArmourStageAt(T, rows[i]["construction"].Text(), D(rows[i]["in"]));
                string want = rows[i]["stage"].Text();
                Assert.That(stage?.Name ?? "n", Is.EqualTo(want), "armourStageAt[" + i + "] " + rows[i]["construction"].Text());
            }
            rows = Golden["wearWork"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode input = rows[i]["in"];
                double got = ArmourWearFns.WearWork(T, rows[i]["construction"].Text(), D(input[0]), D(input[1]), D(input[2]), Vec(input[3]), Vec(input[4]));
                Same(got, rows[i]["out"], "wearWork[" + i + "] " + rows[i]["construction"].Text());
            }
            rows = Golden["wearFrom"];
            for (int i = 0; i < rows.Count; i++)
                Same(ArmourWearFns.WearFrom(T, rows[i]["construction"].Text(), D(rows[i]["in"])), rows[i]["out"], "wearFrom[" + i + "] " + rows[i]["construction"].Text());
        }

        [Test]
        public void BoneShareTheLimitsAndEveryMovesLiveSpan()
        {
            DataNode rows = Golden["boneShare"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode input = rows[i]["in"];
                Same(Wounding.BoneShare(T, D(input[0]), D(input[1]), U(input[2])), rows[i]["out"], "boneShare[" + i + "]");
            }
            Same(Wounding.CollapseAt(T), Golden["limits"]["collapseAt"], "collapseAt");
            Same(Wounding.DeathAt(T), Golden["limits"]["deathAt"], "deathAt");
            rows = Golden["strikeLiveUntil"];
            Assert.That(rows.Count, Is.GreaterThan(100));
            for (int i = 0; i < rows.Count; i++)
            {
                string move = rows[i]["move"].Text();
                Same(Wounding.StrikeLiveUntil(Table.All[move]), rows[i]["out"], "strikeLiveUntil " + move);
            }
        }
    }
}
