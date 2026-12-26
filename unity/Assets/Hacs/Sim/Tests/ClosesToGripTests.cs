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
            for (int seed = 1; seed <= 6; seed++)
            {
                World world = BodyDumpBench.Started("agincourt", seed, out ControlPlay play, out SimHost _);
                Fighter archer = world.Fighters.Find(m => m.Corner == "blue" && m.Slot != null && m.Weapon?.Spec.Ranged == true), knight = world.Fighters.Find(m => m.Corner == "red" && m.Mount == null);
                foreach (Fighter man in world.Fighters) if (man != archer && man != knight) man.State = "out";
                archer.Arrows = 0;
                archer.Weapon.Spent = true;
                Engine.Sim.PlaceFighter(knight, archer.X[P.Pelvis * 3] - 5, archer.X[P.Pelvis * 3 + 2]);
                int read = world.Events.Count;
                Engine.Sim.Advance(world, 25, (current, dt) =>
                {
                    knight.Stamina = 0.05;
                    Hacs.Sim.AI.Think.ThinkAll(play.Ai, current, dt, new OrderedSet<double>());
                    if (read > current.Events.Count) read = 0;
                    for (; read < current.Events.Count; read++)
                    {
                        SimEvent e = current.Events[read];
                        if (e.Kind != "grips" || e.Fighter != archer.Id) continue;
                        fell++;
                        Assert.That(Apart(archer, knight), Is.LessThan(1.1), "how far off the man was (m), seed " + seed);
                        Assert.That(archer.SidearmDrawn, Is.True, "nothing left at his belt");
                    }
                });
            }
            Assert.That(fell, Is.GreaterThan(0), "in six fights somebody did go to grips");
        }
    }
}
