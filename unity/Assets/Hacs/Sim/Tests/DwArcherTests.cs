using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>The Deadliest Warrior archer (the Great-Bow Archer, yumi) against a plate knight in the Colosseum looses arrows from the line in the first seconds.</summary>
    public class DwArcherTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));

        [Test]
        public void TheYumiArcherLoosesAtAKnightFromRange()
        {
            Func<string, string> read = name => SimFiles.Read("Data", name);
            var setup = new BoutSetup
            {
                Mode = "sandbox",
                Entries = new List<BoutEntry>
                {
                    new BoutEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["tametomo"]), Corner = "red" },
                    new BoutEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["knight"]), Corner = "blue" },
                },
                Seed = 152, Place = "colosseum", BattleMode = false, SimQuality = "high",
            };
            World world = SimSetup.CreateSim(setup, new PlaceArenas(ArenaSizeTables.Load(read)), call => SimWorld.CreateWorld(T, call, WorldContent.Load(T)));
            Fighter archer = world.Fighters[0];
            Assert.That(archer.Weapon?.Spec?.Bow, Is.EqualTo(true), "he holds a bow");
            var none = new OrderedSet<double>();
            bool drawn = false, flying = false;
            for (int tick = 0; tick < 120; tick++)
            {
                Engine.Sim.Advance(world, 0.05, (current, dt) => Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, none));
                string text = Hacs.Game.Host.LooseWeapons.Json(T, world, true, out int count);
                drawn |= text.Contains("\"b\":[");
                flying |= text.Contains("\"a\":[");
            }
            Assert.That(archer.Stats.Thrown >= 1, Is.True, "arrows loosed: " + archer.Stats.Thrown);
            Assert.That(drawn, Is.True, "the live packet shows the bow drawn");
            Assert.That(flying, Is.True, "the live packet shows an arrow in the air or the ground");
        }
    }
}
