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
    /// Where the camera stands does not change a battle: the same one run with a view, with another and with none, and the worlds compared with each other, no stored value. (A battle large
    /// enough for the table of duels is another thing by design: it thinks by detail tiers about what the camera looks at, SimHost.Tick.) The recorded courses of four battles that stood here
    /// went on the owner's order of 12-18: no recordings.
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

        private static string Entry(string entry, int playAs, int ticks, string view)
        {
            var errors = new List<string>();
            var host = new LiveHost(BigBattleBench.HostData.Value, () => 0, (kind, payload, length) =>
            {
                if (kind == LivePackets.Error) errors.Add(Encoding.UTF8.GetString(payload, 0, length).Split('\n')[0]);
            });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":" + entry + ",\"seed\":3,\"playAs\":" + playAs + "}");
            host.Receive(LivePackets.Start, start, start.Length);
            return Ticked(host, errors, ticks, view);
        }

        [Test]
        public void WhereTheCameraStandsDoesNotChangeTheBattle()
        {
            const string rebellion = "{\"mode\":\"battle\",\"key\":\"rebellion\"}";
            string without = Entry(rebellion, -1, 60, "{}");
            Assert.That(Entry(rebellion, -1, 60, Camera), Is.EqualTo(without), "seen from the west");
            Assert.That(Entry(rebellion, -1, 60, "{\"view\":{\"eye\":[3,25],\"at\":[3,0],\"half\":0.3}}"), Is.EqualTo(without), "seen from the south, close");
            Assert.That(Entry(rebellion, -1, 61, "{}").Split('@')[0], Is.Not.EqualTo(without.Split('@')[0]), "the comparison tells one world from another");
        }

        [Test, Timeout(900000)] public void SandboxInTheColosseum() => Assert.That(Entry("{\"mode\":\"sandbox\",\"red\":[\"murmillo\",\"secutor\"],\"blue\":[\"retiarius\"],\"place\":\"colosseum\"}", 1, 200, Camera), Is.EqualTo("65e07f27@1200/3"));
    }
}
