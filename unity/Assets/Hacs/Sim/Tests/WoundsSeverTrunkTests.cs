using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Game.Frames;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// B10b, B10d: test/trunkcut.test.js's three cases on a man cut through the trunk (severTrunk, trunkHalf, stepHalves), their assertions and
    /// tolerances as the JS has them (515af919): 'cut through at the waist he is dead at once, in two limp parts that fall and lie apart from the
    /// living' (:100, with the camera's moment, drama.js momentFor: HrplFeel.MomentFor, and each part drawn, halfPoints), 'from the shoulder to
    /// the hip, one arm and the head go with the upper part and the other arm stays with the legs' (:137) and 'a rider cut through comes out of
    /// the saddle; his horse goes on without him' (:150). The waist case's tally (:115, battletally.js battleTally) is not ported: it stands as
    /// an ignored test that names it. Beside them: the severed entry the retired WoundsPortedTests case checked, the snapshot's throw on a cut
    /// man (B10d finding 3) and a part's live read of him, step by step against the JS's own run (B10d finding 2: Golden/trunk-ledge.json).
    /// </summary>
    public class WoundsSeverTrunkTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));

        /// <summary>trunkcut.test.js `duel`: two men of a preset in one style, a seed of 3, advanced 0.3 s.</summary>
        private static World Duel(string red = "contender", string blue = "contender", string style = "katana")
        {
            var entries = new List<WorldEntry>();
            foreach (string name in new[] { red, blue })
            {
                BodyInputs inputs = BodyInputsClone.Of(T.Body.Presets[name]);
                inputs.Style = style;
                entries.Add(new WorldEntry { Inputs = inputs });
            }
            World world = Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = 3, KitLevel = _ => 0 });
            Engine.Sim.Advance(world, 0.3);
            return world;
        }

        private static string[] UpperOf(Fighter man) => T.Body.Particles.Where((_, index) => man.TrunkCut.Upper[index]).OrderBy(name => name, StringComparer.Ordinal).ToArray();

        [Test]
        public void CutThroughAtTheWaistHeIsDeadAtOnceInTwoLimpPartsThatFallAndLieApartFromTheLiving()
        {
            World world = Duel();
            Fighter foe = world.Fighters[0], man = world.Fighters[1];
            SimEvent cut = Wounding.CutOff(world, man, new CutWhere { Joint = "waist", Travel = new double[] { 0, 0, -8 } }, foe);
            Assert.That(cut.Kind, Is.EqualTo("severed"));
            Assert.That(cut.Trunk == true && cut.Effects[0] == "cut in two at the waist", Is.True);
            Assert.That(man.State, Is.EqualTo("out"));
            Assert.That(man.DiedAt.HasValue && !IntentFns.InFight(man), Is.True);
            Assert.That(world.Events.Any(found => found.Kind == "killed" && found.Fighter == man.Id), Is.True);
            Assert.That(Capsules.Of(T, man).Count, Is.EqualTo(0), "nothing of him is struck or stood against");
            Assert.That(man.Halves.Count, Is.EqualTo(2));
            var expected = new[] { "head", "lElbow", "lHand", "lShoulder", "neck", "rElbow", "rHand", "rShoulder" }.OrderBy(name => name, StringComparer.Ordinal).ToArray();
            Assert.That(UpperOf(man), Is.EqualTo(expected));
            Assert.That(Wounding.CutOff(world, man, new CutWhere { Joint = "chest" }, foe), Is.Null, "once");
            // (The tally, :115, is battletally.js's: TheTallyCountsOneManKilledOnce, ignored.)
            // The camera's moment has a part of him to look at.
            Assert.That(HrplFeel.MomentFor(cut).Particle, Is.EqualTo((double)P.Pelvis));
            Engine.Sim.Advance(world, 4);
            Assert.That(man.X.Any(double.IsNaN), Is.False);
            foreach (string name in T.Body.Particles) Assert.That(man.X[Array.IndexOf(T.Body.Particles, name) * 3 + 1] < 0.45, Is.True, name + " is down");
            // Each part keeps its own shape: the upper's shoulders their span, the lower's hips theirs; nothing holds the two together.
            double Span(string a, string b)
            {
                double[] pa = Fighters.Point(man.X, Array.IndexOf(T.Body.Particles, a)), pb = Fighters.Point(man.X, Array.IndexOf(T.Body.Particles, b));
                return Math.Sqrt((pa[0] - pb[0]) * (pa[0] - pb[0]) + (pa[1] - pb[1]) * (pa[1] - pb[1]) + (pa[2] - pb[2]) * (pa[2] - pb[2]));
            }
            Assert.That(Math.Abs(Span("lShoulder", "rShoulder") - man.Body.Lengths.ShoulderSpan) < 0.05, Is.True);
            Assert.That(Math.Abs(Span("lHip", "rHip") - man.Body.Lengths.HipSpan) < 0.05, Is.True);
            // Drawn, each part is a whole skeleton again: its trunk's line told on from the cut end to its full length.
            foreach (Fighter half in man.Halves)
            {
                double[][] points = Wounding.HalfPoints(half);
                double[] neck = points[P.Neck], pelvis = points[P.Pelvis];
                Assert.That(Math.Abs(JsMath.Hypot(neck[0] - pelvis[0], neck[1] - pelvis[1], neck[2] - pelvis[2]) - man.Body.Lengths.Trunk) < 0.04, Is.True);
            }
            // He bleeds out past collapse in seconds, lying there.
            Assert.That(man.BloodLost > 0.15, Is.True, "lost " + man.BloodLost + " of his blood in 4 s");
            // And the two parts lie still after a while (asleep: not stepped for ever).
            Engine.Sim.Advance(world, 4);
            Assert.That(man.Halves.All(half => half.StillFor > 0.2), Is.True);
        }

        [Test]
        public void FromTheShoulderToTheHipOneArmAndTheHeadGoWithTheUpperPartAndTheOtherArmStaysWithTheLegs()
        {
            World world = Duel();
            Fighter foe = world.Fighters[0], man = world.Fighters[1];
            Wounding.CutOff(world, man, new CutWhere { Joint = "chest", Along = 0.7, Normal = new double[] { 0, 0.643, 0.766 } }, foe);
            string[] upper = UpperOf(man);
            Assert.That(upper.Contains("head") && upper.Contains("neck"), Is.True);
            Assert.That(upper.Count(name => name.EndsWith("Shoulder")), Is.EqualTo(1));
            Assert.That(upper.Count(name => name.EndsWith("Hand")), Is.EqualTo(1));
            Assert.That(upper.Any(name => name.Contains("Hip") || name.Contains("Knee") || name.Contains("Foot") || name.Contains("pelvis")), Is.False);
            Engine.Sim.Advance(world, 3);
            Assert.That(man.X.Any(double.IsNaN), Is.False);
        }

        /// <summary>
        /// trunkcut.test.js:114-115, in the waist case after the second cut: `assert.equal(battleTally(world)[man.corner].killed, 1)` (the tally:
        /// one man killed, once). battletally.js is not ported.
        /// </summary>
        [Test, Ignore("battletally.js battleTally is not ported (trunkcut.test.js:115 battleTally(world)[man.corner].killed === 1)")]
        public void TheTallyCountsOneManKilledOnce()
        {
            World world = Duel();
            Fighter foe = world.Fighters[0], man = world.Fighters[1];
            Wounding.CutOff(world, man, new CutWhere { Joint = "waist", Travel = new double[] { 0, 0, -8 } }, foe);
            Wounding.CutOff(world, man, new CutWhere { Joint = "chest" }, foe);
            Assert.Fail("battletally.js battleTally(world)[man.corner].killed: not ported");
        }

        /// <summary>trunkcut.test.js:150 'a rider cut through comes out of the saddle; his horse goes on without him'.</summary>
        [Test]
        public void ARiderCutThroughComesOutOfTheSaddleHisHorseGoesOnWithoutHim()
        {
            BodyInputs rider = BodyInputsClone.Of(T.Body.Presets["samurai"]);
            rider.Mounted = true;
            BodyInputs foot = BodyInputsClone.Of(T.Body.Presets["contender"]);
            foot.Style = "katana";
            var entries = new List<WorldEntry> { new WorldEntry { Inputs = rider, Corner = "red" }, new WorldEntry { Inputs = foot, Corner = "blue" } };
            World world = Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = 4, Arena = new Arena { HalfX = 40, HalfZ = 30 }, KitLevel = _ => 0 });
            Fighter man = world.Fighters[0], foe = world.Fighters[1];
            if (man.Mount == null) return;
            Engine.Sim.Advance(world, 0.5);
            Wounding.CutOff(world, man, new CutWhere { Joint = "waist" }, foe);
            Assert.That(man.Mount, Is.Null);
            Engine.Sim.Advance(world, 3);
            Assert.That(man.X.Any(double.IsNaN), Is.False);
            Assert.That(man.State, Is.EqualTo("out"));
        }

        /// <summary>
        /// The severed entry severTrunk writes (physics.js:10145 `(defender.severed ??= []).push({ joint, side: '', trunk: true })`): the checks of
        /// the retired WoundsPortedTests.CuttingAManInTwoWritesTheTrunkEntryThenThrowsAtTrunkCut, whose throw B10b's port took away.
        /// </summary>
        [Test]
        public void CuttingAManInTwoWritesTheTrunkEntry()
        {
            World world = Duel();
            Fighter foe = world.Fighters[0], man = world.Fighters[1];
            Wounding.CutOff(world, man, new CutWhere { Joint = "waist", Side = "" }, foe);
            Assert.That(man.Severed.Count, Is.EqualTo(1));
            Assert.That(man.Severed[0].Joint, Is.EqualTo("waist"));
            Assert.That(man.Severed[0].Side, Is.EqualTo(""));
            Assert.That(man.Severed[0].Trunk, Is.True);
        }

        /// <summary>
        /// B10d (the review of B10b, finding 3): simsnapshot.js:58-60 throws on a world that holds a man cut through the trunk (his parts are
        /// `Object.create(defender)`, objects of class Object); the codec throws as it does, at the save, so no snapshot holds one. His
        /// events are still written alone (SaveEvents: the ledger's, which reads `world.events`).
        /// </summary>
        [Test]
        public void AWorldWithAManCutThroughTheTrunkCannotBeSaved()
        {
            World world = Duel();
            Fighter foe = world.Fighters[0], man = world.Fighters[1];
            var codec = new SnapshotCodec(T);
            Assert.That(() => codec.Save(world), Throws.Nothing, "whole, he is written");
            Wounding.CutOff(world, man, new CutWhere { Joint = "waist" }, foe);
            Assert.That(() => codec.Save(world), Throws.InvalidOperationException.With.Message.Contains("an object of class Object in the world"));
            Assert.That(() => codec.SaveProbe(world, Lifetime.Step), Throws.InvalidOperationException.With.Message.Contains("an object of class Object in the world"));
            SnapshotDoc events = codec.SaveEvents(world);
            Assert.That(events.Rows[events.Root].Values.Count, Is.EqualTo(world.Events.Count));
        }

        private static double[] V(params double[] v) => v;

        /// <summary>The upward speed of a part's centre of mass: all its particles, in its own arrays (his real ones and its phantoms).</summary>
        private static double RiseSpeed(Fighter half)
        {
            double mass = 0, momentum = 0;
            for (int index = 0; index < P.Count; index++)
            {
                double kg = 1 / half.InvMass[index];
                mass += kg;
                momentum += kg * half.V[index * 3 + 1];
            }
            return momentum / mass;
        }

        /// <summary>`String(x)` of a JS boolean that may be undefined, as the golden writes it.</summary>
        private static string JsText(bool? value) => value == null ? "undefined" : value.Value ? "true" : "false";

        /// <summary>
        /// B10d (the review of B10b, finding 2): a part reads what it does not own of him live, as `Object.create(defender)` does
        /// (physics.js:10074): his `air` above all, which groundStance writes on him every step (physics.js:4571, a man down: his hips over the
        /// floor by more than WORLD.terrain.airborne) and integrate's damping reads on the part (physics.js:6705: the air's drag,
        /// WORLD.terrain.airDamping, on a body in the air; a body lying down's, WORLD.damping.down, on one dead and not). A man cut through at
        /// the waist at the edge of a ledge 4 m high, his legs pushed off it (a push on him is felt by the part: stepHalves), stepped 120 steps
        /// against the JS's own run of the same (Tools~/golden/trunk-ledge.mjs -> Tests/Golden/trunk-ledge.json): each step his air, the
        /// part's, whether the part is clear of the ledge's face and the ground, and its centre of mass's upward speed, by its bits. On his feet
        /// as he was cut, he was not in the air: a part that kept his air of then would fall damped as one lying down, and its speed would
        /// leave the JS's at the first step. (In the JS's run the centre of the part falling clear in the air gains each substep's gravity and
        /// loses the air's drag, to round-off, on 41 of its 44 such steps; on steps 27 to 29 it departs from that by 4.6 to 8.6 mm/s, nearer
        /// the air's drag than lying down's still: more acts on it there than its fall.)
        /// </summary>
        [Test]
        public void APartReadsHisAirLiveItsFallOffALedgeIsDampedAsABodyInTheAir()
        {
            DataNode golden = SimFiles.Golden("trunk-ledge");
            DataNode cutAs = golden["cut"][0], steps = golden["steps"];
            TerrainData terrain = Terrain.CreateTerrain(T.Config, new[] { Terrain.SlabOf(V(0, 0), V(80, 40), 0), Terrain.SlabOf(V(-20, 0), V(40, 40), 4, bottom: 0) }, -30);
            var entries = new List<WorldEntry>();
            foreach (string corner in new[] { "red", "blue" })
            {
                BodyInputs inputs = BodyInputsClone.Of(T.Body.Presets["contender"]);
                inputs.Style = "katana";
                entries.Add(new WorldEntry { Inputs = inputs, Corner = corner });
            }
            World world = Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = 3, KitLevel = _ => 0, Arena = new Arena { HalfX = 5000, HalfZ = 5000, Open = true, Terrain = terrain } });
            Fighter man = world.Fighters[0], foe = world.Fighters[1];
            Fighters.PlaceOnFloor(man, -0.6, 0, 4, Math.PI);
            Fighters.PlaceOnFloor(foe, -2.4, 0, 4, 0);
            Engine.Sim.Advance(world, 0.2);
            Assert.That(man.State, Is.EqualTo(cutAs["state"].Text()), "cut.state");
            Assert.That(JsText(man.Air), Is.EqualTo(cutAs["air"].Text()), "cut.air: on his feet on the ledge as he was cut");
            Wounding.CutOff(world, man, new CutWhere { Joint = "waist", Travel = V(8, 0, 0) }, foe);
            Fighter lower = man.Halves[0];
            Assert.That(lower.Part.Upper, Is.EqualTo(cutAs["upper"].Bool()), "cut.upper");
            Assert.That(lower.Part.Real, Is.EqualTo(cutAs["real"].Items.Select(index => index.Int()).ToArray()), "cut.real");
            foreach (int index in lower.Part.Real)
            {
                man.V[index * 3] += 4;
                man.V[index * 3 + 1] += 2;
            }
            // (Every particle of the part that meets a floor, his own and its cut end, clear of the ledge's face and of the ground. Its
            // phantoms meet none: TRUNK_HALF.noFloor.)
            bool Clear(Fighter half) => Enumerable.Range(0, P.Count).All(index => half.Radius[index] < 0 || (half.X[index * 3] > 0.3 && half.X[index * 3 + 1] - half.Radius[index] > 0.3));
            Assert.That(steps.Count, Is.EqualTo(120));
            int inAirClear = 0;
            for (int step = 0; step < steps.Count; step++)
            {
                Engine.Sim.Advance(world, 1.0 / 60);
                DataNode want = steps[step];
                string where = "steps[" + step + "]";
                Assert.That(JsText(man.Air), Is.EqualTo(want["air"].Text()), where + ".air");
                Assert.That(JsText(lower.Air), Is.EqualTo(want["partAir"].Text()), where + ".partAir: the part's air is his as he is now");
                Assert.That(Clear(lower), Is.EqualTo(want["clear"].Bool()), where + ".clear");
                double rise = RiseSpeed(lower), wantRise = SimFiles.Double(want["rise"]);
                Assert.That(SimFiles.Canonical(rise), Is.EqualTo(SimFiles.Canonical(wantRise)), where + ".rise: " + rise.ToString("R") + " m/s, the JS's " + wantRise.ToString("R"));
                if (man.Air == true && Clear(lower)) inAirClear++;
            }
            Assert.That(inAirClear >= 10, Is.True, inAirClear + " steps of the part falling clear in the air");
        }
    }
}
