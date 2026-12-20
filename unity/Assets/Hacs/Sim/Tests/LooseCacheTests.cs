// Lane pace: the loose packet's texts kept from tick to tick (LooseCache) write the same packet as made afresh: a battle with archers (the big
// custom battle's file, longbows and matchlocks) ticked by the live host, each tick's packet made with the cache and without, compared whole.
using System.Text;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class LooseCacheTests
    {
        [Test, Timeout(600000)]
        public void TheCachedLoosePacketIsTheFreshOne_TickByTick()
        {
            LiveHostData data = BigBattleBench.HostData.Value;
            var host = new LiveHost(data, () => 0, (kind, payload, length) => { });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"custom\",\"battle\":" + BigBattleBench.CustomFile(40) + "},\"seed\":1,\"playAs\":-1}");
            host.Receive(LivePackets.Start, start, start.Length);
            var cache = new LooseCache();
            int withArrows = 0, withWeapons = 0;
            for (int tick = 0; tick < 150; tick++)
            {
                var o = new HrplWriter(64);
                o.F64(0.1);
                o.F64(1);
                o.F64(tick * 0.1);
                o.U8(0);
                o.Bytes(Encoding.UTF8.GetBytes("{}"));
                byte[] payload = o.Done();
                host.Receive(LivePackets.Tick, payload, payload.Length);
                World world = host.World;
                string fresh = LooseWeapons.Json(data.T, world, true, out int freshCount);
                string kept = LooseWeapons.Json(data.T, world, true, out int keptCount, cache);
                Assert.That(kept, Is.EqualTo(fresh), "tick " + tick);
                Assert.That(keptCount, Is.EqualTo(freshCount));
                if (fresh.Contains("\"a\":[")) withArrows++;
                if (fresh.Contains("\"k\":")) withWeapons++;
            }
            Assert.That(withArrows, Is.GreaterThan(0), "arrows were in the packets compared");
            TestContext.Out.WriteLine("ticks with arrows " + withArrows + ", with weapons " + withWeapons);
        }
    }
}
