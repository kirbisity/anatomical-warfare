using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>A man who would rather wrestle one in plate, blown and bogged, than strike him, keeps his weapon in his hands till they can take hold of him; what he has at his belt comes before bare hands.</summary>
    public class ClosesToGripTests
    {
        private static double Apart(Fighter a, Fighter b) => JsMath.Hypot(a.X[P.Pelvis * 3] - b.X[P.Pelvis * 3], a.X[P.Pelvis * 3 + 2] - b.X[P.Pelvis * 3 + 2]);

        [Test]
        public void HeLetsHisWeaponFallOnlyWhereHisHandsReachTheMan()
        {
            int fell = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                World world = BodyDumpBench.Started("plate:plate", seed, out ControlPlay play, out SimHost _);
                Fighter man = world.Fighters[0], other = world.Fighters[1];
                int read = world.Events.Count;
                Engine.Sim.Advance(world, 20, (current, dt) =>
                {
                    // (Blown all the time: him one would rather wrestle than strike.)
                    other.Stamina = 0.05;
                    Hacs.Sim.AI.Think.ThinkAll(play.Ai, current, dt, new OrderedSet<double>());
                    if (read > current.Events.Count) read = 0;
                    for (; read < current.Events.Count; read++)
                    {
                        SimEvent e = current.Events[read];
                        // (Bare-handed he goes to grips; with a dagger still at his belt he lets the long weapon fall and draws it.)
                        if (e.Kind != "grips" && e.Kind != "disarmed" || e.Fighter != man.Id) continue;
                        fell++;
                        Assert.That(Apart(man, other), Is.LessThan(1.1), "how far off the man was (m), seed " + seed);
                        if (e.Kind == "grips" && !string.IsNullOrEmpty(man.Body.Gear.Sidearm)) Assert.That(man.SidearmDrawn, Is.True, "something is left at his belt");
                    }
                });
            }
            TestContext.Out.WriteLine("went to grips: " + fell);
            Assert.That(fell, Is.GreaterThan(0), "in twelve fights somebody did go to grips");
        }
    }
}
