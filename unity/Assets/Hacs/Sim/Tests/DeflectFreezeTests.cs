// P-DEFLECT (owner 2026-12-18): after a big deflect the man deflected stands frozen (and thrown back the one step back the stepBack
// defence is), not charging on, for the web's window (WORLD.deflect.big.open), the execution offered; the execution's point goes to
// the helm's sights (a closed helm's visor), by the helm's own gap. The deflects here are real ones: the man played (red) with his guard
// held at the moment of the cut, found by trying the guard's timing, not placed.
using System.Collections.Generic;
using Hacs.Game.Control;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class DeflectFreezeTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly Hacs.Content.WorldContent Content = Hacs.Content.WorldContent.Load(T);
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        private sealed class Bout
        {
            public World World;
            public Fighter Me;
            public Fighter Him;
            public ControlOrders Orders;
            public ControlPlay K;
            public void Step(double seconds)
            {
                var thinking = new OrderedSet<double> { 0 };
                Engine.Sim.Advance(World, seconds, (current, dt) =>
                {
                    Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, thinking);
                    ControlFns.DirectFighter(K, current, current.Fighters[0], Orders, dt);
                }, 1.0 / 120);
            }
        }

        /// <summary>The man played (red, `mine`) with his guard up `delay` s after the AI's (blue, `his`) first stroke begins, until a big deflect: the bout at that moment, or null.</summary>
        private static Bout BigDeflect(string mine, string his, uint seed, double delay)
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[mine]), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[his]), Corner = "blue" },
            };
            World world = Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = seed }));
            world.Armed = true;
            var bout = new Bout { World = world, Me = world.Fighters[0], Him = world.Fighters[1], Orders = new ControlOrders(), K = Play.Fresh() };
            bout.Me.Player = true;
            Engine.Sim.PlaceFighter(bout.Me, -3, 0);
            Engine.Sim.PlaceFighter(bout.Him, 3, 0);
            double? fired = null;
            for (int s = 0; s < 14 * 120; s++)
            {
                if (fired == null && bout.Him.Punch != null) fired = world.Time;
                bout.Orders.Guard = fired != null && world.Time - fired.Value >= delay && world.Time - fired.Value < delay + 0.5;
                bout.Step(1.0 / 120);
                for (int e = 0; e < world.Events.Count; e++)
                    if (world.Events[e].Kind == "deflect" && world.Events[e].Big == true && world.Events[e].Attacker == bout.Him.Id) return bout;
            }
            return null;
        }

        private static Bout Found(string mine, string his)
        {
            // (A dozen seeds: the knight played turns a cut so in about one bout of nine, and in none of the first five as the bouts run now; BigDeflectsAreCounted.)
            for (uint seed = 1; seed <= 12; seed++)
                foreach (double delay in new[] { 0.05, 0.1, 0.15, 0.2, 0.25, 0.3, 0.35 })
                {
                    Bout b = BigDeflect(mine, his, seed, delay);
                    if (b != null) return b;
                }
            return null;
        }

        /// <summary>
        /// How often the search finds a big deflect, counted (run alone): each pair over 30 seeds and the seven delays, the bouts with one, and
        /// of them those in the test's own five seeds. To tell a mechanism lost from a bout that merely ran another way. HACS_BENCH_OUT: a file for the lines.
        /// </summary>
        [Test, Explicit, Timeout(3600000)]
        public void BigDeflectsAreCounted()
        {
            var lines = new List<string>();
            foreach (string[] pair in new[] { new[] { "knight", "samurai" }, new[] { "samurai", "knight" } })
            {
                int found = 0, inFive = 0, bouts = 0;
                string seeds = "";
                for (uint seed = 1; seed <= 30; seed++)
                {
                    int here = 0;
                    foreach (double delay in new[] { 0.05, 0.1, 0.15, 0.2, 0.25, 0.3, 0.35 })
                    {
                        bouts += 1;
                        if (BigDeflect(pair[0], pair[1], seed, delay) != null) here += 1;
                    }
                    found += here;
                    if (seed <= 5) inFive += here;
                    seeds += " " + here;
                }
                lines.Add(pair[0] + " played v " + pair[1] + ": " + found + " of " + bouts + " bouts with a big deflect, " + inFive + " of 35 in seeds 1 to 5; by seed:" + seeds);
            }
            foreach (string line in lines) TestContext.WriteLine(line);
            string file = System.Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(file)) System.IO.File.WriteAllLines(file, lines);
        }

        private static double Apart(Fighter a, Fighter b) => JsMath.Hypot(a.X[P.Pelvis * 3] - b.X[P.Pelvis * 3], a.X[P.Pelvis * 3 + 2] - b.X[P.Pelvis * 3 + 2]);

        private static void FrozenForTheWindow(string mine, string his)
        {
            Bout b = Found(mine, his);
            Assert.That(b, Is.Not.Null, mine + " v " + his + ": a big deflect found");
            double open = T.Config.World.Deflect.Big.Open;
            Assert.That(b.Him.BrokenOpen > 0, Is.True, "broken open");
            Assert.That(FinisherFns.ExecutionOffered(Ai, b.World, b.Me), Is.SameAs(b.Him), "the execution offered");
            double back = T.Moves.Defences["stepBack"].Seconds.Value;
            double start = Apart(b.Me, b.Him);
            // His pace is taken off him; then he stands, whatever he was doing.
            double closest = start;
            for (int k = 0; k < 8; k++) { b.Step(0.1); closest = Js.Min(closest, Apart(b.Me, b.Him)); }
            // (His running pace is not stopped dead: a body's momentum carries him a few tenths of a metre; unfixed he walks on through the man.)
            Assert.That(closest, Is.GreaterThan(start - 0.5), "he does not charge on: " + start + " then " + closest);
            double[] at = Hacs.Sim.Physics.Fighters.Point(b.Him.X, P.Pelvis);
            b.Step(open * 0.5);
            double[] later = Hacs.Sim.Physics.Fighters.Point(b.Him.X, P.Pelvis);
            Assert.That(JsMath.Hypot(later[0] - at[0], later[2] - at[2]), Is.LessThan(0.15), "frozen in his window: moved " + JsMath.Hypot(later[0] - at[0], later[2] - at[2]));
            Assert.That(b.Him.BrokenOpen > 0 && b.Him.State == "up", Is.True, "still open");
            Assert.That(b.Him.Move, Is.EqualTo(0));
            Assert.That(FinisherFns.ExecutionOffered(Ai, b.World, b.Me), Is.SameAs(b.Him), "the execution still offered");
        }

        [Test]
        public void ABigDeflectLeavesTheSamuraiFrozenAndExecutable_KnightPlayed() => FrozenForTheWindow("knight", "samurai");

        [Test]
        public void ABigDeflectLeavesTheKnightFrozenAndExecutable_SamuraiPlayed() => FrozenForTheWindow("samurai", "knight");

        [Test]
        public void TheExecutionsPointGoesToTheHelmsSights()
        {
            Bout b = Found("samurai", "knight");
            Assert.That(b, Is.Not.Null);
            Assert.That(b.Him.Body.Gear.HelmFace, Is.EqualTo("closed"), "a closed helm: the sights are its gap");
            Assert.That(Hacs.Sim.Physics.Gaps.MarkGap(T, b.Him.Body.Gear, "sights"), Is.EqualTo("visor"), "the sights mark resolves to the helm gap map visor zone");
            ExecutionBlowOf blow = FinisherFns.ExecutionBlow(Ai, T, b.Me, b.Him);
            Assert.That(blow.Entry.Region, Is.EqualTo("face"), "the point goes to the face, a closed helm's sights");
            Assert.That(blow.Entry.Zone, Is.EqualTo("sights"));
            int from = b.World.Events.Count;
            b.Orders.Actions = new List<string> { "finish" };
            string region = null, zone = null;
            for (int s = 0; s < 180; s++)
            {
                b.Step(1.0 / 60);
                if (b.Me.Finisher?.Entry != null) { region = b.Me.Finisher.Entry.Region; zone = b.Me.Finisher.Entry.Zone; }
            }
            Assert.That(region, Is.EqualTo("face"));
            Assert.That(zone, Is.EqualTo("sights"));
            bool gap = false;
            for (int e = from; e < b.World.Events.Count; e++)
            {
                SimEvent ev = b.World.Events[e];
                if (ev.Attacker == b.Me.Id && ev.Defender == b.Him.Id && ev.Effects != null)
                    for (int f = 0; f < ev.Effects.Count; f++) if (ev.Effects[f].Contains("gap")) gap = true;
            }
            Assert.That(gap || b.Him.State != "up", Is.True, "the point found the visor's gap (or killed him)");
        }
    }
}
