using System;
using Hacs.Game.Host;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Lane U-S0: a battle card as the player set it up rides in the entry (GameEntry.Muster, main.js chooseLevel's `setup`): read from the entry's JSON,
    /// written back with its keys in a fixed order, left out when there is none, and refused on any mode but the battle's.
    /// </summary>
    public class GameEntryMusterTests
    {
        private const string Muster = "{\"cast\":{\"red\":[{\"name\":\"A\"}],\"blue\":[]},\"places\":{\"red\":[[-3,1.5]],\"blue\":null},\"lead\":{\"corner\":\"red\",\"index\":0}}";

        [Test]
        public void TheEntrysMuster_IsReadAndWrittenBackWithTheEntry()
        {
            string json = "{\"mode\":\"battle\",\"key\":\"agincourt\",\"muster\":" + Muster + "}";
            GameEntry entry = GameEntry.Parse(json);
            Assert.That(entry.Muster, Is.Not.Null);
            Assert.That(entry.Muster["lead"]["corner"].Text(), Is.EqualTo("red"));
            Assert.That(entry.Json(), Is.EqualTo(json));
        }

        [Test]
        public void TheMusterComesAfterTheBattleFile_InTheEntrysFixedOrder()
        {
            var entry = new GameEntry { Mode = GameModes.Custom, Battle = Data.ParseJson("{\"map\":\"field\"}", "battle"), Muster = Data.ParseJson("{\"cast\":{}}", "muster") };
            Assert.That(entry.Json(), Is.EqualTo("{\"mode\":\"custom\",\"battle\":{\"map\":\"field\"},\"muster\":{\"cast\":{}}}"));
        }

        [Test]
        public void AnEntryWithNoMuster_HasNoneAndWritesNone()
        {
            GameEntry entry = GameEntry.Parse("{\"mode\":\"battle\",\"key\":\"agincourt\"}");
            Assert.That(entry.Muster, Is.Null);
            Assert.That(entry.Json(), Is.EqualTo("{\"mode\":\"battle\",\"key\":\"agincourt\"}"));
            Assert.That(GameEntry.Parse("{\"mode\":\"battle\",\"key\":\"agincourt\",\"muster\":null}").Muster, Is.Null, "a null muster is none");
        }

        [Test]
        public void AMusterOnAVersusEntry_IsRefusedWhereTheBoutIsMade()
        {
            GameEntry entry = GameEntry.Parse("{\"mode\":\"versus\",\"red\":[\"plate\"],\"blue\":[\"tosei\"],\"muster\":" + Muster + "}");
            Assert.That(() => GameEntries.Create(entry, 1, null), Throws.TypeOf<ArgumentException>().With.Message.Contain("muster"));
        }
    }
}
