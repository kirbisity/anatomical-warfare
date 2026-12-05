using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The solver's helpers that its phase parity does not reach (slice C7.2), against the JS (Tools~/golden/solver-helpers.mjs ->
    /// Tests/Golden/solver-helpers.json): quatFromTo, quatMultiply, quatRotate, handVelocityOf, floorUnder, sightAngle, jointName and the
    /// knocks' shares EXACT (float64 bits); blindside's answer exact. Where the source calls a transcendental (rotateAbout's cos and sin,
    /// turnLimit's `**`, shieldDisc's yawRotate), relative 1e-12 (README rule 4): JsMath is System.Math's, which differs from V8's in the
    /// last ulp (JsMath.cs).
    /// </summary>
    public class SolverHelpersGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("solver-helpers");
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));
        private const double Transcendental = 1e-12;

        private static void Exact(double actual, DataNode expected, string where) =>
            Assert.That(SimFiles.Canonical(actual), Is.EqualTo(SimFiles.Bits(expected)), where + ": " + Js.NumberToString(actual) + " vs " + expected.Text());

        private static void Exact(double[] actual, DataNode expected, string where)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Count), where + " length");
            for (int i = 0; i < actual.Length; i++) Exact(actual[i], expected[i], where + "[" + i + "]");
        }

        private static void Near(double actual, DataNode expected, string where)
        {
            double wanted = SimFiles.Double(expected);
            if (SimFiles.Canonical(actual) == SimFiles.Canonical(wanted)) return;
            Assert.That(actual, Is.EqualTo(wanted).Within(Transcendental * System.Math.Abs(wanted)), where + ": " + Js.NumberToString(actual) + " vs " + expected.Text());
        }

        private static void Near(double[] actual, DataNode expected, string where)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Count), where + " length");
            for (int i = 0; i < actual.Length; i++) Near(actual[i], expected[i], where + "[" + i + "]");
        }

        private static double D(DataNode node) => SimFiles.Double(node);

        private static double[] Array(DataNode node)
        {
            var values = new double[node.Count];
            for (int i = 0; i < values.Length; i++) values[i] = D(node[i]);
            return values;
        }

        private static bool IsUndefined(DataNode node) => node.IsString && node.Text() == "u";

        // A body's 15 particles, 0 but at `index` (the golden's `body`).
        private static double[] Particles(int index, double[] at, int other = -1, double[] otherAt = null)
        {
            var array = new double[45];
            for (int axis = 0; axis < 3; axis++) array[index * 3 + axis] = at[axis];
            if (other >= 0) for (int axis = 0; axis < 3; axis++) array[other * 3 + axis] = otherAt[axis];
            return array;
        }

        [Test]
        public void QuatFromTo()
        {
            DataNode cases = Golden["quatFromTo"];
            for (int i = 0; i < cases.Count; i++) Exact(WeaponPose.QuatFromTo(Array(cases[i]["a"]), Array(cases[i]["b"])), cases[i]["out"], "quatFromTo[" + i + "]");
        }

        [Test]
        public void QuatMultiply()
        {
            DataNode cases = Golden["quatMultiply"];
            for (int i = 0; i < cases.Count; i++) Exact(WeaponPose.QuatMultiply(Array(cases[i]["a"]), Array(cases[i]["b"])), cases[i]["out"], "quatMultiply[" + i + "]");
        }

        [Test]
        public void QuatRotate()
        {
            DataNode cases = Golden["quatRotate"];
            for (int i = 0; i < cases.Count; i++) Exact(WeaponPose.QuatRotate(Array(cases[i]["q"]), Array(cases[i]["v"])), cases[i]["out"], "quatRotate[" + i + "]");
        }

        [Test]
        public void RotateAbout()
        {
            DataNode cases = Golden["rotateAbout"];
            for (int i = 0; i < cases.Count; i++)
            {
                double[] v = Array(cases[i]["v"]);
                double[] turned = WeaponPose.RotateAbout(v, Array(cases[i]["angular"]), D(cases[i]["time"]));
                Near(turned, cases[i]["out"], "rotateAbout[" + i + "]");
            }
        }

        [Test]
        public void TurnLimitOfEveryWeapon()
        {
            DataNode cases = Golden["turnLimit"];
            Assert.That(cases.Count, Is.EqualTo(T.Weapons.Weapons.Count), "every weapon");
            for (int i = 0; i < cases.Count; i++)
            {
                string kind = cases[i]["kind"].Text();
                Near(WeaponPose.TurnLimit(T, T.Weapons.Weapons[kind]), cases[i]["out"], "turnLimit " + kind);
            }
        }

        [Test]
        public void HandVelocityOf()
        {
            double[] topSpeed = Array(Golden["handTopSpeed"]);
            DataNode cases = Golden["handVelocityOf"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                int index = c["index"].Int();
                var fighter = new Fighter
                {
                    V = Particles(index, Array(c["v"])),
                    Body = new BodyModel { TopSpeed = topSpeed },
                    Carrier = c["carrier"].IsNull || IsUndefined(c["carrier"]) ? null : Array(c["carrier"]),
                    RootVelocity = IsUndefined(c["rootVelocity"]) ? null : Array(c["rootVelocity"]),
                };
                Exact(WeaponPose.HandVelocityOf(fighter, index), c["out"], "handVelocityOf[" + i + "]");
            }
        }

        [Test]
        public void ShieldDiscOfEveryShield()
        {
            DataNode cases = Golden["shieldDisc"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                string kind = c["kind"].Text();
                var fighter = new Fighter
                {
                    Shield = new Shield { Kind = kind, Spec = T.Weapons.Shields[kind] },
                    X = Particles(P.LElbow, Array(c["elbow"]), P.LHand, Array(c["hand"])),
                    Yaw = D(c["yaw"]),
                    ShieldPose = IsUndefined(c["shieldPose"]) ? null : c["shieldPose"].Text(),
                    Defence = c["defence"].IsNull ? null : new Defence { Name = c["defence"].Text() },
                };
                ShieldDisc disc = WeaponPose.ShieldDisc(T, fighter);
                string where = "shieldDisc[" + i + "] " + kind;
                Near(disc.Centre, c["centre"], where + " centre");
                Near(disc.Normal, c["normal"], where + " normal");
                Near(disc.Up, c["up"], where + " up");
                Near(disc.Across, c["across"], where + " across");
                Exact(disc.Radius.Value, c["radius"], where + " radius");
                Assert.That(disc.Spec, Is.SameAs(T.Weapons.Shields[kind]), where + " spec");
            }
        }

        [Test]
        public void FloorUnder()
        {
            DataNode cases = Golden["floorUnder"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                Arena arena = null;
                if (c["arena"].IsObject)
                {
                    arena = new Arena { HalfX = 5, HalfZ = 5 };
                    if (c["arena"].Has("at")) arena.Drop = new Drop { At = D(c["arena"]["at"]), Floor = D(c["arena"]["floor"]) };
                }
                Exact(GroundContact.FloorUnder(T.Config, arena, D(c["z"])), c["out"], "floorUnder[" + i + "]");
            }
        }

        private static Fighter Seeing(DataNode c) => new Fighter
        {
            Body = new BodyModel { Gear = new GearTraits { HeadLocked = c["headLocked"].Bool(), Sight = IsUndefined(c["sight"]) ? JsValue.Undefined : c["sight"].IsNull ? JsValue.Null : JsValue.Of(D(c["sight"])) } },
        };

        [Test]
        public void SightAngle()
        {
            DataNode cases = Golden["sightAngle"];
            for (int i = 0; i < cases.Count; i++) Exact(GroundContact.SightAngle(T, Seeing(cases[i])), cases[i]["out"], "sightAngle[" + i + "]");
        }

        [Test]
        public void Blindside()
        {
            DataNode cases = Golden["blindside"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                Fighter defender = Seeing(c);
                defender.X = Particles(P.Pelvis, Array(c["defender"]));
                defender.Yaw = D(c["yaw"]);
                var attacker = new Fighter { X = Particles(P.Pelvis, Array(c["attacker"])) };
                Assert.That(GroundContact.Blindside(T, defender, attacker), Is.EqualTo(c["out"].Bool()), "blindside[" + i + "]");
            }
        }

        [Test]
        public void JointName()
        {
            DataNode cases = Golden["jointName"];
            for (int i = 0; i < cases.Count; i++) Assert.That(Solver.JointName(cases[i]["joint"].Text()), Is.EqualTo(cases[i]["out"].Text()), "jointName " + cases[i]["joint"].Text());
        }

        /// <summary>deliverImpulse on a fighter just back from a pose: v, the knock, and the Float32Array poseVelocity (JsMath.Fround) to the bit.</summary>
        [Test]
        public void DeliverImpulse()
        {
            double[] masses = Array(Golden["impulseMasses"]);
            DataNode cases = Golden["deliverImpulse"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                float[] poseF32 = null;
                if (!c["poseVelocity"].IsNull)
                {
                    double[] pose = Array(c["poseVelocity"]);
                    poseF32 = new float[pose.Length];
                    for (int k = 0; k < pose.Length; k++) poseF32[k] = JsMath.Fround(pose[k]);
                }
                var fighter = new Fighter { StillFor = 0.4, Body = new BodyModel { Masses = masses, MassKg = 78.5 }, Knock = Array(c["knock"]), V = Array(c["v"]), PoseVelocityF32 = poseF32 };
                var shares = new System.Collections.Generic.List<double[]>();
                for (int s = 0; s < c["shares"].Count; s++) shares.Add(new[] { (double)c["shares"][s][0].Int(), D(c["shares"][s][1]) });
                var push = new Impulse
                {
                    Fighter = fighter, Shares = shares, Direction = Array(c["direction"]), ImpulseValue = D(c["impulse"]),
                    Braced = IsUndefined(c["braced"]) ? (double?)null : D(c["braced"]),
                    MassShare = IsUndefined(c["massShare"]) ? (double?)null : D(c["massShare"]),
                    Holding = IsUndefined(c["holding"]) ? (bool?)null : c["holding"].Bool(),
                };
                Knocks.DeliverImpulse(T, push);
                string where = "deliverImpulse[" + i + "]";
                Exact(fighter.V, c["outV"], where + " v");
                Exact(fighter.Knock, c["outKnock"], where + " knock");
                Exact(fighter.StillFor.Value, c["outStillFor"], where + " stillFor");
                if (poseF32 == null) Assert.That(IsUndefined(c["outPoseVelocity"]), where + " no pose");
                else
                {
                    var widened = new double[poseF32.Length];
                    for (int k = 0; k < widened.Length; k++) widened[k] = poseF32[k];
                    Exact(widened, c["outPoseVelocity"], where + " poseVelocity");
                }
            }
        }

        [Test]
        public void KnocksShares()
        {
            DataNode dazed = Golden["dazedShare"];
            for (int i = 0; i < dazed.Count; i++)
                Exact(Knocks.DazedShare(new Fighter { Dazed = D(dazed[i]["dazed"]), DazedFor = D(dazed[i]["dazedFor"]) }), dazed[i]["out"], "dazedShare[" + i + "]");
            DataNode stagger = Golden["staggerShare"];
            for (int i = 0; i < stagger.Count; i++)
                Exact(Knocks.StaggerShare(new Fighter { Stagger = D(stagger[i]["stagger"]), StaggerFor = D(stagger[i]["staggerFor"]) }, D(stagger[i]["floor"])), stagger[i]["out"], "staggerShare[" + i + "]");
            DataNode armoured = Golden["armoured"];
            for (int i = 0; i < armoured.Count; i++)
            {
                var fighter = new Fighter { Body = new BodyModel { Gear = new GearTraits { Protection = OutfitProtection.JsLiteral(("blunt", D(armoured[i]["blunt"]))) } } };
                Assert.That(Knocks.Armoured(T, fighter), Is.EqualTo(armoured[i]["out"].Bool()), "armoured[" + i + "]");
            }
        }
    }
}
