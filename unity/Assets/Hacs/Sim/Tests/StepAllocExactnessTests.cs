using System.Collections.Generic;
using System.Text;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// P-ALLOC2: the step's allocation was cut with no change in result. The world hash after a fixed number of live ticks, on a few worlds (the 510-man
    /// custom battle with and without a camera view, a 150-man one, a watched battle, a sandbox), was taken on the branch before the cut. (Taken anew when a mechanism is changed on purpose: 23 December, armour by its thickness and the bows by their parts.)
    /// </summary>
    public class StepAllocExactnessTests
    {
        private const string Camera = "{\"view\":{\"eye\":[-30,0],\"at\":[0,0],\"half\":0.6}}";

        private static string Ticked(LiveHost host, List<string> errors, int ticks, string json)
        {
            byte[] view = Encoding.UTF8.GetBytes(json);
            double dt = HostSpec.MostSteps * SimStep.Step;
            for (int i = 0; i < ticks; i++)
            {
                var o = new HrplWriter(128);
                o.F64(dt); o.F64(1); o.F64(i * dt); o.U8(0); o.Bytes(view);
                byte[] payload = o.Done();
                host.Receive(LivePackets.Tick, payload, payload.Length);
            }
            Assert.That(errors, Is.Empty);
            return WorldHash.Of(host.World) + "@" + host.Host.Steps + "/" + host.World.Fighters.Count;
        }

        private static string Custom(int n, int ticks, string view)
        {
            BigBattleBench.Run run = BigBattleBench.Start(n);
            return Ticked(run.Host, run.Errors, ticks, view);
        }

        private static string Entry(string entry, int playAs, int ticks)
        {
            var errors = new List<string>();
            var host = new LiveHost(BigBattleBench.HostData.Value, () => 0, (kind, payload, length) =>
            {
                if (kind == LivePackets.Error) errors.Add(Encoding.UTF8.GetString(payload, 0, length).Split('\n')[0]);
            });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":" + entry + ",\"seed\":3,\"playAs\":" + playAs + "}");
            host.Receive(LivePackets.Start, start, start.Length);
            return Ticked(host, errors, ticks, Camera);
        }

        [Test, Timeout(900000)] public void Custom510WithoutAView() => Assert.That(Custom(510, 120, "{}"), Is.EqualTo("17794aac@720/510"));
        [Test, Timeout(900000)] public void Custom510WithACamera() => Assert.That(Custom(510, 120, Camera), Is.EqualTo("20e1bf31@720/510"));
        [Test, Timeout(900000)] public void Custom150WithoutAView() => Assert.That(Custom(150, 150, "{}"), Is.EqualTo("1af68395@900/156"));
        [Test, Timeout(900000)] public void WatchedRebellion() => Assert.That(Entry("{\"mode\":\"battle\",\"key\":\"rebellion\"}", -1, 200), Is.EqualTo("9222cbc3@1200/24"));
        [Test, Timeout(900000)] public void SandboxInTheColosseum() => Assert.That(Entry("{\"mode\":\"sandbox\",\"red\":[\"murmillo\",\"secutor\"],\"blue\":[\"retiarius\"],\"place\":\"colosseum\"}", 1, 200), Is.EqualTo("fae544ca@1200/3"));
    }
}
