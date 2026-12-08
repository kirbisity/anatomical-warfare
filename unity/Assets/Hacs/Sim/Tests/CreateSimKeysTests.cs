// A5a-null-2: the two keys createSim adds to the world createWorld made (src/sim.js:88 `world.largeBattle = ...`, :91 `world.simQuality =
// setup.simQuality ?? 'high'`), each taken last where the source writes it (key-logged: Game/SimSetup.cs). A createSim world's keys, in their
// order, are the live createSim's: Golden/flagship-setups.json setups[].world.keys (Object.keys of the world, by
// unity/Tools~/golden/flagship-setups.mjs), which end `largeBattle, simQuality`.
// createWorld here is the flagship duel's recorded createWorld call made again (Tests/Probes~/a12-whole/<fight>/, World0Args, as
// WholeFightTests makes world 0): the call createSim hands createWorld is that one (FlagshipSetupsGoldenTests), and the core holds no
// place's lie of its own yet (C9m).
using System.Collections.Generic;
using System.IO;
using Hacs.Content;
using Hacs.Game;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class CreateSimKeysTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("flagship-setups");
        private static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));

        private static DataNode LiveWorld(string fight)
        {
            DataNode rows = Golden["setups"];
            for (int i = 0; i < rows.Count; i++)
                if (rows[i]["fight"].Text() == fight) return rows[i]["world"];
            Assert.Fail("flagship-setups.json holds no " + fight);
            return null;
        }

        [TestCase("duel-sengoku")]
        [TestCase("duel-colosseum")]
        public void ACreateSimWorldsKeysAreTheLiveCreateSimsInTheirOrder(string fight)
        {
            DataNode live = LiveWorld(fight);
            var want = new List<string>();
            for (int i = 0; i < live["keys"].Count; i++) want.Add(live["keys"][i].Text());
            System.Func<string, string> read = name => SimFiles.Read("Data", name);
            BoutSetup setup = FlagshipDuels.Named(new Roster(T, RosterTables.Load(read)), fight);
            var places = new PlaceArenas(ArenaSizeTables.Load(read));
            string recorded = Path.Combine(SimFiles.Root, "Tests", "Probes~", "a12-whole", fight);
            SnapshotCodec codec = null;
            World world = SimSetup.CreateSim(setup, places, call => World0Args.Make(T, recorded, 0, out codec));
            SnapshotDoc saved = codec.Save(world);
            List<string> keys = saved.Rows[saved.Root].Keys;
            Assert.That(world.SimQuality, Is.EqualTo(live["simQuality"].Text()), fight + ": world.simQuality");
            Assert.That(world.LargeBattle, Is.EqualTo(live["largeBattle"].Bool()), fight + ": world.largeBattle");
            Assert.That(keys.GetRange(keys.Count - 2, 2), Is.EqualTo(want.GetRange(want.Count - 2, 2)), fight + ": the last two keys, createSim's");
            Assert.That(keys, Is.EqualTo(want), fight + ": the world's keys in Object.keys order");
        }
    }
}
