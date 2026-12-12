using System;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;
using static Hacs.Sim.Tests.OrdersTool;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice B5s (the lead and review-b5s.md 6, 2026-12-12): the march, pinned against the JS's own runs by bits (Tools~/golden/march.mjs ->
    /// Tests/Golden/march.json). command.js:828 marchOn moves a march's offset each tick: To me toward where the formation should stand to
    /// him at rallyWalk within runFrom, at run beyond (:848); Advance along its heading at `advance` (:857-865); Fall back against it at
    /// `fallBack` (:867-869); each times the dressing and dt. The source's own cases (command.test.js:56, :74, :85, :118) hold the shape and
    /// the pace at bounds a 5% faster walk or advance still meets, and its Advance case waits here on the Catalaunian Plains' lie; these
    /// runs are on legion() (12 a side, seed 3: SCENARIOS.legion's own arena and formation), which needs no lie. Each tick, at the end of
    /// its callback (after thinkAll's keepOrders, ai.js:999), the side's order's kind and serial, its offset, the march this tick
    /// (JsMath.Hypot of the offset's change), the distance still short of him (To me) and the formation's anchor, bit for bit: the JS's doubles
    /// until X1, the C#'s own since (PARITY D54; re-recorded by a C# replay of these runs). X1 (Physics/Intent.Detail.cs CarryProxy) carries a
    /// posed man on foot at his stance's pace: on legion() (24 men, tier 3) the player stands in the ranks and is posed, so in To me's walk he
    /// goes 0.91 m/s where the source's pose let him go 0.80 (his stance 0.97; stepped in full a man goes 95-97% of his stance). His men
    /// sidestep to their slots at 0.6-0.8 m/s, so from tick 340 the median man is more than `dressed` (0.8 m) off his slot and the march
    /// slows on its dressing (to 0.6 of rallyWalk by tick 460), and he gets ahead of it (short 0.005 m to 0.1 m). Advance and Fall back,
    /// with him standing, move by about a millimetre.
    /// </summary>
    public class MarchGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("march");

        [Test]
        public void TheMarchsPacesAreTheSources()
        {
            var spec = Ai.Command.Command.March;
            Assert.That(SimFiles.Canonical(spec.RallyWalk), Is.EqualTo(SimFiles.Bits(Golden["rallyWalk"])), "COMMAND.march.rallyWalk");
            Assert.That(SimFiles.Canonical(spec.Run), Is.EqualTo(SimFiles.Bits(Golden["run"])), "COMMAND.march.run");
            Assert.That(SimFiles.Canonical(spec.RunFrom), Is.EqualTo(SimFiles.Bits(Golden["runFrom"])), "COMMAND.march.runFrom");
            Assert.That(SimFiles.Canonical(spec.Advance), Is.EqualTo(SimFiles.Bits(Golden["advance"])), "COMMAND.march.advance");
            Assert.That(SimFiles.Canonical(spec.FallBack), Is.EqualTo(SimFiles.Bits(Golden["fallBack"])), "COMMAND.march.fallBack");
        }

        /// <summary>To me: :56's run (2 s standing, 6 s of him walking off across the field), the formation walked after him inside runFrom.</summary>
        [Test]
        public void ToMeTheFormationWalksAfterHimAtTheSourcesPaceTickByTick() => Replay(0, "rally");

        /// <summary>Advance: 6 s standing, the formation walked toward the enemy at the advance.</summary>
        [Test]
        public void AdvanceTheFormationWalksAtTheSourcesPaceTickByTick() => Replay(1, "advance");

        /// <summary>Fall back: :118's run (7 s standing), the formation stepped back at the fall back.</summary>
        [Test]
        public void FallBackTheFormationStepsBackAtTheSourcesPaceTickByTick() => Replay(2, "fallback");

        private static void Replay(int index, string kind)
        {
            DataNode run = Golden["runs"][index];
            Assert.That(run["kind"].Text(), Is.EqualTo(kind));
            (World world, Fighter player, _) = Legion((int)Golden["count"].Number(), (int)Golden["seed"].Number());
            Command given = CommandFns.GiveOrder(Ai, world, player, kind, null, "all");
            Assert.That(given.Kind, Is.EqualTo(kind));
            Assert.That(given.Offset, Is.Not.Null, kind + " on legion() is a march");

            DataNode ticks = run["ticks"];
            int at = 0;
            double[] last = (double[])given.Offset.Clone();
            void Check(string phase)
            {
                Assert.That(at, Is.LessThan(ticks.Count), kind + ": more ticks than the JS's");
                DataNode want = ticks[at];
                string where = kind + ", tick " + at + " (" + phase + ")";
                Command command = world.Commands["red"];
                Assert.That(phase, Is.EqualTo(want["phase"].Text()), where);
                Assert.That(command.Kind, Is.EqualTo(want["kind"].Text()), where + ": the order standing");
                Assert.That(command.Serial, Is.EqualTo(want["serial"].Number()), where + ": its serial");
                double[] offset = command.Offset;
                if (want["offset"].IsNull) Assert.That(offset, Is.Null, where + ": no offset");
                else
                {
                    Assert.That(offset, Is.Not.Null, where + ": an offset");
                    Pin(offset[0], want["offset"][0], where, "offset x");
                    Pin(offset[1], want["offset"][1], where, "offset z");
                }
                if (want["walked"].IsNull) Assert.That(offset == null || last == null, Is.True, where + ": no march this tick");
                else Pin(JsMath.Hypot(offset[0] - last[0], offset[1] - last[1]), want["walked"], where, "marched this tick");
                if (!want["short"].IsNull)
                {
                    double[] him = At(player);
                    Pin(JsMath.Hypot(him[0] - command.Ref[0] - offset[0], him[1] - command.Ref[1] - offset[1]), want["short"], where, "short of him");
                }
                double[] anchor = world.Formations["red"].Anchor;
                Pin(anchor[0], want["anchor"][0], where, "anchor x");
                Pin(anchor[1], want["anchor"][1], where, "anchor z");
                last = offset == null ? null : new[] { offset[0], offset[1] };
                at++;
            }
            for (int i = 0; i < run["legs"].Count; i++)
            {
                string phase = run["legs"][i]["phase"].Text();
                double seconds = run["legs"][i]["seconds"].Number();
                if (phase == "walk") WalkPlayer(world, player, -Math.PI / 2, seconds, _ => Check(phase));
                else RunOrders(world, player, seconds, _ => Check(phase));
            }
            Assert.That(at, Is.EqualTo(ticks.Count), kind + ": ticks run");
        }

        private static void Pin(double got, DataNode want, string where, string what) =>
            Assert.That(SimFiles.Canonical(got), Is.EqualTo(SimFiles.Bits(want)), where + ", " + what + ": " + got.ToString("R") + ", recorded " + want.Text());
    }
}
