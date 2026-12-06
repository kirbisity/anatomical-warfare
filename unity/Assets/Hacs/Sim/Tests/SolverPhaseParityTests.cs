using System;
using System.Collections.Generic;
using System.IO;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice C7.2's phase parity (ENGINE-DESIGN 4.4): Select, Integrate, Constraints, Finish and Impulses, each run alone on the JS state
    /// before it (Tests/Probes~/c7-2, written by Tools~/probes-c7-2.mjs) and saved, against the JS state after it: numbers to 1e-9
    /// relative, everything discrete exact, `rng.state` exact. A phase that reaches another slice's code still unported (a placeholder
    /// throwing NotPortedException) is skipped only where it is listed below with that placeholder; anywhere else it fails.
    /// </summary>
    public class SolverPhaseParityTests
    {
        private static string ProbeDir => Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-2");

        // `<case> <phase>` -> the placeholder its probe reaches first (the source site in the NotPortedException), until that slice lands.
        private static readonly string[][] Blocked =
        {
            // (I1a: heat.js heatStrength and afflictions.js coldStrength run now; integrate reaches onKnees.)
            new[] { "duel-97 integrate", "physics.js:3861 onKnees (C7.3b; census: fighter.kneel)" },
        };

        private Tables _tables;

        [OneTimeSetUp]
        public void LoadTables() => _tables = Tables.Load(name => SimFiles.Read("Data", name));

        /// <summary>Every phase both of whose edges a case's index.json lists at one step and substep: (case, phase, before file, after file).</summary>
        public static IEnumerable<TestCaseData> Pairs()
        {
            string[] indexes = Directory.GetFiles(ProbeDir, "index.json", SearchOption.AllDirectories);
            Array.Sort(indexes, string.CompareOrdinal);
            for (int i = 0; i < indexes.Length; i++)
            {
                string fightDir = Path.GetDirectoryName(indexes[i]);
                string name = Path.GetFileName(Path.GetDirectoryName(fightDir));
                // (Data.Parse reads the data files' frame, `version` first: stepdump's index has none, so it is framed here.)
                DataNode records = Data.Parse("{\"version\":1,\"index\":" + File.ReadAllText(indexes[i]) + "}", "index.json")["index"]["records"];
                for (int b = 0; b < records.Count; b++)
                {
                    string boundary = records[b]["boundary"].Text();
                    if (!boundary.StartsWith("before:substep:", StringComparison.Ordinal)) continue;
                    string phase = boundary.Substring("before:substep:".Length);
                    for (int a = 0; a < records.Count; a++)
                    {
                        if (records[a]["boundary"].Text() != "after:substep:" + phase || records[a]["step"].Int() != records[b]["step"].Int()
                            || records[a]["substep"].Int() != records[b]["substep"].Int()) continue;
                        int substep = records[b]["substep"].Int();
                        yield return new TestCaseData(name, phase, substep, Path.Combine(fightDir, records[b]["file"].Text()), Path.Combine(fightDir, records[a]["file"].Text()))
                            .SetName("C72 " + name + " sub" + substep + " " + phase);
                    }
                }
            }
        }

        [Test]
        public void EveryPhaseHasProbes()
        {
            var phases = new OrderedSet<string>();
            foreach (TestCaseData pair in Pairs()) phases.Add((string)pair.Arguments[1]); // js-for-of
            Assert.That(phases, Is.EquivalentTo(new[] { "select", "integrate", "constraints", "finish", "impulses" }));
        }

        /// <summary>
        /// SolverPending reads fighter.diveRoll, world.ear, world.arena.open and weapon.turretMark from their fields (E4a typed them; the
        /// tripwire that stood here, on their absence, fired and was retired): each accessor answers what the field holds.
        /// </summary>
        [Test]
        public void TheSolversAccessorsReadTheCensusFields()
        {
            System.Type pending = typeof(World).Assembly.GetType("Hacs.Sim.Physics.SolverPending", true);
            Assert.That(Accessor(pending, "HasDiveRoll", new Fighter()), Is.EqualTo(false), "no fighter.diveRoll");
            Assert.That(Accessor(pending, "HasDiveRoll", new Fighter { DiveRoll = new DiveRollState() }), Is.EqualTo(true), "fighter.diveRoll");
            Assert.That(Accessor(pending, "HasEar", new World()), Is.EqualTo(false), "no world.ear");
            Assert.That(Accessor(pending, "HasEar", new World { Ear = new Ear() }), Is.EqualTo(true), "world.ear");
            Assert.That(Accessor(pending, "IsOpen", new Arena()), Is.EqualTo(false), "no arena.open");
            Assert.That(Accessor(pending, "IsOpen", new Arena { Open = true }), Is.EqualTo(true), "arena.open");
            double[] mark = { 1, 2, 3 };
            Assert.That(Accessor(pending, "TurretMark", new Weapon()), Is.Null, "no weapon.turretMark");
            Assert.That(Accessor(pending, "TurretMark", new Weapon { TurretMark = mark }), Is.SameAs(mark), "weapon.turretMark");
        }

        /// <summary>The static accessor `name` of `on` (public or not) called with `argument`.</summary>
        private static object Accessor(Type on, string name, object argument)
        {
            System.Reflection.MethodInfo method = on.GetMethod(name,
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
                null, new[] { argument.GetType() }, null);
            Assert.That(method, Is.Not.Null, on.Name + "." + name + "(" + argument.GetType().Name + ")");
            return method.Invoke(null, new[] { argument });
        }

        [TestCaseSource(nameof(Pairs))]
        public void ThePhaseIsTheJsPhase(string name, string phase, int substep, string before, string after)
        {
            var codec = new SnapshotCodec(_tables);
            SnapshotDoc start = SnapshotDoc.Parse(File.ReadAllText(before));
            SnapshotDoc wanted = SnapshotDoc.Parse(File.ReadAllText(after));
            Assert.That(new SnapshotDiff { Relative = 0 }.Compare(start, wanted, 1), Is.Not.Empty, "the JS phase changed the state (else the probe proves nothing)");
            World world = codec.LoadProbe(start);
            double h = world.Engine.Physics.H.Value;
            var at = new Substep(substep, h, world.Time + substep * h);
            var which = (SubstepPhase)Enum.Parse(typeof(SubstepPhase), char.ToUpperInvariant(phase[0]) + phase.Substring(1));
            try
            {
                Stepping.Run(world, which, at);
            }
            catch (NotPortedException e)
            {
                string expected = BlockedBy(name + " " + phase);
                if (expected != null && e.Message.Contains(expected)) Assert.Ignore(e.Message);
                throw;
            }
            SnapshotDoc made = codec.SaveProbe(world, Lifetime.Substep);
            List<SnapshotDifference> found = new SnapshotDiff().Compare(wanted, made);
            Assert.That(found, Is.Empty, string.Join("\n", found));
            Assert.That(world.Rng.State, Is.EqualTo(new SnapshotCodec(_tables).LoadProbe(wanted).Rng.State), "rng.state");
            List<SnapshotDifference> inexact = new SnapshotDiff { Relative = 0 }.Compare(wanted, made, int.MaxValue);
            int most = MostRelative(inexact);
            TestContext.Out.WriteLine(name + " " + phase + ": " + inexact.Count + " numbers not bit-exact; max relative difference "
                + (most < 0 ? "0" : Js.NumberToString(Relative(inexact[most])) + " at " + inexact[most]));
            // Bit-exact is the rule; a regression fails even inside 1e-9. The known exceptions are counted exactly.
            Assert.That(inexact.Count, Is.EqualTo(InexactIn(name + " sub" + substep + " " + phase)), "numbers not bit-exact:\n" + string.Join("\n", inexact));
        }

        // `<case> sub<k> <phase>` -> how many numbers differ from the JS in their last bits, and why; every other case is bit-exact.
        private static readonly string[][] Inexact =
        {
            // Two of V8's Math.atan2 results in this substep's holdLimbTwist (physics.js:7273, joints.js limbTwist) are 1 ulp from
            // System.Math.Atan2's (JsMath: the transcendentals' known gap); the limit's small turn carries them into 9 numbers (<= 3.6e-12).
            new[] { "duel-1210 sub1 constraints", "9" },
        };

        private static int InexactIn(string key)
        {
            for (int i = 0; i < Inexact.Length; i++) if (Inexact[i][0] == key) return int.Parse(Inexact[i][1], System.Globalization.CultureInfo.InvariantCulture);
            return 0;
        }

        private static string BlockedBy(string key)
        {
            for (int i = 0; i < Blocked.Length; i++) if (Blocked[i][0] == key) return Blocked[i][1];
            return null;
        }

        // Which of the exact diff's differences (numbers within the tolerance: the tolerant diff found none) is the largest relatively; -1 if none.
        private static int MostRelative(List<SnapshotDifference> all)
        {
            int most = -1;
            for (int i = 0; i < all.Count; i++) if (most < 0 || Relative(all[i]) > Relative(all[most])) most = i;
            return most;
        }

        private static double Relative(SnapshotDifference difference)
        {
            double e = Js.ParseNumber(difference.Expected);
            double a = Js.ParseNumber(difference.Actual);
            double scale = Math.Abs(e) > Math.Abs(a) ? Math.Abs(e) : Math.Abs(a);
            double relative = scale == 0 ? 0 : Math.Abs(e - a) / scale;
            return double.IsNaN(relative) ? double.PositiveInfinity : relative;
        }
    }
}
