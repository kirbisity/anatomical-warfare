using System.Linq;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>A general nobody plays keeps with the body of his men, whoever bears the flag beside him: his men are held to where he is, so he may not go off by himself.</summary>
    public class GeneralKeepsWithHisMenTests
    {
        [TestCase(8.0, false)]
        [TestCase(-3.0, true)]
        public void HeGoesNoNearerTheEnemyThanTheyAreAndOnWhereHeIsBehindThem(double before, bool goes)
        {
            World world = BodyDumpBench.Started("agincourt", 1, out ControlPlay play, out SimHost _);
            Fighter general = world.Fighters[(int)world.Generals["red"].Id.Value];
            Fighter[] men = world.Fighters.Where(m => m.Corner == "red" && m != general && m.Mount == null).ToArray();
            Assert.That(world.Standards["red"].Leader, Is.Not.EqualTo(general.Id), "another man bears the flag");
            double[] ahead = men.Select(m => m.X[P.Pelvis * 3]).OrderBy(x => x).ToArray();
            Engine.Sim.PlaceFighter(general, ahead[ahead.Length / 2] + before, 0);
            AiFns.KeepLeaders(play.Ai, world);
            general.Move = 1;
            AiFns.KeepWithHisMen(play.Ai, world, general);
            Assert.That(general.Move, Is.EqualTo(goes ? 1 : 0));
        }
    }
}
